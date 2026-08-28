Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>Anclajes de cotas totales en aristas exteriores del bbox (p.ej. 240 mm, no pliegue 236).</summary>
  Public NotInheritable Class Phase1ExteriorTotalAnchorHelper
    Private Const ExtremeToleranceRatio As Double = 0.03R

    Private Structure GeometrySample
      Public Obj As Object
      Public ViewX As Double
      Public ViewY As Double
    End Structure

    Public Class BboxTotalAnchors
      Public Property PointA As SdkSheetPointTransformResult
      Public Property PointB As SdkSheetPointTransformResult
      Public Property ObjectA As Object
      Public Property ObjectB As Object
    End Class

    Private Sub New()
    End Sub

    Public Shared Function NeedsExteriorVerticalAnchors(view As SdkDimensionViewInfo,
                                                        ptBottom As SdkSheetPointTransformResult,
                                                        ptTop As SdkSheetPointTransformResult,
                                                        verticalSpan As Double) As Boolean
      If Double.IsNaN(verticalSpan) Then Return False
      Dim anchorSpan = Phase1DimensionValueHelper.ComputeModelAnchorDistance(ptBottom, ptTop)
      If Double.IsNaN(anchorSpan) Then Return True
      Return anchorSpan < verticalSpan - 0.003R
    End Function

    Public Shared Function NeedsExteriorHorizontalAnchors(view As SdkDimensionViewInfo,
                                                          ptLeft As SdkSheetPointTransformResult,
                                                          ptRight As SdkSheetPointTransformResult,
                                                          horizontalSpan As Double) As Boolean
      If Double.IsNaN(horizontalSpan) Then Return False
      Dim anchorSpan = Phase1DimensionValueHelper.ComputeModelAnchorDistance(ptLeft, ptRight)
      If Double.IsNaN(anchorSpan) Then Return True
      Return anchorSpan < horizontalSpan - 0.003R OrElse anchorSpan > horizontalSpan + 0.003R
    End Function

    Public Shared Function TryBuildVerticalExteriorAnchors(view As SdkDimensionViewInfo,
                                                           ByRef ptBottom As SdkSheetPointTransformResult,
                                                           ByRef ptTop As SdkSheetPointTransformResult,
                                                           ByRef bottomLine As DrawingViewLineInfo,
                                                           ByRef topLine As DrawingViewLineInfo,
                                                           ByRef leftLine As DrawingViewLineInfo) As Boolean
      ptBottom = Nothing
      ptTop = Nothing
      bottomLine = Phase1HolePatternService.FindExteriorHorizontalLine(view, pickMinY:=True)
      topLine = Phase1HolePatternService.FindExteriorHorizontalLine(view, pickMinY:=False)
      leftLine = Phase1HolePatternService.FindExteriorVerticalLine(view, pickMinX:=True)
      If bottomLine Is Nothing OrElse topLine Is Nothing OrElse leftLine Is Nothing Then Return False

      Dim anchorX = Phase1HolePatternService.ResolveVerticalLineModelX(leftLine, pickMinX:=True)
      Dim bottomY = Phase1HolePatternService.ResolveHorizontalLineModelY(bottomLine, pickMinY:=True)
      Dim topY = Phase1HolePatternService.ResolveHorizontalLineModelY(topLine, pickMinY:=False)
      ptBottom = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, anchorX, bottomY, view)
      ptTop = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, anchorX, topY, view)
      Return ptBottom IsNot Nothing AndAlso ptTop IsNot Nothing AndAlso
             ptBottom.TransformStatus = "Ok" AndAlso ptTop.TransformStatus = "Ok"
    End Function

    Public Shared Function TryBuildHorizontalExteriorAnchors(view As SdkDimensionViewInfo,
                                                           ByRef ptLeft As SdkSheetPointTransformResult,
                                                           ByRef ptRight As SdkSheetPointTransformResult,
                                                           ByRef bottomLine As DrawingViewLineInfo,
                                                           ByRef leftLine As DrawingViewLineInfo,
                                                           ByRef rightLine As DrawingViewLineInfo) As Boolean
      ptLeft = Nothing
      ptRight = Nothing
      bottomLine = Phase1HolePatternService.FindExteriorHorizontalLine(view, pickMinY:=True)
      leftLine = Phase1HolePatternService.FindExteriorVerticalLine(view, pickMinX:=True)
      rightLine = Phase1HolePatternService.FindExteriorVerticalLine(view, pickMinX:=False)
      If bottomLine Is Nothing OrElse leftLine Is Nothing OrElse rightLine Is Nothing Then Return False

      Dim anchorY = Phase1HolePatternService.ResolveHorizontalLineModelY(bottomLine, pickMinY:=True)
      Dim leftX = Phase1HolePatternService.ResolveVerticalLineModelX(leftLine, pickMinX:=True)
      Dim rightX = Phase1HolePatternService.ResolveVerticalLineModelX(rightLine, pickMinX:=False)
      ptLeft = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, leftX, anchorY, view)
      ptRight = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, rightX, anchorY, view)
      Return ptLeft IsNot Nothing AndAlso ptRight IsNot Nothing AndAlso
             ptLeft.TransformStatus = "Ok" AndAlso ptRight.TransformStatus = "Ok"
    End Function

    ''' <summary>
    ''' Fallback para caras curvas sin lineas H/V en el bbox: extremos de silueta + envolvente RawBBox.
    ''' </summary>
    Public Shared Function TryBuildHorizontalBboxAnchors(view As SdkDimensionViewInfo,
                                                         ByRef anchors As BboxTotalAnchors) As Boolean
      anchors = Nothing
      If view Is Nothing OrElse Not HasUsableRawBBox(view) Then Return False

      Dim samples = CollectGeometrySamples(view)
      If samples.Count < 2 Then Return False

      Dim anchorY = view.RawBBoxMinY
      Dim leftSample = SelectHorizontalExtreme(samples, pickMinX:=True, anchorY)
      Dim rightSample = SelectHorizontalExtreme(samples, pickMinX:=False, anchorY)
      If leftSample.Obj Is Nothing OrElse rightSample.Obj Is Nothing Then Return False

      Dim ptLeft = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, leftSample.ViewX, leftSample.ViewY, view)
      Dim ptRight = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, rightSample.ViewX, rightSample.ViewY, view)
      If Not IsTransformOk(ptLeft) OrElse Not IsTransformOk(ptRight) Then Return False

      anchors = New BboxTotalAnchors With {
        .PointA = ptLeft,
        .PointB = ptRight,
        .ObjectA = leftSample.Obj,
        .ObjectB = rightSample.Obj
      }
      Return True
    End Function

    Public Shared Function TryBuildVerticalBboxAnchors(view As SdkDimensionViewInfo,
                                                       ByRef anchors As BboxTotalAnchors) As Boolean
      anchors = Nothing
      If view Is Nothing OrElse Not HasUsableRawBBox(view) Then Return False

      Dim samples = CollectGeometrySamples(view)
      If samples.Count < 2 Then Return False

      Dim anchorX = view.RawBBoxMinX
      Dim bottomSample = SelectVerticalExtreme(samples, pickMinY:=True, anchorX)
      Dim topSample = SelectVerticalExtreme(samples, pickMinY:=False, anchorX)
      If bottomSample.Obj Is Nothing OrElse topSample.Obj Is Nothing Then Return False

      Dim ptBottom = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, bottomSample.ViewX, bottomSample.ViewY, view)
      Dim ptTop = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, topSample.ViewX, topSample.ViewY, view)
      If Not IsTransformOk(ptBottom) OrElse Not IsTransformOk(ptTop) Then Return False

      anchors = New BboxTotalAnchors With {
        .PointA = ptBottom,
        .PointB = ptTop,
        .ObjectA = bottomSample.Obj,
        .ObjectB = topSample.Obj
      }
      Return True
    End Function

    Private Shared Function HasUsableRawBBox(view As SdkDimensionViewInfo) As Boolean
      Return Not Double.IsNaN(view.RawBBoxMinX) AndAlso Not Double.IsNaN(view.RawBBoxMaxX) AndAlso
             Not Double.IsNaN(view.RawBBoxMinY) AndAlso Not Double.IsNaN(view.RawBBoxMaxY) AndAlso
             Math.Abs(view.RawBBoxMaxX - view.RawBBoxMinX) > 0.001R AndAlso
             Math.Abs(view.RawBBoxMaxY - view.RawBBoxMinY) > 0.001R
    End Function

    Private Shared Function IsTransformOk(pt As SdkSheetPointTransformResult) As Boolean
      Return pt IsNot Nothing AndAlso String.Equals(pt.TransformStatus, "Ok", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function CollectGeometrySamples(view As SdkDimensionViewInfo) As List(Of GeometrySample)
      Dim output As New List(Of GeometrySample)()
      If view Is Nothing OrElse view.Geometry Is Nothing Then Return output

      If view.Geometry.Lines IsNot Nothing Then
        For Each line In view.Geometry.Lines
          If line Is Nothing OrElse line.Obj Is Nothing Then Continue For
          output.Add(New GeometrySample With {.Obj = line.Obj, .ViewX = line.ViewX1, .ViewY = line.ViewY1})
          output.Add(New GeometrySample With {.Obj = line.Obj, .ViewX = line.ViewX2, .ViewY = line.ViewY2})
        Next
      End If

      If view.Geometry.Arcs IsNot Nothing Then
        For Each arc In view.Geometry.Arcs
          If arc Is Nothing OrElse arc.Obj Is Nothing Then Continue For
          output.Add(New GeometrySample With {.Obj = arc.Obj, .ViewX = arc.ViewStartX, .ViewY = arc.ViewStartY})
          output.Add(New GeometrySample With {.Obj = arc.Obj, .ViewX = arc.ViewEndX, .ViewY = arc.ViewEndY})
          If Not Double.IsNaN(arc.ViewCenterX) AndAlso Not Double.IsNaN(arc.Radius) AndAlso arc.Radius > 0.0R Then
            output.Add(New GeometrySample With {.Obj = arc.Obj, .ViewX = arc.ViewCenterX - arc.Radius, .ViewY = arc.ViewCenterY})
            output.Add(New GeometrySample With {.Obj = arc.Obj, .ViewX = arc.ViewCenterX + arc.Radius, .ViewY = arc.ViewCenterY})
            output.Add(New GeometrySample With {.Obj = arc.Obj, .ViewX = arc.ViewCenterX, .ViewY = arc.ViewCenterY - arc.Radius})
            output.Add(New GeometrySample With {.Obj = arc.Obj, .ViewX = arc.ViewCenterX, .ViewY = arc.ViewCenterY + arc.Radius})
          End If
        Next
      End If

      Return output
    End Function

    Private Shared Function SelectHorizontalExtreme(samples As IList(Of GeometrySample),
                                                    pickMinX As Boolean,
                                                    anchorY As Double) As GeometrySample
      If samples Is Nothing OrElse samples.Count = 0 Then Return Nothing
      Dim minX = samples.Min(Function(s) s.ViewX)
      Dim maxX = samples.Max(Function(s) s.ViewX)
      Dim targetX = If(pickMinX, minX, maxX)
      Dim tol = Math.Max(Math.Abs(maxX - minX) * ExtremeToleranceRatio, 0.005R)
      Dim candidates = samples.Where(Function(s) Math.Abs(s.ViewX - targetX) <= tol).ToList()
      If candidates.Count = 0 Then Return Nothing
      Return candidates.OrderBy(Function(s) Math.Abs(s.ViewY - anchorY)).First()
    End Function

    Private Shared Function SelectVerticalExtreme(samples As IList(Of GeometrySample),
                                                  pickMinY As Boolean,
                                                  anchorX As Double) As GeometrySample
      If samples Is Nothing OrElse samples.Count = 0 Then Return Nothing
      Dim minY = samples.Min(Function(s) s.ViewY)
      Dim maxY = samples.Max(Function(s) s.ViewY)
      Dim targetY = If(pickMinY, minY, maxY)
      Dim tol = Math.Max(Math.Abs(maxY - minY) * ExtremeToleranceRatio, 0.005R)
      Dim candidates = samples.Where(Function(s) Math.Abs(s.ViewY - targetY) <= tol).ToList()
      If candidates.Count = 0 Then Return Nothing
      Return candidates.OrderBy(Function(s) Math.Abs(s.ViewX - anchorX)).First()
    End Function
  End Class

End Namespace
