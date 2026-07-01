Option Strict On

Imports System.Globalization
Imports System.IO

''' <summary>Comparación de rutas cuando Solid Edge devuelve UNC y la app usa unidad mapeada (p. ej. Z:\ vs \\nas_conrad\...).</summary>
Public NotInheritable Class EspiraPathHelper
    Private Sub New()
    End Sub

    Public Shared Function AreEquivalentPaths(path1 As String, path2 As String) As Boolean
        If String.IsNullOrWhiteSpace(path1) OrElse String.IsNullOrWhiteSpace(path2) Then
            Return False
        End If

        Dim left As String = path1.Trim()
        Dim right As String = path2.Trim()
        If String.Equals(left, right, StringComparison.OrdinalIgnoreCase) Then
            Return True
        End If

        Try
            Dim fullLeft As String = Path.GetFullPath(left)
            Dim fullRight As String = Path.GetFullPath(right)
            If String.Equals(fullLeft, fullRight, StringComparison.OrdinalIgnoreCase) Then
                Return True
            End If
            left = fullLeft
            right = fullRight
        Catch
        End Try

        If Not String.Equals(Path.GetFileName(left), Path.GetFileName(right), StringComparison.OrdinalIgnoreCase) Then
            Return False
        End If

        Dim leftExists As Boolean = False
        Dim rightExists As Boolean = False
        Try : leftExists = File.Exists(left) : Catch : End Try
        Try : rightExists = File.Exists(right) : Catch : End Try

        If leftExists AndAlso rightExists Then
            Try
                Dim infoLeft As New FileInfo(left)
                Dim infoRight As New FileInfo(right)
                If infoLeft.Length <> infoRight.Length Then Return False
                Return Math.Abs((infoLeft.LastWriteTimeUtc - infoRight.LastWriteTimeUtc).TotalSeconds) <= 5.0R
            Catch
            End Try
        End If

        If leftExists OrElse rightExists Then
            Return True
        End If

        Return String.Equals(left, right, StringComparison.OrdinalIgnoreCase)
    End Function
End Class
