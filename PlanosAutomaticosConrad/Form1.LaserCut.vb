Imports System.IO
Imports System.Globalization
Imports System.Linq
Imports System.Threading
Imports System.Threading.Tasks
Public Partial Class Form1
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
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 200.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 104.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 104.0F))

        Dim inputGroup As New GroupBox() With {.Text = "Ensamblajes de entrada", .Dock = DockStyle.Fill}
        Dim inputLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .RowCount = 5,
            .Padding = New Padding(8, 6, 8, 6)
        }
        inputLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 130.0F))
        inputLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        inputLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 110.0F))
        inputLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        inputLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))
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
        txtLaserDftSearchFolder = New TextBox() With {.Dock = DockStyle.Fill}
        btnLaserSelectOutput = New Button() With {.Text = "Examinar...", .Dock = DockStyle.Fill}
        btnLaserSelectDftSearch = New Button() With {.Text = "Examinar...", .Dock = DockStyle.Fill}
        btnLaserResolveDfts = New Button() With {.Text = "Buscar DFT", .Dock = DockStyle.Fill}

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
        inputLayout.Controls.Add(New Label() With {
            .Text = "Carpeta DFT piezas",
            .AutoSize = True,
            .Anchor = AnchorStyles.Left
        }, 0, 4)
        inputLayout.Controls.Add(txtLaserDftSearchFolder, 1, 4)
        inputLayout.Controls.Add(btnLaserSelectDftSearch, 2, 4)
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
        chkLaserGroupByPartName = New CheckBox() With {
            .Text = "Agrupar piezas iguales por nombre",
            .AutoSize = True,
            .Checked = True,
            .Margin = New Padding(8, 6, 0, 0)
        }
        actionPanel.Controls.Add(btnLaserScanInput)
        actionPanel.Controls.Add(btnLaserPrepareDocs)
        actionPanel.Controls.Add(btnLaserFillMaterial)
        actionPanel.Controls.Add(btnLaserIncludeCommon)
        actionPanel.Controls.Add(chkLaserGroupByPartName)
        actionPanel.Controls.Add(btnLaserResolveDfts)

        lblLaserSummary = New Label() With {
            .Text = "Añada varios subconjuntos similares del mismo pedido. Con «Agrupar por nombre» se suman cantidades para corte.",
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
        AddHandler btnLaserSelectDftSearch.Click, AddressOf btnLaserSelectDftSearch_Click
        AddHandler txtLaserOutputFolder.TextChanged, AddressOf txtLaserOutputFolder_TextChanged
        AddHandler txtLaserDftSearchFolder.TextChanged, AddressOf txtLaserDftSearchFolder_TextChanged
        AddHandler btnLaserScanInput.Click, AddressOf btnLaserScanInput_Click
        AddHandler btnLaserFillMaterial.Click, AddressOf btnLaserFillMaterial_Click
        AddHandler btnLaserIncludeCommon.Click, AddressOf btnLaserIncludeCommon_Click
        AddHandler btnLaserResolveDfts.Click, AddressOf btnLaserResolveDfts_Click
        AddHandler btnLaserPrepareDocs.Click, AddressOf btnLaserPrepareDocs_Click

        Dim laserPrefs = LaserCutPreferences.Load()
        Dim laserFolder As String = laserPrefs.OutputFolder
        If String.IsNullOrWhiteSpace(laserFolder) Then laserFolder = MasterOutputPathService.GetSessionFolder()
        If String.IsNullOrWhiteSpace(laserFolder) Then laserFolder = MasterOutputPathService.RootFolder
        txtLaserOutputFolder.Text = laserFolder
        txtLaserDftSearchFolder.Text = laserPrefs.DftSearchFolder

        Dim insertIndex As Integer = Math.Min(2, tabMain.TabPages.Count)
        tabMain.TabPages.Insert(insertIndex, _tabLaserCut)
    End Sub

    Private Sub txtLaserOutputFolder_TextChanged(sender As Object, e As EventArgs)
        If txtLaserOutputFolder IsNot Nothing AndAlso txtLaserOutputFolder.Focused Then
            _laserOutputFolderSelectedManually = True
            SaveLaserCutPreferences()
        End If
    End Sub

    Private Sub txtLaserDftSearchFolder_TextChanged(sender As Object, e As EventArgs)
        If txtLaserDftSearchFolder IsNot Nothing AndAlso txtLaserDftSearchFolder.Focused Then
            SaveLaserCutPreferences()
        End If
    End Sub

    Private Function GetLaserDftSearchRoot() As String
        Dim path As String = If(txtLaserDftSearchFolder Is Nothing, String.Empty, txtLaserDftSearchFolder.Text).Trim()
        Return path
    End Function

    Private Sub SaveLaserCutPreferences()
        LaserCutPreferences.TrySave(New LaserCutPreferencesSnapshot() With {
            .DftSearchFolder = GetLaserDftSearchRoot(),
            .OutputFolder = If(txtLaserOutputFolder Is Nothing, String.Empty, txtLaserOutputFolder.Text).Trim()
        })
    End Sub

    Private Sub ResolveLaserPieceDftPaths(Optional logResults As Boolean = True)
        If _laserPieces Is Nothing OrElse _laserPieces.Count = 0 Then Return

        Dim searchRoot As String = GetLaserDftSearchRoot()
        Dim outputFolder As String = If(txtLaserOutputFolder Is Nothing, String.Empty, txtLaserOutputFolder.Text).Trim()
        If String.IsNullOrWhiteSpace(searchRoot) AndAlso String.IsNullOrWhiteSpace(outputFolder) Then Return

        Dim logAction As Action(Of String) = Nothing
        If logResults Then logAction = AddressOf AppendLaserLog
        LaserCutPreparationService.ResolvePieceDraftPaths(
            _laserPieces,
            logAction,
            searchRoot,
            outputFolder,
            MasterOutputPathService.GetSessionFolder())
    End Sub

    Private Sub btnLaserSelectDftSearch_Click(sender As Object, e As EventArgs)
        Using dlg As New FolderBrowserDialog()
            dlg.Description = "Carpeta con los DFT individuales de las piezas (lote crear_dft_asm)"
            Dim current As String = GetLaserDftSearchRoot()
            If Directory.Exists(current) Then
                dlg.SelectedPath = current
            ElseIf Directory.Exists(If(txtLaserOutputFolder Is Nothing, "", txtLaserOutputFolder.Text).Trim()) Then
                dlg.SelectedPath = txtLaserOutputFolder.Text.Trim()
            End If

            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            txtLaserDftSearchFolder.Text = dlg.SelectedPath
            SaveLaserCutPreferences()
            If _laserPieces IsNot Nothing AndAlso _laserPieces.Count > 0 Then
                ResolveLaserPieceDftPaths(logResults:=True)
                BindLaserGrid()
            End If
        End Using
    End Sub

    Private Sub btnLaserResolveDfts_Click(sender As Object, e As EventArgs)
        If _laserPieces Is Nothing OrElse _laserPieces.Count = 0 Then
            MessageBox.Show(Me, "Primero escanea piezas para corte láser.", "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        If String.IsNullOrWhiteSpace(GetLaserDftSearchRoot()) Then
            MessageBox.Show(Me,
                            "Indica la carpeta DFT piezas antes de buscar.",
                            "Corte láser",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information)
            Return
        End If

        ResolveLaserPieceDftPaths(logResults:=True)
        BindLaserGrid()
        UpdateLaserSummary()
    End Sub

    Private Shared Function FormatLaserDftCell(piece As LaserCutPieceInfo) As String
        If piece Is Nothing OrElse String.IsNullOrWhiteSpace(piece.SourceDftPath) Then Return "—"
        Return Path.GetFileName(piece.SourceDftPath)
    End Function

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
        dgvLaserPieces.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colLaserDft", .HeaderText = "DFT pieza", .ReadOnly = True, .FillWeight = 120.0F})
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
            If IsPsmModelPath(dlg.FileName) Then
                NotifyPsmFlatPatternStatus(New String() {dlg.FileName}, "Pieza PSM", showOkWhenSingle:=True, logAction:=AddressOf AppendLaserLog)
            End If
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

    Private Sub btnLaserScanInput_Click(sender As Object, e As EventArgs)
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

        Dim logger As New AppLogger()
        Dim service As New LaserCutPreparationService(New AppLogger(AddressOf AppendLaserLog))
        Dim outputFolder As String = txtLaserOutputFolder.Text.Trim()
        Dim dftSearchRoot As String = GetLaserDftSearchRoot()
        Dim excludeKeywords = ReadAssemblyExcludeKeywords()
        Dim previousCursor As Cursor = Cursor.Current

        Try
            Cursor.Current = Cursors.WaitCursor
            txtLaserLog.Clear()
            ResetLaserProgress()
            SetLaserScanBusy(True)
            _laserProgressUseCount = True
            ConfigureLaserProgressBarForCount(1)
            _laserStatusBaseText = "Preparando escaneo..."
            RefreshLaserProgressStatus()
            AppendLaserLog("[LASER][FILTER][KEYWORDS] count=" & excludeKeywords.Count.ToString(CultureInfo.InvariantCulture))
            AppendLaserLog("[LASER][SCAN][MODE] COM en hilo STA dedicado + timeout ROT")
            AppendLaserLog("[LASER][DFT][SEARCH_ROOT] " & If(String.IsNullOrWhiteSpace(dftSearchRoot), "(sin carpeta DFT)", dftSearchRoot))
            _laserScannedAsmPaths = New List(Of String)(asmPaths)
            RefreshLaserInputTypeLabel()

            ' Escaneo: operacion cancelable sin carpeta de sesion (no borrar carpeta de salida existente al hacer STOP).
            DeclarePendingCancelableOperation("laser_scan", String.Empty, AddressOf AppendLaserLog)
            ActivatePendingCancelableOperationIfAny()

            Dim pieceListsByAsm As New List(Of KeyValuePair(Of String, List(Of LaserCutPieceInfo)))()
            Dim hardwareLists As New List(Of List(Of AssemblyHardwareItem))()
            Dim laserScanOffset As Integer = 0

            If asmPaths.Count > 0 Then
                Dim asmIndex As Integer = 0

                For Each asmPath In asmPaths
                    asmIndex += 1
                    ThrowIfCancelableStopRequested()
                    AppendLaserLog("[LASER][ASM][SCAN] " & asmPath)
                    PumpUiDuringCom()

                    Dim lastAsmTotal As Integer = 1
                    Dim localAsmIndex As Integer = asmIndex
                    Dim progressHandler As Action(Of Integer, Integer, String) =
                        Sub(processed As Integer, total As Integer, detail As String)
                            lastAsmTotal = Math.Max(1, total)
                            ReportLaserAssemblyScanProgress(laserScanOffset, processed, total, localAsmIndex, asmPaths.Count, detail)
                        End Sub

                    Dim items = SolidEdgeConnectionHelper.RunOnStaThread(
                        Function() AssemblyComponentService.LoadAssemblyComponentItems(
                            asmPath, True, True, logger, AddressOf PumpUiDuringCom, progressHandler),
                        AddressOf PumpUiDuringCom)
                    FlushBufferedLoggerToLaserLog(logger)

                    Dim itemCount As Integer = If(items Is Nothing, 0, items.Count)
                    AppendLaserLog("[LASER][ASM][SCAN][OK] componentes=" & itemCount.ToString(CultureInfo.InvariantCulture))

                    Dim asmPieces = service.BuildPieceListFromComponentItems(
                        items, outputFolder, excludeKeywords, asmPath, applyIncludeFilters:=False, dftSearchRoot:=dftSearchRoot)
                    pieceListsByAsm.Add(New KeyValuePair(Of String, List(Of LaserCutPieceInfo))(asmPath, asmPieces))
                    hardwareLists.Add(service.BuildHardwareListFromComponentItems(items))
                    laserScanOffset += lastAsmTotal
                    PumpUiDuringCom()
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
                        fakeItems, outputFolder, excludeKeywords, applyIncludeFilters:=False, dftSearchRoot:=dftSearchRoot)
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
                Dim groupByName As Boolean = chkLaserGroupByPartName IsNot Nothing AndAlso chkLaserGroupByPartName.Checked
                _laserPieces = service.MergePieceListsFromAssemblies(pieceListsByAsm, excludeKeywords, groupByName)
            End If

            _laserHardware = service.MergeHardwareLists(hardwareLists)

            ResolveLaserPieceDftPaths(logResults:=True)
            FinalizeLaserPiecesAfterScan()

            Dim psmPiecePaths = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso IsPsmModelPath(p.FilePath)).
                Select(Function(p) p.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            If psmPiecePaths.Count > 0 Then
                SetLaserProgressCount(0, Math.Max(1, psmPiecePaths.Count), "Comprobando desarrollo flat en PSM...")
                PumpUiDuringCom()
                Dim flatAudit = PsmFlatPatternAuditService.CheckDistinctPsmFiles(
                    psmPiecePaths, False, logger, AddressOf ReportLaserFlatAuditProgress)
                ApplyPsmFlatPatternResultsToLaserPieces(_laserPieces, flatAudit)
                FlushBufferedLoggerToLaserLog(logger)
                ShowPsmFlatPatternAuditSummary("Corte láser", flatAudit.Values, showOkWhenSingle:=False)
            End If

            BindLaserGrid()
            AppendLaserLog("[LASER][ASM][LIST][OK] piezas=" & _laserPieces.Count.ToString(CultureInfo.InvariantCulture))

            _laserTotalItems = Math.Max(1, _laserPieces.Count)
            StartLaserOperation(_laserTotalItems, "Leyendo espesores")
            SetLaserProgressCount(0, _laserTotalItems, "Lista de piezas lista. Leyendo espesores...")
            PumpUiDuringCom()

            Dim piecesForMeta = _laserPieces.ToList()
            Dim outputFolderCopy = outputFolder
            Dim dftSearchRootCopy = dftSearchRoot
            SolidEdgeConnectionHelper.RunOnStaThread(
                Function()
                    service.FillThicknessesFromDraftsAndModels(
                        piecesForMeta, outputFolderCopy, True, AddressOf ReportLaserThicknessProgress, dftSearchRootCopy)
                    Return True
                End Function,
                AddressOf PumpUiDuringCom)
            _laserPieces = piecesForMeta

            ResolveLaserPieceDftPaths(logResults:=False)

            BindLaserGrid()
            SetLaserProgressCount(_laserTotalItems, _laserTotalItems, "Piezas preparadas para revisión.")

            Dim includedCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.Include).Count()
            Dim filteredCount As Integer = _laserPieces.Count - includedCount
            Dim commonCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.IsCommonAcrossAssemblies()).Count()
            AppendLaserLog("[LASER][SCAN][OK] asm=" & _laserScannedAsmPaths.Count.ToString(CultureInfo.InvariantCulture) &
                           " piezas=" & _laserPieces.Count.ToString(CultureInfo.InvariantCulture) &
                           " comunes=" & commonCount.ToString(CultureInfo.InvariantCulture) &
                           " incluidas=" & includedCount.ToString(CultureInfo.InvariantCulture) &
                           " filtradas=" & filteredCount.ToString(CultureInfo.InvariantCulture) &
                           " hardware=" & _laserHardware.Count.ToString(CultureInfo.InvariantCulture))
        Catch ex As OperationCanceledException
            FlushBufferedLoggerToLaserLog(logger)
            SetLaserStatus("Escaneo detenido por el usuario.", 0)
            AppendLaserLog("[LASER][SCAN][STOP] " & ex.Message)
        Catch ex As Exception
            FlushBufferedLoggerToLaserLog(logger)
            If IsCancelableStopRequested() Then
                SetLaserStatus("Escaneo detenido por el usuario.", 0)
                AppendLaserLog("[LASER][SCAN][STOP] " & ex.Message)
            Else
                SetLaserStatus("Error al escanear piezas.", 0)
                AppendLaserLog("[LASER][SCAN][FAIL] " & ex.Message)
                MessageBox.Show(Me, ex.Message, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        Finally
            Cursor.Current = previousCursor
            SetLaserScanBusy(False)
            EndLaserOperation()
            CompleteCancelableOperationIfActive()
        End Try
    End Sub

    Private Sub PumpUiDuringCom()
        Application.DoEvents()
        ThrowIfCancelableStopRequested()
    End Sub

    Private Sub FlushBufferedLoggerToAssemblyLog(logger As AppLogger)
        If logger Is Nothing Then Return
        AppendLines(logger.Messages, AddressOf AppendAssemblyLog)
        AppendLines(logger.Warnings, AddressOf AppendAssemblyLog)
        AppendLines(logger.Errors, AddressOf AppendAssemblyLog)
        logger.Messages.Clear()
        logger.Warnings.Clear()
        logger.Errors.Clear()
    End Sub

    Private Sub FlushBufferedLoggerToLaserLog(logger As AppLogger)
        If logger Is Nothing Then Return
        AppendLines(logger.Messages, AddressOf AppendLaserLog)
        AppendLines(logger.Warnings, AddressOf AppendLaserLog)
        AppendLines(logger.Errors, AddressOf AppendLaserLog)
        logger.Messages.Clear()
        logger.Warnings.Clear()
        logger.Errors.Clear()
    End Sub

    Private Sub SetLaserScanBusy(busy As Boolean)
        If btnLaserScanInput IsNot Nothing Then btnLaserScanInput.Enabled = Not busy
        If btnLaserPrepareDocs IsNot Nothing Then btnLaserPrepareDocs.Enabled = Not busy
    End Sub

    Private Sub ReportLaserAssemblyScanProgress(processedOffset As Integer,
                                                  processed As Integer,
                                                  total As Integer,
                                                  asmIndex As Integer,
                                                  asmTotal As Integer,
                                                  detail As String)
        RunOnUiThread(
            Sub()
                Dim safeTotal As Integer = Math.Max(1, total)
                Dim current As Integer = processedOffset + processed
                Dim grandTotal As Integer = Math.Max(current, processedOffset + safeTotal)
                Dim statusText As String = String.Format(CultureInfo.InvariantCulture,
                                                         "ASM {0}/{1} — objetos {2}/{3}",
                                                         asmIndex,
                                                         Math.Max(1, asmTotal),
                                                         Math.Min(processed, safeTotal),
                                                         safeTotal)
                If Not String.IsNullOrWhiteSpace(detail) Then
                    statusText &= " — " & detail
                End If
                SetLaserProgressCount(current, grandTotal, statusText)
            End Sub)
    End Sub

    Private Sub ReportLaserThicknessProgress(currentIndex As Integer, totalCount As Integer, pieceName As String)
        If InvokeRequired Then
            BeginInvoke(New Action(Of Integer, Integer, String)(AddressOf ReportLaserThicknessProgress), currentIndex, totalCount, pieceName)
            Return
        End If

        _laserCurrentItemIndex = Math.Max(0, currentIndex)
        _laserTotalItems = Math.Max(1, totalCount)
        _laserCurrentItemName = If(pieceName, String.Empty)
        If _laserItemStopwatch Is Nothing Then _laserItemStopwatch = Stopwatch.StartNew()
        _laserItemStopwatch.Restart()

        SetLaserProgressCount(currentIndex,
                              totalCount,
                              "Leyendo espesores (" & currentIndex.ToString(CultureInfo.InvariantCulture) &
                              "/" & totalCount.ToString(CultureInfo.InvariantCulture) & ")...")
        RefreshLaserProgressStatus()
    End Sub

    Private Sub btnLaserFillMaterial_Click(sender As Object, e As EventArgs)
        If _laserPieces Is Nothing OrElse _laserPieces.Count = 0 Then
            MessageBox.Show(Me, "Primero carga piezas para corte láser.", "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        SyncLaserGridToModel()

        Dim outputFolder As String = If(txtLaserOutputFolder Is Nothing, "", txtLaserOutputFolder.Text).Trim()
        If String.IsNullOrWhiteSpace(outputFolder) Then
            outputFolder = MasterOutputPathService.GetSessionFolder()
        End If

        Dim logger As New AppLogger()
        Dim piecesCopy = _laserPieces.ToList()
        Dim previousCursor As Cursor = Cursor.Current
        Dim readFromModel As Integer = 0

        Try
            Cursor.Current = Cursors.WaitCursor
            SetLaserScanBusy(True)
            SetLaserStatus("Leyendo material desde planos y modelos...", 25)
            AppendLaserLog("[LASER][MATERIAL][START] piezas=" & piecesCopy.Count.ToString(CultureInfo.InvariantCulture))

            DeclarePendingCancelableOperation("laser_material", String.Empty, AddressOf AppendLaserLog)
            ActivatePendingCancelableOperationIfAny()

            Dim beforeEmpty As Integer = CountLaserPiecesMissingMaterial(piecesCopy)

            Dim dftSearchRootCopy = GetLaserDftSearchRoot()
            SolidEdgeConnectionHelper.RunOnStaThread(
                Function()
                    Dim fillService As New LaserCutPreparationService(logger)
                    fillService.FillThicknessesFromDraftsAndModels(piecesCopy, outputFolder, True, Nothing, dftSearchRootCopy)
                    Return True
                End Function,
                AddressOf PumpUiDuringCom)

            FlushBufferedLoggerToLaserLog(logger)

            Dim afterEmpty As Integer = CountLaserPiecesMissingMaterial(piecesCopy)
            readFromModel = Math.Max(0, beforeEmpty - afterEmpty)

            _laserPieces = piecesCopy
            BindLaserGrid()

            Dim manualUpdated As Integer = 0
            Dim stillEmpty As Integer = CountLaserPiecesMissingMaterial(_laserPieces)
            If stillEmpty > 0 Then
                Dim chosen As String = Nothing
                If Not TryPromptLaserMaterial("AISI304", stillEmpty, chosen) Then
                    AppendLaserLog("[LASER][MATERIAL][CANCELLED]")
                    SetLaserStatus("Lectura de material finalizada (sin valor manual).", 100)
                    MessageBox.Show(Me,
                                    "Se leyeron " & readFromModel.ToString(CultureInfo.InvariantCulture) &
                                    " material(es) desde planos/modelos." & Environment.NewLine &
                                    "Quedan " & stillEmpty.ToString(CultureInfo.InvariantCulture) &
                                    " pieza(s) incluida(s) sin material.",
                                    "Corte láser",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Information)
                    Return
                End If

                For Each piece In _laserPieces
                    If piece Is Nothing OrElse Not piece.Include Then Continue For
                    If Not String.IsNullOrWhiteSpace(piece.Material) Then Continue For
                    piece.Material = chosen.Trim()
                    manualUpdated += 1
                Next

                BindLaserGrid()
            End If

            SetLaserStatus("Material actualizado.", 100)
            AppendLaserLog("[LASER][MATERIAL][OK] leidosModelo=" & readFromModel.ToString(CultureInfo.InvariantCulture) &
                           " manual=" & manualUpdated.ToString(CultureInfo.InvariantCulture) &
                           " pendientes=" & CountLaserPiecesMissingMaterial(_laserPieces).ToString(CultureInfo.InvariantCulture))

            MessageBox.Show(Me,
                            "Material actualizado." & Environment.NewLine &
                            "Leídos de plano/modelo: " & readFromModel.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Aplicados manualmente: " & manualUpdated.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                            "Sin material: " & CountLaserPiecesMissingMaterial(_laserPieces).ToString(CultureInfo.InvariantCulture),
                            "Corte láser",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information)
        Catch ex As OperationCanceledException
            FlushBufferedLoggerToLaserLog(logger)
            SetLaserStatus("Lectura de material detenida por el usuario.", 0)
            AppendLaserLog("[LASER][MATERIAL][STOP] " & ex.Message)
        Catch ex As Exception
            FlushBufferedLoggerToLaserLog(logger)
            If IsCancelableStopRequested() Then
                SetLaserStatus("Lectura de material detenida por el usuario.", 0)
                AppendLaserLog("[LASER][MATERIAL][STOP] " & ex.Message)
            Else
                SetLaserStatus("Error al rellenar material.", 0)
                AppendLaserLog("[LASER][MATERIAL][FAIL] " & ex.Message)
                MessageBox.Show(Me, ex.Message, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        Finally
            Cursor.Current = previousCursor
            SetLaserScanBusy(False)
            CompleteCancelableOperationIfActive()
        End Try
    End Sub

    Private Shared Function CountLaserPiecesMissingMaterial(pieces As IEnumerable(Of LaserCutPieceInfo)) As Integer
        If pieces Is Nothing Then Return 0
        Return pieces.Where(Function(p) p IsNot Nothing AndAlso p.Include AndAlso String.IsNullOrWhiteSpace(p.Material)).Count()
    End Function

    Private Function TryPromptLaserMaterial(defaultValue As String, emptyCount As Integer, ByRef chosen As String) As Boolean
        chosen = Nothing
        Using frm As New Form()
            frm.Text = "Rellenar material"
            frm.FormBorderStyle = FormBorderStyle.FixedDialog
            frm.StartPosition = FormStartPosition.CenterParent
            frm.MinimizeBox = False
            frm.MaximizeBox = False
            frm.ShowInTaskbar = False
            frm.ClientSize = New Size(460, 170)

            Dim layout As New TableLayoutPanel() With {
                .Dock = DockStyle.Fill,
                .ColumnCount = 1,
                .RowCount = 3,
                .Padding = New Padding(12)
            }
            layout.RowStyles.Add(New RowStyle(SizeType.Percent, 55.0F))
            layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 32.0F))
            layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 44.0F))

            Dim lbl As New Label() With {
                .Dock = DockStyle.Fill,
                .Text = "Hay " & emptyCount.ToString(CultureInfo.InvariantCulture) &
                        " pieza(s) incluida(s) sin material." & Environment.NewLine & Environment.NewLine &
                        "Indica el material a aplicar (ej. AISI304, S275JR, S355J2+N, HB400):"
            }
            Dim txt As New TextBox() With {.Dock = DockStyle.Fill, .Text = defaultValue}
            Dim btnPanel As New FlowLayoutPanel() With {
                .Dock = DockStyle.Fill,
                .FlowDirection = FlowDirection.RightToLeft,
                .WrapContents = False
            }
            Dim btnOk As New Button() With {.Text = "Aceptar", .AutoSize = True, .DialogResult = DialogResult.OK}
            Dim btnCancel As New Button() With {.Text = "Cancelar", .AutoSize = True, .DialogResult = DialogResult.Cancel, .Margin = New Padding(0, 0, 8, 0)}

            btnPanel.Controls.Add(btnOk)
            btnPanel.Controls.Add(btnCancel)
            layout.Controls.Add(lbl, 0, 0)
            layout.Controls.Add(txt, 0, 1)
            layout.Controls.Add(btnPanel, 0, 2)
            frm.Controls.Add(layout)
            frm.AcceptButton = btnOk
            frm.CancelButton = btnCancel

            If frm.ShowDialog(Me) <> DialogResult.OK Then Return False
            chosen = txt.Text.Trim()
            Return Not String.IsNullOrWhiteSpace(chosen)
        End Using
    End Function

    Private Sub btnLaserPrepareDocs_Click(sender As Object, e As EventArgs)
        If _laserPieces Is Nothing OrElse _laserPieces.Count = 0 Then
            MessageBox.Show(Me, "No hay piezas cargadas para preparar la documentación.", "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        SyncLaserGridToModel()

        BeginMasterOutputSession("laser", AddressOf AppendLaserLog)
        ActivatePendingCancelableOperationIfAny()
        Dim inputPath As String = GetLaserSourceAssemblySummary()
        Dim outputFolder As String = MasterOutputPathService.GetSessionFolder()
        Dim draftSearchRoot As String = GetLaserDftSearchRoot()
        If String.IsNullOrWhiteSpace(draftSearchRoot) Then
            draftSearchRoot = outputFolder
            AppendLaserLog("[LASER][DFT][WARN] Carpeta DFT piezas vacía; se usará carpeta de salida como búsqueda.")
        End If

        SaveLaserCutPreferences()

        If Not EnsureLaserThicknesses() Then Return

        Dim templateDft As String = If(txtCleanTemplateDftPath Is Nothing, "", txtCleanTemplateDftPath.Text).Trim()
        If String.IsNullOrWhiteSpace(templateDft) Then templateDft = AppDefaults.DefaultCleanTemplate
        If Not File.Exists(templateDft) Then
            MessageBox.Show(Me, "No existe la plantilla DXF_LIMPIO:" & Environment.NewLine & templateDft, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim logger As New AppLogger()
        Dim includedCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.Include).Count()
        Dim previousCursor As Cursor = Cursor.Current

        Try
            Cursor.Current = Cursors.WaitCursor
            ResetLaserProgress()
            StartLaserOperation(Math.Max(1, includedCount), "Generando plano de corte láser")
            SetLaserProgressCount(0, Math.Max(1, includedCount), "Creando Piezas a pedir de Corte.dft (vistas 1:1 por espesor)...")
            SetLaserScanBusy(True)
            AppendLaserLog("[LASER][GENERATE][MODE] COM en hilo STA dedicado (mismo patron que escaneo)")
            AppendLaserLog("[LASER][DFT][SEARCH_ROOT] " & draftSearchRoot)

            Dim piecesCopy = _laserPieces.ToList()
            Dim hardwareCopy = If(_laserHardware, New List(Of AssemblyHardwareItem)()).ToList()
            Dim templateCopy = templateDft

            Dim result = SolidEdgeConnectionHelper.RunOnStaThread(
                Function()
                    Dim sheetService As New LaserCutSheetService(logger)
                    Dim createdByUs As Boolean = False
                    Dim app As Object = SolidEdgeConnectionHelper.TryAcquireApplicationOnCurrentThread(True, logger, createdByUs)
                    If app Is Nothing Then
                        Throw New InvalidOperationException("No se pudo conectar con Solid Edge.")
                    End If
                    Return sheetService.GenerateLaserCutSheet(
                        app,
                        piecesCopy,
                        outputFolder,
                        templateCopy,
                        True,
                        inputPath,
                        hardwareCopy,
                        draftSearchRoot)
                End Function,
                AddressOf PumpUiDuringCom)

            FlushBufferedLoggerToLaserLog(logger)

            _laserPieces = piecesCopy
            BindLaserGrid()

            If result Is Nothing OrElse Not result.Success Then
                Throw New InvalidOperationException(If(result Is Nothing, "No se ha generado ningún resultado.", result.ErrorMessage))
            End If

            RegisterCreatedArtifactForCancelableOperation(result.OutputFolder)
            RegisterCreatedArtifactForCancelableOperation(result.DftPath)
            RegisterCreatedArtifactForCancelableOperation(result.ExcelListPath)
            RegisterCreatedArtifactForCancelableOperation(result.HardwareListPath)
            RegisterCreatedArtifactForCancelableOperation(result.BendListPath)
            RegisterCreatedArtifactForCancelableOperation(result.LaserLogPath)

            SetLaserProgressCount(Math.Max(1, includedCount), Math.Max(1, includedCount), "Documentación generada correctamente.")
            AppendLaserLog("[LASER][GENERATE][OK] carpeta=" & result.OutputFolder)
            If Not String.IsNullOrWhiteSpace(result.DftPath) Then AppendLaserLog("[LASER][DFT] " & result.DftPath)
            If Not String.IsNullOrWhiteSpace(result.ExcelListPath) Then AppendLaserLog("[LASER][LIST][PIECES] " & result.ExcelListPath)
            If Not String.IsNullOrWhiteSpace(result.HardwareListPath) Then AppendLaserLog("[LASER][LIST][HARDWARE] " & result.HardwareListPath)
            If Not String.IsNullOrWhiteSpace(result.BendListPath) Then AppendLaserLog("[LASER][LIST][BEND] " & result.BendListPath)
            If Not String.IsNullOrWhiteSpace(result.LaserLogPath) Then AppendLaserLog("[LASER][LOG] " & result.LaserLogPath)
            OpenOutputLocation(result.OutputFolder, AddressOf AppendLaserLog)
        Catch ex As OperationCanceledException
            FlushBufferedLoggerToLaserLog(logger)
            SetLaserStatus("Generación detenida por el usuario.", 0)
            AppendLaserLog("[LASER][GENERATE][STOP] " & ex.Message)
        Catch ex As Exception
            FlushBufferedLoggerToLaserLog(logger)
            If IsCancelableStopRequested() Then
                SetLaserStatus("Generación detenida por el usuario.", 0)
                AppendLaserLog("[LASER][GENERATE][STOP] " & ex.Message)
            Else
                SetLaserStatus("Error al preparar documentación.", 0)
                AppendLaserLog("[LASER][GENERATE][FAIL] " & ex.Message)
                MessageBox.Show(Me, ex.Message, "Corte láser", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        Finally
            Cursor.Current = previousCursor
            SetLaserScanBusy(False)
            EndLaserOperation()
            CompleteCancelableOperationIfActive()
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
                FormatLaserDftCell(piece),
                thicknessText,
                If(piece.Material, ""),
                bentText,
                flatText,
                piece.Quantity.ToString(CultureInfo.InvariantCulture),
                piece.Status,
                If(piece.Notes, ""))
            dgvLaserPieces.Rows(rowIndex).Tag = index
            If String.Equals(piece.FileType, "PSM", StringComparison.OrdinalIgnoreCase) AndAlso
               piece.HasFlatPattern.HasValue AndAlso Not piece.HasFlatPattern.Value Then
                dgvLaserPieces.Rows(rowIndex).DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 238)
            ElseIf piece.IsCommonAcrossAssemblies() OrElse piece.Quantity > 1 Then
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
        Dim missingDft As Integer = Enumerable.Count(included, Function(p) String.IsNullOrWhiteSpace(p.SourceDftPath) OrElse Not File.Exists(p.SourceDftPath))
        Dim psmCount As Integer = Enumerable.Count(included, Function(p) String.Equals(p.FileType, "PSM", StringComparison.OrdinalIgnoreCase))
        Dim parCount As Integer = Enumerable.Count(included, Function(p) String.Equals(p.FileType, "PAR", StringComparison.OrdinalIgnoreCase))

        Dim commonCount As Integer = _laserPieces.Where(Function(p) p IsNot Nothing AndAlso p.IsCommonAcrossAssemblies()).Count()

        lblLaserSummary.Text = String.Format(CultureInfo.InvariantCulture,
                                             "ASM escaneados={0} | Incluidas={1} | Filtradas={2} | Comunes={3} | Cantidad={4} | PAR={5} | PSM={6} | Espesores pendientes={7} | DFT pendientes={8} | Hardware/comercial={9}",
                                             If(_laserScannedAsmPaths Is Nothing, 0, _laserScannedAsmPaths.Count),
                                             included.Count,
                                             filteredCount,
                                             commonCount,
                                             totalQty,
                                             parCount,
                                             psmCount,
                                             missingThickness,
                                             missingDft,
                                             _laserHardware.Count)
    End Sub

    Private Sub AppendLaserLog(message As String)
        AppendRichTextLog(txtLaserLog, message)
    End Sub

    Private Sub ResetLaserProgress()
        _laserUiTimer.Stop()
        _laserOperationStopwatch = Nothing
        _laserItemStopwatch = Nothing
        If progressLaser IsNot Nothing Then
            progressLaser.Style = ProgressBarStyle.Continuous
            progressLaser.Minimum = 0
            progressLaser.Maximum = 100
            progressLaser.Value = 0
        End If
        _laserCurrentItemIndex = 0
        _laserTotalItems = 0
        _laserCurrentItemName = String.Empty
        _laserStatusBaseText = "Preparado"
        _laserProgressUseCount = False
        If lblLaserTimePiece IsNot Nothing Then lblLaserTimePiece.Text = "00:00"
        If lblLaserTimeTotal IsNot Nothing Then lblLaserTimeTotal.Text = "00:00"
        RefreshLaserProgressStatus()
    End Sub

    Private Sub ConfigureLaserProgressBarForCount(total As Integer)
        If progressLaser Is Nothing Then Return
        progressLaser.Style = ProgressBarStyle.Continuous
        progressLaser.Minimum = 0
        progressLaser.Maximum = Math.Max(1, total)
    End Sub

    Private Sub SetLaserProgressCount(current As Integer, total As Integer, statusText As String)
        _laserProgressUseCount = True
        ConfigureLaserProgressBarForCount(total)
        progressLaser.Value = Math.Min(Math.Max(0, current), progressLaser.Maximum)
        _laserStatusBaseText = statusText
        RefreshLaserProgressStatus()
    End Sub

    Private Sub SetLaserStatus(text As String, Optional progressValue As Integer = -1)
        _laserStatusBaseText = If(text, "Preparado")
        If lblLaserStatus IsNot Nothing Then lblLaserStatus.Text = _laserStatusBaseText

        If progressLaser IsNot Nothing AndAlso progressValue >= 0 AndAlso Not _laserProgressUseCount Then
            progressLaser.Style = ProgressBarStyle.Continuous
            progressLaser.Maximum = 100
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
        _laserProgressUseCount = True
        ConfigureLaserProgressBarForCount(_laserTotalItems)
        progressLaser.Value = 0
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

End Class
