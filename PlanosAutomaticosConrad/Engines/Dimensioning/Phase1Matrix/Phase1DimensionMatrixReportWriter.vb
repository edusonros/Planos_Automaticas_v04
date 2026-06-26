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
      sb.AppendLine("OutputFolder=" & MasterOutputPathService.GetSessionFolder())
      sb.AppendLine("DFT_Original=" & If(docResult.DftOriginal, ""))
      sb.AppendLine("DFT=" & If(docResult.DftPath, ""))
      sb.AppendLine("Processed=" & docResult.Processed.ToString())
      sb.AppendLine("Saved=" & docResult.Saved.ToString())
      sb.AppendLine("ViewsScanned=" & docResult.ViewsScanned.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("ViewsExcluded=" & docResult.ViewsExcluded.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("PrincipalView=" & If(docResult.PrincipalViewName, ""))
      sb.AppendLine("DimensionsAccepted=" & docResult.DimensionsAccepted.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("DimensionsRejected=" & docResult.DimensionsRejected.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("DimensionsSkipped=" & docResult.DimensionsSkipped.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("DimensionsColoredBlue=" & docResult.DimensionsColoredBlue.ToString(CultureInfo.InvariantCulture))
      sb.AppendLine("ComErrors=" & docResult.ComErrors.ToString(CultureInfo.InvariantCulture))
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
          " | reject=" & If(attempt.RejectReason, "") &
          " | notes=" & If(attempt.Notes, ""))
      Next
      File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8)
      Return reportPath
    End Function

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return ""
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
