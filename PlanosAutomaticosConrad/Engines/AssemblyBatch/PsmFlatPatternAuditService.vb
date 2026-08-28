Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports SolidEdgePart

Public Class PsmFlatPatternCheckResult
    Public Property FilePath As String = String.Empty
    Public Property FileName As String = String.Empty
    Public Property HasFlatPattern As Boolean
    Public Property FlatPatternCount As Integer
    Public Property Checked As Boolean
    Public Property ErrorMessage As String = String.Empty
End Class

''' <summary>Comprueba si los PSM tienen desarrollo / flat pattern generado en Solid Edge (solo lectura).</summary>
Public NotInheritable Class PsmFlatPatternAuditService
    Private Sub New()
    End Sub

    Public Shared Function CheckDistinctPsmFiles(paths As IEnumerable(Of String),
                                                 showSolidEdge As Boolean,
                                                 logger As AppLogger,
                                                 Optional progress As Action(Of Integer, Integer, String) = Nothing) As Dictionary(Of String, PsmFlatPatternCheckResult)
        Dim results As New Dictionary(Of String, PsmFlatPatternCheckResult)(StringComparer.OrdinalIgnoreCase)
        If paths Is Nothing Then Return results

        Dim psmPaths As List(Of String) = paths.
            Where(Function(p) IsPsmPath(p)).
            Select(Function(p) NormalizePath(p)).
            Where(Function(p) p.Length > 0 AndAlso File.Exists(p)).
            Distinct(StringComparer.OrdinalIgnoreCase).
            ToList()

        If psmPaths.Count = 0 Then Return results

        Dim session As New SolidEdgeSession(logger)
        Try
            logger?.Log("[PSM][FLAT][AUDIT][ENTER] count=" & psmPaths.Count.ToString(CultureInfo.InvariantCulture))
            If Not session.Connect(showSolidEdge) Then
                logger?.Error("[PSM][FLAT][AUDIT][FAIL] No se pudo conectar con Solid Edge.")
                For Each psmFilePath In psmPaths
                    results(psmFilePath) = BuildUncheckedResult(psmFilePath, "No se pudo conectar con Solid Edge.")
                Next
                Return results
            End If

            Dim total As Integer = psmPaths.Count
            For index As Integer = 0 To total - 1
                Dim psmFilePath As String = psmPaths(index)
                progress?.Invoke(index, total, IO.Path.GetFileName(psmFilePath))
                results(psmFilePath) = CheckPsmWithOpenApp(session.ApplicationObject, psmFilePath, logger)
            Next

            progress?.Invoke(total, total, "Flat pattern")
            logger?.Log("[PSM][FLAT][AUDIT][OK] checked=" & results.Values.Where(Function(r) r IsNot Nothing AndAlso r.Checked).Count().ToString(CultureInfo.InvariantCulture))
        Finally
            session.Disconnect()
        End Try

        Return results
    End Function

    Public Shared Function CheckSinglePsmFile(psmPath As String,
                                              showSolidEdge As Boolean,
                                              logger As AppLogger) As PsmFlatPatternCheckResult
        If Not IsPsmPath(psmPath) Then
            Return BuildUncheckedResult(psmPath, "No es un archivo PSM.")
        End If

        Dim map = CheckDistinctPsmFiles(New String() {psmPath}, showSolidEdge, logger)
        Dim normalized As String = NormalizePath(psmPath)
        Dim result As PsmFlatPatternCheckResult = Nothing
        If map.TryGetValue(normalized, result) Then Return result
        Return BuildUncheckedResult(psmPath, "No se pudo comprobar el PSM.")
    End Function

    Private Shared Function CheckPsmWithOpenApp(app As Object, psmPath As String, logger As AppLogger) As PsmFlatPatternCheckResult
        Dim normalized As String = NormalizePath(psmPath)
        Dim result As New PsmFlatPatternCheckResult With {
            .FilePath = normalized,
            .FileName = IO.Path.GetFileName(normalized)
        }

        If app Is Nothing Then
            result.ErrorMessage = "Solid Edge no está conectado."
            Return result
        End If

        If Not File.Exists(normalized) Then
            result.ErrorMessage = "El archivo no existe."
            Return result
        End If

        Dim openedByUs As Boolean = False
        Dim doc As Object = TryFindOpenDocument(app, normalized)
        If doc Is Nothing Then
            doc = TryOpenDocumentReadOnly(app, normalized, logger)
            openedByUs = (doc IsNot Nothing)
        Else
            logger?.Log("[PSM][FLAT][AUDIT][OPEN][REUSE] " & result.FileName)
        End If

        If doc Is Nothing Then
            result.ErrorMessage = "Solid Edge no pudo abrir el PSM."
            Return result
        End If

        Try
            Dim sm = TryCast(doc, SheetMetalDocument)
            If sm Is Nothing Then
                result.ErrorMessage = "El documento no es SheetMetalDocument."
                Return result
            End If

            Dim count As Integer = 0
            Try
                count = sm.FlatPatternModels.Count
            Catch ex As Exception
                result.ErrorMessage = "No se pudo leer FlatPatternModels: " & ex.Message
                Return result
            End Try

            result.FlatPatternCount = count
            result.HasFlatPattern = count > 0
            result.Checked = True
            logger?.Log("[PSM][FLAT][AUDIT] file=" & result.FileName &
                        " count=" & count.ToString(CultureInfo.InvariantCulture) &
                        " has_flat=" & result.HasFlatPattern.ToString())
        Catch ex As Exception
            result.ErrorMessage = ex.Message
            logger?.Warn("[PSM][FLAT][AUDIT][WARN] " & result.FileName & " " & ex.Message)
        Finally
            If openedByUs AndAlso doc IsNot Nothing Then
                Try
                    CallByName(doc, "Close", CallType.Method, False)
                Catch
                End Try
                TryDoIdle(app)
            End If
        End Try

        Return result
    End Function

    Private Shared Function BuildUncheckedResult(filePath As String, message As String) As PsmFlatPatternCheckResult
        Return New PsmFlatPatternCheckResult With {
            .FilePath = NormalizePath(filePath),
            .FileName = If(String.IsNullOrWhiteSpace(filePath), "", IO.Path.GetFileName(filePath)),
            .Checked = False,
            .ErrorMessage = message
        }
    End Function

    Private Shared Function IsPsmPath(filePath As String) As Boolean
        Return Not String.IsNullOrWhiteSpace(filePath) AndAlso
               String.Equals(IO.Path.GetExtension(filePath.Trim()), ".psm", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function NormalizePath(filePath As String) As String
        If String.IsNullOrWhiteSpace(filePath) Then Return String.Empty
        Try
            Return IO.Path.GetFullPath(filePath.Trim())
        Catch
            Return filePath.Trim()
        End Try
    End Function

    Private Shared Function TryOpenDocumentReadOnly(app As Object, filePath As String, logger As AppLogger) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(filePath) Then Return Nothing

        Dim documents As Object = Nothing
        Try
            documents = CallByName(app, "Documents", CallType.Get)
        Catch ex As Exception
            logger?.Warn("[PSM][FLAT][AUDIT][OPEN][FAIL] Documents: " & ex.Message)
            Return Nothing
        End Try

        logger?.Log("[PSM][FLAT][AUDIT][OPEN][TRY] " & IO.Path.GetFileName(filePath))
        Try
            Return CallByName(documents, "Open", CallType.Method, filePath, True, False, False, Type.Missing, False)
        Catch
        End Try

        Try
            Return CallByName(documents, "Open", CallType.Method, filePath, True, False, False)
        Catch
        End Try

        Try
            Return CallByName(documents, "Open", CallType.Method, filePath)
        Catch ex As Exception
            logger?.Warn("[PSM][FLAT][AUDIT][OPEN][FAIL] " & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Shared Function TryFindOpenDocument(app As Object, filePath As String) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(filePath) Then Return Nothing

        Dim target As String = NormalizePath(filePath)
        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            Dim count As Integer = 0
            Try
                count = Convert.ToInt32(CallByName(documents, "Count", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return Nothing
            End Try

            For index As Integer = 1 To count
                Dim doc As Object = Nothing
                Try
                    doc = CallByName(documents, "Item", CallType.Method, index)
                Catch
                    Try : doc = CallByName(documents, "Item", CallType.Get, index) : Catch : End Try
                End Try
                If doc Is Nothing Then Continue For

                Dim docPath As String = Convert.ToString(CallByName(doc, "FullName", CallType.Get), CultureInfo.InvariantCulture)
                If String.IsNullOrWhiteSpace(docPath) Then Continue For
                If String.Equals(NormalizePath(docPath), target, StringComparison.OrdinalIgnoreCase) Then Return doc
            Next
        Catch
        End Try

        Return Nothing
    End Function

    Private Shared Sub TryDoIdle(app As Object)
        If app Is Nothing Then Return
        Try : CallByName(app, "DoIdle", CallType.Method) : Catch : End Try
    End Sub
End Class
