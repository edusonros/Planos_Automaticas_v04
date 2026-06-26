Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

Namespace GeometryStudy

    Public NotInheritable Class DrawingViewIntersectionDetector
        Private Sub New()
        End Sub

        Public Shared Function BuildGeometryElements(dftPath As String,
                                                     sheetName As String,
                                                     view As IntersectionStudyViewRecord,
                                                     logger As AppLogger) As List(Of IntersectionStudyGeometryElement)
            Dim result As New List(Of IntersectionStudyGeometryElement)()
            If view Is Nothing OrElse view.GeometryInfo Is Nothing Then Return result

            Dim idx As Integer = 1
            For Each line In view.GeometryInfo.Lines
                result.Add(New IntersectionStudyGeometryElement With {
                    .ElementId = "L" & idx.ToString(CultureInfo.InvariantCulture),
                    .DftPath = dftPath,
                    .SheetName = sheetName,
                    .ViewIndex = view.ViewIndex,
                    .ViewName = view.ViewName,
                    .ViewType = view.ViewType.ToString(),
                    .ElementType = IntersectionElementType.Line,
                    .SourceObject = line.Obj,
                    .SourceIndex = line.Index,
                    .RawX1 = line.ViewX1,
                    .RawY1 = line.ViewY1,
                    .RawX2 = line.ViewX2,
                    .RawY2 = line.ViewY2,
                    .SheetX1 = line.X1,
                    .SheetY1 = line.Y1,
                    .SheetX2 = line.X2,
                    .SheetY2 = line.Y2,
                    .MinX = Math.Min(line.X1, line.X2),
                    .MinY = Math.Min(line.Y1, line.Y2),
                    .MaxX = Math.Max(line.X1, line.X2),
                    .MaxY = Math.Max(line.Y1, line.Y2),
                    .Length = line.Length,
                    .Orientation = ParseOrientation(line.Orientation),
                    .IsOuterLike = IsOuterLikeLine(line, view.GeometryInfo),
                    .HasValidReference = True
                })
                idx += 1
            Next

            idx = 1
            For Each circle In view.GeometryInfo.Circles
                result.Add(New IntersectionStudyGeometryElement With {
                    .ElementId = "C" & idx.ToString(CultureInfo.InvariantCulture),
                    .DftPath = dftPath,
                    .SheetName = sheetName,
                    .ViewIndex = view.ViewIndex,
                    .ViewName = view.ViewName,
                    .ViewType = view.ViewType.ToString(),
                    .ElementType = IntersectionElementType.Circle,
                    .SourceObject = circle.Obj,
                    .SourceIndex = circle.Index,
                    .CenterRawX = circle.ViewCenterX,
                    .CenterRawY = circle.ViewCenterY,
                    .CenterSheetX = circle.CenterX,
                    .CenterSheetY = circle.CenterY,
                    .Radius = circle.Radius,
                    .MinX = circle.CenterX - circle.Radius,
                    .MinY = circle.CenterY - circle.Radius,
                    .MaxX = circle.CenterX + circle.Radius,
                    .MaxY = circle.CenterY + circle.Radius,
                    .Orientation = IntersectionOrientation.Circle,
                    .IsHoleLike = True,
                    .HasValidReference = True
                })
                idx += 1
            Next

            idx = 1
            For Each arc In view.GeometryInfo.Arcs
                result.Add(New IntersectionStudyGeometryElement With {
                    .ElementId = "A" & idx.ToString(CultureInfo.InvariantCulture),
                    .DftPath = dftPath,
                    .SheetName = sheetName,
                    .ViewIndex = view.ViewIndex,
                    .ViewName = view.ViewName,
                    .ViewType = view.ViewType.ToString(),
                    .ElementType = IntersectionElementType.Arc,
                    .SourceObject = arc.Obj,
                    .SourceIndex = arc.Index,
                    .RawX1 = arc.ViewStartX,
                    .RawY1 = arc.ViewStartY,
                    .RawX2 = arc.ViewEndX,
                    .RawY2 = arc.ViewEndY,
                    .SheetX1 = arc.StartX,
                    .SheetY1 = arc.StartY,
                    .SheetX2 = arc.EndX,
                    .SheetY2 = arc.EndY,
                    .CenterRawX = arc.ViewCenterX,
                    .CenterRawY = arc.ViewCenterY,
                    .CenterSheetX = arc.CenterX,
                    .CenterSheetY = arc.CenterY,
                    .Radius = arc.Radius,
                    .MinX = Math.Min(Math.Min(arc.StartX, arc.EndX), arc.CenterX - arc.Radius),
                    .MinY = Math.Min(Math.Min(arc.StartY, arc.EndY), arc.CenterY - arc.Radius),
                    .MaxX = Math.Max(Math.Max(arc.StartX, arc.EndX), arc.CenterX + arc.Radius),
                    .MaxY = Math.Max(Math.Max(arc.StartY, arc.EndY), arc.CenterY + arc.Radius),
                    .Orientation = IntersectionOrientation.Arc,
                    .HasValidReference = True
                })
                idx += 1
            Next

            Dim ellipses As Object = Nothing
            Try : ellipses = CallByName(view.ViewObject, "DVEllipses2d", CallType.Get) : Catch : ellipses = Nothing : End Try
            Dim ellipseCount As Integer = SafeCount(ellipses)
            For i As Integer = 1 To ellipseCount
                Dim ellipseObj As Object = Nothing
                Try : ellipseObj = ellipses.Item(i) : Catch : ellipseObj = Nothing : End Try
                If ellipseObj Is Nothing Then Continue For
                Dim minX As Double = Double.NaN, minY As Double = Double.NaN, maxX As Double = Double.NaN, maxY As Double = Double.NaN
                If Not TryReadRange(ellipseObj, minX, minY, maxX, maxY) Then Continue For
                result.Add(New IntersectionStudyGeometryElement With {
                    .ElementId = "E" & i.ToString(CultureInfo.InvariantCulture),
                    .DftPath = dftPath,
                    .SheetName = sheetName,
                    .ViewIndex = view.ViewIndex,
                    .ViewName = view.ViewName,
                    .ViewType = view.ViewType.ToString(),
                    .ElementType = IntersectionElementType.Ellipse,
                    .SourceObject = ellipseObj,
                    .SourceIndex = i,
                    .MinX = minX,
                    .MinY = minY,
                    .MaxX = maxX,
                    .MaxY = maxY,
                    .CenterSheetX = (minX + maxX) * 0.5R,
                    .CenterSheetY = (minY + maxY) * 0.5R,
                    .Orientation = IntersectionOrientation.Unknown
                })
            Next

            logger?.Log("[INTERSECT][GEOM_SCAN] view=" & view.ViewName & " elements=" & result.Count.ToString(CultureInfo.InvariantCulture))
            Return result
        End Function

        Public Shared Function DetectIntersections(view As IntersectionStudyViewRecord,
                                                   tolerance As Double,
                                                   logger As AppLogger) As List(Of IntersectionStudyIntersection)
            Dim result As New List(Of IntersectionStudyIntersection)()
            If view Is Nothing OrElse view.GeometryElements Is Nothing Then Return result

            Dim nextId As Integer = 1
            For i As Integer = 0 To view.GeometryElements.Count - 1
                For j As Integer = i + 1 To view.GeometryElements.Count - 1
                    Dim a = view.GeometryElements(i)
                    Dim b = view.GeometryElements(j)
                    logger?.Log("[INTERSECT][TRY_PAIR] view=" & view.ViewName & " a=" & a.ElementId & " b=" & b.ElementId)
                    result.AddRange(DetectPair(view, a, b, tolerance, nextId, logger))
                    nextId = result.Count + 1
                Next
            Next

            Return Deduplicate(result, tolerance, logger)
        End Function

        Public Shared Function DetectRectangles(view As IntersectionStudyViewRecord,
                                                tolerance As Double,
                                                logger As AppLogger) As List(Of IntersectionStudyRectangle)
            Dim result As New List(Of IntersectionStudyRectangle)()
            If view Is Nothing OrElse view.GeometryElements Is Nothing Then Return result

            Dim horizontal = view.GeometryElements.Where(Function(e) e.ElementType = IntersectionElementType.Line AndAlso e.Orientation = IntersectionOrientation.Horizontal).OrderByDescending(Function(e) e.Length).ToList()
            Dim vertical = view.GeometryElements.Where(Function(e) e.ElementType = IntersectionElementType.Line AndAlso e.Orientation = IntersectionOrientation.Vertical).OrderByDescending(Function(e) e.Length).ToList()
            If horizontal.Count < 2 OrElse vertical.Count < 2 Then Return result

            Dim rectId As Integer = 1
            For hi As Integer = 0 To Math.Min(horizontal.Count - 1, 7)
                For hj As Integer = hi + 1 To Math.Min(horizontal.Count - 1, 8)
                    Dim top = If(horizontal(hi).CenterSheetY >= horizontal(hj).CenterSheetY, horizontal(hi), horizontal(hj))
                    Dim bottom = If(top Is horizontal(hi), horizontal(hj), horizontal(hi))
                    For vi As Integer = 0 To Math.Min(vertical.Count - 1, 7)
                        For vj As Integer = vi + 1 To Math.Min(vertical.Count - 1, 8)
                            Dim leftLine = If(vertical(vi).CenterSheetX <= vertical(vj).CenterSheetX, vertical(vi), vertical(vj))
                            Dim rightLine = If(leftLine Is vertical(vi), vertical(vj), vertical(vi))

                            Dim tl = FindBestIntersection(view.Intersections, top.ElementId, leftLine.ElementId)
                            Dim tr = FindBestIntersection(view.Intersections, top.ElementId, rightLine.ElementId)
                            Dim bl = FindBestIntersection(view.Intersections, bottom.ElementId, leftLine.ElementId)
                            Dim br = FindBestIntersection(view.Intersections, bottom.ElementId, rightLine.ElementId)
                            If tl Is Nothing OrElse tr Is Nothing OrElse bl Is Nothing OrElse br Is Nothing Then Continue For

                            Dim width = Math.Abs(tr.SheetX - tl.SheetX)
                            Dim height = Math.Abs(tl.SheetY - bl.SheetY)
                            If width <= tolerance OrElse height <= tolerance Then Continue For

                            Dim rect As New IntersectionStudyRectangle With {
                                .DftPath = view.DftPath,
                                .SheetName = view.SheetName,
                                .ViewIndex = view.ViewIndex,
                                .ViewName = view.ViewName,
                                .ViewType = view.ViewType.ToString(),
                                .RectangleId = "R" & rectId.ToString(CultureInfo.InvariantCulture),
                                .TopLeftIntersectionId = tl.IntersectionId,
                                .TopRightIntersectionId = tr.IntersectionId,
                                .BottomLeftIntersectionId = bl.IntersectionId,
                                .BottomRightIntersectionId = br.IntersectionId,
                                .Width = width,
                                .Height = height,
                                .Area = width * height,
                                .RequiresExtension = tl.RequiresExtensionA OrElse tl.RequiresExtensionB OrElse tr.RequiresExtensionA OrElse tr.RequiresExtensionB OrElse bl.RequiresExtensionA OrElse bl.RequiresExtensionB OrElse br.RequiresExtensionA OrElse br.RequiresExtensionB,
                                .IsClosedPhysically = (tl.Quality = IntersectionQuality.High AndAlso tr.Quality = IntersectionQuality.High AndAlso bl.Quality = IntersectionQuality.High AndAlso br.Quality = IntersectionQuality.High)
                            }
                            rect.RectangleType = DrawingViewIntersectionClassifier.ClassifyRectangleType(rect)
                            rect.Quality = DrawingViewIntersectionClassifier.ClassifyRectangleQuality(rect)
                            If Not ExistsRectangle(result, rect, tolerance) Then
                                result.Add(rect)
                                rectId += 1
                                logger?.Log("[INTERSECT][RECTANGLE] view=" & view.ViewName & " rect=" & rect.RectangleId & " type=" & rect.RectangleType)
                            End If
                        Next
                    Next
                Next
            Next

            Return result
        End Function

        Private Shared Function DetectPair(view As IntersectionStudyViewRecord,
                                           a As IntersectionStudyGeometryElement,
                                           b As IntersectionStudyGeometryElement,
                                           tolerance As Double,
                                           nextId As Integer,
                                           logger As AppLogger) As IEnumerable(Of IntersectionStudyIntersection)
            Dim list As New List(Of IntersectionStudyIntersection)()

            If a.ElementType = IntersectionElementType.Line AndAlso b.ElementType = IntersectionElementType.Line Then
                Dim parallel As Boolean = False
                Dim collinear As Boolean = False
                Dim x As Double = Double.NaN, y As Double = Double.NaN
                If TryLineLineIntersection(a, b, tolerance, x, y, parallel, collinear) Then
                    list.Add(BuildIntersection(view, a, b, nextId, x, y, tolerance, parallel, collinear))
                ElseIf parallel OrElse collinear Then
                    list.Add(BuildRejectedIntersection(view, a, b, nextId, tolerance, If(collinear, "COLLINEAR_OVERLAP", "PARALLEL_NO_INTERSECTION")))
                End If
            ElseIf (a.ElementType = IntersectionElementType.Line AndAlso b.ElementType = IntersectionElementType.Circle) OrElse
                   (a.ElementType = IntersectionElementType.Circle AndAlso b.ElementType = IntersectionElementType.Line) Then
                Dim line = If(a.ElementType = IntersectionElementType.Line, a, b)
                Dim circle = If(a.ElementType = IntersectionElementType.Circle, a, b)
                For Each pt In IntersectLineCircle(line, circle, tolerance)
                    list.Add(BuildCurveIntersection(view, line, circle, nextId + list.Count, pt.Item1, pt.Item2, tolerance, "CIRCLE_LINE_INTERSECTION"))
                Next
            ElseIf (a.ElementType = IntersectionElementType.Line AndAlso b.ElementType = IntersectionElementType.Arc) OrElse
                   (a.ElementType = IntersectionElementType.Arc AndAlso b.ElementType = IntersectionElementType.Line) Then
                Dim line = If(a.ElementType = IntersectionElementType.Line, a, b)
                Dim arc = If(a.ElementType = IntersectionElementType.Arc, a, b)
                For Each pt In IntersectLineCircle(line, arc, tolerance)
                    If PointOnArc(arc, pt.Item1, pt.Item2, tolerance) Then
                        list.Add(BuildCurveIntersection(view, line, arc, nextId + list.Count, pt.Item1, pt.Item2, tolerance, "ARC_LINE_INTERSECTION"))
                    End If
                Next
            ElseIf a.ElementType = IntersectionElementType.Circle AndAlso b.ElementType = IntersectionElementType.Circle Then
                For Each pt In IntersectCircleCircle(a, b, tolerance)
                    list.Add(BuildCurveIntersection(view, a, b, nextId + list.Count, pt.Item1, pt.Item2, tolerance, "CIRCLE_CIRCLE_INTERSECTION"))
                Next
            End If

            Return list
        End Function

        Private Shared Function BuildIntersection(view As IntersectionStudyViewRecord,
                                                  a As IntersectionStudyGeometryElement,
                                                  b As IntersectionStudyGeometryElement,
                                                  nextId As Integer,
                                                  x As Double,
                                                  y As Double,
                                                  tolerance As Double,
                                                  parallel As Boolean,
                                                  collinear As Boolean) As IntersectionStudyIntersection
            Dim insideA = PointInsideLineBounds(a, x, y, tolerance)
            Dim insideB = PointInsideLineBounds(b, x, y, tolerance)
            Dim distAStart = Distance(x, y, a.SheetX1, a.SheetY1)
            Dim distAEnd = Distance(x, y, a.SheetX2, a.SheetY2)
            Dim distBStart = Distance(x, y, b.SheetX1, b.SheetY1)
            Dim distBEnd = Distance(x, y, b.SheetX2, b.SheetY2)
            Dim nearEndpointA = Math.Min(distAStart, distAEnd) <= tolerance
            Dim nearEndpointB = Math.Min(distBStart, distBEnd) <= tolerance
            Dim iType = DrawingViewIntersectionClassifier.ClassifyIntersectionType(True, insideA, insideB, nearEndpointA, nearEndpointB, parallel, collinear)
            Dim quality = DrawingViewIntersectionClassifier.ClassifyIntersectionQuality(iType, "")

            Return New IntersectionStudyIntersection With {
                .DftPath = view.DftPath,
                .SheetName = view.SheetName,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType.ToString(),
                .IntersectionId = "I" & nextId.ToString(CultureInfo.InvariantCulture),
                .IntersectionType = iType,
                .Quality = quality,
                .Utility = DrawingViewIntersectionClassifier.ClassifyUtility(iType, a, b),
                .ElementAId = a.ElementId,
                .ElementAType = a.ElementType.ToString().ToUpperInvariant(),
                .ElementBId = b.ElementId,
                .ElementBType = b.ElementType.ToString().ToUpperInvariant(),
                .RawX = x,
                .RawY = y,
                .SheetX = x,
                .SheetY = y,
                .InsideSegmentA = insideA,
                .InsideSegmentB = insideB,
                .RequiresExtensionA = Not insideA,
                .RequiresExtensionB = Not insideB,
                .DistanceToElementAStart = distAStart,
                .DistanceToElementAEnd = distAEnd,
                .DistanceToElementBStart = distBStart,
                .DistanceToElementBEnd = distBEnd,
                .ToleranceUsed = tolerance,
                .SourceA = a,
                .SourceB = b
            }
        End Function

        Private Shared Function BuildCurveIntersection(view As IntersectionStudyViewRecord,
                                                       a As IntersectionStudyGeometryElement,
                                                       b As IntersectionStudyGeometryElement,
                                                       nextId As Integer,
                                                       x As Double,
                                                       y As Double,
                                                       tolerance As Double,
                                                       intersectionType As String) As IntersectionStudyIntersection
            Dim reject As String = If(Double.IsNaN(x) OrElse Double.IsNaN(y), "NUMERICALLY_UNSTABLE", "")
            Return New IntersectionStudyIntersection With {
                .DftPath = view.DftPath,
                .SheetName = view.SheetName,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType.ToString(),
                .IntersectionId = "I" & nextId.ToString(CultureInfo.InvariantCulture),
                .IntersectionType = intersectionType,
                .Quality = DrawingViewIntersectionClassifier.ClassifyIntersectionQuality(intersectionType, reject),
                .Utility = DrawingViewIntersectionClassifier.ClassifyUtility(intersectionType, a, b),
                .ElementAId = a.ElementId,
                .ElementAType = a.ElementType.ToString().ToUpperInvariant(),
                .ElementBId = b.ElementId,
                .ElementBType = b.ElementType.ToString().ToUpperInvariant(),
                .RawX = x,
                .RawY = y,
                .SheetX = x,
                .SheetY = y,
                .InsideSegmentA = True,
                .InsideSegmentB = True,
                .ToleranceUsed = tolerance,
                .RejectReason = reject,
                .SourceA = a,
                .SourceB = b
            }
        End Function

        Private Shared Function BuildRejectedIntersection(view As IntersectionStudyViewRecord,
                                                          a As IntersectionStudyGeometryElement,
                                                          b As IntersectionStudyGeometryElement,
                                                          nextId As Integer,
                                                          tolerance As Double,
                                                          reason As String) As IntersectionStudyIntersection
            Return New IntersectionStudyIntersection With {
                .DftPath = view.DftPath,
                .SheetName = view.SheetName,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType.ToString(),
                .IntersectionId = "I" & nextId.ToString(CultureInfo.InvariantCulture),
                .IntersectionType = reason,
                .Quality = IntersectionQuality.Rejected,
                .Utility = "NO_DIMENSION_USE",
                .ElementAId = a.ElementId,
                .ElementAType = a.ElementType.ToString().ToUpperInvariant(),
                .ElementBId = b.ElementId,
                .ElementBType = b.ElementType.ToString().ToUpperInvariant(),
                .RawX = Double.NaN,
                .RawY = Double.NaN,
                .SheetX = Double.NaN,
                .SheetY = Double.NaN,
                .ToleranceUsed = tolerance,
                .RejectReason = reason,
                .SourceA = a,
                .SourceB = b
            }
        End Function

        Private Shared Function Deduplicate(items As IEnumerable(Of IntersectionStudyIntersection),
                                            tolerance As Double,
                                            logger As AppLogger) As List(Of IntersectionStudyIntersection)
            Dim result As New List(Of IntersectionStudyIntersection)()
            For Each item In items
                If item Is Nothing Then Continue For
                Dim duplicate = result.FirstOrDefault(Function(existing) Not Double.IsNaN(existing.SheetX) AndAlso Not Double.IsNaN(item.SheetX) AndAlso Distance(existing.SheetX, existing.SheetY, item.SheetX, item.SheetY) <= tolerance AndAlso
                                                                  ((existing.ElementAId = item.ElementAId AndAlso existing.ElementBId = item.ElementBId) OrElse (existing.ElementAId = item.ElementBId AndAlso existing.ElementBId = item.ElementAId)))
                If duplicate Is Nothing Then
                    result.Add(item)
                    logger?.Log("[INTERSECT][FOUND] id=" & item.IntersectionId & " type=" & item.IntersectionType)
                Else
                    logger?.Log("[INTERSECT][DEDUP] keep=" & duplicate.IntersectionId & " drop=" & item.IntersectionId)
                End If
            Next
            Return result
        End Function

        Private Shared Function TryLineLineIntersection(a As IntersectionStudyGeometryElement,
                                                        b As IntersectionStudyGeometryElement,
                                                        tolerance As Double,
                                                        ByRef x As Double,
                                                        ByRef y As Double,
                                                        ByRef parallel As Boolean,
                                                        ByRef collinear As Boolean) As Boolean
            x = Double.NaN : y = Double.NaN
            parallel = False : collinear = False

            Dim x1 = a.SheetX1, y1 = a.SheetY1, x2 = a.SheetX2, y2 = a.SheetY2
            Dim x3 = b.SheetX1, y3 = b.SheetY1, x4 = b.SheetX2, y4 = b.SheetY2
            Dim denom = ((x1 - x2) * (y3 - y4)) - ((y1 - y2) * (x3 - x4))
            If Math.Abs(denom) <= tolerance Then
                parallel = True
                collinear = Math.Abs(Cross(x2 - x1, y2 - y1, x3 - x1, y3 - y1)) <= tolerance
                Return False
            End If

            Dim det1 = (x1 * y2) - (y1 * x2)
            Dim det2 = (x3 * y4) - (y3 * x4)
            x = ((det1 * (x3 - x4)) - ((x1 - x2) * det2)) / denom
            y = ((det1 * (y3 - y4)) - ((y1 - y2) * det2)) / denom
            Return Not (Double.IsNaN(x) OrElse Double.IsNaN(y) OrElse Double.IsInfinity(x) OrElse Double.IsInfinity(y))
        End Function

        Private Shared Function IntersectLineCircle(line As IntersectionStudyGeometryElement,
                                                    circle As IntersectionStudyGeometryElement,
                                                    tolerance As Double) As IEnumerable(Of Tuple(Of Double, Double))
            Dim results As New List(Of Tuple(Of Double, Double))()
            Dim dx = line.SheetX2 - line.SheetX1
            Dim dy = line.SheetY2 - line.SheetY1
            Dim fx = line.SheetX1 - circle.CenterSheetX
            Dim fy = line.SheetY1 - circle.CenterSheetY

            Dim a = (dx * dx) + (dy * dy)
            Dim b = 2.0R * ((fx * dx) + (fy * dy))
            Dim c = (fx * fx) + (fy * fy) - (circle.Radius * circle.Radius)
            Dim disc = (b * b) - (4.0R * a * c)
            If disc < -tolerance Then Return results
            If disc < 0 Then disc = 0

            Dim sqrtDisc = Math.Sqrt(disc)
            Dim t1 = (-b - sqrtDisc) / (2.0R * a)
            Dim t2 = (-b + sqrtDisc) / (2.0R * a)

            results.Add(Tuple.Create(line.SheetX1 + (t1 * dx), line.SheetY1 + (t1 * dy)))
            If Math.Abs(t2 - t1) > tolerance Then
                results.Add(Tuple.Create(line.SheetX1 + (t2 * dx), line.SheetY1 + (t2 * dy)))
            End If
            Return results
        End Function

        Private Shared Function IntersectCircleCircle(a As IntersectionStudyGeometryElement,
                                                      b As IntersectionStudyGeometryElement,
                                                      tolerance As Double) As IEnumerable(Of Tuple(Of Double, Double))
            Dim results As New List(Of Tuple(Of Double, Double))()
            Dim dx = b.CenterSheetX - a.CenterSheetX
            Dim dy = b.CenterSheetY - a.CenterSheetY
            Dim d = Math.Sqrt((dx * dx) + (dy * dy))
            If d <= tolerance Then Return results
            If d > (a.Radius + b.Radius + tolerance) Then Return results
            If d < Math.Abs(a.Radius - b.Radius) - tolerance Then Return results

            Dim aa = ((a.Radius * a.Radius) - (b.Radius * b.Radius) + (d * d)) / (2.0R * d)
            Dim h2 = (a.Radius * a.Radius) - (aa * aa)
            If h2 < -tolerance Then Return results
            If h2 < 0 Then h2 = 0
            Dim h = Math.Sqrt(h2)
            Dim xm = a.CenterSheetX + (aa * dx / d)
            Dim ym = a.CenterSheetY + (aa * dy / d)
            Dim rx = -dy * (h / d)
            Dim ry = dx * (h / d)
            results.Add(Tuple.Create(xm + rx, ym + ry))
            If h > tolerance Then
                results.Add(Tuple.Create(xm - rx, ym - ry))
            End If
            Return results
        End Function

        Private Shared Function PointOnArc(arc As IntersectionStudyGeometryElement,
                                           x As Double,
                                           y As Double,
                                           tolerance As Double) As Boolean
            If arc Is Nothing Then Return False
            Dim startAngle = Math.Atan2(arc.SheetY1 - arc.CenterSheetY, arc.SheetX1 - arc.CenterSheetX)
            Dim endAngle = Math.Atan2(arc.SheetY2 - arc.CenterSheetY, arc.SheetX2 - arc.CenterSheetX)
            Dim testAngle = Math.Atan2(y - arc.CenterSheetY, x - arc.CenterSheetX)
            Return AngleWithinSweep(startAngle, endAngle, testAngle, tolerance)
        End Function

        Private Shared Function AngleWithinSweep(startAngle As Double,
                                                 endAngle As Double,
                                                 testAngle As Double,
                                                 tolerance As Double) As Boolean
            Dim s = NormalizeAngle(startAngle)
            Dim e = NormalizeAngle(endAngle)
            Dim t = NormalizeAngle(testAngle)
            If e < s Then e += (2.0R * Math.PI)
            If t < s Then t += (2.0R * Math.PI)
            Return t >= (s - tolerance) AndAlso t <= (e + tolerance)
        End Function

        Private Shared Function NormalizeAngle(value As Double) As Double
            Dim result = value
            While result < 0
                result += (2.0R * Math.PI)
            End While
            While result >= (2.0R * Math.PI)
                result -= (2.0R * Math.PI)
            End While
            Return result
        End Function

        Private Shared Function FindBestIntersection(items As IEnumerable(Of IntersectionStudyIntersection),
                                                     elementAId As String,
                                                     elementBId As String) As IntersectionStudyIntersection
            Return items.Where(Function(i) (i.ElementAId = elementAId AndAlso i.ElementBId = elementBId) OrElse (i.ElementAId = elementBId AndAlso i.ElementBId = elementAId)).
                OrderBy(Function(i) i.Quality).
                FirstOrDefault()
        End Function

        Private Shared Function ExistsRectangle(items As IEnumerable(Of IntersectionStudyRectangle),
                                                rect As IntersectionStudyRectangle,
                                                tolerance As Double) As Boolean
            Return items.Any(Function(existing) Math.Abs(existing.Width - rect.Width) <= tolerance AndAlso
                                                Math.Abs(existing.Height - rect.Height) <= tolerance AndAlso
                                                existing.RectangleType = rect.RectangleType)
        End Function

        Private Shared Function PointInsideLineBounds(line As IntersectionStudyGeometryElement,
                                                      x As Double,
                                                      y As Double,
                                                      tolerance As Double) As Boolean
            Return x >= (Math.Min(line.SheetX1, line.SheetX2) - tolerance) AndAlso
                   x <= (Math.Max(line.SheetX1, line.SheetX2) + tolerance) AndAlso
                   y >= (Math.Min(line.SheetY1, line.SheetY2) - tolerance) AndAlso
                   y <= (Math.Max(line.SheetY1, line.SheetY2) + tolerance)
        End Function

        Private Shared Function Distance(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As Double
            Dim dx = x2 - x1
            Dim dy = y2 - y1
            Return Math.Sqrt((dx * dx) + (dy * dy))
        End Function

        Private Shared Function Cross(ax As Double, ay As Double, bx As Double, by As Double) As Double
            Return (ax * by) - (ay * bx)
        End Function

        Private Shared Function ParseOrientation(value As String) As IntersectionOrientation
            Select Case If(value, "").ToLowerInvariant()
                Case "horizontal" : Return IntersectionOrientation.Horizontal
                Case "vertical" : Return IntersectionOrientation.Vertical
                Case "inclined" : Return IntersectionOrientation.Inclined
                Case Else : Return IntersectionOrientation.Unknown
            End Select
        End Function

        Private Shared Function IsOuterLikeLine(line As DrawingViewLineInfo, geom As DrawingViewGeometryInfo) As Boolean
            If line Is Nothing OrElse geom Is Nothing Then Return False
            Dim tol As Double = Math.Max(Math.Max(geom.Width, geom.Height) * 0.01R, 0.002R)
            Return Math.Abs(line.MidX - geom.MinX) <= tol OrElse
                   Math.Abs(line.MidX - geom.MaxX) <= tol OrElse
                   Math.Abs(line.MidY - geom.MinY) <= tol OrElse
                   Math.Abs(line.MidY - geom.MaxY) <= tol
        End Function

        Private Shared Function SafeCount(collection As Object) As Integer
            If collection Is Nothing Then Return 0
            Try
                Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return 0
            End Try
        End Function

        Private Shared Function TryReadRange(obj As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double) As Boolean
            minX = Double.NaN : minY = Double.NaN : maxX = Double.NaN : maxY = Double.NaN
            Try
                CallByName(obj, "Range", CallType.Method, minX, minY, maxX, maxY)
                Return True
            Catch
                Return False
            End Try
        End Function
    End Class

End Namespace
