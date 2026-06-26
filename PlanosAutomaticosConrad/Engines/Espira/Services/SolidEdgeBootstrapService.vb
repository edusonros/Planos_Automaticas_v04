Option Strict On

Imports System.Drawing
Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports SolidEdgeFramework

Namespace EspiraConrad_Automatizacion.Services
    Public Class SolidEdgeBootstrapService
        Private Const SolidEdgeProgId As String = "SolidEdge.Application"
        Private Shared ReadOnly HwndTop As IntPtr = IntPtr.Zero
        Private Const SwShowNormal As Integer = 1
        Private Const SwShowMaximized As Integer = 3
        Private Const SwpShowWindow As UInteger = &H40UI
        Private ReadOnly _log As LogService

        Public Sub New(log As LogService)
            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            _log = log
        End Sub

        Public Function ConnectToRunningSolidEdge(Optional runHidden As Boolean = True) As SolidEdgeFramework.Application
            _log.Write("Buscando Solid Edge activo", "SE", "CONNECT", "TRY")

            Try
                Dim app As SolidEdgeFramework.Application =
                    CType(Marshal.GetActiveObject(SolidEdgeProgId), SolidEdgeFramework.Application)

                _log.Write("Solid Edge conectado", "SE", "CONNECT", "OK")
                PrepareApplication(app, runHidden)
                Return app
            Catch ex As COMException
                _log.WriteComError("SE", "CONNECT", ex)
                Throw
            Catch ex As Exception
                _log.WriteError("SE", "CONNECT", ex)
                Throw
            End Try
        End Function

        Public Function StartSolidEdge(Optional runHidden As Boolean = True) As SolidEdgeFramework.Application
            _log.Write("Abriendo Solid Edge", "SE", "OPEN", "TRY")

            Try
                Dim applicationType As Type = Type.GetTypeFromProgID(SolidEdgeProgId, True)
                Dim app As SolidEdgeFramework.Application =
                    CType(Activator.CreateInstance(applicationType), SolidEdgeFramework.Application)

                _log.Write("Solid Edge abierto", "SE", "OPEN", "OK")
                PrepareApplication(app, runHidden)
                Return app
            Catch ex As COMException
                _log.WriteComError("SE", "OPEN", ex)
                Throw
            Catch ex As Exception
                _log.WriteError("SE", "OPEN", ex)
                Throw
            End Try
        End Function

        Public Function TryGetActiveDocument(app As SolidEdgeFramework.Application,
                                             ByRef activeDocument As SolidEdgeFramework.SolidEdgeDocument) As Boolean
            If app Is Nothing Then
                Throw New ArgumentNullException(NameOf(app))
            End If

            activeDocument = Nothing
            _log.Write("Leyendo documento activo", "SE", "ACTIVE_DOCUMENT", "TRY")

            Try
                activeDocument =
                    CType(app.ActiveDocument, SolidEdgeFramework.SolidEdgeDocument)

                _log.Write("Documento activo detectado", "SE", "ACTIVE_DOCUMENT", "OK")
                Return True
            Catch ex As COMException
                _log.Write("No hay documento activo disponible. Abre un .par/.dft en Solid Edge y vuelve a probar. HRESULT=0x" &
                           ex.ErrorCode.ToString("X8") & " " & ex.Message,
                           "SE", "ACTIVE_DOCUMENT", "NO_DOCUMENT")
                Return False
            Catch ex As Exception
                _log.WriteError("SE", "ACTIVE_DOCUMENT", ex)
                Throw
            End Try
        End Function

        Public Function OpenDocument(app As SolidEdgeFramework.Application,
                                     documentPath As String,
                                     ParamArray labels As String()) As SolidEdgeFramework.SolidEdgeDocument
            If app Is Nothing Then
                Throw New ArgumentNullException(NameOf(app))
            End If

            If String.IsNullOrWhiteSpace(documentPath) Then
                Throw New ArgumentException("La ruta del documento es obligatoria.", NameOf(documentPath))
            End If

            If Not File.Exists(documentPath) Then
                Throw New FileNotFoundException("No se encontro el documento.", documentPath)
            End If

            Dim logLabels As String() = If(labels IsNot Nothing AndAlso labels.Length > 0,
                                           labels,
                                           New String() {"SE", "DOCUMENT", "OPEN"})

            _log.Write("Path=" & documentPath, AppendLabel(logLabels, "TRY"))

            Try
                Dim documents As SolidEdgeFramework.Documents = app.Documents
                Dim document As SolidEdgeFramework.SolidEdgeDocument =
                    CType(documents.Open(documentPath), SolidEdgeFramework.SolidEdgeDocument)

                app.DoIdle()
                _log.Write("Path=" & documentPath, AppendLabel(logLabels, "OK"))

                Return document
            Catch ex As COMException
                _log.WriteComError("SE", "DOCUMENT_OPEN", ex)
                Throw
            Catch ex As Exception
                _log.WriteError("SE", "DOCUMENT_OPEN", ex)
                Throw
            End Try
        End Function

        Private Shared Function AppendLabel(labels As String(), label As String) As String()
            Dim result(labels.Length) As String
            Array.Copy(labels, result, labels.Length)
            result(result.Length - 1) = label
            Return result
        End Function

        Friend Function CaptureWindowState(app As SolidEdgeFramework.Application) As SolidEdgeWindowState
            If app Is Nothing Then
                Return Nothing
            End If

            Dim state As New SolidEdgeWindowState() With {
                .WasVisible = True,
                .WindowHandle = TryGetApplicationWindowHandle(app)
            }

            Try
                state.WasVisible = app.Visible
            Catch ex As Exception
                state.WasVisible = True
            End Try

            If state.WindowHandle <> IntPtr.Zero Then
                Dim placement As New WINDOWPLACEMENT() With {
                    .length = Marshal.SizeOf(GetType(WINDOWPLACEMENT))
                }

                If GetWindowPlacement(state.WindowHandle, placement) Then
                    state.Placement = placement
                    state.HasPlacement = True
                End If
            End If

            Return state
        End Function

        Friend Sub ShowApplicationInMiniWindow(app As SolidEdgeFramework.Application, bounds As Rectangle)
            If app Is Nothing Then
                Return
            End If

            Try
                app.Visible = True
                app.DoIdle()
            Catch ex As Exception
                _log.WriteError("SE", "MINI_WINDOW_VISIBLE", ex)
            End Try

            Dim windowHandle As IntPtr = TryGetApplicationWindowHandle(app)

            If windowHandle = IntPtr.Zero Then
                _log.Write("No se ha podido localizar la ventana principal de Solid Edge", "SE", "MINI_WINDOW", "NO_HWND")
                Return
            End If

            ShowWindow(windowHandle, SwShowNormal)
            SetWindowPos(windowHandle,
                         HwndTop,
                         bounds.X,
                         bounds.Y,
                         Math.Max(320, bounds.Width),
                         Math.Max(220, bounds.Height),
                         SwpShowWindow)

            _log.Write("Bounds=" & bounds.ToString(), "SE", "MINI_WINDOW", "OK")
        End Sub

        Friend Sub RestoreApplicationVisible(app As SolidEdgeFramework.Application,
                                             previousState As SolidEdgeWindowState)
            If app Is Nothing Then
                Return
            End If

            Try
                app.Visible = True
                app.DoIdle()
                _log.Write("Solid Edge restaurado visible", "SE", "VISIBLE", "RESTORE_OK")
            Catch ex As Exception
                _log.WriteError("SE", "VISIBLE_RESTORE", ex)
            End Try

            Dim windowHandle As IntPtr =
                If(previousState IsNot Nothing AndAlso previousState.WindowHandle <> IntPtr.Zero,
                   previousState.WindowHandle,
                   TryGetApplicationWindowHandle(app))

            If windowHandle = IntPtr.Zero Then
                Return
            End If

            If previousState IsNot Nothing AndAlso previousState.WasVisible AndAlso previousState.HasPlacement Then
                SetWindowPlacement(windowHandle, previousState.Placement)
                _log.Write("Ventana Solid Edge restaurada a su posicion anterior", "SE", "WINDOW", "RESTORE_OK")
            Else
                ShowWindow(windowHandle, SwShowMaximized)
                _log.Write("Ventana Solid Edge visible maximizada", "SE", "WINDOW", "SHOW_OK")
            End If
        End Sub

        Private Sub PrepareApplication(app As SolidEdgeFramework.Application, runHidden As Boolean)
            app.Visible = Not runHidden
            _log.Write(If(runHidden,
                          "Solid Edge trabajando en segundo plano",
                          "Solid Edge visible para mini ventana"),
                       "SE",
                       "VISIBLE",
                       If(runHidden, "HIDDEN", "VISIBLE"))

            app.DoIdle()
            _log.Write("DoIdle ejecutado", "SE", "DOIDLE", "OK")
        End Sub

        Private Function TryGetApplicationWindowHandle(app As SolidEdgeFramework.Application) As IntPtr
            For Each propertyName As String In New String() {"hWnd", "HWND", "Hwnd"}
                Try
                    Dim value As Object = CallByName(app, propertyName, CallType.Get)

                    If value IsNot Nothing Then
                        Dim handleValue As Long = Convert.ToInt64(value, CultureInfo.InvariantCulture)

                        If handleValue <> 0L Then
                            Return New IntPtr(handleValue)
                        End If
                    End If
                Catch ex As Exception
                End Try
            Next

            Return IntPtr.Zero
        End Function

        Friend Class SolidEdgeWindowState
            Friend Property WindowHandle As IntPtr
            Friend Property WasVisible As Boolean
            Friend Property HasPlacement As Boolean
            Friend Property Placement As WINDOWPLACEMENT
        End Class

        <StructLayout(LayoutKind.Sequential)>
        Friend Structure WINDOWPLACEMENT
            Friend length As Integer
            Friend flags As Integer
            Friend showCmd As Integer
            Friend ptMinPosition As POINTAPI
            Friend ptMaxPosition As POINTAPI
            Friend rcNormalPosition As RECTAPI
        End Structure

        <StructLayout(LayoutKind.Sequential)>
        Friend Structure POINTAPI
            Friend x As Integer
            Friend y As Integer
        End Structure

        <StructLayout(LayoutKind.Sequential)>
        Friend Structure RECTAPI
            Friend left As Integer
            Friend top As Integer
            Friend right As Integer
            Friend bottom As Integer
        End Structure

        <DllImport("user32.dll", SetLastError:=True)>
        Private Shared Function GetWindowPlacement(hWnd As IntPtr,
                                                   ByRef lpwndpl As WINDOWPLACEMENT) As Boolean
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Shared Function SetWindowPlacement(hWnd As IntPtr,
                                                   ByRef lpwndpl As WINDOWPLACEMENT) As Boolean
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Shared Function SetWindowPos(hWnd As IntPtr,
                                             hWndInsertAfter As IntPtr,
                                             x As Integer,
                                             y As Integer,
                                             cx As Integer,
                                             cy As Integer,
                                             uFlags As UInteger) As Boolean
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Shared Function ShowWindow(hWnd As IntPtr,
                                           nCmdShow As Integer) As Boolean
        End Function
    End Class
End Namespace
