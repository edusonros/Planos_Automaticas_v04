Option Strict Off

Imports System.Collections.Generic
Imports System.Runtime.Serialization

<DataContract>
Public Class DftDimensionAnchoringBaselineEntry
    <DataMember> Public Property SheetName As String
    <DataMember> Public Property SheetComIndex As Integer
    <DataMember> Public Property DimensionIndex As Integer
    <DataMember> Public Property ViewName As String
    <DataMember> Public Property DimType As String
    <DataMember> Public Property NominalValue As Double
    <DataMember> Public Property HasNominalValue As Boolean
    <DataMember> Public Property MeasurementAxisEx As String
    <DataMember> Public Property TrackDistance As Double
    <DataMember> Public Property HasTrackDistance As Boolean
    <DataMember> Public Property PrimaryStateAtExport As String
    <DataMember> Public Property RelatedValidAtExport As Boolean

    <DataMember> Public Property Anchor0SheetX As Double
    <DataMember> Public Property Anchor0SheetY As Double
    <DataMember> Public Property Anchor1SheetX As Double
    <DataMember> Public Property Anchor1SheetY As Double
    <DataMember> Public Property Anchor0NormU As Double
    <DataMember> Public Property Anchor0NormV As Double
    <DataMember> Public Property Anchor1NormU As Double
    <DataMember> Public Property Anchor1NormV As Double
    <DataMember> Public Property KeyPointIndex0 As Integer = 1
    <DataMember> Public Property KeyPointIndex1 As Integer = 3

    <DataMember> Public Property Related0Kind As String
    <DataMember> Public Property Related1Kind As String
    <DataMember> Public Property ViewMinX As Double
    <DataMember> Public Property ViewMinY As Double
    <DataMember> Public Property ViewMaxX As Double
    <DataMember> Public Property ViewMaxY As Double
    <DataMember> Public Property ViewBboxValid As Boolean
    <DataMember> Public Property RangeCenterX As Double
    <DataMember> Public Property RangeCenterY As Double
End Class

<DataContract>
Public Class DftDimensionAnchoringBaselineFile
    <DataMember> Public Property SchemaVersion As Integer = 1
    <DataMember> Public Property CreatedAtUtc As String
    <DataMember> Public Property SourceDftPath As String
    <DataMember> Public Property SolidEdgeVersion As String
    <DataMember> Public Property EntryCount As Integer
    <DataMember> Public Property Entries As New List(Of DftDimensionAnchoringBaselineEntry)()
End Class

Public Class DftDimensionAnchoringBaselineExportResult
    Public Property Success As Boolean
    Public Property DftPath As String
    Public Property BaselinePath As String
    Public Property LogPath As String
    Public Property SolidEdgeVersion As String
    Public Property TotalDimensionsScanned As Integer
    Public Property EntriesExported As Integer
    Public Property EntriesSkipped As Integer
    Public ReadOnly Property ErrorMessages As New List(Of String)()
End Class

Public Class DftDimensionAnchoringBaselineReconnectOptions
    Public Property ChangedDftPath As String
    Public Property BaselinePath As String
    Public Property ApplyAdboRecreate As Boolean = False
End Class

Public Class DftDimensionAnchoringBaselineReconnectItemResult
    Public Property SheetName As String
    Public Property DimensionIndex As Integer
    Public Property BaselineFound As Boolean
    Public Property ChangedPrimaryState As String
    Public Property MatchClassification As String
    Public Property AdboAttempted As Boolean
    Public Property AdboSucceeded As Boolean
    Public Property AdboNewDimensionIndex As Integer
    Public Property SkipReason As String
    Public Property Detail As String
    Public Property TopCandidatesSummary As String
    Public Property VerifyVisualOk As Boolean
    Public Property VerifySelectSet As Boolean
    Public Property VerifyPrimaryState As String
    Public Property VerifyDetail As String
    Public Property BaselineNominalValue As Double
End Class

Public Class DftDimensionAnchoringBaselineReconnectResult
    Public Property Success As Boolean
    Public Property ChangedDftPath As String
    Public Property BaselinePath As String
    Public Property LogPath As String
    Public Property ApplyAdboRecreate As Boolean
    Public Property ItemsMatched As Integer
    Public Property ItemsNeedingRepair As Integer
    Public Property ItemsRepaired As Integer
    Public Property ItemsSkipped As Integer
    Public ReadOnly Property Items As New List(Of DftDimensionAnchoringBaselineReconnectItemResult)()
    Public ReadOnly Property ErrorMessages As New List(Of String)()
End Class
