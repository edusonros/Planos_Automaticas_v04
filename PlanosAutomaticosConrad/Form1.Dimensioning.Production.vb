Imports System.IO
Imports System.Globalization
Imports System.Text
Imports System.Threading.Tasks
Imports PlanosAutomaticosConrad.DimensioningCore
Imports PlanosAutomaticosConrad.AxisInsertion
Public Partial Class Form1
    Private Sub btnRunDimPatternRecommended_Click(sender As Object, e As EventArgs) Handles btnRunDimPatternRecommended.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimpattern", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMPATTERN_UI", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMPATTERN_UI", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength
                Dim batchPatternLogger As New AppLogger(AddressOf AppendDimensionLog)
                Dim batchPatternResult As DimPatternResult = Nothing
                Dim batchSuccessFinal As Boolean = False

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(10, "Acotando DFT recomendado")
                AppendDimensionLog("[DIMPATTERN_UI][START] " & currentDftPath)

                Try
                    AppendDimensionLog("[DIMPATTERN_UI][STEP] DimPattern V3 recomendado")
                    SetProgress(35, "Ejecutando DimPattern V3 recomendado")
                    Dim patternEngine As New DimPatternRecommendedEngine(batchPatternLogger)
                    batchPatternResult = patternEngine.Run(currentDftPath, DimPatternMode.ApplyPatternCurrentView)

                    SetProgress(80, "Preparando resumen de acotacion")
                    SaveLogNearDft(currentDftPath,
                                   "_dimpattern_v3.txt",
                                   String.Join(Environment.NewLine, batchPatternLogger.Messages),
                                   "[DIMPATTERN_UI][SAVE_DIMPATTERN_LOG]")

                    AppendDimensionLog("")
                    AppendDimensionLog("[DIMPATTERN_UI][SUMMARY]")
                    AppendDimensionLog("DFT=" & currentDftPath)
                    AppendDimensionLog("DimPatternSuccess=" & If(batchPatternResult Is Nothing, "False", batchPatternResult.Success.ToString()))
                    AppendDimensionLog("DimPatternReason=" & If(batchPatternResult Is Nothing, "not_run", batchPatternResult.Reason))
                    AppendDimensionLog("ChainXOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.ChainOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("ChainYOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.ChainYOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("AxisOk=" & If(batchPatternResult Is Nothing, "False", batchPatternResult.AxisOk.ToString()))
                    AppendDimensionLog("NoteOk=" & If(batchPatternResult Is Nothing, "False", batchPatternResult.NoteOk.ToString()))
                    AppendDimensionLog("DiameterOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.DiameterOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("NotesOk=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.NotesOk.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("PatternTotalsSkippedByLegacyDimCorePolicy=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.PatternTotalsSkippedByDimCore.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("PatternTotalsDeletedByLegacyDimCorePolicy=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.PatternTotalsDeletedByDimCore.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("PostDuplicatesDeleted=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.PostDuplicatesDeleted.ToString(CultureInfo.InvariantCulture)))
                    AppendDimensionLog("FailedCount=" & If(batchPatternResult Is Nothing, "0", batchPatternResult.FailedCount.ToString(CultureInfo.InvariantCulture)))
                    If batchPatternResult IsNot Nothing AndAlso batchPatternResult.Plan IsNot Nothing Then
                        AppendDimensionLog("PrimaryPatternView=" & batchPatternResult.Plan.ViewName)
                        AppendDimensionLog("PatternType=" & batchPatternResult.Plan.PatternType.ToString())
                        AppendDimensionLog("Holes=" & batchPatternResult.Plan.HoleCount.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("Rows=" & batchPatternResult.Plan.Rows.Count.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("Columns=" & batchPatternResult.Plan.Columns.Count.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("DiameterGroups=" & batchPatternResult.Plan.DiameterGroups.Count.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("SymmetryMode=" & batchPatternResult.Plan.Symmetry.Mode.ToString())
                        AppendDimensionLog("PlannedChainX=" & batchPatternResult.Plan.ChainDimensionCount.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("PlannedChainY=" & batchPatternResult.Plan.YDimensionCount.ToString(CultureInfo.InvariantCulture))
                        AppendDimensionLog("PlannedAnnotations=" & batchPatternResult.Plan.PlannedAnnotations.Count.ToString(CultureInfo.InvariantCulture))
                    End If

                    batchSuccessFinal = batchPatternResult IsNot Nothing AndAlso batchPatternResult.Success
                    AppendDimensionLog("SuccessFinal=" & batchSuccessFinal.ToString())
                    If Not String.IsNullOrWhiteSpace(currentDftPath) Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Catch ex As Exception
                    AppendDimensionLog("[DIMPATTERN_UI][FAIL] " & ex.Message)
                End Try

                SetProgress(90, "Guardando log de acotacion")
                SaveLogNearDft(currentDftPath, "_dimpattern_recommended.txt", ExtractLogSegment(logStartIndex), "[DIMPATTERN_UI][SAVE_LOG]")
                SetProgress(100, If(batchSuccessFinal, "Acotacion terminada", "Acotacion terminada con errores"))
            Next

            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMPATTERN_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMPATTERN_UI][START] " & dftPath)
        Dim patternLogger As New AppLogger(AddressOf AppendDimensionLog)
        Dim patternResult As DimPatternResult = Nothing
        Dim successFinal As Boolean = False

        ResetProgress()
        BeginProgressOperation(1)
        BeginProgressItem(1, 1, dftPath, logStart:=False)
        SetProgress(10, "Acotando DFT recomendado")

        Try
            AppendDimensionLog("[DIMPATTERN_UI][STEP] DimPattern V3 recomendado")
            SetProgress(35, "Ejecutando DimPattern V3 recomendado")
            Dim patternEngine As New DimPatternRecommendedEngine(patternLogger)
            patternResult = patternEngine.Run(dftPath, DimPatternMode.ApplyPatternCurrentView)

            SetProgress(80, "Preparando resumen de acotación")
            SaveLogNearDft(dftPath,
                           "_dimpattern_v3.txt",
                           String.Join(Environment.NewLine, patternLogger.Messages),
                           "[DIMPATTERN_UI][SAVE_DIMPATTERN_LOG]")

            AppendDimensionLog("")
            AppendDimensionLog("[DIMPATTERN_UI][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("DimPatternSuccess=" & If(patternResult Is Nothing, "False", patternResult.Success.ToString()))
            AppendDimensionLog("DimPatternReason=" & If(patternResult Is Nothing, "not_run", patternResult.Reason))
            AppendDimensionLog("ChainXOk=" & If(patternResult Is Nothing, "0", patternResult.ChainOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("ChainYOk=" & If(patternResult Is Nothing, "0", patternResult.ChainYOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("AxisOk=" & If(patternResult Is Nothing, "False", patternResult.AxisOk.ToString()))
            AppendDimensionLog("NoteOk=" & If(patternResult Is Nothing, "False", patternResult.NoteOk.ToString()))
            AppendDimensionLog("DiameterOk=" & If(patternResult Is Nothing, "0", patternResult.DiameterOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("NotesOk=" & If(patternResult Is Nothing, "0", patternResult.NotesOk.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("PatternTotalsSkippedByLegacyDimCorePolicy=" & If(patternResult Is Nothing, "0", patternResult.PatternTotalsSkippedByDimCore.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("PatternTotalsDeletedByLegacyDimCorePolicy=" & If(patternResult Is Nothing, "0", patternResult.PatternTotalsDeletedByDimCore.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("PostDuplicatesDeleted=" & If(patternResult Is Nothing, "0", patternResult.PostDuplicatesDeleted.ToString(CultureInfo.InvariantCulture)))
            AppendDimensionLog("FailedCount=" & If(patternResult Is Nothing, "0", patternResult.FailedCount.ToString(CultureInfo.InvariantCulture)))
            If patternResult IsNot Nothing AndAlso patternResult.Plan IsNot Nothing Then
                AppendDimensionLog("PrimaryPatternView=" & patternResult.Plan.ViewName)
                AppendDimensionLog("PatternType=" & patternResult.Plan.PatternType.ToString())
                AppendDimensionLog("Holes=" & patternResult.Plan.HoleCount.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Rows=" & patternResult.Plan.Rows.Count.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Columns=" & patternResult.Plan.Columns.Count.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DiameterGroups=" & patternResult.Plan.DiameterGroups.Count.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("SymmetryMode=" & patternResult.Plan.Symmetry.Mode.ToString())
                AppendDimensionLog("PlannedChainX=" & patternResult.Plan.ChainDimensionCount.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("PlannedChainY=" & patternResult.Plan.YDimensionCount.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("PlannedAnnotations=" & patternResult.Plan.PlannedAnnotations.Count.ToString(CultureInfo.InvariantCulture))
            End If

            successFinal = patternResult IsNot Nothing AndAlso patternResult.Success
            AppendDimensionLog("SuccessFinal=" & successFinal.ToString())
        Catch ex As Exception
            AppendDimensionLog("[DIMPATTERN_UI][FAIL] " & ex.Message)
        End Try

        SetProgress(90, "Guardando log de acotación")
        Dim logPath As String = SaveLogNearDft(dftPath, "_dimpattern_recommended.txt", txtDimensionLog.Text, "[DIMPATTERN_UI][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
        SetProgress(100, If(successFinal, "Acotación terminada", "Acotación terminada con errores"))
        EndProgressOperation()
    End Sub


    Private Async Sub btnDeleteDraftDimensions_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dim_delete", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIM_DELETE", "borrar cotas")
        If dftPaths.Count = 0 Then
            Dim singlePath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)
            If String.IsNullOrWhiteSpace(singlePath) OrElse Not File.Exists(singlePath) Then
                Return
            End If
            dftPaths = New List(Of String) From {singlePath}
        Else
            AppendDimensionBatchHeader("DIM_DELETE", dftPaths)
            Dim preparedPaths As New List(Of String)(dftPaths.Count)
            For Each dftPath In dftPaths
                preparedPaths.Add(PrepareDimensionDftForSession(dftPath, AddressOf AppendDimensionLog))
            Next
            dftPaths = preparedPaths
        End If

        If Not ConfirmDeleteDimensions(dftPaths) Then
            AppendDimensionLog("[DIM_DELETE][CANCEL] Operación cancelada por usuario.")
            Return
        End If

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(dftPaths.Count)

        Dim lastSuccessfulDftPath As String = String.Empty
        Dim successCount As Integer = 0

        Try
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath As String = dftPaths(index)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Abriendo DFT para borrar cotas")
                AppendDimensionLog("[DIM_DELETE][START] " & currentDftPath)

                Dim deleteResult As DraftDimensionDeletionResult =
                    Await StaComInvoker.Run(Function() DeleteAllDimensionsFromDraft(currentDftPath)).ConfigureAwait(True)

                AppendDimensionLog("")
                AppendDimensionLog("[DIM_DELETE][SUMMARY]")
                AppendDimensionLog("DFT=" & currentDftPath)
                AppendDimensionLog("SheetsVisited=" & deleteResult.SheetsVisited.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DimensionsFound=" & deleteResult.DimensionsFound.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DimensionsDeleted=" & deleteResult.DimensionsDeleted.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Success=" & deleteResult.Success.ToString())
                If deleteResult.Errors.Count > 0 Then
                    For Each errorMessage As String In deleteResult.Errors
                        AppendDimensionLog("Error=" & errorMessage)
                    Next
                End If

                Dim logSegment As String = txtDimensionLog.Text.Substring(Math.Max(0, Math.Min(logStartIndex, txtDimensionLog.TextLength)))
                SaveLogNearDft(currentDftPath, "_delete_dimensions.txt", logSegment, "[DIM_DELETE][SAVE_LOG]")

                If deleteResult.Success Then
                    successCount += 1
                    lastSuccessfulDftPath = currentDftPath
                End If
            Next

            AppendDimensionLog("")
            AppendDimensionLog(String.Format(CultureInfo.InvariantCulture, "[DIM_DELETE][BATCH][SUMMARY] OK={0} TOTAL={1}", successCount, dftPaths.Count))
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            SetProgress(100, If(successCount = dftPaths.Count, "Borrado de cotas terminado", "Borrado de cotas con incidencias"))
        Catch ex As Exception
            AppendDimensionLog("[DIM_DELETE][FAIL] " & ex.Message)
            SetProgress(100, "Borrado de cotas con error")
            MessageBox.Show(Me, ex.Message, "Borrar cotas", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub


    Private Async Sub btnPassDimensionsToBlue_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dim_blue", AddressOf AppendDimensionLog)

        Dim dftPath As String = ResolveDirectDimensioningDftPath()
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIM_BLUE][WARN] Selecciona un DFT valido en ""DFT a acotar"".")
            Return
        End If

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(1)

        Try
            Dim logStartIndex As Integer = txtDimensionLog.TextLength
            BeginProgressItem(1, 1, dftPath, logStart:=False)
            SetProgress(15, "Abriendo DFT y pasando cotas a azul")
            AppendDimensionLog("[DIM_BLUE][START] " & dftPath)

            Dim colorResult As DraftDimensionBlueColorResult =
                Await StaComInvoker.Run(Function() ApplyBlueColorToAllDimensionsInDraft(dftPath)).ConfigureAwait(True)

            AppendDimensionLog("")
            AppendDimensionLog("[DIM_BLUE][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("SheetsVisited=" & colorResult.SheetsVisited.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimensionsFound=" & colorResult.DimensionsFound.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimensionsColored=" & colorResult.DimensionsColored.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimensionsSelected=" & colorResult.DimensionsSelected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimensionsFailed=" & colorResult.DimensionsFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Success=" & colorResult.Success.ToString())
            If colorResult.Errors.Count > 0 Then
                For Each errorMessage As String In colorResult.Errors
                    AppendDimensionLog("Error=" & errorMessage)
                Next
            End If

            Dim logSegment As String = txtDimensionLog.Text.Substring(Math.Max(0, Math.Min(logStartIndex, txtDimensionLog.TextLength)))
            SaveLogNearDft(dftPath, "_dimensions_blue.txt", logSegment, "[DIM_BLUE][SAVE_LOG]")

            If colorResult.Success Then
                OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
            End If

            SetProgress(100, If(colorResult.Success, "Cotas pasadas a azul", "Pasar cotas a azul con incidencias"))
        Catch ex As Exception
            AppendDimensionLog("[DIM_BLUE][FAIL] " & ex.Message)
            SetProgress(100, "Pasar cotas a azul con error")
            MessageBox.Show(Me, ex.Message, "Pasar cotas a Azul", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub


    Private Async Sub btnInsertAutomaticAxes_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("ejes_dft", AddressOf AppendDimensionLog)

        Dim dftPath As String = ResolveDirectDimensioningDftPath()
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[EJES_DFT][WARN] Selecciona un DFT valido en ""DFT a acotar"".")
            Return
        End If

        dftPath = PrepareDimensionDftForSession(dftPath, AddressOf AppendDimensionLog)

        SetCleanDimensioningButtonsEnabled(False)
        ResetProgress()
        BeginProgressOperation(1)

        Try
            Dim logStartIndex As Integer = txtDimensionLog.TextLength
            BeginProgressItem(1, 1, dftPath, logStart:=False)
            SetProgress(15, "Insertando ejes automáticos en DFT")
            AppendDimensionLog("[EJES_DFT][START] insertar ejes automáticos en DFT")
            AppendDimensionLog("[EJES_DFT][DFT] " & dftPath)

            Dim settings As New DftAutomaticAxesSettings With {
                .Mode = "apply",
                .CreateCenterMarks = True,
                .CreateCenterLines = False,
                .CreateAxialCenterLines = True,
                .ExcludeIsometric = True
            }

            Dim axesResult As DftAutomaticAxesResult =
                Await StaComInvoker.Run(Function()
                                            Dim engine As New DftAutomaticAxesEngine(AddressOf AppendDimensionLog)
                                            Return engine.Run(dftPath, settings)
                                        End Function).ConfigureAwait(True)

            AppendDimensionLog("")
            AppendDimensionLog("[EJES_DFT][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("LogPath=" & axesResult.LogPath)
            AppendDimensionLog("Success=" & axesResult.Success.ToString())
            For Each pair In axesResult.Summary
                AppendDimensionLog(pair.Key & "=" & Convert.ToString(pair.Value, CultureInfo.InvariantCulture))
            Next
            If axesResult.PendingSdk.Count > 0 Then
                For Each pending In axesResult.PendingSdk
                    AppendDimensionLog("PENDIENTE_SDK=" & pending)
                Next
            End If
            If axesResult.ComErrors.Count > 0 Then
                For Each comError In axesResult.ComErrors
                    AppendDimensionLog("COM_ERROR=" & comError)
                Next
            End If

            If axesResult.Success Then
                OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
            End If

            SetProgress(100, If(axesResult.Success, "Ejes automáticos terminados", "Ejes automáticos con incidencias"))
        Catch ex As Exception
            AppendDimensionLog("[EJES_DFT][FAIL] " & ex.Message)
            SetProgress(100, "Ejes automáticos con error")
            MessageBox.Show(Me, ex.Message, "Insertar ejes automáticos en DFT", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            EndProgressOperation()
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub


    Private Function ConfirmDeleteDimensions(dftPaths As IList(Of String)) As Boolean
        If dftPaths Is Nothing OrElse dftPaths.Count = 0 Then Return False

        Dim message As New StringBuilder()
        If dftPaths.Count = 1 Then
            message.AppendLine("Se van a borrar las cotas de todas las hojas del DFT:")
            message.AppendLine(dftPaths(0))
        Else
            message.AppendLine(String.Format(CultureInfo.InvariantCulture,
                                             "Se van a borrar las cotas de todas las hojas de {0} DFT:",
                                             dftPaths.Count))
            Dim previewCount As Integer = Math.Min(dftPaths.Count, 8)
            For i As Integer = 0 To previewCount - 1
                message.AppendLine(" - " & dftPaths(i))
            Next
            If dftPaths.Count > previewCount Then
                message.AppendLine(String.Format(CultureInfo.InvariantCulture,
                                                 " ... y {0} más",
                                                 dftPaths.Count - previewCount))
            End If
        End If
        message.AppendLine()
        message.Append("¿Deseas continuar?")

        Return MessageBox.Show(Me,
                               message.ToString(),
                               "Borrar cotas",
                               MessageBoxButtons.YesNo,
                               MessageBoxIcon.Warning,
                               MessageBoxDefaultButton.Button2) = DialogResult.Yes
    End Function

End Class
