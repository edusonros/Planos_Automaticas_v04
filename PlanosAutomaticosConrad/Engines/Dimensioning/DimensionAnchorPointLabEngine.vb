Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text.RegularExpressions
Imports Microsoft.VisualBasic

Public Class DimensionAnchorPointLabResult
    Public Property DftPath As String
    Public Property SdkMethodsFound As Integer
    Public Property SdkMethodsMissing As Integer
    Public Property ViewsVisited As Integer
    Public Property ViewsWithGeometry As Integer
    Public Property ViewsUsable As Integer
    Public Property FramesValid As Integer
    Public Property FramesInvalid As Integer
    Public Property LinesFound As Integer
    Public Property CirclesFound As Integer
    Public Property ArcsFound As Integer
    Public Property UsableLines As Integer
    Public Property UsableCircles As Integer
    Public Property UsableArcs As Integer
    Public Property AnchorPointsRaw As Integer
    Public Property AnchorPointsUsable As Integer
    Public Property AnchorPointsGenerated As Integer
    Public Property TrialAttempts As Integer
    Public Property TrialCreated As Integer
    Public Property TrialDisplayDataOk As Integer
    Public Property TrialRelatedCountPositive As Integer
    Public Property TrialConnectionVerified As Integer
    Public Property TrialConnected As Integer
    Public Property TrialDrivenButRelatedCountZero As Integer
    Public Property TrialFloatingVisible As Integer
    Public Property TrialDeleted As Integer
    Public Property Success As Boolean
    Public Property Messages As New List(Of String)()
    Public Property Warnings As New List(Of String)()
    Public Property Errors As New List(Of String)()
End Class

Friend Class DimensionAnchorPointLabSdkSpec
    Public Property MethodName As String
    Public Property FileName As String
    Public Property Notes As String
End Class

Friend Class DimensionAnchorPointLabCreatedDimension
    Public Property Label As String
    Public Property RouteName As String
    Public Property FeatureName As String
    Public Property ViewName As String
    Public Property DimensionObject As Object
    Public Property MethodUsed As String
    Public Property PreferKeyPoints As Boolean
    Public Property Object1Type As String
    Public Property Object2Type As String
    Public Property Point1Kind As String
    Public Property Point2Kind As String
    Public Property Point1X As Double
    Public Property Point1Y As Double
    Public Property Point2X As Double
    Public Property Point2Y As Double
    Public Property Kp1 As Boolean
    Public Property Kp2 As Boolean
    Public Property Tangent1 As Boolean
    Public Property Tangent2 As Boolean
    Public Property ExpectedSheet As Double = Double.NaN
    Public Property ExpectedModel As Double = Double.NaN
    Public Property ViewScaleFactor As Double = Double.NaN
End Class

Public Class DimensionAnchorPointLabEngine
    Private Const SdkRoot As String = "C:\CONRAD\motor-de-colocacion-de-vistas-solidedge\docs\SDK_HTML"
    Private Const ProbeOffsetM As Double = 0.012R
    Private Const MaxViewsToProbe As Integer = 1
    Private Const MaxLinesToProbe As Integer = 10
    Private Const AllZeroEntityThreshold As Integer = 5

    Private ReadOnly _logger As AppLogger

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function RunLab(dftPath As String, Optional openSolidEdgeVisible As Boolean = True) As DimensionAnchorPointLabResult
        Dim result As New DimensionAnchorPointLabResult With {.DftPath = dftPath}

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            result.Errors.Add("DFT no encontrado: " & dftPath)
            _logger.Error("[ANCHOR-LAB][FAIL] dft_not_found=" & dftPath)
            Return result
        End If

        _logger.Log("[ANCHOR-LAB][START] " & dftPath)

        RunSdkAudit(result)

        Dim session As New SolidEdgeSession(_logger)
        Dim draftDoc As Object = Nothing
        Dim openedHere As Boolean = False
        Dim createdDimensions As New List(Of DimensionAnchorPointLabCreatedDimension)()

        Try
            If Not session.Connect(openSolidEdgeVisible) Then
                result.Errors.AddRange(_logger.Errors)
                Return result
            End If

            Dim app As Object = session.ApplicationObject
            draftDoc = OpenDraftDocument(app, dftPath)
            openedHere = draftDoc IsNot Nothing
            If draftDoc Is Nothing Then Throw New InvalidOperationException("No se pudo abrir el DFT para el laboratorio de puntos.")

            Dim sheet As Object = CallByName(draftDoc, "ActiveSheet", CallType.Get)
            If sheet Is Nothing Then Throw New InvalidOperationException("No se pudo obtener ActiveSheet.")

            Dim dims As Object = CallByName(sheet, "Dimensions", CallType.Get)
            If dims Is Nothing Then Throw New InvalidOperationException("No se pudo obtener Sheet.Dimensions.")

            _logger.Log("[LAB][PHASE] EXISTING_DIMENSIONS")
            AuditExistingDimensions(dims)

            _logger.Log("[LAB][PHASE] DV_GEOMETRY_AUDIT")

            For Each view As Object In EnumerateDrawingViews(sheet)
                If view Is Nothing Then Continue For

                Dim viewName As String = SafeString(CallByNameSafe(view, "Name"))
                If IsIsometricView(view, viewName) Then
                    _logger.Log("[LAB][VIEW][SKIP] name=" & viewName & " reason=isometric")
                    Continue For
                End If

                result.ViewsVisited += 1
                _logger.Log("[ADBO][VIEW] name=" & viewName)

                Dim rangeMinX As Double = 0R, rangeMinY As Double = 0R, rangeMaxX As Double = 0R, rangeMaxY As Double = 0R
                If Not DrawingViewGeometryExtractor.TryReadViewRangeForLab(view, _logger, rangeMinX, rangeMinY, rangeMaxX, rangeMaxY) Then
                    result.FramesInvalid += 1
                    _logger.Warn("[LAB][VIEW][INVALID] name=" & viewName & " reason=no_valid_range")
                    Continue For
                End If

                Dim viewInfo As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(view, _logger)
                If viewInfo Is Nothing Then
                    result.FramesInvalid += 1
                    _logger.Warn("[LAB][VIEW][INVALID] name=" & viewName & " reason=no_valid_geometry_frame")
                    Continue For
                End If

                result.ViewsWithGeometry += 1
                result.ViewsUsable += 1
                result.FramesValid += 1
                result.LinesFound += viewInfo.Lines.Count
                result.CirclesFound += viewInfo.Circles.Count
                result.ArcsFound += viewInfo.Arcs.Count
                result.UsableLines += viewInfo.Lines.Count
                result.UsableCircles += viewInfo.Circles.Count
                result.UsableArcs += viewInfo.Arcs.Count

                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[LAB][VIEW][BBOX] name={0} minX={1:0.######} minY={2:0.######} maxX={3:0.######} maxY={4:0.######}",
                                          viewName,
                                          viewInfo.MinX,
                                          viewInfo.MinY,
                                          viewInfo.MaxX,
                                          viewInfo.MaxY))

                If Not HasAnchorPointDiversity(viewInfo, result) Then
                    result.FramesInvalid += 1
                    result.FramesValid = Math.Max(0, result.FramesValid - 1)
                    result.ViewsUsable = Math.Max(0, result.ViewsUsable - 1)
                    Continue For
                End If

                _logger.Log("[LAB][PHASE] ANCHOR_POINTS")
                AuditAnchorPoints(viewInfo, result)

                _logger.Log("[LAB][PHASE] ADBO_TRIALS")
                RunAdboTrials(dims, viewInfo, result, createdDimensions)

                _logger.Log("[LAB][PHASE] V2_RECOVERY_COMPARE")
                RunV2RecoveryCompare(sheet, dims, viewInfo, result, createdDimensions)

                _logger.Log("[LAB][PHASE] NATIVE_2D_TRIALS")
                RunNative2DTrials(sheet, dims, viewInfo, result, createdDimensions)

                If result.ViewsUsable >= MaxViewsToProbe Then Exit For
            Next

            _logger.Log("[LAB][PHASE] DIM_VALIDATION")
            ValidateCreatedDimensions(createdDimensions, result)

            result.Success = result.TrialCreated > 0
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                          "[ADBO][SUMMARY] sdkFound={0} sdkMissing={1} views={2} viewsWithGeometry={3} usableViews={4} framesValid={5} framesInvalid={6} extractedLines={7} extractedCircles={8} extractedArcs={9} usableLines={10} usableCircles={11} usableArcs={12} anchorRaw={13} anchorUsable={14} attempts={15} created={16} displayDataOk={17} relatedCountPositive={18} connectionVerified={19} connected={20} drivenButRelatedCountZero={21} floating={22} deleted={23} success={24}",
                                      result.SdkMethodsFound,
                                      result.SdkMethodsMissing,
                                      result.ViewsVisited,
                                      result.ViewsWithGeometry,
                                      result.ViewsUsable,
                                      result.FramesValid,
                                      result.FramesInvalid,
                                      result.LinesFound,
                                      result.CirclesFound,
                                      result.ArcsFound,
                                      result.UsableLines,
                                      result.UsableCircles,
                                      result.UsableArcs,
                                      result.AnchorPointsRaw,
                                      result.AnchorPointsUsable,
                                      result.TrialAttempts,
                                      result.TrialCreated,
                                      result.TrialDisplayDataOk,
                          result.TrialRelatedCountPositive,
                          result.TrialConnectionVerified,
                          result.TrialConnected,
                          result.TrialDrivenButRelatedCountZero,
                          result.TrialFloatingVisible,
                          result.TrialDeleted,
                          result.Success.ToString()))
        Catch ex As Exception
            _logger.Error("[ANCHOR-LAB][FAIL] " & ex.Message)
            result.Errors.Add(ex.Message)
        Finally
            For Each trial In createdDimensions
                DimensionPlacementService.TryDeleteDimension(trial.DimensionObject)
            Next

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

    Private Sub RunSdkAudit(result As DimensionAnchorPointLabResult)
        _logger.Log("[LAB][PHASE] SDK_AUDIT")

        For Each spec In BuildSdkAuditSpecs()
            AuditSdkMethod(spec, result)
        Next
    End Sub

    Private Function BuildSdkAuditSpecs() As IEnumerable(Of DimensionAnchorPointLabSdkSpec)
        Return New List(Of DimensionAnchorPointLabSdkSpec) From {
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimensions.AddDistanceBetweenObjects", .FileName = "SolidEdgeFrameworkSupport~Dimensions~AddDistanceBetweenObjects.html", .Notes = "Usa objetos + puntos de proximidad en hoja + flags keyPoint."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimensions.AddDistanceBetweenObjectsEX", .FileName = "SolidEdgeFrameworkSupport~Dimensions~AddDistanceBetweenObjectsEX.html", .Notes = "Variante ADBO con flags tangency."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DrawingView.ViewToSheet", .FileName = "SolidEdgeDraft~DrawingView~ViewToSheet.html", .Notes = "Convierte coordenadas de vista a hoja con dos entradas ByVal y dos salidas ByRef."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DrawingView.Range", .FileName = "SolidEdgeDraft~DrawingView~Range.html", .Notes = "Devuelve bbox de la vista por cuatro Double ByRef."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVLine2d.GetStartPoint", .FileName = "SolidEdgeDraft~DVLine2d~GetStartPoint.html", .Notes = "Sub COM con dos salidas ByRef."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVLine2d.GetEndPoint", .FileName = "SolidEdgeDraft~DVLine2d~GetEndPoint.html", .Notes = "Sub COM con dos salidas ByRef."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVCircle2d.GetCenterPoint", .FileName = "SolidEdgeDraft~DVCircle2d~GetCenterPoint.html", .Notes = "Sub COM con centro en coordenadas de vista."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVArc2d.GetCenterPoint", .FileName = "SolidEdgeDraft~DVArc2d~GetCenterPoint.html", .Notes = "Sub COM con centro en coordenadas de vista."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVLine2d.GetKeyPoint", .FileName = "SolidEdgeDraft~DVLine2d~GetKeyPoint.html", .Notes = "Permite explorar keypoints reales de la entidad DV."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVCircle2d.GetKeyPoint", .FileName = "SolidEdgeDraft~DVCircle2d~GetKeyPoint.html", .Notes = "Keypoints reales del circulo DV."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVArc2d.GetKeyPoint", .FileName = "SolidEdgeDraft~DVArc2d~GetKeyPoint.html", .Notes = "Keypoints reales del arco DV."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVLine2d.KeyPointCount", .FileName = "SolidEdgeDraft~DVLine2d~KeyPointCount.html", .Notes = "Numero de keypoints disponibles."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVCircle2d.KeyPointCount", .FileName = "SolidEdgeDraft~DVCircle2d~KeyPointCount.html", .Notes = "Numero de keypoints disponibles."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "DVArc2d.KeyPointCount", .FileName = "SolidEdgeDraft~DVArc2d~KeyPointCount.html", .Notes = "Numero de keypoints disponibles."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimension.GetRelatedCount", .FileName = "SolidEdgeFrameworkSupport~Dimension~GetRelatedCount.html", .Notes = "Firma ByRef Count As Long."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimension.GetRelated", .FileName = "SolidEdgeFrameworkSupport~Dimension~GetRelated.html", .Notes = "Devuelve objeto relacionado, coordenadas y flag keyPoint."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimension.StatusOfDimension", .FileName = "SolidEdgeFrameworkSupport~Dimension~StatusOfDimension.html", .Notes = "Propiedad readonly con DimStatusConstants."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimension.GetDisplayData", .FileName = "SolidEdgeFrameworkSupport~Dimension~GetDisplayData.html", .Notes = "Devuelve DisplayData para validar lineas/arcos/textos visibles."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimension.GetKeyPoint", .FileName = "SolidEdgeFrameworkSupport~Dimension~GetKeyPoint.html", .Notes = "Lee keypoints propios de la cota."},
            New DimensionAnchorPointLabSdkSpec With {.MethodName = "Dimension.SetKeyPoint", .FileName = "SolidEdgeFrameworkSupport~Dimension~SetKeyPoint.html", .Notes = "Reubica un keypoint/handle de la cota."}
        }
    End Function

    Private Sub AuditSdkMethod(spec As DimensionAnchorPointLabSdkSpec, result As DimensionAnchorPointLabResult)
        Dim sdkPath As String = IO.Path.Combine(SdkRoot, spec.FileName)
        If Not File.Exists(sdkPath) Then
            _logger.Warn("[SDK][MISSING] method=" & spec.MethodName)
            result.SdkMethodsMissing += 1
            Return
        End If

        result.SdkMethodsFound += 1
        Dim html As String = String.Empty
        Try
            html = File.ReadAllText(sdkPath)
        Catch ex As Exception
            _logger.Warn("[SDK][MISSING] method=" & spec.MethodName & " error=" & ex.Message)
            result.SdkMethodsMissing += 1
            Return
        End Try

        Dim signature As String = ExtractSyntaxSignature(html)
        Dim description As String = ExtractFirstByRegex(html, "<div class=""i-description-content"">(?<v>.*?)</div>")
        Dim paramsSummary As String = ExtractParametersSummary(html)

        _logger.Log("[SDK][FOUND] method=" & spec.MethodName)
        _logger.Log("[SDK][SOURCE] file=" & sdkPath)
        _logger.Log("[SDK][SIGNATURE_RAW] " & NormalizeHtmlText(signature))
        _logger.Log("[SDK][PARAMS] " & NormalizeHtmlText(paramsSummary))
        _logger.Log("[SDK][NOTES] " & NormalizeHtmlText(If(String.IsNullOrWhiteSpace(description), spec.Notes, description & " | " & spec.Notes)))
    End Sub

    Private Sub AuditAnchorPoints(viewInfo As DrawingViewGeometryInfo, result As DimensionAnchorPointLabResult)
        For Each line In viewInfo.Lines.Take(MaxLinesToProbe)
            ADBOReferencePointKit.LogPointKit(_logger, viewInfo.ViewName, "LINE", line.Index.ToString(CultureInfo.InvariantCulture), line.ReferencePoints)
            result.AnchorPointsGenerated += line.ReferencePoints.Count
            AuditDrawingViewKeyPoints("DVLINE", line.Obj, viewInfo.ViewName, line.Index.ToString(CultureInfo.InvariantCulture))
        Next

        For Each circle In viewInfo.Circles.Take(4)
            ADBOReferencePointKit.LogPointKit(_logger, viewInfo.ViewName, "CIRCLE", circle.Index.ToString(CultureInfo.InvariantCulture), circle.ReferencePoints)
            result.AnchorPointsGenerated += circle.ReferencePoints.Count
            AuditDrawingViewKeyPoints("DVCIRCLE", circle.Obj, viewInfo.ViewName, circle.Index.ToString(CultureInfo.InvariantCulture))
        Next

        For Each arc In viewInfo.Arcs.Take(4)
            ADBOReferencePointKit.LogPointKit(_logger, viewInfo.ViewName, "ARC", arc.Index.ToString(CultureInfo.InvariantCulture), arc.ReferencePoints)
            result.AnchorPointsGenerated += arc.ReferencePoints.Count
            AuditDrawingViewKeyPoints("DVARC", arc.Obj, viewInfo.ViewName, arc.Index.ToString(CultureInfo.InvariantCulture))
        Next
    End Sub

    Private Function HasAnchorPointDiversity(viewInfo As DrawingViewGeometryInfo, result As DimensionAnchorPointLabResult) As Boolean
        If viewInfo Is Nothing Then Return False

        Dim allPoints As New List(Of ADBOReferencePointInfo)()
        allPoints.AddRange(viewInfo.Lines.SelectMany(Function(l) l.ReferencePoints))
        allPoints.AddRange(viewInfo.Circles.SelectMany(Function(c) c.ReferencePoints))
        allPoints.AddRange(viewInfo.Arcs.SelectMany(Function(a) a.ReferencePoints))

        result.AnchorPointsRaw += allPoints.Count

        Dim usablePoints = allPoints.
            Where(Function(p) p IsNot Nothing AndAlso
                              Not Double.IsNaN(p.XSheet) AndAlso Not Double.IsNaN(p.YSheet) AndAlso
                              Not Double.IsInfinity(p.XSheet) AndAlso Not Double.IsInfinity(p.YSheet)).
            ToList()

        result.AnchorPointsUsable += usablePoints.Count

        If usablePoints.Count = 0 Then
            _logger.Warn("[GEOM][COORDS][ALL_ZERO][FAIL] view=" & viewInfo.ViewName & " reason=no_usable_points")
            Return False
        End If

        Dim distinctPairs = usablePoints.
            Select(Function(p) String.Format(CultureInfo.InvariantCulture, "{0:0.######}|{1:0.######}", p.XSheet, p.YSheet)).
            Distinct().
            ToList()

        Dim allZero As Boolean = usablePoints.All(Function(p) Math.Abs(p.XSheet) <= 0.0000001R AndAlso Math.Abs(p.YSheet) <= 0.0000001R)
        If usablePoints.Count >= AllZeroEntityThreshold AndAlso (allZero OrElse distinctPairs.Count <= 1) Then
            _logger.Warn("[GEOM][COORDS][ALL_ZERO][FAIL] view=" & viewInfo.ViewName &
                         " usablePoints=" & usablePoints.Count.ToString(CultureInfo.InvariantCulture) &
                         " distinct=" & distinctPairs.Count.ToString(CultureInfo.InvariantCulture))
            Return False
        End If

        _logger.Log("[GEOM][POINTS][DIVERSITY_OK] view=" & viewInfo.ViewName &
                    " usablePoints=" & usablePoints.Count.ToString(CultureInfo.InvariantCulture) &
                    " distinct=" & distinctPairs.Count.ToString(CultureInfo.InvariantCulture))
        Return True
    End Function

    Private Sub AuditDrawingViewKeyPoints(entityType As String, entityObj As Object, viewName As String, entityId As String)
        _logger.Log("[KP][" & entityType & "][TRY] view=" & viewName & " entity=" & entityId)

        Dim keyPointCount As Integer = TryReadLongProperty(entityObj, "KeyPointCount")
        _logger.Log("[KP][" & entityType & "][COUNT] view=" & viewName & " entity=" & entityId & " count=" & keyPointCount.ToString(CultureInfo.InvariantCulture))
        If keyPointCount <= 0 Then Return

        Dim maxIndex As Integer = Math.Min(keyPointCount - 1, 2)
        For i As Integer = 0 To maxIndex
            Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
            Dim kpType As Object = Nothing
            Dim handleType As Integer = 0

            Try
                CallByName(entityObj, "GetKeyPoint", CallType.Method, i, x, y, z, kpType, handleType)
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[KP][{0}][{1}] view={2} entity={3} x={4:0.######} y={5:0.######} z={6:0.######} kpType={7} handleType={8}",
                                          entityType,
                                          i,
                                          viewName,
                                          entityId,
                                          x,
                                          y,
                                          z,
                                          SafeString(kpType),
                                          handleType))
            Catch ex As Exception
                _logger.Warn("[KP][" & entityType & "][FAIL] view=" & viewName & " entity=" & entityId & " idx=" & i.ToString(CultureInfo.InvariantCulture) & " msg=" & ex.Message)
            End Try
        Next
    End Sub

    Private Sub RunAdboTrials(dims As Object,
                              viewInfo As DrawingViewGeometryInfo,
                              result As DimensionAnchorPointLabResult,
                              createdDimensions As IList(Of DimensionAnchorPointLabCreatedDimension))
        Dim verticals = viewInfo.Lines.
            Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).
            OrderBy(Function(l) Math.Min(l.X1, l.X2)).
            ToList()

        Dim horizontals = viewInfo.Lines.
            Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).
            OrderBy(Function(l) Math.Min(l.Y1, l.Y2)).
            ToList()

        If verticals.Count >= 2 Then
            Dim leftLine = verticals.First()
            Dim rightLine = verticals.Last()
            Dim leftTouch = ADBOReferencePointKit.ChooseTouchPointInfoForLine(leftLine)
            Dim rightTouch = ADBOReferencePointKit.ChooseTouchPointInfoForLine(rightLine)
            Dim anchorX = (leftTouch.XSheet + rightTouch.XSheet) * 0.5R
            Dim anchorY = viewInfo.MaxY + ComputeOffset(viewInfo)

            Dim expectedSheet = Math.Abs(rightTouch.XSheet - leftTouch.XSheet)
            Dim scaleFactor = TryReadViewScaleFactor(viewInfo.View)
            TryAdboTrial(dims, leftLine.Obj, rightLine.Obj, leftTouch, rightTouch, anchorX, anchorY, "H_TOTAL_A1_" & viewInfo.ViewName, "AddDistanceBetweenObjects", False, False, False, False, viewInfo.ViewName, "AnchorLab", "H_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, leftLine.Obj, rightLine.Obj, leftTouch, rightTouch, anchorX, anchorY, "H_TOTAL_A2_" & viewInfo.ViewName, "AddDistanceBetweenObjects", True, True, False, False, viewInfo.ViewName, "AnchorLab", "H_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, leftLine.Obj, rightLine.Obj, leftTouch, rightTouch, anchorX, anchorY, "H_TOTAL_EX1_" & viewInfo.ViewName, "AddDistanceBetweenObjectsEX", False, False, False, False, viewInfo.ViewName, "AnchorLab", "H_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, leftLine.Obj, rightLine.Obj, leftTouch, rightTouch, anchorX, anchorY, "H_TOTAL_EX2_" & viewInfo.ViewName, "AddDistanceBetweenObjectsEX", True, True, False, False, viewInfo.ViewName, "AnchorLab", "H_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
        Else
            _logger.Warn("[ADBO][DIM_REJECTED] label=H_TOTAL_" & viewInfo.ViewName & " reason=not_enough_verticals")
        End If

        If horizontals.Count >= 2 Then
            Dim bottomLine = horizontals.First()
            Dim topLine = horizontals.Last()
            Dim bottomTouch = ADBOReferencePointKit.ChooseTouchPointInfoForLine(bottomLine)
            Dim topTouch = ADBOReferencePointKit.ChooseTouchPointInfoForLine(topLine)
            Dim anchorX = viewInfo.MaxX + ComputeOffset(viewInfo)
            Dim anchorY = (bottomTouch.YSheet + topTouch.YSheet) * 0.5R

            Dim expectedSheet = Math.Abs(topTouch.YSheet - bottomTouch.YSheet)
            Dim scaleFactor = TryReadViewScaleFactor(viewInfo.View)
            TryAdboTrial(dims, bottomLine.Obj, topLine.Obj, bottomTouch, topTouch, anchorX, anchorY, "V_TOTAL_A1_" & viewInfo.ViewName, "AddDistanceBetweenObjects", False, False, False, False, viewInfo.ViewName, "AnchorLab", "V_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, bottomLine.Obj, topLine.Obj, bottomTouch, topTouch, anchorX, anchorY, "V_TOTAL_A2_" & viewInfo.ViewName, "AddDistanceBetweenObjects", True, True, False, False, viewInfo.ViewName, "AnchorLab", "V_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, bottomLine.Obj, topLine.Obj, bottomTouch, topTouch, anchorX, anchorY, "V_TOTAL_EX1_" & viewInfo.ViewName, "AddDistanceBetweenObjectsEX", False, False, False, False, viewInfo.ViewName, "AnchorLab", "V_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, bottomLine.Obj, topLine.Obj, bottomTouch, topTouch, anchorX, anchorY, "V_TOTAL_EX2_" & viewInfo.ViewName, "AddDistanceBetweenObjectsEX", True, True, False, False, viewInfo.ViewName, "AnchorLab", "V_TOTAL", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
        Else
            _logger.Warn("[ADBO][DIM_REJECTED] label=V_TOTAL_" & viewInfo.ViewName & " reason=not_enough_horizontals")
        End If

        If viewInfo.Circles.Count > 0 AndAlso verticals.Count > 0 Then
            Dim refLine = verticals.First()
            Dim lineTouch = ADBOReferencePointKit.ChooseTouchPointInfoForLine(refLine)
            For Each circle In viewInfo.Circles.Take(2)
                Dim circleTouch = ADBOReferencePointKit.ChooseTouchPointInfoForCircle(circle)
                Dim anchorX = (lineTouch.XSheet + circleTouch.XSheet) * 0.5R
                Dim anchorY = circle.CenterY - ComputeOffset(viewInfo)
                Dim labelBase = "HOLE_X_" & viewInfo.ViewName & "_" & circle.Index.ToString(CultureInfo.InvariantCulture)
                Dim expectedSheet = Math.Abs(circleTouch.XSheet - lineTouch.XSheet)
                Dim scaleFactor = TryReadViewScaleFactor(viewInfo.View)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_A1", "AddDistanceBetweenObjects", False, False, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_X", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_A2", "AddDistanceBetweenObjects", True, True, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_X", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_EX1", "AddDistanceBetweenObjectsEX", False, False, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_X", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_EX2", "AddDistanceBetweenObjectsEX", True, True, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_X", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_EX3", "AddDistanceBetweenObjectsEX", False, False, False, True, viewInfo.ViewName, "AnchorLab", "HOLE_X", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            Next
        End If

        If viewInfo.Circles.Count > 0 AndAlso horizontals.Count > 0 Then
            Dim refLine = horizontals.First()
            Dim lineTouch = ADBOReferencePointKit.ChooseTouchPointInfoForLine(refLine)
            For Each circle In viewInfo.Circles.Take(2)
                Dim circleTouch = ADBOReferencePointKit.ChooseTouchPointInfoForCircle(circle)
                Dim anchorX = circle.CenterX + ComputeOffset(viewInfo)
                Dim anchorY = (lineTouch.YSheet + circleTouch.YSheet) * 0.5R
                Dim labelBase = "HOLE_Y_" & viewInfo.ViewName & "_" & circle.Index.ToString(CultureInfo.InvariantCulture)
                Dim expectedSheet = Math.Abs(circleTouch.YSheet - lineTouch.YSheet)
                Dim scaleFactor = TryReadViewScaleFactor(viewInfo.View)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_A1", "AddDistanceBetweenObjects", False, False, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_Y", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_A2", "AddDistanceBetweenObjects", True, True, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_Y", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_EX1", "AddDistanceBetweenObjectsEX", False, False, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_Y", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_EX2", "AddDistanceBetweenObjectsEX", True, True, False, False, viewInfo.ViewName, "AnchorLab", "HOLE_Y", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
                TryAdboTrial(dims, refLine.Obj, circle.Obj, lineTouch, circleTouch, anchorX, anchorY, labelBase & "_EX3", "AddDistanceBetweenObjectsEX", False, False, True, False, viewInfo.ViewName, "AnchorLab", "HOLE_Y", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            Next
        End If

        If viewInfo.Circles.Count >= 2 Then
            Dim circle1 = viewInfo.Circles(0)
            Dim circle2 = viewInfo.Circles(1)
            Dim p1 = ADBOReferencePointKit.ChooseTouchPointInfoForCircle(circle1)
            Dim p2 = ADBOReferencePointKit.ChooseTouchPointInfoForCircle(circle2)
            Dim anchorX = (circle1.CenterX + circle2.CenterX) * 0.5R
            Dim anchorY = Math.Min(circle1.CenterY, circle2.CenterY) - ComputeOffset(viewInfo)
            Dim base = "CIRCLE_CIRCLE_" & viewInfo.ViewName
            Dim expectedSheet = Math.Abs(circle2.CenterX - circle1.CenterX)
            Dim scaleFactor = TryReadViewScaleFactor(viewInfo.View)
            TryAdboTrial(dims, circle1.Obj, circle2.Obj, p1, p2, anchorX, anchorY, base & "_A1", "AddDistanceBetweenObjects", True, True, False, False, viewInfo.ViewName, "AnchorLab", "CIRCLE_CIRCLE", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, circle1.Obj, circle2.Obj, p1, p2, anchorX, anchorY, base & "_EX1", "AddDistanceBetweenObjectsEX", True, True, False, False, viewInfo.ViewName, "AnchorLab", "CIRCLE_CIRCLE", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
            TryAdboTrial(dims, circle1.Obj, circle2.Obj, p1, p2, anchorX, anchorY, base & "_EX2", "AddDistanceBetweenObjectsEX", False, False, True, True, viewInfo.ViewName, "AnchorLab", "CIRCLE_CIRCLE", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
        End If
    End Sub

    Private Sub RunV2RecoveryCompare(sheet As Object,
                                     dims As Object,
                                     viewInfo As DrawingViewGeometryInfo,
                                     result As DimensionAnchorPointLabResult,
                                     createdDimensions As IList(Of DimensionAnchorPointLabCreatedDimension))
        Dim attemptsBefore = result.TrialAttempts
        Dim createdBefore = result.TrialCreated
        Dim dimsBefore = createdDimensions.Count
        _logger.Log("[V2REC][FOUND] file=LegacyV02IsolatedMotor\\DimensionPlacementEngine.vb class=DimensionPlacementEngine method=TryInsertHorizontalExteriorFromExtremePoints approx=500-529 reusable=True")
        _logger.Log("[V2REC][FOUND] file=LegacyV02IsolatedMotor\\DimensionPlacementEngine.vb class=DimensionPlacementEngine method=TryInsertVerticalExteriorFromExtremePoints approx=576-605 reusable=True")
        _logger.Log("[V2REC][FOUND] file=LegacyV02IsolatedMotor\\DimensionPlacementEngine.vb class=DimensionPlacementEngine method=TryAddDistanceBetweenObjectsGeneric approx=632-841 reusable=True")
        _logger.Log("[V2REC][FOUND] file=LegacyV02IsolatedMotor\\DimensionCoordinateDiagnostics.vb class=DimensionCoordinateDiagnostics method=LogCreatedDimensionState approx=140-152 reusable=True")
        _logger.Log("[V2REC][FOUND] file=InteriorHoleDimensioningService.vb class=InteriorHoleDimensioningService method=TryCreateAuxLengthBetweenPoints approx=334-416 adaptable=True")
        _logger.Log("[V2REC][SOURCE] exterior_horizontal strategy=B_SilhouetteProximity feature=HORIZONTAL_EXTREME_POINTS kp1=False kp2=False coords=sheet")
        _logger.Log("[V2REC][SOURCE] exterior_vertical strategy=B_SilhouetteProximity feature=VERTICAL_EXTREME_POINTS kp1=False kp2=False coords=sheet")
        _logger.Log("[V2REC][SOURCE] holes method=AddLength(aux_line) kinds=center_to_left|center_to_bottom|center_spacing_h|center_spacing_v")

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
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[V2REC][COMPARE] feature=HORIZONTAL_EXTREME_POINTS route=V2Recovered sheetP1=({0:0.######},{1:0.######}) sheetP2=({2:0.######},{3:0.######}) expectedSheet={4:0.######} expectedModel={5:0.######}",
                                      p1.XSheet, p1.YSheet, p2.XSheet, p2.YSheet, expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor)))
            TryAdboTrial(dims, leftLine.Obj, rightLine.Obj, p1, p2, (p1.XSheet + p2.XSheet) * 0.5R, yDim, "V2REC_H_TOTAL_" & viewInfo.ViewName, "AddDistanceBetweenObjects", False, False, False, False, viewInfo.ViewName, "V2Recovered", "HORIZONTAL_EXTREME_POINTS", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
        End If

        If horizontals.Count >= 2 Then
            Dim bottomLine = horizontals.First()
            Dim topLine = horizontals.Last()
            Dim xDim = viewInfo.MaxX + offset
            Dim p1 As New ADBOReferencePointInfo With {.PointKind = "B_SilhouetteProximity", .SourceMethod = "V2Recovered_Vertical", .XSheet = xDim, .YSheet = Math.Min(bottomLine.Y1, bottomLine.Y2)}
            Dim p2 As New ADBOReferencePointInfo With {.PointKind = "B_SilhouetteProximity", .SourceMethod = "V2Recovered_Vertical", .XSheet = xDim, .YSheet = Math.Max(topLine.Y1, topLine.Y2)}
            Dim expectedSheet = Math.Abs(p2.YSheet - p1.YSheet)
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[V2REC][COMPARE] feature=VERTICAL_EXTREME_POINTS route=V2Recovered sheetP1=({0:0.######},{1:0.######}) sheetP2=({2:0.######},{3:0.######}) expectedSheet={4:0.######} expectedModel={5:0.######}",
                                      p1.XSheet, p1.YSheet, p2.XSheet, p2.YSheet, expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor)))
            TryAdboTrial(dims, bottomLine.Obj, topLine.Obj, p1, p2, xDim, (p1.YSheet + p2.YSheet) * 0.5R, "V2REC_V_TOTAL_" & viewInfo.ViewName, "AddDistanceBetweenObjects", False, False, False, False, viewInfo.ViewName, "V2Recovered", "VERTICAL_EXTREME_POINTS", expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor), scaleFactor, result, createdDimensions)
        End If

        RunV2RecoveredAuxLineTrials(sheet, dims, viewInfo, verticals, horizontals, scaleFactor, createdDimensions)
        _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[V2REC][SUMMARY] view={0} attemptsDelta={1} createdDelta={2} dimensionObjectsDelta={3}",
                                  viewInfo.ViewName,
                                  result.TrialAttempts - attemptsBefore,
                                  result.TrialCreated - createdBefore,
                                  createdDimensions.Count - dimsBefore))
    End Sub

    Private Sub TryAdboTrial(dims As Object,
                             object1 As Object,
                             object2 As Object,
                             point1 As ADBOReferencePointInfo,
                             point2 As ADBOReferencePointInfo,
                             anchorX As Double,
                             anchorY As Double,
                             label As String,
                             methodName As String,
                             kp1 As Boolean,
                             kp2 As Boolean,
                             tangent1 As Boolean,
                             tangent2 As Boolean,
                             viewName As String,
                             routeName As String,
                             featureName As String,
                             expectedSheet As Double,
                             expectedModel As Double,
                             viewScaleFactor As Double,
                             result As DimensionAnchorPointLabResult,
                             createdDimensions As IList(Of DimensionAnchorPointLabCreatedDimension))
        result.TrialAttempts += 1

        If String.Equals(routeName, "V2Recovered", StringComparison.OrdinalIgnoreCase) OrElse
           String.Equals(routeName, "V2RecoveredAuxLine", StringComparison.OrdinalIgnoreCase) Then
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[V2REC][ADBO] label={0} route={1} feature={2} method={3} kp1={4} kp2={5} tangent1={6} tangent2={7}",
                                      label,
                                      routeName,
                                      featureName,
                                      methodName,
                                      kp1.ToString(),
                                      kp2.ToString(),
                                      tangent1.ToString(),
                                      tangent2.ToString()))
        End If
        _logger.Log("[ADBO][TRY] label=" & label)
        _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[ADBO][ARGS] label={0} method={1} p1Kind={2} p1Method={3} p1=({4:0.######},{5:0.######}) p2Kind={6} p2Method={7} p2=({8:0.######},{9:0.######}) anchor=({10:0.######},{11:0.######}) kp1={12} kp2={13} tangent1={14} tangent2={15}",
                                  label,
                                  methodName,
                                  If(point1 IsNot Nothing, point1.PointKind, "(none)"),
                                  If(point1 IsNot Nothing, point1.SourceMethod, "(none)"),
                                  If(point1 IsNot Nothing, point1.XSheet, 0R),
                                  If(point1 IsNot Nothing, point1.YSheet, 0R),
                                  If(point2 IsNot Nothing, point2.PointKind, "(none)"),
                                  If(point2 IsNot Nothing, point2.SourceMethod, "(none)"),
                                  If(point2 IsNot Nothing, point2.XSheet, 0R),
                                  If(point2 IsNot Nothing, point2.YSheet, 0R),
                                  anchorX,
                                  anchorY,
                                  kp1.ToString(),
                                  kp2.ToString(),
                                  tangent1.ToString(),
                                  tangent2.ToString()))

        Dim created As Object = Nothing
        Dim ok As Boolean = False
        Try
            If String.Equals(methodName, "AddDistanceBetweenObjectsEX", StringComparison.OrdinalIgnoreCase) Then
                created = CallByName(dims, "AddDistanceBetweenObjectsEX", CallType.Method,
                                     object1, If(point1 IsNot Nothing, point1.XSheet, 0R), If(point1 IsNot Nothing, point1.YSheet, 0R), 0.0R, kp1, tangent1,
                                     object2, If(point2 IsNot Nothing, point2.XSheet, 0R), If(point2 IsNot Nothing, point2.YSheet, 0R), 0.0R, kp2, tangent2)
            Else
                created = CallByName(dims, "AddDistanceBetweenObjects", CallType.Method,
                                     object1, If(point1 IsNot Nothing, point1.XSheet, 0R), If(point1 IsNot Nothing, point1.YSheet, 0R), 0.0R, kp1,
                                     object2, If(point2 IsNot Nothing, point2.XSheet, 0R), If(point2 IsNot Nothing, point2.YSheet, 0R), 0.0R, kp2)
            End If
            ok = created IsNot Nothing
            If ok Then TrySetConstraintFalseLocal(created)
        Catch ex As Exception
            _logger.Warn("[ADBO][COM_ERROR] label=" & label & " method=" & methodName & " msg=" & ex.Message)
        End Try

        _logger.Log("[ADBO][RESULT] label=" & label & " ok=" & ok.ToString() & " method=" & methodName)

        If Not ok OrElse created Is Nothing Then
            _logger.Warn("[ADBO][DIM_REJECTED] label=" & label)
            Return
        End If

        result.TrialCreated += 1
        createdDimensions.Add(New DimensionAnchorPointLabCreatedDimension With {
            .Label = label,
            .RouteName = routeName,
            .FeatureName = featureName,
            .ViewName = viewName,
            .DimensionObject = created,
            .MethodUsed = methodName,
            .Object1Type = GetTypeName(object1),
            .Object2Type = GetTypeName(object2),
            .Point1Kind = If(point1 IsNot Nothing, point1.PointKind, String.Empty),
            .Point2Kind = If(point2 IsNot Nothing, point2.PointKind, String.Empty),
            .Point1X = If(point1 IsNot Nothing, point1.XSheet, 0R),
            .Point1Y = If(point1 IsNot Nothing, point1.YSheet, 0R),
            .Point2X = If(point2 IsNot Nothing, point2.XSheet, 0R),
            .Point2Y = If(point2 IsNot Nothing, point2.YSheet, 0R),
            .Kp1 = kp1,
            .Kp2 = kp2,
            .Tangent1 = tangent1,
            .Tangent2 = tangent2,
            .ExpectedSheet = expectedSheet,
            .ExpectedModel = expectedModel,
            .ViewScaleFactor = viewScaleFactor
        })
        _logger.Log("[ADBO][DIM_CREATED] label=" & label & " method=" & methodName)
    End Sub

    Private Sub ValidateCreatedDimensions(createdDimensions As IEnumerable(Of DimensionAnchorPointLabCreatedDimension),
                                          result As DimensionAnchorPointLabResult)
        For Each trial In createdDimensions
            Dim dimensionObj As Object = trial.DimensionObject
            If dimensionObj Is Nothing Then Continue For

            _logger.Log("[DIMREL][DIM_FOUND] label=" & trial.Label & " view=" & trial.ViewName)
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[MATRIX][TRIAL] label={0} route={1} feature={2} method={3} entity1Type={4} entity2Type={5} p1Kind={6} p2Kind={7} kp1={8} kp2={9} tangent1={10} tangent2={11} p1=({12:0.######},{13:0.######}) p2=({14:0.######},{15:0.######}) expectedSheet={16:0.######} expectedModel={17:0.######} scaleFactor={18:0.######}",
                                      trial.Label,
                                      trial.RouteName,
                                      trial.FeatureName,
                                      trial.MethodUsed,
                                      trial.Object1Type,
                                      trial.Object2Type,
                                      trial.Point1Kind,
                                      trial.Point2Kind,
                                      trial.Kp1.ToString(),
                                      trial.Kp2.ToString(),
                                      trial.Tangent1.ToString(),
                                      trial.Tangent2.ToString(),
                                      trial.Point1X,
                                      trial.Point1Y,
                                      trial.Point2X,
                                      trial.Point2Y,
                                      trial.ExpectedSheet,
                                      trial.ExpectedModel,
                                      trial.ViewScaleFactor))

            Dim statusValue As Integer = 0
            Dim statusName As String = TryReadStatusOfDimension(dimensionObj, statusValue)
            _logger.Log("[DIMREL][STATUS] label=" & trial.Label & " value=" & statusValue.ToString(CultureInfo.InvariantCulture) & " name=" & statusName)

            Dim relatedCount As Integer = TryReadRelatedCountBySdk(dimensionObj)
            _logger.Log("[DIMREL][RELATED_COUNT] label=" & trial.Label & " value=" & relatedCount.ToString(CultureInfo.InvariantCulture))
            If relatedCount > 0 Then
                result.TrialRelatedCountPositive += 1
                result.TrialConnectionVerified += 1
            End If

            For index As Integer = 1 To relatedCount
                Dim relatedObject As Object = Nothing
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                Dim keyPoint As Boolean = False
                Try
                    CallByName(dimensionObj, "GetRelated", CallType.Method, index, relatedObject, x, y, z, keyPoint)
                    _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                              "[DIMREL][RELATED_ITEM] label={0} idx={1} type={2} x={3:0.######} y={4:0.######} z={5:0.######} keyPoint={6}",
                                              trial.Label,
                                              index,
                                              GetTypeName(relatedObject),
                                              x,
                                              y,
                                              z,
                                              keyPoint.ToString()))
                Catch ex As Exception
                    _logger.Warn("[DIMREL][RELATED_ITEM][FAIL] label=" & trial.Label & " idx=" & index.ToString(CultureInfo.InvariantCulture) & " msg=" & ex.Message)
                End Try
            Next

            Dim lineCount As Integer = 0, arcCount As Integer = 0, textCount As Integer = 0
            Dim displayDataOk As Boolean = False
            If DimensionPlacementService.TryReadDisplayDataCounts(dimensionObj, lineCount, arcCount, textCount) Then
                displayDataOk = lineCount > 0 OrElse arcCount > 0 OrElse textCount > 0
                If displayDataOk Then result.TrialDisplayDataOk += 1
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[DIMREL][GET_DISPLAY_DATA] label={0} lineCount={1} arcCount={2} textCount={3}",
                                          trial.Label,
                                          lineCount,
                                          arcCount,
                                          textCount))
            Else
                _logger.Warn("[DIMREL][GET_DISPLAY_DATA][FAIL] label=" & trial.Label)
            End If

            Dim snapshot = DimensionValidationHelper.CaptureV2Style(dimensionObj,
                                                                    _logger,
                                                                    trial.Label,
                                                                    trial.Point1X,
                                                                    trial.Point1Y,
                                                                    trial.Point2X,
                                                                    trial.Point2Y)
            Dim keyPointCount As Integer = snapshot.KeyPointCount
            Dim keyPointsNonZero As Boolean = snapshot.KeyPointsNonZero
            _logger.Log("[V2REC][KEYPOINTS] label=" & trial.Label &
                        " route=" & trial.RouteName &
                        " keyPointCount=" & keyPointCount.ToString(CultureInfo.InvariantCulture) &
                        " keyPointsNonZero=" & keyPointsNonZero.ToString())
            _logger.Log("[DIMREL][SET_KEYPOINT][SKIP] label=" & trial.Label & " reason=diagnostic_only")

            Dim connected As Boolean = relatedCount > 0
            If connected Then
                result.TrialConnected += 1
            End If

            Dim valueRaw As Double = ReadDimensionValueRaw(dimensionObj)
            Dim expectedComparedValue As Double
            If String.Equals(trial.RouteName, "V2RecoveredAuxLine", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(trial.RouteName, "Native2D", StringComparison.OrdinalIgnoreCase) OrElse
               trial.MethodUsed.IndexOf("AddLength(aux_line)", StringComparison.OrdinalIgnoreCase) >= 0 Then
                expectedComparedValue = trial.ExpectedSheet
            Else
                expectedComparedValue = trial.ExpectedModel
                If Double.IsNaN(expectedComparedValue) AndAlso Not Double.IsNaN(trial.ExpectedSheet) Then
                    expectedComparedValue = ExpectedModelFromSheet(trial.ExpectedSheet, trial.ViewScaleFactor)
                End If
            End If
            Dim delta As Double = If(Double.IsNaN(valueRaw) OrElse Double.IsNaN(expectedComparedValue), Double.NaN, Math.Abs(valueRaw - expectedComparedValue))
            Dim scaleOk As Boolean = Not Double.IsNaN(delta) AndAlso delta <= 0.0005R
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[V2REC][VALIDATE_SCALE] label={0} route={1} nominalSheet={2:0.######} nominalModel={3:0.######} dimensionValueRaw={4:0.######} scaleFactor={5:0.######} expectedComparedValue={6:0.######} delta={7:0.######} ok={8}",
                                      trial.Label,
                                      trial.RouteName,
                                      trial.ExpectedSheet,
                                      trial.ExpectedModel,
                                      valueRaw,
                                      trial.ViewScaleFactor,
                                      expectedComparedValue,
                                      delta,
                                      scaleOk.ToString()))

            Dim materialized As Boolean = displayDataOk AndAlso
                                          String.Equals(statusName, "seDimStatusDriven", StringComparison.OrdinalIgnoreCase) AndAlso
                                          scaleOk
            Dim drivenButRelatedCountZero As Boolean = materialized AndAlso relatedCount <= 0
            If drivenButRelatedCountZero Then
                result.TrialDrivenButRelatedCountZero += 1
            End If

            Dim floatingVisible As Boolean = displayDataOk AndAlso relatedCount <= 0 AndAlso Not drivenButRelatedCountZero
            If floatingVisible Then
                result.TrialFloatingVisible += 1
            End If

            _logger.Log("[MATRIX][RESULT] label=" & trial.Label &
                        " route=" & trial.RouteName &
                        " created=True" &
                        " displayDataOK=" & displayDataOk.ToString() &
                        " keyPointCount=" & keyPointCount.ToString(CultureInfo.InvariantCulture) &
                        " keyPointsNonZero=" & keyPointsNonZero.ToString() &
                        " relatedCount=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                        " connectionVerified=" & connected.ToString() &
                        " materialized=" & materialized.ToString() &
                        " drivenButRelatedCountZero=" & drivenButRelatedCountZero.ToString() &
                        " floatingVisible=" & floatingVisible.ToString() &
                        " valueRaw=" & valueRaw.ToString("0.######", CultureInfo.InvariantCulture) &
                        " valueExpected=" & expectedComparedValue.ToString("0.######", CultureInfo.InvariantCulture) &
                        " delta=" & delta.ToString("0.######", CultureInfo.InvariantCulture) &
                        " statusValue=" & statusValue.ToString(CultureInfo.InvariantCulture) &
                        " statusName=" & statusName)
        Next
    End Sub

    Private Function TryReadStatusOfDimension(dimensionObj As Object, ByRef statusValue As Integer) As String
        Try
            Dim status = CallByName(dimensionObj, "StatusOfDimension", CallType.Get)
            statusValue = Convert.ToInt32(status, CultureInfo.InvariantCulture)
            Return MapStatusName(statusValue)
        Catch ex As Exception
            statusValue = Integer.MinValue
            Return "ERR:" & ex.Message
        End Try
    End Function

    Private Function MapStatusName(statusValue As Integer) As String
        Select Case statusValue
            Case 1 : Return "seDimStatusDetached"
            Case 2 : Return "seDimStatusError"
            Case 3 : Return "seDimStatusDriving"
            Case 4 : Return "seDimStatusDriven"
            Case 5 : Return "seOneEndDetached"
            Case 6 : Return "seNonDrivablePMI"
            Case Else : Return "Unknown"
        End Select
    End Function

    Private Function TryReadRelatedCountBySdk(dimensionObj As Object) As Integer
        If dimensionObj Is Nothing Then Return 0

        Try
            Dim count As Integer = 0
            CallByName(dimensionObj, "GetRelatedCount", CallType.Method, count)
            Return count
        Catch
        End Try

        Try
            Return Convert.ToInt32(CallByName(dimensionObj, "GetRelatedCount", CallType.Method), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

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

    Private Sub AuditExistingDimensions(dims As Object)
        If dims Is Nothing Then Return
        Dim count As Integer = SafeCount(dims)
        _logger.Log("[EXISTING_DIM][COUNT] " & count.ToString(CultureInfo.InvariantCulture))
        For i As Integer = 1 To Math.Min(count, 5)
            Dim d As Object = Nothing
            Try
                d = CallByName(dims, "Item", CallType.Method, i)
            Catch
            End Try
            If d Is Nothing Then Continue For
            Dim statusValue As Integer = 0
            Dim statusName As String = TryReadStatusOfDimension(d, statusValue)
            Dim relatedCount As Integer = TryReadRelatedCountBySdk(d)
            Dim lineCount As Integer = 0, arcCount As Integer = 0, textCount As Integer = 0
            Dim displayOk As Boolean = DimensionPlacementService.TryReadDisplayDataCounts(d, lineCount, arcCount, textCount)
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[EXISTING_DIM][MATRIX] idx={0} statusValue={1} statusName={2} displayDataOK={3} relatedCount={4} lineCount={5} arcCount={6} textCount={7}",
                                      i, statusValue, statusName, displayOk.ToString(), relatedCount, lineCount, arcCount, textCount))
        Next
    End Sub

    Private Sub RunNative2DTrials(sheet As Object,
                                  dims As Object,
                                  viewInfo As DrawingViewGeometryInfo,
                                  result As DimensionAnchorPointLabResult,
                                  createdDimensions As IList(Of DimensionAnchorPointLabCreatedDimension))
        If sheet Is Nothing OrElse dims Is Nothing OrElse viewInfo Is Nothing Then Return

        Dim createdLines As New List(Of Object)()
        Dim nativeDimensions As New List(Of DimensionAnchorPointLabCreatedDimension)()
        Try
            Dim lines2d As Object = CallByName(sheet, "Lines2d", CallType.Get)
            If lines2d Is Nothing Then
                _logger.Warn("[NATIVE2D][SKIP] reason=no_lines2d_collection")
                Return
            End If

            Dim leftX As Double = viewInfo.MinX - ComputeOffset(viewInfo)
            Dim rightX As Double = viewInfo.MinX - (ComputeOffset(viewInfo) * 0.5R)
            Dim y1 As Double = viewInfo.MinY
            Dim y2 As Double = viewInfo.MaxY

            Dim line1 As Object = Nothing
            Dim line2 As Object = Nothing
            Try
                line1 = CallByName(lines2d, "AddBy2Points", CallType.Method, leftX, y1, leftX, y2)
                line2 = CallByName(lines2d, "AddBy2Points", CallType.Method, rightX, y1, rightX, y2)
            Catch ex As Exception
                _logger.Warn("[NATIVE2D][SKIP] reason=addby2points_fail msg=" & ex.Message)
                Return
            End Try

            If line1 Is Nothing OrElse line2 Is Nothing Then
                _logger.Warn("[NATIVE2D][SKIP] reason=native_lines_not_created")
                Return
            End If

            createdLines.Add(line1)
            createdLines.Add(line2)

            Dim p1 As New ADBOReferencePointInfo With {.PointKind = "MidPoint", .SourceMethod = "NativeLineMid", .XSheet = leftX, .YSheet = (y1 + y2) * 0.5R}
            Dim p2 As New ADBOReferencePointInfo With {.PointKind = "MidPoint", .SourceMethod = "NativeLineMid", .XSheet = rightX, .YSheet = (y1 + y2) * 0.5R}
            Dim anchorX As Double = (leftX + rightX) * 0.5R
            Dim anchorY As Double = y2 + ComputeOffset(viewInfo)

            Dim expectedSheet = Math.Abs(rightX - leftX)
            TryAdboTrial(dims, line1, line2, p1, p2, anchorX, anchorY, "NATIVE2D_A1_" & viewInfo.ViewName, "AddDistanceBetweenObjects", False, False, False, False, viewInfo.ViewName, "Native2D", "NATIVE2D", expectedSheet, expectedSheet, 1.0R, result, nativeDimensions)
            TryAdboTrial(dims, line1, line2, p1, p2, anchorX, anchorY, "NATIVE2D_EX1_" & viewInfo.ViewName, "AddDistanceBetweenObjectsEX", False, False, False, False, viewInfo.ViewName, "Native2D", "NATIVE2D", expectedSheet, expectedSheet, 1.0R, result, nativeDimensions)

            If nativeDimensions.Count > 0 Then
                _logger.Log("[NATIVE2D][VALIDATE_BEFORE_CLEANUP] count=" & nativeDimensions.Count.ToString(CultureInfo.InvariantCulture))
                ValidateCreatedDimensions(nativeDimensions, result)
            End If
        Finally
            For Each trial In nativeDimensions
                DimensionPlacementService.TryDeleteDimension(trial.DimensionObject)
            Next
            For Each line In createdLines
                Try
                    CallByName(line, "Delete", CallType.Method)
                Catch
                End Try
            Next
        End Try
    End Sub

    Private Function OpenDraftDocument(app As Object, dftPath As String) As Object
        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            If documents Is Nothing Then Return Nothing
            Return CallByName(documents, "Open", CallType.Method, dftPath)
        Catch
            Return Nothing
        End Try
    End Function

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

    Private Function TryReadLongProperty(instance As Object, propertyName As String) As Integer
        If instance Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(instance, propertyName, CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Function TryReadViewScaleFactor(view As Object) As Double
        If view Is Nothing Then Return Double.NaN
        Try
            Return Convert.ToDouble(CallByName(view, "ScaleFactor", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return Double.NaN
        End Try
    End Function

    Private Function ExpectedModelFromSheet(expectedSheet As Double, scaleFactor As Double) As Double
        If Double.IsNaN(expectedSheet) OrElse Double.IsNaN(scaleFactor) OrElse Math.Abs(scaleFactor) < 0.0000001R Then
            Return Double.NaN
        End If
        Return expectedSheet / scaleFactor
    End Function

    Private Function ReadDimensionValueRaw(dimensionObj As Object) As Double
        If dimensionObj Is Nothing Then Return Double.NaN
        Try
            Return Convert.ToDouble(CallByName(dimensionObj, "Value", CallType.Get), CultureInfo.InvariantCulture)
        Catch
        End Try
        Try
            Return Convert.ToDouble(CallByName(dimensionObj, "DisplayValue", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return Double.NaN
        End Try
    End Function

    Private Sub TrySetConstraintFalseLocal(dimensionObj As Object)
        If dimensionObj Is Nothing Then Return
        Try
            CallByName(dimensionObj, "Constraint", CallType.Let, False)
        Catch
        End Try
    End Sub

    Private Sub RunV2RecoveredAuxLineTrials(sheet As Object,
                                            dims As Object,
                                            viewInfo As DrawingViewGeometryInfo,
                                            verticals As IList(Of DrawingViewLineInfo),
                                            horizontals As IList(Of DrawingViewLineInfo),
                                            scaleFactor As Double,
                                            createdDimensions As IList(Of DimensionAnchorPointLabCreatedDimension))
        If sheet Is Nothing OrElse dims Is Nothing OrElse viewInfo Is Nothing Then Return
        If viewInfo.Circles Is Nothing OrElse viewInfo.Circles.Count = 0 Then Return
        If verticals Is Nothing OrElse verticals.Count = 0 Then Return
        If horizontals Is Nothing OrElse horizontals.Count = 0 Then Return

        Dim refCircle = viewInfo.Circles.OrderBy(Function(c) c.CenterY).ThenBy(Function(c) c.CenterX).First()
        Dim leftLine = verticals.First()
        Dim bottomLine = horizontals.First()

        TryCreateV2RecoveredAuxLength(sheet, dims,
                                      leftLine.MidX, refCircle.CenterY,
                                      refCircle.CenterX, refCircle.CenterY,
                                      Math.Abs(refCircle.CenterX - leftLine.MidX),
                                      True, "center_to_left", viewInfo, scaleFactor, createdDimensions)

        TryCreateV2RecoveredAuxLength(sheet, dims,
                                      refCircle.CenterX, bottomLine.MidY,
                                      refCircle.CenterX, refCircle.CenterY,
                                      Math.Abs(refCircle.CenterY - bottomLine.MidY),
                                      False, "center_to_bottom", viewInfo, scaleFactor, createdDimensions)

        Dim sameRow = viewInfo.Circles.Where(Function(c) Math.Abs(c.CenterY - refCircle.CenterY) <= Math.Max(viewInfo.Height * 0.05R, 0.002R)).
            OrderBy(Function(c) c.CenterX).ToList()
        If sameRow.Count >= 2 Then
            Dim a = sameRow(0)
            Dim b = sameRow(1)
            TryCreateV2RecoveredAuxLength(sheet, dims,
                                          a.CenterX, a.CenterY,
                                          b.CenterX, b.CenterY,
                                          Math.Abs(b.CenterX - a.CenterX),
                                          True, "center_spacing_h", viewInfo, scaleFactor, createdDimensions)
        End If

        Dim sameCol = viewInfo.Circles.Where(Function(c) Math.Abs(c.CenterX - refCircle.CenterX) <= Math.Max(viewInfo.Width * 0.05R, 0.002R)).
            OrderBy(Function(c) c.CenterY).ToList()
        If sameCol.Count >= 2 Then
            Dim a = sameCol(0)
            Dim b = sameCol(1)
            TryCreateV2RecoveredAuxLength(sheet, dims,
                                          a.CenterX, a.CenterY,
                                          b.CenterX, b.CenterY,
                                          Math.Abs(b.CenterY - a.CenterY),
                                          False, "center_spacing_v", viewInfo, scaleFactor, createdDimensions)
        End If
    End Sub

    Private Sub TryCreateV2RecoveredAuxLength(sheet As Object,
                                              dims As Object,
                                              x1 As Double,
                                              y1 As Double,
                                              x2 As Double,
                                              y2 As Double,
                                              expectedSheet As Double,
                                              isHorizontal As Boolean,
                                              kindTag As String,
                                              viewInfo As DrawingViewGeometryInfo,
                                              scaleFactor As Double,
                                              createdDimensions As IList(Of DimensionAnchorPointLabCreatedDimension))
        If sheet Is Nothing OrElse dims Is Nothing OrElse viewInfo Is Nothing Then Return

        Dim aux As Object = Nothing
        Dim dimObj As Object = Nothing
        Try
            Dim lines2d As Object = CallByName(sheet, "Lines2d", CallType.Get)
            If lines2d Is Nothing Then Return
            aux = CallByName(lines2d, "AddBy2Points", CallType.Method, x1, y1, x2, y2)
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[V2REC][AUX_LINE] action=create kind={0} x1={1:0.######} y1={2:0.######} x2={3:0.######} y2={4:0.######}",
                                      kindTag, x1, y1, x2, y2))
            If aux Is Nothing Then Return

            Dim refObj As Object = aux
            Try
                refObj = CallByName(aux, "Reference", CallType.Get)
            Catch
            End Try
            dimObj = CallByName(dims, "AddLength", CallType.Method, refObj)
            If dimObj Is Nothing Then Return

            Try
                CallByName(aux, "Visible", CallType.Let, False)
            Catch
            End Try

            Try
                Dim td As Double = If(isHorizontal, 0.012R, 0.01R)
                CallByName(dimObj, "TrackDistance", CallType.Let, td)
                _logger.Log("[V2REC][AUX_LINE] action=track kind=" & kindTag & " TrackDistance=" & td.ToString("0.######", CultureInfo.InvariantCulture))
            Catch
            End Try

            createdDimensions.Add(New DimensionAnchorPointLabCreatedDimension With {
                .Label = "V2REC_AUX_" & kindTag & "_" & viewInfo.ViewName,
                .RouteName = "V2RecoveredAuxLine",
                .FeatureName = kindTag,
                .ViewName = viewInfo.ViewName,
                .DimensionObject = dimObj,
                .MethodUsed = "AddLength(aux_line)",
                .Object1Type = GetTypeName(aux),
                .Object2Type = String.Empty,
                .Point1Kind = "AuxLineStart",
                .Point2Kind = "AuxLineEnd",
                .Point1X = x1,
                .Point1Y = y1,
                .Point2X = x2,
                .Point2Y = y2,
                .ExpectedSheet = expectedSheet,
                .ExpectedModel = ExpectedModelFromSheet(expectedSheet, scaleFactor),
                .ViewScaleFactor = scaleFactor
            })
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[V2REC][DIM_CREATED] kind={0} method=AddLength(aux_line) expectedSheet={1:0.######} expectedModel={2:0.######}",
                                      kindTag, expectedSheet, ExpectedModelFromSheet(expectedSheet, scaleFactor)))
        Catch ex As Exception
            _logger.Warn("[V2REC][AUX_LINE][FAIL] kind=" & kindTag & " msg=" & ex.Message)
        End Try
    End Sub

    Private Function ComputeOffset(viewInfo As DrawingViewGeometryInfo) As Double
        If viewInfo Is Nothing Then Return ProbeOffsetM
        Return Math.Max(ProbeOffsetM, Math.Max(viewInfo.Width, viewInfo.Height) * 0.08R)
    End Function

    Private Function ExtractHtmlSection(html As String, startTag As String, endTag As String) As String
        If String.IsNullOrWhiteSpace(html) Then Return String.Empty
        Dim startIndex As Integer = html.IndexOf(startTag, StringComparison.OrdinalIgnoreCase)
        If startIndex < 0 Then Return String.Empty
        startIndex += startTag.Length
        Dim endIndex As Integer = html.IndexOf(endTag, startIndex, StringComparison.OrdinalIgnoreCase)
        If endIndex < 0 Then Return String.Empty
        Return html.Substring(startIndex, endIndex - startIndex)
    End Function

    Private Function ExtractSyntaxSignature(html As String) As String
        Dim syntax As String = ExtractFirstByRegex(html, "<div id=""i-syntax-section-content"".*?<pre>(?<v>.*?)</pre>")
        If String.IsNullOrWhiteSpace(syntax) Then
            syntax = ExtractHtmlSection(html, "<pre>", "</pre>")
        End If
        Return syntax
    End Function

    Private Function ExtractParametersSummary(html As String) As String
        Dim paramsHtml As String = ExtractFirstByRegex(html, "<div id=""i-parameters-section-content"".*?<dl>(?<v>.*?)</dl>")
        If String.IsNullOrWhiteSpace(paramsHtml) Then Return String.Empty
        Return paramsHtml
    End Function

    Private Function ExtractFirstByRegex(html As String, pattern As String) As String
        If String.IsNullOrWhiteSpace(html) Then Return String.Empty
        Dim match As Match = Regex.Match(html, pattern, RegexOptions.IgnoreCase Or RegexOptions.Singleline)
        If Not match.Success Then Return String.Empty
        Return match.Groups("v").Value
    End Function

    Private Function NormalizeHtmlText(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return String.Empty
        Dim text As String = value
        text = Regex.Replace(text, "<.*?>", " ")
        text = text.Replace("&nbsp;", " ")
        text = text.Replace("&#160;", " ")
        text = text.Replace(vbCr, " ")
        text = text.Replace(vbLf, " ")
        text = text.Replace(vbTab, " ")
        text = Regex.Replace(text, "\s+", " ").Trim()
        Return text
    End Function

    Private Function SafeString(value As Object) As String
        If value Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(value, CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Function GetTypeName(value As Object) As String
        If value Is Nothing Then Return "(null)"
        Try
            Return value.GetType().FullName
        Catch
            Return value.ToString()
        End Try
    End Function
End Class
