Imports System.IO
Imports System.Globalization
Imports System.Diagnostics
Imports System.Linq
Imports System.Text
Imports System.Runtime.InteropServices
Imports System.Threading
Imports System.Threading.Tasks
Imports PlanosAutomaticosConrad.DimensioningCore
Imports PlanosAutomaticosConrad.CleanDimensioning
Imports PlanosAutomaticosConrad.GeometryStudy
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports PlanosAutomaticosConrad.Phase1Dimensioning
Imports PlanosAutomaticosConrad.UnifiedDimensioning
Imports SolidEdgeDraft

Public Class Form1
    Private _outputFolderSelectedManually As Boolean
    Private _updatingOutputFolder As Boolean
    Private _selectedModelPaths As New List(Of String)()
    Private _selectedDimensionDftPaths As New List(Of String)()
    Private _mainViewsScaleStepOffset As Integer
    Private _centerSpacingStepOffset As Integer
    Private chkConfigDarkMode As CheckBox
    Private btnToggleUiTheme As Button
    Private _configurationThemeGroup As GroupBox
    Private _workContextGroup As GroupBox
    Private cmbWorkContext As ComboBox
    Private txtWorkContextOutputRoot As TextBox
    Private _loadingWorkContextCombo As Boolean
    Private _resolvingDimensionDftSelection As Boolean

    Private ReadOnly _progressUiTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Private _progressOperationStopwatch As Stopwatch
    Private _progressItemStopwatch As Stopwatch
    Private _progressStatusBaseText As String = "Preparado"
    Private _progressCurrentItemIndex As Integer
    Private _progressTotalItems As Integer
    Private _progressCurrentItemName As String = String.Empty
    Private ReadOnly _progressMirrorBars As New List(Of ProgressBar)()
    Private ReadOnly _progressMirrorStatusLabels As New List(Of Label)()
    Private progressDimensioning As ProgressBar
    Private lblDimensioningProgressStatus As Label
    Private progressConfiguration As ProgressBar
    Private lblConfigurationProgressStatus As Label
    Private progressEspira As ProgressBar
    Private lblEspiraProgressStatus As Label
    Private _welcomePanel As Panel
    Private _welcomeLogoPath As String = String.Empty
    Private _welcomeHeroPath As String = String.Empty
    Private _assemblyOutputFolderSelectedManually As Boolean
    Private _assemblyComponents As New List(Of AssemblyComponentItem)()
    Private ReadOnly _assemblyBatchUiTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Private _assemblyBatchOperationStopwatch As Stopwatch
    Private _assemblyBatchItemStopwatch As Stopwatch
    Private _assemblyBatchCurrentIndex As Integer
    Private _assemblyBatchTotalItems As Integer
    Private _assemblyBatchCurrentItemName As String = String.Empty
    Private _assemblyBatchStatusBaseText As String = "Preparado"
    Private ReadOnly _defaultAssemblyExcludeKeywords As String() = {
        "skf", "nut", "2026", "2026_02", "screw", "duin", "iso", "bolt", "whaser", "washer",
        "snl", "sleeve", "22210", "22211", "22212", "fnl", "motor", "prensa", "estopada", "tornillo",
        "tuerca", "arandela", "fag"
    }
    Private txtAssemblyInputPath As TextBox
    Private btnSelectAssemblyInput As Button
    Private txtAssemblyOutputFolder As TextBox
    Private btnSelectAssemblyOutput As Button
    Private chkAssemblyUniqueOnly As CheckBox
    Private txtAssemblyKeywords As TextBox
    Private btnAssemblyManageKeywords As Button
    Private btnScanAssembly As Button
    Private btnAssemblyApplyKeywords As Button
    Private btnAssemblyCheckAll As Button
    Private btnAssemblyUncheckAll As Button
    Private btnAssemblyCreateSelected As Button
    Private dgvAssemblyComponents As DataGridView
    Private txtAssemblyBatchLog As RichTextBox
    Private progressAssemblyBatch As ProgressBar
    Private lblAssemblyBatchStatus As Label
    Private lblAssemblyBatchSummary As Label
    Private txtMetadataCliente As TextBox
    Private txtMetadataProyecto As TextBox
    Private txtMetadataPedido As TextBox
    Private txtMetadataPlano As TextBox
    Private txtMetadataTitulo As TextBox
    Private txtMetadataRevision As TextBox
    Private txtMetadataAutor As TextBox
    Private dtpMetadataFecha As DateTimePicker
    Private txtMetadataMaterial As TextBox
    Private txtMetadataEspesor As TextBox
    Private txtMetadataNumero As TextBox
    Private txtMetadataCantidad As TextBox
    Private txtMetadataNombreArchivo As TextBox
    Private txtMetadataL As TextBox
    Private txtMetadataH As TextBox
    Private txtMetadataD As TextBox
    Private txtMetadataPeso As TextBox
    Private lblMetadataClienteSource As Label
    Private lblMetadataProyectoSource As Label
    Private lblMetadataPedidoSource As Label
    Private lblMetadataPlanoSource As Label
    Private lblMetadataTituloSource As Label
    Private lblMetadataRevisionSource As Label
    Private lblMetadataAutorSource As Label
    Private lblMetadataFechaSource As Label
    Private lblMetadataMaterialSource As Label
    Private lblMetadataEspesorSource As Label
    Private lblMetadataNumeroSource As Label
    Private lblMetadataCantidadSource As Label
    Private lblMetadataNombreArchivoSource As Label
    Private lblMetadataLhdSource As Label
    Private lblMetadataHSource As Label
    Private lblMetadataDSource As Label
    Private lblMetadataPesoSource As Label
    Private btnMetadataReadCurrentModel As Button
    Private btnMetadataReadModelData As Button
    Private btnMetadataFillEmpty As Button
    Private btnMetadataChooseDft As Button
    Private btnMetadataApply As Button
    Private txtMetadataDftPath As TextBox
    Private txtMetadataLog As RichTextBox
    Private picMetadataTitleBlockPreview As PictureBox
    Private picMetadataPartListPreview As PictureBox
    Private progressMetadata As ProgressBar
    Private lblMetadataStatus As Label
    Private ReadOnly _metadataUiTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Private _metadataOperationStopwatch As Stopwatch
    Private _metadataStatusBaseText As String = "Preparado"
    Private _loadedMetadataDftPath As String = String.Empty
    Private _loadedMetadataLinkedModelPath As String = String.Empty
    Private _loadingMetadataProgrammatically As Boolean
    Private _tabLaserCut As TabPage
    Private _laserPieces As New List(Of LaserCutPieceInfo)()
    Private _laserHardware As New List(Of AssemblyHardwareItem)()
    Private ReadOnly _laserUiTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Private _laserOperationStopwatch As Stopwatch
    Private _laserItemStopwatch As Stopwatch
    Private _laserStatusBaseText As String = "Preparado"
    Private _laserCurrentItemIndex As Integer
    Private _laserTotalItems As Integer
    Private _laserCurrentItemName As String = String.Empty
    Private _laserScannedAsmPaths As New List(Of String)()
    Private txtLaserInputPath As TextBox
    Private btnLaserSelectInput As Button
    Private btnLaserRemoveAsm As Button
    Private btnLaserClearAsm As Button
    Private lstLaserAsmPaths As ListBox
    Private lblLaserInputTypeValue As Label
    Private txtLaserOutputFolder As TextBox
    Private btnLaserSelectOutput As Button
    Private _laserOutputFolderSelectedManually As Boolean
    Private btnLaserScanInput As Button
    Private btnLaserPrepareDocs As Button
    Private btnLaserFillMaterial As Button
    Private btnLaserIncludeCommon As Button
    Private dgvLaserPieces As DataGridView
    Private progressLaser As ProgressBar
    Private lblLaserStatus As Label
    Private lblLaserSummary As Label
    Private lblLaserClock As Label
    Private lblLaserTimePiece As Label
    Private lblLaserTimeTotal As Label
    Private txtLaserLog As RichTextBox
    Private txtConfigAssemblyKeywords As TextBox
    Private btnConfigSaveKeywords As Button
    Private btnPreviewCleanDimensioningV1 As Button
    Private btnRunUnifiedDimensioningV1 As Button
    Private btnRunCleanDimensioningV1 As Button
    Private btnRunHybridDimensioningV1 As Button
    Private btnRunIntersectionGeometryStudy As Button
    Private btnRunSdkDimensionMethodLab As Button
    Private btnRunPhase1DimensionMatrix As Button
    Private txtDimensionOutputFolder As TextBox
    Private btnSelectDimensionOutputFolder As Button
    Private lblDimensionOutputFolder As Label
    Private _dimensionOutputFolderSelectedManually As Boolean
    Private btnDeleteDraftDimensions As Button
    Private _tabEspira As TabPage
    Private _espiraEmbeddedForm As EspiraConrad_Automatizacion.MainForm
    Private btnEspiraOpenProject As Button
    Private btnEspiraOpenFolder As Button
    Private txtEspiraInfo As RichTextBox
    Private pnlViewAdjustments As FlowLayoutPanel
    Private btnMainViewsScaleDown As Button
    Private btnMainViewsScaleUp As Button
    Private btnCenterSpacingDown As Button
    Private btnCenterSpacingUp As Button
    Private lblMainViewsScaleStatus As Label
    Private lblCenterSpacingStatus As Label
    Private btnAnalyzeDft As Button

    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Me.StartPosition = FormStartPosition.Manual
        Me.Bounds = Screen.FromControl(Me).WorkingArea
        Me.WindowState = FormWindowState.Maximized

        txtTemplateDftPath.Text = AppDefaults.DefaultA3Template
        txtCleanTemplateDftPath.Text = AppDefaults.DefaultCleanTemplate
        txtMinimumVisualAreaRatio.Text = "0,10"
        AddHandler _progressUiTimer.Tick, AddressOf HandleProgressUiTimerTick
        AddHandler _assemblyBatchUiTimer.Tick, AddressOf HandleAssemblyBatchUiTimerTick
        AddHandler _metadataUiTimer.Tick, AddressOf HandleMetadataUiTimerTick
        AddHandler tabMain.SelectedIndexChanged, AddressOf HandleMainTabSelectedIndexChanged
        InitializeAssemblyBatchTab()
        InitializeLaserCutTab()
        InitializeMetadataTabVisual()
        InitializeConfigurationExtensions()
        InitializeWorkContextControls()
        ApplyActiveWorkContext("startup")
        InitializeEspiraTab()
        InitializeProgressMirrors()
        InitializeViewAdjustmentControls()
        InitializeWelcomeScreen()
        InitializeThemeToggleButton()

        WarnIfMissingDefaultTemplate("Plantilla A3", AppDefaults.DefaultA3Template)
        WarnIfMissingDefaultTemplate("Plantilla A4", AppDefaults.DefaultA4Template)
        WarnIfMissingDefaultTemplate("Plantilla A2", AppDefaults.DefaultA2Template)
        WarnIfMissingDefaultTemplate("Plantilla A1", AppDefaults.DefaultA1Template)
        WarnIfMissingDefaultTemplate("Plantilla limpia", AppDefaults.DefaultCleanTemplate)
        ApplyCurrentUiTheme()
    End Sub

    Private Sub ApplyCurrentUiTheme()
        Dim darkMode = IsDarkModeActive()
        UiThemeService.Apply(Me, darkMode)
        RefreshThemeToggleButton()
        If btnToggleUiTheme IsNot Nothing Then
            btnToggleUiTheme.BringToFront()
        End If
    End Sub

    Private Function IsDarkModeActive() As Boolean
        Return If(chkConfigDarkMode Is Nothing, UiThemePreferences.IsDarkModeEnabled(), chkConfigDarkMode.Checked)
    End Function

    Private Sub SetDarkModeEnabled(darkMode As Boolean)
        UiThemePreferences.SaveDarkModeEnabled(darkMode)
        If chkConfigDarkMode IsNot Nothing Then
            RemoveHandler chkConfigDarkMode.CheckedChanged, AddressOf HandleDarkModeToggle
            chkConfigDarkMode.Checked = darkMode
            AddHandler chkConfigDarkMode.CheckedChanged, AddressOf HandleDarkModeToggle
        End If
        ApplyCurrentUiTheme()
    End Sub

    Private Sub HandleDarkModeToggle(sender As Object, e As EventArgs)
        If chkConfigDarkMode Is Nothing Then Return
        UiThemePreferences.SaveDarkModeEnabled(chkConfigDarkMode.Checked)
        ApplyCurrentUiTheme()
    End Sub

    Private Sub InitializeThemeToggleButton()
        If btnToggleUiTheme IsNot Nothing Then Return

        btnToggleUiTheme = New Button() With {
            .Name = "btnToggleUiTheme",
            .Size = New Size(52, 24),
            .FlatStyle = FlatStyle.Flat,
            .TabStop = False,
            .Cursor = Cursors.Hand,
            .Font = New Font("Segoe UI", 8.25F, FontStyle.Regular)
        }
        btnToggleUiTheme.FlatAppearance.BorderSize = 1
        AddHandler btnToggleUiTheme.Click, AddressOf HandleThemeToggleButtonClick
        AddHandler Resize, AddressOf PositionThemeToggleButton

        Controls.Add(btnToggleUiTheme)
        PositionThemeToggleButton(Me, EventArgs.Empty)
        RefreshThemeToggleButton()
        btnToggleUiTheme.BringToFront()
    End Sub

    Private Sub PositionThemeToggleButton(sender As Object, e As EventArgs)
        If btnToggleUiTheme Is Nothing Then Return
        btnToggleUiTheme.Location = New Point(
            Math.Max(8, ClientSize.Width - btnToggleUiTheme.Width - 10),
            Math.Max(8, ClientSize.Height - btnToggleUiTheme.Height - 10))
    End Sub

    Private Sub HandleThemeToggleButtonClick(sender As Object, e As EventArgs)
        SetDarkModeEnabled(Not IsDarkModeActive())
    End Sub

    Private Sub RefreshThemeToggleButton()
        If btnToggleUiTheme Is Nothing Then Return
        Dim darkMode = IsDarkModeActive()
        btnToggleUiTheme.Text = If(darkMode, "Claro", "Oscuro")
    End Sub

    Private Sub InitializeViewAdjustmentControls()
        If tabSingleDraft Is Nothing OrElse btnCreateEmptyDft Is Nothing OrElse progressMain Is Nothing OrElse txtConnectionLog Is Nothing Then
            Return
        End If
        If pnlViewAdjustments IsNot Nothing Then
            Return
        End If

        btnMainViewsScaleDown = New Button() With {.AutoSize = True, .Text = "Escala -", .Margin = New Padding(0, 0, 6, 0)}
        btnMainViewsScaleUp = New Button() With {.AutoSize = True, .Text = "Escala +", .Margin = New Padding(0, 0, 12, 0)}
        lblMainViewsScaleStatus = New Label() With {.AutoSize = True, .Margin = New Padding(0, 6, 18, 0)}
        btnCenterSpacingDown = New Button() With {.AutoSize = True, .Text = "Separación -", .Margin = New Padding(0, 0, 6, 0)}
        btnCenterSpacingUp = New Button() With {.AutoSize = True, .Text = "Separación +", .Margin = New Padding(0, 0, 12, 0)}
        lblCenterSpacingStatus = New Label() With {.AutoSize = True, .Margin = New Padding(0, 6, 0, 0)}

        pnlViewAdjustments = New FlowLayoutPanel() With {
            .Name = "pnlViewAdjustments",
            .AutoSize = False,
            .WrapContents = True,
            .FlowDirection = FlowDirection.LeftToRight,
            .Location = New Point(btnCreateEmptyDft.Left, btnCreateEmptyDft.Bottom + 6),
            .Size = New Size(btnCreateEmptyDft.Width, 46),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }
        pnlViewAdjustments.Controls.Add(btnMainViewsScaleDown)
        pnlViewAdjustments.Controls.Add(btnMainViewsScaleUp)
        pnlViewAdjustments.Controls.Add(lblMainViewsScaleStatus)
        pnlViewAdjustments.Controls.Add(btnCenterSpacingDown)
        pnlViewAdjustments.Controls.Add(btnCenterSpacingUp)
        pnlViewAdjustments.Controls.Add(lblCenterSpacingStatus)
        tabSingleDraft.Controls.Add(pnlViewAdjustments)

        AddHandler btnMainViewsScaleDown.Click, Sub() AdjustMainViewsScaleStep(-1)
        AddHandler btnMainViewsScaleUp.Click, Sub() AdjustMainViewsScaleStep(1)
        AddHandler btnCenterSpacingDown.Click, Sub() AdjustCenterSpacingStep(-1)
        AddHandler btnCenterSpacingUp.Click, Sub() AdjustCenterSpacingStep(1)

        Dim newStatusTop As Integer = pnlViewAdjustments.Bottom + 4
        Dim logShift As Integer = newStatusTop - lblProgressStatus.Top
        lblProgressStatus.Top = newStatusTop
        progressMain.Top += logShift
        txtConnectionLog.Top += logShift
        txtConnectionLog.Height = Math.Max(120, txtConnectionLog.Height - logShift)

        UpdateViewAdjustmentLabels()
    End Sub

    Private Sub AdjustMainViewsScaleStep(delta As Integer)
        _mainViewsScaleStepOffset = Math.Max(-4, Math.Min(4, _mainViewsScaleStepOffset + delta))
        UpdateViewAdjustmentLabels()
    End Sub

    Private Sub AdjustCenterSpacingStep(delta As Integer)
        _centerSpacingStepOffset = Math.Max(-4, Math.Min(4, _centerSpacingStepOffset + delta))
        UpdateViewAdjustmentLabels()
    End Sub

    Private Sub UpdateViewAdjustmentLabels()
        If lblMainViewsScaleStatus IsNot Nothing Then
            lblMainViewsScaleStatus.Text = "Escala vistas: " & FormatSignedStep(_mainViewsScaleStepOffset)
        End If
        If lblCenterSpacingStatus IsNot Nothing Then
            lblCenterSpacingStatus.Text = "Separación central: " & FormatSignedStep(_centerSpacingStepOffset)
        End If
    End Sub

    Private Shared Function FormatSignedStep(value As Integer) As String
        If value = 0 Then
            Return "auto"
        End If

        Return If(value > 0, "+" & value.ToString(CultureInfo.InvariantCulture), value.ToString(CultureInfo.InvariantCulture))
    End Function

    Private Sub btnTestSolidEdgeConnection_Click(sender As Object, e As EventArgs) Handles btnTestSolidEdgeConnection.Click
        ResetProgress()
        BeginProgressOperation(0)
        txtConnectionLog.Clear()
        SetProgress(10, "Iniciando conexión con Solid Edge...")

        Dim logger As New AppLogger()
        Dim session As New SolidEdgeSession(logger)
        Dim ok As Boolean = False

        Try
            AppendLog("Iniciando prueba de conexion con Solid Edge...")
            SetProgress(40, "Conectando...")
            ok = session.Connect(True)
            SetProgress(80, "Leyendo versión de Solid Edge...")

            AppendLog("ok=" & ok.ToString())
            AppendLog("session.IsConnected=" & session.IsConnected.ToString())
            AppendLog("session.ApplicationVersion=" & If(String.IsNullOrWhiteSpace(session.ApplicationVersion), "(sin version)", session.ApplicationVersion))
        Catch ex As Exception
            AppendLog("ERROR no esperado: " & ex.Message)
        Finally
            session.Disconnect()
            AppendLog("Disconnect ejecutado.")
            AppendLog("session.IsConnected=" & session.IsConnected.ToString())
        End Try

        If ok Then
            SetProgress(100, "Prueba de conexión finalizada")
        Else
            SetProgress(100, "Prueba de conexión finalizada con errores")
        End If
        EndProgressOperation()

        AppendLog("")
        AppendLog("Messages:")
        AppendLines(logger.Messages)

        AppendLog("")
        AppendLog("Warnings:")
        AppendLines(logger.Warnings)

        AppendLog("")
        AppendLog("Errors:")
        AppendLines(logger.Errors)
    End Sub

    Private Sub btnSelectModel_Click(sender As Object, e As EventArgs) Handles btnSelectModel.Click
        Using dialog As New OpenFileDialog()
            dialog.Filter = "Solid Edge (*.par;*.psm;*.asm)|*.par;*.psm;*.asm|Todos (*.*)|*.*"
            dialog.CheckFileExists = True
            dialog.Multiselect = True

            If dialog.ShowDialog(Me) = DialogResult.OK Then
                _selectedModelPaths = dialog.FileNames.
                    Where(Function(path) IsValidSolidEdgeModelPath(path)).
                    Distinct(StringComparer.OrdinalIgnoreCase).
                    ToList()

                txtModelPath.Text = BuildModelSelectionSummary(_selectedModelPaths)
                RefreshSelectedModelsList()
                RecalculateOutputPaths(forceOutputFolder:=True)
            End If
        End Using
    End Sub

    Private Sub btnSelectTemplate_Click(sender As Object, e As EventArgs) Handles btnSelectTemplate.Click
        Using dialog As New OpenFileDialog()
            dialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
            dialog.InitialDirectory = If(Directory.Exists(AppDefaults.TemplateRoot), AppDefaults.TemplateRoot, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))
            dialog.CheckFileExists = True

            If dialog.ShowDialog(Me) = DialogResult.OK Then
                txtTemplateDftPath.Text = dialog.FileName
            End If
        End Using
    End Sub

    Private Sub btnSelectDimensionDft_Click(sender As Object, e As EventArgs) Handles btnSelectDimensionDft.Click
        Using dialog As New OpenFileDialog()
            dialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
            dialog.CheckFileExists = True
            dialog.Multiselect = True

            Dim currentSelection = GetSelectedDimensionDftPaths()
            Dim currentFirstPath = currentSelection.FirstOrDefault()
            If File.Exists(currentFirstPath) Then
                dialog.InitialDirectory = Path.GetDirectoryName(currentFirstPath)
                dialog.FileName = Path.GetFileName(currentFirstPath)
            ElseIf File.Exists(txtDraftOutputPreview.Text.Trim()) Then
                dialog.InitialDirectory = Path.GetDirectoryName(txtDraftOutputPreview.Text.Trim())
                dialog.FileName = Path.GetFileName(txtDraftOutputPreview.Text.Trim())
            ElseIf Directory.Exists(txtOutputFolder.Text.Trim()) Then
                dialog.InitialDirectory = txtOutputFolder.Text.Trim()
            End If

            If dialog.ShowDialog(Me) = DialogResult.OK Then
                SetSelectedDimensionDftPaths(dialog.FileNames)
            End If
        End Using
    End Sub

    Private Sub btnSelectOutputFolder_Click(sender As Object, e As EventArgs) Handles btnSelectOutputFolder.Click
        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Seleccionar carpeta de salida"
            dialog.SelectedPath = If(Directory.Exists(txtOutputFolder.Text), txtOutputFolder.Text, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))

            If dialog.ShowDialog(Me) = DialogResult.OK Then
                _outputFolderSelectedManually = True
                txtOutputFolder.Text = dialog.SelectedPath
                RecalculateDraftPreview()
            End If
        End Using
    End Sub

    Private Sub txtModelPath_TextChanged(sender As Object, e As EventArgs) Handles txtModelPath.TextChanged
        If Not String.Equals(txtModelPath.Text.Trim(), BuildModelSelectionSummary(_selectedModelPaths), StringComparison.Ordinal) Then
            _selectedModelPaths = New List(Of String)()
        End If
        RefreshSelectedModelsList()
        RecalculateOutputPaths(forceOutputFolder:=False)
    End Sub

    Private Sub txtOutputFolder_TextChanged(sender As Object, e As EventArgs) Handles txtOutputFolder.TextChanged
        If Not _updatingOutputFolder Then
            _outputFolderSelectedManually = True
        End If

        RecalculateDraftPreview()
    End Sub

    Private Sub btnCreateEmptyDft_Click(sender As Object, e As EventArgs) Handles btnCreateEmptyDft.Click
        ResetProgress()
        txtConnectionLog.Clear()
        BeginMasterOutputSession("crear_dft", AddressOf AppendLog)

        Dim modelPaths As List(Of String) = GetSelectedModelPaths()
        If modelPaths.Count = 0 Then
            AppendLog("[UI][BATCH][WARN] No hay modelos válidos seleccionados.")
            SetProgress(100, "Proceso terminado con errores")
            Return
        End If

        BeginProgressOperation(modelPaths.Count)

        SetProgress(10, "Validando rutas")
        RecalculateOutputPaths(forceOutputFolder:=False)

        SetProgress(25, "Preparando carpeta de salida")
        RecalculateDraftPreview()

        Dim logger As New AppLogger()
        AddHandler logger.MessageLogged, AddressOf HandleViewCreationLogProgress
        Dim engine As New ViewPlacementEngine(logger)
        If modelPaths.Count = 0 Then
            AppendLog("[UI][BATCH][WARN] No hay modelos válidos seleccionados.")
            SetProgress(100, "Proceso terminado con errores")
            Return
        End If

        Dim minimumVisualAreaRatio As Double = ReadMinimumVisualAreaRatio()
        Dim commonOutputFolder As String = txtOutputFolder.Text.Trim()
        Dim useCommonOutputFolder As Boolean = Not String.IsNullOrWhiteSpace(commonOutputFolder)
        Dim lastSuccessfulOutputPath As String = String.Empty
        Dim successCount As Integer = 0

        For index As Integer = 0 To modelPaths.Count - 1
            Dim modelPath As String = modelPaths(index)
            BeginProgressItem(index + 1, modelPaths.Count, modelPath)
            Dim outputFolder As String = If(useCommonOutputFolder, commonOutputFolder, OutputPathService.BuildDefaultOutputFolder(modelPath))
            Dim logStartIndex As Integer = txtConnectionLog.TextLength
            Dim options As New ViewPlacementOptions() With {
                .ModelPath = modelPath,
                .MainTemplateDftPath = txtTemplateDftPath.Text.Trim(),
                .CleanTemplateDftPath = txtCleanTemplateDftPath.Text.Trim(),
                .OutputFolder = outputFolder,
                .CreateIsometricView = True,
                .CreateFlatPatternView = True,
                .CreateMissingFlatPattern = False,
                .ContinueWithoutFlatPattern = True,
                .MinimumVisualAreaRatio = minimumVisualAreaRatio,
                .MainViewsScaleStepOffset = _mainViewsScaleStepOffset,
                .CenterSpacingStepOffset = _centerSpacingStepOffset,
                .LockPreferredTemplate = True,
                .AllowOverwrite = False,
                .AskBeforeOverwrite = True,
                .SaveDraft = True,
                .KeepDraftOpen = True,
                .OpenSolidEdgeVisible = True
            }

            AppendLog("============================================================")
            AppendLog(String.Format(CultureInfo.InvariantCulture, "[UI][BATCH] Archivo {0}/{1}", index + 1, modelPaths.Count))
            AppendLog("Creando DFT con vistas optimizadas...")
            AppendLog("Modelo=" & options.ModelPath)
            AppendLog("Plantilla DFT=" & options.MainTemplateDftPath)
            AppendLog("Plantilla limpia=" & options.CleanTemplateDftPath)
            AppendLog("Carpeta salida=" & options.OutputFolder)
            AppendLog("MinVisualAreaRatio=" & options.MinimumVisualAreaRatio.ToString(CultureInfo.InvariantCulture))
            AppendLog("MainViewsScaleStepOffset=" & options.MainViewsScaleStepOffset.ToString(CultureInfo.InvariantCulture))
            AppendLog("CenterSpacingStepOffset=" & options.CenterSpacingStepOffset.ToString(CultureInfo.InvariantCulture))
            AppendLog("LockPreferredTemplate=" & options.LockPreferredTemplate.ToString())
            AppendLog("AllowOverwrite=False")
            AppendLog("AskBeforeOverwrite=True")
            AppendLog("KeepDraftOpen=True")
            AppendLog("")

            SetProgress(Math.Min(95, 30 + CInt(((index + 1) / Math.Max(1.0, CDbl(modelPaths.Count))) * 60.0)), String.Format(CultureInfo.InvariantCulture, "Procesando archivo {0}/{1}", index + 1, modelPaths.Count))
            Dim result As ViewPlacementResult = engine.GenerateDraftViewsOnly(options)

            If index = modelPaths.Count - 1 AndAlso Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                txtDraftOutputPreview.Text = result.OutputDftPath
                SetSelectedDimensionDftPaths(New String() {result.OutputDftPath})
                SyncMetadataDftPathFromWorkspace(result.OutputDftPath)
            End If

            AppendResultToLog(result)
            SavePerFileCreationLog(modelPath, outputFolder, result, ExtractLogSegment(logStartIndex))
            CompleteProgressItem(result.Success, result.OutputDftPath)

            If result.Success Then
                successCount += 1
                If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                    lastSuccessfulOutputPath = result.OutputDftPath
                End If
                If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                    TryRunPostViewsPipeline(result.OutputDftPath, modelPath, AddressOf AppendLog, batchMode:=True)
                End If
            End If
        Next

        RemoveHandler logger.MessageLogged, AddressOf HandleViewCreationLogProgress

        AppendLog("============================================================")
        AppendLog(String.Format(CultureInfo.InvariantCulture, "[UI][BATCH][SUMMARY] OK={0} TOTAL={1}", successCount, modelPaths.Count))
        AppendLog(String.Format(CultureInfo.InvariantCulture, "[UI][BATCH][TIME] Total={0}", GetOperationElapsedText()))

        If successCount > 0 Then
            SetProgress(100, "Proceso por lote terminado")
            If Not String.IsNullOrWhiteSpace(lastSuccessfulOutputPath) Then
                OpenProcessedDraft(lastSuccessfulOutputPath)
            End If
        Else
            SetProgress(100, "Proceso por lote terminado con errores")
        End If

        EndProgressOperation()
    End Sub

    Private Sub btnRunDimensioningV2_Click(sender As Object, e As EventArgs) Handles btnRunDimensioningV2.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimv2", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMV2", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMV2", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con Dimensioning V2")
                AppendDimensionLog("[DIMV2][START] " & currentDftPath)
                Dim batchLoggerV2 As New AppLogger(AddressOf AppendDimensionLog)
                Dim batchEngineV2 As New DimensioningV2ValidatedEngine(batchLoggerV2) With {
                    .AutoDimPragmaticVisibleFirst = True
                }

                Dim batchResultV2 As DimensionResult = batchEngineV2.AutoDimensionDraft(currentDftPath, openSolidEdgeVisible:=True)
                AppendDimensionSummary(batchResultV2)
                SaveDimensionOperationLog(currentDftPath, ExtractLogSegment(logStartIndex))
                If batchResultV2.Success OrElse batchResultV2.DimensionsCreated > 0 Then
                    lastSuccessfulDftPath = currentDftPath
                End If
            Next

            SetProgress(100, "Dimensioning V2 por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIM][V2][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMV2][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New DimensioningV2ValidatedEngine(logger) With {
            .AutoDimPragmaticVisibleFirst = True
        }

        Dim result As DimensionResult = engine.AutoDimensionDraft(dftPath, openSolidEdgeVisible:=True)
        AppendDimensionSummary(result)
        SaveDimensionOperationLog(dftPath, txtDimensionLog.Text)
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub

    Private Sub btnRunDimensioningV2Recovered_Click(sender As Object, e As EventArgs) Handles btnRunDimensioningV2Recovered.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimv2rec", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMV2REC", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMV2REC", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con V2 Recovered")
                AppendDimensionLog("[DIMV2REC][START] " & currentDftPath)
                Dim batchLoggerV2Rec As New AppLogger(AddressOf AppendDimensionLog)
                Dim batchEngineV2Rec As New AutoDimEngineV2Recovered(batchLoggerV2Rec)
                Dim batchResultV2Rec As AutoDimV2RecoveredResult = batchEngineV2Rec.AutoDimensionDraft(currentDftPath, openSolidEdgeVisible:=True)

                AppendDimensionLog("")
                AppendDimensionLog("[DIMV2REC][FINAL]")
                AppendDimensionLog("DFT=" & batchResultV2Rec.DftPath)
                AppendDimensionLog("ViewsVisited=" & batchResultV2Rec.ViewsVisited.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("ViewsUsed=" & batchResultV2Rec.ViewsUsed.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("ExteriorCreated=" & batchResultV2Rec.ExteriorCreated.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("HoleAuxCreated=" & batchResultV2Rec.HoleAuxCreated.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Created=" & batchResultV2Rec.Created.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Kept=" & batchResultV2Rec.Kept.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedWrongValue=" & batchResultV2Rec.RejectedWrongValue.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedComError=" & batchResultV2Rec.RejectedComError.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedNoDisplayData=" & batchResultV2Rec.RejectedNoDisplayData.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedNoKeyPoints=" & batchResultV2Rec.RejectedNoKeyPoints.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedInvalidGeometry=" & batchResultV2Rec.RejectedInvalidGeometry.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DrivenButRelatedCountZero=" & batchResultV2Rec.DrivenButRelatedCountZero.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("AuxDrivenDimension=" & batchResultV2Rec.AuxDrivenDimension.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Success=" & batchResultV2Rec.Success.ToString())

                Dim batchLogPathV2Rec As String = SaveLogNearDft(currentDftPath, "_v2recovered.txt", ExtractLogSegment(logStartIndex), "[DIMV2REC][SAVE_LOG]")
                If batchResultV2Rec.Success OrElse batchResultV2Rec.Kept > 0 Then
                    lastSuccessfulDftPath = currentDftPath
                End If
            Next

            SetProgress(100, "V2 Recovered por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMV2REC][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMV2REC][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New AutoDimEngineV2Recovered(logger)
        Dim result As AutoDimV2RecoveredResult = engine.AutoDimensionDraft(dftPath, openSolidEdgeVisible:=True)

        AppendDimensionLog("")
        AppendDimensionLog("[DIMV2REC][FINAL]")
        AppendDimensionLog("DFT=" & result.DftPath)
        AppendDimensionLog("ViewsVisited=" & result.ViewsVisited.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsUsed=" & result.ViewsUsed.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExteriorCreated=" & result.ExteriorCreated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("HoleAuxCreated=" & result.HoleAuxCreated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Created=" & result.Created.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Kept=" & result.Kept.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedWrongValue=" & result.RejectedWrongValue.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedComError=" & result.RejectedComError.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedNoDisplayData=" & result.RejectedNoDisplayData.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedNoKeyPoints=" & result.RejectedNoKeyPoints.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedInvalidGeometry=" & result.RejectedInvalidGeometry.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("DrivenButRelatedCountZero=" & result.DrivenButRelatedCountZero.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AuxDrivenDimension=" & result.AuxDrivenDimension.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Success=" & result.Success.ToString())

        Dim logPath As String = SaveLogNearDft(dftPath, "_v2recovered.txt", txtDimensionLog.Text, "[DIMV2REC][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub

    Private Sub btnRunDimCoreRecommended_Click(sender As Object, e As EventArgs) Handles btnRunDimCoreRecommended.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimcore", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMCORE_UI", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMCORE_UI", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con DimCore recomendado")
                AppendDimensionLog("[DIMCORE_UI][START] " & currentDftPath)
                Dim batchLoggerDimCore As New AppLogger(AddressOf AppendDimensionLog)

                Try
                    Dim batchEngineDimCore As New DimCoreRecommendedEngine(batchLoggerDimCore)
                    Dim batchResultDimCore As DimCoreResult = batchEngineDimCore.Run(currentDftPath)

                    AppendDimensionLog("")
                    AppendDimensionLog("[DIMCORE_UI][SUMMARY]")
                    AppendDimensionLog("DFT=" & currentDftPath)
                    AppendDimensionLog("ViewsEvaluated=" & batchResultDimCore.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsAccepted=" & batchResultDimCore.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsTried=" & batchResultDimCore.DimsTried.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsOk=" & batchResultDimCore.DimsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsKept=" & batchResultDimCore.DimsKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsFail=" & batchResultDimCore.DimsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ValuesOk=" & batchResultDimCore.ValuesOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsOk=" & batchResultDimCore.PlacementsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsFail=" & batchResultDimCore.PlacementsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Success=" & batchResultDimCore.Success.ToString())
                    AppendDimensionLog("Reason=" & batchResultDimCore.Reason)
                    If batchResultDimCore.Success OrElse batchResultDimCore.DimsKept > 0 Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Catch ex As Exception
                    AppendDimensionLog("[DIMCORE_UI][FAIL] " & ex.Message)
                End Try

                SaveLogNearDft(currentDftPath, "_dimcore_v3.txt", ExtractLogSegment(logStartIndex), "[DIMCORE_UI][SAVE_LOG]")
            Next

            SetProgress(100, "DimCore recomendado por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMCORE_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMCORE_UI][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)

        Try
            Dim engine As New DimCoreRecommendedEngine(logger)
            Dim result As DimCoreResult = engine.Run(dftPath)

            AppendDimensionLog("")
            AppendDimensionLog("[DIMCORE_UI][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("ViewsEvaluated=" & result.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsAccepted=" & result.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsTried=" & result.DimsTried.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsOk=" & result.DimsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsKept=" & result.DimsKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsFail=" & result.DimsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ValuesOk=" & result.ValuesOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsOk=" & result.PlacementsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsFail=" & result.PlacementsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Success=" & result.Success.ToString())
            AppendDimensionLog("Reason=" & result.Reason)
        Catch ex As Exception
            AppendDimensionLog("[DIMCORE_UI][FAIL] " & ex.Message)
        End Try

        Dim logPath As String = SaveLogNearDft(dftPath, "_dimcore_v3.txt", txtDimensionLog.Text, "[DIMCORE_UI][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub

    Private Sub btnRunDimCoreMultiWindow_Click(sender As Object, e As EventArgs) Handles btnRunDimCoreMultiWindow.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimcore_multi", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMCORE_MULTI_UI", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMCORE_MULTI_UI", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con DimCore multivista")
                AppendDimensionLog("[DIMCORE_MULTI_UI][START] " & currentDftPath)
                Dim batchLoggerDimCoreMulti As New AppLogger(AddressOf AppendDimensionLog)

                Try
                    Dim batchEngineDimCoreMulti As New DimCoreRecommendedEngine(batchLoggerDimCoreMulti)
                    Dim batchResultDimCoreMulti As DimCoreResult = batchEngineDimCoreMulti.Run(currentDftPath, DimCoreMode.MultiViewTotalsOnly)

                    AppendDimensionLog("")
                    AppendDimensionLog("[DIMCORE_MULTI_UI][SUMMARY]")
                    AppendDimensionLog("DFT=" & currentDftPath)
                    AppendDimensionLog("ViewsEvaluated=" & batchResultDimCoreMulti.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsAccepted=" & batchResultDimCoreMulti.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsSkippedIso=" & batchResultDimCoreMulti.ViewsSkippedIso.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsTried=" & batchResultDimCoreMulti.DimsTried.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsOk=" & batchResultDimCoreMulti.DimsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsKept=" & batchResultDimCoreMulti.DimsKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsRejected=" & batchResultDimCoreMulti.DimsRejected.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsFail=" & batchResultDimCoreMulti.DimsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ValuesOk=" & batchResultDimCoreMulti.ValuesOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsOk=" & batchResultDimCoreMulti.PlacementsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsFail=" & batchResultDimCoreMulti.PlacementsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("RefInvalid=" & batchResultDimCoreMulti.RefInvalid.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("CreationFailed=" & batchResultDimCoreMulti.CreationFailed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementFailed=" & batchResultDimCoreMulti.PlacementFailed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("NoSafeLane=" & batchResultDimCoreMulti.NoSafeLane.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AddLengthKept=" & batchResultDimCoreMulti.AddLengthKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AdboFallbackTried=" & batchResultDimCoreMulti.AdboFallbackTried.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AdboFallbackKept=" & batchResultDimCoreMulti.AdboFallbackKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AdboFallbackRejected=" & batchResultDimCoreMulti.AdboFallbackRejected.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsSkippedNoReference=" & batchResultDimCoreMulti.ViewsSkippedNoReference.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsSkippedFallbackFailed=" & batchResultDimCoreMulti.ViewsSkippedFallbackFailed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Success=" & batchResultDimCoreMulti.Success.ToString())
                    AppendDimensionLog("Reason=" & batchResultDimCoreMulti.Reason)
                    If batchResultDimCoreMulti.Success OrElse batchResultDimCoreMulti.DimsKept > 0 Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Catch ex As Exception
                    AppendDimensionLog("[DIMCORE_MULTI_UI][FAIL] " & ex.Message)
                End Try

                SaveLogNearDft(currentDftPath, "_dimcore_multiview_totals.txt", ExtractLogSegment(logStartIndex), "[DIMCORE_MULTI_UI][SAVE_LOG]")
            Next

            SetProgress(100, "DimCore multivista por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMCORE_MULTI_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMCORE_MULTI_UI][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)

        Try
            Dim engine As New DimCoreRecommendedEngine(logger)
            Dim result As DimCoreResult = engine.Run(dftPath, DimCoreMode.MultiViewTotalsOnly)

            AppendDimensionLog("")
            AppendDimensionLog("[DIMCORE_MULTI_UI][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("ViewsEvaluated=" & result.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsAccepted=" & result.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsSkippedIso=" & result.ViewsSkippedIso.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsTried=" & result.DimsTried.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsOk=" & result.DimsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsKept=" & result.DimsKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsRejected=" & result.DimsRejected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsFail=" & result.DimsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ValuesOk=" & result.ValuesOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsOk=" & result.PlacementsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsFail=" & result.PlacementsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("RefInvalid=" & result.RefInvalid.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("CreationFailed=" & result.CreationFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementFailed=" & result.PlacementFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("NoSafeLane=" & result.NoSafeLane.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AddLengthKept=" & result.AddLengthKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AdboFallbackTried=" & result.AdboFallbackTried.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AdboFallbackKept=" & result.AdboFallbackKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AdboFallbackRejected=" & result.AdboFallbackRejected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsSkippedNoReference=" & result.ViewsSkippedNoReference.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsSkippedFallbackFailed=" & result.ViewsSkippedFallbackFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Success=" & result.Success.ToString())
            AppendDimensionLog("Reason=" & result.Reason)
        Catch ex As Exception
            AppendDimensionLog("[DIMCORE_MULTI_UI][FAIL] " & ex.Message)
        End Try

        Dim logPath As String = SaveLogNearDft(dftPath, "_dimcore_multiview_totals.txt", txtDimensionLog.Text, "[DIMCORE_MULTI_UI][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub

    Private Sub btnRunDimPatternRecommended_Click(sender As Object, e As EventArgs) Handles btnRunDimPatternRecommended.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimpattern", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMPATTERN_UI", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMPATTERN_UI", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength
                Dim batchPatternLogger As New AppLogger(AddressOf AppendDimensionLog)
                Dim batchPatternResult As DimPatternResult = Nothing
                Dim batchSuccessFinal As Boolean = False

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(10, "Acotando DFT recomendado")
                AppendDimensionLog("[DIMPATTERN_UI][START] " & currentDftPath)

                Try
                    AppendDimensionLog("[DIMPATTERN_UI][STEP] DimPattern V3 recomendado")
                    SetProgress(35, "Ejecutando DimPattern V3 recomendado")
                    Dim patternEngine As New DimPatternRecommendedEngine(batchPatternLogger)
                    batchPatternResult = patternEngine.Run(currentDftPath, DimPatternMode.ApplyPatternCurrentView)

                    SetProgress(80, "Preparando resumen de acotacion")
                    SaveLogNearDft(currentDftPath,
                                   "_dimpattern_v3.txt",
                                   String.Join(Environment.NewLine, batchPatternLogger.Messages),
                                   "[DIMPATTERN_UI][SAVE_DIMPATTERN_LOG]")

                    AppendDimensionLog("")
                    AppendDimensionLog("[DIMPATTERN_UI][SUMMARY]")
                    AppendDimensionLog("DFT=" & currentDftPath)
                    AppendDimensionLog("DimPatternSuccess=" & If(batchPatternResult Is Nothing, "False", batchPatternResult.Success.ToString()))
                    AppendDimensionLog("DimPatternReason=" & If(batchPatternResult Is Nothing, "not_run", batchPatternResult.Reason))
                    AppendDimensionLog("ChainXOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.ChainOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("ChainYOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.ChainYOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("AxisOk=" & If(batchPatternResult Is Nothing, "False", batchPatternResult.AxisOk.ToString()))
                    AppendDimensionLog("NoteOk=" & If(batchPatternResult Is Nothing, "False", batchPatternResult.NoteOk.ToString()))
                    AppendDimensionLog("DiameterOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.DiameterOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("NotesOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.NotesOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("PatternTotalsSkippedByLegacyDimCorePolicy=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.PatternTotalsSkippedByDimCore.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("PatternTotalsDeletedByLegacyDimCorePolicy=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.PatternTotalsDeletedByDimCore.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("PostDuplicatesDeleted=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.PostDuplicatesDeleted.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("FailedCount=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.FailedCount.ToString(CultureInfo.InvariantCulture)))
                    If batchPatternResult IsNot Nothing AndAlso batchPatternResult.Plan IsNot Nothing Then
                        AppendDimensionLog("PrimaryPatternView=" & batchPatternResult.Plan.ViewName)
                        AppendDimensionLog("PatternType=" & batchPatternResult.Plan.PatternType.ToString())
                        AppendDimensionLog("Holes=" & batchPatternResult.Plan.HoleCount.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("Rows=" & batchPatternResult.Plan.Rows.Count.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("Columns=" & batchPatternResult.Plan.Columns.Count.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("DiameterGroups=" & batchPatternResult.Plan.DiameterGroups.Count.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("SymmetryMode=" & batchPatternResult.Plan.Symmetry.Mode.ToString())
                        AppendDimensionLog("PlannedChainX=" & batchPatternResult.Plan.ChainDimensionCount.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("PlannedChainY=" & batchPatternResult.Plan.YDimensionCount.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("PlannedAnnotations=" & batchPatternResult.Plan.PlannedAnnotations.Count.ToString(CultureInfo.InvariantCulture))
                    End If

                    batchSuccessFinal = batchPatternResult IsNot Nothing AndAlso batchPatternResult.Success
                    AppendDimensionLog("SuccessFinal=" & batchSuccessFinal.ToString())
                    If batchSuccessFinal Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Catch ex As Exception
                    AppendDimensionLog("[DIMPATTERN_UI][FAIL] " & ex.Message)
                End Try

                SetProgress(90, "Guardando log de acotacion")
                SaveLogNearDft(currentDftPath, "_dimpattern_recommended.txt", ExtractLogSegment(logStartIndex), "[DIMPATTERN_UI][SAVE_LOG]")
                SetProgress(100, If(batchSuccessFinal, "Acotacion terminada", "Acotacion terminada con errores"))
            Next

            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMPATTERN_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMPATTERN_UI][START] " & dftPath)
        Dim patternLogger As New AppLogger(AddressOf AppendDimensionLog)
        Dim patternResult As DimPatternResult = Nothing
        Dim successFinal As Boolean = False

        ResetProgress()
        BeginProgressOperation(1)
        BeginProgressItem(1, 1, dftPath, logStart:=False)
        SetProgress(10, "Acotando DFT recomendado")

        Try
            AppendDimensionLog("[DIMPATTERN_UI][STEP] DimPattern V3 recomendado")
            SetProgress(35, "Ejecutando DimPattern V3 recomendado")
            Dim patternEngine As New DimPatternRecommendedEngine(patternLogger)
            patternResult = patternEngine.Run(dftPath, DimPatternMode.ApplyPatternCurrentView)

            SetProgress(80, "Preparando resumen de acotación")
            SaveLogNearDft(dftPath,
                           "_dimpattern_v3.txt",
                           String.Join(Environment.NewLine, patternLogger.Messages),
                           "[DIMPATTERN_UI][SAVE_DIMPATTERN_LOG]")

            AppendDimensionLog("")
            AppendDimensionLog("[DIMPATTERN_UI][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("DimPatternSuccess=" & If(patternResult Is Nothing, "False", patternResult.Success.ToString()))
            AppendDimensionLog("DimPatternReason=" & If(patternResult Is Nothing, "not_run", patternResult.Reason))
            AppendDimensionLog("ChainXOk=" & If(patternResult Is Nothing, "0", patternResult.ChainOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("ChainYOk=" & If(patternResult Is Nothing, "0", patternResult.ChainYOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("AxisOk=" & If(patternResult Is Nothing, "False", patternResult.AxisOk.ToString()))
            AppendDimensionLog("NoteOk=" & If(patternResult Is Nothing, "False", patternResult.NoteOk.ToString()))
            AppendDimensionLog("DiameterOk=" & If(patternResult Is Nothing, "0", patternResult.DiameterOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("NotesOk=" & If(patternResult Is Nothing, "0", patternResult.NotesOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("PatternTotalsSkippedByLegacyDimCorePolicy=" & If(patternResult Is Nothing, "0", patternResult.PatternTotalsSkippedByDimCore.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("PatternTotalsDeletedByLegacyDimCorePolicy=" & If(patternResult Is Nothing, "0", patternResult.PatternTotalsDeletedByDimCore.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("PostDuplicatesDeleted=" & If(patternResult Is Nothing, "0", patternResult.PostDuplicatesDeleted.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("FailedCount=" & If(patternResult Is Nothing, "0", patternResult.FailedCount.ToString(CultureInfo.InvariantCulture)))
            If patternResult IsNot Nothing AndAlso patternResult.Plan IsNot Nothing Then
                AppendDimensionLog("PrimaryPatternView=" & patternResult.Plan.ViewName)
                AppendDimensionLog("PatternType=" & patternResult.Plan.PatternType.ToString())
                AppendDimensionLog("Holes=" & patternResult.Plan.HoleCount.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Rows=" & patternResult.Plan.Rows.Count.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Columns=" & patternResult.Plan.Columns.Count.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DiameterGroups=" & patternResult.Plan.DiameterGroups.Count.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("SymmetryMode=" & patternResult.Plan.Symmetry.Mode.ToString())
                AppendDimensionLog("PlannedChainX=" & patternResult.Plan.ChainDimensionCount.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("PlannedChainY=" & patternResult.Plan.YDimensionCount.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("PlannedAnnotations=" & patternResult.Plan.PlannedAnnotations.Count.ToString(CultureInfo.InvariantCulture))
            End If

            successFinal = patternResult IsNot Nothing AndAlso patternResult.Success
            AppendDimensionLog("SuccessFinal=" & successFinal.ToString())
        Catch ex As Exception
            AppendDimensionLog("[DIMPATTERN_UI][FAIL] " & ex.Message)
        End Try

        SetProgress(90, "Guardando log de acotación")
        Dim logPath As String = SaveLogNearDft(dftPath, "_dimpattern_recommended.txt", txtDimensionLog.Text, "[DIMPATTERN_UI][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
        SetProgress(100, If(successFinal, "Acotación terminada", "Acotación terminada con errores"))
        EndProgressOperation()
    End Sub

    Private Async Sub btnRunUnifiedDimensioningV1_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("unidim", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("UNIDIM", "acotar")
        If dftPaths.Count > 0 Then
            SetCleanDimensioningButtonsEnabled(False)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)
            AppendDimensionBatchHeader("UNIDIM", dftPaths)

            Try
                Dim lastSuccessfulDftPath As String = String.Empty
                For index As Integer = 0 To dftPaths.Count - 1
                    Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)

                    BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                    SetProgress(10, "Motor Unico V1 inspeccionando DFT")
                    AppendDimensionLog("[UNIDIM][START] " & currentDftPath)

                    Dim batchUnifiedResult As UnifiedDimensioningResult =
                        Await StaComInvoker.Run(Function()
                                                    Dim batchUnifiedEngine As New UnifiedDimensioningEngineV1(AddressOf AppendDimensionLog)
                                                    Return batchUnifiedEngine.Run(currentDftPath)
                                                End Function).ConfigureAwait(True)

                    AppendDimensionLog("")
                    AppendDimensionLog("[UNIDIM][SUMMARY][DOC]")
                    AppendDimensionLog("DFT=" & batchUnifiedResult.DftPath)
                    AppendDimensionLog("SheetsProcessed=" & batchUnifiedResult.SheetsProcessed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsDetected=" & batchUnifiedResult.ViewsDetected.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsSelected=" & batchUnifiedResult.ViewsSelected.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("CandidatesGenerated=" & batchUnifiedResult.CandidatesGenerated.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("CandidatesAfterDedup=" & batchUnifiedResult.CandidatesAfterDedup.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Created=" & batchUnifiedResult.DimensionsCreated.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Connected=" & batchUnifiedResult.DimensionsConnected.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("FloatingVisible=" & batchUnifiedResult.DimensionsFloatingVisible.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Deleted=" & batchUnifiedResult.DimensionsDeleted.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Failed=" & batchUnifiedResult.DimensionsFailed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DuplicatesDroppedPre=" & batchUnifiedResult.DuplicatesDroppedPre.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DuplicatesDroppedPost=" & batchUnifiedResult.DuplicatesDroppedPost.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("FlatDetected=" & batchUnifiedResult.FlatDetected.ToString())
                    AppendDimensionLog("FlatPrimaryView=" & batchUnifiedResult.FlatPrimaryViewName)
                    If Not String.IsNullOrWhiteSpace(batchUnifiedResult.FlatFailedReason) Then
                        AppendDimensionLog("[UNIDIM][FLAT][FAILED_REASON] " & batchUnifiedResult.FlatFailedReason)
                    End If

                    For Each viewSummary In batchUnifiedResult.ViewSummaries.OrderBy(Function(v) v.ViewIndex)
                        AppendDimensionLog("[UNIDIM][SUMMARY][VIEW] " &
                                           viewSummary.ViewIndex.ToString(CultureInfo.InvariantCulture) & " - " &
                                           viewSummary.ViewName &
                                           " role=" & viewSummary.Role &
                                           " score=" & viewSummary.Score.ToString(CultureInfo.InvariantCulture) &
                                           " flat=" & viewSummary.IsFlatLikely.ToString() &
                                           " created=" & viewSummary.Created.ToString(CultureInfo.InvariantCulture) &
                                           " connected=" & viewSummary.Connected.ToString(CultureInfo.InvariantCulture) &
                                           " failed=" & viewSummary.Failed.ToString(CultureInfo.InvariantCulture))
                    Next

                    SetProgress(90, "Motor Unico V1 guardando informe")
                    If batchUnifiedResult.Success OrElse batchUnifiedResult.DimensionsCreated > 0 Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Next

                SetProgress(100, "Motor Unico V1 por lote terminado")
                OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            Catch ex As Exception
                AppendDimensionLog("[UNIDIM][FAIL] " & ex.Message)
                SetProgress(100, "Motor Unico V1 con error")
                MessageBox.Show(Me, ex.Message, "Motor Unico V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                EndProgressOperation()
                SetCleanDimensioningButtonsEnabled(True)
            End Try
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[UNIDIM][WARN] Selecciona un DFT valido para acotar.")
            Return
        End If

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(1)
        BeginProgressItem(1, 1, dftPath, logStart:=False)
        SetProgress(10, "Motor Unico V1 inspeccionando DFT")
        AppendDimensionLog("[UNIDIM][START] " & dftPath)

        Try
            Dim unifiedResult As UnifiedDimensioningResult =
                Await StaComInvoker.Run(Function()
                                            Dim engine As New UnifiedDimensioningEngineV1(AddressOf AppendDimensionLog)
                                            Return engine.Run(dftPath)
                                        End Function).ConfigureAwait(True)

            AppendDimensionLog("")
            AppendDimensionLog("[UNIDIM][SUMMARY][DOC]")
            AppendDimensionLog("DFT=" & unifiedResult.DftPath)
            AppendDimensionLog("SheetsProcessed=" & unifiedResult.SheetsProcessed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsDetected=" & unifiedResult.ViewsDetected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsSelected=" & unifiedResult.ViewsSelected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("CandidatesGenerated=" & unifiedResult.CandidatesGenerated.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("CandidatesAfterDedup=" & unifiedResult.CandidatesAfterDedup.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Created=" & unifiedResult.DimensionsCreated.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Connected=" & unifiedResult.DimensionsConnected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("FloatingVisible=" & unifiedResult.DimensionsFloatingVisible.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Deleted=" & unifiedResult.DimensionsDeleted.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Failed=" & unifiedResult.DimensionsFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DuplicatesDroppedPre=" & unifiedResult.DuplicatesDroppedPre.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DuplicatesDroppedPost=" & unifiedResult.DuplicatesDroppedPost.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("FlatDetected=" & unifiedResult.FlatDetected.ToString())
            AppendDimensionLog("FlatPrimaryView=" & unifiedResult.FlatPrimaryViewName)
            If Not String.IsNullOrWhiteSpace(unifiedResult.FlatFailedReason) Then
                AppendDimensionLog("[UNIDIM][FLAT][FAILED_REASON] " & unifiedResult.FlatFailedReason)
            End If

            For Each viewSummary In unifiedResult.ViewSummaries.OrderBy(Function(v) v.ViewIndex)
                AppendDimensionLog("[UNIDIM][SUMMARY][VIEW] " &
                                   viewSummary.ViewIndex.ToString(CultureInfo.InvariantCulture) & " - " &
                                   viewSummary.ViewName &
                                   " role=" & viewSummary.Role &
                                   " score=" & viewSummary.Score.ToString(CultureInfo.InvariantCulture) &
                                   " flat=" & viewSummary.IsFlatLikely.ToString() &
                                   " created=" & viewSummary.Created.ToString(CultureInfo.InvariantCulture) &
                                   " connected=" & viewSummary.Connected.ToString(CultureInfo.InvariantCulture) &
                                   " failed=" & viewSummary.Failed.ToString(CultureInfo.InvariantCulture))
            Next

            SetProgress(90, "Motor Unico V1 guardando informe")
            OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)

            SetProgress(100, If(unifiedResult.Success, "Motor Unico V1 terminado", "Motor Unico V1 terminado con incidencias"))
            MessageBox.Show(Me,
                            "Motor Unico V1 finalizado." & Environment.NewLine &
                            "Conectadas: " & unifiedResult.DimensionsConnected.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Visibles flotantes: " & unifiedResult.DimensionsFloatingVisible.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Informe: " & unifiedResult.ReportPath,
                            "Motor Unico V1",
                            MessageBoxButtons.OK,
                            If(unifiedResult.Success, MessageBoxIcon.Information, MessageBoxIcon.Warning))
        Catch ex As Exception
            AppendDimensionLog("[UNIDIM][FAIL] " & ex.Message)
            SetProgress(100, "Motor Unico V1 con error")
            MessageBox.Show(Me, ex.Message, "Motor Unico V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnRunCleanDimensioningV1_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("clean_dim", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("CLEAN_DIM_UI", "acotar")
        If dftPaths.Count > 0 Then
            SetCleanDimensioningButtonsEnabled(False)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)
            AppendDimensionBatchHeader("CLEAN_DIM_UI", dftPaths)

            Try
                Dim lastSuccessfulDftPath As String = String.Empty
                For index As Integer = 0 To dftPaths.Count - 1
                    Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)

                    BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                    SetProgress(10, "Clean DIM V1 inspeccionando vistas")
                    AppendDimensionLog("[CLEAN_DIM_UI][START] " & currentDftPath)

                    Dim batchInspectResult As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunCleanDimensioningInspect(currentDftPath)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchInspectResult, "Inspeccion Clean DIM V1")

                    Dim batchRawSelection As String = Microsoft.VisualBasic.Interaction.InputBox(
                        batchInspectResult.PromptText,
                        "Clean DIM V1 - seleccionar vistas",
                        "all-no-iso")
                    If String.IsNullOrWhiteSpace(batchRawSelection) Then
                        AppendDimensionLog("[CLEAN_DIM_UI][CANCEL] Seleccion vacia o cancelada.")
                        Exit For
                    End If

                    SetProgress(35, "Clean DIM V1 generando estudio")
                    Dim batchStudyResult As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunCleanDimensioningStudy(currentDftPath, batchRawSelection)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchStudyResult, "Estudio Clean DIM V1")

                    Dim batchConfirmMessage As String =
                        "Estudio generado:" & Environment.NewLine &
                        batchStudyResult.StudyPath & Environment.NewLine & Environment.NewLine &
                        "Vistas seleccionadas: " & batchStudyResult.SelectedViewCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                        "Cotas candidatas: " & batchStudyResult.CandidateCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine & Environment.NewLine &
                        "Deseas ejecutar el dimensionamiento de estas vistas?"
                    If MessageBox.Show(Me,
                                       batchConfirmMessage,
                                       "Clean DIM V1 - confirmar creacion de cotas",
                                       MessageBoxButtons.YesNo,
                                       MessageBoxIcon.Question,
                                       MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then
                        AppendDimensionLog("[CLEAN_DIM_UI][CANCEL] Estudio generado, ejecucion cancelada por usuario.")
                        Continue For
                    End If

                    SetProgress(65, "Clean DIM V1 creando cotas")
                    Dim batchExecResult As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunCleanDimensioningExecute(currentDftPath, batchRawSelection)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchExecResult, "Ejecucion Clean DIM V1")

                    SetProgress(95, "Clean DIM V1 guardando log")
                    SaveLogNearDft(currentDftPath, "_clean_dim_v1.txt", txtDimensionLog.Text, "[CLEAN_DIM_UI][SAVE_LOG]")
                    If batchExecResult.CreatedCount > 0 OrElse batchExecResult.Success Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Next

                SetProgress(100, "Clean DIM V1 por lote terminado")
                OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            Catch ex As Exception
                AppendDimensionLog("[CLEAN_DIM_UI][FAIL] " & ex.Message)
                SetProgress(100, "Clean DIM V1 terminado con error")
                MessageBox.Show(Me, ex.Message, "Clean DIM V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                EndProgressOperation()
                SetCleanDimensioningButtonsEnabled(True)
            End Try
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[CLEAN_DIM_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(1)
        BeginProgressItem(1, 1, dftPath, logStart:=False)
        SetProgress(10, "Clean DIM V1 inspeccionando vistas")
        AppendDimensionLog("[CLEAN_DIM_UI][START] " & dftPath)

        Try
            Dim inspectResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunCleanDimensioningInspect(dftPath)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(inspectResult, "Inspección Clean DIM V1")

            Dim rawSelection As String = Microsoft.VisualBasic.Interaction.InputBox(
                inspectResult.PromptText,
                "Clean DIM V1 - seleccionar vistas",
                "all-no-iso")
            If String.IsNullOrWhiteSpace(rawSelection) Then
                AppendDimensionLog("[CLEAN_DIM_UI][CANCEL] Selección vacía o cancelada.")
                SetProgress(100, "Clean DIM V1 cancelado")
                Return
            End If

            SetProgress(35, "Clean DIM V1 generando estudio")
            Dim studyResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunCleanDimensioningStudy(dftPath, rawSelection)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(studyResult, "Estudio Clean DIM V1")

            Dim confirmMessage As String =
                "Estudio generado:" & Environment.NewLine &
                studyResult.StudyPath & Environment.NewLine & Environment.NewLine &
                "Vistas seleccionadas: " & studyResult.SelectedViewCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                "Cotas candidatas: " & studyResult.CandidateCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine & Environment.NewLine &
                "¿Deseas ejecutar el dimensionamiento de estas vistas?"
            If MessageBox.Show(Me,
                               confirmMessage,
                               "Clean DIM V1 - confirmar creación de cotas",
                               MessageBoxButtons.YesNo,
                               MessageBoxIcon.Question,
                               MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then
                AppendDimensionLog("[CLEAN_DIM_UI][CANCEL] Estudio generado, ejecución cancelada por usuario.")
                SetProgress(100, "Clean DIM V1 estudio generado")
                OpenOutputLocation(studyResult.StudyPath, AddressOf AppendDimensionLog)
                Return
            End If

            SetProgress(65, "Clean DIM V1 creando cotas")
            Dim execResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunCleanDimensioningExecute(dftPath, rawSelection)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(execResult, "Ejecución Clean DIM V1")

            SetProgress(95, "Clean DIM V1 guardando log")
            SaveLogNearDft(dftPath, "_clean_dim_v1.txt", txtDimensionLog.Text, "[CLEAN_DIM_UI][SAVE_LOG]")
            OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)

            SetProgress(100,
                        If(execResult.FailedCount = 0,
                           "Clean DIM V1 terminado",
                           "Clean DIM V1 terminado con fallos"))
            MessageBox.Show(Me,
                            "Clean DIM V1 finalizado." & Environment.NewLine &
                            "Cotas creadas: " & execResult.CreatedCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Fallos: " & execResult.FailedCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Informe: " & execResult.ExecutionPath,
                            "Clean DIM V1",
                            MessageBoxButtons.OK,
                            If(execResult.FailedCount = 0, MessageBoxIcon.Information, MessageBoxIcon.Warning))
        Catch ex As Exception
            AppendDimensionLog("[CLEAN_DIM_UI][FAIL] " & ex.Message)
            SetProgress(100, "Clean DIM V1 terminado con error")
            MessageBox.Show(Me, ex.Message, "Clean DIM V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnRunHybridDimensioningV1_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("hybrid_dim", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("HYBRID_DIM_UI", "acotar")
        If dftPaths.Count > 0 Then
            SetCleanDimensioningButtonsEnabled(False)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)
            AppendDimensionBatchHeader("HYBRID_DIM_UI", dftPaths)

            Try
                Dim lastSuccessfulDftPath As String = String.Empty
                For index As Integer = 0 To dftPaths.Count - 1
                    Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)

                    BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                    SetProgress(10, "Hybrid DIM V1 inspeccionando vistas")
                    AppendDimensionLog("[HYBRID_DIM_UI][START] " & currentDftPath)

                    Dim batchInspectResultHybrid As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunHybridDimensioningInspect(currentDftPath)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchInspectResultHybrid, "Inspeccion Hybrid DIM V1")

                    Dim batchRawSelectionHybrid As String = Microsoft.VisualBasic.Interaction.InputBox(
                        batchInspectResultHybrid.PromptText,
                        "Hybrid DIM V1 - seleccionar vistas",
                        "all-no-iso")
                    If String.IsNullOrWhiteSpace(batchRawSelectionHybrid) Then
                        AppendDimensionLog("[HYBRID_DIM_UI][CANCEL] Seleccion vacia o cancelada.")
                        Exit For
                    End If

                    SetProgress(35, "Hybrid DIM V1 generando estudio")
                    Dim batchStudyResultHybrid As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunHybridDimensioningStudy(currentDftPath, batchRawSelectionHybrid)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchStudyResultHybrid, "Estudio Hybrid DIM V1")

                    Dim batchConfirmMessageHybrid As String =
                        "Estudio generado:" & Environment.NewLine &
                        batchStudyResultHybrid.StudyPath & Environment.NewLine & Environment.NewLine &
                        "Vistas seleccionadas: " & batchStudyResultHybrid.SelectedViewCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                        "Cotas candidatas: " & batchStudyResultHybrid.CandidateCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine & Environment.NewLine &
                        "Deseas ejecutar el dimensionamiento hibrido?"
                    If MessageBox.Show(Me,
                                       batchConfirmMessageHybrid,
                                       "Hybrid DIM V1 - confirmar creacion de cotas",
                                       MessageBoxButtons.YesNo,
                                       MessageBoxIcon.Question,
                                       MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then
                        AppendDimensionLog("[HYBRID_DIM_UI][CANCEL] Estudio generado, ejecucion cancelada por usuario.")
                        Continue For
                    End If

                    SetProgress(65, "Hybrid DIM V1 creando cotas")
                    Dim batchExecResultHybrid As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunHybridDimensioningExecute(currentDftPath, batchRawSelectionHybrid)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchExecResultHybrid, "Ejecucion Hybrid DIM V1")

                    SetProgress(95, "Hybrid DIM V1 guardando log")
                    SaveLogNearDft(currentDftPath, "_hybrid_dim_v1.txt", txtDimensionLog.Text, "[HYBRID_DIM_UI][SAVE_LOG]")
                    If batchExecResultHybrid.CreatedCount > 0 OrElse batchExecResultHybrid.Success Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Next

                SetProgress(100, "Hybrid DIM V1 por lote terminado")
                OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            Catch ex As Exception
                AppendDimensionLog("[HYBRID_DIM_UI][FAIL] " & ex.Message)
                SetProgress(100, "Hybrid DIM V1 terminado con error")
                MessageBox.Show(Me, ex.Message, "Hybrid DIM V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                EndProgressOperation()
                SetCleanDimensioningButtonsEnabled(True)
            End Try
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[HYBRID_DIM_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(1)
        BeginProgressItem(1, 1, dftPath, logStart:=False)
        SetProgress(10, "Hybrid DIM V1 inspeccionando vistas")
        AppendDimensionLog("[HYBRID_DIM_UI][START] " & dftPath)

        Try
            Dim inspectResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunHybridDimensioningInspect(dftPath)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(inspectResult, "Inspección Hybrid DIM V1")

            Dim rawSelection As String = Microsoft.VisualBasic.Interaction.InputBox(
                inspectResult.PromptText,
                "Hybrid DIM V1 - seleccionar vistas",
                "all-no-iso")
            If String.IsNullOrWhiteSpace(rawSelection) Then
                AppendDimensionLog("[HYBRID_DIM_UI][CANCEL] Selección vacía o cancelada.")
                SetProgress(100, "Hybrid DIM V1 cancelado")
                Return
            End If

            SetProgress(35, "Hybrid DIM V1 generando estudio")
            Dim studyResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunHybridDimensioningStudy(dftPath, rawSelection)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(studyResult, "Estudio Hybrid DIM V1")

            Dim confirmMessage As String =
                "Estudio generado:" & Environment.NewLine &
                studyResult.StudyPath & Environment.NewLine & Environment.NewLine &
                "Vistas seleccionadas: " & studyResult.SelectedViewCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                "Cotas candidatas: " & studyResult.CandidateCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine & Environment.NewLine &
                "¿Deseas ejecutar el dimensionamiento híbrido?"
            If MessageBox.Show(Me,
                               confirmMessage,
                               "Hybrid DIM V1 - confirmar creación de cotas",
                               MessageBoxButtons.YesNo,
                               MessageBoxIcon.Question,
                               MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then
                AppendDimensionLog("[HYBRID_DIM_UI][CANCEL] Estudio generado, ejecución cancelada por usuario.")
                SetProgress(100, "Hybrid DIM V1 estudio generado")
                OpenOutputLocation(studyResult.StudyPath, AddressOf AppendDimensionLog)
                Return
            End If

            SetProgress(65, "Hybrid DIM V1 creando cotas")
            Dim execResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunHybridDimensioningExecute(dftPath, rawSelection)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(execResult, "Ejecución Hybrid DIM V1")

            SetProgress(95, "Hybrid DIM V1 guardando log")
            SaveLogNearDft(dftPath, "_hybrid_dim_v1.txt", txtDimensionLog.Text, "[HYBRID_DIM_UI][SAVE_LOG]")
            OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)

            SetProgress(100,
                        If(execResult.FailedCount = 0,
                           "Hybrid DIM V1 terminado",
                           "Hybrid DIM V1 terminado con fallos"))
            MessageBox.Show(Me,
                            "Hybrid DIM V1 finalizado." & Environment.NewLine &
                            "Cotas creadas: " & execResult.CreatedCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Fallos: " & execResult.FailedCount.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Informe: " & execResult.ExecutionPath,
                            "Hybrid DIM V1",
                            MessageBoxButtons.OK,
                            If(execResult.FailedCount = 0, MessageBoxIcon.Information, MessageBoxIcon.Warning))
        Catch ex As Exception
            AppendDimensionLog("[HYBRID_DIM_UI][FAIL] " & ex.Message)
            SetProgress(100, "Hybrid DIM V1 terminado con error")
            MessageBox.Show(Me, ex.Message, "Hybrid DIM V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnPreviewCleanDimensioningV1_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("clean_dim_preview", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("CLEAN_DIM_PREVIEW", "planificar")
        If dftPaths.Count > 0 Then
            SetCleanDimensioningButtonsEnabled(False)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)
            AppendDimensionBatchHeader("CLEAN_DIM_PREVIEW", dftPaths)

            Try
                Dim lastSuccessfulDftPath As String = String.Empty
                For index As Integer = 0 To dftPaths.Count - 1
                    Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)

                    BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                    SetProgress(10, "Clean DIM V1 inspeccionando vistas")
                    AppendDimensionLog("[CLEAN_DIM_PREVIEW][START] " & currentDftPath)

                    Dim batchInspectResultPreview As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunCleanDimensioningInspect(currentDftPath)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchInspectResultPreview, "Inspeccion Clean DIM V1")

                    Dim batchRawSelectionPreview As String = Microsoft.VisualBasic.Interaction.InputBox(
                        batchInspectResultPreview.PromptText,
                        "Clean DIM V1 - seleccionar vistas para planificar",
                        "all-no-iso")
                    If String.IsNullOrWhiteSpace(batchRawSelectionPreview) Then
                        AppendDimensionLog("[CLEAN_DIM_PREVIEW][CANCEL] Seleccion vacia o cancelada.")
                        Exit For
                    End If

                    SetProgress(55, "Clean DIM V1 generando planificacion")
                    Dim batchStudyResultPreview As CleanDimensioningRunResult =
                        Await StaComInvoker.Run(Function() RunCleanDimensioningStudy(currentDftPath, batchRawSelectionPreview)).ConfigureAwait(True)
                    AppendCleanDimensioningSummary(batchStudyResultPreview, "Planificacion Clean DIM V1")

                    SetProgress(90, "Guardando log de planificacion")
                    SaveLogNearDft(currentDftPath, "_clean_dim_preview.txt", txtDimensionLog.Text, "[CLEAN_DIM_PREVIEW][SAVE_LOG]")
                    lastSuccessfulDftPath = currentDftPath
                Next

                SetProgress(100, "Planificacion Clean DIM por lote terminada")
                OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            Catch ex As Exception
                AppendDimensionLog("[CLEAN_DIM_PREVIEW][FAIL] " & ex.Message)
                SetProgress(100, "Planificacion Clean DIM con error")
                MessageBox.Show(Me, ex.Message, "Planificacion Clean DIM V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                EndProgressOperation()
                SetCleanDimensioningButtonsEnabled(True)
            End Try
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[CLEAN_DIM_PREVIEW][WARN] Selecciona un DFT válido para planificar.")
            Return
        End If

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(1)
        BeginProgressItem(1, 1, dftPath, logStart:=False)
        SetProgress(10, "Clean DIM V1 inspeccionando vistas")
        AppendDimensionLog("[CLEAN_DIM_PREVIEW][START] " & dftPath)

        Try
            Dim inspectResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunCleanDimensioningInspect(dftPath)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(inspectResult, "Inspección Clean DIM V1")

            Dim rawSelection As String = Microsoft.VisualBasic.Interaction.InputBox(
                inspectResult.PromptText,
                "Clean DIM V1 - seleccionar vistas para planificar",
                "all-no-iso")
            If String.IsNullOrWhiteSpace(rawSelection) Then
                AppendDimensionLog("[CLEAN_DIM_PREVIEW][CANCEL] Selección vacía o cancelada.")
                SetProgress(100, "Preview Clean DIM cancelado")
                Return
            End If

            SetProgress(55, "Clean DIM V1 generando planificación")
            Dim studyResult As CleanDimensioningRunResult =
                Await StaComInvoker.Run(Function() RunCleanDimensioningStudy(dftPath, rawSelection)).ConfigureAwait(True)
            AppendCleanDimensioningSummary(studyResult, "Planificación Clean DIM V1")

            SetProgress(90, "Guardando log de planificación")
            SaveLogNearDft(dftPath, "_clean_dim_preview.txt", txtDimensionLog.Text, "[CLEAN_DIM_PREVIEW][SAVE_LOG]")
            OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)

            SetProgress(100, "Planificación Clean DIM terminada")
        Catch ex As Exception
            AppendDimensionLog("[CLEAN_DIM_PREVIEW][FAIL] " & ex.Message)
            SetProgress(100, "Planificación Clean DIM con error")
            MessageBox.Show(Me, ex.Message, "Planificación Clean DIM V1", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnDeleteDraftDimensions_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dim_delete", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIM_DELETE", "borrar cotas")
        If dftPaths.Count = 0 Then
            Dim singlePath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)
            If String.IsNullOrWhiteSpace(singlePath) OrElse Not File.Exists(singlePath) Then
                Return
            End If
            dftPaths = New List(Of String) From {singlePath}
        Else
            AppendDimensionBatchHeader("DIM_DELETE", dftPaths)
            Dim preparedPaths As New List(Of String)(dftPaths.Count)
            For Each dftPath In dftPaths
                preparedPaths.Add(PrepareDimensionDftForSession(dftPath, AddressOf AppendDimensionLog))
            Next
            dftPaths = preparedPaths
        End If

        If Not ConfirmDeleteDimensions(dftPaths) Then
            AppendDimensionLog("[DIM_DELETE][CANCEL] Operación cancelada por usuario.")
            Return
        End If

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(dftPaths.Count)

        Dim lastSuccessfulDftPath As String = String.Empty
        Dim successCount As Integer = 0

        Try
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath As String = dftPaths(index)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Abriendo DFT para borrar cotas")
                AppendDimensionLog("[DIM_DELETE][START] " & currentDftPath)

                Dim deleteResult As DraftDimensionDeletionResult =
                    Await StaComInvoker.Run(Function() DeleteAllDimensionsFromDraft(currentDftPath)).ConfigureAwait(True)

                AppendDimensionLog("")
                AppendDimensionLog("[DIM_DELETE][SUMMARY]")
                AppendDimensionLog("DFT=" & currentDftPath)
                AppendDimensionLog("SheetsVisited=" & deleteResult.SheetsVisited.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DimensionsFound=" & deleteResult.DimensionsFound.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DimensionsDeleted=" & deleteResult.DimensionsDeleted.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Success=" & deleteResult.Success.ToString())
                If deleteResult.Errors.Count > 0 Then
                    For Each errorMessage As String In deleteResult.Errors
                        AppendDimensionLog("Error=" & errorMessage)
                    Next
                End If

                Dim logSegment As String = txtDimensionLog.Text.Substring(Math.Max(0, Math.Min(logStartIndex, txtDimensionLog.TextLength)))
                SaveLogNearDft(currentDftPath, "_delete_dimensions.txt", logSegment, "[DIM_DELETE][SAVE_LOG]")

                If deleteResult.Success Then
                    successCount += 1
                    lastSuccessfulDftPath = currentDftPath
                End If
            Next

            AppendDimensionLog("")
            AppendDimensionLog(String.Format(CultureInfo.InvariantCulture, "[DIM_DELETE][BATCH][SUMMARY] OK={0} TOTAL={1}", successCount, dftPaths.Count))
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            SetProgress(100, If(successCount = dftPaths.Count, "Borrado de cotas terminado", "Borrado de cotas con incidencias"))
        Catch ex As Exception
            AppendDimensionLog("[DIM_DELETE][FAIL] " & ex.Message)
            SetProgress(100, "Borrado de cotas con error")
            MessageBox.Show(Me, ex.Message, "Borrar cotas", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Function ConfirmDeleteDimensions(dftPaths As IList(Of String)) As Boolean
        If dftPaths Is Nothing OrElse dftPaths.Count = 0 Then Return False

        Dim message As New StringBuilder()
        If dftPaths.Count = 1 Then
            message.AppendLine("Se van a borrar las cotas de todas las hojas del DFT:")
            message.AppendLine(dftPaths(0))
        Else
            message.AppendLine(String.Format(CultureInfo.InvariantCulture,
                                             "Se van a borrar las cotas de todas las hojas de {0} DFT:",
                                             dftPaths.Count))
            Dim previewCount As Integer = Math.Min(dftPaths.Count, 8)
            For i As Integer = 0 To previewCount - 1
                message.AppendLine(" - " & dftPaths(i))
            Next
            If dftPaths.Count > previewCount Then
                message.AppendLine(String.Format(CultureInfo.InvariantCulture,
                                                 " ... y {0} más",
                                                 dftPaths.Count - previewCount))
            End If
        End If
        message.AppendLine()
        message.Append("¿Deseas continuar?")

        Return MessageBox.Show(Me,
                               message.ToString(),
                               "Borrar cotas",
                               MessageBoxButtons.YesNo,
                               MessageBoxIcon.Warning,
                               MessageBoxDefaultButton.Button2) = DialogResult.Yes
    End Function

    Private Function RunCleanDimensioningInspect(dftPath As String) As CleanDimensioningRunResult
        Return RunCleanDimensioningWithDraft(dftPath,
            Function(draft)
                Dim engine As New CleanDimensioningEngineV1(AddressOf AppendDimensionLog)
                Dim views = engine.InspectDrawingViewsForDimensioning(draft)
                Return New CleanDimensioningRunResult With {
                    .Success = True,
                    .Reason = "inspect_completed",
                    .ViewCount = views.Count,
                    .Views = views,
                    .PromptText = engine.BuildPromptText(views)
                }
            End Function)
    End Function

    Private Function RunCleanDimensioningStudy(dftPath As String, rawSelection As String) As CleanDimensioningRunResult
        Return RunCleanDimensioningWithDraft(dftPath,
            Function(draft)
                Dim engine As New CleanDimensioningEngineV1(AddressOf AppendDimensionLog)
                Return engine.BuildDimensioningGeometryStudy(draft, rawSelection, GetCleanDimensioningOutputFolder(dftPath))
            End Function)
    End Function

    Private Function RunCleanDimensioningExecute(dftPath As String, rawSelection As String) As CleanDimensioningRunResult
        Return RunCleanDimensioningWithDraft(dftPath,
            Function(draft)
                Dim engine As New CleanDimensioningEngineV1(AddressOf AppendDimensionLog)
                Return engine.ExecuteConfirmedDimensioningPlan(draft, rawSelection, GetCleanDimensioningOutputFolder(dftPath))
            End Function)
    End Function

    Private Function RunHybridDimensioningInspect(dftPath As String) As CleanDimensioningRunResult
        Return RunCleanDimensioningWithDraft(dftPath,
            Function(draft)
                Dim engine = CreateHybridDimensioningEngine()
                Dim views = engine.InspectDrawingViewsForDimensioning(draft)
                Return New CleanDimensioningRunResult With {
                    .Success = True,
                    .Reason = "inspect_completed",
                    .ViewCount = views.Count,
                    .Views = views,
                    .PromptText = engine.BuildPromptText(views)
                }
            End Function)
    End Function

    Private Function RunHybridDimensioningStudy(dftPath As String, rawSelection As String) As CleanDimensioningRunResult
        Return RunCleanDimensioningWithDraft(dftPath,
            Function(draft)
                Dim engine = CreateHybridDimensioningEngine()
                Return engine.BuildDimensioningGeometryStudy(draft, rawSelection, GetCleanDimensioningOutputFolder(dftPath))
            End Function)
    End Function

    Private Function RunHybridDimensioningExecute(dftPath As String, rawSelection As String) As CleanDimensioningRunResult
        Return RunCleanDimensioningWithDraft(dftPath,
            Function(draft)
                Dim engine = CreateHybridDimensioningEngine()
                Return engine.ExecuteConfirmedDimensioningPlan(draft, rawSelection, GetCleanDimensioningOutputFolder(dftPath))
            End Function)
    End Function

    Private Function RunSdkDimensionMethodLabSuite() As SdkDimensionMethodSuiteResult
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            Throw New InvalidOperationException("Selecciona al menos un DFT valido antes de lanzar el laboratorio SDK.")
        End If

        Dim preparedPaths As New List(Of String)(dftPaths.Count)
        For Each dftPath In dftPaths
            preparedPaths.Add(PrepareDimensionDftForSession(dftPath, AddressOf AppendDimensionLog))
        Next

        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim runner As New SdkDimensionMethodTestRunner(logger)
        Return runner.RunConfiguredSuite(preparedPaths)
    End Function

    Private Function RunIntersectionGeometryStudySuite() As IntersectionStudySuiteResult
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            Throw New InvalidOperationException("Selecciona al menos un DFT valido antes de lanzar el estudio de intersecciones.")
        End If

        Dim preparedPaths As New List(Of String)(dftPaths.Count)
        For Each dftPath In dftPaths
            preparedPaths.Add(PrepareDimensionDftForSession(dftPath, AddressOf AppendDimensionLog))
        Next

        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim runner As New DrawingViewIntersectionStudyRunner(logger)
        Return runner.RunConfiguredStudy(preparedPaths)
    End Function

    Private Function RunPhase1DimensionMatrixSuite() As Phase1DimensionMatrixRunResult
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            Throw New InvalidOperationException("Selecciona al menos un DFT valido antes de ejecutar Matriz Fase 1.")
        End If

        Dim suite As New Phase1DimensionMatrixRunResult()
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        logger.Log("[PHASE1][START] Suite iniciada en hilo STA.")

        For Each dftPath In dftPaths
            logger.Log("[PHASE1][START] Origen=" & dftPath)
            Dim copyPath = MasterOutputPathService.CopySourceToSession(dftPath)
            logger.Log("[PHASE1][START] Copia sesion=" & copyPath)

            Dim docResult = RunPhase1WithDraft(copyPath,
                Function(draft)
                    logger.Log("[PHASE1][START] Motor Matriz Fase 1...")
                    Dim engine As New Phase1DimensionMatrixEngine(logger)
                    Dim result = engine.Run(draft, copyPath)
                    result.DftOriginal = dftPath
                    result.SequenceNumber = -1
                    result.OutputFolder = MasterOutputPathService.GetSessionFolder()
                    result.ReportPath = Phase1DimensionMatrixReportWriter.WriteDocumentReport(result)
                    Return result
                End Function,
                Sub(message) logger.Log(message))
            suite.Documents.Add(docResult)
        Next

        suite.Success = suite.Documents.All(Function(d) d.Processed)
        Return suite
    End Function

    Private Function RunPhase1WithDraft(dftPath As String,
                                        work As Func(Of DraftDocument, Phase1DimensionDocumentResult),
                                        Optional log As Action(Of String) = Nothing) As Phase1DimensionDocumentResult
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        Dim writeLog As Action(Of String) =
            Sub(message)
                If log Is Nothing OrElse String.IsNullOrWhiteSpace(message) Then Return
                Try
                    log(message)
                Catch
                End Try
            End Sub

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim createdApp As Boolean = False
        Dim draft As DraftDocument = Nothing

        Try
            writeLog("[PHASE1][SE] Preparando DraftDocument...")
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                dftPath, app, draftObj, createdApp, writeLog, activate:=True, visible:=True, allowFileNameMatch:=False) Then
                Throw New InvalidOperationException("No se pudo abrir el DFT en Solid Edge: " & dftPath)
            End If

            draft = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento seleccionado no es DraftDocument.")
            writeLog("[PHASE1][SE] DraftDocument listo.")
            Return work(draft)
        Finally
            Try
                If draft IsNot Nothing Then draft.Activate()
            Catch
            End Try
            Try
                If createdApp AndAlso app IsNot Nothing Then CallByName(app, "Quit", CallType.Method)
            Catch
            End Try
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Private Function ConfirmPostViewsPipeline(dftPath As String) As Boolean
        Dim fileLabel As String = If(String.IsNullOrWhiteSpace(dftPath), "(sin ruta)", Path.GetFileName(dftPath))
        Dim message As String =
            "Vistas creadas correctamente en:" & Environment.NewLine &
            fileLabel & Environment.NewLine & Environment.NewLine &
            "¿Continuar con el proceso completo?" & Environment.NewLine &
            "  • Acotación (Matriz Fase 1)" & Environment.NewLine &
            "  • Propiedades PART LIST" & Environment.NewLine &
            "  • Cajetín"

        Return MessageBox.Show(Me, message, "Continuar después de vistas", MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes
    End Function

    ''' <summary>Tras vistas: ejecuta Fase 1 + PART LIST + cajetín. En batchMode no pregunta ni abre cada DFT.</summary>
    Private Function TryRunPostViewsPipeline(dftPath As String,
                                           modelPath As String,
                                           log As Action(Of String),
                                           Optional batchMode As Boolean = False) As Boolean
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return False
        Dim writeLog As Action(Of String) = If(log, AddressOf AppendLog)

        If Not batchMode AndAlso Not ConfirmPostViewsPipeline(dftPath) Then
            writeLog("[POST_VIEWS][SKIP] Usuario eligió no continuar con acotación y metadatos.")
            Return False
        End If

        If batchMode Then
            writeLog("[POST_VIEWS][BATCH] Continuación automática (sin diálogo) para " & Path.GetFileName(dftPath))
        End If

        writeLog("[POST_VIEWS][START] Pipeline: vistas OK → Fase 1 + PART LIST + cajetín")
        writeLog("[POST_VIEWS][DFT] " & dftPath)

        SetSelectedDimensionDftPaths(New String() {dftPath})
        SyncMetadataDftPathFromWorkspace(dftPath)
        ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)

        Dim workingPath As String = PrepareDimensionDftForSession(dftPath, writeLog)
        Dim metadataInput As DrawingMetadataInput = BuildMetadataFromUi()
        Dim fallbackModelPath As String = modelPath
        If String.IsNullOrWhiteSpace(fallbackModelPath) OrElse Not File.Exists(fallbackModelPath) Then
            fallbackModelPath = GetPreferredMetadataModelPath()
        End If

        Dim pipelineOk As Boolean = StaComInvoker.RunSynchronously(
            Function()
                Dim phaseLogger As New AppLogger(Sub(m) writeLog(m))
                Dim docResult = RunPhase1WithDraft(workingPath,
                    Function(draft)
                        writeLog("[POST_VIEWS][PHASE1] Iniciando Matriz Fase 1...")
                        Dim engine As New Phase1DimensionMatrixEngine(phaseLogger)
                        Return engine.Run(draft, workingPath)
                    End Function,
                    writeLog)

                If docResult Is Nothing OrElse Not docResult.Processed Then
                    writeLog("[POST_VIEWS][PHASE1][WARN] La acotación no finalizó correctamente.")
                    Return False
                End If

                writeLog("[POST_VIEWS][PHASE1][OK] accepted=" & docResult.DimensionsAccepted.ToString(CultureInfo.InvariantCulture) &
                         " rejected=" & docResult.DimensionsRejected.ToString(CultureInfo.InvariantCulture))

                writeLog("[POST_VIEWS][METADATA] Aplicando PART LIST y cajetín desde la pestaña Metadatos...")
                Dim metaLogger As New AppLogger(Sub(m) writeLog(m))
                Dim metaOk As Boolean = DrawingMetadataService.ApplyMetadataToDraftAndLinkedModel(
                    workingPath,
                    metadataInput,
                    fallbackModelPath,
                    True,
                    metaLogger)

                If metaOk Then
                    writeLog("[POST_VIEWS][METADATA][OK]")
                Else
                    writeLog("[POST_VIEWS][METADATA][WARN] Revisa el log de metadatos.")
                End If

                Return metaOk
            End Function)

        If pipelineOk Then
            Dim refreshed As DrawingMetadataInput = Nothing
            Dim reloadLogger As New AppLogger(Sub(m) writeLog(m))
            If DrawingMetadataService.TryLoadMetadataFromDraftPath(workingPath, False, reloadLogger, refreshed) AndAlso refreshed IsNot Nothing Then
                ApplyMetadataToUi(refreshed)
            End If
            SaveMetadataMemoryFromUi("post_views_pipeline")
            If Not batchMode Then
                OpenProcessedDraft(workingPath, writeLog)
            End If
            writeLog("[POST_VIEWS][OK] Pipeline completado.")
        Else
            writeLog("[POST_VIEWS][FAIL] Pipeline incompleto.")
        End If

        Return pipelineOk
    End Function

    Private Function CreateHybridDimensioningEngine() As CleanDimensioningEngineV1
        Return New CleanDimensioningEngineV1(AddressOf AppendDimensionLog) With {
            .EnableHybridEnrichment = True,
            .EnableExtendedElementCandidates = True,
            .SmallSideMinimumRaw = 0.00001R,
            .EngineLabel = "Hybrid DIM V1"
        }
    End Function

    Private Function RunCleanDimensioningWithDraft(dftPath As String,
                                                   work As Func(Of DraftDocument, CleanDimensioningRunResult)) As CleanDimensioningRunResult
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        Dim app As SolidEdgeFramework.Application = Nothing
        Dim draft As DraftDocument = Nothing
        Dim openedForCleanDim As Boolean = False
        Dim createdApp As Boolean = False

        Try
            OleMessageFilter.Register()
            Try
                app = CType(Marshal.GetActiveObject("SolidEdge.Application"), SolidEdgeFramework.Application)
            Catch
                Dim appType As Type = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
                If appType Is Nothing Then Throw New InvalidOperationException("Solid Edge no está registrado como SolidEdge.Application.")
                app = CType(Activator.CreateInstance(appType), SolidEdgeFramework.Application)
                createdApp = True
            End Try

            If app Is Nothing Then Throw New InvalidOperationException("No se pudo abrir Solid Edge.")
            Try
                app.Visible = True
            Catch
            End Try

            Dim openDoc As Object = FindOpenDraftDocument(app, dftPath)
            If openDoc Is Nothing Then
                openDoc = app.Documents.Open(dftPath)
                openedForCleanDim = True
            End If

            draft = TryCast(openDoc, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento seleccionado no es DraftDocument.")
            Return work(draft)
        Finally
            Try
                If draft IsNot Nothing Then draft.Activate()
            Catch
            End Try
            Try
                If draft IsNot Nothing AndAlso Marshal.IsComObject(draft) Then Marshal.ReleaseComObject(draft)
            Catch
            End Try
            Try
                If createdApp AndAlso app IsNot Nothing Then app.Quit()
            Catch
            End Try
            Try
                If app IsNot Nothing AndAlso Marshal.IsComObject(app) Then Marshal.ReleaseComObject(app)
            Catch
            End Try
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Private Function FindOpenDraftDocument(app As SolidEdgeFramework.Application, dftPath As String) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(dftPath) Then Return Nothing
        Return SolidEdgeDraftOpener.FindOpenDraftDocument(app, Path.GetFullPath(dftPath), matchFileName:=True)
    End Function

    Private Function GetCleanDimensioningOutputFolder(dftPath As String) As String
        Return MasterOutputPathService.GetSessionFolder()
    End Function

    Private Sub AppendCleanDimensioningSummary(result As CleanDimensioningRunResult, title As String)
        If result Is Nothing Then Return

        AppendDimensionLog("")
        AppendDimensionLog("[CLEAN_DIM_UI][" & title & "]")
        AppendDimensionLog("Reason=" & result.Reason)
        AppendDimensionLog("Views=" & result.ViewCount.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("SelectedViews=" & result.SelectedViewCount.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Candidates=" & result.CandidateCount.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Created=" & result.CreatedCount.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Failed=" & result.FailedCount.ToString(CultureInfo.InvariantCulture))
        If Not String.IsNullOrWhiteSpace(result.StudyPath) Then AppendDimensionLog("Study=" & result.StudyPath)
        If Not String.IsNullOrWhiteSpace(result.SdkMatrixPath) Then AppendDimensionLog("SDKMatrix=" & result.SdkMatrixPath)
        If Not String.IsNullOrWhiteSpace(result.ExecutionPath) Then AppendDimensionLog("Execution=" & result.ExecutionPath)

        If Not String.IsNullOrWhiteSpace(result.PromptText) Then
            AppendDimensionLog("")
            AppendDimensionLog(result.PromptText)
        ElseIf result.Plan IsNot Nothing Then
            AppendDimensionPlanStatistics(result.Plan)
            For Each st In result.Plan.ViewStudies
                If st Is Nothing OrElse st.View Is Nothing Then Continue For
                AppendDimensionLog("VIEW " & st.View.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                                   " - " & st.View.ViewName &
                                   " - " & st.View.RoleCandidate.ToString() &
                                   " candidates=" & st.Candidates.Count.ToString(CultureInfo.InvariantCulture))
            Next
        End If
    End Sub

    Private Sub AppendDimensionPlanStatistics(plan As CleanDimensioningPlan)
        If plan Is Nothing Then Return

        AppendDimensionLog("")
        AppendDimensionLog("[CLEAN_DIM_UI][PLAN_STATS]")
        AppendDimensionLog("SelectedIndexes=" & String.Join(",", plan.SelectedIndexes.Select(Function(i) i.ToString(CultureInfo.InvariantCulture))))
        AppendDimensionLog("ViewsInPlan=" & plan.ViewStudies.Count.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("CandidatesTotal=" & plan.CandidateCount.ToString(CultureInfo.InvariantCulture))

        Dim byKind = plan.ViewStudies.
            Where(Function(st) st IsNot Nothing AndAlso st.Candidates IsNot Nothing).
            SelectMany(Function(st) st.Candidates).
            GroupBy(Function(c) c.Kind).
            OrderBy(Function(g) g.Key.ToString())

        For Each g In byKind
            AppendDimensionLog("KIND " & g.Key.ToString() & "=" & g.Count().ToString(CultureInfo.InvariantCulture))
        Next

        For Each st In plan.ViewStudies
            If st Is Nothing OrElse st.View Is Nothing Then Continue For

            AppendDimensionLog("VIEW_STATS " &
                               st.View.ViewIndex.ToString(CultureInfo.InvariantCulture) & " - " &
                               st.View.ViewName &
                               " role=" & st.View.RoleCandidate.ToString() &
                               " geom[h=" & st.View.HorizontalLinesCount.ToString(CultureInfo.InvariantCulture) &
                               ",v=" & st.View.VerticalLinesCount.ToString(CultureInfo.InvariantCulture) &
                               ",incl=" & st.View.InclinedLinesCount.ToString(CultureInfo.InvariantCulture) &
                               ",cir=" & st.View.CirclesCount.ToString(CultureInfo.InvariantCulture) &
                               ",arc=" & st.View.ArcsCount.ToString(CultureInfo.InvariantCulture) & "]" &
                               " candidates=" & st.Candidates.Count.ToString(CultureInfo.InvariantCulture))

            Dim viewKindGroups = st.Candidates.
                GroupBy(Function(c) c.Kind).
                OrderBy(Function(g) g.Key.ToString())

            For Each g In viewKindGroups
                AppendDimensionLog("VIEW_KIND " & st.View.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                                   " " & g.Key.ToString() &
                                   "=" & g.Count().ToString(CultureInfo.InvariantCulture))
            Next
        Next
    End Sub

    Private Function GetSelectedDimensionDftPaths() As List(Of String)
        If _resolvingDimensionDftSelection Then
            Return New List(Of String)(_selectedDimensionDftPaths)
        End If

        _resolvingDimensionDftSelection = True
        Try
            Dim summary As String = BuildDimensionDftSelectionSummary(_selectedDimensionDftPaths)
            Dim rawText As String = txtDimensionDftPath.Text.Trim()

            If Not String.Equals(rawText, summary, StringComparison.Ordinal) Then
                _selectedDimensionDftPaths = ParseDimensionDftSelection(rawText)
            End If

            Dim validPaths = _selectedDimensionDftPaths.
                Where(Function(path) Not String.IsNullOrWhiteSpace(path) AndAlso File.Exists(path)).
                Distinct(StringComparer.OrdinalIgnoreCase).
                ToList()

            If validPaths.Count = 0 AndAlso File.Exists(txtDraftOutputPreview.Text.Trim()) Then
                validPaths.Add(txtDraftOutputPreview.Text.Trim())
            End If

            Dim summaryAfter As String = BuildDimensionDftSelectionSummary(validPaths)
            If Not DimensionDftPathsEqual(_selectedDimensionDftPaths, validPaths) OrElse
               Not String.Equals(rawText, summaryAfter, StringComparison.Ordinal) Then
                SetSelectedDimensionDftPaths(validPaths)
            Else
                _selectedDimensionDftPaths = validPaths
            End If

            Return New List(Of String)(validPaths)
        Finally
            _resolvingDimensionDftSelection = False
        End Try
    End Function

    Private Function ResolveDimensioningDftPath() As String
        Return GetSelectedDimensionDftPaths().FirstOrDefault()
    End Function

    Private Sub SetSelectedDimensionDftPaths(paths As IEnumerable(Of String))
        Dim normalized = If(paths, Enumerable.Empty(Of String)()).
            Where(Function(path) Not String.IsNullOrWhiteSpace(path)).
            Select(Function(path) path.Trim()).
            Distinct(StringComparer.OrdinalIgnoreCase).
            ToList()

        _selectedDimensionDftPaths = normalized

        Dim summary As String = BuildDimensionDftSelectionSummary(normalized)
        If txtDimensionDftPath IsNot Nothing AndAlso
           Not String.Equals(txtDimensionDftPath.Text.Trim(), summary, StringComparison.Ordinal) Then
            txtDimensionDftPath.Text = summary
        End If

        SyncMetadataDftPathFromWorkspace()
    End Sub

    Private Shared Function DimensionDftPathsEqual(left As IList(Of String), right As IList(Of String)) As Boolean
        If left Is Nothing AndAlso right Is Nothing Then Return True
        If left Is Nothing OrElse right Is Nothing Then Return False
        If left.Count <> right.Count Then Return False
        For index As Integer = 0 To left.Count - 1
            If Not String.Equals(left(index), right(index), StringComparison.OrdinalIgnoreCase) Then
                Return False
            End If
        Next
        Return True
    End Function

    Private Function ParseDimensionDftSelection(rawText As String) As List(Of String)
        If String.IsNullOrWhiteSpace(rawText) Then
            Return New List(Of String)()
        End If

        Return rawText.
            Split(New String() {Environment.NewLine, ";", "|"}, StringSplitOptions.RemoveEmptyEntries).
            Select(Function(token) token.Trim()).
            Where(Function(token) token.Length > 0).
            Distinct(StringComparer.OrdinalIgnoreCase).
            ToList()
    End Function

    Private Function BuildDimensionDftSelectionSummary(dftPaths As IList(Of String)) As String
        If dftPaths Is Nothing OrElse dftPaths.Count = 0 Then
            Return String.Empty
        End If

        If dftPaths.Count = 1 Then
            Return dftPaths(0)
        End If

        Return String.Format(CultureInfo.InvariantCulture, "{0} DFT seleccionados", dftPaths.Count)
    End Function

    Private Function GetSelectedDimensionDftPathsOrWarn(tag As String, actionText As String) As List(Of String)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[" & tag & "][WARN] Selecciona al menos un DFT valido para " & actionText & ".")
        End If

        Return dftPaths
    End Function

    Private Sub AppendDimensionBatchHeader(tag As String, dftPaths As IList(Of String))
        AppendDimensionLog("[" & tag & "][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        For Each dftPath In dftPaths
            AppendDimensionLog("[" & tag & "][UI][DFT] " & dftPath)
        Next
    End Sub

    Private Sub SetCleanDimensioningButtonsEnabled(enabled As Boolean)
        If btnPreviewCleanDimensioningV1 IsNot Nothing Then btnPreviewCleanDimensioningV1.Enabled = enabled
        If btnRunUnifiedDimensioningV1 IsNot Nothing Then btnRunUnifiedDimensioningV1.Enabled = enabled
        If btnRunCleanDimensioningV1 IsNot Nothing Then btnRunCleanDimensioningV1.Enabled = enabled
        If btnRunHybridDimensioningV1 IsNot Nothing Then btnRunHybridDimensioningV1.Enabled = enabled
        If btnRunIntersectionGeometryStudy IsNot Nothing Then btnRunIntersectionGeometryStudy.Enabled = enabled
        If btnRunSdkDimensionMethodLab IsNot Nothing Then btnRunSdkDimensionMethodLab.Enabled = enabled
        If btnRunPhase1DimensionMatrix IsNot Nothing Then btnRunPhase1DimensionMatrix.Enabled = enabled
        If btnDeleteDraftDimensions IsNot Nothing Then btnDeleteDraftDimensions.Enabled = enabled
    End Sub

    Private Function DeleteAllDimensionsFromDraft(dftPath As String) As DraftDimensionDeletionResult
        Dim result As New DraftDimensionDeletionResult()
        Dim app As SolidEdgeFramework.Application = Nothing
        Dim draft As DraftDocument = Nothing
        Dim openedHere As Boolean = False
        Dim createdApp As Boolean = False

        Try
            OleMessageFilter.Register()
            Try
                app = CType(Marshal.GetActiveObject("SolidEdge.Application"), SolidEdgeFramework.Application)
            Catch
                Dim appType As Type = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
                If appType Is Nothing Then Throw New InvalidOperationException("Solid Edge no está registrado como SolidEdge.Application.")
                app = CType(Activator.CreateInstance(appType), SolidEdgeFramework.Application)
                createdApp = True
            End Try

            If app Is Nothing Then Throw New InvalidOperationException("No se pudo abrir Solid Edge.")
            Try
                app.Visible = True
            Catch
            End Try

            Dim openDoc As Object = FindOpenDraftDocument(app, dftPath)
            If openDoc Is Nothing Then
                openDoc = app.Documents.Open(dftPath)
                openedHere = True
            End If

            draft = TryCast(openDoc, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento seleccionado no es DraftDocument.")

            Dim sheets As Object = Nothing
            Try
                sheets = draft.Sheets
            Catch ex As Exception
                Throw New InvalidOperationException("No se pudieron leer las hojas del DFT: " & ex.Message, ex)
            End Try

            Dim sheetCount As Integer = SafeCollectionCount(sheets)
            For i As Integer = 1 To sheetCount
                Dim sheet As Object = Nothing
                Try
                    sheet = CallByName(sheets, "Item", CallType.Method, i)
                Catch ex As Exception
                    result.Errors.Add("No se pudo acceder a la hoja #" & i.ToString(CultureInfo.InvariantCulture) & ": " & ex.Message)
                    Continue For
                End Try

                result.SheetsVisited += 1
                DeleteDimensionsFromSheet(sheet, result)
            Next

            Try
                If result.DimensionsDeleted > 0 Then draft.Save()
            Catch ex As Exception
                result.Errors.Add("No se pudo guardar el DFT tras borrar cotas: " & ex.Message)
            End Try

            result.Success = result.Errors.Count = 0
            Return result
        Finally
            Try
                If draft IsNot Nothing Then draft.Activate()
            Catch
            End Try
            Try
                If draft IsNot Nothing AndAlso Marshal.IsComObject(draft) Then Marshal.ReleaseComObject(draft)
            Catch
            End Try
            Try
                If createdApp AndAlso app IsNot Nothing Then app.Quit()
            Catch
            End Try
            Try
                If app IsNot Nothing AndAlso Marshal.IsComObject(app) Then Marshal.ReleaseComObject(app)
            Catch
            End Try
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Private Sub DeleteDimensionsFromSheet(sheet As Object, result As DraftDimensionDeletionResult)
        If sheet Is Nothing OrElse result Is Nothing Then Return

        Dim dims As Object = Nothing
        Try
            dims = CallByName(sheet, "Dimensions", CallType.Get)
        Catch ex As Exception
            result.Errors.Add("No se pudo acceder a Dimensions de una hoja: " & ex.Message)
            Return
        End Try

        Dim count As Integer = SafeCollectionCount(dims)
        result.DimensionsFound += count
        If count <= 0 Then Return

        Dim snapshot As New List(Of Object)()
        For i As Integer = 1 To count
            Try
                Dim dimObj As Object = CallByName(dims, "Item", CallType.Method, i)
                If dimObj IsNot Nothing Then snapshot.Add(dimObj)
            Catch ex As Exception
                result.Errors.Add("No se pudo leer una cota de la hoja: " & ex.Message)
            End Try
        Next

        For Each dimObj In snapshot
            Try
                CallByName(dimObj, "Delete", CallType.Method)
                result.DimensionsDeleted += 1
            Catch ex As Exception
                result.Errors.Add("No se pudo borrar una cota: " & ex.Message)
            End Try
        Next
    End Sub

    Private Function SafeCollectionCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Sub btnRunAdboProbe_Click(sender As Object, e As EventArgs) Handles btnRunAdboProbe.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("adbo_probe", AddressOf AppendDimensionLog)

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[ADBO-PROBE][WARN] Selecciona un DFT valido para ejecutar la sonda.")
            Return
        End If

        AppendDimensionLog("[ADBO-PROBE][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New ADBOForensicProbeEngine(logger)
        Dim result As ADBOForensicProbeResult = engine.RunProbe(dftPath, openSolidEdgeVisible:=True)

        AppendDimensionLog("")
        AppendDimensionLog("[ADBO-PROBE][FINAL]")
        AppendDimensionLog("DFT=" & result.DftPath)
        AppendDimensionLog("ViewsVisited=" & result.ViewsVisited.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsUsable=" & result.ViewsUsable.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Lines=" & result.LinesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Circles=" & result.CirclesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Arcs=" & result.ArcsFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Attempts=" & result.PairAttempts.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Successes=" & result.PairSuccesses.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Success=" & result.Success.ToString())

        Dim probeLogPath As String = SaveLogNearDft(dftPath, "_adbo_probe.txt", txtDimensionLog.Text, "[ADBO-PROBE][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub

    Private Sub btnRunAnchorPointLab_Click(sender As Object, e As EventArgs) Handles btnRunAnchorPointLab.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("anchor_lab", AddressOf AppendDimensionLog)

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[ANCHOR-LAB][WARN] Selecciona un DFT valido para ejecutar el laboratorio.")
            Return
        End If

        AppendDimensionLog("[ANCHOR-LAB][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New DimensionAnchorPointLabEngine(logger)
        Dim result As DimensionAnchorPointLabResult = engine.RunLab(dftPath, openSolidEdgeVisible:=True)

        AppendDimensionLog("")
        AppendDimensionLog("[ANCHOR-LAB][FINAL]")
        AppendDimensionLog("DFT=" & result.DftPath)
        AppendDimensionLog("SdkFound=" & result.SdkMethodsFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("SdkMissing=" & result.SdkMethodsMissing.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsVisited=" & result.ViewsVisited.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsWithGeometry=" & result.ViewsWithGeometry.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsUsable=" & result.ViewsUsable.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("FramesValid=" & result.FramesValid.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("FramesInvalid=" & result.FramesInvalid.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExtractedLines=" & result.LinesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExtractedCircles=" & result.CirclesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExtractedArcs=" & result.ArcsFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("UsableLines=" & result.UsableLines.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("UsableCircles=" & result.UsableCircles.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("UsableArcs=" & result.UsableArcs.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AnchorPointsRaw=" & result.AnchorPointsRaw.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AnchorPointsUsable=" & result.AnchorPointsUsable.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AnchorPoints=" & result.AnchorPointsGenerated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Attempts=" & result.TrialAttempts.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Created=" & result.TrialCreated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("DisplayDataOK=" & result.TrialDisplayDataOk.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RelatedCountPositive=" & result.TrialRelatedCountPositive.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ConnectionVerified=" & result.TrialConnectionVerified.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Connected=" & result.TrialConnected.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("FloatingVisible=" & result.TrialFloatingVisible.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Deleted=" & result.TrialDeleted.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Success=" & result.Success.ToString())

        Dim labLogPath As String = SaveLogNearDft(dftPath, "_anchor_lab.txt", txtDimensionLog.Text, "[ANCHOR-LAB][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub

    Private Async Sub btnRunSdkDimensionMethodLab_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("sdk_test", AddressOf AppendDimensionLog)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[SDKTEST][WARN] Selecciona un DFT valido para ejecutar el laboratorio.")
            Return
        End If

        AppendDimensionLog("[SDKTEST][UI] Lanzando laboratorio aislado de metodos SDK.")
        AppendDimensionLog("[SDKTEST][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        SetCleanDimensioningButtonsEnabled(False)

        Try
            Dim result = Await StaComInvoker.Run(Function() RunSdkDimensionMethodLabSuite()).ConfigureAwait(True)
            AppendDimensionLog("")
            AppendDimensionLog("[SDKTEST][FINAL]")
            AppendDimensionLog("OutputFolder=" & result.OutputFolder)
            AppendDimensionLog("Branch=" & result.GitBranch)
            AppendDimensionLog("GitRisk=" & result.GitRisk)
            AppendDimensionLog("DocsProcessed=" & result.Documents.Where(Function(d) d.Processed).Count().ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DocsMissing=" & result.Documents.Where(Function(d) Not d.Exists).Count().ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("GlobalSummary=" & result.GlobalSummaryPath)

            Dim lastProcessedCopy = result.Documents.Where(Function(d) d.Processed AndAlso Not String.IsNullOrWhiteSpace(d.DftCopy)).
                Select(Function(d) d.DftCopy).LastOrDefault()
            OpenProcessedDraft(lastProcessedCopy, AddressOf AppendDimensionLog)
            If Not String.IsNullOrWhiteSpace(result.GlobalSummaryPath) AndAlso File.Exists(result.GlobalSummaryPath) Then
                OpenOutputLocation(result.GlobalSummaryPath, AddressOf AppendDimensionLog)
            ElseIf Not String.IsNullOrWhiteSpace(result.OutputFolder) AndAlso Directory.Exists(result.OutputFolder) Then
                OpenOutputLocation(result.OutputFolder, AddressOf AppendDimensionLog)
            End If
        Catch ex As Exception
            AppendDimensionLog("[SDKTEST][FAIL] " & ex.Message)
        Finally
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnRunPhase1DimensionMatrix_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("phase1_matrix", AddressOf AppendDimensionLog)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[PHASE1][WARN] Selecciona un DFT valido para ejecutar Matriz Fase 1.")
            Return
        End If

        AppendDimensionLog("[PHASE1][UI] Ejecutando motor Matriz Fase 1 (modo seguro, cotas azules).")
        AppendDimensionLog("[PHASE1][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        Phase1DimensionFilterCatalog.LogActiveFilterCatalog(New AppLogger(AddressOf AppendDimensionLog))
        SetCleanDimensioningButtonsEnabled(False)

        Try
            AppendDimensionLog("[PHASE1][UI] Lanzando trabajo COM en hilo STA dedicado...")
            Dim result = Await Task.Run(
                Function() StaComInvoker.RunSynchronously(Function() RunPhase1DimensionMatrixSuite())).ConfigureAwait(True)
            AppendDimensionLog("")
            AppendDimensionLog("[PHASE1][FINAL] success=" & result.Success.ToString())
            For Each doc In result.Documents
                AppendDimensionLog("[PHASE1][DFT] original=" & If(doc.DftOriginal, doc.DftPath))
                AppendDimensionLog("  copy=" & doc.DftPath)
                AppendDimensionLog("  accepted=" & doc.DimensionsAccepted.ToString(CultureInfo.InvariantCulture) &
                                   " rejected=" & doc.DimensionsRejected.ToString(CultureInfo.InvariantCulture) &
                                   " blue=" & doc.DimensionsColoredBlue.ToString(CultureInfo.InvariantCulture) &
                                   " viewsExcluded=" & doc.ViewsExcluded.ToString(CultureInfo.InvariantCulture))
                Phase1DimensionFilterCatalog.LogRejectionSummary(New AppLogger(AddressOf AppendDimensionLog), doc.Attempts)
                If Not String.IsNullOrWhiteSpace(doc.ReportPath) Then
                    AppendDimensionLog("  report=" & doc.ReportPath)
                End If
            Next

            Dim firstReport = result.Documents.Select(Function(d) d.ReportPath).FirstOrDefault(Function(p) Not String.IsNullOrWhiteSpace(p) AndAlso File.Exists(p))
            Dim lastProcessedDft = result.Documents.Where(Function(d) d.Processed AndAlso Not String.IsNullOrWhiteSpace(d.DftPath)).
                Select(Function(d) d.DftPath).LastOrDefault()
            OpenProcessedDraft(lastProcessedDft, AddressOf AppendDimensionLog)
            If Not String.IsNullOrWhiteSpace(lastProcessedDft) AndAlso File.Exists(lastProcessedDft) Then
                Try
                    Dim reloadLogger As New AppLogger(AddressOf AppendDimensionLog)
                    Dim reloaded As DrawingMetadataInput = Nothing
                    Dim reloadOk As Boolean = Await StaComInvoker.Run(
                        Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(lastProcessedDft, False, reloadLogger, reloaded))
                    If reloadOk AndAlso reloaded IsNot Nothing Then
                        ApplyMetadataToUi(reloaded)
                        SaveMetadataMemoryFromUi("phase1_matrix")
                        AppendDimensionLog("[PHASE1][METADATA][UI] Metadatos actualizados en la pestaña (L/H/D, PART LIST).")
                    Else
                        AppendDimensionLog("[PHASE1][METADATA][UI][WARN] No se pudieron recargar metadatos en la pestaña.")
                    End If
                Catch exReload As Exception
                    AppendDimensionLog("[PHASE1][METADATA][UI][WARN] " & exReload.Message)
                End Try
            End If
            If Not String.IsNullOrWhiteSpace(firstReport) Then
                OpenOutputLocation(firstReport, AddressOf AppendDimensionLog)
            End If
        Catch ex As Exception
            AppendDimensionLog("[PHASE1][FAIL] " & ex.Message)
        Finally
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnRunIntersectionGeometryStudy_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("intersecciones", AddressOf AppendDimensionLog)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[INTERSECT][WARN] Selecciona un DFT valido para ejecutar el estudio geometrico.")
            Return
        End If

        AppendDimensionLog("[INTERSECT][UI] Lanzando estudio geometrico avanzado de DrawingViews.")
        AppendDimensionLog("[INTERSECT][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        SetCleanDimensioningButtonsEnabled(False)

        Try
            Dim result = Await StaComInvoker.Run(Function() RunIntersectionGeometryStudySuite()).ConfigureAwait(True)
            AppendDimensionLog("")
            AppendDimensionLog("[INTERSECT][FINAL]")
            AppendDimensionLog("OutputFolder=" & result.OutputFolder)
            AppendDimensionLog("Branch=" & result.BranchName)
            AppendDimensionLog("GitRisk=" & result.GitRisk)
            AppendDimensionLog("DftsReady=" & result.DftResults.Where(Function(d) d.Exists).Count().ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("GlobalSummary=" & result.GlobalSummaryPath)

            Dim lastProcessedCopy = result.DftResults.Where(Function(d) d IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(d.DftPath) AndAlso File.Exists(d.DftPath)).
                Select(Function(d) d.DftPath).LastOrDefault()
            OpenProcessedDraft(lastProcessedCopy, AddressOf AppendDimensionLog)
            If Not String.IsNullOrWhiteSpace(result.GlobalSummaryPath) AndAlso File.Exists(result.GlobalSummaryPath) Then
                OpenOutputLocation(result.GlobalSummaryPath, AddressOf AppendDimensionLog)
            ElseIf Not String.IsNullOrWhiteSpace(result.OutputFolder) AndAlso Directory.Exists(result.OutputFolder) Then
                OpenOutputLocation(result.OutputFolder, AddressOf AppendDimensionLog)
            End If
        Catch ex As Exception
            AppendDimensionLog("[INTERSECT][FAIL] " & ex.Message)
        Finally
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Function GetSelectedModelPaths() As List(Of String)
        If _selectedModelPaths IsNot Nothing AndAlso _selectedModelPaths.Count > 0 Then
            Return _selectedModelPaths.Where(Function(path) IsValidSolidEdgeModelPath(path)).ToList()
        End If

        Dim singlePath As String = txtModelPath.Text.Trim()
        If IsValidSolidEdgeModelPath(singlePath) Then
            Return New List(Of String) From {singlePath}
        End If

        Return New List(Of String)()
    End Function

    Private Function BuildModelSelectionSummary(modelPaths As IList(Of String)) As String
        If modelPaths Is Nothing OrElse modelPaths.Count = 0 Then
            Return String.Empty
        End If

        If modelPaths.Count = 1 Then
            Return Path.GetFileName(modelPaths(0))
        End If

        Return String.Format(CultureInfo.InvariantCulture, "{0} archivos seleccionados", modelPaths.Count)
    End Function

    Private Sub RefreshSelectedModelsList()
        lstSelectedModels.Items.Clear()

        For Each modelPath In GetSelectedModelPaths()
            lstSelectedModels.Items.Add(Path.GetFileName(modelPath))
        Next
    End Sub

    Private Function ExtractLogSegment(startIndex As Integer) As String
        Dim safeStartIndex As Integer = Math.Max(0, Math.Min(startIndex, txtConnectionLog.TextLength))
        Return txtConnectionLog.Text.Substring(safeStartIndex)
    End Function

    Private Sub BeginMasterOutputSession(useLabel As String, Optional logAction As Action(Of String) = Nothing)
        Dim folder As String = MasterOutputPathService.BeginSession(useLabel)
        SyncMasterOutputFoldersToUi(folder)
        Dim logger As Action(Of String) = If(logAction, AddressOf AppendLog)
        logger("[OUTPUT][SESSION] " & folder)
    End Sub

    Private Sub SyncMasterOutputFoldersToUi(folder As String)
        _updatingOutputFolder = True
        If txtOutputFolder IsNot Nothing Then txtOutputFolder.Text = folder
        If txtAssemblyOutputFolder IsNot Nothing Then txtAssemblyOutputFolder.Text = folder
        If txtLaserOutputFolder IsNot Nothing Then txtLaserOutputFolder.Text = folder
        If txtDimensionOutputFolder IsNot Nothing Then txtDimensionOutputFolder.Text = folder
        _updatingOutputFolder = False
    End Sub

    Private Function PrepareDimensionDftForSession(originalPath As String, Optional logAction As Action(Of String) = Nothing) As String
        Dim logger As Action(Of String) = If(logAction, AddressOf AppendDimensionLog)
        Try
            Dim workingPath As String = MasterOutputPathService.ResolveWorkingCopy(originalPath)
            logger("[OUTPUT][COPY] " & originalPath & " -> " & workingPath)
            Return workingPath
        Catch ex As Exception
            logger("[OUTPUT][COPY][WARN] " & ex.Message)
            Return originalPath
        End Try
    End Function

    Private Sub SavePerFileCreationLog(modelPath As String,
                                       outputFolder As String,
                                       result As ViewPlacementResult,
                                       logText As String,
                                       Optional logAction As Action(Of String) = Nothing)
        Dim writer As Action(Of String) = If(logAction, AddressOf AppendLog)
        Try
            Dim targetFolder As String = MasterOutputPathService.GetSessionFolder()
            Dim logBaseName As String = Path.GetFileNameWithoutExtension(modelPath)

            If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                logBaseName = Path.GetFileNameWithoutExtension(result.OutputDftPath)
            End If

            If String.IsNullOrWhiteSpace(targetFolder) Then
                writer.Invoke("[UI][SAVE_LOG][WARN] No se pudo resolver carpeta para guardar el log de: " & Path.GetFileName(modelPath))
                Return
            End If

            Directory.CreateDirectory(targetFolder)

            Dim logPath As String = MasterOutputPathService.BuildTextLogPath(logBaseName & ".dft")
            File.WriteAllText(logPath, logText)
            writer.Invoke("[UI][SAVE_LOG][OK] Log guardado: " & logPath)
        Catch ex As Exception
            writer.Invoke("[UI][SAVE_LOG][WARN] No se pudo guardar el log de " & Path.GetFileName(modelPath) & ": " & ex.Message)
        End Try
    End Sub

    Private Function SaveDimensionOperationLog(dftPath As String, logText As String) As String
        Return SaveLogNearDft(dftPath, "_dimensioning.txt", logText, "[DIMV2][SAVE_LOG]")
    End Function

    Private Function SaveLogNearDft(dftPath As String, suffix As String, logText As String, logPrefix As String) As String
        Try
            If String.IsNullOrWhiteSpace(dftPath) Then
                AppendDimensionLog(logPrefix & "[WARN] Ruta DFT vacia. No se guarda log.")
                Return String.Empty
            End If

            Dim logPath As String = MasterOutputPathService.BuildTextLogPath(dftPath)
            Directory.CreateDirectory(MasterOutputPathService.GetSessionFolder())
            File.WriteAllText(logPath, logText)
            AppendDimensionLog(logPrefix & "[OK] " & logPath)
            Return logPath
        Catch ex As Exception
            AppendDimensionLog(logPrefix & "[WARN] " & ex.Message)
            Return String.Empty
        End Try
    End Function

    Private Sub AppendResultToLog(result As ViewPlacementResult, Optional logAction As Action(Of String) = Nothing)
        Dim writer As Action(Of String) = If(logAction, AddressOf AppendLog)

        writer.Invoke("Success=" & result.Success.ToString())
        writer.Invoke("OutputDftPath=" & If(String.IsNullOrWhiteSpace(result.OutputDftPath), "(sin ruta)", result.OutputDftPath))
        writer.Invoke("SelectedBaseOrientation=" & If(String.IsNullOrWhiteSpace(result.SelectedBaseOrientation), "(sin orientacion)", result.SelectedBaseOrientation))
        writer.Invoke("TemplateUsed=" & If(String.IsNullOrWhiteSpace(result.UsedTemplatePath), "(sin template)", result.UsedTemplatePath))
        writer.Invoke("TemplateFormat=" & If(String.IsNullOrWhiteSpace(result.SelectedTemplateFormat), "(sin formato)", result.SelectedTemplateFormat))
        writer.Invoke("TemplateReason=" & If(String.IsNullOrWhiteSpace(result.SelectedTemplateReason), "(sin motivo)", result.SelectedTemplateReason))
        writer.Invoke("LongAsmDetected=" & result.LongAsmDetected.ToString())
        writer.Invoke("LongAsmRatio=" & result.LongAsmRatio.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("BaseCandidateScale=" & result.BaseCandidateScale.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("SelectedScale=" & result.SelectedScale.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("RequestedScaleStepOffset=" & result.RequestedScaleStepOffset.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("RequestedCenterSpacingStepOffset=" & result.RequestedCenterSpacingStepOffset.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("PromotionApplied=" & result.PromotionApplied.ToString())
        writer.Invoke("PromotionRejected=" & result.PromotionRejected.ToString())
        writer.Invoke("PromotionFromScale=" & result.PromotionFromScale.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("LayoutWinner=" & If(String.IsNullOrWhiteSpace(result.LayoutWinnerName), "(sin layout)", result.LayoutWinnerName))
        writer.Invoke("FallbackLayoutUsed=" & result.FallbackLayoutUsed.ToString())
        writer.Invoke("FallbackLayoutReason=" & If(String.IsNullOrWhiteSpace(result.FallbackLayoutReason), "(sin motivo)", result.FallbackLayoutReason))
        writer.Invoke("SelectedScaleRaw=" & result.SelectedScaleRaw.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("LayoutVisibleArea=" & result.LayoutVisibleArea.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("InsideFreeArea Main=" & result.LayoutInsideFreeAreaMain.ToString() & " Right=" & result.LayoutInsideFreeAreaRight.ToString() & " Below=" & result.LayoutInsideFreeAreaBelow.ToString())
        writer.Invoke("BorderClear=" & result.LayoutBorderClear.ToString())
        writer.Invoke("ReservedZonesClear=" & result.LayoutReservedZonesClear.ToString())
        writer.Invoke("OverlapClear=" & result.LayoutOverlapClear.ToString())
        writer.Invoke("PartsListCreated=" & result.PartsListCreated.ToString())
        writer.Invoke("PartsListUpdated=" & result.PartsListUpdated.ToString())
        writer.Invoke("PartsListMethodUsed=" & If(String.IsNullOrWhiteSpace(result.PartsListMethodUsed), "(sin metodo)", result.PartsListMethodUsed))
        writer.Invoke("PartsListTableStyle=" & If(String.IsNullOrWhiteSpace(result.PartsListTableStyle), "(sin estilo)", result.PartsListTableStyle))
        writer.Invoke("PartsListSavedSettings=" & If(String.IsNullOrWhiteSpace(result.PartsListSavedSettings), "(sin settings)", result.PartsListSavedSettings))
        writer.Invoke("PartsListRows=" & result.PartsListRows.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("PartsListColumns=" & result.PartsListColumns.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("FlatPatternRequested=" & result.FlatPatternRequested.ToString())
        writer.Invoke("FlatPatternInserted=" & result.FlatPatternInserted.ToString())
        writer.Invoke("FlatPatternMissing=" & result.FlatPatternMissing.ToString())
        writer.Invoke("FlatPatternMessage=" & If(String.IsNullOrWhiteSpace(result.FlatPatternMessage), "(sin mensaje)", result.FlatPatternMessage))
        writer.Invoke("FlatPatternScale=" & result.FlatPatternScale.ToString(CultureInfo.InvariantCulture))
        writer.Invoke("FlatPatternRange=(" & result.FlatPatternRangeMinX.ToString(CultureInfo.InvariantCulture) &
                  "," & result.FlatPatternRangeMinY.ToString(CultureInfo.InvariantCulture) &
                  ")-(" & result.FlatPatternRangeMaxX.ToString(CultureInfo.InvariantCulture) &
                  "," & result.FlatPatternRangeMaxY.ToString(CultureInfo.InvariantCulture) & ")")

        writer.Invoke("")
        writer.Invoke("TemplateEvaluations:")
        AppendLines(result.TemplateEvaluations, writer)

        writer.Invoke("")
        writer.Invoke("PlacedViews:")
        For Each placedView In result.PlacedViews
            writer.Invoke(String.Format(CultureInfo.InvariantCulture,
                                        "{0} {1} Scale={2:0.######} X={3:0.######} Y={4:0.######} Range=({5:0.######},{6:0.######})-({7:0.######},{8:0.######}) W={9:0.######} H={10:0.######}",
                                        placedView.ViewRole,
                                        placedView.OrientationName,
                                        placedView.Scale,
                                        placedView.X,
                                        placedView.Y,
                                        placedView.RangeMinX,
                                        placedView.RangeMinY,
                                        placedView.RangeMaxX,
                                        placedView.RangeMaxY,
                                        placedView.Width,
                                        placedView.Height))
        Next

        writer.Invoke("")
        writer.Invoke("ReservedZones:")
        For Each zone In result.ReservedZones
            writer.Invoke(zone.ZoneName & " " & zone.ToLogString() & If(String.IsNullOrWhiteSpace(zone.Notes), "", " notes=" & zone.Notes))
        Next

        writer.Invoke("")
        writer.Invoke("Messages:")
        AppendLines(result.Messages, writer)

        writer.Invoke("")
        writer.Invoke("Warnings:")
        AppendLines(result.Warnings, writer)

        writer.Invoke("")
        writer.Invoke("Errors:")
        AppendLines(result.Errors, writer)
    End Sub

    Private Function ReadMinimumVisualAreaRatio() As Double
        Dim raw As String = If(txtMinimumVisualAreaRatio.Text, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(raw) Then
            Return 0.1
        End If

        Dim parsed As Double
        If Double.TryParse(raw, NumberStyles.Float, CultureInfo.CurrentCulture, parsed) OrElse
           Double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, parsed) Then
            parsed = Math.Max(0.01, Math.Min(0.95, parsed))
            txtMinimumVisualAreaRatio.Text = parsed.ToString("0.##", CultureInfo.CurrentCulture)
            Return parsed
        End If

        txtMinimumVisualAreaRatio.Text = "0,10"
        AppendLog("[UI][MIN_VISUAL_AREA_RATIO][WARN] Valor no válido. Se usa 0,10.")
        Return 0.1
    End Function

    Private Sub HandleViewCreationLogProgress(message As String)
        If String.IsNullOrWhiteSpace(message) Then Return

        If message.StartsWith("[SE][CONNECT][TRY]", StringComparison.OrdinalIgnoreCase) Then
            SetProgress(40, "Conectando Solid Edge")
        ElseIf message.StartsWith("[DFT][CREATE_FROM_TEMPLATE][TRY]", StringComparison.OrdinalIgnoreCase) Then
            SetProgress(50, "Creando DFT")
        ElseIf message.StartsWith("[VIEW][BASE][TRY]", StringComparison.OrdinalIgnoreCase) OrElse
               message.StartsWith("[VIEW][FOLD][ENTER]", StringComparison.OrdinalIgnoreCase) Then
            SetProgress(60, "Insertando vistas")
        ElseIf message.StartsWith("[PARTSLIST][ENTER]", StringComparison.OrdinalIgnoreCase) Then
            SetProgress(70, "Insertando Part List / zonas")
        ElseIf message.StartsWith("[VIEWLAYOUT][ENTER] Optimize layout in free template area", StringComparison.OrdinalIgnoreCase) Then
            SetProgress(80, "Optimizando layout en área libre")
        ElseIf message.StartsWith("[DFT][SAVE][TRY]", StringComparison.OrdinalIgnoreCase) Then
            SetProgress(90, "Guardando DFT")
        End If
    End Sub

    Private Sub InitializeAssemblyBatchTab()
        If txtAssemblyInputPath IsNot Nothing Then Return

        Dim rootLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .RowCount = 8,
            .Padding = New Padding(12),
            .AutoSize = False
        }
        rootLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 140.0F))
        rootLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        rootLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 110.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 36.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 38.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 280.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 44.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))

        txtAssemblyInputPath = New TextBox() With {.Dock = DockStyle.Fill}
        btnSelectAssemblyInput = New Button() With {.Text = "Seleccionar", .Dock = DockStyle.Fill}
        txtAssemblyOutputFolder = New TextBox() With {.Dock = DockStyle.Fill}
        btnSelectAssemblyOutput = New Button() With {.Text = "Seleccionar", .Dock = DockStyle.Fill}
        chkAssemblyUniqueOnly = New CheckBox() With {
            .Text = "Agrupar repetidos por ruta",
            .AutoSize = True,
            .Checked = True,
            .Margin = New Padding(0, 8, 12, 0)
        }
        txtAssemblyKeywords = New TextBox() With {
            .Dock = DockStyle.Fill,
            .Multiline = True,
            .ScrollBars = ScrollBars.Vertical,
            .Visible = False
        }
        btnScanAssembly = New Button() With {.Text = "Escanear ASM", .AutoSize = True}
        btnAssemblyApplyKeywords = New Button() With {.Text = "Aplicar palabras tabu", .AutoSize = True}
        btnAssemblyManageKeywords = New Button() With {.Text = "Consultar / modificar palabras tabu", .AutoSize = True}
        btnAssemblyCheckAll = New Button() With {.Text = "Marcar todo", .AutoSize = True}
        btnAssemblyUncheckAll = New Button() With {.Text = "Desmarcar todo", .AutoSize = True}
        btnAssemblyCreateSelected = New Button() With {.Text = "Crear DFT de seleccionados", .AutoSize = True}
        lblAssemblyBatchSummary = New Label() With {.Dock = DockStyle.Fill, .Text = "Preparado"}
        lblAssemblyBatchStatus = New Label() With {.Dock = DockStyle.Fill, .Text = "Preparado"}
        progressAssemblyBatch = New ProgressBar() With {.Dock = DockStyle.Fill, .Minimum = 0, .Maximum = 100}
        txtAssemblyBatchLog = New RichTextBox() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.Vertical
        }
        dgvAssemblyComponents = New DataGridView() With {
            .Dock = DockStyle.Fill,
            .AllowUserToAddRows = False,
            .AllowUserToDeleteRows = False,
            .AllowUserToResizeRows = False,
            .MultiSelect = True,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .RowHeadersVisible = False,
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        }

        dgvAssemblyComponents.Columns.Add(New DataGridViewCheckBoxColumn() With {.Name = "colInclude", .HeaderText = "Incluir", .FillWeight = 18.0F})
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colKind", .HeaderText = "Tipo", .FillWeight = 14.0F})
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colName", .HeaderText = "Nombre", .FillWeight = 42.0F})
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLevel", .HeaderText = "Nivel", .FillWeight = 12.0F})
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colOccurrences", .HeaderText = "Ocurr.", .FillWeight = 14.0F})
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colPath", .HeaderText = "Ruta completa", .FillWeight = 60.0F})

        Dim actionsPanel As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.LeftToRight,
            .WrapContents = True,
            .AutoSize = True
        }
        actionsPanel.Controls.Add(chkAssemblyUniqueOnly)
        actionsPanel.Controls.Add(btnScanAssembly)
        actionsPanel.Controls.Add(btnAssemblyApplyKeywords)
        actionsPanel.Controls.Add(btnAssemblyManageKeywords)
        actionsPanel.Controls.Add(btnAssemblyCheckAll)
        actionsPanel.Controls.Add(btnAssemblyUncheckAll)
        actionsPanel.Controls.Add(btnAssemblyCreateSelected)

        rootLayout.Controls.Add(New Label() With {.Text = "Conjunto ASM", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        rootLayout.Controls.Add(txtAssemblyInputPath, 1, 0)
        rootLayout.Controls.Add(btnSelectAssemblyInput, 2, 0)
        rootLayout.Controls.Add(New Label() With {.Text = "Carpeta de salida", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 1)
        rootLayout.Controls.Add(txtAssemblyOutputFolder, 1, 1)
        rootLayout.Controls.Add(btnSelectAssemblyOutput, 2, 1)
        rootLayout.Controls.Add(actionsPanel, 0, 2)
        rootLayout.SetColumnSpan(actionsPanel, 3)
        rootLayout.Controls.Add(New Label() With {
            .Text = "Las palabras tabu se configuran en la pestaña de configuración.",
            .AutoSize = True,
            .Anchor = AnchorStyles.Left
        }, 0, 3)
        rootLayout.SetColumnSpan(rootLayout.GetControlFromPosition(0, 3), 3)
        rootLayout.Controls.Add(lblAssemblyBatchSummary, 0, 4)
        rootLayout.SetColumnSpan(lblAssemblyBatchSummary, 3)
        rootLayout.Controls.Add(dgvAssemblyComponents, 0, 5)
        rootLayout.SetColumnSpan(dgvAssemblyComponents, 3)

        Dim progressPanel As New TableLayoutPanel() With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 2}
        progressPanel.RowStyles.Add(New RowStyle(SizeType.Absolute, 18.0F))
        progressPanel.RowStyles.Add(New RowStyle(SizeType.Absolute, 22.0F))
        progressPanel.Controls.Add(lblAssemblyBatchStatus, 0, 0)
        progressPanel.Controls.Add(progressAssemblyBatch, 0, 1)
        rootLayout.Controls.Add(progressPanel, 0, 6)
        rootLayout.SetColumnSpan(progressPanel, 3)
        rootLayout.Controls.Add(txtAssemblyBatchLog, 0, 7)
        rootLayout.SetColumnSpan(txtAssemblyBatchLog, 3)

        tabAssemblyBatch.Controls.Clear()
        tabAssemblyBatch.Controls.Add(rootLayout)

        txtAssemblyKeywords.Text = String.Join(Environment.NewLine, _defaultAssemblyExcludeKeywords)

        AddHandler btnSelectAssemblyInput.Click, AddressOf btnSelectAssemblyInput_Click
        AddHandler btnSelectAssemblyOutput.Click, AddressOf btnSelectAssemblyOutput_Click
        AddHandler btnScanAssembly.Click, AddressOf btnScanAssembly_Click
        AddHandler btnAssemblyApplyKeywords.Click, AddressOf btnAssemblyApplyKeywords_Click
        AddHandler btnAssemblyManageKeywords.Click, AddressOf btnAssemblyManageKeywords_Click
        AddHandler btnAssemblyCheckAll.Click, AddressOf btnAssemblyCheckAll_Click
        AddHandler btnAssemblyUncheckAll.Click, AddressOf btnAssemblyUncheckAll_Click
        AddHandler btnAssemblyCreateSelected.Click, AddressOf btnAssemblyCreateSelected_Click
        AddHandler txtAssemblyInputPath.TextChanged, AddressOf txtAssemblyInputPath_TextChanged
        AddHandler txtAssemblyOutputFolder.TextChanged, AddressOf txtAssemblyOutputFolder_TextChanged
        AddHandler dgvAssemblyComponents.CurrentCellDirtyStateChanged, AddressOf dgvAssemblyComponents_CurrentCellDirtyStateChanged
        AddHandler dgvAssemblyComponents.CellValueChanged, AddressOf dgvAssemblyComponents_CellValueChanged
    End Sub

    Private Sub btnSelectAssemblyInput_Click(sender As Object, e As EventArgs)
        Using dialog As New OpenFileDialog()
            dialog.Filter = "Assemblies (*.asm)|*.asm|Todos (*.*)|*.*"
            dialog.CheckFileExists = True
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return

            txtAssemblyInputPath.Text = dialog.FileName
        End Using
    End Sub

    Private Sub btnSelectAssemblyOutput_Click(sender As Object, e As EventArgs)
        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Seleccionar carpeta de salida para DFT del ASM"
            dialog.SelectedPath = If(Directory.Exists(txtAssemblyOutputFolder.Text.Trim()),
                                     txtAssemblyOutputFolder.Text.Trim(),
                                     Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return

            _assemblyOutputFolderSelectedManually = True
            txtAssemblyOutputFolder.Text = dialog.SelectedPath
        End Using
    End Sub

    Private Sub txtAssemblyInputPath_TextChanged(sender As Object, e As EventArgs)
        If Not _assemblyOutputFolderSelectedManually Then
            txtAssemblyOutputFolder.Text = OutputPathService.BuildDefaultOutputFolder(txtAssemblyInputPath.Text.Trim())
        End If
    End Sub

    Private Sub txtAssemblyOutputFolder_TextChanged(sender As Object, e As EventArgs)
        If txtAssemblyOutputFolder.Focused Then
            _assemblyOutputFolderSelectedManually = True
        End If
    End Sub

    Private Async Sub btnScanAssembly_Click(sender As Object, e As EventArgs)
        Dim asmPath As String = txtAssemblyInputPath.Text.Trim()
        If String.IsNullOrWhiteSpace(asmPath) OrElse Not File.Exists(asmPath) Then
            AppendAssemblyLog("[ASM][UI][WARN] Selecciona un ASM valido antes de escanear.")
            Return
        End If

        txtAssemblyBatchLog.Clear()
        dgvAssemblyComponents.Rows.Clear()
        _assemblyComponents.Clear()
        SetAssemblyBatchBusy(True)
        progressAssemblyBatch.Style = ProgressBarStyle.Marquee
        SetAssemblyBatchStatus("Escaneando ASM...", 5)
        AppendAssemblyLog("[ASM][UI][SCAN][TRY] " & asmPath)

        Dim logger As New AppLogger()

        Try
            Dim items As List(Of AssemblyComponentItem) =
                Await StaComInvoker.Run(Function() AssemblyComponentService.LoadAssemblyComponentItems(
                    asmPath,
                    chkAssemblyUniqueOnly.Checked,
                    False,
                    logger))

            AppendLines(logger.Messages, AddressOf AppendAssemblyLog)
            AppendLines(logger.Warnings, AddressOf AppendAssemblyLog)
            AppendLines(logger.Errors, AddressOf AppendAssemblyLog)

            _assemblyComponents = If(items, New List(Of AssemblyComponentItem)())
            _assemblyComponents.Insert(0, New AssemblyComponentItem With {
                .FullPath = asmPath,
                .Kind = "ASM",
                .DisplayName = "[ASM RAIZ] " & Path.GetFileName(asmPath),
                .Level = -1,
                .OccurrenceCount = 1
            })

            RebuildAssemblyComponentGrid()
            SetAssemblyBatchStatus("Escaneo completado", 100)
            AppendAssemblyLog("[ASM][UI][SCAN][OK] Componentes cargados: " & _assemblyComponents.Count.ToString(CultureInfo.InvariantCulture))
        Catch ex As Exception
            SetAssemblyBatchStatus("Escaneo con errores", 100)
            AppendAssemblyLog("[ASM][UI][SCAN][FAIL] " & ex.Message)
        Finally
            progressAssemblyBatch.Style = ProgressBarStyle.Blocks
            SetAssemblyBatchBusy(False)
        End Try
    End Sub

    Private Sub btnAssemblyApplyKeywords_Click(sender As Object, e As EventArgs)
        If _assemblyComponents.Count = 0 Then Return

        For rowIndex As Integer = 0 To dgvAssemblyComponents.Rows.Count - 1
            Dim row As DataGridViewRow = dgvAssemblyComponents.Rows(rowIndex)
            Dim item As AssemblyComponentItem = TryCast(row.Tag, AssemblyComponentItem)
            row.Cells("colInclude").Value = Not ShouldAutoUncheckAssemblyItem(item)
        Next

        UpdateAssemblyBatchSummary()
        AppendAssemblyLog("[ASM][UI][KEYWORDS][APPLY] Filtro aplicado sobre " & dgvAssemblyComponents.Rows.Count.ToString(CultureInfo.InvariantCulture) & " filas.")
    End Sub

    Private Sub btnAssemblyManageKeywords_Click(sender As Object, e As EventArgs)
        tabMain.SelectedTab = tabConfiguration
        If txtConfigAssemblyKeywords IsNot Nothing Then
            txtConfigAssemblyKeywords.Focus()
            txtConfigAssemblyKeywords.SelectAll()
        End If
    End Sub

    Private Sub btnAssemblyCheckAll_Click(sender As Object, e As EventArgs)
        SetAssemblyRowsChecked(True)
    End Sub

    Private Sub btnAssemblyUncheckAll_Click(sender As Object, e As EventArgs)
        SetAssemblyRowsChecked(False)
    End Sub

    Private Sub btnAssemblyCreateSelected_Click(sender As Object, e As EventArgs)
        Dim selectedPaths As List(Of String) = GetSelectedAssemblyComponentPaths()
        If selectedPaths.Count = 0 Then
            AppendAssemblyLog("[ASM][UI][WARN] No hay filas marcadas para generar.")
            Return
        End If

        BeginMasterOutputSession("crear_dft_asm", AddressOf AppendAssemblyLog)
        Dim outputFolder As String = MasterOutputPathService.GetSessionFolder()

        txtAssemblyBatchLog.Clear()
        ResetAssemblyBatchProgress()
        BeginAssemblyBatchOperation(selectedPaths.Count)
        SetAssemblyBatchBusy(True)

        Dim logger As New AppLogger()
        AddHandler logger.MessageLogged, AddressOf HandleAssemblyViewCreationLogProgress

        Try
            Dim engine As New ViewPlacementEngine(logger)
            Dim minimumVisualAreaRatio As Double = ReadMinimumVisualAreaRatio()
            Dim successCount As Integer = 0
            Dim lastSuccessfulOutputPath As String = String.Empty

            For index As Integer = 0 To selectedPaths.Count - 1
                Dim modelPath As String = selectedPaths(index)
                Dim logStartIndex As Integer = txtAssemblyBatchLog.TextLength
                Dim options As New ViewPlacementOptions() With {
                    .ModelPath = modelPath,
                    .MainTemplateDftPath = txtTemplateDftPath.Text.Trim(),
                    .CleanTemplateDftPath = txtCleanTemplateDftPath.Text.Trim(),
                    .OutputFolder = outputFolder,
                    .CreateIsometricView = True,
                    .CreateFlatPatternView = True,
                    .CreateMissingFlatPattern = False,
                    .ContinueWithoutFlatPattern = True,
                    .MinimumVisualAreaRatio = minimumVisualAreaRatio,
                    .LockPreferredTemplate = True,
                    .AllowOverwrite = False,
                    .AskBeforeOverwrite = True,
                    .SaveDraft = True,
                    .KeepDraftOpen = True,
                    .OpenSolidEdgeVisible = True
                }

                BeginAssemblyBatchItem(index + 1, selectedPaths.Count, modelPath)
                AppendAssemblyLog("============================================================")
                AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture, "[ASM][BATCH] Archivo {0}/{1}", index + 1, selectedPaths.Count))
                AppendAssemblyLog("Modelo=" & modelPath)
                AppendAssemblyLog("Carpeta salida=" & outputFolder)
                AppendAssemblyLog("Plantilla DFT=" & options.MainTemplateDftPath)
                AppendAssemblyLog("Plantilla limpia=" & options.CleanTemplateDftPath)
                AppendAssemblyLog("")

                Dim result As ViewPlacementResult = engine.GenerateDraftViewsOnly(options)
                AppendResultToLog(result, AddressOf AppendAssemblyLog)
                SavePerFileCreationLog(modelPath, outputFolder, result, ExtractAssemblyLogSegment(logStartIndex), AddressOf AppendAssemblyLog)
                CompleteAssemblyBatchItem(result.Success, result.OutputDftPath)

                If result.Success Then
                    successCount += 1
                    If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                        lastSuccessfulOutputPath = result.OutputDftPath
                        SetSelectedDimensionDftPaths(New String() {result.OutputDftPath})
                        SyncMetadataDftPathFromWorkspace(result.OutputDftPath)
                    End If
                    If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                        TryRunPostViewsPipeline(result.OutputDftPath, modelPath, AddressOf AppendAssemblyLog, batchMode:=True)
                    End If
                End If
            Next

            AppendAssemblyLog("============================================================")
            AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture, "[ASM][BATCH][SUMMARY] OK={0} TOTAL={1}", successCount, selectedPaths.Count))
            AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture, "[ASM][BATCH][TIME] Total={0}", GetAssemblyBatchElapsedText()))

            If successCount > 0 Then
                SetAssemblyBatchStatus("Proceso ASM terminado", 100)
                If Not String.IsNullOrWhiteSpace(lastSuccessfulOutputPath) Then
                    OpenProcessedDraft(lastSuccessfulOutputPath, AddressOf AppendAssemblyLog)
                End If
            Else
                SetAssemblyBatchStatus("Proceso ASM terminado con errores", 100)
            End If
        Catch ex As Exception
            SetAssemblyBatchStatus("Proceso ASM terminado con errores", 100)
            AppendAssemblyLog("[ASM][BATCH][FAIL] " & ex.Message)
        Finally
            RemoveHandler logger.MessageLogged, AddressOf HandleAssemblyViewCreationLogProgress
            EndAssemblyBatchOperation()
            SetAssemblyBatchBusy(False)
        End Try
    End Sub

    Private Sub RebuildAssemblyComponentGrid()
        dgvAssemblyComponents.Rows.Clear()

        For Each item In _assemblyComponents
            Dim rowIndex As Integer = dgvAssemblyComponents.Rows.Add(
                Not ShouldAutoUncheckAssemblyItem(item),
                item.Kind,
                If(item.Level < 0, item.DisplayName, Path.GetFileName(item.FullPath)),
                item.Level.ToString(CultureInfo.InvariantCulture),
                item.OccurrenceCount.ToString(CultureInfo.InvariantCulture),
                item.FullPath)

            Dim row As DataGridViewRow = dgvAssemblyComponents.Rows(rowIndex)
            row.Tag = item

            If item.Level < 0 Then
                row.DefaultCellStyle.Font = New Font(dgvAssemblyComponents.Font, FontStyle.Bold)
            End If
        Next

        UpdateAssemblyBatchSummary()
    End Sub

    Private Function GetSelectedAssemblyComponentPaths() As List(Of String)
        Dim selected As New List(Of String)()

        For Each row As DataGridViewRow In dgvAssemblyComponents.Rows
            If row.IsNewRow Then Continue For
            If Not Convert.ToBoolean(If(row.Cells("colInclude").Value, False)) Then Continue For

            Dim item As AssemblyComponentItem = TryCast(row.Tag, AssemblyComponentItem)
            If item Is Nothing OrElse String.IsNullOrWhiteSpace(item.FullPath) Then Continue For

            If Not selected.Contains(item.FullPath, StringComparer.OrdinalIgnoreCase) Then
                selected.Add(item.FullPath)
            End If
        Next

        Return selected
    End Function

    Private Function ShouldAutoUncheckAssemblyItem(item As AssemblyComponentItem) As Boolean
        If item Is Nothing Then Return False
        If item.Level < 0 Then Return False
        Return Not String.IsNullOrWhiteSpace(LaserCutPartFilters.FindMatchingExcludeKeyword(item.FullPath, ReadAssemblyExcludeKeywords()))
    End Function

    Private Function ReadAssemblyExcludeKeywords() As List(Of String)
        Dim tokens As New List(Of String)()
        tokens.AddRange(ParseExcludeKeywordText(If(txtConfigAssemblyKeywords Is Nothing, "", txtConfigAssemblyKeywords.Text)))
        tokens.AddRange(ParseExcludeKeywordText(If(txtAssemblyKeywords Is Nothing, "", txtAssemblyKeywords.Text)))

        If tokens.Count = 0 Then
            tokens.AddRange(_defaultAssemblyExcludeKeywords.
                Select(Function(token) token.Trim().ToLowerInvariant()).
                Where(Function(token) token.Length > 0))
        End If

        Return tokens.Distinct().ToList()
    End Function

    Private Shared Function ParseExcludeKeywordText(raw As String) As List(Of String)
        If String.IsNullOrWhiteSpace(raw) Then Return New List(Of String)()

        Dim separators As Char() = {ControlChars.Cr, ControlChars.Lf, ";"c, ","c, "|"c, ControlChars.Tab}
        Return raw.Split(separators, StringSplitOptions.RemoveEmptyEntries).
            Select(Function(token) token.Trim().ToLowerInvariant()).
            Where(Function(token) token.Length > 0).
            ToList()
    End Function

    Private Sub SetAssemblyRowsChecked(isChecked As Boolean)
        For Each row As DataGridViewRow In dgvAssemblyComponents.Rows
            If row.IsNewRow Then Continue For
            row.Cells("colInclude").Value = isChecked
        Next

        UpdateAssemblyBatchSummary()
    End Sub

    Private Sub UpdateAssemblyBatchSummary()
        Dim total As Integer = _assemblyComponents.Count
        Dim asmCount As Integer = _assemblyComponents.Where(Function(item) String.Equals(item.Kind, "ASM", StringComparison.OrdinalIgnoreCase)).Count()
        Dim parCount As Integer = _assemblyComponents.Where(Function(item) String.Equals(item.Kind, "PAR", StringComparison.OrdinalIgnoreCase)).Count()
        Dim psmCount As Integer = _assemblyComponents.Where(Function(item) String.Equals(item.Kind, "PSM", StringComparison.OrdinalIgnoreCase)).Count()
        Dim selectedCount As Integer = 0

        For Each row As DataGridViewRow In dgvAssemblyComponents.Rows
            If row.IsNewRow Then Continue For
            If Convert.ToBoolean(If(row.Cells("colInclude").Value, False)) Then
                selectedCount += 1
            End If
        Next

        lblAssemblyBatchSummary.Text = String.Format(CultureInfo.InvariantCulture,
                                                     "Total={0} | Seleccionados={1} | ASM={2} | PAR={3} | PSM={4}",
                                                     total,
                                                     selectedCount,
                                                     asmCount,
                                                     parCount,
                                                     psmCount)
    End Sub

    Private Sub dgvAssemblyComponents_CurrentCellDirtyStateChanged(sender As Object, e As EventArgs)
        If dgvAssemblyComponents.IsCurrentCellDirty Then
            dgvAssemblyComponents.CommitEdit(DataGridViewDataErrorContexts.Commit)
        End If
    End Sub

    Private Sub dgvAssemblyComponents_CellValueChanged(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        If dgvAssemblyComponents.Columns(e.ColumnIndex).Name <> "colInclude" Then Return

        Dim row As DataGridViewRow = dgvAssemblyComponents.Rows(e.RowIndex)
        Dim item As AssemblyComponentItem = TryCast(row.Tag, AssemblyComponentItem)
        If item IsNot Nothing AndAlso item.Level < 0 Then
            Dim newValue As Boolean = Convert.ToBoolean(If(row.Cells("colInclude").Value, False))
            For Each childRow As DataGridViewRow In dgvAssemblyComponents.Rows
                If childRow.Index = row.Index OrElse childRow.IsNewRow Then Continue For
                childRow.Cells("colInclude").Value = newValue
            Next
        End If

        UpdateAssemblyBatchSummary()
    End Sub

    Private Sub AppendAssemblyLog(message As String)
        AppendRichTextLog(txtAssemblyBatchLog, message)
    End Sub

    Private Function ExtractAssemblyLogSegment(startIndex As Integer) As String
        Dim safeStartIndex As Integer = Math.Max(0, Math.Min(startIndex, txtAssemblyBatchLog.TextLength))
        Return txtAssemblyBatchLog.Text.Substring(safeStartIndex)
    End Function

    Private Sub SetAssemblyBatchBusy(isBusy As Boolean)
        btnSelectAssemblyInput.Enabled = Not isBusy
        btnSelectAssemblyOutput.Enabled = Not isBusy
        btnScanAssembly.Enabled = Not isBusy
        btnAssemblyApplyKeywords.Enabled = Not isBusy
        btnAssemblyCheckAll.Enabled = Not isBusy
        btnAssemblyUncheckAll.Enabled = Not isBusy
        btnAssemblyCreateSelected.Enabled = Not isBusy
        chkAssemblyUniqueOnly.Enabled = Not isBusy
        txtAssemblyInputPath.Enabled = Not isBusy
        txtAssemblyOutputFolder.Enabled = Not isBusy
        txtAssemblyKeywords.Enabled = Not isBusy
        dgvAssemblyComponents.Enabled = Not isBusy
    End Sub

    Private Sub ResetAssemblyBatchProgress()
        _assemblyBatchUiTimer.Stop()
        _assemblyBatchOperationStopwatch = Nothing
        _assemblyBatchItemStopwatch = Nothing
        _assemblyBatchCurrentIndex = 0
        _assemblyBatchTotalItems = 0
        _assemblyBatchCurrentItemName = String.Empty
        _assemblyBatchStatusBaseText = "Preparado"
        progressAssemblyBatch.Value = 0
        lblAssemblyBatchStatus.Text = "Preparado"
    End Sub

    Private Sub BeginAssemblyBatchOperation(totalItems As Integer)
        _assemblyBatchCurrentIndex = 0
        _assemblyBatchTotalItems = Math.Max(0, totalItems)
        _assemblyBatchCurrentItemName = String.Empty
        _assemblyBatchOperationStopwatch = Stopwatch.StartNew()
        _assemblyBatchItemStopwatch = Nothing
        _assemblyBatchUiTimer.Start()
        _assemblyBatchStatusBaseText = "Preparando lote ASM"
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub BeginAssemblyBatchItem(currentIndex As Integer, totalItems As Integer, modelPath As String)
        _assemblyBatchCurrentIndex = Math.Max(0, currentIndex)
        _assemblyBatchTotalItems = Math.Max(_assemblyBatchTotalItems, totalItems)
        _assemblyBatchCurrentItemName = Path.GetFileName(modelPath)
        If _assemblyBatchItemStopwatch Is Nothing Then
            _assemblyBatchItemStopwatch = Stopwatch.StartNew()
        Else
            _assemblyBatchItemStopwatch.Restart()
        End If

        SetAssemblyBatchStatus(String.Format(CultureInfo.InvariantCulture, "Procesando ASM {0}/{1}", _assemblyBatchCurrentIndex, _assemblyBatchTotalItems),
                               Math.Min(95, 10 + CInt((_assemblyBatchCurrentIndex / Math.Max(1.0, CDbl(_assemblyBatchTotalItems))) * 80.0)))
        AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture,
                                        "[ASM][BATCH][START] Pieza {0}/{1} Nombre={2}",
                                        _assemblyBatchCurrentIndex,
                                        Math.Max(1, _assemblyBatchTotalItems),
                                        _assemblyBatchCurrentItemName))
    End Sub

    Private Sub CompleteAssemblyBatchItem(success As Boolean, outputDftPath As String)
        If _assemblyBatchItemStopwatch Is Nothing Then Return

        _assemblyBatchItemStopwatch.Stop()
        AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture,
                                        "[ASM][BATCH][END] Pieza {0}/{1} OK={2} Tiempo={3} DFT={4}",
                                        Math.Max(0, _assemblyBatchCurrentIndex),
                                        Math.Max(1, _assemblyBatchTotalItems),
                                        success.ToString(),
                                        FormatElapsed(_assemblyBatchItemStopwatch.Elapsed),
                                        If(String.IsNullOrWhiteSpace(outputDftPath), "(sin ruta)", outputDftPath)))
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub EndAssemblyBatchOperation()
        If _assemblyBatchItemStopwatch IsNot Nothing AndAlso _assemblyBatchItemStopwatch.IsRunning Then
            _assemblyBatchItemStopwatch.Stop()
        End If

        If _assemblyBatchOperationStopwatch IsNot Nothing AndAlso _assemblyBatchOperationStopwatch.IsRunning Then
            _assemblyBatchOperationStopwatch.Stop()
        End If

        _assemblyBatchUiTimer.Stop()
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub HandleAssemblyBatchUiTimerTick(sender As Object, e As EventArgs)
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub SetAssemblyBatchStatus(statusText As String, progressValue As Integer)
        progressAssemblyBatch.Value = Math.Max(progressAssemblyBatch.Minimum, Math.Min(progressAssemblyBatch.Maximum, progressValue))
        _assemblyBatchStatusBaseText = statusText
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub UpdateAssemblyBatchStatusLabel()
        Dim parts As New List(Of String)()
        If Not String.IsNullOrWhiteSpace(_assemblyBatchStatusBaseText) Then parts.Add(_assemblyBatchStatusBaseText)

        If _assemblyBatchTotalItems > 0 Then
            parts.Add(String.Format(CultureInfo.InvariantCulture, "Piezas {0}/{1}", Math.Min(_assemblyBatchCurrentIndex, _assemblyBatchTotalItems), _assemblyBatchTotalItems))
        End If

        If _assemblyBatchItemStopwatch IsNot Nothing Then
            parts.Add("Actual " & FormatElapsed(_assemblyBatchItemStopwatch.Elapsed))
        End If

        If _assemblyBatchOperationStopwatch IsNot Nothing Then
            parts.Add("Total " & FormatElapsed(_assemblyBatchOperationStopwatch.Elapsed))
        End If

        If Not String.IsNullOrWhiteSpace(_assemblyBatchCurrentItemName) Then
            parts.Add(_assemblyBatchCurrentItemName)
        End If

        lblAssemblyBatchStatus.Text = String.Join(" | ", parts)
    End Sub

    Private Function GetAssemblyBatchElapsedText() As String
        If _assemblyBatchOperationStopwatch Is Nothing Then Return "00:00"
        Return FormatElapsed(_assemblyBatchOperationStopwatch.Elapsed)
    End Function

    Private Sub HandleAssemblyViewCreationLogProgress(message As String)
        If String.IsNullOrWhiteSpace(message) Then Return

        If message.StartsWith("[SE][CONNECT][TRY]", StringComparison.OrdinalIgnoreCase) Then
            SetAssemblyBatchStatus("Conectando Solid Edge", Math.Max(progressAssemblyBatch.Value, 40))
        ElseIf message.StartsWith("[DFT][CREATE_FROM_TEMPLATE][TRY]", StringComparison.OrdinalIgnoreCase) Then
            SetAssemblyBatchStatus("Creando DFT", Math.Max(progressAssemblyBatch.Value, 55))
        ElseIf message.StartsWith("[VIEW][BASE][TRY]", StringComparison.OrdinalIgnoreCase) OrElse
               message.StartsWith("[VIEW][FOLD][ENTER]", StringComparison.OrdinalIgnoreCase) Then
            SetAssemblyBatchStatus("Insertando vistas", Math.Max(progressAssemblyBatch.Value, 65))
        ElseIf message.StartsWith("[PARTSLIST][ENTER]", StringComparison.OrdinalIgnoreCase) Then
            SetAssemblyBatchStatus("Insertando Part List / zonas", Math.Max(progressAssemblyBatch.Value, 75))
        ElseIf message.StartsWith("[VIEWLAYOUT][ENTER] Optimize layout in free template area", StringComparison.OrdinalIgnoreCase) Then
            SetAssemblyBatchStatus("Optimizando layout", Math.Max(progressAssemblyBatch.Value, 85))
        ElseIf message.StartsWith("[DFT][SAVE][TRY]", StringComparison.OrdinalIgnoreCase) Then
            SetAssemblyBatchStatus("Guardando DFT", Math.Max(progressAssemblyBatch.Value, 92))
        End If
    End Sub

    Private Sub InitializeMetadataTabVisual()
        If txtMetadataDftPath IsNot Nothing Then Return

        Dim rootLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 4,
            .Padding = New Padding(12)
        }
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 82.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 44.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 130.0F))

        Dim topLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 7,
            .RowCount = 2
        }
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 140.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 160.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 140.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 170.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 210.0F))
        topLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))
        topLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 42.0F))

        txtMetadataDftPath = New TextBox() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .BackColor = SystemColors.ControlLightLight
        }
        btnMetadataReadCurrentModel = New Button() With {.Text = "Cargar todo modelo", .Dock = DockStyle.Fill}
        btnMetadataReadModelData = New Button() With {.Text = "Rellenar datos modelo", .Dock = DockStyle.Fill}
        btnMetadataFillEmpty = New Button() With {.Text = "Rellenar vacios", .Dock = DockStyle.Fill}
        btnMetadataChooseDft = New Button() With {.Text = "Elegir DFT y cargar...", .Dock = DockStyle.Fill}
        btnMetadataApply = New Button() With {.Text = "Aplicar cajetin + PART_LIST al DFT", .Dock = DockStyle.Fill}

        topLayout.Controls.Add(New Label() With {.Text = "DFT cargado", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        topLayout.Controls.Add(txtMetadataDftPath, 1, 0)
        topLayout.Controls.Add(btnMetadataReadCurrentModel, 2, 0)
        topLayout.Controls.Add(btnMetadataReadModelData, 3, 0)
        topLayout.Controls.Add(btnMetadataFillEmpty, 4, 0)
        topLayout.Controls.Add(btnMetadataChooseDft, 5, 0)
        topLayout.Controls.Add(btnMetadataApply, 6, 0)
        topLayout.Controls.Add(New Label() With {
            .Text = "El modelo se toma del DFT cargado, de la pestaña DFT individual, del ASM activo o del .par/.psm con el mismo nombre que el DFT.",
            .Dock = DockStyle.Fill,
            .ForeColor = Color.FromArgb(90, 90, 90),
            .TextAlign = ContentAlignment.TopLeft
        }, 1, 1)
        topLayout.SetColumnSpan(topLayout.GetControlFromPosition(1, 1), 6)

        lblMetadataClienteSource = CreateMetadataSourceLabel()
        lblMetadataProyectoSource = CreateMetadataSourceLabel()
        lblMetadataPedidoSource = CreateMetadataSourceLabel()
        lblMetadataPlanoSource = CreateMetadataSourceLabel()
        lblMetadataTituloSource = CreateMetadataSourceLabel()
        lblMetadataRevisionSource = CreateMetadataSourceLabel()
        lblMetadataAutorSource = CreateMetadataSourceLabel()
        lblMetadataFechaSource = CreateMetadataSourceLabel()
        lblMetadataNumeroSource = CreateMetadataSourceLabel()
        lblMetadataCantidadSource = CreateMetadataSourceLabel()
        lblMetadataNombreArchivoSource = CreateMetadataSourceLabel()
        lblMetadataMaterialSource = CreateMetadataSourceLabel()
        lblMetadataEspesorSource = CreateMetadataSourceLabel()
        lblMetadataLhdSource = CreateMetadataSourceLabel()
        lblMetadataHSource = CreateMetadataSourceLabel()
        lblMetadataDSource = CreateMetadataSourceLabel()
        lblMetadataPesoSource = CreateMetadataSourceLabel()

        txtMetadataCliente = CreateMetadataTextBox(lblMetadataClienteSource)
        txtMetadataProyecto = CreateMetadataTextBox(lblMetadataProyectoSource)
        txtMetadataPedido = CreateMetadataTextBox(lblMetadataPedidoSource)
        txtMetadataPlano = CreateMetadataPlanoMirrorTextBox(lblMetadataPlanoSource)
        txtMetadataTitulo = CreateMetadataTextBox(lblMetadataTituloSource)
        txtMetadataRevision = CreateMetadataTextBox(lblMetadataRevisionSource)
        txtMetadataAutor = CreateMetadataTextBox(lblMetadataAutorSource)
        dtpMetadataFecha = CreateMetadataDatePicker(lblMetadataFechaSource)

        txtMetadataNumero = CreateMetadataTextBox(lblMetadataNumeroSource)
        txtMetadataCantidad = CreateMetadataTextBox(lblMetadataCantidadSource)
        txtMetadataNombreArchivo = CreateMetadataTextBox(lblMetadataNombreArchivoSource)
        txtMetadataMaterial = CreateMetadataTextBox(lblMetadataMaterialSource)
        txtMetadataEspesor = CreateMetadataTextBox(lblMetadataEspesorSource)
        txtMetadataL = CreateMetadataTextBox(lblMetadataLhdSource)
        txtMetadataH = CreateMetadataTextBox(lblMetadataHSource)
        txtMetadataD = CreateMetadataTextBox(lblMetadataDSource)
        txtMetadataPeso = CreateMetadataTextBox(lblMetadataPesoSource)

        Dim titleFieldsLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Top,
            .ColumnCount = 1,
            .RowCount = 8,
            .Padding = New Padding(0, 4, 0, 0)
        }
        For index As Integer = 0 To 7
            titleFieldsLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 26.0F))
        Next
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Titulo (cajetin)", txtMetadataTitulo, lblMetadataTituloSource), 0, 0)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Proyecto", txtMetadataProyecto, lblMetadataProyectoSource), 0, 1)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Cliente", txtMetadataCliente, lblMetadataClienteSource), 0, 2)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Plano (nº doc.)", txtMetadataPlano, lblMetadataPlanoSource), 0, 3)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Revision", txtMetadataRevision, lblMetadataRevisionSource), 0, 4)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Autor", txtMetadataAutor, lblMetadataAutorSource), 0, 5)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Pedido", txtMetadataPedido, lblMetadataPedidoSource), 0, 6)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Fecha plano", dtpMetadataFecha, lblMetadataFechaSource), 0, 7)

        picMetadataTitleBlockPreview = New PictureBox() With {
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .BackColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle
        }
        LoadMetadataPreviewImage(picMetadataTitleBlockPreview, ResolveMetadataAssetPath("titleblock_reference.jpg"), "Cajetin")
        AddHandler picMetadataTitleBlockPreview.Paint, AddressOf picMetadataTitleBlockPreview_Paint

        Dim separatorPanel As New Panel() With {
            .Dock = DockStyle.Fill,
            .BackColor = Color.FromArgb(230, 232, 236)
        }

        Dim partFieldsLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Top,
            .ColumnCount = 1,
            .RowCount = 9,
            .Padding = New Padding(0, 4, 0, 0)
        }
        For index As Integer = 0 To 8
            partFieldsLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        Next
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Nº (PART LIST)", txtMetadataNumero, lblMetadataNumeroSource), 0, 0)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Cantidad", txtMetadataCantidad, lblMetadataCantidadSource), 0, 1)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Nombre archivo", txtMetadataNombreArchivo, lblMetadataNombreArchivoSource), 0, 2)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Material", txtMetadataMaterial, lblMetadataMaterialSource), 0, 3)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Espesor", txtMetadataEspesor, lblMetadataEspesorSource), 0, 4)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("L (mm)", txtMetadataL, lblMetadataLhdSource), 0, 5)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("H (mm)", txtMetadataH, lblMetadataHSource), 0, 6)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("D / Ancho (mm)", txtMetadataD, lblMetadataDSource), 0, 7)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Peso", txtMetadataPeso, lblMetadataPesoSource), 0, 8)

        picMetadataPartListPreview = New PictureBox() With {
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .BackColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle
        }
        LoadMetadataPreviewImage(picMetadataPartListPreview, ResolveMetadataAssetPath("partlist_reference.jpg"), "Part List")
        AddHandler picMetadataPartListPreview.Paint, AddressOf picMetadataPartListPreview_Paint

        Dim metadataProgressLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 2
        }
        metadataProgressLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 18.0F))
        metadataProgressLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 22.0F))
        lblMetadataStatus = New Label() With {.Dock = DockStyle.Fill, .Text = "Preparado"}
        progressMetadata = New ProgressBar() With {.Dock = DockStyle.Fill, .Minimum = 0, .Maximum = 100}
        metadataProgressLayout.Controls.Add(lblMetadataStatus, 0, 0)
        metadataProgressLayout.Controls.Add(progressMetadata, 0, 1)

        Dim centerFieldsLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 2,
            .RowCount = 1,
            .Padding = New Padding(0),
            .Margin = New Padding(0)
        }
        centerFieldsLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0F))
        centerFieldsLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0F))
        centerFieldsLayout.Controls.Add(WrapMetadataSection("Campos del cajetin", titleFieldsLayout), 0, 0)
        centerFieldsLayout.Controls.Add(WrapMetadataSection("Campos del PART LIST", partFieldsLayout), 1, 0)

        Dim mainVerticalLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 3,
            .AutoScroll = True,
            .Margin = New Padding(0)
        }
        mainVerticalLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 24.0F))
        mainVerticalLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 48.0F))
        mainVerticalLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 28.0F))

        Dim topPartListSection As Control = WrapMetadataSection("Previsualizacion del PART LIST", picMetadataPartListPreview)
        Dim middleFieldsSection As Control = WrapMetadataSection("Campos de metadatos", centerFieldsLayout)
        Dim bottomTitleBlockSection As Control = WrapMetadataSection("Previsualizacion del cajetin", picMetadataTitleBlockPreview)

        mainVerticalLayout.Controls.Add(topPartListSection, 0, 0)
        mainVerticalLayout.Controls.Add(middleFieldsSection, 0, 1)
        mainVerticalLayout.Controls.Add(bottomTitleBlockSection, 0, 2)

        txtMetadataLog = New RichTextBox() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.Vertical
        }

        rootLayout.Controls.Add(topLayout, 0, 0)
        rootLayout.Controls.Add(mainVerticalLayout, 0, 1)
        rootLayout.Controls.Add(metadataProgressLayout, 0, 2)
        rootLayout.Controls.Add(txtMetadataLog, 0, 3)

        tabMetadata.Controls.Clear()
        tabMetadata.Controls.Add(rootLayout)

        AddHandler btnMetadataReadCurrentModel.Click, AddressOf btnMetadataReadCurrentModel_Click
        AddHandler btnMetadataReadModelData.Click, AddressOf btnMetadataReadModelData_Click
        AddHandler btnMetadataFillEmpty.Click, AddressOf btnMetadataFillEmpty_Click
        AddHandler btnMetadataChooseDft.Click, AddressOf btnMetadataChooseDft_Click
        AddHandler btnMetadataApply.Click, AddressOf btnMetadataApply_Click

        ClearMetadataUi()
        ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
        SyncMetadataDftPathFromWorkspace()
        RefreshMetadataPreviews()
    End Sub

    Private Sub InitializeMetadataTabCompact()
        If txtMetadataDftPath IsNot Nothing Then Return

        Dim rootLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 4,
            .Padding = New Padding(12)
        }
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 84.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 44.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 130.0F))

        Dim topLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 6,
            .RowCount = 2
        }
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 150.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 165.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 145.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 170.0F))
        topLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))
        topLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 42.0F))

        txtMetadataDftPath = New TextBox() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .BackColor = SystemColors.ControlLightLight
        }
        btnMetadataReadCurrentModel = New Button() With {.Text = "Cargar todo modelo", .Dock = DockStyle.Fill}
        btnMetadataReadModelData = New Button() With {.Text = "Rellenar datos modelo", .Dock = DockStyle.Fill}
        btnMetadataFillEmpty = New Button() With {.Text = "Rellenar vacios", .Dock = DockStyle.Fill}
        btnMetadataChooseDft = New Button() With {.Text = "Elegir DFT y cargar...", .Dock = DockStyle.Fill}
        btnMetadataApply = New Button() With {.Text = "Aplicar cajetin + PART_LIST al DFT", .Dock = DockStyle.Fill}

        Dim sourceHint As New Label() With {
            .Dock = DockStyle.Fill,
            .Text = "El modelo actual se toma de la pestana de DFT individual, del DFT cargado o del ASM activo.",
            .ForeColor = Color.FromArgb(90, 90, 90),
            .TextAlign = ContentAlignment.TopLeft
        }

        topLayout.Controls.Add(New Label() With {.Text = "DFT cargado", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        topLayout.Controls.Add(txtMetadataDftPath, 1, 0)
        topLayout.Controls.Add(btnMetadataReadCurrentModel, 2, 0)
        topLayout.Controls.Add(btnMetadataReadModelData, 3, 0)
        topLayout.Controls.Add(btnMetadataFillEmpty, 4, 0)
        topLayout.Controls.Add(btnMetadataChooseDft, 5, 0)
        topLayout.Controls.Add(sourceHint, 1, 1)
        topLayout.SetColumnSpan(sourceHint, 5)

        lblMetadataClienteSource = CreateMetadataSourceLabel()
        lblMetadataProyectoSource = CreateMetadataSourceLabel()
        lblMetadataPedidoSource = CreateMetadataSourceLabel()
        lblMetadataPlanoSource = CreateMetadataSourceLabel()
        lblMetadataTituloSource = CreateMetadataSourceLabel()
        lblMetadataRevisionSource = CreateMetadataSourceLabel()
        lblMetadataAutorSource = CreateMetadataSourceLabel()
        lblMetadataFechaSource = CreateMetadataSourceLabel()
        lblMetadataNumeroSource = CreateMetadataSourceLabel()
        lblMetadataCantidadSource = CreateMetadataSourceLabel()
        lblMetadataNombreArchivoSource = CreateMetadataSourceLabel()
        lblMetadataMaterialSource = CreateMetadataSourceLabel()
        lblMetadataEspesorSource = CreateMetadataSourceLabel()
        lblMetadataLhdSource = CreateMetadataSourceLabel()
        lblMetadataHSource = CreateMetadataSourceLabel()
        lblMetadataDSource = CreateMetadataSourceLabel()
        lblMetadataPesoSource = CreateMetadataSourceLabel()

        txtMetadataCliente = CreateMetadataTextBox(lblMetadataClienteSource)
        txtMetadataProyecto = CreateMetadataTextBox(lblMetadataProyectoSource)
        txtMetadataPedido = CreateMetadataTextBox(lblMetadataPedidoSource)
        txtMetadataPlano = CreateMetadataPlanoMirrorTextBox(lblMetadataPlanoSource)
        txtMetadataTitulo = CreateMetadataTextBox(lblMetadataTituloSource)
        txtMetadataRevision = CreateMetadataTextBox(lblMetadataRevisionSource)
        txtMetadataAutor = CreateMetadataTextBox(lblMetadataAutorSource)
        dtpMetadataFecha = CreateMetadataDatePicker(lblMetadataFechaSource)

        txtMetadataNumero = CreateMetadataTextBox(lblMetadataNumeroSource)
        txtMetadataCantidad = CreateMetadataTextBox(lblMetadataCantidadSource)
        txtMetadataNombreArchivo = CreateMetadataTextBox(lblMetadataNombreArchivoSource)
        txtMetadataMaterial = CreateMetadataTextBox(lblMetadataMaterialSource)
        txtMetadataEspesor = CreateMetadataTextBox(lblMetadataEspesorSource)
        txtMetadataL = CreateMetadataTextBox(lblMetadataLhdSource)
        txtMetadataH = CreateMetadataTextBox(lblMetadataHSource)
        txtMetadataD = CreateMetadataTextBox(lblMetadataDSource)
        txtMetadataPeso = CreateMetadataTextBox(lblMetadataPesoSource)

        Dim mainLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 2
        }
        mainLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 63.0F))
        mainLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 37.0F))

        Dim grpTitleBlock As New GroupBox() With {.Dock = DockStyle.Fill, .Text = "Datos del plano (CAJETIN)"}
        Dim grpPartList As New GroupBox() With {.Dock = DockStyle.Fill, .Text = "Datos de pieza (PART LIST)"}

        Dim titleGroupLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 2,
            .Padding = New Padding(8)
        }
        titleGroupLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 360.0F))
        titleGroupLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))

        Dim partGroupLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 2,
            .Padding = New Padding(8)
        }
        partGroupLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 250.0F))
        partGroupLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))

        Dim titleFieldsLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Top,
            .ColumnCount = 1,
            .RowCount = 8,
            .AutoSize = True
        }
        For index As Integer = 0 To 7
            titleFieldsLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))
        Next

        Dim partFieldsLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Top,
            .ColumnCount = 1,
            .RowCount = 9,
            .AutoSize = True
        }
        For index As Integer = 0 To 8
            partFieldsLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))
        Next

        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Titulo (cajetin)", txtMetadataTitulo, lblMetadataTituloSource), 0, 0)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Proyecto", txtMetadataProyecto, lblMetadataProyectoSource), 0, 1)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Cliente", txtMetadataCliente, lblMetadataClienteSource), 0, 2)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Plano (nº doc.)", txtMetadataPlano, lblMetadataPlanoSource), 0, 3)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Revision", txtMetadataRevision, lblMetadataRevisionSource), 0, 4)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Autor", txtMetadataAutor, lblMetadataAutorSource), 0, 5)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Pedido", txtMetadataPedido, lblMetadataPedidoSource), 0, 6)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Fecha plano", dtpMetadataFecha, lblMetadataFechaSource), 0, 7)

        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Nº (PART LIST)", txtMetadataNumero, lblMetadataNumeroSource), 0, 0)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Cantidad", txtMetadataCantidad, lblMetadataCantidadSource), 0, 1)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Nombre archivo", txtMetadataNombreArchivo, lblMetadataNombreArchivoSource), 0, 2)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Material", txtMetadataMaterial, lblMetadataMaterialSource), 0, 3)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Espesor", txtMetadataEspesor, lblMetadataEspesorSource), 0, 4)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("L (mm)", txtMetadataL, lblMetadataLhdSource), 0, 5)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("H (mm)", txtMetadataH, lblMetadataHSource), 0, 6)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("D / Ancho (mm)", txtMetadataD, lblMetadataDSource), 0, 7)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Peso", txtMetadataPeso, lblMetadataPesoSource), 0, 8)

        titleGroupLayout.Controls.Add(CreateMetadataReferencePanel(
            "Referencia visual del cajetin",
            ResolveMetadataAssetPath("titleblock_reference.jpg"),
            "Pon aqui el JPG/PNG del cajetin en Assets\\Metadata\\titleblock_reference.jpg"), 0, 0)
        titleGroupLayout.Controls.Add(titleFieldsLayout, 1, 0)

        partGroupLayout.Controls.Add(CreateMetadataReferencePanel(
            "Referencia visual del PART LIST",
            ResolveMetadataAssetPath("partlist_reference.jpg"),
            "Pon aqui el JPG/PNG del part list en Assets\\Metadata\\partlist_reference.jpg"), 0, 0)
        partGroupLayout.Controls.Add(partFieldsLayout, 1, 0)

        grpTitleBlock.Controls.Add(titleGroupLayout)
        grpPartList.Controls.Add(partGroupLayout)
        mainLayout.Controls.Add(grpTitleBlock, 0, 0)
        mainLayout.Controls.Add(grpPartList, 1, 0)

        Dim actionsPanel As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.LeftToRight,
            .WrapContents = False
        }
        btnMetadataChooseDft.AutoSize = True
        btnMetadataApply.AutoSize = True
        btnMetadataChooseDft.Height = 32
        btnMetadataApply.Height = 32
        actionsPanel.Controls.Add(btnMetadataChooseDft)
        actionsPanel.Controls.Add(btnMetadataApply)

        txtMetadataLog = New RichTextBox() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.Vertical
        }

        rootLayout.Controls.Add(topLayout, 0, 0)
        rootLayout.Controls.Add(mainLayout, 0, 1)
        rootLayout.Controls.Add(actionsPanel, 0, 2)
        rootLayout.Controls.Add(txtMetadataLog, 0, 3)

        tabMetadata.Controls.Clear()
        tabMetadata.Controls.Add(rootLayout)

        AddHandler btnMetadataReadCurrentModel.Click, AddressOf btnMetadataReadCurrentModel_Click
        AddHandler btnMetadataReadModelData.Click, AddressOf btnMetadataReadModelData_Click
        AddHandler btnMetadataFillEmpty.Click, AddressOf btnMetadataFillEmpty_Click
        AddHandler btnMetadataChooseDft.Click, AddressOf btnMetadataChooseDft_Click
        AddHandler btnMetadataApply.Click, AddressOf btnMetadataApply_Click

        ClearMetadataUi()
        ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
        SyncMetadataDftPathFromWorkspace()
    End Sub

    Private Sub InitializeMetadataTab()
        If txtMetadataDftPath IsNot Nothing Then Return

        Dim rootLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 4,
            .Padding = New Padding(12)
        }
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 74.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 46.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 170.0F))

        Dim topLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 5,
            .RowCount = 2
        }
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 150.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 150.0F))
        topLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 170.0F))
        topLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))
        topLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))

        txtMetadataDftPath = New TextBox() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .BackColor = SystemColors.ControlLightLight
        }
        btnMetadataReadCurrentModel = New Button() With {.Text = "Leer modelo actual", .Dock = DockStyle.Fill}
        btnMetadataFillEmpty = New Button() With {.Text = "Rellenar vacios", .Dock = DockStyle.Fill}
        btnMetadataChooseDft = New Button() With {.Text = "Elegir DFT y cargar...", .Dock = DockStyle.Fill}
        btnMetadataApply = New Button() With {.Text = "Aplicar cajetin + PART_LIST al DFT", .Dock = DockStyle.Fill}

        Dim sourceHint As New Label() With {
            .Dock = DockStyle.Fill,
            .Text = "El modelo actual se toma de la pestana de DFT individual o del ASM activo.",
            .ForeColor = Color.FromArgb(90, 90, 90),
            .TextAlign = ContentAlignment.MiddleLeft
        }

        topLayout.Controls.Add(New Label() With {.Text = "DFT cargado", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        topLayout.Controls.Add(txtMetadataDftPath, 1, 0)
        topLayout.Controls.Add(btnMetadataReadCurrentModel, 2, 0)
        topLayout.Controls.Add(btnMetadataFillEmpty, 3, 0)
        topLayout.Controls.Add(New Label() With {
            .Text = "Carga manual desde el boton inferior",
            .Dock = DockStyle.Fill,
            .ForeColor = Color.FromArgb(90, 90, 90),
            .TextAlign = ContentAlignment.MiddleLeft
        }, 4, 0)
        topLayout.Controls.Add(sourceHint, 1, 1)
        topLayout.SetColumnSpan(sourceHint, 4)

        Dim split As New SplitContainer() With {
            .Dock = DockStyle.Fill,
            .Orientation = Orientation.Vertical,
            .SplitterDistance = Math.Max(520, tabMetadata.Width \ 2)
        }

        Dim grpTitleBlock As New GroupBox() With {
            .Dock = DockStyle.Fill,
            .Text = "Datos del plano (CAJETIN)"
        }
        Dim grpPartList As New GroupBox() With {
            .Dock = DockStyle.Fill,
            .Text = "Datos de pieza (PART LIST)"
        }

        Dim titleLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 8,
            .Padding = New Padding(8)
        }
        For index As Integer = 0 To 7
            titleLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 34.0F))
        Next

        Dim partLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 9,
            .Padding = New Padding(8)
        }
        For index As Integer = 0 To 8
            partLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 34.0F))
        Next

        lblMetadataClienteSource = CreateMetadataSourceLabel()
        lblMetadataProyectoSource = CreateMetadataSourceLabel()
        lblMetadataPedidoSource = CreateMetadataSourceLabel()
        lblMetadataPlanoSource = CreateMetadataSourceLabel()
        lblMetadataTituloSource = CreateMetadataSourceLabel()
        lblMetadataRevisionSource = CreateMetadataSourceLabel()
        lblMetadataAutorSource = CreateMetadataSourceLabel()
        lblMetadataFechaSource = CreateMetadataSourceLabel()
        lblMetadataNumeroSource = CreateMetadataSourceLabel()
        lblMetadataCantidadSource = CreateMetadataSourceLabel()
        lblMetadataNombreArchivoSource = CreateMetadataSourceLabel()
        lblMetadataMaterialSource = CreateMetadataSourceLabel()
        lblMetadataEspesorSource = CreateMetadataSourceLabel()
        lblMetadataLhdSource = CreateMetadataSourceLabel()
        lblMetadataHSource = CreateMetadataSourceLabel()
        lblMetadataDSource = CreateMetadataSourceLabel()
        lblMetadataPesoSource = CreateMetadataSourceLabel()

        txtMetadataCliente = CreateMetadataTextBox(lblMetadataClienteSource)
        txtMetadataProyecto = CreateMetadataTextBox(lblMetadataProyectoSource)
        txtMetadataPedido = CreateMetadataTextBox(lblMetadataPedidoSource)
        txtMetadataPlano = CreateMetadataPlanoMirrorTextBox(lblMetadataPlanoSource)
        txtMetadataTitulo = CreateMetadataTextBox(lblMetadataTituloSource)
        txtMetadataRevision = CreateMetadataTextBox(lblMetadataRevisionSource)
        txtMetadataAutor = CreateMetadataTextBox(lblMetadataAutorSource)
        dtpMetadataFecha = CreateMetadataDatePicker(lblMetadataFechaSource)

        txtMetadataNumero = CreateMetadataTextBox(lblMetadataNumeroSource)
        txtMetadataCantidad = CreateMetadataTextBox(lblMetadataCantidadSource)
        txtMetadataNombreArchivo = CreateMetadataTextBox(lblMetadataNombreArchivoSource)
        txtMetadataMaterial = CreateMetadataTextBox(lblMetadataMaterialSource)
        txtMetadataEspesor = CreateMetadataTextBox(lblMetadataEspesorSource)
        txtMetadataL = CreateMetadataTextBox(lblMetadataLhdSource)
        txtMetadataH = CreateMetadataTextBox(lblMetadataHSource)
        txtMetadataD = CreateMetadataTextBox(lblMetadataDSource)
        txtMetadataPeso = CreateMetadataTextBox(lblMetadataPesoSource)

        titleLayout.Controls.Add(CreateMetadataFieldRow("Titulo", txtMetadataTitulo, lblMetadataTituloSource), 0, 0)
        titleLayout.Controls.Add(CreateMetadataFieldRow("Proyecto", txtMetadataProyecto, lblMetadataProyectoSource), 0, 1)
        titleLayout.Controls.Add(CreateMetadataFieldRow("Cliente", txtMetadataCliente, lblMetadataClienteSource), 0, 2)
        titleLayout.Controls.Add(CreateMetadataFieldRow("Plano (nº doc.)", txtMetadataPlano, lblMetadataPlanoSource), 0, 3)
        titleLayout.Controls.Add(CreateMetadataFieldRow("Revision", txtMetadataRevision, lblMetadataRevisionSource), 0, 4)
        titleLayout.Controls.Add(CreateMetadataFieldRow("Autor", txtMetadataAutor, lblMetadataAutorSource), 0, 5)
        titleLayout.Controls.Add(CreateMetadataFieldRow("Pedido", txtMetadataPedido, lblMetadataPedidoSource), 0, 6)
        titleLayout.Controls.Add(CreateMetadataFieldRow("Fecha plano", dtpMetadataFecha, lblMetadataFechaSource), 0, 7)

        partLayout.Controls.Add(CreateMetadataFieldRow("Nº", txtMetadataNumero, lblMetadataNumeroSource), 0, 0)
        partLayout.Controls.Add(CreateMetadataFieldRow("Cantidad", txtMetadataCantidad, lblMetadataCantidadSource), 0, 1)
        partLayout.Controls.Add(CreateMetadataFieldRow("Nombre archivo", txtMetadataNombreArchivo, lblMetadataNombreArchivoSource), 0, 2)
        partLayout.Controls.Add(CreateMetadataFieldRow("Material", txtMetadataMaterial, lblMetadataMaterialSource), 0, 3)
        partLayout.Controls.Add(CreateMetadataFieldRow("Espesor", txtMetadataEspesor, lblMetadataEspesorSource), 0, 4)
        partLayout.Controls.Add(CreateMetadataFieldRow("L", txtMetadataL, lblMetadataLhdSource), 0, 5)
        partLayout.Controls.Add(CreateMetadataFieldRow("H", txtMetadataH, lblMetadataHSource), 0, 6)
        partLayout.Controls.Add(CreateMetadataFieldRow("D", txtMetadataD, lblMetadataDSource), 0, 7)
        partLayout.Controls.Add(CreateMetadataFieldRow("Peso", txtMetadataPeso, lblMetadataPesoSource), 0, 8)

        grpTitleBlock.Controls.Add(titleLayout)
        grpPartList.Controls.Add(partLayout)
        split.Panel1.Controls.Add(grpTitleBlock)
        split.Panel2.Controls.Add(grpPartList)

        Dim actionsPanel As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.LeftToRight,
            .WrapContents = False
        }
        btnMetadataChooseDft.AutoSize = True
        btnMetadataApply.AutoSize = True
        btnMetadataChooseDft.Height = 32
        btnMetadataApply.Height = 32
        actionsPanel.Controls.Add(btnMetadataChooseDft)
        actionsPanel.Controls.Add(btnMetadataApply)

        txtMetadataLog = New RichTextBox() With {
            .Dock = DockStyle.Fill,
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.Vertical
        }

        rootLayout.Controls.Add(topLayout, 0, 0)
        rootLayout.Controls.Add(split, 0, 1)
        rootLayout.Controls.Add(actionsPanel, 0, 2)
        rootLayout.Controls.Add(txtMetadataLog, 0, 3)

        tabMetadata.Controls.Clear()
        tabMetadata.Controls.Add(rootLayout)

        AddHandler btnMetadataReadCurrentModel.Click, AddressOf btnMetadataReadCurrentModel_Click
        AddHandler btnMetadataFillEmpty.Click, AddressOf btnMetadataFillEmpty_Click
        AddHandler btnMetadataChooseDft.Click, AddressOf btnMetadataChooseDft_Click
        AddHandler btnMetadataApply.Click, AddressOf btnMetadataApply_Click

        ClearMetadataUi()
        ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
        SyncMetadataDftPathFromWorkspace()
    End Sub

    Private Function CreateMetadataFieldRow(caption As String, editor As Control, sourceLabel As Label) As Control
        Dim layout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .Margin = New Padding(0)
        }
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120.0F))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120.0F))

        Dim captionLabel As New Label() With {
            .Text = caption,
            .AutoSize = True,
            .Anchor = AnchorStyles.Left,
            .Margin = New Padding(0, 7, 6, 0)
        }

        editor.Dock = DockStyle.Fill
        sourceLabel.Dock = DockStyle.Fill
        sourceLabel.TextAlign = ContentAlignment.MiddleLeft

        layout.Controls.Add(captionLabel, 0, 0)
        layout.Controls.Add(editor, 1, 0)
        layout.Controls.Add(sourceLabel, 2, 0)

        Return layout
    End Function

    Private Function WrapMetadataSection(title As String, content As Control) As Control
        Dim group As New GroupBox() With {
            .Dock = DockStyle.Fill,
            .Text = title
        }
        content.Dock = DockStyle.Fill
        group.Controls.Add(content)
        Return group
    End Function

    Private Sub LoadMetadataPreviewImage(pictureBox As PictureBox, imagePath As String, placeholderKind As String)
        If pictureBox Is Nothing Then Return
        LoadWelcomeImageOrPlaceholder(pictureBox, imagePath, "Pon aqui la imagen de " & placeholderKind & " en " & imagePath)
    End Sub

    Private Sub RefreshMetadataPreviews()
        If picMetadataTitleBlockPreview IsNot Nothing Then picMetadataTitleBlockPreview.Invalidate()
        If picMetadataPartListPreview IsNot Nothing Then picMetadataPartListPreview.Invalidate()
    End Sub

    Private Sub picMetadataTitleBlockPreview_Paint(sender As Object, e As PaintEventArgs)
        Dim pictureBox As PictureBox = TryCast(sender, PictureBox)
        If pictureBox Is Nothing OrElse pictureBox.Image Is Nothing Then Return

        Dim imageRect As RectangleF = GetZoomImageRectangle(pictureBox)
        If imageRect.Width <= 0 OrElse imageRect.Height <= 0 Then Return

        Dim scaleX As Single = imageRect.Width / pictureBox.Image.Width
        Dim scaleY As Single = imageRect.Height / pictureBox.Image.Height

        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 84, 3, 92, 26, txtMetadataAutor.Text, 18.0F, Color.FromArgb(58, 139, 150))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 83, 34, 94, 28, dtpMetadataFecha.Value.ToString("dd.MM.yyyy"), 18.0F, Color.FromArgb(58, 139, 150))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 6, 61, 405, 33, txtMetadataProyecto.Text, 25.0F, Color.FromArgb(0, 0, 0))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 7, 108, 404, 36, txtMetadataTitulo.Text, 25.0F, Color.FromArgb(58, 139, 150))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 548, 2, 296, 24, txtMetadataCliente.Text, 17.0F, Color.FromArgb(0, 0, 0))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 548, 31, 242, 28, txtMetadataPedido.Text, 19.0F, Color.FromArgb(0, 0, 0))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 673, 61, 177, 22, txtMetadataPeso.Text, 16.0F, Color.FromArgb(58, 139, 150))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 669, 125, 145, 22, txtMetadataPlano.Text, 16.0F, Color.FromArgb(0, 0, 0))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 900, 95, 42, 23, txtMetadataRevision.Text, 12.0F, Color.FromArgb(58, 139, 150))
    End Sub

    Private Sub picMetadataPartListPreview_Paint(sender As Object, e As PaintEventArgs)
        Dim pictureBox As PictureBox = TryCast(sender, PictureBox)
        If pictureBox Is Nothing OrElse pictureBox.Image Is Nothing Then Return

        Dim imageRect As RectangleF = GetZoomImageRectangle(pictureBox)
        If imageRect.Width <= 0 OrElse imageRect.Height <= 0 Then Return

        Dim scaleX As Single = imageRect.Width / pictureBox.Image.Width
        Dim scaleY As Single = imageRect.Height / pictureBox.Image.Height

        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 6, 37, 28, 24, txtMetadataNumero.Text, 14.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 41, 37, 34, 24, txtMetadataCantidad.Text, 14.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 84, 37, 228, 24, txtMetadataNombreArchivo.Text, 13.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 320, 37, 315, 24, txtMetadataTitulo.Text, 13.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 644, 37, 383, 24, txtMetadataMaterial.Text, 13.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 1034, 37, 67, 24, txtMetadataEspesor.Text, 13.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 1106, 37, 77, 24, txtMetadataL.Text, 13.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 1187, 37, 79, 24, txtMetadataH.Text, 13.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 1267, 37, 79, 24, txtMetadataD.Text, 13.0F, Color.Black)
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 1350, 37, 77, 24, txtMetadataPeso.Text, 13.0F, Color.Black)
    End Sub

    Private Function GetZoomImageRectangle(pictureBox As PictureBox) As RectangleF
        If pictureBox Is Nothing OrElse pictureBox.Image Is Nothing Then Return RectangleF.Empty

        Dim imageWidth As Single = pictureBox.Image.Width
        Dim imageHeight As Single = pictureBox.Image.Height
        Dim boxWidth As Single = pictureBox.ClientSize.Width
        Dim boxHeight As Single = pictureBox.ClientSize.Height
        If imageWidth <= 0 OrElse imageHeight <= 0 OrElse boxWidth <= 0 OrElse boxHeight <= 0 Then Return RectangleF.Empty

        Dim imageRatio As Single = imageWidth / imageHeight
        Dim boxRatio As Single = boxWidth / boxHeight

        Dim drawWidth As Single
        Dim drawHeight As Single
        If imageRatio > boxRatio Then
            drawWidth = boxWidth
            drawHeight = boxWidth / imageRatio
        Else
            drawHeight = boxHeight
            drawWidth = boxHeight * imageRatio
        End If

        Dim offsetX As Single = (boxWidth - drawWidth) / 2.0F
        Dim offsetY As Single = (boxHeight - drawHeight) / 2.0F
        Return New RectangleF(offsetX, offsetY, drawWidth, drawHeight)
    End Function

    Private Sub DrawPreviewText(g As Graphics,
                                imageRect As RectangleF,
                                scaleX As Single,
                                scaleY As Single,
                                x As Single,
                                y As Single,
                                width As Single,
                                height As Single,
                                text As String,
                                baseFontSize As Single,
                                foreColor As Color)
        If g Is Nothing OrElse String.IsNullOrWhiteSpace(text) Then Return

        Dim target As New RectangleF(
            imageRect.Left + x * scaleX,
            imageRect.Top + y * scaleY,
            Math.Max(2.0F, width * scaleX),
            Math.Max(2.0F, height * scaleY))

        Using backBrush As New SolidBrush(Color.White)
            g.FillRectangle(backBrush, target)
        End Using

        Using font As New Font("Segoe UI", Math.Max(7.0F, baseFontSize * Math.Min(scaleX, scaleY)), FontStyle.Regular, GraphicsUnit.Pixel)
            Using brush As New SolidBrush(foreColor)
                Dim format As New StringFormat() With {
                    .Alignment = StringAlignment.Near,
                    .LineAlignment = StringAlignment.Center,
                    .Trimming = StringTrimming.EllipsisCharacter,
                    .FormatFlags = StringFormatFlags.NoWrap
                }
                g.DrawString(text, font, brush, target, format)
            End Using
        End Using
    End Sub

    Private Function CreateMetadataReferencePanel(title As String, imagePath As String, placeholderText As String) As Control
        Dim panel As New Panel() With {
            .Dock = DockStyle.Fill,
            .Padding = New Padding(0, 4, 8, 0)
        }

        Dim titleLabel As New Label() With {
            .Dock = DockStyle.Top,
            .Height = 20,
            .Text = title,
            .Font = New Font("Segoe UI", 9.0F, FontStyle.Bold),
            .ForeColor = Color.FromArgb(70, 70, 70)
        }

        Dim imageBox As New PictureBox() With {
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .BackColor = Color.FromArgb(248, 249, 251),
            .BorderStyle = BorderStyle.FixedSingle
        }

        Dim hintLabel As New Label() With {
            .Dock = DockStyle.Bottom,
            .Height = 38,
            .Text = imagePath,
            .ForeColor = Color.FromArgb(110, 110, 110),
            .Font = New Font("Consolas", 8.5F, FontStyle.Regular)
        }

        LoadWelcomeImageOrPlaceholder(imageBox, imagePath, placeholderText)
        panel.Controls.Add(imageBox)
        panel.Controls.Add(hintLabel)
        panel.Controls.Add(titleLabel)

        Return panel
    End Function

    Private Function CreateMetadataPlanoMirrorTextBox(sourceLabel As Label) As TextBox
        Return New TextBox() With {
            .Tag = sourceLabel,
            .ReadOnly = True,
            .BackColor = SystemColors.ControlLight,
            .Dock = DockStyle.Fill
        }
    End Function

    Private Sub SyncMetadataPlanoFromNombreArchivo()
        If txtMetadataPlano Is Nothing OrElse txtMetadataNombreArchivo Is Nothing Then Return

        txtMetadataPlano.Text = txtMetadataNombreArchivo.Text
        If lblMetadataPlanoSource Is Nothing Then Return

        Dim nombreSource As String = If(lblMetadataNombreArchivoSource Is Nothing, String.Empty, lblMetadataNombreArchivoSource.Text).Trim()
        lblMetadataPlanoSource.Text = If(String.IsNullOrWhiteSpace(nombreSource) OrElse String.Equals(nombreSource, "vacio", StringComparison.OrdinalIgnoreCase),
                                          "mismo que nombre archivo",
                                          nombreSource)
    End Sub

    Private Function CreateMetadataTextBox(sourceLabel As Label) As TextBox
        Dim textBox As New TextBox()
        textBox.Tag = sourceLabel
        AddHandler textBox.TextChanged, AddressOf MetadataTextEdited
        Return textBox
    End Function

    Private Function CreateMetadataDatePicker(sourceLabel As Label) As DateTimePicker
        Dim picker As New DateTimePicker() With {
            .Format = DateTimePickerFormat.Custom,
            .CustomFormat = "dd/MM/yyyy"
        }
        picker.Tag = sourceLabel
        AddHandler picker.ValueChanged, AddressOf MetadataDateEdited
        Return picker
    End Function

    Private Function CreateMetadataSourceLabel() As Label
        Return New Label() With {
            .Text = "vacio",
            .AutoEllipsis = True,
            .ForeColor = Color.FromArgb(90, 90, 90)
        }
    End Function

    Private Sub MetadataTextEdited(sender As Object, e As EventArgs)
        If _loadingMetadataProgrammatically Then Return

        Dim editor As Control = TryCast(sender, Control)
        Dim sourceLabel As Label = TryCast(If(editor Is Nothing, Nothing, editor.Tag), Label)
        If sourceLabel IsNot Nothing Then
            sourceLabel.Text = "manual"
        End If
        If ReferenceEquals(sender, txtMetadataNombreArchivo) Then
            SyncMetadataPlanoFromNombreArchivo()
        End If
        RefreshMetadataPreviews()
        SaveMetadataMemoryFromUi("manual_edit")
    End Sub

    Private Sub MetadataDateEdited(sender As Object, e As EventArgs)
        If _loadingMetadataProgrammatically Then Return

        Dim picker As DateTimePicker = TryCast(sender, DateTimePicker)
        Dim sourceLabel As Label = TryCast(If(picker Is Nothing, Nothing, picker.Tag), Label)
        If sourceLabel IsNot Nothing Then
            sourceLabel.Text = "manual"
        End If
        RefreshMetadataPreviews()
        SaveMetadataMemoryFromUi("manual_edit_fecha")
    End Sub

    Private Sub HandleMainTabSelectedIndexChanged(sender As Object, e As EventArgs)
        If tabMain Is Nothing OrElse tabMetadata Is Nothing Then Return
        If Not ReferenceEquals(tabMain.SelectedTab, tabMetadata) Then Return
        SyncMetadataDftPathFromWorkspace()
    End Sub

    Private Sub ClearMetadataUi()
        _loadingMetadataProgrammatically = True
        Try
            txtMetadataCliente.Text = String.Empty
            txtMetadataProyecto.Text = String.Empty
            txtMetadataPedido.Text = String.Empty
            txtMetadataPlano.Text = String.Empty
            txtMetadataTitulo.Text = String.Empty
            txtMetadataRevision.Text = String.Empty
            txtMetadataAutor.Text = String.Empty
            dtpMetadataFecha.Value = Date.Today
            txtMetadataNumero.Text = "1"
            txtMetadataCantidad.Text = "1"
            txtMetadataNombreArchivo.Text = String.Empty
            txtMetadataMaterial.Text = String.Empty
            txtMetadataEspesor.Text = String.Empty
            txtMetadataL.Text = String.Empty
            txtMetadataH.Text = String.Empty
            txtMetadataD.Text = String.Empty
            txtMetadataPeso.Text = String.Empty

            For Each labelControl In GetMetadataSourceLabels()
                labelControl.Text = "vacio"
            Next

            _loadedMetadataLinkedModelPath = String.Empty
        Finally
            _loadingMetadataProgrammatically = False
        End Try
        ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
        SyncMetadataDftPathFromWorkspace()
        SetMetadataStatus("Preparado", 0, False)
        RefreshMetadataPreviews()
    End Sub

    Private Function GetMetadataSourceLabels() As IEnumerable(Of Label)
        Return New Label() {
            lblMetadataClienteSource,
            lblMetadataProyectoSource,
            lblMetadataPedidoSource,
            lblMetadataPlanoSource,
            lblMetadataTituloSource,
            lblMetadataRevisionSource,
            lblMetadataAutorSource,
            lblMetadataFechaSource,
            lblMetadataNumeroSource,
            lblMetadataCantidadSource,
            lblMetadataNombreArchivoSource,
            lblMetadataMaterialSource,
            lblMetadataEspesorSource,
            lblMetadataLhdSource,
            lblMetadataHSource,
            lblMetadataDSource,
            lblMetadataPesoSource
        }.Where(Function(item) item IsNot Nothing)
    End Function

    Private Sub ApplyMetadataToUi(data As DrawingMetadataInput)
        If data Is Nothing Then Return

        _loadingMetadataProgrammatically = True
        Try
            txtMetadataCliente.Text = If(data.Cliente, String.Empty)
            txtMetadataProyecto.Text = If(data.Proyecto, String.Empty)
            txtMetadataPedido.Text = If(data.Pedido, String.Empty)
            txtMetadataTitulo.Text = If(data.Titulo, String.Empty)
            txtMetadataRevision.Text = If(data.Revision, String.Empty)
            txtMetadataAutor.Text = If(data.Autor, String.Empty)
            dtpMetadataFecha.Value = If(data.Fecha = Date.MinValue, Date.Today, data.Fecha)
            txtMetadataNumero.Text = If(String.IsNullOrWhiteSpace(data.Numero), "1", data.Numero)
            txtMetadataCantidad.Text = If(String.IsNullOrWhiteSpace(data.Cantidad), "1", data.Cantidad)
            txtMetadataNombreArchivo.Text = If(String.IsNullOrWhiteSpace(data.NombreArchivo), If(data.Plano, String.Empty), data.NombreArchivo)
            SyncMetadataPlanoFromNombreArchivo()
            txtMetadataMaterial.Text = If(data.Material, String.Empty)
            txtMetadataEspesor.Text = If(data.Espesor, String.Empty)
            txtMetadataL.Text = If(data.LargoL, String.Empty)
            txtMetadataH.Text = If(data.AltoH, String.Empty)
            txtMetadataD.Text = If(data.DatoD, String.Empty)
            txtMetadataPeso.Text = If(data.Peso, String.Empty)

            lblMetadataClienteSource.Text = NormalizeMetadataSource(data.ClienteSource)
            lblMetadataProyectoSource.Text = NormalizeMetadataSource(data.ProyectoSource)
            lblMetadataPedidoSource.Text = NormalizeMetadataSource(data.PedidoSource)
            lblMetadataTituloSource.Text = NormalizeMetadataSource(data.TituloSource)
            lblMetadataRevisionSource.Text = NormalizeMetadataSource(data.RevisionSource)
            lblMetadataAutorSource.Text = NormalizeMetadataSource(data.AutorSource)
            lblMetadataFechaSource.Text = NormalizeMetadataSource(data.FechaSource)
            lblMetadataNumeroSource.Text = NormalizeMetadataSource(data.NumeroSource)
            lblMetadataCantidadSource.Text = NormalizeMetadataSource(data.CantidadSource)
            lblMetadataNombreArchivoSource.Text = NormalizeMetadataSource(data.NombreArchivoSource)
            lblMetadataMaterialSource.Text = NormalizeMetadataSource(data.MaterialSource)
            lblMetadataEspesorSource.Text = NormalizeMetadataSource(data.EspesorSource)
            lblMetadataLhdSource.Text = NormalizeMetadataSource(data.LHDSource)
            lblMetadataHSource.Text = NormalizeMetadataSource(data.LHDSource)
            lblMetadataDSource.Text = NormalizeMetadataSource(data.LHDSource)
            lblMetadataPesoSource.Text = NormalizeMetadataSource(data.PesoSource)
        Finally
            _loadingMetadataProgrammatically = False
        End Try
        ApplyWorkContextFixedCajetinToUi()
        RefreshMetadataPreviews()
    End Sub

    Private Sub FillEmptyMetadataUiFields(data As DrawingMetadataInput)
        If data Is Nothing Then Return

        _loadingMetadataProgrammatically = True
        Try
            FillEmptyMetadataTextBox(txtMetadataCliente, data.Cliente, lblMetadataClienteSource, data.ClienteSource)
            FillEmptyMetadataTextBox(txtMetadataProyecto, data.Proyecto, lblMetadataProyectoSource, data.ProyectoSource)
            FillEmptyMetadataTextBox(txtMetadataPedido, data.Pedido, lblMetadataPedidoSource, data.PedidoSource)
            FillEmptyMetadataTextBox(txtMetadataTitulo, data.Titulo, lblMetadataTituloSource, data.TituloSource)
            FillEmptyMetadataTextBox(txtMetadataRevision, data.Revision, lblMetadataRevisionSource, data.RevisionSource)
            FillEmptyMetadataTextBox(txtMetadataAutor, data.Autor, lblMetadataAutorSource, data.AutorSource)
            If String.IsNullOrWhiteSpace(lblMetadataFechaSource.Text) OrElse
               String.Equals(lblMetadataFechaSource.Text, "vacio", StringComparison.OrdinalIgnoreCase) OrElse
               dtpMetadataFecha.Value.Date = Date.Today.Date Then
                dtpMetadataFecha.Value = If(data.Fecha = Date.MinValue, Date.Today, data.Fecha)
                lblMetadataFechaSource.Text = NormalizeMetadataSource(data.FechaSource)
            End If

            FillEmptyMetadataTextBox(txtMetadataNumero, data.Numero, lblMetadataNumeroSource, data.NumeroSource)
            FillEmptyMetadataTextBox(txtMetadataCantidad, data.Cantidad, lblMetadataCantidadSource, data.CantidadSource)
            FillEmptyMetadataTextBox(txtMetadataNombreArchivo, data.NombreArchivo, lblMetadataNombreArchivoSource, data.NombreArchivoSource)
            FillEmptyMetadataTextBox(txtMetadataMaterial, data.Material, lblMetadataMaterialSource, data.MaterialSource)
            FillEmptyMetadataTextBox(txtMetadataEspesor, data.Espesor, lblMetadataEspesorSource, data.EspesorSource)
            FillEmptyMetadataTextBox(txtMetadataL, data.LargoL, lblMetadataLhdSource, data.LHDSource)
            FillEmptyMetadataTextBox(txtMetadataH, data.AltoH, lblMetadataHSource, data.LHDSource)
            FillEmptyMetadataTextBox(txtMetadataD, data.DatoD, lblMetadataDSource, data.LHDSource)
            FillEmptyMetadataTextBox(txtMetadataPeso, data.Peso, lblMetadataPesoSource, data.PesoSource)
            SyncMetadataPlanoFromNombreArchivo()
        Finally
            _loadingMetadataProgrammatically = False
        End Try
        ApplyWorkContextFixedCajetinToUi()
        RefreshMetadataPreviews()
    End Sub

    Private Sub ApplyModelDataMetadataUiFields(data As DrawingMetadataInput)
        If data Is Nothing Then Return

        _loadingMetadataProgrammatically = True
        Try
            If Not String.IsNullOrWhiteSpace(data.NombreArchivo) Then
                txtMetadataNombreArchivo.Text = data.NombreArchivo
                lblMetadataNombreArchivoSource.Text = NormalizeMetadataSource(data.NombreArchivoSource)
            End If
            If Not String.IsNullOrWhiteSpace(data.Material) Then
                txtMetadataMaterial.Text = data.Material
                lblMetadataMaterialSource.Text = NormalizeMetadataSource(data.MaterialSource)
            End If
            If Not String.IsNullOrWhiteSpace(data.Espesor) Then
                txtMetadataEspesor.Text = data.Espesor
                lblMetadataEspesorSource.Text = NormalizeMetadataSource(data.EspesorSource)
            End If
            If Not String.IsNullOrWhiteSpace(data.LargoL) Then
                txtMetadataL.Text = data.LargoL
                lblMetadataLhdSource.Text = NormalizeMetadataSource(data.LHDSource)
            End If
            If Not String.IsNullOrWhiteSpace(data.AltoH) Then
                txtMetadataH.Text = data.AltoH
                lblMetadataHSource.Text = NormalizeMetadataSource(data.LHDSource)
            End If
            If Not String.IsNullOrWhiteSpace(data.DatoD) Then
                txtMetadataD.Text = data.DatoD
                lblMetadataDSource.Text = NormalizeMetadataSource(data.LHDSource)
            End If
            If Not String.IsNullOrWhiteSpace(data.Peso) Then
                txtMetadataPeso.Text = data.Peso
                lblMetadataPesoSource.Text = NormalizeMetadataSource(data.PesoSource)
            End If
            SyncMetadataPlanoFromNombreArchivo()
        Finally
            _loadingMetadataProgrammatically = False
        End Try
        RefreshMetadataPreviews()
    End Sub

    Private Sub FillEmptyMetadataTextBox(textBox As TextBox, value As String, sourceLabel As Label, sourceText As String)
        If textBox Is Nothing Then Return
        If Not String.IsNullOrWhiteSpace(textBox.Text) Then Return
        If String.IsNullOrWhiteSpace(value) Then Return

        textBox.Text = value
        If sourceLabel IsNot Nothing Then
            sourceLabel.Text = NormalizeMetadataSource(sourceText)
        End If
    End Sub

    Private Function BuildMetadataFromUi() As DrawingMetadataInput
        Dim data As New DrawingMetadataInput() With {
            .Cliente = txtMetadataCliente.Text.Trim(),
            .Proyecto = txtMetadataProyecto.Text.Trim(),
            .Pedido = txtMetadataPedido.Text.Trim(),
            .Titulo = txtMetadataTitulo.Text.Trim(),
            .Revision = txtMetadataRevision.Text.Trim(),
            .Autor = txtMetadataAutor.Text.Trim(),
            .Fecha = dtpMetadataFecha.Value.Date,
            .Numero = txtMetadataNumero.Text.Trim(),
            .Cantidad = txtMetadataCantidad.Text.Trim(),
            .NombreArchivo = txtMetadataNombreArchivo.Text.Trim(),
            .Denominacion = txtMetadataTitulo.Text.Trim(),
            .Material = txtMetadataMaterial.Text.Trim(),
            .Espesor = txtMetadataEspesor.Text.Trim(),
            .LargoL = txtMetadataL.Text.Trim(),
            .AltoH = txtMetadataH.Text.Trim(),
            .DatoD = txtMetadataD.Text.Trim(),
            .Peso = txtMetadataPeso.Text.Trim(),
            .LinkedModelPath = _loadedMetadataLinkedModelPath,
            .EspesorIsManual = IsManualMetadataSource(If(lblMetadataEspesorSource Is Nothing, String.Empty, lblMetadataEspesorSource.Text))
        }
        WorkContextPreferences.ApplyFixedCajetinToMetadata(WorkContextPreferences.GetActiveProfile(), data)
        data.Plano = data.NombreArchivo
        data.PlanoSource = If(String.IsNullOrWhiteSpace(data.NombreArchivoSource), "mismo que nombre archivo", data.NombreArchivoSource)
        Return data
    End Function

    Private Function IsManualMetadataSource(sourceText As String) As Boolean
        Return String.Equals(If(sourceText, String.Empty).Trim(), "manual", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Function IsCurrentMetadataMachinedPar() As Boolean
        Dim modelPath As String = _loadedMetadataLinkedModelPath
        If String.IsNullOrWhiteSpace(modelPath) Then
            modelPath = DrawingMetadataService.TryInferModelPathBesideDft(ResolveMetadataTargetDftPath())
        End If
        Return DrawingMetadataService.IsMachinedParContext(Nothing, modelPath)
    End Function

    Private Function NormalizeMetadataSource(sourceText As String) As String
        If String.IsNullOrWhiteSpace(sourceText) Then Return "vacio"
        Return sourceText.Trim()
    End Function

    Private Sub AppendMetadataLog(message As String)
        AppendRichTextLog(txtMetadataLog, message)
    End Sub

    Private Sub FlushMetadataLogger(logger As AppLogger)
        If logger Is Nothing Then Return
        AppendLines(logger.Messages, AddressOf AppendMetadataLog)
        AppendLines(logger.Warnings, AddressOf AppendMetadataLog)
        AppendLines(logger.Errors, AddressOf AppendMetadataLog)
    End Sub

    Private Function GetPreferredMetadataModelPath() As String
        If IsValidSolidEdgeModelPath(_loadedMetadataLinkedModelPath) Then
            Return _loadedMetadataLinkedModelPath
        End If

        Dim selectedPaths As List(Of String) = GetSelectedModelPaths()
        If selectedPaths.Count > 0 AndAlso File.Exists(selectedPaths(0)) Then
            Return selectedPaths(0)
        End If

        Dim asmPath As String = If(txtAssemblyInputPath Is Nothing, String.Empty, txtAssemblyInputPath.Text.Trim())
        If IsValidSolidEdgeModelPath(asmPath) Then
            Return asmPath
        End If

        If txtModelPath IsNot Nothing Then
            Dim singlePath As String = txtModelPath.Text.Trim()
            If IsValidSolidEdgeModelPath(singlePath) Then
                Return singlePath
            End If
        End If

        Dim dftPath As String = ResolveMetadataTargetDftPath()
        Dim besideModel As String = DrawingMetadataService.TryInferModelPathBesideDft(dftPath)
        If IsValidSolidEdgeModelPath(besideModel) Then
            Return besideModel
        End If

        Return String.Empty
    End Function

    Private Async Function ResolveMetadataModelPathAsync() As Task(Of String)
        Dim directPath As String = GetPreferredMetadataModelPath()
        If IsValidSolidEdgeModelPath(directPath) Then Return directPath

        Dim dftPath As String = ResolveMetadataTargetDftPath()
        If Not IsExistingDftPath(dftPath) Then Return String.Empty

        Dim logger As New AppLogger()
        Dim resolved As String = Await StaComInvoker.Run(
            Function() DrawingMetadataService.TryResolveModelPathForMetadata(dftPath, String.Empty, True, logger))
        FlushMetadataLogger(logger)
        Return If(resolved, String.Empty).Trim()
    End Function

    Private Function ResolveMetadataTargetDftPathForLoad() As String
        Dim dftPath As String = ResolveMetadataTargetDftPath()
        If IsExistingDftPath(dftPath) Then Return dftPath
        Return String.Empty
    End Function

    Private Sub WarnMetadataSourceMissing(actionText As String)
        Dim message As String =
            "No se ha encontrado un modelo (.par/.psm/.asm) ni un DFT cargado para " & actionText & "." & Environment.NewLine & Environment.NewLine &
            "Selecciona un modelo en la pestaña DFT individual, genera un DFT o usa ""Elegir DFT y cargar...""."
        AppendMetadataLog("[METADATA][UI][WARN] " & message.Replace(Environment.NewLine, " "))
        MessageBox.Show(Me, message, "Metadatos", MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

    Private Function ResolveMetadataAssetPath(fileName As String) As String
        Return AppPaths.ResolveMetadataAsset(fileName)
    End Function

    Private Sub SetMetadataBusy(isBusy As Boolean, statusText As String, progressValue As Integer, useMarquee As Boolean)
        If btnMetadataReadCurrentModel IsNot Nothing Then btnMetadataReadCurrentModel.Enabled = Not isBusy
        If btnMetadataReadModelData IsNot Nothing Then btnMetadataReadModelData.Enabled = Not isBusy
        If btnMetadataFillEmpty IsNot Nothing Then btnMetadataFillEmpty.Enabled = Not isBusy
        If btnMetadataChooseDft IsNot Nothing Then btnMetadataChooseDft.Enabled = Not isBusy
        If btnMetadataApply IsNot Nothing Then btnMetadataApply.Enabled = Not isBusy

        If isBusy Then
            If _metadataOperationStopwatch Is Nothing OrElse Not _metadataOperationStopwatch.IsRunning Then
                _metadataOperationStopwatch = Stopwatch.StartNew()
            End If
            _metadataUiTimer.Start()
        Else
            If _metadataOperationStopwatch IsNot Nothing AndAlso _metadataOperationStopwatch.IsRunning Then
                _metadataOperationStopwatch.Stop()
            End If
            _metadataUiTimer.Stop()
        End If

        If progressMetadata IsNot Nothing Then
            progressMetadata.Style = If(useMarquee, ProgressBarStyle.Marquee, ProgressBarStyle.Blocks)
            If Not useMarquee Then
                progressMetadata.Value = Math.Max(progressMetadata.Minimum, Math.Min(progressMetadata.Maximum, progressValue))
            End If
        End If

        SetMetadataStatus(statusText, progressValue, useMarquee)
    End Sub

    Private Sub SetMetadataStatus(statusText As String, progressValue As Integer, useMarquee As Boolean)
        _metadataStatusBaseText = NormalizeStatusBaseText(If(statusText, "Preparado"))
        If String.Equals(_metadataStatusBaseText, "Preparado", StringComparison.OrdinalIgnoreCase) AndAlso progressValue <= 0 Then
            _metadataOperationStopwatch = Nothing
        End If

        If progressMetadata IsNot Nothing AndAlso Not useMarquee Then
            progressMetadata.Value = Math.Max(progressMetadata.Minimum, Math.Min(progressMetadata.Maximum, progressValue))
        End If

        RefreshMetadataStatus()
    End Sub

    Private Sub HandleMetadataUiTimerTick(sender As Object, e As EventArgs)
        RefreshMetadataStatus()
    End Sub

    Private Sub RefreshMetadataStatus()
        If lblMetadataStatus Is Nothing Then Return

        Dim parts As New List(Of String)()
        If Not String.IsNullOrWhiteSpace(_metadataStatusBaseText) Then
            parts.Add(_metadataStatusBaseText)
        End If

        If _metadataOperationStopwatch IsNot Nothing Then
            parts.Add("Total " & FormatElapsed(_metadataOperationStopwatch.Elapsed))
        End If

        lblMetadataStatus.Text = String.Join(" | ", parts)
    End Sub

    Private Function ResolveWorkspaceDftPath() As String
        For Each path In _selectedDimensionDftPaths
            If IsExistingDftPath(path) Then Return path.Trim()
        Next

        If txtDimensionDftPath IsNot Nothing Then
            Dim rawSelection As String = txtDimensionDftPath.Text.Trim()
            If IsExistingDftPath(rawSelection) Then Return rawSelection
        End If

        Dim previewPath As String = If(txtDraftOutputPreview Is Nothing, String.Empty, txtDraftOutputPreview.Text.Trim())
        If IsExistingDftPath(previewPath) Then Return previewPath

        If IsExistingDftPath(_loadedMetadataDftPath) Then Return _loadedMetadataDftPath

        Dim typedPath As String = If(txtMetadataDftPath Is Nothing, String.Empty, txtMetadataDftPath.Text.Trim())
        If IsExistingDftPath(typedPath) Then Return typedPath

        Dim remembered = MetadataPreferences.Load()
        If remembered IsNot Nothing AndAlso IsExistingDftPath(remembered.LastDftPath) Then
            Return remembered.LastDftPath
        End If

        Return String.Empty
    End Function

    Private Function IsExistingDftPath(path As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(path) AndAlso
               File.Exists(path) AndAlso
               String.Equals(IO.Path.GetExtension(path), ".dft", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Sub SyncMetadataDftPathFromWorkspace(Optional explicitPath As String = Nothing)
        If txtMetadataDftPath Is Nothing Then Return

        Dim path As String = If(IsExistingDftPath(explicitPath), explicitPath.Trim(), ResolveWorkspaceDftPath())
        If Not IsExistingDftPath(path) Then Return

        _loadingMetadataProgrammatically = True
        Try
            _loadedMetadataDftPath = path
            txtMetadataDftPath.Text = path
            Dim besideModel As String = DrawingMetadataService.TryInferModelPathBesideDft(path)
            If IsValidSolidEdgeModelPath(besideModel) Then
                _loadedMetadataLinkedModelPath = besideModel
            End If
        Finally
            _loadingMetadataProgrammatically = False
        End Try
    End Sub

    Private Sub SaveMetadataMemoryFromUi(context As String)
        Try
            Dim snapshot = MetadataPreferences.Load()
            Dim dftPath As String = ResolveMetadataTargetDftPath()
            If String.IsNullOrWhiteSpace(dftPath) Then dftPath = snapshot.LastDftPath
            Dim input = BuildMetadataFromUi()
            If IsCurrentMetadataMachinedPar() AndAlso Not input.EspesorIsManual Then
                input.Espesor = String.Empty
            End If
            MetadataPreferences.CopyFromInput(snapshot, input, dftPath)
            If MetadataPreferences.TrySave(snapshot) Then
                AppendMetadataLog("[METADATA][MEMORY_SAVE] context=" & If(context, String.Empty))
            End If
        Catch ex As Exception
            AppendMetadataLog("[METADATA][MEMORY_SAVE][FAIL] " & ex.Message)
        End Try
    End Sub

    Private Sub ApplyMetadataMemoryToEmptyUi(applyCajetin As Boolean, applyPartList As Boolean)
        Dim snapshot = MetadataPreferences.Load()
        If snapshot Is Nothing Then Return

        Dim applied As Integer = 0
        _loadingMetadataProgrammatically = True
        Try
            If applyCajetin Then
                ApplyMemoryTextIfEmpty(txtMetadataCliente, snapshot.Cliente, lblMetadataClienteSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataProyecto, snapshot.Proyecto, lblMetadataProyectoSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataPedido, snapshot.Pedido, lblMetadataPedidoSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataTitulo, snapshot.Titulo, lblMetadataTituloSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataRevision, snapshot.Revision, lblMetadataRevisionSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataAutor, snapshot.Autor, lblMetadataAutorSource, applied)

                If lblMetadataFechaSource IsNot Nothing AndAlso
                   (String.IsNullOrWhiteSpace(lblMetadataFechaSource.Text) OrElse
                    String.Equals(lblMetadataFechaSource.Text, "vacio", StringComparison.OrdinalIgnoreCase) OrElse
                    dtpMetadataFecha.Value.Date = Date.Today.Date) Then
                    Dim rememberedDate As Date
                    If Date.TryParseExact(snapshot.FechaIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, rememberedDate) Then
                        dtpMetadataFecha.Value = rememberedDate
                        lblMetadataFechaSource.Text = "memoria ultimo cargado"
                        applied += 1
                    End If
                End If
            End If

            If applyPartList Then
                ApplyMemoryTextIfEmpty(txtMetadataNumero, snapshot.Numero, lblMetadataNumeroSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataCantidad, snapshot.Cantidad, lblMetadataCantidadSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataNombreArchivo, snapshot.NombreArchivo, lblMetadataNombreArchivoSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataMaterial, snapshot.Material, lblMetadataMaterialSource, applied)
                If Not IsCurrentMetadataMachinedPar() Then
                    ApplyMemoryTextIfEmpty(txtMetadataEspesor, snapshot.Espesor, lblMetadataEspesorSource, applied)
                End If
                ApplyMemoryTextIfEmpty(txtMetadataL, snapshot.LargoL, lblMetadataLhdSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataH, snapshot.AltoH, lblMetadataHSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataD, snapshot.DatoD, lblMetadataDSource, applied)
                ApplyMemoryTextIfEmpty(txtMetadataPeso, snapshot.Peso, lblMetadataPesoSource, applied)
            End If
        Finally
            _loadingMetadataProgrammatically = False
        End Try

        SyncMetadataPlanoFromNombreArchivo()
        If applied > 0 Then
            AppendMetadataLog("[METADATA][MEMORY_APPLY_EMPTY] count=" & applied.ToString(CultureInfo.InvariantCulture))
            RefreshMetadataPreviews()
        End If

        ApplyWorkContextFixedCajetinToUi()
    End Sub

    Private Shared Sub ApplyMemoryTextIfEmpty(textBox As TextBox,
                                            rememberedValue As String,
                                            sourceLabel As Label,
                                            ByRef applied As Integer)
        If textBox Is Nothing OrElse Not String.IsNullOrWhiteSpace(textBox.Text.Trim()) Then Return
        If String.IsNullOrWhiteSpace(rememberedValue) Then Return
        textBox.Text = rememberedValue.Trim()
        If sourceLabel IsNot Nothing Then sourceLabel.Text = "memoria ultimo cargado"
        applied += 1
    End Sub

    Private Function ResolveMetadataTargetDftPath() As String
        Return ResolveWorkspaceDftPath()
    End Function

    Private Async Sub btnMetadataReadCurrentModel_Click(sender As Object, e As EventArgs)
        Dim modelPath As String = Await ResolveMetadataModelPathAsync()
        Dim dftPath As String = ResolveMetadataTargetDftPathForLoad()

        If Not IsValidSolidEdgeModelPath(modelPath) AndAlso Not IsExistingDftPath(dftPath) Then
            WarnMetadataSourceMissing("cargar los metadatos")
            Return
        End If

        SetMetadataBusy(True, "Leyendo todos los datos...", 25, True)
        Cursor = Cursors.WaitCursor

        Dim logger As New AppLogger()
        Try
            Dim data As DrawingMetadataInput = Nothing
            Dim ok As Boolean = False

            If IsValidSolidEdgeModelPath(modelPath) Then
                AppendMetadataLog("[METADATA][MODEL][TRY] " & modelPath)
                ok = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromModelFile(modelPath, True, logger, data))
            Else
                AppendMetadataLog("[METADATA][DFT][TRY] " & dftPath)
                ok = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(dftPath, True, logger, data))
            End If
            FlushMetadataLogger(logger)

            If Not ok OrElse data Is Nothing Then
                AppendMetadataLog("[METADATA][MODEL][WARN] No se pudo cargar informacion del modelo o del DFT.")
                MessageBox.Show(Me, "No se pudo leer el modelo ni el DFT enlazado.", "Metadatos", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If

            ApplyMetadataToUi(data)
            If IsValidSolidEdgeModelPath(modelPath) Then
                _loadedMetadataLinkedModelPath = modelPath
            ElseIf IsValidSolidEdgeModelPath(data.LinkedModelPath) Then
                _loadedMetadataLinkedModelPath = data.LinkedModelPath
            End If
            SaveMetadataMemoryFromUi("read_model")
            AppendMetadataLog("[METADATA][MODEL][OK] Datos cargados en la pestaña.")
            SetMetadataStatus("Metadatos cargados", 100, False)
        Catch ex As Exception
            AppendMetadataLog("[METADATA][MODEL][FAIL] " & ex.Message)
            SetMetadataStatus("Error al leer metadatos", 100, False)
        Finally
            Cursor = Cursors.Default
            SetMetadataBusy(False, If(lblMetadataStatus Is Nothing, "Preparado", lblMetadataStatus.Text), If(progressMetadata Is Nothing, 0, progressMetadata.Value), False)
        End Try
    End Sub

    Private Async Sub btnMetadataReadModelData_Click(sender As Object, e As EventArgs)
        Dim modelPath As String = Await ResolveMetadataModelPathAsync()
        Dim dftPath As String = ResolveMetadataTargetDftPathForLoad()

        If Not IsValidSolidEdgeModelPath(modelPath) AndAlso Not IsExistingDftPath(dftPath) Then
            WarnMetadataSourceMissing("rellenar peso y dimensiones")
            Return
        End If

        SetMetadataBusy(True, "Leyendo peso y dimensiones...", 35, True)
        Cursor = Cursors.WaitCursor

        Dim logger As New AppLogger()
        Try
            Dim data As DrawingMetadataInput = Nothing
            Dim ok As Boolean = False

            If IsValidSolidEdgeModelPath(modelPath) Then
                AppendMetadataLog("[METADATA][MODEL_DATA][TRY] " & modelPath)
                ok = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromModelFile(modelPath, True, logger, data))
            Else
                AppendMetadataLog("[METADATA][MODEL_DATA][DFT][TRY] " & dftPath)
                ok = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(dftPath, True, logger, data))
            End If
            FlushMetadataLogger(logger)

            If Not ok OrElse data Is Nothing Then
                AppendMetadataLog("[METADATA][MODEL_DATA][WARN] No se pudo leer el modelo o el DFT.")
                MessageBox.Show(Me, "No se pudo leer peso, material ni dimensiones.", "Metadatos", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If

            ApplyModelDataMetadataUiFields(data)
            If IsValidSolidEdgeModelPath(modelPath) Then
                _loadedMetadataLinkedModelPath = modelPath
            ElseIf IsValidSolidEdgeModelPath(data.LinkedModelPath) Then
                _loadedMetadataLinkedModelPath = data.LinkedModelPath
            End If
            AppendMetadataLog("[METADATA][MODEL_DATA][OK] Peso, material, espesor y dimensiones actualizados.")
            SetMetadataStatus("Datos fisicos cargados", 100, False)
        Catch ex As Exception
            AppendMetadataLog("[METADATA][MODEL_DATA][FAIL] " & ex.Message)
            SetMetadataStatus("Error al leer datos fisicos", 100, False)
        Finally
            Cursor = Cursors.Default
            SetMetadataBusy(False, If(lblMetadataStatus Is Nothing, "Preparado", lblMetadataStatus.Text), If(progressMetadata Is Nothing, 0, progressMetadata.Value), False)
        End Try
    End Sub

    Private Async Sub btnMetadataFillEmpty_Click(sender As Object, e As EventArgs)
        Dim modelPath As String = Await ResolveMetadataModelPathAsync()
        Dim dftPath As String = ResolveMetadataTargetDftPathForLoad()

        If Not IsValidSolidEdgeModelPath(modelPath) AndAlso Not IsExistingDftPath(dftPath) Then
            WarnMetadataSourceMissing("completar campos vacios")
            Return
        End If

        SetMetadataBusy(True, "Completando campos vacios...", 45, True)
        Cursor = Cursors.WaitCursor

        Dim logger As New AppLogger()
        Try
            Dim data As DrawingMetadataInput = Nothing
            Dim ok As Boolean = False

            If IsValidSolidEdgeModelPath(modelPath) Then
                AppendMetadataLog("[METADATA][FILL][TRY] " & modelPath)
                ok = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromModelFile(modelPath, True, logger, data))
            Else
                AppendMetadataLog("[METADATA][FILL][DFT][TRY] " & dftPath)
                ok = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(dftPath, True, logger, data))
            End If
            FlushMetadataLogger(logger)

            If Not ok OrElse data Is Nothing Then
                AppendMetadataLog("[METADATA][FILL][WARN] No se pudo leer el modelo o el DFT para completar vacios.")
                MessageBox.Show(Me, "No se pudo leer datos para completar los campos vacios.", "Metadatos", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If

            FillEmptyMetadataUiFields(data)
            ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
            If IsValidSolidEdgeModelPath(modelPath) Then
                _loadedMetadataLinkedModelPath = modelPath
            ElseIf IsValidSolidEdgeModelPath(data.LinkedModelPath) Then
                _loadedMetadataLinkedModelPath = data.LinkedModelPath
            End If
            SaveMetadataMemoryFromUi("fill_empty")
            AppendMetadataLog("[METADATA][FILL][OK] Campos vacios completados.")
            SetMetadataStatus("Campos vacios completados", 100, False)
        Catch ex As Exception
            AppendMetadataLog("[METADATA][FILL][FAIL] " & ex.Message)
            SetMetadataStatus("Error al completar vacios", 100, False)
        Finally
            Cursor = Cursors.Default
            SetMetadataBusy(False, If(lblMetadataStatus Is Nothing, "Preparado", lblMetadataStatus.Text), If(progressMetadata Is Nothing, 0, progressMetadata.Value), False)
        End Try
    End Sub

    Private Async Sub btnMetadataChooseDft_Click(sender As Object, e As EventArgs)
        Using dialog As New OpenFileDialog()
            dialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
            dialog.CheckFileExists = True
            Dim defaultPath As String = ResolveWorkspaceDftPath()
            If IsExistingDftPath(defaultPath) Then
                dialog.InitialDirectory = Path.GetDirectoryName(defaultPath)
                dialog.FileName = Path.GetFileName(defaultPath)
            ElseIf Directory.Exists(txtOutputFolder.Text.Trim()) Then
                dialog.InitialDirectory = txtOutputFolder.Text.Trim()
            End If

            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return

            txtMetadataLog.Clear()
            txtMetadataDftPath.Text = dialog.FileName
            _loadedMetadataDftPath = dialog.FileName
            SetMetadataBusy(True, "Cargando DFT y metadatos...", 55, True)
            Cursor = Cursors.WaitCursor
            AppendMetadataLog("[METADATA][DFT][TRY] " & dialog.FileName)

            Dim logger As New AppLogger()
            Try
                Dim data As DrawingMetadataInput = Nothing
                Dim ok As Boolean = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(dialog.FileName, True, logger, data))
                FlushMetadataLogger(logger)

                If Not ok OrElse data Is Nothing Then
                    AppendMetadataLog("[METADATA][DFT][WARN] No se pudo cargar el DFT.")
                    Return
                End If

                ApplyMetadataToUi(data)
                ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
                txtMetadataDftPath.Text = dialog.FileName
                _loadedMetadataDftPath = dialog.FileName
                _loadedMetadataLinkedModelPath = If(data.LinkedModelPath, String.Empty)
                SaveMetadataMemoryFromUi("load_dft")
                AppendMetadataLog("[METADATA][DFT][OK] Cajetin y PART_LIST cargados.")
                SetMetadataStatus("DFT cargado en metadatos", 100, False)
            Catch ex As Exception
                AppendMetadataLog("[METADATA][DFT][FAIL] " & ex.Message)
                SetMetadataStatus("Error al cargar DFT", 100, False)
            Finally
                Cursor = Cursors.Default
                SetMetadataBusy(False, If(lblMetadataStatus Is Nothing, "Preparado", lblMetadataStatus.Text), If(progressMetadata Is Nothing, 0, progressMetadata.Value), False)
            End Try
        End Using
    End Sub

    Private Async Sub btnMetadataApply_Click(sender As Object, e As EventArgs)
        Dim dftPath As String = ResolveMetadataTargetDftPath()
        If String.IsNullOrWhiteSpace(dftPath) Then
            AppendMetadataLog("[METADATA][APPLY][WARN] No hay DFT valido cargado para aplicar cambios.")
            Return
        End If

        Dim metadata As DrawingMetadataInput = BuildMetadataFromUi()
        Dim fallbackModelPath As String = _loadedMetadataLinkedModelPath
        If String.IsNullOrWhiteSpace(fallbackModelPath) Then
            fallbackModelPath = GetPreferredMetadataModelPath()
        End If

        SetMetadataBusy(True, "Aplicando metadatos al DFT...", 70, True)
        Cursor = Cursors.WaitCursor
        AppendMetadataLog("[METADATA][APPLY][TRY] DFT=" & dftPath)

        Dim logger As New AppLogger()
        Try
            Dim ok As Boolean = Await StaComInvoker.Run(Function() DrawingMetadataService.ApplyMetadataToDraftAndLinkedModel(
                dftPath,
                metadata,
                fallbackModelPath,
                True,
                logger))
            FlushMetadataLogger(logger)

            If Not ok Then
                AppendMetadataLog("[METADATA][APPLY][WARN] La aplicacion de metadatos no termino correctamente.")
                Return
            End If

            Dim reloaded As DrawingMetadataInput = Nothing
            Dim reloadLogger As New AppLogger()
            Dim reloadedOk As Boolean = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(
                dftPath, True, reloadLogger, reloaded))
            FlushMetadataLogger(reloadLogger)
            If reloadedOk AndAlso reloaded IsNot Nothing Then
                ApplyMetadataToUi(reloaded)
            End If

            _loadedMetadataDftPath = dftPath
            txtMetadataDftPath.Text = dftPath
            SaveMetadataMemoryFromUi("apply_dft")
            AppendMetadataLog("[METADATA][APPLY][OK] Metadatos aplicados al DFT.")
            OpenProcessedDraft(dftPath, AddressOf AppendMetadataLog)
            SetMetadataStatus("Metadatos aplicados correctamente", 100, False)
        Catch ex As Exception
            AppendMetadataLog("[METADATA][APPLY][FAIL] " & ex.Message)
            SetMetadataStatus("Error al aplicar metadatos", 100, False)
        Finally
            Cursor = Cursors.Default
            SetMetadataBusy(False, If(lblMetadataStatus Is Nothing, "Preparado", lblMetadataStatus.Text), If(progressMetadata Is Nothing, 0, progressMetadata.Value), False)
        End Try
    End Sub

    Private Sub InitializeWelcomeScreen()
        _welcomeLogoPath = String.Empty
        _welcomeHeroPath = ResolveWelcomeAssetPath("ChatGPT Image 13 jun 2026, 15_50_08.png")

        Dim welcomePanel As New Panel() With {
            .Name = "pnlWelcome",
            .Dock = DockStyle.Fill,
            .Visible = True
        }

        Dim mainLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 3,
            .Padding = New Padding(32, 24, 32, 24)
        }
        mainLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 70.0F))
        mainLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        mainLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 64.0F))

        Dim titleLabel As New Label() With {
            .AutoSize = False,
            .Text = "PLANOS AUTOMATICOS",
            .Font = New Font("Segoe UI", 30.0F, FontStyle.Bold),
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleCenter
        }
        UiThemeService.MarkLabelAccent(titleLabel)

        Dim heroBox As New PictureBox() With {
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .BorderStyle = BorderStyle.None,
            .Margin = New Padding(0, 8, 0, 8)
        }

        Dim buttonLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .RowCount = 1,
            .Margin = New Padding(0)
        }
        buttonLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0F))
        buttonLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 260.0F))
        buttonLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0F))

        Dim continueButton As New Button() With {
            .Text = "Entrar en la aplicación",
            .Dock = DockStyle.Fill,
            .FlatStyle = FlatStyle.Flat,
            .Font = New Font("Segoe UI", 11.0F, FontStyle.Regular),
            .Margin = New Padding(0, 8, 0, 8)
        }
        UiThemeService.MarkButtonAccent(continueButton)
        AddHandler continueButton.Click, Sub(sender, e) ShowMainWorkspace()
        buttonLayout.Controls.Add(continueButton, 1, 0)

        LoadWelcomeImageOrPlaceholder(heroBox,
                                      _welcomeHeroPath,
                                      "No se encuentra la imagen de bienvenida en: " & _welcomeHeroPath)

        mainLayout.Controls.Add(titleLabel, 0, 0)
        mainLayout.Controls.Add(heroBox, 0, 1)
        mainLayout.Controls.Add(buttonLayout, 0, 2)
        welcomePanel.Controls.Add(mainLayout)

        tabMain.Visible = False
        Controls.Add(welcomePanel)
        welcomePanel.BringToFront()

        _welcomePanel = welcomePanel
    End Sub

    Private Sub ShowMainWorkspace()
        If _welcomePanel IsNot Nothing Then
            _welcomePanel.Visible = False
        End If

        tabMain.Visible = True
        tabMain.BringToFront()
        If btnToggleUiTheme IsNot Nothing Then
            btnToggleUiTheme.BringToFront()
        End If
    End Sub

    Private Function ResolveWelcomeAssetPath(fileName As String) As String
        Return AppPaths.ResolveWelcomeAsset(fileName)
    End Function

    Private Sub LoadWelcomeImageOrPlaceholder(pictureBox As PictureBox, imagePath As String, placeholderText As String)
        If File.Exists(imagePath) Then
            Using stream As New FileStream(imagePath, FileMode.Open, FileAccess.Read)
                Using loadedImage As Image = Image.FromStream(stream)
                    pictureBox.Image = New Bitmap(loadedImage)
                End Using
            End Using
            Return
        End If

        Dim placeholder As New Bitmap(Math.Max(640, pictureBox.Width), Math.Max(360, pictureBox.Height))
        Using g As Graphics = Graphics.FromImage(placeholder)
            g.Clear(Color.FromArgb(248, 249, 251))
            Using borderPen As New Pen(Color.FromArgb(205, 210, 219), 2.0F)
                g.DrawRectangle(borderPen, 1, 1, placeholder.Width - 3, placeholder.Height - 3)
            End Using
            Using titleBrush As New SolidBrush(Color.FromArgb(85, 85, 85))
                Using titleFont As New Font("Segoe UI", 13.0F, FontStyle.Bold)
                    Dim rect As New RectangleF(24, 28, placeholder.Width - 48, 90)
                    g.DrawString("Imagen pendiente", titleFont, titleBrush, rect)
                End Using
            End Using
            Using textBrush As New SolidBrush(Color.FromArgb(120, 120, 120))
                Using textFont As New Font("Segoe UI", 10.0F, FontStyle.Regular)
                    Dim rect As New RectangleF(24, 92, placeholder.Width - 48, placeholder.Height - 120)
                    g.DrawString(placeholderText, textFont, textBrush, rect)
                End Using
            End Using
        End Using
        pictureBox.Image = placeholder
    End Sub

    Private Sub RecalculateOutputPaths(forceOutputFolder As Boolean)
        Dim modelPaths As List(Of String) = GetSelectedModelPaths()
        Dim modelPath As String = If(modelPaths.Count > 0, modelPaths(0), txtModelPath.Text.Trim())
        If Not IsValidSolidEdgeModelPath(modelPath) Then
            txtDraftOutputPreview.Text = String.Empty
            Return
        End If

        If forceOutputFolder OrElse Not _outputFolderSelectedManually Then
            _updatingOutputFolder = True
            Dim folder As String = MasterOutputPathService.CurrentSessionFolder
            If String.IsNullOrWhiteSpace(folder) Then folder = MasterOutputPathService.RootFolder
            txtOutputFolder.Text = folder
            _updatingOutputFolder = False
            _outputFolderSelectedManually = False
        End If

        RecalculateDraftPreview()
    End Sub

    Private Sub RecalculateDraftPreview()
        Dim modelPaths As List(Of String) = GetSelectedModelPaths()
        Dim modelPath As String = If(modelPaths.Count > 0, modelPaths(0), txtModelPath.Text.Trim())
        txtDraftOutputPreview.Text = OutputPathService.BuildDraftOutputPath(modelPath, txtOutputFolder.Text.Trim())
        SyncMetadataDftPathFromWorkspace()
    End Sub

    Private Function IsValidSolidEdgeModelPath(modelPath As String) As Boolean
        If String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then Return False

        Dim extension As String = Path.GetExtension(modelPath).ToLowerInvariant()
        Return extension = ".par" OrElse extension = ".psm" OrElse extension = ".asm"
    End Function

    Private Sub OpenProcessedDraft(dftPath As String, Optional logAction As Action(Of String) = Nothing)
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            Dim logger As Action(Of String) = If(logAction, AddressOf AppendLog)
            logger("[UI][OPEN_DFT][WARN] DFT de salida no disponible: " & If(dftPath, "(vacio)"))
            Return
        End If

        OpenOutputLocation(dftPath, logAction)
        SyncMetadataDftPathFromWorkspace(dftPath)
    End Sub

    Private Sub OpenOutputLocation(outputFilePath As String, Optional logAction As Action(Of String) = Nothing)
        Dim logger As Action(Of String) = If(logAction, AddressOf AppendLog)
        If String.IsNullOrWhiteSpace(outputFilePath) Then
            logger("[UI][OPEN_OUTPUT_FOLDER][WARN] Ruta de salida vacia. No se abre Explorer.")
            Return
        End If

        If File.Exists(outputFilePath) AndAlso
           String.Equals(Path.GetExtension(outputFilePath), ".dft", StringComparison.OrdinalIgnoreCase) Then
            logger("[UI][OPEN_DFT][TRY] Abriendo en Solid Edge: " & outputFilePath)
            If SolidEdgeDraftOpener.TryOpenDraft(outputFilePath, visible:=True, activate:=True, logger:=logger) Then
                Return
            End If
            logger("[UI][OPEN_DFT][WARN] No se pudo abrir en Solid Edge. Se intentara abrir la carpeta en Explorer.")
        End If

        Dim directoryPath As String = String.Empty

        Try
            directoryPath = Path.GetDirectoryName(outputFilePath)
        Catch ex As Exception
            logger("[UI][OPEN_OUTPUT_FOLDER][WARN] No se pudo resolver la carpeta de salida: " & ex.Message)
            Return
        End Try

        If File.Exists(outputFilePath) Then
            Try
                logger("[UI][OPEN_OUTPUT_FOLDER][TRY] Seleccionando archivo en Explorer: " & outputFilePath)
                Process.Start(New ProcessStartInfo("explorer.exe", "/select,""" & outputFilePath & """") With {
                    .UseShellExecute = True
                })
                logger("[UI][OPEN_OUTPUT_FOLDER][OK] Archivo seleccionado en Explorer: " & outputFilePath)
                Return
            Catch ex As Exception
                logger("[UI][OPEN_OUTPUT_FOLDER][WARN] No se pudo seleccionar el archivo. Se intentara abrir la carpeta: " & ex.Message)
            End Try
        End If

        If Not String.IsNullOrWhiteSpace(directoryPath) AndAlso Directory.Exists(directoryPath) Then
            Try
                logger("[UI][OPEN_OUTPUT_FOLDER][TRY] Abriendo carpeta en Explorer: " & directoryPath)
                Process.Start(New ProcessStartInfo("explorer.exe", """" & directoryPath & """") With {
                    .UseShellExecute = True
                })
                logger("[UI][OPEN_OUTPUT_FOLDER][OK] Carpeta abierta en Explorer: " & directoryPath)
            Catch ex As Exception
                logger("[UI][OPEN_OUTPUT_FOLDER][WARN] No se pudo abrir la carpeta de salida: " & ex.Message)
            End Try
        Else
            logger("[UI][OPEN_OUTPUT_FOLDER][WARN] No existe el archivo ni la carpeta de salida: " & outputFilePath)
        End If
    End Sub

    Private Sub WarnIfMissingDefaultTemplate(label As String, path As String)
        If Not File.Exists(path) Then
            AppendLog("[WARN] " & label & " no existe: " & path)
        End If
    End Sub

    Private Sub AppendLines(lines As IEnumerable(Of String), Optional logAction As Action(Of String) = Nothing)
        Dim writer As Action(Of String) = If(logAction, AddressOf AppendLog)
        For Each line In lines
            writer.Invoke(line)
        Next
    End Sub

    Private Sub AppendLog(message As String)
        AppendRichTextLog(txtConnectionLog, message)
    End Sub

    Private Sub AppendDimensionLog(message As String)
        AppendRichTextLog(txtDimensionLog, message)
    End Sub

    Private Sub AppendRichTextLog(target As RichTextBox, message As String)
        If target Is Nothing OrElse target.IsDisposed Then Return
        If target.InvokeRequired Then
            target.BeginInvoke(New Action(Of RichTextBox, String)(AddressOf AppendRichTextLog), target, message)
            Return
        End If

        target.AppendText(message & Environment.NewLine)
        target.SelectionStart = target.TextLength
        target.SelectionLength = 0
        target.ScrollToCaret()
    End Sub

    Private Sub AppendDimensionSummary(result As DimensionResult)
        If result Is Nothing Then Return

        AppendDimensionLog("")
        AppendDimensionLog("[DIMV2][SUMMARY]")
        AppendDimensionLog("DFT=" & result.DftPath)
        AppendDimensionLog("ViewsProcessed=" & String.Join(" | ", result.ViewsProcessed))
        AppendDimensionLog("FramesValid=" & result.FramesValid.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Lines=" & result.TotalLines.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Circles=" & result.TotalCircles.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Arcs=" & result.TotalArcs.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Candidates=" & result.CandidatesGenerated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Created=" & result.DimensionsCreated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Validated=" & result.DimensionsValidated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Connected=" & result.DimensionsConnected.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("FloatingVisible=" & result.DimensionsFloatingVisible.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("GhostDeleted=" & result.DimensionsGhostDeleted.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("DuplicateDeleted=" & result.DimensionsDuplicateDeleted.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Repositioned=" & result.DimensionsRepositioned.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Deleted=" & result.DimensionsDeleted.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Failed=" & result.DimensionsFailed.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Success=" & result.Success.ToString())
    End Sub

    Private Sub InitializeProgressMirrors()
        RegisterProgressMirror(progressMain, lblProgressStatus)
        InitializeDimensioningProgressMirror()
        InitializeConfigurationProgressMirror()
        RegisterProgressMirror(progressEspira, lblEspiraProgressStatus)
        RefreshProgressStatus()
    End Sub

    Private Const DimensionOutputFolderRowHeight As Integer = 34

    Private Sub InitializeDimensioningOutputFolderRow()
        If txtDimensionOutputFolder IsNot Nothing Then Return

        lblDimensionOutputFolder = New Label() With {
            .Text = "Carpeta de salida",
            .AutoSize = True,
            .Location = New Point(12, 42)
        }

        txtDimensionOutputFolder = New TextBox() With {
            .Location = New Point(142, 39),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        btnSelectDimensionOutputFolder = New Button() With {
            .Text = "Seleccionar",
            .Location = New Point(765, 37),
            .Size = New Size(75, 23),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }

        AddHandler btnSelectDimensionOutputFolder.Click, AddressOf btnSelectDimensionOutputFolder_Click
        AddHandler txtDimensionOutputFolder.TextChanged, AddressOf txtDimensionOutputFolder_TextChanged

        tabDimensioning.Controls.Add(lblDimensionOutputFolder)
        tabDimensioning.Controls.Add(txtDimensionOutputFolder)
        tabDimensioning.Controls.Add(btnSelectDimensionOutputFolder)

        ResizeDimensioningOutputFolderRow()

        Dim folder As String = MasterOutputPathService.GetSessionFolder()
        If String.IsNullOrWhiteSpace(folder) Then folder = MasterOutputPathService.RootFolder
        txtDimensionOutputFolder.Text = folder

        If btnRunDimPatternRecommended IsNot Nothing Then
            btnRunDimPatternRecommended.Top = 74
        End If
    End Sub

    Private Sub ResizeDimensioningOutputFolderRow()
        If txtDimensionOutputFolder Is Nothing OrElse btnSelectDimensionOutputFolder Is Nothing Then Return
        Dim rightMargin As Integer = 12
        Dim selectWidth As Integer = btnSelectDimensionOutputFolder.Width
        txtDimensionOutputFolder.Width = Math.Max(120, tabDimensioning.ClientSize.Width - txtDimensionOutputFolder.Left - selectWidth - rightMargin - 6)
        btnSelectDimensionOutputFolder.Left = Math.Max(txtDimensionOutputFolder.Right + 6, tabDimensioning.ClientSize.Width - selectWidth - rightMargin)
    End Sub

    Private Sub btnSelectDimensionOutputFolder_Click(sender As Object, e As EventArgs)
        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Seleccionar carpeta de salida"
            Dim currentPath As String = If(txtDimensionOutputFolder Is Nothing, String.Empty, txtDimensionOutputFolder.Text.Trim())
            If Directory.Exists(currentPath) Then
                dialog.SelectedPath = currentPath
            End If
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
            _dimensionOutputFolderSelectedManually = True
            txtDimensionOutputFolder.Text = dialog.SelectedPath
        End Using
    End Sub

    Private Sub txtDimensionOutputFolder_TextChanged(sender As Object, e As EventArgs)
        If txtDimensionOutputFolder IsNot Nothing AndAlso txtDimensionOutputFolder.Focused Then
            _dimensionOutputFolderSelectedManually = True
        End If
    End Sub

    Private Sub InitializeDimensioningProgressMirror()
        If tabDimensioning Is Nothing OrElse progressDimensioning IsNot Nothing Then Return

        InitializeDimensioningOutputFolderRow()
        Dim topBase As Integer = 74 + DimensionOutputFolderRowHeight

        btnRunUnifiedDimensioningV1 = New Button() With {
            .Name = "btnRunUnifiedDimensioningV1",
            .Text = "Acotar DFT - Motor Unico V1",
            .Location = New Point(12, topBase),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunUnifiedDimensioningV1.Click, AddressOf btnRunUnifiedDimensioningV1_Click

        btnPreviewCleanDimensioningV1 = New Button() With {
            .Name = "btnPreviewCleanDimensioningV1",
            .Text = "Previsualizar plan por vistas - Clean DIM V1",
            .Location = New Point(12, topBase + 36),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnPreviewCleanDimensioningV1.Click, AddressOf btnPreviewCleanDimensioningV1_Click

        btnRunCleanDimensioningV1 = New Button() With {
            .Name = "btnRunCleanDimensioningV1",
            .Text = "Acotar con nuevo motor limpio - Clean DIM V1",
            .Location = New Point(12, topBase + 72),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunCleanDimensioningV1.Click, AddressOf btnRunCleanDimensioningV1_Click

        btnRunHybridDimensioningV1 = New Button() With {
            .Name = "btnRunHybridDimensioningV1",
            .Text = "Acotar mezcla multi-vista - Hybrid DIM V1",
            .Location = New Point(12, topBase + 108),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunHybridDimensioningV1.Click, AddressOf btnRunHybridDimensioningV1_Click

        btnDeleteDraftDimensions = New Button() With {
            .Name = "btnDeleteDraftDimensions",
            .Text = "Borrar cotas del DFT seleccionado",
            .Location = New Point(12, topBase + 144),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnDeleteDraftDimensions.Click, AddressOf btnDeleteDraftDimensions_Click

        btnRunIntersectionGeometryStudy = New Button() With {
            .Name = "btnRunIntersectionGeometryStudy",
            .Text = "Estudio geométrico de intersecciones",
            .Location = New Point(12, topBase + 180),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunIntersectionGeometryStudy.Click, AddressOf btnRunIntersectionGeometryStudy_Click

        btnRunSdkDimensionMethodLab = New Button() With {
            .Name = "btnRunSdkDimensionMethodLab",
            .Text = "Laboratorio SDK de cotas sobre copias",
            .Location = New Point(12, topBase + 216),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunSdkDimensionMethodLab.Click, AddressOf btnRunSdkDimensionMethodLab_Click

        btnRunPhase1DimensionMatrix = New Button() With {
            .Name = "btnRunPhase1DimensionMatrix",
            .Text = "Motor Matriz Fase 1 (DFT real)",
            .Location = New Point(12, topBase + 252),
            .Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 30),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunPhase1DimensionMatrix.Click, AddressOf btnRunPhase1DimensionMatrix_Click

        lblDimensioningProgressStatus = CreateProgressMirrorStatusLabel()
        lblDimensioningProgressStatus.Location = New Point(12, topBase + 288)
        lblDimensioningProgressStatus.Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 18)

        progressDimensioning = CreateProgressMirrorBar()
        progressDimensioning.Location = New Point(12, topBase + 309)
        progressDimensioning.Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24), 18)

        If txtDimensionLog IsNot Nothing Then
            txtDimensionLog.Location = New Point(12, topBase + 334)
            txtDimensionLog.Size = New Size(Math.Max(100, tabDimensioning.ClientSize.Width - 24),
                                           Math.Max(120, tabDimensioning.ClientSize.Height - topBase - 346))
        End If

        tabDimensioning.Controls.Add(btnRunUnifiedDimensioningV1)
        tabDimensioning.Controls.Add(btnPreviewCleanDimensioningV1)
        tabDimensioning.Controls.Add(btnRunCleanDimensioningV1)
        tabDimensioning.Controls.Add(btnRunHybridDimensioningV1)
        tabDimensioning.Controls.Add(btnDeleteDraftDimensions)
        tabDimensioning.Controls.Add(btnRunIntersectionGeometryStudy)
        tabDimensioning.Controls.Add(btnRunSdkDimensionMethodLab)
        tabDimensioning.Controls.Add(btnRunPhase1DimensionMatrix)
        tabDimensioning.Controls.Add(lblDimensioningProgressStatus)
        tabDimensioning.Controls.Add(progressDimensioning)
        RegisterProgressMirror(progressDimensioning, lblDimensioningProgressStatus)
    End Sub

    Private Class DraftDimensionDeletionResult
        Public Property Success As Boolean
        Public Property SheetsVisited As Integer
        Public Property DimensionsFound As Integer
        Public Property DimensionsDeleted As Integer
        Public Property Errors As New List(Of String)()
    End Class

    Private Sub InitializeConfigurationProgressMirror()
        If tabConfiguration Is Nothing OrElse progressConfiguration IsNot Nothing Then Return

        Dim statusTop As Integer = Math.Max(350, tabConfiguration.ClientSize.Height - 52)
        lblConfigurationProgressStatus = CreateProgressMirrorStatusLabel()
        lblConfigurationProgressStatus.Location = New Point(12, statusTop)
        lblConfigurationProgressStatus.Size = New Size(Math.Max(100, tabConfiguration.ClientSize.Width - 24), 18)
        lblConfigurationProgressStatus.Anchor = AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Bottom

        progressConfiguration = CreateProgressMirrorBar()
        progressConfiguration.Location = New Point(12, statusTop + 21)
        progressConfiguration.Size = New Size(Math.Max(100, tabConfiguration.ClientSize.Width - 24), 18)
        progressConfiguration.Anchor = AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Bottom

        tabConfiguration.Controls.Add(lblConfigurationProgressStatus)
        tabConfiguration.Controls.Add(progressConfiguration)
        RegisterProgressMirror(progressConfiguration, lblConfigurationProgressStatus)
    End Sub

    Private Function CreateProgressMirrorPanel(ByRef progressBar As ProgressBar, ByRef statusLabel As Label) As TableLayoutPanel
        Dim panel As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 2,
            .Margin = New Padding(0)
        }
        panel.RowStyles.Add(New RowStyle(SizeType.Absolute, 18.0F))
        panel.RowStyles.Add(New RowStyle(SizeType.Absolute, 22.0F))

        statusLabel = CreateProgressMirrorStatusLabel()
        progressBar = CreateProgressMirrorBar()
        statusLabel.Dock = DockStyle.Fill
        progressBar.Dock = DockStyle.Fill
        panel.Controls.Add(statusLabel, 0, 0)
        panel.Controls.Add(progressBar, 0, 1)
        Return panel
    End Function

    Private Function CreateProgressMirrorStatusLabel() As Label
        Return New Label() With {
            .Dock = DockStyle.None,
            .Text = "Preparado",
            .AutoEllipsis = True,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Anchor = AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Top
        }
    End Function

    Private Function CreateProgressMirrorBar() As ProgressBar
        Return New ProgressBar() With {
            .Minimum = 0,
            .Maximum = 100,
            .Value = 0,
            .Dock = DockStyle.None,
            .Anchor = AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Top
        }
    End Function

    Private Sub RegisterProgressMirror(progressBar As ProgressBar, statusLabel As Label)
        If progressBar IsNot Nothing AndAlso Not _progressMirrorBars.Contains(progressBar) Then
            _progressMirrorBars.Add(progressBar)
        End If

        If statusLabel IsNot Nothing AndAlso Not _progressMirrorStatusLabels.Contains(statusLabel) Then
            _progressMirrorStatusLabels.Add(statusLabel)
        End If
    End Sub

    Private Sub SetProgressMirrorValue(value As Integer)
        For Each progressBar In _progressMirrorBars
            If progressBar Is Nothing Then Continue For
            progressBar.Value = Math.Max(progressBar.Minimum, Math.Min(progressBar.Maximum, value))
        Next
    End Sub

    Private Sub SetProgressMirrorStatusText(statusText As String)
        For Each statusLabel In _progressMirrorStatusLabels
            If statusLabel Is Nothing Then Continue For
            statusLabel.Text = statusText
        Next
    End Sub

    Private Function NormalizeStatusBaseText(statusText As String) As String
        Dim safeText As String = If(statusText, String.Empty)
        Dim separatorIndex As Integer = safeText.IndexOf(" | Total ", StringComparison.OrdinalIgnoreCase)
        If separatorIndex >= 0 Then
            safeText = safeText.Substring(0, separatorIndex)
        End If

        Return If(String.IsNullOrWhiteSpace(safeText), "Preparado", safeText)
    End Function

    Private Sub ResetProgress()
        _progressUiTimer.Stop()
        _progressOperationStopwatch = Nothing
        _progressItemStopwatch = Nothing
        _progressStatusBaseText = "Preparado"
        _progressCurrentItemIndex = 0
        _progressTotalItems = 0
        _progressCurrentItemName = String.Empty
        SetProgressMirrorValue(0)
        SetProgressMirrorStatusText("Preparado")
        Application.DoEvents()
    End Sub

    Private Sub SetProgress(value As Integer, statusText As String)
        Dim safeValue As Integer = Math.Max(progressMain.Minimum, Math.Min(progressMain.Maximum, value))
        SetProgressMirrorValue(safeValue)
        _progressStatusBaseText = statusText
        RefreshProgressStatus()
        Application.DoEvents()
    End Sub

    Private Sub BeginProgressOperation(totalItems As Integer)
        _progressTotalItems = Math.Max(0, totalItems)
        _progressCurrentItemIndex = 0
        _progressCurrentItemName = String.Empty
        _progressOperationStopwatch = Stopwatch.StartNew()
        _progressItemStopwatch = Nothing
        _progressUiTimer.Start()
        RefreshProgressStatus()
    End Sub

    Private Sub BeginProgressItem(currentItemIndex As Integer, totalItems As Integer, modelPath As String, Optional logStart As Boolean = True)
        _progressCurrentItemIndex = Math.Max(0, currentItemIndex)
        _progressTotalItems = Math.Max(_progressTotalItems, totalItems)
        _progressCurrentItemName = Path.GetFileName(modelPath)

        If _progressItemStopwatch Is Nothing Then
            _progressItemStopwatch = Stopwatch.StartNew()
        Else
            _progressItemStopwatch.Restart()
        End If

        If logStart Then
            AppendLog(String.Format(CultureInfo.InvariantCulture,
                                    "[UI][BATCH][START] Pieza {0}/{1} Nombre={2}",
                                    _progressCurrentItemIndex,
                                    Math.Max(1, _progressTotalItems),
                                    _progressCurrentItemName))
        End If
        RefreshProgressStatus()
    End Sub

    Private Sub CompleteProgressItem(success As Boolean, outputDftPath As String)
        If _progressItemStopwatch Is Nothing Then Return

        _progressItemStopwatch.Stop()
        AppendLog(String.Format(CultureInfo.InvariantCulture,
                                "[UI][BATCH][END] Pieza {0}/{1} OK={2} Tiempo={3} DFT={4}",
                                Math.Max(0, _progressCurrentItemIndex),
                                Math.Max(1, _progressTotalItems),
                                success.ToString(),
                                FormatElapsed(_progressItemStopwatch.Elapsed),
                                If(String.IsNullOrWhiteSpace(outputDftPath), "(sin ruta)", outputDftPath)))
        RefreshProgressStatus()
    End Sub

    Private Sub EndProgressOperation()
        If _progressItemStopwatch IsNot Nothing AndAlso _progressItemStopwatch.IsRunning Then
            _progressItemStopwatch.Stop()
        End If

        If _progressOperationStopwatch IsNot Nothing AndAlso _progressOperationStopwatch.IsRunning Then
            _progressOperationStopwatch.Stop()
        End If

        RefreshProgressStatus()
        _progressUiTimer.Stop()
    End Sub

    Private Sub HandleProgressUiTimerTick(sender As Object, e As EventArgs)
        RefreshProgressStatus()
    End Sub

    Private Sub RefreshProgressStatus()
        Dim parts As New List(Of String)()

        If Not String.IsNullOrWhiteSpace(_progressStatusBaseText) Then
            parts.Add(_progressStatusBaseText)
        End If

        If _progressTotalItems > 0 Then
            Dim currentToken As Integer = Math.Min(Math.Max(0, _progressCurrentItemIndex), _progressTotalItems)
            parts.Add(String.Format(CultureInfo.InvariantCulture, "Piezas {0}/{1}", currentToken, _progressTotalItems))
        End If

        If _progressItemStopwatch IsNot Nothing Then
            parts.Add("Actual " & FormatElapsed(_progressItemStopwatch.Elapsed))
        End If

        If _progressOperationStopwatch IsNot Nothing Then
            parts.Add("Total " & FormatElapsed(_progressOperationStopwatch.Elapsed))
        End If

        If Not String.IsNullOrWhiteSpace(_progressCurrentItemName) Then
            parts.Add(_progressCurrentItemName)
        End If

        SetProgressMirrorStatusText(String.Join(" | ", parts))
    End Sub

    Private Function FormatElapsed(elapsed As TimeSpan) As String
        If elapsed.TotalHours >= 1 Then
            Return elapsed.ToString("hh\:mm\:ss", CultureInfo.InvariantCulture)
        End If

        Return elapsed.ToString("mm\:ss", CultureInfo.InvariantCulture)
    End Function

    Private Function GetOperationElapsedText() As String
        If _progressOperationStopwatch Is Nothing Then
            Return "00:00"
        End If

        Return FormatElapsed(_progressOperationStopwatch.Elapsed)
    End Function

    Private Sub InitializeLaserCutTab()
        If _tabLaserCut IsNot Nothing Then Return

        _tabLaserCut = New TabPage("Piezas a Corte Laser") With {
            .UseVisualStyleBackColor = True
        }

        Dim rootLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 4,
            .Padding = New Padding(12)
        }
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 168.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 104.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 104.0F))

        Dim inputGroup As New GroupBox() With {.Text = "Ensamblajes de entrada", .Dock = DockStyle.Fill}
        Dim inputLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .RowCount = 4,
            .Padding = New Padding(8, 6, 8, 6)
        }
        inputLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 130.0F))
        inputLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        inputLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 110.0F))
        inputLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        inputLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))
        inputLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))
        inputLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))

        lstLaserAsmPaths = New ListBox() With {
            .Dock = DockStyle.Fill,
            .SelectionMode = SelectionMode.MultiExtended,
            .IntegralHeight = False
        }
        Dim asmButtonsPanel As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.TopDown,
            .WrapContents = False,
            .Margin = New Padding(0),
            .Padding = New Padding(0)
        }
        btnLaserSelectInput = New Button() With {.Text = "Añadir ASM...", .AutoSize = True, .Width = 100}
        btnLaserRemoveAsm = New Button() With {.Text = "Quitar", .AutoSize = True, .Width = 100}
        btnLaserClearAsm = New Button() With {.Text = "Limpiar", .AutoSize = True, .Width = 100}
        asmButtonsPanel.Controls.Add(btnLaserSelectInput)
        asmButtonsPanel.Controls.Add(btnLaserRemoveAsm)
        asmButtonsPanel.Controls.Add(btnLaserClearAsm)

        txtLaserInputPath = New TextBox() With {.Dock = DockStyle.Fill}
        lblLaserInputTypeValue = New Label() With {.Text = "-", .AutoSize = True, .Anchor = AnchorStyles.Left}
        txtLaserOutputFolder = New TextBox() With {.Dock = DockStyle.Fill}
        btnLaserSelectOutput = New Button() With {.Text = "Examinar...", .Dock = DockStyle.Fill}

        inputLayout.Controls.Add(New Label() With {.Text = "ASM (varios)", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        inputLayout.Controls.Add(lstLaserAsmPaths, 1, 0)
        inputLayout.Controls.Add(asmButtonsPanel, 2, 0)
        inputLayout.Controls.Add(New Label() With {.Text = "Pieza suelta", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 1)
        inputLayout.Controls.Add(txtLaserInputPath, 1, 1)
        Dim btnLaserSelectLoose As New Button() With {.Text = "Examinar...", .Dock = DockStyle.Fill}
        inputLayout.Controls.Add(btnLaserSelectLoose, 2, 1)
        inputLayout.Controls.Add(New Label() With {.Text = "Tipo", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 2)
        inputLayout.Controls.Add(lblLaserInputTypeValue, 1, 2)
        inputLayout.Controls.Add(New Label() With {.Text = "Carpeta de salida", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 3)
        inputLayout.Controls.Add(txtLaserOutputFolder, 1, 3)
        inputLayout.Controls.Add(btnLaserSelectOutput, 2, 3)
        inputGroup.Controls.Add(inputLayout)

        Dim piecesGroup As New GroupBox() With {.Text = "Piezas para corte láser (editar antes de generar)", .Dock = DockStyle.Fill}
        Dim piecesLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 3,
            .Padding = New Padding(6)
        }
        piecesLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 34.0F))
        piecesLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 26.0F))
        piecesLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))

        Dim actionPanel As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.LeftToRight,
            .WrapContents = True,
            .Margin = New Padding(0),
            .Padding = New Padding(0)
        }
        btnLaserScanInput = New Button() With {.Text = "Escanear ASM(s)", .AutoSize = True}
        btnLaserPrepareDocs = New Button() With {.Text = "Generar DFT corte", .AutoSize = True}
        btnLaserFillMaterial = New Button() With {.Text = "Rellenar material", .AutoSize = True}
        btnLaserIncludeCommon = New Button() With {.Text = "Incluir comunes", .AutoSize = True}
        actionPanel.Controls.Add(btnLaserScanInput)
        actionPanel.Controls.Add(btnLaserPrepareDocs)
        actionPanel.Controls.Add(btnLaserFillMaterial)
        actionPanel.Controls.Add(btnLaserIncludeCommon)

        lblLaserSummary = New Label() With {
            .Text = "Añada uno o varios ASM y pulse Escanear. Las piezas comunes se marcan en la tabla.",
            .Dock = DockStyle.Fill,
            .AutoEllipsis = True,
            .TextAlign = ContentAlignment.MiddleLeft
        }

        dgvLaserPieces = New DataGridView() With {
            .Dock = DockStyle.Fill,
            .AllowUserToAddRows = False,
            .AllowUserToDeleteRows = False,
            .RowHeadersVisible = False,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        }

        piecesLayout.Controls.Add(actionPanel, 0, 0)
        piecesLayout.Controls.Add(lblLaserSummary, 0, 1)
        piecesLayout.Controls.Add(dgvLaserPieces, 0, 2)
        piecesGroup.Controls.Add(piecesLayout)

        Dim progressGroup As New GroupBox() With {.Text = "Progreso y estado de la generación", .Dock = DockStyle.Fill}
        Dim progressLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .RowCount = 4,
            .Padding = New Padding(8, 6, 8, 6)
        }
        progressLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 110.0F))
        progressLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 80.0F))
        progressLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        progressLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        progressLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        progressLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        progressLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))

        progressLaser = New ProgressBar() With {.Dock = DockStyle.Fill}
        lblLaserStatus = New Label() With {.Text = "Preparado", .AutoSize = True, .Anchor = AnchorStyles.Left}
        lblLaserClock = New Label() With {.Text = Date.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), .AutoSize = True, .Anchor = AnchorStyles.Left}
        lblLaserTimePiece = New Label() With {.Text = "00:00", .AutoSize = True, .Anchor = AnchorStyles.Left}
        lblLaserTimeTotal = New Label() With {.Text = "00:00", .AutoSize = True, .Anchor = AnchorStyles.Left}

        progressLayout.Controls.Add(New Label() With {.Text = "Hora actual:", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        progressLayout.Controls.Add(lblLaserClock, 1, 0)
        progressLayout.Controls.Add(progressLaser, 2, 0)
        progressLayout.Controls.Add(New Label() With {.Text = "Tiempo pieza:", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 1)
        progressLayout.Controls.Add(lblLaserTimePiece, 1, 1)
        progressLayout.SetColumnSpan(lblLaserTimePiece, 2)
        progressLayout.Controls.Add(New Label() With {.Text = "Tiempo total:", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 2)
        progressLayout.Controls.Add(lblLaserTimeTotal, 1, 2)
        progressLayout.SetColumnSpan(lblLaserTimeTotal, 2)
        progressLayout.Controls.Add(New Label() With {.Text = "Estado:", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 3)
        progressLayout.Controls.Add(New Label() With {.Text = "", .AutoSize = True}, 1, 3)
        progressLayout.Controls.Add(lblLaserStatus, 2, 3)
        progressGroup.Controls.Add(progressLayout)

        Dim logGroup As New GroupBox() With {.Text = "Log", .Dock = DockStyle.Fill}
        txtLaserLog = New RichTextBox() With {.Dock = DockStyle.Fill, .ReadOnly = True}
        logGroup.Controls.Add(txtLaserLog)

        rootLayout.Controls.Add(inputGroup, 0, 0)
        rootLayout.Controls.Add(piecesGroup, 0, 1)
        rootLayout.Controls.Add(progressGroup, 0, 2)
        rootLayout.Controls.Add(logGroup, 0, 3)

        _tabLaserCut.Controls.Add(rootLayout)
        SetupLaserGrid()
        AddHandler _laserUiTimer.Tick, AddressOf HandleLaserUiTimerTick
        AddHandler btnLaserSelectInput.Click, AddressOf btnLaserSelectInput_Click
        AddHandler btnLaserSelectLoose.Click, AddressOf btnLaserSelectLooseInput_Click
        AddHandler btnLaserRemoveAsm.Click, AddressOf btnLaserRemoveAsm_Click
        AddHandler btnLaserClearAsm.Click, AddressOf btnLaserClearAsm_Click
        AddHandler btnLaserSelectOutput.Click, AddressOf btnLaserSelectOutput_Click
        AddHandler txtLaserOutputFolder.TextChanged, AddressOf txtLaserOutputFolder_TextChanged
        AddHandler btnLaserScanInput.Click, AddressOf btnLaserScanInput_Click
        AddHandler btnLaserFillMaterial.Click, AddressOf btnLaserFillMaterial_Click
        AddHandler btnLaserIncludeCommon.Click, AddressOf btnLaserIncludeCommon_Click
        AddHandler btnLaserPrepareDocs.Click, AddressOf btnLaserPrepareDocs_Click

        Dim laserFolder As String = MasterOutputPathService.GetSessionFolder()
        If String.IsNullOrWhiteSpace(laserFolder) Then laserFolder = MasterOutputPathService.RootFolder
        txtLaserOutputFolder.Text = laserFolder

        Dim insertIndex As Integer = Math.Min(2, tabMain.TabPages.Count)
        tabMain.TabPages.Insert(insertIndex, _tabLaserCut)
    End Sub

    Private Sub txtLaserOutputFolder_TextChanged(sender As Object, e As EventArgs)
        If txtLaserOutputFolder IsNot Nothing AndAlso txtLaserOutputFolder.Focused Then
            _laserOutputFolderSelectedManually = True
        End If
    End Sub

    Private Sub SetupLaserGrid()
        If dgvLaserPieces Is Nothing Then Return

        dgvLaserPieces.Columns.Clear()
        dgvLaserPieces.AutoGenerateColumns = False
        dgvLaserPieces.Columns.Add(New DataGridViewCheckBoxColumn() With {.Name = "colLaserInclude", .HeaderText = "Incluir", .Width = 60, .FillWeight = 40.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserAsmHits", .HeaderText = "Nº ASM", .ReadOnly = True, .FillWeight = 35.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserAssemblies", .HeaderText = "Ensamblajes", .ReadOnly = True, .FillWeight = 90.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserName", .HeaderText = "Nombre pieza", .ReadOnly = True, .FillWeight = 120.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserPath", .HeaderText = "Ruta fichero", .ReadOnly = True, .FillWeight = 180.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserType", .HeaderText = "Tipo", .ReadOnly = True, .FillWeight = 40.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserThickness", .HeaderText = "Espesor", .FillWeight = 55.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserMaterial", .HeaderText = "Material", .FillWeight = 70.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewComboBoxColumn() With {.Name = "colLaserBent", .HeaderText = "Va plegada", .FillWeight = 60.0F})
        CType(dgvLaserPieces.Columns("colLaserBent"), DataGridViewComboBoxColumn).Items.AddRange("Sí", "No", "?")
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserFlat", .HeaderText = "Tiene flat", .ReadOnly = True, .FillWeight = 60.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserQty", .HeaderText = "Cantidad", .FillWeight = 50.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserStatus", .HeaderText = "Estado", .ReadOnly = True, .FillWeight = 70.0F})
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserNotes", .HeaderText = "Observaciones", .FillWeight = 120.0F})
    End Sub

    Private Sub btnLaserSelectInput_Click(sender As Object, e As EventArgs)
        Using dlg As New OpenFileDialog()
            dlg.Filter = "Ensamblajes (*.asm)|*.asm"
            dlg.Title = "Añadir ensamblajes para corte láser"
            dlg.Multiselect = True
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return

            For Each selectedPath In dlg.FileNames
                AddLaserAsmPath(selectedPath)
            Next

            If lstLaserAsmPaths.Items.Count > 0 AndAlso String.IsNullOrWhiteSpace(txtLaserOutputFolder.Text) Then
                txtLaserOutputFolder.Text = OutputPathService.BuildDefaultOutputFolder(CStr(lstLaserAsmPaths.Items(0)))
            End If
            RefreshLaserInputTypeLabel()
        End Using
    End Sub

    Private Sub btnLaserRemoveAsm_Click(sender As Object, e As EventArgs)
        If lstLaserAsmPaths Is Nothing OrElse lstLaserAsmPaths.SelectedItems.Count = 0 Then Return
        Dim selected = lstLaserAsmPaths.SelectedItems.Cast(Of Object)().ToList()
        For Each item In selected
            lstLaserAsmPaths.Items.Remove(item)
        Next
        RefreshLaserInputTypeLabel()
    End Sub

    Private Sub btnLaserClearAsm_Click(sender As Object, e As EventArgs)
        If lstLaserAsmPaths IsNot Nothing Then lstLaserAsmPaths.Items.Clear()
        RefreshLaserInputTypeLabel()
    End Sub

    Private Sub AddLaserAsmPath(asmPath As String)
        If lstLaserAsmPaths Is Nothing OrElse String.IsNullOrWhiteSpace(asmPath) Then Return
        If Not File.Exists(asmPath) Then Return
        If Not asmPath.EndsWith(".asm", StringComparison.OrdinalIgnoreCase) Then Return

        For Each existing As String In lstLaserAsmPaths.Items
            If String.Equals(existing, asmPath, StringComparison.OrdinalIgnoreCase) Then Return
        Next

        lstLaserAsmPaths.Items.Add(asmPath)
        AppendLaserLog("[LASER][UI][ASM][ADD] " & asmPath)
    End Sub

    Private Function GetLaserAsmPathsToScan() As List(Of String)
        Dim paths As New List(Of String)()
        If lstLaserAsmPaths IsNot Nothing Then
            For Each item In lstLaserAsmPaths.Items
                Dim asmPath As String = Convert.ToString(item).Trim()
                If asmPath.Length > 0 AndAlso File.Exists(asmPath) Then
                    paths.Add(asmPath)
                End If
            Next
        End If
        Return paths
    End Function

    Private Sub RefreshLaserInputTypeLabel()
        If lblLaserInputTypeValue Is Nothing Then Return
        Dim asmCount As Integer = If(lstLaserAsmPaths Is Nothing, 0, lstLaserAsmPaths.Items.Count)
        Dim loosePath As String = If(txtLaserInputPath Is Nothing, "", txtLaserInputPath.Text).Trim()
        If asmCount > 0 AndAlso Not String.IsNullOrWhiteSpace(loosePath) Then
            lblLaserInputTypeValue.Text = asmCount.ToString(CultureInfo.InvariantCulture) & " ASM + " &
                Path.GetExtension(loosePath).TrimStart("."c).ToUpperInvariant()
        ElseIf asmCount > 0 Then
            lblLaserInputTypeValue.Text = asmCount.ToString(CultureInfo.InvariantCulture) & " ASM"
        ElseIf Not String.IsNullOrWhiteSpace(loosePath) Then
            lblLaserInputTypeValue.Text = Path.GetExtension(loosePath).TrimStart("."c).ToUpperInvariant()
        Else
            lblLaserInputTypeValue.Text = "-"
        End If
    End Sub

    Private Function GetLaserSourceAssemblySummary() As String
        If _laserScannedAsmPaths IsNot Nothing AndAlso _laserScannedAsmPaths.Count > 0 Then
            Return String.Join("; ", _laserScannedAsmPaths)
        End If
        Return If(txtLaserInputPath Is Nothing, "", txtLaserInputPath.Text).Trim()
    End Function

    Private Sub btnLaserSelectLooseInput_Click(sender As Object, e As EventArgs)
        Using dlg As New OpenFileDialog()
            dlg.Filter = "Modelos Solid Edge|*.par;*.psm|PAR|*.par|PSM|*.psm"
            dlg.Title = "Seleccionar pieza suelta para corte láser"
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            txtLaserInputPath.Text = dlg.FileName
            RefreshLaserInputTypeLabel()
            AppendLaserLog("[LASER][UI][LOOSE] " & dlg.FileName)
        End Using
    End Sub

    Private Sub btnLaserSelectOutput_Click(sender As Object, e As EventArgs)
        Using dlg As New FolderBrowserDialog()
            dlg.Description = "Seleccione la carpeta de salida para la documentación de corte láser"
            If Not String.IsNullOrWhiteSpace(txtLaserOutputFolder.Text) AndAlso Directory.Exists(txtLaserOutputFolder.Text) Then
                dlg.SelectedPath = txtLaserOutputFolder.Text
            End If
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            _laserOutputFolderSelectedManually = True
            txtLaserOutputFolder.Text = dlg.SelectedPath
            AppendLaserLog("[LASER][UI][OUTPUT] " & dlg.SelectedPath)
        End Using
    End Sub

    Private Async Sub btnLaserScanInput_Click(sender As Object, e As EventArgs)
        Dim asmPaths As List(Of String) = GetLaserAsmPathsToScan()
        Dim loosePath As String = If(txtLaserInputPath Is Nothing, "", txtLaserInputPath.Text).Trim()

        If asmPaths.Count = 0 AndAlso (String.IsNullOrWhiteSpace(loosePath) OrElse Not File.Exists(loosePath)) Then
            MessageBox.Show(Me,
                            "Añada uno o varios ASM con «Añadir ASM...» o indique una pieza suelta PAR/PSM.",
                            "Corte láser",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information)
            Return
        End If

        If String.IsNullOrWhiteSpace(txtLaserOutputFolder.Text) Then
            Dim seedPath As String = If(asmPaths.Count > 0, asmPaths(0), loosePath)
            txtLaserOutputFolder.Text = OutputPathService.BuildDefaultOutputFolder(seedPath)
        End If

        Dim logger As New AppLogger(AddressOf AppendLaserLog)
        Dim service As New LaserCutPreparationService(logger)
        Dim outputFolder As String = txtLaserOutputFolder.Text.Trim()
        Dim excludeKeywords = ReadAssemblyExcludeKeywords()

        Try
            txtLaserLog.Clear()
            ResetLaserProgress()
            SetLaserStatus("Escaneando piezas para corte láser...", 10)
            StartLaserOperation(Math.Max(1, asmPaths.Count), "Escaneo")
            RefreshLaserInputTypeLabel()

            AppendLaserLog("[LASER][FILTER][KEYWORDS] count=" & excludeKeywords.Count.ToString(CultureInfo.InvariantCulture))
            _laserScannedAsmPaths = New List(Of String)(asmPaths)

            Dim pieceListsByAsm As New List(Of KeyValuePair(Of String, List(Of LaserCutPieceInfo)))()
            Dim hardwareLists As New List(Of List(Of AssemblyHardwareItem))()

            If asmPaths.Count > 0 Then
                Dim asmIndex As Integer = 0

                For Each asmPath In asmPaths
                    asmIndex += 1
                    SetLaserStatus("Escaneando ASM " & asmIndex.ToString(CultureInfo.InvariantCulture) &
                                   "/" & asmPaths.Count.ToString(CultureInfo.InvariantCulture) & "...", 10 + ((asmIndex * 50) \ Math.Max(1, asmPaths.Count)))
                    AppendLaserLog("[LASER][ASM][SCAN] " & asmPath)

                    Dim items = Await StaComInvoker.Run(Function()
                                                            Return AssemblyComponentService.LoadAssemblyComponentItems(asmPath, True, False, logger)
                                                        End Function).ConfigureAwait(True)

                    Dim asmPieces = service.BuildPieceListFromComponentItems(
                        items, outputFolder, excludeKeywords, asmPath, applyIncludeFilters:=False)
                    pieceListsByAsm.Add(New KeyValuePair(Of String, List(Of LaserCutPieceInfo))(asmPath, asmPieces))
                    hardwareLists.Add(service.BuildHardwareListFromComponentItems(items))
                Next
            Else
                _laserScannedAsmPaths.Clear()
            End If

            If Not String.IsNullOrWhiteSpace(loosePath) AndAlso File.Exists(loosePath) Then
                Dim looseExt As String = Path.GetExtension(loosePath).ToLowerInvariant()
                If Not String.Equals(looseExt, ".asm", StringComparison.OrdinalIgnoreCase) Then
                    Dim fakeItems As New List(Of AssemblyComponentItem) From {
                        New AssemblyComponentItem With {
                            .FullPath = loosePath,
                            .Kind = If(String.Equals(looseExt, ".psm", StringComparison.OrdinalIgnoreCase), "PSM", "PAR"),
                            .DisplayName = Path.GetFileName(loosePath),
                            .OccurrenceCount = 1
                        }
                    }
                    Dim loosePieces = service.BuildPieceListFromComponentItems(
                        fakeItems, outputFolder, excludeKeywords, applyIncludeFilters:=False)
                    pieceListsByAsm.Add(New KeyValuePair(Of String, List(Of LaserCutPieceInfo))("(pieza suelta)", loosePieces))
                End If
            End If

            If pieceListsByAsm.Count = 0 Then
                MessageBox.Show(Me, "No se encontraron piezas para cargar.", "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If

            If pieceListsByAsm.Count = 1 Then
                _laserPieces = pieceListsByAsm(0).Value
                LaserCutPartFilters.ApplyIncludeFilters(_laserPieces, excludeKeywords, AddressOf AppendLaserLog)
            Else
                _laserPieces = service.MergePieceListsFromAssemblies(pieceListsByAsm, excludeKeywords)
            End If

            _laserHardware = service.MergeHardwareLists(hardwareLists)

            _laserTotalItems = Math.Max(1, _laserPieces.Count)
            SetLaserStatus("Leyendo espesores y materiales...", 70)

            Await StaComInvoker.Run(Function()
                                        service.FillThicknessesFromDraftsAndModels(_laserPieces, outputFolder, False)
                                        Return True
                                    End Function).ConfigureAwait(True)

            FinalizeLaserPiecesAfterScan()
            BindLaserGrid()
            SetLaserStatus("Piezas preparadas para revisión.", 100)

            Dim includedCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.Include).Count()
            Dim filteredCount As Integer = _laserPieces.Count - includedCount
            Dim commonCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.IsCommonAcrossAssemblies()).Count()
            AppendLaserLog("[LASER][SCAN][OK] asm=" & _laserScannedAsmPaths.Count.ToString(CultureInfo.InvariantCulture) &
                           " piezas=" & _laserPieces.Count.ToString(CultureInfo.InvariantCulture) &
                           " comunes=" & commonCount.ToString(CultureInfo.InvariantCulture) &
                           " incluidas=" & includedCount.ToString(CultureInfo.InvariantCulture) &
                           " filtradas=" & filteredCount.ToString(CultureInfo.InvariantCulture) &
                           " hardware=" & _laserHardware.Count.ToString(CultureInfo.InvariantCulture))
        Catch ex As Exception
            SetLaserStatus("Error al escanear piezas.", 0)
            AppendLaserLog("[LASER][SCAN][FAIL] " & ex.Message)
            MessageBox.Show(Me, ex.Message, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndLaserOperation()
        End Try
    End Sub

    Private Sub btnLaserFillMaterial_Click(sender As Object, e As EventArgs)
        If _laserPieces Is Nothing OrElse _laserPieces.Count = 0 Then
            MessageBox.Show(Me, "Primero carga piezas para corte láser.", "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        SyncLaserGridToModel()
        Dim defaultValue As String = "AISI304"
        Dim chosen As String = Microsoft.VisualBasic.Interaction.InputBox(
            "Indica el material a aplicar a las piezas incluidas sin material." & Environment.NewLine &
            "Ejemplos: AISI304, S275JR, S355J2+N, HB400",
            "Rellenar material",
            defaultValue)

        If String.IsNullOrWhiteSpace(chosen) Then Return

        Dim updated As Integer = 0
        For Each piece In _laserPieces
            If piece Is Nothing OrElse Not piece.Include Then Continue For
            If String.IsNullOrWhiteSpace(piece.Material) Then
                piece.Material = chosen.Trim()
                updated += 1
            End If
        Next

        BindLaserGrid()
        AppendLaserLog("[LASER][MATERIAL][FILL] material=" & chosen.Trim() &
                       " piezasActualizadas=" & updated.ToString(CultureInfo.InvariantCulture))
    End Sub

    Private Async Sub btnLaserPrepareDocs_Click(sender As Object, e As EventArgs)
        If _laserPieces Is Nothing OrElse _laserPieces.Count = 0 Then
            MessageBox.Show(Me, "No hay piezas cargadas para preparar la documentación.", "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        SyncLaserGridToModel()

        BeginMasterOutputSession("laser", AddressOf AppendLaserLog)
        Dim inputPath As String = GetLaserSourceAssemblySummary()
        Dim outputFolder As String = MasterOutputPathService.GetSessionFolder()
        Dim draftSearchRoot As String = If(txtLaserOutputFolder Is Nothing, "", txtLaserOutputFolder.Text).Trim()

        If Not EnsureLaserThicknesses() Then Return

        Dim templateDft As String = If(txtCleanTemplateDftPath Is Nothing, "", txtCleanTemplateDftPath.Text).Trim()
        If String.IsNullOrWhiteSpace(templateDft) Then templateDft = AppDefaults.DefaultCleanTemplate
        If Not File.Exists(templateDft) Then
            MessageBox.Show(Me, "No existe la plantilla DXF_LIMPIO:" & Environment.NewLine & templateDft, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim logger As New AppLogger(AddressOf AppendLaserLog)
        Dim sheetService As New LaserCutSheetService(logger)
        Dim includedCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.Include).Count()

        Try
            ResetLaserProgress()
            StartLaserOperation(Math.Max(1, includedCount), "Generando plano de corte láser")
            SetLaserStatus("Creando Piezas a pedir de Corte.dft (vistas 1:1 por espesor)...", 15)

            Dim piecesCopy = _laserPieces.ToList()
            Dim hardwareCopy = If(_laserHardware, New List(Of AssemblyHardwareItem)()).ToList()

            Dim result = Await StaComInvoker.Run(Function()
                                                     OleMessageFilter.Register()
                                                     Try
                                                         Dim session As New SolidEdgeSession(logger)
                                                         If Not session.Connect(True) Then
                                                             Throw New InvalidOperationException("No se pudo conectar con Solid Edge.")
                                                         End If
                                                         Return sheetService.GenerateLaserCutSheet(
                                                             session.ApplicationObject,
                                                             piecesCopy,
                                                             outputFolder,
                                                             templateDft,
                                                             True,
                                                             inputPath,
                                                             hardwareCopy,
                                                             draftSearchRoot)
                                                     Finally
                                                         Try : OleMessageFilter.Revoke() : Catch : End Try
                                                     End Try
                                                 End Function).ConfigureAwait(True)

            _laserPieces = piecesCopy
            BindLaserGrid()

            If result Is Nothing OrElse Not result.Success Then
                Throw New InvalidOperationException(If(result Is Nothing, "No se ha generado ningún resultado.", result.ErrorMessage))
            End If

            SetLaserStatus("Documentación generada correctamente.", 100)
            AppendLaserLog("[LASER][GENERATE][OK] carpeta=" & result.OutputFolder)
            If Not String.IsNullOrWhiteSpace(result.DftPath) Then AppendLaserLog("[LASER][DFT] " & result.DftPath)
            If Not String.IsNullOrWhiteSpace(result.ExcelListPath) Then AppendLaserLog("[LASER][LIST][PIECES] " & result.ExcelListPath)
            If Not String.IsNullOrWhiteSpace(result.HardwareListPath) Then AppendLaserLog("[LASER][LIST][HARDWARE] " & result.HardwareListPath)
            If Not String.IsNullOrWhiteSpace(result.BendListPath) Then AppendLaserLog("[LASER][LIST][BEND] " & result.BendListPath)
            If Not String.IsNullOrWhiteSpace(result.LaserLogPath) Then AppendLaserLog("[LASER][LOG] " & result.LaserLogPath)
            OpenOutputLocation(result.OutputFolder, AddressOf AppendLaserLog)
        Catch ex As Exception
            SetLaserStatus("Error al preparar documentación.", 0)
            AppendLaserLog("[LASER][GENERATE][FAIL] " & ex.Message)
            MessageBox.Show(Me, ex.Message, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndLaserOperation()
        End Try
    End Sub

    Private Function EnsureLaserThicknesses() As Boolean
        For Each piece In _laserPieces
            If piece Is Nothing OrElse Not piece.Include Then Continue For
            If piece.ThicknessMm.HasValue AndAlso piece.ThicknessMm.Value > 0 Then Continue For

            Dim proposed As String = If(String.IsNullOrWhiteSpace(piece.ThicknessText), "", piece.ThicknessText)
            Dim answer As String = Microsoft.VisualBasic.Interaction.InputBox(
                "Indica el espesor en mm para la pieza:" & Environment.NewLine & piece.FileNameNoExt,
                "Espesor faltante",
                proposed)
            If String.IsNullOrWhiteSpace(answer) Then
                AppendLaserLog("[LASER][THICKNESS][CANCELLED] file=" & piece.FileName)
                Return False
            End If

            Dim parsed = LaserCutPreparationService.TryParseThicknessMm(answer)
            If Not parsed.HasValue OrElse parsed.Value <= 0 Then
                MessageBox.Show(Me, "Espesor no válido para " & piece.FileNameNoExt, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return False
            End If

            piece.ThicknessMm = parsed.Value
            piece.ThicknessText = parsed.Value.ToString("0.###", CultureInfo.InvariantCulture)
            If String.IsNullOrWhiteSpace(piece.Status) OrElse String.Equals(piece.Status, "Falta espesor", StringComparison.OrdinalIgnoreCase) Then
                piece.Status = "Listo"
            End If
        Next

        BindLaserGrid()
        Return True
    End Function

    Private Sub FinalizeLaserPiecesAfterScan()
        For Each piece In _laserPieces
            If piece Is Nothing Then Continue For

            If piece.HasFlatPattern Is Nothing Then
                piece.HasFlatPattern = If(String.Equals(piece.FileType, "PSM", StringComparison.OrdinalIgnoreCase), True, CType(Nothing, Boolean?))
            End If
            If piece.IsBent Is Nothing AndAlso String.Equals(piece.FileType, "PSM", StringComparison.OrdinalIgnoreCase) Then
                piece.IsBent = False
            End If
            If piece.ThicknessMm.HasValue AndAlso piece.ThicknessMm.Value > 0 Then
                If String.IsNullOrWhiteSpace(piece.Status) OrElse String.Equals(piece.Status, "Falta espesor", StringComparison.OrdinalIgnoreCase) Then
                    piece.Status = "Listo"
                End If
            ElseIf String.IsNullOrWhiteSpace(piece.Status) Then
                piece.Status = "Falta espesor"
            End If

            If piece.IsCommonAcrossAssemblies() AndAlso If(piece.Notes, "").IndexOf("común", StringComparison.OrdinalIgnoreCase) < 0 Then
                If String.IsNullOrWhiteSpace(piece.Notes) Then
                    piece.Notes = "Pieza común en " & piece.AssemblyHitCount.ToString(CultureInfo.InvariantCulture) & " ASM"
                Else
                    piece.Notes = piece.Notes & " | Común en " & piece.AssemblyHitCount.ToString(CultureInfo.InvariantCulture) & " ASM"
                End If
            End If
        Next
    End Sub

    Private Sub btnLaserIncludeCommon_Click(sender As Object, e As EventArgs)
        If _laserPieces Is Nothing OrElse _laserPieces.Count = 0 Then
            MessageBox.Show(Me, "Primero escanee uno o varios ASM.", "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim minimumHits As Integer = 2
        If _laserScannedAsmPaths IsNot Nothing AndAlso _laserScannedAsmPaths.Count > 1 Then
            minimumHits = 2
        End If

        Dim updated As Integer = 0
        For Each piece In _laserPieces
            If piece Is Nothing Then Continue For
            If piece.AssemblyHitCount >= minimumHits Then
                piece.Include = True
                updated += 1
            End If
        Next

        BindLaserGrid()
        AppendLaserLog("[LASER][UI][COMMON][INCLUDE] piezas=" & updated.ToString(CultureInfo.InvariantCulture))
    End Sub

    Private Sub BindLaserGrid()
        If dgvLaserPieces Is Nothing Then Return

        dgvLaserPieces.Rows.Clear()
        For index As Integer = 0 To _laserPieces.Count - 1
            Dim piece = _laserPieces(index)
            Dim flatText As String = "?"
            If piece.HasFlatPattern.HasValue Then flatText = If(piece.HasFlatPattern.Value, "Sí", "No")
            Dim bentText As String = "?"
            If piece.IsBent.HasValue Then bentText = If(piece.IsBent.Value, "Sí", "No")
            Dim thicknessText As String = If(piece.ThicknessMm.HasValue,
                                             piece.ThicknessMm.Value.ToString("0.###", CultureInfo.InvariantCulture),
                                             If(piece.ThicknessText, ""))
            Dim rowIndex As Integer = dgvLaserPieces.Rows.Add(
                piece.Include,
                piece.AssemblyHitCount.ToString(CultureInfo.InvariantCulture),
                piece.GetSourceAssembliesDisplay(),
                piece.FileNameNoExt,
                piece.FilePath,
                piece.FileType,
                thicknessText,
                If(piece.Material, ""),
                bentText,
                flatText,
                piece.Quantity.ToString(CultureInfo.InvariantCulture),
                piece.Status,
                If(piece.Notes, ""))
            dgvLaserPieces.Rows(rowIndex).Tag = index
            If piece.IsCommonAcrossAssemblies() Then
                dgvLaserPieces.Rows(rowIndex).DefaultCellStyle.BackColor = Color.FromArgb(232, 245, 233)
            End If
        Next

        UpdateLaserSummary()
    End Sub

    Private Sub SyncLaserGridToModel()
        If dgvLaserPieces Is Nothing Then Return

        For Each row As DataGridViewRow In dgvLaserPieces.Rows
            If row Is Nothing OrElse row.IsNewRow OrElse row.Tag Is Nothing Then Continue For
            Dim idx As Integer = CInt(row.Tag)
            If idx < 0 OrElse idx >= _laserPieces.Count Then Continue For

            Dim piece = _laserPieces(idx)
            piece.Include = Convert.ToBoolean(If(row.Cells("colLaserInclude").Value, False))
            piece.ThicknessText = Convert.ToString(row.Cells("colLaserThickness").Value).Trim()
            Dim parsed = LaserCutPreparationService.TryParseThicknessMm(piece.ThicknessText)
            piece.ThicknessMm = If(parsed.HasValue, parsed.Value, CType(Nothing, Double?))
            piece.Material = Convert.ToString(row.Cells("colLaserMaterial").Value).Trim()
            piece.Notes = Convert.ToString(row.Cells("colLaserNotes").Value).Trim()

            Dim qtyText As String = Convert.ToString(row.Cells("colLaserQty").Value).Trim()
            Dim qtyValue As Integer = 0
            If Integer.TryParse(qtyText, qtyValue) AndAlso qtyValue > 0 Then
                piece.Quantity = qtyValue
            End If

            Dim bentValue As String = Convert.ToString(row.Cells("colLaserBent").Value).Trim()
            Select Case bentValue
                Case "Sí"
                    piece.IsBent = True
                Case "No"
                    piece.IsBent = False
                Case Else
                    piece.IsBent = Nothing
            End Select

            If piece.ThicknessMm.HasValue AndAlso piece.ThicknessMm.Value > 0 Then
                If String.IsNullOrWhiteSpace(piece.Status) OrElse String.Equals(piece.Status, "Falta espesor", StringComparison.OrdinalIgnoreCase) Then
                    piece.Status = "Listo"
                End If
            Else
                piece.Status = "Falta espesor"
            End If
        Next

        UpdateLaserSummary()
    End Sub

    Private Sub UpdateLaserSummary()
        If lblLaserSummary Is Nothing Then Return

        Dim included = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.Include).ToList()
        Dim filteredCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso Not p.Include).Count()
        Dim totalQty As Integer = included.Sum(Function(p) Math.Max(1, p.Quantity))
        Dim missingThickness As Integer = Enumerable.Count(included, Function(p) Not p.ThicknessMm.HasValue OrElse p.ThicknessMm.Value <= 0)
        Dim psmCount As Integer = Enumerable.Count(included, Function(p) String.Equals(p.FileType, "PSM", StringComparison.OrdinalIgnoreCase))
        Dim parCount As Integer = Enumerable.Count(included, Function(p) String.Equals(p.FileType, "PAR", StringComparison.OrdinalIgnoreCase))

        Dim commonCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.IsCommonAcrossAssemblies()).Count()

        lblLaserSummary.Text = String.Format(CultureInfo.InvariantCulture,
                                             "ASM escaneados={0} | Incluidas={1} | Filtradas={2} | Comunes={3} | Cantidad={4} | PAR={5} | PSM={6} | Espesores pendientes={7} | Hardware/comercial={8}",
                                             If(_laserScannedAsmPaths Is Nothing, 0, _laserScannedAsmPaths.Count),
                                             included.Count,
                                             filteredCount,
                                             commonCount,
                                             totalQty,
                                             parCount,
                                             psmCount,
                                             missingThickness,
                                             _laserHardware.Count)
    End Sub

    Private Sub AppendLaserLog(message As String)
        AppendRichTextLog(txtLaserLog, message)
    End Sub

    Private Sub ResetLaserProgress()
        _laserUiTimer.Stop()
        _laserOperationStopwatch = Nothing
        _laserItemStopwatch = Nothing
        If progressLaser IsNot Nothing Then progressLaser.Value = 0
        _laserCurrentItemIndex = 0
        _laserTotalItems = 0
        _laserCurrentItemName = String.Empty
        _laserStatusBaseText = "Preparado"
        If lblLaserTimePiece IsNot Nothing Then lblLaserTimePiece.Text = "00:00"
        If lblLaserTimeTotal IsNot Nothing Then lblLaserTimeTotal.Text = "00:00"
        RefreshLaserProgressStatus()
    End Sub

    Private Sub SetLaserStatus(text As String, Optional progressValue As Integer = -1)
        _laserStatusBaseText = If(text, "Preparado")
        If lblLaserStatus IsNot Nothing Then lblLaserStatus.Text = _laserStatusBaseText

        If progressLaser IsNot Nothing AndAlso progressValue >= 0 Then
            Dim normalized As Integer = Math.Max(progressLaser.Minimum, Math.Min(progressLaser.Maximum, progressValue))
            progressLaser.Value = normalized
        End If

        RefreshLaserProgressStatus()
    End Sub

    Private Sub StartLaserOperation(totalItems As Integer, statusBase As String)
        _laserTotalItems = Math.Max(0, totalItems)
        _laserCurrentItemIndex = 0
        _laserCurrentItemName = String.Empty
        _laserStatusBaseText = statusBase
        _laserOperationStopwatch = Stopwatch.StartNew()
        _laserItemStopwatch = Stopwatch.StartNew()
        _laserUiTimer.Start()
        RefreshLaserProgressStatus()
    End Sub

    Private Sub EndLaserOperation()
        If _laserItemStopwatch IsNot Nothing AndAlso _laserItemStopwatch.IsRunning Then _laserItemStopwatch.Stop()
        If _laserOperationStopwatch IsNot Nothing AndAlso _laserOperationStopwatch.IsRunning Then _laserOperationStopwatch.Stop()
        _laserUiTimer.Stop()
        RefreshLaserProgressStatus()
    End Sub

    Private Sub HandleLaserUiTimerTick(sender As Object, e As EventArgs)
        RefreshLaserProgressStatus()
    End Sub

    Private Sub RefreshLaserProgressStatus()
        If lblLaserStatus Is Nothing Then Return

        Dim parts As New List(Of String)()
        If Not String.IsNullOrWhiteSpace(_laserStatusBaseText) Then parts.Add(_laserStatusBaseText)
        If _laserTotalItems > 0 Then
            parts.Add(String.Format(CultureInfo.InvariantCulture, "Piezas {0}/{1}", Math.Min(_laserCurrentItemIndex, _laserTotalItems), _laserTotalItems))
        End If
        If _laserItemStopwatch IsNot Nothing Then
            parts.Add("Actual " & FormatElapsed(_laserItemStopwatch.Elapsed))
        End If
        If _laserOperationStopwatch IsNot Nothing Then
            parts.Add("Total " & FormatElapsed(_laserOperationStopwatch.Elapsed))
        End If
        If Not String.IsNullOrWhiteSpace(_laserCurrentItemName) Then parts.Add(_laserCurrentItemName)

        lblLaserStatus.Text = String.Join(" | ", parts)
        If lblLaserClock IsNot Nothing Then
            lblLaserClock.Text = Date.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
        End If
        If lblLaserTimePiece IsNot Nothing Then
            lblLaserTimePiece.Text = If(_laserItemStopwatch Is Nothing, "00:00", FormatElapsed(_laserItemStopwatch.Elapsed))
        End If
        If lblLaserTimeTotal IsNot Nothing Then
            lblLaserTimeTotal.Text = If(_laserOperationStopwatch Is Nothing, "00:00", FormatElapsed(_laserOperationStopwatch.Elapsed))
        End If
    End Sub

    Private Sub InitializeConfigurationAnalyzeDftButton()
        If btnAnalyzeDft IsNot Nothing Then Return

        btnAnalyzeDft = New Button() With {
            .Text = "Analizar DFT",
            .Left = 12,
            .Top = 294,
            .Width = Math.Max(200, tabConfiguration.ClientSize.Width - 24),
            .Height = 30,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }
        tabConfiguration.Controls.Add(btnAnalyzeDft)
        AddHandler btnAnalyzeDft.Click, AddressOf btnAnalyzeDft_Click
    End Sub

    Private Async Sub btnAnalyzeDft_Click(sender As Object, e As EventArgs)
        Dim dftPath As String = String.Empty
        Dim selected = GetSelectedDimensionDftPaths()
        If selected.Count > 0 Then
            dftPath = selected(0)
        End If

        Using dialog As New OpenFileDialog()
            dialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
            dialog.CheckFileExists = True
            If File.Exists(dftPath) Then
                dialog.InitialDirectory = Path.GetDirectoryName(dftPath)
                dialog.FileName = Path.GetFileName(dftPath)
            End If
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
            dftPath = dialog.FileName
        End Using

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return

        BeginMasterOutputSession("analizar_dft", AddressOf AppendLog)
        SetConfigurationProgress(5, "Analizando DFT...")
        btnAnalyzeDft.Enabled = False

        Dim logger As New AppLogger(AddressOf AppendLog)
        Dim outputFolder As String = MasterOutputPathService.GetSessionFolder()

        Try
            Dim ok As Boolean = Await Task.Run(
                Function() DftAuditService.AnalyzeDft(dftPath, logger, keepSolidEdgeVisible:=True, outputFolder))
            SetConfigurationProgress(100, If(ok, "Análisis DFT completado", "Análisis DFT con errores"))
            If ok Then
                AppendLog("[DFT][AUDIT][UI] Revisa audit_*.txt y geometry_*.txt en: " & outputFolder)
            End If
        Catch ex As Exception
            AppendLog("[DFT][AUDIT][UI][FAIL] " & ex.Message)
            SetConfigurationProgress(100, "Error al analizar DFT")
        Finally
            btnAnalyzeDft.Enabled = True
        End Try
    End Sub

    Private Sub SetConfigurationProgress(value As Integer, status As String)
        If progressConfiguration IsNot Nothing Then progressConfiguration.Value = Math.Max(0, Math.Min(100, value))
        If lblConfigurationProgressStatus IsNot Nothing Then lblConfigurationProgressStatus.Text = status
    End Sub

    Private Sub InitializeConfigurationExtensions()
        InitializeConfigurationAnalyzeDftButton()
        InitializeConfigurationThemeControls()
        If txtConfigAssemblyKeywords IsNot Nothing Then Return

        Dim group As New GroupBox() With {
            .Text = "Palabras tabu para conjuntos / subconjuntos",
            .Left = 12,
            .Top = 334,
            .Width = Math.Max(360, tabConfiguration.ClientSize.Width - 24),
            .Height = 180,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        txtConfigAssemblyKeywords = New TextBox() With {
            .Multiline = True,
            .ScrollBars = ScrollBars.Vertical,
            .Left = 12,
            .Top = 24,
            .Width = Math.Max(220, group.ClientSize.Width - 124),
            .Height = 112,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }
        btnConfigSaveKeywords = New Button() With {
            .Text = "Guardar / aplicar",
            .Left = Math.Max(230, group.ClientSize.Width - 104),
            .Top = 24,
            .Width = 92,
            .Height = 28,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Right
        }
        Dim helpLabel As New Label() With {
            .Text = "Una palabra por línea. Se usan para auto-desmarcar piezas al escanear ASM (pestañas Conjuntos y Corte láser).",
            .Left = 12,
            .Top = 144,
            .Width = group.ClientSize.Width - 24,
            .Height = 24,
            .Anchor = AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Bottom
        }

        txtConfigAssemblyKeywords.Text = String.Join(Environment.NewLine, _defaultAssemblyExcludeKeywords)
        group.Controls.Add(txtConfigAssemblyKeywords)
        group.Controls.Add(btnConfigSaveKeywords)
        group.Controls.Add(helpLabel)
        tabConfiguration.Controls.Add(group)

        AddHandler btnConfigSaveKeywords.Click,
            Sub()
                If txtAssemblyKeywords IsNot Nothing Then
                    txtAssemblyKeywords.Text = txtConfigAssemblyKeywords.Text
                End If
                AppendAssemblyLog("[ASM][CONFIG][KEYWORDS][SAVE] Lista actualizada desde configuración.")
                MessageBox.Show(Me, "Palabras tabu actualizadas.", "Configuración", MessageBoxButtons.OK, MessageBoxIcon.Information)
            End Sub
    End Sub

    Private Sub InitializeConfigurationThemeControls()
        If _configurationThemeGroup IsNot Nothing Then Return

        _configurationThemeGroup = New GroupBox() With {
            .Text = "Apariencia",
            .Left = 12,
            .Top = 218,
            .Width = Math.Max(360, tabConfiguration.ClientSize.Width - 24),
            .Height = 68,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        chkConfigDarkMode = New CheckBox() With {
            .Text = "Modo oscuro (estilo Solid Edge)",
            .Left = 16,
            .Top = 28,
            .Width = 320,
            .Checked = UiThemePreferences.IsDarkModeEnabled()
        }
        _configurationThemeGroup.Controls.Add(chkConfigDarkMode)
        tabConfiguration.Controls.Add(_configurationThemeGroup)
        AddHandler chkConfigDarkMode.CheckedChanged, AddressOf HandleDarkModeToggle
    End Sub

    Private Sub InitializeEspiraTab()
        If _tabEspira IsNot Nothing Then Return

        _tabEspira = New TabPage("Espira") With {.UseVisualStyleBackColor = True}
        _espiraEmbeddedForm = New EspiraConrad_Automatizacion.MainForm() With {
            .TopLevel = False,
            .FormBorderStyle = FormBorderStyle.None,
            .Dock = DockStyle.Fill
        }
        _tabEspira.Controls.Add(_espiraEmbeddedForm)
        _espiraEmbeddedForm.Show()

        tabMain.TabPages.Add(_tabEspira)
    End Sub

    Private Sub InitializeWorkContextControls()
        If _workContextGroup IsNot Nothing Then Return

        _workContextGroup = New GroupBox() With {
            .Text = "Cliente / entorno de trabajo (carpeta de salida y cajetín fijo)",
            .Left = 12,
            .Top = 12,
            .Width = Math.Max(360, tabConfiguration.ClientSize.Width - 24),
            .Height = 198,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        Dim lblProfile As New Label() With {.Text = "Perfil activo", .Left = 12, .Top = 28, .Width = 90}
        cmbWorkContext = New ComboBox() With {
            .Left = 108,
            .Top = 24,
            .Width = Math.Max(180, _workContextGroup.ClientSize.Width - 320),
            .DropDownStyle = ComboBoxStyle.DropDownList,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        Dim btnWorkContextNew As New Button() With {.Text = "Nuevo", .Left = Math.Max(290, _workContextGroup.ClientSize.Width - 206), .Top = 23, .Width = 60, .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
        Dim btnWorkContextEdit As New Button() With {.Text = "Editar", .Left = Math.Max(356, _workContextGroup.ClientSize.Width - 140), .Top = 23, .Width = 60, .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
        Dim btnWorkContextDelete As New Button() With {.Text = "Eliminar", .Left = Math.Max(422, _workContextGroup.ClientSize.Width - 74), .Top = 23, .Width = 62, .Anchor = AnchorStyles.Top Or AnchorStyles.Right}

        Dim lblRoot As New Label() With {.Text = "Carpeta base", .Left = 12, .Top = 62, .Width = 90}
        txtWorkContextOutputRoot = New TextBox() With {
            .Left = 108,
            .Top = 58,
            .Width = Math.Max(180, _workContextGroup.ClientSize.Width - 124),
            .ReadOnly = True,
            .BackColor = SystemColors.ControlLightLight,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        Dim hint As New Label() With {
            .Text = "Cada perfil define dónde se guardan los DFT (carpeta base + subcarpeta con fecha/hora) y qué campos del cajetín son siempre iguales.",
            .Left = 12,
            .Top = 92,
            .Width = _workContextGroup.ClientSize.Width - 24,
            .Height = 36,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        Dim btnWorkContextApply As New Button() With {
            .Text = "Aplicar perfil activo",
            .Left = 12,
            .Top = 136,
            .Width = 140,
            .Height = 28
        }

        _workContextGroup.Controls.Add(lblProfile)
        _workContextGroup.Controls.Add(cmbWorkContext)
        _workContextGroup.Controls.Add(btnWorkContextNew)
        _workContextGroup.Controls.Add(btnWorkContextEdit)
        _workContextGroup.Controls.Add(btnWorkContextDelete)
        _workContextGroup.Controls.Add(lblRoot)
        _workContextGroup.Controls.Add(txtWorkContextOutputRoot)
        _workContextGroup.Controls.Add(hint)
        _workContextGroup.Controls.Add(btnWorkContextApply)
        tabConfiguration.Controls.Add(_workContextGroup)

        RefreshWorkContextComboItems()

        AddHandler cmbWorkContext.SelectedIndexChanged, AddressOf HandleWorkContextComboChanged
        AddHandler btnWorkContextNew.Click, AddressOf HandleWorkContextNewClick
        AddHandler btnWorkContextEdit.Click, AddressOf HandleWorkContextEditClick
        AddHandler btnWorkContextDelete.Click, AddressOf HandleWorkContextDeleteClick
        AddHandler btnWorkContextApply.Click, Sub() ApplyActiveWorkContext("manual_apply")
    End Sub

    Private Sub RefreshWorkContextComboItems()
        If cmbWorkContext Is Nothing Then Return

        Dim store = WorkContextPreferences.LoadStore()
        Dim active = WorkContextPreferences.GetActiveProfile()

        _loadingWorkContextCombo = True
        Try
            cmbWorkContext.Items.Clear()
            For Each profile In store.Profiles
                cmbWorkContext.Items.Add(New WorkContextComboItem(profile))
            Next

            Dim selectedIndex As Integer = -1
            For index As Integer = 0 To cmbWorkContext.Items.Count - 1
                Dim item = TryCast(cmbWorkContext.Items(index), WorkContextComboItem)
                If item IsNot Nothing AndAlso String.Equals(item.Profile.Id, active.Id, StringComparison.OrdinalIgnoreCase) Then
                    selectedIndex = index
                    Exit For
                End If
            Next

            If selectedIndex >= 0 Then
                cmbWorkContext.SelectedIndex = selectedIndex
            ElseIf cmbWorkContext.Items.Count > 0 Then
                cmbWorkContext.SelectedIndex = 0
            End If

            UpdateWorkContextSummary(active)
        Finally
            _loadingWorkContextCombo = False
        End Try
    End Sub

    Private Sub UpdateWorkContextSummary(profile As WorkContextProfile)
        If profile Is Nothing Then Return
        If txtWorkContextOutputRoot IsNot Nothing Then
            txtWorkContextOutputRoot.Text = profile.OutputRootFolder
        End If
        If lblOutputFolder IsNot Nothing Then
            lblOutputFolder.Text = "Carpeta de salida [" & profile.Name & "]"
        End If
        If lblDimensionOutputFolder IsNot Nothing Then
            lblDimensionOutputFolder.Text = "Carpeta de salida [" & profile.Name & "]"
        End If
    End Sub

    Private Sub HandleWorkContextComboChanged(sender As Object, e As EventArgs)
        If _loadingWorkContextCombo OrElse cmbWorkContext Is Nothing Then Return
        Dim item = TryCast(cmbWorkContext.SelectedItem, WorkContextComboItem)
        If item Is Nothing Then Return
        WorkContextPreferences.SetActiveProfile(item.Profile.Id)
        ApplyActiveWorkContext("profile_switch")
    End Sub

    Private Sub HandleWorkContextNewClick(sender As Object, e As EventArgs)
        Using editor As New WorkContextEditorForm(Nothing)
            If editor.ShowDialog(Me) <> DialogResult.OK Then Return
            Dim profile = editor.BuildProfile()
            WorkContextPreferences.UpsertProfile(profile)
            RefreshWorkContextComboItems()
            ApplyActiveWorkContext("profile_new")
        End Using
    End Sub

    Private Sub HandleWorkContextEditClick(sender As Object, e As EventArgs)
        Dim profile = WorkContextPreferences.GetActiveProfile()
        Using editor As New WorkContextEditorForm(profile)
            If editor.ShowDialog(Me) <> DialogResult.OK Then Return
            Dim updated = editor.BuildProfile()
            WorkContextPreferences.UpsertProfile(updated)
            RefreshWorkContextComboItems()
            ApplyActiveWorkContext("profile_edit")
        End Using
    End Sub

    Private Sub HandleWorkContextDeleteClick(sender As Object, e As EventArgs)
        Dim profile = WorkContextPreferences.GetActiveProfile()
        Dim confirm = MessageBox.Show(Me,
                                      "¿Eliminar el perfil """ & profile.Name & """?",
                                      "Eliminar perfil",
                                      MessageBoxButtons.YesNo,
                                      MessageBoxIcon.Warning)
        If confirm <> DialogResult.Yes Then Return
        If Not WorkContextPreferences.DeleteProfile(profile.Id) Then
            MessageBox.Show(Me, "No se puede eliminar el último perfil.", "Perfil de trabajo", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        RefreshWorkContextComboItems()
        ApplyActiveWorkContext("profile_delete")
    End Sub

    Private Sub ApplyActiveWorkContext(context As String)
        Dim profile = WorkContextPreferences.GetActiveProfile()
        WorkContextPreferences.ApplyProfileOutputRoot(profile)
        BeginMasterOutputSession(SanitizeWorkContextLabel(profile.Name), AddressOf AppendLog)
        _outputFolderSelectedManually = False
        _assemblyOutputFolderSelectedManually = False
        _laserOutputFolderSelectedManually = False
        _dimensionOutputFolderSelectedManually = False
        ApplyWorkContextFixedCajetinToUi(profile)
        UpdateWorkContextSummary(profile)
        RecalculateOutputPaths(forceOutputFolder:=True)
        AppendLog("[WORKCTX][APPLY] profile=" & profile.Name & " root=" & profile.OutputRootFolder & " context=" & context)
    End Sub

    Private Shared Function SanitizeWorkContextLabel(name As String) As String
        Dim text = If(name, "perfil").Trim()
        If text.Length = 0 Then text = "perfil"
        Return text
    End Function

    Private Sub ApplyWorkContextFixedCajetinToUi(Optional profile As WorkContextProfile = Nothing)
        If txtMetadataCliente Is Nothing Then Return
        profile = If(profile, WorkContextPreferences.GetActiveProfile())
        Dim cajetin = If(profile?.Cajetin, New WorkContextCajetinDefaults())

        _loadingMetadataProgrammatically = True
        Try
            ApplyWorkContextField(txtMetadataCliente, lblMetadataClienteSource, cajetin.FixCliente, cajetin.Cliente)
            ApplyWorkContextField(txtMetadataProyecto, lblMetadataProyectoSource, cajetin.FixProyecto, cajetin.Proyecto)
            ApplyWorkContextField(txtMetadataPedido, lblMetadataPedidoSource, cajetin.FixPedido, cajetin.Pedido)
            ApplyWorkContextField(txtMetadataAutor, lblMetadataAutorSource, cajetin.FixAutor, cajetin.Autor)
            EnsureMetadataFieldEditable(txtMetadataTitulo)
            EnsureMetadataFieldEditable(txtMetadataRevision)
        Finally
            _loadingMetadataProgrammatically = False
        End Try

        RefreshMetadataPreviews()
    End Sub

    Private Shared Sub ApplyWorkContextField(textBox As TextBox,
                                             sourceLabel As Label,
                                             isFixed As Boolean,
                                             value As String)
        If textBox Is Nothing Then Return
        textBox.ReadOnly = isFixed
        If isFixed Then
            textBox.Text = If(value, String.Empty).Trim()
            If sourceLabel IsNot Nothing Then sourceLabel.Text = "perfil cliente (fijo)"
        End If
    End Sub

    Private Shared Sub EnsureMetadataFieldEditable(textBox As TextBox)
        If textBox Is Nothing Then Return
        textBox.ReadOnly = False
    End Sub

    Private NotInheritable Class WorkContextComboItem
        Public ReadOnly Property Profile As WorkContextProfile

        Public Sub New(profile As WorkContextProfile)
            Me.Profile = profile
        End Sub

        Public Overrides Function ToString() As String
            Return If(Profile?.Name, String.Empty)
        End Function
    End Class
End Class
