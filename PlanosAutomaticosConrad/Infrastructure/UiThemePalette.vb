Option Strict On

Imports System.Drawing

''' <summary>Paleta de colores para modo claro y oscuro (inspirado en Solid Edge).</summary>
Public NotInheritable Class UiThemePalette
    Private Sub New()
    End Sub

    Public Shared Property IsDark As Boolean

    Public Shared Property FormBackground As Color
    Public Shared Property Surface As Color
    Public Shared Property SurfaceElevated As Color
    Public Shared Property InputBackground As Color
    Public Shared Property Border As Color
    Public Shared Property TextPrimary As Color
    Public Shared Property TextSecondary As Color
    Public Shared Property TextMuted As Color
    Public Shared Property Accent As Color
    Public Shared Property AccentText As Color
    Public Shared Property LogBackground As Color
    Public Shared Property LogText As Color
    Public Shared Property PreviewBackground As Color
    Public Shared Property Separator As Color
    Public Shared Property TabSelectedBackground As Color
    Public Shared Property TabNormalForeground As Color
    Public Shared Property TabSelectedForeground As Color
    Public Shared Property ProgressTrack As Color

    Public Shared Sub ApplyMode(darkMode As Boolean)
        IsDark = darkMode
        If darkMode Then
            FormBackground = Color.FromArgb(18, 27, 38)
            Surface = Color.FromArgb(26, 36, 48)
            SurfaceElevated = Color.FromArgb(34, 46, 60)
            InputBackground = Color.FromArgb(40, 52, 66)
            Border = Color.FromArgb(58, 72, 88)
            TextPrimary = Color.FromArgb(235, 240, 245)
            TextSecondary = Color.FromArgb(168, 180, 194)
            TextMuted = Color.FromArgb(118, 132, 148)
            Accent = Color.FromArgb(198, 95, 30)
            AccentText = Color.White
            LogBackground = Color.FromArgb(14, 20, 28)
            LogText = Color.FromArgb(210, 218, 228)
            PreviewBackground = Color.FromArgb(28, 38, 50)
            Separator = Color.FromArgb(45, 58, 72)
            TabSelectedBackground = Color.FromArgb(26, 36, 48)
            TabNormalForeground = Color.FromArgb(150, 162, 176)
            TabSelectedForeground = Color.FromArgb(235, 240, 245)
            ProgressTrack = Color.FromArgb(45, 58, 72)
        Else
            FormBackground = SystemColors.Control
            Surface = Color.FromArgb(248, 249, 251)
            SurfaceElevated = Color.White
            InputBackground = SystemColors.Window
            Border = Color.FromArgb(205, 210, 219)
            TextPrimary = SystemColors.ControlText
            TextSecondary = Color.FromArgb(90, 90, 90)
            TextMuted = Color.FromArgb(110, 110, 110)
            Accent = Color.FromArgb(20, 70, 125)
            AccentText = Color.White
            LogBackground = SystemColors.Window
            LogText = SystemColors.WindowText
            PreviewBackground = Color.White
            Separator = Color.FromArgb(230, 232, 236)
            TabSelectedBackground = SystemColors.Control
            TabNormalForeground = SystemColors.ControlText
            TabSelectedForeground = SystemColors.ControlText
            ProgressTrack = SystemColors.Control
        End If
    End Sub
End Class
