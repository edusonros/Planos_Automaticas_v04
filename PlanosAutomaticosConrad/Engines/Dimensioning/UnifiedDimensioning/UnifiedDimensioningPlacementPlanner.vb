Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.CleanDimensioning

Namespace UnifiedDimensioning

    Public NotInheritable Class UnifiedDimensioningPlacementPlanner
        Private Const SheetTolerance As Double = 0.0005R

        Private Sub New()
        End Sub

        Public Shared Function DescribeLane(candidate As UnifiedDimensionCandidateInfo,
                                            log As Action(Of String)) As String
            If candidate Is Nothing OrElse candidate.Candidate Is Nothing Then Return ""

            Dim laneText As String = candidate.Candidate.Side & ":L" & candidate.Candidate.LaneLevel.ToString(CultureInfo.InvariantCulture)
            log?.Invoke("[UNIDIM][PLACE][LANE] view=" & candidate.ViewName &
                        " name=" & candidate.Candidate.Name &
                        " lane=" & laneText)
            log?.Invoke("[UNIDIM][PLACE][OFFSET] view=" & candidate.ViewName &
                        " name=" & candidate.Candidate.Name &
                        " track=" & Math.Round(candidate.Candidate.AppliedTrackDistance, 4).ToString("0.####", CultureInfo.InvariantCulture))
            Return laneText
        End Function

        Public Shared Function TryPrepareCandidateLane(candidate As UnifiedDimensionCandidateInfo,
                                                       currentProfile As UnifiedDimensioningViewProfile,
                                                       profiles As IList(Of UnifiedDimensioningViewProfile),
                                                       sheetBounds As UnifiedSheetBoundsInfo,
                                                       reservedZones As IList(Of ReservedZone),
                                                       log As Action(Of String),
                                                       ByRef finalReason As String) As Boolean
            finalReason = ""
            If candidate Is Nothing OrElse candidate.Candidate Is Nothing OrElse currentProfile Is Nothing OrElse currentProfile.View Is Nothing Then
                finalReason = "Unknown"
                Return False
            End If

            If RequiresNoTrackPlanning(candidate.Candidate.Kind) Then
                candidate.Candidate.Side = If(String.IsNullOrWhiteSpace(candidate.Candidate.Side), "AUTO", candidate.Candidate.Side)
                candidate.Candidate.LaneLevel = Math.Max(1, candidate.Candidate.LaneLevel)
                Return True
            End If

            If currentProfile.BboxSuspect Then
                finalReason = "BBoxSuspect"
                log?.Invoke("[UNIDIM][TRACK][NO_SAFE_LANE] view=" & candidate.ViewName &
                            " name=" & candidate.Candidate.Name &
                            " reason=" & finalReason)
                Return False
            End If

            Dim sideAttempts = BuildSideOrder(candidate.Candidate, currentProfile.View)
            Dim rejectionCounts As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
            Dim laneLevels = BuildLaneOrder(candidate.Candidate)

            log?.Invoke("[UNIDIM][TRACK][ENTER] view=" & candidate.ViewName &
                        " name=" & candidate.Candidate.Name &
                        " kind=" & candidate.Candidate.Kind.ToString())

            For Each side In sideAttempts
                log?.Invoke("[UNIDIM][TRACK][TRY_SIDE] view=" & candidate.ViewName &
                            " name=" & candidate.Candidate.Name &
                            " side=" & side)

                For Each lane In laneLevels
                    log?.Invoke("[UNIDIM][TRACK][TRY_LANE] view=" & candidate.ViewName &
                                " name=" & candidate.Candidate.Name &
                                " side=" & side &
                                " lane=" & lane.ToString(CultureInfo.InvariantCulture))

                    Dim estMinX As Double = 0, estMinY As Double = 0, estMaxX As Double = 0, estMaxY As Double = 0
                    Dim trackDistance As Double = 0
                    EstimateDimensionZone(candidate.Candidate, currentProfile.View, side, lane, estMinX, estMinY, estMaxX, estMaxY, trackDistance)

                    Dim rejectReason = EvaluateEstimatedZone(candidate, currentProfile.View, profiles, sheetBounds, reservedZones, estMinX, estMinY, estMaxX, estMaxY)
                    If String.IsNullOrWhiteSpace(rejectReason) Then
                        candidate.Candidate.Side = side
                        candidate.Candidate.LaneLevel = lane
                        candidate.Candidate.AppliedTrackDistance = trackDistance
                        candidate.PlannerSideTried = side & ":L" & lane.ToString(CultureInfo.InvariantCulture)
                        log?.Invoke("[UNIDIM][TRACK][SELECTED] view=" & candidate.ViewName &
                                    " name=" & candidate.Candidate.Name &
                                    " lane=" & candidate.PlannerSideTried &
                                    " track=" & trackDistance.ToString("0.####", CultureInfo.InvariantCulture))
                        Return True
                    End If

                    IncrementCounter(rejectionCounts, rejectReason)
                    log?.Invoke("[UNIDIM][TRACK][REJECT_" & rejectReason.ToUpperInvariant() & "] view=" & candidate.ViewName &
                                " name=" & candidate.Candidate.Name &
                                " side=" & side &
                                " lane=" & lane.ToString(CultureInfo.InvariantCulture))
                Next
            Next

            finalReason = PickDominantReason(rejectionCounts)
            If String.IsNullOrWhiteSpace(finalReason) Then finalReason = "NoSafeLane"
            candidate.PlannerReason = finalReason
            log?.Invoke("[UNIDIM][TRACK][NO_SAFE_LANE] view=" & candidate.ViewName &
                        " name=" & candidate.Candidate.Name &
                        " reason=" & finalReason)
            Return False
        End Function

        Private Shared Function BuildSideOrder(candidate As CleanPlannedDimension,
                                               view As DimensionableViewInfo) As List(Of String)
            Dim result As New List(Of String)()
            If candidate Is Nothing Then Return result

            Select Case candidate.Kind
                Case CleanDimensionCandidateKind.TotalHorizontal, CleanDimensionCandidateKind.HoleCenterX, CleanDimensionCandidateKind.FlatSideHorizontal
                    AddSide(result, "TOP")
                    AddSide(result, "BOTTOM")
                    AddSide(result, "LEFT")
                    AddSide(result, "RIGHT")
                Case CleanDimensionCandidateKind.TotalVertical, CleanDimensionCandidateKind.HoleCenterY, CleanDimensionCandidateKind.FlatSideVertical
                    AddSide(result, "LEFT")
                    AddSide(result, "RIGHT")
                    AddSide(result, "TOP")
                    AddSide(result, "BOTTOM")
                Case CleanDimensionCandidateKind.HoleDiameter, CleanDimensionCandidateKind.Radius
                    For Each side In FindNearestExteriorSides(candidate, view)
                        AddSide(result, side)
                    Next
                Case Else
                    AddSide(result, If(String.IsNullOrWhiteSpace(candidate.Side), "AUTO", candidate.Side))
            End Select

            If result.Count = 0 Then AddSide(result, If(String.IsNullOrWhiteSpace(candidate.Side), "AUTO", candidate.Side))
            Return result
        End Function

        Private Shared Function BuildLaneOrder(candidate As CleanPlannedDimension) As List(Of Integer)
            Dim lane0 = Math.Max(1, candidate.LaneLevel)
            Return New List(Of Integer) From {
                lane0,
                Math.Min(4, lane0 + 1),
                Math.Min(4, lane0 + 2),
                Math.Max(1, lane0 - 1)
            }.Distinct().ToList()
        End Function

        Private Shared Function RequiresNoTrackPlanning(kind As CleanDimensionCandidateKind) As Boolean
            Return kind = CleanDimensionCandidateKind.InclinedLength OrElse
                   kind = CleanDimensionCandidateKind.HoleDiameter OrElse
                   kind = CleanDimensionCandidateKind.Radius OrElse
                   kind = CleanDimensionCandidateKind.SplineLength OrElse
                   kind = CleanDimensionCandidateKind.SlotLength OrElse
                   kind = CleanDimensionCandidateKind.SlotWidth OrElse
                   kind = CleanDimensionCandidateKind.Angle
        End Function

        Private Shared Function FindNearestExteriorSides(candidate As CleanPlannedDimension,
                                                         view As DimensionableViewInfo) As IEnumerable(Of String)
            Dim sides As New List(Of Tuple(Of String, Double))()
            If candidate Is Nothing OrElse view Is Nothing Then Return {"TOP", "RIGHT", "BOTTOM", "LEFT"}

            Dim cx = (candidate.SheetFromX + candidate.SheetToX) * 0.5R
            Dim cy = (candidate.SheetFromY + candidate.SheetToY) * 0.5R
            sides.Add(Tuple.Create("TOP", Math.Abs(view.SheetMaxY - cy)))
            sides.Add(Tuple.Create("BOTTOM", Math.Abs(cy - view.SheetMinY)))
            sides.Add(Tuple.Create("RIGHT", Math.Abs(view.SheetMaxX - cx)))
            sides.Add(Tuple.Create("LEFT", Math.Abs(cx - view.SheetMinX)))
            Return sides.OrderBy(Function(t) t.Item2).Select(Function(t) t.Item1).ToList()
        End Function

        Private Shared Sub EstimateDimensionZone(candidate As CleanPlannedDimension,
                                                 view As DimensionableViewInfo,
                                                 side As String,
                                                 lane As Integer,
                                                 ByRef minX As Double,
                                                 ByRef minY As Double,
                                                 ByRef maxX As Double,
                                                 ByRef maxY As Double,
                                                 ByRef trackDistance As Double)
            Dim bodyWidth = Math.Max(0.001R, Math.Abs(view.SheetMaxX - view.SheetMinX))
            Dim bodyHeight = Math.Max(0.001R, Math.Abs(view.SheetMaxY - view.SheetMinY))
            Dim laneOffset = Math.Max(Math.Max(bodyWidth, bodyHeight) * 0.08R, 0.01R) * lane
            Dim band = Math.Max(Math.Min(bodyWidth, bodyHeight) * 0.14R, 0.012R)
            Dim pad = Math.Max(Math.Min(bodyWidth, bodyHeight) * 0.03R, 0.004R)
            Dim spanMinX = Math.Min(candidate.SheetFromX, candidate.SheetToX)
            Dim spanMaxX = Math.Max(candidate.SheetFromX, candidate.SheetToX)
            Dim spanMinY = Math.Min(candidate.SheetFromY, candidate.SheetToY)
            Dim spanMaxY = Math.Max(candidate.SheetFromY, candidate.SheetToY)

            Select Case side.ToUpperInvariant()
                Case "TOP"
                    minX = spanMinX - pad
                    maxX = spanMaxX + pad
                    minY = view.SheetMaxY + laneOffset
                    maxY = minY + band
                    trackDistance = laneOffset
                Case "BOTTOM"
                    minX = spanMinX - pad
                    maxX = spanMaxX + pad
                    maxY = view.SheetMinY - laneOffset
                    minY = maxY - band
                    trackDistance = laneOffset
                Case "RIGHT"
                    minY = spanMinY - pad
                    maxY = spanMaxY + pad
                    minX = view.SheetMaxX + laneOffset
                    maxX = minX + band
                    trackDistance = laneOffset
                Case Else
                    minY = spanMinY - pad
                    maxY = spanMaxY + pad
                    maxX = view.SheetMinX - laneOffset
                    minX = maxX - band
                    trackDistance = laneOffset
            End Select
        End Sub

        Private Shared Function EvaluateEstimatedZone(candidate As UnifiedDimensionCandidateInfo,
                                                      view As DimensionableViewInfo,
                                                      profiles As IList(Of UnifiedDimensioningViewProfile),
                                                      sheetBounds As UnifiedSheetBoundsInfo,
                                                      reservedZones As IList(Of ReservedZone),
                                                      minX As Double,
                                                      minY As Double,
                                                      maxX As Double,
                                                      maxY As Double) As String
            If sheetBounds IsNot Nothing Then
                If maxX < sheetBounds.MinX - SheetTolerance OrElse
                   minX > sheetBounds.MaxX + SheetTolerance OrElse
                   maxY < sheetBounds.MinY - SheetTolerance OrElse
                   minY > sheetBounds.MaxY + SheetTolerance Then
                    Return "OutOfSheet"
                End If
            End If

            If reservedZones IsNot Nothing Then
                For Each zone In reservedZones
                    If zone Is Nothing Then Continue For
                    If Intersects(minX, minY, maxX, maxY, zone.MinX, zone.MinY, zone.MaxX, zone.MaxY) Then
                        Return "ProtectedZone"
                    End If
                Next
            End If

            If profiles IsNot Nothing Then
                For Each other In profiles
                    If other Is Nothing OrElse other.View Is Nothing Then Continue For
                    If other.View.ViewIndex = view.ViewIndex Then Continue For
                    If other.IsIsometricLike Then Continue For
                    If Not String.IsNullOrWhiteSpace(view.SheetName) AndAlso
                       Not String.IsNullOrWhiteSpace(other.View.SheetName) AndAlso
                       Not String.Equals(view.SheetName, other.View.SheetName, StringComparison.OrdinalIgnoreCase) Then Continue For
                    If Intersects(minX, minY, maxX, maxY,
                                  other.View.SheetMinX,
                                  other.View.SheetMinY,
                                  other.View.SheetMaxX,
                                  other.View.SheetMaxY) Then
                        Return "OtherViewCollision"
                    End If
                Next
            End If

            Dim bodyWidth = Math.Max(0.001R, Math.Abs(view.SheetMaxX - view.SheetMinX))
            Dim bodyHeight = Math.Max(0.001R, Math.Abs(view.SheetMaxY - view.SheetMinY))
            Dim maxGap = Math.Max(bodyWidth, bodyHeight) * 1.25R
            If DistanceFromBody(view, minX, minY, maxX, maxY) > maxGap Then
                Return "TooFarFromView"
            End If

            If Intersects(minX, minY, maxX, maxY, view.SheetMinX, view.SheetMinY, view.SheetMaxX, view.SheetMaxY) Then
                Return "NoSafeLane"
            End If

            If candidate IsNot Nothing AndAlso candidate.Candidate IsNot Nothing AndAlso
               (candidate.Candidate.Kind = CleanDimensionCandidateKind.HoleCenterX OrElse candidate.Candidate.Kind = CleanDimensionCandidateKind.HoleCenterY) Then
                If Not IsCollinear(candidate.Candidate) Then
                    Return "CandidateNotCollinear"
                End If
            End If

            Return ""
        End Function

        Private Shared Function IsCollinear(candidate As CleanPlannedDimension) As Boolean
            If candidate Is Nothing Then Return True
            Dim tol = 0.003R
            If candidate.Kind = CleanDimensionCandidateKind.HoleCenterX Then
                Return Math.Abs(candidate.SheetFromY - candidate.SheetToY) <= tol OrElse candidate.SourceLine1 IsNot Nothing
            End If
            If candidate.Kind = CleanDimensionCandidateKind.HoleCenterY Then
                Return Math.Abs(candidate.SheetFromX - candidate.SheetToX) <= tol OrElse candidate.SourceLine1 IsNot Nothing
            End If
            Return True
        End Function

        Private Shared Function DistanceFromBody(view As DimensionableViewInfo,
                                                 minX As Double,
                                                 minY As Double,
                                                 maxX As Double,
                                                 maxY As Double) As Double
            If view Is Nothing Then Return Double.MaxValue

            Dim dx As Double = 0.0R
            If maxX < view.SheetMinX Then
                dx = view.SheetMinX - maxX
            ElseIf minX > view.SheetMaxX Then
                dx = minX - view.SheetMaxX
            End If

            Dim dy As Double = 0.0R
            If maxY < view.SheetMinY Then
                dy = view.SheetMinY - maxY
            ElseIf minY > view.SheetMaxY Then
                dy = minY - view.SheetMaxY
            End If

            Return Math.Max(dx, dy)
        End Function

        Private Shared Function Intersects(aMinX As Double,
                                           aMinY As Double,
                                           aMaxX As Double,
                                           aMaxY As Double,
                                           bMinX As Double,
                                           bMinY As Double,
                                           bMaxX As Double,
                                           bMaxY As Double) As Boolean
            Return Not (aMaxX < bMinX OrElse aMinX > bMaxX OrElse aMaxY < bMinY OrElse aMinY > bMaxY)
        End Function

        Private Shared Sub AddSide(items As IList(Of String), side As String)
            If items Is Nothing OrElse String.IsNullOrWhiteSpace(side) Then Return
            If Not items.Contains(side, StringComparer.OrdinalIgnoreCase) Then items.Add(side)
        End Sub

        Private Shared Sub IncrementCounter(dict As IDictionary(Of String, Integer), key As String)
            If dict Is Nothing OrElse String.IsNullOrWhiteSpace(key) Then Return
            If Not dict.ContainsKey(key) Then dict(key) = 0
            dict(key) += 1
        End Sub

        Private Shared Function PickDominantReason(dict As IDictionary(Of String, Integer)) As String
            If dict Is Nothing OrElse dict.Count = 0 Then Return ""
            Return dict.OrderByDescending(Function(kv) kv.Value).ThenBy(Function(kv) kv.Key).First().Key
        End Function
    End Class

End Namespace
