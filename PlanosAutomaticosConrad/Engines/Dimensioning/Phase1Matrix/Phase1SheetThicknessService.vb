Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>Espesor de chapa: distancia entre el par de líneas paralelas más cercanas en rango plausible.</summary>
  Public NotInheritable Class Phase1SheetThicknessService
  Private Const MinThicknessMeters As Double = 0.0008R
  Private Const MaxThicknessMeters As Double = 0.012R
  Private Const ParallelAngleTolerance As Double = 0.08R

  Private Sub New()
  End Sub

  Public Shared Function TryBuildThicknessSegment(view As SdkDimensionViewInfo,
                                                  role As Phase1ViewPlacementRole) As Phase1ChainSegment
    If view Is Nothing OrElse view.Geometry Is Nothing OrElse view.Geometry.Lines Is Nothing Then Return Nothing
    Dim lines = view.Geometry.Lines.Where(Function(l) l IsNot Nothing AndAlso l.Length > 0.0005R).ToList()
    If lines.Count < 2 Then Return Nothing

    Dim bestDistance = Double.MaxValue
    Dim best As Phase1ChainSegment = Nothing

    Dim horizontals = lines.Where(Function(l) IsHorizontal(l)).ToList()
    For i As Integer = 0 To horizontals.Count - 2
      For j As Integer = i + 1 To horizontals.Count - 1
        Dim dist = ParallelHorizontalDistanceMeters(horizontals(i), horizontals(j))
        If Not IsPlausibleThickness(dist) OrElse dist >= bestDistance Then Continue For
        Dim segment = TryMakeSegment(view, horizontals(i), horizontals(j), dist, isHorizontalPair:=True, role)
        If segment IsNot Nothing Then
          bestDistance = dist
          best = segment
        End If
      Next
    Next

    Dim verticals = lines.Where(Function(l) IsVertical(l)).ToList()
    For i As Integer = 0 To verticals.Count - 2
      For j As Integer = i + 1 To verticals.Count - 1
        Dim dist = ParallelVerticalDistanceMeters(verticals(i), verticals(j))
        If Not IsPlausibleThickness(dist) OrElse dist >= bestDistance Then Continue For
        Dim segment = TryMakeSegment(view, verticals(i), verticals(j), dist, isHorizontalPair:=False, role)
        If segment IsNot Nothing Then
          bestDistance = dist
          best = segment
        End If
      Next
    Next

    Return best
  End Function

  Private Shared Function IsPlausibleThickness(distanceMeters As Double) As Boolean
    Return Not Double.IsNaN(distanceMeters) AndAlso
           distanceMeters >= MinThicknessMeters AndAlso
           distanceMeters <= MaxThicknessMeters
  End Function

  Private Shared Function IsHorizontal(line As DrawingViewLineInfo) As Boolean
    Return String.Equals(line.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)
  End Function

  Private Shared Function IsVertical(line As DrawingViewLineInfo) As Boolean
    Return String.Equals(line.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)
  End Function

  Private Shared Function ParallelHorizontalDistanceMeters(lineA As DrawingViewLineInfo,
                                                           lineB As DrawingViewLineInfo) As Double
    Dim yA = Phase1HolePatternService.ResolveHorizontalLineModelY(lineA, pickMinY:=True)
    Dim yB = Phase1HolePatternService.ResolveHorizontalLineModelY(lineB, pickMinY:=False)
    If Double.IsNaN(yA) OrElse Double.IsNaN(yB) Then Return Double.NaN
    Return Math.Abs(yA - yB)
  End Function

  Private Shared Function ParallelVerticalDistanceMeters(lineA As DrawingViewLineInfo,
                                                         lineB As DrawingViewLineInfo) As Double
    Dim xA = Phase1HolePatternService.ResolveVerticalLineModelX(lineA, pickMinX:=True)
    Dim xB = Phase1HolePatternService.ResolveVerticalLineModelX(lineB, pickMinX:=False)
    If Double.IsNaN(xA) OrElse Double.IsNaN(xB) Then Return Double.NaN
    Return Math.Abs(xA - xB)
  End Function

  Private Shared Function TryMakeSegment(view As SdkDimensionViewInfo,
                                         lineA As DrawingViewLineInfo,
                                         lineB As DrawingViewLineInfo,
                                         distanceMeters As Double,
                                         isHorizontalPair As Boolean,
                                         role As Phase1ViewPlacementRole) As Phase1ChainSegment
    Dim anchorY = (lineA.MidY + lineB.MidY) * 0.5R
    Dim anchorX = (lineA.MidX + lineB.MidX) * 0.5R

  Dim ptA As SdkSheetPointTransformResult = Nothing
  Dim ptB As SdkSheetPointTransformResult = Nothing

    If isHorizontalPair Then
      Dim yA = Phase1HolePatternService.ResolveHorizontalLineModelY(lineA, pickMinY:=True)
      Dim yB = Phase1HolePatternService.ResolveHorizontalLineModelY(lineB, pickMinY:=False)
      Dim anchorXLine = Phase1HolePatternService.ResolveVerticalLineModelX(
          Phase1HolePatternService.FindExteriorVerticalLine(view, pickMinX:=True), pickMinX:=True)
      If Double.IsNaN(anchorXLine) Then anchorXLine = lineA.MidX
      ptA = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, anchorXLine, yA, view)
      ptB = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, anchorXLine, yB, view)
    Else
      Dim xA = Phase1HolePatternService.ResolveVerticalLineModelX(lineA, pickMinX:=True)
      Dim xB = Phase1HolePatternService.ResolveVerticalLineModelX(lineB, pickMinX:=False)
      Dim anchorYLine = Phase1HolePatternService.ResolveHorizontalLineModelY(
          Phase1HolePatternService.FindExteriorHorizontalLine(view, pickMinY:=True), pickMinY:=True)
      If Double.IsNaN(anchorYLine) Then anchorYLine = lineA.MidY
      ptA = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, xA, anchorYLine, view)
      ptB = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, xB, anchorYLine, view)
    End If

    If ptA Is Nothing OrElse ptB Is Nothing OrElse
       Not String.Equals(ptA.TransformStatus, "Ok", StringComparison.OrdinalIgnoreCase) OrElse
       Not String.Equals(ptB.TransformStatus, "Ok", StringComparison.OrdinalIgnoreCase) Then
      Return Nothing
    End If

    Return New Phase1ChainSegment With {
      .Label = If(isHorizontalPair, "THICKNESS_V", "THICKNESS_H"),
      .Axis = If(isHorizontalPair, "V", "H"),
      .Obj1 = lineA.Obj,
      .Obj2 = lineB.Obj,
      .SheetX1 = ptA.SheetX,
      .SheetY1 = ptA.SheetY,
      .SheetX2 = ptB.SheetX,
      .SheetY2 = ptB.SheetY,
      .ExpectedModel = distanceMeters,
      .PreferKeyPoints = True
    }
  End Function
  End Class

End Namespace
