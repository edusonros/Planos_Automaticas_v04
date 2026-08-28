Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport
Imports PlanosAutomaticosConrad.SdkMethodTests

Public NotInheritable Class DftDimensionsAnalysisRunner
    Private Enum DftDiagnosticMode
        StandardAnalysis
        DisconnectedDimensions
    End Enum

    Private Sub New()
    End Sub

    Public Shared Function AnalisisDelDftYSusDimensions(dftPath As String, logger As AppLogger) As DftDimensionsAnalysisResult
        Return RunAnalysis(dftPath, logger, DftDiagnosticMode.StandardAnalysis)
    End Function

    Public Shared Function DiagnosticarCotasDesconectadasTrasCambioFuenteDft(dftPath As String, logger As AppLogger) As DftDimensionsAnalysisResult
        Return RunAnalysis(dftPath, logger, DftDiagnosticMode.DisconnectedDimensions)
    End Function

    Private Shared Function RunAnalysis(dftPath As String, logger As AppLogger, mode As DftDiagnosticMode) As DftDimensionsAnalysisResult
        Dim result As New DftDimensionsAnalysisResult With {
            .DftPath = If(dftPath, String.Empty)
        }
        Dim tagStart = If(mode = DftDiagnosticMode.DisconnectedDimensions, "[DETACHED][START]", "[ANALYSIS][START]")
        Dim tagDft = If(mode = DftDiagnosticMode.DisconnectedDimensions, "[DETACHED][DFT]", "[ANALYSIS][DFT]")
        Dim tagSummary = If(mode = DftDiagnosticMode.DisconnectedDimensions, "[DETACHED][SUMMARY]", "[ANALYSIS][SUMMARY]")
        Dim tagComError = If(mode = DftDiagnosticMode.DisconnectedDimensions, "[DETACHED][COM_ERROR]", "[ANALYSIS][COM_ERROR]")

        If String.IsNullOrWhiteSpace(dftPath) Then
            result.ErrorMessages.Add("Ruta DFT vacia.")
            Return result
        End If

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim createdApp As Boolean = False

        Try
            Log(logger, tagStart)
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                dftPath,
                app,
                draftObj,
                createdApp,
                logger:=Sub(message) Log(logger, tagDft & " " & message),
                activate:=True,
                visible:=True) Then
                result.ErrorMessages.Add("No se pudo abrir o reutilizar el DFT.")
                Return result
            End If

            Dim draft As DraftDocument = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then
                result.ErrorMessages.Add("El documento no es DraftDocument.")
                Return result
            End If

            result.SolidEdgeVersion = SafeString(CallByNameSafe(app, "Version"))
            result.DftPath = FirstNonEmpty(SafeString(CallByNameSafe(draft, "FullName")), dftPath)

            Dim reportBuilder As New StringBuilder()
            Dim logPath As String
            If mode = DftDiagnosticMode.DisconnectedDimensions Then
                reportBuilder.Append(DftDimensionsAnalysisReportWriter.BuildDisconnectedHeader(result))
                BuildDisconnectedAnalysis(reportBuilder, draft, app, result, logger)
                logPath = DftDimensionsAnalysisReportWriter.BuildDisconnectedLogPath(result.DftPath)
            Else
                reportBuilder.Append(DftDimensionsAnalysisReportWriter.BuildHeader(result))
                BuildAnalysis(reportBuilder, draft, result, logger)
                logPath = DftDimensionsAnalysisReportWriter.BuildLogPath(result.DftPath)
            End If

            result.LogPath = DftDimensionsAnalysisReportWriter.Save(logPath, reportBuilder.ToString())
            result.Success = True
            Log(logger, tagSummary & " log=" & result.LogPath)
            Return result
        Catch ex As Exception
            result.ErrorMessages.Add(ex.Message)
            Log(logger, tagComError & " " & ex.Message)
            Return result
        Finally
            TryReleaseCom(draftObj)
            TryReleaseCom(app)
        End Try
    End Function

    Private Shared Sub BuildAnalysis(sb As StringBuilder, draft As DraftDocument, result As DftDimensionsAnalysisResult, logger As AppLogger)
        Dim sheets As Object = CallByNameSafe(draft, "Sheets")
        Dim sheetCount As Integer = SafeCount(sheets)
        result.TotalSheets = sheetCount

        sb.AppendLine("[SHEETS]")
        For si As Integer = 1 To sheetCount
            Dim sheet As Object = SafeItem(sheets, si)
            If sheet Is Nothing Then Continue For
            Dim sheetName As String = FirstNonEmpty(SafeString(CallByNameSafe(sheet, "Name")), "Sheet_" & si.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Indice hoja=" & si.ToString(CultureInfo.InvariantCulture) & " Nombre hoja=" & sheetName)
        Next
        sb.AppendLine()

        sb.AppendLine("[DRAWINGVIEWS]")
        sb.AppendLine("[GEOMETRY]")
        sb.AppendLine("[DIMENSIONS]")

        For si As Integer = 1 To sheetCount
            Dim sheet As Object = SafeItem(sheets, si)
            If sheet Is Nothing Then Continue For
            AnalyzeSheet(sb, sheet, si, result, logger)
        Next

        sb.AppendLine()
        sb.AppendLine("[SUMMARY]")
        sb.AppendLine("Total hojas=" & result.TotalSheets.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total hojas omitidas plantilla=" & result.TotalSheetsSkipped.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total vistas=" & result.TotalViews.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total vistas ortogonales=" & result.TotalViewsOrthogonal.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total vistas isometricas=" & result.TotalViewsIsometric.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total DVLine2d=" & result.TotalDvLines.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total DVArc2d=" & result.TotalDvArcs.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total DVCircle2d=" & result.TotalDvCircles.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total Dimensions=" & result.TotalDimensions.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas conectadas inferidas=" & result.ConnectedLikely.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas sospechosas=" & result.FloatingSuspect.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas con Range invalido=" & result.RangeInvalid.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas dentro de viewBBox=" & result.InsideViewBbox.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas fuera de viewBBox=" & result.OutsideViewBbox.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Errores COM=" & result.ComErrors.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Pendientes SDK=" & result.SdkPendings.ToString(CultureInfo.InvariantCulture))
    End Sub

    Private Shared Sub BuildDisconnectedAnalysis(sb As StringBuilder, draft As DraftDocument, app As Object, result As DftDimensionsAnalysisResult, logger As AppLogger)
        DftDisconnectedDimensionsDiagnostic.BuildDisconnectedAnalysis(sb, draft, app, result, logger)
    End Sub

    Private Shared Sub AnalyzeSheet(sb As StringBuilder, sheet As Object, sheetIndex As Integer, result As DftDimensionsAnalysisResult, logger As AppLogger)
        Dim sheetName As String = FirstNonEmpty(SafeString(CallByNameSafe(sheet, "Name")), "Sheet_" & sheetIndex.ToString(CultureInfo.InvariantCulture))
        If ShouldSkipSheet(sheetName) Then
            result.TotalSheetsSkipped += 1
            sb.AppendLine("[ANALYSIS][SHEET] Hoja=" & sheetName & " Estado=OMITIDA_PLANTILLA")
            Return
        End If

        ActivateSheet(sheet)

        Dim views As Object = CallByNameSafe(sheet, "DrawingViews")
        Dim viewCount As Integer = SafeCount(views)
        Dim hasSheetViewBbox As Boolean = False
        Dim bboxMinX As Double = 0R, bboxMinY As Double = 0R, bboxMaxX As Double = 0R, bboxMaxY As Double = 0R

        For vi As Integer = 1 To viewCount
            Dim dv As Object = SafeItem(views, vi)
            If dv Is Nothing Then Continue For
            AnalyzeView(sb, sheetName, dv, vi, result, logger, hasSheetViewBbox, bboxMinX, bboxMinY, bboxMaxX, bboxMaxY)
        Next

        Dim dims As Object = CallByNameSafe(sheet, "Dimensions")
        Dim dimCount As Integer = SafeCount(dims)
        For di As Integer = 1 To dimCount
            Dim dimObj As Object = SafeItem(dims, di)
            If dimObj Is Nothing Then Continue For
            AnalyzeDimension(sb, sheetName, dimObj, di, hasSheetViewBbox, bboxMinX, bboxMinY, bboxMaxX, bboxMaxY, result)
        Next
    End Sub

    Private Shared Sub AnalyzeView(sb As StringBuilder,
                                   sheetName As String,
                                   dv As Object,
                                   viewIndex As Integer,
                                   result As DftDimensionsAnalysisResult,
                                   logger As AppLogger,
                                   ByRef hasSheetViewBbox As Boolean,
                                   ByRef bboxMinX As Double,
                                   ByRef bboxMinY As Double,
                                   ByRef bboxMaxX As Double,
                                   ByRef bboxMaxY As Double)
        result.TotalViews += 1
        Dim viewName As String = FirstNonEmpty(SafeString(CallByNameSafe(dv, "Name")), "View_" & viewIndex.ToString(CultureInfo.InvariantCulture))
        Dim viewTypeText As String = SafeString(CallByNameSafe(dv, "DrawingViewType"))
        Dim scaleText As String = SafeString(CallByNameSafe(dv, "ScaleFactor"))
        Dim geom As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(dv, logger)
        Dim viewRange = ReadRangeFromGeometryOrObject(dv, geom, result)
        Dim kind As String = EstimateViewKind(viewName, viewTypeText)
        If kind = "ISOMETRIC" Then result.TotalViewsIsometric += 1 Else result.TotalViewsOrthogonal += 1
        If viewRange.Valid Then
            If Not hasSheetViewBbox Then
                hasSheetViewBbox = True
                bboxMinX = Math.Min(viewRange.MinX, viewRange.MaxX)
                bboxMinY = Math.Min(viewRange.MinY, viewRange.MaxY)
                bboxMaxX = Math.Max(viewRange.MinX, viewRange.MaxX)
                bboxMaxY = Math.Max(viewRange.MinY, viewRange.MaxY)
            Else
                bboxMinX = Math.Min(bboxMinX, Math.Min(viewRange.MinX, viewRange.MaxX))
                bboxMinY = Math.Min(bboxMinY, Math.Min(viewRange.MinY, viewRange.MaxY))
                bboxMaxX = Math.Max(bboxMaxX, Math.Max(viewRange.MinX, viewRange.MaxX))
                bboxMaxY = Math.Max(bboxMaxY, Math.Max(viewRange.MinY, viewRange.MaxY))
            End If
        End If

        Dim nLines As Integer = If(geom Is Nothing, SafeCount(CallByNameSafe(dv, "DVLines2d")), geom.Lines.Count)
        Dim nArcs As Integer = If(geom Is Nothing, SafeCount(CallByNameSafe(dv, "DVArcs2d")), geom.Arcs.Count)
        Dim nCircles As Integer = If(geom Is Nothing, SafeCount(CallByNameSafe(dv, "DVCircles2d")), geom.Circles.Count)
        result.TotalDvLines += nLines
        result.TotalDvArcs += nArcs
        result.TotalDvCircles += nCircles

        Dim rawBBoxText As String = If(geom Is Nothing, RangeText(viewRange), RangeText(New RangeInfo With {
            .MinX = geom.MinX, .MinY = geom.MinY, .MaxX = geom.MaxX, .MaxY = geom.MaxY, .Valid = True
        }))

        sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
            "[ANALYSIS][VIEW] Hoja={0} Vista={1} Nombre={2} Escala={3} Range={4} rawBBox={5} viewSheetBBox={6} Tipo={7} IsometricSkip={8} EstadoActualizacion={9} DVLine2d={10} DVArc2d={11} DVCircle2d={12}",
            sheetName, viewIndex, viewName, scaleText, RangeText(viewRange), rawBBoxText, RangeText(viewRange), kind, (kind = "ISOMETRIC").ToString(), ProbeStatus(CallByNameSafe(dv, "UpToDate")), nLines, nArcs, nCircles))

        If geom IsNot Nothing Then
            LogExtractedGeometry(sb, dv, viewName, geom, result)
        Else
            AnalyzeGeometryCollection(sb, dv, viewName, "DVLine2d", "DVLines2d", result)
            AnalyzeGeometryCollection(sb, dv, viewName, "DVArc2d", "DVArcs2d", result)
            AnalyzeGeometryCollection(sb, dv, viewName, "DVCircle2d", "DVCircles2d", result)
        End If
    End Sub

    Private Shared Sub LogExtractedGeometry(sb As StringBuilder, dv As Object, viewName As String, geom As DrawingViewGeometryInfo, result As DftDimensionsAnalysisResult)
        For Each line In geom.Lines
            If line Is Nothing Then Continue For
            Dim entityRange = ReadRange(line.Obj, result)
            Dim keypointsRaw As String = ReadKeypoints(line.Obj, dv, ProbeInteger(line.Obj, "KeyPointCount", result, pendingSdk:=True), result, convertToSheet:=False)
            Dim keypointsSheet As String = ReadKeypoints(line.Obj, dv, ProbeInteger(line.Obj, "KeyPointCount", result, pendingSdk:=True), result, convertToSheet:=True)
            Dim referenceKeyText As String = ProbeReferenceKey(line.Obj, result)
            Dim modelMemberText As String = ProbeMethodResult(line.Obj, "ModelMember", result, pendingSdk:=True, isProperty:=True)
            Dim rawPoint As String = String.Format(CultureInfo.InvariantCulture, "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})", line.ViewX1, line.ViewY1, line.ViewX2, line.ViewY2)
            Dim sheetPoint As String = String.Format(CultureInfo.InvariantCulture, "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})", line.X1, line.Y1, line.X2, line.Y2)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[ANALYSIS][GEOMETRY] Vista={0} Tipo=DVLine2d Indice={1} Type=DVLine2d Range={2} KeyPointCount={3} KeyPointsRaw={4} KeyPointsSheet={5} ReferenceKey={6} ModelMember={7} Raw={8} Sheet={9} Orientacion={10}",
                viewName, line.Index, RangeText(entityRange), ProbeText(ProbeInteger(line.Obj, "KeyPointCount", result, pendingSdk:=True)),
                keypointsRaw, keypointsSheet, referenceKeyText, modelMemberText, rawPoint, sheetPoint, line.Orientation))
        Next

        For Each arc In geom.Arcs
            If arc Is Nothing Then Continue For
            Dim entityRange = ReadRange(arc.Obj, result)
            Dim keypointsRaw As String = ReadKeypoints(arc.Obj, dv, ProbeInteger(arc.Obj, "KeyPointCount", result, pendingSdk:=True), result, convertToSheet:=False)
            Dim keypointsSheet As String = ReadKeypoints(arc.Obj, dv, ProbeInteger(arc.Obj, "KeyPointCount", result, pendingSdk:=True), result, convertToSheet:=True)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[ANALYSIS][GEOMETRY] Vista={0} Tipo=DVArc2d Indice={1} Type=DVArc2d Range={2} KeyPointCount={3} KeyPointsRaw={4} KeyPointsSheet={5} ReferenceKey={6} ModelMember={7} Raw=({8:0.######},{9:0.######}) Sheet=({10:0.######},{11:0.######}) Orientacion=arco",
                viewName, arc.Index, RangeText(entityRange), ProbeText(ProbeInteger(arc.Obj, "KeyPointCount", result, pendingSdk:=True)),
                keypointsRaw, keypointsSheet, ProbeReferenceKey(arc.Obj, result), ProbeMethodResult(arc.Obj, "ModelMember", result, pendingSdk:=True, isProperty:=True),
                arc.ViewCenterX, arc.ViewCenterY, arc.CenterX, arc.CenterY))
        Next

        For Each circle In geom.Circles
            If circle Is Nothing Then Continue For
            Dim entityRange = ReadRange(circle.Obj, result)
            Dim keypointsRaw As String = ReadKeypoints(circle.Obj, dv, ProbeInteger(circle.Obj, "KeyPointCount", result, pendingSdk:=True), result, convertToSheet:=False)
            Dim keypointsSheet As String = ReadKeypoints(circle.Obj, dv, ProbeInteger(circle.Obj, "KeyPointCount", result, pendingSdk:=True), result, convertToSheet:=True)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[ANALYSIS][GEOMETRY] Vista={0} Tipo=DVCircle2d Indice={1} Type=DVCircle2d Range={2} KeyPointCount={3} KeyPointsRaw={4} KeyPointsSheet={5} ReferenceKey={6} ModelMember={7} Raw=({8:0.######},{9:0.######}) Sheet=({10:0.######},{11:0.######}) Orientacion=circulo",
                viewName, circle.Index, RangeText(entityRange), ProbeText(ProbeInteger(circle.Obj, "KeyPointCount", result, pendingSdk:=True)),
                keypointsRaw, keypointsSheet, ProbeReferenceKey(circle.Obj, result), ProbeMethodResult(circle.Obj, "ModelMember", result, pendingSdk:=True, isProperty:=True),
                circle.ViewCenterX, circle.ViewCenterY, circle.CenterX, circle.CenterY))
        Next
    End Sub

    Private Shared Sub AnalyzeGeometryCollection(sb As StringBuilder, dv As Object, viewName As String, entityType As String, collectionName As String, result As DftDimensionsAnalysisResult)
        Dim col As Object = CallByNameSafe(dv, collectionName)
        Dim count As Integer = SafeCount(col)
        For i As Integer = 1 To count
            Dim entity As Object = SafeItem(col, i)
            If entity Is Nothing Then Continue For

            Dim entityRange = ReadRange(entity, result)
            Dim keypointCountProbe = ProbeInteger(entity, "KeyPointCount", result, pendingSdk:=True)
            Dim keypointsRawText As String = ReadKeypoints(entity, dv, keypointCountProbe, result, convertToSheet:=False)
            Dim keypointsSheetText As String = ReadKeypoints(entity, dv, keypointCountProbe, result, convertToSheet:=True)

            Dim referenceKeyText As String = ProbeReferenceKey(entity, result)
            Dim modelMemberText As String = ProbeMethodResult(entity, "ModelMember", result, pendingSdk:=True, isProperty:=True)
            Dim orientation As String = InferGeometryOrientation(entityType, entity)
            Dim rawPoint As String = ReadRawPoint(entityType, entity, result)
            Dim sheetPoint As String = ConvertRawPointToSheet(rawPoint, dv, result)

            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[ANALYSIS][GEOMETRY] Vista={0} Tipo={1} Indice={2} Type={3} Range={4} KeyPointCount={5} KeyPointsRaw={6} KeyPointsSheet={7} ReferenceKey={8} ModelMember={9} Raw={10} Sheet={11} Orientacion={12}",
                viewName, entityType, i, TypeName(entity), RangeText(entityRange), ProbeText(keypointCountProbe), keypointsRawText, keypointsSheetText, referenceKeyText, modelMemberText, rawPoint, sheetPoint, orientation))
        Next
    End Sub

    Private Shared Sub AnalyzeDimension(sb As StringBuilder,
                                        sheetName As String,
                                        dimObj As Object,
                                        index As Integer,
                                        hasSheetViewBbox As Boolean,
                                        bboxMinX As Double,
                                        bboxMinY As Double,
                                        bboxMaxX As Double,
                                        bboxMaxY As Double,
                                        result As DftDimensionsAnalysisResult)
        result.TotalDimensions += 1

        Dim rangeValue = ReadRange(dimObj, result)
        Dim rangeValid As Boolean = rangeValue.Valid AndAlso (Math.Abs(rangeValue.MaxX - rangeValue.MinX) > 0.000001R OrElse Math.Abs(rangeValue.MaxY - rangeValue.MinY) > 0.000001R)
        If Not rangeValid Then result.RangeInvalid += 1

        Dim relatedCountProbe = ProbeGetRelatedCount(dimObj, result)
        Dim relatedCount As Integer = 0
        Integer.TryParse(relatedCountProbe.ValueText, relatedCount)
        If relatedCount > 0 Then result.ConnectedLikely += 1 Else result.FloatingSuspect += 1

        Dim relatedObjectsText As String = ProbeRelatedObjects(dimObj, relatedCount, result)
        Dim dimType = ProbeProperty(dimObj, "Type", result)
        Dim style = ProbeStyleName(dimObj, result)
        Dim trackDistance = ProbeProperty(dimObj, "TrackDistance", result, pendingSdk:=True)
        Dim absTrackDistance = ProbeProperty(dimObj, "AbsoluteTrackDistance", result, pendingSdk:=True)
        Dim trackAngle = ProbeProperty(dimObj, "TrackAngle", result, pendingSdk:=True)
        Dim measurementAxisEx = ProbeProperty(dimObj, "MeasurementAxisEx", result, pendingSdk:=True)
        Dim measurementAxisDirection = ProbeProperty(dimObj, "MeasurementAxisDirection", result, pendingSdk:=True)
        Dim measureLineDirection = ProbeProperty(dimObj, "MeasureLineDirection", result, pendingSdk:=True)
        Dim projectionLineAngle1 = ProbeProperty(dimObj, "ProjectionLineAngle1", result, pendingSdk:=True)
        Dim projectionLineAngle2 = ProbeProperty(dimObj, "ProjectionLineAngle2", result, pendingSdk:=True)
        Dim projectionLineDirection = ProbeProperty(dimObj, "ProjectionLineDirection", result, pendingSdk:=True)
        Dim visibleText = ProbeProperty(dimObj, "DisplayValue", result)
        Dim prefix = ProbeProperty(dimObj, "Prefix", result)
        Dim suffix = ProbeProperty(dimObj, "Suffix", result)
        Dim superfix = ProbeProperty(dimObj, "Superfix", result, pendingSdk:=True)
        Dim subfix = ProbeProperty(dimObj, "Subfix", result, pendingSdk:=True)
        Dim valueExProbe = ProbeGetValueEx(dimObj, result)
        Dim valueProbe = ProbeProperty(dimObj, "Value", result)
        Dim layerProbe = ProbeLayerName(dimObj, result)

        Dim classifications As New List(Of String)()
        If relatedCount > 0 Then
            classifications.Add("CONNECTED_LIKELY")
            classifications.Add("RELATED_OBJECTS_FOUND")
        Else
            classifications.Add("FLOATING_SUSPECT")
            classifications.Add("RELATED_OBJECTS_NONE")
        End If
        If rangeValid Then classifications.Add("RANGE_VALID") Else classifications.Add("RANGE_INVALID")
        If hasSheetViewBbox AndAlso rangeValid Then
            Dim dMinX As Double = Math.Min(rangeValue.MinX, rangeValue.MaxX)
            Dim dMaxX As Double = Math.Max(rangeValue.MinX, rangeValue.MaxX)
            Dim dMinY As Double = Math.Min(rangeValue.MinY, rangeValue.MaxY)
            Dim dMaxY As Double = Math.Max(rangeValue.MinY, rangeValue.MaxY)
            Dim inside As Boolean = dMinX >= bboxMinX AndAlso dMaxX <= bboxMaxX AndAlso dMinY >= bboxMinY AndAlso dMaxY <= bboxMaxY
            If inside Then
                classifications.Add("INSIDE_VIEW_BBOX")
                result.InsideViewBbox += 1
            Else
                If dMaxY > bboxMaxY Then classifications.Add("OUTSIDE_TOP")
                If dMinY < bboxMinY Then classifications.Add("OUTSIDE_BOTTOM")
                If dMinX < bboxMinX Then classifications.Add("OUTSIDE_LEFT")
                If dMaxX > bboxMaxX Then classifications.Add("OUTSIDE_RIGHT")
                If dMinX <= bboxMaxX AndAlso dMaxX >= bboxMinX AndAlso dMinY <= bboxMaxY AndAlso dMaxY >= bboxMinY Then
                    classifications.Add("TOUCHING_VIEW_BBOX")
                End If
                result.OutsideViewBbox += 1
            End If
        End If
        Dim trackValue As Double = 0R
        If Double.TryParse(trackDistance.ValueText, NumberStyles.Any, CultureInfo.InvariantCulture, trackValue) AndAlso Math.Abs(trackValue) <= 0.000001R Then
            classifications.Add("TRACKDISTANCE_ZERO_OR_SMALL")
        ElseIf trackDistance.Status = "OK" Then
            classifications.Add("TRACKDISTANCE_REASONABLE")
        End If
        If projectionLineAngle1.Status = "OK" OrElse projectionLineAngle2.Status = "OK" Then classifications.Add("PROJECTION_ANGLE_AVAILABLE")
        If trackDistance.Status = "ERROR_COM" OrElse measurementAxisEx.Status = "ERROR_COM" OrElse projectionLineDirection.Status = "ERROR_COM" Then classifications.Add("SDK_PROPERTY_ERROR")
        If classifications.Count = 0 Then classifications.Add("UNKNOWN")

        sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
            "[ANALYSIS][DIMENSION] Hoja={0} Dimension indice={1} Type={2} Style={3} Range={4} TrackDistance={5} AbsoluteTrackDistance={6} TrackAngle={7} MeasurementAxisEx={8} MeasurementAxisDirection={9} MeasureLineDirection={10} ProjectionLineAngle1={11} ProjectionLineAngle2={12} ProjectionLineDirection={13} TextoVisible={14} Prefix={15} Suffix={16} Superfix={17} Subfix={18} GetValueEx={19} Value={20} Layer={21} RelatedCount={22} RelatedObjects={23} Clasificacion={24}",
            sheetName, index,
            ProbeText(dimType), ProbeText(style), RangeText(rangeValue),
            ProbeText(trackDistance), ProbeText(absTrackDistance), ProbeText(trackAngle), ProbeText(measurementAxisEx),
            ProbeText(measurementAxisDirection), ProbeText(measureLineDirection), ProbeText(projectionLineAngle1),
            ProbeText(projectionLineAngle2), ProbeText(projectionLineDirection), ProbeText(visibleText), ProbeText(prefix),
            ProbeText(suffix), ProbeText(superfix), ProbeText(subfix), ProbeText(valueExProbe), ProbeText(valueProbe), ProbeText(layerProbe),
            ProbeText(relatedCountProbe), relatedObjectsText, String.Join("|", classifications.ToArray())))
    End Sub

    Private Shared Function ProbeGetValueEx(dimObj As Object, result As DftDimensionsAnalysisResult) As PropertyProbeResult
        Dim p As New PropertyProbeResult With {.Name = "GetValueEx", .Status = "NO_DISPONIBLE"}
        Try
            Dim value As Object = CallByName(dimObj, "GetValueEx", CallType.Method)
            p.Status = "OK"
            p.ValueText = SafeString(value)
        Catch ex As Exception
            p.Status = "PENDIENTE_SDK"
            p.ErrorText = ex.Message
            result.SdkPendings += 1
        End Try
        Return p
    End Function

    Private Shared Function ProbeProperty(obj As Object, propertyName As String, result As DftDimensionsAnalysisResult, Optional pendingSdk As Boolean = False) As PropertyProbeResult
        Dim probe As New PropertyProbeResult With {.Name = propertyName, .Status = "NO_DISPONIBLE"}
        Try
            Dim value As Object = CallByName(obj, propertyName, CallType.Get)
            probe.Status = "OK"
            probe.ValueText = SafeString(value)
            If String.IsNullOrWhiteSpace(probe.ValueText) Then probe.ValueText = "(vacio)"
            Return probe
        Catch ex As COMException
            probe.Status = "ERROR_COM"
            probe.ErrorText = "HRESULT=" & ex.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) & " " & ex.Message
            result.ComErrors += 1
        Catch ex As Exception
            If pendingSdk Then
                probe.Status = "PENDIENTE_SDK"
                result.SdkPendings += 1
            Else
                probe.Status = "NO_DISPONIBLE"
            End If
            probe.ErrorText = ex.Message
        End Try
        Return probe
    End Function

    Private Shared Function ProbeStyleName(dimObj As Object, result As DftDimensionsAnalysisResult) As PropertyProbeResult
        Dim p As New PropertyProbeResult With {.Name = "Style", .Status = "NO_DISPONIBLE"}
        Try
            Dim st As Object = CallByName(dimObj, "Style", CallType.Get)
            If st Is Nothing Then Return p
            p.Status = "OK"
            p.ValueText = FirstNonEmpty(SafeString(CallByNameSafe(st, "Name")), TypeName(st))
            Return p
        Catch ex As Exception
            p.Status = "ERROR_COM"
            p.ErrorText = ex.Message
            result.ComErrors += 1
            Return p
        End Try
    End Function

    Private Shared Function ProbeLayerName(obj As Object, result As DftDimensionsAnalysisResult) As PropertyProbeResult
        Dim p As New PropertyProbeResult With {.Name = "Layer", .Status = "NO_DISPONIBLE"}
        Try
            Dim layerObj As Object = CallByName(obj, "Layer", CallType.Get)
            If layerObj Is Nothing Then Return p
            p.Status = "OK"
            p.ValueText = FirstNonEmpty(SafeString(CallByNameSafe(layerObj, "Name")), TypeName(layerObj))
        Catch ex As Exception
            p.Status = "ERROR_COM"
            p.ErrorText = ex.Message
            result.ComErrors += 1
        End Try
        Return p
    End Function

    Private Shared Function ProbeGetRelatedCount(dimObj As Object, result As DftDimensionsAnalysisResult) As PropertyProbeResult
        Dim p As New PropertyProbeResult With {.Name = "GetRelatedCount", .Status = "NO_DISPONIBLE", .ValueText = "0"}
        Try
            Dim count As Integer = 0
            If TypeOf dimObj Is Dimension Then
                CType(dimObj, Dimension).GetRelatedCount(count)
            Else
                Dim args As Object() = {count}
                dimObj.GetType().InvokeMember("GetRelatedCount", System.Reflection.BindingFlags.InvokeMethod, Nothing, dimObj, args)
                count = Convert.ToInt32(args(0), CultureInfo.InvariantCulture)
            End If
            p.Status = "OK"
            p.ValueText = count.ToString(CultureInfo.InvariantCulture)
        Catch ex As Exception
            p.Status = "ERROR_COM"
            p.ErrorText = ex.Message
            result.ComErrors += 1
        End Try
        Return p
    End Function

    Private Shared Function ProbeRelatedObjects(dimObj As Object, relatedCount As Integer, result As DftDimensionsAnalysisResult) As String
        If relatedCount <= 0 Then Return "NONE"
        Dim items As New List(Of String)()
        For i As Integer = 0 To Math.Min(relatedCount - 1, 10)
            Try
                Dim graphicObj As Object = Nothing
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                Dim kp As Boolean = False
                If TypeOf dimObj Is Dimension Then
                    CType(dimObj, Dimension).GetRelated(i, graphicObj, x, y, z, kp)
                Else
                    Dim args As Object() = {i, graphicObj, x, y, z, kp}
                    dimObj.GetType().InvokeMember("GetRelated", System.Reflection.BindingFlags.InvokeMethod, Nothing, dimObj, args)
                    graphicObj = args(1) : x = CDbl(args(2)) : y = CDbl(args(3)) : z = CDbl(args(4)) : kp = CBool(args(5))
                End If
                items.Add(String.Format(CultureInfo.InvariantCulture,
                    "{0}:{1}:kp={2}:pt=({3:0.######},{4:0.######},{5:0.######})",
                    i, If(graphicObj Is Nothing, "Nothing", TypeName(graphicObj)), kp, x, y, z))
            Catch ex As Exception
                items.Add(i.ToString(CultureInfo.InvariantCulture) & ":ERROR_COM:" & OneLine(ex.Message))
                result.ComErrors += 1
            End Try
        Next
        Return String.Join(";", items.ToArray())
    End Function

    Private Shared Function ReadKeypoints(entity As Object, dv As Object, keypointProbe As PropertyProbeResult, result As DftDimensionsAnalysisResult, convertToSheet As Boolean) As String
        If keypointProbe.Status <> "OK" Then Return keypointProbe.Status
        Dim count As Integer = 0
        If Not Integer.TryParse(keypointProbe.ValueText, count) OrElse count <= 0 Then Return "NO_DISPONIBLE"
        Dim points As New List(Of String)()
        For k As Integer = 0 To Math.Min(count - 1, 8)
            Try
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                Dim kpType As Object = Nothing
                Dim handleType As Integer = 0
                If Not TryGetEntityKeyPoint(entity, k, x, y, z, kpType, handleType) Then
                    points.Add(k.ToString(CultureInfo.InvariantCulture) & ":ERROR_COM:keypoint_signature")
                    result.ComErrors += 1
                    Continue For
                End If

                If Not convertToSheet Then
                    points.Add(String.Format(CultureInfo.InvariantCulture, "{0}:raw({1:0.######},{2:0.######},{3:0.######}) kpType={4} handleType={5}", k, x, y, z, SafeString(kpType), handleType))
                    Continue For
                End If

                Dim sx As Double = 0R, sy As Double = 0R
                Dim status As String = "NO_DISPONIBLE"
                If SdkDrawingViewCoordinateTransform.TryViewToSheet(dv, x, y, sx, sy) Then
                    status = "OK"
                End If
                points.Add(String.Format(CultureInfo.InvariantCulture, "{0}:sheet({1:0.######},{2:0.######}) status={3}", k, sx, sy, status))
            Catch ex As Exception
                points.Add(k.ToString(CultureInfo.InvariantCulture) & ":ERROR_COM:" & OneLine(ex.Message))
                result.ComErrors += 1
            End Try
        Next
        Return String.Join("|", points.ToArray())
    End Function

    Private Shared Function TryGetEntityKeyPoint(entity As Object,
                                                 index As Integer,
                                                 ByRef x As Double,
                                                 ByRef y As Double,
                                                 ByRef z As Double,
                                                 ByRef kpType As Object,
                                                 ByRef handleType As Integer) As Boolean
        x = 0R : y = 0R : z = 0R : kpType = Nothing : handleType = 0
        If entity Is Nothing Then Return False
        Try
            entity.GetKeyPoint(index, x, y, z, kpType, handleType)
            Return True
        Catch
            Try
                CallByName(entity, "GetKeyPoint", CallType.Method, index, x, y, z, kpType, handleType)
                Return True
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function ProbeReferenceKey(entity As Object, result As DftDimensionsAnalysisResult) As String
        Try
            Dim fullName As String = ""
            Dim referenceKey() As Byte = Nothing
            Dim keySize As Long = 0
            CallByName(entity, "GetReferenceKey", CallType.Method, fullName, referenceKey, keySize)
            Dim keyText As String = If(referenceKey Is Nothing OrElse keySize <= 0, "(vacio)", referenceKey.Length.ToString(CultureInfo.InvariantCulture) & " bytes")
            Return "OK:fullName=" & If(fullName, "") & ";keySize=" & keySize.ToString(CultureInfo.InvariantCulture) & ";key=" & keyText
        Catch ex As Exception
            result.SdkPendings += 1
            Return "PENDIENTE_SDK:" & OneLine(ex.Message)
        End Try
    End Function

    Private Shared Function ReadRawPoint(entityType As String, entity As Object, result As DftDimensionsAnalysisResult) As String
        Try
            Dim x As Double = 0R, y As Double = 0R
            If entityType = "DVLine2d" Then
                Dim x2 As Double = 0R, y2 As Double = 0R
                If TryGetLineEndpoints(entity, x, y, x2, y2) Then
                    Return String.Format(CultureInfo.InvariantCulture, "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})", x, y, x2, y2)
                End If
            ElseIf TryGetCenterPoint(entity, x, y) Then
                Return String.Format(CultureInfo.InvariantCulture, "({0:0.######},{1:0.######})", x, y)
            End If
            result.ComErrors += 1
            Return "ERROR_COM:endpoints_unavailable"
        Catch ex As Exception
            result.ComErrors += 1
            Return "ERROR_COM:" & OneLine(ex.Message)
        End Try
    End Function

    Private Shared Function TryGetLineEndpoints(lineObj As Object, ByRef x1 As Double, ByRef y1 As Double, ByRef x2 As Double, ByRef y2 As Double) As Boolean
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

    Private Shared Function TryGetCenterPoint(obj As Object, ByRef x As Double, ByRef y As Double) As Boolean
        x = 0R : y = 0R
        If obj Is Nothing Then Return False
        Try
            obj.GetCenterPoint(x, y)
            Return True
        Catch
            Try
                CallByName(obj, "GetCenterPoint", CallType.Method, x, y)
                Return True
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function ConvertRawPointToSheet(rawText As String, dv As Object, result As DftDimensionsAnalysisResult) As String
        Try
            If String.IsNullOrWhiteSpace(rawText) OrElse rawText.StartsWith("ERROR_COM", StringComparison.OrdinalIgnoreCase) Then Return "NO_DISPONIBLE"
            Dim cleaned As String = rawText.Trim().Trim("("c).Trim(")"c)
            Dim parts = cleaned.Split(","c)
            If parts.Length <> 2 Then Return "NO_DISPONIBLE"
            Dim x As Double = Double.Parse(parts(0), CultureInfo.InvariantCulture)
            Dim y As Double = Double.Parse(parts(1), CultureInfo.InvariantCulture)
            Dim sx As Double = 0R, sy As Double = 0R
            If SdkDrawingViewCoordinateTransform.TryViewToSheet(dv, x, y, sx, sy) Then
                Return String.Format(CultureInfo.InvariantCulture, "({0:0.######},{1:0.######})", sx, sy)
            End If
            Return "NO_DISPONIBLE"
        Catch
            result.ComErrors += 1
            Return "ERROR_COM"
        End Try
    End Function

    Private Shared Function ProbeMethodResult(obj As Object, methodName As String, result As DftDimensionsAnalysisResult, Optional pendingSdk As Boolean = False, Optional isProperty As Boolean = False) As String
        Try
            Dim value As Object
            If isProperty Then
                value = CallByName(obj, methodName, CallType.Get)
            Else
                value = CallByName(obj, methodName, CallType.Method)
            End If
            Return "OK:" & SafeString(value)
        Catch ex As Exception
            If pendingSdk Then
                result.SdkPendings += 1
                Return "PENDIENTE_SDK:" & OneLine(ex.Message)
            End If
            result.ComErrors += 1
            Return "ERROR_COM:" & OneLine(ex.Message)
        End Try
    End Function

    Private Structure RangeInfo
        Public MinX As Double
        Public MinY As Double
        Public MaxX As Double
        Public MaxY As Double
        Public Valid As Boolean
    End Structure

    Private Shared Function ReadRangeFromGeometryOrObject(obj As Object, geom As DrawingViewGeometryInfo, result As DftDimensionsAnalysisResult) As RangeInfo
        If geom IsNot Nothing Then
            Return New RangeInfo With {
                .MinX = geom.MinX,
                .MinY = geom.MinY,
                .MaxX = geom.MaxX,
                .MaxY = geom.MaxY,
                .Valid = True
            }
        End If
        Return ReadRange(obj, result)
    End Function

    Private Shared Function ReadRange(obj As Object, result As DftDimensionsAnalysisResult) As RangeInfo
        Dim r As New RangeInfo With {.Valid = False}
        If obj Is Nothing Then Return r

        Dim minX As Double = 0R, minY As Double = 0R, maxX As Double = 0R, maxY As Double = 0R
        If DrawingViewGeometryExtractor.TryReadViewRangeForLab(obj, Nothing, minX, minY, maxX, maxY, Nothing) Then
            r.MinX = minX : r.MinY = minY : r.MaxX = maxX : r.MaxY = maxY : r.Valid = True
            Return r
        End If

        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            obj.Range(x1, y1, x2, y2)
            r.MinX = Math.Min(x1, x2) : r.MinY = Math.Min(y1, y2)
            r.MaxX = Math.Max(x1, x2) : r.MaxY = Math.Max(y1, y2) : r.Valid = True
        Catch
            Try
                Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
                CallByName(obj, "Range", CallType.Method, x1, y1, x2, y2)
                r.MinX = Math.Min(x1, x2) : r.MinY = Math.Min(y1, y2)
                r.MaxX = Math.Max(x1, x2) : r.MaxY = Math.Max(y1, y2) : r.Valid = True
            Catch ex As Exception
                result.ComErrors += 1
            End Try
        End Try
        Return r
    End Function

    Private Shared Function RangeText(r As RangeInfo) As String
        If Not r.Valid Then Return "NO_DISPONIBLE"
        Return String.Format(CultureInfo.InvariantCulture, "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})", r.MinX, r.MinY, r.MaxX, r.MaxY)
    End Function

    Private Shared Function EstimateViewKind(viewName As String, drawingViewType As String) As String
        Dim n As String = If(viewName, "").ToLowerInvariant()
        Dim t As String = If(drawingViewType, "").ToLowerInvariant()
        If n.Contains("iso") OrElse t.Contains("isometric") OrElse t = "2" Then Return "ISOMETRIC"
        If n.Contains("flat") OrElse n.Contains("desarrollo") Then Return "FLAT_OR_DEVELOPMENT"
        If n.Contains("detail") OrElse n.Contains("detalle") Then Return "DETAIL"
        If t.Contains("ortho") OrElse t.Contains("principal") OrElse t.Contains("front") Then Return "ORTHOGRAPHIC"
        Return "UNKNOWN"
    End Function

    Private Shared Function InferGeometryOrientation(entityType As String, entity As Object) As String
        If entityType = "DVArc2d" Then Return "arco"
        If entityType = "DVCircle2d" Then Return "circulo"
        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            If Not TryGetLineEndpoints(entity, x1, y1, x2, y2) Then Return "NO_DISPONIBLE"
            If Math.Abs(y2 - y1) <= 0.000001R Then Return "horizontal"
            If Math.Abs(x2 - x1) <= 0.000001R Then Return "vertical"
            Return "inclinada"
        Catch
            Return "NO_DISPONIBLE"
        End Try
    End Function

    Private Shared Function ShouldSkipSheet(sheetName As String) As Boolean
        If String.IsNullOrWhiteSpace(sheetName) Then Return False
        Dim n = sheetName.Trim().ToLowerInvariant()
        Return n = "2d model" OrElse
               n = "hoja a4" OrElse n = "hoja a4v" OrElse
               n = "hoja a3" OrElse n = "hoja a3v" OrElse
               n = "a2_hz" OrElse n = "a2_v" OrElse
               n = "a1_hz" OrElse n = "a1_v"
    End Function

    Private Shared Sub ActivateSheet(sheet As Object)
        If sheet Is Nothing Then Return
        Try
            CallByName(sheet, "Activate", CallType.Method)
        Catch
        End Try
    End Sub

    Private Shared Function ProbeInteger(obj As Object, propertyName As String, result As DftDimensionsAnalysisResult, Optional pendingSdk As Boolean = False) As PropertyProbeResult
        Dim p = ProbeProperty(obj, propertyName, result, pendingSdk)
        If p.Status = "OK" Then
            Dim v As Integer = 0
            If Integer.TryParse(p.ValueText, NumberStyles.Any, CultureInfo.InvariantCulture, v) Then
                p.ValueText = v.ToString(CultureInfo.InvariantCulture)
            End If
        End If
        Return p
    End Function

    Private Shared Function ProbeText(probe As PropertyProbeResult) As String
        If probe Is Nothing Then Return "NO_DISPONIBLE"
        If probe.Status = "OK" Then Return "OK:" & probe.ValueText
        If String.IsNullOrWhiteSpace(probe.ErrorText) Then Return probe.Status
        Return probe.Status & ":" & OneLine(probe.ErrorText)
    End Function

    Private Shared Function ProbeStatus(obj As Object) As String
        If obj Is Nothing Then Return "NO_DISPONIBLE"
        Return "OK"
    End Function

    Private Shared Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return CInt(CallByName(collection, "Count", CallType.Get))
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function SafeItem(collection As Object, index As Integer) As Object
        If collection Is Nothing Then Return Nothing
        Try
            Return CallByName(collection, "Item", CallType.Method, index)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function CallByNameSafe(obj As Object, member As String) As Object
        Try
            Return CallByName(obj, member, CallType.Get)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function SafeString(value As Object) As String
        If value Is Nothing Then Return ""
        Try
            Return Convert.ToString(value, CultureInfo.InvariantCulture)
        Catch
            Return ""
        End Try
    End Function

    Private Shared Function FirstNonEmpty(ParamArray values() As String) As String
        If values Is Nothing Then Return ""
        For Each value In values
            If Not String.IsNullOrWhiteSpace(value) Then Return value
        Next
        Return ""
    End Function

    Private Shared Function OneLine(text As String) As String
        Return If(text, "").Replace(vbCr, " ").Replace(vbLf, " ").Trim()
    End Function

    Private Shared Sub TryReleaseCom(obj As Object)
        If obj Is Nothing Then Return
        Try
            If Marshal.IsComObject(obj) Then Marshal.ReleaseComObject(obj)
        Catch
        End Try
    End Sub

    Private Shared Sub Log(logger As AppLogger, message As String)
        If logger Is Nothing Then Return
        logger.Log(message)
    End Sub

    Public Structure DftRangeInfo
        Public MinX As Double
        Public MinY As Double
        Public MaxX As Double
        Public MaxY As Double
        Public Valid As Boolean
    End Structure

    Public Shared Function CallByNameSafePublic(obj As Object, member As String) As Object
        Return CallByNameSafe(obj, member)
    End Function

    Public Shared Function SafeCountPublic(collection As Object) As Integer
        Return SafeCount(collection)
    End Function

    Public Shared Function SafeItemPublic(collection As Object, index As Integer) As Object
        Return SafeItem(collection, index)
    End Function

    Public Shared Function SafeStringPublic(value As Object) As String
        Return SafeString(value)
    End Function

    Public Shared Function FirstNonEmptyPublic(ParamArray values() As String) As String
        Return FirstNonEmpty(values)
    End Function

    Public Shared Function OneLinePublic(text As String) As String
        Return OneLine(text)
    End Function

    Public Shared Function ShouldSkipSheetPublic(sheetName As String) As Boolean
        Return ShouldSkipSheet(sheetName)
    End Function

    Public Shared Sub ActivateSheetPublic(sheet As Object)
        ActivateSheet(sheet)
    End Sub

    Public Shared Function EstimateViewKindPublic(viewName As String, drawingViewType As String) As String
        Return EstimateViewKind(viewName, drawingViewType)
    End Function

    Public Shared Function ReadRangePublic(obj As Object, geom As DrawingViewGeometryInfo, result As DftDimensionsAnalysisResult) As DftRangeInfo
        Dim r = ReadRangeFromGeometryOrObject(obj, geom, result)
        Return New DftRangeInfo With {.MinX = r.MinX, .MinY = r.MinY, .MaxX = r.MaxX, .MaxY = r.MaxY, .Valid = r.Valid}
    End Function

    Public Shared Function RangeTextPublic(r As DftRangeInfo) As String
        Return RangeText(New RangeInfo With {.MinX = r.MinX, .MinY = r.MinY, .MaxX = r.MaxX, .MaxY = r.MaxY, .Valid = r.Valid})
    End Function

    Public Shared Function ProbePropertyPublic(obj As Object, propertyName As String, result As DftDimensionsAnalysisResult, Optional pendingSdk As Boolean = False) As PropertyProbeResult
        Return ProbeProperty(obj, propertyName, result, pendingSdk)
    End Function

    Public Shared Function ProbeStyleNamePublic(dimObj As Object, result As DftDimensionsAnalysisResult) As PropertyProbeResult
        Return ProbeStyleName(dimObj, result)
    End Function

    Public Shared Function ProbeLayerNamePublic(obj As Object, result As DftDimensionsAnalysisResult) As PropertyProbeResult
        Return ProbeLayerName(obj, result)
    End Function

    Public Shared Function ProbeGetRelatedCountPublic(dimObj As Object, result As DftDimensionsAnalysisResult) As PropertyProbeResult
        Return ProbeGetRelatedCount(dimObj, result)
    End Function

    Public Shared Function ProbeTextPublic(probe As PropertyProbeResult) As String
        Return ProbeText(probe)
    End Function

    Public Shared Function ProbeReferenceKeyPublic(entity As Object, result As DftDimensionsAnalysisResult) As String
        Return ProbeReferenceKey(entity, result)
    End Function

    Public Shared Function ProbeReferencePropertyPublic(entity As Object, result As DftDimensionsAnalysisResult) As String
        Try
            Dim refObj As Object = CallByNameSafe(entity, "Reference")
            If refObj Is Nothing Then Return "NO_DISPONIBLE"
            Return "OK:" & FirstNonEmpty(SafeString(CallByNameSafe(refObj, "Name")), TypeName(refObj))
        Catch ex As Exception
            result.SdkPendings += 1
            Return "PENDIENTE_SDK:" & OneLine(ex.Message)
        End Try
    End Function

    Public Shared Function ProbeRelatedObjectsDetailedPublic(dimObj As Object,
                                                             relatedCount As Integer,
                                                             result As DftDimensionsAnalysisResult,
                                                             snap As DimensionDiagnosticSnapshot) As RelatedObjectsProbeResult
        Dim output As New RelatedObjectsProbeResult With {.Text = "NONE"}
        If relatedCount <= 0 Then Return output
        Dim items As New List(Of String)()
        Dim getRelatedFailed As Boolean = False
        Dim relatedInvalid As Boolean = False
        For i As Integer = 0 To Math.Min(relatedCount - 1, 10)
            Try
                Dim graphicObj As Object = Nothing
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                Dim kp As Boolean = False
                If TypeOf dimObj Is Dimension Then
                    CType(dimObj, Dimension).GetRelated(i, graphicObj, x, y, z, kp)
                Else
                    Dim args As Object() = {i, graphicObj, x, y, z, kp}
                    dimObj.GetType().InvokeMember("GetRelated", Reflection.BindingFlags.InvokeMethod, Nothing, dimObj, args)
                    graphicObj = args(1) : x = CDbl(args(2)) : y = CDbl(args(3)) : z = CDbl(args(4)) : kp = CBool(args(5))
                End If
                Dim comType = If(graphicObj Is Nothing, "Nothing", TypeName(graphicObj))
                Dim entityKind = InferRelatedEntityKind(comType)
                If graphicObj Is Nothing Then relatedInvalid = True
                snap.RelatedObjects.Add(New DimensionRelatedSnapshot With {
                    .Index = i, .ComType = comType, .EntityKind = entityKind, .IsValid = graphicObj IsNot Nothing,
                    .PointX = x, .PointY = y, .PointZ = z, .IsKeyPoint = kp
                })
                items.Add(String.Format(CultureInfo.InvariantCulture,
                    "{0}:{1}:{2}:kp={3}:pt=({4:0.######},{5:0.######},{6:0.######})",
                    i, comType, entityKind, kp, x, y, z))
            Catch ex As Exception
                getRelatedFailed = True
                items.Add(i.ToString(CultureInfo.InvariantCulture) & ":GETRELATED_ERROR:" & OneLine(ex.Message))
                result.ComErrors += 1
            End Try
        Next
        output.Text = String.Join(";", items.ToArray())
        output.GetRelatedFailed = getRelatedFailed
        output.RelatedInvalid = relatedInvalid
        Return output
    End Function

    Private Shared Function InferRelatedEntityKind(comType As String) As String
        Dim t = If(comType, "").ToLowerInvariant()
        If t.Contains("dvline2d") Then Return "DVLine2d"
        If t.Contains("dvarc2d") Then Return "DVArc2d"
        If t.Contains("dvcircle2d") Then Return "DVCircle2d"
        If t = "nothing" Then Return "INVALID"
        Return "OTHER"
    End Function

    Public Shared Sub AnalyzeGeometryCollectionPublic(sb As StringBuilder,
                                                        dv As Object,
                                                        viewName As String,
                                                        entityType As String,
                                                        collectionName As String,
                                                        result As DftDimensionsAnalysisResult,
                                                        tag As String)
        Dim col As Object = CallByNameSafe(dv, collectionName)
        Dim count As Integer = SafeCount(col)
        For i As Integer = 1 To count
            Dim entity As Object = SafeItem(col, i)
            If entity Is Nothing Then Continue For
            Dim entityRange = ReadRange(entity, result)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "{0} Vista={1} Tipo={2} Indice={3} Range={4} ReferenceKey={5} Reference={6}",
                tag, viewName, entityType, i, RangeText(entityRange), ProbeReferenceKey(entity, result), ProbeReferencePropertyPublic(entity, result)))
        Next
    End Sub

End Class
