Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text

''' <summary>
''' Directorio maestro de salida: C:\logs y planos nuevos\{fecha_hora}\archivo.ext
''' Los nombres de archivo se conservan sin prefijos ni sufijos numerados.
''' </summary>
Public NotInheritable Class MasterOutputPathService
    Public Const DefaultRootFolder As String = "C:\logs y planos nuevos"

    Private Shared ReadOnly SessionLock As New Object()
    Private Shared _configuredRootFolder As String = DefaultRootFolder
    Private Shared _currentSessionFolder As String = String.Empty

    Public Shared ReadOnly Property RootFolder As String
        Get
            SyncLock SessionLock
                Return If(String.IsNullOrWhiteSpace(_configuredRootFolder), DefaultRootFolder, _configuredRootFolder)
            End SyncLock
        End Get
    End Property

    Public Shared Sub SetConfiguredRootFolder(folderPath As String)
        SyncLock SessionLock
            If String.IsNullOrWhiteSpace(folderPath) Then
                _configuredRootFolder = DefaultRootFolder
            Else
                _configuredRootFolder = folderPath.Trim()
            End If
        End SyncLock
    End Sub

    Private Sub New()
    End Sub

    Public Shared ReadOnly Property CurrentSessionFolder As String
        Get
            SyncLock SessionLock
                Return _currentSessionFolder
            End SyncLock
        End Get
    End Property

    Public Shared Function BeginSession(Optional useLabel As String = Nothing) As String
        SyncLock SessionLock
            Directory.CreateDirectory(RootFolder)

            Dim stamp As String = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)
            Dim folderName As String = stamp
            If Not String.IsNullOrWhiteSpace(useLabel) Then
                folderName &= "_" & SanitizeLabel(useLabel)
            End If

            _currentSessionFolder = Path.Combine(RootFolder, folderName)
            Directory.CreateDirectory(_currentSessionFolder)
            Return _currentSessionFolder
        End SyncLock
    End Function

    Public Shared Function GetSessionFolder() As String
        SyncLock SessionLock
            If String.IsNullOrWhiteSpace(_currentSessionFolder) Then
                BeginSession()
            End If
            Return _currentSessionFolder
        End SyncLock
    End Function

    Public Shared Function EnsureRootFolder() As String
        Directory.CreateDirectory(RootFolder)
        Return RootFolder
    End Function

    Public Shared Function BuildPath(fileName As String) As String
        If String.IsNullOrWhiteSpace(fileName) Then Return String.Empty
        Return Path.Combine(GetSessionFolder(), Path.GetFileName(fileName))
    End Function

    Public Shared Function BuildPathForModel(modelPath As String) As String
        If String.IsNullOrWhiteSpace(modelPath) Then Return String.Empty
        Return BuildPath(Path.GetFileNameWithoutExtension(modelPath) & ".dft")
    End Function

    Public Shared Function BuildTextLogPath(sourcePath As String) As String
        If String.IsNullOrWhiteSpace(sourcePath) Then Return BuildPath("log.txt")
        Return BuildPath(Path.GetFileNameWithoutExtension(sourcePath) & ".txt")
    End Function

    Public Shared Function BuildCsvPath(sourcePath As String) As String
        If String.IsNullOrWhiteSpace(sourcePath) Then Return BuildPath("datos.csv")
        Return BuildPath(Path.GetFileNameWithoutExtension(sourcePath) & ".csv")
    End Function

    Public Shared Function BuildGlobalSummaryPath(summaryFileName As String) As String
        If String.IsNullOrWhiteSpace(summaryFileName) Then summaryFileName = "resumen.txt"
        Return BuildPath(summaryFileName)
    End Function

    Public Shared Function CopySourceToSession(sourcePath As String) As String
        If String.IsNullOrWhiteSpace(sourcePath) OrElse Not File.Exists(sourcePath) Then
            Throw New FileNotFoundException("No se encontro el archivo origen.", sourcePath)
        End If

        Dim destinationPath As String = BuildPath(Path.GetFileName(sourcePath))
        File.Copy(sourcePath, destinationPath, True)
        Return destinationPath
    End Function

  Public Shared Function IsInsideCurrentSession(filePath As String) As Boolean
    If String.IsNullOrWhiteSpace(filePath) OrElse String.IsNullOrWhiteSpace(CurrentSessionFolder) Then Return False
    Try
      Dim normalizedFile = Path.GetFullPath(filePath)
      Dim normalizedSession = Path.GetFullPath(CurrentSessionFolder)
      Return normalizedFile.StartsWith(normalizedSession, StringComparison.OrdinalIgnoreCase)
    Catch
      Return False
    End Try
  End Function

  ''' <summary>
  ''' Respaldar el archivo junto al original y devolver la misma ruta para modificar in situ.
  ''' La carpeta de sesión queda reservada para logs y archivos nuevos generados.
  ''' </summary>
  Public Shared Function ResolveWorkingCopy(sourcePath As String) As String
    Return FileBackupBeforeModifyService.PrepareFileForModification(sourcePath)
  End Function

    Private Shared Function SanitizeLabel(value As String) As String
        Dim text As String = If(value, "uso").Trim().ToLowerInvariant()
        If text.Length = 0 Then text = "uso"

        Dim invalid = Path.GetInvalidFileNameChars()
        Dim sb As New StringBuilder(text.Length)
        For Each ch In text
            If Array.IndexOf(invalid, ch) >= 0 OrElse ch = " "c Then
                sb.Append("_"c)
            Else
                sb.Append(ch)
            End If
        Next

        Dim cleaned As String = sb.ToString().Trim("_"c)
        If cleaned.Length = 0 Then cleaned = "uso"
        If cleaned.Length > 40 Then cleaned = cleaned.Substring(0, 40)
        Return cleaned
    End Function
End Class
