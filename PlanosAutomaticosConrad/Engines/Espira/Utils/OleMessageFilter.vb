Option Strict On

Imports System.Runtime.InteropServices
Imports System.Threading

Namespace EspiraConrad_Automatizacion.Utils
    Public Class OleMessageFilter
        Implements IOleMessageFilter

        Private Shared _registered As Boolean

        Public Shared Sub Register()
            If _registered Then
                Return
            End If

            If Thread.CurrentThread.GetApartmentState() <> ApartmentState.STA Then
                Throw New COMException("Unable to register message filter because the current thread apartment state is not STA.")
            End If

            Dim newFilter As IOleMessageFilter = New OleMessageFilter()
            Dim oldFilter As IOleMessageFilter = Nothing
            Dim result As Integer = CoRegisterMessageFilter(newFilter, oldFilter)

            If result <> 0 Then
                Marshal.ThrowExceptionForHR(result)
            End If

            _registered = True
        End Sub

        Public Shared Sub Revoke()
            If Not _registered Then
                Return
            End If

            Dim oldFilter As IOleMessageFilter = Nothing
            CoRegisterMessageFilter(Nothing, oldFilter)
            _registered = False
        End Sub

        Private Function HandleInComingCall(dwCallType As Integer,
                                            hTaskCaller As IntPtr,
                                            dwTickCount As Integer,
                                            lpInterfaceInfo As IntPtr) As Integer Implements IOleMessageFilter.HandleInComingCall
            Return SERVERCALL.SERVERCALL_ISHANDLED
        End Function

        Private Function RetryRejectedCall(hTaskCallee As IntPtr,
                                           dwTickCount As Integer,
                                           dwRejectType As Integer) As Integer Implements IOleMessageFilter.RetryRejectedCall
            If dwRejectType = SERVERCALL.SERVERCALL_RETRYLATER Then
                Return 99
            End If

            Return -1
        End Function

        Private Function MessagePending(hTaskCallee As IntPtr,
                                        dwTickCount As Integer,
                                        dwPendingType As Integer) As Integer Implements IOleMessageFilter.MessagePending
            Return PENDINGMSG.PENDINGMSG_WAITDEFPROCESS
        End Function

        <DllImport("Ole32.dll")>
        Private Shared Function CoRegisterMessageFilter(newFilter As IOleMessageFilter,
                                                        ByRef oldFilter As IOleMessageFilter) As Integer
        End Function
    End Class

    Public Enum SERVERCALL
        SERVERCALL_ISHANDLED = 0
        SERVERCALL_REJECTED = 1
        SERVERCALL_RETRYLATER = 2
    End Enum

    Public Enum PENDINGMSG
        PENDINGMSG_CANCELCALL = 0
        PENDINGMSG_WAITNOPROCESS = 1
        PENDINGMSG_WAITDEFPROCESS = 2
    End Enum

    <ComImport>
    <Guid("00000016-0000-0000-C000-000000000046")>
    <InterfaceType(ComInterfaceType.InterfaceIsIUnknown)>
    Public Interface IOleMessageFilter
        <PreserveSig>
        Function HandleInComingCall(dwCallType As Integer,
                                    hTaskCaller As IntPtr,
                                    dwTickCount As Integer,
                                    lpInterfaceInfo As IntPtr) As Integer

        <PreserveSig>
        Function RetryRejectedCall(hTaskCallee As IntPtr,
                                   dwTickCount As Integer,
                                   dwRejectType As Integer) As Integer

        <PreserveSig>
        Function MessagePending(hTaskCallee As IntPtr,
                                dwTickCount As Integer,
                                dwPendingType As Integer) As Integer
    End Interface
End Namespace
