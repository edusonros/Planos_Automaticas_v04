Option Strict Off

Imports System.Runtime.InteropServices

Public Class AssemblyComponentItem
    Public Property FullPath As String = String.Empty
    Public Property Kind As String = String.Empty
    Public Property DisplayName As String = String.Empty
    Public Property Level As Integer
    Public Property OccurrenceCount As Integer = 1
End Class

Public Class AssemblyComponentService
    Public Shared Function LoadAssemblyComponentItems(asmPath As String,
                                                      uniqueOnly As Boolean,
                                                      showSolidEdge As Boolean,
                                                      logger As AppLogger) As List(Of AssemblyComponentItem)
        Dim result As New List(Of AssemblyComponentItem)()
        If String.IsNullOrWhiteSpace(asmPath) OrElse Not IO.File.Exists(asmPath) Then Return result

        Dim app As Object = Nothing
        Dim asmDoc As Object = Nothing
        Dim createdByUs As Boolean = False
        Dim uniqueByPath As New Dictionary(Of String, AssemblyComponentItem)(StringComparer.OrdinalIgnoreCase)

        Try
            OleMessageFilter.Register()
            logger.Log("[ASM][LOAD][TRY] " & asmPath)

            Try
                app = Marshal.GetActiveObject("SolidEdge.Application")
                logger.Log("[ASM][SE][ACTIVE_OBJECT_OK]")
            Catch
                Dim t = Type.GetTypeFromProgID("SolidEdge.Application")
                app = Activator.CreateInstance(t)
                createdByUs = True
                logger.Log("[ASM][SE][CREATE_INSTANCE_OK]")
            End Try

            app.Visible = showSolidEdge
            app.DisplayAlerts = False

            asmDoc = app.Documents.Open(asmPath)
            logger.Log("[ASM][OPEN][OK]")

            RecurseOccurrences(CallByName(asmDoc, "Occurrences", CallType.Get), result, uniqueOnly, uniqueByPath, 0, logger)
            logger.Log("[ASM][LOAD][OK] count=" & result.Count.ToString(Globalization.CultureInfo.InvariantCulture))
        Catch ex As Exception
            logger.Error("[ASM][LOAD][FAIL] " & ex.Message)
        Finally
            Try
                If asmDoc IsNot Nothing Then asmDoc.Close(False)
            Catch
            End Try

            Try
                If app IsNot Nothing AndAlso createdByUs Then app.Quit()
            Catch
            End Try

            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try

        Return result
    End Function

    Private Shared Sub RecurseOccurrences(occurs As Object,
                                          output As List(Of AssemblyComponentItem),
                                          uniqueOnly As Boolean,
                                          uniqueByPath As Dictionary(Of String, AssemblyComponentItem),
                                          depth As Integer,
                                          logger As AppLogger)
        For Each occ As Object In occurs
            Try
                Dim docObj As Object = CallByName(occ, "OccurrenceDocument", CallType.Get)
                If docObj Is Nothing Then Continue For

                Dim fullName As String = CStr(CallByName(docObj, "FullName", CallType.Get))
                If String.IsNullOrWhiteSpace(fullName) Then Continue For

                Dim ext As String = IO.Path.GetExtension(fullName).ToLowerInvariant()
                Dim kind As String = String.Empty

                If ext = ".asm" Then kind = "ASM"
                If ext = ".par" Then kind = "PAR"
                If ext = ".psm" Then kind = "PSM"
                If String.IsNullOrWhiteSpace(kind) Then Continue For

                If uniqueOnly Then
                    Dim existing As AssemblyComponentItem = Nothing
                    If uniqueByPath.TryGetValue(fullName, existing) Then
                        existing.OccurrenceCount += 1
                    Else
                        Dim item As New AssemblyComponentItem With {
                            .FullPath = fullName,
                            .Kind = kind,
                            .DisplayName = BuildDisplayName(fullName, kind, depth),
                            .Level = depth,
                            .OccurrenceCount = 1
                        }
                        uniqueByPath(fullName) = item
                        output.Add(item)
                    End If
                Else
                    output.Add(New AssemblyComponentItem With {
                        .FullPath = fullName,
                        .Kind = kind,
                        .DisplayName = BuildDisplayName(fullName, kind, depth),
                        .Level = depth,
                        .OccurrenceCount = 1
                    })
                End If

                If kind = "ASM" Then
                    RecurseOccurrences(CallByName(docObj, "Occurrences", CallType.Get), output, uniqueOnly, uniqueByPath, depth + 1, logger)
                End If
            Catch ex As Exception
                logger.Warn("[ASM][ITEM][WARN] " & ex.Message)
            End Try
        Next
    End Sub

    Private Shared Function BuildDisplayName(fullName As String, kind As String, depth As Integer) As String
        Dim indent As String = New String(" "c, Math.Max(0, depth) * 4)
        Return indent & "[" & kind & "] " & IO.Path.GetFileName(fullName)
    End Function
End Class
