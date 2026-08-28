Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFramework
Imports SolidEdgeFrameworkSupport

''' <summary>
''' Comparador solo lectura entre dos DFT (versión inicial vs mejorada).
''' No modifica ningún documento.
''' </summary>
Public NotInheritable Class Dft00Vs01ComparatorEngine
    Private Const ValueToleranceMeters As Double = 0.0005R
    Private Const RangeTolerance As Double = 0.0001R

    Private Sub New()
    End Sub

    Public Shared Function CompareReadOnly(dftPath00 As String,
                                           dftPath01 As String,
                                           logger As AppLogger,
                                           Optional outputFolder As String = Nothing) As String
        Dim run = CompareReadOnlyDetailed(dftPath00, dftPath01, logger, outputFolder)
        Return If(run Is Nothing, String.Empty, run.CompareLogPath)
    End Function

    Public Shared Function CompareReadOnlyDetailed(dftPath00 As String,
                                                   dftPath01 As String,
                                                   logger As AppLogger,
                                                   Optional outputFolder As String = Nothing) As DftCompareRunResult
        If String.IsNullOrWhiteSpace(dftPath00) OrElse Not File.Exists(dftPath00) Then
            logger?.Log("[DFT][COMPARE][ERR] DFT 00 no encontrado.")
            Return Nothing
        End If
        If String.IsNullOrWhiteSpace(dftPath01) OrElse Not File.Exists(dftPath01) Then
            logger?.Log("[DFT][COMPARE][ERR] DFT 01 no encontrado.")
            Return Nothing
        End If

        Dim app As Application = Nothing
        Dim createdApp As Boolean = False
        Dim dft00 As DraftDocument = Nothing
        Dim dft01 As DraftDocument = Nothing
        Dim comErrors As New List(Of String)()
        Dim pendingSdk As New List(Of String)()
        Dim resultPath As String = String.Empty

        Try
            OleMessageFilter.Register()
            ConnectSolidEdge(app, createdApp, logger)
            If app Is Nothing Then
                logger?.Log("[DFT][COMPARE][ERR] No se pudo conectar con Solid Edge.")
                Return Nothing
            End If

            Dim seVersion As String = TryReadVersion(app)

            dft00 = OpenReadOnly(app, dftPath00, comErrors)
            dft01 = OpenReadOnly(app, dftPath01, comErrors)
            If dft00 Is Nothing OrElse dft01 Is Nothing Then
                logger?.Log("[DFT][COMPARE][ERR] No se pudieron abrir ambos DFT.")
                Return Nothing
            End If

            Dim snap00 = CaptureSnapshot(dft00, "00", comErrors, pendingSdk)
            Dim snap01 = CaptureSnapshot(dft01, "01", comErrors, pendingSdk)
            Dim planContext = BuildPlanContext(dftPath00, dftPath01, snap00, snap01)
            Dim plan = DftFabricationMissingItemsPlanner.BuildPlan(planContext)
            Dim sb = BuildReport(dftPath00, dftPath01, seVersion, snap00, snap01, comErrors, pendingSdk, plan)

            Dim sessionFolder = If(String.IsNullOrWhiteSpace(outputFolder),
                                   MasterOutputPathService.BeginSession("comparar_dft_00_01"),
                                   outputFolder)
            Directory.CreateDirectory(sessionFolder)
            resultPath = Path.Combine(sessionFolder, "Costillas_refuerzo_80x10_COMPARATIVA_00_01.txt")
            File.WriteAllText(resultPath, sb.ToString(), Encoding.UTF8)
            logger?.Log("[DFT][COMPARE][OK] " & resultPath)

            Dim planPath = Path.Combine(sessionFolder, "Costillas_refuerzo_80x10_PLAN_00_01.txt")
            DftFabricationMissingItemsPlanner.WritePlanLog(plan, planPath)
            logger?.Log("[DFT][PLAN][OK] " & planPath)
            Return New DftCompareRunResult With {
                .CompareLogPath = resultPath,
                .PlanLogPath = planPath,
                .Plan = plan,
                .DftPath00 = dftPath00
            }
        Catch ex As Exception
            logger?.Error("[DFT][COMPARE][FAIL] " & ex.Message)
            comErrors.Add(ex.Message)
            Return Nothing
        Finally
            SafeClose(dft00)
            SafeClose(dft01)
            TryReleaseComObject(dft00)
            TryReleaseComObject(dft01)
            If createdApp AndAlso app IsNot Nothing Then
                Try : app.Quit() : Catch : End Try
            End If
            TryReleaseComObject(app)
            Try : OleMessageFilter.Revoke() : Catch : End Try
        End Try
    End Function

    Private Shared Function OpenReadOnly(app As Application, path As String, comErrors As List(Of String)) As DraftDocument
        Try
            Return CType(app.Documents.Open(path), DraftDocument)
        Catch ex As Exception
            comErrors.Add("Open " & path & ": " & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Shared Sub SafeClose(dft As DraftDocument)
        If dft Is Nothing Then Return
        Try : dft.Close(False) : Catch : End Try
    End Sub

    Private Shared Function CaptureSnapshot(dft As DraftDocument,
                                            label As String,
                                            comErrors As List(Of String),
                                            pendingSdk As List(Of String)) As DftCompareSnapshot
        Dim snap As New DftCompareSnapshot With {
            .Label = label,
            .FileName = SafeRead(Function() dft.Name, comErrors, "DraftDocument.Name"),
            .FullName = SafeRead(Function() dft.FullName, comErrors, "DraftDocument.FullName")
        }

        snap.TableCount = SafeCountCollection(dft, "Tables", comErrors)
        snap.PartsListCount = SafeCountCollection(dft, "PartsLists", comErrors)

        Dim sheets As Sheets = Nothing
        Try
            sheets = dft.Sheets
        Catch ex As Exception
            comErrors.Add("Sheets: " & ex.Message)
        End Try

        Dim sheetCount = SafeCount(sheets)
        snap.SheetCount = sheetCount

        For si As Integer = 1 To sheetCount
            Dim sh As Sheet = Nothing
            Try
                sh = CType(sheets.Item(si), Sheet)
            Catch ex As Exception
                comErrors.Add("Sheet.Item(" & si & "): " & ex.Message)
                Continue For
            End Try
            If sh Is Nothing Then Continue For

            Dim sheetInfo As New DftCompareSheetInfo With {
                .Index = si,
                .Name = SafeRead(Function() sh.Name, comErrors, "Sheet.Name")
            }

            Dim dimsObj As Object = SafeGet(sh, "Dimensions", comErrors)
            sheetInfo.DimensionCount = SafeCount(dimsObj)
            For di As Integer = 1 To sheetInfo.DimensionCount
                sheetInfo.Dimensions.Add(ReadDimensionRecord(sh, dimsObj, di, comErrors, pendingSdk))
            Next

            Dim views As DrawingViews = Nothing
            Try
                views = sh.DrawingViews
            Catch ex As Exception
                comErrors.Add("DrawingViews sheet " & sheetInfo.Name & ": " & ex.Message)
            End Try

            Dim viewCount = SafeCount(views)
            sheetInfo.ViewCount = viewCount
            For vi As Integer = 1 To viewCount
                Dim dv As DrawingView = Nothing
                Try
                    dv = CType(views.Item(vi), DrawingView)
                Catch ex As Exception
                    comErrors.Add("DrawingView.Item: " & ex.Message)
                    Continue For
                End Try
                If dv Is Nothing Then Continue For
                sheetInfo.Views.Add(ReadViewRecord(dv, vi, comErrors, pendingSdk))
            Next

            sheetInfo.CenterLines.AddRange(ReadCenterLines(sh, sheetInfo.Name, comErrors))
            sheetInfo.CenterMarks.AddRange(ReadCenterMarks(sh, sheetInfo.Name, comErrors))
            sheetInfo.BoltHoleCircles.AddRange(ReadBoltHoleCircles(sh, sheetInfo.Name, comErrors))
            sheetInfo.TextBoxes.AddRange(ReadTextBoxes(sh, sheetInfo.Name, comErrors))

            snap.Sheets.Add(sheetInfo)
        Next

        Return snap
    End Function

    Private Shared Function ReadDimensionRecord(sh As Sheet,
                                                dimsObj As Object,
                                                index As Integer,
                                                comErrors As List(Of String),
                                                pendingSdk As List(Of String)) As DftCompareDimensionRecord
        Dim rec As New DftCompareDimensionRecord With {.Index = index}
        Dim dimObj As Object = Nothing
        Try
            dimObj = CallByName(dimsObj, "Item", CallType.Method, index)
        Catch ex As Exception
            comErrors.Add("Dimension.Item: " & ex.Message)
            rec.Status = "READ_ERROR"
            Return rec
        End Try
        If dimObj Is Nothing Then
            rec.Status = "NULL"
            Return rec
        End If

        rec.TypeCode = SafeToString(CallByNameSafe(dimObj, "DimensionType"))
        rec.ValueMeters = SafeToDouble(CallByNameSafe(dimObj, "Value"))
        rec.DisplayValue = SafeToString(CallByNameSafe(dimObj, "DisplayValue"))
        rec.TrackDistance = SafeToDouble(CallByNameSafe(dimObj, "TrackDistance"))
        rec.RangeText = TryGetRangeString(dimObj)
        rec.Layer = ReadLayerName(dimObj)
        rec.Style = ReadStyleName(dimObj)
        rec.MeasurementAxisEx = SafeToString(CallByNameSafe(dimObj, "MeasurementAxisEx"))
        rec.ProjectionLineAngle1 = SafeToString(CallByNameSafe(dimObj, "ProjectionLineAngle1"))
        rec.ProjectionLineAngle2 = SafeToString(CallByNameSafe(dimObj, "ProjectionLineAngle2"))
        rec.Status = FirstNonEmpty(
            SafeToString(CallByNameSafe(dimObj, "StatusOfDimension")),
            SafeToString(CallByNameSafe(dimObj, "Status")),
            "OK")

        Dim related = ReadRelatedObjects(dimObj, comErrors)
        rec.RelatedCount = related.Count
        rec.RelatedObjects = related
        rec.PrimaryViewIndex = InferViewIndexFromRelated(related)
        rec.UsesCenterLine = related.Any(Function(r) String.Equals(r.TypeName, "CenterLine", StringComparison.OrdinalIgnoreCase))
        rec.UsesBoltHoleCircle = related.Any(Function(r) String.Equals(r.TypeName, "BoltHoleCircle", StringComparison.OrdinalIgnoreCase))
        rec.UsesDvLine = related.Any(Function(r) r.TypeName.IndexOf("DVLine", StringComparison.OrdinalIgnoreCase) >= 0)
        rec.UsesDvCircle = related.Any(Function(r) r.TypeName.IndexOf("DVCircle", StringComparison.OrdinalIgnoreCase) >= 0)
        rec.MatchKey = BuildDimensionMatchKey(rec)
        Return rec
    End Function

    Private Shared Function ReadRelatedObjects(dimObj As Object, comErrors As List(Of String)) As List(Of DftCompareRelatedRecord)
        Dim list As New List(Of DftCompareRelatedRecord)()
        Dim count As Integer = 0
        Try
            If TypeOf dimObj Is Dimension Then
                CType(dimObj, Dimension).GetRelatedCount(count)
            Else
                Dim args As Object() = {count}
                dimObj.GetType().InvokeMember("GetRelatedCount", Reflection.BindingFlags.InvokeMethod, Nothing, dimObj, args)
                count = Convert.ToInt32(args(0), CultureInfo.InvariantCulture)
            End If
        Catch ex As Exception
            comErrors.Add("GetRelatedCount: " & ex.Message)
            Return list
        End Try

        For i As Integer = 0 To Math.Min(count, 8)
            Try
                Dim graphicObj As Object = Nothing
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                Dim keyPoint As Boolean = False
                If TypeOf dimObj Is Dimension Then
                    CType(dimObj, Dimension).GetRelated(i, graphicObj, x, y, z, keyPoint)
                Else
                    Dim args As Object() = {i, graphicObj, x, y, z, keyPoint}
                    dimObj.GetType().InvokeMember("GetRelated", Reflection.BindingFlags.InvokeMethod, Nothing, dimObj, args)
                    graphicObj = args(1)
                    x = Convert.ToDouble(args(2), CultureInfo.InvariantCulture)
                    y = Convert.ToDouble(args(3), CultureInfo.InvariantCulture)
                    z = Convert.ToDouble(args(4), CultureInfo.InvariantCulture)
                    keyPoint = Convert.ToBoolean(args(5), CultureInfo.InvariantCulture)
                End If
                Dim relatedTypeName = If(graphicObj Is Nothing, "Nothing", TypeName(graphicObj))
                Dim idText = FirstNonEmpty(
                    SafeToString(CallByNameSafe(graphicObj, "Index")),
                    SafeToString(CallByNameSafe(graphicObj, "SystemName")),
                    SafeToString(CallByNameSafe(graphicObj, "Name")))
                list.Add(New DftCompareRelatedRecord With {
                    .TypeName = relatedTypeName,
                    .IdText = idText,
                    .KeyPoint = keyPoint,
                    .X = x,
                    .Y = y,
                    .Z = z
                })
            Catch ex As Exception
                comErrors.Add("GetRelated(" & i & "): " & ex.Message)
            End Try
        Next
        Return list
    End Function

    Private Shared Function ReadViewRecord(dv As DrawingView,
                                         index As Integer,
                                         comErrors As List(Of String),
                                         pendingSdk As List(Of String)) As DftCompareViewRecord
        Dim rec As New DftCompareViewRecord With {.Index = index}
        rec.Name = SafeRead(Function() dv.Name, comErrors, "DrawingView.Name")
        rec.ScaleFactor = SafeToDouble(CallByNameSafe(dv, "ScaleFactor"))
        rec.RangeText = TryGetViewRangeString(dv)
        rec.DvLinesCount = SafeCount(CallByNameSafe(dv, "DVLines2d"))
        rec.DvArcsCount = SafeCount(CallByNameSafe(dv, "DVArcs2d"))
        rec.DvCirclesCount = SafeCount(CallByNameSafe(dv, "DVCircles2d"))
        rec.GeometryLines = ReadViewGeometryLines(dv, comErrors, pendingSdk)
        rec.GeometryArcs = ReadViewGeometryArcs(dv, comErrors, pendingSdk)
        rec.GeometryCircles = ReadViewGeometryCircles(dv, comErrors, pendingSdk)
        Return rec
    End Function

    Private Shared Function ReadViewGeometryLines(dv As DrawingView,
                                                  comErrors As List(Of String),
                                                  pendingSdk As List(Of String)) As List(Of String)
        Dim lines As New List(Of String)()
        Dim col As Object = CallByNameSafe(dv, "DVLines2d")
        Dim n = SafeCount(col)
        For i As Integer = 1 To n
            Dim ln As Object = Nothing
            Try
                ln = CallByName(col, "Item", CallType.Method, i)
            Catch ex As Exception
                comErrors.Add("DVLines2d.Item: " & ex.Message)
                Continue For
            End Try
            If ln Is Nothing Then Continue For

            Dim sx As Double = 0R, sy As Double = 0R, ex2 As Double = 0R, ey As Double = 0R
            Dim gotStart = TryGetDvLinePoint(ln, True, sx, sy, comErrors, pendingSdk)
            Dim gotEnd = TryGetDvLinePoint(ln, False, ex2, ey, comErrors, pendingSdk)
            Dim lengthText = SafeToString(CallByNameSafe(ln, "Length"))
            Dim rangeText = TryGetRangeString(ln)
            Dim refKey = TryGetReferenceKey(ln, pendingSdk)
            lines.Add(String.Format(CultureInfo.InvariantCulture,
                "idx={0} start=({1},{2}) end=({3},{4}) length={5} range={6} refKey={7}",
                i,
                If(gotStart, sx.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                If(gotStart, sy.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                If(gotEnd, ex2.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                If(gotEnd, ey.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                lengthText, rangeText, refKey))
        Next
        Return lines
    End Function

    Private Shared Function ReadViewGeometryArcs(dv As DrawingView,
                                                 comErrors As List(Of String),
                                                 pendingSdk As List(Of String)) As List(Of String)
        Dim arcs As New List(Of String)()
        Dim col As Object = CallByNameSafe(dv, "DVArcs2d")
        Dim n = SafeCount(col)
        For i As Integer = 1 To n
            Dim arc As Object = Nothing
            Try
                arc = CallByName(col, "Item", CallType.Method, i)
            Catch ex As Exception
                comErrors.Add("DVArcs2d.Item: " & ex.Message)
                Continue For
            End Try
            If arc Is Nothing Then Continue For

            Dim cx As Double = 0R, cy As Double = 0R
            Dim gotCenter = TryGetDvCenter(arc, cx, cy, comErrors, pendingSdk)
            Dim radius = SafeToString(CallByNameSafe(arc, "Radius"))
            Dim startAngle = SafeToString(CallByNameSafe(arc, "StartAngle"))
            Dim sweepAngle = SafeToString(CallByNameSafe(arc, "SweepAngle"))
            arcs.Add(String.Format(CultureInfo.InvariantCulture,
                "idx={0} center=({1},{2}) radius={3} startAngle={4} sweepAngle={5}",
                i,
                If(gotCenter, cx.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                If(gotCenter, cy.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                radius, startAngle, sweepAngle))
        Next
        Return arcs
    End Function

    Private Shared Function ReadViewGeometryCircles(dv As DrawingView,
                                                    comErrors As List(Of String),
                                                    pendingSdk As List(Of String)) As List(Of String)
        Dim circles As New List(Of String)()
        Dim col As Object = CallByNameSafe(dv, "DVCircles2d")
        Dim n = SafeCount(col)
        For i As Integer = 1 To n
            Dim c As Object = Nothing
            Try
                c = CallByName(col, "Item", CallType.Method, i)
            Catch ex As Exception
                comErrors.Add("DVCircles2d.Item: " & ex.Message)
                Continue For
            End Try
            If c Is Nothing Then Continue For

            Dim cx As Double = 0R, cy As Double = 0R
            Dim gotCenter = TryGetDvCenter(c, cx, cy, comErrors, pendingSdk)
            Dim radius = SafeToDouble(CallByNameSafe(c, "Radius"))
            circles.Add(String.Format(CultureInfo.InvariantCulture,
                "idx={0} center=({1},{2}) radius={3} diameter={4}",
                i,
                If(gotCenter, cx.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                If(gotCenter, cy.ToString("0.######", CultureInfo.InvariantCulture), "?"),
                radius.ToString("0.######", CultureInfo.InvariantCulture),
                (radius * 2.0R).ToString("0.######", CultureInfo.InvariantCulture)))
        Next
        Return circles
    End Function

    Private Shared Function ReadCenterLines(sh As Sheet, sheetName As String, comErrors As List(Of String)) As List(Of DftCompareCenterLineRecord)
        Dim list As New List(Of DftCompareCenterLineRecord)()
        Try
            Dim centerLines As CenterLines = sh.CenterLines
            Dim count = SafeCount(centerLines)
            For i As Integer = 1 To count
                Dim cl As CenterLine = Nothing
                Try
                    cl = CType(centerLines.Item(i), CenterLine)
                Catch ex As Exception
                    comErrors.Add("CenterLines.Item: " & ex.Message)
                    Continue For
                End Try
                If cl Is Nothing Then Continue For

                Dim x1 As Double = 0R, y1 As Double = 0R, z1 As Double = 0R
                Dim x2 As Double = 0R, y2 As Double = 0R, z2 As Double = 0R
                Try
                    cl.GetStartPoint(x1, y1, z1)
                    cl.GetEndPoint(x2, y2, z2)
                Catch ex As Exception
                    comErrors.Add("CenterLine start/end: " & ex.Message)
                End Try

                Dim kpCount As Integer = 0
                Try
                    kpCount = CInt(cl.KeyPointCount)
                Catch
                End Try

                list.Add(New DftCompareCenterLineRecord With {
                    .Index = i,
                    .SheetName = sheetName,
                    .StartX = x1,
                    .StartY = y1,
                    .EndX = x2,
                    .EndY = y2,
                    .KeyPointCount = kpCount,
                    .Layer = ReadLayerName(cl),
                    .Style = ReadStyleName(cl),
                    .RangeText = TryGetRangeString(cl)
                })
            Next
        Catch ex As Exception
            comErrors.Add("Sheet.CenterLines " & sheetName & ": " & ex.Message)
        End Try
        Return list
    End Function

    Private Shared Function ReadCenterMarks(sh As Sheet, sheetName As String, comErrors As List(Of String)) As List(Of DftCompareCenterMarkRecord)
        Dim list As New List(Of DftCompareCenterMarkRecord)()
        Try
            Dim centerMarks As CenterMarks = sh.CenterMarks
            Dim count = SafeCount(centerMarks)
            For i As Integer = 1 To count
                Dim cm As CenterMark = Nothing
                Try
                    cm = CType(centerMarks.Item(i), CenterMark)
                Catch ex As Exception
                    comErrors.Add("CenterMarks.Item: " & ex.Message)
                    Continue For
                End Try
                If cm Is Nothing Then Continue For
                list.Add(New DftCompareCenterMarkRecord With {
                    .Index = i,
                    .SheetName = sheetName,
                    .RangeText = TryGetRangeString(cm),
                    .Layer = ReadLayerName(cm),
                    .Style = ReadStyleName(cm)
                })
            Next
        Catch ex As Exception
            comErrors.Add("Sheet.CenterMarks " & sheetName & ": " & ex.Message)
        End Try
        Return list
    End Function

    Private Shared Function ReadBoltHoleCircles(sh As Sheet, sheetName As String, comErrors As List(Of String)) As List(Of DftCompareBoltHoleCircleRecord)
        Dim list As New List(Of DftCompareBoltHoleCircleRecord)()
        Try
            Dim bhcCol As BoltHoleCircles = sh.BoltHoleCircles
            Dim count = SafeCount(bhcCol)
            For i As Integer = 1 To count
                Dim bhc As BoltHoleCircle = Nothing
                Try
                    bhc = CType(bhcCol.Item(i), BoltHoleCircle)
                Catch ex As Exception
                    comErrors.Add("BoltHoleCircles.Item: " & ex.Message)
                    Continue For
                End Try
                If bhc Is Nothing Then Continue For

                Dim cx As Double = 0R, cy As Double = 0R, cz As Double = 0R
                Try
                    bhc.GetCenterPoint(cx, cy, cz)
                Catch ex As Exception
                    comErrors.Add("BoltHoleCircle.GetCenterPoint: " & ex.Message)
                End Try

                Dim radius As Double = SafeToDouble(CallByNameSafe(bhc, "Radius"))
                list.Add(New DftCompareBoltHoleCircleRecord With {
                    .Index = i,
                    .SheetName = sheetName,
                    .CenterX = cx,
                    .CenterY = cy,
                    .RadiusMeters = radius,
                    .DiameterMm = radius * 2.0R * 1000.0R,
                    .RangeText = TryGetRangeString(bhc)
                })
            Next
        Catch ex As Exception
            comErrors.Add("Sheet.BoltHoleCircles " & sheetName & ": " & ex.Message)
        End Try
        Return list
    End Function

    Private Shared Function ReadTextBoxes(sh As Sheet, sheetName As String, comErrors As List(Of String)) As List(Of DftCompareTextBoxRecord)
        Dim list As New List(Of DftCompareTextBoxRecord)()
        Try
            Dim boxes As TextBoxes = sh.TextBoxes
            Dim count = SafeCount(boxes)
            For i As Integer = 1 To count
                Dim tb As TextBox = Nothing
                Try
                    tb = CType(boxes.Item(i), TextBox)
                Catch ex As Exception
                    comErrors.Add("TextBoxes.Item: " & ex.Message)
                    Continue For
                End Try
                If tb Is Nothing Then Continue For
                Dim textValue = FirstNonEmpty(
                    SafeToString(CallByNameSafe(tb, "Text")),
                    SafeToString(CallByNameSafe(tb, "Value")))
                list.Add(New DftCompareTextBoxRecord With {
                    .Index = i,
                    .SheetName = sheetName,
                    .Name = SafeToString(CallByNameSafe(tb, "Name")),
                    .Text = textValue,
                    .RangeText = TryGetRangeString(tb)
                })
            Next
        Catch ex As Exception
            comErrors.Add("Sheet.TextBoxes " & sheetName & ": " & ex.Message)
        End Try
        Return list
    End Function

    Private Shared Function BuildReport(dftPath00 As String,
                                        dftPath01 As String,
                                        seVersion As String,
                                        snap00 As DftCompareSnapshot,
                                        snap01 As DftCompareSnapshot,
                                        comErrors As List(Of String),
                                        pendingSdk As List(Of String),
                                        Optional plan As DftFabricationPlanResult = Nothing) As StringBuilder
        Dim sb As New StringBuilder()
        sb.AppendLine("[HEADER]")
        sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
        sb.AppendLine("Modo=SOLO_LECTURA")
        sb.AppendLine("Ruta DFT 00=" & dftPath00)
        sb.AppendLine("Ruta DFT 01=" & dftPath01)
        sb.AppendLine("Version Solid Edge=" & If(String.IsNullOrWhiteSpace(seVersion), "(no leida)", seVersion))
        sb.AppendLine("")

        sb.AppendLine("[DOCUMENT_COMPARE]")
        sb.AppendLine("Nombre DFT 00=" & snap00.FileName)
        sb.AppendLine("Nombre DFT 01=" & snap01.FileName)
        sb.AppendLine("Sheets 00=" & snap00.SheetCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Sheets 01=" & snap01.SheetCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Tables 00=" & snap00.TableCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Tables 01=" & snap01.TableCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("PartsLists 00=" & snap00.PartsListCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("PartsLists 01=" & snap01.PartsListCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("")

        Dim sheet00 = FindPrimarySheet(snap00)
        Dim sheet01 = FindPrimarySheet(snap01)

        sb.AppendLine("[SHEET_COMPARE]")
        sb.AppendLine("Nombre hoja comparada=" & If(sheet00 IsNot Nothing, sheet00.Name, "?") & " / " & If(sheet01 IsNot Nothing, sheet01.Name, "?"))
        sb.AppendLine("Indice=" & If(sheet00 IsNot Nothing, sheet00.Index.ToString(CultureInfo.InvariantCulture), "?") &
                      " / " & If(sheet01 IsNot Nothing, sheet01.Index.ToString(CultureInfo.InvariantCulture), "?"))
        sb.AppendLine("Views 00=" & If(sheet00 IsNot Nothing, sheet00.ViewCount.ToString(CultureInfo.InvariantCulture), "0"))
        sb.AppendLine("Views 01=" & If(sheet01 IsNot Nothing, sheet01.ViewCount.ToString(CultureInfo.InvariantCulture), "0"))
        sb.AppendLine("Dimensions 00=" & If(sheet00 IsNot Nothing, sheet00.DimensionCount.ToString(CultureInfo.InvariantCulture), "0"))
        sb.AppendLine("Dimensions 01=" & If(sheet01 IsNot Nothing, sheet01.DimensionCount.ToString(CultureInfo.InvariantCulture), "0"))
        sb.AppendLine("")

        AppendViewCompare(sb, sheet00, sheet01)
        AppendGeometryCompare(sb, sheet00, sheet01)
        AppendDimensionSection(sb, "DIMENSIONS_00", sheet00)
        AppendDimensionSection(sb, "DIMENSIONS_01", sheet01)

        Dim dims00 = If(sheet00 IsNot Nothing, sheet00.Dimensions, New List(Of DftCompareDimensionRecord)())
        Dim dims01 = If(sheet01 IsNot Nothing, sheet01.Dimensions, New List(Of DftCompareDimensionRecord)())
        Dim matched = MatchDimensions(dims00, dims01)
        AppendDimensionMatches(sb, matched, dims00, dims01)
        AppendDimensionsAdded(sb, dims00, dims01, matched)
        AppendSuspiciousIn00(sb, dims00, dims01, matched)
        AppendCenterLinesCompare(sb, sheet00, sheet01, dims01)
        AppendCenterMarksCompare(sb, sheet00, sheet01)
        AppendBoltHoleCirclesCompare(sb, sheet00, sheet01, dims01)
        AppendTextBoxCompare(sb, sheet00, sheet01)
        If plan IsNot Nothing Then
            DftFabricationMissingItemsPlanner.AppendPlanSection(sb, plan)
        Else
            AppendMissingItemsPlan(sb, dims00, dims01, matched, sheet01)
        End If
        AppendSummary(sb, sheet00, sheet01, matched, comErrors, pendingSdk)
        Return sb
    End Function

    Private Shared Sub AppendViewCompare(sb As StringBuilder, sheet00 As DftCompareSheetInfo, sheet01 As DftCompareSheetInfo)
        sb.AppendLine("[DRAWINGVIEW_COMPARE]")
        Dim maxViews = Math.Max(If(sheet00 Is Nothing, 0, sheet00.ViewCount), If(sheet01 Is Nothing, 0, sheet01.ViewCount))
        For vi As Integer = 1 To maxViews
            Dim v00 = If(sheet00 IsNot Nothing AndAlso vi <= sheet00.Views.Count, sheet00.Views(vi - 1), Nothing)
            Dim v01 = If(sheet01 IsNot Nothing AndAlso vi <= sheet01.Views.Count, sheet01.Views(vi - 1), Nothing)
            sb.AppendLine("Vista 00=" & If(v00 IsNot Nothing, v00.Name, "NO_MATCH"))
            sb.AppendLine("Vista 01=" & If(v01 IsNot Nothing, v01.Name, "NO_MATCH"))
            sb.AppendLine("Name=" & If(v01 IsNot Nothing, v01.Name, If(v00 IsNot Nothing, v00.Name, "")))
            sb.AppendLine("Index=" & vi.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Range 00=" & If(v00 IsNot Nothing, v00.RangeText, ""))
            sb.AppendLine("Range 01=" & If(v01 IsNot Nothing, v01.RangeText, ""))
            sb.AppendLine("ScaleFactor 00=" & If(v00 IsNot Nothing, v00.ScaleFactor.ToString("0.######", CultureInfo.InvariantCulture), ""))
            sb.AppendLine("ScaleFactor 01=" & If(v01 IsNot Nothing, v01.ScaleFactor.ToString("0.######", CultureInfo.InvariantCulture), ""))
            sb.AppendLine("DVLines2d count 00=" & If(v00 IsNot Nothing, v00.DvLinesCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("DVLines2d count 01=" & If(v01 IsNot Nothing, v01.DvLinesCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("DVArcs2d count 00=" & If(v00 IsNot Nothing, v00.DvArcsCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("DVArcs2d count 01=" & If(v01 IsNot Nothing, v01.DvArcsCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("DVCircles2d count 00=" & If(v00 IsNot Nothing, v00.DvCirclesCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("DVCircles2d count 01=" & If(v01 IsNot Nothing, v01.DvCirclesCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("Diferencia de Range=" & CompareRangeDelta(v00, v01))
            sb.AppendLine("Diferencia de escala=" & CompareScaleDelta(v00, v01))
            sb.AppendLine("Clasificacion=" & ClassifyViewPair(v00, v01))
            sb.AppendLine("")
        Next
    End Sub

    Private Shared Sub AppendGeometryCompare(sb As StringBuilder, sheet00 As DftCompareSheetInfo, sheet01 As DftCompareSheetInfo)
        sb.AppendLine("[GEOMETRY_COMPARE]")
        Dim maxViews = Math.Max(If(sheet00 Is Nothing, 0, sheet00.ViewCount), If(sheet01 Is Nothing, 0, sheet01.ViewCount))
        For vi As Integer = 1 To maxViews
            Dim v00 = If(sheet00 IsNot Nothing AndAlso vi <= sheet00.Views.Count, sheet00.Views(vi - 1), Nothing)
            Dim v01 = If(sheet01 IsNot Nothing AndAlso vi <= sheet01.Views.Count, sheet01.Views(vi - 1), Nothing)
            If ClassifyViewPair(v00, v01) = "NO_MATCH" Then Continue For
            sb.AppendLine("Vista idx=" & vi.ToString(CultureInfo.InvariantCulture) & " name=" & If(v01 IsNot Nothing, v01.Name, v00.Name))
            sb.AppendLine("  DVLines2d 00=" & If(v00 IsNot Nothing, v00.DvLinesCount.ToString(CultureInfo.InvariantCulture), "0") &
                          " vs 01=" & If(v01 IsNot Nothing, v01.DvLinesCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("  DVArcs2d 00=" & If(v00 IsNot Nothing, v00.DvArcsCount.ToString(CultureInfo.InvariantCulture), "0") &
                          " vs 01=" & If(v01 IsNot Nothing, v01.DvArcsCount.ToString(CultureInfo.InvariantCulture), "0"))
            sb.AppendLine("  DVCircles2d 00=" & If(v00 IsNot Nothing, v00.DvCirclesCount.ToString(CultureInfo.InvariantCulture), "0") &
                          " vs 01=" & If(v01 IsNot Nothing, v01.DvCirclesCount.ToString(CultureInfo.InvariantCulture), "0"))
            If v01 IsNot Nothing Then
                For Each line In v01.GeometryLines.Take(15)
                    sb.AppendLine("    [LINE 01] " & line)
                Next
                For Each arc In v01.GeometryArcs.Take(5)
                    sb.AppendLine("    [ARC 01] " & arc)
                Next
                For Each circle In v01.GeometryCircles.Take(12)
                    sb.AppendLine("    [CIRCLE 01] " & circle)
                Next
            End If
            sb.AppendLine("")
        Next
    End Sub

    Private Shared Sub AppendDimensionSection(sb As StringBuilder, sectionName As String, sheet As DftCompareSheetInfo)
        sb.AppendLine("[" & sectionName & "]")
        If sheet Is Nothing OrElse sheet.Dimensions.Count = 0 Then
            sb.AppendLine("(sin dimensiones)")
            sb.AppendLine("")
            Return
        End If
        For Each d In sheet.Dimensions
            sb.AppendLine("idx=" & d.Index.ToString(CultureInfo.InvariantCulture) &
                            " type=" & d.TypeCode &
                            " value=" & d.ValueMeters.ToString("0.############", CultureInfo.InvariantCulture) &
                            " displayMm=" & FormatDisplayMm(d.ValueMeters, d.TypeCode) &
                            " style=" & d.Style &
                            " layer=" & d.Layer &
                            " range=" & d.RangeText &
                            " track=" & d.TrackDistance.ToString("0.############", CultureInfo.InvariantCulture) &
                            " axisEx=" & d.MeasurementAxisEx &
                            " proj1=" & d.ProjectionLineAngle1 &
                            " proj2=" & d.ProjectionLineAngle2 &
                            " relatedCount=" & d.RelatedCount.ToString(CultureInfo.InvariantCulture) &
                            " view=" & If(d.PrimaryViewIndex > 0, d.PrimaryViewIndex.ToString(CultureInfo.InvariantCulture), "?") &
                            " estado=" & d.Status)
            sb.AppendLine("  related=" & String.Join("; ", d.RelatedObjects.Select(Function(r) r.ToShortText())))
        Next
        sb.AppendLine("")
    End Sub

    Private Shared Function MatchDimensions(dims00 As List(Of DftCompareDimensionRecord),
                                            dims01 As List(Of DftCompareDimensionRecord)) As List(Of Tuple(Of DftCompareDimensionRecord, DftCompareDimensionRecord))
        Dim matched As New List(Of Tuple(Of DftCompareDimensionRecord, DftCompareDimensionRecord))()
        Dim used01 As New HashSet(Of Integer)()
        For Each d00 In dims00
            Dim best As DftCompareDimensionRecord = Nothing
            For Each d01 In dims01
                If used01.Contains(d01.Index) Then Continue For
                If DimensionsEquivalent(d00, d01) Then
                    best = d01
                    Exit For
                End If
            Next
            If best IsNot Nothing Then
                used01.Add(best.Index)
                matched.Add(Tuple.Create(d00, best))
            End If
        Next
        Return matched
    End Function

    Private Shared Function DimensionsEquivalent(a As DftCompareDimensionRecord, b As DftCompareDimensionRecord) As Boolean
        If Math.Abs(a.ValueMeters - b.ValueMeters) > ValueToleranceMeters Then Return False
        If Not String.Equals(a.TypeCode, b.TypeCode, StringComparison.OrdinalIgnoreCase) Then
            ' type 1 linear vs type 5 diameter sometimes differs between versions; allow diameter pair 4/5
            Dim aDia = IsDiameterType(a.TypeCode)
            Dim bDia = IsDiameterType(b.TypeCode)
            If Not (aDia AndAlso bDia) Then Return False
        End If
        If a.PrimaryViewIndex > 0 AndAlso b.PrimaryViewIndex > 0 AndAlso a.PrimaryViewIndex <> b.PrimaryViewIndex Then Return False
        Return String.Equals(a.MatchKey, b.MatchKey, StringComparison.OrdinalIgnoreCase) OrElse
               Math.Abs(a.ValueMeters - b.ValueMeters) <= ValueToleranceMeters
    End Function

    Private Shared Sub AppendDimensionMatches(sb As StringBuilder,
                                              matched As List(Of Tuple(Of DftCompareDimensionRecord, DftCompareDimensionRecord)),
                                              dims00 As List(Of DftCompareDimensionRecord),
                                              dims01 As List(Of DftCompareDimensionRecord))
        sb.AppendLine("[DIMENSIONS_MATCH]")
        If matched.Count = 0 Then
            sb.AppendLine("(ninguna coincidencia automatica)")
        Else
            For Each pair In matched
                sb.AppendLine("00 idx=" & pair.Item1.Index & " <-> 01 idx=" & pair.Item2.Index &
                              " valor=" & FormatDisplayMm(pair.Item1.ValueMeters, pair.Item1.TypeCode) &
                              " vista=" & pair.Item1.PrimaryViewIndex)
            Next
        End If
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendDimensionsAdded(sb As StringBuilder,
                                             dims00 As List(Of DftCompareDimensionRecord),
                                             dims01 As List(Of DftCompareDimensionRecord),
                                             matched As List(Of Tuple(Of DftCompareDimensionRecord, DftCompareDimensionRecord)))
        sb.AppendLine("[DIMENSIONS_ADDED_IN_01]")
        Dim matched01 = New HashSet(Of Integer)(matched.Select(Function(p) p.Item2.Index))
        For Each d In dims01.Where(Function(x) Not matched01.Contains(x.Index))
            sb.AppendLine("valor=" & FormatDisplayMm(d.ValueMeters, d.TypeCode) &
                          " tipo=" & d.TypeCode &
                          " vista=" & d.PrimaryViewIndex &
                          " range=" & d.RangeText &
                          " track=" & d.TrackDistance.ToString("0.######", CultureInfo.InvariantCulture) &
                          " centerLine=" & d.UsesCenterLine.ToString() &
                          " boltHoleCircle=" & d.UsesBoltHoleCircle.ToString() &
                          " dvLine=" & d.UsesDvLine.ToString() &
                          " dvCircle=" & d.UsesDvCircle.ToString())
            sb.AppendLine("  sdkProbable=" & InferSdkMethod(d) &
                          " confianza=" & InferConfidence(d) &
                          " riesgo=" & InferRisk(d))
            sb.AppendLine("  related=" & String.Join("; ", d.RelatedObjects.Select(Function(r) r.ToShortText())))
        Next
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendSuspiciousIn00(sb As StringBuilder,
                                            dims00 As List(Of DftCompareDimensionRecord),
                                            dims01 As List(Of DftCompareDimensionRecord),
                                            matched As List(Of Tuple(Of DftCompareDimensionRecord, DftCompareDimensionRecord)))
        sb.AppendLine("[SUSPICIOUS_IN_00]")
        Dim matched00 = New HashSet(Of Integer)(matched.Select(Function(p) p.Item1.Index))
        For Each d In dims00.Where(Function(x) Not matched00.Contains(x.Index))
            Dim explanation = "No aparece equivalente en 01"
            Dim recommendation = "pendiente de decision del usuario"
            If Math.Abs(d.ValueMeters - 0.00391147459779459R) < 0.0001R Then
                explanation = "Cota residual ~3,91 mm entre dos DVLine2d muy proximos en vista inferior"
                recommendation = "eliminar en fase futura o reemplazar"
            End If
            sb.AppendLine("valor=" & FormatDisplayMm(d.ValueMeters, d.TypeCode) &
                          " vista=" & d.PrimaryViewIndex &
                          " explicacion=" & explanation &
                          " recomendacion=" & recommendation)
            sb.AppendLine("  related=" & String.Join("; ", d.RelatedObjects.Select(Function(r) r.ToShortText())))
        Next
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendCenterLinesCompare(sb As StringBuilder,
                                                sheet00 As DftCompareSheetInfo,
                                                sheet01 As DftCompareSheetInfo,
                                                dims01 As List(Of DftCompareDimensionRecord))
        sb.AppendLine("[CENTERLINES_COMPARE]")
        Dim cl00 = If(sheet00 IsNot Nothing, sheet00.CenterLines, New List(Of DftCompareCenterLineRecord)())
        Dim cl01 = If(sheet01 IsNot Nothing, sheet01.CenterLines, New List(Of DftCompareCenterLineRecord)())
        sb.AppendLine("CenterLines 00=" & cl00.Count.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CenterLines 01=" & cl01.Count.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CenterLines añadidas en 01=" & Math.Max(0, cl01.Count - cl00.Count).ToString(CultureInfo.InvariantCulture))
        For Each cl In cl01
            Dim usedByDim = dims01.Any(Function(d) d.UsesCenterLine AndAlso d.RelatedObjects.Any(
                Function(r) String.Equals(r.TypeName, "CenterLine", StringComparison.OrdinalIgnoreCase) AndAlso
                            String.Equals(r.IdText, cl.Index.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)))
            sb.AppendLine("  idx=" & cl.Index &
                          " start=(" & cl.StartX.ToString("0.######", CultureInfo.InvariantCulture) & "," & cl.StartY.ToString("0.######", CultureInfo.InvariantCulture) & ")" &
                          " end=(" & cl.EndX.ToString("0.######", CultureInfo.InvariantCulture) & "," & cl.EndY.ToString("0.######", CultureInfo.InvariantCulture) & ")" &
                          " kp=" & cl.KeyPointCount.ToString(CultureInfo.InvariantCulture) &
                          " layer=" & cl.Layer &
                          " usedByDimension=" & usedByDim.ToString())
        Next
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendCenterMarksCompare(sb As StringBuilder, sheet00 As DftCompareSheetInfo, sheet01 As DftCompareSheetInfo)
        sb.AppendLine("[CENTERMARKS_COMPARE]")
        Dim cm00 = If(sheet00 IsNot Nothing, sheet00.CenterMarks, New List(Of DftCompareCenterMarkRecord)())
        Dim cm01 = If(sheet01 IsNot Nothing, sheet01.CenterMarks, New List(Of DftCompareCenterMarkRecord)())
        sb.AppendLine("CenterMarks 00=" & cm00.Count.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CenterMarks 01=" & cm01.Count.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CenterMarks añadidas en 01=" & Math.Max(0, cm01.Count - cm00.Count).ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendBoltHoleCirclesCompare(sb As StringBuilder,
                                                    sheet00 As DftCompareSheetInfo,
                                                    sheet01 As DftCompareSheetInfo,
                                                    dims01 As List(Of DftCompareDimensionRecord))
        sb.AppendLine("[BOLTHOLECIRCLES_COMPARE]")
        Dim b00 = If(sheet00 IsNot Nothing, sheet00.BoltHoleCircles, New List(Of DftCompareBoltHoleCircleRecord)())
        Dim b01 = If(sheet01 IsNot Nothing, sheet01.BoltHoleCircles, New List(Of DftCompareBoltHoleCircleRecord)())
        sb.AppendLine("BoltHoleCircles 00=" & b00.Count.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("BoltHoleCircles 01=" & b01.Count.ToString(CultureInfo.InvariantCulture))
        For Each b In b01
            Dim linked580 = dims01.Any(Function(d) d.UsesBoltHoleCircle AndAlso Math.Abs(d.ValueMeters - 0.58R) < 0.01R)
            sb.AppendLine("  idx=" & b.Index &
                          " diametroMm=" & b.DiameterMm.ToString("0.##", CultureInfo.InvariantCulture) &
                          " centro=(" & b.CenterX.ToString("0.######", CultureInfo.InvariantCulture) & "," & b.CenterY.ToString("0.######", CultureInfo.InvariantCulture) & ")" &
                          " radio=" & b.RadiusMeters.ToString("0.######", CultureInfo.InvariantCulture) &
                          " linkedDim580=" & linked580.ToString() &
                          " sdkProbable=AddBoltHoleCircleByCenterAndRadius o AddCircularDiameter sobre BoltHoleCircle")
        Next
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendTextBoxCompare(sb As StringBuilder, sheet00 As DftCompareSheetInfo, sheet01 As DftCompareSheetInfo)
        sb.AppendLine("[TEXTBOX_COMPARE]")
        Dim tb00 = If(sheet00 IsNot Nothing, sheet00.TextBoxes, New List(Of DftCompareTextBoxRecord)())
        Dim tb01 = If(sheet01 IsNot Nothing, sheet01.TextBoxes, New List(Of DftCompareTextBoxRecord)())
        sb.AppendLine("TextBoxes 00=" & tb00.Count.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("TextBoxes 01=" & tb01.Count.ToString(CultureInfo.InvariantCulture))
        Dim note00 = FindBridaNote(tb00)
        Dim note01 = FindBridaNote(tb01)
        sb.AppendLine("Nota Brida EMPALMAR en 00=" & If(note00 IsNot Nothing, "SI (" & Truncate(note00.Text, 80) & ")", "NO"))
        sb.AppendLine("Nota Brida EMPALMAR en 01=" & If(note01 IsNot Nothing, "SI (" & Truncate(note01.Text, 80) & ")", "NO"))
        sb.AppendLine("Accion recomendada=No crear si ya existe en 00")
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendMissingItemsPlan(sb As StringBuilder,
                                              dims00 As List(Of DftCompareDimensionRecord),
                                              dims01 As List(Of DftCompareDimensionRecord),
                                              matched As List(Of Tuple(Of DftCompareDimensionRecord, DftCompareDimensionRecord)),
                                              sheet01 As DftCompareSheetInfo)
        sb.AppendLine("[MISSING_ITEMS_PLAN]")
        Dim matched01 = New HashSet(Of Integer)(matched.Select(Function(p) p.Item2.Index))
        Dim priority = 1
        For Each d In dims01.Where(Function(x) Not matched01.Contains(x.Index))
            Dim mode = "experimental"
            Dim deps = New List(Of String)()
            If d.UsesCenterLine Then deps.Add("CenterLine")
            If d.UsesBoltHoleCircle Then deps.Add("BoltHoleCircle")
            If d.UsesDvCircle Then deps.Add("DVCircle2d")
            If d.UsesDvLine Then deps.Add("DVLine2d")
            If d.UsesCenterLine AndAlso (sheet01 Is Nothing OrElse sheet01.CenterLines.Count = 0) Then mode = "NEED_CENTERLINE"
            If d.UsesBoltHoleCircle Then mode = "NEED_BOLTHOLECIRCLE"
            sb.AppendLine("ID=P" & priority.ToString(CultureInfo.InvariantCulture) &
                          " valor=" & FormatDisplayMm(d.ValueMeters, d.TypeCode) &
                          " vista=" & d.PrimaryViewIndex &
                          " sdk=" & InferSdkMethod(d) &
                          " deps=" & String.Join(",", deps) &
                          " prioridad=" & priority.ToString(CultureInfo.InvariantCulture) &
                          " riesgo=" & InferRisk(d) &
                          " confianza=" & InferConfidence(d) &
                          " modo=" & mode)
            priority += 1
        Next
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendSummary(sb As StringBuilder,
                                     sheet00 As DftCompareSheetInfo,
                                     sheet01 As DftCompareSheetInfo,
                                     matched As List(Of Tuple(Of DftCompareDimensionRecord, DftCompareDimensionRecord)),
                                     comErrors As List(Of String),
                                     pendingSdk As List(Of String))
        sb.AppendLine("[SUMMARY]")
        Dim d00 = If(sheet00 IsNot Nothing, sheet00.DimensionCount, 0)
        Dim d01 = If(sheet01 IsNot Nothing, sheet01.DimensionCount, 0)
        Dim matched01 = New HashSet(Of Integer)(matched.Select(Function(p) p.Item2.Index))
        Dim added = If(sheet01 IsNot Nothing, sheet01.Dimensions.Where(Function(x) Not matched01.Contains(x.Index)).Count(), 0)
        Dim matched00 = New HashSet(Of Integer)(matched.Select(Function(p) p.Item1.Index))
        Dim suspicious = If(sheet00 IsNot Nothing, sheet00.Dimensions.Where(Function(x) Not matched00.Contains(x.Index)).Count(), 0)
        sb.AppendLine("Total dimensiones 00=" & d00.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total dimensiones 01=" & d01.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Dimensiones coincidentes=" & matched.Count.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Dimensiones añadidas en 01=" & added.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Dimensiones sospechosas en 00=" & suspicious.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CenterLines añadidas=" & Math.Max(0, If(sheet01 IsNot Nothing, sheet01.CenterLines.Count, 0) - If(sheet00 IsNot Nothing, sheet00.CenterLines.Count, 0)).ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CenterMarks añadidas=" & Math.Max(0, If(sheet01 IsNot Nothing, sheet01.CenterMarks.Count, 0) - If(sheet00 IsNot Nothing, sheet00.CenterMarks.Count, 0)).ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("BoltHoleCircles añadidos=" & Math.Max(0, If(sheet01 IsNot Nothing, sheet01.BoltHoleCircles.Count, 0) - If(sheet00 IsNot Nothing, sheet00.BoltHoleCircles.Count, 0)).ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("TextBoxes añadidos=" & Math.Max(0, If(sheet01 IsNot Nothing, sheet01.TextBoxes.Count, 0) - If(sheet00 IsNot Nothing, sheet00.TextBoxes.Count, 0)).ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Errores COM=" & comErrors.Count.ToString(CultureInfo.InvariantCulture))
        For Each comErrItem In comErrors.Take(20)
            sb.AppendLine("  COM_ERR=" & comErrItem)
        Next
        sb.AppendLine("Pendientes SDK=" & pendingSdk.Count.ToString(CultureInfo.InvariantCulture))
        For Each p In pendingSdk.Distinct().Take(20)
            sb.AppendLine("  PENDIENTE_SDK=" & p)
        Next
    End Sub

    ' --- helpers ---------------------------------------------------------

    Private Shared Function FindPrimarySheet(snap As DftCompareSnapshot) As DftCompareSheetInfo
        If snap Is Nothing OrElse snap.Sheets.Count = 0 Then Return Nothing
        Dim byName = snap.Sheets.FirstOrDefault(Function(s) String.Equals(s.Name, "Hoja1", StringComparison.OrdinalIgnoreCase))
        If byName IsNot Nothing Then Return byName
        Return snap.Sheets.OrderByDescending(Function(s) s.DimensionCount).ThenByDescending(Function(s) s.ViewCount).FirstOrDefault()
    End Function

    Private Shared Function BuildPlanContext(dftPath00 As String,
                                             dftPath01 As String,
                                             snap00 As DftCompareSnapshot,
                                             snap01 As DftCompareSnapshot) As DftFabricationPlanContext
        Dim sheet00 = FindPrimarySheet(snap00)
        Dim sheet01 = FindPrimarySheet(snap01)
        Dim dims00 = If(sheet00 IsNot Nothing, sheet00.Dimensions, New List(Of DftCompareDimensionRecord)())
        Dim dims01 = If(sheet01 IsNot Nothing, sheet01.Dimensions, New List(Of DftCompareDimensionRecord)())
        Dim matched = MatchDimensions(dims00, dims01)
        Dim matched01 = New HashSet(Of Integer)(matched.Select(Function(p) p.Item2.Index))
        Dim matched00 = New HashSet(Of Integer)(matched.Select(Function(p) p.Item1.Index))

        Dim ctx As New DftFabricationPlanContext With {
            .DftPath00 = dftPath00,
            .DftPath01 = dftPath01,
            .SheetName = If(sheet01 IsNot Nothing, sheet01.Name, If(sheet00 IsNot Nothing, sheet00.Name, String.Empty)),
            .CenterLines00Count = If(sheet00 IsNot Nothing, sheet00.CenterLines.Count, 0),
            .CenterLines01Count = If(sheet01 IsNot Nothing, sheet01.CenterLines.Count, 0),
            .BoltHoleCircles00Count = If(sheet00 IsNot Nothing, sheet00.BoltHoleCircles.Count, 0),
            .BoltHoleCircles01Count = If(sheet01 IsNot Nothing, sheet01.BoltHoleCircles.Count, 0),
            .BridaNoteExistsIn00 = FindBridaNote(If(sheet00 IsNot Nothing, sheet00.TextBoxes, New List(Of DftCompareTextBoxRecord)())) IsNot Nothing
        }

        If sheet01 IsNot Nothing Then
            For Each v In sheet01.Views
                ctx.Views01.Add(New DftFabricationViewInfo With {
                    .Index = v.Index,
                    .Name = v.Name,
                    .RangeText = v.RangeText,
                    .ScaleFactor = v.ScaleFactor
                })
            Next
            For Each cl In sheet01.CenterLines
                ctx.CenterLines01.Add(New DftFabricationCenterLineInfo With {
                    .Index = cl.Index,
                    .StartX = cl.StartX,
                    .StartY = cl.StartY,
                    .EndX = cl.EndX,
                    .EndY = cl.EndY,
                    .RangeText = cl.RangeText,
                    .KeyPointCount = cl.KeyPointCount
                })
            Next
            For Each b In sheet01.BoltHoleCircles
                ctx.BoltHoleCircles01.Add(New DftFabricationBoltHoleCircleInfo With {
                    .Index = b.Index,
                    .CenterX = b.CenterX,
                    .CenterY = b.CenterY,
                    .RadiusMeters = b.RadiusMeters,
                    .DiameterMm = b.DiameterMm,
                    .RangeText = b.RangeText
                })
            Next
        End If

        For Each d In dims01.Where(Function(x) Not matched01.Contains(x.Index))
            ctx.AddedDimensions.Add(MapDimensionInfo(d))
        Next
        For Each d In dims00.Where(Function(x) Not matched00.Contains(x.Index))
            ctx.SuspiciousDimensions00.Add(MapDimensionInfo(d))
        Next
        Return ctx
    End Function

    Private Shared Function MapDimensionInfo(d As DftCompareDimensionRecord) As DftFabricationDimensionInfo
        Dim info As New DftFabricationDimensionInfo With {
            .Index = d.Index,
            .TypeCode = d.TypeCode,
            .ValueMeters = d.ValueMeters,
            .RangeText = d.RangeText,
            .TrackDistance = d.TrackDistance,
            .PrimaryViewIndex = d.PrimaryViewIndex,
            .UsesCenterLine = d.UsesCenterLine,
            .UsesBoltHoleCircle = d.UsesBoltHoleCircle,
            .UsesDvLine = d.UsesDvLine,
            .UsesDvCircle = d.UsesDvCircle
        }
        For Each r In d.RelatedObjects
            info.RelatedObjects.Add(New DftFabricationRelatedInfo With {
                .TypeName = r.TypeName,
                .IdText = r.IdText,
                .KeyPoint = r.KeyPoint,
                .X = r.X,
                .Y = r.Y,
                .Z = r.Z
            })
        Next
        Return info
    End Function

    Private Shared Function BuildDimensionMatchKey(d As DftCompareDimensionRecord) As String
        Dim rel = String.Join("|", d.RelatedObjects.Select(Function(r) r.TypeName & "#" & r.IdText).OrderBy(Function(x) x))
        Return d.TypeCode & "@" & Math.Round(d.ValueMeters, 6).ToString(CultureInfo.InvariantCulture) & "@" & d.PrimaryViewIndex & "@" & rel
    End Function

    Private Shared Function InferViewIndexFromRelated(related As List(Of DftCompareRelatedRecord)) As Integer
        For Each r In related
            If r.TypeName.IndexOf("DrawingView", StringComparison.OrdinalIgnoreCase) >= 0 Then
                Dim n As Integer = 0
                If Integer.TryParse(r.IdText, NumberStyles.Integer, CultureInfo.InvariantCulture, n) Then Return n
            End If
        Next
        Return 0
    End Function

    Private Shared Function InferSdkMethod(d As DftCompareDimensionRecord) As String
        If d.UsesBoltHoleCircle Then Return "Dimensions.AddCircularDiameter sobre BoltHoleCircle"
        If IsDiameterType(d.TypeCode) Then Return "Dimensions.AddCircularDiameter o AddRadialDiameter"
        If d.UsesCenterLine Then Return "Dimensions.AddDistanceBetweenObjects (CenterLine, CenterLine|Reference)"
        Return "Dimensions.AddDistanceBetweenObjects"
    End Function

    Private Shared Function InferConfidence(d As DftCompareDimensionRecord) As String
        If d.UsesCenterLine OrElse d.UsesBoltHoleCircle Then Return "ALTA"
        If d.UsesDvLine OrElse d.UsesDvCircle Then Return "MEDIA"
        Return "BAJA"
    End Function

    Private Shared Function InferRisk(d As DftCompareDimensionRecord) As String
        If d.UsesCenterLine Then Return "MEDIO (requiere centerlines previas)"
        If d.UsesBoltHoleCircle Then Return "ALTO (BoltHoleCircle manual)"
        If Math.Abs(d.ValueMeters - 0.01R) < 0.002R Then Return "MEDIO (cota pequeña 10mm)"
        Return "BAJO"
    End Function

    Private Shared Function IsDiameterType(typeCode As String) As Boolean
        Return typeCode = "4" OrElse typeCode = "5"
    End Function

    Private Shared Function FormatDisplayMm(valueMeters As Double, typeCode As String) As String
        Dim mm = valueMeters * 1000.0R
        If IsDiameterType(typeCode) Then Return "Ø" & mm.ToString("0.##", CultureInfo.InvariantCulture)
        Return mm.ToString("0.##", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function ClassifyViewPair(v00 As DftCompareViewRecord, v01 As DftCompareViewRecord) As String
        If v00 Is Nothing OrElse v01 Is Nothing Then Return "NO_MATCH"
        If v00.DvLinesCount = v01.DvLinesCount AndAlso v00.DvArcsCount = v01.DvArcsCount AndAlso
           v00.DvCirclesCount = v01.DvCirclesCount AndAlso Math.Abs(v00.ScaleFactor - v01.ScaleFactor) < 0.0001R AndAlso
           String.Equals(v00.RangeText, v01.RangeText, StringComparison.OrdinalIgnoreCase) Then
            Return "EQUIVALENTE"
        End If
        If v00.DvLinesCount = v01.DvLinesCount AndAlso v00.DvArcsCount = v01.DvArcsCount AndAlso v00.DvCirclesCount = v01.DvCirclesCount Then
            Return "DISTINTA"
        End If
        Return "DISTINTA"
    End Function

    Private Shared Function CompareRangeDelta(v00 As DftCompareViewRecord, v01 As DftCompareViewRecord) As String
        If v00 Is Nothing OrElse v01 Is Nothing Then Return "N/A"
        If String.Equals(v00.RangeText, v01.RangeText, StringComparison.OrdinalIgnoreCase) Then Return "0"
        Return "delta>0"
    End Function

    Private Shared Function CompareScaleDelta(v00 As DftCompareViewRecord, v01 As DftCompareViewRecord) As String
        If v00 Is Nothing OrElse v01 Is Nothing Then Return "N/A"
        Return Math.Abs(v00.ScaleFactor - v01.ScaleFactor).ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function FindBridaNote(boxes As List(Of DftCompareTextBoxRecord)) As DftCompareTextBoxRecord
        Return boxes.FirstOrDefault(Function(t) Not String.IsNullOrWhiteSpace(t.Text) AndAlso
            t.Text.IndexOf("Brida", StringComparison.OrdinalIgnoreCase) >= 0 AndAlso
            t.Text.IndexOf("EMPALMAR", StringComparison.OrdinalIgnoreCase) >= 0)
    End Function

    Private Shared Function TryGetDvLinePoint(ln As Object, isStart As Boolean, ByRef x As Double, ByRef y As Double,
                                              comErrors As List(Of String), pendingSdk As List(Of String)) As Boolean
        If ln Is Nothing Then Return False
        Try
            If TypeOf ln Is DVLine2d Then
                Dim line = CType(ln, DVLine2d)
                If isStart Then line.GetStartPoint(x, y) Else line.GetEndPoint(x, y)
                Return True
            End If
        Catch ex As Exception
            comErrors.Add("DVLine2d GetStart/EndPoint: " & ex.Message)
        End Try
        MarkPendingSdk(pendingSdk, "DVLine2d.GetStartPoint/GetEndPoint")
        Return False
    End Function

    Private Shared Function TryGetDvCenter(obj As Object, ByRef x As Double, ByRef y As Double,
                                           comErrors As List(Of String), pendingSdk As List(Of String)) As Boolean
        If obj Is Nothing Then Return False
        Try
            If TypeOf obj Is DVCircle2d Then
                CType(obj, DVCircle2d).GetCenterPoint(x, y)
                Return True
            End If
            If TypeOf obj Is DVArc2d Then
                CType(obj, DVArc2d).GetCenterPoint(x, y)
                Return True
            End If
        Catch ex As Exception
            comErrors.Add("GetCenterPoint: " & ex.Message)
        End Try
        MarkPendingSdk(pendingSdk, "DVCircle2d/DVArc2d.GetCenterPoint")
        Return False
    End Function

    Private Shared Function TryGetReferenceKey(obj As Object, pendingSdk As List(Of String)) As String
        MarkPendingSdk(pendingSdk, "DVLine2d.GetReferenceKey (firma distinta en SDK local)")
        Return "PENDIENTE_SDK"
    End Function

    Private Shared Sub MarkPendingSdk(pendingSdk As List(Of String), item As String)
        If pendingSdk Is Nothing OrElse String.IsNullOrWhiteSpace(item) Then Return
        If Not pendingSdk.Contains(item) Then pendingSdk.Add(item)
    End Sub

    Private Shared Function TryReadVersion(app As Application) As String
        Try
            Return Convert.ToString(CallByName(app, "Version", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Sub ConnectSolidEdge(ByRef app As Application, ByRef createdByUs As Boolean, logger As AppLogger)
        app = Nothing
        createdByUs = False
        Try
            app = CType(Marshal.GetActiveObject("SolidEdge.Application"), Application)
        Catch
            Dim t = Type.GetTypeFromProgID("SolidEdge.Application")
            If t IsNot Nothing Then
                app = CType(Activator.CreateInstance(t), Application)
                createdByUs = True
            End If
        End Try
        If app IsNot Nothing Then
            Try : app.Visible = True : Catch : End Try
            Try : app.DisplayAlerts = False : Catch : End Try
            logger?.Log("[DFT][COMPARE] Conectado a Solid Edge.")
        End If
    End Sub

    Private Shared Function SafeCount(obj As Object) As Integer
        If obj Is Nothing Then Return 0
        Try
            Return CInt(CallByName(obj, "Count", CallType.Get))
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function SafeCountCollection(dft As DraftDocument, member As String, comErrors As List(Of String)) As Integer
        Try
            Return SafeCount(CallByName(dft, member, CallType.Get))
        Catch ex As Exception
            comErrors.Add(member & ": " & ex.Message)
            Return 0
        End Try
    End Function

    Private Shared Function SafeGet(obj As Object, member As String, comErrors As List(Of String)) As Object
        Try
            Return CallByName(obj, member, CallType.Get)
        Catch ex As Exception
            comErrors.Add(member & ": " & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Shared Function SafeRead(reader As Func(Of String), comErrors As List(Of String), context As String) As String
        Try
            Return reader.Invoke()
        Catch ex As Exception
            comErrors.Add(context & ": " & ex.Message)
            Return String.Empty
        End Try
    End Function

    Private Shared Function CallByNameSafe(obj As Object, member As String) As Object
        If obj Is Nothing Then Return Nothing
        Try
            Return CallByName(obj, member, CallType.Get)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function SafeToString(v As Object) As String
        If v Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(v, CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function SafeToDouble(v As Object) As Double
        If v Is Nothing Then Return 0R
        Try
            Return Convert.ToDouble(v, CultureInfo.InvariantCulture)
        Catch
            Return 0R
        End Try
    End Function

    Private Shared Function FirstNonEmpty(ParamArray values() As String) As String
        If values Is Nothing Then Return String.Empty
        For Each value In values
            If Not String.IsNullOrWhiteSpace(value) Then Return value
        Next
        Return String.Empty
    End Function

    Private Shared Function ReadLayerName(obj As Object) As String
        Try
            Dim layerObj = CallByNameSafe(obj, "Layer")
            Return SafeToString(CallByNameSafe(layerObj, "Name"))
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function ReadStyleName(obj As Object) As String
        Try
            Dim styleObj = CallByNameSafe(obj, "Style")
            Return SafeToString(CallByNameSafe(styleObj, "Name"))
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function TryGetRangeString(obj As Object) As String
        If obj Is Nothing Then Return String.Empty
        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            CallByName(obj, "Range", CallType.Method, x1, y1, x2, y2)
            Return String.Format(CultureInfo.InvariantCulture,
                "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})", x1, y1, x2, y2)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function TryGetViewRangeString(dv As DrawingView) As String
        If dv Is Nothing Then Return String.Empty
        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            dv.Range(x1, y1, x2, y2)
            Return String.Format(CultureInfo.InvariantCulture,
                "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})", x1, y1, x2, y2)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function Truncate(s As String, maxLen As Integer) As String
        If String.IsNullOrEmpty(s) Then Return String.Empty
        s = s.Replace(vbCr, " ").Replace(vbLf, " ").Trim()
        If s.Length <= maxLen Then Return s
        Return s.Substring(0, maxLen) & "…"
    End Function

    Private Shared Sub TryReleaseComObject(obj As Object)
        If obj Is Nothing Then Return
        Try
            If Marshal.IsComObject(obj) Then Marshal.ReleaseComObject(obj)
        Catch
        End Try
    End Sub

    ' --- modelos internos ------------------------------------------------

    Private Class DftCompareSnapshot
        Public Property Label As String
        Public Property FileName As String
        Public Property FullName As String
        Public Property SheetCount As Integer
        Public Property TableCount As Integer
        Public Property PartsListCount As Integer
        Public Property Sheets As New List(Of DftCompareSheetInfo)()
    End Class

    Private Class DftCompareSheetInfo
        Public Property Index As Integer
        Public Property Name As String
        Public Property ViewCount As Integer
        Public Property DimensionCount As Integer
        Public Property Views As New List(Of DftCompareViewRecord)()
        Public Property Dimensions As New List(Of DftCompareDimensionRecord)()
        Public Property CenterLines As New List(Of DftCompareCenterLineRecord)()
        Public Property CenterMarks As New List(Of DftCompareCenterMarkRecord)()
        Public Property BoltHoleCircles As New List(Of DftCompareBoltHoleCircleRecord)()
        Public Property TextBoxes As New List(Of DftCompareTextBoxRecord)()
    End Class

    Private Class DftCompareViewRecord
        Public Property Index As Integer
        Public Property Name As String
        Public Property ScaleFactor As Double
        Public Property RangeText As String
        Public Property DvLinesCount As Integer
        Public Property DvArcsCount As Integer
        Public Property DvCirclesCount As Integer
        Public Property GeometryLines As New List(Of String)()
        Public Property GeometryArcs As New List(Of String)()
        Public Property GeometryCircles As New List(Of String)()
    End Class

    Private Class DftCompareDimensionRecord
        Public Property Index As Integer
        Public Property TypeCode As String
        Public Property ValueMeters As Double
        Public Property DisplayValue As String
        Public Property Style As String
        Public Property Layer As String
        Public Property RangeText As String
        Public Property TrackDistance As Double
        Public Property MeasurementAxisEx As String
        Public Property ProjectionLineAngle1 As String
        Public Property ProjectionLineAngle2 As String
        Public Property Status As String
        Public Property RelatedCount As Integer
        Public Property RelatedObjects As New List(Of DftCompareRelatedRecord)()
        Public Property PrimaryViewIndex As Integer
        Public Property UsesCenterLine As Boolean
        Public Property UsesBoltHoleCircle As Boolean
        Public Property UsesDvLine As Boolean
        Public Property UsesDvCircle As Boolean
        Public Property MatchKey As String
    End Class

    Private Class DftCompareRelatedRecord
        Public Property TypeName As String
        Public Property IdText As String
        Public Property KeyPoint As Boolean
        Public Property X As Double
        Public Property Y As Double
        Public Property Z As Double

        Public Function ToShortText() As String
            Return TypeName & "#" & IdText & " kp=" & KeyPoint.ToString() &
                   " (" & X.ToString("0.######", CultureInfo.InvariantCulture) & "," &
                   Y.ToString("0.######", CultureInfo.InvariantCulture) & ")"
        End Function
    End Class

    Private Class DftCompareCenterLineRecord
        Public Property Index As Integer
        Public Property SheetName As String
        Public Property StartX As Double
        Public Property StartY As Double
        Public Property EndX As Double
        Public Property EndY As Double
        Public Property KeyPointCount As Integer
        Public Property Layer As String
        Public Property Style As String
        Public Property RangeText As String
    End Class

    Private Class DftCompareCenterMarkRecord
        Public Property Index As Integer
        Public Property SheetName As String
        Public Property RangeText As String
        Public Property Layer As String
        Public Property Style As String
    End Class

    Private Class DftCompareBoltHoleCircleRecord
        Public Property Index As Integer
        Public Property SheetName As String
        Public Property CenterX As Double
        Public Property CenterY As Double
        Public Property RadiusMeters As Double
        Public Property DiameterMm As Double
        Public Property RangeText As String
    End Class

    Private Class DftCompareTextBoxRecord
        Public Property Index As Integer
        Public Property SheetName As String
        Public Property Name As String
        Public Property Text As String
        Public Property RangeText As String
    End Class
End Class

Public Class DftCompareRunResult
    Public Property CompareLogPath As String
    Public Property PlanLogPath As String
    Public Property Plan As DftFabricationPlanResult
    Public Property DftPath00 As String
End Class
