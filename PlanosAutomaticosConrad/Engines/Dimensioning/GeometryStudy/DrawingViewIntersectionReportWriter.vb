Option Strict Off

Imports System
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text

Namespace GeometryStudy

    Public NotInheritable Class DrawingViewIntersectionReportWriter
        Private Sub New()
        End Sub

        Public Shared Sub WriteDftArtifacts(result As IntersectionStudyDftResult, outputFolder As String)
            If result Is Nothing OrElse String.IsNullOrWhiteSpace(outputFolder) Then Return
            Directory.CreateDirectory(outputFolder)

            Dim sourceName = If(Not String.IsNullOrWhiteSpace(result.DftOriginal), result.DftOriginal, result.DftPath)
            Dim txtPath As String = MasterOutputPathService.BuildTextLogPath(sourceName)
            Dim candCsv As String = MasterOutputPathService.BuildCsvPath(sourceName)

            Dim txt As New StringBuilder()
            txt.AppendLine("[INTERSECT][SUMMARY]")
            txt.AppendLine("OutputFolder=" & MasterOutputPathService.GetSessionFolder())
            txt.AppendLine("DFT_Original=" & If(result.DftOriginal, ""))
            txt.AppendLine("DFT=" & result.DftPath)
            txt.AppendLine("Exists=" & result.Exists.ToString())
            txt.AppendLine("SheetsProcessed=" & result.SheetsProcessed.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("ViewsProcessed=" & result.ViewsProcessed.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("ViewsExcluded=" & result.ViewsExcluded.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("GeometryElements=" & result.GeometryElements.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("IntersectionsDetected=" & result.IntersectionsDetected.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("UsefulIntersections=" & result.UsefulIntersections.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("RejectedIntersections=" & result.RejectedIntersections.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("RectanglesDetected=" & result.RectanglesDetected.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("CandidatesDetected=" & result.CandidatesDetected.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("")
            For Each note In result.Notes
                txt.AppendLine(note)
            Next
            File.WriteAllText(txtPath, txt.ToString(), Encoding.UTF8)

            Dim candidates As New StringBuilder()
            candidates.AppendLine("DftPath;SheetName;ViewIndex;ViewName;ViewType;CandidateId;CandidateType;Priority;PointAId;PointBId;RawXA;RawYA;RawXB;RawYB;SheetXA;SheetYA;SheetXB;SheetYB;NominalValue;Orientation;SuggestedSdkMethod;Reason;Risk;ShouldTestCreation;RejectReason;Notes")
            For Each item In result.Views.SelectMany(Function(v) v.DimensionCandidates)
                candidates.AppendLine(String.Join(";", {
                    Csv(item.DftPath), Csv(item.SheetName), Csv(item.ViewIndex.ToString(CultureInfo.InvariantCulture)), Csv(item.ViewName), Csv(item.ViewType),
                    Csv(item.CandidateId), Csv(item.CandidateType), Csv(item.Priority.ToString(CultureInfo.InvariantCulture)), Csv(item.PointAId), Csv(item.PointBId),
                    Csv(Fmt(item.RawXA)), Csv(Fmt(item.RawYA)), Csv(Fmt(item.RawXB)), Csv(Fmt(item.RawYB)),
                    Csv(Fmt(item.SheetXA)), Csv(Fmt(item.SheetYA)), Csv(Fmt(item.SheetXB)), Csv(Fmt(item.SheetYB)),
                    Csv(Fmt(item.NominalValue)), Csv(item.Orientation), Csv(item.SuggestedSdkMethod), Csv(item.Reason), Csv(item.Risk), Csv(item.ShouldTestCreation.ToString()), Csv(item.RejectReason), Csv(item.Notes)
                }))
            Next
            File.WriteAllText(candCsv, candidates.ToString(), Encoding.UTF8)

            result.TxtPath = txtPath
            result.GeometryCsvPath = String.Empty
            result.IntersectionsCsvPath = String.Empty
            result.RectanglesCsvPath = String.Empty
            result.CandidatesCsvPath = candCsv
        End Sub

        Public Shared Function WriteGlobalSummary(suite As IntersectionStudySuiteResult, outputFolder As String) As String
            If suite Is Nothing OrElse String.IsNullOrWhiteSpace(outputFolder) Then Return String.Empty
            Directory.CreateDirectory(outputFolder)
            Dim summaryPath = MasterOutputPathService.BuildGlobalSummaryPath("resumen_intersecciones.txt")
            Dim sb As New StringBuilder()
            sb.AppendLine("## Resumen global")
            sb.AppendLine("DFT procesados=" & suite.DftResults.Where(Function(d) d.Exists).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Views procesadas=" & suite.DftResults.Sum(Function(d) d.ViewsProcessed).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Views excluidas=" & suite.DftResults.Sum(Function(d) d.ViewsExcluded).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Intersecciones totales=" & suite.DftResults.Sum(Function(d) d.IntersectionsDetected).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Intersecciones utiles=" & suite.DftResults.Sum(Function(d) d.UsefulIntersections).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Intersecciones rechazadas=" & suite.DftResults.Sum(Function(d) d.RejectedIntersections).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Rectangulos detectados=" & suite.DftResults.Sum(Function(d) d.RectanglesDetected).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas candidatas=" & suite.DftResults.Sum(Function(d) d.CandidatesDetected).ToString(CultureInfo.InvariantCulture))
            File.WriteAllText(summaryPath, sb.ToString(), Encoding.UTF8)
            suite.GlobalSummaryPath = summaryPath
            Return summaryPath
        End Function

        Private Shared Function Csv(value As String) As String
            Return If(value, "").Replace(";", ",").Replace(vbCr, " ").Replace(vbLf, " ")
        End Function

        Private Shared Function Fmt(value As Double) As String
            If Double.IsNaN(value) Then Return ""
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function MakeSafeName(value As String) As String
            If String.IsNullOrWhiteSpace(value) Then Return "unknown"
            For Each ch In Path.GetInvalidFileNameChars()
                value = value.Replace(ch, "_"c)
            Next
            Return value
        End Function
    End Class

End Namespace
