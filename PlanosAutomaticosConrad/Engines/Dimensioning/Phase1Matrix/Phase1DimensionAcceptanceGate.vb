Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports SolidEdgeFrameworkSupport
Imports Dimension = SolidEdgeFrameworkSupport.Dimension

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Gate de aceptacion Matriz Fase 1: rechazo RAW, validacion post-creacion, zonas protegidas.
  ''' El color azul se aplica en lote al final del proceso (ApplyBlueColorBatch).
  ''' </summary>
  Public NotInheritable Class Phase1DimensionAcceptanceGate
    Public Const FinalDimensionColor As Integer = 16711680 ' RGB(0,0,255)
    Public Const ValueToleranceRatio As Double = Phase1DimensionValueHelper.RelativeToleranceRatio
    Public Const AxisConfusionRatio As Double = 0.01R

    Private Sub New()
    End Sub

    Public Shared Function BuildProtectedZones(sheet As Object,
                                               viewInfos As IEnumerable(Of DrawingViewGeometryInfo),
                                               logger As AppLogger) As List(Of DimensionPlacementService.RectangleZoneInfo)
      Dim zones As New List(Of DimensionPlacementService.RectangleZoneInfo)()
      Dim sheetMinX As Double = 0R, sheetMinY As Double = 0R, sheetMaxX As Double = 0R, sheetMaxY As Double = 0R
      If TryReadSheetRange(sheet, sheetMinX, sheetMinY, sheetMaxX, sheetMaxY) Then
        Dim width = sheetMaxX - sheetMinX
        Dim height = sheetMaxY - sheetMinY
        zones.Add(New DimensionPlacementService.RectangleZoneInfo With {
          .Name = "TITLEBLOCK",
          .MinX = sheetMinX + width * 0.70R,
          .MinY = sheetMinY,
          .MaxX = sheetMaxX,
          .MaxY = sheetMinY + height * 0.20R,
          .IsProtectedForDimensions = True
        })
        zones.Add(New DimensionPlacementService.RectangleZoneInfo With {
          .Name = "REVISION",
          .MinX = sheetMinX + width * 0.55R,
          .MinY = sheetMinY,
          .MaxX = sheetMinX + width * 0.90R,
          .MaxY = sheetMinY + height * 0.08R,
          .IsProtectedForDimensions = True
        })
        zones.Add(New DimensionPlacementService.RectangleZoneInfo With {
          .Name = "FORMAT_MARGIN",
          .MinX = sheetMinX,
          .MinY = sheetMinY,
          .MaxX = sheetMinX + width * 0.04R,
          .MaxY = sheetMaxY,
          .IsProtectedForDimensions = True
        })
        zones.Add(New DimensionPlacementService.RectangleZoneInfo With {
          .Name = "FORMAT_MARGIN_RIGHT",
          .MinX = sheetMaxX - width * 0.04R,
          .MinY = sheetMinY,
          .MaxX = sheetMaxX,
          .MaxY = sheetMaxY,
          .IsProtectedForDimensions = True
        })
        logger?.Log("[PHASE1][ZONE] titleblock+revision+format registradas")
      End If

      If viewInfos IsNot Nothing Then
        For Each viewInfo In viewInfos
          If viewInfo Is Nothing Then Continue For
          zones.Add(New DimensionPlacementService.RectangleZoneInfo With {
            .Name = "VIEW_" & viewInfo.ViewName,
            .MinX = viewInfo.MinX,
            .MinY = viewInfo.MinY,
            .MaxX = viewInfo.MaxX,
            .MaxY = viewInfo.MaxY,
            .IsProtectedForDimensions = False
          })
        Next
      End If

      Return zones
    End Function

    Public Shared Function EvaluateAndFinalize(dimObj As Dimension,
                                               view As SdkDimensionViewInfo,
                                               attempt As Phase1DimensionAttempt,
                                               protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                               logger As AppLogger,
                                               Optional acceptedDimensions As IList(Of Dimension) = Nothing,
                                               Optional allViews As IList(Of SdkDimensionViewInfo) = Nothing,
                                               Optional principalViewName As String = Nothing,
                                               Optional viewContexts As IList(Of Phase1ViewContext) = Nothing) As Boolean
      If dimObj Is Nothing OrElse view Is Nothing OrElse attempt Is Nothing Then
        If attempt IsNot Nothing Then
          attempt.RejectReason = "DIM_NULL"
          attempt.RemovedByFilter = Phase1DimensionFilterCatalog.GetFilterLabel("DIM_NULL")
        End If
        Return False
      End If

      attempt.Created = True
      attempt.CreatedValue = ReadDimensionValue(dimObj)
      attempt.ProximityMode = "Sheet"

      Dim trial As New SdkDimensionTrialRecord()
      SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
      SdkDrawingViewCoordinateTransform.EvaluateCreatedDimensionRange(dimObj, view, trial)
      Phase1DimensionTrackEngancheLogger.LogEnganche(dimObj, attempt, "CREATE", logger)
      Phase1DimensionPlacementAudit.LogSnapshot("POST_CREATE", attempt.RuleName, attempt.ViewName, dimObj, logger)

      Dim state = DimensionPlacementService.DiagnoseCreatedDimensionState(dimObj)
      attempt.Connected = (state = DimensionCreationState.Connected)
      attempt.Visible = DimensionPlacementService.TryReadDimensionRange(dimObj)
      attempt.SheetSafe = trial.DimRangeSheetSafe
      attempt.PlacementStatus = "Ok"

      If trial.DimRangeRawSafe AndAlso Not trial.DimRangeSheetSafe Then
        attempt.Notes = If(attempt.Notes, "") & " dimRangeCoord=raw_not_sheet"
        attempt.PlacementStatus = "Suspect"
      End If
      If trial.DimRangeDegenerate Then
        attempt.Notes = If(attempt.Notes, "") & " dimRangeDegenerate=True"
        attempt.PlacementStatus = "Suspect"
      End If

      Dim isTotalRule = attempt.RuleId = Phase1MatrixRuleId.TotalHorizontalSpanX OrElse
                        attempt.RuleId = Phase1MatrixRuleId.TotalVerticalSpanY
      Dim isChainRule = attempt.RuleId = Phase1MatrixRuleId.HoleChainHorizontal OrElse
                        attempt.RuleId = Phase1MatrixRuleId.HoleChainVertical

      Dim viewCtx = Phase1DimensionViewPolicy.TryGetContext(viewContexts, view)
      Dim placementRole = Phase1ViewPlacementProfile.ResolveRole(viewCtx, viewContexts)

      If trial.DimRangeRawSafe AndAlso Not trial.DimRangeSheetSafe Then
        attempt.Notes = If(attempt.Notes, "") & " dimRangeCoord=raw_not_sheet"
        attempt.PlacementStatus = "Suspect"
        Return RejectAndDelete(dimObj, attempt, "REJECT_RAW_NOT_SHEET", logger)
      End If

      ' Cotas no-total ni cadena: rechazo temprano por senal insegura (zona protegida, etc.).
      If Not isTotalRule AndAlso Not isChainRule AndAlso
         IsUnsafeSignal(attempt.ProximityMode, attempt.PlacementStatus, attempt.SheetSafe, attempt.Notes) Then
        Return RejectAndDelete(dimObj, attempt, "REJECT_UNSAFE", logger, "placement=" & If(attempt.PlacementStatus, ""))
      End If

      If Not attempt.Connected OrElse Not attempt.Visible OrElse trial.DimRangeDegenerate Then
        Return RejectAndDelete(dimObj, attempt, "REJECT_POST_VALIDATION", logger,
                               "connected=" & attempt.Connected.ToString() &
                               " visible=" & attempt.Visible.ToString() &
                               " degenerate=" & trial.DimRangeDegenerate.ToString())
      End If

      If IntersectsProtectedZone(trial.DimRangeMinX, trial.DimRangeMinY, trial.DimRangeMaxX, trial.DimRangeMaxY, protectedZones) Then
        Return RejectAndDelete(dimObj, attempt, "REJECT_PROTECTED_ZONE", logger)
      End If

      If Phase1PlacementPreferences.RemoveBelowPieceHorizontalDimensions AndAlso
         Phase1ViewPlacementProfile.ShouldApplyBelowPieceFilter(placementRole) AndAlso
         (attempt.RuleId = Phase1MatrixRuleId.TotalHorizontalSpanX OrElse
          attempt.RuleId = Phase1MatrixRuleId.HoleChainHorizontal) AndAlso
         Phase1TotalPlacementHelper.IsHorizontalDimensionBelowPiece(
             trial.DimRangeMinX, trial.DimRangeMinY, trial.DimRangeMaxX, trial.DimRangeMaxY, view, dimObj) Then
        Return RejectAndDelete(dimObj, attempt, "REJECT_BELOW_PIECE", logger,
                               "dimLineY below pieceMinY")
      End If

      If Phase1PlacementPreferences.RemoveRightOfPieceVerticalDimensions AndAlso
         Phase1ViewPlacementProfile.ShouldApplyRightOfPieceFilter(placementRole) AndAlso
         (attempt.RuleId = Phase1MatrixRuleId.TotalVerticalSpanY OrElse
          attempt.RuleId = Phase1MatrixRuleId.HoleChainVertical) AndAlso
         Phase1TotalPlacementHelper.IsVerticalDimensionRightOfPiece(
             trial.DimRangeMinX, trial.DimRangeMinY, trial.DimRangeMaxX, trial.DimRangeMaxY, view, dimObj) Then
        Return RejectAndDelete(dimObj, attempt, "REJECT_RIGHT_OF_PIECE", logger,
                               "dimLineX right of pieceMaxX")
      End If

      If Phase1PlacementPreferences.RemoveInsidePieceVerticalDimensions AndAlso
         Phase1ViewPlacementProfile.ShouldApplyInsideVerticalFilter(placementRole) AndAlso
         (attempt.RuleId = Phase1MatrixRuleId.TotalVerticalSpanY OrElse
          attempt.RuleId = Phase1MatrixRuleId.HoleChainVertical) AndAlso
         Phase1TotalPlacementHelper.IsVerticalDimensionInsidePiece(
             trial.DimRangeMinX, trial.DimRangeMinY, trial.DimRangeMaxX, trial.DimRangeMaxY, view, dimObj) Then
        Return RejectAndDelete(dimObj, attempt, "REJECT_INSIDE_PIECE", logger,
                               "dimLineX inside piece envelope")
      End If

      If Not Double.IsNaN(attempt.ExpectedModelValue) Then
        Dim valueOk As Boolean
        If attempt.RuleId = Phase1MatrixRuleId.BasicRadius Then
          valueOk = Phase1DimensionValueHelper.ValueMatchesRadius(
            attempt.CreatedValue,
            attempt.ExpectedModelValue,
            attempt.ExpectedSheetValue,
            If(view Is Nothing, Double.NaN, view.ScaleFactor))
        Else
          valueOk = Phase1DimensionValueHelper.ValueMatchesModel(
            attempt.CreatedValue,
            attempt.ExpectedModelValue,
            attempt.ExpectedSheetValue,
            If(view Is Nothing, Double.NaN, view.ScaleFactor))
        End If

        If Not valueOk Then
          If attempt.RuleId = Phase1MatrixRuleId.BasicRadius AndAlso
             Not Double.IsNaN(attempt.ExpectedModelValue) AndAlso
             Phase1DimensionValueHelper.ValuesCloseModel(attempt.CreatedValue, attempt.ExpectedModelValue * 2.0R, useSmallTolerance:=True) Then
            attempt.Notes = If(attempt.Notes, "") & " AddRadius devolvio diametro (2x); aceptado como radio"
            valueOk = True
          ElseIf attempt.RuleId = Phase1MatrixRuleId.TotalVerticalSpanY AndAlso
             Not Double.IsNaN(attempt.HorizontalSpan) AndAlso
             Phase1DimensionValueHelper.ValuesCloseModel(attempt.CreatedValue, attempt.HorizontalSpan) AndAlso
             Not Phase1DimensionValueHelper.ValuesCloseModel(attempt.CreatedValue, attempt.VerticalSpan) Then
            attempt.RejectReason = "AXIS_CONFUSION_H_AS_V"
            attempt.Notes = If(attempt.Notes, "") & " AXIS_CONFUSION_H_AS_V"
          Else
            attempt.RejectReason = "REJECT_VALUE_DELTA"
          End If
        End If

        If Not valueOk Then
          Dim filterCode As String = If(String.IsNullOrWhiteSpace(attempt.RejectReason), "REJECT_VALUE_DELTA", attempt.RejectReason)
          Return RejectAndDelete(dimObj, attempt, filterCode, logger)
        End If
      End If

      attempt.Accepted = True
      attempt.RejectReason = String.Empty
      attempt.RemovedByFilter = String.Empty
      Phase1DimensionTrackEngancheLogger.LogEnganche(dimObj, attempt, "ACCEPT", logger)
      Phase1DimensionPlacementAudit.LogSnapshot("POST_ACCEPT", attempt.RuleName, attempt.ViewName, dimObj, logger)
      If acceptedDimensions IsNot Nothing Then acceptedDimensions.Add(dimObj)
      logger?.Log("[PHASE1][ACCEPT] view=" & attempt.ViewName &
                  " rule=" & attempt.RuleName &
                  " method=" & attempt.MethodName &
                  " value=" & Fmt(attempt.CreatedValue) &
                  " track_mm=" & FmtMetersAsMm(attempt.TrackDistanceMeters))
      Return True
    End Function

    Private Shared Function RejectAndDelete(dimObj As Dimension,
                                            attempt As Phase1DimensionAttempt,
                                            filterCode As String,
                                            logger As AppLogger,
                                            Optional extraDetail As String = Nothing) As Boolean
      attempt.Accepted = False
      If dimObj IsNot Nothing Then
        Phase1DimensionTrackEngancheLogger.LogEnganche(dimObj, attempt, "REJECT", logger)
      End If
      DimensionPlacementService.TryDeleteDimension(dimObj)
      Phase1DimensionFilterCatalog.LogDeletedByFilter(logger, attempt, filterCode, extraDetail)
      Return False
    End Function

    Public Shared Function ApplyBlueColorBatch(acceptedDimensions As IList(Of Dimension), logger As AppLogger) As Integer
      If acceptedDimensions Is Nothing OrElse acceptedDimensions.Count = 0 Then Return 0
      Dim colored As Integer = 0
      For Each dimObj In acceptedDimensions
        If dimObj Is Nothing Then Continue For
        If TryApplyBlueColor(dimObj) Then colored += 1
      Next
      logger?.Log("[PHASE1][COLOR_BATCH] colored=" & colored.ToString(CultureInfo.InvariantCulture) &
                  " total=" & acceptedDimensions.Count.ToString(CultureInfo.InvariantCulture))
      Return colored
    End Function

    Public Shared Function IsUnsafeSignal(proximityMode As String,
                                          placementStatus As String,
                                          sheetSafe As Boolean,
                                          notes As String) As Boolean
      If String.Equals(proximityMode, "Raw", StringComparison.OrdinalIgnoreCase) Then Return True
      If Not sheetSafe Then Return True
      If String.Equals(placementStatus, "Suspect", StringComparison.OrdinalIgnoreCase) Then Return True
      Dim n = If(notes, "")
      If n.IndexOf("raw_not_sheet", StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
      Return False
    End Function

    Public Shared Function ValueWithinTolerance(value As Double, expected As Double) As Boolean
      Return Phase1DimensionValueHelper.ValuesCloseModel(value, expected)
    End Function

    Public Shared Function TryApplyBlueColor(dimObj As Object) As Boolean
      If dimObj Is Nothing Then Return False
      Dim ok As Boolean = False
      For Each propName In DimensionColorPropertyNames()
        Try
          CallByName(dimObj, propName, CallType.Let, FinalDimensionColor)
          ok = True
        Catch
        End Try
      Next

      Dim styleObj As Object = Nothing
      Try : styleObj = CallByName(dimObj, "Style", CallType.Get) : Catch : styleObj = Nothing : End Try
      If styleObj IsNot Nothing Then
        For Each propName In DimensionColorPropertyNames()
          Try
            CallByName(styleObj, propName, CallType.Let, FinalDimensionColor)
            ok = True
          Catch
          End Try
        Next
      End If

      Try : CallByName(dimObj, "Update", CallType.Method) : Catch : End Try
      Try : SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj) : Catch : End Try
      Return ok
    End Function

    Private Shared Function DimensionColorPropertyNames() As String()
      Return New String() {
        "DrivenColor", "DrivingColor", "Color", "LineColor", "TextColor", "ForeColor",
        "ObjectColor", "DimensionLineColor", "ExtensionLineColor", "ProjectionLineColor",
        "WitnessLineColor", "TerminatorColor", "LeaderLineColor", "FontColor"
      }
    End Function

    Private Shared Function IntersectsProtectedZone(minX As Double,
                                                    minY As Double,
                                                    maxX As Double,
                                                    maxY As Double,
                                                    zones As IList(Of DimensionPlacementService.RectangleZoneInfo)) As Boolean
      If zones Is Nothing Then Return False
      For Each zone In zones
        If zone Is Nothing OrElse Not zone.IsProtectedForDimensions Then Continue For
        If maxX >= zone.MinX AndAlso minX <= zone.MaxX AndAlso maxY >= zone.MinY AndAlso minY <= zone.MaxY Then
          Return True
        End If
      Next
      Return False
    End Function

    Private Shared Function TryReadSheetRange(sheet As Object,
                                              ByRef minX As Double,
                                              ByRef minY As Double,
                                              ByRef maxX As Double,
                                              ByRef maxY As Double) As Boolean
      minX = 0R : minY = 0R : maxX = 0R : maxY = 0R
      If sheet Is Nothing Then Return False
      Try
        CallByName(sheet, "Range", CallType.Method, minX, minY, maxX, maxY)
        Return Not (Double.IsNaN(minX) OrElse Double.IsNaN(minY) OrElse Double.IsNaN(maxX) OrElse Double.IsNaN(maxY))
      Catch
        Return False
      End Try
    End Function

    Private Shared Function ReadDimensionValue(dimObj As Dimension) As Double
      If dimObj Is Nothing Then Return Double.NaN
      Try
        Return Convert.ToDouble(CallByName(dimObj, "Value", CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return Double.NaN
      End Try
    End Function

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return "NaN"
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function FmtMetersAsMm(meters As Double) As String
      If Double.IsNaN(meters) Then Return "NaN"
      Return (meters * 1000.0R).ToString("0.###", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
