Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFramework
Imports SolidEdgeFrameworkSupport

''' <summary>Genera el plano consolidado «Piezas a pedir de Corte.dft» (sin export DXF).</summary>
Public Class LaserCutSheetService
    Public Const LaserStartX As Double = 0.02
    Public Const LaserStartY As Double = 0.02
    Public Const LaserPieceGapX As Double = 0.05
    Public Const LaserRowGapY As Double = 0.2
    Public Const LaserThicknessLabelWidth As Double = 0.14
    Public Const LaserThicknessTextScale As Double = 3.0
    Public Const LaserPieceTextScale As Double = 3.0

    Private Const LaserLabelGapBelowView As Double = 0.012
    Private Const LaserTextCharWidthBase As Double = 0.0024
    Private Const LaserTextLineHeightBase As Double = 0.0055
    Private Const LaserTextMinWidth As Double = 0.16
    Private Const LaserThicknessHeaderHeight As Double = 0.024
    Private Const ScaleOne As Double = 1.0
    Private Const LaserDftFileName As String = "Piezas a pedir de Corte"
    Public Const LaserOutputSubfolder As String = "Corte Laser"
    Private Const LaserModelsSubfolder As String = "piezas 3d"
    Private Const LaserDraftsSubfolder As String = "planos DFT"
    Private Const BendListFileName As String = "Piezas a plegar.txt"

    Private ReadOnly _logger As AppLogger
    Private _laserFileLog As StreamWriter = Nothing

    Public Sub New(logger As AppLogger)
        _logger = logger
    End Sub

    Public Sub LogLaser(msg As String)
        _logger?.Log(msg)
        Try
            If _laserFileLog IsNot Nothing Then
                _laserFileLog.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) & " " & msg)
                _laserFileLog.Flush()
            End If
        Catch
        End Try
    End Sub

    Public Function GenerateLaserCutSheet(app As Object,
                                        pieces As IList(Of LaserCutPieceInfo),
                                        outputFolder As String,
                                        templateDftPath As String,
                                        showSolidEdge As Boolean,
                                        Optional sourceAsmPath As String = Nothing,
                                        Optional hardware As IList(Of AssemblyHardwareItem) = Nothing,
                                        Optional draftSearchRoot As String = Nothing) As LaserCutGenerateResult
        Dim result As New LaserCutGenerateResult()
        LogLaser("[LASER][DFT][CREATE]")

        Dim seApp As Application = TryCast(app, Application)
        If seApp Is Nothing Then
            result.ErrorMessage = "Solid Edge no conectado."
            Return result
        End If
        If String.IsNullOrWhiteSpace(templateDftPath) OrElse Not File.Exists(templateDftPath) Then
            result.ErrorMessage = "Plantilla DXF_LIMPIO no encontrada: " & If(templateDftPath, "")
            Return result
        End If

        Dim included = pieces.Where(Function(p) p IsNot Nothing AndAlso p.Include).ToList()
        If included.Count = 0 Then
            result.ErrorMessage = "No hay piezas incluidas."
            Return result
        End If

        Dim outDir As String = Path.Combine(outputFolder.Trim(), LaserOutputSubfolder)
        Directory.CreateDirectory(outDir)
        Dim laserLogPath As String = Path.Combine(outDir, "laser_cut_" & DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) & ".txt")
        Try
            _laserFileLog = New StreamWriter(laserLogPath, append:=False, encoding:=Encoding.UTF8)
            _laserFileLog.WriteLine("=== laser_cut " & DateTime.Now.ToString("o", CultureInfo.InvariantCulture) & " ===")
        Catch
            _laserFileLog = Nothing
        End Try
        result.LaserLogPath = laserLogPath

        Dim dftPath As String = Path.Combine(outDir, LaserDftFileName & ".dft")
        Dim draftDoc As DraftDocument = Nothing
        Dim dftSaved As Boolean = False
        Dim searchRoot As String = If(String.IsNullOrWhiteSpace(draftSearchRoot), outputFolder, draftSearchRoot)

        Try
            seApp.Visible = showSolidEdge
            seApp.DisplayAlerts = False
            draftDoc = CType(seApp.Documents.Add("SolidEdge.DraftDocument", templateDftPath), DraftDocument)
            LaserCutViewInsertionService.DoIdleSafe(seApp)

            Dim sheet As Sheet = draftDoc.ActiveSheet
            Dim rowTopY As Double = LaserStartY
            LogLaser("[LASER][COORD] filas por espesor; Y decrece hacia abajo")

            Dim groups = included.
                GroupBy(Function(p) p.ThicknessMm.GetValueOrDefault(0)).
                OrderBy(Function(g) g.Key).
                ToList()

            For Each grp In groups
                Dim thicknessKey As Double = grp.Key
                LogLaser("[LASER][ROW][START] espesor=" & thicknessKey.ToString("0.###", CultureInfo.InvariantCulture))

                Dim thicknessLabel As String = "Espesor " & thicknessKey.ToString("0.###", CultureInfo.InvariantCulture) & " mm"
                Dim pieceRowTopY As Double = rowTopY
                InsertHorizontalTextBox(sheet, LaserStartX, pieceRowTopY, LaserThicknessLabelWidth, thicknessLabel,
                                        LaserThicknessTextScale, centerInBox:=False, leftAlign:=True)

                Dim rowLeftX As Double = LaserStartX + LaserThicknessLabelWidth + LaserPieceGapX
                Dim rowNextX As Double = rowLeftX
                Dim rowMaxHeight As Double = 0.0R

                For Each piece In grp.OrderBy(Function(p) p.FileNameNoExt, StringComparer.OrdinalIgnoreCase)
                    Dim useFlat As Boolean = True
                    If piece.IsSheetMetal AndAlso piece.HasFlatPattern.HasValue AndAlso Not piece.HasFlatPattern.Value Then
                        useFlat = False
                        piece.PlacedViewMode = "Principal 1:1"
                        piece.Notes = "Sin flat: vista principal 1:1"
                        LogLaser("[LASER][NO_FLAT] file=" & piece.FileName)
                    End If

                    Dim dv As DrawingView = Nothing
                    Try
                        LogLaser("[LASER][VIEW][TRY] name=" & piece.FileNameNoExt & " mode=" & If(useFlat, "flat", "principal"))
                        dv = LaserCutViewInsertionService.InsertLaserCutPieceView(
                            seApp, draftDoc, sheet, piece.FilePath, templateDftPath,
                            0.15, 0.2, ScaleOne, useFlat, AddressOf LogLaser)
                        If dv Is Nothing Then
                            piece.Status = "Error vista"
                            piece.PlacedViewMode = ""
                            piece.Notes = "No se pudo insertar vista 1:1"
                            Continue For
                        End If

                        If String.IsNullOrWhiteSpace(piece.PlacedViewMode) Then
                            piece.PlacedViewMode = If(useFlat, "Flat 1:1", "Principal 1:1")
                        End If

                        LaserCutViewInsertionService.MoveViewTopLeft(seApp, dv, rowNextX, pieceRowTopY)
                        LaserCutViewInsertionService.SafeUpdateView(dv)
                        LaserCutViewInsertionService.DoIdleSafe(seApp)

                        Dim xmin As Double, ymin As Double, xmax As Double, ymax As Double
                        If Not LaserCutViewInsertionService.TryGetViewRangePublic(dv, xmin, ymin, xmax, ymax) Then
                            piece.Status = "Sin range"
                            Continue For
                        End If

                        Dim viewLeft As Double = Math.Min(xmin, xmax)
                        Dim viewRight As Double = Math.Max(xmin, xmax)
                        Dim viewBottom As Double = Math.Min(ymin, ymax)
                        Dim w As Double = Math.Abs(xmax - xmin)
                        Dim labelLines As String() = FormatLaserPieceLabelLines(piece)
                        Dim labelText As String = String.Join(System.Environment.NewLine, labelLines)
                        Dim labelWidth As Double = EstimateLaserLabelWidth(labelLines, LaserPieceTextScale, w)
                        Dim labelTopY As Double = viewBottom - LaserLabelGapBelowView
                        Dim labelBottomY As Double = InsertHorizontalTextBox(
                            sheet, viewLeft, labelTopY, labelWidth, labelText,
                            LaserPieceTextScale, centerInBox:=False, leftAlign:=True)

                        rowMaxHeight = Math.Max(rowMaxHeight, Math.Abs(pieceRowTopY - labelBottomY))
                        rowNextX = Math.Max(viewRight, viewLeft + labelWidth) + LaserPieceGapX
                        piece.Status = "Colocada"
                        LogLaser("[LASER][VIEW][ADD] name=" & piece.FileNameNoExt)
                    Catch ex As Exception
                        piece.Status = "Error"
                        piece.Notes = ex.Message
                        _logger?.Error("[LASER][VIEW][ERR] " & ex.Message)
                    End Try
                Next

                Dim nextY As Double = rowTopY - rowMaxHeight - LaserRowGapY
                If rowMaxHeight <= 0.0R Then
                    nextY = rowTopY - LaserThicknessHeaderHeight - LaserRowGapY
                End If
                LogLaser("[LASER][ROW][END] espesor=" & thicknessKey.ToString("0.###", CultureInfo.InvariantCulture) &
                         " nextY=" & nextY.ToString("0.0000", CultureInfo.InvariantCulture))
                rowTopY = nextY
            Next

            SaveDraftDocumentSafe(draftDoc, dftPath, "DFT")
            dftSaved = True
            result.DftPath = dftPath
            LogLaser("[LASER][DFT][SAVE] path=" & dftPath)
            LogLaser("[LASER][DXF][SKIP] Exportación DXF desactivada hasta corrección.")

            result.BendListPath = SaveBendList(outDir, included)
            CopyIncludedPieceAssets(outDir, searchRoot, outputFolder, included)
            result.ExcelListPath = LaserCutPieceListExport.SaveExcelCompatibleList(outDir, included, sourceAsmPath, AddressOf LogLaser)
            If hardware IsNot Nothing AndAlso hardware.Count > 0 Then
                result.HardwareListPath = AssemblyHardwareListExport.SaveExcelCompatibleList(outDir, hardware, sourceAsmPath, AddressOf LogLaser)
            End If
            result.OutputFolder = outDir
            result.Success = True
        Catch ex As Exception
            result.ErrorMessage = "Error al generar el plano de corte láser: " & ex.Message
            _logger?.Error("[LASER][DFT][FAIL] " & ex.Message)
        Finally
            Try
                If draftDoc IsNot Nothing Then draftDoc.Close(Not dftSaved)
            Catch
            End Try
            Try
                If _laserFileLog IsNot Nothing Then
                    _laserFileLog.Dispose()
                    _laserFileLog = Nothing
                End If
            Catch
            End Try
            LogLaser("[LASER][EXIT]")
        End Try

        Return result
    End Function

    Private Sub CopyIncludedPieceAssets(laserOutDir As String, draftSearchRoot As String, outputFolder As String, pieces As IList(Of LaserCutPieceInfo))
        Dim dir3d As String = Path.Combine(laserOutDir, LaserModelsSubfolder)
        Dim dirDft As String = Path.Combine(laserOutDir, LaserDraftsSubfolder)
        Directory.CreateDirectory(dir3d)
        Directory.CreateDirectory(dirDft)

        For Each p In pieces
            If p Is Nothing OrElse Not p.Include Then Continue For
            If Not String.IsNullOrWhiteSpace(p.FilePath) AndAlso File.Exists(p.FilePath) Then
                Dim ext As String = Path.GetExtension(p.FilePath).ToLowerInvariant()
                If ext = ".par" OrElse ext = ".psm" Then
                    TryCopyAssetFile(p.FilePath, dir3d, "[LASER][COPY][3D]")
                End If
            End If

            Dim srcDft As String = LaserCutDraftPathResolver.Resolve(p, draftSearchRoot, outputFolder, laserOutDir)
            If String.IsNullOrWhiteSpace(srcDft) Then
                LogLaser("[LASER][COPY][DFT][SKIP] no encontrado file=" & If(p.FileName, ""))
            Else
                TryCopyAssetFile(srcDft, dirDft, "[LASER][COPY][DFT]")
            End If
        Next
    End Sub

    Private Function TryCopyAssetFile(src As String, destDir As String, logPrefix As String) As Boolean
        If String.IsNullOrWhiteSpace(src) OrElse Not File.Exists(src) Then Return False
        Dim dest As String = Path.Combine(destDir, Path.GetFileName(src))
        Try
            If String.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase) Then Return False
            File.Copy(src, dest, overwrite:=True)
            LogLaser(logPrefix & " " & src & " -> " & dest)
            Return True
        Catch ex As Exception
            LogLaser(logPrefix & "[FAIL] " & Path.GetFileName(src) & " " & ex.Message)
            Return False
        End Try
    End Function

    Private Function SaveBendList(outDir As String, pieces As IEnumerable(Of LaserCutPieceInfo)) As String
        Dim bentPieces = If(pieces, Enumerable.Empty(Of LaserCutPieceInfo)()).
            Where(Function(p) p IsNot Nothing AndAlso p.Include AndAlso p.IsBent.GetValueOrDefault(False)).
            OrderBy(Function(p) p.FileNameNoExt, StringComparer.OrdinalIgnoreCase).
            ToList()
        If bentPieces.Count = 0 Then Return ""

        Dim outputPath As String = Path.Combine(outDir, BendListFileName)
        Dim lines As New List(Of String) From {"Piezas a plegar", "================"}
        For Each p In bentPieces
            lines.Add(String.Format(CultureInfo.InvariantCulture,
                                    "{0} | Espesor={1} | Cantidad={2} | Material={3}",
                                    p.FileNameNoExt,
                                    If(p.ThicknessMm.HasValue, p.ThicknessMm.Value.ToString("0.###", CultureInfo.InvariantCulture), p.ThicknessText),
                                    Math.Max(1, p.Quantity),
                                    If(String.IsNullOrWhiteSpace(p.Material), "-", p.Material)))
        Next
        File.WriteAllLines(outputPath, lines)
        LogLaser("[LASER][BEND_LIST][SAVE] path=" & outputPath)
        Return outputPath
    End Function

    Private Shared Function FormatLaserPieceLabelLines(piece As LaserCutPieceInfo) As String()
        If piece Is Nothing Then Return New String() {String.Empty}

        Dim qty As Integer = Math.Max(1, piece.Quantity)
        Dim thickTxt As String = "?"
        If piece.ThicknessMm.HasValue AndAlso piece.ThicknessMm.Value > 0 Then
            thickTxt = piece.ThicknessMm.Value.ToString("0.###", CultureInfo.InvariantCulture) & " mm"
        ElseIf Not String.IsNullOrWhiteSpace(piece.ThicknessText) Then
            thickTxt = piece.ThicknessText.Trim()
        End If

        Dim matTxt As String = If(String.IsNullOrWhiteSpace(piece.Material), "—", piece.Material.Trim())
        Dim nameLine As String = If(piece.FileNameNoExt, String.Empty).Trim()
        Dim specs As New List(Of String) From {
            "Esp. " & thickTxt,
            qty.ToString(CultureInfo.InvariantCulture) & " ud.",
            matTxt
        }
        If piece.IsSheetMetal AndAlso piece.IsBent.GetValueOrDefault(False) Then
            specs.Add("LLEVA PLIEGUE")
        End If

        Return New String() {nameLine, String.Join("  |  ", specs)}
    End Function

    Private Shared Function EstimateLaserLabelWidth(lines As String(), textScale As Double, viewWidth As Double) As Double
        Dim maxChars As Integer = 0
        If lines IsNot Nothing Then
            For Each line In lines
                maxChars = Math.Max(maxChars, If(line, String.Empty).Length)
            Next
        End If
        Dim estimated As Double = CDbl(maxChars) * LaserTextCharWidthBase * Math.Max(0.75R, textScale)
        Return Math.Max(Math.Max(LaserTextMinWidth, Math.Abs(viewWidth)), estimated)
    End Function

    Private Shared Function EstimateTextBoxHeight(lineCount As Integer, textScale As Double) As Double
        Return Math.Max(1, lineCount) * LaserTextLineHeightBase * Math.Max(0.75R, textScale) + (0.004R * Math.Max(1.0R, textScale))
    End Function

    ''' <summary>Crea caja de texto horizontal ancha (evita letras apiladas en vertical).</summary>
    Private Function InsertHorizontalTextBox(sheet As Sheet,
                                             leftX As Double,
                                             topY As Double,
                                             boxWidth As Double,
                                             text As String,
                                             textScale As Double,
                                             centerInBox As Boolean,
                                             leftAlign As Boolean) As Double
        If sheet Is Nothing OrElse String.IsNullOrWhiteSpace(text) Then Return topY
        If Not IsFiniteCoord(leftX) OrElse Not IsFiniteCoord(topY) Then Return topY

        Dim cleanText As String = text.Replace(ControlChars.CrLf, System.Environment.NewLine).Trim()
        If cleanText.Length = 0 Then Return topY

        Dim lineCount As Integer = Math.Max(1, cleanText.Split({System.Environment.NewLine}, StringSplitOptions.None).Length)
        Dim width As Double = Math.Max(LaserTextMinWidth, boxWidth)
        Dim height As Double = EstimateTextBoxHeight(lineCount, textScale)
        Dim x2 As Double = leftX + width
        Dim yBottom As Double = topY - height

        Try
            Dim tb As TextBox = Nothing
            Try
                tb = sheet.TextBoxes.AddByTwoPoints(leftX, topY, x2, yBottom)
            Catch
                tb = sheet.TextBoxes.Add(leftX, topY, 0.0R)
            End Try

            If tb Is Nothing Then Return yBottom

            tb.Text = cleanText
            ApplyTextBoxScale(tb, textScale)
            TrySetTextBoxWidth(tb, width)
            TrySetTextBoxOrientationHorizontal(tb)

            If centerInBox Then
                TryCenterTextBox(tb)
            ElseIf leftAlign Then
                TryLeftAlignTextBox(tb)
            End If

            LogLaser("[LASER][TEXT][ADD] w=" & width.ToString("0.0000", CultureInfo.InvariantCulture) &
                     " """ & cleanText.Replace(System.Environment.NewLine, " | ") & """")
            Return yBottom
        Catch ex As Exception
            LogLaser("[LASER][TEXT][ERR] " & ex.Message)
            Return yBottom
        End Try
    End Function

    Private Shared Sub TrySetTextBoxWidth(tb As TextBox, widthMeters As Double)
        If tb Is Nothing OrElse widthMeters <= 0 Then Return
        For Each prop In New String() {"Width", "TextWidth", "FrameWidth"}
            Try
                CallByName(tb, prop, CallType.Let, widthMeters)
                Return
            Catch
            End Try
        Next
    End Sub

    Private Shared Sub TrySetTextBoxOrientationHorizontal(tb As TextBox)
        If tb Is Nothing Then Return
        For Each prop In New String() {"Angle", "Orientation", "RotationAngle"}
            Try
                CallByName(tb, prop, CallType.Let, 0.0R)
            Catch
            End Try
        Next
    End Sub

    Private Shared Sub TryLeftAlignTextBox(tb As TextBox)
        If tb Is Nothing Then Return
        For Each prop In New String() {"HorizontalAlignment", "Justification", "Alignment", "TextJustification"}
            Try
                CallByName(tb, prop, CallType.Let, 0)
                Return
            Catch
            End Try
            Try
                CallByName(tb, prop, CallType.Let, "Left")
                Return
            Catch
            End Try
        Next
    End Sub

    Private Shared Sub TryCenterTextBox(tb As TextBox)
        If tb Is Nothing Then Return
        For Each prop In New String() {"HorizontalAlignment", "Justification", "Alignment", "TextJustification"}
            Try
                CallByName(tb, prop, CallType.Let, 2)
                Return
            Catch
            End Try
            Try
                CallByName(tb, prop, CallType.Let, "Center")
                Return
            Catch
            End Try
        Next
    End Sub

    Private Shared Sub ApplyTextBoxScale(tb As TextBox, preferredScale As Double)
        If tb Is Nothing Then Return
        For Each s In New Double() {preferredScale, 1.0R, 0.75R, 0.5R}
            If s <= 0 Then Continue For
            Try
                tb.TextScale = s
                Return
            Catch
            End Try
        Next
    End Sub

    Private Shared Function IsFiniteCoord(v As Double) As Boolean
        Return Not Double.IsNaN(v) AndAlso Not Double.IsInfinity(v)
    End Function

    Private Sub SaveDraftDocumentSafe(draftDoc As DraftDocument, destPath As String, stage As String)
        If draftDoc Is Nothing Then Throw New ArgumentNullException(NameOf(draftDoc))
        Dim destDir As String = Path.GetDirectoryName(destPath)
        If Not String.IsNullOrWhiteSpace(destDir) Then Directory.CreateDirectory(destDir)

        If Not IsUncPath(destPath) Then
            Try
                draftDoc.SaveAs(destPath)
                LogLaser("[LASER][" & stage & "][SAVE] path=" & destPath)
                Return
            Catch ex As Exception
                LogLaser("[LASER][" & stage & "][SAVE][RETRY] " & ex.Message)
            End Try
        End If

        Dim tempPath As String = Path.Combine(Path.GetTempPath(), "laser_" & stage & "_" & Guid.NewGuid().ToString("N") & ".dft")
        Try
            draftDoc.SaveAs(tempPath)
            File.Copy(tempPath, destPath, overwrite:=True)
            LogLaser("[LASER][" & stage & "][SAVE] via temp -> " & destPath)
        Finally
            Try
                If File.Exists(tempPath) Then File.Delete(tempPath)
            Catch
            End Try
        End Try
    End Sub

    Private Shared Function IsUncPath(path As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(path) AndAlso path.Trim().StartsWith("\\", StringComparison.Ordinal)
    End Function
End Class
