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
    Private Const MinOutsideMargin As Double = 0.002R
    Private Const MaxTrackSweepAttempts As Integer = 5

    Private Sub New()
    End Sub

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

      Dim preferred = If(isHorizontal, DimensionPlacementSide.Top, DimensionPlacementSide.Right)
      Dim alternate = If(isHorizontal, DimensionPlacementSide.Bottom, DimensionPlacementSide.Left)
      Dim sides = New DimensionPlacementSide() {preferred, alternate}

      Dim minX As Double, minY As Double, maxX As Double, maxY As Double

      For lane = Math.Max(stackLane, 0) To Math.Max(stackLane, 0) + MaxTrackSweepAttempts - 1
        For Each side In sides
          If TryApplyExteriorTrack(dimObj, view, isHorizontal, side, spanMeters, lane, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY, logger) Then
            SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
            If DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) AndAlso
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

      For Each laneOffset In New Integer() {0, 1, 2}
        Dim lane = stackLane + laneOffset
        Dim targetTrack = DimensionPlacementService.ComputeTotalTrackDistanceMeters(spanMeters, side, lane)
        Try
          CallByName(dimObj, "TrackDistance", CallType.Let, targetTrack)
          SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
        Catch
          Continue For
        End Try

        Dim minX As Double, minY As Double, maxX As Double, maxY As Double
        If DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) AndAlso
           IsTotalOutsidePiece(minX, minY, maxX, maxY, view, isHorizontal, dimObj) Then
          Return True
        End If
      Next

      Return TryRelocateToPieceSide(dimObj, view, side, spanMeters, stackLane,
                                    pieceMinX, pieceMinY, pieceMaxX, pieceMaxY,
                                    If(isHorizontal, "PHASE1_H_TOTAL", "PHASE1_V_TOTAL"), logger)
    End Function

    Private Shared Function TryRelocateToPieceSide(dimObj As Object,
                                                   view As SdkDimensionViewInfo,
                                                   side As DimensionPlacementSide,
                                                   spanMeters As Double,
                                                   stackLane As Integer,
                                                   pieceMinX As Double,
                                                   pieceMinY As Double,
                                                   pieceMaxX As Double,
                                                   pieceMaxY As Double,
                                                   label As String,
                                                   logger As AppLogger) As Boolean
      Dim offsetMeters = Math.Abs(DimensionPlacementService.ComputeTotalTrackDistanceMeters(spanMeters, side, stackLane))
      Dim offsetNative = offsetMeters
      If view.Geometry IsNot Nothing AndAlso DimensionPlacementService.SheetCoordinatesLookLikeMillimeters(view.Geometry) Then
        offsetNative = offsetMeters * 1000.0R
      End If

      Dim anchorX = (pieceMinX + pieceMaxX) * 0.5R
      Dim anchorY = (pieceMinY + pieceMaxY) * 0.5R
      Select Case side
        Case DimensionPlacementSide.Top
          anchorY = pieceMaxY + offsetNative
        Case DimensionPlacementSide.Bottom
          anchorY = pieceMinY - offsetNative
        Case DimensionPlacementSide.Left
          anchorX = pieceMinX - offsetNative
        Case Else
          anchorX = pieceMaxX + offsetNative
      End Select

      Dim candidate As New DimensionCandidate With {
        .ViewName = view.ViewName,
        .PlacementSide = side,
        .AnchorX = anchorX,
        .AnchorY = anchorY,
        .Label = label & "_SHEET"
      }
      If Not DimensionPlacementService.TryRelocateDimension(dimObj, candidate, view.Geometry, logger) Then Return False

      Dim targetTrack = DimensionPlacementService.ComputeTotalTrackDistanceMeters(spanMeters, side, stackLane)
      Try
        CallByName(dimObj, "TrackDistance", CallType.Let, targetTrack)
        SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
      Catch
      End Try
      Return True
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

      If view.Geometry IsNot Nothing AndAlso view.Geometry.Lines IsNot Nothing AndAlso view.Geometry.Lines.Count > 0 Then
        Dim xs As New List(Of Double)()
        Dim ys As New List(Of Double)()
        For Each line In view.Geometry.Lines
          If line Is Nothing Then Continue For
          xs.Add(line.X1) : xs.Add(line.X2)
          ys.Add(line.Y1) : ys.Add(line.Y2)
        Next
        If xs.Count > 0 AndAlso ys.Count > 0 Then
          minX = xs.Min()
          maxX = xs.Max()
          minY = ys.Min()
          maxY = ys.Max()
          Return True
        End If
      End If

      If Not Double.IsNaN(view.SheetBBoxMinX) AndAlso Not Double.IsNaN(view.SheetBBoxMaxX) Then
        minX = Math.Min(view.SheetBBoxMinX, view.SheetBBoxMaxX)
        maxX = Math.Max(view.SheetBBoxMinX, view.SheetBBoxMaxX)
        minY = Math.Min(view.SheetBBoxMinY, view.SheetBBoxMaxY)
        maxY = Math.Max(view.SheetBBoxMinY, view.SheetBBoxMaxY)
        Return True
      End If

      If view.Geometry IsNot Nothing AndAlso view.Geometry.Width > 0.000001R AndAlso view.Geometry.Height > 0.000001R Then
        minX = view.Geometry.MinX
        minY = view.Geometry.MinY
        maxX = view.Geometry.MaxX
        maxY = view.Geometry.MaxY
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

    Private Shared Function Fmt(value As Double) As String
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
