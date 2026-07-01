Option Strict Off

Imports System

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

    Public Function CloneShallow() As DrawingMetadataInput
        Return DirectCast(Me.MemberwiseClone(), DrawingMetadataInput)
    End Function
End Class
