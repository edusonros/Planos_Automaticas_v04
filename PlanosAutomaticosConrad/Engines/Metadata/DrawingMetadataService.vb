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

    Private Class MetadataDocumentContext
        Public Property DraftDoc As Object
        Public Property ModelDoc As Object
        Public Property LinkedModelPath As String = String.Empty
    End Class

    Private Sub New()
    End Sub

    Private Shared Function OpenDraftAndLinkedModel(session As SolidEdgeSession,
                                                   dftPath As String,
                                                   fallbackModelPath As String,
                                                   logger As AppLogger) As MetadataDocumentContext
        Dim context As New MetadataDocumentContext()
        If session Is Nothing OrElse session.ApplicationObject Is Nothing Then Return context
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return context

        context.DraftDoc = CallByName(CallByName(session.ApplicationObject, "Documents", CallType.Get), "Open", CallType.Method, dftPath)
        logger?.Log("[METADATA][DFT_OPEN][OK] " & dftPath)

        context.LinkedModelPath = ResolveLinkedModelPath(context.DraftDoc, dftPath, fallbackModelPath, logger)
        context.ModelDoc = TryOpenModelDocument(context.DraftDoc, context.LinkedModelPath, session.ApplicationObject, logger)
        Return context
    End Function

    Private Shared Function ResolveLinkedModelPath(draftDoc As Object,
                                                  dftPath As String,
                                                  fallbackModelPath As String,
                                                  logger As AppLogger) As String
        If Not String.IsNullOrWhiteSpace(fallbackModelPath) AndAlso File.Exists(fallbackModelPath) Then
            Dim ext As String = Path.GetExtension(fallbackModelPath).ToLowerInvariant()
            If ext = ".par" OrElse ext = ".psm" OrElse ext = ".asm" Then Return fallbackModelPath.Trim()
        End If

        Dim linkedModelPath As String = TryGetPrimaryLinkedModelFullPath(draftDoc)
        If String.IsNullOrWhiteSpace(linkedModelPath) Then linkedModelPath = TryInferModelPathBesideDft(dftPath)
        If String.IsNullOrWhiteSpace(linkedModelPath) Then linkedModelPath = fallbackModelPath
        If Not String.IsNullOrWhiteSpace(linkedModelPath) Then linkedModelPath = linkedModelPath.Trim()
        If Not String.IsNullOrWhiteSpace(linkedModelPath) Then logger?.Log("[METADATA][MODEL][RESOLVE] " & linkedModelPath)
        Return linkedModelPath
    End Function

    Private Shared Function TryOpenModelDocument(draftDoc As Object,
                                                modelPath As String,
                                                app As Object,
                                                logger As AppLogger) As Object
        Dim modelDoc As Object = TryOpenLinkedModelDocument(draftDoc, modelPath, logger)
        If modelDoc IsNot Nothing Then Return modelDoc
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then Return Nothing

        Try
            modelDoc = CallByName(CallByName(app, "Documents", CallType.Get), "Open", CallType.Method, modelPath)
            logger?.Log("[METADATA][MODEL_OPEN][OK] " & modelPath)
            Return modelDoc
        Catch exOpenModel As Exception
            logger?.Warn("[METADATA][MODEL_OPEN][WARN] " & exOpenModel.Message)
            Return Nothing
        End Try
    End Function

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

            data.EnsurePartListRowsFromSingleFields()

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
        Dim context As MetadataDocumentContext = Nothing

        Try
            OleMessageFilter.Register()
            If Not session.Connect(showSe) Then Return False

            logger.Log("[METADATA][DFT][OPEN][TRY] " & dftPath)
            context = OpenDraftAndLinkedModel(session, dftPath, String.Empty, logger)
            If context Is Nothing OrElse context.DraftDoc Is Nothing Then Return False
            data.LinkedModelPath = context.LinkedModelPath

            PopulateCommonTitleBlockFields(context.DraftDoc, dftPath, data, logger, "DFT")
            PopulatePartListFieldsFromDocument(context.DraftDoc, dftPath, data, logger, "DFT")
            OverlayDraftPartListCustomKeys(context.DraftDoc, data, logger)
            EnrichPartListPhysicalFields(context.ModelDoc, context.DraftDoc, data, logger)

            Dim partListTable = PartsListTableReader.TryReadPartListTableFromDraft(context.DraftDoc, logger)
            PartsListTableReader.OverlayTableOnMetadata(data, partListTable, logger)

            If context.ModelDoc IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(context.LinkedModelPath) Then
                Dim modelData As New DrawingMetadataInput()
                PopulateCommonTitleBlockFields(context.ModelDoc, context.LinkedModelPath, modelData, logger, "modelo")
                PopulatePartListFieldsFromDocument(context.ModelDoc, context.LinkedModelPath, modelData, logger, "modelo")
                ApplySinglePartExplicitRules(context.LinkedModelPath, modelData, logger)
                FillEmptyFieldsFromModel(data, modelData)
            End If

            Return True
        Catch ex As Exception
            logger.Error("[METADATA][DFT][FAIL] " & ex.Message)
            Return False
        Finally
            If session.ApplicationObject IsNot Nothing Then
                SolidEdgeUiPolicy.TryEnsureSolidEdgeVisible(session.ApplicationObject)
            End If
            If context IsNot Nothing Then
                TryCloseDocument(context.ModelDoc, False, logger)
                TryCloseDocument(context.DraftDoc, False, logger)
            End If
            session.Disconnect()
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    ''' <summary>Solo espesor y material sobre documentos ya abiertos (sin LHD ni peso).</summary>
    Public Shared Sub PopulateEspesorAndMaterialOnly(modelDoc As Object,
                                                     draftDoc As Object,
                                                     modelPath As String,
                                                     data As DrawingMetadataInput,
                                                     logger As AppLogger)
        If data Is Nothing Then Return

        Dim materialDoc As Object = If(modelDoc, draftDoc)
        If materialDoc IsNot Nothing AndAlso String.IsNullOrWhiteSpace(data.Material) Then
            TryDetectMaterial(materialDoc, logger, data)
        End If

        TryDetectEspesor(modelDoc, draftDoc, logger, data)
    End Sub

    ''' <summary>Lectura rápida espesor/material reutilizando una sesión Solid Edge ya conectada.</summary>
    Public Shared Function TryReadEspesorAndMaterialQuick(session As SolidEdgeSession,
                                                          filePath As String,
                                                          logger As AppLogger,
                                                          ByRef data As DrawingMetadataInput) As Boolean
        data = New DrawingMetadataInput()
        If session Is Nothing OrElse Not session.IsConnected OrElse session.ApplicationObject Is Nothing Then Return False
        If String.IsNullOrWhiteSpace(filePath) OrElse Not File.Exists(filePath) Then Return False

        Dim doc As Object = Nothing
        Try
            logger?.Log("[METADATA][LASER][OPEN][TRY] " & filePath)
            doc = TryOpenDocumentQuiet(session.ApplicationObject, filePath)
            If doc Is Nothing Then Return False
            logger?.Log("[METADATA][LASER][OPEN][OK]")

            data.LinkedModelPath = filePath
            PopulateEspesorAndMaterialOnly(doc, Nothing, filePath, data, logger)
            Return Not String.IsNullOrWhiteSpace(data.Espesor) OrElse Not String.IsNullOrWhiteSpace(data.Material)
        Catch ex As Exception
            logger?.Warn("[METADATA][LASER][FAIL] " & ex.Message)
            Return False
        Finally
            TryCloseDocument(doc, False, logger)
            TryDoIdle(session.ApplicationObject)
        End Try
    End Function

    ''' <summary>Lectura rápida desde DFT colindante o enlazado; reutiliza sesión SE.</summary>
    Public Shared Function TryReadEspesorAndMaterialFromDraftQuick(session As SolidEdgeSession,
                                                                   dftPath As String,
                                                                   preferredModelPath As String,
                                                                   logger As AppLogger,
                                                                   ByRef data As DrawingMetadataInput) As Boolean
        data = New DrawingMetadataInput()
        If session Is Nothing OrElse Not session.IsConnected OrElse session.ApplicationObject Is Nothing Then Return False
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return False
        If Not String.Equals(Path.GetExtension(dftPath), ".dft", StringComparison.OrdinalIgnoreCase) Then Return False

        Dim draftDoc As Object = Nothing
        Dim modelDoc As Object = Nothing
        Try
            logger?.Log("[METADATA][LASER][DFT][TRY] " & dftPath)
            draftDoc = TryOpenDocumentQuiet(session.ApplicationObject, dftPath)
            If draftDoc Is Nothing Then Return False

            Dim linkedModelPath As String = TryGetPrimaryLinkedModelFullPath(draftDoc)
            If String.IsNullOrWhiteSpace(linkedModelPath) Then linkedModelPath = TryInferModelPathBesideDft(dftPath)
            If String.IsNullOrWhiteSpace(linkedModelPath) AndAlso Not String.IsNullOrWhiteSpace(preferredModelPath) Then
                linkedModelPath = preferredModelPath.Trim()
            End If
            data.LinkedModelPath = linkedModelPath

            modelDoc = TryOpenLinkedModelDocument(draftDoc, linkedModelPath, logger)
            PopulateEspesorAndMaterialOnly(modelDoc, draftDoc, linkedModelPath, data, logger)
            Return Not String.IsNullOrWhiteSpace(data.Espesor) OrElse Not String.IsNullOrWhiteSpace(data.Material)
        Catch ex As Exception
            logger?.Warn("[METADATA][LASER][DFT][FAIL] " & ex.Message)
            Return False
        Finally
            TryCloseDocument(modelDoc, False, logger)
            TryCloseDocument(draftDoc, False, logger)
            TryDoIdle(session.ApplicationObject)
        End Try
    End Function

    Private Shared Function TryOpenDocumentQuiet(app As Object, filePath As String) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(filePath) Then Return Nothing

        Dim existing = TryFindOpenDocumentInApplication(app, filePath)
        If existing IsNot Nothing Then Return existing

        Dim documents As Object = CallByName(app, "Documents", CallType.Get)
        Try
            Return CallByName(documents, "Open", CallType.Method, filePath, True, False, False)
        Catch
            Try
                Return CallByName(documents, "Open", CallType.Method, filePath)
            Catch
                Return Nothing
            End Try
        End Try
    End Function

    Private Shared Function TryFindOpenDocumentInApplication(app As Object, filePath As String) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(filePath) Then Return Nothing
        Dim fullPath As String = Path.GetFullPath(filePath)
        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            Dim count As Integer = Convert.ToInt32(CallByName(documents, "Count", CallType.Get), CultureInfo.InvariantCulture)
            For index As Integer = 1 To count
                Dim doc As Object = CallByName(documents, "Item", CallType.Method, index)
                If doc Is Nothing Then Continue For
                Dim docPath As String = Convert.ToString(CallByName(doc, "FullName", CallType.Get))
                If String.Equals(Path.GetFullPath(docPath), fullPath, StringComparison.OrdinalIgnoreCase) Then
                    Return doc
                End If
            Next
        Catch
        End Try
        Return Nothing
    End Function

    Private Shared Sub TryDoIdle(app As Object)
        If app Is Nothing Then Return
        Try
            CallByName(app, "DoIdle", CallType.Method)
        Catch
        End Try
    End Sub

    ''' <summary>Busca .par/.psm/.asm con el mismo nombre que el DFT en la misma carpeta.</summary>
    Public Shared Function TryInferModelPathBesideDft(dftPath As String) As String
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return String.Empty
        If Not String.Equals(Path.GetExtension(dftPath), ".dft", StringComparison.OrdinalIgnoreCase) Then Return String.Empty

        Dim folder As String = Path.GetDirectoryName(dftPath)
        Dim baseName As String = Path.GetFileNameWithoutExtension(dftPath)
        If String.IsNullOrWhiteSpace(folder) OrElse String.IsNullOrWhiteSpace(baseName) Then Return String.Empty

        For Each extension In New String() {".par", ".psm", ".asm"}
            Dim candidate As String = Path.Combine(folder, baseName & extension)
            If File.Exists(candidate) Then Return candidate
        Next

        Return String.Empty
    End Function

    ''' <summary>Resuelve el modelo para metadatos: preferido, colindante al DFT o enlace COM del DFT.</summary>
    Public Shared Function TryResolveModelPathForMetadata(dftPath As String,
                                                          preferredModelPath As String,
                                                          showSe As Boolean,
                                                          logger As AppLogger) As String
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            Return ResolveLinkedModelPath(Nothing, dftPath, preferredModelPath, logger)
        End If

        Dim session As New SolidEdgeSession(logger)
        Dim draftDoc As Object = Nothing
        Try
            OleMessageFilter.Register()
            If Not session.Connect(showSe) Then Return ResolveLinkedModelPath(Nothing, dftPath, preferredModelPath, logger)

            draftDoc = CallByName(CallByName(session.ApplicationObject, "Documents", CallType.Get), "Open", CallType.Method, dftPath)
            Return ResolveLinkedModelPath(draftDoc, dftPath, preferredModelPath, logger)
        Catch ex As Exception
            logger?.Warn("[METADATA][MODEL][RESOLVE][WARN] " & ex.Message)
            Return ResolveLinkedModelPath(Nothing, dftPath, preferredModelPath, logger)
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
                                                              logger As AppLogger,
                                                              Optional applyPartList As Boolean = True) As Boolean
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) OrElse metadata Is Nothing Then Return False

        Dim session As New SolidEdgeSession(logger)
        Dim context As MetadataDocumentContext = Nothing

        Try
            OleMessageFilter.Register()
            If Not session.Connect(showSe) Then Return False

            context = OpenDraftAndLinkedModel(session, dftPath, fallbackModelPath, logger)
            If context Is Nothing OrElse context.DraftDoc Is Nothing Then Return False

            metadata.LinkedModelPath = context.LinkedModelPath
            SolidEdgeMetadataPropertyHelper.NormalizeMetadataPlaceholders(metadata)
            EnrichPartListPayloadFromDraft(context.DraftDoc, metadata, logger)
            PreparePartListApplyPayload(metadata, logger)
            Dim uiEspesor As String = String.Empty
            Dim preserveUiEspesor As Boolean = metadata.EspesorIsManual
            If preserveUiEspesor AndAlso Not SolidEdgeMetadataPropertyHelper.IsMetadataPlaceholder(metadata.Espesor) Then
                uiEspesor = NormalizeThicknessDisplay(metadata.Espesor)
            End If

            If preserveUiEspesor AndAlso Not String.IsNullOrWhiteSpace(uiEspesor) Then
                metadata.Espesor = uiEspesor
                metadata.EspesorSource = "manual"
                logger.Log("[METADATA][ESPESOR][MANUAL] " & uiEspesor)
            End If
            If Not String.IsNullOrWhiteSpace(metadata.LargoL) OrElse Not String.IsNullOrWhiteSpace(metadata.AltoH) OrElse Not String.IsNullOrWhiteSpace(metadata.DatoD) Then
                logger.Log("[METADATA][APPLY][LHD] L=" & If(metadata.LargoL, "") &
                           " H=" & If(metadata.AltoH, "") &
                           " D=" & If(metadata.DatoD, "") &
                           " src=" & If(metadata.LHDSource, ""))
            End If

            ApplyTitleBlockProperties(context.DraftDoc, metadata, logger)

            If applyPartList Then
                ApplyPartListProperties(context.DraftDoc, metadata, logger)
            Else
                logger.Log("[METADATA][APPLY][PARTLIST][SKIP] Se conserva la PART LIST del DFT (solo cajetín/datos proyecto).")
            End If

            If context.ModelDoc IsNot Nothing Then
                ApplyTitleBlockProperties(context.ModelDoc, metadata, logger)
                If applyPartList Then
                    ApplyPartListProperties(context.ModelDoc, metadata, logger)
                    SolidEdgeMetadataPropertyHelper.ApplyPartListSummaryOnModel(context.ModelDoc, metadata, logger)
                End If
            End If

            If applyPartList Then
                Dim propTextWrites As Integer = 0
                If context.ModelDoc IsNot Nothing Then
                    propTextWrites = PartsListPropertyTextWriter.ApplyAllPartsListsOnDraft(context.ModelDoc, context.DraftDoc, metadata, logger)
                    TryMirrorEspesorOnMechanicalModel(context.ModelDoc, metadata.Espesor, logger)
                    TrySaveDocument(context.ModelDoc, logger)
                Else
                    propTextWrites = PartsListPropertyTextWriter.ApplyAllPartsListsOnDraft(context.DraftDoc, context.DraftDoc, metadata, logger)
                    logger?.Warn("[METADATA][APPLY][PROP_TEXT][DFT_ONLY] Modelo no abierto; PropertyText escrito en DFT. escritas=" &
                                 propTextWrites.ToString(CultureInfo.InvariantCulture))
                End If
                logger.Log("[METADATA][APPLY][PROP_TEXT] escritas=" & propTextWrites.ToString(CultureInfo.InvariantCulture))
                FinalizePartListDisplay(context.DraftDoc, metadata, logger, propTextWrites > 0)
            ElseIf context.ModelDoc IsNot Nothing Then
                TrySaveDocument(context.ModelDoc, logger)
                TryUpdatePartsLists(context.DraftDoc, logger)
            End If

            TrySaveDocument(context.DraftDoc, logger)
            TryActivateDocument(context.DraftDoc, logger)
            logger.Log("[METADATA][APPLY][OK]")
            Return True
        Catch ex As Exception
            logger.Error("[METADATA][APPLY][FAIL] " & ex.Message)
            Return False
        Finally
            If session.ApplicationObject IsNot Nothing Then
                SolidEdgeUiPolicy.TryEnsureSolidEdgeVisible(session.ApplicationObject)
            End If
            If context IsNot Nothing Then
                TryCloseDocument(context.ModelDoc, True, logger)
                TryCloseDocument(context.DraftDoc, False, logger)
            End If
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
        data.Cliente = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Cliente", FirstNonEmpty(
            SolidEdgeMetadataPropertyHelper.TryGetSummaryInfoField(doc, "Company"),
            GetDocumentProperty(doc, "DocumentSummaryInformation", {"Company", "Empresa"}),
            GetDocumentProperty(doc, "Custom", {"Cliente", "Client", "Empresa"})))
        data.ClienteSource = If(String.IsNullOrWhiteSpace(data.Cliente), "vacío", sourceTag)

        data.Proyecto = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Proyecto", FirstNonEmpty(
            SolidEdgeMetadataPropertyHelper.TryGetSummaryInfoField(doc, "ProjectName"),
            GetDocumentProperty(doc, "ProjectInformation", {"Project Name", "Nombre de proyecto", "Project"}),
            GetDocumentProperty(doc, "Custom", {"Proyecto", "PROYECTO", "proy"})))
        data.ProyectoSource = If(String.IsNullOrWhiteSpace(data.Proyecto), "vacío", sourceTag)

        ResolvePedidoFromDocument(doc, sourcePath, logger, data, inferFromPath:=True)

        data.Plano = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Plano", FirstNonEmpty(
            GetDocumentProperty(doc, "ProjectInformation", {"Document Number", "Número de documento", "Part Number", "Número de pieza"}),
            GetDocumentProperty(doc, "Custom", {"Plano", "plan", "CODIGO", "Codigo", "Numero de plano", "Número de plano"})))
        If String.IsNullOrWhiteSpace(data.Plano) Then
            data.Plano = InferPlanoFromFileName(sourcePath)
            data.PlanoSource = If(String.IsNullOrWhiteSpace(data.Plano), "vacío", "calculado (nombre fichero)")
        Else
            data.PlanoSource = sourceTag
        End If

        ' CADEBRO: Título Summary = denominación/obra; Asunto = pedido (no mezclar).
        data.Titulo = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Titulo", FirstNonEmpty(
            GetDocumentProperty(doc, "SummaryInformation", {"Title", "Document Title", "Título", "Titulo"}),
            GetDocumentProperty(doc, "Custom", {"Titulo", "Título", "Denominacion", "Denominación", "nom"})))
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

        Dim denominacionCustom As String = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Denominacion",
            GetDocumentProperty(doc, "Custom", {"Denominacion", "Denominación"}))
        If Not String.IsNullOrWhiteSpace(denominacionCustom) Then
            data.Denominacion = denominacionCustom
            data.DenominacionSource = sourceTag
        ElseIf Not String.IsNullOrWhiteSpace(data.Titulo) Then
            data.Denominacion = data.Titulo
            data.DenominacionSource = sourceTag & " (Título cajetín)"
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
        If doc Is Nothing OrElse data Is Nothing Then Return
        SolidEdgeMetadataPropertyHelper.NormalizeMetadataPlaceholders(data)
        SolidEdgeMetadataPropertyHelper.ApplyCadecroTitleBlockSummary(doc, data, logger)

        SetStandardAndCustomProperty(doc, "DocumentSummaryInformation", "Company", data.Cliente, "Custom", {"Cliente", "Client", "Empresa"}, logger)
        SetStandardAndCustomProperty(doc, "ProjectInformation", "Project Name", data.Proyecto, "Custom", {"Proyecto", "PROYECTO", "proy"}, logger)
        SetStandardAndCustomProperty(doc, "ProjectInformation", "Document Number", data.Plano, "Custom", {"Plano", "plan", "CODIGO", "Codigo", "Numero de plano", "Número de plano"}, logger)
        SetStandardAndCustomProperty(doc, "SummaryInformation", "Title", FirstNonEmpty(data.Titulo, data.Denominacion), "Custom", {"Titulo", "Título", "Denominacion", "Denominación", "nom"}, logger)
        SetStandardAndCustomProperty(doc, "SummaryInformation", "Subject", data.Pedido, "Custom", {"Pedido", "PEDIDO", "Order", "ORDER"}, logger)
        SetStandardAndCustomProperty(doc, "SummaryInformation", "Revision Number", data.Revision, "Custom", {"Revision", "Revisión"}, logger)
        SetStandardAndCustomProperty(doc, "SummaryInformation", "Author", data.Autor, "Custom", {"Autor", "autor", "aut"}, logger)
        SetCustomPropertyAliases(doc, {"FechaPlano", "Fecha", "fec"}, data.Fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), logger)
    End Sub

    Private Shared Sub ApplyPartListProperties(doc As Object, data As DrawingMetadataInput, logger As AppLogger)
        If doc Is Nothing OrElse data Is Nothing Then Return
        SolidEdgeMetadataPropertyHelper.NormalizeMetadataPlaceholders(data)

        SetCustomPropertyAliases(doc, {"Numero", "Número", "ItemNumber", "NumeroPartList", "NumeroPieza"}, data.Numero, logger)
        SetCustomPropertyAliases(doc, {"Cantidad", "Quantity"}, data.Cantidad, logger)
        SetCustomPropertyAliases(doc, {"NombreArchivo", "FileName", "Nombre"}, data.NombreArchivo, logger)
        SetCustomPropertyAliases(doc, {"Denominacion", "Denominación", "Titulo", "Título"}, SolidEdgeMetadataPropertyHelper.FirstNonEmpty(data.Denominacion, data.Titulo), logger)
        SetCustomPropertyAliases(doc, {"Material", "mat"}, data.Material, logger)
        SetCustomPropertyAliases(doc, {"Espesor", "Thickness", "Espesor del material"}, data.Espesor, logger)
        SetCustomPropertyAliases(doc, {"L", "Largo", "Longitud"}, data.LargoL, logger)
        SetCustomPropertyAliases(doc, {"H", "Alto", "Altura"}, data.AltoH, logger)
        SetCustomPropertyAliases(doc, {"D", "Ancho", "Profundidad", "Fondo"}, data.DatoD, logger)
        SetCustomPropertyAliases(doc, {"Peso", "Weight", "Mass"}, data.Peso, logger)
        ' PART LIST CADEBRO enlaza código de plano a Custom.CODIGO
        SetCustomPropertyAliases(doc, {"CODIGO", "Codigo", "Código", "Plano", "plan"}, data.Plano, logger)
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
        If modelDoc IsNot Nothing AndAlso String.IsNullOrWhiteSpace(data.Material) Then
            TryDetectMaterial(materialDoc, logger, data)
        End If

        TryDetectEspesor(modelDoc, draftDoc, logger, data)

        Dim l As String = String.Empty
        Dim h As String = String.Empty
        Dim d As String = String.Empty
        Dim lhdSrc As String = String.Empty

        If TryComputeLhdSameAsCalcButton(draftDoc, modelDoc, logger, l, h, d, lhdSrc) Then
            data.LargoL = l
            data.AltoH = h
            data.DatoD = d
            data.LHDSource = lhdSrc
            logger?.Log("[METADATA][LHD][ENRICH] " & lhdSrc & " → L=" & l & " H=" & h & " D=" & d)
        End If

        If modelDoc IsNot Nothing AndAlso String.IsNullOrWhiteSpace(data.Peso) Then
            TryDetectPeso(modelDoc, logger, data)
        End If
    End Sub

    ''' <summary>
    ''' Tras acotar el DFT: L=max total, D=ancho (planta), H=altura (perfil), espesor desde la pieza (.par/.psm).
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
            If String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then
                modelPath = TryInferModelPathBesideDft(dftPath)
            End If
            Dim modelDoc As Object = TryOpenLinkedModelDocument(draftDoc, modelPath, logger)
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
            If Not String.IsNullOrWhiteSpace(data.NombreArchivo) Then
                data.Plano = data.NombreArchivo
                data.PlanoSource = If(String.IsNullOrWhiteSpace(data.NombreArchivoSource), "mismo que nombre archivo", data.NombreArchivoSource)
            End If
            SolidEdgeMetadataPropertyHelper.NormalizeMetadataPlaceholders(data)

            ApplyTitleBlockProperties(draftDoc, data, logger)
            ApplyPartListProperties(draftDoc, data, logger)
            If modelDoc IsNot Nothing Then
                ApplyPartListProperties(modelDoc, data, logger)
                Dim propTextWrites As Integer = PartsListPropertyTextWriter.ApplyAllPartsListsOnDraft(modelDoc, draftDoc, data, logger)
                logger?.Log("[METADATA][REFRESH][PROP_TEXT] escritas=" & propTextWrites.ToString(CultureInfo.InvariantCulture))
                TryMirrorEspesorOnMechanicalModel(modelDoc, data.Espesor, logger)
            End If

            FinalizePartListDisplay(draftDoc, data, logger)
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

    Public Shared Function TryComputeLhdSameAsCalcButton(draftDoc As Object,
                                                         modelDoc As Object,
                                                         logger As AppLogger,
                                                         ByRef L As String,
                                                         ByRef H As String,
                                                         ByRef D As String,
                                                         ByRef lhdSourceLabel As String) As Boolean
        L = String.Empty
        H = String.Empty
        D = String.Empty
        lhdSourceLabel = String.Empty

        Dim preferModelFirst As Boolean = PreferModelBoundingBoxForLhd(modelDoc)

        If preferModelFirst AndAlso modelDoc IsNot Nothing Then
            If TryComputeLhdFromModelDoc(modelDoc, logger, L, H, D) Then
                lhdSourceLabel = "Caja 3D (modelo)"
                Return True
            End If
        End If

        If draftDoc IsNot Nothing Then
            If TryComputeLhdFromDraft(draftDoc, logger, L, H, D) Then
                lhdSourceLabel = "Cotas DFT (lineales)"
                Return True
            End If
        End If

        If Not preferModelFirst AndAlso modelDoc IsNot Nothing Then
            If TryComputeLhdFromModelDoc(modelDoc, logger, L, H, D) Then
                lhdSourceLabel = "Caja 3D (modelo)"
                Return True
            End If
        End If

        If draftDoc IsNot Nothing Then
            If TryComputeLhdFromDrawingViewTotals(draftDoc, logger, L, H, D) Then
                lhdSourceLabel = "Cotas DFT (totales vista)"
                logger?.Log("[METADATA][LHD][FROM_VIEW_TOTALS] L=" & L & " H=" & H & " D=" & D)
                Return True
            End If
        End If

        Return False
    End Function

    ''' <summary>Indica si el contexto es una pieza mecanizada (.par) distinta de chapa (.psm).</summary>
    Public Shared Function IsMachinedParContext(modelDoc As Object, Optional modelPath As String = Nothing) As Boolean
        If TryCast(modelDoc, SheetMetalDocument) IsNot Nothing Then Return False
        If TryCast(modelDoc, PartDocument) IsNot Nothing Then Return True
        If Not String.IsNullOrWhiteSpace(modelPath) Then
            Return String.Equals(Path.GetExtension(modelPath), ".par", StringComparison.OrdinalIgnoreCase)
        End If
        Return False
    End Function

    Private Shared Function PreferModelBoundingBoxForLhd(modelDoc As Object, Optional modelPath As String = Nothing) As Boolean
        ' PAR y PSM comparten el mismo orden de cálculo L/H/D (cotas DFT → caja 3D → totales vista).
        Return False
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
        Dim isSheetMetal As Boolean = TryCast(modelDoc, SheetMetalDocument) IsNot Nothing

        If modelDoc IsNot Nothing Then
            value = FirstNonEmpty(
                GetDocumentProperty(modelDoc, "Custom", {"Espesor", "Espesor del material", "Thickness"}),
                GetDocumentProperty(modelDoc, "MechanicalModeling", {"Sheet Metal Gauge", "Thickness"}))
            If isSheetMetal AndAlso String.IsNullOrWhiteSpace(value) Then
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

        If draftDoc IsNot Nothing AndAlso isSheetMetal Then
            Dim fromDraft As String = TryInferThicknessFromDraftDimensions(draftDoc, logger)
            If Not String.IsNullOrWhiteSpace(fromDraft) Then
                data.Espesor = fromDraft
                data.EspesorSource = "DFT"
                If logger IsNot Nothing Then logger.Log("[METADATA][ESPESOR][FOUND_DRAFT] " & fromDraft)
                Return
            End If
        End If

        If modelDoc IsNot Nothing Then
            Dim fromBbox As String = TryInferEspesorFromModelBoundingBox(modelDoc, logger)
            If Not String.IsNullOrWhiteSpace(fromBbox) Then
                data.Espesor = fromBbox
                data.EspesorSource = "Caja 3D (modelo)"
                Return
            End If
        End If

        data.Espesor = String.Empty
        data.EspesorSource = "vacío"
        If logger IsNot Nothing Then logger.Log("[METADATA][ESPESOR][MISSING]")
    End Sub

    Private Shared Function TryInferEspesorFromModelBoundingBox(modelDoc As Object, logger As AppLogger) As String
        If modelDoc Is Nothing Then Return String.Empty
        If TryCast(modelDoc, SheetMetalDocument) IsNot Nothing Then Return String.Empty

        Try
            Dim models As Models = Nothing
            Dim partDocument As PartDocument = TryCast(modelDoc, PartDocument)
            If partDocument Is Nothing OrElse partDocument.Models Is Nothing OrElse partDocument.Models.Count < 1 Then Return String.Empty
            Dim firstModel As Model = partDocument.Models.Item(1)
            If firstModel Is Nothing Then Return String.Empty

            Dim body As Object = Nothing
            Try : body = CallByName(firstModel, "Body", CallType.Get) : Catch : End Try
            If body Is Nothing Then Return String.Empty

            Dim minPt As Double() = New Double(2) {}
            Dim maxPt As Double() = New Double(2) {}
            CallByName(body, "GetRange", CallType.Method, minPt, maxPt)

            Dim dims As New List(Of Double) From {
                Math.Abs(maxPt(0) - minPt(0)) * 1000.0R,
                Math.Abs(maxPt(1) - minPt(1)) * 1000.0R,
                Math.Abs(maxPt(2) - minPt(2)) * 1000.0R
            }
            dims = dims.Where(Function(x) x > 0.05R).OrderBy(Function(x) x).ToList()
            If dims.Count < 2 Then Return String.Empty

            Dim smallest As Double = dims(0)
            Dim largest As Double = dims(dims.Count - 1)
            If largest <= 0 Then Return String.Empty
            If smallest > 50.0R OrElse smallest / largest > 0.2R Then Return String.Empty

            Dim formatted As String = FormatNumberEs(smallest, 2)
            logger?.Log("[METADATA][ESPESOR][FROM_BBOX_MIN] mm=" & formatted)
            Return formatted
        Catch ex As Exception
            logger?.Warn("[METADATA][ESPESOR][BBOX][WARN] " & ex.Message)
            Return String.Empty
        End Try
    End Function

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

        If TryCollectFromViewBboxes(draftDoc, logger, values) AndAlso values.Count >= 3 Then
            AssignLhd(values, L, H, D)
            If logger IsNot Nothing Then
                logger.Log("[METADATA][LHD][FROM_DV_BBOX] L=" & L & " H=" & H & " D=" & D)
            End If
            Return True
        End If

        Return False
    End Function

    Private Shared Function TryCollectFromViewBboxes(draftDoc As Object, logger As AppLogger, ByRef mmValues As List(Of Double)) As Boolean
        mmValues = New List(Of Double)()
        If draftDoc Is Nothing Then Return False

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
                    Dim drawingViews As Object = Nothing
                    Try : drawingViews = CallByName(sheet, "DrawingViews", CallType.Get) : Catch : End Try
                    If drawingViews Is Nothing Then Continue For

                    Dim viewCount As Integer = SafeInt(CallByName(drawingViews, "Count", CallType.Get))
                    For viewIndex As Integer = 1 To viewCount
                        Dim viewObj As Object = GetItem(drawingViews, viewIndex)
                        If viewObj Is Nothing Then Continue For

                        Dim scale As Double = 1.0R
                        Try
                            scale = Convert.ToDouble(CallByName(viewObj, "Scale", CallType.Get), CultureInfo.InvariantCulture)
                        Catch
                        End Try
                        If scale <= 0.000000001R Then scale = 1.0R

                        Dim minX As Double, minY As Double, maxX As Double, maxY As Double
                        If Not TryReadObjectRange(viewObj, minX, minY, maxX, maxY) Then Continue For

                        Dim widthMm = Math.Abs(maxX - minX) / scale * 1000.0R
                        Dim heightMm = Math.Abs(maxY - minY) / scale * 1000.0R
                        If widthMm > 0.05R Then mmValues.Add(widthMm)
                        If heightMm > 0.05R Then mmValues.Add(heightMm)
                    Next
                Next
            Next
        Catch ex As Exception
            logger?.Warn("[METADATA][LHD][BBOX][WARN] " & ex.Message)
        End Try

        mmValues = DeduplicateMm(mmValues, TolMm)
        mmValues = mmValues.OrderByDescending(Function(x) x).ToList()
        Return mmValues.Count >= 3
    End Function

    Private Shared Function TryOpenLinkedModelDocument(draftDoc As Object, modelPath As String, logger As AppLogger) As Object
        Dim modelDoc As Object = TryFindOpenDocumentByPath(draftDoc, modelPath)
        If modelDoc IsNot Nothing Then
            logger?.Log("[METADATA][MODEL_OPEN][ALREADY] " & modelPath)
            Return modelDoc
        End If
        If draftDoc Is Nothing OrElse String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then Return Nothing

        Dim ext As String = Path.GetExtension(modelPath).ToLowerInvariant()
        If ext <> ".par" AndAlso ext <> ".psm" AndAlso ext <> ".asm" Then Return Nothing

        Try
            Dim app As Object = CallByName(draftDoc, "Application", CallType.Get)
            If app Is Nothing Then Return Nothing
            modelDoc = CallByName(CallByName(app, "Documents", CallType.Get), "Open", CallType.Method, modelPath)
            logger?.Log("[METADATA][MODEL_OPEN][OK] " & modelPath)
            Return modelDoc
        Catch ex As Exception
            logger?.Warn("[METADATA][MODEL_OPEN][WARN] " & ex.Message)
            Return Nothing
        End Try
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

    Private Shared Sub ResolvePedidoFromDocument(doc As Object,
                                                 inputPath As String,
                                                 logger As AppLogger,
                                                 data As DrawingMetadataInput,
                                                 Optional inferFromPath As Boolean = False)
        If data Is Nothing Then Return
        data.Pedido = String.Empty
        data.PedidoSource = String.Empty

        Dim customKeys As String() = {
            "Pedido", "PEDIDO", "Order", "ORDER", "Purchase Order", "PurchaseOrder",
            "NumeroPedido", "Número de pedido", "Numero de pedido",
            "Nº pedido", "No pedido", "No. pedido", "N.º pedido",
            "RefPedido", "REF_PEDIDO", "Ref. pedido", "PedidoCliente",
            "OC", "Orden de compra", "OrdenCompra"
        }

        For Each ck In customKeys
            Dim v As String = GetDocumentProperty(doc, "Custom", {ck})
            v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Pedido", v)
            If Not String.IsNullOrWhiteSpace(v) Then
                data.Pedido = v
                data.PedidoSource = "Custom." & ck
                logger?.Log("[METADATA][PEDIDO][FROM] " & data.PedidoSource & " = " & data.Pedido)
                Return
            End If
        Next

        ' CADEBRO: campo PEDIDO del cajetín suele enlazar a Summary Asunto/Subject.
        Dim subjectPedido As String = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Pedido", FirstNonEmpty(
            SolidEdgeMetadataPropertyHelper.TryGetSummaryInfoField(doc, "Subject"),
            GetDocumentProperty(doc, "SummaryInformation", {"Subject", "Asunto"})))
        If Not String.IsNullOrWhiteSpace(subjectPedido) Then
            data.Pedido = subjectPedido
            data.PedidoSource = "Summary.Subject"
            logger?.Log("[METADATA][PEDIDO][FROM] Summary.Subject = " & data.Pedido)
            Return
        End If

        For Each ck In customKeys
            Dim vProj As String = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Pedido", GetDocumentProperty(doc, "ProjectInformation", {ck}))
            If Not String.IsNullOrWhiteSpace(vProj) Then
                data.Pedido = vProj
                data.PedidoSource = "ProjectInformation." & ck
                Return
            End If
            Dim vSum As String = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Pedido", GetDocumentProperty(doc, "SummaryInformation", {ck}))
            If Not String.IsNullOrWhiteSpace(vSum) Then
                data.Pedido = vSum
                data.PedidoSource = "SummaryInformation." & ck
                Return
            End If
        Next

        Dim stock As String = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Pedido",
            GetDocumentProperty(doc, "ProjectInformation", {"Stock Number", "Número de existencias"}))
        If Not String.IsNullOrWhiteSpace(stock) Then
            data.Pedido = stock
            data.PedidoSource = "ProjectInformation.Stock Number"
            Return
        End If

        If Not inferFromPath Then Return
        data.Pedido = InferPedidoFromPath(inputPath, logger)
        If Not String.IsNullOrWhiteSpace(data.Pedido) Then
            data.PedidoSource = "Inferido (carpeta o nombre de archivo)"
        End If
    End Sub

    Private Shared Sub OverlayDraftPartListCustomKeys(doc As Object, data As DrawingMetadataInput, logger As AppLogger)
        If doc Is Nothing OrElse data Is Nothing Then Return

        Dim v As String = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("L", GetDocumentProperty(doc, "Custom", {"L"}))
        If Not String.IsNullOrWhiteSpace(v) Then
            data.LargoL = v
            data.LHDSource = "DFT (Custom.L)"
        End If
        v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("H", GetDocumentProperty(doc, "Custom", {"H"}))
        If Not String.IsNullOrWhiteSpace(v) Then
            data.AltoH = v
            data.LHDSource = "DFT (Custom.L/H/D)"
        End If
        v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("D", GetDocumentProperty(doc, "Custom", {"D"}))
        If Not String.IsNullOrWhiteSpace(v) Then
            data.DatoD = v
            data.LHDSource = "DFT (Custom.L/H/D)"
        End If

        If String.IsNullOrWhiteSpace(data.Material) Then
            v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Material", GetDocumentProperty(doc, "Custom", {"Material", "MATERIAL", "MAT", "MATERIA"}))
            If Not String.IsNullOrWhiteSpace(v) Then
                data.Material = v
                data.MaterialSource = "DFT (Custom.Material)"
            End If
        End If

        If String.IsNullOrWhiteSpace(data.Espesor) AndAlso Not data.EspesorIsManual Then
            v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Espesor", GetDocumentProperty(doc, "Custom", {"Espesor", "ESPESOR", "Thickness", "THICKNESS", "Thick", "Calib"}))
            If Not String.IsNullOrWhiteSpace(v) Then
                data.Espesor = v
                data.EspesorSource = "DFT (Custom.Espesor)"
            End If
        End If

        v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Cantidad", GetDocumentProperty(doc, "Custom", {"Cantidad"}))
        If Not String.IsNullOrWhiteSpace(v) Then
            data.Cantidad = v
            data.CantidadSource = "DFT (Custom.Cantidad)"
        End If

        v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Plano", GetDocumentProperty(doc, "Custom", {"CODIGO", "Codigo", "Código"}))
        If Not String.IsNullOrWhiteSpace(v) AndAlso String.IsNullOrWhiteSpace(data.Plano) Then
            data.Plano = v
            data.PlanoSource = "DFT (Custom.CODIGO)"
        End If

        v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Denominacion", GetDocumentProperty(doc, "Custom", {"Denominacion", "Denominación"}))
        If Not String.IsNullOrWhiteSpace(v) Then
            data.Denominacion = v
            data.DenominacionSource = "DFT (Custom.Denominacion)"
        End If

        v = SolidEdgeMetadataPropertyHelper.CleanMetadataValue("Peso", GetDocumentProperty(doc, "Custom", {"Peso", "Weight", "WEIGHT", "Mass"}))
        If Not String.IsNullOrWhiteSpace(v) AndAlso String.IsNullOrWhiteSpace(data.Peso) Then
            data.Peso = v
            data.PesoSource = "DFT (Custom.Peso)"
        End If
    End Sub

    Private Shared Function GetDocumentProperty(doc As Object, setName As String, propNames As IEnumerable(Of String)) As String
        Return SolidEdgeMetadataPropertyHelper.GetDocumentProperty(doc, setName, propNames)
    End Function

    Private Shared Function TryGetPropertySet(doc As Object, setName As String) As Object
        Return SolidEdgeMetadataPropertyHelper.ResolvePropertySet(doc, setName)
    End Function

    Private Shared Function TryReadPropertyValue(propSet As Object, propName As String) As String
        If propSet Is Nothing Then Return String.Empty
        Dim prop As Object = SolidEdgeMetadataPropertyHelper.FindNamedItem(propSet, {propName})
        Return SolidEdgeMetadataPropertyHelper.ReadPropertyValue(prop)
    End Function

    Private Shared Sub SetStandardAndCustomProperty(doc As Object,
                                                    standardSetName As String,
                                                    standardPropertyName As String,
                                                    value As String,
                                                    customSetName As String,
                                                    customPropertyNames As IEnumerable(Of String),
                                                    logger As AppLogger)
        If String.IsNullOrWhiteSpace(value) Then Return
        ' Custom primero: en .par en red los PropertySets estándar suelen ser de solo lectura.
        SetCustomPropertyAliases(doc, customPropertyNames, value, logger)
        TrySetProperty(doc, standardSetName, standardPropertyName, value, logger)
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

    Private Shared Sub ClearCustomPropertyAliases(doc As Object,
                                                  propertyNames As IEnumerable(Of String),
                                                  logger As AppLogger)
        If propertyNames Is Nothing Then Return
        For Each propertyName In propertyNames
            If String.IsNullOrWhiteSpace(propertyName) Then Continue For
            SolidEdgeMetadataPropertyHelper.TrySetCustomProperty(doc, propertyName, String.Empty, logger)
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
                If logger IsNot Nothing AndAlso Not SolidEdgeMetadataPropertyHelper.IsAccessDeniedException(exAdd) Then
                    logger.Warn("[METADATA][PROP][WARN] " & setName & "." & propertyName & " -> " & exAdd.Message)
                End If
            End Try
        Catch ex As Exception
            If logger IsNot Nothing AndAlso Not SolidEdgeMetadataPropertyHelper.IsAccessDeniedException(ex) Then
                logger.Warn("[METADATA][PROP][WARN] " & setName & "." & propertyName & " -> " & ex.Message)
            End If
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
            If dimension Is Nothing OrElse Not IsLinearDimensionForPartList(dimension) Then Continue For
            Dim mm As Double = ReadDimensionValueMm(dimension)
            If mm > 0 Then sink.Add(mm)
        Next
    End Sub

    ''' <summary>Solo cotas lineales de distancia; excluye diámetros, radios y angulares.</summary>
    Private Shared Function IsLinearDimensionForPartList(dimension As Object) As Boolean
        If dimension Is Nothing Then Return False
        If IsRadialOrAngularDimension(dimension) Then Return False

        Try
            Dim typeInt As Integer = Convert.ToInt32(CallByName(dimension, "DimensionType", CallType.Get), CultureInfo.InvariantCulture)
            ' En Solid Edge Draft, DimensionType=1 corresponde a cotas lineales de distancia.
            If typeInt = 1 Then Return True
            If typeInt <> 0 Then Return False
        Catch
        End Try

        Try
            Dim typeName As String = Convert.ToString(CallByName(dimension, "DimensionType", CallType.Get), CultureInfo.InvariantCulture).ToUpperInvariant()
            If typeName.Contains("LINEAR") OrElse typeName.Contains("DISTANCE") Then Return True
            If typeName.Contains("RADIAL") OrElse typeName.Contains("RADIUS") OrElse typeName.Contains("DIAMETER") OrElse
               typeName.Contains("ANGULAR") OrElse typeName.Contains("ARC") Then Return False
        Catch
        End Try

        Return False
    End Function

    Private Shared Function IsRadialOrAngularDimension(dimension As Object) As Boolean
        If dimension Is Nothing Then Return False

        Try
            Dim display As String = Convert.ToString(CallByName(dimension, "DisplayString", CallType.Get), CultureInfo.InvariantCulture)
            If Not String.IsNullOrWhiteSpace(display) Then
                Dim trimmed As String = display.TrimStart()
                If trimmed.Length > 0 AndAlso (trimmed(0) = "R"c OrElse trimmed(0) = "r"c OrElse
                    trimmed.StartsWith("Ø", StringComparison.Ordinal) OrElse trimmed.StartsWith("ø", StringComparison.Ordinal)) Then
                    Return True
                End If
            End If
        Catch
        End Try

        Try
            Dim dimensionType As String = Convert.ToString(CallByName(dimension, "DimensionType", CallType.Get), CultureInfo.InvariantCulture).ToUpperInvariant()
            If dimensionType.Contains("RADIUS") OrElse dimensionType.Contains("DIAMETER") OrElse
               dimensionType.Contains("RADIAL") OrElse dimensionType.Contains("ANGULAR") OrElse dimensionType.Contains("ARC") Then
                Return True
            End If
        Catch
        End Try

        Try
            Dim typeInt As Integer = Convert.ToInt32(CallByName(dimension, "DimensionType", CallType.Get), CultureInfo.InvariantCulture)
            If typeInt <> 0 AndAlso typeInt <> 1 Then Return True
        Catch
        End Try

        Return False
    End Function

    Private Shared Function IsRadialDimension(dimension As Object) As Boolean
        Return IsRadialOrAngularDimension(dimension)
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
                        If dimension Is Nothing OrElse Not IsLinearDimensionForPartList(dimension) Then Continue For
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
            Dim target As String = String.Empty
            Dim targetName As String = String.Empty
            Try
                target = Path.GetFullPath(fullPath)
                targetName = Path.GetFileName(target)
            Catch
                target = fullPath.Trim()
                targetName = Path.GetFileName(target)
            End Try

            For i As Integer = 1 To count
                Dim doc = GetItem(docs, i)
                If doc Is Nothing Then Continue For
                Dim docPath As String = String.Empty
                Try : docPath = Convert.ToString(CallByName(doc, "FullName", CallType.Get), CultureInfo.InvariantCulture) : Catch : End Try
                If String.IsNullOrWhiteSpace(docPath) Then Continue For
                Try
                    If String.Equals(Path.GetFullPath(docPath), target, StringComparison.OrdinalIgnoreCase) Then Return doc
                Catch
                End Try
                If Not String.IsNullOrWhiteSpace(targetName) AndAlso
                   String.Equals(Path.GetFileName(docPath), targetName, StringComparison.OrdinalIgnoreCase) Then
                    Return doc
                End If
            Next
        Catch
        End Try
        Return Nothing
    End Function

    Private Shared Function ResolveModelPathForMetadataApply(draftDoc As Object,
                                                             dftPath As String,
                                                             fallbackModelPath As String,
                                                             logger As AppLogger) As String
        Dim modelPath As String = TryGetPrimaryLinkedModelFullPath(draftDoc)
        If String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then
            modelPath = If(fallbackModelPath, String.Empty).Trim()
        End If
        If String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then
            modelPath = TryInferModelPathBesideDft(dftPath)
        End If
        If Not String.IsNullOrWhiteSpace(modelPath) AndAlso File.Exists(modelPath) Then
            logger?.Log("[METADATA][MODEL][RESOLVE] " & modelPath)
        Else
            logger?.Warn("[METADATA][MODEL][RESOLVE][WARN] Sin .par/.psm enlazado para " & If(dftPath, ""))
            modelPath = String.Empty
        End If
        Return modelPath
    End Function

    Private Shared Sub TryMirrorEspesorOnMechanicalModel(modelDoc As Object, espesor As String, logger As AppLogger)
        If modelDoc Is Nothing OrElse String.IsNullOrWhiteSpace(espesor) Then Return
        If TryCast(modelDoc, SheetMetalDocument) Is Nothing Then Return
        SolidEdgeMetadataPropertyHelper.TrySetDocumentProperty(modelDoc, "MechanicalModeling", "Sheet Metal Gauge", espesor.Trim(), logger)
        SolidEdgeMetadataPropertyHelper.TrySetDocumentProperty(modelDoc, "MechanicalModeling", "Thickness", espesor.Trim(), logger)
    End Sub

    Private Shared Sub FinalizePartListDisplay(draftDoc As Object,
                                               data As DrawingMetadataInput,
                                               logger As AppLogger,
                                               Optional refreshPropertyTextFromModel As Boolean = False)
        If draftDoc Is Nothing OrElse data Is Nothing Then Return
        PartsListCellWriter.PushPartListTableToDraft(draftDoc, data, logger)
        If refreshPropertyTextFromModel Then
            TryUpdatePartsLists(draftDoc, logger)
        End If
    End Sub

    ''' <summary>Antes de aplicar: cabeceras e índices de fila reales del DFT + tabla coherente con el grid.</summary>
    Private Shared Sub EnrichPartListPayloadFromDraft(draftDoc As Object,
                                                      data As DrawingMetadataInput,
                                                      logger As AppLogger)
        If draftDoc Is Nothing OrElse data Is Nothing Then Return

        Dim tableSnapshot As PartListTableSnapshot = PartsListTableReader.TryReadPartListTableFromDraft(draftDoc, logger)
        If tableSnapshot Is Nothing Then Return

        PartsListTableReader.PrimeMetadataForPartListApply(data, tableSnapshot, logger)
        logger?.Log("[METADATA][APPLY][PARTLIST][TABLE_BUILD] filas=" & If(data.PartListTableRows, New List(Of PartListTableRow)()).Count.ToString(CultureInfo.InvariantCulture) &
                    " source=" & If(tableSnapshot.SourceCollection, String.Empty) &
                    " linked=" & If(tableSnapshot.LinkedFileName, String.Empty) &
                    " asm=" & If(tableSnapshot.AssemblyFileName, String.Empty))
    End Sub

    ''' <summary>Consolida filas de PART LIST de la UI en campos simples antes de escribir al DFT/modelo.</summary>
    Private Shared Sub PreparePartListApplyPayload(data As DrawingMetadataInput, logger As AppLogger)
        If data Is Nothing Then Return

        data.EnsurePartListRowsFromSingleFields()
        If data.PartListRows Is Nothing OrElse data.PartListRows.Count = 0 Then Return

        Dim preservedTitulo As String = If(data.Titulo, String.Empty)
        data.PartListRows(0).CopyToDrawingMetadataInput(data)
        data.Titulo = preservedTitulo

        If data.PartListTableHeaders Is Nothing OrElse data.PartListTableHeaders.Count = 0 Then
            logger?.Warn("[METADATA][APPLY][PARTLIST][PAYLOAD][WARN] Sin cabeceras de PART LIST; solo campos simples.")
            Return
        End If
        If data.PartListTableRows Is Nothing Then data.PartListTableRows = New List(Of PartListTableRow)()
        If data.PartListTableRows.Count = 0 Then
            PartsListTableReader.RebuildTableRowsFromMetadataRows(data, preserveExistingValues:=True)
        End If
        If data.PartListTableRows.Count > 0 Then
            logger?.Log("[METADATA][APPLY][PARTLIST][PAYLOAD] filas=" & data.PartListRows.Count.ToString(CultureInfo.InvariantCulture) &
                        " tabla=" & data.PartListTableRows.Count.ToString(CultureInfo.InvariantCulture) &
                        " L=" & If(data.LargoL, "") &
                        " H=" & If(data.AltoH, "") &
                        " D=" & If(data.DatoD, "") &
                        " esp=" & If(data.Espesor, ""))
            Return
        End If

        PartsListTableReader.RebuildTableRowsFromMetadataRows(data)

        logger?.Log("[METADATA][APPLY][PARTLIST][PAYLOAD] filas=" & data.PartListRows.Count.ToString(CultureInfo.InvariantCulture) &
                    " tabla=" & data.PartListTableRows.Count.ToString(CultureInfo.InvariantCulture) &
                    " L=" & If(data.LargoL, "") &
                    " H=" & If(data.AltoH, "") &
                    " D=" & If(data.DatoD, "") &
                    " esp=" & If(data.Espesor, ""))
    End Sub

    Private Shared Sub TryUpdatePartsLists(draftDoc As Object, logger As AppLogger)
        If draftDoc Is Nothing Then Return
        Try
            Try
                CallByName(draftDoc, "UpdatePropertyTextCacheAndDisplay", CallType.Method)
                logger?.Log("[METADATA][PARTLIST][PROP_TEXT][OK]")
            Catch exProp As Exception
                logger?.Warn("[METADATA][PARTLIST][PROP_TEXT][WARN] " & exProp.Message)
                Try
                    CallByName(draftDoc, "UpdatePropertyTextDisplay", CallType.Method)
                Catch
                End Try
            End Try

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
