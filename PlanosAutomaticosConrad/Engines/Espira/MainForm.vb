Option Strict On

Imports System.Diagnostics
Imports System.Drawing
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Windows.Forms
Imports PlanosAutomaticosConrad.EspiraConrad_Automatizacion.Services
Imports SolidEdgeConstants
Imports SolidEdgeDraft
Imports SolidEdgeFramework
Imports SolidEdgePart

Namespace EspiraConrad_Automatizacion
    Partial Public Class MainForm
        Private Const EspiraPartTemplatePath As String = "C:\Program Files\Siemens\Solid Edge 2026\Template\Conrad\ESPIRA\Espira.par"
        Private Const EspiraDraftTemplatePath As String = "C:\Program Files\Siemens\Solid Edge 2026\Template\Conrad\ESPIRA\Espira.dft"
        Private Const DxfCleanTemplatePath As String = "C:\Program Files\Siemens\Solid Edge 2026\Template\Conrad\DXF_LIMPIO.dft"
        Private Const ProcessHelpPdfPath As String = "C:\Users\eduso\Downloads\PROCESO DE CREACIÓN DE PLANO DE FABRICACIÓN DE ESPIRA PARA TALLER  CONRAD.pdf"
        Private Const MkEUnavailableHResult As Integer = -2147221021

        Private ReadOnly _log As LogService
        Private ReadOnly _solidEdgeBootstrapService As SolidEdgeBootstrapService
        Private ReadOnly _variableService As VariableService
        Private ReadOnly _espiraModelService As EspiraModelService
        Private ReadOnly _espiraCorteService As EspiraCorteService
        Private ReadOnly _draftLinkService As DraftLinkService
        Private ReadOnly _developmentMeasurementService As DevelopmentMeasurementService
        Private _solidEdgeApplication As SolidEdgeFramework.Application

        Public Sub New()
            InitializeComponent()
            Icon = UiAssets.TryLoadApplicationIcon()
            InstallLogoHeader()

            _log = New LogService()
            _solidEdgeBootstrapService = New SolidEdgeBootstrapService(_log)
            _variableService = New VariableService()
            _espiraModelService = New EspiraModelService(_log, _variableService)
            _espiraCorteService = New EspiraCorteService(_log, _variableService)
            _draftLinkService = New DraftLinkService(_log)
            _developmentMeasurementService = New DevelopmentMeasurementService(_log)

            AddHandler _log.MessageWritten, AddressOf OnLogMessageWritten
        End Sub

        Private Sub InstallLogoHeader()
            Const headerHeight As Integer = 132

            For Each control As Control In Controls.Cast(Of Control)().ToArray()
                control.Top += headerHeight
            Next

            ClientSize = New Size(ClientSize.Width, ClientSize.Height + headerHeight)
            MinimumSize = New Size(MinimumSize.Width, MinimumSize.Height + headerHeight)

            Dim headerPanel As New Panel() With {
                .Dock = DockStyle.Top,
                .Height = headerHeight,
                .BackColor = Color.White,
                .Tag = "espira-header"
            }

            Dim logoBox As New PictureBox() With {
                .Location = New Point(24, 18),
                .Size = New Size(260, 88),
                .SizeMode = PictureBoxSizeMode.Zoom,
                .BackColor = Color.White,
                .Image = UiAssets.TryLoadCompanyLogo(),
                .Tag = "keep-light-preview"
            }
            headerPanel.Controls.Add(logoBox)

            Dim descriptionLabel As New Label() With {
                .AutoSize = False,
                .Location = New Point(300, 12),
                .Size = New Size(320, 110),
                .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
                .Text = "Programa para la generación" & System.Environment.NewLine &
                        "automática del plano de la espira" & System.Environment.NewLine &
                        "de prueba para un sinfín, generando" & System.Environment.NewLine &
                        "los siguientes documentos:" & System.Environment.NewLine &
                        "Plano DFT, Plano PDF, DXF de Corte" & System.Environment.NewLine &
                        "y los dos archivos PAR.",
                .Font = New Font("Segoe UI", 9.0F, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 96, 150),
                .TextAlign = ContentAlignment.MiddleLeft,
                .Tag = "accent"
            }
            headerPanel.Controls.Add(descriptionLabel)

            Dim infoButton As New Button() With {
                .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
                .Location = New Point(582, 16),
                .Size = New Size(32, 32),
                .Text = "i",
                .Font = New Font("Segoe UI", 12.0F, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 96, 150),
                .UseVisualStyleBackColor = True
            }
            AddHandler infoButton.Click, AddressOf btnAbrirProcesoPdf_Click
            headerPanel.Controls.Add(infoButton)

            Controls.Add(headerPanel)
            headerPanel.BringToFront()
        End Sub

        Private Sub btnAbrirProcesoPdf_Click(sender As Object, e As EventArgs)
            If Not File.Exists(ProcessHelpPdfPath) Then
                MessageBox.Show(Me,
                                "No se encuentra el documento de consulta:" &
                                System.Environment.NewLine &
                                ProcessHelpPdfPath,
                                "Documento de consulta",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
                Return
            End If

            Try
                Process.Start(New ProcessStartInfo(ProcessHelpPdfPath) With {
                    .UseShellExecute = True
                })
            Catch ex As Exception
                MessageBox.Show(Me,
                                "No se ha podido abrir el documento: " & ex.Message,
                                "Documento de consulta",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error)
            End Try
        End Sub

        Private Sub MainForm_Load(sender As Object, e As EventArgs) Handles MyBase.Load
            _log.Write("Aplicacion iniciada", "BOOT", "START")
            SetDefaultOutputFolder()
            UpdateManualMeasurementControls()
        End Sub

        Private Sub chkUsarMedidasManualesCorte_CheckedChanged(sender As Object, e As EventArgs) Handles chkUsarMedidasManualesCorte.CheckedChanged
            UpdateManualMeasurementControls()
        End Sub

        Private Sub btnSeleccionarCarpeta_Click(sender As Object, e As EventArgs) Handles btnSeleccionarCarpeta.Click
            Using dialog As New FolderBrowserDialog()
                dialog.Description = "Selecciona la carpeta de salida"
                dialog.ShowNewFolderButton = True

                If Directory.Exists(txtOutputFolder.Text) Then
                    dialog.SelectedPath = txtOutputFolder.Text
                End If

                If dialog.ShowDialog(Me) = DialogResult.OK Then
                    txtOutputFolder.Text = dialog.SelectedPath
                    _log.Write("OutputFolder=" & dialog.SelectedPath, "BOOT", "OUTPUT_FOLDER", "OK")
                End If
            End Using
        End Sub

        Private Sub btnCargarDatosPrueba_Click(sender As Object, e As EventArgs) Handles btnCargarDatosPrueba.Click
            CargarDatosPrueba()
        End Sub

        Private Sub btnProbarSolidEdge_Click(sender As Object, e As EventArgs) Handles btnProbarSolidEdge.Click
            Try
                _solidEdgeApplication = _solidEdgeBootstrapService.ConnectToRunningSolidEdge()
                _log.Write("Prueba finalizada: Solid Edge activo y en primer plano", "SE", "TEST", "OK")

                MessageBox.Show(Me,
                                "Solid Edge conectado correctamente.",
                                "Solid Edge",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information)
            Catch ex As COMException
                MessageBox.Show(Me,
                                "Error COM al conectar con Solid Edge: " & ex.Message,
                                "Solid Edge",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error)
            Catch ex As Exception
                MessageBox.Show(Me,
                                "No se ha podido probar Solid Edge: " & ex.Message,
                                "Solid Edge",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error)
            End Try
        End Sub

        Private Sub btnGenerar_Click(sender As Object, e As EventArgs) Handles btnGenerar.Click
            SetGenerationUiBusy(True)
            ResetGenerationProgress("Leyendo datos de entrada...")
            _log.Write("Generación espira con medición previa de corte", "FASE", "START")

            Dim solidEdgePreviousState As SolidEdgeBootstrapService.SolidEdgeWindowState = Nothing
            Dim solidEdgePreviewForm As SolidEdgePreviewForm = Nothing
            Dim solidEdgeRestored As Boolean = False

            Try
                Dim input As EspiraCalculationInput = Nothing

                If Not TryReadCalculationInput(input) Then
                    SetGenerationProgress(0, "Datos pendientes de corregir.")
                    Return
                End If

                SetGenerationProgress(5, "Validando datos de entrada...")
                LogInput(input)
                _log.Write("Datos de entrada correctos", "VALIDATION", "OK")

                SetGenerationProgress(10, "Calculando geometría de la espira...")
                Dim result As EspiraCalculationResult = EspiraCalculator.Calculate(input)
                LogCalculationResult(result)
                LogCorteCalculation(input, result)
                _log.Write("Geometría calculada", "CALC", "OK")

                Dim manualMeasurement As ManualCorteMeasurement = Nothing

                If Not TryReadManualCorteMeasurement(result, manualMeasurement) Then
                    SetGenerationProgress(0, "Medición manual pendiente de corregir.")
                    Return
                End If

                Dim parOutputPath As String = BuildEspiraParPath(input)
                Dim corteParOutputPath As String = BuildEspiraCorteParPath(input)
                Dim dftOutputPath As String = BuildEspiraDftPath(input)
                Dim pdfOutputPath As String = BuildEspiraPdfPath(input)
                Dim dxfOutputPath As String = BuildEspiraCorteDxfPath(input)
                Dim tempDxfDftPath As String = BuildTempDxfDftPath(input)

                If Not ConfirmOverwriteFiles(New String() {parOutputPath, dftOutputPath, pdfOutputPath, dxfOutputPath, tempDxfDftPath}) Then
                    _log.Write("Operacion cancelada por el usuario", "SAVEAS", "CANCEL")
                    SetGenerationProgress(0, "Operación cancelada.")
                    Return
                End If

                Dim showSolidEdgeMiniWindow As Boolean = chkMostrarSolidEdgeMini.Checked
                SetGenerationProgress(15,
                                      If(showSolidEdgeMiniWindow,
                                         "Conectando con Solid Edge para mini ventana...",
                                         "Conectando con Solid Edge en segundo plano..."))
                _solidEdgeApplication = GetSolidEdgeForGeneration(showSolidEdgeMiniWindow)

                If _solidEdgeApplication Is Nothing Then
                    SetGenerationProgress(0, "Apertura de Solid Edge cancelada.")
                    Return
                End If

                If showSolidEdgeMiniWindow Then
                    solidEdgePreviousState = _solidEdgeBootstrapService.CaptureWindowState(_solidEdgeApplication)
                    solidEdgePreviewForm = ShowSolidEdgePreviewForm()
                    _solidEdgeBootstrapService.ShowApplicationInMiniWindow(_solidEdgeApplication,
                                                                          solidEdgePreviewForm.GetPreviewBounds())
                End If

                SetGenerationProgress(24, "Generando PAR principal...")
                _espiraModelService.CreateEspiraParFromTemplate(_solidEdgeApplication,
                                                                EspiraPartTemplatePath,
                                                                parOutputPath,
                                                                input)

                SetGenerationProgress(36, "Creando DFT de medición...")
                Dim draftDocument As SolidEdgeDraft.DraftDocument =
                    _draftLinkService.CreateDraftFromTemplate(_solidEdgeApplication, EspiraDraftTemplatePath, dftOutputPath)

                SetGenerationProgress(44, "Preparando DFT para medición...")
                _draftLinkService.LinkDraftForMeasurement(draftDocument,
                                                          parOutputPath,
                                                          _solidEdgeApplication)

                SetGenerationProgress(55, "Midiendo desarrollo de la espira...")
                Dim measurementResult As DevelopmentMeasurementResult =
                    _developmentMeasurementService.MeasureDevelopmentView(draftDocument,
                                                                         parOutputPath,
                                                                         input,
                                                                         result,
                                                                         manualMeasurement,
                                                                         _solidEdgeApplication)

                If Not ConfirmOverwriteFiles(New String() {corteParOutputPath}) Then
                    _log.Write("Operacion cancelada por el usuario", "SAVEAS", "CANCEL")
                    SetGenerationProgress(0, "Operación cancelada.")
                    Return
                End If

                SetGenerationProgress(66, "Generando PAR de corte...")
                Dim generatedCorteParPath As String =
                    _espiraCorteService.GenerateCorteParFromTemplate(_solidEdgeApplication,
                                                                     input,
                                                                     result,
                                                                     measurementResult.Data)

                SetGenerationProgress(78, "Creando DFT final limpio...")
                Dim finalDraftDocument As SolidEdgeDraft.DraftDocument =
                    _draftLinkService.CreateCleanFinalDraftFromTemplate(_solidEdgeApplication,
                                                                       EspiraDraftTemplatePath,
                                                                       dftOutputPath,
                                                                       draftDocument,
                                                                       parOutputPath,
                                                                       generatedCorteParPath)

                SetGenerationProgress(86, "Exportando PDF del plano final...")
                _draftLinkService.ExportPdf(finalDraftDocument,
                                            pdfOutputPath,
                                            _solidEdgeApplication)

                SetGenerationProgress(93, "Exportando DXF de corte 1:1...")
                _draftLinkService.ExportCorteDxf1To1(_solidEdgeApplication,
                                                     DxfCleanTemplatePath,
                                                     tempDxfDftPath,
                                                     generatedCorteParPath,
                                                     dxfOutputPath)

                SetGenerationProgress(98, "Verificando archivos generados...")
                _draftLinkService.VerifyFinalPackage(finalDraftDocument,
                                                     parOutputPath,
                                                     generatedCorteParPath,
                                                     dftOutputPath,
                                                     pdfOutputPath,
                                                     dxfOutputPath,
                                                     True)

                SetGenerationProgress(100, "Proceso finalizado correctamente.")
                _log.Write("PAR principal, PAR corte, DFT ajustado, PDF y DXF 1:1 generados correctamente", "FASE", "OK")
                RestoreSolidEdgeAfterGeneration(solidEdgePreviousState, solidEdgePreviewForm, solidEdgeRestored)
                ShowGenerationFinished(New String() {
                                       parOutputPath,
                                       generatedCorteParPath,
                                       dftOutputPath,
                                       pdfOutputPath,
                                       dxfOutputPath})
            Catch ex As COMException
                SetGenerationError("Error COM durante la generación.")
                RestoreSolidEdgeAfterGeneration(solidEdgePreviousState, solidEdgePreviewForm, solidEdgeRestored)
                MessageBox.Show(Me,
                                "Error COM al generar archivos Solid Edge: " & ex.Message,
                                "Solid Edge",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error)
            Catch ex As InvalidOperationException When ex.Message.StartsWith("Se han generado los PAR", StringComparison.OrdinalIgnoreCase)
                SetGenerationError("Proceso detenido tras generar los PAR.")
                RestoreSolidEdgeAfterGeneration(solidEdgePreviousState, solidEdgePreviewForm, solidEdgeRestored)
                MessageBox.Show(Me,
                                ex.Message,
                                "Generar archivos",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
            Catch ex As Exception
                SetGenerationError("Error durante la generación.")
                RestoreSolidEdgeAfterGeneration(solidEdgePreviousState, solidEdgePreviewForm, solidEdgeRestored)
                MessageBox.Show(Me,
                                "No se han podido generar los archivos: " & ex.Message,
                                "Generar archivos",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error)
            Finally
                RestoreSolidEdgeAfterGeneration(solidEdgePreviousState, solidEdgePreviewForm, solidEdgeRestored)
                SetGenerationUiBusy(False)
            End Try
        End Sub

        Private Function GetSolidEdgeForGeneration(showSolidEdgeMiniWindow As Boolean) As SolidEdgeFramework.Application
            Try
                Return _solidEdgeBootstrapService.ConnectToRunningSolidEdge(Not showSolidEdgeMiniWindow)
            Catch ex As COMException When ex.ErrorCode = MkEUnavailableHResult
                _log.Write("Solid Edge no esta abierto o no esta disponible en COM", "SE", "CONNECT", "NOT_RUNNING")

                Dim response As DialogResult =
                    MessageBox.Show(Me,
                                    "Solid Edge no esta abierto o no esta disponible." & System.Environment.NewLine &
                                    "Quieres abrir Solid Edge ahora?",
                                    "Solid Edge",
                                    MessageBoxButtons.YesNo,
                                    MessageBoxIcon.Question)

                If response <> DialogResult.Yes Then
                    _log.Write("Apertura de Solid Edge cancelada por el usuario", "SE", "OPEN", "CANCEL")
                    Return Nothing
                End If

                Return _solidEdgeBootstrapService.StartSolidEdge(Not showSolidEdgeMiniWindow)
            End Try
        End Function

        Private Function ShowSolidEdgePreviewForm() As SolidEdgePreviewForm
            Dim previewForm As New SolidEdgePreviewForm()
            previewForm.Icon = UiAssets.TryLoadApplicationIcon()
            previewForm.PositionNear(Me)
            previewForm.Show(Me)
            previewForm.Refresh()
            System.Windows.Forms.Application.DoEvents()
            Return previewForm
        End Function

        Private Sub RestoreSolidEdgeAfterGeneration(previousState As SolidEdgeBootstrapService.SolidEdgeWindowState,
                                                    ByRef previewForm As SolidEdgePreviewForm,
                                                    ByRef restored As Boolean)
            If restored Then
                Return
            End If

            _solidEdgeBootstrapService.RestoreApplicationVisible(_solidEdgeApplication, previousState)
            restored = True

            If previewForm Is Nothing Then
                Return
            End If

            previewForm.Close()
            previewForm.Dispose()
            previewForm = Nothing
        End Sub

        Private Sub ResetGenerationProgress(statusText As String)
            progressGeneracion.Minimum = 0
            progressGeneracion.Maximum = 100
            SetGenerationProgress(0, statusText)
        End Sub

        Private Sub SetGenerationProgress(progress As Integer, statusText As String)
            Dim safeProgress As Integer =
                Math.Max(progressGeneracion.Minimum, Math.Min(progressGeneracion.Maximum, progress))

            If progressGeneracion.Value <> safeProgress Then
                progressGeneracion.Value = safeProgress
            End If

            lblProgressStatus.Text = statusText
            RefreshGenerationProgressUi()
        End Sub

        Private Sub SetGenerationError(statusText As String)
            lblProgressStatus.Text = statusText
            RefreshGenerationProgressUi()
        End Sub

        Private Sub RefreshGenerationProgressUi()
            lblProgressStatus.Refresh()
            progressGeneracion.Refresh()
            System.Windows.Forms.Application.DoEvents()
        End Sub

        Private Sub SetGenerationUiBusy(isBusy As Boolean)
            btnGenerar.Enabled = Not isBusy
            btnSeleccionarCarpeta.Enabled = Not isBusy
            chkMostrarSolidEdgeMini.Enabled = Not isBusy
            UseWaitCursor = isBusy
            Cursor = If(isBusy, Cursors.WaitCursor, Cursors.Default)
        End Sub

        Private Sub ShowGenerationFinished(generatedFilePaths As IEnumerable(Of String))
            Dim outputFolder As String = ResolveGeneratedFilesFolder(generatedFilePaths)

            MessageBox.Show(Me,
                            "Proceso finalizado correctamente." & System.Environment.NewLine &
                            "Se abrirá la carpeta donde se han guardado todos los archivos:" &
                            System.Environment.NewLine &
                            outputFolder,
                            "Generación completada",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information)

            OpenOutputFolder(outputFolder)
        End Sub

        Private Function ResolveGeneratedFilesFolder(generatedFilePaths As IEnumerable(Of String)) As String
            If generatedFilePaths Is Nothing Then
                Return txtOutputFolder.Text.Trim()
            End If

            Dim outputFolders As List(Of String) =
                generatedFilePaths.
                    Where(Function(path) Not String.IsNullOrWhiteSpace(path)).
                    Select(Function(filePath) IO.Path.GetDirectoryName(filePath)).
                    Where(Function(folder) Not String.IsNullOrWhiteSpace(folder)).
                    Distinct(StringComparer.OrdinalIgnoreCase).
                    ToList()

            If outputFolders.Count = 1 Then
                _log.Write("OutputFolder=" & outputFolders(0), "OUTPUT", "GENERATED_FILES_FOLDER", "OK")
                Return outputFolders(0)
            End If

            If outputFolders.Count > 1 Then
                _log.Write("Folders=" & String.Join(" | ", outputFolders), "OUTPUT", "GENERATED_FILES_FOLDER", "MULTIPLE")
            End If

            Return txtOutputFolder.Text.Trim()
        End Function

        Private Sub OpenOutputFolder(outputFolder As String)
            If Not Directory.Exists(outputFolder) Then
                _log.Write("OutputFolder=" & outputFolder, "OUTPUT", "OPEN_FOLDER", "MISSING")
                Return
            End If

            Try
                Process.Start(New ProcessStartInfo(outputFolder) With {
                    .UseShellExecute = True
                })
                _log.Write("OutputFolder=" & outputFolder, "OUTPUT", "OPEN_FOLDER", "OK")
            Catch ex As Exception
                _log.WriteError("OUTPUT", "OPEN_FOLDER", ex)
                MessageBox.Show(Me,
                                "Los archivos se han generado, pero no se ha podido abrir la carpeta: " & ex.Message,
                                "Abrir carpeta",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
            End Try
        End Sub

        Private Sub CargarDatosPrueba()
            Dim userProfile As String = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile)
            Dim downloadsFolder As String = IO.Path.Combine(userProfile, "Downloads")

            txtPedido.Text = "9216"
            txtDiametroExterior.Text = "1180"
            txtDiametroInterior.Text = "168.3"
            txtPaso.Text = "600"
            txtEspesor.Text = "10"
            txtOutputFolder.Text = downloadsFolder
            chkUsarMedidasManualesCorte.Checked = False
            txtManualDiametroInterior.Text = String.Empty
            txtManualAnguloApertura.Text = String.Empty
            UpdateManualMeasurementControls()

            _log.Write("Datos de prueba cargados", "TEST", "AUTO_FILL")
        End Sub

        Private Sub SetDefaultOutputFolder()
            If Not String.IsNullOrWhiteSpace(txtOutputFolder.Text) Then
                Return
            End If

            Dim userProfile As String = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile)
            Dim downloadsFolder As String = IO.Path.Combine(userProfile, "Downloads")

            If Directory.Exists(downloadsFolder) Then
                txtOutputFolder.Text = downloadsFolder
            End If
        End Sub

        Private Sub UpdateManualMeasurementControls()
            Dim enabled As Boolean = chkUsarMedidasManualesCorte.Checked
            lblManualDiametroInterior.Enabled = enabled
            txtManualDiametroInterior.Enabled = enabled
            lblManualAnguloApertura.Enabled = enabled
            txtManualAnguloApertura.Enabled = enabled
        End Sub

        Private Function TryReadCalculationInput(ByRef input As EspiraCalculationInput) As Boolean
            Dim pedido As String = txtPedido.Text.Trim()
            Dim diametroExterior As Double
            Dim diametroInterior As Double
            Dim paso As Double
            Dim espesor As Double

            If pedido.Length = 0 Then
                Return FailValidation("El pedido es obligatorio.", txtPedido)
            End If

            If Not TryReadPositiveDouble(txtDiametroExterior, "diametro exterior", diametroExterior) Then
                Return False
            End If

            If Not TryReadPositiveDouble(txtDiametroInterior, "diametro interior", diametroInterior) Then
                Return False
            End If

            If diametroExterior <= diametroInterior Then
                Return FailValidation("El diametro exterior debe ser mayor que el diametro interior.", txtDiametroExterior)
            End If

            If Not TryReadPositiveDouble(txtPaso, "paso", paso) Then
                Return False
            End If

            If Not TryReadPositiveDouble(txtEspesor, "espesor", espesor) Then
                Return False
            End If

            If Not Directory.Exists(txtOutputFolder.Text) Then
                Return FailValidation("La carpeta de salida debe existir.", txtOutputFolder)
            End If

            input = New EspiraCalculationInput() With {
                .NumeroPedido = pedido,
                .DiametroExteriorMm = diametroExterior,
                .DiametroInteriorMm = diametroInterior,
                .PasoMm = paso,
                .EspesorChapaMm = espesor,
                .CarpetaSalida = txtOutputFolder.Text.Trim()
            }

            Dim validationErrors As IList(Of String) = EspiraCalculator.ValidateInput(input)

            If validationErrors.Count > 0 Then
                Return FailValidation(validationErrors(0), txtPedido)
            End If

            Return True
        End Function

        Private Function TryReadManualCorteMeasurement(result As EspiraCalculationResult,
                                                       ByRef manualMeasurement As ManualCorteMeasurement) As Boolean
            manualMeasurement = New ManualCorteMeasurement() With {
                .Enabled = chkUsarMedidasManualesCorte.Checked
            }

            If Not manualMeasurement.Enabled Then
                Return True
            End If

            Dim innerHoleDiameterMm As Double
            Dim openingAngleTotalDeg As Double

            If Not TryReadPositiveDouble(txtManualDiametroInterior,
                                         "diámetro interior medido",
                                         innerHoleDiameterMm) Then
                Return False
            End If

            If Not TryReadPositiveDouble(txtManualAnguloApertura,
                                         "ángulo de apertura medido",
                                         openingAngleTotalDeg) Then
                Return False
            End If

            If innerHoleDiameterMm > result.DiametroInteriorDesarrolladoMm * 1.2R Then
                Return FailValidation("El diámetro interior medido no es coherente con el diámetro desarrollado calculado.",
                                      txtManualDiametroInterior)
            End If

            If openingAngleTotalDeg < 3.0R OrElse openingAngleTotalDeg > 60.0R Then
                Return FailValidation("El ángulo de apertura medido debe estar entre 3 y 60 grados.",
                                      txtManualAnguloApertura)
            End If

            manualMeasurement.InnerHoleDiameterMm = innerHoleDiameterMm
            manualMeasurement.OpeningAngleTotalDeg = openingAngleTotalDeg
            Return True
        End Function

        Private Function TryReadPositiveDouble(textBox As TextBox, fieldName As String, ByRef value As Double) As Boolean
            If Not TryParseFlexibleDouble(textBox.Text, value) Then
                Return FailValidation("El campo " & fieldName & " debe ser numerico.", textBox)
            End If

            If value <= 0 Then
                Return FailValidation("El campo " & fieldName & " debe ser mayor que cero.", textBox)
            End If

            Return True
        End Function

        Private Shared Function TryParseFlexibleDouble(text As String, ByRef value As Double) As Boolean
            Dim trimmed As String = If(text, String.Empty).Trim()

            If Double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, value) Then
                Return True
            End If

            If Double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, value) Then
                Return True
            End If

            Dim normalized As String = trimmed.Replace(","c, "."c)
            Return Double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, value)
        End Function

        Private Function FailValidation(message As String, control As Control) As Boolean
            _log.Write(message, "VALIDATION", "ERROR")
            MessageBox.Show(Me, message, "Validacion", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            control.Focus()
            Return False
        End Function

        Private Sub LogInput(input As EspiraCalculationInput)
            _log.Write("Pedido=" & input.NumeroPedido, "INPUT")
            _log.Write("DiametroExteriorMm=" & FormatNumberForLog(input.DiametroExteriorMm), "INPUT")
            _log.Write("DiametroInteriorMm=" & FormatNumberForLog(input.DiametroInteriorMm), "INPUT")
            _log.Write("PasoMm=" & FormatNumberForLog(input.PasoMm), "INPUT")
            _log.Write("EspesorChapaMm=" & FormatNumberForLog(input.EspesorChapaMm), "INPUT")
            _log.Write("CarpetaSalida=" & input.CarpetaSalida, "INPUT")
        End Sub

        Private Sub LogCalculationResult(result As EspiraCalculationResult)
            _log.Write("RadioExteriorMm=" & FormatNumberForLog(result.RadioExteriorMm), "CALC")
            _log.Write("RadioInteriorMm=" & FormatNumberForLog(result.RadioInteriorMm), "CALC")
            _log.Write("AnchoRadialMm=" & FormatNumberForLog(result.AnchoRadialMm), "CALC")
            _log.Write("LongitudHelicoidalExteriorMm=" & FormatNumberForLog(result.LongitudHelicoidalExteriorMm), "CALC")
            _log.Write("LongitudHelicoidalInteriorMm=" & FormatNumberForLog(result.LongitudHelicoidalInteriorMm), "CALC")
            _log.Write("AnguloDesarrolloRad=" & FormatNumberForLog(result.AnguloDesarrolloRad), "CALC")
            _log.Write("AnguloDesarrolloDeg=" & FormatNumberForLog(result.AnguloDesarrolloDeg), "CALC")
            _log.Write("AnguloAperturaTotalDeg=" & FormatNumberForLog(result.AnguloAperturaTotalDeg), "CALC")
            _log.Write("AnguloAperturaMediaDeg=" & FormatNumberForLog(result.AnguloAperturaMediaDeg), "CALC")
            _log.Write("AnguloAperturaMediaRad=" & FormatNumberForLog(result.AnguloAperturaMediaRad), "CALC")
            _log.Write("RadioExteriorDesarrolladoMm=" & FormatNumberForLog(result.RadioExteriorDesarrolladoMm), "CALC")
            _log.Write("RadioInteriorDesarrolladoMm=" & FormatNumberForLog(result.RadioInteriorDesarrolladoMm), "CALC")
            _log.Write("DiametroExteriorDesarrolladoMm=" & FormatNumberForLog(result.DiametroExteriorDesarrolladoMm), "CALC")
            _log.Write("DiametroInteriorDesarrolladoMm=" & FormatNumberForLog(result.DiametroInteriorDesarrolladoMm), "CALC")
        End Sub

        Private Sub LogCorteCalculation(input As EspiraCalculationInput,
                                        result As EspiraCalculationResult)
            _log.Write("AnchoRadialMm=" & FormatNumberForLog(result.AnchoRadialMm), "CALC", "CORTE")
            _log.Write("EspesorChapaMm=" & FormatNumberForLog(input.EspesorChapaMm), "CALC", "CORTE")
            _log.Write("DiametroInterior y abertura definitivos se medirán en el DFT", "CALC", "CORTE")
        End Sub

        Private Shared Function BuildEspiraParPath(input As EspiraCalculationInput) As String
            Dim safePedido As String = SanitizeFileName(input.NumeroPedido)
            Return IO.Path.Combine(input.CarpetaSalida, safePedido & "_espira.par")
        End Function

        Private Shared Function BuildEspiraCorteParPath(input As EspiraCalculationInput) As String
            Dim safePedido As String = SanitizeFileName(input.NumeroPedido)
            Return IO.Path.Combine(input.CarpetaSalida, safePedido & "_espira_corte.par")
        End Function

        Private Shared Function BuildEspiraDftPath(input As EspiraCalculationInput) As String
            Dim safePedido As String = SanitizeFileName(input.NumeroPedido)
            Return IO.Path.Combine(input.CarpetaSalida, safePedido & "_espira_dibujo.dft")
        End Function

        Private Shared Function BuildEspiraPdfPath(input As EspiraCalculationInput) As String
            Dim safePedido As String = SanitizeFileName(input.NumeroPedido)
            Return IO.Path.Combine(input.CarpetaSalida, safePedido & "_espira_dibujo.pdf")
        End Function

        Private Shared Function BuildEspiraCorteDxfPath(input As EspiraCalculationInput) As String
            Dim safePedido As String = SanitizeFileName(input.NumeroPedido)
            Return IO.Path.Combine(input.CarpetaSalida, safePedido & "_espira_corte.dxf")
        End Function

        Private Shared Function BuildTempDxfDftPath(input As EspiraCalculationInput) As String
            Dim safePedido As String = SanitizeFileName(input.NumeroPedido)
            Return IO.Path.Combine(input.CarpetaSalida, safePedido & "_espira_corte_dxf_temp.dft")
        End Function

        Private Shared Function SanitizeFileName(value As String) As String
            Dim invalidChars As Char() = IO.Path.GetInvalidFileNameChars()
            Dim result As String = value.Trim()

            For Each invalidChar As Char In invalidChars
                result = result.Replace(invalidChar, "_"c)
            Next

            If result.Length = 0 Then
                Return "sin_pedido"
            End If

            Return result
        End Function

        Private Function ConfirmOverwriteFiles(paths As IEnumerable(Of String)) As Boolean
            Dim existingFiles As New List(Of String)()

            For Each path As String In paths
                If File.Exists(path) Then
                    existingFiles.Add(path)
                End If
            Next

            If existingFiles.Count = 0 Then
                Return True
            End If

            Dim response As DialogResult =
                MessageBox.Show(Me,
                                "Ya existen estos archivos:" & System.Environment.NewLine &
                                String.Join(System.Environment.NewLine, existingFiles.ToArray()) &
                                System.Environment.NewLine &
                                "Quieres sobrescribirlos?",
                                "Sobrescribir archivos",
                                MessageBoxButtons.YesNo,
                                MessageBoxIcon.Warning)

            If response <> DialogResult.Yes Then
                Return False
            End If

            Dim lockedFiles As New List(Of String)()

            For Each path As String In existingFiles
                If Not TryDeleteExistingFile(path) Then
                    lockedFiles.Add(path)
                End If
            Next

            If lockedFiles.Count = 0 Then
                Return True
            End If

            MessageBox.Show(Me,
                            "No se pueden sobrescribir estos archivos porque estan abiertos o bloqueados:" &
                            System.Environment.NewLine &
                            String.Join(System.Environment.NewLine, lockedFiles.ToArray()) &
                            System.Environment.NewLine &
                            "Cierra esos archivos en Solid Edge o usa otro numero de pedido/carpeta.",
                            "Archivos bloqueados",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning)

            Return False
        End Function

        Private Function TryDeleteExistingFile(path As String) As Boolean
            Try
                File.Delete(path)
                _log.Write("Path=" & path, "SAVEAS", "DELETE_EXISTING", "OK")
                Return True
            Catch ex As IOException
                _log.Write("Path=" & path & " Mensaje=" & ex.Message,
                           "SAVEAS", "DELETE_EXISTING", "LOCKED")
                Return False
            Catch ex As UnauthorizedAccessException
                _log.Write("Path=" & path & " Mensaje=" & ex.Message,
                           "SAVEAS", "DELETE_EXISTING", "DENIED")
                Return False
            End Try
        End Function

        Private Shared Function FormatNumberForLog(value As Double) As String
            Return value.ToString("0.##", CultureInfo.InvariantCulture)
        End Function

        Private Sub OnLogMessageWritten(sender As Object, e As LogMessageEventArgs)
            If rtbLog.InvokeRequired Then
                rtbLog.BeginInvoke(New EventHandler(Of LogMessageEventArgs)(AddressOf OnLogMessageWritten), sender, e)
                Return
            End If

            rtbLog.AppendText(e.Message & System.Environment.NewLine)
            rtbLog.SelectionStart = rtbLog.TextLength
            rtbLog.ScrollToCaret()
        End Sub
    End Class
End Namespace
