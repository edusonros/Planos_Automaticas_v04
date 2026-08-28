Imports System.IO
Imports System.Threading
Imports System.Threading.Tasks

Public Partial Class Form1
    Private btnStopCurrentOperation As Button
    Private ReadOnly _stopStateLock As New Object()
    Private _pendingOperationLabel As String = String.Empty
    Private _pendingOperationSessionFolder As String = String.Empty
    Private _pendingOperationLogAction As Action(Of String)
    Private _activeOperationLabel As String = String.Empty
    Private _activeOperationSessionFolder As String = String.Empty
    Private _activeOperationLogAction As Action(Of String)
    Private _activeOperationIsActive As Boolean
    Private _activeOperationStopRequested As Boolean
    Private ReadOnly _activeOperationCreatedArtifacts As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

    Private Sub InitializeStopButton()
        If btnStopCurrentOperation IsNot Nothing Then Return

        btnStopCurrentOperation = New Button() With {
            .Name = "btnStopCurrentOperation",
            .Size = New Size(88, 30),
            .Text = "STOP",
            .Visible = False,
            .Enabled = False,
            .BackColor = Color.FromArgb(192, 32, 32),
            .ForeColor = Color.White,
            .FlatStyle = FlatStyle.Flat,
            .Font = New Font("Segoe UI", 9.75F, FontStyle.Bold),
            .Cursor = Cursors.Hand,
            .Anchor = AnchorStyles.Top Or AnchorStyles.Right
        }
        btnStopCurrentOperation.FlatAppearance.BorderSize = 1
        AddHandler btnStopCurrentOperation.Click, AddressOf btnStopCurrentOperation_Click
        AddHandler Resize, AddressOf PositionStopButton
        Controls.Add(btnStopCurrentOperation)
        btnStopCurrentOperation.BringToFront()
        PositionStopButton(Me, EventArgs.Empty)
    End Sub

    Private Sub PositionStopButton(sender As Object, e As EventArgs)
        If btnStopCurrentOperation Is Nothing Then Return
        btnStopCurrentOperation.Location = New Point(Math.Max(8, ClientSize.Width - btnStopCurrentOperation.Width - 74), 10)
        btnStopCurrentOperation.BringToFront()
    End Sub

    Private Sub DeclarePendingCancelableOperation(operationLabel As String,
                                                   sessionFolder As String,
                                                   Optional logAction As Action(Of String) = Nothing)
        SyncLock _stopStateLock
            _pendingOperationLabel = If(operationLabel, String.Empty)
            _pendingOperationSessionFolder = If(sessionFolder, String.Empty)
            _pendingOperationLogAction = logAction
        End SyncLock
    End Sub

    Private Sub ActivatePendingCancelableOperationIfAny()
        Dim shouldEnable As Boolean = False
        SyncLock _stopStateLock
            If Not String.IsNullOrWhiteSpace(_pendingOperationLabel) OrElse Not String.IsNullOrWhiteSpace(_pendingOperationSessionFolder) Then
                ' Una operacion nueva declarada siempre toma el relevo de cualquier estado previo (incluso si quedo activo/huerfano).
                _activeOperationLabel = _pendingOperationLabel
                _activeOperationSessionFolder = _pendingOperationSessionFolder
                _activeOperationLogAction = _pendingOperationLogAction
                _activeOperationIsActive = True
                _activeOperationStopRequested = False
                _activeOperationCreatedArtifacts.Clear()
                FileBackupBeforeModifyService.ResetBackupTracking()
                shouldEnable = True
            ElseIf _activeOperationIsActive Then
                shouldEnable = True
            End If
        End SyncLock

        RunOnUiThread(
            Sub()
                If btnStopCurrentOperation Is Nothing Then Return
                btnStopCurrentOperation.Visible = shouldEnable
                btnStopCurrentOperation.Enabled = shouldEnable
                btnStopCurrentOperation.Text = "STOP"
                btnStopCurrentOperation.BringToFront()
            End Sub)
    End Sub

    Private Sub CompleteCancelableOperationIfActive()
        Dim wasActive As Boolean
        Dim stopRequested As Boolean
        Dim logAction As Action(Of String) = Nothing
        Dim sessionFolder As String = String.Empty
        Dim artifacts As List(Of String) = Nothing
        Dim opLabel As String = String.Empty

        SyncLock _stopStateLock
            wasActive = _activeOperationIsActive
            stopRequested = _activeOperationStopRequested
            logAction = _activeOperationLogAction
            sessionFolder = _activeOperationSessionFolder
            opLabel = _activeOperationLabel
            artifacts = _activeOperationCreatedArtifacts.ToList()

            _pendingOperationLabel = String.Empty
            _pendingOperationSessionFolder = String.Empty
            _pendingOperationLogAction = Nothing
            _activeOperationLabel = String.Empty
            _activeOperationSessionFolder = String.Empty
            _activeOperationLogAction = Nothing
            _activeOperationIsActive = False
            _activeOperationStopRequested = False
            _activeOperationCreatedArtifacts.Clear()
        End SyncLock

        RunOnUiThread(
            Sub()
                If btnStopCurrentOperation Is Nothing Then Return
                btnStopCurrentOperation.Visible = False
                btnStopCurrentOperation.Enabled = False
                btnStopCurrentOperation.Text = "STOP"
            End Sub)

        If Not wasActive Then Return

        Dim writer As Action(Of String) = If(logAction, AddressOf AppendLog)
        If stopRequested Then
            writer("[STOP][ROLLBACK][START] " & If(opLabel, "operacion"))
            PerformCancelableOperationRollback(sessionFolder, artifacts, writer)
            writer("[STOP][ROLLBACK][DONE]")
        Else
            FileBackupBeforeModifyService.ResetBackupTracking()
        End If
    End Sub

    Private Sub RegisterCreatedArtifactForCancelableOperation(artifactPath As String)
        If String.IsNullOrWhiteSpace(artifactPath) Then Return
        Dim normalized As String = artifactPath
        Try
            normalized = System.IO.Path.GetFullPath(artifactPath)
        Catch
        End Try

        SyncLock _stopStateLock
            If _activeOperationIsActive Then
                _activeOperationCreatedArtifacts.Add(normalized)
            End If
        End SyncLock
    End Sub

    Private Function IsCancelableStopRequested() As Boolean
        SyncLock _stopStateLock
            Return _activeOperationIsActive AndAlso _activeOperationStopRequested
        End SyncLock
    End Function

    Private Sub ThrowIfCancelableStopRequested()
        If IsCancelableStopRequested() Then
            Throw New OperationCanceledException("STOP solicitado por el usuario.")
        End If
    End Sub

    Private Sub btnStopCurrentOperation_Click(sender As Object, e As EventArgs)
        RequestImmediateStopForCurrentOperation()
    End Sub

    Private Sub RequestImmediateStopForCurrentOperation()
        Dim writer As Action(Of String) = Nothing
        Dim opLabel As String = String.Empty
        Dim hasWork As Boolean

        SyncLock _stopStateLock
            hasWork = _activeOperationIsActive OrElse Not String.IsNullOrWhiteSpace(_pendingOperationLabel)
            If Not hasWork Then Return

            If Not _activeOperationIsActive Then
                _activeOperationLabel = _pendingOperationLabel
                _activeOperationSessionFolder = _pendingOperationSessionFolder
                _activeOperationLogAction = _pendingOperationLogAction
                _activeOperationIsActive = True
            End If

            _activeOperationStopRequested = True
            writer = If(_activeOperationLogAction, _pendingOperationLogAction)
            opLabel = If(_activeOperationLabel, _pendingOperationLabel)
        End SyncLock

        RunOnUiThread(
            Sub()
                If btnStopCurrentOperation Is Nothing Then Return
                btnStopCurrentOperation.Enabled = False
                btnStopCurrentOperation.Text = "PARANDO..."
            End Sub)

        Dim log As Action(Of String) = If(writer, AddressOf AppendLog)
        log("[STOP][REQUEST] Cancelación inmediata solicitada para: " & If(opLabel, "operacion en curso"))
        log("[STOP][REQUEST] Se forzará cierre de Solid Edge y, al desenrollar la operación, se restaurarán backups y se borrarán artefactos del proceso.")

        Task.Run(Sub() SolidEdgeUiPolicy.TryForceCloseSolidEdge(New AppLogger(log)))
    End Sub

    Private Sub PerformCancelableOperationRollback(sessionFolder As String,
                                                   artifacts As IEnumerable(Of String),
                                                   logAction As Action(Of String))
        Dim writer As Action(Of String) = If(logAction, AddressOf AppendLog)

        Try
            FileBackupBeforeModifyService.RestoreAllCurrentRunBackups(writer)
        Catch ex As Exception
            writer("[STOP][ROLLBACK][WARN] Restaurando backups: " & ex.Message)
        End Try

        If artifacts IsNot Nothing Then
            For Each artifact In artifacts
                Try
                    If File.Exists(artifact) Then
                        File.Delete(artifact)
                        writer("[STOP][DELETE][FILE] " & artifact)
                    ElseIf Directory.Exists(artifact) Then
                        Directory.Delete(artifact, True)
                        writer("[STOP][DELETE][DIR] " & artifact)
                    End If
                Catch ex As Exception
                    writer("[STOP][DELETE][WARN] " & artifact & " :: " & ex.Message)
                End Try
            Next
        End If

        If Not String.IsNullOrWhiteSpace(sessionFolder) Then
            Try
                If Directory.Exists(sessionFolder) Then
                    Directory.Delete(sessionFolder, True)
                    writer("[STOP][DELETE][SESSION] " & sessionFolder)
                End If
            Catch ex As Exception
                writer("[STOP][DELETE][SESSION][WARN] " & ex.Message)
            End Try
        End If

        FileBackupBeforeModifyService.ResetBackupTracking()
    End Sub
End Class
