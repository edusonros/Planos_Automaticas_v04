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

        Try
            Dim app As Object = Nothing

            Try
                app = Marshal.GetActiveObject("SolidEdge.Application")
                _logger.Log("[SE][CONNECT][ACTIVE_OBJECT_OK]")
            Catch
                app = Nothing
            End Try

            If app Is Nothing Then
                Dim solidEdgeType As Type = Type.GetTypeFromProgID("SolidEdge.Application")
                If solidEdgeType Is Nothing Then
                    Throw New InvalidOperationException("No se encontro el ProgID SolidEdge.Application.")
                End If

                app = Activator.CreateInstance(solidEdgeType)
                _logger.Log("[SE][CONNECT][CREATE_OBJECT_OK]")
            End If

            ApplicationObject = app
            IsConnected = ApplicationObject IsNot Nothing

            If Not IsConnected Then
                Throw New InvalidOperationException("No se pudo obtener una referencia de aplicacion Solid Edge.")
            End If

            Try
                CallByName(ApplicationObject, "Visible", CallType.Let, visible)
                _logger.Log("[SE][CONNECT][VISIBLE] " & visible.ToString())
            Catch exVisible As Exception
                _logger.Warn("[SE][CONNECT][VISIBLE] " & exVisible.Message)
            End Try

            Try
                CallByName(ApplicationObject, "DisplayAlerts", CallType.Let, False)
                _logger.Log("[SE][CONNECT][DISPLAY_ALERTS_OFF]")
            Catch exAlerts As Exception
                _logger.Warn("[SE][CONNECT][DISPLAY_ALERTS_OFF] " & exAlerts.Message)
            End Try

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
