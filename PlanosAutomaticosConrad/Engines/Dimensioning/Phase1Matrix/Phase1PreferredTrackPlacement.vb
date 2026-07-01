Option Strict Off

Imports System
Imports System.Globalization
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Colocación mínima: solo TrackDistance + alineación de proyección (sin relocate ni barrido).
  ''' Valores calibrados con DFT manual bandeja.
  ''' </summary>
  Public NotInheritable Class Phase1PreferredTrackPlacement
    Private Const TotalHorizontalTrackMeters As Double = 0.0666R
    Private Const TotalVerticalTrackMeters As Double = 0.026R
    Private Const ChainTrackMeters As Double = 0.011R
    Private Const LaneStackStepMeters As Double = 0.003R

    Private Sub New()
    End Sub

    Public Shared Sub ApplyForRule(dimObj As Object,
                                   view As SdkDimensionViewInfo,
                                   ruleId As Phase1MatrixRuleId,
                                   stackLane As Integer,
                                   segmentLabel As String,
                                   attempt As Phase1DimensionAttempt,
                                   logger As AppLogger,
                                   Optional placementRole As Phase1ViewPlacementRole = Phase1ViewPlacementRole.PlateFace)
      If Phase1PlacementPreferences.UseExteriorLanePlacement Then Return
      If dimObj Is Nothing OrElse view Is Nothing Then Return

      If attempt IsNot Nothing Then
        Phase1DimensionTrackEngancheLogger.LogEnganche(dimObj, attempt, "RAW", logger)
      End If

      Dim isHorizontal As Boolean
      Dim side As DimensionPlacementSide
      Dim magnitude As Double

      Select Case ruleId
        Case Phase1MatrixRuleId.TotalHorizontalSpanX
          isHorizontal = True
          side = Phase1ViewPlacementProfile.PreferredHorizontalSide(placementRole)
          magnitude = TotalHorizontalTrackMeters + (Math.Max(stackLane, 0) * LaneStackStepMeters)

        Case Phase1MatrixRuleId.TotalVerticalSpanY
          isHorizontal = False
          side = Phase1ViewPlacementProfile.PreferredVerticalSide(placementRole)
          magnitude = TotalVerticalTrackMeters + (Math.Max(stackLane, 0) * LaneStackStepMeters)

        Case Phase1MatrixRuleId.HoleChainHorizontal
          isHorizontal = True
          side = ResolveChainHorizontalSide(segmentLabel, placementRole)
          magnitude = ChainTrackMeters + (Math.Max(stackLane, 0) * LaneStackStepMeters)

        Case Phase1MatrixRuleId.HoleChainVertical
          isHorizontal = False
          side = ResolveChainVerticalSide(segmentLabel, placementRole)
          magnitude = ChainTrackMeters + (Math.Max(stackLane, 0) * LaneStackStepMeters)

        Case Phase1MatrixRuleId.SheetThickness
          If String.Equals(segmentLabel, "THICKNESS_H", StringComparison.OrdinalIgnoreCase) Then
            isHorizontal = True
            side = DimensionPlacementSide.Top
          Else
            isHorizontal = False
            side = DimensionPlacementSide.Left
          End If
          magnitude = ChainTrackMeters

        Case Else
          Return
      End Select

      If TryApplyTrackOnSide(dimObj, view, isHorizontal, side, magnitude, view.ViewName, logger) AndAlso attempt IsNot Nothing Then
        Phase1DimensionTrackEngancheLogger.LogEnganche(dimObj, attempt, "PLACED", logger)
      End If
    End Sub

    Private Shared Function ResolveChainHorizontalSide(segmentLabel As String,
                                                       placementRole As Phase1ViewPlacementRole) As DimensionPlacementSide
      If Not String.IsNullOrWhiteSpace(segmentLabel) AndAlso
         (segmentLabel.IndexOf("CHAIN_H_BOT", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
          segmentLabel.IndexOf("inferior", StringComparison.OrdinalIgnoreCase) >= 0) Then
        Return DimensionPlacementSide.Bottom
      End If
      Return Phase1ViewPlacementProfile.PreferredHorizontalSide(placementRole)
    End Function

    Private Shared Function ResolveChainVerticalSide(segmentLabel As String,
                                                     placementRole As Phase1ViewPlacementRole) As DimensionPlacementSide
      If Not String.IsNullOrWhiteSpace(segmentLabel) AndAlso
         (segmentLabel.IndexOf("CHAIN_V_R", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
          segmentLabel.IndexOf("derecha", StringComparison.OrdinalIgnoreCase) >= 0) Then
        Return DimensionPlacementSide.Right
      End If
      Return Phase1ViewPlacementProfile.PreferredVerticalSide(placementRole)
    End Function

    Private Shared Function TryApplyTrackOnSide(dimObj As Object,
                                                view As SdkDimensionViewInfo,
                                                isHorizontal As Boolean,
                                                side As DimensionPlacementSide,
                                                magnitudeMeters As Double,
                                                viewName As String,
                                                logger As AppLogger) As Boolean
      If dimObj Is Nothing Then Return False
      Dim mag = Math.Max(Math.Abs(magnitudeMeters), 0.008R)
      AlignProjectionToSide(dimObj, isHorizontal, side, logger)

      Dim candidates As Double() = {mag, -mag}
      For flip As Integer = 0 To 1
        If flip = 1 AndAlso Not TryToggleProjectionLineDirection(dimObj) Then Continue For
        AlignProjectionToSide(dimObj, isHorizontal, side, logger)

        For Each targetTrack In candidates
          Dim writeResult = Phase1DimensionPlacementAudit.TryWriteTrackDistance(
              dimObj, targetTrack, "PREFERRED_TRACK", If(isHorizontal, "H", "V") & "_" & side.ToString(),
              viewName, logger)
          If Not writeResult.WriteOk Then Continue For
          If IsProjectionOnPreferredSide(dimObj, isHorizontal, side) Then
            logger?.Log("[PHASE1][PREFERRED_TRACK][OK] view=" & viewName &
                        " axis=" & If(isHorizontal, "H", "V") &
                        " side=" & side.ToString() &
                        " track=" & Fmt(targetTrack) &
                        " angle=" & Fmt(ReadProjectionLineAngle1(dimObj)))
            Return True
          End If
        Next
      Next

      logger?.Warn("[PHASE1][PREFERRED_TRACK][PARTIAL] view=" & viewName &
                   " axis=" & If(isHorizontal, "H", "V") &
                   " side=" & side.ToString() &
                   " track=" & Fmt(DimensionPlacementService.TryReadTrackDistance(dimObj)))
      Return False
    End Function

    Private Shared Sub AlignProjectionToSide(dimObj As Object,
                                             isHorizontal As Boolean,
                                             side As DimensionPlacementSide,
                                             logger As AppLogger)
      If dimObj Is Nothing Then Return
      If IsProjectionOnPreferredSide(dimObj, isHorizontal, side) Then Return

      For attempt As Integer = 0 To 1
        If TryToggleProjectionLineDirection(dimObj) Then
          SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
          If IsProjectionOnPreferredSide(dimObj, isHorizontal, side) Then
            logger?.Log("[PHASE1][PREFERRED_PROJ][OK] axis=" & If(isHorizontal, "H", "V") &
                        " side=" & side.ToString() &
                        " angle=" & Fmt(ReadProjectionLineAngle1(dimObj)))
            Return
          End If
        End If
      Next
    End Sub

    Private Shared Function IsProjectionOnPreferredSide(dimObj As Object,
                                                        isHorizontal As Boolean,
                                                        side As DimensionPlacementSide) As Boolean
      Dim angle = ReadProjectionLineAngle1(dimObj)
      If Double.IsNaN(angle) Then Return True
      Return IsAngleNear(angle, PreferredProjectionAngle(side, isHorizontal), 0.45R)
    End Function

    Private Shared Function PreferredProjectionAngle(side As DimensionPlacementSide, isHorizontal As Boolean) As Double
      If isHorizontal Then
        If side = DimensionPlacementSide.Top Then Return Math.PI / 2.0R
        Return 3.0R * Math.PI / 2.0R
      End If
      If side = DimensionPlacementSide.Left Then Return Math.PI
      Return 0.0R
    End Function

    Private Shared Function ReadProjectionLineAngle1(dimObj As Object) As Double
      If dimObj Is Nothing Then Return Double.NaN
      Try
        Return Convert.ToDouble(CallByName(dimObj, "ProjectionLineAngle1", CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return Double.NaN
      End Try
    End Function

    Private Shared Function IsAngleNear(angle As Double, target As Double, tolerance As Double) As Boolean
      angle = NormalizeAngle(angle)
      target = NormalizeAngle(target)
      Dim delta = Math.Abs(angle - target)
      If delta > Math.PI Then delta = (2.0R * Math.PI) - delta
      Return delta <= tolerance
    End Function

    Private Shared Function NormalizeAngle(angle As Double) As Double
      While angle < 0.0R
        angle += 2.0R * Math.PI
      End While
      While angle >= 2.0R * Math.PI
        angle -= 2.0R * Math.PI
      End While
      Return angle
    End Function

    Private Shared Function TryToggleProjectionLineDirection(dimObj As Object) As Boolean
      If dimObj Is Nothing Then Return False
      Try
        Dim current = Convert.ToBoolean(CallByName(dimObj, "ProjectionLineDirection", CallType.Get), CultureInfo.InvariantCulture)
        CallByName(dimObj, "ProjectionLineDirection", CallType.Let, Not current)
        Return True
      Catch
        Return False
      End Try
    End Function

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return "NaN"
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
