Option Strict Off

Imports System
Imports System.Collections.Generic

Namespace GeometryStudy

    Public Enum IntersectionViewType
        MainView
        FlatView
        OrthographicView
        IsometricView
        DetailView
        UnknownView
    End Enum

    Public Enum IntersectionElementType
        Line
        Arc
        Circle
        Ellipse
        Point
        Unknown
    End Enum

    Public Enum IntersectionOrientation
        Horizontal
        Vertical
        Inclined
        Arc
        Circle
        Unknown
    End Enum

    Public Enum IntersectionQuality
        High
        Medium
        Low
        Rejected
    End Enum

    Public Enum RectangleQuality
        High
        Medium
        Low
        Rejected
    End Enum

    Public Class IntersectionStudyGeometryElement
        Public Property ElementId As String
        Public Property DftPath As String
        Public Property SheetName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property ViewType As String
        Public Property ElementType As IntersectionElementType
        Public Property SourceObject As Object
        Public Property SourceIndex As Integer
        Public Property RawX1 As Double = Double.NaN
        Public Property RawY1 As Double = Double.NaN
        Public Property RawX2 As Double = Double.NaN
        Public Property RawY2 As Double = Double.NaN
        Public Property SheetX1 As Double = Double.NaN
        Public Property SheetY1 As Double = Double.NaN
        Public Property SheetX2 As Double = Double.NaN
        Public Property SheetY2 As Double = Double.NaN
        Public Property CenterRawX As Double = Double.NaN
        Public Property CenterRawY As Double = Double.NaN
        Public Property CenterSheetX As Double = Double.NaN
        Public Property CenterSheetY As Double = Double.NaN
        Public Property Radius As Double = Double.NaN
        Public Property StartAngle As Double = Double.NaN
        Public Property EndAngle As Double = Double.NaN
        Public Property MinX As Double = Double.NaN
        Public Property MinY As Double = Double.NaN
        Public Property MaxX As Double = Double.NaN
        Public Property MaxY As Double = Double.NaN
        Public Property Length As Double = Double.NaN
        Public Property Orientation As IntersectionOrientation
        Public Property IsOuterLike As Boolean
        Public Property IsHoleLike As Boolean
        Public Property IsFoldLike As Boolean
        Public Property IsAuxiliaryLike As Boolean
        Public Property IsHiddenLike As Boolean
        Public Property HasValidReference As Boolean
        Public Property Notes As String
    End Class

    Public Class IntersectionStudyPoint
        Public Property PointId As String
        Public Property RawX As Double
        Public Property RawY As Double
        Public Property SheetX As Double
        Public Property SheetY As Double
    End Class

    Public Class IntersectionStudyIntersection
        Public Property DftPath As String
        Public Property SheetName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property ViewType As String
        Public Property IntersectionId As String
        Public Property IntersectionType As String
        Public Property Quality As IntersectionQuality
        Public Property Utility As String
        Public Property ElementAId As String
        Public Property ElementAType As String
        Public Property ElementBId As String
        Public Property ElementBType As String
        Public Property RawX As Double
        Public Property RawY As Double
        Public Property SheetX As Double
        Public Property SheetY As Double
        Public Property InsideSegmentA As Boolean
        Public Property InsideSegmentB As Boolean
        Public Property RequiresExtensionA As Boolean
        Public Property RequiresExtensionB As Boolean
        Public Property DistanceToElementAStart As Double = Double.NaN
        Public Property DistanceToElementAEnd As Double = Double.NaN
        Public Property DistanceToElementBStart As Double = Double.NaN
        Public Property DistanceToElementBEnd As Double = Double.NaN
        Public Property ToleranceUsed As Double
        Public Property RejectReason As String
        Public Property Notes As String
        Public Property SourceA As IntersectionStudyGeometryElement
        Public Property SourceB As IntersectionStudyGeometryElement
    End Class

    Public Class IntersectionStudyRectangle
        Public Property DftPath As String
        Public Property SheetName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property ViewType As String
        Public Property RectangleId As String
        Public Property RectangleType As String
        Public Property Quality As RectangleQuality
        Public Property TopLeftIntersectionId As String
        Public Property TopRightIntersectionId As String
        Public Property BottomLeftIntersectionId As String
        Public Property BottomRightIntersectionId As String
        Public Property Width As Double
        Public Property Height As Double
        Public Property Area As Double
        Public Property RequiresExtension As Boolean
        Public Property IsClosedPhysically As Boolean
        Public Property Notes As String
    End Class

    Public Class IntersectionStudyDimensionCandidate
        Public Property DftPath As String
        Public Property SheetName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property ViewType As String
        Public Property CandidateId As String
        Public Property CandidateType As String
        Public Property Priority As Integer
        Public Property PointAId As String
        Public Property PointBId As String
        Public Property RawXA As Double
        Public Property RawYA As Double
        Public Property RawXB As Double
        Public Property RawYB As Double
        Public Property SheetXA As Double
        Public Property SheetYA As Double
        Public Property SheetXB As Double
        Public Property SheetYB As Double
        Public Property NominalValue As Double
        Public Property Orientation As String
        Public Property SuggestedSdkMethod As String
        Public Property Reason As String
        Public Property Risk As String
        Public Property ShouldTestCreation As Boolean
        Public Property RejectReason As String
        Public Property Notes As String
    End Class

    Public Class IntersectionStudyViewRecord
        Public Property DftPath As String
        Public Property SheetName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property PositionX As Double = Double.NaN
        Public Property PositionY As Double = Double.NaN
        Public Property Scale As Double = Double.NaN
        Public Property Width As Double = Double.NaN
        Public Property Height As Double = Double.NaN
        Public Property LinesCount As Integer
        Public Property ArcsCount As Integer
        Public Property CirclesCount As Integer
        Public Property EllipsesCount As Integer
        Public Property HorizontalLinesCount As Integer
        Public Property VerticalLinesCount As Integer
        Public Property InclinedLinesCount As Integer
        Public Property InclinedLinesRatio As Double = Double.NaN
        Public Property ViewType As IntersectionViewType
        Public Property IsDimensionable As Boolean
        Public Property InclusionReason As String
        Public Property ViewObject As Object
        Public Property GeometryInfo As DrawingViewGeometryInfo
        Public Property GeometryElements As New List(Of IntersectionStudyGeometryElement)()
        Public Property Intersections As New List(Of IntersectionStudyIntersection)()
        Public Property Rectangles As New List(Of IntersectionStudyRectangle)()
        Public Property DimensionCandidates As New List(Of IntersectionStudyDimensionCandidate)()
    End Class

    Public Class IntersectionStudyDftResult
        Public Property DftPath As String
        Public Property DftOriginal As String
        Public Property SequenceNumber As Integer = -1
        Public Property Exists As Boolean
        Public Property SheetsProcessed As Integer
        Public Property ViewsProcessed As Integer
        Public Property ViewsExcluded As Integer
        Public Property GeometryElements As Integer
        Public Property IntersectionsDetected As Integer
        Public Property UsefulIntersections As Integer
        Public Property RejectedIntersections As Integer
        Public Property RectanglesDetected As Integer
        Public Property CandidatesDetected As Integer
        Public Property TxtPath As String
        Public Property GeometryCsvPath As String
        Public Property IntersectionsCsvPath As String
        Public Property RectanglesCsvPath As String
        Public Property CandidatesCsvPath As String
        Public Property Notes As New List(Of String)()
        Public Property Views As New List(Of IntersectionStudyViewRecord)()
    End Class

    Public Class IntersectionStudySuiteResult
        Public Property OutputFolder As String
        Public Property BranchName As String
        Public Property GitStatusSummary As String
        Public Property GitRisk As String
        Public Property DftResults As New List(Of IntersectionStudyDftResult)()
        Public Property GlobalSummaryPath As String
        Public Property Success As Boolean
    End Class

End Namespace
