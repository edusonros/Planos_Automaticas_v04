Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports SolidEdgeDraft

''' <summary>
''' Escribe Espesor, L, H y D directamente en celdas de PART_LIST cuando los enlaces PropertyText no se actualizan solos.
''' </summary>
Public NotInheritable Class PartsListCellWriter
    Private Sub New()
    End Sub

    Public Class PartsListColumnMap
        Public Property Numero As Integer
        Public Property Cantidad As Integer
        Public Property Titulo As Integer
        Public Property Material As Integer
        Public Property Espesor As Integer
        Public Property Largo As Integer
        Public Property Alto As Integer
        Public Property DatoD As Integer
        Public Property Peso As Integer
        Public Property NombreArchivo As Integer
        Public Property Codigo As Integer
    End Class

    Public Shared Function TryReadAllDataRowsFromDraft(draftDoc As Object, logger As AppLogger) As List(Of PartListRowMetadata)
        Dim table = TryReadPartListTableFromDraft(draftDoc, logger)
        Return TableToMetadataRows(table, logger)
    End Function

    Public Shared Function TableToMetadataRows(table As PartListTableSnapshot, logger As AppLogger) As List(Of PartListRowMetadata)
        Dim result As New List(Of PartListRowMetadata)()
        If table Is Nothing OrElse table.Rows Is Nothing Then Return result
        For Each tableRow In table.Rows
            If tableRow Is Nothing Then Continue For
            If Not TableRowHasAnyValue(tableRow) Then Continue For
            Dim meta = TableRowToMetadata(tableRow, table.Headers)
            result.Add(meta)
        Next
        logger?.Log("[METADATA][PARTLIST][READ] filas=" & result.Count.ToString(CultureInfo.InvariantCulture))
        Return result
    End Function

    ''' <summary>Lee la PART_LIST completa: todas las columnas visibles y todas las filas de datos.</summary>
    Public Shared Function TryReadPartListTableFromDraft(draftDoc As Object, logger As AppLogger) As PartListTableSnapshot
        Dim snapshot As New PartListTableSnapshot()
        If draftDoc Is Nothing Then Return snapshot

        Dim lists As Object = TryGetDraftPartsLists(draftDoc)
        If lists IsNot Nothing Then
            Dim listCount As Integer = SafeCount(lists)
            For listIndex As Integer = 1 To listCount
                Dim partList As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(lists, listIndex)
                Dim candidate As PartListTableSnapshot = ReadTableFromPartsListObject(partList, logger)
                If candidate.ColumnCount > snapshot.ColumnCount OrElse
                   (candidate.ColumnCount = snapshot.ColumnCount AndAlso candidate.RowCount > snapshot.RowCount) Then
                    snapshot = candidate
                End If
            Next
            If snapshot.ColumnCount > 0 Then
                logger?.Log("[METADATA][PARTLIST][TABLE] origen=PartsLists columnas=" & snapshot.ColumnCount.ToString(CultureInfo.InvariantCulture) &
                            " filas=" & snapshot.RowCount.ToString(CultureInfo.InvariantCulture))
                Return snapshot
            End If
        End If

        snapshot = ReadTableFromDraftTables(draftDoc, logger)
        logger?.Log("[METADATA][PARTLIST][TABLE] origen=Tables columnas=" & snapshot.ColumnCount.ToString(CultureInfo.InvariantCulture) &
                    " filas=" & snapshot.RowCount.ToString(CultureInfo.InvariantCulture))
        Return snapshot
    End Function

    Private Shared Function ReadTableFromPartsListObject(partList As Object, logger As AppLogger) As PartListTableSnapshot
        Dim snapshot As New PartListTableSnapshot()
        If partList Is Nothing Then Return snapshot

        Try
            CallByName(partList, "Update", CallType.Method)
        Catch
        End Try

        Dim colCount As Integer = TryGetColumnCount(partList)
        Dim rowCount As Integer = TryGetRowCount(partList)
        If colCount <= 0 OrElse rowCount <= 0 Then Return snapshot

        For colIndex As Integer = 1 To colCount
            Dim header As String = TryReadColumnHeader(partList, colIndex)
            If String.IsNullOrWhiteSpace(header) Then header = "Col" & colIndex.ToString(CultureInfo.InvariantCulture)
            snapshot.Headers.Add(header.Trim())
        Next

        Dim headerRows As Integer = TryGetHeaderRowCount(partList)
        Dim firstDataRow As Integer = ResolveFirstDataRowIndex(partList, colCount, rowCount, snapshot.Headers, headerRows)
        For rowIndex As Integer = firstDataRow To rowCount
            Dim tableRow As New PartListTableRow With {.SheetRowIndex = rowIndex}
            Dim hasValue As Boolean = False
            For colIndex As Integer = 1 To colCount
                Dim cellText As String = TryReadCellText(partList, rowIndex, colIndex)
                If Not String.IsNullOrWhiteSpace(cellText) Then hasValue = True
                tableRow.Values(snapshot.Headers(colIndex - 1)) = cellText
            Next
            If hasValue Then snapshot.Rows.Add(tableRow)
        Next

        Return snapshot
    End Function

    Private Shared Function ReadTableFromDraftTables(draftDoc As Object, logger As AppLogger) As PartListTableSnapshot
        Dim snapshot As New PartListTableSnapshot()
        If draftDoc Is Nothing Then Return snapshot

        Dim tables As Object = Nothing
        Try
            tables = CallByName(draftDoc, "Tables", CallType.Get)
        Catch
            Return snapshot
        End Try

        Dim tableCount As Integer = SafeCount(tables)
        For tableIndex As Integer = 1 To tableCount
            Dim tbl As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(tables, tableIndex)
            Dim candidate As PartListTableSnapshot = ReadTableFromPartsListObject(tbl, logger)
            If candidate.ColumnCount > snapshot.ColumnCount OrElse
               (candidate.ColumnCount = snapshot.ColumnCount AndAlso candidate.RowCount > snapshot.RowCount) Then
                snapshot = candidate
            End If
        Next

        Return snapshot
    End Function

    Public Shared Function TableRowToMetadata(tableRow As PartListTableRow, headers As IList(Of String)) As PartListRowMetadata
        If tableRow Is Nothing Then Return New PartListRowMetadata()
        Dim colMap As PartsListColumnMap = BuildColumnMapFromHeaders(headers)

        Dim meta As New PartListRowMetadata With {
            .PartListRowIndex = tableRow.SheetRowIndex,
            .Numero = ReadMappedValue(tableRow, headers, colMap.Numero),
            .Cantidad = ReadMappedValue(tableRow, headers, colMap.Cantidad),
            .NombreArchivo = ReadMappedValue(tableRow, headers, colMap.NombreArchivo),
            .Denominacion = ReadMappedValue(tableRow, headers, colMap.Titulo),
            .Material = ReadMappedValue(tableRow, headers, colMap.Material),
            .Espesor = ReadMappedValue(tableRow, headers, colMap.Espesor),
            .LargoL = ReadMappedValue(tableRow, headers, colMap.Largo),
            .AltoH = ReadMappedValue(tableRow, headers, colMap.Alto),
            .DatoD = ReadMappedValue(tableRow, headers, colMap.DatoD),
            .Peso = ReadMappedValue(tableRow, headers, colMap.Peso),
            .NumeroSource = "DFT",
            .CantidadSource = "DFT",
            .NombreArchivoSource = "DFT",
            .DenominacionSource = "DFT",
            .MaterialSource = "DFT",
            .EspesorSource = "DFT",
            .LHDSource = "DFT",
            .PesoSource = "DFT"
        }
        Return meta
    End Function

    Private Shared Function ReadMappedValue(tableRow As PartListTableRow, headers As IList(Of String), colIndex As Integer) As String
        If tableRow Is Nothing OrElse headers Is Nothing OrElse colIndex <= 0 OrElse colIndex > headers.Count Then Return String.Empty
        Return tableRow.GetValue(headers(colIndex - 1))
    End Function

    Public Shared Function MetadataToTableRow(meta As PartListRowMetadata, headers As IList(Of String)) As PartListTableRow
        Dim tableRow As New PartListTableRow()
        If meta Is Nothing OrElse headers Is Nothing Then Return tableRow
        tableRow.SheetRowIndex = meta.PartListRowIndex

        Dim colMap As PartsListColumnMap = BuildColumnMapFromHeaders(headers)

        WriteMappedValue(tableRow, headers, colMap.Numero, meta.Numero)
        WriteMappedValue(tableRow, headers, colMap.Cantidad, meta.Cantidad)
        WriteMappedValue(tableRow, headers, colMap.NombreArchivo, meta.NombreArchivo)
        WriteMappedValue(tableRow, headers, colMap.Codigo, meta.NombreArchivo)
        WriteMappedValue(tableRow, headers, colMap.Titulo, SolidEdgeMetadataPropertyHelper.FirstNonEmpty(meta.Denominacion, meta.NombreArchivo))
        WriteMappedValue(tableRow, headers, colMap.Material, meta.Material)
        WriteMappedValue(tableRow, headers, colMap.Espesor, meta.Espesor)
        WriteMappedValue(tableRow, headers, colMap.Largo, meta.LargoL)
        WriteMappedValue(tableRow, headers, colMap.Alto, meta.AltoH)
        WriteMappedValue(tableRow, headers, colMap.DatoD, meta.DatoD)
        WriteMappedValue(tableRow, headers, colMap.Peso, meta.Peso)
        Return tableRow
    End Function

    Private Shared Sub WriteMappedValue(tableRow As PartListTableRow, headers As IList(Of String), colIndex As Integer, value As String)
        If tableRow Is Nothing OrElse headers Is Nothing OrElse colIndex <= 0 OrElse colIndex > headers.Count Then Return
        If String.IsNullOrWhiteSpace(value) Then Return
        tableRow.Values(headers(colIndex - 1)) = value.Trim()
    End Sub

    Private Shared Function TableRowHasAnyValue(tableRow As PartListTableRow) As Boolean
        If tableRow Is Nothing OrElse tableRow.Values Is Nothing Then Return False
        For Each value In tableRow.Values.Values
            If Not String.IsNullOrWhiteSpace(value) Then Return True
        Next
        Return False
    End Function

    Private Shared Function IsEmptyPartListRow(row As PartListRowMetadata) As Boolean
        If row Is Nothing Then Return True
        Return String.IsNullOrWhiteSpace(row.Numero) AndAlso
               String.IsNullOrWhiteSpace(row.Cantidad) AndAlso
               String.IsNullOrWhiteSpace(row.NombreArchivo) AndAlso
               String.IsNullOrWhiteSpace(row.Denominacion) AndAlso
               String.IsNullOrWhiteSpace(row.Material) AndAlso
               String.IsNullOrWhiteSpace(row.Espesor) AndAlso
               String.IsNullOrWhiteSpace(row.LargoL) AndAlso
               String.IsNullOrWhiteSpace(row.AltoH) AndAlso
               String.IsNullOrWhiteSpace(row.DatoD) AndAlso
               String.IsNullOrWhiteSpace(row.Peso)
    End Function

    Private Shared Function ReadRowFromPartsList(partList As Object, rowIndex As Integer, colMap As PartsListColumnMap) As PartListRowMetadata
        If partList Is Nothing OrElse rowIndex <= 0 OrElse colMap Is Nothing Then Return Nothing
        Return New PartListRowMetadata With {
            .PartListRowIndex = rowIndex,
            .Numero = ReadCell(partList, rowIndex, colMap.Numero),
            .Cantidad = ReadCell(partList, rowIndex, colMap.Cantidad),
            .NombreArchivo = ReadCell(partList, rowIndex, colMap.NombreArchivo),
            .Denominacion = ReadCell(partList, rowIndex, colMap.Titulo),
            .Material = ReadCell(partList, rowIndex, colMap.Material),
            .Espesor = ReadCell(partList, rowIndex, colMap.Espesor),
            .LargoL = ReadCell(partList, rowIndex, colMap.Largo),
            .AltoH = ReadCell(partList, rowIndex, colMap.Alto),
            .DatoD = ReadCell(partList, rowIndex, colMap.DatoD),
            .Peso = ReadCell(partList, rowIndex, colMap.Peso)
        }
    End Function

    Private Shared Function ReadCell(partList As Object, rowIndex As Integer, colIndex As Integer) As String
        If colIndex <= 0 Then Return String.Empty
        Return TryReadCellText(partList, rowIndex, colIndex)
    End Function

    Private Shared Function ResolveColumnMap(tableOrPartsList As Object) As PartsListColumnMap
        Dim colCount As Integer = TryGetColumnCount(tableOrPartsList)
        Dim headers As New List(Of String)()
        For colIndex As Integer = 1 To colCount
            headers.Add(TryReadColumnHeader(tableOrPartsList, colIndex))
        Next
        Return BuildColumnMapFromHeaders(headers)
    End Function

    Private Shared Function BuildColumnMapFromHeaders(headers As IList(Of String)) As PartsListColumnMap
        Dim map As New PartsListColumnMap()
        If headers Is Nothing Then Return map

        For i As Integer = 0 To headers.Count - 1
            Dim header As String = headers(i)
            Dim colIndex As Integer = i + 1
            If map.Numero = 0 AndAlso HeaderLooksLikeNumeroArticulo(header) Then map.Numero = colIndex
            If map.Cantidad = 0 AndAlso HeaderLooksLikeCantidad(header) Then map.Cantidad = colIndex
            If map.Titulo = 0 AndAlso HeaderLooksLikeTitulo(header) Then map.Titulo = colIndex
            If map.Material = 0 AndAlso HeaderLooksLikeComentarios(header) Then map.Material = colIndex
            If map.Espesor = 0 AndAlso HeaderLooksLikeEspesor(header) Then map.Espesor = colIndex
            If map.Largo = 0 AndAlso HeaderMatchesDimLetter(header, "L"c) Then map.Largo = colIndex
            If map.Alto = 0 AndAlso HeaderMatchesDimLetter(header, "H"c) Then map.Alto = colIndex
            If map.Alto = 0 AndAlso HeaderMatchesDimLetter(header, "W"c) Then map.Alto = colIndex
            If map.DatoD = 0 AndAlso HeaderMatchesDimLetter(header, "D"c) Then map.DatoD = colIndex
            If map.Peso = 0 AndAlso HeaderLooksLikeMasa(header) Then map.Peso = colIndex
            If map.NombreArchivo = 0 AndAlso HeaderLooksLikeNombreArchivo(header) Then map.NombreArchivo = colIndex
            If map.NombreArchivo = 0 AndAlso HeaderLooksLikeCodigo(header) Then map.NombreArchivo = colIndex
            If map.Codigo = 0 AndAlso HeaderLooksLikeCodigo(header) Then map.Codigo = colIndex
        Next

        Return map
    End Function

    Private Shared Sub PushNativePartsListCells(draftDoc As Object,
                                                data As DrawingMetadataInput,
                                                logger As AppLogger,
                                                ByRef needConvertToTable As Boolean)
        needConvertToTable = False
        Dim anyWritten As Boolean = False

        Dim lists As Object = TryGetDraftPartsLists(draftDoc)
        If lists IsNot Nothing Then
            anyWritten = PushNativePartsListCellsOnCollection(lists, data, logger, needConvertToTable, "PartsLists")
        End If

        Dim tables As Object = Nothing
        Try : tables = CallByName(draftDoc, "Tables", CallType.Get) : Catch : tables = Nothing : End Try
        If tables IsNot Nothing Then
            Dim tablesWritten As Boolean = PushNativePartsListCellsOnCollection(tables, data, logger, needConvertToTable, "Tables")
            anyWritten = anyWritten OrElse tablesWritten
        End If

        If Not anyWritten Then
            logger?.Warn("[METADATA][PARTLIST][CELLS][WARN] Sin PartsLists ni Tables escribibles en el DFT.")
        End If
    End Sub

    Private Shared Function PushNativePartsListCellsOnCollection(collection As Object,
                                                                 data As DrawingMetadataInput,
                                                                 logger As AppLogger,
                                                                 ByRef needConvertToTable As Boolean,
                                                                 sourceTag As String) As Boolean
        If collection Is Nothing Then Return False
        Dim listCount As Integer = SafeCount(collection)
        If listCount <= 0 Then Return False

        Dim wroteAny As Boolean = False
        For listIndex As Integer = 1 To listCount
            Dim partList As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(collection, listIndex)
            If partList Is Nothing Then Continue For
            Dim before As Boolean = needConvertToTable
            PushOnePartsListCells(partList, listIndex, data, logger, needConvertToTable, sourceTag)
            wroteAny = True
        Next
        Return wroteAny
    End Function

    Public Shared Sub PushPhysicalFieldsToDraftPartsLists(draftDoc As Object,
                                                        data As DrawingMetadataInput,
                                                        logger As AppLogger)
        If draftDoc Is Nothing OrElse data Is Nothing Then Return

        Dim needConvert As Boolean = False
        PushNativePartsListCells(draftDoc, data, logger, needConvert)

        If needConvert Then
            logger?.Log("[METADATA][PARTLIST][CONVERT_TABLE] Enlaces no muestran Espesor/L/H/D; convirtiendo a tabla.")
            Dim tbl As Object = TryConvertFirstPartsListToTable(draftDoc, logger)
            If tbl IsNot Nothing Then
                PushFieldsToTable(tbl, data, logger, "ConvertToTable")
            End If
        End If
    End Sub

    ''' <summary>
    ''' Escribe en el DFT todas las filas/columnas editadas en la UI (tabla completa).
    ''' </summary>
    Public Shared Sub PushPartListTableToDraft(draftDoc As Object,
                                             data As DrawingMetadataInput,
                                             logger As AppLogger)
        If draftDoc Is Nothing OrElse data Is Nothing Then Return

        Dim headers As IList(Of String) = If(data.PartListTableHeaders, New List(Of String)())
        Dim tableRows As List(Of PartListTableRow) = BuildTableRowsForPush(data)
        If headers.Count = 0 OrElse tableRows.Count = 0 Then
            PushPhysicalFieldsToDraftPartsLists(draftDoc, data, logger)
            Return
        End If

        Dim writtenCells As Integer = 0
        Dim lists As Object = TryGetDraftPartsLists(draftDoc)
        If lists IsNot Nothing Then
            Dim listCount As Integer = SafeCount(lists)
            For listIndex As Integer = 1 To listCount
                Dim partList As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(lists, listIndex)
                writtenCells += PushTableRowsToPartsListObject(partList, headers, tableRows, logger)
            Next
        End If

        If writtenCells <= 0 Then
            Dim tables As Object = Nothing
            Try : tables = CallByName(draftDoc, "Tables", CallType.Get) : Catch : tables = Nothing : End Try
            If tables IsNot Nothing Then
                Dim tableCount As Integer = SafeCount(tables)
                For tableIndex As Integer = 1 To tableCount
                    Dim tbl As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(tables, tableIndex)
                    writtenCells += PushTableRowsToPartsListObject(tbl, headers, tableRows, logger)
                Next
            End If
        End If

        If writtenCells <= 0 Then
            logger?.Warn("[METADATA][PARTLIST][TABLE_PUSH][WARN] Sin celdas escritas; se intenta escritura clasica.")
            PushPhysicalFieldsToDraftPartsLists(draftDoc, data, logger)
            Return
        End If

        logger?.Log("[METADATA][PARTLIST][TABLE_PUSH] filas=" & tableRows.Count.ToString(CultureInfo.InvariantCulture) &
                    " celdas=" & writtenCells.ToString(CultureInfo.InvariantCulture))

        ' Siempre intentar también la vía por mapa de columnas (PartsLists + Tables).
        PushPhysicalFieldsToDraftPartsLists(draftDoc, data, logger)
    End Sub

    Private Shared Function BuildTableRowsForPush(data As DrawingMetadataInput) As List(Of PartListTableRow)
        Dim result As New List(Of PartListTableRow)()
        If data Is Nothing Then Return result

        If data.PartListTableRows IsNot Nothing AndAlso data.PartListTableRows.Count > 0 Then
            For Each row In data.PartListTableRows
                If row Is Nothing Then Continue For
                result.Add(CloneTableRow(row))
            Next
            Return result
        End If

        Dim headers As IList(Of String) = If(data.PartListTableHeaders, New List(Of String)())
        If data.PartListRows Is Nothing OrElse data.PartListRows.Count = 0 Then Return result
        For Each rowData In data.PartListRows
            If rowData Is Nothing Then Continue For
            result.Add(MetadataToTableRow(rowData, headers))
        Next
        Return result
    End Function

    Public Shared Function CloneTableRow(source As PartListTableRow) As PartListTableRow
        If source Is Nothing Then Return New PartListTableRow()
        Dim copy As New PartListTableRow() With {.SheetRowIndex = source.SheetRowIndex}
        If source.Values IsNot Nothing Then
            For Each pair In source.Values
                copy.Values(pair.Key) = pair.Value
            Next
        End If
        Return copy
    End Function

    Private Shared Function PushTableRowsToPartsListObject(partList As Object,
                                                           headers As IList(Of String),
                                                           tableRows As IList(Of PartListTableRow),
                                                           logger As AppLogger) As Integer
        If partList Is Nothing OrElse headers Is Nothing OrElse tableRows Is Nothing OrElse tableRows.Count = 0 Then Return 0

        Try
            CallByName(partList, "Update", CallType.Method)
        Catch
        End Try

        Dim colCount As Integer = TryGetColumnCount(partList)
        If colCount <= 0 Then Return 0

        Dim seHeaders As New List(Of String)()
        For colIndex As Integer = 1 To colCount
            seHeaders.Add(TryReadColumnHeader(partList, colIndex))
        Next

        Dim writtenCells As Integer = 0
        For Each tableRow In tableRows
            If tableRow Is Nothing Then Continue For
            Dim rowMeta As New PartListRowMetadata With {.PartListRowIndex = tableRow.SheetRowIndex}
            Dim rowIndex As Integer = ResolveTargetRowIndex(rowMeta, partList)
            If rowIndex <= 0 Then Continue For

            For i As Integer = 0 To headers.Count - 1
                Dim uiHeader As String = If(headers(i), String.Empty).Trim()
                If uiHeader.Length = 0 Then Continue For

                Dim value As String = tableRow.GetValue(uiHeader)
                If String.IsNullOrWhiteSpace(value) Then Continue For

                Dim colIndex As Integer = FindColumnIndexForHeader(seHeaders, uiHeader)
                If colIndex <= 0 Then Continue For

                If PartsListPropertyTextWriter.ColumnUsesLinkedPropertyText(partList, colIndex) Then
                    If Not TryWriteCellOverride(partList, rowIndex, colIndex, value, logger, "[PARTLIST][TABLE][DATA_TAB]") Then
                        Continue For
                    End If
                ElseIf Not TryWriteCellOverride(partList, rowIndex, colIndex, value, logger, "[PARTLIST][TABLE]") Then
                    Continue For
                End If
                writtenCells += 1
            Next
        Next

        Return writtenCells
    End Function

    Private Shared Function FindColumnIndexForHeader(seHeaders As IList(Of String), uiHeader As String) As Integer
        If seHeaders Is Nothing OrElse String.IsNullOrWhiteSpace(uiHeader) Then Return 0

        Dim wanted As String = uiHeader.Trim()
        For i As Integer = 0 To seHeaders.Count - 1
            If String.Equals(If(seHeaders(i), String.Empty).Trim(), wanted, StringComparison.OrdinalIgnoreCase) Then
                Return i + 1
            End If
        Next

        For i As Integer = 0 To seHeaders.Count - 1
            If HeadersMatchColumn(If(seHeaders(i), String.Empty), wanted) Then Return i + 1
        Next

        Return 0
    End Function

    Private Shared Function HeadersMatchColumn(seHeader As String, uiHeader As String) As Boolean
        Dim se As String = If(seHeader, String.Empty).Trim()
        Dim ui As String = If(uiHeader, String.Empty).Trim()
        If se.Length = 0 OrElse ui.Length = 0 Then Return False

        If HeaderLooksLikeNumeroArticulo(se) AndAlso HeaderLooksLikeNumeroArticulo(ui) Then Return True
        If HeaderLooksLikeCantidad(se) AndAlso HeaderLooksLikeCantidad(ui) Then Return True
        If HeaderLooksLikeNombreArchivo(se) AndAlso HeaderLooksLikeNombreArchivo(ui) Then Return True
        If HeaderLooksLikeTitulo(se) AndAlso HeaderLooksLikeTitulo(ui) Then Return True
        If HeaderLooksLikeComentarios(se) AndAlso HeaderLooksLikeComentarios(ui) Then Return True
        If HeaderLooksLikeEspesor(se) AndAlso HeaderLooksLikeEspesor(ui) Then Return True
        If HeaderMatchesDimLetter(se, "L"c) AndAlso HeaderMatchesDimLetter(ui, "L"c) Then Return True
        If HeaderMatchesDimLetter(se, "H"c) AndAlso HeaderMatchesDimLetter(ui, "H"c) Then Return True
        If HeaderMatchesDimLetter(se, "D"c) AndAlso HeaderMatchesDimLetter(ui, "D"c) Then Return True
        If HeaderLooksLikeMasa(se) AndAlso HeaderLooksLikeMasa(ui) Then Return True
        If HeaderLooksLikeCodigo(se) AndAlso HeaderLooksLikeCodigo(ui) Then Return True

        Return False
    End Function

    Private Shared Function HeaderLooksLikeCodigo(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        If u.Length = 0 Then Return False
        Return u.Contains("CODIGO") OrElse u.Contains("CÓDIGO") OrElse u.Contains("CODE")
    End Function

    Private Shared Sub PushOnePartsListCells(partList As Object,
                                             listIndex As Integer,
                                             data As DrawingMetadataInput,
                                             logger As AppLogger,
                                             ByRef needConvertToTable As Boolean,
                                             Optional sourceTag As String = "PartsLists")
        Dim colCount As Integer = TryGetColumnCount(partList)
        Dim rowCount As Integer = TryGetRowCount(partList)
        If colCount <= 0 OrElse rowCount <= 0 Then Return

        Dim colMap As PartsListColumnMap = ResolveColumnMap(partList)
        Dim rowsToPush As List(Of PartListRowMetadata) = ResolveRowsToPush(data, partList)
        If rowsToPush.Count = 0 Then Return

        For Each rowData In rowsToPush
            Dim dataRow As Integer = ResolveTargetRowIndex(rowData, partList)
            If dataRow < 1 OrElse dataRow > rowCount Then
                logger?.Warn("[METADATA][PARTLIST][CELLS][WARN] " & sourceTag &
                             " idx=" & listIndex.ToString(CultureInfo.InvariantCulture) &
                             " fila fuera de rango=" & dataRow.ToString(CultureInfo.InvariantCulture) &
                             " max=" & rowCount.ToString(CultureInfo.InvariantCulture))
                Continue For
            End If
            PushRowCells(partList, listIndex, dataRow, rowData, colMap, logger, needConvertToTable, sourceTag)
        Next
    End Sub

    Private Shared Function ResolveRowsToPush(data As DrawingMetadataInput, partList As Object) As List(Of PartListRowMetadata)
        If data Is Nothing Then Return New List(Of PartListRowMetadata)()
        If data.PartListRows IsNot Nothing AndAlso data.PartListRows.Count > 0 Then
            Return data.PartListRows.Where(Function(row) row IsNot Nothing).ToList()
        End If
        Return New List(Of PartListRowMetadata) From {PartListRowMetadata.FromDrawingMetadataInput(data)}
    End Function

    Private Shared Function ResolveTargetRowIndex(rowData As PartListRowMetadata, partList As Object) As Integer
        Dim headerRows As Integer = TryGetHeaderRowCount(partList)
        Dim rowCount As Integer = TryGetRowCount(partList)
        If rowCount <= 0 Then Return 1

        If rowData IsNot Nothing AndAlso rowData.PartListRowIndex > 0 AndAlso rowData.PartListRowIndex <= rowCount Then
            Return rowData.PartListRowIndex
        End If

        Return ResolveDataRowIndex(headerRows, rowCount)
    End Function

    Private Shared Sub PushRowCells(partList As Object,
                                    listIndex As Integer,
                                    dataRow As Integer,
                                    rowData As PartListRowMetadata,
                                    colMap As PartsListColumnMap,
                                    logger As AppLogger,
                                    ByRef needConvertToTable As Boolean,
                                    Optional sourceTag As String = "PartsLists")
        If partList Is Nothing OrElse rowData Is Nothing OrElse colMap Is Nothing Then Return

        Dim denom As String = SolidEdgeMetadataPropertyHelper.FirstNonEmpty(rowData.Denominacion, rowData.NombreArchivo)
        Dim codigo As String = SolidEdgeMetadataPropertyHelper.FirstNonEmpty(rowData.NombreArchivo)
        Dim pushCols As New List(Of Tuple(Of Integer, String, String))()
        AddPushColumn(pushCols, colMap.Numero, MetadataValue(rowData.Numero), "Numero")
        AddPushColumn(pushCols, colMap.Cantidad, MetadataValue(rowData.Cantidad), "Cantidad")
        AddPushColumn(pushCols, colMap.NombreArchivo, MetadataValue(rowData.NombreArchivo), "NombreArchivo")
        AddPushColumn(pushCols, colMap.Codigo, MetadataValue(codigo), "Codigo")
        AddPushColumn(pushCols, colMap.Titulo, MetadataValue(denom), "Titulo")
        AddPushColumn(pushCols, colMap.Material, MetadataValue(rowData.Material), "Material")
        AddPushColumn(pushCols, colMap.Espesor, MetadataValue(rowData.Espesor), "Espesor")
        AddPushColumn(pushCols, colMap.Largo, MetadataValue(rowData.LargoL), "L")
        AddPushColumn(pushCols, colMap.Alto, MetadataValue(rowData.AltoH), "H")
        AddPushColumn(pushCols, colMap.DatoD, MetadataValue(rowData.DatoD), "D")
        AddPushColumn(pushCols, colMap.Peso, ExtractMassNumeric(MetadataValue(rowData.Peso)), "Peso")

        Dim filled As New List(Of String)()
        Dim okEsp As Boolean = True
        Dim okH As Boolean = True
        Dim okD As Boolean = True

        For Each col In pushCols
            If col.Item1 <= 0 OrElse String.IsNullOrWhiteSpace(col.Item2) Then Continue For
            Dim logTag As String = If(PartsListPropertyTextWriter.ColumnUsesLinkedPropertyText(partList, col.Item1),
                                      "[PARTLIST][DATA_TAB]",
                                      "[PARTLIST]")
            If TryWriteCellOverride(partList, dataRow, col.Item1, col.Item2, logger, logTag) Then
                If Not filled.Contains(col.Item3) Then filled.Add(col.Item3)
            End If
        Next

        okEsp = colMap.Espesor <= 0 OrElse SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(rowData.Espesor) OrElse
            CellDisplaysValue(partList, dataRow, colMap.Espesor, MetadataValue(rowData.Espesor))
        okH = colMap.Alto <= 0 OrElse SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(rowData.AltoH) OrElse
            CellDisplaysValue(partList, dataRow, colMap.Alto, MetadataValue(rowData.AltoH))
        okD = colMap.DatoD <= 0 OrElse SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(rowData.DatoD) OrElse
            CellDisplaysValue(partList, dataRow, colMap.DatoD, MetadataValue(rowData.DatoD))

        If filled.Count > 0 Then
            logger?.Log("[METADATA][PARTLIST][CELLS] " & sourceTag & "=" & listIndex.ToString(CultureInfo.InvariantCulture) &
                        " fila=" & dataRow.ToString(CultureInfo.InvariantCulture) &
                        " " & String.Join(", ", filled))
        Else
            logger?.Warn("[METADATA][PARTLIST][CELLS][WARN] " & sourceTag & "=" & listIndex.ToString(CultureInfo.InvariantCulture) &
                         " fila=" & dataRow.ToString(CultureInfo.InvariantCulture) & " sin celdas escritas")
        End If

        If (colMap.Espesor > 0 AndAlso Not okEsp) OrElse (colMap.Alto > 0 AndAlso Not okH) OrElse (colMap.DatoD > 0 AndAlso Not okD) Then
            needConvertToTable = True
        End If
    End Sub

    Private Shared Sub AddPushColumn(pushCols As List(Of Tuple(Of Integer, String, String)),
                                     colIndex As Integer,
                                     value As String,
                                     label As String)
        If pushCols Is Nothing OrElse colIndex <= 0 OrElse String.IsNullOrWhiteSpace(value) Then Return
        pushCols.Add(Tuple.Create(colIndex, value.Trim(), label))
    End Sub

    Private Shared Sub PushFieldsToTable(tbl As Object,
                                         data As DrawingMetadataInput,
                                         logger As AppLogger,
                                         logTag As String)
        If tbl Is Nothing OrElse data Is Nothing Then Return

        Dim colMap As PartsListColumnMap = ResolveColumnMap(tbl)
        Dim rowsToPush As List(Of PartListRowMetadata) = ResolveRowsToPush(data, tbl)
        For Each rowData In rowsToPush
            Dim dataRow As Integer = ResolveTargetRowIndex(rowData, tbl)
            PushRowToTable(tbl, dataRow, rowData, colMap, logger, logTag)
        Next
    End Sub

    Private Shared Sub PushRowToTable(tbl As Object,
                                      dataRow As Integer,
                                      rowData As PartListRowMetadata,
                                      colMap As PartsListColumnMap,
                                      logger As AppLogger,
                                      logTag As String)
        If tbl Is Nothing OrElse rowData Is Nothing OrElse colMap Is Nothing OrElse dataRow < 1 Then Return

        Dim rowCount As Integer = TryGetRowCount(tbl)
        If dataRow > rowCount Then Return

        Dim denom As String = SolidEdgeMetadataPropertyHelper.FirstNonEmpty(rowData.Denominacion, rowData.NombreArchivo)
        Dim filled As New List(Of String)()
        If colMap.Numero > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Numero, MetadataValue(rowData.Numero), logger, "[TABLE]") Then filled.Add("Numero")
        If colMap.Cantidad > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Cantidad, MetadataValue(rowData.Cantidad), logger, "[TABLE]") Then filled.Add("Cantidad")
        If colMap.NombreArchivo > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.NombreArchivo, MetadataValue(rowData.NombreArchivo), logger, "[TABLE]") Then filled.Add("NombreArchivo")
        If colMap.Titulo > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Titulo, MetadataValue(denom), logger, "[TABLE]") Then filled.Add("Titulo")
        If colMap.Material > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Material, MetadataValue(rowData.Material), logger, "[TABLE]") Then filled.Add("Material")
        If colMap.Espesor > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Espesor, MetadataValue(rowData.Espesor), logger, "[TABLE]") Then filled.Add("Espesor")
        If colMap.Largo > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Largo, MetadataValue(rowData.LargoL), logger, "[TABLE]") Then filled.Add("L")
        If colMap.Alto > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Alto, MetadataValue(rowData.AltoH), logger, "[TABLE]") Then filled.Add("H")
        If colMap.DatoD > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.DatoD, MetadataValue(rowData.DatoD), logger, "[TABLE]") Then filled.Add("D")
        If colMap.Peso > 0 AndAlso TryWriteCellOverride(tbl, dataRow, colMap.Peso, ExtractMassNumeric(MetadataValue(rowData.Peso)), logger, "[TABLE]") Then filled.Add("Peso")

        If filled.Count > 0 Then
            logger?.Log("[METADATA][PARTLIST][" & logTag & "] fila=" & dataRow.ToString(CultureInfo.InvariantCulture) &
                        " " & String.Join(", ", filled))
        End If
    End Sub

    Private Shared Function TryConvertFirstPartsListToTable(draftDoc As Object, logger As AppLogger) As Object
        If draftDoc Is Nothing Then Return Nothing

        Dim tablesBefore As Integer = TryGetDraftTableCount(draftDoc)
        Dim lists As Object = TryGetDraftPartsLists(draftDoc)
        If lists Is Nothing Then Return Nothing

        Dim partList As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(lists, 1)
        If partList Is Nothing Then Return Nothing

        Try
            CallByName(partList, "ConvertToTable", CallType.Method)
        Catch ex As Exception
            logger?.Warn("[METADATA][PARTLIST][CONVERT_TABLE][ERR] " & ex.Message)
            Return Nothing
        End Try

        Dim tablesAfter As Integer = TryGetDraftTableCount(draftDoc)
        If tablesAfter <= tablesBefore Then Return Nothing

        Dim tables As Object = Nothing
        Try : tables = CallByName(draftDoc, "Tables", CallType.Get) : Catch : End Try
        If tables Is Nothing Then Return Nothing
        Return SolidEdgeMetadataPropertyHelper.GetCollectionItem(tables, tablesAfter)
    End Function

    Private Shared Function TryWriteCellOverride(tableOrPartsList As Object,
                                                 rowIndex As Integer,
                                                 colIndex As Integer,
                                                 value As String,
                                                 logger As AppLogger,
                                                 logVerb As String) As Boolean
        If tableOrPartsList Is Nothing OrElse rowIndex <= 0 OrElse colIndex <= 0 OrElse String.IsNullOrWhiteSpace(value) Then Return False

        Dim cellObj As Object = TryGetCell(tableOrPartsList, rowIndex, colIndex)
        If cellObj Is Nothing Then Return False

        Dim trimmed As String = value.Trim()
        Dim tableCell As TableCell = TryCast(cellObj, TableCell)
        If tableCell IsNot Nothing Then
            Try
                tableCell.AllowCellOverrides = True
                tableCell.value = trimmed
                logger?.Log(logVerb & "[CELL_OK] r=" & rowIndex.ToString(CultureInfo.InvariantCulture) &
                            " c=" & colIndex.ToString(CultureInfo.InvariantCulture) &
                            " value='" & trimmed.Replace("'", "") & "'")
                Return True
            Catch ex As Exception
                logger?.Warn(logVerb & "[CELL_ERR] " & ex.Message)
            End Try
            Try
                tableCell.Text = trimmed
                Return True
            Catch
            End Try
        End If

        Try
            CallByName(cellObj, "AllowCellOverrides", CallType.Set, True)
            CallByName(cellObj, "value", CallType.Set, trimmed)
            Return True
        Catch
        End Try

        Try
            CallByName(cellObj, "Value", CallType.Set, trimmed)
            Return True
        Catch
        End Try

        Try
            CallByName(cellObj, "Text", CallType.Set, trimmed)
            Return True
        Catch
        End Try

        Return False
    End Function

    Private Shared Function CellDisplaysValue(tableOrPartsList As Object, rowIndex As Integer, colIndex As Integer, expected As String) As Boolean
        If String.IsNullOrWhiteSpace(expected) Then Return True
        Dim cellText As String = TryReadCellText(tableOrPartsList, rowIndex, colIndex)
        If String.IsNullOrWhiteSpace(cellText) Then Return False
        Return String.Equals(NormalizeNumeric(cellText), NormalizeNumeric(expected), StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function NormalizeNumeric(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return String.Empty
        Dim s As String = value.Trim().Replace("mm", String.Empty).Replace("kg", String.Empty).Replace(" ", String.Empty)
        Return s.Replace(",", ".")
    End Function

    Private Shared Function MetadataValue(value As String) As String
        If SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(value) Then Return String.Empty
        Return If(value, String.Empty).Trim()
    End Function

    Private Shared Function HeaderLooksLikeEspesor(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        If u.Length = 0 Then Return False
        Return u.Contains("ESPESOR") OrElse u.Contains("THICK") OrElse u.Contains("CALIBRE") OrElse u.Contains("GAUGE")
    End Function

    Private Shared Function HeaderLooksLikeNumeroArticulo(header As String) As Boolean
        Dim h As String = If(header, String.Empty).Trim()
        If h.Length = 0 Then Return False
        Dim u As String = h.ToUpperInvariant()
        If u = "N" OrElse u = "NO" OrElse u = "NUM" Then Return True
        Return u.Contains("ARTÍCULO") OrElse u.Contains("ARTICULO") OrElse u.StartsWith("Nº") OrElse u.StartsWith("N°")
    End Function

    Private Shared Function HeaderLooksLikeCantidad(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.Length > 0 AndAlso u.StartsWith("CANT", StringComparison.Ordinal)
    End Function

    Private Shared Function HeaderLooksLikeNombreArchivo(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        If u.Length = 0 Then Return False
        Return (u.Contains("NOMBRE") AndAlso u.Contains("ARCHIVO")) OrElse u.Contains("FILE NAME") OrElse u.Contains("FILENAME")
    End Function

    Private Shared Function HeaderLooksLikeTitulo(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        If u.Length = 0 Then Return False
        Return u.Contains("TÍTULO") OrElse u.Contains("TITULO") OrElse u.Contains("TITLE") OrElse
               u.Contains("DENOMINAC") OrElse u.Contains("DESCRIP")
    End Function

    Private Shared Function HeaderLooksLikeComentarios(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        If u.Length = 0 Then Return False
        Return u.Contains("COMENT") OrElse u.Contains("MATERIAL") OrElse u.Contains("MATERIA")
    End Function

    Private Shared Function HeaderLooksLikeMasa(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        If u.Length = 0 Then Return False
        Return u.Contains("MASA") OrElse u.Contains("MASS") OrElse u.StartsWith("PESO", StringComparison.Ordinal) OrElse u.Contains("WEIGHT")
    End Function

    Private Shared Function ExtractMassNumeric(peso As String) As String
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

    Private Shared Function HeaderMatchesDimLetter(header As String, letter As Char) As Boolean
        Dim t As String = If(header, String.Empty).Trim()
        If t.Length = 0 Then Return False
        Dim c0 As Char = Char.ToUpperInvariant(t(0))
        If c0 = Char.ToUpperInvariant(letter) AndAlso (t.Length = 1 OrElse Not Char.IsLetter(t(1))) Then Return True
        Dim u As String = t.ToUpperInvariant()
        If letter = "L"c AndAlso (u.StartsWith("LARGO") OrElse u.StartsWith("LONG") OrElse u.StartsWith("LONGITUD")) Then Return True
        If letter = "H"c AndAlso (u.StartsWith("ALTO") OrElse u.StartsWith("ALTURA") OrElse u.StartsWith("HEIGHT")) Then Return True
        If letter = "W"c AndAlso (u = "W" OrElse u.StartsWith("ANCHO") OrElse u.StartsWith("WIDTH")) Then Return True
        If letter = "D"c AndAlso (u.StartsWith("PROF") OrElse u.StartsWith("FONDO") OrElse u.StartsWith("DEPTH") OrElse u.Contains("ANCHO")) Then Return True
        Return False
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

    Private Shared Function TryGetDraftTableCount(draftDoc As Object) As Integer
        If draftDoc Is Nothing Then Return 0
        Try
            Dim tables = CallByName(draftDoc, "Tables", CallType.Get)
            Return SafeCount(tables)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function TryGetColumnCount(tableOrPartsList As Object) As Integer
        If tableOrPartsList Is Nothing Then Return 0
        Try
            Dim cols = CallByName(tableOrPartsList, "Columns", CallType.Get)
            Return SafeCount(cols)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function TryGetRowCount(tableOrPartsList As Object) As Integer
        If tableOrPartsList Is Nothing Then Return 0
        Try
            Dim rows = CallByName(tableOrPartsList, "Rows", CallType.Get)
            Return SafeCount(rows)
        Catch
            Try
                Return Convert.ToInt32(CallByName(tableOrPartsList, "RowCount", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return 0
            End Try
        End Try
    End Function

    Private Shared Function TryGetHeaderRowCount(tableOrPartsList As Object) As Integer
        If tableOrPartsList Is Nothing Then Return 1
        Try
            Return Convert.ToInt32(CallByName(tableOrPartsList, "NumberOfHeaderRows", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 1
        End Try
    End Function

    Private Shared Function ResolveDataRowIndex(headerRows As Integer, rowCount As Integer) As Integer
        If rowCount <= 0 Then Return 1
        If rowCount = 1 Then Return 1

        If headerRows <= 0 Then headerRows = 1
        Dim firstDataRow As Integer = headerRows + 1
        If firstDataRow > rowCount Then firstDataRow = 1
        Return Math.Max(1, firstDataRow)
    End Function

    ''' <summary>Evita saltar la 1ª fila de datos cuando Solid Edge reporta demasiadas filas de cabecera.</summary>
    Private Shared Function ResolveFirstDataRowIndex(partList As Object,
                                                     colCount As Integer,
                                                     rowCount As Integer,
                                                     headers As IList(Of String),
                                                     headerRows As Integer) As Integer
        If rowCount <= 0 Then Return 1
        If rowCount = 1 Then Return 1

        Dim contentBased As Integer = 1
        While contentBased <= rowCount AndAlso RowLooksLikeHeaderRow(partList, contentBased, colCount, headers)
            contentBased += 1
        End While
        If contentBased > rowCount Then contentBased = 1

        Dim apiBased As Integer = ResolveDataRowIndex(headerRows, rowCount)
        Dim contentCount As Integer = Math.Max(0, rowCount - contentBased + 1)
        Dim apiCount As Integer = Math.Max(0, rowCount - apiBased + 1)

        If apiCount < contentCount Then
            Return contentBased
        End If

        Return Math.Min(contentBased, apiBased)
    End Function

    Private Shared Function RowLooksLikeHeaderRow(partList As Object,
                                                  rowIndex As Integer,
                                                  colCount As Integer,
                                                  headers As IList(Of String)) As Boolean
        If partList Is Nothing OrElse rowIndex <= 0 OrElse colCount <= 0 Then Return False

        Dim matches As Integer = 0
        Dim nonEmpty As Integer = 0
        For colIndex As Integer = 1 To colCount
            Dim cellText As String = NormalizeHeaderToken(TryReadCellText(partList, rowIndex, colIndex))
            If cellText.Length = 0 Then Continue For
            nonEmpty += 1

            Dim headerText As String = String.Empty
            If headers IsNot Nothing AndAlso colIndex <= headers.Count Then
                headerText = NormalizeHeaderToken(headers(colIndex - 1))
            End If
            If headerText.Length = 0 Then
                headerText = NormalizeHeaderToken(TryReadColumnHeader(partList, colIndex))
            End If
            If headerText.Length > 0 AndAlso cellText = headerText Then
                matches += 1
            End If
        Next

        Return nonEmpty > 0 AndAlso matches >= Math.Max(2, (nonEmpty + 1) \ 2)
    End Function

    Private Shared Function NormalizeHeaderToken(text As String) As String
        If String.IsNullOrWhiteSpace(text) Then Return String.Empty
        Dim normalized As String = text.Trim().ToUpperInvariant()
        normalized = normalized.Replace("º", String.Empty).Replace("°", String.Empty).Replace(".", String.Empty)
        normalized = normalized.Replace("Á", "A").Replace("É", "E").Replace("Í", "I").Replace("Ó", "O").Replace("Ú", "U")
        Return normalized
    End Function

    Private Shared Function TryReadColumnHeader(tableOrPartsList As Object, colIndex As Integer) As String
        If tableOrPartsList Is Nothing OrElse colIndex <= 0 Then Return String.Empty
        Try
            Dim cols = CallByName(tableOrPartsList, "Columns", CallType.Get)
            Dim col = SolidEdgeMetadataPropertyHelper.GetCollectionItem(cols, colIndex)
            If col Is Nothing Then Return String.Empty
            Dim header As String = Convert.ToString(CallByName(col, "Header", CallType.Get)).Trim()
            If header.Length > 0 Then Return header
            Return TryReadCellText(tableOrPartsList, 1, colIndex)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function TryGetCell(tableOrPartsList As Object, rowIndex As Integer, colIndex As Integer) As Object
        If tableOrPartsList Is Nothing Then Return Nothing
        Try
            Return CallByName(tableOrPartsList, "Cell", CallType.Get, rowIndex, colIndex)
        Catch
        End Try
        Try
            Return CallByName(tableOrPartsList, "Cell", CallType.Method, rowIndex, colIndex)
        Catch
        End Try

        Try
            Dim rows = CallByName(tableOrPartsList, "Rows", CallType.Get)
            Dim row = SolidEdgeMetadataPropertyHelper.GetCollectionItem(rows, rowIndex)
            If row IsNot Nothing Then
                Dim cells = CallByName(row, "Cells", CallType.Get)
                Dim cell = SolidEdgeMetadataPropertyHelper.GetCollectionItem(cells, colIndex)
                If cell IsNot Nothing Then Return cell
            End If
        Catch
        End Try

        Return Nothing
    End Function

    Private Shared Function TryReadCellText(tableOrPartsList As Object, rowIndex As Integer, colIndex As Integer) As String
        Dim cellObj As Object = TryGetCell(tableOrPartsList, rowIndex, colIndex)
        If cellObj Is Nothing Then Return String.Empty

        Dim tableCell As TableCell = TryCast(cellObj, TableCell)
        If tableCell IsNot Nothing Then
            For Each propertyName In New String() {"Text", "Value", "value", "DisplayText"}
                Try
                    Dim text As String = Convert.ToString(CallByName(tableCell, propertyName, CallType.Get)).Trim()
                    If text.Length > 0 Then Return text
                Catch
                End Try
            Next
        End If

        For Each propertyName In New String() {"Text", "Value", "value", "DisplayText"}
            Try
                Dim text As String = Convert.ToString(CallByName(cellObj, propertyName, CallType.Get)).Trim()
                If text.Length > 0 Then Return text
            Catch
            End Try
        Next

        Return String.Empty
    End Function

    Private Shared Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function
End Class
