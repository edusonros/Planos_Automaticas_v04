Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices

Public Class AssemblyComponentItem
    Public Property FullPath As String = String.Empty
    Public Property Kind As String = String.Empty
    Public Property DisplayName As String = String.Empty
    Public Property Level As Integer
    Public Property OccurrenceCount As Integer = 1
    ''' <summary>Para PSM: True si tiene desarrollo flat; False si no; Nothing si no comprobado.</summary>
    Public Property HasFlatPattern As Boolean? = Nothing
End Class

Public Class AssemblyComponentService
    Private Const MaxRecursionDepth As Integer = 64
    Private Const ProgressLogInterval As Integer = 25
    Private Const ProgressUiInterval As Integer = 5

    Private NotInheritable Class ScanProgressContext
        Public Total As Integer
        Public Processed As Integer
        Private ReadOnly _report As Action(Of Integer, Integer, String)

        Public Sub New(estimatedTotal As Integer, report As Action(Of Integer, Integer, String))
            Me.Total = Math.Max(1, estimatedTotal)
            Me._report = report
        End Sub

        Public Sub Advance(detail As String)
            Processed += 1
            If Processed > Total Then Total = Processed
            If _report Is Nothing Then Return
            If Processed = 1 OrElse Processed Mod ProgressUiInterval = 0 OrElse Processed >= Total Then
                _report.Invoke(Processed, Total, detail)
            End If
        End Sub
    End Class

    Public Shared Function LoadAssemblyComponentItems(asmPath As String,
                                                      uniqueOnly As Boolean,
                                                      showSolidEdge As Boolean,
                                                      logger As AppLogger,
                                                      Optional uiPump As Action = Nothing,
                                                      Optional progress As Action(Of Integer, Integer, String) = Nothing) As List(Of AssemblyComponentItem)
        Dim result As New List(Of AssemblyComponentItem)()
        If String.IsNullOrWhiteSpace(asmPath) OrElse Not File.Exists(asmPath) Then Return result

        Dim app As Object = Nothing
        Dim asmDoc As Object = Nothing
        Dim createdByUs As Boolean = False
        Dim uniqueByPath As New Dictionary(Of String, AssemblyComponentItem)(StringComparer.OrdinalIgnoreCase)
        Dim asmFullPath As String = Path.GetFullPath(asmPath)
        Dim asmDirectory As String = Path.GetDirectoryName(asmFullPath)

        Try
            logger.Log("[ASM][LOAD][TRY] " & asmFullPath)
            If SolidEdgeConnectionHelper.IsProbablyRemotePath(asmFullPath) Then
                logger.Warn("[ASM][LOAD][NET] Ruta remota o unidad de red (p. ej. Z:). Si tarda, copie el ASM a C:\temp.")
            End If

            logger.Log("[ASM][LOAD][STEP] Conectar Solid Edge...")
            app = TryConnectSolidEdgeSimple(showSolidEdge, logger, createdByUs)
            If app Is Nothing Then
                logger.Error("[ASM][SE][FAIL] No se pudo conectar con Solid Edge.")
                Return result
            End If

            asmDoc = TryOpenDocumentReadOnly(app, asmFullPath, logger, uiPump)
            If asmDoc Is Nothing Then
                logger.Error("[ASM][OPEN][FAIL] Solid Edge no devolvio documento para " & asmFullPath)
                Return result
            End If
            TryDoIdle(app)
            logger.Log("[ASM][OPEN][OK]")
            uiPump?.Invoke()

            logger.Log("[ASM][OCC][COUNT][TRY]")
            Dim occurrences As Object = CallByName(asmDoc, "Occurrences", CallType.Get)
            Dim topLevelCount As Integer = TryReadCollectionCount(occurrences)
            logger.Log("[ASM][OCC][COUNT] nivel_raiz=" & topLevelCount.ToString(CultureInfo.InvariantCulture))
            uiPump?.Invoke()

            Dim estimatedTotal As Integer = Math.Max(1, topLevelCount)
            progress?.Invoke(0, estimatedTotal, "Inicio")
            uiPump?.Invoke()

            Dim activeAsmStack As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Dim scanProgress As New ScanProgressContext(estimatedTotal, progress)

            RecurseOccurrenceCollection(
                occurrences,
                asmDirectory,
                result,
                uniqueOnly,
                uniqueByPath,
                0,
                logger,
                activeAsmStack,
                uiPump,
                scanProgress)

            logger.Log("[ASM][LOAD][OK] count=" & result.Count.ToString(CultureInfo.InvariantCulture))
            If scanProgress IsNot Nothing Then
                progress?.Invoke(scanProgress.Processed, Math.Max(scanProgress.Processed, scanProgress.Total), "Completado")
            End If
        Catch ex As Exception
            logger.Error("[ASM][LOAD][FAIL] " & ex.Message)
        Finally
            Try
                If asmDoc IsNot Nothing Then CallByName(asmDoc, "Close", CallType.Method, False)
            Catch
            End Try

            Try
                OleMessageFilter.Revoke()
            Catch
            End Try

            ' No cerrar Solid Edge aqui: el usuario suele generar DFT justo despues del escaneo.
        End Try

        Return result
    End Function

    ''' <summary>Conexion COM en el hilo actual (StaComInvoker). Sin subhilos ni sondeo ROT.</summary>
    Private Shared Function TryConnectSolidEdgeSimple(showVisible As Boolean,
                                                      logger As AppLogger,
                                                      ByRef createdByUs As Boolean) As Object
        createdByUs = False
        Try
            OleMessageFilter.Register()
        Catch
        End Try

        Dim app As Object = Nothing
        Try
            app = Marshal.GetActiveObject("SolidEdge.Application")
            logger?.Log("[ASM][SE][ACTIVE_OBJECT_OK]")
        Catch ex As Exception
            logger?.Log("[ASM][SE][ACTIVE_OBJECT_MISS] " & ex.Message)
            Try
                Dim solidEdgeType As Type = Type.GetTypeFromProgID("SolidEdge.Application")
                If solidEdgeType Is Nothing Then
                    logger?.Error("[ASM][SE][FAIL] ProgID SolidEdge.Application no encontrado.")
                    Return Nothing
                End If
                app = Activator.CreateInstance(solidEdgeType)
                createdByUs = True
                logger?.Log("[ASM][SE][CREATE_INSTANCE_OK]")
            Catch exCreate As Exception
                logger?.Error("[ASM][SE][CREATE_INSTANCE_FAIL] " & exCreate.Message)
                Return Nothing
            End Try
        End Try

        Try
            CallByName(app, "Visible", CallType.Let, showVisible)
            CallByName(app, "DisplayAlerts", CallType.Let, False)
            logger?.Log("[ASM][SE][VISIBLE] " & showVisible.ToString(CultureInfo.InvariantCulture))
        Catch ex As Exception
            logger?.Warn("[ASM][SE][VISIBLE][WARN] " & ex.Message)
        End Try

        Return app
    End Function

    ''' <summary>
    ''' Recorre ocurrencias sin cargar OccurrenceDocument (evita bloqueos en ASM grandes).
    ''' Los subconjuntos se recorren con SubOccurrences.
    ''' </summary>
    Private Shared Sub RecurseOccurrenceCollection(occurs As Object,
                                                     parentDirectory As String,
                                                     output As List(Of AssemblyComponentItem),
                                                     uniqueOnly As Boolean,
                                                     uniqueByPath As Dictionary(Of String, AssemblyComponentItem),
                                                     depth As Integer,
                                                     logger As AppLogger,
                                                     activeAsmStack As HashSet(Of String),
                                                     Optional uiPump As Action = Nothing,
                                                     Optional scanProgress As ScanProgressContext = Nothing)
        If occurs Is Nothing Then Return
        If depth > MaxRecursionDepth Then
            logger.Warn("[ASM][DEPTH][LIMIT] depth=" & depth.ToString(CultureInfo.InvariantCulture))
            Return
        End If

        Dim count As Integer = TryReadCollectionCount(occurs)
        If count <= 0 Then
            Try
                For Each occ As Object In occurs
                    ProcessOccurrenceLight(occ, parentDirectory, output, uniqueOnly, uniqueByPath, depth, logger, activeAsmStack, uiPump, scanProgress)
                Next
            Catch ex As Exception
                logger.Warn("[ASM][OCC][WARN] " & ex.Message)
            End Try
            Return
        End If

        For index As Integer = 1 To count
            ProcessOccurrenceLight(GetCollectionItem(occurs, index), parentDirectory, output, uniqueOnly, uniqueByPath, depth, logger, activeAsmStack, uiPump, scanProgress)
            If index Mod 50 = 0 Then
                TryDoIdleOnOccurrenceParent(occurs)
                logger.Log("[ASM][SCAN][PROGRESS] ocurrencias=" & index.ToString(CultureInfo.InvariantCulture) &
                             "/" & count.ToString(CultureInfo.InvariantCulture) &
                             " componentes=" & output.Count.ToString(CultureInfo.InvariantCulture))
                uiPump?.Invoke()
            End If
        Next
    End Sub

    Private Shared Sub ProcessOccurrenceLight(occ As Object,
                                              parentDirectory As String,
                                              output As List(Of AssemblyComponentItem),
                                              uniqueOnly As Boolean,
                                              uniqueByPath As Dictionary(Of String, AssemblyComponentItem),
                                              depth As Integer,
                                              logger As AppLogger,
                                              activeAsmStack As HashSet(Of String),
                                              Optional uiPump As Action = Nothing,
                                              Optional scanProgress As ScanProgressContext = Nothing)
        If occ Is Nothing Then Return

        Try
            Dim rawFileName As String = TryGetOccurrenceFileName(occ)
            If String.IsNullOrWhiteSpace(rawFileName) Then
                rawFileName = TryGetOccurrenceFileNameFromDocument(occ, logger)
            End If
            If String.IsNullOrWhiteSpace(rawFileName) Then Return

            Dim fullName As String = ResolveOccurrenceFullPath(rawFileName, parentDirectory)
            If String.IsNullOrWhiteSpace(fullName) Then Return

            Dim kind As String = ResolveKindFromPath(fullName)
            If String.IsNullOrWhiteSpace(kind) Then Return

            RegisterComponent(output, uniqueOnly, uniqueByPath, fullName, kind, depth, logger)
            scanProgress?.Advance(Path.GetFileName(fullName))

            If Not ShouldTraverseSubassembly(occ, kind) Then Return

            If activeAsmStack.Contains(fullName) Then
                logger.Warn("[ASM][CYCLE][SKIP] " & fullName)
                Return
            End If

            activeAsmStack.Add(fullName)
            Try
                Dim subOccurs As Object = Nothing
                Try
                    subOccurs = CallByName(occ, "SubOccurrences", CallType.Get)
                Catch exSub As Exception
                    logger.Warn("[ASM][SUB][WARN] " & fullName & " " & exSub.Message)
                End Try

                If subOccurs IsNot Nothing AndAlso TryReadCollectionCount(subOccurs) > 0 Then
                    Dim subDirectory As String = Path.GetDirectoryName(fullName)
                    If String.IsNullOrWhiteSpace(subDirectory) Then subDirectory = parentDirectory
                    RecurseOccurrenceCollection(subOccurs, subDirectory, output, uniqueOnly, uniqueByPath, depth + 1, logger, activeAsmStack, uiPump, scanProgress)
                Else
                    RecurseSubassemblyViaDocument(occ, fullName, parentDirectory, output, uniqueOnly, uniqueByPath, depth, logger, activeAsmStack, uiPump, scanProgress)
                End If
            Finally
                activeAsmStack.Remove(fullName)
            End Try
        Catch ex As Exception
            logger.Warn("[ASM][ITEM][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Sub RegisterComponent(output As List(Of AssemblyComponentItem),
                                         uniqueOnly As Boolean,
                                         uniqueByPath As Dictionary(Of String, AssemblyComponentItem),
                                         fullName As String,
                                         kind As String,
                                         depth As Integer,
                                         logger As AppLogger)
        If uniqueOnly Then
            Dim existing As AssemblyComponentItem = Nothing
            If uniqueByPath.TryGetValue(fullName, existing) Then
                existing.OccurrenceCount += 1
                Return
            End If

            Dim item As New AssemblyComponentItem With {
                .FullPath = fullName,
                .Kind = kind,
                .DisplayName = BuildDisplayName(fullName, kind, depth),
                .Level = depth,
                .OccurrenceCount = 1
            }
            uniqueByPath(fullName) = item
            output.Add(item)
            If output.Count Mod ProgressLogInterval = 0 Then
                logger.Log("[ASM][LOAD][PROGRESS] componentes=" & output.Count.ToString(CultureInfo.InvariantCulture))
            End If
            Return
        End If

        output.Add(New AssemblyComponentItem With {
            .FullPath = fullName,
            .Kind = kind,
            .DisplayName = BuildDisplayName(fullName, kind, depth),
            .Level = depth,
            .OccurrenceCount = 1
        })
    End Sub

    Private Shared Function ShouldTraverseSubassembly(occ As Object, kind As String) As Boolean
        If Not String.Equals(kind, "ASM", StringComparison.OrdinalIgnoreCase) Then Return False
        If occ Is Nothing Then Return True

        Try
            Return Convert.ToBoolean(CallByName(occ, "Subassembly", CallType.Get), CultureInfo.InvariantCulture)
        Catch
        End Try

        Return True
    End Function

    Private Shared Sub RecurseSubassemblyViaDocument(occ As Object,
                                                     asmFullPath As String,
                                                     parentDirectory As String,
                                                     output As List(Of AssemblyComponentItem),
                                                     uniqueOnly As Boolean,
                                                     uniqueByPath As Dictionary(Of String, AssemblyComponentItem),
                                                     depth As Integer,
                                                     logger As AppLogger,
                                                     activeAsmStack As HashSet(Of String),
                                                     Optional uiPump As Action = Nothing,
                                                     Optional scanProgress As ScanProgressContext = Nothing)
        Try
            Dim docObj As Object = CallByName(occ, "OccurrenceDocument", CallType.Get)
            If docObj Is Nothing Then Return
            Dim subOccurs As Object = CallByName(docObj, "Occurrences", CallType.Get)
            If subOccurs Is Nothing OrElse TryReadCollectionCount(subOccurs) = 0 Then Return
            Dim subDirectory As String = Path.GetDirectoryName(asmFullPath)
            If String.IsNullOrWhiteSpace(subDirectory) Then subDirectory = parentDirectory
            logger.Log("[ASM][SUB][FALLBACK] Occurrences via documento " & Path.GetFileName(asmFullPath))
            RecurseOccurrenceCollection(subOccurs, subDirectory, output, uniqueOnly, uniqueByPath, depth + 1, logger, activeAsmStack, uiPump, scanProgress)
        Catch ex As Exception
            logger.Log("[ASM][SUB][FALLBACK][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Function TryGetOccurrenceFileNameFromDocument(occ As Object, logger As AppLogger) As String
        Try
            Dim docObj As Object = CallByName(occ, "OccurrenceDocument", CallType.Get)
            If docObj Is Nothing Then Return String.Empty
            Return Convert.ToString(CallByName(docObj, "FullName", CallType.Get), CultureInfo.InvariantCulture).Trim()
        Catch ex As Exception
            logger?.Log("[ASM][ITEM][DOC][WARN] " & ex.Message)
            Return String.Empty
        End Try
    End Function

    Private Shared Function TryGetOccurrenceFileName(occ As Object) As String
        If occ Is Nothing Then Return String.Empty

        For Each propertyName In New String() {"OccurrenceFileName", "PartFileName", "Name"}
            Try
                Dim value As String = Convert.ToString(CallByName(occ, propertyName, CallType.Get), CultureInfo.InvariantCulture).Trim()
                If Not String.IsNullOrWhiteSpace(value) Then Return value
            Catch
            End Try
        Next

        Return String.Empty
    End Function

    Private Shared Function ResolveOccurrenceFullPath(fileName As String, parentDirectory As String) As String
        If String.IsNullOrWhiteSpace(fileName) Then Return String.Empty

        Dim trimmed As String = fileName.Trim().Trim(""""c)
        Try
            If Path.IsPathRooted(trimmed) Then
                Return Path.GetFullPath(trimmed)
            End If
        Catch
        End Try

        If Not String.IsNullOrWhiteSpace(parentDirectory) Then
            Try
                Return Path.GetFullPath(Path.Combine(parentDirectory, trimmed))
            Catch
            End Try
        End If

        Return trimmed
    End Function

    Private Shared Function ResolveKindFromPath(fullPath As String) As String
        Dim ext As String = Path.GetExtension(fullPath).ToLowerInvariant()
        If ext = ".asm" Then Return "ASM"
        If ext = ".par" Then Return "PAR"
        If ext = ".psm" Then Return "PSM"
        Return String.Empty
    End Function

    Private Shared Function TryReadCollectionCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function GetCollectionItem(collection As Object, index As Integer) As Object
        If collection Is Nothing OrElse index < 1 Then Return Nothing
        Try
            Return CallByName(collection, "Item", CallType.Method, index)
        Catch
            Try
                Return CallByName(collection, "Item", CallType.Get, index)
            Catch
                Return Nothing
            End Try
        End Try
    End Function

    Private Shared Function TryOpenDocumentReadOnly(app As Object,
                                                    filePath As String,
                                                    logger As AppLogger,
                                                    Optional uiPump As Action = Nothing) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(filePath) Then Return Nothing

        Dim existing = TryFindOpenDocument(app, filePath)
        If existing IsNot Nothing Then
            logger?.Log("[ASM][OPEN][REUSE] " & filePath)
            Return existing
        End If

        Dim documents As Object = Nothing
        Try
            documents = CallByName(app, "Documents", CallType.Get)
        Catch ex As Exception
            logger?.Error("[ASM][OPEN][FAIL] Documents: " & ex.Message)
            Return Nothing
        End Try

        logger?.Log("[ASM][OPEN][TRY] " & filePath)
        uiPump?.Invoke()

        Try
            Dim doc As Object = CallByName(documents, "Open", CallType.Method, filePath, True, False, False, Type.Missing, False)
            logger?.Log("[ASM][OPEN][DONE]")
            Return doc
        Catch ex As Exception
            logger?.Warn("[ASM][OPEN][TRY][WARN] " & ex.Message)
        End Try

        Try
            Dim doc As Object = CallByName(documents, "Open", CallType.Method, filePath, True, False, False)
            logger?.Log("[ASM][OPEN][DONE]")
            Return doc
        Catch ex As Exception
            logger?.Warn("[ASM][OPEN][TRY2][WARN] " & ex.Message)
        End Try

        Try
            Dim doc As Object = CallByName(documents, "Open", CallType.Method, filePath)
            logger?.Log("[ASM][OPEN][DONE]")
            Return doc
        Catch ex As Exception
            logger?.Error("[ASM][OPEN][FAIL] " & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Shared Function TryFindOpenDocument(app As Object, filePath As String) As Object
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(filePath) Then Return Nothing

        Dim target As String = String.Empty
        Try
            target = Path.GetFullPath(filePath)
        Catch
            target = filePath.Trim()
        End Try

        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            Dim count As Integer = TryReadCollectionCount(documents)
            For index As Integer = 1 To count
                Dim doc As Object = GetCollectionItem(documents, index)
                If doc Is Nothing Then Continue For
                Dim docPath As String = Convert.ToString(CallByName(doc, "FullName", CallType.Get), CultureInfo.InvariantCulture)
                If String.IsNullOrWhiteSpace(docPath) Then Continue For
                Try
                    If String.Equals(Path.GetFullPath(docPath), target, StringComparison.OrdinalIgnoreCase) Then Return doc
                Catch
                End Try
            Next
        Catch
        End Try

        Return Nothing
    End Function

    Private Shared Sub TryDoIdle(app As Object)
        If app Is Nothing Then Return
        Try
            CallByName(app, "DoIdle", CallType.Method)
        Catch
        End Try
    End Sub

    Private Shared Sub TryDoIdleOnOccurrenceParent(occurs As Object)
        If occurs Is Nothing Then Return
        Try
            Dim parent As Object = CallByName(occurs, "Parent", CallType.Get)
            If parent Is Nothing Then Return
            Dim app As Object = CallByName(parent, "Application", CallType.Get)
            TryDoIdle(app)
        Catch
        End Try
    End Sub

    Private Shared Function BuildDisplayName(fullName As String, kind As String, depth As Integer) As String
        Dim indent As String = New String(" "c, Math.Max(0, depth) * 4)
        Return indent & "[" & kind & "] " & Path.GetFileName(fullName)
    End Function
End Class
