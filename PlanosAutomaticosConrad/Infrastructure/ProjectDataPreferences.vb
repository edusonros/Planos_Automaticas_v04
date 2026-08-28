Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Runtime.Serialization
Imports System.Runtime.Serialization.Json

''' <summary>Datos comunes a todas las piezas de un proyecto (cajetín compartido).</summary>
<DataContract>
Public Class ProjectDataSnapshot
    <DataMember> Public Property Cliente As String = String.Empty
    <DataMember> Public Property Pedido As String = String.Empty
    <DataMember> Public Property Proyecto As String = String.Empty
    <DataMember> Public Property Autor As String = String.Empty
    <DataMember> Public Property Revision As String = String.Empty
    <DataMember> Public Property LastUpdatedIso As String = String.Empty
End Class

Public NotInheritable Class ProjectDataPreferences
    Private Shared ReadOnly SettingsDirectory As String =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PlanosAutomaticosConrad")

    Private Shared ReadOnly SettingsFilePath As String =
        Path.Combine(SettingsDirectory, "project_data.json")

    Private Sub New()
    End Sub

    Public Shared Function Load() As ProjectDataSnapshot
        Try
            If File.Exists(SettingsFilePath) Then
                Using fs As New FileStream(SettingsFilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                    Dim serializer As New DataContractJsonSerializer(GetType(ProjectDataSnapshot))
                    Dim loaded = CType(serializer.ReadObject(fs), ProjectDataSnapshot)
                    If loaded IsNot Nothing Then Return loaded
                End Using
            End If
        Catch
        End Try

        Return MigrateFromMetadataMemory()
    End Function

    Private Shared Function MigrateFromMetadataMemory() As ProjectDataSnapshot
        Dim snapshot As New ProjectDataSnapshot()
        Try
            Dim legacy = MetadataPreferences.Load()
            If legacy Is Nothing Then Return snapshot
            snapshot.Cliente = If(legacy.Cliente, String.Empty).Trim()
            snapshot.Pedido = If(legacy.Pedido, String.Empty).Trim()
            snapshot.Proyecto = If(legacy.Proyecto, String.Empty).Trim()
            snapshot.Autor = If(legacy.Autor, String.Empty).Trim()
            snapshot.Revision = If(legacy.Revision, String.Empty).Trim()
        Catch
        End Try
        Return snapshot
    End Function

    Public Shared Function TrySave(snapshot As ProjectDataSnapshot) As Boolean
        If snapshot Is Nothing Then Return False
        Try
            snapshot.LastUpdatedIso = Date.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            If Not Directory.Exists(SettingsDirectory) Then Directory.CreateDirectory(SettingsDirectory)
            Using fs As New FileStream(SettingsFilePath, FileMode.Create, FileAccess.Write, FileShare.None)
                Dim serializer As New DataContractJsonSerializer(GetType(ProjectDataSnapshot))
                serializer.WriteObject(fs, snapshot)
            End Using
            Return True
        Catch
            Return False
        End Try
    End Function

    Public Shared Sub ApplyToMetadataInput(data As DrawingMetadataInput, snapshot As ProjectDataSnapshot)
        If data Is Nothing OrElse snapshot Is Nothing Then Return

        If Not String.IsNullOrWhiteSpace(snapshot.Cliente) Then
            data.Cliente = snapshot.Cliente.Trim()
            data.ClienteSource = "proyecto"
        End If
        If Not String.IsNullOrWhiteSpace(snapshot.Pedido) Then
            data.Pedido = snapshot.Pedido.Trim()
            data.PedidoSource = "proyecto"
        End If
        If Not String.IsNullOrWhiteSpace(snapshot.Proyecto) Then
            data.Proyecto = snapshot.Proyecto.Trim()
            data.ProyectoSource = "proyecto"
        End If
        If Not String.IsNullOrWhiteSpace(snapshot.Autor) Then
            data.Autor = snapshot.Autor.Trim()
            data.AutorSource = "proyecto"
        End If
        If Not String.IsNullOrWhiteSpace(snapshot.Revision) Then
            data.Revision = snapshot.Revision.Trim()
            data.RevisionSource = "proyecto"
        End If
    End Sub

    Public Shared Function BuildSnapshotFromUi(cliente As String,
                                               pedido As String,
                                               proyecto As String,
                                               autor As String,
                                               revision As String) As ProjectDataSnapshot
        Return New ProjectDataSnapshot() With {
            .Cliente = If(cliente, String.Empty).Trim(),
            .Pedido = If(pedido, String.Empty).Trim(),
            .Proyecto = If(proyecto, String.Empty).Trim(),
            .Autor = If(autor, String.Empty).Trim(),
            .Revision = If(revision, String.Empty).Trim()
        }
    End Function
End Class
