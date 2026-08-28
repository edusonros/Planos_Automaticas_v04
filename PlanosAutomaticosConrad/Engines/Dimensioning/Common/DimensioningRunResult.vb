Option Strict On

Imports System.Collections.Generic

Namespace DimensioningCommon
    Public Class DimensioningRunResult
        Public Property Success As Boolean
        Public Property EngineKind As DimensioningEngineKind = DimensioningEngineKind.Unknown
        Public Property Metrics As New DimensioningRunMetrics()
        Public Property RejectReasonCounts As New Dictionary(Of DimensioningRejectReason, Integer)()
        Public Property LogPath As String
        Public Property SummaryText As String
    End Class
End Namespace
