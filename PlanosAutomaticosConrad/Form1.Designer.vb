<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()> _
Partial Class Form1
    Inherits System.Windows.Forms.Form

    <System.Diagnostics.DebuggerNonUserCode()> _
    Protected Overrides Sub Dispose(ByVal disposing As Boolean)
        Try
            If disposing AndAlso components IsNot Nothing Then
                components.Dispose()
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    Private components As System.ComponentModel.IContainer

    <System.Diagnostics.DebuggerStepThrough()> _
    Private Sub InitializeComponent()
        Me.tabMain = New System.Windows.Forms.TabControl()
        Me.tabSingleDraft = New System.Windows.Forms.TabPage()
        Me.txtConnectionLog = New System.Windows.Forms.RichTextBox()
        Me.progressMain = New System.Windows.Forms.ProgressBar()
        Me.lblProgressStatus = New System.Windows.Forms.Label()
        Me.btnCreateEmptyDft = New System.Windows.Forms.Button()
        Me.txtDraftOutputPreview = New System.Windows.Forms.TextBox()
        Me.lblDraftPreview = New System.Windows.Forms.Label()
        Me.btnSelectOutputFolder = New System.Windows.Forms.Button()
        Me.txtOutputFolder = New System.Windows.Forms.TextBox()
        Me.lblOutputFolder = New System.Windows.Forms.Label()
        Me.lstSelectedModels = New System.Windows.Forms.ListBox()
        Me.btnSelectModel = New System.Windows.Forms.Button()
        Me.txtModelPath = New System.Windows.Forms.TextBox()
        Me.lblModelPath = New System.Windows.Forms.Label()
        Me.tabAssemblyBatch = New System.Windows.Forms.TabPage()
        Me.tabMetadata = New System.Windows.Forms.TabPage()
        Me.tabDimensioning = New System.Windows.Forms.TabPage()
        Me.txtDimensionLog = New System.Windows.Forms.RichTextBox()
        Me.btnRunDimPatternRecommended = New System.Windows.Forms.Button()
        Me.btnRunDimCoreMultiWindow = New System.Windows.Forms.Button()
        Me.btnRunDimCoreRecommended = New System.Windows.Forms.Button()
        Me.btnRunDimensioningV2Recovered = New System.Windows.Forms.Button()
        Me.btnRunAnchorPointLab = New System.Windows.Forms.Button()
        Me.btnRunAdboProbe = New System.Windows.Forms.Button()
        Me.btnRunDimensioningV2 = New System.Windows.Forms.Button()
        Me.btnSelectDimensionDft = New System.Windows.Forms.Button()
        Me.txtDimensionDftPath = New System.Windows.Forms.TextBox()
        Me.lblDimensionDftPath = New System.Windows.Forms.Label()
        Me.tabConfiguration = New System.Windows.Forms.TabPage()
        Me.btnTestSolidEdgeConnection = New System.Windows.Forms.Button()
        Me.txtMinimumVisualAreaRatio = New System.Windows.Forms.TextBox()
        Me.lblMinimumVisualAreaRatio = New System.Windows.Forms.Label()
        Me.txtCleanTemplateDftPath = New System.Windows.Forms.TextBox()
        Me.lblCleanTemplate = New System.Windows.Forms.Label()
        Me.btnSelectTemplate = New System.Windows.Forms.Button()
        Me.txtTemplateDftPath = New System.Windows.Forms.TextBox()
        Me.lblTemplatePath = New System.Windows.Forms.Label()
        Me.tabMain.SuspendLayout()
        Me.tabSingleDraft.SuspendLayout()
        Me.tabDimensioning.SuspendLayout()
        Me.tabConfiguration.SuspendLayout()
        Me.SuspendLayout()
        '
        'tabMain
        '
        Me.tabMain.Anchor = CType((((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom) _
            Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.tabMain.Controls.Add(Me.tabSingleDraft)
        Me.tabMain.Controls.Add(Me.tabAssemblyBatch)
        Me.tabMain.Controls.Add(Me.tabMetadata)
        Me.tabMain.Controls.Add(Me.tabDimensioning)
        Me.tabMain.Controls.Add(Me.tabConfiguration)
        Me.tabMain.Location = New System.Drawing.Point(12, 12)
        Me.tabMain.Name = "tabMain"
        Me.tabMain.SelectedIndex = 0
        Me.tabMain.Size = New System.Drawing.Size(860, 568)
        Me.tabMain.TabIndex = 0
        '
        'tabSingleDraft
        '
        Me.tabSingleDraft.Controls.Add(Me.txtConnectionLog)
        Me.tabSingleDraft.Controls.Add(Me.progressMain)
        Me.tabSingleDraft.Controls.Add(Me.lblProgressStatus)
        Me.tabSingleDraft.Controls.Add(Me.btnCreateEmptyDft)
        Me.tabSingleDraft.Controls.Add(Me.txtDraftOutputPreview)
        Me.tabSingleDraft.Controls.Add(Me.lblDraftPreview)
        Me.tabSingleDraft.Controls.Add(Me.btnSelectOutputFolder)
        Me.tabSingleDraft.Controls.Add(Me.txtOutputFolder)
        Me.tabSingleDraft.Controls.Add(Me.lblOutputFolder)
        Me.tabSingleDraft.Controls.Add(Me.lstSelectedModels)
        Me.tabSingleDraft.Controls.Add(Me.btnSelectModel)
        Me.tabSingleDraft.Controls.Add(Me.txtModelPath)
        Me.tabSingleDraft.Controls.Add(Me.lblModelPath)
        Me.tabSingleDraft.Location = New System.Drawing.Point(4, 22)
        Me.tabSingleDraft.Name = "tabSingleDraft"
        Me.tabSingleDraft.Padding = New System.Windows.Forms.Padding(3)
        Me.tabSingleDraft.Size = New System.Drawing.Size(852, 542)
        Me.tabSingleDraft.TabIndex = 0
        Me.tabSingleDraft.Text = "Creación DFT's de piezas y asm individuales"
        Me.tabSingleDraft.UseVisualStyleBackColor = True
        '
        'txtConnectionLog
        '
        Me.txtConnectionLog.Anchor = CType((((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom) _
            Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtConnectionLog.Location = New System.Drawing.Point(12, 264)
        Me.txtConnectionLog.Name = "txtConnectionLog"
        Me.txtConnectionLog.ReadOnly = True
        Me.txtConnectionLog.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical
        Me.txtConnectionLog.Size = New System.Drawing.Size(828, 266)
        Me.txtConnectionLog.TabIndex = 12
        Me.txtConnectionLog.Text = ""
        '
        'progressMain
        '
        Me.progressMain.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.progressMain.Location = New System.Drawing.Point(12, 241)
        Me.progressMain.Maximum = 100
        Me.progressMain.Minimum = 0
        Me.progressMain.Name = "progressMain"
        Me.progressMain.Size = New System.Drawing.Size(828, 18)
        Me.progressMain.TabIndex = 11
        Me.progressMain.Value = 0
        '
        'lblProgressStatus
        '
        Me.lblProgressStatus.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.lblProgressStatus.Location = New System.Drawing.Point(12, 220)
        Me.lblProgressStatus.Name = "lblProgressStatus"
        Me.lblProgressStatus.Size = New System.Drawing.Size(828, 18)
        Me.lblProgressStatus.TabIndex = 10
        Me.lblProgressStatus.Text = "Preparado"
        '
        'btnCreateEmptyDft
        '
        Me.btnCreateEmptyDft.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnCreateEmptyDft.Location = New System.Drawing.Point(12, 197)
        Me.btnCreateEmptyDft.Name = "btnCreateEmptyDft"
        Me.btnCreateEmptyDft.Size = New System.Drawing.Size(828, 30)
        Me.btnCreateEmptyDft.TabIndex = 9
        Me.btnCreateEmptyDft.Text = "Crear DFT con vistas optimizadas"
        Me.btnCreateEmptyDft.UseVisualStyleBackColor = True
        '
        'txtDraftOutputPreview
        '
        Me.txtDraftOutputPreview.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtDraftOutputPreview.BackColor = System.Drawing.SystemColors.ControlLight
        Me.txtDraftOutputPreview.Location = New System.Drawing.Point(142, 172)
        Me.txtDraftOutputPreview.Name = "txtDraftOutputPreview"
        Me.txtDraftOutputPreview.ReadOnly = True
        Me.txtDraftOutputPreview.Size = New System.Drawing.Size(698, 20)
        Me.txtDraftOutputPreview.TabIndex = 8
        '
        'lblDraftPreview
        '
        Me.lblDraftPreview.AutoSize = True
        Me.lblDraftPreview.Location = New System.Drawing.Point(12, 175)
        Me.lblDraftPreview.Name = "lblDraftPreview"
        Me.lblDraftPreview.Size = New System.Drawing.Size(93, 13)
        Me.lblDraftPreview.TabIndex = 7
        Me.lblDraftPreview.Text = "Futuro DFT seguro"
        '
        'btnSelectOutputFolder
        '
        Me.btnSelectOutputFolder.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnSelectOutputFolder.Location = New System.Drawing.Point(765, 145)
        Me.btnSelectOutputFolder.Name = "btnSelectOutputFolder"
        Me.btnSelectOutputFolder.Size = New System.Drawing.Size(75, 23)
        Me.btnSelectOutputFolder.TabIndex = 6
        Me.btnSelectOutputFolder.Text = "Seleccionar"
        Me.btnSelectOutputFolder.UseVisualStyleBackColor = True
        '
        'txtOutputFolder
        '
        Me.txtOutputFolder.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtOutputFolder.Location = New System.Drawing.Point(142, 147)
        Me.txtOutputFolder.Name = "txtOutputFolder"
        Me.txtOutputFolder.Size = New System.Drawing.Size(617, 20)
        Me.txtOutputFolder.TabIndex = 5
        '
        'lblOutputFolder
        '
        Me.lblOutputFolder.AutoSize = True
        Me.lblOutputFolder.Location = New System.Drawing.Point(12, 150)
        Me.lblOutputFolder.Name = "lblOutputFolder"
        Me.lblOutputFolder.Size = New System.Drawing.Size(86, 13)
        Me.lblOutputFolder.TabIndex = 4
        Me.lblOutputFolder.Text = "Carpeta de salida"
        '
        'lstSelectedModels
        '
        Me.lstSelectedModels.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.lstSelectedModels.IntegralHeight = False
        Me.lstSelectedModels.FormattingEnabled = True
        Me.lstSelectedModels.Location = New System.Drawing.Point(142, 33)
        Me.lstSelectedModels.Name = "lstSelectedModels"
        Me.lstSelectedModels.Size = New System.Drawing.Size(698, 110)
        Me.lstSelectedModels.TabIndex = 3
        '
        'btnSelectModel
        '
        Me.btnSelectModel.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnSelectModel.Location = New System.Drawing.Point(765, 6)
        Me.btnSelectModel.Name = "btnSelectModel"
        Me.btnSelectModel.Size = New System.Drawing.Size(75, 23)
        Me.btnSelectModel.TabIndex = 2
        Me.btnSelectModel.Text = "Seleccionar"
        Me.btnSelectModel.UseVisualStyleBackColor = True
        '
        'txtModelPath
        '
        Me.txtModelPath.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtModelPath.Location = New System.Drawing.Point(142, 7)
        Me.txtModelPath.Name = "txtModelPath"
        Me.txtModelPath.Size = New System.Drawing.Size(617, 20)
        Me.txtModelPath.TabIndex = 1
        '
        'lblModelPath
        '
        Me.lblModelPath.AutoSize = True
        Me.lblModelPath.Location = New System.Drawing.Point(12, 10)
        Me.lblModelPath.Name = "lblModelPath"
        Me.lblModelPath.Size = New System.Drawing.Size(64, 13)
        Me.lblModelPath.TabIndex = 0
        Me.lblModelPath.Text = "Modelo SE"
        '
        'tabAssemblyBatch
        '
        Me.tabAssemblyBatch.Location = New System.Drawing.Point(4, 22)
        Me.tabAssemblyBatch.Name = "tabAssemblyBatch"
        Me.tabAssemblyBatch.Padding = New System.Windows.Forms.Padding(3)
        Me.tabAssemblyBatch.Size = New System.Drawing.Size(852, 542)
        Me.tabAssemblyBatch.TabIndex = 1
        Me.tabAssemblyBatch.Text = "Creación de TODAS las piezas de un conjunto o subconjunto"
        Me.tabAssemblyBatch.UseVisualStyleBackColor = True
        '
        'tabMetadata
        '
        Me.tabMetadata.Location = New System.Drawing.Point(4, 22)
        Me.tabMetadata.Name = "tabMetadata"
        Me.tabMetadata.Padding = New System.Windows.Forms.Padding(3)
        Me.tabMetadata.Size = New System.Drawing.Size(852, 542)
        Me.tabMetadata.TabIndex = 2
        Me.tabMetadata.Text = "Metadatos de Cajetín y del Part List"
        Me.tabMetadata.UseVisualStyleBackColor = True
        '
        'tabDimensioning
        '
        Me.tabDimensioning.Controls.Add(Me.txtDimensionLog)
        Me.tabDimensioning.Controls.Add(Me.btnRunDimPatternRecommended)
        Me.tabDimensioning.Controls.Add(Me.btnSelectDimensionDft)
        Me.tabDimensioning.Controls.Add(Me.txtDimensionDftPath)
        Me.tabDimensioning.Controls.Add(Me.lblDimensionDftPath)
        Me.tabDimensioning.Location = New System.Drawing.Point(4, 22)
        Me.tabDimensioning.Name = "tabDimensioning"
        Me.tabDimensioning.Padding = New System.Windows.Forms.Padding(3)
        Me.tabDimensioning.Size = New System.Drawing.Size(852, 542)
        Me.tabDimensioning.TabIndex = 3
        Me.tabDimensioning.Text = "Acotación"
        Me.tabDimensioning.UseVisualStyleBackColor = True
        '
        'txtDimensionLog
        '
        Me.txtDimensionLog.Anchor = CType((((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom) _
            Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtDimensionLog.Location = New System.Drawing.Point(12, 75)
        Me.txtDimensionLog.Name = "txtDimensionLog"
        Me.txtDimensionLog.ReadOnly = True
        Me.txtDimensionLog.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical
        Me.txtDimensionLog.Size = New System.Drawing.Size(828, 419)
        Me.txtDimensionLog.TabIndex = 10
        Me.txtDimensionLog.Text = ""
        '
        'btnRunDimPatternRecommended
        '
        Me.btnRunDimPatternRecommended.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnRunDimPatternRecommended.Location = New System.Drawing.Point(12, 39)
        Me.btnRunDimPatternRecommended.Name = "btnRunDimPatternRecommended"
        Me.btnRunDimPatternRecommended.Size = New System.Drawing.Size(828, 30)
        Me.btnRunDimPatternRecommended.TabIndex = 4
        Me.btnRunDimPatternRecommended.Text = "Acotar plano recomendado - DimPattern V3"
        Me.btnRunDimPatternRecommended.UseVisualStyleBackColor = True
        '
        'btnRunDimCoreMultiWindow
        '
        Me.btnRunDimCoreMultiWindow.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnRunDimCoreMultiWindow.Location = New System.Drawing.Point(12, 167)
        Me.btnRunDimCoreMultiWindow.Name = "btnRunDimCoreMultiWindow"
        Me.btnRunDimCoreMultiWindow.Size = New System.Drawing.Size(828, 30)
        Me.btnRunDimCoreMultiWindow.TabIndex = 5
        Me.btnRunDimCoreMultiWindow.Text = "LAB - DimCore multivista (no usar final)"
        Me.btnRunDimCoreMultiWindow.UseVisualStyleBackColor = True
        '
        'btnRunDimCoreRecommended
        '
        Me.btnRunDimCoreRecommended.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnRunDimCoreRecommended.Location = New System.Drawing.Point(12, 131)
        Me.btnRunDimCoreRecommended.Name = "btnRunDimCoreRecommended"
        Me.btnRunDimCoreRecommended.Size = New System.Drawing.Size(828, 30)
        Me.btnRunDimCoreRecommended.TabIndex = 3
        Me.btnRunDimCoreRecommended.Text = "LAB - DimCore exteriores"
        Me.btnRunDimCoreRecommended.UseVisualStyleBackColor = True
        '
        'btnRunDimensioningV2Recovered
        '
        Me.btnRunDimensioningV2Recovered.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnRunDimensioningV2Recovered.Location = New System.Drawing.Point(12, 239)
        Me.btnRunDimensioningV2Recovered.Name = "btnRunDimensioningV2Recovered"
        Me.btnRunDimensioningV2Recovered.Size = New System.Drawing.Size(828, 30)
        Me.btnRunDimensioningV2Recovered.TabIndex = 7
        Me.btnRunDimensioningV2Recovered.Text = "LAB - V2 recovered"
        Me.btnRunDimensioningV2Recovered.UseVisualStyleBackColor = True
        '
        'btnRunAnchorPointLab
        '
        Me.btnRunAnchorPointLab.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnRunAnchorPointLab.Location = New System.Drawing.Point(12, 275)
        Me.btnRunAnchorPointLab.Name = "btnRunAnchorPointLab"
        Me.btnRunAnchorPointLab.Size = New System.Drawing.Size(828, 30)
        Me.btnRunAnchorPointLab.TabIndex = 8
        Me.btnRunAnchorPointLab.Text = "LAB - ADBO / puntos de anclaje"
        Me.btnRunAnchorPointLab.UseVisualStyleBackColor = True
        '
        'btnRunAdboProbe
        '
        Me.btnRunAdboProbe.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnRunAdboProbe.Location = New System.Drawing.Point(12, 311)
        Me.btnRunAdboProbe.Name = "btnRunAdboProbe"
        Me.btnRunAdboProbe.Size = New System.Drawing.Size(828, 30)
        Me.btnRunAdboProbe.TabIndex = 9
        Me.btnRunAdboProbe.Text = "LAB - Sonda ADBO forense"
        Me.btnRunAdboProbe.UseVisualStyleBackColor = True
        '
        'btnRunDimensioningV2
        '
        Me.btnRunDimensioningV2.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnRunDimensioningV2.Location = New System.Drawing.Point(12, 203)
        Me.btnRunDimensioningV2.Name = "btnRunDimensioningV2"
        Me.btnRunDimensioningV2.Size = New System.Drawing.Size(828, 30)
        Me.btnRunDimensioningV2.TabIndex = 6
        Me.btnRunDimensioningV2.Text = "LAB - Dimensioning V2 antiguo"
        Me.btnRunDimensioningV2.UseVisualStyleBackColor = True
        '
        'btnSelectDimensionDft
        '
        Me.btnSelectDimensionDft.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnSelectDimensionDft.Location = New System.Drawing.Point(765, 10)
        Me.btnSelectDimensionDft.Name = "btnSelectDimensionDft"
        Me.btnSelectDimensionDft.Size = New System.Drawing.Size(75, 23)
        Me.btnSelectDimensionDft.TabIndex = 2
        Me.btnSelectDimensionDft.Text = "Seleccionar"
        Me.btnSelectDimensionDft.UseVisualStyleBackColor = True
        '
        'txtDimensionDftPath
        '
        Me.txtDimensionDftPath.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtDimensionDftPath.Location = New System.Drawing.Point(142, 12)
        Me.txtDimensionDftPath.Name = "txtDimensionDftPath"
        Me.txtDimensionDftPath.Size = New System.Drawing.Size(617, 20)
        Me.txtDimensionDftPath.TabIndex = 1
        '
        'lblDimensionDftPath
        '
        Me.lblDimensionDftPath.AutoSize = True
        Me.lblDimensionDftPath.Location = New System.Drawing.Point(12, 15)
        Me.lblDimensionDftPath.Name = "lblDimensionDftPath"
        Me.lblDimensionDftPath.Size = New System.Drawing.Size(69, 13)
        Me.lblDimensionDftPath.TabIndex = 0
        Me.lblDimensionDftPath.Text = "DFT a acotar"
        '
        'tabConfiguration
        '
        Me.tabConfiguration.Controls.Add(Me.btnRunDimCoreMultiWindow)
        Me.tabConfiguration.Controls.Add(Me.btnRunDimCoreRecommended)
        Me.tabConfiguration.Controls.Add(Me.btnRunDimensioningV2Recovered)
        Me.tabConfiguration.Controls.Add(Me.btnRunAnchorPointLab)
        Me.tabConfiguration.Controls.Add(Me.btnRunAdboProbe)
        Me.tabConfiguration.Controls.Add(Me.btnRunDimensioningV2)
        Me.tabConfiguration.Controls.Add(Me.btnTestSolidEdgeConnection)
        Me.tabConfiguration.Controls.Add(Me.txtMinimumVisualAreaRatio)
        Me.tabConfiguration.Controls.Add(Me.lblMinimumVisualAreaRatio)
        Me.tabConfiguration.Controls.Add(Me.txtCleanTemplateDftPath)
        Me.tabConfiguration.Controls.Add(Me.lblCleanTemplate)
        Me.tabConfiguration.Controls.Add(Me.btnSelectTemplate)
        Me.tabConfiguration.Controls.Add(Me.txtTemplateDftPath)
        Me.tabConfiguration.Controls.Add(Me.lblTemplatePath)
        Me.tabConfiguration.Location = New System.Drawing.Point(4, 22)
        Me.tabConfiguration.Name = "tabConfiguration"
        Me.tabConfiguration.Padding = New System.Windows.Forms.Padding(3)
        Me.tabConfiguration.Size = New System.Drawing.Size(852, 542)
        Me.tabConfiguration.TabIndex = 4
        Me.tabConfiguration.Text = "Opciones de configuración"
        Me.tabConfiguration.UseVisualStyleBackColor = True
        '
        'btnTestSolidEdgeConnection
        '
        Me.btnTestSolidEdgeConnection.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnTestSolidEdgeConnection.Location = New System.Drawing.Point(12, 95)
        Me.btnTestSolidEdgeConnection.Name = "btnTestSolidEdgeConnection"
        Me.btnTestSolidEdgeConnection.Size = New System.Drawing.Size(828, 30)
        Me.btnTestSolidEdgeConnection.TabIndex = 7
        Me.btnTestSolidEdgeConnection.Text = "Probar conexion Solid Edge"
        Me.btnTestSolidEdgeConnection.UseVisualStyleBackColor = True
        '
        'txtMinimumVisualAreaRatio
        '
        Me.txtMinimumVisualAreaRatio.Location = New System.Drawing.Point(142, 67)
        Me.txtMinimumVisualAreaRatio.Name = "txtMinimumVisualAreaRatio"
        Me.txtMinimumVisualAreaRatio.Size = New System.Drawing.Size(80, 20)
        Me.txtMinimumVisualAreaRatio.TabIndex = 6
        '
        'lblMinimumVisualAreaRatio
        '
        Me.lblMinimumVisualAreaRatio.AutoSize = True
        Me.lblMinimumVisualAreaRatio.Location = New System.Drawing.Point(12, 70)
        Me.lblMinimumVisualAreaRatio.Name = "lblMinimumVisualAreaRatio"
        Me.lblMinimumVisualAreaRatio.Size = New System.Drawing.Size(104, 13)
        Me.lblMinimumVisualAreaRatio.TabIndex = 5
        Me.lblMinimumVisualAreaRatio.Text = "% visual mínimo libre"
        '
        'txtCleanTemplateDftPath
        '
        Me.txtCleanTemplateDftPath.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtCleanTemplateDftPath.Location = New System.Drawing.Point(142, 39)
        Me.txtCleanTemplateDftPath.Name = "txtCleanTemplateDftPath"
        Me.txtCleanTemplateDftPath.Size = New System.Drawing.Size(698, 20)
        Me.txtCleanTemplateDftPath.TabIndex = 4
        '
        'lblCleanTemplate
        '
        Me.lblCleanTemplate.AutoSize = True
        Me.lblCleanTemplate.Location = New System.Drawing.Point(12, 42)
        Me.lblCleanTemplate.Name = "lblCleanTemplate"
        Me.lblCleanTemplate.Size = New System.Drawing.Size(76, 13)
        Me.lblCleanTemplate.TabIndex = 3
        Me.lblCleanTemplate.Text = "Plantilla limpia"
        '
        'btnSelectTemplate
        '
        Me.btnSelectTemplate.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnSelectTemplate.Location = New System.Drawing.Point(765, 9)
        Me.btnSelectTemplate.Name = "btnSelectTemplate"
        Me.btnSelectTemplate.Size = New System.Drawing.Size(75, 23)
        Me.btnSelectTemplate.TabIndex = 2
        Me.btnSelectTemplate.Text = "Seleccionar"
        Me.btnSelectTemplate.UseVisualStyleBackColor = True
        '
        'txtTemplateDftPath
        '
        Me.txtTemplateDftPath.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.txtTemplateDftPath.Location = New System.Drawing.Point(142, 11)
        Me.txtTemplateDftPath.Name = "txtTemplateDftPath"
        Me.txtTemplateDftPath.Size = New System.Drawing.Size(617, 20)
        Me.txtTemplateDftPath.TabIndex = 1
        '
        'lblTemplatePath
        '
        Me.lblTemplatePath.AutoSize = True
        Me.lblTemplatePath.Location = New System.Drawing.Point(12, 14)
        Me.lblTemplatePath.Name = "lblTemplatePath"
        Me.lblTemplatePath.Size = New System.Drawing.Size(69, 13)
        Me.lblTemplatePath.TabIndex = 0
        Me.lblTemplatePath.Text = "Plantilla DFT"
        '
        'Form1
        '
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(884, 592)
        Me.Controls.Add(Me.tabMain)
        Me.MinimumSize = New System.Drawing.Size(760, 580)
        Me.Name = "Form1"
        Me.Text = "Pruebas Solid Edge"
        Me.tabMain.ResumeLayout(False)
        Me.tabSingleDraft.ResumeLayout(False)
        Me.tabSingleDraft.PerformLayout()
        Me.tabDimensioning.ResumeLayout(False)
        Me.tabDimensioning.PerformLayout()
        Me.tabConfiguration.ResumeLayout(False)
        Me.tabConfiguration.PerformLayout()
        Me.ResumeLayout(False)

    End Sub

    Friend WithEvents tabMain As System.Windows.Forms.TabControl
    Friend WithEvents tabSingleDraft As System.Windows.Forms.TabPage
    Friend WithEvents tabAssemblyBatch As System.Windows.Forms.TabPage
    Friend WithEvents tabMetadata As System.Windows.Forms.TabPage
    Friend WithEvents tabDimensioning As System.Windows.Forms.TabPage
    Friend WithEvents txtDimensionLog As System.Windows.Forms.RichTextBox
    Friend WithEvents btnRunDimPatternRecommended As System.Windows.Forms.Button
    Friend WithEvents btnRunDimCoreMultiWindow As System.Windows.Forms.Button
    Friend WithEvents btnRunDimCoreRecommended As System.Windows.Forms.Button
    Friend WithEvents btnRunDimensioningV2Recovered As System.Windows.Forms.Button
    Friend WithEvents btnRunAnchorPointLab As System.Windows.Forms.Button
    Friend WithEvents btnRunAdboProbe As System.Windows.Forms.Button
    Friend WithEvents btnRunDimensioningV2 As System.Windows.Forms.Button
    Friend WithEvents btnSelectDimensionDft As System.Windows.Forms.Button
    Friend WithEvents txtDimensionDftPath As System.Windows.Forms.TextBox
    Friend WithEvents lblDimensionDftPath As System.Windows.Forms.Label
    Friend WithEvents tabConfiguration As System.Windows.Forms.TabPage
    Friend WithEvents btnTestSolidEdgeConnection As System.Windows.Forms.Button
    Friend WithEvents txtMinimumVisualAreaRatio As System.Windows.Forms.TextBox
    Friend WithEvents lblMinimumVisualAreaRatio As System.Windows.Forms.Label
    Friend WithEvents txtCleanTemplateDftPath As System.Windows.Forms.TextBox
    Friend WithEvents lblCleanTemplate As System.Windows.Forms.Label
    Friend WithEvents btnSelectTemplate As System.Windows.Forms.Button
    Friend WithEvents txtTemplateDftPath As System.Windows.Forms.TextBox
    Friend WithEvents lblTemplatePath As System.Windows.Forms.Label
    Friend WithEvents txtConnectionLog As System.Windows.Forms.RichTextBox
    Friend WithEvents progressMain As System.Windows.Forms.ProgressBar
    Friend WithEvents lblProgressStatus As System.Windows.Forms.Label
    Friend WithEvents btnCreateEmptyDft As System.Windows.Forms.Button
    Friend WithEvents txtDraftOutputPreview As System.Windows.Forms.TextBox
    Friend WithEvents lblDraftPreview As System.Windows.Forms.Label
    Friend WithEvents btnSelectOutputFolder As System.Windows.Forms.Button
    Friend WithEvents txtOutputFolder As System.Windows.Forms.TextBox
    Friend WithEvents lblOutputFolder As System.Windows.Forms.Label
    Friend WithEvents lstSelectedModels As System.Windows.Forms.ListBox
    Friend WithEvents btnSelectModel As System.Windows.Forms.Button
    Friend WithEvents txtModelPath As System.Windows.Forms.TextBox
    Friend WithEvents lblModelPath As System.Windows.Forms.Label
End Class
