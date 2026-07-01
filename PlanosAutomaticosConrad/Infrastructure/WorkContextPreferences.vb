Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.Serialization
Imports System.Runtime.Serialization.Json

''' <summary>Valores del cajetín que pueden fijarse por perfil de trabajo / cliente.</summary>
<DataContract>
Public Class WorkContextCajetinDefaults
    <DataMember> Public Property Cliente As String = String.Empty
    <DataMember> Public Property FixCliente As Boolean
    <DataMember> Public Property Proyecto As String = String.Empty
    <DataMember> Public Property FixProyecto As Boolean
    <DataMember> Public Property Pedido As String = String.Empty
    <DataMember> Public Property FixPedido As Boolean
    <DataMember> Public Property Plano As String = String.Empty
    <DataMember> Public Property FixPlano As Boolean
    <DataMember> Public Property Titulo As String = String.Empty
    <DataMember> Public Property FixTitulo As Boolean
    <DataMember> Public Property Revision As String = String.Empty
    <DataMember> Public Property FixRevision As Boolean
    <DataMember> Public Property Autor As String = String.Empty
    <DataMember> Public Property FixAutor As Boolean
End Class

<DataContract>
Public Class WorkContextProfile
    <DataMember> Public Property Id As String = Guid.NewGuid().ToString("N")
    <DataMember> Public Property Name As String = "General"
    <DataMember> Public Property OutputRootFolder As String = MasterOutputPathService.DefaultRootFolder
    <DataMember> Public Property Cajetin As WorkContextCajetinDefaults = New WorkContextCajetinDefaults()

    Public Function CloneShallow() As WorkContextProfile
        Dim copy As New WorkContextProfile() With {
            .Id = Id,
            .Name = Name,
            .OutputRootFolder = OutputRootFolder,
            .Cajetin = CloneCajetinDefaults(Cajetin)
        }
        Return copy
    End Function

    Private Shared Function CloneCajetinDefaults(source As WorkContextCajetinDefaults) As WorkContextCajetinDefaults
        If source Is Nothing Then Return New WorkContextCajetinDefaults()
        Return New WorkContextCajetinDefaults() With {
            .Cliente = source.Cliente,
            .FixCliente = source.FixCliente,
            .Proyecto = source.Proyecto,
            .FixProyecto = source.FixProyecto,
            .Pedido = source.Pedido,
            .FixPedido = source.FixPedido,
            .Plano = source.Plano,
            .FixPlano = source.FixPlano,
            .Titulo = source.Titulo,
            .FixTitulo = source.FixTitulo,
            .Revision = source.Revision,
            .FixRevision = source.FixRevision,
            .Autor = source.Autor,
            .FixAutor = source.FixAutor
        }
    End Function
End Class

<DataContract>
Public Class WorkContextStore
    <DataMember> Public Property ActiveProfileId As String = String.Empty
    <DataMember> Public Property Profiles As List(Of WorkContextProfile) = New List(Of WorkContextProfile)()
End Class

Public NotInheritable Class WorkContextPreferences
    Private Shared ReadOnly SettingsDirectory As String =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PlanosAutomaticosConrad")

    Private Shared ReadOnly SettingsFilePath As String =
        Path.Combine(SettingsDirectory, "work_context.json")

    Private Sub New()
    End Sub

    Public Shared Function LoadStore() As WorkContextStore
        Try
            If Not File.Exists(SettingsFilePath) Then Return CreateDefaultStore()
            Using fs As New FileStream(SettingsFilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                Dim serializer As New DataContractJsonSerializer(GetType(WorkContextStore))
                Dim store = TryCast(serializer.ReadObject(fs), WorkContextStore)
                Return NormalizeStore(store)
            End Using
        Catch
            Return CreateDefaultStore()
        End Try
    End Function

    Public Shared Function TrySaveStore(store As WorkContextStore) As Boolean
        If store Is Nothing Then Return False
        store = NormalizeStore(store)
        Try
            If Not Directory.Exists(SettingsDirectory) Then Directory.CreateDirectory(SettingsDirectory)
            Using fs As New FileStream(SettingsFilePath, FileMode.Create, FileAccess.Write, FileShare.None)
                Dim serializer As New DataContractJsonSerializer(GetType(WorkContextStore))
                serializer.WriteObject(fs, store)
            End Using
            Return True
        Catch
            Return False
        End Try
    End Function

    Public Shared Function GetActiveProfile() As WorkContextProfile
        Dim store = LoadStore()
        Dim active = store.Profiles.FirstOrDefault(Function(p) String.Equals(p.Id, store.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
        If active Is Nothing Then active = store.Profiles.FirstOrDefault()
        Return If(active, CreateDefaultProfile())
    End Function

    Public Shared Function SetActiveProfile(profileId As String) As WorkContextProfile
        Dim store = LoadStore()
        Dim profile = store.Profiles.FirstOrDefault(Function(p) String.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase))
        If profile Is Nothing Then profile = store.Profiles.FirstOrDefault()
        If profile Is Nothing Then
            profile = CreateDefaultProfile()
            store.Profiles.Add(profile)
        End If

        store.ActiveProfileId = profile.Id
        TrySaveStore(store)
        Return profile
    End Function

    Public Shared Function UpsertProfile(profile As WorkContextProfile) As WorkContextProfile
        If profile Is Nothing Then Return GetActiveProfile()
        Dim store = LoadStore()
        Dim index = store.Profiles.FindIndex(Function(p) String.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase))
        If index < 0 Then
            store.Profiles.Add(profile)
        Else
            store.Profiles(index) = profile
        End If
        store.ActiveProfileId = profile.Id
        TrySaveStore(store)
        Return profile
    End Function

    Public Shared Function DeleteProfile(profileId As String) As Boolean
        Dim store = LoadStore()
        If store.Profiles.Count <= 1 Then Return False
        Dim removed = store.Profiles.RemoveAll(Function(p) String.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase)) > 0
        If Not removed Then Return False
        If String.Equals(store.ActiveProfileId, profileId, StringComparison.OrdinalIgnoreCase) Then
            store.ActiveProfileId = store.Profiles(0).Id
        End If
        Return TrySaveStore(store)
    End Function

    Public Shared Sub ApplyProfileOutputRoot(profile As WorkContextProfile)
        Dim root As String = If(profile Is Nothing, String.Empty, profile.OutputRootFolder)
        MasterOutputPathService.SetConfiguredRootFolder(root)
    End Sub

    Public Shared Sub ApplyFixedCajetinToMetadata(profile As WorkContextProfile, data As DrawingMetadataInput)
        If profile Is Nothing OrElse data Is Nothing OrElse profile.Cajetin Is Nothing Then Return
        Dim c = profile.Cajetin
        ApplyFixedString(c.FixCliente, c.Cliente, Sub(v) data.Cliente = v)
        ApplyFixedString(c.FixProyecto, c.Proyecto, Sub(v) data.Proyecto = v)
        ApplyFixedString(c.FixPedido, c.Pedido, Sub(v) data.Pedido = v)
        ApplyFixedString(c.FixPlano, c.Plano, Sub(v) data.Plano = v)
        ApplyFixedString(c.FixAutor, c.Autor, Sub(v) data.Autor = v)
    End Sub

    Private Shared Sub ApplyFixedString(isFixed As Boolean, value As String, assign As Action(Of String))
        If Not isFixed Then Return
        assign(If(value, String.Empty).Trim())
    End Sub

    Private Shared Function CreateDefaultStore() As WorkContextStore
        Dim profile = CreateDefaultProfile()
        Return New WorkContextStore() With {
            .ActiveProfileId = profile.Id,
            .Profiles = New List(Of WorkContextProfile) From {profile}
        }
    End Function

    Private Shared Function CreateDefaultProfile() As WorkContextProfile
        Return New WorkContextProfile() With {
            .Name = "General",
            .OutputRootFolder = MasterOutputPathService.DefaultRootFolder
        }
    End Function

    Private Shared Function NormalizeStore(store As WorkContextStore) As WorkContextStore
        If store Is Nothing Then Return CreateDefaultStore()
        If store.Profiles Is Nothing Then store.Profiles = New List(Of WorkContextProfile)()
        If store.Profiles.Count = 0 Then store.Profiles.Add(CreateDefaultProfile())

        For Each profile In store.Profiles
            If profile Is Nothing Then Continue For
            If String.IsNullOrWhiteSpace(profile.Id) Then profile.Id = Guid.NewGuid().ToString("N")
            If String.IsNullOrWhiteSpace(profile.Name) Then profile.Name = "Sin nombre"
            If String.IsNullOrWhiteSpace(profile.OutputRootFolder) Then
                profile.OutputRootFolder = MasterOutputPathService.DefaultRootFolder
            End If
            If profile.Cajetin Is Nothing Then profile.Cajetin = New WorkContextCajetinDefaults()
            profile.Cajetin.FixTitulo = False
            profile.Cajetin.FixRevision = False
        Next

        If String.IsNullOrWhiteSpace(store.ActiveProfileId) OrElse
           Not store.Profiles.Any(Function(p) String.Equals(p.Id, store.ActiveProfileId, StringComparison.OrdinalIgnoreCase)) Then
            store.ActiveProfileId = store.Profiles(0).Id
        End If

        Return store
    End Function
End Class
