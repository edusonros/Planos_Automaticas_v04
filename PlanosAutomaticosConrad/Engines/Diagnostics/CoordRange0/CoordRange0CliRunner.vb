Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text

''' <summary>
''' Fase A2 experimental: diagnostica el sistema de coordenadas devuelto por Dimension.Range
''' sobre una COPIA de sesión del DFT.
''' Uso: PlanosAutomaticosConrad.exe --coord-range0 "ruta\pieza.dft"
''' No ejecuta Clean, Unified, Phase1 ni DimPattern.
''' </summary>
Public NotInheritable Class CoordRange0CliRunner
    Private Sub New()
    End Sub

    Public Shared Function TryHandleCommandLineArgs(args As String()) As Boolean
        If args Is Nothing OrElse args.Length < 2 Then Return False

        For index As Integer = 0 To args.Length - 2
            If Not String.Equals(args(index), "--coord-range0", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim dftPath As String = args(index + 1).Trim().Trim(""""c)
            If String.IsNullOrWhiteSpace(dftPath) Then
                Console.Error.WriteLine("[COORD_RANGE0][FAIL] Falta ruta DFT tras --coord-range0")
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
            Console.Error.WriteLine("[COORD_RANGE0][FAIL] DFT no encontrado: " & If(originalDftPath, "(vacio)"))
            Return 2
        End If

        Dim originalFull As String = Path.GetFullPath(originalDftPath)
        Dim sessionFolder As String = MasterOutputPathService.BeginSession("coord_range0")
        Dim logFilePath As String = Path.Combine(sessionFolder, "coord_range0_run.log")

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

        logger.Log("[COORD_RANGE0][START] session=" & sessionFolder)
        logger.Log("[COORD_RANGE0][SOURCE] " & originalFull)

        Dim baseName As String = Path.GetFileNameWithoutExtension(originalFull)
        Dim workPath As String = Path.Combine(sessionFolder, baseName & "_coord_range0.dft")

        Try
            File.Copy(originalFull, workPath, True)
            logger.Log("[COORD_RANGE0][COPY] " & workPath)
        Catch ex As Exception
            logger.Log("[COORD_RANGE0][FAIL] No se pudo copiar el DFT: " & ex.Message)
            Return 3
        End Try

        If String.Equals(Path.GetFullPath(workPath), originalFull, StringComparison.OrdinalIgnoreCase) Then
            logger.Log("[COORD_RANGE0][FAIL] La copia resolvio a la misma ruta que el original.")
            Return 3
        End If

        FileBackupBeforeModifyService.CreateBackupBeforeModify(workPath, Sub(m) logger.Log(m))

        Try
            StaComInvoker.RunSynchronously(
                Function()
                    CoordRange0Engine.RunOnCopy(workPath, originalFull, sessionFolder, logger)
                    Return True
                End Function)
        Catch ex As Exception
            logger.Log("[COORD_RANGE0][FAIL] " & ex.Message)
            If ex.InnerException IsNot Nothing Then logger.Log("[COORD_RANGE0][FAIL] inner=" & ex.InnerException.Message)
            Return 1
        End Try

        logger.Log("[COORD_RANGE0][OK] CSV=" & Path.Combine(sessionFolder, "coord_range0.csv"))
        logger.Log("[COORD_RANGE0][OK] SUMMARY=" & Path.Combine(sessionFolder, "coord_range0_summary.txt"))
        logger.Log("[COORD_RANGE0][OK] Carpeta=" & sessionFolder)
        Return 0
    End Function
End Class
