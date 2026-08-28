Imports System.IO

Public NotInheritable Class OutputPathService
    Private Sub New()
    End Sub

    ''' <summary>Carpeta por defecto: la misma que el archivo de pieza (.par/.psm/.asm).</summary>
    Public Shared Function BuildDefaultOutputFolder(modelPath As String) As String
        If String.IsNullOrWhiteSpace(modelPath) Then Return String.Empty
        Try
            Dim folder As String = Path.GetDirectoryName(modelPath)
            If String.IsNullOrWhiteSpace(folder) Then Return String.Empty
            Return folder
        Catch
            Return String.Empty
        End Try
    End Function

    Public Shared Function BuildBaseOutputName(modelPath As String) As String
        If String.IsNullOrWhiteSpace(modelPath) Then Return String.Empty
        Return Path.GetFileNameWithoutExtension(modelPath)
    End Function

    Public Shared Function BuildDraftOutputPath(modelPath As String, outputFolder As String) As String
        Dim baseName As String = BuildBaseOutputName(modelPath)
        If String.IsNullOrWhiteSpace(baseName) Then Return String.Empty

        Dim folder As String = If(String.IsNullOrWhiteSpace(outputFolder),
                                  BuildDefaultOutputFolder(modelPath),
                                  outputFolder.Trim())
        If String.IsNullOrWhiteSpace(folder) Then Return String.Empty

        Return Path.Combine(folder, baseName & ".dft")
    End Function

    Public Shared Function GetNextAvailablePath(path As String) As String
        Return path
    End Function

    Public Shared Function FileExists(path As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(path) AndAlso File.Exists(path)
    End Function
End Class
