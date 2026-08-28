Option Strict Off

Imports System.Collections.Generic

''' <summary>Tabla PART_LIST tal como está en el DFT: cabeceras + filas de celdas.</summary>
Public Class PartListTableSnapshot
    Public Property Headers As New List(Of String)()
    Public Property Rows As New List(Of PartListTableRow)()
    Public Property SourceCollection As String = String.Empty
    Public Property LinkedFileName As String = String.Empty
    Public Property AssemblyFileName As String = String.Empty
    Public Property IsUpToDate As Boolean?

    Public ReadOnly Property RowCount As Integer
        Get
            Return If(Rows Is Nothing, 0, Rows.Count)
        End Get
    End Property

    Public ReadOnly Property ColumnCount As Integer
        Get
            Return If(Headers Is Nothing, 0, Headers.Count)
        End Get
    End Property
End Class

Public Class PartListTableRow
    Public Property SheetRowIndex As Integer = 1
    ''' <summary>Valores por nombre de columna (cabecera PART_LIST).</summary>
    Public Property Values As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)

    Public Function GetValue(header As String) As String
        If String.IsNullOrWhiteSpace(header) OrElse Values Is Nothing Then Return String.Empty
        Dim value As String = Nothing
        If Values.TryGetValue(header.Trim(), value) Then Return If(value, String.Empty).Trim()
        Return String.Empty
    End Function
End Class
