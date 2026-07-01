Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports SolidEdgeFrameworkSupport
Imports Dimension = SolidEdgeFrameworkSupport.Dimension

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Post-proceso: sacar cotas lineales del interior de la pieza, carriles H arriba / V izquierda,
  ''' validación por viewSheetBBox de cada vista (no principal ajena).
  ''' </summary>
  Public NotInheritable Class Phase1ExteriorPlacementService
    Private Sub New()
    End Sub

    Public Shared Sub AdjustAcceptedDimensions(acceptedDimensions As IList(Of Dimension),
                                             views As IList(Of SdkDimensionViewInfo),
                                             logger As AppLogger)
      If Not Phase1PlacementPreferences.UseExteriorLanePlacement Then Return
      If acceptedDimensions Is Nothing OrElse acceptedDimensions.Count = 0 Then Return
      If views Is Nothing Then Return

      logger?.Log("[PHASE1][EXTERIOR][START] dims=" & acceptedDimensions.Count.ToString(CultureInfo.InvariantCulture))

      For Each dimObj In acceptedDimensions.ToList()
        If dimObj Is Nothing Then Continue For

        Dim minX As Double, minY As Double, maxX As Double, maxY As Double
        If Not DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) Then Continue For

        Dim view = FindOwningView(minX, minY, maxX, maxY, views)
        If view Is Nothing Then
          LogPlacement(logger, dimObj, Nothing, "SKIP_NO_VIEW", minX, minY, maxX, maxY, Double.NaN, Double.NaN, Nothing)
          Continue For
        End If

        If view.IsIsometric OrElse Not view.IsDimensionable Then
          LogPlacement(logger, dimObj, view, "SKIPPED_ISOMETRIC", minX, minY, maxX, maxY, Double.NaN, Double.NaN, Nothing)
          Continue For
        End If

        If IsRadialOrDiameter(dimObj) Then
          LogPlacement(logger, dimObj, view, "SKIP_RADIAL_DIAMETER", minX, minY, maxX, maxY,
                       DimensionPlacementService.TryReadTrackDistance(dimObj), Double.NaN, Nothing)
          Continue For
        End If

        Dim oldTrack = DimensionPlacementService.TryReadTrackDistance(dimObj)
        Dim beforeSnap = Phase1DimensionPlacementAudit.Capture(dimObj)
        Dim isHorizontal = DetectHorizontalDimension(minX, minY, maxX, maxY)
        Dim lane As Integer = 0
        Dim placed = Phase1TotalPlacementHelper.TryExteriorPlacement(dimObj, view, isHorizontal, lane, logger)
        DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY)
        Dim newTrack = DimensionPlacementService.TryReadTrackDistance(dimObj)
        Dim afterSnap = Phase1DimensionPlacementAudit.Capture(dimObj)
        Phase1DimensionPlacementAudit.LogDelta("EXTERIOR_PASS", ReadDimensionValue(dimObj).ToString("0.####", CultureInfo.InvariantCulture),
                                               view.ViewName, beforeSnap, afterSnap, logger,
                                               If(placed, "placed=OK", "placed=NEED_VIEW_SPACING"))

        Dim classification = ClassifyAgainstView(dimObj, view, isHorizontal, minX, minY, maxX, maxY)
        LogPlacement(logger, dimObj, view, classification, minX, minY, maxX, maxY, oldTrack, newTrack,
                     If(placed, "OK", "NEED_VIEW_SPACING"))
      Next

      logger?.Log("[PHASE1][EXTERIOR][END]")
    End Sub

    Public Shared Function RemoveDuplicateDimensionsPerView(acceptedDimensions As IList(Of Dimension),
                                                            views As IList(Of SdkDimensionViewInfo),
                                                            logger As AppLogger) As Integer
      If Not Phase1PlacementPreferences.RemoveDuplicatesPerView Then Return 0
      If acceptedDimensions Is Nothing OrElse acceptedDimensions.Count = 0 Then Return 0

      Dim seen As New Dictionary(Of String, Dimension)(StringComparer.OrdinalIgnoreCase)
      Dim removed As Integer = 0

      For Each dimObj In acceptedDimensions.ToList()
        If dimObj Is Nothing Then Continue For

        Dim minX As Double, minY As Double, maxX As Double, maxY As Double
        If Not DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) Then Continue For

        Dim view = FindOwningView(minX, minY, maxX, maxY, views)
        Dim viewName As String = If(view Is Nothing, "?", view.ViewName)
        Dim key = BuildDedupeKey(viewName, dimObj, minX, minY, maxX, maxY)

        If String.IsNullOrWhiteSpace(key) Then Continue For

        If seen.ContainsKey(key) Then
          DimensionPlacementService.TryDeleteDimension(dimObj)
          acceptedDimensions.Remove(dimObj)
          removed += 1
          logger?.Log("[PHASE1][DEDUPE][DELETE] view=" & viewName &
                      " key=" & key &
                      " value=" & Fmt(ReadDimensionValue(dimObj)))
        Else
          seen(key) = dimObj
        End If
      Next

      If removed > 0 Then
        logger?.Log("[PHASE1][DEDUPE][SUMMARY] removed=" & removed.ToString(CultureInfo.InvariantCulture))
      End If
      Return removed
    End Function

    Public Shared Function ClassifyAgainstView(dimObj As Dimension,
                                               view As SdkDimensionViewInfo,
                                               isHorizontal As Boolean,
                                               minX As Double,
                                               minY As Double,
                                               maxX As Double,
                                               maxY As Double) As String
      If view Is Nothing Then Return "SKIP_NO_VIEW"

      Dim dMinX = minX
      Dim dMinY = minY
      Dim dMaxX = maxX
      Dim dMaxY = maxY
      If Not Phase1TotalPlacementHelper.TryNormalizeRangeToSheetSpace(view, dMinX, dMinY, dMaxX, dMaxY) Then
        Return "SKIP_NO_SHEET_COORDS"
      End If

      Dim pieceMinX As Double, pieceMinY As Double, pieceMaxX As Double, pieceMaxY As Double
      If Not Phase1TotalPlacementHelper.TryResolvePieceBBox(view, Nothing, pieceMinX, pieceMinY, pieceMaxX, pieceMaxY) Then
        pieceMinX = view.SheetBBoxMinX
        pieceMinY = view.SheetBBoxMinY
        pieceMaxX = view.SheetBBoxMaxX
        pieceMaxY = view.SheetBBoxMaxY
      End If

      If Phase1TotalPlacementHelper.IsTotalInsidePiece(dMinX, dMinY, dMaxX, dMaxY, view, isHorizontal, dimObj) Then
        Return "INSIDE_GEOMETRY"
      End If

      Dim track = Math.Abs(DimensionPlacementService.NormalizeTrackDistanceMeters(
          DimensionPlacementService.TryReadTrackDistance(dimObj)))
      If track < 0.002R Then Return "TOUCHING_BBOX"

      Dim displayLines As Integer = 0
      Dim arcCount As Integer = 0
      Dim textCount As Integer = 0
      DimensionPlacementService.TryReadDisplayDataCounts(dimObj, displayLines, arcCount, textCount)
      Dim keyPoints As Integer = displayLines + arcCount + textCount
      If Not IsRadialOrDiameter(dimObj) AndAlso displayLines = 1 AndAlso keyPoints <= 3 Then
        Return "COLLAPSED_DISPLAY"
      End If

      Dim rMinX = Math.Min(dMinX, dMaxX)
      Dim rMaxX = Math.Max(dMinX, dMaxX)
      Dim rMinY = Math.Min(dMinY, dMaxY)
      Dim rMaxY = Math.Max(dMinY, dMaxY)

      If isHorizontal Then
        If rMinY > pieceMaxY + Phase1PlacementPreferences.MinOutsideMarginMeters Then Return "OK_OUTSIDE_TOP"
        If rMaxY < pieceMinY - Phase1PlacementPreferences.MinOutsideMarginMeters Then Return "OK_OUTSIDE_BOTTOM"
      Else
        If rMaxX < pieceMinX - Phase1PlacementPreferences.MinOutsideMarginMeters Then Return "OK_OUTSIDE_LEFT"
        If rMinX > pieceMaxX + Phase1PlacementPreferences.MinOutsideMarginMeters Then Return "OK_OUTSIDE_RIGHT"
      End If

      Return "INSIDE_GEOMETRY"
    End Function

    Private Shared Function DetectHorizontalDimension(minX As Double, minY As Double, maxX As Double, maxY As Double) As Boolean
      Dim w = Math.Abs(maxX - minX)
      Dim h = Math.Abs(maxY - minY)
      If w <= 0.000001R AndAlso h <= 0.000001R Then Return True
      Return w >= h * 1.25R
    End Function

    Private Shared Function IsRadialOrDiameter(dimObj As Dimension) As Boolean
      If dimObj Is Nothing Then Return False
      Try
        Dim typeValue = Convert.ToInt32(CallByName(dimObj, "Type", CallType.Get), CultureInfo.InvariantCulture)
        ' igDimRadius=4, igDimDiameter=5 (Solid Edge FrameworkSupport, valores habituales)
        If typeValue = 4 OrElse typeValue = 5 Then Return True
      Catch
      End Try

      Dim minX As Double, minY As Double, maxX As Double, maxY As Double
      If DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) Then
        Dim w = Math.Abs(maxX - minX)
        Dim h = Math.Abs(maxY - minY)
        If w > 0.000001R AndAlso h > 0.000001R AndAlso Math.Abs(w - h) < Math.Max(w, h) * 0.15R AndAlso Math.Max(w, h) < 0.025R Then
          Return True
        End If
      End If
      Return False
    End Function

    Private Shared Function FindOwningView(minX As Double,
                                           minY As Double,
                                           maxX As Double,
                                           maxY As Double,
                                           views As IList(Of SdkDimensionViewInfo)) As SdkDimensionViewInfo
      Dim cx = (minX + maxX) * 0.5R
      Dim cy = (minY + maxY) * 0.5R
      Return views.
        Where(Function(v) v IsNot Nothing AndAlso Not v.IsIsometric AndAlso v.IsDimensionable AndAlso
                         Not Double.IsNaN(v.SheetBBoxMinX) AndAlso
                         cx >= v.SheetBBoxMinX - 0.004R AndAlso cx <= v.SheetBBoxMaxX + 0.004R AndAlso
                         cy >= v.SheetBBoxMinY - 0.004R AndAlso cy <= v.SheetBBoxMaxY + 0.004R).
        OrderByDescending(Function(v) (v.SheetBBoxMaxX - v.SheetBBoxMinX) * (v.SheetBBoxMaxY - v.SheetBBoxMinY)).
        FirstOrDefault()
    End Function

    Private Shared Function BuildDedupeKey(viewName As String,
                                            dimObj As Dimension,
                                            minX As Double,
                                            minY As Double,
                                            maxX As Double,
                                            maxY As Double) As String
      Dim value = ReadDimensionValue(dimObj)
      If Double.IsNaN(value) Then Return String.Empty
      Dim cx = Math.Round((minX + maxX) * 0.5R, 3)
      Dim cy = Math.Round((minY + maxY) * 0.5R, 3)
      Dim orient = If(DetectHorizontalDimension(minX, minY, maxX, maxY), "H", "V")
      Return viewName & "|" & orient & "|" & Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture) &
             "|" & cx.ToString("0.###", CultureInfo.InvariantCulture) &
             "|" & cy.ToString("0.###", CultureInfo.InvariantCulture)
    End Function

    Private Shared Sub LogPlacement(logger As AppLogger,
                                    dimObj As Dimension,
                                    view As SdkDimensionViewInfo,
                                    classification As String,
                                    minX As Double,
                                    minY As Double,
                                    maxX As Double,
                                    maxY As Double,
                                    oldTrack As Double,
                                    newTrack As Double,
                                    placementResult As String)
      Dim viewName = If(view Is Nothing, "?", view.ViewName)
      Dim viewIndex = If(view Is Nothing, -1, view.ViewIndex)
      Dim bbox = If(view Is Nothing, "?", FormatViewBBox(view))
      logger?.Log("[PHASE1][EXTERIOR] view=" & viewName &
                  " idx=" & viewIndex.ToString(CultureInfo.InvariantCulture) &
                  " viewSheetBBox=" & bbox &
                  " class=" & classification &
                  " value=" & Fmt(ReadDimensionValue(dimObj)) &
                  " range=" & FormatRange(minX, minY, maxX, maxY) &
                  " oldTrack=" & Fmt(oldTrack) &
                  " newTrack=" & Fmt(newTrack) &
                  If(String.IsNullOrWhiteSpace(placementResult), "", " place=" & placementResult))
    End Sub

    Private Shared Function FormatViewBBox(view As SdkDimensionViewInfo) As String
      Return "(" & Fmt(view.SheetBBoxMinX) & "," & Fmt(view.SheetBBoxMinY) & ")-(" &
             Fmt(view.SheetBBoxMaxX) & "," & Fmt(view.SheetBBoxMaxY) & ")"
    End Function

    Private Shared Function FormatRange(minX As Double, minY As Double, maxX As Double, maxY As Double) As String
      Return "(" & Fmt(minX) & "," & Fmt(minY) & ")-(" & Fmt(maxX) & "," & Fmt(maxY) & ")"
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
  End Class

End Namespace
