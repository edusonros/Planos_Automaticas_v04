Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports SolidEdgeDraft

Public Enum DrawingViewDimensionRole
    MainOrPatternView = 0
    OrthographicRight = 1
    OrthographicLeft = 2
    OrthographicBelow = 3
    OrthographicAbove = 4
    FlatPattern = 5
    OtherOrthographic = 6
    Isometric = 7
    Dimetric = 8
    Trimetric = 9
    NonDimensionable = 10
End Enum

Public Class DrawingViewDimensionClassification
    Public Property SheetName As String = ""
    Public Property ViewName As String = ""
    Public Property Role As DrawingViewDimensionRole = DrawingViewDimensionRole.NonDimensionable
    Public Property Reason As String = ""
    Public Property SkipReason As String = ""
    Public Property Dimensionable As Boolean
    Public Property TotalLines As Integer
    Public Property HorizontalLines As Integer
    Public Property VerticalLines As Integer
    Public Property InclinedLines As Integer
    Public Property InclinedRatio As Double
    Public Property UsableCircles As Integer
    Public Property SheetCenterX As Double
    Public Property SheetCenterY As Double
    Public Property ScaleFactor As Double
End Class

Friend Class DimMultiviewRunSummary
    Public Property ViewName As String = ""
    Public Property Role As String = ""
    Public Property Planned As Integer
    Public Property Created As Integer
    Public Property Kept As Integer
    Public Property Failed As Integer
    Public Property Skipped As Integer
End Class

Public Class DimPatternRecommendedEngine
    Private ReadOnly _logger As AppLogger

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function Run(dftPath As String,
                        Optional mode As DimensioningCore.DimPatternMode = DimensioningCore.DimPatternMode.TestCreatePatternCurrentView) As DimensioningCore.DimPatternResult
        Dim controller As New DimensioningLab.DVGeometryAuditController(AddressOf _logger.Log)
        Dim draftDoc As DraftDocument = controller.LoadDft(dftPath)
        Dim logsFolder As String = DimensioningLab.DVGeometryAuditController.GetLogsFolder(dftPath)
        Dim extractor As New DimensioningLab.DVGeom2Extractor(AddressOf _logger.Log)

        _logger.Log("[DIMPATTERN_UI][START] path=" & dftPath)
        Dim lineSnapshotCurrent As DimensioningLab.DVGeom2Snapshot = extractor.ExtractDvLinesTypedFromDraft(draftDoc, logsFolder, False)
        Dim classifications = ClassifyDrawingViewsForDimensioning(lineSnapshotCurrent, extractor, logsFolder)
        Dim candidateViews = SelectDimPatternCandidateViews(lineSnapshotCurrent)
        If candidateViews.Count = 0 Then
            Throw New InvalidOperationException("DIMPATTERN no encuentra vistas ortogonales aceptadas por DVGEOM2.")
        End If

        Dim selectedView As DimensioningLab.DVGeom2ViewInfo = Nothing
        Dim circleSnapshotCurrent As DimensioningLab.DVGeom2CircleSnapshot = Nothing

        For Each candidateView In candidateViews
            _logger.Log("[DIMPATTERN_UI][VIEW][TRY] name=" & candidateView.ViewName)
            Dim candidateCircles = extractor.ExtractDVCirclesTypedFromView(candidateView, logsFolder)
            _logger.Log("[DIMPATTERN_UI][VIEW][CIRCLES] name=" & candidateView.ViewName &
                        " total=" & candidateCircles.TotalCircles.ToString() &
                        " usable=" & candidateCircles.UsableCircles.ToString())
            If candidateCircles.UsableCircles > 0 Then
                selectedView = candidateView
                circleSnapshotCurrent = candidateCircles
                Exit For
            End If
        Next

        If selectedView Is Nothing OrElse circleSnapshotCurrent Is Nothing Then
            _logger.Warn("[DIMPATTERN_UI][VIEW][WARN] Ninguna vista ortogonal candidata contiene círculos utilizables.")
            Throw New InvalidOperationException("DIMPATTERN no encuentra una vista ortogonal con agujeros utilizables.")
        End If

        _logger.Log("[DIMPATTERN_UI][VIEW] name=" & selectedView.ViewName)
        Dim lineSnapshotCompat = MapLineSnapshot(lineSnapshotCurrent)
        Dim circleSnapshotCompat = MapCircleSnapshot(circleSnapshotCurrent)

        Dim core As New DimensioningCore.DimensioningHolePatternCoreV21(AddressOf _logger.Log)
        Dim result As DimensioningCore.DimPatternResult = core.Run(draftDoc, lineSnapshotCompat, circleSnapshotCompat, mode)
        Dim multiviewSummaries = RunAllDimensionableViews(draftDoc,
                                                          lineSnapshotCurrent,
                                                          lineSnapshotCompat,
                                                          classifications,
                                                          selectedView,
                                                          extractor,
                                                          logsFolder,
                                                          core,
                                                          mode,
                                                          result)
        _logger.Log("[DIMMULTIVIEW][ENABLED] scope=four_model_views_main_right_below_flat selectedMainView=" & selectedView.ViewName &
                    " summaries=" & multiviewSummaries.Count.ToString(CultureInfo.InvariantCulture))

        Try
            draftDoc.Save()
        Catch ex As Exception
            _logger.Warn("[DIMPATTERN_UI][SAVE][WARN] " & ex.Message)
        End Try

        _logger.Log("[DIMPATTERN_UI][RESULT] success=" & result.Success.ToString() & " reason=" & result.Reason)
        Return result
    End Function

    Private Function RunAllDimensionableViews(draftDoc As DraftDocument,
                                             lineSnapshotSource As DimensioningLab.DVGeom2Snapshot,
                                             lineSnapshotCompat As Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2Snapshot,
                                             classifications As IList(Of DrawingViewDimensionClassification),
                                             selectedMainView As DimensioningLab.DVGeom2ViewInfo,
                                             extractor As DimensioningLab.DVGeom2Extractor,
                                             logsFolder As String,
                                             core As DimensioningCore.DimensioningHolePatternCoreV21,
                                             mode As DimensioningCore.DimPatternMode,
                                             mainResult As DimensioningCore.DimPatternResult) As List(Of DimMultiviewRunSummary)
        Dim summaries As New List(Of DimMultiviewRunSummary)()
        If classifications Is Nothing OrElse lineSnapshotCompat Is Nothing OrElse core Is Nothing Then Return summaries

        Dim shouldCreateContours = mode = DimensioningCore.DimPatternMode.TestCreatePatternCurrentView OrElse
                                  mode = DimensioningCore.DimPatternMode.TestPatternCurrentView OrElse
                                  mode = DimensioningCore.DimPatternMode.ApplyPatternCurrentView
        Dim mainViewName = If(selectedMainView Is Nothing, "", selectedMainView.ViewName)
        Dim mainTotals = ComputeViewOuterTotals(lineSnapshotCompat, If(selectedMainView Is Nothing, Nothing, selectedMainView.SheetName), mainViewName)

        For Each c In classifications
            If c Is Nothing Then Continue For
            Dim summary As New DimMultiviewRunSummary With {
                .ViewName = c.ViewName,
                .Role = c.Role.ToString()
            }

            If c.Role = DrawingViewDimensionRole.MainOrPatternView OrElse String.Equals(c.ViewName, mainViewName, StringComparison.OrdinalIgnoreCase) Then
                summary.Planned = CountMainPlannedItems(mainResult)
                summary.Created = CountMainCreatedItems(mainResult)
                summary.Kept = summary.Created
                summary.Failed = If(mainResult Is Nothing, 1, mainResult.FailedCount)
                summaries.Add(summary)
                LogMultiviewSummaryView(summary)
                Continue For
            End If

            If Not c.Dimensionable OrElse Not IsDimensionableRole(c.Role) Then
                summary.Skipped = 1
                summaries.Add(summary)
                _logger.Log("[DIMMULTIVIEW][SUMMARY][VIEW] view=" & c.ViewName &
                            " role=" & c.Role.ToString() &
                            " planned=0 created=0 skipped=1")
                Continue For
            End If

            If Not IsCurrentMultiviewScopeRole(c.Role) Then
                summary.Skipped = 1
                summaries.Add(summary)
                _logger.Log("[DIMMULTIVIEW][SUMMARY][VIEW] view=" & c.ViewName &
                            " role=" & c.Role.ToString() &
                            " planned=0 created=0 kept=0 failed=0 skipped=1 reason=phase_scope_main_right_below_flat_only")
                Continue For
            End If

            If Not shouldCreateContours Then
                summary.Skipped = 1
                summaries.Add(summary)
                _logger.Log("[DIMMULTIVIEW][SUMMARY][VIEW] view=" & c.ViewName &
                            " role=" & c.Role.ToString() &
                            " planned=0 created=0 kept=0 failed=0 skipped=1 reason=mode_no_contour_creation")
                Continue For
            End If

            Dim compatView = FindCompatView(lineSnapshotCompat, c.SheetName, c.ViewName)
            If compatView Is Nothing Then
                summary.Failed = 1
                summaries.Add(summary)
                _logger.Log("[DIMMULTIVIEW][SUMMARY][VIEW] view=" & c.ViewName &
                            " role=" & c.Role.ToString() &
                            " planned=0 created=0 kept=0 failed=1 reason=compat_view_missing")
                Continue For
            End If

            Dim viewLines = lineSnapshotCompat.Lines.
                Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso
                                  String.Equals(l.ViewName, compatView.ViewName, StringComparison.OrdinalIgnoreCase) AndAlso
                                  String.Equals(l.SheetName, compatView.SheetName, StringComparison.OrdinalIgnoreCase)).
                ToList()

            If c.Role = DrawingViewDimensionRole.FlatPattern Then
                _logger.Log("[DIMPATTERN][FLAT_VIEW_ENTER] view=" & c.ViewName)
                _logger.Log("[DIMPATTERN][FLAT_VIEW_CLASSIFY] view=" & c.ViewName &
                            " reason=" & c.Reason)
                Dim sourceView = FindSourceView(lineSnapshotSource, c.SheetName, c.ViewName)
                If sourceView Is Nothing OrElse extractor Is Nothing Then
                    summary.Failed = 1
                    summaries.Add(summary)
                    _logger.Log("[DIMPATTERN][FLAT_DIM_FAIL] name=(all) reason=source_view_or_extractor_missing")
                    _logger.Log("[DIMPATTERN][FLAT_VIEW_SUMMARY] planned=0 created=0 skipped=0")
                    LogMultiviewSummaryView(summary)
                    Continue For
                End If

                Dim flatCircles = extractor.ExtractDVCirclesTypedFromView(sourceView, logsFolder)
                _logger.Log("[DIMPATTERN][FLAT_HOLES] count=" & If(flatCircles Is Nothing, 0, flatCircles.UsableCircles).ToString(CultureInfo.InvariantCulture))
                If flatCircles Is Nothing OrElse flatCircles.UsableCircles <= 0 Then
                    summary.Skipped = 1
                    summaries.Add(summary)
                    _logger.Log("[DIMPATTERN][FLAT_DIM_FAIL] name=(all) reason=no_usable_flat_holes")
                    _logger.Log("[DIMPATTERN][FLAT_VIEW_SUMMARY] planned=0 created=0 skipped=1")
                    LogMultiviewSummaryView(summary)
                    Continue For
                End If

                Dim flatResult = core.RunFlatPatternView(draftDoc,
                                                         lineSnapshotCompat,
                                                         MapCircleSnapshot(flatCircles),
                                                         mode)
                summary.Planned = CountMainPlannedItems(flatResult)
                summary.Created = CountMainCreatedItems(flatResult)
                summary.Kept = summary.Created
                summary.Failed = If(flatResult Is Nothing, 1, flatResult.FailedCount)
                summaries.Add(summary)
                _logger.Log("[DIMPATTERN][FLAT_VIEW_SUMMARY] planned=" & summary.Planned.ToString(CultureInfo.InvariantCulture) &
                            " created=" & summary.Created.ToString(CultureInfo.InvariantCulture) &
                            " skipped=0")
                LogMultiviewSummaryView(summary)
                Continue For
            End If

            If c.Role = DrawingViewDimensionRole.OrthographicBelow Then
                _logger.Log("[DIMMULTIVIEW][BELOW_VIEW_ENTER] view=" & c.ViewName)
            End If

            Dim contourResult = core.CreateOrthographicContourDimensions(draftDoc,
                                                                         compatView,
                                                                         viewLines,
                                                                         c.Role.ToString(),
                                                                         mainTotals.Item1,
                                                                         mainTotals.Item2,
                                                                         lineSnapshotCompat.LogsFolder)
            summary.Planned = If(contourResult Is Nothing, 0, contourResult.PlannedCount)
            summary.Created = If(contourResult Is Nothing, 0, contourResult.CreatedCount)
            summary.Kept = If(contourResult Is Nothing, 0, contourResult.KeptCount)
            summary.Failed = If(contourResult Is Nothing, 1, contourResult.FailedCount)
            summary.Skipped = If(contourResult Is Nothing, 0, contourResult.SkippedCount)
            summaries.Add(summary)
            If c.Role = DrawingViewDimensionRole.OrthographicBelow Then
                _logger.Log("[DIMMULTIVIEW][BELOW_VIEW_SUMMARY] view=" & c.ViewName &
                            " planned=" & summary.Planned.ToString(CultureInfo.InvariantCulture) &
                            " created=" & summary.Created.ToString(CultureInfo.InvariantCulture) &
                            " skipped=" & summary.Skipped.ToString(CultureInfo.InvariantCulture))
            End If
            LogMultiviewSummaryView(summary)
        Next

        Dim viewsSkipped = summaries.Where(Function(s) s.Skipped > 0).Count()
        Dim viewsDimensioned = summaries.Where(Function(s) s.Created > 0).Count()
        Dim planned = summaries.Sum(Function(s) s.Planned)
        Dim created = summaries.Sum(Function(s) s.Created)
        Dim kept = summaries.Sum(Function(s) s.Kept)
        Dim failed = summaries.Sum(Function(s) s.Failed)
        Dim success = (mainResult IsNot Nothing AndAlso mainResult.Success AndAlso failed = 0)
        _logger.Log("[DIMMULTIVIEW][SUMMARY][GLOBAL] viewsTotal=" & summaries.Count.ToString(CultureInfo.InvariantCulture) &
                    " viewsDimensioned=" & viewsDimensioned.ToString(CultureInfo.InvariantCulture) &
                    " viewsSkipped=" & viewsSkipped.ToString(CultureInfo.InvariantCulture) &
                    " planned=" & planned.ToString(CultureInfo.InvariantCulture) &
                    " created=" & created.ToString(CultureInfo.InvariantCulture) &
                    " kept=" & kept.ToString(CultureInfo.InvariantCulture) &
                    " failed=" & failed.ToString(CultureInfo.InvariantCulture) &
                    " success=" & success.ToString())
        Return summaries
    End Function

    Private Sub LogMultiviewSummaryView(summary As DimMultiviewRunSummary)
        If summary Is Nothing Then Return
        _logger.Log("[DIMMULTIVIEW][SUMMARY][VIEW] view=" & summary.ViewName &
                    " role=" & summary.Role &
                    " planned=" & summary.Planned.ToString(CultureInfo.InvariantCulture) &
                    " created=" & summary.Created.ToString(CultureInfo.InvariantCulture) &
                    " kept=" & summary.Kept.ToString(CultureInfo.InvariantCulture) &
                    " failed=" & summary.Failed.ToString(CultureInfo.InvariantCulture) &
                    If(summary.Skipped > 0, " skipped=" & summary.Skipped.ToString(CultureInfo.InvariantCulture), ""))
    End Sub

    Private Shared Function FindCompatView(snapshot As Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2Snapshot,
                                           sheetName As String,
                                           viewName As String) As Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2ViewInfo
        If snapshot Is Nothing OrElse snapshot.Views Is Nothing Then Return Nothing
        Return snapshot.Views.FirstOrDefault(Function(v) v IsNot Nothing AndAlso
                                                        String.Equals(v.ViewName, viewName, StringComparison.OrdinalIgnoreCase) AndAlso
                                                        String.Equals(v.SheetName, sheetName, StringComparison.OrdinalIgnoreCase))
    End Function

    Private Shared Function FindSourceView(snapshot As DimensioningLab.DVGeom2Snapshot,
                                           sheetName As String,
                                           viewName As String) As DimensioningLab.DVGeom2ViewInfo
        If snapshot Is Nothing OrElse snapshot.Views Is Nothing Then Return Nothing
        Return snapshot.Views.FirstOrDefault(Function(v) v IsNot Nothing AndAlso
                                                        String.Equals(v.ViewName, viewName, StringComparison.OrdinalIgnoreCase) AndAlso
                                                        String.Equals(v.SheetName, sheetName, StringComparison.OrdinalIgnoreCase))
    End Function

    Private Shared Function IsCurrentMultiviewScopeRole(role As DrawingViewDimensionRole) As Boolean
        Return role = DrawingViewDimensionRole.OrthographicRight OrElse
               role = DrawingViewDimensionRole.OrthographicBelow OrElse
               role = DrawingViewDimensionRole.FlatPattern
    End Function

    Private Shared Function ComputeViewOuterTotals(snapshot As Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2Snapshot,
                                                   sheetName As String,
                                                   viewName As String) As Tuple(Of Double, Double)
        If snapshot Is Nothing OrElse snapshot.Lines Is Nothing Then Return Tuple.Create(Double.NaN, Double.NaN)
        Dim lines = snapshot.Lines.Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso
                                                    String.Equals(l.ViewName, viewName, StringComparison.OrdinalIgnoreCase) AndAlso
                                                    (String.IsNullOrWhiteSpace(sheetName) OrElse String.Equals(l.SheetName, sheetName, StringComparison.OrdinalIgnoreCase))).ToList()
        Dim verticals = lines.Where(Function(l) String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase)).ToList()
        Dim horizontals = lines.Where(Function(l) String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase)).ToList()
        Dim totalH As Double = Double.NaN
        Dim totalV As Double = Double.NaN
        If verticals.Count >= 2 Then
            totalH = verticals.Max(Function(l) (l.RawStartX + l.RawEndX) / 2.0R) - verticals.Min(Function(l) (l.RawStartX + l.RawEndX) / 2.0R)
            totalH = Math.Abs(totalH)
        End If
        If horizontals.Count >= 2 Then
            totalV = horizontals.Max(Function(l) (l.RawStartY + l.RawEndY) / 2.0R) - horizontals.Min(Function(l) (l.RawStartY + l.RawEndY) / 2.0R)
            totalV = Math.Abs(totalV)
        End If
        Return Tuple.Create(totalH, totalV)
    End Function

    Private Shared Function CountMainPlannedItems(result As DimensioningCore.DimPatternResult) As Integer
        If result Is Nothing OrElse result.Plan Is Nothing Then Return 0
        Return result.Plan.PlannedDimensions.Count +
               result.Plan.PlannedDiameterDimensions.Count +
               result.Plan.PlannedAnnotations.Count +
               result.Plan.PlannedCenterlines.Count
    End Function

    Private Shared Function CountMainCreatedItems(result As DimensioningCore.DimPatternResult) As Integer
        If result Is Nothing Then Return 0
        Return result.ChainOk + result.ChainYOk + result.DiameterOk + result.NotesOk + If(result.AxisOk, 1, 0)
    End Function

    Public Function ClassifyOnly(dftPath As String) As List(Of DrawingViewDimensionClassification)
        Dim controller As New DimensioningLab.DVGeometryAuditController(AddressOf _logger.Log)
        Dim draftDoc As DraftDocument = controller.LoadDft(dftPath)
        Dim logsFolder As String = DimensioningLab.DVGeometryAuditController.GetLogsFolder(dftPath)
        Dim extractor As New DimensioningLab.DVGeom2Extractor(AddressOf _logger.Log)

        _logger.Log("[DIMMULTIVIEW][ENTER] mode=classify_only path=" & dftPath)
        Dim lineSnapshotCurrent As DimensioningLab.DVGeom2Snapshot = extractor.ExtractDvLinesTypedFromDraft(draftDoc, logsFolder, False)
        Return ClassifyDrawingViewsForDimensioning(lineSnapshotCurrent, extractor, logsFolder)
    End Function

    Private Function ClassifyDrawingViewsForDimensioning(lineSnapshot As DimensioningLab.DVGeom2Snapshot,
                                                         extractor As DimensioningLab.DVGeom2Extractor,
                                                         logsFolder As String) As List(Of DrawingViewDimensionClassification)
        Dim result As New List(Of DrawingViewDimensionClassification)()
        _logger.Log("[DIMMULTIVIEW][ENTER] mode=view_classification")
        _logger.Log("[DIMMULTIVIEW][VIEW_CLASSIFY_ENTER]")
        If lineSnapshot Is Nothing OrElse lineSnapshot.Views Is Nothing Then
            _logger.Log("[DIMMULTIVIEW][VIEW_CLASSIFY_SUMMARY] total=0 dimensionable=0 skipped=0")
            Return result
        End If

        For Each viewInfo In lineSnapshot.Views.Where(Function(v) v IsNot Nothing)
            Dim item = ClassifySingleDrawingView(viewInfo, extractor, logsFolder)
            result.Add(item)
        Next

        PromoteMainAndOrthographicRelativeRoles(result)

        For Each item In result
            _logger.Log("[DIMMULTIVIEW][VIEW_CLASSIFY_ROLE] view=" & item.ViewName &
                        " role=" & item.Role.ToString() &
                        " reason=" & item.Reason)
            If Not item.Dimensionable Then
                _logger.Log("[DIMMULTIVIEW][VIEW_CLASSIFY_SKIP_REASON] view=" & item.ViewName &
                            " reason=" & item.SkipReason)
            End If
        Next

        Dim dimensionable = result.Where(Function(v) v.Dimensionable).Count()
        Dim skipped = result.Count - dimensionable
        _logger.Log("[DIMMULTIVIEW][VIEW_CLASSIFY_SUMMARY] total=" & result.Count.ToString(CultureInfo.InvariantCulture) &
                    " dimensionable=" & dimensionable.ToString(CultureInfo.InvariantCulture) &
                    " skipped=" & skipped.ToString(CultureInfo.InvariantCulture))
        Return result
    End Function

    Private Function ClassifySingleDrawingView(viewInfo As DimensioningLab.DVGeom2ViewInfo,
                                               extractor As DimensioningLab.DVGeom2Extractor,
                                               logsFolder As String) As DrawingViewDimensionClassification
        Dim viewName = If(viewInfo Is Nothing, "", viewInfo.ViewName)
        Dim item As New DrawingViewDimensionClassification With {
            .SheetName = If(viewInfo Is Nothing, "", viewInfo.SheetName),
            .ViewName = viewName,
            .TotalLines = If(viewInfo Is Nothing, 0, viewInfo.TotalLines),
            .HorizontalLines = If(viewInfo Is Nothing, 0, viewInfo.HorizontalLines),
            .VerticalLines = If(viewInfo Is Nothing, 0, viewInfo.VerticalLines),
            .InclinedLines = If(viewInfo Is Nothing, 0, viewInfo.InclinedLines)
        }

        item.InclinedRatio = CDbl(item.InclinedLines) / CDbl(Math.Max(1, item.TotalLines))
        item.SheetCenterX = AverageNullable(viewInfo.SheetMinX, viewInfo.SheetMaxX)
        item.SheetCenterY = AverageNullable(viewInfo.SheetMinY, viewInfo.SheetMaxY)
        item.ScaleFactor = If(viewInfo Is Nothing, 0.0R, viewInfo.ScaleFactor)
        item.UsableCircles = CountUsableCircles(viewInfo, extractor, logsFolder)

        _logger.Log("[DIMMULTIVIEW][VIEW_CLASSIFY_CANDIDATE] view=" & viewName &
                    " sheet=" & item.SheetName)
        _logger.Log("[DIMMULTIVIEW][VIEW_CLASSIFY_GEOMETRY_STATS] view=" & viewName &
                    " total=" & item.TotalLines.ToString(CultureInfo.InvariantCulture) &
                    " h=" & item.HorizontalLines.ToString(CultureInfo.InvariantCulture) &
                    " v=" & item.VerticalLines.ToString(CultureInfo.InvariantCulture) &
                    " inclined=" & item.InclinedLines.ToString(CultureInfo.InvariantCulture) &
                    " inclinedRatio=" & item.InclinedRatio.ToString("0.###", CultureInfo.InvariantCulture) &
                    " circles=" & item.UsableCircles.ToString(CultureInfo.InvariantCulture))

        Dim nameReason As String = ""
        Dim namedRole = ClassifyByViewName(viewName, nameReason)
        If namedRole.HasValue Then
            item.Role = namedRole.Value
            item.Dimensionable = IsDimensionableRole(item.Role)
            item.Reason = nameReason
            item.SkipReason = If(item.Dimensionable, "", nameReason)
            Return item
        End If

        If viewInfo Is Nothing OrElse item.TotalLines <= 0 OrElse Not HasSheetBounds(viewInfo) Then
            item.Role = DrawingViewDimensionRole.NonDimensionable
            item.Dimensionable = False
            item.Reason = "missing_usable_geometry_or_sheet_bounds"
            item.SkipReason = item.Reason
            Return item
        End If

        If item.InclinedLines >= 6 AndAlso item.InclinedRatio > 0.35R Then
            item.Role = DrawingViewDimensionRole.Isometric
            item.Dimensionable = False
            item.Reason = "inclined_lines_" & item.InclinedLines.ToString(CultureInfo.InvariantCulture)
            item.SkipReason = "isometric_dimetric_trimetric_skipped"
            Return item
        End If

        If item.HorizontalLines > 0 AndAlso item.VerticalLines > 0 AndAlso item.InclinedRatio <= 0.2R Then
            item.Role = If(IsFlatPatternName(viewName), DrawingViewDimensionRole.FlatPattern, DrawingViewDimensionRole.OtherOrthographic)
            item.Dimensionable = True
            item.Reason = If(item.UsableCircles > 0, "orthographic_with_holes_" & item.UsableCircles.ToString(CultureInfo.InvariantCulture), "orthographic_hv_predominant")
            Return item
        End If

        item.Role = DrawingViewDimensionRole.NonDimensionable
        item.Dimensionable = False
        item.Reason = "not_enough_orthographic_hv_geometry"
        item.SkipReason = item.Reason
        Return item
    End Function

    Private Sub PromoteMainAndOrthographicRelativeRoles(items As IList(Of DrawingViewDimensionClassification))
        If items Is Nothing OrElse items.Count = 0 Then Return
        Dim main = items.Where(Function(v) v.Dimensionable AndAlso v.UsableCircles > 0 AndAlso v.Role <> DrawingViewDimensionRole.FlatPattern).
            OrderBy(Function(v) v.SheetName).
            ThenBy(Function(v) v.ViewName).
            FirstOrDefault()
        If main Is Nothing Then Return

        main.Role = DrawingViewDimensionRole.MainOrPatternView
        main.Reason = "holes_" & main.UsableCircles.ToString(CultureInfo.InvariantCulture) & "_orthographic"

        For Each item In items.Where(Function(v) v IsNot main AndAlso
                                               v.Dimensionable AndAlso
                                               v.Role = DrawingViewDimensionRole.OtherOrthographic AndAlso
                                               v.UsableCircles > 0)
            Dim belowMain = item.SheetCenterY < main.SheetCenterY - 0.02R
            Dim smallerScale = item.ScaleFactor > 0.0R AndAlso main.ScaleFactor > 0.0R AndAlso item.ScaleFactor < main.ScaleFactor - 0.000001R
            If belowMain OrElse smallerScale Then
                item.Role = DrawingViewDimensionRole.FlatPattern
                item.Reason = "flat_pattern_candidate" &
                              "_scale=" & item.ScaleFactor.ToString("0.###", CultureInfo.InvariantCulture) &
                              "_circles=" & item.UsableCircles.ToString(CultureInfo.InvariantCulture) &
                              If(belowMain, "_below_main", "") &
                              If(smallerScale, "_smaller_scale_than_main", "")
                _logger.Log("[DIMPATTERN][FLAT_VIEW_CLASSIFY] view=" & item.ViewName &
                            " reason=" & item.Reason)
            End If
        Next

        Dim minDelta = 0.001R
        For Each item In items.Where(Function(v) v IsNot main AndAlso v.Dimensionable AndAlso v.Role = DrawingViewDimensionRole.OtherOrthographic AndAlso v.UsableCircles = 0)
            Dim dx = item.SheetCenterX - main.SheetCenterX
            Dim dy = item.SheetCenterY - main.SheetCenterY
            If Math.Abs(dx) >= Math.Abs(dy) AndAlso Math.Abs(dx) > minDelta Then
                item.Role = If(dx > 0.0R, DrawingViewDimensionRole.OrthographicRight, DrawingViewDimensionRole.OrthographicLeft)
                item.Reason = "orthographic_relative_to_main_dx=" & dx.ToString("0.###", CultureInfo.InvariantCulture)
            ElseIf Math.Abs(dy) > minDelta Then
                item.Role = If(dy < 0.0R, DrawingViewDimensionRole.OrthographicBelow, DrawingViewDimensionRole.OrthographicAbove)
                item.Reason = "orthographic_relative_to_main_dy=" & dy.ToString("0.###", CultureInfo.InvariantCulture)
            End If
        Next
    End Sub

    Private Function ClassifyByViewName(viewName As String, ByRef reason As String) As DrawingViewDimensionRole?
        Dim n = If(viewName, "").Trim().ToLowerInvariant()
        If n.Length = 0 Then Return Nothing
        If n.Contains("trimetric") OrElse n.Contains("trimetr") Then
            reason = "name_trimetric"
            Return DrawingViewDimensionRole.Trimetric
        End If
        If n.Contains("dimetric") OrElse n.Contains("dimetr") Then
            reason = "name_dimetric"
            Return DrawingViewDimensionRole.Dimetric
        End If
        If n.Contains("isometric") OrElse n.Contains("isometr") OrElse n.Contains("igtopfrontrightview") OrElse n = "iso" OrElse n.Contains(" iso") OrElse n.Contains("_iso") Then
            reason = "name_isometric"
            Return DrawingViewDimensionRole.Isometric
        End If
        If n.Contains("perspective") OrElse n.Contains("perspectiv") Then
            reason = "name_perspective"
            Return DrawingViewDimensionRole.NonDimensionable
        End If
        If IsFlatPatternName(viewName) Then
            reason = "name_flat_pattern"
            Return DrawingViewDimensionRole.FlatPattern
        End If
        Return Nothing
    End Function

    Private Shared Function IsFlatPatternName(viewName As String) As Boolean
        Dim n = If(viewName, "").Trim().ToLowerInvariant()
        Return n.Contains("flat") OrElse
               n.Contains("desarrollo") OrElse
               n.Contains("develop") OrElse
               n.Contains("unfold") OrElse
               n.Contains("flatten")
    End Function

    Private Shared Function IsDimensionableRole(role As DrawingViewDimensionRole) As Boolean
        Return role = DrawingViewDimensionRole.MainOrPatternView OrElse
               role = DrawingViewDimensionRole.OrthographicRight OrElse
               role = DrawingViewDimensionRole.OrthographicLeft OrElse
               role = DrawingViewDimensionRole.OrthographicBelow OrElse
               role = DrawingViewDimensionRole.OrthographicAbove OrElse
               role = DrawingViewDimensionRole.FlatPattern OrElse
               role = DrawingViewDimensionRole.OtherOrthographic
    End Function

    Private Function CountUsableCircles(viewInfo As DimensioningLab.DVGeom2ViewInfo,
                                        extractor As DimensioningLab.DVGeom2Extractor,
                                        logsFolder As String) As Integer
        If viewInfo Is Nothing OrElse extractor Is Nothing Then Return 0
        Try
            Dim circles = extractor.ExtractDVCirclesTypedFromView(viewInfo, logsFolder)
            If circles Is Nothing Then Return 0
            Return circles.UsableCircles
        Catch ex As Exception
            _logger.Warn("[DIMMULTIVIEW][VIEW_CLASSIFY_CIRCLES_WARN] view=" & viewInfo.ViewName & " message=" & ex.Message)
            Return 0
        End Try
    End Function

    Private Shared Function HasSheetBounds(viewInfo As DimensioningLab.DVGeom2ViewInfo) As Boolean
        Return viewInfo IsNot Nothing AndAlso
               viewInfo.SheetMinX.HasValue AndAlso viewInfo.SheetMaxX.HasValue AndAlso
               viewInfo.SheetMinY.HasValue AndAlso viewInfo.SheetMaxY.HasValue
    End Function

    Private Shared Function AverageNullable(a As Double?, b As Double?) As Double
        If a.HasValue AndAlso b.HasValue Then Return (a.Value + b.Value) / 2.0R
        Return 0.0R
    End Function

    Private Shared Function SelectDimPatternCandidateViews(snapshot As DimensioningLab.DVGeom2Snapshot) As List(Of DimensioningLab.DVGeom2ViewInfo)
        If snapshot Is Nothing Then Return New List(Of DimensioningLab.DVGeom2ViewInfo)()

        Return snapshot.Views.
            Where(Function(v) v IsNot Nothing AndAlso
                              v.UsableLines > 0 AndAlso
                              v.HorizontalLines > 0 AndAlso
                              v.VerticalLines > 0 AndAlso
                              v.SheetMinX.HasValue AndAlso v.SheetMaxX.HasValue AndAlso
                              v.SheetMinY.HasValue AndAlso v.SheetMaxY.HasValue AndAlso
                              (CDbl(v.InclinedLines) / CDbl(Math.Max(1, v.TotalLines))) <= 0.2R).
            OrderBy(Function(v) v.SheetName).
            ThenBy(Function(v) v.ViewName).
            ToList()
    End Function

    Private Shared Function MapLineSnapshot(source As DimensioningLab.DVGeom2Snapshot) As Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2Snapshot
        Dim target As New Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2Snapshot()
        If source Is Nothing Then Return target

        target.DftPath = source.DftPath
        target.CapturedAt = source.CapturedAt
        target.LogsFolder = source.LogsFolder
        target.LinesCsvPath = source.LinesCsvPath
        target.SummaryPath = source.SummaryPath
        target.Summary = New Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2DocSummary With {
            .SheetCount = source.Summary.SheetCount,
            .ViewCount = source.Summary.ViewCount,
            .LineCount = source.Summary.LineCount,
            .UsableLineCount = source.Summary.UsableLineCount,
            .ComErrorCount = source.Summary.ComErrorCount
        }

        For Each viewInfo In source.Views
            target.Views.Add(New Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2ViewInfo With {
                .SheetName = viewInfo.SheetName,
                .ViewName = viewInfo.ViewName,
                .SheetObject = viewInfo.SheetObject,
                .ViewObject = viewInfo.ViewObject,
                .ScaleFactor = viewInfo.ScaleFactor,
                .RotationAngle = viewInfo.RotationAngle,
                .TotalLines = viewInfo.TotalLines,
                .UsableLines = viewInfo.UsableLines,
                .HorizontalLines = viewInfo.HorizontalLines,
                .VerticalLines = viewInfo.VerticalLines,
                .InclinedLines = viewInfo.InclinedLines,
                .DegenerateLines = viewInfo.DegenerateLines,
                .ErrorCount = viewInfo.ErrorCount,
                .RawMinX = viewInfo.RawMinX,
                .RawMinY = viewInfo.RawMinY,
                .RawMaxX = viewInfo.RawMaxX,
                .RawMaxY = viewInfo.RawMaxY,
                .SheetMinX = viewInfo.SheetMinX,
                .SheetMinY = viewInfo.SheetMinY,
                .SheetMaxX = viewInfo.SheetMaxX,
                .SheetMaxY = viewInfo.SheetMaxY
            })
        Next

        For Each lineInfo In source.Lines
            target.Lines.Add(New Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2LineInfo With {
                .SheetName = lineInfo.SheetName,
                .ViewName = lineInfo.ViewName,
                .SourceLineObject = lineInfo.SourceLineObject,
                .SourceViewObject = lineInfo.SourceViewObject,
                .LineIndex = lineInfo.LineIndex,
                .Orientation = lineInfo.Orientation,
                .RawStartX = lineInfo.RawStartX,
                .RawStartY = lineInfo.RawStartY,
                .RawEndX = lineInfo.RawEndX,
                .RawEndY = lineInfo.RawEndY,
                .RawDx = lineInfo.RawDx,
                .RawDy = lineInfo.RawDy,
                .RawLength = lineInfo.RawLength,
                .SheetStartX = lineInfo.SheetStartX,
                .SheetStartY = lineInfo.SheetStartY,
                .SheetEndX = lineInfo.SheetEndX,
                .SheetEndY = lineInfo.SheetEndY,
                .SheetDx = lineInfo.SheetDx,
                .SheetDy = lineInfo.SheetDy,
                .SheetLength = lineInfo.SheetLength,
                .RawRangeMinX = lineInfo.RawRangeMinX,
                .RawRangeMinY = lineInfo.RawRangeMinY,
                .RawRangeMaxX = lineInfo.RawRangeMaxX,
                .RawRangeMaxY = lineInfo.RawRangeMaxY,
                .SheetRangeMinX = lineInfo.SheetRangeMinX,
                .SheetRangeMinY = lineInfo.SheetRangeMinY,
                .SheetRangeMaxX = lineInfo.SheetRangeMaxX,
                .SheetRangeMaxY = lineInfo.SheetRangeMaxY,
                .Usable = lineInfo.Usable,
                .ErrorMessage = lineInfo.ErrorMessage
            })
        Next

        Return target
    End Function

    Private Shared Function MapCircleSnapshot(source As DimensioningLab.DVGeom2CircleSnapshot) As Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2CircleSnapshot
        Dim target As New Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2CircleSnapshot()
        If source Is Nothing Then Return target

        target.SheetName = source.SheetName
        target.ViewName = source.ViewName
        target.TotalCircles = source.TotalCircles
        target.UsableCircles = source.UsableCircles
        target.ErrorCount = source.ErrorCount
        target.LogsFolder = source.LogsFolder
        target.CirclesCsvPath = source.CirclesCsvPath

        For Each circleInfo In source.Circles
            target.Circles.Add(New Extraer_dft_dxf_flatdxf.DimensioningLab.DVGeom2CircleInfo With {
                .SheetName = circleInfo.SheetName,
                .ViewName = circleInfo.ViewName,
                .SourceCircleObject = circleInfo.SourceCircleObject,
                .SourceViewObject = circleInfo.SourceViewObject,
                .CircleIndex = circleInfo.CircleIndex,
                .RawCenterX = circleInfo.RawCenterX,
                .RawCenterY = circleInfo.RawCenterY,
                .SheetCenterX = circleInfo.SheetCenterX,
                .SheetCenterY = circleInfo.SheetCenterY,
                .RawRadius = circleInfo.RawRadius,
                .RawDiameter = circleInfo.RawDiameter,
                .SheetRadius = circleInfo.SheetRadius,
                .SheetDiameter = circleInfo.SheetDiameter,
                .RawRangeMinX = circleInfo.RawRangeMinX,
                .RawRangeMinY = circleInfo.RawRangeMinY,
                .RawRangeMaxX = circleInfo.RawRangeMaxX,
                .RawRangeMaxY = circleInfo.RawRangeMaxY,
                .SheetRangeMinX = circleInfo.SheetRangeMinX,
                .SheetRangeMinY = circleInfo.SheetRangeMinY,
                .SheetRangeMaxX = circleInfo.SheetRangeMaxX,
                .SheetRangeMaxY = circleInfo.SheetRangeMaxY,
                .DiameterSource = circleInfo.DiameterSource,
                .Usable = circleInfo.Usable,
                .ErrorMessage = circleInfo.ErrorMessage
            })
        Next

        Return target
    End Function
End Class
