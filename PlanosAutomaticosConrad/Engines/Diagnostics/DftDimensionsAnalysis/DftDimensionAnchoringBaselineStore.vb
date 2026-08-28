Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Runtime.Serialization.Json
Imports System.Text

Public NotInheritable Class DftDimensionAnchoringBaselineStore
    Private Sub New()
    End Sub

    Public Shared Function BuildBaselinePath(dftPath As String) As String
        If String.IsNullOrWhiteSpace(dftPath) Then Return String.Empty
        Dim folder = Path.GetDirectoryName(dftPath)
        Dim name = Path.GetFileNameWithoutExtension(dftPath)
        If String.IsNullOrWhiteSpace(folder) Then folder = Environment.CurrentDirectory
        Return Path.Combine(folder, name & "_enganche_baseline.json")
    End Function

    Public Shared Function BuildReconnectLogPath(changedDftPath As String) As String
        If String.IsNullOrWhiteSpace(changedDftPath) Then Return String.Empty
        Dim folder = Path.GetDirectoryName(changedDftPath)
        Dim name = Path.GetFileNameWithoutExtension(changedDftPath)
        If String.IsNullOrWhiteSpace(folder) Then folder = Environment.CurrentDirectory
        Return Path.Combine(folder, name & "_enganche_baseline_reconexion.txt")
    End Function

    Public Shared Sub Save(baselinePath As String, baseline As DftDimensionAnchoringBaselineFile)
        If baseline Is Nothing Then Throw New ArgumentNullException(NameOf(baseline))
        If String.IsNullOrWhiteSpace(baselinePath) Then Throw New ArgumentException("baselinePath vacio")

        baseline.EntryCount = If(baseline.Entries Is Nothing, 0, baseline.Entries.Count)
        Dim dir = Path.GetDirectoryName(baselinePath)
        If Not String.IsNullOrWhiteSpace(dir) AndAlso Not Directory.Exists(dir) Then
            Directory.CreateDirectory(dir)
        End If

        Using stream As New FileStream(baselinePath, FileMode.Create, FileAccess.Write, FileShare.Read)
            Dim serializer As New DataContractJsonSerializer(GetType(DftDimensionAnchoringBaselineFile))
            serializer.WriteObject(stream, baseline)
        End Using
    End Sub

    Public Shared Function Load(baselinePath As String) As DftDimensionAnchoringBaselineFile
        If String.IsNullOrWhiteSpace(baselinePath) OrElse Not File.Exists(baselinePath) Then
            Return Nothing
        End If
        Using stream As New FileStream(baselinePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim serializer As New DataContractJsonSerializer(GetType(DftDimensionAnchoringBaselineFile))
            Return TryCast(serializer.ReadObject(stream), DftDimensionAnchoringBaselineFile)
        End Using
    End Function

    Public Shared Function BuildExportLogText(result As DftDimensionAnchoringBaselineExportResult,
                                              baseline As DftDimensionAnchoringBaselineFile) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("[HEADER]")
        sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
        sb.AppendLine("Nombre funcion=ExportarEngancheBaselineDft")
        sb.AppendLine("DftBase=" & result.DftPath)
        sb.AppendLine("BaselinePath=" & result.BaselinePath)
        sb.AppendLine("Version Solid Edge=" & If(result.SolidEdgeVersion, ""))
        sb.AppendLine("TotalDimensionsScanned=" & result.TotalDimensionsScanned.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("EntriesExported=" & result.EntriesExported.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("EntriesSkipped=" & result.EntriesSkipped.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine()
        sb.AppendLine("[ENTRIES]")
        If baseline IsNot Nothing AndAlso baseline.Entries IsNot Nothing Then
            For Each entry In baseline.Entries
                sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                    "hoja={0} com={1} cota={2} vista={3} valor={4:0.######} estado={5} relOk={6} a0=({7:0.######},{8:0.######}) a1=({9:0.######},{10:0.######}) norm0=({11:0.######},{12:0.######}) norm1=({13:0.######},{14:0.######})",
                    entry.SheetName, entry.SheetComIndex, entry.DimensionIndex, entry.ViewName,
                    entry.NominalValue, entry.PrimaryStateAtExport, entry.RelatedValidAtExport,
                    entry.Anchor0SheetX, entry.Anchor0SheetY, entry.Anchor1SheetX, entry.Anchor1SheetY,
                    entry.Anchor0NormU, entry.Anchor0NormV, entry.Anchor1NormU, entry.Anchor1NormV))
            Next
        End If
        sb.AppendLine()
        sb.AppendLine("[SUMMARY]")
        sb.AppendLine("Success=" & result.Success.ToString(CultureInfo.InvariantCulture))
        Return sb.ToString()
    End Function
End Class
