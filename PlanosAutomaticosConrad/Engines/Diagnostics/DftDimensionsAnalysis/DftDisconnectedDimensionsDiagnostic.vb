Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport
Imports PlanosAutomaticosConrad.SdkMethodTests

Public NotInheritable Class DftDisconnectedDimensionsDiagnostic
    Private Sub New()
    End Sub

    Public Shared Sub BuildDisconnectedAnalysis(sb As StringBuilder, draft As DraftDocument, app As Object, result As DftDimensionsAnalysisResult, logger As AppLogger)
        BuildModelLinksSection(sb, draft, result)
        BuildAnnotationTrackerSection(sb, draft, result)

        Dim sheets As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "Sheets")
        Dim sheetCount As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(sheets)
        result.TotalSheets = sheetCount
        Dim suspiciousDimensions As New List(Of DimensionDiagnosticSnapshot)()
        Dim viewsBySheet As New Dictionary(Of String, List(Of ViewDiagnosticSnapshot))(StringComparer.OrdinalIgnoreCase)

        sb.AppendLine("[SHEETS]")
        For si As Integer = 1 To sheetCount
            Dim sheet As Object = DftDimensionsAnalysisRunner.SafeItemPublic(sheets, si)
            If sheet Is Nothing Then Continue For
            Dim sheetName As String = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Name")),
                "Sheet_" & si.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("[DETACHED][SHEET] Indice hoja=" & si.ToString(CultureInfo.InvariantCulture) & " Nombre hoja=" & sheetName)
        Next
        sb.AppendLine()

        sb.AppendLine("[DRAWINGVIEWS]")
        sb.AppendLine("[GEOMETRY_DV]")
        sb.AppendLine("[DIMENSIONS]")

        For si As Integer = 1 To sheetCount
            Dim sheet As Object = DftDimensionsAnalysisRunner.SafeItemPublic(sheets, si)
            If sheet Is Nothing Then Continue For
            AnalyzeDisconnectedSheet(sb, sheet, si, draft, result, logger, viewsBySheet, suspiciousDimensions)
        Next

        For Each dimSnap In suspiciousDimensions
            Dim viewList As List(Of ViewDiagnosticSnapshot) = Nothing
            If Not viewsBySheet.TryGetValue(dimSnap.SheetName, viewList) OrElse viewList Is Nothing Then Continue For
            Dim inferred = viewList.FirstOrDefault(Function(v) String.Equals(v.ViewName, dimSnap.InferredViewName, StringComparison.OrdinalIgnoreCase))
            If inferred Is Nothing Then inferred = DftDisconnectedDimensionsMatcher.InferViewForDimension(dimSnap, viewList)
            If inferred IsNot Nothing Then
                DftDisconnectedDimensionsMatcher.BuildCandidates(dimSnap, inferred)
                DftDisconnectedDimensionsMatcher.RankCandidates(dimSnap)
                dimSnap.MatchClassification = DftDisconnectedDimensionsMatcher.ClassifyCandidates(dimSnap)
                dimSnap.SuggestedRecreateMethod = DftDisconnectedDimensionsMatcher.SuggestRecreateMethod(dimSnap.DimType)
                IncrementCandidateCounters(result, dimSnap.MatchClassification)
            Else
                dimSnap.MatchClassification = "NO_SAFE_MATCH"
                result.CandidatesNoSafeMatch += 1
            End If
        Next

        sb.AppendLine()
        sb.AppendLine("[RECONNECTION_CANDIDATES]")
        WriteReconnectionCandidates(sb, suspiciousDimensions)

        sb.AppendLine()
        sb.AppendLine("[SUMMARY]")
        WriteDisconnectedSummary(sb, result)
    End Sub

    Private Shared Sub BuildModelLinksSection(sb As StringBuilder, draft As DraftDocument, result As DftDimensionsAnalysisResult)
        sb.AppendLine("[MODEL_LINKS]")
        Try
            Dim modelLinks As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "ModelLinks")
            Dim count As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(modelLinks)
            sb.AppendLine("[DETACHED][MODEL_LINK] Total=" & count.ToString(CultureInfo.InvariantCulture))
            For i As Integer = 1 To count
                Dim link As Object = DftDimensionsAnalysisRunner.SafeItemPublic(modelLinks, i)
                If link Is Nothing Then Continue For
                Dim modelDocText As String = "NO_DISPONIBLE"
                Dim outOfDateText As String = "NO_DISPONIBLE"
                Try
                    Dim modelDoc As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(link, "ModelDocument")
                    modelDocText = If(modelDoc Is Nothing, "Nothing", DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                        DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(modelDoc, "FullName")), TypeName(modelDoc)))
                Catch ex As Exception
                    modelDocText = "ERROR_COM:" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message)
                    result.ComErrors += 1
                End Try
                Try
                    outOfDateText = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(link, "ModelOutOfDate"))
                Catch ex As Exception
                    outOfDateText = "PENDIENTE_SDK:" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message)
                    result.SdkPendings += 1
                End Try
                sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                    "[DETACHED][MODEL_LINK] Indice={0} ModelDocument={1} ModelOutOfDate={2}",
                    i, modelDocText, outOfDateText))
            Next
        Catch ex As Exception
            sb.AppendLine("[DETACHED][COM_ERROR] ModelLinks fase=MODEL_LINKS mensaje=" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message))
            result.ComErrors += 1
        End Try
        sb.AppendLine()
    End Sub

    Private Shared Sub BuildAnnotationTrackerSection(sb As StringBuilder, draft As DraftDocument, result As DftDimensionsAnalysisResult)
        sb.AppendLine("[ANNOTATION_TRACKER]")
        Try
            Dim stats As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "AnnotationTrackerStatistics")
            If stats Is Nothing Then
                sb.AppendLine("[DETACHED][SDK_PENDING] AnnotationTrackerStatistics=Nothing")
                result.SdkPendings += 1
            Else
                sb.AppendLine("[DETACHED][ANNOTATION_TRACKER] Tipo=" & TypeName(stats))
                For Each propName In New String() {"OutOfDateAnnotations", "OutOfDateDimensions", "TotalAnnotations", "TotalDimensions"}
                    Try
                        Dim value = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(stats, propName))
                        sb.AppendLine("[DETACHED][ANNOTATION_TRACKER] " & propName & "=" & If(String.IsNullOrWhiteSpace(value), "NO_DISPONIBLE", value))
                    Catch ex As Exception
                        sb.AppendLine("[DETACHED][SDK_PENDING] " & propName & "=" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message))
                        result.SdkPendings += 1
                    End Try
                Next
            End If
        Catch ex As Exception
            sb.AppendLine("[DETACHED][COM_ERROR] AnnotationTrackerStatistics mensaje=" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message))
            result.ComErrors += 1
        End Try
        sb.AppendLine()
    End Sub

    Private Shared Sub AnalyzeDisconnectedSheet(sb As StringBuilder,
                                                sheet As Object,
                                                sheetIndex As Integer,
                                                draft As DraftDocument,
                                                result As DftDimensionsAnalysisResult,
                                                logger As AppLogger,
                                                viewsBySheet As Dictionary(Of String, List(Of ViewDiagnosticSnapshot)),
                                                suspiciousDimensions As List(Of DimensionDiagnosticSnapshot))
        Dim sheetName As String = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
            DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Name")),
            "Sheet_" & sheetIndex.ToString(CultureInfo.InvariantCulture))
        If DftDimensionsAnalysisRunner.ShouldSkipSheetPublic(sheetName) Then
            result.TotalSheetsSkipped += 1
            sb.AppendLine("[DETACHED][SHEET] Hoja=" & sheetName & " Estado=OMITIDA_PLANTILLA")
            Return
        End If

        DftDimensionsAnalysisRunner.ActivateSheetPublic(sheet)
        If Not viewsBySheet.ContainsKey(sheetName) Then viewsBySheet(sheetName) = New List(Of ViewDiagnosticSnapshot)()

        Dim views As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "DrawingViews")
        Dim viewCount As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(views)
        Dim hasSheetViewBbox As Boolean = False
        Dim bboxMinX As Double = 0R, bboxMinY As Double = 0R, bboxMaxX As Double = 0R, bboxMaxY As Double = 0R
        Dim viewSnapshots As New List(Of ViewDiagnosticSnapshot)()

        For vi As Integer = 1 To viewCount
            Dim dv As Object = DftDimensionsAnalysisRunner.SafeItemPublic(views, vi)
            If dv Is Nothing Then Continue For
            Dim snap = AnalyzeDisconnectedView(sb, sheetName, dv, vi, draft, result, logger, hasSheetViewBbox, bboxMinX, bboxMinY, bboxMaxX, bboxMaxY)
            If snap IsNot Nothing Then
                viewSnapshots.Add(snap)
                viewsBySheet(sheetName).Add(snap)
            End If
        Next

        Dim dims As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Dimensions")
        Dim dimCount As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
        For di As Integer = 1 To dimCount
            Dim dimObj As Object = DftDimensionsAnalysisRunner.SafeItemPublic(dims, di)
            If dimObj Is Nothing Then Continue For
            Dim dimSnap = AnalyzeDisconnectedDimension(sb, sheetName, dimObj, di, viewSnapshots, result)
            If dimSnap IsNot Nothing AndAlso Not String.Equals(dimSnap.PrimaryState, "CONNECTED_OK", StringComparison.OrdinalIgnoreCase) Then
                suspiciousDimensions.Add(dimSnap)
            End If
        Next
    End Sub

    Private Shared Function AnalyzeDisconnectedView(sb As StringBuilder,
                                                    sheetName As String,
                                                    dv As Object,
                                                    viewIndex As Integer,
                                                    draft As DraftDocument,
                                                    result As DftDimensionsAnalysisResult,
                                                    logger As AppLogger,
                                                    ByRef hasSheetViewBbox As Boolean,
                                                    ByRef bboxMinX As Double,
                                                    ByRef bboxMinY As Double,
                                                    ByRef bboxMaxX As Double,
                                                    ByRef bboxMaxY As Double) As ViewDiagnosticSnapshot
        result.TotalViews += 1
        Dim viewName As String = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
            DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "Name")),
            "View_" & viewIndex.ToString(CultureInfo.InvariantCulture))
        Dim viewTypeText As String = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "DrawingViewType"))
        Dim scaleText As String = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "ScaleFactor"))
        Dim geom As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(dv, logger)
        Dim viewRange = DftDimensionsAnalysisRunner.ReadRangePublic(dv, geom, result)
        Dim kind As String = DftDimensionsAnalysisRunner.EstimateViewKindPublic(viewName, viewTypeText)
        Dim isIso = (kind = "ISOMETRIC")
        If isIso Then result.TotalViewsIsometric += 1 Else result.TotalViewsOrthogonal += 1

        Dim modelLinkText As String = ProbeModelLinkInfo(dv, result)
        Dim modelDocText As String = "NO_DISPONIBLE"
        Dim modelOutOfDateText As String = "NO_DISPONIBLE"
        Try
            Dim ml As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "ModelLink")
            If ml IsNot Nothing Then
                Dim md As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(ml, "ModelDocument")
                modelDocText = If(md Is Nothing, "Nothing", DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                    DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(md, "FullName")), TypeName(md)))
                modelOutOfDateText = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(ml, "ModelOutOfDate"))
            End If
        Catch ex As Exception
            modelDocText = "ERROR_COM:" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message)
            result.ComErrors += 1
        End Try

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

        Dim nLines As Integer = If(geom Is Nothing, DftDimensionsAnalysisRunner.SafeCountPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "DVLines2d")), geom.Lines.Count)
        Dim nArcs As Integer = If(geom Is Nothing, DftDimensionsAnalysisRunner.SafeCountPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "DVArcs2d")), geom.Arcs.Count)
        Dim nCircles As Integer = If(geom Is Nothing, DftDimensionsAnalysisRunner.SafeCountPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "DVCircles2d")), geom.Circles.Count)
        result.TotalDvLines += nLines
        result.TotalDvArcs += nArcs
        result.TotalDvCircles += nCircles

        ProbeConnectedSelectSetDiagnostics(sb, draft, dv, viewName, result)

        sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
            "[DETACHED][VIEW] Hoja={0} Vista={1} Nombre={2} Tipo={3} ViewType={4} Escala={5} Range={6} ModelLink={7} ModelDocument={8} ModelOutOfDate={9} Clasificacion={10} DVLine2d={11} DVArc2d={12} DVCircle2d={13}",
            sheetName, viewIndex, viewName, kind, viewTypeText, scaleText, DftDimensionsAnalysisRunner.RangeTextPublic(viewRange),
            modelLinkText, modelDocText, modelOutOfDateText, kind, nLines, nArcs, nCircles))

        If geom IsNot Nothing Then
            LogDisconnectedExtractedGeometry(sb, dv, viewName, geom, result)
        Else
            DftDimensionsAnalysisRunner.AnalyzeGeometryCollectionPublic(sb, dv, viewName, "DVLine2d", "DVLines2d", result, "[DETACHED][DVLINE]")
            DftDimensionsAnalysisRunner.AnalyzeGeometryCollectionPublic(sb, dv, viewName, "DVArc2d", "DVArcs2d", result, "[DETACHED][DVARC]")
            DftDimensionsAnalysisRunner.AnalyzeGeometryCollectionPublic(sb, dv, viewName, "DVCircle2d", "DVCircles2d", result, "[DETACHED][DVCIRCLE]")
        End If

        Return New ViewDiagnosticSnapshot With {
            .SheetName = sheetName,
            .ViewIndex = viewIndex,
            .ViewName = viewName,
            .ViewKind = kind,
            .IsIsometric = isIso,
            .MinX = If(viewRange.Valid, Math.Min(viewRange.MinX, viewRange.MaxX), 0R),
            .MinY = If(viewRange.Valid, Math.Min(viewRange.MinY, viewRange.MaxY), 0R),
            .MaxX = If(viewRange.Valid, Math.Max(viewRange.MinX, viewRange.MaxX), 0R),
            .MaxY = If(viewRange.Valid, Math.Max(viewRange.MinY, viewRange.MaxY), 0R),
            .BboxValid = viewRange.Valid,
            .Geometry = geom,
            .ViewObject = dv,
            .ModelLinkText = modelLinkText,
            .ModelDocumentText = modelDocText,
            .ModelOutOfDateText = modelOutOfDateText
        }
    End Function

    Private Shared Function AnalyzeDisconnectedDimension(sb As StringBuilder,
                                                         sheetName As String,
                                                         dimObj As Object,
                                                         index As Integer,
                                                         viewSnapshots As List(Of ViewDiagnosticSnapshot),
                                                         result As DftDimensionsAnalysisResult) As DimensionDiagnosticSnapshot
        result.TotalDimensions += 1
        Dim snap As New DimensionDiagnosticSnapshot With {.SheetName = sheetName, .Index = index}

        Dim rangeValue = DftDimensionsAnalysisRunner.ReadRangePublic(dimObj, Nothing, result)
        snap.RangeValid = rangeValue.Valid AndAlso (Math.Abs(rangeValue.MaxX - rangeValue.MinX) > 0.000001R OrElse Math.Abs(rangeValue.MaxY - rangeValue.MinY) > 0.000001R)
        snap.RangeMinX = rangeValue.MinX : snap.RangeMaxX = rangeValue.MaxX
        snap.RangeMinY = rangeValue.MinY : snap.RangeMaxY = rangeValue.MaxY
        If Not snap.RangeValid Then result.RangeInvalid += 1

        Dim relatedCountProbe = DftDimensionsAnalysisRunner.ProbeGetRelatedCountPublic(dimObj, result)
        Integer.TryParse(relatedCountProbe.ValueText, snap.RelatedCount)
        Dim relatedObjects = DftDimensionsAnalysisRunner.ProbeRelatedObjectsDetailedPublic(dimObj, snap.RelatedCount, result, snap)
        snap.GetRelatedFailed = relatedObjects.GetRelatedFailed
        snap.RelatedInvalid = relatedObjects.RelatedInvalid

        Dim dimType = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Type", result)
        snap.DimType = If(dimType.Status = "OK", dimType.ValueText, dimType.Status)
        Dim valueProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Value", result)
        snap.ValueText = DftDimensionsAnalysisRunner.ProbeTextPublic(valueProbe)
        snap.HasNominalValue = Double.TryParse(valueProbe.ValueText, NumberStyles.Any, CultureInfo.InvariantCulture, snap.NominalValue)
        If Not snap.HasNominalValue Then result.ValueReadError += 1

        Dim inferred = DftDisconnectedDimensionsMatcher.InferViewForDimension(snap, viewSnapshots)
        If inferred IsNot Nothing Then
            snap.InferredViewName = inferred.ViewName
            snap.InferredViewKind = inferred.ViewKind
        Else
            result.ViewNotFound += 1
        End If

        snap.PrimaryState = DftDisconnectedDimensionsMatcher.ClassifyPrimaryState(snap)
        DftDisconnectedDimensionsMatcher.ApplySecondaryStates(snap)
        IncrementStateCounters(result, snap)

        Dim style = DftDimensionsAnalysisRunner.ProbeStyleNamePublic(dimObj, result)
        Dim trackDistance = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "TrackDistance", result, pendingSdk:=True)
        Dim trackAngle = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "TrackAngle", result, pendingSdk:=True)
        Dim measurementAxisEx = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "MeasurementAxisEx", result, pendingSdk:=True)
        Dim projectionLineAngle1 = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "ProjectionLineAngle1", result, pendingSdk:=True)
        Dim projectionLineAngle2 = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "ProjectionLineAngle2", result, pendingSdk:=True)
        Dim visibleText = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "DisplayValue", result)
        Dim layerProbe = DftDimensionsAnalysisRunner.ProbeLayerNamePublic(dimObj, result)

        sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
            "[DETACHED][DIMENSION] Hoja={0} Indice={1} Type={2} Value={3} DisplayedText={4} Style={5} Layer={6} Range={7} TrackDistance={8} TrackAngle={9} MeasurementAxisEx={10} ProjectionLineAngle1={11} ProjectionLineAngle2={12} GetRelatedCount={13} RelatedObjects={14} VistaInferida={15} VistaTipo={16} EstadoInferido={17} Secundarios={18}",
            sheetName, index, snap.DimType, snap.ValueText, DftDimensionsAnalysisRunner.ProbeTextPublic(visibleText),
            DftDimensionsAnalysisRunner.ProbeTextPublic(style), DftDimensionsAnalysisRunner.ProbeTextPublic(layerProbe),
            DftDimensionsAnalysisRunner.RangeTextPublic(rangeValue), DftDimensionsAnalysisRunner.ProbeTextPublic(trackDistance),
            DftDimensionsAnalysisRunner.ProbeTextPublic(trackAngle), DftDimensionsAnalysisRunner.ProbeTextPublic(measurementAxisEx),
            DftDimensionsAnalysisRunner.ProbeTextPublic(projectionLineAngle1), DftDimensionsAnalysisRunner.ProbeTextPublic(projectionLineAngle2),
            snap.RelatedCount, relatedObjects.Text, snap.InferredViewName, snap.InferredViewKind, snap.PrimaryState,
            String.Join("|", snap.SecondaryStates.ToArray())))

        Return snap
    End Function

    Private Shared Sub LogDisconnectedExtractedGeometry(sb As StringBuilder, dv As Object, viewName As String, geom As DrawingViewGeometryInfo, result As DftDimensionsAnalysisResult)
        For Each line In geom.Lines
            If line Is Nothing Then Continue For
            Dim entityRange = DftDimensionsAnalysisRunner.ReadRangePublic(line.Obj, Nothing, result)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[DETACHED][DVLINE] Vista={0} Indice={1} Range={2} ReferenceKey={3} Reference={4} Raw=({5:0.######},{6:0.######})-({7:0.######},{8:0.######}) Sheet=({9:0.######},{10:0.######})-({11:0.######},{12:0.######}) Orientacion={13}",
                viewName, line.Index, DftDimensionsAnalysisRunner.RangeTextPublic(entityRange),
                DftDimensionsAnalysisRunner.ProbeReferenceKeyPublic(line.Obj, result),
                DftDimensionsAnalysisRunner.ProbeReferencePropertyPublic(line.Obj, result),
                line.ViewX1, line.ViewY1, line.ViewX2, line.ViewY2, line.X1, line.Y1, line.X2, line.Y2, line.Orientation))
        Next
        For Each arc In geom.Arcs
            If arc Is Nothing Then Continue For
            Dim entityRange = DftDimensionsAnalysisRunner.ReadRangePublic(arc.Obj, Nothing, result)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[DETACHED][DVARC] Vista={0} Indice={1} Range={2} ReferenceKey={3} Reference={4} CenterSheet=({5:0.######},{6:0.######}) Radius={7:0.######}",
                viewName, arc.Index, DftDimensionsAnalysisRunner.RangeTextPublic(entityRange),
                DftDimensionsAnalysisRunner.ProbeReferenceKeyPublic(arc.Obj, result),
                DftDimensionsAnalysisRunner.ProbeReferencePropertyPublic(arc.Obj, result), arc.CenterX, arc.CenterY, arc.Radius))
        Next
        For Each circle In geom.Circles
            If circle Is Nothing Then Continue For
            Dim entityRange = DftDimensionsAnalysisRunner.ReadRangePublic(circle.Obj, Nothing, result)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[DETACHED][DVCIRCLE] Vista={0} Indice={1} Range={2} ReferenceKey={3} Reference={4} CenterSheet=({5:0.######},{6:0.######}) Radius={7:0.######}",
                viewName, circle.Index, DftDimensionsAnalysisRunner.RangeTextPublic(entityRange),
                DftDimensionsAnalysisRunner.ProbeReferenceKeyPublic(circle.Obj, result),
                DftDimensionsAnalysisRunner.ProbeReferencePropertyPublic(circle.Obj, result), circle.CenterX, circle.CenterY, circle.Radius))
        Next
    End Sub

    Private Shared Function ProbeModelLinkInfo(dv As Object, result As DftDimensionsAnalysisResult) As String
        Try
            Dim ml As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "ModelLink")
            If ml Is Nothing Then Return "Nothing"
            Return TypeName(ml)
        Catch ex As Exception
            result.ComErrors += 1
            Return "ERROR_COM:" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message)
        End Try
    End Function

    Private Shared Sub ProbeConnectedSelectSetDiagnostics(sb As StringBuilder, draft As DraftDocument, dv As Object, viewName As String, result As DftDimensionsAnalysisResult)
        Try
            Dim selectSet As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "SelectSet")
            If selectSet Is Nothing Then
                sb.AppendLine("[DETACHED][SDK_PENDING] Vista=" & viewName & " SelectSet=Nothing")
                result.SdkPendings += 1
                Return
            End If
            Dim beforeCount As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(selectSet)
            Try
                CallByName(dv, "AddConnectedDimensionsToSelectSet", CallType.Method)
                Dim afterDims = DftDimensionsAnalysisRunner.SafeCountPublic(selectSet)
                sb.AppendLine("[DETACHED][VIEW] Vista=" & viewName & " AddConnectedDimensionsToSelectSet before=" & beforeCount.ToString(CultureInfo.InvariantCulture) & " after=" & afterDims.ToString(CultureInfo.InvariantCulture))
                RestoreSelectSetCount(selectSet, beforeCount, afterDims, result)
            Catch ex As Exception
                sb.AppendLine("[DETACHED][SDK_PENDING] Vista=" & viewName & " AddConnectedDimensionsToSelectSet=" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message))
                result.SdkPendings += 1
            End Try
            Try
                Dim beforeAnn = DftDimensionsAnalysisRunner.SafeCountPublic(selectSet)
                CallByName(dv, "AddConnectedAnnotationsToSelectSet", CallType.Method)
                Dim afterAnn = DftDimensionsAnalysisRunner.SafeCountPublic(selectSet)
                sb.AppendLine("[DETACHED][VIEW] Vista=" & viewName & " AddConnectedAnnotationsToSelectSet before=" & beforeAnn.ToString(CultureInfo.InvariantCulture) & " after=" & afterAnn.ToString(CultureInfo.InvariantCulture))
                RestoreSelectSetCount(selectSet, beforeAnn, afterAnn, result)
            Catch ex As Exception
                sb.AppendLine("[DETACHED][SDK_PENDING] Vista=" & viewName & " AddConnectedAnnotationsToSelectSet=" & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message))
                result.SdkPendings += 1
            End Try
        Catch ex As Exception
            sb.AppendLine("[DETACHED][COM_ERROR] SelectSet vista=" & viewName & " " & DftDimensionsAnalysisRunner.OneLinePublic(ex.Message))
            result.ComErrors += 1
        End Try
    End Sub

    Private Shared Sub RestoreSelectSetCount(selectSet As Object, beforeCount As Integer, afterCount As Integer, result As DftDimensionsAnalysisResult)
        If afterCount <= beforeCount Then Return
        For i As Integer = afterCount To beforeCount + 1 Step -1
            Try
                CallByName(selectSet, "Remove", CallType.Method, i)
            Catch ex As Exception
                result.ComErrors += 1
                Exit For
            End Try
        Next
    End Sub

    Private Shared Sub WriteReconnectionCandidates(sb As StringBuilder, suspiciousDimensions As List(Of DimensionDiagnosticSnapshot))
        For Each dimSnap In suspiciousDimensions
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "[DETACHED][CANDIDATE] Hoja={0} Dimension={1} Estado={2} Motivo={3} Clasificacion={4} MetodoSugerido={5} (NO_EJECUTAR)",
                dimSnap.SheetName, dimSnap.Index, dimSnap.PrimaryState,
                String.Join("|", dimSnap.SecondaryStates.ToArray()), dimSnap.MatchClassification, dimSnap.SuggestedRecreateMethod))
            If String.Equals(dimSnap.MatchClassification, "AMBIGUOUS", StringComparison.OrdinalIgnoreCase) Then
                sb.AppendLine("[DETACHED][AMBIGUOUS] Hoja=" & dimSnap.SheetName & " Dimension=" & dimSnap.Index.ToString(CultureInfo.InvariantCulture))
            End If
            If String.Equals(dimSnap.MatchClassification, "NO_SAFE_MATCH", StringComparison.OrdinalIgnoreCase) Then
                sb.AppendLine("[DETACHED][NO_SAFE_MATCH] Hoja=" & dimSnap.SheetName & " Dimension=" & dimSnap.Index.ToString(CultureInfo.InvariantCulture))
            End If
            For Each cand In dimSnap.Candidates
                sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                    "[DETACHED][CANDIDATE] Rank={0} Score={1:0.##} Entidad={2} Idx={3} Segunda={4} Idx2={5} Vista={6} Desc={7}",
                    cand.Rank, cand.Score, cand.EntityKind, cand.EntityIndex, cand.SecondEntityKind, cand.SecondEntityIndex, cand.ViewName, cand.Description))
            Next
        Next
    End Sub

    Private Shared Sub WriteDisconnectedSummary(sb As StringBuilder, result As DftDimensionsAnalysisResult)
        sb.AppendLine("Total hojas=" & result.TotalSheets.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total hojas omitidas plantilla=" & result.TotalSheetsSkipped.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total vistas=" & result.TotalViews.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Total cotas=" & result.TotalDimensions.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas CONNECTED_OK=" & result.ConnectedOk.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas RELATED_ZERO=" & result.RelatedZero.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas GETRELATED_ERROR=" & result.GetRelatedError.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas POSSIBLY_DETACHED=" & result.PossiblyDetached.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas FLOATING_SUSPECT=" & result.FloatingSuspect.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas RELATED_OBJECT_INVALID=" & result.RelatedObjectInvalid.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas RANGE_INVALID=" & result.RangeInvalid.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas VIEW_NOT_FOUND=" & result.ViewNotFound.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Candidatos MATCH_HIGH=" & result.CandidatesMatchHigh.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Candidatos MATCH_MEDIUM=" & result.CandidatesMatchMedium.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Candidatos MATCH_LOW=" & result.CandidatesMatchLow.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Candidatos AMBIGUOUS=" & result.CandidatesAmbiguous.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Candidatos NO_SAFE_MATCH=" & result.CandidatesNoSafeMatch.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Errores COM=" & result.ComErrors.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Pendientes SDK=" & result.SdkPendings.ToString(CultureInfo.InvariantCulture))
    End Sub

    Private Shared Sub IncrementStateCounters(result As DftDimensionsAnalysisResult, snap As DimensionDiagnosticSnapshot)
        Select Case snap.PrimaryState
            Case "CONNECTED_OK" : result.ConnectedOk += 1 : result.ConnectedLikely += 1
            Case "RELATED_ZERO" : result.RelatedZero += 1 : result.FloatingSuspect += 1
            Case "GETRELATED_ERROR" : result.GetRelatedError += 1
            Case "RELATED_OBJECT_INVALID" : result.RelatedObjectInvalid += 1
            Case "RANGE_INVALID" : result.RangeInvalid += 1
            Case "VIEW_NOT_FOUND" : result.ViewNotFound += 1
            Case "POSSIBLY_DETACHED" : result.PossiblyDetached += 1 : result.FloatingSuspect += 1
            Case Else : result.UnknownState += 1
        End Select
        If snap.SecondaryStates.Contains("FLOATING_SUSPECT") AndAlso snap.PrimaryState <> "RELATED_ZERO" AndAlso snap.PrimaryState <> "POSSIBLY_DETACHED" Then
            result.FloatingSuspect += 1
        End If
    End Sub

    Private Shared Sub IncrementCandidateCounters(result As DftDimensionsAnalysisResult, classification As String)
        Select Case classification
            Case "MATCH_HIGH" : result.CandidatesMatchHigh += 1
            Case "MATCH_MEDIUM" : result.CandidatesMatchMedium += 1
            Case "MATCH_LOW" : result.CandidatesMatchLow += 1
            Case "AMBIGUOUS" : result.CandidatesAmbiguous += 1
            Case Else : result.CandidatesNoSafeMatch += 1
        End Select
    End Sub

End Class

Public Class RelatedObjectsProbeResult
    Public Property Text As String
    Public Property GetRelatedFailed As Boolean
    Public Property RelatedInvalid As Boolean
End Class
