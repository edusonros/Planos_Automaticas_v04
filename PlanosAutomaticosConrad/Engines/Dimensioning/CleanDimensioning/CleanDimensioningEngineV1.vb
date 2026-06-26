Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport
Imports Dimension = SolidEdgeFrameworkSupport.Dimension

Namespace CleanDimensioning

    Public Class CleanDimensioningEngineV1
        Private Const InitValue As Double = -987654321.0R
        Private Const SheetTolerance As Double = 0.0000005R
        Private Const RawTolerance As Double = 0.0000005R
        Private Const ValueTolerance As Double = 0.001R
        Private Const ExteriorReferenceGroupingTolerance As Double = 0.00005R
        Private Const CleanDimensionFinalColor As Integer = 16711680 ' COLORREF RGB(0, 0, 255)

        Private ReadOnly _log As Action(Of String)
        Public Property SmallSideMinimumRaw As Double = 0.001R
        Public Property EnableHybridEnrichment As Boolean = False
        Public Property EnableExtendedElementCandidates As Boolean = False
        Public Property EnableFinalDimensionColor As Boolean = True
        Public Property EngineLabel As String = "Clean DIM V1"

        Public Sub New(Optional log As Action(Of String) = Nothing)
            _log = log
        End Sub

        Public Function InspectDrawingViewsForDimensioning(draftDoc As DraftDocument) As List(Of DimensionableViewInfo)
            If draftDoc Is Nothing Then Throw New ArgumentNullException(NameOf(draftDoc))
            Log("[CLEAN_DIM][VIEW_SCAN_ENTER]")

            Dim sheet As Sheet = GetActiveSheet(draftDoc)
            If sheet Is Nothing Then Throw New InvalidOperationException("No hay hoja activa en el DFT.")

            Dim result As New List(Of DimensionableViewInfo)()
            Dim views As Object = sheet.DrawingViews
            Dim count As Integer = SafeCount(views)
            For i As Integer = 1 To count
                Dim dv As DrawingView = Nothing
                Try : dv = CType(views.Item(i), DrawingView) : Catch : dv = Nothing : End Try
                If dv Is Nothing Then Continue For

                Dim info As DimensionableViewInfo = InspectOneView(sheet, dv, i)
                result.Add(info)
                Log("[CLEAN_DIM][VIEW_FOUND] index=" & info.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                    " name=" & info.ViewName &
                    " scale=" & Fmt(info.ScaleFactor) &
                    " rotation=" & Fmt(info.RotationAngle) &
                    " bboxSheet=(" & Fmt(info.SheetMinX) & ";" & Fmt(info.SheetMinY) & ")-(" & Fmt(info.SheetMaxX) & ";" & Fmt(info.SheetMaxY) & ")" &
                    " bboxRaw=(" & Fmt(info.RawMinX) & ";" & Fmt(info.RawMinY) & ")-(" & Fmt(info.RawMaxX) & ";" & Fmt(info.RawMaxY) & ")")
                Log("[CLEAN_DIM][VIEW_GEOM_STATS] index=" & info.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                    " h=" & info.HorizontalLinesCount.ToString(CultureInfo.InvariantCulture) &
                    " v=" & info.VerticalLinesCount.ToString(CultureInfo.InvariantCulture) &
                    " inclined=" & info.InclinedLinesCount.ToString(CultureInfo.InvariantCulture) &
                    " circles=" & info.CirclesCount.ToString(CultureInfo.InvariantCulture) &
                    " arcs=" & info.ArcsCount.ToString(CultureInfo.InvariantCulture) &
                    " splines=" & info.SplinesCount.ToString(CultureInfo.InvariantCulture))
                Log("[CLEAN_DIM][VIEW_ROLE_CANDIDATE] index=" & info.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                    " role=" & info.RoleCandidate.ToString() &
                    " reason=" & info.RoleReason)
            Next

            Dim dimensionable As Integer = result.Where(Function(v) v.IsDimensionable).Count()
            Log("[CLEAN_DIM][VIEW_SCAN_SUMMARY] total=" & result.Count.ToString(CultureInfo.InvariantCulture) &
                " dimensionable=" & dimensionable.ToString(CultureInfo.InvariantCulture) &
                " skipped=" & (result.Count - dimensionable).ToString(CultureInfo.InvariantCulture))
            Return result
        End Function

        Public Function BuildPromptText(views As IList(Of DimensionableViewInfo)) As String
            Dim lines As New List(Of String)()
            lines.Add("Vistas detectadas para Clean DIM V1:")
            If views Is Nothing OrElse views.Count = 0 Then
                lines.Add("(no se han detectado DrawingViews)")
                Return String.Join(Environment.NewLine, lines)
            End If
            For Each v In views
                lines.Add(v.ViewIndex.ToString(CultureInfo.InvariantCulture) & ". " & v.ViewName &
                          " [" & v.RoleCandidate.ToString() & "] " &
                          "scale=" & Fmt(v.ScaleFactor) &
                          " rot=" & Fmt(v.RotationAngle) &
                          " bboxSheet=(" & Fmt(v.SheetMinX) & ";" & Fmt(v.SheetMinY) & ")-(" & Fmt(v.SheetMaxX) & ";" & Fmt(v.SheetMaxY) & ") " &
                          "L H/V/I=" & v.HorizontalLinesCount.ToString(CultureInfo.InvariantCulture) &
                          "/" & v.VerticalLinesCount.ToString(CultureInfo.InvariantCulture) &
                          "/" & v.InclinedLinesCount.ToString(CultureInfo.InvariantCulture) &
                          " C=" & v.CirclesCount.ToString(CultureInfo.InvariantCulture) &
                          " A=" & v.ArcsCount.ToString(CultureInfo.InvariantCulture) &
                          " S=" & v.SplinesCount.ToString(CultureInfo.InvariantCulture) &
                          If(v.IsDimensionable, "", " SKIP=" & v.SkipReason))
            Next
            lines.Add("")
            lines.Add("Escribe: 1, 1,2, 1,2,3, all, all-no-iso")
            Return String.Join(Environment.NewLine, lines)
        End Function

        Public Function BuildDimensioningGeometryStudy(draftDoc As DraftDocument,
                                                       rawSelection As String,
                                                       outputFolder As String) As CleanDimensioningRunResult
            If draftDoc Is Nothing Then Throw New ArgumentNullException(NameOf(draftDoc))
            Dim result As New CleanDimensioningRunResult With {.Success = False, .Reason = "study_not_started"}
            Dim sheet As Sheet = GetActiveSheet(draftDoc)
            Dim views = InspectDrawingViewsForDimensioning(draftDoc)
            Dim indexes = ParseSelection(rawSelection, views)
            Dim plan = BuildPlan(draftDoc, sheet, views, indexes)
            Dim folder = NormalizeOutputFolder(draftDoc, outputFolder)
            result.StudyPath = CleanDimensioningReportWriter.WriteStudy(plan, folder, AddressOf Log)
            result.SdkMatrixPath = CleanDimensioningSdkStudy.WriteMethodMatrix(folder, AddressOf Log)
            result.Success = True
            result.Reason = "study_created"
            result.ViewCount = views.Count
            result.SelectedViewCount = indexes.Count
            result.CandidateCount = plan.CandidateCount
            result.Views = views
            result.Plan = plan
            Return result
        End Function

        Public Function ExecuteConfirmedDimensioningPlan(draftDoc As DraftDocument,
                                                         rawSelection As String,
                                                         outputFolder As String) As CleanDimensioningRunResult
            If draftDoc Is Nothing Then Throw New ArgumentNullException(NameOf(draftDoc))
            Log("[CLEAN_DIM][EXEC_ENTER]")
            Dim sheet As Sheet = GetActiveSheet(draftDoc)
            Dim views = InspectDrawingViewsForDimensioning(draftDoc)
            Dim indexes = ParseSelection(rawSelection, views)
            Dim plan = BuildPlan(draftDoc, sheet, views, indexes)
            Dim folder = NormalizeOutputFolder(draftDoc, outputFolder)

            Dim created As Integer = 0
            Dim failed As Integer = 0
            Dim createdDimensions As New List(Of Object)()
            For Each st In plan.ViewStudies
                If st Is Nothing Then Continue For
                For Each candidate In st.Candidates
                    Dim createdDim As Object = Nothing
                    Log("[CLEAN_DIM][DIM_CREATE_TRY] view=" & candidate.ViewName &
                        " name=" & candidate.Name &
                        " method=" & candidate.PreferredMethod)
                    If TryCreateCandidateDimension(sheet, candidate, createdDim) Then
                        created += 1
                        createdDimensions.Add(createdDim)
                        Log("[CLEAN_DIM][DIM_CREATE_OK] view=" & candidate.ViewName &
                            " name=" & candidate.Name &
                            " value=" & Fmt(candidate.CreatedValue))
                    Else
                        failed += 1
                        Log("[CLEAN_DIM][DIM_CREATE_FAIL] view=" & candidate.ViewName &
                            " name=" & candidate.Name &
                            " reason=" & candidate.FailureReason)
                    End If
                    Log("[CLEAN_DIM][DIM_FINAL] view=" & candidate.ViewName &
                        " name=" & candidate.Name &
                        " ok=" & candidate.Created.ToString())
                Next
            Next

            ApplyFinalDimensionColor(createdDimensions)
            Dim execPath = CleanDimensioningReportWriter.WriteExecution(plan, folder, AddressOf Log)
            Try
                If created > 0 Then draftDoc.Save()
            Catch ex As Exception
                plan.Warnings.Add("No se pudo guardar el DFT tras crear cotas: " & OneLine(ex.Message))
            End Try
            Log("[CLEAN_DIM][EXEC_SUMMARY] views=" & plan.ViewStudies.Count.ToString(CultureInfo.InvariantCulture) &
                " planned=" & plan.CandidateCount.ToString(CultureInfo.InvariantCulture) &
                " created=" & created.ToString(CultureInfo.InvariantCulture) &
                " failed=" & failed.ToString(CultureInfo.InvariantCulture))

            Return New CleanDimensioningRunResult With {
                .Success = (failed = 0),
                .Reason = If(failed = 0, "execution_completed", "execution_completed_with_failures"),
                .ExecutionPath = execPath,
                .ViewCount = views.Count,
                .SelectedViewCount = indexes.Count,
                .CandidateCount = plan.CandidateCount,
                .CreatedCount = created,
                .FailedCount = failed,
                .Views = views,
                .Plan = plan
            }
        End Function

        Public Function ParseSelection(rawSelection As String, views As IList(Of DimensionableViewInfo)) As List(Of Integer)
            Log("[CLEAN_DIM][USER_SELECTION_RAW] value=" & rawSelection)
            Dim result As New List(Of Integer)()
            Dim raw = If(rawSelection, "").Trim().ToLowerInvariant()
            If String.IsNullOrWhiteSpace(raw) Then
                Log("[CLEAN_DIM][USER_SELECTION_INVALID] reason=empty")
                Throw New InvalidOperationException("Selección vacía.")
            End If
            If views Is Nothing Then views = New List(Of DimensionableViewInfo)()

            If raw = "all" OrElse raw = "todo" OrElse raw = "todos" Then
                result.AddRange(views.Where(Function(v) v.IsDimensionable).Select(Function(v) v.ViewIndex))
            ElseIf raw = "all-no-iso" OrElse raw = "all_no_iso" OrElse raw = "todos-no-iso" Then
                result.AddRange(views.Where(Function(v) v.IsDimensionable AndAlso v.RoleCandidate <> CleanDimensionableViewRole.Isometric).Select(Function(v) v.ViewIndex))
            Else
                Dim parts = raw.Split(New Char() {","c, ";"c, " "c, ControlChars.Tab}, StringSplitOptions.RemoveEmptyEntries)
                For Each p In parts
                    Dim n As Integer
                    If Not Integer.TryParse(p.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, n) Then
                        Log("[CLEAN_DIM][USER_SELECTION_INVALID] reason=not_integer token=" & p)
                        Throw New InvalidOperationException("Selección inválida: " & p)
                    End If
                    Dim found = views.FirstOrDefault(Function(v) v.ViewIndex = n)
                    If found Is Nothing Then
                        Log("[CLEAN_DIM][USER_SELECTION_INVALID] reason=index_not_found index=" & n.ToString(CultureInfo.InvariantCulture))
                        Throw New InvalidOperationException("No existe la vista " & n.ToString(CultureInfo.InvariantCulture) & ".")
                    End If
                    If Not found.IsDimensionable Then
                        Log("[CLEAN_DIM][USER_SELECTION_INVALID] reason=view_not_dimensionable index=" & n.ToString(CultureInfo.InvariantCulture) & " skip=" & found.SkipReason)
                        Throw New InvalidOperationException("La vista " & n.ToString(CultureInfo.InvariantCulture) & " no es dimensionable: " & found.SkipReason)
                    End If
                    If Not result.Contains(n) Then result.Add(n)
                Next
            End If

            result = result.Distinct().OrderBy(Function(x) x).ToList()
            If result.Count = 0 Then
                Log("[CLEAN_DIM][USER_SELECTION_INVALID] reason=no_dimensionable_views")
                Throw New InvalidOperationException("La selección no contiene vistas dimensionables.")
            End If
            Log("[CLEAN_DIM][USER_SELECTION_PARSED] indexes=" & String.Join(",", result.Select(Function(x) x.ToString(CultureInfo.InvariantCulture)).ToArray()))
            Return result
        End Function

        Private Function InspectOneView(sheet As Sheet, dv As DrawingView, viewIndex As Integer) As DimensionableViewInfo
            Dim info As New DimensionableViewInfo With {
                .ViewIndex = viewIndex,
                .ViewName = SafeName(dv, "DrawingView" & viewIndex.ToString(CultureInfo.InvariantCulture)),
                .SheetName = SafeName(sheet, "Sheet"),
                .ScaleFactor = ReadDoubleProperty(dv, "ScaleFactor", 0.0R),
                .RotationAngle = ReadRotation(dv),
                .ViewObject = dv,
                .SheetObject = sheet
            }

            Dim rawMinX As Double? = Nothing
            Dim rawMaxX As Double? = Nothing
            Dim rawMinY As Double? = Nothing
            Dim rawMaxY As Double? = Nothing
            Dim sheetMinX As Double? = Nothing
            Dim sheetMaxX As Double? = Nothing
            Dim sheetMinY As Double? = Nothing
            Dim sheetMaxY As Double? = Nothing

            Dim lines As Object = Nothing
            Try : lines = dv.DVLines2d : Catch : lines = Nothing : End Try
            For li As Integer = 1 To SafeCount(lines)
                Dim ln = ExtractLine(dv, li)
                If ln.ErrorMessage <> "" Then Continue For
                Select Case ln.Orientation
                    Case "horizontal" : info.HorizontalLinesCount += 1
                    Case "vertical" : info.VerticalLinesCount += 1
                    Case "inclined" : info.InclinedLinesCount += 1
                End Select
                Expand(rawMinX, rawMaxX, ln.RawMinX, ln.RawMaxX)
                Expand(rawMinY, rawMaxY, ln.RawMinY, ln.RawMaxY)
                Expand(sheetMinX, sheetMaxX, ln.SheetMinX, ln.SheetMaxX)
                Expand(sheetMinY, sheetMaxY, ln.SheetMinY, ln.SheetMaxY)
            Next

            Dim circles As Object = Nothing
            Try : circles = dv.DVCircles2d : Catch : circles = Nothing : End Try
            info.CirclesCount = SafeCount(circles)
            For ci As Integer = 1 To info.CirclesCount
                Dim c = ExtractCircle(dv, ci)
                If c.ErrorMessage <> "" Then Continue For
                Expand(rawMinX, rawMaxX, c.RawCenterX - c.RawRadius, c.RawCenterX + c.RawRadius)
                Expand(rawMinY, rawMaxY, c.RawCenterY - c.RawRadius, c.RawCenterY + c.RawRadius)
                Expand(sheetMinX, sheetMaxX, c.SheetCenterX - c.SheetRadius, c.SheetCenterX + c.SheetRadius)
                Expand(sheetMinY, sheetMaxY, c.SheetCenterY - c.SheetRadius, c.SheetCenterY + c.SheetRadius)
            Next

            Dim arcs As Object = Nothing
            Try : arcs = dv.DVArcs2d : Catch : arcs = Nothing : End Try
            info.ArcsCount = SafeCount(arcs)
            For ai As Integer = 1 To info.ArcsCount
                Dim a = ExtractArc(dv, ai)
                If a.ErrorMessage <> "" Then Continue For
                Expand(rawMinX, rawMaxX, a.RawCenterX - a.RawRadius, a.RawCenterX + a.RawRadius)
                Expand(rawMinY, rawMaxY, a.RawCenterY - a.RawRadius, a.RawCenterY + a.RawRadius)
                Expand(sheetMinX, sheetMaxX, a.SheetCenterX - a.SheetRadius, a.SheetCenterX + a.SheetRadius)
                Expand(sheetMinY, sheetMaxY, a.SheetCenterY - a.SheetRadius, a.SheetCenterY + a.SheetRadius)
            Next

            Dim splines = ExtractSplines(dv)
            info.SplinesCount = splines.Count
            For Each s In splines
                If s Is Nothing OrElse s.ErrorMessage <> "" Then Continue For
                Expand(rawMinX, rawMaxX, s.RawMinX, s.RawMaxX)
                Expand(rawMinY, rawMaxY, s.RawMinY, s.RawMaxY)
                Expand(sheetMinX, sheetMaxX, s.SheetStartX, s.SheetEndX)
                Expand(sheetMinY, sheetMaxY, s.SheetStartY, s.SheetEndY)
            Next

            info.RawMinX = If(rawMinX.HasValue, rawMinX.Value, 0.0R)
            info.RawMaxX = If(rawMaxX.HasValue, rawMaxX.Value, 0.0R)
            info.RawMinY = If(rawMinY.HasValue, rawMinY.Value, 0.0R)
            info.RawMaxY = If(rawMaxY.HasValue, rawMaxY.Value, 0.0R)
            info.SheetMinX = If(sheetMinX.HasValue, sheetMinX.Value, 0.0R)
            info.SheetMaxX = If(sheetMaxX.HasValue, sheetMaxX.Value, 0.0R)
            info.SheetMinY = If(sheetMinY.HasValue, sheetMinY.Value, 0.0R)
            info.SheetMaxY = If(sheetMaxY.HasValue, sheetMaxY.Value, 0.0R)
            info.WidthRaw = Math.Abs(info.RawMaxX - info.RawMinX)
            info.HeightRaw = Math.Abs(info.RawMaxY - info.RawMinY)
            info.WidthSheet = Math.Abs(info.SheetMaxX - info.SheetMinX)
            info.HeightSheet = Math.Abs(info.SheetMaxY - info.SheetMinY)
            info.UsableGeometryCount = info.HorizontalLinesCount + info.VerticalLinesCount + info.InclinedLinesCount + info.CirclesCount + info.ArcsCount + info.SplinesCount
            info.RoleCandidate = ClassifyRole(info)
            info.RoleReason = BuildRoleReason(info)
            EvaluateSmallDetailView(info)
            info.IsDimensionable = info.UsableGeometryCount > 0 AndAlso info.WidthSheet > SheetTolerance AndAlso info.HeightSheet > SheetTolerance
            If Not info.IsDimensionable Then info.SkipReason = "Sin geometría útil o bbox degenerado."
            If info.RoleCandidate = CleanDimensionableViewRole.Isometric Then info.SkipReason = "Vista isométrica probable; usar all-no-iso para evitarla."
            Return info
        End Function

        Private Function BuildPlan(draftDoc As DraftDocument,
                                   sheet As Sheet,
                                   allViews As IList(Of DimensionableViewInfo),
                                   selectedIndexes As IList(Of Integer)) As CleanDimensioningPlan
            Dim plan As New CleanDimensioningPlan With {
                .DftPath = SafeDraftPath(draftDoc),
                .SheetName = SafeName(sheet, "Sheet"),
                .SmallSideMinimumRaw = Math.Max(RawTolerance, SmallSideMinimumRaw),
                .SmallSideMinimumMm = Math.Max(RawTolerance, SmallSideMinimumRaw) * 1000.0R
            }
            Log("[CLEAN_DIM][CALIBRATION] smallSideMinimumRaw=" & Fmt(plan.SmallSideMinimumRaw) &
                " smallSideMinimumMm=" & Fmt(plan.SmallSideMinimumMm) &
                " hybrid=" & EnableHybridEnrichment.ToString() &
                " extended=" & EnableExtendedElementCandidates.ToString())
            plan.SelectedIndexes.AddRange(selectedIndexes)

            For Each idx In selectedIndexes
                Dim viewInfo = allViews.FirstOrDefault(Function(v) v.ViewIndex = idx)
                If viewInfo Is Nothing Then Continue For
                Log("[CLEAN_DIM][STUDY_ENTER] view=" & viewInfo.ViewName)
                Dim st As New CleanViewGeometryStudy With {.View = viewInfo}
                Dim dv As DrawingView = CType(viewInfo.ViewObject, DrawingView)

                Dim lines As Object = Nothing
                Try : lines = dv.DVLines2d : Catch : lines = Nothing : End Try
                For li As Integer = 1 To SafeCount(lines)
                    Dim ln = ExtractLine(dv, li)
                    If ln.ErrorMessage = "" Then st.Lines.Add(ln) Else st.Warnings.Add("line idx=" & li.ToString(CultureInfo.InvariantCulture) & " " & ln.ErrorMessage)
                Next

                Dim circles As Object = Nothing
                Try : circles = dv.DVCircles2d : Catch : circles = Nothing : End Try
                For ci As Integer = 1 To SafeCount(circles)
                    Dim c = ExtractCircle(dv, ci)
                    If c.ErrorMessage = "" Then st.Circles.Add(c) Else st.Warnings.Add("circle idx=" & ci.ToString(CultureInfo.InvariantCulture) & " " & c.ErrorMessage)
                Next

                Dim arcs As Object = Nothing
                Try : arcs = dv.DVArcs2d : Catch : arcs = Nothing : End Try
                For ai As Integer = 1 To SafeCount(arcs)
                    Dim a = ExtractArc(dv, ai)
                    If a.ErrorMessage = "" Then st.Arcs.Add(a) Else st.Warnings.Add("arc idx=" & ai.ToString(CultureInfo.InvariantCulture) & " " & a.ErrorMessage)
                Next

                For Each spline In ExtractSplines(dv)
                    If spline Is Nothing Then Continue For
                    If spline.ErrorMessage = "" Then
                        st.Splines.Add(spline)
                    Else
                        st.Warnings.Add("spline idx=" & spline.Index.ToString(CultureInfo.InvariantCulture) & " " & spline.ErrorMessage)
                    End If
                Next

                DetectRoundedSlots(st)
                PickExteriorReferences(st)
                AnalyzeHolePattern(st)
                BuildCandidateDimensions(st)
                plan.ViewStudies.Add(st)
                Log("[CLEAN_DIM][STUDY_REFS] view=" & viewInfo.ViewName &
                    " left=" & RefName(st.References.LeftRef) &
                    " right=" & RefName(st.References.RightRef) &
                    " top=" & RefName(st.References.TopRef) &
                    " bottom=" & RefName(st.References.BottomRef))
                Log("[CLEAN_DIM][STUDY_HOLES] view=" & viewInfo.ViewName &
                    " holes=" & st.HolePattern.HoleCount.ToString(CultureInfo.InvariantCulture) &
                    " rows=" & st.HolePattern.RowCount.ToString(CultureInfo.InvariantCulture) &
                    " columns=" & st.HolePattern.ColumnCount.ToString(CultureInfo.InvariantCulture))
                Log("[CLEAN_DIM][STUDY_SLOTS] view=" & viewInfo.ViewName &
                    " slots=" & st.Slots.Count.ToString(CultureInfo.InvariantCulture))
                Log("[CLEAN_DIM][STUDY_SPLINES] view=" & viewInfo.ViewName &
                    " splines=" & st.Splines.Count.ToString(CultureInfo.InvariantCulture))
                For Each d In st.Candidates
                    Log("[CLEAN_DIM][STUDY_CANDIDATE_DIM] view=" & viewInfo.ViewName &
                        " name=" & d.Name &
                        " expected=" & Fmt(d.ExpectedValue) &
                        " method=" & d.PreferredMethod)
                Next
            Next

            AssignDimensionSidesByAvailableSpace(plan, allViews)
            ApplyExecutionPolicy(plan)
            ReassignLaneLevelsByNominalSize(plan)
            OrderCandidatesForExecution(plan)
            Return plan
        End Function

        Private Sub AssignDimensionSidesByAvailableSpace(plan As CleanDimensioningPlan,
                                                          allViews As IList(Of DimensionableViewInfo))
            If plan Is Nothing OrElse allViews Is Nothing Then Return
            For Each st In plan.ViewStudies
                If st Is Nothing OrElse st.View Is Nothing Then Continue For
                Dim gaps = ComputeAvailableViewGaps(st.View, allViews)
                Dim horizontalSide = ChooseBestSide(st.View.ViewName, "H", gaps.Item1, gaps.Item2, "TOP", "BOTTOM")
                Dim verticalSide = ChooseBestSide(st.View.ViewName, "V", gaps.Item3, gaps.Item4, "RIGHT", "LEFT")

                Log("[CLEAN_DIM][SPACE] view=" & st.View.ViewName &
                    " top=" & Fmt(gaps.Item1) &
                    " bottom=" & Fmt(gaps.Item2) &
                    " right=" & Fmt(gaps.Item3) &
                    " left=" & Fmt(gaps.Item4) &
                    " horizontalSide=" & horizontalSide &
                    " verticalSide=" & verticalSide)

                For Each d In st.Candidates
                    If d Is Nothing Then Continue For
                    Dim oldSide = d.Side
                    d.LaneLevel = PreferredLaneLevel(d.Kind)
                    If IsHorizontalDistanceKind(d.Kind) Then
                        If IsGeneralTotalCandidate(d) Then
                            d.Side = horizontalSide
                            d.PlacementReason = "spaceAware top=" & Fmt(gaps.Item1) & " bottom=" & Fmt(gaps.Item2)
                        Else
                            d.Side = ChooseHorizontalLocalSide(st.View, d, gaps.Item1, gaps.Item2)
                            d.PlacementReason = "localAware top=" & Fmt(gaps.Item1) & " bottom=" & Fmt(gaps.Item2)
                        End If
                    ElseIf IsVerticalDistanceKind(d.Kind) Then
                        If IsGeneralTotalCandidate(d) Then
                            d.Side = verticalSide
                            d.PlacementReason = "spaceAware right=" & Fmt(gaps.Item3) & " left=" & Fmt(gaps.Item4)
                        Else
                            d.Side = ChooseVerticalLocalSide(st.View, d, gaps.Item3, gaps.Item4)
                            d.PlacementReason = "localAware right=" & Fmt(gaps.Item3) & " left=" & Fmt(gaps.Item4)
                        End If
                    End If
                    If Not String.Equals(oldSide, d.Side, StringComparison.OrdinalIgnoreCase) Then
                        Log("[CLEAN_DIM][SPACE_SIDE_CHANGE] view=" & st.View.ViewName &
                            " name=" & d.Name &
                            " old=" & oldSide &
                            " new=" & d.Side &
                            " reason=" & d.PlacementReason)
                    End If
                Next
            Next
        End Sub

        Private Shared Function PreferredLaneLevel(kind As CleanDimensionCandidateKind) As Integer
            If kind = CleanDimensionCandidateKind.TotalHorizontal OrElse kind = CleanDimensionCandidateKind.TotalVertical Then Return 4
            If kind = CleanDimensionCandidateKind.HoleCenterX OrElse kind = CleanDimensionCandidateKind.HoleCenterY Then Return 3
            If kind = CleanDimensionCandidateKind.HoleDiameter OrElse kind = CleanDimensionCandidateKind.Radius Then Return 2
            If kind = CleanDimensionCandidateKind.FlatSideHorizontal OrElse kind = CleanDimensionCandidateKind.FlatSideVertical Then Return 1
            If kind = CleanDimensionCandidateKind.SlotWidth Then Return 1
            Return 1
        End Function

        Private Function ComputeAvailableViewGaps(v As DimensionableViewInfo,
                                                   allViews As IList(Of DimensionableViewInfo)) As Tuple(Of Double, Double, Double, Double)
            Dim topGap As Double? = Nothing
            Dim bottomGap As Double? = Nothing
            Dim rightGap As Double? = Nothing
            Dim leftGap As Double? = Nothing

            For Each other In allViews
                If other Is Nothing OrElse other.ViewIndex = v.ViewIndex Then Continue For
                If Overlaps1D(v.SheetMinX, v.SheetMaxX, other.SheetMinX, other.SheetMaxX) Then
                    If other.SheetMinY >= v.SheetMaxY Then
                        SetMinGap(topGap, other.SheetMinY - v.SheetMaxY)
                    ElseIf other.SheetMaxY <= v.SheetMinY Then
                        SetMinGap(bottomGap, v.SheetMinY - other.SheetMaxY)
                    End If
                End If
                If Overlaps1D(v.SheetMinY, v.SheetMaxY, other.SheetMinY, other.SheetMaxY) Then
                    If other.SheetMinX >= v.SheetMaxX Then
                        SetMinGap(rightGap, other.SheetMinX - v.SheetMaxX)
                    ElseIf other.SheetMaxX <= v.SheetMinX Then
                        SetMinGap(leftGap, v.SheetMinX - other.SheetMaxX)
                    End If
                End If
            Next

            Dim fallback = Math.Max(0.05R, Math.Max(v.WidthSheet, v.HeightSheet))
            Return Tuple.Create(If(topGap.HasValue, topGap.Value, fallback),
                                If(bottomGap.HasValue, bottomGap.Value, fallback),
                                If(rightGap.HasValue, rightGap.Value, fallback),
                                If(leftGap.HasValue, leftGap.Value, fallback))
        End Function

        Private Shared Sub SetMinGap(ByRef current As Double?, value As Double)
            If value < 0.0R Then value = 0.0R
            If Not current.HasValue OrElse value < current.Value Then current = value
        End Sub

        Private Shared Function Overlaps1D(aMin As Double, aMax As Double, bMin As Double, bMax As Double) As Boolean
            Return Math.Min(aMax, bMax) > Math.Max(aMin, bMin) + SheetTolerance
        End Function

        Private Function ChooseBestSide(viewName As String,
                                        axis As String,
                                        positiveGap As Double,
                                        negativeGap As Double,
                                        positiveSide As String,
                                        negativeSide As String) As String
            If positiveGap >= negativeGap Then Return positiveSide
            Return negativeSide
        End Function

        Private Shared Function ChooseHorizontalLocalSide(v As DimensionableViewInfo,
                                                          d As CleanPlannedDimension,
                                                          topGap As Double,
                                                          bottomGap As Double) As String
            Dim y = (d.SheetFromY + d.SheetToY) / 2.0R
            Dim topTravel = Math.Max(0.0R, v.SheetMaxY - y)
            Dim bottomTravel = Math.Max(0.0R, y - v.SheetMinY)
            Dim topScore = topGap - (topTravel * 4.0R)
            Dim bottomScore = bottomGap - (bottomTravel * 4.0R)
            Return If(topScore > bottomScore, "TOP", "BOTTOM")
        End Function

        Private Shared Function ChooseVerticalLocalSide(v As DimensionableViewInfo,
                                                        d As CleanPlannedDimension,
                                                        rightGap As Double,
                                                        leftGap As Double) As String
            Dim x = (d.SheetFromX + d.SheetToX) / 2.0R
            Dim rightTravel = Math.Max(0.0R, v.SheetMaxX - x)
            Dim leftTravel = Math.Max(0.0R, x - v.SheetMinX)
            Dim rightScore = rightGap - (rightTravel * 4.0R)
            Dim leftScore = leftGap - (leftTravel * 4.0R)
            Return If(rightScore > leftScore, "RIGHT", "LEFT")
        End Function

        Private Shared Function CanProjectBetweenExteriorLines(a As CleanLineStudy,
                                                               b As CleanLineStudy,
                                                               kind As CleanDimensionCandidateKind) As Boolean
            If a Is Nothing OrElse b Is Nothing Then Return False
            If kind = CleanDimensionCandidateKind.TotalHorizontal Then
                Return (Math.Min(a.RawMaxY, b.RawMaxY) - Math.Max(a.RawMinY, b.RawMinY)) > 0.001R
            End If
            If kind = CleanDimensionCandidateKind.TotalVertical Then
                Return (Math.Min(a.RawMaxX, b.RawMaxX) - Math.Max(a.RawMinX, b.RawMinX)) > 0.001R
            End If
            Return True
        End Function

        Private Sub ApplyExecutionPolicy(plan As CleanDimensioningPlan)
            If plan Is Nothing OrElse plan.ViewStudies.Count = 0 Then Return

            Dim primary = SelectPrimaryExecutionView(plan)
            For Each st In plan.ViewStudies
                If st Is Nothing OrElse st.View Is Nothing Then Continue For
                Dim isPrimary As Boolean = (primary IsNot Nothing AndAlso Object.ReferenceEquals(st, primary))
                If Not isPrimary Then
                    Dim before = st.Candidates.Count
                    st.Candidates.RemoveAll(Function(d) d IsNot Nothing AndAlso IsGeneralTotalCandidate(d))
                    If before <> st.Candidates.Count Then
                        st.Warnings.Add("Cotas generales bloqueadas en V1: vista auxiliar/flat para evitar duplicados. PrimaryView=" &
                                        If(primary Is Nothing OrElse primary.View Is Nothing, "", primary.View.ViewName))
                    End If
                End If

                If LooksLikeFlatOrIsoStudyOnly(st) Then
                    Dim before = st.Candidates.Count
                    st.Candidates.Clear()
                    If before > 0 Then st.Warnings.Add("Vista marcada como study-only en V1: no se ejecutan cotas en flat/isométrica/rotada.")
                End If
            Next
        End Sub

        Private Function SelectPrimaryExecutionView(plan As CleanDimensioningPlan) As CleanViewGeometryStudy
            Return plan.ViewStudies.
                Where(Function(st) st IsNot Nothing AndAlso st.View IsNot Nothing AndAlso Not LooksLikeFlatOrIsoStudyOnly(st)).
                OrderByDescending(Function(st) If(st.View.RoleCandidate = CleanDimensionableViewRole.MainOrPatternView, 1, 0)).
                ThenByDescending(Function(st) st.View.WidthSheet * st.View.HeightSheet).
                FirstOrDefault()
        End Function

        Private Shared Function IsGeneralTotalCandidate(d As CleanPlannedDimension) As Boolean
            If d Is Nothing Then Return False
            Return d.Kind = CleanDimensionCandidateKind.TotalHorizontal OrElse d.Kind = CleanDimensionCandidateKind.TotalVertical
        End Function

        Private Function LooksLikeFlatOrIsoStudyOnly(st As CleanViewGeometryStudy) As Boolean
            If st Is Nothing OrElse st.View Is Nothing Then Return True
            Dim v = st.View
            If v.RoleCandidate = CleanDimensionableViewRole.Isometric Then Return True
            If v.RoleCandidate = CleanDimensionableViewRole.FlatPatternView AndAlso Not EnableHybridEnrichment Then Return True
            If v.ScaleFactor > 0.0R AndAlso v.ScaleFactor <= 0.15R AndAlso v.WidthSheet < 0.08R AndAlso v.HeightSheet < 0.08R Then Return True
            Return False
        End Function

        Private Sub DetectRoundedSlots(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.Arcs.Count < 2 Then Return
            Dim slotIndex As Integer = 0
            Dim usedArcIndexes As New HashSet(Of Integer)()
            Dim rowCenters = GroupByCoordinate(st.Arcs.Select(Function(a) a.RawCenterY).ToList(), 0.001R)

            For Each rowY In rowCenters.OrderBy(Function(y) y)
                Dim rowArcs = st.Arcs.
                    Where(Function(a) Math.Abs(a.RawCenterY - rowY) <= 0.001R AndAlso a.RawRadius > RawTolerance).
                    OrderBy(Function(a) a.RawCenterX).
                    ToList()
                For i As Integer = 0 To rowArcs.Count - 2
                    Dim leftArc = rowArcs(i)
                    Dim rightArc = rowArcs(i + 1)
                    If usedArcIndexes.Contains(leftArc.Index) OrElse usedArcIndexes.Contains(rightArc.Index) Then Continue For
                    Dim radius = (leftArc.RawRadius + rightArc.RawRadius) / 2.0R
                    If Math.Abs(leftArc.RawRadius - rightArc.RawRadius) > Math.Max(0.0005R, radius * 0.15R) Then Continue For
                    Dim straight = Math.Abs(rightArc.RawCenterX - leftArc.RawCenterX)
                    If straight <= radius * 2.0R Then Continue For

                    Dim yTop = rowY + radius
                    Dim yBottom = rowY - radius
                    Dim topLine = FindSlotHorizontalLine(st.Lines, leftArc.RawCenterX, rightArc.RawCenterX, yTop)
                    Dim bottomLine = FindSlotHorizontalLine(st.Lines, leftArc.RawCenterX, rightArc.RawCenterX, yBottom)
                    If topLine Is Nothing OrElse bottomLine Is Nothing Then Continue For

                    slotIndex += 1
                    Dim slot As New CleanSlotStudy With {
                        .Index = slotIndex,
                        .RawCenterX = (leftArc.RawCenterX + rightArc.RawCenterX) / 2.0R,
                        .RawCenterY = rowY,
                        .SheetCenterX = (leftArc.SheetCenterX + rightArc.SheetCenterX) / 2.0R,
                        .SheetCenterY = (leftArc.SheetCenterY + rightArc.SheetCenterY) / 2.0R,
                        .RawStraightLength = straight,
                        .RawWidth = radius * 2.0R,
                        .RawLengthTotal = straight + radius * 2.0R,
                        .SheetWidth = ((leftArc.SheetRadius + rightArc.SheetRadius) / 2.0R) * 2.0R,
                        .SheetLengthTotal = Distance(leftArc.SheetCenterX, leftArc.SheetCenterY, rightArc.SheetCenterX, rightArc.SheetCenterY) + (((leftArc.SheetRadius + rightArc.SheetRadius) / 2.0R) * 2.0R),
                        .LeftArc = leftArc,
                        .RightArc = rightArc,
                        .TopLine = topLine,
                        .BottomLine = bottomLine,
                        .Confidence = "arc_pair_with_two_tangent_lines"
                    }
                    st.Slots.Add(slot)
                    usedArcIndexes.Add(leftArc.Index)
                    usedArcIndexes.Add(rightArc.Index)
                Next
            Next

            If st.Slots.Count > 0 Then
                Dim rows = GroupByCoordinate(st.Slots.Select(Function(s) s.RawCenterY).ToList(), 0.001R)
                Dim cols = GroupByCoordinate(st.Slots.Select(Function(s) s.RawCenterX).ToList(), 0.001R)
                For Each s In st.Slots
                    s.RowId = FindGroupIndex(rows, s.RawCenterY)
                    s.ColumnId = FindGroupIndex(cols, s.RawCenterX)
                Next
            End If
        End Sub

        Private Function FindSlotHorizontalLine(lines As IList(Of CleanLineStudy), x1 As Double, x2 As Double, y As Double) As CleanLineStudy
            If lines Is Nothing Then Return Nothing
            Dim lo = Math.Min(x1, x2)
            Dim hi = Math.Max(x1, x2)
            Return lines.
                Where(Function(l) l IsNot Nothing AndAlso
                                  String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso
                                  Math.Abs(l.RawStartY - y) <= 0.001R AndAlso
                                  Math.Abs(l.RawEndY - y) <= 0.001R AndAlso
                                  Math.Abs(Math.Min(l.RawStartX, l.RawEndX) - lo) <= 0.001R AndAlso
                                  Math.Abs(Math.Max(l.RawStartX, l.RawEndX) - hi) <= 0.001R).
                OrderByDescending(Function(l) l.LengthRaw).
                FirstOrDefault()
        End Function

        Private Sub PickExteriorReferences(st As CleanViewGeometryStudy)
            Dim verticals = st.Lines.Where(Function(l) l.Orientation = "vertical" AndAlso l.ReferenceAvailable).ToList()
            Dim horizontals = st.Lines.Where(Function(l) l.Orientation = "horizontal" AndAlso l.ReferenceAvailable).ToList()
            If verticals.Count > 0 Then
                st.References.LeftRef = SelectExtremeReferenceLine(verticals, True, True)
                st.References.RightRef = SelectExtremeReferenceLine(verticals, True, False)
                MarkExterior(st.References.LeftRef, "LeftRef")
                MarkExterior(st.References.RightRef, "RightRef")
            End If
            If horizontals.Count > 0 Then
                st.References.BottomRef = SelectExtremeReferenceLine(horizontals, False, True)
                st.References.TopRef = SelectExtremeReferenceLine(horizontals, False, False)
                MarkExterior(st.References.BottomRef, "BottomRef")
                MarkExterior(st.References.TopRef, "TopRef")
            End If
        End Sub

        Private Shared Function SelectExtremeReferenceLine(lines As IList(Of CleanLineStudy),
                                                           byX As Boolean,
                                                           minimum As Boolean) As CleanLineStudy
            If lines Is Nothing OrElse lines.Count = 0 Then Return Nothing
            Dim coords = lines.Select(Function(l) If(byX, (l.SheetStartX + l.SheetEndX) / 2.0R, (l.SheetStartY + l.SheetEndY) / 2.0R)).ToList()
            Dim extreme = If(minimum, coords.Min(), coords.Max())
            Return lines.
                Where(Function(l)
                          Dim c = If(byX, (l.SheetStartX + l.SheetEndX) / 2.0R, (l.SheetStartY + l.SheetEndY) / 2.0R)
                          Return Math.Abs(c - extreme) <= ExteriorReferenceGroupingTolerance
                      End Function).
                OrderByDescending(Function(l) l.LengthSheet).
                ThenBy(Function(l) l.Index).
                FirstOrDefault()
        End Function

        Private Sub AnalyzeHolePattern(st As CleanViewGeometryStudy)
            st.HolePattern.HoleCount = st.Circles.Count
            If st.Circles.Count = 0 Then
                If st.Slots.Count > 0 Then
                    Dim slotRows = GroupByCoordinate(st.Slots.Select(Function(s) s.RawCenterY).ToList(), 0.001R).Count
                    Dim slotCols = GroupByCoordinate(st.Slots.Select(Function(s) s.RawCenterX).ToList(), 0.001R).Count
                    st.HolePattern.RowCount = slotRows
                    st.HolePattern.ColumnCount = slotCols
                    st.HolePattern.DiameterGroupCount = GroupByCoordinate(st.Slots.Select(Function(s) s.RawWidth).ToList(), 0.001R).Count
                    st.HolePattern.Summary = "Sin círculos; detectadas " & st.Slots.Count.ToString(CultureInfo.InvariantCulture) &
                        " ranuras redondeadas en " & slotRows.ToString(CultureInfo.InvariantCulture) &
                        " filas x " & slotCols.ToString(CultureInfo.InvariantCulture) &
                        " columnas. La V1 las estudia pero no las acota todavía en ejecución para evitar cotas falsas con arcos."
                Else
                    st.HolePattern.Summary = "Sin círculos ni ranuras detectadas."
                End If
                Return
            End If

            Dim rows = GroupByCoordinate(st.Circles.Select(Function(c) c.RawCenterY).ToList(), 0.001R)
            Dim cols = GroupByCoordinate(st.Circles.Select(Function(c) c.RawCenterX).ToList(), 0.001R)
            For Each c In st.Circles
                c.RowId = FindGroupIndex(rows, c.RawCenterY)
                c.ColumnId = FindGroupIndex(cols, c.RawCenterX)
            Next
            st.HolePattern.RowCount = rows.Count
            st.HolePattern.ColumnCount = cols.Count
            st.HolePattern.DiameterGroupCount = GroupByCoordinate(st.Circles.Select(Function(c) c.DiameterRaw).ToList(), 0.001R).Count
            Dim minX = st.Circles.Min(Function(c) c.RawCenterX)
            Dim maxX = st.Circles.Max(Function(c) c.RawCenterX)
            Dim minY = st.Circles.Min(Function(c) c.RawCenterY)
            Dim maxY = st.Circles.Max(Function(c) c.RawCenterY)
            Dim axisX = (minX + maxX) / 2.0R
            Dim axisY = (minY + maxY) / 2.0R
            st.HolePattern.SymmetryX = st.Circles.All(Function(c) st.Circles.Any(Function(o) Math.Abs(o.RawCenterX - (2.0R * axisX - c.RawCenterX)) <= 0.001R AndAlso Math.Abs(o.RawCenterY - c.RawCenterY) <= 0.001R))
            st.HolePattern.SymmetryY = st.Circles.All(Function(c) st.Circles.Any(Function(o) Math.Abs(o.RawCenterY - (2.0R * axisY - c.RawCenterY)) <= 0.001R AndAlso Math.Abs(o.RawCenterX - c.RawCenterX) <= 0.001R))
            st.HolePattern.Summary = "Patrón provisional por centros raw; tolerancia 0.001."
        End Sub

        Private Sub BuildCandidateDimensions(st As CleanViewGeometryStudy)
            Dim v = st.View
            If st.References.LeftRef IsNot Nothing AndAlso st.References.RightRef IsNot Nothing AndAlso Not Object.ReferenceEquals(st.References.LeftRef, st.References.RightRef) Then
                If CanProjectBetweenExteriorLines(st.References.LeftRef, st.References.RightRef, CleanDimensionCandidateKind.TotalHorizontal) Then
                    st.Candidates.Add(MakeExteriorToExteriorCandidate(v, "TotalPatternH", CleanDimensionCandidateKind.TotalHorizontal, st.References.LeftRef, st.References.RightRef, "BOTTOM", 2))
                Else
                    st.Warnings.Add("TotalPatternH omitido: LeftRef/RightRef no solapan en Y; AddDistanceBetweenObjects tendería a crear cota diagonal.")
                End If
            Else
                Dim hTotalLine = PickBestTotalLengthLine(st, "horizontal")
                If hTotalLine IsNot Nothing Then
                    st.Candidates.Add(MakeLengthCandidate(v, "TotalPatternH", CleanDimensionCandidateKind.TotalHorizontal, hTotalLine, "BOTTOM", 2))
                End If
            End If
            If st.References.BottomRef IsNot Nothing AndAlso st.References.TopRef IsNot Nothing AndAlso Not Object.ReferenceEquals(st.References.BottomRef, st.References.TopRef) Then
                If CanProjectBetweenExteriorLines(st.References.BottomRef, st.References.TopRef, CleanDimensionCandidateKind.TotalVertical) Then
                    st.Candidates.Add(MakeExteriorToExteriorCandidate(v, "TotalPatternV", CleanDimensionCandidateKind.TotalVertical, st.References.BottomRef, st.References.TopRef, "LEFT", 2))
                Else
                    st.Warnings.Add("TotalPatternV omitido: BottomRef/TopRef no solapan en X; AddDistanceBetweenObjects tendería a crear cota diagonal.")
                End If
            Else
                Dim vTotalLine = PickBestTotalLengthLine(st, "vertical")
                If vTotalLine IsNot Nothing Then
                    st.Candidates.Add(MakeLengthCandidate(v, "TotalPatternV", CleanDimensionCandidateKind.TotalVertical, vTotalLine, "LEFT", 2))
                End If
            End If

            AddFlatSideCandidates(st)
            AddSmallSideCandidates(st)
            If EnableExtendedElementCandidates Then
                AddSlotCandidates(st)
                AddArcCandidates(st)
                AddInclinedLengthCandidates(st)
                AddSplineLengthCandidates(st)
            End If

            If Not ShouldCreateCirclePatternDimensions(st) Then Return

            Dim diameterRepresentatives = st.Circles.
                GroupBy(Function(c) Math.Round(c.DiameterRaw, 3)).
                Select(Function(g) g.OrderBy(Function(c) c.Index).First()).
                OrderBy(Function(c) c.Index).
                ToList()
            For Each c In diameterRepresentatives
                st.Candidates.Add(MakeDiameterCandidate(v, c))
            Next

            AddHoleChainCandidates(st)
        End Sub

        Private Sub AddHoleChainCandidates(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.View Is Nothing OrElse st.Circles.Count = 0 Then Return
            Dim v = st.View

            Dim columnRepresentatives = st.Circles.
                GroupBy(Function(c) c.ColumnId).
                Select(Function(g) g.OrderBy(Function(c) c.RowId).ThenBy(Function(c) c.Index).First()).
                OrderBy(Function(c) c.RawCenterX).
                ThenBy(Function(c) c.Index).
                ToList()
            If st.References.LeftRef IsNot Nothing AndAlso columnRepresentatives.Count > 0 Then
                st.Candidates.Add(MakeLineCircleCandidate(v, "HoleX_ExtToCol1", CleanDimensionCandidateKind.HoleCenterX, st.References.LeftRef, columnRepresentatives(0), "BOTTOM", 1))
            End If
            For i As Integer = 1 To columnRepresentatives.Count - 1
                st.Candidates.Add(MakeCircleCircleCandidate(v,
                                                            "HoleX_Col" & columnRepresentatives(i - 1).ColumnId.ToString(CultureInfo.InvariantCulture) & "_ToCol" & columnRepresentatives(i).ColumnId.ToString(CultureInfo.InvariantCulture),
                                                            CleanDimensionCandidateKind.HoleCenterX,
                                                            columnRepresentatives(i - 1),
                                                            columnRepresentatives(i),
                                                            "BOTTOM",
                                                            1))
            Next

            Dim rowRepresentatives = st.Circles.
                GroupBy(Function(c) c.RowId).
                Select(Function(g) g.OrderBy(Function(c) c.ColumnId).ThenBy(Function(c) c.Index).First()).
                OrderBy(Function(c) c.RawCenterY).
                ThenBy(Function(c) c.Index).
                ToList()
            If st.References.BottomRef IsNot Nothing AndAlso rowRepresentatives.Count > 0 Then
                st.Candidates.Add(MakeLineCircleCandidate(v, "HoleY_ExtToRow1", CleanDimensionCandidateKind.HoleCenterY, st.References.BottomRef, rowRepresentatives(0), "LEFT", 1))
            End If
            For i As Integer = 1 To rowRepresentatives.Count - 1
                st.Candidates.Add(MakeCircleCircleCandidate(v,
                                                            "HoleY_Row" & rowRepresentatives(i - 1).RowId.ToString(CultureInfo.InvariantCulture) & "_ToRow" & rowRepresentatives(i).RowId.ToString(CultureInfo.InvariantCulture),
                                                            CleanDimensionCandidateKind.HoleCenterY,
                                                            rowRepresentatives(i - 1),
                                                            rowRepresentatives(i),
                                                            "LEFT",
                                                            1))
            Next
        End Sub

        Private Sub AddFlatSideCandidates(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.View Is Nothing OrElse Not UsesFlatCandidateMap(st) Then Return

            Dim verticals = st.Lines.
                Where(Function(l) l IsNot Nothing AndAlso l.ReferenceAvailable AndAlso String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase)).
                ToList()
            Dim horizontals = st.Lines.
                Where(Function(l) l IsNot Nothing AndAlso l.ReferenceAvailable AndAlso String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase)).
                ToList()

            AddNearestInteriorSideCandidate(st, st.References.LeftRef, verticals, "RIGHT_OF_REF", "FlatSideLeft", CleanDimensionCandidateKind.FlatSideHorizontal, "BOTTOM")
            AddNearestInteriorSideCandidate(st, st.References.RightRef, verticals, "LEFT_OF_REF", "FlatSideRight", CleanDimensionCandidateKind.FlatSideHorizontal, "BOTTOM")
            AddNearestInteriorSideCandidate(st, st.References.BottomRef, horizontals, "ABOVE_REF", "FlatSideBottom", CleanDimensionCandidateKind.FlatSideVertical, "LEFT")
            AddNearestInteriorSideCandidate(st, st.References.TopRef, horizontals, "BELOW_REF", "FlatSideTop", CleanDimensionCandidateKind.FlatSideVertical, "LEFT")
        End Sub

        Private Sub AddSmallSideCandidates(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.View Is Nothing OrElse Not AllowsSmallSideDimensioning(st) Then Return

            Dim verticals = st.Lines.
                Where(Function(l) l IsNot Nothing AndAlso l.ReferenceAvailable AndAlso String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase)).
                ToList()
            Dim horizontals = st.Lines.
                Where(Function(l) l IsNot Nothing AndAlso l.ReferenceAvailable AndAlso String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase)).
                ToList()

            Dim prefix = If(UsesFlatCandidateMap(st), "FlatSideHybrid", "DetailSideHybrid")
            AddNearestInteriorSideCandidates(st, st.References.LeftRef, verticals, "RIGHT_OF_REF", prefix & "Left", CleanDimensionCandidateKind.FlatSideHorizontal, "BOTTOM", 3)
            AddNearestInteriorSideCandidates(st, st.References.RightRef, verticals, "LEFT_OF_REF", prefix & "Right", CleanDimensionCandidateKind.FlatSideHorizontal, "BOTTOM", 3)
            AddNearestInteriorSideCandidates(st, st.References.BottomRef, horizontals, "ABOVE_REF", prefix & "Bottom", CleanDimensionCandidateKind.FlatSideVertical, "LEFT", 3)
            AddNearestInteriorSideCandidates(st, st.References.TopRef, horizontals, "BELOW_REF", prefix & "Top", CleanDimensionCandidateKind.FlatSideVertical, "LEFT", 3)
        End Sub

        Private Function AllowsSmallSideDimensioning(st As CleanViewGeometryStudy) As Boolean
            If st Is Nothing OrElse st.View Is Nothing Then Return False
            If EnableHybridEnrichment Then Return True
            Return UsesFlatCandidateMap(st) OrElse st.View.IsSmallDetailView
        End Function

        Private Sub OrderCandidatesForExecution(plan As CleanDimensioningPlan)
            If plan Is Nothing OrElse plan.ViewStudies Is Nothing Then Return

            For Each st In plan.ViewStudies
                If st Is Nothing OrElse st.Candidates Is Nothing OrElse st.Candidates.Count <= 1 Then Continue For

                Dim ordered = st.Candidates.
                    Where(Function(d) d IsNot Nothing).
                    OrderBy(Function(d) SideOrder(d.Side)).
                    ThenBy(Function(d) Math.Max(1, d.LaneLevel)).
                    ThenBy(Function(d) Math.Abs(d.ExpectedValue)).
                    ThenBy(Function(d) CandidatePriority(d.Kind)).
                    ThenBy(Function(d) d.Name).
                    ToList()

                st.Candidates.Clear()
                st.Candidates.AddRange(ordered)

                Log("[CLEAN_DIM][CANDIDATE_ORDER] view=" & st.View.ViewName &
                    " ordered=" & String.Join(" | ", ordered.Select(Function(d) d.Name & ":" & d.Side & ":L" & d.LaneLevel.ToString(CultureInfo.InvariantCulture)).ToArray()))
            Next
        End Sub

        Private Sub ReassignLaneLevelsByNominalSize(plan As CleanDimensioningPlan)
            If plan Is Nothing OrElse plan.ViewStudies Is Nothing Then Return

            For Each st In plan.ViewStudies
                If st Is Nothing OrElse st.Candidates Is Nothing OrElse st.Candidates.Count = 0 Then Continue For

                Dim candidatesWithLane = st.Candidates.
                    Where(Function(d) d IsNot Nothing AndAlso RequiresTrackLane(d)).
                    GroupBy(Function(d) NormalizeSide(d.Side), StringComparer.OrdinalIgnoreCase)

                For Each sideGroup In candidatesWithLane
                    Dim lane As Integer = 1
                    For Each candidate In sideGroup.
                        OrderBy(Function(d) Math.Abs(d.ExpectedValue)).
                        ThenBy(Function(d) CandidatePriority(d.Kind)).
                        ThenBy(Function(d) d.Name)
                        candidate.LaneLevel = lane
                        lane += 1
                    Next
                Next
            Next
        End Sub

        Private Sub AddNearestInteriorSideCandidates(st As CleanViewGeometryStudy,
                                                     exterior As CleanLineStudy,
                                                     sameOrientationLines As List(Of CleanLineStudy),
                                                     direction As String,
                                                     name As String,
                                                     kind As CleanDimensionCandidateKind,
                                                     side As String,
                                                     maxCandidates As Integer)
            If st Is Nothing OrElse st.View Is Nothing OrElse exterior Is Nothing OrElse sameOrientationLines Is Nothing Then Return
            Dim exteriorMid = LineMid(exterior)
            Dim isHorizontalDistance As Boolean = IsHorizontalDistanceKind(kind)
            Dim maxSmallRaw As Double = If(isHorizontalDistance, st.View.WidthRaw, st.View.HeightRaw) * 0.35R
            Dim minSmallRaw As Double = Math.Max(RawTolerance, SmallSideMinimumRaw)

            Dim accepted = sameOrientationLines.
                Where(Function(candidate) candidate IsNot Nothing AndAlso
                                           Not Object.ReferenceEquals(candidate, exterior)).
                Select(Function(candidate)
                           Dim cm = LineMid(candidate)
                           Dim distRaw As Double = If(isHorizontalDistance, Math.Abs(cm.Item1 - exteriorMid.Item1), Math.Abs(cm.Item2 - exteriorMid.Item2))
                           Return New With {.Line = candidate, .Distance = distRaw, .Mid = cm}
                       End Function).
                Where(Function(item) item.Distance > minSmallRaw AndAlso
                                     item.Distance < maxSmallRaw AndAlso
                                     IsInteriorSideDirection(direction, exteriorMid, item.Mid) AndAlso
                                     LinesOverlapForSideDimension(exterior, item.Line, isHorizontalDistance)).
                OrderBy(Function(item) item.Distance).
                Take(Math.Max(1, maxCandidates)).
                ToList()

            Dim added As Integer = 0
            For Each item In accepted
                added += 1
                Dim candidateName = If(added = 1, name, name & "_" & added.ToString(CultureInfo.InvariantCulture))
                st.Candidates.Add(MakeProjectedLineLineCandidate(st.View, candidateName, kind, exterior, item.Line, side, 1,
                                                                 "Cota lateral híbrida calibrada; minRaw=" & Fmt(minSmallRaw) &
                                                                 " distanciaRaw=" & Fmt(item.Distance) & " eje H/V forzado."))
            Next
        End Sub

        Private Sub AddNearestInteriorSideCandidate(st As CleanViewGeometryStudy,
                                                    exterior As CleanLineStudy,
                                                    sameOrientationLines As List(Of CleanLineStudy),
                                                    direction As String,
                                                    name As String,
                                                    kind As CleanDimensionCandidateKind,
                                                    side As String)
            If st Is Nothing OrElse st.View Is Nothing OrElse exterior Is Nothing OrElse sameOrientationLines Is Nothing Then Return
            Dim exteriorMid = LineMid(exterior)
            Dim isHorizontalDistance As Boolean = IsHorizontalDistanceKind(kind)
            Dim maxSmallRaw As Double = If(isHorizontalDistance, st.View.WidthRaw, st.View.HeightRaw) * 0.35R
            Dim minSmallRaw As Double = 0.001R
            Dim best As CleanLineStudy = Nothing
            Dim bestDistance As Double = Double.MaxValue

            For Each candidate In sameOrientationLines
                If candidate Is Nothing OrElse Object.ReferenceEquals(candidate, exterior) Then Continue For
                Dim cm = LineMid(candidate)
                Dim distRaw As Double = If(isHorizontalDistance, Math.Abs(cm.Item1 - exteriorMid.Item1), Math.Abs(cm.Item2 - exteriorMid.Item2))
                If distRaw <= minSmallRaw OrElse distRaw >= maxSmallRaw Then Continue For
                If Not IsInteriorSideDirection(direction, exteriorMid, cm) Then Continue For
                If Not LinesOverlapForSideDimension(exterior, candidate, isHorizontalDistance) Then Continue For
                If distRaw < bestDistance Then
                    bestDistance = distRaw
                    best = candidate
                End If
            Next

            If best Is Nothing Then Return
            st.Candidates.Add(MakeProjectedLineLineCandidate(st.View, name, kind, exterior, best, side, 1,
                                                             "Cota corta de lateral en flat; línea exterior a línea interior/pliegue más próxima, con eje H/V forzado."))
        End Sub

        Private Sub AddArcCandidates(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.View Is Nothing OrElse st.Arcs.Count = 0 Then Return
            For Each arc In st.Arcs.
                Where(Function(a) a IsNot Nothing AndAlso a.ReferenceAvailable AndAlso a.RawRadius > SmallSideMinimumRaw).
                GroupBy(Function(a) Math.Round(a.RawRadius, 3)).
                Select(Function(g) g.OrderBy(Function(a) a.Index).First()).
                OrderBy(Function(a) a.RawRadius)
                st.Candidates.Add(MakeRadiusCandidate(st.View, arc, "ArcRadius_" & arc.Index.ToString(CultureInfo.InvariantCulture)))
            Next
        End Sub

        Private Sub AddSlotCandidates(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.View Is Nothing OrElse st.Slots.Count = 0 Then Return
            For Each slot In st.Slots.OrderBy(Function(s) s.Index)
                If slot.TopLine IsNot Nothing AndAlso slot.BottomLine IsNot Nothing Then
                    st.Candidates.Add(MakeProjectedLineLineCandidate(st.View,
                                                                    "SlotWidth_" & slot.Index.ToString(CultureInfo.InvariantCulture),
                                                                    CleanDimensionCandidateKind.SlotWidth,
                                                                    slot.BottomLine,
                                                                    slot.TopLine,
                                                                    "LEFT",
                                                                    1,
                                                                    "Ancho de ranura detectada por dos arcos tangentes y dos rectas horizontales."))
                End If
                If slot.TopLine IsNot Nothing Then
                    Dim lengthCandidate = MakeLengthCandidate(st.View,
                                                              "SlotLength_" & slot.Index.ToString(CultureInfo.InvariantCulture),
                                                              CleanDimensionCandidateKind.SlotLength,
                                                              slot.TopLine,
                                                              "BOTTOM",
                                                              1)
                    lengthCandidate.ExpectedValue = slot.RawStraightLength
                    lengthCandidate.Risk = "Longitud recta útil de ranura sobre generatriz horizontal detectada."
                    st.Candidates.Add(lengthCandidate)
                End If
                If slot.LeftArc IsNot Nothing Then
                    st.Candidates.Add(MakeRadiusCandidate(st.View, slot.LeftArc, "SlotRadius_" & slot.Index.ToString(CultureInfo.InvariantCulture)))
                End If
            Next
        End Sub

        Private Sub AddInclinedLengthCandidates(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.View Is Nothing Then Return
            Dim inclinedLines = st.Lines.
                Where(Function(l) l IsNot Nothing AndAlso l.ReferenceAvailable AndAlso
                                   String.Equals(l.Orientation, "inclined", StringComparison.OrdinalIgnoreCase) AndAlso
                                   l.LengthRaw > SmallSideMinimumRaw).
                OrderByDescending(Function(l) l.LengthRaw).
                Take(4).
                ToList()
            For Each line In inclinedLines
                Dim candidate = MakeLengthCandidate(st.View,
                                                    "InclinedLength_" & line.Index.ToString(CultureInfo.InvariantCulture),
                                                    CleanDimensionCandidateKind.InclinedLength,
                                                    line,
                                                    "AUTO",
                                                    1)
                candidate.Risk = "Longitud real sobre línea inclinada con AddLength."
                st.Candidates.Add(candidate)
            Next
        End Sub

        Private Sub AddSplineLengthCandidates(st As CleanViewGeometryStudy)
            If st Is Nothing OrElse st.View Is Nothing OrElse st.Splines.Count = 0 Then Return
            For Each spline In st.Splines.
                Where(Function(s) s IsNot Nothing AndAlso s.ReferenceAvailable AndAlso s.LengthRaw > SmallSideMinimumRaw).
                OrderByDescending(Function(s) s.LengthRaw).
                Take(3)
                st.Candidates.Add(MakeSplineLengthCandidate(st.View, spline))
            Next
        End Sub

        Private Function ShouldCreateCirclePatternDimensions(st As CleanViewGeometryStudy) As Boolean
            If st Is Nothing OrElse st.Circles.Count = 0 Then Return False
            If UsesFlatCandidateMap(st) Then Return True
            Dim columns = st.Circles.Select(Function(c) c.ColumnId).Distinct().Count()
            Dim rows = st.Circles.Select(Function(c) c.RowId).Distinct().Count()
            Dim minDiameterSheet = st.Circles.Min(Function(c) c.DiameterSheet)
            Dim dense As Boolean = columns > 6 OrElse st.Circles.Count > 12
            Dim visuallyTiny As Boolean = minDiameterSheet < 0.0015R
            Dim viewTooThin As Boolean = st.View IsNot Nothing AndAlso st.View.HeightSheet < 0.035R

            If dense OrElse visuallyTiny OrElse viewTooThin Then
                st.Warnings.Add("Patrón de taladros detectado pero no ejecutado en V1: circles=" &
                                st.Circles.Count.ToString(CultureInfo.InvariantCulture) &
                                " rows=" & rows.ToString(CultureInfo.InvariantCulture) &
                                " columns=" & columns.ToString(CultureInfo.InvariantCulture) &
                                " minDiameterSheet=" & Fmt(minDiameterSheet) &
                                " viewHeightSheet=" & If(st.View Is Nothing, "", Fmt(st.View.HeightSheet)) &
                                " reason=" & If(dense, "dense_pattern;", "") &
                                If(visuallyTiny, "diameter_too_small;", "") &
                                If(viewTooThin, "view_too_thin_for_chain_lanes;", "") &
                                " recommendation=study_only_until_coordinate_dimension_mode_AddCoordinateOriginEx_AddCoordinateEx")
                Return False
            End If

            Return True
        End Function

        Private Function IsFlatPatternExecutionView(st As CleanViewGeometryStudy) As Boolean
            If st Is Nothing OrElse st.View Is Nothing Then Return False
            Dim v = st.View
            If v.RoleCandidate = CleanDimensionableViewRole.FlatPatternView Then Return True
            Dim rot = NormalizeAngle(v.RotationAngle)
            Dim isQuarterTurn = Math.Abs(rot - (3.0R * Math.PI / 2.0R)) <= 0.02R
            Return isQuarterTurn AndAlso v.ScaleFactor > 0.0R AndAlso v.ScaleFactor <= 0.2R
        End Function

        Private Function UsesFlatCandidateMap(st As CleanViewGeometryStudy) As Boolean
            If st Is Nothing OrElse st.View Is Nothing Then Return False
            If IsFlatPatternExecutionView(st) Then Return True
            Return IsPrimaryOrthographicViewEligibleForFlatMap(st)
        End Function

        Private Function IsPrimaryOrthographicViewEligibleForFlatMap(st As CleanViewGeometryStudy) As Boolean
            If st Is Nothing OrElse st.View Is Nothing Then Return False

            Dim v = st.View
            If v.RoleCandidate <> CleanDimensionableViewRole.MainOrPatternView Then Return False
            If v.IsSmallDetailView Then Return False
            If v.WidthSheet <= SheetTolerance OrElse v.HeightSheet <= SheetTolerance Then Return False

            If st.References Is Nothing OrElse
               st.References.LeftRef Is Nothing OrElse
               st.References.RightRef Is Nothing OrElse
               st.References.BottomRef Is Nothing OrElse
               st.References.TopRef Is Nothing Then
                Return False
            End If

            Dim orthogonalCount = v.HorizontalLinesCount + v.VerticalLinesCount
            Dim totalLines = Math.Max(1, orthogonalCount + v.InclinedLinesCount)
            Dim inclinedRatio = CDbl(v.InclinedLinesCount) / CDbl(totalLines)
            If orthogonalCount < 4 Then Return False
            If inclinedRatio > 0.35R Then Return False

            Dim aspect = Math.Max(v.WidthSheet, v.HeightSheet) / Math.Max(SheetTolerance, Math.Min(v.WidthSheet, v.HeightSheet))
            If aspect < 1.2R Then Return False

            Return True
        End Function

        Private Function PickBestTotalLengthLine(st As CleanViewGeometryStudy, orientation As String) As CleanLineStudy
            If st Is Nothing OrElse st.View Is Nothing Then Return Nothing
            Dim candidates = st.Lines.
                Where(Function(l) l IsNot Nothing AndAlso l.ReferenceAvailable AndAlso String.Equals(l.Orientation, orientation, StringComparison.OrdinalIgnoreCase)).
                ToList()
            If candidates.Count = 0 Then Return Nothing
            Dim expected As Double = If(String.Equals(orientation, "horizontal", StringComparison.OrdinalIgnoreCase), st.View.WidthRaw, st.View.HeightRaw)
            If String.Equals(orientation, "horizontal", StringComparison.OrdinalIgnoreCase) Then
                Return candidates.
                    OrderBy(Function(l) Math.Abs(l.LengthRaw - expected)).
                    ThenBy(Function(l) (l.SheetStartY + l.SheetEndY) / 2.0R).
                    First()
            End If
            Return candidates.
                OrderBy(Function(l) Math.Abs(l.LengthRaw - expected)).
                ThenBy(Function(l) (l.SheetStartX + l.SheetEndX) / 2.0R).
                First()
        End Function

        Private Function MakeLengthCandidate(v As DimensionableViewInfo,
                                             name As String,
                                             kind As CleanDimensionCandidateKind,
                                             line As CleanLineStudy,
                                             side As String,
                                             lane As Integer) As CleanPlannedDimension
            Dim lm = LineMid(line)
            Dim d As New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = line.LengthRaw,
                .FromRole = If(String.IsNullOrWhiteSpace(line.ExteriorRole), "ExteriorLine", line.ExteriorRole),
                .ToRole = "LineLength",
                .RawFromX = line.RawStartX,
                .RawFromY = line.RawStartY,
                .RawToX = line.RawEndX,
                .RawToY = line.RawEndY,
                .SheetFromX = line.SheetStartX,
                .SheetFromY = line.SheetStartY,
                .SheetToX = line.SheetEndX,
                .SheetToY = line.SheetEndY,
                .PreferredMethod = "AddLength",
                .FallbackMethod = "AddDistanceBetweenObjects",
                .Side = side,
                .LaneLevel = lane,
                .Risk = "Total sobre borde real; se valida valor y carril exterior con Dimension.Range.",
                .SourceLine1 = line
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeLineLineCandidate(v As DimensionableViewInfo,
                                               name As String,
                                               kind As CleanDimensionCandidateKind,
                                               a As CleanLineStudy,
                                               b As CleanLineStudy,
                                               side As String,
                                               lane As Integer) As CleanPlannedDimension
            Dim ca = LineMid(a)
            Dim cb = LineMid(b)
            Dim d As New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = If(IsHorizontalDistanceKind(kind), Math.Abs(cb.Item1 - ca.Item1), Math.Abs(cb.Item2 - ca.Item2)),
                .FromRole = a.ExteriorRole,
                .ToRole = b.ExteriorRole,
                .RawFromX = ca.Item1,
                .RawFromY = ca.Item2,
                .RawToX = cb.Item1,
                .RawToY = cb.Item2,
                .SheetFromX = ca.Item3,
                .SheetFromY = ca.Item4,
                .SheetToX = cb.Item3,
                .SheetToY = cb.Item4,
                .PreferredMethod = "AddDistanceBetweenObjects",
                .FallbackMethod = "AddDistanceBetweenObjectsEX",
                .Side = side,
                .LaneLevel = lane,
                .Risk = "Validar Dimension.Value; proximity points al centro de cada línea exterior.",
                .SourceLine1 = a,
                .SourceLine2 = b
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeProjectedLineLineCandidate(v As DimensionableViewInfo,
                                                        name As String,
                                                        kind As CleanDimensionCandidateKind,
                                                        a As CleanLineStudy,
                                                        b As CleanLineStudy,
                                                        side As String,
                                                        lane As Integer,
                                                        risk As String) As CleanPlannedDimension
            Dim ca = LineMid(a)
            Dim cb = LineMid(b)
            Dim d As New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = If(IsHorizontalDistanceKind(kind), Math.Abs(cb.Item1 - ca.Item1), Math.Abs(cb.Item2 - ca.Item2)),
                .FromRole = If(String.IsNullOrWhiteSpace(a.ExteriorRole), "ExteriorLine" & a.Index.ToString(CultureInfo.InvariantCulture), a.ExteriorRole),
                .ToRole = "InteriorLine" & b.Index.ToString(CultureInfo.InvariantCulture),
                .RawFromX = ca.Item1,
                .RawFromY = ca.Item2,
                .RawToX = cb.Item1,
                .RawToY = cb.Item2,
                .SheetFromX = ca.Item3,
                .SheetFromY = ca.Item4,
                .SheetToX = cb.Item3,
                .SheetToY = cb.Item4,
                .PreferredMethod = "AddDistanceBetweenObjects",
                .FallbackMethod = "AddDistanceBetweenObjectsEX",
                .Side = side,
                .LaneLevel = lane,
                .Risk = risk,
                .SourceLine1 = a,
                .SourceLine2 = b
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeExteriorToExteriorCandidate(v As DimensionableViewInfo,
                                                         name As String,
                                                         kind As CleanDimensionCandidateKind,
                                                         a As CleanLineStudy,
                                                         b As CleanLineStudy,
                                                         side As String,
                                                         lane As Integer) As CleanPlannedDimension
            Dim pa = PickExteriorProximityPoint(a, kind, side)
            Dim pb = PickExteriorProximityPoint(b, kind, side)
            Dim d As New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = If(IsHorizontalDistanceKind(kind), Math.Abs(pb.Item1 - pa.Item1), Math.Abs(pb.Item2 - pa.Item2)),
                .FromRole = a.ExteriorRole,
                .ToRole = b.ExteriorRole,
                .RawFromX = pa.Item1,
                .RawFromY = pa.Item2,
                .RawToX = pb.Item1,
                .RawToY = pb.Item2,
                .SheetFromX = pa.Item3,
                .SheetFromY = pa.Item4,
                .SheetToX = pb.Item3,
                .SheetToY = pb.Item4,
                .PreferredMethod = "AddDistanceBetweenObjects",
                .FallbackMethod = "AddDistanceBetweenObjectsEX",
                .Side = side,
                .LaneLevel = lane,
                .Risk = "Total entre referencias exteriores; proximity points sobre las dos líneas extremas, no sobre un tramo parcial del contorno.",
                .SourceLine1 = a,
                .SourceLine2 = b
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeLineCircleCandidate(v As DimensionableViewInfo,
                                                 name As String,
                                                 kind As CleanDimensionCandidateKind,
                                                 ln As CleanLineStudy,
                                                 c As CleanCircleStudy,
                                                 side As String,
                                                 lane As Integer) As CleanPlannedDimension
            Dim lm = LineMid(ln)
            Dim d As New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = If(kind = CleanDimensionCandidateKind.HoleCenterX, Math.Abs(c.RawCenterX - lm.Item1), Math.Abs(c.RawCenterY - lm.Item2)),
                .FromRole = ln.ExteriorRole,
                .ToRole = "CircleCenter" & c.Index.ToString(CultureInfo.InvariantCulture),
                .RawFromX = lm.Item1,
                .RawFromY = lm.Item2,
                .RawToX = c.RawCenterX,
                .RawToY = c.RawCenterY,
                .SheetFromX = lm.Item3,
                .SheetFromY = lm.Item4,
                .SheetToX = c.SheetCenterX,
                .SheetToY = c.SheetCenterY,
                .PreferredMethod = "AddDistanceBetweenObjects",
                .FallbackMethod = "AddDistanceBetweenObjectsEX",
                .Side = side,
                .LaneLevel = lane,
                .Risk = "Centro de círculo con keypoint=True; validar contra valor raw esperado.",
                .SourceLine1 = ln,
                .SourceCircle1 = c
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeCircleCircleCandidate(v As DimensionableViewInfo,
                                                   name As String,
                                                   kind As CleanDimensionCandidateKind,
                                                   a As CleanCircleStudy,
                                                   b As CleanCircleStudy,
                                                   side As String,
                                                   lane As Integer) As CleanPlannedDimension
            Dim d As New CleanPlannedDimension With {
                .Name = name,
                .Kind = kind,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = If(IsHorizontalDistanceKind(kind), Math.Abs(b.RawCenterX - a.RawCenterX), Math.Abs(b.RawCenterY - a.RawCenterY)),
                .FromRole = "CircleCenter" & a.Index.ToString(CultureInfo.InvariantCulture),
                .ToRole = "CircleCenter" & b.Index.ToString(CultureInfo.InvariantCulture),
                .RawFromX = a.RawCenterX,
                .RawFromY = a.RawCenterY,
                .RawToX = b.RawCenterX,
                .RawToY = b.RawCenterY,
                .SheetFromX = a.SheetCenterX,
                .SheetFromY = a.SheetCenterY,
                .SheetToX = b.SheetCenterX,
                .SheetToY = b.SheetCenterY,
                .PreferredMethod = "AddDistanceBetweenObjects",
                .FallbackMethod = "AddDistanceBetweenObjectsEX",
                .Side = side,
                .LaneLevel = lane,
                .Risk = "Cadena de centros de agujero; keypoint=True en ambos círculos y eje H/V forzado.",
                .SourceCircle1 = a,
                .SourceCircle2 = b
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeDiameterCandidate(v As DimensionableViewInfo, c As CleanCircleStudy) As CleanPlannedDimension
            Dim d As New CleanPlannedDimension With {
                .Name = "Diameter_" & c.Index.ToString(CultureInfo.InvariantCulture),
                .Kind = CleanDimensionCandidateKind.HoleDiameter,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = c.DiameterRaw,
                .FromRole = "Circle" & c.Index.ToString(CultureInfo.InvariantCulture),
                .ToRole = "Diameter",
                .RawFromX = c.RawCenterX,
                .RawFromY = c.RawCenterY,
                .RawToX = c.RawCenterX,
                .RawToY = c.RawCenterY,
                .SheetFromX = c.SheetCenterX,
                .SheetFromY = c.SheetCenterY,
                .SheetToX = c.SheetCenterX,
                .SheetToY = c.SheetCenterY,
                .PreferredMethod = "AddRadialDiameter",
                .FallbackMethod = "AddCircularDiameter;AddRadius",
                .Side = "AUTO",
                .LaneLevel = 1,
                .Risk = "Diámetro con flecha/leader si AddRadialDiameter lo acepta; fallback a diámetro circular.",
                .SourceCircle1 = c
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeRadiusCandidate(v As DimensionableViewInfo,
                                             arc As CleanArcStudy,
                                             name As String) As CleanPlannedDimension
            Dim d As New CleanPlannedDimension With {
                .Name = name,
                .Kind = CleanDimensionCandidateKind.Radius,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = arc.RawRadius,
                .FromRole = "Arc" & arc.Index.ToString(CultureInfo.InvariantCulture),
                .ToRole = "Radius",
                .RawFromX = arc.RawCenterX,
                .RawFromY = arc.RawCenterY,
                .RawToX = arc.RawStartX,
                .RawToY = arc.RawStartY,
                .SheetFromX = arc.SheetCenterX,
                .SheetFromY = arc.SheetCenterY,
                .SheetToX = arc.SheetStartX,
                .SheetToY = arc.SheetStartY,
                .PreferredMethod = "AddRadius",
                .FallbackMethod = "AddRadialDiameter",
                .Side = "AUTO",
                .LaneLevel = 1,
                .Risk = "Radio de arco detectado por SDK con fallback a diámetro radial.",
                .SourceArc1 = arc
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Function MakeSplineLengthCandidate(v As DimensionableViewInfo, spline As CleanSplineStudy) As CleanPlannedDimension
            Dim d As New CleanPlannedDimension With {
                .Name = "SplineLength_" & spline.Index.ToString(CultureInfo.InvariantCulture),
                .Kind = CleanDimensionCandidateKind.SplineLength,
                .ViewIndex = v.ViewIndex,
                .ViewName = v.ViewName,
                .ExpectedValue = spline.LengthRaw,
                .FromRole = "Spline" & spline.Index.ToString(CultureInfo.InvariantCulture),
                .ToRole = "CurveLength",
                .RawFromX = spline.RawStartX,
                .RawFromY = spline.RawStartY,
                .RawToX = spline.RawEndX,
                .RawToY = spline.RawEndY,
                .SheetFromX = spline.SheetStartX,
                .SheetFromY = spline.SheetStartY,
                .SheetToX = spline.SheetEndX,
                .SheetToY = spline.SheetEndY,
                .PreferredMethod = "AddLength",
                .FallbackMethod = "",
                .Side = "AUTO",
                .LaneLevel = 1,
                .Risk = "Longitud de spline/curva mediante AddLength sobre referencia del SDK.",
                .SourceSpline1 = spline
            }
            StampBodyBox(d, v)
            Return d
        End Function

        Private Shared Sub StampBodyBox(d As CleanPlannedDimension, v As DimensionableViewInfo)
            If d Is Nothing OrElse v Is Nothing Then Return
            d.BodySheetMinX = v.SheetMinX
            d.BodySheetMinY = v.SheetMinY
            d.BodySheetMaxX = v.SheetMaxX
            d.BodySheetMaxY = v.SheetMaxY
        End Sub

        Private Function TryCreateCandidateDimension(sheet As Sheet,
                                                     candidate As CleanPlannedDimension,
                                                     ByRef acceptedDimension As Object) As Boolean
            Dim createdDim As Object = Nothing
            Try
                Select Case candidate.Kind
                    Case CleanDimensionCandidateKind.HoleDiameter
                        candidate.PreferredMethod = "AddCircularDiameter"
                        createdDim = TryCreateDiameter(sheet, candidate, "AddCircularDiameter")
                        If TryAcceptCreatedDimension(createdDim, candidate) Then
                            acceptedDimension = createdDim
                            Return True
                        End If
                        Log("[CLEAN_DIM][DIM_FALLBACK_TRY] view=" & candidate.ViewName & " name=" & candidate.Name & " method=AddRadialDiameter")
                        candidate.PreferredMethod = "AddRadialDiameter"
                        createdDim = TryCreateDiameter(sheet, candidate, "AddRadialDiameter")
                        If TryAcceptCreatedDimension(createdDim, candidate) Then
                            acceptedDimension = createdDim
                            Return True
                        End If
                        Return False
                    Case CleanDimensionCandidateKind.Radius
                        candidate.PreferredMethod = "AddRadius"
                        createdDim = TryCreateRadius(sheet, candidate, "AddRadius")
                        If TryAcceptCreatedDimension(createdDim, candidate) Then
                            acceptedDimension = createdDim
                            Return True
                        End If
                        Log("[CLEAN_DIM][DIM_FALLBACK_TRY] view=" & candidate.ViewName & " name=" & candidate.Name & " method=AddRadialDiameter")
                        candidate.PreferredMethod = "AddRadialDiameter"
                        createdDim = TryCreateRadius(sheet, candidate, "AddRadialDiameter")
                        If TryAcceptCreatedDimension(createdDim, candidate) Then
                            acceptedDimension = createdDim
                            Return True
                        End If
                        Return False
                    Case Else
                        If String.Equals(candidate.PreferredMethod, "AddLength", StringComparison.OrdinalIgnoreCase) Then
                            createdDim = TryCreateLength(sheet, candidate)
                            If TryAcceptCreatedDimension(createdDim, candidate) Then
                                acceptedDimension = createdDim
                                Return True
                            End If
                            Log("[CLEAN_DIM][DIM_FALLBACK_TRY] view=" & candidate.ViewName & " name=" & candidate.Name & " method=AddDistanceBetweenObjects")
                            createdDim = TryCreateDistance(sheet, candidate, useEx:=False)
                            If TryAcceptCreatedDimension(createdDim, candidate) Then
                                acceptedDimension = createdDim
                                Return True
                            End If
                            Log("[CLEAN_DIM][DIM_FALLBACK_TRY] view=" & candidate.ViewName & " name=" & candidate.Name & " method=AddDistanceBetweenObjectsEX")
                            createdDim = TryCreateDistance(sheet, candidate, useEx:=True)
                            If TryAcceptCreatedDimension(createdDim, candidate) Then
                                acceptedDimension = createdDim
                                Return True
                            End If
                            Return False
                        End If

                        createdDim = TryCreateDistance(sheet, candidate, useEx:=False)
                        If TryAcceptCreatedDimension(createdDim, candidate) Then
                            acceptedDimension = createdDim
                            Return True
                        End If
                        Log("[CLEAN_DIM][DIM_FALLBACK_TRY] view=" & candidate.ViewName & " name=" & candidate.Name & " method=AddDistanceBetweenObjectsEX")
                        createdDim = TryCreateDistance(sheet, candidate, useEx:=True)
                        If TryAcceptCreatedDimension(createdDim, candidate) Then
                            acceptedDimension = createdDim
                            Return True
                        End If
                        Return False
                End Select
            Catch ex As Exception
                candidate.FailureReason = OneLine(ex.Message)
                DeleteDimensionBestEffort(createdDim)
                Return False
            End Try
        End Function

        Private Function TryAcceptCreatedDimension(createdDim As Object, candidate As CleanPlannedDimension) As Boolean
            If createdDim Is Nothing Then
                candidate.FailureReason = "SDK no devolvió Dimension."
                Return False
            End If

            TryApplyProjectedMeasurementAxis(createdDim, candidate)

            If Not TryApplyLane(createdDim, candidate) Then
                candidate.FailureReason = "No se encontró TrackDistance con carril exterior limpio."
                DeleteDimensionBestEffort(createdDim)
                Return False
            End If
            Dim value As Double = 0.0R
            If Not TryReadDimensionValue(createdDim, value) Then
                candidate.FailureReason = "No se pudo leer Dimension.Value."
                DeleteDimensionBestEffort(createdDim)
                Return False
            End If
            candidate.CreatedValue = value
            If Not IsExpectedValue(value, candidate.ExpectedValue) Then
                candidate.FailureReason = "Value mismatch expected=" & Fmt(candidate.ExpectedValue) & " actual=" & Fmt(value)
                DeleteDimensionBestEffort(createdDim)
                Return False
            End If
            candidate.Created = True
            Return True
        End Function

        Private Sub TryApplyProjectedMeasurementAxis(d As Object, candidate As CleanPlannedDimension)
            If d Is Nothing OrElse candidate Is Nothing OrElse Not IsLinearProjectedKind(candidate.Kind) Then Return
            Try
                CallByName(d, "MeasurementAxisEx", CallType.Let, CInt(SolidEdgeConstants.DimAxisModeConstants.igDimAxisModeImplied))
                Log("[CLEAN_DIM][DIM_AXIS_OK] view=" & candidate.ViewName &
                    " name=" & candidate.Name &
                    " axis=" & If(IsHorizontalDistanceKind(candidate.Kind), "H", "V") &
                    " prop=MeasurementAxisEx mode=igDimAxisModeImplied")
            Catch ex As Exception
                Log("[CLEAN_DIM][DIM_AXIS_FAIL] view=" & candidate.ViewName &
                    " name=" & candidate.Name &
                    " prop=MeasurementAxisEx reason=" & OneLine(ex.Message))
            End Try
            Try
                CallByName(d, "MeasurementAxisDirection", CallType.Let, True)
                Log("[CLEAN_DIM][DIM_AXIS_OK] view=" & candidate.ViewName &
                    " name=" & candidate.Name &
                    " axis=" & If(IsHorizontalDistanceKind(candidate.Kind), "H", "V") &
                    " prop=MeasurementAxisDirection value=True")
            Catch ex As Exception
                Log("[CLEAN_DIM][DIM_AXIS_FAIL] view=" & candidate.ViewName &
                    " name=" & candidate.Name &
                    " prop=MeasurementAxisDirection reason=" & OneLine(ex.Message))
            End Try
        End Sub

        Private Function TryCreateLength(sheet As Sheet, candidate As CleanPlannedDimension) As Object
            If candidate Is Nothing Then Return Nothing
            Dim dims As Object = sheet.Dimensions
            Dim target As Object = Nothing
            If candidate.SourceLine1 IsNot Nothing Then
                target = PreferReference(candidate.SourceLine1)
            ElseIf candidate.SourceSpline1 IsNot Nothing Then
                target = PreferReference(candidate.SourceSpline1)
            End If
            If target Is Nothing Then Return Nothing
            Try
                Return CallByName(dims, "AddLength", CallType.Method, target)
            Catch ex As Exception
                candidate.FailureReason = "AddLength: " & OneLine(ex.Message)
                Return Nothing
            End Try
        End Function

        Private Function TryCreateDiameter(sheet As Sheet,
                                           candidate As CleanPlannedDimension,
                                           methodName As String) As Object
            Dim dims As Object = sheet.Dimensions
            Dim target = PreferReference(candidate.SourceCircle1)
            Try
                Return CallByName(dims, methodName, CallType.Method, target)
            Catch ex As Exception
                candidate.FailureReason = methodName & ": " & OneLine(ex.Message)
                Return Nothing
            End Try
        End Function

        Private Function TryCreateRadius(sheet As Sheet,
                                         candidate As CleanPlannedDimension,
                                         methodName As String) As Object
            Dim dims As Object = sheet.Dimensions
            Dim target As Object = Nothing
            If candidate.SourceArc1 IsNot Nothing Then
                target = PreferReference(candidate.SourceArc1)
            ElseIf candidate.SourceCircle1 IsNot Nothing Then
                target = PreferReference(candidate.SourceCircle1)
            End If
            If target Is Nothing Then Return Nothing
            Try
                Return CallByName(dims, methodName, CallType.Method, target)
            Catch ex As Exception
                candidate.FailureReason = methodName & ": " & OneLine(ex.Message)
                Return Nothing
            End Try
        End Function

        Private Function TryCreateDistance(sheet As Sheet, candidate As CleanPlannedDimension, useEx As Boolean) As Object
            Dim dims As Object = sheet.Dimensions
            Dim obj1 As Object = Nothing
            Dim obj2 As Object = Nothing
            Dim key1 As Boolean = False
            Dim key2 As Boolean = False
            If candidate.SourceLine1 IsNot Nothing Then obj1 = PreferReference(candidate.SourceLine1)
            If candidate.SourceLine2 IsNot Nothing Then obj2 = PreferReference(candidate.SourceLine2)
            If candidate.SourceCircle1 IsNot Nothing Then
                If obj1 Is Nothing Then
                    obj1 = PreferReference(candidate.SourceCircle1)
                    key1 = True
                Else
                    obj2 = PreferReference(candidate.SourceCircle1)
                    key2 = True
                End If
            End If
            If candidate.SourceCircle2 IsNot Nothing Then
                obj2 = PreferReference(candidate.SourceCircle2)
                key2 = True
            End If
            If candidate.SourceLine1 IsNot Nothing AndAlso candidate.SourceLine2 IsNot Nothing AndAlso candidate.SourceCircle1 Is Nothing AndAlso IsLinearProjectedKind(candidate.Kind) Then
                key1 = True
                key2 = True
            End If
            If obj1 Is Nothing OrElse obj2 Is Nothing Then Return Nothing

            Try
                Log("[CLEAN_DIM][DIM_CREATE_TRY] view=" & candidate.ViewName &
                    " name=" & candidate.Name &
                    " method=" & If(useEx, "AddDistanceBetweenObjectsEX", "AddDistanceBetweenObjects") &
                    " kp1=" & key1.ToString() &
                    " kp2=" & key2.ToString() &
                    " sheetFrom=(" & Fmt(candidate.SheetFromX) & ";" & Fmt(candidate.SheetFromY) & ")" &
                    " sheetTo=(" & Fmt(candidate.SheetToX) & ";" & Fmt(candidate.SheetToY) & ")" &
                    " expected=" & Fmt(candidate.ExpectedValue))
                If useEx Then
                    Return CallByName(dims, "AddDistanceBetweenObjectsEX", CallType.Method,
                                      obj1, candidate.SheetFromX, candidate.SheetFromY, 0.0R, key1, False,
                                      obj2, candidate.SheetToX, candidate.SheetToY, 0.0R, key2, False)
                End If
                Return CallByName(dims, "AddDistanceBetweenObjects", CallType.Method,
                                  obj1, candidate.SheetFromX, candidate.SheetFromY, 0.0R, key1,
                                  obj2, candidate.SheetToX, candidate.SheetToY, 0.0R, key2)
            Catch ex As Exception
                candidate.FailureReason = If(useEx, "AddDistanceBetweenObjectsEX: ", "AddDistanceBetweenObjects: ") & OneLine(ex.Message)
                Return Nothing
            End Try
        End Function

        Private Sub ApplyFinalDimensionColor(createdDimensions As IList(Of Object))
            If Not EnableFinalDimensionColor Then Return
            If createdDimensions Is Nothing OrElse createdDimensions.Count = 0 Then Return
            Dim colored As Integer = 0
            For Each dimObj In createdDimensions
                If TryApplyDimensionColor(dimObj) Then colored += 1
            Next
            Log("[CLEAN_DIM][FINAL_COLOR] created=" & createdDimensions.Count.ToString(CultureInfo.InvariantCulture) &
                " colored=" & colored.ToString(CultureInfo.InvariantCulture) &
                " color=" & CleanDimensionFinalColor.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Function TryApplyDimensionColor(dimObj As Object) As Boolean
            If dimObj Is Nothing Then Return False
            Dim ok As Boolean = False
            For Each propName In DimensionColorPropertyNames()
                Try
                    CallByName(dimObj, propName, CallType.Let, CleanDimensionFinalColor)
                    ok = True
                Catch
                End Try
            Next

            Dim styleObj As Object = Nothing
            Try : styleObj = CallByName(dimObj, "Style", CallType.Get) : Catch : styleObj = Nothing : End Try
            If styleObj IsNot Nothing Then
                For Each propName In DimensionColorPropertyNames()
                    Try
                        CallByName(styleObj, propName, CallType.Let, CleanDimensionFinalColor)
                        ok = True
                    Catch
                    End Try
                Next
            End If
            Try : CallByName(dimObj, "Update", CallType.Method) : Catch : End Try
            Return ok
        End Function

        Private Shared Function DimensionColorPropertyNames() As String()
            Return New String() {
                "DrivenColor",
                "ErrorColor",
                "Color",
                "LineColor",
                "TextColor",
                "ForeColor",
                "ObjectColor",
                "DimensionLineColor",
                "ExtensionLineColor",
                "ProjectionLineColor",
                "WitnessLineColor",
                "TerminatorColor",
                "LeaderLineColor",
                "FontColor"
            }
        End Function

        Private Function TryApplyLane(d As Object, candidate As CleanPlannedDimension) As Boolean
            If d Is Nothing OrElse candidate Is Nothing Then Return False
            If candidate.Kind = CleanDimensionCandidateKind.HoleDiameter Then
                candidate.AppliedTrackDistance = 0.0R
                Return True
            End If

            Dim sign As Double = LaneSign(candidate.Side)
            Dim requiredClearance As Double = ResolveRequiredBodyClearance(d, candidate)
            Dim distances = BuildTrackDistanceAttempts(candidate)
            Dim attempts As New List(Of Double)()
            For Each dist In distances
                attempts.Add(sign * dist)
            Next
            For Each dist In distances
                attempts.Add(-sign * dist)
            Next

            For Each track In attempts
                Try
                    CallByName(d, "TrackDistance", CallType.Let, track)
                Catch
                    Continue For
                End Try
                candidate.AppliedTrackDistance = track
                If TryReadAndStoreRange(d, candidate) AndAlso DimensionLaneOutsideBody(candidate, requiredClearance) Then
                    Log("[CLEAN_DIM][LANE_OK] view=" & candidate.ViewName &
                        " name=" & candidate.Name &
                        " side=" & candidate.Side &
                        " track=" & Fmt(track) &
                        " clearance=" & Fmt(requiredClearance) &
                        " range=(" & Fmt(candidate.RangeMinX) & ";" & Fmt(candidate.RangeMinY) & ")-(" & Fmt(candidate.RangeMaxX) & ";" & Fmt(candidate.RangeMaxY) & ")")
                    Return True
                End If
                Log("[CLEAN_DIM][LANE_REJECT] view=" & candidate.ViewName &
                    " name=" & candidate.Name &
                    " side=" & candidate.Side &
                    " track=" & Fmt(track) &
                    " clearance=" & Fmt(requiredClearance) &
                    " range=(" & Fmt(candidate.RangeMinX) & ";" & Fmt(candidate.RangeMinY) & ")-(" & Fmt(candidate.RangeMaxX) & ";" & Fmt(candidate.RangeMaxY) & ")")
            Next
            Return False
        End Function

        Private Shared Function BuildTrackDistanceAttempts(candidate As CleanPlannedDimension) As List(Of Double)
            Dim level As Integer = Math.Max(1, candidate.LaneLevel)
            Dim bodyWidth As Double = Math.Abs(candidate.BodySheetMaxX - candidate.BodySheetMinX)
            Dim bodyHeight As Double = Math.Abs(candidate.BodySheetMaxY - candidate.BodySheetMinY)
            Dim span As Double = If(IsHorizontalDistanceKind(candidate.Kind), bodyHeight, bodyWidth)
            Dim minimumClearance As Double = Math.Max(0.0015R, candidate.RequiredBodyClearance)
            Dim values As New List(Of Double) From {
                minimumClearance,
                0.008R * level,
                0.012R * level,
                0.018R * level,
                0.024R * level,
                0.032R * level,
                0.048R * level,
                0.064R * level,
                0.096R * level
            }
            If span > SheetTolerance AndAlso IsGeneralTotalCandidate(candidate) Then
                values.Add(span * 0.75R)
                values.Add(span + 0.008R * level)
                values.Add(span + 0.016R * level)
                values.Add(span * 1.5R)
            ElseIf Not IsGeneralTotalCandidate(candidate) Then
                values.RemoveAll(Function(v) v > 0.056R)
            End If
            Return values.
                Where(Function(v) v > SheetTolerance).
                Select(Function(v) Math.Round(v, 9)).
                Distinct().
                OrderBy(Function(v) v).
                ToList()
        End Function

        Private Shared Function LaneSign(side As String) As Double
            Select Case If(side, "").ToUpperInvariant()
                Case "BOTTOM", "LEFT"
                    Return -1.0R
                Case Else
                    Return 1.0R
            End Select
        End Function

        Private Shared Function TryReadAndStoreRange(d As Object, candidate As CleanPlannedDimension) As Boolean
            Try
                Dim x1 As Double = 0.0R
                Dim y1 As Double = 0.0R
                Dim x2 As Double = 0.0R
                Dim y2 As Double = 0.0R
                Dim dimObj As Dimension = TryCast(d, Dimension)
                If dimObj IsNot Nothing Then
                    dimObj.Range(x1, y1, x2, y2)
                Else
                    CallByName(d, "Range", CallType.Method, x1, y1, x2, y2)
                End If
                candidate.RangeMinX = Math.Min(x1, x2)
                candidate.RangeMaxX = Math.Max(x1, x2)
                candidate.RangeMinY = Math.Min(y1, y2)
                candidate.RangeMaxY = Math.Max(y1, y2)
                Return True
            Catch
                Return False
            End Try
        End Function

        Private Function ResolveRequiredBodyClearance(d As Object, candidate As CleanPlannedDimension) As Double
            Dim textHeight As Double = TryReadDimensionTextHeight(d)
            candidate.MeasuredTextHeight = textHeight
            candidate.RequiredBodyClearance = Math.Max(0.0015R, textHeight * 1.5R)
            Return candidate.RequiredBodyClearance
        End Function

        Private Shared Function TryReadDimensionTextHeight(d As Object) As Double
            Dim directHeight As Double = TryReadNumericProperty(d, "TextHeight")
            If directHeight > SheetTolerance Then Return directHeight

            Dim styleObj As Object = Nothing
            Try : styleObj = CallByName(d, "Style", CallType.Get) : Catch : styleObj = Nothing : End Try
            If styleObj IsNot Nothing Then
                For Each propName In New String() {"TextHeight", "FontSize", "CharacterHeight", "TextSize"}
                    Dim styleHeight As Double = TryReadNumericProperty(styleObj, propName)
                    If styleHeight > SheetTolerance Then Return styleHeight
                Next
            End If

            Return 0.0035R
        End Function

        Private Shared Function TryReadNumericProperty(obj As Object, propertyName As String) As Double
            If obj Is Nothing OrElse String.IsNullOrWhiteSpace(propertyName) Then Return 0.0R
            Try
                Return Convert.ToDouble(CallByName(obj, propertyName, CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return 0.0R
            End Try
        End Function

        Private Shared Function DimensionLaneOutsideBody(candidate As CleanPlannedDimension, requiredClearance As Double) As Boolean
            If candidate Is Nothing Then Return False
            Dim gap As Double = Math.Max(0.0015R, requiredClearance)
            Select Case If(candidate.Side, "").ToUpperInvariant()
                Case "LEFT"
                    Return candidate.RangeMaxX < candidate.BodySheetMinX - gap
                Case "RIGHT"
                    Return candidate.RangeMinX > candidate.BodySheetMaxX + gap
                Case "BOTTOM"
                    Return candidate.RangeMaxY < candidate.BodySheetMinY - gap
                Case "TOP"
                    Return candidate.RangeMinY > candidate.BodySheetMaxY + gap
                Case Else
                    Return True
            End Select
        End Function

        Private Function ExtractLine(dv As DrawingView, index As Integer) As CleanLineStudy
            Dim info As New CleanLineStudy With {.Index = index}
            Try
                Dim line As DVLine2d = CType(dv.DVLines2d.Item(index), DVLine2d)
                info.SourceObject = line
                info.ReferenceObject = ReadReference(line)
                info.ReferenceAvailable = info.ReferenceObject IsNot Nothing
                line.GetStartPoint(info.RawStartX, info.RawStartY)
                line.GetEndPoint(info.RawEndX, info.RawEndY)
                line.Range(info.RawMinX, info.RawMinY, info.RawMaxX, info.RawMaxY)
                ViewToSheet(dv, info.RawStartX, info.RawStartY, info.SheetStartX, info.SheetStartY)
                ViewToSheet(dv, info.RawEndX, info.RawEndY, info.SheetEndX, info.SheetEndY)
                info.SheetMinX = Math.Min(info.SheetStartX, info.SheetEndX)
                info.SheetMaxX = Math.Max(info.SheetStartX, info.SheetEndX)
                info.SheetMinY = Math.Min(info.SheetStartY, info.SheetEndY)
                info.SheetMaxY = Math.Max(info.SheetStartY, info.SheetEndY)
                info.LengthRaw = Distance(info.RawStartX, info.RawStartY, info.RawEndX, info.RawEndY)
                info.LengthSheet = Distance(info.SheetStartX, info.SheetStartY, info.SheetEndX, info.SheetEndY)
                info.Orientation = ClassifyLine(info.SheetStartX, info.SheetStartY, info.SheetEndX, info.SheetEndY, info.LengthSheet)
                If info.LengthRaw <= RawTolerance OrElse info.LengthSheet <= SheetTolerance Then info.ErrorMessage = "Línea degenerada."
            Catch ex As Exception
                info.ErrorMessage = OneLine(ex.Message)
            End Try
            Return info
        End Function

        Private Function ExtractCircle(dv As DrawingView, index As Integer) As CleanCircleStudy
            Dim info As New CleanCircleStudy With {.Index = index}
            Try
                Dim circle As DVCircle2d = CType(dv.DVCircles2d.Item(index), DVCircle2d)
                info.SourceObject = circle
                info.ReferenceObject = ReadReference(circle)
                info.ReferenceAvailable = info.ReferenceObject IsNot Nothing
                circle.GetCenterPoint(info.RawCenterX, info.RawCenterY)
                Dim xmin As Double = InitValue, ymin As Double = InitValue, xmax As Double = InitValue, ymax As Double = InitValue
                circle.Range(xmin, ymin, xmax, ymax)
                ViewToSheet(dv, info.RawCenterX, info.RawCenterY, info.SheetCenterX, info.SheetCenterY)
                Dim sx1 As Double = 0.0R, sy1 As Double = 0.0R, sx2 As Double = 0.0R, sy2 As Double = 0.0R
                ViewToSheet(dv, xmin, ymin, sx1, sy1)
                ViewToSheet(dv, xmax, ymax, sx2, sy2)
                info.RawRadius = ReadDoubleProperty(circle, "Radius", Math.Max(Math.Abs(xmax - xmin), Math.Abs(ymax - ymin)) / 2.0R)
                info.DiameterRaw = Math.Max(ReadDoubleProperty(circle, "Diameter", info.RawRadius * 2.0R), info.RawRadius * 2.0R)
                info.DiameterSheet = Math.Max(Math.Abs(sx2 - sx1), Math.Abs(sy2 - sy1))
                info.SheetRadius = info.DiameterSheet / 2.0R
                If info.DiameterRaw <= RawTolerance Then info.ErrorMessage = "Círculo degenerado."
            Catch ex As Exception
                info.ErrorMessage = OneLine(ex.Message)
            End Try
            Return info
        End Function

        Private Function ExtractArc(dv As DrawingView, index As Integer) As CleanArcStudy
            Dim info As New CleanArcStudy With {.Index = index}
            Try
                Dim arc As DVArc2d = CType(dv.DVArcs2d.Item(index), DVArc2d)
                info.SourceObject = arc
                info.ReferenceObject = ReadReference(arc)
                info.ReferenceAvailable = info.ReferenceObject IsNot Nothing
                Try : arc.GetCenterPoint(info.RawCenterX, info.RawCenterY) : Catch : End Try
                Try : arc.GetStartPoint(info.RawStartX, info.RawStartY) : Catch : End Try
                Try : arc.GetEndPoint(info.RawEndX, info.RawEndY) : Catch : End Try
                info.RawRadius = ReadDoubleProperty(arc, "Radius", Distance(info.RawCenterX, info.RawCenterY, info.RawStartX, info.RawStartY))
                ViewToSheet(dv, info.RawCenterX, info.RawCenterY, info.SheetCenterX, info.SheetCenterY)
                ViewToSheet(dv, info.RawStartX, info.RawStartY, info.SheetStartX, info.SheetStartY)
                ViewToSheet(dv, info.RawEndX, info.RawEndY, info.SheetEndX, info.SheetEndY)
                info.SheetRadius = Distance(info.SheetCenterX, info.SheetCenterY, info.SheetStartX, info.SheetStartY)
                If info.RawRadius <= RawTolerance Then info.ErrorMessage = "Arco degenerado o sin radio legible."
            Catch ex As Exception
                info.ErrorMessage = OneLine(ex.Message)
            End Try
            Return info
        End Function

        Private Function ExtractSplines(dv As DrawingView) As List(Of CleanSplineStudy)
            Dim result As New List(Of CleanSplineStudy)()
            If dv Is Nothing Then Return result

            Dim collections As Object() = {
                CallByNameSafe(dv, "DVSplines2d"),
                CallByNameSafe(dv, "DVCurves2d")
            }
            Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            For Each collection In collections
                Dim count As Integer = SafeCount(collection)
                For i As Integer = 1 To count
                    Dim item As Object = Nothing
                    Try : item = CallByName(collection, "Item", CallType.Method, i) : Catch : item = Nothing : End Try
                    If item Is Nothing Then Continue For
                    Dim info = ExtractSplineLike(dv, item, i)
                    If info Is Nothing Then Continue For
                    Dim key = Fmt(info.RawStartX) & "|" & Fmt(info.RawStartY) & "|" & Fmt(info.RawEndX) & "|" & Fmt(info.RawEndY) & "|" & Fmt(info.LengthRaw)
                    If seen.Add(key) Then result.Add(info)
                Next
            Next

            Return result
        End Function

        Private Function ExtractSplineLike(dv As DrawingView, curveObj As Object, index As Integer) As CleanSplineStudy
            Dim info As New CleanSplineStudy With {.Index = index}
            Try
                Dim typeName As String = ""
                Try : typeName = curveObj.GetType().Name : Catch : typeName = "" : End Try
                If typeName.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   typeName.IndexOf("Circle", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   typeName.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0 Then
                    info.ErrorMessage = "No spline-like curve."
                    Return info
                End If
                info.SourceObject = curveObj
                info.ReferenceObject = ReadReference(curveObj)
                info.ReferenceAvailable = info.ReferenceObject IsNot Nothing
                Try : CallByName(curveObj, "GetStartPoint", CallType.Method, info.RawStartX, info.RawStartY) : Catch : End Try
                Try : CallByName(curveObj, "GetEndPoint", CallType.Method, info.RawEndX, info.RawEndY) : Catch : End Try
                Try : CallByName(curveObj, "Range", CallType.Method, info.RawMinX, info.RawMinY, info.RawMaxX, info.RawMaxY) : Catch : End Try
                ViewToSheet(dv, info.RawStartX, info.RawStartY, info.SheetStartX, info.SheetStartY)
                ViewToSheet(dv, info.RawEndX, info.RawEndY, info.SheetEndX, info.SheetEndY)
                info.LengthRaw = ReadDoubleProperty(curveObj, "Length", Distance(info.RawStartX, info.RawStartY, info.RawEndX, info.RawEndY))
                info.LengthSheet = Distance(info.SheetStartX, info.SheetStartY, info.SheetEndX, info.SheetEndY)
                If info.LengthRaw <= RawTolerance Then info.ErrorMessage = "Spline/curva degenerada."
            Catch ex As Exception
                info.ErrorMessage = OneLine(ex.Message)
            End Try
            Return info
        End Function

        Private Shared Function PreferReference(line As CleanLineStudy) As Object
            If line Is Nothing Then Return Nothing
            If line.ReferenceObject IsNot Nothing Then Return line.ReferenceObject
            Return line.SourceObject
        End Function

        Private Shared Function PreferReference(circle As CleanCircleStudy) As Object
            If circle Is Nothing Then Return Nothing
            If circle.ReferenceObject IsNot Nothing Then Return circle.ReferenceObject
            Return circle.SourceObject
        End Function

        Private Shared Function PreferReference(arc As CleanArcStudy) As Object
            If arc Is Nothing Then Return Nothing
            If arc.ReferenceObject IsNot Nothing Then Return arc.ReferenceObject
            Return arc.SourceObject
        End Function

        Private Shared Function PreferReference(spline As CleanSplineStudy) As Object
            If spline Is Nothing Then Return Nothing
            If spline.ReferenceObject IsNot Nothing Then Return spline.ReferenceObject
            Return spline.SourceObject
        End Function

        Private Shared Function ReadReference(obj As Object) As Object
            Try
                Return CallByName(obj, "Reference", CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Shared Function CallByNameSafe(obj As Object, memberName As String) As Object
            Try
                Return CallByName(obj, memberName, CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Shared Function TryReadDimensionValue(d As Object, ByRef value As Double) As Boolean
            Try
                value = CDbl(CallByName(d, "Value", CallType.Get))
                Return True
            Catch
                value = 0.0R
                Return False
            End Try
        End Function

        Private Shared Sub DeleteDimensionBestEffort(d As Object)
            If d Is Nothing Then Return
            Try : CallByName(d, "Delete", CallType.Method) : Catch : End Try
        End Sub

        Private Shared Function IsExpectedValue(actual As Double, expected As Double) As Boolean
            If expected <= RawTolerance Then Return actual > RawTolerance
            Dim tol = Math.Max(ValueTolerance, Math.Abs(expected) * 0.005R)
            Return Math.Abs(Math.Abs(actual) - Math.Abs(expected)) <= tol
        End Function

        Private Shared Function GetActiveSheet(draftDoc As DraftDocument) As Sheet
            Try
                Return CType(draftDoc.ActiveSheet, Sheet)
            Catch
                Return Nothing
            End Try
        End Function

        Private Shared Sub ViewToSheet(dv As DrawingView, x As Double, y As Double, ByRef sx As Double, ByRef sy As Double)
            sx = InitValue : sy = InitValue
            dv.ViewToSheet(x, y, sx, sy)
        End Sub

        Private Shared Function SafeCount(collection As Object) As Integer
            If collection Is Nothing Then Return 0
            Try : Return CInt(collection.Count) : Catch : Return 0 : End Try
        End Function

        Private Shared Function SafeName(obj As Object, fallback As String) As String
            Try
                Dim s = CStr(obj.Name)
                If Not String.IsNullOrWhiteSpace(s) Then Return s
            Catch
            End Try
            Return fallback
        End Function

        Private Shared Function SafeDraftPath(draftDoc As DraftDocument) As String
            Try
                Dim s = CStr(draftDoc.FullName)
                If Not String.IsNullOrWhiteSpace(s) Then Return s
            Catch
            End Try
            Return ""
        End Function

        Private Shared Function NormalizeOutputFolder(draftDoc As DraftDocument, outputFolder As String) As String
            If Not String.IsNullOrWhiteSpace(outputFolder) Then Return outputFolder
            Dim p = SafeDraftPath(draftDoc)
            If Not String.IsNullOrWhiteSpace(p) Then
                Try : Return Path.GetDirectoryName(p) : Catch : End Try
            End If
            Return Environment.CurrentDirectory
        End Function

        Private Shared Function ReadDoubleProperty(obj As Object, propName As String, fallback As Double) As Double
            Try
                Return CDbl(CallByName(obj, propName, CallType.Get))
            Catch
                Return fallback
            End Try
        End Function

        Private Shared Function ReadRotation(dv As DrawingView) As Double
            Try
                Dim r As Double = 0.0R
                dv.GetRotationAngle(r)
                Return r
            Catch
                Return 0.0R
            End Try
        End Function

        Private Shared Function ClassifyLine(x1 As Double, y1 As Double, x2 As Double, y2 As Double, length As Double) As String
            If length <= SheetTolerance Then Return "degenerate"
            If Math.Abs(y2 - y1) <= SheetTolerance Then Return "horizontal"
            If Math.Abs(x2 - x1) <= SheetTolerance Then Return "vertical"
            Return "inclined"
        End Function

        Private Shared Function NormalizeAngle(angle As Double) As Double
            Dim twoPi = 2.0R * Math.PI
            Dim a = angle Mod twoPi
            If a < 0.0R Then a += twoPi
            Return a
        End Function

        Private Shared Function ClassifyRole(info As DimensionableViewInfo) As CleanDimensionableViewRole
            Dim totalLines = Math.Max(1, info.HorizontalLinesCount + info.VerticalLinesCount + info.InclinedLinesCount)
            Dim inclinedRatio = CDbl(info.InclinedLinesCount) / CDbl(totalLines)
            If inclinedRatio > 0.45R AndAlso info.CirclesCount = 0 Then Return CleanDimensionableViewRole.Isometric
            If info.WidthSheet > SheetTolerance AndAlso info.HeightSheet > SheetTolerance Then
                Dim aspect = Math.Max(info.WidthSheet, info.HeightSheet) / Math.Max(SheetTolerance, Math.Min(info.WidthSheet, info.HeightSheet))
                If aspect >= 6.0R Then
                    If info.WidthSheet >= info.HeightSheet Then Return CleanDimensionableViewRole.OrthographicBelow
                    Return CleanDimensionableViewRole.OrthographicRight
                End If
            End If
            Return CleanDimensionableViewRole.MainOrPatternView
        End Function

        Private Shared Function BuildRoleReason(info As DimensionableViewInfo) As String
            Dim totalLines = Math.Max(1, info.HorizontalLinesCount + info.VerticalLinesCount + info.InclinedLinesCount)
            Return "default=MainOrPatternView" &
                   " h=" & info.HorizontalLinesCount.ToString(CultureInfo.InvariantCulture) &
                   " v=" & info.VerticalLinesCount.ToString(CultureInfo.InvariantCulture) &
                   " inclinedRatio=" & (CDbl(info.InclinedLinesCount) / CDbl(totalLines)).ToString("0.###", CultureInfo.InvariantCulture) &
                   " circles=" & info.CirclesCount.ToString(CultureInfo.InvariantCulture) &
                   " splines=" & info.SplinesCount.ToString(CultureInfo.InvariantCulture) &
                   " sheetAspect=" & If(info.HeightSheet > SheetTolerance, (info.WidthSheet / info.HeightSheet).ToString("0.###", CultureInfo.InvariantCulture), "n/a")
        End Function

        Private Shared Sub EvaluateSmallDetailView(info As DimensionableViewInfo)
            If info Is Nothing Then Return
            Dim reasons As New List(Of String)()
            Dim minSheet As Double = Math.Min(Math.Abs(info.WidthSheet), Math.Abs(info.HeightSheet))
            Dim maxSheet As Double = Math.Max(Math.Abs(info.WidthSheet), Math.Abs(info.HeightSheet))
            Dim aspect As Double = If(minSheet > SheetTolerance, maxSheet / minSheet, Double.MaxValue)
            If info.ScaleFactor >= 0.35R Then reasons.Add("scale>=0.35")
            If info.WidthSheet <= 0.12R Then reasons.Add("widthSheet<=0.12")
            If info.HeightSheet <= 0.08R Then reasons.Add("heightSheet<=0.08")
            If info.UsableGeometryCount <= 10 Then reasons.Add("geom<=10")
            If minSheet <= 0.02R Then reasons.Add("minSheet<=0.02")
            If aspect >= 5.0R Then reasons.Add("aspect>=5")
            info.IsSmallDetailView = reasons.Count >= 2 OrElse (minSheet <= 0.02R AndAlso aspect >= 4.0R)
            info.SmallDetailReason = String.Join(";", reasons.ToArray())
        End Sub

        Private Shared Function NormalizeSide(side As String) As String
            Return If(side, String.Empty).Trim().ToUpperInvariant()
        End Function

        Private Shared Function RequiresTrackLane(candidate As CleanPlannedDimension) As Boolean
            If candidate Is Nothing Then Return False
            Return candidate.Kind <> CleanDimensionCandidateKind.HoleDiameter
        End Function

        Private Shared Function SideOrder(side As String) As Integer
            Select Case If(side, "").ToUpperInvariant()
                Case "TOP"
                    Return 0
                Case "RIGHT"
                    Return 1
                Case "BOTTOM"
                    Return 2
                Case "LEFT"
                    Return 3
                Case Else
                    Return 9
            End Select
        End Function

        Private Shared Function CandidatePriority(kind As CleanDimensionCandidateKind) As Integer
            Select Case kind
                Case CleanDimensionCandidateKind.FlatSideHorizontal,
                     CleanDimensionCandidateKind.FlatSideVertical,
                     CleanDimensionCandidateKind.SlotWidth
                    Return 0
                Case CleanDimensionCandidateKind.HoleDiameter,
                     CleanDimensionCandidateKind.Radius
                    Return 1
                Case CleanDimensionCandidateKind.HoleCenterX,
                     CleanDimensionCandidateKind.HoleCenterY
                    Return 2
                Case CleanDimensionCandidateKind.TotalHorizontal,
                     CleanDimensionCandidateKind.TotalVertical
                    Return 4
                Case Else
                    Return 3
            End Select
        End Function

        Private Shared Sub Expand(ByRef minValue As Double?, ByRef maxValue As Double?, a As Double, b As Double)
            Dim lo = Math.Min(a, b)
            Dim hi = Math.Max(a, b)
            If Not minValue.HasValue OrElse lo < minValue.Value Then minValue = lo
            If Not maxValue.HasValue OrElse hi > maxValue.Value Then maxValue = hi
        End Sub

        Private Shared Sub MarkExterior(line As CleanLineStudy, role As String)
            If line Is Nothing Then Return
            line.IsExteriorCandidate = True
            line.ExteriorRole = role
        End Sub

        Private Shared Function LineMid(line As CleanLineStudy) As Tuple(Of Double, Double, Double, Double)
            Return Tuple.Create((line.RawStartX + line.RawEndX) / 2.0R,
                                (line.RawStartY + line.RawEndY) / 2.0R,
                                (line.SheetStartX + line.SheetEndX) / 2.0R,
                                (line.SheetStartY + line.SheetEndY) / 2.0R)
        End Function

        Private Shared Function IsHorizontalDistanceKind(kind As CleanDimensionCandidateKind) As Boolean
            Return kind = CleanDimensionCandidateKind.TotalHorizontal OrElse
                   kind = CleanDimensionCandidateKind.HoleCenterX OrElse
                   kind = CleanDimensionCandidateKind.FlatSideHorizontal
        End Function

        Private Shared Function IsVerticalDistanceKind(kind As CleanDimensionCandidateKind) As Boolean
            Return kind = CleanDimensionCandidateKind.TotalVertical OrElse
                   kind = CleanDimensionCandidateKind.HoleCenterY OrElse
                   kind = CleanDimensionCandidateKind.FlatSideVertical OrElse
                   kind = CleanDimensionCandidateKind.SlotWidth
        End Function

        Private Shared Function IsLinearProjectedKind(kind As CleanDimensionCandidateKind) As Boolean
            Return IsHorizontalDistanceKind(kind) OrElse IsVerticalDistanceKind(kind)
        End Function

        Private Shared Function IsInteriorSideDirection(direction As String,
                                                        exteriorMid As Tuple(Of Double, Double, Double, Double),
                                                        candidateMid As Tuple(Of Double, Double, Double, Double)) As Boolean
            Select Case If(direction, "").ToUpperInvariant()
                Case "RIGHT_OF_REF"
                    Return candidateMid.Item1 > exteriorMid.Item1
                Case "LEFT_OF_REF"
                    Return candidateMid.Item1 < exteriorMid.Item1
                Case "ABOVE_REF"
                    Return candidateMid.Item2 > exteriorMid.Item2
                Case "BELOW_REF"
                    Return candidateMid.Item2 < exteriorMid.Item2
                Case Else
                    Return False
            End Select
        End Function

        Private Shared Function LinesOverlapForSideDimension(a As CleanLineStudy,
                                                             b As CleanLineStudy,
                                                             horizontalDistance As Boolean) As Boolean
            If a Is Nothing OrElse b Is Nothing Then Return False
            If horizontalDistance Then
                Dim overlap = Math.Min(a.RawMaxY, b.RawMaxY) - Math.Max(a.RawMinY, b.RawMinY)
                Dim span = Math.Min(Math.Abs(a.RawMaxY - a.RawMinY), Math.Abs(b.RawMaxY - b.RawMinY))
                Return overlap >= Math.Max(0.001R, span * 0.25R)
            Else
                Dim overlap = Math.Min(a.RawMaxX, b.RawMaxX) - Math.Max(a.RawMinX, b.RawMinX)
                Dim span = Math.Min(Math.Abs(a.RawMaxX - a.RawMinX), Math.Abs(b.RawMaxX - b.RawMinX))
                Return overlap >= Math.Max(0.001R, span * 0.25R)
            End If
        End Function

        Private Shared Function PickExteriorProximityPoint(line As CleanLineStudy,
                                                           kind As CleanDimensionCandidateKind,
                                                           side As String) As Tuple(Of Double, Double, Double, Double)
            If line Is Nothing Then Return Tuple.Create(0.0R, 0.0R, 0.0R, 0.0R)
            Dim useStart As Boolean = True
            If kind = CleanDimensionCandidateKind.TotalHorizontal Then
                If String.Equals(side, "TOP", StringComparison.OrdinalIgnoreCase) Then
                    useStart = line.SheetStartY >= line.SheetEndY
                Else
                    useStart = line.SheetStartY <= line.SheetEndY
                End If
            ElseIf kind = CleanDimensionCandidateKind.TotalVertical Then
                If String.Equals(side, "RIGHT", StringComparison.OrdinalIgnoreCase) Then
                    useStart = line.SheetStartX >= line.SheetEndX
                Else
                    useStart = line.SheetStartX <= line.SheetEndX
                End If
            Else
                Return LineMid(line)
            End If

            If useStart Then
                Return Tuple.Create(line.RawStartX, line.RawStartY, line.SheetStartX, line.SheetStartY)
            End If
            Return Tuple.Create(line.RawEndX, line.RawEndY, line.SheetEndX, line.SheetEndY)
        End Function

        Private Shared Function GroupByCoordinate(values As List(Of Double), tolerance As Double) As List(Of Double)
            Dim groups As New List(Of Double)()
            For Each value In values.OrderBy(Function(x) x)
                If Not groups.Any(Function(g) Math.Abs(g - value) <= tolerance) Then groups.Add(value)
            Next
            Return groups
        End Function

        Private Shared Function FindGroupIndex(groups As List(Of Double), value As Double) As Integer
            For i As Integer = 0 To groups.Count - 1
                If Math.Abs(groups(i) - value) <= 0.001R Then Return i + 1
            Next
            Return 0
        End Function

        Private Shared Function Distance(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As Double
            Dim dx = x2 - x1
            Dim dy = y2 - y1
            Return Math.Sqrt(dx * dx + dy * dy)
        End Function

        Private Shared Function RefName(line As CleanLineStudy) As String
            If line Is Nothing Then Return "missing"
            Return line.Index.ToString(CultureInfo.InvariantCulture)
        End Function

        Private Sub Log(line As String)
            Try
                If _log IsNot Nothing Then _log(line)
            Catch
            End Try
        End Sub

        Private Shared Function Fmt(value As Double) As String
            Return value.ToString("0.############", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function OneLine(value As String) As String
            Return If(value, "").Replace(vbCr, " ").Replace(vbLf, " ")
        End Function
    End Class

End Namespace
