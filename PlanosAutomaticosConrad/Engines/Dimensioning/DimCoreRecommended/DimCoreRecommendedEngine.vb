Option Strict Off

Imports SolidEdgeDraft

Public Class DimCoreRecommendedEngine
    Private ReadOnly _logger As AppLogger

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function Run(dftPath As String,
                        Optional mode As DimensioningCore.DimCoreMode = DimensioningCore.DimCoreMode.ApplyAllOrthogonalViews) As DimensioningCore.DimCoreResult
        Dim controller As New DimensioningLab.DVGeometryAuditController(AddressOf _logger.Log)
        Dim draftDoc As DraftDocument = controller.LoadDft(dftPath)
        Dim logsFolder As String = DimensioningLab.DVGeometryAuditController.GetLogsFolder(dftPath)
        Dim extractor As New DimensioningLab.DVGeom2Extractor(AddressOf _logger.Log)
        Dim snapshot As DimensioningLab.DVGeom2Snapshot = extractor.ExtractDvLinesTypedFromDraft(draftDoc, logsFolder, False)
        Dim core As New DimensioningCore.DimensioningCoreV1(AddressOf _logger.Log)
        Dim result As DimensioningCore.DimCoreResult = core.RunDimCoreV1(draftDoc, snapshot, mode)
        Try
            draftDoc.Save()
        Catch ex As Exception
            _logger.Warn("[DIMCORE_UI][SAVE][WARN] " & ex.Message)
        End Try
        Return result
    End Function
End Class
