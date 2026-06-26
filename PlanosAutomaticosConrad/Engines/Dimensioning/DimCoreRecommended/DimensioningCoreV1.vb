Option Strict Off

Imports System.Globalization
Imports System.Linq
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport

Namespace DimensioningCore
    Public NotInheritable Class DimensioningCoreV1
        Private Const OffsetSheet As Double = 0.02R
        Private Const WindowMargin As Double = 0.025R
        Private Const LaneSpacing As Double = 0.008R
        Private Const FirstOffset As Double = 0.012R
        Private Const MaxOffset As Double = 0.05R
        Private Const MinLengthSheet As Double = 0.004R
        Private Const MinLengthRaw As Double = 0.005R
        Private Const DuplicateCoordTolerance As Double = 0.001R
        Private Const DuplicateLengthTolerance As Double = 0.001R
        Private Const MaxHorizontalDimsPerView As Integer = 8
        Private Const MaxVerticalDimsPerView As Integer = 8
        Private Const MaxTotalDimsPerView As Integer = 16
        Private Const MinTotalRatio As Double = 0.85R
        Private Const MaxInclinedRatio As Double = 0.2R
        Private Const Tol As Double = 0.0000001R
        Private Const ValueTolerance As Double = 0.0005R
        Private Const GeometryMatchTolerance As Double = 0.0005R
        Private ReadOnly _log As Action(Of String)

        Public Sub New(Optional log As Action(Of String) = Nothing)
            _log = log
        End Sub

        Public Function RunDimCoreV1(draftDoc As DraftDocument,
                                     snapshot As DimensioningLab.DVGeom2Snapshot,
                                     mode As DimCoreMode) As DimCoreResult
            Dim result As New DimCoreResult()
            Log("[DIMCORE][ENTER]")
            Log("[DIMCORE][MODE] mode=" & mode.ToString())
            Log("[DIMCORE][DOC] path=" & If(snapshot Is Nothing, "", snapshot.DftPath))

            If draftDoc Is Nothing Then
                result.Success = False
                result.Reason = "draft_missing"
                Finish(result)
                Return result
            End If

            If snapshot Is Nothing Then
                result.Success = False
                result.Reason = "dvgeom2_snapshot_missing"
                Finish(result)
                Return result
            End If

            Log("[DIMCORE][SOURCE] source=DVGEOM2 lines=" & snapshot.Summary.LineCount.ToString(CultureInfo.InvariantCulture) &
                " usable=" & snapshot.Summary.UsableLineCount.ToString(CultureInfo.InvariantCulture) &
                " comErrors=" & snapshot.Summary.ComErrorCount.ToString(CultureInfo.InvariantCulture))

            Dim candidates = BuildCandidatesFromDvGeom2(snapshot, result)
            If candidates.Count = 0 Then
                result.Success = False
                result.Reason = "no_orthogonal_view_candidates"
                Finish(result)
                Return result
            End If

            If mode = DimCoreMode.MultiViewWindowAll Then
                Return RunMultiViewWindowAll(draftDoc, candidates, result)
            End If
            If mode = DimCoreMode.MultiViewTotalsOnly Then
                Return RunMultiViewTotalsOnly(draftDoc, candidates, result)
            End If
            If mode = DimCoreMode.ApplyAllOrthogonalViews Then
                Return RunPrimaryExteriorTotalsOnly(draftDoc, candidates, result)
            End If

            Dim toProcess As IEnumerable(Of DimCoreViewCandidate) = candidates
            If mode = DimCoreMode.TestOneView Then toProcess = candidates.Take(1)

            For Each vc As DimCoreViewCandidate In toProcess
                Dim sheet As Sheet = TryCast(vc.View.SheetObject, Sheet)
                If sheet Is Nothing Then
                    Log("[DIMCORE][VIEW][SKIP] view=" & vc.Name & " reason=sheet_object_missing")
                    Continue For
                End If

                Dim dims As Dimensions = Nothing
                If mode <> DimCoreMode.Preview Then
                    Try
                        Try
                            sheet.Activate()
                        Catch
                        End Try
                        dims = CType(sheet.Dimensions, Dimensions)
                    Catch ex As Exception
                        result.Success = False
                        result.Reason = "sheet_dimensions_unavailable"
                        Log("[DIMCORE][DIM][FAIL] method=Sheet.Dimensions message=" & OneLine(ex.Message))
                        Continue For
                    End Try
                End If

                Dim sheetArea As BoundingBox2D = DimCoreSheetAreaService.TryGetSheetWorkArea(sheet, Sub(m) Log(m))
                LogUsableArea(sheetArea)
                LogExistingDimensions(sheet)
                Dim h = SelectHorizontalTotal(vc)
                Dim v = SelectVerticalTotal(vc)
                If h Is Nothing OrElse v Is Nothing Then Continue For

                Dim hp = ComputeHorizontalPlacement(vc, h, sheetArea)
                Dim vp = ComputeVerticalPlacement(vc, v, sheetArea)
                Log("[DIMCORE][PLACEMENT][H] view=" & vc.Name & " side=" & hp.Side & " x=" & Fmt(hp.X) & " y=" & Fmt(hp.Y) & " offset=" & Fmt(hp.Offset))
                Log("[DIMCORE][PLACEMENT][V] view=" & vc.Name & " side=" & vp.Side & " x=" & Fmt(vp.X) & " y=" & Fmt(vp.Y) & " offset=" & Fmt(vp.Offset))

                If mode = DimCoreMode.Preview Then Continue For

                CreateDimension(draftDoc, dims, h, hp, vc, "H", result)
                CreateDimension(draftDoc, dims, v, vp, vc, "V", result)

                Try
                    draftDoc.UpdateAll(True)
                Catch
                End Try
            Next

            If mode = DimCoreMode.Preview Then
                result.Success = True
                result.Reason = "preview_completed"
            ElseIf result.DimsOk >= 2 AndAlso result.ValuesOk >= 2 AndAlso result.PlacementsOk >= 2 Then
                result.Success = True
                result.Reason = "dimension_value_and_placement_ok"
            ElseIf result.DimsOk >= 2 AndAlso result.ValuesOk >= 2 Then
                result.Success = False
                result.Reason = "dimension_value_ok_placement_failed"
            ElseIf result.ViewsAccepted > 0 Then
                result.Success = False
                result.Reason = "geometry_ok_dimension_method_failed"
            Else
                result.Success = False
                result.Reason = "no_dimensions_created"
            End If
            Finish(result)
            Return result
        End Function

        Private Function RunPrimaryExteriorTotalsOnly(draftDoc As DraftDocument,
                                                     candidates As List(Of DimCoreViewCandidate),
                                                     result As DimCoreResult) As DimCoreResult
            Log("[DIMCORE][PRIMARY_EXT][ENTER]")
            Dim primary As DimCoreViewCandidate = SelectPrimaryExteriorView(candidates)
            If primary Is Nothing Then
                result.Success = False
                result.Reason = "primary_view_not_found"
                Finish(result)
                Return result
            End If

            Dim sheet As Sheet = TryCast(primary.View.SheetObject, Sheet)
            If sheet Is Nothing Then
                result.Success = False
                result.Reason = "primary_sheet_missing"
                Log("[DIMCORE][REJECT] view=" & primary.Name & " reason=sheet_object_missing")
                Finish(result)
                Return result
            End If

            Dim dims As Dimensions = Nothing
            Try
                Try
                    sheet.Activate()
                Catch
                End Try
                dims = CType(sheet.Dimensions, Dimensions)
            Catch ex As Exception
                result.Success = False
                result.Reason = "sheet_dimensions_unavailable"
                Log("[DIMCORE][REJECT] view=" & primary.Name & " reason=sheet_dimensions_unavailable message=" & OneLine(ex.Message))
                Finish(result)
                Return result
            End Try

            Dim sheetArea As BoundingBox2D = DimCoreSheetAreaService.TryGetSheetWorkArea(sheet, Sub(m) Log(m))
            LogUsableArea(sheetArea)
            LogExistingDimensions(sheet)

            Dim created As Integer = 0
            Dim kept As Integer = 0
            Dim deleted As Integer = 0
            TryCreatePrimaryExteriorTotals(draftDoc, dims, primary, result, created, kept, deleted)

            Try
                draftDoc.UpdateAll(True)
            Catch
            End Try

            result.Success = kept >= 2
            result.Reason = If(result.Success, "primary_exterior_totals_created_with_adbo", "primary_exterior_totals_incomplete")
            Log("[DIMCORE][SUMMARY][EXTERIOR_PRIMARY] view=" & primary.Name &
                " created=" & created.ToString(CultureInfo.InvariantCulture) &
                " kept=" & kept.ToString(CultureInfo.InvariantCulture) &
                " deleted=" & deleted.ToString(CultureInfo.InvariantCulture))
            Finish(result)
            Return result
        End Function

        Private Function SelectPrimaryExteriorView(candidates As List(Of DimCoreViewCandidate)) As DimCoreViewCandidate
            If candidates Is Nothing OrElse candidates.Count = 0 Then Return Nothing
            Dim primary = candidates.
                Where(Function(c) c IsNot Nothing AndAlso c.View IsNot Nothing AndAlso
                                  c.View.SheetMinX.HasValue AndAlso c.View.SheetMaxX.HasValue AndAlso
                                  c.View.SheetMinY.HasValue AndAlso c.View.SheetMaxY.HasValue).
                OrderByDescending(Function(c) (c.View.SheetMaxX.Value - c.View.SheetMinX.Value) * (c.View.SheetMaxY.Value - c.View.SheetMinY.Value)).
                ThenBy(Function(c) c.View.SheetName).
                ThenBy(Function(c) c.View.ViewName).
                FirstOrDefault()
            If primary IsNot Nothing Then
                Log("[DIMCORE][VIEW_PRIMARY_SELECTED] name=" & primary.Name &
                    " sheet=" & primary.View.SheetName &
                    " reason=largest_orthogonal_sheet_area" &
                    " bbox=" & Fmt(primary.View.SheetMinX.Value) & "," & Fmt(primary.View.SheetMinY.Value) & "," &
                    Fmt(primary.View.SheetMaxX.Value) & "," & Fmt(primary.View.SheetMaxY.Value))
            End If
            Return primary
        End Function

        Private Sub TryCreatePrimaryExteriorTotals(draftDoc As DraftDocument,
                                                   dims As Dimensions,
                                                   vc As DimCoreViewCandidate,
                                                   result As DimCoreResult,
                                                   ByRef created As Integer,
                                                   ByRef kept As Integer,
                                                   ByRef deleted As Integer)
            Dim leftLine As DimensioningLab.DVGeom2LineInfo = Nothing
            Dim rightLine As DimensioningLab.DVGeom2LineInfo = Nothing
            If TrySelectExtremeLinePair(vc, "H", leftLine, rightLine) Then
                If TryCreateAdboExteriorDimension(dims, vc, "H", "H_TOTAL", leftLine, rightLine, result, created, kept, deleted) Then
                    Log("[DIMCORE][PRIMARY_EXT][H][OK] view=" & vc.Name)
                End If
            Else
                result.DimsRejected += 1
                Log("[DIMCORE][PRIMARY_EXT][H][SKIP] view=" & vc.Name & " reason=extreme_vertical_lines_missing")
            End If

            Dim bottomLine As DimensioningLab.DVGeom2LineInfo = Nothing
            Dim topLine As DimensioningLab.DVGeom2LineInfo = Nothing
            If TrySelectExtremeLinePair(vc, "V", bottomLine, topLine) Then
                If TryCreateAdboExteriorDimension(dims, vc, "V", "V_TOTAL", bottomLine, topLine, result, created, kept, deleted) Then
                    Log("[DIMCORE][PRIMARY_EXT][V][OK] view=" & vc.Name)
                End If
            Else
                result.DimsRejected += 1
                Log("[DIMCORE][PRIMARY_EXT][V][SKIP] view=" & vc.Name & " reason=extreme_horizontal_lines_missing")
            End If
        End Sub

        Private Function TrySelectExtremeLinePair(vc As DimCoreViewCandidate,
                                                  axis As String,
                                                  ByRef firstLine As DimensioningLab.DVGeom2LineInfo,
                                                  ByRef secondLine As DimensioningLab.DVGeom2LineInfo) As Boolean
            firstLine = Nothing
            secondLine = Nothing
            If vc Is Nothing OrElse vc.Lines Is Nothing Then Return False

            If String.Equals(axis, "H", StringComparison.OrdinalIgnoreCase) Then
                Dim verticals = vc.Lines.
                    Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso
                                      String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) AndAlso
                                      l.RawLength >= MinLengthRaw AndAlso l.SheetLength >= MinLengthSheet).
                    ToList()
                If verticals.Count < 2 Then Return False
                firstLine = verticals.OrderBy(Function(l) Math.Min(l.SheetStartX, l.SheetEndX)).
                    ThenByDescending(Function(l) l.SheetLength).
                    FirstOrDefault()
                secondLine = verticals.OrderByDescending(Function(l) Math.Max(l.SheetStartX, l.SheetEndX)).
                    ThenByDescending(Function(l) l.SheetLength).
                    FirstOrDefault()
            Else
                Dim horizontals = vc.Lines.
                    Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso
                                      String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso
                                      l.RawLength >= MinLengthRaw AndAlso l.SheetLength >= MinLengthSheet).
                    ToList()
                If horizontals.Count < 2 Then Return False
                firstLine = horizontals.OrderBy(Function(l) (l.SheetStartY + l.SheetEndY) / 2.0R).
                    ThenByDescending(Function(l) l.SheetLength).
                    FirstOrDefault()
                secondLine = horizontals.OrderByDescending(Function(l) (l.SheetStartY + l.SheetEndY) / 2.0R).
                    ThenByDescending(Function(l) l.SheetLength).
                    FirstOrDefault()
            End If

            If firstLine Is Nothing OrElse secondLine Is Nothing OrElse Object.ReferenceEquals(firstLine, secondLine) Then Return False
            Log("[DIMCORE][EXTREME_LINES_SELECTED] view=" & vc.Name &
                " axis=" & axis &
                " firstIdx=" & firstLine.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " secondIdx=" & secondLine.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " firstSheet=(" & Fmt(firstLine.SheetStartX) & "," & Fmt(firstLine.SheetStartY) & ")-(" & Fmt(firstLine.SheetEndX) & "," & Fmt(firstLine.SheetEndY) & ")" &
                " secondSheet=(" & Fmt(secondLine.SheetStartX) & "," & Fmt(secondLine.SheetStartY) & ")-(" & Fmt(secondLine.SheetEndX) & "," & Fmt(secondLine.SheetEndY) & ")")
            Return True
        End Function

        Private Function TryCreateAdboExteriorDimension(dims As Dimensions,
                                                        vc As DimCoreViewCandidate,
                                                        axis As String,
                                                        featureKind As String,
                                                        firstLine As DimensioningLab.DVGeom2LineInfo,
                                                        secondLine As DimensioningLab.DVGeom2LineInfo,
                                                        result As DimCoreResult,
                                                        ByRef created As Integer,
                                                        ByRef kept As Integer,
                                                        ByRef deleted As Integer) As Boolean
            Dim obj1 As Object = ResolveFallbackLineObject(vc, firstLine)
            Dim obj2 As Object = ResolveFallbackLineObject(vc, secondLine)
            If obj1 Is Nothing OrElse obj2 Is Nothing Then
                result.RefInvalid += 1
                result.DimsFail += 1
                Log("[DIMCORE][CREATE][REF_INVALID] view=" & vc.Name & " feature=" & featureKind & " message=extreme_line_object_missing")
                Return False
            End If

            Dim x1 As Double
            Dim y1 As Double
            Dim x2 As Double
            Dim y2 As Double
            Dim expectedRaw As Double
            Dim expectedSheet As Double
            If String.Equals(axis, "H", StringComparison.OrdinalIgnoreCase) Then
                Dim yDim = vc.View.SheetMaxY.Value + ComputeExteriorClearance(vc, "H")
                x1 = LineSheetX(firstLine)
                y1 = yDim
                x2 = LineSheetX(secondLine)
                y2 = yDim
                expectedRaw = Math.Abs(LineRawX(secondLine) - LineRawX(firstLine))
                expectedSheet = Math.Abs(x2 - x1)
            Else
                Dim xDim = vc.View.SheetMaxX.Value + ComputeExteriorClearance(vc, "V")
                x1 = xDim
                y1 = LineSheetY(firstLine)
                x2 = xDim
                y2 = LineSheetY(secondLine)
                expectedRaw = Math.Abs(LineRawY(secondLine) - LineRawY(firstLine))
                expectedSheet = Math.Abs(y2 - y1)
            End If

            result.DimsTried += 1
            result.AdboFallbackTried += 1
            Log("[DIMCORE][ADBO_ARGS] view=" & vc.Name &
                " feature=" & featureKind &
                " axis=" & axis &
                " firstIdx=" & firstLine.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " secondIdx=" & secondLine.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " p1=(" & Fmt(x1) & "," & Fmt(y1) & ")" &
                " p2=(" & Fmt(x2) & "," & Fmt(y2) & ")" &
                " expectedRaw=" & Fmt(expectedRaw) &
                " expectedSheet=" & Fmt(expectedSheet))

            Dim dimObj As Object = Nothing
            Dim methodUsed As String = ""
            Dim adboLogger As New AppLogger(AddressOf Log)
            If Not DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(dims, obj1, obj2, x1, y1, x2, y2, adboLogger, vc.Name & "_" & featureKind, False, dimObj, methodUsed) OrElse dimObj Is Nothing Then
                result.CreationFailed += 1
                result.DimsFail += 1
                Log("[DIMCORE][CREATE][FAIL] view=" & vc.Name & " feature=" & featureKind & " method=AddDistanceBetweenObjects")
                Return False
            End If

            created += 1
            Dim dimTyped As Dimension = TryCast(dimObj, Dimension)
            If dimTyped IsNot Nothing Then TryCenterDimensionText(dimTyped, axis)

            Dim valueRaw = If(dimTyped Is Nothing, Double.NaN, ReadDimensionValue(dimTyped))
            Dim valueDiff = If(Double.IsNaN(valueRaw), Double.NaN, Math.Abs(valueRaw - expectedRaw))
            Dim valueOk = Not Double.IsNaN(valueDiff) AndAlso valueDiff <= ValueTolerance
            Log("[DIMCORE][VERIFY][VALUE] view=" & vc.Name &
                " feature=" & featureKind &
                " value=" & Fmt(valueRaw) &
                " expectedRaw=" & Fmt(expectedRaw) &
                " expectedSheet=" & Fmt(expectedSheet) &
                " diff=" & Fmt(valueDiff) &
                " ok=" & valueOk.ToString())

            Dim visualOk = ValidateVisualState(dimObj, vc, featureKind)
            Dim connectedOk = ValidateConnectedState(dimObj, vc, featureKind)
            If valueOk AndAlso visualOk AndAlso connectedOk Then
                result.DimsOk += 1
                result.DimsKept += 1
                result.ValuesOk += 1
                result.PlacementsOk += 1
                result.AdboFallbackKept += 1
                kept += 1
                Log("[DIMCORE][KEEP] view=" & vc.Name & " feature=" & featureKind & " method=" & methodUsed & " reason=adbo_value_visual_connected_ok")
                Return True
            End If

            result.DimsRejected += 1
            result.DimsFail += 1
            If Not visualOk Then result.PlacementsFail += 1
            If Not valueOk OrElse Not connectedOk Then result.AdboFallbackRejected += 1
            Log("[DIMCORE][FALSE_POSITIVE_REJECTED] view=" & vc.Name &
                " feature=" & featureKind &
                " valueOk=" & valueOk.ToString() &
                " visualOk=" & visualOk.ToString() &
                " connectedOk=" & connectedOk.ToString())
            DimensionPlacementService.TryDeleteDimension(dimObj)
            deleted += 1
            Return False
        End Function

        Private Function ValidateVisualState(dimObj As Object, vc As DimCoreViewCandidate, featureKind As String) As Boolean
            Dim lineCount As Integer = 0
            Dim arcCount As Integer = 0
            Dim textCount As Integer = 0
            Dim displayRead = DimensionPlacementService.TryReadDisplayDataCounts(dimObj, lineCount, arcCount, textCount)
            Dim minX As Double = 0.0R
            Dim minY As Double = 0.0R
            Dim maxX As Double = 0.0R
            Dim maxY As Double = 0.0R
            Dim rangeOk = DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY)
            Dim visualOk = displayRead AndAlso (lineCount > 0 OrElse arcCount > 0 OrElse textCount > 0) AndAlso rangeOk
            Log("[DIMCORE][DIM_VISUAL_VALIDATE] view=" & vc.Name &
                " feature=" & featureKind &
                " displayRead=" & displayRead.ToString() &
                " lineCount=" & lineCount.ToString(CultureInfo.InvariantCulture) &
                " arcCount=" & arcCount.ToString(CultureInfo.InvariantCulture) &
                " textCount=" & textCount.ToString(CultureInfo.InvariantCulture) &
                " rangeOk=" & rangeOk.ToString() &
                " range=(" & Fmt(minX) & "," & Fmt(minY) & ")-(" & Fmt(maxX) & "," & Fmt(maxY) & ")" &
                " ok=" & visualOk.ToString())
            Return visualOk
        End Function

        Private Function ValidateConnectedState(dimObj As Object, vc As DimCoreViewCandidate, featureKind As String) As Boolean
            Dim statusValue As Integer = 0
            Dim statusName = ReadDimensionStatusName(dimObj, statusValue)
            Dim relatedCount = TryReadRelatedCount(dimObj)
            Dim connectedOk = (statusValue = 4 OrElse relatedCount > 0)
            Log("[DIMCORE][DIM_CONNECTED_VALIDATE] view=" & vc.Name &
                " feature=" & featureKind &
                " status=" & statusValue.ToString(CultureInfo.InvariantCulture) &
                " statusName=" & statusName &
                " relatedCount=" & relatedCount.ToString(CultureInfo.InvariantCulture) &
                " ok=" & connectedOk.ToString())
            Return connectedOk
        End Function

        Private Shared Function TryReadRelatedCount(dimObj As Object) As Integer
            If dimObj Is Nothing Then Return 0
            Try
                Return Convert.ToInt32(CallByName(dimObj, "GetRelatedCount", CallType.Method), CultureInfo.InvariantCulture)
            Catch
            End Try
            Try
                Dim count As Integer = 0
                CallByName(dimObj, "GetRelatedCount", CallType.Method, count)
                Return count
            Catch
            End Try
            Return 0
        End Function

        Private Shared Function ComputeExteriorClearance(vc As DimCoreViewCandidate, axis As String) As Double
            If vc Is Nothing OrElse vc.View Is Nothing OrElse Not vc.View.SheetMinX.HasValue OrElse Not vc.View.SheetMaxX.HasValue OrElse Not vc.View.SheetMinY.HasValue OrElse Not vc.View.SheetMaxY.HasValue Then Return 0.004R
            Dim width = Math.Abs(vc.View.SheetMaxX.Value - vc.View.SheetMinX.Value)
            Dim height = Math.Abs(vc.View.SheetMaxY.Value - vc.View.SheetMinY.Value)
            If String.Equals(axis, "H", StringComparison.OrdinalIgnoreCase) Then
                Return Math.Max(0.004R, Math.Min(0.012R, height * 0.1R))
            End If
            Return Math.Max(0.004R, Math.Min(0.012R, width * 0.04R))
        End Function

        Private Shared Function LineRawX(line As DimensioningLab.DVGeom2LineInfo) As Double
            Return (line.RawStartX + line.RawEndX) / 2.0R
        End Function

        Private Shared Function LineRawY(line As DimensioningLab.DVGeom2LineInfo) As Double
            Return (line.RawStartY + line.RawEndY) / 2.0R
        End Function

        Private Shared Function LineSheetX(line As DimensioningLab.DVGeom2LineInfo) As Double
            Return (line.SheetStartX + line.SheetEndX) / 2.0R
        End Function

        Private Shared Function LineSheetY(line As DimensioningLab.DVGeom2LineInfo) As Double
            Return (line.SheetStartY + line.SheetEndY) / 2.0R
        End Function

        Private Function RunMultiViewWindowAll(draftDoc As DraftDocument,
                                               candidates As List(Of DimCoreViewCandidate),
                                               result As DimCoreResult) As DimCoreResult
            Log("[DIMCORE][MULTI][ENTER]")
            Dim allViewBoxes As New List(Of BoundingBox2D)()
            For Each candidate In candidates
                allViewBoxes.Add(New BoundingBox2D With {
                    .MinX = candidate.View.SheetMinX.Value,
                    .MinY = candidate.View.SheetMinY.Value,
                    .MaxX = candidate.View.SheetMaxX.Value,
                    .MaxY = candidate.View.SheetMaxY.Value
                })
            Next

            For Each vc As DimCoreViewCandidate In candidates
                Log("[DIMCORE][MULTI][VIEW] view=" & vc.Name)
                Dim sheet As Sheet = TryCast(vc.View.SheetObject, Sheet)
                If sheet Is Nothing Then
                    Log("[DIMCORE][VIEW][SKIP] view=" & vc.Name & " reason=sheet_object_missing")
                    Continue For
                End If

                Dim dims As Dimensions = Nothing
                Try
                    Try
                        sheet.Activate()
                    Catch
                    End Try
                    dims = CType(sheet.Dimensions, Dimensions)
                Catch ex As Exception
                    result.DimsFail += 1
                    Log("[DIMCORE][DIM][FAIL] method=Sheet.Dimensions message=" & OneLine(ex.Message))
                    Continue For
                End Try

                Dim sheetArea As BoundingBox2D = DimCoreSheetAreaService.TryGetSheetWorkArea(sheet, Sub(m) Log(m))
                Dim dimWindow As DimCoreWindow = BuildDimWindow(vc, sheetArea)
                Dim blockedZones As List(Of BoundingBox2D) = BuildBlockedZones(sheetArea, vc, allViewBoxes)
                Log("[DIMCORE][WINDOW][BBOX] view=" & vc.Name &
                    " minX=" & Fmt(vc.View.SheetMinX.Value) &
                    " minY=" & Fmt(vc.View.SheetMinY.Value) &
                    " maxX=" & Fmt(vc.View.SheetMaxX.Value) &
                    " maxY=" & Fmt(vc.View.SheetMaxY.Value))
                Log("[DIMCORE][WINDOW][CREATE] view=" & vc.Name &
                    " minX=" & Fmt(dimWindow.MinX) &
                    " minY=" & Fmt(dimWindow.MinY) &
                    " maxX=" & Fmt(dimWindow.MaxX) &
                    " maxY=" & Fmt(dimWindow.MaxY))

                Dim horizontalCandidates = SelectHorizontalCandidates(vc)
                Dim verticalCandidates = SelectVerticalCandidates(vc)
                Dim viewDimsTriedBefore As Integer = result.DimsTried
                Dim viewDimsOkBefore As Integer = result.DimsOk
                Dim viewDimsRejectedBefore As Integer = result.DimsRejected
                Dim viewDimsKeptBefore As Integer = result.DimsKept

                ProcessWindowedCandidates(draftDoc, dims, vc, horizontalCandidates, "H", dimWindow, sheetArea, blockedZones, result)
                ProcessWindowedCandidates(draftDoc, dims, vc, verticalCandidates, "V", dimWindow, sheetArea, blockedZones, result)

                Log("[DIMCORE][SUMMARY][VIEW] view=" & vc.Name &
                    " bbox=" & Fmt(vc.View.SheetMinX.Value) & "," & Fmt(vc.View.SheetMinY.Value) & "," & Fmt(vc.View.SheetMaxX.Value) & "," & Fmt(vc.View.SheetMaxY.Value) &
                    " window=" & Fmt(dimWindow.MinX) & "," & Fmt(dimWindow.MinY) & "," & Fmt(dimWindow.MaxX) & "," & Fmt(dimWindow.MaxY) &
                    " horizontalCandidates=" & horizontalCandidates.Count.ToString(CultureInfo.InvariantCulture) &
                    " verticalCandidates=" & verticalCandidates.Count.ToString(CultureInfo.InvariantCulture) &
                    " dimsTried=" & (result.DimsTried - viewDimsTriedBefore).ToString(CultureInfo.InvariantCulture) &
                    " dimsOk=" & (result.DimsOk - viewDimsOkBefore).ToString(CultureInfo.InvariantCulture) &
                    " dimsRejected=" & (result.DimsRejected - viewDimsRejectedBefore).ToString(CultureInfo.InvariantCulture) &
                    " dimsKept=" & (result.DimsKept - viewDimsKeptBefore).ToString(CultureInfo.InvariantCulture))

                Try
                    draftDoc.UpdateAll(True)
                Catch
                End Try
            Next

            result.Success = result.DimsKept > 0
            result.Reason = If(result.Success, "windowed_multiview_dimensions_kept", "windowed_multiview_no_dimensions_kept")
            Finish(result)
            Return result
        End Function

        Private Function RunMultiViewTotalsOnly(draftDoc As DraftDocument,
                                                candidates As List(Of DimCoreViewCandidate),
                                                result As DimCoreResult) As DimCoreResult
            Log("[DIMCORE][MULTI][ENTER]")
            Dim allViewBoxes As New List(Of BoundingBox2D)()
            For Each candidate In candidates
                allViewBoxes.Add(New BoundingBox2D With {
                    .MinX = candidate.View.SheetMinX.Value,
                    .MinY = candidate.View.SheetMinY.Value,
                    .MaxX = candidate.View.SheetMaxX.Value,
                    .MaxY = candidate.View.SheetMaxY.Value
                })
            Next

            For Each vc As DimCoreViewCandidate In candidates
                Log("[DIMCORE][MULTI][VIEW] view=" & vc.Name)
                Dim sheet As Sheet = TryCast(vc.View.SheetObject, Sheet)
                If sheet Is Nothing Then
                    Log("[DIMCORE][REJECT] view=" & vc.Name & " reason=sheet_object_missing")
                    Continue For
                End If

                Dim dims As Dimensions = Nothing
                Try
                    Try
                        sheet.Activate()
                    Catch
                    End Try
                    dims = CType(sheet.Dimensions, Dimensions)
                Catch ex As Exception
                    result.DimsFail += 1
                    Log("[DIMCORE][REJECT] view=" & vc.Name & " reason=sheet_dimensions_unavailable message=" & OneLine(ex.Message))
                    Continue For
                End Try

                Dim sheetArea As BoundingBox2D = DimCoreSheetAreaService.TryGetSheetWorkArea(sheet, Sub(m) Log(m))
                Dim dimWindow As DimCoreWindow = BuildDimWindow(vc, sheetArea)
                Dim blockedZones As List(Of BoundingBox2D) = BuildBlockedZones(sheetArea, vc, allViewBoxes)
                Dim triedBefore = result.DimsTried
                Dim okBefore = result.DimsOk
                Dim keptBefore = result.DimsKept
                Dim rejectedBefore = result.DimsRejected

                Log("[DIMCORE][WINDOW][BBOX] view=" & vc.Name &
                    " minX=" & Fmt(vc.View.SheetMinX.Value) &
                    " minY=" & Fmt(vc.View.SheetMinY.Value) &
                    " maxX=" & Fmt(vc.View.SheetMaxX.Value) &
                    " maxY=" & Fmt(vc.View.SheetMaxY.Value))
                Log("[DIMCORE][WINDOW][CREATE] view=" & vc.Name &
                    " minX=" & Fmt(dimWindow.MinX) &
                    " minY=" & Fmt(dimWindow.MinY) &
                    " maxX=" & Fmt(dimWindow.MaxX) &
                    " maxY=" & Fmt(dimWindow.MaxY))

                Dim horizontalCandidates = AuditAndOrderReferenceCandidates(vc, "H")
                Dim verticalCandidates = AuditAndOrderReferenceCandidates(vc, "V")
                Dim canUseAddLength As Boolean = horizontalCandidates.Count > 0 OrElse verticalCandidates.Count > 0
                Dim useFallbackAdbo As Boolean = Not vc.IsPrimaryPreferred AndAlso Not canUseAddLength

                If horizontalCandidates.Count = 0 AndAlso Not useFallbackAdbo Then
                    result.DimsRejected += 1
                    result.ViewsSkippedNoReference += 1
                    Log("[DIMCORE][VIEW][SKIP_DIMENSIONING] view=" & vc.Name & " axis=H reason=no_reference_capable_lines")
                Else
                    If horizontalCandidates.Count > 0 Then
                        TryCreateTotalDimensionForView(draftDoc, dims, vc, horizontalCandidates, "H", "H_TOTAL", dimWindow, sheetArea, blockedZones, result)
                    Else
                        If Not TryCreateFallbackAdboTotalForView(draftDoc, dims, vc, "H", "H_TOTAL", dimWindow, sheetArea, blockedZones, result) Then
                            result.ViewsSkippedFallbackFailed += 1
                        End If
                    End If
                End If

                If verticalCandidates.Count = 0 AndAlso Not useFallbackAdbo Then
                    result.DimsRejected += 1
                    result.ViewsSkippedNoReference += 1
                    Log("[DIMCORE][VIEW][SKIP_DIMENSIONING] view=" & vc.Name & " axis=V reason=no_reference_capable_lines")
                Else
                    If verticalCandidates.Count > 0 Then
                        TryCreateTotalDimensionForView(draftDoc, dims, vc, verticalCandidates, "V", "V_TOTAL", dimWindow, sheetArea, blockedZones, result)
                    Else
                        If Not TryCreateFallbackAdboTotalForView(draftDoc, dims, vc, "V", "V_TOTAL", dimWindow, sheetArea, blockedZones, result) Then
                            result.ViewsSkippedFallbackFailed += 1
                        End If
                    End If
                End If

                Log("[DIMCORE][SUMMARY][VIEW] view=" & vc.Name &
                    " dimsTried=" & (result.DimsTried - triedBefore).ToString(CultureInfo.InvariantCulture) &
                    " dimsOk=" & (result.DimsOk - okBefore).ToString(CultureInfo.InvariantCulture) &
                    " dimsKept=" & (result.DimsKept - keptBefore).ToString(CultureInfo.InvariantCulture) &
                    " dimsRejected=" & (result.DimsRejected - rejectedBefore).ToString(CultureInfo.InvariantCulture))

                Try
                    draftDoc.UpdateAll(True)
                Catch
                End Try
            Next

            result.Success = result.DimsKept > 0
            result.Reason = If(result.Success, "multiview_totals_dimensions_kept", "multiview_totals_no_dimensions_kept")
            Finish(result)
            Return result
        End Function

        Private Function BuildCandidatesFromDvGeom2(snapshot As DimensioningLab.DVGeom2Snapshot, result As DimCoreResult) As List(Of DimCoreViewCandidate)
            Dim out As New List(Of DimCoreViewCandidate)()
            For Each v As DimensioningLab.DVGeom2ViewInfo In snapshot.Views
                If v Is Nothing Then Continue For
                result.ViewsEvaluated += 1
                Dim total As Integer = Math.Max(v.TotalLines, 1)
                Dim ratio As Double = CDbl(v.InclinedLines) / CDbl(total)
                Log("[DIMCORE][VIEW][EVAL] view=" & v.ViewName &
                    " total=" & v.TotalLines.ToString(CultureInfo.InvariantCulture) &
                    " usable=" & v.UsableLines.ToString(CultureInfo.InvariantCulture) &
                    " horizontal=" & v.HorizontalLines.ToString(CultureInfo.InvariantCulture) &
                    " vertical=" & v.VerticalLines.ToString(CultureInfo.InvariantCulture) &
                    " inclined=" & v.InclinedLines.ToString(CultureInfo.InvariantCulture) &
                    " inclinedRatio=" & Fmt(ratio))

                If ratio > MaxInclinedRatio Then
                    result.ViewsSkippedIso += 1
                    Log("[DIMCORE][VIEW][SKIP] view=" & v.ViewName & " reason=probably_isometric_or_inclined")
                    Continue For
                End If
                If v.UsableLines <= 0 OrElse v.HorizontalLines <= 0 OrElse v.VerticalLines <= 0 Then
                    Log("[DIMCORE][VIEW][SKIP] view=" & v.ViewName & " reason=missing_horizontal_or_vertical_lines")
                    Continue For
                End If
                If Not v.SheetMinX.HasValue OrElse Not v.SheetMaxX.HasValue OrElse Not v.SheetMinY.HasValue OrElse Not v.SheetMaxY.HasValue Then
                    Log("[DIMCORE][VIEW][SKIP] view=" & v.ViewName & " reason=missing_bbox")
                    Continue For
                End If

                Dim vc As New DimCoreViewCandidate With {.View = v, .InclinedRatio = ratio}
                vc.Lines.AddRange(snapshot.Lines.Where(Function(l) l IsNot Nothing AndAlso l.Usable AndAlso
                                                               String.Equals(l.ViewName, v.ViewName, StringComparison.OrdinalIgnoreCase) AndAlso
                                                               String.Equals(l.SheetName, v.SheetName, StringComparison.OrdinalIgnoreCase)))
                out.Add(vc)
                result.ViewsAccepted += 1
                Log("[DIMCORE][VIEW][ACCEPT] view=" & v.ViewName & " reason=orthogonal")
            Next
            Return out
        End Function

        Private Function SelectHorizontalTotal(vc As DimCoreViewCandidate) As DimCoreLineCandidate
            Dim width As Double = Math.Max(Tol, vc.View.SheetMaxX.Value - vc.View.SheetMinX.Value)
            Dim candidates = vc.Lines.Where(Function(l) String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso l.SheetLength > Tol).
                Select(Function(l) New DimCoreLineCandidate With {.Line = l, .Ratio = l.SheetLength / width, .Coordinate = (l.SheetStartY + l.SheetEndY) / 2.0R}).
                OrderByDescending(Function(c) c.Ratio >= MinTotalRatio).
                ThenByDescending(Function(c) c.Line.SheetLength).
                ThenByDescending(Function(c) c.Coordinate).
                ToList()
            If candidates.Count = 0 Then Return Nothing
            Dim best = candidates(0)
            Log("[DIMCORE][H_TOTAL][SELECT] view=" & vc.Name & " idx=" & best.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " reason=longest_horizontal_near_bbox_width")
            Return best
        End Function

        Private Function SelectVerticalTotal(vc As DimCoreViewCandidate) As DimCoreLineCandidate
            Dim height As Double = Math.Max(Tol, vc.View.SheetMaxY.Value - vc.View.SheetMinY.Value)
            Dim candidates = vc.Lines.Where(Function(l) String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) AndAlso l.SheetLength > Tol).
                Select(Function(l) New DimCoreLineCandidate With {.Line = l, .Ratio = l.SheetLength / height, .Coordinate = (l.SheetStartX + l.SheetEndX) / 2.0R}).
                OrderByDescending(Function(c) c.Ratio >= MinTotalRatio).
                ThenByDescending(Function(c) c.Line.SheetLength).
                ThenBy(Function(c) c.Coordinate).
                ToList()
            If candidates.Count = 0 Then Return Nothing
            Dim best = candidates(0)
            Log("[DIMCORE][V_TOTAL][SELECT] view=" & vc.Name & " idx=" & best.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " reason=longest_vertical_near_bbox_height")
            Return best
        End Function

        Private Function AuditAndOrderReferenceCandidates(vc As DimCoreViewCandidate, axis As String) As List(Of DimCoreLineCandidate)
            Dim rawCandidates As List(Of DimCoreLineCandidate) = If(axis = "H", SelectHorizontalCandidates(vc), SelectVerticalCandidates(vc))
            Dim audited As New List(Of DimCoreLineCandidate)()

            For Each candidate In rawCandidates
                Dim refObj As Object = Nothing
                Dim lineObj As Object = Nothing
                Dim refMode As String = ""
                Dim refError As String = ""
                Dim ok As Boolean = TryResolveReferenceForCandidate(vc, candidate, refObj, lineObj, refMode, refError, True)
                candidate.ReferenceOk = ok
                candidate.ReferenceError = If(ok, "", refError)
                candidate.ReferenceSource = If(ok, refMode, "None")
                Log("[DIMCORE][REF_AUDIT] view=" & vc.Name &
                    " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                    " orientation=" & candidate.Line.Orientation &
                    " lengthRaw=" & Fmt(candidate.Line.RawLength) &
                    " lengthSheet=" & Fmt(candidate.Line.SheetLength) &
                    " referenceOk=" & ok.ToString() &
                    " referenceSource=" & candidate.ReferenceSource &
                    " referenceError=" & candidate.ReferenceError)
                If ok Then audited.Add(candidate)
            Next

            Return audited.
                OrderByDescending(Function(c) c.Ratio >= MinTotalRatio).
                ThenByDescending(Function(c) c.Line.SheetLength).
                ThenBy(Function(c) If(axis = "H", -c.Coordinate, c.Coordinate)).
                ToList()
        End Function

        Private Function SelectHorizontalCandidates(vc As DimCoreViewCandidate) As List(Of DimCoreLineCandidate)
            Dim width As Double = Math.Max(Tol, vc.View.SheetMaxX.Value - vc.View.SheetMinX.Value)
            Dim candidates = vc.Lines.
                Where(Function(l) String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso
                                       l.RawLength >= MinLengthRaw AndAlso l.SheetLength >= MinLengthSheet).
                Select(Function(l) New DimCoreLineCandidate With {.Line = l, .Ratio = l.SheetLength / width, .Coordinate = (l.SheetStartY + l.SheetEndY) / 2.0R}).
                OrderByDescending(Function(c) c.Ratio).
                ThenByDescending(Function(c) c.Line.SheetLength).
                ToList()
            Return DeduplicateCandidates(vc, candidates, "H", MaxHorizontalDimsPerView)
        End Function

        Private Function SelectVerticalCandidates(vc As DimCoreViewCandidate) As List(Of DimCoreLineCandidate)
            Dim height As Double = Math.Max(Tol, vc.View.SheetMaxY.Value - vc.View.SheetMinY.Value)
            Dim candidates = vc.Lines.
                Where(Function(l) String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) AndAlso
                                       l.RawLength >= MinLengthRaw AndAlso l.SheetLength >= MinLengthSheet).
                Select(Function(l) New DimCoreLineCandidate With {.Line = l, .Ratio = l.SheetLength / height, .Coordinate = (l.SheetStartX + l.SheetEndX) / 2.0R}).
                OrderByDescending(Function(c) c.Ratio).
                ThenByDescending(Function(c) c.Line.SheetLength).
                ToList()
            Return DeduplicateCandidates(vc, candidates, "V", MaxVerticalDimsPerView)
        End Function

        Private Function DeduplicateCandidates(vc As DimCoreViewCandidate,
                                               source As List(Of DimCoreLineCandidate),
                                               axis As String,
                                               limit As Integer) As List(Of DimCoreLineCandidate)
            Dim out As New List(Of DimCoreLineCandidate)()
            For Each candidate In source
                Dim duplicate = out.Any(Function(existing) Math.Abs(existing.Coordinate - candidate.Coordinate) <= DuplicateCoordTolerance AndAlso
                                                          Math.Abs(existing.Line.SheetLength - candidate.Line.SheetLength) <= DuplicateLengthTolerance)
                If duplicate Then
                    Log("[DIMCORE][CAND][DUP_SKIP] view=" & vc.Name &
                        " axis=" & axis &
                        " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture))
                    Continue For
                End If
                If axis = "H" Then
                    Log("[DIMCORE][CAND][H_LINE] view=" & vc.Name &
                        " idx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                        " lenSheet=" & Fmt(candidate.Line.SheetLength) &
                        " y=" & Fmt(candidate.Coordinate))
                Else
                    Log("[DIMCORE][CAND][V_LINE] view=" & vc.Name &
                        " idx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                        " lenSheet=" & Fmt(candidate.Line.SheetLength) &
                        " x=" & Fmt(candidate.Coordinate))
                End If
                out.Add(candidate)
                If out.Count >= limit Then
                    Log("[DIMCORE][LIMIT][SKIP] view=" & vc.Name &
                        " axis=" & axis &
                        " max=" & limit.ToString(CultureInfo.InvariantCulture))
                    Exit For
                End If
            Next
            Return out
        End Function

        Private Function ComputeHorizontalPlacement(vc As DimCoreViewCandidate, line As DimCoreLineCandidate, sheetArea As BoundingBox2D) As DimCorePlacementResult
            Dim topY = vc.View.SheetMaxY.Value + OffsetSheet
            Dim bottomY = vc.View.SheetMinY.Value - OffsetSheet
            Dim centerX As Double = (line.Line.SheetStartX + line.Line.SheetEndX) / 2.0R
            Dim topInside As Boolean = IsInsideUsable(centerX, topY, sheetArea)
            Dim bottomInside As Boolean = IsInsideUsable(centerX, bottomY, sheetArea)
            Dim useTop As Boolean = topInside OrElse Not bottomInside
            Dim lineY As Double = (line.Line.SheetStartY + line.Line.SheetEndY) / 2.0R
            Dim y As Double = If(useTop, topY, bottomY)
            Dim outside = IsPlacementOutsideBBox("H", If(useTop, "top", "bottom"), centerX, y, vc.View)
            Dim absTrack = Math.Max(0.001R, Math.Abs(y - lineY))
            Dim preferred = If(useTop, absTrack, -absTrack)
            Return New DimCorePlacementResult With {
                .Orientation = "H",
                .Side = If(useTop, "top", "bottom"),
                .X = centerX,
                .Y = y,
                .Offset = OffsetSheet,
                .TrackDistance = preferred,
                .PreferredTrackDistance = preferred,
                .AlternateTrackDistance = -preferred,
                .OutsideBBox = outside,
                .InsideUsable = IsInsideUsable(centerX, y, sheetArea)
            }
        End Function

        Private Function ComputeVerticalPlacement(vc As DimCoreViewCandidate, line As DimCoreLineCandidate, sheetArea As BoundingBox2D) As DimCorePlacementResult
            Dim leftX = vc.View.SheetMinX.Value - OffsetSheet
            Dim rightX = vc.View.SheetMaxX.Value + OffsetSheet
            Dim centerY As Double = (line.Line.SheetStartY + line.Line.SheetEndY) / 2.0R
            Dim leftInside As Boolean = IsInsideUsable(leftX, centerY, sheetArea)
            Dim rightInside As Boolean = IsInsideUsable(rightX, centerY, sheetArea)
            Dim useLeft As Boolean = leftInside OrElse Not rightInside
            Dim lineX As Double = (line.Line.SheetStartX + line.Line.SheetEndX) / 2.0R
            Dim x As Double = If(useLeft, leftX, rightX)
            Dim outside = IsPlacementOutsideBBox("V", If(useLeft, "left", "right"), x, centerY, vc.View)
            Dim absTrack = Math.Max(0.001R, Math.Abs(x - lineX))
            Dim preferred = If(useLeft, -absTrack, absTrack)
            Return New DimCorePlacementResult With {
                .Orientation = "V",
                .Side = If(useLeft, "left", "right"),
                .X = x,
                .Y = centerY,
                .Offset = OffsetSheet,
                .TrackDistance = preferred,
                .PreferredTrackDistance = preferred,
                .AlternateTrackDistance = -preferred,
                .OutsideBBox = outside,
                .InsideUsable = IsInsideUsable(x, centerY, sheetArea)
            }
        End Function

        Private Function BuildDimWindow(vc As DimCoreViewCandidate, sheetArea As BoundingBox2D) As DimCoreWindow
            Dim minX = Math.Max(sheetArea.MinX, vc.View.SheetMinX.Value - WindowMargin)
            Dim minY = Math.Max(sheetArea.MinY, vc.View.SheetMinY.Value - WindowMargin)
            Dim maxX = Math.Min(sheetArea.MaxX, vc.View.SheetMaxX.Value + WindowMargin)
            Dim maxY = Math.Min(sheetArea.MaxY, vc.View.SheetMaxY.Value + WindowMargin)
            Return New DimCoreWindow With {.MinX = minX, .MinY = minY, .MaxX = maxX, .MaxY = maxY}
        End Function

        Private Function BuildBlockedZones(sheetArea As BoundingBox2D,
                                           currentView As DimCoreViewCandidate,
                                           allViewBoxes As IEnumerable(Of BoundingBox2D)) As List(Of BoundingBox2D)
            Dim zones As New List(Of BoundingBox2D)()
            If sheetArea IsNot Nothing Then
                Dim titleBlockWidth As Double = Math.Min(0.17R, Math.Max(0.08R, sheetArea.Width * 0.4R))
                Dim titleBlockHeight As Double = Math.Min(0.055R, Math.Max(0.03R, sheetArea.Height * 0.25R))
                zones.Add(New BoundingBox2D With {
                    .MinX = sheetArea.MaxX - titleBlockWidth,
                    .MinY = sheetArea.MinY,
                    .MaxX = sheetArea.MaxX,
                    .MaxY = sheetArea.MinY + titleBlockHeight
                })
                zones.Add(New BoundingBox2D With {
                    .MinX = sheetArea.MinX,
                    .MinY = sheetArea.MaxY - 0.016R,
                    .MaxX = sheetArea.MaxX,
                    .MaxY = sheetArea.MaxY
                })
            End If

            For Each box In allViewBoxes
                If box Is Nothing Then Continue For
                If Math.Abs(box.MinX - currentView.View.SheetMinX.Value) <= Tol AndAlso
                   Math.Abs(box.MaxX - currentView.View.SheetMaxX.Value) <= Tol AndAlso
                   Math.Abs(box.MinY - currentView.View.SheetMinY.Value) <= Tol AndAlso
                   Math.Abs(box.MaxY - currentView.View.SheetMaxY.Value) <= Tol Then
                    Continue For
                End If
                zones.Add(box)
            Next
            Return zones
        End Function

        Private Sub ProcessWindowedCandidates(draftDoc As DraftDocument,
                                              dims As Dimensions,
                                              vc As DimCoreViewCandidate,
                                              candidates As List(Of DimCoreLineCandidate),
                                              axis As String,
                                              dimWindow As DimCoreWindow,
                                              sheetArea As BoundingBox2D,
                                              blockedZones As List(Of BoundingBox2D),
                                              result As DimCoreResult)
            Dim maxForAxis As Integer = If(axis = "H", MaxHorizontalDimsPerView, MaxVerticalDimsPerView)
            Dim keptForAxis As Integer = 0
            For index As Integer = 0 To candidates.Count - 1
                If keptForAxis >= maxForAxis OrElse result.DimsKept >= MaxTotalDimsPerView * Math.Max(1, result.ViewsAccepted) Then Exit For
                Dim candidate = candidates(index)
                Dim featureKind As String = If(index = 0, axis & "_TOTAL", axis & "_PARTIAL")
                Dim placements = BuildLanePlacements(vc, candidate, axis, index, sheetArea)
                Dim accepted As Boolean = False

                For Each placement In placements
                    Log("[DIMCORE][LANE][TRY] view=" & vc.Name &
                        " feature=" & featureKind &
                        " side=" & placement.Side &
                        " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture) &
                        " x=" & Fmt(placement.X) &
                        " y=" & Fmt(placement.Y))
                    Dim legacyOutcome As String = ""
                    Dim legacySource As Object = candidate.Line.SourceLineObject
                    Dim legacyRef As Object = ResolveLengthReference(legacySource)
                    Dim created = TryCreateAndValidateWindowedDimension(draftDoc, dims, candidate, placement, vc, axis, featureKind, dimWindow, blockedZones, result, legacyRef, legacySource, "LegacyReference", legacyOutcome)
                    If created Then
                        keptForAxis += 1
                        accepted = True
                        Log("[DIMCORE][LANE][OK] view=" & vc.Name &
                            " feature=" & featureKind &
                            " side=" & placement.Side &
                            " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture))
                        Exit For
                    End If
                    Log("[DIMCORE][LANE][FAIL] view=" & vc.Name &
                        " feature=" & featureKind &
                        " side=" & placement.Side &
                        " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture))
                Next

                If Not accepted Then
                    result.DimsRejected += 1
                    Log("[DIMCORE][WINDOW][REJECT] reason=no_safe_lane view=" & vc.Name &
                        " feature=" & featureKind &
                        " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture))
                End If
            Next
        End Sub

        Private Sub TryCreateTotalDimensionForView(draftDoc As DraftDocument,
                                                   dims As Dimensions,
                                                   vc As DimCoreViewCandidate,
                                                   candidates As List(Of DimCoreLineCandidate),
                                                   axis As String,
                                                   featureKind As String,
                                                   dimWindow As DimCoreWindow,
                                                   sheetArea As BoundingBox2D,
                                                   blockedZones As List(Of BoundingBox2D),
                                                   result As DimCoreResult)
            For Each candidate In candidates
                Dim refObj As Object = Nothing
                Dim lineObj As Object = Nothing
                Dim refMode As String = ""
                Dim refError As String = ""
                If Not TryResolveReferenceForCandidate(vc, candidate, refObj, lineObj, refMode, refError, False) Then
                    result.RefInvalid += 1
                    Log("[DIMCORE][CREATE][REF_INVALID] view=" & vc.Name &
                        " feature=" & featureKind &
                        " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                        " message=" & refError)
                    Continue For
                End If

                Dim placements = BuildLanePlacements(vc, candidate, axis, 0, sheetArea)
                For Each placement In placements
                    Log("[DIMCORE][LANE][TRY] view=" & vc.Name &
                        " feature=" & featureKind &
                        " side=" & placement.Side &
                        " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture) &
                        " x=" & Fmt(placement.X) &
                        " y=" & Fmt(placement.Y))
                    Dim outcome As String = ""
                    If TryCreateAndValidateWindowedDimension(draftDoc, dims, candidate, placement, vc, axis, featureKind, dimWindow, blockedZones, result, refObj, lineObj, refMode, outcome) Then
                        Log("[DIMCORE][LANE][OK] view=" & vc.Name &
                            " feature=" & featureKind &
                            " side=" & placement.Side &
                            " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture))
                        Exit Sub
                    End If
                    Log("[DIMCORE][LANE][FAIL] view=" & vc.Name &
                        " feature=" & featureKind &
                        " side=" & placement.Side &
                        " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture))
                    If String.Equals(outcome, "ref_invalid", StringComparison.OrdinalIgnoreCase) OrElse
                       String.Equals(outcome, "creation_failed", StringComparison.OrdinalIgnoreCase) Then
                        Exit For
                    End If
                Next
            Next

            result.NoSafeLane += 1
            result.DimsRejected += 1
            Log("[DIMCORE][REJECT] view=" & vc.Name &
                " feature=" & featureKind &
                " reason=no_safe_lane")
        End Sub

        Private Function BuildLanePlacements(vc As DimCoreViewCandidate,
                                             line As DimCoreLineCandidate,
                                             axis As String,
                                             featureIndex As Integer,
                                             sheetArea As BoundingBox2D) As List(Of DimCorePlacementResult)
            Dim placements As New List(Of DimCorePlacementResult)()
            Dim maxLane As Integer = Math.Max(1, CInt(Math.Floor((MaxOffset - FirstOffset) / LaneSpacing)) + 1)
            Dim lineY As Double = (line.Line.SheetStartY + line.Line.SheetEndY) / 2.0R
            Dim lineX As Double = (line.Line.SheetStartX + line.Line.SheetEndX) / 2.0R
            Dim centerX As Double = (line.Line.SheetStartX + line.Line.SheetEndX) / 2.0R
            Dim centerY As Double = (line.Line.SheetStartY + line.Line.SheetEndY) / 2.0R

            For lane As Integer = 0 To maxLane - 1
                Dim offset = FirstOffset + lane * LaneSpacing
                If axis = "H" Then
                    Dim topY = vc.View.SheetMaxY.Value + offset
                    Dim bottomY = vc.View.SheetMinY.Value - offset
                    placements.Add(New DimCorePlacementResult With {
                        .Orientation = "H",
                        .Side = "top",
                        .LaneIndex = lane + 1,
                        .X = centerX,
                        .Y = topY,
                        .Offset = offset,
                        .TrackDistance = Math.Max(0.001R, Math.Abs(topY - lineY)),
                        .PreferredTrackDistance = Math.Max(0.001R, Math.Abs(topY - lineY)),
                        .AlternateTrackDistance = -Math.Max(0.001R, Math.Abs(topY - lineY)),
                        .OutsideBBox = True,
                        .InsideUsable = IsInsideUsable(centerX, topY, sheetArea)
                    })
                Else
                    Dim leftX = vc.View.SheetMinX.Value - offset
                    Dim rightX = vc.View.SheetMaxX.Value + offset
                    placements.Add(New DimCorePlacementResult With {
                        .Orientation = "V",
                        .Side = "left",
                        .LaneIndex = lane + 1,
                        .X = leftX,
                        .Y = centerY,
                        .Offset = offset,
                        .TrackDistance = -Math.Max(0.001R, Math.Abs(leftX - lineX)),
                        .PreferredTrackDistance = -Math.Max(0.001R, Math.Abs(leftX - lineX)),
                        .AlternateTrackDistance = Math.Max(0.001R, Math.Abs(leftX - lineX)),
                        .OutsideBBox = True,
                        .InsideUsable = IsInsideUsable(leftX, centerY, sheetArea)
                    })
                End If
            Next

            For lane As Integer = 0 To maxLane - 1
                Dim offset = FirstOffset + lane * LaneSpacing
                If axis = "H" Then
                    Dim bottomY = vc.View.SheetMinY.Value - offset
                    placements.Add(New DimCorePlacementResult With {
                        .Orientation = "H",
                        .Side = "bottom",
                        .LaneIndex = lane + 1,
                        .X = centerX,
                        .Y = bottomY,
                        .Offset = offset,
                        .TrackDistance = -Math.Max(0.001R, Math.Abs(bottomY - lineY)),
                        .PreferredTrackDistance = -Math.Max(0.001R, Math.Abs(bottomY - lineY)),
                        .AlternateTrackDistance = Math.Max(0.001R, Math.Abs(bottomY - lineY)),
                        .OutsideBBox = True,
                        .InsideUsable = IsInsideUsable(centerX, bottomY, sheetArea)
                    })
                Else
                    Dim rightX = vc.View.SheetMaxX.Value + offset
                    placements.Add(New DimCorePlacementResult With {
                        .Orientation = "V",
                        .Side = "right",
                        .LaneIndex = lane + 1,
                        .X = rightX,
                        .Y = centerY,
                        .Offset = offset,
                        .TrackDistance = Math.Max(0.001R, Math.Abs(rightX - lineX)),
                        .PreferredTrackDistance = Math.Max(0.001R, Math.Abs(rightX - lineX)),
                        .AlternateTrackDistance = -Math.Max(0.001R, Math.Abs(rightX - lineX)),
                        .OutsideBBox = True,
                        .InsideUsable = IsInsideUsable(rightX, centerY, sheetArea)
                    })
                End If
            Next
            Return placements
        End Function

        Private Function TryCreateAndValidateWindowedDimension(draftDoc As DraftDocument,
                                                               dims As Dimensions,
                                                               line As DimCoreLineCandidate,
                                                               placement As DimCorePlacementResult,
                                                               vc As DimCoreViewCandidate,
                                                               axis As String,
                                                               featureKind As String,
                                                               dimWindow As DimCoreWindow,
                                                               blockedZones As List(Of BoundingBox2D),
                                                               result As DimCoreResult,
                                                               preparedRefObj As Object,
                                                               preparedLineObj As Object,
                                                               preparedRefMode As String,
                                                               ByRef outcome As String) As Boolean
            If Not placement.InsideUsable Then Return False
            result.DimsTried += 1
            Log("[DIMCORE][DIM][" & featureKind & "][TRY] view=" & vc.Name &
                " axis=" & axis &
                " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " method=AddLength")
            Dim dimObj As Dimension = Nothing
            Try
                Dim dimCreated As Boolean = False
                Dim createError As String = ""
                If preparedRefObj IsNot Nothing Then
                    Try
                        Log("[DIMCORE][CREATE_DIAG] view=" & vc.Name &
                            " feature=" & featureKind &
                            " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                            " method=AddLength refMode=" & preparedRefMode &
                            " result=TRY")
                        dimObj = dims.AddLength(preparedRefObj)
                        If dimObj IsNot Nothing Then
                            dimCreated = True
                            Log("[DIMCORE][CREATE_DIAG] view=" & vc.Name &
                                " feature=" & featureKind &
                                " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                                " method=AddLength refMode=" & preparedRefMode &
                                " result=OK")
                        End If
                    Catch ex As Exception
                        createError = OneLine(ex.Message)
                        Log("[DIMCORE][CREATE_DIAG] view=" & vc.Name &
                            " feature=" & featureKind &
                            " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                            " method=AddLength refMode=" & preparedRefMode &
                            " result=FAIL hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) &
                            " message=" & createError)
                    End Try
                End If
                If Not dimCreated AndAlso preparedLineObj IsNot Nothing Then
                    Try
                        Log("[DIMCORE][CREATE_DIAG] view=" & vc.Name &
                            " feature=" & featureKind &
                            " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                            " method=AddLength refMode=LineObjectDirect result=TRY")
                        dimObj = dims.AddLength(preparedLineObj)
                        If dimObj IsNot Nothing Then
                            dimCreated = True
                            Log("[DIMCORE][CREATE_DIAG] view=" & vc.Name &
                                " feature=" & featureKind &
                                " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                                " method=AddLength refMode=LineObjectDirect result=OK")
                        End If
                    Catch ex As Exception
                        createError = OneLine(ex.Message)
                        Log("[DIMCORE][CREATE_DIAG] view=" & vc.Name &
                            " feature=" & featureKind &
                            " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                            " method=AddLength refMode=LineObjectDirect result=FAIL hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) &
                            " message=" & createError)
                    End Try
                End If
                If Not dimCreated OrElse dimObj Is Nothing Then
                    result.CreationFailed += 1
                    result.DimsFail += 1
                    outcome = "creation_failed"
                    Log("[DIMCORE][REJECT] view=" & vc.Name &
                        " feature=" & featureKind &
                        " reason=creation_failed message=" & createError)
                    Return False
                End If
                Log("[DIMCORE][CREATE][TEMP] view=" & vc.Name & " feature=" & featureKind)

                TryCenterDimensionText(dimObj, axis)
                Dim placementOk = MoveDimensionExterior(draftDoc, dimObj, placement, vc, axis)
                If Not placementOk Then
                    result.PlacementFailed += 1
                    Log("[DIMCORE][REJECT] view=" & vc.Name &
                        " feature=" & featureKind &
                        " reason=trackdistance_failed")
                    DeleteDimension(dimObj)
                    result.DimsFail += 1
                    outcome = "placement_failed"
                    Return False
                End If

                Dim value As Double = ReadDimensionValue(dimObj)
                Dim diff As Double = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - line.Line.RawLength))
                Dim valueOk As Boolean = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                Log("[DIMCORE][VERIFY][VALUE] view=" & vc.Name &
                    " feature=" & featureKind &
                    " value=" & Fmt(value) &
                    " expectedRaw=" & Fmt(line.Line.RawLength) &
                    " diff=" & Fmt(diff) &
                    " ok=" & valueOk.ToString())
                If valueOk Then result.ValuesOk += 1

                Dim rx1 As Double = 0.0R, ry1 As Double = 0.0R, rx2 As Double = 0.0R, ry2 As Double = 0.0R
                Dim rangeOk As Boolean = TryReadDimensionRange(dimObj, rx1, ry1, rx2, ry2)
                Log("[DIMCORE][VERIFY][RANGE] ok=" & rangeOk.ToString() &
                    " minX=" & Fmt(Math.Min(rx1, rx2)) &
                    " minY=" & Fmt(Math.Min(ry1, ry2)) &
                    " maxX=" & Fmt(Math.Max(rx1, rx2)) &
                    " maxY=" & Fmt(Math.Max(ry1, ry2)))
                Dim windowOk As Boolean = rangeOk AndAlso IsRangeInsideWindow(rx1, ry1, rx2, ry2, dimWindow) AndAlso Not IntersectsAny(rx1, ry1, rx2, ry2, blockedZones)
                Log("[DIMCORE][VERIFY][WINDOW] ok=" & windowOk.ToString())

                If valueOk AndAlso windowOk Then
                    result.DimsOk += 1
                    result.DimsKept += 1
                    result.PlacementsOk += 1
                    Log("[DIMCORE][DIM][OK] view=" & vc.Name &
                        " feature=" & featureKind &
                        " axis=" & axis &
                        " method=AddLength")
                    Log("[DIMCORE][KEEP] view=" & vc.Name &
                        " feature=" & featureKind &
                        " side=" & placement.Side &
                        " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture) &
                        " reason=value_and_placement_ok")
                    result.AddLengthKept += 1
                    Return True
                End If

                If Not windowOk Then result.PlacementsFail += 1
                If Not windowOk Then result.PlacementFailed += 1
                Log("[DIMCORE][REJECT] view=" & vc.Name &
                    " feature=" & featureKind &
                    " reason=" & If(Not valueOk, "value_mismatch", "window_or_blocked"))
                result.DimsRejected += 1
                DeleteDimension(dimObj)
                result.DimsFail += 1
                outcome = If(Not valueOk, "creation_failed", "placement_failed")
                Return False
            Catch ex As Exception
                result.DimsFail += 1
                result.CreationFailed += 1
                Log("[DIMCORE][REJECT] view=" & vc.Name &
                    " feature=" & featureKind &
                    " reason=exception message=" & OneLine(ex.Message))
                If dimObj IsNot Nothing Then DeleteDimension(dimObj)
                outcome = "creation_failed"
                Return False
            End Try
        End Function

        Private Function TryResolveReferenceForCandidate(vc As DimCoreViewCandidate,
                                                         candidate As DimCoreLineCandidate,
                                                         ByRef refObj As Object,
                                                         ByRef lineObj As Object,
                                                         ByRef refMode As String,
                                                         ByRef refError As String,
                                                         quiet As Boolean) As Boolean
            refObj = Nothing
            lineObj = Nothing
            refMode = ""
            refError = ""

            Dim freshLine As Object = Nothing
            Dim rehydrateError As String = ""
            If TryRehydrateLineObject(vc, candidate.Line, freshLine, rehydrateError) Then
                lineObj = freshLine
                If Not quiet Then Log("[DIMCORE][REHYDRATE][OK] view=" & vc.Name & " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture))
                If Not quiet Then Log("[DIMCORE][REF][TRY_FRESH] view=" & vc.Name & " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture))
                Try
                    refObj = CallByName(freshLine, "Reference", CallType.Get)
                    If refObj IsNot Nothing Then
                        refMode = "FreshReference"
                        If Not quiet Then Log("[DIMCORE][REF][OK_FRESH] view=" & vc.Name & " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture))
                        Return True
                    End If
                Catch ex As Exception
                    refError = OneLine(ex.Message)
                    If Not quiet Then Log("[DIMCORE][REF][FAIL_FRESH] view=" & vc.Name & " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture) & " message=" & refError)
                End Try
            Else
                refError = rehydrateError
                If Not quiet Then Log("[DIMCORE][REHYDRATE][FAIL] view=" & vc.Name & " lineIdx=" & candidate.Line.LineIndex.ToString(CultureInfo.InvariantCulture) & " message=" & refError)
            End If

            Dim source As Object = candidate.Line.SourceLineObject
            If source IsNot Nothing Then
                If lineObj Is Nothing Then lineObj = source
                Try
                    refObj = CallByName(source, "Reference", CallType.Get)
                    If refObj IsNot Nothing Then
                        refMode = "SnapshotReference"
                        refError = ""
                        Return True
                    End If
                Catch ex As Exception
                    refError = OneLine(ex.Message)
                End Try
            ElseIf String.IsNullOrWhiteSpace(refError) Then
                refError = "source_line_missing"
            End If

            Return False
        End Function

        Private Function TryRehydrateLineObject(vc As DimCoreViewCandidate,
                                                line As DimensioningLab.DVGeom2LineInfo,
                                                ByRef lineObj As Object,
                                                ByRef errorMessage As String) As Boolean
            lineObj = Nothing
            errorMessage = ""
            Log("[DIMCORE][REHYDRATE][TRY] view=" & vc.Name & " lineIdx=" & line.LineIndex.ToString(CultureInfo.InvariantCulture))
            Try
                Dim drawingView As Object = ResolveDrawingViewObject(vc)
                If drawingView Is Nothing Then
                    errorMessage = "drawing_view_missing"
                    Return False
                End If

                Dim coll As Object = CallByName(drawingView, "DVLines2d", CallType.Get)
                If coll Is Nothing Then
                    errorMessage = "dvlines2d_missing"
                    Return False
                End If

                Try
                    lineObj = CallByName(coll, "Item", CallType.Method, line.LineIndex)
                    If lineObj IsNot Nothing AndAlso IsLineGeometryMatch(lineObj, line) Then
                        Return True
                    End If
                Catch ex As Exception
                    errorMessage = OneLine(ex.Message)
                End Try

                Dim count As Integer = 0
                Try
                    count = CInt(CallByName(coll, "Count", CallType.Get))
                Catch ex As Exception
                    errorMessage = OneLine(ex.Message)
                    Return False
                End Try

                For i As Integer = 1 To count
                    Dim probe As Object = Nothing
                    Try
                        probe = CallByName(coll, "Item", CallType.Method, i)
                    Catch
                        Continue For
                    End Try
                    If probe IsNot Nothing AndAlso IsLineGeometryMatch(probe, line) Then
                        lineObj = probe
                        Return True
                    End If
                Next

                errorMessage = If(String.IsNullOrWhiteSpace(errorMessage), "line_not_found_in_view", errorMessage)
                Return False
            Catch ex As Exception
                errorMessage = OneLine(ex.Message)
                Return False
            End Try
        End Function

        Private Function ResolveDrawingViewObject(vc As DimCoreViewCandidate) As Object
            Try
                Dim directView = vc.View.ViewObject
                If directView IsNot Nothing Then Return directView
            Catch
            End Try

            Try
                Dim sheet As Object = vc.View.SheetObject
                If sheet Is Nothing Then Return Nothing
                Dim coll As Object = CallByName(sheet, "DrawingViews", CallType.Get)
                If coll Is Nothing Then Return Nothing
                Dim count As Integer = CInt(CallByName(coll, "Count", CallType.Get))
                For i As Integer = 1 To count
                    Dim viewObj As Object = CallByName(coll, "Item", CallType.Method, i)
                    Dim name As String = ""
                    Try
                        name = Convert.ToString(CallByName(viewObj, "Name", CallType.Get), CultureInfo.InvariantCulture)
                    Catch
                    End Try
                    If String.Equals(name, vc.Name, StringComparison.OrdinalIgnoreCase) Then Return viewObj
                Next
            Catch
            End Try

            Return Nothing
        End Function

        Private Function IsLineGeometryMatch(lineObj As Object, expected As DimensioningLab.DVGeom2LineInfo) As Boolean
            If lineObj Is Nothing OrElse expected Is Nothing Then Return False
            Try
                Dim sx As Double = 0.0R, sy As Double = 0.0R, ex As Double = 0.0R, ey As Double = 0.0R
                CallByName(lineObj, "GetStartPoint", CallType.Method, sx, sy)
                CallByName(lineObj, "GetEndPoint", CallType.Method, ex, ey)
                Dim directMatch = NearlyEqual(sx, expected.RawStartX) AndAlso
                                  NearlyEqual(sy, expected.RawStartY) AndAlso
                                  NearlyEqual(ex, expected.RawEndX) AndAlso
                                  NearlyEqual(ey, expected.RawEndY)
                Dim reverseMatch = NearlyEqual(sx, expected.RawEndX) AndAlso
                                   NearlyEqual(sy, expected.RawEndY) AndAlso
                                   NearlyEqual(ex, expected.RawStartX) AndAlso
                                   NearlyEqual(ey, expected.RawStartY)
                Return directMatch OrElse reverseMatch
            Catch
                Return False
            End Try
        End Function

        Private Shared Function NearlyEqual(a As Double, b As Double) As Boolean
            Return Math.Abs(a - b) <= GeometryMatchTolerance
        End Function

        Private Function TryCreateFallbackAdboTotalForView(draftDoc As DraftDocument,
                                                           dims As Dimensions,
                                                           vc As DimCoreViewCandidate,
                                                           axis As String,
                                                           featureKind As String,
                                                           dimWindow As DimCoreWindow,
                                                           sheetArea As BoundingBox2D,
                                                           blockedZones As List(Of BoundingBox2D),
                                                           result As DimCoreResult) As Boolean
            Log("[DIMCORE][FALLBACK][ADBO][ENTER] view=" & vc.Name & " feature=" & featureKind)

            Dim object1 As Object = Nothing
            Dim object2 As Object = Nothing
            Dim p1x As Double = 0R, p1y As Double = 0R, p2x As Double = 0R, p2y As Double = 0R
            Dim expectedSheet As Double = 0R
            Dim expectedRaw As Double = 0R
            Dim candidateA As DimensioningLab.DVGeom2LineInfo = Nothing
            Dim candidateB As DimensioningLab.DVGeom2LineInfo = Nothing

            If axis = "H" Then
                Dim verticals = vc.Lines.
                    Where(Function(l) String.Equals(l.Orientation, "vertical", StringComparison.OrdinalIgnoreCase) AndAlso l.Usable).
                    OrderBy(Function(l) Math.Min(l.SheetStartX, l.SheetEndX)).
                    ToList()
                If verticals.Count < 2 Then
                    result.AdboFallbackRejected += 1
                    Log("[DIMCORE][FALLBACK][ADBO][REJECT] view=" & vc.Name & " feature=" & featureKind & " reason=not_enough_verticals")
                    Return False
                End If
                candidateA = verticals.First()
                candidateB = verticals.Last()
                object1 = ResolveFallbackDimensionObject(draftDoc, vc, candidateA, featureKind & "_A")
                object2 = ResolveFallbackDimensionObject(draftDoc, vc, candidateB, featureKind & "_B")
                p1x = (candidateA.SheetStartX + candidateA.SheetEndX) / 2.0R
                p1y = (candidateA.SheetStartY + candidateA.SheetEndY) / 2.0R
                p2x = (candidateB.SheetStartX + candidateB.SheetEndX) / 2.0R
                p2y = (candidateB.SheetStartY + candidateB.SheetEndY) / 2.0R
                expectedSheet = Math.Abs(p2x - p1x)
                expectedRaw = Math.Abs(((candidateB.RawStartX + candidateB.RawEndX) / 2.0R) - ((candidateA.RawStartX + candidateA.RawEndX) / 2.0R))
                Log("[DIMCORE][FALLBACK][ADBO][CAND][H_TOTAL] view=" & vc.Name &
                    " leftIdx=" & candidateA.LineIndex.ToString(CultureInfo.InvariantCulture) &
                    " rightIdx=" & candidateB.LineIndex.ToString(CultureInfo.InvariantCulture))
            Else
                Dim horizontals = vc.Lines.
                    Where(Function(l) String.Equals(l.Orientation, "horizontal", StringComparison.OrdinalIgnoreCase) AndAlso l.Usable).
                    OrderBy(Function(l) Math.Min(l.SheetStartY, l.SheetEndY)).
                    ToList()
                If horizontals.Count < 2 Then
                    result.AdboFallbackRejected += 1
                    Log("[DIMCORE][FALLBACK][ADBO][REJECT] view=" & vc.Name & " feature=" & featureKind & " reason=not_enough_horizontals")
                    Return False
                End If
                candidateA = horizontals.First()
                candidateB = horizontals.Last()
                object1 = ResolveFallbackDimensionObject(draftDoc, vc, candidateA, featureKind & "_A")
                object2 = ResolveFallbackDimensionObject(draftDoc, vc, candidateB, featureKind & "_B")
                p1x = (candidateA.SheetStartX + candidateA.SheetEndX) / 2.0R
                p1y = (candidateA.SheetStartY + candidateA.SheetEndY) / 2.0R
                p2x = (candidateB.SheetStartX + candidateB.SheetEndX) / 2.0R
                p2y = (candidateB.SheetStartY + candidateB.SheetEndY) / 2.0R
                expectedSheet = Math.Abs(p2y - p1y)
                expectedRaw = Math.Abs(((candidateB.RawStartY + candidateB.RawEndY) / 2.0R) - ((candidateA.RawStartY + candidateA.RawEndY) / 2.0R))
                Log("[DIMCORE][FALLBACK][ADBO][CAND][V_TOTAL] view=" & vc.Name &
                    " bottomIdx=" & candidateA.LineIndex.ToString(CultureInfo.InvariantCulture) &
                    " topIdx=" & candidateB.LineIndex.ToString(CultureInfo.InvariantCulture))
            End If

            If object1 Is Nothing OrElse object2 Is Nothing Then
                result.AdboFallbackRejected += 1
                Log("[DIMCORE][FALLBACK][ADBO][REJECT] view=" & vc.Name & " feature=" & featureKind & " reason=line_object_missing")
                Return False
            End If

            Dim placements = BuildLanePlacements(vc,
                New DimCoreLineCandidate With {.Line = If(axis = "H", candidateA, candidateA)},
                axis, 0, sheetArea)

            For Each placement In placements
                Log("[DIMCORE][LANE][TRY] view=" & vc.Name &
                    " feature=" & featureKind &
                    " side=" & placement.Side &
                    " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture) &
                    " x=" & Fmt(placement.X) &
                    " y=" & Fmt(placement.Y))

                Dim outcome As String = ""
                If TryCreateAndValidateFallbackAdboDimension(dims, vc, axis, featureKind, object1, object2, p1x, p1y, p2x, p2y, placement, dimWindow, blockedZones, expectedSheet, expectedRaw, result, outcome) Then
                    Log("[DIMCORE][LANE][OK] view=" & vc.Name &
                        " feature=" & featureKind &
                        " side=" & placement.Side &
                        " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture))
                    Return True
                End If

                If String.Equals(outcome, "creation_failed", StringComparison.OrdinalIgnoreCase) Then
                    Log("[DIMCORE][FALLBACK][ADBO][ABORT] view=" & vc.Name &
                        " feature=" & featureKind &
                        " reason=create_failed_before_lane_validation")
                    Return False
                End If

                Log("[DIMCORE][LANE][FAIL] view=" & vc.Name &
                    " feature=" & featureKind &
                    " side=" & placement.Side &
                    " lane=" & placement.LaneIndex.ToString(CultureInfo.InvariantCulture))
            Next

            result.NoSafeLane += 1
            result.AdboFallbackRejected += 1
            Log("[DIMCORE][FALLBACK][ADBO][REJECT] view=" & vc.Name & " feature=" & featureKind & " reason=no_safe_lane")
            Return False
        End Function

        Private Function TryCreateAndValidateFallbackAdboDimension(dims As Dimensions,
                                                                   vc As DimCoreViewCandidate,
                                                                   axis As String,
                                                                   featureKind As String,
                                                                   object1 As Object,
                                                                   object2 As Object,
                                                                   p1x As Double,
                                                                   p1y As Double,
                                                                   p2x As Double,
                                                                   p2y As Double,
                                                                   placement As DimCorePlacementResult,
                                                                   dimWindow As DimCoreWindow,
                                                                   blockedZones As List(Of BoundingBox2D),
                                                                   expectedSheet As Double,
                                                                   expectedRaw As Double,
                                                                   result As DimCoreResult,
                                                                   ByRef outcome As String) As Boolean
            outcome = ""
            result.DimsTried += 1
            result.AdboFallbackTried += 1
            Log("[DIMCORE][FALLBACK][ADBO][TRY] view=" & vc.Name & " feature=" & featureKind)
            Log("[DIMCORE][FALLBACK][ADBO][ARGS] view=" & vc.Name &
                " feature=" & featureKind &
                " kp1=False kp2=False p1=(" & Fmt(p1x) & "," & Fmt(p1y) & ")" &
                " p2=(" & Fmt(p2x) & "," & Fmt(p2y) & ")")

            Dim dimObj As Object = Nothing
            Dim methodUsed As String = ""
            Try
                Dim adboLogger As New AppLogger(AddressOf Log)
                If Not DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(dims, object1, object2, p1x, p1y, p2x, p2y, adboLogger, vc.Name & "_" & featureKind, False, dimObj, methodUsed) OrElse dimObj Is Nothing Then
                    result.DimsFail += 1
                    result.CreationFailed += 1
                    result.AdboFallbackRejected += 1
                    Log("[DIMCORE][FALLBACK][ADBO][FAIL] view=" & vc.Name & " feature=" & featureKind & " hresult=unknown")
                    outcome = "creation_failed"
                    Return False
                End If

                TryCenterDimensionText(CType(dimObj, Dimension), axis)
                Dim placementOk = MoveDimensionExterior(Nothing, CType(dimObj, Dimension), placement, vc, axis)

                Dim statusValue As Integer = 0
                Dim statusName As String = ReadDimensionStatusName(dimObj, statusValue)
                Dim displayDataOk As Boolean = False
                Dim lineCount As Integer = 0, arcCount As Integer = 0, textCount As Integer = 0
                If DimensionPlacementService.TryReadDisplayDataCounts(dimObj, lineCount, arcCount, textCount) Then
                    displayDataOk = lineCount > 0 OrElse arcCount > 0 OrElse textCount > 0
                End If

                Dim valueRaw As Double = ReadDimensionValue(CType(dimObj, Dimension))
                Dim scaleFactor As Double = ComputeScaleFactor(vc, axis, expectedSheet, expectedRaw)
                Dim expectedFromSheet As Double = If(scaleFactor > Tol, expectedSheet / scaleFactor, Double.NaN)
                Dim deltaRaw As Double = If(Double.IsNaN(valueRaw), Double.NaN, Math.Abs(valueRaw - expectedRaw))
                Dim deltaSheet As Double = If(Double.IsNaN(valueRaw) OrElse Double.IsNaN(expectedFromSheet), Double.NaN, Math.Abs(valueRaw - expectedFromSheet))
                Dim useRaw As Boolean = Not Double.IsNaN(deltaRaw) AndAlso (Double.IsNaN(deltaSheet) OrElse deltaRaw <= deltaSheet)
                Dim chosenDelta As Double = If(useRaw, deltaRaw, deltaSheet)
                Dim valueOk As Boolean = Not Double.IsNaN(chosenDelta) AndAlso chosenDelta <= ValueTolerance
                Dim validationBasis As String = If(useRaw, "RawModel", "Sheet")

                Dim rx1 As Double = 0.0R, ry1 As Double = 0.0R, rx2 As Double = 0.0R, ry2 As Double = 0.0R
                Dim rangeOk As Boolean = TryReadDimensionRange(CType(dimObj, Dimension), rx1, ry1, rx2, ry2)
                Dim windowOk As Boolean = rangeOk AndAlso IsRangeInsideWindow(rx1, ry1, rx2, ry2, dimWindow) AndAlso Not IntersectsAny(rx1, ry1, rx2, ry2, blockedZones)

                Log("[DIMCORE][FALLBACK][ADBO][VALIDATE] view=" & vc.Name &
                    " feature=" & featureKind &
                    " status=" & statusValue.ToString(CultureInfo.InvariantCulture) &
                    " statusName=" & statusName &
                    " displayDataOK=" & displayDataOk.ToString() &
                    " expectedRaw=" & Fmt(expectedRaw) &
                    " expectedSheet=" & Fmt(expectedSheet) &
                    " scaleFactor=" & Fmt(scaleFactor) &
                    " valueRaw=" & Fmt(valueRaw) &
                    " deltaRaw=" & Fmt(deltaRaw) &
                    " deltaSheet=" & Fmt(deltaSheet) &
                    " validationBasis=" & validationBasis &
                    " windowOk=" & windowOk.ToString())

                If statusValue = 4 AndAlso displayDataOk AndAlso valueOk AndAlso placementOk AndAlso windowOk Then
                    result.DimsOk += 1
                    result.DimsKept += 1
                    result.ValuesOk += 1
                    result.PlacementsOk += 1
                    result.AdboFallbackKept += 1
                    Log("[DIMCORE][FALLBACK][ADBO][OK] view=" & vc.Name & " feature=" & featureKind & " method=" & methodUsed)
                    Log("[DIMCORE][KEEP] view=" & vc.Name & " feature=" & featureKind & " reason=fallback_adbo_value_and_placement_ok")
                    outcome = "kept"
                    Return True
                End If

                If Not placementOk OrElse Not windowOk Then
                    result.PlacementFailed += 1
                    result.PlacementsFail += 1
                End If
                result.DimsFail += 1
                result.AdboFallbackRejected += 1
                result.DimsRejected += 1
                Log("[DIMCORE][FALLBACK][ADBO][REJECT] view=" & vc.Name & " feature=" & featureKind &
                    " reason=" & If(Not valueOk, "wrong_value", "window_or_status"))
                DeleteDimension(CType(dimObj, Dimension))
                outcome = If(Not placementOk OrElse Not windowOk, "placement_failed", "validation_failed")
                Return False
            Catch ex As Exception
                result.DimsFail += 1
                result.CreationFailed += 1
                result.AdboFallbackRejected += 1
                Log("[DIMCORE][FALLBACK][ADBO][FAIL] view=" & vc.Name & " feature=" & featureKind & " hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) & " message=" & OneLine(ex.Message))
                Try
                    If dimObj IsNot Nothing Then DeleteDimension(CType(dimObj, Dimension))
                Catch
                End Try
                outcome = "creation_failed"
                Return False
            End Try
        End Function

        Private Function ResolveFallbackLineObject(vc As DimCoreViewCandidate, line As DimensioningLab.DVGeom2LineInfo) As Object
            Dim lineObj As Object = Nothing
            Dim err As String = ""
            If TryRehydrateLineObject(vc, line, lineObj, err) Then Return lineObj
            Return line.SourceLineObject
        End Function

        Private Function ResolveFallbackDimensionObject(draftDoc As DraftDocument,
                                                        vc As DimCoreViewCandidate,
                                                        line As DimensioningLab.DVGeom2LineInfo,
                                                        roleLabel As String) As Object
            Dim lineObj As Object = ResolveFallbackLineObject(vc, line)
            Dim boundObj As Object = Nothing
            Dim bindSource As String = ""
            Dim bindError As String = ""

            If TryBindModelObjectFromDvLine(draftDoc, vc, lineObj, boundObj, bindSource, bindError) Then
                Log("[DIMCORE][REFKEY][OK] view=" & vc.Name &
                    " lineIdx=" & line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                    " role=" & roleLabel &
                    " source=" & bindSource)
                Return boundObj
            End If

            Log("[DIMCORE][REFKEY][FALLBACK] view=" & vc.Name &
                " lineIdx=" & line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " role=" & roleLabel &
                " reason=" & If(String.IsNullOrWhiteSpace(bindError), "bind_failed", bindError))
            Return lineObj
        End Function

        Private Function TryBindModelObjectFromDvLine(draftDoc As DraftDocument,
                                                      vc As DimCoreViewCandidate,
                                                      dvLineObj As Object,
                                                      ByRef boundObj As Object,
                                                      ByRef bindSource As String,
                                                      ByRef errorMessage As String) As Boolean
            boundObj = Nothing
            bindSource = ""
            errorMessage = ""
            If draftDoc Is Nothing OrElse vc Is Nothing OrElse dvLineObj Is Nothing Then
                errorMessage = "null_input"
                Return False
            End If

            Try
                Dim fullName As String = ""
                Dim referenceKey() As Byte = Nothing
                Dim keySize As Long = 0
                CallByName(dvLineObj, "GetReferenceKey", CallType.Method, fullName, referenceKey, keySize)
                Dim normalizedKey = NormalizeReferenceKey(referenceKey, keySize)
                If normalizedKey Is Nothing OrElse normalizedKey.Length = 0 Then
                    errorMessage = "empty_reference_key"
                    Return False
                End If

                Dim modelDoc As Object = Nothing
                Dim modelDocSource As String = ""
                If Not TryResolveModelDocumentForView(draftDoc, vc, fullName, modelDoc, modelDocSource, errorMessage) Then
                    Return False
                End If

                CallByName(modelDoc, "BindKeyToObject", CallType.Method, normalizedKey, boundObj)
                If boundObj Is Nothing Then
                    errorMessage = "BindKeyToObject_returned_nothing"
                    Return False
                End If

                bindSource = modelDocSource
                Return True
            Catch ex As Exception
                errorMessage = OneLine(ex.Message)
                Return False
            End Try
        End Function

        Private Function TryResolveModelDocumentForView(draftDoc As DraftDocument,
                                                        vc As DimCoreViewCandidate,
                                                        preferredModelPath As String,
                                                        ByRef modelDoc As Object,
                                                        ByRef sourceLabel As String,
                                                        ByRef errorMessage As String) As Boolean
            modelDoc = Nothing
            sourceLabel = ""
            errorMessage = ""

            Dim viewObj As Object = ResolveDrawingViewObject(vc)
            If viewObj IsNot Nothing Then
                Try
                    Dim modelLink = CallByName(viewObj, "ModelLink", CallType.Get)
                    If modelLink IsNot Nothing Then
                        Try
                            modelDoc = CallByName(modelLink, "ModelDocument", CallType.Get)
                            If modelDoc IsNot Nothing Then
                                sourceLabel = "DrawingView.ModelLink.ModelDocument"
                                Return True
                            End If
                        Catch ex As Exception
                            errorMessage = OneLine(ex.Message)
                        End Try

                        Dim linkPath As String = SafeString(TryGetPropertyValue(modelLink, "FileName"))
                        If String.IsNullOrWhiteSpace(linkPath) Then
                            linkPath = SafeString(TryGetPropertyValue(modelLink, "FullName"))
                        End If
                        If TryGetOrOpenModelDocument(draftDoc, linkPath, modelDoc, errorMessage) Then
                            sourceLabel = "DrawingView.ModelLink.FileName"
                            Return True
                        End If
                    End If
                Catch ex As Exception
                    errorMessage = OneLine(ex.Message)
                End Try
            End If

            If TryGetOrOpenModelDocument(draftDoc, preferredModelPath, modelDoc, errorMessage) Then
                sourceLabel = "ReferenceKey.FullName"
                Return True
            End If

            errorMessage = If(String.IsNullOrWhiteSpace(errorMessage), "model_document_unavailable", errorMessage)
            Return False
        End Function

        Private Function TryGetOrOpenModelDocument(draftDoc As DraftDocument,
                                                   modelPath As String,
                                                   ByRef modelDoc As Object,
                                                   ByRef errorMessage As String) As Boolean
            modelDoc = Nothing
            errorMessage = ""
            If draftDoc Is Nothing OrElse String.IsNullOrWhiteSpace(modelPath) Then
                errorMessage = "model_path_empty"
                Return False
            End If

            Try
                Dim app = CallByName(draftDoc, "Application", CallType.Get)
                If app Is Nothing Then
                    errorMessage = "draft_application_missing"
                    Return False
                End If

                Dim documents = CallByName(app, "Documents", CallType.Get)
                If documents Is Nothing Then
                    errorMessage = "documents_collection_missing"
                    Return False
                End If

                Try
                    Dim docCount As Integer = Convert.ToInt32(CallByName(documents, "Count", CallType.Get), CultureInfo.InvariantCulture)
                    For i As Integer = 1 To docCount
                        Dim candidateDoc = CallByName(documents, "Item", CallType.Method, i)
                        Dim candidatePath As String = SafeString(TryGetPropertyValue(candidateDoc, "FullName"))
                        If String.Equals(candidatePath, modelPath, StringComparison.OrdinalIgnoreCase) Then
                            modelDoc = candidateDoc
                            Return True
                        End If
                    Next
                Catch
                End Try

                modelDoc = CallByName(documents, "Open", CallType.Method, modelPath)
                If modelDoc Is Nothing Then
                    errorMessage = "documents_open_returned_nothing"
                    Return False
                End If

                Return True
            Catch ex As Exception
                errorMessage = OneLine(ex.Message)
                Return False
            End Try
        End Function

        Private Function NormalizeReferenceKey(referenceKey() As Byte, keySize As Long) As Byte()
            If referenceKey Is Nothing OrElse referenceKey.Length = 0 OrElse keySize <= 0 Then Return Nothing
            Dim actualSize As Integer = CInt(Math.Min(referenceKey.Length, keySize))
            If actualSize <= 0 Then Return Nothing
            If actualSize = referenceKey.Length Then Return referenceKey
            Dim output(actualSize - 1) As Byte
            Array.Copy(referenceKey, output, actualSize)
            Return output
        End Function

        Private Function TryGetPropertyValue(instance As Object, propertyName As String) As Object
            If instance Is Nothing Then Return Nothing
            Try
                Return CallByName(instance, propertyName, CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Function SafeString(value As Object) As String
            If value Is Nothing Then Return ""
            Try
                Return Convert.ToString(value, CultureInfo.InvariantCulture)
            Catch
                Return ""
            End Try
        End Function

        Private Function ComputeScaleFactor(vc As DimCoreViewCandidate, axis As String, expectedSheet As Double, expectedRaw As Double) As Double
            If expectedRaw > Tol AndAlso expectedSheet > Tol Then
                Return expectedSheet / expectedRaw
            End If
            If vc Is Nothing OrElse vc.View Is Nothing Then Return 1.0R
            Dim text As String = If(vc.View.ScaleFactor, "")
            If String.IsNullOrWhiteSpace(text) Then Return 1.0R
            Dim parts = text.Split(":"c)
            If parts.Length = 2 Then
                Dim a As Double
                Dim b As Double
                If Double.TryParse(parts(0), NumberStyles.Any, CultureInfo.InvariantCulture, a) AndAlso
                   Double.TryParse(parts(1), NumberStyles.Any, CultureInfo.InvariantCulture, b) AndAlso b > Tol Then
                    Return a / b
                End If
            End If
            Dim singleValue As Double
            If Double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, singleValue) AndAlso singleValue > Tol Then
                Return singleValue
            End If
            Return 1.0R
        End Function

        Private Sub DeleteDimension(dimObj As Dimension)
            Try
                Log("[DIMCORE][CLEANUP][DIM_DELETE]")
                dimObj.Delete()
            Catch ex As Exception
                Log("[DIMCORE][CLEANUP][FAIL] message=" & OneLine(ex.Message))
            End Try
        End Sub

        Private Function ResolveLengthReference(source As Object) As Object
            If source Is Nothing Then Return Nothing

            Try
                Dim referenceCandidate As Object = CallByName(source, "Reference", CallType.Get)
                If referenceCandidate IsNot Nothing Then
                    Return referenceCandidate
                End If
            Catch ex As Exception
                Log("[DIMCORE][REF][WARN] method=Reference message=" & OneLine(ex.Message))
            End Try

            Return source
        End Function

        Private Sub CreateDimension(draftDoc As DraftDocument, dims As Dimensions, line As DimCoreLineCandidate, placement As DimCorePlacementResult, vc As DimCoreViewCandidate, axis As String, result As DimCoreResult)
            result.DimsTried += 1
            Log("[DIMCORE][DIM][" & axis & "][TRY] method=AddLength view=" & line.Line.ViewName & " lineIdx=" & line.Line.LineIndex.ToString(CultureInfo.InvariantCulture) &
                " placeX=" & Fmt(placement.X) & " placeY=" & Fmt(placement.Y))
            Try
                Dim source As Object = line.Line.SourceLineObject
                If source Is Nothing Then Throw New InvalidOperationException("DVGEOM2 line has no SourceLineObject")
                Dim refObj As Object = source
                Try
                    refObj = CallByName(source, "Reference", CallType.Get)
                Catch
                End Try

                Dim dimObj As Dimension = dims.AddLength(refObj)
                If dimObj Is Nothing Then Throw New InvalidOperationException("AddLength returned Nothing")

                TryCenterDimensionText(dimObj, axis)
                Dim placementOk = MoveDimensionExterior(draftDoc, dimObj, placement, vc, axis)

                Dim value As Double = ReadDimensionValue(dimObj)
                Dim status As String = ReadDimensionStatus(dimObj)
                Dim diff As Double = If(Double.IsNaN(value), Double.NaN, Math.Abs(value - line.Line.RawLength))
                Dim valueOk As Boolean = Not Double.IsNaN(diff) AndAlso diff <= ValueTolerance
                If valueOk Then result.ValuesOk += 1
                If placementOk Then
                    result.PlacementsOk += 1
                Else
                    result.PlacementsFail += 1
                End If
                result.DimsOk += 1
                If valueOk AndAlso placementOk Then
                    result.DimsKept += 1
                    Log("[DIMCORE][KEEP] orientation=" & axis & " reason=value_and_placement_ok")
                End If
                Log("[DIMCORE][DIM][" & axis & "][OK] method=AddLength value=" & Fmt(value) & " status=" & status)
                Log("[DIMCORE][VERIFY][" & axis & "] value=" & Fmt(value) & " expectedRaw=" & Fmt(line.Line.RawLength) & " diff=" & Fmt(diff) & " ok=" & valueOk.ToString())
            Catch ex As Exception
                result.DimsFail += 1
                Log("[DIMCORE][DIM][" & axis & "][FAIL] method=AddLength message=" & OneLine(ex.Message))
            End Try
        End Sub

        Private Function MoveDimensionExterior(draftDoc As DraftDocument, dimObj As Dimension, placement As DimCorePlacementResult, vc As DimCoreViewCandidate, axis As String) As Boolean
            Dim tracks As Double() = {placement.PreferredTrackDistance, placement.AlternateTrackDistance}
            For i As Integer = 0 To tracks.Length - 1
                Dim td = tracks(i)
                Log("[DIMCORE][MOVE][" & axis & "][TRY] method=TrackDistance trackDistance=" & Fmt(td) & " x=" & Fmt(placement.X) & " y=" & Fmt(placement.Y))
                Try
                    dimObj.TrackDistance = td
                    Dim outside As Boolean = VerifyActualDimensionOutsideBBox(dimObj, placement, vc, axis)
                    Log("[DIMCORE][MOVE][" & axis & "][OK] method=TrackDistance x=" & Fmt(placement.X) & " y=" & Fmt(placement.Y))
                    If outside Then Return True
                Catch ex As Exception
                    Log("[DIMCORE][MOVE][" & axis & "][FAIL] method=TrackDistance message=" & OneLine(ex.Message))
                End Try
            Next
            Return False
        End Function

        Private Sub TryCenterDimensionText(dimObj As Dimension, axis As String)
            If dimObj Is Nothing Then Return
            Try : CallByName(dimObj, "CoordinateTextPosition", CallType.Let, 1) : Catch : End Try
            Try : CallByName(dimObj, "TextPosition", CallType.Let, 1) : Catch : End Try
            Try : dimObj.SetTextOffsets(0.0R, 0.0R) : Catch : End Try
            Log("[DIMCORE][TEXT][" & axis & "][CENTER] method=TextPosition/SetTextOffsets")
        End Sub

        Private Function VerifyActualDimensionOutsideBBox(dimObj As Dimension, placement As DimCorePlacementResult, vc As DimCoreViewCandidate, axis As String) As Boolean
            Dim desiredOutside As Boolean = IsPlacementOutsideBBox(axis, placement.Side, placement.X, placement.Y, vc.View)
            Dim rx1 As Double = 0.0R, ry1 As Double = 0.0R, rx2 As Double = 0.0R, ry2 As Double = 0.0R
            If TryReadDimensionRange(dimObj, rx1, ry1, rx2, ry2) Then
                Dim centerX = (Math.Min(rx1, rx2) + Math.Max(rx1, rx2)) / 2.0R
                Dim centerY = (Math.Min(ry1, ry2) + Math.Max(ry1, ry2)) / 2.0R
                Dim rangeOutside = IsPlacementOutsideBBox(axis, placement.Side, centerX, centerY, vc.View)
                Return desiredOutside AndAlso rangeOutside
            End If
            Return desiredOutside
        End Function

        Private Shared Function TryReadDimensionRange(d As Dimension, ByRef x1 As Double, ByRef y1 As Double, ByRef x2 As Double, ByRef y2 As Double) As Boolean
            x1 = 0R : y1 = 0R : x2 = 0R : y2 = 0R
            Try
                d.Range(x1, y1, x2, y2)
                Return True
            Catch
                Return False
            End Try
        End Function

        Private Sub LogExistingDimensions(sheet As Sheet)
            Dim n As Integer = 0
            Try
                If sheet IsNot Nothing AndAlso sheet.Dimensions IsNot Nothing Then n = CInt(sheet.Dimensions.Count)
            Catch
                n = -1
            End Try
            Log("[DIMCORE][EXISTING_DIMS] count=" & n.ToString(CultureInfo.InvariantCulture))
            Log("[DIMCORE][CLEANUP][SKIP] reason=no_safe_dim_identification")
        End Sub

        Private Sub LogUsableArea(sheetArea As BoundingBox2D)
            If sheetArea Is Nothing Then
                Log("[DIMCORE][USABLE_AREA] minX=0 minY=0 maxX=0 maxY=0 source=none")
                Return
            End If
            Log("[DIMCORE][USABLE_AREA] minX=" & Fmt(sheetArea.MinX) &
                " minY=" & Fmt(sheetArea.MinY) &
                " maxX=" & Fmt(sheetArea.MaxX) &
                " maxY=" & Fmt(sheetArea.MaxY) &
                " source=currentSheet")
        End Sub

        Private Shared Function IsInsideUsable(x As Double, y As Double, sheetArea As BoundingBox2D) As Boolean
            If sheetArea Is Nothing Then Return x >= 0.0R AndAlso y >= 0.0R
            Return x >= sheetArea.MinX AndAlso x <= sheetArea.MaxX AndAlso y >= sheetArea.MinY AndAlso y <= sheetArea.MaxY
        End Function

        Private Shared Function IsPlacementOutsideBBox(axis As String, side As String, x As Double, y As Double, v As DimensioningLab.DVGeom2ViewInfo) As Boolean
            If v Is Nothing OrElse Not v.SheetMinX.HasValue OrElse Not v.SheetMaxX.HasValue OrElse Not v.SheetMinY.HasValue OrElse Not v.SheetMaxY.HasValue Then Return False
            If String.Equals(axis, "H", StringComparison.OrdinalIgnoreCase) Then
                If String.Equals(side, "top", StringComparison.OrdinalIgnoreCase) Then Return y > v.SheetMaxY.Value + Tol
                If String.Equals(side, "bottom", StringComparison.OrdinalIgnoreCase) Then Return y < v.SheetMinY.Value - Tol
            Else
                If String.Equals(side, "left", StringComparison.OrdinalIgnoreCase) Then Return x < v.SheetMinX.Value - Tol
                If String.Equals(side, "right", StringComparison.OrdinalIgnoreCase) Then Return x > v.SheetMaxX.Value + Tol
            End If
            Return False
        End Function

        Private Shared Function IsRangeInsideWindow(x1 As Double, y1 As Double, x2 As Double, y2 As Double, window As DimCoreWindow) As Boolean
            Dim minX = Math.Min(x1, x2)
            Dim minY = Math.Min(y1, y2)
            Dim maxX = Math.Max(x1, x2)
            Dim maxY = Math.Max(y1, y2)
            Return minX >= window.MinX - Tol AndAlso maxX <= window.MaxX + Tol AndAlso
                   minY >= window.MinY - Tol AndAlso maxY <= window.MaxY + Tol
        End Function

        Private Shared Function IntersectsAny(x1 As Double, y1 As Double, x2 As Double, y2 As Double, zones As IEnumerable(Of BoundingBox2D)) As Boolean
            Dim minX = Math.Min(x1, x2)
            Dim minY = Math.Min(y1, y2)
            Dim maxX = Math.Max(x1, x2)
            Dim maxY = Math.Max(y1, y2)
            For Each zone In zones
                If zone Is Nothing Then Continue For
                If maxX < zone.MinX OrElse minX > zone.MaxX OrElse maxY < zone.MinY OrElse minY > zone.MaxY Then
                    Continue For
                End If
                Return True
            Next
            Return False
        End Function

        Private Sub Finish(result As DimCoreResult)
            Log("[DIMCORE][SUMMARY][DOC] viewsEvaluated=" & result.ViewsEvaluated.ToString(CultureInfo.InvariantCulture) &
                " viewsAccepted=" & result.ViewsAccepted.ToString(CultureInfo.InvariantCulture) &
                " viewsSkippedIso=" & result.ViewsSkippedIso.ToString(CultureInfo.InvariantCulture) &
                " dimsTried=" & result.DimsTried.ToString(CultureInfo.InvariantCulture) &
                " dimsOk=" & result.DimsOk.ToString(CultureInfo.InvariantCulture) &
                " dimsKept=" & result.DimsKept.ToString(CultureInfo.InvariantCulture) &
                " dimsRejected=" & result.DimsRejected.ToString(CultureInfo.InvariantCulture) &
                " dimsFail=" & result.DimsFail.ToString(CultureInfo.InvariantCulture) &
                " valuesOk=" & result.ValuesOk.ToString(CultureInfo.InvariantCulture) &
                " placementsOk=" & result.PlacementsOk.ToString(CultureInfo.InvariantCulture) &
                " placementsFail=" & result.PlacementsFail.ToString(CultureInfo.InvariantCulture) &
                " refInvalid=" & result.RefInvalid.ToString(CultureInfo.InvariantCulture) &
                " creationFailed=" & result.CreationFailed.ToString(CultureInfo.InvariantCulture) &
                " placementFailed=" & result.PlacementFailed.ToString(CultureInfo.InvariantCulture) &
                " noSafeLane=" & result.NoSafeLane.ToString(CultureInfo.InvariantCulture) &
                " addLengthKept=" & result.AddLengthKept.ToString(CultureInfo.InvariantCulture) &
                " adboFallbackTried=" & result.AdboFallbackTried.ToString(CultureInfo.InvariantCulture) &
                " adboFallbackKept=" & result.AdboFallbackKept.ToString(CultureInfo.InvariantCulture) &
                " adboFallbackRejected=" & result.AdboFallbackRejected.ToString(CultureInfo.InvariantCulture) &
                " viewsSkippedNoReference=" & result.ViewsSkippedNoReference.ToString(CultureInfo.InvariantCulture) &
                " viewsSkippedFallbackFailed=" & result.ViewsSkippedFallbackFailed.ToString(CultureInfo.InvariantCulture))
            Log("[DIMCORE][RESULT] " & If(result.Success, "OK", "FAIL") & " reason=" & result.Reason)
            Log("[DIMCORE][END]")
        End Sub

        Private Shared Function ReadDimensionValue(d As Dimension) As Double
            Try : Return CDbl(d.Value) : Catch : Return Double.NaN : End Try
        End Function

        Private Shared Function ReadDimensionStatus(d As Dimension) As String
            Try : Return Convert.ToString(d.StatusOfDimension, CultureInfo.InvariantCulture) : Catch : Return "" : End Try
        End Function

        Private Shared Function ReadDimensionStatusName(dimensionObj As Object, ByRef statusValue As Integer) As String
            Try
                statusValue = Convert.ToInt32(CallByName(dimensionObj, "StatusOfDimension", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                statusValue = Integer.MinValue
                Return ""
            End Try

            Select Case statusValue
                Case 1 : Return "seDimStatusDetached"
                Case 2 : Return "seDimStatusError"
                Case 3 : Return "seDimStatusDriving"
                Case 4 : Return "seDimStatusDriven"
                Case 5 : Return "seOneEndDetached"
                Case 6 : Return "seNonDrivablePMI"
                Case Else : Return "Unknown"
            End Select
        End Function

        Private Sub Log(message As String)
            Try
                If _log IsNot Nothing Then _log(message)
            Catch
            End Try
        End Sub

        Private Shared Function Fmt(v As Double) As String
            If Double.IsNaN(v) OrElse Double.IsInfinity(v) Then Return "NaN"
            Return v.ToString("0.############", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function OneLine(value As String) As String
            Return If(value, "").Replace(vbCr, " ").Replace(vbLf, " ")
        End Function
    End Class
End Namespace
