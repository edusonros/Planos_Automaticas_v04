Imports System.Collections.Generic

Public Class ViewPlacementResult
    Public Property Success As Boolean
    Public Property OutputDftPath As String
    Public Property ModelPath As String
    Public Property UsedTemplatePath As String
    Public Property UsedCleanTemplatePath As String
    Public Property SelectedTemplateFormat As String
    Public Property SelectedTemplateReason As String
    Public Property SelectedBaseOrientation As String
    Public Property SelectedScale As Double
    Public Property RequestedScaleStepOffset As Integer
    Public Property RequestedCenterSpacingStepOffset As Integer
    Public Property SelectedScaleRaw As Double
    Public Property BaseCandidateScale As Double
    Public Property PromotionApplied As Boolean
    Public Property PromotionRejected As Boolean
    Public Property PromotionFromScale As Double
    Public Property LongAsmDetected As Boolean
    Public Property LongAsmRatio As Double
    Public Property BaseVisibleArea As Double
    Public Property BaseRotationDegrees As Double
    Public Property BaseSelectionReason As String
    Public Property LayoutWinnerName As String
    Public Property LayoutVisibleArea As Double
    Public Property LayoutInsideFreeAreaMain As Boolean
    Public Property LayoutInsideFreeAreaRight As Boolean
    Public Property LayoutInsideFreeAreaBelow As Boolean
    Public Property LayoutBorderClear As Boolean
    Public Property LayoutReservedZonesClear As Boolean
    Public Property LayoutOverlapClear As Boolean
    Public Property FallbackLayoutUsed As Boolean
    Public Property FallbackLayoutReason As String
    Public Property PartsListCreated As Boolean
    Public Property PartsListUpdated As Boolean
    Public Property PartsListMethodUsed As String
    Public Property PartsListTableStyle As String
    Public Property PartsListSavedSettings As String
    Public Property PartsListRows As Integer
    Public Property PartsListColumns As Integer
    Public Property PartsListZone As ReservedZone
    Public Property FlatPatternRequested As Boolean
    Public Property FlatPatternInserted As Boolean
    Public Property FlatPatternMissing As Boolean
    Public Property FlatPatternMessage As String
    Public Property FlatPatternScale As Double
    Public Property FlatPatternRangeMinX As Double
    Public Property FlatPatternRangeMinY As Double
    Public Property FlatPatternRangeMaxX As Double
    Public Property FlatPatternRangeMaxY As Double
    Public Property Messages As List(Of String)
    Public Property Warnings As List(Of String)
    Public Property Errors As List(Of String)
    Public Property PlacedViews As List(Of PlacedViewInfo)
    Public Property ReservedZones As List(Of ReservedZone)
    Public Property TemplateEvaluations As List(Of String)

    Public Sub New()
        Messages = New List(Of String)()
        Warnings = New List(Of String)()
        Errors = New List(Of String)()
        PlacedViews = New List(Of PlacedViewInfo)()
        ReservedZones = New List(Of ReservedZone)()
        TemplateEvaluations = New List(Of String)()
    End Sub
End Class
