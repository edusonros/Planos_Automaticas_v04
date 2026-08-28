Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text

''' <summary>
''' Comparador DFT 00 vs 01 sin UI.
''' Uso:
'''   PlanosAutomaticosConrad.exe --compare-dft-00-01 "ruta\archivo_00.dft" "ruta\archivo_01.dft"
'''   PlanosAutomaticosConrad.exe --experimental-dft-00-01 "ruta\archivo_00.dft" "ruta\archivo_01.dft"
''' </summary>
Public NotInheritable Class Dft00Vs01ComparatorCliRunner
    Private Sub New()
    End Sub

    Public Shared Function TryHandleCommandLineArgs(args As String()) As Boolean
        If args Is Nothing Then Return False
        If TryHandleCompareArgs(args) Then Return True
        If TryHandleExperimentalArgs(args) Then Return True
        If TryHandleAnalyzeDftArgs(args) Then Return True
        Return False
    End Function

    Private Shared Function TryHandleCompareArgs(args As String()) As Boolean
        If args.Length < 3 Then Return False

        For index As Integer = 0 To args.Length - 3
            If Not String.Equals(args(index), "--compare-dft-00-01", StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim dft00 As String = args(index + 1).Trim().Trim(""""c)
            Dim dft01 As String = args(index + 2).Trim().Trim(""""c)
            Environment.ExitCode = RunComparison(dft00, dft01)
            Return True
        Next

        Return False
    End Function

    Private Shared Function TryHandleExperimentalArgs(args As String()) As Boolean
        If args.Length < 3 Then Return False

        For index As Integer = 0 To args.Length - 3
            If Not String.Equals(args(index), "--experimental-dft-00-01", StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim dft00 As String = args(index + 1).Trim().Trim(""""c)
            Dim dft01 As String = args(index + 2).Trim().Trim(""""c)
            Environment.ExitCode = RunExperimental(dft00, dft01)
            Return True
        Next

        Return False
    End Function

    Private Shared Function TryHandleAnalyzeDftArgs(args As String()) As Boolean
        If args.Length < 2 Then Return False

        For index As Integer = 0 To args.Length - 2
            If Not String.Equals(args(index), "--analyze-dft", StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim dftPath As String = args(index + 1).Trim().Trim(""""c)
            Environment.ExitCode = RunAnalyzeDft(dftPath)
            Return True
        Next

        Return False
    End Function

    Public Shared Function RunComparison(dftPath00 As String, dftPath01 As String) As Integer
        If String.IsNullOrWhiteSpace(dftPath00) OrElse Not File.Exists(dftPath00) Then
            Console.Error.WriteLine("[DFT][COMPARE][FAIL] DFT 00 no encontrado: " & If(dftPath00, "(vacio)"))
            Return 2
        End If
        If String.IsNullOrWhiteSpace(dftPath01) OrElse Not File.Exists(dftPath01) Then
            Console.Error.WriteLine("[DFT][COMPARE][FAIL] DFT 01 no encontrado: " & If(dftPath01, "(vacio)"))
            Return 2
        End If

        Dim sessionFolder As String = MasterOutputPathService.BeginSession("comparar_dft_00_01")
        Dim logFilePath As String = Path.Combine(sessionFolder, "comparar_dft_00_01_run.log")
        Dim logger As New AppLogger(
            Sub(message As String)
                If String.IsNullOrWhiteSpace(message) Then Return
                Dim line As String = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) & " " & message
                Console.WriteLine(line)
                Try
                    File.AppendAllText(logFilePath, line & Environment.NewLine, Encoding.UTF8)
                Catch
                End Try
            End Sub)

        logger.Log("[DFT][COMPARE][START] session=" & sessionFolder)
        logger.Log("[DFT][COMPARE][00] " & dftPath00)
        logger.Log("[DFT][COMPARE][01] " & dftPath01)

        Dim resultPath As String = String.Empty
        Try
            StaComInvoker.RunSynchronously(
                Function()
                    resultPath = Dft00Vs01ComparatorEngine.CompareReadOnly(dftPath00, dftPath01, logger, sessionFolder)
                    Return True
                End Function)
        Catch ex As Exception
            logger.Log("[DFT][COMPARE][FAIL] " & ex.Message)
            Return 3
        End Try

        If String.IsNullOrWhiteSpace(resultPath) OrElse Not File.Exists(resultPath) Then
            logger.Log("[DFT][COMPARE][FAIL] No se genero el log comparativo.")
            Return 3
        End If

        logger.Log("[DFT][COMPARE][DONE] " & resultPath)
        Return 0
    End Function

    Public Shared Function RunExperimental(dftPath00 As String, dftPath01 As String) As Integer
        If String.IsNullOrWhiteSpace(dftPath00) OrElse Not File.Exists(dftPath00) Then
            Console.Error.WriteLine("[DFT][EXP][FAIL] DFT 00 no encontrado: " & If(dftPath00, "(vacio)"))
            Return 2
        End If
        If String.IsNullOrWhiteSpace(dftPath01) OrElse Not File.Exists(dftPath01) Then
            Console.Error.WriteLine("[DFT][EXP][FAIL] DFT 01 no encontrado: " & If(dftPath01, "(vacio)"))
            Return 2
        End If

        Dim sessionFolder As String = MasterOutputPathService.BeginSession("experimental_dft_00_01")
        Dim logFilePath As String = Path.Combine(sessionFolder, "experimental_dft_00_01_run.log")
        Dim logger As New AppLogger(
            Sub(message As String)
                If String.IsNullOrWhiteSpace(message) Then Return
                Dim line As String = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) & " " & message
                Console.WriteLine(line)
                Try
                    File.AppendAllText(logFilePath, line & Environment.NewLine, Encoding.UTF8)
                Catch
                End Try
            End Sub)

        logger.Log("[DFT][EXP][START] session=" & sessionFolder)
        logger.Log("[DFT][EXP][00] " & dftPath00)
        logger.Log("[DFT][EXP][01] " & dftPath01)

        Dim compareRun As DftCompareRunResult = Nothing
        Dim expResult As DftFabricationExperimentalResult = Nothing
        Try
            StaComInvoker.RunSynchronously(
                Function()
                    compareRun = Dft00Vs01ComparatorEngine.CompareReadOnlyDetailed(dftPath00, dftPath01, logger, sessionFolder)
                    If compareRun Is Nothing OrElse compareRun.Plan Is Nothing Then Return True

                    Dim settings As New DftFabricationExperimentalSettings With {
                        .Enabled = True,
                        .MaxElements = 10,
                        .CreateCenterLines = True,
                        .CreateFullCenterLineChain = True,
                        .CreateDimension150BetweenCenterLines = True,
                        .CreateDimension60 = True,
                        .CreateDimension10 = False,
                        .CreateDimension760 = False,
                        .AdjustCenterLineEndpoints = False,
                        .AdjustDimensionKeyPoints = False,
                        .UseShortCenterLineSegments = True,
                        .DeleteFailedDimensions = True,
                        .UseCleanOutputSuffix = True
                    }
                    expResult = DftFabricationExperimentalEngine.RunOnCopy(
                        compareRun.DftPath00,
                        compareRun.Plan,
                        logger,
                        settings,
                        sessionFolder)
                    Return True
                End Function)
        Catch ex As Exception
            logger.Log("[DFT][EXP][FAIL] " & ex.Message)
            Return 3
        End Try

        If compareRun Is Nothing OrElse String.IsNullOrWhiteSpace(compareRun.CompareLogPath) Then
            logger.Log("[DFT][EXP][FAIL] No se genero el comparativo/plan.")
            Return 3
        End If

        If expResult Is Nothing OrElse String.IsNullOrWhiteSpace(expResult.LogPath) Then
            logger.Log("[DFT][EXP][FAIL] No se genero el log experimental.")
            Return 3
        End If

        logger.Log("[DFT][EXP][DONE] comparativa=" & compareRun.CompareLogPath)
        logger.Log("[DFT][EXP][DONE] plan=" & compareRun.PlanLogPath)
        logger.Log("[DFT][EXP][DONE] experimental=" & expResult.LogPath)
        If Not String.IsNullOrWhiteSpace(expResult.WorkingCopyPath) Then
            logger.Log("[DFT][EXP][COPY] " & expResult.WorkingCopyPath)
        End If
        Return 0
    End Function

    Public Shared Function RunPlanOnly(dftPath00 As String, dftPath01 As String) As Integer
        Return RunComparison(dftPath00, dftPath01)
    End Function

    Public Shared Function RunAnalyzeDft(dftPath As String) As Integer
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            Console.Error.WriteLine("[DFT][AUDIT][FAIL] DFT no encontrado: " & If(dftPath, "(vacio)"))
            Return 2
        End If

        Dim sessionFolder As String = MasterOutputPathService.BeginSession("analizar_dft")
        Dim logger As New AppLogger(
            Sub(message As String)
                If String.IsNullOrWhiteSpace(message) Then Return
                Console.WriteLine(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) & " " & message)
            End Sub)

        logger.Log("[DFT][AUDIT][START] session=" & sessionFolder)
        logger.Log("[DFT][AUDIT][SOURCE] " & dftPath)

        Dim ok As Boolean = False
        Try
            StaComInvoker.RunSynchronously(
                Function()
                    ok = DftAuditService.AnalyzeDft(dftPath, logger, keepSolidEdgeVisible:=True, sessionFolder)
                    Return True
                End Function)
        Catch ex As Exception
            logger.Log("[DFT][AUDIT][FAIL] " & ex.Message)
            Return 3
        End Try

        If Not ok Then Return 3
        logger.Log("[DFT][AUDIT][DONE] Revisa audit_*.txt y geometry_*.txt en: " & sessionFolder)
        Return 0
    End Function
End Class
