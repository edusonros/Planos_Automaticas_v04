Option Strict On

Imports System.IO

''' <summary>Persistencia simple de la preferencia de tema.</summary>
Public NotInheritable Class UiThemePreferences
    Private Const PreferenceFileName As String = "ui_theme.txt"

    Private Sub New()
    End Sub

    Public Shared Function IsDarkModeEnabled() As Boolean
        Try
            Dim preferencePath = ResolvePreferencePath()
            If Not File.Exists(preferencePath) Then Return True
            Dim value = File.ReadAllText(preferencePath).Trim()
            Return String.Equals(value, "dark", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(value, "1", StringComparison.Ordinal) OrElse
                   String.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
        Catch
            Return True
        End Try
    End Function

    Public Shared Sub SaveDarkModeEnabled(enabled As Boolean)
        Try
            Dim preferencePath = ResolvePreferencePath()
            Dim parentFolder = IO.Path.GetDirectoryName(preferencePath)
            If Not String.IsNullOrWhiteSpace(parentFolder) AndAlso Not IO.Directory.Exists(parentFolder) Then
                IO.Directory.CreateDirectory(parentFolder)
            End If
            File.WriteAllText(preferencePath, If(enabled, "dark", "light"))
        Catch
        End Try
    End Sub

    Private Shared Function ResolvePreferencePath() As String
        Return IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PlanosAutomaticosConrad",
            PreferenceFileName)
    End Function
End Class
