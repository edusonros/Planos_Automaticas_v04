Option Strict On

Imports System.Drawing
Imports System.Windows.Forms

Namespace EspiraConrad_Automatizacion
    Public Class SolidEdgePreviewForm
        Inherits Form

        Private ReadOnly _previewPanel As Panel

        Public Sub New()
            Text = "Solid Edge en ejecución"
            StartPosition = FormStartPosition.Manual
            Size = New Size(520, 380)
            MinimumSize = New Size(420, 300)
            TopMost = False

            Dim statusLabel As New Label() With {
                .Dock = DockStyle.Top,
                .Height = 34,
                .Text = "Vista reducida de Solid Edge durante la generación",
                .TextAlign = ContentAlignment.MiddleCenter,
                .Font = New Font("Segoe UI", 9.0F, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 96, 150)
            }
            Controls.Add(statusLabel)

            _previewPanel = New Panel() With {
                .Dock = DockStyle.Fill,
                .BackColor = Color.FromArgb(245, 245, 245),
                .BorderStyle = BorderStyle.FixedSingle
            }
            Controls.Add(_previewPanel)
            _previewPanel.BringToFront()
        End Sub

        Public Sub PositionNear(owner As Form)
            If owner Is Nothing Then
                CenterToScreen()
                Return
            End If

            Dim workingArea As Rectangle = Screen.FromControl(owner).WorkingArea
            Dim targetX As Integer = owner.Right + 12
            Dim targetY As Integer = owner.Top

            If targetX + Width > workingArea.Right Then
                targetX = Math.Max(workingArea.Left, owner.Left - Width - 12)
            End If

            If targetY + Height > workingArea.Bottom Then
                targetY = Math.Max(workingArea.Top, workingArea.Bottom - Height)
            End If

            Location = New Point(Math.Max(workingArea.Left, targetX), Math.Max(workingArea.Top, targetY))
        End Sub

        Public Function GetPreviewBounds() As Rectangle
            Return _previewPanel.RectangleToScreen(_previewPanel.ClientRectangle)
        End Function
    End Class
End Namespace
