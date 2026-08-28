Option Strict Off

Imports System.Globalization
Imports System.IO

''' <summary>
''' Compatibilidad con laboratorios: delega en MasterOutputPathService (sin numeracion 0000-9999).
''' </summary>
Public NotInheritable Class LaboratoryOutputPathService
    Public Shared ReadOnly Property RootFolder As String
        Get
            Return MasterOutputPathService.RootFolder
        End Get
    End Property

    Private Sub New()
    End Sub

    Public Shared Function EnsureRootFolder() As String
        Return MasterOutputPathService.EnsureRootFolder()
    End Function

    Public Shared Function AllocateNextSequenceNumber() As Integer
        Return 0
    End Function

    Public Shared Function FormatSequence(sequence As Integer) As String
        Return String.Empty
    End Function

    Public Shared Function BuildNumberedDftCopyPath(sourcePath As String, sequence As Integer) As String
        Return MasterOutputPathService.BuildPath(Path.GetFileName(sourcePath))
    End Function

    Public Shared Function BuildNumberedLogPath(sequence As Integer, sourcePath As String, logSuffix As String) As String
        Return MasterOutputPathService.BuildTextLogPath(sourcePath)
    End Function

    Public Shared Function BuildNumberedGlobalLogPath(sequence As Integer, label As String) As String
        Dim fileName As String = If(String.IsNullOrWhiteSpace(label), "resumen.txt", label & ".txt")
        Return MasterOutputPathService.BuildGlobalSummaryPath(fileName)
    End Function

    Public Shared Function CopySourceDftToNumberedPath(sourcePath As String, ByRef sequence As Integer) As String
        sequence = 0
        Return FileBackupBeforeModifyService.PrepareFileForModification(sourcePath)
    End Function
End Class
