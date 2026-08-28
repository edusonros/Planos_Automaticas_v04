Imports System
Imports System.Runtime.InteropServices

Public Class SolidEdgeSession
    Private ReadOnly _logger As AppLogger

    Public Sub New()
        Me.New(Nothing)
    End Sub

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Property IsConnected As Boolean
    Public Property ApplicationObject As Object
    Public Property ApplicationVersion As String

    Public Function Connect(visible As Boolean) As Boolean
        _logger.Log("[SE][CONNECT][TRY]")
        visible = SolidEdgeUiPolicy.ResolveAutomationVisible(visible)

        Try
            Dim createdByUs As Boolean = False
            Dim app As Object = SolidEdgeConnectionHelper.TryAcquireApplicationOnCurrentThread(visible, _logger, createdByUs)
            If app Is Nothing Then
                IsConnected = False
                ApplicationObject = Nothing
                Return False
            End If

            ApplicationObject = app
            IsConnected = True

            Try
                ApplicationVersion = Convert.ToString(CallByName(ApplicationObject, "Version", CallType.Get))
                _logger.Log("[SE][CONNECT][VERSION] " & ApplicationVersion)
            Catch exVersion As Exception
                ApplicationVersion = String.Empty
                _logger.Warn("[SE][CONNECT][VERSION] " & exVersion.Message)
            End Try

            Return True
        Catch ex As Exception
            ApplicationObject = Nothing
            ApplicationVersion = String.Empty
            IsConnected = False
            _logger.Error("[SE][CONNECT][FAIL] " & ex.Message)
            Return False
        End Try
    End Function

    Public Sub Disconnect()
        ' No se cierra Solid Edge por la fuerza en esta fase; solo se libera la referencia interna.
        _logger.Log("[SE][DISCONNECT]")
        ApplicationObject = Nothing
        ApplicationVersion = String.Empty
        IsConnected = False
    End Sub
End Class
