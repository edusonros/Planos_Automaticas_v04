Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text.RegularExpressions

''' <summary>
''' Escribe metadatos en el documento de pieza según TableColumn.PropertyText de la PART_LIST
''' (p. ej. %{Comentarios|G}, %{L/CP|G}), no solo Custom.* genérico.
''' </summary>
Public NotInheritable Class PartsListPropertyTextWriter
    Private Shared ReadOnly PropertyTextRegex As New Regex("%\{([^}/|]+)(?:/CP)?\|G\}", RegexOptions.Compiled Or RegexOptions.CultureInvariant)

    Private Sub New()
    End Sub

    ''' <returns>Número de columnas escritas correctamente en el modelo.</returns>
    Public Shared Function ApplyAllPartsListsOnDraft(modelDoc As Object,
                                                     draftDoc As Object,
                                                     data As DrawingMetadataInput,
                                                     logger As AppLogger) As Integer
        If draftDoc Is Nothing OrElse data Is Nothing Then Return 0
        If modelDoc Is Nothing Then modelDoc = draftDoc

        Dim payload As DrawingMetadataInput = BuildPropertyTextPayload(data)
        Dim lists As Object = TryGetDraftPartsLists(draftDoc)
        Dim count As Integer = 0
        If lists IsNot Nothing Then
            Try : count = CInt(CallByName(lists, "Count", CallType.Get)) : Catch : End Try
        End If

        Dim written As Integer = 0
        For i As Integer = 1 To count
            Dim partList As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(lists, i)
            If partList Is Nothing Then Continue For
            written += ApplyColumnPropertyTextsToModel(modelDoc, partList, payload, logger)
        Next

        If written <= 0 Then
            logger?.Log("[METADATA][PARTLIST][PROP_TEXT] Sin columnas PropertyText; plantilla CADEBRO por defecto.")
            written = ApplyFallbackCadebroPropertyTextsToModel(modelDoc, payload, logger)
        End If

        Return written
    End Function

    Private Shared Function BuildPropertyTextPayload(data As DrawingMetadataInput) As DrawingMetadataInput
        If data Is Nothing Then Return New DrawingMetadataInput()
        Dim payload As DrawingMetadataInput = data.CloneShallow()
        payload.EnsurePartListRowsFromSingleFields()
        If payload.PartListRows Is Nothing OrElse payload.PartListRows.Count = 0 Then Return payload

        Dim preservedTitulo As String = If(payload.Titulo, String.Empty)
        payload.PartListRows(0).CopyToDrawingMetadataInput(payload)
        payload.Titulo = preservedTitulo
        Return payload
    End Function

    Private Shared Function ApplyFallbackCadebroPropertyTextsToModel(modelDoc As Object,
                                                                     data As DrawingMetadataInput,
                                                                     logger As AppLogger) As Integer
        If modelDoc Is Nothing OrElse data Is Nothing Then Return 0

        Dim specs As Tuple(Of String, Boolean)() = {
            Tuple.Create("Número de artículo", False),
            Tuple.Create("Cantidad", False),
            Tuple.Create("Título", False),
            Tuple.Create("Comentarios", False),
            Tuple.Create("Espesor", False),
            Tuple.Create("L", True),
            Tuple.Create("H", True),
            Tuple.Create("D", True),
            Tuple.Create("Masa (Cantidad)", False)
        }

        Dim written As Integer = 0
        For Each spec In specs
            Dim val As String = MapMetadataToPropertyField(spec.Item1, data)
            If String.IsNullOrWhiteSpace(val) Then Continue For
            If TryWritePropertyOnDocument(modelDoc, spec.Item1, spec.Item2, val, logger) Then
                written += 1
                logger?.Log("[METADATA][PARTLIST][PROP_TEXT_FALLBACK] field='" & spec.Item1 & "' value='" & val.Replace("'", "") & "'")
            End If
        Next
        Return written
    End Function

    Public Shared Function ColumnUsesLinkedPropertyText(partsList As Object, col1 As Integer) As Boolean
        Dim propText As String = TryReadColumnPropertyText(partsList, col1)
        Return Not String.IsNullOrWhiteSpace(propText) AndAlso
            propText.IndexOf("%{", StringComparison.Ordinal) >= 0 AndAlso
            propText.IndexOf("|G", StringComparison.Ordinal) >= 0
    End Function

    Private Shared Function ApplyColumnPropertyTextsToModel(modelDoc As Object,
                                                            partsList As Object,
                                                            data As DrawingMetadataInput,
                                                            logger As AppLogger) As Integer
        If modelDoc Is Nothing OrElse partsList Is Nothing OrElse data Is Nothing Then Return 0

        Dim colCount As Integer = TryGetPartsListColumnCount(partsList)
        If colCount <= 0 Then Return 0

        Dim written As Integer = 0
        For c As Integer = 1 To colCount
            Dim propText As String = TryReadColumnPropertyText(partsList, c)
            If String.IsNullOrWhiteSpace(propText) OrElse Not propText.Contains("%{") Then Continue For

            Dim fieldName As String = String.Empty
            Dim isCustom As Boolean = False
            If Not TryParsePropertyText(propText, fieldName, isCustom) Then Continue For

            Dim value As String = MapMetadataToPropertyField(fieldName, data)
            If String.IsNullOrWhiteSpace(value) Then Continue For

            If TryWritePropertyOnDocument(modelDoc, fieldName, isCustom, value, logger) Then
                written += 1
                logger?.Log("[METADATA][PARTLIST][PROP_TEXT] col=" & c.ToString(CultureInfo.InvariantCulture) &
                            " field='" & fieldName & "' value='" & value.Replace("'", "") & "'")
            End If
        Next
        Return written
    End Function

    Private Shared Function TryGetDraftPartsLists(draftDoc As Object) As Object
        If draftDoc Is Nothing Then Return Nothing
        For Each propertyName In New String() {"PartsLists", "PartsListTables"}
            Try
                Dim lists = CallByName(draftDoc, propertyName, CallType.Get)
                If lists IsNot Nothing Then Return lists
            Catch
            End Try
        Next
        Return Nothing
    End Function

    Private Shared Function TryGetPartsListColumnCount(partsList As Object) As Integer
        If partsList Is Nothing Then Return 0
        Try
            Dim cols = CallByName(partsList, "Columns", CallType.Get)
            If cols Is Nothing Then Return 0
            Return CInt(CallByName(cols, "Count", CallType.Get))
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function TryReadColumnPropertyText(partsList As Object, col1 As Integer) As String
        If partsList Is Nothing OrElse col1 <= 0 Then Return String.Empty
        Try
            Dim cols = CallByName(partsList, "Columns", CallType.Get)
            If cols Is Nothing Then Return String.Empty
            Dim col = SolidEdgeMetadataPropertyHelper.GetCollectionItem(cols, col1)
            If col Is Nothing Then Return String.Empty
            Return Convert.ToString(CallByName(col, "PropertyText", CallType.Get)).Trim()
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function TryParsePropertyText(propertyText As String,
                                                 ByRef fieldName As String,
                                                 ByRef isCustomProperty As Boolean) As Boolean
        fieldName = String.Empty
        isCustomProperty = False
        If String.IsNullOrWhiteSpace(propertyText) Then Return False

        Dim match = PropertyTextRegex.Match(propertyText.Trim())
        If Not match.Success Then Return False

        fieldName = match.Groups(1).Value.Trim()
        isCustomProperty = propertyText.IndexOf("/CP|", StringComparison.OrdinalIgnoreCase) >= 0
        Return fieldName.Length > 0
    End Function

    Private Shared Function MapMetadataToPropertyField(fieldName As String, data As DrawingMetadataInput) As String
        If data Is Nothing OrElse String.IsNullOrWhiteSpace(fieldName) Then Return String.Empty

        Dim key As String = fieldName.Trim()
        Dim kl As String = key.ToLowerInvariant()

        If kl = "comentarios" OrElse kl = "comments" Then Return If(data.Material, String.Empty).Trim()
        If kl = "título" OrElse kl = "titulo" OrElse kl = "title" OrElse kl = "document title" Then
            Return SolidEdgeMetadataPropertyHelper.FirstNonEmpty(data.Denominacion, data.Titulo)
        End If
        If kl = "l" OrElse kl = "largo" OrElse kl = "longitud" Then Return If(data.LargoL, String.Empty).Trim()
        If kl = "h" OrElse kl = "alto" OrElse kl = "altura" Then Return If(data.AltoH, String.Empty).Trim()
        If kl = "d" OrElse kl = "profundidad" OrElse kl = "fondo" OrElse kl = "ancho" Then Return If(data.DatoD, String.Empty).Trim()
        If kl = "espesor" OrElse kl = "thickness" Then Return If(data.Espesor, String.Empty).Trim()
        If kl.Contains("masa") OrElse kl.Contains("mass") OrElse kl.Contains("weight") OrElse kl.Contains("peso") Then
            Return ExtractMassNumericForProperty(If(data.Peso, String.Empty))
        End If
        If kl = "cantidad" OrElse kl = "quantity" Then Return If(data.Cantidad, String.Empty).Trim()
        If kl.Contains("número de artículo") OrElse kl.Contains("numero de articulo") OrElse kl.Contains("article") Then
            Return SolidEdgeMetadataPropertyHelper.FirstNonEmpty(data.Numero, data.Plano)
        End If
        If kl.Contains("nombre de archivo (sin extensión)") OrElse kl.Contains("nombre de archivo (sin extension)") Then
            Return FileNameWithoutExtension(If(data.NombreArchivo, String.Empty).Trim())
        End If
        If kl.Contains("nombre de archivo") OrElse kl = "filename" Then Return If(data.NombreArchivo, String.Empty).Trim()
        If kl.Contains("denominacion") OrElse kl.Contains("denominación") Then
            Return SolidEdgeMetadataPropertyHelper.FirstNonEmpty(data.Denominacion, data.Titulo)
        End If
        If kl = "material" Then Return If(data.Material, String.Empty).Trim()
        If kl = "codigo" OrElse kl = "código" Then Return If(data.Plano, String.Empty).Trim()

        Return String.Empty
    End Function

    ''' <summary>
    ''' %{Campo|G} lee SummaryInfo del modelo; %{Campo/CP|G} lee Custom.*.
    ''' PropertySets vía API de colección suelen dar E_ACCESSDENIED en .par de red.
    ''' </summary>
    Private Shared Function TryWritePropertyOnDocument(doc As Object,
                                                       fieldName As String,
                                                       isCustom As Boolean,
                                                       value As String,
                                                       logger As AppLogger) As Boolean
        If doc Is Nothing OrElse SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(value) Then Return False

        Dim v As String = value.Trim()
        If isCustom Then
            Return TryWriteCustomAliases(doc, {fieldName}, v, logger)
        End If

        If TryWriteSummaryInfoForPartListField(doc, fieldName, v) Then Return True
        Return TryWriteCustomAliases(doc, ResolvePartListCustomPropertyAliases(fieldName, False), v, logger)
    End Function

    Private Shared Function TryWriteSummaryInfoForPartListField(doc As Object, fieldName As String, value As String) As Boolean
        Dim kl As String = fieldName.Trim().ToLowerInvariant()
        Select Case kl
            Case "comentarios", "comments"
                Return SolidEdgeMetadataPropertyHelper.TrySetSummaryInfoFieldQuiet(doc, "Comments", value)
            Case "título", "titulo", "title", "document title"
                Return SolidEdgeMetadataPropertyHelper.TrySetSummaryInfoFieldQuiet(doc, "Title", value)
            Case Else
                If kl.Contains("número de artículo") OrElse kl.Contains("numero de articulo") OrElse kl.Contains("article") Then
                    If SolidEdgeMetadataPropertyHelper.TrySetSummaryInfoFieldQuiet(doc, "DocumentNumber", value) Then Return True
                End If
        End Select
        Return False
    End Function

    Private Shared Function TryWriteCustomAliases(doc As Object, aliases As String(), value As String, logger As AppLogger) As Boolean
        If aliases Is Nothing OrElse aliases.Length = 0 Then Return False
        Dim wrote As Boolean = False
        For Each aliasName In aliases
            If String.IsNullOrWhiteSpace(aliasName) Then Continue For
            If SolidEdgeMetadataPropertyHelper.TrySetCustomProperty(doc, aliasName, value, logger) Then
                wrote = True
            End If
        Next
        Return wrote
    End Function

    Private Shared Function ResolvePartListCustomPropertyAliases(fieldName As String, isCustom As Boolean) As String()
        If String.IsNullOrWhiteSpace(fieldName) Then Return Array.Empty(Of String)()

        Dim key As String = fieldName.Trim()
        If isCustom Then Return {key}

        Dim kl As String = key.ToLowerInvariant()
        Select Case kl
            Case "comentarios", "comments"
                Return {"Material", "Comentarios"}
            Case "título", "titulo", "title", "document title"
                Return {"Titulo", "Título", "Denominacion", "Denominación"}
            Case "espesor", "thickness"
                Return {"Espesor"}
            Case "l", "largo", "longitud"
                Return {"L", "Largo"}
            Case "h", "alto", "altura"
                Return {"H", "Alto"}
            Case "d", "profundidad", "fondo", "ancho"
                Return {"D", "DatoD"}
            Case "cantidad", "quantity"
                Return {"Cantidad", "Quantity"}
            Case Else
                If kl.Contains("número de artículo") OrElse kl.Contains("numero de articulo") OrElse kl.Contains("article") Then
                    Return {"Numero", "Número", "CODIGO", "ItemNumber"}
                End If
                If kl.Contains("masa") OrElse kl.Contains("mass") OrElse kl.Contains("weight") OrElse kl.Contains("peso") Then
                    Return {"Peso", "Weight", "Masa"}
                End If
                Return {key}
        End Select
    End Function

    Private Shared Function ExtractMassNumericForProperty(peso As String) As String
        If String.IsNullOrWhiteSpace(peso) Then Return String.Empty
        Dim s As String = peso.Trim().ToLowerInvariant()
        s = s.Replace("kg", String.Empty).Replace(" ", String.Empty).Trim()
        s = s.Replace(",", ".")
        Dim d As Double
        If Double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, d) Then
            Return d.ToString("G", CultureInfo.InvariantCulture)
        End If
        Return peso.Trim()
    End Function

    Private Shared Function FileNameWithoutExtension(fileName As String) As String
        If String.IsNullOrWhiteSpace(fileName) Then Return String.Empty
        Try
            Return Path.GetFileNameWithoutExtension(fileName.Trim())
        Catch
            Return fileName.Trim()
        End Try
    End Function
End Class
