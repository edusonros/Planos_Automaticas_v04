Option Strict On

Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Aplica el tema visual a formularios WinForms de forma recursiva.</summary>
Public NotInheritable Class UiThemeService
    Private Const ThemeHookTag As String = "__UiThemeHooked__"
    Private Const AccentTag As String = "accent"

    Private Sub New()
    End Sub

    Public Shared Sub Apply(form As Form, darkMode As Boolean)
        If form Is Nothing Then Return

        UiThemePalette.ApplyMode(darkMode)
        form.SuspendLayout()
        Try
            form.BackColor = UiThemePalette.FormBackground
            form.ForeColor = UiThemePalette.TextPrimary
            ApplyControlTree(form, form)
        Finally
            form.ResumeLayout(True)
        End Try
        form.Invalidate(True)
    End Sub

    Private Shared Sub ApplyControlTree(root As Control, form As Form)
        For Each child As Control In root.Controls
            Dim embeddedForm = TryCast(child, Form)
            If embeddedForm IsNot Nothing AndAlso Not embeddedForm.TopLevel Then
                Apply(embeddedForm, UiThemePalette.IsDark)
                Continue For
            End If

            ApplyControl(child, form)
            If child.HasChildren Then
                ApplyControlTree(child, form)
            End If
        Next
    End Sub

    Private Shared Sub ApplyControl(control As Control, form As Form)
        If control Is Nothing Then Return

        Dim tabControl = TryCast(control, TabControl)
        If tabControl IsNot Nothing Then
            WireTabControl(tabControl)
        End If

        If TypeOf control Is TabPage Then
            Dim page = DirectCast(control, TabPage)
            page.UseVisualStyleBackColor = False
            page.BackColor = UiThemePalette.FormBackground
            page.ForeColor = UiThemePalette.TextPrimary

        ElseIf TypeOf control Is GroupBox Then
            Dim group = DirectCast(control, GroupBox)
            group.ForeColor = UiThemePalette.TextPrimary
            group.BackColor = UiThemePalette.FormBackground

        ElseIf TypeOf control Is Panel OrElse TypeOf control Is TableLayoutPanel OrElse TypeOf control Is FlowLayoutPanel Then
            control.BackColor = ResolvePanelBackColor(control)
            control.ForeColor = UiThemePalette.TextPrimary

        ElseIf TypeOf control Is Label Then
            Dim label = DirectCast(control, Label)
            If IsAccentLabel(label) Then
                label.ForeColor = UiThemePalette.Accent
            ElseIf IsMutedLabel(label) Then
                label.ForeColor = UiThemePalette.TextMuted
            ElseIf IsSecondaryLabel(label) Then
                label.ForeColor = UiThemePalette.TextSecondary
            Else
                label.ForeColor = UiThemePalette.TextPrimary
            End If
            If label.BackColor = Color.Transparent OrElse label.BackColor = SystemColors.Control Then
                label.BackColor = Color.Transparent
            End If

        ElseIf TypeOf control Is Button Then
            StyleButton(DirectCast(control, Button))

        ElseIf TypeOf control Is TextBox OrElse TypeOf control Is MaskedTextBox Then
            control.BackColor = UiThemePalette.InputBackground
            control.ForeColor = UiThemePalette.TextPrimary

        ElseIf TypeOf control Is ComboBox Then
            Dim combo = DirectCast(control, ComboBox)
            combo.FlatStyle = FlatStyle.Flat
            combo.BackColor = UiThemePalette.InputBackground
            combo.ForeColor = UiThemePalette.TextPrimary

        ElseIf TypeOf control Is ListBox Then
            Dim list = DirectCast(control, ListBox)
            list.BackColor = UiThemePalette.InputBackground
            list.ForeColor = UiThemePalette.TextPrimary
            list.BorderStyle = BorderStyle.FixedSingle

        ElseIf TypeOf control Is RichTextBox Then
            Dim log = DirectCast(control, RichTextBox)
            log.BackColor = UiThemePalette.LogBackground
            log.ForeColor = UiThemePalette.LogText
            log.BorderStyle = BorderStyle.FixedSingle

        ElseIf TypeOf control Is CheckBox OrElse TypeOf control Is RadioButton Then
            control.BackColor = Color.Transparent
            control.ForeColor = UiThemePalette.TextPrimary

        ElseIf TypeOf control Is ProgressBar Then
            Dim progress = DirectCast(control, ProgressBar)
            progress.BackColor = UiThemePalette.ProgressTrack
            progress.ForeColor = UiThemePalette.Accent

        ElseIf TypeOf control Is DateTimePicker Then
            Dim picker = DirectCast(control, DateTimePicker)
            picker.CalendarForeColor = UiThemePalette.TextPrimary
            picker.CalendarMonthBackground = UiThemePalette.SurfaceElevated
            picker.CalendarTitleBackColor = UiThemePalette.Surface
            picker.CalendarTitleForeColor = UiThemePalette.TextPrimary
            picker.BackColor = UiThemePalette.InputBackground
            picker.ForeColor = UiThemePalette.TextPrimary

        ElseIf TypeOf control Is PictureBox Then
            Dim picture = DirectCast(control, PictureBox)
            If picture.Image Is Nothing OrElse String.Equals(Convert.ToString(picture.Tag), "keep-light-preview", StringComparison.OrdinalIgnoreCase) Then
                picture.BackColor = UiThemePalette.PreviewBackground
            End If

        ElseIf TypeOf control Is NumericUpDown Then
            control.BackColor = UiThemePalette.InputBackground
            control.ForeColor = UiThemePalette.TextPrimary

        ElseIf TypeOf control Is DataGridView Then
            StyleDataGridView(DirectCast(control, DataGridView))

        ElseIf Not TypeOf control Is Form Then
            control.BackColor = UiThemePalette.FormBackground
            control.ForeColor = UiThemePalette.TextPrimary
        End If
    End Sub

    Private Shared Function ResolvePanelBackColor(control As Control) As Color
        If control Is Nothing Then Return UiThemePalette.FormBackground

        If String.Equals(Convert.ToString(control.Tag), "keep-light-preview", StringComparison.OrdinalIgnoreCase) Then
            Return UiThemePalette.PreviewBackground
        End If
        If String.Equals(Convert.ToString(control.Tag), "espira-header", StringComparison.OrdinalIgnoreCase) Then
            Return Color.White
        End If

        Dim name = If(control.Name, String.Empty).ToLowerInvariant()
        If name.Contains("separator") Then
            Return UiThemePalette.Separator
        End If
        If name.Contains("welcome") Then
            Return UiThemePalette.FormBackground
        End If
        Return UiThemePalette.FormBackground
    End Function

    Private Shared Sub StyleDataGridView(grid As DataGridView)
        If grid Is Nothing Then Return

        grid.EnableHeadersVisualStyles = True
        grid.BorderStyle = BorderStyle.FixedSingle
        grid.GridColor = UiThemePalette.Border
        grid.BackgroundColor = UiThemePalette.SurfaceElevated

        Dim rowBack = If(UiThemePalette.IsDark, UiThemePalette.InputBackground, Color.White)
        Dim rowAlt = If(UiThemePalette.IsDark,
                         Color.FromArgb(Math.Min(255, UiThemePalette.InputBackground.R + 6),
                                        Math.Min(255, UiThemePalette.InputBackground.G + 6),
                                        Math.Min(255, UiThemePalette.InputBackground.B + 6)),
                         Color.FromArgb(248, 250, 252))

        grid.DefaultCellStyle.BackColor = rowBack
        grid.DefaultCellStyle.ForeColor = UiThemePalette.TextPrimary
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(
            Math.Min(255, UiThemePalette.Accent.R + 40),
            Math.Min(255, UiThemePalette.Accent.G + 40),
            Math.Min(255, UiThemePalette.Accent.B + 20))
        grid.DefaultCellStyle.SelectionForeColor = UiThemePalette.AccentText
        grid.AlternatingRowsDefaultCellStyle.BackColor = rowAlt
        grid.AlternatingRowsDefaultCellStyle.ForeColor = UiThemePalette.TextPrimary

        grid.ColumnHeadersDefaultCellStyle.BackColor = UiThemePalette.Surface
        grid.ColumnHeadersDefaultCellStyle.ForeColor = UiThemePalette.TextPrimary
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = UiThemePalette.Surface
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = UiThemePalette.TextPrimary
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single
        grid.RowHeadersDefaultCellStyle.BackColor = UiThemePalette.Surface
        grid.RowHeadersDefaultCellStyle.ForeColor = UiThemePalette.TextSecondary
    End Sub

    Private Shared Sub StyleButton(button As Button)
        If button Is Nothing Then Return

        button.UseVisualStyleBackColor = False
        button.FlatStyle = FlatStyle.Flat
        button.Font = New Font("Segoe UI", button.Font.Size, button.Font.Style)

        If IsAccentButton(button) Then
            button.BackColor = UiThemePalette.Accent
            button.ForeColor = UiThemePalette.AccentText
            button.FlatAppearance.BorderSize = 0
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(
                Math.Min(255, UiThemePalette.Accent.R + 18),
                Math.Min(255, UiThemePalette.Accent.G + 18),
                Math.Min(255, UiThemePalette.Accent.B + 10))
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(
                Math.Max(0, UiThemePalette.Accent.R - 20),
                Math.Max(0, UiThemePalette.Accent.G - 12),
                Math.Max(0, UiThemePalette.Accent.B - 8))
        Else
            button.BackColor = UiThemePalette.SurfaceElevated
            button.ForeColor = UiThemePalette.TextPrimary
            button.FlatAppearance.BorderColor = UiThemePalette.Border
            button.FlatAppearance.BorderSize = 1
            button.FlatAppearance.MouseOverBackColor = UiThemePalette.Surface
            button.FlatAppearance.MouseDownBackColor = UiThemePalette.InputBackground
        End If
    End Sub

    Private Shared Function IsAccentButton(button As Button) As Boolean
        If button Is Nothing Then Return False
        If String.Equals(Convert.ToString(button.Tag), AccentTag, StringComparison.OrdinalIgnoreCase) Then Return True
        Dim text = If(button.Text, String.Empty).ToLowerInvariant()
        Return text.Contains("entrar") OrElse text.Contains("aplicar cajetin")
    End Function

    Private Shared Function IsAccentLabel(label As Label) As Boolean
        If label Is Nothing Then Return False
        If label.Font.Bold AndAlso label.Font.Size >= 20.0F Then Return True
        Return String.Equals(Convert.ToString(label.Tag), AccentTag, StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function IsMutedLabel(label As Label) As Boolean
        If label Is Nothing Then Return False
        Return String.Equals(Convert.ToString(label.Tag), "muted", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function IsSecondaryLabel(label As Label) As Boolean
        If label Is Nothing Then Return False
        If String.Equals(Convert.ToString(label.Tag), "secondary", StringComparison.OrdinalIgnoreCase) Then Return True
        Dim name = If(label.Name, String.Empty)
        If name.IndexOf("Source", StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
        Dim text = If(label.Text, String.Empty)
        Return text.StartsWith("El modelo actual", StringComparison.OrdinalIgnoreCase) OrElse
               text.StartsWith("Una palabra por", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Sub WireTabControl(tabControl As TabControl)
        If tabControl Is Nothing Then Return
        If String.Equals(Convert.ToString(tabControl.Tag), ThemeHookTag, StringComparison.Ordinal) Then Return

        tabControl.Tag = ThemeHookTag
        tabControl.DrawMode = TabDrawMode.OwnerDrawFixed
        tabControl.SizeMode = TabSizeMode.Normal
        tabControl.Padding = New Point(18, 6)
        tabControl.BackColor = UiThemePalette.FormBackground
        AddHandler tabControl.DrawItem, AddressOf HandleTabDrawItem
        AddHandler tabControl.SelectedIndexChanged, AddressOf HandleTabSelectedIndexChanged
    End Sub

    Private Shared Sub HandleTabSelectedIndexChanged(sender As Object, e As EventArgs)
        Dim tabControl = TryCast(sender, TabControl)
        If tabControl Is Nothing Then Return
        tabControl.Invalidate()
    End Sub

    Private Shared Sub HandleTabDrawItem(sender As Object, e As DrawItemEventArgs)
        Dim tabControl = TryCast(sender, TabControl)
        If tabControl Is Nothing OrElse e.Index < 0 OrElse e.Index >= tabControl.TabPages.Count Then Return

        Dim page = tabControl.TabPages(e.Index)
        Dim selected = (e.State And DrawItemState.Selected) = DrawItemState.Selected
        Dim background = If(selected, UiThemePalette.TabSelectedBackground, UiThemePalette.FormBackground)
        Dim foreground = If(selected, UiThemePalette.TabSelectedForeground, UiThemePalette.TabNormalForeground)

        Using brush As New SolidBrush(background)
            e.Graphics.FillRectangle(brush, e.Bounds)
        End Using

        If selected Then
            Using accentPen As New Pen(UiThemePalette.Accent, 2.0F)
                e.Graphics.DrawLine(accentPen, e.Bounds.Left + 4, e.Bounds.Bottom - 1, e.Bounds.Right - 4, e.Bounds.Bottom - 1)
            End Using
        End If

        Dim textRect = New Rectangle(e.Bounds.X + 4, e.Bounds.Y + 2, e.Bounds.Width - 8, e.Bounds.Height - 4)
        TextRenderer.DrawText(
            e.Graphics,
            page.Text,
            tabControl.Font,
            textRect,
            foreground,
            TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis)
    End Sub

    Public Shared Sub MarkLabelSecondary(label As Label)
        If label IsNot Nothing Then label.Tag = "secondary"
    End Sub

    Public Shared Sub MarkLabelMuted(label As Label)
        If label IsNot Nothing Then label.Tag = "muted"
    End Sub

    Public Shared Sub MarkButtonAccent(button As Button)
        If button IsNot Nothing Then button.Tag = AccentTag
    End Sub

    Public Shared Sub MarkLabelAccent(label As Label)
        If label IsNot Nothing Then label.Tag = AccentTag
    End Sub
End Class
