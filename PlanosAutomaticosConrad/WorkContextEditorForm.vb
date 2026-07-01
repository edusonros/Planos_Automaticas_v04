Option Strict Off

Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

Public Class WorkContextEditorForm
    Inherits Form

    Private ReadOnly _txtName As TextBox
    Private ReadOnly _txtOutputRoot As TextBox
    Private ReadOnly _fieldRows As List(Of WorkContextFieldRow)

    Private Class WorkContextFieldRow
        Public Property CheckFixed As CheckBox
        Public Property TextValue As TextBox
        Public Property FieldKey As String
    End Class

    Public Sub New(existing As WorkContextProfile)
        MyBase.New()
        Text = "Perfil de trabajo / cliente"
        StartPosition = FormStartPosition.CenterParent
        FormBorderStyle = FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ClientSize = New Size(640, 520)

        Dim profile = If(existing?.CloneShallow(), New WorkContextProfile())

        Dim layout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 2,
            .RowCount = 5,
            .Padding = New Padding(12)
        }
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 130.0F))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 34.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 34.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 52.0F))
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 44.0F))

        _txtName = New TextBox() With {.Dock = DockStyle.Fill, .Text = profile.Name}
        _txtOutputRoot = New TextBox() With {.Dock = DockStyle.Fill, .Text = profile.OutputRootFolder}
        Dim btnBrowse As New Button() With {.Text = "...", .Dock = DockStyle.Right, .Width = 36}
        Dim outputPanel As New Panel() With {.Dock = DockStyle.Fill}
        outputPanel.Controls.Add(_txtOutputRoot)
        outputPanel.Controls.Add(btnBrowse)
        _txtOutputRoot.Dock = DockStyle.Fill

        layout.Controls.Add(New Label() With {.Text = "Nombre", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 0)
        layout.Controls.Add(_txtName, 1, 0)
        layout.Controls.Add(New Label() With {.Text = "Carpeta base", .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, 1)
        layout.Controls.Add(outputPanel, 1, 1)

        Dim fieldsGroup As New GroupBox() With {
            .Text = "Campos del cajetín fijos (siempre iguales para este cliente)",
            .Dock = DockStyle.Fill
        }
        Dim fieldsLayout As New TableLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .ColumnCount = 3,
            .Padding = New Padding(8)
        }
        fieldsLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120.0F))
        fieldsLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 52.0F))
        fieldsLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))

        _fieldRows = New List(Of WorkContextFieldRow)()
        Dim cajetin = If(profile.Cajetin, New WorkContextCajetinDefaults())
        AddFieldRow(fieldsLayout, "Cliente", cajetin.FixCliente, cajetin.Cliente)
        AddFieldRow(fieldsLayout, "Proyecto", cajetin.FixProyecto, cajetin.Proyecto)
        AddFieldRow(fieldsLayout, "Pedido", cajetin.FixPedido, cajetin.Pedido)
        AddFieldRow(fieldsLayout, "Plano", cajetin.FixPlano, cajetin.Plano)
        AddFieldRow(fieldsLayout, "Autor", cajetin.FixAutor, cajetin.Autor)

        fieldsGroup.Controls.Add(fieldsLayout)
        layout.Controls.Add(fieldsGroup, 0, 2)
        layout.SetColumnSpan(fieldsGroup, 2)

        Dim hint As New Label() With {
            .Dock = DockStyle.Fill,
            .Text = "Los archivos generados se guardarán en: carpeta base \ fecha_hora \ archivo.dft" & Environment.NewLine &
                    "Marca «Fijo» en los campos del cajetín que no cambian entre planos de este cliente.",
            .ForeColor = Color.FromArgb(90, 90, 90)
        }
        layout.Controls.Add(hint, 0, 3)
        layout.SetColumnSpan(hint, 2)

        Dim buttons As New FlowLayoutPanel() With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.RightToLeft
        }
        Dim btnCancel As New Button() With {.Text = "Cancelar", .DialogResult = DialogResult.Cancel}
        Dim btnOk As New Button() With {.Text = "Guardar", .DialogResult = DialogResult.OK}
        buttons.Controls.Add(btnCancel)
        buttons.Controls.Add(btnOk)
        layout.Controls.Add(buttons, 0, 4)
        layout.SetColumnSpan(buttons, 2)

        Controls.Add(layout)
        AcceptButton = btnOk
        CancelButton = btnCancel

        AddHandler btnBrowse.Click,
            Sub()
                Using dialog As New FolderBrowserDialog()
                    dialog.Description = "Carpeta base para este cliente / entorno"
                    If Directory.Exists(_txtOutputRoot.Text.Trim()) Then
                        dialog.SelectedPath = _txtOutputRoot.Text.Trim()
                    End If
                    If dialog.ShowDialog(Me) = DialogResult.OK Then
                        _txtOutputRoot.Text = dialog.SelectedPath
                    End If
                End Using
            End Sub

        Tag = profile
    End Sub

    Private Sub AddFieldRow(layout As TableLayoutPanel, label As String, isFixed As Boolean, value As String)
        Dim rowIndex = layout.RowCount
        layout.RowCount += 1
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 30.0F))

        Dim chk As New CheckBox() With {.Text = "Fijo", .Checked = isFixed, .AutoSize = True, .Anchor = AnchorStyles.Left}
        Dim txt As New TextBox() With {.Dock = DockStyle.Fill, .Text = If(value, String.Empty)}
        layout.Controls.Add(New Label() With {.Text = label, .AutoSize = True, .Anchor = AnchorStyles.Left}, 0, rowIndex)
        layout.Controls.Add(chk, 1, rowIndex)
        layout.Controls.Add(txt, 2, rowIndex)
        _fieldRows.Add(New WorkContextFieldRow() With {.CheckFixed = chk, .TextValue = txt, .FieldKey = label})
    End Sub

    Public Function BuildProfile() As WorkContextProfile
        Dim profile = TryCast(Tag, WorkContextProfile)
        If profile Is Nothing Then profile = New WorkContextProfile()

        profile.Name = _txtName.Text.Trim()
        If profile.Name.Length = 0 Then profile.Name = "Sin nombre"
        profile.OutputRootFolder = _txtOutputRoot.Text.Trim()
        If profile.OutputRootFolder.Length = 0 Then
            profile.OutputRootFolder = MasterOutputPathService.DefaultRootFolder
        End If

        If profile.Cajetin Is Nothing Then profile.Cajetin = New WorkContextCajetinDefaults()
        For Each row In _fieldRows
            Select Case row.FieldKey
                Case "Cliente"
                    profile.Cajetin.FixCliente = row.CheckFixed.Checked
                    profile.Cajetin.Cliente = row.TextValue.Text.Trim()
                Case "Proyecto"
                    profile.Cajetin.FixProyecto = row.CheckFixed.Checked
                    profile.Cajetin.Proyecto = row.TextValue.Text.Trim()
                Case "Pedido"
                    profile.Cajetin.FixPedido = row.CheckFixed.Checked
                    profile.Cajetin.Pedido = row.TextValue.Text.Trim()
                Case "Plano"
                    profile.Cajetin.FixPlano = row.CheckFixed.Checked
                    profile.Cajetin.Plano = row.TextValue.Text.Trim()
                Case "Autor"
                    profile.Cajetin.FixAutor = row.CheckFixed.Checked
                    profile.Cajetin.Autor = row.TextValue.Text.Trim()
            End Select
        Next

        Return profile
    End Function
End Class
