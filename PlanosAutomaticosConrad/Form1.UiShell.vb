Imports System.IO

Public Partial Class Form1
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
    Private Sub HandleMainTabSelectedIndexChanged(sender As Object, e As EventArgs)
        If tabMain Is Nothing Then Return

        If tabMetadata IsNot Nothing AndAlso Not ReferenceEquals(tabMain.SelectedTab, tabMetadata) Then
            SaveProjectDataFromUi(showFeedback:=False)
        End If

        If tabMetadata Is Nothing Then Return
        If Not ReferenceEquals(tabMain.SelectedTab, tabMetadata) Then Return
        SyncMetadataDftPathFromWorkspace()
    End Sub
End Class
