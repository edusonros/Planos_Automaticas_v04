Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.CleanDimensioning

Namespace UnifiedDimensioning

    Public NotInheritable Class UnifiedDimensioningDuplicateFilter
        Private Sub New()
        End Sub

        Public Shared Function Filter(candidates As IList(Of UnifiedDimensionCandidateInfo),
                                      log As Action(Of String),
                                      ByRef droppedCount As Integer) As List(Of UnifiedDimensionCandidateInfo)
            Dim kept As New List(Of UnifiedDimensionCandidateInfo)()
            droppedCount = 0
            If candidates Is Nothing Then Return kept

            Dim seen As New Dictionary(Of String, UnifiedDimensionCandidateInfo)(StringComparer.OrdinalIgnoreCase)
            log?.Invoke("[UNIDIM][DEDUP][PRE] count=" & candidates.Count.ToString(CultureInfo.InvariantCulture))

            For Each item In candidates.OrderByDescending(Function(c) If(c Is Nothing, Integer.MinValue, c.Priority))
                If item Is Nothing OrElse item.Candidate Is Nothing Then Continue For
                Dim dedupKey = BuildDedupKey(item)
                If seen.ContainsKey(dedupKey) Then
                    item.ResultState = UnifiedDimensionValidationState.DroppedByDedup
                    item.ResultReason = "pre_duplicate_of=" & seen(dedupKey).Candidate.Name
                    droppedCount += 1
                    log?.Invoke("[UNIDIM][DEDUP][DROP] view=" & item.ViewName &
                                " name=" & item.Candidate.Name &
                                " reason=" & item.ResultReason)
                    Continue For
                End If

                seen(dedupKey) = item
                kept.Add(item)
                log?.Invoke("[UNIDIM][DEDUP][KEEP] view=" & item.ViewName &
                            " name=" & item.Candidate.Name &
                            " key=" & dedupKey)
            Next

            log?.Invoke("[UNIDIM][DEDUP][POST] count=" & kept.Count.ToString(CultureInfo.InvariantCulture))
            Return kept.OrderByDescending(Function(c) c.Priority).ThenBy(Function(c) c.ViewIndex).ThenBy(Function(c) c.Candidate.Name).ToList()
        End Function

        Private Shared Function BuildDedupKey(item As UnifiedDimensionCandidateInfo) As String
            Dim candidate = item.Candidate
            Dim roundedValue = Math.Round(candidate.ExpectedValue, 4).ToString("0.####", CultureInfo.InvariantCulture)

            If candidate.Kind = CleanDimensionCandidateKind.HoleDiameter Then
                Return candidate.ViewName & "|D|" & roundedValue
            End If

            If candidate.Kind = CleanDimensionCandidateKind.Radius Then
                Return candidate.ViewName & "|R|" & roundedValue
            End If

            Return candidate.ViewName & "|" &
                   candidate.Kind.ToString() & "|" &
                   roundedValue & "|" &
                   Math.Round(Math.Min(candidate.SheetFromX, candidate.SheetToX), 4).ToString("0.####", CultureInfo.InvariantCulture) & "|" &
                   Math.Round(Math.Max(candidate.SheetFromX, candidate.SheetToX), 4).ToString("0.####", CultureInfo.InvariantCulture) & "|" &
                   Math.Round(Math.Min(candidate.SheetFromY, candidate.SheetToY), 4).ToString("0.####", CultureInfo.InvariantCulture) & "|" &
                   Math.Round(Math.Max(candidate.SheetFromY, candidate.SheetToY), 4).ToString("0.####", CultureInfo.InvariantCulture)
        End Function
    End Class

End Namespace
