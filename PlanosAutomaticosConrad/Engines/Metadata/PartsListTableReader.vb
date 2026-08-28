Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

''' <summary>Lee filas de datos desde PART_LIST nativa del DFT.</summary>
Public NotInheritable Class PartsListTableReader
    Private Sub New()
    End Sub

    Public Shared Function TryReadAllDataRowsFromDraft(draftDoc As Object, logger As AppLogger) As List(Of PartListRowMetadata)
        Return PartsListCellWriter.TableToMetadataRows(TryReadPartListTableFromDraft(draftDoc, logger), logger)
    End Function

    Public Shared Function TryReadPartListTableFromDraft(draftDoc As Object, logger As AppLogger) As PartListTableSnapshot
        Dim snapshot As PartListTableSnapshot = PartsListCellWriter.TryReadPartListTableFromDraft(draftDoc, logger)
        EnrichSnapshotWithSdkMetadata(draftDoc, snapshot, logger)
        Return snapshot
    End Function

    Public Shared Sub OverlayTableOnMetadata(data As DrawingMetadataInput, table As PartListTableSnapshot, logger As AppLogger)
        If data Is Nothing Then Return

        If table Is Nothing OrElse (table.Headers Is Nothing OrElse table.Headers.Count = 0) AndAlso (table.Rows Is Nothing OrElse table.Rows.Count = 0) Then
            data.EnsurePartListRowsFromSingleFields()
            Return
        End If

        If table.Headers IsNot Nothing AndAlso table.Headers.Count > 0 Then
            data.PartListTableHeaders = table.Headers.ToList()
        End If

        If table.Rows IsNot Nothing AndAlso table.Rows.Count > 0 Then
            data.PartListTableRows = table.Rows.Select(Function(row) PartsListCellWriter.CloneTableRow(row)).ToList()
            Dim rows = PartsListCellWriter.TableToMetadataRows(table, logger)
            OverlayRowsOnMetadata(data, rows, logger)
            ReconcileTableRowsWithMetadataRows(data)
            logger?.Log("[METADATA][PARTLIST][TABLE_ROWS] count=" & data.PartListTableRows.Count.ToString(CultureInfo.InvariantCulture) &
                        " source=" & If(table.SourceCollection, String.Empty) &
                        " linked=" & If(table.LinkedFileName, String.Empty) &
                        " asm=" & If(table.AssemblyFileName, String.Empty) &
                        " uptodate=" & If(table.IsUpToDate.HasValue, table.IsUpToDate.Value.ToString(), ""))
            Return
        End If

        data.EnsurePartListRowsFromSingleFields()
    End Sub

    Public Shared Sub PrimeMetadataForPartListApply(data As DrawingMetadataInput,
                                                    table As PartListTableSnapshot,
                                                    logger As AppLogger)
        If data Is Nothing Then Return

        If table IsNot Nothing Then
            If table.Headers IsNot Nothing AndAlso table.Headers.Count > 0 Then
                data.PartListTableHeaders = table.Headers.ToList()
                logger?.Log("[METADATA][APPLY][PARTLIST][HEADERS] desde DFT=" & data.PartListTableHeaders.Count.ToString(CultureInfo.InvariantCulture))
            End If

            If table.Rows IsNot Nothing AndAlso table.Rows.Count > 0 Then
                data.PartListTableRows = table.Rows.Select(Function(row) PartsListCellWriter.CloneTableRow(row)).ToList()
            End If
        End If

        data.EnsurePartListRowsFromSingleFields()
        If data.PartListRows IsNot Nothing AndAlso table IsNot Nothing AndAlso table.Rows IsNot Nothing AndAlso table.Rows.Count > 0 Then
            Dim rowCount As Integer = Math.Min(data.PartListRows.Count, table.Rows.Count)
            For i As Integer = 0 To rowCount - 1
                Dim uiRow As PartListRowMetadata = data.PartListRows(i)
                Dim dftRow As PartListTableRow = table.Rows(i)
                If uiRow Is Nothing OrElse dftRow Is Nothing Then Continue For
                If dftRow.SheetRowIndex > 0 Then uiRow.PartListRowIndex = dftRow.SheetRowIndex
            Next
        End If

        RebuildTableRowsFromMetadataRows(data, preserveExistingValues:=True)
    End Sub

    Public Shared Sub RebuildTableRowsFromMetadataRows(data As DrawingMetadataInput,
                                                       Optional preserveExistingValues As Boolean = False)
        If data Is Nothing Then Return
        If data.PartListTableHeaders Is Nothing OrElse data.PartListTableHeaders.Count = 0 Then Return
        If data.PartListRows Is Nothing OrElse data.PartListRows.Count = 0 Then Return

        Dim existingRows As List(Of PartListTableRow) = If(preserveExistingValues AndAlso data.PartListTableRows IsNot Nothing,
                                                          data.PartListTableRows.Select(Function(row) PartsListCellWriter.CloneTableRow(row)).ToList(),
                                                          New List(Of PartListTableRow)())

        data.PartListTableRows = New List(Of PartListTableRow)()
        For i As Integer = 0 To data.PartListRows.Count - 1
            Dim rowData As PartListRowMetadata = data.PartListRows(i)
            If rowData Is Nothing Then Continue For

            Dim rebuilt As PartListTableRow = PartsListCellWriter.MetadataToTableRow(rowData, data.PartListTableHeaders)
            If rowData.PartListRowIndex > 0 Then rebuilt.SheetRowIndex = rowData.PartListRowIndex

            If preserveExistingValues AndAlso i < existingRows.Count Then
                Dim existing As PartListTableRow = existingRows(i)
                If existing IsNot Nothing Then
                    If rebuilt.SheetRowIndex <= 0 AndAlso existing.SheetRowIndex > 0 Then rebuilt.SheetRowIndex = existing.SheetRowIndex
                    If existing.Values IsNot Nothing Then
                        For Each pair In existing.Values
                            If rebuilt.Values Is Nothing Then Continue For
                            If String.IsNullOrWhiteSpace(rebuilt.GetValue(pair.Key)) Then rebuilt.Values(pair.Key) = pair.Value
                        Next
                    End If
                End If
            End If

            data.PartListTableRows.Add(rebuilt)
        Next
    End Sub

    Public Shared Sub OverlayRowsOnMetadata(data As DrawingMetadataInput, rows As List(Of PartListRowMetadata), logger As AppLogger)
        If data Is Nothing Then Return
        If rows Is Nothing OrElse rows.Count = 0 Then
            data.EnsurePartListRowsFromSingleFields()
            Return
        End If

        Dim fallbackL As String = If(data.LargoL, String.Empty)
        Dim fallbackH As String = If(data.AltoH, String.Empty)
        Dim fallbackD As String = If(data.DatoD, String.Empty)
        Dim fallbackEsp As String = If(data.Espesor, String.Empty)
        Dim fallbackPeso As String = If(data.Peso, String.Empty)
        Dim fallbackMat As String = If(data.Material, String.Empty)

        data.PartListRows = rows.Select(Function(row) row.CloneShallow()).ToList()
        For Each row As PartListRowMetadata In data.PartListRows
            If row Is Nothing Then Continue For
            ApplyPhysicalFieldFallback(row, fallbackL, fallbackH, fallbackD, fallbackEsp, fallbackPeso, fallbackMat)
        Next

        data.SyncSingleFieldsFromFirstPartListRow()
        logger?.Log("[METADATA][PARTLIST][ROWS] count=" & data.PartListRows.Count.ToString(CultureInfo.InvariantCulture))
    End Sub

    ''' <summary>
    ''' Las celdas enlazadas por PropertyText suelen quedar obsoletas; priorizar L/H/D/espesor/material/peso del documento.
    ''' </summary>
    Private Shared Sub ApplyPhysicalFieldFallback(row As PartListRowMetadata,
                                                  fallbackL As String,
                                                  fallbackH As String,
                                                  fallbackD As String,
                                                  fallbackEsp As String,
                                                  fallbackPeso As String,
                                                  fallbackMat As String)
        If row Is Nothing Then Return
        If Not String.IsNullOrWhiteSpace(fallbackL) Then row.LargoL = fallbackL
        If Not String.IsNullOrWhiteSpace(fallbackH) Then row.AltoH = fallbackH
        If Not String.IsNullOrWhiteSpace(fallbackD) Then row.DatoD = fallbackD
        If Not String.IsNullOrWhiteSpace(fallbackEsp) Then row.Espesor = fallbackEsp
        If Not String.IsNullOrWhiteSpace(fallbackPeso) Then row.Peso = fallbackPeso
        If Not String.IsNullOrWhiteSpace(fallbackMat) Then row.Material = fallbackMat
    End Sub

    Private Shared Sub ReconcileTableRowsWithMetadataRows(data As DrawingMetadataInput)
        If data Is Nothing Then Return
        If data.PartListTableRows Is Nothing OrElse data.PartListTableRows.Count = 0 Then Return
        If data.PartListRows Is Nothing OrElse data.PartListRows.Count = 0 Then Return
        If data.PartListTableHeaders Is Nothing OrElse data.PartListTableHeaders.Count = 0 Then Return

        Dim rowCount As Integer = Math.Min(data.PartListTableRows.Count, data.PartListRows.Count)
        For i As Integer = 0 To rowCount - 1
            Dim tableRow As PartListTableRow = data.PartListTableRows(i)
            Dim metaRow As PartListRowMetadata = data.PartListRows(i)
            If tableRow Is Nothing OrElse metaRow Is Nothing Then Continue For

            Dim merged As PartListTableRow = PartsListCellWriter.MetadataToTableRow(metaRow, data.PartListTableHeaders)
            merged.SheetRowIndex = tableRow.SheetRowIndex
            If tableRow.Values IsNot Nothing Then
                For Each pair In tableRow.Values
                    If merged.Values Is Nothing Then Continue For
                    Dim mergedValue As String = merged.GetValue(pair.Key)
                    If String.IsNullOrWhiteSpace(mergedValue) Then
                        merged.Values(pair.Key) = pair.Value
                    End If
                Next
            End If
            data.PartListTableRows(i) = merged
        Next
    End Sub

    Private Shared Sub EnrichSnapshotWithSdkMetadata(draftDoc As Object,
                                                     snapshot As PartListTableSnapshot,
                                                     logger As AppLogger)
        If draftDoc Is Nothing OrElse snapshot Is Nothing Then Return

        Dim partList As Object = TryGetPrimaryPartsList(draftDoc)
        If partList Is Nothing Then Return

        snapshot.SourceCollection = "PartsLists"
        Try
            Dim isUpToDateObj As Object = CallByName(partList, "IsUpToDate", CallType.Get)
            If isUpToDateObj IsNot Nothing Then
                snapshot.IsUpToDate = Convert.ToBoolean(isUpToDateObj, CultureInfo.InvariantCulture)
            End If
        Catch ex As Exception
            logger?.Warn("[METADATA][PARTLIST][SDK][IsUpToDate][WARN] " & ex.Message)
        End Try

        If snapshot.IsUpToDate.HasValue AndAlso Not snapshot.IsUpToDate.Value Then
            Try
                CallByName(partList, "Update", CallType.Method)
                logger?.Log("[METADATA][PARTLIST][SDK][Update][OK]")
                Dim refreshed As PartListTableSnapshot = PartsListCellWriter.TryReadPartListTableFromDraft(draftDoc, logger)
                If refreshed IsNot Nothing Then
                    snapshot.Headers = If(refreshed.Headers, New List(Of String)())
                    snapshot.Rows = If(refreshed.Rows, New List(Of PartListTableRow)())
                End If
            Catch ex As Exception
                logger?.Warn("[METADATA][PARTLIST][SDK][Update][WARN] " & ex.Message)
            End Try
        End If

        Try
            Dim modelLink As Object = CallByName(partList, "ModelLink", CallType.Get)
            If modelLink IsNot Nothing Then
                snapshot.LinkedFileName = Convert.ToString(CallByName(modelLink, "FileName", CallType.Get))
            End If
        Catch ex As Exception
            logger?.Warn("[METADATA][PARTLIST][SDK][ModelLink][WARN] " & ex.Message)
        End Try

        Try
            snapshot.AssemblyFileName = Convert.ToString(CallByName(partList, "AssemblyFileName", CallType.Get))
        Catch ex As Exception
            logger?.Warn("[METADATA][PARTLIST][SDK][AssemblyFileName][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Function TryGetPrimaryPartsList(draftDoc As Object) As Object
        If draftDoc Is Nothing Then Return Nothing
        Try
            Dim lists As Object = CallByName(draftDoc, "PartsLists", CallType.Get)
            If lists IsNot Nothing Then
                Dim count As Integer = Convert.ToInt32(CallByName(lists, "Count", CallType.Get), CultureInfo.InvariantCulture)
                If count > 0 Then Return CallByName(lists, "Item", CallType.Method, 1)
            End If
        Catch
        End Try
        Return Nothing
    End Function
End Class
