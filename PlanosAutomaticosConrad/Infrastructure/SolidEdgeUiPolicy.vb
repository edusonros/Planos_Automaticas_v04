Option Strict Off

Imports System.Runtime.InteropServices
Imports System.Windows.Forms

''' <summary>
''' Visibilidad de Solid Edge durante automatización y recuperación del foco de Conrad cuando haga falta.
''' </summary>
Public NotInheritable Class SolidEdgeUiPolicy
    ''' <summary>False = respetar OpenSolidEdgeVisible de cada operación (SE visible al generar DFT).</summary>
    Public Const PreferHiddenDuringAutomation As Boolean = False

    Private Sub New()
    End Sub

    Public Shared Function ResolveAutomationVisible(requestedVisible As Boolean) As Boolean
        If PreferHiddenDuringAutomation Then Return False
        Return requestedVisible
    End Function

    ''' <summary>Fuerza Solid Edge visible y con documento activo (recuperación tras automatización).</summary>
    Public Shared Sub TryEnsureSolidEdgeVisible(app As Object, Optional activateDocument As Boolean = True)
        If app Is Nothing Then Return
        Try
            CallByName(app, "Visible", CallType.Let, True)
        Catch
        End Try

        If Not activateDocument Then Return

        Try
            Dim activeDoc As Object = CallByName(app, "ActiveDocument", CallType.Get)
            If activeDoc IsNot Nothing Then
                CallByName(activeDoc, "Activate", CallType.Method)
            End If
        Catch
        End Try
    End Sub

    ''' <summary>Intenta recuperar la ventana de Solid Edge si quedó oculta o sin foco.</summary>
    Public Shared Sub TryRecoverSolidEdgeFromRot(Optional logger As AppLogger = Nothing)
        Try
            Dim app As Object = Marshal.GetActiveObject("SolidEdge.Application")
            TryEnsureSolidEdgeVisible(app, activateDocument:=True)
            logger?.Log("[SE][RECOVER][OK] Solid Edge visible y activo.")
        Catch ex As Exception
            logger?.Warn("[SE][RECOVER][WARN] " & ex.Message)
        End Try
    End Sub

    Public Shared Sub TryForceCloseSolidEdge(Optional logger As AppLogger = Nothing)
        Try
            Dim app As Object = Marshal.GetActiveObject("SolidEdge.Application")
            logger?.Warn("[SE][STOP][QUIT][TRY] Cerrando Solid Edge para abortar la automatización.")
            CallByName(app, "Quit", CallType.Method)
            logger?.Warn("[SE][STOP][QUIT][OK] Solid Edge cerrado.")
        Catch ex As Exception
            logger?.Warn("[SE][STOP][QUIT][WARN] " & ex.Message)
        End Try
    End Sub

    Public Shared Sub TryRestoreHostForeground(host As Form)
        If host Is Nothing OrElse host.IsDisposed Then Return

        Try
            If host.InvokeRequired Then
                host.BeginInvoke(New Action(Sub() TryRestoreHostForeground(host)))
                Return
            End If

            If host.WindowState = FormWindowState.Minimized Then
                host.WindowState = FormWindowState.Normal
            End If

            host.Show()
            host.Activate()
            host.BringToFront()
            If host.Handle <> IntPtr.Zero Then
                SetForegroundWindow(host.Handle)
            End If
        Catch
        End Try
    End Sub

    <DllImport("user32.dll")>
    Private Shared Function SetForegroundWindow(hWnd As IntPtr) As Boolean
    End Function
End Class
