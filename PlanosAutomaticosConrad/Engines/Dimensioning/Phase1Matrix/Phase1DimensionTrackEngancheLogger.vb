Option Strict Off

Imports System
Imports System.Globalization
Imports Microsoft.VisualBasic

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Lee y registra TrackDistance (metros) de cada cota respecto a su enganche geométrico.
  ''' Sin modificar la cota.
  ''' </summary>
  Public NotInheritable Class Phase1DimensionTrackEngancheLogger
    Private Sub New()
    End Sub

    Public Shared Sub LogEnganche(dimObj As Object,
                                  attempt As Phase1DimensionAttempt,
                                  stage As String,
                                  logger As AppLogger)
      If dimObj Is Nothing OrElse attempt Is Nothing Then Return

      Dim trackM = DimensionPlacementService.TryReadTrackDistance(dimObj)
      Dim absTrackM = SafeReadDouble(dimObj, "AbsoluteTrackDistance")
      Dim projDir = SafeReadBoolText(dimObj, "ProjectionLineDirection")
      Dim projAngle = SafeReadDouble(dimObj, "ProjectionLineAngle1")
      Dim related = SafeReadRelatedCount(dimObj)
      Dim keyPoints = SafeReadInt(dimObj, "KeyPointCount")
      Dim dimName = SafeReadString(dimObj, "Name")

      If String.Equals(stage, "RAW", StringComparison.OrdinalIgnoreCase) Then
        attempt.TrackDistanceAtRawMeters = trackM
      ElseIf String.Equals(stage, "CREATE", StringComparison.OrdinalIgnoreCase) OrElse
             String.Equals(stage, "PLACED", StringComparison.OrdinalIgnoreCase) Then
        attempt.TrackDistanceAtCreateMeters = trackM
      ElseIf String.Equals(stage, "ACCEPT", StringComparison.OrdinalIgnoreCase) Then
        attempt.TrackDistanceMeters = trackM
        attempt.AbsoluteTrackDistanceMeters = absTrackM
      End If

      If Not String.Equals(stage, "ACCEPT", StringComparison.OrdinalIgnoreCase) AndAlso
         Not String.Equals(stage, "REJECT", StringComparison.OrdinalIgnoreCase) Then
        Return
      End If

      logger?.Log("[PHASE1][TRACK_ENGANCHE][" & stage & "]" &
                  " view=" & If(attempt.ViewName, "?") &
                  " rule=" & If(attempt.RuleName, "") &
                  " dim=" & dimName &
                  " value=" & Fmt(attempt.CreatedValue) &
                  " track_m=" & Fmt(trackM) &
                  " track_mm=" & FmtMetersAsMm(trackM) &
                  " absTrack_m=" & Fmt(absTrackM) &
                  " projDir=" & projDir &
                  " projAngle1=" & Fmt(projAngle) &
                  " related=" & related.ToString(CultureInfo.InvariantCulture) &
                  " keyPoints=" & keyPoints.ToString(CultureInfo.InvariantCulture))
    End Sub

    Public Shared Function FormatTrackLine(attempt As Phase1DimensionAttempt) As String
      If attempt Is Nothing Then Return String.Empty
      Return "view=" & If(attempt.ViewName, "?") &
             " | rule=" & If(attempt.RuleName, "") &
             " | value=" & Fmt(attempt.CreatedValue) &
             " | accepted=" & attempt.Accepted.ToString() &
             " | track_raw_m=" & Fmt(attempt.TrackDistanceAtRawMeters) &
             " (" & FmtMetersAsMm(attempt.TrackDistanceAtRawMeters) & " mm)" &
             " | track_create_m=" & Fmt(attempt.TrackDistanceAtCreateMeters) &
             " (" & FmtMetersAsMm(attempt.TrackDistanceAtCreateMeters) & " mm)" &
             " | track_accept_m=" & Fmt(attempt.TrackDistanceMeters) &
             " (" & FmtMetersAsMm(attempt.TrackDistanceMeters) & " mm)" &
             " | absTrack_m=" & Fmt(attempt.AbsoluteTrackDistanceMeters)
    End Function

    Private Shared Function SafeReadRelatedCount(dimObj As Object) As Integer
      If dimObj Is Nothing Then Return 0
      Try
        Return Convert.ToInt32(CallByName(dimObj, "GetRelatedCount", CallType.Method), CultureInfo.InvariantCulture)
      Catch
        Return 0
      End Try
    End Function

    Private Shared Function SafeReadInt(dimObj As Object, propertyName As String) As Integer
      Try
        Return Convert.ToInt32(CallByName(dimObj, propertyName, CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return 0
      End Try
    End Function

    Private Shared Function SafeReadDouble(dimObj As Object, propertyName As String) As Double
      Try
        Return Convert.ToDouble(CallByName(dimObj, propertyName, CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return Double.NaN
      End Try
    End Function

    Private Shared Function SafeReadBoolText(dimObj As Object, propertyName As String) As String
      Try
        Return Convert.ToBoolean(CallByName(dimObj, propertyName, CallType.Get), CultureInfo.InvariantCulture).ToString()
      Catch
        Return "N/A"
      End Try
    End Function

    Private Shared Function SafeReadString(dimObj As Object, propertyName As String) As String
      Try
        Dim value = CallByName(dimObj, propertyName, CallType.Get)
        Return If(value Is Nothing, "?", Convert.ToString(value, CultureInfo.InvariantCulture))
      Catch
        Return "?"
      End Try
    End Function

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return "NaN"
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function FmtMetersAsMm(meters As Double) As String
      If Double.IsNaN(meters) Then Return "NaN"
      Return (meters * 1000.0R).ToString("0.###", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
