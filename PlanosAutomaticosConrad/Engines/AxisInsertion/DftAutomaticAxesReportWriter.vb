Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text

Namespace AxisInsertion

    ''' <summary>insertar ejes automáticos en DFT — escritor de log TXT.</summary>
    Public NotInheritable Class DftAutomaticAxesReportWriter
        Private Sub New()
        End Sub

        Public Shared Function Write(result As DftAutomaticAxesResult) As String
            If result Is Nothing Then Throw New ArgumentNullException(NameOf(result))
            If String.IsNullOrWhiteSpace(result.DftPath) Then
                result.LogPath = String.Empty
                Return String.Empty
            End If

            Dim directory As String = Path.GetDirectoryName(result.DftPath)
            If String.IsNullOrWhiteSpace(directory) Then directory = Environment.CurrentDirectory
            Dim baseName As String = Path.GetFileNameWithoutExtension(result.DftPath)
            Dim logPath As String = Path.Combine(directory, baseName & "_ejes_automaticos_dft.txt")
            result.LogPath = logPath

            Dim sb As New StringBuilder()
            AppendHeader(sb, result)
            AppendSettings(sb, result)
            AppendSheets(sb, result)
            AppendDrawingViews(sb, result)
            AppendGeometryCircles(sb, result)
            AppendCenterMarksExisting(sb, result)
            AppendCenterMarksCreated(sb, result)
            AppendCenterLinesExisting(sb, result)
            AppendCenterLinesCreated(sb, result)
            AppendSummary(sb, result)

            File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8)
            Return logPath
        End Function

        Private Shared Sub AppendHeader(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[HEADER]")
            sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
            sb.AppendLine("Funcion=insertar ejes automáticos en DFT")
            sb.AppendLine("DftPath=" & result.DftPath)
            sb.AppendLine("SolidEdgeVersion=" & If(String.IsNullOrWhiteSpace(result.SolidEdgeVersion), "(desconocida)", result.SolidEdgeVersion))
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendSettings(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[SETTINGS]")
            Dim settings = result.Settings
            If settings Is Nothing Then settings = New DftAutomaticAxesSettings()
            sb.AppendLine("Modo=" & settings.Mode)
            sb.AppendLine("CrearCenterMarks=" & settings.CreateCenterMarks.ToString())
            sb.AppendLine("CrearCenterLines=" & settings.CreateCenterLines.ToString())
            sb.AppendLine("CrearAxialCenterLines=" & settings.CreateAxialCenterLines.ToString())
            sb.AppendLine("ExcluirIsometricas=" & settings.ExcludeIsometric.ToString())
            sb.AppendLine("MinCircleRadiusSheet=" & settings.MinCircleRadiusSheet.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("DuplicateToleranceSheet=" & settings.DuplicateToleranceSheet.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("EnablePhase2Diagnostics=" & settings.EnablePhase2Diagnostics.ToString())
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendSheets(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[SHEETS]")
            For i As Integer = 0 To result.Sheets.Count - 1
                sb.AppendLine("Index=" & (i + 1).ToString(CultureInfo.InvariantCulture) & " Name=" & result.Sheets(i))
            Next
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendDrawingViews(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[DRAWINGVIEWS]")
            For Each view In result.Views
                sb.AppendLine(
                    "Sheet=" & view.SheetName &
                    " ViewIndex=" & view.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                    " ViewName=" & view.ViewName &
                    " Type=" & view.ViewType &
                    " Scale=" & Fmt(view.ScaleFactor) &
                    " BBox=(" & Fmt(view.BboxMinX) & ";" & Fmt(view.BboxMinY) & ")-(" & Fmt(view.BboxMaxX) & ";" & Fmt(view.BboxMaxY) & ")" &
                    " IsometricSkip=" & view.IsometricSkip.ToString() &
                    If(String.IsNullOrWhiteSpace(view.SkipReason), "", " Reason=" & view.SkipReason))
            Next
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendGeometryCircles(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[GEOMETRY_CIRCLES]")
            For Each circle In result.Circles
                sb.AppendLine(
                    "View=" & circle.ViewName &
                    " Index=" & circle.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                    " Raw=(" & Fmt(circle.RawCenterX) & ";" & Fmt(circle.RawCenterY) & ")" &
                    " Sheet=(" & Fmt(circle.SheetCenterX) & ";" & Fmt(circle.SheetCenterY) & ")" &
                    " RadiusSheet=" & Fmt(circle.RadiusSheet) &
                    " Decision=" & circle.Decision.ToString() &
                    If(String.IsNullOrWhiteSpace(circle.Notes), "", " Notes=" & circle.Notes))
            Next
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendCenterMarksExisting(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[CENTERMARKS_EXISTING]")
            For Each mark In result.CenterMarks
                If Not mark.IsExisting Then Continue For
                sb.AppendLine(
                    "Sheet=" & mark.SheetName &
                    " View=" & mark.ViewName &
                    " Center=(" & Fmt(mark.CenterX) & ";" & Fmt(mark.CenterY) & ")" &
                    " Range=(" & Fmt(mark.RangeMinX) & ";" & Fmt(mark.RangeMinY) & ")-(" & Fmt(mark.RangeMaxX) & ";" & Fmt(mark.RangeMaxY) & ")" &
                    " ConnectObject=" & If(mark.ConnectObjectType, "(none)") &
                    " KeyPointCount=" & mark.KeyPointCount.ToString(CultureInfo.InvariantCulture))
            Next
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendCenterMarksCreated(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[CENTERMARKS_CREATED]")
            For Each mark In result.CenterMarks
                If mark.IsExisting Then Continue For
                sb.AppendLine(
                    "View=" & mark.ViewName &
                    " CircleIndex=" & mark.CircleIndex.ToString(CultureInfo.InvariantCulture) &
                    " Method=" & mark.SdkMethod &
                    " Center=(" & Fmt(mark.CenterX) & ";" & Fmt(mark.CenterY) & ")" &
                    " Range=(" & Fmt(mark.RangeMinX) & ";" & Fmt(mark.RangeMinY) & ")-(" & Fmt(mark.RangeMaxX) & ";" & Fmt(mark.RangeMaxY) & ")" &
                    " KeyPointCount=" & mark.KeyPointCount.ToString(CultureInfo.InvariantCulture) &
                    " ConnectObject=" & If(mark.ConnectObjectType, "(none)") &
                    " Status=" & mark.Status.ToString() &
                    If(String.IsNullOrWhiteSpace(mark.Notes), "", " Notes=" & mark.Notes))
            Next
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendCenterLinesExisting(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[CENTERLINES_EXISTING]")
            For Each line In result.CenterLines
                If Not line.IsExisting Then Continue For
                sb.AppendLine(
                    "Sheet=" & line.SheetName &
                    " Orientation=" & line.Orientation &
                    " Start=(" & Fmt(line.StartX) & ";" & Fmt(line.StartY) & ")" &
                    " End=(" & Fmt(line.EndX) & ";" & Fmt(line.EndY) & ")")
            Next
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendCenterLinesCreated(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[CENTERLINES_CREATED]")
            For Each line In result.CenterLines
                If line.IsExisting Then Continue For
                sb.AppendLine(
                    "View=" & line.ViewName &
                    " Orientation=" & line.Orientation &
                    " Method=" & line.SdkMethod &
                    " Start=(" & Fmt(line.StartX) & ";" & Fmt(line.StartY) & ")" &
                    " End=(" & Fmt(line.EndX) & ";" & Fmt(line.EndY) & ")" &
                    " Status=" & line.Status.ToString() &
                    If(String.IsNullOrWhiteSpace(line.Notes), "", " Notes=" & line.Notes))
            Next
            sb.AppendLine()
        End Sub

        Private Shared Sub AppendSummary(sb As StringBuilder, result As DftAutomaticAxesResult)
            sb.AppendLine("[SUMMARY]")
            For Each pair In result.Summary
                sb.AppendLine(pair.Key & "=" & pair.Value.ToString(CultureInfo.InvariantCulture))
            Next
            If result.PendingSdk.Count > 0 Then
                sb.AppendLine("PendientesSDK=" & String.Join(" | ", result.PendingSdk.ToArray()))
            End If
            If result.ComErrors.Count > 0 Then
                sb.AppendLine("ErroresCOM=" & String.Join(" | ", result.ComErrors.ToArray()))
            End If
        End Sub

        Private Shared Function Fmt(value As Double) As String
            If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return "n/a"
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function
    End Class

End Namespace
