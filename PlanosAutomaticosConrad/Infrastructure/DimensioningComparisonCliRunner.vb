Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text
Imports PlanosAutomaticosConrad.Phase1Dimensioning
Imports SolidEdgeDraft

''' <summary>
''' Ejecuta Phase1 sobre una copia de un DFT (sin UI).
''' Uso: PlanosAutomaticosConrad.exe --compare-dimensioning "ruta\pieza.dft"
''' </summary>
Public NotInheritable Class DimensioningComparisonCliRunner
    Private Sub New()
    End Sub

    Public Shared Function TryHandleCommandLineArgs(args As String()) As Boolean
        If args Is Nothing OrElse args.Length < 2 Then Return False

        For index As Integer = 0 To args.Length - 2
            If Not String.Equals(args(index), "--compare-dimensioning", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim dftPath As String = args(index + 1).Trim().Trim(""""c)
            If String.IsNullOrWhiteSpace(dftPath) Then
                Console.Error.WriteLine("[COMPARE][FAIL] Falta ruta DFT tras --compare-dimensioning")
                Environment.ExitCode = 2
                Return True
            End If

            Dim exitCode As Integer = RunComparison(dftPath)
            Environment.ExitCode = exitCode
            Return True
        Next

        Return False
    End Function

    Public Shared Function RunComparison(originalDftPath As String) As Integer
        If String.IsNullOrWhiteSpace(originalDftPath) OrElse Not File.Exists(originalDftPath) Then
            Console.Error.WriteLine("[COMPARE][FAIL] DFT no encontrado: " & If(originalDftPath, "(vacio)"))
            Return 2
        End If

        Dim sessionFolder As String = MasterOutputPathService.BeginSession("compare_dimensioning")
        Dim logFilePath As String = Path.Combine(sessionFolder, "compare_dimensioning_run.log")
        Dim logBuffer As New StringBuilder()

        Dim logger As New AppLogger(
            Sub(message As String)
                If String.IsNullOrWhiteSpace(message) Then Return
                Dim line As String = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) & " " & message
                Console.WriteLine(line)
                logBuffer.AppendLine(line)
                Try
                    File.AppendAllText(logFilePath, line & Environment.NewLine, Encoding.UTF8)
                Catch
                End Try
            End Sub)

        logger.Log("[COMPARE][START] session=" & sessionFolder)
        logger.Log("[COMPARE][SOURCE] " & originalDftPath)

        Dim baseName As String = Path.GetFileNameWithoutExtension(originalDftPath)
        Dim phase1Path As String = Path.Combine(sessionFolder, baseName & "_phase1.dft")

        Try
            File.Copy(originalDftPath, phase1Path, True)
            logger.Log("[COMPARE][COPY] phase1=" & phase1Path)
        Catch ex As Exception
            logger.Log("[COMPARE][FAIL] No se pudieron crear copias: " & ex.Message)
            Return 3
        End Try

        Try
            StaComInvoker.RunSynchronously(
                Function()
                    RunPhase1OnCopy(phase1Path, originalDftPath, logger)
                    Return True
                End Function)

            logger.Log("[COMPARE][OK] CSV=" & Path.Combine(sessionFolder, "dimensioning_comparison_metrics.csv"))
            logger.Log("[COMPARE][OK] Carpeta=" & sessionFolder)
            Return 0
        Catch ex As Exception
            logger.Log("[COMPARE][FAIL] " & ex.Message)
            If ex.InnerException IsNot Nothing Then logger.Log("[COMPARE][FAIL] inner=" & ex.InnerException.Message)
            Return 1
        End Try
    End Function

    Private Shared Sub RunPhase1OnCopy(workPath As String, originalPath As String, logger As AppLogger)
        logger.Log("[COMPARE][PHASE1][START] " & workPath)
        FileBackupBeforeModifyService.CreateBackupBeforeModify(workPath, Sub(m) logger.Log(m))

        Dim docResult As Phase1DimensionDocumentResult = OpenDraftAndRun(
            workPath,
            Function(draft)
                Dim engine As New Phase1DimensionMatrixEngine(logger)
                Dim result = engine.Run(draft, workPath)
                result.DftOriginal = originalPath
                result.OutputFolder = MasterOutputPathService.GetSessionFolder()
                result.ReportPath = Phase1DimensionMatrixReportWriter.WriteDocumentReport(result)
                Return result
            End Function,
            Sub(m) logger.Log(m))

        logger.Log("[COMPARE][PHASE1][END] accepted=" & docResult.DimensionsAccepted.ToString(CultureInfo.InvariantCulture) &
                   " rejected=" & docResult.DimensionsRejected.ToString(CultureInfo.InvariantCulture) &
                   " report=" & If(docResult.ReportPath, ""))
        If Not String.IsNullOrWhiteSpace(docResult.ComparableMetricsReportPath) Then
            logger.Log("[COMPARE][PHASE1][CSV] " & docResult.ComparableMetricsReportPath)
        End If
    End Sub

    Private Shared Function OpenDraftAndRun(Of T)(dftPath As String,
                                                  work As Func(Of DraftDocument, T),
                                                  log As Action(Of String)) As T
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Dim createdApp As Boolean = False

        Try
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                dftPath, app, draftObj, createdApp, log, activate:=True, visible:=True, allowFileNameMatch:=False) Then
                Throw New InvalidOperationException("No se pudo abrir el DFT en Solid Edge: " & dftPath)
            End If

            Dim draft As DraftDocument = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento no es DraftDocument.")
            Return work(draft)
        Finally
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
