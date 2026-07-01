Option Strict Off

Imports System.IO
Imports System.Linq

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
    Public Property SourceAssemblyPaths As New List(Of String)()

    Public ReadOnly Property AssemblyHitCount As Integer
        Get
            Return If(SourceAssemblyPaths Is Nothing, 0, SourceAssemblyPaths.Count)
        End Get
    End Property

    Public Function IsCommonAcrossAssemblies(Optional minimumHits As Integer = 2) As Boolean
        Return AssemblyHitCount >= Math.Max(2, minimumHits)
    End Function

    Public Function GetSourceAssembliesDisplay(Optional maxItems As Integer = 3) As String
        If SourceAssemblyPaths Is Nothing OrElse SourceAssemblyPaths.Count = 0 Then Return ""
        Dim names = SourceAssemblyPaths.
            Select(Function(p) Path.GetFileNameWithoutExtension(If(p, ""))).
            Where(Function(n) Not String.IsNullOrWhiteSpace(n)).
            Distinct(StringComparer.OrdinalIgnoreCase).
            ToList()
        If names.Count = 0 Then Return ""
        If names.Count <= maxItems Then Return String.Join(" | ", names)
        Return String.Join(" | ", names.Take(maxItems)) & " | +" & (names.Count - maxItems).ToString()
    End Function
End Class

Public Class LaserCutGenerateResult
    Public Property Success As Boolean
    Public Property OutputFolder As String = ""
    Public Property DftPath As String = ""
    Public Property DxfPath As String = ""
    Public Property ExcelListPath As String = ""
    Public Property HardwareListPath As String = ""
    Public Property BendListPath As String = ""
    Public Property LaserLogPath As String = ""
    Public Property ErrorMessage As String = ""
End Class
