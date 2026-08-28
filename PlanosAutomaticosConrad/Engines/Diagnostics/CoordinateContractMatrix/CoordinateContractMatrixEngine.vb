Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.DraftCoordinates
Imports SolidEdgeDraft

Public NotInheritable Class CoordinateContractMatrixEngine
    Private Const RowToleranceMeters As Double = 0.0005R
    Private Const AxisToleranceMeters As Double = 0.0005R
    Private Const MinTotalSpanMeters As Double = 0.002R
    Private Const MarginBaseH As Double = 0.00895R
    Private Const LaneSpacingH As Double = 0.01R
    Private Const LaneLevelChain As Integer = 1
    Private Const MarginBaseV As Double = 0.00695R
    Private Const LaneSpacingV As Double = 0.012R
    Private Const TypedRangeMethod As String = "TypedCOM:SolidEdgeFrameworkSupport.Dimension.Range"
    Private Const DegenerateLimit As Double = 0.000001R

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

        Dim rows As New List(Of CoordinateContractCaseRow)()
        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim createdApp As Boolean = False
        Dim saveWarning As String = ""
        Dim viewContext As ViewContext = Nothing

        Try
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                workPath, app, draftObj, createdApp,
                logger:=Sub(m) logger.Log("[COORD_CONTRACT][DFT] " & m),
                activate:=True, visible:=True, allowFileNameMatch:=False) Then
                Throw New InvalidOperationException("No se pudo abrir la copia DFT en Solid Edge: " & workPath)
            End If

            Dim draft As DraftDocument = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento de trabajo no es DraftDocument.")

            Dim openedPath As String = Path.GetFullPath(Convert.ToString(CallByName(draft, "FullName", CallType.Get)))
            If String.Equals(openedPath, Path.GetFullPath(originalPath), StringComparison.OrdinalIgnoreCase) Then
                Throw New InvalidOperationException("Abortado: Solid Edge abrió el DFT original en lugar de la copia.")
            End If

            viewContext = SelectPrimaryViewContext(draft, logger)
            If viewContext Is Nothing Then
                rows.AddRange(BuildAllSkipped("No se encontró una DrawingView ortogonal con geometría Sheet certificada."))
            Else
                Dim dims As Object = viewContext.Sheet.Dimensions
                If dims Is Nothing Then
                    rows.AddRange(BuildAllSkipped("Sheet.Dimensions no disponible."))
                Else
                    rows.Add(RunHorizontalLinear(viewContext, dims, logger))
                    rows.Add(RunVerticalLinear(viewContext, dims, logger))
                    rows.Add(RunTotalLinear(viewContext, dims, logger))
                    rows.Add(RunDiameter(viewContext, dims, logger))
                    rows.Add(RunRadius(viewContext, dims, logger))
                End If
            End If

            Try
                draft.Save()
                logger.Log("[COORD_CONTRACT][SAVE] " & workPath)
            Catch ex As Exception
                saveWarning = ex.Message
                logger.Log("[COORD_CONTRACT][SAVE][WARN] " & ex.Message)
            End Try
        Finally
            WriteCsv(sessionFolder, rows, logger)
            WriteSummary(sessionFolder, rows, viewContext, saveWarning, logger)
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

    Private Shared Function SelectPrimaryViewContext(draft As DraftDocument, logger As AppLogger) As ViewContext
        Dim sheetsObj As Object = draft.Sheets
        Dim sheetCount As Integer = SafeCount(sheetsObj)
        Dim candidates As New List(Of ViewContext)()

        For si As Integer = 1 To sheetCount
            Dim sheet As Sheet = TryCast(CallByName(sheetsObj, "Item", CallType.Method, si), Sheet)
            If sheet Is Nothing Then Continue For
            Dim viewsObj As Object = sheet.DrawingViews
            Dim viewCount As Integer = SafeCount(viewsObj)
            For vi As Integer = 1 To viewCount
                Dim viewObj As Object = CallByName(viewsObj, "Item", CallType.Method, vi)
                If viewObj Is Nothing Then Continue For
                If IsViewIsometricByDirectInspection(viewObj) Then Continue For

                Dim ctx = TryBuildViewContext(sheet, viewObj, vi, logger)
                If ctx Is Nothing Then Continue For
                candidates.Add(ctx)
            Next
        Next

        Return candidates.
            OrderByDescending(Function(c) c.Circles.Count).
            ThenByDescending(Function(c) c.CertifiedGeometrySheetRange.Width * c.CertifiedGeometrySheetRange.Height).
            ThenBy(Function(c) c.ViewIndex).
            FirstOrDefault()
    End Function

    Private Shared Function TryBuildViewContext(sheet As Sheet,
                                                viewObj As Object,
                                                declaredViewIndex As Integer,
                                                logger As AppLogger) As ViewContext
        Dim circles = BuildCertifiedCircles(viewObj, declaredViewIndex)
        Dim lines = BuildCertifiedLines(viewObj, declaredViewIndex)
        Dim arcs = BuildCertifiedArcs(viewObj, declaredViewIndex)

        Dim points As New List(Of SheetPoint)()
        For Each c In circles
            points.Add(c.SheetCenter)
        Next
        For Each ln In lines
            points.Add(ln.SheetStart)
            points.Add(ln.SheetEnd)
        Next
        For Each a In arcs
            points.Add(a.SheetCenter)
            If a.HasSheetStart Then points.Add(a.SheetStart)
            If a.HasSheetEnd Then points.Add(a.SheetEnd)
        Next

        Dim bbox As SheetRange
        If Not TryBuildRangeFromPoints(points, bbox) Then Return Nothing

        Dim snapshot = DftSheetCoordinateResolver.CaptureDrawingViewSnapshot(viewObj, declaredViewIndex)
        Dim native = ReadDrawingViewNativeRange(viewObj)
        Dim roundTrip = EvaluateRoundTrip(viewObj, declaredViewIndex, circles, lines, arcs)

        Try : sheet.Activate() : Catch : End Try

        Dim ctx As New ViewContext With {
            .Sheet = sheet,
            .ViewObject = viewObj,
            .ViewName = ResolveViewName(viewObj, snapshot, declaredViewIndex),
            .ViewIndex = declaredViewIndex,
            .Snapshot = snapshot,
            .Circles = circles,
            .Lines = lines,
            .Arcs = arcs,
            .CertifiedGeometrySheetRange = bbox,
            .NativeRange = native,
            .RoundTripOk = roundTrip.Ok,
            .RoundTripViewErrorX = roundTrip.ViewErrorX,
            .RoundTripViewErrorY = roundTrip.ViewErrorY,
            .RoundTripSheetErrorX = roundTrip.SheetErrorX,
            .RoundTripSheetErrorY = roundTrip.SheetErrorY,
            .RoundTripFailure = roundTrip.Failure
        }
        logger.Log("[COORD_CONTRACT][VIEW] index=" & ctx.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                   " name=" & ctx.ViewName &
                   " circles=" & circles.Count.ToString(CultureInfo.InvariantCulture) &
                   " lines=" & lines.Count.ToString(CultureInfo.InvariantCulture) &
                   " arcs=" & arcs.Count.ToString(CultureInfo.InvariantCulture) &
                   " roundTrip=" & ctx.RoundTripOk.ToString())
        Return ctx
    End Function

    Private Shared Function RunHorizontalLinear(ctx As ViewContext, dims As Object, logger As AppLogger) As CoordinateContractCaseRow
        Dim row = BaseRow(ctx, "CASE_H_LINEAR", "H_LINEAR", "AddDistanceBetweenObjects")
        Dim pair = FindCertifiedHoleRow(ctx.Circles)
        If pair Is Nothing Then
            Return Skip(row, "No hay dos círculos certificados en la misma fila SheetCenter.Y.")
        End If

        row.CaseStatus = "PREPARED"
        FillTwoCertifiedInputs(row, pair.A, pair.B)
        row.HasCertifiedTarget = True
        row.TargetSheetX = (pair.A.SheetCenter.X + pair.B.SheetCenter.X) * 0.5R
        row.TargetSheetY = ctx.CertifiedGeometrySheetRange.MaxY + MarginBaseH + (LaneSpacingH * CDbl(LaneLevelChain))

        If pair.A.ResolverSuccess = False OrElse pair.B.ResolverSuccess = False Then
            Return Skip(row, "Abortado: algún círculo de H_LINEAR no tiene Sheet certificado.")
        End If

        CreateAdbo(row, ctx, dims, pair.A.SourceObject, pair.B.SourceObject,
                   pair.A.SheetCenter.X, pair.A.SheetCenter.Y,
                   pair.B.SheetCenter.X, pair.B.SheetCenter.Y,
                   "COORD_CONTRACT_H_LINEAR", logger)
        Return row
    End Function

    Private Shared Function RunVerticalLinear(ctx As ViewContext, dims As Object, logger As AppLogger) As CoordinateContractCaseRow
        Dim row = BaseRow(ctx, "CASE_V_LINEAR", "V_LINEAR", "AddDistanceBetweenObjects")
        Dim pair = FindCertifiedHoleColumn(ctx.Circles)
        If pair Is Nothing Then
            Return Skip(row, "No hay dos círculos certificados en la misma columna SheetCenter.X.")
        End If

        row.CaseStatus = "PREPARED"
        FillTwoCertifiedInputs(row, pair.A, pair.B)
        row.HasCertifiedTarget = True
        row.TargetSheetX = ctx.CertifiedGeometrySheetRange.MinX - MarginBaseV - (LaneSpacingV * CDbl(LaneLevelChain))
        row.TargetSheetY = (pair.A.SheetCenter.Y + pair.B.SheetCenter.Y) * 0.5R

        If pair.A.ResolverSuccess = False OrElse pair.B.ResolverSuccess = False Then
            Return Skip(row, "Abortado: algún círculo de V_LINEAR no tiene Sheet certificado.")
        End If

        CreateAdbo(row, ctx, dims, pair.A.SourceObject, pair.B.SourceObject,
                   pair.A.SheetCenter.X, pair.A.SheetCenter.Y,
                   pair.B.SheetCenter.X, pair.B.SheetCenter.Y,
                   "COORD_CONTRACT_V_LINEAR", logger)
        Return row
    End Function

    Private Shared Function RunTotalLinear(ctx As ViewContext, dims As Object, logger As AppLogger) As CoordinateContractCaseRow
        Dim row = BaseRow(ctx, "CASE_TOTAL_LINEAR", "TOTAL_LINEAR", "AddDistanceBetweenObjects")
        Dim verticals = ctx.Lines.Where(Function(l) l.IsVerticalSheet).OrderBy(Function(l) l.SheetMid.X).ToList()
        Dim horizontals = ctx.Lines.Where(Function(l) l.IsHorizontalSheet).OrderBy(Function(l) l.SheetMid.Y).ToList()

        Dim a As CertifiedLine = Nothing
        Dim b As CertifiedLine = Nothing
        Dim kind As String = ""
        If verticals.Count >= 2 AndAlso (verticals(verticals.Count - 1).SheetMid.X - verticals(0).SheetMid.X) >= MinTotalSpanMeters Then
            a = verticals(0)
            b = verticals(verticals.Count - 1)
            kind = "TotalHorizontal"
            row.HasCertifiedTarget = True
            row.TargetSheetX = (a.SheetMid.X + b.SheetMid.X) * 0.5R
            row.TargetSheetY = ctx.CertifiedGeometrySheetRange.MaxY + MarginBaseH + (LaneSpacingH * CDbl(LaneLevelChain))
        ElseIf horizontals.Count >= 2 AndAlso (horizontals(horizontals.Count - 1).SheetMid.Y - horizontals(0).SheetMid.Y) >= MinTotalSpanMeters Then
            a = horizontals(0)
            b = horizontals(horizontals.Count - 1)
            kind = "TotalVertical"
            row.HasCertifiedTarget = True
            row.TargetSheetX = ctx.CertifiedGeometrySheetRange.MinX - MarginBaseV - (LaneSpacingV * CDbl(LaneLevelChain))
            row.TargetSheetY = (a.SheetMid.Y + b.SheetMid.Y) * 0.5R
        Else
            Return Skip(row, "No hay un par de líneas certificadas que representen los extremos de una familia horizontal o vertical.")
        End If

        If Not a.MidResolverSuccess OrElse Not b.MidResolverSuccess Then
            Return Skip(row, "El punto medio Sheet certificado de alguna línea extrema no pudo obtenerse.")
        End If

        row.CaseStatus = "PREPARED"
        row.DimensionKind = kind
        row.Object1Type = SafeTypeName(a.SourceObject)
        row.Object2Type = SafeTypeName(b.SourceObject)
        row.Input1RawX = a.RawMid.X : row.Input1RawY = a.RawMid.Y
        row.Input1SheetX = a.SheetMid.X : row.Input1SheetY = a.SheetMid.Y
        row.Input2RawX = b.RawMid.X : row.Input2RawY = b.RawMid.Y
        row.Input2SheetX = b.SheetMid.X : row.Input2SheetY = b.SheetMid.Y

        CreateAdbo(row, ctx, dims, a.SourceObject, b.SourceObject,
                   a.SheetMid.X, a.SheetMid.Y,
                   b.SheetMid.X, b.SheetMid.Y,
                   "COORD_CONTRACT_TOTAL_LINEAR", logger)
        Return row
    End Function

    Private Shared Function RunDiameter(ctx As ViewContext, dims As Object, logger As AppLogger) As CoordinateContractCaseRow
        Dim row = BaseRow(ctx, "CASE_DIAMETER", "DIAMETER", "AddCircularDiameter")
        Dim circle = ctx.Circles.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.ResolverSuccess AndAlso c.SourceObject IsNot Nothing)
        If circle Is Nothing Then
            Return Skip(row, "No hay un DVCircle2d con centro Sheet certificado.")
        End If

        row.CaseStatus = "PREPARED"
        row.Object1Type = SafeTypeName(circle.SourceObject)
        row.Input1RawX = circle.RawCenter.X : row.Input1RawY = circle.RawCenter.Y
        row.Input1SheetX = circle.SheetCenter.X : row.Input1SheetY = circle.SheetCenter.Y
        row.HasCertifiedTarget = False

        Dim createdDim As Object = Nothing
        Dim methodUsed As String = ""
        Try
            Dim ok = DimensionPlacementService.TryCreateDiameter(
                dims, circle.SourceObject, Double.NaN, Double.NaN, logger, "COORD_CONTRACT_DIAMETER", createdDim, methodUsed)
            row.CreationOk = ok AndAlso createdDim IsNot Nothing
            row.CreationMethod = methodUsed
            If Not row.CreationOk Then row.CreationFailure = "TryCreateDiameter no creó dimensión."
        Catch ex As Exception
            row.CreationOk = False
            row.CreationFailure = ex.Message
        End Try

        If row.CreationOk Then EvaluateCreatedDimension(row, ctx, createdDim)
        FinishClassification(row, ctx)
        Return row
    End Function

    Private Shared Function RunRadius(ctx As ViewContext, dims As Object, logger As AppLogger) As CoordinateContractCaseRow
        Dim row = BaseRow(ctx, "CASE_RADIUS", "RADIUS", "AddRadialDiameter")
        Dim arc = ctx.Arcs.FirstOrDefault(Function(a) a IsNot Nothing AndAlso a.ResolverSuccess AndAlso a.SourceObject IsNot Nothing)
        If arc Is Nothing Then
            Return Skip(row, "No hay un DVArc2d con centro Sheet certificado.")
        End If

        row.CaseStatus = "PREPARED"
        row.Object1Type = SafeTypeName(arc.SourceObject)
        row.Input1RawX = arc.RawCenter.X : row.Input1RawY = arc.RawCenter.Y
        row.Input1SheetX = arc.SheetCenter.X : row.Input1SheetY = arc.SheetCenter.Y
        row.HasCertifiedTarget = False

        Dim createdDim As Object = Nothing
        Dim methodUsed As String = ""
        Try
            Dim ok = DimensionPlacementService.TryCreateRadius(
                dims, arc.SourceObject, Double.NaN, Double.NaN, logger, "COORD_CONTRACT_RADIUS", createdDim, methodUsed)
            row.CreationOk = ok AndAlso createdDim IsNot Nothing
            row.CreationMethod = methodUsed
            If Not row.CreationOk Then row.CreationFailure = "TryCreateRadius no creó dimensión."
        Catch ex As Exception
            row.CreationOk = False
            row.CreationFailure = ex.Message
        End Try

        If row.CreationOk Then EvaluateCreatedDimension(row, ctx, createdDim)
        FinishClassification(row, ctx)
        Return row
    End Function

    Private Shared Sub CreateAdbo(row As CoordinateContractCaseRow,
                                  ctx As ViewContext,
                                  dims As Object,
                                  obj1 As Object,
                                  obj2 As Object,
                                  sheetX1 As Double,
                                  sheetY1 As Double,
                                  sheetX2 As Double,
                                  sheetY2 As Double,
                                  label As String,
                                  logger As AppLogger)
        Dim createdDim As Object = Nothing
        Dim methodUsed As String = ""
        Try
            Dim ok = DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
                dims, obj1, obj2, sheetX1, sheetY1, sheetX2, sheetY2, logger, label, True, createdDim, methodUsed)
            row.CreationOk = ok AndAlso createdDim IsNot Nothing
            row.CreationMethod = methodUsed
            If row.CreationOk Then
                EvaluateCreatedDimension(row, ctx, createdDim)
            Else
                row.CreationFailure = "TryAddDistanceBetweenObjectsGeneric no creó dimensión."
            End If
        Catch ex As Exception
            row.CreationOk = False
            row.CreationFailure = ex.Message
        End Try
        FinishClassification(row, ctx)
    End Sub

    Private Shared Sub EvaluateCreatedDimension(row As CoordinateContractCaseRow, ctx As ViewContext, createdDim As Object)
        Dim raw As RawDimensionRange
        Dim methodUsed As String = ""
        Dim failure As String = ""
        row.RangeReadOkInternal = DftSheetCoordinateResolver.TryReadDimensionRangeRaw(createdDim, raw, failure, methodUsed)
        row.RangeReadMethod = methodUsed
        row.RangeReadFailure = failure
        If Not row.RangeReadOkInternal Then Return

        row.RawMinX = raw.MinX : row.RawMinY = raw.MinY
        row.RawMaxX = raw.MaxX : row.RawMaxY = raw.MaxY
        row.RawWidth = raw.Width : row.RawHeight = raw.Height
        row.RawCenterX = raw.CenterX : row.RawCenterY = raw.CenterY

        Dim hypoA As SheetRange = InterpretRawDimensionRangeAsSheetHypothesis(raw)
        row.A_Ok = True
        FillHypothesisA(row, hypoA)

        Dim viewObj As Object = If(ctx Is Nothing, Nothing, ctx.ViewObject)
        Dim viewIndex As Integer = If(ctx Is Nothing, 0, ctx.ViewIndex)
        If viewObj IsNot Nothing Then
            Dim diag As New DftCoordinateRangeDiagnostic()
            Dim hypoB As SheetRange
            row.B_Ok = TransformRawDimensionRangeAssumingViewLocal(viewObj, raw, hypoB, diag, viewIndex)
            If row.B_Ok Then
                FillHypothesisB(row, hypoB)
                FillCorners(row, raw, diag)
            End If
        End If

        If ctx IsNot Nothing Then ApplyHypothesisMetrics(row, ctx)
    End Sub

    Private Shared Function InterpretRawDimensionRangeAsSheetHypothesis(raw As RawDimensionRange) As SheetRange
        Return New SheetRange(raw.MinX, raw.MinY, raw.MaxX, raw.MaxY)
    End Function

    Private Shared Function TransformRawDimensionRangeAssumingViewLocal(viewObj As Object,
                                                                        raw As RawDimensionRange,
                                                                        ByRef result As SheetRange,
                                                                        diag As DftCoordinateRangeDiagnostic,
                                                                        viewIndex As Integer) As Boolean
        Return DftSheetCoordinateResolver.TryViewRangeToSheet(viewObj, raw.AsViewRangeForDiagnosticsOnly(), result, diag, viewIndex)
    End Function

    Private Shared Sub FillHypothesisA(row As CoordinateContractCaseRow, range As SheetRange)
        row.A_MinX = range.MinX : row.A_MinY = range.MinY
        row.A_MaxX = range.MaxX : row.A_MaxY = range.MaxY
        row.A_Width = range.Width : row.A_Height = range.Height
        row.A_CenterX = range.Center.X : row.A_CenterY = range.Center.Y
    End Sub

    Private Shared Sub FillHypothesisB(row As CoordinateContractCaseRow, range As SheetRange)
        row.B_MinX = range.MinX : row.B_MinY = range.MinY
        row.B_MaxX = range.MaxX : row.B_MaxY = range.MaxY
        row.B_Width = range.Width : row.B_Height = range.Height
        row.B_CenterX = range.Center.X : row.B_CenterY = range.Center.Y
    End Sub

    Private Shared Sub FillCorners(row As CoordinateContractCaseRow, raw As RawDimensionRange, diag As DftCoordinateRangeDiagnostic)
        Dim vr = raw.AsViewRangeForDiagnosticsOnly()
        row.RawP1X = vr.TopLeft.X : row.RawP1Y = vr.TopLeft.Y
        row.RawP2X = vr.TopRight.X : row.RawP2Y = vr.TopRight.Y
        row.RawP3X = vr.BottomRight.X : row.RawP3Y = vr.BottomRight.Y
        row.RawP4X = vr.BottomLeft.X : row.RawP4Y = vr.BottomLeft.Y
        If diag Is Nothing OrElse diag.Corners Is Nothing Then Return
        For Each c In diag.Corners
            If c Is Nothing Then Continue For
            Select Case If(c.CornerName, "").ToUpperInvariant()
                Case "TOPLEFT" : row.SheetP1X = c.ResultX : row.SheetP1Y = c.ResultY
                Case "TOPRIGHT" : row.SheetP2X = c.ResultX : row.SheetP2Y = c.ResultY
                Case "BOTTOMRIGHT" : row.SheetP3X = c.ResultX : row.SheetP3Y = c.ResultY
                Case "BOTTOMLEFT" : row.SheetP4X = c.ResultX : row.SheetP4Y = c.ResultY
            End Select
        Next
    End Sub

    Private Shared Sub ApplyHypothesisMetrics(row As CoordinateContractCaseRow, ctx As ViewContext)
        If ctx Is Nothing Then Return
        Dim body = ctx.CertifiedGeometrySheetRange
        Dim target As New SheetPoint(row.TargetSheetX, row.TargetSheetY)
        If row.A_Ok Then
            Dim aRange As New SheetRange(row.A_MinX, row.A_MinY, row.A_MaxX, row.A_MaxY)
            row.A_WithinReasonableArea = IsWithinReasonableArea(aRange, body)
            row.A_DistanceToCertifiedGeometry = Distance(aRange.Center, body.Center)
            If row.HasCertifiedTarget Then row.A_DistanceToTarget = Distance(aRange.Center, target)
        End If
        If row.B_Ok Then
            Dim bRange As New SheetRange(row.B_MinX, row.B_MinY, row.B_MaxX, row.B_MaxY)
            row.B_WithinReasonableArea = IsWithinReasonableArea(bRange, body)
            row.B_DistanceToCertifiedGeometry = Distance(bRange.Center, body.Center)
            If row.HasCertifiedTarget Then row.B_DistanceToTarget = Distance(bRange.Center, target)
        End If
    End Sub

    Private Shared Sub FinishClassification(row As CoordinateContractCaseRow, ctx As ViewContext)
        StampNativeComparison(row, ctx)
        If String.Equals(row.CaseStatus, "SKIPPED", StringComparison.OrdinalIgnoreCase) Then
            row.HypothesisWinner = "SKIPPED"
            If String.IsNullOrWhiteSpace(row.Reason) Then row.Reason = row.SkipReason
            Return
        End If

        If ctx IsNot Nothing AndAlso Not ctx.RoundTripOk Then
            row.HypothesisWinner = "INCONCLUSIVE"
            row.Reason = "INCONCLUSIVE_COORDINATE_TRANSFORM | " & If(ctx.RoundTripFailure, "round-trip falló")
            Return
        End If

        If Not row.CreationOk Then
            row.HypothesisWinner = "INCONCLUSIVE"
            row.Reason = "Creación fallida: " & If(row.CreationFailure, "")
            Return
        End If

        If Not String.Equals(row.RangeReadMethod, TypedRangeMethod, StringComparison.OrdinalIgnoreCase) Then
            row.HypothesisWinner = "INCONCLUSIVE"
            row.Reason = "INCONCLUSIVE_RANGE_READ_METHOD | Method=" & If(row.RangeReadMethod, "")
            Return
        End If

        Dim aScore = ScoreHypothesis(row.A_Ok, row.A_WithinReasonableArea, row.A_DistanceToCertifiedGeometry, row.A_DistanceToTarget, row.HasCertifiedTarget)
        Dim bScore = ScoreHypothesis(row.B_Ok, row.B_WithinReasonableArea, row.B_DistanceToCertifiedGeometry, row.B_DistanceToTarget, row.HasCertifiedTarget)

        If row.B_Ok AndAlso Not row.A_Ok Then
            row.HypothesisWinner = "VIEWLOCAL"
            row.Reason = "Solo la hipótesis B (RawDimensionRange como ViewLocal -> ViewToSheet 4 esquinas) produjo SheetRange."
        ElseIf row.A_Ok AndAlso Not row.B_Ok Then
            row.HypothesisWinner = "SHEET"
            row.Reason = "Solo la hipótesis A (RawDimensionRange interpretado como Sheet) produjo rango usable."
        ElseIf bScore >= aScore + 2 Then
            row.HypothesisWinner = "VIEWLOCAL"
            row.Reason = "Hipótesis B más coherente con geometría Sheet certificada. A_score=" & aScore.ToString(CultureInfo.InvariantCulture) & " B_score=" & bScore.ToString(CultureInfo.InvariantCulture)
        ElseIf aScore >= bScore + 2 Then
            row.HypothesisWinner = "SHEET"
            row.Reason = "Hipótesis A más coherente con geometría Sheet certificada. A_score=" & aScore.ToString(CultureInfo.InvariantCulture) & " B_score=" & bScore.ToString(CultureInfo.InvariantCulture)
        Else
            row.HypothesisWinner = "AMBIGUOUS"
            row.Reason = "A y B siguen siendo competitivas. A_score=" & aScore.ToString(CultureInfo.InvariantCulture) & " B_score=" & bScore.ToString(CultureInfo.InvariantCulture)
        End If
    End Sub

    Private Shared Function ScoreHypothesis(ok As Boolean,
                                            withinReasonable As Boolean,
                                            distanceToGeom As Double,
                                            distanceToTarget As Double,
                                            hasTarget As Boolean) As Integer
        If Not ok Then Return 0
        Dim score As Integer = 0
        If withinReasonable Then score += 2
        If Not Double.IsNaN(distanceToGeom) AndAlso distanceToGeom <= 0.05R Then score += 1
        If hasTarget AndAlso Not Double.IsNaN(distanceToTarget) AndAlso distanceToTarget <= 0.02R Then score += 2
        Return score
    End Function

    Private Shared Sub StampNativeComparison(row As CoordinateContractCaseRow, ctx As ViewContext)
        If ctx Is Nothing Then Return
        row.CertifiedMinX = ctx.CertifiedGeometrySheetRange.MinX
        row.CertifiedMinY = ctx.CertifiedGeometrySheetRange.MinY
        row.CertifiedMaxX = ctx.CertifiedGeometrySheetRange.MaxX
        row.CertifiedMaxY = ctx.CertifiedGeometrySheetRange.MaxY
        row.CertifiedWidth = ctx.CertifiedGeometrySheetRange.Width
        row.CertifiedHeight = ctx.CertifiedGeometrySheetRange.Height
        row.RoundTripViewErrorX = ctx.RoundTripViewErrorX
        row.RoundTripViewErrorY = ctx.RoundTripViewErrorY
        row.RoundTripSheetErrorX = ctx.RoundTripSheetErrorX
        row.RoundTripSheetErrorY = ctx.RoundTripSheetErrorY
        If ctx.NativeRange.Available Then
            row.NativeMinX = ctx.NativeRange.MinX
            row.NativeMinY = ctx.NativeRange.MinY
            row.NativeMaxX = ctx.NativeRange.MaxX
            row.NativeMaxY = ctx.NativeRange.MaxY
            row.NativeWidth = ctx.NativeRange.Width
            row.NativeHeight = ctx.NativeRange.Height
            row.DeltaNativeMinXVsCertified = ctx.NativeRange.MinX - ctx.CertifiedGeometrySheetRange.MinX
            row.DeltaNativeMinYVsCertified = ctx.NativeRange.MinY - ctx.CertifiedGeometrySheetRange.MinY
            row.DeltaNativeMaxXVsCertified = ctx.NativeRange.MaxX - ctx.CertifiedGeometrySheetRange.MaxX
            row.DeltaNativeMaxYVsCertified = ctx.NativeRange.MaxY - ctx.CertifiedGeometrySheetRange.MaxY
        End If
    End Sub

    Private Shared Function BuildCertifiedCircles(viewObj As Object, declaredViewIndex As Integer) As List(Of CertifiedCircle)
        Dim result As New List(Of CertifiedCircle)()
        Dim collection As Object = CallByName(viewObj, "DVCircles2d", CallType.Get)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim circleObj As Object = Nothing
            Try
                circleObj = CallByName(collection, "Item", CallType.Method, i)
            Catch
            End Try
            If circleObj Is Nothing Then Continue For

            Dim rawX As Double = Double.NaN, rawY As Double = Double.NaN
            If Not TryGetCenterPointDirect(circleObj, rawX, rawY) Then Continue For
            Dim diag As New DftCoordinatePointDiagnostic()
            Dim sheetCenter As SheetPoint
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(rawX, rawY), sheetCenter, diag, declaredViewIndex) Then Continue For

            result.Add(New CertifiedCircle With {
                .SourceObject = circleObj,
                .RawCenter = New ViewPoint(rawX, rawY),
                .SheetCenter = sheetCenter,
                .ResolverSuccess = True,
                .ResolverMethod = diag.MethodUsed,
                .ResolverFailure = diag.FailureReason
            })
        Next
        Return result
    End Function

    Private Shared Function BuildCertifiedLines(viewObj As Object, declaredViewIndex As Integer) As List(Of CertifiedLine)
        Dim result As New List(Of CertifiedLine)()
        Dim collection As Object = CallByName(viewObj, "DVLines2d", CallType.Get)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim lineObj As Object = Nothing
            Try
                lineObj = CallByName(collection, "Item", CallType.Method, i)
            Catch
            End Try
            If lineObj Is Nothing Then Continue For

            Dim x1 As Double = Double.NaN, y1 As Double = Double.NaN, x2 As Double = Double.NaN, y2 As Double = Double.NaN
            If Not TryGetLineEndpointsDirect(lineObj, x1, y1, x2, y2) Then Continue For

            Dim s1 As SheetPoint, s2 As SheetPoint, midSheet As SheetPoint
            Dim d1 As New DftCoordinatePointDiagnostic()
            Dim d2 As New DftCoordinatePointDiagnostic()
            Dim dMid As New DftCoordinatePointDiagnostic()
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(x1, y1), s1, d1, declaredViewIndex) Then Continue For
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(x2, y2), s2, d2, declaredViewIndex) Then Continue For

            Dim rawMid As New ViewPoint((x1 + x2) * 0.5R, (y1 + y2) * 0.5R)
            Dim midOk = DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, rawMid, midSheet, dMid, declaredViewIndex)
            If Not midOk Then Continue For

            Dim dx = Math.Abs(s1.X - s2.X)
            Dim dy = Math.Abs(s1.Y - s2.Y)
            result.Add(New CertifiedLine With {
                .SourceObject = lineObj,
                .RawStart = New ViewPoint(x1, y1),
                .RawEnd = New ViewPoint(x2, y2),
                .RawMid = rawMid,
                .SheetStart = s1,
                .SheetEnd = s2,
                .SheetMid = midSheet,
                .MidResolverSuccess = True,
                .IsVerticalSheet = dx <= AxisToleranceMeters AndAlso dy > AxisToleranceMeters,
                .IsHorizontalSheet = dy <= AxisToleranceMeters AndAlso dx > AxisToleranceMeters
            })
        Next
        Return result
    End Function

    Private Shared Function BuildCertifiedArcs(viewObj As Object, declaredViewIndex As Integer) As List(Of CertifiedArc)
        Dim result As New List(Of CertifiedArc)()
        Dim collection As Object = CallByName(viewObj, "DVArcs2d", CallType.Get)
        Dim count As Integer = SafeCount(collection)
        For i As Integer = 1 To count
            Dim arcObj As Object = Nothing
            Try
                arcObj = CallByName(collection, "Item", CallType.Method, i)
            Catch
            End Try
            If arcObj Is Nothing Then Continue For

            Dim cx As Double = Double.NaN, cy As Double = Double.NaN
            If Not TryGetCenterPointDirect(arcObj, cx, cy) Then Continue For
            Dim diag As New DftCoordinatePointDiagnostic()
            Dim sheetCenter As SheetPoint
            If Not DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(cx, cy), sheetCenter, diag, declaredViewIndex) Then Continue For

            Dim arc As New CertifiedArc With {
                .SourceObject = arcObj,
                .RawCenter = New ViewPoint(cx, cy),
                .SheetCenter = sheetCenter,
                .ResolverSuccess = True
            }

            Dim sx As Double = Double.NaN, sy As Double = Double.NaN
            If TryGetNamedPoint(arcObj, "GetStartPoint", sx, sy) Then
                Dim startSheet As SheetPoint
                If DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(sx, sy), startSheet, Nothing, declaredViewIndex) Then
                    arc.HasSheetStart = True
                    arc.SheetStart = startSheet
                End If
            End If
            Dim ex As Double = Double.NaN, ey As Double = Double.NaN
            If TryGetNamedPoint(arcObj, "GetEndPoint", ex, ey) Then
                Dim endSheet As SheetPoint
                If DftSheetCoordinateResolver.TryViewPointToSheet(viewObj, New ViewPoint(ex, ey), endSheet, Nothing, declaredViewIndex) Then
                    arc.HasSheetEnd = True
                    arc.SheetEnd = endSheet
                End If
            End If
            result.Add(arc)
        Next
        Return result
    End Function

    Private Shared Function FindCertifiedHoleRow(circles As List(Of CertifiedCircle)) As CertifiedPair
        If circles Is Nothing Then Return Nothing
        Dim best As List(Of CertifiedCircle) = Nothing
        For Each group In circles.GroupBy(Function(c) CInt(Math.Round(c.SheetCenter.Y / RowToleranceMeters, MidpointRounding.AwayFromZero)))
            Dim row = group.OrderBy(Function(c) c.SheetCenter.X).ToList()
            If row.Count >= 2 AndAlso (best Is Nothing OrElse row.Count > best.Count) Then best = row
        Next
        If best Is Nothing Then Return Nothing
        Return New CertifiedPair With {.A = best(0), .B = best(1)}
    End Function

    Private Shared Function FindCertifiedHoleColumn(circles As List(Of CertifiedCircle)) As CertifiedPair
        If circles Is Nothing Then Return Nothing
        Dim best As List(Of CertifiedCircle) = Nothing
        For Each group In circles.GroupBy(Function(c) CInt(Math.Round(c.SheetCenter.X / RowToleranceMeters, MidpointRounding.AwayFromZero)))
            Dim col = group.OrderBy(Function(c) c.SheetCenter.Y).ToList()
            If col.Count >= 2 AndAlso (best Is Nothing OrElse col.Count > best.Count) Then best = col
        Next
        If best Is Nothing Then Return Nothing
        Return New CertifiedPair With {.A = best(0), .B = best(1)}
    End Function

    Private Shared Function EvaluateRoundTrip(viewObj As Object,
                                              declaredViewIndex As Integer,
                                              circles As List(Of CertifiedCircle),
                                              lines As List(Of CertifiedLine),
                                              arcs As List(Of CertifiedArc)) As RoundTripResult
        Dim result As New RoundTripResult()
        Dim raw As ViewPoint
        Dim sheet As SheetPoint
        If circles IsNot Nothing AndAlso circles.Count > 0 Then
            raw = circles(0).RawCenter
            sheet = circles(0).SheetCenter
        ElseIf lines IsNot Nothing AndAlso lines.Count > 0 Then
            raw = lines(0).RawMid
            sheet = lines(0).SheetMid
        ElseIf arcs IsNot Nothing AndAlso arcs.Count > 0 Then
            raw = arcs(0).RawCenter
            sheet = arcs(0).SheetCenter
        Else
            result.Ok = False
            result.Failure = "Sin punto certificado para round-trip."
            Return result
        End If

        Dim viewFinal As ViewPoint
        Dim d1 As DftCoordinatePointDiagnostic = Nothing
        Dim d2 As DftCoordinatePointDiagnostic = Nothing
        If Not DftSheetCoordinateResolver.TryRoundTripViewToSheetToView(viewObj, raw, viewFinal, d1, d2, declaredViewIndex) Then
            result.Ok = False
            result.Failure = "View->Sheet->View falló."
            Return result
        End If
        result.ViewErrorX = viewFinal.X - raw.X
        result.ViewErrorY = viewFinal.Y - raw.Y

        Dim sheetFinal As SheetPoint
        Dim d3 As DftCoordinatePointDiagnostic = Nothing
        Dim d4 As DftCoordinatePointDiagnostic = Nothing
        If Not DftSheetCoordinateResolver.TryRoundTripSheetToViewToSheet(viewObj, sheet, sheetFinal, d3, d4, declaredViewIndex) Then
            result.Ok = False
            result.Failure = "Sheet->View->Sheet falló."
            Return result
        End If
        result.SheetErrorX = sheetFinal.X - sheet.X
        result.SheetErrorY = sheetFinal.Y - sheet.Y
        result.Ok = IsSmall(result.ViewErrorX) AndAlso IsSmall(result.ViewErrorY) AndAlso IsSmall(result.SheetErrorX) AndAlso IsSmall(result.SheetErrorY)
        If Not result.Ok Then result.Failure = "Round-trip residual no nulo."
        Return result
    End Function

    Private Shared Function ReadDrawingViewNativeRange(viewObj As Object) As DrawingViewNativeRange
        Dim native As New DrawingViewNativeRange()
        native.Available = False
        native.MinX = Double.NaN : native.MinY = Double.NaN : native.MaxX = Double.NaN : native.MaxY = Double.NaN
        If viewObj Is Nothing Then
            native.ReadFailure = "DrawingView is Nothing."
            Return native
        End If
        Try
            Dim x1 As Double = Double.NaN, y1 As Double = Double.NaN, x2 As Double = Double.NaN, y2 As Double = Double.NaN
            Dim dv = TryCast(viewObj, DrawingView)
            If dv IsNot Nothing Then
                dv.Range(x1, y1, x2, y2)
            Else
                CallByName(viewObj, "Range", CallType.Method, x1, y1, x2, y2)
            End If
            If Double.IsNaN(x1) OrElse Double.IsNaN(y1) OrElse Double.IsNaN(x2) OrElse Double.IsNaN(y2) Then
                native.ReadFailure = "DrawingView.Range no finito."
                Return native
            End If
            Return New DrawingViewNativeRange(x1, y1, x2, y2)
        Catch ex As Exception
            native.ReadFailure = ex.Message
            Return native
        End Try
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
        If Double.IsNaN(minX) OrElse Double.IsInfinity(minX) Then Return False
        If (Math.Abs(maxX - minX) + Math.Abs(maxY - minY)) <= DegenerateLimit Then Return False
        result = New SheetRange(minX, minY, maxX, maxY)
        Return True
    End Function

    Private Shared Function IsWithinReasonableArea(range As SheetRange, body As SheetRange) As Boolean
        Dim inflate = Math.Max(Math.Max(body.Width, body.Height), 0.05R)
        Dim reasonable As New SheetRange(body.MinX - inflate, body.MinY - inflate, body.MaxX + inflate, body.MaxY + inflate)
        Return reasonable.ContainsRange(range)
    End Function

    Private Shared Function BaseRow(ctx As ViewContext, caseId As String, kind As String, creationApi As String) As CoordinateContractCaseRow
        Dim row As New CoordinateContractCaseRow With {
            .CaseId = caseId,
            .DimensionKind = kind,
            .CreationApi = creationApi,
            .ViewName = ctx.ViewName,
            .ViewIndex = ctx.ViewIndex,
            .ScaleFactor = If(ctx.Snapshot Is Nothing, Double.NaN, ctx.Snapshot.ScaleFactor),
            .OriginX = If(ctx.Snapshot Is Nothing, Double.NaN, ctx.Snapshot.OriginX),
            .OriginY = If(ctx.Snapshot Is Nothing, Double.NaN, ctx.Snapshot.OriginY)
        }
        StampNativeComparison(row, ctx)
        Return row
    End Function

    Private Shared Function Skip(row As CoordinateContractCaseRow, reason As String) As CoordinateContractCaseRow
        row.CaseStatus = "SKIPPED"
        row.SkipReason = reason
        row.HypothesisWinner = "SKIPPED"
        row.Reason = reason
        Return row
    End Function

    Private Shared Function BuildAllSkipped(reason As String) As List(Of CoordinateContractCaseRow)
        Dim ids As String() = {"CASE_H_LINEAR", "CASE_V_LINEAR", "CASE_TOTAL_LINEAR", "CASE_DIAMETER", "CASE_RADIUS"}
        Dim kinds As String() = {"H_LINEAR", "V_LINEAR", "TOTAL_LINEAR", "DIAMETER", "RADIUS"}
        Dim apis As String() = {"AddDistanceBetweenObjects", "AddDistanceBetweenObjects", "AddDistanceBetweenObjects", "AddCircularDiameter", "AddRadialDiameter"}
        Dim list As New List(Of CoordinateContractCaseRow)()
        For i As Integer = 0 To ids.Length - 1
            Dim row As New CoordinateContractCaseRow With {
                .CaseId = ids(i),
                .DimensionKind = kinds(i),
                .CreationApi = apis(i)
            }
            list.Add(Skip(row, reason))
        Next
        Return list
    End Function

    Private Shared Sub FillTwoCertifiedInputs(row As CoordinateContractCaseRow, a As CertifiedCircle, b As CertifiedCircle)
        row.Object1Type = SafeTypeName(a.SourceObject)
        row.Object2Type = SafeTypeName(b.SourceObject)
        row.Input1RawX = a.RawCenter.X : row.Input1RawY = a.RawCenter.Y
        row.Input1SheetX = a.SheetCenter.X : row.Input1SheetY = a.SheetCenter.Y
        row.Input2RawX = b.RawCenter.X : row.Input2RawY = b.RawCenter.Y
        row.Input2SheetX = b.SheetCenter.X : row.Input2SheetY = b.SheetCenter.Y
    End Sub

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

    Private Shared Function TryGetNamedPoint(obj As Object, methodName As String, ByRef x As Double, ByRef y As Double) As Boolean
        x = Double.NaN : y = Double.NaN
        If obj Is Nothing Then Return False
        Try
            CallByName(obj, methodName, CallType.Method, x, y)
            Return AreFinite(x, y)
        Catch
            Return False
        End Try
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

    Private Shared Function ResolveViewName(viewObj As Object, snapshot As DftDrawingViewSnapshot, declaredViewIndex As Integer) As String
        If snapshot IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(snapshot.DrawingViewName) Then Return snapshot.DrawingViewName
        Try
            Dim name = Convert.ToString(CallByName(viewObj, "Name", CallType.Get), CultureInfo.InvariantCulture)
            If Not String.IsNullOrWhiteSpace(name) Then Return name
        Catch
        End Try
        Return "View_" & declaredViewIndex.ToString(CultureInfo.InvariantCulture)
    End Function

    Private Shared Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function SafeTypeName(obj As Object) As String
        If obj Is Nothing Then Return ""
        Try
            Return TypeName(obj)
        Catch
            Return ""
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
        Return Math.Abs(value) <= DegenerateLimit
    End Function

    Private Shared Sub WriteCsv(sessionFolder As String, rows As List(Of CoordinateContractCaseRow), logger As AppLogger)
        Dim filePath As String = Path.Combine(sessionFolder, "coord_contract_matrix.csv")
        Dim headers As String() = {
            "CaseId", "CaseStatus", "DimensionKind",
            "CreationApi", "CreationMethod", "CreationOk", "CreationFailure",
            "ViewName", "ViewIndex", "ScaleFactor", "OriginX", "OriginY",
            "Object1Type", "Object2Type",
            "Input1RawX", "Input1RawY", "Input1SheetX", "Input1SheetY",
            "Input2RawX", "Input2RawY", "Input2SheetX", "Input2SheetY",
            "RangeReadMethod", "RangeReadFailure",
            "RawMinX", "RawMinY", "RawMaxX", "RawMaxY", "RawWidth", "RawHeight", "RawCenterX", "RawCenterY",
            "A_MinX", "A_MinY", "A_MaxX", "A_MaxY", "A_Width", "A_Height", "A_CenterX", "A_CenterY",
            "A_WithinReasonableArea", "A_DistanceToCertifiedGeometry", "A_DistanceToTarget",
            "B_MinX", "B_MinY", "B_MaxX", "B_MaxY", "B_Width", "B_Height", "B_CenterX", "B_CenterY",
            "B_WithinReasonableArea", "B_DistanceToCertifiedGeometry", "B_DistanceToTarget",
            "RawP1X", "RawP1Y", "RawP2X", "RawP2Y", "RawP3X", "RawP3Y", "RawP4X", "RawP4Y",
            "SheetP1X", "SheetP1Y", "SheetP2X", "SheetP2Y", "SheetP3X", "SheetP3Y", "SheetP4X", "SheetP4Y",
            "HypothesisWinner", "Reason",
            "NativeMinX", "NativeMinY", "NativeMaxX", "NativeMaxY", "NativeWidth", "NativeHeight",
            "CertifiedMinX", "CertifiedMinY", "CertifiedMaxX", "CertifiedMaxY", "CertifiedWidth", "CertifiedHeight",
            "DeltaNativeMinXVsCertified", "DeltaNativeMinYVsCertified", "DeltaNativeMaxXVsCertified", "DeltaNativeMaxYVsCertified",
            "RoundTripViewErrorX", "RoundTripViewErrorY", "RoundTripSheetErrorX", "RoundTripSheetErrorY",
            "TargetSheetX", "TargetSheetY"
        }
        Dim sb As New StringBuilder()
        sb.AppendLine(String.Join(";", headers))
        If rows IsNot Nothing Then
            For Each row In rows
                If row Is Nothing Then Continue For
                Dim values As String() = {
                    Csv(row.CaseId), Csv(row.CaseStatus), Csv(row.DimensionKind),
                    Csv(row.CreationApi), Csv(row.CreationMethod), row.CreationOk.ToString(), Csv(row.CreationFailure),
                    Csv(row.ViewName), row.ViewIndex.ToString(CultureInfo.InvariantCulture), Fmt(row.ScaleFactor), Fmt(row.OriginX), Fmt(row.OriginY),
                    Csv(row.Object1Type), Csv(row.Object2Type),
                    Fmt(row.Input1RawX), Fmt(row.Input1RawY), Fmt(row.Input1SheetX), Fmt(row.Input1SheetY),
                    Fmt(row.Input2RawX), Fmt(row.Input2RawY), Fmt(row.Input2SheetX), Fmt(row.Input2SheetY),
                    Csv(row.RangeReadMethod), Csv(row.RangeReadFailure),
                    Fmt(row.RawMinX), Fmt(row.RawMinY), Fmt(row.RawMaxX), Fmt(row.RawMaxY), Fmt(row.RawWidth), Fmt(row.RawHeight), Fmt(row.RawCenterX), Fmt(row.RawCenterY),
                    Fmt(row.A_MinX), Fmt(row.A_MinY), Fmt(row.A_MaxX), Fmt(row.A_MaxY), Fmt(row.A_Width), Fmt(row.A_Height), Fmt(row.A_CenterX), Fmt(row.A_CenterY),
                    row.A_WithinReasonableArea.ToString(), Fmt(row.A_DistanceToCertifiedGeometry), Fmt(row.A_DistanceToTarget),
                    Fmt(row.B_MinX), Fmt(row.B_MinY), Fmt(row.B_MaxX), Fmt(row.B_MaxY), Fmt(row.B_Width), Fmt(row.B_Height), Fmt(row.B_CenterX), Fmt(row.B_CenterY),
                    row.B_WithinReasonableArea.ToString(), Fmt(row.B_DistanceToCertifiedGeometry), Fmt(row.B_DistanceToTarget),
                    Fmt(row.RawP1X), Fmt(row.RawP1Y), Fmt(row.RawP2X), Fmt(row.RawP2Y), Fmt(row.RawP3X), Fmt(row.RawP3Y), Fmt(row.RawP4X), Fmt(row.RawP4Y),
                    Fmt(row.SheetP1X), Fmt(row.SheetP1Y), Fmt(row.SheetP2X), Fmt(row.SheetP2Y), Fmt(row.SheetP3X), Fmt(row.SheetP3Y), Fmt(row.SheetP4X), Fmt(row.SheetP4Y),
                    Csv(row.HypothesisWinner), Csv(row.Reason),
                    Fmt(row.NativeMinX), Fmt(row.NativeMinY), Fmt(row.NativeMaxX), Fmt(row.NativeMaxY), Fmt(row.NativeWidth), Fmt(row.NativeHeight),
                    Fmt(row.CertifiedMinX), Fmt(row.CertifiedMinY), Fmt(row.CertifiedMaxX), Fmt(row.CertifiedMaxY), Fmt(row.CertifiedWidth), Fmt(row.CertifiedHeight),
                    Fmt(row.DeltaNativeMinXVsCertified), Fmt(row.DeltaNativeMinYVsCertified), Fmt(row.DeltaNativeMaxXVsCertified), Fmt(row.DeltaNativeMaxYVsCertified),
                    Fmt(row.RoundTripViewErrorX), Fmt(row.RoundTripViewErrorY), Fmt(row.RoundTripSheetErrorX), Fmt(row.RoundTripSheetErrorY),
                    Fmt(row.TargetSheetX), Fmt(row.TargetSheetY)
                }
                sb.AppendLine(String.Join(";", values))
            Next
        End If
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8)
        logger.Log("[COORD_CONTRACT][CSV] " & filePath)
    End Sub

    Private Shared Sub WriteSummary(sessionFolder As String,
                                    rows As List(Of CoordinateContractCaseRow),
                                    ctx As ViewContext,
                                    saveWarning As String,
                                    logger As AppLogger)
        Dim filePath As String = Path.Combine(sessionFolder, "coord_contract_matrix_summary.txt")
        Dim sb As New StringBuilder()
        sb.AppendLine("coord_contract_matrix summary")
        sb.AppendLine("FASE A3 — matriz de contratos Dimension.Range")
        sb.AppendLine("Los resultados NO son contratos de producción.")
        If ctx IsNot Nothing Then
            sb.AppendLine("View=" & ctx.ViewIndex.ToString(CultureInfo.InvariantCulture) & " " & ctx.ViewName)
            sb.AppendLine("CertifiedGeometrySheetRange=(" & Fmt(ctx.CertifiedGeometrySheetRange.MinX) & "," & Fmt(ctx.CertifiedGeometrySheetRange.MinY) & ")-(" &
                          Fmt(ctx.CertifiedGeometrySheetRange.MaxX) & "," & Fmt(ctx.CertifiedGeometrySheetRange.MaxY) & ")")
            sb.AppendLine("DrawingViewNativeRange=(" & Fmt(If(ctx.NativeRange.Available, ctx.NativeRange.MinX, Double.NaN)) & "," &
                          Fmt(If(ctx.NativeRange.Available, ctx.NativeRange.MinY, Double.NaN)) & ")-(" &
                          Fmt(If(ctx.NativeRange.Available, ctx.NativeRange.MaxX, Double.NaN)) & "," &
                          Fmt(If(ctx.NativeRange.Available, ctx.NativeRange.MaxY, Double.NaN)) & ")")
            sb.AppendLine("DrawingViewNativeRange se compara DIRECTAMENTE con CertifiedGeometrySheetRange.")
            sb.AppendLine("No se usa DrawingView.Range para decidir el sistema de Dimension.Range.")
            If ctx.NativeRange.Available Then
                Dim hypoSheet As SheetRange
                Dim hypoDiag As New DftCoordinateRangeDiagnostic()
                Dim hypoOk = DftSheetCoordinateResolver.TryViewRangeToSheet(
                    ctx.ViewObject,
                    ctx.NativeRange.AsViewRangeForDiagnosticHypothesisOnly(),
                    hypoSheet,
                    hypoDiag,
                    ctx.ViewIndex)
                sb.AppendLine("DIAGNOSTIC_HYPOTHESIS_ONLY NativeRange-as-ViewLocal->Sheet ok=" & hypoOk.ToString() &
                              " range=(" & Fmt(If(hypoOk, hypoSheet.MinX, Double.NaN)) & "," & Fmt(If(hypoOk, hypoSheet.MinY, Double.NaN)) & ")-(" &
                              Fmt(If(hypoOk, hypoSheet.MaxX, Double.NaN)) & "," & Fmt(If(hypoOk, hypoSheet.MaxY, Double.NaN)) & ")")
                sb.AppendLine("DIAGNOSTIC_HYPOTHESIS_ONLY no participa en HypothesisWinner.")
            End If
            sb.AppendLine("RoundTripOk=" & ctx.RoundTripOk.ToString() & " failure=" & If(ctx.RoundTripFailure, ""))
        End If
        sb.AppendLine()
        sb.AppendLine("CASE                 API                         RESULT")
        sb.AppendLine("------------------------------------------------------------")
        If rows IsNot Nothing Then
            For Each row In rows
                If row Is Nothing Then Continue For
                Dim resultText = If(String.Equals(row.CaseStatus, "SKIPPED", StringComparison.OrdinalIgnoreCase), "SKIPPED", row.HypothesisWinner)
                sb.AppendLine(Pad(row.CaseId, 20) & Pad(If(row.CreationApi, ""), 28) & resultText)
                If Not String.IsNullOrWhiteSpace(row.Reason) Then sb.AppendLine("  Reason=" & row.Reason)
                If Not String.IsNullOrWhiteSpace(row.SkipReason) AndAlso Not String.Equals(row.SkipReason, row.Reason) Then
                    sb.AppendLine("  SkipReason=" & row.SkipReason)
                End If
            Next
        End If
        sb.AppendLine()
        sb.AppendLine("No generalizar. Cada API COM tiene contrato propio.")
        If Not String.IsNullOrWhiteSpace(saveWarning) Then sb.AppendLine("SaveWarning=" & saveWarning)
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8)
        logger.Log("[COORD_CONTRACT][SUMMARY] " & filePath)
    End Sub

    Private Shared Function Pad(value As String, width As Integer) As String
        Dim text = If(value, "")
        If text.Length >= width Then Return text & " "
        Return text.PadRight(width)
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

    Private NotInheritable Class ViewContext
        Public Property Sheet As Sheet
        Public Property ViewObject As Object
        Public Property ViewName As String = ""
        Public Property ViewIndex As Integer
        Public Property Snapshot As DftDrawingViewSnapshot
        Public Property Circles As List(Of CertifiedCircle)
        Public Property Lines As List(Of CertifiedLine)
        Public Property Arcs As List(Of CertifiedArc)
        Public Property CertifiedGeometrySheetRange As SheetRange
        Public Property NativeRange As DrawingViewNativeRange
        Public Property RoundTripOk As Boolean
        Public Property RoundTripViewErrorX As Double = Double.NaN
        Public Property RoundTripViewErrorY As Double = Double.NaN
        Public Property RoundTripSheetErrorX As Double = Double.NaN
        Public Property RoundTripSheetErrorY As Double = Double.NaN
        Public Property RoundTripFailure As String = ""
    End Class

    Private NotInheritable Class CertifiedCircle
        Public Property SourceObject As Object
        Public Property RawCenter As ViewPoint
        Public Property SheetCenter As SheetPoint
        Public Property ResolverSuccess As Boolean
        Public Property ResolverMethod As String = ""
        Public Property ResolverFailure As String = ""
    End Class

    Private NotInheritable Class CertifiedLine
        Public Property SourceObject As Object
        Public Property RawStart As ViewPoint
        Public Property RawEnd As ViewPoint
        Public Property RawMid As ViewPoint
        Public Property SheetStart As SheetPoint
        Public Property SheetEnd As SheetPoint
        Public Property SheetMid As SheetPoint
        Public Property MidResolverSuccess As Boolean
        Public Property IsVerticalSheet As Boolean
        Public Property IsHorizontalSheet As Boolean
    End Class

    Private NotInheritable Class CertifiedArc
        Public Property SourceObject As Object
        Public Property RawCenter As ViewPoint
        Public Property SheetCenter As SheetPoint
        Public Property ResolverSuccess As Boolean
        Public Property HasSheetStart As Boolean
        Public Property SheetStart As SheetPoint
        Public Property HasSheetEnd As Boolean
        Public Property SheetEnd As SheetPoint
    End Class

    Private NotInheritable Class CertifiedPair
        Public Property A As CertifiedCircle
        Public Property B As CertifiedCircle
    End Class

    Private NotInheritable Class RoundTripResult
        Public Property Ok As Boolean
        Public Property ViewErrorX As Double = Double.NaN
        Public Property ViewErrorY As Double = Double.NaN
        Public Property SheetErrorX As Double = Double.NaN
        Public Property SheetErrorY As Double = Double.NaN
        Public Property Failure As String = ""
    End Class
End Class
