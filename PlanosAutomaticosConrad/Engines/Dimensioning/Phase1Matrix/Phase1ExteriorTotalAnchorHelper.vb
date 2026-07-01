Option Strict Off

Imports System
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>Anclajes de cotas totales en aristas exteriores del bbox (p.ej. 240 mm, no pliegue 236).</summary>
  Public NotInheritable Class Phase1ExteriorTotalAnchorHelper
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
  End Class

End Namespace
