Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.DraftCoordinates
Imports SolidEdgeDraft

Public NotInheritable Class CoordRange0Engine
    Private Const RowToleranceMeters As Double = 0.0005R
    Private Const MarginBaseH As Double = 0.00895R
    Private Const LaneSpacingH As Double = 0.01R
    Private Const LaneLevelChain As Integer = 1
    Private Const TypedRangeMethod As String = "TypedCOM:SolidEdgeFrameworkSupport.Dimension.Range"
    Private Const BodySheetSourceConstant As String = "CERTIFIED_GEOMETRY_POINTS"
    Private Const TargetSheetSourceConstant As String = "CERTIFIED_SHEET_GEOMETRY"

    Private Sub New()
    End Sub

    Public Shared Sub RunOnCopy(workPath As String,
                                originalPath As String,
                                sessionFolder As String,
                                logger As AppLogger)
        If String.IsNullOrWhiteSpace(workPath) OrElse Not File.Exists(workPath) Then
            Throw New FileNotFoundException("Copia DFT no encontrada.", workPath)
        End If
        If String.Equals(Path.GetFullPath(workPath), Path.GetFullPath(originalPath), StringComparison.OrdinalIgnoreCase) Then
            Throw New InvalidOperationException("Abortado: la ruta de trabajo coincide con el DFT original.")
        End If

        Dim result As New CoordRange0Result With {
            .OriginalPath = originalPath,
            .WorkPath = workPath,
            .SessionFolder = sessionFolder,
            .BodySheetSource = BodySheetSourceConstant,
            .TargetSheetSource = TargetSheetSourceConstant
        }

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim createdApp As Boolean = False

        Try
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                workPath, app, draftObj, createdApp,
                logger:=Sub(m) logger.Log("[COORD_RANGE0][DFT] " & m),
                activate:=True, visible:=True, allowFileNameMatch:=False) Then
                Throw New InvalidOperationException("No se pudo abrir la copia DFT en Solid Edge: " & workPath)
            End If

            Dim draft As DraftDocument = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento de trabajo no es DraftDocument.")

            Dim openedPath As String = Path.GetFullPath(Convert.ToString(CallByName(draft, "FullName", CallType.Get)))
            If String.Equals(openedPath, Path.GetFullPath(originalPath), StringComparison.OrdinalIgnoreCase) Then
                Throw New InvalidOperationException("Abortado: Solid Edge abrió el DFT original en lugar de la copia.")
            End If
            result.OpenedPath = openedPath
            result.CreatedSolidEdgeInstance = createdApp

            Dim subject = SelectExperimentSubject(draft, logger)
            If subject Is Nothing Then
                Throw New InvalidOperationException("No se encontró una vista ortogonal con dos círculos certificados y un bbox Sheet certificado para el ensayo.")
            End If

            PopulateStaticResult(result, subject, logger)

            If subject.CircleA Is Nothing OrElse subject.CircleB Is Nothing Then
                Throw New InvalidOperationException("No hay círculos certificados suficientes para crear H1.")
            End If
            If Not subject.CircleA.ResolverSuccess OrElse Not subject.CircleB.ResolverSuccess Then
                Throw New InvalidOperationException("Abortado: alguno de los puntos H1 no fue obtenido mediante ViewLocal -> Sheet certificada.")
            End If

            Dim dims As Object = subject.Sheet.Dimensions
            If dims Is Nothing Then Throw New InvalidOperationException("Sheet.Dimensions no disponible.")

            Dim createdDim As Object = Nothing
            Dim creationMethod As String = ""
            Dim createdOk = DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
                dims,
                subject.CircleA.SourceObject,
                subject.CircleB.SourceObject,
                subject.CircleA.SheetCenter.X,
                subject.CircleA.SheetCenter.Y,
                subject.CircleB.SheetCenter.X,
                subject.CircleB.SheetCenter.Y,
                logger,
                "COORD_RANGE0_H1",
                True,
                createdDim,
                creationMethod)

            result.DimensionCreateMethod = creationMethod
            result.DimensionCreateOk = createdOk AndAlso createdDim IsNot Nothing
            If Not result.DimensionCreateOk Then
                result.ExperimentSummaryClassification = "EXPERIMENT_FAILED"
                result.ExperimentSummaryReason = "No se pudo crear la dimensión diagnóstica H1 con AddDistanceBetweenObjectsGeneric."
                Throw New InvalidOperationException(result.ExperimentSummaryReason)
            End If

            ReadRangeData(result, subject, createdDim)
            EvaluateSummaryClassification(result)

            Try
                draft.Save()
                logger.Log("[COORD_RANGE0][SAVE] " & workPath)
            Catch ex As Exception
                result.SaveWarning = ex.Message
                logger.Log("[COORD_RANGE0][SAVE][WARN] " & ex.Message)
            End Try
        Finally
            WriteCsv(sessionFolder, result, logger)
            WriteSummary(sessionFolder, result, logger)
            Try
                If createdApp AndAlso app IsNot Nothing Then CallByName(app, "Quit", CallType.Method)
            Catch
            End Try
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Sub

    Private Shared Sub PopulateStaticResult(result As CoordRange0Result,
                                            subject As CoordRange0Subject,
                                            logger As AppLogger)
        result.ViewName = subject.ViewName
        result.ViewIndex = subject.ViewIndex
        result.BodySheetMinX = subject.CertifiedGeometrySheetRange.MinX
        result.BodySheetMinY = subject.CertifiedGeometrySheetRange.MinY
        result.BodySheetMaxX = subject.CertifiedGeometrySheetRange.MaxX
        result.BodySheetMaxY = subject.CertifiedGeometrySheetRange.MaxY
        result.TargetSheetX = subject.TargetSheet.X
        result.TargetSheetY = subject.TargetSheet.Y
        result.CertifiedGeometryPointCount = subject.CertifiedGeometryPointCount
        result.CertifiedGeometryRejectedPointCount = subject.CertifiedGeometryRejectedPointCount

        result.ViewSnapshot = DftSheetCoordinateResolver.CaptureDrawingViewSnapshot(subject.ViewObject, subject.ViewIndex)
        If result.ViewSnapshot IsNot Nothing Then
            result.ScaleFactor = result.ViewSnapshot.ScaleFactor
            result.RotationAngle = result.ViewSnapshot.RotationAngle
            result.OriginX = result.ViewSnapshot.OriginX
            result.OriginY = result.ViewSnapshot.OriginY
            result.OriginAvailable = result.ViewSnapshot.OriginAvailable
        End If

        result.H1Object1Type = If(subject.CircleA.SourceObject Is Nothing, "", TypeName(subject.CircleA.SourceObject))
        result.H1Object2Type = If(subject.CircleB.SourceObject Is Nothing, "", TypeName(subject.CircleB.SourceObject))

        result.H1ARawX = subject.CircleA.RawCenter.X
        result.H1ARawY = subject.CircleA.RawCenter.Y
        result.H1ASheetX = subject.CircleA.SheetCenter.X
        result.H1ASheetY = subject.CircleA.SheetCenter.Y
        result.H1BRawX = subject.CircleB.RawCenter.X
        result.H1BRawY = subject.CircleB.RawCenter.Y
        result.H1BSheetX = subject.CircleB.SheetCenter.X
        result.H1BSheetY = subject.CircleB.SheetCenter.Y
        result.H1AResolverMethod = subject.CircleA.ResolverMethod
        result.H1BResolverMethod = subject.CircleB.ResolverMethod

        result.KnownRawX = subject.CircleA.RawCenter.X
        result.KnownRawY = subject.CircleA.RawCenter.Y
        result.KnownResolverSheetX = subject.CircleA.SheetCenter.X
        result.KnownResolverSheetY = subject.CircleA.SheetCenter.Y
        result.KnownExistingSheetX = subject.CircleA.ExistingExtractorCenterX
        result.KnownExistingSheetY = subject.CircleA.ExistingExtractorCenterY
        result.KnownDeltaX = subject.CircleA.SheetCenter.X - subject.CircleA.ExistingExtractorCenterX
        result.KnownDeltaY = subject.CircleA.SheetCenter.Y - subject.CircleA.ExistingExtractorCenterY
        result.KnownResolverMethod = subject.CircleA.ResolverMethod
        result.KnownResolverFailure = subject.CircleA.ResolverFailure

        result.CircleAExtractorCenterX = subject.CircleA.ExistingExtractorCenterX
        result.CircleAExtractorCenterY = subject.CircleA.ExistingExtractorCenterY
        result.CircleACertifiedSheetCenterX = subject.CircleA.SheetCenter.X
        result.CircleACertifiedSheetCenterY = subject.CircleA.SheetCenter.Y
        result.CircleADeltaExtractorVsCertifiedX = subject.CircleA.ExistingExtractorCenterX - subject.CircleA.SheetCenter.X
        result.CircleADeltaExtractorVsCertifiedY = subject.CircleA.ExistingExtractorCenterY - subject.CircleA.SheetCenter.Y
        result.CircleAExtractorCenterProvenance = subject.CircleA.ExtractorCenterProvenance

        result.CircleBExtractorCenterX = subject.CircleB.ExistingExtractorCenterX
        result.CircleBExtractorCenterY = subject.CircleB.ExistingExtractorCenterY
        result.CircleBCertifiedSheetCenterX = subject.CircleB.SheetCenter.X
        result.CircleBCertifiedSheetCenterY = subject.CircleB.SheetCenter.Y
        result.CircleBDeltaExtractorVsCertifiedX = subject.CircleB.ExistingExtractorCenterX - subject.CircleB.SheetCenter.X
        result.CircleBDeltaExtractorVsCertifiedY = subject.CircleB.ExistingExtractorCenterY - subject.CircleB.SheetCenter.Y
        result.CircleBExtractorCenterProvenance = subject.CircleB.ExtractorCenterProvenance

        Dim rtViewFinal As ViewPoint
        Dim rtV1 As DftCoordinatePointDiagnostic = Nothing
        Dim rtV2 As DftCoordinatePointDiagnostic = Nothing
        If DftSheetCoordinateResolver.TryRoundTripViewToSheetToView(subject.ViewObject,
            subject.CircleA.RawCenter, rtViewFinal, rtV1, rtV2, subject.ViewIndex) Then
            result.RoundTripViewErrorX = rtViewFinal.X - subject.CircleA.RawCenter.X
            result.RoundTripViewErrorY = rtViewFinal.Y - subject.CircleA.RawCenter.Y
        Else
            result.RoundTripViewErrorX = Double.NaN
            result.RoundTripViewErrorY = Double.NaN
        End If

        Dim rtSheetFinal As SheetPoint
        Dim rtS1 As DftCoordinatePointDiagnostic = Nothing
        Dim rtS2 As DftCoordinatePointDiagnostic = Nothing
        If DftSheetCoordinateResolver.TryRoundTripSheetToViewToSheet(subject.ViewObject,
            subject.CircleA.SheetCenter, rtSheetFinal, rtS1, rtS2, subject.ViewIndex) Then
            result.RoundTripSheetErrorX = rtSheetFinal.X - subject.CircleA.SheetCenter.X
            result.RoundTripSheetErrorY = rtSheetFinal.Y - subject.CircleA.SheetCenter.Y
        Else
            result.RoundTripSheetErrorX = Double.NaN
            result.RoundTripSheetErrorY = Double.NaN
        End If

        Dim viewRangeMinX As Double = Double.NaN
        Dim viewRangeMinY As Double = Double.NaN
        Dim viewRangeMaxX As Double = Double.NaN
        Dim viewRangeMaxY As Double = Double.NaN
        result.DrawingViewRangeRawReadOk = DrawingViewGeometryExtractor.TryReadViewRangeForLab(subject.ViewObject, logger, viewRangeMinX, viewRangeMinY, viewRangeMaxX, viewRangeMaxY, "[COORD_RANGE0][VIEW_RANGE]")
        If result.DrawingViewRangeRawReadOk Then
            result.DrawingViewRangeRawMinX = viewRangeMinX
            result.DrawingViewRangeRawMinY = viewRangeMinY
            result.DrawingViewRangeRawMaxX = viewRangeMaxX
            result.DrawingViewRangeRawMaxY = viewRangeMaxY

            Dim dvSheet As SheetRange
            Dim dvDiag As New DftCoordinateRangeDiagnostic()
            result.DrawingViewRangeAsViewToSheetOk = DftSheetCoordinateResolver.TryViewRangeToSheet(subject.ViewObject,
                New ViewRange(viewRangeMinX, viewRangeMinY, viewRangeMaxX, viewRangeMaxY),
                dvSheet,
                dvDiag,
                subject.ViewIndex)
            result.DrawingViewRangeTransformMethod = dvDiag.MethodUsed
            result.DrawingViewRangeTransformFailure = dvDiag.FailureReason
            If result.DrawingViewRangeAsViewToSheetOk Then
                result.DrawingViewRangeSheetMinX = dvSheet.MinX
                result.DrawingViewRangeSheetMinY = dvSheet.MinY
                result.DrawingViewRangeSheetMaxX = dvSheet.MaxX
                result.DrawingViewRangeSheetMaxY = dvSheet.MaxY
            End If
        End If
    End Sub

    Private Shared Sub ReadRangeData(result As CoordRange0Result,
                                     subject As CoordRange0Subject,
                                     createdDim As Object)
        Dim raw As RawDimensionRange
        result.RangeReadOk = DftSheetCoordinateResolver.TryReadDimensionRangeRaw(createdDim, raw, result.RangeReadFailure, result.RangeReadMethod)
        If result.RangeReadOk Then
            result.RawMinX = raw.MinX
            result.RawMinY = raw.MinY
            result.RawMaxX = raw.MaxX
            result.RawMaxY = raw.MaxY
            result.RawWidth = raw.Width
            result.RawHeight = raw.Height
        End If

        If result.RangeReadOk Then
            result.HypothesisAOk = True
            result.HypothesisA = New SheetRange(raw.MinX, raw.MinY, raw.MaxX, raw.MaxY)
            result.HypothesisAReason = "Interpretación diagnóstica identidad Raw -> Sheet."
            PopulateHypothesisMetrics(result.HypothesisA, subject, result.HypothesisAIntersectsBody, result.HypothesisAContainsTarget,
                                      result.HypothesisADistanceToBodyCenter, result.HypothesisADistanceToTarget, result.HypothesisAWithinReasonableArea)
        End If

        If result.RangeReadOk Then
            Dim diag As New DftCoordinateRangeDiagnostic()
            Dim bRange As SheetRange
            result.HypothesisBDiagnostic = diag
            result.HypothesisBOk = DftSheetCoordinateResolver.TryViewRangeToSheet(subject.ViewObject,
                raw.AsViewRangeForDiagnosticsOnly(),
                bRange,
                diag,
                subject.ViewIndex)
            result.HypothesisBReason = If(result.HypothesisBOk,
                "Interpretación diagnóstica Raw -> ViewLocal -> ViewToSheet(4 esquinas).",
                diag.FailureReason)
            If result.HypothesisBOk Then
                result.HypothesisB = bRange
                PopulateHypothesisMetrics(result.HypothesisB, subject, result.HypothesisBIntersectsBody, result.HypothesisBContainsTarget,
                                          result.HypothesisBDistanceToBodyCenter, result.HypothesisBDistanceToTarget, result.HypothesisBWithinReasonableArea)
                PopulateCornerMetrics(result, raw, diag)
            End If
        End If

        Dim context As New DftDimensionRangeDiagnosticContext With {
            .HasBodySheet = True,
            .BodySheet = subject.CertifiedGeometrySheetRange,
            .HasTargetSheet = True,
            .TargetSheet = subject.TargetSheet
        }
        context.KnownGeometrySheetPoints.Add(subject.CircleA.SheetCenter)
        context.KnownGeometrySheetPoints.Add(subject.CircleB.SheetCenter)

        If result.RangeReadOk AndAlso String.Equals(result.RangeReadMethod, TypedRangeMethod, StringComparison.OrdinalIgnoreCase) Then
            result.ClassificationResult = DftDimensionRangeDiagnostics.ClassifyRawDimensionRange(
                New RawDimensionRange(result.RawMinX, result.RawMinY, result.RawMaxX, result.RawMaxY),
                subject.ViewObject,
                context,
                subject.ViewIndex)
            result.DiagnosticClassification = result.ClassificationResult.Classification.ToString()
            result.ClassificationReason = result.ClassificationResult.ClassificationReason
        ElseIf result.RangeReadOk Then
            result.DiagnosticClassification = "INCONCLUSIVE_RANGE_READ_METHOD"
            result.ClassificationReason = "La lectura de Dimension.Range no fue TypedCOM; no se certifica ninguna conclusión sobre el sistema de coordenadas."
        Else
            result.DiagnosticClassification = "RANGE_READ_FAILED"
            result.ClassificationReason = result.RangeReadFailure
        End If
    End Sub

    Private Shared Sub PopulateCornerMetrics(result As CoordRange0Result,
                                             raw As RawDimensionRange,
                                             diag As DftCoordinateRangeDiagnostic)
        Dim vr = raw.AsViewRangeForDiagnosticsOnly()
        result.RawP1X = vr.TopLeft.X : result.RawP1Y = vr.TopLeft.Y
        result.RawP2X = vr.TopRight.X : result.RawP2Y = vr.TopRight.Y
        result.RawP3X = vr.BottomRight.X : result.RawP3Y = vr.BottomRight.Y
        result.RawP4X = vr.BottomLeft.X : result.RawP4Y = vr.BottomLeft.Y

        If diag Is Nothing OrElse diag.Corners Is Nothing Then Return
        For Each c In diag.Corners
            If c Is Nothing Then Continue For
            Select Case If(c.CornerName, "").ToUpperInvariant()
                Case "TOPLEFT"
                    result.SheetP1X = c.ResultX : result.SheetP1Y = c.ResultY
                Case "TOPRIGHT"
                    result.SheetP2X = c.ResultX : result.SheetP2Y = c.ResultY
                Case "BOTTOMRIGHT"
                    result.SheetP3X = c.ResultX : result.SheetP3Y = c.ResultY
                Case "BOTTOMLEFT"
                    result.SheetP4X = c.ResultX : result.SheetP4Y = c.ResultY
            End Select
        Next
    End Sub

    Private Shared Sub PopulateHypothesisMetrics(range As SheetRange,
                                                 subject As CoordRange0Subject,
                                                 ByRef intersectsBody As Boolean,
                                                 ByRef containsTarget As Boolean,
                                                 ByRef distanceToBodyCenter As Double,
                                                 ByRef distanceToTarget As Double,
                                                 ByRef withinReasonableArea As Boolean)
        intersectsBody = subject.CertifiedGeometrySheetRange.Intersects(range)
        containsTarget = range.ContainsPoint(subject.TargetSheet)
        distanceToBodyCenter = Distance(range.Center, subject.CertifiedGeometrySheetRange.Center)
        distanceToTarget = Distance(range.Center, subject.TargetSheet)

        Dim inflate = Math.Max(Math.Max(subject.CertifiedGeometrySheetRange.Width, subject.CertifiedGeometrySheetRange.Height), 0.05R)
        Dim reasonable = New SheetRange(subject.CertifiedGeometrySheetRange.MinX - inflate,
                                        subject.CertifiedGeometrySheetRange.MinY - inflate,
                                        subject.CertifiedGeometrySheetRange.MaxX + inflate,
                                        subject.CertifiedGeometrySheetRange.MaxY + inflate)
        withinReasonableArea = reasonable.ContainsRange(range)
    End Sub

    Private Shared Function SelectExperimentSubject(draft As DraftDocument,
                                                    logger As AppLogger) As CoordRange0Subject
        Dim sheetsObj As Object = draft.Sheets
        Dim sheetCount As Integer = SafeCount(sheetsObj)
        Dim candidates As New List(Of CoordRange0Subject)()

        For si As Integer = 1 To sheetCount
            Dim sheet As Sheet = TryCast(CallByName(sheetsObj, "Item", CallType.Method, si), Sheet)
            If sheet Is Nothing Then Continue For
            Dim viewsObj As Object = sheet.DrawingViews
            Dim viewCount As Integer = SafeCount(viewsObj)
            For vi As Integer = 1 To viewCount
                Dim viewObj As Object = CallByName(viewsObj, "Item", CallType.Method, vi)
                If viewObj Is Nothing Then Continue For

                Dim extractorInfo As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(viewObj, logger)
                If extractorInfo IsNot Nothing AndAlso extractorInfo.IsIsometric Then Continue For
                If IsViewIsometricByDirectInspection(viewObj) Then Continue For

                Dim subject = TryBuildSubject(sheet, viewObj, vi, extractorInfo, logger)
                If subject Is Nothing Then Continue For
                candidates.Add(subject)
            Next
        Next

        Return candidates.
            OrderByDescending(Function(c) c.CircleCountInRow).
            ThenByDescending(Function(c) c.CertifiedGeometrySheetRange.Width * c.CertifiedGeometrySheetRange.Height).
            ThenBy(Function(c) c.ViewIndex).
            FirstOrDefault()
    End Function

    Private Shared Function TryBuildSubject(sheet As Sheet,
                                            viewObj As Object,
                                            declaredViewIndex As Integer,
                                            extractorInfo As DrawingViewGeometryInfo,
                                            logger As AppLogger) As CoordRange0Subject
        Dim certifiedCircles = BuildCertifiedCircles(viewObj, declaredViewIndex, extractorInfo)
        If certifiedCircles.Count < 2 Then Return Nothing

        Dim geometryPoints As New List(Of SheetPoint)()
        Dim rejectedCount As Integer = 0
        AppendCertifiedGeometryPoints(viewObj, declaredViewIndex, geometryPoints, rejectedCount)
        If geometryPoints.Count < 2 Then Return Nothing

        Dim bbox As SheetRange
        If Not TryBuildRangeFromPoints(geometryPoints, bbox) Then Return Nothing

        Dim bestRow As List(Of CoordRange0CertifiedCircle) = Nothing
        For Each group In certifiedCircles.GroupBy(Function(c) CInt(Math.Round(c.SheetCenter.Y / RowToleranceMeters, MidpointRounding.AwayFromZero)))
            Dim row = group.OrderBy(Function(c) c.SheetCenter.X).ToList()
            If row.Count >= 2 Then
                If bestRow Is Nothing OrElse row.Count > bestRow.Count Then bestRow = row
            End If
        Next
        If bestRow Is Nothing OrElse bestRow.Count < 2 Then Return Nothing

        Dim circleA = bestRow(0)
        Dim circleB = bestRow(1)
        Dim targetX As Double = (circleA.SheetCenter.X + circleB.SheetCenter.X) * 0.5R
        Dim targetY As Double = bbox.MaxY + MarginBaseH + (LaneSpacingH * CDbl(LaneLevelChain))

        Return New CoordRange0Subject With {
            .Sheet = sheet,
            .ViewObject = viewObj,
            .ViewName = ResolveViewName(viewObj, extractorInfo, declaredViewIndex),
            .ViewIndex = declaredViewIndex,
            .CertifiedGeometrySheetRange = bbox,
            .CertifiedGeometryPointCount = geometryPoints.Count,
            .CertifiedGeometryRejectedPointCount = rejectedCount,
            .CircleA = circleA,
            .CircleB = circleB,
            .CircleCountInRow = bestRow.Count,
            .TargetSheet = New SheetPoint(targetX, targetY)
        }
    End Function

    Private Shared Function BuildCertifiedCircles(viewObj As Object,
                                                  declaredViewIndex As Integer,
                                                  extractorInfo As DrawingViewGeometryInfo) As List(Of CoordRange0CertifiedCircle)
        Dim result As New List(Of CoordRange0CertifiedCircle)()
        Dim extractorByIndex As New Dictionary(Of Integer, DrawingViewCircleInfo)()
        If extractorInfo IsNot Nothing AndAlso extractorInfo.Circles IsNot Nothing Then
            For Each item In extractorInfo.Circles
                If item Is Nothing Then Continue For
                extractorByIndex(item.Index) = item
            Next
        End If

        Dim collection As Object = CallByName(viewObj, "DVCircles2d", CallType.Get)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim circleObj As Object = Nothing
            Try
                circleObj = CallByName(collection, "Item", CallType.Method, i)
            Catch
            End Try
            If circleObj Is Nothing Then Continue For

            Dim rawX As Double = Double.NaN
            Dim rawY As Double = Double.NaN
            If Not TryGetCenterPointDirect(circleObj, rawX, rawY) Then Continue For
            If Not AreFinite(rawX, rawY) Then Continue For

            Dim diag As New DftCoordinatePointDiagnostic()
            Dim sheetCenter As SheetPoint
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(rawX, rawY), sheetCenter, diag, declaredViewIndex) Then Continue For

            Dim existingCenterX As Double = Double.NaN
            Dim existingCenterY As Double = Double.NaN
            Dim extractorProv As String = "UNKNOWN"
            Dim extractorItem As DrawingViewCircleInfo = Nothing
            If extractorByIndex.TryGetValue(i, extractorItem) AndAlso extractorItem IsNot Nothing Then
                existingCenterX = extractorItem.CenterX
                existingCenterY = extractorItem.CenterY
                extractorProv = "AMBIGUOUS_FALLBACK_POSSIBLE"
                If AreFinite(extractorItem.ViewCenterX, extractorItem.ViewCenterY) AndAlso
                   IsSmall(extractorItem.ViewCenterX - rawX) AndAlso IsSmall(extractorItem.ViewCenterY - rawY) Then
                    extractorProv = "AMBIGUOUS_FALLBACK_POSSIBLE"
                End If
            End If

            result.Add(New CoordRange0CertifiedCircle With {
                .SourceObject = circleObj,
                .RawCenter = New ViewPoint(rawX, rawY),
                .SheetCenter = sheetCenter,
                .ResolverDiagnostic = diag,
                .ExistingExtractorCenterX = existingCenterX,
                .ExistingExtractorCenterY = existingCenterY,
                .ExtractorCenterProvenance = extractorProv,
                .ResolverSuccess = True,
                .ResolverMethod = diag.MethodUsed,
                .ResolverFailure = diag.FailureReason,
                .CollectionIndex = i
            })
        Next

        Return result
    End Function

    Private Shared Sub AppendCertifiedGeometryPoints(viewObj As Object,
                                                     declaredViewIndex As Integer,
                                                     points As List(Of SheetPoint),
                                                     ByRef rejectedCount As Integer)
        AppendCertifiedLinePoints(viewObj, declaredViewIndex, points, rejectedCount)
        AppendCertifiedCirclePoints(viewObj, declaredViewIndex, points, rejectedCount)
        AppendCertifiedArcPoints(viewObj, declaredViewIndex, points, rejectedCount)
    End Sub

    Private Shared Sub AppendCertifiedLinePoints(viewObj As Object,
                                                 declaredViewIndex As Integer,
                                                 points As List(Of SheetPoint),
                                                 ByRef rejectedCount As Integer)
        Dim collection As Object = CallByName(viewObj, "DVLines2d", CallType.Get)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim obj As Object = Nothing
            Try
                obj = CallByName(collection, "Item", CallType.Method, i)
            Catch
            End Try
            If obj Is Nothing Then rejectedCount += 1 : Continue For

            Dim x1 As Double = Double.NaN, y1 As Double = Double.NaN, x2 As Double = Double.NaN, y2 As Double = Double.NaN
            If Not TryGetLineEndpointsDirect(obj, x1, y1, x2, y2) Then rejectedCount += 1 : Continue For

            Dim s1 As SheetPoint
            Dim s2 As SheetPoint
            Dim d1 As New DftCoordinatePointDiagnostic()
            Dim d2 As New DftCoordinatePointDiagnostic()
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(x1, y1), s1, d1, declaredViewIndex) Then rejectedCount += 1 : Continue For
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(x2, y2), s2, d2, declaredViewIndex) Then rejectedCount += 1 : Continue For

            points.Add(s1)
            points.Add(s2)
        Next
    End Sub

    Private Shared Sub AppendCertifiedCirclePoints(viewObj As Object,
                                                   declaredViewIndex As Integer,
                                                   points As List(Of SheetPoint),
                                                   ByRef rejectedCount As Integer)
        Dim collection As Object = CallByName(viewObj, "DVCircles2d", CallType.Get)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim obj As Object = Nothing
            Try
                obj = CallByName(collection, "Item", CallType.Method, i)
            Catch
            End Try
            If obj Is Nothing Then rejectedCount += 1 : Continue For

            Dim x As Double = Double.NaN, y As Double = Double.NaN
            If Not TryGetCenterPointDirect(obj, x, y) Then rejectedCount += 1 : Continue For

            Dim s As SheetPoint
            Dim d As New DftCoordinatePointDiagnostic()
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(x, y), s, d, declaredViewIndex) Then rejectedCount += 1 : Continue For
            points.Add(s)
        Next
    End Sub

    Private Shared Sub AppendCertifiedArcPoints(viewObj As Object,
                                                declaredViewIndex As Integer,
                                                points As List(Of SheetPoint),
                                                ByRef rejectedCount As Integer)
        Dim collection As Object = CallByName(viewObj, "DVArcs2d", CallType.Get)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim obj As Object = Nothing
            Try
                obj = CallByName(collection, "Item", CallType.Method, i)
            Catch
            End Try
            If obj Is Nothing Then rejectedCount += 1 : Continue For

            Dim localRejected As Integer = 0
            If Not TryAppendCertifiedArcPoint(viewObj, declaredViewIndex, obj, AddressOf GetCenterPointArc, points) Then localRejected += 1
            If Not TryAppendCertifiedArcPoint(viewObj, declaredViewIndex, obj, AddressOf GetStartPointArc, points) Then localRejected += 1
            If Not TryAppendCertifiedArcPoint(viewObj, declaredViewIndex, obj, AddressOf GetEndPointArc, points) Then localRejected += 1
            rejectedCount += localRejected
        Next
    End Sub

    Private Delegate Function RawPointReader(obj As Object, ByRef x As Double, ByRef y As Double) As Boolean

    Private Shared Function TryAppendCertifiedArcPoint(viewObj As Object,
                                                       declaredViewIndex As Integer,
                                                       obj As Object,
                                                       reader As RawPointReader,
                                                       points As List(Of SheetPoint)) As Boolean
        Dim x As Double = Double.NaN
        Dim y As Double = Double.NaN
        If Not reader(obj, x, y) Then Return False
        Dim s As SheetPoint
        Dim d As New DftCoordinatePointDiagnostic()
        If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(x, y), s, d, declaredViewIndex) Then Return False
        points.Add(s)
        Return True
    End Function

    Private Shared Function TryBuildRangeFromPoints(points As List(Of SheetPoint), ByRef result As SheetRange) As Boolean
        result = New SheetRange(Double.NaN, Double.NaN, Double.NaN, Double.NaN)
        If points Is Nothing OrElse points.Count < 2 Then Return False

        Dim minX As Double = Double.PositiveInfinity
        Dim minY As Double = Double.PositiveInfinity
        Dim maxX As Double = Double.NegativeInfinity
        Dim maxY As Double = Double.NegativeInfinity
        For Each p In points
            minX = Math.Min(minX, p.X)
            minY = Math.Min(minY, p.Y)
            maxX = Math.Max(maxX, p.X)
            maxY = Math.Max(maxY, p.Y)
        Next

        If Not AreFinite(minX, minY, maxX, maxY) Then Return False
        If (Math.Abs(maxX - minX) + Math.Abs(maxY - minY)) <= 0.000001R Then Return False

        result = New SheetRange(minX, minY, maxX, maxY)
        Return True
    End Function

    Private Shared Function ResolveViewName(viewObj As Object,
                                            extractorInfo As DrawingViewGeometryInfo,
                                            declaredViewIndex As Integer) As String
        If extractorInfo IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(extractorInfo.ViewName) Then Return extractorInfo.ViewName
        Try
            Dim name = Convert.ToString(CallByName(viewObj, "Name", CallType.Get), CultureInfo.InvariantCulture)
            If Not String.IsNullOrWhiteSpace(name) Then Return name
        Catch
        End Try
        Return "View_" & declaredViewIndex.ToString(CultureInfo.InvariantCulture)
    End Function

    Private Shared Function IsViewIsometricByDirectInspection(viewObj As Object) As Boolean
        If viewObj Is Nothing Then Return False
        Dim nameValue As String = ""
        Dim typeValue As String = ""
        Try
            nameValue = Convert.ToString(CallByName(viewObj, "Name", CallType.Get), CultureInfo.InvariantCulture)
        Catch
        End Try
        Try
            typeValue = Convert.ToString(CallByName(viewObj, "DrawingViewType", CallType.Get), CultureInfo.InvariantCulture)
        Catch
        End Try
        Dim lower = If(nameValue, "").ToLowerInvariant()
        Return lower.Contains("iso") OrElse typeValue.IndexOf("isometric", StringComparison.OrdinalIgnoreCase) >= 0 OrElse typeValue = "2"
    End Function

    Private Shared Function TryGetLineEndpointsDirect(lineObj As Object, ByRef x1 As Double, ByRef y1 As Double, ByRef x2 As Double, ByRef y2 As Double) As Boolean
        x1 = Double.NaN : y1 = Double.NaN : x2 = Double.NaN : y2 = Double.NaN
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

    Private Shared Function TryGetCenterPointDirect(obj As Object, ByRef x As Double, ByRef y As Double) As Boolean
        x = Double.NaN : y = Double.NaN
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

    Private Shared Function GetCenterPointArc(obj As Object, ByRef x As Double, ByRef y As Double) As Boolean
        Return TryGetCenterPointDirect(obj, x, y)
    End Function

    Private Shared Function GetStartPointArc(obj As Object, ByRef x As Double, ByRef y As Double) As Boolean
        x = Double.NaN : y = Double.NaN
        If obj Is Nothing Then Return False
        Try
            obj.GetStartPoint(x, y)
            Return AreFinite(x, y)
        Catch
            Try
                CallByName(obj, "GetStartPoint", CallType.Method, x, y)
                Return AreFinite(x, y)
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function GetEndPointArc(obj As Object, ByRef x As Double, ByRef y As Double) As Boolean
        x = Double.NaN : y = Double.NaN
        If obj Is Nothing Then Return False
        Try
            obj.GetEndPoint(x, y)
            Return AreFinite(x, y)
        Catch
            Try
                CallByName(obj, "GetEndPoint", CallType.Method, x, y)
                Return AreFinite(x, y)
            Catch
                Return False
            End Try
        End Try
    End Function

    Private Shared Function EvaluateExtractorProvenance(existingX As Double,
                                                        existingY As Double,
                                                        rawX As Double,
                                                        rawY As Double) As String
        If Not AreFinite(existingX, existingY) Then Return "UNKNOWN"
        If AreFinite(rawX, rawY) Then Return "AMBIGUOUS_FALLBACK_POSSIBLE"
        Return "UNKNOWN"
    End Function

    Private Shared Sub EvaluateSummaryClassification(result As CoordRange0Result)
        If Not result.DimensionCreateOk OrElse Not result.RangeReadOk Then
            result.ExperimentSummaryClassification = "EXPERIMENT_FAILED"
            result.ExperimentSummaryReason = If(String.IsNullOrWhiteSpace(result.RangeReadFailure), "No se obtuvo RawDimensionRange válido.", result.RangeReadFailure)
            Return
        End If

        If Not String.Equals(result.RangeReadMethod, TypedRangeMethod, StringComparison.OrdinalIgnoreCase) Then
            result.ExperimentSummaryClassification = "EXPERIMENT_FAILED"
            result.ExperimentSummaryReason = "INCONCLUSIVE_RANGE_READ_METHOD"
            Return
        End If

        Dim roundTripOk = IsSmall(result.RoundTripViewErrorX) AndAlso IsSmall(result.RoundTripViewErrorY) AndAlso IsSmall(result.RoundTripSheetErrorX) AndAlso IsSmall(result.RoundTripSheetErrorY)
        If Not roundTripOk Then
            result.ExperimentSummaryClassification = "EXPERIMENT_FAILED"
            result.ExperimentSummaryReason = "El resolver ViewLocal<->Sheet no quedó validado por round trip sobre el punto Sheet certificado."
            Return
        End If

        If result.HypothesisAOk AndAlso Not result.HypothesisBOk Then
            result.ExperimentSummaryClassification = "STRONGLY_SUPPORTS_SHEET"
            result.ExperimentSummaryReason = "La hipótesis B no pudo transformarse a Sheet y la hipótesis A sí produjo rango usable."
            Return
        End If

        If result.HypothesisBOk AndAlso Not result.HypothesisAOk Then
            result.ExperimentSummaryClassification = "STRONGLY_SUPPORTS_VIEWLOCAL"
            result.ExperimentSummaryReason = "La hipótesis A no produjo rango usable y la hipótesis B sí."
            Return
        End If

        Dim aScore As Integer = ScoreHypothesis(result.HypothesisAContainsTarget, result.HypothesisAWithinReasonableArea, result.HypothesisADistanceToTarget)
        Dim bScore As Integer = ScoreHypothesis(result.HypothesisBContainsTarget, result.HypothesisBWithinReasonableArea, result.HypothesisBDistanceToTarget)

        If bScore >= aScore + 2 Then
            result.ExperimentSummaryClassification = "STRONGLY_SUPPORTS_VIEWLOCAL"
            result.ExperimentSummaryReason = "La hipótesis B queda más cerca del target y dentro de un área geométricamente razonable con mejor puntuación diagnóstica."
        ElseIf aScore >= bScore + 2 Then
            result.ExperimentSummaryClassification = "STRONGLY_SUPPORTS_SHEET"
            result.ExperimentSummaryReason = "La hipótesis A queda más cerca del target y dentro de un área geométricamente razonable con mejor puntuación diagnóstica."
        Else
            result.ExperimentSummaryClassification = "AMBIGUOUS"
            result.ExperimentSummaryReason = "Las hipótesis A y B siguen siendo competitivas con la evidencia numérica actual."
        End If
    End Sub

    Private Shared Function ScoreHypothesis(containsTarget As Boolean, withinReasonableArea As Boolean, distanceToTarget As Double) As Integer
        Dim score As Integer = 0
        If containsTarget Then score += 2
        If withinReasonableArea Then score += 1
        If Not Double.IsNaN(distanceToTarget) AndAlso distanceToTarget <= 0.02R Then score += 1
        Return score
    End Function

    Private Shared Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function AreFinite(ParamArray values() As Double) As Boolean
        If values Is Nothing Then Return False
        For Each value In values
            If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
        Next
        Return True
    End Function

    Private Shared Function Distance(a As SheetPoint, b As SheetPoint) As Double
        Return Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)))
    End Function

    Private Shared Function IsSmall(value As Double) As Boolean
        If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
        Return Math.Abs(value) <= 0.000001R
    End Function

    Private Shared Sub WriteCsv(sessionFolder As String, result As CoordRange0Result, logger As AppLogger)
        Dim filePath As String = Path.Combine(sessionFolder, "coord_range0.csv")
        Dim sb As New StringBuilder()
        Dim headers As String() = {
            "RangeReadMethod","RangeReadFailure",
            "RawMinX","RawMinY","RawMaxX","RawMaxY","RawWidth","RawHeight",
            "HypothesisA_Sheet_MinX","HypothesisA_Sheet_MinY","HypothesisA_Sheet_MaxX","HypothesisA_Sheet_MaxY",
            "HypothesisB_Sheet_MinX","HypothesisB_Sheet_MinY","HypothesisB_Sheet_MaxX","HypothesisB_Sheet_MaxY",
            "BodySheetMinX","BodySheetMinY","BodySheetMaxX","BodySheetMaxY","BodySheetSource",
            "TargetSheetX","TargetSheetY","TargetSheetSource",
            "ViewName","ViewIndex","ScaleFactor","RotationAngle","OriginX","OriginY",
            "KnownRawX","KnownRawY","KnownResolverSheetX","KnownResolverSheetY","KnownExistingSheetX","KnownExistingSheetY",
            "DeltaResolverVsExistingX","DeltaResolverVsExistingY",
            "RoundTripViewErrorX","RoundTripViewErrorY","RoundTripSheetErrorX","RoundTripSheetErrorY",
            "DiagnosticClassification","ClassificationReason",
            "DrawingViewRangeRawMinX","DrawingViewRangeRawMinY","DrawingViewRangeRawMaxX","DrawingViewRangeRawMaxY",
            "DrawingViewRangeSheetMinX","DrawingViewRangeSheetMinY","DrawingViewRangeSheetMaxX","DrawingViewRangeSheetMaxY",
            "HypothesisA_Width","HypothesisA_Height","HypothesisA_CenterX","HypothesisA_CenterY",
            "HypothesisB_Width","HypothesisB_Height","HypothesisB_CenterX","HypothesisB_CenterY",
            "RawP1X","RawP1Y","RawP2X","RawP2Y","RawP3X","RawP3Y","RawP4X","RawP4Y",
            "SheetP1X","SheetP1Y","SheetP2X","SheetP2Y","SheetP3X","SheetP3Y","SheetP4X","SheetP4Y",
            "DimensionCreateMethod","DimensionCreateOk","KnownResolverMethod","KnownResolverFailure",
            "H1_Object1Type","H1_Object2Type","H1_A_RawX","H1_A_RawY","H1_A_SheetX","H1_A_SheetY","H1_B_RawX","H1_B_RawY","H1_B_SheetX","H1_B_SheetY","H1_A_ResolverMethod","H1_B_ResolverMethod",
            "CertifiedGeometryPointCount","CertifiedGeometryRejectedPointCount",
            "CircleA_ExtractorCenterX","CircleA_ExtractorCenterY","CircleA_CertifiedSheetCenterX","CircleA_CertifiedSheetCenterY","CircleA_DeltaExtractorVsCertifiedX","CircleA_DeltaExtractorVsCertifiedY","CircleA_ExtractorCenterProvenance",
            "CircleB_ExtractorCenterX","CircleB_ExtractorCenterY","CircleB_CertifiedSheetCenterX","CircleB_CertifiedSheetCenterY","CircleB_DeltaExtractorVsCertifiedX","CircleB_DeltaExtractorVsCertifiedY","CircleB_ExtractorCenterProvenance",
            "HypothesisA_IntersectsBody","HypothesisA_ContainsTarget","HypothesisA_DistanceToBodyCenter","HypothesisA_DistanceToTarget","HypothesisA_WithinReasonableArea",
            "HypothesisB_IntersectsBody","HypothesisB_ContainsTarget","HypothesisB_DistanceToBodyCenter","HypothesisB_DistanceToTarget","HypothesisB_WithinReasonableArea",
            "ExperimentSummaryClassification","ExperimentSummaryReason"
        }
        sb.AppendLine(String.Join(";", headers))
        Dim values As String() = {
            Csv(result.RangeReadMethod), Csv(result.RangeReadFailure),
            Fmt(result.RawMinX), Fmt(result.RawMinY), Fmt(result.RawMaxX), Fmt(result.RawMaxY), Fmt(result.RawWidth), Fmt(result.RawHeight),
            Fmt(If(result.HypothesisAOk, result.HypothesisA.MinX, Double.NaN)), Fmt(If(result.HypothesisAOk, result.HypothesisA.MinY, Double.NaN)), Fmt(If(result.HypothesisAOk, result.HypothesisA.MaxX, Double.NaN)), Fmt(If(result.HypothesisAOk, result.HypothesisA.MaxY, Double.NaN)),
            Fmt(If(result.HypothesisBOk, result.HypothesisB.MinX, Double.NaN)), Fmt(If(result.HypothesisBOk, result.HypothesisB.MinY, Double.NaN)), Fmt(If(result.HypothesisBOk, result.HypothesisB.MaxX, Double.NaN)), Fmt(If(result.HypothesisBOk, result.HypothesisB.MaxY, Double.NaN)),
            Fmt(result.BodySheetMinX), Fmt(result.BodySheetMinY), Fmt(result.BodySheetMaxX), Fmt(result.BodySheetMaxY), Csv(result.BodySheetSource),
            Fmt(result.TargetSheetX), Fmt(result.TargetSheetY), Csv(result.TargetSheetSource),
            Csv(result.ViewName), result.ViewIndex.ToString(CultureInfo.InvariantCulture), Fmt(result.ScaleFactor), Fmt(result.RotationAngle), Fmt(result.OriginX), Fmt(result.OriginY),
            Fmt(result.KnownRawX), Fmt(result.KnownRawY), Fmt(result.KnownResolverSheetX), Fmt(result.KnownResolverSheetY), Fmt(result.KnownExistingSheetX), Fmt(result.KnownExistingSheetY),
            Fmt(result.KnownDeltaX), Fmt(result.KnownDeltaY),
            Fmt(result.RoundTripViewErrorX), Fmt(result.RoundTripViewErrorY), Fmt(result.RoundTripSheetErrorX), Fmt(result.RoundTripSheetErrorY),
            Csv(result.DiagnosticClassification), Csv(result.ClassificationReason),
            Fmt(result.DrawingViewRangeRawMinX), Fmt(result.DrawingViewRangeRawMinY), Fmt(result.DrawingViewRangeRawMaxX), Fmt(result.DrawingViewRangeRawMaxY),
            Fmt(result.DrawingViewRangeSheetMinX), Fmt(result.DrawingViewRangeSheetMinY), Fmt(result.DrawingViewRangeSheetMaxX), Fmt(result.DrawingViewRangeSheetMaxY),
            Fmt(If(result.HypothesisAOk, result.HypothesisA.Width, Double.NaN)), Fmt(If(result.HypothesisAOk, result.HypothesisA.Height, Double.NaN)), Fmt(If(result.HypothesisAOk, result.HypothesisA.Center.X, Double.NaN)), Fmt(If(result.HypothesisAOk, result.HypothesisA.Center.Y, Double.NaN)),
            Fmt(If(result.HypothesisBOk, result.HypothesisB.Width, Double.NaN)), Fmt(If(result.HypothesisBOk, result.HypothesisB.Height, Double.NaN)), Fmt(If(result.HypothesisBOk, result.HypothesisB.Center.X, Double.NaN)), Fmt(If(result.HypothesisBOk, result.HypothesisB.Center.Y, Double.NaN)),
            Fmt(result.RawP1X), Fmt(result.RawP1Y), Fmt(result.RawP2X), Fmt(result.RawP2Y), Fmt(result.RawP3X), Fmt(result.RawP3Y), Fmt(result.RawP4X), Fmt(result.RawP4Y),
            Fmt(result.SheetP1X), Fmt(result.SheetP1Y), Fmt(result.SheetP2X), Fmt(result.SheetP2Y), Fmt(result.SheetP3X), Fmt(result.SheetP3Y), Fmt(result.SheetP4X), Fmt(result.SheetP4Y),
            Csv(result.DimensionCreateMethod), result.DimensionCreateOk.ToString(), Csv(result.KnownResolverMethod), Csv(result.KnownResolverFailure),
            Csv(result.H1Object1Type), Csv(result.H1Object2Type), Fmt(result.H1ARawX), Fmt(result.H1ARawY), Fmt(result.H1ASheetX), Fmt(result.H1ASheetY), Fmt(result.H1BRawX), Fmt(result.H1BRawY), Fmt(result.H1BSheetX), Fmt(result.H1BSheetY), Csv(result.H1AResolverMethod), Csv(result.H1BResolverMethod),
            result.CertifiedGeometryPointCount.ToString(CultureInfo.InvariantCulture), result.CertifiedGeometryRejectedPointCount.ToString(CultureInfo.InvariantCulture),
            Fmt(result.CircleAExtractorCenterX), Fmt(result.CircleAExtractorCenterY), Fmt(result.CircleACertifiedSheetCenterX), Fmt(result.CircleACertifiedSheetCenterY), Fmt(result.CircleADeltaExtractorVsCertifiedX), Fmt(result.CircleADeltaExtractorVsCertifiedY), Csv(result.CircleAExtractorCenterProvenance),
            Fmt(result.CircleBExtractorCenterX), Fmt(result.CircleBExtractorCenterY), Fmt(result.CircleBCertifiedSheetCenterX), Fmt(result.CircleBCertifiedSheetCenterY), Fmt(result.CircleBDeltaExtractorVsCertifiedX), Fmt(result.CircleBDeltaExtractorVsCertifiedY), Csv(result.CircleBExtractorCenterProvenance),
            result.HypothesisAIntersectsBody.ToString(), result.HypothesisAContainsTarget.ToString(), Fmt(result.HypothesisADistanceToBodyCenter), Fmt(result.HypothesisADistanceToTarget), result.HypothesisAWithinReasonableArea.ToString(),
            result.HypothesisBIntersectsBody.ToString(), result.HypothesisBContainsTarget.ToString(), Fmt(result.HypothesisBDistanceToBodyCenter), Fmt(result.HypothesisBDistanceToTarget), result.HypothesisBWithinReasonableArea.ToString(),
            Csv(result.ExperimentSummaryClassification), Csv(result.ExperimentSummaryReason)
        }
        sb.AppendLine(String.Join(";", values))
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8)
        logger.Log("[COORD_RANGE0][CSV] " & filePath)
    End Sub

    Private Shared Sub WriteSummary(sessionFolder As String, result As CoordRange0Result, logger As AppLogger)
        Dim filePath As String = Path.Combine(sessionFolder, "coord_range0_summary.txt")
        Dim sb As New StringBuilder()
        sb.AppendLine("coord_range0 summary")
        sb.AppendLine("OriginalPath=" & result.OriginalPath)
        sb.AppendLine("WorkPath=" & result.WorkPath)
        sb.AppendLine("OpenedPath=" & result.OpenedPath)
        sb.AppendLine("View=" & result.ViewIndex.ToString(CultureInfo.InvariantCulture) & " " & result.ViewName)
        sb.AppendLine("BodySheetSource=" & result.BodySheetSource)
        sb.AppendLine("TargetSheetSource=" & result.TargetSheetSource)
        sb.AppendLine()
        sb.AppendLine("1. ¿La lectura Range fue TypedCOM?")
        sb.AppendLine(If(String.Equals(result.RangeReadMethod, TypedRangeMethod, StringComparison.OrdinalIgnoreCase), "Sí", "No") & " | Method=" & result.RangeReadMethod & " | Failure=" & result.RangeReadFailure)
        sb.AppendLine()
        sb.AppendLine("2. ¿ViewPoint -> SheetPoint coincide con el extractor existente?")
        sb.AppendLine(If(IsSmall(result.KnownDeltaX) AndAlso IsSmall(result.KnownDeltaY), "Sí", "No") &
                      " | Resolver=(" & Fmt(result.KnownResolverSheetX) & "," & Fmt(result.KnownResolverSheetY) & ")" &
                      " | Existing=(" & Fmt(result.KnownExistingSheetX) & "," & Fmt(result.KnownExistingSheetY) & ")" &
                      " | Delta=(" & Fmt(result.KnownDeltaX) & "," & Fmt(result.KnownDeltaY) & ")")
        sb.AppendLine()
        sb.AppendLine("3. ¿SheetToView/ViewToSheet son inversas en el punto ensayado?")
        sb.AppendLine(If(IsSmall(result.RoundTripViewErrorX) AndAlso IsSmall(result.RoundTripViewErrorY) AndAlso IsSmall(result.RoundTripSheetErrorX) AndAlso IsSmall(result.RoundTripSheetErrorY), "Sí", "No") &
                      " | ViewError=(" & Fmt(result.RoundTripViewErrorX) & "," & Fmt(result.RoundTripViewErrorY) & ")" &
                      " | SheetError=(" & Fmt(result.RoundTripSheetErrorX) & "," & Fmt(result.RoundTripSheetErrorY) & ")")
        sb.AppendLine()
        sb.AppendLine("4. Hipótesis A: ¿los números RAW interpretados directamente como Sheet son geométricamente razonables?")
        sb.AppendLine(ReasonableText(result.HypothesisAOk, result.HypothesisAContainsTarget, result.HypothesisAWithinReasonableArea, result.HypothesisADistanceToTarget, result.HypothesisAReason))
        sb.AppendLine()
        sb.AppendLine("5. Hipótesis B: ¿los RAW transformados como ViewLocal producen coordenadas Sheet coherentes?")
        sb.AppendLine(ReasonableText(result.HypothesisBOk, result.HypothesisBContainsTarget, result.HypothesisBWithinReasonableArea, result.HypothesisBDistanceToTarget, result.HypothesisBReason))
        sb.AppendLine()
        sb.AppendLine("6. ¿Qué hipótesis explica mejor los datos?")
        sb.AppendLine(result.ExperimentSummaryClassification & " | " & result.ExperimentSummaryReason)
        sb.AppendLine()
        sb.AppendLine("DiagnosticClassification=" & result.DiagnosticClassification)
        sb.AppendLine("ClassificationReason=" & result.ClassificationReason)
        sb.AppendLine("BodySheet=(" & Fmt(result.BodySheetMinX) & "," & Fmt(result.BodySheetMinY) & ")-(" & Fmt(result.BodySheetMaxX) & "," & Fmt(result.BodySheetMaxY) & ")")
        sb.AppendLine("TargetSheet=(" & Fmt(result.TargetSheetX) & "," & Fmt(result.TargetSheetY) & ")")
        sb.AppendLine("DrawingView.Range RAW=(" & Fmt(result.DrawingViewRangeRawMinX) & "," & Fmt(result.DrawingViewRangeRawMinY) & ")-(" & Fmt(result.DrawingViewRangeRawMaxX) & "," & Fmt(result.DrawingViewRangeRawMaxY) & ")")
        sb.AppendLine("DrawingView.Range View->Sheet=(" & Fmt(result.DrawingViewRangeSheetMinX) & "," & Fmt(result.DrawingViewRangeSheetMinY) & ")-(" & Fmt(result.DrawingViewRangeSheetMaxX) & "," & Fmt(result.DrawingViewRangeSheetMaxY) & ")")
        sb.AppendLine("CertifiedGeometryPointCount=" & result.CertifiedGeometryPointCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CertifiedGeometryRejectedPointCount=" & result.CertifiedGeometryRejectedPointCount.ToString(CultureInfo.InvariantCulture))
        If Not String.IsNullOrWhiteSpace(result.SaveWarning) Then sb.AppendLine("SaveWarning=" & result.SaveWarning)
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8)
        logger.Log("[COORD_RANGE0][SUMMARY] " & filePath)
    End Sub

    Private Shared Function ReasonableText(ok As Boolean,
                                           containsTarget As Boolean,
                                           withinReasonableArea As Boolean,
                                           distanceToTarget As Double,
                                           reason As String) As String
        If Not ok Then Return "No | " & reason
        Return If(containsTarget OrElse withinReasonableArea, "Sí", "No") &
               " | ContainsTarget=" & containsTarget.ToString() &
               " | WithinReasonableArea=" & withinReasonableArea.ToString() &
               " | DistanceToTarget=" & Fmt(distanceToTarget) &
               " | " & reason
    End Function

    Private Shared Function Fmt(value As Double) As String
        If Double.IsNaN(value) Then Return "NaN"
        If Double.IsPositiveInfinity(value) Then Return "+Inf"
        If Double.IsNegativeInfinity(value) Then Return "-Inf"
        Return value.ToString("0.000000000000", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function Csv(value As String) As String
        If value Is Nothing Then Return ""
        Return value.Replace(";"c, ","c).Replace(ControlChars.Cr, " "c).Replace(ControlChars.Lf, " "c)
    End Function

    Private NotInheritable Class CoordRange0Subject
        Public Property Sheet As Sheet
        Public Property ViewObject As Object
        Public Property ViewName As String = ""
        Public Property ViewIndex As Integer
        Public Property CertifiedGeometrySheetRange As SheetRange
        Public Property CertifiedGeometryPointCount As Integer
        Public Property CertifiedGeometryRejectedPointCount As Integer
        Public Property CircleA As CoordRange0CertifiedCircle
        Public Property CircleB As CoordRange0CertifiedCircle
        Public Property CircleCountInRow As Integer
        Public Property TargetSheet As SheetPoint
    End Class

    Private NotInheritable Class CoordRange0CertifiedCircle
        Public Property SourceObject As Object
        Public Property RawCenter As ViewPoint
        Public Property SheetCenter As SheetPoint
        Public Property ResolverDiagnostic As DftCoordinatePointDiagnostic
        Public Property ExistingExtractorCenterX As Double = Double.NaN
        Public Property ExistingExtractorCenterY As Double = Double.NaN
        Public Property ExtractorCenterProvenance As String = "UNKNOWN"
        Public Property ResolverSuccess As Boolean
        Public Property ResolverMethod As String = ""
        Public Property ResolverFailure As String = ""
        Public Property CollectionIndex As Integer
    End Class

    Private NotInheritable Class CoordRange0Result
        Public Property OriginalPath As String = ""
        Public Property WorkPath As String = ""
        Public Property SessionFolder As String = ""
        Public Property OpenedPath As String = ""
        Public Property CreatedSolidEdgeInstance As Boolean
        Public Property ViewName As String = ""
        Public Property ViewIndex As Integer
        Public Property ScaleFactor As Double = Double.NaN
        Public Property RotationAngle As Double = Double.NaN
        Public Property OriginX As Double = Double.NaN
        Public Property OriginY As Double = Double.NaN
        Public Property OriginAvailable As Boolean
        Public Property BodySheetMinX As Double = Double.NaN
        Public Property BodySheetMinY As Double = Double.NaN
        Public Property BodySheetMaxX As Double = Double.NaN
        Public Property BodySheetMaxY As Double = Double.NaN
        Public Property BodySheetSource As String = ""
        Public Property TargetSheetX As Double = Double.NaN
        Public Property TargetSheetY As Double = Double.NaN
        Public Property TargetSheetSource As String = ""
        Public Property CertifiedGeometryPointCount As Integer
        Public Property CertifiedGeometryRejectedPointCount As Integer
        Public Property DimensionCreateMethod As String = ""
        Public Property DimensionCreateOk As Boolean
        Public Property RangeReadOk As Boolean
        Public Property RangeReadMethod As String = ""
        Public Property RangeReadFailure As String = ""
        Public Property RawMinX As Double = Double.NaN
        Public Property RawMinY As Double = Double.NaN
        Public Property RawMaxX As Double = Double.NaN
        Public Property RawMaxY As Double = Double.NaN
        Public Property RawWidth As Double = Double.NaN
        Public Property RawHeight As Double = Double.NaN
        Public Property HypothesisAOk As Boolean
        Public Property HypothesisA As SheetRange
        Public Property HypothesisAReason As String = ""
        Public Property HypothesisBOk As Boolean
        Public Property HypothesisB As SheetRange
        Public Property HypothesisBReason As String = ""
        Public Property HypothesisBDiagnostic As DftCoordinateRangeDiagnostic
        Public Property KnownRawX As Double = Double.NaN
        Public Property KnownRawY As Double = Double.NaN
        Public Property KnownResolverSheetX As Double = Double.NaN
        Public Property KnownResolverSheetY As Double = Double.NaN
        Public Property KnownExistingSheetX As Double = Double.NaN
        Public Property KnownExistingSheetY As Double = Double.NaN
        Public Property KnownDeltaX As Double = Double.NaN
        Public Property KnownDeltaY As Double = Double.NaN
        Public Property KnownResolverMethod As String = ""
        Public Property KnownResolverFailure As String = ""
        Public Property RoundTripViewErrorX As Double = Double.NaN
        Public Property RoundTripViewErrorY As Double = Double.NaN
        Public Property RoundTripSheetErrorX As Double = Double.NaN
        Public Property RoundTripSheetErrorY As Double = Double.NaN
        Public Property DiagnosticClassification As String = ""
        Public Property ClassificationReason As String = ""
        Public Property ClassificationResult As DftDimensionRangeClassificationResult
        Public Property ViewSnapshot As DftDrawingViewSnapshot
        Public Property DrawingViewRangeRawReadOk As Boolean
        Public Property DrawingViewRangeRawMinX As Double = Double.NaN
        Public Property DrawingViewRangeRawMinY As Double = Double.NaN
        Public Property DrawingViewRangeRawMaxX As Double = Double.NaN
        Public Property DrawingViewRangeRawMaxY As Double = Double.NaN
        Public Property DrawingViewRangeAsViewToSheetOk As Boolean
        Public Property DrawingViewRangeTransformMethod As String = ""
        Public Property DrawingViewRangeTransformFailure As String = ""
        Public Property DrawingViewRangeSheetMinX As Double = Double.NaN
        Public Property DrawingViewRangeSheetMinY As Double = Double.NaN
        Public Property DrawingViewRangeSheetMaxX As Double = Double.NaN
        Public Property DrawingViewRangeSheetMaxY As Double = Double.NaN
        Public Property RawP1X As Double = Double.NaN
        Public Property RawP1Y As Double = Double.NaN
        Public Property RawP2X As Double = Double.NaN
        Public Property RawP2Y As Double = Double.NaN
        Public Property RawP3X As Double = Double.NaN
        Public Property RawP3Y As Double = Double.NaN
        Public Property RawP4X As Double = Double.NaN
        Public Property RawP4Y As Double = Double.NaN
        Public Property SheetP1X As Double = Double.NaN
        Public Property SheetP1Y As Double = Double.NaN
        Public Property SheetP2X As Double = Double.NaN
        Public Property SheetP2Y As Double = Double.NaN
        Public Property SheetP3X As Double = Double.NaN
        Public Property SheetP3Y As Double = Double.NaN
        Public Property SheetP4X As Double = Double.NaN
        Public Property SheetP4Y As Double = Double.NaN
        Public Property H1Object1Type As String = ""
        Public Property H1Object2Type As String = ""
        Public Property H1ARawX As Double = Double.NaN
        Public Property H1ARawY As Double = Double.NaN
        Public Property H1ASheetX As Double = Double.NaN
        Public Property H1ASheetY As Double = Double.NaN
        Public Property H1BRawX As Double = Double.NaN
        Public Property H1BRawY As Double = Double.NaN
        Public Property H1BSheetX As Double = Double.NaN
        Public Property H1BSheetY As Double = Double.NaN
        Public Property H1AResolverMethod As String = ""
        Public Property H1BResolverMethod As String = ""
        Public Property CircleAExtractorCenterX As Double = Double.NaN
        Public Property CircleAExtractorCenterY As Double = Double.NaN
        Public Property CircleACertifiedSheetCenterX As Double = Double.NaN
        Public Property CircleACertifiedSheetCenterY As Double = Double.NaN
        Public Property CircleADeltaExtractorVsCertifiedX As Double = Double.NaN
        Public Property CircleADeltaExtractorVsCertifiedY As Double = Double.NaN
        Public Property CircleAExtractorCenterProvenance As String = ""
        Public Property CircleBExtractorCenterX As Double = Double.NaN
        Public Property CircleBExtractorCenterY As Double = Double.NaN
        Public Property CircleBCertifiedSheetCenterX As Double = Double.NaN
        Public Property CircleBCertifiedSheetCenterY As Double = Double.NaN
        Public Property CircleBDeltaExtractorVsCertifiedX As Double = Double.NaN
        Public Property CircleBDeltaExtractorVsCertifiedY As Double = Double.NaN
        Public Property CircleBExtractorCenterProvenance As String = ""
        Public Property HypothesisAIntersectsBody As Boolean
        Public Property HypothesisAContainsTarget As Boolean
        Public Property HypothesisADistanceToBodyCenter As Double = Double.NaN
        Public Property HypothesisADistanceToTarget As Double = Double.NaN
        Public Property HypothesisAWithinReasonableArea As Boolean
        Public Property HypothesisBIntersectsBody As Boolean
        Public Property HypothesisBContainsTarget As Boolean
        Public Property HypothesisBDistanceToBodyCenter As Double = Double.NaN
        Public Property HypothesisBDistanceToTarget As Double = Double.NaN
        Public Property HypothesisBWithinReasonableArea As Boolean
        Public Property ExperimentSummaryClassification As String = ""
        Public Property ExperimentSummaryReason As String = ""
        Public Property SaveWarning As String = ""
    End Class
End Class
