Imports System.IO

Public NotInheritable Class OutputPathService
    Private Sub New()
    End Sub

    Public Shared Function BuildDefaultOutputFolder(modelPath As String) As String
        Dim currentSession = MasterOutputPathService.CurrentSessionFolder
        If Not String.IsNullOrWhiteSpace(currentSession) Then Return currentSession
        Return MasterOutputPathService.RootFolder
    End Function

    Public Shared Function BuildBaseOutputName(modelPath As String) As String
        If String.IsNullOrWhiteSpace(modelPath) Then Return String.Empty
        Return Path.GetFileNameWithoutExtension(modelPath)
    End Function

    Public Shared Function BuildDraftOutputPath(modelPath As String, outputFolder As String) As String
        Return MasterOutputPathService.BuildPathForModel(modelPath)
    End Function

    Public Shared Function GetNextAvailablePath(path As String) As String
        Return path
    End Function

    Public Shared Function FileExists(path As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(path) AndAlso File.Exists(path)
    End Function
End Class
