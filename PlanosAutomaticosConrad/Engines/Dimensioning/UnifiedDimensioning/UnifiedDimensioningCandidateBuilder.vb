Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.CleanDimensioning

Namespace UnifiedDimensioning

    Public NotInheritable Class UnifiedDimensioningCandidateBuilder
        Private Sub New()
        End Sub

        Public Shared Function Build(plan As CleanDimensioningPlan,
                                     profiles As IList(Of UnifiedDimensioningViewProfile),
                                     log As Action(Of String)) As List(Of UnifiedDimensionCandidateInfo)
            Dim result As New List(Of UnifiedDimensionCandidateInfo)()
            If plan Is Nothing OrElse plan.ViewStudies Is Nothing Then Return result

            Dim diameterGroups As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
            Dim radiusGroups As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)

            For Each st In plan.ViewStudies
                If st Is Nothing OrElse st.View Is Nothing OrElse st.Candidates Is Nothing Then Continue For
                Dim profile = profiles.FirstOrDefault(Function(p) p IsNot Nothing AndAlso p.View IsNot Nothing AndAlso p.View.ViewIndex = st.View.ViewIndex)
                Dim isFlat = IsFlatView(st.View.ViewIndex, profiles)
                Dim isPrimary = (profile IsNot Nothing AndAlso profile.IsPrimary)

                AddHoleFallbackCandidates(st, profiles, log)

                For Each candidate In st.Candidates
                    If candidate Is Nothing Then Continue For

                    Dim info As New UnifiedDimensionCandidateInfo With {
                        .Candidate = candidate,
                        .ViewName = candidate.ViewName,
                        .ViewIndex = candidate.ViewIndex,
                        .IsFlatView = isFlat,
                        .IsPrimaryView = isPrimary,
                        .Priority = ComputePriority(candidate.Kind, isFlat, isPrimary, profile),
                        .SemanticKey = BuildSemanticKey(candidate)
                    }

                    If Not ShouldKeepCandidate(info, profile, log) Then
                        info.ResultState = UnifiedDimensionValidationState.Skipped
                        If String.IsNullOrWhiteSpace(info.ResultReason) Then info.ResultReason = "quality_filter"
                        log?.Invoke("[UNIDIM][CAND][DROP] view=" & info.ViewName &
                                    " name=" & info.Candidate.Name &
                                    " reason=" & info.ResultReason)
                        Continue For
                    End If

                    If candidate.Kind = CleanDimensionCandidateKind.HoleDiameter Then
                        Dim groupKey = candidate.ViewName & "|D|" & Math.Round(candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture)
                        If Not diameterGroups.ContainsKey(groupKey) Then diameterGroups(groupKey) = 0
                        diameterGroups(groupKey) += 1
                    ElseIf candidate.Kind = CleanDimensionCandidateKind.Radius Then
                        Dim radiusKey = candidate.ViewName & "|R|" & Math.Round(candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture)
                        If Not radiusGroups.ContainsKey(radiusKey) Then radiusGroups(radiusKey) = 0
                        radiusGroups(radiusKey) += 1
                    End If

                    LogCandidateKind(candidate, log)
                    result.Add(info)
                Next
            Next

            For Each info In result
                If info Is Nothing OrElse info.Candidate Is Nothing Then Continue For
                If info.Candidate.Kind = CleanDimensionCandidateKind.HoleDiameter Then
                    Dim groupKey = info.Candidate.ViewName & "|D|" & Math.Round(info.Candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture)
                    Dim count = If(diameterGroups.ContainsKey(groupKey), diameterGroups(groupKey), 1)
                    info.GroupCount = count
                    If count > 1 Then info.DisplayPrefix = count.ToString(CultureInfo.InvariantCulture) & "x "
                ElseIf info.Candidate.Kind = CleanDimensionCandidateKind.Radius Then
                    Dim radiusKey = info.Candidate.ViewName & "|R|" & Math.Round(info.Candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture)
                    info.GroupCount = If(radiusGroups.ContainsKey(radiusKey), radiusGroups(radiusKey), 1)
                End If
            Next

            Return ApplyDensityControl(result, profiles, log)
        End Function

        Private Shared Function ComputePriority(kind As CleanDimensionCandidateKind,
                                                isFlat As Boolean,
                                                isPrimary As Boolean,
                                                profile As UnifiedDimensioningViewProfile) As Integer
            Dim basePriority As Integer
            Select Case kind
                Case CleanDimensionCandidateKind.TotalHorizontal, CleanDimensionCandidateKind.TotalVertical
                    basePriority = 1000
                Case CleanDimensionCandidateKind.FlatSideHorizontal, CleanDimensionCandidateKind.FlatSideVertical
                    basePriority = 900
                Case CleanDimensionCandidateKind.HoleCenterX, CleanDimensionCandidateKind.HoleCenterY
                    basePriority = 820
                Case CleanDimensionCandidateKind.HoleDiameter
                    basePriority = 760
                Case CleanDimensionCandidateKind.SlotWidth, CleanDimensionCandidateKind.SlotLength
                    basePriority = 700
                Case CleanDimensionCandidateKind.InclinedLength
                    basePriority = 660
                Case CleanDimensionCandidateKind.Radius
                    basePriority = 520
                Case CleanDimensionCandidateKind.SplineLength
                    basePriority = 420
                Case Else
                    basePriority = 400
            End Select

            If isFlat Then basePriority += 150
            If isPrimary Then basePriority += 250
            If profile IsNot Nothing AndAlso profile.View IsNot Nothing AndAlso profile.View.RoleCandidate = CleanDimensionableViewRole.MainOrPatternView Then
                basePriority += 90
            End If
            Return basePriority
        End Function

        Private Shared Function ShouldKeepCandidate(info As UnifiedDimensionCandidateInfo,
                                                    profile As UnifiedDimensioningViewProfile,
                                                    log As Action(Of String)) As Boolean
            If info Is Nothing OrElse info.Candidate Is Nothing Then Return False
            Dim candidate = info.Candidate

            If profile IsNot Nothing AndAlso profile.View IsNot Nothing AndAlso profile.View.IsSmallDetailView Then
                If candidate.Kind = CleanDimensionCandidateKind.Radius OrElse
                   candidate.Kind = CleanDimensionCandidateKind.SplineLength Then
                    info.ResultReason = "small_detail_view_low_value"
                    Return False
                End If
            End If

            If candidate.Kind = CleanDimensionCandidateKind.Radius Then
                If Not IsUsefulRadius(candidate, profile) Then
                    info.ResultReason = "radius_pruned_non_manufacturing"
                    Return False
                End If
            End If

            If candidate.Kind = CleanDimensionCandidateKind.InclinedLength Then
                If Math.Abs(candidate.ExpectedValue) < 0.01R Then
                    info.ResultReason = "inclined_micro_pruned"
                    Return False
                End If
            End If

            If candidate.Kind = CleanDimensionCandidateKind.HoleCenterX OrElse candidate.Kind = CleanDimensionCandidateKind.HoleCenterY Then
                If Not IsValidHoleChainCandidate(candidate) Then
                    info.ResultReason = "hole_chain_not_collinear"
                    Return False
                End If
            End If

            If candidate.Kind = CleanDimensionCandidateKind.FlatSideHorizontal OrElse
               candidate.Kind = CleanDimensionCandidateKind.FlatSideVertical Then
                If IsMicroDimension(candidate, profile) Then
                    info.ResultReason = "micro_dimension_pruned"
                    Return False
                End If
            End If

            If profile IsNot Nothing AndAlso profile.ProfileName = "rotated_or_inclined" Then
                If candidate.Kind = CleanDimensionCandidateKind.TotalHorizontal OrElse
                   candidate.Kind = CleanDimensionCandidateKind.TotalVertical OrElse
                   candidate.Kind = CleanDimensionCandidateKind.HoleCenterX OrElse
                   candidate.Kind = CleanDimensionCandidateKind.HoleCenterY Then
                    info.Priority -= 180
                End If
            End If

            Return True
        End Function

        Private Shared Function IsUsefulRadius(candidate As CleanPlannedDimension,
                                               profile As UnifiedDimensioningViewProfile) As Boolean
            If candidate Is Nothing Then Return False
            If candidate.SourceArc1 Is Nothing Then Return False

            Dim sheetRadius = Math.Abs(candidate.SourceArc1.SheetRadius)
            If sheetRadius <= 0.0R Then Return False
            If Math.Abs(candidate.ExpectedValue) > 1.5R Then Return False

            Dim bodyWidth = Math.Max(0.001R, Math.Abs(candidate.BodySheetMaxX - candidate.BodySheetMinX))
            Dim bodyHeight = Math.Max(0.001R, Math.Abs(candidate.BodySheetMaxY - candidate.BodySheetMinY))
            Dim bodySpan = Math.Max(bodyWidth, bodyHeight)

            If sheetRadius > bodySpan * 0.7R Then Return False
            If profile IsNot Nothing AndAlso Not profile.IsPrimary AndAlso sheetRadius > bodySpan * 0.45R Then Return False
            If profile IsNot Nothing AndAlso profile.View IsNot Nothing AndAlso profile.View.ArcsCount > 8 AndAlso sheetRadius < bodySpan * 0.03R Then Return False

            Return True
        End Function

        Private Shared Function IsValidHoleChainCandidate(candidate As CleanPlannedDimension) As Boolean
            If candidate Is Nothing Then Return False
            Dim tol = 0.003R
            If candidate.Kind = CleanDimensionCandidateKind.HoleCenterX Then
                If candidate.SourceCircle1 IsNot Nothing AndAlso candidate.SourceCircle2 IsNot Nothing Then
                    Return Math.Abs(candidate.SourceCircle1.SheetCenterY - candidate.SourceCircle2.SheetCenterY) <= tol
                End If
                Return candidate.SourceLine1 IsNot Nothing
            End If
            If candidate.Kind = CleanDimensionCandidateKind.HoleCenterY Then
                If candidate.SourceCircle1 IsNot Nothing AndAlso candidate.SourceCircle2 IsNot Nothing Then
                    Return Math.Abs(candidate.SourceCircle1.SheetCenterX - candidate.SourceCircle2.SheetCenterX) <= tol
                End If
                Return candidate.SourceLine1 IsNot Nothing
            End If
            Return True
        End Function

        Private Shared Function IsMicroDimension(candidate As CleanPlannedDimension,
                                                 profile As UnifiedDimensioningViewProfile) As Boolean
            If candidate Is Nothing OrElse profile Is Nothing OrElse profile.View Is Nothing Then Return False

            Dim span As Double
            If candidate.Kind = CleanDimensionCandidateKind.FlatSideHorizontal Then
                span = Math.Abs(candidate.SheetToX - candidate.SheetFromX)
                Return span < Math.Max(profile.View.WidthSheet * 0.04R, 0.01R)
            End If

            span = Math.Abs(candidate.SheetToY - candidate.SheetFromY)
            Return span < Math.Max(profile.View.HeightSheet * 0.04R, 0.01R)
        End Function

        Private Shared Function ApplyDensityControl(candidates As IList(Of UnifiedDimensionCandidateInfo),
                                                    profiles As IList(Of UnifiedDimensioningViewProfile),
                                                    log As Action(Of String)) As List(Of UnifiedDimensionCandidateInfo)
            Dim kept As New List(Of UnifiedDimensionCandidateInfo)()
            If candidates Is Nothing Then Return kept

            For Each group In candidates.GroupBy(Function(c) c.ViewIndex)
                Dim profile = profiles.FirstOrDefault(Function(p) p IsNot Nothing AndAlso p.View IsNot Nothing AndAlso p.View.ViewIndex = group.Key)
                Dim maxPerView As Integer = If(profile IsNot Nothing AndAlso profile.IsPrimary, 18, 10)
                If profile IsNot Nothing AndAlso profile.IsTrueFlat Then maxPerView = 16

                Dim keptHere As New List(Of UnifiedDimensionCandidateInfo)()
                Dim counters As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)

                For Each item In group.OrderByDescending(Function(c) c.Priority).ThenBy(Function(c) c.Candidate.Name)
                    Dim typeName = item.Candidate.Kind.ToString()
                    Dim typeCap = GetTypeCap(item.Candidate.Kind, profile)
                    Dim current = If(counters.ContainsKey(typeName), counters(typeName), 0)

                    If keptHere.Count >= maxPerView OrElse current >= typeCap Then
                        item.ResultState = UnifiedDimensionValidationState.Skipped
                        item.ResultReason = "density_control"
                        log?.Invoke("[UNIDIM][CAND][DENSITY_DROP] view=" & item.ViewName &
                                    " name=" & item.Candidate.Name &
                                    " type=" & typeName)
                        Continue For
                    End If

                    counters(typeName) = current + 1
                    keptHere.Add(item)
                Next

                kept.AddRange(keptHere)
            Next

            Return kept.OrderByDescending(Function(c) c.Priority).ThenBy(Function(c) c.ViewIndex).ThenBy(Function(c) c.Candidate.Name).ToList()
        End Function

        Private Shared Function GetTypeCap(kind As CleanDimensionCandidateKind,
                                           profile As UnifiedDimensioningViewProfile) As Integer
            Select Case kind
                Case CleanDimensionCandidateKind.TotalHorizontal, CleanDimensionCandidateKind.TotalVertical
                    Return If(profile IsNot Nothing AndAlso profile.IsPrimary, 2, 1)
                Case CleanDimensionCandidateKind.HoleCenterX, CleanDimensionCandidateKind.HoleCenterY
                    Return If(profile IsNot Nothing AndAlso profile.IsPrimary, 8, 4)
                Case CleanDimensionCandidateKind.HoleDiameter
                    Return 6
                Case CleanDimensionCandidateKind.Radius
                    Return If(profile IsNot Nothing AndAlso profile.IsPrimary, 2, 1)
                Case CleanDimensionCandidateKind.FlatSideHorizontal, CleanDimensionCandidateKind.FlatSideVertical
                    Return 3
                Case Else
                    Return 3
            End Select
        End Function

        Private Shared Function BuildSemanticKey(candidate As CleanPlannedDimension) As String
            If candidate Is Nothing Then Return String.Empty
            Return String.Join("|", {
                candidate.ViewIndex.ToString(CultureInfo.InvariantCulture),
                candidate.Kind.ToString(),
                candidate.FromRole,
                candidate.ToRole,
                Math.Round(candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture),
                Math.Round(candidate.SheetFromX, 4).ToString("0.####", CultureInfo.InvariantCulture),
                Math.Round(candidate.SheetFromY, 4).ToString("0.####", CultureInfo.InvariantCulture),
                Math.Round(candidate.SheetToX, 4).ToString("0.####", CultureInfo.InvariantCulture),
                Math.Round(candidate.SheetToY, 4).ToString("0.####", CultureInfo.InvariantCulture)
            })
        End Function

        Private Shared Function IsFlatView(viewIndex As Integer,
                                           profiles As IList(Of UnifiedDimensioningViewProfile)) As Boolean
            If profiles Is Nothing Then Return False
            Dim profile = profiles.FirstOrDefault(Function(p) p IsNot Nothing AndAlso p.View IsNot Nothing AndAlso p.View.ViewIndex = viewIndex)
            ' Only a true flat pattern should receive the dedicated flat priority map.
            ' Flat-like orthographic views must stay aligned with the main-view strategy.
            Return profile IsNot Nothing AndAlso profile.IsTrueFlat
        End Function

        Private Shared Sub AddHoleFallbackCandidates(st As CleanViewGeometryStudy,
                                                     profiles As IList(Of UnifiedDimensioningViewProfile),
                                                     log As Action(Of String))
            If st Is Nothing OrElse st.View Is Nothing OrElse st.Circles Is Nothing OrElse st.Circles.Count < 2 Then Return
            If st.Candidates Is Nothing Then Return

            Dim alreadyHasHoleCenters = st.Candidates.Any(Function(c) c IsNot Nothing AndAlso
                                                                      (c.Kind = CleanDimensionCandidateKind.HoleCenterX OrElse
                                                                       c.Kind = CleanDimensionCandidateKind.HoleCenterY))
            Dim alreadyHasHoleDiameters = st.Candidates.Any(Function(c) c IsNot Nothing AndAlso
                                                                        c.Kind = CleanDimensionCandidateKind.HoleDiameter)

            Dim profile = profiles.FirstOrDefault(Function(p) p IsNot Nothing AndAlso p.View IsNot Nothing AndAlso p.View.ViewIndex = st.View.ViewIndex)
            If profile Is Nothing OrElse profile.View Is Nothing Then Return

            Dim leftRef = If(st.References?.LeftRef, PickExtremeLine(st.Lines, "vertical", True))
            Dim bottomRef = If(st.References?.BottomRef, PickExtremeLine(st.Lines, "horizontal", True))
            Dim rightRef = If(st.References?.RightRef, PickExtremeLine(st.Lines, "vertical", False))
            Dim topRef = If(st.References?.TopRef, PickExtremeLine(st.Lines, "horizontal", False))

            If Not alreadyHasHoleDiameters Then
                Dim diameterRepresentatives = st.Circles.
                    GroupBy(Function(c) Math.Round(c.DiameterRaw, 3)).
                    Select(Function(g) g.OrderBy(Function(c) c.Index).First()).
                    OrderBy(Function(c) c.Index).
                    ToList()

                For Each c In diameterRepresentatives
                    st.Candidates.Add(MakeFallbackDiameterCandidate(st.View, c))
                Next
            End If

            Dim columnRepresentatives = BuildCircleRepresentatives(st.Circles, useColumns:=True).
                OrderBy(Function(c) c.SheetCenterX).
                ToList()
            Dim rowRepresentatives = BuildCircleRepresentatives(st.Circles, useColumns:=False).
                OrderBy(Function(c) c.SheetCenterY).
                ToList()

            If Not alreadyHasHoleCenters Then
                If leftRef IsNot Nothing AndAlso columnRepresentatives.Count > 0 Then
                    st.Candidates.Add(MakeFallbackLineCircleCandidate(st.View, "UF_HoleX_ExtToCol1", CleanDimensionCandidateKind.HoleCenterX, leftRef, columnRepresentatives(0), "BOTTOM", 2))
                End If
                For i As Integer = 1 To columnRepresentatives.Count - 1
                    If Math.Abs(columnRepresentatives(i - 1).SheetCenterY - columnRepresentatives(i).SheetCenterY) <= 0.003R Then
                        st.Candidates.Add(MakeFallbackCircleCircleCandidate(st.View,
                                                                            "UF_HoleX_Col" & i.ToString(CultureInfo.InvariantCulture),
                                                                            CleanDimensionCandidateKind.HoleCenterX,
                                                                            columnRepresentatives(i - 1),
                                                                            columnRepresentatives(i),
                                                                            "BOTTOM",
                                                                            2))
                    End If
                Next

                If bottomRef IsNot Nothing AndAlso rowRepresentatives.Count > 0 Then
                    st.Candidates.Add(MakeFallbackLineCircleCandidate(st.View, "UF_HoleY_ExtToRow1", CleanDimensionCandidateKind.HoleCenterY, bottomRef, rowRepresentatives(0), "LEFT", 2))
                End If
                For i As Integer = 1 To rowRepresentatives.Count - 1
                    If Math.Abs(rowRepresentatives(i - 1).SheetCenterX - rowRepresentatives(i).SheetCenterX) <= 0.003R Then
                        st.Candidates.Add(MakeFallbackCircleCircleCandidate(st.View,
                                                                            "UF_HoleY_Row" & i.ToString(CultureInfo.InvariantCulture),
                                                                            CleanDimensionCandidateKind.HoleCenterY,
                                                                            rowRepresentatives(i - 1),
                                                                            rowRepresentatives(i),
                                                                            "LEFT",
                                                                            2))
                    End If
                Next
            End If

            log?.Invoke("[UNIDIM][CAND][HOLE_FALLBACK] view=" & st.View.ViewName &
                        " holeCentersExisting=" & alreadyHasHoleCenters.ToString() &
                        " holeDiametersExisting=" & alreadyHasHoleDiameters.ToString() &
                        " columns=" & columnRepresentatives.Count.ToString(CultureInfo.InvariantCulture) &
                        " rows=" & rowRepresentatives.Count.ToString(CultureInfo.InvariantCulture) &
                        " refs=" & String.Join("/",
                                              If(leftRef Is Nothing, "-", "L"),
                                              If(rightRef Is Nothing, "-", "R"),
                                              If(bottomRef Is Nothing, "-", "B"),
                                              If(topRef Is Nothing, "-", "T")))
        End Sub

        Private Shared Function BuildCircleRepresentatives(circles As IList(Of CleanCircleStudy), useColumns As Boolean) As List(Of CleanCircleStudy)
            Dim byAssignedGroups = BuildCircleRepresentativesFromAssignedGroups(circles, useColumns)
            If byAssignedGroups.Count > 0 Then Return byAssignedGroups
            Return BuildCircleClusters(circles, useColumns)
        End Function

        Private Shared Function BuildCircleRepresentativesFromAssignedGroups(circles As IList(Of CleanCircleStudy),
                                                                             useColumns As Boolean) As List(Of CleanCircleStudy)
            Dim result As New List(Of CleanCircleStudy)()
            If circles Is Nothing OrElse circles.Count = 0 Then Return result

            Dim validGroups = If(useColumns,
                                 circles.Where(Function(c) c IsNot Nothing AndAlso c.ColumnId > 0).Select(Function(c) c.ColumnId).Distinct().OrderBy(Function(id) id).ToList(),
                                 circles.Where(Function(c) c IsNot Nothing AndAlso c.RowId > 0).Select(Function(c) c.RowId).Distinct().OrderBy(Function(id) id).ToList())
            If validGroups.Count = 0 Then Return result

            For Each groupId In validGroups
                Dim members = If(useColumns,
                                 circles.Where(Function(c) c IsNot Nothing AndAlso c.ColumnId = groupId).OrderBy(Function(c) c.RowId).ThenBy(Function(c) c.Index).ToList(),
                                 circles.Where(Function(c) c IsNot Nothing AndAlso c.RowId = groupId).OrderBy(Function(c) c.ColumnId).ThenBy(Function(c) c.Index).ToList())
                Dim representative = PickRepresentative(members, useColumns)
                If representative IsNot Nothing Then result.Add(representative)
            Next

            Return result
        End Function

        Private Shared Function BuildCircleClusters(circles As IList(Of CleanCircleStudy), useX As Boolean) As List(Of CleanCircleStudy)
            Dim result As New List(Of CleanCircleStudy)()
            If circles Is Nothing OrElse circles.Count = 0 Then Return result

            Dim ordered = If(useX,
                             circles.OrderBy(Function(c) c.SheetCenterX).ToList(),
                             circles.OrderBy(Function(c) c.SheetCenterY).ToList())
            Dim tolerance As Double = Math.Max(0.0015R,
                                               If(useX,
                                                  ordered.Max(Function(c) c.SheetCenterX) - ordered.Min(Function(c) c.SheetCenterX),
                                                  ordered.Max(Function(c) c.SheetCenterY) - ordered.Min(Function(c) c.SheetCenterY)) * 0.015R)

            Dim currentGroup As New List(Of CleanCircleStudy)()
            Dim currentValue As Double = Double.NaN

            For Each circle In ordered
                Dim value = If(useX, circle.SheetCenterX, circle.SheetCenterY)
                If currentGroup.Count = 0 OrElse Math.Abs(value - currentValue) <= tolerance Then
                    currentGroup.Add(circle)
                    If Double.IsNaN(currentValue) Then currentValue = value
                Else
                    result.Add(PickRepresentative(currentGroup, useX))
                    currentGroup = New List(Of CleanCircleStudy) From {circle}
                    currentValue = value
                End If
            Next

            If currentGroup.Count > 0 Then
                result.Add(PickRepresentative(currentGroup, useX))
            End If

            Return result
        End Function

        Private Shared Function PickRepresentative(group As IList(Of CleanCircleStudy), useX As Boolean) As CleanCircleStudy
            If group Is Nothing OrElse group.Count = 0 Then Return Nothing
            Return If(useX,
                      group.OrderBy(Function(c) c.SheetCenterY).ThenBy(Function(c) c.Index).First(),
                      group.OrderBy(Function(c) c.SheetCenterX).ThenBy(Function(c) c.Index).First())
        End Function

        Private Shared Function PickExtremeLine(lines As IList(Of CleanLineStudy),
                                                orientation As String,
                                                pickMinimum As Boolean) As CleanLineStudy
            If lines Is Nothing Then Return Nothing
            Dim filtered = lines.
                Where(Function(l) l IsNot Nothing AndAlso l.ReferenceAvailable AndAlso String.Equals(l.Orientation, orientation, StringComparison.OrdinalIgnoreCase)).
                ToList()
            If filtered.Count = 0 Then Return Nothing

            If String.Equals(orientation, "vertical", StringComparison.OrdinalIgnoreCase) Then
                Return If(pickMinimum,
                          filtered.OrderBy(Function(l) Math.Min(l.SheetStartX, l.SheetEndX)).First(),
                          filtered.OrderByDescending(Function(l) Math.Max(l.SheetStartX, l.SheetEndX)).First())
            End If

            Return If(pickMinimum,
                      filtered.OrderBy(Function(l) Math.Min(l.SheetStartY, l.SheetEndY)).First(),
                      filtered.OrderByDescending(Function(l) Math.Max(l.SheetStartY, l.SheetEndY)).First())
        End Function

        Private Shared Function MakeFallbackLineCircleCandidate(v As DimensionableViewInfo,
                                                                name As String,
                                                                kind As CleanDimensionCandidateKind,
                                                                ln As CleanLineStudy,
                                                                c As CleanCircleStudy,
                                                                side As String,
                                                                lane As Integer) As CleanPlannedDimension
            Dim rawMidX = (ln.RawStartX + ln.RawEndX) * 0.5R
            Dim rawMidY = (ln.RawStartY + ln.RawEndY) * 0.5R
            Dim sheetMidX = (ln.SheetStartX + ln.SheetEndX) * 0.5R
            Dim sheetMidY = (ln.SheetStartY + ln.SheetEndY) * 0.5R

            Return New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = If(kind = CleanDimensionCandidateKind.HoleCenterX, Math.Abs(c.RawCenterX - rawMidX), Math.Abs(c.RawCenterY - rawMidY)),
                .FromRole = If(String.IsNullOrWhiteSpace(ln.ExteriorRole), "FallbackExterior", ln.ExteriorRole),
                .ToRole = "CircleCenter" & c.Index.ToString(CultureInfo.InvariantCulture),
                .RawFromX = rawMidX,
                .RawFromY = rawMidY,
                .RawToX = c.RawCenterX,
                .RawToY = c.RawCenterY,
                .SheetFromX = sheetMidX,
                .SheetFromY = sheetMidY,
                .SheetToX = c.SheetCenterX,
                .SheetToY = c.SheetCenterY,
                .PreferredMethod = "AddDistanceBetweenObjects",
                .FallbackMethod = "AddDistanceBetweenObjectsEX",
                .Side = side,
                .LaneLevel = lane,
                .Risk = "Fallback unified hole-to-exterior distance for aligned view.",
                .SourceLine1 = ln,
                .SourceCircle1 = c,
                .BodySheetMinX = v.SheetMinX,
                .BodySheetMinY = v.SheetMinY,
                .BodySheetMaxX = v.SheetMaxX,
                .BodySheetMaxY = v.SheetMaxY
            }
        End Function

        Private Shared Function MakeFallbackCircleCircleCandidate(v As DimensionableViewInfo,
                                                                  name As String,
                                                                  kind As CleanDimensionCandidateKind,
                                                                  a As CleanCircleStudy,
                                                                  b As CleanCircleStudy,
                                                                  side As String,
                                                                  lane As Integer) As CleanPlannedDimension
            Return New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = If(kind = CleanDimensionCandidateKind.HoleCenterX, Math.Abs(b.RawCenterX - a.RawCenterX), Math.Abs(b.RawCenterY - a.RawCenterY)),
                .FromRole = "CircleCenter" & a.Index.ToString(CultureInfo.InvariantCulture),
                .ToRole = "CircleCenter" & b.Index.ToString(CultureInfo.InvariantCulture),
                .RawFromX = a.RawCenterX,
                .RawFromY = a.RawCenterY,
                .RawToX = b.RawCenterX,
                .RawToY = b.RawCenterY,
                .SheetFromX = a.SheetCenterX,
                .SheetFromY = a.SheetCenterY,
                .SheetToX = b.SheetCenterX,
                .SheetToY = b.SheetCenterY,
                .PreferredMethod = "AddDistanceBetweenObjects",
                .FallbackMethod = "AddDistanceBetweenObjectsEX",
                .Side = side,
                .LaneLevel = lane,
                .Risk = "Fallback unified center-to-center hole chain for aligned view.",
                .SourceCircle1 = a,
                .SourceCircle2 = b,
                .BodySheetMinX = v.SheetMinX,
                .BodySheetMinY = v.SheetMinY,
                .BodySheetMaxX = v.SheetMaxX,
                .BodySheetMaxY = v.SheetMaxY
            }
        End Function

        Private Shared Function MakeFallbackDiameterCandidate(v As DimensionableViewInfo,
                                                              c As CleanCircleStudy) As CleanPlannedDimension
            Return New CleanPlannedDimension With {
                .Name = "UF_Diameter_" & c.Index.ToString(CultureInfo.InvariantCulture),
                .Kind = CleanDimensionCandidateKind.HoleDiameter,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = c.DiameterRaw,
                .FromRole = "Circle" & c.Index.ToString(CultureInfo.InvariantCulture),
                .ToRole = "Diameter",
                .RawFromX = c.RawCenterX,
                .RawFromY = c.RawCenterY,
                .RawToX = c.RawCenterX,
                .RawToY = c.RawCenterY,
                .SheetFromX = c.SheetCenterX,
                .SheetFromY = c.SheetCenterY,
                .SheetToX = c.SheetCenterX,
                .SheetToY = c.SheetCenterY,
                .PreferredMethod = "AddRadialDiameter",
                .FallbackMethod = "AddCircularDiameter;AddRadius",
                .Side = "AUTO",
                .LaneLevel = 2,
                .Risk = "Fallback unified hole diameter synthesized from Clean DIM V1 circle grouping.",
                .SourceCircle1 = c,
                .BodySheetMinX = v.SheetMinX,
                .BodySheetMinY = v.SheetMinY,
                .BodySheetMaxX = v.SheetMaxX,
                .BodySheetMaxY = v.SheetMaxY
            }
        End Function

        Private Shared Sub LogCandidateKind(candidate As CleanPlannedDimension,
                                            log As Action(Of String))
            If candidate Is Nothing OrElse log Is Nothing Then Return
            log.Invoke("[UNIDIM][CAND] view=" & candidate.ViewName &
                       " name=" & candidate.Name &
                       " kind=" & candidate.Kind.ToString() &
                       " expected=" & Math.Round(candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture))
        End Sub
    End Class

End Namespace
