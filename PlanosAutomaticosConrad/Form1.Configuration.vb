Imports System.IO
Imports System.Globalization
Imports System.Threading
Imports System.Threading.Tasks
Public Partial Class Form1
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

    Private Sub InitializeConfigurationAnalyzeDftDimensionsButton()
        If btnAnalyzeDftDimensions IsNot Nothing Then Return

        btnAnalyzeDftDimensions = New Button() With {
            .Text = "analisis del dft y sus dimensions",
            .Left = 12,
            .Top = 330,
            .Width = Math.Max(200, tabConfiguration.ClientSize.Width - 24),
            .Height = 30,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }
        tabConfiguration.Controls.Add(btnAnalyzeDftDimensions)
        AddHandler btnAnalyzeDftDimensions.Click, AddressOf btnAnalyzeDftDimensions_Click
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
        ActivatePendingCancelableOperationIfAny()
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
        Catch ex As OperationCanceledException
            AppendLog("[DFT][AUDIT][UI][STOP] " & ex.Message)
            SetConfigurationProgress(100, "Análisis DFT detenido por el usuario")
        Catch ex As Exception
            If IsCancelableStopRequested() Then
                AppendLog("[DFT][AUDIT][UI][STOP] " & ex.Message)
                SetConfigurationProgress(100, "Análisis DFT detenido por el usuario")
            Else
                AppendLog("[DFT][AUDIT][UI][FAIL] " & ex.Message)
                SetConfigurationProgress(100, "Error al analizar DFT")
            End If
        Finally
            btnAnalyzeDft.Enabled = True
            CompleteCancelableOperationIfActive()
        End Try
    End Sub

    ' Moved to partial class: Dimensioning.Lab

    ' Moved to partial class: Dimensioning.Lab

    ' Moved to partial class: Dimensioning.Lab

    ' Moved to partial class: Dimensioning.Lab

    Private Sub SetConfigurationProgress(value As Integer, status As String)
        If progressConfiguration IsNot Nothing Then progressConfiguration.Value = Math.Max(0, Math.Min(100, value))
        If lblConfigurationProgressStatus IsNot Nothing Then lblConfigurationProgressStatus.Text = status
    End Sub

    Private Sub InitializeConfigurationExtensions()
        InitializeConfigurationAnalyzeDftButton()
        InitializeConfigurationAnalyzeDftDimensionsButton()
        InitializeConfigurationThemeControls()
        If txtConfigAssemblyKeywords IsNot Nothing Then Return

        Dim group As New GroupBox() With {
            .Text = "Palabras tabu para conjuntos / subconjuntos",
            .Left = 12,
            .Top = 370,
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
