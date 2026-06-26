Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports Microsoft.VisualBasic

Public Class DimensioningV2Engine
    Private Const MinimumSheetOffsetM As Double = 0.012R
    Private ReadOnly _logger As AppLogger

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Property AutoDimPragmaticVisibleFirst As Boolean = True

    Public Function AutoDimensionDraft(dftPath As String, Optional openSolidEdgeVisible As Boolean = False) As DimensionResult
        Dim result As New DimensionResult With {.DftPath = dftPath}
        If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
            result.Errors.Add("DFT no encontrado: " & dftPath)
            _logger.Error("[DIM][V2][FAIL] dft_not_found=" & dftPath)
            Return result
        End If

        _logger.Log("[DIM][V2][ENTER] dft=" & dftPath)
        _logger.Log("[DIM][V2][MODE] AutoDimPragmaticVisibleFirst=" & AutoDimPragmaticVisibleFirst.ToString())
        _logger.Log("[DIMV2][MODE] engine=V2Validated")

        Dim session As New SolidEdgeSession(_logger)
        Dim draftDoc As Object = Nothing
        Dim openedHere As Boolean = False

        Try
            If Not session.Connect(openSolidEdgeVisible) Then
                result.Errors.AddRange(sessionLoggerErrors())
                Return result
            End If

            Dim app As Object = session.ApplicationObject
            draftDoc = OpenDraftDocument(app, dftPath)
            openedHere = draftDoc IsNot Nothing
            If draftDoc Is Nothing Then Throw New InvalidOperationException("No se pudo abrir el DFT para acotar.")

            Dim sheet As Object = CallByName(draftDoc, "ActiveSheet", CallType.Get)
            If sheet Is Nothing Then Throw New InvalidOperationException("No se pudo obtener ActiveSheet del DFT.")

            Dim dims As Object = CallByName(sheet, "Dimensions", CallType.Get)
            If dims Is Nothing Then Throw New InvalidOperationException("No se pudo obtener Sheet.Dimensions.")

            Dim styleObj As Object = ResolveDimensionStyle(draftDoc, "U3,5")
            LogDimensionStyles(draftDoc)

            Dim viewInfos As List(Of DrawingViewGeometryInfo) = CollectViews(sheet)
            ApplyScaleDimensionsAndAnnotationsToViews(viewInfos)
            AssignRoles(viewInfos)
            For Each viewInfo In viewInfos.Where(Function(v) Not v.IsIsometric AndAlso IsValidFrame(v))
                result.ViewsProcessed.Add(viewInfo.ViewRole & ":" & viewInfo.ViewName)
            Next
            result.FramesValid = viewInfos.Where(Function(v) Not v.IsIsometric AndAlso IsValidFrame(v)).Count()

            result.TotalLines = viewInfos.Sum(Function(v) v.Lines.Count)
            result.TotalCircles = viewInfos.Sum(Function(v) v.Circles.Count)
            result.TotalArcs = viewInfos.Sum(Function(v) v.Arcs.Count)

            Dim protectedZones As List(Of DimensionPlacementService.RectangleZoneInfo) = BuildProtectedZones(sheet, viewInfos)
            Dim candidates As List(Of DimensionCandidate) = BuildCandidates(viewInfos, protectedZones)
            result.CandidatesGenerated = candidates.Count
            Dim fingerprints As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

            For Each candidate In candidates
                Dim viewInfo As DrawingViewGeometryInfo = viewInfos.FirstOrDefault(Function(v) String.Equals(v.ViewName, candidate.ViewName, StringComparison.OrdinalIgnoreCase))
                CreateCandidateDimension(sheet, dims, styleObj, candidate, viewInfo, protectedZones, fingerprints, result)
            Next

            Dim duplicateDeleted As Integer = DimensionDuplicateCleanup.RemoveOverlappingDuplicates(sheet, viewInfos, _logger)
            If duplicateDeleted > 0 Then
                result.DimensionsDeleted += duplicateDeleted
                result.DimensionsDuplicateDeleted += duplicateDeleted
            End If

            Try
                CallByName(draftDoc, "Save", CallType.Method)
            Catch ex As Exception
                _logger.Warn("[DIM][V2][SAVE][WARN] " & ex.Message)
            End Try

            result.Success = result.DimensionsCreated > 0
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[ADBO][SUMMARY] views={0} frames={1} candidates={2} created={3} connected={4} floating={5} deleted={6} failed={7} success={8}",
                                      result.ViewsProcessed.Count,
                                      result.FramesValid,
                                      result.CandidatesGenerated,
                                      result.DimensionsCreated,
                                      result.DimensionsConnected,
                                      result.DimensionsFloatingVisible,
                                      result.DimensionsDeleted,
                                      result.DimensionsFailed,
                                      result.Success.ToString()))
        Catch ex As Exception
            _logger.Error("[DIM][V2][FAIL] " & ex.Message)
            result.Errors.Add(ex.Message)
        Finally
            Try
                If draftDoc IsNot Nothing Then
                    CallByName(draftDoc, "UpdateAll", CallType.Method, True)
                End If
            Catch
            End Try

            Try
                If draftDoc IsNot Nothing AndAlso openSolidEdgeVisible Then
                    CallByName(draftDoc, "Activate", CallType.Method)
                End If
            Catch
            End Try

            session.Disconnect()
            result.Messages.AddRange(_logger.Messages)
            result.Warnings.AddRange(_logger.Warnings)
            result.Errors.AddRange(_logger.Errors)
        End Try

        Return result
    End Function

    Private Function sessionLoggerErrors() As IEnumerable(Of String)
        Return _logger.Errors.ToArray()
    End Function

    Private Function OpenDraftDocument(app As Object, dftPath As String) As Object
        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            If documents Is Nothing Then Return Nothing
            Return CallByName(documents, "Open", CallType.Method, dftPath)
        Catch
            Return Nothing
        End Try
    End Function

    Private Function CollectViews(sheet As Object) As List(Of DrawingViewGeometryInfo)
        Dim infos As New List(Of DrawingViewGeometryInfo)()
        Dim drawingViews As Object = CallByName(sheet, "DrawingViews", CallType.Get)
        Dim count As Integer = SafeCount(drawingViews)

        For i As Integer = 1 To count
            Dim view As Object = CallByName(drawingViews, "Item", CallType.Method, i)
            Dim info As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(view, _logger)
            If info IsNot Nothing Then
                infos.Add(info)
            End If
        Next

        Return infos
    End Function

    Private Sub ApplyScaleDimensionsAndAnnotationsToViews(viewInfos As IEnumerable(Of DrawingViewGeometryInfo))
        If viewInfos Is Nothing Then Return

        For Each info In viewInfos
            If info Is Nothing OrElse info.View Is Nothing Then Continue For

            Try
                CallByName(info.View, "ScaleDimensionsAndAnnotations", CallType.Let, True)
                _logger.Log("[DIMV2][VIEW][SCALE_DIMS][OK] view=" & info.ViewName)
            Catch ex As Exception
                _logger.Warn("[DIMV2][VIEW][SCALE_DIMS][WARN] view=" & info.ViewName & " error=" & ex.Message)
            End Try
        Next
    End Sub

    Private Sub AssignRoles(viewInfos As List(Of DrawingViewGeometryInfo))
        Dim orthogonal As List(Of DrawingViewGeometryInfo) =
            viewInfos.Where(Function(v) Not v.IsIsometric).OrderByDescending(Function(v) v.Area).ToList()

        For Each info In viewInfos
            info.ViewRole = "Other"
        Next

        Dim iso As DrawingViewGeometryInfo = viewInfos.FirstOrDefault(Function(v) v.IsIsometric)
        If iso IsNot Nothing Then
            iso.ViewRole = "Iso"
            _logger.Log("[DIM][V2][VIEW_SELECT] role=Iso name=" & iso.ViewName & " reason=isometric_type_or_name")
        End If

        If orthogonal.Count = 0 Then Return

        Dim mainView As DrawingViewGeometryInfo = orthogonal(0)
        mainView.ViewRole = "Main"
        _logger.Log("[DIM][V2][VIEW_SELECT] role=Main name=" & mainView.ViewName & " reason=largest_area")

        Dim rightView As DrawingViewGeometryInfo =
            orthogonal.Skip(1).
                Where(Function(v) v.CenterX > mainView.CenterX).
                OrderBy(Function(v) Math.Abs(v.CenterY - mainView.CenterY)).
                FirstOrDefault()
        If rightView IsNot Nothing Then
            rightView.ViewRole = "Right"
            _logger.Log("[DIM][V2][VIEW_SELECT] role=Right name=" & rightView.ViewName & " reason=right_of_main")
        End If

        Dim belowView As DrawingViewGeometryInfo =
            orthogonal.Skip(1).
                Where(Function(v) v.CenterY < mainView.CenterY).
                OrderBy(Function(v) Math.Abs(v.CenterX - mainView.CenterX)).
                FirstOrDefault()
        If belowView IsNot Nothing Then
            belowView.ViewRole = "Below"
            _logger.Log("[DIM][V2][VIEW_SELECT] role=Below name=" & belowView.ViewName & " reason=below_main")
        End If

        Dim flatView As DrawingViewGeometryInfo =
            orthogonal.Where(Function(v) v.ViewRole = "Other").
                OrderByDescending(Function(v) If(v.Width > v.Height, v.Width / Math.Max(v.Height, 0.000001R), 0R)).
                ThenBy(Function(v) v.CenterY).
                FirstOrDefault()
        If flatView IsNot Nothing Then
            flatView.ViewRole = "Flat"
            _logger.Log("[DIM][V2][VIEW_SELECT] role=Flat name=" & flatView.ViewName & " reason=remaining_horizontal_view")
        End If
    End Sub

    Private Function BuildProtectedZones(sheet As Object, viewInfos As IList(Of DrawingViewGeometryInfo)) As List(Of DimensionPlacementService.RectangleZoneInfo)
        Dim zones As New List(Of DimensionPlacementService.RectangleZoneInfo)()
        Dim sheetMinX As Double = 0, sheetMinY As Double = 0, sheetMaxX As Double = 0, sheetMaxY As Double = 0
        If TryReadSheetRange(sheet, sheetMinX, sheetMinY, sheetMaxX, sheetMaxY) Then
            Dim width As Double = sheetMaxX - sheetMinX
            Dim height As Double = sheetMaxY - sheetMinY
            zones.Add(New DimensionPlacementService.RectangleZoneInfo With {.Name = "TITLEBLOCK", .MinX = sheetMinX + width * 0.70R, .MinY = sheetMinY, .MaxX = sheetMaxX, .MaxY = sheetMinY + height * 0.20R, .IsProtectedForDimensions = True})
            zones.Add(New DimensionPlacementService.RectangleZoneInfo With {.Name = "REVISION", .MinX = sheetMinX + width * 0.55R, .MinY = sheetMinY, .MaxX = sheetMinX + width * 0.90R, .MaxY = sheetMinY + height * 0.08R, .IsProtectedForDimensions = True})
            zones.Add(New DimensionPlacementService.RectangleZoneInfo With {.Name = "BORDER", .MinX = sheetMinX, .MinY = sheetMinY, .MaxX = sheetMaxX, .MaxY = sheetMaxY, .IsProtectedForDimensions = False})
            _logger.Log("[DIM][ZONE][TITLEBLOCK] minX=" & zones(0).MinX.ToString(CultureInfo.InvariantCulture) & " minY=" & zones(0).MinY.ToString(CultureInfo.InvariantCulture))
            _logger.Log("[DIM][ZONE][REVISION] minX=" & zones(1).MinX.ToString(CultureInfo.InvariantCulture) & " minY=" & zones(1).MinY.ToString(CultureInfo.InvariantCulture))
            _logger.Log("[DIMV2][ZONE][BORDER] minX=" & sheetMinX.ToString(CultureInfo.InvariantCulture) & " minY=" & sheetMinY.ToString(CultureInfo.InvariantCulture))
        End If

        For Each viewInfo In viewInfos
            zones.Add(New DimensionPlacementService.RectangleZoneInfo With {
                .Name = "VIEW_" & viewInfo.ViewName,
                .MinX = viewInfo.MinX,
                .MinY = viewInfo.MinY,
                .MaxX = viewInfo.MaxX,
                .MaxY = viewInfo.MaxY,
                .IsProtectedForDimensions = False
            })
            _logger.Log("[DIM][ZONE][VIEW] name=" & viewInfo.ViewName & " minX=" & viewInfo.MinX.ToString(CultureInfo.InvariantCulture) & " minY=" & viewInfo.MinY.ToString(CultureInfo.InvariantCulture))
        Next

        Return zones
    End Function

    Private Function BuildCandidates(viewInfos As IList(Of DrawingViewGeometryInfo), protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo)) As List(Of DimensionCandidate)
        Dim candidates As New List(Of DimensionCandidate)()

        _logger.Log("[ADBO][ENTER] mode=BuildCandidates viewCount=" & If(viewInfos Is Nothing, 0, viewInfos.Count).ToString(CultureInfo.InvariantCulture))

        For Each info In OrderViewsForDimensioning(viewInfos)
            If info Is Nothing OrElse info.IsIsometric Then Continue For
            If Not IsValidFrame(info) Then
                _logger.Warn("[DIMV2][FRAME][INVALID] view=" & info.ViewName & " reason=degenerate_range")
                Continue For
            End If
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[ADBO][VIEW] name={0} role={1} width={2:0.######} height={3:0.######} lines={4} circles={5} arcs={6}",
                                      info.ViewName,
                                      info.ViewRole,
                                      info.Width,
                                      info.Height,
                                      info.Lines.Count,
                                      info.Circles.Count,
                                      info.Arcs.Count))
            _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMV2][FRAME][RANGE] view={0} minX={1:0.######} minY={2:0.######} maxX={3:0.######} maxY={4:0.######}",
                                      info.ViewName,
                                      info.MinX,
                                      info.MinY,
                                      info.MaxX,
                                      info.MaxY))
            _logger.Log("[DIM][GEOM][CLASSIFY] view=" & info.ViewName & " role=" & info.ViewRole)

            Dim verticals = info.Lines.Where(Function(l) l.Orientation = "Vertical").OrderBy(Function(l) Math.Min(l.X1, l.X2)).ToList()
            Dim horizontals = info.Lines.Where(Function(l) l.Orientation = "Horizontal").OrderBy(Function(l) Math.Min(l.Y1, l.Y2)).ToList()
            Dim isWideView As Boolean = info.Width >= info.Height
            Dim allowHorizontalTotal As Boolean = (info.ViewRole = "Main") OrElse ((info.ViewRole = "Below" OrElse info.ViewRole = "Flat") AndAlso isWideView)
            Dim allowVerticalTotal As Boolean = (info.ViewRole = "Main") OrElse (info.ViewRole = "Right" AndAlso Not isWideView)

            If allowHorizontalTotal AndAlso verticals.Count >= 2 Then
                Dim leftLine = verticals.First()
                Dim rightLine = verticals.Last()
                Dim leftPointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForLine(leftLine)
                Dim rightPointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForLine(rightLine)
                Dim leftPick = ADBOReferencePointKit.ChooseTouchPointForLine(leftLine)
                Dim rightPick = ADBOReferencePointKit.ChooseTouchPointForLine(rightLine)
                Dim anchorX = (leftPick.X + rightPick.X) * 0.5R
                Dim anchorY = info.MaxY + MinimumSheetOffsetM
                candidates.Add(New DimensionCandidate With {
                    .ViewName = info.ViewName,
                    .ViewRole = info.ViewRole,
                    .CandidateType = DimensionCandidateType.HorizontalTotal,
                    .SourceObject1 = leftLine.Obj,
                    .SourceObject2 = rightLine.Obj,
                    .PickPoint1 = leftPick,
                    .PickPoint2 = rightPick,
                    .PickPoint1Kind = If(leftPointInfo Is Nothing, String.Empty, leftPointInfo.PointKind),
                    .PickPoint2Kind = If(rightPointInfo Is Nothing, String.Empty, rightPointInfo.PointKind),
                    .PickPoint1Source = If(leftPointInfo Is Nothing, String.Empty, leftPointInfo.SourceMethod),
                    .PickPoint2Source = If(rightPointInfo Is Nothing, String.Empty, rightPointInfo.SourceMethod),
                    .PlacementSide = DimensionPlacementSide.Top,
                    .ExpectedValue = Math.Abs(rightLine.MidX - leftLine.MidX),
                    .Signature = info.ViewName & "|H_TOTAL",
                    .Label = "H_TOTAL_" & info.ViewName,
                    .PreferredMethod = "ADBO",
                    .AnchorX = anchorX,
                    .AnchorY = anchorY
                })
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO][CAND][H_TOTAL] view={0} leftKind={1} rightKind={2} p1=({3:0.######},{4:0.######}) p2=({5:0.######},{6:0.######}) anchor=({7:0.######},{8:0.######})",
                                          info.ViewName,
                                          If(leftPointInfo Is Nothing, "?", leftPointInfo.PointKind),
                                          If(rightPointInfo Is Nothing, "?", rightPointInfo.PointKind),
                                          leftPick.X,
                                          leftPick.Y,
                                          rightPick.X,
                                          rightPick.Y,
                                          anchorX,
                                          anchorY))
                _logger.Log("[DIMV2][PLAN][CAND] type=H_TOTAL view=" & info.ViewName & " role=" & info.ViewRole & " reason=allowed_total")
            Else
                _logger.Log("[DIMV2][PLAN][SKIP] type=H_TOTAL view=" & info.ViewName & " reason=role_or_geometry_not_suitable")
            End If

            If allowVerticalTotal AndAlso horizontals.Count >= 2 Then
                Dim bottomLine = horizontals.First()
                Dim topLine = horizontals.Last()
                Dim bottomPointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForLine(bottomLine)
                Dim topPointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForLine(topLine)
                Dim bottomPick = ADBOReferencePointKit.ChooseTouchPointForLine(bottomLine)
                Dim topPick = ADBOReferencePointKit.ChooseTouchPointForLine(topLine)
                Dim anchorX = info.MaxX + MinimumSheetOffsetM
                Dim anchorY = (bottomPick.Y + topPick.Y) * 0.5R
                candidates.Add(New DimensionCandidate With {
                    .ViewName = info.ViewName,
                    .ViewRole = info.ViewRole,
                    .CandidateType = DimensionCandidateType.VerticalTotal,
                    .SourceObject1 = bottomLine.Obj,
                    .SourceObject2 = topLine.Obj,
                    .PickPoint1 = bottomPick,
                    .PickPoint2 = topPick,
                    .PickPoint1Kind = If(bottomPointInfo Is Nothing, String.Empty, bottomPointInfo.PointKind),
                    .PickPoint2Kind = If(topPointInfo Is Nothing, String.Empty, topPointInfo.PointKind),
                    .PickPoint1Source = If(bottomPointInfo Is Nothing, String.Empty, bottomPointInfo.SourceMethod),
                    .PickPoint2Source = If(topPointInfo Is Nothing, String.Empty, topPointInfo.SourceMethod),
                    .PlacementSide = DimensionPlacementSide.Right,
                    .ExpectedValue = Math.Abs(topLine.MidY - bottomLine.MidY),
                    .Signature = info.ViewName & "|V_TOTAL",
                    .Label = "V_TOTAL_" & info.ViewName,
                    .PreferredMethod = "ADBO",
                    .AnchorX = anchorX,
                    .AnchorY = anchorY
                })
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO][CAND][V_TOTAL] view={0} bottomKind={1} topKind={2} p1=({3:0.######},{4:0.######}) p2=({5:0.######},{6:0.######}) anchor=({7:0.######},{8:0.######})",
                                          info.ViewName,
                                          If(bottomPointInfo Is Nothing, "?", bottomPointInfo.PointKind),
                                          If(topPointInfo Is Nothing, "?", topPointInfo.PointKind),
                                          bottomPick.X,
                                          bottomPick.Y,
                                          topPick.X,
                                          topPick.Y,
                                          anchorX,
                                          anchorY))
                _logger.Log("[DIMV2][PLAN][CAND] type=V_TOTAL view=" & info.ViewName & " role=" & info.ViewRole & " reason=allowed_total")
            Else
                _logger.Log("[DIMV2][PLAN][SKIP] type=V_TOTAL view=" & info.ViewName & " reason=role_or_geometry_not_suitable")
            End If

            Dim primaryCircles = SelectPrimaryCircles(info)
            Dim diameterBudget As Integer = GetHoleDiameterBudget(info)
            For Each circle In primaryCircles.Take(diameterBudget)
                Dim circlePointInfo = ADBOReferencePointKit.ChoosePointInfoForCircle(circle, DimensionPlacementSide.Right)
                Dim circlePick = ADBOReferencePointKit.ChoosePointForCircle(circle, DimensionPlacementSide.Right)
                candidates.Add(New DimensionCandidate With {
                    .ViewName = info.ViewName,
                    .ViewRole = info.ViewRole,
                    .CandidateType = DimensionCandidateType.HoleDiameter,
                    .SourceObject1 = circle.Obj,
                    .PickPoint1 = circlePick,
                    .PickPoint1Kind = If(circlePointInfo Is Nothing, String.Empty, circlePointInfo.PointKind),
                    .PickPoint1Source = If(circlePointInfo Is Nothing, String.Empty, circlePointInfo.SourceMethod),
                    .PlacementSide = DimensionPlacementSide.Right,
                    .ExpectedValue = circle.Radius * 2.0R,
                    .Signature = info.ViewName & "|HOLE_DIA|" & circle.Index.ToString(CultureInfo.InvariantCulture),
                    .Label = "HOLE_DIA_" & info.ViewName & "_" & circle.Index.ToString(CultureInfo.InvariantCulture),
                            .PreferredMethod = "DIAMETER"
                })
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO][CAND][HOLE_DIAMETER] view={0} idx={1} kind={2} p=({3:0.######},{4:0.######})",
                                          info.ViewName,
                                          circle.Index,
                                          If(circlePointInfo Is Nothing, "?", circlePointInfo.PointKind),
                                          circlePick.X,
                                          circlePick.Y))
                _logger.Log("[DIMV2][PLAN][CAND] type=HOLE_DIAMETER view=" & info.ViewName & " role=" & info.ViewRole & " idx=" & circle.Index.ToString(CultureInfo.InvariantCulture))
            Next

            Dim positionBudget As Integer = GetHolePositionBudget(info)
            If positionBudget <= 0 Then
                _logger.Log("[DIMV2][PLAN][SKIP] type=HOLE_POSITION view=" & info.ViewName & " reason=role_budget_zero")
            Else
                For Each circle In primaryCircles.Take(positionBudget)
                    Dim refVertical = verticals.FirstOrDefault()
                    If refVertical IsNot Nothing AndAlso isWideView Then
                        Dim refPointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForLine(refVertical)
                        Dim circlePointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForCircle(circle)
                        Dim refPick = ADBOReferencePointKit.ChooseTouchPointForLine(refVertical)
                        Dim circlePick = ADBOReferencePointKit.ChooseTouchPointForCircle(circle)
                        Dim anchorX = (refPick.X + circlePick.X) * 0.5R
                        Dim anchorY = info.MinY - MinimumSheetOffsetM
                        candidates.Add(New DimensionCandidate With {
                            .ViewName = info.ViewName,
                            .ViewRole = info.ViewRole,
                            .CandidateType = DimensionCandidateType.HolePositionX,
                            .SourceObject1 = refVertical.Obj,
                            .SourceObject2 = circle.Obj,
                            .PickPoint1 = refPick,
                            .PickPoint2 = circlePick,
                            .PickPoint1Kind = If(refPointInfo Is Nothing, String.Empty, refPointInfo.PointKind),
                            .PickPoint2Kind = If(circlePointInfo Is Nothing, String.Empty, circlePointInfo.PointKind),
                            .PickPoint1Source = If(refPointInfo Is Nothing, String.Empty, refPointInfo.SourceMethod),
                            .PickPoint2Source = If(circlePointInfo Is Nothing, String.Empty, circlePointInfo.SourceMethod),
                            .PlacementSide = DimensionPlacementSide.Bottom,
                            .ExpectedValue = Math.Abs(circle.CenterX - refVertical.MidX),
                            .Signature = info.ViewName & "|HOLE_X|" & circle.Index.ToString(CultureInfo.InvariantCulture),
                            .Label = "HOLE_X_" & info.ViewName & "_" & circle.Index.ToString(CultureInfo.InvariantCulture),
                            .PreferredMethod = "ADBO",
                            .PreferKeyPoint2 = True,
                            .AnchorX = anchorX,
                            .AnchorY = anchorY
                        })
                        _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                                  "[ADBO][CAND][HOLE_X] view={0} idx={1} refKind={2} holeKind={3} p1=({4:0.######},{5:0.######}) p2=({6:0.######},{7:0.######}) anchor=({8:0.######},{9:0.######})",
                                                  info.ViewName,
                                                  circle.Index,
                                                  If(refPointInfo Is Nothing, "?", refPointInfo.PointKind),
                                                  If(circlePointInfo Is Nothing, "?", circlePointInfo.PointKind),
                                                  refPick.X,
                                                  refPick.Y,
                                                  circlePick.X,
                                                  circlePick.Y,
                                                  anchorX,
                                                  anchorY))
                        _logger.Log("[DIMV2][PLAN][CAND] type=HOLE_POSITION_X view=" & info.ViewName & " role=" & info.ViewRole & " idx=" & circle.Index.ToString(CultureInfo.InvariantCulture))
                    End If

                    Dim refHorizontal = horizontals.FirstOrDefault()
                    If refHorizontal IsNot Nothing AndAlso (Not isWideView OrElse info.ViewRole = "Main") Then
                        Dim refPointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForLine(refHorizontal)
                        Dim circlePointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForCircle(circle)
                        Dim refPick = ADBOReferencePointKit.ChooseTouchPointForLine(refHorizontal)
                        Dim circlePick = ADBOReferencePointKit.ChooseTouchPointForCircle(circle)
                        Dim anchorX = info.MaxX + MinimumSheetOffsetM
                        Dim anchorY = (refPick.Y + circlePick.Y) * 0.5R
                        candidates.Add(New DimensionCandidate With {
                            .ViewName = info.ViewName,
                            .ViewRole = info.ViewRole,
                            .CandidateType = DimensionCandidateType.HolePositionY,
                            .SourceObject1 = refHorizontal.Obj,
                            .SourceObject2 = circle.Obj,
                            .PickPoint1 = refPick,
                            .PickPoint2 = circlePick,
                            .PickPoint1Kind = If(refPointInfo Is Nothing, String.Empty, refPointInfo.PointKind),
                            .PickPoint2Kind = If(circlePointInfo Is Nothing, String.Empty, circlePointInfo.PointKind),
                            .PickPoint1Source = If(refPointInfo Is Nothing, String.Empty, refPointInfo.SourceMethod),
                            .PickPoint2Source = If(circlePointInfo Is Nothing, String.Empty, circlePointInfo.SourceMethod),
                            .PlacementSide = DimensionPlacementSide.Right,
                            .ExpectedValue = Math.Abs(circle.CenterY - refHorizontal.MidY),
                            .Signature = info.ViewName & "|HOLE_Y|" & circle.Index.ToString(CultureInfo.InvariantCulture),
                            .Label = "HOLE_Y_" & info.ViewName & "_" & circle.Index.ToString(CultureInfo.InvariantCulture),
                            .PreferredMethod = "ADBO",
                            .PreferKeyPoint2 = True,
                            .AnchorX = anchorX,
                            .AnchorY = anchorY
                        })
                        _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                                  "[ADBO][CAND][HOLE_Y] view={0} idx={1} refKind={2} holeKind={3} p1=({4:0.######},{5:0.######}) p2=({6:0.######},{7:0.######}) anchor=({8:0.######},{9:0.######})",
                                                  info.ViewName,
                                                  circle.Index,
                                                  If(refPointInfo Is Nothing, "?", refPointInfo.PointKind),
                                                  If(circlePointInfo Is Nothing, "?", circlePointInfo.PointKind),
                                                  refPick.X,
                                                  refPick.Y,
                                                  circlePick.X,
                                                  circlePick.Y,
                                                  anchorX,
                                                  anchorY))
                        _logger.Log("[DIMV2][PLAN][CAND] type=HOLE_POSITION_Y view=" & info.ViewName & " role=" & info.ViewRole & " idx=" & circle.Index.ToString(CultureInfo.InvariantCulture))
                    End If
                Next
            End If

            Dim arcBudget As Integer = If(String.Equals(info.ViewRole, "Main", StringComparison.OrdinalIgnoreCase), 1, 0)
            For Each arc In info.Arcs.Take(arcBudget)
                Dim arcPointInfo = ADBOReferencePointKit.ChooseTouchPointInfoForArc(arc)
                Dim arcPick = ADBOReferencePointKit.ChooseTouchPointForArc(arc)
                candidates.Add(New DimensionCandidate With {
                    .ViewName = info.ViewName,
                    .ViewRole = info.ViewRole,
                    .CandidateType = DimensionCandidateType.ArcRadius,
                    .SourceObject1 = arc.Obj,
                    .PickPoint1 = arcPick,
                    .PickPoint1Kind = If(arcPointInfo Is Nothing, String.Empty, arcPointInfo.PointKind),
                    .PickPoint1Source = If(arcPointInfo Is Nothing, String.Empty, arcPointInfo.SourceMethod),
                    .PlacementSide = DimensionPlacementSide.Right,
                    .ExpectedValue = arc.Radius,
                    .Signature = info.ViewName & "|ARC_R|" & arc.Index.ToString(CultureInfo.InvariantCulture),
                    .Label = "ARC_R_" & info.ViewName & "_" & arc.Index.ToString(CultureInfo.InvariantCulture),
                    .PreferredMethod = "RADIUS",
                    .AnchorX = info.MaxX + MinimumSheetOffsetM,
                    .AnchorY = arcPick.Y
                })
                _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO][CAND][ARC_RADIUS] view={0} idx={1} kind={2} p=({3:0.######},{4:0.######})",
                                          info.ViewName,
                                          arc.Index,
                                          If(arcPointInfo Is Nothing, "?", arcPointInfo.PointKind),
                                          arcPick.X,
                                          arcPick.Y))
                _logger.Log("[DIMV2][PLAN][CAND] type=ARC_RADIUS view=" & info.ViewName & " role=" & info.ViewRole & " idx=" & arc.Index.ToString(CultureInfo.InvariantCulture))
            Next
        Next

        Return DeduplicateCandidates(candidates)
    End Function

    Private Function OrderViewsForDimensioning(viewInfos As IList(Of DrawingViewGeometryInfo)) As IEnumerable(Of DrawingViewGeometryInfo)
        Dim orderMap As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase) From {
            {"Main", 0},
            {"Below", 1},
            {"Right", 2},
            {"Flat", 3},
            {"Other", 4},
            {"Iso", 5}
        }

        Return viewInfos.OrderBy(Function(v)
                                     If v Is Nothing Then Return Integer.MaxValue
                                     If orderMap.ContainsKey(v.ViewRole) Then Return orderMap(v.ViewRole)
                                     Return 99
                                 End Function).
                         ThenByDescending(Function(v) If(v Is Nothing, 0R, v.Area)).
                         ToList()
    End Function

    Private Function DeduplicateCandidates(candidates As IList(Of DimensionCandidate)) As List(Of DimensionCandidate)
        Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim output As New List(Of DimensionCandidate)()
        For Each candidate In candidates
            If candidate Is Nothing Then Continue For
            If seen.Add(candidate.Signature) Then
                output.Add(candidate)
            Else
                _logger.Log("[DIM][DEDUP][SKIP] reason=signature candidate=" & candidate.Signature)
            End If
        Next
        Return output
    End Function

    Private Function SelectPrimaryCircles(info As DrawingViewGeometryInfo) As IEnumerable(Of DrawingViewCircleInfo)
        If info Is Nothing OrElse info.Circles Is Nothing Then Return Enumerable.Empty(Of DrawingViewCircleInfo)()

        Return info.Circles.
            Where(Function(c) c IsNot Nothing AndAlso c.Radius > 0.000001R).
            GroupBy(Function(c) Math.Round(c.Radius * 2.0R, 4, MidpointRounding.AwayFromZero)).
            OrderByDescending(Function(g) g.Count()).
            ThenByDescending(Function(g) g.Key).
            Select(Function(g) g.OrderBy(Function(c) Math.Abs(c.CenterX - info.CenterX) + Math.Abs(c.CenterY - info.CenterY)).First())
    End Function

    Private Function GetHoleDiameterBudget(info As DrawingViewGeometryInfo) As Integer
        If info Is Nothing Then Return 0
        Select Case info.ViewRole
            Case "Main"
                Return 2
            Case "Below", "Flat", "Right"
                Return 1
            Case Else
                Return 0
        End Select
    End Function

    Private Function GetHolePositionBudget(info As DrawingViewGeometryInfo) As Integer
        If info Is Nothing Then Return 0
        Select Case info.ViewRole
            Case "Main"
                Return 2
            Case "Below"
                Return 1
            Case Else
                Return 0
        End Select
    End Function

    Private Sub CreateCandidateDimension(sheet As Object,
                                         dims As Object,
                                         styleObj As Object,
                                         candidate As DimensionCandidate,
                                         viewInfo As DrawingViewGeometryInfo,
                                         protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                         fingerprints As ISet(Of String),
                                         result As DimensionResult)
        Dim created As Object = Nothing
        Dim methodUsed As String = String.Empty
        Dim ok As Boolean = False

        _logger.Log("[DIM][CREATE][TRY] candidate=" & candidate.Label & " method=" & candidate.PreferredMethod)
        _logger.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[ADBO][CREATE][CAND] label={0} type={1} p1kind={2} p1source={3} p2kind={4} p2source={5}",
                                  candidate.Label,
                                  candidate.CandidateType.ToString(),
                                  candidate.PickPoint1Kind,
                                  candidate.PickPoint1Source,
                                  candidate.PickPoint2Kind,
                                  candidate.PickPoint2Source))

        If candidate.CandidateType = DimensionCandidateType.HoleDiameter Then
            ok = DimensionPlacementService.TryCreateDiameter(dims,
                                                             candidate.SourceObject1,
                                                             candidate.PickPoint1.X,
                                                             candidate.PickPoint1.Y,
                                                             _logger,
                                                             candidate.Label,
                                                             created,
                                                             methodUsed)
        ElseIf candidate.CandidateType = DimensionCandidateType.ArcRadius Then
            ok = DimensionPlacementService.TryCreateRadius(dims,
                                                           candidate.SourceObject1,
                                                           candidate.PickPoint1.X,
                                                           candidate.PickPoint1.Y,
                                                           _logger,
                                                           candidate.Label,
                                                           created,
                                                           methodUsed)
        Else
            ok = DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(dims,
                                                                               candidate.SourceObject1,
                                                                               candidate.SourceObject2,
                                                                               candidate.PickPoint1.X,
                                                                               candidate.PickPoint1.Y,
                                                                               candidate.PickPoint2.X,
                                                                               candidate.PickPoint2.Y,
                                                                               _logger,
                                                                               candidate.Label,
                                                                               candidate.PreferKeyPoint1 OrElse candidate.PreferKeyPoint2,
                                                                               created,
                                                                               methodUsed)
        End If

        If Not ok OrElse created Is Nothing Then
            result.DimensionsFailed += 1
            _logger.Warn("[DIM][CREATE][FAIL] candidate=" & candidate.Label)
            Return
        End If

        DimensionPlacementService.TryApplyStyle(created, styleObj, _logger)
        Dim state As DimensionCreationState = DimensionPlacementService.DiagnoseCreatedDimensionState(created)
        If Not DimensionValidationService.ValidateAndNormalize(sheet, created, candidate, viewInfo, protectedZones, fingerprints, _logger, result) Then
            Return
        End If

        Select Case state
            Case DimensionCreationState.Connected
                result.DimensionsCreated += 1
                result.DimensionsConnected += 1
                _logger.Log("[DIM][CREATE][OK] candidate=" & candidate.Label & " state=Connected")
            Case DimensionCreationState.FloatingButVisible
                If AutoDimPragmaticVisibleFirst Then
                result.DimensionsCreated += 1
                result.DimensionsFloatingVisible += 1
                _logger.Warn("[DIM][CREATE][FLOATING_VISIBLE] candidate=" & candidate.Label)
            Else
                    DimensionPlacementService.TryDeleteDimension(created)
                    result.DimensionsDeleted += 1
                    _logger.Warn("[DIM][CREATE][DELETE] candidate=" & candidate.Label & " reason=floating_not_allowed")
                End If
            Case Else
                DimensionPlacementService.TryDeleteDimension(created)
                result.DimensionsDeleted += 1
                result.DimensionsFailed += 1
                _logger.Warn("[DIM][CREATE][DELETE] candidate=" & candidate.Label & " reason=invalid")
        End Select
    End Sub

    Private Function ResolveDimensionStyle(draftDoc As Object, styleName As String) As Object
        Try
            Dim styles As Object = CallByName(draftDoc, "DimensionStyles", CallType.Get)
            If styles Is Nothing Then Return Nothing
            Return CallByName(styles, "Item", CallType.Method, styleName)
        Catch
            Return Nothing
        End Try
    End Function

    Private Sub LogDimensionStyles(draftDoc As Object)
        Try
            Dim styles As Object = CallByName(draftDoc, "DimensionStyles", CallType.Get)
            Dim count As Integer = SafeCount(styles)
            Dim names As New List(Of String)()
            For i As Integer = 1 To count
                Dim style As Object = CallByName(styles, "Item", CallType.Method, i)
                names.Add(SafeString(CallByName(style, "Name", CallType.Get)))
            Next
            _logger.Log("[DIM][STYLE][LIST] " & String.Join(", ", names))
        Catch ex As Exception
            _logger.Warn("[DIM][STYLE][LIST] " & ex.Message)
        End Try
    End Sub

    Private Function TryReadSheetRange(sheet As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double) As Boolean
        Try
            Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
            CallByName(sheet, "Range", CallType.Method, x1, y1, x2, y2)
            minX = Math.Min(x1, x2)
            minY = Math.Min(y1, y2)
            maxX = Math.Max(x1, x2)
            maxY = Math.Max(y1, y2)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Function SafeString(value As Object) As String
        If value Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(value, CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Function IsValidFrame(info As DrawingViewGeometryInfo) As Boolean
        If info Is Nothing Then Return False
        If Double.IsNaN(info.MinX) OrElse Double.IsNaN(info.MinY) OrElse Double.IsNaN(info.MaxX) OrElse Double.IsNaN(info.MaxY) Then Return False
        Return Math.Max(info.Width, info.Height) > 0.000001R
    End Function
End Class
