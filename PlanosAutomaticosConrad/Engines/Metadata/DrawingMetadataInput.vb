Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Linq

Public Class DrawingMetadataInput
    Public Property Cliente As String
    Public Property Proyecto As String
    Public Property Pedido As String
    Public Property PedidoSource As String
    Public Property Plano As String
    Public Property Titulo As String
    Public Property Revision As String
    Public Property Autor As String
    Public Property Fecha As Date = Date.Today
    Public Property FechaSource As String

    Public Property Numero As String = "1"
    Public Property Cantidad As String = "1"
    Public Property NombreArchivo As String
    Public Property Denominacion As String
    Public Property Material As String
    Public Property Espesor As String
    Public Property LargoL As String
    Public Property AltoH As String
    Public Property DatoD As String
    Public Property Peso As String

    Public Property ClienteSource As String
    Public Property ProyectoSource As String
    Public Property PlanoSource As String
    Public Property TituloSource As String
    Public Property RevisionSource As String
    Public Property AutorSource As String

    Public Property NumeroSource As String
    Public Property CantidadSource As String
    Public Property NombreArchivoSource As String
    Public Property DenominacionSource As String
    Public Property MaterialSource As String
    Public Property EspesorSource As String
    Public Property LHDSource As String
    Public Property PesoSource As String

    Public Property LinkedModelPath As String

    ''' <summary>True si el usuario editó el espesor en la UI (fuente «manual»).</summary>
    Public Property EspesorIsManual As Boolean

    ''' <summary>Todas las filas de PART_LIST cuando el DFT es un conjunto (o una fila en pieza suelta).</summary>
    Public Property PartListRows As New List(Of PartListRowMetadata)()

    ''' <summary>Cabeceras de columna de la PART_LIST del DFT (orden original).</summary>
    Public Property PartListTableHeaders As New List(Of String)()

    ''' <summary>Filas de tabla PART_LIST con todas las celdas (para lectura/escritura dinámica).</summary>
    Public Property PartListTableRows As New List(Of PartListTableRow)()

    Public ReadOnly Property HasMultiplePartListRows As Boolean
        Get
            Return PartListRows IsNot Nothing AndAlso PartListRows.Count > 1
        End Get
    End Property

    Public Sub EnsurePartListRowsFromSingleFields()
        If PartListRows Is Nothing Then PartListRows = New List(Of PartListRowMetadata)()
        If PartListRows.Count > 0 Then Return
        PartListRows.Add(PartListRowMetadata.FromDrawingMetadataInput(Me))
    End Sub

    Public Sub SyncSingleFieldsFromFirstPartListRow()
        If PartListRows Is Nothing OrElse PartListRows.Count = 0 Then Return
        PartListRows(0).CopyToDrawingMetadataInput(Me)
    End Sub

    Public Function CloneShallow() As DrawingMetadataInput
        Dim clone As DrawingMetadataInput = DirectCast(Me.MemberwiseClone(), DrawingMetadataInput)
        If PartListRows IsNot Nothing Then
            clone.PartListRows = PartListRows.Select(Function(row) row.CloneShallow()).ToList()
        Else
            clone.PartListRows = New List(Of PartListRowMetadata)()
        End If
        If PartListTableHeaders IsNot Nothing Then
            clone.PartListTableHeaders = PartListTableHeaders.ToList()
        Else
            clone.PartListTableHeaders = New List(Of String)()
        End If
        If PartListTableRows IsNot Nothing Then
            clone.PartListTableRows = PartListTableRows.Select(Function(row) CloneTableRow(row)).ToList()
        Else
            clone.PartListTableRows = New List(Of PartListTableRow)()
        End If
        Return clone
    End Function

    Private Shared Function CloneTableRow(source As PartListTableRow) As PartListTableRow
        If source Is Nothing Then Return New PartListTableRow()
        Dim copy As New PartListTableRow() With {.SheetRowIndex = source.SheetRowIndex}
        If source.Values IsNot Nothing Then
            For Each pair In source.Values
                copy.Values(pair.Key) = pair.Value
            Next
        End If
        Return copy
    End Function
End Class
