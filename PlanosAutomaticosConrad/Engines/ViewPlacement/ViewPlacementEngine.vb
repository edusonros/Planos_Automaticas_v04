Imports System.Globalization
Imports System.IO
Imports System.Linq

Public Class ViewPlacementEngine
    Private Const OrientationTop As Integer = 1
    Private Const OrientationRight As Integer = 2
    Private Const OrientationLeft As Integer = 3
    Private Const OrientationFront As Integer = 4
    Private Const OrientationBottom As Integer = 5
    Private Const OrientationBack As Integer = 6
    Private Const IgTopFrontRightView As Integer = 9
    Private Const DesignedViewType As Integer = 0
    Private Const BaseScale As Double = 1.0
    Private Const BaseX As Double = 0.2
    Private Const BaseY As Double = 0.15
    Private Const FoldDown As Integer = 2
    Private Const FoldRight As Integer = 3
    Private Const FoldProjectionMarginMin As Double = 0.02
    Private Const FoldProjectionMarginMax As Double = 0.028
    Private Const FoldProjectionMarginRatio As Double = 0.12
    Private Const ReferenceSheetWidth As Double = 0.42
    Private Const ReferenceSheetHeight As Double = 0.297
    Private Const IsoRefMinX As Double = 0.3163
    Private Const IsoRefMinY As Double = 0.04
    Private Const IsoRefMaxX As Double = 0.4098
    Private Const IsoRefMaxY As Double = 0.1013
    Private Const IsoPaddingFactor As Double = 0.9

    Private ReadOnly _logger As AppLogger

    Public Sub New()
        Me.New(Nothing)
    End Sub

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    ' TODO: Completar la colocacion definitiva de vistas proyectadas, isometrica y flat pattern.
    Public Function GenerateDraftViewsOnly(options As ViewPlacementOptions) As ViewPlacementResult
        Dim result As New ViewPlacementResult()
        result.Success = False
        AddMessage(result, "[VIEW_ENGINE][ENTER]")

        If options Is Nothing Then
            AddError(result, "Las opciones del motor de vistas no pueden ser Nothing.")
            AddError(result, "[VIEW_ENGINE][VALIDATE][FAIL]")
            AddMessage(result, "[VIEW_ENGINE][SUMMARY]")
            Return result
        End If

        result.ModelPath = options.ModelPath
        result.UsedTemplatePath = options.MainTemplateDftPath
        result.UsedCleanTemplatePath = options.CleanTemplateDftPath
        result.RequestedScaleStepOffset = options.MainViewsScaleStepOffset
        result.RequestedCenterSpacingStepOffset = options.CenterSpacingStepOffset

        ValidateOptions(options, result)
        If result.Errors.Count > 0 Then
            AddError(result, "[VIEW_ENGINE][VALIDATE][FAIL]")
            AddMessage(result, "[VIEW_ENGINE][SUMMARY]")
            Return result
        End If

        AddMessage(result, "[VIEW_ENGINE][VALIDATE][OK]")

        Dim session As New SolidEdgeSession(_logger)
        Dim draft As Object = Nothing
        Dim saved As Boolean = False

        Try
            PrepareOutputFolder(options.OutputFolder, result)

            Dim outputDftPath As String = OutputPathService.BuildDraftOutputPath(options.ModelPath, options.OutputFolder)
            If String.IsNullOrWhiteSpace(outputDftPath) Then
                Throw New InvalidOperationException("No se pudo calcular la ruta de salida del DFT.")
            End If

            If Not options.AllowOverwrite AndAlso File.Exists(outputDftPath) Then
                Throw New IOException("La ruta de salida ya existe y AllowOverwrite=False: " & outputDftPath)
            End If

            result.OutputDftPath = outputDftPath
            AddMessage(result, "[OUT][PATH][SAFE] " & outputDftPath)

            If Not session.Connect(options.OpenSolidEdgeVisible) Then
                AddError(result, "No se pudo conectar con Solid Edge.")
                Return result
            End If

            Dim winner As BaseViewCandidate = SelectBaseViewCandidate(session.ApplicationObject, options, result)
            If winner Is Nothing Then
                Throw New InvalidOperationException("No se pudo seleccionar una vista base valida.")
            End If

            result.SelectedBaseOrientation = winner.OrientationName
            result.SelectedScale = BaseScale
            result.BaseVisibleArea = winner.Area
            result.BaseSelectionReason = winner.SelectionReason

            Dim layoutEngine As New LayoutEngine(_logger)
            Dim templateEvaluations As List(Of TemplateLayoutEvaluation) = EvaluateTemplates(session.ApplicationObject, layoutEngine, options, winner, result)
            If templateEvaluations.Count = 0 Then
                Throw New InvalidOperationException("No se pudo evaluar ningun formato de hoja.")
            End If

            Dim successfulProfile As SheetLayoutProfile = Nothing
            draft = TryBuildFinalDraft(session.ApplicationObject, templateEvaluations, options, winner, result, successfulProfile)
            If draft Is Nothing OrElse successfulProfile Is Nothing Then
                Throw New InvalidOperationException("No existe ningun formato valido con las vistas dentro del area libre y del borde.")
            End If

            result.UsedTemplatePath = successfulProfile.TemplatePath
            result.SelectedTemplateFormat = successfulProfile.FormatName

            If options.CreateFlatPatternView Then
                Dim flatService As New FlatPatternViewService(_logger)
                Try
                    Dim activeSheet As Object = CallByName(draft, "ActiveSheet", CallType.Get)
                    flatService.TryInsertFlatViewForPsm(session.ApplicationObject, draft, activeSheet, options, result, successfulProfile)
                Catch ex As Exception
                    result.FlatPatternInserted = False
                    result.FlatPatternMessage = "Existe desarrollo, pero la vista flat no pudo insertarse de forma segura. Se continúa sin flat. " & ex.Message
                    AddWarning(result, "[FLAT][VALIDATE][WARN] " & ex.Message)
                    If Not options.ContinueWithoutFlatPattern Then
                        Throw
                    End If
                End Try
            ElseIf String.Equals(Path.GetExtension(options.ModelPath), ".par", StringComparison.OrdinalIgnoreCase) Then
                result.FlatPatternRequested = False
                result.FlatPatternInserted = False
                result.FlatPatternMissing = False
                result.FlatPatternMessage = "No aplica: modelo no PSM"
            End If

            AddMessage(result, "[DFT][SAVE][TRY] " & outputDftPath)
            CallByName(draft, "SaveAs", CallType.Method, outputDftPath)
            AddMessage(result, "[DFT][SAVE][OK] " & outputDftPath)
            saved = True
            result.Success = HasRequiredPlacedViews(result)

            If result.Success AndAlso options.KeepDraftOpen AndAlso options.OpenSolidEdgeVisible AndAlso draft IsNot Nothing Then
                Try
                    CallByName(session.ApplicationObject, "Visible", CallType.Let, True)
                Catch
                End Try
                ActivateDocument(draft)
                AddMessage(result, "[DFT][OPEN][OK] Documento activo en Solid Edge: " & outputDftPath)
            End If
        Catch ex As Exception
            result.Success = False
            AddError(result, ex.Message)

            If draft Is Nothing Then
                AddError(result, "[DFT][CREATE_FROM_TEMPLATE][FAIL] " & ex.Message)
            Else
                AddError(result, "[DFT][SAVE][FAIL] " & ex.Message)
            End If

            If Not String.IsNullOrWhiteSpace(result.OutputDftPath) AndAlso File.Exists(result.OutputDftPath) AndAlso Not saved Then
                Try
                    File.Delete(result.OutputDftPath)
                Catch deleteEx As Exception
                    AddWarning(result, "No se pudo eliminar el DFT incompleto: " & deleteEx.Message)
                End Try
            End If
        Finally
            If draft IsNot Nothing AndAlso (Not options.KeepDraftOpen OrElse Not result.Success) Then
                Try
                    AddMessage(result, "[DFT][CLOSE][TRY]")
                    CallByName(draft, "Close", CallType.Method, False)
                    AddMessage(result, "[DFT][CLOSE][OK]")
                Catch exClose As Exception
                    AddWarning(result, "[DFT][CLOSE][WARN] " & exClose.Message)
                End Try
            End If

            If options.OpenSolidEdgeVisible AndAlso session.ApplicationObject IsNot Nothing Then
                SolidEdgeUiPolicy.TryEnsureSolidEdgeVisible(session.ApplicationObject)
            End If
            session.Disconnect()
            AddMessage(result, "[VIEW_ENGINE][SUMMARY]")
            SyncLogger(result)
        End Try

        Return result
    End Function

    Private Sub ValidateOptions(options As ViewPlacementOptions, result As ViewPlacementResult)
        If String.IsNullOrWhiteSpace(options.ModelPath) Then
            AddError(result, "ModelPath es obligatorio.")
        ElseIf Not File.Exists(options.ModelPath) Then
            AddError(result, "ModelPath no existe: " & options.ModelPath)
        End If

        If String.IsNullOrWhiteSpace(options.MainTemplateDftPath) Then
            AddError(result, "MainTemplateDftPath es obligatorio.")
        ElseIf Not File.Exists(options.MainTemplateDftPath) Then
            AddError(result, "MainTemplateDftPath no existe: " & options.MainTemplateDftPath)
        End If

        If String.IsNullOrWhiteSpace(options.OutputFolder) Then
            AddError(result, "OutputFolder es obligatorio.")
        End If
    End Sub

    Private Sub PrepareOutputFolder(outputFolder As String, result As ViewPlacementResult)
        If Directory.Exists(outputFolder) Then
            AddMessage(result, "[OUT][FOLDER][EXISTS] " & outputFolder)
            Return
        End If

        AddMessage(result, "[OUT][FOLDER][CREATE][TRY] " & outputFolder)
        Directory.CreateDirectory(outputFolder)
        AddMessage(result, "[OUT][FOLDER][CREATE][OK] " & outputFolder)
    End Sub

    Private Function EvaluateTemplates(app As Object,
                                       layoutEngine As LayoutEngine,
                                       options As ViewPlacementOptions,
                                       winner As BaseViewCandidate,
                                       result As ViewPlacementResult) As List(Of TemplateLayoutEvaluation)
        Dim probeDraft As Object = Nothing

        Try
            AddMessage(result, "[DFT][CREATE_FROM_TEMPLATE][TRY] " & options.MainTemplateDftPath)
            probeDraft = CreateDraftFromTemplate(app, options.MainTemplateDftPath)
            If probeDraft Is Nothing Then
                Throw New InvalidOperationException("Solid Edge no devolvio un DraftDocument de evaluacion.")
            End If
            ActivateDocument(probeDraft)
            AddMessage(result, "[DFT][CREATE_FROM_TEMPLATE][OK]")

            Dim probeViews As Dictionary(Of String, Object) = Nothing
            BuildViewsOnDraft(app, probeDraft, options.ModelPath, winner, result, probeViews)

            Return layoutEngine.EvaluateTemplateCandidates(options.ModelPath,
                                                           probeViews,
                                                           options.MainTemplateDftPath,
                                                           result,
                                                           options.MinimumVisualAreaRatio,
                                                           options.LockPreferredTemplate,
                                                           options.MainViewsScaleStepOffset,
                                                           options.CenterSpacingStepOffset)
        Finally
            If probeDraft IsNot Nothing Then
                Try
                    AddMessage(result, "[DFT][CLOSE][TRY]")
                    CallByName(probeDraft, "Close", CallType.Method, False)
                    AddMessage(result, "[DFT][CLOSE][OK]")
                Catch ex As Exception
                    AddWarning(result, "[DFT][CLOSE][WARN] " & ex.Message)
                End Try
            End If
        End Try
    End Function

    Private Function TryBuildFinalDraft(app As Object,
                                        evaluations As List(Of TemplateLayoutEvaluation),
                                        options As ViewPlacementOptions,
                                        winner As BaseViewCandidate,
                                        result As ViewPlacementResult,
                                        ByRef successfulProfile As SheetLayoutProfile) As Object
        Dim ordered As List(Of TemplateLayoutEvaluation) = evaluations.
            Where(Function(e) e IsNot Nothing AndAlso e.Profile IsNot Nothing).
            OrderByDescending(Function(e) e.IsValid).
            ThenByDescending(Function(e) e.StandardScale).
            ThenBy(Function(e) e.Profile.FormatPriority).
            ThenByDescending(Function(e) e.VisibleArea).
            ToList()

        For Each evaluation In ordered
            If Not File.Exists(evaluation.Profile.TemplatePath) Then
                Continue For
            End If

            Dim draft As Object = Nothing
            Try
                ResetAttemptState(result, evaluation.Profile)
                If Not evaluation.IsValid Then
                    AddMessage(result, "[TEMPLATE][TRY_WITH_FALLBACK] format=" & evaluation.Profile.FormatName & " reason=" & evaluation.Reason)
                End If
                AddMessage(result, "[DFT][CREATE_FROM_TEMPLATE][TRY] " & evaluation.Profile.TemplatePath)
                draft = CreateDraftFromTemplate(app, evaluation.Profile.TemplatePath)
                If draft Is Nothing Then
                    Throw New InvalidOperationException("Solid Edge no devolvio un DraftDocument final.")
                End If
                ActivateDocument(draft)
                AddMessage(result, "[DFT][CREATE_FROM_TEMPLATE][OK]")

                Dim layoutViews As Dictionary(Of String, Object) = Nothing
                Dim finalSheet As Object = Nothing
                BuildViewsOnDraft(app, draft, options.ModelPath, winner, result, layoutViews, finalSheet)

                Dim partsListEngine As New PartsListEngine(_logger)
                partsListEngine.EnsurePartList(draft, finalSheet, layoutViews("Base"), result.PlacedViews, result, evaluation.Profile)

                Dim layoutEngine As New LayoutEngine(_logger)
                Dim layoutOk As Boolean = layoutEngine.OptimizeMainViews(app,
                                                                         layoutViews,
                                                                         result,
                                                                         options.ModelPath,
                                                                         evaluation.Profile,
                                                                         options.MinimumVisualAreaRatio,
                                                                         options.MainViewsScaleStepOffset,
                                                                         options.CenterSpacingStepOffset)
                If Not layoutOk Then
                    AddWarning(result, "[TEMPLATE][REJECTED] format=" & evaluation.Profile.FormatName & " reason=layout_invalid_after_apply")
                    CloseDraftQuietly(draft, result)
                    draft = Nothing
                    Continue For
                End If

                If options.CreateIsometricView Then
                    TryInsertIsometricView(app, draft, finalSheet, options, result, evaluation.Profile)
                End If

                successfulProfile = evaluation.Profile
                result.SelectedTemplateReason = evaluation.SelectionReason
                AddMessage(result, "[TEMPLATE][SELECTED] format=" & evaluation.Profile.FormatName &
                           " scale=" & result.SelectedScale.ToString(CultureInfo.InvariantCulture) &
                           " reason=final_valid_layout")
                Return draft
            Catch ex As Exception
                AddWarning(result, "[TEMPLATE][REJECTED] format=" & evaluation.Profile.FormatName & " reason=" & ex.Message)
                If draft IsNot Nothing Then
                    CloseDraftQuietly(draft, result)
                    draft = Nothing
                End If
            End Try
        Next

        Return Nothing
    End Function

    Private Sub BuildViewsOnDraft(app As Object,
                                  draft As Object,
                                  modelPath As String,
                                  ByRef winner As BaseViewCandidate,
                                  result As ViewPlacementResult,
                                  ByRef layoutViews As Dictionary(Of String, Object),
                                  Optional ByRef finalSheet As Object = Nothing)
        AddMessage(result, "[DFT][FINAL][REACTIVATE][TRY]")
        If ReactivateDraft(draft) Then
            AddMessage(result, "[DFT][FINAL][REACTIVATE][OK]")
        Else
            AddWarning(result, "[DFT][FINAL][REACTIVATE][WARN] no_se_pudo_reactivar_explicitamente")
        End If

        finalSheet = CallByName(draft, "ActiveSheet", CallType.Get)
        If finalSheet Is Nothing Then
            Throw New InvalidOperationException("No se pudo obtener la hoja activa del DFT final.")
        End If
        AddMessage(result, "[DFT][FINAL][SHEET][OK]")

        Dim finalDrawingViews As Object = CallByName(finalSheet, "DrawingViews", CallType.Get)
        If finalDrawingViews Is Nothing Then
            Throw New InvalidOperationException("No se pudo obtener DrawingViews del DFT final.")
        End If
        AddMessage(result, "[DFT][FINAL][DRAWINGVIEWS][OK]")

        Dim modelLink As Object = AddModelLink(draft, modelPath)
        Dim baseView As Object = InsertDefinitiveBaseView(finalDrawingViews, modelLink, modelPath, winner, result)
        If baseView Is Nothing Then
            AddError(result, "[VIEW][BASE][WINNER_INSERT_FAIL] orientation=" & winner.OrientationName)
            Dim nextCandidate As BaseViewCandidate = GetNextCandidateAfterWinner(winner, result)
            If nextCandidate IsNot Nothing Then
                AddMessage(result, "[VIEW][BASE][TRY_NEXT_CANDIDATE] orientation=" & nextCandidate.OrientationName & " reason=winner_insert_failed")
                baseView = InsertDefinitiveBaseView(finalDrawingViews, modelLink, modelPath, nextCandidate, result)
                If baseView Is Nothing Then
                    Throw New InvalidOperationException("No se pudo insertar la vista base definitiva.")
                End If
                winner = nextCandidate
            Else
                Throw New InvalidOperationException("No se pudo insertar la vista base definitiva.")
            End If
        End If

        Dim rotationDegrees As Double = OrientBaseViewForHorizontalSheet(baseView, winner, result)
        result.BaseRotationDegrees = rotationDegrees

        Dim placed As PlacedViewInfo = BuildPlacedViewInfo(baseView, winner, rotationDegrees, result)
        result.PlacedViews.Add(placed)
        AddMessage(result, "[VIEW][BASE][PLACED] " & placed.OrientationName & " area=" & FormatNumberInvariant(placed.Width * placed.Height))

        Dim createdRight As Boolean = False
        Dim createdBelow As Boolean = False
        InsertProjectedViews(app, finalDrawingViews, baseView, placed, result, createdRight, createdBelow)

        layoutViews = New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase) From {
            {"Base", baseView},
            {"Right", GetViewObjectByRole("Right", finalDrawingViews, result)},
            {"Below", GetViewObjectByRole("Below", finalDrawingViews, result)}
        }
    End Sub

    Private Sub ResetAttemptState(result As ViewPlacementResult, profile As SheetLayoutProfile)
        result.PlacedViews = New List(Of PlacedViewInfo)()
        result.ReservedZones = New List(Of ReservedZone)()
        result.PartsListCreated = False
        result.PartsListUpdated = False
        result.PartsListMethodUsed = String.Empty
        result.PartsListSavedSettings = String.Empty
        result.PartsListTableStyle = String.Empty
        result.PartsListRows = 0
        result.PartsListColumns = 0
        result.PartsListZone = Nothing
        result.LayoutWinnerName = String.Empty
        result.LayoutVisibleArea = 0.0
        result.LayoutInsideFreeAreaMain = False
        result.LayoutInsideFreeAreaRight = False
        result.LayoutInsideFreeAreaBelow = False
        result.LayoutBorderClear = False
        result.LayoutReservedZonesClear = False
        result.LayoutOverlapClear = False
        result.BaseCandidateScale = 0.0
        result.SelectedScale = BaseScale
        result.SelectedScaleRaw = 0.0
        result.PromotionApplied = False
        result.PromotionRejected = False
        result.PromotionFromScale = 0.0
        result.FallbackLayoutUsed = False
        result.FallbackLayoutReason = String.Empty
        result.FlatPatternRequested = False
        result.FlatPatternInserted = False
        result.FlatPatternMissing = False
        result.FlatPatternMessage = String.Empty
        result.FlatPatternScale = 0.0
        result.FlatPatternRangeMinX = 0.0
        result.FlatPatternRangeMinY = 0.0
        result.FlatPatternRangeMaxX = 0.0
        result.FlatPatternRangeMaxY = 0.0
        result.UsedTemplatePath = profile.TemplatePath
        result.SelectedTemplateFormat = profile.FormatName
    End Sub

    Private Sub CloseDraftQuietly(draft As Object, result As ViewPlacementResult)
        Try
            AddMessage(result, "[DFT][CLOSE][TRY]")
            CallByName(draft, "Close", CallType.Method, False)
            AddMessage(result, "[DFT][CLOSE][OK]")
        Catch ex As Exception
            AddWarning(result, "[DFT][CLOSE][WARN] " & ex.Message)
        End Try
    End Sub

    Private Function SelectBaseViewCandidate(app As Object, options As ViewPlacementOptions, result As ViewPlacementResult) As BaseViewCandidate
        AddMessage(result, "[VIEW][BASE_SELECT][ENTER]")
        AddMessage(result, "[VIEW][BASE_SELECT][CANDIDATES] Front,Top,Right")

        Dim templateForMeasure As String = If(File.Exists(options.CleanTemplateDftPath), options.CleanTemplateDftPath, options.MainTemplateDftPath)
        Dim tempDraft As Object = Nothing
        Dim candidates As List(Of BaseViewCandidate) = BuildOrientationCandidates()

        Try
            AddMessage(result, "[DFT][CREATE_FROM_TEMPLATE][TRY] medicion=" & templateForMeasure)
            tempDraft = CreateDraftFromTemplate(app, templateForMeasure)
            If tempDraft Is Nothing Then
                Throw New InvalidOperationException("No se pudo crear el DFT temporal de medicion.")
            End If
            ActivateDocument(tempDraft)
            AddMessage(result, "[DFT][CREATE_FROM_TEMPLATE][OK] medicion")

            Dim modelLink As Object = AddModelLink(tempDraft, options.ModelPath)

            For Each candidate In candidates
                MeasureCandidate(tempDraft, modelLink, options.ModelPath, candidate, result)
            Next
        Catch ex As Exception
            AddError(result, "[VIEW][BASE_SELECT][CANDIDATE][FAIL] " & ex.Message)
        Finally
            If tempDraft IsNot Nothing Then
                Try
                    CallByName(tempDraft, "Close", CallType.Method, False)
                Catch exClose As Exception
                    AddWarning(result, "[DFT][CLOSE][WARN] medicion " & exClose.Message)
                End Try
            End If
        End Try

        Dim winner As BaseViewCandidate = ResolveWinner(candidates.Where(Function(c) c.Success).ToList(), result)
        If winner IsNot Nothing Then
            AddMessage(result, "[VIEW][BASE_SELECT][WINNER] orientation=" & winner.OrientationName &
                               " area=" & FormatNumberInvariant(winner.Area) &
                               " reason=" & If(String.IsNullOrWhiteSpace(winner.SelectionReason), "max_visible_area", winner.SelectionReason))
        End If

        AddMessage(result, "[VIEW][BASE_SELECT][SUMMARY]")
        Return winner
    End Function

    Private Function BuildOrientationCandidates() As List(Of BaseViewCandidate)
        Return New List(Of BaseViewCandidate) From {
            New BaseViewCandidate("Front", OrientationFront, 1),
            New BaseViewCandidate("Top", OrientationTop, 2),
            New BaseViewCandidate("Right", OrientationRight, 3)
        }
    End Function

    Private Sub MeasureCandidate(draft As Object, modelLink As Object, modelPath As String, candidate As BaseViewCandidate, result As ViewPlacementResult)
        AddMessage(result, "[VIEW][BASE_SELECT][CANDIDATE][TRY] " & candidate.OrientationName)

        Dim methodName As String = String.Empty
        Dim view As Object = Nothing

        Try
            view = InsertBaseOrCandidateView(drawingViews:=CallByName(CallByName(draft, "ActiveSheet", CallType.Get), "DrawingViews", CallType.Get),
                                             modelPath:=modelPath,
                                             orientationName:=candidate.OrientationName,
                                             x:=BaseX,
                                             y:=BaseY,
                                             scale:=BaseScale,
                                             usedMethod:=methodName,
                                             errorMessage:=Nothing,
                                             modelLink:=modelLink)
            AddMessage(result, "[VIEW][BASE_SELECT][CANDIDATE][METHOD] " & candidate.OrientationName & " " & methodName)

            If view Is Nothing Then
                Throw New InvalidOperationException("La vista temporal es Nothing.")
            End If

            ForceUpdateView(view, "[VIEW][BASE_SELECT][CANDIDATE]", result)

            Dim box As ViewRangeInfo = Nothing
            If Not TryGetViewRange(view, box, result) Then
                Throw New InvalidOperationException("No se pudo leer DrawingView.Range.")
            End If

            candidate.Success = True
            candidate.MethodName = methodName
            candidate.Range = box
            candidate.Area = box.Width * box.Height

            AddMessage(result, "[VIEW][BASE_SELECT][CANDIDATE][OK] " & candidate.OrientationName)
            AddMessage(result, "[VIEW][BASE_SELECT][CANDIDATE][RANGE] " & candidate.OrientationName & " " & box.ToLogString())
            AddMessage(result, "[VIEW][BASE_SELECT][CANDIDATE][AREA] " & candidate.OrientationName & " " & FormatNumberInvariant(candidate.Area))
        Catch ex As Exception
            candidate.Success = False
            AddError(result, "[VIEW][BASE_SELECT][CANDIDATE][FAIL] " & candidate.OrientationName & " " & ex.Message)
        End Try
    End Sub

    Private Function ResolveWinner(candidates As List(Of BaseViewCandidate), result As ViewPlacementResult) As BaseViewCandidate
        If candidates Is Nothing OrElse candidates.Count = 0 Then Return Nothing

        Dim orderedByArea As List(Of BaseViewCandidate) = candidates.OrderByDescending(Function(c) c.Area).ToList()
        Dim bestArea As Double = orderedByArea(0).Area
        Dim tieThreshold As Double = bestArea * 0.01
        Dim tied As List(Of BaseViewCandidate) = orderedByArea.Where(Function(c) Math.Abs(bestArea - c.Area) <= tieThreshold).OrderBy(Function(c) c.Priority).ToList()

        If tied.Count > 1 Then
            AddMessage(result, "[VIEW][BASE_SELECT][TIE_BREAK] threshold=1% winner_by_priority=" & tied(0).OrientationName)
            tied(0).SelectionReason = "Mayor area visible con empate menor o igual al 1%; prioridad estable."
            Return tied(0)
        End If

        orderedByArea(0).SelectionReason = "Mayor area visible medida con DrawingView.Range."
        AddMessage(result, "[VIEW][BASE_SELECT][TIE_BREAK] selected=" & orderedByArea(0).OrientationName &
                           " reason=largest_visible_area")
        Return orderedByArea(0)
    End Function

    Private Function InsertDefinitiveBaseView(drawingViews As Object, modelLink As Object, modelPath As String, winner As BaseViewCandidate, result As ViewPlacementResult) As Object
        AddMessage(result, "[VIEW][BASE][TRY]")
        AddMessage(result, "[VIEW][BASE][ORIENTATION] " & winner.OrientationName)
        Dim plannedRotationDegrees As Integer = If(winner.Range IsNot Nothing AndAlso winner.Range.Height > winner.Range.Width, 90, 0)
        AddMessage(result, "[VIEW][BASE_ORIENT][ASPECT] width=" & FormatNumberInvariant(If(winner.Range Is Nothing, 0.0, winner.Range.Width)) &
                               " height=" & FormatNumberInvariant(If(winner.Range Is Nothing, 0.0, winner.Range.Height)) &
                               " taller_than_wide=" & If(winner.Range IsNot Nothing AndAlso winner.Range.Height > winner.Range.Width, "True", "False"))
        If plannedRotationDegrees = 90 Then
            AddMessage(result, "[VIEW][BASE_ORIENT][ROTATE_REQUIRED] reason=height_greater_than_width")
        End If
        AddMessage(result, "[VIEW][BASE][ROTATION] " & plannedRotationDegrees.ToString(CultureInfo.InvariantCulture))

        Dim methodName As String = String.Empty

        Try
            AddMessage(result, "[VIEW][BASE][INSERT_TRY] orientation=" & winner.OrientationName & " method=" & GetBaseInsertMethodName(modelPath))
            Dim view As Object = InsertBaseOrCandidateView(drawingViews, modelPath, winner.OrientationName, BaseX, BaseY, BaseScale, methodName, Nothing, modelLink)
            AddMessage(result, "[VIEW][BASE][METHOD] " & methodName)
            If view Is Nothing Then
                Throw New InvalidOperationException("La vista base definitiva es Nothing.")
            End If

            AddMessage(result, "[VIEW][BASE][OK]")
            AddMessage(result, "[VIEW][BASE][FORCE_UPDATE][TRY]")
            ForceUpdateView(view, "[VIEW][BASE][FORCE_UPDATE]", result)

            If plannedRotationDegrees > 0 Then
                Dim rotationAngle As Double = ApplyBaseOrientationRotation(view, winner, result)
                If rotationAngle = 0 Then
                    AddWarning(result, "[VIEW][BASE_ORIENT][WARN] no_se_pudo_aplicar_rotacion")
                End If
            End If

            Return view
        Catch ex As Exception
            AddError(result, "[VIEW][BASE][METHOD_FAIL] " & methodName & " error=" & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Function InsertBaseOrCandidateView(drawingViews As Object, modelPath As String, orientationName As String, x As Double, y As Double, scale As Double, ByRef usedMethod As String, ByRef errorMessage As String, modelLink As Object) As Object
        Dim extension As String = Path.GetExtension(modelPath).ToLowerInvariant()
        errorMessage = String.Empty

        If extension = ".asm" Then
            usedMethod = "AddAssemblyView"
            Return CallByName(drawingViews, "AddAssemblyView", CallType.Method, modelLink, GetOrientationValue(orientationName), scale, x, y, DesignedViewType)
        End If

        If extension = ".psm" Then
            usedMethod = "AddPartView desde PSM"
            Return CallByName(drawingViews, "AddPartView", CallType.Method, modelLink, GetOrientationValue(orientationName), scale, x, y, DesignedViewType)
        End If

        usedMethod = "AddPartView"
        Return CallByName(drawingViews, "AddPartView", CallType.Method, modelLink, GetOrientationValue(orientationName), scale, x, y, DesignedViewType)
    End Function

    Private Sub TryInsertIsometricView(app As Object,
                                       draft As Object,
                                       sheet As Object,
                                       options As ViewPlacementOptions,
                                       result As ViewPlacementResult,
                                       profile As SheetLayoutProfile)
        AddMessage(result, "[VIEW][ISO][ENTER]")

        If options Is Nothing OrElse Not options.CreateIsometricView Then
            AddMessage(result, "[VIEW][ISO][SKIP] requested=False")
            Return
        End If

        If draft Is Nothing OrElse sheet Is Nothing Then
            AddWarning(result, "[VIEW][ISO][WARN] draft_or_sheet_missing")
            Return
        End If

        If result.PlacedViews.Any(Function(v) v IsNot Nothing AndAlso String.Equals(v.ViewRole, "Isometric", StringComparison.OrdinalIgnoreCase)) Then
            AddMessage(result, "[VIEW][ISO][SKIP] already_inserted")
            Return
        End If

        Dim drawingViews As Object = Nothing
        Dim isoView As Object = Nothing

        Try
            drawingViews = CallByName(sheet, "DrawingViews", CallType.Get)
            If drawingViews Is Nothing Then
                Throw New InvalidOperationException("No se pudo obtener DrawingViews para la vista isometrica.")
            End If

            Dim modelLink As Object = AddModelLink(draft, options.ModelPath)
            Dim slot As ViewRangeInfo = ResolveIsoSlot(profile, result)
            Dim centerX As Double = (slot.MinX + slot.MaxX) / 2.0
            Dim centerY As Double = (slot.MinY + slot.MaxY) / 2.0
            Dim initialScale As Double = Math.Max(0.01, Math.Min(0.1, If(result.SelectedScale > 0, result.SelectedScale * 0.45, 0.045)))
            Dim extension As String = Path.GetExtension(options.ModelPath).ToLowerInvariant()
            Dim usedMethod As String = String.Empty

            AddMessage(result, "[VIEW][ISO][INSERT][TRY] orientation=igTopFrontRightView")
            If extension = ".asm" Then
                usedMethod = "AddAssemblyView"
                isoView = CallByName(drawingViews, "AddAssemblyView", CallType.Method, modelLink, IgTopFrontRightView, initialScale, centerX, centerY, DesignedViewType)
            ElseIf extension = ".psm" Then
                usedMethod = "AddSheetMetalView"
                isoView = CallByName(drawingViews, "AddSheetMetalView", CallType.Method, modelLink, IgTopFrontRightView, initialScale, centerX, centerY, DesignedViewType)
            Else
                usedMethod = "AddPartView"
                isoView = CallByName(drawingViews, "AddPartView", CallType.Method, modelLink, IgTopFrontRightView, initialScale, centerX, centerY, DesignedViewType)
            End If
            AddMessage(result, "[VIEW][ISO][INSERT][OK] method=" & usedMethod)

            ForceUpdateView(isoView, "[VIEW][ISO][FORCE_UPDATE]", result)

            Dim box As ViewRangeInfo = Nothing
            If Not TryGetViewRange(isoView, box, result, "[VIEW][ISO][RANGE]") Then
                Throw New InvalidOperationException("No se pudo leer DrawingView.Range de la vista isometrica.")
            End If

            Dim rawScale As Double = Math.Min(slot.Width / Math.Max(box.Width, 0.000001),
                                              slot.Height / Math.Max(box.Height, 0.000001)) * IsoPaddingFactor
            Dim standardScale As Double = GetNearestStandardScaleBelow(rawScale)
            AddMessage(result, "[VIEW][ISO][SCALE][RAW] " & FormatNumberInvariant(rawScale))
            AddMessage(result, "[VIEW][ISO][SCALE][STANDARD] " & FormatNumberInvariant(standardScale))

            Dim finalScale As Double = standardScale
            Dim fitted As Boolean = False

            Do While finalScale > 0
                AddMessage(result, "[VIEW][ISO][FIT][TRY] scale=" & FormatNumberInvariant(finalScale))

                If Not (TrySetProperty(isoView, "ScaleFactor", finalScale) OrElse TrySetProperty(isoView, "Scale", finalScale)) Then
                    Throw New InvalidOperationException("No se pudo aplicar escala a la vista isometrica.")
                End If

                ForceUpdateView(isoView, "[VIEW][ISO][FORCE_UPDATE]", result)
                If Not TryGetViewRange(isoView, box, result, "[VIEW][ISO][RANGE]") Then
                    Throw New InvalidOperationException("No se pudo leer DrawingView.Range tras escalar la vista isometrica.")
                End If

                Dim targetLeft As Double = slot.MinX + ((slot.Width - box.Width) / 2.0)
                Dim targetTop As Double = slot.MaxY - ((slot.Height - box.Height) / 2.0)
                If Not MoveViewTopLeft(app, isoView, targetLeft, targetTop, result, "[VIEW][ISO]") Then
                    Throw New InvalidOperationException("No se pudo posicionar la vista isometrica en el slot previsto.")
                End If

                ForceUpdateView(isoView, "[VIEW][ISO][FORCE_UPDATE]", result)
                If Not TryGetViewRange(isoView, box, result, "[VIEW][ISO][RANGE]") Then
                    Throw New InvalidOperationException("No se pudo leer DrawingView.Range final de la vista isometrica.")
                End If

                If box.MinX >= slot.MinX AndAlso box.MaxX <= slot.MaxX AndAlso box.MinY >= slot.MinY AndAlso box.MaxY <= slot.MaxY Then
                    fitted = True
                    Exit Do
                End If

                Dim nextScale As Double = GetNextStandardScaleBelow(finalScale)
                If nextScale <= 0 OrElse Math.Abs(nextScale - finalScale) < 0.0000001 Then
                    Exit Do
                End If

                AddWarning(result, "[VIEW][ISO][FIT][RETRY_SCALE_DOWN] " & FormatNumberInvariant(nextScale))
                finalScale = nextScale
            Loop

            If Not fitted Then
                Throw New InvalidOperationException("La vista isometrica no cabe en el slot previsto.")
            End If

            result.PlacedViews.Add(New PlacedViewInfo() With {
                .ViewName = If(String.IsNullOrWhiteSpace(SafeGetString(isoView, "Name")), "Isometric", SafeGetString(isoView, "Name")),
                .ViewRole = "Isometric",
                .OrientationName = "igTopFrontRightView",
                .X = box.CenterX,
                .Y = box.CenterY,
                .Scale = finalScale,
                .RangeMinX = box.MinX,
                .RangeMinY = box.MinY,
                .RangeMaxX = box.MaxX,
                .RangeMaxY = box.MaxY,
                .Width = box.Width,
                .Height = box.Height,
                .IsIsometric = True,
                .IsFlatPattern = False
            })
            AddMessage(result, "[VIEW][ISO][OK]")
        Catch ex As Exception
            AddWarning(result, "[VIEW][ISO][WARN] " & ex.Message)
            If isoView IsNot Nothing Then
                Try
                    CallByName(isoView, "Delete", CallType.Method)
                Catch
                End Try
            End If
        End Try
    End Sub

    Private Function OrientBaseViewForHorizontalSheet(baseView As Object, winner As BaseViewCandidate, result As ViewPlacementResult) As Double
        Dim measuredWidth As Double = If(winner IsNot Nothing AndAlso winner.Range IsNot Nothing, winner.Range.Width, 0.0)
        Dim measuredHeight As Double = If(winner IsNot Nothing AndAlso winner.Range IsNot Nothing, winner.Range.Height, 0.0)
        Dim tallerThanWide As Boolean = measuredHeight > measuredWidth

        AddMessage(result, "[VIEW][BASE_ORIENT][ASPECT] width=" & FormatNumberInvariant(measuredWidth) &
                          " height=" & FormatNumberInvariant(measuredHeight) &
                          " taller_than_wide=" & tallerThanWide.ToString())

        If Not tallerThanWide Then
            Try
                TrySetRotation(baseView, 0)
                ForceUpdateView(baseView, "[VIEW][BASE_ORIENT]", result)
                AddMessage(result, "[VIEW][BASE_ORIENT][SELECTED] angle=0")
                AddMessage(result, "[VIEW][BASE_ORIENT][OK]")
            Catch ex As Exception
                AddWarning(result, "[VIEW][BASE_ORIENT][WARN] " & ex.Message)
            End Try

            Return 0.0
        End If

        AddMessage(result, "[VIEW][BASE_ORIENT][ROTATE_REQUIRED] reason=height_greater_than_width")

        Dim selectedDegrees As Integer = 0
        Dim selectedScore As Double = Double.MinValue
        Dim rotationApplied As Boolean = False

        For Each degrees As Integer In New Integer() {90, 270}
            AddMessage(result, "[VIEW][BASE_ORIENT][ROTATION_TEST] angle=" & degrees.ToString(CultureInfo.InvariantCulture))

            Try
                TrySetRotation(baseView, degrees)
                ForceUpdateView(baseView, "[VIEW][BASE_ORIENT]", result)

                Dim box As ViewRangeInfo = Nothing
                Dim score As Double = 0.0
                If TryGetViewRange(baseView, box, result) Then
                    score = If(box.Width >= box.Height, 1000.0, 0.0) + box.Width - box.Height
                End If

                If Not rotationApplied OrElse score > selectedScore Then
                    selectedDegrees = degrees
                    selectedScore = score
                    rotationApplied = True
                End If
            Catch ex As Exception
                AddWarning(result, "[VIEW][BASE_ORIENT][WARN] angle=" & degrees.ToString(CultureInfo.InvariantCulture) & " " & ex.Message)
            End Try
        Next

        If Not rotationApplied Then
            Try
                TrySetRotation(baseView, 0)
                ForceUpdateView(baseView, "[VIEW][BASE_ORIENT]", result)
            Catch
            End Try

            AddWarning(result, "[VIEW][BASE_ORIENT][WARN] No se pudo aplicar rotacion 90/270; se mantiene 0.")
            AddMessage(result, "[VIEW][BASE_ORIENT][SELECTED] angle=0")
            Return 0.0
        End If

        Try
            TrySetRotation(baseView, selectedDegrees)
            ForceUpdateView(baseView, "[VIEW][BASE_ORIENT]", result)
            AddMessage(result, "[VIEW][BASE_ORIENT][SELECTED] angle=" & selectedDegrees.ToString(CultureInfo.InvariantCulture))
            AddMessage(result, "[VIEW][BASE_ORIENT][OK]")
        Catch ex As Exception
            AddWarning(result, "[VIEW][BASE_ORIENT][WARN] " & ex.Message)
            selectedDegrees = 0
        End Try

        Return selectedDegrees
    End Function

    Private Function ApplyBaseOrientationRotation(baseView As Object, winner As BaseViewCandidate, result As ViewPlacementResult) As Double
        If winner Is Nothing Then
            Return 0.0
        End If

        Return OrientBaseViewForHorizontalSheet(baseView, winner, result)
    End Function

    Private Sub TrySetRotation(view As Object, degrees As Integer)
        Dim radians As Double = degrees * Math.PI / 180.0

        Try
            CallByName(view, "SetRotationAngle", CallType.Method, radians)
        Catch
            CallByName(view, "RotationAngle", CallType.Let, radians)
        End Try
    End Sub

    Private Function BuildPlacedViewInfo(baseView As Object, winner As BaseViewCandidate, rotationDegrees As Double, result As ViewPlacementResult) As PlacedViewInfo
        Return BuildPlacedViewInfoFromRange(baseView, "Base", winner.OrientationName, BaseX, BaseY, BaseScale, "[VIEW][BASE]", result)
    End Function

    Private Function CreateDraftFromTemplate(app As Object, templatePath As String) As Object
        Dim documents As Object = CallByName(app, "Documents", CallType.Get)

        Try
            Return documents.Add("SolidEdge.DraftDocument", templatePath)
        Catch exPrimary As Exception
            _logger.Warn("[DFT][CREATE_FROM_TEMPLATE][TRY] Variante CallByName: " & exPrimary.Message)
        End Try

        Try
            Return CallByName(documents, "Add", CallType.Method, "SolidEdge.DraftDocument", templatePath)
        Catch exFallback As Exception
            _logger.Error("[DFT][CREATE_FROM_TEMPLATE][FAIL] " & exFallback.Message)
            Throw
        End Try
    End Function

    Private Function AddModelLink(draft As Object, modelPath As String) As Object
        Dim links As Object = CallByName(draft, "ModelLinks", CallType.Get)

        Try
            For Each existingLink As Object In links
                Dim existingPath As String = SafeGetString(existingLink, "FileName")
                If String.Equals(existingPath, modelPath, StringComparison.OrdinalIgnoreCase) Then
                    Return existingLink
                End If
            Next
        Catch
        End Try

        Return CallByName(links, "Add", CallType.Method, modelPath)
    End Function

    Private Sub ActivateDocument(document As Object)
        Try
            CallByName(document, "Activate", CallType.Method)
        Catch
        End Try
    End Sub

    Private Sub ForceUpdateView(view As Object, logPrefix As String, result As ViewPlacementResult)
        Try
            Try
                CallByName(view, "ForceUpdate", CallType.Method)
            Catch
                CallByName(view, "Update", CallType.Method)
            End Try

            AddMessage(result, logPrefix & "[OK]")
        Catch ex As Exception
            AddWarning(result, logPrefix & "[WARN] " & ex.Message)
        End Try
    End Sub

    Private Function TryGetViewRange(view As Object, ByRef box As ViewRangeInfo, result As ViewPlacementResult, Optional logPrefix As String = "[VIEW][RANGE]") As Boolean
        box = New ViewRangeInfo()
        AddMessage(result, logPrefix & "[TRY]")

        If TryGetViewRangeAttempt(view, box, result, "A", False, logPrefix) OrElse TryGetViewRangeAttempt(view, box, result, "B", True, logPrefix) Then
            Dim width As Double = box.Width
            Dim height As Double = box.Height
            Dim area As Double = width * height
            AddMessage(result, logPrefix & "[VALUES] minX=" & FormatNumberInvariant(box.MinX) &
                                " minY=" & FormatNumberInvariant(box.MinY) &
                                " maxX=" & FormatNumberInvariant(box.MaxX) &
                                " maxY=" & FormatNumberInvariant(box.MaxY) &
                                " width=" & FormatNumberInvariant(width) &
                                " height=" & FormatNumberInvariant(height) &
                                " area=" & FormatNumberInvariant(area))
            Return width > 0 AndAlso height > 0
        End If

        Return False
    End Function

    Private Function GetOrientationValue(orientationName As String) As Integer
        Select Case orientationName
            Case "Top"
                Return OrientationTop
            Case "Right"
                Return OrientationRight
            Case "Front"
                Return OrientationFront
            Case "TopFrontRight"
                Return IgTopFrontRightView
            Case Else
                Return OrientationFront
        End Select
    End Function

    Private Function ResolveIsoSlot(profile As SheetLayoutProfile, result As ViewPlacementResult) As ViewRangeInfo
        Dim sheetWidth As Double = If(profile Is Nothing, ReferenceSheetWidth, profile.SheetWidth)
        Dim sheetHeight As Double = If(profile Is Nothing, ReferenceSheetHeight, profile.SheetHeight)

        Dim safeMinX As Double = If(profile Is Nothing, 0.01, profile.SafeMinX)
        Dim safeMinY As Double = If(profile Is Nothing, 0.01, profile.SafeMinY)
        Dim safeMaxX As Double = If(profile Is Nothing, sheetWidth - 0.01, profile.SafeMaxX)
        Dim safeMaxY As Double = If(profile Is Nothing, sheetHeight - 0.01, profile.SafeMaxY)

        Dim mainViews = result.PlacedViews.
            Where(Function(v) v IsNot Nothing AndAlso
                              (String.Equals(v.ViewRole, "Base", StringComparison.OrdinalIgnoreCase) OrElse
                               String.Equals(v.ViewRole, "Right", StringComparison.OrdinalIgnoreCase) OrElse
                               String.Equals(v.ViewRole, "Below", StringComparison.OrdinalIgnoreCase))).
            ToList()

        If mainViews.Count > 0 Then
            Dim groupMinX As Double = mainViews.Min(Function(v) v.RangeMinX)
            Dim groupMaxX As Double = mainViews.Max(Function(v) v.RangeMaxX)
            Dim groupMinY As Double = mainViews.Min(Function(v) v.RangeMinY)
            Dim groupWidth As Double = Math.Max(0.06, groupMaxX - groupMinX)

            Dim minX As Double = Math.Max(groupMaxX + 0.018, safeMinX + (sheetWidth * 0.72))
            Dim maxX As Double = safeMaxX - 0.01
            Dim minY As Double = safeMinY + 0.035
            Dim maxY As Double = Math.Min(groupMinY - 0.01, safeMinY + 0.13)

            If maxX - minX >= 0.035 AndAlso maxY - minY >= 0.05 Then
                Return New ViewRangeInfo With {
                    .MinX = minX,
                    .MinY = minY,
                    .MaxX = maxX,
                    .MaxY = maxY
                }
            End If
        End If

        Dim fallbackMinX As Double = IsoRefMinX / ReferenceSheetWidth * sheetWidth
        Dim fallbackMinY As Double = IsoRefMinY / ReferenceSheetHeight * sheetHeight
        Dim fallbackMaxX As Double = IsoRefMaxX / ReferenceSheetWidth * sheetWidth
        Dim fallbackMaxY As Double = IsoRefMaxY / ReferenceSheetHeight * sheetHeight

        If profile IsNot Nothing Then
            fallbackMinX = Math.Max(fallbackMinX, profile.SafeMinX)
            fallbackMinY = Math.Max(fallbackMinY, profile.SafeMinY)
            fallbackMaxX = Math.Min(fallbackMaxX, profile.SafeMaxX)
            fallbackMaxY = Math.Min(fallbackMaxY, profile.SafeMaxY)
        End If

        Return New ViewRangeInfo With {
            .MinX = fallbackMinX,
            .MinY = fallbackMinY,
            .MaxX = fallbackMaxX,
            .MaxY = fallbackMaxY
        }
    End Function

    Private Function GetNearestStandardScaleBelow(value As Double) As Double
        Dim allowed As Double() = {1.0, 0.75, 0.5, 0.4, 0.333333, 0.25, 0.2, 0.1, 0.05, 0.025, 0.02, 0.01}

        If value >= 1.0 Then
            Return 1.0
        End If

        For Each scaleValue In allowed
            If scaleValue <= value + 0.0000001 Then
                Return scaleValue
            End If
        Next

        Return 0.01
    End Function

    Private Function GetNextStandardScaleBelow(current As Double) As Double
        Dim allowed As Double() = {1.0, 0.75, 0.5, 0.4, 0.333333, 0.25, 0.2, 0.1, 0.05, 0.025, 0.02, 0.01}

        For index As Integer = 0 To allowed.Length - 1
            If Math.Abs(allowed(index) - current) < 0.0000001 Then
                If index + 1 < allowed.Length Then
                    Return allowed(index + 1)
                End If
                Return 0.0
            End If
        Next

        For Each scaleValue In allowed
            If scaleValue < current - 0.0000001 Then
                Return scaleValue
            End If
        Next

        Return 0.0
    End Function

    Private Function GetBaseInsertMethodName(modelPath As String) As String
        Select Case Path.GetExtension(modelPath).ToLowerInvariant()
            Case ".asm"
                Return "AddAssemblyView"
            Case ".psm"
                Return "AddPartView desde PSM"
            Case Else
                Return "AddPartView"
        End Select
    End Function

    Private Function ReactivateDraft(draft As Object) As Boolean
        Try
            CallByName(draft, "Activate", CallType.Method)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function GetNextCandidateAfterWinner(winner As BaseViewCandidate, result As ViewPlacementResult) As BaseViewCandidate
        Dim order As New List(Of BaseViewCandidate) From {
            New BaseViewCandidate("Front", OrientationFront, 1),
            New BaseViewCandidate("Top", OrientationTop, 2),
            New BaseViewCandidate("Right", OrientationRight, 3)
        }

        Dim winnerIndex As Integer = order.FindIndex(Function(c) c.OrientationName = winner.OrientationName)
        If winnerIndex < 0 OrElse winnerIndex + 1 >= order.Count Then Return Nothing
        Return order(winnerIndex + 1)
    End Function

    Private Function TryGetViewRangeAttempt(view As Object, ByRef box As ViewRangeInfo, result As ViewPlacementResult, attemptLabel As String, useCallByName As Boolean, Optional logPrefix As String = "[VIEW][RANGE]") As Boolean
        AddMessage(result, logPrefix & "[TRY_" & attemptLabel & "]")

        Dim x1 As Double = 0
        Dim y1 As Double = 0
        Dim x2 As Double = 0
        Dim y2 As Double = 0

        Try
            If useCallByName Then
                CallByName(view, "Range", CallType.Method, x1, y1, x2, y2)
            Else
                view.Range(x1, y1, x2, y2)
            End If

            box.MinX = Math.Min(x1, x2)
            box.MinY = Math.Min(y1, y2)
            box.MaxX = Math.Max(x1, x2)
            box.MaxY = Math.Max(y1, y2)
            AddMessage(result, logPrefix & "[TRY_" & attemptLabel & "][OK]")
            Return True
        Catch ex As Exception
            AddWarning(result, logPrefix & "[TRY_" & attemptLabel & "][FAIL] " & ex.Message)
            Return False
        End Try
    End Function

    Private Sub InsertProjectedViews(app As Object, drawingViews As Object, baseView As Object, basePlaced As PlacedViewInfo, result As ViewPlacementResult, ByRef createdRight As Boolean, ByRef createdBelow As Boolean)
        AddMessage(result, "[VIEW][FOLD][ENTER]")

        createdRight = False
        createdBelow = False

        If baseView Is Nothing OrElse basePlaced Is Nothing Then
            AddWarning(result, "[VIEW][FOLD][SUMMARY] createdRight=False createdBelow=False reason=base_missing")
            Return
        End If

        Dim baseLeft As Double = Math.Min(basePlaced.RangeMinX, basePlaced.RangeMaxX)
        Dim baseRightEdge As Double = Math.Max(basePlaced.RangeMinX, basePlaced.RangeMaxX)
        Dim baseTop As Double = Math.Max(basePlaced.RangeMinY, basePlaced.RangeMaxY)
        Dim baseBottom As Double = Math.Min(basePlaced.RangeMinY, basePlaced.RangeMaxY)

        Dim projectionGap As Double = ResolveFoldProjectionMargin(basePlaced)
        AddMessage(result, "[VIEW][FOLD][CHANNEL] gap=" & FormatNumberInvariant(projectionGap))

        Dim rightTargetLeft As Double = baseRightEdge + projectionGap
        Dim rightTargetTop As Double = baseTop
        Dim belowTargetLeft As Double = baseLeft
        Dim belowTargetTop As Double = baseBottom - projectionGap

        Dim rightView As Object = InsertFoldedProjectedView(app, drawingViews, baseView, FoldRight, "Right", rightTargetLeft, rightTargetTop, result)
        createdRight = rightView IsNot Nothing
        If rightView IsNot Nothing Then
            Dim rightBox As ViewRangeInfo = Nothing
            If TryGetViewRange(rightView, rightBox, result, "[VIEW][FOLD][RIGHT][RANGE]") Then
                AddMessage(result, "[VIEW][FOLD][RIGHT][RANGE][OK] " & rightBox.ToLogString())
            Else
                rightBox = New ViewRangeInfo()
                AddWarning(result, "[VIEW][FOLD][RIGHT][RANGE][WARN] No se pudo leer Range final.")
            End If
            Dim rightInfo As PlacedViewInfo = BuildPlacedViewInfoFromBox(rightView, rightBox, "Right", "Right", rightTargetLeft, rightTargetTop, BaseScale, result)
            result.PlacedViews.Add(rightInfo)
        End If

        Dim belowView As Object = InsertFoldedProjectedView(app, drawingViews, baseView, FoldDown, "Below", belowTargetLeft, belowTargetTop, result)
        createdBelow = belowView IsNot Nothing
        If belowView IsNot Nothing Then
            Dim belowBox As ViewRangeInfo = Nothing
            If TryGetViewRange(belowView, belowBox, result, "[VIEW][FOLD][BELOW][RANGE]") Then
                AddMessage(result, "[VIEW][FOLD][BELOW][RANGE][OK] " & belowBox.ToLogString())
            Else
                belowBox = New ViewRangeInfo()
                AddWarning(result, "[VIEW][FOLD][BELOW][RANGE][WARN] No se pudo leer Range final.")
            End If
            Dim belowInfo As PlacedViewInfo = BuildPlacedViewInfoFromBox(belowView, belowBox, "Below", "Below", belowTargetLeft, belowTargetTop, BaseScale, result)
            result.PlacedViews.Add(belowInfo)
        End If

        If Not createdRight AndAlso Not createdBelow Then
            AddWarning(result, "[VIEW][FOLD][SUMMARY] Ninguna vista proyectada pudo crearse.")
        End If
        AddMessage(result, "[VIEW][FOLD][SUMMARY] createdRight=" & createdRight.ToString() & " createdBelow=" & createdBelow.ToString())
    End Sub

    Private Function InsertFoldedProjectedView(app As Object, drawingViews As Object, baseView As Object, foldDirection As Integer, roleName As String, targetLeft As Double, targetTop As Double, result As ViewPlacementResult) As Object
        Dim prefix As String = "[VIEW][FOLD][" & roleName.ToUpperInvariant() & "]"
        AddMessage(result, prefix & "[TRY]")
        AddMessage(result, prefix & "[POINT] x=" & FormatNumberInvariant(targetLeft) & " y=" & FormatNumberInvariant(targetTop))

        Try
            Dim foldView As Object = CallByName(drawingViews, "AddByFold", CallType.Method, baseView, foldDirection, targetLeft + 0.01, targetTop - 0.01)
            AddMessage(result, prefix & "[OK]")

            ForceUpdateView(foldView, prefix & "[FORCE_UPDATE]", result)

            If Not MoveViewTopLeft(app, foldView, targetLeft, targetTop, result, prefix) Then
                AddWarning(result, prefix & "[WARN] no_se_pudo_ajustar_posicion_final")
            End If

            ForceUpdateView(foldView, prefix & "[FORCE_UPDATE]", result)

            Dim box As ViewRangeInfo = Nothing
            If TryGetViewRange(foldView, box, result, prefix & "[RANGE]") Then
                AddMessage(result, prefix & "[RANGE][OK] " & box.ToLogString())
            Else
                AddWarning(result, prefix & "[RANGE][WARN] No se pudo leer Range final.")
            End If

            Return foldView
        Catch ex As Exception
            AddWarning(result, prefix & "[FAIL] " & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Function MoveViewTopLeft(app As Object, dv As Object, targetLeft As Double, targetTop As Double, result As ViewPlacementResult, Optional logPrefix As String = "[VIEW][MOVE]") As Boolean
        If dv Is Nothing Then Return False

        Try
            Dim box As New ViewRangeInfo()
            If Not TryGetViewRange(dv, box, result, logPrefix & "[RANGE]") Then
                Return False
            End If

            Dim left As Double = Math.Min(box.MinX, box.MaxX)
            Dim top As Double = Math.Max(box.MinY, box.MaxY)
            Dim ox As Double = 0
            Dim oy As Double = 0
            CallByName(dv, "GetOrigin", CallType.Method, ox, oy)
            CallByName(dv, "SetOrigin", CallType.Method, ox + (targetLeft - left), oy + (targetTop - top))
            TryDoIdle(app)
            Return True
        Catch ex As Exception
            AddWarning(result, logPrefix & "[WARN] " & ex.Message)
            Return False
        End Try
    End Function

    Private Function TryDoIdle(app As Object) As Boolean
        Try
            CallByName(app, "DoIdle", CallType.Method)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function TrySetProperty(target As Object, propertyName As String, value As Object) As Boolean
        Try
            CallByName(target, propertyName, CallType.Let, value)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function BuildPlacedViewInfoFromRange(view As Object, viewRole As String, orientationName As String, x As Double, y As Double, scale As Double, logPrefix As String, result As ViewPlacementResult) As PlacedViewInfo
        Dim box As ViewRangeInfo = Nothing

        If TryGetViewRange(view, box, result, logPrefix & "[RANGE]") Then
            AddMessage(result, logPrefix & "[RANGE][OK] " & box.ToLogString())
        Else
            box = New ViewRangeInfo()
            AddWarning(result, logPrefix & "[RANGE][WARN] No se pudo leer Range final.")
        End If

        Return BuildPlacedViewInfoFromBox(view, box, viewRole, orientationName, x, y, scale, result)
    End Function

    Private Function BuildPlacedViewInfoFromBox(view As Object, box As ViewRangeInfo, viewRole As String, orientationName As String, x As Double, y As Double, scale As Double, result As ViewPlacementResult) As PlacedViewInfo
        Dim viewName As String = SafeGetString(view, "Name")

        Return New PlacedViewInfo() With {
            .ViewName = If(String.IsNullOrWhiteSpace(viewName), viewRole, viewName),
            .ViewRole = viewRole,
            .OrientationName = orientationName,
            .X = x,
            .Y = y,
            .Scale = scale,
            .RangeMinX = box.MinX,
            .RangeMinY = box.MinY,
            .RangeMaxX = box.MaxX,
            .RangeMaxY = box.MaxY,
            .Width = box.Width,
            .Height = box.Height,
            .IsIsometric = False,
            .IsFlatPattern = False
        }
    End Function

    Private Function SafeGetString(target As Object, propertyName As String) As String
        Try
            Return Convert.ToString(CallByName(target, propertyName, CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Function GetViewObjectByRole(viewRole As String, drawingViews As Object, result As ViewPlacementResult) As Object
        Dim placed As PlacedViewInfo = result.PlacedViews.LastOrDefault(Function(p) String.Equals(p.ViewRole, viewRole, StringComparison.OrdinalIgnoreCase))
        If placed Is Nothing Then Return Nothing

        Try
            For Each view As Object In drawingViews
                Dim viewName As String = SafeGetString(view, "Name")
                If String.Equals(viewName, placed.ViewName, StringComparison.OrdinalIgnoreCase) Then
                    Return view
                End If
            Next
        Catch
        End Try

        Return Nothing
    End Function

    Private Function FormatNumberInvariant(value As Double) As String
        Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Sub AddMessage(result As ViewPlacementResult, message As String)
        result.Messages.Add(message)
        _logger.Log(message)
    End Sub

    Private Sub AddWarning(result As ViewPlacementResult, message As String)
        result.Warnings.Add(message)
        _logger.Warn(message)
    End Sub

    Private Sub AddError(result As ViewPlacementResult, message As String)
        result.Errors.Add(message)
        _logger.Error(message)
    End Sub

    Private Sub SyncLogger(result As ViewPlacementResult)
        For Each message In _logger.Messages
            If Not result.Messages.Contains(message) Then result.Messages.Add(message)
        Next

        For Each warning In _logger.Warnings
            If Not result.Warnings.Contains(warning) Then result.Warnings.Add(warning)
        Next

        For Each [error] In _logger.Errors
            If Not result.Errors.Contains([error]) Then result.Errors.Add([error])
        Next

        result.Warnings = FilterFinalWarnings(result)
    End Sub

    Private Function ResolveFoldProjectionMargin(basePlaced As PlacedViewInfo) As Double
        If basePlaced Is Nothing Then
            Return FoldProjectionMarginMin
        End If

        Dim referenceSpan As Double = Math.Max(basePlaced.Width, basePlaced.Height)
        Dim proposedGap As Double = referenceSpan * FoldProjectionMarginRatio

        If proposedGap < FoldProjectionMarginMin Then
            Return FoldProjectionMarginMin
        End If

        If proposedGap > FoldProjectionMarginMax Then
            Return FoldProjectionMarginMax
        End If

        Return proposedGap
    End Function

    Private Function FilterFinalWarnings(result As ViewPlacementResult) As List(Of String)
        If result Is Nothing OrElse result.Warnings Is Nothing OrElse result.Warnings.Count = 0 Then
            Return New List(Of String)()
        End If

        Return result.Warnings.
            Where(Function(w) Not String.IsNullOrWhiteSpace(w) AndAlso
                              Not w.StartsWith("[TEMPLATE][REJECTED]", StringComparison.OrdinalIgnoreCase) AndAlso
                              Not ShouldFilterTemplateMissingWarning(w, result)).
            Distinct().
            ToList()
    End Function

    Private Function HasRequiredPlacedViews(result As ViewPlacementResult) As Boolean
        If result Is Nothing OrElse result.PlacedViews Is Nothing Then
            Return False
        End If

        Return result.PlacedViews.Any(Function(v) String.Equals(v.ViewRole, "Base", StringComparison.OrdinalIgnoreCase)) AndAlso
               result.PlacedViews.Any(Function(v) String.Equals(v.ViewRole, "Right", StringComparison.OrdinalIgnoreCase)) AndAlso
               result.PlacedViews.Any(Function(v) String.Equals(v.ViewRole, "Below", StringComparison.OrdinalIgnoreCase))
    End Function

    Private Function ShouldFilterTemplateMissingWarning(warning As String, result As ViewPlacementResult) As Boolean
        If String.IsNullOrWhiteSpace(warning) OrElse
           Not warning.StartsWith("[TEMPLATE][MISSING]", StringComparison.OrdinalIgnoreCase) Then
            Return False
        End If

        If String.IsNullOrWhiteSpace(result.SelectedTemplateFormat) Then
            Return True
        End If

        Return warning.IndexOf("format=" & result.SelectedTemplateFormat, StringComparison.OrdinalIgnoreCase) < 0
    End Function

    Private Class BaseViewCandidate
        Public Sub New(orientationName As String, orientationValue As Integer, priority As Integer)
            Me.OrientationName = orientationName
            Me.OrientationValue = orientationValue
            Me.Priority = priority
        End Sub

        Public Property OrientationName As String
        Public Property OrientationValue As Integer
        Public Property Priority As Integer
        Public Property MethodName As String
        Public Property Success As Boolean
        Public Property Range As ViewRangeInfo
        Public Property Area As Double
        Public Property SelectionReason As String
    End Class

    Private Class ViewRangeInfo
        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double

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

        Public ReadOnly Property CenterX As Double
            Get
                Return (MinX + MaxX) / 2.0
            End Get
        End Property

        Public ReadOnly Property CenterY As Double
            Get
                Return (MinY + MaxY) / 2.0
            End Get
        End Property

        Public Function ToLogString() As String
            Return "Range=(" & MinX.ToString("0.######", CultureInfo.InvariantCulture) &
                   "," & MinY.ToString("0.######", CultureInfo.InvariantCulture) &
                   ")-(" & MaxX.ToString("0.######", CultureInfo.InvariantCulture) &
                   "," & MaxY.ToString("0.######", CultureInfo.InvariantCulture) & ")"
        End Function
    End Class
End Class
