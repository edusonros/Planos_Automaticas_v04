Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Runtime.InteropServices

''' <summary>
''' Lectura/escritura de PropertySets Solid Edge (nombres ES/EN) y convenciones cajetín CADEBRO.
''' Alineado con Planos_Automaticos-main / SolidEdgePropertyService.
''' </summary>
Public NotInheritable Class SolidEdgeMetadataPropertyHelper
    Private Shared ReadOnly CajetinPlaceholderLabels As String() = {
        "CLIENTE", "CLIENT", "EMPRESA", "COMPANY",
        "PROYECTO", "PROJECT", "OBRA",
        "PEDIDO", "ORDER", "PED",
        "TITULO", "TÍTULO", "TITLE", "DENOMINACION", "DENOMINACIÓN",
        "PLANO", "CODIGO", "CÓDIGO", "REVISION", "REVISIÓN",
        "AUTOR", "AUTHOR", "FECHA", "PESO", "WEIGHT", "MATERIAL", "ESPESOR"
    }

    Private Sub New()
    End Sub

    Public Shared Function IsMetadataPlaceholder(value As String) As Boolean
        If String.IsNullOrWhiteSpace(value) Then Return True
        Dim t As String = value.Trim()
        If t = "--" OrElse t = "-" OrElse t = "—" OrElse
           String.Equals(t, "n/a", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(t, "na", StringComparison.OrdinalIgnoreCase) Then
            Return True
        End If
        Return IsCajetinLabelPlaceholder(t)
    End Function

    Public Shared Function IsCajetinLabelPlaceholder(value As String) As Boolean
        If String.IsNullOrWhiteSpace(value) Then Return True
        Dim t As String = value.Trim()
        For Each label In CajetinPlaceholderLabels
            If String.Equals(t, label, StringComparison.OrdinalIgnoreCase) Then Return True
        Next
        Return False
    End Function

    Public Shared Function CleanMetadataValue(fieldHint As String, value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return String.Empty
        Dim t As String = value.Trim()
        If IsMetadataPlaceholder(t) Then Return String.Empty
        If Not String.IsNullOrWhiteSpace(fieldHint) AndAlso
           String.Equals(t, fieldHint.Trim(), StringComparison.OrdinalIgnoreCase) Then
            Return String.Empty
        End If
        Return t
    End Function

    Public Shared Sub NormalizeMetadataPlaceholders(data As DrawingMetadataInput)
        If data Is Nothing Then Return
        data.Cliente = CleanMetadataValue("Cliente", data.Cliente)
        data.Proyecto = CleanMetadataValue("Proyecto", data.Proyecto)
        data.Pedido = CleanMetadataValue("Pedido", data.Pedido)
        data.Plano = CleanMetadataValue("Plano", data.Plano)
        data.Titulo = CleanMetadataValue("Titulo", data.Titulo)
        data.Revision = CleanMetadataValue("Revision", data.Revision)
        data.Autor = CleanMetadataValue("Autor", data.Autor)
        data.Denominacion = CleanMetadataValue("Denominacion", data.Denominacion)
        data.Material = CleanMetadataValue("Material", data.Material)
        data.Espesor = CleanMetadataValue("Espesor", data.Espesor)
        data.LargoL = CleanMetadataValue("L", data.LargoL)
        data.AltoH = CleanMetadataValue("H", data.AltoH)
        data.DatoD = CleanMetadataValue("D", data.DatoD)
        data.Peso = CleanMetadataValue("Peso", data.Peso)
    End Sub

    Public Shared Function GetDocumentProperty(doc As Object, setName As String, propNames As IEnumerable(Of String)) As String
        If doc Is Nothing OrElse propNames Is Nothing Then Return String.Empty
        Dim propSet As Object = ResolvePropertySet(doc, setName)
        If propSet Is Nothing Then Return String.Empty

        Dim prop As Object = FindNamedItem(propSet, propNames)
        If prop Is Nothing Then Return String.Empty
        Return ReadPropertyValue(prop)
    End Function

    Public Shared Function TryGetSummaryInfoField(doc As Object, fieldName As String) As String
        If doc Is Nothing OrElse String.IsNullOrWhiteSpace(fieldName) Then Return String.Empty
        Try
            Dim summaryInfo As Object = CallByName(doc, "SummaryInfo", CallType.Get)
            If summaryInfo Is Nothing Then Return String.Empty
            Dim value As Object = CallByName(summaryInfo, fieldName, CallType.Get)
            Return If(value, String.Empty).ToString().Trim()
        Catch
            Return String.Empty
        End Try
    End Function

    Public Shared Function TrySetSummaryInfoField(doc As Object, fieldName As String, value As String, logger As AppLogger) As Boolean
        If doc Is Nothing OrElse String.IsNullOrWhiteSpace(fieldName) OrElse String.IsNullOrWhiteSpace(value) Then Return False
        Try
            Dim summaryInfo As Object = CallByName(doc, "SummaryInfo", CallType.Get)
            If summaryInfo Is Nothing Then Return False
            CallByName(summaryInfo, fieldName, CallType.Let, value.Trim())
            logger?.Log("[METADATA][SUMMARYINFO] " & fieldName & "=" & value.Trim())
            Return True
        Catch ex As Exception
            If Not IsAccessDeniedException(ex) Then
                logger?.Warn("[METADATA][SUMMARYINFO][WARN] " & fieldName & " -> " & ex.Message)
            End If
            Return False
        End Try
    End Function

    ''' <summary>SummaryInfo sin log ruidoso; para propagación PART_LIST al modelo.</summary>
    Public Shared Function TrySetSummaryInfoFieldQuiet(doc As Object, fieldName As String, value As String) As Boolean
        If doc Is Nothing OrElse String.IsNullOrWhiteSpace(fieldName) OrElse String.IsNullOrWhiteSpace(value) Then Return False
        Try
            Dim summaryInfo As Object = CallByName(doc, "SummaryInfo", CallType.Get)
            If summaryInfo Is Nothing Then Return False
            CallByName(summaryInfo, fieldName, CallType.Let, value.Trim())
            Return True
        Catch
            Return False
        End Try
    End Function

    ''' <summary>Campos que la plantilla CADEBRO lee del modelo vía %{…|G} (sin /CP).</summary>
    Public Shared Sub ApplyPartListSummaryOnModel(doc As Object, data As DrawingMetadataInput, logger As AppLogger)
        If doc Is Nothing OrElse data Is Nothing Then Return
        NormalizeMetadataPlaceholders(data)

        If Not String.IsNullOrWhiteSpace(data.Material) Then
            TrySetSummaryInfoField(doc, "Comments", data.Material, logger)
        End If

        Dim denomination As String = FirstNonEmpty(data.Denominacion, data.Titulo)
        If Not String.IsNullOrWhiteSpace(denomination) Then
            TrySetSummaryInfoField(doc, "Title", denomination, logger)
        End If

        Dim numero As String = FirstNonEmpty(data.Numero, data.Plano)
        If Not String.IsNullOrWhiteSpace(numero) Then
            TrySetSummaryInfoFieldQuiet(doc, "DocumentNumber", numero)
        End If
    End Sub

    ''' <summary>CADEBRO: Pedido→Asunto/Subject; denominación→Title; cliente/proyecto en SummaryInfo.</summary>
    Public Shared Sub ApplyCadecroTitleBlockSummary(doc As Object, data As DrawingMetadataInput, logger As AppLogger)
        If doc Is Nothing OrElse data Is Nothing Then Return
        NormalizeMetadataPlaceholders(data)

        If Not String.IsNullOrWhiteSpace(data.Pedido) Then
            TrySetSummaryInfoField(doc, "Subject", data.Pedido, logger)
        End If

        Dim denomination As String = FirstNonEmpty(data.Titulo, data.Denominacion)
        If Not String.IsNullOrWhiteSpace(denomination) Then
            TrySetSummaryInfoField(doc, "Title", denomination, logger)
        End If

        If Not String.IsNullOrWhiteSpace(data.Cliente) Then
            TrySetSummaryInfoField(doc, "Company", data.Cliente, logger)
        End If

        If Not String.IsNullOrWhiteSpace(data.Proyecto) Then
            TrySetSummaryInfoField(doc, "ProjectName", data.Proyecto, logger)
        End If

        If Not String.IsNullOrWhiteSpace(data.Autor) Then
            TrySetSummaryInfoField(doc, "Author", data.Autor, logger)
        End If

        If Not String.IsNullOrWhiteSpace(data.Revision) Then
            TrySetSummaryInfoField(doc, "RevisionNumber", data.Revision, logger)
        End If
    End Sub

    Public Shared Function ResolvePropertySet(doc As Object, canonicalName As String) As Object
        Dim candidates As New List(Of String)
        Select Case If(canonicalName, String.Empty).ToLowerInvariant()
            Case "summaryinformation"
                candidates.AddRange({"SummaryInformation", "Summary Information", "Información de resumen", "Informacion de resumen"})
            Case "projectinformation"
                candidates.AddRange({"ProjectInformation", "Project Information", "Información del proyecto", "Informacion del proyecto"})
            Case "documentsummaryinformation"
                candidates.AddRange({"DocumentSummaryInformation", "Document Summary Information", "Resumen del documento", "Información del documento", "Informacion del documento"})
            Case "mechanicalmodeling"
                candidates.AddRange({"MechanicalModeling", "Mechanical Modeling", "Modelado mecánico", "Modelado mecanico"})
            Case "custom"
                candidates.AddRange({"Custom", "CustomInformation", "Custom Properties", "Propiedades personalizadas", "Personalizado"})
            Case Else
                candidates.Add(canonicalName)
        End Select

        Dim collections As New List(Of Object)
        Try : collections.Add(CallByName(doc, "Properties", CallType.Get)) : Catch : End Try
        Try : collections.Add(CallByName(doc, "PropertySets", CallType.Get)) : Catch : End Try

        For Each sets In collections
            If sets Is Nothing Then Continue For
            Dim psetByName As Object = FindNamedItem(sets, candidates)
            If psetByName IsNot Nothing Then Return psetByName

            Try
                Dim count As Integer = SafeCount(sets)
                For i As Integer = 1 To count
                    Dim pset As Object = GetCollectionItem(sets, i)
                    If pset Is Nothing Then Continue For
                    Dim n As String = SafeName(pset)
                    For Each c In candidates
                        If Not String.IsNullOrWhiteSpace(n) AndAlso n.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0 Then
                            Return pset
                        End If
                    Next
                Next
            Catch
            End Try
        Next

        Return Nothing
    End Function

    Public Shared Function FindNamedItem(collection As Object, candidateNames As IEnumerable(Of String)) As Object
        If collection Is Nothing OrElse candidateNames Is Nothing Then Return Nothing
        Dim wanted As New List(Of String)
        For Each n In candidateNames
            If Not String.IsNullOrWhiteSpace(n) Then wanted.Add(n.Trim())
        Next
        If wanted.Count = 0 Then Return Nothing

        For Each w In wanted
            Try
                Dim direct As Object = GetCollectionItem(collection, w)
                If direct IsNot Nothing Then Return direct
            Catch
            End Try
        Next

        Try
            Dim count As Integer = SafeCount(collection)
            For i As Integer = 1 To count
                Dim item As Object = GetCollectionItem(collection, i)
                If item Is Nothing Then Continue For
                Dim itemName As String = SafeName(item)
                If String.IsNullOrWhiteSpace(itemName) Then Continue For
                For Each w In wanted
                    If itemName.Equals(w, StringComparison.OrdinalIgnoreCase) Then Return item
                Next
            Next
        Catch
        End Try

        Return Nothing
    End Function

    Public Shared Function GetCollectionItem(collection As Object, key As Object) As Object
        If collection Is Nothing Then Return Nothing
        Try
            Return CallByName(collection, "Item", CallType.Get, key)
        Catch
            Try
                Return CallByName(collection, "Item", CallType.Method, key)
            Catch
                Return Nothing
            End Try
        End Try
    End Function

    Public Shared Function ReadPropertyValue(prop As Object) As String
        If prop Is Nothing Then Return String.Empty
        Try
            Dim value As Object = CallByName(prop, "Value", CallType.Get)
            Return If(value, String.Empty).ToString().Trim()
        Catch
            Return String.Empty
        End Try
    End Function

    Public Shared Function FirstNonEmpty(ParamArray values() As String) As String
        If values Is Nothing Then Return String.Empty
        For Each value In values
            If Not String.IsNullOrWhiteSpace(value) Then Return value.Trim()
        Next
        Return String.Empty
    End Function

    Public Shared Function TrySetCustomProperty(doc As Object, propertyName As String, value As String, logger As AppLogger) As Boolean
        Return TrySetDocumentProperty(doc, "Custom", propertyName, value, logger)
    End Function

    Public Shared Function IsAccessDeniedException(ex As Exception) As Boolean
        If ex Is Nothing Then Return False
        If TypeOf ex Is UnauthorizedAccessException Then Return True

        Dim comEx = TryCast(ex, COMException)
        If comEx IsNot Nothing AndAlso (comEx.ErrorCode = &H80070005 OrElse comEx.HResult = &H80070005) Then Return True
        If ex.HResult = &H80070005 Then Return True

        Dim msg As String = If(ex.Message, String.Empty)
        Return msg.IndexOf("E_ACCESSDENIED", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
               msg.IndexOf("Acceso denegado", StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Public Shared Function TrySetDocumentProperty(doc As Object,
                                                  setName As String,
                                                  propertyName As String,
                                                  value As String,
                                                  logger As AppLogger) As Boolean
        If doc Is Nothing OrElse String.IsNullOrWhiteSpace(setName) OrElse String.IsNullOrWhiteSpace(propertyName) OrElse String.IsNullOrWhiteSpace(value) Then
            Return False
        End If

        Try
            Dim propSet As Object = ResolvePropertySet(doc, setName)
            If propSet Is Nothing Then Return False

            Dim prop As Object = FindNamedItem(propSet, {propertyName})
            If prop IsNot Nothing Then
                CallByName(prop, "Value", CallType.Let, value.Trim())
                Return True
            End If

            CallByName(propSet, "Add", CallType.Method, value.Trim(), propertyName)
            Return True
        Catch ex As Exception
            If Not IsAccessDeniedException(ex) Then
                logger?.Warn("[METADATA][PROP][WARN] " & setName & "." & propertyName & " -> " & ex.Message)
            End If
            Return False
        End Try
    End Function

    Private Shared Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function SafeName(item As Object) As String
        If item Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(CallByName(item, "Name", CallType.Get), CultureInfo.InvariantCulture).Trim()
        Catch
            Return String.Empty
        End Try
    End Function
End Class
