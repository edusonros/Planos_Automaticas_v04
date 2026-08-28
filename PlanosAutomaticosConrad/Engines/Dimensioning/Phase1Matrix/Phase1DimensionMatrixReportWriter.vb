Option Strict Off

Imports System
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text

Namespace Phase1Dimensioning

  Public NotInheritable Class Phase1DimensionMatrixReportWriter
    Private Sub New()
    End Sub

    Public Shared Function WriteDocumentReport(docResult As Phase1DimensionDocumentResult) As String
      If docResult Is Nothing Then Return String.Empty

      Dim reportPath As String = MasterOutputPathService.BuildTextLogPath(
        If(Not String.IsNullOrWhiteSpace(docResult.DftPath), docResult.DftPath, docResult.DftOriginal))

      Dim sb As New StringBuilder()
      sb.AppendLine("## Resumen Phase1 Matriz")
      sb.AppendLine("EngineTag=" & Phase1DevelopmentCheckpoint.Tag)
      sb.AppendLine("OutputFolder=" & MasterOutputPathService.GetSessionFolder())
      sb.AppendLine("DFT_Original=" & If(docResult.DftOriginal, ""))
      sb.AppendLine("DFT=" & If(docResult.DftPath, ""))
      sb.AppendLine("Processed=" & docResult.Processed.ToString())
      sb.AppendLine("Saved=" & docResult.Saved.ToString())
      sb.AppendLine("ViewsScanned=" & docResult.ViewsScanned.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("ViewsExcluded=" & docResult.ViewsExcluded.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("PrincipalView=" & If(docResult.PrincipalViewName, ""))
      sb.AppendLine("PrincipalSelection=" & If(docResult.PrincipalSelectionNote, ""))
      sb.AppendLine("DimensionsAccepted=" & docResult.DimensionsAccepted.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("DimensionsRejected=" & docResult.DimensionsRejected.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("DimensionsSkipped=" & docResult.DimensionsSkipped.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("DimensionsColoredBlue=" & docResult.DimensionsColoredBlue.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("ComErrors=" & docResult.ComErrors.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("DimensionAuditReport=" & If(docResult.DimensionAuditReportPath, ""))
      sb.AppendLine()
      AppendFilterCatalog(sb)
      AppendRejectionSummary(sb, docResult.Attempts)
      sb.AppendLine()
      If docResult.ViewAuditLines IsNot Nothing AndAlso docResult.ViewAuditLines.Count > 0 Then
        sb.AppendLine("## Vistas analizadas")
        For Each line In docResult.ViewAuditLines
          sb.AppendLine(line)
        Next
        sb.AppendLine()
      End If
      AppendTrackEngancheSummary(sb, docResult.Attempts)
      sb.AppendLine()
      sb.AppendLine("## Intentos")
      For Each attempt In docResult.Attempts
        sb.AppendLine(
          "rule=" & attempt.RuleId.ToString() &
          " | " & If(attempt.RuleName, "") &
          " | view=" & If(attempt.ViewName, "") &
          " | method=" & If(attempt.MethodName, "") &
          " | accepted=" & attempt.Accepted.ToString() &
          " | created=" & attempt.Created.ToString() &
          " | value=" & Fmt(attempt.CreatedValue) &
          " | expected=" & Fmt(attempt.ExpectedModelValue) &
          " | hSpan=" & Fmt(attempt.HorizontalSpan) &
          " | vSpan=" & Fmt(attempt.VerticalSpan) &
          " | connected=" & attempt.Connected.ToString() &
          " | visible=" & attempt.Visible.ToString() &
          " | sheetSafe=" & attempt.SheetSafe.ToString() &
          " | placement=" & If(attempt.PlacementStatus, "") &
          " | track_raw_mm=" & FmtMetersAsMm(attempt.TrackDistanceAtRawMeters) &
          " | track_create_mm=" & FmtMetersAsMm(attempt.TrackDistanceAtCreateMeters) &
          " | track_accept_mm=" & FmtMetersAsMm(attempt.TrackDistanceMeters) &
          " | reject=" & If(attempt.RejectReason, "") &
          " | filter=" & If(attempt.RemovedByFilter, Phase1DimensionFilterCatalog.GetFilterLabel(attempt.RejectReason)) &
          " | notes=" & If(attempt.Notes, ""))
      Next
      File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8)
      Return reportPath
    End Function

    Private Shared Sub AppendFilterCatalog(sb As StringBuilder)
      sb.AppendLine("## Filtros activos (Matriz Fase 1)")
      For Each stageGroup In Phase1DimensionFilterCatalog.GetAllFilters().GroupBy(Function(f) f.Stage).OrderBy(Function(g) g.Key)
        sb.AppendLine("### " & stageGroup.Key)
        For Each filterDef In stageGroup
          sb.AppendLine(filterDef.Code &
                        " | " & filterDef.Label &
                        " | " & If(filterDef.DeletesDimension, "ELIMINA cota", "evita crear / salta") &
                        " | " & filterDef.Description)
        Next
      Next
    End Sub

    Private Shared Sub AppendTrackEngancheSummary(sb As StringBuilder, attempts As IEnumerable(Of Phase1DimensionAttempt))
      sb.AppendLine("## TrackDistance al enganche (Solid Edge, metros / mm)")
      sb.AppendLine("track_raw = SDK justo tras crear; track_create = tras ajuste preferido (+66/26/11 mm); track_accept = al aceptar.")
      Dim created = If(attempts Is Nothing, New List(Of Phase1DimensionAttempt)(),
                       attempts.Where(Function(a) a IsNot Nothing AndAlso a.Created).ToList())
      If created.Count = 0 Then
        sb.AppendLine("(sin cotas creadas)")
        Return
      End If
      For Each attempt In created
        sb.AppendLine(Phase1DimensionTrackEngancheLogger.FormatTrackLine(attempt))
      Next
    End Sub

    Private Shared Sub AppendRejectionSummary(sb As StringBuilder, attempts As IEnumerable(Of Phase1DimensionAttempt))
      sb.AppendLine("## Rechazos por filtro")
      If attempts Is Nothing Then
        sb.AppendLine("(sin intentos)")
        Return
      End If

      Dim rejected = attempts.Where(Function(a) a IsNot Nothing AndAlso Not a.Accepted AndAlso Not String.IsNullOrWhiteSpace(a.RejectReason)).ToList()
      If rejected.Count = 0 Then
        sb.AppendLine("(sin rechazos)")
        Return
      End If

      For Each grp In rejected.GroupBy(Function(a) a.RejectReason).OrderByDescending(Function(g) g.Count())
        Dim code As String = grp.Key
        Dim definition = Phase1DimensionFilterCatalog.TryGetFilter(code)
        sb.AppendLine(code &
                      " | " & Phase1DimensionFilterCatalog.GetFilterLabel(code) &
                      " | n=" & grp.Count().ToString(CultureInfo.InvariantCulture) &
                      " | elimina=" & If(definition IsNot Nothing AndAlso definition.DeletesDimension, "SI", "NO"))
      Next
    End Sub

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return ""
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function FmtMetersAsMm(meters As Double) As String
      If Double.IsNaN(meters) Then Return ""
      Return (meters * 1000.0R).ToString("0.###", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
