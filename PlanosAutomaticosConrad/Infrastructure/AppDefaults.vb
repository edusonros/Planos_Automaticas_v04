Imports System.IO
Imports System.Diagnostics

Public NotInheritable Class AppDefaults
    Private Sub New()
    End Sub

    Public Const TemplateRoot As String = "C:\Program Files\Siemens\Solid Edge 2026\Template\Conrad\"
    Public Const DefaultOutputFolderName As String = "OUT_DFT"

    Public Shared ReadOnly Property DefaultA3Template As String
        Get
            Return ResolveTemplatePath("A3 Plantilla.dft")
        End Get
    End Property

    Public Shared ReadOnly Property DefaultA4Template As String
        Get
            Return ResolveTemplatePath("A4 Plantilla.dft")
        End Get
    End Property

    Public Shared ReadOnly Property DefaultA2Template As String
        Get
            Return ResolveTemplatePath("A2 Plantilla.dft")
        End Get
    End Property

    Public Shared ReadOnly Property DefaultA1Template As String
        Get
            Return ResolveTemplatePath("A1 Plantilla.dft")
        End Get
    End Property

    Public Shared ReadOnly Property DefaultCleanTemplate As String
        Get
            Return ResolveTemplatePath("DXF_LIMPIO.dft")
        End Get
    End Property

    Private Shared Function ResolveTemplatePath(fileName As String) As String
        Dim localPath As String = AppPaths.ResolveLocalTemplate(fileName)
        If File.Exists(localPath) Then Return localPath

        Dim legacyPath As String = Path.Combine(TemplateRoot, fileName)
        If File.Exists(legacyPath) Then
            Trace.WriteLine("[APPDEFAULTS][TEMPLATE_FALLBACK] local_missing=" & localPath & " legacy=" & legacyPath)
            Return legacyPath
        End If

        Trace.WriteLine("[APPDEFAULTS][TEMPLATE_MISSING] local_missing=" & localPath & " legacy_missing=" & legacyPath)
        Return localPath
    End Function
End Class
