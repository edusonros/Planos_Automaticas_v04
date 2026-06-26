Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Reflection
Imports Microsoft.VisualBasic

Public Class DrawingViewGeometryInfo
    Public Property View As Object
    Public Property ViewName As String
    Public Property ViewRole As String
    Public Property IsIsometric As Boolean
    Public Property MinX As Double
    Public Property MinY As Double
    Public Property MaxX As Double
    Public Property MaxY As Double
    Public Property Lines As New List(Of DrawingViewLineInfo)()
    Public Property Circles As New List(Of DrawingViewCircleInfo)()
    Public Property Arcs As New List(Of DrawingViewArcInfo)()

    Public ReadOnly Property Width As Double
        Get
            Return Math.Abs(MaxX - MinX)
        End Get
    End Property

    Public ReadOnly Property Height As Double
        Get
            Return Math.Abs(MaxY - MinY)
        End Get
    End Property

    Public ReadOnly Property Area As Double
        Get
            Return Width * Height
        End Get
    End Property

    Public ReadOnly Property CenterX As Double
        Get
            Return (MinX + MaxX) * 0.5R
        End Get
    End Property

    Public ReadOnly Property CenterY As Double
        Get
            Return (MinY + MaxY) * 0.5R
        End Get
    End Property
End Class

Public Class DrawingViewLineInfo
    Public Property Obj As Object
    Public Property Index As Integer
    Public Property ViewX1 As Double
    Public Property ViewY1 As Double
    Public Property ViewX2 As Double
    Public Property ViewY2 As Double
    Public Property X1 As Double
    Public Property Y1 As Double
    Public Property X2 As Double
    Public Property Y2 As Double
    Public Property Length As Double
    Public Property Orientation As String
    Public Property ReferencePoints As New List(Of ADBOReferencePointInfo)()

    Public ReadOnly Property MidX As Double
        Get
            Return (X1 + X2) * 0.5R
        End Get
    End Property

    Public ReadOnly Property MidY As Double
        Get
            Return (Y1 + Y2) * 0.5R
        End Get
    End Property
End Class

Public Class DrawingViewCircleInfo
    Public Property Obj As Object
    Public Property Index As Integer
    Public Property ViewCenterX As Double
    Public Property ViewCenterY As Double
    Public Property CenterX As Double
    Public Property CenterY As Double
    Public Property Radius As Double
    Public Property ReferencePoints As New List(Of ADBOReferencePointInfo)()
End Class

Public Class DrawingViewArcInfo
    Public Property Obj As Object
    Public Property Index As Integer
    Public Property ViewCenterX As Double
    Public Property ViewCenterY As Double
    Public Property CenterX As Double
    Public Property CenterY As Double
    Public Property Radius As Double
    Public Property ViewStartX As Double
    Public Property ViewStartY As Double
    Public Property ViewEndX As Double
    Public Property ViewEndY As Double
    Public Property StartX As Double
    Public Property StartY As Double
    Public Property EndX As Double
    Public Property EndY As Double
    Public Property ReferencePoints As New List(Of ADBOReferencePointInfo)()
End Class

Public NotInheritable Class DrawingViewGeometryExtractor
    Private Sub New()
    End Sub

    Public Shared Function Extract(view As Object, logger As AppLogger) As DrawingViewGeometryInfo
        If view Is Nothing Then Return Nothing

        Dim info As New DrawingViewGeometryInfo With {
            .View = view,
            .ViewName = SafeString(CallByNameSafe(view, "Name"))
        }

        Try
            CallByName(view, "Update", CallType.Method)
        Catch
        End Try

        Dim typeValue As String = SafeString(CallByNameSafe(view, "DrawingViewType"))
        Dim nameLower As String = info.ViewName.ToLowerInvariant()
        info.IsIsometric = nameLower.Contains("iso") OrElse typeValue.IndexOf("isometric", StringComparison.OrdinalIgnoreCase) >= 0 OrElse typeValue = "2"

        Dim hasRange As Boolean = TryReadRange(view, info.MinX, info.MinY, info.MaxX, info.MaxY)
        If hasRange Then
            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIM][GEOM][BBOX] view={0} minX={1:0.######} minY={2:0.######} maxX={3:0.######} maxY={4:0.######}",
                                      info.ViewName,
                                      info.MinX,
                                      info.MinY,
                                      info.MaxX,
                                      info.MaxY))
        Else
            logger?.Warn("[DIM][GEOM][WARN] view=" & info.ViewName & " reason=no_valid_range")
        End If

        ExtractLines(view, info, logger)
        ExtractCircles(view, info, logger)
        ExtractArcs(view, info, logger)

        logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[DIMV2][GEOM][EXTRACTED] view={0} usableLines={1} usableCircles={2} usableArcs={3}",
                                  info.ViewName,
                                  info.Lines.Count,
                                  info.Circles.Count,
                                  info.Arcs.Count))

        If Not hasRange AndAlso TryBuildGeometryBoundingBox(view, info, logger) Then
            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMV2][FRAME][GEOM_FALLBACK] view={0} minX={1:0.######} minY={2:0.######} maxX={3:0.######} maxY={4:0.######}",
                                      info.ViewName,
                                      info.MinX,
                                      info.MinY,
                                      info.MaxX,
                                      info.MaxY))
            hasRange = True
        End If

        If Not hasRange Then
            logger?.Warn("[DIMV2][FRAME][INVALID] view=" & info.ViewName & " reason=no_range_and_no_geom_bbox")
            Return Nothing
        End If

        Return info
    End Function

    Public Shared Function TryReadViewRangeForLab(view As Object,
                                                  logger As AppLogger,
                                                  ByRef minX As Double,
                                                  ByRef minY As Double,
                                                  ByRef maxX As Double,
                                                  ByRef maxY As Double,
                                                  Optional logPrefix As String = "[LAB][RANGE]") As Boolean
        minX = 0R : minY = 0R : maxX = 0R : maxY = 0R
        If view Is Nothing Then Return False

        logger?.Log(logPrefix & "[TRY]")

        If TryReadRangeAttempt(view, minX, minY, maxX, maxY, "A", False, logger, logPrefix) OrElse
           TryReadRangeAttempt(view, minX, minY, maxX, maxY, "B", True, logger, logPrefix) Then
            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      logPrefix & "[VALUES] minX={0:0.######} minY={1:0.######} maxX={2:0.######} maxY={3:0.######} width={4:0.######} height={5:0.######}",
                                      minX, minY, maxX, maxY, Math.Abs(maxX - minX), Math.Abs(maxY - minY)))
            Return True
        End If

        Return False
    End Function

    Private Shared Sub ExtractLines(view As Object, info As DrawingViewGeometryInfo, logger As AppLogger)
        Dim collection As Object = CallByNameSafe(view, "DVLines2d")
        Dim count As Integer = SafeCount(collection)
        logger?.Log("[DIM][GEOM][LINES] view=" & info.ViewName & " count=" & count.ToString(CultureInfo.InvariantCulture))
        Dim axisTol As Double = Math.Max(Math.Max(info.Width, info.Height) * 0.001R, 0.000001R)

        For i As Integer = 1 To count
            Dim lineObj As Object = CallByNameItemSafe(collection, i)
            If lineObj Is Nothing Then Continue For

            Dim vx1 As Double = 0, vy1 As Double = 0, vx2 As Double = 0, vy2 As Double = 0
            Dim sx1 As Double = 0, sy1 As Double = 0, sx2 As Double = 0, sy2 As Double = 0
            Dim haveSheetEndpoints As Boolean = False

            If TryGetLineEndpoints(lineObj, vx1, vy1, vx2, vy2) Then
                If TryViewToSheet(view, vx1, vy1, sx1, sy1) AndAlso TryViewToSheet(view, vx2, vy2, sx2, sy2) Then
                    haveSheetEndpoints = True
                ElseIf AreFinite(vx1, vy1, vx2, vy2) Then
                    sx1 = vx1 : sy1 = vy1 : sx2 = vx2 : sy2 = vy2
                    haveSheetEndpoints = True
                End If
            End If

            If Not haveSheetEndpoints Then
                Dim rx1 As Double = 0, ry1 As Double = 0, rx2 As Double = 0, ry2 As Double = 0
                If Not TryReadEntityRange(lineObj, rx1, ry1, rx2, ry2) Then Continue For
                sx1 = rx1 : sy1 = ry1 : sx2 = rx2 : sy2 = ry2
            End If

            If Not AreFinite(sx1, sy1, sx2, sy2) Then Continue For

            Dim dx As Double = sx2 - sx1
            Dim dy As Double = sy2 - sy1
            Dim len As Double = Math.Sqrt((dx * dx) + (dy * dy))
            If len <= 0.000001R Then len = Math.Max(Math.Abs(dx), Math.Abs(dy))
            Dim orientation As String = "Inclined"
            If Math.Abs(dy) <= axisTol Then
                orientation = "Horizontal"
            ElseIf Math.Abs(dx) <= axisTol Then
                orientation = "Vertical"
            End If

            info.Lines.Add(New DrawingViewLineInfo With {
                .Obj = lineObj,
                .Index = i,
                .ViewX1 = vx1,
                .ViewY1 = vy1,
                .ViewX2 = vx2,
                .ViewY2 = vy2,
                .X1 = sx1,
                .Y1 = sy1,
                .X2 = sx2,
                .Y2 = sy2,
                .Length = len,
                .Orientation = orientation
            })

            Dim lineInfo As DrawingViewLineInfo = info.Lines(info.Lines.Count - 1)
            lineInfo.ReferencePoints.AddRange(ADBOReferencePointKit.BuildForLine(lineInfo))
            ADBOReferencePointKit.LogPointKit(logger, info.ViewName, "LINE", lineInfo.Index.ToString(CultureInfo.InvariantCulture), lineInfo.ReferencePoints)
        Next
    End Sub

    Private Shared Sub ExtractCircles(view As Object, info As DrawingViewGeometryInfo, logger As AppLogger)
        Dim collection As Object = CallByNameSafe(view, "DVCircles2d")
        Dim count As Integer = SafeCount(collection)
        logger?.Log("[DIM][GEOM][CIRCLES] view=" & info.ViewName & " count=" & count.ToString(CultureInfo.InvariantCulture))

        For i As Integer = 1 To count
            Dim circleObj As Object = CallByNameItemSafe(collection, i)
            If circleObj Is Nothing Then Continue For

            Dim cxView As Double = 0, cyView As Double = 0
            Dim cxSheet As Double = 0, cySheet As Double = 0
            Dim radius As Double = 0R
            Dim haveCenter As Boolean = False
            If TryGetCenterPoint(circleObj, cxView, cyView) Then
                If TryViewToSheet(view, cxView, cyView, cxSheet, cySheet) Then
                    radius = TryReadSheetRadius(view, circleObj, cxView, cyView)
                    haveCenter = True
                ElseIf AreFinite(cxView, cyView) Then
                    cxSheet = cxView : cySheet = cyView
                    radius = TryReadRadiusFromRange(circleObj)
                    haveCenter = True
                End If
            End If

            If Not haveCenter Then
                Dim rx1 As Double = 0, ry1 As Double = 0, rx2 As Double = 0, ry2 As Double = 0
                If Not TryReadEntityRange(circleObj, rx1, ry1, rx2, ry2) Then Continue For
                cxSheet = (rx1 + rx2) * 0.5R
                cySheet = (ry1 + ry2) * 0.5R
                radius = Math.Max(Math.Abs(rx2 - rx1), Math.Abs(ry2 - ry1)) * 0.5R
            End If

            info.Circles.Add(New DrawingViewCircleInfo With {
                .Obj = circleObj,
                .Index = i,
                .ViewCenterX = cxView,
                .ViewCenterY = cyView,
                .CenterX = cxSheet,
                .CenterY = cySheet,
                .Radius = radius
            })

            Dim circleInfo As DrawingViewCircleInfo = info.Circles(info.Circles.Count - 1)
            circleInfo.ReferencePoints.AddRange(ADBOReferencePointKit.BuildForCircle(circleInfo))
            ADBOReferencePointKit.LogPointKit(logger, info.ViewName, "CIRCLE", circleInfo.Index.ToString(CultureInfo.InvariantCulture), circleInfo.ReferencePoints)
        Next
    End Sub

    Private Shared Sub ExtractArcs(view As Object, info As DrawingViewGeometryInfo, logger As AppLogger)
        Dim collection As Object = CallByNameSafe(view, "DVArcs2d")
        Dim count As Integer = SafeCount(collection)
        logger?.Log("[DIM][GEOM][ARCS] view=" & info.ViewName & " count=" & count.ToString(CultureInfo.InvariantCulture))

        For i As Integer = 1 To count
            Dim arcObj As Object = CallByNameItemSafe(collection, i)
            If arcObj Is Nothing Then Continue For

            Dim cxView As Double = 0, cyView As Double = 0
            Dim cxSheet As Double = 0, cySheet As Double = 0
            Dim radius As Double = 0R
            Dim sxView As Double = 0, syView As Double = 0, exView As Double = 0, eyView As Double = 0
            Dim sxSheet As Double = 0, sySheet As Double = 0, exSheet As Double = 0, eySheet As Double = 0
            Dim haveCenter As Boolean = False
            If TryGetCenterPoint(arcObj, cxView, cyView) Then
                If TryViewToSheet(view, cxView, cyView, cxSheet, cySheet) Then
                    radius = TryReadSheetRadius(view, arcObj, cxView, cyView)
                    haveCenter = True
                ElseIf AreFinite(cxView, cyView) Then
                    cxSheet = cxView : cySheet = cyView
                    radius = TryReadRadiusFromRange(arcObj)
                    haveCenter = True
                End If
            End If

            If Not haveCenter Then
                Dim rx1 As Double = 0, ry1 As Double = 0, rx2 As Double = 0, ry2 As Double = 0
                If Not TryReadEntityRange(arcObj, rx1, ry1, rx2, ry2) Then Continue For
                cxSheet = (rx1 + rx2) * 0.5R
                cySheet = (ry1 + ry2) * 0.5R
                radius = Math.Max(Math.Abs(rx2 - rx1), Math.Abs(ry2 - ry1)) * 0.5R
            End If

            If TryGetLineEndpoints(arcObj, sxView, syView, exView, eyView) Then
                TryViewToSheet(view, sxView, syView, sxSheet, sySheet)
                TryViewToSheet(view, exView, eyView, exSheet, eySheet)
            End If

            info.Arcs.Add(New DrawingViewArcInfo With {
                .Obj = arcObj,
                .Index = i,
                .ViewCenterX = cxView,
                .ViewCenterY = cyView,
                .CenterX = cxSheet,
                .CenterY = cySheet,
                .Radius = radius,
                .ViewStartX = sxView,
                .ViewStartY = syView,
                .ViewEndX = exView,
                .ViewEndY = eyView,
                .StartX = sxSheet,
                .StartY = sySheet,
                .EndX = exSheet,
                .EndY = eySheet
            })

            Dim arcInfo As DrawingViewArcInfo = info.Arcs(info.Arcs.Count - 1)
            arcInfo.ReferencePoints.AddRange(ADBOReferencePointKit.BuildForArc(arcInfo))
            ADBOReferencePointKit.LogPointKit(logger, info.ViewName, "ARC", arcInfo.Index.ToString(CultureInfo.InvariantCulture), arcInfo.ReferencePoints)
        Next
    End Sub

    Private Shared Function TryReadRange(view As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double) As Boolean
        Return TryReadRangeAttempt(view, minX, minY, maxX, maxY, "A", False, Nothing, Nothing) OrElse
               TryReadRangeAttempt(view, minX, minY, maxX, maxY, "B", True, Nothing, Nothing)
    End Function

    Private Shared Function TryReadRangeAttempt(view As Object,
                                                ByRef minX As Double,
                                                ByRef minY As Double,
                                                ByRef maxX As Double,
                                                ByRef maxY As Double,
                                                attemptLabel As String,
                                                useCallByName As Boolean,
                                                logger As AppLogger,
                                                logPrefix As String) As Boolean
        minX = 0R : minY = 0R : maxX = 0R : maxY = 0R
        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            logger?.Log(logPrefix & "[TRY_" & attemptLabel & "]")
            If useCallByName Then
                CallByName(view, "Range", CallType.Method, x1, y1, x2, y2)
            Else
                view.Range(x1, y1, x2, y2)
            End If
            minX = Math.Min(x1, x2)
            minY = Math.Min(y1, y2)
            maxX = Math.Max(x1, x2)
            maxY = Math.Max(y1, y2)
            If Not AreFinite(minX, minY, maxX, maxY) Then Return False
            If Not NormalizeThinBoundingBox(minX, minY, maxX, maxY) Then Return False
            logger?.Log(logPrefix & "[TRY_" & attemptLabel & "][OK]")
            Return True
        Catch ex As Exception
            If logger IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(logPrefix) Then
                logger.Warn(logPrefix & "[TRY_" & attemptLabel & "][FAIL] " & ex.Message)
            End If
            Return False
        End Try
    End Function

    Private Shared Function TryBuildGeometryBoundingBox(view As Object, info As DrawingViewGeometryInfo, logger As AppLogger) As Boolean
        If info Is Nothing Then Return False

        Dim minX As Double = Double.PositiveInfinity
        Dim minY As Double = Double.PositiveInfinity
        Dim maxX As Double = Double.NegativeInfinity
        Dim maxY As Double = Double.NegativeInfinity

        For Each line In info.Lines
            If line Is Nothing Then Continue For
            minX = Math.Min(minX, Math.Min(line.X1, line.X2))
            minY = Math.Min(minY, Math.Min(line.Y1, line.Y2))
            maxX = Math.Max(maxX, Math.Max(line.X1, line.X2))
            maxY = Math.Max(maxY, Math.Max(line.Y1, line.Y2))
        Next

        For Each circle In info.Circles
            If circle Is Nothing Then Continue For
            minX = Math.Min(minX, circle.CenterX - circle.Radius)
            minY = Math.Min(minY, circle.CenterY - circle.Radius)
            maxX = Math.Max(maxX, circle.CenterX + circle.Radius)
            maxY = Math.Max(maxY, circle.CenterY + circle.Radius)
        Next

        For Each arc In info.Arcs
            If arc Is Nothing Then Continue For
            minX = Math.Min(minX, arc.CenterX - arc.Radius)
            minY = Math.Min(minY, arc.CenterY - arc.Radius)
            maxX = Math.Max(maxX, arc.CenterX + arc.Radius)
            maxY = Math.Max(maxY, arc.CenterY + arc.Radius)
        Next

        If Double.IsInfinity(minX) OrElse Double.IsInfinity(minY) OrElse Double.IsInfinity(maxX) OrElse Double.IsInfinity(maxY) Then
            ReadBoundingBoxFromEntityRanges(view, minX, minY, maxX, maxY)
        End If

        If Double.IsInfinity(minX) OrElse Double.IsInfinity(minY) OrElse Double.IsInfinity(maxX) OrElse Double.IsInfinity(maxY) Then
            Return False
        End If

        If Not AreFinite(minX, minY, maxX, maxY) Then Return False
        logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[DIMV2][FRAME][GEOM_RAW] view={0} minX={1:0.######} minY={2:0.######} maxX={3:0.######} maxY={4:0.######} width={5:0.######} height={6:0.######}",
                                  info.ViewName,
                                  minX,
                                  minY,
                                  maxX,
                                  maxY,
                                  Math.Abs(maxX - minX),
                                  Math.Abs(maxY - minY)))

        If Not NormalizeThinBoundingBox(minX, minY, maxX, maxY) Then Return False

        info.MinX = minX
        info.MinY = minY
        info.MaxX = maxX
        info.MaxY = maxY
        Return True
    End Function

    Private Shared Sub ReadBoundingBoxFromEntityRanges(view As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double)
        ReadBoundingBoxFromCollection(CallByNameSafe(view, "DVLines2d"), minX, minY, maxX, maxY)
        ReadBoundingBoxFromCollection(CallByNameSafe(view, "DVCircles2d"), minX, minY, maxX, maxY)
        ReadBoundingBoxFromCollection(CallByNameSafe(view, "DVArcs2d"), minX, minY, maxX, maxY)
    End Sub

    Private Shared Sub ReadBoundingBoxFromCollection(collection As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim entity As Object = CallByNameItemSafe(collection, i)
            If entity Is Nothing Then Continue For

            Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
            If Not TryReadEntityRange(entity, x1, y1, x2, y2) Then Continue For

            minX = Math.Min(minX, x1)
            minY = Math.Min(minY, y1)
            maxX = Math.Max(maxX, x2)
            maxY = Math.Max(maxY, y2)
        Next
    End Sub

    Private Shared Function TryGetLineEndpoints(lineObj As Object, ByRef x1 As Double, ByRef y1 As Double, ByRef x2 As Double, ByRef y2 As Double) As Boolean
        x1 = 0R : y1 = 0R : x2 = 0R : y2 = 0R
        If lineObj Is Nothing Then Return False

        Try
            lineObj.GetStartPoint(x1, y1)
            lineObj.GetEndPoint(x2, y2)
            Return AreFinite(x1, y1, x2, y2)
        Catch
            Try
                CallByName(lineObj, "GetStartPoint", CallType.Method, x1, y1)
                CallByName(lineObj, "GetEndPoint", CallType.Method, x2, y2)
                Return AreFinite(x1, y1, x2, y2)
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function TryGetCenterPoint(obj As Object, ByRef x As Double, ByRef y As Double) As Boolean
        x = 0R : y = 0R
        If obj Is Nothing Then Return False

        Try
            obj.GetCenterPoint(x, y)
            Return AreFinite(x, y)
        Catch
            Try
                CallByName(obj, "GetCenterPoint", CallType.Method, x, y)
                Return AreFinite(x, y)
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function TryReadSheetRadius(view As Object, obj As Object, cxView As Double, cyView As Double) As Double
        Try
            Dim radiusView As Double = Convert.ToDouble(CallByName(obj, "Radius", CallType.Get), CultureInfo.InvariantCulture)
            Dim rxSheet As Double = 0, rySheet As Double = 0, cxSheet As Double = 0, cySheet As Double = 0
            If TryViewToSheet(view, cxView, cyView, cxSheet, cySheet) AndAlso
               TryViewToSheet(view, cxView + radiusView, cyView, rxSheet, rySheet) Then
                Return Math.Sqrt(Math.Pow(rxSheet - cxSheet, 2) + Math.Pow(rySheet - cySheet, 2))
            End If
        Catch
        End Try

        Try
            Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
            CallByName(obj, "Range", CallType.Method, x1, y1, x2, y2)
            Dim sx1 As Double = 0, sy1 As Double = 0, sx2 As Double = 0, sy2 As Double = 0
            If TryViewToSheet(view, x1, y1, sx1, sy1) AndAlso TryViewToSheet(view, x2, y2, sx2, sy2) Then
                Return Math.Abs(sx2 - sx1) * 0.5R
            End If
        Catch
        End Try

        Return 0R
    End Function

    Private Shared Function TryViewToSheet(view As Object, xView As Double, yView As Double, ByRef xSheet As Double, ByRef ySheet As Double) As Boolean
        xSheet = 0R : ySheet = 0R
        If view Is Nothing Then Return False

        Try
            view.ViewToSheet(xView, yView, xSheet, ySheet)
            Return AreFinite(xSheet, ySheet)
        Catch
            Try
                CallByName(view, "ViewToSheet", CallType.Method, xView, yView, xSheet, ySheet)
                Return AreFinite(xSheet, ySheet)
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function TryReadEntityRange(obj As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double) As Boolean
        minX = 0R : minY = 0R : maxX = 0R : maxY = 0R
        If obj Is Nothing Then Return False
        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            obj.Range(x1, y1, x2, y2)
            minX = Math.Min(x1, x2)
            minY = Math.Min(y1, y2)
            maxX = Math.Max(x1, x2)
            maxY = Math.Max(y1, y2)
            Return AreFinite(minX, minY, maxX, maxY)
        Catch
            Try
                Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
                CallByName(obj, "Range", CallType.Method, x1, y1, x2, y2)
                minX = Math.Min(x1, x2)
                minY = Math.Min(y1, y2)
                maxX = Math.Max(x1, x2)
                maxY = Math.Max(y1, y2)
                Return AreFinite(minX, minY, maxX, maxY)
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function TryReadRadiusFromRange(obj As Object) As Double
        Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
        If TryReadEntityRange(obj, x1, y1, x2, y2) Then
            Return Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1)) * 0.5R
        End If
        Return 0R
    End Function

    Private Shared Function NormalizeThinBoundingBox(ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double) As Boolean
        Dim width As Double = Math.Abs(maxX - minX)
        Dim height As Double = Math.Abs(maxY - minY)
        Dim maxSpan As Double = Math.Max(width, height)

        If maxSpan <= 0.000001R Then Return False

        Dim inflate As Double = Math.Max(maxSpan * 0.02R, 0.001R)
        If width <= 0.000001R Then
            Dim cx As Double = (minX + maxX) * 0.5R
            minX = cx - (inflate * 0.5R)
            maxX = cx + (inflate * 0.5R)
        End If

        If height <= 0.000001R Then
            Dim cy As Double = (minY + maxY) * 0.5R
            minY = cy - (inflate * 0.5R)
            maxY = cy + (inflate * 0.5R)
        End If

        Return True
    End Function

    Private Shared Function CallByNameSafe(obj As Object, member As String) As Object
        If obj Is Nothing Then Return Nothing
        Try
            Return CallByName(obj, member, CallType.Get)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function CallByNameItemSafe(collection As Object, index As Integer) As Object
        If collection Is Nothing Then Return Nothing
        Try
            Return CallByName(collection, "Item", CallType.Method, index)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function SafeString(value As Object) As String
        If value Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(value, CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function AreFinite(ParamArray values As Double()) As Boolean
        For Each value In values
            If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
        Next
        Return True
    End Function

End Class
