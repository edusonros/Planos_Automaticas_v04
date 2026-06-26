Imports System.IO
Imports System.Windows.Forms

Public NotInheritable Class AppPaths
    Private Sub New()
    End Sub

    Public Shared ReadOnly Property StartupRoot As String
        Get
            Return SafeFullPath(Application.StartupPath)
        End Get
    End Property

    Public Shared ReadOnly Property WorkspaceRoot As String
        Get
            Dim roots As String() = {
                StartupRoot,
                Path.Combine(StartupRoot, ".."),
                Path.Combine(StartupRoot, "..", ".."),
                Path.Combine(StartupRoot, "..", "..", ".."),
                Path.Combine(StartupRoot, "..", "..", "..", "..")
            }

            For Each root In roots
                Dim normalized = SafeFullPath(root)
                If String.IsNullOrWhiteSpace(normalized) Then Continue For
                If Directory.Exists(Path.Combine(normalized, "Assets")) AndAlso
                   Directory.Exists(Path.Combine(normalized, "docs")) Then
                    Return normalized
                End If
            Next

            Return StartupRoot
        End Get
    End Property

    Public Shared ReadOnly Property AssetsRoot As String
        Get
            Return Path.Combine(WorkspaceRoot, "Assets")
        End Get
    End Property

    Public Shared ReadOnly Property MetadataAssetsRoot As String
        Get
            Return Path.Combine(AssetsRoot, "Metadata")
        End Get
    End Property

    Public Shared ReadOnly Property WelcomeAssetsRoot As String
        Get
            Return Path.Combine(AssetsRoot, "Welcome")
        End Get
    End Property

    Public Shared ReadOnly Property DocsRoot As String
        Get
            Return Path.Combine(WorkspaceRoot, "docs")
        End Get
    End Property

    Public Shared ReadOnly Property LogsRoot As String
        Get
            Return Path.Combine(WorkspaceRoot, "logs")
        End Get
    End Property

    Public Shared ReadOnly Property ConfigRoot As String
        Get
            Return Path.Combine(WorkspaceRoot, "config")
        End Get
    End Property

    Public Shared ReadOnly Property PlantillasRoot As String
        Get
            Return Path.Combine(WorkspaceRoot, "plantillas")
        End Get
    End Property

    Public Shared ReadOnly Property LocalConradTemplatesRoot As String
        Get
            Dim startupCandidate = Path.Combine(StartupRoot, "plantillas", "Conrad")
            If Directory.Exists(startupCandidate) Then Return startupCandidate

            Dim workspaceCandidate = Path.Combine(PlantillasRoot, "Conrad")
            Return workspaceCandidate
        End Get
    End Property

    Public Shared Function ResolveMetadataAsset(fileName As String) As String
        Return Path.Combine(MetadataAssetsRoot, fileName)
    End Function

    Public Shared Function ResolveWelcomeAsset(fileName As String) As String
        Return Path.Combine(WelcomeAssetsRoot, fileName)
    End Function

    Public Shared Function ResolveLocalTemplate(fileName As String) As String
        Return Path.Combine(LocalConradTemplatesRoot, fileName)
    End Function

    Private Shared Function SafeFullPath(inputPath As String) As String
        Try
            Return IO.Path.GetFullPath(inputPath)
        Catch
            Return String.Empty
        End Try
    End Function
End Class
