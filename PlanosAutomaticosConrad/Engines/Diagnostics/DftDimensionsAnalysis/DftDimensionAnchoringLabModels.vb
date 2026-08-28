Option Strict Off

Imports System.Collections.Generic

Public Enum DftDimensionAnchoringLabRepairMode
    None = 0
    SetKeyPoint = 1
    AdboRecreate = 2
End Enum

Public Class DftDimensionAnchoringLabOptions
    Public Property DftPath As String
    ''' <summary>Ordinal entre hojas de trabajo (sin plantillas A4/A3/2D Model). 1 = primera hoja con plano.</summary>
    Public Property SheetIndex As Integer = 1
    ''' <summary>Opcional: nombre exacto de hoja (p. ej. Hoja1). Tiene prioridad sobre SheetIndex.</summary>
    Public Property SheetName As String
    Public Property DimensionIndex As Integer = 2
    Public Property RepairMode As DftDimensionAnchoringLabRepairMode = DftDimensionAnchoringLabRepairMode.None

    Public Property ApplyRepair As Boolean
        Get
            Return RepairMode <> DftDimensionAnchoringLabRepairMode.None
        End Get
        Set(value As Boolean)
            If value AndAlso RepairMode = DftDimensionAnchoringLabRepairMode.None Then
                RepairMode = DftDimensionAnchoringLabRepairMode.SetKeyPoint
            ElseIf Not value Then
                RepairMode = DftDimensionAnchoringLabRepairMode.None
            End If
        End Set
    End Property
End Class

Public Class SheetCatalogEntrySnapshot
    Public Property ComIndex As Integer
    Public Property Name As String
    Public Property IsTemplate As Boolean
    Public Property WorkingOrdinal As Integer
    Public Property DimensionCount As Integer
End Class

Public Class DimensionKeyPointSnapshot
    Public Property Index As Integer
    Public Property X As Double
    Public Property Y As Double
    Public Property Z As Double
    Public Property KeyPointTypeText As String
    Public Property HandleType As Integer
    Public Property ReadError As String
End Class

Public Class DimensionAnchoringRepairActionSnapshot
    Public Property ActionName As String
    Public Property Success As Boolean
    Public Property Detail As String
End Class

Public Class DimensionAnchoringStateSnapshot
    Public Property StatusOfDimension As String
    Public Property KeyPointCount As Integer
    Public ReadOnly Property KeyPoints As New List(Of DimensionKeyPointSnapshot)()
    Public Property RelatedCount As Integer
    Public ReadOnly Property RelatedObjects As New List(Of DimensionRelatedSnapshot)()
    Public Property MeasurementAxisEx As String
    Public Property Value As String
    Public Property DimType As String
    Public Property PrimaryState As String
    Public Property MatchClassification As String
    Public Property GetRelatedFailed As Boolean
    Public Property RelatedInvalid As Boolean
End Class

Public Class DftDimensionAnchoringLabResult
    Public Property Success As Boolean
    Public Property DftPath As String
    Public Property LogPath As String
    Public Property SolidEdgeVersion As String
    Public Property SheetIndex As Integer
    Public Property ComSheetIndex As Integer
    Public Property SheetName As String
    Public Property DimensionIndex As Integer
    Public ReadOnly Property SheetCatalog As New List(Of SheetCatalogEntrySnapshot)()
    Public Property ApplyRepairAttempted As Boolean
    Public Property RepairMode As String
    Public Property RepairApplied As Boolean
    Public Property RepairSkippedReason As String
    Public Property AdboRecreateSucceeded As Boolean
    Public Property AdboNewDimensionIndex As Integer
    Public Property Before As DimensionAnchoringStateSnapshot
    Public Property After As DimensionAnchoringStateSnapshot
    Public Property AfterOriginal As DimensionAnchoringStateSnapshot
    Public Property AfterAdbo As DimensionAnchoringStateSnapshot
    Public ReadOnly Property RepairActions As New List(Of DimensionAnchoringRepairActionSnapshot)()
    Public ReadOnly Property ErrorMessages As New List(Of String)()
End Class
