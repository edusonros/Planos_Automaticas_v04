Imports System.Globalization
Imports System.IO
Imports System.Linq

Public Class LayoutEngine
    Private Const Tolerance As Double = 0.002
    Private Const CompactGap As Double = 0.006
    Private Const SearchPadding As Double = 0.006
    Private Const DefaultMinimumVisibleAreaRatio As Double = 0.1

    Private ReadOnly _logger As AppLogger
    Private _minimumVisibleAreaRatio As Double = DefaultMinimumVisibleAreaRatio
    Private _mainViewsScaleStepOffset As Integer = 0
    Private _centerSpacingStepOffset As Integer = 0

    Public Sub New()
        Me.New(Nothing)
    End Sub

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function EvaluateTemplateCandidates(modelPath As String,
                                               viewsByRole As IDictionary(Of String, Object),
                                               preferredTemplatePath As String,
                                               result As ViewPlacementResult,
                                               Optional minimumVisibleAreaRatio As Double = DefaultMinimumVisibleAreaRatio,
                                               Optional lockPreferredTemplate As Boolean = True,
                                               Optional mainViewsScaleStepOffset As Integer = 0,
                                               Optional centerSpacingStepOffset As Integer = 0) As List(Of TemplateLayoutEvaluation)
        _minimumVisibleAreaRatio = Math.Max(0.01, Math.Min(0.95, minimumVisibleAreaRatio))
        _mainViewsScaleStepOffset = mainViewsScaleStepOffset
        _centerSpacingStepOffset = centerSpacingStepOffset
        Dim measuredViews As List(Of LayoutViewInfo) = MeasureViews(viewsByRole)
        Dim profiles As List(Of SheetLayoutProfile) = BuildProfiles(preferredTemplatePath)
        Dim availableProfiles As New List(Of SheetLayoutProfile)()

        For Each profile In profiles
            Log("[TEMPLATE][CANDIDATE] format=" & profile.FormatName & " path=" & profile.TemplatePath)
            If File.Exists(profile.TemplatePath) Then
                Log("[TEMPLATE][EXISTS] format=" & profile.FormatName)
                availableProfiles.Add(profile)
            Else
                Log("[TEMPLATE][MISSING] format=" & profile.FormatName & " path=" & profile.TemplatePath)
            End If
        Next

        If measuredViews.Count < 3 OrElse availableProfiles.Count = 0 Then
            Return New List(Of TemplateLayoutEvaluation)()
        End If

        Dim longAsmRatio As Double = 0.0
        Dim longAsmDetected As Boolean = DetectLongAsm(modelPath, measuredViews, longAsmRatio)
        result.LongAsmDetected = longAsmDetected
        result.LongAsmRatio = longAsmRatio

        If String.Equals(GetModelType(modelPath), "ASM", StringComparison.OrdinalIgnoreCase) AndAlso longAsmDetected Then
            Log("[VIEWLAYOUT][LONG_ASM][DETECTED] ratio=" & FormatInvariant(longAsmRatio))
        End If

        Log("[TEMPLATE][EVALUATE][ENTER]")

        Dim partsListEngine As New PartsListEngine(_logger)
        Dim evaluations As New List(Of TemplateLayoutEvaluation)()

        If lockPreferredTemplate Then
            Dim preferred As SheetLayoutProfile = MatchPreferredProfile(availableProfiles, preferredTemplatePath)
            If preferred Is Nothing Then
                preferred = availableProfiles.First()
            End If

            Dim zones As List(Of ReservedZone) = partsListEngine.BuildDefaultReservedZones(preferred)
            Dim evaluation As TemplateLayoutEvaluation = EvaluateProfile(preferred, measuredViews, zones, result)
            evaluation.SelectionReason = "locked_preferred_template"
            evaluations.Add(evaluation)
            LogTemplateEvaluation(evaluation, result)
            result.SelectedTemplateReason = evaluation.SelectionReason
            result.SelectedTemplateFormat = evaluation.Profile.FormatName
            result.UsedTemplatePath = evaluation.Profile.TemplatePath
            Log("[TEMPLATE][SELECTED] format=" & evaluation.Profile.FormatName &
                " scale=" & FormatInvariant(evaluation.StandardScale) &
                " reason=" & evaluation.SelectionReason)
            Return evaluations
        End If

        If Not longAsmDetected Then
            Dim preferred As SheetLayoutProfile = MatchPreferredProfile(availableProfiles, preferredTemplatePath)
            If preferred Is Nothing Then
                preferred = availableProfiles.First()
            End If

            Dim zones As List(Of ReservedZone) = partsListEngine.BuildDefaultReservedZones(preferred)
            Dim evaluation As TemplateLayoutEvaluation = EvaluateProfile(preferred, measuredViews, zones, result)
            evaluation.SelectionReason = "preferred_template_non_long_asm"
            evaluations.Add(evaluation)
            LogTemplateEvaluation(evaluation, result)
            result.SelectedTemplateReason = evaluation.SelectionReason
            result.SelectedTemplateFormat = evaluation.Profile.FormatName
            result.UsedTemplatePath = evaluation.Profile.TemplatePath
            Log("[TEMPLATE][SELECTED] format=" & evaluation.Profile.FormatName &
                " scale=" & FormatInvariant(evaluation.StandardScale) &
                " reason=" & evaluation.SelectionReason)
            Return evaluations
        End If

        For Each profile In availableProfiles
            Dim zones As List(Of ReservedZone) = partsListEngine.BuildDefaultReservedZones(profile)
            Dim evaluation As TemplateLayoutEvaluation = EvaluateProfile(profile, measuredViews, zones, result)
            evaluations.Add(evaluation)
            LogTemplateEvaluation(evaluation, result)
        Next

        Dim validEvaluations As List(Of TemplateLayoutEvaluation) = evaluations.
            Where(Function(e) e.IsValid).
            OrderByDescending(Function(e) e.StandardScale).
            ThenBy(Function(e) e.Profile.FormatPriority).
            ThenByDescending(Function(e) e.VisibleArea).
            ToList()

        If validEvaluations.Count > 0 Then
            Dim selected As TemplateLayoutEvaluation = validEvaluations.First()
            selected.SelectionReason = "best_valid_scale_then_smaller_format"
            result.SelectedTemplateReason = selected.SelectionReason
            result.SelectedTemplateFormat = selected.Profile.FormatName
            result.UsedTemplatePath = selected.Profile.TemplatePath
            Log("[TEMPLATE][SELECTED] format=" & selected.Profile.FormatName &
                " scale=" & FormatInvariant(selected.StandardScale) &
                " reason=" & selected.SelectionReason)
        Else
            Log("[TEMPLATE][SELECTED] format=? reason=no_valid_template_layout")
        End If

        Return evaluations.
            OrderByDescending(Function(e) e.IsValid).
            ThenByDescending(Function(e) e.StandardScale).
            ThenBy(Function(e) e.Profile.FormatPriority).
            ThenByDescending(Function(e) e.VisibleArea).
            ToList()
    End Function

    Public Function OptimizeMainViews(app As Object,
                                      viewsByRole As IDictionary(Of String, Object),
                                      result As ViewPlacementResult,
                                      modelPath As String,
                                      profile As SheetLayoutProfile,
                                      Optional minimumVisibleAreaRatio As Double = DefaultMinimumVisibleAreaRatio,
                                      Optional mainViewsScaleStepOffset As Integer = 0,
                                      Optional centerSpacingStepOffset As Integer = 0) As Boolean
        _minimumVisibleAreaRatio = Math.Max(0.01, Math.Min(0.95, minimumVisibleAreaRatio))
        _mainViewsScaleStepOffset = mainViewsScaleStepOffset
        _centerSpacingStepOffset = centerSpacingStepOffset
        Dim effectiveProfile As SheetLayoutProfile = If(profile, SheetLayoutProfile.CreateA3())

        Log("[VIEWLAYOUT][ENTER] Optimize layout in free template area")
        Log("[VIEWLAYOUT][USER_ADJUST] scaleStepOffset=" & _mainViewsScaleStepOffset.ToString(CultureInfo.InvariantCulture) &
            " centerSpacingStepOffset=" & _centerSpacingStepOffset.ToString(CultureInfo.InvariantCulture))
        Log("[VIEWLAYOUT][MODELTYPE] " & GetModelType(modelPath))
        Log("[VIEWLAYOUT][SHEET] width=" & FormatInvariant(effectiveProfile.SheetWidth) & " height=" & FormatInvariant(effectiveProfile.SheetHeight))
        Log("[VIEWLAYOUT][FREE_AREA][POLYGON] " & String.Join(" ", effectiveProfile.FreePolygon.Select(Function(p) "(" & FormatInvariant(p.X) & "," & FormatInvariant(p.Y) & ")")))

        If result.ReservedZones Is Nothing Then
            result.ReservedZones = New List(Of ReservedZone)()
        End If

        For Each zone In result.ReservedZones
            Log("[VIEWLAYOUT][RESERVED_ZONE] name=" & zone.ZoneName & " " & zone.ToLogString())
        Next

        result.PromotionRejected = False
        result.FallbackLayoutUsed = False
        result.FallbackLayoutReason = String.Empty

        Dim measuredViews As List(Of LayoutViewInfo) = MeasureViews(viewsByRole)
        If measuredViews.Count < 3 Then
            Warn("[VIEWLAYOUT][SUMMARY] No hay suficientes vistas Base/Right/Below para optimizar.")
            Return False
        End If

        For Each info In measuredViews
            Log("[VIEWLAYOUT][VIEW][RANGE][BEFORE] role=" & info.Role &
                " name=" & info.ViewName &
                " range=(" & FormatInvariant(info.Range.MinX) & "," & FormatInvariant(info.Range.MinY) & ")-(" & FormatInvariant(info.Range.MaxX) & "," & FormatInvariant(info.Range.MaxY) & ")" &
                " scale=" & FormatInvariant(info.Scale))
        Next

        Dim evaluation As TemplateLayoutEvaluation = EvaluateProfile(effectiveProfile, measuredViews, result.ReservedZones, result)
        Dim winner As LayoutCandidate = TryCast(evaluation.BestCandidate, LayoutCandidate)
        Dim finalViews As List(Of LayoutViewInfo) = Nothing
        Dim finalValidation As ValidationSummary = Nothing
        Dim lastGood As LayoutSnapshot = Nothing
        Dim layoutApplied As Boolean = False

        result.LayoutWinnerName = If(winner Is Nothing, String.Empty, winner.Name)
        result.SelectedScaleRaw = evaluation.RawScale
        result.BaseCandidateScale = evaluation.BaseStandardScale
        result.SelectedScale = evaluation.StandardScale
        result.PromotionApplied = evaluation.PromotionApplied
        result.PromotionFromScale = If(evaluation.PromotionApplied, evaluation.BaseStandardScale, 0.0)
        result.LayoutVisibleArea = evaluation.VisibleArea

        If winner IsNot Nothing AndAlso evaluation.IsValid Then
            result.LayoutWinnerName = winner.Name
            result.SelectedScaleRaw = winner.RawScale
            result.BaseCandidateScale = winner.BaseStandardScale
            result.SelectedScale = winner.StandardScale
            result.PromotionApplied = winner.PromotionApplied
            result.PromotionFromScale = If(winner.PromotionApplied, winner.BaseStandardScale, 0.0)
            result.LayoutVisibleArea = winner.VisibleArea

            Log("[VIEWLAYOUT][WINNER] name=" & winner.Name &
                " scale=" & FormatInvariant(winner.StandardScale) &
                " score=" & FormatInvariant(winner.Score) &
                " reason=" & winner.Reason)
            Log("[VIEWLAYOUT][SCALE][GROUP] scale=" & FormatInvariant(winner.StandardScale))

            If ApplyLayout(app, measuredViews, winner) Then
                finalViews = MeasureViews(viewsByRole)
                finalValidation = ValidateLayout(finalViews, effectiveProfile, result.ReservedZones, emitWarnings:=False)

                If finalValidation.IsValid Then
                    lastGood = StoreLastKnownGood(winner.Name, winner.StandardScale, finalViews)
                    layoutApplied = True
                Else
                    If winner.PromotionApplied Then
                        Log("[VIEWLAYOUT][PROMOTION][REAL_VALIDATE][FAIL]")
                        If TryRevertPromotionToBase(app, viewsByRole, measuredViews, winner, effectiveProfile, result.ReservedZones, finalViews, finalValidation) Then
                            result.PromotionRejected = True
                            result.PromotionApplied = False
                            result.SelectedScale = winner.StandardScale
                            result.PromotionFromScale = 0.0
                            lastGood = StoreLastKnownGood(winner.Name, winner.StandardScale, finalViews)
                            layoutApplied = True
                        End If
                    End If

                    If Not layoutApplied Then
                        Dim recovered As Boolean = AttemptPostApplyRecovery(app, finalViews, winner, effectiveProfile, result.ReservedZones)
                        If recovered Then
                            finalViews = MeasureViews(viewsByRole)
                            finalValidation = ValidateLayout(finalViews, effectiveProfile, result.ReservedZones, emitWarnings:=False)
                            If finalValidation.IsValid Then
                                lastGood = StoreLastKnownGood(winner.Name, winner.StandardScale, finalViews)
                                layoutApplied = True
                            End If
                        End If
                    End If
                End If
            Else
                Log("[VIEWLAYOUT][SUMMARY] No se pudo aplicar completamente el layout ganador.")
            End If
        Else
            Log("[VIEWLAYOUT][SUMMARY] No existe layout optimizado valido para el formato " & effectiveProfile.FormatName)
        End If

        If Not layoutApplied AndAlso lastGood IsNot Nothing Then
            If TryApplyLayoutSnapshot(app, viewsByRole, lastGood, effectiveProfile, result.ReservedZones, finalViews, finalValidation) Then
                result.LayoutWinnerName = lastGood.LayoutName
                result.SelectedScale = lastGood.Scale
                result.PromotionApplied = False
                layoutApplied = True
            End If
        End If

        If Not layoutApplied Then
                    If TryApplyFallbackSimple(app, viewsByRole, measuredViews, effectiveProfile, result.ReservedZones, evaluation, finalViews, finalValidation) Then
                        result.FallbackLayoutUsed = True
                        result.FallbackLayoutReason = If(finalValidation Is Nothing, "fallback_simple", finalValidation.FailureReason)
                        result.LayoutWinnerName = "FALLBACK_SIMPLE"
                        result.PromotionApplied = False
                        layoutApplied = True
                    End If
        End If

        If Not layoutApplied OrElse finalViews Is Nothing OrElse finalViews.Count < 3 Then
            result.LayoutWinnerName = String.Empty
            result.LayoutBorderClear = False
            result.LayoutInsideFreeAreaMain = False
            result.LayoutInsideFreeAreaRight = False
            result.LayoutInsideFreeAreaBelow = False
            result.LayoutReservedZonesClear = False
            result.LayoutOverlapClear = False
            Warn("[VIEWLAYOUT][SUMMARY] No existe ningun fallback posible.")
            Return False
        End If

        finalValidation = ValidateLayout(finalViews, effectiveProfile, result.ReservedZones)
        ApplyValidationToResult(result, finalValidation)
        UpdatePlacedViews(result, finalViews)

        If finalValidation.IsValid Then
            Log("[VIEWLAYOUT][VALIDATE][OK]")
        Else
            Warn("[VIEWLAYOUT][VALIDATE][WARN]")
        End If

        Log("[VIEWLAYOUT][SUMMARY] modelType=" & GetModelType(modelPath))
        Log("[VIEWLAYOUT][SUMMARY] baseCandidateScale=" & FormatInvariant(result.BaseCandidateScale))
        Log("[VIEWLAYOUT][SUMMARY] scaleMainGroup=" & FormatInvariant(result.SelectedScale))
        Log("[VIEWLAYOUT][SUMMARY] promotionApplied=" & result.PromotionApplied.ToString())
        Log("[VIEWLAYOUT][SUMMARY] visibleArea=" & FormatInvariant(finalValidation.VisibleArea))
        Log("[VIEWLAYOUT][SUMMARY] visibleAreaRatio=" & FormatInvariant(finalValidation.VisibleAreaRatio))
        Log("[VIEWLAYOUT][SUMMARY] insideFreeArea Main=" & result.LayoutInsideFreeAreaMain.ToString() &
            " Right=" & result.LayoutInsideFreeAreaRight.ToString() &
            " Below=" & result.LayoutInsideFreeAreaBelow.ToString())
        Log("[VIEWLAYOUT][SUMMARY] borderClear=" & result.LayoutBorderClear.ToString())
        Log("[VIEWLAYOUT][SUMMARY] reservedZonesClear=" & result.LayoutReservedZonesClear.ToString())
        Log("[VIEWLAYOUT][ENTER] DONE")
        Return finalValidation.IsValid OrElse result.FallbackLayoutUsed
    End Function

    Public Function GetNearestStandardScaleBelow(value As Double) As Double
        Dim standardScales As Double() = GetStandardScales()
        Log("[VIEWLAYOUT][SCALE][RAW] value=" & FormatInvariant(value))

        If value >= 1.0 Then
            Log("[VIEWLAYOUT][SCALE][STANDARD_BELOW] chosen=1")
            Return 1.0
        End If

        For Each scaleValue In standardScales
            If scaleValue <= value + 0.0000001 Then
                Log("[VIEWLAYOUT][SCALE][STANDARD_BELOW] chosen=" & FormatInvariant(scaleValue))
                Return scaleValue
            End If
        Next

        Log("[VIEWLAYOUT][SCALE][STANDARD_BELOW] chosen=0.01")
        Return 0.01
    End Function

    Private Function GetNextHigherStandardScale(currentScale As Double) As Double
        Dim standardScales As Double() = GetStandardScales()
        For index As Integer = standardScales.Length - 1 To 0 Step -1
            If Math.Abs(standardScales(index) - currentScale) <= 0.0000001 AndAlso index > 0 Then
                Return standardScales(index - 1)
            End If
        Next

        For Each scaleValue In standardScales.Reverse()
            If scaleValue > currentScale + 0.0000001 Then
                Return scaleValue
            End If
        Next

        Return currentScale
    End Function

    Private Function GetNextLowerStandardScale(currentScale As Double) As Double
        Dim standardScales As Double() = GetStandardScales()
        For index As Integer = 0 To standardScales.Length - 1
            If Math.Abs(standardScales(index) - currentScale) <= 0.0000001 AndAlso index < standardScales.Length - 1 Then
                Return standardScales(index + 1)
            End If
        Next

        For Each scaleValue In standardScales
            If scaleValue < currentScale - 0.0000001 Then
                Return scaleValue
            End If
        Next

        Return currentScale
    End Function

    Private Function GetStandardScales() As Double()
        Return New Double() {1.0, 0.75, 0.5, 0.4, 0.333333, 0.25, 0.2, 0.1, 0.05, 0.025, 0.02, 0.01}
    End Function

    Private Function ResolveCenterSpacingGap(baseGap As Double) As Double
        Return Math.Max(0.002R, baseGap + (_centerSpacingStepOffset * 0.004R))
    End Function

    Private Function ApplyCenterSpacingAdjustment(source As IDictionary(Of String, LayoutRect),
                                                  profile As SheetLayoutProfile) As Dictionary(Of String, LayoutRect)
        Dim adjusted As Dictionary(Of String, LayoutRect) = CloneRanges(source)
        If adjusted.Count = 0 OrElse _centerSpacingStepOffset = 0 Then
            Return adjusted
        End If

        Dim delta As Double = _centerSpacingStepOffset * 0.004R
        If adjusted.ContainsKey("Right") Then
            Dim rightRect = adjusted("Right")
            adjusted("Right") = New LayoutRect(rightRect.MinX + delta, rightRect.MinY, rightRect.MaxX + delta, rightRect.MaxY)
        End If
        If adjusted.ContainsKey("Below") Then
            Dim belowRect = adjusted("Below")
            adjusted("Below") = New LayoutRect(belowRect.MinX, belowRect.MinY - delta, belowRect.MaxX, belowRect.MaxY - delta)
        End If

        Return CenterOrthographicGroupHorizontally(adjusted, profile)
    End Function

    Private Function BuildProfiles(preferredTemplatePath As String) As List(Of SheetLayoutProfile)
        Dim profiles As New List(Of SheetLayoutProfile) From {
            SheetLayoutProfile.CreateA3(),
            SheetLayoutProfile.CreateA2(),
            SheetLayoutProfile.CreateA1()
        }

        Dim preferredFileName As String = Path.GetFileName(preferredTemplatePath)
        If Not String.IsNullOrWhiteSpace(preferredTemplatePath) AndAlso Not profiles.Any(Function(p) String.Equals(p.TemplatePath, preferredTemplatePath, StringComparison.OrdinalIgnoreCase)) Then
            If Not String.IsNullOrWhiteSpace(preferredFileName) Then
                If preferredFileName.IndexOf("A3", StringComparison.OrdinalIgnoreCase) >= 0 Then
                    profiles(0).TemplatePath = preferredTemplatePath
                ElseIf preferredFileName.IndexOf("A2", StringComparison.OrdinalIgnoreCase) >= 0 Then
                    profiles(1).TemplatePath = preferredTemplatePath
                ElseIf preferredFileName.IndexOf("A1", StringComparison.OrdinalIgnoreCase) >= 0 Then
                    profiles(2).TemplatePath = preferredTemplatePath
                End If
            End If
        End If

        Return profiles
    End Function

    Private Function MatchPreferredProfile(profiles As IEnumerable(Of SheetLayoutProfile), preferredTemplatePath As String) As SheetLayoutProfile
        If String.IsNullOrWhiteSpace(preferredTemplatePath) Then
            Return Nothing
        End If

        Return profiles.FirstOrDefault(Function(p) String.Equals(p.TemplatePath, preferredTemplatePath, StringComparison.OrdinalIgnoreCase))
    End Function

    Private Function EvaluateProfile(profile As SheetLayoutProfile,
                                     views As List(Of LayoutViewInfo),
                                     reservedZones As List(Of ReservedZone),
                                     result As ViewPlacementResult) As TemplateLayoutEvaluation
        Dim evaluation As New TemplateLayoutEvaluation() With {
            .Profile = profile
        }

        Dim candidates As List(Of LayoutCandidate) = BuildCandidates(profile)
        For Each candidate In candidates
            EvaluateCandidate(candidate, views, profile, reservedZones)
        Next

        Dim validCandidates As List(Of LayoutCandidate) = candidates.
            Where(Function(c) c.IsValid).
            OrderByDescending(Function(c) c.StandardScale).
            ThenByDescending(Function(c) c.VisibleArea).
            ThenByDescending(Function(c) c.Score).
            ToList()

        evaluation.BestCandidate = validCandidates.FirstOrDefault()

        If evaluation.BestCandidate IsNot Nothing Then
            evaluation.IsValid = True
            evaluation.RawScale = evaluation.BestCandidate.RawScale
            evaluation.StandardScale = evaluation.BestCandidate.StandardScale
            evaluation.BaseStandardScale = evaluation.BestCandidate.BaseStandardScale
            evaluation.PromotionApplied = evaluation.BestCandidate.PromotionApplied
            evaluation.VisibleArea = evaluation.BestCandidate.VisibleArea
            evaluation.Reason = "valid_template_layout"
        Else
            Dim fallback As LayoutCandidate = candidates.
                OrderByDescending(Function(c) c.StandardScale).
                ThenByDescending(Function(c) c.VisibleArea).
                ThenByDescending(Function(c) c.Score).
                FirstOrDefault()
            evaluation.BestCandidate = fallback
            If fallback IsNot Nothing Then
                evaluation.RawScale = fallback.RawScale
                evaluation.StandardScale = fallback.StandardScale
                evaluation.BaseStandardScale = fallback.BaseStandardScale
                evaluation.PromotionApplied = fallback.PromotionApplied
                evaluation.VisibleArea = fallback.VisibleArea
            End If
            evaluation.Reason = "no_valid_layout"
        End If

        Return evaluation
    End Function

    Private Sub LogTemplateEvaluation(evaluation As TemplateLayoutEvaluation, result As ViewPlacementResult)
        Dim message As String = "[TEMPLATE][EVALUATE] format=" & evaluation.Profile.FormatName &
            " scale=" & FormatInvariant(evaluation.StandardScale) &
            " baseScale=" & FormatInvariant(evaluation.BaseStandardScale) &
            " raw=" & FormatInvariant(evaluation.RawScale) &
            " promoted=" & evaluation.PromotionApplied.ToString() &
            " valid=" & evaluation.IsValid.ToString() &
            " reason=" & evaluation.Reason
        Log(message)
        If result IsNot Nothing Then
            result.TemplateEvaluations.Add(message)
        End If
    End Sub

    Private Function DetectLongAsm(modelPath As String, views As List(Of LayoutViewInfo), ByRef ratio As Double) As Boolean
        ratio = 0.0
        If Not String.Equals(GetModelType(modelPath), "ASM", StringComparison.OrdinalIgnoreCase) Then
            Return False
        End If

        Dim baseView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Base", StringComparison.OrdinalIgnoreCase))
        Dim belowView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Below", StringComparison.OrdinalIgnoreCase))

        Dim ratios As New List(Of Double)()
        If baseView IsNot Nothing AndAlso baseView.Range.Height > 0 Then
            ratios.Add(baseView.Range.Width / baseView.Range.Height)
        End If
        If belowView IsNot Nothing AndAlso belowView.Range.Height > 0 Then
            ratios.Add(belowView.Range.Width / belowView.Range.Height)
        End If

        If ratios.Count > 0 Then
            ratio = ratios.Max()
        End If

        Return ratio > 10.0 OrElse
               (baseView IsNot Nothing AndAlso baseView.Range.Width > 2.0) OrElse
               (belowView IsNot Nothing AndAlso belowView.Range.Width > 2.0)
    End Function

    Private Function BuildCandidates(profile As SheetLayoutProfile) As List(Of LayoutCandidate)
        Dim leftMinX As Double = profile.FreePolygon.First().X + 0.005
        Dim topMaxY As Double = profile.FreePolygon.Last().Y - 0.005
        Dim leftKneeX As Double = 0.2198
        Dim rightMaxX As Double = profile.FreePolygon(3).X - 0.005
        Dim rightMinX As Double = leftKneeX + 0.02
        Dim bottomBandTop As Double = 0.04
        Dim mainBandBottom As Double = 0.135

        Return New List(Of LayoutCandidate) From {
            New LayoutCandidate("A", "clasico", New Dictionary(Of String, LayoutRect) From {
                {"Base", New LayoutRect(leftMinX + 0.0114, 0.1723, 0.2334, topMaxY)},
                {"Right", New LayoutRect(0.2454, 0.1717, rightMaxX, topMaxY)},
                {"Below", New LayoutRect(leftMinX + 0.0114, 0.0883, 0.2334, 0.1723)}
            }),
            New LayoutCandidate("B", "base_dominante", New Dictionary(Of String, LayoutRect) From {
                {"Base", New LayoutRect(leftMinX, mainBandBottom, leftKneeX + 0.03, topMaxY)},
                {"Right", New LayoutRect(rightMinX, mainBandBottom, rightMaxX, topMaxY)},
                {"Below", New LayoutRect(leftMinX, 0.01, leftKneeX + 0.03, bottomBandTop - 0.005)}
            }),
            New LayoutCandidate("C", "compacto", New Dictionary(Of String, LayoutRect) From {
                {"Base", New LayoutRect(leftMinX + 0.02, mainBandBottom + 0.01, leftKneeX + 0.015, topMaxY - 0.01)},
                {"Right", New LayoutRect(rightMinX, mainBandBottom + 0.01, rightMaxX, topMaxY - 0.01)},
                {"Below", New LayoutRect(leftMinX + 0.02, 0.02, leftKneeX + 0.065, mainBandBottom)}
            }),
            New LayoutCandidate("D", "columna", New Dictionary(Of String, LayoutRect) From {
                {"Base", New LayoutRect(leftMinX, 0.16, leftKneeX - 0.015, topMaxY)},
                {"Right", New LayoutRect(leftKneeX + 0.005, 0.08, rightMaxX, topMaxY)},
                {"Below", New LayoutRect(leftMinX, 0.02, leftKneeX - 0.015, 0.15)}
            })
        }
    End Function

    Private Sub EvaluateCandidate(candidate As LayoutCandidate,
                                  views As List(Of LayoutViewInfo),
                                  profile As SheetLayoutProfile,
                                  reservedZones As List(Of ReservedZone))
        Log("[VIEWLAYOUT][CANDIDATE][ENTER] name=" & candidate.Name)

        Dim rawScale As Double = Double.MaxValue
        For Each view In views
            Dim slot As LayoutRect = candidate.Slots(view.Role)
            Log("[VIEWLAYOUT][CANDIDATE][SLOT] role=" & view.Role & " minX=" & FormatInvariant(slot.MinX) & " minY=" & FormatInvariant(slot.MinY) & " maxX=" & FormatInvariant(slot.MaxX) & " maxY=" & FormatInvariant(slot.MaxY))
            rawScale = Math.Min(rawScale, slot.Width / Math.Max(view.Range.Width, 0.000001))
            rawScale = Math.Min(rawScale, slot.Height / Math.Max(view.Range.Height, 0.000001))
        Next

        candidate.RawScale = Math.Max(0.0, rawScale)
        candidate.StandardScale = GetNearestStandardScaleBelow(candidate.RawScale)
        candidate.BaseStandardScale = candidate.StandardScale
        If candidate.StandardScale > candidate.RawScale + 0.0000001 Then
            Warn("[VIEWLAYOUT][SCALE][ERROR] selected_scale_greater_than_raw")
        End If

        Log("[VIEWLAYOUT][CANDIDATE][SCALE_RAW] value=" & FormatInvariant(candidate.RawScale))
        Log("[VIEWLAYOUT][CANDIDATE][SCALE_STANDARD] value=" & FormatInvariant(candidate.StandardScale))

        Dim baselineRanges As Dictionary(Of String, LayoutRect) = BuildSeedRanges(candidate, views, candidate.StandardScale, profile)
        candidate.FinalRanges = baselineRanges

        Dim validation As ValidationSummary = ValidateLayout(candidate.FinalRanges, profile, reservedZones, emitWarnings:=False)
        If Not validation.IsValid Then
            Dim compactRanges As Dictionary(Of String, LayoutRect) = TryFindCompactPlacement(candidate, views, profile, reservedZones, candidate.StandardScale)
            If compactRanges IsNot Nothing Then
                candidate.FinalRanges = compactRanges
                validation = ValidateLayout(candidate.FinalRanges, profile, reservedZones, emitWarnings:=False)
            End If
        End If

        If validation.IsValid Then
            PromoteCandidate(candidate, views, profile, reservedZones)
            validation = ValidateLayout(candidate.FinalRanges, profile, reservedZones, emitWarnings:=False)
        End If

        If validation.IsValid Then
            ApplyRequestedScaleOffset(candidate, views, profile, reservedZones)
            validation = ValidateLayout(candidate.FinalRanges, profile, reservedZones, emitWarnings:=False)
        End If

        candidate.VisibleArea = candidate.FinalRanges.Values.Sum(Function(r) r.Width * r.Height)
        candidate.VisibleAreaRatio = ComputeVisibleAreaRatio(candidate.VisibleArea, profile)
        Log("[VIEWLAYOUT][CANDIDATE][VISIBLE_AREA] value=" & FormatInvariant(candidate.VisibleArea))
        Log("[VIEWLAYOUT][CANDIDATE][VISIBLE_AREA_RATIO] value=" & FormatInvariant(candidate.VisibleAreaRatio))

        candidate.IsValid = validation.IsValid
        candidate.Score = CalculateScore(candidate, validation)
        candidate.Reason = If(validation.IsValid, If(candidate.PromotionApplied, "valid_promoted_scale", "valid_max_scale"), validation.FailureReason)

        Log("[VIEWLAYOUT][CANDIDATE][VALID] " & candidate.IsValid.ToString())
        Log("[VIEWLAYOUT][CANDIDATE][SCORE] value=" & FormatInvariant(candidate.Score))
    End Sub

    Private Function CalculateScore(candidate As LayoutCandidate, validation As ValidationSummary) As Double
        Dim penalty As Double = 0.0
        If Not validation.BorderClear Then penalty += 5000.0
        If Not validation.ReservedZonesClear Then penalty += 3000.0
        If Not validation.OverlapClear Then penalty += 3000.0
        If Not validation.InsideFreeAreaByRole.Values.All(Function(v) v) Then penalty += 5000.0

        Dim baseRect As LayoutRect = candidate.FinalRanges("Base")
        Dim rightRect As LayoutRect = candidate.FinalRanges("Right")
        Dim belowRect As LayoutRect = candidate.FinalRanges("Below")
        Dim alignRightDelta As Double = Math.Abs(baseRect.CenterY - rightRect.CenterY)
        Dim alignBelowDelta As Double = Math.Abs(baseRect.CenterX - belowRect.CenterX)

        Dim areaRatioPenalty As Double = 0.0
        If candidate.VisibleAreaRatio < _minimumVisibleAreaRatio Then
            areaRatioPenalty = (_minimumVisibleAreaRatio - candidate.VisibleAreaRatio) * 1000000.0
        End If

        Return (candidate.StandardScale * 100000.0) + (candidate.VisibleArea * 10000.0) - penalty - areaRatioPenalty - alignRightDelta - alignBelowDelta
    End Function

    Private Function BuildSeedRanges(candidate As LayoutCandidate,
                                     views As List(Of LayoutViewInfo),
                                     scale As Double,
                                     profile As SheetLayoutProfile) As Dictionary(Of String, LayoutRect)
        Dim finalRanges As New Dictionary(Of String, LayoutRect)(StringComparer.OrdinalIgnoreCase)

        For Each view In views
            Dim slot As LayoutRect = candidate.Slots(view.Role)
            Dim scaledWidth As Double = view.Range.Width * scale
            Dim scaledHeight As Double = view.Range.Height * scale
            finalRanges(view.Role) = LayoutRect.FromCenter(slot.CenterX, slot.CenterY, scaledWidth, scaledHeight)
        Next

        finalRanges = CenterOrthographicGroupHorizontally(finalRanges, profile)
        Return ApplyCenterSpacingAdjustment(finalRanges, profile)
    End Function

    Private Sub ApplyRequestedScaleOffset(candidate As LayoutCandidate,
                                          views As List(Of LayoutViewInfo),
                                          profile As SheetLayoutProfile,
                                          reservedZones As List(Of ReservedZone))
        If candidate Is Nothing OrElse views Is Nothing OrElse views.Count = 0 Then
            Return
        End If

        If _mainViewsScaleStepOffset = 0 Then
            Return
        End If

        Dim currentScale As Double = candidate.StandardScale
        Dim bestScale As Double = currentScale
        Dim bestRanges As Dictionary(Of String, LayoutRect) = CloneRanges(candidate.FinalRanges)
        Dim direction As Integer = Math.Sign(_mainViewsScaleStepOffset)

        For stepIndex As Integer = 1 To Math.Abs(_mainViewsScaleStepOffset)
            Dim nextScale As Double = If(direction > 0, GetNextHigherStandardScale(currentScale), GetNextLowerStandardScale(currentScale))
            If Math.Abs(nextScale - currentScale) <= 0.0000001 Then
                Exit For
            End If

            Dim requestedRanges As Dictionary(Of String, LayoutRect) = TryFindCompactPlacement(candidate, views, profile, reservedZones, nextScale)
            If requestedRanges Is Nothing Then
                requestedRanges = BuildSeedRanges(candidate, views, nextScale, profile)
            End If

            Dim validation As ValidationSummary = ValidateLayout(requestedRanges, profile, reservedZones, emitWarnings:=False)
            Log("[VIEWLAYOUT][USER_SCALE][TRY] requestedScale=" & FormatInvariant(nextScale) &
                " valid=" & validation.IsValid.ToString() &
                " step=" & stepIndex.ToString(CultureInfo.InvariantCulture))

            If Not validation.IsValid Then
                Exit For
            End If

            bestScale = nextScale
            bestRanges = requestedRanges
            currentScale = nextScale
        Next

        candidate.StandardScale = bestScale
        candidate.FinalRanges = bestRanges
        candidate.PromotionApplied = candidate.PromotionApplied OrElse bestScale > candidate.BaseStandardScale + 0.0000001
        Log("[VIEWLAYOUT][USER_SCALE][APPLIED] finalScale=" & FormatInvariant(bestScale) &
            " scaleStepOffset=" & _mainViewsScaleStepOffset.ToString(CultureInfo.InvariantCulture))
    End Sub

    Private Sub PromoteCandidate(candidate As LayoutCandidate,
                                 views As List(Of LayoutViewInfo),
                                 profile As SheetLayoutProfile,
                                 reservedZones As List(Of ReservedZone))
        Log("[VIEWLAYOUT][PROMOTION][ENTER] candidate=" & candidate.Name & " scale=" & FormatInvariant(candidate.StandardScale))

        Dim currentScale As Double = candidate.StandardScale
        Dim bestRanges As Dictionary(Of String, LayoutRect) = CloneRanges(candidate.FinalRanges)
        Dim bestRatio As Double = ComputeVisibleAreaRatio(bestRanges.Values.Sum(Function(r) r.Width * r.Height), profile)
        Dim nextScale As Double = GetNextHigherStandardScale(currentScale)
        Do While nextScale > currentScale + 0.0000001
            Log("[VIEWLAYOUT][PROMOTION][TRY] scale=" & FormatInvariant(nextScale))
            Dim promotedRanges As Dictionary(Of String, LayoutRect) = TryFindCompactPlacement(candidate, views, profile, reservedZones, nextScale)
            If promotedRanges Is Nothing Then
                Log("[VIEWLAYOUT][PROMOTION][REJECT] reason=no_compact_fit")
                Exit Do
            End If

            Dim validation As ValidationSummary = ValidateLayout(promotedRanges, profile, reservedZones, emitWarnings:=False)
            If Not validation.IsValid Then
                Log("[VIEWLAYOUT][PROMOTION][REJECT] reason=" & validation.FailureReason)
                Exit Do
            End If

            bestRanges = promotedRanges
            candidate.FinalRanges = promotedRanges
            candidate.StandardScale = nextScale
            candidate.PromotionApplied = True
            bestRatio = ComputeVisibleAreaRatio(promotedRanges.Values.Sum(Function(r) r.Width * r.Height), profile)
            Log("[VIEWLAYOUT][PROMOTION][VALID] scale=" & FormatInvariant(nextScale))
            Log("[VIEWLAYOUT][PROMOTION][VISIBLE_AREA_RATIO] value=" & FormatInvariant(bestRatio))

            If bestRatio >= _minimumVisibleAreaRatio - 0.0000001 Then
                Exit Do
            End If

            currentScale = nextScale
            nextScale = GetNextHigherStandardScale(currentScale)
        Loop

        candidate.FinalRanges = bestRanges
        If candidate.PromotionApplied Then
            candidate.VisibleArea = candidate.FinalRanges.Values.Sum(Function(r) r.Width * r.Height)
            candidate.VisibleAreaRatio = ComputeVisibleAreaRatio(candidate.VisibleArea, profile)
            Log("[VIEWLAYOUT][PROMOTION][WINNER] scale=" & FormatInvariant(candidate.StandardScale))
        End If
    End Sub

    Private Function TryFindCompactPlacement(candidate As LayoutCandidate,
                                             views As List(Of LayoutViewInfo),
                                             profile As SheetLayoutProfile,
                                             reservedZones As List(Of ReservedZone),
                                             scale As Double) As Dictionary(Of String, LayoutRect)
        Log("[VIEWLAYOUT][PROMOTION][REDISTRIBUTE][TRY] candidate=" & candidate.Name & " scale=" & FormatInvariant(scale))

        Dim baseView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Base", StringComparison.OrdinalIgnoreCase))
        Dim rightView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Right", StringComparison.OrdinalIgnoreCase))
        Dim belowView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Below", StringComparison.OrdinalIgnoreCase))

        If baseView Is Nothing OrElse rightView Is Nothing OrElse belowView Is Nothing Then
            Return Nothing
        End If

        Dim baseWidth As Double = baseView.Range.Width * scale
        Dim baseHeight As Double = baseView.Range.Height * scale
        Dim rightWidth As Double = rightView.Range.Width * scale
        Dim rightHeight As Double = rightView.Range.Height * scale
        Dim belowWidth As Double = belowView.Range.Width * scale
        Dim belowHeight As Double = belowView.Range.Height * scale

        Dim gapX As Double = ResolveCenterSpacingGap(CompactGap)
        Dim gapY As Double = ResolveCenterSpacingGap(CompactGap)
        Dim slotBaseCenter As LayoutRect = candidate.Slots("Base")
        Dim preferredCenterX As Double = GetHorizontalFreeBandCenterX(profile)
        Dim preferredCenterY As Double = slotBaseCenter.CenterY

        Dim searchMinX As Double = profile.SafeMinX + (Math.Max(baseWidth, belowWidth) / 2.0) + SearchPadding
        Dim searchMaxX As Double = Math.Min(profile.SafeMaxX - (Math.Max(baseWidth, rightWidth) / 2.0) - SearchPadding - rightWidth / 2.0 - gapX, profile.SafeMaxX - baseWidth / 2.0 - SearchPadding)
        Dim searchMinY As Double = profile.SafeMinY + belowHeight + gapY + (baseHeight / 2.0) + SearchPadding
        Dim searchMaxY As Double = profile.SafeMaxY - (baseHeight / 2.0) - SearchPadding

        If searchMinX > searchMaxX OrElse searchMinY > searchMaxY Then
            Return Nothing
        End If

        Dim xPositions As List(Of Double) = BuildSearchAxis(preferredCenterX, searchMinX, searchMaxX, 12)
        Dim yPositions As List(Of Double) = BuildSearchAxis(preferredCenterY, searchMinY, searchMaxY, 12)
        Dim bestRanges As Dictionary(Of String, LayoutRect) = Nothing
        Dim bestScore As Double = Double.MinValue

        For Each baseCenterY In yPositions
            For Each baseCenterX In xPositions
                Dim candidateRanges As New Dictionary(Of String, LayoutRect)(StringComparer.OrdinalIgnoreCase)
                candidateRanges("Base") = LayoutRect.FromCenter(baseCenterX, baseCenterY, baseWidth, baseHeight)
                candidateRanges("Right") = LayoutRect.FromCenter(baseCenterX + (baseWidth / 2.0) + gapX + (rightWidth / 2.0),
                                                                  baseCenterY,
                                                                  rightWidth,
                                                                  rightHeight)
                candidateRanges("Below") = LayoutRect.FromCenter(baseCenterX,
                                                                  baseCenterY - (baseHeight / 2.0) - gapY - (belowHeight / 2.0),
                                                                  belowWidth,
                                                                  belowHeight)

                candidateRanges = CenterOrthographicGroupHorizontally(candidateRanges, profile)

                Dim validation As ValidationSummary = ValidateLayout(candidateRanges, profile, reservedZones, emitWarnings:=False)
                If Not validation.IsValid Then
                    Continue For
                End If

                Dim groupMaxX As Double = candidateRanges.Values.Max(Function(r) r.MaxX)
                Dim groupMinX As Double = candidateRanges.Values.Min(Function(r) r.MinX)
                Dim groupMinY As Double = candidateRanges.Values.Min(Function(r) r.MinY)
                Dim groupMaxY As Double = candidateRanges.Values.Max(Function(r) r.MaxY)
                Dim topBias As Double = groupMaxY
                Dim horizontalCenterDelta As Double = Math.Abs(((groupMinX + groupMaxX) / 2.0) - GetHorizontalFreeBandCenterX(profile))
                Dim score As Double = validation.VisibleArea * 10000.0 + topBias - (horizontalCenterDelta * 10000.0)

                If score > bestScore Then
                    bestScore = score
                    bestRanges = candidateRanges
                End If
            Next
        Next

        Return bestRanges
    End Function

    Private Function BuildSearchAxis(preferredValue As Double,
                                     minValue As Double,
                                     maxValue As Double,
                                     divisions As Integer) As List(Of Double)
        Dim values As New List(Of Double)()
        values.Add(Math.Min(maxValue, Math.Max(minValue, preferredValue)))
        values.Add(minValue)
        values.Add(maxValue)

        If divisions <= 1 Then
            Return values.Distinct().ToList()
        End If

        Dim stepSize As Double = (maxValue - minValue) / divisions
        For index As Integer = 0 To divisions
            values.Add(minValue + (index * stepSize))
        Next

        Return values.
            Distinct().
            OrderBy(Function(v) Math.Abs(v - preferredValue)).
            ToList()
    End Function

    Private Function CloneRanges(source As IDictionary(Of String, LayoutRect)) As Dictionary(Of String, LayoutRect)
        Dim clone As New Dictionary(Of String, LayoutRect)(StringComparer.OrdinalIgnoreCase)
        For Each kvp In source
            clone(kvp.Key) = New LayoutRect(kvp.Value.MinX, kvp.Value.MinY, kvp.Value.MaxX, kvp.Value.MaxY)
        Next
        Return clone
    End Function

    Private Function ApplyLayout(app As Object,
                                 measuredViews As List(Of LayoutViewInfo),
                                 winner As LayoutCandidate) As Boolean
        For Each info In measuredViews
            If Not ApplyScale(info.ViewObject, info.Role, winner.StandardScale) Then
                Warn("[VIEWLAYOUT][SCALE][APPLY][FAIL] role=" & info.Role)
                Return False
            End If

            ForceUpdateView(info.ViewObject)
        Next

        For Each info In measuredViews
            Dim targetRect As LayoutRect = winner.FinalRanges(info.Role)
            If Not MoveViewRangeCenterToPoint(app, info.ViewObject, info.Role, targetRect.CenterX, targetRect.CenterY) Then
                Return False
            End If
        Next

        Return True
    End Function

    Private Function AttemptPostApplyRecovery(app As Object,
                                              actualViews As List(Of LayoutViewInfo),
                                              winner As LayoutCandidate,
                                              profile As SheetLayoutProfile,
                                              reservedZones As List(Of ReservedZone)) As Boolean
        Log("[VIEWLAYOUT][POSTAPPLY][ENTER]")

        Dim recoveredRanges As Dictionary(Of String, LayoutRect) = TryFindCompactPlacement(winner, actualViews, profile, reservedZones, 1.0)
        If recoveredRanges IsNot Nothing Then
            Log("[VIEWLAYOUT][POSTAPPLY][TRY] mode=same_scale")
            If ApplyExactRanges(app, actualViews, recoveredRanges) Then
                Dim validation As ValidationSummary = ValidateLayout(recoveredRanges, profile, reservedZones, emitWarnings:=False)
                If validation.IsValid Then
                    winner.FinalRanges = recoveredRanges
                    Log("[VIEWLAYOUT][POSTAPPLY][OK] mode=same_scale")
                    Return True
                End If
            End If
        End If

        If winner.PromotionApplied AndAlso winner.BaseStandardScale > 0 Then
            Log("[VIEWLAYOUT][POSTAPPLY][TRY] mode=fallback_scale scale=" & FormatInvariant(winner.BaseStandardScale))
            For Each info In actualViews
                If Not ApplyScale(info.ViewObject, info.Role, winner.BaseStandardScale) Then
                    Return False
                End If
                ForceUpdateView(info.ViewObject)
            Next

            Dim downgradedViews As List(Of LayoutViewInfo) = MeasureViews(actualViews.ToDictionary(Function(v) v.Role, Function(v) v.ViewObject, StringComparer.OrdinalIgnoreCase))
            Dim fallbackRanges As Dictionary(Of String, LayoutRect) = BuildSeedRanges(winner, downgradedViews, 1.0, profile)
            If ApplyExactRanges(app, downgradedViews, fallbackRanges) Then
                Dim validation As ValidationSummary = ValidateLayout(fallbackRanges, profile, reservedZones, emitWarnings:=False)
                If validation.IsValid Then
                    winner.StandardScale = winner.BaseStandardScale
                    winner.FinalRanges = fallbackRanges
                    winner.PromotionApplied = False
                    Log("[VIEWLAYOUT][POSTAPPLY][OK] mode=fallback_scale")
                    Return True
                End If
            End If

            fallbackRanges = TryFindCompactPlacement(winner, downgradedViews, profile, reservedZones, 1.0)
            If fallbackRanges IsNot Nothing AndAlso ApplyExactRanges(app, downgradedViews, fallbackRanges) Then
                Dim validation As ValidationSummary = ValidateLayout(fallbackRanges, profile, reservedZones, emitWarnings:=False)
                If validation.IsValid Then
                    winner.StandardScale = winner.BaseStandardScale
                    winner.FinalRanges = fallbackRanges
                    winner.PromotionApplied = False
                    Log("[VIEWLAYOUT][POSTAPPLY][OK] mode=fallback_scale_compact")
                    Return True
                End If
            End If
        End If

        Log("[VIEWLAYOUT][POSTAPPLY][FAIL]")
        Return False
    End Function

    Private Function ApplyExactRanges(app As Object,
                                      measuredViews As List(Of LayoutViewInfo),
                                      targetRanges As IDictionary(Of String, LayoutRect)) As Boolean
        For Each info In measuredViews
            If Not targetRanges.ContainsKey(info.Role) Then
                Continue For
            End If

            Dim targetRect As LayoutRect = targetRanges(info.Role)
            If Not MoveViewRangeCenterToPoint(app, info.ViewObject, info.Role, targetRect.CenterX, targetRect.CenterY) Then
                Return False
            End If
        Next

        Return True
    End Function

    Private Function ApplyScale(view As Object, role As String, targetScale As Double) As Boolean
        Log("[VIEWLAYOUT][SCALE][APPLY][TRY] role=" & role & " scale=" & FormatInvariant(targetScale))

        If TrySetProperty(view, "ScaleFactor", targetScale) Then
            Log("[VIEWLAYOUT][SCALE][APPLY][OK] property=ScaleFactor")
            Return True
        End If

        If TrySetProperty(view, "Scale", targetScale) Then
            Log("[VIEWLAYOUT][SCALE][APPLY][OK] property=Scale")
            Return True
        End If

        Return False
    End Function

    Private Function MoveViewRangeCenterToPoint(app As Object, view As Object, role As String, targetX As Double, targetY As Double) As Boolean
        Dim beforeRange As LayoutRect = ReadViewRange(view)
        If beforeRange Is Nothing Then Return False

        Log("[VIEWLAYOUT][CENTER][BEFORE] role=" & role & " range=(" & FormatInvariant(beforeRange.MinX) & "," & FormatInvariant(beforeRange.MinY) & ")-(" & FormatInvariant(beforeRange.MaxX) & "," & FormatInvariant(beforeRange.MaxY) & ")")

        Dim dx As Double = targetX - beforeRange.CenterX
        Dim dy As Double = targetY - beforeRange.CenterY
        Log("[VIEWLAYOUT][CENTER][MOVE] role=" & role & " dx=" & FormatInvariant(dx) & " dy=" & FormatInvariant(dy))

        Dim moved As Boolean = False
        If TryInvokeMethod(view, "SetOrigin", targetX, targetY) Then
            moved = True
        ElseIf TrySetProperty(view, "OriginX", targetX) AndAlso TrySetProperty(view, "OriginY", targetY) Then
            moved = True
        ElseIf TryInvokeMethod(view, "Move", dx, dy) Then
            moved = True
        End If

        If Not moved Then
            Warn("[VIEWLAYOUT][CENTER][MOVE][FAIL] role=" & role & " reason=move_failed")
            Return False
        End If

        TryDoIdle(app)
        ForceUpdateView(view)

        Dim afterRange As LayoutRect = ReadViewRange(view)
        If afterRange Is Nothing Then Return False
        Log("[VIEWLAYOUT][CENTER][AFTER] role=" & role & " range=(" & FormatInvariant(afterRange.MinX) & "," & FormatInvariant(afterRange.MinY) & ")-(" & FormatInvariant(afterRange.MaxX) & "," & FormatInvariant(afterRange.MaxY) & ")")
        Return True
    End Function

    Private Function TryRevertPromotionToBase(app As Object,
                                              viewsByRole As IDictionary(Of String, Object),
                                              measuredViews As List(Of LayoutViewInfo),
                                              winner As LayoutCandidate,
                                              profile As SheetLayoutProfile,
                                              reservedZones As List(Of ReservedZone),
                                              ByRef finalViews As List(Of LayoutViewInfo),
                                              ByRef finalValidation As ValidationSummary) As Boolean
        If winner Is Nothing OrElse winner.BaseStandardScale <= 0 Then
            Return False
        End If

        Log("[VIEWLAYOUT][PROMOTION][REVERT_TO_BASE] scale=" & FormatInvariant(winner.BaseStandardScale))

        For Each info In measuredViews
            If Not ApplyScale(info.ViewObject, info.Role, winner.BaseStandardScale) Then
                Log("[VIEWLAYOUT][PROMOTION][REVERT_VALIDATE][WARN] apply_scale_failed role=" & info.Role)
                Return False
            End If
            ForceUpdateView(info.ViewObject)
        Next

        Dim downgradedViews As List(Of LayoutViewInfo) = MeasureViews(viewsByRole)
        If downgradedViews.Count < 3 Then
            Log("[VIEWLAYOUT][PROMOTION][REVERT_VALIDATE][WARN] measured_views_missing")
            Return False
        End If

        Dim revertRanges As Dictionary(Of String, LayoutRect) = TryFindCompactPlacement(winner, downgradedViews, profile, reservedZones, 1.0)
        If revertRanges Is Nothing Then
            revertRanges = BuildSeedRanges(winner, downgradedViews, 1.0, profile)
        End If

        If Not ApplyExactRanges(app, downgradedViews, revertRanges) Then
            Log("[VIEWLAYOUT][PROMOTION][REVERT_VALIDATE][WARN] apply_ranges_failed")
            Return False
        End If

        finalViews = MeasureViews(viewsByRole)
        finalValidation = ValidateLayout(finalViews, profile, reservedZones, emitWarnings:=False)

        If finalValidation.IsValid Then
            winner.StandardScale = winner.BaseStandardScale
            winner.FinalRanges = revertRanges
            winner.PromotionApplied = False
            Log("[VIEWLAYOUT][PROMOTION][REVERT_VALIDATE][OK]")
            Return True
        End If

        Log("[VIEWLAYOUT][PROMOTION][REVERT_VALIDATE][WARN]")
        Return False
    End Function

    Private Function StoreLastKnownGood(layoutName As String,
                                        scale As Double,
                                        finalViews As List(Of LayoutViewInfo)) As LayoutSnapshot
        Dim snapshot As New LayoutSnapshot() With {
            .LayoutName = layoutName,
            .Scale = scale,
            .Ranges = finalViews.ToDictionary(Function(v) v.Role,
                                              Function(v) New LayoutRect(v.Range.MinX, v.Range.MinY, v.Range.MaxX, v.Range.MaxY),
                                              StringComparer.OrdinalIgnoreCase)
        }
        Log("[VIEWLAYOUT][LAST_GOOD][STORE] scale=" & FormatInvariant(scale) & " layout=" & layoutName)
        Return snapshot
    End Function

    Private Function TryApplyLayoutSnapshot(app As Object,
                                            viewsByRole As IDictionary(Of String, Object),
                                            snapshot As LayoutSnapshot,
                                            profile As SheetLayoutProfile,
                                            reservedZones As List(Of ReservedZone),
                                            ByRef finalViews As List(Of LayoutViewInfo),
                                            ByRef finalValidation As ValidationSummary) As Boolean
        If snapshot Is Nothing OrElse snapshot.Ranges Is Nothing OrElse snapshot.Ranges.Count = 0 Then
            Return False
        End If

        Log("[VIEWLAYOUT][LAST_GOOD][APPLY][TRY]")
        Dim measuredViews As List(Of LayoutViewInfo) = MeasureViews(viewsByRole)
        For Each info In measuredViews
            If Not ApplyScale(info.ViewObject, info.Role, snapshot.Scale) Then
                Return False
            End If
            ForceUpdateView(info.ViewObject)
        Next

        measuredViews = MeasureViews(viewsByRole)
        If Not ApplyExactRanges(app, measuredViews, snapshot.Ranges) Then
            Return False
        End If

        finalViews = MeasureViews(viewsByRole)
        finalValidation = ValidateLayout(finalViews, profile, reservedZones, emitWarnings:=False)
        If finalValidation.IsValid Then
            Log("[VIEWLAYOUT][LAST_GOOD][APPLY][OK]")
            Return True
        End If

        Log("[VIEWLAYOUT][LAST_GOOD][APPLY][WARN]")
        Return False
    End Function

    Private Function TryApplyFallbackSimple(app As Object,
                                            viewsByRole As IDictionary(Of String, Object),
                                            measuredViews As List(Of LayoutViewInfo),
                                            profile As SheetLayoutProfile,
                                            reservedZones As List(Of ReservedZone),
                                            evaluation As TemplateLayoutEvaluation,
                                            ByRef finalViews As List(Of LayoutViewInfo),
                                            ByRef finalValidation As ValidationSummary) As Boolean
        Log("[VIEWLAYOUT][FALLBACK_SIMPLE][ENTER]")

        Dim startScale As Double = If(evaluation IsNot Nothing AndAlso evaluation.BaseStandardScale > 0,
                                      evaluation.BaseStandardScale,
                                      If(evaluation IsNot Nothing AndAlso evaluation.StandardScale > 0, evaluation.StandardScale, 0.1))

        For Each scaleValue In GetScalesAtOrBelow(startScale)
            Log("[VIEWLAYOUT][FALLBACK_SIMPLE][SCALE] scale=" & FormatInvariant(scaleValue))

            Dim scaleApplied As Boolean = True
            For Each info In measuredViews
                If Not ApplyScale(info.ViewObject, info.Role, scaleValue) Then
                    scaleApplied = False
                    Exit For
                End If
                ForceUpdateView(info.ViewObject)
            Next

            If Not scaleApplied Then
                Continue For
            End If

            Dim scaledViews As List(Of LayoutViewInfo) = MeasureViews(viewsByRole)
            Dim fallbackRanges As Dictionary(Of String, LayoutRect) = FindFallbackSimpleRanges(scaledViews, profile, reservedZones, 1.0)
            If fallbackRanges Is Nothing Then
                Continue For
            End If

            If scaledViews.Count < 3 OrElse Not ApplyExactRanges(app, scaledViews, fallbackRanges) Then
                Continue For
            End If

            finalViews = MeasureViews(viewsByRole)
            finalValidation = ValidateLayout(finalViews, profile, reservedZones, emitWarnings:=False)

            If IsFallbackAcceptable(finalValidation) Then
                Log("[VIEWLAYOUT][FALLBACK_SIMPLE][PLACE] role=Base range=" & fallbackRanges("Base").ToLogString())
                Log("[VIEWLAYOUT][FALLBACK_SIMPLE][PLACE] role=Right range=" & fallbackRanges("Right").ToLogString())
                Log("[VIEWLAYOUT][FALLBACK_SIMPLE][PLACE] role=Below range=" & fallbackRanges("Below").ToLogString())
                Log("[VIEWLAYOUT][FALLBACK_SIMPLE][VALIDATE][" & If(finalValidation.IsValid, "OK", "WARN") & "]")
                Log("[VIEWLAYOUT][FALLBACK_SIMPLE][USED]")
                Return True
            End If
        Next

        Return False
    End Function

    Private Function FindFallbackSimpleRanges(views As List(Of LayoutViewInfo),
                                              profile As SheetLayoutProfile,
                                              reservedZones As List(Of ReservedZone),
                                              scale As Double) As Dictionary(Of String, LayoutRect)
        Dim baseView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Base", StringComparison.OrdinalIgnoreCase))
        Dim rightView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Right", StringComparison.OrdinalIgnoreCase))
        Dim belowView As LayoutViewInfo = views.FirstOrDefault(Function(v) String.Equals(v.Role, "Below", StringComparison.OrdinalIgnoreCase))

        If baseView Is Nothing OrElse rightView Is Nothing OrElse belowView Is Nothing Then
            Return Nothing
        End If

        Dim baseWidth As Double = baseView.Range.Width * scale
        Dim baseHeight As Double = baseView.Range.Height * scale
        Dim rightWidth As Double = rightView.Range.Width * scale
        Dim rightHeight As Double = rightView.Range.Height * scale
        Dim belowWidth As Double = belowView.Range.Width * scale
        Dim belowHeight As Double = belowView.Range.Height * scale
        Dim gapX As Double = ResolveCenterSpacingGap(CompactGap)
        Dim gapY As Double = ResolveCenterSpacingGap(CompactGap)

        Dim minBaseCenterX As Double = profile.SafeMinX + SearchPadding + Math.Max(baseWidth, belowWidth) / 2.0
        Dim maxBaseCenterX As Double = Math.Min(0.19, profile.SafeMaxX - SearchPadding - baseWidth / 2.0)
        Dim minBaseCenterY As Double = profile.SafeMinY + SearchPadding + belowHeight + gapY + baseHeight / 2.0
        Dim maxBaseCenterY As Double = profile.SafeMaxY - SearchPadding - baseHeight / 2.0

        If minBaseCenterX > maxBaseCenterX OrElse minBaseCenterY > maxBaseCenterY Then
            Return Nothing
        End If

        Dim preferredX As Double = Math.Min(maxBaseCenterX, Math.Max(minBaseCenterX, GetHorizontalFreeBandCenterX(profile)))
        Dim preferredY As Double = Math.Min(maxBaseCenterY, Math.Max(minBaseCenterY, 0.19))
        Dim xPositions As List(Of Double) = BuildSearchAxis(preferredX, minBaseCenterX, maxBaseCenterX, 10)
        Dim yPositions As List(Of Double) = BuildSearchAxis(preferredY, minBaseCenterY, maxBaseCenterY, 10)
        Dim bestRanges As Dictionary(Of String, LayoutRect) = Nothing
        Dim bestScore As Double = Double.MinValue

        For Each mode As Integer In {0, 1, 2}
            For Each baseCenterY In yPositions
                For Each baseCenterX In xPositions
                    Dim candidateRanges As Dictionary(Of String, LayoutRect) = BuildFallbackSimpleCandidateRanges(profile,
                                                                                                                   mode,
                                                                                                                   baseCenterX,
                                                                                                                   baseCenterY,
                                                                                                                   baseWidth,
                                                                                                                   baseHeight,
                                                                                                                   rightWidth,
                                                                                                                   rightHeight,
                                                                                                                   belowWidth,
                                                                                                                   belowHeight,
                                                                                                                   gapX,
                                                                                                                   gapY)
                    candidateRanges = CenterOrthographicGroupHorizontally(candidateRanges, profile)
                    Dim validation As ValidationSummary = ValidateLayout(candidateRanges, profile, reservedZones, emitWarnings:=False)
                    If Not IsFallbackAcceptable(validation) Then
                        Continue For
                    End If

                    Dim insideCount As Integer = validation.InsideFreeAreaByRole.Values.Where(Function(v) v).Count()
                    Dim groupMinX As Double = candidateRanges.Values.Min(Function(r) r.MinX)
                    Dim groupMaxX As Double = candidateRanges.Values.Max(Function(r) r.MaxX)
                    Dim groupMaxY As Double = candidateRanges.Values.Max(Function(r) r.MaxY)
                    Dim horizontalCenterDelta As Double = Math.Abs(((groupMinX + groupMaxX) / 2.0) - GetHorizontalFreeBandCenterX(profile))
                    Dim score As Double = (insideCount * 1000000.0) + (validation.VisibleArea * 10000.0) + groupMaxY - (horizontalCenterDelta * 10000.0)
                    If score > bestScore Then
                        bestScore = score
                        bestRanges = candidateRanges
                    End If
                Next
            Next
        Next

        Return bestRanges
    End Function

    Private Function BuildFallbackSimpleCandidateRanges(profile As SheetLayoutProfile,
                                                        mode As Integer,
                                                        baseCenterX As Double,
                                                        baseCenterY As Double,
                                                        baseWidth As Double,
                                                        baseHeight As Double,
                                                        rightWidth As Double,
                                                        rightHeight As Double,
                                                        belowWidth As Double,
                                                        belowHeight As Double,
                                                        gapX As Double,
                                                        gapY As Double) As Dictionary(Of String, LayoutRect)
        Dim result As New Dictionary(Of String, LayoutRect)(StringComparer.OrdinalIgnoreCase)
        result("Base") = LayoutRect.FromCenter(baseCenterX, baseCenterY, baseWidth, baseHeight)

        Select Case mode
            Case 0
                result("Right") = LayoutRect.FromCenter(baseCenterX + (baseWidth / 2.0) + gapX + (rightWidth / 2.0),
                                                        baseCenterY,
                                                        rightWidth,
                                                        rightHeight)
                result("Below") = LayoutRect.FromCenter(baseCenterX,
                                                        baseCenterY - (baseHeight / 2.0) - gapY - (belowHeight / 2.0),
                                                        belowWidth,
                                                        belowHeight)
            Case 1
                result("Right") = LayoutRect.FromCenter(baseCenterX,
                                                        baseCenterY - (baseHeight / 2.0) - gapY - (rightHeight / 2.0),
                                                        rightWidth,
                                                        rightHeight)
                result("Below") = LayoutRect.FromCenter(baseCenterX,
                                                        result("Right").MinY - gapY - (belowHeight / 2.0),
                                                        belowWidth,
                                                        belowHeight)
            Case Else
                result("Right") = LayoutRect.FromCenter(baseCenterX + (baseWidth / 2.0) + gapX + (rightWidth / 2.0),
                                                        baseCenterY,
                                                        rightWidth,
                                                        rightHeight)
                result("Below") = LayoutRect.FromCenter(result("Right").CenterX,
                                                        result("Right").CenterY - (rightHeight / 2.0) - gapY - (belowHeight / 2.0),
                                                        belowWidth,
                                                        belowHeight)
        End Select

        result("Right") = ClampRectToSafeArea(result("Right"), profile)
        result("Below") = ClampRectToSafeArea(result("Below"), profile)
        result("Base") = ClampRectToSafeArea(result("Base"), profile)

        Return result
    End Function

    Private Function ClampRectToSafeArea(rect As LayoutRect, profile As SheetLayoutProfile) As LayoutRect
        Dim width As Double = rect.Width
        Dim height As Double = rect.Height
        Dim centerX As Double = Clamp(rect.CenterX,
                                      profile.SafeMinX + width / 2.0,
                                      profile.SafeMaxX - width / 2.0)
        Dim centerY As Double = Clamp(rect.CenterY,
                                      profile.SafeMinY + height / 2.0,
                                      profile.SafeMaxY - height / 2.0)
        Return LayoutRect.FromCenter(centerX, centerY, width, height)
    End Function

    Private Function Clamp(value As Double, minValue As Double, maxValue As Double) As Double
        Return Math.Max(minValue, Math.Min(maxValue, value))
    End Function

    Private Function CenterOrthographicGroupHorizontally(source As IDictionary(Of String, LayoutRect),
                                                         profile As SheetLayoutProfile) As Dictionary(Of String, LayoutRect)
        Dim centered As Dictionary(Of String, LayoutRect) = CloneRanges(source)
        If centered.Count = 0 OrElse profile Is Nothing Then
            Return centered
        End If

        Dim groupMinX As Double = centered.Values.Min(Function(r) r.MinX)
        Dim groupMaxX As Double = centered.Values.Max(Function(r) r.MaxX)
        Dim targetCenterX As Double = GetHorizontalFreeBandCenterX(profile)
        Dim currentCenterX As Double = (groupMinX + groupMaxX) / 2.0
        Dim shiftX As Double = targetCenterX - currentCenterX
        Dim minShiftX As Double = GetHorizontalFreeBandMinX(profile) - groupMinX
        Dim maxShiftX As Double = GetHorizontalFreeBandMaxX(profile) - groupMaxX
        shiftX = Clamp(shiftX, minShiftX, maxShiftX)

        If Math.Abs(shiftX) <= 0.0000001 Then
            Return centered
        End If

        Log("[VIEWLAYOUT][HORIZONTAL_CENTER][TRY] currentCenterX=" & FormatInvariant(currentCenterX) &
            " targetCenterX=" & FormatInvariant(targetCenterX) &
            " shiftX=" & FormatInvariant(shiftX))

        For Each role In centered.Keys.ToList()
            Dim rect As LayoutRect = centered(role)
            centered(role) = New LayoutRect(rect.MinX + shiftX, rect.MinY, rect.MaxX + shiftX, rect.MaxY)
        Next

        Return centered
    End Function

    Private Function GetHorizontalFreeBandCenterX(profile As SheetLayoutProfile) As Double
        Return (GetHorizontalFreeBandMinX(profile) + GetHorizontalFreeBandMaxX(profile)) / 2.0
    End Function

    Private Function GetHorizontalFreeBandMinX(profile As SheetLayoutProfile) As Double
        Return profile.FreePolygon.First().X
    End Function

    Private Function GetHorizontalFreeBandMaxX(profile As SheetLayoutProfile) As Double
        Return profile.FreePolygon(3).X
    End Function

    Private Function GetScalesAtOrBelow(startScale As Double) As IEnumerable(Of Double)
        Return GetStandardScales().
            Where(Function(scaleValue) scaleValue <= startScale + 0.0000001).
            Distinct().
            ToArray()
    End Function

    Private Function IsFallbackAcceptable(validation As ValidationSummary) As Boolean
        If validation Is Nothing Then
            Return False
        End If

        Return validation.BorderClear AndAlso validation.ReservedZonesClear AndAlso validation.OverlapClear
    End Function

    Private Function ValidateLayout(finalViews As List(Of LayoutViewInfo),
                                    profile As SheetLayoutProfile,
                                    reservedZones As List(Of ReservedZone),
                                    Optional emitWarnings As Boolean = True) As ValidationSummary
        Dim finalRanges As New Dictionary(Of String, LayoutRect)(StringComparer.OrdinalIgnoreCase)
        For Each info In finalViews
            finalRanges(info.Role) = info.Range
        Next

        Return ValidateLayout(finalRanges, profile, reservedZones, emitWarnings:=emitWarnings)
    End Function

    Private Sub ApplyValidationToResult(result As ViewPlacementResult, validation As ValidationSummary)
        result.LayoutInsideFreeAreaMain = validation.InsideFreeAreaByRole.ContainsKey("Base") AndAlso validation.InsideFreeAreaByRole("Base")
        result.LayoutInsideFreeAreaRight = validation.InsideFreeAreaByRole.ContainsKey("Right") AndAlso validation.InsideFreeAreaByRole("Right")
        result.LayoutInsideFreeAreaBelow = validation.InsideFreeAreaByRole.ContainsKey("Below") AndAlso validation.InsideFreeAreaByRole("Below")
        result.LayoutBorderClear = validation.BorderClear
        result.LayoutReservedZonesClear = validation.ReservedZonesClear
        result.LayoutOverlapClear = validation.OverlapClear
        result.LayoutVisibleArea = validation.VisibleArea
    End Sub

    Private Function ValidateLayout(finalRanges As IDictionary(Of String, LayoutRect),
                                    profile As SheetLayoutProfile,
                                    reservedZones As List(Of ReservedZone),
                                    Optional emitWarnings As Boolean = True) As ValidationSummary
        Dim summary As New ValidationSummary()

        For Each kvp In finalRanges
            Log("[VIEWLAYOUT][BORDER][CHECK] role=" & kvp.Key)
            Dim borderOk As Boolean = IsRangeInsideBorder(kvp.Value, profile)
            summary.BorderByRole(kvp.Key) = borderOk
            If borderOk Then
                Log("[VIEWLAYOUT][BORDER][OK] role=" & kvp.Key)
            Else
                TraceValidationWarning(emitWarnings, "[VIEWLAYOUT][BORDER][FAIL] role=" & kvp.Key & " minX=" & FormatInvariant(kvp.Value.MinX) & " safeMinX=" & FormatInvariant(profile.SafeMinX))
            End If

            Dim inside As Boolean = IsRangeInsideFreeArea(kvp.Value, profile.FreePolygon, Tolerance)
            summary.InsideFreeAreaByRole(kvp.Key) = inside
            If inside Then
                Log("[VIEWLAYOUT][VALIDATE][FREE_AREA][OK] role=" & kvp.Key)
            Else
                TraceValidationWarning(emitWarnings, "[VIEWLAYOUT][FREE_AREA][FAIL] role=" & kvp.Key)
                TraceValidationWarning(emitWarnings, "[VIEWLAYOUT][VALIDATE][FREE_AREA][WARN] role=" & kvp.Key)
            End If
        Next

        summary.BorderClear = summary.BorderByRole.Values.All(Function(v) v)

        summary.ReservedZonesClear = True
        For Each kvp In finalRanges
            For Each zone In reservedZones
                If String.Equals(zone.ZoneName, "BORDER", StringComparison.OrdinalIgnoreCase) Then
                    Continue For
                End If

                If IntersectsReservedZone(kvp.Value, zone, Tolerance) Then
                    summary.ReservedZonesClear = False
                    TraceValidationWarning(emitWarnings, "[VIEWLAYOUT][VALIDATE][RESERVED][WARN] role=" & kvp.Key & " zone=" & zone.ZoneName)
                End If
            Next
        Next
        If summary.ReservedZonesClear Then
            Log("[VIEWLAYOUT][VALIDATE][RESERVED][OK]")
        End If

        summary.OverlapClear = ValidateNoOverlapBetweenViews(finalRanges, Tolerance)
        If summary.OverlapClear Then
            Log("[VIEWLAYOUT][VALIDATE][OVERLAP][OK]")
        Else
            TraceValidationWarning(emitWarnings, "[VIEWLAYOUT][VALIDATE][OVERLAP][WARN]")
        End If

        If finalRanges.ContainsKey("Base") AndAlso finalRanges.ContainsKey("Right") Then
            Log("[VIEWLAYOUT][ALIGN][RIGHT] deltaY=" & FormatInvariant(Math.Abs(finalRanges("Base").CenterY - finalRanges("Right").CenterY)))
        End If
        If finalRanges.ContainsKey("Base") AndAlso finalRanges.ContainsKey("Below") Then
            Log("[VIEWLAYOUT][ALIGN][BELOW] deltaX=" & FormatInvariant(Math.Abs(finalRanges("Base").CenterX - finalRanges("Below").CenterX)))
        End If

        summary.VisibleArea = finalRanges.Values.Sum(Function(r) r.Width * r.Height)
        summary.VisibleAreaRatio = ComputeVisibleAreaRatio(summary.VisibleArea, profile)
        summary.IsValid = summary.BorderClear AndAlso
                          summary.InsideFreeAreaByRole.Values.All(Function(v) v) AndAlso
                          summary.ReservedZonesClear AndAlso
                          summary.OverlapClear

        If Not summary.BorderClear Then
            summary.FailureReason = "border_outside"
        ElseIf Not summary.InsideFreeAreaByRole.Values.All(Function(v) v) Then
            summary.FailureReason = "outside_free_area"
        ElseIf Not summary.ReservedZonesClear Then
            summary.FailureReason = "reserved_zone_intersection"
        ElseIf Not summary.OverlapClear Then
            summary.FailureReason = "view_overlap"
        Else
            summary.FailureReason = "valid"
        End If

        Return summary
    End Function

    Private Sub TraceValidationWarning(emitWarnings As Boolean, message As String)
        If emitWarnings Then
            Warn(message)
        Else
            Log(message)
        End If
    End Sub

    Private Function ComputeVisibleAreaRatio(visibleArea As Double, profile As SheetLayoutProfile) As Double
        If profile Is Nothing OrElse profile.FreePolygon Is Nothing OrElse profile.FreePolygon.Count < 3 Then
            Return 0.0
        End If

        Dim freeArea As Double = Math.Abs(ComputePolygonArea(profile.FreePolygon))
        If freeArea <= 0.0000001 Then
            Return 0.0
        End If

        Return visibleArea / freeArea
    End Function

    Private Function ComputePolygonArea(polygon As List(Of SheetLayoutPoint)) As Double
        Dim area As Double = 0.0
        For i As Integer = 0 To polygon.Count - 1
            Dim j As Integer = (i + 1) Mod polygon.Count
            area += (polygon(i).X * polygon(j).Y) - (polygon(j).X * polygon(i).Y)
        Next
        Return area / 2.0
    End Function

    Private Function IsRangeInsideBorder(range As LayoutRect, profile As SheetLayoutProfile) As Boolean
        Return range.MinX >= profile.SafeMinX - Tolerance AndAlso
               range.MaxX <= profile.SafeMaxX + Tolerance AndAlso
               range.MinY >= profile.SafeMinY - Tolerance AndAlso
               range.MaxY <= profile.SafeMaxY + Tolerance
    End Function

    Private Function IsRangeInsideFreeArea(range As LayoutRect, freePolygon As List(Of SheetLayoutPoint), toleranceValue As Double) As Boolean
        Dim corners As SheetLayoutPoint() = {
            New SheetLayoutPoint(range.MinX + toleranceValue, range.MinY + toleranceValue),
            New SheetLayoutPoint(range.MinX + toleranceValue, range.MaxY - toleranceValue),
            New SheetLayoutPoint(range.MaxX - toleranceValue, range.MinY + toleranceValue),
            New SheetLayoutPoint(range.MaxX - toleranceValue, range.MaxY - toleranceValue)
        }

        Return corners.All(Function(point) IsPointInsidePolygon(point, freePolygon))
    End Function

    Private Function IntersectsReservedZone(range As LayoutRect, zone As ReservedZone, toleranceValue As Double) As Boolean
        Dim zoneRect As New LayoutRect(zone.MinX, zone.MinY, zone.MaxX, zone.MaxY)
        Return range.MinX < zoneRect.MaxX - toleranceValue AndAlso
               range.MaxX > zoneRect.MinX + toleranceValue AndAlso
               range.MinY < zoneRect.MaxY - toleranceValue AndAlso
               range.MaxY > zoneRect.MinY + toleranceValue
    End Function

    Private Function ValidateNoOverlapBetweenViews(finalRanges As IDictionary(Of String, LayoutRect), toleranceValue As Double) As Boolean
        Dim keys As List(Of String) = finalRanges.Keys.ToList()
        For i As Integer = 0 To keys.Count - 1
            For j As Integer = i + 1 To keys.Count - 1
                Dim a As LayoutRect = finalRanges(keys(i))
                Dim b As LayoutRect = finalRanges(keys(j))
                If a.MinX < b.MaxX - toleranceValue AndAlso
                   a.MaxX > b.MinX + toleranceValue AndAlso
                   a.MinY < b.MaxY - toleranceValue AndAlso
                   a.MaxY > b.MinY + toleranceValue Then
                    Return False
                End If
            Next
        Next
        Return True
    End Function

    Private Function IsPointInsidePolygon(point As SheetLayoutPoint, polygon As List(Of SheetLayoutPoint)) As Boolean
        Dim inside As Boolean = False
        Dim j As Integer = polygon.Count - 1
        For i As Integer = 0 To polygon.Count - 1
            If ((polygon(i).Y > point.Y) <> (polygon(j).Y > point.Y)) AndAlso
               (point.X < (polygon(j).X - polygon(i).X) * (point.Y - polygon(i).Y) / (polygon(j).Y - polygon(i).Y + 0.0000001) + polygon(i).X) Then
                inside = Not inside
            End If
            j = i
        Next
        Return inside
    End Function

    Private Function MeasureViews(viewsByRole As IDictionary(Of String, Object)) As List(Of LayoutViewInfo)
        Dim measured As New List(Of LayoutViewInfo)()

        For Each role In New String() {"Base", "Right", "Below"}
            If Not viewsByRole.ContainsKey(role) OrElse viewsByRole(role) Is Nothing Then Continue For

            Dim view As Object = viewsByRole(role)
            Dim range As LayoutRect = ReadViewRange(view)
            If range Is Nothing Then Continue For

            measured.Add(New LayoutViewInfo With {
                .Role = role,
                .ViewObject = view,
                .ViewName = SafeGetString(view, "Name"),
                .Range = range,
                .Scale = ReadNumeric(view, "ScaleFactor", ReadNumeric(view, "Scale", 1.0))
            })
        Next

        Return measured
    End Function

    Private Function ReadViewRange(view As Object) As LayoutRect
        Dim x1 As Double = 0.0
        Dim y1 As Double = 0.0
        Dim x2 As Double = 0.0
        Dim y2 As Double = 0.0

        Try
            view.Range(x1, y1, x2, y2)
            Return New LayoutRect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2))
        Catch
        End Try

        Try
            CallByName(view, "Range", CallType.Method, x1, y1, x2, y2)
            Return New LayoutRect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2))
        Catch
            Return Nothing
        End Try
    End Function

    Private Sub UpdatePlacedViews(result As ViewPlacementResult, finalViews As List(Of LayoutViewInfo))
        For Each info In finalViews
            Dim placed As PlacedViewInfo = result.PlacedViews.FirstOrDefault(Function(p) String.Equals(p.ViewRole, info.Role, StringComparison.OrdinalIgnoreCase))
            If placed Is Nothing Then Continue For

            placed.Scale = info.Scale
            placed.RangeMinX = info.Range.MinX
            placed.RangeMinY = info.Range.MinY
            placed.RangeMaxX = info.Range.MaxX
            placed.RangeMaxY = info.Range.MaxY
            placed.Width = info.Range.Width
            placed.Height = info.Range.Height
            placed.X = info.Range.CenterX
            placed.Y = info.Range.CenterY
        Next
    End Sub

    Private Function GetModelType(modelPath As String) As String
        Select Case Path.GetExtension(modelPath).ToLowerInvariant()
            Case ".psm"
                Return "PSM"
            Case ".par"
                Return "PAR"
            Case ".asm"
                Return "ASM"
            Case Else
                Return "UNKNOWN"
        End Select
    End Function

    Private Function TrySetProperty(target As Object, propertyName As String, value As Object) As Boolean
        Try
            CallByName(target, propertyName, CallType.Let, value)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function TryInvokeMethod(target As Object, methodName As String, ParamArray args() As Object) As Boolean
        Try
            CallByName(target, methodName, CallType.Method, args)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function ReadNumeric(target As Object, propertyName As String, fallback As Double) As Double
        Try
            Return Convert.ToDouble(CallByName(target, propertyName, CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return fallback
        End Try
    End Function

    Private Function SafeGetString(target As Object, propertyName As String) As String
        Try
            Return Convert.ToString(CallByName(target, propertyName, CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Sub ForceUpdateView(view As Object)
        Try
            CallByName(view, "ForceUpdate", CallType.Method)
        Catch
            Try
                CallByName(view, "Update", CallType.Method)
            Catch
            End Try
        End Try
    End Sub

    Private Sub TryDoIdle(app As Object)
        Try
            CallByName(app, "DoIdle", CallType.Method)
        Catch
        End Try
    End Sub

    Private Function FormatInvariant(value As Double) As String
        Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Sub Log(message As String)
        _logger.Log(message)
    End Sub

    Private Sub Warn(message As String)
        _logger.Warn(message)
    End Sub

    Private Class LayoutRect
        Public Sub New(minX As Double, minY As Double, maxX As Double, maxY As Double)
            Me.MinX = minX
            Me.MinY = minY
            Me.MaxX = maxX
            Me.MaxY = maxY
        End Sub

        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double

        Public ReadOnly Property Width As Double
            Get
                Return Math.Abs(MaxX - MinX)
            End Get
        End Property

        Public ReadOnly Property Height As Double
            Get
                Return Math.Abs(MaxY - MinY)
            End Get
        End Property

        Public ReadOnly Property CenterX As Double
            Get
                Return (MinX + MaxX) / 2.0
            End Get
        End Property

        Public ReadOnly Property CenterY As Double
            Get
                Return (MinY + MaxY) / 2.0
            End Get
        End Property

        Public Shared Function FromCenter(centerX As Double, centerY As Double, width As Double, height As Double) As LayoutRect
            Dim halfWidth As Double = width / 2.0
            Dim halfHeight As Double = height / 2.0
            Return New LayoutRect(centerX - halfWidth, centerY - halfHeight, centerX + halfWidth, centerY + halfHeight)
        End Function

        Public Function ToLogString() As String
            Return "range=(" & MinX.ToString("0.######", CultureInfo.InvariantCulture) &
                   "," & MinY.ToString("0.######", CultureInfo.InvariantCulture) &
                   ")-(" & MaxX.ToString("0.######", CultureInfo.InvariantCulture) &
                   "," & MaxY.ToString("0.######", CultureInfo.InvariantCulture) & ")"
        End Function
    End Class

    Private Class LayoutViewInfo
        Public Property Role As String
        Public Property ViewName As String
        Public Property ViewObject As Object
        Public Property Range As LayoutRect
        Public Property Scale As Double
    End Class

    Private Class LayoutCandidate
        Public Sub New(name As String, reason As String, slots As Dictionary(Of String, LayoutRect))
            Me.Name = name
            Me.Reason = reason
            Me.Slots = slots
            Me.FinalRanges = New Dictionary(Of String, LayoutRect)(StringComparer.OrdinalIgnoreCase)
        End Sub

        Public Property Name As String
        Public Property Reason As String
        Public Property Slots As Dictionary(Of String, LayoutRect)
        Public Property RawScale As Double
        Public Property StandardScale As Double
        Public Property BaseStandardScale As Double
        Public Property PromotionApplied As Boolean
        Public Property VisibleArea As Double
        Public Property VisibleAreaRatio As Double
        Public Property Score As Double
        Public Property IsValid As Boolean
        Public Property FinalRanges As Dictionary(Of String, LayoutRect)
    End Class

    Private Class ValidationSummary
        Public Sub New()
            InsideFreeAreaByRole = New Dictionary(Of String, Boolean)(StringComparer.OrdinalIgnoreCase)
            BorderByRole = New Dictionary(Of String, Boolean)(StringComparer.OrdinalIgnoreCase)
        End Sub

        Public Property InsideFreeAreaByRole As Dictionary(Of String, Boolean)
        Public Property BorderByRole As Dictionary(Of String, Boolean)
        Public Property BorderClear As Boolean
        Public Property ReservedZonesClear As Boolean
        Public Property OverlapClear As Boolean
        Public Property VisibleArea As Double
        Public Property VisibleAreaRatio As Double
        Public Property FailureReason As String
        Public Property IsValid As Boolean
    End Class

    Private Class LayoutSnapshot
        Public Property LayoutName As String
        Public Property Scale As Double
        Public Property Ranges As Dictionary(Of String, LayoutRect)
    End Class
End Class

Public Class SheetLayoutProfile
    Public Property FormatName As String
    Public Property TemplatePath As String
    Public Property SheetWidth As Double
    Public Property SheetHeight As Double
    Public Property SafeMargin As Double
    Public Property FormatPriority As Integer
    Public Property FreePolygon As List(Of SheetLayoutPoint)

    Public ReadOnly Property SafeMinX As Double
        Get
            Return SafeMargin
        End Get
    End Property

    Public ReadOnly Property SafeMinY As Double
        Get
            Return SafeMargin
        End Get
    End Property

    Public ReadOnly Property SafeMaxX As Double
        Get
            Return SheetWidth - SafeMargin
        End Get
    End Property

    Public ReadOnly Property SafeMaxY As Double
        Get
            Return SheetHeight - SafeMargin
        End Get
    End Property

    Public Shared Function CreateA3() As SheetLayoutProfile
        Return New SheetLayoutProfile() With {
            .FormatName = "A3",
            .TemplatePath = AppDefaults.DefaultA3Template,
            .SheetWidth = 0.42,
            .SheetHeight = 0.297,
            .SafeMargin = 0.005,
            .FormatPriority = 1,
            .FreePolygon = New List(Of SheetLayoutPoint) From {
                New SheetLayoutPoint(0.01, 0.01),
                New SheetLayoutPoint(0.2198, 0.01),
                New SheetLayoutPoint(0.2198, 0.04),
                New SheetLayoutPoint(0.4098, 0.04),
                New SheetLayoutPoint(0.4098, 0.2762),
                New SheetLayoutPoint(0.01, 0.2762)
            }
        }
    End Function

    Public Shared Function CreateA2() As SheetLayoutProfile
        Return New SheetLayoutProfile() With {
            .FormatName = "A2",
            .TemplatePath = AppDefaults.DefaultA2Template,
            .SheetWidth = 0.594,
            .SheetHeight = 0.42,
            .SafeMargin = 0.005,
            .FormatPriority = 2,
            .FreePolygon = New List(Of SheetLayoutPoint) From {
                New SheetLayoutPoint(0.01, 0.01),
                New SheetLayoutPoint(0.2198, 0.01),
                New SheetLayoutPoint(0.2198, 0.04),
                New SheetLayoutPoint(0.584, 0.04),
                New SheetLayoutPoint(0.584, 0.399),
                New SheetLayoutPoint(0.01, 0.399)
            }
        }
    End Function

    Public Shared Function CreateA1() As SheetLayoutProfile
        Return New SheetLayoutProfile() With {
            .FormatName = "A1",
            .TemplatePath = AppDefaults.DefaultA1Template,
            .SheetWidth = 0.841,
            .SheetHeight = 0.594,
            .SafeMargin = 0.005,
            .FormatPriority = 3,
            .FreePolygon = New List(Of SheetLayoutPoint) From {
                New SheetLayoutPoint(0.01, 0.01),
                New SheetLayoutPoint(0.2198, 0.01),
                New SheetLayoutPoint(0.2198, 0.04),
                New SheetLayoutPoint(0.831, 0.04),
                New SheetLayoutPoint(0.831, 0.573),
                New SheetLayoutPoint(0.01, 0.573)
            }
        }
    End Function
End Class

Public Class SheetLayoutPoint
    Public Sub New(x As Double, y As Double)
        Me.X = x
        Me.Y = y
    End Sub

    Public Property X As Double
    Public Property Y As Double
End Class

Public Class TemplateLayoutEvaluation
    Public Property Profile As SheetLayoutProfile
    Public Property IsValid As Boolean
    Public Property RawScale As Double
    Public Property StandardScale As Double
    Public Property BaseStandardScale As Double
    Public Property PromotionApplied As Boolean
    Public Property VisibleArea As Double
    Public Property Reason As String
    Public Property SelectionReason As String
    Public Property BestCandidate As Object
End Class
