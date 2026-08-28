Option Strict Off

''' <summary>Una fila editable de PART_LIST (pieza en conjunto o pieza suelta).</summary>
Public Class PartListRowMetadata
    ''' <summary>Índice de fila 1-based en la tabla PART_LIST de Solid Edge.</summary>
    Public Property PartListRowIndex As Integer = 1

    Public Property Numero As String
    Public Property Cantidad As String
    Public Property NombreArchivo As String
    Public Property Denominacion As String
    Public Property Material As String
    Public Property Espesor As String
    Public Property LargoL As String
    Public Property AltoH As String
    Public Property DatoD As String
    Public Property Peso As String

    Public Property NumeroSource As String
    Public Property CantidadSource As String
    Public Property NombreArchivoSource As String
    Public Property DenominacionSource As String
    Public Property MaterialSource As String
    Public Property EspesorSource As String
    Public Property LHDSource As String
    Public Property PesoSource As String

    Public Property EspesorIsManual As Boolean

    Public Function CloneShallow() As PartListRowMetadata
        Return DirectCast(Me.MemberwiseClone(), PartListRowMetadata)
    End Function

    Public Shared Function FromDrawingMetadataInput(data As DrawingMetadataInput) As PartListRowMetadata
        If data Is Nothing Then Return New PartListRowMetadata()
        Return New PartListRowMetadata With {
            .PartListRowIndex = 1,
            .Numero = data.Numero,
            .Cantidad = data.Cantidad,
            .NombreArchivo = data.NombreArchivo,
            .Denominacion = If(data.Denominacion, data.Titulo),
            .Material = data.Material,
            .Espesor = data.Espesor,
            .LargoL = data.LargoL,
            .AltoH = data.AltoH,
            .DatoD = data.DatoD,
            .Peso = data.Peso,
            .NumeroSource = data.NumeroSource,
            .CantidadSource = data.CantidadSource,
            .NombreArchivoSource = data.NombreArchivoSource,
            .DenominacionSource = If(data.DenominacionSource, data.TituloSource),
            .MaterialSource = data.MaterialSource,
            .EspesorSource = data.EspesorSource,
            .LHDSource = data.LHDSource,
            .PesoSource = data.PesoSource,
            .EspesorIsManual = data.EspesorIsManual
        }
    End Function

    Public Sub CopyToDrawingMetadataInput(data As DrawingMetadataInput)
        If data Is Nothing Then Return
        data.Numero = Numero
        data.Cantidad = Cantidad
        data.NombreArchivo = NombreArchivo
        data.Denominacion = Denominacion
        data.Material = Material
        data.Espesor = Espesor
        data.LargoL = LargoL
        data.AltoH = AltoH
        data.DatoD = DatoD
        data.Peso = Peso
        data.NumeroSource = NumeroSource
        data.CantidadSource = CantidadSource
        data.NombreArchivoSource = NombreArchivoSource
        data.DenominacionSource = DenominacionSource
        data.MaterialSource = MaterialSource
        data.EspesorSource = EspesorSource
        data.LHDSource = LHDSource
        data.PesoSource = PesoSource
        data.EspesorIsManual = EspesorIsManual
    End Sub
End Class
