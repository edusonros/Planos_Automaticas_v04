Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport

Public NotInheritable Class DftDimensionAnchoringLabEngine
    Private Const KeyPointMoveEpsilon As Double = 0.00005R

    Private Sub New()
    End Sub

    Public Shared Function EstudiarEngancheCotasLaboratorio(options As DftDimensionAnchoringLabOptions, logger As AppLogger) As DftDimensionAnchoringLabResult
        Dim result As New DftDimensionAnchoringLabResult With {
            .DftPath = If(options?.DftPath, String.Empty),
            .SheetIndex = If(options Is Nothing, 1, Math.Max(1, options.SheetIndex)),
            .DimensionIndex = If(options Is Nothing, 2, Math.Max(1, options.DimensionIndex)),
            .ApplyRepairAttempted = If(options IsNot Nothing, options.ApplyRepair, False),
            .RepairMode = DescribeRepairMode(options)
        }

        If options Is Nothing OrElse String.IsNullOrWhiteSpace(options.DftPath) Then
            result.ErrorMessages.Add("Ruta DFT vacia.")
            Return result
        End If

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim createdApp As Boolean = False
        Dim scratch As New DftDimensionsAnalysisResult With {.DftPath = options.DftPath}

        Try
            Log(logger, "[ANCHOR-LAB][START] dft=" & options.DftPath & " hoja=" & result.SheetIndex.ToString(CultureInfo.InvariantCulture) &
                " cota=" & result.DimensionIndex.ToString(CultureInfo.InvariantCulture) &
                " modo=" & result.RepairMode)

            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                options.DftPath, app, draftObj, createdApp,
                logger:=Sub(message) Log(logger, "[ANCHOR-LAB][DFT] " & message),
                activate:=True, visible:=True) Then
                result.ErrorMessages.Add("No se pudo abrir o reutilizar el DFT.")
                Return result
            End If

            Dim draft As DraftDocument = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then
                result.ErrorMessages.Add("El documento no es DraftDocument.")
                Return result
            End If

            result.SolidEdgeVersion = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(app, "Version"))
            result.DftPath = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "FullName")),
                options.DftPath)

            Dim sheets As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "Sheets")
            Dim sheetCatalog = BuildSheetCatalog(sheets)
            For Each entry In sheetCatalog
                result.SheetCatalog.Add(New SheetCatalogEntrySnapshot With {
                    .ComIndex = entry.ComIndex,
                    .Name = entry.Name,
                    .IsTemplate = entry.IsTemplate,
                    .WorkingOrdinal = entry.WorkingOrdinal,
                    .DimensionCount = entry.DimensionCount
                })
            Next
            LogSheetCatalog(logger, sheetCatalog)

            Dim resolved As SheetCatalogEntry = Nothing
            Dim resolveError As String = Nothing
            If Not TryResolveSheet(sheetCatalog, options, resolved, resolveError) Then
                result.ErrorMessages.Add(resolveError)
                WriteFailureLog(result, options, scratch, resolveError, logger)
                Return result
            End If

            Dim sheet As Object = resolved.SheetObject
            result.SheetIndex = If(resolved.WorkingOrdinal > 0, resolved.WorkingOrdinal, resolved.ComIndex)
            result.ComSheetIndex = resolved.ComIndex
            result.SheetName = resolved.Name
            DftDimensionsAnalysisRunner.ActivateSheetPublic(sheet)

            Dim viewSnapshots = BuildViewSnapshots(sheet, result.SheetName, scratch, logger)
            Dim dimCount As Integer = resolved.DimensionCount
            If result.DimensionIndex > dimCount OrElse dimCount <= 0 Then
                Dim err = BuildDimensionRangeError(result.DimensionIndex, dimCount, resolved, sheetCatalog)
                result.ErrorMessages.Add(err)
                WriteFailureLog(result, options, scratch, err, logger)
                Return result
            End If

            Dim dims As Object = GetSheetDimensions(sheet)
            Dim dimObj As Object = DftDimensionsAnalysisRunner.SafeItemPublic(dims, result.DimensionIndex)
            If dimObj Is Nothing Then
                result.ErrorMessages.Add("No se pudo obtener la cota " & result.DimensionIndex.ToString(CultureInfo.InvariantCulture))
                Return result
            End If

            Dim dimSnap = BuildDimensionSnapshot(dimObj, result.SheetName, result.DimensionIndex, viewSnapshots, scratch)
            Dim inferredView = viewSnapshots.FirstOrDefault(Function(v) String.Equals(v.ViewName, dimSnap.InferredViewName, StringComparison.OrdinalIgnoreCase))
            If inferredView Is Nothing Then inferredView = DftDisconnectedDimensionsMatcher.InferViewForDimension(dimSnap, viewSnapshots)
            If inferredView IsNot Nothing Then
                DftDisconnectedDimensionsMatcher.BuildCandidates(dimSnap, inferredView)
                DftDisconnectedDimensionsMatcher.RankCandidates(dimSnap)
                dimSnap.MatchClassification = DftDisconnectedDimensionsMatcher.ClassifyCandidates(dimSnap)
            Else
                dimSnap.MatchClassification = "NO_SAFE_MATCH"
            End If

            result.Before = CaptureAnchoringState(dimObj, dimSnap, scratch)

            If result.ApplyRepairAttempted Then
                Dim repairMode = If(options Is Nothing, DftDimensionAnchoringLabRepairMode.None, options.RepairMode)
                If repairMode = DftDimensionAnchoringLabRepairMode.AdboRecreate Then
                    ApplyAdboRecreate(dimObj, dimSnap, inferredView, result.Before, result, scratch, logger, draft, sheet, dims, viewSnapshots)
                Else
                    ApplyExperimentalRepair(dimObj, dimSnap, inferredView, result.Before, result, scratch, logger, draft)
                End If

                Dim dimSnapOriginalAfter = BuildDimensionSnapshot(dimObj, result.SheetName, result.DimensionIndex, viewSnapshots, scratch)
                dimSnapOriginalAfter.MatchClassification = dimSnap.MatchClassification
                result.AfterOriginal = CaptureAnchoringState(dimObj, dimSnapOriginalAfter, scratch)
                If result.AfterAdbo IsNot Nothing Then
                    result.After = result.AfterAdbo
                Else
                    result.After = result.AfterOriginal
                End If
            End If

            Dim report As New StringBuilder()
            report.Append(DftDimensionsAnalysisReportWriter.BuildAnchoringLabHeader(result))
            WriteStateSection(report, "ANTES", result.Before, dimSnap)
            If result.ApplyRepairAttempted Then
                WriteRepairActionsSection(report, result)
                WriteStateSection(report, "DESPUES_ORIGINAL", result.AfterOriginal, dimSnap)
                If result.AdboNewDimensionIndex > 0 AndAlso result.AfterAdbo IsNot Nothing Then
                    WriteStateSection(report, "DESPUES_ADBO_NUEVA", result.AfterAdbo, dimSnap)
                End If
            End If
            WriteAnchorSearchSection(report, dimSnap)
            WriteCandidatesSection(report, dimSnap)

            result.LogPath = DftDimensionsAnalysisReportWriter.BuildAnchoringLabLogPath(result.DftPath)
            result.Success = True
            WriteSummarySection(report, result)
            DftDimensionsAnalysisReportWriter.Save(result.LogPath, report.ToString())
            Log(logger, "[ANCHOR-LAB][OK] log=" & result.LogPath)
            Return result
        Catch ex As Exception
            result.ErrorMessages.Add(ex.Message)
            Log(logger, "[ANCHOR-LAB][FAIL] " & ex.Message)
            Return result
        Finally
            TryReleaseCom(draftObj)
            TryReleaseCom(app)
        End Try
    End Function

    Private Shared Function BuildViewSnapshots(sheet As Object,
                                             sheetName As String,
                                             scratch As DftDimensionsAnalysisResult,
                                             logger As AppLogger) As List(Of ViewDiagnosticSnapshot)
        Dim snapshots As New List(Of ViewDiagnosticSnapshot)()
        Dim views As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "DrawingViews")
        Dim viewCount As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(views)
        Dim hasBbox As Boolean = False
        Dim bboxMinX As Double = 0R, bboxMinY As Double = 0R, bboxMaxX As Double = 0R, bboxMaxY As Double = 0R

        For vi As Integer = 1 To viewCount
            Dim dv As Object = DftDimensionsAnalysisRunner.SafeItemPublic(views, vi)
            If dv Is Nothing Then Continue For
            scratch.TotalViews += 1
            Dim viewName As String = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "Name")),
                "View_" & vi.ToString(CultureInfo.InvariantCulture))
            Dim viewTypeText As String = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "DrawingViewType"))
            Dim geom As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(dv, logger)
            Dim viewRange = DftDimensionsAnalysisRunner.ReadRangePublic(dv, geom, scratch)
            Dim kind As String = DftDimensionsAnalysisRunner.EstimateViewKindPublic(viewName, viewTypeText)
            Dim isIso = (kind = "ISOMETRIC")
            If isIso Then scratch.TotalViewsIsometric += 1 Else scratch.TotalViewsOrthogonal += 1

            If viewRange.Valid Then
                If Not hasBbox Then
                    hasBbox = True
                    bboxMinX = Math.Min(viewRange.MinX, viewRange.MaxX)
                    bboxMinY = Math.Min(viewRange.MinY, viewRange.MaxY)
                    bboxMaxX = Math.Max(viewRange.MinX, viewRange.MaxX)
                    bboxMaxY = Math.Max(viewRange.MinY, viewRange.MaxY)
                End If
            End If

            snapshots.Add(New ViewDiagnosticSnapshot With {
                .SheetName = sheetName,
                .ViewIndex = vi,
                .ViewName = viewName,
                .ViewKind = kind,
                .IsIsometric = isIso,
                .MinX = If(viewRange.Valid, Math.Min(viewRange.MinX, viewRange.MaxX), 0R),
                .MinY = If(viewRange.Valid, Math.Min(viewRange.MinY, viewRange.MaxY), 0R),
                .MaxX = If(viewRange.Valid, Math.Max(viewRange.MinX, viewRange.MaxX), 0R),
                .MaxY = If(viewRange.Valid, Math.Max(viewRange.MinY, viewRange.MaxY), 0R),
                .BboxValid = viewRange.Valid,
                .Geometry = geom,
                .ViewObject = dv
            })
        Next
        Return snapshots
    End Function

    Private Shared Function BuildDimensionSnapshot(dimObj As Object,
                                                   sheetName As String,
                                                   index As Integer,
                                                   viewSnapshots As List(Of ViewDiagnosticSnapshot),
                                                   scratch As DftDimensionsAnalysisResult) As DimensionDiagnosticSnapshot
        Dim snap As New DimensionDiagnosticSnapshot With {.SheetName = sheetName, .Index = index}
        Dim rangeValue = DftDimensionsAnalysisRunner.ReadRangePublic(dimObj, Nothing, scratch)
        snap.RangeValid = rangeValue.Valid AndAlso (Math.Abs(rangeValue.MaxX - rangeValue.MinX) > 0.000001R OrElse Math.Abs(rangeValue.MaxY - rangeValue.MinY) > 0.000001R)
        snap.RangeMinX = rangeValue.MinX : snap.RangeMaxX = rangeValue.MaxX
        snap.RangeMinY = rangeValue.MinY : snap.RangeMaxY = rangeValue.MaxY

        Dim relatedCountProbe = DftDimensionsAnalysisRunner.ProbeGetRelatedCountPublic(dimObj, scratch)
        Integer.TryParse(relatedCountProbe.ValueText, snap.RelatedCount)
        Dim relatedObjects = DftDimensionsAnalysisRunner.ProbeRelatedObjectsDetailedPublic(dimObj, snap.RelatedCount, scratch, snap)
        snap.GetRelatedFailed = relatedObjects.GetRelatedFailed
        snap.RelatedInvalid = relatedObjects.RelatedInvalid

        Dim dimType = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Type", scratch)
        snap.DimType = If(dimType.Status = "OK", dimType.ValueText, dimType.Status)
        Dim valueProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Value", scratch)
        snap.ValueText = DftDimensionsAnalysisRunner.ProbeTextPublic(valueProbe)
        snap.HasNominalValue = Double.TryParse(valueProbe.ValueText, NumberStyles.Any, CultureInfo.InvariantCulture, snap.NominalValue)

        Dim inferred = DftDisconnectedDimensionsMatcher.InferViewForDimension(snap, viewSnapshots)
        If inferred IsNot Nothing Then
            snap.InferredViewName = inferred.ViewName
            snap.InferredViewKind = inferred.ViewKind
        End If
        snap.PrimaryState = DftDisconnectedDimensionsMatcher.ClassifyPrimaryState(snap)
        Return snap
    End Function

    Private Shared Function CaptureAnchoringState(dimObj As Object,
                                                  dimSnap As DimensionDiagnosticSnapshot,
                                                  scratch As DftDimensionsAnalysisResult) As DimensionAnchoringStateSnapshot
        Dim state As New DimensionAnchoringStateSnapshot With {
            .DimType = dimSnap.DimType,
            .Value = dimSnap.ValueText,
            .PrimaryState = dimSnap.PrimaryState,
            .MatchClassification = dimSnap.MatchClassification,
            .RelatedCount = dimSnap.RelatedCount,
            .GetRelatedFailed = dimSnap.GetRelatedFailed,
            .RelatedInvalid = dimSnap.RelatedInvalid
        }

        Dim statusProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "StatusOfDimension", scratch)
        state.StatusOfDimension = DftDimensionsAnalysisRunner.ProbeTextPublic(statusProbe)
        Dim axisProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "MeasurementAxisEx", scratch, pendingSdk:=True)
        state.MeasurementAxisEx = DftDimensionsAnalysisRunner.ProbeTextPublic(axisProbe)

        Dim relatedScratch As New DimensionDiagnosticSnapshot()
        Dim relatedCountProbe = DftDimensionsAnalysisRunner.ProbeGetRelatedCountPublic(dimObj, scratch)
        Integer.TryParse(relatedCountProbe.ValueText, state.RelatedCount)
        Dim relatedProbe = DftDimensionsAnalysisRunner.ProbeRelatedObjectsDetailedPublic(dimObj, state.RelatedCount, scratch, relatedScratch)
        state.GetRelatedFailed = relatedProbe.GetRelatedFailed
        state.RelatedInvalid = relatedProbe.RelatedInvalid
        For Each rel In relatedScratch.RelatedObjects
            state.RelatedObjects.Add(rel)
        Next

        Dim kpCountProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "KeyPointCount", scratch, pendingSdk:=True)
        Integer.TryParse(kpCountProbe.ValueText, state.KeyPointCount)
        If kpCountProbe.Status = "OK" AndAlso state.KeyPointCount > 0 Then
            For ki As Integer = 0 To Math.Min(state.KeyPointCount - 1, 12)
                Dim kpSnap As New DimensionKeyPointSnapshot With {.Index = ki}
                Try
                    Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                    Dim kpType As Object = Nothing
                    Dim handleType As Integer = 0
                    If TypeOf dimObj Is Dimension Then
                        CType(dimObj, Dimension).GetKeyPoint(ki, x, y, z, kpType, handleType)
                    Else
                        CallByName(dimObj, "GetKeyPoint", CallType.Method, ki, x, y, z, kpType, handleType)
                    End If
                    kpSnap.X = x : kpSnap.Y = y : kpSnap.Z = z
                    kpSnap.KeyPointTypeText = DftDimensionsAnalysisRunner.SafeStringPublic(kpType)
                    kpSnap.HandleType = handleType
                Catch ex As Exception
                    kpSnap.ReadError = ex.Message
                    scratch.ComErrors += 1
                End Try
                state.KeyPoints.Add(kpSnap)
            Next
        End If

        Return state
    End Function

    Private Shared Sub ApplyExperimentalRepair(dimObj As Object,
                                               dimSnap As DimensionDiagnosticSnapshot,
                                               inferredView As ViewDiagnosticSnapshot,
                                               beforeState As DimensionAnchoringStateSnapshot,
                                               result As DftDimensionAnchoringLabResult,
                                               scratch As DftDimensionsAnalysisResult,
                                               logger As AppLogger,
                                               draftObj As Object)
        If Not String.Equals(dimSnap.MatchClassification, "MATCH_HIGH", StringComparison.OrdinalIgnoreCase) Then
            result.RepairSkippedReason = "Clasificacion candidatos=" & If(dimSnap.MatchClassification, "NO_SAFE_MATCH") & " (solo se aplica con MATCH_HIGH)"
            Log(logger, "[ANCHOR-LAB][REPAIR][SKIP] " & result.RepairSkippedReason)
            Return
        End If

        If inferredView Is Nothing OrElse inferredView.Geometry Is Nothing Then
            result.RepairSkippedReason = "Vista inferida sin geometria"
            Return
        End If

        Dim topCandidate = dimSnap.Candidates.OrderBy(Function(c) c.Rank).FirstOrDefault()
        If topCandidate Is Nothing Then
            result.RepairSkippedReason = "Sin candidato top"
            Return
        End If

        TryDrawingViewUpdate(inferredView.ViewObject, result, scratch, logger)
        TryProbeDvLineReferences(inferredView, topCandidate, result, scratch, logger)
        TrySetMeasurementAxisDefault(dimObj, result, scratch, logger)
        Dim reattachOk = TryReattachToDrawingView(dimObj, inferredView.ViewObject, result, scratch, logger)
        TryDocumentUpdateAll(draftObj, result, scratch, logger, "post-reattach")

        Dim targetPoints = BuildTargetSheetPoints(dimSnap, topCandidate, inferredView.Geometry, beforeState)
        result.RepairActions.Add(New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "TargetPoints",
            .Success = targetPoints.Count > 0,
            .Detail = String.Join("; ", targetPoints.Select(Function(tp) tp.KeyPointIndex.ToString(CultureInfo.InvariantCulture) & "->(" &
                tp.SheetX.ToString("0.######", CultureInfo.InvariantCulture) & "," &
                tp.SheetY.ToString("0.######", CultureInfo.InvariantCulture) & ") " & tp.Source).ToArray())
        })
        If targetPoints.Count = 0 Then
            result.RepairSkippedReason = "No se pudieron calcular puntos destino"
            Return
        End If

        Dim anyMoved As Boolean = False
        For Each tp In targetPoints
            TryDocumentUpdateAll(draftObj, result, scratch, logger, "pre-SetKeyPoint kp=" & tp.KeyPointIndex.ToString(CultureInfo.InvariantCulture))
            If TrySetKeyPointVerified(dimObj, tp, beforeState, draftObj, result, scratch, logger) Then
                anyMoved = True
            End If
        Next

        If Not anyMoved Then
            For Each tp In targetPoints
                If TrySetKeyPointViaDvLineGeometry(dimObj, tp, inferredView, beforeState, draftObj, result, scratch, logger) Then
                    anyMoved = True
                End If
            Next
        End If

        result.RepairApplied = anyMoved
        If Not anyMoved Then
            If Not reattachOk Then
                result.RepairSkippedReason = "SetKeyPoint sin movimiento verificado; ReattachToDrawingView=igDimReattachFailed"
            Else
                result.RepairSkippedReason = "SetKeyPoint no aplico ningun movimiento verificado"
            End If
        End If
    End Sub

    Private Shared Sub ApplyAdboRecreate(dimObj As Object,
                                         dimSnap As DimensionDiagnosticSnapshot,
                                         inferredView As ViewDiagnosticSnapshot,
                                         beforeState As DimensionAnchoringStateSnapshot,
                                         result As DftDimensionAnchoringLabResult,
                                         scratch As DftDimensionsAnalysisResult,
                                         logger As AppLogger,
                                         draftObj As Object,
                                         sheet As Object,
                                         dims As Object,
                                         viewSnapshots As List(Of ViewDiagnosticSnapshot))
        If Not String.Equals(dimSnap.MatchClassification, "MATCH_HIGH", StringComparison.OrdinalIgnoreCase) Then
            result.RepairSkippedReason = "Clasificacion candidatos=" & If(dimSnap.MatchClassification, "NO_SAFE_MATCH") & " (solo ADBO con MATCH_HIGH)"
            Log(logger, "[ANCHOR-LAB][ADBO][SKIP] " & result.RepairSkippedReason)
            Return
        End If

        If inferredView Is Nothing OrElse inferredView.Geometry Is Nothing OrElse dims Is Nothing Then
            result.RepairSkippedReason = "Vista inferida o Dimensions no disponibles"
            Return
        End If

        Dim topCandidate = dimSnap.Candidates.OrderBy(Function(c) c.Rank).FirstOrDefault()
        If topCandidate Is Nothing Then
            result.RepairSkippedReason = "Sin candidato top"
            Return
        End If

        Dim lineA = FindLine(inferredView.Geometry, topCandidate.EntityIndex)
        Dim lineB = FindLine(inferredView.Geometry, topCandidate.SecondEntityIndex)
        If lineA Is Nothing OrElse lineB Is Nothing OrElse lineA.Obj Is Nothing OrElse lineB.Obj Is Nothing Then
            result.RepairSkippedReason = "No se encontraron DVLine2d idx=" & topCandidate.EntityIndex.ToString(CultureInfo.InvariantCulture) &
                "+" & topCandidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture)
            Return
        End If

        Dim refA = TryResolveGraphicReference(inferredView.ViewObject, lineA.Obj)
        Dim refB = TryResolveGraphicReference(inferredView.ViewObject, lineB.Obj)
        result.RepairActions.Add(New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "AdboObjectProbe",
            .Success = refA IsNot Nothing AndAlso refB IsNot Nothing,
            .Detail = "lineA=" & topCandidate.EntityIndex.ToString(CultureInfo.InvariantCulture) & " typeA=" & TypeName(lineA.Obj) &
                " refA=" & TypeName(refA) & "; lineB=" & topCandidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture) &
                " typeB=" & TypeName(lineB.Obj) & " refB=" & TypeName(refB)
        })

        Dim p1x = topCandidate.TargetSheetX0
        Dim p1y = topCandidate.TargetSheetY0
        Dim p2x = topCandidate.TargetSheetX1
        Dim p2y = topCandidate.TargetSheetY1
        result.RepairActions.Add(New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "AdboProximityPoints",
            .Success = True,
            .Detail = String.Format(CultureInfo.InvariantCulture,
                "p1=({0:0.######},{1:0.######}) p2=({2:0.######},{3:0.######}) lines={4}+{5}",
                p1x, p1y, p2x, p2y, topCandidate.EntityIndex, topCandidate.SecondEntityIndex)
        })

        TryDrawingViewUpdate(inferredView.ViewObject, result, scratch, logger)
        Dim countBefore = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
        Dim newDim As Object = Nothing
        Dim methodUsed As String = ""
        Dim adboLogger As New AppLogger(Sub(m) Log(logger, m))
        Dim created As Boolean = False

        Dim objectPairs As New List(Of KeyValuePair(Of Object, Object))()
        objectPairs.Add(New KeyValuePair(Of Object, Object)(lineA.Obj, lineB.Obj))
        If refA IsNot Nothing AndAlso refB IsNot Nothing Then
            objectPairs.Add(New KeyValuePair(Of Object, Object)(refA, refB))
        End If

        For Each pair In objectPairs
            If created Then Exit For
            created = DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
                dims, pair.Key, pair.Value, p1x, p1y, p2x, p2y, adboLogger,
                "ANCHOR-LAB-ADBO lines=" & topCandidate.EntityIndex.ToString(CultureInfo.InvariantCulture) &
                "+" & topCandidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture) & " objs=" & TypeName(pair.Key),
                True, newDim, methodUsed)
        Next

        result.RepairActions.Add(New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "AddDistanceBetweenObjects",
            .Success = created AndAlso newDim IsNot Nothing,
            .Detail = If(created, "method=" & methodUsed, "fallo todas las rutas objeto/ref")
        })

        If Not created OrElse newDim Is Nothing Then
            result.RepairSkippedReason = "AddDistanceBetweenObjects no creo cota conectada"
            Return
        End If

        TryCopyPlacementFromOriginal(dimObj, newDim, result, scratch, logger)
        TryDocumentUpdateAll(draftObj, result, scratch, logger, "post-ADBO-create")

        Dim countAfter = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
        If countAfter > countBefore Then
            result.AdboNewDimensionIndex = countAfter
        Else
            result.AdboNewDimensionIndex = FindDimensionIndex(dims, newDim)
        End If

        Dim newSnap = BuildDimensionSnapshot(newDim, result.SheetName, Math.Max(1, result.AdboNewDimensionIndex),
                                             If(viewSnapshots, New List(Of ViewDiagnosticSnapshot)()), scratch)
        newSnap.InferredViewName = inferredView.ViewName
        newSnap.InferredViewKind = inferredView.ViewKind
        newSnap.PrimaryState = DftDisconnectedDimensionsMatcher.ClassifyPrimaryState(newSnap)
        result.AfterAdbo = CaptureAnchoringState(newDim, newSnap, scratch)
        result.AdboRecreateSucceeded = result.AfterAdbo IsNot Nothing AndAlso Not result.AfterAdbo.RelatedInvalid
        result.RepairApplied = result.AdboRecreateSucceeded
        result.RepairSkippedReason = If(result.AdboRecreateSucceeded, "",
            "Cota ADBO creada pero RelatedInvalid=" & result.AfterAdbo.RelatedInvalid.ToString(CultureInfo.InvariantCulture))

        result.RepairActions.Add(New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "AdboRecreateSummary",
            .Success = result.AdboRecreateSucceeded,
            .Detail = "newIndex=" & result.AdboNewDimensionIndex.ToString(CultureInfo.InvariantCulture) &
                " originalIndex=" & result.DimensionIndex.ToString(CultureInfo.InvariantCulture) &
                " originalConservada=True nota=No se borra la cota original ni se guarda el DFT"
        })
        Log(logger, "[ANCHOR-LAB][ADBO][RESULT] success=" & result.AdboRecreateSucceeded.ToString(CultureInfo.InvariantCulture) &
            " newIndex=" & result.AdboNewDimensionIndex.ToString(CultureInfo.InvariantCulture) &
            " primary=" & If(result.AfterAdbo?.PrimaryState, ""))
    End Sub

    Private Shared Function FindDimensionIndex(dims As Object, dimObj As Object) As Integer
        If dims Is Nothing OrElse dimObj Is Nothing Then Return 0
        Dim count = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
        For i As Integer = 1 To count
            Dim item = DftDimensionsAnalysisRunner.SafeItemPublic(dims, i)
            If Object.ReferenceEquals(item, dimObj) Then Return i
        Next
        Return 0
    End Function

    Private Shared Sub TryCopyPlacementFromOriginal(sourceDim As Object,
                                                    targetDim As Object,
                                                    result As DftDimensionAnchoringLabResult,
                                                    scratch As DftDimensionsAnalysisResult,
                                                    logger As AppLogger)
        If sourceDim Is Nothing OrElse targetDim Is Nothing Then Return
        Dim details As New List(Of String)()

        Try
            Dim axis = DftDimensionsAnalysisRunner.CallByNameSafePublic(sourceDim, "MeasurementAxisEx")
            If axis IsNot Nothing Then
                CallByName(targetDim, "MeasurementAxisEx", CallType.Let, axis)
                details.Add("MeasurementAxisEx=" & DftDimensionsAnalysisRunner.SafeStringPublic(axis))
            End If
        Catch ex As Exception
            details.Add("MeasurementAxisEx=FAIL:" & ex.Message)
        End Try

        Try
            Dim track = DftDimensionsAnalysisRunner.CallByNameSafePublic(sourceDim, "TrackDistance")
            If track IsNot Nothing Then
                Dim trackValue = Convert.ToDouble(track, CultureInfo.InvariantCulture)
                trackValue = DimensionPlacementService.NormalizeTrackDistanceMeters(trackValue)
                CallByName(targetDim, "TrackDistance", CallType.Let, trackValue)
                details.Add("TrackDistance=" & trackValue.ToString("0.######", CultureInfo.InvariantCulture))
            End If
        Catch ex As Exception
            details.Add("TrackDistance=FAIL:" & ex.Message)
        End Try

        result.RepairActions.Add(New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "CopyPlacementFromOriginal",
            .Success = details.Count > 0,
            .Detail = String.Join("; ", details.ToArray())
        })
        Log(logger, "[ANCHOR-LAB][ADBO] CopyPlacement " & String.Join("; ", details.ToArray()))
    End Sub

    Public Shared Function DescribeRepairModePublic(result As DftDimensionAnchoringLabResult) As String
        If result Is Nothing Then Return "SOLO_LECTURA"
        Return If(String.IsNullOrWhiteSpace(result.RepairMode), "SOLO_LECTURA", result.RepairMode)
    End Function

    Private Shared Function DescribeRepairMode(options As DftDimensionAnchoringLabOptions) As String
        If options Is Nothing OrElse options.RepairMode = DftDimensionAnchoringLabRepairMode.None Then
            Return "SOLO_LECTURA"
        End If
        If options.RepairMode = DftDimensionAnchoringLabRepairMode.AdboRecreate Then
            Return "LECTURA+RECREAR_ADBO"
        End If
        Return "LECTURA+REPARACION_SETKEYPOINT"
    End Function

    Private Structure TargetSheetPoint
        Public KeyPointIndex As Integer
        Public SheetX As Double
        Public SheetY As Double
        Public Source As String
        Public LineIndex As Integer
    End Structure

    Private Shared Function BuildTargetSheetPoints(dimSnap As DimensionDiagnosticSnapshot,
                                                 candidate As ReconnectionCandidateSnapshot,
                                                 geom As DrawingViewGeometryInfo,
                                                 beforeState As DimensionAnchoringStateSnapshot) As List(Of TargetSheetPoint)
        Dim points As New List(Of TargetSheetPoint)()
        If dimSnap Is Nothing OrElse candidate Is Nothing Then Return points

        If String.Equals(candidate.MatchStrategy, "ANCHOR_PAIR", StringComparison.OrdinalIgnoreCase) AndAlso
           candidate.SecondEntityIndex > 0 Then
            Dim kp0 = If(candidate.AttachmentKeyPointIndex0 > 0, candidate.AttachmentKeyPointIndex0, 1)
            Dim kp1 = If(candidate.AttachmentKeyPointIndex1 > 0, candidate.AttachmentKeyPointIndex1, 3)
            points.Add(New TargetSheetPoint With {
                .KeyPointIndex = kp0,
                .SheetX = candidate.TargetSheetX0,
                .SheetY = candidate.TargetSheetY0,
                .Source = "ANCHOR_PAIR line=" & candidate.EntityIndex.ToString(CultureInfo.InvariantCulture),
                .LineIndex = candidate.EntityIndex
            })
            points.Add(New TargetSheetPoint With {
                .KeyPointIndex = kp1,
                .SheetX = candidate.TargetSheetX1,
                .SheetY = candidate.TargetSheetY1,
                .Source = "ANCHOR_PAIR line=" & candidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture),
                .LineIndex = candidate.SecondEntityIndex
            })
            Return points
        End If

        If geom Is Nothing Then Return points
        Dim related = dimSnap.RelatedObjects.OrderBy(Function(r) r.Index).ToList()
        If related.Count = 0 Then Return points

        Dim keyPointMap = ResolveAttachmentKeyPointIndices(related, beforeState)
        Dim lineA = FindLine(geom, candidate.EntityIndex)
        Dim lineB As DrawingViewLineInfo = Nothing
        If candidate.SecondEntityIndex > 0 Then lineB = FindLine(geom, candidate.SecondEntityIndex)

        For i As Integer = 0 To Math.Min(related.Count - 1, 1)
            Dim rel = related(i)
            Dim px = rel.PointX
            Dim py = rel.PointY
            Dim targetLine = If(i = 0, lineA, If(lineB IsNot Nothing, lineB, lineA))
            If targetLine Is Nothing Then Continue For

            Dim nearest = NearestPointOnLineSheet(targetLine, px, py)
            Dim kpIndex = If(i < keyPointMap.Count, keyPointMap(i), i)
            points.Add(New TargetSheetPoint With {
                .KeyPointIndex = kpIndex,
                .SheetX = nearest.X,
                .SheetY = nearest.Y,
                .Source = "line idx=" & targetLine.Index.ToString(CultureInfo.InvariantCulture) & " nearest to related(" & i.ToString(CultureInfo.InvariantCulture) & ") kp=" & kpIndex.ToString(CultureInfo.InvariantCulture)
            })
        Next

        Return points
    End Function

    Private Shared Function ResolveAttachmentKeyPointIndices(related As IList(Of DimensionRelatedSnapshot),
                                                             beforeState As DimensionAnchoringStateSnapshot) As List(Of Integer)
        Dim indices As New List(Of Integer)()
        If related Is Nothing OrElse related.Count = 0 Then Return indices

        For Each rel In related
            Dim matched As Integer = -1
            If beforeState IsNot Nothing AndAlso beforeState.KeyPoints.Count > 0 Then
                For Each kp In beforeState.KeyPoints
                    If Math.Abs(kp.X - rel.PointX) <= 0.000001R AndAlso Math.Abs(kp.Y - rel.PointY) <= 0.000001R Then
                        matched = kp.Index
                        Exit For
                    End If
                Next
            End If
            If matched < 0 Then
                matched = DefaultAttachmentKeyPointIndex(rel.Index)
            End If
            indices.Add(matched)
        Next
        Return indices
    End Function

    Private Shared Function DefaultAttachmentKeyPointIndex(relatedIndex As Integer) As Integer
        If relatedIndex = 0 Then Return 1
        If relatedIndex = 1 Then Return 3
        Return relatedIndex
    End Function

    Private Shared Function FindLine(geom As DrawingViewGeometryInfo, index As Integer) As DrawingViewLineInfo
        If geom Is Nothing OrElse geom.Lines Is Nothing Then Return Nothing
        Return geom.Lines.FirstOrDefault(Function(l) l IsNot Nothing AndAlso l.Index = index)
    End Function

    Private Structure SheetPoint2d
        Public X As Double
        Public Y As Double
    End Structure

    Private Shared Function NearestPointOnLineSheet(line As DrawingViewLineInfo, px As Double, py As Double) As SheetPoint2d
        Dim bestX = line.X1
        Dim bestY = line.Y1
        Dim bestDist = Distance(px, py, line.X1, line.Y1)

        Dim d2 = Distance(px, py, line.X2, line.Y2)
        If d2 < bestDist Then
            bestDist = d2
            bestX = line.X2
            bestY = line.Y2
        End If

        Dim seg = ClosestPointOnSegment(px, py, line.X1, line.Y1, line.X2, line.Y2)
        Dim d3 = Distance(px, py, seg.X, seg.Y)
        If d3 < bestDist Then
            bestX = seg.X
            bestY = seg.Y
        End If

        Return New SheetPoint2d With {.X = bestX, .Y = bestY}
    End Function

    Private Shared Function ClosestPointOnSegment(px As Double, py As Double,
                                                  x1 As Double, y1 As Double,
                                                  x2 As Double, y2 As Double) As SheetPoint2d
        Dim dx = x2 - x1
        Dim dy = y2 - y1
        Dim lenSq = dx * dx + dy * dy
        If lenSq <= 0.0000001R Then Return New SheetPoint2d With {.X = x1, .Y = y1}
        Dim t = ((px - x1) * dx + (py - y1) * dy) / lenSq
        t = Math.Max(0.0R, Math.Min(1.0R, t))
        Return New SheetPoint2d With {.X = x1 + t * dx, .Y = y1 + t * dy}
    End Function

    Private Shared Function Distance(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As Double
        Dim dx = x1 - x2
        Dim dy = y1 - y2
        Return Math.Sqrt(dx * dx + dy * dy)
    End Function

    Private Shared Sub TrySetMeasurementAxisDefault(dimObj As Object,
                                                    result As DftDimensionAnchoringLabResult,
                                                    scratch As DftDimensionsAnalysisResult,
                                                    logger As AppLogger)
        Dim action As New DimensionAnchoringRepairActionSnapshot With {.ActionName = "MeasurementAxisEx=igDimAxisModeDefault(1)"}
        Try
            If TypeOf dimObj Is Dimension Then
                CType(dimObj, Dimension).MeasurementAxisEx = SolidEdgeConstants.DimAxisModeConstants.igDimAxisModeDefault
            Else
                CallByName(dimObj, "MeasurementAxisEx", CallType.Let, CInt(SolidEdgeConstants.DimAxisModeConstants.igDimAxisModeDefault))
            End If
            action.Success = True
            action.Detail = "OK"
            Log(logger, "[ANCHOR-LAB][REPAIR] MeasurementAxisEx=1 OK")
        Catch ex As Exception
            action.Success = False
            action.Detail = ex.Message
            scratch.ComErrors += 1
            Log(logger, "[ANCHOR-LAB][REPAIR] MeasurementAxisEx FAIL " & ex.Message)
        End Try
        result.RepairActions.Add(action)
    End Sub

    Private Shared Sub TryDrawingViewUpdate(viewObj As Object,
                                            result As DftDimensionAnchoringLabResult,
                                            scratch As DftDimensionsAnalysisResult,
                                            logger As AppLogger)
        Dim action As New DimensionAnchoringRepairActionSnapshot With {.ActionName = "DrawingView.Update"}
        If viewObj Is Nothing Then
            action.Success = False
            action.Detail = "ViewObject=Nothing"
            result.RepairActions.Add(action)
            Return
        End If
        Try
            If TypeOf viewObj Is DrawingView Then
                CType(viewObj, DrawingView).Update()
            Else
                CallByName(viewObj, "Update", CallType.Method)
            End If
            action.Success = True
            action.Detail = "OK"
            Log(logger, "[ANCHOR-LAB][REPAIR] DrawingView.Update OK")
        Catch ex As Exception
            action.Success = False
            action.Detail = ex.Message
            scratch.SdkPendings += 1
            Log(logger, "[ANCHOR-LAB][REPAIR] DrawingView.Update SKIP " & ex.Message)
        End Try
        result.RepairActions.Add(action)
    End Sub

    Private Shared Sub TryDocumentUpdateAll(draftObj As Object,
                                            result As DftDimensionAnchoringLabResult,
                                            scratch As DftDimensionsAnalysisResult,
                                            logger As AppLogger,
                                            phase As String)
        If draftObj Is Nothing Then Return
        Dim action As New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "DraftDocument.UpdateAll(" & phase & ")"
        }
        Try
            If TypeOf draftObj Is DraftDocument Then
                CType(draftObj, DraftDocument).UpdateAll(True)
            Else
                CallByName(draftObj, "UpdateAll", CallType.Method, True)
            End If
            action.Success = True
            action.Detail = "OK"
            Log(logger, "[ANCHOR-LAB][REPAIR] UpdateAll OK phase=" & phase)
        Catch ex As Exception
            action.Success = False
            action.Detail = ex.Message
            scratch.SdkPendings += 1
            Log(logger, "[ANCHOR-LAB][REPAIR] UpdateAll SKIP phase=" & phase & " " & ex.Message)
        End Try
        result.RepairActions.Add(action)
    End Sub

    Private Shared Sub TryProbeDvLineReferences(inferredView As ViewDiagnosticSnapshot,
                                                candidate As ReconnectionCandidateSnapshot,
                                                result As DftDimensionAnchoringLabResult,
                                                scratch As DftDimensionsAnalysisResult,
                                                logger As AppLogger)
        If inferredView Is Nothing OrElse inferredView.Geometry Is Nothing OrElse candidate Is Nothing Then Return
        Dim geom = inferredView.Geometry
        Dim lineIndexes = New Integer() {candidate.EntityIndex, candidate.SecondEntityIndex}
        Dim details As New List(Of String)()
        For Each lineIndex In lineIndexes
            If lineIndex <= 0 Then Continue For
            Dim line = FindLine(geom, lineIndex)
            If line Is Nothing OrElse line.Obj Is Nothing Then
                details.Add("line=" & lineIndex.ToString(CultureInfo.InvariantCulture) & " missing")
                Continue For
            End If
            Dim refObj = TryResolveGraphicReference(inferredView.ViewObject, line.Obj)
            Dim refType = If(refObj Is Nothing, "Nothing", TypeName(refObj))
            details.Add("line=" & lineIndex.ToString(CultureInfo.InvariantCulture) & " ref=" & refType)
        Next
        result.RepairActions.Add(New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "DvLine2dReferenceProbe",
            .Success = details.Count > 0,
            .Detail = String.Join("; ", details.ToArray())
        })
        Log(logger, "[ANCHOR-LAB][REPAIR] DvLine2dReferenceProbe " & String.Join("; ", details.ToArray()))
    End Sub

    Private Shared Function TryResolveGraphicReference(viewObj As Object, graphicMember As Object) As Object
        If graphicMember Is Nothing Then Return Nothing
        If viewObj IsNot Nothing Then
            Try
                Dim refObj = CallByName(viewObj, "GetReferenceToGraphicMember2", CallType.Method, graphicMember)
                If refObj IsNot Nothing Then Return refObj
            Catch
            End Try
            Try
                Dim refObj = CallByName(viewObj, "GetReferenceToGraphicMember2", CallType.Get, graphicMember)
                If refObj IsNot Nothing Then Return refObj
            Catch
            End Try
        End If
        Try
            Return CallByName(graphicMember, "Reference", CallType.Get)
        Catch
            Return graphicMember
        End Try
    End Function

    Private Shared Function TryReattachToDrawingView(dimObj As Object,
                                                     viewObj As Object,
                                                     result As DftDimensionAnchoringLabResult,
                                                     scratch As DftDimensionsAnalysisResult,
                                                     logger As AppLogger) As Boolean
        Dim action As New DimensionAnchoringRepairActionSnapshot With {.ActionName = "ReattachToDrawingView"}
        If viewObj Is Nothing Then
            action.Success = False
            action.Detail = "ViewObject=Nothing"
            result.RepairActions.Add(action)
            Return False
        End If
        Try
            Dim status As Object = Nothing
            If TypeOf dimObj Is Dimension AndAlso TypeOf viewObj Is DrawingView Then
                status = CType(dimObj, Dimension).ReattachToDrawingView(CType(viewObj, DrawingView))
            Else
                status = CallByName(dimObj, "ReattachToDrawingView", CallType.Method, viewObj)
            End If
            Dim statusText = DftDimensionsAnalysisRunner.SafeStringPublic(status)
            Dim statusValue As Integer = -1
            If statusText.IndexOf("Failed", StringComparison.OrdinalIgnoreCase) >= 0 Then
                statusValue = CInt(SolidEdgeConstants.DimReattachStatusConstants.igDimReattachFailed)
            ElseIf statusText.IndexOf("Succeeded", StringComparison.OrdinalIgnoreCase) >= 0 Then
                statusValue = CInt(SolidEdgeConstants.DimReattachStatusConstants.igDimReattachSucceeded)
            Else
                Integer.TryParse(statusText, statusValue)
                If statusValue < 0 Then
                    Try
                        statusValue = Convert.ToInt32(status, CultureInfo.InvariantCulture)
                    Catch
                    End Try
                End If
            End If
            Dim succeeded = statusValue = CInt(SolidEdgeConstants.DimReattachStatusConstants.igDimReattachSucceeded)
            action.Success = succeeded
            action.Detail = "status=" & statusText & " numeric=" & statusValue.ToString(CultureInfo.InvariantCulture)
            result.RepairActions.Add(action)
            If succeeded Then
                Log(logger, "[ANCHOR-LAB][REPAIR] ReattachToDrawingView OK " & action.Detail)
            Else
                Log(logger, "[ANCHOR-LAB][REPAIR] ReattachToDrawingView FAIL " & action.Detail)
            End If
            Return succeeded
        Catch ex As Exception
            action.Success = False
            action.Detail = ex.Message
            result.RepairActions.Add(action)
            scratch.SdkPendings += 1
            Log(logger, "[ANCHOR-LAB][REPAIR] ReattachToDrawingView SKIP " & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Function TrySetKeyPointVerified(dimObj As Object,
                                                   tp As TargetSheetPoint,
                                                   beforeState As DimensionAnchoringStateSnapshot,
                                                   draftObj As Object,
                                                   result As DftDimensionAnchoringLabResult,
                                                   scratch As DftDimensionsAnalysisResult,
                                                   logger As AppLogger) As Boolean
        Dim beforeX As Double = 0R
        Dim beforeY As Double = 0R
        Dim hadBefore = TryReadDimensionKeyPoint(dimObj, tp.KeyPointIndex, beforeX, beforeY)
        If Not hadBefore AndAlso beforeState IsNot Nothing Then
            Dim prev = beforeState.KeyPoints.FirstOrDefault(Function(k) k.Index = tp.KeyPointIndex)
            If prev IsNot Nothing Then
                beforeX = prev.X
                beforeY = prev.Y
                hadBefore = True
            End If
        End If

        Dim action As New DimensionAnchoringRepairActionSnapshot With {
            .ActionName = "SetKeyPoint(" & tp.KeyPointIndex.ToString(CultureInfo.InvariantCulture) & "," &
                tp.SheetX.ToString("0.######", CultureInfo.InvariantCulture) & "," &
                tp.SheetY.ToString("0.######", CultureInfo.InvariantCulture) & ",0)"
        }
        Try
            If TypeOf dimObj Is Dimension Then
                CType(dimObj, Dimension).SetKeyPoint(tp.KeyPointIndex, tp.SheetX, tp.SheetY, 0.0R)
            Else
                CallByName(dimObj, "SetKeyPoint", CallType.Method, tp.KeyPointIndex, tp.SheetX, tp.SheetY, 0.0R)
            End If
            TryDocumentUpdateAll(draftObj, result, scratch, logger, "post-SetKeyPoint kp=" & tp.KeyPointIndex.ToString(CultureInfo.InvariantCulture))

            Dim afterX As Double = 0R
            Dim afterY As Double = 0R
            Dim readAfter = TryReadDimensionKeyPoint(dimObj, tp.KeyPointIndex, afterX, afterY)
            Dim targetDelta = Distance(tp.SheetX, tp.SheetY, afterX, afterY)
            Dim moveDelta = If(hadBefore, Distance(beforeX, beforeY, afterX, afterY), targetDelta)
            Dim moved = readAfter AndAlso (targetDelta <= KeyPointMoveEpsilon OrElse moveDelta > KeyPointMoveEpsilon)

            action.Success = moved
            action.Detail = String.Format(CultureInfo.InvariantCulture,
                "before=({0:0.######},{1:0.######}) after=({2:0.######},{3:0.######}) targetDelta={4:0.######} moveDelta={5:0.######}",
                beforeX, beforeY, afterX, afterY, targetDelta, moveDelta)
            result.RepairActions.Add(action)
            Log(logger, "[ANCHOR-LAB][REPAIR] " & action.ActionName & " " & If(moved, "MOVED", "NO_MOVE") & " " & action.Detail)
            Return moved
        Catch ex As Exception
            action.Success = False
            action.Detail = ex.Message
            result.RepairActions.Add(action)
            scratch.ComErrors += 1
            Log(logger, "[ANCHOR-LAB][REPAIR] " & action.ActionName & " FAIL " & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Function TrySetKeyPointViaDvLineGeometry(dimObj As Object,
                                                            tp As TargetSheetPoint,
                                                            inferredView As ViewDiagnosticSnapshot,
                                                            beforeState As DimensionAnchoringStateSnapshot,
                                                            draftObj As Object,
                                                            result As DftDimensionAnchoringLabResult,
                                                            scratch As DftDimensionsAnalysisResult,
                                                            logger As AppLogger) As Boolean
        If inferredView Is Nothing OrElse inferredView.Geometry Is Nothing OrElse tp.LineIndex <= 0 Then Return False
        Dim line = FindLine(inferredView.Geometry, tp.LineIndex)
        If line Is Nothing Then Return False

        Dim candidates As New List(Of SheetPoint2d)()
        candidates.Add(NearestPointOnLineSheet(line, tp.SheetX, tp.SheetY))
        AppendDvLineKeyPointCandidates(line, inferredView.ViewObject, candidates)

        Dim bestMoved As Boolean = False
        Dim attempt As Integer = 0
        For Each pt In candidates
            attempt += 1
            Dim action As New DimensionAnchoringRepairActionSnapshot With {
                .ActionName = "SetKeyPointViaDVLine(" & tp.KeyPointIndex.ToString(CultureInfo.InvariantCulture) &
                    ",line=" & tp.LineIndex.ToString(CultureInfo.InvariantCulture) & ",try=" & attempt.ToString(CultureInfo.InvariantCulture) & ")"
            }
            Try
                If TypeOf dimObj Is Dimension Then
                    CType(dimObj, Dimension).SetKeyPoint(tp.KeyPointIndex, pt.X, pt.Y, 0.0R)
                Else
                    CallByName(dimObj, "SetKeyPoint", CallType.Method, tp.KeyPointIndex, pt.X, pt.Y, 0.0R)
                End If
                TryDocumentUpdateAll(draftObj, result, scratch, logger,
                    "post-SetKeyPointViaDVLine kp=" & tp.KeyPointIndex.ToString(CultureInfo.InvariantCulture) & " try=" & attempt.ToString(CultureInfo.InvariantCulture))

                Dim afterX As Double = 0R
                Dim afterY As Double = 0R
                Dim readAfter = TryReadDimensionKeyPoint(dimObj, tp.KeyPointIndex, afterX, afterY)
                Dim targetDelta = Distance(pt.X, pt.Y, afterX, afterY)
                Dim moved = readAfter AndAlso targetDelta <= KeyPointMoveEpsilon
                action.Success = moved
                action.Detail = String.Format(CultureInfo.InvariantCulture,
                    "target=({0:0.######},{1:0.######}) after=({2:0.######},{3:0.######}) delta={4:0.######}",
                    pt.X, pt.Y, afterX, afterY, targetDelta)
                result.RepairActions.Add(action)
                Log(logger, "[ANCHOR-LAB][REPAIR] " & action.ActionName & " " & If(moved, "MOVED", "NO_MOVE") & " " & action.Detail)
                If moved Then bestMoved = True
            Catch ex As Exception
                action.Success = False
                action.Detail = ex.Message
                result.RepairActions.Add(action)
                scratch.ComErrors += 1
                Log(logger, "[ANCHOR-LAB][REPAIR] " & action.ActionName & " FAIL " & ex.Message)
            End Try
        Next
        Return bestMoved
    End Function

    Private Shared Sub AppendDvLineKeyPointCandidates(line As DrawingViewLineInfo,
                                                        viewObj As Object,
                                                        candidates As List(Of SheetPoint2d))
        If line Is Nothing OrElse line.Obj Is Nothing OrElse candidates Is Nothing Then Return
        Dim kpCount As Integer = 0
        Try
            kpCount = Convert.ToInt32(CallByName(line.Obj, "KeyPointCount", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return
        End Try
        For ki As Integer = 0 To Math.Min(kpCount - 1, 8)
            Try
                Dim vx As Double = 0R
                Dim vy As Double = 0R
                Dim vz As Double = 0R
                Dim kpType As Object = Nothing
                Dim handleType As Integer = 0
                CallByName(line.Obj, "GetKeyPoint", CallType.Method, ki, vx, vy, vz, kpType, handleType)
                Dim sx = vx
                Dim sy = vy
                If viewObj IsNot Nothing Then
                    Try
                        CallByName(viewObj, "ViewToSheet", CallType.Method, vx, vy, sx, sy)
                    Catch
                    End Try
                End If
                If Math.Abs(sx) < 0.000001R AndAlso Math.Abs(sy) < 0.000001R Then Continue For
                candidates.Add(New SheetPoint2d With {.X = sx, .Y = sy})
            Catch
            End Try
        Next
    End Sub

    Private Shared Function TryReadDimensionKeyPoint(dimObj As Object, keyPointIndex As Integer, ByRef x As Double, ByRef y As Double) As Boolean
        x = 0R : y = 0R
        If dimObj Is Nothing Then Return False
        Try
            Dim z As Double = 0R
            Dim kpType As Object = Nothing
            Dim handleType As Integer = 0
            If TypeOf dimObj Is Dimension Then
                CType(dimObj, Dimension).GetKeyPoint(keyPointIndex, x, y, z, kpType, handleType)
            Else
                CallByName(dimObj, "GetKeyPoint", CallType.Method, keyPointIndex, x, y, z, kpType, handleType)
            End If
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Shared Sub WriteStateSection(sb As StringBuilder, label As String, state As DimensionAnchoringStateSnapshot, dimSnap As DimensionDiagnosticSnapshot)
        sb.AppendLine("[" & label & "]")
        If state Is Nothing Then
            sb.AppendLine("Estado=NO_DISPONIBLE")
            sb.AppendLine()
            Return
        End If

        sb.AppendLine("StatusOfDimension=" & state.StatusOfDimension)
        sb.AppendLine("Type=" & state.DimType)
        sb.AppendLine("Value=" & state.Value)
        sb.AppendLine("PrimaryState=" & state.PrimaryState)
        sb.AppendLine("MatchClassification=" & If(state.MatchClassification, ""))
        sb.AppendLine("MeasurementAxisEx=" & state.MeasurementAxisEx)
        sb.AppendLine("GetRelatedCount=" & state.RelatedCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("GetRelatedFailed=" & state.GetRelatedFailed.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("RelatedInvalid=" & state.RelatedInvalid.ToString(CultureInfo.InvariantCulture))

        For Each rel In state.RelatedObjects
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "GetRelated[{0}] tipo={1} kind={2} valid={3} kp={4} pt=({5:0.######},{6:0.######},{7:0.######})",
                rel.Index, rel.ComType, rel.EntityKind, rel.IsValid, rel.IsKeyPoint, rel.PointX, rel.PointY, rel.PointZ))
        Next

        sb.AppendLine("KeyPointCount=" & state.KeyPointCount.ToString(CultureInfo.InvariantCulture))
        For Each kp In state.KeyPoints
            If String.IsNullOrWhiteSpace(kp.ReadError) Then
                sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                    "GetKeyPoint[{0}] pt=({1:0.######},{2:0.######},{3:0.######}) kpType={4} handleType={5}",
                    kp.Index, kp.X, kp.Y, kp.Z, kp.KeyPointTypeText, kp.HandleType))
            Else
                sb.AppendLine("GetKeyPoint[" & kp.Index.ToString(CultureInfo.InvariantCulture) & "] ERROR=" & DftDimensionsAnalysisRunner.OneLinePublic(kp.ReadError))
            End If
        Next

        If dimSnap IsNot Nothing AndAlso dimSnap.RelatedObjects.Count > 0 AndAlso state.KeyPoints.Count > 0 Then
            For Each rel In dimSnap.RelatedObjects.OrderBy(Function(r) r.Index)
                Dim kpMatch = state.KeyPoints.FirstOrDefault(Function(k) Math.Abs(k.X - rel.PointX) <= 0.000001R AndAlso Math.Abs(k.Y - rel.PointY) <= 0.000001R)
                If kpMatch IsNot Nothing Then
                    sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                        "MapaEnganche GetRelated[{0}] -> GetKeyPoint[{1}]",
                        rel.Index, kpMatch.Index))
                Else
                    sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                        "MapaEnganche GetRelated[{0}] -> GetKeyPoint[{1}] (default)",
                        rel.Index, DefaultAttachmentKeyPointIndex(rel.Index)))
                End If
            Next
        End If

        If dimSnap IsNot Nothing Then
            sb.AppendLine("VistaInferida=" & If(dimSnap.InferredViewName, ""))
            sb.AppendLine("VistaTipo=" & If(dimSnap.InferredViewKind, ""))
        End If
        sb.AppendLine()
    End Sub

    Private Shared Sub WriteRepairActionsSection(sb As StringBuilder, result As DftDimensionAnchoringLabResult)
        sb.AppendLine("[REPARACION_EXPERIMENTAL]")
        sb.AppendLine("RepairMode=" & DescribeRepairModePublic(result))
        sb.AppendLine("ApplyRepairAttempted=" & result.ApplyRepairAttempted.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("RepairApplied=" & result.RepairApplied.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("RepairSkippedReason=" & If(result.RepairSkippedReason, ""))
        sb.AppendLine("Nota=El DFT no se guarda automaticamente")
        For Each action In result.RepairActions
            sb.AppendLine("Accion=" & action.ActionName & " success=" & action.Success.ToString(CultureInfo.InvariantCulture) & " detail=" & DftDimensionsAnalysisRunner.OneLinePublic(action.Detail))
        Next
        sb.AppendLine()
    End Sub

    Private Shared Sub WriteAnchorSearchSection(sb As StringBuilder, dimSnap As DimensionDiagnosticSnapshot)
        sb.AppendLine("[DIAGNOSTICO_BUSQUEDA_ANCLAS]")
        If dimSnap Is Nothing OrElse dimSnap.AnchorSearchDiagnostics.Count = 0 Then
            sb.AppendLine("Sin datos (sin anclas o sin geometria DV)")
            sb.AppendLine()
            Return
        End If
        For Each diag In dimSnap.AnchorSearchDiagnostics
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "Ancla[{0}] pt=({1:0.######},{2:0.######}) eje={3} tolPrim={4:0.######} tolFall={5:0.######}",
                diag.AnchorIndex, diag.AnchorX, diag.AnchorY, diag.MeasurementAxis, diag.TolerancePrimary, diag.ToleranceFallback))
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "  CualquierLinea idx={0} dist={1:0.######} orient={2} mid=({3:0.######},{4:0.######})",
                diag.NearestAnyLineIndex,
                If(Double.IsNaN(diag.NearestAnyDistance), -1.0R, diag.NearestAnyDistance),
                diag.NearestAnyOrientation, diag.NearestAnyMidX, diag.NearestAnyMidY))
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "  Perpendicular idx={0} dist={1:0.######}",
                diag.NearestPerpendicularLineIndex,
                If(Double.IsNaN(diag.NearestPerpendicularDistance), -1.0R, diag.NearestPerpendicularDistance)))
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "  EjeAlineado idx={0} distEje={1:0.######} lineasEnTolFall={2} paresANCHOR_PAIR={3}",
                diag.NearestAxisLineIndex,
                If(Double.IsNaN(diag.NearestAxisDistance), -1.0R, diag.NearestAxisDistance),
                diag.LinesWithinFallback, diag.AnchorPairCandidatesBuilt))
        Next
        sb.AppendLine()
    End Sub

    Private Shared Sub WriteCandidatesSection(sb As StringBuilder, dimSnap As DimensionDiagnosticSnapshot)
        sb.AppendLine("[CANDIDATOS_RECONEXION]")
        If dimSnap Is Nothing OrElse dimSnap.Candidates.Count = 0 Then
            sb.AppendLine("Ninguno")
            sb.AppendLine()
            Return
        End If
        For Each c In dimSnap.Candidates.OrderBy(Function(x) x.Rank)
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "rank={0} score={1:0.###} strategy={2} kind={3} idx={4} second={5}:{6} kp={7}/{8} fitErr={9:0.######} lengthMode={10} perpPen={11:0.###} target=({12:0.######},{13:0.######})-({14:0.######},{15:0.######}) view={16} desc={17}",
                c.Rank, c.Score, If(c.MatchStrategy, ""), c.EntityKind, c.EntityIndex, c.SecondEntityKind, c.SecondEntityIndex,
                c.AttachmentKeyPointIndex0, c.AttachmentKeyPointIndex1, c.AnchorFitError, If(c.LengthValidationMode, ""),
                c.PerpendicularPenaltyTotal, c.TargetSheetX0, c.TargetSheetY0, c.TargetSheetX1, c.TargetSheetY1,
                c.ViewName, c.Description))
        Next
        sb.AppendLine()
    End Sub

    Private Shared Sub WriteSummarySection(sb As StringBuilder, result As DftDimensionAnchoringLabResult)
        sb.AppendLine("[SUMMARY]")
        sb.AppendLine("Success=" & result.Success.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Hoja=" & result.SheetName & " trabajo=" & result.SheetIndex.ToString(CultureInfo.InvariantCulture) & " com=" & result.ComSheetIndex.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cota indice=" & result.DimensionIndex.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Modo=" & If(result.ApplyRepairAttempted, DescribeRepairModePublic(result), "SOLO_LECTURA"))
        If result.Before IsNot Nothing AndAlso (result.After IsNot Nothing OrElse result.AfterOriginal IsNot Nothing) Then
            Dim afterOriginal = If(result.AfterOriginal, result.After)
            sb.AppendLine("Antes PrimaryState=" & result.Before.PrimaryState & " Status=" & result.Before.StatusOfDimension)
            sb.AppendLine("Despues Original PrimaryState=" & afterOriginal.PrimaryState & " Status=" & afterOriginal.StatusOfDimension)
            sb.AppendLine("Antes RelatedInvalid=" & result.Before.RelatedInvalid.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Despues Original RelatedInvalid=" & afterOriginal.RelatedInvalid.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("RepairApplied=" & result.RepairApplied.ToString(CultureInfo.InvariantCulture))
            If result.AdboNewDimensionIndex > 0 Then
                sb.AppendLine("AdboNewDimensionIndex=" & result.AdboNewDimensionIndex.ToString(CultureInfo.InvariantCulture))
                sb.AppendLine("AdboRecreateSucceeded=" & result.AdboRecreateSucceeded.ToString(CultureInfo.InvariantCulture))
            End If
            If result.AfterAdbo IsNot Nothing Then
                sb.AppendLine("Despues ADBO PrimaryState=" & result.AfterAdbo.PrimaryState & " Status=" & result.AfterAdbo.StatusOfDimension)
                sb.AppendLine("Despues ADBO RelatedInvalid=" & result.AfterAdbo.RelatedInvalid.ToString(CultureInfo.InvariantCulture))
                sb.AppendLine("Despues ADBO Value=" & result.AfterAdbo.Value)
            End If
            AppendKeyPointDeltaSummary(sb, result.Before, afterOriginal, 1)
            AppendKeyPointDeltaSummary(sb, result.Before, afterOriginal, 3)
        ElseIf result.Before IsNot Nothing Then
            sb.AppendLine("PrimaryState=" & result.Before.PrimaryState & " Status=" & result.Before.StatusOfDimension)
        End If
        sb.AppendLine("LogPath=" & result.LogPath)
    End Sub

    Private Shared Sub AppendKeyPointDeltaSummary(sb As StringBuilder,
                                                  beforeState As DimensionAnchoringStateSnapshot,
                                                  afterState As DimensionAnchoringStateSnapshot,
                                                  keyPointIndex As Integer)
        Dim beforeKp = beforeState?.KeyPoints.FirstOrDefault(Function(k) k.Index = keyPointIndex)
        Dim afterKp = afterState?.KeyPoints.FirstOrDefault(Function(k) k.Index = keyPointIndex)
        If beforeKp Is Nothing OrElse afterKp Is Nothing Then Return
        Dim delta = Distance(beforeKp.X, beforeKp.Y, afterKp.X, afterKp.Y)
        sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
            "KpDelta[{0}] before=({1:0.######},{2:0.######}) after=({3:0.######},{4:0.######}) move={5:0.######}",
            keyPointIndex, beforeKp.X, beforeKp.Y, afterKp.X, afterKp.Y, delta))
    End Sub

    Private Class SheetCatalogEntry
        Public Property ComIndex As Integer
        Public Property Name As String
        Public Property IsTemplate As Boolean
        Public Property WorkingOrdinal As Integer
        Public Property DimensionCount As Integer
        Public Property SheetObject As Object
    End Class

    Private Shared Function BuildSheetCatalog(sheets As Object) As List(Of SheetCatalogEntry)
        Dim catalog As New List(Of SheetCatalogEntry)()
        Dim sheetCount As Integer = DftDimensionsAnalysisRunner.SafeCountPublic(sheets)
        Dim workingOrdinal As Integer = 0
        For si As Integer = 1 To sheetCount
            Dim sheet As Object = DftDimensionsAnalysisRunner.SafeItemPublic(sheets, si)
            If sheet Is Nothing Then Continue For
            Dim sheetName As String = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Name")),
                "Sheet_" & si.ToString(CultureInfo.InvariantCulture))
            Dim isTemplate = DftDimensionsAnalysisRunner.ShouldSkipSheetPublic(sheetName)
            Dim dimCount = GetSheetDimensionCount(sheet)
            Dim entry As New SheetCatalogEntry With {
                .ComIndex = si,
                .Name = sheetName,
                .IsTemplate = isTemplate,
                .DimensionCount = dimCount,
                .SheetObject = sheet
            }
            If Not isTemplate Then
                workingOrdinal += 1
                entry.WorkingOrdinal = workingOrdinal
            End If
            catalog.Add(entry)
        Next
        Return catalog
    End Function

    Private Shared Function GetSheetDimensions(sheet As Object) As Object
        If sheet Is Nothing Then Return Nothing
        Try
            If TypeOf sheet Is Sheet Then Return CType(sheet, Sheet).Dimensions
            Return CallByName(sheet, "Dimensions", CallType.Get)
        Catch
            Return DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Dimensions")
        End Try
    End Function

    Private Shared Function GetSheetDimensionCount(sheet As Object) As Integer
        Return DftDimensionsAnalysisRunner.SafeCountPublic(GetSheetDimensions(sheet))
    End Function

    Private Shared Function TryResolveSheet(catalog As List(Of SheetCatalogEntry),
                                          options As DftDimensionAnchoringLabOptions,
                                          ByRef resolved As SheetCatalogEntry,
                                          ByRef errorText As String) As Boolean
        resolved = Nothing
        errorText = Nothing
        If catalog Is Nothing OrElse catalog.Count = 0 Then
            errorText = "El DFT no tiene hojas."
            Return False
        End If

        If Not String.IsNullOrWhiteSpace(options.SheetName) Then
            resolved = catalog.FirstOrDefault(Function(s) String.Equals(s.Name, options.SheetName.Trim(), StringComparison.OrdinalIgnoreCase))
            If resolved Is Nothing Then
                errorText = "No existe la hoja con nombre '" & options.SheetName.Trim() & "'." & BuildSheetCatalogText(catalog)
                Return False
            End If
            Return True
        End If

        Dim requested = Math.Max(1, options.SheetIndex)
        resolved = catalog.FirstOrDefault(Function(s) Not s.IsTemplate AndAlso s.WorkingOrdinal = requested)
        If resolved IsNot Nothing Then Return True

        resolved = catalog.FirstOrDefault(Function(s) s.ComIndex = requested)
        If resolved IsNot Nothing AndAlso Not resolved.IsTemplate Then Return True

        errorText = "Indice de hoja de trabajo fuera de rango: " & requested.ToString(CultureInfo.InvariantCulture) &
            "/" & catalog.Where(Function(s) Not s.IsTemplate).Count().ToString(CultureInfo.InvariantCulture) &
            "." & BuildSheetCatalogText(catalog)
        Return False
    End Function

    Private Shared Function BuildDimensionRangeError(requestedDim As Integer,
                                                     dimCount As Integer,
                                                     sheet As SheetCatalogEntry,
                                                     catalog As List(Of SheetCatalogEntry)) As String
        Return "Indice de cota fuera de rango: " & requestedDim.ToString(CultureInfo.InvariantCulture) & "/" &
            dimCount.ToString(CultureInfo.InvariantCulture) & " en hoja '" & sheet.Name & "' (com=" &
            sheet.ComIndex.ToString(CultureInfo.InvariantCulture) & ", trabajo=" &
            sheet.WorkingOrdinal.ToString(CultureInfo.InvariantCulture) & ")." & BuildSheetCatalogText(catalog)
    End Function

    Private Shared Function BuildSheetCatalogText(catalog As IEnumerable(Of SheetCatalogEntry)) As String
        Dim lines = catalog.Select(Function(s)
                                       Return " com=" & s.ComIndex.ToString(CultureInfo.InvariantCulture) &
                                           " nombre=" & s.Name &
                                           " plantilla=" & s.IsTemplate.ToString(CultureInfo.InvariantCulture) &
                                           " trabajo=" & If(s.WorkingOrdinal > 0, s.WorkingOrdinal.ToString(CultureInfo.InvariantCulture), "-") &
                                           " cotas=" & s.DimensionCount.ToString(CultureInfo.InvariantCulture)
                                   End Function).ToArray()
        Return Environment.NewLine & "Hojas: " & String.Join(" | ", lines)
    End Function

    Private Shared Sub LogSheetCatalog(logger As AppLogger, catalog As IEnumerable(Of SheetCatalogEntry))
        For Each entry In catalog
            Log(logger, "[ANCHOR-LAB][SHEET] com=" & entry.ComIndex.ToString(CultureInfo.InvariantCulture) &
                " nombre=" & entry.Name & " plantilla=" & entry.IsTemplate.ToString(CultureInfo.InvariantCulture) &
                " trabajo=" & If(entry.WorkingOrdinal > 0, entry.WorkingOrdinal.ToString(CultureInfo.InvariantCulture), "-") &
                " cotas=" & entry.DimensionCount.ToString(CultureInfo.InvariantCulture))
        Next
    End Sub

    Private Shared Sub WriteFailureLog(result As DftDimensionAnchoringLabResult,
                                       options As DftDimensionAnchoringLabOptions,
                                       scratch As DftDimensionsAnalysisResult,
                                       errorText As String,
                                       logger As AppLogger)
        Try
            Dim report As New StringBuilder()
            report.Append(DftDimensionsAnalysisReportWriter.BuildAnchoringLabHeader(result))
            report.AppendLine("[ERROR]")
            report.AppendLine(DftDimensionsAnalysisRunner.OneLinePublic(errorText))
            report.AppendLine()
            report.AppendLine("[CATALOGO_HOJAS]")
            For Each entry In result.SheetCatalog
                report.AppendLine(String.Format(CultureInfo.InvariantCulture,
                    "com={0} nombre={1} plantilla={2} trabajo={3} cotas={4}",
                    entry.ComIndex, entry.Name, entry.IsTemplate, If(entry.WorkingOrdinal > 0, entry.WorkingOrdinal.ToString(CultureInfo.InvariantCulture), "-"), entry.DimensionCount))
            Next
            result.LogPath = DftDimensionsAnalysisReportWriter.BuildAnchoringLabLogPath(result.DftPath)
            DftDimensionsAnalysisReportWriter.Save(result.LogPath, report.ToString())
            Log(logger, "[ANCHOR-LAB][ERROR_LOG] " & result.LogPath)
        Catch
        End Try
    End Sub

    Private Shared Sub Log(logger As AppLogger, message As String)
        If logger Is Nothing Then Return
        logger.Log(message)
    End Sub

    Private Shared Sub TryReleaseCom(obj As Object)
        If obj Is Nothing Then Return
        Try
            If Marshal.IsComObject(obj) Then Marshal.ReleaseComObject(obj)
        Catch
        End Try
    End Sub
End Class
