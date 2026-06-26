Option Strict On

Imports System.Drawing
Imports System.IO

Namespace EspiraConrad_Automatizacion
    Friend NotInheritable Class UiAssets
        Private Sub New()
        End Sub

        Friend Const CompanyLogoPath As String = "H:\EspiraConrad_Automatizacion\Logo Cajetin Conrad.PNG"
        Friend Shared ReadOnly CompanyLogoAssetPath As String =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets\LogoCajetinConrad.png")
        Friend Shared ReadOnly AppIconPath As String =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets\EspiraConrad.ico")

        Friend Shared Function TryLoadCompanyLogo() As Image
            Dim logo As Image = TryLoadBitmap(CompanyLogoAssetPath)

            If logo IsNot Nothing Then
                Return logo
            End If

            logo = TryLoadBitmap(CompanyLogoPath)

            If logo IsNot Nothing Then
                Return logo
            End If

            Return CreateTextLogoFallback()
        End Function

        Friend Shared Function TryLoadApplicationIcon() As Icon
            If Not File.Exists(AppIconPath) Then
                Return Nothing
            End If

            Try
                Return New Icon(AppIconPath)
            Catch ex As Exception
                Return Nothing
            End Try
        End Function

        Private Shared Function TryLoadBitmap(imagePath As String) As Image
            If String.IsNullOrWhiteSpace(imagePath) OrElse Not File.Exists(imagePath) Then
                Return Nothing
            End If

            Try
                Using source As Image = Image.FromFile(imagePath)
                    Return New Bitmap(source)
                End Using
            Catch ex As Exception
                Return Nothing
            End Try
        End Function

        Private Shared Function CreateTextLogoFallback() As Image
            Dim bitmap As New Bitmap(320, 120)

            Using graphics As Graphics = Graphics.FromImage(bitmap)
                graphics.Clear(Color.White)
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit

                Using titleFont As New Font("Segoe UI", 34.0F, FontStyle.Bold),
                      subtitleFont As New Font("Segoe UI", 14.0F, FontStyle.Bold),
                      titleBrush As New SolidBrush(Color.FromArgb(0, 96, 150)),
                      redBrush As New SolidBrush(Color.FromArgb(220, 45, 35))

                    graphics.DrawString("CONRAD", titleFont, titleBrush, 10.0F, 14.0F)
                    graphics.DrawString("espiras y sinfines", subtitleFont, redBrush, 48.0F, 74.0F)
                End Using
            End Using

            Return bitmap
        End Function
    End Class
End Namespace
