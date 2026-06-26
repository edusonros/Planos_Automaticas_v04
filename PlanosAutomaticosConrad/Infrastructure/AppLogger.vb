Imports System
Imports System.Collections.Generic

Public Class AppLogger
    Public Event MessageLogged(message As String)

    Private ReadOnly _logCallback As Action(Of String)

    Public Sub New()
    End Sub

    Public Sub New(logCallback As Action(Of String))
        _logCallback = logCallback
    End Sub

    Public ReadOnly Property Messages As New List(Of String)()
    Public ReadOnly Property Warnings As New List(Of String)()
    Public ReadOnly Property Errors As New List(Of String)()

    Public Sub Log(message As String)
        Messages.Add(message)
        RaiseLogged(message)
    End Sub

    Public Sub Warn(message As String)
        Warnings.Add(message)
        RaiseLogged(message)
    End Sub

    Public Sub [Error](message As String)
        Errors.Add(message)
        RaiseLogged(message)
    End Sub

    Private Sub RaiseLogged(message As String)
        RaiseEvent MessageLogged(message)

        If _logCallback Is Nothing Then Return
        Try
            _logCallback.Invoke(message)
        Catch
        End Try
    End Sub
End Class
