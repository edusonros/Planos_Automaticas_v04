Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

Namespace GeometryStudy

    Public NotInheritable Class DrawingViewDimensionCandidateBuilder
        Private Sub New()
        End Sub

        Public Shared Function BuildCandidates(view As IntersectionStudyViewRecord,
                                               logger As AppLogger) As List(Of IntersectionStudyDimensionCandidate)
            Dim result As New List(Of IntersectionStudyDimensionCandidate)()
            If view Is Nothing Then Return result

            Dim nextId As Integer = 1

            For Each rect In view.Rectangles.OrderByDescending(Function(r) r.Quality = RectangleQuality.High).ThenByDescending(Function(r) r.Area)
                Dim tl = FindIntersection(view, rect.TopLeftIntersectionId)
                Dim tr = FindIntersection(view, rect.TopRightIntersectionId)
                Dim bl = FindIntersection(view, rect.BottomLeftIntersectionId)
                If tl Is Nothing OrElse tr Is Nothing OrElse bl Is Nothing Then Continue For

                result.Add(BuildCandidate(view, "OUTER_WIDTH", nextId, tl, tr, rect.Width, "HORIZONTAL", "AddDistanceIntersectionToIntersection", 10, "Ancho entre esquinas del rectangulo.", "Bajo", True))
                nextId += 1
                result.Add(BuildCandidate(view, "OUTER_HEIGHT", nextId, tl, bl, rect.Height, "VERTICAL", "AddDistanceIntersectionToIntersection", 11, "Alto entre esquinas del rectangulo.", "Bajo", True))
                nextId += 1
            Next

            Dim outerVertical = view.GeometryElements.Where(Function(e) e.ElementType = IntersectionElementType.Line AndAlso e.Orientation = IntersectionOrientation.Vertical AndAlso e.IsOuterLike).OrderBy(Function(e) e.CenterSheetX).ToList()
            Dim outerHorizontal = view.GeometryElements.Where(Function(e) e.ElementType = IntersectionElementType.Line AndAlso e.Orientation = IntersectionOrientation.Horizontal AndAlso e.IsOuterLike).OrderBy(Function(e) e.CenterSheetY).ToList()
            For Each circle In view.GeometryElements.Where(Function(e) e.ElementType = IntersectionElementType.Circle).ToList()
                If outerVertical.Count > 0 Then
                    Dim left = outerVertical.First()
                    result.Add(New IntersectionStudyDimensionCandidate With {
                        .DftPath = view.DftPath,
                        .SheetName = view.SheetName,
                        .ViewIndex = view.ViewIndex,
                        .ViewName = view.ViewName,
                        .ViewType = view.ViewType.ToString(),
                        .CandidateId = "DC" & nextId.ToString(CultureInfo.InvariantCulture),
                        .CandidateType = "HOLE_CENTER_X_TO_LEFT_EDGE",
                        .Priority = 20,
                        .PointAId = left.ElementId,
                        .PointBId = circle.ElementId,
                        .RawXA = left.CenterSheetX,
                        .RawYA = circle.CenterSheetY,
                        .RawXB = circle.CenterSheetX,
                        .RawYB = circle.CenterSheetY,
                        .SheetXA = left.CenterSheetX,
                        .SheetYA = circle.CenterSheetY,
                        .SheetXB = circle.CenterSheetX,
                        .SheetYB = circle.CenterSheetY,
                        .NominalValue = Math.Abs(circle.CenterSheetX - left.CenterSheetX),
                        .Orientation = "HORIZONTAL",
                        .SuggestedSdkMethod = "AddDistanceBetweenObjects",
                        .Reason = "Posicion X de centro de agujero respecto a borde exterior.",
                        .Risk = "Medio",
                        .ShouldTestCreation = True
                    })
                    nextId += 1
                End If

                If outerHorizontal.Count > 0 Then
                    Dim bottom = outerHorizontal.First()
                    result.Add(New IntersectionStudyDimensionCandidate With {
                        .DftPath = view.DftPath,
                        .SheetName = view.SheetName,
                        .ViewIndex = view.ViewIndex,
                        .ViewName = view.ViewName,
                        .ViewType = view.ViewType.ToString(),
                        .CandidateId = "DC" & nextId.ToString(CultureInfo.InvariantCulture),
                        .CandidateType = "HOLE_CENTER_Y_TO_BOTTOM_EDGE",
                        .Priority = 21,
                        .PointAId = bottom.ElementId,
                        .PointBId = circle.ElementId,
                        .RawXA = circle.CenterSheetX,
                        .RawYA = bottom.CenterSheetY,
                        .RawXB = circle.CenterSheetX,
                        .RawYB = circle.CenterSheetY,
                        .SheetXA = circle.CenterSheetX,
                        .SheetYA = bottom.CenterSheetY,
                        .SheetXB = circle.CenterSheetX,
                        .SheetYB = circle.CenterSheetY,
                        .NominalValue = Math.Abs(circle.CenterSheetY - bottom.CenterSheetY),
                        .Orientation = "VERTICAL",
                        .SuggestedSdkMethod = "AddDistanceBetweenObjects",
                        .Reason = "Posicion Y de centro de agujero respecto a borde exterior.",
                        .Risk = "Medio",
                        .ShouldTestCreation = True
                    })
                    nextId += 1
                End If
            Next

            For Each group In view.GeometryElements.Where(Function(e) e.ElementType = IntersectionElementType.Circle).OrderBy(Function(e) e.CenterSheetX).GroupBy(Function(e) Math.Round(e.CenterSheetY, 3))
                Dim circles = group.ToList()
                For i As Integer = 0 To circles.Count - 2
                    Dim a = circles(i)
                    Dim b = circles(i + 1)
                    result.Add(New IntersectionStudyDimensionCandidate With {
                        .DftPath = view.DftPath,
                        .SheetName = view.SheetName,
                        .ViewIndex = view.ViewIndex,
                        .ViewName = view.ViewName,
                        .ViewType = view.ViewType.ToString(),
                        .CandidateId = "DC" & nextId.ToString(CultureInfo.InvariantCulture),
                        .CandidateType = "HOLE_TO_HOLE_CHAIN_X",
                        .Priority = 30,
                        .PointAId = a.ElementId,
                        .PointBId = b.ElementId,
                        .RawXA = a.CenterSheetX,
                        .RawYA = a.CenterSheetY,
                        .RawXB = b.CenterSheetX,
                        .RawYB = b.CenterSheetY,
                        .SheetXA = a.CenterSheetX,
                        .SheetYA = a.CenterSheetY,
                        .SheetXB = b.CenterSheetX,
                        .SheetYB = b.CenterSheetY,
                        .NominalValue = Math.Abs(b.CenterSheetX - a.CenterSheetX),
                        .Orientation = "HORIZONTAL",
                        .SuggestedSdkMethod = "AddDistanceBetweenObjects",
                        .Reason = "Cadena horizontal entre centros de agujeros.",
                        .Risk = "Bajo",
                        .ShouldTestCreation = True
                    })
                    nextId += 1
                Next
            Next

            For Each item In result.OrderBy(Function(c) c.Priority).ThenBy(Function(c) c.CandidateId)
                logger?.Log("[INTERSECT][DIM_CANDIDATE] view=" & view.ViewName & " candidate=" & item.CandidateId & " type=" & item.CandidateType)
            Next

            Return result
        End Function

        Private Shared Function BuildCandidate(view As IntersectionStudyViewRecord,
                                               candidateType As String,
                                               nextId As Integer,
                                               pointA As IntersectionStudyIntersection,
                                               pointB As IntersectionStudyIntersection,
                                               nominal As Double,
                                               orientation As String,
                                               sdkMethod As String,
                                               priority As Integer,
                                               reason As String,
                                               risk As String,
                                               shouldTest As Boolean) As IntersectionStudyDimensionCandidate
            Return New IntersectionStudyDimensionCandidate With {
                .DftPath = view.DftPath,
                .SheetName = view.SheetName,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType.ToString(),
                .CandidateId = "DC" & nextId.ToString(CultureInfo.InvariantCulture),
                .CandidateType = candidateType,
                .Priority = priority,
                .PointAId = pointA.IntersectionId,
                .PointBId = pointB.IntersectionId,
                .RawXA = pointA.RawX,
                .RawYA = pointA.RawY,
                .RawXB = pointB.RawX,
                .RawYB = pointB.RawY,
                .SheetXA = pointA.SheetX,
                .SheetYA = pointA.SheetY,
                .SheetXB = pointB.SheetX,
                .SheetYB = pointB.SheetY,
                .NominalValue = nominal,
                .Orientation = orientation,
                .SuggestedSdkMethod = sdkMethod,
                .Reason = reason,
                .Risk = risk,
                .ShouldTestCreation = shouldTest
            }
        End Function

        Private Shared Function FindIntersection(view As IntersectionStudyViewRecord, id As String) As IntersectionStudyIntersection
            Return view.Intersections.FirstOrDefault(Function(i) String.Equals(i.IntersectionId, id, StringComparison.OrdinalIgnoreCase))
        End Function
    End Class

End Namespace
