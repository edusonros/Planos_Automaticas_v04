Imports System.IO
Imports System.Globalization
Public Partial Class Form1
    Private Sub InitializeProjectDataTab()
        ' La pestaña independiente de Datos Proyecto queda absorbida por Metadatos.
        ' Se conserva la infraestructura de persistencia para reutilizar los mismos datos
        ' comunes (Cliente/Pedido/Proyecto/Autor/Revisión) desde la propia pantalla de Metadatos.
    End Sub

    Private Shared Sub AddProjectDataFieldRow(layout As TableLayoutPanel, rowIndex As Integer, labelText As String, textBox As TextBox)
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 34.0F))
        layout.Controls.Add(New Label() With {
            .Text = labelText,
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleLeft
        }, 0, rowIndex)
        layout.Controls.Add(textBox, 1, rowIndex)
    End Sub

    Private Sub LoadProjectDataToUi()
        _loadingProjectData = True
        Dim previousMetadataLoadState As Boolean = _loadingMetadataProgrammatically
        _loadingMetadataProgrammatically = True
        Try
            Dim snapshot = ProjectDataPreferences.Load()
            If txtProjectCliente IsNot Nothing Then txtProjectCliente.Text = snapshot.Cliente
            If txtProjectPedido IsNot Nothing Then txtProjectPedido.Text = snapshot.Pedido
            If txtProjectProyecto IsNot Nothing Then txtProjectProyecto.Text = snapshot.Proyecto
            If txtProjectAutor IsNot Nothing Then txtProjectAutor.Text = snapshot.Autor
            If txtProjectRevision IsNot Nothing Then txtProjectRevision.Text = snapshot.Revision

            If txtMetadataCliente IsNot Nothing AndAlso String.IsNullOrWhiteSpace(txtMetadataCliente.Text) Then txtMetadataCliente.Text = snapshot.Cliente
            If txtMetadataPedido IsNot Nothing AndAlso String.IsNullOrWhiteSpace(txtMetadataPedido.Text) Then txtMetadataPedido.Text = snapshot.Pedido
            If txtMetadataProyecto IsNot Nothing AndAlso String.IsNullOrWhiteSpace(txtMetadataProyecto.Text) Then txtMetadataProyecto.Text = snapshot.Proyecto
            If txtMetadataAutor IsNot Nothing AndAlso String.IsNullOrWhiteSpace(txtMetadataAutor.Text) Then txtMetadataAutor.Text = snapshot.Autor
            If txtMetadataRevision IsNot Nothing AndAlso String.IsNullOrWhiteSpace(txtMetadataRevision.Text) Then txtMetadataRevision.Text = snapshot.Revision

            If lblMetadataClienteSource IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(snapshot.Cliente) AndAlso String.Equals(lblMetadataClienteSource.Text, "vacio", StringComparison.OrdinalIgnoreCase) Then lblMetadataClienteSource.Text = "proyecto"
            If lblMetadataPedidoSource IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(snapshot.Pedido) AndAlso String.Equals(lblMetadataPedidoSource.Text, "vacio", StringComparison.OrdinalIgnoreCase) Then lblMetadataPedidoSource.Text = "proyecto"
            If lblMetadataProyectoSource IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(snapshot.Proyecto) AndAlso String.Equals(lblMetadataProyectoSource.Text, "vacio", StringComparison.OrdinalIgnoreCase) Then lblMetadataProyectoSource.Text = "proyecto"
            If lblMetadataAutorSource IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(snapshot.Autor) AndAlso String.Equals(lblMetadataAutorSource.Text, "vacio", StringComparison.OrdinalIgnoreCase) Then lblMetadataAutorSource.Text = "proyecto"
            If lblMetadataRevisionSource IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(snapshot.Revision) AndAlso String.Equals(lblMetadataRevisionSource.Text, "vacio", StringComparison.OrdinalIgnoreCase) Then lblMetadataRevisionSource.Text = "proyecto"

            UpdateProjectDataStatusLabel(snapshot)
        Finally
            _loadingMetadataProgrammatically = previousMetadataLoadState
            _loadingProjectData = False
        End Try
    End Sub

    Private Function GetProjectDataSnapshotFromUi() As ProjectDataSnapshot
        Return ProjectDataPreferences.BuildSnapshotFromUi(
            If(txtProjectCliente IsNot Nothing, txtProjectCliente.Text, If(txtMetadataCliente Is Nothing, String.Empty, txtMetadataCliente.Text)),
            If(txtProjectPedido IsNot Nothing, txtProjectPedido.Text, If(txtMetadataPedido Is Nothing, String.Empty, txtMetadataPedido.Text)),
            If(txtProjectProyecto IsNot Nothing, txtProjectProyecto.Text, If(txtMetadataProyecto Is Nothing, String.Empty, txtMetadataProyecto.Text)),
            If(txtProjectAutor IsNot Nothing, txtProjectAutor.Text, If(txtMetadataAutor Is Nothing, String.Empty, txtMetadataAutor.Text)),
            If(txtProjectRevision IsNot Nothing, txtProjectRevision.Text, If(txtMetadataRevision Is Nothing, String.Empty, txtMetadataRevision.Text)))
    End Function

    Private Sub SaveProjectDataFromUi(Optional showFeedback As Boolean = True)
        If txtProjectCliente Is Nothing AndAlso txtMetadataCliente Is Nothing Then Return

        Dim snapshot = GetProjectDataSnapshotFromUi()
        If ProjectDataPreferences.TrySave(snapshot) Then
            UpdateProjectDataStatusLabel(snapshot)
            If showFeedback AndAlso lblProjectDataStatus IsNot Nothing Then
                lblProjectDataStatus.Text = "Memoria guardada " & Date.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            ElseIf showFeedback AndAlso txtMetadataLog IsNot Nothing Then
                AppendMetadataLog("[PROJECT_DATA][SAVE][OK] " & Date.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture))
            End If
        ElseIf showFeedback AndAlso lblProjectDataStatus IsNot Nothing Then
            lblProjectDataStatus.Text = "Error al guardar memoria"
        ElseIf showFeedback AndAlso txtMetadataLog IsNot Nothing Then
            AppendMetadataLog("[PROJECT_DATA][SAVE][FAIL]")
        End If
    End Sub

    Private Sub UpdateProjectDataStatusLabel(snapshot As ProjectDataSnapshot)
        If lblProjectDataStatus Is Nothing Then Return
        If snapshot Is Nothing OrElse String.IsNullOrWhiteSpace(snapshot.LastUpdatedIso) Then
            lblProjectDataStatus.Text = "Memoria: valores cargados (aún no guardados en esta sesión)"
            Return
        End If

        Dim updated As Date
        If Date.TryParse(snapshot.LastUpdatedIso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, updated) Then
            lblProjectDataStatus.Text = "Último guardado: " & updated.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
        Else
            lblProjectDataStatus.Text = "Memoria guardada"
        End If
    End Sub

    Private Sub btnProjectDataSave_Click(sender As Object, e As EventArgs)
        SaveProjectDataFromUi(showFeedback:=True)
    End Sub

    Private Sub PrepareMetadataForBatchPiece(modelPath As String, dftPath As String)
        If String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then Return

        SyncMetadataDftPathFromWorkspace(dftPath)
        _loadedMetadataLinkedModelPath = modelPath

        Dim pieceName As String = Path.GetFileNameWithoutExtension(modelPath)
        _loadingMetadataProgrammatically = True
        Try
            txtMetadataTitulo.Text = pieceName
            txtMetadataNombreArchivo.Text = pieceName
            If lblMetadataTituloSource IsNot Nothing Then lblMetadataTituloSource.Text = "pieza"
            If lblMetadataNombreArchivoSource IsNot Nothing Then lblMetadataNombreArchivoSource.Text = "pieza"
            ApplyMetadataMemoryToEmptyUi(applyCajetin:=False, applyPartList:=False)
        Finally
            _loadingMetadataProgrammatically = False
        End Try

        SyncMetadataPlanoFromNombreArchivo()
        RefreshMetadataPreviews()
    End Sub
End Class
