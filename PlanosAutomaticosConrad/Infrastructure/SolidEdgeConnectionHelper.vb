Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Threading

''' <summary>
''' Conexion a Solid Edge evitando bloqueos de ROT y errores RCW entre hilos.
''' El objeto Application solo se obtiene/crea en el hilo STA que lo usara despues.
''' </summary>
Public NotInheritable Class SolidEdgeConnectionHelper
    Private Const DefaultRotTimeoutMs As Integer = 8000
    Private Const DefaultCreateTimeoutMs As Integer = 120000

    Private Sub New()
    End Sub

    ''' <summary>
    ''' Conecta con Solid Edge en el hilo STA actual.
    ''' El subhilo de sondeo ROT no devuelve el objeto COM (evita RCW separado).
    ''' </summary>
    Public Shared Function TryAcquireApplicationOnCurrentThread(showVisible As Boolean,
                                                              logger As AppLogger,
                                                              ByRef createdByUs As Boolean,
                                                              Optional uiPump As Action = Nothing,
                                                              Optional rotTimeoutMs As Integer = DefaultRotTimeoutMs,
                                                              Optional createTimeoutMs As Integer = DefaultCreateTimeoutMs) As Object
        createdByUs = False
        If Thread.CurrentThread.GetApartmentState() <> ApartmentState.STA Then
            logger?.Error("[ASM][SE][FAIL] Se requiere hilo STA para COM de Solid Edge.")
            Return Nothing
        End If

        logger?.Log("[ASM][SE][CONNECT][TRY] Sondeo ROT timeoutMs=" &
                    rotTimeoutMs.ToString(CultureInfo.InvariantCulture))

        Dim app As Object = Nothing
        If TryProbeRotAvailableWithTimeout(rotTimeoutMs, uiPump) Then
            logger?.Log("[ASM][SE][CONNECT][TRY] GetActiveObject (hilo actual)")
            app = TryGetActiveObjectOnCurrentThread(logger)
            If app IsNot Nothing Then
                logger?.Log("[ASM][SE][ACTIVE_OBJECT_OK]")
                ApplyStartupOptions(app, showVisible, logger, createdByUs:=False)
                Return app
            End If
        Else
            logger?.Warn("[ASM][SE][ACTIVE_OBJECT_TIMEOUT] Solid Edge no respondio por ROT en " &
                         rotTimeoutMs.ToString(CultureInfo.InvariantCulture) & " ms.")
        End If

        logger?.Log("[ASM][SE][CONNECT][TRY] CreateInstance (hilo actual)")

        Dim createError As String = Nothing
        app = TryCreateInstanceOnCurrentThread(logger, createError)
        If app Is Nothing Then
            logger?.Error("[ASM][SE][CREATE_INSTANCE_FAIL] " & If(createError, "sin detalle"))
            Return Nothing
        End If

        createdByUs = True
        logger?.Log("[ASM][SE][CREATE_INSTANCE_OK]")
        ApplyStartupOptions(app, showVisible, logger, createdByUs:=True)
        Return app
    End Function

    Public Shared Function TryAcquireApplication(showVisible As Boolean,
                                                 logger As AppLogger,
                                                 ByRef createdByUs As Boolean,
                                                 Optional uiPump As Action = Nothing,
                                                 Optional rotTimeoutMs As Integer = DefaultRotTimeoutMs,
                                                 Optional createTimeoutMs As Integer = DefaultCreateTimeoutMs) As Object
        Return TryAcquireApplicationOnCurrentThread(showVisible, logger, createdByUs, uiPump, rotTimeoutMs, createTimeoutMs)
    End Function

    Public Shared Function IsNetworkPath(filePath As String) As Boolean
        If String.IsNullOrWhiteSpace(filePath) Then Return False
        Dim normalized As String = filePath.Trim()
        Return normalized.StartsWith("\\", StringComparison.Ordinal)
    End Function

    Public Shared Function IsProbablyRemotePath(filePath As String) As Boolean
        If IsNetworkPath(filePath) Then Return True
        If String.IsNullOrWhiteSpace(filePath) Then Return False
        Dim root As String = Path.GetPathRoot(filePath.Trim())
        If String.IsNullOrWhiteSpace(root) OrElse root.Length < 2 Then Return False
        Dim letter As Char = Char.ToUpperInvariant(root(0))
        Return letter >= "H"c AndAlso letter <= "Z"c AndAlso letter <> "C"c
    End Function

    ''' <summary>Ejecuta trabajo COM en un hilo STA dedicado mientras la UI hace pump.</summary>
    Public Shared Function RunOnStaThread(Of T)(work As Func(Of T), Optional uiPump As Action = Nothing) As T
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        Dim result As T = Nothing
        Dim workerError As Exception = Nothing
        Dim thread As New Thread(
            Sub()
                Try
                    result = work()
                Catch ex As Exception
                    workerError = ex
                End Try
            End Sub)

        thread.SetApartmentState(ApartmentState.STA)
        thread.IsBackground = True
        thread.Name = "AssemblyComWorker"
        thread.Start()

        While thread.IsAlive
            ' No llamar DoEvents/uiPump aqui: Solid Edge COM en el worker y reentrada UI provocan AccessViolation.
            Thread.Sleep(30)
        End While

        If workerError IsNot Nothing Then Throw workerError
        Return result
    End Function

    Private Shared Sub ApplyStartupOptions(app As Object, showVisible As Boolean, logger As AppLogger, createdByUs As Boolean)
        If app Is Nothing Then Return
        Dim visible As Boolean = SolidEdgeUiPolicy.ResolveAutomationVisible(showVisible)
        Try
            If visible Then
                CallByName(app, "Visible", CallType.Let, True)
                logger?.Log("[ASM][SE][VISIBLE] True")
            ElseIf createdByUs Then
                CallByName(app, "Visible", CallType.Let, False)
                logger?.Log("[ASM][SE][VISIBLE] False (instancia nueva)")
            Else
                logger?.Log("[ASM][SE][VISIBLE] sin cambios (no ocultar instancia en ejecución)")
            End If
            CallByName(app, "DisplayAlerts", CallType.Let, False)
        Catch ex As Exception
            logger?.Warn("[ASM][SE][VISIBLE][WARN] " & ex.Message)
        End Try
    End Sub

    ''' <summary>Sondea ROT en subhilo sin devolver el objeto COM al llamador.</summary>
    Private Shared Function TryProbeRotAvailableWithTimeout(timeoutMs As Integer, uiPump As Action) As Boolean
        Dim found As Boolean = False
        Dim done As New ManualResetEventSlim(False)

        Dim worker As New Thread(
            Sub()
                Try
                    Marshal.GetActiveObject("SolidEdge.Application")
                    found = True
                Catch
                    found = False
                Finally
                    done.Set()
                End Try
            End Sub)

        worker.IsBackground = True
        worker.SetApartmentState(ApartmentState.STA)
        worker.Name = "SE-ROT-Probe"
        worker.Start()

        WaitWithUiPump(done, timeoutMs, uiPump)
        If Not done.IsSet Then Return False
        Return found
    End Function

    Private Shared Function TryGetActiveObjectOnCurrentThread(logger As AppLogger) As Object
        Try
            Return Marshal.GetActiveObject("SolidEdge.Application")
        Catch ex As Exception
            logger?.Log("[ASM][SE][ACTIVE_OBJECT_MISS] " & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Shared Function TryCreateInstanceOnCurrentThread(logger As AppLogger, ByRef errorMessage As String) As Object
        errorMessage = Nothing
        If Thread.CurrentThread.GetApartmentState() <> ApartmentState.STA Then
            errorMessage = "CreateInstance requiere hilo STA."
            Return Nothing
        End If

        Try
            Dim solidEdgeType As Type = Type.GetTypeFromProgID("SolidEdge.Application")
            If solidEdgeType Is Nothing Then
                errorMessage = "ProgID SolidEdge.Application no encontrado."
                Return Nothing
            End If
            Return Activator.CreateInstance(solidEdgeType)
        Catch ex As Exception
            errorMessage = ex.Message
            Return Nothing
        End Try
    End Function

    Private Shared Sub WaitWithUiPump(done As ManualResetEventSlim, timeoutMs As Integer, uiPump As Action)
        Dim deadline As DateTime = DateTime.UtcNow.AddMilliseconds(Math.Max(500, timeoutMs))
        While DateTime.UtcNow < deadline
            If done.Wait(150) Then Return
            Try
                uiPump?.Invoke()
            Catch
            End Try
        End While
    End Sub
End Class
