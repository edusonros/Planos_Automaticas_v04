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

    Public Function BuildPieceListFromComponentItems(items As IEnumerable(Of AssemblyComponentItem),
                                                     outputFolder As String,
                                                     Optional excludeKeywords As IEnumerable(Of String) = Nothing,
                                                     Optional sourceAsmPath As String = Nothing,
                                                     Optional applyIncludeFilters As Boolean = True,
                                                     Optional dftSearchRoot As String = Nothing) As List(Of LaserCutPieceInfo)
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
            If Not String.IsNullOrWhiteSpace(sourceAsmPath) Then
                info.SourceAssemblyPaths = New List(Of String) From {sourceAsmPath.Trim()}
            End If
            info.SourceDftPath = LaserCutDraftPathResolver.Resolve(info, dftSearchRoot, outputFolder)
            If Not String.IsNullOrWhiteSpace(info.SourceDftPath) Then
                Log("[LASER][DFT][FOUND] file=" & info.FileName & " dft=" & info.SourceDftPath)
            End If
            pieces(fullPath) = info
            Log("[LASER][PIECE][ADD] file=" & info.FileName)
        Next

        Dim list = pieces.Values.OrderBy(Function(p) p.FileNameNoExt, StringComparer.OrdinalIgnoreCase).ToList()
        If applyIncludeFilters Then
            Dim filteredCount As Integer = LaserCutPartFilters.ApplyIncludeFilters(list, excludeKeywords, AddressOf Log)
            If filteredCount > 0 Then
                Log("[LASER][FILTER][SUMMARY] desmarcadas=" & filteredCount.ToString(CultureInfo.InvariantCulture))
            End If
        End If
        Return list
    End Function

    ''' <summary>Fusiona piezas de varios ASM. Con groupByFileName suma cantidades si el archivo se llama igual.</summary>
    Public Function MergePieceListsFromAssemblies(pieceListsByAsm As IEnumerable(Of KeyValuePair(Of String, List(Of LaserCutPieceInfo))),
                                                  excludeKeywords As IEnumerable(Of String),
                                                  Optional groupByFileName As Boolean = False) As List(Of LaserCutPieceInfo)
        Dim merged As New Dictionary(Of String, LaserCutPieceInfo)(StringComparer.OrdinalIgnoreCase)
        If pieceListsByAsm Is Nothing Then Return New List(Of LaserCutPieceInfo)()

        For Each entry In pieceListsByAsm
            Dim asmPath As String = If(entry.Key, "").Trim()
            Dim list = entry.Value
            If list Is Nothing Then Continue For

            For Each piece In list
                If piece Is Nothing OrElse String.IsNullOrWhiteSpace(piece.FilePath) Then Continue For

                Dim key As String = ResolveLaserPieceGroupingKey(piece.FilePath, groupByFileName)
                If String.IsNullOrWhiteSpace(key) Then Continue For

                If merged.ContainsKey(key) Then
                    Dim target = merged(key)
                    target.Quantity += Math.Max(1, piece.Quantity)
                    MergeSourceAssemblyPath(target, asmPath)
                    MergePieceMetadata(target, piece)
                    If groupByFileName AndAlso
                       Not String.Equals(target.FilePath, piece.FilePath, StringComparison.OrdinalIgnoreCase) Then
                        AppendGroupedPathNote(target, piece.FilePath)
                    End If
                Else
                    Dim clone As LaserCutPieceInfo = ClonePieceForMerge(piece)
                    MergeSourceAssemblyPath(clone, asmPath)
                    merged(key) = clone
                End If
            Next
        Next

        Dim result = merged.Values.
            OrderByDescending(Function(p) p.Quantity).
            ThenByDescending(Function(p) p.AssemblyHitCount).
            ThenBy(Function(p) p.FileNameNoExt, StringComparer.OrdinalIgnoreCase).
            ToList()

        If groupByFileName Then
            For Each piece In result
                If piece Is Nothing Then Continue For
                If piece.Quantity > 1 AndAlso If(piece.Notes, "").IndexOf("Cantidad agrupada", StringComparison.OrdinalIgnoreCase) < 0 Then
                    piece.Notes = AppendNote(piece.Notes, "Cantidad agrupada=" & piece.Quantity.ToString(CultureInfo.InvariantCulture))
                End If
            Next
            Log("[LASER][MERGE][GROUP] modo=nombre_archivo piezas=" & result.Count.ToString(CultureInfo.InvariantCulture))
        End If

        Dim filteredCount As Integer = LaserCutPartFilters.ApplyIncludeFilters(result, excludeKeywords, AddressOf Log)
        Dim commonCount As Integer = result.Where(Function(p) p.IsCommonAcrossAssemblies()).Count()
        Log("[LASER][MERGE][SUMMARY] piezas=" & result.Count.ToString(CultureInfo.InvariantCulture) &
            " comunes=" & commonCount.ToString(CultureInfo.InvariantCulture) &
            " desmarcadas=" & filteredCount.ToString(CultureInfo.InvariantCulture))
        Return result
    End Function

    Private Shared Function ResolveLaserPieceGroupingKey(fullPath As String, groupByFileName As Boolean) As String
        If String.IsNullOrWhiteSpace(fullPath) Then Return String.Empty
        If groupByFileName Then
            Return Path.GetFileName(fullPath.Trim()).ToLowerInvariant()
        End If
        Return fullPath.Trim()
    End Function

    Private Shared Sub AppendGroupedPathNote(target As LaserCutPieceInfo, alternatePath As String)
        If target Is Nothing OrElse String.IsNullOrWhiteSpace(alternatePath) Then Return
        Dim marker As String = "También en: " & alternatePath
        If If(target.Notes, "").IndexOf(alternatePath, StringComparison.OrdinalIgnoreCase) >= 0 Then Return
        target.Notes = AppendNote(target.Notes, marker)
    End Sub

    Private Shared Function AppendNote(existing As String, addition As String) As String
        If String.IsNullOrWhiteSpace(addition) Then Return If(existing, "")
        If String.IsNullOrWhiteSpace(existing) Then Return addition
        Return existing & " | " & addition
    End Function

    Public Function MergeHardwareLists(lists As IEnumerable(Of List(Of AssemblyHardwareItem))) As List(Of AssemblyHardwareItem)
        Dim merged As New Dictionary(Of String, AssemblyHardwareItem)(StringComparer.OrdinalIgnoreCase)
        If lists Is Nothing Then Return New List(Of AssemblyHardwareItem)()

        For Each list In lists
            If list Is Nothing Then Continue For
            For Each item In list
                If item Is Nothing OrElse String.IsNullOrWhiteSpace(item.FilePath) Then Continue For
                If merged.ContainsKey(item.FilePath) Then
                    merged(item.FilePath).Quantity += Math.Max(1, item.Quantity)
                Else
                    merged(item.FilePath) = New AssemblyHardwareItem With {
                        .Category = item.Category,
                        .FilePath = item.FilePath,
                        .FileName = item.FileName,
                        .FileNameNoExt = item.FileNameNoExt,
                        .Kind = item.Kind,
                        .Quantity = Math.Max(1, item.Quantity),
                        .SizeSpec = item.SizeSpec,
                        .Notes = item.Notes
                    }
                End If
            Next
        Next

        Return merged.Values.OrderBy(Function(h) h.Category, StringComparer.OrdinalIgnoreCase).
            ThenBy(Function(h) h.FileNameNoExt, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Private Shared Sub MergeSourceAssemblyPath(piece As LaserCutPieceInfo, asmPath As String)
        If piece Is Nothing OrElse String.IsNullOrWhiteSpace(asmPath) Then Return
        If piece.SourceAssemblyPaths Is Nothing Then piece.SourceAssemblyPaths = New List(Of String)()
        If Not piece.SourceAssemblyPaths.Any(Function(p) String.Equals(p, asmPath, StringComparison.OrdinalIgnoreCase)) Then
            piece.SourceAssemblyPaths.Add(asmPath)
        End If
    End Sub

    Private Shared Sub MergePieceMetadata(target As LaserCutPieceInfo, source As LaserCutPieceInfo)
        If target Is Nothing OrElse source Is Nothing Then Return
        If String.IsNullOrWhiteSpace(target.Material) AndAlso Not String.IsNullOrWhiteSpace(source.Material) Then
            target.Material = source.Material
        End If
        If (Not target.ThicknessMm.HasValue OrElse target.ThicknessMm.Value <= 0) AndAlso
           source.ThicknessMm.HasValue AndAlso source.ThicknessMm.Value > 0 Then
            target.ThicknessMm = source.ThicknessMm
            target.ThicknessText = source.ThicknessText
        ElseIf String.IsNullOrWhiteSpace(target.ThicknessText) AndAlso Not String.IsNullOrWhiteSpace(source.ThicknessText) Then
            target.ThicknessText = source.ThicknessText
        End If
        If String.IsNullOrWhiteSpace(target.SourceDftPath) AndAlso Not String.IsNullOrWhiteSpace(source.SourceDftPath) Then
            target.SourceDftPath = source.SourceDftPath
        End If
        If source.HasFlatPattern.HasValue AndAlso Not target.HasFlatPattern.HasValue Then
            target.HasFlatPattern = source.HasFlatPattern
        End If
        If source.IsBent.HasValue AndAlso Not target.IsBent.HasValue Then
            target.IsBent = source.IsBent
        End If
    End Sub

    Private Shared Function ClonePieceForMerge(piece As LaserCutPieceInfo) As LaserCutPieceInfo
        Return New LaserCutPieceInfo With {
            .Include = piece.Include,
            .FilePath = piece.FilePath,
            .FileName = piece.FileName,
            .FileNameNoExt = piece.FileNameNoExt,
            .FileType = piece.FileType,
            .ThicknessMm = piece.ThicknessMm,
            .ThicknessText = piece.ThicknessText,
            .Material = piece.Material,
            .Quantity = Math.Max(1, piece.Quantity),
            .IsSheetMetal = piece.IsSheetMetal,
            .HasFlatPattern = piece.HasFlatPattern,
            .IsBent = piece.IsBent,
            .SourceDftPath = piece.SourceDftPath,
            .Status = piece.Status,
            .Notes = piece.Notes,
            .PlacedViewMode = piece.PlacedViewMode,
            .SourceAssemblyPaths = New List(Of String)()
        }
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

    Public Shared Sub ResolvePieceDraftPaths(pieces As IList(Of LaserCutPieceInfo),
                                             logger As Action(Of String),
                                             ParamArray searchRoots() As String)
        If pieces Is Nothing OrElse pieces.Count = 0 Then Return

        For Each piece In pieces
            If piece Is Nothing Then Continue For
            Dim found As String = LaserCutDraftPathResolver.Resolve(piece, searchRoots)
            If String.IsNullOrWhiteSpace(found) Then
                logger?.Invoke("[LASER][DFT][MISS] file=" & If(piece.FileName, ""))
            Else
                logger?.Invoke("[LASER][DFT][FOUND] file=" & If(piece.FileName, "") & " dft=" & found)
            End If
        Next
    End Sub

    Public Sub FillThicknessesFromDraftsAndModels(pieces As IList(Of LaserCutPieceInfo),
                                                  outputFolder As String,
                                                  showSolidEdge As Boolean,
                                                  Optional progress As Action(Of Integer, Integer, String) = Nothing,
                                                  Optional dftSearchRoot As String = Nothing)
        If pieces Is Nothing OrElse pieces.Count = 0 Then Return

        Dim session As New SolidEdgeSession(_logger)
        Dim total As Integer = pieces.Count
        Dim index As Integer = 0

        Try
            If Not session.Connect(showSolidEdge) Then
                Log("[LASER][META][FAIL] No se pudo conectar con Solid Edge para leer espesores.")
                Return
            End If

            For Each p In pieces
                If p Is Nothing Then Continue For
                index += 1
                ReportThicknessProgress(progress, index, total, p.FileName)

                Dim dftPath As String = LaserCutDraftPathResolver.Resolve(p, dftSearchRoot, outputFolder, MasterOutputPathService.GetSessionFolder())
                If Not String.IsNullOrWhiteSpace(dftPath) AndAlso File.Exists(dftPath) Then
                    Try
                        Dim dftData As DrawingMetadataInput = Nothing
                        If DrawingMetadataService.TryReadEspesorAndMaterialFromDraftQuick(
                            session, dftPath, p.FilePath, _logger, dftData) AndAlso dftData IsNot Nothing Then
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
                    If DrawingMetadataService.TryReadEspesorAndMaterialQuick(session, p.FilePath, _logger, modelData) AndAlso modelData IsNot Nothing Then
                        ApplyThicknessFromMetadata(p, modelData.Espesor)
                        ApplyMaterialFromMetadata(p, modelData.Material)
                    End If
                Catch ex As Exception
                    Log("[LASER][META][MODEL][WARN] file=" & p.FileName & " " & ex.Message)
                End Try
            Next
        Finally
            session.Disconnect()
        End Try
    End Sub

    Private Shared Sub ReportThicknessProgress(progress As Action(Of Integer, Integer, String),
                                               currentIndex As Integer,
                                               totalCount As Integer,
                                               pieceName As String)
        If progress Is Nothing Then Return
        Try
            progress.Invoke(currentIndex, totalCount, If(pieceName, String.Empty))
        Catch
        End Try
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
            Dim dftPath As String = LaserCutDraftPathResolver.Resolve(p, outputFolder)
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
        Return LaserCutDraftPathResolver.Resolve(piece, outputFolder)
    End Function
End Class
