Option Strict Off

Imports System.Drawing
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Public NotInheritable Class StaComInvoker
    Private Shared ReadOnly _initLock As New Object()
    Private Shared ReadOnly _controlReady As New ManualResetEventSlim(False)
    Private Shared _staThread As Thread
    Private Shared _hostForm As Form

    Private Sub New()
    End Sub

    Public Shared Function Run(Of T)(work As Func(Of T)) As Task(Of T)
        If work Is Nothing Then Throw New ArgumentNullException(NameOf(work))

        EnsureInitialized()

        Dim tcs As New TaskCompletionSource(Of T)(TaskCreationOptions.RunContinuationsAsynchronously)

        _hostForm.BeginInvoke(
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
        If _hostForm.InvokeRequired Then
            Dim result As T = Nothing
            _hostForm.Invoke(
                New Action(
                    Sub()
                        result = work()
                    End Sub))
            Return result
        End If

        Return work()
    End Function

    Private Shared Sub EnsureInitialized()
        If _hostForm IsNot Nothing AndAlso Not _hostForm.IsDisposed Then
            Return
        End If

        SyncLock _initLock
            If _hostForm IsNot Nothing AndAlso Not _hostForm.IsDisposed Then
                Return
            End If

            _controlReady.Reset()
            _staThread =
                New Thread(
                    Sub()
                        _hostForm = New Form() With {
                            .ShowInTaskbar = False,
                            .FormBorderStyle = FormBorderStyle.FixedToolWindow,
                            .StartPosition = FormStartPosition.Manual,
                            .Location = New Drawing.Point(-32000, -32000),
                            .Size = New Drawing.Size(1, 1)
                        }
                        _hostForm.CreateControl()
                        _controlReady.Set()
                        Application.Run(_hostForm)
                    End Sub)

            _staThread.SetApartmentState(ApartmentState.STA)
            _staThread.IsBackground = True
            _staThread.Name = "StaComInvoker Dispatcher"
            _staThread.Start()
        End SyncLock

        _controlReady.Wait()
    End Sub
End Class
