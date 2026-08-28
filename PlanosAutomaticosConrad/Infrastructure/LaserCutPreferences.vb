Option Strict Off

Imports System.IO
Imports System.Runtime.Serialization
Imports System.Runtime.Serialization.Json

<DataContract>
Public Class LaserCutPreferencesSnapshot
    <DataMember> Public Property DftSearchFolder As String = String.Empty
    <DataMember> Public Property OutputFolder As String = String.Empty
End Class

Public NotInheritable Class LaserCutPreferences
    Private Shared ReadOnly SettingsDirectory As String =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PlanosAutomaticosConrad")

    Private Shared ReadOnly SettingsFilePath As String =
        Path.Combine(SettingsDirectory, "laser_cut_preferences.json")

    Private Sub New()
    End Sub

    Public Shared Function Load() As LaserCutPreferencesSnapshot
        Try
            If File.Exists(SettingsFilePath) Then
                Using fs As New FileStream(SettingsFilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                    Dim serializer As New DataContractJsonSerializer(GetType(LaserCutPreferencesSnapshot))
                    Dim loaded = CType(serializer.ReadObject(fs), LaserCutPreferencesSnapshot)
                    If loaded IsNot Nothing Then Return loaded
                End Using
            End If
        Catch
        End Try
        Return New LaserCutPreferencesSnapshot()
    End Function

    Public Shared Function TrySave(snapshot As LaserCutPreferencesSnapshot) As Boolean
        If snapshot Is Nothing Then Return False
        Try
            If Not Directory.Exists(SettingsDirectory) Then Directory.CreateDirectory(SettingsDirectory)
            Using fs As New FileStream(SettingsFilePath, FileMode.Create, FileAccess.Write, FileShare.None)
                Dim serializer As New DataContractJsonSerializer(GetType(LaserCutPreferencesSnapshot))
                serializer.WriteObject(fs, snapshot)
            End Using
            Return True
        Catch
            Return False
        End Try
    End Function
End Class
