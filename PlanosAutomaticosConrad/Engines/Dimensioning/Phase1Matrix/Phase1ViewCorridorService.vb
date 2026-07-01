Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.GeometryStudy
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports SolidEdgeFrameworkSupport
Imports Dimension = SolidEdgeFrameworkSupport.Dimension

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Fase final: si una cota ya colocada solapa otra vista, mueve un poco las vistas secundarias.
  ''' No se usa durante la colocacion de cotas.
  ''' </summary>
  Public NotInheritable Class Phase1ViewCorridorService
    Private Const NudgeStep As Double = 0.012R
    Private Const ExtraMargin As Double = 0.003R
    Private Const MaxPasses As Integer = 10

    Private Sub New()
    End Sub

    Public Shared Sub AdjustViewsForAcceptedDimensions(allViews As IList(Of SdkDimensionViewInfo),
                                                       acceptedDimensions As IList(Of Dimension),
                                                       principalViewName As String,
                                                       logger As AppLogger)
      If Not Phase1PlacementPreferences.EnableViewCorridorAdjustment Then Return
      If allViews Is Nothing OrElse acceptedDimensions Is Nothing OrElse acceptedDimensions.Count = 0 Then Return

      logger?.Log("[PHASE1][CORRIDOR][POST] dims=" & acceptedDimensions.Count.ToString(CultureInfo.InvariantCulture))

      For pass As Integer = 1 To MaxPasses
        Dim movedAny As Boolean = False

        For Each dimObj In acceptedDimensions
          If dimObj Is Nothing Then Continue For

          Dim dMinX As Double, dMinY As Double, dMaxX As Double, dMaxY As Double
          If Not TryReadDimensionRange(dimObj, dMinX, dMinY, dMaxX, dMaxY) Then Continue For

          Dim sourceView = FindOwningView(dMinX, dMinY, dMaxX, dMaxY, allViews)
          Dim sourceName = If(sourceView Is Nothing, String.Empty, sourceView.ViewName)

          For Each blocker In allViews
            If Not IsMovableSecondary(blocker, sourceName, principalViewName) Then Continue For
            If Not RangesIntersect(dMinX, dMinY, dMaxX, dMaxY,
                                   blocker.SheetBBoxMinX, blocker.SheetBBoxMinY, blocker.SheetBBoxMaxX, blocker.SheetBBoxMaxY) Then
              Continue For
            End If

            Dim dx As Double = 0R
            Dim dy As Double = 0R
            ComputeNudgeAwayFromDimension(blocker, dMinX, dMinY, dMaxX, dMaxY, sourceView, dx, dy)
            If Math.Abs(dx) < 0.000001R AndAlso Math.Abs(dy) < 0.000001R Then Continue For

            If MoveViewByDelta(blocker.ViewObject, dx, dy, logger) Then
              movedAny = True
              logger?.Log("[PHASE1][CORRIDOR][NUDGE] pass=" & pass.ToString(CultureInfo.InvariantCulture) &
                          " dimView=" & sourceName &
                          " blocker=" & blocker.ViewName &
                          " dx=" & Fmt(dx) & " dy=" & Fmt(dy))
            End If
          Next
        Next

        If movedAny Then
          RefreshViewSheetBboxes(allViews, logger)
        Else
          logger?.Log("[PHASE1][CORRIDOR][POST][DONE] passes=" & pass.ToString(CultureInfo.InvariantCulture))
          Exit For
        End If
      Next
    End Sub

    Public Shared Sub RefreshViewSheetBboxes(views As IList(Of SdkDimensionViewInfo), logger As AppLogger)
      If views Is Nothing Then Return
      For Each view In views
        If view Is Nothing OrElse view.ViewObject Is Nothing Then Continue For
        Try
          Dim minX As Double = 0R, minY As Double = 0R, maxX As Double = 0R, maxY As Double = 0R
          CallByName(view.ViewObject, "Range", CallType.Method, minX, minY, maxX, maxY)
          view.SheetBBoxMinX = Math.Min(minX, maxX)
          view.SheetBBoxMinY = Math.Min(minY, maxY)
          view.SheetBBoxMaxX = Math.Max(minX, maxX)
          view.SheetBBoxMaxY = Math.Max(minY, maxY)

          Dim geom = DrawingViewGeometryExtractor.Extract(view.ViewObject, logger)
          view.Geometry = geom
          If geom IsNot Nothing Then
            geom.MinX = view.SheetBBoxMinX
            geom.MinY = view.SheetBBoxMinY
            geom.MaxX = view.SheetBBoxMaxX
            geom.MaxY = view.SheetBBoxMaxY
          End If
        Catch ex As Exception
          logger?.Warn("[PHASE1][CORRIDOR][REFRESH][WARN] view=" & view.ViewName & " " & ex.Message)
        End Try
      Next
    End Sub

    Private Shared Function IsMovableSecondary(view As SdkDimensionViewInfo,
                                               sourceViewName As String,
                                               principalViewName As String) As Boolean
      If view Is Nothing OrElse view.ViewObject Is Nothing Then Return False
      If view.IsIsometric Then Return False
      ' Nunca mover vistas acotables: arrastra cotas fuera de la hoja.
      If view.IsDimensionable Then Return False
      If String.Equals(view.ViewName, sourceViewName, StringComparison.OrdinalIgnoreCase) Then Return False
      If String.Equals(view.ViewName, principalViewName, StringComparison.OrdinalIgnoreCase) Then Return False
      Return True
    End Function

    Private Shared Function FindOwningView(dMinX As Double,
                                           dMinY As Double,
                                           dMaxX As Double,
                                           dMaxY As Double,
                                           allViews As IList(Of SdkDimensionViewInfo)) As SdkDimensionViewInfo
      Dim cx = (dMinX + dMaxX) * 0.5R
      Dim cy = (dMinY + dMaxY) * 0.5R
      Return allViews.
        Where(Function(v) v IsNot Nothing AndAlso Not Double.IsNaN(v.SheetBBoxMinX) AndAlso
                         cx >= v.SheetBBoxMinX - 0.002R AndAlso cx <= v.SheetBBoxMaxX + 0.002R AndAlso
                         cy >= v.SheetBBoxMinY - 0.002R AndAlso cy <= v.SheetBBoxMaxY + 0.002R).
        OrderByDescending(Function(v) (v.SheetBBoxMaxX - v.SheetBBoxMinX) * (v.SheetBBoxMaxY - v.SheetBBoxMinY)).
        FirstOrDefault()
    End Function

    Private Shared Sub ComputeNudgeAwayFromDimension(blocker As SdkDimensionViewInfo,
                                                     dMinX As Double,
                                                     dMinY As Double,
                                                     dMaxX As Double,
                                                     dMaxY As Double,
                                                     sourceView As SdkDimensionViewInfo,
                                                     ByRef dx As Double,
                                                     ByRef dy As Double)
      dx = 0R : dy = 0R
      Dim bMinX = blocker.SheetBBoxMinX
      Dim bMinY = blocker.SheetBBoxMinY
      Dim bMaxX = blocker.SheetBBoxMaxX
      Dim bMaxY = blocker.SheetBBoxMaxY

      Dim overlapX = Math.Max(0R, Math.Min(bMaxX, dMaxX) - Math.Max(bMinX, dMinX))
      Dim overlapY = Math.Max(0R, Math.Min(bMaxY, dMaxY) - Math.Max(bMinY, dMinY))
      If overlapX <= 0R AndAlso overlapY <= 0R Then Return

      Dim bCx = (bMinX + bMaxX) * 0.5R
      Dim bCy = (bMinY + bMaxY) * 0.5R
      Dim dCx = (dMinX + dMaxX) * 0.5R
      Dim dCy = (dMinY + dMaxY) * 0.5R

      If sourceView IsNot Nothing Then
        Dim sCx = (sourceView.SheetBBoxMinX + sourceView.SheetBBoxMaxX) * 0.5R
        Dim sCy = (sourceView.SheetBBoxMinY + sourceView.SheetBBoxMaxY) * 0.5R
        If bCx >= sCx Then dx = NudgeStep + overlapX * 0.5R + ExtraMargin Else dx = -(NudgeStep + overlapX * 0.5R + ExtraMargin)
        If bCy >= sCy Then dy = NudgeStep + overlapY * 0.5R + ExtraMargin Else dy = -(NudgeStep + overlapY * 0.5R + ExtraMargin)
        Return
      End If

      If overlapX >= overlapY Then
        dx = If(bCx >= dCx, NudgeStep + overlapX + ExtraMargin, -(NudgeStep + overlapX + ExtraMargin))
      Else
        dy = If(bCy >= dCy, NudgeStep + overlapY + ExtraMargin, -(NudgeStep + overlapY + ExtraMargin))
      End If
    End Sub

    Private Shared Function RangesIntersect(aMinX As Double, aMinY As Double, aMaxX As Double, aMaxY As Double,
                                            bMinX As Double, bMinY As Double, bMaxX As Double, bMaxY As Double) As Boolean
      Return Math.Max(aMinX, bMinX) <= Math.Min(aMaxX, bMaxX) AndAlso Math.Max(aMinY, bMinY) <= Math.Min(aMaxY, bMaxY)
    End Function

    Private Shared Function TryReadDimensionRange(dimObj As Dimension,
                                                  ByRef minX As Double,
                                                  ByRef minY As Double,
                                                  ByRef maxX As Double,
                                                  ByRef maxY As Double) As Boolean
      Return DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY)
    End Function

    Private Shared Function MoveViewByDelta(viewObj As Object, dx As Double, dy As Double, logger As AppLogger) As Boolean
      If viewObj Is Nothing Then Return False
      If Math.Abs(dx) < 0.0000001R AndAlso Math.Abs(dy) < 0.0000001R Then Return False
      Try
        Dim ox As Double = 0R
        Dim oy As Double = 0R
        CallByName(viewObj, "GetOrigin", CallType.Method, ox, oy)
        CallByName(viewObj, "SetOrigin", CallType.Method, ox + dx, oy + dy)
        Try
          Dim app = CallByName(viewObj, "Application", CallType.Get)
          CallByName(app, "DoIdle", CallType.Method)
        Catch
        End Try
        Return True
      Catch ex As Exception
        logger?.Warn("[PHASE1][CORRIDOR][MOVE][FAIL] " & ex.Message)
        Return False
      End Try
    End Function

    Private Shared Function Fmt(value As Double) As String
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
