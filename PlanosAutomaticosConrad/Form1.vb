Imports System.IO
Imports System.Globalization
Imports System.Diagnostics
Imports System.Linq
Imports System.Text
Imports System.Runtime.InteropServices
Imports System.Threading
Imports System.Threading.Tasks
Imports PlanosAutomaticosConrad.DimensioningCore
Imports PlanosAutomaticosConrad.GeometryStudy
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports PlanosAutomaticosConrad.Phase1Dimensioning
Imports PlanosAutomaticosConrad.AxisInsertion
Imports SolidEdgeDraft

Public Partial Class Form1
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
    Private lblDimensionProductionGroup As Label
    Private lblDimensionDiagnosticsGroup As Label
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
    Private _assemblyBatchProgressUseCount As Boolean
    Private ReadOnly _defaultAssemblyExcludeKeywords As String() = {
        "skf", "nut", "2026", "2026_02", "screw", "duin", "iso", "bolt", "whaser", "washer",
        "snl", "sleeve", "22210", "22211", "22212", "fnl", "motor", "prensa", "estopada", "tornillo",
        "tuerca", "arandela", "fag"
    }
    Private txtAssemblyInputPath As TextBox
    Private btnSelectAssemblyInput As Button
    Private lstAssemblyExtraAsmPaths As ListBox
    Private btnAssemblyAddSubAsm As Button
    Private btnAssemblyRemoveSubAsm As Button
    Private btnAssemblyClearSubAsm As Button
    Private txtAssemblyOutputFolder As TextBox
    Private btnSelectAssemblyOutput As Button
    Private chkAssemblyUniqueOnly As CheckBox
    Private chkAssemblyGroupByPartName As CheckBox
    Private btnAssemblySendToLaser As Button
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
    Private dgvMetadataPartList As DataGridView
    Private lblMetadataPartListTableInfo As Label
    Private pnlMetadataPartListHiddenFields As Panel
    Private txtMetadataDenominacionPartList As TextBox
    Private lblMetadataDenominacionSource As Label
    Private _syncingMetadataPartListGrid As Boolean
    Private ReadOnly _metadataPartListHeaders As New List(Of String)()
    Private progressMetadata As ProgressBar
    Private lblMetadataStatus As Label
    Private ReadOnly _metadataUiTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Private _metadataOperationStopwatch As Stopwatch
    Private _metadataStatusBaseText As String = "Preparado"
    Private _loadedMetadataDftPath As String = String.Empty
    Private _loadedMetadataLinkedModelPath As String = String.Empty
    Private _loadingMetadataProgrammatically As Boolean
    Private _tabLaserCut As TabPage
    Private _tabProjectData As TabPage
    Private _tabDimensioningLab As TabPage
    Private lblDimensionLabHint As Label
    Private txtProjectCliente As TextBox
    Private txtProjectPedido As TextBox
    Private txtProjectProyecto As TextBox
    Private txtProjectAutor As TextBox
    Private txtProjectRevision As TextBox
    Private lblProjectDataStatus As Label
    Private btnProjectDataSave As Button
    Private _loadingProjectData As Boolean
    Private _laserPieces As New List(Of LaserCutPieceInfo)()
    Private _laserHardware As New List(Of AssemblyHardwareItem)()
    Private ReadOnly _laserUiTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Private _laserOperationStopwatch As Stopwatch
    Private _laserItemStopwatch As Stopwatch
    Private _laserStatusBaseText As String = "Preparado"
    Private _laserProgressUseCount As Boolean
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
    Private txtLaserDftSearchFolder As TextBox
    Private btnLaserSelectDftSearch As Button
    Private btnLaserResolveDfts As Button
    Private btnLaserSelectOutput As Button
    Private _laserOutputFolderSelectedManually As Boolean
    Private btnLaserScanInput As Button
    Private btnLaserPrepareDocs As Button
    Private btnLaserFillMaterial As Button
    Private btnLaserIncludeCommon As Button
    Private chkLaserGroupByPartName As CheckBox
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
    Private btnRunIntersectionGeometryStudy As Button
    Private btnRunSdkDimensionMethodLab As Button
    Private btnRunPhase1DimensionMatrix As Button
    Private txtDimensionOutputFolder As TextBox
    Private btnSelectDimensionOutputFolder As Button
    Private lblDimensionOutputFolder As Label
    Private _dimensionOutputFolderSelectedManually As Boolean
    Private btnDeleteDraftDimensions As Button
    Private btnPassDimensionsToBlue As Button
    Private btnInsertAutomaticAxes As Button
    Private btnRunDimensionAnchoringLab As Button
    Private btnRunDimensionBaselineEnganche As Button
    Private btnVerifyDimensionEnganche As Button
    Private btnAnalyzeDftDimensionsInDimensioning As Button
    Private _dimensioningLayoutHooked As Boolean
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
    Private btnAnalyzeDftDimensions As Button

    Private _uiSyncContext As SynchronizationContext

    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        _uiSyncContext = SynchronizationContext.Current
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
        InitializeProjectDataTab()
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
        InitializeStopButton()

        WarnIfMissingDefaultTemplate("Plantilla A3", AppDefaults.DefaultA3Template)
        WarnIfMissingDefaultTemplate("Plantilla A4", AppDefaults.DefaultA4Template)
        WarnIfMissingDefaultTemplate("Plantilla A2", AppDefaults.DefaultA2Template)
        WarnIfMissingDefaultTemplate("Plantilla A1", AppDefaults.DefaultA1Template)
        WarnIfMissingDefaultTemplate("Plantilla limpia", AppDefaults.DefaultCleanTemplate)
        ApplyCurrentUiTheme()
        WarmUpStaComInvoker()
    End Sub

    Private Sub WarmUpStaComInvoker()
        Task.Run(Async Function()
                     Try
                         Await StaComInvoker.Run(Function() True).ConfigureAwait(False)
                     Catch
                     End Try
                 End Function)
    End Sub

    Private Sub RunOnUiThread(action As Action)
        If action Is Nothing OrElse IsDisposed Then Return

        Dim sync = _uiSyncContext
        If sync IsNot Nothing Then
            sync.Post(Sub(state)
                          If Not IsDisposed Then action()
                      End Sub, Nothing)
            Return
        End If

        If InvokeRequired Then
            Try
                If IsHandleCreated Then BeginInvoke(action)
            Catch
            End Try
        Else
            action()
        End If
    End Sub

    Private Sub EnsureAssemblyBatchUiHandles()
        Try
            If Not IsHandleCreated Then
                Dim unusedForm = Handle
            End If
            If progressAssemblyBatch IsNot Nothing AndAlso Not progressAssemblyBatch.IsHandleCreated Then
                Dim unusedProgress = progressAssemblyBatch.Handle
            End If
            If lblAssemblyBatchStatus IsNot Nothing AndAlso Not lblAssemblyBatchStatus.IsHandleCreated Then
                Dim unusedStatus = lblAssemblyBatchStatus.Handle
            End If
            If txtAssemblyBatchLog IsNot Nothing AndAlso Not txtAssemblyBatchLog.IsHandleCreated Then
                Dim unusedLog = txtAssemblyBatchLog.Handle
            End If
        Catch
        End Try
    End Sub

    ' Moved to partial class: UiShell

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

                Dim psmPaths = _selectedModelPaths.Where(Function(p) IsPsmModelPath(p)).ToList()
                If psmPaths.Count > 0 Then
                    NotifyPsmFlatPatternStatus(psmPaths, "Selección de modelo", showOkWhenSingle:=True, logAction:=AddressOf AppendLog)
                End If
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

        btnCreateEmptyDft.Enabled = False
        Dim previousCursor As Cursor = Cursor.Current
        Cursor.Current = Cursors.WaitCursor

        BeginProgressOperation(modelPaths.Count)

        SetProgress(10, "Validando rutas")
        RecalculateOutputPaths(forceOutputFolder:=False)

        SetProgress(25, "Preparando carpeta de salida")
        RecalculateDraftPreview()

        Dim logger As New AppLogger()
        AddHandler logger.MessageLogged, AddressOf HandleViewCreationLogProgress
        Dim engine As New ViewPlacementEngine(logger)

        Dim minimumVisualAreaRatio As Double = ReadMinimumVisualAreaRatio()
        Dim manualOutputFolder As String = If(_outputFolderSelectedManually, txtOutputFolder.Text.Trim(), String.Empty)
        Dim lastSuccessfulOutputPath As String = String.Empty
        Dim successCount As Integer = 0
        Dim shouldNotifyWorkDone As Boolean = True

        Try
            For index As Integer = 0 To modelPaths.Count - 1
                ThrowIfCancelableStopRequested()
                Dim modelPath As String = modelPaths(index)
                BeginProgressItem(index + 1, modelPaths.Count, modelPath)
                Dim outputFolder As String = If(Not String.IsNullOrWhiteSpace(manualOutputFolder),
                                                manualOutputFolder,
                                                OutputPathService.BuildDefaultOutputFolder(modelPath))
                Dim logStartIndex As Integer = txtConnectionLog.TextLength
                Dim options As New ViewPlacementOptions() With {
                    .ModelPath = modelPath,
                    .MainTemplateDftPath = txtTemplateDftPath.Text.Trim(),
                    .CleanTemplateDftPath = txtCleanTemplateDftPath.Text.Trim(),
                    .OutputFolder = outputFolder,
                    .CreateIsometricView = True,
                    .CreateFlatPatternView = True,
                    .CreateMissingFlatPattern = True,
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
                AppendLog("OpenSolidEdgeVisible=True")
                AppendLog("")

                SetProgress(Math.Min(95, 30 + CInt(((index + 1) / Math.Max(1.0, CDbl(modelPaths.Count))) * 60.0)), String.Format(CultureInfo.InvariantCulture, "Procesando archivo {0}/{1}", index + 1, modelPaths.Count))

                Dim capturedModelPath As String = modelPath
                Dim result As ViewPlacementResult = engine.GenerateDraftViewsOnly(options)
                ThrowIfCancelableStopRequested()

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
                        RegisterCreatedArtifactForCancelableOperation(result.OutputDftPath)
                    End If
                    If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                        ThrowIfCancelableStopRequested()
                        TryRunPostViewsPipeline(result.OutputDftPath, capturedModelPath, AddressOf AppendLog, batchMode:=True)
                        RecoverSolidEdgeAfterAutomation(AddressOf AppendLog)
                    End If
                End If
            Next

            AppendLog("============================================================")
            AppendLog(String.Format(CultureInfo.InvariantCulture, "[UI][BATCH][SUMMARY] OK={0} TOTAL={1}", successCount, modelPaths.Count))
            AppendLog(String.Format(CultureInfo.InvariantCulture, "[UI][BATCH][TIME] Total={0}", GetOperationElapsedText()))

            If successCount > 0 Then
                SetProgress(100, "Proceso por lote terminado")
            Else
                SetProgress(100, "Proceso por lote terminado con errores")
            End If
        Finally
            RemoveHandler logger.MessageLogged, AddressOf HandleViewCreationLogProgress
            btnCreateEmptyDft.Enabled = True
            Cursor.Current = previousCursor
            EndProgressOperation()
            If shouldNotifyWorkDone AndAlso Not IsCancelableStopRequested() Then
                NotifyWorkDone()
            End If
            If successCount > 0 AndAlso Not String.IsNullOrWhiteSpace(lastSuccessfulOutputPath) AndAlso Not IsCancelableStopRequested() Then
                OpenProcessedDraft(lastSuccessfulOutputPath)
            End If
            SolidEdgeUiPolicy.TryRecoverSolidEdgeFromRot(New AppLogger(AddressOf AppendLog))
        End Try
    End Sub

    ' Moved to partial class: 715-2112
    ' Moved to partial class: Dimensioning.Lab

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
        DeclarePendingCancelableOperation(useLabel, folder, logger)
        logger("[OUTPUT][SESSION] " & folder)
    End Sub

    Private Sub SyncMasterOutputFoldersToUi(folder As String)
        _updatingOutputFolder = True
        If txtLaserOutputFolder IsNot Nothing Then txtLaserOutputFolder.Text = folder
        If txtDimensionOutputFolder IsNot Nothing Then txtDimensionOutputFolder.Text = folder
        _updatingOutputFolder = False
    End Sub

    Private Function PrepareDimensionDftForSession(originalPath As String, Optional logAction As Action(Of String) = Nothing) As String
        Dim logger As Action(Of String) = If(logAction, AddressOf AppendDimensionLog)
        Try
            If String.IsNullOrWhiteSpace(originalPath) OrElse Not File.Exists(originalPath) Then
                logger("[BACKUP][WARN] Archivo no disponible: " & If(originalPath, "(vacio)"))
                Return originalPath
            End If

            FileBackupBeforeModifyService.CreateBackupBeforeModify(originalPath, logger)
            Return originalPath
        Catch ex As Exception
            logger("[BACKUP][WARN] " & ex.Message)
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
        If InvokeRequired Then
            BeginInvoke(New Action(Of String)(AddressOf HandleViewCreationLogProgress), message)
            Return
        End If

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

    ' Moved to partial class: AssemblyBatch

    ' Moved to partial class: 3875-6072
    ' Moved to partial class: UiShell

    Private Sub RecalculateOutputPaths(forceOutputFolder As Boolean)
        Dim modelPaths As List(Of String) = GetSelectedModelPaths()
        Dim modelPath As String = If(modelPaths.Count > 0, modelPaths(0), txtModelPath.Text.Trim())
        If Not IsValidSolidEdgeModelPath(modelPath) Then
            txtDraftOutputPreview.Text = String.Empty
            Return
        End If

        If forceOutputFolder OrElse Not _outputFolderSelectedManually Then
            _updatingOutputFolder = True
            Dim folder As String = OutputPathService.BuildDefaultOutputFolder(modelPath)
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
        Dim outputFolder As String = If(_outputFolderSelectedManually,
                                        txtOutputFolder.Text.Trim(),
                                        OutputPathService.BuildDefaultOutputFolder(modelPath))
        txtDraftOutputPreview.Text = OutputPathService.BuildDraftOutputPath(modelPath, outputFolder)
        SyncMetadataDftPathFromWorkspace()
    End Sub

    Private Function IsValidSolidEdgeModelPath(modelPath As String) As Boolean
        If String.IsNullOrWhiteSpace(modelPath) OrElse Not File.Exists(modelPath) Then Return False

        Dim extension As String = Path.GetExtension(modelPath).ToLowerInvariant()
        Return extension = ".par" OrElse extension = ".psm" OrElse extension = ".asm"
    End Function

    Private Sub OpenProcessedDraft(dftPath As String, Optional logAction As Action(Of String) = Nothing)
        If IsCancelableStopRequested() Then Return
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
    Private Const DimensionButtonRowHeight As Integer = 30
    Private Const DimensionButtonRowStep As Integer = 34
    Private Const DimensionButtonColumnGap As Integer = 8
    Private Const DimensionButtonMargin As Integer = 12

    ' Moved to partial class: 6367-6632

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
        ActivatePendingCancelableOperationIfAny()
        _progressTotalItems = Math.Max(0, totalItems)
        _progressCurrentItemIndex = 0
        _progressCurrentItemName = String.Empty
        _progressOperationStopwatch = Stopwatch.StartNew()
        _progressItemStopwatch = Nothing
        _progressUiTimer.Start()
        RefreshProgressStatus()
    End Sub

    Private Sub BeginProgressItem(currentItemIndex As Integer, totalItems As Integer, modelPath As String, Optional logStart As Boolean = True)
        ThrowIfCancelableStopRequested()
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
        CompleteCancelableOperationIfActive()
    End Sub

    Private Sub NotifyWorkDone()
        If IsCancelableStopRequested() Then Return
        If IsDisposed Then Return

        Try
            If InvokeRequired Then
                Invoke(New Action(AddressOf NotifyWorkDone))
                Return
            End If

            SolidEdgeUiPolicy.TryRestoreHostForeground(Me)

            Dim previousTopMost As Boolean = TopMost
            TopMost = True
            Try
                MessageBox.Show(Me,
                                "¡Work Done!",
                                "Planos Automáticos Conrad",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information)
            Finally
                TopMost = previousTopMost
            End Try
        Catch
        End Try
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

    ' Moved to partial class: ProjectData

    ' Moved to partial class: LaserCut
    ' Moved to partial class: Configuration / Espira / WorkContext
End Class
