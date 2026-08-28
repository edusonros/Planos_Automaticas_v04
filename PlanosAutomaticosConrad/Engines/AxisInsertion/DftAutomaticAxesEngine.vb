Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Linq
Imports Microsoft.VisualBasic
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace AxisInsertion

    ''' <summary>insertar ejes automáticos en DFT — motor Fase 1 (CenterMarks conservador).</summary>
    Public NotInheritable Class DftAutomaticAxesEngine
        Private ReadOnly _log As Action(Of String)

        Public Sub New(Optional log As Action(Of String) = Nothing)
            _log = log
        End Sub

        Public Function Run(dftPath As String, settings As DftAutomaticAxesSettings) As DftAutomaticAxesResult
            Dim result As New DftAutomaticAxesResult With {
                .DftPath = If(dftPath, String.Empty),
                .Settings = If(settings, New DftAutomaticAxesSettings())
            }

            If String.IsNullOrWhiteSpace(dftPath) OrElse Not File.Exists(dftPath) Then
                result.ComErrors.Add("DFT no encontrado: " & If(dftPath, "(vacio)"))
                result.Success = False
                Return FinalizeResult(result)
            End If

            Dim app As SolidEdgeFramework.Application = Nothing
            Dim draft As DraftDocument = Nothing
            Dim createdApp As Boolean = False
            Dim normalizedPath As String = Path.GetFullPath(dftPath)

            Try
                OleMessageFilter.Register()
                app = AcquireApplication(createdApp)
                If app Is Nothing Then
                    result.ComErrors.Add("No se pudo conectar con Solid Edge.")
                    result.Success = False
                    Return FinalizeResult(result)
                End If

                Try
                    app.Visible = True
                Catch
                End Try

                result.SolidEdgeVersion = TryReadSolidEdgeVersion(app)

                Dim openDoc As Object = SolidEdgeDraftOpener.FindOpenDraftDocument(app, normalizedPath, matchFileName:=True)
                If openDoc Is Nothing Then
                    openDoc = app.Documents.Open(normalizedPath)
                End If

                draft = TryCast(openDoc, DraftDocument)
                If draft Is Nothing Then
                    result.ComErrors.Add("El documento no es DraftDocument.")
                    result.Success = False
                    Return FinalizeResult(result)
                End If

                ProcessDraft(draft, result)
                Dim createdMarks As Integer = 0
                Dim createdLines As Integer = 0
                result.Summary.TryGetValue("CenterMarksCreated", createdMarks)
                result.Summary.TryGetValue("CenterLinesCreated", createdLines)
                If createdMarks > 0 OrElse createdLines > 0 Then
                    Try
                        draft.Save()
                    Catch ex As Exception
                        result.ComErrors.Add("No se pudo guardar el DFT: " & ex.Message)
                    End Try
                End If

                result.Success = result.ComErrors.Count = 0
                Return FinalizeResult(result)
            Catch ex As Exception
                result.ComErrors.Add(ex.Message)
                result.Success = False
                Return FinalizeResult(result)
            Finally
                Try
                    If draft IsNot Nothing Then draft.Activate()
                Catch
                End Try
                Try
                    If draft IsNot Nothing AndAlso Marshal.IsComObject(draft) Then Marshal.ReleaseComObject(draft)
                Catch
                End Try
                Try
                    If createdApp AndAlso app IsNot Nothing Then app.Quit()
                Catch
                End Try
                Try
                    If app IsNot Nothing AndAlso Marshal.IsComObject(app) Then Marshal.ReleaseComObject(app)
                Catch
                End Try
                Try
                    OleMessageFilter.Revoke()
                Catch
                End Try
            End Try
        End Function

        Private Function FinalizeResult(result As DftAutomaticAxesResult) As DftAutomaticAxesResult
            DftAutomaticAxesReportWriter.Write(result)
            LogLine("[EJES_DFT][LOG] " & result.LogPath)
            Return result
        End Function

        Private Sub ProcessDraft(draft As DraftDocument, result As DftAutomaticAxesResult)
            Dim sheets = EnumerateSheets(draft)
            result.Bump("Sheets", sheets.Count)

            For sheetIndex As Integer = 0 To sheets.Count - 1
                Dim sheetObj As Object = sheets(sheetIndex)
                Dim sheetName As String = SafeName(sheetObj, "Sheet" & (sheetIndex + 1).ToString(CultureInfo.InvariantCulture))
                result.Sheets.Add(sheetName)

                If ShouldSkipSheet(sheetName) Then
                    result.Bump("SheetsSkipped")
                    LogLine("[EJES_DFT][SHEET][SKIP] " & sheetName)
                    Continue For
                End If

                ActivateSheet(sheetObj)
                Dim sheet As Sheet = TryCast(sheetObj, Sheet)
                If sheet Is Nothing Then
                    result.ComErrors.Add("Hoja no tipada como Sheet: " & sheetName)
                    Continue For
                End If

                Dim existingMarks = CollectExistingCenterMarks(sheet, sheetName, result)
                Dim existingLines = CollectExistingCenterLines(sheet, sheetName, result)
                Dim views = EnumerateDrawingViews(sheet)
                result.Bump("Views", views.Count)

                Dim viewContexts As New List(Of ViewProcessContext)()
                Dim sheetHasCircularGeometry As Boolean = False
                For viewIndex As Integer = 0 To views.Count - 1
                    Dim viewObj As Object = views(viewIndex)
                    Dim logger As New AppLogger(AddressOf LogLine)
                    Dim geom As DrawingViewGeometryInfo = DrawingViewGeometryExtractor.Extract(viewObj, logger)
                    If geom IsNot Nothing AndAlso geom.Circles.Count > 0 Then sheetHasCircularGeometry = True
                    viewContexts.Add(New ViewProcessContext With {
                        .ViewObject = viewObj,
                        .Geometry = geom,
                        .ViewIndex = viewIndex + 1
                    })
                Next

                For Each context In viewContexts
                    ProcessDrawingView(sheet,
                                       sheetName,
                                       sheetIndex + 1,
                                       context,
                                       sheetHasCircularGeometry,
                                       existingMarks,
                                       existingLines,
                                       result)
                Next
            Next
        End Sub

        Private Class ViewProcessContext
            Public Property ViewObject As Object
            Public Property Geometry As DrawingViewGeometryInfo
            Public Property ViewIndex As Integer
        End Class

        Private Sub ProcessDrawingView(sheet As Sheet,
                                       sheetName As String,
                                       sheetIndex As Integer,
                                       context As ViewProcessContext,
                                       sheetHasCircularGeometry As Boolean,
                                       existingMarks As List(Of ExistingCenterMarkPoint),
                                       existingLines As List(Of ExistingCenterLineSegment),
                                       result As DftAutomaticAxesResult)
            If context Is Nothing OrElse context.ViewObject Is Nothing Then Return

            Dim viewObj As Object = context.ViewObject
            Dim viewIndex As Integer = context.ViewIndex
            Dim geom As DrawingViewGeometryInfo = context.Geometry
            Dim viewName As String = SafeName(viewObj, "View" & viewIndex.ToString(CultureInfo.InvariantCulture))
            Dim viewType As String = SafeString(CallByNameSafe(viewObj, "DrawingViewType"))
            Dim scaleFactor As Double = TryReadDouble(viewObj, "ScaleFactor", Double.NaN)
            Dim viewRecord As New DftAutomaticAxesViewRecord With {
                .SheetIndex = sheetIndex,
                .SheetName = sheetName,
                .ViewIndex = viewIndex,
                .ViewName = viewName,
                .ViewType = viewType,
                .ScaleFactor = scaleFactor
            }

            Dim logger As New AppLogger(AddressOf LogLine)
            If geom Is Nothing Then
                geom = DrawingViewGeometryExtractor.Extract(viewObj, logger)
            End If

            If geom IsNot Nothing Then
                viewRecord.BboxMinX = geom.MinX
                viewRecord.BboxMinY = geom.MinY
                viewRecord.BboxMaxX = geom.MaxX
                viewRecord.BboxMaxY = geom.MaxY
            End If

            Dim isIsometric As Boolean = IsIsometricView(viewObj, geom, viewName, viewType)
            If result.Settings.ExcludeIsometric AndAlso isIsometric Then
                viewRecord.IsometricSkip = True
                viewRecord.SkipReason = "isometric"
                result.Views.Add(viewRecord)
                result.Bump("ViewsIsometricSkipped")
                LogLine("[EJES_DFT][VIEW][SKIP_ISOMETRIC] sheet=" & sheetName & " view=" & viewName)
                Return
            End If

            result.Bump("ViewsOrthogonal")
            result.Views.Add(viewRecord)

            If geom Is Nothing Then
                result.Bump("ViewsWithoutGeometry")
                Return
            End If

            If result.Settings.EnablePhase2Diagnostics Then
                RunPhase2SlotDiagnostics(geom, viewName, result)
            End If

            If geom.Circles.Count > 0 Then
                For Each circle In geom.Circles
                    ProcessCircle(sheet, sheetName, viewName, viewIndex, circle, geom, existingMarks, result)
                Next
            Else
                result.Bump("ViewsWithoutCircles")
            End If

            ProcessAxialCenterLine(sheet,
                                   sheetName,
                                   viewName,
                                   geom,
                                   sheetHasCircularGeometry,
                                   existingLines,
                                   result)
        End Sub

        Private Sub ProcessCircle(sheet As Sheet,
                                  sheetName As String,
                                  viewName As String,
                                  viewIndex As Integer,
                                  circle As DrawingViewCircleInfo,
                                  geom As DrawingViewGeometryInfo,
                                  existingMarks As List(Of ExistingCenterMarkPoint),
                                  result As DftAutomaticAxesResult)
            Dim record As New DftAutomaticAxesCircleRecord With {
                .SheetName = sheetName,
                .ViewName = viewName,
                .ViewIndex = viewIndex,
                .CircleIndex = circle.Index,
                .RawCenterX = circle.ViewCenterX,
                .RawCenterY = circle.ViewCenterY,
                .SheetCenterX = circle.CenterX,
                .SheetCenterY = circle.CenterY,
                .RadiusSheet = circle.Radius
            }

            If Not AreFinite(circle.CenterX, circle.CenterY) Then
                record.Decision = DftAxesDecisionStatus.SkipNoCenter
                record.Notes = "centro sheet invalido"
                result.Circles.Add(record)
                result.Bump("Skipped")
                Return
            End If

            If Not SdkDrawingViewCoordinateTransform.TryViewToSheet(geom.View, circle.ViewCenterX, circle.ViewCenterY, record.SheetCenterX, record.SheetCenterY) Then
                If Not AreFinite(record.SheetCenterX, record.SheetCenterY) Then
                    record.Decision = DftAxesDecisionStatus.SkipNoSheetCoords
                    record.Notes = "ViewToSheet fallo"
                    result.Circles.Add(record)
                    result.Bump("Skipped")
                    Return
                End If
                record.Notes = "ViewToSheet no confirmado; usando coords del extractor"
            Else
                record.Notes = "ViewToSheet=SdkDrawingViewCoordinateTransform"
            End If

            If circle.Radius < result.Settings.MinCircleRadiusSheet Then
                record.Decision = DftAxesDecisionStatus.SkipTooSmall
                record.Notes = "radio sheet < MinCircleRadiusSheet"
                result.Circles.Add(record)
                result.Bump("Skipped")
                Return
            End If

            If geom IsNot Nothing AndAlso Not PointInsideBBox(record.SheetCenterX, record.SheetCenterY, geom.MinX, geom.MinY, geom.MaxX, geom.MaxY, 0.0005R) Then
                record.Decision = DftAxesDecisionStatus.SkipOutsideView
                record.Notes = "centro fuera del bbox de vista"
                result.Circles.Add(record)
                result.Bump("Skipped")
                Return
            End If

            If HasDuplicateCenterMark(existingMarks, record.SheetCenterX, record.SheetCenterY, result.Settings.DuplicateToleranceSheet) Then
                record.Decision = DftAxesDecisionStatus.SkipDuplicate
                record.Notes = "CenterMark existente cercano"
                result.Circles.Add(record)
                result.Bump("Skipped")
                Return
            End If

            If String.Equals(result.Settings.Mode, "diagnostic", StringComparison.OrdinalIgnoreCase) OrElse Not result.Settings.CreateCenterMarks Then
                record.Decision = DftAxesDecisionStatus.SkipDiagnosticOnly
                record.Notes = "modo diagnostico o CreateCenterMarks=false"
                result.Circles.Add(record)
                result.Bump("Skipped")
                Return
            End If

            Dim created = TryCreateCenterMark(sheet, sheetName, viewName, circle, record, result)
            result.Circles.Add(record)
            If created IsNot Nothing Then
                existingMarks.Add(New ExistingCenterMarkPoint With {
                    .SheetName = sheetName,
                    .X = created.CenterX,
                    .Y = created.CenterY
                })
                result.CenterMarks.Add(created)
                If created.Status = DftAxesDecisionStatus.CreatedOk Then
                    result.Bump("CenterMarksCreated")
                    record.Decision = DftAxesDecisionStatus.CreatedOk
                Else
                    result.Bump("CenterMarksCreatedWithWarnings")
                    record.Decision = created.Status
                End If
            Else
                record.Decision = DftAxesDecisionStatus.ComError
                result.Bump("Skipped")
            End If
        End Sub

        Private Function TryCreateCenterMark(sheet As Sheet,
                                             sheetName As String,
                                             viewName As String,
                                             circle As DrawingViewCircleInfo,
                                             circleRecord As DftAutomaticAxesCircleRecord,
                                             result As DftAutomaticAxesResult) As DftAutomaticAxesCenterMarkRecord
            Dim markRecord As New DftAutomaticAxesCenterMarkRecord With {
                .SheetName = sheetName,
                .ViewName = viewName,
                .CircleIndex = circle.Index,
                .SdkMethod = "SolidEdgeFrameworkSupport.CenterMarks.Add(x,y,z)",
                .CenterX = circleRecord.SheetCenterX,
                .CenterY = circleRecord.SheetCenterY,
                .IsExisting = False
            }

            Try
                Dim centerMarks As CenterMarks = sheet.CenterMarks
                Dim centerMark As CenterMark = centerMarks.Add(circleRecord.SheetCenterX, circleRecord.SheetCenterY, 0.0R)
                If centerMark Is Nothing Then
                    markRecord.Status = DftAxesDecisionStatus.ComError
                    markRecord.Notes = "CenterMarks.Add devolvio Nothing"
                    result.ComErrors.Add(markRecord.Notes)
                    Return markRecord
                End If

                TryConnectCenterMarkToCircle(centerMark, circle.Obj, markRecord, result)

                ReadCenterMarkValidation(centerMark, markRecord)
                markRecord.Status = ResolveCreatedStatus(markRecord)
                LogLine("[EJES_DFT][CENTERMARK][OK] view=" & viewName & " circle=" & circle.Index.ToString(CultureInfo.InvariantCulture) & " status=" & markRecord.Status.ToString())
                Return markRecord
            Catch ex As Exception
                markRecord.Status = DftAxesDecisionStatus.ComError
                markRecord.Notes = ex.Message
                result.ComErrors.Add("CenterMark view=" & viewName & " circle=" & circle.Index.ToString(CultureInfo.InvariantCulture) & ": " & ex.Message)
                LogLine("[EJES_DFT][CENTERMARK][FAIL] " & markRecord.Notes)
                Return markRecord
            End Try
        End Function

        Private Sub TryConnectCenterMarkToCircle(centerMark As CenterMark,
                                                 circleObj As Object,
                                                 markRecord As DftAutomaticAxesCenterMarkRecord,
                                                 result As DftAutomaticAxesResult)
            If centerMark Is Nothing OrElse circleObj Is Nothing Then Return

            Dim referenceObj As Object = Nothing
            Try
                referenceObj = CallByName(circleObj, "Reference", CallType.Get)
            Catch
                referenceObj = Nothing
            End Try

            If referenceObj IsNot Nothing Then
                Try
                    CallByName(centerMark, "SetArcCenter", CallType.Method, referenceObj)
                    markRecord.Notes = "SetArcCenter(reference)"
                    Return
                Catch ex As Exception
                    result.PendingSdk.Add("CenterMark.SetArcCenter: " & ex.Message)
                End Try
            End If

            result.PendingSdk.Add("CenterMarks.AddByCenter: PENDIENTE_SDK (firma HTML no confirmada localmente)")
            result.PendingSdk.Add("CenterMarks.Add2PointCenterMark: PENDIENTE_SDK (firma HTML no confirmada localmente)")
        End Sub

        Private Sub ProcessAxialCenterLine(sheet As Sheet,
                                           sheetName As String,
                                           viewName As String,
                                           geom As DrawingViewGeometryInfo,
                                           sheetHasCircularGeometry As Boolean,
                                           existingLines As List(Of ExistingCenterLineSegment),
                                           result As DftAutomaticAxesResult)
            If sheet Is Nothing OrElse geom Is Nothing OrElse result Is Nothing Then Return
            If Not result.Settings.CreateAxialCenterLines Then Return

            If String.Equals(result.Settings.Mode, "diagnostic", StringComparison.OrdinalIgnoreCase) Then
                LogLine("[EJES_DFT][AXIAL][DIAG] view=" & viewName & " decision=SKIP_DIAGNOSTIC_ONLY")
                Return
            End If

            If geom.Circles.Count > 0 Then
                Dim aspect As Double = geom.Width / Math.Max(geom.Height, 0.0001R)
                If aspect >= 0.7R AndAlso aspect <= 1.4R Then
                    LogLine("[EJES_DFT][AXIAL][SKIP] view=" & viewName & " reason=vista_circular_extremo")
                    result.Bump("AxialSkippedEndView")
                    Return
                End If
            End If

            Dim horizontal = EvaluateHorizontalAxialAxis(geom)
            Dim vertical = EvaluateVerticalAxialAxis(geom)

            If horizontal.IsCandidate AndAlso (sheetHasCircularGeometry OrElse horizontal.StrongEvidence) Then
                TryCreateAxialCenterLine(sheet, sheetName, viewName, "Horizontal", horizontal.StartX, horizontal.StartY, horizontal.EndX, horizontal.EndY, horizontal.Notes, existingLines, result)
            ElseIf horizontal.IsCandidate Then
                LogLine("[EJES_DFT][AXIAL][SKIP] view=" & viewName & " orientation=Horizontal reason=sin_hint_revolucion " & horizontal.Notes)
                result.Bump("AxialSkippedAmbiguous")
            End If

            If vertical.IsCandidate AndAlso (sheetHasCircularGeometry OrElse vertical.StrongEvidence) Then
                TryCreateAxialCenterLine(sheet, sheetName, viewName, "Vertical", vertical.StartX, vertical.StartY, vertical.EndX, vertical.EndY, vertical.Notes, existingLines, result)
            ElseIf vertical.IsCandidate Then
                LogLine("[EJES_DFT][AXIAL][SKIP] view=" & viewName & " orientation=Vertical reason=sin_hint_revolucion " & vertical.Notes)
                result.Bump("AxialSkippedAmbiguous")
            End If
        End Sub

        Private Sub TryCreateAxialCenterLine(sheet As Sheet,
                                             sheetName As String,
                                             viewName As String,
                                             orientation As String,
                                             x1 As Double,
                                             y1 As Double,
                                             x2 As Double,
                                             y2 As Double,
                                             evalNotes As String,
                                             existingLines As List(Of ExistingCenterLineSegment),
                                             result As DftAutomaticAxesResult)
            If HasDuplicateCenterLine(existingLines, x1, y1, x2, y2, result.Settings.DuplicateToleranceSheet) Then
                LogLine("[EJES_DFT][AXIAL][SKIP_DUPLICATE] view=" & viewName & " orientation=" & orientation)
                result.Bump("Skipped")
                Return
            End If

            Dim lineRecord As New DftAutomaticAxesCenterLineRecord With {
                .SheetName = sheetName,
                .ViewName = viewName,
                .Orientation = orientation,
                .SdkMethod = "SolidEdgeFrameworkSupport.CenterLines.Add(x1,y1,z,x2,y2,z)",
                .StartX = x1,
                .StartY = y1,
                .EndX = x2,
                .EndY = y2,
                .IsExisting = False,
                .Notes = evalNotes
            }

            Try
                Dim centerLines As CenterLines = sheet.CenterLines
                Dim centerLine As CenterLine = CType(CallByName(centerLines, "Add", CallType.Method, x1, y1, 0.0R, x2, y2, 0.0R), CenterLine)
                If centerLine Is Nothing Then
                    lineRecord.Status = DftAxesDecisionStatus.ComError
                    lineRecord.Notes = "CenterLines.Add devolvio Nothing"
                    result.CenterLines.Add(lineRecord)
                    result.ComErrors.Add(lineRecord.Notes)
                    Return
                End If

                lineRecord.Status = DftAxesDecisionStatus.CreatedOk
                result.CenterLines.Add(lineRecord)
                existingLines.Add(New ExistingCenterLineSegment With {
                    .StartX = x1,
                    .StartY = y1,
                    .EndX = x2,
                    .EndY = y2
                })
                result.Bump("CenterLinesCreated")
                LogLine("[EJES_DFT][AXIAL][OK] view=" & viewName & " orientation=" & orientation & " " & evalNotes)
            Catch ex As Exception
                lineRecord.Status = DftAxesDecisionStatus.ComError
                lineRecord.Notes = ex.Message
                result.CenterLines.Add(lineRecord)
                result.ComErrors.Add("CenterLine view=" & viewName & ": " & ex.Message)
                LogLine("[EJES_DFT][AXIAL][FAIL] view=" & viewName & " " & ex.Message)
            End Try
        End Sub

        Private Class AxialAxisEvaluation
            Public Property IsCandidate As Boolean
            Public Property StrongEvidence As Boolean
            Public Property StartX As Double
            Public Property StartY As Double
            Public Property EndX As Double
            Public Property EndY As Double
            Public Property Notes As String
        End Class

        Private Shared Function EvaluateHorizontalAxialAxis(geom As DrawingViewGeometryInfo) As AxialAxisEvaluation
            Dim eval As New AxialAxisEvaluation()
            If geom Is Nothing OrElse geom.Lines Is Nothing Then Return eval

            Dim width As Double = Math.Max(geom.Width, 0.0001R)
            Dim height As Double = Math.Max(geom.Height, 0.0001R)
            If width < height * 1.05R Then
                eval.Notes = "vista_no_alargada_horizontalmente"
                Return eval
            End If

            Dim minSpan As Double = width * 0.22R
            Dim longHorizontals = geom.Lines.
                Where(Function(line) String.Equals(line.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase) AndAlso line.Length >= minSpan).
                ToList()

            Dim topBandY As Double = geom.MaxY - height * 0.22R
            Dim bottomBandY As Double = geom.MinY + height * 0.22R
            Dim topSpans = longHorizontals.Where(Function(line) LineMidY(line) >= topBandY).Count()
            Dim bottomSpans = longHorizontals.Where(Function(line) LineMidY(line) <= bottomBandY).Count()

            eval.StrongEvidence = longHorizontals.Count >= 3 OrElse (topSpans >= 1 AndAlso bottomSpans >= 1)
            eval.IsCandidate = longHorizontals.Count >= 2 OrElse eval.StrongEvidence
            If Not eval.IsCandidate Then
                eval.Notes = "lineas_horizontales_insuficientes count=" & longHorizontals.Count.ToString(CultureInfo.InvariantCulture)
                Return eval
            End If

            Dim axisY As Double = geom.CenterY
            Dim extension As Double = width * 0.03R
            eval.StartX = geom.MinX - extension
            eval.EndX = geom.MaxX + extension
            eval.StartY = axisY
            eval.EndY = axisY
            eval.Notes = "simetria_axial_horizontal axisY=" & axisY.ToString("0.######", CultureInfo.InvariantCulture) &
                         " longH=" & longHorizontals.Count.ToString(CultureInfo.InvariantCulture) &
                         " top=" & topSpans.ToString(CultureInfo.InvariantCulture) &
                         " bottom=" & bottomSpans.ToString(CultureInfo.InvariantCulture)
            Return eval
        End Function

        Private Shared Function EvaluateVerticalAxialAxis(geom As DrawingViewGeometryInfo) As AxialAxisEvaluation
            Dim eval As New AxialAxisEvaluation()
            If geom Is Nothing OrElse geom.Lines Is Nothing Then Return eval

            Dim width As Double = Math.Max(geom.Width, 0.0001R)
            Dim height As Double = Math.Max(geom.Height, 0.0001R)
            If height < width * 1.05R Then
                eval.Notes = "vista_no_alargada_verticalmente"
                Return eval
            End If

            Dim minSpan As Double = height * 0.22R
            Dim longVerticals = geom.Lines.
                Where(Function(line) String.Equals(line.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase) AndAlso line.Length >= minSpan).
                ToList()

            Dim leftBandX As Double = geom.MinX + width * 0.22R
            Dim rightBandX As Double = geom.MaxX - width * 0.22R
            Dim leftSpans = longVerticals.Where(Function(line) LineMidX(line) <= leftBandX).Count()
            Dim rightSpans = longVerticals.Where(Function(line) LineMidX(line) >= rightBandX).Count()

            eval.StrongEvidence = longVerticals.Count >= 3 OrElse (leftSpans >= 1 AndAlso rightSpans >= 1)
            eval.IsCandidate = longVerticals.Count >= 2 OrElse eval.StrongEvidence
            If Not eval.IsCandidate Then
                eval.Notes = "lineas_verticales_insuficientes count=" & longVerticals.Count.ToString(CultureInfo.InvariantCulture)
                Return eval
            End If

            Dim axisX As Double = geom.CenterX
            Dim extension As Double = height * 0.03R
            eval.StartX = axisX
            eval.EndX = axisX
            eval.StartY = geom.MinY - extension
            eval.EndY = geom.MaxY + extension
            eval.Notes = "simetria_axial_vertical axisX=" & axisX.ToString("0.######", CultureInfo.InvariantCulture) &
                         " longV=" & longVerticals.Count.ToString(CultureInfo.InvariantCulture)
            Return eval
        End Function

        Private Shared Function LineMidY(line As DrawingViewLineInfo) As Double
            Return (line.Y1 + line.Y2) * 0.5R
        End Function

        Private Shared Function LineMidX(line As DrawingViewLineInfo) As Double
            Return (line.X1 + line.X2) * 0.5R
        End Function

        Private Function CollectExistingCenterLines(sheet As Sheet,
                                                    sheetName As String,
                                                    result As DftAutomaticAxesResult) As List(Of ExistingCenterLineSegment)
            Dim segments As New List(Of ExistingCenterLineSegment)()
            If sheet Is Nothing Then Return segments

            Try
                Dim centerLines As CenterLines = sheet.CenterLines
                Dim count As Integer = SafeCount(centerLines)
                result.Bump("CenterLinesExisting", count)

                For i As Integer = 1 To count
                    Dim centerLine As CenterLine = Nothing
                    Try
                        centerLine = CType(centerLines.Item(i), CenterLine)
                    Catch
                        Continue For
                    End Try
                    If centerLine Is Nothing Then Continue For

                    Dim x1 As Double = 0R, y1 As Double = 0R, z1 As Double = 0R
                    Dim x2 As Double = 0R, y2 As Double = 0R, z2 As Double = 0R
                    Try
                        centerLine.GetStartPoint(x1, y1, z1)
                        centerLine.GetEndPoint(x2, y2, z2)
                    Catch
                        Continue For
                    End Try

                    result.CenterLines.Add(New DftAutomaticAxesCenterLineRecord With {
                        .SheetName = sheetName,
                        .ViewName = "(sheet)",
                        .Orientation = ClassifyLineOrientation(x1, y1, x2, y2),
                        .SdkMethod = "(existing)",
                        .StartX = x1,
                        .StartY = y1,
                        .EndX = x2,
                        .EndY = y2,
                        .IsExisting = True,
                        .Status = DftAxesDecisionStatus.CreatedOk
                    })
                    segments.Add(New ExistingCenterLineSegment With {.StartX = x1, .StartY = y1, .EndX = x2, .EndY = y2})
                Next
            Catch ex As Exception
                result.ComErrors.Add("No se pudieron leer CenterLines existentes en " & sheetName & ": " & ex.Message)
            End Try

            Return segments
        End Function

        Private Shared Function ClassifyLineOrientation(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As String
            If Math.Abs(y2 - y1) <= Math.Abs(x2 - x1) * 0.05R Then Return "Horizontal"
            If Math.Abs(x2 - x1) <= Math.Abs(y2 - y1) * 0.05R Then Return "Vertical"
            Return "Inclined"
        End Function

        Private Shared Function HasDuplicateCenterLine(existing As List(Of ExistingCenterLineSegment),
                                                         x1 As Double,
                                                         y1 As Double,
                                                         x2 As Double,
                                                         y2 As Double,
                                                         tolerance As Double) As Boolean
            If existing Is Nothing Then Return False
            Dim midX As Double = (x1 + x2) * 0.5R
            Dim midY As Double = (y1 + y2) * 0.5R
            Dim orientation As String = ClassifyLineOrientation(x1, y1, x2, y2)

            For Each segment In existing
                Dim existingOrientation = ClassifyLineOrientation(segment.StartX, segment.StartY, segment.EndX, segment.EndY)
                If Not String.Equals(orientation, existingOrientation, StringComparison.OrdinalIgnoreCase) Then Continue For

                If String.Equals(orientation, "Horizontal", StringComparison.OrdinalIgnoreCase) Then
                    Dim existingY = (segment.StartY + segment.EndY) * 0.5R
                    If Math.Abs(existingY - midY) <= tolerance Then Return True
                ElseIf String.Equals(orientation, "Vertical", StringComparison.OrdinalIgnoreCase) Then
                    Dim existingX = (segment.StartX + segment.EndX) * 0.5R
                    If Math.Abs(existingX - midX) <= tolerance Then Return True
                Else
                    If Distance(segment.StartX, segment.StartY, x1, y1) <= tolerance AndAlso
                       Distance(segment.EndX, segment.EndY, x2, y2) <= tolerance Then Return True
                End If
            Next

            Return False
        End Function

        Private Shared Sub ReadCenterMarkValidation(centerMark As CenterMark, markRecord As DftAutomaticAxesCenterMarkRecord)
            If centerMark Is Nothing OrElse markRecord Is Nothing Then Return

            Try
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                centerMark.GetCenterPoint(x, y, z)
                If AreFinite(x, y) Then
                    markRecord.CenterX = x
                    markRecord.CenterY = y
                End If
            Catch
            End Try

            Try
                Dim xmin As Double = 0R, ymin As Double = 0R, xmax As Double = 0R, ymax As Double = 0R
                centerMark.Range(xmin, ymin, xmax, ymax)
                markRecord.RangeMinX = xmin
                markRecord.RangeMinY = ymin
                markRecord.RangeMaxX = xmax
                markRecord.RangeMaxY = ymax
            Catch
            End Try

            Try
                markRecord.KeyPointCount = CInt(centerMark.KeyPointCount)
            Catch
                markRecord.KeyPointCount = -1
            End Try

            Try
                Dim connected = centerMark.ConnectObject
                If connected IsNot Nothing Then
                    markRecord.ConnectObjectType = connected.GetType().Name
                End If
            Catch
            End Try
        End Sub

        Private Shared Function ResolveCreatedStatus(markRecord As DftAutomaticAxesCenterMarkRecord) As DftAxesDecisionStatus
            If markRecord Is Nothing Then Return DftAxesDecisionStatus.ComError
            If String.IsNullOrWhiteSpace(markRecord.ConnectObjectType) Then
                Return DftAxesDecisionStatus.CreatedButUnconnected
            End If
            If Not AreFinite(markRecord.RangeMinX, markRecord.RangeMinY, markRecord.RangeMaxX, markRecord.RangeMaxY) Then
                Return DftAxesDecisionStatus.CreatedRangeSuspicious
            End If
            Return DftAxesDecisionStatus.CreatedOk
        End Function

        Private Function CollectExistingCenterMarks(sheet As Sheet,
                                                    sheetName As String,
                                                    result As DftAutomaticAxesResult) As List(Of ExistingCenterMarkPoint)
            Dim points As New List(Of ExistingCenterMarkPoint)()
            If sheet Is Nothing Then Return points

            Try
                Dim centerMarks As CenterMarks = sheet.CenterMarks
                Dim count As Integer = SafeCount(centerMarks)
                result.Bump("CenterMarksExisting", count)

                For i As Integer = 1 To count
                    Dim mark As CenterMark = Nothing
                    Try
                        mark = CType(centerMarks.Item(i), CenterMark)
                    Catch
                        Continue For
                    End Try
                    If mark Is Nothing Then Continue For

                    Dim markRecord As New DftAutomaticAxesCenterMarkRecord With {
                        .SheetName = sheetName,
                        .ViewName = "(sheet)",
                        .CircleIndex = -1,
                        .IsExisting = True,
                        .SdkMethod = "(existing)"
                    }
                    ReadCenterMarkValidation(mark, markRecord)
                    result.CenterMarks.Add(markRecord)
                    If AreFinite(markRecord.CenterX, markRecord.CenterY) Then
                        points.Add(New ExistingCenterMarkPoint With {
                            .SheetName = sheetName,
                            .X = markRecord.CenterX,
                            .Y = markRecord.CenterY
                        })
                    End If
                Next
            Catch ex As Exception
                result.ComErrors.Add("No se pudieron leer CenterMarks existentes en " & sheetName & ": " & ex.Message)
            End Try

            Return points
        End Function

        Private Sub RunPhase2SlotDiagnostics(geom As DrawingViewGeometryInfo,
                                                    viewName As String,
                                                    result As DftAutomaticAxesResult)
            If geom Is Nothing Then Return
            If result.Settings.CreateCenterLines Then
                result.PendingSdk.Add("CenterLines Fase 2: desactivado por defecto aunque CreateCenterLines=true hasta confirmar deteccion")
            End If

            Dim arcCount As Integer = If(geom.Arcs Is Nothing, 0, geom.Arcs.Count)
            Dim lineCount As Integer = If(geom.Lines Is Nothing, 0, geom.Lines.Count)
            If arcCount >= 2 AndAlso lineCount >= 2 Then
                result.Bump("Phase2SlotCandidates")
                LogLine("[EJES_DFT][PHASE2][DIAG] view=" & viewName & " posible ranura oblonga arcs=" & arcCount.ToString(CultureInfo.InvariantCulture) & " lines=" & lineCount.ToString(CultureInfo.InvariantCulture) & " decision=SKIP_AMBIGUOUS_SYMMETRY")
            End If
        End Sub

        Private Shared Function HasDuplicateCenterMark(existing As List(Of ExistingCenterMarkPoint),
                                                       x As Double,
                                                       y As Double,
                                                       tolerance As Double) As Boolean
            If existing Is Nothing Then Return False
            For Each point In existing
                If Distance(point.X, point.Y, x, y) <= tolerance Then Return True
            Next
            Return False
        End Function

        Private Shared Function IsIsometricView(viewObj As Object,
                                                geom As DrawingViewGeometryInfo,
                                                viewName As String,
                                                viewType As String) As Boolean
            If geom IsNot Nothing AndAlso geom.IsIsometric Then Return True
            Dim nameLower = If(viewName, String.Empty).ToLowerInvariant()
            If nameLower.Contains("iso") OrElse nameLower.Contains("isometric") OrElse nameLower.Contains("isométr") Then Return True
            If viewType.IndexOf("isometric", StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
            If String.Equals(viewType, "2", StringComparison.OrdinalIgnoreCase) Then Return True
            Return False
        End Function

        Private Shared Function EnumerateSheets(draft As DraftDocument) As List(Of Object)
            Dim result As New List(Of Object)()
            If draft Is Nothing Then Return result

            Try
                Dim sheets = draft.Sheets
                Dim count As Integer = SafeCount(sheets)
                For i As Integer = 1 To count
                    Try
                        result.Add(sheets.Item(i))
                    Catch
                    End Try
                Next
            Catch
            End Try

            If result.Count = 0 Then
                Try
                    result.Add(draft.ActiveSheet)
                Catch
                End Try
            End If

            Return result
        End Function

        Private Shared Function EnumerateDrawingViews(sheet As Sheet) As List(Of Object)
            Dim result As New List(Of Object)()
            If sheet Is Nothing Then Return result
            Try
                Dim views = sheet.DrawingViews
                Dim count As Integer = SafeCount(views)
                For i As Integer = 1 To count
                    Try
                        result.Add(views.Item(i))
                    Catch
                    End Try
                Next
            Catch
            End Try
            Return result
        End Function

        Private Shared Function ShouldSkipSheet(sheetName As String) As Boolean
            If String.IsNullOrWhiteSpace(sheetName) Then Return False
            Dim n = sheetName.Trim().ToLowerInvariant()
            Return n = "2d model" OrElse
                   n = "hoja a4" OrElse n = "hoja a4v" OrElse
                   n = "hoja a3" OrElse n = "hoja a3v" OrElse
                   n = "a2_hz" OrElse n = "a2_v" OrElse
                   n = "a1_hz" OrElse n = "a1_v"
        End Function

        Private Shared Sub ActivateSheet(sheet As Object)
            If sheet Is Nothing Then Return
            Try
                CallByName(sheet, "Activate", CallType.Method)
            Catch
            End Try
        End Sub

        Private Shared Function AcquireApplication(ByRef createdApp As Boolean) As SolidEdgeFramework.Application
            createdApp = False
            Try
                Return CType(Marshal.GetActiveObject("SolidEdge.Application"), SolidEdgeFramework.Application)
            Catch
                Dim appType = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
                If appType Is Nothing Then Return Nothing
                createdApp = True
                Return CType(Activator.CreateInstance(appType), SolidEdgeFramework.Application)
            End Try
        End Function

        Private Shared Function TryReadSolidEdgeVersion(app As Object) As String
            If app Is Nothing Then Return String.Empty
            Try
                Return CStr(CallByName(app, "Version", CallType.Get))
            Catch
                Return String.Empty
            End Try
        End Function

        Private Shared Function PointInsideBBox(x As Double, y As Double,
                                              minX As Double, minY As Double,
                                              maxX As Double, maxY As Double,
                                              margin As Double) As Boolean
            Return x >= Math.Min(minX, maxX) - margin AndAlso
                   x <= Math.Max(minX, maxX) + margin AndAlso
                   y >= Math.Min(minY, maxY) - margin AndAlso
                   y <= Math.Max(minY, maxY) + margin
        End Function

        Private Shared Function Distance(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As Double
            Return Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1))
        End Function

        Private Shared Function AreFinite(ParamArray values As Double()) As Boolean
            If values Is Nothing Then Return False
            For Each value In values
                If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
            Next
            Return True
        End Function

        Private Shared Function SafeCount(collection As Object) As Integer
            If collection Is Nothing Then Return 0
            Try
                Return CInt(CallByName(collection, "Count", CallType.Get))
            Catch
                Return 0
            End Try
        End Function

        Private Shared Function SafeName(obj As Object, fallback As String) As String
            Try
                Dim name = CStr(CallByName(obj, "Name", CallType.Get))
                If Not String.IsNullOrWhiteSpace(name) Then Return name
            Catch
            End Try
            Return fallback
        End Function

        Private Shared Function SafeString(value As Object) As String
            If value Is Nothing Then Return String.Empty
            Try
                Return Convert.ToString(value, CultureInfo.InvariantCulture)
            Catch
                Return String.Empty
            End Try
        End Function

        Private Shared Function CallByNameSafe(obj As Object, memberName As String) As Object
            Try
                Return CallByName(obj, memberName, CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Shared Function TryReadDouble(obj As Object, propertyName As String, defaultValue As Double) As Double
            Try
                Return CDbl(CallByName(obj, propertyName, CallType.Get))
            Catch
                Return defaultValue
            End Try
        End Function

        Private Sub LogLine(message As String)
            If _log Is Nothing Then Return
            _log.Invoke(message)
        End Sub

        Private Class ExistingCenterMarkPoint
            Public Property SheetName As String
            Public Property X As Double
            Public Property Y As Double
        End Class

        Private Class ExistingCenterLineSegment
            Public Property StartX As Double
            Public Property StartY As Double
            Public Property EndX As Double
            Public Property EndY As Double
        End Class
    End Class

End Namespace
