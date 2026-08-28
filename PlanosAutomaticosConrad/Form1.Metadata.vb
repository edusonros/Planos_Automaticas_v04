Imports System.IO
Imports System.Globalization
Imports System.Drawing
Imports System.Linq
Imports System.Threading
Imports System.Windows.Forms
Public Partial Class Form1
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
        lblMetadataDenominacionSource = CreateMetadataSourceLabel()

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
        txtMetadataDenominacionPartList = CreateMetadataTextBox(lblMetadataDenominacionSource)

        Dim titleFieldsLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Top,
            .ColumnCount = 2,
            .RowCount = 4,
            .Padding = New Padding(0, 4, 0, 4),
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink
        }
        For index As Integer = 0 To 1
            titleFieldsLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0F))
        Next
        For index As Integer = 0 To 3
            titleFieldsLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 28.0F))
        Next
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Titulo (cajetin)", txtMetadataTitulo, lblMetadataTituloSource), 0, 0)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Proyecto", txtMetadataProyecto, lblMetadataProyectoSource), 1, 0)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Cliente", txtMetadataCliente, lblMetadataClienteSource), 0, 1)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Pedido", txtMetadataPedido, lblMetadataPedidoSource), 1, 1)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Plano (nº doc.)", txtMetadataPlano, lblMetadataPlanoSource), 0, 2)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Revision", txtMetadataRevision, lblMetadataRevisionSource), 1, 2)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Autor", txtMetadataAutor, lblMetadataAutorSource), 0, 3)
        titleFieldsLayout.Controls.Add(CreateMetadataFieldRow("Fecha plano", dtpMetadataFecha, lblMetadataFechaSource), 1, 3)

        Dim titleFieldsScroll As New Panel() With {
            .Dock = DockStyle.Fill,
            .AutoScroll = True,
            .Padding = New Padding(0, 0, 4, 0)
        }
        titleFieldsScroll.Controls.Add(titleFieldsLayout)
        AddHandler titleFieldsScroll.SizeChanged,
            Sub()
                titleFieldsLayout.Width = Math.Max(520, titleFieldsScroll.ClientSize.Width - titleFieldsScroll.Padding.Horizontal)
            End Sub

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
            .RowCount = 10,
            .Padding = New Padding(0, 4, 0, 0),
            .Visible = False
        }
        pnlMetadataPartListHiddenFields = New Panel() With {.Visible = False, .Size = New Size(0, 0)}
        pnlMetadataPartListHiddenFields.Controls.Add(partFieldsLayout)
        For index As Integer = 0 To 9
            partFieldsLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        Next
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Nº (PART LIST)", txtMetadataNumero, lblMetadataNumeroSource), 0, 0)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Cantidad", txtMetadataCantidad, lblMetadataCantidadSource), 0, 1)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Nombre archivo", txtMetadataNombreArchivo, lblMetadataNombreArchivoSource), 0, 2)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Denominacion (PART LIST)", txtMetadataDenominacionPartList, lblMetadataDenominacionSource), 0, 3)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Material", txtMetadataMaterial, lblMetadataMaterialSource), 0, 4)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Espesor", txtMetadataEspesor, lblMetadataEspesorSource), 0, 5)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("L (mm)", txtMetadataL, lblMetadataLhdSource), 0, 6)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("H (mm)", txtMetadataH, lblMetadataHSource), 0, 7)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("D / Ancho (mm)", txtMetadataD, lblMetadataDSource), 0, 8)
        partFieldsLayout.Controls.Add(CreateMetadataFieldRow("Peso", txtMetadataPeso, lblMetadataPesoSource), 0, 9)

        InitializeMetadataPartListGrid()
        lblMetadataPartListTableInfo = New Label() With {
            .Dock = DockStyle.Fill,
            .Text = "PART LIST: sin datos (cargue un DFT)",
            .ForeColor = Color.FromArgb(70, 70, 70),
            .TextAlign = ContentAlignment.MiddleLeft
        }

        Dim partListGridLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 2,
            .Margin = Padding.Empty,
            .Padding = Padding.Empty
        }
        partListGridLayout.RowStyles.Add(New RowStyle(SizeType.Absolute, 24.0F))
        partListGridLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        partListGridLayout.Controls.Add(lblMetadataPartListTableInfo, 0, 0)
        partListGridLayout.Controls.Add(dgvMetadataPartList, 0, 1)

        Dim topPartListSection As Control = WrapMetadataSection("PART LIST del DFT (tabla completa: filas y columnas)", partListGridLayout)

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
            .ColumnCount = 1,
            .RowCount = 1,
            .Padding = New Padding(0),
            .Margin = New Padding(0)
        }
        centerFieldsLayout.Controls.Add(WrapMetadataSection("Campos del cajetin", titleFieldsScroll), 0, 0)

        Dim cajetinBottomLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 2,
            .RowCount = 1,
            .Margin = New Padding(0)
        }
        cajetinBottomLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 44.0F))
        cajetinBottomLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 56.0F))
        cajetinBottomLayout.Controls.Add(centerFieldsLayout, 0, 0)
        cajetinBottomLayout.Controls.Add(WrapMetadataSection("Previsualizacion del cajetin", picMetadataTitleBlockPreview), 1, 0)

        Dim mainVerticalLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 1,
            .RowCount = 2,
            .Margin = New Padding(0)
        }
        mainVerticalLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 52.0F))
        mainVerticalLayout.RowStyles.Add(New RowStyle(SizeType.Percent, 48.0F))

        mainVerticalLayout.Controls.Add(topPartListSection, 0, 0)
        mainVerticalLayout.Controls.Add(cajetinBottomLayout, 0, 1)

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
        LoadProjectDataToUi()
        ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
        SyncMetadataDftPathFromWorkspace()
        RefreshMetadataPreviews()
    End Sub

    Private Function CreateMetadataFieldRow(caption As String, editor As Control, sourceLabel As Label) As Control
        Dim layout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .Margin = New Padding(0)
        }
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 108.0F))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 96.0F))

        Dim captionLabel As New Label() With {
            .Text = caption,
            .AutoSize = True,
            .Anchor = AnchorStyles.Left,
            .Margin = New Padding(0, 7, 6, 0)
        }

        editor.Dock = DockStyle.Fill
        sourceLabel.Dock = DockStyle.Fill
        sourceLabel.TextAlign = ContentAlignment.MiddleLeft
        sourceLabel.AutoEllipsis = True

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
    End Sub

    Private Sub InitializeMetadataPartListGrid()
        If dgvMetadataPartList IsNot Nothing Then Return

        dgvMetadataPartList = New DataGridView() With {
            .Dock = DockStyle.Fill,
            .AllowUserToAddRows = False,
            .AllowUserToDeleteRows = False,
            .RowHeadersVisible = True,
            .SelectionMode = DataGridViewSelectionMode.CellSelect,
            .EditMode = DataGridViewEditMode.EditOnEnter,
            .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            .BackgroundColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle,
            .ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText,
            .MinimumSize = New Size(200, 120)
        }

        AddHandler dgvMetadataPartList.CellValueChanged, AddressOf dgvMetadataPartList_CellValueChanged
        AddHandler dgvMetadataPartList.CurrentCellDirtyStateChanged, AddressOf dgvMetadataPartList_CurrentCellDirtyStateChanged
    End Sub

    Private Shared ReadOnly DefaultPartListHeaders As String() = {
        "Nº", "Cant", "Nombre archivo", "DENOMINACION", "MATERIAL / REFª PROVEEDOR", "Espesor", "L", "H", "D", "PESO"
    }

    Private Sub ApplyPartListMetadataToGrid(data As DrawingMetadataInput)
        If data Is Nothing Then
            ApplyPartListTableToGrid(New List(Of String)(), New List(Of PartListRowMetadata)())
            Return
        End If

        Dim headers As List(Of String) = If(data.PartListTableHeaders, New List(Of String)())
        If headers.Count = 0 Then headers = DefaultPartListHeaders.ToList()

        If data.PartListTableRows IsNot Nothing AndAlso data.PartListTableRows.Count > 0 Then
            ApplyPartListRawTableToGrid(headers, data.PartListTableRows)
            SyncMetadataHiddenFieldsFromFirstGridRow()
            Return
        End If

        If data.PartListRows Is Nothing OrElse data.PartListRows.Count = 0 Then
            data.EnsurePartListRowsFromSingleFields()
        End If
        ApplyPartListTableToGrid(headers, data.PartListRows)
        SyncMetadataHiddenFieldsFromFirstGridRow()
    End Sub

    Private Sub ApplyPartListRawTableToGrid(headers As IList(Of String), rows As IList(Of PartListTableRow))
        InitializeMetadataPartListGrid()
        If dgvMetadataPartList Is Nothing Then Return

        _syncingMetadataPartListGrid = True
        Try
            _metadataPartListHeaders.Clear()
            dgvMetadataPartList.Columns.Clear()
            dgvMetadataPartList.Rows.Clear()

            dgvMetadataPartList.Columns.Add(New DataGridViewTextBoxColumn() With {
                .Name = "colMetaPlRowIndex",
                .HeaderText = "Fila SE",
                .ReadOnly = True,
                .Width = 52,
                .Visible = False
            })

            If headers IsNot Nothing Then
                For i As Integer = 0 To headers.Count - 1
                    Dim headerText As String = If(headers(i), String.Empty).Trim()
                    If String.IsNullOrWhiteSpace(headerText) Then headerText = "Col" & (i + 1).ToString(CultureInfo.InvariantCulture)
                    _metadataPartListHeaders.Add(headerText)
                    dgvMetadataPartList.Columns.Add(New DataGridViewTextBoxColumn() With {
                        .Name = MetadataPartListColumnKey(i),
                        .HeaderText = headerText,
                        .ReadOnly = False,
                        .MinimumWidth = 48
                    })
                Next
            End If

            If rows IsNot Nothing Then
                For Each tableRow As PartListTableRow In rows
                    If tableRow Is Nothing Then Continue For
                    AddPartListGridRow(tableRow)
                Next
            End If

            UpdateMetadataPartListTableInfoLabel()
        Finally
            _syncingMetadataPartListGrid = False
        End Try
    End Sub

    Private Sub ApplyPartListTableToGrid(headers As IList(Of String), rows As IList(Of PartListRowMetadata))
        InitializeMetadataPartListGrid()
        If dgvMetadataPartList Is Nothing Then Return

        _syncingMetadataPartListGrid = True
        Try
            _metadataPartListHeaders.Clear()
            dgvMetadataPartList.Columns.Clear()
            dgvMetadataPartList.Rows.Clear()

            dgvMetadataPartList.Columns.Add(New DataGridViewTextBoxColumn() With {
                .Name = "colMetaPlRowIndex",
                .HeaderText = "Fila SE",
                .ReadOnly = True,
                .Width = 52,
                .Visible = False
            })

            If headers IsNot Nothing Then
                For i As Integer = 0 To headers.Count - 1
                    Dim headerText As String = If(headers(i), String.Empty).Trim()
                    If String.IsNullOrWhiteSpace(headerText) Then headerText = "Col" & (i + 1).ToString(CultureInfo.InvariantCulture)
                    _metadataPartListHeaders.Add(headerText)
                    dgvMetadataPartList.Columns.Add(New DataGridViewTextBoxColumn() With {
                        .Name = MetadataPartListColumnKey(i),
                        .HeaderText = headerText,
                        .ReadOnly = False,
                        .MinimumWidth = 48
                    })
                Next
            End If

            If rows IsNot Nothing Then
                For Each rowData As PartListRowMetadata In rows
                    If rowData Is Nothing Then Continue For
                    Dim tableRow As PartListTableRow = PartsListCellWriter.MetadataToTableRow(rowData, _metadataPartListHeaders)
                    AddPartListGridRow(tableRow)
                Next
            End If

            UpdateMetadataPartListTableInfoLabel()
        Finally
            _syncingMetadataPartListGrid = False
        End Try
    End Sub

    Private Sub AddPartListGridRow(tableRow As PartListTableRow)
        If dgvMetadataPartList Is Nothing OrElse tableRow Is Nothing Then Return
        Dim values As New List(Of Object)()
        values.Add(tableRow.SheetRowIndex.ToString(CultureInfo.InvariantCulture))
        For i As Integer = 0 To _metadataPartListHeaders.Count - 1
            values.Add(tableRow.GetValue(_metadataPartListHeaders(i)))
        Next
        dgvMetadataPartList.Rows.Add(values.ToArray())
    End Sub

    Private Shared Function MetadataPartListColumnKey(index As Integer) As String
        Return "colMetaPl_" & index.ToString(CultureInfo.InvariantCulture)
    End Function

    Private Sub UpdateMetadataPartListTableInfoLabel()
        If lblMetadataPartListTableInfo Is Nothing Then Return
        Dim colCount As Integer = _metadataPartListHeaders.Count
        Dim rowCount As Integer = If(dgvMetadataPartList Is Nothing, 0, dgvMetadataPartList.Rows.Count)
        lblMetadataPartListTableInfo.Text = String.Format(CultureInfo.InvariantCulture,
            "PART LIST: {0} fila(s) x {1} columna(s) — edite directamente en la tabla (Tab/Enter entre celdas)",
            rowCount, colCount)
    End Sub

    Private Function BuildPartListRowsFromGrid() As List(Of PartListRowMetadata)
        Dim rows As New List(Of PartListRowMetadata)()
        If dgvMetadataPartList Is Nothing OrElse _metadataPartListHeaders.Count = 0 Then Return rows

        For Each gridRow As DataGridViewRow In dgvMetadataPartList.Rows
            If gridRow Is Nothing OrElse gridRow.IsNewRow Then Continue For
            Dim tableRow As New PartListTableRow With {
                .SheetRowIndex = ParseMetadataGridInteger(gridRow, "colMetaPlRowIndex", rows.Count + 2)
            }
            For i As Integer = 0 To _metadataPartListHeaders.Count - 1
                tableRow.Values(_metadataPartListHeaders(i)) = GetMetadataGridCellText(gridRow, MetadataPartListColumnKey(i))
            Next
            rows.Add(PartsListCellWriter.TableRowToMetadata(tableRow, _metadataPartListHeaders))
        Next

        Return rows
    End Function

    Private Function BuildPartListTableRowsFromGrid() As List(Of PartListTableRow)
        Dim rows As New List(Of PartListTableRow)()
        If dgvMetadataPartList Is Nothing OrElse _metadataPartListHeaders.Count = 0 Then Return rows

        For Each gridRow As DataGridViewRow In dgvMetadataPartList.Rows
            If gridRow Is Nothing OrElse gridRow.IsNewRow Then Continue For
            Dim tableRow As New PartListTableRow With {
                .SheetRowIndex = ParseMetadataGridInteger(gridRow, "colMetaPlRowIndex", rows.Count + 2)
            }
            For i As Integer = 0 To _metadataPartListHeaders.Count - 1
                tableRow.Values(_metadataPartListHeaders(i)) = GetMetadataGridCellText(gridRow, MetadataPartListColumnKey(i))
            Next
            rows.Add(tableRow)
        Next

        Return rows
    End Function

    Private Sub SyncMetadataHiddenFieldsFromFirstGridRow()
        If dgvMetadataPartList Is Nothing OrElse dgvMetadataPartList.Rows.Count = 0 Then Return
        Dim gridRow As DataGridViewRow = dgvMetadataPartList.Rows(0)
        If gridRow Is Nothing OrElse gridRow.IsNewRow Then Return

        _loadingMetadataProgrammatically = True
        Try
            txtMetadataNumero.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeNumero)
            txtMetadataCantidad.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeCant)
            txtMetadataNombreArchivo.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeNombre)
            txtMetadataDenominacionPartList.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeDenom)
            txtMetadataMaterial.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeMaterial)
            txtMetadataEspesor.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeEspesor)
            txtMetadataL.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeL)
            txtMetadataH.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeH)
            txtMetadataD.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeD)
            txtMetadataPeso.Text = FindMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikePeso)
            SyncMetadataPlanoFromNombreArchivo()
        Finally
            _loadingMetadataProgrammatically = False
        End Try
    End Sub

    Private Sub CommitMetadataPartListGridEdits()
        If dgvMetadataPartList Is Nothing Then Return
        Try
            dgvMetadataPartList.EndEdit()
            If dgvMetadataPartList.IsCurrentCellDirty Then
                dgvMetadataPartList.CommitEdit(DataGridViewDataErrorContexts.Commit)
            End If
        Catch
        End Try
    End Sub

    ''' <summary>Propaga campos de PART LIST editados fuera de la tabla hacia la 1ª fila del grid.</summary>
    Private Sub SyncMetadataGridFromSingleFields()
        If dgvMetadataPartList Is Nothing OrElse dgvMetadataPartList.Rows.Count = 0 Then Return
        If _metadataPartListHeaders.Count = 0 Then Return

        Dim gridRow As DataGridViewRow = dgvMetadataPartList.Rows(0)
        If gridRow Is Nothing OrElse gridRow.IsNewRow Then Return

        _syncingMetadataPartListGrid = True
        Try
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeNumero, txtMetadataNumero.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeCant, txtMetadataCantidad.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeNombre, txtMetadataNombreArchivo.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeDenom, txtMetadataDenominacionPartList.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeMaterial, txtMetadataMaterial.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeEspesor, txtMetadataEspesor.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeL, txtMetadataL.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeH, txtMetadataH.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikeD, txtMetadataD.Text)
            WriteMetadataGridValueByHeader(gridRow, AddressOf HeaderLooksLikePeso, txtMetadataPeso.Text)
        Finally
            _syncingMetadataPartListGrid = False
        End Try
    End Sub

    Private Sub WriteMetadataGridValueByHeader(gridRow As DataGridViewRow, matcher As MetadataHeaderMatch, value As String)
        If gridRow Is Nothing OrElse matcher Is Nothing Then Return
        If String.IsNullOrWhiteSpace(value) Then Return

        For i As Integer = 0 To _metadataPartListHeaders.Count - 1
            If Not matcher(_metadataPartListHeaders(i)) Then Continue For
            Dim columnName As String = MetadataPartListColumnKey(i)
            If Not dgvMetadataPartList.Columns.Contains(columnName) Then Return
            gridRow.Cells(columnName).Value = value.Trim()
            Return
        Next
    End Sub

    Private Shared Sub PreferAppliedPartListMetadata(reloaded As DrawingMetadataInput, applied As DrawingMetadataInput)
        If reloaded Is Nothing OrElse applied Is Nothing Then Return

        reloaded.Numero = applied.Numero
        reloaded.Cantidad = applied.Cantidad
        reloaded.NombreArchivo = applied.NombreArchivo
        reloaded.Denominacion = applied.Denominacion
        reloaded.Material = applied.Material
        reloaded.Espesor = applied.Espesor
        reloaded.LargoL = applied.LargoL
        reloaded.AltoH = applied.AltoH
        reloaded.DatoD = applied.DatoD
        reloaded.Peso = applied.Peso
        reloaded.NumeroSource = applied.NumeroSource
        reloaded.CantidadSource = applied.CantidadSource
        reloaded.NombreArchivoSource = applied.NombreArchivoSource
        reloaded.DenominacionSource = applied.DenominacionSource
        reloaded.MaterialSource = applied.MaterialSource
        reloaded.EspesorSource = applied.EspesorSource
        reloaded.LHDSource = applied.LHDSource
        reloaded.PesoSource = applied.PesoSource
        reloaded.EspesorIsManual = applied.EspesorIsManual

        If applied.PartListTableHeaders IsNot Nothing AndAlso applied.PartListTableHeaders.Count > 0 Then
            reloaded.PartListTableHeaders = applied.PartListTableHeaders.ToList()
        End If
        If applied.PartListTableRows IsNot Nothing AndAlso applied.PartListTableRows.Count > 0 Then
            reloaded.PartListTableRows = applied.PartListTableRows.Select(Function(row) PartsListCellWriter.CloneTableRow(row)).ToList()
        End If
        If applied.PartListRows IsNot Nothing AndAlso applied.PartListRows.Count > 0 Then
            reloaded.PartListRows = applied.PartListRows.Select(Function(row) row.CloneShallow()).ToList()
        End If
    End Sub

    Private Delegate Function MetadataHeaderMatch(header As String) As Boolean

    Private Function FindMetadataGridValueByHeader(gridRow As DataGridViewRow, matcher As MetadataHeaderMatch) As String
        For i As Integer = 0 To _metadataPartListHeaders.Count - 1
            If matcher(_metadataPartListHeaders(i)) Then
                Return GetMetadataGridCellText(gridRow, MetadataPartListColumnKey(i))
            End If
        Next
        Return String.Empty
    End Function

    Private Shared Function HeaderLooksLikeNumero(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.StartsWith("N", StringComparison.Ordinal) AndAlso (u.Contains("º") OrElse u.Contains("°") OrElse u.Contains("ART"))
    End Function

    Private Shared Function HeaderLooksLikeCant(header As String) As Boolean
        Return If(header, String.Empty).Trim().ToUpperInvariant().StartsWith("CANT", StringComparison.Ordinal)
    End Function

    Private Shared Function HeaderLooksLikeNombre(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.Contains("NOMBRE") AndAlso u.Contains("ARCHIVO")
    End Function

    Private Shared Function HeaderLooksLikeDenom(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.Contains("DENOMIN") OrElse u.Contains("TITULO") OrElse u.Contains("TITLE")
    End Function

    Private Shared Function HeaderLooksLikeMaterial(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.Contains("MATERIAL") OrElse u.Contains("COMENT")
    End Function

    Private Shared Function HeaderLooksLikeEspesor(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.Contains("ESPESOR") OrElse u.Contains("THICK")
    End Function

    Private Shared Function HeaderLooksLikeL(header As String) As Boolean
        Dim t As String = If(header, String.Empty).Trim()
        Return t.Length > 0 AndAlso Char.ToUpperInvariant(t(0)) = "L"c AndAlso (t.Length = 1 OrElse Not Char.IsLetter(t(1)))
    End Function

    Private Shared Function HeaderLooksLikeH(header As String) As Boolean
        Dim t As String = If(header, String.Empty).Trim()
        Return t.Length > 0 AndAlso Char.ToUpperInvariant(t(0)) = "H"c AndAlso (t.Length = 1 OrElse Not Char.IsLetter(t(1)))
    End Function

    Private Shared Function HeaderLooksLikeD(header As String) As Boolean
        Dim t As String = If(header, String.Empty).Trim()
        Return t.Length > 0 AndAlso Char.ToUpperInvariant(t(0)) = "D"c AndAlso (t.Length = 1 OrElse Not Char.IsLetter(t(1)))
    End Function

    Private Shared Function HeaderLooksLikePeso(header As String) As Boolean
        Dim u As String = If(header, String.Empty).Trim().ToUpperInvariant()
        Return u.Contains("PESO") OrElse u.Contains("MASA") OrElse u.Contains("MASS")
    End Function

    Private Shared Function GetMetadataGridCellText(gridRow As DataGridViewRow, columnName As String) As String
        If gridRow Is Nothing OrElse gridRow.DataGridView Is Nothing Then Return String.Empty
        If Not gridRow.DataGridView.Columns.Contains(columnName) Then Return String.Empty
        Dim value = gridRow.Cells(columnName).Value
        Return If(value, String.Empty).ToString().Trim()
    End Function

    Private Shared Function ParseMetadataGridInteger(gridRow As DataGridViewRow, columnName As String, fallback As Integer) As Integer
        Dim text As String = GetMetadataGridCellText(gridRow, columnName)
        Dim parsed As Integer
        If Integer.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, parsed) Then Return parsed
        Return fallback
    End Function

    Private Sub dgvMetadataPartList_CurrentCellDirtyStateChanged(sender As Object, e As EventArgs)
        If dgvMetadataPartList Is Nothing OrElse Not dgvMetadataPartList.IsCurrentCellDirty Then Return
        dgvMetadataPartList.CommitEdit(DataGridViewDataErrorContexts.Commit)
    End Sub

    Private Sub dgvMetadataPartList_CellValueChanged(sender As Object, e As DataGridViewCellEventArgs)
        If _syncingMetadataPartListGrid OrElse dgvMetadataPartList Is Nothing Then Return
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return

        SyncMetadataHiddenFieldsFromFirstGridRow()
        RefreshMetadataPreviews()
        SaveMetadataMemoryFromUi("partlist_grid_edit")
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
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 628, 2, 216, 24, txtMetadataCliente.Text, 17.0F, Color.FromArgb(0, 0, 0))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 628, 31, 216, 28, txtMetadataPedido.Text, 19.0F, Color.FromArgb(0, 0, 0))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 673, 61, 177, 22, txtMetadataPeso.Text, 16.0F, Color.FromArgb(58, 139, 150))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 669, 125, 230, 22, txtMetadataPlano.Text, 16.0F, Color.FromArgb(0, 0, 0))
        DrawPreviewText(e.Graphics, imageRect, scaleX, scaleY, 900, 95, 42, 23, txtMetadataRevision.Text, 12.0F, Color.FromArgb(58, 139, 150))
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

        Using backBrush As New SolidBrush(Color.FromArgb(245, 252, 253))
            g.FillRectangle(backBrush, target)
        End Using

        Dim fontSize As Single = Math.Max(6.0F, baseFontSize * Math.Min(scaleX, scaleY))
        Dim fittedText As String = text.Trim()
        Do While fontSize >= 6.0F
            Using measureFont As New Font("Segoe UI", fontSize, FontStyle.Regular, GraphicsUnit.Pixel)
                Dim measured As SizeF = g.MeasureString(fittedText, measureFont, New SizeF(target.Width, target.Height))
                If measured.Width <= target.Width * 1.02F AndAlso measured.Height <= target.Height * 1.15F Then
                    Using font As New Font("Segoe UI", fontSize, FontStyle.Regular, GraphicsUnit.Pixel)
                        Using brush As New SolidBrush(foreColor)
                            Dim format As New StringFormat() With {
                                .Alignment = StringAlignment.Near,
                                .LineAlignment = StringAlignment.Center,
                                .Trimming = StringTrimming.EllipsisCharacter
                            }
                            g.DrawString(fittedText, font, brush, target, format)
                        End Using
                    End Using
                    Return
                End If
            End Using
            fontSize -= 0.5F
        Loop

        Using font As New Font("Segoe UI", 6.0F, FontStyle.Regular, GraphicsUnit.Pixel)
            Using brush As New SolidBrush(foreColor)
                Dim format As New StringFormat() With {
                    .Alignment = StringAlignment.Near,
                    .LineAlignment = StringAlignment.Center,
                    .Trimming = StringTrimming.EllipsisCharacter
                }
                g.DrawString(fittedText, font, brush, target, format)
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
        If IsMetadataPartListDetailEditor(editor) Then
            Return
        End If
        RefreshMetadataPreviews()
        SaveMetadataMemoryFromUi("manual_edit")
    End Sub

    Private Function IsMetadataPartListDetailEditor(editor As Control) As Boolean
        If editor Is Nothing Then Return False
        Return ReferenceEquals(editor, txtMetadataNumero) OrElse
               ReferenceEquals(editor, txtMetadataCantidad) OrElse
               ReferenceEquals(editor, txtMetadataNombreArchivo) OrElse
               ReferenceEquals(editor, txtMetadataDenominacionPartList) OrElse
               ReferenceEquals(editor, txtMetadataMaterial) OrElse
               ReferenceEquals(editor, txtMetadataEspesor) OrElse
               ReferenceEquals(editor, txtMetadataL) OrElse
               ReferenceEquals(editor, txtMetadataH) OrElse
               ReferenceEquals(editor, txtMetadataD) OrElse
               ReferenceEquals(editor, txtMetadataPeso)
    End Function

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

    ' Moved to partial class: UiShell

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
            If txtMetadataDenominacionPartList IsNot Nothing Then txtMetadataDenominacionPartList.Text = String.Empty
            If dgvMetadataPartList IsNot Nothing Then
                _metadataPartListHeaders.Clear()
                dgvMetadataPartList.Columns.Clear()
                dgvMetadataPartList.Rows.Clear()
            End If
            UpdateMetadataPartListTableInfoLabel()

            For Each labelControl In GetMetadataSourceLabels()
                labelControl.Text = "vacio"
            Next

            _loadedMetadataLinkedModelPath = String.Empty
        Finally
            _loadingMetadataProgrammatically = False
        End Try
        LoadProjectDataToUi()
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
            lblMetadataPesoSource,
            lblMetadataDenominacionSource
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
            If txtMetadataDenominacionPartList IsNot Nothing Then
                txtMetadataDenominacionPartList.Text = FirstNonEmptyMetadataText(data.Denominacion, data.Titulo)
            End If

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
            If lblMetadataDenominacionSource IsNot Nothing Then
                lblMetadataDenominacionSource.Text = NormalizeMetadataSource(FirstNonEmptyMetadataText(data.DenominacionSource, data.TituloSource))
            End If
        Finally
            _loadingMetadataProgrammatically = False
        End Try
        If data.PartListRows Is Nothing OrElse data.PartListRows.Count = 0 Then
            data.EnsurePartListRowsFromSingleFields()
        End If
        ApplyPartListMetadataToGrid(data)
        ApplyWorkContextFixedCajetinToUi()
        RefreshMetadataPreviews()
    End Sub

    Private Shared Function FirstNonEmptyMetadataText(ParamArray values() As String) As String
        If values Is Nothing Then Return String.Empty
        For Each value In values
            If Not String.IsNullOrWhiteSpace(value) Then Return value.Trim()
        Next
        Return String.Empty
    End Function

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
            If txtMetadataDenominacionPartList IsNot Nothing Then
                FillEmptyMetadataTextBox(txtMetadataDenominacionPartList, FirstNonEmptyMetadataText(data.Denominacion, data.Titulo), lblMetadataDenominacionSource, FirstNonEmptyMetadataText(data.DenominacionSource, data.TituloSource))
            End If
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

    Private Function BuildCajetinMetadataFromUi() As DrawingMetadataInput
        Dim data As New DrawingMetadataInput() With {
            .Cliente = txtMetadataCliente.Text.Trim(),
            .Proyecto = txtMetadataProyecto.Text.Trim(),
            .Pedido = txtMetadataPedido.Text.Trim(),
            .Titulo = txtMetadataTitulo.Text.Trim(),
            .Revision = txtMetadataRevision.Text.Trim(),
            .Autor = txtMetadataAutor.Text.Trim(),
            .Fecha = dtpMetadataFecha.Value.Date,
            .NombreArchivo = txtMetadataNombreArchivo.Text.Trim(),
            .LinkedModelPath = _loadedMetadataLinkedModelPath
        }
        ProjectDataPreferences.ApplyToMetadataInput(data, GetProjectDataSnapshotFromUi())
        WorkContextPreferences.ApplyFixedCajetinToMetadata(WorkContextPreferences.GetActiveProfile(), data)
        data.Plano = data.NombreArchivo
        data.PlanoSource = If(String.IsNullOrWhiteSpace(data.NombreArchivo), "vacio", "pieza")
        Return data
    End Function

    Private Function BuildMetadataFromUi() As DrawingMetadataInput
        CommitMetadataPartListGridEdits()
        SyncMetadataGridFromSingleFields()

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
            .Denominacion = If(txtMetadataDenominacionPartList Is Nothing, txtMetadataTitulo.Text.Trim(), txtMetadataDenominacionPartList.Text.Trim()),
            .Material = txtMetadataMaterial.Text.Trim(),
            .Espesor = txtMetadataEspesor.Text.Trim(),
            .LargoL = txtMetadataL.Text.Trim(),
            .AltoH = txtMetadataH.Text.Trim(),
            .DatoD = txtMetadataD.Text.Trim(),
            .Peso = txtMetadataPeso.Text.Trim(),
            .LinkedModelPath = _loadedMetadataLinkedModelPath,
            .EspesorIsManual = IsManualMetadataSource(If(lblMetadataEspesorSource Is Nothing, String.Empty, lblMetadataEspesorSource.Text))
        }
        data.PartListRows = BuildPartListRowsFromGrid()
        data.PartListTableRows = BuildPartListTableRowsFromGrid()
        data.PartListTableHeaders = _metadataPartListHeaders.ToList()
        If data.PartListTableHeaders.Count = 0 Then
            data.PartListTableHeaders = DefaultPartListHeaders.ToList()
        End If
        If data.PartListRows.Count = 0 Then
            data.EnsurePartListRowsFromSingleFields()
        Else
            data.PartListRows(0).CopyToDrawingMetadataInput(data)
            data.Titulo = txtMetadataTitulo.Text.Trim()
        End If
        If data.PartListTableRows.Count = 0 AndAlso data.PartListRows.Count > 0 AndAlso data.PartListTableHeaders.Count > 0 Then
            For Each rowData As PartListRowMetadata In data.PartListRows
                If rowData Is Nothing Then Continue For
                data.PartListTableRows.Add(PartsListCellWriter.MetadataToTableRow(rowData, data.PartListTableHeaders))
            Next
        End If
        ProjectDataPreferences.ApplyToMetadataInput(data, GetProjectDataSnapshotFromUi())
        WorkContextPreferences.ApplyFixedCajetinToMetadata(WorkContextPreferences.GetActiveProfile(), data)
        data.Plano = data.NombreArchivo
        data.PlanoSource = If(String.IsNullOrWhiteSpace(data.NombreArchivoSource), "mismo que nombre archivo", data.NombreArchivoSource)
        Return data
    End Function

    Private Function IsManualMetadataSource(sourceText As String) As Boolean
        Return String.Equals(If(sourceText, String.Empty).Trim(), "manual", StringComparison.OrdinalIgnoreCase)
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

    Private Sub SaveMetadataMemoryFromUi(context As String, Optional includePartList As Boolean = True)
        Try
            SaveProjectDataFromUi(showFeedback:=False)
            Dim snapshot = MetadataPreferences.Load()
            Dim dftPath As String = ResolveMetadataTargetDftPath()
            If String.IsNullOrWhiteSpace(dftPath) Then dftPath = snapshot.LastDftPath
            Dim input = BuildMetadataFromUi()
            MetadataPreferences.CopyFromInput(snapshot, input, dftPath, includePartList)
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
                ApplyMemoryTextIfEmpty(txtMetadataEspesor, snapshot.Espesor, lblMetadataEspesorSource, applied)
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

        If applyPartList AndAlso dgvMetadataPartList IsNot Nothing AndAlso dgvMetadataPartList.Rows.Count = 0 Then
            Dim remembered As New DrawingMetadataInput() With {
                .Numero = txtMetadataNumero.Text.Trim(),
                .Cantidad = txtMetadataCantidad.Text.Trim(),
                .NombreArchivo = txtMetadataNombreArchivo.Text.Trim(),
                .Denominacion = If(txtMetadataDenominacionPartList Is Nothing, String.Empty, txtMetadataDenominacionPartList.Text.Trim()),
                .Material = txtMetadataMaterial.Text.Trim(),
                .Espesor = txtMetadataEspesor.Text.Trim(),
                .LargoL = txtMetadataL.Text.Trim(),
                .AltoH = txtMetadataH.Text.Trim(),
                .DatoD = txtMetadataD.Text.Trim(),
                .Peso = txtMetadataPeso.Text.Trim()
            }
            remembered.EnsurePartListRowsFromSingleFields()
            ApplyPartListTableToGrid(DefaultPartListHeaders.ToList(), remembered.PartListRows)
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
        Return ResolveMetadataTargetDftPathForApply()
    End Function

    Private Function ResolveMetadataTargetDftPathForApply() As String
        If IsExistingDftPath(_loadedMetadataDftPath) Then Return _loadedMetadataDftPath.Trim()

        If txtMetadataDftPath IsNot Nothing Then
            Dim typedPath As String = txtMetadataDftPath.Text.Trim()
            If IsExistingDftPath(typedPath) Then Return typedPath
        End If

        Return ResolveWorkspaceDftPath()
    End Function

    Private Async Function LoadMetadataFromCurrentSourcesAsync(startStatus As String,
                                                               startProgress As Integer,
                                                               successStatus As String,
                                                               failureStatus As String,
                                                               missingActionText As String,
                                                               missingMessageText As String,
                                                               tryLogTag As String,
                                                               warnLogTag As String,
                                                               successLogTag As String,
                                                               applyUi As Action(Of DrawingMetadataInput),
                                                               persistContext As String,
                                                               Optional reapplyMemoryAfterUi As Boolean = False,
                                                               Optional persistAfterSuccess As Boolean = False) As Task
        Dim modelPath As String = Await ResolveMetadataModelPathAsync()
        Dim dftPath As String = ResolveMetadataTargetDftPathForLoad()

        If Not IsValidSolidEdgeModelPath(modelPath) AndAlso Not IsExistingDftPath(dftPath) Then
            WarnMetadataSourceMissing(missingActionText)
            Return
        End If

        SetMetadataBusy(True, startStatus, startProgress, True)
        Cursor = Cursors.WaitCursor

        Dim logger As New AppLogger()
        Try
            Dim loadResult As Tuple(Of Boolean, DrawingMetadataInput) = Await TryLoadMetadataFromPreferredSourceAsync(modelPath, dftPath, logger, tryLogTag)
            Dim ok As Boolean = If(loadResult IsNot Nothing, loadResult.Item1, False)
            Dim data As DrawingMetadataInput = If(loadResult Is Nothing, Nothing, loadResult.Item2)
            FlushMetadataLogger(logger)

            If Not ok OrElse data Is Nothing Then
                AppendMetadataLog(warnLogTag)
                MessageBox.Show(Me, missingMessageText, "Metadatos", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If

            applyUi(data)
            If reapplyMemoryAfterUi Then
                ApplyMetadataMemoryToEmptyUi(applyCajetin:=True, applyPartList:=True)
            End If
            UpdateLoadedMetadataModelPath(modelPath, data)
            If persistAfterSuccess Then SaveMetadataMemoryFromUi(persistContext)
            AppendMetadataLog(successLogTag)
            SetMetadataStatus(successStatus, 100, False)
        Catch ex As Exception
            AppendMetadataLog(tryLogTag.Replace("[TRY]", "[FAIL]") & " " & ex.Message)
            SetMetadataStatus(failureStatus, 100, False)
        Finally
            Cursor = Cursors.Default
            SetMetadataBusy(False, If(lblMetadataStatus Is Nothing, "Preparado", lblMetadataStatus.Text), If(progressMetadata Is Nothing, 0, progressMetadata.Value), False)
        End Try
    End Function

    Private Async Function TryLoadMetadataFromPreferredSourceAsync(modelPath As String,
                                                                  dftPath As String,
                                                                  logger As AppLogger,
                                                                  tryLogTag As String) As Task(Of Tuple(Of Boolean, DrawingMetadataInput))
        If IsExistingDftPath(dftPath) Then
            AppendMetadataLog(tryLogTag & " " & dftPath)
            Dim data As DrawingMetadataInput = Nothing
            Dim ok As Boolean = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(dftPath, True, logger, data))
            Return Tuple.Create(ok, data)
        End If
        If IsValidSolidEdgeModelPath(modelPath) Then
            AppendMetadataLog(tryLogTag & " " & modelPath)
            Dim data As DrawingMetadataInput = Nothing
            Dim ok As Boolean = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromModelFile(modelPath, True, logger, data))
            Return Tuple.Create(ok, data)
        End If
        Return Tuple.Create(False, CType(Nothing, DrawingMetadataInput))
    End Function

    Private Sub UpdateLoadedMetadataModelPath(preferredModelPath As String, data As DrawingMetadataInput)
        If IsValidSolidEdgeModelPath(preferredModelPath) Then
            _loadedMetadataLinkedModelPath = preferredModelPath
        ElseIf data IsNot Nothing AndAlso IsValidSolidEdgeModelPath(data.LinkedModelPath) Then
            _loadedMetadataLinkedModelPath = data.LinkedModelPath
        End If
    End Sub

    Private Async Sub btnMetadataReadCurrentModel_Click(sender As Object, e As EventArgs)
        Await LoadMetadataFromCurrentSourcesAsync(
            "Leyendo todos los datos...",
            25,
            "Metadatos cargados",
            "Error al leer metadatos",
            "cargar los metadatos",
            "No se pudo leer el modelo ni el DFT enlazado.",
            "[METADATA][LOAD][TRY]",
            "[METADATA][MODEL][WARN] No se pudo cargar informacion del modelo o del DFT.",
            "[METADATA][MODEL][OK] Datos cargados en la pestaña.",
            AddressOf ApplyMetadataToUi,
            "read_model",
            persistAfterSuccess:=True)
    End Sub

    Private Async Sub btnMetadataReadModelData_Click(sender As Object, e As EventArgs)
        Await LoadMetadataFromCurrentSourcesAsync(
            "Leyendo peso y dimensiones...",
            35,
            "Datos fisicos cargados",
            "Error al leer datos fisicos",
            "rellenar peso y dimensiones",
            "No se pudo leer peso, material ni dimensiones.",
            "[METADATA][MODEL_DATA][TRY]",
            "[METADATA][MODEL_DATA][WARN] No se pudo leer el modelo o el DFT.",
            "[METADATA][MODEL_DATA][OK] Peso, material, espesor y dimensiones actualizados.",
            AddressOf ApplyModelDataMetadataUiFields,
            "read_model_data")
    End Sub

    Private Async Sub btnMetadataFillEmpty_Click(sender As Object, e As EventArgs)
        Await LoadMetadataFromCurrentSourcesAsync(
            "Completando campos vacios...",
            45,
            "Campos vacios completados",
            "Error al completar vacios",
            "completar campos vacios",
            "No se pudo leer datos para completar los campos vacios.",
            "[METADATA][FILL][TRY]",
            "[METADATA][FILL][WARN] No se pudo leer el modelo o el DFT para completar vacios.",
            "[METADATA][FILL][OK] Campos vacios completados.",
            AddressOf FillEmptyMetadataUiFields,
            "fill_empty",
            reapplyMemoryAfterUi:=True,
            persistAfterSuccess:=True)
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
        Dim dftPath As String = ResolveMetadataTargetDftPathForApply()
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendMetadataLog("[METADATA][APPLY][WARN] No hay DFT valido cargado para aplicar cambios.")
            MessageBox.Show(Me, "No hay un DFT valido cargado en Metadatos.", "Metadatos", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim metadata As DrawingMetadataInput = BuildMetadataFromUi()
        AppendMetadataLog("[METADATA][APPLY][UI] partlist filas=" & If(metadata.PartListRows Is Nothing, 0, metadata.PartListRows.Count).ToString(CultureInfo.InvariantCulture) &
                          " tabla=" & If(metadata.PartListTableRows Is Nothing, 0, metadata.PartListTableRows.Count).ToString(CultureInfo.InvariantCulture) &
                          " headers=" & If(metadata.PartListTableHeaders Is Nothing, 0, metadata.PartListTableHeaders.Count).ToString(CultureInfo.InvariantCulture))
        Dim fallbackModelPath As String = _loadedMetadataLinkedModelPath
        If String.IsNullOrWhiteSpace(fallbackModelPath) Then
            fallbackModelPath = GetPreferredMetadataModelPath()
        End If

        SetMetadataBusy(True, "Aplicando metadatos al DFT...", 70, True)
        Cursor = Cursors.WaitCursor
        BeginMasterOutputSession("metadata", AddressOf AppendMetadataLog)
        ActivatePendingCancelableOperationIfAny()
        dftPath = FileBackupBeforeModifyService.PrepareFileForModification(dftPath, AddressOf AppendMetadataLog)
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

            Dim appliedSnapshot As DrawingMetadataInput = metadata.CloneShallow()
            Dim reloaded As DrawingMetadataInput = Nothing
            Dim reloadLogger As New AppLogger()
            Dim reloadedOk As Boolean = Await StaComInvoker.Run(Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(
                dftPath, True, reloadLogger, reloaded))
            FlushMetadataLogger(reloadLogger)
            If reloadedOk AndAlso reloaded IsNot Nothing Then
                PreferAppliedPartListMetadata(reloaded, appliedSnapshot)
                ApplyMetadataToUi(reloaded)
            Else
                ApplyMetadataToUi(appliedSnapshot)
            End If

            _loadedMetadataDftPath = dftPath
            txtMetadataDftPath.Text = dftPath
            SaveMetadataMemoryFromUi("apply_dft")
            AppendMetadataLog("[METADATA][APPLY][OK] Metadatos aplicados al DFT.")
            OpenProcessedDraft(dftPath, AddressOf AppendMetadataLog)
            SetMetadataStatus("Metadatos aplicados correctamente", 100, False)
        Catch ex As OperationCanceledException
            FlushMetadataLogger(logger)
            AppendMetadataLog("[METADATA][APPLY][STOP] " & ex.Message)
            SetMetadataStatus("Aplicación detenida por el usuario", 100, False)
        Catch ex As Exception
            FlushMetadataLogger(logger)
            If IsCancelableStopRequested() Then
                AppendMetadataLog("[METADATA][APPLY][STOP] " & ex.Message)
                SetMetadataStatus("Aplicación detenida por el usuario", 100, False)
            Else
                AppendMetadataLog("[METADATA][APPLY][FAIL] " & ex.Message)
                SetMetadataStatus("Error al aplicar metadatos", 100, False)
            End If
        Finally
            Cursor = Cursors.Default
            SetMetadataBusy(False, If(lblMetadataStatus Is Nothing, "Preparado", lblMetadataStatus.Text), If(progressMetadata Is Nothing, 0, progressMetadata.Value), False)
            CompleteCancelableOperationIfActive()
        End Try
    End Sub

End Class
