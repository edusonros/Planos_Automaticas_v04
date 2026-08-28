Option Strict Off

Imports System
Imports System.Collections.Generic

Namespace SdkMethodTests

    Public Enum SdkMethodSignatureStatus
        Confirmed
        PendingHtmlReview
        PendingSignatureConfirmation
        NotFound
        NotApplicableToDft
    End Enum

    Public Enum SdkDimensionTrialResultCode
        OkConnected
        OkFloatingVisible
        OkCreatedNotVisible
        OkCreatedValueWrong
        OkValueMatchesAfterScale
        CreatedConnectedVisible
        CreatedConnectedVisibleValuePendingScale
        CreatedConnectedVisibleValueOkAfterScale
        CreatedConnectedVisiblePlacementSuspect
        CreatedConnectedVisiblePlacementOk
        CreatedConnectedVisibleZeroValueSuspect
        FailReferenceInvalid
        FailMethodSignature
        FailComException
        FailComTypeMismatch
        ComTypeMismatch
        FailComWrongParameterCount
        WrongParameterCount
        FailSignaturePending
        SignaturePending
        FailUnsupportedGeometry
        FailNoSafeLane
        FailNoIntersection
        FailIntersectionOutsideSegment
        SkippedIsometric
        SkippedNoGeometry
        SkippedNoRectangle
        SkippedPendingSignature
        SkippedAdvanced
        SkippedNoSourceDft
        SkippedNoCandidate
        SkippedUnknownMethod
        SkippedRawSheetTransformInvalid
        PendingAdvancedTest
    End Enum

    Public Class SdkDimensionMethodSpec
        Public Property MethodName As String
        Public Property MethodGroup As String
        Public Property ParentObject As String
        Public Property HtmlFileName As String
        Public Property SignatureText As String
        Public Property SignatureStatus As SdkMethodSignatureStatus
        Public Property SignatureEvidence As String
        Public Property Priority As Integer
        Public Property Notes As String
    End Class

    Public Class SdkDimensionTrialRecord
        Public Property MethodName As String
        Public Property MethodGroup As String
        Public Property DftOriginal As String
        Public Property DftCopy As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property ViewType As String
        Public Property GeometryAType As String
        Public Property GeometryBType As String
        Public Property IntersectionAType As String
        Public Property IntersectionBType As String
        Public Property RawXA As Double = Double.NaN
        Public Property RawYA As Double = Double.NaN
        Public Property RawXB As Double = Double.NaN
        Public Property RawYB As Double = Double.NaN
        Public Property SheetXA As Double = Double.NaN
        Public Property SheetYA As Double = Double.NaN
        Public Property SheetXB As Double = Double.NaN
        Public Property SheetYB As Double = Double.NaN
        Public Property ExpectedValue As Double = Double.NaN
        Public Property ExpectedRawValue As Double = Double.NaN
        Public Property ExpectedModelValue As Double = Double.NaN
        Public Property CreatedValue As Double = Double.NaN
        Public Property Delta As Double = Double.NaN
        Public Property ValueRatio As Double = Double.NaN
        Public Property ResultCode As SdkDimensionTrialResultCode
        Public Property ComHResult As Integer?
        Public Property ComMessage As String
        Public Property RecommendedForEngine As String
        Public Property Notes As String
        Public Property DimensionState As String
        Public Property IsConnected As Boolean
        Public Property IsVisible As Boolean
        Public Property IsFloating As Boolean
        Public Property Created As Boolean
        Public Property TransformSource As String
        Public Property TransformStatus As String
        Public Property PlacementStatus As String
        Public Property DistanceToViewCenter As Double = Double.NaN
        Public Property DimRangeMinX As Double = Double.NaN
        Public Property DimRangeMinY As Double = Double.NaN
        Public Property DimRangeMaxX As Double = Double.NaN
        Public Property DimRangeMaxY As Double = Double.NaN
        Public Property DimRangeSheetSafe As Boolean
        Public Property DimRangeRawSafe As Boolean
        Public Property DimRangeDegenerate As Boolean
        Public Property ProximityCoordMode As String
        Public Property PostPlacementStatus As String
        Public Property TrackDistanceApplied As Double = Double.NaN
        Public Property TrackDistanceStatus As String
        Public Property StackLaneIndex As Integer = -1
        Public Property PlacementSideUsed As String
        Public Property ValueExpectationMode As String
    End Class

    Public Class SdkDimensionViewInfo
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property ViewType As String
        Public Property IsDimensionable As Boolean
        Public Property IsIsometric As Boolean
        Public Property Width As Double
        Public Property Height As Double
        Public Property Lines As Integer
        Public Property Circles As Integer
        Public Property Arcs As Integer
        Public Property Rectangles As Integer
        Public Property ViewObject As Object
        Public Property Geometry As DrawingViewGeometryInfo
        Public Property ScaleFactor As Double = Double.NaN
        Public Property GeometryElementCount As Integer
        Public Property CandidateRatio As Double = Double.NaN
        Public Property RawBBoxMinX As Double = Double.NaN
        Public Property RawBBoxMinY As Double = Double.NaN
        Public Property RawBBoxMaxX As Double = Double.NaN
        Public Property RawBBoxMaxY As Double = Double.NaN
        Public Property SheetBBoxMinX As Double = Double.NaN
        Public Property SheetBBoxMinY As Double = Double.NaN
        Public Property SheetBBoxMaxX As Double = Double.NaN
        Public Property SheetBBoxMaxY As Double = Double.NaN
        Public Property ConversionStatus As String
        Public Property PrincipalSelectionNote As String
    End Class

    Public Class SdkIntersectionCornerCandidate
        Public Property CornerName As String
        Public Property HorizontalLine As DrawingViewLineInfo
        Public Property VerticalLine As DrawingViewLineInfo
        Public Property RawX As Double
        Public Property RawY As Double
        Public Property SheetX As Double
        Public Property SheetY As Double
        Public Property DistanceToHorizontalEndpoint As Double
        Public Property DistanceToVerticalEndpoint As Double
        Public Property FallsInsideHorizontalSegment As Boolean
        Public Property FallsInsideVerticalSegment As Boolean
        Public Property ToleranceUsed As Double
        Public Property IntersectionType As String
    End Class

    Public Class SdkRectangleCandidate
        Public Property Label As String
        Public Property TopLine As DrawingViewLineInfo
        Public Property BottomLine As DrawingViewLineInfo
        Public Property LeftLine As DrawingViewLineInfo
        Public Property RightLine As DrawingViewLineInfo
        Public Property TopLeft As SdkIntersectionCornerCandidate
        Public Property TopRight As SdkIntersectionCornerCandidate
        Public Property BottomLeft As SdkIntersectionCornerCandidate
        Public Property BottomRight As SdkIntersectionCornerCandidate
        Public Property Width As Double
        Public Property Height As Double
        Public Property Area As Double
        Public Property IsExteriorLike As Boolean
    End Class

    Public Class SdkDimensionDocumentRunResult
        Public Property DftOriginal As String
        Public Property DftCopy As String
        Public Property SequenceNumber As Integer = -1
        Public Property Exists As Boolean
        Public Property CopyCreated As Boolean
        Public Property Processed As Boolean
        Public Property Saved As Boolean
        Public Property ViewCount As Integer
        Public Property ViewsExcluded As Integer
        Public Property RectanglesDetected As Integer
        Public Property DimensionsCreated As Integer
        Public Property DimensionsConnected As Integer
        Public Property DimensionsVisible As Integer
        Public Property DimensionsFloating As Integer
        Public Property DimensionsCreatedButValueMismatch As Integer
        Public Property DimensionsValueOkAfterScale As Integer
        Public Property TrialFailures As Integer
        Public Property ComErrors As Integer
        Public Property LogTxtPath As String
        Public Property LogCsvPath As String
        Public Property SummaryNotes As New List(Of String)()
        Public Property Views As New List(Of SdkDimensionViewInfo)()
        Public Property Trials As New List(Of SdkDimensionTrialRecord)()
    End Class

    Public Class SdkDimensionMethodSuiteResult
        Public Property SourcePaths As New List(Of String)()
        Public Property OutputFolder As String
        Public Property GitBranch As String
        Public Property GitStatusSummary As String
        Public Property GitRisk As String
        Public Property Methods As New List(Of SdkDimensionMethodSpec)()
        Public Property Documents As New List(Of SdkDimensionDocumentRunResult)()
        Public Property GlobalSummaryPath As String
        Public Property SdkIndexPath As String
        Public Property SdkHtmlPath As String
        Public Property SdkDocsExternalFallback As Boolean
        Public Property TestMode As String
        Public Property CoordinateUnits As String
        Public Property TrackStackMode As String
        Public Property Success As Boolean
    End Class

End Namespace
