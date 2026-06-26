Option Strict Off

Imports SolidEdgeFrameworkSupport

Namespace DimensioningCore
    Public Enum DimCoreMode
        Preview = 0
        TestOneView = 1
        ApplyAllOrthogonalViews = 2
        MultiViewWindowAll = 3
        MultiViewTotalsOnly = 4
    End Enum

    Public Class DimCoreResult
        Public Property ViewsEvaluated As Integer
        Public Property ViewsAccepted As Integer
        Public Property ViewsSkippedIso As Integer
        Public Property DimsTried As Integer
        Public Property DimsOk As Integer
        Public Property DimsFail As Integer
        Public Property DimsKept As Integer
        Public Property DimsRejected As Integer
        Public Property ValuesOk As Integer
        Public Property PlacementsOk As Integer
        Public Property PlacementsFail As Integer
        Public Property RefInvalid As Integer
        Public Property CreationFailed As Integer
        Public Property PlacementFailed As Integer
        Public Property NoSafeLane As Integer
        Public Property AddLengthKept As Integer
        Public Property AdboFallbackTried As Integer
        Public Property AdboFallbackKept As Integer
        Public Property AdboFallbackRejected As Integer
        Public Property ViewsSkippedNoReference As Integer
        Public Property ViewsSkippedFallbackFailed As Integer
        Public Property Success As Boolean
        Public Property Reason As String = ""
    End Class

    Friend Class DimCoreViewCandidate
        Public Property View As DimensioningLab.DVGeom2ViewInfo
        Public Property Lines As New List(Of DimensioningLab.DVGeom2LineInfo)()
        Public Property InclinedRatio As Double
        Public ReadOnly Property Name As String
            Get
                Return If(View Is Nothing, "", View.ViewName)
            End Get
        End Property
        Public ReadOnly Property IsPrimaryPreferred As Boolean
            Get
                Return String.Equals(Name, "DrawingView 4503", StringComparison.OrdinalIgnoreCase)
            End Get
        End Property
    End Class

    Friend Class DimCoreLineCandidate
        Public Property Line As DimensioningLab.DVGeom2LineInfo
        Public Property Ratio As Double
        Public Property Coordinate As Double
        Public Property ReferenceOk As Boolean?
        Public Property ReferenceError As String = ""
        Public Property ReferenceSource As String = "None"
    End Class

    Friend Class DimCorePlacementResult
        Public Property Orientation As String = ""
        Public Property Side As String = ""
        Public Property LaneIndex As Integer
        Public Property X As Double
        Public Property Y As Double
        Public Property Offset As Double
        Public Property TrackDistance As Double
        Public Property PreferredTrackDistance As Double
        Public Property AlternateTrackDistance As Double
        Public Property OutsideBBox As Boolean
        Public Property InsideUsable As Boolean
    End Class

    Friend Class DimCoreWindow
        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double
    End Class

    Friend Class DimCoreCreatedDimension
        Public Property ViewName As String = ""
        Public Property ViewId As Integer
        Public Property LineIdx As Integer
        Public Property Orientation As String = ""
        Public Property FeatureKind As String = ""
        Public Property DimensionObject As Dimension
        Public Property ValueRaw As Double
        Public Property ExpectedRaw As Double
        Public Property PlacementSide As String = ""
        Public Property LaneIndex As Integer
        Public Property Accepted As Boolean
        Public Property Rejected As Boolean
    End Class
End Namespace
