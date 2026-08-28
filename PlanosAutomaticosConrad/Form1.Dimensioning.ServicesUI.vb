Imports System.IO
Imports System.Globalization
Imports PlanosAutomaticosConrad.Phase1Dimensioning

Public Partial Class Form1
    Private Function ConfirmPostViewsPipeline(dftPath As String) As Boolean
        Dim fileLabel As String = If(String.IsNullOrWhiteSpace(dftPath), "(sin ruta)", Path.GetFileName(dftPath))
        Dim message As String =
            "Vistas creadas correctamente en:" & Environment.NewLine &
            fileLabel & Environment.NewLine & Environment.NewLine &
            "¿Continuar con el proceso completo?" & Environment.NewLine &
            "  • Acotación (Matriz Fase 1)" & Environment.NewLine &
            "  • Cajetín (datos de proyecto)" & Environment.NewLine & Environment.NewLine &
            "La PART LIST del plano no se modificará (usa «Aplicar cajetín y PART LIST» para cambiarla)."

        Return MessageBox.Show(Me, message, "Continuar después de vistas", MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes
    End Function

    ''' <summary>Tras vistas: Fase 1 + cajetín/datos proyecto. La PART LIST del DFT no se toca salvo aplicación explícita.</summary>
    Private Function TryRunPostViewsPipeline(dftPath As String,
                                           modelPath As String,
                                           log As Action(Of String),
                                           Optional batchMode As Boolean = False) As Boolean
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then Return False
        Dim writeLog As Action(Of String) = If(log, AddressOf AppendLog)

        If Not batchMode AndAlso Not ConfirmPostViewsPipeline(dftPath) Then
            writeLog("[POST_VIEWS][SKIP] Usuario eligió no continuar con acotación y metadatos.")
            Return False
        End If

        If batchMode Then
            writeLog("[POST_VIEWS][BATCH] Continuación automática (sin diálogo) para " & Path.GetFileName(dftPath))
        End If

        writeLog("[POST_VIEWS][START] Pipeline: vistas OK → Fase 1 + cajetín (PART LIST sin tocar)")
        writeLog("[POST_VIEWS][DFT] " & dftPath)

        SetSelectedDimensionDftPaths(New String() {dftPath})
        SyncMetadataDftPathFromWorkspace(dftPath)
        If Not String.IsNullOrWhiteSpace(modelPath) AndAlso File.Exists(modelPath) Then
            PrepareMetadataForBatchPiece(modelPath, dftPath)
        End If

        Dim workingPath As String = PrepareDimensionDftForSession(dftPath, writeLog)
        Dim metadataInput As DrawingMetadataInput = BuildCajetinMetadataFromUi()
        Dim projectSnapshot = GetProjectDataSnapshotFromUi()
        writeLog("[POST_VIEWS][PROJECT] pedido=" & projectSnapshot.Pedido &
                 " proyecto=" & projectSnapshot.Proyecto &
                 " autor=" & projectSnapshot.Autor)
        Dim fallbackModelPath As String = modelPath
        If String.IsNullOrWhiteSpace(fallbackModelPath) OrElse Not File.Exists(fallbackModelPath) Then
            fallbackModelPath = GetPreferredMetadataModelPath()
        End If

        Dim pipelineOk As Boolean = StaComInvoker.RunSynchronously(
            Function()
                Dim phaseLogger As New AppLogger(Sub(m) writeLog(m))
                Dim docResult = RunPhase1WithDraft(workingPath,
                    Function(draft)
                        writeLog("[POST_VIEWS][PHASE1] Iniciando Matriz Fase 1...")
                        Dim engine As New Phase1DimensionMatrixEngine(phaseLogger)
                        Return engine.Run(draft, workingPath)
                    End Function,
                    writeLog)

                If docResult Is Nothing OrElse Not docResult.Processed Then
                    writeLog("[POST_VIEWS][PHASE1][WARN] La acotación no finalizó correctamente.")
                    Return False
                End If

                writeLog("[POST_VIEWS][PHASE1][OK] accepted=" & docResult.DimensionsAccepted.ToString(CultureInfo.InvariantCulture) &
                         " rejected=" & docResult.DimensionsRejected.ToString(CultureInfo.InvariantCulture))

                writeLog("[POST_VIEWS][METADATA] Aplicando cajetín y datos de proyecto (PART LIST intacta)...")
                Dim metaLogger As New AppLogger(Sub(m) writeLog(m))
                Dim metaOk As Boolean = DrawingMetadataService.ApplyMetadataToDraftAndLinkedModel(
                    workingPath,
                    metadataInput,
                    fallbackModelPath,
                    False,
                    metaLogger,
                    applyPartList:=False)

                If metaOk Then
                    writeLog("[POST_VIEWS][METADATA][OK]")
                Else
                    writeLog("[POST_VIEWS][METADATA][WARN] Revisa el log de metadatos.")
                End If

                Return metaOk
            End Function)

        If pipelineOk Then
            RecoverSolidEdgeAfterAutomation(writeLog)
            Dim refreshed As DrawingMetadataInput = Nothing
            Dim reloadLogger As New AppLogger(Sub(m) writeLog(m))
            If DrawingMetadataService.TryLoadMetadataFromDraftPath(workingPath, False, reloadLogger, refreshed) AndAlso refreshed IsNot Nothing Then
                ApplyMetadataToUi(refreshed)
            End If
            SaveMetadataMemoryFromUi("post_views_pipeline", includePartList:=False)
            If Not batchMode Then
                OpenProcessedDraft(workingPath, writeLog)
            End If
            writeLog("[POST_VIEWS][OK] Pipeline completado.")
        Else
            writeLog("[POST_VIEWS][FAIL] Pipeline incompleto.")
        End If

        Return pipelineOk
    End Function

    Private Sub RecoverSolidEdgeAfterAutomation(Optional log As Action(Of String) = Nothing)
        Dim writeLog As Action(Of String) = If(log, AddressOf AppendLog)
        SolidEdgeUiPolicy.TryRecoverSolidEdgeFromRot(New AppLogger(Sub(m) writeLog(m)))
    End Sub

    Private Function FindOpenDraftDocument(app As SolidEdgeFramework.Application, dftPath As String) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(dftPath) Then Return Nothing
        Return SolidEdgeDraftOpener.FindOpenDraftDocument(app, Path.GetFullPath(dftPath), matchFileName:=True)
    End Function

    ' Moved to partial class: Dimensioning.Common
End Class
