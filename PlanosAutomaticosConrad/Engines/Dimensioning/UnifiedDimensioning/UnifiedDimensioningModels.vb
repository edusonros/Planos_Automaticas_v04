Option Strict Off

Imports System.Collections.Generic
Imports PlanosAutomaticosConrad.CleanDimensioning
Imports PlanosAutomaticosConrad

Namespace UnifiedDimensioning

    Public Enum UnifiedDimensionValidationState
        Planned = 0
        Connected = 1
        FloatingVisible = 2
        InvalidDeleted = 3
        Failed = 4
        DroppedByDedup = 5
        Skipped = 6
    End Enum

    Public Class UnifiedDimensioningViewProfile
        Public Property View As DimensionableViewInfo
        Public Property Score As Integer
        Public Property IsFlatLikely As Boolean
        Public Property IsTrueFlat As Boolean
        Public Property IsFlatLikeOnly As Boolean
        Public Property IsFlatByName As Boolean
        Public Property IsIsometricLike As Boolean
        Public Property IsPrimary As Boolean
        Public Property IsSelected As Boolean
        Public Property SelectionReason As String = ""
        Public Property SkipReason As String = ""
        Public Property BboxArea As Double
        Public Property BboxSuspect As Boolean
        Public Property BboxWasNormalized As Boolean
        Public Property GeometryScore As Integer
        Public Property FlatScore As Integer
        Public Property HoleScore As Integer
        Public Property HvScore As Integer
        Public Property ArcScore As Integer
        Public Property ProfileName As String = ""
    End Class

    Public Class UnifiedDimensionCandidateInfo
        Public Property Candidate As CleanPlannedDimension
        Public Property ViewName As String = ""
        Public Property ViewIndex As Integer
        Public Property IsFlatView As Boolean
        Public Property IsPrimaryView As Boolean
        Public Property Priority As Integer
        Public Property SemanticKey As String = ""
        Public Property DisplayPrefix As String = ""
        Public Property GroupCount As Integer
        Public Property ResultState As UnifiedDimensionValidationState = UnifiedDimensionValidationState.Planned
        Public Property ResultReason As String = ""
        Public Property CreatedValue As Double
        Public Property Connected As Boolean
        Public Property FloatingVisible As Boolean
        Public Property PlannerReason As String = ""
        Public Property PlannerSideTried As String = ""
    End Class

    Public Class UnifiedDimensioningViewSummary
        Public Property ViewName As String = ""
        Public Property ViewIndex As Integer
        Public Property Role As String = ""
        Public Property Score As Integer
        Public Property IsFlatLikely As Boolean
        Public Property IsTrueFlat As Boolean
        Public Property BboxSuspect As Boolean
        Public Property ProfileName As String = ""
        Public Property Selected As Boolean
        Public Property BboxText As String = ""
        Public Property HorizontalLines As Integer
        Public Property VerticalLines As Integer
        Public Property InclinedLines As Integer
        Public Property Circles As Integer
        Public Property Arcs As Integer
        Public Property Splines As Integer
        Public Property CandidatesGenerated As Integer
        Public Property CandidatesAfterDedup As Integer
        Public Property CandidatesSkippedBeforeCreate As Integer
        Public Property Created As Integer
        Public Property Connected As Integer
        Public Property FloatingVisible As Integer
        Public Property Deleted As Integer
        Public Property Failed As Integer
        Public Property Notes As New List(Of String)()
    End Class

    Public Class UnifiedDimensioningResult
        Public Property Success As Boolean
        Public Property DftPath As String = ""
        Public Property ReportPath As String = ""
        Public Property StudyPath As String = ""
        Public Property ExecutionPath As String = ""
        Public Property SdkMatrixPath As String = ""
        Public Property SheetsProcessed As Integer
        Public Property ViewsDetected As Integer
        Public Property ViewsSelected As Integer
        Public Property CandidatesGenerated As Integer
        Public Property RawCandidatesGenerated As Integer
        Public Property CandidatesAfterDedup As Integer
        Public Property CandidatesSkippedBeforeCreate As Integer
        Public Property DimensionsCreated As Integer
        Public Property DimensionsConnected As Integer
        Public Property DimensionsFloatingVisible As Integer
        Public Property DimensionsDeleted As Integer
        Public Property DimensionsFailed As Integer
        Public Property DuplicatesDroppedPre As Integer
        Public Property DuplicatesDroppedPost As Integer
        Public Property FlatDetected As Boolean
        Public Property FlatPrimaryViewName As String = ""
        Public Property FlatCandidateCount As Integer
        Public Property FlatCreatedCount As Integer
        Public Property FlatConnectedCount As Integer
        Public Property FlatDeletedCount As Integer
        Public Property FlatFailedCount As Integer
        Public Property FlatFailedReason As String = ""
        Public Property ReservedZones As New List(Of ReservedZone)()
        Public Property ViewProfiles As New List(Of UnifiedDimensioningViewProfile)()
        Public Property ViewSummaries As New List(Of UnifiedDimensioningViewSummary)()
        Public Property Candidates As New List(Of UnifiedDimensionCandidateInfo)()
        Public Property TrackDistanceFailuresByReason As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Public Property CandidateStatsByType As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Public Property Warnings As New List(Of String)()
        Public Property Errors As New List(Of String)()
        Public Property Messages As New List(Of String)()
    End Class

    Public Class UnifiedSheetBoundsInfo
        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double
    End Class

End Namespace
