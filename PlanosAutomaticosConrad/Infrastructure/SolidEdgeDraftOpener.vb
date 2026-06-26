Imports System.IO
Imports System.Runtime.InteropServices
Imports SolidEdgeDraft

Public NotInheritable Class SolidEdgeDraftOpener
    Private Sub New()
    End Sub

  ''' <summary>Abre o reutiliza un DFT ya abierto (ruta exacta o mismo nombre de archivo).</summary>
    Public Shared Function TryOpenDraft(dftPath As String,
                                        Optional visible As Boolean = True,
                                        Optional activate As Boolean = True,
                                        Optional logger As Action(Of String) = Nothing) As Boolean
        Dim app As Object = Nothing
        Dim draft As Object = Nothing
        Dim createdApp As Boolean = False
        Return TryAcquireDraftDocument(dftPath, app, draft, createdApp, logger, activate, visible)
    End Function

  ''' <summary>Obtiene app + DraftDocument para automatizacion. No libera COM ni cierra SE.</summary>
    Public Shared Function TryAcquireDraftDocument(dftPath As String,
                                                ByRef app As Object,
                                                ByRef draft As Object,
                                                ByRef createdApp As Boolean,
                                                Optional logger As Action(Of String) = Nothing,
                                                Optional activate As Boolean = True,
                                                Optional visible As Boolean = True,
                                                Optional allowFileNameMatch As Boolean = True) As Boolean
        app = Nothing
        draft = Nothing
        createdApp = False

        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            Log(logger, "[SE][OPEN_DFT][WARN] Archivo no encontrado: " & dftPath)
            Return False
        End If

        If Not String.Equals(Path.GetExtension(dftPath), ".dft", StringComparison.OrdinalIgnoreCase) Then
            Log(logger, "[SE][OPEN_DFT][WARN] No es un DFT: " & dftPath)
            Return False
        End If

        Try
            Log(logger, "[SE][OPEN_DFT][STEP] Registrando OleMessageFilter...")
            OleMessageFilter.Register()
            Log(logger, "[SE][OPEN_DFT][STEP] Conectando con Solid Edge (ROT)...")
            app = GetOrCreateApplication(createdApp)
            If app Is Nothing Then
                Log(logger, "[SE][OPEN_DFT][FAIL] No se pudo conectar con Solid Edge.")
                Return False
            End If
            Log(logger, "[SE][OPEN_DFT][STEP] Solid Edge conectado. createdApp=" & createdApp.ToString())

            TrySetDisplayAlerts(app, False, logger)
            If visible Then
                Try
                    CallByName(app, "Visible", CallType.Let, True)
                Catch
                End Try
            End If

            Log(logger, "[SE][OPEN_DFT][STEP] Leyendo documento activo...")
            LogActiveDocumentHint(app, logger)

            Dim fullPath As String = Path.GetFullPath(dftPath)
            Log(logger, "[SE][OPEN_DFT][STEP] Buscando DFT abierto: " & fullPath)
            draft = FindOpenDraftDocument(app, fullPath, matchFileName:=allowFileNameMatch)
            If draft IsNot Nothing Then
                Log(logger, "[SE][OPEN_DFT][REUSE] " & fullPath)
            Else
                Log(logger, "[SE][OPEN_DFT][OPEN] " & fullPath)
                Dim documents As Object = CallByName(app, "Documents", CallType.Get)
                Log(logger, "[SE][OPEN_DFT][STEP] Documents.Open en curso...")
                draft = CallByName(documents, "Open", CallType.Method, fullPath)
                Log(logger, "[SE][OPEN_DFT][OPEN][DONE] " & fullPath)
            End If

            If draft Is Nothing OrElse Not IsDraftDocument(draft) Then
                Log(logger, "[SE][OPEN_DFT][FAIL] Solid Edge no devolvio un DraftDocument para " & fullPath)
                draft = Nothing
                Return False
            End If

            If activate Then
                Try
                    CallByName(draft, "Activate", CallType.Method)
                Catch
                End Try
            End If

            Log(logger, "[SE][OPEN_DFT][OK] " & fullPath)
            Return True
        Catch ex As Exception
            Log(logger, "[SE][OPEN_DFT][FAIL] " & ex.Message)
            draft = Nothing
            Return False
        End Try
    End Function

    Public Shared Function FindOpenDraftDocument(app As Object,
                                                 fullPath As String,
                                                 Optional matchFileName As Boolean = False) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(fullPath) Then Return Nothing

        Dim wanted As String = Path.GetFullPath(fullPath)
        Dim wantedName As String = Path.GetFileName(wanted)
        Dim nameMatch As Object = Nothing

        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            Dim count As Integer = Convert.ToInt32(CallByName(documents, "Count", CallType.Get))
            For index As Integer = 1 To count
                Dim doc As Object = Nothing
                Try
                    doc = CallByName(documents, "Item", CallType.Method, index)
                    If doc Is Nothing OrElse Not IsDraftDocument(doc) Then Continue For

                    Dim docPath As String = Convert.ToString(CallByName(doc, "FullName", CallType.Get))
                    If String.IsNullOrWhiteSpace(docPath) Then Continue For

                    If String.Equals(Path.GetFullPath(docPath), wanted, StringComparison.OrdinalIgnoreCase) Then
                        Return doc
                    End If

                    If matchFileName AndAlso nameMatch Is Nothing AndAlso
                       String.Equals(Path.GetFileName(docPath), wantedName, StringComparison.OrdinalIgnoreCase) Then
                        nameMatch = doc
                    End If
                Catch
                End Try
            Next
        Catch
        End Try

        Return nameMatch
    End Function

    Private Shared Function GetOrCreateApplication(ByRef createdApp As Boolean) As Object
        createdApp = False
        Try
            Return Marshal.GetActiveObject("SolidEdge.Application")
        Catch
            Dim appType As Type = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
            If appType Is Nothing Then Return Nothing
            createdApp = True
            Return Activator.CreateInstance(appType)
        End Try
    End Function

    Private Shared Sub TrySetDisplayAlerts(app As Object, enabled As Boolean, logger As Action(Of String))
        If app Is Nothing Then Return
        Try
            CallByName(app, "DisplayAlerts", CallType.Let, enabled)
            Log(logger, "[SE][OPEN_DFT][DISPLAY_ALERTS]=" & enabled.ToString())
        Catch ex As Exception
            Log(logger, "[SE][OPEN_DFT][DISPLAY_ALERTS][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Sub LogActiveDocumentHint(app As Object, logger As Action(Of String))
        If app Is Nothing Then Return
        Try
            Dim activeDoc As Object = CallByName(app, "ActiveDocument", CallType.Get)
            If activeDoc Is Nothing Then
                Log(logger, "[SE][OPEN_DFT][HINT] No hay documento activo en Solid Edge.")
                Return
            End If

            Dim activeName As String = Convert.ToString(CallByName(activeDoc, "Name", CallType.Get))
            Dim activePath As String = Convert.ToString(CallByName(activeDoc, "FullName", CallType.Get))
            Dim kind As String = If(IsDraftDocument(activeDoc), "DFT", Path.GetExtension(If(activePath, activeName)).ToUpperInvariant())
            Log(logger, "[SE][OPEN_DFT][HINT] Activo en SE: " & If(activeName, "(sin nombre)") &
                " tipo=" & kind &
                If(String.IsNullOrWhiteSpace(activePath), "", " path=" & activePath))
            If Not IsDraftDocument(activeDoc) Then
                Log(logger, "[SE][OPEN_DFT][HINT] Se abrira el DFT de trabajo aunque tengas otro documento activo.")
            End If
        Catch ex As Exception
            Log(logger, "[SE][OPEN_DFT][HINT][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Function IsDraftDocument(doc As Object) As Boolean
        If doc Is Nothing Then Return False
        If TypeOf doc Is DraftDocument Then Return True
        Try
            Dim fullName As String = Convert.ToString(CallByName(doc, "FullName", CallType.Get))
            Return String.Equals(Path.GetExtension(fullName), ".dft", StringComparison.OrdinalIgnoreCase)
        Catch
            Return False
        End Try
    End Function

    Private Shared Sub Log(logger As Action(Of String), message As String)
        If logger Is Nothing Then Return
        Try
            logger(message)
        Catch
        End Try
    End Sub
End Class
