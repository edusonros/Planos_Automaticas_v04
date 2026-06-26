Option Strict Off

Public NotInheritable Class DVGeometryAuditController
    Private Sub New()
    End Sub

    Public Shared Function GetLogsFolder(Optional dftPath As String = "") As String
        Return DimensioningLab.DVGeometryAuditController.GetLogsFolder(dftPath)
    End Function
End Class
