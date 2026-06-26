Option Strict Off

Public Class LaserCutPieceInfo
    Public Property Include As Boolean = True
    Public Property FilePath As String = ""
    Public Property FileName As String = ""
    Public Property FileNameNoExt As String = ""
    Public Property FileType As String = ""
    Public Property ThicknessMm As Double? = Nothing
    Public Property ThicknessText As String = ""
    Public Property Material As String = ""
    Public Property Quantity As Integer = 1
    Public Property IsSheetMetal As Boolean = False
    Public Property HasFlatPattern As Boolean? = Nothing
    Public Property IsBent As Boolean? = Nothing
    Public Property SourceDftPath As String = ""
    Public Property Status As String = "Pendiente"
    Public Property Notes As String = ""
    Public Property PlacedViewMode As String = ""
End Class

Public Class LaserCutGenerateResult
    Public Property Success As Boolean
    Public Property OutputFolder As String = ""
    Public Property ExcelListPath As String = ""
    Public Property HardwareListPath As String = ""
    Public Property BendListPath As String = ""
    Public Property ErrorMessage As String = ""
End Class
