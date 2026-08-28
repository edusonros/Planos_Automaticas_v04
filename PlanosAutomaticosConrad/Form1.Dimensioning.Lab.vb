Imports System.IO
Imports System.Globalization
Imports System.Linq
Imports System.Threading.Tasks
Imports PlanosAutomaticosConrad.DimensioningCore
Imports PlanosAutomaticosConrad.Phase1Dimensioning
Public Partial Class Form1
    Private Sub btnRunDimensioningV2_Click(sender As Object, e As EventArgs) Handles btnRunDimensioningV2.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimv2", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMV2", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMV2", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con Dimensioning V2")
                AppendDimensionLog("[DIMV2][START] " & currentDftPath)
                Dim batchLoggerV2 As New AppLogger(AddressOf AppendDimensionLog)
                Dim batchEngineV2 As New DimensioningV2ValidatedEngine(batchLoggerV2) With {
                    .AutoDimPragmaticVisibleFirst = True
                }

                Dim batchResultV2 As DimensionResult = batchEngineV2.AutoDimensionDraft(currentDftPath, openSolidEdgeVisible:=True)
                AppendDimensionSummary(batchResultV2)
                SaveDimensionOperationLog(currentDftPath, ExtractLogSegment(logStartIndex))
                If batchResultV2.Success OrElse batchResultV2.DimensionsCreated > 0 Then
                    lastSuccessfulDftPath = currentDftPath
                End If
            Next

            SetProgress(100, "Dimensioning V2 por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIM][V2][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMV2][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New DimensioningV2ValidatedEngine(logger) With {
            .AutoDimPragmaticVisibleFirst = True
        }

        Dim result As DimensionResult = engine.AutoDimensionDraft(dftPath, openSolidEdgeVisible:=True)
        AppendDimensionSummary(result)
        SaveDimensionOperationLog(dftPath, txtDimensionLog.Text)
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub


    Private Sub btnRunDimensioningV2Recovered_Click(sender As Object, e As EventArgs) Handles btnRunDimensioningV2Recovered.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimv2rec", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMV2REC", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMV2REC", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con V2 Recovered")
                AppendDimensionLog("[DIMV2REC][START] " & currentDftPath)
                Dim batchLoggerV2Rec As New AppLogger(AddressOf AppendDimensionLog)
                Dim batchEngineV2Rec As New AutoDimEngineV2Recovered(batchLoggerV2Rec)
                Dim batchResultV2Rec As AutoDimV2RecoveredResult = batchEngineV2Rec.AutoDimensionDraft(currentDftPath, openSolidEdgeVisible:=True)

                AppendDimensionLog("")
                AppendDimensionLog("[DIMV2REC][FINAL]")
                AppendDimensionLog("DFT=" & batchResultV2Rec.DftPath)
                AppendDimensionLog("ViewsVisited=" & batchResultV2Rec.ViewsVisited.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("ViewsUsed=" & batchResultV2Rec.ViewsUsed.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("ExteriorCreated=" & batchResultV2Rec.ExteriorCreated.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("HoleAuxCreated=" & batchResultV2Rec.HoleAuxCreated.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Created=" & batchResultV2Rec.Created.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Kept=" & batchResultV2Rec.Kept.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedWrongValue=" & batchResultV2Rec.RejectedWrongValue.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedComError=" & batchResultV2Rec.RejectedComError.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedNoDisplayData=" & batchResultV2Rec.RejectedNoDisplayData.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedNoKeyPoints=" & batchResultV2Rec.RejectedNoKeyPoints.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("RejectedInvalidGeometry=" & batchResultV2Rec.RejectedInvalidGeometry.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("DrivenButRelatedCountZero=" & batchResultV2Rec.DrivenButRelatedCountZero.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("AuxDrivenDimension=" & batchResultV2Rec.AuxDrivenDimension.ToString(CultureInfo.InvariantCulture))
                AppendDimensionLog("Success=" & batchResultV2Rec.Success.ToString())

                Dim batchLogPathV2Rec As String = SaveLogNearDft(currentDftPath, "_v2recovered.txt", ExtractLogSegment(logStartIndex), "[DIMV2REC][SAVE_LOG]")
                If batchResultV2Rec.Success OrElse batchResultV2Rec.Kept > 0 Then
                    lastSuccessfulDftPath = currentDftPath
                End If
            Next

            SetProgress(100, "V2 Recovered por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMV2REC][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMV2REC][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New AutoDimEngineV2Recovered(logger)
        Dim result As AutoDimV2RecoveredResult = engine.AutoDimensionDraft(dftPath, openSolidEdgeVisible:=True)

        AppendDimensionLog("")
        AppendDimensionLog("[DIMV2REC][FINAL]")
        AppendDimensionLog("DFT=" & result.DftPath)
        AppendDimensionLog("ViewsVisited=" & result.ViewsVisited.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsUsed=" & result.ViewsUsed.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExteriorCreated=" & result.ExteriorCreated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("HoleAuxCreated=" & result.HoleAuxCreated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Created=" & result.Created.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Kept=" & result.Kept.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedWrongValue=" & result.RejectedWrongValue.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedComError=" & result.RejectedComError.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedNoDisplayData=" & result.RejectedNoDisplayData.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedNoKeyPoints=" & result.RejectedNoKeyPoints.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RejectedInvalidGeometry=" & result.RejectedInvalidGeometry.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("DrivenButRelatedCountZero=" & result.DrivenButRelatedCountZero.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AuxDrivenDimension=" & result.AuxDrivenDimension.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Success=" & result.Success.ToString())

        Dim logPath As String = SaveLogNearDft(dftPath, "_v2recovered.txt", txtDimensionLog.Text, "[DIMV2REC][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub


    Private Sub btnRunDimCoreRecommended_Click(sender As Object, e As EventArgs) Handles btnRunDimCoreRecommended.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimcore", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMCORE_UI", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMCORE_UI", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con DimCore recomendado")
                AppendDimensionLog("[DIMCORE_UI][START] " & currentDftPath)
                Dim batchLoggerDimCore As New AppLogger(AddressOf AppendDimensionLog)

                Try
                    Dim batchEngineDimCore As New DimCoreRecommendedEngine(batchLoggerDimCore)
                    Dim batchResultDimCore As DimCoreResult = batchEngineDimCore.Run(currentDftPath)

                    AppendDimensionLog("")
                    AppendDimensionLog("[DIMCORE_UI][SUMMARY]")
                    AppendDimensionLog("DFT=" & currentDftPath)
                    AppendDimensionLog("ViewsEvaluated=" & batchResultDimCore.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsAccepted=" & batchResultDimCore.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsTried=" & batchResultDimCore.DimsTried.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsOk=" & batchResultDimCore.DimsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsKept=" & batchResultDimCore.DimsKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsFail=" & batchResultDimCore.DimsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ValuesOk=" & batchResultDimCore.ValuesOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsOk=" & batchResultDimCore.PlacementsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsFail=" & batchResultDimCore.PlacementsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Success=" & batchResultDimCore.Success.ToString())
                    AppendDimensionLog("Reason=" & batchResultDimCore.Reason)
                    If batchResultDimCore.Success OrElse batchResultDimCore.DimsKept > 0 Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Catch ex As Exception
                    AppendDimensionLog("[DIMCORE_UI][FAIL] " & ex.Message)
                End Try

                SaveLogNearDft(currentDftPath, "_dimcore_v3.txt", ExtractLogSegment(logStartIndex), "[DIMCORE_UI][SAVE_LOG]")
            Next

            SetProgress(100, "DimCore recomendado por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMCORE_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMCORE_UI][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)

        Try
            Dim engine As New DimCoreRecommendedEngine(logger)
            Dim result As DimCoreResult = engine.Run(dftPath)

            AppendDimensionLog("")
            AppendDimensionLog("[DIMCORE_UI][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("ViewsEvaluated=" & result.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsAccepted=" & result.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsTried=" & result.DimsTried.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsOk=" & result.DimsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsKept=" & result.DimsKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsFail=" & result.DimsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ValuesOk=" & result.ValuesOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsOk=" & result.PlacementsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsFail=" & result.PlacementsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Success=" & result.Success.ToString())
            AppendDimensionLog("Reason=" & result.Reason)
        Catch ex As Exception
            AppendDimensionLog("[DIMCORE_UI][FAIL] " & ex.Message)
        End Try

        Dim logPath As String = SaveLogNearDft(dftPath, "_dimcore_v3.txt", txtDimensionLog.Text, "[DIMCORE_UI][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub


    Private Sub btnRunDimCoreMultiWindow_Click(sender As Object, e As EventArgs) Handles btnRunDimCoreMultiWindow.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("dimcore_multi", AddressOf AppendDimensionLog)

        Dim dftPaths = GetSelectedDimensionDftPathsOrWarn("DIMCORE_MULTI_UI", "acotar")
        If dftPaths.Count > 0 Then
            AppendDimensionBatchHeader("DIMCORE_MULTI_UI", dftPaths)
            ResetProgress()
            BeginProgressOperation(dftPaths.Count)

            Dim lastSuccessfulDftPath As String = String.Empty
            For index As Integer = 0 To dftPaths.Count - 1
                Dim currentDftPath = PrepareDimensionDftForSession(dftPaths(index), AddressOf AppendDimensionLog)
                Dim logStartIndex As Integer = txtDimensionLog.TextLength

                BeginProgressItem(index + 1, dftPaths.Count, currentDftPath, logStart:=False)
                SetProgress(15, "Acotando DFT con DimCore multivista")
                AppendDimensionLog("[DIMCORE_MULTI_UI][START] " & currentDftPath)
                Dim batchLoggerDimCoreMulti As New AppLogger(AddressOf AppendDimensionLog)

                Try
                    Dim batchEngineDimCoreMulti As New DimCoreRecommendedEngine(batchLoggerDimCoreMulti)
                    Dim batchResultDimCoreMulti As DimCoreResult = batchEngineDimCoreMulti.Run(currentDftPath, DimCoreMode.MultiViewTotalsOnly)

                    AppendDimensionLog("")
                    AppendDimensionLog("[DIMCORE_MULTI_UI][SUMMARY]")
                    AppendDimensionLog("DFT=" & currentDftPath)
                    AppendDimensionLog("ViewsEvaluated=" & batchResultDimCoreMulti.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsAccepted=" & batchResultDimCoreMulti.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsSkippedIso=" & batchResultDimCoreMulti.ViewsSkippedIso.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsTried=" & batchResultDimCoreMulti.DimsTried.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsOk=" & batchResultDimCoreMulti.DimsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsKept=" & batchResultDimCoreMulti.DimsKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsRejected=" & batchResultDimCoreMulti.DimsRejected.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("DimsFail=" & batchResultDimCoreMulti.DimsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ValuesOk=" & batchResultDimCoreMulti.ValuesOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsOk=" & batchResultDimCoreMulti.PlacementsOk.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementsFail=" & batchResultDimCoreMulti.PlacementsFail.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("RefInvalid=" & batchResultDimCoreMulti.RefInvalid.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("CreationFailed=" & batchResultDimCoreMulti.CreationFailed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("PlacementFailed=" & batchResultDimCoreMulti.PlacementFailed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("NoSafeLane=" & batchResultDimCoreMulti.NoSafeLane.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AddLengthKept=" & batchResultDimCoreMulti.AddLengthKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AdboFallbackTried=" & batchResultDimCoreMulti.AdboFallbackTried.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AdboFallbackKept=" & batchResultDimCoreMulti.AdboFallbackKept.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("AdboFallbackRejected=" & batchResultDimCoreMulti.AdboFallbackRejected.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsSkippedNoReference=" & batchResultDimCoreMulti.ViewsSkippedNoReference.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("ViewsSkippedFallbackFailed=" & batchResultDimCoreMulti.ViewsSkippedFallbackFailed.ToString(CultureInfo.InvariantCulture))
                    AppendDimensionLog("Success=" & batchResultDimCoreMulti.Success.ToString())
                    AppendDimensionLog("Reason=" & batchResultDimCoreMulti.Reason)
                    If batchResultDimCoreMulti.Success OrElse batchResultDimCoreMulti.DimsKept > 0 Then
                        lastSuccessfulDftPath = currentDftPath
                    End If
                Catch ex As Exception
                    AppendDimensionLog("[DIMCORE_MULTI_UI][FAIL] " & ex.Message)
                End Try

                SaveLogNearDft(currentDftPath, "_dimcore_multiview_totals.txt", ExtractLogSegment(logStartIndex), "[DIMCORE_MULTI_UI][SAVE_LOG]")
            Next

            SetProgress(100, "DimCore multivista por lote terminado")
            OpenProcessedDraft(lastSuccessfulDftPath, AddressOf AppendDimensionLog)
            EndProgressOperation()
            Return
        End If

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[DIMCORE_MULTI_UI][WARN] Selecciona un DFT válido para acotar.")
            Return
        End If

        AppendDimensionLog("[DIMCORE_MULTI_UI][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)

        Try
            Dim engine As New DimCoreRecommendedEngine(logger)
            Dim result As DimCoreResult = engine.Run(dftPath, DimCoreMode.MultiViewTotalsOnly)

            AppendDimensionLog("")
            AppendDimensionLog("[DIMCORE_MULTI_UI][SUMMARY]")
            AppendDimensionLog("DFT=" & dftPath)
            AppendDimensionLog("ViewsEvaluated=" & result.ViewsEvaluated.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsAccepted=" & result.ViewsAccepted.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsSkippedIso=" & result.ViewsSkippedIso.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsTried=" & result.DimsTried.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsOk=" & result.DimsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsKept=" & result.DimsKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsRejected=" & result.DimsRejected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DimsFail=" & result.DimsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ValuesOk=" & result.ValuesOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsOk=" & result.PlacementsOk.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementsFail=" & result.PlacementsFail.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("RefInvalid=" & result.RefInvalid.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("CreationFailed=" & result.CreationFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("PlacementFailed=" & result.PlacementFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("NoSafeLane=" & result.NoSafeLane.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AddLengthKept=" & result.AddLengthKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AdboFallbackTried=" & result.AdboFallbackTried.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AdboFallbackKept=" & result.AdboFallbackKept.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("AdboFallbackRejected=" & result.AdboFallbackRejected.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsSkippedNoReference=" & result.ViewsSkippedNoReference.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("ViewsSkippedFallbackFailed=" & result.ViewsSkippedFallbackFailed.ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("Success=" & result.Success.ToString())
            AppendDimensionLog("Reason=" & result.Reason)
        Catch ex As Exception
            AppendDimensionLog("[DIMCORE_MULTI_UI][FAIL] " & ex.Message)
        End Try

        Dim logPath As String = SaveLogNearDft(dftPath, "_dimcore_multiview_totals.txt", txtDimensionLog.Text, "[DIMCORE_MULTI_UI][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub


    Private Sub btnRunAdboProbe_Click(sender As Object, e As EventArgs) Handles btnRunAdboProbe.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("adbo_probe", AddressOf AppendDimensionLog)

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[ADBO-PROBE][WARN] Selecciona un DFT valido para ejecutar la sonda.")
            Return
        End If

        AppendDimensionLog("[ADBO-PROBE][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New ADBOForensicProbeEngine(logger)
        Dim result As ADBOForensicProbeResult = engine.RunProbe(dftPath, openSolidEdgeVisible:=True)

        AppendDimensionLog("")
        AppendDimensionLog("[ADBO-PROBE][FINAL]")
        AppendDimensionLog("DFT=" & result.DftPath)
        AppendDimensionLog("ViewsVisited=" & result.ViewsVisited.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsUsable=" & result.ViewsUsable.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Lines=" & result.LinesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Circles=" & result.CirclesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Arcs=" & result.ArcsFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Attempts=" & result.PairAttempts.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Successes=" & result.PairSuccesses.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Success=" & result.Success.ToString())

        Dim probeLogPath As String = SaveLogNearDft(dftPath, "_adbo_probe.txt", txtDimensionLog.Text, "[ADBO-PROBE][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub



    Private Sub btnRunAnchorPointLab_Click(sender As Object, e As EventArgs) Handles btnRunAnchorPointLab.Click
        txtDimensionLog.Clear()
        BeginMasterOutputSession("anchor_lab", AddressOf AppendDimensionLog)

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[ANCHOR-LAB][WARN] Selecciona un DFT valido para ejecutar el laboratorio.")
            Return
        End If

        AppendDimensionLog("[ANCHOR-LAB][START] " & dftPath)
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim engine As New DimensionAnchorPointLabEngine(logger)
        Dim result As DimensionAnchorPointLabResult = engine.RunLab(dftPath, openSolidEdgeVisible:=True)

        AppendDimensionLog("")
        AppendDimensionLog("[ANCHOR-LAB][FINAL]")
        AppendDimensionLog("DFT=" & result.DftPath)
        AppendDimensionLog("SdkFound=" & result.SdkMethodsFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("SdkMissing=" & result.SdkMethodsMissing.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsVisited=" & result.ViewsVisited.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsWithGeometry=" & result.ViewsWithGeometry.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ViewsUsable=" & result.ViewsUsable.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("FramesValid=" & result.FramesValid.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("FramesInvalid=" & result.FramesInvalid.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExtractedLines=" & result.LinesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExtractedCircles=" & result.CirclesFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ExtractedArcs=" & result.ArcsFound.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("UsableLines=" & result.UsableLines.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("UsableCircles=" & result.UsableCircles.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("UsableArcs=" & result.UsableArcs.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AnchorPointsRaw=" & result.AnchorPointsRaw.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AnchorPointsUsable=" & result.AnchorPointsUsable.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("AnchorPoints=" & result.AnchorPointsGenerated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Attempts=" & result.TrialAttempts.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Created=" & result.TrialCreated.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("DisplayDataOK=" & result.TrialDisplayDataOk.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("RelatedCountPositive=" & result.TrialRelatedCountPositive.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("ConnectionVerified=" & result.TrialConnectionVerified.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Connected=" & result.TrialConnected.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("FloatingVisible=" & result.TrialFloatingVisible.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Deleted=" & result.TrialDeleted.ToString(CultureInfo.InvariantCulture))
        AppendDimensionLog("Success=" & result.Success.ToString())

        Dim labLogPath As String = SaveLogNearDft(dftPath, "_anchor_lab.txt", txtDimensionLog.Text, "[ANCHOR-LAB][SAVE_LOG]")
        OpenProcessedDraft(dftPath, AddressOf AppendDimensionLog)
    End Sub

    Private Async Sub btnRunSdkDimensionMethodLab_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("sdk_test", AddressOf AppendDimensionLog)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[SDKTEST][WARN] Selecciona un DFT valido para ejecutar el laboratorio.")
            Return
        End If

        AppendDimensionLog("[SDKTEST][UI] Lanzando laboratorio aislado de metodos SDK.")
        AppendDimensionLog("[SDKTEST][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        SetCleanDimensioningButtonsEnabled(False)

        Try
            Dim result = Await StaComInvoker.Run(Function() RunSdkDimensionMethodLabSuite()).ConfigureAwait(True)
            AppendDimensionLog("")
            AppendDimensionLog("[SDKTEST][FINAL]")
            AppendDimensionLog("OutputFolder=" & result.OutputFolder)
            AppendDimensionLog("Branch=" & result.GitBranch)
            AppendDimensionLog("GitRisk=" & result.GitRisk)
            AppendDimensionLog("DocsProcessed=" & result.Documents.Where(Function(d) d.Processed).Count().ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("DocsMissing=" & result.Documents.Where(Function(d) Not d.Exists).Count().ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("GlobalSummary=" & result.GlobalSummaryPath)

            Dim lastProcessedCopy = result.Documents.Where(Function(d) d.Processed AndAlso Not String.IsNullOrWhiteSpace(d.DftCopy)).
                Select(Function(d) d.DftCopy).LastOrDefault()
            OpenProcessedDraft(lastProcessedCopy, AddressOf AppendDimensionLog)
            If Not String.IsNullOrWhiteSpace(result.GlobalSummaryPath) AndAlso File.Exists(result.GlobalSummaryPath) Then
                OpenOutputLocation(result.GlobalSummaryPath, AddressOf AppendDimensionLog)
            ElseIf Not String.IsNullOrWhiteSpace(result.OutputFolder) AndAlso Directory.Exists(result.OutputFolder) Then
                OpenOutputLocation(result.OutputFolder, AddressOf AppendDimensionLog)
            End If
        Catch ex As Exception
            AppendDimensionLog("[SDKTEST][FAIL] " & ex.Message)
        Finally
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnRunPhase1DimensionMatrix_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("phase1_matrix", AddressOf AppendDimensionLog)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[PHASE1][WARN] Selecciona un DFT valido para ejecutar Matriz Fase 1.")
            Return
        End If

        AppendDimensionLog("[PHASE1][UI] Ejecutando motor Matriz Fase 1 (modo seguro, cotas azules).")
        AppendDimensionLog("[PHASE1][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        SetCleanDimensioningButtonsEnabled(False)

        Try
            AppendDimensionLog("[PHASE1][UI] Lanzando trabajo COM en hilo STA dedicado...")
            Dim result = Await Task.Run(
                Function() StaComInvoker.RunSynchronously(Function() RunPhase1DimensionMatrixSuite())).ConfigureAwait(True)
            AppendDimensionLog("")
            AppendDimensionLog("[PHASE1][FINAL] success=" & result.Success.ToString())
            For Each doc In result.Documents
                AppendDimensionLog("[PHASE1][DFT] original=" & If(doc.DftOriginal, doc.DftPath))
                AppendDimensionLog("  copy=" & doc.DftPath)
                AppendDimensionLog("  accepted=" & doc.DimensionsAccepted.ToString(CultureInfo.InvariantCulture) &
                                   " rejected=" & doc.DimensionsRejected.ToString(CultureInfo.InvariantCulture) &
                                   " blue=" & doc.DimensionsColoredBlue.ToString(CultureInfo.InvariantCulture) &
                                   " viewsExcluded=" & doc.ViewsExcluded.ToString(CultureInfo.InvariantCulture))
                Phase1DimensionFilterCatalog.LogRejectionSummary(New AppLogger(AddressOf AppendDimensionLog), doc.Attempts)
                If Not String.IsNullOrWhiteSpace(doc.ReportPath) Then
                    AppendDimensionLog("  report=" & doc.ReportPath)
                End If
            Next

            Dim firstReport = result.Documents.Select(Function(d) d.ReportPath).FirstOrDefault(Function(p) Not String.IsNullOrWhiteSpace(p) AndAlso File.Exists(p))
            Dim lastProcessedDft = result.Documents.Where(Function(d) d.Processed AndAlso Not String.IsNullOrWhiteSpace(d.DftPath)).
                Select(Function(d) d.DftPath).LastOrDefault()
            OpenProcessedDraft(lastProcessedDft, AddressOf AppendDimensionLog)
            If Not String.IsNullOrWhiteSpace(lastProcessedDft) AndAlso File.Exists(lastProcessedDft) Then
                Try
                    Dim reloadLogger As New AppLogger(AddressOf AppendDimensionLog)
                    Dim reloaded As DrawingMetadataInput = Nothing
                    Dim reloadOk As Boolean = Await StaComInvoker.Run(
                        Function() DrawingMetadataService.TryLoadMetadataFromDraftPath(lastProcessedDft, False, reloadLogger, reloaded))
                    If reloadOk AndAlso reloaded IsNot Nothing Then
                        ApplyMetadataToUi(reloaded)
                        SaveMetadataMemoryFromUi("phase1_matrix")
                        AppendDimensionLog("[PHASE1][METADATA][UI] Metadatos actualizados en la pestaña (L/H/D, PART LIST).")
                    Else
                        AppendDimensionLog("[PHASE1][METADATA][UI][WARN] No se pudieron recargar metadatos en la pestaña.")
                    End If
                Catch exReload As Exception
                    AppendDimensionLog("[PHASE1][METADATA][UI][WARN] " & exReload.Message)
                End Try
            End If
            If Not String.IsNullOrWhiteSpace(firstReport) Then
                OpenOutputLocation(firstReport, AddressOf AppendDimensionLog)
            End If
        Catch ex As Exception
            AppendDimensionLog("[PHASE1][FAIL] " & ex.Message)
        Finally
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub

    Private Async Sub btnRunIntersectionGeometryStudy_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("intersecciones", AddressOf AppendDimensionLog)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[INTERSECT][WARN] Selecciona un DFT valido para ejecutar el estudio geometrico.")
            Return
        End If

        AppendDimensionLog("[INTERSECT][UI] Lanzando estudio geometrico avanzado de DrawingViews.")
        AppendDimensionLog("[INTERSECT][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        SetCleanDimensioningButtonsEnabled(False)

        Try
            Dim result = Await StaComInvoker.Run(Function() RunIntersectionGeometryStudySuite()).ConfigureAwait(True)
            AppendDimensionLog("")
            AppendDimensionLog("[INTERSECT][FINAL]")
            AppendDimensionLog("OutputFolder=" & result.OutputFolder)
            AppendDimensionLog("Branch=" & result.BranchName)
            AppendDimensionLog("GitRisk=" & result.GitRisk)
            AppendDimensionLog("DftsReady=" & result.DftResults.Where(Function(d) d.Exists).Count().ToString(CultureInfo.InvariantCulture))
            AppendDimensionLog("GlobalSummary=" & result.GlobalSummaryPath)

            Dim lastProcessedCopy = result.DftResults.Where(Function(d) d IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(d.DftPath) AndAlso File.Exists(d.DftPath)).
                Select(Function(d) d.DftPath).LastOrDefault()
            OpenProcessedDraft(lastProcessedCopy, AddressOf AppendDimensionLog)
            If Not String.IsNullOrWhiteSpace(result.GlobalSummaryPath) AndAlso File.Exists(result.GlobalSummaryPath) Then
                OpenOutputLocation(result.GlobalSummaryPath, AddressOf AppendDimensionLog)
            ElseIf Not String.IsNullOrWhiteSpace(result.OutputFolder) AndAlso Directory.Exists(result.OutputFolder) Then
                OpenOutputLocation(result.OutputFolder, AddressOf AppendDimensionLog)
            End If
        Catch ex As Exception
            AppendDimensionLog("[INTERSECT][FAIL] " & ex.Message)
        Finally
            SetCleanDimensioningButtonsEnabled(True)
        End Try
    End Sub


    Private Async Sub btnRunDimensionAnchoringLab_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("anchor_enganche_lab", AddressOf AppendDimensionLog)

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            Using dialog As New OpenFileDialog()
                dialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
                dialog.CheckFileExists = True
                If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
                dftPath = dialog.FileName
            End Using
        End If
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[ANCHOR-LAB][WARN] Selecciona un DFT valido.")
            Return
        End If

        Dim sheetInput As String = Microsoft.VisualBasic.Interaction.InputBox(
            "Hoja de trabajo (sin plantillas A4/A3):" & Environment.NewLine &
            "- Numero = indice de hoja de trabajo (1 = primera con plano, p. ej. Hoja1)" & Environment.NewLine &
            "- O nombre exacto, p. ej. Hoja1",
            "LAB Enganche cotas", "1", -1, -1)
        If String.IsNullOrWhiteSpace(sheetInput) Then Return

        Dim sheetIndex As Integer = 1
        Dim sheetName As String = Nothing
        If Integer.TryParse(sheetInput.Trim(), sheetIndex) AndAlso sheetIndex >= 1 Then
            sheetName = Nothing
        Else
            sheetName = sheetInput.Trim()
            sheetIndex = 1
        End If

        Dim dimIndexText As String = Microsoft.VisualBasic.Interaction.InputBox(
            "Indice de cota en esa hoja (segun diagnostico DETACHED):", "LAB Enganche cotas", "5", -1, -1)
        If String.IsNullOrWhiteSpace(dimIndexText) Then Return
        Dim dimIndex As Integer = 2
        If Not Integer.TryParse(dimIndexText, dimIndex) OrElse dimIndex < 1 Then
            MessageBox.Show(Me, "Indice de cota invalido.", "LAB Enganche cotas", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim repairMode As DftDimensionAnchoringLabRepairMode = DftDimensionAnchoringLabRepairMode.None
        Dim modeAnswer = MessageBox.Show(Me,
            "Modo del laboratorio:" & Environment.NewLine & Environment.NewLine &
            "Si = Solo lectura (snapshot ANTES: GetKeyPoint, GetRelated, StatusOfDimension)" & Environment.NewLine &
            "No = Reparacion experimental (elige tipo en el siguiente paso)" & Environment.NewLine & Environment.NewLine &
            "El DFT NO se guardara automaticamente.",
            "LAB Enganche cotas",
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question)
        If modeAnswer = DialogResult.Cancel Then Return
        If modeAnswer = DialogResult.No Then
            Dim repairAnswer = MessageBox.Show(Me,
                "Tipo de reparacion experimental:" & Environment.NewLine & Environment.NewLine &
                "Si = Recrear cota con AddDistanceBetweenObjects (ADBO) — recomendado si GetRelated=Nothing" & Environment.NewLine &
                "No = SetKeyPoint + Reattach (ruta anterior)" & Environment.NewLine & Environment.NewLine &
                "Solo se aplica con MATCH_HIGH. No guardes el DFT para deshacer.",
                "LAB Enganche cotas — reparacion",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question)
            If repairAnswer = DialogResult.Cancel Then Return
            repairMode = If(repairAnswer = DialogResult.Yes,
                DftDimensionAnchoringLabRepairMode.AdboRecreate,
                DftDimensionAnchoringLabRepairMode.SetKeyPoint)
        End If

        If repairMode <> DftDimensionAnchoringLabRepairMode.None Then
            Dim repairLabel = If(repairMode = DftDimensionAnchoringLabRepairMode.AdboRecreate, "recreacion ADBO", "SetKeyPoint")
            Dim confirm = MessageBox.Show(Me,
                "Confirmas " & repairLabel & " en la cota " & dimIndex.ToString(CultureInfo.InvariantCulture) &
                " de la hoja " & If(String.IsNullOrWhiteSpace(sheetName), sheetIndex.ToString(CultureInfo.InvariantCulture), sheetName) & "?" & Environment.NewLine &
                "Solo se aplica si el candidato es MATCH_HIGH." & Environment.NewLine &
                If(repairMode = DftDimensionAnchoringLabRepairMode.AdboRecreate,
                    "Se creara una cota nueva; la original NO se borra automaticamente." & Environment.NewLine,
                    "") &
                "No guardes el DFT si quieres deshacer los cambios.",
                "Confirmar reparacion experimental",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning)
            If confirm <> DialogResult.Yes Then
                repairMode = DftDimensionAnchoringLabRepairMode.None
            End If
        End If

        Dim triggerButton As Button = TryCast(sender, Button)
        If triggerButton IsNot Nothing Then triggerButton.Enabled = False

        Dim options As New DftDimensionAnchoringLabOptions With {
            .DftPath = dftPath,
            .SheetIndex = sheetIndex,
            .SheetName = sheetName,
            .DimensionIndex = dimIndex,
            .RepairMode = repairMode
        }

        AppendDimensionLog("[ANCHOR-LAB][UI][START] " & dftPath &
                           If(String.IsNullOrWhiteSpace(sheetName), " hoja=" & sheetIndex.ToString(CultureInfo.InvariantCulture), " hojaNombre=" & sheetName) &
                           " cota=" & dimIndex.ToString(CultureInfo.InvariantCulture) &
                           " modo=" & repairMode.ToString())
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)

        Try
            Dim labResult As DftDimensionAnchoringLabResult = Await Task.Run(
                Function() DftDimensionAnchoringLabEngine.EstudiarEngancheCotasLaboratorio(options, logger))

            If labResult.Success Then
                AppendDimensionLog("[ANCHOR-LAB][UI][OK] Log: " & labResult.LogPath)
                Dim summary As String = "Laboratorio completado." & Environment.NewLine &
                    "Log: " & labResult.LogPath & Environment.NewLine &
                    "Modo: " & If(String.IsNullOrWhiteSpace(labResult.RepairMode), "solo lectura", labResult.RepairMode)
                If labResult.Before IsNot Nothing Then
                    summary &= Environment.NewLine & "ANTES: " & labResult.Before.PrimaryState & " / " & labResult.Before.StatusOfDimension
                End If
                If labResult.AfterOriginal IsNot Nothing Then
                    summary &= Environment.NewLine & "DESPUES original: " & labResult.AfterOriginal.PrimaryState & " / " & labResult.AfterOriginal.StatusOfDimension
                ElseIf labResult.After IsNot Nothing Then
                    summary &= Environment.NewLine & "DESPUES: " & labResult.After.PrimaryState & " / " & labResult.After.StatusOfDimension
                End If
                If labResult.AdboNewDimensionIndex > 0 Then
                    summary &= Environment.NewLine & "ADBO nueva cota indice=" & labResult.AdboNewDimensionIndex.ToString(CultureInfo.InvariantCulture) &
                        " ok=" & labResult.AdboRecreateSucceeded.ToString(CultureInfo.InvariantCulture)
                    If labResult.AfterAdbo IsNot Nothing Then
                        summary &= Environment.NewLine & "ADBO estado: " & labResult.AfterAdbo.PrimaryState & " / " & labResult.AfterAdbo.Value
                    End If
                End If
                If Not String.IsNullOrWhiteSpace(labResult.RepairSkippedReason) Then
                    summary &= Environment.NewLine & "Reparacion omitida: " & labResult.RepairSkippedReason
                End If
                MessageBox.Show(Me, summary, "LAB Enganche cotas", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Else
                AppendDimensionLog("[ANCHOR-LAB][UI][ERROR] Laboratorio sin exito.")
                For Each errMsg In labResult.ErrorMessages
                    AppendDimensionLog("[ANCHOR-LAB][UI][ERROR] " & errMsg)
                Next
                If Not String.IsNullOrWhiteSpace(labResult.LogPath) Then
                    AppendDimensionLog("[ANCHOR-LAB][UI][ERROR_LOG] " & labResult.LogPath)
                End If
                Dim errorText = String.Join(Environment.NewLine, labResult.ErrorMessages)
                If Not String.IsNullOrWhiteSpace(labResult.LogPath) Then
                    errorText &= Environment.NewLine & Environment.NewLine & "Log parcial: " & labResult.LogPath
                End If
                MessageBox.Show(Me,
                                "El laboratorio no termino correctamente." & Environment.NewLine & errorText,
                                "LAB Enganche cotas",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
            End If
        Catch ex As Exception
            AppendDimensionLog("[ANCHOR-LAB][UI][FAIL] " & ex.Message)
            MessageBox.Show(Me, ex.Message, "LAB Enganche cotas", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
        End Try
    End Sub


    Private Async Sub btnRunDimensionBaselineEnganche_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("baseline_enganche_cotas", AddressOf AppendDimensionLog)

        Dim baseDftPath As String = String.Empty
        Using baseDialog As New OpenFileDialog()
            baseDialog.Title = "Paso 1/2 — DFT base (ANTES de cambiar fuente)"
            baseDialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
            baseDialog.CheckFileExists = True
            Dim preset = ResolveDimensioningDftPath()
            If File.Exists(preset) Then
                baseDialog.InitialDirectory = Path.GetDirectoryName(preset)
                baseDialog.FileName = Path.GetFileName(preset)
            End If
            If baseDialog.ShowDialog(Me) <> DialogResult.OK Then Return
            baseDftPath = baseDialog.FileName
        End Using
        If String.IsNullOrWhiteSpace(baseDftPath) OrElse Not File.Exists(baseDftPath) Then
            AppendDimensionLog("[BASELINE][UI][WARN] DFT base no valido.")
            Return
        End If

        Dim triggerButton As Button = TryCast(sender, Button)
        If triggerButton IsNot Nothing Then triggerButton.Enabled = False

        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim exportResult As DftDimensionAnchoringBaselineExportResult = Nothing
        SetConfigurationProgress(5, "Exportando baseline de enganche (DFT base)...")
        AppendDimensionLog("[BASELINE][UI][EXPORT][START] " & baseDftPath)

        Try
            exportResult = Await Task.Run(
                Function() DftDimensionAnchoringBaselineEngine.ExportarEngancheBaselineDft(baseDftPath, logger))
        Catch ex As Exception
            AppendDimensionLog("[BASELINE][UI][EXPORT][FAIL] " & ex.Message)
            MessageBox.Show(Me, ex.Message, "Baseline enganche — export", MessageBoxButtons.OK, MessageBoxIcon.Error)
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
            Return
        End Try

        If exportResult Is Nothing OrElse Not exportResult.Success Then
            Dim exportErrors = If(exportResult?.ErrorMessages, New List(Of String)())
            AppendDimensionLog("[BASELINE][UI][EXPORT][ERROR] Export sin exito.")
            For Each errMsg In exportErrors
                AppendDimensionLog("[BASELINE][UI][EXPORT][ERROR] " & errMsg)
            Next
            MessageBox.Show(Me,
                "No se pudo exportar el baseline del DFT base." & Environment.NewLine &
                String.Join(Environment.NewLine, exportErrors),
                "Baseline enganche — export",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning)
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
            Return
        End If

        SetConfigurationProgress(40, "Baseline exportado — elige DFT cambiado")
        AppendDimensionLog("[BASELINE][UI][EXPORT][OK] entries=" & exportResult.EntriesExported.ToString(CultureInfo.InvariantCulture) &
                           " json=" & exportResult.BaselinePath)
        MessageBox.Show(Me,
            "Baseline exportado correctamente." & Environment.NewLine & Environment.NewLine &
            "Cotas guardadas: " & exportResult.EntriesExported.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
            "JSON: " & exportResult.BaselinePath & Environment.NewLine & Environment.NewLine &
            "Ahora selecciona el DFT DESPUES de cambiar la fuente.",
            "Baseline enganche — paso 1 completado",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information)

        Dim changedDftPath As String = String.Empty
        Using changedDialog As New OpenFileDialog()
            changedDialog.Title = "Paso 2/2 — DFT cambiado (DESPUES de cambiar fuente)"
            changedDialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
            changedDialog.CheckFileExists = True
            changedDialog.InitialDirectory = Path.GetDirectoryName(baseDftPath)
            changedDialog.FileName = Path.GetFileName(baseDftPath)
            If changedDialog.ShowDialog(Me) <> DialogResult.OK Then
                If triggerButton IsNot Nothing Then triggerButton.Enabled = True
                Return
            End If
            changedDftPath = changedDialog.FileName
        End Using
        If String.IsNullOrWhiteSpace(changedDftPath) OrElse Not File.Exists(changedDftPath) Then
            AppendDimensionLog("[BASELINE][UI][WARN] DFT cambiado no valido.")
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
            Return
        End If

        Dim adboAnswer = MessageBox.Show(Me,
            "Reconexion en: " & Path.GetFileName(changedDftPath) & Environment.NewLine & Environment.NewLine &
            "Si = Recrear cotas con AddDistanceBetweenObjects (ADBO) cuando match=MATCH_HIGH" & Environment.NewLine &
            "No = Solo diagnostico (matcher, sin crear cotas nuevas)" & Environment.NewLine & Environment.NewLine &
            "El DFT NO se guardara automaticamente. Las cotas originales NO se borran.",
            "Baseline enganche — modo reconexion",
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question)
        If adboAnswer = DialogResult.Cancel Then
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
            Return
        End If
        Dim applyAdbo = (adboAnswer = DialogResult.Yes)

        If applyAdbo Then
            Dim confirm = MessageBox.Show(Me,
                "Confirmas recreacion ADBO en cotas con MATCH_HIGH?" & Environment.NewLine &
                "DFT cambiado: " & changedDftPath & Environment.NewLine &
                "Baseline: " & exportResult.BaselinePath & Environment.NewLine & Environment.NewLine &
                "No guardes el DFT si quieres deshacer los cambios.",
                "Confirmar reconexion ADBO",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning)
            If confirm <> DialogResult.Yes Then
                applyAdbo = False
            End If
        End If

        Dim reconnectOptions As New DftDimensionAnchoringBaselineReconnectOptions With {
            .ChangedDftPath = changedDftPath,
            .BaselinePath = exportResult.BaselinePath,
            .ApplyAdboRecreate = applyAdbo
        }

        SetConfigurationProgress(55, "Reconectando cotas desde baseline...")
        AppendDimensionLog("[BASELINE][UI][RECONNECT][START] changed=" & changedDftPath & " adbo=" & applyAdbo.ToString(CultureInfo.InvariantCulture))

        Try
            Dim reconnectResult As DftDimensionAnchoringBaselineReconnectResult = Await Task.Run(
                Function() DftDimensionAnchoringBaselineEngine.ReconectarCotasDesdeBaselineDft(reconnectOptions, logger))

            If reconnectResult IsNot Nothing AndAlso reconnectResult.Success Then
                SetConfigurationProgress(100, "Reconexion baseline completada")
                Dim matchHigh = reconnectResult.Items.Where(Function(i) String.Equals(i.MatchClassification, "MATCH_HIGH", StringComparison.OrdinalIgnoreCase)).Count()
                Dim ambiguous = reconnectResult.Items.Where(Function(i) String.Equals(i.MatchClassification, "AMBIGUOUS", StringComparison.OrdinalIgnoreCase)).Count()
                Dim verified = reconnectResult.Items.Where(Function(i) i.VerifyVisualOk).Count()
                AppendDimensionLog("[BASELINE][UI][RECONNECT][OK] matched=" & reconnectResult.ItemsMatched.ToString(CultureInfo.InvariantCulture) &
                                   " needRepair=" & reconnectResult.ItemsNeedingRepair.ToString(CultureInfo.InvariantCulture) &
                                   " repaired=" & reconnectResult.ItemsRepaired.ToString(CultureInfo.InvariantCulture) &
                                   " MATCH_HIGH=" & matchHigh.ToString(CultureInfo.InvariantCulture) &
                                   " AMBIGUOUS=" & ambiguous.ToString(CultureInfo.InvariantCulture) &
                                   " verified=" & verified.ToString(CultureInfo.InvariantCulture) &
                                   " skipped=" & reconnectResult.ItemsSkipped.ToString(CultureInfo.InvariantCulture) &
                                   " log=" & reconnectResult.LogPath)
                Dim verifyLines = reconnectResult.Items.
                    Where(Function(i) i.AdboSucceeded AndAlso i.AdboNewDimensionIndex > 0).
                    Select(Function(i) "  cota orig=" & i.DimensionIndex.ToString(CultureInfo.InvariantCulture) &
                                       " nueva=" & i.AdboNewDimensionIndex.ToString(CultureInfo.InvariantCulture) &
                                       " visualOk=" & i.VerifyVisualOk.ToString(CultureInfo.InvariantCulture) &
                                       " selectSet=" & i.VerifySelectSet.ToString(CultureInfo.InvariantCulture))
                Dim verifyText = If(verifyLines.Any(), Environment.NewLine & "Verificacion ADBO:" & Environment.NewLine & String.Join(Environment.NewLine, verifyLines), "")
                MessageBox.Show(Me,
                    "Reconexion completada." & Environment.NewLine & Environment.NewLine &
                    "Emparejadas: " & reconnectResult.ItemsMatched.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                    "Necesitan reparacion: " & reconnectResult.ItemsNeedingRepair.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                    "MATCH_HIGH: " & matchHigh.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                    "AMBIGUOUS: " & ambiguous.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                    "Reparadas (ADBO): " & reconnectResult.ItemsRepaired.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                    "Verificadas OK: " & verified.ToString(CultureInfo.InvariantCulture) & Environment.NewLine &
                    "Omitidas: " & reconnectResult.ItemsSkipped.ToString(CultureInfo.InvariantCulture) &
                    verifyText & Environment.NewLine & Environment.NewLine &
                    "Log: " & reconnectResult.LogPath & Environment.NewLine & Environment.NewLine &
                    "El DFT no se ha guardado automaticamente.",
                    "Baseline enganche — reconexion",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information)
            Else
                SetConfigurationProgress(100, "Reconexion baseline con errores")
                Dim reconnectErrors = If(reconnectResult?.ErrorMessages, New List(Of String)())
                For Each errMsg In reconnectErrors
                    AppendDimensionLog("[BASELINE][UI][RECONNECT][ERROR] " & errMsg)
                Next
                MessageBox.Show(Me,
                    "La reconexion no termino correctamente." & Environment.NewLine &
                    String.Join(Environment.NewLine, reconnectErrors),
                    "Baseline enganche — reconexion",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning)
            End If
        Catch ex As Exception
            AppendDimensionLog("[BASELINE][UI][RECONNECT][FAIL] " & ex.Message)
            MessageBox.Show(Me, ex.Message, "Baseline enganche — reconexion", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
        End Try
    End Sub


    Private Async Sub btnVerifyDimensionEnganche_Click(sender As Object, e As EventArgs)
        txtDimensionLog.Clear()
        BeginMasterOutputSession("verify_enganche_cota", AddressOf AppendDimensionLog)

        Dim dftPath As String = PrepareDimensionDftForSession(ResolveDimensioningDftPath(), AddressOf AppendDimensionLog)
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            Using dialog As New OpenFileDialog()
                dialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
                dialog.CheckFileExists = True
                If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
                dftPath = dialog.FileName
            End Using
        End If
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            AppendDimensionLog("[ANCHOR-VERIFY][UI][WARN] DFT no valido.")
            Return
        End If

        Dim sheetInput As String = Microsoft.VisualBasic.Interaction.InputBox(
            "Hoja de trabajo (1 = primera con plano, p. ej. Hoja1):",
            "Verificar enganche cota", "1", -1, -1)
        If String.IsNullOrWhiteSpace(sheetInput) Then Return
        Dim sheetIndex As Integer = 1
        If Not Integer.TryParse(sheetInput.Trim(), sheetIndex) OrElse sheetIndex < 1 Then
            MessageBox.Show(Me, "Indice de hoja invalido.", "Verificar enganche", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim dimInput As String = Microsoft.VisualBasic.Interaction.InputBox(
            "Indice de cota a verificar (p. ej. 110 para cota nueva ADBO):",
            "Verificar enganche cota", "110", -1, -1)
        If String.IsNullOrWhiteSpace(dimInput) Then Return
        Dim dimIndex As Integer = 0
        If Not Integer.TryParse(dimInput.Trim(), dimIndex) OrElse dimIndex < 1 Then
            MessageBox.Show(Me, "Indice de cota invalido.", "Verificar enganche", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Dim triggerButton As Button = TryCast(sender, Button)
        If triggerButton IsNot Nothing Then triggerButton.Enabled = False
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        AppendDimensionLog("[ANCHOR-VERIFY][UI][START] " & dftPath & " hoja=" & sheetIndex.ToString(CultureInfo.InvariantCulture) &
                           " cota=" & dimIndex.ToString(CultureInfo.InvariantCulture))

        Try
            Dim verify = Await Task.Run(
                Function() DftDimensionAnchoringVerifyHelper.VerificarCotaEngancheDft(dftPath, sheetIndex, dimIndex, logger))

            Dim icon = If(verify IsNot Nothing AndAlso verify.VisualConnectionOk, MessageBoxIcon.Information, MessageBoxIcon.Warning)
            MessageBox.Show(Me,
                "Cota " & dimIndex.ToString(CultureInfo.InvariantCulture) & " en hoja " & sheetIndex.ToString(CultureInfo.InvariantCulture) & Environment.NewLine & Environment.NewLine &
                "Estado: " & If(verify?.PrimaryState, "?") & Environment.NewLine &
                "Related invalid: " & If(verify IsNot Nothing, verify.RelatedInvalid.ToString(), "?") & Environment.NewLine &
                "Range valid: " & If(verify IsNot Nothing, verify.RangeValid.ToString(), "?") & Environment.NewLine &
                "Valor: " & If(verify?.ValueText, "") & Environment.NewLine &
                "AddConnectedDimensionsToSelectSet: " & If(verify IsNot Nothing, verify.ConnectedSelectSet.ToString(), "?") & Environment.NewLine &
                "Conexion visual OK: " & If(verify IsNot Nothing, verify.VisualConnectionOk.ToString(), "?") & Environment.NewLine & Environment.NewLine &
                If(verify?.Detail, ""),
                "Verificar enganche cota",
                MessageBoxButtons.OK,
                icon)
        Catch ex As Exception
            AppendDimensionLog("[ANCHOR-VERIFY][UI][FAIL] " & ex.Message)
            MessageBox.Show(Me, ex.Message, "Verificar enganche cota", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
        End Try
    End Sub


    Private Async Sub btnAnalyzeDftDimensions_Click(sender As Object, e As EventArgs)
        Dim triggerButton As Button = TryCast(sender, Button)
        Dim dftPath As String = String.Empty
        Dim selected = GetSelectedDimensionDftPaths()
        If selected.Count > 0 Then dftPath = selected(0)

        Using dialog As New OpenFileDialog()
            dialog.Filter = "Draft (*.dft)|*.dft|Todos (*.*)|*.*"
            dialog.CheckFileExists = True
            If File.Exists(dftPath) Then
                dialog.InitialDirectory = Path.GetDirectoryName(dftPath)
                dialog.FileName = Path.GetFileName(dftPath)
            End If
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
            dftPath = dialog.FileName
        End Using

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return

        BeginMasterOutputSession("analisis_dft_dimensions", AddressOf AppendLog)
        SetConfigurationProgress(5, "Diagnosticando cotas desconectadas (solo lectura)...")
        AppendDimensionLog("[DETACHED][UI][START] " & dftPath)
        If triggerButton IsNot Nothing Then triggerButton.Enabled = False
        btnAnalyzeDftDimensions.Enabled = False

        Dim logger As New AppLogger(AddressOf AppendLog)
        Try
            Dim analysisResult As DftDimensionsAnalysisResult = Await Task.Run(
                Function() DftDimensionsAnalysisRunner.DiagnosticarCotasDesconectadasTrasCambioFuenteDft(dftPath, logger))

            If analysisResult.Success Then
                SetConfigurationProgress(100, "Diagnostico cotas desconectadas completado")
                AppendLog("[DETACHED][UI][OK] Log: " & analysisResult.LogPath)
                AppendDimensionLog("[DETACHED][UI][OK] Log: " & analysisResult.LogPath)
                AppendLog("[DETACHED][UI][SUMMARY] sheets=" & analysisResult.TotalSheets.ToString(CultureInfo.InvariantCulture) &
                          " views=" & analysisResult.TotalViews.ToString(CultureInfo.InvariantCulture) &
                          " dimensions=" & analysisResult.TotalDimensions.ToString(CultureInfo.InvariantCulture) &
                          " connectedOk=" & analysisResult.ConnectedOk.ToString(CultureInfo.InvariantCulture) &
                          " possiblyDetached=" & analysisResult.PossiblyDetached.ToString(CultureInfo.InvariantCulture) &
                          " matchHigh=" & analysisResult.CandidatesMatchHigh.ToString(CultureInfo.InvariantCulture) &
                          " ambiguous=" & analysisResult.CandidatesAmbiguous.ToString(CultureInfo.InvariantCulture))
                MessageBox.Show(Me,
                                "Diagnóstico completado (solo lectura)." & Environment.NewLine &
                                "Log generado en:" & Environment.NewLine &
                                analysisResult.LogPath,
                                "Diagnóstico cotas desconectadas",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information)
            Else
                SetConfigurationProgress(100, "Analisis DFT/dimensions con errores")
                AppendDimensionLog("[ANALYSIS][UI][ERROR] Analisis sin exito.")
                For Each errorMessage As String In analysisResult.ErrorMessages
                    AppendLog("[ANALYSIS][UI][ERROR] " & errorMessage)
                    AppendDimensionLog("[ANALYSIS][UI][ERROR] " & errorMessage)
                Next
                MessageBox.Show(Me,
                                "El análisis no terminó correctamente." & Environment.NewLine &
                                String.Join(Environment.NewLine, analysisResult.ErrorMessages),
                                "Análisis DFT y dimensions",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning)
            End If
        Catch ex As Exception
            AppendLog("[ANALYSIS][UI][FAIL] " & ex.Message)
            AppendDimensionLog("[ANALYSIS][UI][FAIL] " & ex.Message)
            SetConfigurationProgress(100, "Error en analisis DFT/dimensions")
            MessageBox.Show(Me, ex.Message, "Análisis DFT y dimensions", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            btnAnalyzeDftDimensions.Enabled = True
            If triggerButton IsNot Nothing Then triggerButton.Enabled = True
        End Try
    End Sub

End Class
