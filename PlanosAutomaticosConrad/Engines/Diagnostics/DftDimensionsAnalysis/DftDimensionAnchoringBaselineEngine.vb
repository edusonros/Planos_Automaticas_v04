Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports SolidEdgeDraft

''' <summary>
''' Exporta puntos de enganche del DFT sano (antes de cambiar fuente) y reconecta en el DFT cambiado.
''' </summary>
Public NotInheritable Class DftDimensionAnchoringBaselineEngine
    Private Const MinAnchorSeparation As Double = 0.0005R

    Private Sub New()
    End Sub

    Public Shared Function ExportarEngancheBaselineDft(baseDftPath As String, logger As AppLogger) As DftDimensionAnchoringBaselineExportResult
        Dim result As New DftDimensionAnchoringBaselineExportResult With {.DftPath = baseDftPath}
        If String.IsNullOrWhiteSpace(baseDftPath) OrElse Not File.Exists(baseDftPath) Then
            result.ErrorMessages.Add("DFT base no encontrado.")
            Return result
        End If

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim scratch As New DftDimensionsAnalysisResult With {.DftPath = baseDftPath}
        Dim baseline As New DftDimensionAnchoringBaselineFile With {
            .SourceDftPath = baseDftPath,
            .CreatedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
        }

        Try
            Log(logger, "[BASELINE][EXPORT][START] " & baseDftPath)
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                baseDftPath, app, draftObj, False,
                logger:=Sub(m) Log(logger, "[BASELINE][DFT] " & m),
                activate:=True, visible:=True) Then
                result.ErrorMessages.Add("No se pudo abrir el DFT base.")
                Return result
            End If

            Dim draft = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then
                result.ErrorMessages.Add("El documento base no es DraftDocument.")
                Return result
            End If

            result.SolidEdgeVersion = DftDimensionsAnalysisRunner.SafeStringPublic(
                DftDimensionsAnalysisRunner.CallByNameSafePublic(app, "Version"))
            baseline.SolidEdgeVersion = result.SolidEdgeVersion

            Dim sheets As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "Sheets")
            Dim sheetCount = DftDimensionsAnalysisRunner.SafeCountPublic(sheets)
            For si As Integer = 1 To sheetCount
                Dim sheet = DftDimensionsAnalysisRunner.SafeItemPublic(sheets, si)
                If sheet Is Nothing Then Continue For
                Dim sheetName = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                    DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Name")),
                    "Sheet_" & si.ToString(CultureInfo.InvariantCulture))
                If DftDimensionsAnalysisRunner.ShouldSkipSheetPublic(sheetName) Then Continue For

                DftDimensionsAnalysisRunner.ActivateSheetPublic(sheet)
                Dim viewSnapshots = BuildViewSnapshots(sheet, sheetName, scratch, logger)
                Dim dims = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Dimensions")
                Dim dimCount = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
                For di As Integer = 1 To dimCount
                    result.TotalDimensionsScanned += 1
                    Dim dimObj = DftDimensionsAnalysisRunner.SafeItemPublic(dims, di)
                    If dimObj Is Nothing Then Continue For
                    Dim dimSnap = BuildDimensionSnapshot(dimObj, sheetName, di, viewSnapshots, scratch)
                    Dim entry = TryCaptureBaselineEntry(dimObj, dimSnap, viewSnapshots, si, logger)
                    If entry Is Nothing Then
                        result.EntriesSkipped += 1
                        Continue For
                    End If
                    baseline.Entries.Add(entry)
                    result.EntriesExported += 1
                Next
            Next

            result.BaselinePath = DftDimensionAnchoringBaselineStore.BuildBaselinePath(baseDftPath)
            DftDimensionAnchoringBaselineStore.Save(result.BaselinePath, baseline)
            result.LogPath = Path.ChangeExtension(result.BaselinePath, ".txt")
            File.WriteAllText(result.LogPath, DftDimensionAnchoringBaselineStore.BuildExportLogText(result, baseline), Encoding.UTF8)
            result.Success = result.EntriesExported > 0
            Log(logger, "[BASELINE][EXPORT][OK] entries=" & result.EntriesExported.ToString(CultureInfo.InvariantCulture) &
                " path=" & result.BaselinePath)
            Return result
        Catch ex As Exception
            result.ErrorMessages.Add(ex.Message)
            Log(logger, "[BASELINE][EXPORT][FAIL] " & ex.Message)
            Return result
        Finally
            TryReleaseCom(draftObj)
            TryReleaseCom(app)
        End Try
    End Function

    Public Shared Function ReconectarCotasDesdeBaselineDft(options As DftDimensionAnchoringBaselineReconnectOptions,
                                                           logger As AppLogger) As DftDimensionAnchoringBaselineReconnectResult
        Dim result As New DftDimensionAnchoringBaselineReconnectResult With {
            .ChangedDftPath = If(options?.ChangedDftPath, String.Empty),
            .BaselinePath = If(options?.BaselinePath, String.Empty),
            .ApplyAdboRecreate = If(options IsNot Nothing, options.ApplyAdboRecreate, False)
        }

        If options Is Nothing OrElse String.IsNullOrWhiteSpace(options.ChangedDftPath) OrElse Not File.Exists(options.ChangedDftPath) Then
            result.ErrorMessages.Add("DFT cambiado no encontrado.")
            Return result
        End If
        If String.IsNullOrWhiteSpace(options.BaselinePath) OrElse Not File.Exists(options.BaselinePath) Then
            result.ErrorMessages.Add("Baseline no encontrado: " & options.BaselinePath)
            Return result
        End If

        Dim baseline = DftDimensionAnchoringBaselineStore.Load(options.BaselinePath)
        If baseline Is Nothing OrElse baseline.Entries Is Nothing OrElse baseline.Entries.Count = 0 Then
            result.ErrorMessages.Add("Baseline vacio o ilegible.")
            Return result
        End If

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim scratch As New DftDimensionsAnalysisResult With {.DftPath = options.ChangedDftPath}
        Dim report As New StringBuilder()

        Try
            Log(logger, "[BASELINE][RECONNECT][START] changed=" & options.ChangedDftPath & " baseline=" & options.BaselinePath)
            report.AppendLine("[HEADER]")
            report.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
            report.AppendLine("Nombre funcion=ReconectarCotasDesdeBaselineDft")
            report.AppendLine("DftCambiado=" & options.ChangedDftPath)
            report.AppendLine("DftBase=" & baseline.SourceDftPath)
            report.AppendLine("BaselinePath=" & options.BaselinePath)
            report.AppendLine("AdboRecreate=" & result.ApplyAdboRecreate.ToString(CultureInfo.InvariantCulture))
            report.AppendLine("Nota=El DFT no se guarda automaticamente; la cota original no se borra")
            report.AppendLine()

            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                options.ChangedDftPath, app, draftObj, False,
                logger:=Sub(m) Log(logger, "[BASELINE][DFT] " & m),
                activate:=True, visible:=True) Then
                result.ErrorMessages.Add("No se pudo abrir el DFT cambiado.")
                Return result
            End If

            Dim draft = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then
                result.ErrorMessages.Add("El documento cambiado no es DraftDocument.")
                Return result
            End If

            Dim baselineByKey = baseline.Entries.ToDictionary(
                Function(e) BuildEntryKey(e.SheetName, e.DimensionIndex),
                Function(e) e)

            Dim sheets As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "Sheets")
            Dim sheetCount = DftDimensionsAnalysisRunner.SafeCountPublic(sheets)
            For si As Integer = 1 To sheetCount
                Dim sheet = DftDimensionsAnalysisRunner.SafeItemPublic(sheets, si)
                If sheet Is Nothing Then Continue For
                Dim sheetName = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                    DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Name")),
                    "Sheet_" & si.ToString(CultureInfo.InvariantCulture))
                If DftDimensionsAnalysisRunner.ShouldSkipSheetPublic(sheetName) Then Continue For

                DftDimensionsAnalysisRunner.ActivateSheetPublic(sheet)
                Dim viewSnapshots = BuildViewSnapshots(sheet, sheetName, scratch, logger)
                Dim dims = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Dimensions")
                Dim dimCount = DftDimensionsAnalysisRunner.SafeCountPublic(dims)

                For di As Integer = 1 To dimCount
                    Dim key = BuildEntryKey(sheetName, di)
                    If Not baselineByKey.ContainsKey(key) Then Continue For
                    result.ItemsMatched += 1
                    Dim baselineEntry = baselineByKey(key)
                    Dim itemResult As New DftDimensionAnchoringBaselineReconnectItemResult With {
                        .SheetName = sheetName,
                        .DimensionIndex = di,
                        .BaselineFound = True
                    }

                    Dim dimObj = DftDimensionsAnalysisRunner.SafeItemPublic(dims, di)
                    If dimObj Is Nothing Then
                        itemResult.SkipReason = "dimObj=Nothing"
                        result.ItemsSkipped += 1
                        result.Items.Add(itemResult)
                        Continue For
                    End If

                    Dim dimSnap = BuildDimensionSnapshot(dimObj, sheetName, di, viewSnapshots, scratch)
                    itemResult.ChangedPrimaryState = dimSnap.PrimaryState
                    If String.Equals(dimSnap.PrimaryState, "CONNECTED_OK", StringComparison.OrdinalIgnoreCase) Then
                        itemResult.SkipReason = "ya conectada"
                        itemResult.Detail = "CONNECTED_OK"
                        result.ItemsSkipped += 1
                        result.Items.Add(itemResult)
                        Continue For
                    End If

                    result.ItemsNeedingRepair += 1
                    Dim inferredView = viewSnapshots.FirstOrDefault(Function(v) String.Equals(v.ViewName, baselineEntry.ViewName, StringComparison.OrdinalIgnoreCase))
                    If inferredView Is Nothing Then inferredView = DftDisconnectedDimensionsMatcher.InferViewForDimension(dimSnap, viewSnapshots)
                    If inferredView Is Nothing Then
                        itemResult.SkipReason = "vista no encontrada"
                        result.ItemsSkipped += 1
                        result.Items.Add(itemResult)
                        Continue For
                    End If

                    Dim ax0 As Double, ay0 As Double, ax1 As Double, ay1 As Double
                    ResolveBaselineAnchors(baselineEntry, inferredView, ax0, ay0, ax1, ay1)
                    DftDisconnectedDimensionsMatcher.BuildCandidatesFromBaselineAnchors(
                        dimSnap, inferredView, ax0, ay0, ax1, ay1, baselineEntry)
                    DftDisconnectedDimensionsMatcher.RankCandidates(dimSnap)
                    dimSnap.MatchClassification = DftDisconnectedDimensionsMatcher.ClassifyCandidates(dimSnap)
                    itemResult.MatchClassification = dimSnap.MatchClassification
                    itemResult.BaselineNominalValue = If(baselineEntry.HasNominalValue, baselineEntry.NominalValue, 0R)
                    itemResult.TopCandidatesSummary = DftDisconnectedDimensionsMatcher.BuildTopCandidatesSummary(dimSnap, 3)
                    itemResult.Detail = String.Format(CultureInfo.InvariantCulture,
                        "baselineA0=({0:0.######},{1:0.######}) A1=({2:0.######},{3:0.######}) targetA0=({4:0.######},{5:0.######}) targetA1=({6:0.######},{7:0.######}) nominal={8:0.######} top={9}",
                        baselineEntry.Anchor0SheetX, baselineEntry.Anchor0SheetY,
                        baselineEntry.Anchor1SheetX, baselineEntry.Anchor1SheetY,
                        ax0, ay0, ax1, ay1,
                        If(baselineEntry.HasNominalValue, baselineEntry.NominalValue, 0R),
                        itemResult.TopCandidatesSummary)

                    If result.ApplyAdboRecreate AndAlso String.Equals(dimSnap.MatchClassification, "MATCH_HIGH", StringComparison.OrdinalIgnoreCase) Then
                        Dim top = dimSnap.Candidates.OrderBy(Function(c) c.Rank).FirstOrDefault()
                        If top IsNot Nothing Then
                            itemResult.AdboAttempted = True
                            Dim adbo = DftDimensionAnchoringAdboHelper.TryCreateFromCandidate(
                                dims, draftObj, dimObj, inferredView, top, logger)
                            itemResult.AdboSucceeded = adbo.Success
                            itemResult.AdboNewDimensionIndex = adbo.NewDimensionIndex
                            itemResult.Detail &= " | ADBO=" & adbo.Detail & " primary=" & adbo.PrimaryState
                            If Not String.IsNullOrWhiteSpace(adbo.AttemptLog) Then
                                itemResult.Detail &= " | adboLog=" & adbo.AttemptLog
                            End If

                            If adbo.Success AndAlso adbo.NewDimensionIndex > 0 Then
                                Dim newDimObj = DftDimensionsAnalysisRunner.SafeItemPublic(dims, adbo.NewDimensionIndex)
                                Dim verify = DftDimensionAnchoringVerifyHelper.VerifyDimensionOnSheet(
                                    newDimObj, sheetName, adbo.NewDimensionIndex, draft, viewSnapshots, logger, baselineEntry)
                                itemResult.VerifyVisualOk = verify.VisualConnectionOk
                                itemResult.VerifySelectSet = verify.ConnectedSelectSet
                                itemResult.VerifyPrimaryState = verify.PrimaryState
                                itemResult.VerifyDetail = verify.Detail
                                itemResult.Detail &= " | VERIFY visualOk=" & verify.VisualConnectionOk.ToString(CultureInfo.InvariantCulture) &
                                    " selectSet=" & verify.ConnectedSelectSet.ToString(CultureInfo.InvariantCulture)
                            End If

                            If adbo.Success Then result.ItemsRepaired += 1
                        End If
                    ElseIf Not result.ApplyAdboRecreate Then
                        itemResult.SkipReason = "solo diagnostico (sin ADBO)"
                    Else
                        itemResult.SkipReason = "match=" & If(dimSnap.MatchClassification, "NO_SAFE_MATCH")
                    End If

                    result.Items.Add(itemResult)
                Next
            Next

            report.AppendLine("[ITEMS]")
            For Each item In result.Items
                report.AppendLine(String.Format(CultureInfo.InvariantCulture,
                    "hoja={0} cota={1} estado={2} match={3} adbo={4} adboOk={5} newIdx={6} skip={7} nominal={8:0.######} top={9} verifyOk={10} verifySel={11} verifyState={12} detail={13}",
                    item.SheetName, item.DimensionIndex, item.ChangedPrimaryState, If(item.MatchClassification, ""),
                    item.AdboAttempted, item.AdboSucceeded, item.AdboNewDimensionIndex, If(item.SkipReason, ""),
                    item.BaselineNominalValue, If(item.TopCandidatesSummary, ""),
                    item.VerifyVisualOk, item.VerifySelectSet, If(item.VerifyPrimaryState, ""), If(item.Detail, "")))
            Next
            report.AppendLine()
            report.AppendLine("[MATCH_STATS]")
            Dim matchStats = result.Items.GroupBy(Function(i) If(i.MatchClassification, "NONE")).
                Select(Function(g) g.Key & "=" & g.Count().ToString(CultureInfo.InvariantCulture))
            report.AppendLine(String.Join(" ", matchStats))
            report.AppendLine()
            report.AppendLine("[SUMMARY]")
            report.AppendLine("Success=True")
            report.AppendLine("ItemsMatched=" & result.ItemsMatched.ToString(CultureInfo.InvariantCulture))
            report.AppendLine("ItemsNeedingRepair=" & result.ItemsNeedingRepair.ToString(CultureInfo.InvariantCulture))
            report.AppendLine("ItemsRepaired=" & result.ItemsRepaired.ToString(CultureInfo.InvariantCulture))
            report.AppendLine("ItemsSkipped=" & result.ItemsSkipped.ToString(CultureInfo.InvariantCulture))

            result.LogPath = DftDimensionAnchoringBaselineStore.BuildReconnectLogPath(options.ChangedDftPath)
            File.WriteAllText(result.LogPath, report.ToString(), Encoding.UTF8)
            result.Success = True
            Log(logger, "[BASELINE][RECONNECT][OK] matched=" & result.ItemsMatched.ToString(CultureInfo.InvariantCulture) &
                " repair=" & result.ItemsRepaired.ToString(CultureInfo.InvariantCulture) & " log=" & result.LogPath)
            Return result
        Catch ex As Exception
            result.ErrorMessages.Add(ex.Message)
            Log(logger, "[BASELINE][RECONNECT][FAIL] " & ex.Message)
            Return result
        Finally
            TryReleaseCom(draftObj)
            TryReleaseCom(app)
        End Try
    End Function

    Private Shared Function BuildEntryKey(sheetName As String, dimensionIndex As Integer) As String
        Return If(sheetName, "").Trim().ToUpperInvariant() & "#" & dimensionIndex.ToString(CultureInfo.InvariantCulture)
    End Function

    Private Shared Sub ResolveBaselineAnchors(entry As DftDimensionAnchoringBaselineEntry,
                                              view As ViewDiagnosticSnapshot,
                                              ByRef ax0 As Double,
                                              ByRef ay0 As Double,
                                              ByRef ax1 As Double,
                                              ByRef ay1 As Double)
        ax0 = entry.Anchor0SheetX
        ay0 = entry.Anchor0SheetY
        ax1 = entry.Anchor1SheetX
        ay1 = entry.Anchor1SheetY

        If entry.ViewBboxValid AndAlso view IsNot Nothing AndAlso view.BboxValid Then
            Dim w0 = Math.Max(entry.ViewMaxX - entry.ViewMinX, 0.000001R)
            Dim h0 = Math.Max(entry.ViewMaxY - entry.ViewMinY, 0.000001R)
            Dim w1 = Math.Max(view.MaxX - view.MinX, 0.000001R)
            Dim h1 = Math.Max(view.MaxY - view.MinY, 0.000001R)
            Dim nx0 = entry.Anchor0NormU
            Dim ny0 = entry.Anchor0NormV
            Dim nx1 = entry.Anchor1NormU
            Dim ny1 = entry.Anchor1NormV
            If nx0 >= 0R AndAlso nx0 <= 1.01R AndAlso ny0 >= 0R AndAlso ny0 <= 1.01R Then
                ax0 = view.MinX + nx0 * w1
                ay0 = view.MinY + ny0 * h1
            End If
            If nx1 >= 0R AndAlso nx1 <= 1.01R AndAlso ny1 >= 0R AndAlso ny1 <= 1.01R Then
                ax1 = view.MinX + nx1 * w1
                ay1 = view.MinY + ny1 * h1
            End If
        End If
    End Sub

    Private Shared Function TryCaptureBaselineEntry(dimObj As Object,
                                                    dimSnap As DimensionDiagnosticSnapshot,
                                                    views As List(Of ViewDiagnosticSnapshot),
                                                    sheetComIndex As Integer,
                                                    logger As AppLogger) As DftDimensionAnchoringBaselineEntry
        If dimSnap Is Nothing Then Return Nothing
        If Not dimSnap.HasNominalValue Then Return Nothing

        Dim inferred = views.FirstOrDefault(Function(v) String.Equals(v.ViewName, dimSnap.InferredViewName, StringComparison.OrdinalIgnoreCase))
        If inferred Is Nothing Then inferred = DftDisconnectedDimensionsMatcher.InferViewForDimension(dimSnap, views)

        Dim ax0 As Double = 0R, ay0 As Double = 0R, ax1 As Double = 0R, ay1 As Double = 0R
        Dim rel0Kind As String = ""
        Dim rel1Kind As String = ""
        Dim gotAnchors = False

        Dim related = dimSnap.RelatedObjects.OrderBy(Function(r) r.Index).ToList()
        If related.Count >= 2 AndAlso related(0).IsValid AndAlso related(1).IsValid Then
            ax0 = related(0).PointX : ay0 = related(0).PointY
            ax1 = related(1).PointX : ay1 = related(1).PointY
            rel0Kind = related(0).EntityKind
            rel1Kind = related(1).EntityKind
            gotAnchors = True
        End If

        If Not gotAnchors Then
            Dim scratch As New DftDimensionsAnalysisResult()
            Dim state = CaptureKeyPointsOnly(dimObj, scratch)
            Dim kp1 = state.FirstOrDefault(Function(k) k.Index = 1)
            Dim kp3 = state.FirstOrDefault(Function(k) k.Index = 3)
            If kp1 Is Nothing OrElse kp3 Is Nothing Then Return Nothing
            ax0 = kp1.X : ay0 = kp1.Y
            ax1 = kp3.X : ay1 = kp3.Y
            rel0Kind = "KEYPOINT1"
            rel1Kind = "KEYPOINT3"
            gotAnchors = True
        End If

        If Not gotAnchors Then Return Nothing
        Dim span = Math.Sqrt((ax1 - ax0) * (ax1 - ax0) + (ay1 - ay0) * (ay1 - ay0))
        If span < MinAnchorSeparation Then Return Nothing

        Dim track As Double = 0R
        Dim hasTrack As Boolean = False
        Dim axisText As String = ""
        Try
            Dim trackProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "TrackDistance", New DftDimensionsAnalysisResult(), pendingSdk:=True)
            hasTrack = Double.TryParse(trackProbe.ValueText, NumberStyles.Any, CultureInfo.InvariantCulture, track)
            Dim axisProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "MeasurementAxisEx", New DftDimensionsAnalysisResult(), pendingSdk:=True)
            axisText = DftDimensionsAnalysisRunner.ProbeTextPublic(axisProbe)
        Catch
        End Try

        Dim entry As New DftDimensionAnchoringBaselineEntry With {
            .SheetName = dimSnap.SheetName,
            .SheetComIndex = sheetComIndex,
            .DimensionIndex = dimSnap.Index,
            .ViewName = If(inferred?.ViewName, dimSnap.InferredViewName),
            .DimType = dimSnap.DimType,
            .NominalValue = dimSnap.NominalValue,
            .HasNominalValue = dimSnap.HasNominalValue,
            .MeasurementAxisEx = axisText,
            .TrackDistance = track,
            .HasTrackDistance = hasTrack,
            .PrimaryStateAtExport = dimSnap.PrimaryState,
            .RelatedValidAtExport = Not dimSnap.RelatedInvalid,
            .Anchor0SheetX = ax0,
            .Anchor0SheetY = ay0,
            .Anchor1SheetX = ax1,
            .Anchor1SheetY = ay1,
            .Related0Kind = rel0Kind,
            .Related1Kind = rel1Kind,
            .RangeCenterX = (dimSnap.RangeMinX + dimSnap.RangeMaxX) * 0.5R,
            .RangeCenterY = (dimSnap.RangeMinY + dimSnap.RangeMaxY) * 0.5R
        }

        If inferred IsNot Nothing AndAlso inferred.BboxValid Then
            entry.ViewMinX = inferred.MinX
            entry.ViewMinY = inferred.MinY
            entry.ViewMaxX = inferred.MaxX
            entry.ViewMaxY = inferred.MaxY
            entry.ViewBboxValid = True
            Dim w = Math.Max(inferred.MaxX - inferred.MinX, 0.000001R)
            Dim h = Math.Max(inferred.MaxY - inferred.MinY, 0.000001R)
            entry.Anchor0NormU = (ax0 - inferred.MinX) / w
            entry.Anchor0NormV = (ay0 - inferred.MinY) / h
            entry.Anchor1NormU = (ax1 - inferred.MinX) / w
            entry.Anchor1NormV = (ay1 - inferred.MinY) / h
        End If

        Return entry
    End Function

    Private Shared Function CaptureKeyPointsOnly(dimObj As Object, scratch As DftDimensionsAnalysisResult) As List(Of DimensionKeyPointSnapshot)
        Dim points As New List(Of DimensionKeyPointSnapshot)()
        Dim kpCountProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "KeyPointCount", scratch, pendingSdk:=True)
        Dim kpCount As Integer = 0
        Integer.TryParse(kpCountProbe.ValueText, kpCount)
        For ki As Integer = 0 To Math.Min(kpCount - 1, 12)
            Dim kp As New DimensionKeyPointSnapshot With {.Index = ki}
            Try
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                Dim kpType As Object = Nothing
                Dim handleType As Integer = 0
                CallByName(dimObj, "GetKeyPoint", CallType.Method, ki, x, y, z, kpType, handleType)
                kp.X = x : kp.Y = y
            Catch
            End Try
            points.Add(kp)
        Next
        Return points
    End Function

    Private Shared Function BuildViewSnapshots(sheet As Object,
                                               sheetName As String,
                                               scratch As DftDimensionsAnalysisResult,
                                               logger As AppLogger) As List(Of ViewDiagnosticSnapshot)
        Dim snapshots As New List(Of ViewDiagnosticSnapshot)()
        Dim views As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "DrawingViews")
        Dim viewCount As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(views)
        For vi As Integer = 1 To viewCount
            Dim dv As Object = DftDimensionsAnalysisRunner.SafeItemPublic(views, vi)
            If dv Is Nothing Then Continue For
            Dim viewName As String = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "Name")),
                "View_" & vi.ToString(CultureInfo.InvariantCulture))
            Dim viewTypeText As String = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "DrawingViewType"))
            Dim geom As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(dv, logger)
            Dim viewRange = DftDimensionsAnalysisRunner.ReadRangePublic(dv, geom, scratch)
            Dim kind As String = DftDimensionsAnalysisRunner.EstimateViewKindPublic(viewName, viewTypeText)
            snapshots.Add(New ViewDiagnosticSnapshot With {
                .SheetName = sheetName,
                .ViewIndex = vi,
                .ViewName = viewName,
                .ViewKind = kind,
                .IsIsometric = (kind = "ISOMETRIC"),
                .MinX = If(viewRange.Valid, Math.Min(viewRange.MinX, viewRange.MaxX), 0R),
                .MinY = If(viewRange.Valid, Math.Min(viewRange.MinY, viewRange.MaxY), 0R),
                .MaxX = If(viewRange.Valid, Math.Max(viewRange.MinX, viewRange.MaxX), 0R),
                .MaxY = If(viewRange.Valid, Math.Max(viewRange.MinY, viewRange.MaxY), 0R),
                .BboxValid = viewRange.Valid,
                .Geometry = geom,
                .ViewObject = dv
            })
        Next
        Return snapshots
    End Function

    Private Shared Function BuildDimensionSnapshot(dimObj As Object,
                                                   sheetName As String,
                                                   index As Integer,
                                                   viewSnapshots As List(Of ViewDiagnosticSnapshot),
                                                   scratch As DftDimensionsAnalysisResult) As DimensionDiagnosticSnapshot
        Dim snap As New DimensionDiagnosticSnapshot With {.SheetName = sheetName, .Index = index}
        Dim rangeValue = DftDimensionsAnalysisRunner.ReadRangePublic(dimObj, Nothing, scratch)
        snap.RangeValid = rangeValue.Valid AndAlso (Math.Abs(rangeValue.MaxX - rangeValue.MinX) > 0.000001R OrElse Math.Abs(rangeValue.MaxY - rangeValue.MinY) > 0.000001R)
        snap.RangeMinX = rangeValue.MinX : snap.RangeMaxX = rangeValue.MaxX
        snap.RangeMinY = rangeValue.MinY : snap.RangeMaxY = rangeValue.MaxY

        Dim relatedCountProbe = DftDimensionsAnalysisRunner.ProbeGetRelatedCountPublic(dimObj, scratch)
        Integer.TryParse(relatedCountProbe.ValueText, snap.RelatedCount)
        Dim relatedObjects = DftDimensionsAnalysisRunner.ProbeRelatedObjectsDetailedPublic(dimObj, snap.RelatedCount, scratch, snap)
        snap.GetRelatedFailed = relatedObjects.GetRelatedFailed
        snap.RelatedInvalid = relatedObjects.RelatedInvalid

        Dim dimType = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Type", scratch)
        snap.DimType = If(dimType.Status = "OK", dimType.ValueText, dimType.Status)
        Dim valueProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Value", scratch)
        snap.ValueText = DftDimensionsAnalysisRunner.ProbeTextPublic(valueProbe)
        snap.HasNominalValue = Double.TryParse(valueProbe.ValueText, NumberStyles.Any, CultureInfo.InvariantCulture, snap.NominalValue)

        Dim inferred = DftDisconnectedDimensionsMatcher.InferViewForDimension(snap, viewSnapshots)
        If inferred IsNot Nothing Then
            snap.InferredViewName = inferred.ViewName
            snap.InferredViewKind = inferred.ViewKind
        End If
        snap.PrimaryState = DftDisconnectedDimensionsMatcher.ClassifyPrimaryState(snap)
        Return snap
    End Function

    Private Shared Sub Log(logger As AppLogger, message As String)
        If logger Is Nothing Then Return
        logger.Log(message)
    End Sub

    Private Shared Sub TryReleaseCom(obj As Object)
        If obj Is Nothing Then Return
        Try
            If Marshal.IsComObject(obj) Then Marshal.ReleaseComObject(obj)
        Catch
        End Try
    End Sub
End Class
