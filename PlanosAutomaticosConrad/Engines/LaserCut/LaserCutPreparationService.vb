Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq

Public Class LaserCutPreparationService
    Public Const LaserOutputSubfolder As String = "Corte Laser"
    Private Const LaserModelsSubfolder As String = "piezas 3d"
    Private Const LaserDraftsSubfolder As String = "planos DFT"
    Private Const BendListFileName As String = "Piezas a plegar.txt"

    Private ReadOnly _logger As AppLogger

    Public Sub New(logger As AppLogger)
        _logger = logger
    End Sub

    Public Sub Log(message As String)
        If _logger IsNot Nothing Then _logger.Log(message)
    End Sub

    Public Function BuildPieceListFromComponentItems(items As IEnumerable(Of AssemblyComponentItem), outputFolder As String) As List(Of LaserCutPieceInfo)
        Dim pieces As New Dictionary(Of String, LaserCutPieceInfo)(StringComparer.OrdinalIgnoreCase)
        If items Is Nothing Then Return New List(Of LaserCutPieceInfo)()

        For Each it In items
            If it Is Nothing OrElse String.IsNullOrWhiteSpace(it.FullPath) Then Continue For
            If String.Equals(it.Kind, "ASM", StringComparison.OrdinalIgnoreCase) Then Continue For
            If Not String.Equals(it.Kind, "PAR", StringComparison.OrdinalIgnoreCase) AndAlso
               Not String.Equals(it.Kind, "PSM", StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim fullPath As String = it.FullPath.Trim()
            If LaserCutPartFilters.ShouldExcludeFile(fullPath) Then
                Log("[LASER][FILTER][EXCLUDE] file=" & Path.GetFileName(fullPath))
                Continue For
            End If

            If pieces.ContainsKey(fullPath) Then
                pieces(fullPath).Quantity += Math.Max(1, it.OccurrenceCount)
                Continue For
            End If

            Dim isPsm As Boolean = String.Equals(it.Kind, "PSM", StringComparison.OrdinalIgnoreCase)
            Dim info As New LaserCutPieceInfo With {
                .Include = True,
                .FilePath = fullPath,
                .FileName = Path.GetFileName(fullPath),
                .FileNameNoExt = Path.GetFileNameWithoutExtension(fullPath),
                .FileType = If(isPsm, "PSM", "PAR"),
                .Quantity = Math.Max(1, it.OccurrenceCount),
                .IsSheetMetal = isPsm,
                .Status = "Falta espesor",
                .Notes = "Indique espesor y material"
            }
            info.SourceDftPath = ResolveExistingPieceDraftPath(info, outputFolder)
            pieces(fullPath) = info
            Log("[LASER][PIECE][ADD] file=" & info.FileName)
        Next

        Return pieces.Values.OrderBy(Function(p) p.FileNameNoExt, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Public Function BuildHardwareListFromComponentItems(items As IEnumerable(Of AssemblyComponentItem)) As List(Of AssemblyHardwareItem)
        Dim hardware As New Dictionary(Of String, AssemblyHardwareItem)(StringComparer.OrdinalIgnoreCase)
        If items Is Nothing Then Return New List(Of AssemblyHardwareItem)()

        For Each it In items
            If it Is Nothing OrElse String.IsNullOrWhiteSpace(it.FullPath) Then Continue For
            If String.Equals(it.Kind, "ASM", StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim category As String = LaserCutPartFilters.ClassifyHardwareCategory(it.FullPath)
            If String.IsNullOrWhiteSpace(category) Then Continue For

            If hardware.ContainsKey(it.FullPath) Then
                hardware(it.FullPath).Quantity += Math.Max(1, it.OccurrenceCount)
                Continue For
            End If

            hardware(it.FullPath) = New AssemblyHardwareItem With {
                .Category = category,
                .FilePath = it.FullPath,
                .FileName = Path.GetFileName(it.FullPath),
                .FileNameNoExt = Path.GetFileNameWithoutExtension(it.FullPath),
                .Kind = it.Kind,
                .Quantity = Math.Max(1, it.OccurrenceCount),
                .SizeSpec = LaserCutPartFilters.TryParseSizeSpec(it.FullPath),
                .Notes = ""
            }
        Next

        Return hardware.Values.OrderBy(Function(h) h.Category, StringComparer.OrdinalIgnoreCase).
            ThenBy(Function(h) h.FileNameNoExt, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Public Sub FillThicknessesFromDraftsAndModels(pieces As IList(Of LaserCutPieceInfo), outputFolder As String, showSolidEdge As Boolean)
        If pieces Is Nothing Then Return
        For Each p In pieces
            If p Is Nothing Then Continue For
            Dim dftPath As String = ResolveExistingPieceDraftPath(p, outputFolder)
            If Not String.IsNullOrWhiteSpace(dftPath) Then
                Try
                    Dim dftData As DrawingMetadataInput = Nothing
                    If DrawingMetadataService.TryLoadMetadataFromDraftPath(dftPath, showSolidEdge, _logger, dftData) AndAlso dftData IsNot Nothing Then
                        ApplyThicknessFromMetadata(p, dftData.Espesor)
                        ApplyMaterialFromMetadata(p, dftData.Material)
                    End If
                Catch ex As Exception
                    Log("[LASER][META][DFT][WARN] file=" & p.FileName & " " & ex.Message)
                End Try
            End If

            If (p.ThicknessMm.HasValue AndAlso p.ThicknessMm.Value > 0) AndAlso Not String.IsNullOrWhiteSpace(p.Material) Then
                Continue For
            End If

            Try
                Dim modelData As DrawingMetadataInput = Nothing
                If DrawingMetadataService.TryLoadMetadataFromModelFile(p.FilePath, showSolidEdge, _logger, modelData) AndAlso modelData IsNot Nothing Then
                    ApplyThicknessFromMetadata(p, modelData.Espesor)
                    ApplyMaterialFromMetadata(p, modelData.Material)
                End If
            Catch ex As Exception
                Log("[LASER][META][MODEL][WARN] file=" & p.FileName & " " & ex.Message)
            End Try
        Next
    End Sub

    Public Function PrepareLaserDocumentation(pieces As IList(Of LaserCutPieceInfo),
                                              hardware As IList(Of AssemblyHardwareItem),
                                              outputFolder As String,
                                              sourceAsmPath As String) As LaserCutGenerateResult
        Dim result As New LaserCutGenerateResult()
        If pieces Is Nothing OrElse pieces.Count = 0 Then
            result.ErrorMessage = "No hay piezas de corte láser cargadas."
            Return result
        End If
        If String.IsNullOrWhiteSpace(outputFolder) Then
            result.ErrorMessage = "No hay carpeta de salida."
            Return result
        End If

        Dim outDir As String = outputFolder.Trim()
        Directory.CreateDirectory(outDir)
        Directory.CreateDirectory(Path.Combine(outDir, LaserModelsSubfolder))
        Directory.CreateDirectory(Path.Combine(outDir, LaserDraftsSubfolder))

        CopyIncludedAssets(pieces, outputFolder, outDir)
        result.ExcelListPath = LaserCutPieceListExport.SaveExcelCompatibleList(outDir, pieces, sourceAsmPath, AddressOf Log)
        If hardware IsNot Nothing AndAlso hardware.Count > 0 Then
            result.HardwareListPath = AssemblyHardwareListExport.SaveExcelCompatibleList(outDir, hardware, sourceAsmPath, AddressOf Log)
        End If
        result.BendListPath = SaveBendList(outDir, pieces)
        result.OutputFolder = outDir
        result.Success = True
        Return result
    End Function

    Private Sub CopyIncludedAssets(pieces As IList(Of LaserCutPieceInfo), outputFolder As String, laserOutDir As String)
        Dim dir3d As String = Path.Combine(laserOutDir, LaserModelsSubfolder)
        Dim dirDft As String = Path.Combine(laserOutDir, LaserDraftsSubfolder)
        For Each p In pieces
            If p Is Nothing OrElse Not p.Include Then Continue For
            TryCopyFile(p.FilePath, dir3d, "[LASER][COPY][3D]")
            Dim dftPath As String = ResolveExistingPieceDraftPath(p, outputFolder)
            If Not String.IsNullOrWhiteSpace(dftPath) Then
                TryCopyFile(dftPath, dirDft, "[LASER][COPY][DFT]")
            End If
        Next
    End Sub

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
        Log("[LASER][BEND_LIST][SAVE] path=" & outputPath)
        Return outputPath
    End Function

    Private Sub TryCopyFile(sourcePath As String, destDir As String, logPrefix As String)
        If String.IsNullOrWhiteSpace(sourcePath) OrElse Not File.Exists(sourcePath) Then Return
        Directory.CreateDirectory(destDir)
        Dim destPath As String = Path.Combine(destDir, Path.GetFileName(sourcePath))
        If String.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase) Then Return
        File.Copy(sourcePath, destPath, overwrite:=True)
        Log(logPrefix & " " & sourcePath & " -> " & destPath)
    End Sub

    Private Sub ApplyThicknessFromMetadata(piece As LaserCutPieceInfo, thicknessText As String)
        If piece Is Nothing OrElse String.IsNullOrWhiteSpace(thicknessText) Then Return
        Dim parsed = TryParseThicknessMm(thicknessText)
        If parsed.HasValue AndAlso parsed.Value > 0 Then
            piece.ThicknessMm = parsed.Value
            piece.ThicknessText = parsed.Value.ToString("0.###", CultureInfo.InvariantCulture)
            If String.Equals(piece.Status, "Falta espesor", StringComparison.OrdinalIgnoreCase) Then piece.Status = "Listo"
        ElseIf String.IsNullOrWhiteSpace(piece.ThicknessText) Then
            piece.ThicknessText = thicknessText.Trim()
        End If
    End Sub

    Private Sub ApplyMaterialFromMetadata(piece As LaserCutPieceInfo, materialText As String)
        If piece Is Nothing OrElse String.IsNullOrWhiteSpace(materialText) Then Return
        If String.IsNullOrWhiteSpace(piece.Material) Then piece.Material = materialText.Trim()
    End Sub

    Public Shared Function TryParseThicknessMm(text As String) As Double?
        If String.IsNullOrWhiteSpace(text) Then Return Nothing
        Dim normalized As String = text.Trim().ToLowerInvariant().Replace("mm", "").Trim().Replace(","c, "."c)
        Dim value As Double = 0
        If Double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, value) Then Return value
        Return Nothing
    End Function

    Public Shared Function ResolveExistingPieceDraftPath(piece As LaserCutPieceInfo, outputFolder As String) As String
        If piece Is Nothing Then Return ""
        If Not String.IsNullOrWhiteSpace(piece.SourceDftPath) AndAlso File.Exists(piece.SourceDftPath) Then Return piece.SourceDftPath
        If String.IsNullOrWhiteSpace(outputFolder) Then Return ""

        Dim stem As String = Path.GetFileNameWithoutExtension(piece.FilePath)
        Dim direct As String = Path.Combine(outputFolder, stem & ".dft")
        If File.Exists(direct) Then Return direct

        Dim numbered = Directory.GetFiles(outputFolder, stem & "_*.dft", SearchOption.TopDirectoryOnly).
            OrderByDescending(Function(f) File.GetLastWriteTimeUtc(f)).
            ToList()
        If numbered.Count > 0 Then Return numbered(0)

        Dim anyMatch = Directory.GetFiles(outputFolder, stem & "*.dft", SearchOption.TopDirectoryOnly).
            OrderByDescending(Function(f) File.GetLastWriteTimeUtc(f)).
            ToList()
        If anyMatch.Count > 0 Then Return anyMatch(0)

        Return ""
    End Function
End Class
