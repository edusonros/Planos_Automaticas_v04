Option Strict Off

Imports System
Imports System.Globalization
Imports System.Linq

Namespace GeometryStudy

    Public NotInheritable Class DrawingViewIntersectionClassifier
        Private Sub New()
        End Sub

        Public Shared Function ClassifyView(viewName As String,
                                            geometry As DrawingViewGeometryInfo,
                                            positionX As Double,
                                            positionY As Double) As IntersectionViewType
            Dim lower = If(viewName, "").ToLowerInvariant()
            If geometry IsNot Nothing AndAlso geometry.IsIsometric Then Return IntersectionViewType.IsometricView
            If lower.Contains("iso") Then Return IntersectionViewType.IsometricView
            If lower.Contains("detail") OrElse lower.Contains("detalle") Then Return IntersectionViewType.DetailView
            If lower.Contains("flat") OrElse lower.Contains("desarrollo") Then Return IntersectionViewType.FlatView
            If lower.Contains("front") OrElse lower.Contains("principal") OrElse lower.Contains("alzado") Then Return IntersectionViewType.MainView

            If geometry Is Nothing Then Return IntersectionViewType.UnknownView

            Dim totalLines = geometry.Lines.Count
            Dim inclined = geometry.Lines.Where(Function(l) String.Equals(l.Orientation, "Inclined", StringComparison.OrdinalIgnoreCase)).Count()
            Dim ratio = If(totalLines > 0, CDbl(inclined) / CDbl(totalLines), 0R)
            If ratio > 0.35R Then Return IntersectionViewType.IsometricView
            If geometry.Width >= geometry.Height Then
                Return IntersectionViewType.OrthographicView
            End If
            Return IntersectionViewType.MainView
        End Function

        Public Shared Function ClassifyIntersectionType(isLineLine As Boolean,
                                                        insideA As Boolean,
                                                        insideB As Boolean,
                                                        nearEndpointA As Boolean,
                                                        nearEndpointB As Boolean,
                                                        parallel As Boolean,
                                                        collinear As Boolean) As String
            If collinear Then Return "COLLINEAR_OVERLAP"
            If parallel Then Return "PARALLEL_NO_INTERSECTION"
            If isLineLine Then
                If insideA AndAlso insideB Then
                    If nearEndpointA OrElse nearEndpointB Then Return "ENDPOINT_INTERSECTION"
                    Return "REAL_SEGMENT_INTERSECTION"
                End If
                If (insideA Xor insideB) Then
                    Return "EXTENDED_ONE_LINE_INTERSECTION"
                End If
                Return "EXTENDED_BOTH_LINES_INTERSECTION"
            End If
            Return "INVALID_INTERSECTION"
        End Function

        Public Shared Function ClassifyIntersectionQuality(intersectionType As String,
                                                           rejectReason As String) As IntersectionQuality
            If Not String.IsNullOrWhiteSpace(rejectReason) Then Return IntersectionQuality.Rejected
            Select Case intersectionType
                Case "REAL_SEGMENT_INTERSECTION", "ENDPOINT_INTERSECTION", "TANGENCY_POINT"
                    Return IntersectionQuality.High
                Case "NEAR_ENDPOINT_INTERSECTION", "CIRCLE_LINE_INTERSECTION", "ARC_LINE_INTERSECTION", "CIRCLE_CIRCLE_INTERSECTION"
                    Return IntersectionQuality.Medium
                Case "EXTENDED_ONE_LINE_INTERSECTION", "EXTENDED_BOTH_LINES_INTERSECTION", "THEORETICAL_CORNER", "NEAR_TANGENCY_POINT"
                    Return IntersectionQuality.Low
                Case Else
                    Return IntersectionQuality.Rejected
            End Select
        End Function

        Public Shared Function ClassifyUtility(intersectionType As String,
                                               a As IntersectionStudyGeometryElement,
                                               b As IntersectionStudyGeometryElement) As String
            If String.Equals(intersectionType, "REAL_SEGMENT_INTERSECTION", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(intersectionType, "ENDPOINT_INTERSECTION", StringComparison.OrdinalIgnoreCase) Then
                If IsOuterLike(a) AndAlso IsOuterLike(b) Then Return "OUTER_CORNER"
                Return "INNER_CORNER"
            End If
            If intersectionType.IndexOf("EXTENDED", StringComparison.OrdinalIgnoreCase) >= 0 Then Return "THEORETICAL_EXTENSION_POINT"
            If intersectionType.IndexOf("CIRCLE", StringComparison.OrdinalIgnoreCase) >= 0 Then Return "HOLE_ALIGNMENT_POINT"
            Return "UNKNOWN"
        End Function

        Public Shared Function ClassifyRectangleType(rect As IntersectionStudyRectangle) As String
            If rect Is Nothing Then Return "INVALID_RECTANGLE"
            If rect.RequiresExtension Then Return "THEORETICAL_RECTANGLE"
            If rect.Width <= 0 OrElse rect.Height <= 0 Then Return "INVALID_RECTANGLE"
            If rect.Area <= 0 Then Return "INVALID_RECTANGLE"
            If rect.IsClosedPhysically Then Return "OUTER_RECTANGLE"
            Return "PARTIAL_RECTANGLE"
        End Function

        Public Shared Function ClassifyRectangleQuality(rect As IntersectionStudyRectangle) As RectangleQuality
            If rect Is Nothing Then Return RectangleQuality.Rejected
            If rect.Width <= 0 OrElse rect.Height <= 0 Then Return RectangleQuality.Rejected
            If rect.RequiresExtension Then Return RectangleQuality.Low
            If rect.IsClosedPhysically Then Return RectangleQuality.High
            Return RectangleQuality.Medium
        End Function

        Private Shared Function IsOuterLike(element As IntersectionStudyGeometryElement) As Boolean
            Return element IsNot Nothing AndAlso element.IsOuterLike
        End Function
    End Class

End Namespace
