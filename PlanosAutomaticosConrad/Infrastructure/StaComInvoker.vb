Option Strict Off

Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Public NotInheritable Class StaComInvoker
    Private Shared ReadOnly _initLock As New Object()
    Private Shared ReadOnly _controlReady As New ManualResetEventSlim(False)
    Private Shared _staThread As Thread
    Private Shared _dispatchControl As Control

    Private Sub New()
    End Sub

    Public Shared Function Run(Of T)(work As Func(Of T)) As Task(Of T)
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        EnsureInitialized()

        Dim tcs As New TaskCompletionSource(Of T)(TaskCreationOptions.RunContinuationsAsynchronously)

        _dispatchControl.BeginInvoke(
            New MethodInvoker(
                Sub()
                    Try
                        tcs.TrySetResult(work())
                    Catch ex As Exception
                        tcs.TrySetException(ex)
                    End Try
                End Sub))

        Return tcs.Task
    End Function

    ''' <summary>Ejecuta trabajo COM de forma sincrona en el hilo STA dedicado (con bomba de mensajes).</summary>
    Public Shared Function RunSynchronously(Of T)(work As Func(Of T)) As T
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        EnsureInitialized()
        If _dispatchControl.InvokeRequired Then
            Dim result As T = Nothing
            _dispatchControl.Invoke(
                New Action(
                    Sub()
                        result = work()
                    End Sub))
            Return result
        End If

        Return work()
    End Function

    Private Shared Sub EnsureInitialized()
        If _dispatchControl IsNot Nothing AndAlso Not _dispatchControl.IsDisposed Then
            Return
        End If

        SyncLock _initLock
            If _dispatchControl IsNot Nothing AndAlso Not _dispatchControl.IsDisposed Then
                Return
            End If

            _controlReady.Reset()
            _staThread =
                New Thread(
                    Sub()
                        _dispatchControl = New Control()
                        _dispatchControl.CreateControl()
                        _controlReady.Set()
                        Application.Run()
                    End Sub)

            _staThread.SetApartmentState(ApartmentState.STA)
            _staThread.IsBackground = True
            _staThread.Name = "StaComInvoker Dispatcher"
            _staThread.Start()
        End SyncLock

        _controlReady.Wait()
    End Sub
End Class
