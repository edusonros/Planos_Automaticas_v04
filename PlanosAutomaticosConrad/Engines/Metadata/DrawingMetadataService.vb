Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text.RegularExpressions
Imports SolidEdgePart

Public NotInheritable Class DrawingMetadataService
    Private Const TolMm As Double = 0.5R
    Private Const PhysPropAccuracy As Double = 0.0001R

    Private Sub New()
    End Sub

    Public Shared Function TryLoadMetadataFromModelFile(modelPath As String,
                                                        showSe As Boolean,
                                                        logger As AppLogger,
                                                        ByRef data As DrawingMetadataInput) As Boolean
        data = New DrawingMetadataInput()
        If String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then Return False

        Dim session As New SolidEdgeSession(logger)
        Dim doc As Object = Nothing

        Try
            OleMessageFilter.Register()
            If Not session.Connect(showSe) Then Return False

            logger.Log("[METADATA][MODEL][OPEN][TRY] " & modelPath)
            doc = CallByName(CallByName(session.ApplicationObject, "Documents", CallType.Get), "Open", CallType.Method, modelPath)
            logger.Log("[METADATA][MODEL][OPEN][OK]")

            Dim ext As String = Path.GetExtension(modelPath).ToLowerInvariant()
            PopulateCommonTitleBlockFields(doc, modelPath, data, logger, "modelo")

            If ext = ".asm" Then
                ClearPartListFields(data)
            Else
                PopulatePartListFieldsFromDocument(doc, modelPath, data, logger, "modelo")
                ApplySinglePartExplicitRules(modelPath, data, logger)
                EnrichPartListPhysicalFields(doc, Nothing, data, logger)
            End If

            Return True
        Catch ex As Exception
            logger.Error("[METADATA][MODEL][FAIL] " & ex.Message)
            Return False
        Finally
            TryCloseDocument(doc, False, logger)
            session.Disconnect()
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Public Shared Function TryLoadMetadataFromDraftPath(dftPath As String,
                                                        showSe As Boolean,
                                                        logger As AppLogger,
                                                        ByRef data As DrawingMetadataInput) As Boolean
        data = New DrawingMetadataInput()
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return False
        If Not String.Equals(Path.GetExtension(dftPath), ".dft", StringComparison.OrdinalIgnoreCase) Then Return False

        Dim session As New SolidEdgeSession(logger)
        Dim draftDoc As Object = Nothing

        Try
            OleMessageFilter.Register()
            If Not session.Connect(showSe) Then Return False

            logger.Log("[METADATA][DFT][OPEN][TRY] " & dftPath)
            draftDoc = CallByName(CallByName(session.ApplicationObject, "Documents", CallType.Get), "Open", CallType.Method, dftPath)
            logger.Log("[METADATA][DFT][OPEN][OK]")

            PopulateCommonTitleBlockFields(draftDoc, dftPath, data, logger, "DFT")
            PopulatePartListFieldsFromDocument(draftDoc, dftPath, data, logger, "DFT")
            EnrichPartListPhysicalFields(Nothing, draftDoc, data, logger)

            Dim linkedModelPath As String = TryGetPrimaryLinkedModelFullPath(draftDoc)
            data.LinkedModelPath = linkedModelPath
            If Not String.IsNullOrWhiteSpace(linkedModelPath) AndAlso File.Exists(linkedModelPath) Then
                Dim linkedData As DrawingMetadataInput = Nothing
                If TryLoadMetadataFromModelFile(linkedModelPath, showSe, logger, linkedData) AndAlso linkedData IsNot Nothing Then
                    FillEmptyFieldsFromModel(data, linkedData)
                End If
            End If

            Return True
        Catch ex As Exception
            logger.Error("[METADATA][DFT][FAIL] " & ex.Message)
            Return False
        Finally
            TryCloseDocument(draftDoc, False, logger)
            session.Disconnect()
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Public Shared Function ApplyMetadataToDraftAndLinkedModel(dftPath As String,
                                                              metadata As DrawingMetadataInput,
                                                              fallbackModelPath As String,
                                                              showSe As Boolean,
                                                              logger As AppLogger) As Boolean
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) OrElse metadata Is Nothing Then Return False

        Dim session As New SolidEdgeSession(logger)
        Dim draftDoc As Object = Nothing
        Dim modelDoc As Object = Nothing

        Try
            OleMessageFilter.Register()
            If Not session.Connect(showSe) Then Return False

            draftDoc = CallByName(CallByName(session.ApplicationObject, "Documents", CallType.Get), "Open", CallType.Method, dftPath)
            logger.Log("[METADATA][APPLY][DFT_OPEN][OK] " & dftPath)

            Dim modelPath As String = TryGetPrimaryLinkedModelFullPath(draftDoc)
            If String.IsNullOrWhiteSpace(modelPath) Then modelPath = fallbackModelPath

            If Not String.IsNullOrWhiteSpace(modelPath) AndAlso File.Exists(modelPath) Then
                Try
                    modelDoc = CallByName(CallByName(session.ApplicationObject, "Documents", CallType.Get), "Open", CallType.Method, modelPath)
                    logger.Log("[METADATA][APPLY][MODEL_OPEN][OK] " & modelPath)
                Catch exOpenModel As Exception
                    logger.Warn("[METADATA][APPLY][MODEL_OPEN][WARN] " & exOpenModel.Message)
                    modelDoc = Nothing
                End Try
            End If

            ApplyTitleBlockProperties(draftDoc, metadata, logger)
            ApplyPartListProperties(draftDoc, metadata, logger)

            If modelDoc IsNot Nothing Then
                ApplyModelProperties(modelDoc, metadata, logger)
                TrySaveDocument(modelDoc, logger)
            End If

            TrySaveDocument(draftDoc, logger)
            TryActivateDocument(draftDoc, logger)
            logger.Log("[METADATA][APPLY][OK]")
            Return True
        Catch ex As Exception
            logger.Error("[METADATA][APPLY][FAIL] " & ex.Message)
            Return False
        Finally
            TryCloseDocument(modelDoc, True, logger)
            session.Disconnect()
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Public Shared Function InferPedidoFromPath(inputPath As String, logger As AppLogger) As String
        If String.IsNullOrWhiteSpace(inputPath) Then Return String.Empty

        Dim folder As String = String.Empty
        Try
            folder = Path.GetFileName(Path.GetDirectoryName(inputPath))
        Catch
            folder = String.Empty
        End Try

        Dim candidates As String() = {folder, Path.GetFileNameWithoutExtension(inputPath)}
        For Each candidate In candidates
            If String.IsNullOrWhiteSpace(candidate) Then Continue For
            If Regex.IsMatch(candidate, "\d{3,}[-_]\d{2,}[-_]\d{2,}", RegexOptions.IgnoreCase) Then
                If logger IsNot Nothing Then logger.Log("[METADATA][PEDIDO][INFERRED] " & candidate)
                Return candidate
            End If
        Next

        Return String.Empty
    End Function

    Public Shared Function InferPlanoFromFileName(filePath As String) As String
        If String.IsNullOrWhiteSpace(filePath) Then Return String.Empty

        Dim name As String = String.Empty
        Try
            name = Path.GetFileNameWithoutExtension(filePath).Trim()
        Catch
            Return String.Empty
        End Try

        If name.Length = 0 Then Return String.Empty
        Dim sp As Integer = name.IndexOfAny(New Char() {" "c, ControlChars.Tab})
        If sp > 0 Then Return name.Substring(0, sp).TrimEnd()
        Return name
    End Function

    Public Shared Function InferDenominacionListaFromFileName(filePath As String) As String
        If String.IsNullOrWhiteSpace(filePath) Then Return String.Empty

        Dim name As String = String.Empty
        Try
            name = Path.GetFileNameWithoutExtension(filePath).Trim()
        Catch
            Return String.Empty
        End Try

        If name.Length = 0 Then Return String.Empty
        Dim sp As Integer = name.IndexOfAny(New Char() {" "c, ControlChars.Tab})
        If sp < 0 OrElse sp >= name.Length - 1 Then Return String.Empty
        Return name.Substring(sp + 1).Trim()
    End Function

    Private Shared Sub PopulateCommonTitleBlockFields(doc As Object,
                                                      sourcePath As String,
                                                      data As DrawingMetadataInput,
                                                      logger As AppLogger,
                                                      sourceTag As String)
        data.Cliente = FirstNonEmpty(
            GetDocumentProperty(doc, "DocumentSummaryInformation", {"Company", "Empresa"}),
            GetDocumentProperty(doc, "Custom", {"Cliente", "Client", "Empresa"}))
        data.ClienteSource = If(String.IsNullOrWhiteSpace(data.Cliente), "vacío", sourceTag)

        data.Proyecto = FirstNonEmpty(
            GetDocumentProperty(doc, "ProjectInformation", {"Project Name", "Project", "Nombre de proyecto"}),
            GetDocumentProperty(doc, "Custom", {"Proyecto", "PROYECTO"}))
        data.ProyectoSource = If(String.IsNullOrWhiteSpace(data.Proyecto), "vacío", sourceTag)

        data.Pedido = FirstNonEmpty(
            GetDocumentProperty(doc, "Custom", {
                "Pedido", "PEDIDO", "Order", "ORDER", "Purchase Order", "PurchaseOrder",
                "NumeroPedido", "Número de pedido", "Numero de pedido",
                "Nº pedido", "No pedido", "No. pedido", "N.º pedido",
                "RefPedido", "REF_PEDIDO", "Ref. pedido", "PedidoCliente",
                "OC", "Orden de compra", "OrdenCompra"}))
        If String.IsNullOrWhiteSpace(data.Pedido) Then
            data.Pedido = FirstNonEmpty(
                GetDocumentProperty(doc, "ProjectInformation", {"Stock Number", "Número de existencias"}))
            If Not String.IsNullOrWhiteSpace(data.Pedido) Then
                data.PedidoSource = sourceTag & " (Stock Number)"
            End If
        End If
        If String.IsNullOrWhiteSpace(data.Pedido) Then
            data.Pedido = InferPedidoFromPath(sourcePath, logger)
            data.PedidoSource = If(String.IsNullOrWhiteSpace(data.Pedido), "vacío", "Inferido (carpeta o nombre de archivo)")
        ElseIf String.IsNullOrWhiteSpace(data.PedidoSource) Then
            data.PedidoSource = sourceTag
        End If

        data.Plano = FirstNonEmpty(
            GetDocumentProperty(doc, "ProjectInformation", {"Document Number", "Número de documento", "Part Number", "Número de pieza"}),
            GetDocumentProperty(doc, "Custom", {"Plano", "CODIGO", "Codigo", "Numero de plano", "Número de plano"}))
        If String.IsNullOrWhiteSpace(data.Plano) Then
            data.Plano = InferPlanoFromFileName(sourcePath)
            data.PlanoSource = If(String.IsNullOrWhiteSpace(data.Plano), "vacío", "calculado (nombre fichero)")
        Else
            data.PlanoSource = sourceTag
        End If

        data.Titulo = FirstNonEmpty(
            GetDocumentProperty(doc, "SummaryInformation", {"Subject", "Title", "Document Title", "Título", "Titulo"}),
            GetDocumentProperty(doc, "Custom", {"Titulo", "Título"}))
        data.TituloSource = If(String.IsNullOrWhiteSpace(data.Titulo), "vacío", sourceTag)

        data.Revision = FirstNonEmpty(
            GetDocumentProperty(doc, "SummaryInformation", {"Número de revisión", "Revision Number", "Revision", "Revisión"}),
            GetDocumentProperty(doc, "ProjectInformation", {"Revision", "Revision Number", "Revisión"}),
            GetDocumentProperty(doc, "Custom", {"Revision", "Revisión"}))
        data.RevisionSource = If(String.IsNullOrWhiteSpace(data.Revision), "vacío", sourceTag)

        data.Autor = FirstNonEmpty(
            GetDocumentProperty(doc, "SummaryInformation", {"Author", "Autor"}),
            GetDocumentProperty(doc, "Custom", {"Autor"}))
        data.AutorSource = If(String.IsNullOrWhiteSpace(data.Autor), "vacío", sourceTag)

        Dim fechaTxt As String = FirstNonEmpty(
            GetDocumentProperty(doc, "Custom", {"FechaPlano", "Fecha"}),
            GetDocumentProperty(doc, "SummaryInformation", {"Creation Date"}))
        Dim parsed As Date
        If Not String.IsNullOrWhiteSpace(fechaTxt) AndAlso Date.TryParse(fechaTxt, parsed) Then
            data.Fecha = parsed.Date
            data.FechaSource = sourceTag
        Else
            data.Fecha = Date.Today
            data.FechaSource = "vacío"
        End If
    End Sub

    Private Shared Sub PopulatePartListFieldsFromDocument(doc As Object,
                                                          sourcePath As String,
                                                          data As DrawingMetadataInput,
                                                          logger As AppLogger,
                                                          sourceTag As String)
        data.Numero = FirstNonEmpty(GetDocumentProperty(doc, "Custom", {"Numero", "Número", "ItemNumber", "NumeroPartList"}), "1")
        data.NumeroSource = If(String.IsNullOrWhiteSpace(data.Numero), "vacío", sourceTag)

        data.Cantidad = FirstNonEmpty(GetDocumentProperty(doc, "Custom", {"Cantidad", "Quantity"}), "1")
        data.CantidadSource = If(String.IsNullOrWhiteSpace(data.Cantidad), "vacío", sourceTag)

        data.NombreArchivo = FirstNonEmpty(GetDocumentProperty(doc, "Custom", {"NombreArchivo", "FileName"}), Path.GetFileName(sourcePath))
        data.NombreArchivoSource = If(String.IsNullOrWhiteSpace(data.NombreArchivo), "vacío", "calculado (nombre fichero)")

        Dim denominacionCustom As String = GetDocumentProperty(doc, "Custom", {"Denominacion", "Denominación"})
        If Not String.IsNullOrWhiteSpace(denominacionCustom) Then
            data.Denominacion = denominacionCustom
            data.DenominacionSource = sourceTag
        Else
            data.Denominacion = InferDenominacionListaFromFileName(sourcePath)
            data.DenominacionSource = If(String.IsNullOrWhiteSpace(data.Denominacion), "vacío", "calculado (nombre fichero)")
        End If

        data.Material = FirstNonEmpty(
            GetDocumentProperty(doc, "MechanicalModeling", {"Material"}),
            GetDocumentProperty(doc, "ProjectInformation", {"Material"}),
            GetDocumentProperty(doc, "Custom", {"Material"}))
        data.MaterialSource = If(String.IsNullOrWhiteSpace(data.Material), "vacío", sourceTag)

        data.Espesor = FirstNonEmpty(
            GetDocumentProperty(doc, "Custom", {"Espesor", "Thickness", "Espesor del material"}),
            GetDocumentProperty(doc, "MechanicalModeling", {"Sheet Metal Gauge", "Thickness"}))
        data.EspesorSource = If(String.IsNullOrWhiteSpace(data.Espesor), "vacío", sourceTag)

        data.LargoL = FirstNonEmpty(GetDocumentProperty(doc, "Custom", {"L", "Largo", "Longitud"}))
        data.AltoH = FirstNonEmpty(GetDocumentProperty(doc, "Custom", {"H", "Alto", "Altura"}))
        data.DatoD = FirstNonEmpty(GetDocumentProperty(doc, "Custom", {"D", "Profundidad", "Fondo"}))
        data.LHDSource = If(String.IsNullOrWhiteSpace(data.LargoL) AndAlso String.IsNullOrWhiteSpace(data.AltoH) AndAlso String.IsNullOrWhiteSpace(data.DatoD),
                            "vacío",
                            sourceTag)

        data.Peso = FirstNonEmpty(GetDocumentProperty(doc, "Custom", {"Peso", "Weight", "Mass"}))
        data.PesoSource = If(String.IsNullOrWhiteSpace(data.Peso), "vacío", sourceTag)
    End Sub

    Private Shared Sub ApplyTitleBlockProperties(doc As Object, data As DrawingMetadataInput, logger As AppLogger)
        SetStandardAndCustomProperty(doc, "DocumentSummaryInformation", "Company", data.Cliente, "Custom", {"Cliente", "Client", "Empresa"}, logger)
        SetStandardAndCustomProperty(doc, "ProjectInformation", "Project Name", data.Proyecto, "Custom", {"Proyecto", "PROYECTO"}, logger)
        SetCustomPropertyAliases(doc, {"Pedido", "PEDIDO", "Order", "ORDER"}, data.Pedido, logger)
        SetStandardAndCustomProperty(doc, "ProjectInformation", "Document Number", data.Plano, "Custom", {"Plano", "CODIGO", "Codigo", "Numero de plano"}, logger)
        SetStandardAndCustomProperty(doc, "SummaryInformation", "Title", data.Titulo, "Custom", {"Titulo", "Título"}, logger)
        SetStandardAndCustomProperty(doc, "SummaryInformation", "Revision Number", data.Revision, "Custom", {"Revision", "Revisión"}, logger)
        SetStandardAndCustomProperty(doc, "SummaryInformation", "Author", data.Autor, "Custom", {"Autor"}, logger)
        SetCustomPropertyAliases(doc, {"FechaPlano", "Fecha"}, data.Fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), logger)
    End Sub

    Private Shared Sub ApplyPartListProperties(doc As Object, data As DrawingMetadataInput, logger As AppLogger)
        SetCustomPropertyAliases(doc, {"Numero", "Número", "ItemNumber", "NumeroPartList"}, data.Numero, logger)
        SetCustomPropertyAliases(doc, {"Cantidad", "Quantity"}, data.Cantidad, logger)
        SetCustomPropertyAliases(doc, {"NombreArchivo", "FileName"}, data.NombreArchivo, logger)
        SetCustomPropertyAliases(doc, {"Denominacion", "Denominación"}, data.Denominacion, logger)
        SetCustomPropertyAliases(doc, {"Material"}, data.Material, logger)
        SetCustomPropertyAliases(doc, {"Espesor", "Thickness", "Espesor del material"}, data.Espesor, logger)
        SetCustomPropertyAliases(doc, {"L", "Largo", "Longitud"}, data.LargoL, logger)
        SetCustomPropertyAliases(doc, {"H", "Alto", "Altura"}, data.AltoH, logger)
        SetCustomPropertyAliases(doc, {"D", "Ancho", "Profundidad", "Fondo"}, data.DatoD, logger)
        SetCustomPropertyAliases(doc, {"Peso", "Weight", "Mass"}, data.Peso, logger)
    End Sub

    Private Shared Sub ApplyModelProperties(doc As Object, data As DrawingMetadataInput, logger As AppLogger)
        ApplyTitleBlockProperties(doc, data, logger)
        ApplyPartListProperties(doc, data, logger)
    End Sub

    Public Shared Sub ApplySinglePartExplicitRules(modelPath As String, data As DrawingMetadataInput, logger As AppLogger)
        If data Is Nothing OrElse String.IsNullOrWhiteSpace(modelPath) Then Return

        Try
            data.NombreArchivo = Path.GetFileName(modelPath)
            data.NombreArchivoSource = "calculado (nombre fichero)"
        Catch
        End Try

        If String.IsNullOrWhiteSpace(data.Plano) Then
            data.Plano = InferPlanoFromFileName(modelPath)
            data.PlanoSource = If(String.IsNullOrWhiteSpace(data.Plano), "vacío", "calculado (nombre fichero)")
            If logger IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(data.Plano) Then
                logger.Log("[METADATA][PLANO][FROM_FILENAME] " & data.Plano)
            End If
        End If

        If String.IsNullOrWhiteSpace(data.Denominacion) Then
            data.Denominacion = InferDenominacionListaFromFileName(modelPath)
            data.DenominacionSource = If(String.IsNullOrWhiteSpace(data.Denominacion), "vacío", "calculado (nombre fichero)")
        End If

        data.Cantidad = "1"
        data.CantidadSource = "calculado"
        data.Numero = "1"
        data.NumeroSource = "calculado"
    End Sub

    Private Shared Sub EnrichPartListPhysicalFields(modelDoc As Object,
                                                    draftDoc As Object,
                                                    data As DrawingMetadataInput,
                                                    logger As AppLogger)
        If data Is Nothing Then Return

        Dim materialDoc As Object = If(modelDoc, draftDoc)
        If materialDoc IsNot Nothing AndAlso String.IsNullOrWhiteSpace(data.Material) Then
            TryDetectMaterial(materialDoc, logger, data)
        End If

        If String.IsNullOrWhiteSpace(data.Espesor) Then
            TryDetectEspesor(modelDoc, draftDoc, logger, data)
        End If

        If draftDoc IsNot Nothing Then
            TryEnrichLhdFromDrawingViews(draftDoc, data, logger)
        End If

        If modelDoc IsNot Nothing Then
            If String.IsNullOrWhiteSpace(data.Peso) Then
                TryDetectPeso(modelDoc, logger, data)
            End If

            If String.IsNullOrWhiteSpace(data.LargoL) OrElse String.IsNullOrWhiteSpace(data.AltoH) OrElse String.IsNullOrWhiteSpace(data.DatoD) Then
                Dim l As String = String.Empty
                Dim h As String = String.Empty
                Dim d As String = String.Empty
                If TryComputeLhdFromModelDoc(modelDoc, logger, l, h, d) Then
                    If String.IsNullOrWhiteSpace(data.LargoL) Then data.LargoL = l
                    If String.IsNullOrWhiteSpace(data.AltoH) Then data.AltoH = h
                    If String.IsNullOrWhiteSpace(data.DatoD) Then data.DatoD = d
                    If data.LHDSource = "vacío" OrElse String.IsNullOrWhiteSpace(data.LHDSource) Then
                        data.LHDSource = "Caja 3D (modelo)"
                    End If
                End If
            End If
        End If

        If draftDoc IsNot Nothing AndAlso
           (String.IsNullOrWhiteSpace(data.LargoL) OrElse String.IsNullOrWhiteSpace(data.AltoH) OrElse String.IsNullOrWhiteSpace(data.DatoD)) Then
            Dim l As String = String.Empty
            Dim h As String = String.Empty
            Dim d As String = String.Empty
            If TryComputeLhdFromDraft(draftDoc, logger, l, h, d) Then
                If String.IsNullOrWhiteSpace(data.LargoL) Then data.LargoL = l
                If String.IsNullOrWhiteSpace(data.AltoH) Then data.AltoH = h
                If String.IsNullOrWhiteSpace(data.DatoD) Then data.DatoD = d
                If data.LHDSource = "vacío" OrElse String.IsNullOrWhiteSpace(data.LHDSource) Then
                    data.LHDSource = "Calculado (DFT)"
                End If
            End If
        End If
    End Sub

    ''' <summary>
    ''' Tras acotar el DFT: L=max total, D=ancho (planta), H=altura (perfil), espesor desde PSM si aplica.
    ''' Escribe propiedades custom y actualiza la PART LIST enlazada.
    ''' </summary>
    Public Shared Function TryRefreshPartListFromDraftDocument(draftDoc As Object,
                                                              dftPath As String,
                                                              logger As AppLogger) As Boolean
        If draftDoc Is Nothing Then Return False

        Try
            Dim data As New DrawingMetadataInput()
            PopulateCommonTitleBlockFields(draftDoc, dftPath, data, logger, "DFT")
            PopulatePartListFieldsFromDocument(draftDoc, dftPath, data, logger, "DFT")

            Dim modelPath As String = TryGetPrimaryLinkedModelFullPath(draftDoc)
            Dim modelDoc As Object = TryFindOpenDocumentByPath(draftDoc, modelPath)
            If modelDoc IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(modelPath) Then
                Dim modelData As New DrawingMetadataInput()
                PopulateCommonTitleBlockFields(modelDoc, modelPath, modelData, logger, "modelo")
                PopulatePartListFieldsFromDocument(modelDoc, modelPath, modelData, logger, "modelo")
                ApplySinglePartExplicitRules(modelPath, modelData, logger)
                FillEmptyFieldsFromModel(data, modelData)
            ElseIf Not String.IsNullOrWhiteSpace(modelPath) Then
                ApplySinglePartExplicitRules(modelPath, data, logger)
            End If

            EnrichPartListPhysicalFields(modelDoc, draftDoc, data, logger)

            ApplyTitleBlockProperties(draftDoc, data, logger)
            ApplyPartListProperties(draftDoc, data, logger)
            If modelDoc IsNot Nothing Then
                ApplyPartListProperties(modelDoc, data, logger)
            End If

            TryUpdatePartsLists(draftDoc, logger)
            logger?.Log("[METADATA][REFRESH][OK] plano=" & If(data.Plano, "") &
                        " pedido=" & If(data.Pedido, "") &
                        " L=" & If(data.LargoL, "") &
                        " H=" & If(data.AltoH, "") &
                        " D=" & If(data.DatoD, "") &
                        " esp=" & If(data.Espesor, ""))
            Return True
        Catch ex As Exception
            logger?.Warn("[METADATA][REFRESH][FAIL] " & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Sub TryEnrichLhdFromDrawingViews(draftDoc As Object,
                                                    data As DrawingMetadataInput,
                                                    logger As AppLogger)
        If draftDoc Is Nothing OrElse data Is Nothing Then Return

        Dim l As String = String.Empty
        Dim h As String = String.Empty
        Dim d As String = String.Empty
        If Not TryComputeLhdFromDrawingViewTotals(draftDoc, logger, l, h, d) Then Return

        data.LargoL = l
        data.AltoH = h
        data.DatoD = d
        data.LHDSource = "Cotas DFT (totales)"
        logger?.Log("[METADATA][LHD][FROM_VIEW_TOTALS] L=" & l & " H=" & h & " D=" & d)
    End Sub

    Public Shared Function TryComputeLhdFromDrawingViewTotals(draftDoc As Object,
                                                              logger As AppLogger,
                                                              ByRef L As String,
                                                              ByRef H As String,
                                                              ByRef D As String) As Boolean
        L = String.Empty
        H = String.Empty
        D = String.Empty
        If draftDoc Is Nothing Then Return False

        Dim views = ScanDrawingViewTotals(draftDoc)
        If views Is Nothing OrElse views.Count = 0 Then Return False

        Dim principal = views.OrderByDescending(Function(v) v.Area).FirstOrDefault()
        If principal Is Nothing Then Return False

        Dim planeHoriz = principal.MaxHorizMm
        Dim planeVert = principal.MaxVertMm
        If planeHoriz <= 0 AndAlso planeVert <= 0 Then Return False

        If planeHoriz <= 0 Then planeHoriz = planeVert
        If planeVert <= 0 Then planeVert = planeHoriz

        Dim anchoMm = Math.Min(planeHoriz, planeVert)
        Dim longMm = Math.Max(planeHoriz, planeVert)

        Dim profileHeightMm As Double = 0
        For Each view In views
            If ReferenceEquals(view, principal) Then Continue For
            If view.MaxVertMm > profileHeightMm Then profileHeightMm = view.MaxVertMm
        Next

        Dim alturaMm = If(profileHeightMm > anchoMm * 0.5R, profileHeightMm, planeVert)
        longMm = Math.Max(longMm, alturaMm)

        L = FormatIntMm(longMm)
        H = FormatIntMm(alturaMm)
        D = FormatIntMm(anchoMm)
        Return True
    End Function

    Private Shared Sub TryDetectMaterial(doc As Object, logger As AppLogger, data As DrawingMetadataInput)
        If doc Is Nothing OrElse data Is Nothing Then Return

        Dim value As String = FirstNonEmpty(
            GetDocumentProperty(doc, "MechanicalModeling", {"Material"}),
            GetDocumentProperty(doc, "Custom", {"Material"}),
            GetDocumentProperty(doc, "ProjectInformation", {"Material"}))

        If Not String.IsNullOrWhiteSpace(value) Then
            data.Material = value.Trim()
            data.MaterialSource = "Model.MechanicalModeling.Material"
            If logger IsNot Nothing Then logger.Log("[METADATA][MATERIAL][FOUND] " & value)
            Return
        End If

        data.Material = String.Empty
        data.MaterialSource = "vacío"
        If logger IsNot Nothing Then logger.Log("[METADATA][MATERIAL][MISSING]")
    End Sub

    Private Shared Sub TryDetectEspesor(modelDoc As Object, draftDoc As Object, logger As AppLogger, data As DrawingMetadataInput)
        If data Is Nothing Then Return

        Dim value As String = String.Empty
        Dim psmMm As Double = 0
        If modelDoc IsNot Nothing Then
            value = FirstNonEmpty(
                GetDocumentProperty(modelDoc, "Custom", {"Espesor", "Espesor del material"}),
                GetDocumentProperty(modelDoc, "MechanicalModeling", {"Sheet Metal Gauge", "Thickness"}))
            If String.IsNullOrWhiteSpace(value) Then
                psmMm = TryGetSheetMetalThicknessMm(modelDoc, logger)
                If psmMm > 0 Then value = FormatNumberEs(psmMm, 2)
            End If
        End If

        If Not String.IsNullOrWhiteSpace(value) Then
            data.Espesor = NormalizeThicknessDisplay(value)
            data.EspesorSource = If(psmMm > 0, "PSM (chapa)", "Modelo")
            If logger IsNot Nothing Then logger.Log("[METADATA][ESPESOR][FOUND_MODEL] " & data.Espesor)
            Return
        End If

        If draftDoc IsNot Nothing Then
            Dim fromDraft As String = TryInferThicknessFromDraftDimensions(draftDoc, logger)
            If Not String.IsNullOrWhiteSpace(fromDraft) Then
                data.Espesor = fromDraft
                data.EspesorSource = "DFT"
                If logger IsNot Nothing Then logger.Log("[METADATA][ESPESOR][FOUND_DRAFT] " & fromDraft)
                Return
            End If
        End If

        data.Espesor = String.Empty
        data.EspesorSource = "vacío"
        If logger IsNot Nothing Then logger.Log("[METADATA][ESPESOR][MISSING]")
    End Sub

    Private Shared Sub TryDetectPeso(doc As Object, logger As AppLogger, data As DrawingMetadataInput)
        If doc Is Nothing OrElse data Is Nothing Then Return

        Dim fromGeometry As String = GetPesoModelo(doc, logger)
        If Not String.IsNullOrWhiteSpace(fromGeometry) Then
            data.Peso = fromGeometry
            data.PesoSource = "Model.MassProperties"
            Return
        End If

        Dim customPeso As String = GetDocumentProperty(doc, "Custom", {"Peso", "Weight", "Mass"})
        If Not String.IsNullOrWhiteSpace(customPeso) Then
            data.Peso = FormatWeightForUi(customPeso)
            data.PesoSource = "Custom.Peso"
            If logger IsNot Nothing Then logger.Log("[METADATA][PESO][FOUND] " & data.Peso)
            Return
        End If

        data.Peso = String.Empty
        data.PesoSource = "vacío"
        If logger IsNot Nothing Then logger.Log("[METADATA][PESO][MISSING]")
    End Sub

    Private Shared Function GetPesoModelo(doc As Object, logger As AppLogger) As String
        If doc Is Nothing Then Return String.Empty

        Dim model As Model = Nothing
        Dim partDocument As PartDocument = TryCast(doc, PartDocument)
        If partDocument IsNot Nothing AndAlso partDocument.Models IsNot Nothing AndAlso partDocument.Models.Count >= 1 Then
            model = partDocument.Models.Item(1)
        Else
            Dim sheetMetalDocument As SheetMetalDocument = TryCast(doc, SheetMetalDocument)
            If sheetMetalDocument IsNot Nothing AndAlso sheetMetalDocument.Models IsNot Nothing AndAlso sheetMetalDocument.Models.Count >= 1 Then
                model = sheetMetalDocument.Models.Item(1)
            End If
        End If

        If model Is Nothing Then
            If logger IsNot Nothing Then logger.Log("[METADATA][PESO][MISSING] Sin modelo PAR/PSM.")
            Return String.Empty
        End If

        Dim massKg As Double = 0
        If Not TryGetMassKgFromModel(model, logger, massKg) OrElse massKg <= 0 OrElse Double.IsNaN(massKg) OrElse Double.IsInfinity(massKg) Then
            If logger IsNot Nothing Then logger.Log("[METADATA][PESO][MISSING] Masa no disponible desde geometria.")
            Return String.Empty
        End If

        If logger IsNot Nothing Then
            logger.Log("[METADATA][PESO][FOUND] value=" & massKg.ToString(CultureInfo.InvariantCulture) & " source=Model.MassProperties")
        End If
        Return FormatPesoKgEs(massKg)
    End Function

    Private Shared Function TryGetMassKgFromModel(model As Model, logger As AppLogger, ByRef massKg As Double) As Boolean
        massKg = 0
        If model Is Nothing Then Return False

        Try
            Dim massProperties As Object = Nothing
            Try : massProperties = CallByName(model, "MassProperties", CallType.Get) : Catch : End Try
            If massProperties IsNot Nothing Then
                Try : CallByName(massProperties, "Calculate", CallType.Method) : Catch : End Try
                Try
                    massKg = Convert.ToDouble(CallByName(massProperties, "Mass", CallType.Get), CultureInfo.InvariantCulture)
                    If massKg > 0 Then Return True
                Catch
                End Try
            End If
        Catch ex As Exception
            If logger IsNot Nothing Then logger.Warn("[METADATA][PESO][WARN] MassProperties: " & ex.Message)
        End Try

        Dim status As Integer
        Dim density As Double
        Dim accuracy As Double
        Dim volume As Double
        Dim area As Double
        Dim mass As Double
        Dim accuracyOut As Double
        Dim centerOfGravity As Double() = New Double(2) {}
        Dim centerOfVolume As Double() = New Double(2) {}
        Dim globalMoments As Double() = New Double(5) {}
        Dim principalMoments As Double() = New Double(2) {}
        Dim principalAxes As Double() = New Double(8) {}
        Dim radiiOfGyration As Double() = New Double(2) {}

        Try
            model.GetPhysicalProperties(status, density, accuracy, volume, area, mass, centerOfGravity, centerOfVolume, globalMoments, principalMoments, principalAxes, radiiOfGyration, accuracyOut)
            If mass > 0 AndAlso status = 1 Then
                massKg = mass
                Return True
            End If
        Catch ex As Exception
            If logger IsNot Nothing Then logger.Warn("[METADATA][PESO][WARN] GetPhysicalProperties: " & ex.Message)
        End Try

        Try
            Dim densityUse As Double = density
            If densityUse < 0 Then densityUse = 0
            mass = 0 : volume = 0 : area = 0 : accuracyOut = 0 : status = 0
            model.ComputePhysicalProperties(densityUse, PhysPropAccuracy, volume, area, mass, centerOfGravity, centerOfVolume, globalMoments, principalMoments, principalAxes, radiiOfGyration, accuracyOut, status)
            If mass > 0 Then
                massKg = mass
                Return True
            End If

            If densityUse <= 0 Then
                mass = 0 : volume = 0 : area = 0 : accuracyOut = 0 : status = 0
                model.ComputePhysicalProperties(7850.0R, PhysPropAccuracy, volume, area, mass, centerOfGravity, centerOfVolume, globalMoments, principalMoments, principalAxes, radiiOfGyration, accuracyOut, status)
                If mass > 0 Then
                    massKg = mass
                    Return True
                End If
            End If
        Catch ex As Exception
            If logger IsNot Nothing Then logger.Warn("[METADATA][PESO][WARN] ComputePhysicalProperties: " & ex.Message)
        End Try

        Return False
    End Function

    Public Shared Function TryComputeLhdFromModelDoc(modelDoc As Object, logger As AppLogger, ByRef L As String, ByRef H As String, ByRef D As String) As Boolean
        L = String.Empty
        H = String.Empty
        D = String.Empty
        If modelDoc Is Nothing Then Return False

        Try
            Dim models As Models = Nothing
            Dim partDocument As PartDocument = TryCast(modelDoc, PartDocument)
            If partDocument IsNot Nothing Then
                models = partDocument.Models
            Else
                Dim sheetMetalDocument As SheetMetalDocument = TryCast(modelDoc, SheetMetalDocument)
                If sheetMetalDocument IsNot Nothing Then models = sheetMetalDocument.Models
            End If

            If models Is Nothing OrElse models.Count < 1 Then Return False
            Dim firstModel As Model = models.Item(1)
            If firstModel Is Nothing Then Return False

            Dim body As Object = Nothing
            Try : body = CallByName(firstModel, "Body", CallType.Get) : Catch : End Try
            If body Is Nothing Then Return False

            Dim minPt As Double() = New Double(2) {}
            Dim maxPt As Double() = New Double(2) {}
            CallByName(body, "GetRange", CallType.Method, minPt, maxPt)

            Dim dx As Double = Math.Abs(maxPt(0) - minPt(0)) * 1000.0R
            Dim dy As Double = Math.Abs(maxPt(1) - minPt(1)) * 1000.0R
            Dim dz As Double = Math.Abs(maxPt(2) - minPt(2)) * 1000.0R
            If dx < 0.01 AndAlso dy < 0.01 AndAlso dz < 0.01 Then Return False

            Dim dims As New List(Of Double) From {dx, dy, dz}
            dims = dims.OrderByDescending(Function(x) x).ToList()
            AssignLhd(dims, L, H, D)
            If logger IsNot Nothing Then
                logger.Log("[METADATA][LHD][FROM_BODY_GETRANGE] L=" & L & " H=" & H & " D=" & D)
            End If
            Return True
        Catch ex As Exception
            If logger IsNot Nothing Then logger.Warn("[METADATA][LHD][MODEL][WARN] " & ex.Message)
            Return False
        End Try
    End Function

    Public Shared Function TryComputeLhdFromDraft(draftDoc As Object, logger As AppLogger, ByRef L As String, ByRef H As String, ByRef D As String) As Boolean
        L = String.Empty
        H = String.Empty
        D = String.Empty
        If draftDoc Is Nothing Then Return False

        Dim values As List(Of Double) = Nothing
        If TryCollectDistinctLengthsFromDimensions(draftDoc, values) AndAlso values.Count >= 3 Then
            AssignLhd(values, L, H, D)
            If logger IsNot Nothing Then
                logger.Log("[METADATA][LHD][FROM_DIMENSIONS] L=" & L & " H=" & H & " D=" & D)
            End If
            Return True
        End If

        Return False
    End Function

    Private Shared Sub FillEmptyFieldsFromModel(target As DrawingMetadataInput, source As DrawingMetadataInput)
        If target Is Nothing OrElse source Is Nothing Then Return

        FillEmptyField(target, source, Sub(t, v) t.Cliente = v, Function(t) t.Cliente, Function(s) s.Cliente, Sub(t) t.ClienteSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Proyecto = v, Function(t) t.Proyecto, Function(s) s.Proyecto, Sub(t) t.ProyectoSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Pedido = v, Function(t) t.Pedido, Function(s) s.Pedido, Sub(t) t.PedidoSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Plano = v, Function(t) t.Plano, Function(s) s.Plano, Sub(t) t.PlanoSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Titulo = v, Function(t) t.Titulo, Function(s) s.Titulo, Sub(t) t.TituloSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Revision = v, Function(t) t.Revision, Function(s) s.Revision, Sub(t) t.RevisionSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Autor = v, Function(t) t.Autor, Function(s) s.Autor, Sub(t) t.AutorSource = "modelo enlazado")

        If (target.Fecha = Date.MinValue OrElse target.Fecha.Date = Date.Today.Date) AndAlso source.Fecha <> Date.MinValue Then
            target.Fecha = source.Fecha
            target.FechaSource = "modelo enlazado"
        End If

        FillEmptyField(target, source, Sub(t, v) t.Numero = v, Function(t) t.Numero, Function(s) s.Numero, Sub(t) t.NumeroSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Cantidad = v, Function(t) t.Cantidad, Function(s) s.Cantidad, Sub(t) t.CantidadSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.NombreArchivo = v, Function(t) t.NombreArchivo, Function(s) s.NombreArchivo, Sub(t) t.NombreArchivoSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Denominacion = v, Function(t) t.Denominacion, Function(s) s.Denominacion, Sub(t) t.DenominacionSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Material = v, Function(t) t.Material, Function(s) s.Material, Sub(t) t.MaterialSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Espesor = v, Function(t) t.Espesor, Function(s) s.Espesor, Sub(t) t.EspesorSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.Peso = v, Function(t) t.Peso, Function(s) s.Peso, Sub(t) t.PesoSource = "modelo enlazado")
        FillEmptyField(target, source, Sub(t, v) t.LargoL = v, Function(t) t.LargoL, Function(s) s.LargoL, Nothing)
        FillEmptyField(target, source, Sub(t, v) t.AltoH = v, Function(t) t.AltoH, Function(s) s.AltoH, Nothing)
        FillEmptyField(target, source, Sub(t, v) t.DatoD = v, Function(t) t.DatoD, Function(s) s.DatoD, Nothing)

        If target.LHDSource = "vacío" AndAlso (Not String.IsNullOrWhiteSpace(target.LargoL) OrElse Not String.IsNullOrWhiteSpace(target.AltoH) OrElse Not String.IsNullOrWhiteSpace(target.DatoD)) Then
            target.LHDSource = If(String.IsNullOrWhiteSpace(source.LHDSource), "modelo enlazado", source.LHDSource)
        End If
    End Sub

    Private Shared Sub FillEmptyField(target As DrawingMetadataInput,
                                      source As DrawingMetadataInput,
                                      assignValue As Action(Of DrawingMetadataInput, String),
                                      readTarget As Func(Of DrawingMetadataInput, String),
                                      readSource As Func(Of DrawingMetadataInput, String),
                                      assignSource As Action(Of DrawingMetadataInput))
        If Not String.IsNullOrWhiteSpace(readTarget(target)) Then Return
        Dim sourceValue As String = readSource(source)
        If String.IsNullOrWhiteSpace(sourceValue) Then Return
        assignValue(target, sourceValue)
        If assignSource IsNot Nothing Then assignSource(target)
    End Sub

    Private Shared Sub ClearPartListFields(data As DrawingMetadataInput)
        data.Numero = String.Empty
        data.Cantidad = String.Empty
        data.NombreArchivo = String.Empty
        data.Denominacion = String.Empty
        data.Material = String.Empty
        data.Espesor = String.Empty
        data.LargoL = String.Empty
        data.AltoH = String.Empty
        data.DatoD = String.Empty
        data.Peso = String.Empty
        data.NumeroSource = "vacío"
        data.CantidadSource = "vacío"
        data.NombreArchivoSource = "vacío"
        data.DenominacionSource = "vacío"
        data.MaterialSource = "vacío"
        data.EspesorSource = "vacío"
        data.LHDSource = "vacío"
        data.PesoSource = "vacío"
    End Sub

    Private Shared Function GetDocumentProperty(doc As Object, setName As String, propNames As IEnumerable(Of String)) As String
        If doc Is Nothing OrElse propNames Is Nothing Then Return String.Empty

        Dim propSet As Object = TryGetPropertySet(doc, setName)
        If propSet Is Nothing Then Return String.Empty

        For Each propName In propNames
            Dim value As String = TryReadPropertyValue(propSet, propName)
            If Not String.IsNullOrWhiteSpace(value) Then Return value.Trim()
        Next

        Return String.Empty
    End Function

    Private Shared Function TryGetPropertySet(doc As Object, setName As String) As Object
        If doc Is Nothing OrElse String.IsNullOrWhiteSpace(setName) Then Return Nothing

        Try
            Dim propertySets As Object = CallByName(doc, "Properties", CallType.Get)
            If propertySets Is Nothing Then Return Nothing

            Try
                Return CallByName(propertySets, "Item", CallType.Get, setName)
            Catch
                Return CallByName(propertySets, "Item", CallType.Method, setName)
            End Try
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function TryReadPropertyValue(propSet As Object, propName As String) As String
        If propSet Is Nothing OrElse String.IsNullOrWhiteSpace(propName) Then Return String.Empty

        Try
            Dim prop As Object = Nothing
            Try
                prop = CallByName(propSet, "Item", CallType.Get, propName)
            Catch
                prop = CallByName(propSet, "Item", CallType.Method, propName)
            End Try

            If prop Is Nothing Then Return String.Empty
            Dim value As Object = CallByName(prop, "Value", CallType.Get)
            Return If(value, String.Empty).ToString()
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Sub SetStandardAndCustomProperty(doc As Object,
                                                    standardSetName As String,
                                                    standardPropertyName As String,
                                                    value As String,
                                                    customSetName As String,
                                                    customPropertyNames As IEnumerable(Of String),
                                                    logger As AppLogger)
        If String.IsNullOrWhiteSpace(value) Then Return
        TrySetProperty(doc, standardSetName, standardPropertyName, value, logger)
        SetCustomPropertyAliases(doc, customPropertyNames, value, logger)
    End Sub

    Private Shared Sub SetCustomPropertyAliases(doc As Object,
                                                propertyNames As IEnumerable(Of String),
                                                value As String,
                                                logger As AppLogger)
        If propertyNames Is Nothing OrElse String.IsNullOrWhiteSpace(value) Then Return

        For Each propertyName In propertyNames
            TrySetProperty(doc, "Custom", propertyName, value, logger)
        Next
    End Sub

    Private Shared Function TrySetProperty(doc As Object,
                                           setName As String,
                                           propertyName As String,
                                           value As String,
                                           logger As AppLogger) As Boolean
        If doc Is Nothing OrElse String.IsNullOrWhiteSpace(setName) OrElse String.IsNullOrWhiteSpace(propertyName) Then Return False

        Try
            Dim propSet As Object = TryGetPropertySet(doc, setName)
            If propSet Is Nothing Then Return False

            Try
                Dim prop As Object = Nothing
                Try
                    prop = CallByName(propSet, "Item", CallType.Get, propertyName)
                Catch
                    prop = CallByName(propSet, "Item", CallType.Method, propertyName)
                End Try

                If prop IsNot Nothing Then
                    CallByName(prop, "Value", CallType.Let, value)
                    Return True
                End If
            Catch
            End Try

            Try
                CallByName(propSet, "Add", CallType.Method, value, propertyName)
                Return True
            Catch exAdd As Exception
                If logger IsNot Nothing Then logger.Warn("[METADATA][PROP][WARN] " & setName & "." & propertyName & " -> " & exAdd.Message)
            End Try
        Catch ex As Exception
            If logger IsNot Nothing Then logger.Warn("[METADATA][PROP][WARN] " & setName & "." & propertyName & " -> " & ex.Message)
        End Try

        Return False
    End Function

    Private Shared Function TryGetPrimaryLinkedModelFullPath(draftDoc As Object) As String
        If draftDoc Is Nothing Then Return String.Empty

        Try
            Dim modelLinks As Object = CallByName(draftDoc, "ModelLinks", CallType.Get)
            If modelLinks Is Nothing Then Return String.Empty

            Dim count As Integer = SafeInt(CallByName(modelLinks, "Count", CallType.Get))
            For index As Integer = 1 To count
                Dim modelLink As Object = Nothing
                Try
                    modelLink = CallByName(modelLinks, "Item", CallType.Get, index)
                Catch
                    modelLink = CallByName(modelLinks, "Item", CallType.Method, index)
                End Try
                If modelLink Is Nothing Then Continue For

                Dim candidates As String() = {
                    TryReadStringMember(modelLink, "FileName"),
                    TryReadStringMember(modelLink, "FullName")
                }

                For Each candidate In candidates
                    If String.IsNullOrWhiteSpace(candidate) Then Continue For
                    Dim ext As String = Path.GetExtension(candidate).ToLowerInvariant()
                    If ext = ".par" OrElse ext = ".psm" OrElse ext = ".asm" Then Return candidate
                Next
            Next
        Catch
        End Try

        Return String.Empty
    End Function

    Private Shared Function TryReadStringMember(target As Object, memberName As String) As String
        If target Is Nothing OrElse String.IsNullOrWhiteSpace(memberName) Then Return String.Empty
        Try
            Return Convert.ToString(CallByName(target, memberName, CallType.Get))
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Sub TrySaveDocument(doc As Object, logger As AppLogger)
        If doc Is Nothing Then Return
        Try
            CallByName(doc, "Save", CallType.Method)
            logger.Log("[METADATA][SAVE][OK]")
        Catch ex As Exception
            logger.Warn("[METADATA][SAVE][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Sub TryActivateDocument(doc As Object, logger As AppLogger)
        If doc Is Nothing Then Return
        Try
            CallByName(doc, "Activate", CallType.Method)
            If logger IsNot Nothing Then logger.Log("[METADATA][ACTIVATE][OK]")
        Catch ex As Exception
            If logger IsNot Nothing Then logger.Warn("[METADATA][ACTIVATE][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Sub TryCloseDocument(doc As Object, saveChanges As Boolean, logger As AppLogger)
        If doc Is Nothing Then Return
        Try
            CallByName(doc, "Close", CallType.Method, saveChanges)
        Catch ex As Exception
            If logger IsNot Nothing Then logger.Warn("[METADATA][CLOSE][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Function FirstNonEmpty(ParamArray values() As String) As String
        If values Is Nothing Then Return String.Empty
        For Each value In values
            If Not String.IsNullOrWhiteSpace(value) Then Return value.Trim()
        Next
        Return String.Empty
    End Function

    Private Shared Function SafeInt(value As Object) As Integer
        Try
            Return Convert.ToInt32(value, CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function GetItem(collection As Object, index As Integer) As Object
        If collection Is Nothing Then Return Nothing
        Try
            Return CallByName(collection, "Item", CallType.Get, index)
        Catch
            Try
                Return CallByName(collection, "Item", CallType.Method, index)
            Catch
                Return Nothing
            End Try
        End Try
    End Function

    Private Shared Function TryInferThicknessFromDraftDimensions(draftDoc As Object, logger As AppLogger) As String
        If draftDoc Is Nothing Then Return String.Empty
        Try
            Dim sections As Object = Nothing
            Try : sections = CallByName(draftDoc, "Sections", CallType.Get) : Catch : End Try
            If sections Is Nothing Then Return String.Empty

            Dim smallMm As New List(Of Double)()
            Dim sectionCount As Integer = SafeInt(CallByName(sections, "Count", CallType.Get))
            For sectionIndex As Integer = 1 To sectionCount
                Dim section As Object = GetItem(sections, sectionIndex)
                If section Is Nothing Then Continue For
                Dim sheets As Object = Nothing
                Try : sheets = CallByName(section, "Sheets", CallType.Get) : Catch : End Try
                If sheets Is Nothing Then Continue For
                Dim sheetCount As Integer = SafeInt(CallByName(sheets, "Count", CallType.Get))
                For sheetIndex As Integer = 1 To sheetCount
                    CollectSmallLinearDimensionsMm(GetItem(sheets, sheetIndex), smallMm)
                Next
            Next

            If smallMm.Count = 0 Then Return String.Empty
            Dim pick As Double = smallMm.Where(Function(x) x > 0.2 AndAlso x <= 30).OrderBy(Function(x) x).FirstOrDefault()
            If pick <= 0 Then Return String.Empty
            Dim formatted As String = FormatNumberEs(pick, 2)
            If logger IsNot Nothing Then logger.Log("[METADATA][ESPESOR][DRAFT_SMALL_DIM] mm=" & formatted)
            Return formatted
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Sub CollectSmallLinearDimensionsMm(sheet As Object, sink As List(Of Double))
        If sheet Is Nothing OrElse sink Is Nothing Then Return
        Dim dimensions As Object = Nothing
        Try : dimensions = CallByName(sheet, "Dimensions", CallType.Get) : Catch : End Try
        If dimensions Is Nothing Then Return

        Dim count As Integer = SafeInt(CallByName(dimensions, "Count", CallType.Get))
        For index As Integer = 1 To count
            Dim dimension As Object = GetItem(dimensions, index)
            If dimension Is Nothing OrElse IsRadialDimension(dimension) Then Continue For
            Dim mm As Double = ReadDimensionValueMm(dimension)
            If mm > 0 Then sink.Add(mm)
        Next
    End Sub

    Private Shared Function IsRadialDimension(dimension As Object) As Boolean
        If dimension Is Nothing Then Return False
        Try
            Dim dimensionType As String = Convert.ToString(CallByName(dimension, "DimensionType", CallType.Get), CultureInfo.InvariantCulture).ToUpperInvariant()
            If dimensionType.Contains("RADIUS") OrElse dimensionType.Contains("DIAMETER") OrElse dimensionType.Contains("RADIAL") Then Return True
        Catch
        End Try
        Return False
    End Function

    Private Shared Function ReadDimensionValueMm(dimension As Object) As Double
        If dimension Is Nothing Then Return 0
        Try
            Dim value As Double = Convert.ToDouble(CallByName(dimension, "Value", CallType.Get), CultureInfo.InvariantCulture)
            If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return 0
            Return value * 1000.0R
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function TryCollectDistinctLengthsFromDimensions(draftDoc As Object, ByRef mmValues As List(Of Double)) As Boolean
        mmValues = New List(Of Double)()
        Try
            Dim sections As Object = Nothing
            Try : sections = CallByName(draftDoc, "Sections", CallType.Get) : Catch : End Try
            If sections Is Nothing Then Return False

            Dim sectionCount As Integer = SafeInt(CallByName(sections, "Count", CallType.Get))
            For sectionIndex As Integer = 1 To sectionCount
                Dim section As Object = GetItem(sections, sectionIndex)
                If section Is Nothing Then Continue For
                Dim sheets As Object = Nothing
                Try : sheets = CallByName(section, "Sheets", CallType.Get) : Catch : End Try
                If sheets Is Nothing Then Continue For
                Dim sheetCount As Integer = SafeInt(CallByName(sheets, "Count", CallType.Get))
                For sheetIndex As Integer = 1 To sheetCount
                    Dim sheet As Object = GetItem(sheets, sheetIndex)
                    If sheet Is Nothing Then Continue For
                    Dim dimensions As Object = Nothing
                    Try : dimensions = CallByName(sheet, "Dimensions", CallType.Get) : Catch : End Try
                    If dimensions Is Nothing Then Continue For
                    Dim dimensionCount As Integer = SafeInt(CallByName(dimensions, "Count", CallType.Get))
                    For dimensionIndex As Integer = 1 To dimensionCount
                        Dim dimension As Object = GetItem(dimensions, dimensionIndex)
                        If dimension Is Nothing OrElse IsRadialDimension(dimension) Then Continue For
                        Dim mm As Double = ReadDimensionValueMm(dimension)
                        If mm > 0.05 Then mmValues.Add(mm)
                    Next
                Next
            Next
        Catch
        End Try

        mmValues = DeduplicateMm(mmValues, TolMm)
        mmValues = mmValues.OrderByDescending(Function(x) x).ToList()
        Return mmValues.Count >= 3
    End Function

    Private Shared Sub AssignLhd(sortedDesc As List(Of Double), ByRef L As String, ByRef H As String, ByRef D As String)
        If sortedDesc Is Nothing OrElse sortedDesc.Count < 3 Then
            L = String.Empty
            H = String.Empty
            D = String.Empty
            Return
        End If

        L = FormatIntMm(sortedDesc(0))
        H = FormatIntMm(sortedDesc(1))
        D = FormatIntMm(sortedDesc(2))
    End Sub

    Private Shared Function DeduplicateMm(values As IEnumerable(Of Double), tolerance As Double) As List(Of Double)
        Dim sorted = values.OrderByDescending(Function(x) x).ToList()
        Dim output As New List(Of Double)()
        For Each value In sorted
            Dim isDuplicate As Boolean = False
            For Each existing In output
                If Math.Abs(existing - value) <= tolerance Then
                    isDuplicate = True
                    Exit For
                End If
            Next
            If Not isDuplicate Then output.Add(value)
        Next
        Return output
    End Function

    Private Shared Function FormatIntMm(value As Double) As String
        Return CInt(Math.Round(value)).ToString(CultureInfo.InvariantCulture)
    End Function

    Private Shared Function FormatNumberEs(value As Double, decimals As Integer) As String
        Return value.ToString("F" & decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.GetCultureInfo("es-ES"))
    End Function

    Private Shared Function FormatPesoKgEs(massKg As Double) As String
        Return FormatNumberEs(massKg, 3) & " kg"
    End Function

    Private Shared Function FormatWeightForUi(weightText As String) As String
        If String.IsNullOrWhiteSpace(weightText) Then Return String.Empty
        Dim trimmed As String = weightText.Trim()
        If trimmed.EndsWith("kg", StringComparison.OrdinalIgnoreCase) Then Return trimmed
        Dim parsed As Double
        If Double.TryParse(trimmed.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, parsed) Then
            Return FormatPesoKgEs(parsed)
        End If
        Return trimmed
    End Function

    Private Shared Function NormalizeThicknessDisplay(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return String.Empty
        Dim trimmed As String = value.Trim()
        If trimmed.EndsWith("mm", StringComparison.OrdinalIgnoreCase) Then Return trimmed
        Dim parsed As Double
        If Double.TryParse(trimmed.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, parsed) Then
            Return FormatNumberEs(parsed, 2)
        End If
        Return trimmed
    End Function

    Private Class ViewTotalScanInfo
        Public Property ViewName As String
        Public Property Area As Double
        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double
        Public Property MaxHorizMm As Double
        Public Property MaxVertMm As Double
    End Class

    Private Shared Function ScanDrawingViewTotals(draftDoc As Object) As List(Of ViewTotalScanInfo)
        Dim views As New List(Of ViewTotalScanInfo)()
        If draftDoc Is Nothing Then Return views

        Try
            Dim sections As Object = Nothing
            Try : sections = CallByName(draftDoc, "Sections", CallType.Get) : Catch : End Try
            If sections Is Nothing Then Return views

            Dim sectionCount As Integer = SafeInt(CallByName(sections, "Count", CallType.Get))
            For sectionIndex As Integer = 1 To sectionCount
                Dim section As Object = GetItem(sections, sectionIndex)
                If section Is Nothing Then Continue For
                Dim sheets As Object = Nothing
                Try : sheets = CallByName(section, "Sheets", CallType.Get) : Catch : End Try
                If sheets Is Nothing Then Continue For

                Dim sheetCount As Integer = SafeInt(CallByName(sheets, "Count", CallType.Get))
                For sheetIndex As Integer = 1 To sheetCount
                    Dim sheet As Object = GetItem(sheets, sheetIndex)
                    If sheet Is Nothing Then Continue For

                    Dim drawingViews As Object = Nothing
                    Try : drawingViews = CallByName(sheet, "DrawingViews", CallType.Get) : Catch : End Try
                    If drawingViews IsNot Nothing Then
                        Dim viewCount As Integer = SafeInt(CallByName(drawingViews, "Count", CallType.Get))
                        For viewIndex As Integer = 1 To viewCount
                            Dim viewObj As Object = GetItem(drawingViews, viewIndex)
                            If viewObj Is Nothing Then Continue For
                            Dim minX As Double, minY As Double, maxX As Double, maxY As Double
                            If Not TryReadObjectRange(viewObj, minX, minY, maxX, maxY) Then Continue For
                            Dim area = Math.Max(0R, maxX - minX) * Math.Max(0R, maxY - minY)
                            If area <= 0 Then Continue For
                            views.Add(New ViewTotalScanInfo With {
                                .ViewName = SafeGetObjectName(viewObj),
                                .Area = area,
                                .MinX = minX,
                                .MinY = minY,
                                .MaxX = maxX,
                                .MaxY = maxY,
                                .MaxHorizMm = 0,
                                .MaxVertMm = 0
                            })
                        Next
                    End If

                    AssignDimensionsToViewTotals(sheet, views)
                Next
            Next
        Catch
        End Try

        Return views.Where(Function(v) v IsNot Nothing AndAlso v.Area > 0).ToList()
    End Function

    Private Shared Sub AssignDimensionsToViewTotals(sheet As Object, views As IList(Of ViewTotalScanInfo))
        If sheet Is Nothing OrElse views Is Nothing OrElse views.Count = 0 Then Return

        Dim dimensions As Object = Nothing
        Try : dimensions = CallByName(sheet, "Dimensions", CallType.Get) : Catch : End Try
        If dimensions Is Nothing Then Return

        Dim count As Integer = SafeInt(CallByName(dimensions, "Count", CallType.Get))
        For index As Integer = 1 To count
            Dim dimension As Object = GetItem(dimensions, index)
            If dimension Is Nothing OrElse IsRadialDimension(dimension) Then Continue For

            Dim mm As Double = ReadDimensionValueMm(dimension)
            If mm < 20R Then Continue For

            Dim minX As Double, minY As Double, maxX As Double, maxY As Double
            If Not TryReadObjectRange(dimension, minX, minY, maxX, maxY) Then Continue For

            Dim centerX = (minX + maxX) * 0.5R
            Dim centerY = (minY + maxY) * 0.5R
            Dim targetView As ViewTotalScanInfo = Nothing
            For Each view In views.OrderByDescending(Function(v) v.Area)
                If centerX >= view.MinX - 0.002R AndAlso centerX <= view.MaxX + 0.002R AndAlso
                   centerY >= view.MinY - 0.002R AndAlso centerY <= view.MaxY + 0.002R Then
                    targetView = view
                    Exit For
                End If
            Next
            If targetView Is Nothing Then
                targetView = views.OrderByDescending(Function(v) v.Area).FirstOrDefault()
            End If
            If targetView Is Nothing Then Continue For

            Dim orientation = ClassifyDimensionOrientation(minX, minY, maxX, maxY)
            If orientation = "H" AndAlso mm > targetView.MaxHorizMm Then
                targetView.MaxHorizMm = mm
            ElseIf orientation = "V" AndAlso mm > targetView.MaxVertMm Then
                targetView.MaxVertMm = mm
            ElseIf orientation = "?" Then
                If mm > targetView.MaxHorizMm Then targetView.MaxHorizMm = mm
                If mm > targetView.MaxVertMm Then targetView.MaxVertMm = mm
            End If
        Next
    End Sub

    Private Shared Function ClassifyDimensionOrientation(minX As Double,
                                                         minY As Double,
                                                         maxX As Double,
                                                         maxY As Double) As String
        Dim dx = Math.Abs(maxX - minX)
        Dim dy = Math.Abs(maxY - minY)
        If dx > dy * 1.35R Then Return "H"
        If dy > dx * 1.35R Then Return "V"
        Return "?"
    End Function

    Private Shared Function TryReadObjectRange(obj As Object,
                                               ByRef minX As Double,
                                               ByRef minY As Double,
                                               ByRef maxX As Double,
                                               ByRef maxY As Double) As Boolean
        minX = 0 : minY = 0 : maxX = 0 : maxY = 0
        If obj Is Nothing Then Return False
        Try
            Dim rangeObj = CallByName(obj, "Range", CallType.Get)
            If rangeObj Is Nothing Then Return False
            minX = Convert.ToDouble(CallByName(rangeObj, "MinX", CallType.Get), CultureInfo.InvariantCulture)
            minY = Convert.ToDouble(CallByName(rangeObj, "MinY", CallType.Get), CultureInfo.InvariantCulture)
            maxX = Convert.ToDouble(CallByName(rangeObj, "MaxX", CallType.Get), CultureInfo.InvariantCulture)
            maxY = Convert.ToDouble(CallByName(rangeObj, "MaxY", CallType.Get), CultureInfo.InvariantCulture)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Shared Function SafeGetObjectName(obj As Object) As String
        If obj Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(CallByName(obj, "Name", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function TryGetSheetMetalThicknessMm(modelDoc As Object, logger As AppLogger) As Double
        If modelDoc Is Nothing Then Return 0
        Dim sheetMetalDocument As SheetMetalDocument = TryCast(modelDoc, SheetMetalDocument)
        If sheetMetalDocument Is Nothing Then Return 0

        Try
            If sheetMetalDocument.Models IsNot Nothing AndAlso sheetMetalDocument.Models.Count >= 1 Then
                Dim model As Model = sheetMetalDocument.Models.Item(1)
                If model IsNot Nothing Then
                    For Each propertyName In New String() {"MaterialThickness", "SheetMetalThickness", "Thickness"}
                        Try
                            Dim valueMeters = Convert.ToDouble(CallByName(model, propertyName, CallType.Get), CultureInfo.InvariantCulture)
                            If valueMeters > 0 Then
                                Dim mm = valueMeters * 1000.0R
                                logger?.Log("[METADATA][ESPESOR][PSM] prop=" & propertyName & " mm=" & mm.ToString(CultureInfo.InvariantCulture))
                                Return mm
                            End If
                        Catch
                        End Try
                    Next
                End If
            End If
        Catch ex As Exception
            logger?.Warn("[METADATA][ESPESOR][PSM][WARN] " & ex.Message)
        End Try

        Return 0
    End Function

    Private Shared Function TryFindOpenDocumentByPath(anchorDoc As Object, fullPath As String) As Object
        If anchorDoc Is Nothing OrElse String.IsNullOrWhiteSpace(fullPath) Then Return Nothing
        Try
            Dim app = CallByName(anchorDoc, "Application", CallType.Get)
            Dim docs = CallByName(app, "Documents", CallType.Get)
            If docs Is Nothing Then Return Nothing
            Dim count As Integer = SafeInt(CallByName(docs, "Count", CallType.Get))
            Dim target = Path.GetFullPath(fullPath)
            For i As Integer = 1 To count
                Dim doc = GetItem(docs, i)
                If doc Is Nothing Then Continue For
                Dim docPath As String = String.Empty
                Try : docPath = Convert.ToString(CallByName(doc, "FullName", CallType.Get), CultureInfo.InvariantCulture) : Catch : End Try
                If String.IsNullOrWhiteSpace(docPath) Then Continue For
                If String.Equals(Path.GetFullPath(docPath), target, StringComparison.OrdinalIgnoreCase) Then Return doc
            Next
        Catch
        End Try
        Return Nothing
    End Function

    Private Shared Sub TryUpdatePartsLists(draftDoc As Object, logger As AppLogger)
        If draftDoc Is Nothing Then Return
        Try
            Dim partsLists As Object = Nothing
            For Each propertyName In New String() {"PartsLists", "PartsListTables"}
                Try
                    partsLists = CallByName(draftDoc, propertyName, CallType.Get)
                    If partsLists IsNot Nothing Then Exit For
                Catch
                End Try
            Next
            If partsLists Is Nothing Then Return

            Dim count As Integer = SafeInt(CallByName(partsLists, "Count", CallType.Get))
            For i As Integer = 1 To count
                Dim partList = GetItem(partsLists, i)
                If partList Is Nothing Then Continue For
                Try
                    CallByName(partList, "Update", CallType.Method)
                    logger?.Log("[METADATA][PARTLIST][UPDATE][OK] idx=" & i.ToString(CultureInfo.InvariantCulture))
                Catch ex As Exception
                    logger?.Warn("[METADATA][PARTLIST][UPDATE][WARN] " & ex.Message)
                End Try
            Next
        Catch ex As Exception
            logger?.Warn("[METADATA][PARTLIST][UPDATE][FAIL] " & ex.Message)
        End Try
    End Sub
End Class
