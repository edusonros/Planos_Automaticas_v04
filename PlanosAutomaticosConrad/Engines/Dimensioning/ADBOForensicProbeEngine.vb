Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports Microsoft.VisualBasic

Public Class ADBOForensicProbeResult
    Public Property DftPath As String
    Public Property ViewsVisited As Integer
    Public Property ViewsUsable As Integer
    Public Property LinesFound As Integer
    Public Property CirclesFound As Integer
    Public Property ArcsFound As Integer
    Public Property PairAttempts As Integer
    Public Property PairSuccesses As Integer
    Public Property Success As Boolean
    Public Property Messages As New List(Of String)()
    Public Property Warnings As New List(Of String)()
    Public Property Errors As New List(Of String)()
End Class

Friend Class ProbeLineInfo
    Public Property Obj As Object
    Public Property Index As Integer
    Public Property X1 As Double
    Public Property Y1 As Double
    Public Property X2 As Double
    Public Property Y2 As Double
    Public Property MidX As Double
    Public Property MidY As Double
    Public Property Orientation As String
End Class

Friend Class ProbeCircleInfo
    Public Property Obj As Object
    Public Property Index As Integer
    Public Property CenterX As Double
    Public Property CenterY As Double
End Class

Public Class ADBOForensicProbeEngine
    Private ReadOnly _logger As AppLogger
    Private Const ProbeOffsetM As Double = 0.012R

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function RunProbe(dftPath As String, Optional openSolidEdgeVisible As Boolean = True) As ADBOForensicProbeResult
        Dim result As New ADBOForensicProbeResult With {.DftPath = dftPath}
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            result.Errors.Add("DFT no encontrado: " & dftPath)
            _logger.Error("[ADBO-PROBE][FAIL] dft_not_found=" & dftPath)
            Return result
        End If

        _logger.Log("[ADBO-PROBE][START] " & dftPath)
        Dim session As New SolidEdgeSession(_logger)
        Dim draftDoc As Object = Nothing
        Dim openedHere As Boolean = False

        Try
            If Not session.Connect(openSolidEdgeVisible) Then
                result.Errors.AddRange(_logger.Errors)
                Return result
            End If

            Dim app As Object = session.ApplicationObject
            draftDoc = OpenDraftDocument(app, dftPath)
            openedHere = draftDoc IsNot Nothing
            If draftDoc Is Nothing Then Throw New InvalidOperationException("No se pudo abrir el DFT para la sonda ADBO.")

            Dim sheet As Object = CallByName(draftDoc, "ActiveSheet", CallType.Get)
            If sheet Is Nothing Then Throw New InvalidOperationException("No se pudo obtener ActiveSheet.")

            Dim dims As Object = CallByName(sheet, "Dimensions", CallType.Get)
            If dims Is Nothing Then Throw New InvalidOperationException("No se pudo obtener Sheet.Dimensions.")

            LogDimensionsApi(sheet)

            For Each view In EnumerateDrawingViews(sheet)
                If view Is Nothing Then Continue For
                Dim viewName As String = SafeString(CallByNameSafe(view, "Name"))
                If IsIsometricView(view, viewName) Then
                    _logger.Log("[ADBO-PROBE][VIEW][SKIP] name=" & viewName & " reason=isometric")
                    Continue For
                End If

                result.ViewsVisited += 1
                _logger.Log("[ADBO-PROBE][VIEW][START] name=" & viewName)

                Dim lines = ProbeLines(view, viewName, result)
                Dim circles = ProbeCircles(view, viewName, result)
                ProbeArcs(view, viewName, result)

                If lines.Count > 0 OrElse circles.Count > 0 Then
                    result.ViewsUsable += 1
                End If

                Dim verticals = lines.Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).
                                      OrderBy(Function(l) Math.Min(l.X1, l.X2)).
                                      ToList()
                Dim horizontals = lines.Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).
                                        OrderBy(Function(l) Math.Min(l.Y1, l.Y2)).
                                        ToList()

                If verticals.Count >= 2 Then
                    Dim leftLine = verticals.First()
                    Dim rightLine = verticals.Last()
                    Dim anchorX = (leftLine.MidX + rightLine.MidX) * 0.5R
                    Dim anchorY = Math.Max(leftLine.MidY, rightLine.MidY) + ProbeOffsetM
                    TryProbeDistance(dims, leftLine.Obj, rightLine.Obj, leftLine.MidX, leftLine.MidY, rightLine.MidX, rightLine.MidY, anchorX, anchorY, "H_TOTAL_" & viewName, result)
                Else
                    _logger.Warn("[ADBO-PROBE][CAND][SKIP] type=H_TOTAL view=" & viewName & " reason=not_enough_verticals")
                End If

                If horizontals.Count >= 2 Then
                    Dim bottomLine = horizontals.First()
                    Dim topLine = horizontals.Last()
                    Dim anchorX = Math.Max(bottomLine.MidX, topLine.MidX) + ProbeOffsetM
                    Dim anchorY = (bottomLine.MidY + topLine.MidY) * 0.5R
                    TryProbeDistance(dims, bottomLine.Obj, topLine.Obj, bottomLine.MidX, bottomLine.MidY, topLine.MidX, topLine.MidY, anchorX, anchorY, "V_TOTAL_" & viewName, result)
                Else
                    _logger.Warn("[ADBO-PROBE][CAND][SKIP] type=V_TOTAL view=" & viewName & " reason=not_enough_horizontals")
                End If

                If circles.Count > 0 AndAlso verticals.Count > 0 Then
                    Dim refLine = verticals.First()
                    For Each circle In circles.Take(2)
                        Dim anchorX = (refLine.MidX + circle.CenterX) * 0.5R
                        Dim anchorY = circle.CenterY - ProbeOffsetM
                        TryProbeDistance(dims, refLine.Obj, circle.Obj, refLine.MidX, refLine.MidY, circle.CenterX, circle.CenterY, anchorX, anchorY, "HOLE_X_" & viewName & "_" & circle.Index.ToString(CultureInfo.InvariantCulture), result)
                    Next
                End If

                If circles.Count > 0 AndAlso horizontals.Count > 0 Then
                    Dim refLine = horizontals.First()
                    For Each circle In circles.Take(2)
                        Dim anchorX = circle.CenterX + ProbeOffsetM
                        Dim anchorY = (refLine.MidY + circle.CenterY) * 0.5R
                        TryProbeDistance(dims, refLine.Obj, circle.Obj, refLine.MidX, refLine.MidY, circle.CenterX, circle.CenterY, anchorX, anchorY, "HOLE_Y_" & viewName & "_" & circle.Index.ToString(CultureInfo.InvariantCulture), result)
                    Next
                End If

                _logger.Log("[ADBO-PROBE][VIEW][END] name=" & viewName)
            Next

            result.Success = result.PairSuccesses > 0
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[ADBO-PROBE][SUMMARY] views={0} usableViews={1} lines={2} circles={3} arcs={4} attempts={5} successes={6} success={7}",
                                      result.ViewsVisited,
                                      result.ViewsUsable,
                                      result.LinesFound,
                                      result.CirclesFound,
                                      result.ArcsFound,
                                      result.PairAttempts,
                                      result.PairSuccesses,
                                      result.Success.ToString()))
        Catch ex As Exception
            _logger.Error("[ADBO-PROBE][FAIL] " & ex.Message)
            result.Errors.Add(ex.Message)
        Finally
            Try
                If draftDoc IsNot Nothing AndAlso openSolidEdgeVisible Then
                    CallByName(draftDoc, "Activate", CallType.Method)
                End If
            Catch
            End Try

            session.Disconnect()
            result.Messages.AddRange(_logger.Messages)
            result.Warnings.AddRange(_logger.Warnings)
            result.Errors.AddRange(_logger.Errors)
        End Try

        Return result
    End Function

    Private Function ProbeLines(view As Object, viewName As String, result As ADBOForensicProbeResult) As List(Of ProbeLineInfo)
        Dim output As New List(Of ProbeLineInfo)()
        Dim coll As Object = CallByNameSafe(view, "DVLines2d")
        Dim count As Integer = SafeCount(coll)
        _logger.Log("[ADBO-PROBE][GEOM][LINE] view=" & viewName & " count=" & count.ToString(CultureInfo.InvariantCulture))

        For i As Integer = 1 To count
            Try
                Dim lineObj As Object = CallByName(coll, "Item", CallType.Method, i)
                Dim vx1 As Double = 0R, vy1 As Double = 0R, vx2 As Double = 0R, vy2 As Double = 0R
                If Not TryGetLineEndpointsView(lineObj, vx1, vy1, vx2, vy2) Then
                    _logger.Warn("[ADBO-PROBE][LINE][SKIP] view=" & viewName & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " reason=no_endpoints")
                    Continue For
                End If

                Dim sx1 As Double = 0R, sy1 As Double = 0R, sx2 As Double = 0R, sy2 As Double = 0R
                If Not TryViewToSheet(view, vx1, vy1, sx1, sy1) OrElse Not TryViewToSheet(view, vx2, vy2, sx2, sy2) Then
                    _logger.Warn("[ADBO-PROBE][LINE][SKIP] view=" & viewName & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " reason=view_to_sheet_failed")
                    Continue For
                End If

                Dim info As New ProbeLineInfo With {
                    .Obj = lineObj,
                    .Index = i,
                    .X1 = sx1,
                    .Y1 = sy1,
                    .X2 = sx2,
                    .Y2 = sy2,
                    .MidX = (sx1 + sx2) * 0.5R,
                    .MidY = (sy1 + sy2) * 0.5R,
                    .Orientation = If(Math.Abs(sx2 - sx1) >= Math.Abs(sy2 - sy1), "Horizontal", "Vertical")
                }
                output.Add(info)
                result.LinesFound += 1
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO-PROBE][LINE] view={0} idx={1} v1=({2:0.######},{3:0.######}) v2=({4:0.######},{5:0.######}) s1=({6:0.######},{7:0.######}) s2=({8:0.######},{9:0.######}) mid=({10:0.######},{11:0.######}) orientation={12}",
                                          viewName,
                                          i,
                                          vx1,
                                          vy1,
                                          vx2,
                                          vy2,
                                          sx1,
                                          sy1,
                                          sx2,
                                          sy2,
                                          info.MidX,
                                          info.MidY,
                                          info.Orientation))
            Catch ex As Exception
                _logger.Warn("[ADBO-PROBE][LINE][ERR] view=" & viewName & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " msg=" & ex.Message)
            End Try
        Next

        Return output
    End Function

    Private Function ProbeCircles(view As Object, viewName As String, result As ADBOForensicProbeResult) As List(Of ProbeCircleInfo)
        Dim output As New List(Of ProbeCircleInfo)()
        Dim coll As Object = CallByNameSafe(view, "DVCircles2d")
        Dim count As Integer = SafeCount(coll)
        _logger.Log("[ADBO-PROBE][GEOM][CIRCLE] view=" & viewName & " count=" & count.ToString(CultureInfo.InvariantCulture))

        For i As Integer = 1 To count
            Try
                Dim circleObj As Object = CallByName(coll, "Item", CallType.Method, i)
                Dim vx As Double = 0R, vy As Double = 0R
                If Not TryGetCenterPointView(circleObj, vx, vy) Then
                    _logger.Warn("[ADBO-PROBE][CIRCLE][SKIP] view=" & viewName & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " reason=no_center")
                    Continue For
                End If

                Dim sx As Double = 0R, sy As Double = 0R
                If Not TryViewToSheet(view, vx, vy, sx, sy) Then
                    _logger.Warn("[ADBO-PROBE][CIRCLE][SKIP] view=" & viewName & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " reason=view_to_sheet_failed")
                    Continue For
                End If

                output.Add(New ProbeCircleInfo With {.Obj = circleObj, .Index = i, .CenterX = sx, .CenterY = sy})
                result.CirclesFound += 1
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO-PROBE][CIRCLE] view={0} idx={1} centerView=({2:0.######},{3:0.######}) centerSheet=({4:0.######},{5:0.######})",
                                          viewName,
                                          i,
                                          vx,
                                          vy,
                                          sx,
                                          sy))
            Catch ex As Exception
                _logger.Warn("[ADBO-PROBE][CIRCLE][ERR] view=" & viewName & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " msg=" & ex.Message)
            End Try
        Next

        Return output
    End Function

    Private Sub ProbeArcs(view As Object, viewName As String, result As ADBOForensicProbeResult)
        Dim coll As Object = CallByNameSafe(view, "DVArcs2d")
        Dim count As Integer = SafeCount(coll)
        _logger.Log("[ADBO-PROBE][GEOM][ARC] view=" & viewName & " count=" & count.ToString(CultureInfo.InvariantCulture))

        For i As Integer = 1 To count
            Try
                Dim arcObj As Object = CallByName(coll, "Item", CallType.Method, i)
                Dim vx As Double = 0R, vy As Double = 0R
                If TryGetCenterPointView(arcObj, vx, vy) Then
                    Dim sx As Double = 0R, sy As Double = 0R
                    If TryViewToSheet(view, vx, vy, sx, sy) Then
                        result.ArcsFound += 1
                        _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                                  "[ADBO-PROBE][ARC] view={0} idx={1} centerView=({2:0.######},{3:0.######}) centerSheet=({4:0.######},{5:0.######})",
                                                  viewName,
                                                  i,
                                                  vx,
                                                  vy,
                                                  sx,
                                                  sy))
                    End If
                End If
            Catch ex As Exception
                _logger.Warn("[ADBO-PROBE][ARC][ERR] view=" & viewName & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " msg=" & ex.Message)
            End Try
        Next
    End Sub

    Private Sub TryProbeDistance(dims As Object,
                                 object1 As Object,
                                 object2 As Object,
                                 pick1X As Double,
                                 pick1Y As Double,
                                 pick2X As Double,
                                 pick2Y As Double,
                                 anchorX As Double,
                                 anchorY As Double,
                                 label As String,
                                 result As ADBOForensicProbeResult)
        result.PairAttempts += 1
        _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[ADBO-PROBE][CAND] label={0} p1=({1:0.######},{2:0.######}) p2=({3:0.######},{4:0.######}) anchor=({5:0.######},{6:0.######})",
                                  label,
                                  pick1X,
                                  pick1Y,
                                  pick2X,
                                  pick2Y,
                                  anchorX,
                                  anchorY))

        Dim created As Object = Nothing
        Dim methodUsed As String = String.Empty
        Dim ok As Boolean = DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
            dims,
            object1,
            object2,
            pick1X,
            pick1Y,
            pick2X,
            pick2Y,
            _logger,
            label,
            preferKeyPoints:=False,
            createdDimension:=created,
            methodUsed:=methodUsed)

        _logger.Log("[ADBO-PROBE][RESULT] label=" & label & " ok=" & ok.ToString() & " method=" & methodUsed)
        If ok Then
            result.PairSuccesses += 1
            DimensionPlacementService.TryDeleteDimension(created)
        End If
    End Sub

    Private Function EnumerateDrawingViews(sheet As Object) As IEnumerable(Of Object)
        Dim output As New List(Of Object)()
        Dim coll As Object = CallByNameSafe(sheet, "DrawingViews")
        Dim count As Integer = SafeCount(coll)
        For i As Integer = 1 To count
            Try
                output.Add(CallByName(coll, "Item", CallType.Method, i))
            Catch
            End Try
        Next
        Return output
    End Function

    Private Function OpenDraftDocument(app As Object, dftPath As String) As Object
        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            If documents Is Nothing Then Return Nothing
            Return CallByName(documents, "Open", CallType.Method, dftPath)
        Catch
            Return Nothing
        End Try
    End Function

    Private Sub LogDimensionsApi(sheet As Object)
        Try
            Dim dims As Object = CallByName(sheet, "Dimensions", CallType.Get)
            If dims Is Nothing Then Return
            Dim methods As IEnumerable(Of MethodInfo) = dims.GetType().GetMethods(BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).
                Where(Function(m) Not m.IsSpecialName AndAlso m.Name.StartsWith("Add", StringComparison.OrdinalIgnoreCase)).
                GroupBy(Function(m) m.Name).
                Select(Function(g) g.First())
            For Each methodInfo In methods
                _logger.Log("[ADBO-PROBE][API] " & methodInfo.Name)
            Next
        Catch ex As Exception
            _logger.Warn("[ADBO-PROBE][API][WARN] " & ex.Message)
        End Try
    End Sub

    Private Function IsIsometricView(view As Object, viewName As String) As Boolean
        Dim typeValue As String = SafeString(CallByNameSafe(view, "DrawingViewType"))
        Dim nameLower As String = If(viewName, String.Empty).ToLowerInvariant()
        Return nameLower.Contains("iso") OrElse typeValue.IndexOf("isometric", StringComparison.OrdinalIgnoreCase) >= 0 OrElse typeValue = "2"
    End Function

    Private Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Function CallByNameSafe(instance As Object, memberName As String) As Object
        If instance Is Nothing Then Return Nothing
        Try
            Return CallByName(instance, memberName, CallType.Get)
        Catch
            Return Nothing
        End Try
    End Function

    Private Function SafeString(value As Object) As String
        If value Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(value, CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Function TryGetLineEndpointsView(lineObj As Object, ByRef x1 As Double, ByRef y1 As Double, ByRef x2 As Double, ByRef y2 As Double) As Boolean
        x1 = 0R : y1 = 0R : x2 = 0R : y2 = 0R
        If lineObj Is Nothing Then Return False

        Try
            lineObj.GetStartPoint(x1, y1)
            lineObj.GetEndPoint(x2, y2)
            Return True
        Catch
            Try
                CallByName(lineObj, "GetStartPoint", CallType.Method, x1, y1)
                CallByName(lineObj, "GetEndPoint", CallType.Method, x2, y2)
                Return True
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Function TryGetCenterPointView(entityObj As Object, ByRef x As Double, ByRef y As Double) As Boolean
        x = 0R : y = 0R
        If entityObj Is Nothing Then Return False

        Try
            entityObj.GetCenterPoint(x, y)
            Return True
        Catch
            Try
                CallByName(entityObj, "GetCenterPoint", CallType.Method, x, y)
                Return True
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Function TryViewToSheet(view As Object, viewX As Double, viewY As Double, ByRef sheetX As Double, ByRef sheetY As Double) As Boolean
        sheetX = 0R : sheetY = 0R
        If view Is Nothing Then Return False

        Try
            view.ViewToSheet(viewX, viewY, sheetX, sheetY)
            Return Not (Double.IsNaN(sheetX) OrElse Double.IsNaN(sheetY))
        Catch
            Try
                CallByName(view, "ViewToSheet", CallType.Method, viewX, viewY, sheetX, sheetY)
                Return Not (Double.IsNaN(sheetX) OrElse Double.IsNaN(sheetY))
            Catch
                Return False
            End Try
        End Try
    End Function
End Class
