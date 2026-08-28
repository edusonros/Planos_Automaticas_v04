Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

Public NotInheritable Class DftDisconnectedDimensionsMatcher
    Private Const StrongMatchThreshold As Double = 75.0R
    Private Const MediumMatchThreshold As Double = 55.0R
    Private Const LowMatchThreshold As Double = 35.0R
    Private Const AmbiguityGap As Double = 8.0R
    Private Const LengthToleranceRatio As Double = 0.02R
    Private Const MinLengthTolerance As Double = 0.25R
    Private Const PositionTolerance As Double = 2.0R
    Private Const RadiusToleranceRatio As Double = 0.03R
    Private Const MinRadiusTolerance As Double = 0.1R

    Private Const AnchorPositionToleranceMin As Double = 0.006R
    Private Const AnchorPositionToleranceMax As Double = 0.015R
    Private Const AnchorPositionFallbackMin As Double = 0.025R
    Private Const AnchorPositionFallbackMax As Double = 0.050R
    Private Const AnchorAxisTolerance As Double = 0.001R
    Private Const LineAxisRatioTolerance As Double = 0.1R
    Private Const AnchorPairBaseScore As Double = 120.0R
    Private Const AnchorNearestPenalty As Double = 18.0R
    Private Const AnchorPairScoreClusterGap As Double = 0.5R
    Private Const AnchorFitTieEpsilon As Double = 0.00015R
    Private Const MaxLinesPerAnchor As Integer = 6
    Private Const BaselineNominalToleranceRatio As Double = 0.012R
    Private Const BaselineNominalMinTolerance As Double = 0.0008R
    Private Const BaselineAmbiguityNominalGapFactor As Double = 1.75R
    Private Const BaselineNominalScaleRatioMin As Double = 4.5R
    Private Const BaselineNominalScaleRatioMax As Double = 22.0R
    Private Const MinAnchorPairSpan As Double = 0.0001R

    Private Sub New()
    End Sub

    Public Shared Function InferViewForDimension(dimSnap As DimensionDiagnosticSnapshot,
                                                 views As IEnumerable(Of ViewDiagnosticSnapshot)) As ViewDiagnosticSnapshot
        If dimSnap Is Nothing OrElse views Is Nothing Then Return Nothing
        Dim cx = (Math.Min(dimSnap.RangeMinX, dimSnap.RangeMaxX) + Math.Max(dimSnap.RangeMinX, dimSnap.RangeMaxX)) * 0.5R
        Dim cy = (Math.Min(dimSnap.RangeMinY, dimSnap.RangeMaxY) + Math.Max(dimSnap.RangeMinY, dimSnap.RangeMaxY)) * 0.5R

        Dim best As ViewDiagnosticSnapshot = Nothing
        Dim bestScore As Double = Double.NegativeInfinity
        For Each view In views
            If view Is Nothing OrElse Not view.BboxValid Then Continue For
            Dim score = ScoreViewContainment(view, cx, cy)
            If view.IsIsometric Then score -= 50.0R
            If String.Equals(view.ViewKind, "FLAT_OR_DEVELOPMENT", StringComparison.OrdinalIgnoreCase) Then score += 5.0R
            If String.Equals(view.ViewKind, "ORTHOGRAPHIC", StringComparison.OrdinalIgnoreCase) Then score += 3.0R
            If score > bestScore Then
                bestScore = score
                best = view
            End If
        Next
        Return best
    End Function

    Private Shared Function ScoreViewContainment(view As ViewDiagnosticSnapshot, cx As Double, cy As Double) As Double
        Dim inside = cx >= view.MinX AndAlso cx <= view.MaxX AndAlso cy >= view.MinY AndAlso cy <= view.MaxY
        If inside Then Return 100.0R
        Dim dx = 0.0R
        If cx < view.MinX Then
            dx = view.MinX - cx
        ElseIf cx > view.MaxX Then
            dx = cx - view.MaxX
        End If
        Dim dy = 0.0R
        If cy < view.MinY Then
            dy = view.MinY - cy
        ElseIf cy > view.MaxY Then
            dy = cy - view.MaxY
        End If
        Dim dist = Math.Sqrt(dx * dx + dy * dy)
        Return Math.Max(0.0R, 80.0R - dist)
    End Function

    Public Shared Function ClassifyPrimaryState(dimSnap As DimensionDiagnosticSnapshot) As String
        If dimSnap Is Nothing Then Return "UNKNOWN_STATE"
        If dimSnap.GetRelatedFailed Then Return "GETRELATED_ERROR"
        If dimSnap.RelatedInvalid Then Return "RELATED_OBJECT_INVALID"
        If Not dimSnap.RangeValid Then Return "RANGE_INVALID"
        If String.IsNullOrWhiteSpace(dimSnap.InferredViewName) Then Return "VIEW_NOT_FOUND"
        If dimSnap.RelatedCount <= 0 Then
            If dimSnap.RangeValid Then Return "POSSIBLY_DETACHED"
            Return "RELATED_ZERO"
        End If
        If dimSnap.RelatedCount > 0 AndAlso Not dimSnap.RelatedInvalid AndAlso Not dimSnap.GetRelatedFailed Then
            Return "CONNECTED_OK"
        End If
        Return "UNKNOWN_STATE"
    End Function

    Public Shared Sub ApplySecondaryStates(dimSnap As DimensionDiagnosticSnapshot)
        If dimSnap Is Nothing Then Return
        If dimSnap.RelatedCount <= 0 Then dimSnap.SecondaryStates.Add("FLOATING_SUSPECT")
        If Not dimSnap.HasNominalValue Then dimSnap.SecondaryStates.Add("VALUE_READ_ERROR")
        If dimSnap.SecondaryStates.Count = 0 AndAlso dimSnap.PrimaryState = "UNKNOWN_STATE" Then
            dimSnap.SecondaryStates.Add("SDK_PROPERTY_ERROR")
        End If
    End Sub

    Public Shared Sub BuildCandidates(dimSnap As DimensionDiagnosticSnapshot, view As ViewDiagnosticSnapshot)
        If dimSnap Is Nothing OrElse view Is Nothing OrElse view.Geometry Is Nothing Then Return
        If view.IsIsometric Then Return
        If String.Equals(dimSnap.PrimaryState, "CONNECTED_OK", StringComparison.OrdinalIgnoreCase) Then Return

        Dim dimType = If(dimSnap.DimType, "").ToLowerInvariant()
        If dimType.Contains("diameter") OrElse dimType.Contains("radius") OrElse dimType.Contains("radial") OrElse dimType.Contains("circular") Then
            BuildRadialCandidates(dimSnap, view)
            Return
        End If
        If dimType.Contains("angle") Then
            BuildAngleCandidates(dimSnap, view)
            Return
        End If
        BuildLinearCandidates(dimSnap, view)
    End Sub

    ''' <summary>Matcher usando anclas guardadas en baseline (hoja o normalizadas a vista actual).</summary>
    Public Shared Sub BuildCandidatesFromBaselineAnchors(dimSnap As DimensionDiagnosticSnapshot,
                                                         view As ViewDiagnosticSnapshot,
                                                         anchor0X As Double,
                                                         anchor0Y As Double,
                                                         anchor1X As Double,
                                                         anchor1Y As Double,
                                                         Optional baselineEntry As DftDimensionAnchoringBaselineEntry = Nothing)
        If dimSnap Is Nothing OrElse view Is Nothing Then Return
        dimSnap.Candidates.Clear()
        dimSnap.AnchorSearchDiagnostics.Clear()
        dimSnap.RelatedObjects.Clear()
        dimSnap.BaselineHints = BuildBaselineHints(baselineEntry, anchor0X, anchor0Y, anchor1X, anchor1Y)
        If dimSnap.BaselineHints IsNot Nothing AndAlso view.BboxValid Then
            dimSnap.BaselineHints.ViewMinX = view.MinX
            dimSnap.BaselineHints.ViewMinY = view.MinY
            dimSnap.BaselineHints.ViewMaxX = view.MaxX
            dimSnap.BaselineHints.ViewMaxY = view.MaxY
            dimSnap.BaselineHints.ViewBboxValid = True
        End If

        If baselineEntry IsNot Nothing Then
            If Not String.IsNullOrWhiteSpace(baselineEntry.DimType) Then
                dimSnap.DimType = baselineEntry.DimType
            End If
            If baselineEntry.HasNominalValue Then
                dimSnap.HasNominalValue = True
                dimSnap.NominalValue = ResolveBaselineMatcherNominal(
                    baselineEntry.NominalValue, anchor0X, anchor0Y, anchor1X, anchor1Y, dimSnap.DimType)
            End If
        End If

        dimSnap.RelatedObjects.Add(New DimensionRelatedSnapshot With {
            .Index = 0,
            .PointX = anchor0X,
            .PointY = anchor0Y,
            .IsValid = True,
            .EntityKind = "BASELINE",
            .ComType = "BASELINE"
        })
        dimSnap.RelatedObjects.Add(New DimensionRelatedSnapshot With {
            .Index = 1,
            .PointX = anchor1X,
            .PointY = anchor1Y,
            .IsValid = True,
            .EntityKind = "BASELINE",
            .ComType = "BASELINE"
        })
        BuildCandidates(dimSnap, view)
        ApplyBaselineDisambiguationMetadata(dimSnap)
    End Sub

    Private Shared Function BuildBaselineHints(entry As DftDimensionAnchoringBaselineEntry,
                                               ax0 As Double, ay0 As Double,
                                               ax1 As Double, ay1 As Double) As BaselineMatcherHints
        If entry Is Nothing Then Return Nothing
        Return New BaselineMatcherHints With {
            .HasNominalValue = entry.HasNominalValue,
            .NominalValue = entry.NominalValue,
            .MeasurementAxisEx = entry.MeasurementAxisEx,
            .DimType = entry.DimType,
            .Anchor0NormU = entry.Anchor0NormU,
            .Anchor0NormV = entry.Anchor0NormV,
            .Anchor1NormU = entry.Anchor1NormU,
            .Anchor1NormV = entry.Anchor1NormV,
            .ViewBboxValid = entry.ViewBboxValid,
            .ViewMinX = entry.ViewMinX,
            .ViewMinY = entry.ViewMinY,
            .ViewMaxX = entry.ViewMaxX,
            .ViewMaxY = entry.ViewMaxY,
            .Anchor0SheetX = ax0,
            .Anchor0SheetY = ay0,
            .Anchor1SheetX = ax1,
            .Anchor1SheetY = ay1
        }
    End Function

    Public Shared Function ClassifyCandidates(dimSnap As DimensionDiagnosticSnapshot) As String
        If dimSnap Is Nothing OrElse dimSnap.Candidates.Count = 0 Then Return "NO_SAFE_MATCH"
        Dim ordered = dimSnap.Candidates.OrderByDescending(Function(c) c.Score).ToList()
        Dim top = ordered(0)
        If top.Score < LowMatchThreshold Then Return "NO_SAFE_MATCH"
        If String.Equals(top.MatchStrategy, "LINE_PROXIMITY", StringComparison.OrdinalIgnoreCase) Then
            Return "AMBIGUOUS"
        End If

        If String.Equals(top.MatchStrategy, "ANCHOR_PAIR", StringComparison.OrdinalIgnoreCase) Then
            If ordered.Count = 1 OrElse (top.Score - ordered(1).Score) > AmbiguityGap Then Return "MATCH_HIGH"
            If TryClassifyStrongAnchorPairTop(ordered) Then Return "MATCH_HIGH"
            If TryClassifyBaselineNominalTop(dimSnap, ordered) Then Return "MATCH_HIGH"
            Return "AMBIGUOUS"
        End If

        Dim strong = ordered.Where(Function(c) c.Score >= StrongMatchThreshold).ToList()
        If strong.Count > 1 Then
            If Math.Abs(strong(0).Score - strong(1).Score) <= AmbiguityGap Then
                If TryClassifyBaselineNominalTop(dimSnap, ordered) Then Return "MATCH_HIGH"
                Return "AMBIGUOUS"
            End If
        End If
        If top.Score >= StrongMatchThreshold AndAlso strong.Count = 1 Then Return "MATCH_HIGH"
        If top.Score >= MediumMatchThreshold Then
            If ordered.Count > 1 AndAlso Math.Abs(ordered(0).Score - ordered(1).Score) <= AmbiguityGap Then
                If TryClassifyBaselineNominalTop(dimSnap, ordered) Then Return "MATCH_HIGH"
                Return "AMBIGUOUS"
            End If
            Return "MATCH_MEDIUM"
        End If
        If top.Score >= LowMatchThreshold Then Return "MATCH_LOW"
        Return "NO_SAFE_MATCH"
    End Function

    Private Shared Function TryClassifyBaselineNominalTop(dimSnap As DimensionDiagnosticSnapshot,
                                                        ordered As List(Of ReconnectionCandidateSnapshot)) As Boolean
        If dimSnap Is Nothing OrElse ordered Is Nothing OrElse ordered.Count = 0 Then Return False
        Dim hints = dimSnap.BaselineHints
        If hints Is Nothing OrElse Not hints.HasNominalValue Then Return False

        Dim nominal = ResolveBaselineMatcherNominal(
            hints.NominalValue, hints.Anchor0SheetX, hints.Anchor0SheetY,
            hints.Anchor1SheetX, hints.Anchor1SheetY, hints.DimType)
        Dim nominalTol = Math.Max(BaselineNominalMinTolerance,
                                  Math.Abs(nominal) * BaselineNominalToleranceRatio)
        Dim top = ordered(0)
        Dim topErr = If(Double.IsNaN(top.NominalDelta),
                        CandidateNominalError(top, nominal),
                        top.NominalDelta)
        If topErr > nominalTol Then Return False
        If ordered.Count = 1 Then Return True

        Dim second = ordered(1)
        Dim secondErr = If(Double.IsNaN(second.NominalDelta),
                          CandidateNominalError(second, nominal),
                          second.NominalDelta)
        If secondErr >= topErr * BaselineAmbiguityNominalGapFactor AndAlso
           (secondErr - topErr) >= nominalTol Then
            Return True
        End If
        Return topErr <= nominalTol * 0.5R AndAlso secondErr > nominalTol * 2.0R
    End Function

    Public Shared Function CandidateNominalError(candidate As ReconnectionCandidateSnapshot,
                                                 Optional nominal As Double = Double.NaN) As Double
        If candidate Is Nothing Then Return Double.MaxValue
        If Not Double.IsNaN(candidate.NominalDelta) Then Return candidate.NominalDelta
        Dim span = If(Not Double.IsNaN(candidate.MeasuredSpan), candidate.MeasuredSpan,
                      MeasureSpanFromCandidate(candidate))
        candidate.MeasuredSpan = span
        If Double.IsNaN(span) OrElse Double.IsNaN(nominal) Then Return Double.MaxValue
        candidate.NominalDelta = Math.Abs(span - Math.Abs(nominal))
        Return candidate.NominalDelta
    End Function

    Private Shared Function MeasureSpanFromCandidate(candidate As ReconnectionCandidateSnapshot) As Double
        If candidate Is Nothing Then Return Double.NaN
        Dim dx = Math.Abs(candidate.TargetSheetX1 - candidate.TargetSheetX0)
        Dim dy = Math.Abs(candidate.TargetSheetY1 - candidate.TargetSheetY0)
        If dy <= AnchorAxisTolerance AndAlso dx > AnchorAxisTolerance Then Return dx
        If dx <= AnchorAxisTolerance AndAlso dy > AnchorAxisTolerance Then Return dy
        Return Math.Max(dx, dy)
    End Function

  Private Shared Sub ApplyBaselineDisambiguationMetadata(dimSnap As DimensionDiagnosticSnapshot)
        If dimSnap Is Nothing OrElse dimSnap.BaselineHints Is Nothing Then Return
        Dim hints = dimSnap.BaselineHints
        If Not hints.HasNominalValue Then Return

        Dim nominal = ResolveBaselineMatcherNominal(
            hints.NominalValue, hints.Anchor0SheetX, hints.Anchor0SheetY,
            hints.Anchor1SheetX, hints.Anchor1SheetY, hints.DimType)
        For Each candidate In dimSnap.Candidates
            If Not String.Equals(candidate.MatchStrategy, "ANCHOR_PAIR", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim span = MeasureSpanFromCandidate(candidate)
            candidate.MeasuredSpan = span
            candidate.NominalDelta = Math.Abs(span - Math.Abs(nominal))
        Next
    End Sub

    Private Shared Function ResolveBaselineMatcherNominal(rawNominal As Double,
                                                          ax0 As Double, ay0 As Double,
                                                          ax1 As Double, ay1 As Double,
                                                          Optional dimType As String = Nothing) As Double
        Dim axis = InferMeasurementAxisFromAnchors(ax0, ay0, ax1, ay1)
        Dim anchorSpan = ComputeAnchorSpanAlongAxis(axis, ax0, ay0, ax1, ay1)
        Return ResolveMatcherTargetLength(True, rawNominal, anchorSpan)
    End Function

    Private Shared Function ComputeAnchorSpanAlongAxis(axis As String,
                                                       ax0 As Double, ay0 As Double,
                                                       ax1 As Double, ay1 As Double) As Double
        If axis = "vertical" Then Return Math.Abs(ay1 - ay0)
        If axis = "horizontal" Then Return Math.Abs(ax1 - ax0)
        Return Math.Sqrt((ax1 - ax0) * (ax1 - ax0) + (ay1 - ay0) * (ay1 - ay0))
    End Function

    Private Shared Function ResolveMatcherTargetLength(hasNominal As Boolean,
                                                       nominal As Double,
                                                       anchorSpan As Double) As Double
        Dim span = Math.Abs(anchorSpan)
        If Not hasNominal OrElse Double.IsNaN(nominal) Then Return span
        Dim n = Math.Abs(nominal)
        If span <= AnchorAxisTolerance Then Return n

        Dim ratio = n / Math.Max(span, 0.000001R)
        If ratio >= BaselineNominalScaleRatioMin AndAlso ratio <= BaselineNominalScaleRatioMax Then Return span
        Dim invRatio = span / Math.Max(n, 0.000001R)
        If invRatio >= BaselineNominalScaleRatioMin AndAlso invRatio <= BaselineNominalScaleRatioMax Then Return span

        Dim tol = Math.Max(MinLengthTolerance, n * LengthToleranceRatio * 2.0R)
        If Math.Abs(n - span) <= tol Then Return n
        If Math.Abs(n - span) > Math.Max(0.002R, n * 0.12R) Then Return span
        Return n
    End Function

    Public Shared Function SuggestRecreateMethod(dimType As String) As String
        Dim t = If(dimType, "").ToLowerInvariant()
        If t.Contains("distance") OrElse t.Contains("linear") OrElse t.Contains("length") Then Return "AddDistanceBetweenObjects"
        If t.Contains("diameter") AndAlso t.Contains("circular") Then Return "AddCircularDiameter"
        If t.Contains("radial") AndAlso t.Contains("diameter") Then Return "AddRadialDiameter"
        If t.Contains("radius") OrElse t.Contains("radial") Then Return "AddRadius"
        If t.Contains("angle") Then Return "AddAngleBetweenObjects"
        Return "AddDistanceBetweenObjects"
    End Function

    Private Shared Sub BuildLinearCandidates(dimSnap As DimensionDiagnosticSnapshot, view As ViewDiagnosticSnapshot)
        BuildAnchorAwareLinearCandidates(dimSnap, view)

        Dim cx = (dimSnap.RangeMinX + dimSnap.RangeMaxX) * 0.5R
        Dim cy = (dimSnap.RangeMinY + dimSnap.RangeMaxY) * 0.5R
        Dim targetLength = If(dimSnap.HasNominalValue, Math.Abs(dimSnap.NominalValue), Double.NaN)

        For Each line In view.Geometry.Lines
            If line Is Nothing Then Continue For
            Dim score = ScoreLineCandidate(line, cx, cy, targetLength)
            If score < LowMatchThreshold Then Continue For
            dimSnap.Candidates.Add(New ReconnectionCandidateSnapshot With {
                .EntityKind = "DVLine2d",
                .EntityIndex = line.Index,
                .ViewName = view.ViewName,
                .Score = score,
                .MatchStrategy = "LINE_PROXIMITY",
                .Description = String.Format(CultureInfo.InvariantCulture, "line idx={0} len={1:0.###} orient={2} mid=({3:0.###},{4:0.###})",
                    line.Index, line.Length, line.Orientation, line.MidX, line.MidY)
            })
        Next

        If dimSnap.HasNominalValue AndAlso Not Double.IsNaN(targetLength) Then
            BuildLinearPairCandidates(dimSnap, view, targetLength)
        End If
    End Sub

    Private Shared Sub BuildAnchorAwareLinearCandidates(dimSnap As DimensionDiagnosticSnapshot, view As ViewDiagnosticSnapshot)
        If dimSnap Is Nothing OrElse view Is Nothing OrElse view.Geometry Is Nothing Then Return
        If dimSnap.RelatedObjects Is Nothing OrElse dimSnap.RelatedObjects.Count < 2 Then Return

        Dim anchors = dimSnap.RelatedObjects.OrderBy(Function(r) r.Index).Take(2).ToList()
        Dim axis = ResolveMeasurementAxis(dimSnap, anchors(0).PointX, anchors(0).PointY, anchors(1).PointX, anchors(1).PointY)
        If String.IsNullOrWhiteSpace(axis) Then Return

        Dim ax0 = anchors(0).PointX
        Dim ay0 = anchors(0).PointY
        Dim ax1 = anchors(1).PointX
        Dim ay1 = anchors(1).PointY
        Dim anchorSpan = ComputeAnchorSpanAlongAxis(axis, ax0, ay0, ax1, ay1)
        Dim targetLength = ResolveMatcherTargetLength(dimSnap.HasNominalValue, dimSnap.NominalValue, anchorSpan)
        Dim lengthTol = Math.Max(0.0005R, Math.Abs(targetLength) * LengthToleranceRatio)
        Dim tolPrimary = ComputeAnchorTolerancePrimary(targetLength, anchorSpan)
        Dim tolFallback = ComputeAnchorToleranceFallback(targetLength, anchorSpan, tolPrimary)

        RecordAnchorSearchDiagnostics(dimSnap, view.Geometry.Lines, axis, tolPrimary, tolFallback,
                                      New AnchorPoint With {.X = ax0, .Y = ay0, .Index = 0},
                                      New AnchorPoint With {.X = ax1, .Y = ay1, .Index = 1})

        Dim beforeCount = dimSnap.Candidates.Count
        TryBuildAnchorPairs(dimSnap, view, axis, ax0, ay0, ax1, ay1, targetLength, lengthTol, tolPrimary, allowNonPerpendicular:=False)
        If dimSnap.Candidates.Count = beforeCount Then
            TryBuildAnchorPairs(dimSnap, view, axis, ax0, ay0, ax1, ay1, targetLength, lengthTol, tolFallback, allowNonPerpendicular:=True)
        End If
        If dimSnap.Candidates.Count = beforeCount Then
            TryBuildAnchorPairsFromNearest(dimSnap, view, axis, ax0, ay0, ax1, ay1, targetLength, lengthTol, tolFallback)
        End If

        UpdateAnchorPairBuiltCount(dimSnap, dimSnap.Candidates.Count - beforeCount)
    End Sub

    Private Structure AnchorPoint
        Public Index As Integer
        Public X As Double
        Public Y As Double
    End Structure

    Private Shared Function ComputeAnchorTolerancePrimary(targetLength As Double, anchorSpan As Double) As Double
        Dim ref = Math.Max(Math.Abs(targetLength), Math.Abs(anchorSpan))
        Return Math.Max(AnchorPositionToleranceMin, Math.Min(AnchorPositionToleranceMax, ref * 0.35R))
    End Function

    Private Shared Function ComputeAnchorToleranceFallback(targetLength As Double, anchorSpan As Double, primary As Double) As Double
        Dim ref = Math.Max(Math.Abs(targetLength), Math.Abs(anchorSpan))
        Return Math.Max(AnchorPositionFallbackMin,
                        Math.Min(AnchorPositionFallbackMax, Math.Max(ref * 1.75R, primary * 4.0R)))
    End Function

    Private Shared Sub TryBuildAnchorPairs(dimSnap As DimensionDiagnosticSnapshot,
                                         view As ViewDiagnosticSnapshot,
                                         axis As String,
                                         ax0 As Double, ay0 As Double,
                                         ax1 As Double, ay1 As Double,
                                         targetLength As Double,
                                         lengthTol As Double,
                                         maxError As Double,
                                         allowNonPerpendicular As Boolean)
        Dim leftLines = FindLinesSupportingAnchor(view.Geometry.Lines, ax0, ay0, axis, maxError, allowNonPerpendicular,
                                                  dimSnap.BaselineHints, 0)
        Dim rightLines = FindLinesSupportingAnchor(view.Geometry.Lines, ax1, ay1, axis, maxError, allowNonPerpendicular,
                                                   dimSnap.BaselineHints, 1)
        If leftLines.Count = 0 OrElse rightLines.Count = 0 Then Return

        For Each lineA In leftLines
            For Each lineB In rightLines
                AddAnchorPairCandidate(dimSnap, view, axis, ax0, ay0, ax1, ay1, targetLength, lengthTol, maxError, lineA, lineB)
            Next
        Next
    End Sub

    Private Shared Sub TryBuildAnchorPairsFromNearest(dimSnap As DimensionDiagnosticSnapshot,
                                                    view As ViewDiagnosticSnapshot,
                                                    axis As String,
                                                    ax0 As Double, ay0 As Double,
                                                    ax1 As Double, ay1 As Double,
                                                    targetLength As Double,
                                                    lengthTol As Double,
                                                    maxError As Double)
        Dim lineA = FindNearestLine(view.Geometry.Lines, ax0, ay0, axis, maxError, preferAxisAligned:=True)
        Dim lineB = FindNearestLine(view.Geometry.Lines, ax1, ay1, axis, maxError, preferAxisAligned:=True)
        If lineA Is Nothing OrElse lineB Is Nothing Then Return
        AddAnchorPairCandidate(dimSnap, view, axis, ax0, ay0, ax1, ay1, targetLength, lengthTol, maxError, lineA, lineB)
    End Sub

    Private Shared Sub AddAnchorPairCandidate(dimSnap As DimensionDiagnosticSnapshot,
                                            view As ViewDiagnosticSnapshot,
                                            axis As String,
                                            ax0 As Double, ay0 As Double,
                                            ax1 As Double, ay1 As Double,
                                            targetLength As Double,
                                            lengthTol As Double,
                                            maxError As Double,
                                            lineA As DrawingViewLineInfo,
                                            lineB As DrawingViewLineInfo)
        If lineA Is Nothing OrElse lineB Is Nothing Then Return

        Dim snap0 = SnapAnchorOnLine(lineA, ax0, ay0, axis)
        Dim snap1 = SnapAnchorOnLine(lineB, ax1, ay1, axis)
        Dim sameLine = lineA.Index = lineB.Index
        If sameLine Then
            Dim alongSpan = If(axis = "horizontal", Math.Abs(snap1.X - snap0.X), Math.Abs(snap1.Y - snap0.Y))
            If alongSpan < AnchorAxisTolerance Then Return
        End If

        Dim measuredSnap = If(axis = "horizontal", Math.Abs(snap1.X - snap0.X), Math.Abs(snap1.Y - snap0.Y))
        Dim anchorSpan = If(axis = "horizontal", Math.Abs(ax1 - ax0), Math.Abs(ay1 - ay0))
        If measuredSnap < MinAnchorPairSpan AndAlso Not sameLine Then Return
        Dim lengthCheck = EvaluateAnchorPairLength(measuredSnap, anchorSpan, targetLength, lengthTol)
        If Not lengthCheck.Accepted Then
            If dimSnap.BaselineHints IsNot Nothing AndAlso dimSnap.BaselineHints.HasNominalValue Then
                Dim effectiveNominal = ResolveBaselineMatcherNominal(
                    dimSnap.BaselineHints.NominalValue,
                    dimSnap.BaselineHints.Anchor0SheetX, dimSnap.BaselineHints.Anchor0SheetY,
                    dimSnap.BaselineHints.Anchor1SheetX, dimSnap.BaselineHints.Anchor1SheetY,
                    dimSnap.BaselineHints.DimType)
                Dim nominalTol = Math.Max(BaselineNominalMinTolerance,
                    Math.Abs(effectiveNominal) * BaselineNominalToleranceRatio * 2.0R)
                If Math.Abs(measuredSnap - Math.Abs(effectiveNominal)) <= nominalTol Then
                    lengthCheck.Accepted = True
                    lengthCheck.Mode = "BASELINE_NOMINAL"
                    lengthCheck.ScoreDelta = Math.Abs(measuredSnap - Math.Abs(effectiveNominal))
                End If
            End If
            If Not lengthCheck.Accepted Then Return
        End If

        Dim posErr0 = AnchorPositionError(lineA, ax0, ay0, axis, maxError, allowNonPerpendicular:=True)
        Dim posErr1 = AnchorPositionError(lineB, ax1, ay1, axis, maxError, allowNonPerpendicular:=True)
        Dim perpPenalty = PerpendicularPenalty(lineA, axis, ax0, ay0, maxError) + PerpendicularPenalty(lineB, axis, ax1, ay1, maxError)
        Dim score = AnchorPairBaseScore - posErr0 * 500.0R - posErr1 * 500.0R -
            (lengthCheck.ScoreDelta / Math.Max(lengthTol, 0.0001R)) * 15.0R - perpPenalty
        If score < StrongMatchThreshold Then Return

        dimSnap.Candidates.Add(New ReconnectionCandidateSnapshot With {
            .EntityKind = "DVLine2d",
            .EntityIndex = lineA.Index,
            .SecondEntityKind = "DVLine2d",
            .SecondEntityIndex = lineB.Index,
            .ViewName = view.ViewName,
            .Score = score,
            .MatchStrategy = "ANCHOR_PAIR",
            .AttachmentKeyPointIndex0 = 1,
            .AttachmentKeyPointIndex1 = 3,
            .TargetSheetX0 = snap0.X,
            .TargetSheetY0 = snap0.Y,
            .TargetSheetX1 = snap1.X,
            .TargetSheetY1 = snap1.Y,
            .LengthValidationMode = lengthCheck.Mode,
            .PerpendicularPenaltyTotal = perpPenalty,
            .AnchorFitError = ComputeAnchorFitError(ax0, ay0, ax1, ay1, snap0.X, snap0.Y, snap1.X, snap1.Y),
            .Description = String.Format(CultureInfo.InvariantCulture,
                "anchor-pair axis={0} lines {1}{2} snap0=({3:0.######},{4:0.######}) snap1=({5:0.######},{6:0.######}) spanSnap={7:0.######} spanAnchor={8:0.######} target={9:0.######} tol={10:0.######} lengthMode={11} perpPenalty={12:0.###}",
                axis, lineA.Index, If(sameLine, "(same)", "+" & lineB.Index.ToString(CultureInfo.InvariantCulture)),
                snap0.X, snap0.Y, snap1.X, snap1.Y, measuredSnap, anchorSpan, targetLength, maxError, lengthCheck.Mode, perpPenalty)
        })
    End Sub

    Private Structure AnchorPairLengthCheck
        Public Accepted As Boolean
        Public Mode As String
        Public ScoreDelta As Double
    End Structure

    Private Shared Function EvaluateAnchorPairLength(measuredSnap As Double,
                                                   anchorSpan As Double,
                                                   targetLength As Double,
                                                   lengthTol As Double) As AnchorPairLengthCheck
        Dim result As New AnchorPairLengthCheck With {.Accepted = False, .Mode = "REJECT", .ScoreDelta = Double.MaxValue}
        Dim maxDelta = Math.Max(lengthTol * 3.0R, Math.Max(0.0025R, Math.Abs(targetLength) * 0.12R))
        Dim deltaSnap = Math.Abs(measuredSnap - targetLength)
        Dim deltaAnchor = Math.Abs(anchorSpan - targetLength)
        Dim deltaSnapToAnchor = Math.Abs(measuredSnap - anchorSpan)

        If deltaSnap <= maxDelta Then
            result.Accepted = True
            result.Mode = "SNAP_MATCH"
            result.ScoreDelta = deltaSnap
            Return result
        End If
        If deltaAnchor <= maxDelta Then
            result.Accepted = True
            result.Mode = "ANCHOR_SPAN_MATCH"
            result.ScoreDelta = Math.Min(deltaSnap, deltaAnchor)
            Return result
        End If
        If deltaSnapToAnchor <= maxDelta AndAlso deltaAnchor <= maxDelta * 1.5R Then
            result.Accepted = True
            result.Mode = "ANCHOR_SNAP_CONSISTENT"
            result.ScoreDelta = deltaSnapToAnchor
            Return result
        End If
        Return result
    End Function

    Private Shared Function ComputeAnchorFitError(ax0 As Double, ay0 As Double, ax1 As Double, ay1 As Double,
                                                snap0X As Double, snap0Y As Double,
                                                snap1X As Double, snap1Y As Double) As Double
        Dim e0 = Math.Sqrt((snap0X - ax0) * (snap0X - ax0) + (snap0Y - ay0) * (snap0Y - ay0))
        Dim e1 = Math.Sqrt((snap1X - ax1) * (snap1X - ax1) + (snap1Y - ay1) * (snap1Y - ay1))
        Return e0 + e1
    End Function

    Private Shared Function IsStrongAnchorPairCandidate(candidate As ReconnectionCandidateSnapshot) As Boolean
        If candidate Is Nothing Then Return False
        Return String.Equals(candidate.MatchStrategy, "ANCHOR_PAIR", StringComparison.OrdinalIgnoreCase) AndAlso
               candidate.PerpendicularPenaltyTotal <= 0.001R AndAlso
               (String.Equals(candidate.LengthValidationMode, "ANCHOR_SPAN_MATCH", StringComparison.OrdinalIgnoreCase) OrElse
                String.Equals(candidate.LengthValidationMode, "SNAP_MATCH", StringComparison.OrdinalIgnoreCase) OrElse
                String.Equals(candidate.LengthValidationMode, "BASELINE_NOMINAL", StringComparison.OrdinalIgnoreCase))
    End Function

    Private Shared Function TryClassifyStrongAnchorPairTop(ordered As List(Of ReconnectionCandidateSnapshot)) As Boolean
        If ordered Is Nothing OrElse ordered.Count = 0 Then Return False
        Dim top = ordered(0)
        If Not String.Equals(top.MatchStrategy, "ANCHOR_PAIR", StringComparison.OrdinalIgnoreCase) Then Return False
        Dim cluster = ordered.Where(Function(c) _
            String.Equals(c.MatchStrategy, "ANCHOR_PAIR", StringComparison.OrdinalIgnoreCase) AndAlso
            (top.Score - c.Score) <= AnchorPairScoreClusterGap).ToList()
        If cluster.Count <= 1 Then Return True

        Dim bestFit = cluster.OrderBy(Function(c) c.AnchorFitError).ThenByDescending(Function(c) c.Score).First()
        If ReferenceEquals(bestFit, top) Then Return True
        Return Math.Abs(bestFit.AnchorFitError - top.AnchorFitError) <= AnchorFitTieEpsilon AndAlso top.Score >= bestFit.Score
    End Function

    Private Shared Sub RecordAnchorSearchDiagnostics(dimSnap As DimensionDiagnosticSnapshot,
                                                     lines As IList(Of DrawingViewLineInfo),
                                                     axis As String,
                                                     tolPrimary As Double,
                                                     tolFallback As Double,
                                                     anchor0 As AnchorPoint,
                                                     anchor1 As AnchorPoint)
        If dimSnap Is Nothing Then Return
        dimSnap.AnchorSearchDiagnostics.Clear()
        RecordSingleAnchorDiagnostic(dimSnap, lines, axis, tolPrimary, tolFallback, anchor0)
        RecordSingleAnchorDiagnostic(dimSnap, lines, axis, tolPrimary, tolFallback, anchor1)
    End Sub

    Private Shared Sub RecordSingleAnchorDiagnostic(dimSnap As DimensionDiagnosticSnapshot,
                                                  lines As IList(Of DrawingViewLineInfo),
                                                  axis As String,
                                                  tolPrimary As Double,
                                                  tolFallback As Double,
                                                  anchor As AnchorPoint)
        Dim nearestAny = FindNearestLine(lines, anchor.X, anchor.Y, axis, Double.MaxValue, preferAxisAligned:=False)
        Dim nearestPerp = FindNearestLine(lines, anchor.X, anchor.Y, axis, Double.MaxValue, preferAxisAligned:=False, requirePerpendicular:=True)
        Dim nearestAxis = FindNearestLine(lines, anchor.X, anchor.Y, axis, Double.MaxValue, preferAxisAligned:=True)
        Dim withinFallback = CountLinesWithinTolerance(lines, anchor.X, anchor.Y, axis, tolFallback, allowNonPerpendicular:=True)

        dimSnap.AnchorSearchDiagnostics.Add(New AnchorLineSearchDiagnostic With {
            .AnchorIndex = anchor.Index,
            .AnchorX = anchor.X,
            .AnchorY = anchor.Y,
            .MeasurementAxis = axis,
            .TolerancePrimary = tolPrimary,
            .ToleranceFallback = tolFallback,
            .NearestAnyLineIndex = If(nearestAny Is Nothing, -1, nearestAny.Index),
            .NearestAnyDistance = If(nearestAny Is Nothing, Double.NaN, SegmentDistanceToAnchor(nearestAny, anchor.X, anchor.Y)),
            .NearestAnyOrientation = If(nearestAny Is Nothing, "", nearestAny.Orientation),
            .NearestAnyMidX = If(nearestAny Is Nothing, 0R, nearestAny.MidX),
            .NearestAnyMidY = If(nearestAny Is Nothing, 0R, nearestAny.MidY),
            .NearestPerpendicularLineIndex = If(nearestPerp Is Nothing, -1, nearestPerp.Index),
            .NearestPerpendicularDistance = If(nearestPerp Is Nothing, Double.NaN, SegmentDistanceToAnchor(nearestPerp, anchor.X, anchor.Y)),
            .NearestAxisLineIndex = If(nearestAxis Is Nothing, -1, nearestAxis.Index),
            .NearestAxisDistance = If(nearestAxis Is Nothing, Double.NaN, AxisAlignedDistance(nearestAxis, anchor.X, anchor.Y, axis)),
            .LinesWithinFallback = withinFallback
        })
    End Sub

    Private Shared Sub UpdateAnchorPairBuiltCount(dimSnap As DimensionDiagnosticSnapshot, builtCount As Integer)
        If dimSnap Is Nothing OrElse dimSnap.AnchorSearchDiagnostics.Count = 0 Then Return
        For Each diag In dimSnap.AnchorSearchDiagnostics
            diag.AnchorPairCandidatesBuilt = builtCount
        Next
    End Sub

    Private Shared Function CountLinesWithinTolerance(lines As IList(Of DrawingViewLineInfo),
                                                      ax As Double,
                                                      ay As Double,
                                                      axis As String,
                                                      maxError As Double,
                                                      allowNonPerpendicular As Boolean) As Integer
        If lines Is Nothing Then Return 0
        Dim count As Integer = 0
        For Each line In lines
            If line Is Nothing Then Continue For
            If AnchorPositionError(line, ax, ay, axis, maxError, allowNonPerpendicular) <= maxError Then count += 1
        Next
        Return count
    End Function

    Private Shared Function FindNearestLine(lines As IList(Of DrawingViewLineInfo),
                                            ax As Double,
                                            ay As Double,
                                            axis As String,
                                            maxError As Double,
                                            preferAxisAligned As Boolean,
                                            Optional requirePerpendicular As Boolean = False) As DrawingViewLineInfo
        If lines Is Nothing Then Return Nothing
        Dim best As DrawingViewLineInfo = Nothing
        Dim bestScore As Double = Double.MaxValue
        For Each line In lines
            If line Is Nothing Then Continue For
            If requirePerpendicular AndAlso Not IsLinePerpendicularToMeasurementAxis(line, axis) Then Continue For

            Dim segDist = SegmentDistanceToAnchor(line, ax, ay)
            Dim score = segDist
            If preferAxisAligned Then
                score = Math.Min(score, AxisAlignedDistance(line, ax, ay, axis))
            End If
            If Not requirePerpendicular AndAlso Not IsLinePerpendicularToMeasurementAxis(line, axis) Then
                score += AnchorNearestPenalty * 0.001R
            End If
            If score < bestScore Then
                bestScore = score
                best = line
            End If
        Next
        If best Is Nothing OrElse bestScore > maxError Then Return Nothing
        Return best
    End Function

    Private Shared Function SegmentDistanceToAnchor(line As DrawingViewLineInfo, ax As Double, ay As Double) As Double
        Dim closest = ClosestPointOnSegment(ax, ay, line.X1, line.Y1, line.X2, line.Y2)
        Return Math.Sqrt((closest.X - ax) * (closest.X - ax) + (closest.Y - ay) * (closest.Y - ay))
    End Function

    Private Shared Function AxisAlignedDistance(line As DrawingViewLineInfo, ax As Double, ay As Double, axis As String) As Double
        If line Is Nothing Then Return Double.MaxValue
        If axis = "vertical" Then
            Dim lineX = (line.X1 + line.X2) * 0.5R
            Return Math.Abs(lineX - ax)
        End If
        Dim lineY = (line.Y1 + line.Y2) * 0.5R
        Return Math.Abs(lineY - ay)
    End Function

    Private Shared Function ResolveMeasurementAxis(dimSnap As DimensionDiagnosticSnapshot,
                                                   x0 As Double, y0 As Double,
                                                   x1 As Double, y1 As Double) As String
        Dim fromBaseline = InferMeasurementAxisFromBaselineHints(dimSnap?.BaselineHints)
        If Not String.IsNullOrWhiteSpace(fromBaseline) Then Return fromBaseline
        Return InferMeasurementAxisFromAnchors(x0, y0, x1, y1)
    End Function

    Private Shared Function InferMeasurementAxisFromBaselineHints(hints As BaselineMatcherHints) As String
        If hints Is Nothing OrElse String.IsNullOrWhiteSpace(hints.MeasurementAxisEx) Then Return Nothing
        Dim text = hints.MeasurementAxisEx.ToLowerInvariant()
        If text.Contains("horizontal") OrElse text = "1" OrElse text.Contains("igdimaxismodedefault") Then
            Dim dx = Math.Abs(hints.Anchor1SheetX - hints.Anchor0SheetX)
            Dim dy = Math.Abs(hints.Anchor1SheetY - hints.Anchor0SheetY)
            If dy <= AnchorAxisTolerance AndAlso dx > AnchorAxisTolerance Then Return "horizontal"
            If dx <= AnchorAxisTolerance AndAlso dy > AnchorAxisTolerance Then Return "vertical"
        End If
        If text.Contains("vertical") Then
            Return "vertical"
        End If
        If text.Contains("horizontal") Then
            Return "horizontal"
        End If
        Return Nothing
    End Function

    Private Shared Function InferMeasurementAxisFromAnchors(x0 As Double, y0 As Double, x1 As Double, y1 As Double) As String
        Dim dx = Math.Abs(x1 - x0)
        Dim dy = Math.Abs(y1 - y0)
        If dy <= AnchorAxisTolerance AndAlso dx > AnchorAxisTolerance Then Return "horizontal"
        If dx <= AnchorAxisTolerance AndAlso dy > AnchorAxisTolerance Then Return "vertical"
        If dx >= dy Then Return "horizontal"
        Return "vertical"
    End Function

    Private Shared Function FindLinesSupportingAnchor(lines As IList(Of DrawingViewLineInfo),
                                                      ax As Double,
                                                      ay As Double,
                                                      axis As String,
                                                      maxError As Double,
                                                      Optional allowNonPerpendicular As Boolean = False,
                                                      Optional hints As BaselineMatcherHints = Nothing,
                                                      Optional anchorIndex As Integer = 0) As List(Of DrawingViewLineInfo)
        Dim matches As New List(Of DrawingViewLineInfo)()
        If lines Is Nothing Then Return matches
        Dim ranked = lines.
            Select(Function(line) New With {
                .Line = line,
                .Err = AnchorPositionError(line, ax, ay, axis, maxError, allowNonPerpendicular),
                .NormErr = BaselineLineNormError(line, hints, anchorIndex)
            }).
            Where(Function(x) x.Line IsNot Nothing AndAlso x.Err <= maxError).
            OrderBy(Function(x) x.Err + x.NormErr * 0.02R).
            Take(If(hints IsNot Nothing AndAlso hints.ViewBboxValid, MaxLinesPerAnchor + 2, MaxLinesPerAnchor)).
            ToList()
        For Each item In ranked
            matches.Add(item.Line)
        Next
        Return matches
    End Function

    Private Shared Function BaselineLineNormError(line As DrawingViewLineInfo,
                                                  hints As BaselineMatcherHints,
                                                  anchorIndex As Integer) As Double
        If line Is Nothing OrElse hints Is Nothing OrElse Not hints.ViewBboxValid Then Return 0.0R
        Dim w = Math.Max(hints.ViewMaxX - hints.ViewMinX, 0.000001R)
        Dim h = Math.Max(hints.ViewMaxY - hints.ViewMinY, 0.000001R)
        Dim nu = (line.MidX - hints.ViewMinX) / w
        Dim nv = (line.MidY - hints.ViewMinY) / h
        If anchorIndex = 0 Then
            Return Math.Sqrt((nu - hints.Anchor0NormU) * (nu - hints.Anchor0NormU) +
                             (nv - hints.Anchor0NormV) * (nv - hints.Anchor0NormV))
        End If
        Return Math.Sqrt((nu - hints.Anchor1NormU) * (nu - hints.Anchor1NormU) +
                         (nv - hints.Anchor1NormV) * (nv - hints.Anchor1NormV))
    End Function

    Private Shared Function PerpendicularPenalty(line As DrawingViewLineInfo, axis As String, ax As Double, ay As Double, maxError As Double) As Double
        If IsLinePerpendicularToMeasurementAxis(line, axis) Then Return 0.0R
        If IsAxisAlignedFaceAttachment(line, ax, ay, axis, maxError) Then Return 0.0R
        Return AnchorNearestPenalty
    End Function

    Private Shared Function IsAxisAlignedFaceAttachment(line As DrawingViewLineInfo, ax As Double, ay As Double, axis As String, maxError As Double) As Boolean
        If line Is Nothing Then Return False
        If axis = "vertical" Then
            Dim lineX = (line.X1 + line.X2) * 0.5R
            Dim dx = Math.Abs(line.X1 - line.X2)
            Dim dy = Math.Abs(line.Y1 - line.Y2)
            If dx > dy Then Return False
            Return Math.Abs(lineX - ax) <= maxError
        End If
        Dim lineY = (line.Y1 + line.Y2) * 0.5R
        Dim ddx = Math.Abs(line.X1 - line.X2)
        Dim ddy = Math.Abs(line.Y1 - line.Y2)
        If ddy > ddx Then Return False
        Return Math.Abs(lineY - ay) <= maxError
    End Function

    Private Shared Function IsLinePerpendicularToMeasurementAxis(line As DrawingViewLineInfo, axis As String) As Boolean
        If line Is Nothing Then Return False
        Dim dx = Math.Abs(line.X2 - line.X1)
        Dim dy = Math.Abs(line.Y2 - line.Y1)
        Dim len = Math.Max(line.Length, 0.000001R)
        If axis = "horizontal" Then
            Return dx <= AnchorAxisTolerance OrElse (dx / len) <= LineAxisRatioTolerance
        End If
        Return dy <= AnchorAxisTolerance OrElse (dy / len) <= LineAxisRatioTolerance
    End Function

    Private Shared Function AnchorPositionError(line As DrawingViewLineInfo,
                                                ax As Double,
                                                ay As Double,
                                                axis As String,
                                                maxError As Double,
                                                Optional allowNonPerpendicular As Boolean = False) As Double
        If line Is Nothing Then Return Double.MaxValue
        Dim perpendicular = IsLinePerpendicularToMeasurementAxis(line, axis)
        If Not perpendicular AndAlso Not allowNonPerpendicular Then Return Double.MaxValue

        Dim closest = ClosestPointOnSegment(ax, ay, line.X1, line.Y1, line.X2, line.Y2)
        Dim dist = Math.Sqrt((closest.X - ax) * (closest.X - ax) + (closest.Y - ay) * (closest.Y - ay))
        If dist > maxError Then Return Double.MaxValue
        If Not perpendicular Then dist += AnchorNearestPenalty * 0.001R
        Return dist
    End Function

    Private Shared Function ClosestPointOnSegment(px As Double, py As Double,
                                                  x1 As Double, y1 As Double,
                                                  x2 As Double, y2 As Double) As SheetPoint2d
        Dim dx = x2 - x1
        Dim dy = y2 - y1
        Dim lenSq = dx * dx + dy * dy
        If lenSq <= 0.0000001R Then Return New SheetPoint2d With {.X = x1, .Y = y1}
        Dim t = ((px - x1) * dx + (py - y1) * dy) / lenSq
        t = Math.Max(0.0R, Math.Min(1.0R, t))
        Return New SheetPoint2d With {.X = x1 + t * dx, .Y = y1 + t * dy}
    End Function

    Private Structure SheetPoint2d
        Public X As Double
        Public Y As Double
    End Structure

    Private Shared Function SnapAnchorOnLine(line As DrawingViewLineInfo, ax As Double, ay As Double, axis As String) As SheetPoint2d
        Return ClosestPointOnSegment(ax, ay, line.X1, line.Y1, line.X2, line.Y2)
    End Function

    Private Shared Sub BuildLinearPairCandidates(dimSnap As DimensionDiagnosticSnapshot, view As ViewDiagnosticSnapshot, targetLength As Double)
        Dim lines = view.Geometry.Lines
        For i As Integer = 0 To lines.Count - 2
            Dim a = lines(i)
            If a Is Nothing Then Continue For
            For j As Integer = i + 1 To lines.Count - 1
                Dim b = lines(j)
                If b Is Nothing Then Continue For
                Dim dist = EstimateParallelDistance(a, b)
                If Double.IsNaN(dist) Then Continue For
                Dim delta = Math.Abs(dist - targetLength)
                Dim tol = Math.Max(MinLengthTolerance, Math.Abs(targetLength) * LengthToleranceRatio)
                If delta > tol * 4.0R Then Continue For
                Dim score = Math.Max(0.0R, 90.0R - (delta / Math.Max(tol, 0.001R)) * 20.0R)
                dimSnap.Candidates.Add(New ReconnectionCandidateSnapshot With {
                    .EntityKind = "DVLine2d",
                    .EntityIndex = a.Index,
                    .SecondEntityKind = "DVLine2d",
                    .SecondEntityIndex = b.Index,
                    .ViewName = view.ViewName,
                    .Score = score,
                    .MatchStrategy = "PARALLEL_PAIR",
                    .Description = String.Format(CultureInfo.InvariantCulture, "pair lines {0}+{1} dist~{2:0.###} target={3:0.###}",
                        a.Index, b.Index, dist, targetLength)
                })
            Next
        Next
    End Sub

    Private Shared Function EstimateParallelDistance(a As DrawingViewLineInfo, b As DrawingViewLineInfo) As Double
        If a Is Nothing OrElse b Is Nothing Then Return Double.NaN
        Dim oa = If(a.Orientation, "").ToLowerInvariant()
        Dim ob = If(b.Orientation, "").ToLowerInvariant()
        If oa <> ob AndAlso Not (oa.Contains("inclin") AndAlso ob.Contains("inclin")) Then Return Double.NaN
        If oa = "horizontal" OrElse oa.Contains("horizontal") Then Return Math.Abs(a.MidY - b.MidY)
        If oa = "vertical" OrElse oa.Contains("vertical") Then Return Math.Abs(a.MidX - b.MidX)
        Return Math.Sqrt((a.MidX - b.MidX) * (a.MidX - b.MidX) + (a.MidY - b.MidY) * (a.MidY - b.MidY))
    End Function

    Private Shared Function ScoreLineCandidate(line As DrawingViewLineInfo, cx As Double, cy As Double, targetLength As Double) As Double
        Dim dist = Math.Sqrt((line.MidX - cx) * (line.MidX - cx) + (line.MidY - cy) * (line.MidY - cy))
        Dim score = Math.Max(0.0R, 70.0R - dist)
        If Not Double.IsNaN(targetLength) Then
            Dim delta = Math.Abs(line.Length - targetLength)
            Dim tol = Math.Max(MinLengthTolerance, Math.Abs(targetLength) * LengthToleranceRatio)
            score += Math.Max(0.0R, 30.0R - (delta / Math.Max(tol, 0.001R)) * 10.0R)
        End If
        Return score
    End Function

    Private Shared Sub BuildRadialCandidates(dimSnap As DimensionDiagnosticSnapshot, view As ViewDiagnosticSnapshot)
        Dim cx = (dimSnap.RangeMinX + dimSnap.RangeMaxX) * 0.5R
        Dim cy = (dimSnap.RangeMinY + dimSnap.RangeMaxY) * 0.5R
        Dim targetRadius = If(dimSnap.HasNominalValue, Math.Abs(dimSnap.NominalValue) * 0.5R, Double.NaN)
        If dimSnap.DimType IsNot Nothing AndAlso dimSnap.DimType.ToLowerInvariant().Contains("diameter") AndAlso dimSnap.HasNominalValue Then
            targetRadius = Math.Abs(dimSnap.NominalValue) * 0.5R
        End If
        If dimSnap.DimType IsNot Nothing AndAlso dimSnap.DimType.ToLowerInvariant().Contains("radius") AndAlso dimSnap.HasNominalValue Then
            targetRadius = Math.Abs(dimSnap.NominalValue)
        End If

        For Each circle In view.Geometry.Circles
            If circle Is Nothing Then Continue For
            Dim score = ScoreCircleCandidate(circle, cx, cy, targetRadius)
            If score < LowMatchThreshold Then Continue For
            dimSnap.Candidates.Add(New ReconnectionCandidateSnapshot With {
                .EntityKind = "DVCircle2d",
                .EntityIndex = circle.Index,
                .ViewName = view.ViewName,
                .Score = score,
                .Description = String.Format(CultureInfo.InvariantCulture, "circle idx={0} r={1:0.###} center=({2:0.###},{3:0.###})",
                    circle.Index, circle.Radius, circle.CenterX, circle.CenterY)
            })
        Next

        For Each arc In view.Geometry.Arcs
            If arc Is Nothing Then Continue For
            Dim score = ScoreArcCandidate(arc, cx, cy, targetRadius)
            If score < LowMatchThreshold Then Continue For
            dimSnap.Candidates.Add(New ReconnectionCandidateSnapshot With {
                .EntityKind = "DVArc2d",
                .EntityIndex = arc.Index,
                .ViewName = view.ViewName,
                .Score = score,
                .Description = String.Format(CultureInfo.InvariantCulture, "arc idx={0} r={1:0.###} center=({2:0.###},{3:0.###})",
                    arc.Index, arc.Radius, arc.CenterX, arc.CenterY)
            })
        Next
    End Sub

    Private Shared Function ScoreCircleCandidate(circle As DrawingViewCircleInfo, cx As Double, cy As Double, targetRadius As Double) As Double
        Dim dist = Math.Sqrt((circle.CenterX - cx) * (circle.CenterX - cx) + (circle.CenterY - cy) * (circle.CenterY - cy))
        Dim score = Math.Max(0.0R, 75.0R - dist)
        If Not Double.IsNaN(targetRadius) Then
            Dim delta = Math.Abs(circle.Radius - targetRadius)
            Dim tol = Math.Max(MinRadiusTolerance, Math.Abs(targetRadius) * RadiusToleranceRatio)
            score += Math.Max(0.0R, 25.0R - (delta / Math.Max(tol, 0.001R)) * 10.0R)
        End If
        Return score
    End Function

    Private Shared Function ScoreArcCandidate(arc As DrawingViewArcInfo, cx As Double, cy As Double, targetRadius As Double) As Double
        Dim dist = Math.Sqrt((arc.CenterX - cx) * (arc.CenterX - cx) + (arc.CenterY - cy) * (arc.CenterY - cy))
        Dim score = Math.Max(0.0R, 70.0R - dist)
        If Not Double.IsNaN(targetRadius) Then
            Dim delta = Math.Abs(arc.Radius - targetRadius)
            Dim tol = Math.Max(MinRadiusTolerance, Math.Abs(targetRadius) * RadiusToleranceRatio)
            score += Math.Max(0.0R, 25.0R - (delta / Math.Max(tol, 0.001R)) * 10.0R)
        End If
        Return score
    End Function

    Private Shared Sub BuildAngleCandidates(dimSnap As DimensionDiagnosticSnapshot, view As ViewDiagnosticSnapshot)
        Dim cx = (dimSnap.RangeMinX + dimSnap.RangeMaxX) * 0.5R
        Dim cy = (dimSnap.RangeMinY + dimSnap.RangeMaxY) * 0.5R
        For Each line In view.Geometry.Lines
            If line Is Nothing Then Continue For
            Dim dist = Math.Sqrt((line.MidX - cx) * (line.MidX - cx) + (line.MidY - cy) * (line.MidY - cy))
            If dist > PositionTolerance * 4.0R Then Continue For
            dimSnap.Candidates.Add(New ReconnectionCandidateSnapshot With {
                .EntityKind = "DVLine2d",
                .EntityIndex = line.Index,
                .ViewName = view.ViewName,
                .Score = Math.Max(0.0R, 65.0R - dist),
                .Description = String.Format(CultureInfo.InvariantCulture, "angle candidate line idx={0} orient={1}", line.Index, line.Orientation)
            })
        Next
    End Sub

    Public Shared Function BuildTopCandidatesSummary(dimSnap As DimensionDiagnosticSnapshot, maxItems As Integer) As String
        If dimSnap Is Nothing OrElse dimSnap.Candidates.Count = 0 Then Return ""
        Dim ordered = dimSnap.Candidates.OrderBy(Function(c) c.Rank).Take(Math.Max(1, maxItems)).ToList()
        Dim parts As New List(Of String)()
        For Each c In ordered
            Dim nominalPart = If(Double.IsNaN(c.NominalDelta), "", " nomD=" & c.NominalDelta.ToString("0.######", CultureInfo.InvariantCulture))
            parts.Add(String.Format(CultureInfo.InvariantCulture,
                "#{0} score={1:0.##} {2} L{3}+{4}{5}",
                c.Rank, c.Score, If(c.MatchStrategy, ""), c.EntityIndex, c.SecondEntityIndex, nominalPart))
        Next
        Return String.Join(" | ", parts)
    End Function

    Public Shared Sub RankCandidates(dimSnap As DimensionDiagnosticSnapshot)
        If dimSnap Is Nothing Then Return
        Dim ordered = dimSnap.Candidates.
            OrderByDescending(Function(c) c.Score).
            ThenBy(Function(c) c.AnchorFitError).
            Take(5).ToList()
        dimSnap.Candidates.Clear()
        Dim rank As Integer = 1
        For Each item In ordered
            item.Rank = rank
            dimSnap.Candidates.Add(item)
            rank += 1
        Next
    End Sub

End Class
