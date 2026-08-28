Option Strict On

Imports System

Namespace DimensioningCommon
    Public Class DimensioningRunMetrics
        Public Property EngineKind As DimensioningEngineKind = DimensioningEngineKind.Unknown
        Public Property DftPath As String = String.Empty
        Public Property StartedAt As DateTime
        Public Property FinishedAt As DateTime
        Public Property ElapsedMs As Long
        Public Property ViewsDetected As Integer
        Public Property ViewsSelected As Integer
        Public Property ViewsRejected As Integer
        Public Property IsometricViewsSkipped As Integer
        Public Property CandidatesGenerated As Integer
        Public Property CandidatesDiscarded As Integer
        Public Property DimensionsAttempted As Integer
        Public Property DimensionsCreated As Integer
        Public Property DimensionsConnected As Integer
        Public Property DimensionsFloating As Integer
        Public Property DimensionsFloatingVisible As Integer
        Public Property DimensionsDeleted As Integer
        Public Property RefInvalid As Integer
        Public Property CreationFailed As Integer
        Public Property PlacementFailed As Integer
        Public Property NoSafeLane As Integer
        Public Property ProtectedZone As Integer
        Public Property OutOfSheet As Integer
        Public Property ComExceptions As Integer
        Public Property Notes As String = String.Empty
    End Class
End Namespace
