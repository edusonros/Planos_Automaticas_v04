Imports System.IO
Imports System.Globalization
Imports System.Linq
Imports SolidEdgeDraft
Imports PlanosAutomaticosConrad.GeometryStudy
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports PlanosAutomaticosConrad.Phase1Dimensioning

Public Partial Class Form1
    Private Function RunSdkDimensionMethodLabSuite() As SdkDimensionMethodSuiteResult
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            Throw New InvalidOperationException("Selecciona al menos un DFT valido antes de lanzar el laboratorio SDK.")
        End If

        Dim preparedPaths As New List(Of String)(dftPaths.Count)
        For Each dftPath In dftPaths
            preparedPaths.Add(PrepareDimensionDftForSession(dftPath, AddressOf AppendDimensionLog))
        Next

        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim runner As New SdkDimensionMethodTestRunner(logger)
        Return runner.RunConfiguredSuite(preparedPaths)
    End Function

    Private Function RunIntersectionGeometryStudySuite() As IntersectionStudySuiteResult
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            Throw New InvalidOperationException("Selecciona al menos un DFT valido antes de lanzar el estudio de intersecciones.")
        End If

        Dim preparedPaths As New List(Of String)(dftPaths.Count)
        For Each dftPath In dftPaths
            preparedPaths.Add(PrepareDimensionDftForSession(dftPath, AddressOf AppendDimensionLog))
        Next

        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        Dim runner As New DrawingViewIntersectionStudyRunner(logger)
        Return runner.RunConfiguredStudy(preparedPaths)
    End Function

    Private Function RunPhase1DimensionMatrixSuite() As Phase1DimensionMatrixRunResult
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            Throw New InvalidOperationException("Selecciona al menos un DFT valido antes de ejecutar Matriz Fase 1.")
        End If

        Dim suite As New Phase1DimensionMatrixRunResult()
        Dim logger As New AppLogger(AddressOf AppendDimensionLog)
        logger.Log("[PHASE1][START] Suite iniciada en hilo STA.")

        For Each dftPath In dftPaths
            logger.Log("[PHASE1][START] Origen=" & dftPath)
            Dim workPath As String = FileBackupBeforeModifyService.PrepareFileForModification(
                dftPath,
                Sub(message) logger.Log(message))
            logger.Log("[PHASE1][START] Trabajo in situ=" & workPath)

            Dim docResult = RunPhase1WithDraft(workPath,
                Function(draft)
                    logger.Log("[PHASE1][START] Motor Matriz Fase 1...")
                    Dim engine As New Phase1DimensionMatrixEngine(logger)
                    Dim result = engine.Run(draft, workPath)
                    result.DftOriginal = dftPath
                    result.SequenceNumber = -1
                    result.OutputFolder = MasterOutputPathService.GetSessionFolder()
                    result.ReportPath = Phase1DimensionMatrixReportWriter.WriteDocumentReport(result)
                    Return result
                End Function,
                Sub(message) logger.Log(message))
            suite.Documents.Add(docResult)
        Next

        suite.Success = suite.Documents.All(Function(d) d.Processed)
        Return suite
    End Function

    Private Function RunPhase1WithDraft(dftPath As String,
                                        work As Func(Of DraftDocument, Phase1DimensionDocumentResult),
                                        Optional log As Action(Of String) = Nothing) As Phase1DimensionDocumentResult
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        Dim writeLog As Action(Of String) =
            Sub(message)
                If log Is Nothing OrElse String.IsNullOrWhiteSpace(message) Then Return
                Try
                    log(message)
                Catch
                End Try
            End Sub

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim createdApp As Boolean = False
        Dim draft As DraftDocument = Nothing

        Try
            writeLog("[PHASE1][SE] Preparando DraftDocument...")
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                dftPath, app, draftObj, createdApp, writeLog, activate:=True, visible:=True, allowFileNameMatch:=False) Then
                Throw New InvalidOperationException("No se pudo abrir el DFT en Solid Edge: " & dftPath)
            End If

            draft = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento seleccionado no es DraftDocument.")
            writeLog("[PHASE1][SE] DraftDocument listo.")
            Return work(draft)
        Finally
            Try
                If draft IsNot Nothing Then draft.Activate()
            Catch
            End Try
            Try
                If createdApp AndAlso app IsNot Nothing Then CallByName(app, "Quit", CallType.Method)
            Catch
            End Try
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function
End Class
