Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text

Public NotInheritable Class DftDimensionsAnalysisReportWriter
    Private Sub New()
    End Sub

    Public Shared Function BuildLogPath(dftPath As String) As String
        Return BuildDiagnosticLogPath(dftPath, "_analisis_dft_y_dimensions.txt")
    End Function

    Public Shared Function BuildAnchoringLabLogPath(dftPath As String) As String
        Return BuildDiagnosticLogPath(dftPath, "_laboratorio_enganche_cotas.txt")
    End Function

    Public Shared Function BuildDisconnectedLogPath(dftPath As String) As String
        Return BuildDiagnosticLogPath(dftPath, "_diagnostico_cotas_desconectadas.txt")
    End Function

    ''' <summary>
    ''' Prioriza la carpeta de sesión local (C:\logs y planos nuevos\...) cuando está activa;
    ''' si no, intenta junto al DFT. En NAS sin permiso de escritura la sesión evita el fallo.
    ''' </summary>
    Private Shared Function BuildDiagnosticLogPath(dftPath As String, suffix As String) As String
        If String.IsNullOrWhiteSpace(dftPath) Then Return String.Empty
        Dim name As String = Path.GetFileNameWithoutExtension(dftPath)
        If String.IsNullOrWhiteSpace(name) Then name = "dft"
        Dim fileName As String = name & suffix

        Dim sessionFolder As String = MasterOutputPathService.CurrentSessionFolder
        If Not String.IsNullOrWhiteSpace(sessionFolder) Then
            Return Path.Combine(sessionFolder, fileName)
        End If

        Dim folder As String = Path.GetDirectoryName(dftPath)
        If String.IsNullOrWhiteSpace(folder) Then folder = Environment.CurrentDirectory
        Return Path.Combine(folder, fileName)
    End Function

    Public Shared Function Save(logPath As String, content As String) As String
        If String.IsNullOrWhiteSpace(logPath) Then Return String.Empty

        Dim primaryError As Exception = Nothing
        Try
            WriteLogFile(logPath, content)
            Return logPath
        Catch ex As Exception
            primaryError = ex
        End Try

        Dim fallbackPath As String = MasterOutputPathService.BuildPath(Path.GetFileName(logPath))
        If String.IsNullOrWhiteSpace(fallbackPath) OrElse
           String.Equals(fallbackPath, logPath, StringComparison.OrdinalIgnoreCase) Then
            Throw New IOException(
                "No se pudo escribir el log en '" & logPath & "'. " &
                If(primaryError IsNot Nothing, primaryError.Message, "Error desconocido."),
                primaryError)
        End If

        WriteLogFile(fallbackPath, content)
        Return fallbackPath
    End Function

    Private Shared Sub WriteLogFile(logPath As String, content As String)
        Dim dir As String = Path.GetDirectoryName(logPath)
        If Not String.IsNullOrWhiteSpace(dir) AndAlso Not Directory.Exists(dir) Then
            Directory.CreateDirectory(dir)
        End If
        File.WriteAllText(logPath, content, Encoding.UTF8)
    End Sub

    Public Shared Function BuildHeader(result As DftDimensionsAnalysisResult) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("[HEADER]")
        sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
        sb.AppendLine("Ruta DFT=" & result.DftPath)
        sb.AppendLine("Version Solid Edge=" & If(String.IsNullOrWhiteSpace(result.SolidEdgeVersion), "NO_DISPONIBLE", result.SolidEdgeVersion))
        sb.AppendLine("Nombre funcion=analisis del dft y sus dimensions")
        sb.AppendLine("Modo=SOLO_LECTURA")
        sb.AppendLine()
        Return sb.ToString()
    End Function

    Public Shared Function BuildAnchoringLabHeader(result As DftDimensionAnchoringLabResult) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("[HEADER]")
        sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
        sb.AppendLine("Nombre funcion=EstudiarEngancheCotasLaboratorio")
        sb.AppendLine("Ruta DFT=" & result.DftPath)
        sb.AppendLine("Version Solid Edge=" & If(String.IsNullOrWhiteSpace(result.SolidEdgeVersion), "NO_DISPONIBLE", result.SolidEdgeVersion))
        sb.AppendLine("Hoja indice trabajo=" & result.SheetIndex.ToString(CultureInfo.InvariantCulture) &
                      " com=" & result.ComSheetIndex.ToString(CultureInfo.InvariantCulture) &
                      " nombre=" & If(result.SheetName, ""))
        sb.AppendLine("Cota indice=" & result.DimensionIndex.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Modo=" & DftDimensionAnchoringLabEngine.DescribeRepairModePublic(result))
        sb.AppendLine("Nota=El DFT no se guarda automaticamente")
        sb.AppendLine()
        Return sb.ToString()
    End Function

    Public Shared Function BuildDisconnectedHeader(result As DftDimensionsAnalysisResult) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("[HEADER]")
        sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
        sb.AppendLine("Nombre funcion=DiagnosticarCotasDesconectadasTrasCambioFuenteDft")
        sb.AppendLine("Ruta DFT=" & result.DftPath)
        sb.AppendLine("Version Solid Edge=" & If(String.IsNullOrWhiteSpace(result.SolidEdgeVersion), "NO_DISPONIBLE", result.SolidEdgeVersion))
        sb.AppendLine("Modo=SOLO_LECTURA")
        sb.AppendLine()
        Return sb.ToString()
    End Function
End Class
