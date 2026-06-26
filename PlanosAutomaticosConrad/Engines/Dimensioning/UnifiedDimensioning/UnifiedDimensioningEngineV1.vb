Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.CleanDimensioning
Imports SolidEdgeDraft
Imports SolidEdgeFramework

Namespace UnifiedDimensioning

    Public Class UnifiedDimensioningEngineV1
        Private ReadOnly _log As Action(Of String)

        Public Sub New(Optional log As Action(Of String) = Nothing)
            _log = log
        End Sub

        Public Function Run(dftPath As String) As UnifiedDimensioningResult
            Dim result As New UnifiedDimensioningResult With {.DftPath = dftPath}
            Log("[UNIDIM][ENTER]")
            Log("[UNIDIM][DFT] " & dftPath)

            If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
                result.Errors.Add("DFT no encontrado: " & dftPath)
                Return result
            End If

            Return RunWithDraft(dftPath,
                Function(draft)
                    ProcessDraft(draft, result)
                    result.ReportPath = UnifiedDimensioningReportWriter.Write(result, Path.GetDirectoryName(dftPath))
                    result.Success = result.DimensionsConnected > 0 OrElse result.DimensionsFloatingVisible > 0
                    Return result
                End Function)
        End Function

        Private Sub ProcessDraft(draft As DraftDocument, result As UnifiedDimensioningResult)
            If draft Is Nothing Then Throw New ArgumentNullException(NameOf(draft))

            Dim cleanEngine = CreateCleanEngine()
            Dim originalSheet As Object = Nothing
            Try
                originalSheet = draft.ActiveSheet
            Catch
                originalSheet = Nothing
            End Try
            Dim sheets = EnumerateSheets(draft)
            Try
                For Each sheet In sheets
                    If sheet Is Nothing Then Continue For
                    If ShouldSkipSheet(sheet) Then
                        result.Warnings.Add("Hoja omitida por plantilla/fondo: " & SafeName(sheet, "Sheet"))
                        Continue For
                    End If
                    ActivateSheet(sheet)
                    result.SheetsProcessed += 1
                    Log("[UNIDIM][SHEET] index=" & result.SheetsProcessed.ToString(CultureInfo.InvariantCulture) &
                        " name=" & SafeName(sheet, "Sheet"))

                    Dim reservedZones = CollectReservedZones(draft, sheet)
                    result.ReservedZones.AddRange(reservedZones)

                    Dim views = cleanEngine.InspectDrawingViewsForDimensioning(draft)
                    Dim orientationsChanged = NormalizeDrawingViewOrientations(draft, views, AddressOf Log)
                    If orientationsChanged > 0 Then
                        Log("[UNIDIM][ORIENT][REINSPECT] changed=" & orientationsChanged.ToString(CultureInfo.InvariantCulture))
                        views = cleanEngine.InspectDrawingViewsForDimensioning(draft)
                    End If
                    result.ViewsDetected += views.Count

                    Dim profiles = UnifiedDimensioningGeometryExtractor.BuildProfiles(views, AddressOf Log)
                    Dim selected = UnifiedDimensioningGeometryExtractor.SelectViews(profiles, AddressOf Log)
                    result.ViewProfiles.AddRange(profiles)
                    result.ViewsSelected += selected.Count
                    EnsureViewSummaries(profiles, result)

                    Dim selectionToken = UnifiedDimensioningGeometryExtractor.BuildSelectionToken(selected)
                    If String.IsNullOrWhiteSpace(selectionToken) Then
                        For Each p In profiles
                            If p Is Nothing OrElse p.View Is Nothing Then Continue For
                            Dim fallbackSummary = New UnifiedDimensioningViewSummary With {
                                .ViewName = p.View.ViewName,
                                .ViewIndex = p.View.ViewIndex,
                                .Role = p.View.RoleCandidate.ToString(),
                                .Score = p.Score,
                                .IsFlatLikely = p.IsFlatLikely,
                                .IsTrueFlat = p.IsTrueFlat,
                                .BboxSuspect = p.BboxSuspect,
                                .ProfileName = p.ProfileName,
                                .Selected = False,
                                .BboxText = "(" & Fmt(p.View.SheetMinX) & ";" & Fmt(p.View.SheetMinY) & ")-(" &
                                            Fmt(p.View.SheetMaxX) & ";" & Fmt(p.View.SheetMaxY) & ")",
                                .HorizontalLines = p.View.HorizontalLinesCount,
                                .VerticalLines = p.View.VerticalLinesCount,
                                .InclinedLines = p.View.InclinedLinesCount,
                                .Circles = p.View.CirclesCount,
                                .Arcs = p.View.ArcsCount,
                                .Splines = p.View.SplinesCount
                            }
                            fallbackSummary.Notes.Add("skip=" & If(String.IsNullOrWhiteSpace(p.SkipReason), "selection_empty", p.SkipReason))
                            result.ViewSummaries.Add(fallbackSummary)
                        Next
                        result.Warnings.Add("No se seleccionaron vistas dimensionables en " & SafeName(sheet, "Sheet"))
                        Continue For
                    End If

                    Dim flatPrimary = selected.FirstOrDefault(Function(p) p IsNot Nothing AndAlso p.IsPrimary AndAlso p.IsTrueFlat)
                    If flatPrimary IsNot Nothing Then
                        result.FlatDetected = True
                        result.FlatPrimaryViewName = flatPrimary.View.ViewName
                        Log("[UNIDIM][FLAT][ENTER] view=" & flatPrimary.View.ViewName)
                        Log("[UNIDIM][FLAT][BBOX] view=" & flatPrimary.View.ViewName &
                            " bbox=(" & Fmt(flatPrimary.View.SheetMinX) & ";" & Fmt(flatPrimary.View.SheetMinY) & ")-(" &
                            Fmt(flatPrimary.View.SheetMaxX) & ";" & Fmt(flatPrimary.View.SheetMaxY) & ")")
                        Log("[UNIDIM][FLAT][LINES] h=" & flatPrimary.View.HorizontalLinesCount.ToString(CultureInfo.InvariantCulture) &
                            " v=" & flatPrimary.View.VerticalLinesCount.ToString(CultureInfo.InvariantCulture) &
                            " i=" & flatPrimary.View.InclinedLinesCount.ToString(CultureInfo.InvariantCulture))
                        Log("[UNIDIM][FLAT][CIRCLES] count=" & flatPrimary.View.CirclesCount.ToString(CultureInfo.InvariantCulture))
                        Log("[UNIDIM][FLAT][ARCS] count=" & flatPrimary.View.ArcsCount.ToString(CultureInfo.InvariantCulture))
                    End If

                    Dim outputFolder = Path.GetDirectoryName(result.DftPath)
                    Dim study = cleanEngine.BuildDimensioningGeometryStudy(draft, selectionToken, outputFolder)
                    result.StudyPath = study.StudyPath
                    result.SdkMatrixPath = study.SdkMatrixPath
                    result.RawCandidatesGenerated += study.CandidateCount

                    Dim candidateInfos = UnifiedDimensioningCandidateBuilder.Build(study.Plan, profiles, AddressOf Log)
                    UpdateCandidateGeneratedCounts(candidateInfos, result)
                    For Each item In candidateInfos
                        UnifiedDimensioningPlacementPlanner.DescribeLane(item, AddressOf Log)
                    Next

                    Dim droppedPre As Integer = 0
                    Dim filteredCandidates = UnifiedDimensioningDuplicateFilter.Filter(candidateInfos, AddressOf Log, droppedPre)
                    result.DuplicatesDroppedPre += droppedPre
                    result.CandidatesGenerated += candidateInfos.Count
                    result.CandidatesAfterDedup += filteredCandidates.Count

                    ApplyFilteredCandidatesToPlan(study.Plan, filteredCandidates)
                    Dim sheetBounds = ReadSheetBounds(sheet, profiles, reservedZones)
                    ExecutePlan(cleanEngine, sheet, sheetBounds, reservedZones, study.Plan, filteredCandidates, profiles, result)
                Next
            Finally
                If originalSheet IsNot Nothing Then
                    ActivateSheet(originalSheet)
                End If
            End Try

            If result.DimensionsCreated > 0 Then
                Try
                    draft.Save()
                Catch ex As Exception
                    result.Warnings.Add("No se pudo guardar el DFT: " & ex.Message)
                End Try
            End If
        End Sub

        Private Function NormalizeDrawingViewOrientations(draft As DraftDocument,
                                                          views As IList(Of DimensionableViewInfo),
                                                          log As Action(Of String)) As Integer
            If draft Is Nothing OrElse views Is Nothing OrElse views.Count = 0 Then Return 0

            Dim changed As Integer = 0
            For Each viewInfo In views
                If viewInfo Is Nothing OrElse viewInfo.ViewObject Is Nothing Then Continue For
                If Not ShouldNormalizeViewOrientation(viewInfo) Then Continue For

                Dim currentRotation = ReadViewRotation(viewInfo.ViewObject, viewInfo.RotationAngle)
                Dim targetRotation = GetNearestOrthogonalAngle(currentRotation)
                Dim delta = NormalizeSignedAngle(targetRotation - currentRotation)

                log?.Invoke("[UNIDIM][ORIENT][CHECK] view=" & viewInfo.ViewName &
                            " role=" & viewInfo.RoleCandidate.ToString() &
                            " rot=" & Fmt(currentRotation) &
                            " target=" & Fmt(targetRotation) &
                            " delta=" & Fmt(delta))

                If Math.Abs(delta) <= DegreesToRadians(2.0R) Then
                    Continue For
                End If

                Dim adjusted As Boolean = False
                adjusted = TryNormalizeViewOrientationByApi(draft, viewInfo.ViewObject, currentRotation, targetRotation, log, viewInfo.ViewName)
                If adjusted Then changed += 1
            Next

            Return changed
        End Function

        Private Function ShouldNormalizeViewOrientation(viewInfo As DimensionableViewInfo) As Boolean
            If viewInfo Is Nothing Then Return False
            If viewInfo.ViewObject Is Nothing Then Return False
            If viewInfo.RoleCandidate = CleanDimensionableViewRole.Isometric Then Return False
            If viewInfo.InclinedLinesCount <= 0 Then Return False

            Dim usefulGeom = viewInfo.HorizontalLinesCount + viewInfo.VerticalLinesCount + viewInfo.InclinedLinesCount + viewInfo.CirclesCount + viewInfo.ArcsCount + viewInfo.SplinesCount
            If usefulGeom <= 0 Then Return False

            Return viewInfo.RoleCandidate = CleanDimensionableViewRole.MainOrPatternView OrElse
                   viewInfo.RoleCandidate = CleanDimensionableViewRole.FlatPatternView OrElse
                   viewInfo.RoleCandidate = CleanDimensionableViewRole.OtherOrthographic OrElse
                   viewInfo.RoleCandidate = CleanDimensionableViewRole.OrthographicBelow OrElse
                   viewInfo.RoleCandidate = CleanDimensionableViewRole.OrthographicRight
        End Function

        Private Function TryNormalizeViewOrientationByApi(draft As DraftDocument,
                                                          viewObj As Object,
                                                          currentRotation As Double,
                                                          targetRotation As Double,
                                                          log As Action(Of String),
                                                          viewName As String) As Boolean
            If viewObj Is Nothing Then Return False

            Dim orientationValue As Object = Nothing
            Dim orientationReadOk As Boolean = False
            Try
                orientationValue = CallByName(viewObj, "ViewOrientation", CallType.Get)
                orientationReadOk = True
                log?.Invoke("[UNIDIM][ORIENT][VIEW_ORIENTATION] view=" & viewName & " value=" & Convert.ToString(orientationValue, CultureInfo.InvariantCulture))
            Catch ex As Exception
                log?.Invoke("[UNIDIM][ORIENT][VIEW_ORIENTATION_WARN] view=" & viewName & " reason=" & OneLine(ex.Message))
            End Try

            If orientationReadOk Then
                Try
                    CallByName(viewObj, "SetViewOrientationStandard", CallType.Method, orientationValue)
                    SafeUpdateViewObject(draft, viewObj)
                    Dim reReadRotation = ReadViewRotation(viewObj, currentRotation)
                    Dim remaining = NormalizeSignedAngle(targetRotation - reReadRotation)
                    log?.Invoke("[UNIDIM][ORIENT][SET_STANDARD_OK] view=" & viewName &
                                " rot=" & Fmt(reReadRotation) &
                                " remaining=" & Fmt(remaining))
                    If Math.Abs(remaining) <= DegreesToRadians(2.0R) Then
                        Return True
                    End If
                    currentRotation = reReadRotation
                Catch ex As Exception
                    log?.Invoke("[UNIDIM][ORIENT][SET_STANDARD_WARN] view=" & viewName & " reason=" & OneLine(ex.Message))
                End Try
            End If

            Try
                CallByName(viewObj, "SetRotationAngle", CallType.Method, targetRotation)
            Catch
                Try
                    CallByName(viewObj, "RotationAngle", CallType.Let, targetRotation)
                Catch ex As Exception
                    log?.Invoke("[UNIDIM][ORIENT][SET_ROTATION_FAIL] view=" & viewName & " reason=" & OneLine(ex.Message))
                    Return False
                End Try
            End Try

            SafeUpdateViewObject(draft, viewObj)
            Dim finalRotation = ReadViewRotation(viewObj, targetRotation)
            Dim finalDelta = NormalizeSignedAngle(targetRotation - finalRotation)
            log?.Invoke("[UNIDIM][ORIENT][SET_ROTATION_OK] view=" & viewName &
                        " target=" & Fmt(targetRotation) &
                        " final=" & Fmt(finalRotation) &
                        " remaining=" & Fmt(finalDelta))
            Return Math.Abs(finalDelta) <= DegreesToRadians(2.5R)
        End Function

        Private Sub SafeUpdateViewObject(draft As DraftDocument, viewObj As Object)
            If viewObj Is Nothing Then Return

            Try
                CallByName(viewObj, "ForceUpdate", CallType.Method)
            Catch
                Try
                    CallByName(viewObj, "Update", CallType.Method)
                Catch
                End Try
            End Try

            If draft IsNot Nothing Then
                Try
                    draft.Update()
                Catch
                End Try
            End If

            Try
                Dim appObj = draft.Application
                If appObj IsNot Nothing Then
                    CallByName(appObj, "DoIdle", CallType.Method)
                End If
            Catch
            End Try
        End Sub

        Private Shared Function ReadViewRotation(viewObj As Object, fallback As Double) As Double
            If viewObj Is Nothing Then Return fallback
            Try
                Dim r As Double = 0.0R
                CallByName(viewObj, "GetRotationAngle", CallType.Method, r)
                Return r
            Catch
            End Try

            Try
                Return CDbl(CallByName(viewObj, "RotationAngle", CallType.Get))
            Catch
                Return fallback
            End Try
        End Function

        Private Shared Function GetNearestOrthogonalAngle(angle As Double) As Double
            Dim stepSize = Math.PI / 2.0R
            Return Math.Round(angle / stepSize, MidpointRounding.AwayFromZero) * stepSize
        End Function

        Private Shared Function NormalizeSignedAngle(angle As Double) As Double
            Dim twoPi = 2.0R * Math.PI
            Dim a = angle Mod twoPi
            If a <= -Math.PI Then a += twoPi
            If a > Math.PI Then a -= twoPi
            Return a
        End Function

        Private Shared Function DegreesToRadians(degrees As Double) As Double
            Return degrees * Math.PI / 180.0R
        End Function

        Private Sub ExecutePlan(cleanEngine As CleanDimensioningEngineV1,
                                sheet As Sheet,
                                sheetBounds As UnifiedSheetBoundsInfo,
                                reservedZones As IList(Of ReservedZone),
                                plan As CleanDimensioningPlan,
                                filteredCandidates As IList(Of UnifiedDimensionCandidateInfo),
                                profiles As IList(Of UnifiedDimensioningViewProfile),
                                result As UnifiedDimensioningResult)
            If cleanEngine Is Nothing OrElse sheet Is Nothing OrElse plan Is Nothing OrElse filteredCandidates Is Nothing Then Return

            Dim createMethod = GetType(CleanDimensioningEngineV1).GetMethod("TryCreateCandidateDimension", BindingFlags.Instance Or BindingFlags.NonPublic)
            Dim colorMethod = GetType(CleanDimensioningEngineV1).GetMethod("ApplyFinalDimensionColor", BindingFlags.Instance Or BindingFlags.NonPublic)
            Dim keptFingerprints As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Dim createdObjects As New List(Of Object)()

            result.ExecutionPath = result.StudyPath

            For Each wrapper In filteredCandidates
                If wrapper Is Nothing OrElse wrapper.Candidate Is Nothing Then Continue For
                Dim summary = GetOrCreateViewSummary(wrapper, profiles, result)
                summary.CandidatesAfterDedup += 1
                result.Candidates.Add(wrapper)
                If wrapper.IsFlatView Then result.FlatCandidateCount += 1
                IncrementTypeCounter(result, wrapper.Candidate.Kind.ToString())

                Dim currentProfile = profiles.FirstOrDefault(Function(p) p IsNot Nothing AndAlso p.View IsNot Nothing AndAlso p.View.ViewIndex = wrapper.ViewIndex)
                Dim plannerReason As String = ""
                If Not UnifiedDimensioningPlacementPlanner.TryPrepareCandidateLane(wrapper, currentProfile, profiles, sheetBounds, reservedZones, AddressOf Log, plannerReason) Then
                    wrapper.ResultState = UnifiedDimensionValidationState.Skipped
                    wrapper.ResultReason = "SkippedNoSafeLane:" & plannerReason
                    summary.CandidatesSkippedBeforeCreate += 1
                    summary.Notes.Add("skip_pre=" & wrapper.Candidate.Name & ":" & plannerReason)
                    result.CandidatesSkippedBeforeCreate += 1
                    IncrementCounter(result.TrackDistanceFailuresByReason, NormalizeTrackReason(plannerReason))
                    Log("[UNIDIM][CREATE][SKIP] view=" & wrapper.ViewName &
                        " name=" & wrapper.Candidate.Name &
                        " reason=" & wrapper.ResultReason)
                    Continue For
                End If

                Log("[UNIDIM][CREATE][TRY] view=" & wrapper.ViewName &
                    " name=" & wrapper.Candidate.Name &
                    " method=" & wrapper.Candidate.PreferredMethod)

                Dim args As Object() = {sheet, wrapper.Candidate, Nothing}
                Dim ok As Boolean = False
                Try
                    ok = CBool(createMethod.Invoke(cleanEngine, args))
                Catch ex As Exception
                    wrapper.ResultState = UnifiedDimensionValidationState.Failed
                    wrapper.ResultReason = "reflection_create_error=" & OneLine(ex.Message)
                    summary.Failed += 1
                    result.DimensionsFailed += 1
                    Log("[UNIDIM][CREATE][FAIL] view=" & wrapper.ViewName &
                        " name=" & wrapper.Candidate.Name &
                        " reason=" & wrapper.ResultReason)
                    Continue For
                End Try

                Dim createdDim As Object = args(2)
                If Not ok OrElse createdDim Is Nothing Then
                    wrapper.ResultState = UnifiedDimensionValidationState.Failed
                    wrapper.ResultReason = If(String.IsNullOrWhiteSpace(wrapper.Candidate.FailureReason), "create_returned_false", wrapper.Candidate.FailureReason)
                    summary.Failed += 1
                    result.DimensionsFailed += 1
                    Log("[UNIDIM][CREATE][FAIL] view=" & wrapper.ViewName &
                        " name=" & wrapper.Candidate.Name &
                        " reason=" & wrapper.ResultReason)
                    Continue For
                End If

                ApplyDisplayPrefix(createdDim, wrapper)
                createdObjects.Add(createdDim)
                result.DimensionsCreated += 1
                summary.Created += 1
                If wrapper.IsFlatView Then result.FlatCreatedCount += 1
                Log("[UNIDIM][CREATE][OK] view=" & wrapper.ViewName & " name=" & wrapper.Candidate.Name)

                ValidateCreatedDimension(sheet, sheetBounds, reservedZones, wrapper, createdDim, keptFingerprints, summary, result)
            Next

            If colorMethod IsNot Nothing AndAlso createdObjects.Count > 0 Then
                Try
                    colorMethod.Invoke(cleanEngine, New Object() {createdObjects})
                Catch
                End Try
            End If
        End Sub

        Private Sub ValidateCreatedDimension(sheet As Sheet,
                                             sheetBounds As UnifiedSheetBoundsInfo,
                                             reservedZones As IList(Of ReservedZone),
                                             wrapper As UnifiedDimensionCandidateInfo,
                                             createdDim As Object,
                                             keptFingerprints As ISet(Of String),
                                             summary As UnifiedDimensioningViewSummary,
                                             result As UnifiedDimensioningResult)
            If createdDim Is Nothing Then Return

            Dim lineCount As Integer = 0
            Dim arcCount As Integer = 0
            Dim textCount As Integer = 0
            Dim displayOk As Boolean = DimensionPlacementService.TryReadDisplayDataCounts(createdDim, lineCount, arcCount, textCount) AndAlso (lineCount > 0 OrElse arcCount > 0 OrElse textCount > 0)

            Dim relatedCount As Integer = TryReadRelatedCount(createdDim)
            Dim createdState As DimensionCreationState = DimensionPlacementService.DiagnoseCreatedDimensionState(createdDim)
            Dim hasRange As Boolean = False
            Dim minX As Double = 0, minY As Double = 0, maxX As Double = 0, maxY As Double = 0
            hasRange = DimensionPlacementService.TryReadDimensionRangeValues(createdDim, minX, minY, maxX, maxY)
            If (Not hasRange OrElse IsAllZeroRange(minX, minY, maxX, maxY)) AndAlso TryUsePlannedRange(wrapper, minX, minY, maxX, maxY) Then
                hasRange = True
            End If
            If (Not hasRange OrElse IsAllZeroRange(minX, minY, maxX, maxY)) AndAlso TryUseSourceFallbackRange(wrapper, minX, minY, maxX, maxY) Then
                hasRange = True
            End If

            Log("[UNIDIM][PLACE][COLLISION_CHECK] view=" & wrapper.ViewName &
                " name=" & wrapper.Candidate.Name &
                " hasRange=" & hasRange.ToString() &
                " minX=" & Fmt(minX) &
                " minY=" & Fmt(minY) &
                " maxX=" & Fmt(maxX) &
                " maxY=" & Fmt(maxY) &
                " state=" & createdState.ToString() &
                " lineCount=" & lineCount.ToString(CultureInfo.InvariantCulture) &
                " arcCount=" & arcCount.ToString(CultureInfo.InvariantCulture) &
                " textCount=" & textCount.ToString(CultureInfo.InvariantCulture))

            Dim overlapsReserved As Boolean = IntersectsReservedZones(minX, minY, maxX, maxY, reservedZones)
            Dim visualReason As String = ""
            Dim visuallySane As Boolean = IsVisuallySane(wrapper, minX, minY, maxX, maxY, visualReason)
            Dim outOfSheet As Boolean = IsOutsideSheetBounds(sheetBounds, minX, minY, maxX, maxY)
            Dim allowRangeRelaxation As Boolean = wrapper.Candidate.Kind = CleanDimensionCandidateKind.HoleDiameter OrElse
                                                  wrapper.Candidate.Kind = CleanDimensionCandidateKind.Radius
            Dim relaxedRangeOk As Boolean = allowRangeRelaxation AndAlso displayOk AndAlso
                                            (createdState = DimensionCreationState.Connected OrElse relatedCount > 0)
            Dim badRange As Boolean = (Not hasRange OrElse IsZeroRange(minX, minY, maxX, maxY)) AndAlso Not relaxedRangeOk

            If Not displayOk OrElse badRange OrElse overlapsReserved OrElse outOfSheet OrElse Not visuallySane Then
                wrapper.ResultState = UnifiedDimensionValidationState.InvalidDeleted
                wrapper.ResultReason = If(Not displayOk,
                                          "no_display_data",
                                          If(badRange,
                                             If(Not hasRange, "no_range", "collision_or_zero"),
                                             If(overlapsReserved,
                                                "reserved_zone_overlap",
                                                If(outOfSheet,
                                                   "out_of_sheet",
                                                   If(Not visuallySane, visualReason, "collision_or_zero")))))
                result.DimensionsDeleted += 1
                summary.Deleted += 1
                If wrapper.IsFlatView Then result.FlatDeletedCount += 1
                DimensionPlacementService.TryDeleteDimension(createdDim)
                Log("[UNIDIM][VALIDATE][DELETE] view=" & wrapper.ViewName &
                    " name=" & wrapper.Candidate.Name &
                    " reason=" & wrapper.ResultReason)
                Return
            End If

            If createdState = DimensionCreationState.Failed Then
                wrapper.ResultState = UnifiedDimensionValidationState.InvalidDeleted
                wrapper.ResultReason = "diagnosed_failed"
                result.DimensionsDeleted += 1
                summary.Deleted += 1
                If wrapper.IsFlatView Then result.FlatDeletedCount += 1
                DimensionPlacementService.TryDeleteDimension(createdDim)
                Log("[UNIDIM][VALIDATE][DELETE] view=" & wrapper.ViewName &
                    " name=" & wrapper.Candidate.Name &
                    " reason=" & wrapper.ResultReason)
                Return
            End If

            Dim postKey As String = wrapper.SemanticKey & "|" &
                                    Math.Round(minX, 4).ToString("0.####", CultureInfo.InvariantCulture) & "|" &
                                    Math.Round(minY, 4).ToString("0.####", CultureInfo.InvariantCulture) & "|" &
                                    Math.Round(maxX, 4).ToString("0.####", CultureInfo.InvariantCulture) & "|" &
                                    Math.Round(maxY, 4).ToString("0.####", CultureInfo.InvariantCulture)
            If keptFingerprints IsNot Nothing AndAlso Not keptFingerprints.Add(postKey) Then
                wrapper.ResultState = UnifiedDimensionValidationState.InvalidDeleted
                wrapper.ResultReason = "post_duplicate"
                result.DimensionsDeleted += 1
                result.DuplicatesDroppedPost += 1
                summary.Deleted += 1
                If wrapper.IsFlatView Then result.FlatDeletedCount += 1
                DimensionPlacementService.TryDeleteDimension(createdDim)
                Log("[UNIDIM][DELETE] view=" & wrapper.ViewName &
                    " name=" & wrapper.Candidate.Name &
                    " reason=post_duplicate")
                Return
            End If

            wrapper.CreatedValue = TryReadDimensionValue(createdDim)
            If createdState = DimensionCreationState.Connected OrElse relatedCount > 0 Then
                wrapper.Connected = True
                wrapper.ResultState = UnifiedDimensionValidationState.Connected
                wrapper.ResultReason = If(relatedCount > 0, "related_count_positive", "diagnose_connected")
                result.DimensionsConnected += 1
                summary.Connected += 1
                If wrapper.IsFlatView Then result.FlatConnectedCount += 1
                Log("[UNIDIM][VALIDATE][CONNECTED] view=" & wrapper.ViewName &
                    " name=" & wrapper.Candidate.Name &
                    " related=" & relatedCount.ToString(CultureInfo.InvariantCulture))
            Else
                wrapper.FloatingVisible = True
                wrapper.ResultState = UnifiedDimensionValidationState.FloatingVisible
                wrapper.ResultReason = "display_ok_visible_state"
                result.DimensionsFloatingVisible += 1
                summary.FloatingVisible += 1
                Log("[UNIDIM][VALIDATE][FLOATING] view=" & wrapper.ViewName &
                    " name=" & wrapper.Candidate.Name)
            End If

            Log("[UNIDIM][KEEP] view=" & wrapper.ViewName & " name=" & wrapper.Candidate.Name)
        End Sub

        Private Sub ApplyFilteredCandidatesToPlan(plan As CleanDimensioningPlan,
                                                  candidates As IList(Of UnifiedDimensionCandidateInfo))
            If plan Is Nothing OrElse plan.ViewStudies Is Nothing Then Return

            Dim byView = candidates.
                Where(Function(c) c IsNot Nothing AndAlso c.Candidate IsNot Nothing).
                GroupBy(Function(c) c.ViewIndex).
                ToDictionary(Function(g) g.Key, Function(g) g.Select(Function(x) x.Candidate).ToList())

            For Each st In plan.ViewStudies
                If st Is Nothing OrElse st.View Is Nothing Then Continue For
                If byView.ContainsKey(st.View.ViewIndex) Then
                    st.Candidates = byView(st.View.ViewIndex)
                Else
                    st.Candidates = New List(Of CleanPlannedDimension)()
                End If
            Next
        End Sub

        Private Sub EnsureViewSummaries(profiles As IList(Of UnifiedDimensioningViewProfile),
                                        result As UnifiedDimensioningResult)
            If profiles Is Nothing OrElse result Is Nothing Then Return
            For Each profile In profiles
                If profile Is Nothing OrElse profile.View Is Nothing Then Continue For
                Dim summary = result.ViewSummaries.FirstOrDefault(Function(v) v.ViewIndex = profile.View.ViewIndex)
                If summary Is Nothing Then
                    summary = New UnifiedDimensioningViewSummary()
                    result.ViewSummaries.Add(summary)
                End If

                summary.ViewName = profile.View.ViewName
                summary.ViewIndex = profile.View.ViewIndex
                summary.Role = profile.View.RoleCandidate.ToString()
                summary.Score = profile.Score
                summary.IsFlatLikely = profile.IsFlatLikely
                summary.IsTrueFlat = profile.IsTrueFlat
                summary.BboxSuspect = profile.BboxSuspect
                summary.ProfileName = profile.ProfileName
                summary.Selected = profile.IsSelected
                summary.BboxText = "(" & Fmt(profile.View.SheetMinX) & ";" & Fmt(profile.View.SheetMinY) & ")-(" &
                                   Fmt(profile.View.SheetMaxX) & ";" & Fmt(profile.View.SheetMaxY) & ")"
                summary.HorizontalLines = profile.View.HorizontalLinesCount
                summary.VerticalLines = profile.View.VerticalLinesCount
                summary.InclinedLines = profile.View.InclinedLinesCount
                summary.Circles = profile.View.CirclesCount
                summary.Arcs = profile.View.ArcsCount
                summary.Splines = profile.View.SplinesCount
                If profile.BboxWasNormalized Then summary.Notes.Add("bbox_normalized=True")
                If Not String.IsNullOrWhiteSpace(profile.SkipReason) Then summary.Notes.Add("skip=" & profile.SkipReason)
            Next
        End Sub

        Private Sub UpdateCandidateGeneratedCounts(candidateInfos As IList(Of UnifiedDimensionCandidateInfo),
                                                   result As UnifiedDimensioningResult)
            If candidateInfos Is Nothing OrElse result Is Nothing Then Return
            For Each group In candidateInfos.Where(Function(c) c IsNot Nothing).GroupBy(Function(c) c.ViewIndex)
                Dim summary = result.ViewSummaries.FirstOrDefault(Function(v) v.ViewIndex = group.Key)
                If summary Is Nothing Then Continue For
                summary.CandidatesGenerated += group.Count()
            Next
        End Sub

        Private Function CreateCleanEngine() As CleanDimensioningEngineV1
            Return New CleanDimensioningEngineV1(AddressOf Log) With {
                .EnableHybridEnrichment = True,
                .EnableExtendedElementCandidates = True,
                .SmallSideMinimumRaw = 0.00001R,
                .EnableFinalDimensionColor = False,
                .EngineLabel = "Unified DIM V1"
            }
        End Function

        Private Function RunWithDraft(dftPath As String,
                                      work As Func(Of DraftDocument, UnifiedDimensioningResult)) As UnifiedDimensioningResult
            Dim app As Application = Nothing
            Dim draft As DraftDocument = Nothing
            Dim openedHere As Boolean = False
            Dim createdApp As Boolean = False

            Try
                OleMessageFilter.Register()
                Try
                    app = CType(Marshal.GetActiveObject("SolidEdge.Application"), Application)
                Catch
                    Dim appType As Type = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
                    If appType Is Nothing Then Throw New InvalidOperationException("Solid Edge no esta registrado.")
                    app = CType(Activator.CreateInstance(appType), Application)
                    createdApp = True
                End Try

                If app Is Nothing Then Throw New InvalidOperationException("No se pudo abrir Solid Edge.")
                Try
                    app.Visible = True
                Catch
                End Try

                Dim openDoc As Object = FindOpenDraftDocument(app, dftPath)
                If openDoc Is Nothing Then
                    openDoc = app.Documents.Open(dftPath)
                    openedHere = True
                End If

                draft = TryCast(openDoc, DraftDocument)
                If draft Is Nothing Then Throw New InvalidCastException("El documento no es DraftDocument.")
                Return work(draft)
            Finally
                Try
                    If draft IsNot Nothing Then draft.Activate()
                Catch
                End Try
                Try
                    If draft IsNot Nothing AndAlso Marshal.IsComObject(draft) Then Marshal.ReleaseComObject(draft)
                Catch
                End Try
                Try
                    If createdApp AndAlso app IsNot Nothing Then app.Quit()
                Catch
                End Try
                Try
                    If app IsNot Nothing AndAlso Marshal.IsComObject(app) Then Marshal.ReleaseComObject(app)
                Catch
                End Try
                Try
                    OleMessageFilter.Revoke()
                Catch
                End Try
            End Try
        End Function

        Private Function EnumerateSheets(draft As DraftDocument) As List(Of Object)
            Dim result As New List(Of Object)()
            If draft Is Nothing Then Return result

            Dim sheets As Object = Nothing
            Try
                sheets = draft.Sheets
            Catch
                Return result
            End Try

            Dim count As Integer = 0
            Try
                count = Convert.ToInt32(CallByName(sheets, "Count", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                count = 0
            End Try

            For i As Integer = 1 To count
                Try
                    Dim sheet = CallByName(sheets, "Item", CallType.Method, i)
                    If sheet IsNot Nothing Then result.Add(sheet)
                Catch
                End Try
            Next

            If result.Count = 0 Then
                Try
                    result.Add(draft.ActiveSheet)
                Catch
                End Try
            End If

            Return result
        End Function

        Private Shared Function ShouldSkipSheet(sheet As Object) As Boolean
            If sheet Is Nothing Then Return True
            Dim name = SafeName(sheet, "")
            If String.IsNullOrWhiteSpace(name) Then Return False
            Dim n = name.Trim().ToLowerInvariant()
            Return n = "2d model" OrElse
                   n = "hoja a4" OrElse
                   n = "hoja a4v" OrElse
                   n = "hoja a3" OrElse
                   n = "hoja a3v" OrElse
                   n = "a2_hz" OrElse
                   n = "a2_v" OrElse
                   n = "a1_hz" OrElse
                   n = "a1_v"
        End Function

        Private Sub ActivateSheet(sheet As Object)
            If sheet Is Nothing Then Return
            Try
                CallByName(sheet, "Activate", CallType.Method)
            Catch
            End Try
        End Sub

        Private Function GetOrCreateViewSummary(wrapper As UnifiedDimensionCandidateInfo,
                                                profiles As IList(Of UnifiedDimensioningViewProfile),
                                                result As UnifiedDimensioningResult) As UnifiedDimensioningViewSummary
            Dim summary = result.ViewSummaries.FirstOrDefault(Function(v) v.ViewIndex = wrapper.ViewIndex)
            If summary IsNot Nothing Then Return summary

            Dim profile = profiles.FirstOrDefault(Function(p) p IsNot Nothing AndAlso p.View IsNot Nothing AndAlso p.View.ViewIndex = wrapper.ViewIndex)
            summary = New UnifiedDimensioningViewSummary With {
                .ViewName = wrapper.ViewName,
                .ViewIndex = wrapper.ViewIndex,
                .Role = If(profile Is Nothing OrElse profile.View Is Nothing, "", profile.View.RoleCandidate.ToString()),
                .Score = If(profile Is Nothing, 0, profile.Score),
                .IsFlatLikely = If(profile Is Nothing, False, profile.IsFlatLikely),
                .IsTrueFlat = If(profile Is Nothing, False, profile.IsTrueFlat),
                .BboxSuspect = If(profile Is Nothing, False, profile.BboxSuspect),
                .ProfileName = If(profile Is Nothing, "", profile.ProfileName),
                .Selected = True
            }

            If profile IsNot Nothing AndAlso profile.View IsNot Nothing Then
                summary.BboxText = "(" & Fmt(profile.View.SheetMinX) & ";" & Fmt(profile.View.SheetMinY) & ")-(" &
                                   Fmt(profile.View.SheetMaxX) & ";" & Fmt(profile.View.SheetMaxY) & ")"
                summary.HorizontalLines = profile.View.HorizontalLinesCount
                summary.VerticalLines = profile.View.VerticalLinesCount
                summary.InclinedLines = profile.View.InclinedLinesCount
                summary.Circles = profile.View.CirclesCount
                summary.Arcs = profile.View.ArcsCount
                summary.Splines = profile.View.SplinesCount
            End If

            result.ViewSummaries.Add(summary)
            Return summary
        End Function

        Private Shared Function ReadSheetBounds(sheet As Object,
                                                profiles As IList(Of UnifiedDimensioningViewProfile),
                                                reservedZones As IList(Of ReservedZone)) As UnifiedSheetBoundsInfo
            Dim minX As Double = 0, minY As Double = 0, maxX As Double = 0, maxY As Double = 0
            If TryReadSheetRange(sheet, minX, minY, maxX, maxY) Then
                Return New UnifiedSheetBoundsInfo With {
                    .MinX = minX,
                    .MinY = minY,
                    .MaxX = maxX,
                    .MaxY = maxY
                }
            End If

            Dim hasAny As Boolean = False
            Dim aggMinX As Double = Double.MaxValue
            Dim aggMinY As Double = Double.MaxValue
            Dim aggMaxX As Double = Double.MinValue
            Dim aggMaxY As Double = Double.MinValue

            If profiles IsNot Nothing Then
                For Each profile In profiles
                    If profile Is Nothing OrElse profile.View Is Nothing Then Continue For
                    hasAny = True
                    aggMinX = Math.Min(aggMinX, profile.View.SheetMinX)
                    aggMinY = Math.Min(aggMinY, profile.View.SheetMinY)
                    aggMaxX = Math.Max(aggMaxX, profile.View.SheetMaxX)
                    aggMaxY = Math.Max(aggMaxY, profile.View.SheetMaxY)
                Next
            End If

            If reservedZones IsNot Nothing Then
                For Each zone In reservedZones
                    If zone Is Nothing Then Continue For
                    hasAny = True
                    aggMinX = Math.Min(aggMinX, zone.MinX)
                    aggMinY = Math.Min(aggMinY, zone.MinY)
                    aggMaxX = Math.Max(aggMaxX, zone.MaxX)
                    aggMaxY = Math.Max(aggMaxY, zone.MaxY)
                Next
            End If

            If Not hasAny Then Return Nothing

            Dim padX = Math.Max((aggMaxX - aggMinX) * 0.15R, 0.03R)
            Dim padY = Math.Max((aggMaxY - aggMinY) * 0.15R, 0.03R)
            Return New UnifiedSheetBoundsInfo With {
                .MinX = aggMinX - padX,
                .MinY = aggMinY - padY,
                .MaxX = aggMaxX + padX,
                .MaxY = aggMaxY + padY
            }
        End Function

        Private Shared Function IsVisuallySane(wrapper As UnifiedDimensionCandidateInfo,
                                               minX As Double,
                                               minY As Double,
                                               maxX As Double,
                                               maxY As Double,
                                               ByRef reason As String) As Boolean
            reason = ""
            If wrapper Is Nothing OrElse wrapper.Candidate Is Nothing Then
                reason = "visual_unknown"
                Return False
            End If

            Dim bodyWidth = Math.Max(0.001R, Math.Abs(wrapper.Candidate.BodySheetMaxX - wrapper.Candidate.BodySheetMinX))
            Dim bodyHeight = Math.Max(0.001R, Math.Abs(wrapper.Candidate.BodySheetMaxY - wrapper.Candidate.BodySheetMinY))
            Dim maxGap = Math.Max(bodyWidth, bodyHeight) * 1.35R
            If DistanceFromBody(wrapper.Candidate, minX, minY, maxX, maxY) > maxGap Then
                reason = "too_far_from_view"
                Return False
            End If

            If wrapper.Candidate.Kind = CleanDimensionCandidateKind.Radius AndAlso wrapper.Candidate.SourceArc1 IsNot Nothing Then
                Dim radius = Math.Abs(wrapper.Candidate.SourceArc1.SheetRadius)
                If radius > Math.Max(bodyWidth, bodyHeight) * 0.8R Then
                    reason = "radius_non_manufacturing"
                    Return False
                End If
            End If

            If wrapper.Candidate.Kind = CleanDimensionCandidateKind.HoleDiameter Then
                Dim rangeW = Math.Abs(maxX - minX)
                Dim rangeH = Math.Abs(maxY - minY)
                If rangeW > bodyWidth * 0.75R AndAlso rangeH > bodyHeight * 0.75R Then
                    reason = "diameter_visual_blowup"
                    Return False
                End If
            End If

            Return True
        End Function

        Private Shared Function DistanceFromBody(candidate As CleanPlannedDimension,
                                                 minX As Double,
                                                 minY As Double,
                                                 maxX As Double,
                                                 maxY As Double) As Double
            If candidate Is Nothing Then Return Double.MaxValue

            Dim dx As Double = 0.0R
            If maxX < candidate.BodySheetMinX Then
                dx = candidate.BodySheetMinX - maxX
            ElseIf minX > candidate.BodySheetMaxX Then
                dx = minX - candidate.BodySheetMaxX
            End If

            Dim dy As Double = 0.0R
            If maxY < candidate.BodySheetMinY Then
                dy = candidate.BodySheetMinY - maxY
            ElseIf minY > candidate.BodySheetMaxY Then
                dy = minY - candidate.BodySheetMaxY
            End If

            Return Math.Max(dx, dy)
        End Function

        Private Shared Sub IncrementCounter(dict As IDictionary(Of String, Integer), key As String)
            If dict Is Nothing OrElse String.IsNullOrWhiteSpace(key) Then Return
            If Not dict.ContainsKey(key) Then dict(key) = 0
            dict(key) += 1
        End Sub

        Private Shared Sub IncrementTypeCounter(result As UnifiedDimensioningResult, key As String)
            If result Is Nothing Then Return
            IncrementCounter(result.CandidateStatsByType, key)
        End Sub

        Private Shared Function NormalizeTrackReason(reason As String) As String
            Dim text = If(reason, String.Empty).Trim()
            If text.Length = 0 Then Return "Unknown"
            Return text.Replace(" ", "")
        End Function

        Private Shared Function FindOpenDraftDocument(app As Application, dftPath As String) As Object
            If app Is Nothing OrElse String.IsNullOrWhiteSpace(dftPath) Then Return Nothing
            Dim wanted = Path.GetFullPath(dftPath)
            Try
                Dim documents As Object = app.Documents
                Dim count As Integer = CInt(documents.Count)
                For i As Integer = 1 To count
                    Dim doc As Object = documents.Item(i)
                    Dim fullName As String = CStr(CallByName(doc, "FullName", CallType.Get))
                    If String.Equals(Path.GetFullPath(fullName), wanted, StringComparison.OrdinalIgnoreCase) Then
                        Return doc
                    End If
                Next
            Catch
            End Try
            Return Nothing
        End Function

        Private Shared Function SafeName(item As Object, fallbackName As String) As String
            If item Is Nothing Then Return fallbackName
            Try
                Return Convert.ToString(CallByName(item, "Name", CallType.Get))
            Catch
                Return fallbackName
            End Try
        End Function

        Private Shared Function TryReadRelatedCount(dimensionObj As Object) As Integer
            If dimensionObj Is Nothing Then Return 0
            Try
                Dim count As Integer = 0
                CallByName(dimensionObj, "GetRelatedCount", CallType.Method, count)
                Return count
            Catch
            End Try
            Try
                Return Convert.ToInt32(CallByName(dimensionObj, "GetRelatedCount", CallType.Method), CultureInfo.InvariantCulture)
            Catch
                Return 0
            End Try
        End Function

        Private Shared Function TryReadDimensionValue(dimensionObj As Object) As Double
            If dimensionObj Is Nothing Then Return 0.0R
            Try
                Return Convert.ToDouble(CallByName(dimensionObj, "Value", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return 0.0R
            End Try
        End Function

        Private Shared Sub ApplyDisplayPrefix(dimensionObj As Object, wrapper As UnifiedDimensionCandidateInfo)
            If dimensionObj Is Nothing OrElse wrapper Is Nothing OrElse String.IsNullOrWhiteSpace(wrapper.DisplayPrefix) Then Return
            Try
                CallByName(dimensionObj, "Prefix", CallType.Let, wrapper.DisplayPrefix)
            Catch
            End Try
        End Sub

        Private Shared Function IsZeroRange(minX As Double, minY As Double, maxX As Double, maxY As Double) As Boolean
            Dim width As Double = Math.Abs(maxX - minX)
            Dim height As Double = Math.Abs(maxY - minY)
            Return width <= 0.0000001R AndAlso height <= 0.0000001R
        End Function

        Private Shared Function IsAllZeroRange(minX As Double, minY As Double, maxX As Double, maxY As Double) As Boolean
            Return Math.Abs(minX) <= 0.0000001R AndAlso
                   Math.Abs(minY) <= 0.0000001R AndAlso
                   Math.Abs(maxX) <= 0.0000001R AndAlso
                   Math.Abs(maxY) <= 0.0000001R
        End Function

        Private Shared Function TryUsePlannedRange(wrapper As UnifiedDimensionCandidateInfo,
                                                   ByRef minX As Double,
                                                   ByRef minY As Double,
                                                   ByRef maxX As Double,
                                                   ByRef maxY As Double) As Boolean
            If wrapper Is Nothing OrElse wrapper.Candidate Is Nothing Then Return False

            Dim c = wrapper.Candidate
            If Not AreFinite(c.RangeMinX, c.RangeMinY, c.RangeMaxX, c.RangeMaxY) Then Return False

            minX = Math.Min(c.RangeMinX, c.RangeMaxX)
            minY = Math.Min(c.RangeMinY, c.RangeMaxY)
            maxX = Math.Max(c.RangeMinX, c.RangeMaxX)
            maxY = Math.Max(c.RangeMinY, c.RangeMaxY)
            Return True
        End Function

        Private Shared Function TryUseSourceFallbackRange(wrapper As UnifiedDimensionCandidateInfo,
                                                          ByRef minX As Double,
                                                          ByRef minY As Double,
                                                          ByRef maxX As Double,
                                                          ByRef maxY As Double) As Boolean
            If wrapper Is Nothing OrElse wrapper.Candidate Is Nothing Then Return False
            Dim c = wrapper.Candidate

            If c.SourceCircle1 IsNot Nothing Then
                Dim r = Math.Max(Math.Abs(c.SourceCircle1.SheetRadius), 0.002R)
                minX = c.SourceCircle1.SheetCenterX - r
                minY = c.SourceCircle1.SheetCenterY - r
                maxX = c.SourceCircle1.SheetCenterX + r
                maxY = c.SourceCircle1.SheetCenterY + r
                Return True
            End If

            If c.SourceArc1 IsNot Nothing Then
                minX = Math.Min(c.SourceArc1.SheetStartX, c.SourceArc1.SheetEndX)
                minY = Math.Min(c.SourceArc1.SheetStartY, c.SourceArc1.SheetEndY)
                maxX = Math.Max(c.SourceArc1.SheetStartX, c.SourceArc1.SheetEndX)
                maxY = Math.Max(c.SourceArc1.SheetStartY, c.SourceArc1.SheetEndY)
                Dim r = Math.Max(Math.Abs(c.SourceArc1.SheetRadius) * 0.25R, 0.002R)
                minX -= r
                minY -= r
                maxX += r
                maxY += r
                Return True
            End If

            Return False
        End Function

        Private Function CollectReservedZones(draft As DraftDocument, sheet As Object) As List(Of ReservedZone)
            Dim zones As New List(Of ReservedZone)()
            Dim partListZone = MeasurePartListZone(draft)
            If partListZone IsNot Nothing Then
                zones.Add(partListZone)
                Log("[UNIDIM][ZONE][PARTSLIST] " & partListZone.ToLogString())
            End If

            Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
            If TryReadSheetRange(sheet, x1, y1, x2, y2) Then
                Dim sMinX = Math.Min(x1, x2)
                Dim sMinY = Math.Min(y1, y2)
                Dim sMaxX = Math.Max(x1, x2)
                Dim sMaxY = Math.Max(y1, y2)

                zones.Add(New ReservedZone With {
                    .ZoneName = "TITLEBLOCK",
                    .MinX = sMinX + (sMaxX - sMinX) * 0.7R,
                    .MinY = sMinY,
                    .MaxX = sMaxX,
                    .MaxY = sMinY + (sMaxY - sMinY) * 0.2R,
                    .Notes = "sheet_ratio_fallback"
                })

                zones.Add(New ReservedZone With {
                    .ZoneName = "TOP_HEADER",
                    .MinX = sMinX,
                    .MinY = sMaxY - (sMaxY - sMinY) * 0.09R,
                    .MaxX = sMinX + (sMaxX - sMinX) * 0.42R,
                    .MaxY = sMaxY,
                    .Notes = "top_header_guard"
                })
            End If

            Return zones
        End Function

        Private Shared Function MeasurePartListZone(draft As DraftDocument) As ReservedZone
            If draft Is Nothing Then Return Nothing

            Dim partLists As Object = Nothing
            For Each propertyName In New String() {"PartsLists", "PartsListTables"}
                Try
                    partLists = CallByName(draft, propertyName, CallType.Get)
                Catch
                    partLists = Nothing
                End Try
                If partLists IsNot Nothing Then Exit For
            Next
            If partLists Is Nothing Then Return Nothing

            Dim partList As Object = Nothing
            Try
                partList = CallByName(partLists, "Item", CallType.Method, 1)
            Catch
                partList = Nothing
            End Try
            If partList Is Nothing Then Return Nothing

            Dim minX As Double = 0, minY As Double = 0, maxX As Double = 0, maxY As Double = 0
            If Not TryReadObjectRange(partList, minX, minY, maxX, maxY) Then Return Nothing

            Return New ReservedZone With {
                .ZoneName = "PARTSLIST",
                .MinX = Math.Min(minX, maxX),
                .MinY = Math.Min(minY, maxY),
                .MaxX = Math.Max(minX, maxX),
                .MaxY = Math.Max(minY, maxY),
                .Notes = "measured_from_draft"
            }
        End Function

        Private Shared Function TryReadObjectRange(item As Object,
                                                   ByRef minX As Double,
                                                   ByRef minY As Double,
                                                   ByRef maxX As Double,
                                                   ByRef maxY As Double) As Boolean
            minX = 0 : minY = 0 : maxX = 0 : maxY = 0
            If item Is Nothing Then Return False
            Try
                Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
                CallByName(item, "Range", CallType.Method, x1, y1, x2, y2)
                minX = Math.Min(x1, x2)
                minY = Math.Min(y1, y2)
                maxX = Math.Max(x1, x2)
                maxY = Math.Max(y1, y2)
                Return AreFinite(minX, minY, maxX, maxY)
            Catch
                Return False
            End Try
        End Function

        Private Shared Function TryReadSheetRange(sheet As Object,
                                                  ByRef minX As Double,
                                                  ByRef minY As Double,
                                                  ByRef maxX As Double,
                                                  ByRef maxY As Double) As Boolean
            Return TryReadObjectRange(sheet, minX, minY, maxX, maxY)
        End Function

        Private Shared Function IntersectsReservedZones(minX As Double,
                                                        minY As Double,
                                                        maxX As Double,
                                                        maxY As Double,
                                                        reservedZones As IList(Of ReservedZone)) As Boolean
            If reservedZones Is Nothing Then Return False
            For Each zone In reservedZones
                If zone Is Nothing Then Continue For
                If Not (maxX < zone.MinX OrElse minX > zone.MaxX OrElse maxY < zone.MinY OrElse minY > zone.MaxY) Then
                    Return True
                End If
            Next
            Return False
        End Function

        Private Shared Function IsOutsideSheetBounds(sheetBounds As UnifiedSheetBoundsInfo,
                                                     minX As Double,
                                                     minY As Double,
                                                     maxX As Double,
                                                     maxY As Double) As Boolean
            If sheetBounds Is Nothing Then Return False
            Dim tolX = Math.Max((sheetBounds.MaxX - sheetBounds.MinX) * 0.05R, 0.01R)
            Dim tolY = Math.Max((sheetBounds.MaxY - sheetBounds.MinY) * 0.05R, 0.01R)
            Return minX < sheetBounds.MinX - tolX OrElse
                   maxX > sheetBounds.MaxX + tolX OrElse
                   minY < sheetBounds.MinY - tolY OrElse
                   maxY > sheetBounds.MaxY + tolY
        End Function

        Private Shared Function AreFinite(ParamArray values() As Double) As Boolean
            If values Is Nothing OrElse values.Length = 0 Then Return False
            For Each value In values
                If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
            Next
            Return True
        End Function

        Private Shared Function IsInTitleBlockZone(sheet As Sheet,
                                                   minX As Double,
                                                   minY As Double,
                                                   maxX As Double,
                                                   maxY As Double) As Boolean
            If sheet Is Nothing Then Return False
            Try
                Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
                CallByName(sheet, "Range", CallType.Method, x1, y1, x2, y2)
                Dim sMinX = Math.Min(x1, x2)
                Dim sMinY = Math.Min(y1, y2)
                Dim sMaxX = Math.Max(x1, x2)
                Dim sMaxY = Math.Max(y1, y2)

                Dim zoneMinX = sMinX + (sMaxX - sMinX) * 0.7R
                Dim zoneMaxX = sMaxX
                Dim zoneMinY = sMinY
                Dim zoneMaxY = sMinY + (sMaxY - sMinY) * 0.2R

                Return Not (maxX < zoneMinX OrElse minX > zoneMaxX OrElse maxY < zoneMinY OrElse minY > zoneMaxY)
            Catch
                Return False
            End Try
        End Function

        Private Shared Function Fmt(value As Double) As String
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function OneLine(text As String) As String
            Return If(text, String.Empty).Replace(vbCr, " ").Replace(vbLf, " ").Trim()
        End Function

        Private Sub Log(message As String)
            _log?.Invoke(message)
        End Sub
    End Class

End Namespace
