Option Strict Off

Imports System
Imports System.Collections.Generic
Imports PlanosAutomaticosConrad.DimensioningCommon

Namespace Phase1Dimensioning

    Public Enum Phase1MatrixRuleId
        ExcludeIsometric = 1
        UnsafeReject = 2
        PostValidationAndBlueColor = 3
        ProtectedZones = 4
        TotalHorizontalSpanX = 5
        TotalVerticalSpanY = 6
        SafeIntersections = 7
        CircularDiameter = 8
        BasicRadius = 9
        LaneSeparation = 10
        NoDuplicate = 11
        HoleChainHorizontal = 12
        HoleChainVertical = 13
        PartialLength = 14
        PatternQuantityDiameter = 15
        SheetThickness = 16
    End Enum

    Public Class Phase1DimensionAttempt
        Public Property RuleId As Phase1MatrixRuleId
        Public Property RuleName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property MethodName As String
        Public Property Created As Boolean
        Public Property Accepted As Boolean
        Public Property RejectReason As String
        Public Property RemovedByFilter As String
        Public Property ExpectedModelValue As Double = Double.NaN
        Public Property ExpectedSheetValue As Double = Double.NaN
        Public Property CreatedValue As Double = Double.NaN
        Public Property HorizontalSpan As Double = Double.NaN
        Public Property VerticalSpan As Double = Double.NaN
        Public Property Connected As Boolean
        Public Property Visible As Boolean
        Public Property SheetSafe As Boolean
        Public Property PlacementStatus As String
        Public Property ProximityMode As String
        Public Property Notes As String
        ''' <summary>TrackDistance (m) justo tras crear SDK, antes de ajuste de track.</summary>
        Public Property TrackDistanceAtRawMeters As Double = Double.NaN
        ''' <summary>TrackDistance (m) tras ajuste preferido, al entrar en gate.</summary>
        Public Property TrackDistanceAtCreateMeters As Double = Double.NaN
        ''' <summary>TrackDistance (m) al aceptar la cota.</summary>
        Public Property TrackDistanceMeters As Double = Double.NaN
        Public Property AbsoluteTrackDistanceMeters As Double = Double.NaN
    End Class

    Public Class Phase1DimensionDocumentResult
        Public Property DftPath As String
        Public Property DftOriginal As String
        Public Property SequenceNumber As Integer = -1
        Public Property OutputFolder As String = MasterOutputPathService.RootFolder
        Public Property Processed As Boolean
        Public Property Saved As Boolean
        Public Property ViewsScanned As Integer
        Public Property ViewsExcluded As Integer
        Public Property PrincipalViewName As String
        Public Property PrincipalSelectionNote As String
        Public Property ViewAuditLines As New List(Of String)()
        Public Property DimensionsSkipped As Integer
        Public Property DimensionsAccepted As Integer
        Public Property DimensionsRejected As Integer
        Public Property DimensionsColoredBlue As Integer
        Public Property ComErrors As Integer
        Public Property ReportPath As String
        Public Property DimensionAuditReportPath As String
        Public Property ComparableRunResult As DimensioningRunResult
        Public Property ComparableMetricsReportPath As String
        Public Property Attempts As New List(Of Phase1DimensionAttempt)()
        Public Property Messages As New List(Of String)()
    End Class

    Public Class Phase1DimensionMatrixRunResult
        Public Property Success As Boolean
        Public Property EngineMode As String = "Phase1Matrix-Safe"
        Public Property Documents As New List(Of Phase1DimensionDocumentResult)()
    End Class

End Namespace
