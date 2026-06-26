Option Strict On

Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text

Namespace EspiraConrad_Automatizacion.Services
    Public Class LogService
        Private ReadOnly _logFilePath As String
        Private ReadOnly _syncRoot As New Object()

        Public Event MessageWritten As EventHandler(Of LogMessageEventArgs)

        Public Sub New(Optional logFolder As String = Nothing)
            Dim folder As String = If(String.IsNullOrWhiteSpace(logFolder),
                                      Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs"),
                                      logFolder)

            Directory.CreateDirectory(folder)
            _logFilePath = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd_HHmmss") & ".txt")
        End Sub

        Public Sub Write(message As String, ParamArray labels As String())
            Dim line As String = BuildLine(message, labels)

            SyncLock _syncRoot
                File.AppendAllText(_logFilePath, line & Environment.NewLine, Encoding.UTF8)
            End SyncLock

            RaiseEvent MessageWritten(Me, New LogMessageEventArgs(line))
        End Sub

        Public Sub WriteComError(serviceName As String, methodName As String, exception As COMException)
            Write("HRESULT=0x" & exception.ErrorCode.ToString("X8") & " " & exception.Message,
                  "ERROR", serviceName, methodName, "COM")
        End Sub

        Public Sub WriteError(serviceName As String, methodName As String, exception As Exception)
            Dim comException As COMException = TryCast(exception, COMException)

            If comException IsNot Nothing Then
                WriteComError(serviceName, methodName, comException)
            Else
                Write(exception.Message, "ERROR", serviceName, methodName)
            End If
        End Sub

        Private Shared Function BuildLine(message As String, labels As IEnumerable(Of String)) As String
            Dim builder As New StringBuilder()
            builder.Append(DateTime.Now.ToString("HH:mm:ss.fff"))
            builder.Append(" ")

            For Each label As String In labels
                If Not String.IsNullOrWhiteSpace(label) Then
                    builder.Append("[")
                    builder.Append(label.Trim())
                    builder.Append("]")
                End If
            Next

            If builder(builder.Length - 1) <> " "c Then
                builder.Append(" ")
            End If

            builder.Append(message)
            Return builder.ToString()
        End Function
    End Class

    Public Class LogMessageEventArgs
        Inherits EventArgs

        Public Sub New(message As String)
            Me.Message = message
        End Sub

        Public ReadOnly Property Message As String
    End Class
End Namespace
