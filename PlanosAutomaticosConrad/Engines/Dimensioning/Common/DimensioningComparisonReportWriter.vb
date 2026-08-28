Option Strict On

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports PlanosAutomaticosConrad.Phase1Dimensioning

Namespace DimensioningCommon
    Public NotInheritable Class DimensioningComparisonReportWriter
        Private Sub New()
        End Sub

        Public Shared Function WriteCsvRow(runResult As DimensioningRunResult, outputFolder As String) As String
            If runResult Is Nothing OrElse runResult.Metrics Is Nothing Then Return String.Empty
            If String.IsNullOrWhiteSpace(outputFolder) Then Return String.Empty

            Directory.CreateDirectory(outputFolder)
            Dim filePath As String = IO.Path.Combine(outputFolder, "dimensioning_comparison_metrics.csv")
            Dim writeHeader = Not File.Exists(filePath)
            Dim line = BuildCsvLine(runResult.Metrics)

            If writeHeader Then
                File.WriteAllLines(filePath, New String() {BuildCsvHeader(), line})
            Else
                File.AppendAllLines(filePath, New String() {line})
            End If

            Return filePath
        End Function

        Public Shared Function FromPhase1(docResult As Phase1DimensionDocumentResult,
                                          startedAt As DateTime,
                                          finishedAt As DateTime) As DimensioningRunResult
            Dim attempts = If(docResult?.Attempts, New List(Of Phase1DimensionAttempt)())
            Dim created = attempts.Where(Function(a) a IsNot Nothing AndAlso a.Created).Count()
            Dim connected = attempts.Where(Function(a) a IsNot Nothing AndAlso a.Created AndAlso a.Connected).Count()
            Dim floatingVisible = attempts.Where(Function(a) a IsNot Nothing AndAlso a.Created AndAlso Not a.Connected AndAlso a.Visible).Count()
            Dim floating = Math.Max(0, created - connected)
            Dim isometricSkipped = attempts.Where(Function(a) a IsNot Nothing AndAlso
                                                      String.Equals(a.RejectReason, "VIEW_SKIP", StringComparison.OrdinalIgnoreCase) AndAlso
                                                      Not String.IsNullOrWhiteSpace(a.Notes) AndAlso
                                                      a.Notes.IndexOf("SkippedIsometric", StringComparison.OrdinalIgnoreCase) >= 0).Count()
            Dim creationFailed = attempts.Where(Function(a) a IsNot Nothing AndAlso
                                                    String.Equals(a.RejectReason, "CREATE_FAIL", StringComparison.OrdinalIgnoreCase)).Count()
            Dim protectedZone = attempts.Where(Function(a) a IsNot Nothing AndAlso
                                                   String.Equals(a.RejectReason, "REJECT_PROTECTED_ZONE", StringComparison.OrdinalIgnoreCase)).Count()
            Dim refInvalid = attempts.Where(Function(a) a IsNot Nothing AndAlso
                                                Not String.IsNullOrWhiteSpace(a.RejectReason) AndAlso
                                                a.RejectReason.IndexOf("REF_INVALID", StringComparison.OrdinalIgnoreCase) >= 0).Count()
            Dim placementFailed = attempts.Where(Function(a) a IsNot Nothing AndAlso
                                                     (String.Equals(a.RejectReason, "TRANSFORM_FAIL", StringComparison.OrdinalIgnoreCase) OrElse
                                                      String.Equals(a.RejectReason, "REJECT_UNSAFE", StringComparison.OrdinalIgnoreCase))).Count()
            Dim dimsDeleted = attempts.Where(Function(a) a IsNot Nothing AndAlso a.Created AndAlso Not a.Accepted).Count()
            Dim viewsDetected = If(docResult Is Nothing, 0, docResult.ViewsScanned)
            Dim viewsRejected = If(docResult Is Nothing, 0, docResult.ViewsExcluded)

            Dim metrics As New DimensioningRunMetrics With {
                .EngineKind = DimensioningEngineKind.Phase1,
                .DftPath = If(docResult?.DftPath, String.Empty),
                .StartedAt = startedAt,
                .FinishedAt = finishedAt,
                .ElapsedMs = ToElapsedMs(startedAt, finishedAt),
                .ViewsDetected = viewsDetected,
                .ViewsSelected = Math.Max(0, viewsDetected - viewsRejected),
                .ViewsRejected = viewsRejected,
                .IsometricViewsSkipped = isometricSkipped,
                .CandidatesGenerated = attempts.Count,
                .CandidatesDiscarded = attempts.Where(Function(a) a IsNot Nothing AndAlso Not a.Created).Count(),
                .DimensionsAttempted = attempts.Where(Function(a) a IsNot Nothing AndAlso (a.Created OrElse Not String.IsNullOrWhiteSpace(a.MethodName))).Count(),
                .DimensionsCreated = created,
                .DimensionsConnected = connected,
                .DimensionsFloating = floating,
                .DimensionsFloatingVisible = floatingVisible,
                .DimensionsDeleted = dimsDeleted,
                .RefInvalid = refInvalid,
                .CreationFailed = creationFailed,
                .PlacementFailed = placementFailed,
                .NoSafeLane = 0,
                .ProtectedZone = protectedZone,
                .OutOfSheet = 0,
                .ComExceptions = If(docResult Is Nothing, 0, docResult.ComErrors),
                .Notes = "Phase1 mantiene llamadas SDK directas especiales (AddDistanceIntersectionToIntersection/AddLength)."
            }

            Dim output As New DimensioningRunResult With {
                .Success = (docResult IsNot Nothing AndAlso docResult.Processed),
                .EngineKind = DimensioningEngineKind.Phase1,
                .Metrics = metrics,
                .LogPath = docResult?.ReportPath,
                .SummaryText = "Mapeo minimo comparativo Phase1."
            }
            output.RejectReasonCounts = BuildPhase1RejectCounts(attempts)
            Return output
        End Function

        Private Shared Function BuildCsvHeader() As String
            Return String.Join(","c, {
                "EngineKind", "DftPath", "ElapsedMs", "ViewsDetected", "ViewsSelected", "ViewsRejected",
                "IsometricViewsSkipped", "CandidatesGenerated", "CandidatesDiscarded", "DimensionsAttempted",
                "DimensionsCreated", "DimensionsConnected", "DimensionsFloating", "DimensionsFloatingVisible",
                "DimensionsDeleted", "RefInvalid", "CreationFailed", "PlacementFailed", "NoSafeLane",
                "ProtectedZone", "OutOfSheet", "ComExceptions", "Notes"
            })
        End Function

        Private Shared Function BuildCsvLine(metrics As DimensioningRunMetrics) As String
            Return String.Join(","c, {
                Csv(metrics.EngineKind.ToString()),
                Csv(metrics.DftPath),
                metrics.ElapsedMs.ToString(CultureInfo.InvariantCulture),
                metrics.ViewsDetected.ToString(CultureInfo.InvariantCulture),
                metrics.ViewsSelected.ToString(CultureInfo.InvariantCulture),
                metrics.ViewsRejected.ToString(CultureInfo.InvariantCulture),
                metrics.IsometricViewsSkipped.ToString(CultureInfo.InvariantCulture),
                metrics.CandidatesGenerated.ToString(CultureInfo.InvariantCulture),
                metrics.CandidatesDiscarded.ToString(CultureInfo.InvariantCulture),
                metrics.DimensionsAttempted.ToString(CultureInfo.InvariantCulture),
                metrics.DimensionsCreated.ToString(CultureInfo.InvariantCulture),
                metrics.DimensionsConnected.ToString(CultureInfo.InvariantCulture),
                metrics.DimensionsFloating.ToString(CultureInfo.InvariantCulture),
                metrics.DimensionsFloatingVisible.ToString(CultureInfo.InvariantCulture),
                metrics.DimensionsDeleted.ToString(CultureInfo.InvariantCulture),
                metrics.RefInvalid.ToString(CultureInfo.InvariantCulture),
                metrics.CreationFailed.ToString(CultureInfo.InvariantCulture),
                metrics.PlacementFailed.ToString(CultureInfo.InvariantCulture),
                metrics.NoSafeLane.ToString(CultureInfo.InvariantCulture),
                metrics.ProtectedZone.ToString(CultureInfo.InvariantCulture),
                metrics.OutOfSheet.ToString(CultureInfo.InvariantCulture),
                metrics.ComExceptions.ToString(CultureInfo.InvariantCulture),
                Csv(metrics.Notes)
            })
        End Function

        Private Shared Function BuildPhase1RejectCounts(attempts As IList(Of Phase1DimensionAttempt)) As Dictionary(Of DimensioningRejectReason, Integer)
            Dim output As New Dictionary(Of DimensioningRejectReason, Integer)()
            If attempts Is Nothing Then Return output
            For Each attempt In attempts
                If attempt Is Nothing Then Continue For
                Dim reason = MapPhase1RejectReason(attempt.RejectReason, attempt)
                If reason = DimensioningRejectReason.None Then Continue For
                If Not output.ContainsKey(reason) Then output(reason) = 0
                output(reason) += 1
            Next
            Return output
        End Function

        Private Shared Function MapPhase1RejectReason(rawReason As String, attempt As Phase1DimensionAttempt) As DimensioningRejectReason
            Dim reason = If(rawReason, String.Empty).Trim().ToUpperInvariant()
            If reason.Length = 0 Then Return DimensioningRejectReason.None

            Select Case reason
                Case "CREATE_FAIL" : Return DimensioningRejectReason.CreateFail
                Case "REJECT_PROTECTED_ZONE" : Return DimensioningRejectReason.ProtectedZone
                Case "REJECT_VALUE_DELTA" : Return DimensioningRejectReason.ValueDelta
                Case "REJECT_POST_VALIDATION" : Return DimensioningRejectReason.ConnectedFail
                Case "REJECT_UNSAFE", "TRANSFORM_FAIL" : Return DimensioningRejectReason.PlacementFailed
                Case "VIEW_SKIP"
                    If attempt IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(attempt.Notes) AndAlso
                       attempt.Notes.IndexOf("SkippedIsometric", StringComparison.OrdinalIgnoreCase) >= 0 Then
                        Return DimensioningRejectReason.IsometricSkipped
                    End If
                    Return DimensioningRejectReason.ViewRejected
                Case "COM_ERROR" : Return DimensioningRejectReason.ComException
            End Select

            If reason.Contains("VIEW_SKIP_") Then Return DimensioningRejectReason.ViewRejected
            If reason.Contains("REF_INVALID") Then Return DimensioningRejectReason.RefInvalid
            Return DimensioningRejectReason.Unknown
        End Function

        Private Shared Function ToElapsedMs(startedAt As DateTime, finishedAt As DateTime) As Long
            Dim delta = finishedAt - startedAt
            If delta.TotalMilliseconds < 0 Then Return 0
            Return CLng(Math.Round(delta.TotalMilliseconds, MidpointRounding.AwayFromZero))
        End Function

        Private Shared Function Csv(value As String) As String
            Dim safe = If(value, String.Empty)
            safe = safe.Replace("""", """""")
            Return """" & safe & """"
        End Function
    End Class
End Namespace
