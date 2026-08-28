Imports System.IO
Imports System.Globalization
Imports System.Linq
Imports System.Text
Imports System.Threading
Imports System.Threading.Tasks
Public Partial Class Form1
    Private Sub InitializeAssemblyBatchTab()
        If chkAssemblyGroupByPartName IsNot Nothing Then Return

        Dim rootLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .RowCount = 9,
            .Padding = New Padding(12),
            .AutoSize = False
        }
        rootLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 140.0F))
        rootLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        rootLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 110.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 72.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 36.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 38.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 260.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 44.0F))
        rootLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))

        txtAssemblyInputPath = New TextBox() With {.Dock = DockStyle.Fill}
        btnSelectAssemblyInput = New Button() With {.Text = "Seleccionar", .Dock = DockStyle.Fill}
        lstAssemblyExtraAsmPaths = New ListBox() With {
            .Dock = DockStyle.Fill,
            .SelectionMode = SelectionMode.MultiExtended,
            .IntegralHeight = False
        }
        Dim subAsmButtonsPanel As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.TopDown,
            .WrapContents = False,
            .Margin = New Padding(0),
            .Padding = New Padding(0)
        }
        btnAssemblyAddSubAsm = New Button() With {.Text = "Añadir subconjunto...", .AutoSize = True, .Width = 108}
        btnAssemblyRemoveSubAsm = New Button() With {.Text = "Quitar", .AutoSize = True, .Width = 108}
        btnAssemblyClearSubAsm = New Button() With {.Text = "Limpiar", .AutoSize = True, .Width = 108}
        subAsmButtonsPanel.Controls.Add(btnAssemblyAddSubAsm)
        subAsmButtonsPanel.Controls.Add(btnAssemblyRemoveSubAsm)
        subAsmButtonsPanel.Controls.Add(btnAssemblyClearSubAsm)
        txtAssemblyOutputFolder = New TextBox() With {.Dock = DockStyle.Fill}
        btnSelectAssemblyOutput = New Button() With {.Text = "Seleccionar", .Dock = DockStyle.Fill}
        chkAssemblyUniqueOnly = New CheckBox() With {
            .Text = "Agrupar repetidos por ruta",
            .AutoSize = True,
            .Checked = True,
            .Margin = New Padding(0, 8, 12, 0)
        }
        chkAssemblyGroupByPartName = New CheckBox() With {
            .Text = "Agrupar por nombre entre subconjuntos (corte)",
            .AutoSize = True,
            .Checked = True,
            .Margin = New Padding(0, 8, 12, 0)
        }
        btnAssemblySendToLaser = New Button() With {.Text = "Enviar ASM a Corte láser", .AutoSize = True}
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
        lblAssemblyBatchSummary = New Label() With {
            .Dock = DockStyle.Fill,
            .Text = "Sin escanear — pulsa «Escanear ASM» para listar piezas del conjunto."
        }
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
            .AutoGenerateColumns = False,
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            .EditMode = DataGridViewEditMode.EditOnEnter
        }
        dgvAssemblyComponents.RowTemplate.Height = 26
        ConfigureAssemblyComponentGridColumns()

        Dim actionsPanel As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.LeftToRight,
            .WrapContents = True,
            .AutoSize = True
        }
        actionsPanel.Controls.Add(chkAssemblyUniqueOnly)
        actionsPanel.Controls.Add(chkAssemblyGroupByPartName)
        actionsPanel.Controls.Add(btnScanAssembly)
        actionsPanel.Controls.Add(btnAssemblySendToLaser)
        actionsPanel.Controls.Add(btnAssemblyApplyKeywords)
        actionsPanel.Controls.Add(btnAssemblyManageKeywords)
        actionsPanel.Controls.Add(btnAssemblyCheckAll)
        actionsPanel.Controls.Add(btnAssemblyUncheckAll)
        actionsPanel.Controls.Add(btnAssemblyCreateSelected)

        rootLayout.Controls.Add(New Label() With {.Text = "ASM raíz", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        rootLayout.Controls.Add(txtAssemblyInputPath, 1, 0)
        rootLayout.Controls.Add(btnSelectAssemblyInput, 2, 0)
        rootLayout.Controls.Add(New Label() With {
            .Text = "Subconjuntos",
            .AutoSize = True,
            .Anchor = AnchorStyles.Left
        }, 0, 1)
        rootLayout.Controls.Add(lstAssemblyExtraAsmPaths, 1, 1)
        rootLayout.Controls.Add(subAsmButtonsPanel, 2, 1)
        rootLayout.Controls.Add(New Label() With {.Text = "Carpeta de salida", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 2)
        rootLayout.Controls.Add(txtAssemblyOutputFolder, 1, 2)
        rootLayout.Controls.Add(btnSelectAssemblyOutput, 2, 2)
        rootLayout.Controls.Add(actionsPanel, 0, 3)
        rootLayout.SetColumnSpan(actionsPanel, 3)
        rootLayout.Controls.Add(New Label() With {
            .Text = "Marca «Incluir» o selecciona filas (Ctrl/Shift). Añada subconjuntos similares y active «Agrupar por nombre» para sumar cantidades a corte.",
            .AutoSize = True,
            .Anchor = AnchorStyles.Left
        }, 0, 4)
        rootLayout.SetColumnSpan(rootLayout.GetControlFromPosition(0, 4), 3)
        rootLayout.Controls.Add(lblAssemblyBatchSummary, 0, 5)
        rootLayout.SetColumnSpan(lblAssemblyBatchSummary, 3)
        rootLayout.Controls.Add(dgvAssemblyComponents, 0, 6)
        rootLayout.SetColumnSpan(dgvAssemblyComponents, 3)

        Dim progressPanel As New TableLayoutPanel() With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 2}
        progressPanel.RowStyles.Add(New RowStyle(SizeType.Absolute, 18.0F))
        progressPanel.RowStyles.Add(New RowStyle(SizeType.Absolute, 22.0F))
        progressPanel.Controls.Add(lblAssemblyBatchStatus, 0, 0)
        progressPanel.Controls.Add(progressAssemblyBatch, 0, 1)
        rootLayout.Controls.Add(progressPanel, 0, 7)
        rootLayout.SetColumnSpan(progressPanel, 3)
        rootLayout.Controls.Add(txtAssemblyBatchLog, 0, 8)
        rootLayout.SetColumnSpan(txtAssemblyBatchLog, 3)

        tabAssemblyBatch.Controls.Clear()
        tabAssemblyBatch.Controls.Add(rootLayout)

        txtAssemblyKeywords.Text = String.Join(Environment.NewLine, _defaultAssemblyExcludeKeywords)

        AddHandler btnSelectAssemblyInput.Click, AddressOf btnSelectAssemblyInput_Click
        AddHandler btnAssemblyAddSubAsm.Click, AddressOf btnAssemblyAddSubAsm_Click
        AddHandler btnAssemblyRemoveSubAsm.Click, AddressOf btnAssemblyRemoveSubAsm_Click
        AddHandler btnAssemblyClearSubAsm.Click, AddressOf btnAssemblyClearSubAsm_Click
        AddHandler btnAssemblySendToLaser.Click, AddressOf btnAssemblySendToLaser_Click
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
        AddHandler dgvAssemblyComponents.CellContentClick, AddressOf dgvAssemblyComponents_CellContentClick
        AddHandler dgvAssemblyComponents.SelectionChanged, AddressOf dgvAssemblyComponents_SelectionChanged
    End Sub

    Private Sub btnSelectAssemblyInput_Click(sender As Object, e As EventArgs)
        Using dialog As New OpenFileDialog()
            dialog.Filter = "Assemblies (*.asm)|*.asm|Todos (*.*)|*.*"
            dialog.CheckFileExists = True
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return

            txtAssemblyInputPath.Text = dialog.FileName
        End Using
    End Sub

    Private Sub btnAssemblyAddSubAsm_Click(sender As Object, e As EventArgs)
        Using dialog As New OpenFileDialog()
            dialog.Filter = "Assemblies (*.asm)|*.asm|Todos (*.*)|*.*"
            dialog.Title = "Añadir otro subconjunto ASM"
            dialog.CheckFileExists = True
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return

            Dim asmPath As String = dialog.FileName.Trim()
            If String.IsNullOrWhiteSpace(asmPath) Then Return

            Dim rootPath As String = If(txtAssemblyInputPath Is Nothing, "", txtAssemblyInputPath.Text).Trim()
            If String.Equals(asmPath, rootPath, StringComparison.OrdinalIgnoreCase) Then
                MessageBox.Show(Me, "Ese ASM ya es el conjunto raíz.", "Subconjuntos", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If

            For Each item In lstAssemblyExtraAsmPaths.Items
                If String.Equals(Convert.ToString(item).Trim(), asmPath, StringComparison.OrdinalIgnoreCase) Then
                    MessageBox.Show(Me, "Ese subconjunto ya está en la lista.", "Subconjuntos", MessageBoxButtons.OK, MessageBoxIcon.Information)
                    Return
                End If
            Next

            lstAssemblyExtraAsmPaths.Items.Add(asmPath)
            AppendAssemblyLog("[ASM][UI][SUBASM][ADD] " & asmPath)
        End Using
    End Sub

    Private Sub btnAssemblyRemoveSubAsm_Click(sender As Object, e As EventArgs)
        If lstAssemblyExtraAsmPaths Is Nothing OrElse lstAssemblyExtraAsmPaths.SelectedItems.Count = 0 Then Return
        Dim toRemove = lstAssemblyExtraAsmPaths.SelectedItems.Cast(Of Object)().ToList()
        For Each item In toRemove
            lstAssemblyExtraAsmPaths.Items.Remove(item)
            AppendAssemblyLog("[ASM][UI][SUBASM][REMOVE] " & Convert.ToString(item))
        Next
    End Sub

    Private Sub btnAssemblyClearSubAsm_Click(sender As Object, e As EventArgs)
        If lstAssemblyExtraAsmPaths Is Nothing OrElse lstAssemblyExtraAsmPaths.Items.Count = 0 Then Return
        lstAssemblyExtraAsmPaths.Items.Clear()
        AppendAssemblyLog("[ASM][UI][SUBASM][CLEAR]")
    End Sub

    Private Sub btnAssemblySendToLaser_Click(sender As Object, e As EventArgs)
        If _tabLaserCut Is Nothing Then
            MessageBox.Show(Me, "La pestaña Corte láser no está disponible.", "Conjuntos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim rootPath As String = If(txtAssemblyInputPath Is Nothing, "", txtAssemblyInputPath.Text).Trim()
        If String.IsNullOrWhiteSpace(rootPath) OrElse Not File.Exists(rootPath) Then
            MessageBox.Show(Me, "Indique primero un ASM raíz válido.", "Conjuntos", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        If lstLaserAsmPaths Is Nothing Then
            MessageBox.Show(Me, "La lista de ASM de corte láser no está inicializada.", "Conjuntos", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        lstLaserAsmPaths.Items.Clear()
        lstLaserAsmPaths.Items.Add(rootPath)
        For Each item In GetAssemblyExtraAsmPaths()
            Dim extraPath As String = Convert.ToString(item).Trim()
            If extraPath.Length = 0 Then Continue For
            Dim duplicate As Boolean = False
            For Each existing As String In lstLaserAsmPaths.Items
                If String.Equals(Convert.ToString(existing).Trim(), extraPath, StringComparison.OrdinalIgnoreCase) Then
                    duplicate = True
                    Exit For
                End If
            Next
            If Not duplicate Then lstLaserAsmPaths.Items.Add(extraPath)
        Next

        If chkLaserGroupByPartName IsNot Nothing Then chkLaserGroupByPartName.Checked = True
        If chkAssemblyGroupByPartName IsNot Nothing AndAlso chkAssemblyGroupByPartName.Checked AndAlso chkLaserGroupByPartName IsNot Nothing Then
            chkLaserGroupByPartName.Checked = True
        End If

        RefreshLaserInputTypeLabel()
        tabMain.SelectedTab = _tabLaserCut
        AppendAssemblyLog("[ASM][UI][LASER][SEND] asm=" & lstLaserAsmPaths.Items.Count.ToString(CultureInfo.InvariantCulture))
        AppendLaserLog("[LASER][UI][FROM_ASM_BATCH] asm=" & lstLaserAsmPaths.Items.Count.ToString(CultureInfo.InvariantCulture) &
                       " agrupar_por_nombre=" & If(chkLaserGroupByPartName Is Nothing, "?", chkLaserGroupByPartName.Checked.ToString()))
        MessageBox.Show(Me,
                        "Se copiaron " & lstLaserAsmPaths.Items.Count.ToString(CultureInfo.InvariantCulture) &
                        " ASM a la pestaña Corte láser." & Environment.NewLine &
                        "Pulse «Escanear ASM(s)» allí para agrupar piezas iguales y sumar cantidades.",
                        "Enviar a Corte láser",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information)
    End Sub

    Private Function GetAssemblyExtraAsmPaths() As List(Of String)
        Dim paths As New List(Of String)()
        If lstAssemblyExtraAsmPaths Is Nothing Then Return paths
        For Each item In lstAssemblyExtraAsmPaths.Items
            Dim asmPath As String = Convert.ToString(item).Trim()
            If asmPath.Length > 0 AndAlso File.Exists(asmPath) Then
                paths.Add(asmPath)
            End If
        Next
        Return paths
    End Function

    Private Shared Function MergeAssemblyScanResults(existing As List(Of AssemblyComponentItem),
                                                     newItems As List(Of AssemblyComponentItem),
                                                     uniqueOnly As Boolean,
                                                     Optional groupByPartName As Boolean = False) As List(Of AssemblyComponentItem)
        Dim result As New List(Of AssemblyComponentItem)()
        If existing IsNot Nothing Then result.AddRange(existing)
        If newItems Is Nothing OrElse newItems.Count = 0 Then Return result

        If Not uniqueOnly AndAlso Not groupByPartName Then
            result.AddRange(newItems)
            Return result
        End If

        Dim byKey As New Dictionary(Of String, AssemblyComponentItem)(StringComparer.OrdinalIgnoreCase)
        For Each item In result
            If item Is Nothing OrElse String.IsNullOrWhiteSpace(item.FullPath) Then Continue For
            byKey(ResolveAssemblyComponentGroupingKey(item.FullPath, groupByPartName)) = item
        Next

        For Each item In newItems
            If item Is Nothing OrElse String.IsNullOrWhiteSpace(item.FullPath) Then Continue For
            Dim key As String = ResolveAssemblyComponentGroupingKey(item.FullPath, groupByPartName)
            Dim existingItem As AssemblyComponentItem = Nothing
            If byKey.TryGetValue(key, existingItem) Then
                existingItem.OccurrenceCount += Math.Max(1, item.OccurrenceCount)
            Else
                byKey(key) = item
                result.Add(item)
            End If
        Next

        Return result
    End Function

    Private Shared Function ResolveAssemblyComponentGroupingKey(fullPath As String, groupByPartName As Boolean) As String
        If String.IsNullOrWhiteSpace(fullPath) Then Return String.Empty
        If groupByPartName Then Return Path.GetFileName(fullPath.Trim()).ToLowerInvariant()
        Return fullPath.Trim()
    End Function

    Private Shared Function BuildAssemblyRootMarker(asmPath As String, label As String) As AssemblyComponentItem
        Return New AssemblyComponentItem With {
            .FullPath = asmPath,
            .Kind = "ASM",
            .DisplayName = label & Path.GetFileName(asmPath),
            .Level = -1,
            .OccurrenceCount = 1
        }
    End Function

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
        _assemblyBatchProgressUseCount = True
        ConfigureAssemblyProgressBarForCount(1)
        _assemblyBatchStatusBaseText = "Conectando con Solid Edge..."
        UpdateAssemblyBatchStatusLabel()
        AppendAssemblyLog("[ASM][UI][SCAN][TRY] " & asmPath)
        AppendAssemblyLog("[ASM][UI][SCAN][MODE] StaComInvoker (mismo patron estable)")
        EnsureAssemblyBatchUiHandles()

        Dim logger As New AppLogger()
        AddHandler logger.MessageLogged, AddressOf HandleAssemblyScanLoggerMessage
        Dim previousCursor As Cursor = Cursor.Current
        Dim scanProgressHandler As Action(Of Integer, Integer, String) = AddressOf ReportAssemblyScanProgress

        Try
            Cursor.Current = Cursors.WaitCursor

            Dim uniqueOnly As Boolean = chkAssemblyUniqueOnly.Checked
            Dim groupByPartName As Boolean = chkAssemblyGroupByPartName IsNot Nothing AndAlso chkAssemblyGroupByPartName.Checked
            Dim pathsToScan As New List(Of String) From {asmPath}
            pathsToScan.AddRange(GetAssemblyExtraAsmPaths())

            Dim mergedItems As New List(Of AssemblyComponentItem)()
            For asmIndex As Integer = 0 To pathsToScan.Count - 1
                Dim currentPath As String = pathsToScan(asmIndex)
                AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture,
                                                "[ASM][UI][SCAN][ASM] {0}/{1} {2}",
                                                asmIndex + 1,
                                                pathsToScan.Count,
                                                currentPath))

                Dim batchItems As List(Of AssemblyComponentItem) =
                    Await StaComInvoker.Run(
                        Function() AssemblyComponentService.LoadAssemblyComponentItems(
                            currentPath,
                            uniqueOnly,
                            False,
                            logger,
                            Nothing,
                            scanProgressHandler)).ConfigureAwait(True)

                mergedItems = MergeAssemblyScanResults(mergedItems, batchItems, uniqueOnly, groupByPartName)
            Next

            Dim items As List(Of AssemblyComponentItem) = mergedItems

            FlushBufferedLoggerToAssemblyLog(logger)

            Dim psmAuditResults = Await AuditPsmFlatPatternPathsAsync(
                items.Select(Function(i) i.FullPath),
                logger,
                AddressOf ReportAssemblyFlatAuditProgress).ConfigureAwait(True)
            ApplyPsmFlatPatternResultsToAssemblyItems(items, psmAuditResults)
            AppendAssemblyLog("[PSM][FLAT][AUDIT][ASM] psm=" & psmAuditResults.Values.Where(Function(r) r IsNot Nothing AndAlso r.Checked).Count().ToString(CultureInfo.InvariantCulture))

            FlushBufferedLoggerToAssemblyLog(logger)

            If (items Is Nothing OrElse items.Count = 0) AndAlso logger.Errors.Count > 0 Then
                MessageBox.Show(Me,
                                "Solid Edge no respondió al escaneo." & Environment.NewLine & Environment.NewLine &
                                String.Join(Environment.NewLine, logger.Errors) & Environment.NewLine & Environment.NewLine &
                                "Abra Solid Edge manualmente, espere a que cargue por completo y vuelva a pulsar «Escanear ASM». " &
                                "Si el ASM está en Z:\, pruebe copiándolo a C:\temp.",
                                "Escaneo de conjunto",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
                Return
            End If

            If items Is Nothing OrElse items.Count = 0 Then
                MessageBox.Show(Me,
                                "No se pudo leer ningún componente del conjunto." & Environment.NewLine & Environment.NewLine &
                                "Revise el log inferior. Si Solid Edge ya estaba abierto, ciérrelo por completo, ábralo de nuevo y reintente.",
                                "Escaneo de conjunto",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
                Return
            End If

            _assemblyComponents = items
            _assemblyComponents.Insert(0, BuildAssemblyRootMarker(asmPath, "[ASM RAIZ] "))
            For extraIndex As Integer = pathsToScan.Count - 1 To 1 Step -1
                _assemblyComponents.Insert(1, BuildAssemblyRootMarker(pathsToScan(extraIndex), "[SUBCONJUNTO] "))
            Next

            RebuildAssemblyComponentGrid()
            SetAssemblyBatchProgressCount(progressAssemblyBatch.Maximum, progressAssemblyBatch.Maximum, "Escaneo completado")
            AppendAssemblyLog("[ASM][UI][SCAN][OK] Componentes cargados: " & _assemblyComponents.Count.ToString(CultureInfo.InvariantCulture))

            Dim pieceCount As Integer = _assemblyComponents.Where(Function(item) IsAssemblyBatchPieceItem(item)).Count()
            If pieceCount = 0 Then
                AppendAssemblyLog("[ASM][UI][SCAN][WARN] No se encontraron piezas PAR/PSM en el conjunto.")
                MessageBox.Show(Me,
                                "El escaneo terminó pero no se encontraron piezas PAR/PSM en el conjunto." &
                                Environment.NewLine & Environment.NewLine &
                                "Comprueba que el ASM esté accesible y que Solid Edge pueda abrirlo.",
                                "Escaneo de conjunto",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
            Else
                AppendAssemblyLog("[ASM][UI][SCAN][HINT] Marca la columna «Incluir» o selecciona varias filas y pulsa Crear DFT.")
            End If

            ShowPsmFlatPatternAuditSummary("Escaneo de conjunto", psmAuditResults.Values, showOkWhenSingle:=False)
        Catch ex As Exception
            FlushBufferedLoggerToAssemblyLog(logger)
            SetAssemblyBatchProgressCount(progressAssemblyBatch.Value, Math.Max(1, progressAssemblyBatch.Maximum), "Escaneo con errores")
            AppendAssemblyLog("[ASM][UI][SCAN][FAIL] " & ex.Message)
            MessageBox.Show(Me,
                            "No se pudo escanear el conjunto." & Environment.NewLine & Environment.NewLine & ex.Message &
                            Environment.NewLine & Environment.NewLine &
                            "Compruebe que Solid Edge 2024 esté abierto y responda. Si sigue fallando, cierre Solid Edge y vuelva a abrirlo.",
                            "Escaneo de conjunto",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning)
        Finally
            RemoveHandler logger.MessageLogged, AddressOf HandleAssemblyScanLoggerMessage
            Cursor.Current = previousCursor
            progressAssemblyBatch.Style = ProgressBarStyle.Continuous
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
        Dim selectionMode As String = Nothing
        Dim selectedPaths As List(Of String) = GetSelectedAssemblyComponentPaths(selectionMode)
        If selectedPaths.Count = 0 Then
            AppendAssemblyLog("[ASM][UI][WARN] No hay piezas PAR/PSM marcadas o seleccionadas para generar.")
            MessageBox.Show(Me,
                            "Marca la columna «Incluir» o selecciona varias filas de piezas (Ctrl+clic / Shift+clic) " &
                            "y vuelve a pulsar Crear DFT.",
                            "Creación de planos del conjunto",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information)
            Return
        End If

        AppendAssemblyLog("[ASM][UI][SELECT] modo=" & selectionMode & " piezas=" & selectedPaths.Count.ToString(CultureInfo.InvariantCulture))

        BeginMasterOutputSession("crear_dft_asm", AddressOf AppendAssemblyLog)
        Dim manualAssemblyOutputFolder As String = If(_assemblyOutputFolderSelectedManually,
                                                      If(txtAssemblyOutputFolder Is Nothing, String.Empty, txtAssemblyOutputFolder.Text.Trim()),
                                                      String.Empty)

        txtAssemblyBatchLog.Clear()
        ResetAssemblyBatchProgress()
        BeginAssemblyBatchOperation(selectedPaths.Count)
        SetAssemblyBatchBusy(True)
        SaveProjectDataFromUi(showFeedback:=False)

        Dim projectSnapshot = GetProjectDataSnapshotFromUi()
        If String.IsNullOrWhiteSpace(projectSnapshot.Pedido) AndAlso
           String.IsNullOrWhiteSpace(projectSnapshot.Proyecto) AndAlso
           String.IsNullOrWhiteSpace(projectSnapshot.Autor) Then
            AppendAssemblyLog("[ASM][BATCH][WARN] Rellena la pestaña «Datos Proyecto» (Pedido, Proyecto, Autor…) para el cajetín.")
        End If

        Dim minimumVisualAreaRatio As Double = ReadMinimumVisualAreaRatio()
        Dim successCount As Integer = 0
        Dim lastSuccessfulOutputPath As String = String.Empty
        Dim shouldNotifyWorkDone As Boolean = True

        Dim logger As New AppLogger()
        AddHandler logger.MessageLogged, AddressOf HandleAssemblyViewCreationLogProgress

        Try
            Dim engine As New ViewPlacementEngine(logger)

            For index As Integer = 0 To selectedPaths.Count - 1
                Dim modelPath As String = selectedPaths(index)
                Dim outputFolder As String = If(Not String.IsNullOrWhiteSpace(manualAssemblyOutputFolder),
                                                manualAssemblyOutputFolder,
                                                OutputPathService.BuildDefaultOutputFolder(modelPath))
                Dim logStartIndex As Integer = txtAssemblyBatchLog.TextLength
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
                AppendAssemblyLog("OpenSolidEdgeVisible=True")
                AppendAssemblyLog("")

                Dim capturedModelPath As String = modelPath
                Dim result As ViewPlacementResult = engine.GenerateDraftViewsOnly(options)

                AppendResultToLog(result, AddressOf AppendAssemblyLog)
                SavePerFileCreationLog(modelPath, outputFolder, result, ExtractAssemblyLogSegment(logStartIndex), AddressOf AppendAssemblyLog)
                CompleteAssemblyBatchItem(result.Success, result.OutputDftPath)

                If result.Success Then
                    successCount += 1
                    If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                        RegisterCreatedArtifactForCancelableOperation(result.OutputDftPath)
                        lastSuccessfulOutputPath = result.OutputDftPath
                        SetSelectedDimensionDftPaths(New String() {result.OutputDftPath})
                        SyncMetadataDftPathFromWorkspace(result.OutputDftPath)
                    End If
                    If Not String.IsNullOrWhiteSpace(result.OutputDftPath) Then
                        TryRunPostViewsPipeline(result.OutputDftPath, capturedModelPath, AddressOf AppendAssemblyLog, batchMode:=True)
                        RecoverSolidEdgeAfterAutomation(AddressOf AppendAssemblyLog)
                    End If
                End If
            Next

            AppendAssemblyLog("============================================================")
            AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture, "[ASM][BATCH][SUMMARY] OK={0} TOTAL={1}", successCount, selectedPaths.Count))
            AppendAssemblyLog(String.Format(CultureInfo.InvariantCulture, "[ASM][BATCH][TIME] Total={0}", GetAssemblyBatchElapsedText()))

            If successCount > 0 Then
                SetAssemblyBatchProgressCount(_assemblyBatchTotalItems, _assemblyBatchTotalItems, "Proceso ASM terminado")
            Else
                SetAssemblyBatchProgressCount(progressAssemblyBatch.Value, Math.Max(1, progressAssemblyBatch.Maximum), "Proceso ASM terminado con errores")
            End If
        Catch ex As OperationCanceledException
            shouldNotifyWorkDone = False
            SetAssemblyBatchProgressCount(progressAssemblyBatch.Value, Math.Max(1, progressAssemblyBatch.Maximum), "Proceso ASM detenido por el usuario")
            AppendAssemblyLog("[ASM][BATCH][STOP] " & ex.Message)
        Catch ex As Exception
            SetAssemblyBatchProgressCount(progressAssemblyBatch.Value, Math.Max(1, progressAssemblyBatch.Maximum), "Proceso ASM terminado con errores")
            AppendAssemblyLog("[ASM][BATCH][FAIL] " & ex.Message)
        Finally
            RemoveHandler logger.MessageLogged, AddressOf HandleAssemblyViewCreationLogProgress
            EndAssemblyBatchOperation()
            SetAssemblyBatchBusy(False)
            If shouldNotifyWorkDone Then
                NotifyWorkDone()
            End If
            If successCount > 0 AndAlso Not String.IsNullOrWhiteSpace(lastSuccessfulOutputPath) Then
                OpenProcessedDraft(lastSuccessfulOutputPath, AddressOf AppendAssemblyLog)
            End If
            SolidEdgeUiPolicy.TryRecoverSolidEdgeFromRot(New AppLogger(AddressOf AppendAssemblyLog))
        End Try
    End Sub

    Private Sub ConfigureAssemblyComponentGridColumns()
        If dgvAssemblyComponents Is Nothing Then Return

        dgvAssemblyComponents.Columns.Clear()
        dgvAssemblyComponents.Columns.Add(New DataGridViewCheckBoxColumn() With {
            .Name = "colInclude",
            .HeaderText = "Incluir",
            .Width = 62,
            .MinimumWidth = 62,
            .AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            .TrueValue = True,
            .FalseValue = False
        })
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {
            .Name = "colKind",
            .HeaderText = "Tipo",
            .ReadOnly = True,
            .MinimumWidth = 48,
            .FillWeight = 14.0F
        })
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {
            .Name = "colFlat",
            .HeaderText = "Flat",
            .ReadOnly = True,
            .MinimumWidth = 42,
            .FillWeight = 10.0F
        })
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {
            .Name = "colName",
            .HeaderText = "Nombre",
            .ReadOnly = True,
            .MinimumWidth = 120,
            .FillWeight = 42.0F
        })
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {
            .Name = "colLevel",
            .HeaderText = "Nivel",
            .ReadOnly = True,
            .MinimumWidth = 48,
            .FillWeight = 12.0F
        })
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {
            .Name = "colOccurrences",
            .HeaderText = "Ocurr.",
            .ReadOnly = True,
            .MinimumWidth = 52,
            .FillWeight = 14.0F
        })
        dgvAssemblyComponents.Columns.Add(New DataGridViewTextBoxColumn() With {
            .Name = "colPath",
            .HeaderText = "Ruta completa",
            .ReadOnly = True,
            .MinimumWidth = 160,
            .FillWeight = 60.0F
        })
    End Sub

    Private Sub RebuildAssemblyComponentGrid()
        dgvAssemblyComponents.Rows.Clear()

        For Each item In _assemblyComponents
            Dim flatText As String = GetAssemblyFlatPatternCellText(item)
            Dim rowIndex As Integer = dgvAssemblyComponents.Rows.Add(
                Not ShouldAutoUncheckAssemblyItem(item),
                item.Kind,
                flatText,
                If(item.Level < 0, item.DisplayName, Path.GetFileName(item.FullPath)),
                item.Level.ToString(CultureInfo.InvariantCulture),
                item.OccurrenceCount.ToString(CultureInfo.InvariantCulture),
                item.FullPath)

            Dim row As DataGridViewRow = dgvAssemblyComponents.Rows(rowIndex)
            row.Tag = item

            If item.Level < 0 Then
                row.DefaultCellStyle.Font = New Font(dgvAssemblyComponents.Font, FontStyle.Bold)
            ElseIf String.Equals(item.Kind, "PSM", StringComparison.OrdinalIgnoreCase) AndAlso
                   item.HasFlatPattern.HasValue AndAlso Not item.HasFlatPattern.Value Then
                row.DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 238)
            End If
        Next

        UpdateAssemblyBatchSummary()
    End Sub

    Private Function GetSelectedAssemblyComponentPaths(Optional ByRef selectionMode As String = Nothing) As List(Of String)
        Dim selected As New List(Of String)()
        selectionMode = "incluir"

        Dim highlightedRows = dgvAssemblyComponents.SelectedRows.
            Cast(Of DataGridViewRow)().
            Where(Function(row) row IsNot Nothing AndAlso Not row.IsNewRow).
            ToList()

        If highlightedRows.Count > 1 Then
            selectionMode = "filas"
            For Each row In highlightedRows
                TryAddAssemblyPiecePath(selected, row)
            Next
            Return selected
        End If

        For Each row As DataGridViewRow In dgvAssemblyComponents.Rows
            If row Is Nothing OrElse row.IsNewRow Then Continue For
            If Not Convert.ToBoolean(If(row.Cells("colInclude").Value, False)) Then Continue For
            TryAddAssemblyPiecePath(selected, row)
        Next

        Return selected
    End Function

    Private Sub TryAddAssemblyPiecePath(target As List(Of String), row As DataGridViewRow)
        If target Is Nothing OrElse row Is Nothing Then Return

        Dim item As AssemblyComponentItem = TryCast(row.Tag, AssemblyComponentItem)
        If Not IsAssemblyBatchPieceItem(item) Then Return

        If Not target.Contains(item.FullPath, StringComparer.OrdinalIgnoreCase) Then
            target.Add(item.FullPath)
        End If
    End Sub

    Private Shared Function IsAssemblyBatchPieceItem(item As AssemblyComponentItem) As Boolean
        If item Is Nothing OrElse item.Level < 0 Then Return False
        If String.IsNullOrWhiteSpace(item.FullPath) OrElse Not File.Exists(item.FullPath) Then Return False
        If String.Equals(item.Kind, "ASM", StringComparison.OrdinalIgnoreCase) Then Return False
        Return String.Equals(item.Kind, "PAR", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(item.Kind, "PSM", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function IsPsmModelPath(filePath As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(filePath) AndAlso
               String.Equals(IO.Path.GetExtension(filePath.Trim()), ".psm", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function GetAssemblyFlatPatternCellText(item As AssemblyComponentItem) As String
        If item Is Nothing OrElse Not String.Equals(item.Kind, "PSM", StringComparison.OrdinalIgnoreCase) Then Return ""
        If Not item.HasFlatPattern.HasValue Then Return "?"
        Return If(item.HasFlatPattern.Value, "Sí", "No")
    End Function

    Private Async Function AuditPsmFlatPatternPathsAsync(paths As IEnumerable(Of String),
                                                         logger As AppLogger,
                                                         progress As Action(Of Integer, Integer, String)) As Task(Of Dictionary(Of String, PsmFlatPatternCheckResult))
        Return Await StaComInvoker.Run(
            Function() PsmFlatPatternAuditService.CheckDistinctPsmFiles(paths, False, logger, progress)).ConfigureAwait(False)
    End Function

    Private Shared Sub ApplyPsmFlatPatternResultsToAssemblyItems(items As IEnumerable(Of AssemblyComponentItem),
                                                                  results As Dictionary(Of String, PsmFlatPatternCheckResult))
        If items Is Nothing OrElse results Is Nothing Then Return

        For Each item In items
            If item Is Nothing OrElse Not String.Equals(item.Kind, "PSM", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim match As PsmFlatPatternCheckResult = FindPsmFlatPatternResult(results, item.FullPath)
            If match IsNot Nothing AndAlso match.Checked Then
                item.HasFlatPattern = match.HasFlatPattern
            End If
        Next
    End Sub

    Private Shared Sub ApplyPsmFlatPatternResultsToLaserPieces(pieces As IEnumerable(Of LaserCutPieceInfo),
                                                               results As Dictionary(Of String, PsmFlatPatternCheckResult))
        If pieces Is Nothing OrElse results Is Nothing Then Return

        For Each piece In pieces
            If piece Is Nothing OrElse Not IsPsmModelPath(piece.FilePath) Then Continue For
            Dim match As PsmFlatPatternCheckResult = FindPsmFlatPatternResult(results, piece.FilePath)
            If match IsNot Nothing AndAlso match.Checked Then
                piece.HasFlatPattern = match.HasFlatPattern
            End If
        Next
    End Sub

    Private Shared Function FindPsmFlatPatternResult(results As Dictionary(Of String, PsmFlatPatternCheckResult),
                                                     filePath As String) As PsmFlatPatternCheckResult
        If results Is Nothing OrElse String.IsNullOrWhiteSpace(filePath) Then Return Nothing

        Dim normalized As String = filePath.Trim()
        Try
            normalized = Path.GetFullPath(normalized)
        Catch
        End Try

        Dim direct As PsmFlatPatternCheckResult = Nothing
        If results.TryGetValue(normalized, direct) Then Return direct

        For Each pair In results
            If pair.Value Is Nothing Then Continue For
            If String.Equals(pair.Key, filePath, StringComparison.OrdinalIgnoreCase) Then Return pair.Value
            Try
                If String.Equals(Path.GetFullPath(pair.Key), normalized, StringComparison.OrdinalIgnoreCase) Then Return pair.Value
            Catch
            End Try
        Next

        Return Nothing
    End Function

    Private Sub NotifyPsmFlatPatternStatus(paths As IEnumerable(Of String),
                                           contextTitle As String,
                                           showOkWhenSingle As Boolean,
                                           logAction As Action(Of String))
        If paths Is Nothing Then Return

        Dim psmPaths = paths.Where(Function(p) IsPsmModelPath(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        If psmPaths.Count = 0 Then Return

        Dim capturedLog As Action(Of String) = logAction
        Dim logger As New AppLogger(
            Sub(msg)
                If capturedLog Is Nothing Then Return
                RunOnUiThread(Sub() capturedLog(msg))
            End Sub)

        Dim previousCursor As Cursor = Cursor.Current
        Try
            Cursor.Current = Cursors.WaitCursor
            Dim results = StaComInvoker.RunSynchronously(
                Function() PsmFlatPatternAuditService.CheckDistinctPsmFiles(psmPaths, False, logger, Nothing))
            ShowPsmFlatPatternAuditSummary(contextTitle, results.Values, showOkWhenSingle)
        Finally
            Cursor.Current = previousCursor
        End Try
    End Sub

    Private Sub ShowPsmFlatPatternAuditSummary(contextTitle As String,
                                               results As IEnumerable(Of PsmFlatPatternCheckResult),
                                               showOkWhenSingle As Boolean)
        If results Is Nothing Then Return

        Dim checked = results.Where(Function(r) r IsNot Nothing AndAlso r.Checked).ToList()
        Dim failed = results.Where(Function(r) r IsNot Nothing AndAlso Not r.Checked).ToList()
        If checked.Count = 0 AndAlso failed.Count = 0 Then Return

        If checked.Count = 1 AndAlso showOkWhenSingle Then
            Dim singleResult = checked(0)
            If singleResult.HasFlatPattern Then
                MessageBox.Show(Me,
                                "El PSM «" & singleResult.FileName & "» tiene desarrollo flat generado." &
                                Environment.NewLine & Environment.NewLine &
                                "Modelos de desarrollo: " & singleResult.FlatPatternCount.ToString(CultureInfo.InvariantCulture),
                                contextTitle,
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information)
            Else
                MessageBox.Show(Me,
                                "El PSM «" & singleResult.FileName & "» NO tiene desarrollo flat." &
                                Environment.NewLine & Environment.NewLine &
                                "Abra la pieza en Solid Edge y genere el desarrollo (flat pattern) antes de planos o corte láser.",
                                contextTitle,
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
            End If
            Return
        End If

        Dim withFlat = checked.Where(Function(r) r.HasFlatPattern).ToList()
        Dim missing = checked.Where(Function(r) Not r.HasFlatPattern).ToList()

        Dim body As New StringBuilder()
        body.AppendLine("Revisión de desarrollo flat en piezas PSM:")
        body.AppendLine("Con desarrollo: " & withFlat.Count.ToString(CultureInfo.InvariantCulture) &
                        " / " & checked.Count.ToString(CultureInfo.InvariantCulture))

        If missing.Count > 0 Then
            body.AppendLine()
            body.AppendLine("SIN desarrollo flat:")
            For Each item In missing.Take(25)
                body.AppendLine(" • " & item.FileName)
            Next
            If missing.Count > 25 Then
                body.AppendLine(" • ... y " & (missing.Count - 25).ToString(CultureInfo.InvariantCulture) & " más")
            End If
            body.AppendLine()
            body.AppendLine("Genere el desarrollo en Solid Edge para esas piezas antes de continuar.")
        End If

        If failed.Count > 0 Then
            body.AppendLine()
            body.AppendLine("No se pudieron comprobar " & failed.Count.ToString(CultureInfo.InvariantCulture) & " PSM.")
        End If

        Dim icon As MessageBoxIcon = If(missing.Count > 0 OrElse failed.Count > 0, MessageBoxIcon.Warning, MessageBoxIcon.Information)
        MessageBox.Show(Me, body.ToString().TrimEnd(), contextTitle, MessageBoxButtons.OK, icon)
    End Sub

    Private Sub ReportLaserFlatAuditProgress(processed As Integer, total As Integer, detail As String)
        RunOnUiThread(
            Sub()
                SetLaserProgressCount(processed, Math.Max(1, total), "Flat PSM: " & If(detail, ""))
                PumpUiDuringCom()
            End Sub)
    End Sub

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
        If _assemblyComponents Is Nothing OrElse _assemblyComponents.Count = 0 Then
            lblAssemblyBatchSummary.Text = "Sin escanear — pulsa «Escanear ASM» para listar piezas del conjunto."
            If btnAssemblyCreateSelected IsNot Nothing Then
                btnAssemblyCreateSelected.Text = "Crear DFT de seleccionados"
            End If
            Return
        End If

        Dim total As Integer = _assemblyComponents.Count
        Dim asmCount As Integer = _assemblyComponents.Where(Function(item) String.Equals(item.Kind, "ASM", StringComparison.OrdinalIgnoreCase)).Count()
        Dim parCount As Integer = _assemblyComponents.Where(Function(item) String.Equals(item.Kind, "PAR", StringComparison.OrdinalIgnoreCase)).Count()
        Dim psmCount As Integer = _assemblyComponents.Where(Function(item) String.Equals(item.Kind, "PSM", StringComparison.OrdinalIgnoreCase)).Count()
        Dim psmMissingFlat As Integer = _assemblyComponents.Where(
            Function(item) String.Equals(item.Kind, "PSM", StringComparison.OrdinalIgnoreCase) AndAlso
                           item.HasFlatPattern.HasValue AndAlso Not item.HasFlatPattern.Value).Count()
        Dim selectedCount As Integer = 0

        For Each row As DataGridViewRow In dgvAssemblyComponents.Rows
            If row.IsNewRow Then Continue For
            If Convert.ToBoolean(If(row.Cells("colInclude").Value, False)) Then
                selectedCount += 1
            End If
        Next

        lblAssemblyBatchSummary.Text = String.Format(CultureInfo.InvariantCulture,
                                                     "Total={0} | Incluidos={1} | Filas resaltadas={2} | ASM={3} | PAR={4} | PSM={5} | PSM sin flat={6} | Subconjuntos extra={7}",
                                                     total,
                                                     selectedCount,
                                                     dgvAssemblyComponents.SelectedRows.Count,
                                                     asmCount,
                                                     parCount,
                                                     psmCount,
                                                     psmMissingFlat,
                                                     If(lstAssemblyExtraAsmPaths Is Nothing, 0, lstAssemblyExtraAsmPaths.Items.Count))
        If btnAssemblyCreateSelected IsNot Nothing Then
            If dgvAssemblyComponents.SelectedRows.Count > 1 Then
                btnAssemblyCreateSelected.Text = "Crear DFT de " & dgvAssemblyComponents.SelectedRows.Count.ToString(CultureInfo.InvariantCulture) & " filas"
            Else
                btnAssemblyCreateSelected.Text = "Crear DFT de seleccionados (" & selectedCount.ToString(CultureInfo.InvariantCulture) & ")"
            End If
        End If
    End Sub

    Private Sub dgvAssemblyComponents_CellContentClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        If Not String.Equals(dgvAssemblyComponents.Columns(e.ColumnIndex).Name, "colInclude", StringComparison.OrdinalIgnoreCase) Then Return

        dgvAssemblyComponents.CommitEdit(DataGridViewDataErrorContexts.Commit)
        dgvAssemblyComponents.EndEdit()
    End Sub

    Private Sub dgvAssemblyComponents_SelectionChanged(sender As Object, e As EventArgs)
        UpdateAssemblyBatchSummary()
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
        _assemblyBatchProgressUseCount = False
        progressAssemblyBatch.Style = ProgressBarStyle.Continuous
        progressAssemblyBatch.Minimum = 0
        progressAssemblyBatch.Maximum = 100
        progressAssemblyBatch.Value = 0
        lblAssemblyBatchStatus.Text = "Preparado"
    End Sub

    Private Sub ConfigureAssemblyProgressBarForCount(total As Integer)
        progressAssemblyBatch.Style = ProgressBarStyle.Continuous
        progressAssemblyBatch.Minimum = 0
        progressAssemblyBatch.Maximum = Math.Max(1, total)
    End Sub

    Private Sub SetAssemblyBatchProgressCount(current As Integer, total As Integer, statusText As String)
        _assemblyBatchProgressUseCount = True
        ConfigureAssemblyProgressBarForCount(total)
        progressAssemblyBatch.Value = Math.Min(Math.Max(0, current), progressAssemblyBatch.Maximum)
        _assemblyBatchStatusBaseText = statusText
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub ReportAssemblyScanProgress(processed As Integer, total As Integer, detail As String)
        RunOnUiThread(
            Sub()
                Dim safeTotal As Integer = Math.Max(1, total)
                Dim statusText As String = String.Format(CultureInfo.InvariantCulture,
                                                         "Escaneando {0}/{1} objetos",
                                                         Math.Min(processed, safeTotal),
                                                         safeTotal)
                If Not String.IsNullOrWhiteSpace(detail) Then
                    statusText &= " — " & detail
                End If
                SetAssemblyBatchProgressCount(processed, safeTotal, statusText)
            End Sub)
    End Sub

    Private Sub ReportAssemblyFlatAuditProgress(processed As Integer, total As Integer, detail As String)
        RunOnUiThread(
            Sub()
                Dim safeTotal As Integer = Math.Max(1, total)
                Dim statusText As String = String.Format(CultureInfo.InvariantCulture,
                                                         "Comprobando flat PSM {0}/{1}",
                                                         Math.Min(processed, safeTotal),
                                                         safeTotal)
                If Not String.IsNullOrWhiteSpace(detail) Then
                    statusText &= " — " & detail
                End If
                SetAssemblyBatchProgressCount(processed, safeTotal, statusText)
            End Sub)
    End Sub

    Private Sub HandleAssemblyScanLoggerMessage(message As String)
        If String.IsNullOrWhiteSpace(message) Then Return
        RunOnUiThread(Sub() AppendAssemblyLog(message))
    End Sub

    Private Sub BeginAssemblyBatchOperation(totalItems As Integer)
        ActivatePendingCancelableOperationIfAny()
        _assemblyBatchCurrentIndex = 0
        _assemblyBatchTotalItems = Math.Max(0, totalItems)
        _assemblyBatchCurrentItemName = String.Empty
        _assemblyBatchOperationStopwatch = Stopwatch.StartNew()
        _assemblyBatchItemStopwatch = Nothing
        _assemblyBatchUiTimer.Start()
        _assemblyBatchStatusBaseText = "Preparando lote ASM"
        _assemblyBatchProgressUseCount = True
        ConfigureAssemblyProgressBarForCount(_assemblyBatchTotalItems)
        progressAssemblyBatch.Value = 0
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub BeginAssemblyBatchItem(currentIndex As Integer, totalItems As Integer, modelPath As String)
        ThrowIfCancelableStopRequested()
        _assemblyBatchCurrentIndex = Math.Max(0, currentIndex)
        _assemblyBatchTotalItems = Math.Max(_assemblyBatchTotalItems, totalItems)
        _assemblyBatchCurrentItemName = Path.GetFileName(modelPath)
        If _assemblyBatchItemStopwatch Is Nothing Then
            _assemblyBatchItemStopwatch = Stopwatch.StartNew()
        Else
            _assemblyBatchItemStopwatch.Restart()
        End If

        SetAssemblyBatchProgressCount(_assemblyBatchCurrentIndex - 1,
                                      _assemblyBatchTotalItems,
                                      String.Format(CultureInfo.InvariantCulture, "Procesando pieza {0}/{1}", _assemblyBatchCurrentIndex, _assemblyBatchTotalItems))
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
        If _assemblyBatchProgressUseCount AndAlso _assemblyBatchTotalItems > 0 Then
            SetAssemblyBatchProgressCount(_assemblyBatchCurrentIndex,
                                          _assemblyBatchTotalItems,
                                          String.Format(CultureInfo.InvariantCulture, "Pieza {0}/{1} completada", _assemblyBatchCurrentIndex, _assemblyBatchTotalItems))
        Else
            UpdateAssemblyBatchStatusLabel()
        End If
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
        CompleteCancelableOperationIfActive()
    End Sub

    Private Sub HandleAssemblyBatchUiTimerTick(sender As Object, e As EventArgs)
        UpdateAssemblyBatchStatusLabel()
    End Sub

    Private Sub SetAssemblyBatchStatus(statusText As String, progressValue As Integer)
        _assemblyBatchStatusBaseText = statusText
        If Not _assemblyBatchProgressUseCount Then
            progressAssemblyBatch.Style = ProgressBarStyle.Continuous
            progressAssemblyBatch.Maximum = 100
            progressAssemblyBatch.Value = Math.Max(progressAssemblyBatch.Minimum, Math.Min(progressAssemblyBatch.Maximum, progressValue))
        End If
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
        If InvokeRequired Then
            BeginInvoke(New Action(Of String)(AddressOf HandleAssemblyViewCreationLogProgress), message)
            Return
        End If

        If _assemblyBatchProgressUseCount Then
            If message.StartsWith("[SE][CONNECT][TRY]", StringComparison.OrdinalIgnoreCase) Then
                _assemblyBatchStatusBaseText = String.Format(CultureInfo.InvariantCulture,
                                                             "Pieza {0}/{1} — Conectando Solid Edge",
                                                             _assemblyBatchCurrentIndex,
                                                             Math.Max(1, _assemblyBatchTotalItems))
            ElseIf message.StartsWith("[DFT][CREATE_FROM_TEMPLATE][TRY]", StringComparison.OrdinalIgnoreCase) Then
                _assemblyBatchStatusBaseText = String.Format(CultureInfo.InvariantCulture,
                                                             "Pieza {0}/{1} — Creando DFT",
                                                             _assemblyBatchCurrentIndex,
                                                             Math.Max(1, _assemblyBatchTotalItems))
            ElseIf message.StartsWith("[VIEW][BASE][TRY]", StringComparison.OrdinalIgnoreCase) OrElse
                   message.StartsWith("[VIEW][FOLD][ENTER]", StringComparison.OrdinalIgnoreCase) Then
                _assemblyBatchStatusBaseText = String.Format(CultureInfo.InvariantCulture,
                                                             "Pieza {0}/{1} — Insertando vistas",
                                                             _assemblyBatchCurrentIndex,
                                                             Math.Max(1, _assemblyBatchTotalItems))
            ElseIf message.StartsWith("[PARTSLIST][ENTER]", StringComparison.OrdinalIgnoreCase) Then
                _assemblyBatchStatusBaseText = String.Format(CultureInfo.InvariantCulture,
                                                             "Pieza {0}/{1} — Part List / zonas",
                                                             _assemblyBatchCurrentIndex,
                                                             Math.Max(1, _assemblyBatchTotalItems))
            ElseIf message.StartsWith("[VIEWLAYOUT][ENTER] Optimize layout in free template area", StringComparison.OrdinalIgnoreCase) Then
                _assemblyBatchStatusBaseText = String.Format(CultureInfo.InvariantCulture,
                                                             "Pieza {0}/{1} — Optimizando layout",
                                                             _assemblyBatchCurrentIndex,
                                                             Math.Max(1, _assemblyBatchTotalItems))
            ElseIf message.StartsWith("[DFT][SAVE][TRY]", StringComparison.OrdinalIgnoreCase) Then
                _assemblyBatchStatusBaseText = String.Format(CultureInfo.InvariantCulture,
                                                             "Pieza {0}/{1} — Guardando DFT",
                                                             _assemblyBatchCurrentIndex,
                                                             Math.Max(1, _assemblyBatchTotalItems))
            Else
                Return
            End If
            UpdateAssemblyBatchStatusLabel()
            Return
        End If

        If progressAssemblyBatch Is Nothing Then Return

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
End Class
