Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

Namespace SdkMethodTests

    Public NotInheritable Class SdkIntersectionTestPlanner
        Private Sub New()
        End Sub

        Public Shared Function BuildRectangles(viewInfo As DrawingViewGeometryInfo,
                                               logger As AppLogger) As List(Of SdkRectangleCandidate)
            Dim result As New List(Of SdkRectangleCandidate)()
            If viewInfo Is Nothing OrElse viewInfo.Lines Is Nothing OrElse viewInfo.Lines.Count = 0 Then
                Return result
            End If

            Dim horizontal = viewInfo.Lines.
                Where(Function(l) l IsNot Nothing AndAlso String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).
                OrderByDescending(Function(l) l.Length).
                ToList()
            Dim vertical = viewInfo.Lines.
                Where(Function(l) l IsNot Nothing AndAlso String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).
                OrderByDescending(Function(l) l.Length).
                ToList()

            If horizontal.Count < 2 OrElse vertical.Count < 2 Then
                Return result
            End If

            Dim tol As Double = Math.Max(Math.Max(viewInfo.Width, viewInfo.Height) * 0.015R, 0.002R)
            Dim labelIndex As Integer = 1

            For i As Integer = 0 To Math.Min(horizontal.Count - 1, 7)
                For j As Integer = i + 1 To Math.Min(horizontal.Count - 1, 8)
                    Dim top = If(horizontal(i).MidY >= horizontal(j).MidY, horizontal(i), horizontal(j))
                    Dim bottom = If(top Is horizontal(i), horizontal(j), horizontal(i))
                    If Math.Abs(top.MidY - bottom.MidY) <= tol Then Continue For

                    For a As Integer = 0 To Math.Min(vertical.Count - 1, 7)
                        For b As Integer = a + 1 To Math.Min(vertical.Count - 1, 8)
                            Dim leftLine = If(vertical(a).MidX <= vertical(b).MidX, vertical(a), vertical(b))
                            Dim rightLine = If(leftLine Is vertical(a), vertical(b), vertical(a))
                            If Math.Abs(rightLine.MidX - leftLine.MidX) <= tol Then Continue For

                            Dim topLeft = BuildCorner("top_left", top, leftLine, tol)
                            Dim topRight = BuildCorner("top_right", top, rightLine, tol)
                            Dim bottomLeft = BuildCorner("bottom_left", bottom, leftLine, tol)
                            Dim bottomRight = BuildCorner("bottom_right", bottom, rightLine, tol)
                            If topLeft Is Nothing OrElse topRight Is Nothing OrElse bottomLeft Is Nothing OrElse bottomRight Is Nothing Then Continue For

                            Dim width As Double = Math.Abs(topRight.SheetX - topLeft.SheetX)
                            Dim height As Double = Math.Abs(topLeft.SheetY - bottomLeft.SheetY)
                            If width <= tol OrElse height <= tol Then Continue For

                            Dim rectangle As New SdkRectangleCandidate With {
                                .Label = "RECT_" & labelIndex.ToString(CultureInfo.InvariantCulture),
                                .TopLine = top,
                                .BottomLine = bottom,
                                .LeftLine = leftLine,
                                .RightLine = rightLine,
                                .TopLeft = topLeft,
                                .TopRight = topRight,
                                .BottomLeft = bottomLeft,
                                .BottomRight = bottomRight,
                                .Width = width,
                                .Height = height,
                                .Area = width * height,
                                .IsExteriorLike = IsExteriorLike(viewInfo, topLeft, bottomRight, tol)
                            }

                            If Not HasEquivalentRectangle(result, rectangle, tol) Then
                                labelIndex += 1
                                result.Add(rectangle)
                                logger?.Log("[SDKTEST][RECTANGLE_DETECT] view=" & viewInfo.ViewName &
                                            " label=" & rectangle.Label &
                                            " width=" & Fmt(width) &
                                            " height=" & Fmt(height) &
                                            " exterior=" & rectangle.IsExteriorLike.ToString())
                            End If
                        Next
                    Next
                Next
            Next

            Return result.
                OrderByDescending(Function(r) If(r.IsExteriorLike, 1, 0)).
                ThenByDescending(Function(r) r.Area).
                ToList()
        End Function

        Private Shared Function BuildCorner(name As String,
                                            horizontal As DrawingViewLineInfo,
                                            vertical As DrawingViewLineInfo,
                                            tol As Double) As SdkIntersectionCornerCandidate
            If horizontal Is Nothing OrElse vertical Is Nothing Then Return Nothing

            Dim sheetX As Double = vertical.MidX
            Dim sheetY As Double = horizontal.MidY
            Dim rawX As Double = (vertical.ViewX1 + vertical.ViewX2) * 0.5R
            Dim rawY As Double = (horizontal.ViewY1 + horizontal.ViewY2) * 0.5R
            Dim insideH = IsBetweenInclusive(sheetX, Math.Min(horizontal.X1, horizontal.X2), Math.Max(horizontal.X1, horizontal.X2), tol)
            Dim insideV = IsBetweenInclusive(sheetY, Math.Min(vertical.Y1, vertical.Y2), Math.Max(vertical.Y1, vertical.Y2), tol)
            Dim distH = Math.Min(Distance(sheetX, sheetY, horizontal.X1, horizontal.Y1), Distance(sheetX, sheetY, horizontal.X2, horizontal.Y2))
            Dim distV = Math.Min(Distance(sheetX, sheetY, vertical.X1, vertical.Y1), Distance(sheetX, sheetY, vertical.X2, vertical.Y2))

            Dim kind As String
            If insideH AndAlso insideV Then
                kind = "REAL_SEGMENT_INTERSECTION"
            ElseIf (insideH OrElse insideV) AndAlso (distH <= tol OrElse distV <= tol) Then
                kind = "NEAR_ENDPOINT_INTERSECTION"
            ElseIf Math.Min(distH, distV) <= tol * 2.0R Then
                kind = "EXTENDED_LINE_INTERSECTION"
            Else
                kind = "THEORETICAL_CORNER"
            End If

            Return New SdkIntersectionCornerCandidate With {
                .CornerName = name,
                .HorizontalLine = horizontal,
                .VerticalLine = vertical,
                .RawX = rawX,
                .RawY = rawY,
                .SheetX = sheetX,
                .SheetY = sheetY,
                .DistanceToHorizontalEndpoint = distH,
                .DistanceToVerticalEndpoint = distV,
                .FallsInsideHorizontalSegment = insideH,
                .FallsInsideVerticalSegment = insideV,
                .ToleranceUsed = tol,
                .IntersectionType = kind
            }
        End Function

        Private Shared Function IsExteriorLike(viewInfo As DrawingViewGeometryInfo,
                                               topLeft As SdkIntersectionCornerCandidate,
                                               bottomRight As SdkIntersectionCornerCandidate,
                                               tol As Double) As Boolean
            If viewInfo Is Nothing OrElse topLeft Is Nothing OrElse bottomRight Is Nothing Then Return False
            Return Math.Abs(topLeft.SheetX - viewInfo.MinX) <= tol * 2.0R AndAlso
                   Math.Abs(bottomRight.SheetX - viewInfo.MaxX) <= tol * 2.0R AndAlso
                   Math.Abs(bottomRight.SheetY - viewInfo.MinY) <= tol * 2.0R AndAlso
                   Math.Abs(topLeft.SheetY - viewInfo.MaxY) <= tol * 2.0R
        End Function

        Private Shared Function HasEquivalentRectangle(existing As IEnumerable(Of SdkRectangleCandidate),
                                                       candidate As SdkRectangleCandidate,
                                                       tol As Double) As Boolean
            Return existing.Any(Function(r) r IsNot Nothing AndAlso
                Math.Abs(r.Width - candidate.Width) <= tol AndAlso
                Math.Abs(r.Height - candidate.Height) <= tol AndAlso
                Math.Abs(r.TopLeft.SheetX - candidate.TopLeft.SheetX) <= tol AndAlso
                Math.Abs(r.TopLeft.SheetY - candidate.TopLeft.SheetY) <= tol)
        End Function

        Private Shared Function IsBetweenInclusive(value As Double, minValue As Double, maxValue As Double, tol As Double) As Boolean
            Return value >= (minValue - tol) AndAlso value <= (maxValue + tol)
        End Function

        Private Shared Function Distance(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As Double
            Dim dx = x2 - x1
            Dim dy = y2 - y1
            Return Math.Sqrt((dx * dx) + (dy * dy))
        End Function

        Private Shared Function Fmt(value As Double) As String
            If Double.IsNaN(value) Then Return "NaN"
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function
    End Class

End Namespace
