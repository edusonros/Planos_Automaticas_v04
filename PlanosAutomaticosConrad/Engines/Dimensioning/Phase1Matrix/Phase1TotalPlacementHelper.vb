Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Colocacion exterior respecto a la geometria de la pieza (coordenadas HOJA).
  ''' TrackDistance en metros Solid Edge (~8-45 mm). Sin mover vistas.
  ''' </summary>
  Public NotInheritable Class Phase1TotalPlacementHelper
    Private Const MinOutsideMargin As Double = Phase1PlacementPreferences.MinOutsideMarginMeters
    Private Const MaxTrackSweepAttempts As Integer = Phase1PlacementPreferences.MaxTrackBumpAttempts

    Private Sub New()
    End Sub

    Public Shared Function TryExteriorPlacement(dimObj As Object,
                                              view As SdkDimensionViewInfo,
                                              isHorizontal As Boolean,
                                              stackLane As Integer,
                                              logger As AppLogger) As Boolean
      Return EnsureOutsidePiece(dimObj, view, isHorizontal, stackLane, logger)
    End Function

    Public Shared Function EnsureHorizontalTotalOutsidePiece(dimObj As Object,
                                                             view As SdkDimensionViewInfo,
                                                             stackLane As Integer,
                                                             logger As AppLogger,
                                                             Optional allViews As IList(Of SdkDimensionViewInfo) = Nothing,
                                                             Optional principalViewName As String = Nothing) As Boolean
      Return EnsureOutsidePiece(dimObj, view, isHorizontal:=True, stackLane, logger)
    End Function

    Public Shared Function EnsureVerticalTotalOutsidePiece(dimObj As Object,
                                                           view As SdkDimensionViewInfo,
                                                           stackLane As Integer,
                                                           logger As AppLogger,
                                                           Optional allViews As IList(Of SdkDimensionViewInfo) = Nothing,
                                                           Optional principalViewName As String = Nothing) As Boolean
      Return EnsureOutsidePiece(dimObj, view, isHorizontal:=False, stackLane, logger)
    End Function

    Public Shared Function IsTotalInsidePiece(minX As Double,
                                              minY As Double,
                                              maxX As Double,
                                              maxY As Double,
                                              view As SdkDimensionViewInfo,
                                              isHorizontal As Boolean,
                                              Optional dimObj As Object = Nothing) As Boolean
      Return Not IsTotalOutsidePiece(minX, minY, maxX, maxY, view, isHorizontal, dimObj)
    End Function

    Public Shared Function IsHorizontalDimensionBelowPiece(minX As Double,
                                                          minY As Double,
                                                          maxX As Double,
                                                          maxY As Double,
                                                          view As SdkDimensionViewInfo,
                                                          Optional dimObj As Object = Nothing) As Boolean
      If view Is Nothing Then Return False
      If Double.IsNaN(minX) OrElse Double.IsNaN(maxX) OrElse Double.IsNaN(minY) OrElse Double.IsNaN(maxY) Then Return False

      Dim dMinX = minX
      Dim dMinY = minY
      Dim dMaxX = maxX
      Dim dMaxY = maxY
      If Not TryNormalizeRangeToSheetSpace(view, dMinX, dMinY, dMaxX, dMaxY) Then Return False

      Dim spanX = Math.Abs(dMaxX - dMinX)
      Dim spanY = Math.Abs(dMaxY - dMinY)
      If spanX < spanY * 1.25R Then Return False

      Dim pieceMinX As Double, pieceMinY As Double, pieceMaxX As Double, pieceMaxY As Double
      If Not TryResolvePieceBBox(view, Nothing, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY) Then Return False

      Dim dimLineY = ResolveDimensionLineCoordinate(dMinX, dMinY, dMaxX, dMaxY, isHorizontal:=True,
                                                    pieceMinX, pieceMinY, pieceMaxX, pieceMaxY)
      Return dimLineY < pieceMinY - MinOutsideMargin
    End Function

    Public Shared Function IsVerticalDimensionRightOfPiece(minX As Double,
                                                         minY As Double,
                                                         maxX As Double,
                                                         maxY As Double,
                                                         view As SdkDimensionViewInfo,
                                                         Optional dimObj As Object = Nothing) As Boolean
      If view Is Nothing Then Return False
      If Double.IsNaN(minX) OrElse Double.IsNaN(maxX) OrElse Double.IsNaN(minY) OrElse Double.IsNaN(maxY) Then Return False

      Dim dMinX = minX
      Dim dMinY = minY
      Dim dMaxX = maxX
      Dim dMaxY = maxY
      If Not TryNormalizeRangeToSheetSpace(view, dMinX, dMinY, dMaxX, dMaxY) Then Return False

      Dim spanX = Math.Abs(dMaxX - dMinX)
      Dim spanY = Math.Abs(dMaxY - dMinY)
      If spanY < spanX * 1.25R Then Return False

      Dim pieceMinX As Double, pieceMinY As Double, pieceMaxX As Double, pieceMaxY As Double
      If Not TryResolvePieceBBox(view, Nothing, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY) Then Return False

      Dim dimLineX = ResolveDimensionLineCoordinate(dMinX, dMinY, dMaxX, dMaxY, isHorizontal:=False,
                                                    pieceMinX, pieceMinY, pieceMaxX, pieceMaxY)
      Return dimLineX > pieceMaxX + MinOutsideMargin
    End Function

    Public Shared Function IsVerticalDimensionInsidePiece(minX As Double,
                                                          minY As Double,
                                                          maxX As Double,
                                                          maxY As Double,
                                                          view As SdkDimensionViewInfo,
                                                          Optional dimObj As Object = Nothing) As Boolean
      If view Is Nothing Then Return False
      If Double.IsNaN(minX) OrElse Double.IsNaN(maxX) OrElse Double.IsNaN(minY) OrElse Double.IsNaN(maxY) Then Return False

      Dim dMinX = minX
      Dim dMinY = minY
      Dim dMaxX = maxX
      Dim dMaxY = maxY
      If Not TryNormalizeRangeToSheetSpace(view, dMinX, dMinY, dMaxX, dMaxY) Then Return False

      Dim spanX = Math.Abs(dMaxX - dMinX)
      Dim spanY = Math.Abs(dMaxY - dMinY)
      If spanY < spanX * 1.25R Then Return False

      Dim pieceMinX As Double, pieceMinY As Double, pieceMaxX As Double, pieceMaxY As Double
      If Not TryResolvePieceBBox(view, Nothing, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY) Then Return False

      Dim dimLineX = ResolveDimensionLineCoordinate(dMinX, dMinY, dMaxX, dMaxY, isHorizontal:=False,
                                                    pieceMinX, pieceMinY, pieceMaxX, pieceMaxY)
      Return dimLineX > pieceMinX + MinOutsideMargin AndAlso dimLineX < pieceMaxX - MinOutsideMargin
    End Function

    Public Shared Function IsTotalOutsidePiece(minX As Double,
                                               minY As Double,
                                               maxX As Double,
                                               maxY As Double,
                                               view As SdkDimensionViewInfo,
                                               isHorizontal As Boolean,
                                               Optional dimObj As Object = Nothing) As Boolean
      If view Is Nothing Then Return False
      If Double.IsNaN(minX) OrElse Double.IsNaN(maxX) OrElse Double.IsNaN(minY) OrElse Double.IsNaN(maxY) Then Return False

      Dim pieceMinX As Double, pieceMinY As Double, pieceMaxX As Double, pieceMaxY As Double
      If Not TryResolvePieceBBox(view, Nothing, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY) Then Return False

      Dim dMinX = minX
      Dim dMinY = minY
      Dim dMaxX = maxX
      Dim dMaxY = maxY
      If Not TryNormalizeRangeToSheetSpace(view, dMinX, dMinY, dMaxX, dMaxY) Then Return False

      Dim dimLine = ResolveDimensionLineCoordinate(dMinX, dMinY, dMaxX, dMaxY, isHorizontal, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY)
      If isHorizontal Then
        Return dimLine < pieceMinY - MinOutsideMargin OrElse dimLine > pieceMaxY + MinOutsideMargin
      End If
      Return dimLine < pieceMinX - MinOutsideMargin OrElse dimLine > pieceMaxX + MinOutsideMargin
    End Function

    Private Shared Function EnsureOutsidePiece(dimObj As Object,
                                               view As SdkDimensionViewInfo,
                                               isHorizontal As Boolean,
                                               stackLane As Integer,
                                               logger As AppLogger) As Boolean
      If dimObj Is Nothing OrElse view Is Nothing OrElse view.Geometry Is Nothing Then Return False

      Dim pieceMinX As Double, pieceMinY As Double, pieceMaxX As Double, pieceMaxY As Double
      If Not TryResolvePieceBBox(view, logger, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY) Then Return False

      Dim pieceW = Math.Max(pieceMaxX - pieceMinX, 0.000001R)
      Dim pieceH = Math.Max(pieceMaxY - pieceMinY, 0.000001R)
      Dim spanMeters = DimensionPlacementService.NormalizeGeometrySpanToMeters(Math.Max(pieceW, pieceH))

      Dim preferred As DimensionPlacementSide
      Dim alternate As DimensionPlacementSide
      If isHorizontal Then
        preferred = If(Phase1PlacementPreferences.PreferHorizontalTop, DimensionPlacementSide.Top, DimensionPlacementSide.Bottom)
        alternate = If(Phase1PlacementPreferences.PreferHorizontalTop, DimensionPlacementSide.Bottom, DimensionPlacementSide.Top)
      Else
        preferred = If(Phase1PlacementPreferences.PreferVerticalLeft, DimensionPlacementSide.Left, DimensionPlacementSide.Right)
        alternate = If(Phase1PlacementPreferences.PreferVerticalLeft, DimensionPlacementSide.Right, DimensionPlacementSide.Left)
      End If
      Dim sides = New DimensionPlacementSide() {preferred, alternate}

      Dim minX As Double, minY As Double, maxX As Double, maxY As Double

      For lane = Math.Max(stackLane, 0) To Math.Max(stackLane, 0) + MaxTrackSweepAttempts - 1
        For Each side In sides
          If TryApplyExteriorTrack(dimObj, view, isHorizontal, side, spanMeters, lane, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY, logger) Then
            SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
            If DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) AndAlso
               IsDimensionRangeOnViewSheet(minX, minY, maxX, maxY, view) AndAlso
               IsTotalOutsidePiece(minX, minY, maxX, maxY, view, isHorizontal, dimObj) Then
              logger?.Log("[PHASE1][TOTAL_OUTSIDE][OK] view=" & view.ViewName &
                          " axis=" & If(isHorizontal, "H", "V") &
                          " side=" & side.ToString() &
                          " lane=" & lane.ToString(CultureInfo.InvariantCulture) &
                          " track=" & Fmt(DimensionPlacementService.TryReadTrackDistance(dimObj)))
              Return True
            End If
          End If
        Next
      Next

      logger?.Warn("[PHASE1][TOTAL_OUTSIDE][PARTIAL] view=" & view.ViewName &
                   " axis=" & If(isHorizontal, "H", "V") &
                   " (cota conservada; ajuste de vistas al final si solapa)")
      Return False
    End Function

    Private Shared Function TryApplyExteriorTrack(dimObj As Object,
                                                  view As SdkDimensionViewInfo,
                                                  isHorizontal As Boolean,
                                                  side As DimensionPlacementSide,
                                                  spanMeters As Double,
                                                  stackLane As Integer,
                                                  pieceMinX As Double,
                                                  pieceMinY As Double,
                                                  pieceMaxX As Double,
                                                  pieceMaxY As Double,
                                                  logger As AppLogger) As Boolean
      If dimObj Is Nothing OrElse view Is Nothing Then Return False

      TryAlignProjectionToPreferredSide(dimObj, isHorizontal, side, logger)

      Dim trackCandidates = DimensionPlacementService.BuildExteriorTrackCandidates(spanMeters, side, stackLane)
      For Each targetTrack In trackCandidates
        For flip As Integer = 0 To 1
          If flip = 1 AndAlso Not TryToggleProjectionLineDirection(dimObj) Then Continue For

          Dim writeResult = Phase1DimensionPlacementAudit.TryWriteTrackDistance(
              dimObj, targetTrack, "EXTERIOR_TRACK", If(isHorizontal, "H", "V") & "_track" & Fmt(Math.Abs(targetTrack)),
              view.ViewName, logger)
          If Not writeResult.WriteOk Then Continue For

          Dim minX As Double, minY As Double, maxX As Double, maxY As Double
          If DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) AndAlso
             IsDimensionRangeOnViewSheet(minX, minY, maxX, maxY, view) AndAlso
             IsTotalOutsidePiece(minX, minY, maxX, maxY, view, isHorizontal, dimObj) Then
            Return True
          End If
        Next
      Next

      Return False
    End Function

    Private Shared Sub TryAlignProjectionToPreferredSide(dimObj As Object,
                                                         isHorizontal As Boolean,
                                                         side As DimensionPlacementSide,
                                                         logger As AppLogger)
      If dimObj Is Nothing Then Return
      If IsProjectionOnPreferredSide(dimObj, isHorizontal, side) Then Return

      For attempt As Integer = 0 To 1
        If TryToggleProjectionLineDirection(dimObj) Then
          SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
          If IsProjectionOnPreferredSide(dimObj, isHorizontal, side) Then
            logger?.Log("[PHASE1][PROJ_ALIGN][OK] axis=" & If(isHorizontal, "H", "V") &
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
      Dim preferred = PreferredProjectionAngle(side, isHorizontal)
      Return IsAngleNear(angle, preferred, 0.45R)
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

    Public Shared Function IsDimensionRangeOnViewSheet(minX As Double,
                                                     minY As Double,
                                                     maxX As Double,
                                                     maxY As Double,
                                                     view As SdkDimensionViewInfo) As Boolean
      If view Is Nothing Then Return False
      If Double.IsNaN(view.SheetBBoxMinX) OrElse Double.IsNaN(view.SheetBBoxMaxX) Then Return True

      Dim dMinX = minX
      Dim dMinY = minY
      Dim dMaxX = maxX
      Dim dMaxY = maxY
      If Not TryNormalizeRangeToSheetSpace(view, dMinX, dMinY, dMaxX, dMaxY) Then Return False

      Dim cx = (dMinX + dMaxX) * 0.5R
      Dim cy = (dMinY + dMaxY) * 0.5R
      Dim spanX = Math.Max(view.SheetBBoxMaxX - view.SheetBBoxMinX, 0.001R)
      Dim spanY = Math.Max(view.SheetBBoxMaxY - view.SheetBBoxMinY, 0.001R)
      Dim marginX = Math.Max(spanX * 0.85R, 0.04R)
      Dim marginY = Math.Max(spanY * 0.85R, 0.04R)
      Dim vCx = (view.SheetBBoxMinX + view.SheetBBoxMaxX) * 0.5R
      Dim vCy = (view.SheetBBoxMinY + view.SheetBBoxMaxY) * 0.5R

      Return Math.Abs(cx - vCx) <= marginX AndAlso Math.Abs(cy - vCy) <= marginY
    End Function

    Public Shared Sub EnsureChainDimensionOutsidePiece(dimObj As Object,
                                                       view As SdkDimensionViewInfo,
                                                       axis As String,
                                                       segmentLabel As String,
                                                       logger As AppLogger,
                                                       Optional allViews As IList(Of SdkDimensionViewInfo) = Nothing,
                                                       Optional principalViewName As String = Nothing)
      If dimObj Is Nothing OrElse view Is Nothing Then Return
      Dim isHorizontal = String.Equals(axis, "H", StringComparison.OrdinalIgnoreCase)
      Dim minX As Double, minY As Double, maxX As Double, maxY As Double
      If Not DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) Then Return
      If Not TryNormalizeRangeToSheetSpace(view, minX, minY, maxX, maxY) Then Return
      If IsTotalOutsidePiece(minX, minY, maxX, maxY, view, isHorizontal, dimObj) Then Return
      EnsureOutsidePiece(dimObj, view, isHorizontal, 0, logger)
    End Sub

    Public Shared Function TryResolvePieceBBox(view As SdkDimensionViewInfo,
                                               logger As AppLogger,
                                               ByRef minX As Double,
                                               ByRef minY As Double,
                                               ByRef maxX As Double,
                                               ByRef maxY As Double) As Boolean
      minX = 0R : minY = 0R : maxX = 0R : maxY = 0R
      If view Is Nothing Then Return False

      Dim sheetMinX As Double = Double.NaN
      Dim sheetMinY As Double = Double.NaN
      Dim sheetMaxX As Double = Double.NaN
      Dim sheetMaxY As Double = Double.NaN
      If Not Double.IsNaN(view.SheetBBoxMinX) AndAlso Not Double.IsNaN(view.SheetBBoxMaxX) Then
        sheetMinX = Math.Min(view.SheetBBoxMinX, view.SheetBBoxMaxX)
        sheetMaxX = Math.Max(view.SheetBBoxMinX, view.SheetBBoxMaxX)
        sheetMinY = Math.Min(view.SheetBBoxMinY, view.SheetBBoxMaxY)
        sheetMaxY = Math.Max(view.SheetBBoxMinY, view.SheetBBoxMaxY)
      ElseIf view.Geometry IsNot Nothing AndAlso view.Geometry.Width > 0.000001R AndAlso view.Geometry.Height > 0.000001R Then
        sheetMinX = view.Geometry.MinX
        sheetMinY = view.Geometry.MinY
        sheetMaxX = view.Geometry.MaxX
        sheetMaxY = view.Geometry.MaxY
      End If

      If view.Geometry IsNot Nothing AndAlso view.Geometry.Lines IsNot Nothing AndAlso view.Geometry.Lines.Count > 0 AndAlso
         Not Double.IsNaN(sheetMinX) Then
        Dim xs As New List(Of Double)()
        Dim ys As New List(Of Double)()
        Dim margin = Math.Max(Math.Max(sheetMaxX - sheetMinX, sheetMaxY - sheetMinY) * 0.05R, 0.002R)
        For Each line In view.Geometry.Lines
          If line Is Nothing Then Continue For
          For Each pt In New (Double, Double)() {(line.X1, line.Y1), (line.X2, line.Y2)}
            If pt.Item1 >= sheetMinX - margin AndAlso pt.Item1 <= sheetMaxX + margin AndAlso
               pt.Item2 >= sheetMinY - margin AndAlso pt.Item2 <= sheetMaxY + margin Then
              xs.Add(pt.Item1)
              ys.Add(pt.Item2)
            End If
          Next
        Next
        If xs.Count > 0 AndAlso ys.Count > 0 Then
          minX = xs.Min()
          maxX = xs.Max()
          minY = ys.Min()
          maxY = ys.Max()
          Return True
        End If
      End If

      If Not Double.IsNaN(sheetMinX) Then
        minX = sheetMinX
        minY = sheetMinY
        maxX = sheetMaxX
        maxY = sheetMaxY
        Return True
      End If

      Return False
    End Function

    Public Shared Function TryNormalizeRangeToSheetSpace(view As SdkDimensionViewInfo,
                                                         ByRef minX As Double,
                                                         ByRef minY As Double,
                                                         ByRef maxX As Double,
                                                         ByRef maxY As Double) As Boolean
      If view Is Nothing Then Return False
      If SdkDrawingViewCoordinateTransform.RangeAlignsWithSheetBBox(minX, minY, maxX, maxY, view) Then Return True

      If SdkDrawingViewCoordinateTransform.RangeAlignsWithRawBBox(minX, minY, maxX, maxY, view) Then
        Dim corners = New (Double, Double)() {
          (minX, minY), (minX, maxY), (maxX, minY), (maxX, maxY)
        }
        Dim sheetXs As New List(Of Double)()
        Dim sheetYs As New List(Of Double)()
        For Each corner In corners
          Dim sx As Double = 0R
          Dim sy As Double = 0R
          If SdkDrawingViewCoordinateTransform.TryViewToSheet(view.ViewObject, corner.Item1, corner.Item2, sx, sy) Then
            sheetXs.Add(sx)
            sheetYs.Add(sy)
          End If
        Next
        If sheetXs.Count = 0 OrElse sheetYs.Count = 0 Then Return False
        minX = sheetXs.Min()
        maxX = sheetXs.Max()
        minY = sheetYs.Min()
        maxY = sheetYs.Max()
        Return SdkDrawingViewCoordinateTransform.RangeAlignsWithSheetBBox(minX, minY, maxX, maxY, view)
      End If

      Return False
    End Function

    Private Shared Function ResolveDimensionLineCoordinate(minX As Double,
                                                         minY As Double,
                                                         maxX As Double,
                                                         maxY As Double,
                                                         isHorizontal As Boolean,
                                                         pieceMinX As Double,
                                                         pieceMinY As Double,
                                                         pieceMaxX As Double,
                                                         pieceMaxY As Double) As Double
      Dim rMinX = Math.Min(minX, maxX)
      Dim rMaxX = Math.Max(minX, maxX)
      Dim rMinY = Math.Min(minY, maxY)
      Dim rMaxY = Math.Max(minY, maxY)

      If isHorizontal Then
        If rMaxY > pieceMaxY + MinOutsideMargin Then Return rMinY
        If rMinY < pieceMinY - MinOutsideMargin Then Return rMaxY
        Return (rMinY + rMaxY) * 0.5R
      End If

      Dim centerX = (pieceMinX + pieceMaxX) * 0.5R
      Return If(Math.Abs(rMinX - centerX) <= Math.Abs(rMaxX - centerX), rMinX, rMaxX)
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
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
