Option Strict Off

Imports System
Imports System.Collections.Generic

Namespace AxisInsertion

    ''' <summary>insertar ejes automáticos en DFT — modelos y estados.</summary>
    Public Enum DftAxesDecisionStatus
        CreatedOk
        CreatedButUnconnected
        CreatedRangeSuspicious
        SkipDuplicate
        SkipIsometric
        SkipNoCenter
        SkipNoSheetCoords
        SkipAmbiguous
        SkipTooSmall
        SkipOutsideView
        SkipDecorative
        SkipDiagnosticOnly
        SdkMethodNotConfirmed
        ComError
        PendingSdk
    End Enum

    Public Class DftAutomaticAxesSettings
        ''' <summary>apply | diagnostic</summary>
        Public Property Mode As String = "apply"
        Public Property CreateCenterMarks As Boolean = True
        Public Property CreateCenterLines As Boolean = False
        ''' <summary>Eje de simetría axial en vistas de perfil (piezas de revolución).</summary>
        Public Property CreateAxialCenterLines As Boolean = True
        Public Property ExcludeIsometric As Boolean = True
        Public Property MinCircleRadiusSheet As Double = 0.0008R
        Public Property DuplicateToleranceSheet As Double = 0.001R
        Public Property EnablePhase2Diagnostics As Boolean = True
    End Class

    Public Class DftAutomaticAxesCircleRecord
        Public Property SheetIndex As Integer
        Public Property SheetName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property CircleIndex As Integer
        Public Property RawCenterX As Double = Double.NaN
        Public Property RawCenterY As Double = Double.NaN
        Public Property SheetCenterX As Double = Double.NaN
        Public Property SheetCenterY As Double = Double.NaN
        Public Property RadiusSheet As Double = Double.NaN
        Public Property Decision As DftAxesDecisionStatus
        Public Property Notes As String
    End Class

    Public Class DftAutomaticAxesCenterMarkRecord
        Public Property SheetName As String
        Public Property ViewName As String
        Public Property CircleIndex As Integer
        Public Property SdkMethod As String
        Public Property CenterX As Double = Double.NaN
        Public Property CenterY As Double = Double.NaN
        Public Property RangeMinX As Double = Double.NaN
        Public Property RangeMinY As Double = Double.NaN
        Public Property RangeMaxX As Double = Double.NaN
        Public Property RangeMaxY As Double = Double.NaN
        Public Property KeyPointCount As Integer = -1
        Public Property ConnectObjectType As String
        Public Property Status As DftAxesDecisionStatus
        Public Property Notes As String
        Public Property IsExisting As Boolean
    End Class

    Public Class DftAutomaticAxesCenterLineRecord
        Public Property SheetName As String
        Public Property ViewName As String
        Public Property Orientation As String
        Public Property SdkMethod As String
        Public Property StartX As Double = Double.NaN
        Public Property StartY As Double = Double.NaN
        Public Property EndX As Double = Double.NaN
        Public Property EndY As Double = Double.NaN
        Public Property Status As DftAxesDecisionStatus
        Public Property Notes As String
        Public Property IsExisting As Boolean
    End Class

    Public Class DftAutomaticAxesViewRecord
        Public Property SheetIndex As Integer
        Public Property SheetName As String
        Public Property ViewIndex As Integer
        Public Property ViewName As String
        Public Property ViewType As String
        Public Property ScaleFactor As Double = Double.NaN
        Public Property BboxMinX As Double = Double.NaN
        Public Property BboxMinY As Double = Double.NaN
        Public Property BboxMaxX As Double = Double.NaN
        Public Property BboxMaxY As Double = Double.NaN
        Public Property IsometricSkip As Boolean
        Public Property SkipReason As String
    End Class

    Public Class DftAutomaticAxesResult
        Public Property Success As Boolean
        Public Property DftPath As String
        Public Property SolidEdgeVersion As String
        Public Property Settings As DftAutomaticAxesSettings
        Public Property LogPath As String
        Public Property Sheets As New List(Of String)()
        Public Property Views As New List(Of DftAutomaticAxesViewRecord)()
        Public Property Circles As New List(Of DftAutomaticAxesCircleRecord)()
        Public Property CenterMarks As New List(Of DftAutomaticAxesCenterMarkRecord)()
        Public Property CenterLines As New List(Of DftAutomaticAxesCenterLineRecord)()
        Public Property PendingSdk As New List(Of String)()
        Public Property ComErrors As New List(Of String)()
        Public Property Summary As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)

        Public Sub Bump(key As String, Optional amount As Integer = 1)
            Dim current As Integer = 0
            If Summary.TryGetValue(key, current) Then
                Summary(key) = current + amount
            Else
                Summary(key) = amount
            End If
        End Sub
    End Class

End Namespace
