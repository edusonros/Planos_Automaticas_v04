Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO

''' <summary>
''' Antes de modificar un archivo, guarda una copia sin cambios en
''' {carpeta_del_archivo}\copias de anteriores sin modificar\{nombre}_{fecha_hora}.ext
''' </summary>
Public NotInheritable Class FileBackupBeforeModifyService
    Public Const BackupSubfolderName As String = "copias de anteriores sin modificar"

    Private Shared ReadOnly BackupLock As New Object()
    Private Shared ReadOnly BackedUpThisRun As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
    Private Shared ReadOnly BackupPathsThisRun As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)

    Private Sub New()
    End Sub

    ''' <summary>
    ''' Crea la copia de seguridad si procede. Devuelve la ruta de la copia o String.Empty.
    ''' </summary>
    Public Shared Function CreateBackupBeforeModify(sourcePath As String,
                                                    Optional logAction As Action(Of String) = Nothing) As String
        If String.IsNullOrWhiteSpace(sourcePath) OrElse Not File.Exists(sourcePath) Then Return String.Empty

        Dim fullPath As String
        Try
            fullPath = Path.GetFullPath(sourcePath)
        Catch
            Return String.Empty
        End Try

        If IsInsideBackupFolder(fullPath) Then Return String.Empty

        SyncLock BackupLock
            If BackedUpThisRun.Contains(fullPath) Then Return String.Empty
            BackedUpThisRun.Add(fullPath)
        End SyncLock

        Try
            Dim sourceDir As String = Path.GetDirectoryName(fullPath)
            If String.IsNullOrWhiteSpace(sourceDir) Then Return String.Empty

            Dim backupDir As String = Path.Combine(sourceDir, BackupSubfolderName)
            Directory.CreateDirectory(backupDir)

            Dim baseName As String = Path.GetFileNameWithoutExtension(fullPath)
            Dim extension As String = Path.GetExtension(fullPath)
            Dim stamp As String = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)
            Dim backupPath As String = Path.Combine(backupDir, baseName & "_" & stamp & extension)

            If File.Exists(backupPath) Then
                stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff", CultureInfo.InvariantCulture)
                backupPath = Path.Combine(backupDir, baseName & "_" & stamp & extension)
            End If

            File.Copy(fullPath, backupPath, False)
            SyncLock BackupLock
                BackupPathsThisRun(fullPath) = backupPath
            End SyncLock

            If logAction IsNot Nothing Then
                logAction("[BACKUP][OK] " & fullPath & " -> " & backupPath)
            End If

            Return backupPath
        Catch ex As Exception
            SyncLock BackupLock
                BackedUpThisRun.Remove(fullPath)
            End SyncLock

            If logAction IsNot Nothing Then
                logAction("[BACKUP][WARN] " & ex.Message)
            End If

            Return String.Empty
        End Try
    End Function

  ''' <summary>Respaldar si procede y devolver la ruta original para trabajar in situ.</summary>
  Public Shared Function PrepareFileForModification(sourcePath As String,
                                                    Optional logAction As Action(Of String) = Nothing) As String
    CreateBackupBeforeModify(sourcePath, logAction)
    Return sourcePath
  End Function

    Public Shared Sub ResetBackupTracking()
        SyncLock BackupLock
            BackedUpThisRun.Clear()
            BackupPathsThisRun.Clear()
        End SyncLock
    End Sub

    Public Shared Function GetCurrentRunBackups() As Dictionary(Of String, String)
        SyncLock BackupLock
            Return New Dictionary(Of String, String)(BackupPathsThisRun, StringComparer.OrdinalIgnoreCase)
        End SyncLock
    End Function

    Public Shared Sub RestoreAllCurrentRunBackups(Optional logAction As Action(Of String) = Nothing)
        Dim snapshot As Dictionary(Of String, String) = GetCurrentRunBackups()
        For Each pair In snapshot
            RestoreBackup(pair.Key, pair.Value, logAction)
        Next
    End Sub

    Public Shared Function RestoreBackup(sourcePath As String,
                                         backupPath As String,
                                         Optional logAction As Action(Of String) = Nothing) As Boolean
        If String.IsNullOrWhiteSpace(sourcePath) OrElse String.IsNullOrWhiteSpace(backupPath) Then Return False
        If Not File.Exists(backupPath) Then Return False

        Try
            Dim sourceDir As String = Path.GetDirectoryName(Path.GetFullPath(sourcePath))
            If Not String.IsNullOrWhiteSpace(sourceDir) Then
                Directory.CreateDirectory(sourceDir)
            End If
            File.Copy(backupPath, sourcePath, True)
            If logAction IsNot Nothing Then
                logAction("[BACKUP][RESTORE][OK] " & backupPath & " -> " & sourcePath)
            End If
            Return True
        Catch ex As Exception
            If logAction IsNot Nothing Then
                logAction("[BACKUP][RESTORE][WARN] " & sourcePath & " :: " & ex.Message)
            End If
            Return False
        End Try
    End Function

    Public Shared Function IsInsideBackupFolder(filePath As String) As Boolean
        If String.IsNullOrWhiteSpace(filePath) Then Return False

        Try
            Dim dir As String = Path.GetDirectoryName(Path.GetFullPath(filePath))
            If String.IsNullOrWhiteSpace(dir) Then Return False
            Return String.Equals(Path.GetFileName(dir), BackupSubfolderName, StringComparison.OrdinalIgnoreCase)
        Catch
            Return False
        End Try
    End Function
End Class
