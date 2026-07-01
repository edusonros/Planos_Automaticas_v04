Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Auditoría COM sobre SolidEdgeFrameworkSupport.Dimension (singular):
  ''' TrackDistance, Range, DisplayLineCount antes/después de cada escritura.
  ''' </summary>
  Public NotInheritable Class Phase1DimensionPlacementAudit
    Private Shared ReadOnly ReportLines As New List(Of String)()
    Private Shared ReadOnly SyncRoot As New Object()

    Private Sub New()
    End Sub

    Public Class Snapshot
      Public Property DimensionName As String = "?"
      Public Property Value As Double = Double.NaN
      Public Property TrackDistance As Double = Double.NaN
      Public Property AbsoluteTrackDistance As Double = Double.NaN
      Public Property ProjectionLineDirection As String = "N/A"
      Public Property ProjectionLineAngle1 As Double = Double.NaN
      Public Property MeasurementAxisEx As String = "N/A"
      Public Property RangeMinX As Double = Double.NaN
      Public Property RangeMinY As Double = Double.NaN
      Public Property RangeMaxX As Double = Double.NaN
      Public Property RangeMaxY As Double = Double.NaN
      Public Property HasRange As Boolean
      Public Property DisplayLines As Integer
      Public Property DisplayTexts As Integer
      Public Property KeyPointCount As Integer
    End Class

    Public Class TrackWriteResult
      Public Property WriteOk As Boolean
      Public Property Before As Snapshot
      Public Property After As Snapshot
      Public Property TrackChanged As Boolean
      Public Property RangeChanged As Boolean
      Public Property DisplayLinesChanged As Boolean
      Public Property ErrorMessage As String
    End Class

    Public Shared Sub Reset()
      SyncLock SyncRoot
        ReportLines.Clear()
      End SyncLock
    End Sub

    Public Shared Function Capture(dimObj As Object) As Snapshot
      Dim snap As New Snapshot()
      If dimObj Is Nothing Then Return snap

      snap.DimensionName = SafeReadString(dimObj, "Name")
      snap.Value = SafeReadDouble(dimObj, "Value")
      snap.TrackDistance = DimensionPlacementService.TryReadTrackDistance(dimObj)
      snap.AbsoluteTrackDistance = SafeReadDouble(dimObj, "AbsoluteTrackDistance")
      snap.ProjectionLineDirection = SafeReadBoolText(dimObj, "ProjectionLineDirection")
      snap.ProjectionLineAngle1 = SafeReadDouble(dimObj, "ProjectionLineAngle1")
      snap.MeasurementAxisEx = SafeReadIntText(dimObj, "MeasurementAxisEx")

      Dim minX As Double, minY As Double, maxX As Double, maxY As Double
      snap.HasRange = DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY)
      If snap.HasRange Then
        snap.RangeMinX = minX
        snap.RangeMinY = minY
        snap.RangeMaxX = maxX
        snap.RangeMaxY = maxY
      End If

      Dim arcs As Integer = 0
      Dim texts As Integer = 0
      If DimensionPlacementService.TryReadDisplayDataCounts(dimObj, snap.DisplayLines, arcs, texts) Then
        snap.DisplayTexts = texts
      End If
      snap.KeyPointCount = SafeReadInt(dimObj, "KeyPointCount")
      Return snap
    End Function

    Public Shared Sub LogSnapshot(stage As String,
                                label As String,
                                viewName As String,
                                dimObj As Object,
                                logger As AppLogger)
      If Not Phase1PlacementPreferences.EnableDimensionPlacementAudit Then Return
      Dim line = FormatLine(stage, label, viewName, Capture(dimObj), Nothing, "SNAPSHOT")
      AppendLine(line, logger)
    End Sub

    Public Shared Sub LogDelta(stage As String,
                               label As String,
                               viewName As String,
                               before As Snapshot,
                               after As Snapshot,
                               logger As AppLogger,
                               Optional note As String = Nothing)
      If Not Phase1PlacementPreferences.EnableDimensionPlacementAudit Then Return
      Dim line = FormatLine(stage, label, viewName, before, after, If(note, "DELTA"))
      AppendLine(line, logger)
    End Sub

  Public Shared Function TryWriteTrackDistance(dimObj As Object,
                                               targetTrack As Double,
                                               stage As String,
                                               label As String,
                                               viewName As String,
                                               logger As AppLogger) As TrackWriteResult
      Dim result As New TrackWriteResult With {
        .Before = Capture(dimObj),
        .After = .Before
      }
      If dimObj Is Nothing Then
        result.ErrorMessage = "dimObj=null"
        Return result
      End If

      Try
        CallByName(dimObj, "TrackDistance", CallType.Let, targetTrack)
        SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
        result.WriteOk = True
        result.After = Capture(dimObj)
        result.TrackChanged = Not NearlyEqual(result.Before.TrackDistance, result.After.TrackDistance)
        result.RangeChanged = RangeChanged(result.Before, result.After)
        result.DisplayLinesChanged = result.Before.DisplayLines <> result.After.DisplayLines

        If Phase1PlacementPreferences.EnableDimensionPlacementAudit Then
          Dim verdict As String = If(result.RangeChanged OrElse result.TrackChanged,
                                     "TRACK_WRITE_EFFECTIVE",
                                     "TRACK_WRITE_NO_VISUAL_CHANGE")
          LogDelta(stage, label, viewName, result.Before, result.After, logger,
                   verdict & " targetTrack=" & Fmt(targetTrack))
        End If
      Catch ex As Exception
        result.ErrorMessage = ex.Message
        If Phase1PlacementPreferences.EnableDimensionPlacementAudit Then
          AppendLine("[DIM_AUDIT][" & stage & "] view=" & viewName &
                     " label=" & label &
                     " TRACK_WRITE_FAIL target=" & Fmt(targetTrack) &
                     " error=" & ex.Message, logger)
        End If
      End Try

      Return result
    End Function

    Public Shared Function WriteReport(dftPath As String,
                                       acceptedDimensions As IList(Of Object),
                                       views As IList(Of SdkDimensionViewInfo),
                                       logger As AppLogger) As String
      If Not Phase1PlacementPreferences.EnableDimensionPlacementAudit Then Return String.Empty

      Dim reportPath As String = BuildReportPath(dftPath)
      Dim sb As New StringBuilder()
      sb.AppendLine("## Phase1 Dimension placement audit (SolidEdgeFrameworkSupport.Dimension)")
      sb.AppendLine("DFT=" & If(dftPath, ""))
      sb.AppendLine("Generated=" & DateTime.Now.ToString("o", CultureInfo.InvariantCulture))
      sb.AppendLine("AcceptedCount=" & If(acceptedDimensions Is Nothing, 0, acceptedDimensions.Count).ToString(CultureInfo.InvariantCulture))
      sb.AppendLine()

      If acceptedDimensions IsNot Nothing Then
        sb.AppendLine("## Final accepted dimensions")
        Dim index As Integer = 0
        For Each dimObj In acceptedDimensions
          index += 1
          If dimObj Is Nothing Then Continue For
          Dim snap = Capture(dimObj)
          Dim viewName = ResolveViewName(snap, views)
          sb.AppendLine("index=" & index.ToString(CultureInfo.InvariantCulture) &
                        " | view=" & viewName &
                        " | " & FormatSnapshot(snap))
        Next
        sb.AppendLine()
      End If

      SyncLock SyncRoot
        sb.AppendLine("## Event log")
        If ReportLines.Count = 0 Then
          sb.AppendLine("(sin eventos)")
        Else
          For Each line In ReportLines
            sb.AppendLine(line)
          Next
        End If
      End SyncLock

      Try
        File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8)
        logger?.Log("[DIM_AUDIT][REPORT] path=" & reportPath)
      Catch ex As Exception
        logger?.Warn("[DIM_AUDIT][REPORT][FAIL] " & ex.Message)
        Return String.Empty
      End Try

      Return reportPath
    End Function

    Private Shared Function BuildReportPath(dftPath As String) As String
      Dim basePath As String = If(String.IsNullOrWhiteSpace(dftPath),
                                  MasterOutputPathService.BuildTextLogPath("phase1_dim_audit"),
                                  MasterOutputPathService.BuildTextLogPath(dftPath))
      Return System.IO.Path.Combine(
        System.IO.Path.GetDirectoryName(basePath),
        System.IO.Path.GetFileNameWithoutExtension(basePath) & "_phase1_dim_audit.txt")
    End Function

    Private Shared Function ResolveViewName(snap As Snapshot, views As IList(Of SdkDimensionViewInfo)) As String
      If snap Is Nothing OrElse Not snap.HasRange OrElse views Is Nothing Then Return "?"
      Dim cx = (snap.RangeMinX + snap.RangeMaxX) * 0.5R
      Dim cy = (snap.RangeMinY + snap.RangeMaxY) * 0.5R
      Dim view = views.
        Where(Function(v) v IsNot Nothing AndAlso Not v.IsIsometric AndAlso
                         Not Double.IsNaN(v.SheetBBoxMinX) AndAlso
                         cx >= v.SheetBBoxMinX - 0.004R AndAlso cx <= v.SheetBBoxMaxX + 0.004R AndAlso
                         cy >= v.SheetBBoxMinY - 0.004R AndAlso cy <= v.SheetBBoxMaxY + 0.004R).
        OrderByDescending(Function(v) (v.SheetBBoxMaxX - v.SheetBBoxMinX) * (v.SheetBBoxMaxY - v.SheetBBoxMinY)).
        FirstOrDefault()
      Return If(view Is Nothing, "?", view.ViewName)
    End Function

    Private Shared Sub AppendLine(line As String, logger As AppLogger)
      SyncLock SyncRoot
        ReportLines.Add(line)
      End SyncLock
      logger?.Log(line)
    End Sub

    Private Shared Function FormatLine(stage As String,
                                       label As String,
                                       viewName As String,
                                       before As Snapshot,
                                       after As Snapshot,
                                       kind As String) As String
      Dim sb As New StringBuilder()
      sb.Append("[DIM_AUDIT][")
      sb.Append(stage)
      sb.Append("][")
      sb.Append(kind)
      sb.Append("] view=")
      sb.Append(If(viewName, "?"))
      sb.Append(" label=")
      sb.Append(If(label, ""))
      sb.Append(" dim=")
      sb.Append(If(before Is Nothing, "?", before.DimensionName))
      If after Is Nothing Then
        sb.Append(" | ")
        sb.Append(FormatSnapshot(before))
      Else
        sb.Append(" | before: ")
        sb.Append(FormatSnapshot(before))
        sb.Append(" | after: ")
        sb.Append(FormatSnapshot(after))
        sb.Append(" | trackChanged=")
        sb.Append((Not NearlyEqual(before.TrackDistance, after.TrackDistance)).ToString())
        sb.Append(" rangeChanged=")
        sb.Append(RangeChanged(before, after).ToString())
        sb.Append(" displayLinesChanged=")
        sb.Append((before.DisplayLines <> after.DisplayLines).ToString())
      End If
      Return sb.ToString()
    End Function

    Private Shared Function FormatSnapshot(snap As Snapshot) As String
      If snap Is Nothing Then Return "(null)"
      Dim rangeText As String = If(snap.HasRange,
                                   "range=(" & Fmt(snap.RangeMinX) & "," & Fmt(snap.RangeMinY) & ")-(" &
                                   Fmt(snap.RangeMaxX) & "," & Fmt(snap.RangeMaxY) & ")",
                                   "range=NONE")
      Return "value=" & Fmt(snap.Value) &
             " track=" & Fmt(snap.TrackDistance) &
             " absTrack=" & Fmt(snap.AbsoluteTrackDistance) &
             " projDir=" & snap.ProjectionLineDirection &
             " projAngle1=" & Fmt(snap.ProjectionLineAngle1) &
             " axisEx=" & snap.MeasurementAxisEx &
             " displayLines=" & snap.DisplayLines.ToString(CultureInfo.InvariantCulture) &
             " displayTexts=" & snap.DisplayTexts.ToString(CultureInfo.InvariantCulture) &
             " keyPoints=" & snap.KeyPointCount.ToString(CultureInfo.InvariantCulture) &
             " " & rangeText
    End Function

    Private Shared Function RangeChanged(before As Snapshot, after As Snapshot) As Boolean
      If before Is Nothing OrElse after Is Nothing Then Return False
      If before.HasRange <> after.HasRange Then Return True
      If Not before.HasRange Then Return False
      Return Not NearlyEqual(before.RangeMinX, after.RangeMinX) OrElse
             Not NearlyEqual(before.RangeMinY, after.RangeMinY) OrElse
             Not NearlyEqual(before.RangeMaxX, after.RangeMaxX) OrElse
             Not NearlyEqual(before.RangeMaxY, after.RangeMaxY)
    End Function

    Private Shared Function NearlyEqual(a As Double, b As Double) As Boolean
      If Double.IsNaN(a) AndAlso Double.IsNaN(b) Then Return True
      If Double.IsNaN(a) OrElse Double.IsNaN(b) Then Return False
      Return Math.Abs(a - b) <= 0.0000005R
    End Function

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return "NaN"
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function SafeReadDouble(dimObj As Object, propertyName As String) As Double
      Try
        Return Convert.ToDouble(CallByName(dimObj, propertyName, CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return Double.NaN
      End Try
    End Function

    Private Shared Function SafeReadInt(dimObj As Object, propertyName As String) As Integer
      Try
        Return Convert.ToInt32(CallByName(dimObj, propertyName, CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return 0
      End Try
    End Function

    Private Shared Function SafeReadIntText(dimObj As Object, propertyName As String) As String
      Try
        Return Convert.ToString(CallByName(dimObj, propertyName, CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return "N/A"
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
        Return If(value Is Nothing, "", Convert.ToString(value, CultureInfo.InvariantCulture))
      Catch
        Return "?"
      End Try
    End Function
  End Class

End Namespace
