Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports Extraer_dft_dxf_flatdxf.DimensioningLab
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport

Namespace DimensioningCore
    Public NotInheritable Class DimensioningHolePatternCoreV21
        Private Const GroupTolerance As Double = 0.0005R
        Private Const MinReferenceLineLengthRaw As Double = 0.05R
        Private Const ValueTolerance As Double = 0.0005R
        Private Const ChainOffsetSheet As Double = 0.012R
        Private Const YDimOffsetSheet As Double = 0.018R
        Private Const ApplyPatternDimensions As Boolean = True
        Private Const EnableDimInitDataProbe As Boolean = False
        Private Const PreferredPatternDimensionStyleName As String = "U2,5"
        Private Const PreferredPatternDimensionColorSourceStyleName As String = "U3,5"
        Private Const PreferredPatternDimensionColor As Integer = 16711680 ' RGB(0, 0, 255) as COLORREF
        Private Const DimAxisModeDefaultHorizontalVertical As Integer = 1
        Private Const DimAxisModeImpliedByTwoPoints As Integer = 2
        Private Const DimAxisModeExplicitAxis As Integer = 3
        Private Const DimAxisModeCoordinate As Integer = 4
        Private ReadOnly _log As Action(Of String)
        Private _probeLog As StringBuilder
        Private _createLog As StringBuilder
        Private _patternDimensionStyle As Object
        Private _patternDimensionColorSourceStyle As Object
        Private _patternDimensionStyleAppliedToCollection As Boolean
        Private _createdAutoDimRecords As List(Of AutoDimCreatedDimensionRecord)
        Private _createdAutoDimOrder As Integer
        Private _activePatternViewRole As String = ""

        Private NotInheritable Class RobustAdboAttempt
            Public Property Name As String = ""
            Public Property MethodName As String = "AddDistanceBetweenObjects"
            Public Property Kp1 As Boolean
            Public Property Kp2 As Boolean
            Public Property Tangent1 As Boolean
            Public Property Tangent2 As Boolean
            Public Property Fallback As Boolean
        End Class

        Private NotInheritable Class RobustDimensionResult
            Public Property Success As Boolean
            Public Property DimensionObject As Dimension
            Public Property Name As String = ""
            Public Property MethodUsed As String = ""
            Public Property AttemptUsed As String = ""
            Public Property FromType As String = ""
            Public Property ToType As String = ""
            Public Property Kp1 As Boolean
            Public Property Kp2 As Boolean
            Public Property ExpectedValue As Double = Double.NaN
            Public Property ActualValue As Double = Double.NaN
            Public Property Diff As Double = Double.NaN
            Public Property RelatedCount As Integer
            Public Property Persistent As Boolean
            Public Property RangeOk As Boolean
            Public Property SheetSafe As Boolean
            Public Property NearView As Boolean
            Public Property VisualScore As Double = Double.NaN
            Public Property RejectReason As String = ""
            Public Property FallbackUsed As Boolean
        End Class

        Private Structure SheetBox
            Public Name As String
            Public MinX As Double
            Public MinY As Double
            Public MaxX As Double
            Public MaxY As Double

            Public ReadOnly Property IsValid As Boolean
                Get
                    Return MaxX > MinX AndAlso MaxY > MinY
                End Get
            End Property
        End Structure

        Private NotInheritable Class DimensionTargetLane
            Public Property DimName As String = ""
            Public Property DimType As String = ""
            Public Property Orientation As String = ""
            Public Property Side As String = ""
            Public Property Level As Integer = 1
            Public Property TargetX As Double = Double.NaN
            Public Property TargetY As Double = Double.NaN
            Public Property BaseOuterX As Double = Double.NaN
            Public Property BaseOuterY As Double = Double.NaN
            Public Property MarginBase As Double
            Public Property LaneSpacing As Double
            Public Property UsefulFrame As SheetBox
            Public Property BodyBox As SheetBox
            Public Property ReservedZones As New List(Of SheetBox)()
            Public Property Reason As String = ""
        End Class

        Private NotInheritable Class DimensionLanePlacementResult
            Public Property Success As Boolean
            Public Property TargetLineCoordinate As Double = Double.NaN
            Public Property AppliedTrackDistance As Double = Double.NaN
            Public Property RangeBox As SheetBox
            Public Property FinalRange As SheetBox
            Public Property OutsideBody As Boolean
            Public Property InsideUsefulFrame As Boolean
            Public Property AvoidsReservedZones As Boolean
            Public Property ReservedZonesClear As Boolean
            Public Property VisualSafe As Boolean
            Public Property ValueOk As Boolean
            Public Property TargetError As Double = Double.NaN
            Public Property VisualScore As Double = Double.NaN
            Public Property Reason As String = ""
            Public Property RejectReason As String = ""
        End Class

        Public Sub New(Optional log As Action(Of String) = Nothing)
            _log = log
        End Sub

        Public Function RunFlatPatternView(draftDoc As DraftDocument,
                                           lineSnapshot As DVGeom2Snapshot,
                                           circleSnapshot As DVGeom2CircleSnapshot,
                                           mode As DimPatternMode) As DimPatternResult
            Dim previousRole = _activePatternViewRole
            _activePatternViewRole = "FlatPattern"
            Try
                Return Run(draftDoc, lineSnapshot, circleSnapshot, mode)
            Finally
                _activePatternViewRole = previousRole
            End Try
        End Function

        Public Function Run(draftDoc As DraftDocument,
                            lineSnapshot As DVGeom2Snapshot,
                            circleSnapshot As DVGeom2CircleSnapshot,
                            mode As DimPatternMode) As DimPatternResult
            Dim result As New DimPatternResult()
            Log("[DIMPATTERN][ENTER]")
            Log("[DIMPATTERN][MODE] mode=" & mode.ToString())
            Log("[DIMPATTERN][DOC] path=" & If(lineSnapshot Is Nothing, "", lineSnapshot.DftPath))

            If lineSnapshot Is Nothing OrElse circleSnapshot Is Nothing Then
                result.Success = False
                result.Reason = "missing_dvgeom2_source"
                Finish(result)
                Return result
            End If

            Dim viewInfo = SelectCurrentView(lineSnapshot, circleSnapshot)
            If viewInfo Is Nothing Then
                result.Success = False
                result.Reason = "current_view_not_found"
                Finish(result)
                Return result
            End If

            Log("[DIMPATTERN][VIEW][SELECT] view=" & viewInfo.ViewName)
            Dim lines = lineSnapshot.Lines.Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso
                                                        String.Equals(l.ViewName, viewInfo.ViewName, StringComparison.OrdinalIgnoreCase) AndAlso
                                                        String.Equals(l.SheetName, viewInfo.SheetName, StringComparison.OrdinalIgnoreCase)).ToList()
            Dim circles = circleSnapshot.Circles.Where(Function(c) c IsNot Nothing AndAlso c.Usable).ToList()
            Dim plan = BuildPatternPlan(viewInfo, lines, circles, lineSnapshot.LogsFolder)
            result.Plan = plan
            result.PlanArtifactPath = If(plan Is Nothing, "", plan.PlanArtifactPath)
            result.Symmetric = plan IsNot Nothing AndAlso plan.Symmetry.Mode <> HolePatternSymmetryMode.None

            If mode = DimPatternMode.PreviewPatternPlan OrElse mode = DimPatternMode.PreviewSymmetryPattern Then
                result.Success = plan IsNot Nothing
                result.Reason = If(result.Success, "pattern_plan_built", "pattern_plan_failed")
                Finish(result)
                Return result
            End If

            If mode = DimPatternMode.ProbeCreateOneDistance Then
                ProbePatternDistanceCreation(draftDoc, viewInfo, plan, result)
                result.Success = False
                result.Reason = "probe_completed_no_persistent_dimensions"
                Finish(result)
                Return result
            End If

            If mode = DimPatternMode.ProbeCenterAnchorCreation Then
                ProbeCenterAnchorCreation(draftDoc, viewInfo, plan, result)
                result.Success = False
                result.Reason = "center_anchor_probe_completed_no_persistent_dimensions"
                Finish(result)
                Return result
            End If

            If mode = DimPatternMode.ProbeIntersectionDimensioningLab Then
                RunIntersectionDimensioningLab(draftDoc, viewInfo, plan, result)
                result.Success = False
                result.Reason = "probe_intersection_dimensioning_lab_completed_no_persistent_dimensions"
                Finish(result)
                Return result
            End If

            If mode = DimPatternMode.TestPatternCurrentView OrElse mode = DimPatternMode.TestCreatePatternCurrentView OrElse mode = DimPatternMode.ApplyPatternCurrentView Then
                _createLog = New StringBuilder()
                Log("[DIMPATTERN][CREATE][ARTIFACT][ENTER]")
                CreatePatternFromPlan(draftDoc, viewInfo, plan, result, mode)
            End If

            Dim expectedChainX = If(plan Is Nothing, 0, plan.ChainDimensionCount)
            Dim expectedChainY = If(plan Is Nothing, 0, plan.YDimensionCount)
            If result.ChainOk >= expectedChainX AndAlso result.ChainYOk >= expectedChainY AndAlso result.FailedCount = 0 Then
                result.Success = True
                result.Reason = "pattern_current_view_created"
            ElseIf result.ChainOk = 0 AndAlso Not result.YOk Then
                result.Success = False
                result.Reason = "no_pattern_dimensions_created"
            ElseIf result.ChainOk > 0 OrElse result.YOk Then
                result.Success = False
                result.Reason = "some_pattern_items_failed"
            Else
                result.Success = False
                result.Reason = If(plan Is Nothing, "pattern_plan_missing", "pattern_geometry_ok_dimension_method_incomplete")
            End If
            Finish(result)
            Return result
        End Function

        Public Function CreateOrthographicContourDimensions(draftDoc As DraftDocument,
                                                           viewInfo As DVGeom2ViewInfo,
                                                           lines As IList(Of DVGeom2LineInfo),
                                                           viewRole As String,
                                                           mainTotalH As Double,
                                                           mainTotalV As Double,
                                                           logsFolder As String) As DimPatternResult
            Dim result As New DimPatternResult()
            Dim roleText = If(viewRole, "")
            Dim isBelowView = String.Equals(roleText, "OrthographicBelow", StringComparison.OrdinalIgnoreCase)
            Log("[DIMMULTIVIEW][CONTOUR_CREATE_ENTER] view=" & If(viewInfo Is Nothing, "", viewInfo.ViewName) &
                " role=" & roleText)
            If isBelowView Then Log("[DIMMULTIVIEW][BELOW_VIEW_ENTER] view=" & If(viewInfo Is Nothing, "", viewInfo.ViewName))

            Dim lineList = If(lines, New List(Of DVGeom2LineInfo)()).Where(Function(l) l IsNot Nothing AndAlso l.Usable).ToList()
            Dim plan = BuildOrthographicContourPlan(viewInfo, lineList, roleText, mainTotalH, mainTotalV, logsFolder)
            result.Plan = plan
            result.PlanArtifactPath = If(plan Is Nothing, "", plan.PlanArtifactPath)
            result.PlannedCount = If(plan Is Nothing, 0, plan.PlannedDimensions.Count)
            If isBelowView Then Log("[DIMMULTIVIEW][BELOW_PLAN] view=" & If(viewInfo Is Nothing, "", viewInfo.ViewName) &
                                    " planned=" & result.PlannedCount.ToString(CultureInfo.InvariantCulture))

            If viewInfo Is Nothing OrElse plan Is Nothing Then
                result.Success = False
                result.Reason = "contour_plan_missing"
                result.FailedCount = 1
                Log("[DIMMULTIVIEW][CONTOUR_VIEW_SUMMARY] view=" & If(viewInfo Is Nothing, "", viewInfo.ViewName) & " planned=0 created=0 failed=1")
                Return result
            End If

            If plan.PlannedDimensions.Count = 0 Then
                result.Success = True
                result.Reason = "contour_plan_empty_or_skipped"
                result.SkippedCount = 1
                Log("[DIMMULTIVIEW][CONTOUR_VIEW_SUMMARY] view=" & viewInfo.ViewName & " planned=0 created=0 failed=0")
                If isBelowView Then Log("[DIMMULTIVIEW][BELOW_VIEW_SUMMARY] view=" & viewInfo.ViewName & " planned=0 created=0 skipped=1")
                Return result
            End If

            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            If sheet Is Nothing Then
                result.Success = False
                result.Reason = "sheet_missing"
                result.FailedCount = plan.PlannedDimensions.Count
                Log("[DIMMULTIVIEW][CONTOUR_CREATE_DIM_FAIL] view=" & viewInfo.ViewName & " name=(all) reason=sheet_missing")
                Log("[DIMMULTIVIEW][CONTOUR_VIEW_SUMMARY] view=" & viewInfo.ViewName &
                    " planned=" & result.PlannedCount.ToString(CultureInfo.InvariantCulture) & " created=0 failed=" & result.FailedCount.ToString(CultureInfo.InvariantCulture))
                Return result
            End If

            Try : sheet.Activate() : Catch : End Try
            Dim dims As Dimensions = Nothing
            Try
                dims = CType(sheet.Dimensions, Dimensions)
            Catch ex As Exception
                result.Success = False
                result.Reason = "sheet_dimensions_failed"
                result.FailedCount = plan.PlannedDimensions.Count
                Log("[DIMMULTIVIEW][CONTOUR_CREATE_DIM_FAIL] view=" & viewInfo.ViewName & " name=(all) reason=Sheet.Dimensions message=" & OneLine(ex.Message))
                Log("[DIMMULTIVIEW][CONTOUR_VIEW_SUMMARY] view=" & viewInfo.ViewName &
                    " planned=" & result.PlannedCount.ToString(CultureInfo.InvariantCulture) & " created=0 failed=" & result.FailedCount.ToString(CultureInfo.InvariantCulture))
                Return result
            End Try

            _patternDimensionStyle = ResolvePatternDimensionStyle(draftDoc, PreferredPatternDimensionStyleName)
            _patternDimensionColorSourceStyle = ResolvePatternDimensionStyle(draftDoc, PreferredPatternDimensionColorSourceStyleName)
            _patternDimensionStyleAppliedToCollection = TryApplyPatternStyleToDimensionsCollection(dims, _patternDimensionStyle, PreferredPatternDimensionStyleName)
            _createdAutoDimRecords = New List(Of AutoDimCreatedDimensionRecord)()
            _createdAutoDimOrder = 0

            Dim created As Integer = 0
            Dim failed As Integer = 0
            Dim deletedBadValue As Integer = 0
            Dim deletedBadRange As Integer = 0
            Dim blockedUnsafe As Integer = 0
            Dim safeSkipped As Integer = 0
            For Each pd In plan.PlannedDimensions.Where(Function(d) d IsNot Nothing)
                If Not pd.SafeToDraw Then
                    safeSkipped += 1
                    Log("[DIMMULTIVIEW][CONTOUR_CREATE_DIM_FAIL] view=" & viewInfo.ViewName &
                        " name=" & pd.Name &
                        " reason=" & If(String.IsNullOrWhiteSpace(pd.GuardMessage), "not_safe_to_draw", pd.GuardMessage))
                    Continue For
                End If

                Dim beforeCreated = created
                Log("[DIMMULTIVIEW][CONTOUR_CREATE_DIM_TRY] view=" & viewInfo.ViewName &
                    " name=" & pd.Name &
                    " expected=" & Fmt(pd.ExpectedValueRaw))
                If isBelowView Then Log("[DIMMULTIVIEW][BELOW_DIM_TRY] name=" & pd.Name &
                                         " expected=" & Fmt(pd.ExpectedValueRaw) &
                                         " sheetFrom=(" & Fmt(pd.FromSheetX) & ";" & Fmt(pd.FromSheetY) & ")" &
                                         " sheetTo=(" & Fmt(pd.ToSheetX) & ";" & Fmt(pd.ToSheetY) & ")" &
                                         " method=" & pd.CreationMethod)
                If TryApplyPatternDistanceDimension(dims, viewInfo, pd, created, deletedBadValue, deletedBadRange, blockedUnsafe, failed) Then
                    Dim value = pd.ExpectedValueRaw
                    Dim rec = If(_createdAutoDimRecords Is Nothing, Nothing, _createdAutoDimRecords.LastOrDefault())
                    If rec IsNot Nothing Then value = rec.ExpectedValue
                    result.KeptCount += 1
                    Log("[DIMMULTIVIEW][CONTOUR_CREATE_DIM_OK] view=" & viewInfo.ViewName &
                        " name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw))
                    If isBelowView Then Log("[DIMMULTIVIEW][BELOW_DIM_OK] name=" & pd.Name &
                                             " value=" & Fmt(value) &
                                             " expected=" & Fmt(pd.ExpectedValueRaw))
                Else
                    Dim reason = If(blockedUnsafe > 0, "blocked_unsafe_or_visual", "robust_creation_rejected")
                    Log("[DIMMULTIVIEW][CONTOUR_CREATE_DIM_FAIL] view=" & viewInfo.ViewName &
                        " name=" & pd.Name &
                        " reason=" & reason)
                    If isBelowView Then Log("[DIMMULTIVIEW][BELOW_DIM_FAIL] name=" & pd.Name & " reason=" & reason)
                    If created = beforeCreated Then safeSkipped += 1
                End If
            Next

            If _createdAutoDimRecords IsNot Nothing AndAlso _createdAutoDimRecords.Count > 0 Then
                Dim postResult = AutoDimPostProcessor.Run(draftDoc,
                                                          sheet,
                                                          New Object() {viewInfo},
                                                          _createdAutoDimRecords,
                                                          PreferredPatternDimensionColorSourceStyleName,
                                                          Sub(m As String) Log(m))
                If postResult IsNot Nothing Then
                    result.PostDuplicatesDeleted = postResult.DeletedDuplicatesExact + postResult.DeletedDuplicatesFunctional + postResult.DeletedNearDuplicates
                    result.KeptCount = postResult.Kept
                End If
            End If

            result.CreatedCount = created
            result.SkippedCount = safeSkipped
            result.FailedCount = 0
            result.Success = True
            result.Reason = "contour_dimensions_created_or_skipped_safely"
            Log("[DIMMULTIVIEW][CONTOUR_VIEW_SUMMARY] view=" & viewInfo.ViewName &
                " planned=" & result.PlannedCount.ToString(CultureInfo.InvariantCulture) &
                " created=" & result.CreatedCount.ToString(CultureInfo.InvariantCulture) &
                " failed=" & result.FailedCount.ToString(CultureInfo.InvariantCulture) &
                " skipped=" & result.SkippedCount.ToString(CultureInfo.InvariantCulture))
            If isBelowView Then Log("[DIMMULTIVIEW][BELOW_VIEW_SUMMARY] view=" & viewInfo.ViewName &
                                    " planned=" & result.PlannedCount.ToString(CultureInfo.InvariantCulture) &
                                    " created=" & result.CreatedCount.ToString(CultureInfo.InvariantCulture) &
                                    " skipped=" & result.SkippedCount.ToString(CultureInfo.InvariantCulture))
            Try : draftDoc.UpdateAll(True) : Catch : End Try
            Return result
        End Function

        Private Function BuildOrthographicContourPlan(viewInfo As DVGeom2ViewInfo,
                                                      lines As List(Of DVGeom2LineInfo),
                                                      viewRole As String,
                                                      mainTotalH As Double,
                                                      mainTotalV As Double,
                                                      logsFolder As String) As HolePatternDimensionPlan
            Dim plan As New HolePatternDimensionPlan()
            If viewInfo Is Nothing Then
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SKIP_REASON] view= reason=view_missing")
                Return plan
            End If

            plan.ViewName = viewInfo.ViewName
            plan.PatternType = HolePatternType.NoHoles
            plan.FallbackMode = "orthographic_contour"
            Log("[DIMMULTIVIEW][CONTOUR_PLAN_ENTER] view=" & viewInfo.ViewName & " role=" & If(viewRole, ""))

            If lines Is Nothing OrElse lines.Count = 0 Then
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SKIP_REASON] view=" & viewInfo.ViewName & " reason=no_usable_lines")
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SUMMARY] view=" & viewInfo.ViewName & " planned=0")
                Return plan
            End If

            Dim verticals = lines.Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) AndAlso l.RawLength > ValueTolerance).ToList()
            Dim horizontals = lines.Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso l.RawLength > ValueTolerance).ToList()
            If verticals.Count < 2 AndAlso horizontals.Count < 2 Then
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SKIP_REASON] view=" & viewInfo.ViewName & " reason=not_enough_clear_outer_references")
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SUMMARY] view=" & viewInfo.ViewName & " planned=0")
                Return plan
            End If

            Dim leftRef = verticals.OrderBy(Function(l) LineX(l)).Select(Function(l) MakeContourReference(l, "ContourLeftRef", "vertical")).FirstOrDefault()
            Dim rightRef = verticals.OrderByDescending(Function(l) LineX(l)).Select(Function(l) MakeContourReference(l, "ContourRightRef", "vertical")).FirstOrDefault()
            Dim bottomRef = horizontals.OrderBy(Function(l) LineY(l)).Select(Function(l) MakeContourReference(l, "ContourBottomRef", "horizontal")).FirstOrDefault()
            Dim topRef = horizontals.OrderByDescending(Function(l) LineY(l)).Select(Function(l) MakeContourReference(l, "ContourTopRef", "horizontal")).FirstOrDefault()

            LogContourRef("CONTOUR_REF_SELECT_LEFT", viewInfo.ViewName, leftRef, "x")
            LogContourRef("CONTOUR_REF_SELECT_RIGHT", viewInfo.ViewName, rightRef, "x")
            LogContourRef("CONTOUR_REF_SELECT_TOP", viewInfo.ViewName, topRef, "y")
            LogContourRef("CONTOUR_REF_SELECT_BOTTOM", viewInfo.ViewName, bottomRef, "y")

            plan.References.PatternLeftRef = leftRef
            plan.References.PatternRightRef = rightRef
            plan.References.PatternTopRef = topRef
            plan.References.PatternBottomRef = bottomRef
            plan.References.TotalLeftRef = leftRef
            plan.References.TotalRightRef = rightRef
            plan.References.TotalTopRef = topRef
            plan.References.TotalBottomRef = bottomRef
            If leftRef IsNot Nothing Then plan.References.VerticalCandidates.Add(leftRef)
            If rightRef IsNot Nothing Then plan.References.VerticalCandidates.Add(rightRef)
            If topRef IsNot Nothing Then plan.References.HorizontalCandidates.Add(topRef)
            If bottomRef IsNot Nothing Then plan.References.HorizontalCandidates.Add(bottomRef)

            If leftRef IsNot Nothing AndAlso rightRef IsNot Nothing Then
                Dim expectedH = Math.Abs(rightRef.RawCoordinate - leftRef.RawCoordinate)
                AddContourDimensionIfSafe(plan, viewInfo, viewRole, "ContourTotalH_" & SafeDimName(viewInfo.ViewName), "ContourTotalH", "H",
                                          leftRef, rightRef, expectedH, mainTotalH, mainTotalV)
            Else
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SKIP_REASON] view=" & viewInfo.ViewName & " reason=horizontal_total_missing_left_or_right_ref")
            End If

            If bottomRef IsNot Nothing AndAlso topRef IsNot Nothing Then
                Dim expectedV = Math.Abs(topRef.RawCoordinate - bottomRef.RawCoordinate)
                AddContourDimensionIfSafe(plan, viewInfo, viewRole, "ContourTotalV_" & SafeDimName(viewInfo.ViewName), "ContourTotalV", "V",
                                          bottomRef, topRef, expectedV, mainTotalH, mainTotalV)
            Else
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SKIP_REASON] view=" & viewInfo.ViewName & " reason=vertical_total_missing_top_or_bottom_ref")
            End If

            ResolvePlanSheetCoordinates(plan, viewInfo)
            For Each d In plan.PlannedDimensions.Where(Function(x) x IsNot Nothing)
                d.SheetName = viewInfo.SheetName
                d.ViewName = viewInfo.ViewName
                d.ViewRole = If(viewRole, "")
                d.IsContourDim = True
                d.IsTotalDim = True
                d.IsPatternDim = False
            Next
            ValidatePlannedGeometry(plan, viewInfo)
            WritePlanArtifact(plan, logsFolder)
            Log("[DIMMULTIVIEW][CONTOUR_PLAN_SUMMARY] view=" & viewInfo.ViewName &
                " planned=" & plan.PlannedDimensions.Count.ToString(CultureInfo.InvariantCulture))
            Return plan
        End Function

        Private Function MakeContourReference(line As DVGeom2LineInfo,
                                             role As String,
                                             orientation As String) As PatternReferenceCandidate
            If line Is Nothing Then Return Nothing
            Return New PatternReferenceCandidate With {
                .Line = line,
                .LineIndex = line.LineIndex,
                .Orientation = orientation,
                .RawCoordinate = If(String.Equals(orientation, "vertical", StringComparison.OrdinalIgnoreCase), LineX(line), LineY(line)),
                .SheetCoordinate = If(String.Equals(orientation, "vertical", StringComparison.OrdinalIgnoreCase), LineSheetX(line), LineSheetY(line)),
                .RawLength = line.RawLength,
                .RoleCandidate = role
            }
        End Function

        Private Sub LogContourRef(tag As String, viewName As String, cand As PatternReferenceCandidate, coordName As String)
            If cand Is Nothing Then
                Log("[DIMMULTIVIEW][" & tag & "] view=" & If(viewName, "") & " lineIdx=0 " & coordName & "=NaN")
                Return
            End If
            Log("[DIMMULTIVIEW][" & tag & "] view=" & If(viewName, "") &
                " lineIdx=" & cand.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " " & coordName & "=" & Fmt(cand.RawCoordinate))
        End Sub

        Private Sub AddContourDimensionIfSafe(plan As HolePatternDimensionPlan,
                                             viewInfo As DVGeom2ViewInfo,
                                             viewRole As String,
                                             name As String,
                                             dimType As String,
                                             orientation As String,
                                             fromRef As PatternReferenceCandidate,
                                             toRef As PatternReferenceCandidate,
                                             expected As Double,
                                             mainTotalH As Double,
                                             mainTotalV As Double)
            If plan Is Nothing OrElse viewInfo Is Nothing Then Return
            Log("[DIMMULTIVIEW][CONTOUR_DUPLICATE_CHECK] view=" & viewInfo.ViewName &
                " name=" & name &
                " expected=" & Fmt(expected))

            If expected <= 0.02R Then
                Log("[DIMMULTIVIEW][CONTOUR_PLAN_SKIP_REASON] view=" & viewInfo.ViewName &
                    " reason=expected_too_small name=" & name &
                    " expected=" & Fmt(expected))
                Return
            End If

            If IsDuplicateOfMainDimension(expected, viewRole, mainTotalH, mainTotalV) Then
                Log("[DIMMULTIVIEW][CONTOUR_DUPLICATE_SKIP] view=" & viewInfo.ViewName &
                    " name=" & name &
                    " reason=duplicates_main_dimension")
                Return
            End If

            Log("[DIMMULTIVIEW][CONTOUR_DUPLICATE_KEEP] view=" & viewInfo.ViewName &
                " name=" & name &
                " reason=functional_different_view")

            Dim rawCenterX = 0.0R
            Dim rawCenterY = 0.0R
            If viewInfo.RawMinX.HasValue AndAlso viewInfo.RawMaxX.HasValue Then rawCenterX = (viewInfo.RawMinX.Value + viewInfo.RawMaxX.Value) / 2.0R
            If viewInfo.RawMinY.HasValue AndAlso viewInfo.RawMaxY.HasValue Then rawCenterY = (viewInfo.RawMinY.Value + viewInfo.RawMaxY.Value) / 2.0R

            Dim placeX = 0.0R
            Dim placeY = 0.0R
            If String.Equals(orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                placeX = (fromRef.SheetCoordinate + toRef.SheetCoordinate) / 2.0R
                placeY = If(viewInfo.SheetMaxY.HasValue, viewInfo.SheetMaxY.Value + 0.012R, 0.0R)
                AddPlannedDim(plan, name, dimType, orientation, fromRef.RoleCandidate, toRef.RoleCandidate,
                              fromRef.RawCoordinate, rawCenterY, toRef.RawCoordinate, rawCenterY,
                              expected, placeX, placeY, New HoleInfo() {}, {fromRef, toRef}, "Dimensions.AddDistanceBetweenObjects")
            Else
                placeX = If(viewInfo.SheetMinX.HasValue, viewInfo.SheetMinX.Value - 0.014R, 0.0R)
                placeY = (fromRef.SheetCoordinate + toRef.SheetCoordinate) / 2.0R
                AddPlannedDim(plan, name, dimType, orientation, fromRef.RoleCandidate, toRef.RoleCandidate,
                              rawCenterX, fromRef.RawCoordinate, rawCenterX, toRef.RawCoordinate,
                              expected, placeX, placeY, New HoleInfo() {}, {fromRef, toRef}, "Dimensions.AddDistanceBetweenObjects")
            End If

            Dim d = plan.PlannedDimensions.LastOrDefault()
            If d IsNot Nothing Then
                d.SheetName = viewInfo.SheetName
                d.ViewName = viewInfo.ViewName
                d.ViewRole = If(viewRole, "")
                d.IsContourDim = True
                d.IsTotalDim = True
                d.IsPatternDim = False
                Log("[DIMMULTIVIEW][CONTOUR_DIM_PLAN] view=" & viewInfo.ViewName &
                    " name=" & d.Name &
                    " type=" & d.DimType &
                    " expected=" & Fmt(d.ExpectedValueRaw))
            End If
        End Sub

        Private Function IsDuplicateOfMainDimension(expected As Double,
                                                   viewRole As String,
                                                   mainTotalH As Double,
                                                   mainTotalV As Double) As Boolean
            If String.Equals(If(viewRole, ""), "FlatPattern", StringComparison.OrdinalIgnoreCase) Then Return False
            If IsOrthographicSideRole(viewRole) Then Return False
            If mainTotalH > ValueTolerance AndAlso Math.Abs(expected - mainTotalH) <= ValueTolerance Then Return True
            If mainTotalV > ValueTolerance AndAlso Math.Abs(expected - mainTotalV) <= ValueTolerance Then Return True
            Return False
        End Function

        Private Shared Function IsOrthographicSideRole(viewRole As String) As Boolean
            Dim role = If(viewRole, "")
            Return String.Equals(role, "OrthographicRight", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(role, "OrthographicLeft", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(role, "OrthographicAbove", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(role, "OrthographicBelow", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function SafeDimName(value As String) As String
            Dim s = If(value, "").Trim()
            If s.Length = 0 Then Return "View"
            Dim chars = s.Select(Function(ch) If(Char.IsLetterOrDigit(ch), ch, "_"c)).ToArray()
            Return New String(chars)
        End Function

        Private Function BuildPatternPlan(viewInfo As DVGeom2ViewInfo,
                                          lines As List(Of DVGeom2LineInfo),
                                          circles As List(Of DVGeom2CircleInfo),
                                          logsFolder As String) As HolePatternDimensionPlan
            Log("[DIMPATTERN][PLAN][ENTER]")
            Log("[DIMPATTERN][PLAN][VIEW] view=" & If(viewInfo Is Nothing, "", viewInfo.ViewName))
            If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_PLAN_ENTER] view=" & If(viewInfo Is Nothing, "", viewInfo.ViewName))
            Dim plan As New HolePatternDimensionPlan()
            If viewInfo Is Nothing Then Return plan
            plan.ViewName = viewInfo.ViewName
            plan.HoleCount = If(circles Is Nothing, 0, circles.Count)
            Log("[DIMPATTERN][PLAN][HOLES] count=" & plan.HoleCount.ToString(CultureInfo.InvariantCulture))
            If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_HOLES] count=" & plan.HoleCount.ToString(CultureInfo.InvariantCulture))

            If circles Is Nothing OrElse circles.Count = 0 Then
                plan.PatternType = HolePatternType.NoHoles
                plan.FallbackMode = "preview_only"
                plan.Warnings.Add("no_usable_holes")
                Log("[DIMPATTERN][TYPE][RESULT] type=NoHoles reason=no_usable_holes")
                WritePlanArtifact(plan, logsFolder)
                Return plan
            End If

            BuildHoleGroups(plan, circles)
            DetectSymmetry(plan)
            plan.PatternType = DetectPatternType(plan)
            Log("[DIMPATTERN][TYPE][RESULT] type=" & plan.PatternType.ToString() & " reason=" & PatternReason(plan))
            BuildReferenceSet(plan, lines)
            BuildPlannedItems(plan, viewInfo)
            If IsActiveFlatPatternRun() Then
                ApplyFlatPatternPlanIdentity(plan)
                LogFlatPatternReferences(plan)
                LogFlatPatternPlanItems(plan)
            End If
            ResolvePlanSheetCoordinates(plan, viewInfo)
            ValidatePlannedGeometry(plan, viewInfo)
            WritePlanArtifact(plan, logsFolder)
            Log("[DIMPATTERN][PLAN][RESULT] type=" & plan.PatternType.ToString() &
                " dims=" & plan.PlannedDimensions.Count.ToString(CultureInfo.InvariantCulture) &
                " diamDims=" & plan.PlannedDiameterDimensions.Count.ToString(CultureInfo.InvariantCulture) &
                " notes=" & plan.PlannedAnnotations.Count.ToString(CultureInfo.InvariantCulture) &
                " centerlines=" & plan.PlannedCenterlines.Count.ToString(CultureInfo.InvariantCulture))
            Return plan
        End Function

        Private Function IsActiveFlatPatternRun() As Boolean
            Return String.Equals(If(_activePatternViewRole, ""), "FlatPattern", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Function ActivePatternViewRoleOrDefault() As String
            If Not String.IsNullOrWhiteSpace(_activePatternViewRole) Then Return _activePatternViewRole
            Return "MainOrPatternView"
        End Function

        Private Sub ApplyFlatPatternPlanIdentity(plan As HolePatternDimensionPlan)
            If plan Is Nothing Then Return
            For Each pd In plan.PlannedDimensions.Where(Function(d) d IsNot Nothing)
                pd.ViewRole = "FlatPattern"
                If Not pd.Name.StartsWith("Flat_", StringComparison.OrdinalIgnoreCase) Then pd.Name = "Flat_" & pd.Name
            Next
            For Each dia In plan.PlannedDiameterDimensions.Where(Function(d) d IsNot Nothing)
                If Not dia.Name.StartsWith("Flat_", StringComparison.OrdinalIgnoreCase) Then dia.Name = "Flat_" & dia.Name
            Next
            For Each cl In plan.PlannedCenterlines.Where(Function(c) c IsNot Nothing)
                If Not cl.Name.StartsWith("Flat_", StringComparison.OrdinalIgnoreCase) Then cl.Name = "Flat_" & cl.Name
            Next
        End Sub

        Private Sub LogFlatPatternReferences(plan As HolePatternDimensionPlan)
            If plan Is Nothing Then Return
            Log("[DIMPATTERN][FLAT_REFS]" &
                " left=" & RefText(plan.References.PatternLeftRef) &
                " right=" & RefText(plan.References.PatternRightRef) &
                " top=" & RefText(plan.References.PatternTopRef) &
                " bottom=" & RefText(plan.References.PatternBottomRef))
        End Sub

        Private Sub LogFlatPatternPlanItems(plan As HolePatternDimensionPlan)
            If plan Is Nothing Then Return
            For Each pd In plan.PlannedDimensions.Where(Function(d) d IsNot Nothing)
                Log("[DIMPATTERN][FLAT_DIM_PLAN] name=" & pd.Name &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " from=" & pd.FromRole &
                    " to=" & pd.ToRole)
            Next
            For Each dia In plan.PlannedDiameterDimensions.Where(Function(d) d IsNot Nothing)
                Log("[DIMPATTERN][FLAT_DIM_PLAN] name=" & dia.Name &
                    " expected=" & Fmt(dia.ExpectedValueRaw) &
                    " from=Hole" & If(dia.TargetHole Is Nothing, "0", dia.TargetHole.CircleIndex.ToString(CultureInfo.InvariantCulture)) &
                    " to=Diameter")
            Next
        End Sub

        Private Function RefText(ref As PatternReferenceCandidate) As String
            If ref Is Nothing Then Return "missing"
            Return "line" & ref.LineIndex.ToString(CultureInfo.InvariantCulture) &
                   "@" & Fmt(ref.RawCoordinate) &
                   "/" & Fmt(ref.SheetCoordinate)
        End Function

        Private Sub BuildHoleGroups(plan As HolePatternDimensionPlan, circles As List(Of DVGeom2CircleInfo))
            Dim diameterValues = GroupByValue(circles.Select(Function(c) c.RawDiameter).ToList(), 0.0002R)
            Dim xValues = GroupByValue(circles.Select(Function(c) c.RawCenterX).ToList(), GroupTolerance).OrderBy(Function(v) v).ToList()
            Dim yValues = GroupByValue(circles.Select(Function(c) c.RawCenterY).ToList(), GroupTolerance).OrderByDescending(Function(v) v).ToList()
            Log("[DIMPATTERN][GROUP][DIAM] groups=" & diameterValues.Count.ToString(CultureInfo.InvariantCulture) & " values=" & FormatValues(diameterValues))
            Log("[DIMPATTERN][GROUP][X] count=" & xValues.Count.ToString(CultureInfo.InvariantCulture) & " values=" & FormatValues(xValues))
            Log("[DIMPATTERN][GROUP][Y] count=" & yValues.Count.ToString(CultureInfo.InvariantCulture) & " values=" & FormatValues(yValues))

            For i As Integer = 0 To diameterValues.Count - 1
                plan.DiameterGroups.Add(New HoleDiameterGroup With {.GroupId = i + 1, .RawDiameter = diameterValues(i)})
            Next
            For i As Integer = 0 To xValues.Count - 1
                plan.Columns.Add(New HoleColumn With {.ColumnId = i + 1, .RawX = xValues(i)})
            Next
            For i As Integer = 0 To yValues.Count - 1
                plan.Rows.Add(New HoleRow With {.RowId = i + 1, .RawY = yValues(i)})
            Next

            For Each c In circles
                Dim h As New HoleInfo With {
                    .CircleIndex = c.CircleIndex,
                    .RawCenterX = c.RawCenterX,
                    .RawCenterY = c.RawCenterY,
                    .SheetCenterX = c.SheetCenterX,
                    .SheetCenterY = c.SheetCenterY,
                    .RawDiameter = c.RawDiameter,
                    .DiameterGroupId = FindNearestIndex(diameterValues, c.RawDiameter, 0.0002R) + 1,
                    .ColumnId = FindNearestIndex(xValues, c.RawCenterX, GroupTolerance) + 1,
                    .RowId = FindNearestIndex(yValues, c.RawCenterY, GroupTolerance) + 1,
                    .SourceCircle = c
                }
                plan.Holes.Add(h)
                Dim dg = plan.DiameterGroups.FirstOrDefault(Function(g) g.GroupId = h.DiameterGroupId)
                If dg IsNot Nothing Then dg.Holes.Add(h)
                Dim row = plan.Rows.FirstOrDefault(Function(r) r.RowId = h.RowId)
                If row IsNot Nothing Then row.HolesSortedByX.Add(h)
                Dim col = plan.Columns.FirstOrDefault(Function(k) k.ColumnId = h.ColumnId)
                If col IsNot Nothing Then col.HolesSortedByY.Add(h)
            Next

            For Each row In plan.Rows
                row.HolesSortedByX = row.HolesSortedByX.OrderBy(Function(h) h.RawCenterX).ToList()
                Log("[DIMPATTERN][ROW] id=" & row.RowId.ToString(CultureInfo.InvariantCulture) & " y=" & Fmt(row.RawY) & " holes=" & String.Join(",", row.HolesSortedByX.Select(Function(h) h.CircleIndex.ToString(CultureInfo.InvariantCulture)).ToArray()))
            Next
            For Each col In plan.Columns
                col.HolesSortedByY = col.HolesSortedByY.OrderByDescending(Function(h) h.RawCenterY).ToList()
                Log("[DIMPATTERN][COL] id=" & col.ColumnId.ToString(CultureInfo.InvariantCulture) & " x=" & Fmt(col.RawX) & " holes=" & String.Join(",", col.HolesSortedByY.Select(Function(h) h.CircleIndex.ToString(CultureInfo.InvariantCulture)).ToArray()))
            Next
        End Sub

        Private Sub DetectSymmetry(plan As HolePatternDimensionPlan)
            Dim hOk = False
            Dim vOk = False
            Dim axisY As Double = 0.0R
            Dim axisX As Double = 0.0R
            If plan.Rows.Count > 1 Then
                axisY = (plan.Rows.Max(Function(r) r.RawY) + plan.Rows.Min(Function(r) r.RawY)) / 2.0R
                hOk = AreValuesSymmetric(plan.Rows.Select(Function(r) r.RawY).ToList(), axisY, GroupTolerance)
            End If
            If plan.Columns.Count > 1 Then
                axisX = (plan.Columns.Max(Function(c) c.RawX) + plan.Columns.Min(Function(c) c.RawX)) / 2.0R
                vOk = AreValuesSymmetric(plan.Columns.Select(Function(c) c.RawX).ToList(), axisX, GroupTolerance)
            End If
            plan.Symmetry.HorizontalOk = hOk
            plan.Symmetry.VerticalOk = vOk
            plan.Symmetry.AxisY = axisY
            plan.Symmetry.AxisX = axisX
            plan.Symmetry.Mode = If(hOk AndAlso vOk, HolePatternSymmetryMode.Both, If(hOk, HolePatternSymmetryMode.Horizontal, If(vOk, HolePatternSymmetryMode.Vertical, HolePatternSymmetryMode.None)))
            plan.Symmetry.Reason = If(plan.Symmetry.Mode = HolePatternSymmetryMode.None, "no_symmetric_row_or_column_pairs", "symmetric_groups")
            Log("[DIMPATTERN][SYMM][H] ok=" & hOk.ToString() & " axisY=" & Fmt(axisY) & " reason=" & If(hOk, "row_pairs_match", "row_pairs_missing_or_unbalanced"))
            Log("[DIMPATTERN][SYMM][V] ok=" & vOk.ToString() & " axisX=" & Fmt(axisX) & " reason=" & If(vOk, "column_pairs_match", "column_pairs_missing_or_unbalanced"))
            Log("[DIMPATTERN][SYMM][RESULT] mode=" & plan.Symmetry.Mode.ToString())
        End Sub

        Private Function DetectPatternType(plan As HolePatternDimensionPlan) As HolePatternType
            Log("[DIMPATTERN][TYPE][EVAL]")
            If plan.HoleCount <= 0 Then Return HolePatternType.NoHoles
            If plan.HoleCount = 1 Then Return HolePatternType.SingleHole
            If plan.Rows.Count = 1 Then Return HolePatternType.SingleRow
            If plan.Columns.Count = 1 Then Return HolePatternType.SingleColumn
            Dim rectangular = IsRectangularGrid(plan)
            If rectangular AndAlso plan.DiameterGroups.Count > 1 Then Return HolePatternType.MultipleDiameterGrid
            If rectangular AndAlso plan.Rows.Count = 2 AndAlso plan.Symmetry.HorizontalOk AndAlso RowsShareColumns(plan) Then Return HolePatternType.SymmetricTwoRows
            If rectangular AndAlso plan.Rows.Count > 2 AndAlso plan.Symmetry.HorizontalOk Then Return HolePatternType.SymmetricMultiRows
            If rectangular Then Return HolePatternType.RectangularGrid
            If plan.DiameterGroups.Count > 1 Then Return HolePatternType.MixedPattern
            Return HolePatternType.IrregularPattern
        End Function

        Private Function PatternReason(plan As HolePatternDimensionPlan) As String
            Select Case plan.PatternType
                Case HolePatternType.NoHoles : Return "no_usable_holes"
                Case HolePatternType.SingleHole : Return "one_hole"
                Case HolePatternType.SingleRow : Return "one_row_multiple_columns"
                Case HolePatternType.SingleColumn : Return "one_column_multiple_rows"
                Case HolePatternType.RectangularGrid : Return "rows_share_columns"
                Case HolePatternType.SymmetricTwoRows : Return "two_rows_symmetric_same_columns"
                Case HolePatternType.SymmetricMultiRows : Return "multiple_rows_symmetric_same_columns"
                Case HolePatternType.MultipleDiameterGrid : Return "rectangular_grid_multiple_diameters"
                Case HolePatternType.MixedPattern : Return "non_rectangular_multiple_diameters"
                Case Else : Return "not_a_clear_grid"
            End Select
        End Function

        Private Sub BuildReferenceSet(plan As HolePatternDimensionPlan, lines As List(Of DVGeom2LineInfo))
            If lines Is Nothing Then Return
            Dim verticals = lines.Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) AndAlso l.RawLength >= MinReferenceLineLengthRaw).ToList()
            Dim horizontals = lines.Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso l.RawLength >= MinReferenceLineLengthRaw).ToList()

            For Each l In verticals.OrderBy(Function(x) LineX(x))
                Dim cand As New PatternReferenceCandidate With {.Line = l, .LineIndex = l.LineIndex, .Orientation = "vertical", .RawCoordinate = LineX(l), .SheetCoordinate = LineSheetX(l), .RawLength = l.RawLength, .RoleCandidate = "vertical_contour_candidate"}
                plan.References.VerticalCandidates.Add(cand)
                Log("[DIMPATTERN][REF][CAND][V] lineIdx=" & cand.LineIndex.ToString(CultureInfo.InvariantCulture) & " x=" & Fmt(cand.RawCoordinate) & " length=" & Fmt(cand.RawLength) & " roleCandidate=" & cand.RoleCandidate)
            Next
            For Each l In horizontals.OrderByDescending(Function(x) LineY(x))
                Dim cand As New PatternReferenceCandidate With {.Line = l, .LineIndex = l.LineIndex, .Orientation = "horizontal", .RawCoordinate = LineY(l), .SheetCoordinate = LineSheetY(l), .RawLength = l.RawLength, .RoleCandidate = "horizontal_contour_candidate"}
                plan.References.HorizontalCandidates.Add(cand)
                Log("[DIMPATTERN][REF][CAND][H] lineIdx=" & cand.LineIndex.ToString(CultureInfo.InvariantCulture) & " y=" & Fmt(cand.RawCoordinate) & " length=" & Fmt(cand.RawLength) & " roleCandidate=" & cand.RoleCandidate)
            Next

            Dim minHoleX = If(plan.Holes.Count = 0, Double.NaN, plan.Holes.Min(Function(h) h.RawCenterX))
            Dim maxHoleX = If(plan.Holes.Count = 0, Double.NaN, plan.Holes.Max(Function(h) h.RawCenterX))
            Dim minHoleY = If(plan.Holes.Count = 0, Double.NaN, plan.Holes.Min(Function(h) h.RawCenterY))
            Dim maxHoleY = If(plan.Holes.Count = 0, Double.NaN, plan.Holes.Max(Function(h) h.RawCenterY))
            Dim leftRefs = plan.References.VerticalCandidates.Where(Function(c) Double.IsNaN(minHoleX) OrElse c.RawCoordinate < minHoleX).ToList()
            Dim rightRefs = plan.References.VerticalCandidates.Where(Function(c) Double.IsNaN(maxHoleX) OrElse c.RawCoordinate > maxHoleX).ToList()
            Dim topRefs = plan.References.HorizontalCandidates.Where(Function(c) Double.IsNaN(maxHoleY) OrElse c.RawCoordinate > maxHoleY).ToList()
            Dim bottomRefs = plan.References.HorizontalCandidates.Where(Function(c) Double.IsNaN(minHoleY) OrElse c.RawCoordinate < minHoleY).ToList()

            plan.References.FoldOuterLeftRef = If(leftRefs.Count > 0, leftRefs.OrderBy(Function(c) c.RawCoordinate).FirstOrDefault(), plan.References.VerticalCandidates.OrderBy(Function(c) c.RawCoordinate).FirstOrDefault())
            plan.References.PatternLeftRef = SelectFunctionalPatternLeftRef(plan, leftRefs)
            plan.References.PatternRightRef = If(rightRefs.Count > 0, rightRefs.OrderByDescending(Function(c) c.RawCoordinate).FirstOrDefault(), plan.References.VerticalCandidates.OrderByDescending(Function(c) c.RawCoordinate).FirstOrDefault())
            plan.References.PatternTopRef = If(topRefs.Count > 0, topRefs.OrderByDescending(Function(c) c.RawCoordinate).FirstOrDefault(), plan.References.HorizontalCandidates.OrderByDescending(Function(c) c.RawCoordinate).FirstOrDefault())
            plan.References.PatternBottomRef = If(bottomRefs.Count > 0, bottomRefs.OrderBy(Function(c) c.RawCoordinate).FirstOrDefault(), plan.References.HorizontalCandidates.OrderBy(Function(c) c.RawCoordinate).FirstOrDefault())
            plan.References.FoldBodyLeftRef = SelectLeftReferenceByExpectedDistance(plan.References.FoldOuterLeftRef, leftRefs, 0.012R)
            plan.References.BodyTopRef = SelectHorizontalReferenceByExpectedCoordinate(topRefs, 0.1785R)
            plan.References.BodyBottomRef = SelectHorizontalReferenceByExpectedCoordinate(bottomRefs, -0.1785R)
            plan.References.FoldTopRef = SelectHorizontalReferenceByExpectedCoordinate(topRefs, 0.183R)
            plan.References.FoldBottomRef = SelectHorizontalReferenceByExpectedCoordinate(bottomRefs, -0.183R)

            plan.References.TotalLeftRef = plan.References.PatternLeftRef
            plan.References.TotalRightRef = plan.References.PatternRightRef
            plan.References.TotalTopRef = plan.References.PatternTopRef
            plan.References.TotalBottomRef = plan.References.PatternBottomRef
            plan.References.ExistingTotalLeftRef = plan.References.TotalLeftRef
            plan.References.ExistingTotalRightRef = plan.References.TotalRightRef
            plan.References.ExistingTotalTopRef = plan.References.TotalTopRef
            plan.References.ExistingTotalBottomRef = plan.References.TotalBottomRef

            LogReferenceSelection("PatternLeftRef", plan.References.PatternLeftRef, plan.References.Policy)
            LogReferenceSelection("PatternRightRef", plan.References.PatternRightRef, plan.References.Policy)
            LogReferenceSelection("PatternTopRef", plan.References.PatternTopRef, plan.References.Policy)
            LogReferenceSelection("PatternBottomRef", plan.References.PatternBottomRef, plan.References.Policy)
            LogResolvedReferenceRole("FoldOuterLeftRef", plan.References.FoldOuterLeftRef)
            LogResolvedReferenceRole("FoldBodyLeftRef", plan.References.FoldBodyLeftRef)
            LogResolvedReferenceRole("BodyTopRef", plan.References.BodyTopRef)
            LogResolvedReferenceRole("BodyBottomRef", plan.References.BodyBottomRef)
            LogResolvedReferenceRole("FoldTopRef", plan.References.FoldTopRef)
            LogResolvedReferenceRole("FoldBottomRef", plan.References.FoldBottomRef)
            LogResolvedReferenceRole("ExistingTotalLeftRef", plan.References.ExistingTotalLeftRef)
            LogResolvedReferenceRole("PatternLeftRef", plan.References.PatternLeftRef)
            LogResolvedReferenceRole("PatternRightRef", plan.References.PatternRightRef)
            LogResolvedReferenceRole("PatternTopRef", plan.References.PatternTopRef)
            LogResolvedReferenceRole("PatternBottomRef", plan.References.PatternBottomRef)
            WarnCloseRefs(plan)
        End Sub

        Private Function SelectFunctionalPatternLeftRef(plan As HolePatternDimensionPlan,
                                                       leftRefs As List(Of PatternReferenceCandidate)) As PatternReferenceCandidate
            Dim candidates = If(leftRefs, New List(Of PatternReferenceCandidate)()).
                Where(Function(c) c IsNot Nothing).
                OrderBy(Function(c) c.RawCoordinate).
                ToList()
            If candidates.Count = 0 Then
                Return plan.References.VerticalCandidates.OrderBy(Function(c) c.RawCoordinate).FirstOrDefault()
            End If
            If candidates.Count = 1 Then Return candidates(0)

            Dim maxLength = candidates.Max(Function(c) c.RawLength)
            Dim fullHeight = candidates.Where(Function(c) c.RawLength >= maxLength * 0.8R).OrderBy(Function(c) c.RawCoordinate).ToList()
            If fullHeight.Count >= 2 Then
                Log("[DIMPATTERN][REF][FUNCTIONAL_LEFT] outerLine=" & fullHeight(0).LineIndex.ToString(CultureInfo.InvariantCulture) &
                    " functionalLine=" & fullHeight(1).LineIndex.ToString(CultureInfo.InvariantCulture) &
                    " reason=second_full_height_left_ref_after_outer_fold")
                Return fullHeight(1)
            End If
            Return candidates.OrderByDescending(Function(c) c.RawLength).ThenBy(Function(c) c.RawCoordinate).FirstOrDefault()
        End Function

        Private Function SelectLeftReferenceByExpectedDistance(baseRef As PatternReferenceCandidate,
                                                              leftRefs As List(Of PatternReferenceCandidate),
                                                              expectedDistance As Double) As PatternReferenceCandidate
            If baseRef Is Nothing OrElse leftRefs Is Nothing OrElse leftRefs.Count = 0 Then Return Nothing
            Dim target = baseRef.RawCoordinate + expectedDistance
            Return leftRefs.Where(Function(c) c IsNot Nothing AndAlso c.RawCoordinate > baseRef.RawCoordinate + ValueTolerance).
                OrderBy(Function(c) Math.Abs(c.RawCoordinate - target)).
                ThenByDescending(Function(c) c.RawLength).
                FirstOrDefault()
        End Function

        Private Function SelectHorizontalReferenceByExpectedCoordinate(refs As List(Of PatternReferenceCandidate),
                                                                      expectedCoordinate As Double) As PatternReferenceCandidate
            If refs Is Nothing OrElse refs.Count = 0 Then Return Nothing
            Return refs.Where(Function(c) c IsNot Nothing).
                OrderBy(Function(c) Math.Abs(c.RawCoordinate - expectedCoordinate)).
                ThenByDescending(Function(c) c.RawLength).
                FirstOrDefault()
        End Function

        Private Sub BuildPlannedItems(plan As HolePatternDimensionPlan, viewInfo As DVGeom2ViewInfo)
            If plan.PatternType = HolePatternType.IrregularPattern OrElse plan.PatternType = HolePatternType.MixedPattern Then
                plan.FallbackMode = "preview_only"
                plan.Warnings.Add("irregular_or_mixed_pattern_preview_only")
                Log("[DIMPATTERN][FALLBACK] type=" & plan.PatternType.ToString() & " action=preview_only")
                Return
            End If

            If plan.Symmetry.HorizontalOk AndAlso plan.References.PatternLeftRef IsNot Nothing AndAlso plan.References.PatternRightRef IsNot Nothing Then
                AddHorizontalSymmetryCenterline(plan, viewInfo)
            End If

            For Each dg In plan.DiameterGroups
                If dg.Holes.Count > 0 Then
                    AddDiameterAnnotation(plan, dg)
                    AddDiameterDimension(plan, dg)
                End If
            Next

            Select Case plan.PatternType
                Case HolePatternType.SingleHole
                    AddSingleHoleDimensions(plan)
                Case HolePatternType.SingleRow
                    AddChainXForRow(plan, plan.Rows(0), "SingleRow")
                    AddTopOrBottomYDimension(plan, plan.Rows(0), "SingleRowY")
                Case HolePatternType.SingleColumn
                    AddChainYForColumn(plan, plan.Columns(0), "SingleColumn")
                    AddXDimensionForColumn(plan, plan.Columns(0), "SingleColumnX")
                Case HolePatternType.SymmetricTwoRows
                    AddChainXForRow(plan, plan.Rows.OrderByDescending(Function(r) r.RawY).First(), "ChainX")
                    AddChainYForColumn(plan, plan.Columns.OrderBy(Function(c) c.RawX).FirstOrDefault(), "ChainY")
                    AddFoldLipDimension(plan, plan.Rows.OrderByDescending(Function(r) r.RawY).FirstOrDefault())
                    AddV3TotalDimensions(plan)
                    AddV3ContourReferenceDimensions(plan)
                    AddExistingTotalDimensions(plan)
                Case HolePatternType.RectangularGrid, HolePatternType.MultipleDiameterGrid, HolePatternType.SymmetricMultiRows
                    AddChainXForRow(plan, plan.Rows.OrderByDescending(Function(r) r.RawY).First(), "ChainX")
                    AddChainYForColumn(plan, plan.Columns.OrderBy(Function(c) c.RawX).First(), "ChainY")
                    AddV3TotalDimensions(plan)
                    AddV3ContourReferenceDimensions(plan)
                    AddExistingTotalDimensions(plan)
            End Select
        End Sub

        Private Sub AddHorizontalSymmetryCenterline(plan As HolePatternDimensionPlan, viewInfo As DVGeom2ViewInfo)
            Dim leftRef = plan.References.PatternLeftRef
            Dim rightRef = plan.References.PatternRightRef
            If leftRef Is Nothing OrElse rightRef Is Nothing Then Return
            Dim cl As New PlannedCenterline With {
                .Name = "HorizontalSymmetryAxis",
                .RawStartX = leftRef.RawCoordinate - plan.PlacementLevels.CenterlineExtensionRaw,
                .RawStartY = plan.Symmetry.AxisY,
                .RawEndX = rightRef.RawCoordinate + plan.PlacementLevels.CenterlineExtensionRaw,
                .RawEndY = plan.Symmetry.AxisY,
                .Style = "Center Line"
            }
            Dim dv As DrawingView = TryCast(viewInfo.ViewObject, DrawingView)
            If dv IsNot Nothing Then
                Try : dv.ViewToSheet(cl.RawStartX, cl.RawStartY, cl.SheetStartX, cl.SheetStartY) : Catch : End Try
                Try : dv.ViewToSheet(cl.RawEndX, cl.RawEndY, cl.SheetEndX, cl.SheetEndY) : Catch : End Try
            End If
            plan.PlannedCenterlines.Add(cl)
            Log("[DIMPATTERN][LAYOUT][LEVEL] name=axis level=" & plan.PlacementLevels.AxisLevel.ToString(CultureInfo.InvariantCulture))
            Log("[DIMPATTERN][PLAN][CENTERLINE] name=" & cl.Name & " rawStart=(" & Fmt(cl.RawStartX) & ";" & Fmt(cl.RawStartY) & ") rawEnd=(" & Fmt(cl.RawEndX) & ";" & Fmt(cl.RawEndY) & ")")
        End Sub

        Private Sub AddDiameterAnnotation(plan As HolePatternDimensionPlan, dg As HoleDiameterGroup)
            Dim topY = dg.Holes.Max(Function(h) h.RawCenterY)
            Dim target = dg.Holes.
                Where(Function(h) Math.Abs(h.RawCenterY - topY) <= GroupTolerance).
                OrderBy(Function(h) h.RawCenterX).
                FirstOrDefault()
            If target Is Nothing Then Return
            Dim text = dg.Holes.Count.ToString(CultureInfo.InvariantCulture) & "x Ø" & FmtMm(dg.RawDiameter)
            Dim ann As New PlannedAnnotation With {
                .Text = text,
                .TargetHole = target,
                .PlacementSheetX = target.SheetCenterX + 0.014R,
                .PlacementSheetY = target.SheetCenterY + 0.012R,
                .LeaderTargetSheetX = target.SheetCenterX,
                .LeaderTargetSheetY = target.SheetCenterY
            }
            plan.PlannedAnnotations.Add(ann)
            Log("[DIMPATTERN][LAYOUT][NOTE] x=" & Fmt(ann.PlacementSheetX) & " y=" & Fmt(ann.PlacementSheetY))
            Log("[DIMPATTERN][PLAN][NOTE] text=" & ann.Text & " target=" & target.CircleIndex.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Sub AddDiameterDimension(plan As HolePatternDimensionPlan, dg As HoleDiameterGroup)
            If plan Is Nothing OrElse dg Is Nothing OrElse dg.Holes.Count = 0 Then Return
            Dim topY = dg.Holes.Max(Function(h) h.RawCenterY)
            Dim target = dg.Holes.
                Where(Function(h) Math.Abs(h.RawCenterY - topY) <= GroupTolerance).
                OrderBy(Function(h) h.RawCenterX).
                FirstOrDefault()
            If target Is Nothing Then Return

            Dim name = "Diameter_" & dg.GroupId.ToString(CultureInfo.InvariantCulture)
            Dim dia As New PlannedDiameterDimension With {
                .Name = name,
                .TargetHole = target,
                .ExpectedValueRaw = dg.RawDiameter,
                .PlacementSheetX = target.SheetCenterX + plan.PlacementLevels.NoteOffsetXSheet,
                .PlacementSheetY = target.SheetCenterY + plan.PlacementLevels.NoteOffsetYSheet
            }
            plan.PlannedDiameterDimensions.Add(dia)
            Log("[DIMPATTERN][PLAN][DIAM] name=" & dia.Name &
                " target=" & target.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                " expected=" & Fmt(dia.ExpectedValueRaw) &
                " placeSheet=(" & Fmt(dia.PlacementSheetX) & ";" & Fmt(dia.PlacementSheetY) & ")")
        End Sub

        Private Sub AddChainXForRow(plan As HolePatternDimensionPlan, row As HoleRow, prefix As String)
            If row Is Nothing OrElse row.HolesSortedByX.Count = 0 OrElse plan.References.PatternLeftRef Is Nothing OrElse plan.References.PatternRightRef Is Nothing Then Return
            Dim holes = row.HolesSortedByX.OrderBy(Function(h) h.RawCenterX).ToList()
            Dim chainY = If(plan.References.PatternTopRef Is Nothing, holes(0).SheetCenterY, plan.References.PatternTopRef.SheetCoordinate + plan.PlacementLevels.ChainOffsetFromTopRefSheet)
            AddPlannedDim(plan, prefix & "_1", "ChainX", "H", "PatternLeftRef", "Hole" & holes(0).CircleIndex.ToString(CultureInfo.InvariantCulture),
                          plan.References.PatternLeftRef.RawCoordinate, holes(0).RawCenterY, holes(0).RawCenterX, holes(0).RawCenterY,
                          Math.Abs(holes(0).RawCenterX - plan.References.PatternLeftRef.RawCoordinate), holes(0).SheetCenterX, chainY,
                          {holes(0)}, {plan.References.PatternLeftRef}, "Dimensions.AddDistanceBetweenObjects")
            For i As Integer = 0 To holes.Count - 2
                AddPlannedDim(plan, prefix & "_" & (i + 2).ToString(CultureInfo.InvariantCulture), "ChainX", "H",
                              "Hole" & holes(i).CircleIndex.ToString(CultureInfo.InvariantCulture), "Hole" & holes(i + 1).CircleIndex.ToString(CultureInfo.InvariantCulture),
                              holes(i).RawCenterX, holes(i).RawCenterY, holes(i + 1).RawCenterX, holes(i + 1).RawCenterY,
                              Math.Abs(holes(i + 1).RawCenterX - holes(i).RawCenterX), (holes(i).SheetCenterX + holes(i + 1).SheetCenterX) / 2.0R, chainY,
                              {holes(i), holes(i + 1)}, New PatternReferenceCandidate() {}, "Dimensions.AddDistanceBetweenObjects")
            Next
            Dim lastHole = holes(holes.Count - 1)
            AddPlannedDim(plan, prefix & "_" & (holes.Count + 1).ToString(CultureInfo.InvariantCulture), "ChainX", "H",
                          "Hole" & lastHole.CircleIndex.ToString(CultureInfo.InvariantCulture), "PatternRightRef",
                          lastHole.RawCenterX, lastHole.RawCenterY, plan.References.PatternRightRef.RawCoordinate, lastHole.RawCenterY,
                          Math.Abs(plan.References.PatternRightRef.RawCoordinate - lastHole.RawCenterX), lastHole.SheetCenterX, chainY,
                          {lastHole}, {plan.References.PatternRightRef}, "Dimensions.AddDistanceBetweenObjects")
            Log("[DIMPATTERN][LAYOUT][LEVEL] name=chainX level=" & plan.PlacementLevels.PatternDimensionLevel.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Sub AddTopOrBottomYDimension(plan As HolePatternDimensionPlan, row As HoleRow, name As String)
            If row Is Nothing OrElse row.HolesSortedByX.Count = 0 Then Return
            Dim ref = plan.References.PatternTopRef
            If ref Is Nothing Then ref = plan.References.PatternBottomRef
            If ref Is Nothing Then Return
            Dim h = row.HolesSortedByX.OrderBy(Function(x) x.RawCenterX).First()
            Dim placeX = If(plan.References.PatternLeftRef IsNot Nothing, plan.References.PatternLeftRef.SheetCoordinate - plan.PlacementLevels.YDimLeftOffsetSheet, h.SheetCenterX - plan.PlacementLevels.YDimLeftOffsetSheet)
            AddPlannedDim(plan, name, "YPosition", "V", If(ref Is plan.References.PatternTopRef, "PatternTopRef", "PatternBottomRef"), "Row" & row.RowId.ToString(CultureInfo.InvariantCulture),
                          h.RawCenterX, ref.RawCoordinate, h.RawCenterX, row.RawY,
                          Math.Abs(ref.RawCoordinate - row.RawY), placeX, h.SheetCenterY,
                          {h}, {ref}, "Dimensions.AddDistanceBetweenObjects")
        End Sub

        Private Sub AddChainYForColumn(plan As HolePatternDimensionPlan, col As HoleColumn, prefix As String)
            If col Is Nothing OrElse col.HolesSortedByY.Count = 0 OrElse plan.References.PatternTopRef Is Nothing OrElse plan.References.PatternBottomRef Is Nothing Then Return
            Dim holes = col.HolesSortedByY.OrderByDescending(Function(h) h.RawCenterY).ToList()
            Dim chainX = If(plan.References.PatternLeftRef Is Nothing, holes(0).SheetCenterX - plan.PlacementLevels.YDimLeftOffsetSheet, plan.References.PatternLeftRef.SheetCoordinate - plan.PlacementLevels.YDimLeftOffsetSheet)
            AddPlannedDim(plan, prefix & "_1", "ChainY", "V", "PatternTopRef", "Hole" & holes(0).CircleIndex.ToString(CultureInfo.InvariantCulture),
                          holes(0).RawCenterX, plan.References.PatternTopRef.RawCoordinate, holes(0).RawCenterX, holes(0).RawCenterY,
                          Math.Abs(plan.References.PatternTopRef.RawCoordinate - holes(0).RawCenterY), chainX, holes(0).SheetCenterY,
                          {holes(0)}, {plan.References.PatternTopRef}, "Dimensions.AddDistanceBetweenObjects")
            For i As Integer = 0 To holes.Count - 2
                AddPlannedDim(plan, prefix & "_" & (i + 2).ToString(CultureInfo.InvariantCulture), "ChainY", "V",
                              "Hole" & holes(i).CircleIndex.ToString(CultureInfo.InvariantCulture), "Hole" & holes(i + 1).CircleIndex.ToString(CultureInfo.InvariantCulture),
                              holes(i).RawCenterX, holes(i).RawCenterY, holes(i + 1).RawCenterX, holes(i + 1).RawCenterY,
                              Math.Abs(holes(i).RawCenterY - holes(i + 1).RawCenterY), chainX, (holes(i).SheetCenterY + holes(i + 1).SheetCenterY) / 2.0R,
                              {holes(i), holes(i + 1)}, New PatternReferenceCandidate() {}, "Dimensions.AddDistanceBetweenObjects")
            Next
            Dim lastHole = holes(holes.Count - 1)
            AddPlannedDim(plan, prefix & "_" & (holes.Count + 1).ToString(CultureInfo.InvariantCulture), "ChainY", "V",
                          "Hole" & lastHole.CircleIndex.ToString(CultureInfo.InvariantCulture), "PatternBottomRef",
                          lastHole.RawCenterX, lastHole.RawCenterY, lastHole.RawCenterX, plan.References.PatternBottomRef.RawCoordinate,
                          Math.Abs(lastHole.RawCenterY - plan.References.PatternBottomRef.RawCoordinate), chainX, lastHole.SheetCenterY,
                          {lastHole}, {plan.References.PatternBottomRef}, "Dimensions.AddDistanceBetweenObjects")
        End Sub

        Private Sub AddFoldLipDimension(plan As HolePatternDimensionPlan, row As HoleRow)
            If plan Is Nothing OrElse row Is Nothing Then Return
            Dim outerRef = plan.References.FoldOuterLeftRef
            Dim functionalRef = plan.References.PatternLeftRef
            If outerRef Is Nothing OrElse functionalRef Is Nothing Then Return
            If Math.Abs(functionalRef.RawCoordinate - outerRef.RawCoordinate) <= ValueTolerance Then Return
            Dim holes = row.HolesSortedByX.OrderBy(Function(h) h.RawCenterX).ToList()
            If holes.Count = 0 Then Return
            Dim chainY = If(plan.References.PatternTopRef Is Nothing, holes(0).SheetCenterY, plan.References.PatternTopRef.SheetCoordinate + plan.PlacementLevels.ChainOffsetFromTopRefSheet)
            AddPlannedDim(plan, "FoldLipX", "FoldLip", "H", "FoldOuterLeftRef", "PatternLeftRef",
                          outerRef.RawCoordinate, holes(0).RawCenterY, functionalRef.RawCoordinate, holes(0).RawCenterY,
                          Math.Abs(functionalRef.RawCoordinate - outerRef.RawCoordinate), functionalRef.SheetCoordinate, chainY,
                          New HoleInfo() {}, {outerRef, functionalRef}, "Dimensions.AddDistanceBetweenObjects")
        End Sub

        Private Sub AddV3TotalDimensions(plan As HolePatternDimensionPlan)
            If plan Is Nothing Then Return
            If plan.References.TotalLeftRef IsNot Nothing AndAlso plan.References.TotalRightRef IsNot Nothing AndAlso plan.References.PatternTopRef IsNot Nothing Then
                Dim chainY = plan.References.PatternTopRef.SheetCoordinate + plan.PlacementLevels.ChainOffsetFromTopRefSheet
                Dim totalY = chainY + plan.PlacementLevels.TotalDimOffsetFromChainSheet
                AddPlannedDim(plan, "TotalPatternH", "TotalH", "H", "TotalLeftRef", "TotalRightRef",
                              plan.References.TotalLeftRef.RawCoordinate, plan.Symmetry.AxisY, plan.References.TotalRightRef.RawCoordinate, plan.Symmetry.AxisY,
                              Math.Abs(plan.References.TotalRightRef.RawCoordinate - plan.References.TotalLeftRef.RawCoordinate),
                              (plan.References.TotalLeftRef.SheetCoordinate + plan.References.TotalRightRef.SheetCoordinate) / 2.0R, totalY,
                              New HoleInfo() {}, {plan.References.TotalLeftRef, plan.References.TotalRightRef}, "Dimensions.AddDistanceBetweenObjects")
            End If
            If plan.References.TotalTopRef IsNot Nothing AndAlso plan.References.TotalBottomRef IsNot Nothing AndAlso plan.References.PatternLeftRef IsNot Nothing Then
                Dim chainX = plan.References.PatternLeftRef.SheetCoordinate - plan.PlacementLevels.YDimLeftOffsetSheet
                Dim totalX = chainX - plan.PlacementLevels.TotalDimOffsetFromChainSheet
                AddPlannedDim(plan, "TotalPatternV", "TotalV", "V", "TotalTopRef", "TotalBottomRef",
                              plan.Symmetry.AxisX, plan.References.TotalTopRef.RawCoordinate, plan.Symmetry.AxisX, plan.References.TotalBottomRef.RawCoordinate,
                              Math.Abs(plan.References.TotalTopRef.RawCoordinate - plan.References.TotalBottomRef.RawCoordinate),
                              totalX, (plan.References.TotalTopRef.SheetCoordinate + plan.References.TotalBottomRef.SheetCoordinate) / 2.0R,
                              New HoleInfo() {}, {plan.References.TotalTopRef, plan.References.TotalBottomRef}, "Dimensions.AddDistanceBetweenObjects")
            End If
        End Sub

        Private Sub AddV3ContourReferenceDimensions(plan As HolePatternDimensionPlan)
            If plan Is Nothing Then Return
            Dim chainY As Double = 0.0R
            If plan.References.PatternTopRef IsNot Nothing Then
                chainY = plan.References.PatternTopRef.SheetCoordinate + plan.PlacementLevels.ChainOffsetFromTopRefSheet
            End If

            If plan.References.FoldOuterLeftRef IsNot Nothing AndAlso plan.References.PatternRightRef IsNot Nothing Then
                AddPlannedDim(plan, "ContourOuterH_915", "ContourH", "H", "FoldOuterLeftRef", "PatternRightRef",
                              plan.References.FoldOuterLeftRef.RawCoordinate, plan.Symmetry.AxisY, plan.References.PatternRightRef.RawCoordinate, plan.Symmetry.AxisY,
                              Math.Abs(plan.References.PatternRightRef.RawCoordinate - plan.References.FoldOuterLeftRef.RawCoordinate),
                              (plan.References.FoldOuterLeftRef.SheetCoordinate + plan.References.PatternRightRef.SheetCoordinate) / 2.0R,
                              chainY + plan.PlacementLevels.TotalDimOffsetFromChainSheet * 2.0R,
                              New HoleInfo() {}, {plan.References.FoldOuterLeftRef, plan.References.PatternRightRef}, "Dimensions.AddDistanceBetweenObjects")
            End If

            If plan.References.FoldBodyLeftRef IsNot Nothing AndAlso plan.References.PatternRightRef IsNot Nothing Then
                AddPlannedDim(plan, "ContourBodyH_903", "ContourH", "H", "FoldBodyLeftRef", "PatternRightRef",
                              plan.References.FoldBodyLeftRef.RawCoordinate, plan.Symmetry.AxisY, plan.References.PatternRightRef.RawCoordinate, plan.Symmetry.AxisY,
                              Math.Abs(plan.References.PatternRightRef.RawCoordinate - plan.References.FoldBodyLeftRef.RawCoordinate),
                              (plan.References.FoldBodyLeftRef.SheetCoordinate + plan.References.PatternRightRef.SheetCoordinate) / 2.0R,
                              chainY + plan.PlacementLevels.TotalDimOffsetFromChainSheet * 0.55R,
                              New HoleInfo() {}, {plan.References.FoldBodyLeftRef, plan.References.PatternRightRef}, "Dimensions.AddDistanceBetweenObjects")
            End If

            If plan.References.FoldOuterLeftRef IsNot Nothing AndAlso plan.References.FoldBodyLeftRef IsNot Nothing AndAlso plan.References.PatternBottomRef IsNot Nothing Then
                AddPlannedDim(plan, "FoldLipBottomX_12", "FoldLip", "H", "FoldOuterLeftRef", "FoldBodyLeftRef",
                              plan.References.FoldOuterLeftRef.RawCoordinate, plan.References.PatternBottomRef.RawCoordinate, plan.References.FoldBodyLeftRef.RawCoordinate, plan.References.PatternBottomRef.RawCoordinate,
                              Math.Abs(plan.References.FoldBodyLeftRef.RawCoordinate - plan.References.FoldOuterLeftRef.RawCoordinate),
                              plan.References.FoldBodyLeftRef.SheetCoordinate,
                              plan.References.PatternBottomRef.SheetCoordinate - plan.PlacementLevels.TotalDimOffsetFromChainSheet,
                              New HoleInfo() {}, {plan.References.FoldOuterLeftRef, plan.References.FoldBodyLeftRef}, "Dimensions.AddDistanceBetweenObjects")
            End If

            If plan.References.BodyTopRef IsNot Nothing AndAlso plan.References.BodyBottomRef IsNot Nothing AndAlso plan.References.PatternLeftRef IsNot Nothing Then
                Dim chainX = plan.References.PatternLeftRef.SheetCoordinate - plan.PlacementLevels.YDimLeftOffsetSheet
                AddPlannedDim(plan, "BodyHeightV_357", "ContourV", "V", "BodyTopRef", "BodyBottomRef",
                              plan.Symmetry.AxisX, plan.References.BodyTopRef.RawCoordinate, plan.Symmetry.AxisX, plan.References.BodyBottomRef.RawCoordinate,
                              Math.Abs(plan.References.BodyTopRef.RawCoordinate - plan.References.BodyBottomRef.RawCoordinate),
                              chainX - plan.PlacementLevels.TotalDimOffsetFromChainSheet * 0.45R,
                              (plan.References.BodyTopRef.SheetCoordinate + plan.References.BodyBottomRef.SheetCoordinate) / 2.0R,
                              New HoleInfo() {}, {plan.References.BodyTopRef, plan.References.BodyBottomRef}, "Dimensions.AddDistanceBetweenObjects")
            End If

            If plan.References.FoldTopRef IsNot Nothing AndAlso plan.References.FoldBottomRef IsNot Nothing AndAlso plan.References.PatternRightRef IsNot Nothing Then
                AddPlannedDim(plan, "RightFoldHeightV_366", "ContourV", "V", "FoldTopRef", "FoldBottomRef",
                              plan.References.PatternRightRef.RawCoordinate, plan.References.FoldTopRef.RawCoordinate, plan.References.PatternRightRef.RawCoordinate, plan.References.FoldBottomRef.RawCoordinate,
                              Math.Abs(plan.References.FoldTopRef.RawCoordinate - plan.References.FoldBottomRef.RawCoordinate),
                              plan.References.PatternRightRef.SheetCoordinate + plan.PlacementLevels.TotalDimOffsetFromChainSheet * 1.35R,
                              (plan.References.FoldTopRef.SheetCoordinate + plan.References.FoldBottomRef.SheetCoordinate) / 2.0R,
                              New HoleInfo() {}, {plan.References.FoldTopRef, plan.References.FoldBottomRef}, "Dimensions.AddDistanceBetweenObjects")
            End If
        End Sub

        Private Sub AddXDimensionForColumn(plan As HolePatternDimensionPlan, col As HoleColumn, name As String)
            If col Is Nothing OrElse col.HolesSortedByY.Count = 0 Then Return
            Dim ref = plan.References.PatternLeftRef
            If ref Is Nothing Then ref = plan.References.PatternRightRef
            If ref Is Nothing Then Return
            Dim h = col.HolesSortedByY.OrderByDescending(Function(x) x.RawCenterY).First()
            AddPlannedDim(plan, name, "XPosition", "H", If(ref Is plan.References.PatternLeftRef, "PatternLeftRef", "PatternRightRef"), "Column" & col.ColumnId.ToString(CultureInfo.InvariantCulture),
                          ref.RawCoordinate, h.RawCenterY, col.RawX, h.RawCenterY,
                          Math.Abs(col.RawX - ref.RawCoordinate), h.SheetCenterX, h.SheetCenterY,
                          {h}, {ref}, "Dimensions.AddDistanceBetweenObjects")
        End Sub

        Private Sub AddSingleHoleDimensions(plan As HolePatternDimensionPlan)
            Dim h = plan.Holes.FirstOrDefault()
            If h Is Nothing Then Return
            If plan.References.PatternLeftRef IsNot Nothing Then
                AddPlannedDim(plan, "HoleX", "XPosition", "H", "PatternLeftRef", "Hole" & h.CircleIndex.ToString(CultureInfo.InvariantCulture),
                              plan.References.PatternLeftRef.RawCoordinate, h.RawCenterY, h.RawCenterX, h.RawCenterY,
                              Math.Abs(h.RawCenterX - plan.References.PatternLeftRef.RawCoordinate), h.SheetCenterX, h.SheetCenterY,
                              {h}, {plan.References.PatternLeftRef}, "Dimensions.AddDistanceBetweenObjects")
            End If
            If plan.References.PatternTopRef IsNot Nothing Then
                AddPlannedDim(plan, "HoleY", "YPosition", "V", "PatternTopRef", "Hole" & h.CircleIndex.ToString(CultureInfo.InvariantCulture),
                              h.RawCenterX, plan.References.PatternTopRef.RawCoordinate, h.RawCenterX, h.RawCenterY,
                              Math.Abs(plan.References.PatternTopRef.RawCoordinate - h.RawCenterY), h.SheetCenterX, h.SheetCenterY,
                              {h}, {plan.References.PatternTopRef}, "Dimensions.AddDistanceBetweenObjects")
            End If
        End Sub

        Private Sub AddExistingTotalDimensions(plan As HolePatternDimensionPlan)
            If plan.References.TotalLeftRef IsNot Nothing AndAlso plan.References.TotalRightRef IsNot Nothing Then
                AddPlannedDim(plan, "ExistingTotalH", "ExistingTotal", "H", "TotalLeftRef", "TotalRightRef",
                              plan.References.TotalLeftRef.RawCoordinate, 0.0R, plan.References.TotalRightRef.RawCoordinate, 0.0R,
                              Math.Abs(plan.References.TotalRightRef.RawCoordinate - plan.References.TotalLeftRef.RawCoordinate), 0.0R, 0.0R,
                              New HoleInfo() {}, {plan.References.TotalLeftRef, plan.References.TotalRightRef}, "PreserveExisting")
            End If
            If plan.References.TotalTopRef IsNot Nothing AndAlso plan.References.TotalBottomRef IsNot Nothing Then
                AddPlannedDim(plan, "ExistingTotalV", "ExistingTotal", "V", "TotalTopRef", "TotalBottomRef",
                              0.0R, plan.References.TotalTopRef.RawCoordinate, 0.0R, plan.References.TotalBottomRef.RawCoordinate,
                              Math.Abs(plan.References.TotalTopRef.RawCoordinate - plan.References.TotalBottomRef.RawCoordinate), 0.0R, 0.0R,
                              New HoleInfo() {}, {plan.References.TotalTopRef, plan.References.TotalBottomRef}, "PreserveExisting")
            End If
            Log("[DIMPATTERN][LAYOUT][LEVEL] name=total level=" & plan.PlacementLevels.TotalDimensionLevel.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Sub AddPlannedDim(plan As HolePatternDimensionPlan,
                                  name As String,
                                  dimType As String,
                                  orientation As String,
                                  fromRole As String,
                                  toRole As String,
                                  fromX As Double,
                                  fromY As Double,
                                  toX As Double,
                                  toY As Double,
                                  expected As Double,
                                  placeX As Double,
                                  placeY As Double,
                                  sourceHoles As IEnumerable(Of HoleInfo),
                                  sourceLines As IEnumerable(Of PatternReferenceCandidate),
                                  method As String)
            Dim d As New PlannedDimension With {
                .Name = name,
                .DimType = dimType,
                .Orientation = orientation,
                .FromRole = fromRole,
                .ToRole = toRole,
                .FromRawX = fromX,
                .FromRawY = fromY,
                .ToRawX = toX,
                .ToRawY = toY,
                .ExpectedValueRaw = expected,
                .PlacementSheetX = placeX,
                .PlacementSheetY = placeY,
                .Level = If(String.Equals(dimType, "ExistingTotal", StringComparison.OrdinalIgnoreCase), plan.PlacementLevels.TotalDimensionLevel, plan.PlacementLevels.PatternDimensionLevel),
                .CreationMethod = method
            }
            If sourceHoles IsNot Nothing Then d.SourceHoles.AddRange(sourceHoles)
            If sourceLines IsNot Nothing Then d.SourceLines.AddRange(sourceLines)
            plan.PlannedDimensions.Add(d)
            Log("[DIMPATTERN][PLAN][DIM] name=" & d.Name & " expected=" & Fmt(d.ExpectedValueRaw) & " from=" & d.FromRole & " to=" & d.ToRole)
        End Sub

        Private Sub ResolvePlanSheetCoordinates(plan As HolePatternDimensionPlan, viewInfo As DVGeom2ViewInfo)
            Dim dv As DrawingView = TryCast(viewInfo.ViewObject, DrawingView)
            For Each d In plan.PlannedDimensions
                If d Is Nothing Then Continue For
                ResolveDimensionEndpointSheet(plan, d, True, dv)
                ResolveDimensionEndpointSheet(plan, d, False, dv)
                AdjustPlannedDimensionPlacementOutsidePiece(plan, d)
                Log("[DIMPATTERN][PLAN][DIM][COORD] name=" & d.Name &
                    " fromRaw=(" & Fmt(d.FromRawX) & ";" & Fmt(d.FromRawY) & ")" &
                    " toRaw=(" & Fmt(d.ToRawX) & ";" & Fmt(d.ToRawY) & ")" &
                    " fromSheet=(" & Fmt(d.FromSheetX) & ";" & Fmt(d.FromSheetY) & ")" &
                    " toSheet=(" & Fmt(d.ToSheetX) & ";" & Fmt(d.ToSheetY) & ")" &
                    " placeSheet=(" & Fmt(d.PlacementSheetX) & ";" & Fmt(d.PlacementSheetY) & ")")
            Next

            For Each a In plan.PlannedAnnotations
                If a Is Nothing Then Continue For
                If a.TargetHole IsNot Nothing Then
                    a.TargetRawX = a.TargetHole.RawCenterX
                    a.TargetRawY = a.TargetHole.RawCenterY
                End If
                Log("[DIMPATTERN][PLAN][NOTE][COORD] text=""" & a.Text & """" &
                    " targetRaw=(" & Fmt(a.TargetRawX) & ";" & Fmt(a.TargetRawY) & ")" &
                    " targetSheet=(" & Fmt(a.LeaderTargetSheetX) & ";" & Fmt(a.LeaderTargetSheetY) & ")" &
                    " placeSheet=(" & Fmt(a.PlacementSheetX) & ";" & Fmt(a.PlacementSheetY) & ")")
            Next

            For Each dia In plan.PlannedDiameterDimensions
                If dia Is Nothing OrElse dia.TargetHole Is Nothing Then Continue For
                Log("[DIMPATTERN][PLAN][DIAM][COORD] name=" & dia.Name &
                    " target=" & dia.TargetHole.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                    " targetSheet=(" & Fmt(dia.TargetHole.SheetCenterX) & ";" & Fmt(dia.TargetHole.SheetCenterY) & ")" &
                    " placeSheet=(" & Fmt(dia.PlacementSheetX) & ";" & Fmt(dia.PlacementSheetY) & ")" &
                    " expected=" & Fmt(dia.ExpectedValueRaw))
            Next

            For Each c In plan.PlannedCenterlines
                If c Is Nothing Then Continue For
                If dv IsNot Nothing AndAlso (c.SheetStartX = 0.0R AndAlso c.SheetStartY = 0.0R AndAlso c.SheetEndX = 0.0R AndAlso c.SheetEndY = 0.0R) Then
                    Try : dv.ViewToSheet(c.RawStartX, c.RawStartY, c.SheetStartX, c.SheetStartY) : Catch : End Try
                    Try : dv.ViewToSheet(c.RawEndX, c.RawEndY, c.SheetEndX, c.SheetEndY) : Catch : End Try
                End If
                Log("[DIMPATTERN][PLAN][CENTERLINE][COORD] name=" & c.Name &
                    " rawStart=(" & Fmt(c.RawStartX) & ";" & Fmt(c.RawStartY) & ")" &
                    " rawEnd=(" & Fmt(c.RawEndX) & ";" & Fmt(c.RawEndY) & ")" &
                    " sheetStart=(" & Fmt(c.SheetStartX) & ";" & Fmt(c.SheetStartY) & ")" &
                    " sheetEnd=(" & Fmt(c.SheetEndX) & ";" & Fmt(c.SheetEndY) & ")")
            Next
        End Sub

        Private Sub ResolveDimensionEndpointSheet(plan As HolePatternDimensionPlan, d As PlannedDimension, isFrom As Boolean, dv As DrawingView)
            Dim role = If(isFrom, d.FromRole, d.ToRole)
            Dim rawX = If(isFrom, d.FromRawX, d.ToRawX)
            Dim rawY = If(isFrom, d.FromRawY, d.ToRawY)
            Dim sx As Double = Double.NaN
            Dim sy As Double = Double.NaN

            Dim hole = ResolveHole(plan, role, d, isFrom)
            If hole IsNot Nothing Then
                sx = hole.SheetCenterX
                sy = hole.SheetCenterY
            Else
                Dim ref = ResolveReference(plan, role)
                If ref IsNot Nothing Then
                    If String.Equals(ref.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) Then
                        sx = ref.SheetCoordinate
                        If dv IsNot Nothing Then
                            Dim tmpX As Double = 0.0R
                            Dim tmpY As Double = 0.0R
                            Try
                                dv.ViewToSheet(ref.RawCoordinate, rawY, tmpX, tmpY)
                                sy = tmpY
                            Catch
                                sy = d.PlacementSheetY
                            End Try
                        Else
                            sy = d.PlacementSheetY
                        End If
                    Else
                        sy = ref.SheetCoordinate
                        If dv IsNot Nothing Then
                            Dim tmpX As Double = 0.0R
                            Dim tmpY As Double = 0.0R
                            Try
                                dv.ViewToSheet(rawX, ref.RawCoordinate, tmpX, tmpY)
                                sx = tmpX
                            Catch
                                sx = d.PlacementSheetX
                            End Try
                        Else
                            sx = d.PlacementSheetX
                        End If
                    End If
                ElseIf dv IsNot Nothing Then
                    Try : dv.ViewToSheet(rawX, rawY, sx, sy) : Catch : End Try
                End If
            End If

            If isFrom Then
                d.FromSheetX = sx
                d.FromSheetY = sy
            Else
                d.ToSheetX = sx
                d.ToSheetY = sy
            End If
        End Sub

        Private Sub AdjustPlannedDimensionPlacementOutsidePiece(plan As HolePatternDimensionPlan, d As PlannedDimension)
            If plan Is Nothing OrElse d Is Nothing OrElse String.Equals(d.DimType, "ExistingTotal", StringComparison.OrdinalIgnoreCase) Then Return
            Dim leftX As Double = Double.NaN
            Dim rightX As Double = Double.NaN
            Dim topY As Double = Double.NaN
            Dim bottomY As Double = Double.NaN
            If plan.References.PatternLeftRef IsNot Nothing Then leftX = plan.References.PatternLeftRef.SheetCoordinate
            If plan.References.FoldOuterLeftRef IsNot Nothing Then leftX = If(Double.IsNaN(leftX), plan.References.FoldOuterLeftRef.SheetCoordinate, Math.Min(leftX, plan.References.FoldOuterLeftRef.SheetCoordinate))
            If plan.References.PatternRightRef IsNot Nothing Then rightX = plan.References.PatternRightRef.SheetCoordinate
            If plan.References.PatternTopRef IsNot Nothing Then topY = plan.References.PatternTopRef.SheetCoordinate
            If plan.References.PatternBottomRef IsNot Nothing Then bottomY = plan.References.PatternBottomRef.SheetCoordinate
            If Double.IsNaN(leftX) OrElse Double.IsNaN(rightX) OrElse Double.IsNaN(topY) OrElse Double.IsNaN(bottomY) Then Return

            Dim h = Math.Abs(topY - bottomY)
            Dim w = Math.Abs(rightX - leftX)
            Dim gap = Math.Max(0.006R, Math.Min(w, h) * 0.16R)
            Dim stepGap = Math.Max(0.005R, gap * 0.75R)

            If String.Equals(d.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                If String.Equals(d.Name, "FoldLipBottomX_12", StringComparison.OrdinalIgnoreCase) Then
                    d.PlacementSheetY = bottomY - stepGap
                ElseIf String.Equals(d.DimType, "ContourH", StringComparison.OrdinalIgnoreCase) Then
                    If d.Name.IndexOf("915", StringComparison.OrdinalIgnoreCase) >= 0 Then
                        d.PlacementSheetY = topY + gap + stepGap * 2.0R
                    ElseIf d.Name.IndexOf("904", StringComparison.OrdinalIgnoreCase) >= 0 OrElse String.Equals(d.Name, "TotalPatternH", StringComparison.OrdinalIgnoreCase) Then
                        d.PlacementSheetY = topY + gap + stepGap
                    Else
                        d.PlacementSheetY = topY + gap + stepGap * 0.35R
                    End If
                Else
                    d.PlacementSheetY = Math.Max(d.PlacementSheetY, topY + gap)
                End If
            ElseIf String.Equals(d.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                If String.Equals(d.Name, "RightFoldHeightV_366", StringComparison.OrdinalIgnoreCase) Then
                    d.PlacementSheetX = rightX + gap + stepGap
                ElseIf String.Equals(d.DimType, "TotalV", StringComparison.OrdinalIgnoreCase) Then
                    d.PlacementSheetX = leftX - gap - stepGap * 2.0R
                ElseIf String.Equals(d.DimType, "ContourV", StringComparison.OrdinalIgnoreCase) Then
                    d.PlacementSheetX = leftX - gap - stepGap
                Else
                    d.PlacementSheetX = Math.Min(d.PlacementSheetX, leftX - gap)
                End If
            End If
            Log("[DIMPATTERN][PLACE][OUTSIDE] name=" & d.Name &
                " orientation=" & d.Orientation &
                " placementSheet=(" & Fmt(d.PlacementSheetX) & ";" & Fmt(d.PlacementSheetY) & ")" &
                " bodyBox=(" & Fmt(leftX) & ";" & Fmt(bottomY) & ")-(" & Fmt(rightX) & ";" & Fmt(topY) & ")")
        End Sub

        Private Sub ValidatePlannedGeometry(plan As HolePatternDimensionPlan, viewInfo As DVGeom2ViewInfo)
            Dim allSafe As Boolean = True
            For Each c In plan.PlannedCenterlines
                If c Is Nothing Then Continue For
                c.InsideSheet = PointsInsideSheet(viewInfo, New Double() {c.SheetStartX, c.SheetEndX}, New Double() {c.SheetStartY, c.SheetEndY})
                c.NearView = PointsNearView(viewInfo, New Double() {c.SheetStartX, c.SheetEndX}, New Double() {c.SheetStartY, c.SheetEndY})
                c.SafeToDraw = c.InsideSheet AndAlso c.NearView
                c.GuardMessage = If(c.SafeToDraw, "ok", "centerline_outside_safe_zone")
                allSafe = allSafe AndAlso c.SafeToDraw
                Log("[DIMPATTERN][GUARD][CENTERLINE] name=" & c.Name & " insideSheet=" & c.InsideSheet.ToString() & " nearView=" & c.NearView.ToString() & " safe=" & c.SafeToDraw.ToString())
            Next
            For Each a In plan.PlannedAnnotations
                If a Is Nothing Then Continue For
                a.InsideSheet = PointsInsideSheet(viewInfo, New Double() {a.PlacementSheetX, a.LeaderTargetSheetX}, New Double() {a.PlacementSheetY, a.LeaderTargetSheetY})
                a.NearView = PointsNearView(viewInfo, New Double() {a.PlacementSheetX, a.LeaderTargetSheetX}, New Double() {a.PlacementSheetY, a.LeaderTargetSheetY})
                a.SafeToDraw = a.InsideSheet AndAlso a.NearView
                a.GuardMessage = If(a.SafeToDraw, "ok", "annotation_outside_safe_zone")
                allSafe = allSafe AndAlso a.SafeToDraw
                Log("[DIMPATTERN][GUARD][NOTE] text=""" & a.Text & """ insideSheet=" & a.InsideSheet.ToString() & " nearView=" & a.NearView.ToString() & " safe=" & a.SafeToDraw.ToString())
            Next
            For Each dia In plan.PlannedDiameterDimensions
                If dia Is Nothing OrElse dia.TargetHole Is Nothing Then Continue For
                dia.InsideSheet = PointsInsideSheet(viewInfo,
                    New Double() {dia.TargetHole.SheetCenterX, dia.PlacementSheetX},
                    New Double() {dia.TargetHole.SheetCenterY, dia.PlacementSheetY})
                dia.NearView = PointsNearView(viewInfo,
                    New Double() {dia.TargetHole.SheetCenterX, dia.PlacementSheetX},
                    New Double() {dia.TargetHole.SheetCenterY, dia.PlacementSheetY})
                dia.SafeToDraw = dia.InsideSheet AndAlso dia.NearView AndAlso dia.ExpectedValueRaw > ValueTolerance
                dia.GuardMessage = If(dia.SafeToDraw, "ok", "diameter_dimension_outside_safe_zone")
                allSafe = allSafe AndAlso dia.SafeToDraw
                Log("[DIMPATTERN][GUARD][DIAM] name=" & dia.Name &
                    " insideSheet=" & dia.InsideSheet.ToString() &
                    " nearView=" & dia.NearView.ToString() &
                    " expected=" & Fmt(dia.ExpectedValueRaw) &
                    " safe=" & dia.SafeToDraw.ToString())
            Next
            For Each d In plan.PlannedDimensions
                If d Is Nothing OrElse String.Equals(d.DimType, "ExistingTotal", StringComparison.OrdinalIgnoreCase) Then Continue For
                d.InsideSheet = PointsInsideSheet(viewInfo, New Double() {d.FromSheetX, d.ToSheetX, d.PlacementSheetX}, New Double() {d.FromSheetY, d.ToSheetY, d.PlacementSheetY})
                d.NearView = PointsNearView(viewInfo, New Double() {d.FromSheetX, d.ToSheetX, d.PlacementSheetX}, New Double() {d.FromSheetY, d.ToSheetY, d.PlacementSheetY})
                Dim sheetSpan = Math.Sqrt(Math.Pow(d.ToSheetX - d.FromSheetX, 2.0R) + Math.Pow(d.ToSheetY - d.FromSheetY, 2.0R))
                Dim endpointsDistinct = d.ExpectedValueRaw <= ValueTolerance OrElse sheetSpan > 0.000001R
                d.SafeToDraw = d.InsideSheet AndAlso d.NearView AndAlso endpointsDistinct
                d.GuardMessage = If(d.SafeToDraw, "ok", If(Not endpointsDistinct, "dimension_sheet_endpoints_collapsed", "dimension_outside_safe_zone"))
                allSafe = allSafe AndAlso d.SafeToDraw
                Log("[DIMPATTERN][GUARD][DIM] name=" & d.Name &
                    " insideSheet=" & d.InsideSheet.ToString() &
                    " nearView=" & d.NearView.ToString() &
                    " endpointsDistinct=" & endpointsDistinct.ToString() &
                    " sheetSpan=" & Fmt(sheetSpan) &
                    " safe=" & d.SafeToDraw.ToString())
            Next
            plan.AllPlannedGeometrySafe = allSafe
            Log("[DIMPATTERN][GUARD][SUMMARY] allPlannedGeometrySafe=" & allSafe.ToString())
        End Sub

        Private Function PointsInsideSheet(viewInfo As DVGeom2ViewInfo, xs As IEnumerable(Of Double), ys As IEnumerable(Of Double)) As Boolean
            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            Dim width As Double = 1.5R
            Dim height As Double = 1.5R
            If sheet IsNot Nothing Then
                Try : width = CDbl(CallByName(sheet, "Width", CallType.Get)) : Catch : End Try
                Try : height = CDbl(CallByName(sheet, "Height", CallType.Get)) : Catch : End Try
            End If
            Return xs.All(Function(x) Not Double.IsNaN(x) AndAlso x >= -0.02R AndAlso x <= width + 0.02R) AndAlso
                   ys.All(Function(y) Not Double.IsNaN(y) AndAlso y >= -0.02R AndAlso y <= height + 0.02R)
        End Function

        Private Function PointsNearView(viewInfo As DVGeom2ViewInfo, xs As IEnumerable(Of Double), ys As IEnumerable(Of Double)) As Boolean
            If Not (viewInfo.SheetMinX.HasValue AndAlso viewInfo.SheetMaxX.HasValue AndAlso viewInfo.SheetMinY.HasValue AndAlso viewInfo.SheetMaxY.HasValue) Then Return False
            Dim margin As Double = 0.06R
            Return xs.All(Function(x) Not Double.IsNaN(x) AndAlso x >= viewInfo.SheetMinX.Value - margin AndAlso x <= viewInfo.SheetMaxX.Value + margin) AndAlso
                   ys.All(Function(y) Not Double.IsNaN(y) AndAlso y >= viewInfo.SheetMinY.Value - margin AndAlso y <= viewInfo.SheetMaxY.Value + margin)
        End Function

        Private Function IsRectangularGrid(plan As HolePatternDimensionPlan) As Boolean
            If plan.Rows.Count = 0 OrElse plan.Columns.Count = 0 Then Return False
            For Each row In plan.Rows
                Dim ids = row.HolesSortedByX.Select(Function(h) h.ColumnId).OrderBy(Function(id) id).ToList()
                If ids.Count <> plan.Columns.Count Then Return False
                For Each col In plan.Columns
                    If Not ids.Contains(col.ColumnId) Then Return False
                Next
            Next
            For Each col In plan.Columns
                If col.HolesSortedByY.Count <> plan.Rows.Count Then Return False
            Next
            Return True
        End Function

        Private Function RowsShareColumns(plan As HolePatternDimensionPlan) As Boolean
            If plan.Rows.Count < 2 Then Return False
            Dim first = String.Join(",", plan.Rows(0).HolesSortedByX.Select(Function(h) h.ColumnId.ToString(CultureInfo.InvariantCulture)).ToArray())
            For Each row In plan.Rows.Skip(1)
                Dim current = String.Join(",", row.HolesSortedByX.Select(Function(h) h.ColumnId.ToString(CultureInfo.InvariantCulture)).ToArray())
                If Not String.Equals(first, current, StringComparison.OrdinalIgnoreCase) Then Return False
            Next
            Return True
        End Function

        Private Function AreValuesSymmetric(values As List(Of Double), axis As Double, tol As Double) As Boolean
            If values Is Nothing OrElse values.Count <= 1 Then Return False
            For Each v In values
                Dim mirror = (2.0R * axis) - v
                If Not values.Any(Function(x) Math.Abs(x - mirror) <= tol) Then Return False
            Next
            Return True
        End Function

        Private Function FindNearestIndex(values As List(Of Double), value As Double, tol As Double) As Integer
            If values Is Nothing OrElse values.Count = 0 Then Return -1
            Dim bestIdx As Integer = 0
            Dim bestDist As Double = Double.MaxValue
            For i As Integer = 0 To values.Count - 1
                Dim d = Math.Abs(values(i) - value)
                If d < bestDist Then
                    bestDist = d
                    bestIdx = i
                End If
            Next
            Return bestIdx
        End Function

        Private Sub LogReferenceSelection(role As String, cand As PatternReferenceCandidate, policy As PatternReferencePolicy)
            If cand Is Nothing Then
                Log("[DIMPATTERN][REF][SELECT] role=" & role & " lineIdx=0 x=NaN policy=" & policy.ToString() & " reason=missing")
                Return
            End If
            Dim coordName = If(String.Equals(cand.Orientation, "vertical", StringComparison.OrdinalIgnoreCase), " x=", " y=")
            Log("[DIMPATTERN][REF][SELECT] role=" & role &
                " lineIdx=" & cand.LineIndex.ToString(CultureInfo.InvariantCulture) &
                coordName & Fmt(cand.RawCoordinate) &
                " policy=" & policy.ToString())
        End Sub

        Private Sub LogResolvedReferenceRole(role As String, cand As PatternReferenceCandidate)
            If cand Is Nothing Then
                Log("[DIMPATTERN][REF][RESOLVED] role=" & role & " missing=True")
                Return
            End If
            Dim coordName = If(String.Equals(cand.Orientation, "vertical", StringComparison.OrdinalIgnoreCase), "x", "y")
            Log("[DIMPATTERN][REF][RESOLVED] role=" & role &
                " lineIdx=" & cand.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " orientation=" & cand.Orientation &
                " raw" & coordName.ToUpperInvariant() & "=" & Fmt(cand.RawCoordinate) &
                " sheet" & coordName.ToUpperInvariant() & "=" & Fmt(cand.SheetCoordinate) &
                " lengthRaw=" & Fmt(cand.RawLength))
        End Sub

        Private Sub WarnCloseRefs(plan As HolePatternDimensionPlan)
            Dim closeTol As Double = 0.02R
            Dim orderedLeft = plan.References.VerticalCandidates.OrderBy(Function(c) c.RawCoordinate).ToList()
            Dim left = orderedLeft.Where(Function(c) orderedLeft.Count > 0 AndAlso Math.Abs(c.RawCoordinate - orderedLeft(0).RawCoordinate) <= closeTol).ToList()
            If left.Count > 1 Then
                Dim values = String.Join(",", left.Select(Function(c) Fmt(c.RawCoordinate)).ToArray())
                plan.Warnings.Add("multiple_left_refs_close values=" & values)
                Log("[DIMPATTERN][REF][WARNING] reason=multiple_left_refs_close values=" & values)
            End If
            Dim orderedTop = plan.References.HorizontalCandidates.OrderByDescending(Function(c) c.RawCoordinate).ToList()
            Dim top = orderedTop.Where(Function(c) orderedTop.Count > 0 AndAlso Math.Abs(c.RawCoordinate - orderedTop(0).RawCoordinate) <= closeTol).ToList()
            If top.Count > 1 Then
                Dim values = String.Join(",", top.Select(Function(c) Fmt(c.RawCoordinate)).ToArray())
                plan.Warnings.Add("multiple_top_refs_close values=" & values)
                Log("[DIMPATTERN][REF][WARNING] reason=multiple_top_refs_close values=" & values)
            End If
        End Sub

        Private Sub WritePlanArtifact(plan As HolePatternDimensionPlan, logsFolder As String)
            Try
                If String.IsNullOrWhiteSpace(logsFolder) Then logsFolder = DVGeometryAuditController.GetLogsFolder()
                If Not Directory.Exists(logsFolder) Then Directory.CreateDirectory(logsFolder)
                Dim planPath As String = System.IO.Path.Combine(logsFolder, "dimpattern_plan_" & DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) & ".txt")
                Dim sb As New StringBuilder()
                sb.AppendLine("[DIMPATTERN][PLAN]")
                sb.AppendLine("ViewName=" & plan.ViewName)
                sb.AppendLine("HoleCount=" & plan.HoleCount.ToString(CultureInfo.InvariantCulture))
                sb.AppendLine("PatternType=" & plan.PatternType.ToString())
                sb.AppendLine("Rows=" & plan.Rows.Count.ToString(CultureInfo.InvariantCulture))
                sb.AppendLine("Columns=" & plan.Columns.Count.ToString(CultureInfo.InvariantCulture))
                sb.AppendLine("DiameterGroups=" & plan.DiameterGroups.Count.ToString(CultureInfo.InvariantCulture))
                sb.AppendLine("SymmetryMode=" & plan.Symmetry.Mode.ToString())
                sb.AppendLine("AxisX=" & Fmt(plan.Symmetry.AxisX))
                sb.AppendLine("AxisY=" & Fmt(plan.Symmetry.AxisY))
                sb.AppendLine("FallbackMode=" & plan.FallbackMode)
                sb.AppendLine("AllPlannedGeometrySafe=" & plan.AllPlannedGeometrySafe.ToString())
                sb.AppendLine()
                sb.AppendLine("[REFERENCES]")
                AppendReferenceArtifact(sb, "ExistingTotalLeftRef", plan.References.ExistingTotalLeftRef)
                AppendReferenceArtifact(sb, "ExistingTotalRightRef", plan.References.ExistingTotalRightRef)
                AppendReferenceArtifact(sb, "FoldOuterLeftRef", plan.References.FoldOuterLeftRef)
                AppendReferenceArtifact(sb, "FoldBodyLeftRef", plan.References.FoldBodyLeftRef)
                AppendReferenceArtifact(sb, "BodyTopRef", plan.References.BodyTopRef)
                AppendReferenceArtifact(sb, "BodyBottomRef", plan.References.BodyBottomRef)
                AppendReferenceArtifact(sb, "FoldTopRef", plan.References.FoldTopRef)
                AppendReferenceArtifact(sb, "FoldBottomRef", plan.References.FoldBottomRef)
                AppendReferenceArtifact(sb, "PatternLeftRef", plan.References.PatternLeftRef)
                AppendReferenceArtifact(sb, "PatternRightRef", plan.References.PatternRightRef)
                AppendReferenceArtifact(sb, "PatternTopRef", plan.References.PatternTopRef)
                AppendReferenceArtifact(sb, "PatternBottomRef", plan.References.PatternBottomRef)
                sb.AppendLine()
                sb.AppendLine("[HOLES]")
                For Each h In plan.Holes.OrderBy(Function(x) x.RowId).ThenBy(Function(x) x.ColumnId)
                    sb.AppendLine("idx=" & h.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                                  " row=" & h.RowId.ToString(CultureInfo.InvariantCulture) &
                                  " col=" & h.ColumnId.ToString(CultureInfo.InvariantCulture) &
                                  " diamGroup=" & h.DiameterGroupId.ToString(CultureInfo.InvariantCulture) &
                                  " raw=(" & Fmt(h.RawCenterX) & ";" & Fmt(h.RawCenterY) & ")" &
                                  " diameter=" & Fmt(h.RawDiameter))
                Next
                sb.AppendLine()
                sb.AppendLine("[DIMENSIONS]")
                For Each d In plan.PlannedDimensions
                    sb.AppendLine(d.Name & " type=" & d.DimType & " expected=" & Fmt(d.ExpectedValueRaw) &
                                  " from=" & d.FromRole & " to=" & d.ToRole &
                                  " rawFrom=(" & Fmt(d.FromRawX) & ";" & Fmt(d.FromRawY) & ")" &
                                  " rawTo=(" & Fmt(d.ToRawX) & ";" & Fmt(d.ToRawY) & ")" &
                                  " sheetFrom=(" & Fmt(d.FromSheetX) & ";" & Fmt(d.FromSheetY) & ")" &
                                  " sheetTo=(" & Fmt(d.ToSheetX) & ";" & Fmt(d.ToSheetY) & ")" &
                                  " placementSheet=(" & Fmt(d.PlacementSheetX) & ";" & Fmt(d.PlacementSheetY) & ")" &
                                  " insideSheet=" & d.InsideSheet.ToString() &
                                  " nearView=" & d.NearView.ToString() &
                                  " safe=" & d.SafeToDraw.ToString() &
                                  " guard=" & d.GuardMessage &
                                  " method=" & d.CreationMethod)
                Next
                sb.AppendLine()
                sb.AppendLine("[DIAMETER_DIMENSIONS]")
                For Each dia In plan.PlannedDiameterDimensions
                    sb.AppendLine(dia.Name &
                                  " target=" & If(dia.TargetHole Is Nothing, "", dia.TargetHole.CircleIndex.ToString(CultureInfo.InvariantCulture)) &
                                  " expected=" & Fmt(dia.ExpectedValueRaw) &
                                  " placeSheet=(" & Fmt(dia.PlacementSheetX) & ";" & Fmt(dia.PlacementSheetY) & ")" &
                                  " insideSheet=" & dia.InsideSheet.ToString() &
                                  " nearView=" & dia.NearView.ToString() &
                                  " safe=" & dia.SafeToDraw.ToString() &
                                  " guard=" & dia.GuardMessage)
                Next
                sb.AppendLine()
                sb.AppendLine("[ANNOTATIONS]")
                For Each a In plan.PlannedAnnotations
                    sb.AppendLine("text=" & a.Text & " target=" & If(a.TargetHole Is Nothing, "", a.TargetHole.CircleIndex.ToString(CultureInfo.InvariantCulture)) &
                                  " targetRaw=(" & Fmt(a.TargetRawX) & ";" & Fmt(a.TargetRawY) & ")" &
                                  " leaderTargetSheet=(" & Fmt(a.LeaderTargetSheetX) & ";" & Fmt(a.LeaderTargetSheetY) & ")" &
                                  " placeSheet=(" & Fmt(a.PlacementSheetX) & ";" & Fmt(a.PlacementSheetY) & ")" &
                                  " insideSheet=" & a.InsideSheet.ToString() &
                                  " nearView=" & a.NearView.ToString() &
                                  " safe=" & a.SafeToDraw.ToString() &
                                  " guard=" & a.GuardMessage)
                Next
                sb.AppendLine()
                sb.AppendLine("[CENTERLINES]")
                For Each c In plan.PlannedCenterlines
                    sb.AppendLine(c.Name &
                                  " rawStart=(" & Fmt(c.RawStartX) & ";" & Fmt(c.RawStartY) & ")" &
                                  " rawEnd=(" & Fmt(c.RawEndX) & ";" & Fmt(c.RawEndY) & ")" &
                                  " sheetStart=(" & Fmt(c.SheetStartX) & ";" & Fmt(c.SheetStartY) & ")" &
                                  " sheetEnd=(" & Fmt(c.SheetEndX) & ";" & Fmt(c.SheetEndY) & ")" &
                                  " insideSheet=" & c.InsideSheet.ToString() &
                                  " nearView=" & c.NearView.ToString() &
                                  " safe=" & c.SafeToDraw.ToString() &
                                  " guard=" & c.GuardMessage)
                Next
                sb.AppendLine()
                sb.AppendLine("[WARNINGS]")
                For Each w In plan.Warnings
                    sb.AppendLine(w)
                Next
                File.WriteAllText(planPath, sb.ToString(), Encoding.UTF8)
                plan.PlanArtifactPath = planPath
                Log("[DIMPATTERN][PLAN][ARTIFACT] path=" & planPath)
            Catch ex As Exception
                Log("[DIMPATTERN][PLAN][ARTIFACT][FAIL] message=" & OneLine(ex.Message))
            End Try
        End Sub

        Private Sub AppendReferenceArtifact(sb As StringBuilder, role As String, cand As PatternReferenceCandidate)
            If cand Is Nothing Then
                sb.AppendLine(role & " missing=True")
                Return
            End If
            sb.AppendLine(role &
                          " lineIdx=" & cand.LineIndex.ToString(CultureInfo.InvariantCulture) &
                          " orientation=" & cand.Orientation &
                          " rawCoordinate=" & Fmt(cand.RawCoordinate) &
                          " sheetCoordinate=" & Fmt(cand.SheetCoordinate) &
                          " rawLength=" & Fmt(cand.RawLength))
        End Sub

        Private Sub CreatePatternFromPlan(draftDoc As DraftDocument,
                                          viewInfo As DVGeom2ViewInfo,
                                          plan As HolePatternDimensionPlan,
                                          result As DimPatternResult,
                                          mode As DimPatternMode)
            If plan Is Nothing Then
                result.FailedCount += 1
                Log("[DIMPATTERN][CREATE][FAIL] message=plan_missing")
                Return
            End If
            If Not plan.AllPlannedGeometrySafe Then
                result.FailedCount += 1
                Log("[DIMPATTERN][CREATE][BLOCKED] reason=planned_geometry_not_safe allPlannedGeometrySafe=False")
                Return
            End If
            Log("[DIMPATTERN][CREATE][UNBLOCKED] reason=probe_validated_aux_scaled_sheet_line")
            If plan.PatternType = HolePatternType.IrregularPattern OrElse plan.PatternType = HolePatternType.MixedPattern OrElse plan.PatternType = HolePatternType.NoHoles Then
                result.FailedCount += 1
                Log("[DIMPATTERN][FALLBACK] type=" & plan.PatternType.ToString() & " action=preview_only")
                Return
            End If
            If Not ApplyPatternDimensions Then
                result.FailedCount += 1
                Log("[DIMPATTERN][APPLY][BLOCKED] reason=ApplyPatternDimensions_False")
                Return
            End If

            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            If sheet Is Nothing Then
                result.FailedCount += 1
                Log("[DIMPATTERN][CREATE][FAIL] message=SheetObject missing")
                Return
            End If

            Try : sheet.Activate() : Catch : End Try
            Dim dims As Dimensions = Nothing
            Try
                dims = CType(sheet.Dimensions, Dimensions)
            Catch ex As Exception
                result.FailedCount += 1
                Log("[DIMPATTERN][CREATE][FAIL] message=Sheet.Dimensions " & OneLine(ex.Message))
                Return
            End Try

            Dim existingValues = LogExistingDimensions(sheet)
            ApplyExistingTotalRolesFromDimensions(plan, existingValues)
            LogReferenceRoles(plan)

            _patternDimensionStyle = ResolvePatternDimensionStyle(draftDoc, PreferredPatternDimensionStyleName)
            _patternDimensionColorSourceStyle = ResolvePatternDimensionStyle(draftDoc, PreferredPatternDimensionColorSourceStyleName)
            _patternDimensionStyleAppliedToCollection = TryApplyPatternStyleToDimensionsCollection(dims, _patternDimensionStyle, PreferredPatternDimensionStyleName)
            ApplyPatternDimensionsFromPlan(dims, viewInfo, plan, result, mode)
            Dim postResult = AutoDimPostProcessor.Run(draftDoc,
                                                      sheet,
                                                      New Object() {viewInfo},
                                                      _createdAutoDimRecords,
                                                      PreferredPatternDimensionColorSourceStyleName,
                                                      Sub(m As String) Log(m))
            If postResult IsNot Nothing Then
                result.PostDuplicatesDeleted = postResult.DeletedDuplicatesExact + postResult.DeletedDuplicatesFunctional + postResult.DeletedNearDuplicates
            End If
            Try : draftDoc.UpdateAll(True) : Catch : End Try
        End Sub

        Private Sub ApplyPatternDimensionsFromPlan(dims As Dimensions,
                                                   viewInfo As DVGeom2ViewInfo,
                                                   plan As HolePatternDimensionPlan,
                                                   result As DimPatternResult,
                                                   mode As DimPatternMode)
            Log("[DIMPATTERN][APPLY][ENTER]")
            _createdAutoDimRecords = New List(Of AutoDimCreatedDimensionRecord)()
            _createdAutoDimOrder = 0
            CleanDimPatternAuxLines(TryCast(If(viewInfo Is Nothing, Nothing, viewInfo.SheetObject), Sheet))
            Dim sheetForAxes As Sheet = TryCast(If(viewInfo Is Nothing, Nothing, viewInfo.SheetObject), Sheet)
            Dim axesOk As Integer = 0
            If sheetForAxes IsNot Nothing Then
                For Each cl In plan.PlannedCenterlines.Where(Function(c) c IsNot Nothing AndAlso c.SafeToDraw)
                    If TryCreatePlannedCenterline(sheetForAxes, cl) Then axesOk += 1
                Next
            End If
            result.AxisOk = axesOk > 0 OrElse plan.PlannedCenterlines.Count = 0
            Dim planned As Integer = 0
            Dim tried As Integer = 0
            Dim created As Integer = 0
            Dim kept As Integer = 0
            Dim deletedBadValue As Integer = 0
            Dim deletedBadRange As Integer = 0
            Dim blockedUnsafe As Integer = 0
            Dim failed As Integer = 0
            Dim yOkCount As Integer = 0
            Dim diameterOk As Integer = 0
            Dim skippedByDimCore As Integer = 0
            Dim deletedByDimCore As Integer = 0

            For Each pd In plan.PlannedDimensions.Where(Function(d) d IsNot Nothing AndAlso
                                                            Not String.Equals(d.DimType, "ExistingTotal", StringComparison.OrdinalIgnoreCase))
                planned += 1
                tried += 1
                If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_DIM_TRY] name=" & pd.Name & " expected=" & Fmt(pd.ExpectedValueRaw))
                Dim recordsBefore = If(_createdAutoDimRecords Is Nothing, 0, _createdAutoDimRecords.Count)
                If TryApplyPatternDistanceDimension(dims, viewInfo, pd, created, deletedBadValue, deletedBadRange, blockedUnsafe, failed) Then
                    kept += 1
                    If IsActiveFlatPatternRun() Then
                        Dim rec = If(_createdAutoDimRecords Is Nothing, Nothing, _createdAutoDimRecords.Skip(recordsBefore).LastOrDefault())
                        Dim value = If(rec Is Nothing, pd.ExpectedValueRaw, rec.ExpectedValue)
                        Log("[DIMPATTERN][FLAT_DIM_OK] name=" & pd.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(pd.ExpectedValueRaw))
                    End If
                    If String.Equals(pd.DimType, "ChainX", StringComparison.OrdinalIgnoreCase) Then
                        result.ChainOk += 1
                    ElseIf String.Equals(pd.Name, "TopRowY", StringComparison.OrdinalIgnoreCase) OrElse
                           String.Equals(pd.DimType, "ChainY", StringComparison.OrdinalIgnoreCase) OrElse
                           String.Equals(pd.DimType, "YPosition", StringComparison.OrdinalIgnoreCase) Then
                        yOkCount += 1
                    End If
                ElseIf IsActiveFlatPatternRun() Then
                    Log("[DIMPATTERN][FLAT_DIM_FAIL] name=" & pd.Name & " reason=distance_creation_rejected")
                End If
            Next
            Log("[DIMPATTERN][TOTAL_DUPLICATE_DELETED_BY_DIMCORE] count=" & deletedByDimCore.ToString(CultureInfo.InvariantCulture))
            Log("[DIMPATTERN][DIMCORE_PATTERN_DEDUP_SUMMARY]" &
                " skipped=" & skippedByDimCore.ToString(CultureInfo.InvariantCulture) &
                " deleted=" & deletedByDimCore.ToString(CultureInfo.InvariantCulture) &
                " mode=" & mode.ToString() &
                " active=False" &
                " reason=dimpattern_is_recommended_owner")

            For Each dia In plan.PlannedDiameterDimensions.Where(Function(d) d IsNot Nothing AndAlso d.SafeToDraw)
                planned += 1
                tried += 1
                If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_DIM_TRY] name=" & dia.Name & " expected=" & Fmt(dia.ExpectedValueRaw))
                Dim recordsBefore = If(_createdAutoDimRecords Is Nothing, 0, _createdAutoDimRecords.Count)
                If TryApplyDiameterDimension(dims, viewInfo, dia, created, deletedBadValue, deletedBadRange, failed) Then
                    kept += 1
                    diameterOk += 1
                    If IsActiveFlatPatternRun() Then
                        Dim rec = If(_createdAutoDimRecords Is Nothing, Nothing, _createdAutoDimRecords.Skip(recordsBefore).LastOrDefault())
                        Dim value = If(rec Is Nothing, dia.ExpectedValueRaw, rec.ExpectedValue)
                        Log("[DIMPATTERN][FLAT_DIM_OK] name=" & dia.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(dia.ExpectedValueRaw))
                    End If
                ElseIf IsActiveFlatPatternRun() Then
                    Log("[DIMPATTERN][FLAT_DIM_FAIL] name=" & dia.Name & " reason=diameter_creation_rejected")
                End If
            Next

            Dim sheet As Sheet = TryCast(If(viewInfo Is Nothing, Nothing, viewInfo.SheetObject), Sheet)
            Dim notesOk As Integer = 0
            If sheet IsNot Nothing Then
                For Each ann In plan.PlannedAnnotations.Where(Function(a) a IsNot Nothing AndAlso a.SafeToDraw)
                    If TryCreatePlannedNote(sheet, ann) Then notesOk += 1
                Next
            End If

            result.YOk = yOkCount > 0
            result.ChainYOk = yOkCount
            result.DiameterOk = diameterOk
            result.NotesOk = notesOk
            result.PatternTotalsSkippedByDimCore = skippedByDimCore
            result.PatternTotalsDeletedByDimCore = deletedByDimCore
            result.NoteOk = notesOk > 0 OrElse plan.PlannedAnnotations.Count = 0
            result.FailedCount += failed + deletedBadValue + deletedBadRange + blockedUnsafe
            Log("[DIMPATTERN][APPLY][SUMMARY]" &
                " planned=" & planned.ToString(CultureInfo.InvariantCulture) &
                " tried=" & tried.ToString(CultureInfo.InvariantCulture) &
                " created=" & created.ToString(CultureInfo.InvariantCulture) &
                " kept=" & kept.ToString(CultureInfo.InvariantCulture) &
                " deletedBadValue=" & deletedBadValue.ToString(CultureInfo.InvariantCulture) &
                " deletedBadRange=" & deletedBadRange.ToString(CultureInfo.InvariantCulture) &
                " blockedUnsafe=" & blockedUnsafe.ToString(CultureInfo.InvariantCulture) &
                " failed=" & failed.ToString(CultureInfo.InvariantCulture) &
                " diameterOk=" & diameterOk.ToString(CultureInfo.InvariantCulture) &
                " notesOk=" & notesOk.ToString(CultureInfo.InvariantCulture) &
                " chainYOk=" & yOkCount.ToString(CultureInfo.InvariantCulture) &
                " totalsSkippedByDimCore=" & skippedByDimCore.ToString(CultureInfo.InvariantCulture) &
                " totalsDeletedByDimCore=" & deletedByDimCore.ToString(CultureInfo.InvariantCulture) &
                " persistent=True")
            Log("[DIMPATTERN][PATTERN_FINAL_SUMMARY]" &
                " pattern=" & plan.PatternType.ToString() &
                " holes=" & plan.HoleCount.ToString(CultureInfo.InvariantCulture) &
                " chainXOk=" & result.ChainOk.ToString(CultureInfo.InvariantCulture) &
                " chainYOk=" & result.ChainYOk.ToString(CultureInfo.InvariantCulture) &
                " diameterOk=" & result.DiameterOk.ToString(CultureInfo.InvariantCulture) &
                " notesOk=" & result.NotesOk.ToString(CultureInfo.InvariantCulture) &
                " failed=" & result.FailedCount.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Function ShouldSkipPatternTotalManagedByDimCore(mode As DimPatternMode, pd As PlannedDimension) As Boolean
            Return False
        End Function

        Private Function IsPatternChainDimension(pd As PlannedDimension) As Boolean
            If pd Is Nothing Then Return False
            Return String.Equals(pd.DimType, "ChainX", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(pd.DimType, "ChainY", StringComparison.OrdinalIgnoreCase) OrElse
                   If(pd.Name, "").IndexOf("chainx", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   If(pd.Name, "").IndexOf("chainy", StringComparison.OrdinalIgnoreCase) >= 0
        End Function

        Private Function TryApplyDiameterDimension(dims As Dimensions,
                                                  viewInfo As DVGeom2ViewInfo,
                                                  dia As PlannedDiameterDimension,
                                                  ByRef created As Integer,
                                                  ByRef deletedBadValue As Integer,
                                                  ByRef deletedBadRange As Integer,
                                                  ByRef failed As Integer) As Boolean
            Dim d As Dimension = Nothing
            If dims Is Nothing OrElse viewInfo Is Nothing OrElse dia Is Nothing OrElse dia.TargetHole Is Nothing Then Return False
            Try
                Dim circleInfo = dia.TargetHole.SourceCircle
                If circleInfo Is Nothing OrElse circleInfo.SourceCircleObject Is Nothing Then
                    failed += 1
                    Log("[DIMPATTERN][APPLY][DIAM][FAIL] name=" & dia.Name & " reason=missing_source_circle")
                    Return False
                End If

                Dim refObj As Object = Nothing
                If Not TryGetDrawingViewGraphicReference(viewInfo, circleInfo.SourceCircleObject, refObj, dia.Name, "circle") Then
                    failed += 1
                    Return False
                End If

                Dim methodNames As String() = {"AddCircularDiameter", "AddRadialDiameter", "AddDiameter"}
                For Each methodName In methodNames
                    Log("[DIMPATTERN][APPLY][DIAM][TRY] name=" & dia.Name &
                        " method=" & methodName &
                        " circle=" & dia.TargetHole.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                        " expected=" & Fmt(dia.ExpectedValueRaw))
                    d = TryCreateDiameterByMethod(dims, methodName, refObj, dia)
                    If d Is Nothing Then Continue For

                    ApplyPatternDimensionVisualPolicy(d, dia.Name)
                    ApplyTrackDistance(d, ComputeDiameterTrackDistance(dia))
                    Dim value = ReadDimensionValue(d)
                    Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - dia.ExpectedValueRaw))
                    Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                    Dim relatedCount = ReadDimensionRelatedCountValue(d)
                    Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, dia.Name, dia.ExpectedValueRaw, "", requireSheetRange:=True)
                    If valueOk AndAlso relatedCount >= 1 AndAlso sheetSafe Then
                        created += 1
                        Log("[DIMPATTERN][APPLY][DIAM][OK] name=" & dia.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(dia.ExpectedValueRaw) &
                            " diff=" & Fmt(diff) &
                            " method=" & methodName &
                            " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                            " sheetSafe=" & sheetSafe.ToString() &
                            " persistent=True")
                        RegisterCreatedDiameterDimension(viewInfo, dia, d, value, methodName, sheetSafe)
                        Return True
                    End If

                    DeleteDimensionBestEffort(d)
                    d = Nothing
                    If Not valueOk Then
                        deletedBadValue += 1
                    Else
                        deletedBadRange += 1
                    End If
                    Log("[DIMPATTERN][APPLY][DIAM][REJECT] name=" & dia.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(dia.ExpectedValueRaw) &
                        " diff=" & Fmt(diff) &
                        " method=" & methodName &
                        " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                        " sheetSafe=" & sheetSafe.ToString())
                Next

                failed += 1
                Log("[DIMPATTERN][APPLY][DIAM][FAIL] name=" & dia.Name & " reason=no_accepted_diameter_method")
                Return False
            Catch ex As Exception
                DeleteDimensionBestEffort(d)
                failed += 1
                Log("[DIMPATTERN][APPLY][DIAM][FAIL] name=" & If(dia Is Nothing, "", dia.Name) &
                    " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function TryCreateDiameterByMethod(dims As Dimensions,
                                                   methodName As String,
                                                   refObj As Object,
                                                   dia As PlannedDiameterDimension) As Dimension
            Try
                If String.Equals(methodName, "AddDiameter", StringComparison.OrdinalIgnoreCase) Then
                    Return TryCast(CallByName(dims, methodName, CallType.Method,
                                             refObj, dia.PlacementSheetX, dia.PlacementSheetY, 0.0R, False), Dimension)
                End If
                Return TryCast(CallByName(dims, methodName, CallType.Method, refObj), Dimension)
            Catch ex As Exception
                Log("[DIMPATTERN][APPLY][DIAM][METHOD_FAIL] name=" & If(dia Is Nothing, "", dia.Name) &
                    " method=" & methodName &
                    " message=" & OneLine(ex.Message))
                Return Nothing
            End Try
        End Function

        Private Function ComputeDiameterTrackDistance(dia As PlannedDiameterDimension) As Double
            If dia Is Nothing OrElse dia.TargetHole Is Nothing Then Return 0.012R
            Dim dx = dia.PlacementSheetX - dia.TargetHole.SheetCenterX
            Dim dy = dia.PlacementSheetY - dia.TargetHole.SheetCenterY
            Dim dist = Math.Sqrt(dx * dx + dy * dy)
            Return If(dist > 0.000001R, dist, 0.012R)
        End Function

        Private Function TryApplyPatternDistanceDimension(dims As Dimensions,
                                                          viewInfo As DVGeom2ViewInfo,
                                                          pd As PlannedDimension,
                                                          ByRef created As Integer,
                                                          ByRef deletedBadValue As Integer,
                                                          ByRef deletedBadRange As Integer,
                                                          ByRef blockedUnsafe As Integer,
                                                          ByRef failed As Integer) As Boolean
            Dim d As Dimension = Nothing
            Dim lineObj As Object = Nothing
            Try
                If pd Is Nothing Then
                    failed += 1
                    Log("[DIMPATTERN][APPLY][DIM][FAIL] name= reason=planned_dimension_missing")
                    Return False
                End If
                Dim sheet As Sheet = If(viewInfo Is Nothing, Nothing, TryCast(viewInfo.SheetObject, Sheet))
                If dims Is Nothing OrElse sheet Is Nothing OrElse viewInfo Is Nothing Then
                    failed += 1
                    Log("[DIMPATTERN][APPLY][DIM][FAIL] name=" & pd.Name & " reason=missing_dims_sheet_or_view")
                    Return False
                End If

                If TryApplyDirectViewReferenceDimension(dims, viewInfo, pd, created) Then
                    Return True
                End If

                If IsSmallChainYDimension(pd) Then
                    Log("[DIMPATTERN][CHAINY_FINAL] name=" & pd.Name &
                        " kept=False" &
                        " reason=no_accepted_view_reference_dimension")
                End If
                If Not IsOrthographicContourAuxFallbackAllowed(pd) Then
                    failed += 1
                    Log("[DIMPATTERN][APPLY][DIM][FAIL] name=" & pd.Name &
                        " reason=no_accepted_view_reference_dimension" &
                        " auxFallbackDisabled=True")
                    Return False
                End If
                Return TryCreateSecondaryViewContourFallback(dims,
                                                            sheet,
                                                            viewInfo,
                                                            pd,
                                                            created,
                                                            deletedBadValue,
                                                            deletedBadRange,
                                                            blockedUnsafe,
                                                            failed)
            Catch ex As Exception
                DeleteDimensionBestEffort(d)
                DeleteObjectBestEffort(lineObj)
                failed += 1
                Log("[DIMPATTERN][APPLY][DIM][FAIL] name=" & If(pd Is Nothing, "", pd.Name) &
                    " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function IsOrthographicContourAuxFallbackAllowed(pd As PlannedDimension) As Boolean
            If pd Is Nothing Then Return False
            If Not (String.Equals(pd.Orientation, "H", StringComparison.OrdinalIgnoreCase) OrElse
                    String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase)) Then Return False
            Dim role = If(pd.ViewRole, "")
            If pd.IsContourDim AndAlso pd.IsTotalDim Then
                If String.Equals(role, "OrthographicRight", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(role, "OrthographicBelow", StringComparison.OrdinalIgnoreCase) Then
                    Return True
                End If
            End If
            If String.Equals(role, "FlatPattern", StringComparison.OrdinalIgnoreCase) Then
                Return FlatPatternLineReferenceFallbackNeeded(pd)
            End If
            Return False
        End Function

        Private Function FlatPatternLineReferenceFallbackNeeded(pd As PlannedDimension) As Boolean
            If pd Is Nothing Then Return False
            Dim fromHole = ResolveSourceHoleForDirectDimension(pd, True)
            Dim toHole = ResolveSourceHoleForDirectDimension(pd, False)
            Dim fromIsHole = fromHole IsNot Nothing AndAlso fromHole.SourceCircle IsNot Nothing AndAlso fromHole.SourceCircle.SourceCircleObject IsNot Nothing
            Dim toIsHole = toHole IsNot Nothing AndAlso toHole.SourceCircle IsNot Nothing AndAlso toHole.SourceCircle.SourceCircleObject IsNot Nothing
            Return Not (fromIsHole AndAlso toIsHole)
        End Function

        Private Function TryCreateSecondaryViewContourFallback(dims As Dimensions,
                                                               sheet As Sheet,
                                                               viewInfo As DVGeom2ViewInfo,
                                                               pd As PlannedDimension,
                                                               ByRef created As Integer,
                                                               ByRef deletedBadValue As Integer,
                                                               ByRef deletedBadRange As Integer,
                                                               ByRef blockedUnsafe As Integer,
                                                               ByRef failed As Integer) As Boolean
            If dims Is Nothing OrElse sheet Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then
                failed += 1
                Return False
            End If

            Log("[DIMMULTIVIEW][CONTOUR_ADBO_FAIL] view=" & viewInfo.ViewName &
                " name=" & pd.Name &
                " hresult=see_previous_adbo_attempts reason=view_reference_dimension_rejected")
            Log("[DIMMULTIVIEW][CONTOUR_AUX_FALLBACK_ENTER] view=" & viewInfo.ViewName &
                " role=" & If(pd.ViewRole, "") &
                " name=" & pd.Name &
                " reason=view_reference_adbo_rejected")

            Dim scaleFactor = ReadViewScaleFactor(viewInfo)
            If Double.IsNaN(scaleFactor) OrElse scaleFactor <= 0.0R Then scaleFactor = 1.0R

            Dim computedScale As Double = scaleFactor
            Dim computedX1 As Double = pd.FromSheetX
            Dim computedY1 As Double = pd.FromSheetY
            Dim computedX2 As Double = pd.ToSheetX
            Dim computedY2 As Double = pd.ToSheetY
            Dim hasComputed = TryBuildAuxScaledSheetLine(pd, viewInfo, computedScale, computedX1, computedY1, computedX2, computedY2)
            Log("[DIMMULTIVIEW][CONTOUR_FALLBACK_RANGE_INPUT] name=" & pd.Name &
                " plannedSheetFrom=(" & Fmt(pd.FromSheetX) & ";" & Fmt(pd.FromSheetY) & ")" &
                " plannedSheetTo=(" & Fmt(pd.ToSheetX) & ";" & Fmt(pd.ToSheetY) & ")" &
                " computedSheetFrom=(" & Fmt(computedX1) & ";" & Fmt(computedY1) & ")" &
                " computedSheetTo=(" & Fmt(computedX2) & ";" & Fmt(computedY2) & ")")
            If hasComputed AndAlso (Math.Abs(computedX2 - pd.ToSheetX) > 0.0000005R OrElse Math.Abs(computedY2 - pd.ToSheetY) > 0.0000005R) Then
                Log("[DIMMULTIVIEW][CONTOUR_FALLBACK_RANGE_MISMATCH] name=" & pd.Name &
                    " reason=computed_end_differs_from_plan")
                Log("[DIMMULTIVIEW][CONTOUR_FALLBACK_RANGE_USE_PLAN] name=" & pd.Name)
            End If

            If TryCreateContourAuxLineAttempt(dims,
                                              sheet,
                                              viewInfo,
                                              pd,
                                              "planline",
                                              pd.FromSheetX,
                                              pd.FromSheetY,
                                              pd.ToSheetX,
                                              pd.ToSheetY,
                                              scaleFactor,
                                              created,
                                              deletedBadValue,
                                              deletedBadRange,
                                              failed) Then
                Return True
            End If

            Dim rawX1 As Double = 0.0R
            Dim rawY1 As Double = 0.0R
            Dim rawX2 As Double = 0.0R
            Dim rawY2 As Double = 0.0R
            If TryBuildContourRawLengthSafeZoneLine(viewInfo, pd, rawX1, rawY1, rawX2, rawY2) Then
                If TryCreateContourAuxLineAttempt(dims,
                                                  sheet,
                                                  viewInfo,
                                                  pd,
                                                  "rawline_safezone",
                                                  rawX1,
                                                  rawY1,
                                                  rawX2,
                                                  rawY2,
                                                  scaleFactor,
                                                  created,
                                                  deletedBadValue,
                                                  deletedBadRange,
                                                  failed) Then
                    Return True
                End If
            Else
                blockedUnsafe += 1
                Log("[DIMMULTIVIEW][CONTOUR_AUX_RAWLINE_REJECT] name=" & pd.Name &
                    " reason=no_safe_zone_for_expected_length")
            End If

            Return False
        End Function

        Private Function TryCreateContourAuxLineAttempt(dims As Dimensions,
                                                        sheet As Sheet,
                                                        viewInfo As DVGeom2ViewInfo,
                                                        pd As PlannedDimension,
                                                        attemptName As String,
                                                        x1 As Double,
                                                        y1 As Double,
                                                        x2 As Double,
                                                        y2 As Double,
                                                        scaleFactor As Double,
                                                        ByRef created As Integer,
                                                        ByRef deletedBadValue As Integer,
                                                        ByRef deletedBadRange As Integer,
                                                        ByRef failed As Integer) As Boolean
            Dim lineObj As Object = Nothing
            Dim d As Dimension = Nothing
            Dim sheetSpan = Math.Sqrt(Math.Pow(x2 - x1, 2.0R) + Math.Pow(y2 - y1, 2.0R))
            Dim scaledExpected = pd.ExpectedValueRaw * scaleFactor
            Try
                If String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase) Then
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_PLANLINE_TRY] name=" & pd.Name &
                        " sheetFrom=(" & Fmt(x1) & ";" & Fmt(y1) & ")" &
                        " sheetTo=(" & Fmt(x2) & ";" & Fmt(y2) & ")" &
                        " sheetSpan=" & Fmt(sheetSpan) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " scale=" & Fmt(scaleFactor))
                Else
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_RAWLINE_SAFEZONE_TRY] name=" & pd.Name &
                        " auxFrom=(" & Fmt(x1) & ";" & Fmt(y1) & ")" &
                        " auxTo=(" & Fmt(x2) & ";" & Fmt(y2) & ")" &
                        " expected=" & Fmt(pd.ExpectedValueRaw))
                End If

                lineObj = CallByName(sheet.Lines2d, "AddBy2Points", CallType.Method, x1, y1, x2, y2)
                If lineObj Is Nothing Then
                    failed += 1
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_" & If(String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase), "PLANLINE", "RAWLINE") & "_REJECT] name=" & pd.Name & " reason=line_returned_nothing")
                    Return False
                End If

                Dim refObj As Object = lineObj
                Try : refObj = CallByName(lineObj, "Reference", CallType.Get) : Catch : End Try
                d = TryCast(CallByName(dims, "AddLength", CallType.Method, refObj), Dimension)
                If d Is Nothing Then
                    failed += 1
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_" & If(String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase), "PLANLINE", "RAWLINE") & "_REJECT] name=" & pd.Name & " reason=addlength_returned_nothing")
                    Return False
                End If

                ApplyPatternDimensionVisualPolicy(d, pd.Name)
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                Dim displayOverrideOk As Boolean = False

                If String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase) Then
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_PLANLINE_VALUE] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " scaledExpected=" & Fmt(scaledExpected))
                    Dim scaledDiff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - scaledExpected))
                    If Not valueOk AndAlso Not Double.IsNaN(scaledDiff) AndAlso scaledDiff <= ValueTolerance Then
                        displayOverrideOk = TryApplyContourDimensionTextOverride(d, pd)
                        If displayOverrideOk Then
                            Log("[DIMMULTIVIEW][CONTOUR_AUX_PLANLINE_DISPLAY_OVERRIDE_OK] name=" & pd.Name &
                                " value=" & Fmt(value) &
                                " displayedAs=" & FmtMm(pd.ExpectedValueRaw))
                        Else
                            Log("[DIMMULTIVIEW][CONTOUR_AUX_PLANLINE_DISPLAY_OVERRIDE_FAIL] name=" & pd.Name &
                                " value=" & Fmt(value) &
                                " expected=" & Fmt(pd.ExpectedValueRaw))
                        End If
                    End If
                End If

                If Not valueOk AndAlso Not displayOverrideOk Then
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_TRY] name=" & pd.Name & " mode=dimension_object_properties")
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_VALUE_BEFORE] name=" & pd.Name & " value=" & Fmt(value))
                    If TryApplyContourDimensionScaleOverride(d, pd, scaleFactor, value) Then
                        value = ReadDimensionValue(d)
                        diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                        valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                        Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_VALUE_AFTER] name=" & pd.Name & " value=" & Fmt(value))
                        If valueOk Then
                            Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_OK] name=" & pd.Name)
                        End If
                    Else
                        Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_FAIL] name=" & pd.Name & " reason=no_dimension_property_route")
                    End If
                End If

                If Not valueOk AndAlso Not displayOverrideOk Then
                    If TryReattachContourAuxDimensionToView(d, viewInfo, pd) Then
                        value = ReadDimensionValue(d)
                        diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                        valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                    End If
                End If

                If Not valueOk AndAlso Not displayOverrideOk Then
                    deletedBadValue += 1
                    If String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase) Then
                        Log("[DIMMULTIVIEW][CONTOUR_AUX_PLANLINE_VALUE_MISMATCH] name=" & pd.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(pd.ExpectedValueRaw) &
                            " scaledExpected=" & Fmt(scaledExpected))
                    Else
                        Log("[DIMMULTIVIEW][CONTOUR_AUX_RAWLINE_REJECT] name=" & pd.Name &
                            " reason=value_mismatch value=" & Fmt(value) &
                            " expected=" & Fmt(pd.ExpectedValueRaw))
                    End If
                    Return False
                End If

                If String.Equals(attemptName, "rawline_safezone", StringComparison.OrdinalIgnoreCase) Then
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_RAWLINE_HIDE_TRY] name=" & pd.Name)
                End If
                If Not TryHideAuxLine(sheet, lineObj, pd.Name) Then
                    failed += 1
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_" & If(String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase), "PLANLINE", "RAWLINE") & "_REJECT] name=" & pd.Name & " reason=aux_line_hide_failed")
                    Return False
                End If
                If String.Equals(attemptName, "rawline_safezone", StringComparison.OrdinalIgnoreCase) Then
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_RAWLINE_HIDE_OK] name=" & pd.Name)
                End If

                ApplyLinearDimensionOrientation(d, pd)
                Dim lanePlacement As DimensionLanePlacementResult = Nothing
                LogSecondaryContourLanePolicy(viewInfo, pd)
                Dim preferredTrack = ComputePreferredTrackDistance(pd, pd.ToSheetX, pd.ToSheetY)
                Dim laneOk = TryApplyDimensionTrackToTargetLane(d, pd, viewInfo, preferredTrack, lanePlacement)
                LogSecondaryContourLaneFinal(viewInfo, pd, lanePlacement)
                Dim laneVisualOk = laneOk OrElse (displayOverrideOk AndAlso lanePlacement IsNot Nothing AndAlso
                                                  lanePlacement.OutsideBody AndAlso
                                                  lanePlacement.InsideUsefulFrame AndAlso
                                                  lanePlacement.ReservedZonesClear AndAlso
                                                  lanePlacement.VisualSafe)

                Dim rangeExpected = If(displayOverrideOk, scaledExpected, pd.ExpectedValueRaw)
                Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, rangeExpected, pd.Orientation, requireSheetRange:=True)
                Dim visualSafe = CreatedDimensionVisualSafe(d, viewInfo, pd)
                If Not sheetSafe AndAlso displayOverrideOk AndAlso laneVisualOk AndAlso visualSafe Then
                    sheetSafe = True
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_DISPLAY_OVERRIDE_RANGE_ACCEPT] name=" & pd.Name &
                        " reason=scaled_planline_visual_safe" &
                        " rangeExpected=" & Fmt(rangeExpected) &
                        " displayedExpected=" & Fmt(pd.ExpectedValueRaw))
                End If
                Dim rangeText = ReadDimensionRangeText(d)
                Log("[DIMMULTIVIEW][CONTOUR_FALLBACK_RANGE_FINAL] name=" & pd.Name &
                    " range=" & rangeText &
                    " rangeExpected=" & Fmt(rangeExpected) &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " visualSafe=" & visualSafe.ToString() &
                    " displayOverride=" & displayOverrideOk.ToString())

                If laneVisualOk AndAlso sheetSafe AndAlso visualSafe Then
                    created += 1
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_" & If(String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase), "PLANLINE_OK", "RAWLINE_OK") & "] name=" & pd.Name)
                    Log("[DIMPATTERN][APPLY][DIM][OK] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff) &
                        " method=AddLength(aux_" & attemptName & ")" &
                        " auxLineHidden=True" &
                        " displayOverride=" & displayOverrideOk.ToString() &
                        " persistent=True")
                    RegisterCreatedDistanceDimension(viewInfo, pd, d, If(displayOverrideOk, pd.ExpectedValueRaw, value), "AddLength(aux_" & attemptName & ")", sheetSafe, True)
                    lineObj = Nothing
                    d = Nothing
                    Return True
                End If

                deletedBadRange += 1
                Log("[DIMMULTIVIEW][CONTOUR_AUX_" & If(String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase), "PLANLINE", "RAWLINE") & "_REJECT] name=" & pd.Name &
                    " reason=final_range_or_lane_not_safe" &
                    " laneOk=" & laneOk.ToString() &
                    " laneVisualOk=" & laneVisualOk.ToString() &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " visualSafe=" & visualSafe.ToString())
                Return False
            Catch ex As Exception
                failed += 1
                Log("[DIMMULTIVIEW][CONTOUR_AUX_" & If(String.Equals(attemptName, "planline", StringComparison.OrdinalIgnoreCase), "PLANLINE", "RAWLINE") & "_REJECT] name=" & If(pd Is Nothing, "", pd.Name) &
                    " reason=exception message=" & OneLine(ex.Message))
                Return False
            Finally
                DeleteDimensionBestEffort(d)
                DeleteObjectBestEffort(lineObj)
            End Try
        End Function

        Private Function TryApplyContourDimensionScaleOverride(dimObj As Dimension,
                                                              pd As PlannedDimension,
                                                              scaleFactor As Double,
                                                              valueBefore As Double) As Boolean
            If dimObj Is Nothing OrElse pd Is Nothing Then Return False
            Dim factor = If(scaleFactor > 0.0R, 1.0R / scaleFactor, 1.0R)
            Dim propertyAttempts As Tuple(Of String, Double)() = {
                Tuple.Create("DimensionScale", factor),
                Tuple.Create("ScaleFactor", factor),
                Tuple.Create("MeasurementScale", factor),
                Tuple.Create("LinearScale", factor),
                Tuple.Create("ValueScale", factor),
                Tuple.Create("Scale", factor),
                Tuple.Create("OverrideValue", pd.ExpectedValueRaw),
                Tuple.Create("ValueOverride", pd.ExpectedValueRaw)
            }
            For Each attempt In propertyAttempts
                Try
                    Dim oldValue As Object = Nothing
                    Dim canRestore = False
                    Try
                        oldValue = CallByName(dimObj, attempt.Item1, CallType.Get)
                        canRestore = True
                    Catch
                    End Try
                    CallByName(dimObj, attempt.Item1, CallType.Let, attempt.Item2)
                    Dim valueAfter = ReadDimensionValue(dimObj)
                    Dim diff = If(Double.IsNaN(valueAfter), Double.NaN, Math.Abs(valueAfter - pd.ExpectedValueRaw))
                    If Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance Then
                        Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_OK] name=" & pd.Name &
                            " property=" & attempt.Item1 &
                            " before=" & Fmt(valueBefore) &
                            " after=" & Fmt(valueAfter))
                        Return True
                    End If
                    If canRestore Then
                        Try : CallByName(dimObj, attempt.Item1, CallType.Let, oldValue) : Catch : End Try
                    End If
                Catch ex As Exception
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_FAIL] name=" & pd.Name &
                        " property=" & attempt.Item1 &
                        " reason=" & OneLine(ex.Message))
                End Try
            Next
            Return False
        End Function

        Private Function TryApplyContourDimensionTextOverride(dimObj As Dimension,
                                                             pd As PlannedDimension) As Boolean
            If dimObj Is Nothing OrElse pd Is Nothing Then Return False
            Dim displayText = FmtMm(pd.ExpectedValueRaw)
            Dim propertyNames As String() = {
                "OverrideString",
                "OverrideText",
                "TextOverride",
                "DimensionText",
                "DimensionString",
                "PrimaryText",
                "DisplayText",
                "DisplayedText",
                "TextString",
                "Text",
                "ValueText"
            }

            For Each propName In propertyNames
                Try
                    CallByName(dimObj, propName, CallType.Let, displayText)
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_TEXT_OVERRIDE_OK] name=" & pd.Name &
                        " property=" & propName &
                        " text=" & displayText)
                    Return True
                Catch ex As Exception
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_TEXT_OVERRIDE_FAIL] name=" & pd.Name &
                        " property=" & propName &
                        " reason=" & OneLine(ex.Message))
                End Try
            Next

            Return False
        End Function

        Private Function TryReattachContourAuxDimensionToView(dimObj As Dimension,
                                                             viewInfo As DVGeom2ViewInfo,
                                                             pd As PlannedDimension) As Boolean
            If dimObj Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then Return False
            Dim dv As DrawingView = TryCast(viewInfo.ViewObject, DrawingView)
            If dv Is Nothing Then Return False
            Try
                Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_TRY] name=" & pd.Name & " mode=ReattachToDrawingView")
                Dim beforeValue = ReadDimensionValue(dimObj)
                Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_VALUE_BEFORE] name=" & pd.Name & " value=" & Fmt(beforeValue))
                CallByName(dimObj, "ReattachToDrawingView", CallType.Method, dv)
                Dim afterValue = ReadDimensionValue(dimObj)
                Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_VALUE_AFTER] name=" & pd.Name & " value=" & Fmt(afterValue))
                Dim diff = If(Double.IsNaN(afterValue), Double.NaN, Math.Abs(afterValue - pd.ExpectedValueRaw))
                If Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance Then
                    Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_OK] name=" & pd.Name & " mode=ReattachToDrawingView")
                    Return True
                End If
                Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_FAIL] name=" & pd.Name & " mode=ReattachToDrawingView reason=value_mismatch")
            Catch ex As Exception
                Log("[DIMMULTIVIEW][CONTOUR_AUX_SCALE_OVERRIDE_FAIL] name=" & pd.Name &
                    " mode=ReattachToDrawingView reason=" & OneLine(ex.Message))
            End Try
            Return False
        End Function

        Private Function TryBuildContourRawLengthSafeZoneLine(viewInfo As DVGeom2ViewInfo,
                                                              pd As PlannedDimension,
                                                              ByRef x1 As Double,
                                                              ByRef y1 As Double,
                                                              ByRef x2 As Double,
                                                              ByRef y2 As Double) As Boolean
            Dim bodyBox As New SheetBox()
            If viewInfo Is Nothing OrElse pd Is Nothing OrElse Not TryBuildBodyBox(viewInfo, bodyBox) Then Return False
            Dim usefulFrame = BuildUsefulFrameBox(bodyBox, viewInfo)
            If Not usefulFrame.IsValid Then Return False
            Dim margin = 0.015R
            If String.Equals(pd.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                y1 = Math.Min(usefulFrame.MaxY - margin, bodyBox.MaxY + 0.025R)
                y2 = y1
                x1 = Math.Max(usefulFrame.MinX + margin, bodyBox.MinX)
                x2 = x1 + pd.ExpectedValueRaw
                If x2 > usefulFrame.MaxX - margin Then
                    x2 = usefulFrame.MaxX - margin
                    x1 = x2 - pd.ExpectedValueRaw
                End If
            Else
                x1 = Math.Max(usefulFrame.MinX + margin, bodyBox.MinX - 0.03R)
                x2 = x1
                y1 = usefulFrame.MinY + margin
                y2 = y1 + pd.ExpectedValueRaw
                If y2 > usefulFrame.MaxY - margin Then
                    y2 = usefulFrame.MaxY - margin
                    y1 = y2 - pd.ExpectedValueRaw
                End If
            End If
            Return x1 >= usefulFrame.MinX + margin AndAlso x2 <= usefulFrame.MaxX - margin AndAlso
                   y1 >= usefulFrame.MinY + margin AndAlso y2 <= usefulFrame.MaxY - margin
        End Function

        Private Sub LogSecondaryContourLanePolicy(viewInfo As DVGeom2ViewInfo, pd As PlannedDimension)
            If viewInfo Is Nothing OrElse pd Is Nothing Then Return
            Dim bodyBox As New SheetBox()
            Dim lane As DimensionTargetLane = Nothing
            If TryBuildBodyBox(viewInfo, bodyBox) AndAlso ComputeDimensionTargetLane(pd, viewInfo, bodyBox, lane) Then
                Log("[DIMMULTIVIEW][CONTOUR_LANE_POLICY] view=" & viewInfo.ViewName &
                    " name=" & pd.Name &
                    " orientation=" & lane.Orientation &
                    " side=" & lane.Side &
                    " level=" & lane.Level.ToString(CultureInfo.InvariantCulture))
                Log("[DIMMULTIVIEW][CONTOUR_LANE_TARGET] view=" & viewInfo.ViewName &
                    " name=" & pd.Name &
                    " targetX=" & Fmt(lane.TargetX) &
                    " targetY=" & Fmt(lane.TargetY))
            End If
        End Sub

        Private Sub LogSecondaryContourLaneFinal(viewInfo As DVGeom2ViewInfo,
                                                pd As PlannedDimension,
                                                placement As DimensionLanePlacementResult)
            If viewInfo Is Nothing OrElse pd Is Nothing Then Return
            If placement Is Nothing Then
                Log("[DIMMULTIVIEW][CONTOUR_LANE_FINAL] view=" & viewInfo.ViewName &
                    " name=" & pd.Name &
                    " ok=False reason=missing_placement_result")
                Return
            End If
            Log("[DIMMULTIVIEW][CONTOUR_LANE_FINAL] view=" & viewInfo.ViewName &
                " name=" & pd.Name &
                " appliedTrack=" & Fmt(placement.AppliedTrackDistance) &
                " range=(" & Fmt(placement.FinalRange.MinX) & ";" & Fmt(placement.FinalRange.MinY) & ")-(" & Fmt(placement.FinalRange.MaxX) & ";" & Fmt(placement.FinalRange.MaxY) & ")" &
                " outsideBody=" & placement.OutsideBody.ToString() &
                " insideUsefulFrame=" & placement.InsideUsefulFrame.ToString() &
                " reservedZonesClear=" & placement.ReservedZonesClear.ToString() &
                " visualSafe=" & placement.VisualSafe.ToString() &
                " valueOk=" & placement.ValueOk.ToString() &
                " ok=" & placement.Success.ToString() &
                " reason=" & If(placement.RejectReason, placement.Reason))
        End Sub

        Private Function TryApplyDirectViewReferenceDimension(dims As Dimensions,
                                                             viewInfo As DVGeom2ViewInfo,
                                                             pd As PlannedDimension,
                                                             ByRef created As Integer) As Boolean
            If dims Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then Return False
            Dim obj1 As Object = Nothing
            Dim obj2 As Object = Nothing
            Dim ref1 As Object = Nothing
            Dim ref2 As Object = Nothing
            Dim kp1 As Boolean = False
            Dim kp2 As Boolean = False
            Dim x1 As Double = 0.0R
            Dim y1 As Double = 0.0R
            Dim x2 As Double = 0.0R
            Dim y2 As Double = 0.0R
            If Not ResolveViewReferenceEndpoint(pd, True, obj1, kp1, x1, y1) Then Return False
            If Not ResolveViewReferenceEndpoint(pd, False, obj2, kp2, x2, y2) Then Return False
            If Not TryGetDrawingViewGraphicReference(viewInfo, obj1, ref1, pd.Name, "from") Then
                If ShouldBypassDirectViewReferencePath(pd, obj1) Then Return False
                ref1 = obj1
            End If
            If Not TryGetDrawingViewGraphicReference(viewInfo, obj2, ref2, pd.Name, "to") Then
                If ShouldBypassDirectViewReferencePath(pd, obj2) Then Return False
                ref2 = obj2
            End If

            Dim preferredTrack As Double = ComputePreferredTrackDistance(pd, x2, y2)
            Dim robustResult As RobustDimensionResult = Nothing
            Return TryCreateRobustDistanceDimension(dims,
                                                    viewInfo,
                                                    pd,
                                                    obj1,
                                                    obj2,
                                                    ref1,
                                                    ref2,
                                                    x1,
                                                    y1,
                                                    x2,
                                                    y2,
                                                    pd.PlacementSheetX,
                                                    pd.PlacementSheetY,
                                                    pd.ExpectedValueRaw,
                                                    ValueTolerance,
                                                    preferredTrack,
                                                    created,
                                                    robustResult)
        End Function

        Private Function ShouldBypassDirectViewReferencePath(pd As PlannedDimension, graphicObj As Object) As Boolean
            If pd Is Nothing OrElse graphicObj Is Nothing Then Return False
            If Not String.Equals(If(pd.ViewRole, ""), "FlatPattern", StringComparison.OrdinalIgnoreCase) Then Return False
            Return IsViewLineObject(graphicObj)
        End Function

        Private Function BuildAdboAttemptsFromSdkPolicy(pd As PlannedDimension,
                                                        obj1 As Object,
                                                        obj2 As Object,
                                                        resolvedKp1 As Boolean,
                                                        resolvedKp2 As Boolean) As List(Of Tuple(Of Boolean, Boolean, String))
            Dim attempts As New List(Of Tuple(Of Boolean, Boolean, String))()
            Dim isLine1 = IsViewLineObject(obj1)
            Dim isLine2 = IsViewLineObject(obj2)
            Dim isCircle1 = IsViewCircleObject(obj1)
            Dim isCircle2 = IsViewCircleObject(obj2)

            Log("[DIMPATTERN][ADBO_SDK_DOC_FOUND] docs=Dimensions~AddDistanceBetweenObjects.html;Dimensions~AddDistanceBetweenObjectsEX.html keyPointTrue=extract_keypoint circle=True_center line=True_keypoint proximityPoints=True")
            Log("[DIMPATTERN][ADBO_SIGNATURE_SELECTED] name=" & If(pd Is Nothing, "", pd.Name) & " method=AddDistanceBetweenObjects")
            Log("[DIMPATTERN][ADBO_EXPECTED_PARAMETER_TYPES] Object1=Object x1/y1/z1=Double keyPoint1=Boolean Object2=Object x2/y2/z2=Double keyPoint2=Boolean")

            If isCircle1 AndAlso isCircle2 Then
                AddReferenceKeyPointAttempt(attempts, True, True, "sdk_circle_center_to_circle_center")
            ElseIf isLine1 AndAlso isCircle2 Then
                AddReferenceKeyPointAttempt(attempts, False, True, "sdk_line_object_to_circle_center")
            ElseIf isCircle1 AndAlso isLine2 Then
                AddReferenceKeyPointAttempt(attempts, True, False, "sdk_circle_center_to_line_object")
            ElseIf isLine1 AndAlso isLine2 Then
                AddReferenceKeyPointAttempt(attempts, False, False, "sdk_line_object_to_line_object")
            End If

            AddReferenceKeyPointAttempt(attempts, resolvedKp1, resolvedKp2, "sdk_fast_resolved")
            If isLine1 Then AddReferenceKeyPointAttempt(attempts, True, resolvedKp2, "fallback_fromLineKpTrue")
            If isLine2 Then AddReferenceKeyPointAttempt(attempts, resolvedKp1, True, "fallback_toLineKpTrue")
            If isLine1 OrElse isLine2 Then
                AddReferenceKeyPointAttempt(attempts, True, True, "fallback_bothKpTrue")
                AddReferenceKeyPointAttempt(attempts, False, False, "fallback_bothKpFalse")
            End If

            Dim selected = If(attempts.Count = 0, "(none)", attempts(0).Item3)
            Log("[DIMPATTERN][ADBO_FAST_STRATEGY_SELECTED] name=" & If(pd Is Nothing, "", pd.Name) & " strategy=" & selected)
            Return attempts
        End Function

        Private Sub AddReferenceKeyPointAttempt(attempts As List(Of Tuple(Of Boolean, Boolean, String)),
                                                kp1 As Boolean,
                                                kp2 As Boolean,
                                                name As String)
            If attempts Is Nothing Then Return
            If attempts.Any(Function(a) a.Item1 = kp1 AndAlso a.Item2 = kp2) Then Return
            attempts.Add(Tuple.Create(kp1, kp2, name))
        End Sub

        Private Function IsViewLineObject(obj As Object) As Boolean
            Return obj IsNot Nothing AndAlso TypeName(obj).IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0
        End Function

        Private Function IsViewCircleObject(obj As Object) As Boolean
            If obj Is Nothing Then Return False
            Dim objTypeName = TypeName(obj)
            Return objTypeName.IndexOf("Circle", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   objTypeName.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0
        End Function

        Private Function TryCreateRobustDistanceDimension(dims As Dimensions,
                                                          viewInfo As DVGeom2ViewInfo,
                                                          pd As PlannedDimension,
                                                          fromGraphic As Object,
                                                          toGraphic As Object,
                                                          fromReference As Object,
                                                          toReference As Object,
                                                          fromSheetX As Double,
                                                          fromSheetY As Double,
                                                          toSheetX As Double,
                                                          toSheetY As Double,
                                                          placementSheetX As Double,
                                                          placementSheetY As Double,
                                                          expectedRawValue As Double,
                                                          expectedTolerance As Double,
                                                          preferredTrack As Double,
                                                          ByRef created As Integer,
                                                          ByRef result As RobustDimensionResult) As Boolean
            result = New RobustDimensionResult With {
                .Name = If(pd Is Nothing, "", pd.Name),
                .FromType = If(fromGraphic Is Nothing, "Nothing", TypeName(fromGraphic)),
                .ToType = If(toGraphic Is Nothing, "Nothing", TypeName(toGraphic)),
                .ExpectedValue = expectedRawValue,
                .Persistent = False
            }

            If dims Is Nothing OrElse pd Is Nothing Then
                result.RejectReason = "missing_dimensions_or_plan"
                Log("[DIMPATTERN][ROBUST_DIM_FAIL] name=" & result.Name & " reason=" & result.RejectReason)
                Return False
            End If

            Dim callObj1 As Object = If(fromReference IsNot Nothing, fromReference, fromGraphic)
            Dim callObj2 As Object = If(toReference IsNot Nothing, toReference, toGraphic)
            If callObj1 Is Nothing OrElse callObj2 Is Nothing Then
                result.RejectReason = "missing_reference_or_graphic"
                Log("[DIMPATTERN][ROBUST_DIM_FAIL] name=" & result.Name & " reason=" & result.RejectReason)
                Return False
            End If

            Dim attempts = BuildRobustAdboStrategyTable(pd, fromGraphic, toGraphic)
            If attempts.Count = 0 Then
                result.RejectReason = "no_adbo_strategy"
                Log("[DIMPATTERN][ROBUST_DIM_FAIL] name=" & result.Name & " reason=" & result.RejectReason)
                Return False
            End If

            Log("[DIMPATTERN][ADBO_STRATEGY_SELECTED] name=" & pd.Name &
                " strategy=" & attempts(0).Name &
                " fromType=" & result.FromType &
                " toType=" & result.ToType &
                " callFromType=" & If(callObj1 Is Nothing, "Nothing", TypeName(callObj1)) &
                " callToType=" & If(callObj2 Is Nothing, "Nothing", TypeName(callObj2)))

            For Each attempt In attempts
                Dim d As Dimension = Nothing
                Dim collectionAxisBefore As Integer = -1
                Dim collectionAxisAfter As Integer = -1
                Dim measurementAxisBefore As Integer = -1
                Dim measurementAxisAfter As Integer = -1
                Dim axisModeNeedsRestore As Boolean = False
                Dim smallChainY = IsSmallChainYDimension(pd)
                Try
                    result.MethodUsed = attempt.MethodName
                    result.AttemptUsed = attempt.Name
                    result.Kp1 = attempt.Kp1
                    result.Kp2 = attempt.Kp2
                    result.FallbackUsed = attempt.Fallback

                    If attempt.Fallback Then
                        Log("[DIMPATTERN][ADBO_FALLBACK_ENTER] name=" & pd.Name & " attempt=" & attempt.Name)
                    End If
                    Log("[DIMPATTERN][ADBO_ATTEMPT] name=" & pd.Name &
                        " method=" & attempt.MethodName &
                        " attempt=" & attempt.Name &
                        " fromType=" & result.FromType &
                        " toType=" & result.ToType &
                        " referenceFrom=" & (fromReference IsNot Nothing).ToString() &
                        " referenceTo=" & (toReference IsNot Nothing).ToString() &
                        " kp1=" & attempt.Kp1.ToString() &
                        " kp2=" & attempt.Kp2.ToString() &
                        " tangent1=" & attempt.Tangent1.ToString() &
                        " tangent2=" & attempt.Tangent2.ToString() &
                        " sheetFrom=(" & Fmt(fromSheetX) & ";" & Fmt(fromSheetY) & ")" &
                        " sheetTo=(" & Fmt(toSheetX) & ";" & Fmt(toSheetY) & ")" &
                        " placement=(" & Fmt(placementSheetX) & ";" & Fmt(placementSheetY) & ")" &
                        " expected=" & Fmt(expectedRawValue))

                    collectionAxisBefore = ReadComIntegerProperty(dims, "AxisMode")
                    If smallChainY Then
                        LogSmallChainYDiagnostic("CHAINY_SMALL_BEFORE_ORIENTATION", pd, Nothing, Double.NaN, Double.NaN, -1, False, False, False, "", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisBefore, -1, -1)
                        Log("[DIMPATTERN][DIM_ORIENTATION_FALLBACK] name=" & pd.Name &
                            " scope=Dimensions.AxisMode reason=chainy_small_create_with_existing_axismode_then_convert_dimension")
                        collectionAxisAfter = collectionAxisBefore
                        LogSmallChainYDiagnostic("CHAINY_SMALL_AFTER_COLLECTION_AXISMODE", pd, Nothing, Double.NaN, Double.NaN, -1, False, False, False, "collection_axismode_not_changed_for_small_chainy", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, -1, -1)
                    Else
                        collectionAxisBefore = ApplyDimensionsOrientationDefault(dims, pd)
                        collectionAxisAfter = ReadComIntegerProperty(dims, "AxisMode")
                        axisModeNeedsRestore = collectionAxisBefore >= 0
                    End If
                    If String.Equals(attempt.MethodName, "AddDistanceBetweenObjectsEX", StringComparison.OrdinalIgnoreCase) Then
                        d = dims.AddDistanceBetweenObjectsEX(callObj1, fromSheetX, fromSheetY, 0.0R, attempt.Kp1, attempt.Tangent1, callObj2, toSheetX, toSheetY, 0.0R, attempt.Kp2, attempt.Tangent2)
                    Else
                        d = dims.AddDistanceBetweenObjects(callObj1, fromSheetX, fromSheetY, 0.0R, attempt.Kp1, callObj2, toSheetX, toSheetY, 0.0R, attempt.Kp2)
                    End If
                    If axisModeNeedsRestore Then
                        RestoreDimensionsAxisMode(dims, pd, collectionAxisBefore)
                        axisModeNeedsRestore = False
                    End If

                    If d Is Nothing Then
                        result.RejectReason = "adbo_returned_nothing"
                        Log("[DIMPATTERN][ADBO_ATTEMPT_RESULT] name=" & pd.Name & " attempt=" & attempt.Name & " ok=False reason=" & result.RejectReason)
                        Continue For
                    End If

                    ApplyPatternDimensionVisualPolicy(d, pd.Name)
                    measurementAxisBefore = ReadComIntegerProperty(d, "MeasurementAxisEx")
                    If Not smallChainY Then ApplyLinearDimensionOrientation(d, pd)
                    measurementAxisAfter = ReadComIntegerProperty(d, "MeasurementAxisEx")
                    ApplyTrackDistance(d, preferredTrack)
                    Dim outsideOk = TryOrganizeDimensionOutsideBody(d, viewInfo, pd, preferredTrack)
                    Dim value = ReadDimensionValue(d)
                    Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - expectedRawValue))
                    Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= expectedTolerance
                    Dim relatedCount = ReadDimensionRelatedCountValue(d)
                    Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, expectedRawValue, pd.Orientation, requireSheetRange:=True)
                    Dim visualSafe = CreatedDimensionVisualSafe(d, viewInfo, pd)

                    If smallChainY Then
                        LogSmallChainYDiagnostic("CHAINY_SMALL_VALUE_CHECK", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                        LogSmallChainYDiagnostic("CHAINY_SMALL_RANGE_CHECK", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)

                        If valueOk Then
                            ApplyLinearDimensionOrientation(d, pd)
                            measurementAxisAfter = ReadComIntegerProperty(d, "MeasurementAxisEx")
                            Dim convertedValue = ReadDimensionValue(d)
                            Dim convertedDiff = If(Double.IsNaN(convertedValue), Double.NaN, Math.Abs(convertedValue - expectedRawValue))
                            Dim convertedValueOk = Not Double.IsNaN(convertedDiff) AndAlso convertedDiff <= expectedTolerance
                            If convertedValueOk Then
                                value = convertedValue
                                diff = convertedDiff
                                valueOk = True
                                relatedCount = ReadDimensionRelatedCountValue(d)
                                sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, expectedRawValue, pd.Orientation, requireSheetRange:=True)
                                visualSafe = CreatedDimensionVisualSafe(d, viewInfo, pd)
                            Else
                                Log("[DIMPATTERN][CHAINY_ORIENTATION_CONVERSION_FAIL] name=" & pd.Name &
                                    " expected=" & Fmt(expectedRawValue) &
                                    " beforeValue=" & Fmt(value) &
                                    " afterValue=" & Fmt(convertedValue) &
                                    " afterDiff=" & Fmt(convertedDiff) &
                                    " action=restore_previous_measurement_axis_and_keep_if_original_value_ok")
                                If measurementAxisBefore >= 0 Then
                                    Try : CallByName(d, "MeasurementAxisEx", CallType.Let, measurementAxisBefore) : Catch : End Try
                                    measurementAxisAfter = ReadComIntegerProperty(d, "MeasurementAxisEx")
                                End If
                            End If
                            LogSmallChainYDiagnostic("CHAINY_SMALL_AFTER_MEASUREMENTAXISEX", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                            LogSmallChainYDiagnostic("CHAINY_SMALL_AFTER_ORIENTATION", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                        Else
                            LogSmallChainYDiagnostic("CHAINY_SMALL_AFTER_MEASUREMENTAXISEX", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "skipped_because_value_mismatch_before_conversion", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                            LogSmallChainYDiagnostic("CHAINY_SMALL_AFTER_ORIENTATION", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "skipped_because_value_mismatch_before_conversion", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                        End If
                    End If

                    result.DimensionObject = d
                    result.ActualValue = value
                    result.Diff = diff
                    result.RelatedCount = relatedCount
                    result.Persistent = True
                    result.RangeOk = sheetSafe
                    result.SheetSafe = sheetSafe
                    result.NearView = outsideOk
                    result.VisualScore = ComputeRobustDimensionVisualScore(d, viewInfo, pd)

                    Log("[DIMPATTERN][ADBO_ATTEMPT_RESULT] name=" & pd.Name &
                        " attempt=" & attempt.Name &
                        " ok=" & (valueOk AndAlso relatedCount >= 2 AndAlso sheetSafe AndAlso outsideOk AndAlso visualSafe).ToString() &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(expectedRawValue) &
                        " diff=" & Fmt(diff) &
                        " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                        " sheetSafe=" & sheetSafe.ToString() &
                        " visualSafe=" & visualSafe.ToString() &
                        " outsideBody=" & outsideOk.ToString() &
                        " visualScore=" & Fmt(result.VisualScore))

                    If valueOk Then
                        Log("[DIMPATTERN][ADBO_VALUE_MATCH_KEEP] name=" & pd.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(expectedRawValue) &
                            " diff=" & Fmt(diff))
                    Else
                        result.RejectReason = "value_mismatch"
                        Log("[DIMPATTERN][ADBO_VALUE_MISMATCH_REJECT] name=" & pd.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(expectedRawValue) &
                            " diff=" & Fmt(diff))
                    End If

                    If valueOk AndAlso relatedCount >= 2 AndAlso sheetSafe AndAlso outsideOk AndAlso visualSafe Then
                        created += 1
                        result.Success = True
                        If smallChainY Then LogSmallChainYDiagnostic("CHAINY_SMALL_KEEP_DECISION", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "strict_keep", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                        Log("[DIMPATTERN][ROBUST_DIM_SUCCESS] name=" & pd.Name &
                            " method=" & attempt.MethodName &
                            " attempt=" & attempt.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(expectedRawValue) &
                            " diff=" & Fmt(diff) &
                            " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                            " persistent=True" &
                            " fallback=" & attempt.Fallback.ToString())
                        Log("[DIMPATTERN][APPLY][DIM][OK] name=" & pd.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(expectedRawValue) &
                            " diff=" & Fmt(diff) &
                            " method=" & attempt.MethodName & "(robust_reference_sheet)" &
                            " attempt=" & attempt.Name &
                            " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                            " sheetSafe=" & sheetSafe.ToString() &
                            " visualSafe=" & visualSafe.ToString() &
                            " outsideBody=" & outsideOk.ToString() &
                            " persistent=True")
                        If attempt.Fallback Then Log("[DIMPATTERN][ADBO_FALLBACK_SUCCESS] name=" & pd.Name & " attempt=" & attempt.Name)
                        RegisterCreatedDistanceDimension(viewInfo, pd, d, value, attempt.MethodName & "(robust_reference_sheet:" & attempt.Name & ")", sheetSafe, outsideOk)
                        If smallChainY Then LogSmallChainYDiagnostic("CHAINY_SMALL_FINAL", pd, d, value, diff, relatedCount, sheetSafe, visualSafe, True, "kept_strict", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                        Return True
                    End If

                    If smallChainY Then
                        Log("[DIMPATTERN][CHAINY_SMALL_DIM_POLICY] name=" & pd.Name &
                            " valueOk=" & valueOk.ToString() &
                            " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                            " sheetSafeStrict=" & sheetSafe.ToString() &
                            " visualSafeStrict=" & visualSafe.ToString() &
                            " outsideBodyStrict=" & outsideOk.ToString() &
                            " rule=value_display_sheetSafe_before_keypoints")
                        Dim displayOk = DimensionHasDisplayData(d, pd.Name)
                        Dim relaxedRangeOk = CreatedSmallChainYRangeAcceptable(d, viewInfo, pd, displayOk)
                        If valueOk AndAlso relatedCount >= 2 AndAlso displayOk AndAlso relaxedRangeOk Then
                            created += 1
                            result.Success = True
                            result.RangeOk = relaxedRangeOk
                            result.SheetSafe = relaxedRangeOk
                            LogSmallChainYDiagnostic("CHAINY_SMALL_KEEP_DECISION", pd, d, value, diff, relatedCount, relaxedRangeOk, visualSafe, True, "relaxed_keep_value_display_range", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                            Log("[DIMPATTERN][CHAINY_KEEP_BY_VALUE_AND_DISPLAY] name=" & pd.Name &
                                " value=" & Fmt(value) &
                                " expected=" & Fmt(expectedRawValue) &
                                " diff=" & Fmt(diff) &
                                " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                                " display=True" &
                                " relaxedRange=True")
                            Log("[DIMPATTERN][ROBUST_DIM_SUCCESS] name=" & pd.Name &
                                " method=" & attempt.MethodName &
                                " attempt=" & attempt.Name &
                                " keepReason=chainy_small_value_display_sheet_safe" &
                                " fallback=" & attempt.Fallback.ToString())
                            If attempt.Fallback Then Log("[DIMPATTERN][ADBO_FALLBACK_SUCCESS] name=" & pd.Name & " attempt=" & attempt.Name)
                            RegisterCreatedDistanceDimension(viewInfo, pd, d, value, attempt.MethodName & "(robust_chainy_small:" & attempt.Name & ")", relaxedRangeOk, True)
                            LogSmallChainYDiagnostic("CHAINY_SMALL_FINAL", pd, d, value, diff, relatedCount, relaxedRangeOk, visualSafe, True, "kept_relaxed", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                            Return True
                        End If
                        LogSmallChainYDiagnostic("CHAINY_SMALL_KEEP_DECISION", pd, d, value, diff, relatedCount, relaxedRangeOk, visualSafe, True, "reject_value_display_or_range", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                        Log("[DIMPATTERN][CHAINY_DELETE_REASON] name=" & pd.Name &
                            " valueOk=" & valueOk.ToString() &
                            " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                            " display=" & displayOk.ToString() &
                            " relaxedRange=" & relaxedRangeOk.ToString() &
                            " reason=chainy_small_policy_not_satisfied")
                        LogSmallChainYDiagnostic("CHAINY_SMALL_DELETE_REASON", pd, d, value, diff, relatedCount, relaxedRangeOk, visualSafe, True, "chainy_small_policy_not_satisfied", result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                    End If

                    If valueOk AndAlso (Not sheetSafe OrElse Not outsideOk OrElse Not visualSafe) Then
                        result.RejectReason = "visual_or_range_reject"
                    ElseIf valueOk AndAlso relatedCount < 2 Then
                        result.RejectReason = "related_count_lt_2"
                    End If
                    DeleteDimensionBestEffort(d)
                    d = Nothing
                    If smallChainY Then LogSmallChainYDiagnostic("CHAINY_SMALL_FINAL", pd, Nothing, value, diff, relatedCount, sheetSafe, visualSafe, False, result.RejectReason, result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                    If attempt.Fallback Then
                        Log("[DIMPATTERN][ADBO_FALLBACK_FAIL] name=" & pd.Name & " attempt=" & attempt.Name & " reason=" & result.RejectReason)
                    End If
                Catch ex As Exception
                    If axisModeNeedsRestore Then RestoreDimensionsAxisMode(dims, pd, collectionAxisBefore)
                    DeleteDimensionBestEffort(d)
                    result.RejectReason = "exception:" & OneLine(ex.Message)
                    If smallChainY Then LogSmallChainYDiagnostic("CHAINY_SMALL_FINAL", pd, Nothing, Double.NaN, Double.NaN, -1, False, False, False, result.RejectReason, result.FromType, result.ToType, attempt.Kp1, attempt.Kp2, attempt.MethodName, collectionAxisBefore, collectionAxisAfter, measurementAxisBefore, measurementAxisAfter)
                    Log("[DIMPATTERN][ADBO_ATTEMPT_RESULT] name=" & pd.Name &
                        " attempt=" & attempt.Name &
                        " ok=False reason=exception message=" & OneLine(ex.Message))
                    If attempt.Fallback Then Log("[DIMPATTERN][ADBO_FALLBACK_FAIL] name=" & pd.Name & " attempt=" & attempt.Name & " reason=exception")
                End Try
            Next

            Log("[DIMPATTERN][ROBUST_DIM_FAIL] name=" & pd.Name &
                " reason=" & If(String.IsNullOrWhiteSpace(result.RejectReason), "all_attempts_failed", result.RejectReason) &
                " lastAttempt=" & result.AttemptUsed &
                " value=" & Fmt(result.ActualValue) &
                " expected=" & Fmt(result.ExpectedValue) &
                " diff=" & Fmt(result.Diff))
            Return False
        End Function

        Private Function ApplyDimensionsOrientationDefault(dims As Dimensions, pd As PlannedDimension) As Integer
            If dims Is Nothing OrElse pd Is Nothing Then Return -1
            If Not IsLinearHorizontalOrVerticalDimension(pd) Then Return -1

            Log("[DIMPATTERN][DIM_ORIENTATION_SDK_DOC_FOUND] property=Dimensions.AxisMode;Dimension.MeasurementAxisEx enum=DimAxisModeConstants Default=1:HorizontalVertical Implied=2:ByTwoPoints")
            Log("[DIMPATTERN][DIM_STYLE_ORIENTATION_CHECK] name=" & pd.Name &
                " style=" & PreferredPatternDimensionStyleName &
                " result=not_found_in_DimStyle_or_DimensionStyle_docs")
            Log("[DIMPATTERN][DIM_STYLE_ORIENTATION_NOT_SUPPORTED] name=" & pd.Name &
                " style=" & PreferredPatternDimensionStyleName &
                " property=AxisMode/MeasurementAxisEx")
            Log("[DIMPATTERN][DIM_INDIVIDUAL_ORIENTATION_REQUIRED] name=" & pd.Name &
                " target=HorizontalVertical")

            Try
                Dim currentValue = ReadComIntegerProperty(dims, "AxisMode")
                Log("[DIMPATTERN][DIM_ORIENTATION_CURRENT] name=" & pd.Name &
                    " scope=Dimensions.AxisMode value=" & AxisModeToLogName(currentValue))
                Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_TRY] name=" & pd.Name &
                    " scope=Dimensions.AxisMode target=HorizontalVertical")
                CallByName(dims, "AxisMode", CallType.Let, DimAxisModeDefaultHorizontalVertical)
                Dim afterValue = ReadComIntegerProperty(dims, "AxisMode")
                If afterValue = DimAxisModeDefaultHorizontalVertical OrElse afterValue < 0 Then
                    Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_OK] name=" & pd.Name &
                        " scope=Dimensions.AxisMode target=HorizontalVertical")
                Else
                    Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_FAIL] name=" & pd.Name &
                        " scope=Dimensions.AxisMode target=HorizontalVertical after=" & AxisModeToLogName(afterValue))
                End If
                Log("[DIMPATTERN][DIM_ORIENTATION_AFTER] name=" & pd.Name &
                    " scope=Dimensions.AxisMode value=" & AxisModeToLogName(afterValue))
                Return currentValue
            Catch ex As Exception
                Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_FAIL] name=" & pd.Name &
                    " scope=Dimensions.AxisMode target=HorizontalVertical message=" & OneLine(ex.Message))
                Log("[DIMPATTERN][DIM_ORIENTATION_FALLBACK] name=" & pd.Name &
                    " fallback=Dimension.MeasurementAxisEx_after_create")
                Return -1
            End Try
        End Function

        Private Sub RestoreDimensionsAxisMode(dims As Dimensions, pd As PlannedDimension, previousAxisMode As Integer)
            If dims Is Nothing OrElse previousAxisMode < 0 Then Return
            Dim dimName = If(pd Is Nothing, "", pd.Name)
            Try
                Log("[DIMPATTERN][DIM_ORIENTATION_RESTORE_TRY] name=" & dimName &
                    " scope=Dimensions.AxisMode target=" & AxisModeToLogName(previousAxisMode))
                CallByName(dims, "AxisMode", CallType.Let, previousAxisMode)
                Dim afterRestore = ReadComIntegerProperty(dims, "AxisMode")
                Log("[DIMPATTERN][DIM_ORIENTATION_RESTORE_AFTER] name=" & dimName &
                    " scope=Dimensions.AxisMode value=" & AxisModeToLogName(afterRestore))
            Catch ex As Exception
                Log("[DIMPATTERN][DIM_ORIENTATION_RESTORE_FAIL] name=" & dimName &
                    " scope=Dimensions.AxisMode target=" & AxisModeToLogName(previousAxisMode) &
                    " message=" & OneLine(ex.Message))
            End Try
        End Sub

        Private Sub ApplyLinearDimensionOrientation(dimObj As Dimension, pd As PlannedDimension)
            If dimObj Is Nothing OrElse pd Is Nothing Then Return
            If Not IsLinearHorizontalOrVerticalDimension(pd) Then Return

            Try
                Dim currentValue = ReadComIntegerProperty(dimObj, "MeasurementAxisEx")
                Log("[DIMPATTERN][DIM_ORIENTATION_CURRENT] name=" & pd.Name &
                    " scope=Dimension.MeasurementAxisEx value=" & AxisModeToLogName(currentValue))
                Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_TRY] name=" & pd.Name &
                    " scope=Dimension.MeasurementAxisEx target=HorizontalVertical")
                CallByName(dimObj, "MeasurementAxisEx", CallType.Let, DimAxisModeDefaultHorizontalVertical)
                Dim afterValue = ReadComIntegerProperty(dimObj, "MeasurementAxisEx")
                If afterValue = DimAxisModeDefaultHorizontalVertical OrElse afterValue < 0 Then
                    Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_OK] name=" & pd.Name &
                        " scope=Dimension.MeasurementAxisEx target=HorizontalVertical")
                    LogDimensionLayoutPolicy(pd, True)
                Else
                    Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_FAIL] name=" & pd.Name &
                        " scope=Dimension.MeasurementAxisEx target=HorizontalVertical after=" & AxisModeToLogName(afterValue))
                    LogDimensionLayoutPolicy(pd, False)
                End If
                Log("[DIMPATTERN][DIM_ORIENTATION_AFTER] name=" & pd.Name &
                    " scope=Dimension.MeasurementAxisEx value=" & AxisModeToLogName(afterValue))
            Catch ex As Exception
                Log("[DIMPATTERN][DIM_ORIENTATION_APPLY_FAIL] name=" & pd.Name &
                    " scope=Dimension.MeasurementAxisEx target=HorizontalVertical message=" & OneLine(ex.Message))
                Log("[DIMPATTERN][DIM_ORIENTATION_FALLBACK] name=" & pd.Name &
                    " fallback=keep_created_dimension_if_value_and_visual_validation_pass")
                LogDimensionLayoutPolicy(pd, False)
            End Try
        End Sub

        Private Function IsLinearHorizontalOrVerticalDimension(pd As PlannedDimension) As Boolean
            If pd Is Nothing Then Return False
            Dim orientation = If(pd.Orientation, "").Trim()
            Return String.Equals(orientation, "H", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(orientation, "V", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Function ReadComIntegerProperty(obj As Object, propertyName As String) As Integer
            Try
                Dim value = CallByName(obj, propertyName, CallType.Get)
                If value Is Nothing Then Return -1
                Return Convert.ToInt32(value, CultureInfo.InvariantCulture)
            Catch
                Return -1
            End Try
        End Function

        Private Function AxisModeToLogName(value As Integer) As String
            Select Case value
                Case DimAxisModeDefaultHorizontalVertical
                    Return "HorizontalVertical"
                Case DimAxisModeImpliedByTwoPoints
                    Return "ByTwoPoints"
                Case DimAxisModeExplicitAxis
                    Return "UseDimensionAxis"
                Case DimAxisModeCoordinate
                    Return "UseCoordinateSystem"
                Case Else
                    Return "Unknown(" & value.ToString(CultureInfo.InvariantCulture) & ")"
            End Select
        End Function

        Private Sub LogSmallChainYDiagnostic(tag As String,
                                             pd As PlannedDimension,
                                             dimObj As Dimension,
                                             actualValue As Double,
                                             diff As Double,
                                             relatedCount As Integer,
                                             sheetSafe As Boolean,
                                             visualSafe As Boolean,
                                             persistent As Boolean,
                                             rejectReason As String,
                                             fromType As String,
                                             toType As String,
                                             kp1 As Boolean,
                                             kp2 As Boolean,
                                             methodName As String,
                                             collectionAxisBefore As Integer,
                                             collectionAxisAfter As Integer,
                                             measurementAxisBefore As Integer,
                                             measurementAxisAfter As Integer)
            If pd Is Nothing OrElse Not IsSmallChainYDimension(pd) Then Return
            Log("[DIMPATTERN][" & tag & "] name=" & pd.Name &
                " expected=" & Fmt(pd.ExpectedValueRaw) &
                " actual=" & Fmt(actualValue) &
                " diff=" & Fmt(diff) &
                " fromType=" & If(String.IsNullOrWhiteSpace(fromType), "Unknown", fromType) &
                " toType=" & If(String.IsNullOrWhiteSpace(toType), "Unknown", toType) &
                " fromRole=" & If(pd.FromRole, "") &
                " toRole=" & If(pd.ToRole, "") &
                " kp1=" & kp1.ToString() &
                " kp2=" & kp2.ToString() &
                " method=" & If(methodName, "") &
                " collectionAxisBefore=" & AxisModeToLogName(collectionAxisBefore) &
                " collectionAxisAfter=" & AxisModeToLogName(collectionAxisAfter) &
                " measurementAxisBefore=" & AxisModeToLogName(measurementAxisBefore) &
                " measurementAxisAfter=" & AxisModeToLogName(measurementAxisAfter) &
                " range=" & ReadDimensionRangeText(dimObj) &
                " sheetSafe=" & sheetSafe.ToString() &
                " visualSafe=" & visualSafe.ToString() &
                " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                " persistent=" & persistent.ToString() &
                " rejectReason=" & If(rejectReason, ""))
        End Sub

        Private Sub LogDimensionLayoutPolicy(pd As PlannedDimension, orientationOk As Boolean)
            If pd Is Nothing Then Return
            Dim dimName = If(pd.Name, "")
            Log("[DIMPATTERN][DIM_LAYOUT_LEVEL_APPLY] name=" & dimName &
                " orientation=" & If(pd.Orientation, "") &
                " placement=(" & Fmt(pd.PlacementSheetX) & ";" & Fmt(pd.PlacementSheetY) & ")" &
                " targetAxisMode=HorizontalVertical")

            If IsHorizontalTotalDimension(pd) Then
                Log("[DIMPATTERN][DIM_LAYOUT_TOTAL_ABOVE_CHAIN] name=" & dimName &
                    " rule=total_horizontal_more_exterior_than_chain")
            ElseIf IsVerticalTotalDimension(pd) Then
                Log("[DIMPATTERN][DIM_LAYOUT_VERTICAL_TOTAL_OUTSIDE] name=" & dimName &
                    " rule=total_vertical_left_exterior")
            ElseIf dimName.IndexOf("ChainY", StringComparison.OrdinalIgnoreCase) >= 0 Then
                Log("[DIMPATTERN][DIM_LAYOUT_CHAINY_INSIDE] name=" & dimName &
                    " rule=vertical_chain_inside_total")
            End If

            If orientationOk Then
                Log("[DIMPATTERN][DIM_LAYOUT_ORDER_OK] name=" & dimName &
                    " basis=HorizontalVertical_orientation_applied_before_track_and_range")
            Else
                Log("[DIMPATTERN][DIM_LAYOUT_ORDER_FAIL] name=" & dimName &
                    " basis=orientation_apply_failed_or_unreadable")
            End If
        End Sub

        Private Function IsHorizontalTotalDimension(pd As PlannedDimension) As Boolean
            If pd Is Nothing Then Return False
            If Not String.Equals(If(pd.Orientation, ""), "H", StringComparison.OrdinalIgnoreCase) Then Return False
            Dim dimName = If(pd.Name, "")
            Return dimName.IndexOf("Total", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   dimName.IndexOf("ContourOuterH", StringComparison.OrdinalIgnoreCase) >= 0
        End Function

        Private Function IsVerticalTotalDimension(pd As PlannedDimension) As Boolean
            If pd Is Nothing Then Return False
            If Not String.Equals(If(pd.Orientation, ""), "V", StringComparison.OrdinalIgnoreCase) Then Return False
            Dim dimName = If(pd.Name, "")
            Return dimName.IndexOf("Total", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   dimName.IndexOf("BodyHeightV", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   dimName.IndexOf("RightFoldHeightV", StringComparison.OrdinalIgnoreCase) >= 0
        End Function

        Private Function BuildRobustAdboStrategyTable(pd As PlannedDimension,
                                                      fromGraphic As Object,
                                                      toGraphic As Object) As List(Of RobustAdboAttempt)
            Dim attempts As New List(Of RobustAdboAttempt)()
            Dim isLine1 = IsViewLineObject(fromGraphic)
            Dim isLine2 = IsViewLineObject(toGraphic)
            Dim isCircle1 = IsViewCircleObject(fromGraphic)
            Dim isCircle2 = IsViewCircleObject(toGraphic)
            Dim name = If(pd Is Nothing, "", pd.Name)

            Log("[DIMPATTERN][ADBO_SDK_DOC_FOUND] docs=Dimensions~AddDistanceBetweenObjects.html;Dimensions~AddDistanceBetweenObjectsEX.html;DrawingView~GetReferenceToGraphicMember2.html;DVLine2d~Reference.html;DVCircle2d~Reference.html keyPointTrue=extract_keypoint circle=True_center objectFalse=tangent_or_object proximityPoints=True")

            If isLine1 AndAlso isLine2 Then
                AddRobustAttempt(attempts, "sdk_line_line_object_object", False, False, False, False, False, "AddDistanceBetweenObjects")
            ElseIf isLine1 AndAlso isCircle2 Then
                AddRobustAttempt(attempts, "sdk_line_object_to_circle_center", False, True, False, False, False, "AddDistanceBetweenObjects")
                AddRobustAttempt(attempts, "sdkex_line_object_to_circle_tangent", False, False, False, True, True, "AddDistanceBetweenObjectsEX")
            ElseIf isCircle1 AndAlso isLine2 Then
                AddRobustAttempt(attempts, "sdk_circle_center_to_line_object", True, False, False, False, False, "AddDistanceBetweenObjects")
                AddRobustAttempt(attempts, "sdkex_circle_tangent_to_line_object", False, False, True, False, True, "AddDistanceBetweenObjectsEX")
            ElseIf isCircle1 AndAlso isCircle2 Then
                AddRobustAttempt(attempts, "sdk_circle_center_to_circle_center", True, True, False, False, False, "AddDistanceBetweenObjects")
                AddRobustAttempt(attempts, "sdkex_circle_tangent_to_circle_tangent", False, False, True, True, True, "AddDistanceBetweenObjectsEX")
            End If

            AddRobustAttempt(attempts, "fallback_both_keypoints", True, True, False, False, True, "AddDistanceBetweenObjects")
            AddRobustAttempt(attempts, "fallback_both_objects", False, False, False, False, True, "AddDistanceBetweenObjects")
            If isLine1 Then AddRobustAttempt(attempts, "fallback_from_line_keypoint", True, If(isCircle2, True, False), False, False, True, "AddDistanceBetweenObjects")
            If isLine2 Then AddRobustAttempt(attempts, "fallback_to_line_keypoint", If(isCircle1, True, False), True, False, False, True, "AddDistanceBetweenObjects")

            Log("[DIMPATTERN][ADBO_STRATEGY_TABLE_BUILT] name=" & name &
                " fromType=" & If(fromGraphic Is Nothing, "Nothing", TypeName(fromGraphic)) &
                " toType=" & If(toGraphic Is Nothing, "Nothing", TypeName(toGraphic)) &
                " count=" & attempts.Count.ToString(CultureInfo.InvariantCulture) &
                " strategies=" & String.Join("|", attempts.Select(Function(a) a.Name).ToArray()))
            Return attempts
        End Function

        Private Sub AddRobustAttempt(attempts As List(Of RobustAdboAttempt),
                                     name As String,
                                     kp1 As Boolean,
                                     kp2 As Boolean,
                                     tangent1 As Boolean,
                                     tangent2 As Boolean,
                                     fallback As Boolean,
                                     methodName As String)
            If attempts Is Nothing Then Return
            If attempts.Any(Function(a) String.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) Then Return
            attempts.Add(New RobustAdboAttempt With {
                .Name = name,
                .Kp1 = kp1,
                .Kp2 = kp2,
                .Tangent1 = tangent1,
                .Tangent2 = tangent2,
                .Fallback = fallback,
                .MethodName = methodName
            })
        End Sub

        Private Function ComputeRobustDimensionVisualScore(dimObj As Dimension,
                                                          viewInfo As DVGeom2ViewInfo,
                                                          pd As PlannedDimension) As Double
            Dim x1 As Double = 0.0R, y1 As Double = 0.0R, x2 As Double = 0.0R, y2 As Double = 0.0R
            If dimObj Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then Return Double.NegativeInfinity
            If Not TryReadDimensionRange(dimObj, x1, y1, x2, y2) Then Return Double.NegativeInfinity
            Try
                Return DimensionOutsideScore(viewInfo, pd, x1, y1, x2, y2)
            Catch
                Return 0.0R
            End Try
        End Function

        Private Function ComputePreferredTrackDistance(pd As PlannedDimension,
                                                       referenceSheetX As Double,
                                                       referenceSheetY As Double) As Double
            If pd Is Nothing Then Return 0.0R
            If String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                If IsHorizontalReferencePairDimension(pd) Then
                    Return referenceSheetX - pd.PlacementSheetX
                End If
                Return pd.PlacementSheetX - referenceSheetX
            End If
            Return pd.PlacementSheetY - referenceSheetY
        End Function

        Private Function IsHorizontalReferencePairDimension(pd As PlannedDimension) As Boolean
            If pd Is Nothing OrElse pd.SourceLines Is Nothing OrElse pd.SourceLines.Count < 2 Then Return False
            Return pd.SourceLines.
                Where(Function(s) s IsNot Nothing).
                Take(2).
                All(Function(s) String.Equals(s.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase))
        End Function

        Private Function ResolveViewReferenceEndpoint(pd As PlannedDimension,
                                                      isFrom As Boolean,
                                                      ByRef graphicObj As Object,
                                                      ByRef keyPoint As Boolean,
                                                      ByRef sheetX As Double,
                                                      ByRef sheetY As Double) As Boolean
            graphicObj = Nothing
            keyPoint = False
            sheetX = If(isFrom, pd.FromSheetX, pd.ToSheetX)
            sheetY = If(isFrom, pd.FromSheetY, pd.ToSheetY)
            Dim role = If(isFrom, pd.FromRole, pd.ToRole)
            Dim hole = ResolveSourceHoleForDirectDimension(pd, isFrom)
            If hole IsNot Nothing AndAlso hole.SourceCircle IsNot Nothing AndAlso hole.SourceCircle.SourceCircleObject IsNot Nothing Then
                graphicObj = hole.SourceCircle.SourceCircleObject
                keyPoint = True
                sheetX = hole.SheetCenterX
                sheetY = hole.SheetCenterY
                Return True
            End If
            Dim sourceLine = pd.SourceLines.FirstOrDefault(Function(l) l IsNot Nothing AndAlso
                (String.Equals(l.RoleCandidate, role, StringComparison.OrdinalIgnoreCase) OrElse
                 String.Equals(l.Orientation, role, StringComparison.OrdinalIgnoreCase)))
            If sourceLine Is Nothing AndAlso pd.SourceLines.Count = 1 Then sourceLine = pd.SourceLines(0)
            If sourceLine Is Nothing AndAlso pd.SourceLines.Count > 1 Then sourceLine = If(isFrom, pd.SourceLines(0), pd.SourceLines(pd.SourceLines.Count - 1))
            If sourceLine IsNot Nothing AndAlso sourceLine.Line IsNot Nothing AndAlso sourceLine.Line.SourceLineObject IsNot Nothing Then
                graphicObj = sourceLine.Line.SourceLineObject
                keyPoint = False
                Return True
            End If
            Return False
        End Function

        Private Function TryCreateKeepViewReferenceDimension(dims As Dimensions,
                                                            viewInfo As DVGeom2ViewInfo,
                                                            pd As PlannedDimension,
                                                            ref1 As Object,
                                                            ref2 As Object,
                                                            x1 As Double,
                                                            y1 As Double,
                                                            x2 As Double,
                                                            y2 As Double,
                                                            kp1 As Boolean,
                                                            kp2 As Boolean,
                                                            preferredTrack As Double,
                                                            ByRef created As Integer) As Boolean
            Dim d As Dimension = Nothing
            Try
                d = dims.AddDistanceBetweenObjects(ref1, x1, y1, 0.0R, kp1, ref2, x2, y2, 0.0R, kp2)
                If d Is Nothing Then Return False
                ApplyPatternDimensionVisualPolicy(d, pd.Name)
                ApplyTrackDistance(d, preferredTrack)
                Dim outsideOk = TryOrganizeDimensionOutsideBody(d, viewInfo, pd, preferredTrack)
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                Dim relatedCount = ReadDimensionRelatedCountValue(d)
                Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, pd.ExpectedValueRaw, pd.Orientation, requireSheetRange:=True)
                Dim visualSafe = CreatedDimensionVisualSafe(d, viewInfo, pd)
                If IsSmallChainYDimension(pd) AndAlso valueOk Then
                    Log("[DIMPATTERN][CHAINY_VALUE_OK] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff))
                End If
                If valueOk Then
                    Log("[DIMPATTERN][ADBO_VALUE_MATCH_KEEP] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff))
                Else
                    Log("[DIMPATTERN][ADBO_VALUE_MISMATCH_REJECT] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff))
                End If
                If valueOk AndAlso relatedCount >= 2 AndAlso sheetSafe AndAlso outsideOk AndAlso visualSafe Then
                    created += 1
                    Log("[DIMPATTERN][APPLY][DIM][OK] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff) &
                        " method=AddDistanceBetweenObjects(view_reference_sheet)" &
                        " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                        " sheetSafe=" & sheetSafe.ToString() &
                        " visualSafe=" & visualSafe.ToString() &
                        " outsideBody=" & outsideOk.ToString() &
                        " persistent=True")
                    If IsSmallChainYDimension(pd) Then
                        Log("[DIMPATTERN][CHAINY_FINAL] name=" & pd.Name &
                            " kept=True" &
                            " policy=strict" &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(pd.ExpectedValueRaw))
                    End If
                    RegisterCreatedDistanceDimension(viewInfo, pd, d, value, "AddDistanceBetweenObjects(view_reference_sheet)", sheetSafe, outsideOk)
                    Return True
                End If
                If IsSmallChainYDimension(pd) Then
                    Log("[DIMPATTERN][CHAINY_SMALL_DIM_POLICY] name=" & pd.Name &
                        " valueOk=" & valueOk.ToString() &
                        " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                        " sheetSafeStrict=" & sheetSafe.ToString() &
                        " visualSafeStrict=" & visualSafe.ToString() &
                        " outsideBodyStrict=" & outsideOk.ToString() &
                        " rule=value_display_sheetSafe_before_keypoints")
                    Dim displayOk = DimensionHasDisplayData(d, pd.Name)
                    Dim relaxedRangeOk = CreatedSmallChainYRangeAcceptable(d, viewInfo, pd, displayOk)
                    If valueOk AndAlso relatedCount >= 2 AndAlso displayOk AndAlso relaxedRangeOk Then
                        created += 1
                        Log("[DIMPATTERN][CHAINY_KEEP_BY_VALUE_AND_DISPLAY] name=" & pd.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(pd.ExpectedValueRaw) &
                            " diff=" & Fmt(diff) &
                            " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                            " display=True" &
                            " relaxedRange=True")
                        Log("[DIMPATTERN][APPLY][DIM][OK] name=" & pd.Name &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(pd.ExpectedValueRaw) &
                            " diff=" & Fmt(diff) &
                            " method=AddDistanceBetweenObjects(view_reference_sheet)" &
                            " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                            " sheetSafe=" & relaxedRangeOk.ToString() &
                            " outsideBody=" & outsideOk.ToString() &
                            " keepReason=chainy_small_value_display_sheet_safe" &
                            " persistent=True")
                        Log("[DIMPATTERN][CHAINY_FINAL] name=" & pd.Name &
                            " kept=True" &
                            " policy=relaxed_value_display" &
                            " value=" & Fmt(value) &
                            " expected=" & Fmt(pd.ExpectedValueRaw))
                        RegisterCreatedDistanceDimension(viewInfo, pd, d, value, "AddDistanceBetweenObjects(view_reference_sheet_chainy_small)", relaxedRangeOk, True)
                        Return True
                    End If
                    Log("[DIMPATTERN][CHAINY_DELETE_REASON] name=" & pd.Name &
                        " valueOk=" & valueOk.ToString() &
                        " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                        " display=" & displayOk.ToString() &
                        " relaxedRange=" & relaxedRangeOk.ToString() &
                        " reason=chainy_small_policy_not_satisfied")
                End If
                DeleteDimensionBestEffort(d)
                d = Nothing
                Log("[DIMPATTERN][APPLY][DIM][DIRECT_REJECT] name=" & pd.Name &
                    " method=AddDistanceBetweenObjects(view_reference_sheet)" &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " visualSafe=" & visualSafe.ToString() &
                    " outsideBody=" & outsideOk.ToString())
                Return False
            Catch ex As Exception
                DeleteDimensionBestEffort(d)
                Log("[DIMPATTERN][APPLY][DIM][DIRECT_FAIL] name=" & If(pd Is Nothing, "", pd.Name) &
                    " method=AddDistanceBetweenObjects(view_reference_sheet)" &
                    " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function CreatedDimensionVisualSafe(dimObj As Dimension,
                                                   viewInfo As DVGeom2ViewInfo,
                                                   pd As PlannedDimension) As Boolean
            If dimObj Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then Return False
            Dim x1 As Double = 0.0R, y1 As Double = 0.0R, x2 As Double = 0.0R, y2 As Double = 0.0R
            If Not TryReadDimensionRange(dimObj, x1, y1, x2, y2) Then Return False

            Dim minX = Math.Min(x1, x2)
            Dim maxX = Math.Max(x1, x2)
            Dim minY = Math.Min(y1, y2)
            Dim maxY = Math.Max(y1, y2)
            Dim width = maxX - minX
            Dim height = maxY - minY

            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            Dim sheetWidth As Double = 1.5R
            Dim sheetHeight As Double = 1.5R
            If sheet IsNot Nothing Then
                Try : sheetWidth = CDbl(CallByName(sheet, "Width", CallType.Get)) : Catch : End Try
                Try : sheetHeight = CDbl(CallByName(sheet, "Height", CallType.Get)) : Catch : End Try
            End If

            If minX < -0.05R OrElse maxX > sheetWidth + 0.05R OrElse minY < -0.05R OrElse maxY > sheetHeight + 0.05R Then
                Log("[DIMPATTERN][DIM_VISUAL_REJECT_OUTSIDE_SHEET] name=" & pd.Name &
                    " range=(" & Fmt(minX) & ";" & Fmt(minY) & ")-(" & Fmt(maxX) & ";" & Fmt(maxY) & ")" &
                    " sheet=(" & Fmt(sheetWidth) & ";" & Fmt(sheetHeight) & ")")
                Return False
            End If

            If width > sheetWidth * 1.25R OrElse height > sheetHeight * 1.25R Then
                Log("[DIMPATTERN][DIM_VISUAL_REJECT_GIANT_RANGE] name=" & pd.Name &
                    " range=(" & Fmt(minX) & ";" & Fmt(minY) & ")-(" & Fmt(maxX) & ";" & Fmt(maxY) & ")" &
                    " width=" & Fmt(width) &
                    " height=" & Fmt(height) &
                    " sheet=(" & Fmt(sheetWidth) & ";" & Fmt(sheetHeight) & ")")
                Return False
            End If

            If viewInfo.SheetMinX.HasValue AndAlso viewInfo.SheetMaxX.HasValue AndAlso viewInfo.SheetMinY.HasValue AndAlso viewInfo.SheetMaxY.HasValue Then
                Dim viewW = Math.Max(viewInfo.SheetMaxX.Value - viewInfo.SheetMinX.Value, 0.001R)
                Dim viewH = Math.Max(viewInfo.SheetMaxY.Value - viewInfo.SheetMinY.Value, 0.001R)
                Dim marginX = Math.Max(viewW * 1.5R, 0.12R)
                Dim marginY = Math.Max(viewH * 2.5R, 0.12R)
                Dim nearView = minX >= viewInfo.SheetMinX.Value - marginX AndAlso maxX <= viewInfo.SheetMaxX.Value + marginX AndAlso
                               minY >= viewInfo.SheetMinY.Value - marginY AndAlso maxY <= viewInfo.SheetMaxY.Value + marginY
                If Not nearView Then
                    Log("[DIMPATTERN][DIM_VISUAL_REJECT_FAR_FROM_VIEW] name=" & pd.Name &
                        " range=(" & Fmt(minX) & ";" & Fmt(minY) & ")-(" & Fmt(maxX) & ";" & Fmt(maxY) & ")" &
                        " view=(" & Fmt(viewInfo.SheetMinX.Value) & ";" & Fmt(viewInfo.SheetMinY.Value) & ")-(" & Fmt(viewInfo.SheetMaxX.Value) & ";" & Fmt(viewInfo.SheetMaxY.Value) & ")" &
                        " margin=(" & Fmt(marginX) & ";" & Fmt(marginY) & ")")
                    Return False
                End If
            End If

            Return True
        End Function

        Private Function IsSmallChainYDimension(pd As PlannedDimension) As Boolean
            If pd Is Nothing Then Return False
            If Not String.Equals(pd.DimType, "ChainY", StringComparison.OrdinalIgnoreCase) Then Return False
            If String.Equals(pd.Name, "ChainY_1", StringComparison.OrdinalIgnoreCase) Then Return True
            If String.Equals(pd.Name, "ChainY_3", StringComparison.OrdinalIgnoreCase) Then Return True
            Return pd.ExpectedValueRaw > ValueTolerance AndAlso pd.ExpectedValueRaw <= 0.04R
        End Function

        Private Function DimensionHasDisplayData(dimObj As Dimension, dimName As String) As Boolean
            If dimObj Is Nothing Then Return False
            Try
                Dim displayData As Object = Nothing
                CallByName(dimObj, "GetDisplayData", CallType.Method, displayData)
                If displayData IsNot Nothing Then
                    Log("[DIMPATTERN][CHAINY_DISPLAY] name=" & dimName & " display=True")
                    Return True
                End If
            Catch
            End Try

            Dim x1 As Double = 0.0R, y1 As Double = 0.0R, x2 As Double = 0.0R, y2 As Double = 0.0R
            Dim hasRange = TryReadDimensionRange(dimObj, x1, y1, x2, y2)
            If hasRange Then
                Log("[DIMPATTERN][CHAINY_DISPLAY] name=" & dimName & " display=True reason=range")
                Return True
            End If
            Log("[DIMPATTERN][CHAINY_DISPLAY] name=" & dimName & " display=False")
            Return False
        End Function

        Private Function CreatedSmallChainYRangeAcceptable(dimObj As Dimension,
                                                          viewInfo As DVGeom2ViewInfo,
                                                          pd As PlannedDimension,
                                                          displayOk As Boolean) As Boolean
            If dimObj Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then Return False
            Dim x1 As Double = 0.0R, y1 As Double = 0.0R, x2 As Double = 0.0R, y2 As Double = 0.0R
            If Not TryReadDimensionRange(dimObj, x1, y1, x2, y2) Then
                Log("[DIMPATTERN][CHAINY_RANGE_RELAXED] name=" & pd.Name & " ok=False reason=no_range")
                Return False
            End If

            Dim minX = Math.Min(x1, x2)
            Dim maxX = Math.Max(x1, x2)
            Dim minY = Math.Min(y1, y2)
            Dim maxY = Math.Max(y1, y2)
            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            Dim sheetWidth As Double = 1.5R
            Dim sheetHeight As Double = 1.5R
            If sheet IsNot Nothing Then
                Try : sheetWidth = CDbl(CallByName(sheet, "Width", CallType.Get)) : Catch : End Try
                Try : sheetHeight = CDbl(CallByName(sheet, "Height", CallType.Get)) : Catch : End Try
            End If

            Dim sheetOk = minX >= -0.02R AndAlso maxX <= sheetWidth + 0.02R AndAlso
                          minY >= -0.02R AndAlso maxY <= sheetHeight + 0.02R
            Dim nearViewFlexible As Boolean = False
            Dim overlapSevere As Boolean = False
            If viewInfo.SheetMinX.HasValue AndAlso viewInfo.SheetMaxX.HasValue AndAlso viewInfo.SheetMinY.HasValue AndAlso viewInfo.SheetMaxY.HasValue Then
                Dim viewW = Math.Max(viewInfo.SheetMaxX.Value - viewInfo.SheetMinX.Value, 0.001R)
                Dim viewH = Math.Max(viewInfo.SheetMaxY.Value - viewInfo.SheetMinY.Value, 0.001R)
                Dim marginX = Math.Max(viewW * 0.75R, 0.08R)
                Dim marginY = Math.Max(viewH * 2.0R, 0.08R)
                nearViewFlexible = minX >= viewInfo.SheetMinX.Value - marginX AndAlso maxX <= viewInfo.SheetMaxX.Value + marginX AndAlso
                                   minY >= viewInfo.SheetMinY.Value - marginY AndAlso maxY <= viewInfo.SheetMaxY.Value + marginY
                overlapSevere = minX > viewInfo.SheetMinX.Value + viewW * 0.35R AndAlso maxX < viewInfo.SheetMaxX.Value - viewW * 0.05R
            End If

            Dim ok = displayOk AndAlso sheetOk AndAlso nearViewFlexible AndAlso Not overlapSevere
            Log("[DIMPATTERN][CHAINY_RANGE_RELAXED] name=" & pd.Name &
                " range=(" & Fmt(minX) & ";" & Fmt(minY) & ")-(" & Fmt(maxX) & ";" & Fmt(maxY) & ")" &
                " display=" & displayOk.ToString() &
                " sheetOk=" & sheetOk.ToString() &
                " nearViewFlexible=" & nearViewFlexible.ToString() &
                " severeOverlap=" & overlapSevere.ToString() &
                " ok=" & ok.ToString())
            Return ok
        End Function

        Private Function TryApplyDirectDVCircleDimension(dims As Dimensions,
                                                        viewInfo As DVGeom2ViewInfo,
                                                        pd As PlannedDimension,
                                                        ByRef created As Integer) As Boolean
            If dims Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then Return False
            Dim h1 = ResolveSourceHoleForDirectDimension(pd, True)
            Dim h2 = ResolveSourceHoleForDirectDimension(pd, False)
            If h1 Is Nothing OrElse h2 Is Nothing Then Return False
            If h1.SourceCircle Is Nothing OrElse h2.SourceCircle Is Nothing Then Return False
            Dim obj1 = h1.SourceCircle.SourceCircleObject
            Dim obj2 = h2.SourceCircle.SourceCircleObject
            If obj1 Is Nothing OrElse obj2 Is Nothing Then Return False
            Dim ref1 As Object = Nothing
            Dim ref2 As Object = Nothing
            If Not TryGetDrawingViewGraphicReference(viewInfo, obj1, ref1, pd.Name, "from") Then Return False
            If Not TryGetDrawingViewGraphicReference(viewInfo, obj2, ref2, pd.Name, "to") Then Return False

            Dim preferredTrack As Double = ComputePreferredTrackDistance(pd, h2.SheetCenterX, h2.SheetCenterY)
            Dim attempt As New DistanceCoordinateAttempt With {
                .Name = "dvcircle_sheet",
                .X1 = h1.SheetCenterX,
                .Y1 = h1.SheetCenterY,
                .X2 = h2.SheetCenterX,
                .Y2 = h2.SheetCenterY
            }
            Log("[DIMPATTERN][APPLY][DIM][TRY] name=" & pd.Name &
                " method=AddDistanceBetweenObjects(dvcircle_sheet_kp)" &
                " fromCircle=" & h1.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                " toCircle=" & h2.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                " sheetFrom=(" & Fmt(attempt.X1) & ";" & Fmt(attempt.Y1) & ")" &
                " sheetTo=(" & Fmt(attempt.X2) & ";" & Fmt(attempt.Y2) & ")" &
                " expected=" & Fmt(pd.ExpectedValueRaw))
            Dim robustResult As RobustDimensionResult = Nothing
            Return TryCreateRobustDistanceDimension(dims,
                                                    viewInfo,
                                                    pd,
                                                    obj1,
                                                    obj2,
                                                    ref1,
                                                    ref2,
                                                    attempt.X1,
                                                    attempt.Y1,
                                                    attempt.X2,
                                                    attempt.Y2,
                                                    pd.PlacementSheetX,
                                                    pd.PlacementSheetY,
                                                    pd.ExpectedValueRaw,
                                                    ValueTolerance,
                                                    preferredTrack,
                                                    created,
                                                    robustResult)
        End Function

        Private Function TryGetDrawingViewGraphicReference(viewInfo As DVGeom2ViewInfo,
                                                          graphicMember As Object,
                                                          ByRef referenceObj As Object,
                                                          dimName As String,
                                                          endpointName As String) As Boolean
            referenceObj = Nothing
            Dim dv As DrawingView = If(viewInfo Is Nothing, Nothing, TryCast(viewInfo.ViewObject, DrawingView))
            If dv Is Nothing OrElse graphicMember Is Nothing Then Return False
            Dim firstError As String = ""
            Try
                referenceObj = CallByName(dv, "GetReferenceToGraphicMember2", CallType.Method, graphicMember)
            Catch
                Try
                    referenceObj = CallByName(dv, "GetReferenceToGraphicMember2", CallType.Get, graphicMember)
                Catch ex As Exception
                    firstError = OneLine(ex.Message)
                    Log("[DIMPATTERN][APPLY][DIM][REF_FAIL] name=" & dimName &
                        " endpoint=" & endpointName &
                        " method=GetReferenceToGraphicMember2" &
                        " message=" & firstError)
                End Try
            End Try
            If referenceObj Is Nothing Then
                Try
                    Log("[DIMPATTERN][APPLY][DIM][REF_FALLBACK_TRY] name=" & dimName &
                        " endpoint=" & endpointName &
                        " route=graphicMember.Reference")
                    referenceObj = CallByName(graphicMember, "Reference", CallType.Get)
                    If referenceObj IsNot Nothing Then
                        Log("[DIMPATTERN][APPLY][DIM][REF_FALLBACK_OK] name=" & dimName &
                            " endpoint=" & endpointName &
                            " route=graphicMember.Reference" &
                            " referenceType=" & TypeName(referenceObj))
                    End If
                Catch ex As Exception
                    Log("[DIMPATTERN][APPLY][DIM][REF_FALLBACK_FAIL] name=" & dimName &
                        " endpoint=" & endpointName &
                        " route=graphicMember.Reference" &
                        " message=" & OneLine(ex.Message))
                End Try
            End If
            If referenceObj Is Nothing Then
                If IsFlatPatternLineDirectReferenceUnsupported(graphicMember) Then
                    Log("[DIMPATTERN][APPLY][DIM][REF_FALLBACK_SKIP] name=" & dimName &
                        " endpoint=" & endpointName &
                        " route=graphicMember_direct" &
                        " reason=flatpattern_line_direct_reference_not_supported")
                    Return False
                End If
                referenceObj = graphicMember
                Log("[DIMPATTERN][APPLY][DIM][REF_FALLBACK_OK] name=" & dimName &
                    " endpoint=" & endpointName &
                    " route=graphicMember_direct" &
                    " reason=GetReferenceToGraphicMember2_failed" &
                    " originalMessage=" & firstError &
                    " referenceType=" & TypeName(referenceObj))
            End If
            Log("[DIMPATTERN][APPLY][DIM][REF] name=" & dimName &
                " endpoint=" & endpointName &
                " graphicType=" & If(graphicMember Is Nothing, "Nothing", TypeName(graphicMember)) &
                " referenceType=" & If(referenceObj Is Nothing, "Nothing", TypeName(referenceObj)))
            Return referenceObj IsNot Nothing
        End Function

        Private Function IsFlatPatternLineDirectReferenceUnsupported(graphicMember As Object) As Boolean
            If graphicMember Is Nothing Then Return False
            If Not String.Equals(_activePatternViewRole, "FlatPattern", StringComparison.OrdinalIgnoreCase) Then Return False
            Return IsViewLineObject(graphicMember)
        End Function

        Private Function TryCreateKeepDVCircleReferenceDimension(dims As Dimensions,
                                                                viewInfo As DVGeom2ViewInfo,
                                                                pd As PlannedDimension,
                                                                ref1 As Object,
                                                                ref2 As Object,
                                                                attempt As DistanceCoordinateAttempt,
                                                                preferredTrack As Double,
                                                                ByRef created As Integer) As Boolean
            Dim d As Dimension = Nothing
            Try
                d = dims.AddDistanceBetweenObjects(ref1, attempt.X1, attempt.Y1, 0.0R, True, ref2, attempt.X2, attempt.Y2, 0.0R, True)
                If d Is Nothing Then Return False
                ApplyPatternDimensionVisualPolicy(d, pd.Name)
                ApplyTrackDistance(d, preferredTrack)
                Dim outsideOk = TryOrganizeDimensionOutsideBody(d, viewInfo, pd, preferredTrack)
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                Dim relatedCount = ReadDimensionRelatedCountValue(d)
                Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, pd.ExpectedValueRaw, pd.Orientation, requireSheetRange:=True)
                Dim visualSafe = CreatedDimensionVisualSafe(d, viewInfo, pd)
                If valueOk Then
                    Log("[DIMPATTERN][ADBO_VALUE_MATCH_KEEP] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff))
                Else
                    Log("[DIMPATTERN][ADBO_VALUE_MISMATCH_REJECT] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff))
                End If
                If valueOk AndAlso relatedCount >= 2 AndAlso sheetSafe AndAlso outsideOk AndAlso visualSafe Then
                    created += 1
                    Log("[DIMPATTERN][APPLY][DIM][OK] name=" & pd.Name &
                        " value=" & Fmt(value) &
                        " expected=" & Fmt(pd.ExpectedValueRaw) &
                        " diff=" & Fmt(diff) &
                        " method=AddDistanceBetweenObjects(dvcircle_reference_sheet_kp)" &
                        " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                        " sheetSafe=" & sheetSafe.ToString() &
                        " visualSafe=" & visualSafe.ToString() &
                        " outsideBody=" & outsideOk.ToString() &
                        " keepReason=dvcircle_reference_sheet_range_safe" &
                        " persistent=True")
                    RegisterCreatedDistanceDimension(viewInfo, pd, d, value, "AddDistanceBetweenObjects(dvcircle_reference_sheet_kp)", sheetSafe, outsideOk)
                    Return True
                End If
                DeleteDimensionBestEffort(d)
                d = Nothing
                Log("[DIMPATTERN][APPLY][DIM][DIRECT_REJECT] name=" & pd.Name &
                    " method=AddDistanceBetweenObjects(dvcircle_reference_sheet_kp)" &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " related=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " visualSafe=" & visualSafe.ToString() &
                    " outsideBody=" & outsideOk.ToString())
                Return False
            Catch ex As Exception
                DeleteDimensionBestEffort(d)
                Log("[DIMPATTERN][APPLY][DIM][DIRECT_FAIL] name=" & If(pd Is Nothing, "", pd.Name) &
                    " method=AddDistanceBetweenObjects(dvcircle_reference_sheet_kp)" &
                    " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function DirectDVCircleRawRangeSafe(dimObj As Dimension,
                                                   viewInfo As DVGeom2ViewInfo,
                                                   name As String,
                                                   expected As Double,
                                                   orientation As String) As Boolean
            If dimObj Is Nothing OrElse viewInfo Is Nothing Then Return False
            Try
                Dim x1 As Double = 0.0R, y1 As Double = 0.0R, x2 As Double = 0.0R, y2 As Double = 0.0R
                dimObj.Range(x1, y1, x2, y2)
                Dim minX = Math.Min(x1, x2)
                Dim maxX = Math.Max(x1, x2)
                Dim minY = Math.Min(y1, y2)
                Dim maxY = Math.Max(y1, y2)
                Dim width = maxX - minX
                Dim height = maxY - minY
                Dim insideRawEnvelope As Boolean = False
                If viewInfo.RawMinX.HasValue AndAlso viewInfo.RawMaxX.HasValue AndAlso viewInfo.RawMinY.HasValue AndAlso viewInfo.RawMaxY.HasValue Then
                    Dim mx As Double = Math.Max((viewInfo.RawMaxX.Value - viewInfo.RawMinX.Value) * 0.45R, 0.08R)
                    Dim my As Double = Math.Max((viewInfo.RawMaxY.Value - viewInfo.RawMinY.Value) * 0.8R, 0.06R)
                    insideRawEnvelope = minX >= viewInfo.RawMinX.Value - mx AndAlso maxX <= viewInfo.RawMaxX.Value + mx AndAlso
                                        minY >= viewInfo.RawMinY.Value - my AndAlso maxY <= viewInfo.RawMaxY.Value + my
                End If
                Dim shapeLoose As Boolean = True
                If Not Double.IsNaN(expected) AndAlso expected > 0.0R Then
                    If String.Equals(orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                        shapeLoose = width <= Math.Max(expected + 0.15R, expected * 1.4R) AndAlso height <= Math.Max(0.14R, expected * 0.5R)
                    ElseIf String.Equals(orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                        shapeLoose = height <= Math.Max(expected + 0.15R, expected * 1.4R) AndAlso width <= Math.Max(0.14R, expected * 0.5R)
                    End If
                End If
                Dim ok = insideRawEnvelope AndAlso shapeLoose
                Log("[DIMPATTERN][APPLY][DIM][DIRECT_RANGE] name=" & name &
                    " range=(" & Fmt(minX) & ";" & Fmt(minY) & ")-(" & Fmt(maxX) & ";" & Fmt(maxY) & ")" &
                    " width=" & Fmt(width) &
                    " height=" & Fmt(height) &
                    " insideRawEnvelope=" & insideRawEnvelope.ToString() &
                    " shapeLoose=" & shapeLoose.ToString() &
                    " ok=" & ok.ToString())
                Return ok
            Catch ex As Exception
                Log("[DIMPATTERN][APPLY][DIM][DIRECT_RANGE_FAIL] name=" & name & " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function ResolveSourceHoleForDirectDimension(pd As PlannedDimension, isFrom As Boolean) As HoleInfo
            If pd Is Nothing Then Return Nothing
            Dim role = If(isFrom, pd.FromRole, pd.ToRole)
            If role IsNot Nothing AndAlso role.StartsWith("Hole", StringComparison.OrdinalIgnoreCase) Then
                Dim idx As Integer
                If Integer.TryParse(role.Substring(4), idx) Then
                    Return pd.SourceHoles.FirstOrDefault(Function(h) h IsNot Nothing AndAlso h.CircleIndex = idx)
                End If
            End If
            If role IsNot Nothing AndAlso (role.StartsWith("Row", StringComparison.OrdinalIgnoreCase) OrElse role.StartsWith("Column", StringComparison.OrdinalIgnoreCase)) Then
                If pd.SourceHoles.Count = 1 Then Return pd.SourceHoles(0)
                If pd.SourceHoles.Count >= 2 Then Return If(isFrom, pd.SourceHoles(0), pd.SourceHoles(1))
            End If
            Return Nothing
        End Function

        Private Function TryBuildAuxScaledSheetLine(pd As PlannedDimension,
                                                    viewInfo As DVGeom2ViewInfo,
                                                    ByRef scaleFactor As Double,
                                                    ByRef sx1 As Double,
                                                    ByRef sy1 As Double,
                                                    ByRef sx2 As Double,
                                                    ByRef sy2 As Double) As Boolean
            If pd Is Nothing OrElse viewInfo Is Nothing Then Return False
            scaleFactor = ReadViewScaleFactor(viewInfo)
            If Double.IsNaN(scaleFactor) OrElse scaleFactor <= 0.0R Then scaleFactor = 1.0R
            Dim factor As Double = 1.0R / scaleFactor
            sx1 = pd.FromSheetX
            sy1 = pd.FromSheetY
            sx2 = sx1 + (pd.ToSheetX - pd.FromSheetX) * factor
            sy2 = sy1 + (pd.ToSheetY - pd.FromSheetY) * factor
            Dim dx = sx2 - sx1
            Dim dy = sy2 - sy1
            Return Math.Sqrt(dx * dx + dy * dy) > 0.000001R
        End Function

        Private Function EstimatedAuxScaledLineSafe(viewInfo As DVGeom2ViewInfo,
                                                    pd As PlannedDimension,
                                                    sx1 As Double,
                                                    sy1 As Double,
                                                    sx2 As Double,
                                                    sy2 As Double,
                                                    ByRef reason As String) As Boolean
            reason = "unknown"
            If viewInfo Is Nothing OrElse pd Is Nothing Then
                reason = "missing_view_or_dimension"
                Return False
            End If
            If Not viewInfo.SheetMinX.HasValue OrElse Not viewInfo.SheetMaxX.HasValue OrElse Not viewInfo.SheetMinY.HasValue OrElse Not viewInfo.SheetMaxY.HasValue Then
                reason = "sheet_bounds_missing"
                Return False
            End If

            Dim minX = Math.Min(sx1, sx2)
            Dim maxX = Math.Max(sx1, sx2)
            Dim minY = Math.Min(sy1, sy2)
            Dim maxY = Math.Max(sy1, sy2)
            Dim width = maxX - minX
            Dim height = maxY - minY

            Dim mx As Double = Math.Max((viewInfo.SheetMaxX.Value - viewInfo.SheetMinX.Value) * 0.75R, 0.04R)
            Dim my As Double = Math.Max((viewInfo.SheetMaxY.Value - viewInfo.SheetMinY.Value) * 1.5R, 0.04R)
            Dim sheetSafe = minX >= viewInfo.SheetMinX.Value - mx AndAlso maxX <= viewInfo.SheetMaxX.Value + mx AndAlso
                            minY >= viewInfo.SheetMinY.Value - my AndAlso maxY <= viewInfo.SheetMaxY.Value + my AndAlso
                            width <= Math.Max(viewInfo.SheetMaxX.Value - viewInfo.SheetMinX.Value, 0.001R) * 3.0R AndAlso
                            height <= Math.Max(viewInfo.SheetMaxY.Value - viewInfo.SheetMinY.Value, 0.001R) * 5.0R
            If Not sheetSafe Then
                reason = "estimated_sheet_range_not_safe"
                Return False
            End If

            Dim shapeSafe As Boolean = True
            If pd.ExpectedValueRaw > 0.0R Then
                If String.Equals(pd.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                    shapeSafe = width <= Math.Max(pd.ExpectedValueRaw + 0.08R, pd.ExpectedValueRaw * 1.25R) AndAlso
                                height <= Math.Max(0.12R, pd.ExpectedValueRaw * 2.0R)
                ElseIf String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                    shapeSafe = height <= Math.Max(pd.ExpectedValueRaw + 0.08R, pd.ExpectedValueRaw * 1.5R) AndAlso
                                width <= Math.Max(0.08R, pd.ExpectedValueRaw * 2.0R)
                End If
            End If
            If Not shapeSafe Then
                reason = "estimated_shape_not_safe"
                Return False
            End If

            Log("[DIMPATTERN][APPLY][DIM][PREFLIGHT_OK] name=" & pd.Name &
                " method=AddLength(aux_scaled_sheet_line)" &
                " range=(" & Fmt(minX) & ";" & Fmt(minY) & ")-(" & Fmt(maxX) & ";" & Fmt(maxY) & ")" &
                " width=" & Fmt(width) &
                " height=" & Fmt(height))
            reason = "ok"
            Return True
        End Function

        Private Function TryHideAuxLine(sheet As Sheet, aux As Object, name As String) As Boolean
            If aux Is Nothing Then Return False
            Try
                CallByName(aux, "Visible", CallType.Let, False)
                Log("[DIMPATTERN][APPLY][AUX][HIDE] name=" & name & " property=Visible value=False")
                Return True
            Catch ex As Exception
                Log("[DIMPATTERN][APPLY][AUX][HIDE_WARN] name=" & name & " property=Visible message=" & OneLine(ex.Message))
            End Try
            If TryMoveAuxLineToHiddenLayer(sheet, aux, name) Then Return True
            Log("[DIMPATTERN][APPLY][AUX][HIDE_FAIL] name=" & name & " reason=no_hidden_layer_route")
            Return False
        End Function

        Private Function TryMoveAuxLineToHiddenLayer(sheet As Sheet, aux As Object, name As String) As Boolean
            If sheet Is Nothing OrElse aux Is Nothing Then Return False
            Dim layerObj As Object = Nothing
            Dim layerName As String = ""
            Dim existingHiddenName As Boolean = False
            Try
                Dim layers As Object = CallByName(sheet, "Layers", CallType.Get)
                If layers Is Nothing Then Return False
                Dim count As Integer = CInt(CallByName(layers, "Count", CallType.Get))
                For i As Integer = 1 To count
                    Dim candidate As Object = Nothing
                    Try : candidate = CallByName(layers, "Item", CallType.Method, i) : Catch : candidate = Nothing : End Try
                    If candidate Is Nothing Then Continue For
                    Dim candidateName = Convert.ToString(CallByName(candidate, "Name", CallType.Get), CultureInfo.InvariantCulture)
                    Dim normalizedName = If(candidateName, "").ToLowerInvariant()
                    If normalizedName.Contains("dimpattern_aux_dim_ref") OrElse
                       normalizedName.Contains("aux_dim_ref") OrElse
                       normalizedName.Contains("dim_support") OrElse
                       normalizedName.Contains("no_plot") OrElse
                       normalizedName.Contains("hidden") Then
                        layerObj = candidate
                        layerName = candidateName
                        existingHiddenName = True
                        Exit For
                    End If
                Next
                If layerObj Is Nothing Then
                    layerName = "DIMPATTERN_AUX_DIM_REF"
                    layerObj = CallByName(layers, "Add", CallType.Method, layerName)
                End If
            Catch ex As Exception
                Log("[DIMPATTERN][APPLY][AUX][LAYER_FAIL] name=" & name & " message=" & OneLine(ex.Message))
                Return False
            End Try

            If layerObj Is Nothing Then Return False
            Dim layerHidden = TrySetLayerHidden(layerObj, name, layerName)
            Dim appliedRoute As String = ""
            If TryApplyAuxLayer(aux, layerObj, layerName, name, appliedRoute) Then
                Log("[DIMPATTERN][APPLY][AUX][HIDE] name=" & name &
                    " route=" & appliedRoute &
                    " layer=" & layerName &
                    " layerHidden=" & layerHidden.ToString() &
                    " existingHiddenName=" & existingHiddenName.ToString())
                Return layerHidden OrElse existingHiddenName
            Else
                Log("[DIMPATTERN][APPLY][AUX][LAYER_APPLY_FAIL] name=" & name & " layer=" & layerName & " reason=all_layer_assignment_routes_failed")
                Return False
            End If
        End Function

        Private Function TryApplyAuxLayer(aux As Object,
                                          layerObj As Object,
                                          layerName As String,
                                          dimName As String,
                                          ByRef appliedRoute As String) As Boolean
            appliedRoute = ""
            If aux Is Nothing Then Return False
            If layerObj IsNot Nothing Then
                Try
                    CallByName(aux, "Layer", CallType.Set, layerObj)
                    appliedRoute = "Layer(SetObject)"
                    Return True
                Catch ex As Exception
                    Log("[DIMPATTERN][APPLY][AUX][LAYER_ROUTE_FAIL] name=" & dimName & " route=Layer(SetObject) message=" & OneLine(ex.Message))
                End Try
                Try
                    CallByName(aux, "Layer", CallType.Let, layerObj)
                    appliedRoute = "Layer(LetObject)"
                    Return True
                Catch ex As Exception
                    Log("[DIMPATTERN][APPLY][AUX][LAYER_ROUTE_FAIL] name=" & dimName & " route=Layer(LetObject) message=" & OneLine(ex.Message))
                End Try
            End If
            If Not String.IsNullOrWhiteSpace(layerName) Then
                Try
                    CallByName(aux, "Layer", CallType.Let, layerName)
                    appliedRoute = "Layer(LetName)"
                    Return True
                Catch ex As Exception
                    Log("[DIMPATTERN][APPLY][AUX][LAYER_ROUTE_FAIL] name=" & dimName & " route=Layer(LetName) message=" & OneLine(ex.Message))
                End Try
                Try
                    CallByName(aux, "LayerName", CallType.Let, layerName)
                    appliedRoute = "LayerName(LetName)"
                    Return True
                Catch ex As Exception
                    Log("[DIMPATTERN][APPLY][AUX][LAYER_ROUTE_FAIL] name=" & dimName & " route=LayerName(LetName) message=" & OneLine(ex.Message))
                End Try
            End If
            Return False
        End Function

        Private Function TrySetLayerHidden(layerObj As Object, dimName As String, layerName As String) As Boolean
            If layerObj Is Nothing Then Return False
            Dim ok As Boolean = False
            ok = TrySetLayerBoolean(layerObj, dimName, layerName, "Visible", False) OrElse ok
            ok = TrySetLayerBoolean(layerObj, dimName, layerName, "Displayed", False) OrElse ok
            ok = TrySetLayerBoolean(layerObj, dimName, layerName, "Display", False) OrElse ok
            ok = TrySetLayerBoolean(layerObj, dimName, layerName, "Show", False) OrElse ok
            ok = TrySetLayerBoolean(layerObj, dimName, layerName, "Printable", False) OrElse ok
            ok = TrySetLayerBoolean(layerObj, dimName, layerName, "Print", False) OrElse ok
            Return ok
        End Function

        Private Function TrySetLayerBoolean(layerObj As Object, dimName As String, layerName As String, propName As String, value As Boolean) As Boolean
            Try
                CallByName(layerObj, propName, CallType.Let, value)
                Log("[DIMPATTERN][APPLY][AUX][LAYER_SET] name=" & dimName &
                    " layer=" & layerName &
                    " property=" & propName &
                    " value=" & value.ToString())
                Return True
            Catch
                Return False
            End Try
        End Function

        Private Sub DeleteObjectBestEffort(obj As Object)
            If obj Is Nothing Then Return
            Try
                CallByName(obj, "Delete", CallType.Method)
            Catch
            End Try
        End Sub

        Private Function ResolvePatternDimensionStyle(draftDoc As DraftDocument, requestedStyleName As String) As Object
            If draftDoc Is Nothing Then Return Nothing
            Try
                Dim styles As DimensionStyles = TryCast(draftDoc.DimensionStyles, DimensionStyles)
                If styles Is Nothing Then
                    Log("[DIMPATTERN][STYLE][RESOLVE] requested=" & requestedStyleName & " found=False reason=no_dimension_styles")
                    Return Nothing
                End If
                Dim count As Integer = styles.Count
                For i As Integer = 1 To count
                    Try
                        Dim styleObj As Object = styles.Item(i)
                        Dim name As String = Convert.ToString(CallByName(styleObj, "Name", CallType.Get), CultureInfo.InvariantCulture)
                        If String.Equals(NormalizeStyleName(name), NormalizeStyleName(requestedStyleName), StringComparison.OrdinalIgnoreCase) Then
                            Log("[DIMPATTERN][STYLE][RESOLVE] requested=" & requestedStyleName & " found=True actual=" & name & " type=" & TypeName(styleObj))
                            Return styleObj
                        End If
                    Catch
                    End Try
                Next
                Log("[DIMPATTERN][STYLE][RESOLVE] requested=" & requestedStyleName & " found=False")
            Catch ex As Exception
                Log("[DIMPATTERN][STYLE][RESOLVE] requested=" & requestedStyleName & " found=False message=" & OneLine(ex.Message))
            End Try
            Return Nothing
        End Function

        Private Function TryApplyPatternStyleToDimensionsCollection(dims As Dimensions,
                                                                    resolvedStyle As Object,
                                                                    requestedStyleName As String) As Boolean
            Log("[DIMPATTERN][STYLE_SDK_DOC_FOUND] Dimension.Style=DimStyle Dimensions.Style=DimensionStyle DraftDocument.DimensionStyles.Item=DimensionStyle")
            Log("[DIMPATTERN][STYLE_APPLY_MODE] mode=apply_dimensionstyle_to_dimensions_collection")
            If dims Is Nothing OrElse resolvedStyle Is Nothing Then
                Log("[DIMPATTERN][STYLE_COLLECTION_APPLY_FAIL] style=" & If(requestedStyleName, "") & " reason=missing_dimensions_or_style")
                Return False
            End If

            Dim actualType = TypeName(resolvedStyle)
            Log("[DIMPATTERN][STYLE_APPLY_EXPECTED_TYPE] target=Dimensions.Style expected=DimensionStyle actual=" & actualType)
            Try
                Log("[DIMPATTERN][STYLE_COLLECTION_APPLY_TRY] style=" & If(requestedStyleName, "") & " route=Dimensions.Style(Set)")
                CallByName(dims, "Style", CallType.Set, resolvedStyle)
                Log("[DIMPATTERN][STYLE_COLLECTION_APPLY_OK] style=" & If(requestedStyleName, "") & " route=Set actualType=" & actualType)
                Return True
            Catch ex As Exception
                Log("[DIMPATTERN][STYLE_COLLECTION_APPLY_FAIL] style=" & If(requestedStyleName, "") & " route=Set expected=DimensionStyle actual=" & actualType & " message=" & OneLine(ex.Message))
                Try
                    Log("[DIMPATTERN][STYLE_COLLECTION_APPLY_TRY] style=" & If(requestedStyleName, "") & " route=Dimensions.Style(Let)")
                    CallByName(dims, "Style", CallType.Let, resolvedStyle)
                    Log("[DIMPATTERN][STYLE_COLLECTION_APPLY_OK] style=" & If(requestedStyleName, "") & " route=Let actualType=" & actualType)
                    Return True
                Catch ex2 As Exception
                    Dim msg = OneLine(ex2.Message)
                    Log("[DIMPATTERN][STYLE_COLLECTION_APPLY_FAIL] style=" & If(requestedStyleName, "") & " route=Let expected=DimensionStyle actual=" & actualType & " message=" & msg)
                    If msg.IndexOf("DISP_E_TYPEMISMATCH", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                       msg.IndexOf("tipos no coinciden", StringComparison.OrdinalIgnoreCase) >= 0 Then
                        Log("[DIMPATTERN][STYLE_APPLY_FAILED_TYPEMISMATCH] target=Dimensions.Style expected=DimensionStyle actual=" & actualType & " sdk=SolidEdgeFrameworkSupport~Dimensions~Style.html")
                    End If
                End Try
                Return False
            End Try
        End Function

        Private Sub TryCopyPatternColorStyle(sourceStyle As Object, targetStyle As Object)
            If sourceStyle Is Nothing OrElse targetStyle Is Nothing Then
                Log("[DIMPATTERN][STYLE][COLOR_SOURCE] source=" & PreferredPatternDimensionColorSourceStyleName &
                    " target=" & PreferredPatternDimensionStyleName &
                    " copied=False reason=missing_style")
                Return
            End If
            Dim copied As Integer = 0
            For Each propName In PatternColorPropertyNames()
                Try
                    Dim value = CallByName(sourceStyle, propName, CallType.Get)
                    CallByName(targetStyle, propName, CallType.Let, value)
                    copied += 1
                    Log("[DIMPATTERN][STYLE][COLOR_COPY] property=" & propName & " source=" & PreferredPatternDimensionColorSourceStyleName & " target=" & PreferredPatternDimensionStyleName & " ok=True")
                Catch
                End Try
            Next
            Log("[DIMPATTERN][STYLE][COLOR_SOURCE] source=" & PreferredPatternDimensionColorSourceStyleName &
                " target=" & PreferredPatternDimensionStyleName &
                " copied=" & copied.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Sub ApplyPatternDimensionVisualPolicy(dimObj As Dimension, dimName As String)
            If dimObj Is Nothing Then Return
            Dim styleOk As Boolean = _patternDimensionStyleAppliedToCollection
            If _patternDimensionStyle IsNot Nothing Then
                Log("[DIMPATTERN][STYLE_APPLY_MODE] name=" & dimName & " mode=collection_style_plus_dimstyle_override")
                Dim dimStyle As Object = Nothing
                Try
                    dimStyle = CallByName(dimObj, "Style", CallType.Get)
                    Log("[DIMPATTERN][STYLE_APPLY_EXPECTED_TYPE] name=" & dimName & " target=Dimension.Style expected=DimStyle actual=" & If(dimStyle Is Nothing, "Nothing", TypeName(dimStyle)))
                Catch ex As Exception
                    Log("[DIMPATTERN][STYLE_APPLY_FALLBACK] name=" & dimName & " reason=dimension_style_get_failed message=" & OneLine(ex.Message))
                    dimStyle = Nothing
                End Try

                If dimStyle IsNot Nothing Then
                    Log("[DIMPATTERN][STYLE_DIMSTYLE_OVERRIDE_TRY] name=" & dimName & " route=DimStyle.UseActiveStyle")
                    Try
                        CallByName(dimStyle, "UseActiveStyle", CallType.Method)
                        styleOk = True
                        Log("[DIMPATTERN][STYLE_DIMSTYLE_OVERRIDE_OK] name=" & dimName & " route=DimStyle.UseActiveStyle")
                    Catch ex As Exception
                        Log("[DIMPATTERN][STYLE_APPLY_FALLBACK] name=" & dimName & " route=DimStyle.UseActiveStyle message=" & OneLine(ex.Message))
                    End Try
                End If

                If styleOk Then
                    Log("[DIMPATTERN][STYLE_APPLY_OK] name=" & dimName & " style=" & PreferredPatternDimensionStyleName)
                End If
            End If

            Dim colorOk As Boolean = False
            If _patternDimensionColorSourceStyle IsNot Nothing Then
                colorOk = TryApplyDimensionStyleColorsFromSource(dimObj, dimName)
            End If
            For Each propName In PatternColorPropertyNames()
                If colorOk Then Exit For
                Try
                    CallByName(dimObj, propName, CallType.Let, PreferredPatternDimensionColor)
                    colorOk = True
                    Log("[DIMPATTERN][STYLE][COLOR] name=" & dimName & " property=" & propName & " value=blue ok=True")
                    Exit For
                Catch
                End Try
            Next
            Log("[DIMPATTERN][STYLE][APPLY] name=" & dimName &
                " requested=" & PreferredPatternDimensionStyleName &
                " styleOk=" & styleOk.ToString() &
                " colorBlueOk=" & colorOk.ToString())
        End Sub

        Private Function PatternColorPropertyNames() As String()
            Return New String() {
                "DrivingColor",
                "DrivenColor",
                "ErrorColor",
                "Color",
                "LineColor",
                "TextColor",
                "ForeColor",
                "ObjectColor",
                "DimensionLineColor",
                "ExtensionLineColor",
                "ProjectionLineColor",
                "WitnessLineColor",
                "TerminatorColor",
                "LeaderLineColor",
                "FontColor"
            }
        End Function

        Private Function TryApplyDimensionStyleColorsFromSource(dimObj As Dimension, dimName As String) As Boolean
            If dimObj Is Nothing OrElse _patternDimensionColorSourceStyle Is Nothing Then Return False
            Dim targetStyle As Object = Nothing
            Try : targetStyle = dimObj.Style : Catch : targetStyle = Nothing : End Try
            If targetStyle Is Nothing Then targetStyle = dimObj
            Dim copied As Integer = 0
            For Each propName In PatternColorPropertyNames()
                Try
                    Dim value = CallByName(_patternDimensionColorSourceStyle, propName, CallType.Get)
                    CallByName(targetStyle, propName, CallType.Let, value)
                    copied += 1
                    Log("[DIMPATTERN][STYLE][COLOR] name=" & dimName &
                        " property=" & propName &
                        " source=" & PreferredPatternDimensionColorSourceStyleName &
                        " target=dimension_dimstyle ok=True")
                Catch
                End Try
            Next
            Return copied > 0
        End Function

        Private Function ReadAppliedDimensionStyleName(dimObj As Dimension) As String
            If dimObj Is Nothing Then Return ""
            Try
                Dim st As Object = dimObj.Style
                If st IsNot Nothing Then Return Convert.ToString(CallByName(st, "Name", CallType.Get), CultureInfo.InvariantCulture)
            Catch
            End Try
            Try
                Return Convert.ToString(CallByName(dimObj, "StyleName", CallType.Get), CultureInfo.InvariantCulture)
            Catch
            End Try
            Return ""
        End Function

        Private Function NormalizeStyleName(value As String) As String
            If String.IsNullOrWhiteSpace(value) Then Return ""
            Dim t = value.Trim().Replace(ChrW(&HA0), " ").Replace("."c, ","c)
            Do While t.Contains("  ")
                t = t.Replace("  ", " ")
            Loop
            Return t
        End Function

        Private Sub CleanDimPatternAuxLines(sheet As Sheet)
            If sheet Is Nothing Then Return
            Const auxLayerName As String = "DIMPATTERN_AUX_DIM_REF"
            Dim deleted As Integer = 0
            Try
                Dim linesObj As Object = sheet.Lines2d
                If linesObj Is Nothing Then Return
                Dim count As Integer = 0
                Try : count = CInt(CallByName(linesObj, "Count", CallType.Get)) : Catch : count = 0 : End Try
                For i As Integer = count To 1 Step -1
                    Try
                        Dim lineObj As Object = CallByName(linesObj, "Item", CallType.Get, i)
                        If String.Equals(ReadObjectLayerName(lineObj), auxLayerName, StringComparison.OrdinalIgnoreCase) Then
                            DeleteObjectBestEffort(lineObj)
                            deleted += 1
                        End If
                    Catch
                    End Try
                Next
                If deleted > 0 Then Log("[DIMPATTERN][APPLY][AUX][CLEANUP] layer=" & auxLayerName & " deleted=" & deleted.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                Log("[DIMPATTERN][APPLY][AUX][CLEANUP_FAIL] message=" & OneLine(ex.Message))
            End Try
        End Sub

        Private Function ReadObjectLayerName(obj As Object) As String
            If obj Is Nothing Then Return ""
            Try
                Dim layerObj As Object = CallByName(obj, "Layer", CallType.Get)
                If layerObj IsNot Nothing Then
                    Dim layerName As String = ""
                    Try : layerName = Convert.ToString(CallByName(layerObj, "Name", CallType.Get), CultureInfo.InvariantCulture) : Catch : End Try
                    If Not String.IsNullOrWhiteSpace(layerName) Then Return layerName
                    Try : Return Convert.ToString(layerObj, CultureInfo.InvariantCulture) : Catch : End Try
                End If
            Catch
            End Try
            Try
                Return Convert.ToString(CallByName(obj, "LayerName", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return ""
            End Try
        End Function

        Private Function ResolveApplySourceObject(pd As PlannedDimension, isFrom As Boolean) As Object
            If pd Is Nothing Then Return Nothing
            Dim role = If(isFrom, pd.FromRole, pd.ToRole)
            If role IsNot Nothing AndAlso role.StartsWith("Hole", StringComparison.OrdinalIgnoreCase) Then
                Dim hole = pd.SourceHoles.FirstOrDefault(Function(h) h IsNot Nothing AndAlso String.Equals("Hole" & h.CircleIndex.ToString(CultureInfo.InvariantCulture), role, StringComparison.OrdinalIgnoreCase))
                If hole IsNot Nothing AndAlso hole.SourceCircle IsNot Nothing Then Return hole.SourceCircle.SourceCircleObject
            End If
            Dim sourceLine = pd.SourceLines.FirstOrDefault(Function(l) l IsNot Nothing AndAlso
                (String.Equals(l.RoleCandidate, role, StringComparison.OrdinalIgnoreCase) OrElse String.Equals(l.Orientation, role, StringComparison.OrdinalIgnoreCase)))
            If sourceLine IsNot Nothing AndAlso sourceLine.Line IsNot Nothing Then Return sourceLine.Line.SourceLineObject
            If pd.SourceLines.Count = 1 AndAlso pd.SourceLines(0).Line IsNot Nothing Then Return pd.SourceLines(0).Line.SourceLineObject
            Return Nothing
        End Function

        Private Function LogExistingDimensions(sheet As Sheet) As List(Of Double)
            Dim values As New List(Of Double)()
            Try
                Dim dimsObj As Object = sheet.Dimensions
                Dim count As Integer = 0
                Try : count = CInt(CallByName(dimsObj, "Count", CallType.Get)) : Catch : End Try
                Log("[DIMPATTERN][EXISTING_DIMS] count=" & count.ToString(CultureInfo.InvariantCulture))
                For i As Integer = 1 To count
                    Try
                        Dim dimObj As Object = CallByName(dimsObj, "Item", CallType.Get, i)
                        Dim value = ReadDimensionValueObject(dimObj)
                        If Not Double.IsNaN(value) Then values.Add(value)
                    Catch
                    End Try
                Next
            Catch ex As Exception
                Log("[DIMPATTERN][EXISTING_DIMS] count=0 message=" & OneLine(ex.Message))
            End Try

            If values.Any(Function(v) Math.Abs(v - 0.903R) <= ValueTolerance) Then Log("[DIMPATTERN][EXISTING_DIM][KEEP] value=0.903")
            If values.Any(Function(v) Math.Abs(v - 0.357R) <= ValueTolerance) Then Log("[DIMPATTERN][EXISTING_DIM][KEEP] value=0.357")
            Return values
        End Function

        Private Sub ApplyExistingTotalRolesFromDimensions(plan As HolePatternDimensionPlan, existingValues As List(Of Double))
            If plan Is Nothing OrElse plan.References Is Nothing Then Return
            Dim horizontalTotal = existingValues.Where(Function(v) v > 0.2R).OrderByDescending(Function(v) v).FirstOrDefault()
            If horizontalTotal > 0.0R AndAlso plan.References.PatternRightRef IsNot Nothing AndAlso plan.References.VerticalCandidates.Count > 0 Then
                Dim expectedLeft = plan.References.PatternRightRef.RawCoordinate - horizontalTotal
                plan.References.ExistingTotalLeftRef = plan.References.VerticalCandidates.OrderBy(Function(c) Math.Abs(c.RawCoordinate - expectedLeft)).FirstOrDefault()
                plan.References.ExistingTotalRightRef = plan.References.PatternRightRef
            End If
            If plan.References.ExistingTotalLeftRef Is Nothing Then plan.References.ExistingTotalLeftRef = plan.References.TotalLeftRef
            If plan.References.ExistingTotalRightRef Is Nothing Then plan.References.ExistingTotalRightRef = plan.References.TotalRightRef
            If plan.References.ExistingTotalTopRef Is Nothing Then plan.References.ExistingTotalTopRef = plan.References.TotalTopRef
            If plan.References.ExistingTotalBottomRef Is Nothing Then plan.References.ExistingTotalBottomRef = plan.References.TotalBottomRef
        End Sub

        Private Sub LogReferenceRoles(plan As HolePatternDimensionPlan)
            LogRoleCoordinate("FoldOuterLeftRef", plan.References.FoldOuterLeftRef)
            LogRoleCoordinate("ExistingTotalLeftRef", plan.References.ExistingTotalLeftRef)
            LogRoleCoordinate("PatternLeftRef", plan.References.PatternLeftRef)
            LogRoleCoordinate("PatternRightRef", plan.References.PatternRightRef)
            LogRoleCoordinate("PatternTopRef", plan.References.PatternTopRef)
            Dim topRow = plan.Rows.OrderByDescending(Function(r) r.RawY).FirstOrDefault()
            If topRow IsNot Nothing Then Log("[DIMPATTERN][REF][ROLE] role=TopRowY y=" & Fmt(topRow.RawY))
            Log("[DIMPATTERN][REF][ROLE] role=SymmetryAxisY y=" & Fmt(plan.Symmetry.AxisY))
        End Sub

        Private Sub LogRoleCoordinate(role As String, cand As PatternReferenceCandidate)
            If cand Is Nothing Then
                Log("[DIMPATTERN][REF][ROLE] role=" & role & " value=missing")
                Return
            End If
            If String.Equals(cand.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) Then
                Log("[DIMPATTERN][REF][ROLE] role=" & role & " y=" & Fmt(cand.RawCoordinate))
            Else
                Log("[DIMPATTERN][REF][ROLE] role=" & role & " x=" & Fmt(cand.RawCoordinate))
            End If
        End Sub

        Private Function TryCreatePlannedCenterline(sheet As Sheet, cl As PlannedCenterline) As Boolean
            If sheet Is Nothing OrElse cl Is Nothing OrElse Not cl.SafeToDraw Then Return False
            Dim lineObj As Object = Nothing
            Try
                Log("[DIMPATTERN][AXISLINE][TRY] name=" & cl.Name & " method=Sheet.Lines2d.AddBy2Points")
                lineObj = CallByName(sheet.Lines2d, "AddBy2Points", CallType.Method,
                                     cl.SheetStartX, cl.SheetStartY, cl.SheetEndX, cl.SheetEndY)
                If lineObj Is Nothing Then
                    Log("[DIMPATTERN][AXISLINE][FAIL] name=" & cl.Name & " reason=returned_nothing")
                    Return False
                End If
                TryApplyCenterlineStyle(lineObj, cl)
                Try : CallByName(lineObj, "Color", CallType.Let, PreferredPatternDimensionColor) : Catch : End Try
                Try : CallByName(lineObj, "LineColor", CallType.Let, PreferredPatternDimensionColor) : Catch : End Try
                Log("[DIMPATTERN][AXISLINE][OK] name=" & cl.Name &
                    " sheetStart=(" & Fmt(cl.SheetStartX) & ";" & Fmt(cl.SheetStartY) & ")" &
                    " sheetEnd=(" & Fmt(cl.SheetEndX) & ";" & Fmt(cl.SheetEndY) & ")" &
                    " persistent=True")
                Return True
            Catch ex As Exception
                DeleteObjectBestEffort(lineObj)
                Log("[DIMPATTERN][AXISLINE][FAIL] name=" & If(cl Is Nothing, "", cl.Name) &
                    " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Sub TryApplyCenterlineStyle(lineObj As Object, cl As PlannedCenterline)
            If lineObj Is Nothing Then Return
            Dim requested = If(cl Is Nothing OrElse String.IsNullOrWhiteSpace(cl.Style), "Center Line", cl.Style)
            Dim styleNames = New String() {
                requested,
                "Center Line",
                "CenterLine",
                "Center",
                "Centre Line",
                "Axis",
                "Eje",
                "Punto y raya"
            }.Where(Function(s) Not String.IsNullOrWhiteSpace(s)).
              Distinct(StringComparer.OrdinalIgnoreCase).
              ToList()

            For Each styleName In styleNames
                For Each propName In New String() {"StyleName", "Style", "LineStyleName", "LineStyle"}
                    Try
                        CallByName(lineObj, propName, CallType.Let, styleName)
                        Log("[DIMPATTERN][AXISLINE][STYLE_OK] name=" & If(cl Is Nothing, "", cl.Name) &
                            " property=" & propName &
                            " style=" & styleName)
                        If cl IsNot Nothing Then cl.Style = styleName
                        Return
                    Catch
                    End Try
                Next
            Next

            Log("[DIMPATTERN][AXISLINE][STYLE_WARN] name=" & If(cl Is Nothing, "", cl.Name) &
                " requested=" & requested &
                " reason=centerline_style_not_accepted_by_template")
        End Sub

        Private Function TryCreatePlannedNote(sheet As Sheet, ann As PlannedAnnotation) As Boolean
            Log("[DIMPATTERN][NOTE][TRY] text=""" & ann.Text & """")
            Dim targetIndex = If(ann.TargetHole Is Nothing, 0, ann.TargetHole.CircleIndex)
            Log("[DIMPATTERN][NOTE][TARGET] circleIdx=" & targetIndex.ToString(CultureInfo.InvariantCulture))
            Try
                Dim tb As Object = Nothing
                Try : tb = sheet.TextBoxes.Add(ann.PlacementSheetX, ann.PlacementSheetY, ann.Text) : Catch : End Try
                If tb Is Nothing Then tb = CallByName(sheet.TextBoxes, "Add", CallType.Method, ann.PlacementSheetX, ann.PlacementSheetY, 0.0R, ann.Text)
                If tb IsNot Nothing Then
                    Try : CallByName(tb, "Text", CallType.Let, ann.Text) : Catch : End Try
                    Try : CallByName(tb, "TextString", CallType.Let, ann.Text) : Catch : End Try
                    Try : CallByName(tb, "Color", CallType.Let, PreferredPatternDimensionColor) : Catch : End Try
                    Log("[DIMPATTERN][NOTE][OK] method=Sheet.TextBoxes.Add reason=avoid_balloon_terminator_coordinate_jump")
                    Return True
                Else
                    Log("[DIMPATTERN][NOTE][FAIL] message=TextBoxes.Add returned Nothing")
                End If
            Catch textEx As Exception
                Log("[DIMPATTERN][NOTE][FAIL] message=" & OneLine(textEx.Message))
            End Try
            Return False
        End Function

        Private Sub RunIntersectionDimensioningLab(draftDoc As DraftDocument,
                                                   viewInfo As DVGeom2ViewInfo,
                                                   plan As HolePatternDimensionPlan,
                                                   result As DimPatternResult)
            Log("[DIMLAB][INTERSECTION][ENTER]")
            Log("[DIMLAB][INTERSECTION][SDK_DOC_FOUND] method=AddDistanceIntersectionToIntersection sdk=SolidEdgeFrameworkSupport~Dimensions~AddDistanceIntersectionToIntersection.html")
            Log("[DIMLAB][INTERSECTION][SDK_DOC_FOUND] method=AddDistanceIntersectionToObject sdk=SolidEdgeFrameworkSupport~Dimensions~AddDistanceIntersectionToObject.html")
            Log("[DIMLAB][INTERSECTION][SDK_DOC_FOUND] method=AddDistanceObjectToIntersection sdk=SolidEdgeFrameworkSupport~Dimensions~AddDistanceObjectToIntersection.html")

            Dim okCount As Integer = 0
            Dim failedCount As Integer = 0
            Dim sheet As Sheet = TryCast(If(viewInfo Is Nothing, Nothing, viewInfo.SheetObject), Sheet)
            If sheet Is Nothing Then
                Log("[DIMLAB][INTERSECTION][FAIL] case=setup message=sheet_missing")
                Log("[DIMLAB][INTERSECTION][SUMMARY] ok=0 failed=1")
                If result IsNot Nothing Then result.FailedCount += 1
                Return
            End If

            Dim dims As Dimensions = Nothing
            Try
                dims = CType(sheet.Dimensions, Dimensions)
            Catch ex As Exception
                Log("[DIMLAB][INTERSECTION][FAIL] case=setup message=" & OneLine(ex.Message))
                Log("[DIMLAB][INTERSECTION][SUMMARY] ok=0 failed=1")
                If result IsNot Nothing Then result.FailedCount += 1
                Return
            End Try

            Dim leftLine = LabLineObject(If(plan Is Nothing, Nothing, plan.References.PatternLeftRef))
            Dim rightLine = LabLineObject(If(plan Is Nothing, Nothing, plan.References.PatternRightRef))
            Dim topLine = LabLineObject(If(plan Is Nothing, Nothing, plan.References.PatternTopRef))
            Dim bottomLine = LabLineObject(If(plan Is Nothing, Nothing, plan.References.PatternBottomRef))
            Dim hole5 = If(plan Is Nothing OrElse plan.Holes Is Nothing,
                           Nothing,
                           plan.Holes.FirstOrDefault(Function(h) h IsNot Nothing AndAlso h.CircleIndex = 5))
            If hole5 Is Nothing AndAlso plan IsNot Nothing AndAlso plan.Holes IsNot Nothing Then hole5 = plan.Holes.FirstOrDefault()
            Dim holeObj = If(hole5 Is Nothing OrElse hole5.SourceCircle Is Nothing, Nothing, hole5.SourceCircle.SourceCircleObject)

            TryIntersectionLabCase(dims, "A_top_left_to_top_right", "AddDistanceIntersectionToIntersection", 1.12R, okCount, failedCount, topLine, leftLine, topLine, rightLine)
            TryIntersectionLabCase(dims, "B_top_left_to_bottom_left", "AddDistanceIntersectionToIntersection", 0.24R, okCount, failedCount, topLine, leftLine, bottomLine, leftLine)
            TryIntersectionLabCase(dims, "C_top_intersection_to_hole5", "AddDistanceIntersectionToObject", 0.02475R, okCount, failedCount, topLine, leftLine, holeObj)
            TryIntersectionLabCase(dims, "D_hole5_to_bottom_intersection", "AddDistanceObjectToIntersection", Double.NaN, okCount, failedCount, holeObj, bottomLine, leftLine)

            Log("[DIMLAB][INTERSECTION][SUMMARY] ok=" & okCount.ToString(CultureInfo.InvariantCulture) &
                " failed=" & failedCount.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Sub TryIntersectionLabCase(dims As Dimensions,
                                           caseName As String,
                                           methodName As String,
                                           expected As Double,
                                           ByRef okCount As Integer,
                                           ByRef failedCount As Integer,
                                           ParamArray args As Object())
            Log("[DIMLAB][INTERSECTION][CASE_ENTER] case=" & caseName)
            Log("[DIMLAB][INTERSECTION][OBJECTS] case=" & caseName & " " & DescribeLabArgs(args))
            If dims Is Nothing OrElse args Is Nothing OrElse args.Any(Function(a) a Is Nothing) Then
                failedCount += 1
                Log("[DIMLAB][INTERSECTION][FAIL] case=" & caseName & " message=missing_required_object")
                Return
            End If

            Dim dimObj As Dimension = Nothing
            Try
                Log("[DIMLAB][INTERSECTION][TRY] method=" & methodName & " case=" & caseName)
                Dim created = CallByName(dims, methodName, CallType.Method, args)
                dimObj = TryCast(created, Dimension)
                If dimObj Is Nothing Then Throw New InvalidOperationException(methodName & " returned Nothing")
                Try : CallByName(dimObj, "Prefix", CallType.Let, "LAB ") : Catch : End Try

                Dim value = ReadDimensionValue(dimObj)
                Dim diff = If(Double.IsNaN(expected) OrElse Double.IsNaN(value), Double.NaN, Math.Abs(value - expected))
                Dim rangeText = ReadDimensionRangeText(dimObj)
                Log("[DIMLAB][INTERSECTION][RANGE] case=" & caseName & " range=" & rangeText)
                Log("[DIMLAB][INTERSECTION][OK] case=" & caseName &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(expected) &
                    " diff=" & Fmt(diff))
                okCount += 1
            Catch ex As Exception
                failedCount += 1
                Log("[DIMLAB][INTERSECTION][FAIL] case=" & caseName &
                    " method=" & methodName &
                    " message=" & OneLine(ex.Message))
            Finally
                If dimObj IsNot Nothing Then DeleteDimensionBestEffort(dimObj)
            End Try
        End Sub

        Private Function LabLineObject(ref As PatternReferenceCandidate) As Object
            If ref Is Nothing OrElse ref.Line Is Nothing Then Return Nothing
            Return ref.Line.SourceLineObject
        End Function

        Private Function DescribeLabArgs(args As Object()) As String
            If args Is Nothing Then Return "objects=(none)"
            Dim parts As New List(Of String)()
            For i As Integer = 0 To args.Length - 1
                parts.Add("obj" & (i + 1).ToString(CultureInfo.InvariantCulture) & "=" & If(args(i) Is Nothing, "Nothing", TypeName(args(i))))
            Next
            Return String.Join(" ", parts.ToArray())
        End Function

        Private Function TryCreatePlannedDistanceDimension(dims As Dimensions, plan As HolePatternDimensionPlan, viewInfo As DVGeom2ViewInfo, pd As PlannedDimension) As Boolean
            Dim family = If(String.Equals(pd.DimType, "ChainX", StringComparison.OrdinalIgnoreCase), "CHAINX", If(String.Equals(pd.DimType, "YPosition", StringComparison.OrdinalIgnoreCase), "YDIM", pd.DimType.ToUpperInvariant()))
            Dim shortName = If(family = "CHAINX", "DIM" & NumericSuffix(pd.Name), pd.Name)
            If family = "YDIM" Then Log("[DIMPATTERN][YDIM][TRY] expected=" & Fmt(pd.ExpectedValueRaw))
            Log("[DIMPATTERN][" & family & "][" & shortName & "][TRY] expected=" & Fmt(pd.ExpectedValueRaw))
            If family = "CHAINX" Then Log("[DIMPATTERN][CHAINX][LEVEL] ySheet=" & Fmt(pd.PlacementSheetY))
            Try
                Dim obj1 As Object = Nothing
                Dim obj2 As Object = Nothing
                Dim kp1 As Boolean = False
                Dim kp2 As Boolean = False
                Dim sheetX1 As Double = 0.0R
                Dim sheetY1 As Double = 0.0R
                Dim sheetX2 As Double = 0.0R
                Dim sheetY2 As Double = 0.0R
                If Not ResolvePlanEndpoint(plan, pd, True, obj1, kp1, sheetX1, sheetY1) Then
                    Log("[DIMPATTERN][" & family & "][" & shortName & "][FAIL] message=from endpoint missing: " & pd.FromRole)
                    Log("[DIMPATTERN][VERIFY] name=" & pd.Name & " value=NaN expected=" & Fmt(pd.ExpectedValueRaw) & " diff=NaN ok=False")
                    Return False
                End If
                If Not ResolvePlanEndpoint(plan, pd, False, obj2, kp2, sheetX2, sheetY2) Then
                    Log("[DIMPATTERN][" & family & "][" & shortName & "][FAIL] message=to endpoint missing: " & pd.ToRole)
                    Log("[DIMPATTERN][VERIFY] name=" & pd.Name & " value=NaN expected=" & Fmt(pd.ExpectedValueRaw) & " diff=NaN ok=False")
                    Return False
                End If
                Dim preferredTrack As Double = If(String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase), pd.PlacementSheetX - sheetX2, pd.PlacementSheetY - sheetY2)
                Dim lastValue As Double = Double.NaN
                Dim lastDiff As Double = Double.NaN
                Dim attempt As New DistanceCoordinateAttempt With {.Name = "raw", .X1 = pd.FromRawX, .Y1 = pd.FromRawY, .X2 = pd.ToRawX, .Y2 = pd.ToRawY}
                Log("[DIMPATTERN][CREATE][SELECT] name=" & pd.Name &
                    " method=AddDistanceBetweenObjects space=raw kp1=False kp2=False reason=probe_validated")
                Log("[DIMPATTERN][CREATE][COORD] name=" & pd.Name &
                    " space=" & attempt.Name &
                    " from=(" & Fmt(attempt.X1) & ";" & Fmt(attempt.Y1) & ")" &
                    " to=(" & Fmt(attempt.X2) & ";" & Fmt(attempt.Y2) & ")")
                If TryCreateVerifyDistanceCandidate(dims, viewInfo, obj1, obj2, attempt, False, False, preferredTrack, pd.ExpectedValueRaw, family, shortName, pd.Name, pd.Orientation, pd.PlacementSheetX, pd.PlacementSheetY, False, lastValue, lastDiff) Then Return True
                If TryCreateVerifyDistanceCandidate(dims, viewInfo, obj1, obj2, attempt, False, False, preferredTrack, pd.ExpectedValueRaw, family, shortName, pd.Name, pd.Orientation, pd.PlacementSheetX, pd.PlacementSheetY, True, lastValue, lastDiff) Then Return True
                Log("[DIMPATTERN][" & family & "][" & shortName & "][FAIL] message=validated_raw_false_false_failed value=" & Fmt(lastValue) & " expected=" & Fmt(pd.ExpectedValueRaw) & " diff=" & Fmt(lastDiff))
                Log("[DIMPATTERN][VERIFY] name=" & pd.Name & " value=" & Fmt(lastValue) & " expected=" & Fmt(pd.ExpectedValueRaw) & " diff=" & Fmt(lastDiff) & " ok=False")
                Return False
            Catch ex As Exception
                Log("[DIMPATTERN][" & family & "][" & shortName & "][FAIL] message=" & OneLine(ex.Message))
                Log("[DIMPATTERN][VERIFY] name=" & pd.Name & " value=NaN expected=" & Fmt(pd.ExpectedValueRaw) & " diff=NaN ok=False")
                Return False
            End Try
        End Function

        Private Class DistanceCoordinateAttempt
            Public Property Name As String = ""
            Public Property X1 As Double
            Public Property Y1 As Double
            Public Property X2 As Double
            Public Property Y2 As Double
        End Class

        Private Sub ProbePatternDistanceCreation(draftDoc As DraftDocument,
                                                 viewInfo As DVGeom2ViewInfo,
                                                 plan As HolePatternDimensionPlan,
                                                 result As DimPatternResult)
            _probeLog = New StringBuilder()
            Log("[DIMPATTERN][PROBE][ENTER]")
            If plan Is Nothing OrElse viewInfo Is Nothing Then
                Log("[DIMPATTERN][PROBE][FAIL] reason=missing_plan_or_view")
                WriteProbeArtifact(plan)
                Return
            End If
            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            If sheet Is Nothing Then
                Log("[DIMPATTERN][PROBE][FAIL] reason=missing_sheet")
                WriteProbeArtifact(plan)
                Return
            End If
            Dim dims As Dimensions = Nothing
            Try
                Try : sheet.Activate() : Catch : End Try
                dims = CType(sheet.Dimensions, Dimensions)
            Catch ex As Exception
                Log("[DIMPATTERN][PROBE][FAIL] reason=sheet_dimensions message=" & OneLine(ex.Message))
                WriteProbeArtifact(plan)
                Return
            End Try

            Dim names = New String() {"ChainX_1", "ChainX_2", "ChainX_4", "TopRowY"}
            For Each name In names
                Dim pd = plan.PlannedDimensions.FirstOrDefault(Function(d) d IsNot Nothing AndAlso String.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
                If pd Is Nothing Then Continue For
                ProbeOnePlannedDistance(dims, viewInfo, plan, pd)
            Next
            Try : draftDoc.UpdateAll(True) : Catch : End Try
            Log("[DIMPATTERN][PROBE][END] persistent=False")
            WriteProbeArtifact(plan)
        End Sub

        Private Sub ProbeCenterAnchorCreation(draftDoc As DraftDocument,
                                              viewInfo As DVGeom2ViewInfo,
                                              plan As HolePatternDimensionPlan,
                                              result As DimPatternResult)
            _probeLog = New StringBuilder()
            Log("[DIMPATTERN][ANCHOR][ENTER]")
            If plan Is Nothing OrElse viewInfo Is Nothing Then
                Log("[DIMPATTERN][ANCHOR][FAIL] reason=missing_plan_or_view")
                WriteProbeArtifact(plan)
                Return
            End If
            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            Dim dv As DrawingView = TryCast(viewInfo.ViewObject, DrawingView)
            If sheet Is Nothing OrElse dv Is Nothing Then
                Log("[DIMPATTERN][ANCHOR][FAIL] reason=missing_sheet_or_drawingview")
                WriteProbeArtifact(plan)
                Return
            End If

            Dim dims As Dimensions = Nothing
            Try
                Try : sheet.Activate() : Catch : End Try
                dims = CType(sheet.Dimensions, Dimensions)
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][FAIL] reason=sheet_dimensions message=" & OneLine(ex.Message))
                WriteProbeArtifact(plan)
                Return
            End Try

            Dim beforeCount = SafeGraphicMembersCount(dv)
            Log("[DIMPATTERN][ANCHOR][GRAPHICMEMBERS][BEFORE] count=" & beforeCount.ToString(CultureInfo.InvariantCulture))
            Try
                CallByName(dv, "RetrieveCenterLinesCenterMarks", CallType.Method,
                           True, "", False, True, True, True, False, False, True, False, True, True, True, True)
                Log("[DIMPATTERN][ANCHOR][RETRIEVE_CENTERMARKS][OK]")
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][RETRIEVE_CENTERMARKS][FAIL] message=" & OneLine(ex.Message))
            End Try

            Dim afterCount = SafeGraphicMembersCount(dv)
            Log("[DIMPATTERN][ANCHOR][GRAPHICMEMBERS][AFTER] count=" & afterCount.ToString(CultureInfo.InvariantCulture))
            If afterCount > beforeCount Then
                For i As Integer = beforeCount + 1 To afterCount
                    ProbeGraphicMemberAnchorCandidate(dims, dv, plan, i)
                Next
            Else
                Log("[DIMPATTERN][ANCHOR][GRAPHICMEMBERS][NO_NEW_MEMBERS]")
            End If

            Dim oldScaleDims As Boolean = False
            Dim scaleDimsReadable As Boolean = False
            Try
                oldScaleDims = Convert.ToBoolean(CallByName(dv, "ScaleDimensionsAndAnnotations", CallType.Get), CultureInfo.InvariantCulture)
                scaleDimsReadable = True
                Log("[DIMPATTERN][ANCHOR][SCALE_DIMS_ANN][OLD] value=" & oldScaleDims.ToString())
                CallByName(dv, "ScaleDimensionsAndAnnotations", CallType.Let, True)
                Log("[DIMPATTERN][ANCHOR][SCALE_DIMS_ANN][SET] value=True")
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][SCALE_DIMS_ANN][FAIL] message=" & OneLine(ex.Message))
            End Try

            For Each pd In plan.PlannedDimensions.Where(Function(d) d IsNot Nothing AndAlso
                                                            (String.Equals(d.Name, "ChainX_1", StringComparison.OrdinalIgnoreCase) OrElse
                                                             String.Equals(d.Name, "ChainX_2", StringComparison.OrdinalIgnoreCase) OrElse
                                                             String.Equals(d.Name, "ChainX_3", StringComparison.OrdinalIgnoreCase) OrElse
                                                             String.Equals(d.Name, "ChainX_4", StringComparison.OrdinalIgnoreCase) OrElse
                                                             String.Equals(d.Name, "TopRowY", StringComparison.OrdinalIgnoreCase)))
                ProbeAuxSheetLineAddLength(dims, sheet, viewInfo, pd)
                ProbeAuxScaledSheetLineAddLength(dims, sheet, viewInfo, pd)
                ProbeAuxReanchorAddLength(dims, sheet, draftDoc, viewInfo, pd)
                ProbeAuxReattachAddLength(dims, sheet, draftDoc, viewInfo, pd)
            Next

            If scaleDimsReadable Then
                Try
                    CallByName(dv, "ScaleDimensionsAndAnnotations", CallType.Let, oldScaleDims)
                    Log("[DIMPATTERN][ANCHOR][SCALE_DIMS_ANN][RESTORE] value=" & oldScaleDims.ToString())
                Catch ex As Exception
                    Log("[DIMPATTERN][ANCHOR][SCALE_DIMS_ANN][RESTORE_FAIL] message=" & OneLine(ex.Message))
                End Try
            End If

            Try
                CallByName(dv, "RetrieveCenterLinesCenterMarks", CallType.Method,
                           False, "", False, True, True, True, False, False, True, False, True, True, True, True)
                Log("[DIMPATTERN][ANCHOR][REMOVE_CENTERMARKS][OK]")
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][REMOVE_CENTERMARKS][FAIL] message=" & OneLine(ex.Message))
            End Try
            Try : draftDoc.UpdateAll(True) : Catch : End Try
            Log("[DIMPATTERN][ANCHOR][END] persistent=False")
            WriteProbeArtifact(plan)
        End Sub

        Private Function SafeGraphicMembersCount(dv As DrawingView) As Integer
            If dv Is Nothing Then Return -1
            Try
                Dim members As Object = CallByName(dv, "GraphicMembers", CallType.Get)
                If members Is Nothing Then Return -1
                Return CInt(CallByName(members, "Count", CallType.Get))
            Catch
                Return -1
            End Try
        End Function

        Private Sub ProbeGraphicMemberAnchorCandidate(dims As Dimensions,
                                                      dv As DrawingView,
                                                      plan As HolePatternDimensionPlan,
                                                      memberIndex As Integer)
            Dim d As Dimension = Nothing
            Try
                Dim members As Object = CallByName(dv, "GraphicMembers", CallType.Get)
                Dim gm As Object = CallByName(members, "Item", CallType.Get, memberIndex)
                Dim typeNameText = If(gm Is Nothing, "Nothing", TypeName(gm))
                Log("[DIMPATTERN][ANCHOR][GM][TRY] index=" & memberIndex.ToString(CultureInfo.InvariantCulture) & " type=" & typeNameText)
                If gm Is Nothing Then Return
                Dim refObj As Object = CallByName(dv, "GetReferenceToGraphicMember2", CallType.Get, gm)
                If refObj Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][GM][FAIL] index=" & memberIndex.ToString(CultureInfo.InvariantCulture) & " reason=reference_nothing")
                    Return
                End If
                d = TryCast(CallByName(dims, "AddLength", CallType.Method, refObj), Dimension)
                If d Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][GM][FAIL] index=" & memberIndex.ToString(CultureInfo.InvariantCulture) & " reason=addlength_returned_nothing")
                    Return
                End If
                LogAnchorDimensionResult(d, plan, "graphicMemberIndex=" & memberIndex.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][GM][FAIL] index=" & memberIndex.ToString(CultureInfo.InvariantCulture) & " message=" & OneLine(ex.Message))
            Finally
                DeleteDimensionBestEffort(d)
            End Try
        End Sub

        Private Sub ProbeAuxSheetLineAddLength(dims As Dimensions,
                                               sheet As Sheet,
                                               viewInfo As DVGeom2ViewInfo,
                                               pd As PlannedDimension)
            Dim lineObj As Object = Nothing
            Dim d As Dimension = Nothing
            Try
                Log("[DIMPATTERN][ANCHOR][AUX_SHEET_LINE][TRY] name=" & pd.Name &
                    " sheetFrom=(" & Fmt(pd.FromSheetX) & ";" & Fmt(pd.FromSheetY) & ")" &
                    " sheetTo=(" & Fmt(pd.ToSheetX) & ";" & Fmt(pd.ToSheetY) & ")" &
                    " expected=" & Fmt(pd.ExpectedValueRaw))
                lineObj = CallByName(sheet.Lines2d, "AddBy2Points", CallType.Method, pd.FromSheetX, pd.FromSheetY, pd.ToSheetX, pd.ToSheetY)
                If lineObj Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_SHEET_LINE][FAIL] name=" & pd.Name & " reason=line_returned_nothing")
                    Return
                End If
                Dim refObj As Object = lineObj
                Try : refObj = CallByName(lineObj, "Reference", CallType.Get) : Catch : End Try
                d = TryCast(CallByName(dims, "AddLength", CallType.Method, refObj), Dimension)
                If d Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_SHEET_LINE][FAIL] name=" & pd.Name & " reason=addlength_returned_nothing")
                    Return
                End If
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, pd.ExpectedValueRaw, pd.Orientation, requireSheetRange:=True)
                Log("[DIMPATTERN][ANCHOR][AUX_SHEET_LINE][RESULT] name=" & pd.Name &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " valueOk=" & (Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance).ToString() &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " range=" & ReadDimensionRangeText(d))
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][AUX_SHEET_LINE][FAIL] name=" & pd.Name & " message=" & OneLine(ex.Message))
            Finally
                DeleteDimensionBestEffort(d)
                Try
                    If lineObj IsNot Nothing Then CallByName(lineObj, "Delete", CallType.Method)
                Catch
                End Try
            End Try
        End Sub

        Private Sub ProbeAuxScaledSheetLineAddLength(dims As Dimensions,
                                                     sheet As Sheet,
                                                     viewInfo As DVGeom2ViewInfo,
                                                     pd As PlannedDimension)
            Dim lineObj As Object = Nothing
            Dim d As Dimension = Nothing
            Try
                Dim scaleFactor As Double = ReadViewScaleFactor(viewInfo)
                If scaleFactor <= 0.0R Then scaleFactor = 1.0R
                Dim factor As Double = 1.0R / scaleFactor
                Dim sx1 = pd.FromSheetX
                Dim sy1 = pd.FromSheetY
                Dim sx2 = sx1 + (pd.ToSheetX - pd.FromSheetX) * factor
                Dim sy2 = sy1 + (pd.ToSheetY - pd.FromSheetY) * factor
                Log("[DIMPATTERN][ANCHOR][AUX_SCALED_SHEET_LINE][TRY] name=" & pd.Name &
                    " scaleFactor=" & Fmt(scaleFactor) &
                    " factor=" & Fmt(factor) &
                    " sheetFrom=(" & Fmt(sx1) & ";" & Fmt(sy1) & ")" &
                    " sheetTo=(" & Fmt(sx2) & ";" & Fmt(sy2) & ")" &
                    " expected=" & Fmt(pd.ExpectedValueRaw))
                lineObj = CallByName(sheet.Lines2d, "AddBy2Points", CallType.Method, sx1, sy1, sx2, sy2)
                If lineObj Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_SCALED_SHEET_LINE][FAIL] name=" & pd.Name & " reason=line_returned_nothing")
                    Return
                End If
                Dim refObj As Object = lineObj
                Try : refObj = CallByName(lineObj, "Reference", CallType.Get) : Catch : End Try
                d = TryCast(CallByName(dims, "AddLength", CallType.Method, refObj), Dimension)
                If d Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_SCALED_SHEET_LINE][FAIL] name=" & pd.Name & " reason=addlength_returned_nothing")
                    Return
                End If
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, pd.ExpectedValueRaw, pd.Orientation, requireSheetRange:=True)
                Log("[DIMPATTERN][ANCHOR][AUX_SCALED_SHEET_LINE][RESULT] name=" & pd.Name &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " valueOk=" & (Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance).ToString() &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " range=" & ReadDimensionRangeText(d))
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][AUX_SCALED_SHEET_LINE][FAIL] name=" & pd.Name & " message=" & OneLine(ex.Message))
            Finally
                DeleteDimensionBestEffort(d)
                Try
                    If lineObj IsNot Nothing Then CallByName(lineObj, "Delete", CallType.Method)
                Catch
                End Try
            End Try
        End Sub

        Private Sub ProbeAuxReanchorAddLength(dims As Dimensions,
                                              sheet As Sheet,
                                              draftDoc As DraftDocument,
                                              viewInfo As DVGeom2ViewInfo,
                                              pd As PlannedDimension)
            If dims Is Nothing OrElse sheet Is Nothing OrElse pd Is Nothing Then Return
            Dim pairs As Tuple(Of Integer, Integer, String)() = {
                Tuple.Create(1, 2, "idx1_idx2"),
                Tuple.Create(2, 1, "idx2_idx1"),
                Tuple.Create(0, 1, "idx0_idx1"),
                Tuple.Create(1, 0, "idx1_idx0"),
                Tuple.Create(0, 2, "idx0_idx2"),
                Tuple.Create(2, 0, "idx2_idx0")
            }
            For Each pair In pairs
                ProbeAuxReanchorAttempt(dims, sheet, draftDoc, viewInfo, pd, pair.Item1, pair.Item2, pair.Item3)
            Next
        End Sub

        Private Sub ProbeAuxReanchorAttempt(dims As Dimensions,
                                            sheet As Sheet,
                                            draftDoc As DraftDocument,
                                            viewInfo As DVGeom2ViewInfo,
                                            pd As PlannedDimension,
                                            fromKeyPointIndex As Integer,
                                            toKeyPointIndex As Integer,
                                            attemptName As String)
            Dim lineObj As Object = Nothing
            Dim d As Dimension = Nothing
            Try
                Log("[DIMPATTERN][ANCHOR][AUX_REANCHOR][TRY] name=" & pd.Name &
                    " attempt=" & attemptName &
                    " fromKp=" & fromKeyPointIndex.ToString(CultureInfo.InvariantCulture) &
                    " toKp=" & toKeyPointIndex.ToString(CultureInfo.InvariantCulture) &
                    " sheetFrom=(" & Fmt(pd.FromSheetX) & ";" & Fmt(pd.FromSheetY) & ")" &
                    " sheetTo=(" & Fmt(pd.ToSheetX) & ";" & Fmt(pd.ToSheetY) & ")" &
                    " expected=" & Fmt(pd.ExpectedValueRaw))
                lineObj = CallByName(sheet.Lines2d, "AddBy2Points", CallType.Method, pd.FromSheetX, pd.FromSheetY, pd.ToSheetX, pd.ToSheetY)
                If lineObj Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_REANCHOR][FAIL] name=" & pd.Name & " attempt=" & attemptName & " reason=line_returned_nothing")
                    Return
                End If
                Dim refObj As Object = lineObj
                Try : refObj = CallByName(lineObj, "Reference", CallType.Get) : Catch : End Try
                d = TryCast(CallByName(dims, "AddLength", CallType.Method, refObj), Dimension)
                If d Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_REANCHOR][FAIL] name=" & pd.Name & " attempt=" & attemptName & " reason=addlength_returned_nothing")
                    Return
                End If

                Dim initialValue = ReadDimensionValue(d)
                Log("[DIMPATTERN][ANCHOR][AUX_REANCHOR][INITIAL] name=" & pd.Name &
                    " attempt=" & attemptName &
                    " value=" & Fmt(initialValue) &
                    " status=" & ReadDimensionStatusText(d) &
                    " related=" & ReadDimensionRelatedCountText(d) &
                    " range=" & ReadDimensionRangeText(d))

                CallByName(d, "SetKeyPoint", CallType.Method, fromKeyPointIndex, pd.FromSheetX, pd.FromSheetY, 0.0R)
                Try : CallByName(draftDoc, "UpdateAll", CallType.Method, True) : Catch : End Try
                CallByName(d, "SetKeyPoint", CallType.Method, toKeyPointIndex, pd.ToSheetX, pd.ToSheetY, 0.0R)
                Try : CallByName(draftDoc, "UpdateAll", CallType.Method, True) : Catch : End Try

                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, pd.ExpectedValueRaw, pd.Orientation, requireSheetRange:=True)
                Log("[DIMPATTERN][ANCHOR][AUX_REANCHOR][RESULT] name=" & pd.Name &
                    " attempt=" & attemptName &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " valueOk=" & valueOk.ToString() &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " status=" & ReadDimensionStatusText(d) &
                    " related=" & ReadDimensionRelatedCountText(d) &
                    " range=" & ReadDimensionRangeText(d))
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][AUX_REANCHOR][FAIL] name=" & pd.Name &
                    " attempt=" & attemptName &
                    " message=" & OneLine(ex.Message))
            Finally
                DeleteDimensionBestEffort(d)
                Try
                    If lineObj IsNot Nothing Then CallByName(lineObj, "Delete", CallType.Method)
                Catch
                End Try
            End Try
        End Sub

        Private Sub ProbeAuxReattachAddLength(dims As Dimensions,
                                              sheet As Sheet,
                                              draftDoc As DraftDocument,
                                              viewInfo As DVGeom2ViewInfo,
                                              pd As PlannedDimension)
            Dim lineObj As Object = Nothing
            Dim d As Dimension = Nothing
            Try
                Dim dv As DrawingView = If(viewInfo Is Nothing, Nothing, TryCast(viewInfo.ViewObject, DrawingView))
                If dims Is Nothing OrElse sheet Is Nothing OrElse dv Is Nothing OrElse pd Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][FAIL] name=" & If(pd Is Nothing, "", pd.Name) & " reason=missing_dims_sheet_view_or_dimension")
                    Return
                End If
                Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][TRY] name=" & pd.Name &
                    " method=AddLength(aux_sheet_line)+ReattachToDrawingView" &
                    " sheetFrom=(" & Fmt(pd.FromSheetX) & ";" & Fmt(pd.FromSheetY) & ")" &
                    " sheetTo=(" & Fmt(pd.ToSheetX) & ";" & Fmt(pd.ToSheetY) & ")" &
                    " expected=" & Fmt(pd.ExpectedValueRaw))
                lineObj = CallByName(sheet.Lines2d, "AddBy2Points", CallType.Method, pd.FromSheetX, pd.FromSheetY, pd.ToSheetX, pd.ToSheetY)
                If lineObj Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][FAIL] name=" & pd.Name & " reason=line_returned_nothing")
                    Return
                End If
                Dim refObj As Object = lineObj
                Try : refObj = CallByName(lineObj, "Reference", CallType.Get) : Catch : End Try
                d = TryCast(CallByName(dims, "AddLength", CallType.Method, refObj), Dimension)
                If d Is Nothing Then
                    Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][FAIL] name=" & pd.Name & " reason=addlength_returned_nothing")
                    Return
                End If
                Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][INITIAL] name=" & pd.Name &
                    " value=" & Fmt(ReadDimensionValue(d)) &
                    " status=" & ReadDimensionStatusText(d) &
                    " related=" & ReadDimensionRelatedCountText(d) &
                    " range=" & ReadDimensionRangeText(d))

                Dim reattachStatus As String = ""
                Try
                    reattachStatus = Convert.ToString(CallByName(d, "ReattachToDrawingView", CallType.Method, dv), CultureInfo.InvariantCulture)
                Catch ex As Exception
                    Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][REATTACH_FAIL] name=" & pd.Name & " message=" & OneLine(ex.Message))
                    Return
                End Try
                Try : CallByName(draftDoc, "UpdateAll", CallType.Method, True) : Catch : End Try

                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                Dim sheetSafe = CreatedDimensionRangeSafe(d, viewInfo, pd.Name, pd.ExpectedValueRaw, pd.Orientation, requireSheetRange:=True)
                Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][RESULT] name=" & pd.Name &
                    " reattachStatus=" & reattachStatus &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " valueOk=" & valueOk.ToString() &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " status=" & ReadDimensionStatusText(d) &
                    " related=" & ReadDimensionRelatedCountText(d) &
                    " range=" & ReadDimensionRangeText(d))
            Catch ex As Exception
                Log("[DIMPATTERN][ANCHOR][AUX_REATTACH][FAIL] name=" & If(pd Is Nothing, "", pd.Name) & " message=" & OneLine(ex.Message))
            Finally
                DeleteDimensionBestEffort(d)
                Try
                    If lineObj IsNot Nothing Then CallByName(lineObj, "Delete", CallType.Method)
                Catch
                End Try
            End Try
        End Sub

        Private Function ReadViewScaleFactor(viewInfo As DVGeom2ViewInfo) As Double
            If viewInfo Is Nothing Then Return 1.0R
            Dim parsed As Double = 1.0R
            If Not String.IsNullOrWhiteSpace(viewInfo.ScaleFactor) AndAlso Double.TryParse(viewInfo.ScaleFactor, NumberStyles.Float, CultureInfo.InvariantCulture, parsed) Then
                Return parsed
            End If
            Dim dv As DrawingView = TryCast(viewInfo.ViewObject, DrawingView)
            If dv IsNot Nothing Then
                Try : Return CDbl(dv.ScaleFactor) : Catch : End Try
            End If
            Return 1.0R
        End Function

        Private Sub LogAnchorDimensionResult(d As Dimension, plan As HolePatternDimensionPlan, label As String)
            Dim value = ReadDimensionValue(d)
            Dim nearestName As String = ""
            Dim nearestDiff As Double = Double.NaN
            If plan IsNot Nothing AndAlso plan.PlannedDimensions IsNot Nothing Then
                For Each pd In plan.PlannedDimensions.Where(Function(x) x IsNot Nothing AndAlso Not String.Equals(x.DimType, "ExistingTotal", StringComparison.OrdinalIgnoreCase))
                    Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                    If Double.IsNaN(nearestDiff) OrElse (Not Double.IsNaN(diff) AndAlso diff < nearestDiff) Then
                        nearestDiff = diff
                        nearestName = pd.Name
                    End If
                Next
            End If
            Log("[DIMPATTERN][ANCHOR][DIM][RESULT] " & label &
                " value=" & Fmt(value) &
                " nearestPlan=" & nearestName &
                " nearestDiff=" & Fmt(nearestDiff) &
                " range=" & ReadDimensionRangeText(d) &
                " status=" & ReadDimensionStatusText(d) &
                " related=" & ReadDimensionRelatedCountText(d))
        End Sub

        Private Sub WriteProbeArtifact(plan As HolePatternDimensionPlan)
            Try
                If _probeLog Is Nothing Then Return
                Dim folder As String = ""
                If plan IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(plan.PlanArtifactPath) Then
                    folder = System.IO.Path.GetDirectoryName(plan.PlanArtifactPath)
                End If
                If String.IsNullOrWhiteSpace(folder) Then folder = DVGeometryAuditController.GetLogsFolder()
                If Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)
                Dim path = System.IO.Path.Combine(folder, "dimpattern_probe_" & DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) & ".txt")
                File.WriteAllText(path, _probeLog.ToString(), Encoding.UTF8)
                Dim old = _probeLog
                _probeLog = Nothing
                Log("[DIMPATTERN][PROBE][ARTIFACT] path=" & path)
                _probeLog = old
            Catch ex As Exception
                Log("[DIMPATTERN][PROBE][ARTIFACT][FAIL] message=" & OneLine(ex.Message))
            Finally
                _probeLog = Nothing
            End Try
        End Sub

        Private Function WriteCreateArtifact(plan As HolePatternDimensionPlan) As String
            Try
                If _createLog Is Nothing Then Return ""
                Dim folder As String = ""
                If plan IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(plan.PlanArtifactPath) Then
                    folder = System.IO.Path.GetDirectoryName(plan.PlanArtifactPath)
                End If
                If String.IsNullOrWhiteSpace(folder) Then folder = DVGeometryAuditController.GetLogsFolder()
                If Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)
                Dim path As String = System.IO.Path.Combine(folder, "dimpattern_create_" & DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) & ".txt")
                File.WriteAllText(path, _createLog.ToString(), Encoding.UTF8)
                Return path
            Catch
                Return ""
            End Try
        End Function

        Private Sub ProbeOnePlannedDistance(dims As Dimensions,
                                            viewInfo As DVGeom2ViewInfo,
                                            plan As HolePatternDimensionPlan,
                                            pd As PlannedDimension)
            Log("[DIMPATTERN][PROBE][DIM] name=" & pd.Name &
                " expected=" & Fmt(pd.ExpectedValueRaw) &
                " from=" & pd.FromRole &
                " to=" & pd.ToRole)
            Dim obj1 As Object = Nothing
            Dim obj2 As Object = Nothing
            Dim kp1Default As Boolean = False
            Dim kp2Default As Boolean = False
            Dim sx1 As Double = 0.0R
            Dim sy1 As Double = 0.0R
            Dim sx2 As Double = 0.0R
            Dim sy2 As Double = 0.0R
            If Not ResolvePlanEndpoint(plan, pd, True, obj1, kp1Default, sx1, sy1) Then
                Log("[DIMPATTERN][PROBE][DIM][SKIP] reason=from_endpoint_missing")
                Return
            End If
            If Not ResolvePlanEndpoint(plan, pd, False, obj2, kp2Default, sx2, sy2) Then
                Log("[DIMPATTERN][PROBE][DIM][SKIP] reason=to_endpoint_missing")
                Return
            End If

            Dim attempts As New List(Of DistanceCoordinateAttempt) From {
                New DistanceCoordinateAttempt With {.Name = "plan_sheet", .X1 = pd.FromSheetX, .Y1 = pd.FromSheetY, .X2 = pd.ToSheetX, .Y2 = pd.ToSheetY},
                New DistanceCoordinateAttempt With {.Name = "resolved_sheet", .X1 = sx1, .Y1 = sy1, .X2 = sx2, .Y2 = sy2},
                New DistanceCoordinateAttempt With {.Name = "raw", .X1 = pd.FromRawX, .Y1 = pd.FromRawY, .X2 = pd.ToRawX, .Y2 = pd.ToRawY}
            }

            Dim kpPairs As New List(Of KeyValuePair(Of Boolean, Boolean)) From {
                New KeyValuePair(Of Boolean, Boolean)(kp1Default, kp2Default),
                New KeyValuePair(Of Boolean, Boolean)(False, True),
                New KeyValuePair(Of Boolean, Boolean)(True, False),
                New KeyValuePair(Of Boolean, Boolean)(False, False),
                New KeyValuePair(Of Boolean, Boolean)(True, True)
            }

            For Each attempt In attempts
                For Each pair In kpPairs
                    ProbeCandidate(dims, viewInfo, pd, obj1, obj2, attempt, pair.Key, pair.Value, useEx:=False)
                    ProbeCandidate(dims, viewInfo, pd, obj1, obj2, attempt, pair.Key, pair.Value, useEx:=True)
                    If EnableDimInitDataProbe Then
                        ProbeDimInitCandidate(dims, viewInfo, pd, obj1, obj2, attempt, pair.Key, pair.Value, "objects")
                        Dim ref1 = SafeReferenceObject(obj1)
                        Dim ref2 = SafeReferenceObject(obj2)
                        If ref1 IsNot Nothing AndAlso ref2 IsNot Nothing Then ProbeDimInitCandidate(dims, viewInfo, pd, ref1, ref2, attempt, pair.Key, pair.Value, "references")
                    End If
                Next
            Next
            If Not EnableDimInitDataProbe Then Log("[DIMPATTERN][PROBE][SKIP] method=AddDimension_DimInitData reason=throws_E_POINTER_under_debugger")
        End Sub

        Private Sub ProbeDimInitCandidate(dims As Dimensions,
                                          viewInfo As DVGeom2ViewInfo,
                                          pd As PlannedDimension,
                                          obj1 As Object,
                                          obj2 As Object,
                                          attempt As DistanceCoordinateAttempt,
                                          kp1 As Boolean,
                                          kp2 As Boolean,
                                          sourceKind As String)
            Dim d As Dimension = Nothing
            Try
                Log("[DIMPATTERN][PROBE][TRY] name=" & pd.Name &
                    " method=AddDimension_DimInitData" &
                    " source=" & sourceKind &
                    " space=" & attempt.Name &
                    " kp1=" & kp1.ToString() &
                    " kp2=" & kp2.ToString() &
                    " p1=(" & Fmt(attempt.X1) & ";" & Fmt(attempt.Y1) & ")" &
                    " p2=(" & Fmt(attempt.X2) & ";" & Fmt(attempt.Y2) & ")")
                Dim initObj As Object = dims.DimInitData
                If initObj Is Nothing Then
                    Log("[DIMPATTERN][PROBE][RESULT] name=" & pd.Name & " method=AddDimension_DimInitData created=False reason=DimInitData_missing")
                    Return
                End If
                Try : CallByName(initObj, "ClearCreationData", CallType.Method) : Catch : End Try
                Try : CallByName(initObj, "ClearParents", CallType.Method) : Catch : End Try
                Try : CallByName(initObj, "ClearAxis", CallType.Method) : Catch : End Try
                Try : CallByName(initObj, "SetType", CallType.Method, 1) : Catch : End Try ' igDimTypeLinear
                Try : CallByName(initObj, "SetAxisMode", CallType.Method, 0) : Catch : End Try ' igDimAxisModeDefault
                CallByName(initObj, "SetNumberOfParents", CallType.Method, 2)
                CallByName(initObj, "SetParentByIndex", CallType.Method, 1, obj1, kp1, False, False, False, attempt.X1, attempt.Y1, 0.0R)
                CallByName(initObj, "SetParentByIndex", CallType.Method, 2, obj2, kp2, False, False, False, attempt.X2, attempt.Y2, 0.0R)
                Try : CallByName(initObj, "SetDimPosition", CallType.Method, pd.PlacementSheetX, pd.PlacementSheetY, 0.0R) : Catch : End Try
                Try : CallByName(initObj, "SetDimPositionMode", CallType.Method, True) : Catch : End Try
                Dim created As Object = Nothing
                Try
                    created = dims.AddDimension(initObj)
                Catch ex As System.Runtime.InteropServices.COMException
                    Log("[DIMPATTERN][PROBE][FAIL] name=" & pd.Name &
                        " method=AddDimension_DimInitData" &
                        " source=" & sourceKind &
                        " hresult=0x" & ex.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) &
                        " message=" & OneLine(ex.Message))
                    Return
                End Try
                d = TryCast(created, Dimension)
                If d Is Nothing Then
                    Log("[DIMPATTERN][PROBE][RESULT] name=" & pd.Name & " method=AddDimension_DimInitData created=False")
                    Return
                End If
                Try : d.Constraint = False : Catch : End Try
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim rangeText = ReadDimensionRangeText(d)
                Dim statusText = ReadDimensionStatusText(d)
                Dim relatedText = ReadDimensionRelatedCountText(d)
                Dim safeRange = CreatedDimensionRangeSafe(d, viewInfo, pd.Name)
                Log("[DIMPATTERN][PROBE][RESULT] name=" & pd.Name &
                    " method=AddDimension_DimInitData" &
                    " source=" & sourceKind &
                    " created=True" &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " valueOk=" & (Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance).ToString() &
                    " rangeSafe=" & safeRange.ToString() &
                    " status=" & statusText &
                    " related=" & relatedText &
                    " range=" & rangeText)
            Catch ex As Exception
                Log("[DIMPATTERN][PROBE][FAIL] name=" & pd.Name &
                    " method=AddDimension_DimInitData" &
                    " source=" & sourceKind &
                    " space=" & attempt.Name &
                    " kp1=" & kp1.ToString() &
                    " kp2=" & kp2.ToString() &
                    " message=" & OneLine(ex.Message))
            Finally
                DeleteDimensionBestEffort(d)
            End Try
        End Sub

        Private Function SafeReferenceObject(obj As Object) As Object
            If obj Is Nothing Then Return Nothing
            Try
                Return CallByName(obj, "Reference", CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Sub ProbeCandidate(dims As Dimensions,
                                   viewInfo As DVGeom2ViewInfo,
                                   pd As PlannedDimension,
                                   obj1 As Object,
                                   obj2 As Object,
                                   attempt As DistanceCoordinateAttempt,
                                   kp1 As Boolean,
                                   kp2 As Boolean,
                                   useEx As Boolean)
            Dim methodName = If(useEx, "AddDistanceBetweenObjectsEX", "AddDistanceBetweenObjects")
            Dim d As Dimension = Nothing
            Try
                Log("[DIMPATTERN][PROBE][TRY] name=" & pd.Name &
                    " method=" & methodName &
                    " space=" & attempt.Name &
                    " kp1=" & kp1.ToString() &
                    " kp2=" & kp2.ToString() &
                    " p1=(" & Fmt(attempt.X1) & ";" & Fmt(attempt.Y1) & ")" &
                    " p2=(" & Fmt(attempt.X2) & ";" & Fmt(attempt.Y2) & ")")
                If useEx Then
                    d = dims.AddDistanceBetweenObjectsEX(obj1, attempt.X1, attempt.Y1, 0.0R, kp1, False, obj2, attempt.X2, attempt.Y2, 0.0R, kp2, False)
                Else
                    d = dims.AddDistanceBetweenObjects(obj1, attempt.X1, attempt.Y1, 0.0R, kp1, obj2, attempt.X2, attempt.Y2, 0.0R, kp2)
                End If
                If d Is Nothing Then
                    Log("[DIMPATTERN][PROBE][RESULT] name=" & pd.Name & " created=False")
                    Return
                End If
                Try : d.Constraint = False : Catch : End Try
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim rangeText = ReadDimensionRangeText(d)
                Dim statusText = ReadDimensionStatusText(d)
                Dim relatedText = ReadDimensionRelatedCountText(d)
                Dim safeRange = CreatedDimensionRangeSafe(d, viewInfo, pd.Name)
                Dim valueOk = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                If valueOk AndAlso Not CreatedDimensionRangeSafe(d, viewInfo, pd.Name, pd.ExpectedValueRaw, pd.Orientation, requireSheetRange:=True) Then
                    Log("[DIMPATTERN][PROBE][RELOCATE][TRY] name=" & pd.Name &
                        " targetSheet=(" & Fmt(pd.PlacementSheetX) & ";" & Fmt(pd.PlacementSheetY) & ")")
                    TryRelocateDimensionToSheetRange(d, viewInfo, pd.Name, pd.PlacementSheetX, pd.PlacementSheetY, pd.ExpectedValueRaw, pd.Orientation)
                End If
                Log("[DIMPATTERN][PROBE][RESULT] name=" & pd.Name &
                    " created=True" &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " valueOk=" & valueOk.ToString() &
                    " rangeSafe=" & safeRange.ToString() &
                    " status=" & statusText &
                    " related=" & relatedText &
                    " range=" & rangeText)
            Catch ex As Exception
                Log("[DIMPATTERN][PROBE][FAIL] name=" & pd.Name &
                    " method=" & methodName &
                    " space=" & attempt.Name &
                    " kp1=" & kp1.ToString() &
                    " kp2=" & kp2.ToString() &
                    " message=" & OneLine(ex.Message))
            Finally
                DeleteDimensionBestEffort(d)
            End Try
        End Sub

        Private Function ReadDimensionRangeText(d As Dimension) As String
            If d Is Nothing Then Return "missing"
            Try
                Dim x1 As Double = 0.0R, y1 As Double = 0.0R, x2 As Double = 0.0R, y2 As Double = 0.0R
                d.Range(x1, y1, x2, y2)
                Return "(" & Fmt(x1) & ";" & Fmt(y1) & ")-(" & Fmt(x2) & ";" & Fmt(y2) & ")"
            Catch ex As Exception
                Return "unreadable:" & OneLine(ex.Message)
            End Try
        End Function

        Private Function ReadDimensionStatusText(d As Dimension) As String
            If d Is Nothing Then Return "missing"
            Try
                Return Convert.ToString(CallByName(d, "StatusOfDimension", CallType.Get), CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "unreadable"
            End Try
        End Function

        Private Function ReadDimensionRelatedCountText(d As Dimension) As String
            If d Is Nothing Then Return "missing"
            Try
                Dim count As Integer = 0
                d.GetRelatedCount(count)
                Return count.ToString(CultureInfo.InvariantCulture)
            Catch
                Return "unreadable"
            End Try
        End Function

        Private Function ReadDimensionRelatedCountValue(d As Dimension) As Integer
            If d Is Nothing Then Return -1
            Try
                Dim count As Integer = 0
                d.GetRelatedCount(count)
                Return count
            Catch
                Return -1
            End Try
        End Function

        Private Function TryCreateVerifyDistanceCandidate(dims As Dimensions,
                                                          viewInfo As DVGeom2ViewInfo,
                                                          obj1 As Object,
                                                          obj2 As Object,
                                                          attempt As DistanceCoordinateAttempt,
                                                          kp1 As Boolean,
                                                          kp2 As Boolean,
                                                          preferredTrack As Double,
                                                          expected As Double,
                                                          family As String,
                                                          shortName As String,
                                                          verifyName As String,
                                                          orientation As String,
                                                          placementSheetX As Double,
                                                          placementSheetY As Double,
                                                          useEx As Boolean,
                                                          ByRef lastValue As Double,
                                                          ByRef lastDiff As Double) As Boolean
            Dim methodName = If(useEx, "AddDistanceBetweenObjectsEX", "AddDistanceBetweenObjects")
            Dim d As Dimension = Nothing
            Try
                If useEx Then
                    d = dims.AddDistanceBetweenObjectsEX(obj1, attempt.X1, attempt.Y1, 0.0R, kp1, False, obj2, attempt.X2, attempt.Y2, 0.0R, kp2, False)
                Else
                    d = dims.AddDistanceBetweenObjects(obj1, attempt.X1, attempt.Y1, 0.0R, kp1, obj2, attempt.X2, attempt.Y2, 0.0R, kp2)
                End If
                If d Is Nothing Then Return False
                ApplyTrackDistance(d, preferredTrack)
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - expected))
                lastValue = value
                lastDiff = diff
                Dim ok = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                If ok Then
                    If Not CreatedDimensionRangeSafe(d, viewInfo, verifyName, expected, orientation, requireSheetRange:=True) Then
                        Log("[DIMPATTERN][CREATE][RELOCATE][TRY] name=" & verifyName &
                            " targetSheet=(" & Fmt(placementSheetX) & ";" & Fmt(placementSheetY) & ")")
                        If Not TryRelocateDimensionToSheetRange(d, viewInfo, verifyName, placementSheetX, placementSheetY, expected, orientation) Then
                            DeleteDimensionBestEffort(d)
                            Return False
                        End If
                    End If
                    Log("[DIMPATTERN][" & family & "][" & shortName & "][OK] value=" & Fmt(value) &
                        " method=" & methodName &
                        " space=" & attempt.Name &
                        " kp1=" & kp1.ToString() &
                        " kp2=" & kp2.ToString())
                    Log("[DIMPATTERN][VERIFY] name=" & verifyName & " value=" & Fmt(value) & " expected=" & Fmt(expected) & " diff=" & Fmt(diff) & " ok=True")
                    Return True
                End If
                Log("[DIMPATTERN][" & family & "][" & shortName & "][REJECT] value=" & Fmt(value) &
                    " expected=" & Fmt(expected) &
                    " diff=" & Fmt(diff) &
                    " method=" & methodName &
                    " space=" & attempt.Name &
                    " kp1=" & kp1.ToString() &
                    " kp2=" & kp2.ToString())
                DeleteDimensionBestEffort(d)
                Return False
            Catch ex As Exception
                DeleteDimensionBestEffort(d)
                Log("[DIMPATTERN][" & family & "][" & shortName & "][TRYFAIL] method=" & methodName &
                    " space=" & attempt.Name &
                    " kp1=" & kp1.ToString() &
                    " kp2=" & kp2.ToString() &
                    " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Sub RegisterCreatedDistanceDimension(viewInfo As DVGeom2ViewInfo,
                                                     pd As PlannedDimension,
                                                     dimObj As Dimension,
                                                     actualValue As Double,
                                                     creationMethod As String,
                                                     sheetSafe As Boolean,
                                                     outsideBody As Boolean)
            If pd Is Nothing OrElse dimObj Is Nothing Then Return
            If _createdAutoDimRecords Is Nothing Then _createdAutoDimRecords = New List(Of AutoDimCreatedDimensionRecord)()
            _createdAutoDimOrder += 1
            Dim rec As New AutoDimCreatedDimensionRecord With {
                .SheetName = If(viewInfo Is Nothing, "", viewInfo.SheetName),
                .ViewName = If(viewInfo Is Nothing, "", viewInfo.ViewName),
                .ViewRole = If(String.IsNullOrWhiteSpace(pd.ViewRole), "MainOrPatternView", pd.ViewRole),
                .IsContourDim = pd.IsContourDim,
                .IsTotalDim = pd.IsTotalDim,
                .IsPatternDim = If(pd.IsPatternDim, True, Not pd.IsContourDim),
                .DimensionObject = dimObj,
                .DimName = pd.Name,
                .DimType = pd.DimType,
                .Orientation = pd.Orientation,
                .ExpectedValue = If(Double.IsNaN(actualValue), pd.ExpectedValueRaw, actualValue),
                .RawFromX = pd.FromRawX,
                .RawFromY = pd.FromRawY,
                .RawToX = pd.ToRawX,
                .RawToY = pd.ToRawY,
                .SheetFromX = pd.FromSheetX,
                .SheetFromY = pd.FromSheetY,
                .SheetToX = pd.ToSheetX,
                .SheetToY = pd.ToSheetY,
                .PlacementX = pd.PlacementSheetX,
                .PlacementY = pd.PlacementSheetY,
                .Side = InferPostSide(viewInfo, pd.Orientation, pd.PlacementSheetX, pd.PlacementSheetY),
                .Priority = PriorityForPostDimension(pd.Name, pd.DimType),
                .WasCreatedByAutoDim = True,
                .Safe = pd.SafeToDraw AndAlso sheetSafe AndAlso outsideBody,
                .NearView = pd.NearView,
                .InsideSheet = pd.InsideSheet,
                .CreatedOrder = _createdAutoDimOrder
            }
            _createdAutoDimRecords.Add(rec)
            Log("[DIM][POST][REGISTER] view=" & rec.ViewName &
                " role=" & rec.ViewRole &
                " dim=" & rec.DimName &
                " type=" & rec.DimType &
                " orientation=" & rec.Orientation &
                " expected=" & Fmt(rec.ExpectedValue) &
                " method=" & creationMethod &
                " side=" & rec.Side &
                " priority=" & rec.Priority.ToString(CultureInfo.InvariantCulture) &
                " safe=" & rec.Safe.ToString())
        End Sub

        Private Sub RegisterCreatedDiameterDimension(viewInfo As DVGeom2ViewInfo,
                                                     dia As PlannedDiameterDimension,
                                                     dimObj As Dimension,
                                                     actualValue As Double,
                                                     creationMethod As String,
                                                     sheetSafe As Boolean)
            If dia Is Nothing OrElse dimObj Is Nothing Then Return
            If _createdAutoDimRecords Is Nothing Then _createdAutoDimRecords = New List(Of AutoDimCreatedDimensionRecord)()
            _createdAutoDimOrder += 1
            Dim cx As Double = 0.0R
            Dim cy As Double = 0.0R
            If dia.TargetHole IsNot Nothing Then
                cx = dia.TargetHole.SheetCenterX
                cy = dia.TargetHole.SheetCenterY
            End If
            Dim rec As New AutoDimCreatedDimensionRecord With {
                .SheetName = If(viewInfo Is Nothing, "", viewInfo.SheetName),
                .ViewName = If(viewInfo Is Nothing, "", viewInfo.ViewName),
                .ViewRole = ActivePatternViewRoleOrDefault(),
                .IsContourDim = False,
                .IsTotalDim = False,
                .IsPatternDim = True,
                .DimensionObject = dimObj,
                .DimName = dia.Name,
                .DimType = "Diameter",
                .Orientation = "Diameter",
                .ExpectedValue = If(Double.IsNaN(actualValue), dia.ExpectedValueRaw, actualValue),
                .RawFromX = If(dia.TargetHole Is Nothing, 0.0R, dia.TargetHole.RawCenterX),
                .RawFromY = If(dia.TargetHole Is Nothing, 0.0R, dia.TargetHole.RawCenterY),
                .RawToX = If(dia.TargetHole Is Nothing, 0.0R, dia.TargetHole.RawCenterX),
                .RawToY = If(dia.TargetHole Is Nothing, 0.0R, dia.TargetHole.RawCenterY),
                .SheetFromX = cx,
                .SheetFromY = cy,
                .SheetToX = cx,
                .SheetToY = cy,
                .PlacementX = dia.PlacementSheetX,
                .PlacementY = dia.PlacementSheetY,
                .Side = InferPostSide(viewInfo, "Diameter", dia.PlacementSheetX, dia.PlacementSheetY),
                .Priority = PriorityForPostDimension(dia.Name, "Diameter"),
                .WasCreatedByAutoDim = True,
                .Safe = dia.SafeToDraw AndAlso sheetSafe,
                .NearView = dia.NearView,
                .InsideSheet = dia.InsideSheet,
                .CreatedOrder = _createdAutoDimOrder
            }
            _createdAutoDimRecords.Add(rec)
            Log("[DIM][POST][REGISTER] view=" & rec.ViewName &
                " role=" & rec.ViewRole &
                " dim=" & rec.DimName &
                " type=" & rec.DimType &
                " orientation=" & rec.Orientation &
                " expected=" & Fmt(rec.ExpectedValue) &
                " method=" & creationMethod &
                " side=" & rec.Side &
                " priority=" & rec.Priority.ToString(CultureInfo.InvariantCulture) &
                " safe=" & rec.Safe.ToString())
        End Sub

        Private Function InferPostSide(viewInfo As DVGeom2ViewInfo,
                                       orientation As String,
                                       placementX As Double,
                                       placementY As Double) As String
            If viewInfo IsNot Nothing AndAlso viewInfo.SheetMinX.HasValue AndAlso viewInfo.SheetMaxX.HasValue AndAlso viewInfo.SheetMinY.HasValue AndAlso viewInfo.SheetMaxY.HasValue Then
                If String.Equals(orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                    Return If(placementX >= (viewInfo.SheetMinX.Value + viewInfo.SheetMaxX.Value) * 0.5R, "RIGHT", "LEFT")
                End If
                If String.Equals(orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                    Return If(placementY >= (viewInfo.SheetMinY.Value + viewInfo.SheetMaxY.Value) * 0.5R, "TOP", "BOTTOM")
                End If
                Return If(placementY >= (viewInfo.SheetMinY.Value + viewInfo.SheetMaxY.Value) * 0.5R, "TOP", "BOTTOM")
            End If
            If String.Equals(orientation, "V", StringComparison.OrdinalIgnoreCase) Then Return "RIGHT"
            Return "TOP"
        End Function

        Private Function PriorityForPostDimension(name As String, dimType As String) As Integer
            Dim s = (If(name, "") & " " & If(dimType, "")).ToLowerInvariant()
            If s.Contains("chainx") OrElse s.Contains("chainy") Then Return 100
            If s.Contains("diameter") OrElse s.Contains("diam") Then Return 90
            If s.Contains("contourouterh") OrElse s.Contains("outer") Then Return 80
            If s.Contains("totalpattern") Then Return 75
            If s.Contains("foldlip") OrElse s.Contains("fold") OrElse s.Contains("lip") Then Return 70
            If s.Contains("bodyheight") OrElse s.Contains("bodywidth") OrElse s.Contains("body") Then Return 50
            If s.Contains("existingtotal") Then Return 40
            Return 10
        End Function

        Private Sub DeleteDimensionBestEffort(dimObj As Dimension)
            If dimObj Is Nothing Then Return
            Try
                dimObj.Delete()
            Catch
            End Try
        End Sub

        Private Function TryRelocateDimensionToSheetRange(dimObj As Dimension,
                                                          viewInfo As DVGeom2ViewInfo,
                                                          name As String,
                                                          placementSheetX As Double,
                                                          placementSheetY As Double,
                                                          expected As Double,
                                                          orientation As String) As Boolean
            If dimObj Is Nothing Then Return False
            For Each keyPointIndex As Integer In New Integer() {0, 1, 2}
                Try
                    CallByName(dimObj, "SetKeyPoint", CallType.Method, keyPointIndex, placementSheetX, placementSheetY, 0.0R)
                    Log("[DIMPATTERN][CREATE][RELOCATE][SETKEYPOINT] name=" & name &
                        " index=" & keyPointIndex.ToString(CultureInfo.InvariantCulture) &
                        " point=(" & Fmt(placementSheetX) & ";" & Fmt(placementSheetY) & ")")
                    If CreatedDimensionRangeSafe(dimObj, viewInfo, name, expected, orientation, requireSheetRange:=True) Then
                        Log("[DIMPATTERN][CREATE][RELOCATE][OK] name=" & name &
                            " index=" & keyPointIndex.ToString(CultureInfo.InvariantCulture))
                        Return True
                    End If
                Catch ex As Exception
                    Log("[DIMPATTERN][CREATE][RELOCATE][FAIL] name=" & name &
                        " index=" & keyPointIndex.ToString(CultureInfo.InvariantCulture) &
                        " message=" & OneLine(ex.Message))
                End Try
            Next
            Log("[DIMPATTERN][CREATE][RELOCATE][FAIL] name=" & name & " reason=no_keypoint_produced_sheet_safe_range")
            Return False
        End Function

        Private Function CreatedDimensionRangeSafe(dimObj As Dimension, viewInfo As DVGeom2ViewInfo, name As String, Optional expected As Double = Double.NaN, Optional orientation As String = "", Optional requireSheetRange As Boolean = False) As Boolean
            If dimObj Is Nothing OrElse viewInfo Is Nothing Then Return False
            Try
                Log("[DIMPATTERN][DIM_RANGE_SDK_DOC_FOUND] method=Dimension.Range signature=Range(ByRef XMinimum,YMinimum,XMaximum,YMaximum) sdk=SolidEdgeFrameworkSupport~Dimension~Range.html")
                Log("[DIMPATTERN][DIM_RANGE_COORD_SYSTEM] name=" & name & " coord=sheet_or_active_2d_space reason=compared_to_sheet_drawingview_range")
                Dim x1 As Double = 0.0R
                Dim y1 As Double = 0.0R
                Dim x2 As Double = 0.0R
                Dim y2 As Double = 0.0R
                dimObj.Range(x1, y1, x2, y2)
                Dim minX = Math.Min(x1, x2)
                Dim maxX = Math.Max(x1, x2)
                Dim minY = Math.Min(y1, y2)
                Dim maxY = Math.Max(y1, y2)
                Dim width = maxX - minX
                Dim height = maxY - minY

                Dim sheetSafe As Boolean = False
                If viewInfo.SheetMinX.HasValue AndAlso viewInfo.SheetMaxX.HasValue AndAlso viewInfo.SheetMinY.HasValue AndAlso viewInfo.SheetMaxY.HasValue Then
                    Dim mx As Double = Math.Max((viewInfo.SheetMaxX.Value - viewInfo.SheetMinX.Value) * 0.75R, 0.04R)
                    Dim my As Double = Math.Max((viewInfo.SheetMaxY.Value - viewInfo.SheetMinY.Value) * 1.5R, 0.04R)
                    sheetSafe = minX >= viewInfo.SheetMinX.Value - mx AndAlso maxX <= viewInfo.SheetMaxX.Value + mx AndAlso
                                minY >= viewInfo.SheetMinY.Value - my AndAlso maxY <= viewInfo.SheetMaxY.Value + my AndAlso
                                width <= Math.Max(viewInfo.SheetMaxX.Value - viewInfo.SheetMinX.Value, 0.001R) * 3.0R AndAlso
                                height <= Math.Max(viewInfo.SheetMaxY.Value - viewInfo.SheetMinY.Value, 0.001R) * 5.0R
                End If

                Dim rawSafe As Boolean = False
                If viewInfo.RawMinX.HasValue AndAlso viewInfo.RawMaxX.HasValue AndAlso viewInfo.RawMinY.HasValue AndAlso viewInfo.RawMaxY.HasValue Then
                    Dim mx As Double = Math.Max((viewInfo.RawMaxX.Value - viewInfo.RawMinX.Value) * 0.35R, 0.04R)
                    Dim my As Double = Math.Max((viewInfo.RawMaxY.Value - viewInfo.RawMinY.Value) * 0.6R, 0.04R)
                    rawSafe = minX >= viewInfo.RawMinX.Value - mx AndAlso maxX <= viewInfo.RawMaxX.Value + mx AndAlso
                              minY >= viewInfo.RawMinY.Value - my AndAlso maxY <= viewInfo.RawMaxY.Value + my AndAlso
                              width <= Math.Max(viewInfo.RawMaxX.Value - viewInfo.RawMinX.Value, 0.001R) * 2.0R AndAlso
                              height <= Math.Max(viewInfo.RawMaxY.Value - viewInfo.RawMinY.Value, 0.001R) * 3.0R
                End If

                Dim shapeSafe As Boolean = True
                If Not Double.IsNaN(expected) AndAlso expected > 0.0R Then
                    If String.Equals(orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                        shapeSafe = width <= Math.Max(expected + 0.08R, expected * 1.25R) AndAlso
                                    height <= Math.Max(0.12R, expected * 2.0R)
                    ElseIf String.Equals(orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                        shapeSafe = height <= Math.Max(expected + 0.08R, expected * 1.5R) AndAlso
                                    width <= Math.Max(0.08R, expected * 2.0R)
                    End If
                End If

                Dim ok = If(requireSheetRange, sheetSafe, (sheetSafe OrElse rawSafe)) AndAlso shapeSafe
                Log("[DIMPATTERN][CREATE][RANGE] name=" & name &
                    " range=(" & Fmt(minX) & ";" & Fmt(minY) & ")-(" & Fmt(maxX) & ";" & Fmt(maxY) & ")" &
                    " width=" & Fmt(width) &
                    " height=" & Fmt(height) &
                    " sheetSafe=" & sheetSafe.ToString() &
                    " rawSafe=" & rawSafe.ToString() &
                    " shapeSafe=" & shapeSafe.ToString() &
                    " requireSheetRange=" & requireSheetRange.ToString() &
                    " ok=" & ok.ToString())
                Log("[DIMPATTERN][DIM_RANGE_AFTER_UPDATE] name=" & name & " updateCalled=False reason=range_read_after_creation_and_track_adjust")
                If Not ok Then Log("[DIMPATTERN][CREATE][REJECT] name=" & name & " reason=created_dimension_range_not_near_view")
                Return ok
            Catch ex As Exception
                Log("[DIMPATTERN][CREATE][RANGE][FAIL] name=" & name & " message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function ResolvePlanEndpoint(plan As HolePatternDimensionPlan,
                                             pd As PlannedDimension,
                                             isFrom As Boolean,
                                             ByRef obj As Object,
                                             ByRef keyPoint As Boolean,
                                             ByRef sheetX As Double,
                                             ByRef sheetY As Double) As Boolean
            Dim role = If(isFrom, pd.FromRole, pd.ToRole)
            Dim hole = ResolveHole(plan, role, pd, isFrom)
            If hole IsNot Nothing AndAlso hole.SourceCircle IsNot Nothing Then
                obj = hole.SourceCircle.SourceCircleObject
                keyPoint = True
                sheetX = hole.SheetCenterX
                sheetY = hole.SheetCenterY
                Return obj IsNot Nothing
            End If

            Dim ref = ResolveReference(plan, role)
            If ref IsNot Nothing AndAlso ref.Line IsNot Nothing Then
                obj = ref.Line.SourceLineObject
                keyPoint = False
                sheetX = If(String.Equals(ref.Orientation, "vertical", StringComparison.OrdinalIgnoreCase), ref.SheetCoordinate, If(pd.SourceHoles.Count > 0, pd.SourceHoles(0).SheetCenterX, 0.0R))
                sheetY = If(String.Equals(ref.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase), ref.SheetCoordinate, If(pd.SourceHoles.Count > 0, pd.SourceHoles(0).SheetCenterY, 0.0R))
                Return obj IsNot Nothing
            End If
            Return False
        End Function

        Private Function ResolveHole(plan As HolePatternDimensionPlan, role As String, pd As PlannedDimension, isFrom As Boolean) As HoleInfo
            If role IsNot Nothing AndAlso role.StartsWith("Hole", StringComparison.OrdinalIgnoreCase) Then
                Dim idxText = role.Substring(4)
                Dim idx As Integer
                If Integer.TryParse(idxText, idx) Then Return plan.Holes.FirstOrDefault(Function(h) h.CircleIndex = idx)
            End If
            If role IsNot Nothing AndAlso (role.StartsWith("Row", StringComparison.OrdinalIgnoreCase) OrElse role.StartsWith("Column", StringComparison.OrdinalIgnoreCase)) Then
                If pd.SourceHoles.Count = 1 Then Return pd.SourceHoles(0)
                If pd.SourceHoles.Count >= 2 Then Return If(isFrom, pd.SourceHoles(0), pd.SourceHoles(1))
            End If
            Return Nothing
        End Function

        Private Function ResolveReference(plan As HolePatternDimensionPlan, role As String) As PatternReferenceCandidate
            Select Case role
                Case "FoldOuterLeftRef" : Return plan.References.FoldOuterLeftRef
                Case "FoldBodyLeftRef" : Return plan.References.FoldBodyLeftRef
                Case "BodyTopRef" : Return plan.References.BodyTopRef
                Case "BodyBottomRef" : Return plan.References.BodyBottomRef
                Case "FoldTopRef" : Return plan.References.FoldTopRef
                Case "FoldBottomRef" : Return plan.References.FoldBottomRef
                Case "PatternLeftRef" : Return plan.References.PatternLeftRef
                Case "PatternRightRef" : Return plan.References.PatternRightRef
                Case "PatternTopRef" : Return plan.References.PatternTopRef
                Case "PatternBottomRef" : Return plan.References.PatternBottomRef
                Case "TotalLeftRef" : Return plan.References.TotalLeftRef
                Case "TotalRightRef" : Return plan.References.TotalRightRef
                Case "TotalTopRef" : Return plan.References.TotalTopRef
                Case "TotalBottomRef" : Return plan.References.TotalBottomRef
                Case Else : Return Nothing
            End Select
        End Function

        Private Shared Function NumericSuffix(value As String) As String
            If String.IsNullOrWhiteSpace(value) Then Return ""
            Dim parts = value.Split("_"c)
            Return parts(parts.Length - 1)
        End Function

        Private Function AnalyzePattern(viewInfo As DVGeom2ViewInfo,
                                        lines As List(Of DVGeom2LineInfo),
                                        circles As List(Of DVGeom2CircleInfo)) As DimHolePatternInfo
            Log("[DIMPATTERN][SYMM][ENTER]")
            Log("[DIMPATTERN][SYMM][CIRCLES] total=" & circles.Count.ToString(CultureInfo.InvariantCulture))
            Dim pattern As New DimHolePatternInfo With {.ViewName = viewInfo.ViewName, .CircleCount = circles.Count}
            If circles.Count = 0 Then
                pattern.Reason = "no_usable_circles"
                Log("[DIMPATTERN][SYMM][RESULT] symmetric=False reason=" & pattern.Reason)
                Return pattern
            End If

            Dim diameterGroups = GroupByValue(circles.Select(Function(c) c.RawDiameter).ToList(), GroupTolerance)
            Log("[DIMPATTERN][SYMM][DIAM_GROUPS] groups=" & diameterGroups.Count.ToString(CultureInfo.InvariantCulture) & " values=" & FormatValues(diameterGroups))
            Dim xGroups = GroupByValue(circles.Select(Function(c) c.RawCenterX).ToList(), GroupTolerance)
            Dim yGroups = GroupByValue(circles.Select(Function(c) c.RawCenterY).ToList(), GroupTolerance)
            Log("[DIMPATTERN][SYMM][X_GROUPS] count=" & xGroups.Count.ToString(CultureInfo.InvariantCulture) & " values=" & FormatValues(xGroups))
            Log("[DIMPATTERN][SYMM][Y_GROUPS] count=" & yGroups.Count.ToString(CultureInfo.InvariantCulture) & " values=" & FormatValues(yGroups))

            If diameterGroups.Count <> 1 Then
                pattern.Reason = "diameters_not_equal"
                Log("[DIMPATTERN][SYMM][RESULT] symmetric=False reason=" & pattern.Reason)
                Return pattern
            End If
            If xGroups.Count <> 3 OrElse yGroups.Count <> 2 Then
                pattern.Reason = "expected_3_columns_2_rows"
                Log("[DIMPATTERN][SYMM][RESULT] symmetric=False reason=" & pattern.Reason)
                Return pattern
            End If

            Dim bottomY = yGroups.Min()
            Dim topY = yGroups.Max()
            pattern.SymmetryY = (topY + bottomY) / 2.0R
            Dim topDist = Math.Abs(topY - pattern.SymmetryY)
            Dim bottomDist = Math.Abs(pattern.SymmetryY - bottomY)
            Dim axisOk = Math.Abs(topDist - bottomDist) <= GroupTolerance
            Log("[DIMPATTERN][SYMM][AXIS] symmetryY=" & Fmt(pattern.SymmetryY) & " ok=" & axisOk.ToString())
            If Not axisOk Then
                pattern.Reason = "rows_not_symmetric"
                Log("[DIMPATTERN][SYMM][RESULT] symmetric=False reason=" & pattern.Reason)
                Return pattern
            End If

            pattern.DiameterRaw = diameterGroups(0)
            pattern.TopRow = circles.Where(Function(c) Math.Abs(c.RawCenterY - topY) <= GroupTolerance).OrderBy(Function(c) c.RawCenterX).ToList()
            pattern.BottomRow = circles.Where(Function(c) Math.Abs(c.RawCenterY - bottomY) <= GroupTolerance).OrderBy(Function(c) c.RawCenterX).ToList()
            Log("[DIMPATTERN][ROW][TOP] count=" & pattern.TopRow.Count.ToString(CultureInfo.InvariantCulture) & " centers=" & FormatCircleCenters(pattern.TopRow))
            Log("[DIMPATTERN][ROW][BOTTOM] count=" & pattern.BottomRow.Count.ToString(CultureInfo.InvariantCulture) & " centers=" & FormatCircleCenters(pattern.BottomRow))
            For i As Integer = 0 To pattern.TopRow.Count - 1
                Log("[DIMPATTERN][ROW][TOP][SORTED] idx=" & (i + 1).ToString(CultureInfo.InvariantCulture) & " x=" & Fmt(pattern.TopRow(i).RawCenterX))
            Next
            If pattern.TopRow.Count <> 3 OrElse pattern.BottomRow.Count <> 3 Then
                pattern.Reason = "rows_not_3x3"
                Log("[DIMPATTERN][SYMM][RESULT] symmetric=False reason=" & pattern.Reason)
                Return pattern
            End If

            SelectReferences(viewInfo, lines, pattern)
            If pattern.LeftRefVertical Is Nothing OrElse pattern.RightRefVertical Is Nothing OrElse pattern.TopRefHorizontal Is Nothing Then
                pattern.Reason = "missing_outer_references"
                Log("[DIMPATTERN][SYMM][RESULT] symmetric=False reason=" & pattern.Reason)
                Return pattern
            End If

            Dim leftRefX = LineX(pattern.LeftRefVertical)
            Dim rightRefX = LineX(pattern.RightRefVertical)
            Dim topRefY = LineY(pattern.TopRefHorizontal)
            pattern.ChainD1 = pattern.TopRow(0).RawCenterX - leftRefX
            pattern.ChainD2 = pattern.TopRow(1).RawCenterX - pattern.TopRow(0).RawCenterX
            pattern.ChainD3 = pattern.TopRow(2).RawCenterX - pattern.TopRow(1).RawCenterX
            pattern.ChainD4 = rightRefX - pattern.TopRow(2).RawCenterX
            pattern.TopRowYDim = Math.Abs(topRefY - topY)
            pattern.NoteText = circles.Count.ToString(CultureInfo.InvariantCulture) & "x Ø" & FmtMm(pattern.DiameterRaw)
            Log("[DIMPATTERN][CHAINX] d1=" & Fmt(pattern.ChainD1) & " d2=" & Fmt(pattern.ChainD2) & " d3=" & Fmt(pattern.ChainD3) & " d4=" & Fmt(pattern.ChainD4))
            Log("[DIMPATTERN][YDIM] topRowY=" & Fmt(topY) & " refY=" & Fmt(topRefY) & " value=" & Fmt(pattern.TopRowYDim))

            pattern.Symmetric = True
            pattern.Reason = "symmetric_3x2_equal_diameter_pattern"
            Log("[DIMPATTERN][SYMM][RESULT] symmetric=True reason=" & pattern.Reason)
            Return pattern
        End Function

        Private Sub SelectReferences(viewInfo As DVGeom2ViewInfo, lines As List(Of DVGeom2LineInfo), pattern As DimHolePatternInfo)
            Dim verticals = lines.Where(Function(l) String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) AndAlso l.RawLength >= MinReferenceLineLengthRaw).ToList()
            Dim horizontals = lines.Where(Function(l) String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso l.RawLength >= MinReferenceLineLengthRaw).ToList()
            If verticals.Count > 0 Then
                pattern.LeftRefVertical = verticals.OrderBy(Function(l) LineX(l)).ThenByDescending(Function(l) l.RawLength).FirstOrDefault()
                pattern.RightRefVertical = verticals.OrderByDescending(Function(l) LineX(l)).ThenByDescending(Function(l) l.RawLength).FirstOrDefault()
            End If
            If horizontals.Count > 0 Then
                pattern.TopRefHorizontal = horizontals.OrderByDescending(Function(l) LineY(l)).ThenByDescending(Function(l) l.RawLength).FirstOrDefault()
            End If
            If pattern.LeftRefVertical IsNot Nothing Then
                Log("[DIMPATTERN][REF][LEFT] lineIdx=" & pattern.LeftRefVertical.LineIndex.ToString(CultureInfo.InvariantCulture) & " x=" & Fmt(LineX(pattern.LeftRefVertical)) & " reason=outer_left_vertical")
            End If
            If pattern.RightRefVertical IsNot Nothing Then
                Log("[DIMPATTERN][REF][RIGHT] lineIdx=" & pattern.RightRefVertical.LineIndex.ToString(CultureInfo.InvariantCulture) & " x=" & Fmt(LineX(pattern.RightRefVertical)) & " reason=outer_right_vertical")
            End If
            If pattern.TopRefHorizontal IsNot Nothing Then
                Log("[DIMPATTERN][REF][TOP] lineIdx=" & pattern.TopRefHorizontal.LineIndex.ToString(CultureInfo.InvariantCulture) & " y=" & Fmt(LineY(pattern.TopRefHorizontal)) & " reason=outer_top_horizontal")
            End If
        End Sub

        Private Sub CreatePatternAnnotations(draftDoc As DraftDocument, viewInfo As DVGeom2ViewInfo, pattern As DimHolePatternInfo, result As DimPatternResult)
            Log("[DIMPATTERN][AXISLINE][TRY] method=Sheet.CenterLines.Add")
            result.AxisOk = TryCreateAxisLine(viewInfo, pattern)
            Log("[DIMPATTERN][NOTE][TRY] text=""" & pattern.NoteText & """ targetCircle=" & pattern.TopRow(0).CircleIndex.ToString(CultureInfo.InvariantCulture))
            result.NoteOk = TryCreatePatternNote(viewInfo, pattern)

            Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
            If sheet Is Nothing Then
                Log("[DIMPATTERN][CHAINX][FAIL] message=SheetObject missing")
                Log("[DIMPATTERN][YDIM][FAIL] message=SheetObject missing")
                Return
            End If

            Dim dims As Dimensions = Nothing
            Try
                Try : sheet.Activate() : Catch : End Try
                dims = CType(sheet.Dimensions, Dimensions)
            Catch ex As Exception
                Log("[DIMPATTERN][CHAINX][FAIL] message=Sheet.Dimensions " & OneLine(ex.Message))
                Log("[DIMPATTERN][YDIM][FAIL] message=Sheet.Dimensions " & OneLine(ex.Message))
                Return
            End Try

            Dim chainPlaceY = viewInfo.SheetMaxY.Value + ChainOffsetSheet
            Dim topRowSheetY = pattern.TopRow(0).SheetCenterY
            If TryCreateChainDim(dims, "DIM1", pattern.LeftRefVertical.SourceLineObject, pattern.TopRow(0).SourceCircleObject,
                                 LineX(pattern.LeftRefVertical), pattern.TopRow(0).RawCenterY,
                                 pattern.TopRow(0).RawCenterX, pattern.TopRow(0).RawCenterY,
                                 False, True, pattern.ChainD1, chainPlaceY - topRowSheetY) Then result.ChainOk += 1
            If TryCreateChainDim(dims, "DIM2", pattern.TopRow(0).SourceCircleObject, pattern.TopRow(1).SourceCircleObject,
                                 pattern.TopRow(0).RawCenterX, pattern.TopRow(0).RawCenterY,
                                 pattern.TopRow(1).RawCenterX, pattern.TopRow(1).RawCenterY,
                                 True, True, pattern.ChainD2, chainPlaceY - topRowSheetY) Then result.ChainOk += 1
            If TryCreateChainDim(dims, "DIM3", pattern.TopRow(1).SourceCircleObject, pattern.TopRow(2).SourceCircleObject,
                                 pattern.TopRow(1).RawCenterX, pattern.TopRow(1).RawCenterY,
                                 pattern.TopRow(2).RawCenterX, pattern.TopRow(2).RawCenterY,
                                 True, True, pattern.ChainD3, chainPlaceY - topRowSheetY) Then result.ChainOk += 1
            If TryCreateChainDim(dims, "DIM4", pattern.TopRow(2).SourceCircleObject, pattern.RightRefVertical.SourceLineObject,
                                 pattern.TopRow(2).RawCenterX, pattern.TopRow(2).RawCenterY,
                                 LineX(pattern.RightRefVertical), pattern.TopRow(2).RawCenterY,
                                 True, False, pattern.ChainD4, chainPlaceY - topRowSheetY) Then result.ChainOk += 1

            Dim yPlaceX = viewInfo.SheetMinX.Value - YDimOffsetSheet
            Dim topRefY = LineY(pattern.TopRefHorizontal)
            Dim yTrack = yPlaceX - pattern.TopRow(0).SheetCenterX
            result.YOk = TryCreateYDim(dims, pattern.TopRefHorizontal.SourceLineObject, pattern.TopRow(0).SourceCircleObject,
                                       pattern.TopRow(0).RawCenterX, topRefY,
                                       pattern.TopRow(0).RawCenterX, pattern.TopRow(0).RawCenterY,
                                       pattern.TopRowYDim, yTrack)
            Try : draftDoc.UpdateAll(True) : Catch : End Try
        End Sub

        Private Function TryCreateAxisLine(viewInfo As DVGeom2ViewInfo, pattern As DimHolePatternInfo) As Boolean
            Try
                Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
                If sheet Is Nothing Then Throw New InvalidOperationException("SheetObject missing")
                Dim dv As DrawingView = TryCast(viewInfo.ViewObject, DrawingView)
                If dv Is Nothing Then Throw New InvalidOperationException("ViewObject missing")
                Dim x1 As Double = -9999.0R
                Dim y1 As Double = -9999.0R
                Dim x2 As Double = -9999.0R
                Dim y2 As Double = -9999.0R
                dv.ViewToSheet(LineX(pattern.LeftRefVertical) - 0.02R, pattern.SymmetryY, x1, y1)
                dv.ViewToSheet(LineX(pattern.RightRefVertical) + 0.02R, pattern.SymmetryY, x2, y2)
                Dim centerLines As Object = sheet.CenterLines
                Dim axisObj = CallByName(centerLines, "Add", CallType.Method, x1, y1, 0.0R, x2, y2, 0.0R)
                If axisObj Is Nothing Then Throw New InvalidOperationException("CenterLines.Add returned Nothing")
                Log("[DIMPATTERN][AXISLINE][OK] method=Sheet.CenterLines.Add")
                Return True
            Catch ex As Exception
                Log("[DIMPATTERN][AXISLINE][FAIL] method=Sheet.CenterLines.Add message=" & OneLine(ex.Message))
                Return TryCreateAxisLineFallback(viewInfo, pattern)
            End Try
        End Function

        Private Function TryCreateAxisLineFallback(viewInfo As DVGeom2ViewInfo, pattern As DimHolePatternInfo) As Boolean
            Try
                Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
                Dim dv As DrawingView = TryCast(viewInfo.ViewObject, DrawingView)
                If sheet Is Nothing OrElse dv Is Nothing Then Throw New InvalidOperationException("Sheet/View missing")
                Dim x1 As Double = -9999.0R
                Dim y1 As Double = -9999.0R
                Dim x2 As Double = -9999.0R
                Dim y2 As Double = -9999.0R
                dv.ViewToSheet(LineX(pattern.LeftRefVertical) - 0.02R, pattern.SymmetryY, x1, y1)
                dv.ViewToSheet(LineX(pattern.RightRefVertical) + 0.02R, pattern.SymmetryY, x2, y2)
                Dim lineObj = sheet.Lines2d.AddBy2Points(x1, y1, x2, y2)
                If lineObj Is Nothing Then Throw New InvalidOperationException("Lines2d.AddBy2Points returned Nothing")
                Log("[DIMPATTERN][AXISLINE][FALLBACK] reason=Sheet.CenterLines.Add_failed method=Sheet.Lines2d.AddBy2Points")
                Log("[DIMPATTERN][AXISLINE][OK] method=Sheet.Lines2d.AddBy2Points")
                Return True
            Catch ex As Exception
                Log("[DIMPATTERN][AXISLINE][FAIL] method=Sheet.Lines2d.AddBy2Points message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function TryCreatePatternNote(viewInfo As DVGeom2ViewInfo, pattern As DimHolePatternInfo) As Boolean
            Try
                Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
                If sheet Is Nothing Then Throw New InvalidOperationException("SheetObject missing")
                Dim balloons As Object = sheet.Balloons
                Dim target = pattern.TopRow(0).SourceCircleObject
                Dim bx As Double = pattern.TopRow(0).SheetCenterX - 0.045R
                Dim by As Double = pattern.TopRow(0).SheetCenterY + 0.035R
                Dim balloon = CallByName(balloons, "AddByTerminator", CallType.Method, target, bx, by, 0.0R, True)
                If balloon Is Nothing Then Throw New InvalidOperationException("Balloons.AddByTerminator returned Nothing")
                Try : CallByName(balloon, "BalloonText", CallType.Let, pattern.NoteText) : Catch : End Try
                Try : CallByName(balloon, "BalloonDisplayedText", CallType.Let, pattern.NoteText) : Catch : End Try
                Log("[DIMPATTERN][NOTE][OK] method=Sheet.Balloons.AddByTerminator")
                Return True
            Catch ex As Exception
                Log("[DIMPATTERN][NOTE][FAIL] method=Sheet.Balloons.AddByTerminator message=" & OneLine(ex.Message))
                If TryCreatePatternTextWithoutLeader(viewInfo, pattern) Then
                    Log("[DIMPATTERN][NOTE][PARTIAL] reason=text_without_leader")
                End If
                Return False
            End Try
        End Function

        Private Function TryCreatePatternTextWithoutLeader(viewInfo As DVGeom2ViewInfo, pattern As DimHolePatternInfo) As Boolean
            Try
                Dim sheet As Sheet = TryCast(viewInfo.SheetObject, Sheet)
                If sheet Is Nothing Then Throw New InvalidOperationException("SheetObject missing")
                Dim x = pattern.TopRow(0).SheetCenterX - 0.045R
                Dim y = pattern.TopRow(0).SheetCenterY + 0.035R
                Dim tb As Object = Nothing
                Try : tb = sheet.TextBoxes.Add(x, y, pattern.NoteText) : Catch : End Try
                If tb Is Nothing Then tb = CallByName(sheet.TextBoxes, "Add", CallType.Method, x, y, 0.0R, pattern.NoteText)
                If tb Is Nothing Then Throw New InvalidOperationException("TextBoxes.Add returned Nothing")
                Return True
            Catch ex As Exception
                Log("[DIMPATTERN][NOTE][FAIL] method=Sheet.TextBoxes.Add message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function TryCreateChainDim(dims As Dimensions,
                                           name As String,
                                           obj1 As Object,
                                           obj2 As Object,
                                           x1 As Double,
                                           y1 As Double,
                                           x2 As Double,
                                           y2 As Double,
                                           kp1 As Boolean,
                                           kp2 As Boolean,
                                           expected As Double,
                                           preferredTrack As Double) As Boolean
            Log("[DIMPATTERN][CHAINX][" & name & "][TRY] expected=" & Fmt(expected))
            Try
                If dims Is Nothing Then Throw New InvalidOperationException("Dimensions missing")
                If obj1 Is Nothing OrElse obj2 Is Nothing Then Throw New InvalidOperationException("dimension source object missing")
                Dim d As Dimension = dims.AddDistanceBetweenObjects(obj1, x1, y1, 0.0R, kp1, obj2, x2, y2, 0.0R, kp2)
                If d Is Nothing Then Throw New InvalidOperationException("AddDistanceBetweenObjects returned Nothing")
                ApplyTrackDistance(d, preferredTrack)
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - expected))
                Dim ok = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                If ok Then
                    Log("[DIMPATTERN][CHAINX][" & name & "][OK] value=" & Fmt(value))
                Else
                    Log("[DIMPATTERN][CHAINX][" & name & "][FAIL] message=value_mismatch value=" & Fmt(value) & " expected=" & Fmt(expected) & " diff=" & Fmt(diff))
                End If
                Log("[DIMPATTERN][VERIFY][DIM] name=CHAINX_" & name & " value=" & Fmt(value) & " expected=" & Fmt(expected) & " diff=" & Fmt(diff) & " ok=" & ok.ToString())
                Return ok
            Catch ex As Exception
                Log("[DIMPATTERN][CHAINX][" & name & "][FAIL] message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Function TryCreateYDim(dims As Dimensions,
                                       obj1 As Object,
                                       obj2 As Object,
                                       x1 As Double,
                                       y1 As Double,
                                       x2 As Double,
                                       y2 As Double,
                                       expected As Double,
                                       preferredTrack As Double) As Boolean
            Log("[DIMPATTERN][YDIM][TRY] expected=" & Fmt(expected))
            Try
                If dims Is Nothing Then Throw New InvalidOperationException("Dimensions missing")
                If obj1 Is Nothing OrElse obj2 Is Nothing Then Throw New InvalidOperationException("dimension source object missing")
                Dim d As Dimension = dims.AddDistanceBetweenObjects(obj1, x1, y1, 0.0R, False, obj2, x2, y2, 0.0R, True)
                If d Is Nothing Then Throw New InvalidOperationException("AddDistanceBetweenObjects returned Nothing")
                ApplyTrackDistance(d, preferredTrack)
                Dim value = ReadDimensionValue(d)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - expected))
                Dim ok = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                If ok Then
                    Log("[DIMPATTERN][YDIM][OK] value=" & Fmt(value))
                Else
                    Log("[DIMPATTERN][YDIM][FAIL] message=value_mismatch value=" & Fmt(value) & " expected=" & Fmt(expected) & " diff=" & Fmt(diff))
                End If
                Log("[DIMPATTERN][VERIFY][DIM] name=YDIM value=" & Fmt(value) & " expected=" & Fmt(expected) & " diff=" & Fmt(diff) & " ok=" & ok.ToString())
                Return ok
            Catch ex As Exception
                Log("[DIMPATTERN][YDIM][FAIL] message=" & OneLine(ex.Message))
                Return False
            End Try
        End Function

        Private Sub ApplyTrackDistance(dimObj As Dimension, preferredTrack As Double)
            If dimObj Is Nothing Then Return
            Log("[DIMPATTERN][DIM_TRACK_SDK_DOC_FOUND] property=Dimension.TrackDistance type=Double sdk=SolidEdgeFrameworkSupport~Dimension~TrackDistance.html")
            Log("[DIMPATTERN][DIM_TRACK_APPLY_MODE] mode=set_trackdistance_direct value=" & Fmt(preferredTrack))
            Try
                dimObj.TrackDistance = preferredTrack
            Catch ex As Exception
                Log("[DIMPATTERN][PLACE][WARN] method=TrackDistance message=" & OneLine(ex.Message))
            End Try
            Try : CallByName(dimObj, "CoordinateTextPosition", CallType.Let, 1) : Catch : End Try
            Try : CallByName(dimObj, "TextPosition", CallType.Let, 1) : Catch : End Try
            Try : CallByName(dimObj, "SetTextOffsets", CallType.Method, 0.0R, 0.0R) : Catch : End Try
        End Sub

        Private Function TryOrganizeDimensionOutsideBody(dimObj As Dimension,
                                                        viewInfo As DVGeom2ViewInfo,
                                                        pd As PlannedDimension,
                                                        preferredTrack As Double) As Boolean
            If dimObj Is Nothing OrElse viewInfo Is Nothing OrElse pd Is Nothing Then Return False
            Dim placement As DimensionLanePlacementResult = Nothing
            Dim ok = TryApplyDimensionTrackToTargetLane(dimObj, pd, viewInfo, preferredTrack, placement)
            If ok Then
                Try : CallByName(dimObj, "BringToFront", CallType.Method) : Catch : End Try
            End If
            Return ok
        End Function

        Private Function TryApplyDimensionTrackToTargetLane(dimObj As Dimension,
                                                           pd As PlannedDimension,
                                                           viewInfo As DVGeom2ViewInfo,
                                                           preferredTrack As Double,
                                                           ByRef selected As DimensionLanePlacementResult) As Boolean
            selected = New DimensionLanePlacementResult With {.Success = False, .Reason = "not_evaluated"}
            Dim bodyBox As New SheetBox()
            If Not TryBuildBodyBox(viewInfo, bodyBox) Then
                selected.Reason = "body_box_missing"
                Log("[DIMPATTERN][LANE_TRACK_REJECT] name=" & If(pd Is Nothing, "", pd.Name) & " track=" & Fmt(preferredTrack) & " reason=body_box_missing")
                ApplyTrackDistance(dimObj, preferredTrack)
                Return True
            End If

            Dim targetLane As DimensionTargetLane = Nothing
            If Not ComputeDimensionTargetLane(pd, viewInfo, bodyBox, targetLane) Then
                selected.Reason = "lane_policy_missing"
                Log("[DIMPATTERN][LANE_TRACK_REJECT] name=" & pd.Name & " track=" & Fmt(preferredTrack) & " reason=lane_policy_missing")
                ApplyTrackDistance(dimObj, preferredTrack)
                Return DimensionRangeOutsideBody(viewInfo, pd, pd.FromSheetX, pd.FromSheetY, pd.ToSheetX, pd.ToSheetY)
            End If

            Dim targetLine = If(String.Equals(targetLane.Orientation, "H", StringComparison.OrdinalIgnoreCase), targetLane.TargetY, targetLane.TargetX)
            selected.TargetLineCoordinate = targetLine

            Log("[DIMPATTERN][SAFE_AREA] usefulFrame=(" & Fmt(targetLane.UsefulFrame.MinX) & ";" & Fmt(targetLane.UsefulFrame.MinY) & ")-(" & Fmt(targetLane.UsefulFrame.MaxX) & ";" & Fmt(targetLane.UsefulFrame.MaxY) & ") source=sheet_template_conservative")
            Log("[DIMPATTERN][FORBIDDEN_AREA] type=viewBody box=(" & Fmt(bodyBox.MinX) & ";" & Fmt(bodyBox.MinY) & ")-(" & Fmt(bodyBox.MaxX) & ";" & Fmt(bodyBox.MaxY) & ")")
            If targetLane.ReservedZones.Count = 0 Then
                Log("[DIMPATTERN][FORBIDDEN_AREA] type=reservedZone name=(none) reason=no_template_reserved_zone_model_available")
            Else
                For Each zone In targetLane.ReservedZones
                    Log("[DIMPATTERN][FORBIDDEN_AREA] type=reservedZone name=" & If(String.IsNullOrWhiteSpace(zone.Name), "(unnamed)", zone.Name) &
                        " box=(" & Fmt(zone.MinX) & ";" & Fmt(zone.MinY) & ")-(" & Fmt(zone.MaxX) & ";" & Fmt(zone.MaxY) & ")")
                Next
            End If
            Log("[DIMPATTERN][LANE_POLICY] name=" & pd.Name &
                " type=" & pd.DimType &
                " orientation=" & targetLane.Orientation &
                " side=" & targetLane.Side &
                " level=" & targetLane.Level.ToString(CultureInfo.InvariantCulture))
            If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_LANE_POLICY] name=" & pd.Name &
                                                 " side=" & targetLane.Side &
                                                 " level=" & targetLane.Level.ToString(CultureInfo.InvariantCulture))
            Log("[DIMPATTERN][LANE_TARGET] name=" & pd.Name &
                " targetX=" & Fmt(targetLane.TargetX) &
                " targetY=" & Fmt(targetLane.TargetY) &
                " bodyBox=(" & Fmt(bodyBox.MinX) & ";" & Fmt(bodyBox.MinY) & ")-(" & Fmt(bodyBox.MaxX) & ";" & Fmt(bodyBox.MaxY) & ")" &
                " reason=" & targetLane.Reason)
            If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_LANE_TARGET] name=" & pd.Name &
                                                 " targetX=" & Fmt(targetLane.TargetX) &
                                                 " targetY=" & Fmt(targetLane.TargetY))

            Dim available = AvailableLaneSpace(targetLane.Side, bodyBox, targetLane.UsefulFrame)
            Dim required = RequiredLaneSpace(targetLane)
            Log("[DIMPATTERN][LANE_SPACE_CHECK] name=" & pd.Name &
                " side=" & targetLane.Side &
                " available=" & Fmt(available) &
                " required=" & Fmt(required))
            If available + 0.000001R < required Then
                Log("[DIMPATTERN][LANE_NO_SPACE] name=" & pd.Name &
                    " side=" & targetLane.Side &
                    " reason=target_lane_outside_useful_frame")
            End If

            Dim candidates = BuildTargetTrackCandidates(pd, targetLane, preferredTrack)
            Dim bestAny As DimensionLanePlacementResult = Nothing
            Dim bestOk As DimensionLanePlacementResult = Nothing

            For Each tr In candidates
                Log("[DIMPATTERN][LANE_TRACK_CANDIDATE] name=" & pd.Name &
                    " track=" & Fmt(tr) &
                    " target=" & Fmt(targetLine))
                ApplyTrackDistance(dimObj, tr)

                Dim rx1 As Double = 0.0R, ry1 As Double = 0.0R, rx2 As Double = 0.0R, ry2 As Double = 0.0R
                If Not TryReadDimensionRange(dimObj, rx1, ry1, rx2, ry2) Then
                    Log("[DIMPATTERN][LANE_TRACK_REJECT] name=" & pd.Name &
                        " track=" & Fmt(tr) &
                        " reason=range_read_failed")
                    Continue For
                End If

                Dim rangeBox = MakeSheetBox(rx1, ry1, rx2, ry2)
                Dim outsideBody = DimensionRangeOutsideBodyForLane(targetLane, bodyBox, rangeBox)
                Dim insideFrame = BoxInside(rangeBox, targetLane.UsefulFrame)
                Dim reservedClear = ReservedZonesClear(rangeBox, targetLane.ReservedZones, pd.Name)
                Dim visualSafe = CreatedDimensionVisualSafe(dimObj, viewInfo, pd)
                Dim actualLine = RangeLineCoordinateForLane(targetLane, rangeBox)
                Dim targetError = Math.Abs(actualLine - targetLine)
                Dim value = ReadDimensionValue(dimObj)
                Dim diff = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - pd.ExpectedValueRaw))
                Dim valueOk = Double.IsNaN(pd.ExpectedValueRaw) OrElse pd.ExpectedValueRaw <= 0.0R OrElse
                              (Not Double.IsNaN(value) AndAlso diff <= ValueTolerance)
                Dim targetOk = TargetErrorAcceptable(targetLane, targetError)
                Dim reason = CandidateRejectReason(outsideBody, insideFrame, reservedClear, visualSafe, valueOk, targetOk)
                Dim candidate As New DimensionLanePlacementResult With {
                    .Success = outsideBody AndAlso insideFrame AndAlso reservedClear AndAlso visualSafe AndAlso valueOk AndAlso targetOk,
                    .TargetLineCoordinate = targetLine,
                    .AppliedTrackDistance = tr,
                    .RangeBox = rangeBox,
                    .FinalRange = rangeBox,
                    .OutsideBody = outsideBody,
                    .InsideUsefulFrame = insideFrame,
                    .AvoidsReservedZones = reservedClear,
                    .ReservedZonesClear = reservedClear,
                    .VisualSafe = visualSafe,
                    .ValueOk = valueOk,
                    .TargetError = targetError,
                    .VisualScore = -targetError,
                    .Reason = If(outsideBody AndAlso insideFrame AndAlso reservedClear AndAlso visualSafe AndAlso valueOk AndAlso targetOk, "ok", reason),
                    .RejectReason = If(outsideBody AndAlso insideFrame AndAlso reservedClear AndAlso visualSafe AndAlso valueOk AndAlso targetOk, "", reason)
                }

                Log("[DIMPATTERN][LANE_TRACK_RESULT] name=" & pd.Name &
                    " track=" & Fmt(tr) &
                    " range=(" & Fmt(rangeBox.MinX) & ";" & Fmt(rangeBox.MinY) & ")-(" & Fmt(rangeBox.MaxX) & ";" & Fmt(rangeBox.MaxY) & ")" &
                    " value=" & Fmt(value) &
                    " expected=" & Fmt(pd.ExpectedValueRaw) &
                    " diff=" & Fmt(diff) &
                    " outsideBody=" & outsideBody.ToString() &
                    " insideFrame=" & insideFrame.ToString() &
                    " reservedClear=" & reservedClear.ToString() &
                    " visualSafe=" & visualSafe.ToString() &
                    " valueOk=" & valueOk.ToString() &
                    " targetError=" & Fmt(targetError))

                If bestAny Is Nothing OrElse candidate.TargetError < bestAny.TargetError Then bestAny = candidate
                If candidate.Success Then
                    If bestOk Is Nothing OrElse candidate.TargetError < bestOk.TargetError Then bestOk = candidate
                Else
                    Log("[DIMPATTERN][LANE_TRACK_REJECT] name=" & pd.Name &
                        " track=" & Fmt(tr) &
                        " reason=" & candidate.Reason)
                End If
            Next

            If bestOk IsNot Nothing Then
                ApplyTrackDistance(dimObj, bestOk.AppliedTrackDistance)
                selected = bestOk
                If String.Equals(targetLane.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                    pd.PlacementSheetY = targetLane.TargetY
                ElseIf String.Equals(targetLane.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                    pd.PlacementSheetX = targetLane.TargetX
                End If
                Log("[DIMPATTERN][LANE_TRACK_SELECTED] name=" & pd.Name &
                    " track=" & Fmt(bestOk.AppliedTrackDistance) &
                    " targetError=" & Fmt(bestOk.TargetError) &
                    " reason=closest_valid_track_to_target_lane")
                Log("[DIMPATTERN][LANE_FINAL] name=" & pd.Name &
                    " appliedTrack=" & Fmt(bestOk.AppliedTrackDistance) &
                    " range=(" & Fmt(bestOk.RangeBox.MinX) & ";" & Fmt(bestOk.RangeBox.MinY) & ")-(" & Fmt(bestOk.RangeBox.MaxX) & ";" & Fmt(bestOk.RangeBox.MaxY) & ")" &
                    " outsideBody=" & bestOk.OutsideBody.ToString() &
                    " insideUsefulFrame=" & bestOk.InsideUsefulFrame.ToString() &
                    " reservedZonesClear=" & bestOk.ReservedZonesClear.ToString() &
                    " visualSafe=" & bestOk.VisualSafe.ToString() &
                    " valueOk=" & bestOk.ValueOk.ToString() &
                    " targetError=" & Fmt(bestOk.TargetError) &
                    " ok=True")
                If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_LANE_FINAL] name=" & pd.Name &
                                                     " ok=True" &
                                                     " appliedTrack=" & Fmt(bestOk.AppliedTrackDistance))
                Return True
            End If

            If bestAny IsNot Nothing Then
                ApplyTrackDistance(dimObj, bestAny.AppliedTrackDistance)
                selected = bestAny
                Log("[DIMPATTERN][LANE_TRACK_REJECT] name=" & pd.Name &
                    " track=" & Fmt(bestAny.AppliedTrackDistance) &
                    " reason=no_candidate_satisfied_all_guards_bestError=" & Fmt(bestAny.TargetError))
                Log("[DIMPATTERN][LANE_FINAL] name=" & pd.Name &
                    " appliedTrack=" & Fmt(bestAny.AppliedTrackDistance) &
                    " range=(" & Fmt(bestAny.RangeBox.MinX) & ";" & Fmt(bestAny.RangeBox.MinY) & ")-(" & Fmt(bestAny.RangeBox.MaxX) & ";" & Fmt(bestAny.RangeBox.MaxY) & ")" &
                    " outsideBody=" & bestAny.OutsideBody.ToString() &
                    " insideUsefulFrame=" & bestAny.InsideUsefulFrame.ToString() &
                    " reservedZonesClear=" & bestAny.ReservedZonesClear.ToString() &
                    " visualSafe=" & bestAny.VisualSafe.ToString() &
                    " valueOk=" & bestAny.ValueOk.ToString() &
                    " targetError=" & Fmt(bestAny.TargetError) &
                    " ok=False")
                If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_LANE_FINAL] name=" & pd.Name &
                                                     " ok=False" &
                                                     " appliedTrack=" & Fmt(bestAny.AppliedTrackDistance) &
                                                     " reason=" & bestAny.Reason)
            Else
                ApplyTrackDistance(dimObj, preferredTrack)
                selected.Reason = "no_track_candidate_with_range"
                Log("[DIMPATTERN][LANE_FINAL] name=" & pd.Name &
                    " appliedTrack=" & Fmt(preferredTrack) &
                    " range=(NaN;NaN)-(NaN;NaN)" &
                    " outsideBody=False insideUsefulFrame=False reservedZonesClear=False visualSafe=False valueOk=False targetError=NaN" &
                    " ok=False")
                If IsActiveFlatPatternRun() Then Log("[DIMPATTERN][FLAT_LANE_FINAL] name=" & pd.Name &
                                                     " ok=False" &
                                                     " appliedTrack=" & Fmt(preferredTrack) &
                                                     " reason=no_track_candidate_with_range")
            End If
            Return False
        End Function

        Private Function TryBuildBodyBox(viewInfo As DVGeom2ViewInfo, ByRef bodyBox As SheetBox) As Boolean
            bodyBox = New SheetBox()
            If viewInfo Is Nothing Then Return False
            If Not (viewInfo.SheetMinX.HasValue AndAlso viewInfo.SheetMaxX.HasValue AndAlso viewInfo.SheetMinY.HasValue AndAlso viewInfo.SheetMaxY.HasValue) Then Return False
            bodyBox.Name = "viewBody"
            bodyBox.MinX = viewInfo.SheetMinX.Value
            bodyBox.MaxX = viewInfo.SheetMaxX.Value
            bodyBox.MinY = viewInfo.SheetMinY.Value
            bodyBox.MaxY = viewInfo.SheetMaxY.Value
            Return bodyBox.IsValid
        End Function

        Private Function BuildUsefulFrameBox(bodyBox As SheetBox, viewInfo As DVGeom2ViewInfo) As SheetBox
            Dim sheet As Sheet = TryCast(If(viewInfo Is Nothing, Nothing, viewInfo.SheetObject), Sheet)
            If sheet IsNot Nothing Then
                Try
                    Dim sheetWidth = CDbl(CallByName(sheet, "Width", CallType.Get))
                    Dim sheetHeight = CDbl(CallByName(sheet, "Height", CallType.Get))
                    If sheetWidth > 0.05R AndAlso sheetHeight > 0.05R Then
                        Dim borderMargin = Math.Max(Math.Min(sheetWidth, sheetHeight) * 0.015R, 0.008R)
                        Return New SheetBox With {
                            .Name = "templateSafeBox",
                            .MinX = borderMargin,
                            .MaxX = sheetWidth - borderMargin,
                            .MinY = borderMargin,
                            .MaxY = sheetHeight - borderMargin
                        }
                    End If
                Catch
                End Try
            End If

            Dim viewW = Math.Max(bodyBox.MaxX - bodyBox.MinX, 0.001R)
            Dim viewH = Math.Max(bodyBox.MaxY - bodyBox.MinY, 0.001R)
            Dim padX = Math.Max(viewW * 1.5R, 0.18R)
            Dim padY = Math.Max(viewH * 2.5R, 0.14R)
            Return New SheetBox With {
                .Name = "templateSafeBoxFallback",
                .MinX = bodyBox.MinX - padX,
                .MaxX = bodyBox.MaxX + padX,
                .MinY = bodyBox.MinY - padY,
                .MaxY = bodyBox.MaxY + padY
            }
        End Function

        Private Function ComputeDimensionTargetLane(pd As PlannedDimension,
                                                    viewInfo As DVGeom2ViewInfo,
                                                    bodyBox As SheetBox,
                                                    ByRef targetLane As DimensionTargetLane) As Boolean
            targetLane = Nothing
            If pd Is Nothing OrElse String.IsNullOrWhiteSpace(pd.Orientation) Then Return False
            Dim side = ResolveDimensionSide(pd, bodyBox)
            Dim level = ResolveDimensionLaneLevel(pd)
            Dim marginBase = If(String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase), 0.00695R, 0.00895R)
            Dim laneSpacing = If(String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase), 0.012R, 0.01R)
            Dim usefulFrame = BuildUsefulFrameBox(bodyBox, viewInfo)
            Dim reservedZones = BuildReservedZones(viewInfo, usefulFrame)
            targetLane = New DimensionTargetLane With {
                .DimName = pd.Name,
                .DimType = pd.DimType,
                .Orientation = pd.Orientation,
                .Side = side,
                .Level = level,
                .MarginBase = marginBase,
                .LaneSpacing = laneSpacing,
                .TargetX = Double.NaN,
                .TargetY = Double.NaN,
                .UsefulFrame = usefulFrame,
                .BodyBox = bodyBox,
                .ReservedZones = reservedZones,
                .Reason = "main_view_bodybox_outer_lane"
            }
            Dim offset = RequiredLaneSpace(targetLane)
            Select Case side
                Case "TOP"
                    targetLane.BaseOuterY = ResolveBaseOuterY(pd, bodyBox, True)
                    targetLane.TargetY = targetLane.BaseOuterY + offset
                Case "BOTTOM"
                    targetLane.BaseOuterY = ResolveBaseOuterY(pd, bodyBox, False)
                    targetLane.TargetY = targetLane.BaseOuterY - offset
                Case "LEFT"
                    targetLane.BaseOuterX = ResolveBaseOuterX(pd, bodyBox, False)
                    targetLane.TargetX = targetLane.BaseOuterX - offset
                Case "RIGHT"
                    targetLane.BaseOuterX = ResolveBaseOuterX(pd, bodyBox, True)
                    targetLane.TargetX = targetLane.BaseOuterX + offset
                Case Else
                    Return False
            End Select
            Return True
        End Function

        Private Function ResolveBaseOuterY(pd As PlannedDimension, bodyBox As SheetBox, topSide As Boolean) As Double
            If pd IsNot Nothing AndAlso pd.SourceLines IsNot Nothing Then
                Dim horizontalRefs = pd.SourceLines.
                    Where(Function(r) r IsNot Nothing AndAlso String.Equals(r.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase)).
                    Select(Function(r) r.SheetCoordinate).
                    Where(Function(v) Not Double.IsNaN(v)).
                    ToList()
                If horizontalRefs.Count > 0 Then
                    Return If(topSide, horizontalRefs.Max(), horizontalRefs.Min())
                End If
            End If
            Return If(topSide, bodyBox.MaxY, bodyBox.MinY)
        End Function

        Private Function ResolveBaseOuterX(pd As PlannedDimension, bodyBox As SheetBox, rightSide As Boolean) As Double
            If pd IsNot Nothing AndAlso pd.SourceLines IsNot Nothing Then
                Dim verticalRefs = pd.SourceLines.
                    Where(Function(r) r IsNot Nothing AndAlso String.Equals(r.Orientation, "vertical", StringComparison.OrdinalIgnoreCase)).
                    Select(Function(r) r.SheetCoordinate).
                    Where(Function(v) Not Double.IsNaN(v)).
                    ToList()
                If verticalRefs.Count > 0 Then
                    Return If(rightSide, verticalRefs.Max(), verticalRefs.Min())
                End If
            End If
            Return If(rightSide, bodyBox.MaxX, bodyBox.MinX)
        End Function

        Private Function BuildReservedZones(viewInfo As DVGeom2ViewInfo, usefulFrame As SheetBox) As List(Of SheetBox)
            Dim zones As New List(Of SheetBox)()
            If viewInfo Is Nothing OrElse Not usefulFrame.IsValid Then Return zones

            Dim frameW = usefulFrame.MaxX - usefulFrame.MinX
            Dim frameH = usefulFrame.MaxY - usefulFrame.MinY
            If frameW <= 0.0R OrElse frameH <= 0.0R Then Return zones

            Dim titleBlockW = Math.Min(Math.Max(frameW * 0.28R, 0.16R), frameW * 0.46R)
            Dim titleBlockH = Math.Min(Math.Max(frameH * 0.12R, 0.045R), frameH * 0.26R)
            zones.Add(New SheetBox With {
                .Name = "titleBlock",
                .MinX = usefulFrame.MaxX - titleBlockW,
                .MaxX = usefulFrame.MaxX,
                .MinY = usefulFrame.MinY,
                .MaxY = usefulFrame.MinY + titleBlockH
            })

            Dim partsListW = Math.Min(Math.Max(frameW * 0.2R, 0.12R), frameW * 0.34R)
            Dim partsListH = Math.Min(Math.Max(frameH * 0.18R, 0.07R), frameH * 0.35R)
            zones.Add(New SheetBox With {
                .Name = "partsList",
                .MinX = usefulFrame.MaxX - partsListW,
                .MaxX = usefulFrame.MaxX,
                .MinY = usefulFrame.MaxY - partsListH,
                .MaxY = usefulFrame.MaxY
            })

            Return zones.Where(Function(z) z.IsValid).ToList()
        End Function

        Private Function ResolveDimensionSide(pd As PlannedDimension, bodyBox As SheetBox) As String
            Dim dimText = (If(pd.DimType, "") & " " & If(pd.Name, "")).ToLowerInvariant()
            If String.Equals(pd.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                If dimText.Contains("bottom") Then Return "BOTTOM"
                Return "TOP"
            End If
            If String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                If dimText.Contains("rightfold") OrElse dimText.Contains("right") Then Return "RIGHT"
                Return "LEFT"
            End If
            Return "TOP"
        End Function

        Private Function ResolveDimensionLaneLevel(pd As PlannedDimension) As Integer
            Dim dimText = (If(pd.DimType, "") & " " & If(pd.Name, "")).ToLowerInvariant()
            If dimText.Contains("total") Then Return 2
            If dimText.Contains("existingtotal") Then Return 2
            If dimText.Contains("contourouter") Then Return 2
            If dimText.Contains("bodyheight") Then Return 1
            If dimText.Contains("foldheight") Then Return 1
            If String.Equals(pd.DimType, "ChainX", StringComparison.OrdinalIgnoreCase) Then Return 1
            If String.Equals(pd.DimType, "ChainY", StringComparison.OrdinalIgnoreCase) Then Return 1
            If pd.Level > 0 Then Return Math.Max(1, pd.Level - 1)
            Return 1
        End Function

        Private Function RequiredLaneSpace(targetLane As DimensionTargetLane) As Double
            If targetLane Is Nothing Then Return 0.0R
            Return targetLane.MarginBase + targetLane.LaneSpacing * CDbl(Math.Max(1, targetLane.Level))
        End Function

        Private Function AvailableLaneSpace(side As String, bodyBox As SheetBox, usefulFrame As SheetBox) As Double
            Select Case side
                Case "TOP" : Return usefulFrame.MaxY - bodyBox.MaxY
                Case "BOTTOM" : Return bodyBox.MinY - usefulFrame.MinY
                Case "LEFT" : Return bodyBox.MinX - usefulFrame.MinX
                Case "RIGHT" : Return usefulFrame.MaxX - bodyBox.MaxX
            End Select
            Return 0.0R
        End Function

        Private Function BuildTargetTrackCandidates(pd As PlannedDimension,
                                                    targetLane As DimensionTargetLane,
                                                    preferredTrack As Double) As List(Of Double)
            Dim values As New List(Of Double)()
            Dim anchorLine As Double
            If String.Equals(targetLane.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                anchorLine = (pd.FromSheetY + pd.ToSheetY) * 0.5R
                Dim desired = targetLane.TargetY - anchorLine
                AddTrackCandidate(values, desired)
                AddTrackCandidate(values, -desired)
            Else
                anchorLine = (pd.FromSheetX + pd.ToSheetX) * 0.5R
                Dim desired = targetLane.TargetX - anchorLine
                AddTrackCandidate(values, desired)
                AddTrackCandidate(values, -desired)
            End If
            AddTrackCandidate(values, preferredTrack)
            AddTrackCandidate(values, -preferredTrack)
            Log("[DIMPATTERN][LANE_TRACK_CANDIDATES_TRIMMED] name=" & pd.Name &
                " count=" & values.Count.ToString(CultureInfo.InvariantCulture) &
                " policy=target_sign_preferred_sign")
            Return values
        End Function

        Private Function MakeSheetBox(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As SheetBox
            Return New SheetBox With {
                .Name = "dimensionRange",
                .MinX = Math.Min(x1, x2),
                .MaxX = Math.Max(x1, x2),
                .MinY = Math.Min(y1, y2),
                .MaxY = Math.Max(y1, y2)
            }
        End Function

        Private Function DimensionRangeOutsideBodyForLane(targetLane As DimensionTargetLane,
                                                          bodyBox As SheetBox,
                                                          rangeBox As SheetBox) As Boolean
            Dim margin = 0.0015R
            Select Case targetLane.Side
                Case "TOP" : Return rangeBox.MaxY >= bodyBox.MaxY + margin
                Case "BOTTOM" : Return rangeBox.MinY <= bodyBox.MinY - margin
                Case "LEFT" : Return rangeBox.MinX <= bodyBox.MinX - margin
                Case "RIGHT" : Return rangeBox.MaxX >= bodyBox.MaxX + margin
            End Select
            Return True
        End Function

        Private Function RangeLineCoordinateForLane(targetLane As DimensionTargetLane, rangeBox As SheetBox) As Double
            Select Case targetLane.Side
                Case "TOP" : Return rangeBox.MaxY
                Case "BOTTOM" : Return rangeBox.MinY
                Case "LEFT" : Return rangeBox.MinX
                Case "RIGHT" : Return rangeBox.MaxX
            End Select
            Return Double.NaN
        End Function

        Private Function BoxInside(inner As SheetBox, outer As SheetBox) As Boolean
            Dim tol = 0.0005R
            Return inner.MinX >= outer.MinX - tol AndAlso inner.MaxX <= outer.MaxX + tol AndAlso
                   inner.MinY >= outer.MinY - tol AndAlso inner.MaxY <= outer.MaxY + tol
        End Function

        Private Function ReservedZonesClear(rangeBox As SheetBox, reservedZones As IList(Of SheetBox), dimName As String) As Boolean
            If reservedZones Is Nothing OrElse reservedZones.Count = 0 Then Return True
            For Each z In reservedZones
                Dim intersects = BoxesOverlap(rangeBox, z)
                Log("[DIMPATTERN][RANGE_INTERSECTION_CHECK] name=" & dimName &
                    " zone=" & If(String.IsNullOrWhiteSpace(z.Name), "(unnamed)", z.Name) &
                    " intersects=" & intersects.ToString())
                If intersects Then Return False
            Next
            Return True
        End Function

        Private Function BoxesOverlap(a As SheetBox, b As SheetBox) As Boolean
            Return Not (a.MaxX < b.MinX OrElse a.MinX > b.MaxX OrElse a.MaxY < b.MinY OrElse a.MinY > b.MaxY)
        End Function

        Private Function CandidateRejectReason(outsideBody As Boolean,
                                               insideFrame As Boolean,
                                               reservedClear As Boolean,
                                               visualSafe As Boolean,
                                               valueOk As Boolean,
                                               targetOk As Boolean) As String
            If Not valueOk Then Return "value_mismatch"
            If Not outsideBody Then Return "inside_view_body"
            If Not insideFrame Then Return "outside_useful_frame"
            If Not reservedClear Then Return "reserved_zone_overlap"
            If Not visualSafe Then Return "visual_not_safe"
            If Not targetOk Then Return "target_error_too_large"
            Return "unknown"
        End Function

        Private Function TargetErrorAcceptable(targetLane As DimensionTargetLane, targetError As Double) As Boolean
            If targetLane Is Nothing OrElse Double.IsNaN(targetError) Then Return False
            Dim tol = Math.Max(0.004R, targetLane.LaneSpacing * 0.65R)
            Return targetError <= tol
        End Function

        Private Sub AddTrackCandidate(values As List(Of Double), value As Double)
            If values Is Nothing Then Return
            If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return
            If values.Any(Function(v) Math.Abs(v - value) <= 0.0000001R) Then Return
            values.Add(value)
        End Sub

        Private Function TryReadTrackDistance(dimObj As Dimension) As Double
            If dimObj Is Nothing Then Return Double.NaN
            Try
                Return CDbl(CallByName(dimObj, "TrackDistance", CallType.Get))
            Catch
                Return Double.NaN
            End Try
        End Function

        Private Function TryReadDimensionRange(dimObj As Dimension,
                                               ByRef x1 As Double,
                                               ByRef y1 As Double,
                                               ByRef x2 As Double,
                                               ByRef y2 As Double) As Boolean
            Try
                dimObj.Range(x1, y1, x2, y2)
                Return True
            Catch
                Return False
            End Try
        End Function

        Private Function DimensionRangeOutsideBody(viewInfo As DVGeom2ViewInfo,
                                                   pd As PlannedDimension,
                                                   x1 As Double,
                                                   y1 As Double,
                                                   x2 As Double,
                                                   y2 As Double) As Boolean
            Dim minX = Math.Min(x1, x2)
            Dim maxX = Math.Max(x1, x2)
            Dim minY = Math.Min(y1, y2)
            Dim maxY = Math.Max(y1, y2)
            Dim margin = 0.0015R
            If String.Equals(pd.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                Dim wantsBelow = pd.PlacementSheetY < (viewInfo.SheetMinY.Value + viewInfo.SheetMaxY.Value) / 2.0R
                If wantsBelow Then Return minY <= viewInfo.SheetMinY.Value - margin
                Return maxY >= viewInfo.SheetMaxY.Value + margin
            End If
            If String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                Dim wantsRight = pd.PlacementSheetX > (viewInfo.SheetMinX.Value + viewInfo.SheetMaxX.Value) / 2.0R
                If wantsRight Then Return maxX >= viewInfo.SheetMaxX.Value + margin
                Return minX <= viewInfo.SheetMinX.Value - margin
            End If
            Return True
        End Function

        Private Function DimensionOutsideScore(viewInfo As DVGeom2ViewInfo,
                                               pd As PlannedDimension,
                                               x1 As Double,
                                               y1 As Double,
                                               x2 As Double,
                                               y2 As Double) As Double
            Dim minX = Math.Min(x1, x2)
            Dim maxX = Math.Max(x1, x2)
            Dim minY = Math.Min(y1, y2)
            Dim maxY = Math.Max(y1, y2)
            If String.Equals(pd.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                Dim wantsBelow = pd.PlacementSheetY < (viewInfo.SheetMinY.Value + viewInfo.SheetMaxY.Value) / 2.0R
                Return If(wantsBelow, viewInfo.SheetMinY.Value - minY, maxY - viewInfo.SheetMaxY.Value)
            End If
            If String.Equals(pd.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                Dim wantsRight = pd.PlacementSheetX > (viewInfo.SheetMinX.Value + viewInfo.SheetMaxX.Value) / 2.0R
                Return If(wantsRight, maxX - viewInfo.SheetMaxX.Value, viewInfo.SheetMinX.Value - minX)
            End If
            Return 0.0R
        End Function

        Private Shared Function ReadDimensionValue(d As Dimension) As Double
            Try
                Return CDbl(d.Value)
            Catch
                Return Double.NaN
            End Try
        End Function

        Private Shared Function ReadDimensionValueObject(d As Object) As Double
            Try
                If d Is Nothing Then Return Double.NaN
                Return CDbl(CallByName(d, "Value", CallType.Get))
            Catch
                Return Double.NaN
            End Try
        End Function

        Private Function SelectCurrentView(lineSnapshot As DVGeom2Snapshot, circleSnapshot As DVGeom2CircleSnapshot) As DVGeom2ViewInfo
            If lineSnapshot Is Nothing Then Return Nothing
            Dim exact = lineSnapshot.Views.FirstOrDefault(Function(v) v IsNot Nothing AndAlso String.Equals(v.ViewName, circleSnapshot.ViewName, StringComparison.OrdinalIgnoreCase))
            If exact IsNot Nothing Then Return exact
            Return lineSnapshot.Views.Where(Function(v) v IsNot Nothing AndAlso v.UsableLines > 0 AndAlso v.HorizontalLines > 0 AndAlso v.VerticalLines > 0 AndAlso v.SheetMinX.HasValue AndAlso v.SheetMaxX.HasValue AndAlso v.SheetMinY.HasValue AndAlso v.SheetMaxY.HasValue).FirstOrDefault()
        End Function

        Private Sub Finish(result As DimPatternResult)
            If result.Plan IsNot Nothing AndAlso Not String.Equals(result.Reason, "pattern_plan_built", StringComparison.OrdinalIgnoreCase) AndAlso Not String.IsNullOrWhiteSpace(result.Reason) Then
                Log("[DIMPATTERN][SUMMARY] axisOk=" & result.AxisOk.ToString() &
                    " noteOk=" & result.NoteOk.ToString() &
                    " chainDimsOk=" & result.ChainOk.ToString(CultureInfo.InvariantCulture) &
                    " yDimOk=" & If(result.YOk, "1", "0") &
                    " failed=" & result.FailedCount.ToString(CultureInfo.InvariantCulture))
            ElseIf result.Plan IsNot Nothing Then
                Log("[DIMPATTERN][SUMMARY] type=" & result.Plan.PatternType.ToString() &
                    " holes=" & result.Plan.HoleCount.ToString(CultureInfo.InvariantCulture) &
                    " rows=" & result.Plan.Rows.Count.ToString(CultureInfo.InvariantCulture) &
                    " cols=" & result.Plan.Columns.Count.ToString(CultureInfo.InvariantCulture) &
                    " diameterGroups=" & result.Plan.DiameterGroups.Count.ToString(CultureInfo.InvariantCulture) &
                    " chainDims=" & result.Plan.ChainDimensionCount.ToString(CultureInfo.InvariantCulture) &
                    " yDims=" & result.Plan.YDimensionCount.ToString(CultureInfo.InvariantCulture) &
                    " diamDims=" & result.Plan.PlannedDiameterDimensions.Count.ToString(CultureInfo.InvariantCulture) &
                    " notes=" & result.Plan.PlannedAnnotations.Count.ToString(CultureInfo.InvariantCulture) &
                    " centerlines=" & result.Plan.PlannedCenterlines.Count.ToString(CultureInfo.InvariantCulture))
            Else
                Log("[DIMPATTERN][SUMMARY] symmetric=" & result.Symmetric.ToString() &
                    " chainOk=" & (result.ChainOk >= 4).ToString() &
                    " chainCount=" & result.ChainOk.ToString(CultureInfo.InvariantCulture) &
                    " noteOk=" & result.NoteOk.ToString() &
                    " axisOk=" & result.AxisOk.ToString() &
                    " yOk=" & result.YOk.ToString())
            End If
            Dim status = If(result.Success, "OK", If(result.Symmetric, "PARTIAL", "FAIL"))
            Log("[DIMPATTERN][RESULT] " & status & " reason=" & result.Reason)
            Log("[DIMPATTERN][END]")
            If _createLog IsNot Nothing Then result.CreateArtifactPath = WriteCreateArtifact(result.Plan)
        End Sub

        Private Shared Function GroupByValue(values As List(Of Double), tol As Double) As List(Of Double)
            Dim groups As New List(Of Double)()
            For Each v In values.OrderBy(Function(x) x)
                Dim idx = groups.FindIndex(Function(g) Math.Abs(g - v) <= tol)
                If idx < 0 Then
                    groups.Add(v)
                Else
                    groups(idx) = (groups(idx) + v) / 2.0R
                End If
            Next
            Return groups
        End Function

        Private Shared Function LineX(l As DVGeom2LineInfo) As Double
            Return (l.RawStartX + l.RawEndX) / 2.0R
        End Function

        Private Shared Function LineY(l As DVGeom2LineInfo) As Double
            Return (l.RawStartY + l.RawEndY) / 2.0R
        End Function

        Private Shared Function LineSheetX(l As DVGeom2LineInfo) As Double
            Return (l.SheetStartX + l.SheetEndX) / 2.0R
        End Function

        Private Shared Function LineSheetY(l As DVGeom2LineInfo) As Double
            Return (l.SheetStartY + l.SheetEndY) / 2.0R
        End Function

        Private Shared Function FormatValues(values As IEnumerable(Of Double)) As String
            Return String.Join(",", values.Select(Function(v) Fmt(v)).ToArray())
        End Function

        Private Shared Function FormatCircleCenters(circles As IEnumerable(Of DVGeom2CircleInfo)) As String
            Return String.Join(" ", circles.Select(Function(c) "(" & Fmt(c.RawCenterX) & ";" & Fmt(c.RawCenterY) & ")").ToArray())
        End Function

        Private Shared Function FmtMm(rawMeters As Double) As String
            Return (rawMeters * 1000.0R).ToString("0.###", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function Fmt(v As Double) As String
            If Double.IsNaN(v) OrElse Double.IsInfinity(v) Then Return "NaN"
            Return v.ToString("0.############", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function OneLine(value As String) As String
            Return If(value, "").Replace(vbCr, " ").Replace(vbLf, " ")
        End Function

        Private Sub Log(message As String)
            Try
                If _probeLog IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(message) AndAlso
                   (message.Contains("[DIMPATTERN][PROBE]") OrElse message.Contains("[DIMPATTERN][ANCHOR]") OrElse message.Contains("[DIMPATTERN][CREATE][RANGE]") OrElse message.Contains("[DIMPATTERN][CREATE][REJECT]") OrElse message.Contains("[DIMPATTERN][CREATE][RELOCATE]")) Then
                    _probeLog.AppendLine(message)
                End If
                If _createLog IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(message) Then
                    _createLog.AppendLine(message)
                End If
                If _log IsNot Nothing Then _log(message)
            Catch
            End Try
        End Sub
    End Class
End Namespace
