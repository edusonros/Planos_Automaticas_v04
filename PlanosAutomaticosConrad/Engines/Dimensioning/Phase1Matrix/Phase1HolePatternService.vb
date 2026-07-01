Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  Public Class Phase1ChainSegment
    Public Property Label As String
    Public Property Axis As String
    Public Property Obj1 As Object
    Public Property Obj2 As Object
    Public Property SheetX1 As Double
    Public Property SheetY1 As Double
    Public Property SheetX2 As Double
    Public Property SheetY2 As Double
    Public Property ExpectedModel As Double
    Public Property PreferKeyPoints As Boolean = True
  End Class

  ''' <summary>
  ''' Regla 7: cadenas de localizacion de reparato de agujeros (vista principal y flat).
  ''' Expected en espacio modelo con distancia axis-aligned (|dX| o |dY|).
  ''' </summary>
  Public NotInheritable Class Phase1HolePatternService
    Private Const RowGroupTolerance As Double = 0.002R
    Private Const ColGroupTolerance As Double = 0.002R
    Private Const EdgeToleranceRatio As Double = 0.08R

    Private Sub New()
    End Sub

    Public Shared Function BuildHorizontalChain(view As SdkDimensionViewInfo,
                                                Optional preferTop As Boolean = True) As List(Of Phase1ChainSegment)
      Dim result As New List(Of Phase1ChainSegment)()
      If view Is Nothing OrElse view.Geometry Is Nothing OrElse view.Geometry.Circles Is Nothing Then Return result
      If view.Geometry.Circles.Count < 2 Then Return result

      Dim row = SelectHoleRow(view.Geometry.Circles, preferTop)
      If row Is Nothing OrElse row.Count < 2 Then Return result
      If Not preferTop Then
        Dim topRow = SelectHoleRow(view.Geometry.Circles, preferTop:=True)
        If topRow IsNot Nothing AndAlso topRow.Count >= 2 AndAlso
           Math.Abs(topRow(0).ViewCenterY - row(0).ViewCenterY) <= RowGroupTolerance Then
          Return result
        End If
      End If

      Dim leftLine = FindVerticalEdgeLine(view, pickMinX:=True)
      Dim rightLine = FindVerticalEdgeLine(view, pickMinX:=False)
      If leftLine Is Nothing OrElse rightLine Is Nothing Then Return result

      Dim ordered = row.OrderBy(Function(c) c.ViewCenterX).ToList()
      Dim chainY = ordered(0).ViewCenterY
      Dim leftX = VerticalLineModelX(leftLine, pickMinX:=True)
      Dim rightX = VerticalLineModelX(rightLine, pickMinX:=False)
      Dim labelPrefix = If(preferTop, "CHAIN_H", "CHAIN_H_BOT")

      Dim leftPt = BuildSheetPoint(view, leftLine, chainY, useLine:=True, pickMinX:=True)
      Dim rightPt = BuildSheetPoint(view, rightLine, chainY, useLine:=True, pickMinX:=False)
      Dim firstPt = BuildSheetPoint(view, ordered(0), chainY, useLine:=False, pickMinX:=False)
      Dim lastPt = BuildSheetPoint(view, ordered(ordered.Count - 1), chainY, useLine:=False, pickMinX:=False)

      If IsUsable(leftPt) AndAlso IsUsable(firstPt) Then
        result.Add(MakeSegment(labelPrefix & "_LEFT", "H", leftLine.Obj, ordered(0).Obj,
                               leftPt, firstPt,
                               Math.Abs(ordered(0).ViewCenterX - leftX),
                               preferKeyPoints:=False))
      End If

      For i As Integer = 0 To ordered.Count - 2
        Dim ptA = BuildSheetPoint(view, ordered(i), chainY, useLine:=False, pickMinX:=False)
        Dim ptB = BuildSheetPoint(view, ordered(i + 1), chainY, useLine:=False, pickMinX:=False)
        If IsUsable(ptA) AndAlso IsUsable(ptB) Then
          result.Add(MakeSegment(labelPrefix & "_" & (i + 1).ToString(CultureInfo.InvariantCulture), "H",
                                 ordered(i).Obj, ordered(i + 1).Obj, ptA, ptB,
                                 Math.Abs(ordered(i + 1).ViewCenterX - ordered(i).ViewCenterX),
                                 preferKeyPoints:=True))
        End If
      Next

      If IsUsable(lastPt) AndAlso IsUsable(rightPt) Then
        result.Add(MakeSegment(labelPrefix & "_RIGHT", "H", ordered(ordered.Count - 1).Obj, rightLine.Obj,
                               lastPt, rightPt,
                               Math.Abs(rightX - ordered(ordered.Count - 1).ViewCenterX),
                               preferKeyPoints:=False))
      End If

      Return result
    End Function

    Public Shared Function BuildVerticalChain(view As SdkDimensionViewInfo,
                                              Optional preferRightColumn As Boolean = False) As List(Of Phase1ChainSegment)
      Dim result As New List(Of Phase1ChainSegment)()
      If view Is Nothing OrElse view.Geometry Is Nothing OrElse view.Geometry.Circles Is Nothing Then Return result
      If view.Geometry.Circles.Count < 2 Then Return result

      Dim col = If(preferRightColumn, SelectHoleColumnRightmost(view.Geometry.Circles), SelectHoleColumn(view.Geometry.Circles))
      If col Is Nothing OrElse col.Count < 2 Then Return result
      If preferRightColumn Then
        Dim mainCol = SelectHoleColumn(view.Geometry.Circles)
        If mainCol IsNot Nothing AndAlso mainCol.Count >= 2 AndAlso
           Math.Abs(mainCol(0).ViewCenterX - col(0).ViewCenterX) <= ColGroupTolerance Then
          Return result
        End If
      End If

      Dim bottomLine = FindHorizontalEdgeLine(view, pickMinY:=True)
      Dim topLine = FindHorizontalEdgeLine(view, pickMinY:=False)
      If bottomLine Is Nothing OrElse topLine Is Nothing Then Return result

      Dim ordered = col.OrderByDescending(Function(c) c.ViewCenterY).ToList()
      Dim chainX = ordered(0).ViewCenterX
      Dim bottomY = HorizontalLineModelY(bottomLine, pickMinY:=True)
      Dim topY = HorizontalLineModelY(topLine, pickMinY:=False)
      Dim bottomHole = ordered(ordered.Count - 1)
      Dim topHole = ordered(0)
      Dim labelPrefix = If(preferRightColumn, "CHAIN_V_R", "CHAIN_V")

      Dim bottomPt = BuildSheetPoint(view, bottomLine, chainX, useLine:=True, pickMinX:=False, verticalLine:=False, pickMinY:=True)
      Dim topPt = BuildSheetPoint(view, topLine, chainX, useLine:=True, pickMinX:=False, verticalLine:=False, pickMinY:=False)
      Dim firstPt = BuildSheetPoint(view, topHole, chainX, useLine:=False, pickMinX:=False)
      Dim lastPt = BuildSheetPoint(view, bottomHole, chainX, useLine:=False, pickMinX:=False)

      If IsUsable(bottomPt) AndAlso IsUsable(lastPt) Then
        result.Add(MakeSegment(labelPrefix & "_BOTTOM", "V", bottomLine.Obj, bottomHole.Obj,
                               bottomPt, lastPt,
                               Math.Abs(bottomHole.ViewCenterY - bottomY),
                               preferKeyPoints:=False))
      End If

      For i As Integer = 0 To ordered.Count - 2
        Dim upperHole = ordered(i)
        Dim lowerHole = ordered(i + 1)
        Dim ptA = BuildSheetPoint(view, lowerHole, chainX, useLine:=False, pickMinX:=False)
        Dim ptB = BuildSheetPoint(view, upperHole, chainX, useLine:=False, pickMinX:=False)
        If IsUsable(ptA) AndAlso IsUsable(ptB) Then
          result.Add(MakeSegment(labelPrefix & "_" & (i + 1).ToString(CultureInfo.InvariantCulture), "V",
                                 lowerHole.Obj, upperHole.Obj, ptA, ptB,
                                 Math.Abs(upperHole.ViewCenterY - lowerHole.ViewCenterY),
                                 preferKeyPoints:=True))
        End If
      Next

      If IsUsable(firstPt) AndAlso IsUsable(topPt) Then
        result.Add(MakeSegment(labelPrefix & "_TOP", "V", topHole.Obj, topLine.Obj,
                               firstPt, topPt,
                               Math.Abs(topY - topHole.ViewCenterY),
                               preferKeyPoints:=False))
      End If

      Return result
    End Function

    Private Shared Function SelectHoleRow(circles As IList(Of DrawingViewCircleInfo), preferTop As Boolean) As List(Of DrawingViewCircleInfo)
      Dim groups = circles.GroupBy(Function(c) Math.Round(c.ViewCenterY / RowGroupTolerance) * RowGroupTolerance).ToList()
      If groups.Count = 0 Then Return Nothing
      Dim best = groups.OrderByDescending(Function(g) g.Count()).ThenByDescending(Function(g) If(preferTop, g.Key, -g.Key)).First()
      Return best.ToList()
    End Function

    Private Shared Function SelectHoleColumn(circles As IList(Of DrawingViewCircleInfo)) As List(Of DrawingViewCircleInfo)
      Dim groups = circles.GroupBy(Function(c) Math.Round(c.ViewCenterX / ColGroupTolerance) * ColGroupTolerance).ToList()
      If groups.Count = 0 Then Return Nothing
      Dim best = groups.OrderByDescending(Function(g) g.Count()).ThenBy(Function(g) g.Key).First()
      Return best.ToList()
    End Function

    Private Shared Function SelectHoleColumnRightmost(circles As IList(Of DrawingViewCircleInfo)) As List(Of DrawingViewCircleInfo)
      Dim groups = circles.GroupBy(Function(c) Math.Round(c.ViewCenterX / ColGroupTolerance) * ColGroupTolerance).ToList()
      If groups.Count = 0 Then Return Nothing
      If groups.Count = 1 Then Return Nothing
      Dim best = groups.OrderByDescending(Function(g) g.Count()).ThenByDescending(Function(g) g.Key).First()
      Return best.ToList()
    End Function

    Private Shared Function FindVerticalEdgeLine(view As SdkDimensionViewInfo, pickMinX As Boolean) As DrawingViewLineInfo
      If view.Geometry Is Nothing Then Return Nothing
      Dim targetX = If(pickMinX, view.RawBBoxMinX, view.RawBBoxMaxX)
      If Double.IsNaN(targetX) Then Return Nothing
      Dim tol = Math.Max(Math.Abs(view.RawBBoxMaxX - view.RawBBoxMinX) * EdgeToleranceRatio, 0.005R)
      Return view.Geometry.Lines.
        Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).
        OrderBy(Function(l) Math.Abs(VerticalLineModelX(l, pickMinX) - targetX)).
        FirstOrDefault(Function(l) Math.Abs(VerticalLineModelX(l, pickMinX) - targetX) <= tol)
    End Function

    Private Shared Function FindHorizontalEdgeLine(view As SdkDimensionViewInfo, pickMinY As Boolean) As DrawingViewLineInfo
      If view.Geometry Is Nothing Then Return Nothing
      Dim targetY = If(pickMinY, view.RawBBoxMinY, view.RawBBoxMaxY)
      If Double.IsNaN(targetY) Then Return Nothing
      Dim tol = Math.Max(Math.Abs(view.RawBBoxMaxY - view.RawBBoxMinY) * EdgeToleranceRatio, 0.005R)
      Return view.Geometry.Lines.
        Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).
        OrderBy(Function(l) Math.Abs(HorizontalLineModelY(l, pickMinY) - targetY)).
        FirstOrDefault(Function(l) Math.Abs(HorizontalLineModelY(l, pickMinY) - targetY) <= tol)
    End Function

    Private Shared Function VerticalLineModelX(line As DrawingViewLineInfo, pickMinX As Boolean) As Double
      If line Is Nothing Then Return Double.NaN
      Dim avg = (line.ViewX1 + line.ViewX2) * 0.5R
      Return If(pickMinX, Math.Min(Math.Min(line.ViewX1, line.ViewX2), avg), Math.Max(Math.Max(line.ViewX1, line.ViewX2), avg))
    End Function

    Private Shared Function HorizontalLineModelY(line As DrawingViewLineInfo, pickMinY As Boolean) As Double
      If line Is Nothing Then Return Double.NaN
      Dim avg = (line.ViewY1 + line.ViewY2) * 0.5R
      Return If(pickMinY, Math.Min(Math.Min(line.ViewY1, line.ViewY2), avg), Math.Max(Math.Max(line.ViewY1, line.ViewY2), avg))
    End Function

    Private Shared Function BuildSheetPoint(view As SdkDimensionViewInfo,
                                            target As Object,
                                            axisCoord As Double,
                                            useLine As Boolean,
                                            pickMinX As Boolean,
                                            Optional verticalLine As Boolean = True,
                                            Optional pickMinY As Boolean = True) As SdkSheetPointTransformResult
      If useLine Then
        Dim line = TryCast(target, DrawingViewLineInfo)
        If line Is Nothing Then Return Nothing
        Dim vx As Double
        Dim vy As Double
        If verticalLine Then
          ' Arista vertical: X fijo de la linea, Y al nivel del agujero/fila.
          vx = VerticalLineModelX(line, pickMinX)
          vy = axisCoord
        Else
          ' Arista horizontal: Y fijo de la linea, X al nivel del agujero/columna.
          vx = axisCoord
          vy = HorizontalLineModelY(line, pickMinY)
        End If
        Return SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, vx, vy, view)
      End If

      Dim circle = TryCast(target, DrawingViewCircleInfo)
      If circle Is Nothing Then Return Nothing
      Return SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, circle.ViewCenterX, circle.ViewCenterY, view)
    End Function

    Private Shared Function MakeSegment(label As String,
                                        axis As String,
                                        obj1 As Object,
                                        obj2 As Object,
                                        ptA As SdkSheetPointTransformResult,
                                        ptB As SdkSheetPointTransformResult,
                                        expectedModel As Double,
                                        preferKeyPoints As Boolean) As Phase1ChainSegment
      Return New Phase1ChainSegment With {
        .Label = label,
        .Axis = axis,
        .Obj1 = obj1,
        .Obj2 = obj2,
        .SheetX1 = ptA.SheetX,
        .SheetY1 = ptA.SheetY,
        .SheetX2 = ptB.SheetX,
        .SheetY2 = ptB.SheetY,
        .ExpectedModel = expectedModel,
        .PreferKeyPoints = preferKeyPoints
      }
    End Function

    Private Shared Function IsUsable(pt As SdkSheetPointTransformResult) As Boolean
      Return pt IsNot Nothing AndAlso String.Equals(pt.TransformStatus, "Ok", StringComparison.OrdinalIgnoreCase)
    End Function

    Public Shared Function FindExteriorVerticalLine(view As SdkDimensionViewInfo, pickMinX As Boolean) As DrawingViewLineInfo
      Return FindVerticalEdgeLine(view, pickMinX)
    End Function

    Public Shared Function FindExteriorHorizontalLine(view As SdkDimensionViewInfo, pickMinY As Boolean) As DrawingViewLineInfo
      Return FindHorizontalEdgeLine(view, pickMinY)
    End Function

    Public Shared Function ResolveVerticalLineModelX(line As DrawingViewLineInfo, pickMinX As Boolean) As Double
      Return VerticalLineModelX(line, pickMinX)
    End Function

    Public Shared Function ResolveHorizontalLineModelY(line As DrawingViewLineInfo, pickMinY As Boolean) As Double
      Return HorizontalLineModelY(line, pickMinY)
    End Function
  End Class

End Namespace
