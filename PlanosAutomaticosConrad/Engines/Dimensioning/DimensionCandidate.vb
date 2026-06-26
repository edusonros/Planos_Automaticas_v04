Imports System

Public Enum DimensionCandidateType
    HorizontalTotal
    VerticalTotal
    HoleDiameter
    HolePositionX
    HolePositionY
    ArcRadius
End Enum

Public Enum DimensionPlacementSide
    Top
    Bottom
    Left
    Right
End Enum

Public Enum DimensionCreationState
    Connected
    FloatingButVisible
    InvalidDeleted
    Failed
End Enum

Public Class DimensionSheetPoint
    Public Property X As Double
    Public Property Y As Double
End Class

Public Class DimensionCandidate
    Public Property ViewName As String
    Public Property ViewRole As String
    Public Property CandidateType As DimensionCandidateType
    Public Property SourceObject1 As Object
    Public Property SourceObject2 As Object
    Public Property PickPoint1 As DimensionSheetPoint
    Public Property PickPoint2 As DimensionSheetPoint
    Public Property PlacementSide As DimensionPlacementSide
    Public Property ExpectedValue As Double
    Public Property Signature As String
    Public Property Label As String
    Public Property PreferredMethod As String
    Public Property PreferKeyPoint1 As Boolean
    Public Property PreferKeyPoint2 As Boolean
    Public Property PickPoint1Kind As String
    Public Property PickPoint2Kind As String
    Public Property PickPoint1Source As String
    Public Property PickPoint2Source As String
    Public Property AnchorX As Double
    Public Property AnchorY As Double
End Class
