Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq

Namespace UnifiedDimensioning

    Public NotInheritable Class UnifiedDimensioningReportWriter
        Private Sub New()
        End Sub

        Public Shared Function Write(result As UnifiedDimensioningResult,
                                     outputFolder As String) As String
            If result Is Nothing Then Return String.Empty
            Dim targetFolder = outputFolder
            If String.IsNullOrWhiteSpace(targetFolder) Then
                Try
                    targetFolder = Path.GetDirectoryName(result.DftPath)
                Catch
                    targetFolder = ""
                End Try
            End If
            If String.IsNullOrWhiteSpace(targetFolder) Then Return String.Empty

            Directory.CreateDirectory(targetFolder)
            Dim reportPath As String = MasterOutputPathService.BuildTextLogPath(result.DftPath)

            Dim lines As New List(Of String)()
            lines.Add("UNIFIED DIMENSIONING V1 REPORT")
            lines.Add("GeneratedAt=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
            lines.Add("DFT=" & result.DftPath)
            lines.Add("SheetsProcessed=" & result.SheetsProcessed.ToString(CultureInfo.InvariantCulture))
            lines.Add("ViewsDetected=" & result.ViewsDetected.ToString(CultureInfo.InvariantCulture))
            lines.Add("ViewsSelected=" & result.ViewsSelected.ToString(CultureInfo.InvariantCulture))
            lines.Add("RawCandidatesGenerated=" & result.RawCandidatesGenerated.ToString(CultureInfo.InvariantCulture))
            lines.Add("CandidatesGenerated=" & result.CandidatesGenerated.ToString(CultureInfo.InvariantCulture))
            lines.Add("CandidatesAfterDedup=" & result.CandidatesAfterDedup.ToString(CultureInfo.InvariantCulture))
            lines.Add("CandidatesSkippedBeforeCreate=" & result.CandidatesSkippedBeforeCreate.ToString(CultureInfo.InvariantCulture))
            lines.Add("DimensionsCreated=" & result.DimensionsCreated.ToString(CultureInfo.InvariantCulture))
            lines.Add("DimensionsConnected=" & result.DimensionsConnected.ToString(CultureInfo.InvariantCulture))
            lines.Add("DimensionsFloatingVisible=" & result.DimensionsFloatingVisible.ToString(CultureInfo.InvariantCulture))
            lines.Add("DimensionsDeleted=" & result.DimensionsDeleted.ToString(CultureInfo.InvariantCulture))
            lines.Add("DimensionsFailed=" & result.DimensionsFailed.ToString(CultureInfo.InvariantCulture))
            lines.Add("DuplicatesDroppedPre=" & result.DuplicatesDroppedPre.ToString(CultureInfo.InvariantCulture))
            lines.Add("DuplicatesDroppedPost=" & result.DuplicatesDroppedPost.ToString(CultureInfo.InvariantCulture))
            lines.Add("FlatDetected=" & result.FlatDetected.ToString())
            lines.Add("FlatPrimaryView=" & result.FlatPrimaryViewName)
            lines.Add("FlatCandidates=" & result.FlatCandidateCount.ToString(CultureInfo.InvariantCulture))
            lines.Add("FlatCreated=" & result.FlatCreatedCount.ToString(CultureInfo.InvariantCulture))
            lines.Add("FlatConnected=" & result.FlatConnectedCount.ToString(CultureInfo.InvariantCulture))
            lines.Add("FlatDeleted=" & result.FlatDeletedCount.ToString(CultureInfo.InvariantCulture))
            lines.Add("FlatFailed=" & result.FlatFailedCount.ToString(CultureInfo.InvariantCulture))
            If Not String.IsNullOrWhiteSpace(result.FlatFailedReason) Then lines.Add("FlatFailedReason=" & result.FlatFailedReason)
            If Not String.IsNullOrWhiteSpace(result.StudyPath) Then lines.Add("Study=" & result.StudyPath)
            If Not String.IsNullOrWhiteSpace(result.ExecutionPath) Then lines.Add("Execution=" & result.ExecutionPath)
            If Not String.IsNullOrWhiteSpace(result.SdkMatrixPath) Then lines.Add("SDKMatrix=" & result.SdkMatrixPath)
            lines.Add("")

            lines.Add("TrackDistanceFailuresByReason:")
            For Each kv In result.TrackDistanceFailuresByReason.OrderBy(Function(x) x.Key)
                lines.Add("  " & kv.Key & "=" & kv.Value.ToString(CultureInfo.InvariantCulture))
            Next
            lines.Add("")

            lines.Add("CandidateStatsByType:")
            For Each kv In result.CandidateStatsByType.OrderBy(Function(x) x.Key)
                lines.Add("  " & kv.Key & "=" & kv.Value.ToString(CultureInfo.InvariantCulture))
            Next
            lines.Add("")

            lines.Add("[UNIDIM][SUMMARY][VIEW]")
            For Each viewSummary In result.ViewSummaries.OrderBy(Function(v) v.ViewIndex)
                lines.Add("View=" & viewSummary.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                          " Name=" & viewSummary.ViewName &
                          " Role=" & viewSummary.Role &
                          " Profile=" & viewSummary.ProfileName &
                          " Score=" & viewSummary.Score.ToString(CultureInfo.InvariantCulture) &
                          " Selected=" & viewSummary.Selected.ToString() &
                          " Flat=" & viewSummary.IsFlatLikely.ToString() &
                          " TrueFlat=" & viewSummary.IsTrueFlat.ToString() &
                          " BBoxSuspect=" & viewSummary.BboxSuspect.ToString())
                lines.Add("BBox=" & viewSummary.BboxText)
                lines.Add("Geom H=" & viewSummary.HorizontalLines.ToString(CultureInfo.InvariantCulture) &
                          " V=" & viewSummary.VerticalLines.ToString(CultureInfo.InvariantCulture) &
                          " I=" & viewSummary.InclinedLines.ToString(CultureInfo.InvariantCulture) &
                          " C=" & viewSummary.Circles.ToString(CultureInfo.InvariantCulture) &
                          " A=" & viewSummary.Arcs.ToString(CultureInfo.InvariantCulture) &
                          " S=" & viewSummary.Splines.ToString(CultureInfo.InvariantCulture))
                lines.Add("CandidatesGenerated=" & viewSummary.CandidatesGenerated.ToString(CultureInfo.InvariantCulture) &
                          " CandidatesAfterDedup=" & viewSummary.CandidatesAfterDedup.ToString(CultureInfo.InvariantCulture) &
                          " CandidatesSkippedBeforeCreate=" & viewSummary.CandidatesSkippedBeforeCreate.ToString(CultureInfo.InvariantCulture) &
                          " Created=" & viewSummary.Created.ToString(CultureInfo.InvariantCulture) &
                          " Connected=" & viewSummary.Connected.ToString(CultureInfo.InvariantCulture) &
                          " Floating=" & viewSummary.FloatingVisible.ToString(CultureInfo.InvariantCulture) &
                          " Deleted=" & viewSummary.Deleted.ToString(CultureInfo.InvariantCulture) &
                          " Failed=" & viewSummary.Failed.ToString(CultureInfo.InvariantCulture))
                For Each note In viewSummary.Notes
                    lines.Add("Note=" & note)
                Next
                lines.Add("")
            Next

            lines.Add("[UNIDIM][SUMMARY][DOC]")
            For Each warningText In result.Warnings
                lines.Add("Warning=" & warningText)
            Next
            For Each errorText In result.Errors
                lines.Add("Error=" & errorText)
            Next
            lines.Add("")
            lines.Add("CANDIDATE_TABLE")
            For Each info In result.Candidates
                If info Is Nothing OrElse info.Candidate Is Nothing Then Continue For
                lines.Add(String.Join(" | ", {
                    "View=" & info.ViewName,
                    "Name=" & info.Candidate.Name,
                    "Type=" & info.Candidate.Kind.ToString(),
                    "Expected=" & Math.Round(info.Candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture),
                    "Method=" & info.Candidate.PreferredMethod,
                    "Priority=" & info.Priority.ToString(CultureInfo.InvariantCulture),
                    "State=" & info.ResultState.ToString(),
                    "Reason=" & info.ResultReason
                }))
            Next

            File.WriteAllLines(reportPath, lines)
            Return reportPath
        End Function
    End Class

End Namespace
