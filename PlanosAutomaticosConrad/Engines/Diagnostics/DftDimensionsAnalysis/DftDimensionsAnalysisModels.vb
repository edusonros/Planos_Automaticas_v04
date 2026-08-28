Option Strict Off

Imports System.Collections.Generic

Public Class DftDimensionsAnalysisResult
    Public Property Success As Boolean
    Public Property DftPath As String
    Public Property LogPath As String
    Public Property SolidEdgeVersion As String
    Public Property TotalSheets As Integer
    Public Property TotalSheetsSkipped As Integer
    Public Property TotalViews As Integer
    Public Property TotalViewsOrthogonal As Integer
    Public Property TotalViewsIsometric As Integer
    Public Property TotalDvLines As Integer
    Public Property TotalDvArcs As Integer
    Public Property TotalDvCircles As Integer
    Public Property TotalDimensions As Integer
    Public Property ConnectedLikely As Integer
    Public Property FloatingSuspect As Integer
    Public Property RangeInvalid As Integer
    Public Property InsideViewBbox As Integer
    Public Property OutsideViewBbox As Integer
    Public Property ComErrors As Integer
    Public Property SdkPendings As Integer
    Public Property ConnectedOk As Integer
    Public Property RelatedZero As Integer
    Public Property GetRelatedError As Integer
    Public Property RelatedObjectInvalid As Integer
    Public Property PossiblyDetached As Integer
    Public Property ViewNotFound As Integer
    Public Property ValueReadError As Integer
    Public Property SdkPropertyError As Integer
    Public Property UnknownState As Integer
    Public Property CandidatesMatchHigh As Integer
    Public Property CandidatesMatchMedium As Integer
    Public Property CandidatesMatchLow As Integer
    Public Property CandidatesAmbiguous As Integer
    Public Property CandidatesNoSafeMatch As Integer
    Public ReadOnly Property ErrorMessages As New List(Of String)()
End Class

Public Class PropertyProbeResult
    Public Property Name As String
    Public Property Status As String
    Public Property ValueText As String
    Public Property ErrorText As String
End Class

Public Class ViewDiagnosticSnapshot
    Public Property SheetName As String
    Public Property ViewIndex As Integer
    Public Property ViewName As String
    Public Property ViewKind As String
    Public Property IsIsometric As Boolean
    Public Property MinX As Double
    Public Property MinY As Double
    Public Property MaxX As Double
    Public Property MaxY As Double
    Public Property BboxValid As Boolean
    Public Property Geometry As DrawingViewGeometryInfo
    Public Property ViewObject As Object
    Public Property ModelLinkText As String
    Public Property ModelDocumentText As String
    Public Property ModelOutOfDateText As String
End Class

Public Class DimensionRelatedSnapshot
    Public Property Index As Integer
    Public Property ComType As String
    Public Property EntityKind As String
    Public Property IsValid As Boolean
    Public Property PointX As Double
    Public Property PointY As Double
    Public Property PointZ As Double
    Public Property IsKeyPoint As Boolean
    Public Property ReadError As String
End Class

Public Class DimensionDiagnosticSnapshot
    Public Property SheetName As String
    Public Property Index As Integer
    Public Property PrimaryState As String
    Public Property SecondaryStates As New List(Of String)()
    Public Property DimType As String
    Public Property ValueText As String
    Public Property NominalValue As Double
    Public Property HasNominalValue As Boolean
    Public Property RangeMinX As Double
    Public Property RangeMinY As Double
    Public Property RangeMaxX As Double
    Public Property RangeMaxY As Double
    Public Property RangeValid As Boolean
    Public Property RelatedCount As Integer
    Public Property GetRelatedFailed As Boolean
    Public Property RelatedInvalid As Boolean
    Public Property InferredViewName As String
    Public Property InferredViewKind As String
    Public ReadOnly Property RelatedObjects As New List(Of DimensionRelatedSnapshot)()
    Public Property MatchClassification As String
    Public Property SuggestedRecreateMethod As String
    Public ReadOnly Property Candidates As New List(Of ReconnectionCandidateSnapshot)()
    Public ReadOnly Property AnchorSearchDiagnostics As New List(Of AnchorLineSearchDiagnostic)()
    Public Property BaselineHints As BaselineMatcherHints
End Class

''' <summary>Metadatos del baseline para desambiguar matcher en reconexion.</summary>
Public Class BaselineMatcherHints
    Public Property HasNominalValue As Boolean
    Public Property NominalValue As Double
    Public Property MeasurementAxisEx As String
    Public Property DimType As String
    Public Property Anchor0NormU As Double
    Public Property Anchor0NormV As Double
    Public Property Anchor1NormU As Double
    Public Property Anchor1NormV As Double
    Public Property ViewBboxValid As Boolean
    Public Property ViewMinX As Double
    Public Property ViewMinY As Double
    Public Property ViewMaxX As Double
    Public Property ViewMaxY As Double
    Public Property Anchor0SheetX As Double
    Public Property Anchor0SheetY As Double
    Public Property Anchor1SheetX As Double
    Public Property Anchor1SheetY As Double
End Class

Public Class AnchorLineSearchDiagnostic
    Public Property AnchorIndex As Integer
    Public Property AnchorX As Double
    Public Property AnchorY As Double
    Public Property MeasurementAxis As String
    Public Property TolerancePrimary As Double
    Public Property ToleranceFallback As Double
    Public Property NearestAnyLineIndex As Integer
    Public Property NearestAnyDistance As Double
    Public Property NearestAnyOrientation As String
    Public Property NearestAnyMidX As Double
    Public Property NearestAnyMidY As Double
    Public Property NearestPerpendicularLineIndex As Integer
    Public Property NearestPerpendicularDistance As Double
    Public Property NearestAxisLineIndex As Integer
    Public Property NearestAxisDistance As Double
    Public Property LinesWithinFallback As Integer
    Public Property AnchorPairCandidatesBuilt As Integer
End Class

Public Class ReconnectionCandidateSnapshot
    Public Property Rank As Integer
    Public Property EntityKind As String
    Public Property EntityIndex As Integer
    Public Property ViewName As String
    Public Property Score As Double
    Public Property Description As String
    Public Property SecondEntityKind As String
    Public Property SecondEntityIndex As Integer
    Public Property MatchStrategy As String
    Public Property AttachmentKeyPointIndex0 As Integer
    Public Property AttachmentKeyPointIndex1 As Integer
    Public Property TargetSheetX0 As Double
    Public Property TargetSheetY0 As Double
    Public Property TargetSheetX1 As Double
    Public Property TargetSheetY1 As Double
    Public Property LengthValidationMode As String
    Public Property PerpendicularPenaltyTotal As Double
    Public Property AnchorFitError As Double
    Public Property MeasuredSpan As Double
    Public Property NominalDelta As Double
End Class
