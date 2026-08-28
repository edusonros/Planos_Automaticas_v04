Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Runtime.Serialization
Imports System.Runtime.Serialization.Json

''' <summary>Memoria persistente de metadatos (últimos valores de cajetín y PART LIST).</summary>
<DataContract>
Public Class MetadataMemorySnapshot
    <DataMember> Public Property LastDftPath As String = String.Empty
    <DataMember> Public Property Cliente As String = String.Empty
    <DataMember> Public Property Proyecto As String = String.Empty
    <DataMember> Public Property Pedido As String = String.Empty
    <DataMember> Public Property Plano As String = String.Empty
    <DataMember> Public Property Titulo As String = String.Empty
    <DataMember> Public Property Revision As String = String.Empty
    <DataMember> Public Property Autor As String = String.Empty
    <DataMember> Public Property FechaIso As String = String.Empty
    <DataMember> Public Property Numero As String = String.Empty
    <DataMember> Public Property Cantidad As String = String.Empty
    <DataMember> Public Property NombreArchivo As String = String.Empty
    <DataMember> Public Property Denominacion As String = String.Empty
    <DataMember> Public Property Material As String = String.Empty
    <DataMember> Public Property Espesor As String = String.Empty
    <DataMember> Public Property LargoL As String = String.Empty
    <DataMember> Public Property AltoH As String = String.Empty
    <DataMember> Public Property DatoD As String = String.Empty
    <DataMember> Public Property Peso As String = String.Empty
End Class

Public NotInheritable Class MetadataPreferences
    Private Shared ReadOnly SettingsDirectory As String =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PlanosAutomaticosConrad")

    Private Shared ReadOnly SettingsFilePath As String =
        Path.Combine(SettingsDirectory, "metadata_memory.json")

    Private Sub New()
    End Sub

    Public Shared Function Load() As MetadataMemorySnapshot
        Try
            If Not File.Exists(SettingsFilePath) Then Return New MetadataMemorySnapshot()
            Using fs As New FileStream(SettingsFilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                Dim serializer As New DataContractJsonSerializer(GetType(MetadataMemorySnapshot))
                Return CType(serializer.ReadObject(fs), MetadataMemorySnapshot)
            End Using
        Catch
            Return New MetadataMemorySnapshot()
        End Try
    End Function

    Public Shared Function TrySave(snapshot As MetadataMemorySnapshot) As Boolean
        If snapshot Is Nothing Then Return False
        Try
            If Not Directory.Exists(SettingsDirectory) Then Directory.CreateDirectory(SettingsDirectory)
            Using fs As New FileStream(SettingsFilePath, FileMode.Create, FileAccess.Write, FileShare.None)
                Dim serializer As New DataContractJsonSerializer(GetType(MetadataMemorySnapshot))
                serializer.WriteObject(fs, snapshot)
            End Using
            Return True
        Catch
            Return False
        End Try
    End Function

    Public Shared Sub CopyFromInput(target As MetadataMemorySnapshot,
                                    data As DrawingMetadataInput,
                                    Optional dftPath As String = Nothing,
                                    Optional includePartList As Boolean = True)
        If target Is Nothing OrElse data Is Nothing Then Return
        If Not String.IsNullOrWhiteSpace(dftPath) Then target.LastDftPath = dftPath.Trim()
        target.Cliente = If(data.Cliente, String.Empty).Trim()
        target.Proyecto = If(data.Proyecto, String.Empty).Trim()
        target.Pedido = If(data.Pedido, String.Empty).Trim()
        target.Plano = If(data.Plano, String.Empty).Trim()
        target.Titulo = If(data.Titulo, String.Empty).Trim()
        target.Revision = If(data.Revision, String.Empty).Trim()
        target.Autor = If(data.Autor, String.Empty).Trim()
        If data.Fecha <> Date.MinValue Then
            target.FechaIso = data.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        End If
        If Not includePartList Then Return

        target.Numero = If(data.Numero, String.Empty).Trim()
        target.Cantidad = If(data.Cantidad, String.Empty).Trim()
        target.NombreArchivo = If(data.NombreArchivo, String.Empty).Trim()
        target.Denominacion = If(data.Denominacion, String.Empty).Trim()
        target.Material = If(data.Material, String.Empty).Trim()
        target.Espesor = If(data.Espesor, String.Empty).Trim()
        target.LargoL = If(data.LargoL, String.Empty).Trim()
        target.AltoH = If(data.AltoH, String.Empty).Trim()
        target.DatoD = If(data.DatoD, String.Empty).Trim()
        target.Peso = If(data.Peso, String.Empty).Trim()
    End Sub
End Class
