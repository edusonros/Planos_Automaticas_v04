Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text

''' <summary>
''' Fase A3 experimental: matriz de contratos de Dimension.Range por familia de cota.
''' Uso: PlanosAutomaticosConrad.exe --coord-contract-matrix "ruta\pieza.dft"
''' Trabaja sobre una COPIA de sesión. No ejecuta Clean, Unified, Phase1 ni DimPattern.
''' </summary>
Public NotInheritable Class CoordinateContractMatrixCliRunner
    Private Sub New()
    End Sub

    Public Shared Function TryHandleCommandLineArgs(args As String()) As Boolean
        If args Is Nothing OrElse args.Length < 2 Then Return False

        For index As Integer = 0 To args.Length - 2
            If Not String.Equals(args(index), "--coord-contract-matrix", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim dftPath As String = args(index + 1).Trim().Trim(""""c)
            If String.IsNullOrWhiteSpace(dftPath) Then
                Console.Error.WriteLine("[COORD_CONTRACT][FAIL] Falta ruta DFT tras --coord-contract-matrix")
                Environment.ExitCode = 2
                Return True
            End If

            Environment.ExitCode = RunExperiment(dftPath)
            Return True
        Next

        Return False
    End Function

    Public Shared Function RunExperiment(originalDftPath As String) As Integer
        If String.IsNullOrWhiteSpace(originalDftPath) OrElse Not File.Exists(originalDftPath) Then
            Console.Error.WriteLine("[COORD_CONTRACT][FAIL] DFT no encontrado: " & If(originalDftPath, "(vacio)"))
            Return 2
        End If

        Dim originalFull As String = Path.GetFullPath(originalDftPath)
        Dim sessionFolder As String = MasterOutputPathService.BeginSession("coord_contract_matrix")
        Dim logFilePath As String = Path.Combine(sessionFolder, "coord_contract_matrix_run.log")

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

        logger.Log("[COORD_CONTRACT][START] session=" & sessionFolder)
        logger.Log("[COORD_CONTRACT][SOURCE] " & originalFull)

        Dim baseName As String = Path.GetFileNameWithoutExtension(originalFull)
        Dim workPath As String = Path.Combine(sessionFolder, baseName & "_coord_contract_matrix.dft")

        Try
            File.Copy(originalFull, workPath, True)
            logger.Log("[COORD_CONTRACT][COPY] " & workPath)
        Catch ex As Exception
            logger.Log("[COORD_CONTRACT][FAIL] No se pudo copiar el DFT: " & ex.Message)
            Return 3
        End Try

        If String.Equals(Path.GetFullPath(workPath), originalFull, StringComparison.OrdinalIgnoreCase) Then
            logger.Log("[COORD_CONTRACT][FAIL] La copia resolvio a la misma ruta que el original.")
            Return 3
        End If

        FileBackupBeforeModifyService.CreateBackupBeforeModify(workPath, Sub(m) logger.Log(m))

        Try
            StaComInvoker.RunSynchronously(
                Function()
                    CoordinateContractMatrixEngine.RunOnCopy(workPath, originalFull, sessionFolder, logger)
                    Return True
                End Function)
        Catch ex As Exception
            logger.Log("[COORD_CONTRACT][FAIL] " & ex.Message)
            If ex.InnerException IsNot Nothing Then logger.Log("[COORD_CONTRACT][FAIL] inner=" & ex.InnerException.Message)
            Return 1
        End Try

        logger.Log("[COORD_CONTRACT][OK] CSV=" & Path.Combine(sessionFolder, "coord_contract_matrix.csv"))
        logger.Log("[COORD_CONTRACT][OK] SUMMARY=" & Path.Combine(sessionFolder, "coord_contract_matrix_summary.txt"))
        logger.Log("[COORD_CONTRACT][OK] Carpeta=" & sessionFolder)
        Return 0
    End Function
End Class
