Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports SolidEdgeDraft

''' <summary>
''' Escribe Espesor, L, H y D directamente en celdas de PART_LIST cuando los enlaces PropertyText no se actualizan solos.
''' </summary>
Public NotInheritable Class PartsListCellWriter
    Private Sub New()
    End Sub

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

    Private Shared Sub PushNativePartsListCells(draftDoc As Object,
                                                data As DrawingMetadataInput,
                                                logger As AppLogger,
                                                ByRef needConvertToTable As Boolean)
        needConvertToTable = False
        Dim lists As Object = TryGetDraftPartsLists(draftDoc)
        If lists Is Nothing Then Return

        Dim listCount As Integer = SafeCount(lists)
        For listIndex As Integer = 1 To listCount
            Dim partList As Object = SolidEdgeMetadataPropertyHelper.GetCollectionItem(lists, listIndex)
            If partList Is Nothing Then Continue For
            PushOnePartsListCells(partList, listIndex, data, logger, needConvertToTable)
        Next
    End Sub

    Private Shared Sub PushOnePartsListCells(partList As Object,
                                             listIndex As Integer,
                                             data As DrawingMetadataInput,
                                             logger As AppLogger,
                                             ByRef needConvertToTable As Boolean)
        Try
            CallByName(partList, "Update", CallType.Method)
        Catch
        End Try

        Dim colCount As Integer = TryGetColumnCount(partList)
        Dim rowCount As Integer = TryGetRowCount(partList)
        If colCount <= 0 OrElse rowCount <= 0 Then Return

        Dim headerRows As Integer = TryGetHeaderRowCount(partList)
        Dim dataRow As Integer = ResolveDataRowIndex(headerRows, rowCount)
        If dataRow < 1 Then Return

        Dim iNum As Integer = 0
        Dim iCant As Integer = 0
        Dim iTit As Integer = 0
        Dim iMat As Integer = 0
        Dim iEsp As Integer = 0
        Dim iL As Integer = 0
        Dim iH As Integer = 0
        Dim iD As Integer = 0
        Dim iPeso As Integer = 0
        For colIndex As Integer = 1 To colCount
            Dim header As String = TryReadColumnHeader(partList, colIndex)
            If iNum = 0 AndAlso HeaderLooksLikeNumeroArticulo(header) Then iNum = colIndex
            If iCant = 0 AndAlso HeaderLooksLikeCantidad(header) Then iCant = colIndex
            If iTit = 0 AndAlso HeaderLooksLikeTitulo(header) Then iTit = colIndex
            If iMat = 0 AndAlso HeaderLooksLikeComentarios(header) Then iMat = colIndex
            If iEsp = 0 AndAlso HeaderLooksLikeEspesor(header) Then iEsp = colIndex
            If iL = 0 AndAlso HeaderMatchesDimLetter(header, "L"c) Then iL = colIndex
            If iH = 0 AndAlso HeaderMatchesDimLetter(header, "H"c) Then iH = colIndex
            If iD = 0 AndAlso HeaderMatchesDimLetter(header, "D"c) Then iD = colIndex
            If iPeso = 0 AndAlso HeaderLooksLikeMasa(header) Then iPeso = colIndex
        Next

        Dim denom As String = SolidEdgeMetadataPropertyHelper.FirstNonEmpty(data.Denominacion, data.Titulo)
        Dim pushCols As New List(Of Tuple(Of Integer, String, String))()
        AddPushColumn(pushCols, iNum, MetadataValue(data.Numero), "Numero")
        If String.IsNullOrWhiteSpace(MetadataValue(data.Numero)) Then AddPushColumn(pushCols, iNum, MetadataValue(data.Plano), "Numero")
        AddPushColumn(pushCols, iCant, MetadataValue(data.Cantidad), "Cantidad")
        AddPushColumn(pushCols, iTit, MetadataValue(denom), "Titulo")
        AddPushColumn(pushCols, iMat, MetadataValue(data.Material), "Material")
        AddPushColumn(pushCols, iEsp, MetadataValue(data.Espesor), "Espesor")
        AddPushColumn(pushCols, iL, MetadataValue(data.LargoL), "L")
        AddPushColumn(pushCols, iH, MetadataValue(data.AltoH), "H")
        AddPushColumn(pushCols, iD, MetadataValue(data.DatoD), "D")
        AddPushColumn(pushCols, iPeso, ExtractMassNumeric(MetadataValue(data.Peso)), "Peso")

        Dim filled As New List(Of String)()
        Dim okEsp As Boolean = True
        Dim okH As Boolean = True
        Dim okD As Boolean = True

        For Each col In pushCols
            If col.Item1 <= 0 OrElse String.IsNullOrWhiteSpace(col.Item2) Then Continue For
            If PartsListPropertyTextWriter.ColumnUsesLinkedPropertyText(partList, col.Item1) Then Continue For
            If TryWriteCellOverride(partList, dataRow, col.Item1, col.Item2, logger, "[PARTLIST]") Then
                If Not filled.Contains(col.Item3) Then filled.Add(col.Item3)
            End If
        Next

        For Each col In pushCols
            If col.Item1 <= 0 OrElse String.IsNullOrWhiteSpace(col.Item2) Then Continue For
            If Not PartsListPropertyTextWriter.ColumnUsesLinkedPropertyText(partList, col.Item1) Then Continue For
            If TryWriteCellOverride(partList, dataRow, col.Item1, col.Item2, logger, "[PARTLIST][DATA_TAB]") Then
                If Not filled.Contains(col.Item3) Then filled.Add(col.Item3)
            End If
        Next

        okEsp = iEsp <= 0 OrElse SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(data.Espesor) OrElse
            CellDisplaysValue(partList, dataRow, iEsp, MetadataValue(data.Espesor))
        okH = iH <= 0 OrElse SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(data.AltoH) OrElse
            CellDisplaysValue(partList, dataRow, iH, MetadataValue(data.AltoH))
        okD = iD <= 0 OrElse SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(data.DatoD) OrElse
            CellDisplaysValue(partList, dataRow, iD, MetadataValue(data.DatoD))

        If filled.Count > 0 Then
            logger?.Log("[METADATA][PARTLIST][CELLS] list=" & listIndex.ToString(CultureInfo.InvariantCulture) &
                        " fila=" & dataRow.ToString(CultureInfo.InvariantCulture) &
                        " " & String.Join(", ", filled))
        End If

        If (iEsp > 0 AndAlso Not okEsp) OrElse (iH > 0 AndAlso Not okH) OrElse (iD > 0 AndAlso Not okD) Then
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

        Dim colCount As Integer = TryGetColumnCount(tbl)
        Dim rowCount As Integer = TryGetRowCount(tbl)
        If colCount <= 0 OrElse rowCount <= 0 Then Return

        Dim headerRows As Integer = TryGetHeaderRowCount(tbl)
        Dim dataRow As Integer = ResolveDataRowIndex(headerRows, rowCount)
        If dataRow < 1 Then Return

        Dim iNum As Integer = 0
        Dim iCant As Integer = 0
        Dim iTit As Integer = 0
        Dim iMat As Integer = 0
        Dim iEsp As Integer = 0
        Dim iL As Integer = 0
        Dim iH As Integer = 0
        Dim iD As Integer = 0
        Dim iPeso As Integer = 0
        For colIndex As Integer = 1 To colCount
            Dim header As String = TryReadColumnHeader(tbl, colIndex)
            If iNum = 0 AndAlso HeaderLooksLikeNumeroArticulo(header) Then iNum = colIndex
            If iCant = 0 AndAlso HeaderLooksLikeCantidad(header) Then iCant = colIndex
            If iTit = 0 AndAlso HeaderLooksLikeTitulo(header) Then iTit = colIndex
            If iMat = 0 AndAlso HeaderLooksLikeComentarios(header) Then iMat = colIndex
            If iEsp = 0 AndAlso HeaderLooksLikeEspesor(header) Then iEsp = colIndex
            If iL = 0 AndAlso HeaderMatchesDimLetter(header, "L"c) Then iL = colIndex
            If iH = 0 AndAlso HeaderMatchesDimLetter(header, "H"c) Then iH = colIndex
            If iD = 0 AndAlso HeaderMatchesDimLetter(header, "D"c) Then iD = colIndex
            If iPeso = 0 AndAlso HeaderLooksLikeMasa(header) Then iPeso = colIndex
        Next

        Dim denom As String = SolidEdgeMetadataPropertyHelper.FirstNonEmpty(data.Denominacion, data.Titulo)
        Dim filled As New List(Of String)()
        If iNum > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iNum, MetadataValue(data.Numero), logger, "[TABLE]") Then filled.Add("Numero")
        If iCant > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iCant, MetadataValue(data.Cantidad), logger, "[TABLE]") Then filled.Add("Cantidad")
        If iTit > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iTit, MetadataValue(denom), logger, "[TABLE]") Then filled.Add("Titulo")
        If iMat > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iMat, MetadataValue(data.Material), logger, "[TABLE]") Then filled.Add("Material")
        If iEsp > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iEsp, MetadataValue(data.Espesor), logger, "[TABLE]") Then filled.Add("Espesor")
        If iL > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iL, MetadataValue(data.LargoL), logger, "[TABLE]") Then filled.Add("L")
        If iH > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iH, MetadataValue(data.AltoH), logger, "[TABLE]") Then filled.Add("H")
        If iD > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iD, MetadataValue(data.DatoD), logger, "[TABLE]") Then filled.Add("D")
        If iPeso > 0 AndAlso TryWriteCellOverride(tbl, dataRow, iPeso, ExtractMassNumeric(MetadataValue(data.Peso)), logger, "[TABLE]") Then filled.Add("Peso")

        If filled.Count > 0 Then
            logger?.Log("[METADATA][PARTLIST][" & logTag & "] " & String.Join(", ", filled))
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
        Return u.Contains("ARTÍCULO") OrElse u.Contains("ARTICULO") OrElse u.StartsWith("Nº") OrElse u.StartsWith("N°")
    End Function

    Private Shared Function HeaderLooksLikeCantidad(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.Length > 0 AndAlso u.StartsWith("CANT", StringComparison.Ordinal)
    End Function

    Private Shared Function HeaderLooksLikeTitulo(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        If u.Length = 0 Then Return False
        Return u.Contains("TÍTULO") OrElse u.Contains("TITULO") OrElse u.Contains("TITLE") OrElse u.Contains("DENOMINAC")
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
        Return Math.Max(1, headerRows + 1)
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
            Try
                Return CallByName(tableOrPartsList, "Cell", CallType.Method, rowIndex, colIndex)
            Catch
                Return Nothing
            End Try
        End Try
    End Function

    Private Shared Function TryReadCellText(tableOrPartsList As Object, rowIndex As Integer, colIndex As Integer) As String
        Dim cellObj As Object = TryGetCell(tableOrPartsList, rowIndex, colIndex)
        If cellObj Is Nothing Then Return String.Empty
        Dim tableCell As TableCell = TryCast(cellObj, TableCell)
        If tableCell IsNot Nothing Then
            Try
                Return If(tableCell.value, String.Empty).ToString().Trim()
            Catch
            End Try
        End If
        Try
            Return Convert.ToString(CallByName(cellObj, "value", CallType.Get)).Trim()
        Catch
            Return String.Empty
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
End Class
