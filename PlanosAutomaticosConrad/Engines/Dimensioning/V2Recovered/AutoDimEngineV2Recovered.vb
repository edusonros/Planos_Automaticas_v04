Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports Microsoft.VisualBasic

Public Class AutoDimV2RecoveredResult
    Public Property Success As Boolean
    Public Property DftPath As String
    Public Property ViewsVisited As Integer
    Public Property ViewsUsed As Integer
    Public Property ExteriorCreated As Integer
    Public Property HoleAuxCreated As Integer
    Public Property Created As Integer
    Public Property Kept As Integer
    Public Property RejectedWrongValue As Integer
    Public Property RejectedComError As Integer
    Public Property RejectedNoDisplayData As Integer
    Public Property RejectedNoKeyPoints As Integer
    Public Property RejectedInvalidGeometry As Integer
    Public Property DrivenButRelatedCountZero As Integer
    Public Property AuxDrivenDimension As Integer
    Public Property Messages As New List(Of String)()
    Public Property Warnings As New List(Of String)()
    Public Property Errors As New List(Of String)()
End Class

Friend Class AutoDimV2RecoveredTrial
    Public Property Label As String
    Public Property RouteName As String
    Public Property ViewName As String
    Public Property FeatureName As String
    Public Property DimensionObject As Object
    Public Property MethodUsed As String
    Public Property ExpectedSheet As Double
    Public Property ExpectedModel As Double
    Public Property ScaleFactor As Double
    Public Property IsAuxLine As Boolean
    Public Property AuxObject As Object
End Class

Public Class AutoDimEngineV2Recovered
    Private Const ModelTolerance As Double = 0.001R
    Private Const SheetTolerance As Double = 0.0002R
    Public Property ProcessOnlyMainView As Boolean = True

    Private ReadOnly _logger As AppLogger

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function AutoDimensionDraft(dftPath As String, Optional openSolidEdgeVisible As Boolean = True) As AutoDimV2RecoveredResult
        Dim result As New AutoDimV2RecoveredResult With {.DftPath = dftPath}
        Dim trials As New List(Of AutoDimV2RecoveredTrial)()

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            result.Errors.Add("DFT no encontrado: " & dftPath)
            _logger.Error("[DIMV2REC][FAIL] dft_not_found=" & dftPath)
            Return result
        End If

        _logger.Log("[DIMV2REC][START] " & dftPath)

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
            If draftDoc Is Nothing Then Throw New InvalidOperationException("No se pudo abrir el DFT.")

            Dim sheet As Object = CallByName(draftDoc, "ActiveSheet", CallType.Get)
            Dim dims As Object = CallByName(sheet, "Dimensions", CallType.Get)
            If sheet Is Nothing OrElse dims Is Nothing Then Throw New InvalidOperationException("No se pudo obtener ActiveSheet/Dimensions.")

            Dim views As Object = CallByName(sheet, "DrawingViews", CallType.Get)
            Dim count As Integer = SafeCount(views)

            Dim usableViews As New List(Of DrawingViewGeometryInfo)()
            For i As Integer = 1 To count
                Dim view As Object = CallByNameItemSafe(views, i)
                If view Is Nothing Then Continue For

                result.ViewsVisited += 1
                Dim info As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(view, _logger)
                If info Is Nothing Then
                    _logger.Log("[DIMV2REC][VIEW][SKIP] idx=" & i.ToString(CultureInfo.InvariantCulture) & " reason=no_geometry")
                    result.RejectedInvalidGeometry += 1
                    Continue For
                End If

                If info.IsIsometric Then
                    _logger.Log("[DIMV2REC][VIEW][SKIP] view=" & info.ViewName & " reason=isometric")
                    Continue For
                End If

                If info.Width <= 0R OrElse info.Height <= 0R Then
                    _logger.Log("[DIMV2REC][VIEW][SKIP] view=" & info.ViewName & " reason=invalid_bbox")
                    result.RejectedInvalidGeometry += 1
                    Continue For
                End If

                usableViews.Add(info)
            Next

            Dim viewsToProcess As List(Of DrawingViewGeometryInfo)
            If ProcessOnlyMainView Then
                Dim mainView = usableViews.OrderByDescending(Function(v) v.Area).FirstOrDefault()
                viewsToProcess = If(mainView Is Nothing, New List(Of DrawingViewGeometryInfo)(), New List(Of DrawingViewGeometryInfo) From {mainView})
            Else
                viewsToProcess = usableViews
            End If

            For Each info In viewsToProcess
                result.ViewsUsed += 1
                _logger.Log("[DIMV2REC][VIEW][SELECT] view=" & info.ViewName)
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[DIMV2REC][VIEW][BBOX] view={0} minX={1:0.######} minY={2:0.######} maxX={3:0.######} maxY={4:0.######}",
                                          info.ViewName, info.MinX, info.MinY, info.MaxX, info.MaxY))
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[DIMV2REC][VIEW][GEOM] view={0} lines={1} circles={2} arcs={3}",
                                          info.ViewName, info.Lines.Count, info.Circles.Count, info.Arcs.Count))

                CreateExteriorDimensions(dims, info, result, trials)
                CreateHoleDimensions(sheet, dims, info, result, trials)
            Next

            ValidateTrials(trials, result)
            result.Success = result.Kept > 0

            _logger.Log("[DIMV2REC][SUMMARY]")
            _logger.Log("ViewsVisited=" & result.ViewsVisited.ToString(CultureInfo.InvariantCulture))
            _logger.Log("ViewsUsed=" & result.ViewsUsed.ToString(CultureInfo.InvariantCulture))
            _logger.Log("ExteriorCreated=" & result.ExteriorCreated.ToString(CultureInfo.InvariantCulture))
            _logger.Log("HoleAuxCreated=" & result.HoleAuxCreated.ToString(CultureInfo.InvariantCulture))
            _logger.Log("Created=" & result.Created.ToString(CultureInfo.InvariantCulture))
            _logger.Log("Kept=" & result.Kept.ToString(CultureInfo.InvariantCulture))
            _logger.Log("RejectedWrongValue=" & result.RejectedWrongValue.ToString(CultureInfo.InvariantCulture))
            _logger.Log("RejectedComError=" & result.RejectedComError.ToString(CultureInfo.InvariantCulture))
            _logger.Log("RejectedNoDisplayData=" & result.RejectedNoDisplayData.ToString(CultureInfo.InvariantCulture))
            _logger.Log("RejectedNoKeyPoints=" & result.RejectedNoKeyPoints.ToString(CultureInfo.InvariantCulture))
            _logger.Log("RejectedInvalidGeometry=" & result.RejectedInvalidGeometry.ToString(CultureInfo.InvariantCulture))
            _logger.Log("DrivenButRelatedCountZero=" & result.DrivenButRelatedCountZero.ToString(CultureInfo.InvariantCulture))
            _logger.Log("AuxDrivenDimension=" & result.AuxDrivenDimension.ToString(CultureInfo.InvariantCulture))
            _logger.Log("Success=" & result.Success.ToString())
        Catch ex As Exception
            _logger.Error("[DIMV2REC][FAIL] " & ex.Message)
            result.Errors.Add(ex.Message)
        Finally
            Try
                If openedHere AndAlso draftDoc IsNot Nothing Then
                    CallByName(draftDoc, "Save", CallType.Method)
                End If
            Catch
            End Try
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

    Private Sub CreateExteriorDimensions(dims As Object,
                                         viewInfo As DrawingViewGeometryInfo,
                                         result As AutoDimV2RecoveredResult,
                                         trials As IList(Of AutoDimV2RecoveredTrial))
        Dim verticals = viewInfo.Lines.Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).
            OrderBy(Function(l) Math.Min(l.X1, l.X2)).ToList()
        Dim horizontals = viewInfo.Lines.Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).
            OrderBy(Function(l) Math.Min(l.Y1, l.Y2)).ToList()
        Dim scaleFactor = TryReadViewScaleFactor(viewInfo.View)
        Dim offset = ComputeOffset(viewInfo)

        If verticals.Count >= 2 Then
            Dim leftLine = verticals.First()
            Dim rightLine = verticals.Last()
            Dim yDim = viewInfo.MaxY + offset
            Dim p1 As New ADBOReferencePointInfo With {.PointKind = "B_SilhouetteProximity", .SourceMethod = "V2Recovered_Horizontal", .XSheet = Math.Min(leftLine.X1, leftLine.X2), .YSheet = yDim}
            Dim p2 As New ADBOReferencePointInfo With {.PointKind = "B_SilhouetteProximity", .SourceMethod = "V2Recovered_Horizontal", .XSheet = Math.Max(rightLine.X1, rightLine.X2), .YSheet = yDim}
            Dim expectedSheet = Math.Abs(p2.XSheet - p1.XSheet)
            _logger.Log("[DIMV2REC][EXT][H_TOTAL][TRY] view=" & viewInfo.ViewName)
            If TryCreateAdbo(dims, leftLine.Obj, rightLine.Obj, p1, p2, "H_TOTAL_" & viewInfo.ViewName, viewInfo.ViewName, "H_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, trials) Then
                result.ExteriorCreated += 1
                _logger.Log("[DIMV2REC][EXT][H_TOTAL][OK] view=" & viewInfo.ViewName)
            End If
        End If

        If horizontals.Count >= 2 Then
            Dim bottomLine = horizontals.First()
            Dim topLine = horizontals.Last()
            Dim xDim = viewInfo.MaxX + offset
            Dim p1 As New ADBOReferencePointInfo With {.PointKind = "B_SilhouetteProximity", .SourceMethod = "V2Recovered_Vertical", .XSheet = xDim, .YSheet = Math.Min(bottomLine.Y1, bottomLine.Y2)}
            Dim p2 As New ADBOReferencePointInfo With {.PointKind = "B_SilhouetteProximity", .SourceMethod = "V2Recovered_Vertical", .XSheet = xDim, .YSheet = Math.Max(topLine.Y1, topLine.Y2)}
            Dim expectedSheet = Math.Abs(p2.YSheet - p1.YSheet)
            _logger.Log("[DIMV2REC][EXT][V_TOTAL][TRY] view=" & viewInfo.ViewName)
            If TryCreateAdbo(dims, bottomLine.Obj, topLine.Obj, p1, p2, "V_TOTAL_" & viewInfo.ViewName, viewInfo.ViewName, "V_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, trials) Then
                result.ExteriorCreated += 1
                _logger.Log("[DIMV2REC][EXT][V_TOTAL][OK] view=" & viewInfo.ViewName)
            End If
        End If
    End Sub

    Private Sub CreateHoleDimensions(sheet As Object,
                                     dims As Object,
                                     viewInfo As DrawingViewGeometryInfo,
                                     result As AutoDimV2RecoveredResult,
                                     trials As IList(Of AutoDimV2RecoveredTrial))
        If viewInfo.Circles.Count = 0 Then Return

        _logger.Log("[DIMV2REC][HOLES][DETECT] view=" & viewInfo.ViewName & " circles=" & viewInfo.Circles.Count.ToString(CultureInfo.InvariantCulture))

        Dim verticals = viewInfo.Lines.Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).
            OrderBy(Function(l) Math.Min(l.X1, l.X2)).ToList()
        Dim horizontals = viewInfo.Lines.Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).
            OrderBy(Function(l) Math.Min(l.Y1, l.Y2)).ToList()
        Dim scaleFactor = TryReadViewScaleFactor(viewInfo.View)

        Dim leftRef As DrawingViewLineInfo = If(verticals.Count > 0, verticals.First(), Nothing)
        Dim bottomRef As DrawingViewLineInfo = If(horizontals.Count > 0, horizontals.First(), Nothing)
        Dim firstCircle = viewInfo.Circles.OrderBy(Function(c) c.CenterX).ThenBy(Function(c) c.CenterY).First()

        If leftRef IsNot Nothing Then
            Dim expectedSheet = Math.Abs(firstCircle.CenterX - leftRef.MidX)
            If TryCreateAuxLength(sheet, dims, firstCircle.CenterX, firstCircle.CenterY, leftRef.MidX, firstCircle.CenterY, "center_to_left", viewInfo, expectedSheet, scaleFactor, trials) Then
                result.HoleAuxCreated += 1
            End If
        End If

        If bottomRef IsNot Nothing Then
            Dim expectedSheet = Math.Abs(firstCircle.CenterY - bottomRef.MidY)
            If TryCreateAuxLength(sheet, dims, firstCircle.CenterX, firstCircle.CenterY, firstCircle.CenterX, bottomRef.MidY, "center_to_bottom", viewInfo, expectedSheet, scaleFactor, trials) Then
                result.HoleAuxCreated += 1
            End If
        End If

        Dim yTol = Math.Max(viewInfo.Height * 0.03R, 0.001R)
        Dim xTol = Math.Max(viewInfo.Width * 0.03R, 0.001R)
        _logger.Log("[DIMV2REC][HOLES][PATTERN] view=" & viewInfo.ViewName & " yTol=" & yTol.ToString("0.######", CultureInfo.InvariantCulture) & " xTol=" & xTol.ToString("0.######", CultureInfo.InvariantCulture))

        Dim horizontalPairs = BuildPairsByGrouping(viewInfo.Circles.OrderBy(Function(c) c.CenterY).ThenBy(Function(c) c.CenterX).ToList(),
                                                   Function(c) c.CenterY,
                                                   Function(c) c.CenterX,
                                                   yTol)
        For Each pair In horizontalPairs.Take(2)
            Dim expectedSheet = Math.Abs(pair.Item2.CenterX - pair.Item1.CenterX)
            If TryCreateAuxLength(sheet, dims, pair.Item1.CenterX, pair.Item1.CenterY, pair.Item2.CenterX, pair.Item2.CenterY, "center_spacing_h", viewInfo, expectedSheet, scaleFactor, trials) Then
                result.HoleAuxCreated += 1
            End If
        Next

        Dim verticalPairs = BuildPairsByGrouping(viewInfo.Circles.OrderBy(Function(c) c.CenterX).ThenBy(Function(c) c.CenterY).ToList(),
                                                 Function(c) c.CenterX,
                                                 Function(c) c.CenterY,
                                                 xTol)
        For Each pair In verticalPairs.Take(2)
            Dim expectedSheet = Math.Abs(pair.Item2.CenterY - pair.Item1.CenterY)
            If TryCreateAuxLength(sheet, dims, pair.Item1.CenterX, pair.Item1.CenterY, pair.Item2.CenterX, pair.Item2.CenterY, "center_spacing_v", viewInfo, expectedSheet, scaleFactor, trials) Then
                result.HoleAuxCreated += 1
            End If
        Next
    End Sub

    Private Function BuildPairsByGrouping(circles As IList(Of DrawingViewCircleInfo),
                                          primarySelector As Func(Of DrawingViewCircleInfo, Double),
                                          secondarySelector As Func(Of DrawingViewCircleInfo, Double),
                                          tolerance As Double) As List(Of Tuple(Of DrawingViewCircleInfo, DrawingViewCircleInfo))
        Dim pairs As New List(Of Tuple(Of DrawingViewCircleInfo, DrawingViewCircleInfo))()
        If circles Is Nothing OrElse circles.Count < 2 Then Return pairs

        Dim usedKeys As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For i As Integer = 0 To circles.Count - 1
            Dim baseCircle = circles(i)
            Dim sameBand = circles.Where(Function(c) Math.Abs(primarySelector(c) - primarySelector(baseCircle)) <= tolerance).
                OrderBy(secondarySelector).ToList()
            If sameBand.Count < 2 Then Continue For
            For j As Integer = 0 To sameBand.Count - 2
                Dim c1 = sameBand(j)
                Dim c2 = sameBand(j + 1)
                Dim key = c1.Index.ToString(CultureInfo.InvariantCulture) & "|" & c2.Index.ToString(CultureInfo.InvariantCulture)
                If usedKeys.Add(key) Then
                    pairs.Add(Tuple.Create(c1, c2))
                End If
            Next
        Next

        Return pairs
    End Function

    Private Function TryCreateAdbo(dims As Object,
                                   object1 As Object,
                                   object2 As Object,
                                   point1 As ADBOReferencePointInfo,
                                   point2 As ADBOReferencePointInfo,
                                   label As String,
                                   viewName As String,
                                   featureName As String,
                                   expectedSheet As Double,
                                   expectedModel As Double,
                                   scaleFactor As Double,
                                   trials As IList(Of AutoDimV2RecoveredTrial)) As Boolean
        Try
            Dim dimObj As Object = CallByName(dims, "AddDistanceBetweenObjects", CallType.Method,
                                              object1, point1.XSheet, point1.YSheet, 0.0R, False,
                                              object2, point2.XSheet, point2.YSheet, 0.0R, False)
            If dimObj Is Nothing Then Return False

            TrySetConstraintFalseLocal(dimObj)
            trials.Add(New AutoDimV2RecoveredTrial With {
                .Label = label,
                .RouteName = "V2Recovered",
                .ViewName = viewName,
                .FeatureName = featureName,
                .DimensionObject = dimObj,
                .MethodUsed = "AddDistanceBetweenObjects",
                .ExpectedSheet = expectedSheet,
                .ExpectedModel = expectedModel,
                .ScaleFactor = scaleFactor,
                .IsAuxLine = False
            })
            Return True
        Catch ex As Exception
            _logger.Warn("[DIMV2REC][VALIDATE][REJECT] label=" & label & " reason=com_error msg=" & ex.Message)
            Return False
        End Try
    End Function

    Private Function TryCreateAuxLength(sheet As Object,
                                        dims As Object,
                                        x1 As Double,
                                        y1 As Double,
                                        x2 As Double,
                                        y2 As Double,
                                        kindTag As String,
                                        viewInfo As DrawingViewGeometryInfo,
                                        expectedSheet As Double,
                                        scaleFactor As Double,
                                        trials As IList(Of AutoDimV2RecoveredTrial)) As Boolean
        Dim aux As Object = Nothing
        Try
            Dim lines2d As Object = CallByName(sheet, "Lines2d", CallType.Get)
            If lines2d Is Nothing Then Return False

            aux = CallByName(lines2d, "AddBy2Points", CallType.Method, x1, y1, x2, y2)
            If aux Is Nothing Then Return False

            _logger.Log("[DIMV2REC][AUX][CREATE] kind=" & kindTag & " view=" & viewInfo.ViewName)
            Try
                CallByName(aux, "Visible", CallType.Let, False)
            Catch
            End Try

            Dim refObj As Object = aux
            Try
                refObj = CallByName(aux, "Reference", CallType.Get)
            Catch
            End Try

            Dim dimObj As Object = CallByName(dims, "AddLength", CallType.Method, refObj)
            If dimObj Is Nothing Then Return False

            TrySetConstraintFalseLocal(dimObj)
            Try
                Dim td As Double = If(Math.Abs(y2 - y1) <= Math.Abs(x2 - x1), 0.012R, 0.01R)
                CallByName(dimObj, "TrackDistance", CallType.Let, td)
            Catch
            End Try

            _logger.Log("[DIMV2REC][AUX][ADD_LENGTH] kind=" & kindTag & " view=" & viewInfo.ViewName)
            trials.Add(New AutoDimV2RecoveredTrial With {
                .Label = "AUX_" & kindTag & "_" & viewInfo.ViewName,
                .RouteName = "V2RecoveredAuxLine",
                .ViewName = viewInfo.ViewName,
                .FeatureName = kindTag,
                .DimensionObject = dimObj,
                .MethodUsed = "AddLength(aux_line)",
                .ExpectedSheet = expectedSheet,
                .ExpectedModel = ExpectedModelFromSheet(expectedSheet, scaleFactor),
                .ScaleFactor = scaleFactor,
                .IsAuxLine = True,
                .AuxObject = aux
            })
            Return True
        Catch ex As Exception
            _logger.Warn("[DIMV2REC][VALIDATE][REJECT] label=" & kindTag & " reason=com_error msg=" & ex.Message)
            Return False
        End Try
    End Function

    Private Sub ValidateTrials(trials As IEnumerable(Of AutoDimV2RecoveredTrial),
                               result As AutoDimV2RecoveredResult)
        For Each trial In trials
            Dim d As Object = trial.DimensionObject
            If d Is Nothing Then Continue For
            result.Created += 1

            Dim snapshot = DimensionValidationHelper.CaptureV2Style(d, _logger, trial.Label, 0R, 0R, 0R, 0R)
            Dim statusValue As Integer = snapshot.StatusValue
            Dim statusName As String = snapshot.StatusName
            _logger.Log("[DIMV2REC][VALIDATE][STATUS] label=" & trial.Label & " value=" & statusValue.ToString(CultureInfo.InvariantCulture) & " name=" & statusName)

            Dim displayDataOk As Boolean = snapshot.DisplayDataOk
            _logger.Log("[DIMV2REC][VALIDATE][DISPLAY] label=" & trial.Label & " ok=" & displayDataOk.ToString() & " lines=" & snapshot.LineCount.ToString(CultureInfo.InvariantCulture) & " arcs=" & snapshot.ArcCount.ToString(CultureInfo.InvariantCulture) & " text=" & snapshot.TextCount.ToString(CultureInfo.InvariantCulture))
            Dim keyPointCount As Integer = snapshot.KeyPointCount
            Dim keyPointsNonZero As Boolean = snapshot.KeyPointsNonZero
            _logger.Log("[DIMV2REC][VALIDATE][KEYPOINTS] label=" & trial.Label & " keyPointCount=" & keyPointCount.ToString(CultureInfo.InvariantCulture) & " keyPointsNonZero=" & keyPointsNonZero.ToString())

            Dim valueRaw As Double = ReadDimensionValueRaw(d)
            Dim expectedComparedValue As Double = If(trial.IsAuxLine, trial.ExpectedSheet, trial.ExpectedModel)
            Dim tolerance As Double = If(trial.IsAuxLine, SheetTolerance, ModelTolerance)
            Dim delta As Double = If(Double.IsNaN(valueRaw) OrElse Double.IsNaN(expectedComparedValue), Double.NaN, Math.Abs(valueRaw - expectedComparedValue))
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMV2REC][VALIDATE][VALUE] label={0} valueRaw={1:0.######} expected={2:0.######} delta={3:0.######} tol={4:0.######}",
                                      trial.Label, valueRaw, expectedComparedValue, delta, tolerance))

            Dim rangeValid As Boolean = Not Double.IsNaN(snapshot.MinX) AndAlso Not Double.IsNaN(snapshot.MaxX)
            Dim dimWidth As Double = If(rangeValid, Math.Abs(snapshot.MaxX - snapshot.MinX), Double.NaN)
            Dim dimHeight As Double = If(rangeValid, Math.Abs(snapshot.MaxY - snapshot.MinY), Double.NaN)
            _logger.Log("[DIMV2REC][VALIDATE][RANGE] label=" & trial.Label & " width=" & dimWidth.ToString("0.######", CultureInfo.InvariantCulture) & " height=" & dimHeight.ToString("0.######", CultureInfo.InvariantCulture))

            Dim tooLarge As Boolean = rangeValid AndAlso (dimWidth > 0.5R OrElse dimHeight > 0.35R)
            If tooLarge Then
                _logger.Log("[DIMV2REC][VALIDATE][TOO_LARGE] label=" & trial.Label)
            End If

            Dim invadesTitleBlock As Boolean = rangeValid AndAlso snapshot.MaxX > 0.22R AndAlso snapshot.MinY < 0.07R
            If invadesTitleBlock Then
                _logger.Log("[DIMV2REC][VALIDATE][INVADES_TITLEBLOCK] label=" & trial.Label)
            End If

            If Not displayDataOk Then
                result.RejectedNoDisplayData += 1
                _logger.Log("[DIMV2REC][VALIDATE][REJECT] label=" & trial.Label & " reason=no_display_data")
                CleanupRejectedTrial(trial)
                Continue For
            End If

            If Not String.Equals(statusName, "seDimStatusDriven", StringComparison.OrdinalIgnoreCase) Then
                result.RejectedInvalidGeometry += 1
                _logger.Log("[DIMV2REC][VALIDATE][REJECT] label=" & trial.Label & " reason=status_" & statusName)
                CleanupRejectedTrial(trial)
                Continue For
            End If

            If tooLarge OrElse invadesTitleBlock Then
                result.RejectedInvalidGeometry += 1
                _logger.Log("[DIMV2REC][VALIDATE][REJECT] label=" & trial.Label & " reason=invalid_range_or_zone")
                CleanupRejectedTrial(trial)
                Continue For
            End If

            If Double.IsNaN(delta) OrElse delta > tolerance Then
                result.RejectedWrongValue += 1
                _logger.Log("[DIMV2REC][VALIDATE][REJECT] label=" & trial.Label & " reason=wrong_value")
                CleanupRejectedTrial(trial)
                Continue For
            End If

            If keyPointCount < 5 OrElse Not keyPointsNonZero Then
                If Not trial.IsAuxLine Then
                    _logger.Log("[DIMV2REC][VALIDATE][KEEP] label=" & trial.Label & " class=MaterializedValueOK_KeypointsUnknown")
                    result.Kept += 1
                    result.DrivenButRelatedCountZero += 1
                    Continue For
                End If

                result.RejectedNoKeyPoints += 1
                _logger.Log("[DIMV2REC][VALIDATE][REJECT] label=" & trial.Label & " reason=no_keypoints")
                CleanupRejectedTrial(trial)
                Continue For
            End If

            result.Kept += 1
            If trial.IsAuxLine Then
                result.AuxDrivenDimension += 1
                _logger.Log("[DIMV2REC][AUX][KEEP] kind=" & trial.FeatureName & " view=" & trial.ViewName)
            Else
                result.DrivenButRelatedCountZero += 1
            End If
            _logger.Log("[DIMV2REC][VALIDATE][KEEP] label=" & trial.Label & " class=" & If(trial.IsAuxLine, "AuxDrivenDimension", "DrivenButRelatedCountZero"))
        Next
    End Sub

    Private Function ReadDimensionValueRaw(dimensionObj As Object) As Double
        If dimensionObj Is Nothing Then Return Double.NaN
        Try
            Dim raw = CallByName(dimensionObj, "Value", CallType.Get)
            Return Convert.ToDouble(raw, CultureInfo.InvariantCulture)
        Catch
            Try
                Dim raw = CallByName(dimensionObj, "DisplayValue", CallType.Get)
                Return Convert.ToDouble(raw, CultureInfo.InvariantCulture)
            Catch
                Return Double.NaN
            End Try
        End Try
    End Function

    Private Function TryReadStatusOfDimension(dimensionObj As Object, ByRef statusValue As Integer) As String
        Try
            statusValue = Convert.ToInt32(CallByName(dimensionObj, "StatusOfDimension", CallType.Get), CultureInfo.InvariantCulture)
            Select Case statusValue
                Case 1 : Return "seDimStatusDetached"
                Case 2 : Return "seDimStatusError"
                Case 3 : Return "seDimStatusDriving"
                Case 4 : Return "seDimStatusDriven"
                Case 5 : Return "seOneEndDetached"
                Case 6 : Return "seNonDrivablePMI"
                Case Else : Return "Unknown(" & statusValue.ToString(CultureInfo.InvariantCulture) & ")"
            End Select
        Catch ex As Exception
            statusValue = Integer.MinValue
            Return "ERR:" & ex.Message
        End Try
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

    Private Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Function CallByNameItemSafe(collection As Object, index As Integer) As Object
        If collection Is Nothing Then Return Nothing
        Try
            Return CallByName(collection, "Item", CallType.Method, index)
        Catch
            Return Nothing
        End Try
    End Function

    Private Function TryReadViewScaleFactor(view As Object) As Double
        If view Is Nothing Then Return 1.0R
        Try
            Return Convert.ToDouble(CallByName(view, "ScaleFactor", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 1.0R
        End Try
    End Function

    Private Function ComputeOffset(viewInfo As DrawingViewGeometryInfo) As Double
        If viewInfo Is Nothing Then Return 0.012R
        Return Math.Max(0.012R, Math.Max(viewInfo.Width, viewInfo.Height) * 0.08R)
    End Function

    Private Function ExpectedModelFromSheet(expectedSheet As Double, scaleFactor As Double) As Double
        If scaleFactor <= 0.0000001R Then Return expectedSheet
        Return expectedSheet / scaleFactor
    End Function

    Private Sub CleanupRejectedTrial(trial As AutoDimV2RecoveredTrial)
        If trial Is Nothing Then Return
        Try
            If trial.DimensionObject IsNot Nothing Then
                _logger.Log("[DIMV2REC][CLEANUP][DIM_DELETE] label=" & trial.Label)
                DimensionPlacementService.TryDeleteDimension(trial.DimensionObject)
            End If
            If trial.AuxObject IsNot Nothing Then
                _logger.Log("[DIMV2REC][CLEANUP][AUX_DELETE] label=" & trial.Label)
                CallByName(trial.AuxObject, "Delete", CallType.Method)
            End If
            _logger.Log("[DIMV2REC][CLEANUP][OK] label=" & trial.Label)
        Catch ex As Exception
            _logger.Warn("[DIMV2REC][CLEANUP][FAIL] label=" & trial.Label & " msg=" & ex.Message)
        End Try
    End Sub

    Private Sub TrySetConstraintFalseLocal(dimensionObj As Object)
        If dimensionObj Is Nothing Then Return
        Try
            CallByName(dimensionObj, "Constraint", CallType.Let, False)
        Catch
        End Try
    End Sub
End Class
