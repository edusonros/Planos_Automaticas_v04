Imports System
Imports System.Globalization
Imports Microsoft.VisualBasic

Public Class DimensionValidationSnapshot
    Public Property StatusValue As Integer
    Public Property StatusName As String
    Public Property DisplayDataOk As Boolean
    Public Property LineCount As Integer
    Public Property ArcCount As Integer
    Public Property TextCount As Integer
    Public Property KeyPointCount As Integer
    Public Property KeyPointsNonZero As Boolean
    Public Property MinX As Double
    Public Property MinY As Double
    Public Property MaxX As Double
    Public Property MaxY As Double
End Class

Public NotInheritable Class DimensionValidationHelper
    Private Sub New()
    End Sub

    Public Shared Function CaptureV2Style(dimensionObj As Object,
                                          logger As AppLogger,
                                          label As String,
                                          desiredP1X As Double,
                                          desiredP1Y As Double,
                                          desiredP2X As Double,
                                          desiredP2Y As Double) As DimensionValidationSnapshot
        Dim snapshot As New DimensionValidationSnapshot With {
            .StatusValue = Integer.MinValue,
            .StatusName = "UNKNOWN",
            .MinX = Double.NaN,
            .MinY = Double.NaN,
            .MaxX = Double.NaN,
            .MaxY = Double.NaN
        }

        If dimensionObj Is Nothing Then Return snapshot

        Try
            snapshot.StatusValue = Convert.ToInt32(CallByName(dimensionObj, "StatusOfDimension", CallType.Get), CultureInfo.InvariantCulture)
            snapshot.StatusName = MapStatusName(snapshot.StatusValue)
        Catch ex As Exception
            snapshot.StatusName = "ERR:" & ex.Message
        End Try

        Try
            CallByName(dimensionObj, "Range", CallType.Method, snapshot.MinX, snapshot.MinY, snapshot.MaxX, snapshot.MaxY)
            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMREL][RANGE] label={0} minX={1:0.######} minY={2:0.######} maxX={3:0.######} maxY={4:0.######}",
                                      label, snapshot.MinX, snapshot.MinY, snapshot.MaxX, snapshot.MaxY))
        Catch
        End Try

        Try
            Dim tdx As Double = 0R, tdy As Double = 0R
            CallByName(dimensionObj, "GetTextOffsets", CallType.Method, tdx, tdy)
            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMREL][TEXT_OFFSETS] label={0} x={1:0.######} y={2:0.######}",
                                      label, tdx, tdy))
        Catch
        End Try

        Try
            Dim td As Double = Convert.ToDouble(CallByName(dimensionObj, "TrackDistance", CallType.Get), CultureInfo.InvariantCulture)
            logger?.Log("[DIMREL][TRACK_DISTANCE] label=" & label & " value=" & td.ToString("0.######", CultureInfo.InvariantCulture))
        Catch
        End Try

        Try
            Dim axis As Object = CallByName(dimensionObj, "MeasurementAxisEx", CallType.Get)
            If axis IsNot Nothing Then
                logger?.Log("[DIMREL][MEASUREMENT_AXIS_EX] label=" & label & " value=" & axis.ToString())
            End If
        Catch
        End Try

        If DimensionPlacementService.TryReadDisplayDataCounts(dimensionObj, snapshot.LineCount, snapshot.ArcCount, snapshot.TextCount) Then
            snapshot.DisplayDataOk = snapshot.LineCount > 0 OrElse snapshot.ArcCount > 0 OrElse snapshot.TextCount > 0
            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMREL][GET_DISPLAY_DATA] label={0} lineCount={1} arcCount={2} textCount={3}",
                                      label, snapshot.LineCount, snapshot.ArcCount, snapshot.TextCount))
        End If

        Try
            snapshot.KeyPointCount = Convert.ToInt32(CallByName(dimensionObj, "KeyPointCount", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            snapshot.KeyPointCount = 0
        End Try

        Dim summary As New System.Text.StringBuilder()
        summary.Append("[DIMREL][KEYPOINT_SUMMARY] label=").Append(label)
        summary.Append(" KeyPointCount=").Append(snapshot.KeyPointCount.ToString(CultureInfo.InvariantCulture))

        Dim limit As Integer = Math.Min(snapshot.KeyPointCount, 12)
        For i As Integer = 0 To limit - 1
            Try
                Dim px As Double = 0R, py As Double = 0R, pz As Double = 0R
                Dim keyPointType As Object = 0
                Dim handleType As Object = 0
                CallByName(dimensionObj, "GetKeyPoint", CallType.Method, i, px, py, pz, keyPointType, handleType)
                If Math.Abs(px) > 0.0000001R OrElse Math.Abs(py) > 0.0000001R OrElse Math.Abs(pz) > 0.0000001R Then
                    snapshot.KeyPointsNonZero = True
                End If
                summary.Append(" K").Append(i.ToString(CultureInfo.InvariantCulture)).
                    Append("=(").Append(px.ToString("G17", CultureInfo.InvariantCulture)).
                    Append(",").Append(py.ToString("G17", CultureInfo.InvariantCulture)).
                    Append(",").Append(pz.ToString("G17", CultureInfo.InvariantCulture)).
                    Append(") kpt=").Append(SafeString(keyPointType)).
                    Append(" handle=").Append(SafeString(handleType))
            Catch ex As Exception
                logger?.Warn("[DIMREL][GET_KEYPOINT][FAIL] label=" & label & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " msg=" & ex.Message)
            End Try
        Next
        logger?.Log(summary.ToString())

        If Not Double.IsNaN(snapshot.MinX) AndAlso Not Double.IsNaN(snapshot.MaxX) Then
            Dim minX As Double = Math.Min(snapshot.MinX, snapshot.MaxX)
            Dim maxX As Double = Math.Max(snapshot.MinX, snapshot.MaxX)
            Dim minY As Double = Math.Min(snapshot.MinY, snapshot.MaxY)
            Dim maxY As Double = Math.Max(snapshot.MinY, snapshot.MaxY)
            Dim midDesiredX As Double = (desiredP1X + desiredP2X) * 0.5R
            Dim midDesiredY As Double = (desiredP1Y + desiredP2Y) * 0.5R
            Dim midRangeX As Double = (minX + maxX) * 0.5R
            Dim midRangeY As Double = (minY + maxY) * 0.5R
            Dim deltaMid As Double = Math.Sqrt((midDesiredX - midRangeX) * (midDesiredX - midRangeX) + (midDesiredY - midRangeY) * (midDesiredY - midRangeY))
            logger?.Log("[DIMREL][DELTA_MID] label=" & label & " value=" & deltaMid.ToString("G4", CultureInfo.InvariantCulture))
        End If

        Return snapshot
    End Function

    Private Shared Function MapStatusName(statusValue As Integer) As String
        Select Case statusValue
            Case 1 : Return "seDimStatusDetached"
            Case 2 : Return "seDimStatusError"
            Case 3 : Return "seDimStatusDriving"
            Case 4 : Return "seDimStatusDriven"
            Case 5 : Return "seOneEndDetached"
            Case 6 : Return "seNonDrivablePMI"
            Case Else : Return "Unknown(" & statusValue.ToString(CultureInfo.InvariantCulture) & ")"
        End Select
    End Function

    Private Shared Function SafeString(value As Object) As String
        If value Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(value, CultureInfo.InvariantCulture)
        Catch
            Return value.ToString()
        End Try
    End Function
End Class
