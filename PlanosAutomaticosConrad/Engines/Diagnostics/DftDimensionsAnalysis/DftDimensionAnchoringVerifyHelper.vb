Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports System.Runtime.InteropServices
Imports SolidEdgeDraft

''' <summary>Verificación post-ADBO / inspección de enganche de una cota en DFT.</summary>
Public NotInheritable Class DftDimensionAnchoringVerifyHelper
    Private Sub New()
    End Sub

    Public Class DimensionEngancheVerificationResult
        Public Property SheetName As String
        Public Property DimensionIndex As Integer
        Public Property DimType As String
        Public Property PrimaryState As String
        Public Property RelatedCount As Integer
        Public Property RelatedInvalid As Boolean
        Public Property RangeValid As Boolean
        Public Property ValueText As String
        Public Property HasNominalValue As Boolean
        Public Property NominalValue As Double
        Public Property BaselineNominalValue As Double
        Public Property HasBaselineNominal As Boolean
        Public Property BaselineNominalDelta As Double
        Public Property ConnectedSelectSet As Boolean
        Public Property VisualConnectionOk As Boolean
        Public Property InferredViewName As String
        Public Property Detail As String
    End Class

    Public Shared Function VerifyDimensionOnSheet(dimObj As Object,
                                                  sheetName As String,
                                                  dimensionIndex As Integer,
                                                  draft As DraftDocument,
                                                  viewSnapshots As List(Of ViewDiagnosticSnapshot),
                                                  logger As AppLogger,
                                                  Optional baselineEntry As DftDimensionAnchoringBaselineEntry = Nothing) As DimensionEngancheVerificationResult
        Dim output As New DimensionEngancheVerificationResult With {
            .SheetName = sheetName,
            .DimensionIndex = dimensionIndex
        }
        If dimObj Is Nothing Then
            output.Detail = "dimObj=Nothing"
            Return output
        End If

        Dim scratch As New DftDimensionsAnalysisResult()
        Dim snap = BuildSnapshot(dimObj, sheetName, dimensionIndex, viewSnapshots, scratch)
        output.DimType = snap.DimType
        output.PrimaryState = snap.PrimaryState
        output.RelatedCount = snap.RelatedCount
        output.RelatedInvalid = snap.RelatedInvalid
        output.RangeValid = snap.RangeValid
        output.ValueText = snap.ValueText
        output.HasNominalValue = snap.HasNominalValue
        output.NominalValue = snap.NominalValue
        output.InferredViewName = snap.InferredViewName

        If baselineEntry IsNot Nothing AndAlso baselineEntry.HasNominalValue Then
            output.HasBaselineNominal = True
            output.BaselineNominalValue = baselineEntry.NominalValue
            If snap.HasNominalValue Then
                output.BaselineNominalDelta = Math.Abs(snap.NominalValue - baselineEntry.NominalValue)
            End If
        End If

        Dim inferredView = viewSnapshots.FirstOrDefault(
            Function(v) String.Equals(v.ViewName, snap.InferredViewName, StringComparison.OrdinalIgnoreCase))
        output.ConnectedSelectSet = ProbeConnectedSelectSet(draft, inferredView, dimObj, scratch, logger)
        output.VisualConnectionOk = Not snap.RelatedInvalid AndAlso output.ConnectedSelectSet AndAlso snap.RangeValid

        Dim sb As New System.Text.StringBuilder()
        sb.Append("state=").Append(output.PrimaryState)
        sb.Append(" related=").Append(output.RelatedCount.ToString(CultureInfo.InvariantCulture))
        sb.Append(" relatedInvalid=").Append(output.RelatedInvalid.ToString(CultureInfo.InvariantCulture))
        sb.Append(" rangeValid=").Append(output.RangeValid.ToString(CultureInfo.InvariantCulture))
        sb.Append(" value=").Append(If(output.ValueText, ""))
        sb.Append(" selectSet=").Append(output.ConnectedSelectSet.ToString(CultureInfo.InvariantCulture))
        sb.Append(" visualOk=").Append(output.VisualConnectionOk.ToString(CultureInfo.InvariantCulture))
        If output.HasBaselineNominal Then
            sb.Append(" baselineNom=").Append(output.BaselineNominalValue.ToString("0.######", CultureInfo.InvariantCulture))
            sb.Append(" delta=").Append(output.BaselineNominalDelta.ToString("0.######", CultureInfo.InvariantCulture))
        End If
        output.Detail = sb.ToString()
        Log(logger, "[ANCHOR-VERIFY] hoja=" & sheetName & " cota=" & dimensionIndex.ToString(CultureInfo.InvariantCulture) & " " & output.Detail)
        Return output
    End Function

    Public Shared Function VerificarCotaEngancheDft(dftPath As String,
                                                     sheetIndex As Integer,
                                                     dimensionIndex As Integer,
                                                     logger As AppLogger,
                                                     Optional baselineEntry As DftDimensionAnchoringBaselineEntry = Nothing) As DimensionEngancheVerificationResult
        Dim empty As New DimensionEngancheVerificationResult With {
            .DimensionIndex = dimensionIndex,
            .Detail = "DFT no disponible"
        }
        If String.IsNullOrWhiteSpace(dftPath) Then Return empty

        Dim app As Object = Nothing
        Dim draftObj As Object = Nothing
        Try
            If Not SolidEdgeDraftOpener.TryAcquireDraftDocument(
                dftPath, app, draftObj, False,
                logger:=Sub(m) Log(logger, "[ANCHOR-VERIFY][DFT] " & m),
                activate:=True, visible:=True) Then
                empty.Detail = "No se pudo abrir DFT"
                Return empty
            End If

            Dim draft = TryCast(draftObj, DraftDocument)
            If draft Is Nothing Then
                empty.Detail = "No es DraftDocument"
                Return empty
            End If

            Dim sheets As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "Sheets")
            Dim sheetCount = DftDimensionsAnalysisRunner.SafeCountPublic(sheets)
            Dim si = Math.Max(1, Math.Min(sheetIndex, sheetCount))
            Dim sheet = DftDimensionsAnalysisRunner.SafeItemPublic(sheets, si)
            If sheet Is Nothing Then
                empty.Detail = "Hoja no encontrada"
                Return empty
            End If

            Dim sheetName = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Name")),
                "Sheet_" & si.ToString(CultureInfo.InvariantCulture))
            DftDimensionsAnalysisRunner.ActivateSheetPublic(sheet)

            Dim scratch As New DftDimensionsAnalysisResult With {.DftPath = dftPath}
            Dim viewSnapshots = BuildViewSnapshots(sheet, sheetName, scratch, logger)
            Dim dims = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "Dimensions")
            Dim dimCount = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
            If dimensionIndex < 1 OrElse dimensionIndex > dimCount Then
                empty.SheetName = sheetName
                empty.Detail = "Indice cota fuera de rango 1.." & dimCount.ToString(CultureInfo.InvariantCulture)
                Return empty
            End If

            Dim dimObj = DftDimensionsAnalysisRunner.SafeItemPublic(dims, dimensionIndex)
            Return VerifyDimensionOnSheet(dimObj, sheetName, dimensionIndex, draft, viewSnapshots, logger, baselineEntry)
        Finally
            TryReleaseCom(draftObj)
            TryReleaseCom(app)
        End Try
    End Function

    Private Shared Function BuildSnapshot(dimObj As Object,
                                          sheetName As String,
                                          index As Integer,
                                          viewSnapshots As List(Of ViewDiagnosticSnapshot),
                                          scratch As DftDimensionsAnalysisResult) As DimensionDiagnosticSnapshot
        Dim snap As New DimensionDiagnosticSnapshot With {.SheetName = sheetName, .Index = index}
        Dim rangeValue = DftDimensionsAnalysisRunner.ReadRangePublic(dimObj, Nothing, scratch)
        snap.RangeMinX = rangeValue.MinX : snap.RangeMaxX = rangeValue.MaxX
        snap.RangeMinY = rangeValue.MinY : snap.RangeMaxY = rangeValue.MaxY
        snap.RangeValid = rangeValue.Valid AndAlso
            (Math.Abs(rangeValue.MaxX - rangeValue.MinX) > 0.000001R OrElse Math.Abs(rangeValue.MaxY - rangeValue.MinY) > 0.000001R)

        Dim relatedCountProbe = DftDimensionsAnalysisRunner.ProbeGetRelatedCountPublic(dimObj, scratch)
        Integer.TryParse(relatedCountProbe.ValueText, snap.RelatedCount)
        DftDimensionsAnalysisRunner.ProbeRelatedObjectsDetailedPublic(dimObj, snap.RelatedCount, scratch, snap)

        Dim dimType = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Type", scratch)
        snap.DimType = If(dimType.Status = "OK", dimType.ValueText, dimType.Status)
        Dim valueProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(dimObj, "Value", scratch)
        snap.ValueText = DftDimensionsAnalysisRunner.ProbeTextPublic(valueProbe)
        snap.HasNominalValue = Double.TryParse(valueProbe.ValueText, NumberStyles.Any, CultureInfo.InvariantCulture, snap.NominalValue)

        Dim inferred = DftDisconnectedDimensionsMatcher.InferViewForDimension(snap, viewSnapshots)
        If inferred IsNot Nothing Then
            snap.InferredViewName = inferred.ViewName
            snap.InferredViewKind = inferred.ViewKind
        End If
        snap.PrimaryState = DftDisconnectedDimensionsMatcher.ClassifyPrimaryState(snap)
        Return snap
    End Function

    Private Shared Function ProbeConnectedSelectSet(draft As DraftDocument,
                                                    view As ViewDiagnosticSnapshot,
                                                    dimObj As Object,
                                                    scratch As DftDimensionsAnalysisResult,
                                                    logger As AppLogger) As Boolean
        If draft Is Nothing OrElse view Is Nothing OrElse view.ViewObject Is Nothing OrElse dimObj Is Nothing Then Return False
        Try
            Dim selectSet As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(draft, "SelectSet")
            If selectSet Is Nothing Then Return False

            Dim beforeCount = DftDimensionsAnalysisRunner.SafeCountPublic(selectSet)
            Try
                CallByName(view.ViewObject, "AddConnectedDimensionsToSelectSet", CallType.Method)
            Catch ex As Exception
                Log(logger, "[ANCHOR-VERIFY][SELECTSET] fail=" & ex.Message)
                Return False
            End Try

            Dim found = IsObjectInSelectSet(selectSet, dimObj)
            RestoreSelectSet(selectSet, beforeCount)
            Return found
        Catch ex As Exception
            scratch.ComErrors += 1
            Log(logger, "[ANCHOR-VERIFY][SELECTSET] error=" & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Function IsObjectInSelectSet(selectSet As Object, target As Object) As Boolean
        If selectSet Is Nothing OrElse target Is Nothing Then Return False
        Dim count = DftDimensionsAnalysisRunner.SafeCountPublic(selectSet)
        For i As Integer = 1 To count
            Dim item = DftDimensionsAnalysisRunner.SafeItemPublic(selectSet, i)
            If Object.ReferenceEquals(item, target) Then Return True
        Next
        Return False
    End Function

    Private Shared Sub RestoreSelectSet(selectSet As Object, beforeCount As Integer)
        If selectSet Is Nothing Then Return
        Try
            Dim afterCount = DftDimensionsAnalysisRunner.SafeCountPublic(selectSet)
            For i As Integer = afterCount To beforeCount + 1 Step -1
                Try
                    CallByName(selectSet, "Remove", CallType.Method, i)
                Catch
                End Try
            Next
        Catch
        End Try
    End Sub

    Private Shared Function BuildViewSnapshots(sheet As Object,
                                               sheetName As String,
                                               scratch As DftDimensionsAnalysisResult,
                                               logger As AppLogger) As List(Of ViewDiagnosticSnapshot)
        Dim snapshots As New List(Of ViewDiagnosticSnapshot)()
        Dim views As Object = DftDimensionsAnalysisRunner.CallByNameSafePublic(sheet, "DrawingViews")
        Dim viewCount = DftDimensionsAnalysisRunner.SafeCountPublic(views)
        For vi As Integer = 1 To viewCount
            Dim dv = DftDimensionsAnalysisRunner.SafeItemPublic(views, vi)
            If dv Is Nothing Then Continue For
            Dim viewName = DftDimensionsAnalysisRunner.FirstNonEmptyPublic(
                DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "Name")),
                "View_" & vi.ToString(CultureInfo.InvariantCulture))
            Dim viewTypeText = DftDimensionsAnalysisRunner.SafeStringPublic(DftDimensionsAnalysisRunner.CallByNameSafePublic(dv, "DrawingViewType"))
            Dim geom = DrawingViewGeometryExtractor.Extract(dv, logger)
            Dim viewRange = DftDimensionsAnalysisRunner.ReadRangePublic(dv, geom, scratch)
            Dim kind = DftDimensionsAnalysisRunner.EstimateViewKindPublic(viewName, viewTypeText)
            snapshots.Add(New ViewDiagnosticSnapshot With {
                .SheetName = sheetName,
                .ViewIndex = vi,
                .ViewName = viewName,
                .ViewKind = kind,
                .IsIsometric = (kind = "ISOMETRIC"),
                .MinX = If(viewRange.Valid, Math.Min(viewRange.MinX, viewRange.MaxX), 0R),
                .MinY = If(viewRange.Valid, Math.Min(viewRange.MinY, viewRange.MaxY), 0R),
                .MaxX = If(viewRange.Valid, Math.Max(viewRange.MinX, viewRange.MaxX), 0R),
                .MaxY = If(viewRange.Valid, Math.Max(viewRange.MinY, viewRange.MaxY), 0R),
                .BboxValid = viewRange.Valid,
                .Geometry = geom,
                .ViewObject = dv
            })
        Next
        Return snapshots
    End Function

    Private Shared Sub Log(logger As AppLogger, message As String)
        If logger Is Nothing Then Return
        logger.Log(message)
    End Sub

    Private Shared Sub TryReleaseCom(obj As Object)
        If obj Is Nothing Then Return
        Try
            If Marshal.IsComObject(obj) Then Marshal.ReleaseComObject(obj)
        Catch
        End Try
    End Sub
End Class
