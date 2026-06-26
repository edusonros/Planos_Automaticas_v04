Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport

Friend NotInheritable Class AutoDimCreatedDimensionRecord
    Public Property SheetName As String = ""
    Public Property ViewName As String = ""
    Public Property ViewRole As String = ""
    Public Property IsContourDim As Boolean
    Public Property IsTotalDim As Boolean
    Public Property IsPatternDim As Boolean
    Public Property DimensionObject As Dimension
    Public Property DimName As String = ""
    Public Property DimType As String = ""
    Public Property Orientation As String = ""
    Public Property ExpectedValue As Double
    Public Property RawFromX As Double
    Public Property RawFromY As Double
    Public Property RawToX As Double
    Public Property RawToY As Double
    Public Property SheetFromX As Double
    Public Property SheetFromY As Double
    Public Property SheetToX As Double
    Public Property SheetToY As Double
    Public Property PlacementX As Double
    Public Property PlacementY As Double
    Public Property Side As String = ""
    Public Property Priority As Integer
    Public Property WasCreatedByAutoDim As Boolean = True
    Public Property Safe As Boolean
    Public Property NearView As Boolean
    Public Property InsideSheet As Boolean
    Public Property CreatedOrder As Integer
    Public Property Deleted As Boolean
End Class

Friend NotInheritable Class AutoDimPostProcessorResult
    Public Property CreatedBeforePost As Integer
    Public Property DeletedDuplicatesExact As Integer
    Public Property DeletedDuplicatesFunctional As Integer
    Public Property DeletedNearDuplicates As Integer
    Public Property Kept As Integer
    Public Property Moved As Integer
    Public Property Recreated As Integer
    Public Property StyleApplied As Integer
    Public Property ManualDimensionsIgnored As Integer
    Public Property Errors As Integer
End Class

Friend NotInheritable Class AutoDimPostProcessor
    Private Const DisableDuplicateDeletion As Boolean = True
    Private Const ExactValueTol As Double = 0.0005R
    Private Const CloseCoordTol As Double = 0.001R
    Private Const NearDuplicateTol As Double = 0.005R
    Private Const AutoDimensionBlueColor As Integer = 16711680
    Private Const HorizontalLaneStartOffset As Double = 0.014R
    Private Const HorizontalLanePitch As Double = 0.01R
    Private Const VerticalLaneStartOffset As Double = 0.016R
    Private Const VerticalLanePitch As Double = 0.012R

    Private Sub New()
    End Sub

    Public Shared Function Run(draft As DraftDocument,
                               sheet As Sheet,
                               viewInfos As IEnumerable(Of Object),
                               createdRecords As IList(Of AutoDimCreatedDimensionRecord),
                               preferredStyleName As String,
                               log As Action(Of String)) As AutoDimPostProcessorResult
        Dim result As New AutoDimPostProcessorResult()
        Dim records = If(createdRecords, New List(Of AutoDimCreatedDimensionRecord)()).Where(Function(r) r IsNot Nothing AndAlso r.WasCreatedByAutoDim).ToList()
        result.CreatedBeforePost = records.Count
        LogLine(log, "[DIM][POST][ENTER] created_before_post=" & result.CreatedBeforePost.ToString(CultureInfo.InvariantCulture))
        LogLine(log, "[POST_MULTIVIEW_ENTER] views=" & records.Select(Function(r) SafeKey(r.ViewName)).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture) &
                     " records=" & records.Count.ToString(CultureInfo.InvariantCulture))
        For Each g In records.GroupBy(Function(r) SafeKey(r.ViewName))
            LogLine(log, "[POST_VIEW_ENTER] view=" & g.Key &
                         " records=" & g.Count().ToString(CultureInfo.InvariantCulture))
        Next
        LogLine(log, "[DIM][POST][SCAN] auto_records=" & records.Count.ToString(CultureInfo.InvariantCulture) &
                     " manual_dimensions_ignored=" & CountManualDimensionsIgnored(sheet, records).ToString(CultureInfo.InvariantCulture))
        result.ManualDimensionsIgnored = CountManualDimensionsIgnored(sheet, records)
        For Each r In records.Where(Function(x) IsSmallChainYRecord(x))
            LogLine(log, "[DIM][POST][POST_CHAINY_SMALL_SEEN] dim=" & Id(r) &
                         " expected=" & Fmt(r.ExpectedValue) &
                         " from=(" & Fmt(r.SheetFromX) & ";" & Fmt(r.SheetFromY) & ")" &
                         " to=(" & Fmt(r.SheetToX) & ";" & Fmt(r.SheetToY) & ")" &
                         " reason=ChainY_1_and_ChainY_3_are_not_functional_duplicates")
        Next

        Dim viewBoxes = BuildViewBoxes(viewInfos, records, log)
        If DisableDuplicateDeletion Then
            LogLine(log, "[DIM][POST][DUPLICATE_CHECK_DISABLED] reason=user_requested_keep_all_created_dimensions")
            LogLine(log, "[DIM][POST][DUPLICATE_DELETE_DISABLED] exact=True functional=True near=True")
        Else
            LogCrossViewDuplicateBlocks(records, log)
            DeleteExactDuplicates(records, result, log)
            DeleteFunctionalDuplicates(records, viewBoxes, result, log)
            DeleteNearHorizontalDuplicates(records, result, log)
        End If
        AssignLanes(draft, sheet, records, viewBoxes, result, log)
        ApplyFinalStyle(draft, records, preferredStyleName, result, log)
        UpdateDraftDocument(draft, result, log)

        result.Kept = records.Where(Function(r) Not r.Deleted).Count()
        For Each r In records.Where(Function(x) Not x.Deleted)
            LogLine(log, "[POST_VIEW_KEEP] view=" & SafeKey(r.ViewName) &
                         " dim=" & Id(r) &
                         " role=" & If(r.ViewRole, "") &
                         " contour=" & r.IsContourDim.ToString())
        Next
        For Each r In records.Where(Function(x) IsSmallChainYRecord(x) AndAlso Not x.Deleted)
            LogLine(log, "[DIM][POST][POST_CHAINY_SMALL_KEEP] dim=" & Id(r) &
                         " expected=" & Fmt(r.ExpectedValue) &
                         " deleted=False")
        Next
        For Each g In records.Where(Function(r) Not r.Deleted).GroupBy(Function(r) SafeKey(r.ViewName))
            LogLine(log, "[DIM][POST][SUMMARY][VIEW] view=" & g.Key &
                         " kept=" & g.Count().ToString(CultureInfo.InvariantCulture) &
                         " deleted=" & records.Where(Function(r) r.Deleted AndAlso String.Equals(SafeKey(r.ViewName), g.Key, StringComparison.OrdinalIgnoreCase)).Count().ToString(CultureInfo.InvariantCulture))
            LogLine(log, "[POST_VIEW_SUMMARY] view=" & g.Key &
                         " kept=" & g.Count().ToString(CultureInfo.InvariantCulture) &
                         " deleted=" & records.Where(Function(r) r.Deleted AndAlso String.Equals(SafeKey(r.ViewName), g.Key, StringComparison.OrdinalIgnoreCase)).Count().ToString(CultureInfo.InvariantCulture))
        Next
        LogLine(log, "[DIM][POST][SUMMARY][DOC] created_before_post=" & result.CreatedBeforePost.ToString(CultureInfo.InvariantCulture) &
                     " deleted_duplicates_exact=" & result.DeletedDuplicatesExact.ToString(CultureInfo.InvariantCulture) &
                     " deleted_duplicates_functional=" & result.DeletedDuplicatesFunctional.ToString(CultureInfo.InvariantCulture) &
                     " deleted_near_duplicates=" & result.DeletedNearDuplicates.ToString(CultureInfo.InvariantCulture) &
                     " kept=" & result.Kept.ToString(CultureInfo.InvariantCulture) &
                     " moved=" & result.Moved.ToString(CultureInfo.InvariantCulture) &
                     " recreated=" & result.Recreated.ToString(CultureInfo.InvariantCulture) &
                     " style_applied=" & result.StyleApplied.ToString(CultureInfo.InvariantCulture) &
                     " manual_dimensions_ignored=" & result.ManualDimensionsIgnored.ToString(CultureInfo.InvariantCulture) &
                     " errors=" & result.Errors.ToString(CultureInfo.InvariantCulture))
        LogLine(log, "[POST_MULTIVIEW_SUMMARY] views=" & records.Select(Function(r) SafeKey(r.ViewName)).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture) &
                     " kept=" & result.Kept.ToString(CultureInfo.InvariantCulture) &
                     " deleted=" & (result.DeletedDuplicatesExact + result.DeletedDuplicatesFunctional + result.DeletedNearDuplicates).ToString(CultureInfo.InvariantCulture) &
                     " errors=" & result.Errors.ToString(CultureInfo.InvariantCulture))
        Return result
    End Function

    Private Shared Sub DeleteExactDuplicates(records As IList(Of AutoDimCreatedDimensionRecord), result As AutoDimPostProcessorResult, log As Action(Of String))
        Dim active = records.Where(Function(r) Not r.Deleted).OrderBy(Function(r) r.CreatedOrder).ToList()
        For i As Integer = 0 To active.Count - 2
            Dim a = active(i)
            If a.Deleted Then Continue For
            For j As Integer = i + 1 To active.Count - 1
                Dim b = active(j)
                If b.Deleted Then Continue For
                If Not IsExactDuplicate(a, b) Then Continue For
                Dim keep = PickWinner(a, b)
                Dim del = If(Object.ReferenceEquals(keep, a), b, a)
                If IsSmallChainYRecord(del) Then
                    LogLine(log, "[DIM][POST][POST_CHAINY_SMALL_DELETE_BLOCKED] dim=" & Id(del) &
                                 " reason=exact_duplicate_guard_preserves_small_chainy")
                    LogLine(log, "[DIM][POST][POST_CHAINY_SMALL_KEEP] dim=" & Id(del) &
                                 " expected=" & Fmt(del.ExpectedValue) &
                                 " deleted=False")
                    Continue For
                End If
                LogLine(log, "[POST_VIEW_DELETE_DUPLICATE] view=" & SafeKey(del.ViewName) &
                             " dim=" & Id(del) &
                             " keep=" & Id(keep) &
                             " reason=exact_duplicate")
                If DeleteAutoDimension(del, log, "[DIM][POST][DUP_EXACT] keep=" & Id(keep) & " delete=" & Id(del) & " reason=normalized_signature") Then
                    result.DeletedDuplicatesExact += 1
                Else
                    result.Errors += 1
                End If
            Next
        Next
    End Sub

    Private Shared Sub DeleteFunctionalDuplicates(records As IList(Of AutoDimCreatedDimensionRecord),
                                                  viewBoxes As IDictionary(Of String, ViewBox),
                                                  result As AutoDimPostProcessorResult,
                                                  log As Action(Of String))
        Dim deleted As Integer = 0
        Dim groups = records.Where(Function(r) Not r.Deleted AndAlso
                                      (String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) OrElse
                                       String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase)) AndAlso
                                      IsTotalLike(r) AndAlso
                                      Not IsPatternChain(r)).
            GroupBy(Function(r) SafeKey(r.ViewName) & "|" & SafeKey(r.Orientation) & "|" & RoundedKey(r.ExpectedValue, ExactValueTol)).ToList()
        For Each g In groups
            Dim candidates = g.OrderByDescending(Function(r) TotalDimensionVisualScore(r, viewBoxes, log)).
                ThenByDescending(Function(r) r.Priority).
                ThenBy(Function(r) r.CreatedOrder).
                ToList()
            For Each r In candidates
                LogLine(log, "[DIM][POST][TOTAL_DIM_VISUAL_SCORE] dim=" & Id(r) &
                             " orientation=" & r.Orientation &
                             " expected=" & Fmt(r.ExpectedValue) &
                             " score=" & Fmt(TotalDimensionVisualScore(r, viewBoxes, Nothing)))
            Next
            If candidates.Count = 0 Then Continue For
            Dim keep = candidates.First()
            LogLine(log, "[DIM][POST][TOTAL_DIM_KEEP_BEST] keep=" & Id(keep) &
                         " orientation=" & keep.Orientation &
                         " expected=" & Fmt(keep.ExpectedValue) &
                         " candidates=" & candidates.Count.ToString(CultureInfo.InvariantCulture))
            If candidates.Count <= 1 Then Continue For
            For Each r In candidates
                If Object.ReferenceEquals(r, keep) Then Continue For
                If IsPatternChain(r) Then Continue For
                LogLine(log, "[POST_VIEW_DELETE_DUPLICATE] view=" & SafeKey(r.ViewName) &
                             " dim=" & Id(r) &
                             " keep=" & Id(keep) &
                             " reason=functional_total_duplicate")
                If DeleteAutoDimension(r, log, "[DIM][POST][TOTAL_DIM_DELETE_DUPLICATE] keep=" & Id(keep) & " delete=" & Id(r) & " reason=same_total_value_orientation") Then
                    result.DeletedDuplicatesFunctional += 1
                    deleted += 1
                Else
                    result.Errors += 1
                End If
            Next
        Next
        LogLine(log, "[DIM][POST][TOTAL_DIM_FINAL_SUMMARY] groups=" & groups.Count.ToString(CultureInfo.InvariantCulture) &
                     " deleted=" & deleted.ToString(CultureInfo.InvariantCulture))
    End Sub

    Private Shared Sub DeleteNearHorizontalDuplicates(records As IList(Of AutoDimCreatedDimensionRecord), result As AutoDimPostProcessorResult, log As Action(Of String))
        Dim groups = records.Where(Function(r) Not r.Deleted AndAlso String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase)).
            GroupBy(Function(r) SafeKey(r.ViewName) & "|" & RoundedKey(Math.Max(r.SheetFromX, r.SheetToX), CloseCoordTol)).ToList()
        For Each g In groups
            Dim items = g.OrderBy(Function(r) Math.Min(r.SheetFromX, r.SheetToX)).ToList()
            For i As Integer = 0 To items.Count - 2
                Dim a = items(i)
                If a.Deleted Then Continue For
                For j As Integer = i + 1 To items.Count - 1
                    Dim b = items(j)
                    If b.Deleted Then Continue For
                    If Math.Abs(Math.Min(a.SheetFromX, a.SheetToX) - Math.Min(b.SheetFromX, b.SheetToX)) > NearDuplicateTol Then Continue For
                    If IsPatternChain(a) OrElse IsPatternChain(b) Then Continue For
                    If IsFoldLip(a) OrElse IsFoldLip(b) Then Continue For
                    Dim keep = PickWinner(a, b)
                    Dim del = If(Object.ReferenceEquals(keep, a), b, a)
                    LogLine(log, "[POST_VIEW_DELETE_DUPLICATE] view=" & SafeKey(del.ViewName) &
                                 " dim=" & Id(del) &
                                 " keep=" & Id(keep) &
                                 " reason=near_horizontal_duplicate")
                    If DeleteAutoDimension(del, log, "[DIM][POST][DUP_NEAR][LEFT_REFS_CLOSE] keep=" & Id(keep) & " delete=" & Id(del) & " reason=left_refs_close") Then
                        result.DeletedNearDuplicates += 1
                    Else
                        result.Errors += 1
                    End If
                Next
            Next
        Next
    End Sub

    Private Shared Sub AssignLanes(draft As DraftDocument, sheet As Sheet, records As IList(Of AutoDimCreatedDimensionRecord), viewBoxes As IDictionary(Of String, ViewBox), result As AutoDimPostProcessorResult, log As Action(Of String))
        Dim sameTrackByRecord As New Dictionary(Of AutoDimCreatedDimensionRecord, Double)()
        LogLine(log, "[DIM][POST][LANE_RULE] base=piece_bounding_box order=nominal_value_ascending larger_value_farther sameTrackGroups=disabled")
        For Each viewGroup In records.Where(Function(r) Not r.Deleted).GroupBy(Function(r) SafeKey(r.ViewName))
            Dim box As ViewBox = Nothing
            If Not viewBoxes.TryGetValue(viewGroup.Key, box) Then Continue For
            For Each sideGroup In viewGroup.GroupBy(Function(r) NormalizeSide(r, box))
                Dim side = sideGroup.Key
                Dim ordered = sideGroup.
                    OrderBy(Function(r) NominalOrderValue(r)).
                    ThenByDescending(Function(r) r.Priority).
                    ThenBy(Function(r) r.CreatedOrder).
                    ToList()
                For i As Integer = 0 To ordered.Count - 1
                    Dim r = ordered(i)
                    If IsCoreTrackDistanceLaneRecord(r) Then
                        LogLine(log, "[DIM][POST][LANE][SKIP] dim=" & Id(r) &
                                     " reason=core_trackdistance_lane_owner")
                        Continue For
                    End If
                    Dim lane = LaneCoordinate(box, side, i)
                    Dim oldX = r.PlacementX
                    Dim oldY = r.PlacementY
                    Dim sameTrackDistance As Double = 0.0R
                    If sameTrackByRecord.TryGetValue(r, sameTrackDistance) Then
                        If String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                            r.PlacementX = (r.SheetFromX + r.SheetToX) * 0.5R
                            r.PlacementY = ((r.SheetFromY + r.SheetToY) * 0.5R) + sameTrackDistance
                        ElseIf String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                            r.PlacementX = ((r.SheetFromX + r.SheetToX) * 0.5R) + sameTrackDistance
                            r.PlacementY = (r.SheetFromY + r.SheetToY) * 0.5R
                        End If
                        LogLine(log, "[DIM][POST][CHAIN_TRACK_SAME_LEVEL_APPLY] dim=" & Id(r) &
                                     " orientation=" & r.Orientation &
                                     " trackDistance=" & Fmt(sameTrackDistance) &
                                     " placement=(" & Fmt(r.PlacementX) & ";" & Fmt(r.PlacementY) & ")" &
                                     " reason=chain_sum_matches_total_sdk_trackdistance")
                    ElseIf String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                        r.PlacementX = (r.SheetFromX + r.SheetToX) * 0.5R
                        r.PlacementY = lane
                    ElseIf String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                        r.PlacementX = lane
                        r.PlacementY = (r.SheetFromY + r.SheetToY) * 0.5R
                    End If
                    LogLine(log, "[DIM][POST][LANE][ASSIGN] view=" & r.ViewName & " dim=" & Id(r) &
                                 " side=" & side & " lane=" & i.ToString(CultureInfo.InvariantCulture) &
                                 " expected=" & Fmt(r.ExpectedValue) &
                                 " bbox=(" & Fmt(box.MinX) & ";" & Fmt(box.MinY) & ")-(" & Fmt(box.MaxX) & ";" & Fmt(box.MaxY) & ")" &
                                 " pitch=" & Fmt(LanePitch(side)) &
                                 " placement=(" & Fmt(r.PlacementX) & ";" & Fmt(r.PlacementY) & ")")
                    LogLine(log, "[POST_VIEW_LANE_ASSIGN] view=" & SafeKey(r.ViewName) &
                                 " dim=" & Id(r) &
                                 " side=" & side &
                                 " lane=" & i.ToString(CultureInfo.InvariantCulture) &
                                 " expected=" & Fmt(r.ExpectedValue))
                    If TryMoveDimension(r, oldX, oldY, log) Then
                        result.Moved += 1
                    Else
                        result.Errors += 1
                    End If
                Next
            Next
        Next
    End Sub

    Private Shared Function IsCoreTrackDistanceLaneRecord(r As AutoDimCreatedDimensionRecord) As Boolean
        If r Is Nothing Then Return False
        If Not (String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) OrElse
                String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase)) Then Return False
        Dim text = (If(r.DimName, "") & " " & If(r.DimType, "")).ToLowerInvariant()
        Return text.Contains("chainx") OrElse
               text.Contains("chainy") OrElse
               text.Contains("totalpattern") OrElse
               text.Contains("contour") OrElse
               text.Contains("bodyheight") OrElse
               text.Contains("rightfoldheight") OrElse
               r.IsPatternDim OrElse
               r.IsTotalDim OrElse
               r.IsContourDim
    End Function

    Private Shared Function BuildSameTrackDistanceMap(records As IList(Of AutoDimCreatedDimensionRecord), log As Action(Of String)) As Dictionary(Of AutoDimCreatedDimensionRecord, Double)
        Dim map As New Dictionary(Of AutoDimCreatedDimensionRecord, Double)()
        If records Is Nothing Then Return map

        Dim active = records.Where(Function(r) r IsNot Nothing AndAlso Not r.Deleted).ToList()
        For Each g In active.Where(Function(r) IsPatternChain(r) AndAlso
                                      (String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) OrElse
                                       String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase))).
            GroupBy(Function(r) SafeKey(r.ViewName) & "|" & SafeKey(r.Orientation) & "|" & SafeKey(r.DimType)).
            ToList()

            Dim chain = g.OrderBy(Function(r) r.CreatedOrder).ToList()
            If chain.Count <= 1 Then Continue For
            Dim orientation = chain(0).Orientation
            Dim chainSum As Double = 0.0R
            Dim cumulative As Double = 0.0R
            For Each r In chain
                chainSum += r.ExpectedValue
            Next

            Dim total = active.
                Where(Function(r) String.Equals(r.ViewName, chain(0).ViewName, StringComparison.OrdinalIgnoreCase) AndAlso
                                  String.Equals(r.Orientation, orientation, StringComparison.OrdinalIgnoreCase) AndAlso
                                  IsTotalLike(r) AndAlso
                                  Math.Abs(r.ExpectedValue - chainSum) <= ExactValueTol).
                OrderByDescending(Function(r) r.Priority).
                ThenBy(Function(r) r.CreatedOrder).
                FirstOrDefault()

            For Each r In chain
                cumulative += r.ExpectedValue
                LogLine(log, "[DIM][POST][CHAIN_TRACK_SUM] dim=" & Id(r) &
                             " orientation=" & orientation &
                             " cumulative=" & Fmt(cumulative) &
                             " chainSum=" & Fmt(chainSum) &
                             " total=" & If(total Is Nothing, "missing", Id(total)) &
                             " totalValue=" & If(total Is Nothing, "NaN", Fmt(total.ExpectedValue)))
            Next

            If total Is Nothing Then Continue For

            Dim sameTrackDistance = AverageTrackDistance(chain, orientation)
            LogLine(log, "[DIM][POST][CHAIN_TRACK_SAME_LEVEL_MATCH] orientation=" & orientation &
                         " dimType=" & chain(0).DimType &
                         " count=" & chain.Count.ToString(CultureInfo.InvariantCulture) &
                         " sum=" & Fmt(chainSum) &
                         " total=" & Id(total) &
                         " trackDistance=" & Fmt(sameTrackDistance) &
                         " sdkProperty=Dimension.TrackDistance")
            For Each r In chain
                If Not map.ContainsKey(r) Then map.Add(r, sameTrackDistance)
            Next
        Next

        Return map
    End Function

    Private Shared Function AverageTrackDistance(records As IList(Of AutoDimCreatedDimensionRecord), orientation As String) As Double
        If records Is Nothing OrElse records.Count = 0 Then Return 0.0R
        If String.Equals(orientation, "H", StringComparison.OrdinalIgnoreCase) Then
            Return records.Average(Function(r) r.PlacementY - ((r.SheetFromY + r.SheetToY) * 0.5R))
        End If
        If String.Equals(orientation, "V", StringComparison.OrdinalIgnoreCase) Then
            Return records.Average(Function(r) r.PlacementX - ((r.SheetFromX + r.SheetToX) * 0.5R))
        End If
        Return 0.0R
    End Function

    Private Shared Sub TryArrangeSameTrackGroupsNative(draft As DraftDocument,
                                                       sheet As Sheet,
                                                       records As IList(Of AutoDimCreatedDimensionRecord),
                                                       sameTrackByRecord As IDictionary(Of AutoDimCreatedDimensionRecord, Double),
                                                       log As Action(Of String))
        If draft Is Nothing OrElse sheet Is Nothing OrElse records Is Nothing OrElse sameTrackByRecord Is Nothing OrElse sameTrackByRecord.Count = 0 Then Return

        Dim active = records.Where(Function(r) r IsNot Nothing AndAlso Not r.Deleted AndAlso sameTrackByRecord.ContainsKey(r) AndAlso r.DimensionObject IsNot Nothing).ToList()
        For Each g In active.GroupBy(Function(r) SafeKey(r.ViewName) & "|" & SafeKey(r.Orientation) & "|" & SafeKey(r.DimType)).ToList()
            Dim groupRecords = g.OrderBy(Function(r) r.CreatedOrder).ToList()
            If groupRecords.Count <= 1 Then Continue For

            Dim selectSet As Object = Nothing
            Try
                selectSet = CallByName(draft, "SelectSet", CallType.Get)
            Catch
                selectSet = Nothing
            End Try

            If selectSet Is Nothing Then
                LogLine(log, "[DIM][POST][CHAIN_TRACK_NATIVE_ARRANGE_SKIP] group=" & g.Key & " reason=no_selectset")
                Continue For
            End If

            Try
                CallByName(selectSet, "RemoveAll", CallType.Method)
                For Each r In groupRecords
                    CallByName(selectSet, "Add", CallType.Method, r.DimensionObject)
                Next
                CallByName(sheet, "ArrangeDimensionsInSelectSet", CallType.Method, 1.0R, True)
                LogLine(log, "[DIM][POST][CHAIN_TRACK_NATIVE_ARRANGE_OK] group=" & g.Key &
                             " count=" & groupRecords.Count.ToString(CultureInfo.InvariantCulture) &
                             " method=Sheet.ArrangeDimensionsInSelectSet stackPitch=1 associative=True")
            Catch ex As Exception
                LogLine(log, "[DIM][POST][CHAIN_TRACK_NATIVE_ARRANGE_SKIP] group=" & g.Key &
                             " message=" & OneLine(ex.Message))
            Finally
                Try
                    CallByName(selectSet, "RemoveAll", CallType.Method)
                Catch
                End Try
            End Try
        Next
    End Sub

    Private Shared Function TryMoveDimension(r As AutoDimCreatedDimensionRecord, oldX As Double, oldY As Double, log As Action(Of String)) As Boolean
        If r Is Nothing OrElse r.DimensionObject Is Nothing Then Return False
        LogLine(log, "[DIM][POST][MOVE][TRY] dim=" & Id(r) & " from=(" & Fmt(oldX) & ";" & Fmt(oldY) & ") to=(" & Fmt(r.PlacementX) & ";" & Fmt(r.PlacementY) & ")")
        Dim ok As Boolean = False
        For Each idx As Integer In New Integer() {0, 1, 2}
            Try
                CallByName(r.DimensionObject, "SetKeyPoint", CallType.Method, idx, r.PlacementX, r.PlacementY, 0.0R)
                ok = True
                Exit For
            Catch
            End Try
        Next
        Try
            If String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
                CallByName(r.DimensionObject, "TrackDistance", CallType.Let, r.PlacementY - ((r.SheetFromY + r.SheetToY) * 0.5R))
                ok = True
            ElseIf String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
                CallByName(r.DimensionObject, "TrackDistance", CallType.Let, r.PlacementX - ((r.SheetFromX + r.SheetToX) * 0.5R))
                ok = True
            End If
        Catch
        End Try
        LogLine(log, If(ok, "[DIM][POST][MOVE][OK] ", "[DIM][POST][MOVE][FAIL] ") & "dim=" & Id(r))
        Return ok
    End Function

    Private Shared Sub ApplyFinalStyle(draft As DraftDocument, records As IList(Of AutoDimCreatedDimensionRecord), preferredStyleName As String, result As AutoDimPostProcessorResult, log As Action(Of String))
        Dim styleObj = ResolveDimensionStyle(draft, preferredStyleName, log)
        If styleObj Is Nothing Then
            LogLine(log, "[DIM][POST][STYLE][SKIP] reason=no_resolved_style")
        End If
        For Each r In records.Where(Function(x) Not x.Deleted AndAlso x.DimensionObject IsNot Nothing)
            Try
                LogLine(log, "[DIM][POST][POST_STYLE_APPLY_MODE] dim=" & Id(r) & " mode=dimstyle_override_or_color_fallback")
                If styleObj Is Nothing Then
                    LogLine(log, "[DIM][POST][STYLE][SKIP] dim=" & Id(r) & " reason=no_resolved_style_blue_only")
                ElseIf ApplyDimensionStyleSafe(r.DimensionObject, styleObj) Then
                    result.StyleApplied += 1
                    LogLine(log, "[DIM][POST][POST_STYLE_APPLY_OK] dim=" & Id(r))
                    LogLine(log, "[DIM][POST][STYLE][OK] dim=" & Id(r))
                Else
                    LogLine(log, "[DIM][POST][STYLE][SKIP] dim=" & Id(r) & " reason=apply_returned_false")
                    LogLine(log, "[DIM][POST][POST_STYLE_APPLY_FALLBACK] dim=" & Id(r) & " reason=apply_returned_false")
                    LogLine(log, "[DIM][POST][STYLE_WARN_NON_BLOCKING] dim=" & Id(r) & " reason=apply_returned_false")
                End If
                ApplyAutoDimensionBlueColor(r.DimensionObject, Id(r), log)
            Catch ex As Exception
                result.Errors += 1
                LogLine(log, "[DIM][POST][STYLE][SKIP] dim=" & Id(r) & " message=" & OneLine(ex.Message))
                LogLine(log, "[DIM][POST][POST_STYLE_APPLY_FALLBACK] dim=" & Id(r) & " message=" & OneLine(ex.Message))
                LogLine(log, "[DIM][POST][STYLE_WARN_NON_BLOCKING] dim=" & Id(r) & " message=" & OneLine(ex.Message))
            End Try
        Next
    End Sub

    Private Shared Sub ApplyAutoDimensionBlueColor(dimObj As Dimension, dimId As String, log As Action(Of String))
        If dimObj Is Nothing Then Return
        Dim styleObj As Object = Nothing
        Try
            styleObj = CallByName(dimObj, "Style", CallType.Get)
        Catch
            styleObj = Nothing
        End Try

        Dim applied As Integer = 0
        If ApplyComColorProperty(styleObj, "DrivingColor", AutoDimensionBlueColor) Then applied += 1
        If ApplyComColorProperty(styleObj, "DrivenColor", AutoDimensionBlueColor) Then applied += 1
        If ApplyComColorProperty(styleObj, "ConnectorColor", AutoDimensionBlueColor) Then applied += 1
        If ApplyComColorProperty(styleObj, "ErrorColor", AutoDimensionBlueColor) Then applied += 1

        LogLine(log, "[DIM][POST][COLOR][BLUE] dim=" & dimId &
                     " color=" & AutoDimensionBlueColor.ToString(CultureInfo.InvariantCulture) &
                     " applied_properties=" & applied.ToString(CultureInfo.InvariantCulture) &
                     " sdk=DimStyle.DrivingColor_DrivenColor_ConnectorColor_ErrorColor")
    End Sub

    Private Shared Function ApplyComColorProperty(target As Object, propertyName As String, colorValue As Integer) As Boolean
        If target Is Nothing OrElse String.IsNullOrWhiteSpace(propertyName) Then Return False
        Try
            CallByName(target, propertyName, CallType.Let, colorValue)
            Return True
        Catch
        End Try
        Return False
    End Function

    Private Shared Function ApplyDimensionStyleSafe(dimObj As Dimension, styleObj As Object) As Boolean
        If dimObj Is Nothing OrElse styleObj Is Nothing Then Return False
        Try
            Dim resolverType = GetType(DimensionStyleResolver)
            For Each method In resolverType.GetMethods(System.Reflection.BindingFlags.Public Or System.Reflection.BindingFlags.NonPublic Or System.Reflection.BindingFlags.Static)
                If String.Equals(method.Name, "ApplyDimensionStyle", StringComparison.OrdinalIgnoreCase) AndAlso method.GetParameters().Length = 3 Then
                    Dim value = method.Invoke(Nothing, New Object() {dimObj, styleObj, Nothing})
                    If TypeOf value Is Boolean Then Return CBool(value)
                    Return True
                End If
            Next
        Catch
        End Try

        Try
            CallByName(dimObj, "Style", CallType.Let, styleObj)
            Return True
        Catch
        End Try
        Return False
    End Function

    Public Shared Function ResolveDimensionStyle(draft As DraftDocument, preferredStyleName As String, log As Action(Of String)) As Object
        Dim candidates As New List(Of String)()
        If Not String.IsNullOrWhiteSpace(preferredStyleName) Then candidates.Add(preferredStyleName.Trim())
        candidates.AddRange(New String() {"U3,5", "U2,5"})
        Dim unique = candidates.Where(Function(s) Not String.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase)
        LogLine(log, "[DIM][POST][STYLE][UNE_PAUSED] reason=avoid_final_style_fallback_moving_or_reformatting_dimensions")
        For Each name In unique
            LogLine(log, "[DIM][POST][STYLE][TRY] name=" & name)
            Dim styleObj As Object = Nothing
            Try
                styleObj = DimensionStyleResolver.ResolveDimensionStyle(draft, name, Nothing)
            Catch
                styleObj = Nothing
            End Try
            If styleObj IsNot Nothing Then
                If Not String.Equals(name, preferredStyleName, StringComparison.OrdinalIgnoreCase) Then
                    LogLine(log, "[DIM][POST][STYLE][FALLBACK] name=" & name)
                End If
                LogLine(log, "[DIM][POST][STYLE][OK] name=" & name)
                Return styleObj
            End If
        Next
        Return Nothing
    End Function

    Private Shared Sub UpdateDraftDocument(draft As DraftDocument, result As AutoDimPostProcessorResult, log As Action(Of String))
        LogLine(log, "[DIM][POST][UPDATE][DOC]")
        Try
            If draft IsNot Nothing Then draft.UpdateAll(True)
        Catch ex As Exception
            result.Errors += 1
            LogLine(log, "[DIM][POST][UPDATE][ERR] UpdateAll " & OneLine(ex.Message))
        End Try
        Try
            If draft IsNot Nothing Then CallByName(draft, "UpdatePropertyTextDisplay", CallType.Method)
        Catch
        End Try
        Try
            If draft IsNot Nothing Then CallByName(draft, "UpdatePropertyTextCacheAndDisplay", CallType.Method)
        Catch
        End Try
        LogLine(log, "[DIM][POST][UPDATE] complete=True")
    End Sub

    Private Shared Sub LogCrossViewDuplicateBlocks(records As IList(Of AutoDimCreatedDimensionRecord), log As Action(Of String))
        If records Is Nothing Then Return
        Dim active = records.Where(Function(r) r IsNot Nothing AndAlso Not r.Deleted).ToList()
        For i As Integer = 0 To active.Count - 2
            Dim a = active(i)
            For j As Integer = i + 1 To active.Count - 1
                Dim b = active(j)
                If String.Equals(SafeKey(a.ViewName), SafeKey(b.ViewName), StringComparison.OrdinalIgnoreCase) Then Continue For
                If Not String.Equals(a.Orientation, b.Orientation, StringComparison.OrdinalIgnoreCase) Then Continue For
                If Math.Abs(a.ExpectedValue - b.ExpectedValue) > ExactValueTol Then Continue For
                LogLine(log, "[POST_CROSS_VIEW_DUPLICATE_BLOCKED] dim=" & Id(a) &
                             " view=" & SafeKey(a.ViewName) &
                             " other=" & Id(b) &
                             " otherView=" & SafeKey(b.ViewName) &
                             " reason=different_view")
            Next
        Next
    End Sub

    Private Shared Function DeleteAutoDimension(r As AutoDimCreatedDimensionRecord, log As Action(Of String), reasonLine As String) As Boolean
        If r Is Nothing OrElse r.Deleted Then Return True
        If Not r.WasCreatedByAutoDim Then Return False
        LogLine(log, reasonLine)
        Try
            If r.DimensionObject IsNot Nothing Then r.DimensionObject.Delete()
            r.Deleted = True
            LogLine(log, "[DIM][POST][DELETE] dim=" & Id(r) & " auto=True")
            Return True
        Catch ex As Exception
            LogLine(log, "[DIM][POST][DELETE][FAIL] dim=" & Id(r) & " message=" & OneLine(ex.Message))
            Return False
        End Try
    End Function

    Private Shared Function PickWinner(a As AutoDimCreatedDimensionRecord, b As AutoDimCreatedDimensionRecord) As AutoDimCreatedDimensionRecord
        If a.Priority <> b.Priority Then Return If(a.Priority > b.Priority, a, b)
        If a.Safe <> b.Safe Then Return If(a.Safe, a, b)
        Dim da = DistanceOutsideScore(a)
        Dim db = DistanceOutsideScore(b)
        If Math.Abs(da - db) > 0.000001R Then Return If(da > db, a, b)
        Dim ea = ExplicitNameScore(a)
        Dim eb = ExplicitNameScore(b)
        If ea <> eb Then Return If(ea > eb, a, b)
        Return If(a.CreatedOrder <= b.CreatedOrder, a, b)
    End Function

    Private Shared Function IsExactDuplicate(a As AutoDimCreatedDimensionRecord, b As AutoDimCreatedDimensionRecord) As Boolean
        If Not String.Equals(a.ViewName, b.ViewName, StringComparison.OrdinalIgnoreCase) Then Return False
        If Not String.Equals(a.Orientation, b.Orientation, StringComparison.OrdinalIgnoreCase) Then Return False
        If Math.Abs(a.ExpectedValue - b.ExpectedValue) > ExactValueTol Then Return False
        Dim a1x = Math.Min(a.SheetFromX, a.SheetToX), a2x = Math.Max(a.SheetFromX, a.SheetToX)
        Dim b1x = Math.Min(b.SheetFromX, b.SheetToX), b2x = Math.Max(b.SheetFromX, b.SheetToX)
        Dim a1y = Math.Min(a.SheetFromY, a.SheetToY), a2y = Math.Max(a.SheetFromY, a.SheetToY)
        Dim b1y = Math.Min(b.SheetFromY, b.SheetToY), b2y = Math.Max(b.SheetFromY, b.SheetToY)
        Return Math.Abs(a1x - b1x) <= CloseCoordTol AndAlso Math.Abs(a2x - b2x) <= CloseCoordTol AndAlso
               Math.Abs(a1y - b1y) <= CloseCoordTol AndAlso Math.Abs(a2y - b2y) <= CloseCoordTol
    End Function

    Private Shared Function BuildViewBoxes(viewInfos As IEnumerable(Of Object), records As IList(Of AutoDimCreatedDimensionRecord), log As Action(Of String)) As Dictionary(Of String, ViewBox)
        Dim map As New Dictionary(Of String, ViewBox)(StringComparer.OrdinalIgnoreCase)
        If viewInfos IsNot Nothing Then
            For Each vi In viewInfos
                If vi Is Nothing Then Continue For
                Try
                    Dim name = Convert.ToString(CallByName(vi, "ViewName", CallType.Get), CultureInfo.InvariantCulture)
                    Dim b As New ViewBox With {
                        .MinX = Convert.ToDouble(CallByName(vi, "SheetMinX", CallType.Get), CultureInfo.InvariantCulture),
                        .MaxX = Convert.ToDouble(CallByName(vi, "SheetMaxX", CallType.Get), CultureInfo.InvariantCulture),
                        .MinY = Convert.ToDouble(CallByName(vi, "SheetMinY", CallType.Get), CultureInfo.InvariantCulture),
                        .MaxY = Convert.ToDouble(CallByName(vi, "SheetMaxY", CallType.Get), CultureInfo.InvariantCulture)
                    }
                    If Not String.IsNullOrWhiteSpace(name) AndAlso b.MaxX > b.MinX AndAlso b.MaxY > b.MinY Then
                        map(SafeKey(name)) = b
                        LogLine(log, "[DIM][POST][BBOX] view=" & name & " min=(" & Fmt(b.MinX) & ";" & Fmt(b.MinY) & ") max=(" & Fmt(b.MaxX) & ";" & Fmt(b.MaxY) & ")")
                    End If
                Catch
                End Try
            Next
        End If
        For Each g In records.GroupBy(Function(r) SafeKey(r.ViewName))
            If map.ContainsKey(g.Key) Then Continue For
            Dim xs = g.SelectMany(Function(r) New Double() {r.SheetFromX, r.SheetToX, r.PlacementX}).ToList()
            Dim ys = g.SelectMany(Function(r) New Double() {r.SheetFromY, r.SheetToY, r.PlacementY}).ToList()
            If xs.Count > 0 AndAlso ys.Count > 0 Then
                map(g.Key) = New ViewBox With {.MinX = xs.Min(), .MaxX = xs.Max(), .MinY = ys.Min(), .MaxY = ys.Max()}
            End If
        Next
        Return map
    End Function

    Private Shared Function CountManualDimensionsIgnored(sheet As Sheet, records As IList(Of AutoDimCreatedDimensionRecord)) As Integer
        If sheet Is Nothing Then Return 0
        Try
            Dim dims = CType(sheet.Dimensions, Dimensions)
            Dim count = CInt(CallByName(dims, "Count", CallType.Get))
            Return Math.Max(0, count - records.Where(Function(r) r.DimensionObject IsNot Nothing AndAlso Not r.Deleted).Count())
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function NormalizeSide(r As AutoDimCreatedDimensionRecord, box As ViewBox) As String
        If Not String.IsNullOrWhiteSpace(r.Side) Then Return r.Side.Trim().ToUpperInvariant()
        If String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then
            Return If(r.PlacementY >= (box.MinY + box.MaxY) * 0.5R, "TOP", "BOTTOM")
        End If
        If String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then
            Return If(r.PlacementX >= (box.MinX + box.MaxX) * 0.5R, "RIGHT", "LEFT")
        End If
        Return "TOP"
    End Function

    Private Shared Function LaneCoordinate(box As ViewBox, side As String, index As Integer) As Double
        Select Case side
            Case "TOP" : Return box.MaxY + (HorizontalLaneStartOffset + index * HorizontalLanePitch)
            Case "BOTTOM" : Return box.MinY - (HorizontalLaneStartOffset + index * HorizontalLanePitch)
            Case "LEFT" : Return box.MinX - (VerticalLaneStartOffset + index * VerticalLanePitch)
            Case "RIGHT" : Return box.MaxX + (VerticalLaneStartOffset + index * VerticalLanePitch)
        End Select
        Return box.MaxY + HorizontalLaneStartOffset
    End Function

    Private Shared Function LanePitch(side As String) As Double
        If String.Equals(side, "LEFT", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(side, "RIGHT", StringComparison.OrdinalIgnoreCase) Then
            Return VerticalLanePitch
        End If
        Return HorizontalLanePitch
    End Function

    Private Shared Function NominalOrderValue(r As AutoDimCreatedDimensionRecord) As Double
        If r Is Nothing Then Return Double.MaxValue
        If r.ExpectedValue > 0.0R AndAlso Not Double.IsNaN(r.ExpectedValue) AndAlso Not Double.IsInfinity(r.ExpectedValue) Then
            Return r.ExpectedValue
        End If
        Return Double.MaxValue
    End Function

    Private Shared Function IsTotalLike(r As AutoDimCreatedDimensionRecord) As Boolean
        Dim s = (If(r.DimName, "") & " " & If(r.DimType, "")).ToLowerInvariant()
        Return s.Contains("total") OrElse
               s.Contains("contourouter") OrElse
               s.Contains("contourbody") OrElse
               s.Contains("bodyheight") OrElse
               s.Contains("bodywidth") OrElse
               s.Contains("foldheight") OrElse
               s.Contains("existingtotal")
    End Function

    Private Shared Function IsPatternChain(r As AutoDimCreatedDimensionRecord) As Boolean
        Return String.Equals(r.DimType, "ChainX", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(r.DimType, "ChainY", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(r.DimType, "HoleSpacingHorizontal", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(r.DimType, "HoleSpacingVertical", StringComparison.OrdinalIgnoreCase) OrElse
               If(r.DimName, "").IndexOf("chainx", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
               If(r.DimName, "").IndexOf("chainy", StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Private Shared Function IsSmallChainYRecord(r As AutoDimCreatedDimensionRecord) As Boolean
        If r Is Nothing Then Return False
        If Not String.Equals(r.DimType, "ChainY", StringComparison.OrdinalIgnoreCase) Then Return False
        Return String.Equals(r.DimName, "ChainY_1", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(r.DimName, "ChainY_3", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function IsFoldLip(r As AutoDimCreatedDimensionRecord) As Boolean
        Dim s = (If(r.DimName, "") & " " & If(r.DimType, "")).ToLowerInvariant()
        Return s.Contains("foldlip") OrElse s.Contains("fold") OrElse s.Contains("lip")
    End Function

    Private Shared Function DistanceOutsideScore(r As AutoDimCreatedDimensionRecord) As Double
        If String.Equals(r.Orientation, "H", StringComparison.OrdinalIgnoreCase) Then Return Math.Abs(r.PlacementY - ((r.SheetFromY + r.SheetToY) * 0.5R))
        If String.Equals(r.Orientation, "V", StringComparison.OrdinalIgnoreCase) Then Return Math.Abs(r.PlacementX - ((r.SheetFromX + r.SheetToX) * 0.5R))
        Return 0.0R
    End Function

    Private Shared Function TotalDimensionVisualScore(r As AutoDimCreatedDimensionRecord,
                                                      viewBoxes As IDictionary(Of String, ViewBox),
                                                      log As Action(Of String)) As Double
        If r Is Nothing Then Return Double.NegativeInfinity
        Dim score As Double = 0.0R
        score += CDbl(r.Priority) * 10.0R
        If r.Safe Then score += 40.0R Else score -= 25.0R
        If r.InsideSheet Then score += 20.0R Else score -= 50.0R
        If r.NearView Then score += 20.0R Else score -= 25.0R
        score += Math.Min(DistanceOutsideScore(r), 0.08R) * 100.0R
        score += CDbl(ExplicitNameScore(r)) * 0.1R

        Dim box As ViewBox = Nothing
        If viewBoxes IsNot Nothing AndAlso viewBoxes.TryGetValue(SafeKey(r.ViewName), box) Then
            Dim minX As Double = 0.0R, minY As Double = 0.0R, maxX As Double = 0.0R, maxY As Double = 0.0R
            If TryReadRecordRange(r, minX, minY, maxX, maxY) Then
                Dim width = maxX - minX
                Dim height = maxY - minY
                Dim viewW = Math.Max(box.MaxX - box.MinX, 0.001R)
                Dim viewH = Math.Max(box.MaxY - box.MinY, 0.001R)
                Dim nearBox = minX >= box.MinX - Math.Max(viewW * 1.5R, 0.12R) AndAlso
                              maxX <= box.MaxX + Math.Max(viewW * 1.5R, 0.12R) AndAlso
                              minY >= box.MinY - Math.Max(viewH * 2.5R, 0.12R) AndAlso
                              maxY <= box.MaxY + Math.Max(viewH * 2.5R, 0.12R)
                If nearBox Then score += 30.0R Else score -= 80.0R
                If width > viewW * 5.0R OrElse height > viewH * 6.0R Then score -= 120.0R
            Else
                score -= 20.0R
            End If
        End If

        Return score
    End Function

    Private Shared Function TryReadRecordRange(r As AutoDimCreatedDimensionRecord,
                                               ByRef minX As Double,
                                               ByRef minY As Double,
                                               ByRef maxX As Double,
                                               ByRef maxY As Double) As Boolean
        If r Is Nothing OrElse r.DimensionObject Is Nothing Then Return False
        Try
            Dim x1 As Double = 0.0R, y1 As Double = 0.0R, x2 As Double = 0.0R, y2 As Double = 0.0R
            r.DimensionObject.Range(x1, y1, x2, y2)
            minX = Math.Min(x1, x2)
            maxX = Math.Max(x1, x2)
            minY = Math.Min(y1, y2)
            maxY = Math.Max(y1, y2)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Shared Function ExplicitNameScore(r As AutoDimCreatedDimensionRecord) As Integer
        Return If(String.IsNullOrWhiteSpace(r.DimName), 0, r.DimName.Length) + If(String.IsNullOrWhiteSpace(r.DimType), 0, r.DimType.Length)
    End Function

    Private Shared Function RoundedKey(value As Double, tol As Double) As String
        If tol <= 0.0R Then tol = 0.001R
        Return (Math.Round(value / tol) * tol).ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function SafeKey(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return "(unknown)"
        Return value.Trim()
    End Function

    Private Shared Function Id(r As AutoDimCreatedDimensionRecord) As String
        If r Is Nothing Then Return "(null)"
        If Not String.IsNullOrWhiteSpace(r.DimName) Then Return r.DimName
        If Not String.IsNullOrWhiteSpace(r.DimType) Then Return r.DimType & "#" & r.CreatedOrder.ToString(CultureInfo.InvariantCulture)
        Return "dim#" & r.CreatedOrder.ToString(CultureInfo.InvariantCulture)
    End Function

    Private Shared Function Fmt(v As Double) As String
        If Double.IsNaN(v) OrElse Double.IsInfinity(v) Then Return "NaN"
        Return v.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function OneLine(value As String) As String
        Return If(value, "").Replace(vbCr, " ").Replace(vbLf, " ")
    End Function

    Private Shared Sub LogLine(log As Action(Of String), message As String)
        Try
            If log IsNot Nothing Then log(message)
        Catch
        End Try
    End Sub

    Private Structure ViewBox
        Public MinX As Double
        Public MinY As Double
        Public MaxX As Double
        Public MaxY As Double
    End Structure
End Class
