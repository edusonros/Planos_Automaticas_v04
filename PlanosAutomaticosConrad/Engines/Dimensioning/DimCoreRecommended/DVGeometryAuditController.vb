Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports SolidEdgeDraft
Imports SolidEdgeFramework

Namespace DimensioningLab
    Public Class DVGeometryAuditController
        Private ReadOnly _uiLog As Action(Of String)
        Private _draftDoc As DraftDocument
        Private _dftPath As String = ""

        Public Sub New(Optional uiLog As Action(Of String) = Nothing)
            _uiLog = uiLog
        End Sub

        Public ReadOnly Property DftPath As String
            Get
                Return _dftPath
            End Get
        End Property

        Public Function LoadDft(path As String) As DraftDocument
            Log("[DIMTAB][LOAD_DFT][TRY] path=" & path)
            If String.IsNullOrWhiteSpace(path) OrElse Not File.Exists(path) Then
                Log("[DIMTAB][LOAD_DFT][FAIL] reason=file_not_found")
                Throw New FileNotFoundException("No existe el DFT indicado.", path)
            End If

            If Not path.EndsWith(".dft", StringComparison.OrdinalIgnoreCase) Then
                Log("[DIMTAB][LOAD_DFT][FAIL] reason=not_dft")
                Throw New InvalidOperationException("El fichero seleccionado no es un DFT.")
            End If

            Dim app As SolidEdgeFramework.Application = GetOrCreateSolidEdgeApplication()
            Try
                app.Visible = True
            Catch
            End Try

            Dim doc As Object = FindOpenDocumentByFullName(app, path)
            If doc Is Nothing Then
                doc = app.Documents.Open(path)
            End If

            _draftDoc = TryCast(doc, DraftDocument)
            If _draftDoc Is Nothing Then
                Log("[DIMTAB][LOAD_DFT][FAIL] reason=not_DraftDocument")
                Throw New InvalidCastException("Solid Edge no devolvió un DraftDocument.")
            End If

            _dftPath = path
            Log("[DIMTAB][LOAD_DFT][OK] path=" & path)
            Return _draftDoc
        End Function

        Public Shared Function GetLogsFolder(Optional dftPath As String = "") As String
            Return MasterOutputPathService.GetSessionFolder()
        End Function

        Private Shared Function GetOrCreateSolidEdgeApplication() As SolidEdgeFramework.Application
            Try
                Return CType(Marshal.GetActiveObject("SolidEdge.Application"), SolidEdgeFramework.Application)
            Catch
                Dim t = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
                If t Is Nothing Then Throw New InvalidOperationException("Solid Edge no está registrado como SolidEdge.Application.")
                Return CType(Activator.CreateInstance(t), SolidEdgeFramework.Application)
            End Try
        End Function

        Private Shared Function FindOpenDocumentByFullName(app As SolidEdgeFramework.Application, path As String) As Object
            If app Is Nothing Then Return Nothing
            Try
                Dim docs As Object = app.Documents
                Dim count As Integer = Convert.ToInt32(CallByName(docs, "Count", CallType.Get), CultureInfo.InvariantCulture)
                Dim wanted As String = IO.Path.GetFullPath(path)
                For i As Integer = 1 To count
                    Dim d As Object = Nothing
                    Try
                        d = CallByName(docs, "Item", CallType.Method, i)
                    Catch
                        d = Nothing
                    End Try
                    If d Is Nothing Then Continue For
                    Dim full As String = ""
                    Try
                        full = Convert.ToString(CallByName(d, "FullName", CallType.Get), CultureInfo.InvariantCulture)
                    Catch
                        full = ""
                    End Try
                    If Not String.IsNullOrWhiteSpace(full) AndAlso String.Equals(IO.Path.GetFullPath(full), wanted, StringComparison.OrdinalIgnoreCase) Then
                        Return d
                    End If
                Next
            Catch
            End Try
            Return Nothing
        End Function

        Private Sub Log(message As String)
            Try
                If _uiLog IsNot Nothing Then _uiLog(message)
            Catch
            End Try
        End Sub
    End Class
End Namespace
