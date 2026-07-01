Option Strict Off

Imports System.IO
Imports System.Linq

''' <summary>Localiza DFT individuales generados por el batch (raíz de sesión, subcarpeta DFT, etc.).</summary>
Public NotInheritable Class LaserCutDraftPathResolver
    Private Sub New()
    End Sub

    Public Shared Function Resolve(piece As LaserCutPieceInfo, ParamArray searchRoots() As String) As String
        If piece Is Nothing Then Return String.Empty

        If Not String.IsNullOrWhiteSpace(piece.SourceDftPath) AndAlso File.Exists(piece.SourceDftPath) Then
            piece.SourceDftPath = Path.GetFullPath(piece.SourceDftPath)
            Return piece.SourceDftPath
        End If

        If String.IsNullOrWhiteSpace(piece.FilePath) Then Return String.Empty
        Dim stem As String = Path.GetFileNameWithoutExtension(piece.FilePath)
        If String.IsNullOrWhiteSpace(stem) Then Return String.Empty

        Dim dirs As New List(Of String)()
        If searchRoots IsNot Nothing Then
            For Each root In searchRoots
                If String.IsNullOrWhiteSpace(root) Then Continue For
                Dim trimmed As String = root.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                dirs.Add(trimmed)
                dirs.Add(Path.Combine(trimmed, "DFT"))
                dirs.Add(Path.Combine(trimmed, "planos DFT"))
            Next
        End If

        For Each searchDir In dirs.Distinct(StringComparer.OrdinalIgnoreCase)
            If Not Directory.Exists(searchDir) Then Continue For
            Dim found As String = FindInDirectory(searchDir, stem)
            If Not String.IsNullOrWhiteSpace(found) Then
                piece.SourceDftPath = found
                Return found
            End If
        Next

        Return String.Empty
    End Function

    Private Shared Function FindInDirectory(searchDir As String, stem As String) As String
        Dim directNames As String() = {
            stem & ".dft",
            stem & "_DIMLAB_REF_TEST.dft"
        }
        For Each name In directNames
            Dim candidate As String = Path.Combine(searchDir, name)
            If File.Exists(candidate) Then Return Path.GetFullPath(candidate)
        Next

        Dim numbered = Directory.GetFiles(searchDir, stem & "_*.dft", SearchOption.TopDirectoryOnly).
            OrderByDescending(Function(f) File.GetLastWriteTimeUtc(f)).
            ToList()
        If numbered.Count > 0 Then Return numbered(0)

        Dim anyMatch = Directory.GetFiles(searchDir, stem & "*.dft", SearchOption.TopDirectoryOnly).
            OrderByDescending(Function(f) File.GetLastWriteTimeUtc(f)).
            ToList()
        If anyMatch.Count > 0 Then Return anyMatch(0)

        Return String.Empty
    End Function
End Class
