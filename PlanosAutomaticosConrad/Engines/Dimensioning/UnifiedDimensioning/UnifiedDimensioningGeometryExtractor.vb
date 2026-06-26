Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.CleanDimensioning

Namespace UnifiedDimensioning

    Public NotInheritable Class UnifiedDimensioningGeometryExtractor
        Private Sub New()
        End Sub

        Public Shared Function BuildProfiles(views As IList(Of DimensionableViewInfo),
                                             log As Action(Of String)) As List(Of UnifiedDimensioningViewProfile)
            Dim result As New List(Of UnifiedDimensioningViewProfile)()
            If views Is Nothing Then Return result

            For Each viewInfo In views
                If viewInfo Is Nothing Then Continue For

                Dim bboxNormalized = NormalizeSuspiciousSheetBox(viewInfo, log)

                Dim profile As New UnifiedDimensioningViewProfile With {
                    .View = viewInfo,
                    .BboxArea = Math.Max(0.0R, viewInfo.WidthSheet) * Math.Max(0.0R, viewInfo.HeightSheet),
                    .BboxSuspect = IsSuspiciousSheetBox(viewInfo),
                    .BboxWasNormalized = bboxNormalized
                }

                profile.IsFlatByName = IsFlatLikeName(viewInfo.ViewName)
                profile.IsIsometricLike = IsIsometricProfile(viewInfo)
                profile.IsTrueFlat = IsTrueFlatPattern(viewInfo, profile.IsFlatByName)
                profile.IsFlatLikeOnly = (Not profile.IsTrueFlat) AndAlso IsFlatLikeCandidate(viewInfo, profile.IsFlatByName, profile.IsIsometricLike)
                profile.IsFlatLikely = profile.IsTrueFlat OrElse profile.IsFlatLikeOnly
                profile.ProfileName = BuildProfileName(viewInfo, profile)

                Dim hvCount As Integer = viewInfo.HorizontalLinesCount + viewInfo.VerticalLinesCount
                profile.HoleScore = viewInfo.CirclesCount * 80
                profile.HvScore = hvCount * 25
                profile.ArcScore = (viewInfo.ArcsCount * 50) + (viewInfo.SplinesCount * 45) + (viewInfo.InclinedLinesCount * 12)
                profile.GeometryScore = profile.HoleScore + profile.HvScore + profile.ArcScore + Math.Min(800, CInt(Math.Round(profile.BboxArea * 5000.0R, MidpointRounding.AwayFromZero)))
                profile.FlatScore = 0

                If profile.IsTrueFlat AndAlso viewInfo.IsDimensionable AndAlso Not profile.IsIsometricLike Then
                    profile.FlatScore += 2200
                    If viewInfo.CirclesCount >= 2 Then profile.FlatScore += 600
                    If hvCount >= 8 Then profile.FlatScore += 500
                    If profile.BboxArea > 0.01R Then profile.FlatScore += 400
                    log?.Invoke("[UNIDIM][VIEW][TRUE_FLAT_DETECTED] index=" & viewInfo.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                                " name=" & viewInfo.ViewName)
                ElseIf profile.IsFlatLikeOnly Then
                    profile.FlatScore += 350
                    log?.Invoke("[UNIDIM][VIEW][FLAT_LIKE_ONLY] index=" & viewInfo.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                                " name=" & viewInfo.ViewName)
                ElseIf profile.IsFlatByName AndAlso Not profile.IsTrueFlat Then
                    log?.Invoke("[UNIDIM][VIEW][FLAT_REJECTED_REASON] index=" & viewInfo.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                                " name=" & viewInfo.ViewName &
                                " reason=name_only_without_true_flat_signals")
                End If

                profile.Score = profile.GeometryScore + profile.FlatScore
                If viewInfo.RoleCandidate = CleanDimensionableViewRole.MainOrPatternView Then
                    profile.Score += 450
                ElseIf viewInfo.RoleCandidate = CleanDimensionableViewRole.OtherOrthographic OrElse
                       viewInfo.RoleCandidate = CleanDimensionableViewRole.OrthographicBelow OrElse
                       viewInfo.RoleCandidate = CleanDimensionableViewRole.OrthographicRight Then
                    profile.Score += 120
                End If
                If profile.IsIsometricLike Then
                    profile.Score -= 2400
                End If
                If profile.BboxSuspect Then
                    profile.Score -= 200
                End If

                log?.Invoke("[UNIDIM][VIEW][SCAN] index=" & viewInfo.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                            " name=" & viewInfo.ViewName)
                log?.Invoke("[UNIDIM][VIEW][PROFILE] index=" & viewInfo.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                            " name=" & viewInfo.ViewName &
                            " profile=" & profile.ProfileName)
                log?.Invoke("[UNIDIM][VIEW][CLASSIFY] index=" & viewInfo.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                            " role=" & viewInfo.RoleCandidate.ToString() &
                            " flatLikely=" & profile.IsFlatLikely.ToString() &
                            " trueFlat=" & profile.IsTrueFlat.ToString() &
                            " isoLike=" & profile.IsIsometricLike.ToString() &
                            " bboxSuspect=" & profile.BboxSuspect.ToString() &
                            " score=" & profile.Score.ToString(CultureInfo.InvariantCulture))

                result.Add(profile)
            Next

            Return result
        End Function

        Public Shared Function SelectViews(profiles As IList(Of UnifiedDimensioningViewProfile),
                                           log As Action(Of String)) As List(Of UnifiedDimensioningViewProfile)
            Dim selected As New List(Of UnifiedDimensioningViewProfile)()
            If profiles Is Nothing Then Return selected

            Dim valid = profiles.
                Where(Function(p) p IsNot Nothing AndAlso
                                  p.View IsNot Nothing AndAlso
                                  IsDimensionableEnough(p) AndAlso
                                  Not p.IsIsometricLike).
                OrderByDescending(Function(p) p.Score).
                ThenBy(Function(p) p.View.ViewIndex).
                ToList()

            If valid.Count = 0 Then
                For Each item In profiles.Where(Function(p) p IsNot Nothing)
                    item.SkipReason = "no_dimensionable_or_isometric"
                    log?.Invoke("[UNIDIM][VIEW][SKIP] index=" & item.View.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                                " name=" & item.View.ViewName &
                                " reason=" & item.SkipReason)
                Next
                Return selected
            End If

            Dim trueFlatPrimary = valid.
                Where(Function(p) p.IsTrueFlat).
                OrderByDescending(Function(p) p.Score).
                ThenByDescending(Function(p) p.BboxArea).
                FirstOrDefault()

            Dim mainPrimary = valid.
                Where(Function(p) p.View.RoleCandidate = CleanDimensionableViewRole.MainOrPatternView AndAlso Not p.IsFlatLikeOnly).
                OrderByDescending(Function(p) p.Score).
                ThenByDescending(Function(p) p.BboxArea).
                FirstOrDefault()

            Dim chosenPrimary = If(trueFlatPrimary, mainPrimary)
            If chosenPrimary Is Nothing Then chosenPrimary = valid.FirstOrDefault()

            If chosenPrimary IsNot Nothing Then
                chosenPrimary.IsPrimary = True
                chosenPrimary.SelectionReason = If(chosenPrimary.IsTrueFlat, "true_flat_primary", "main_priority")
            End If

            For Each item In valid
                item.IsSelected = True
                If String.IsNullOrWhiteSpace(item.SelectionReason) Then
                    item.SelectionReason = If(item.View.RoleCandidate = CleanDimensionableViewRole.MainOrPatternView, "main_or_pattern", "valid_orthographic")
                End If
                selected.Add(item)
                log?.Invoke("[UNIDIM][VIEW][SELECT] index=" & item.View.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                            " name=" & item.View.ViewName &
                            " reason=" & item.SelectionReason &
                            " score=" & item.Score.ToString(CultureInfo.InvariantCulture))
            Next

            For Each item In profiles.Where(Function(p) p IsNot Nothing AndAlso Not p.IsSelected)
                item.SkipReason = If(item.IsIsometricLike, "isometric", "not_selected")
                log?.Invoke("[UNIDIM][VIEW][SKIP] index=" & item.View.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                            " name=" & item.View.ViewName &
                            " reason=" & item.SkipReason)
            Next

            Return selected
        End Function

        Public Shared Function BuildSelectionToken(selected As IList(Of UnifiedDimensioningViewProfile)) As String
            If selected Is Nothing OrElse selected.Count = 0 Then Return String.Empty
            Return String.Join(",", selected.
                               Where(Function(p) p IsNot Nothing AndAlso p.View IsNot Nothing).
                               Select(Function(p) p.View.ViewIndex.ToString(CultureInfo.InvariantCulture)))
        End Function

        Private Shared Function IsFlatLikeName(viewName As String) As Boolean
            Dim n = If(viewName, String.Empty).Trim().ToLowerInvariant()
            If n.Length = 0 Then Return False
            Return n.Contains("flat") OrElse
                   n.Contains("desarrollo") OrElse
                   n.Contains("desarroll") OrElse
                   n.Contains("pattern") OrElse
                   n.Contains("despleg")
        End Function

        Private Shared Function IsTrueFlatPattern(viewInfo As DimensionableViewInfo,
                                                  isFlatByName As Boolean) As Boolean
            If viewInfo Is Nothing Then Return False
            If viewInfo.RoleCandidate = CleanDimensionableViewRole.FlatPatternView Then Return True
            If viewInfo.RoleCandidate <> CleanDimensionableViewRole.MainOrPatternView Then Return False

            Dim hvCount As Integer = viewInfo.HorizontalLinesCount + viewInfo.VerticalLinesCount
            If isFlatByName AndAlso hvCount >= 6 AndAlso viewInfo.CirclesCount + viewInfo.ArcsCount + viewInfo.SplinesCount >= 2 Then
                Return True
            End If

            Return False
        End Function

        Private Shared Function IsFlatLikeCandidate(viewInfo As DimensionableViewInfo,
                                                    isFlatByName As Boolean,
                                                    isIso As Boolean) As Boolean
            If viewInfo Is Nothing OrElse isIso Then Return False
            Dim hvCount As Integer = viewInfo.HorizontalLinesCount + viewInfo.VerticalLinesCount
            Return isFlatByName OrElse
                   (hvCount >= 8 AndAlso
                    viewInfo.WidthSheet >= viewInfo.HeightSheet * 0.75R AndAlso
                    (viewInfo.CirclesCount >= 2 OrElse viewInfo.ArcsCount >= 2 OrElse viewInfo.SplinesCount >= 1)) OrElse
                   (hvCount <= 2 AndAlso
                    viewInfo.CirclesCount >= 4 AndAlso
                    viewInfo.ArcsCount >= 2)
        End Function

        Private Shared Function IsIsometricProfile(viewInfo As DimensionableViewInfo) As Boolean
            If viewInfo Is Nothing Then Return False
            If viewInfo.RoleCandidate = CleanDimensionableViewRole.Isometric Then Return True

            Dim totalLines As Integer = Math.Max(1, viewInfo.HorizontalLinesCount + viewInfo.VerticalLinesCount + viewInfo.InclinedLinesCount)
            Dim inclinedRatio As Double = CDbl(viewInfo.InclinedLinesCount) / CDbl(totalLines)
            Return viewInfo.InclinedLinesCount >= 6 AndAlso
                   inclinedRatio > 0.55R AndAlso
                   viewInfo.CirclesCount = 0 AndAlso
                   viewInfo.ArcsCount <= 1 AndAlso
                   viewInfo.SplinesCount = 0
        End Function

        Private Shared Function BuildProfileName(viewInfo As DimensionableViewInfo,
                                                 profile As UnifiedDimensioningViewProfile) As String
            If profile Is Nothing OrElse viewInfo Is Nothing Then Return "unknown"
            If profile.IsIsometricLike Then Return "isometric_like"
            If profile.IsTrueFlat Then Return "true_flat"
            If profile.IsFlatLikeOnly Then Return "flat_like_only"
            If viewInfo.RoleCandidate = CleanDimensionableViewRole.MainOrPatternView Then Return "main_or_pattern"
            If viewInfo.RoleCandidate = CleanDimensionableViewRole.OrthographicRight OrElse
               viewInfo.RoleCandidate = CleanDimensionableViewRole.OrthographicBelow OrElse
               viewInfo.RoleCandidate = CleanDimensionableViewRole.OtherOrthographic Then Return "orthographic"
            If viewInfo.InclinedLinesCount > 0 AndAlso viewInfo.HorizontalLinesCount + viewInfo.VerticalLinesCount <= 2 Then Return "rotated_or_inclined"
            Return "generic_2d"
        End Function

        Private Shared Function IsDimensionableEnough(profile As UnifiedDimensioningViewProfile) As Boolean
            If profile Is Nothing OrElse profile.View Is Nothing Then Return False
            If profile.View.IsDimensionable Then Return True

            Dim hvCount As Integer = profile.View.HorizontalLinesCount + profile.View.VerticalLinesCount
            Return hvCount >= 2 OrElse
                   profile.View.CirclesCount > 0 OrElse
                   profile.View.ArcsCount > 0 OrElse
                   profile.View.SplinesCount > 0 OrElse
                   profile.IsFlatLikely
        End Function

        Private Shared Function NormalizeSuspiciousSheetBox(viewInfo As DimensionableViewInfo,
                                                            log As Action(Of String)) As Boolean
            If viewInfo Is Nothing Then Return False

            Dim badSheetBox As Boolean = viewInfo.WidthSheet <= 0.0R OrElse
                                         viewInfo.HeightSheet <= 0.0R OrElse
                                         Double.IsNaN(viewInfo.WidthSheet) OrElse
                                         Double.IsNaN(viewInfo.HeightSheet) OrElse
                                         viewInfo.WidthSheet > Math.Max(0.001R, viewInfo.WidthRaw) * 1000.0R OrElse
                                         viewInfo.HeightSheet > Math.Max(0.001R, viewInfo.HeightRaw) * 1000.0R

            If Not badSheetBox Then Return False

            Dim rawWidth = Math.Abs(viewInfo.RawMaxX - viewInfo.RawMinX)
            Dim rawHeight = Math.Abs(viewInfo.RawMaxY - viewInfo.RawMinY)
            If rawWidth <= 0.0R OrElse rawHeight <= 0.0R Then Return False

            viewInfo.WidthSheet = rawWidth
            viewInfo.HeightSheet = rawHeight
            viewInfo.SheetMinX = viewInfo.RawMinX
            viewInfo.SheetMinY = viewInfo.RawMinY
            viewInfo.SheetMaxX = viewInfo.RawMaxX
            viewInfo.SheetMaxY = viewInfo.RawMaxY

            log?.Invoke("[UNIDIM][VIEW][BBOX_NORMALIZED] index=" & viewInfo.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                        " name=" & viewInfo.ViewName &
                        " width=" & rawWidth.ToString("0.######", CultureInfo.InvariantCulture) &
                        " height=" & rawHeight.ToString("0.######", CultureInfo.InvariantCulture))
            Return True
        End Function

        Private Shared Function IsSuspiciousSheetBox(viewInfo As DimensionableViewInfo) As Boolean
            If viewInfo Is Nothing Then Return True
            If viewInfo.WidthSheet <= 0.0R OrElse viewInfo.HeightSheet <= 0.0R Then Return True
            If viewInfo.SheetMaxX < viewInfo.SheetMinX OrElse viewInfo.SheetMaxY < viewInfo.SheetMinY Then Return True

            Dim rawWidth = Math.Abs(viewInfo.RawMaxX - viewInfo.RawMinX)
            Dim rawHeight = Math.Abs(viewInfo.RawMaxY - viewInfo.RawMinY)
            If rawWidth <= 0.0R OrElse rawHeight <= 0.0R Then Return False

            Dim ratioW = viewInfo.WidthSheet / rawWidth
            Dim ratioH = viewInfo.HeightSheet / rawHeight
            Return ratioW < 0.01R OrElse ratioW > 500.0R OrElse ratioH < 0.01R OrElse ratioH > 500.0R
        End Function
    End Class

End Namespace
