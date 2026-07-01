Option Strict On

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport

Namespace EspiraConrad_Automatizacion.Services
    Public Class DevelopmentMeasurementResult
        Public Property MeasurementView As SolidEdgeDraft.DrawingView
        Public Property MeasurementViewState As MeasurementViewState
        Public Property Data As CorteMeasuredData
    End Class

    Public Class MeasurementViewState
        Public Property ViewName As String
        Public Property Scale As Double
        Public Property CenterX As Double
        Public Property CenterY As Double
        Public Property OriginX As Double
        Public Property OriginY As Double
        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double
    End Class

    Public Class CorteMeasuredData
        Public Property InnerHoleDiameterMm As Double
        Public Property InnerHoleRadiusMm As Double
        Public Property OuterRadiusMm As Double
        Public Property OpeningAngleTotalDeg As Double
        Public Property OpeningAngleHalfDeg As Double
        Public Property OpeningAngleHalfRad As Double
        Public Property RadialWidthMm As Double
        Public Property ThicknessMm As Double
    End Class

    Public Class ManualCorteMeasurement
        Public Property Enabled As Boolean
        Public Property InnerHoleDiameterMm As Double
        Public Property OpeningAngleTotalDeg As Double
    End Class

    Public Class DevelopmentMeasurementService
        Private Const MinimumValidLineLengthMm As Double = 1.0R
        Private Const MinimumOpeningAngleDeg As Double = 3.0R
        Private Const MaximumOpeningAngleDeg As Double = 60.0R
        Private Const OpeningAngleToleranceFactorLow As Double = 0.55R
        Private Const OpeningAngleToleranceFactorHigh As Double = 1.45R
        Private Const OpeningAngleToleranceOffsetDeg As Double = 8.0R
        Private Const InnerDiameterWarningFactor As Double = 0.85R
        Private Const InnerDiameterDevelopedMaxFactor As Double = 1.2R
        Private Const MeasurementMarginM As Double = 0.05R
        Private Const MeasurementOutsideClearanceM As Double = 0.001R

        Private ReadOnly _log As LogService
        Private _currentExpectedRadialWidthMm As Double
        Private _currentExpectedOpeningAngleDeg As Double
        Private _currentExpectedDevelopedInnerDiameterMm As Double

        Public Sub New(log As LogService)
            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            _log = log
        End Sub

        Public Function MeasureDevelopmentView(dftDoc As SolidEdgeDraft.DraftDocument,
                                               generatedEspiraParPath As String,
                                               input As EspiraCalculationInput,
                                               result As EspiraCalculationResult,
                                               manualMeasurement As ManualCorteMeasurement,
                                               application As SolidEdgeFramework.Application) As DevelopmentMeasurementResult
            If dftDoc Is Nothing Then
                Throw New ArgumentNullException(NameOf(dftDoc))
            End If

            Dim selectedView As ViewCandidate =
                PrepareDevelopmentMeasurementView(dftDoc, generatedEspiraParPath, result.AnchoRadialMm, application)

            Dim measurementView As SolidEdgeDraft.DrawingView = selectedView.DrawingView

            If manualMeasurement IsNot Nothing AndAlso manualMeasurement.Enabled Then
                Dim manualData As CorteMeasuredData =
                    CreateMeasuredDataFromManual(manualMeasurement, input, result)

                Return New DevelopmentMeasurementResult() With {
                    .MeasurementView = measurementView,
                    .MeasurementViewState = selectedView.OriginalState,
                    .Data = manualData
                }
            End If

            BeginGeometryExpectationContext(input, result)

            Dim flatDVGeometry As FlatDVGeometryResult =
                ExtractFlatDVGeometryFromDrawingView(measurementView,
                                                     selectedView.Sheet,
                                                     Sub(message As String) _log.Write(message))

            If Not flatDVGeometry.IsReliable Then
                _log.Write("Geometría DVBSpline/DVLine no fiable; intentando fallback DVArc2d",
                           "MEASURE", "FALLBACK_ARC", "TRY")

                Dim flatArcGeometry As FlatArcGeometryResult =
                    ExtractFlatViewArcGeometry(measurementView,
                                               Sub(message As String) _log.Write(message))

                If flatArcGeometry.IsReliable Then
                    ValidateFlatArcMeasurement(flatArcGeometry, result.AnchoRadialMm)

                    Dim measuredDataFromArc As CorteMeasuredData =
                        CreateMeasuredData(flatArcGeometry.InnerDiameterMm,
                                           flatArcGeometry.OpeningAngleDeg,
                                           input,
                                           result,
                                           "DVArc2d")

                    Return New DevelopmentMeasurementResult() With {
                        .MeasurementView = measurementView,
                        .MeasurementViewState = selectedView.OriginalState,
                        .Data = measuredDataFromArc
                    }
                End If

                Dim measuredDataFromCalc As CorteMeasuredData = Nothing
                If TryCreateMeasuredDataFromCalculatedGeometry(input,
                                                               result,
                                                               flatDVGeometry.FailureReason,
                                                               measuredDataFromCalc) Then
                    Return New DevelopmentMeasurementResult() With {
                        .MeasurementView = measurementView,
                        .MeasurementViewState = selectedView.OriginalState,
                        .Data = measuredDataFromCalc
                    }
                End If

                TryDxfGeometryFallback()
                FailMeasurement(BuildGeometryFailureMessage(flatDVGeometry.FailureReason, result))
            End If

            ValidateFlatDVMeasurement(flatDVGeometry,
                                      result.DiametroInteriorDesarrolladoMm,
                                      result.AnchoRadialMm)

            Dim measuredData As CorteMeasuredData =
                CreateMeasuredData(flatDVGeometry.InnerHoleDiameterMm,
                                   flatDVGeometry.OpeningAngleTotalDeg,
                                   input,
                                   result,
                                   "DVBSplineCurves2d/DVLines2d")

            Return New DevelopmentMeasurementResult() With {
                .MeasurementView = measurementView,
                .MeasurementViewState = selectedView.OriginalState,
                .Data = measuredData
            }
        End Function

        Private Function CreateMeasuredDataFromManual(manualMeasurement As ManualCorteMeasurement,
                                                      input As EspiraCalculationInput,
                                                      result As EspiraCalculationResult) As CorteMeasuredData
            _log.Write(String.Empty, "MEASURE", "MANUAL", "ON")
            _log.Write("InnerHoleDiameterMm=" & FormatNumber(manualMeasurement.InnerHoleDiameterMm),
                       "MEASURE", "MANUAL")
            _log.Write("OpeningAngleTotalDeg=" & FormatNumber(manualMeasurement.OpeningAngleTotalDeg),
                       "MEASURE", "MANUAL")

            ValidateInnerDiameter(manualMeasurement.InnerHoleDiameterMm, result.AnchoRadialMm)
            ValidateOpeningAngle(manualMeasurement.OpeningAngleTotalDeg)

            Return CreateMeasuredData(manualMeasurement.InnerHoleDiameterMm,
                                      manualMeasurement.OpeningAngleTotalDeg,
                                      input,
                                      result)
        End Function

        Private Function CreateMeasuredData(innerHoleDiameterMm As Double,
                                            openingAngleDeg As Double,
                                            input As EspiraCalculationInput,
                                            result As EspiraCalculationResult,
                                            Optional source As String = Nothing) As CorteMeasuredData
            Dim measuredData As New CorteMeasuredData() With {
                .InnerHoleDiameterMm = innerHoleDiameterMm,
                .InnerHoleRadiusMm = innerHoleDiameterMm / 2.0R,
                .OpeningAngleTotalDeg = openingAngleDeg,
                .OpeningAngleHalfDeg = openingAngleDeg / 2.0R,
                .OpeningAngleHalfRad = (openingAngleDeg / 2.0R) * Math.PI / 180.0R,
                .RadialWidthMm = result.AnchoRadialMm,
                .ThicknessMm = input.EspesorChapaMm
            }
            measuredData.OuterRadiusMm = measuredData.InnerHoleRadiusMm + measuredData.RadialWidthMm

            If Not String.IsNullOrWhiteSpace(source) Then
                _log.Write(source, "CORTE_DATA", "SOURCE")
            End If

            _log.Write("InnerHoleDiameterMm=" & FormatNumber(measuredData.InnerHoleDiameterMm),
                       "CORTE_DATA", "MEASURED")
            _log.Write("InnerHoleRadiusMm=" & FormatNumber(measuredData.InnerHoleRadiusMm),
                       "CORTE_DATA", "CALC")
            _log.Write("RadialWidthMm=" & FormatNumber(measuredData.RadialWidthMm),
                       "CORTE_DATA", "CALC")
            _log.Write("OuterRadiusMm=" & FormatNumber(measuredData.OuterRadiusMm),
                       "CORTE_DATA", "CALC")
            _log.Write("OpeningAngleTotalDeg=" & FormatNumber(measuredData.OpeningAngleTotalDeg),
                       "CORTE_DATA", "MEASURED")
            _log.Write("OpeningAngleHalfDeg=" & FormatNumber(measuredData.OpeningAngleHalfDeg),
                       "CORTE_DATA", "CALC")
            _log.Write("ThicknessMm=" & FormatNumber(measuredData.ThicknessMm),
                       "CORTE_DATA", "CALC")

            Return measuredData
        End Function

        Private Function PrepareDevelopmentMeasurementView(dftDoc As SolidEdgeDraft.DraftDocument,
                                                           generatedEspiraParPath As String,
                                                           expectedRadialWidthMm As Double,
                                                           application As SolidEdgeFramework.Application) As ViewCandidate
            _log.Write(String.Empty, "MEASURE_VIEW", "AUDIT", "START")

            Dim candidates As New List(Of ViewCandidate)()
            Dim sheets As SolidEdgeDraft.Sheets = CType(dftDoc.Sheets, SolidEdgeDraft.Sheets)

            For sheetIndex As Integer = 1 To sheets.Count
                Dim sheet As SolidEdgeDraft.Sheet = CType(sheets.Item(sheetIndex), SolidEdgeDraft.Sheet)
                Dim drawingViews As SolidEdgeDraft.DrawingViews =
                    CType(sheet.DrawingViews, SolidEdgeDraft.DrawingViews)
                Dim sheetName As String = SafeSheetName(sheet, sheetIndex)

                For viewIndex As Integer = 1 To drawingViews.Count
                    Dim drawingView As SolidEdgeDraft.DrawingView =
                        CType(drawingViews.Item(viewIndex), SolidEdgeDraft.DrawingView)
                    Dim info As ViewCandidate = BuildViewCandidate(sheet, drawingView, sheetName, viewIndex)

                    _log.Write("Sheet=" & info.SheetName &
                               " View=" & info.ViewName &
                               " Range=" & FormatRange(info.MinX, info.MinY, info.MaxX, info.MaxY) &
                               " Center=(" & FormatNumber(info.CenterX) & "," & FormatNumber(info.CenterY) & ")" &
                               " Scale=" & FormatNumber(info.Scale) &
                               " Model=" & info.ModelPath &
                               " Size=(" & FormatNumber(info.Width) & "," & FormatNumber(info.Height) & ")",
                               "MEASURE_VIEW", "AUDIT")

                    If IsSamePath(info.ModelPath, generatedEspiraParPath) Then
                        Dim audit As MeasurementGeometryData =
                            AuditDrawingViewGeometryFull(info.DrawingView,
                                                         info.Sheet,
                                                         expectedRadialWidthMm,
                                                         False)
                        info.GeometryScore = CalculateGeometryScore(audit)
                        info.GeometryLines = audit.Lines.Count
                        info.GeometryArcs = audit.Arcs.Count
                        info.GeometryCircles = audit.Circles.Count
                        info.GeometryPoints = audit.ValidPoints.Count
                        info.GeometrySplines = CountDvSplines(info.DrawingView)

                        _log.Write("View=" & info.ViewName &
                                   " Score=" & FormatNumber(info.GeometryScore) &
                                   " Solo diagnóstico; no se usa para seleccionar" &
                                   " Lines=" & info.GeometryLines.ToString(CultureInfo.InvariantCulture) &
                                   " Arcs=" & info.GeometryArcs.ToString(CultureInfo.InvariantCulture) &
                                   " Circles=" & info.GeometryCircles.ToString(CultureInfo.InvariantCulture) &
                                   " Splines=" & info.GeometrySplines.ToString(CultureInfo.InvariantCulture) &
                                   " Points=" & info.GeometryPoints.ToString(CultureInfo.InvariantCulture),
                                   "MEASURE_VIEW", "GEOM_SCORE", "INFO")
                        candidates.Add(info)
                    End If
                Next
            Next

            _log.Write(String.Empty, "MEASURE_VIEW", "AUDIT", "END")

            If candidates.Count = 0 Then
                _log.Write("No se ha podido localizar la vista de desarrollo para medición",
                           "MEASURE_VIEW", "ERROR")
                Throw New InvalidOperationException("No se ha podido localizar la vista de desarrollo para medición.")
            End If

            Dim selectedDrawingView As SolidEdgeDraft.DrawingView =
                SelectFlatDevelopmentViewFromTemplate(dftDoc,
                                                      generatedEspiraParPath,
                                                      Sub(message As String) _log.Write(message))
            Dim selected As ViewCandidate =
                candidates.FirstOrDefault(Function(candidate) IsSameDrawingView(candidate.DrawingView, selectedDrawingView))

            If selected Is Nothing Then
                _log.Write("Selección por posición de plantilla fallida; intentando heurística geométrica",
                           "MEASURE_VIEW", "FLAT_SELECTED", "FALLBACK")
                selected = SelectFlatDevelopmentViewByGeometry(candidates,
                                                               Sub(message As String) _log.Write(message))
            End If

            If selected Is Nothing Then
                _log.Write("No se ha podido localizar la vista flat/desarrollada del PAR principal",
                           "MEASURE_VIEW", "FLAT_SELECTED", "ERROR")
                FailMeasurement("No se ha podido localizar la vista flat/desarrollada del PAR principal.")
            ElseIf selected.GeometryScore <= 0.0R Then
                _log.Write("La vista flat no devuelve geometría fiable por API",
                           "MEASURE_VIEW", "FLAT_GEOM", "WARN")
            End If

            _log.Write("Sheet=" & selected.SheetName &
                       " View=" & selected.ViewName &
                       " Range=" & FormatRange(selected.MinX, selected.MinY, selected.MaxX, selected.MaxY) &
                       " Scale=" & FormatNumber(selected.Scale),
                       "MEASURE_VIEW", "SELECTED")

            selected.OriginalState = CaptureMeasurementViewState(selected.DrawingView, selected.ViewName)
            ScaleAndMoveMeasurementView(selected.DrawingView, selected.Sheet, selected.ViewName, dftDoc, application)
            _log.Write("View=" & selected.ViewName & " Role=MeasurementDevelopmentView",
                       "MEASURE_VIEW", "MARK")

            Return selected
        End Function

        Public Sub RestoreMeasurementView(measurementResult As DevelopmentMeasurementResult,
                                          application As SolidEdgeFramework.Application)
            If measurementResult Is Nothing OrElse
               measurementResult.MeasurementView Is Nothing OrElse
               measurementResult.MeasurementViewState Is Nothing Then
                Return
            End If

            Dim state As MeasurementViewState = measurementResult.MeasurementViewState
            Dim drawingView As SolidEdgeDraft.DrawingView = measurementResult.MeasurementView

            _log.Write("View=" & state.ViewName &
                       " OldScale=" & FormatNumber(state.Scale) &
                       " OldCenter=(" & FormatNumber(state.CenterX) & "," & FormatNumber(state.CenterY) & ")",
                       "MEASURE_VIEW", "RESTORE", "TRY")

            drawingView.ScaleFactor = state.Scale
            drawingView.SetOrigin(state.OriginX, state.OriginY)

            Try
                drawingView.Update()
                drawingView.ForceUpdate()
            Catch ex As Exception
                _log.Write("View=" & state.ViewName & " Message=" & ex.Message,
                           "MEASURE_VIEW", "RESTORE", "WARN")
            End Try

            If application IsNot Nothing Then
                application.DoIdle()
            End If

            _log.Write(String.Empty, "MEASURE_VIEW", "RESTORE", "OK")
        End Sub

        Private Shared Function CaptureMeasurementViewState(drawingView As SolidEdgeDraft.DrawingView,
                                                            viewName As String) As MeasurementViewState
            Dim minX As Double
            Dim minY As Double
            Dim maxX As Double
            Dim maxY As Double
            Dim originX As Double
            Dim originY As Double

            drawingView.Range(minX, minY, maxX, maxY)
            drawingView.GetOrigin(originX, originY)

            Return New MeasurementViewState() With {
                .ViewName = viewName,
                .Scale = drawingView.ScaleFactor,
                .CenterX = (minX + maxX) / 2.0R,
                .CenterY = (minY + maxY) / 2.0R,
                .OriginX = originX,
                .OriginY = originY,
                .MinX = minX,
                .MinY = minY,
                .MaxX = maxX,
                .MaxY = maxY
            }
        End Function

        Private Sub ScaleAndMoveMeasurementView(drawingView As SolidEdgeDraft.DrawingView,
                                                sheet As SolidEdgeDraft.Sheet,
                                                viewName As String,
                                                dftDoc As SolidEdgeDraft.DraftDocument,
                                                application As SolidEdgeFramework.Application)
            Dim oldScale As Double = drawingView.ScaleFactor

            _log.Write("View=" & viewName &
                       " OldScale=" & FormatNumber(oldScale) &
                       " NewScale=1.0",
                       "MEASURE_VIEW", "SCALE", "TRY")
            drawingView.ScaleFactor = 1.0R
            RefreshMeasurementView(drawingView, dftDoc, application)
            _log.Write("NewScale=1.0", "MEASURE_VIEW", "SCALE", "OK")

            Dim minX As Double
            Dim minY As Double
            Dim maxX As Double
            Dim maxY As Double
            drawingView.Range(minX, minY, maxX, maxY)
            _log.Write("Range=" & FormatRange(minX, minY, maxX, maxY),
                       "MEASURE_VIEW", "RANGE_AFTER_SCALE")

            Dim sheetWidth As Double = GetSheetWidth(sheet)
            Dim targetXMin As Double = sheetWidth + MeasurementMarginM
            Dim dx As Double = targetXMin + MeasurementOutsideClearanceM - minX
            Dim oldOriginX As Double
            Dim oldOriginY As Double
            drawingView.GetOrigin(oldOriginX, oldOriginY)

            _log.Write("CurrentXMin=" & FormatNumber(minX) &
                       " TargetXMin=" & FormatNumber(targetXMin) &
                       " Dx=" & FormatNumber(dx),
                       "MEASURE_VIEW", "MOVE_OUTSIDE_A4", "TRY")

            drawingView.SetOrigin(oldOriginX + dx, oldOriginY)
            RefreshMeasurementView(drawingView, dftDoc, application)
            _log.Write(String.Empty, "MEASURE_VIEW", "MOVE_OUTSIDE_A4", "OK")
            _log.Write(String.Empty, "MEASURE_VIEW", "UPDATE", "OK")

            drawingView.Range(minX, minY, maxX, maxY)
            _log.Write("Range=" & FormatRange(minX, minY, maxX, maxY),
                       "MEASURE_VIEW", "RANGE_AFTER_MOVE")

            If minX > targetXMin Then
                _log.Write("XMin=" & FormatNumber(minX) &
                           " SheetWidth=" & FormatNumber(sheetWidth),
                           "MEASURE_VIEW", "OUTSIDE_A4", "OK")
            Else
                _log.Write("La vista auxiliar sigue invadiendo el A4",
                           "MEASURE_VIEW", "OUTSIDE_A4", "ERROR")
                Throw New InvalidOperationException("La vista auxiliar de medición sigue invadiendo el A4.")
            End If
        End Sub

        Private Sub RefreshMeasurementView(drawingView As SolidEdgeDraft.DrawingView,
                                           dftDoc As SolidEdgeDraft.DraftDocument,
                                           application As SolidEdgeFramework.Application)
            Try
                _log.Write("Method=DrawingView.Update", "MEASURE_VIEW", "UPDATE", "TRY")
                drawingView.Update()
                _log.Write("Method=DrawingView.Update", "MEASURE_VIEW", "UPDATE", "OK")
            Catch ex As Exception
                _log.Write("Method=DrawingView.Update Message=" & ex.Message,
                           "MEASURE_VIEW", "UPDATE", "WARN")
            End Try

            Try
                _log.Write("Method=DrawingView.ForceUpdate", "MEASURE_VIEW", "UPDATE", "TRY")
                drawingView.ForceUpdate()
                _log.Write("Method=DrawingView.ForceUpdate", "MEASURE_VIEW", "UPDATE", "OK")
            Catch ex As Exception
                _log.Write("Method=DrawingView.ForceUpdate Message=" & ex.Message,
                           "MEASURE_VIEW", "UPDATE", "WARN")
            End Try

            If application IsNot Nothing Then
                Try
                    _log.Write("Method=Application.DoIdle", "MEASURE_VIEW", "UPDATE", "TRY")
                    application.DoIdle()
                    _log.Write("Method=Application.DoIdle", "MEASURE_VIEW", "UPDATE", "OK")
                Catch ex As Exception
                    _log.Write("Method=Application.DoIdle Message=" & ex.Message,
                               "MEASURE_VIEW", "UPDATE", "WARN")
                End Try
            End If

            Try
                _log.Write("Method=DraftDocument.Update", "MEASURE_VIEW", "UPDATE", "TRY")
                InvokeComMethod(dftDoc, "Update")
                _log.Write("Method=DraftDocument.Update", "MEASURE_VIEW", "UPDATE", "OK")
            Catch ex As Exception
                _log.Write("Method=DraftDocument.Update Message=" & ex.Message,
                           "MEASURE_VIEW", "UPDATE", "WARN")
            End Try
        End Sub

        Private Function ExtractGeometry(selectedView As ViewCandidate,
                                         expectedRadialWidthMm As Double) As MeasurementGeometryData
            Dim data As MeasurementGeometryData =
                AuditDrawingViewGeometryFull(selectedView.DrawingView,
                                             selectedView.Sheet,
                                             expectedRadialWidthMm,
                                             True)

            _log.Write("Lines=" & data.Lines.Count.ToString(CultureInfo.InvariantCulture) &
                       " Arcs=" & data.Arcs.Count.ToString(CultureInfo.InvariantCulture) &
                       " Circles=" & data.Circles.Count.ToString(CultureInfo.InvariantCulture) &
                       " Points=" & data.Points.Count.ToString(CultureInfo.InvariantCulture),
                       "MEASURE_GEOM", "END")

            Return data
        End Function

        Private Function AuditDrawingViewGeometryFull(measurementView As SolidEdgeDraft.DrawingView,
                                                      sheet As SolidEdgeDraft.Sheet,
                                                      expectedRadialWidthMm As Double,
                                                      logDetails As Boolean) As MeasurementGeometryData
            Dim data As New MeasurementGeometryData() With {
                .DrawingView = measurementView,
                .Sheet = sheet,
                .ExpectedRadialWidthMm = expectedRadialWidthMm
            }

            If logDetails Then
                _log.Write("View=" & SafeDrawingViewName(measurementView), "MEASURE_GEOM", "START")
            End If

            TryAuditSource("DVLines2d", Sub() ExtractLines(measurementView, data, "DVLines2d", logDetails))
            TryAuditSource("DVArcs2d", Sub() ExtractArcs(measurementView, data, "DVArcs2d", logDetails))
            TryAuditSource("DVCircles2d", Sub() ExtractCircles(measurementView, data, "DVCircles2d", logDetails))
            TryAuditSource("DVPoints2d", Sub() ExtractPoints(measurementView, data, "DVPoints2d", logDetails))
            TryAuditSource("GraphicMembers", Sub() ExtractGraphicMembersDisplayData(measurementView, data, logDetails))

            Dim isReliable As Boolean =
                data.Lines.Count > 0 AndAlso
                (data.Circles.Count > 0 OrElse data.Arcs.Count > 0 OrElse data.ValidPoints.Count >= 2)
            _log.Write("Lines=" & data.Lines.Count.ToString(CultureInfo.InvariantCulture) &
                       " Arcs=" & data.Arcs.Count.ToString(CultureInfo.InvariantCulture) &
                       " Circles=" & data.Circles.Count.ToString(CultureInfo.InvariantCulture) &
                       " Points=" & data.ValidPoints.Count.ToString(CultureInfo.InvariantCulture) &
                       " IsReliable=" & isReliable.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SUMMARY")

            Return data
        End Function

        Private Sub TryAuditSource(source As String, action As Action)
            _log.Write("Source=" & source, "GEOM_AUDIT", "SOURCE", "TRY")

            Try
                action()
                _log.Write("Source=" & source, "GEOM_AUDIT", "SOURCE", "OK")
            Catch ex As Exception
                _log.Write("Source=" & source & " Message=" & ex.Message,
                           "GEOM_AUDIT", "SOURCE", "ERROR")
            End Try
        End Sub

        Private Sub ExtractLines(measurementView As SolidEdgeDraft.DrawingView,
                                 data As MeasurementGeometryData,
                                 source As String,
                                 logDetails As Boolean)
            Dim lines As SolidEdgeDraft.DVLines2d =
                CType(measurementView.DVLines2d, SolidEdgeDraft.DVLines2d)

            _log.Write("Source=" & source &
                       " Count=" & lines.Count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")

            For index As Integer = 1 To lines.Count
                Dim line As SolidEdgeDraft.DVLine2d = CType(lines.Item(index), SolidEdgeDraft.DVLine2d)
                Dim startViewX As Double
                Dim startViewY As Double
                Dim endViewX As Double
                Dim endViewY As Double
                line.GetStartPoint(startViewX, startViewY)
                line.GetEndPoint(endViewX, endViewY)
                Dim startPoint As SheetPoint = ViewPointToSheetPoint(measurementView, startViewX, startViewY)
                Dim endPoint As SheetPoint = ViewPointToSheetPoint(measurementView, endViewX, endViewY)
                Dim lengthMm As Double = DistanceMm(startPoint, endPoint)
                Dim angleDeg As Double = CalculateAngleDeg(startPoint, endPoint)

                If lengthMm < MinimumValidLineLengthMm Then
                    _log.Write("Source=" & source &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Motivo=Longitud cero LengthMm=" & FormatNumber(lengthMm),
                               "GEOM_AUDIT", "LINE", "REJECT")
                    Continue For
                End If

                AddMeasuredLine(data, source, index, startPoint, endPoint, line)

                If logDetails Then
                    _log.Write("Source=" & source &
                           " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " P1View=(" & FormatNumber(startViewX) & "," & FormatNumber(startViewY) & ")" &
                           " P2View=(" & FormatNumber(endViewX) & "," & FormatNumber(endViewY) & ")" &
                           " P1Sheet=" & FormatPoint(startPoint) &
                           " P2Sheet=" & FormatPoint(endPoint) &
                           " LengthMm=" & FormatNumber(lengthMm) &
                           " AngleDeg=" & FormatNumber(angleDeg),
                           "GEOM_AUDIT", "LINE")
                End If
            Next
        End Sub

        Private Sub ExtractArcs(measurementView As SolidEdgeDraft.DrawingView,
                                data As MeasurementGeometryData,
                                source As String,
                                logDetails As Boolean)
            Dim arcs As SolidEdgeDraft.DVArcs2d =
                CType(measurementView.DVArcs2d, SolidEdgeDraft.DVArcs2d)

            _log.Write("Source=" & source &
                       " Count=" & arcs.Count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")

            For index As Integer = 1 To arcs.Count
                Dim arc As SolidEdgeDraft.DVArc2d = CType(arcs.Item(index), SolidEdgeDraft.DVArc2d)
                Dim centerViewX As Double
                Dim centerViewY As Double
                arc.GetCenterPoint(centerViewX, centerViewY)
                Dim center As SheetPoint = ViewPointToSheetPoint(measurementView, centerViewX, centerViewY)
                Dim radiusMm As Double = CDbl(arc.Radius) * 1000.0R
                Dim startAngleDeg As Double = CDbl(arc.StartAngle) * 180.0R / Math.PI
                Dim endAngleDeg As Double = (CDbl(arc.StartAngle) + CDbl(arc.SweepAngle)) * 180.0R / Math.PI

                If radiusMm <= 0.1R Then
                    Continue For
                End If

                data.Arcs.Add(New MeasuredArc() With {
                    .Index = index,
                    .ArcObject = arc,
                    .CenterPoint = center,
                    .RadiusMm = radiusMm,
                    .StartAngleDeg = startAngleDeg,
                    .EndAngleDeg = endAngleDeg
                })
                data.Points.Add(center)

                If logDetails Then
                    _log.Write("Source=" & source &
                           " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " CenterView=(" & FormatNumber(centerViewX) & "," & FormatNumber(centerViewY) & ")" &
                           " CenterSheet=" & FormatPoint(center) &
                           " RadiusMm=" & FormatNumber(radiusMm) &
                           " StartAngleDeg=" & FormatNumber(startAngleDeg) &
                           " EndAngleDeg=" & FormatNumber(endAngleDeg),
                           "GEOM_AUDIT", "ARC")
                End If
            Next
        End Sub

        Private Sub ExtractCircles(measurementView As SolidEdgeDraft.DrawingView,
                                   data As MeasurementGeometryData,
                                   source As String,
                                   logDetails As Boolean)
            Dim circles As SolidEdgeDraft.DVCircles2d =
                CType(measurementView.DVCircles2d, SolidEdgeDraft.DVCircles2d)

            _log.Write("Source=" & source &
                       " Count=" & circles.Count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")

            For index As Integer = 1 To circles.Count
                Dim circle As SolidEdgeDraft.DVCircle2d =
                    CType(circles.Item(index), SolidEdgeDraft.DVCircle2d)
                Dim centerViewX As Double
                Dim centerViewY As Double
                circle.GetCenterPoint(centerViewX, centerViewY)
                Dim center As SheetPoint = ViewPointToSheetPoint(measurementView, centerViewX, centerViewY)
                Dim radiusMm As Double = CDbl(circle.Radius) * 1000.0R

                If radiusMm <= 0.1R Then
                    Continue For
                End If

                data.Circles.Add(New MeasuredCircle() With {
                    .Index = index,
                    .CircleObject = circle,
                    .CenterPoint = center,
                    .RadiusMm = radiusMm
                })
                data.Points.Add(center)

                If logDetails Then
                    _log.Write("Source=" & source &
                           " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " CenterView=(" & FormatNumber(centerViewX) & "," & FormatNumber(centerViewY) & ")" &
                           " CenterSheet=" & FormatPoint(center) &
                           " RadiusMm=" & FormatNumber(radiusMm),
                           "GEOM_AUDIT", "CIRCLE")
                End If
            Next
        End Sub

        Private Sub ExtractPoints(measurementView As SolidEdgeDraft.DrawingView,
                                  data As MeasurementGeometryData,
                                  source As String,
                                  logDetails As Boolean)
            Dim points As SolidEdgeDraft.DVPoints2d =
                CType(measurementView.DVPoints2d, SolidEdgeDraft.DVPoints2d)

            _log.Write("Source=" & source &
                       " Count=" & points.Count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")

            For index As Integer = 1 To points.Count
                Dim point As SolidEdgeDraft.DVPoint2d =
                    CType(points.Item(index), SolidEdgeDraft.DVPoint2d)
                Dim viewX As Double
                Dim viewY As Double
                point.GetPoint(viewX, viewY)
                Dim sheetPoint As SheetPoint = ViewPointToSheetPoint(measurementView, viewX, viewY)
                data.Points.Add(sheetPoint)
                data.ValidPoints.Add(sheetPoint)

                If logDetails Then
                    _log.Write("Source=" & source &
                           " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " View=(" & FormatNumber(viewX) & "," & FormatNumber(viewY) & ")" &
                           " Sheet=" & FormatPoint(sheetPoint),
                           "GEOM_AUDIT", "POINT")
                End If
            Next
        End Sub

        Private Sub ExtractGraphicMembersDisplayData(measurementView As SolidEdgeDraft.DrawingView,
                                                     data As MeasurementGeometryData,
                                                     logDetails As Boolean)
            Dim graphicMembers As SolidEdgeDraft.GraphicMembers =
                CType(measurementView.GraphicMembers, SolidEdgeDraft.GraphicMembers)

            _log.Write("Source=GraphicMembers Count=" &
                       graphicMembers.Count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")
            _log.Write("Source=DisplayData", "GEOM_AUDIT", "SOURCE", "TRY")

            Dim displayDataSuccessCount As Integer = 0
            Dim displayDataErrorCount As Integer = 0

            For index As Integer = 1 To graphicMembers.Count
                Dim graphicMember As Object = graphicMembers.Item(index)
                Dim displayData As Object = Nothing

                Try
                    displayData = InvokeComMethod(graphicMember, "GetDisplayData")
                    displayDataSuccessCount += 1
                Catch ex As Exception
                    displayDataErrorCount += 1
                    _log.Write("Source=DisplayData Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message,
                               "GEOM_AUDIT", "SOURCE", "ERROR")
                    Continue For
                End Try

                If displayData Is Nothing Then
                    Continue For
                End If

                ExtractDisplayDataLines(measurementView, data, displayData, "DisplayData", logDetails)
                ExtractDisplayDataArcs(measurementView, data, displayData, "DisplayData", logDetails)
                ExtractDisplayDataLinestrings(measurementView, data, displayData, "DisplayData", logDetails)
            Next

            If displayDataSuccessCount = 0 AndAlso displayDataErrorCount > 0 Then
                _log.Write("Source=DisplayData Motivo=No accesible en estos GraphicMembers",
                           "GEOM_AUDIT", "SOURCE", "ERROR")
            Else
                _log.Write("Source=DisplayData Count=" &
                           displayDataSuccessCount.ToString(CultureInfo.InvariantCulture),
                           "GEOM_AUDIT", "SOURCE", "OK")
            End If
        End Sub

        Private Sub ExtractDisplayDataLines(measurementView As SolidEdgeDraft.DrawingView,
                                            data As MeasurementGeometryData,
                                            displayData As Object,
                                            source As String,
                                            logDetails As Boolean)
            Dim count As Integer = Convert.ToInt32(InvokeComMethod(displayData, "GetLineCount"), CultureInfo.InvariantCulture)
            _log.Write("Source=" & source & " Count=" & count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")

            For index As Integer = 0 To count - 1
                Dim args As Object() = New Object() {index, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R}
                InvokeComMethod(displayData, "GetLineAtIndex", args)

                Dim startViewX As Double = Convert.ToDouble(args(1), CultureInfo.InvariantCulture)
                Dim startViewY As Double = Convert.ToDouble(args(2), CultureInfo.InvariantCulture)
                Dim endViewX As Double = Convert.ToDouble(args(4), CultureInfo.InvariantCulture)
                Dim endViewY As Double = Convert.ToDouble(args(5), CultureInfo.InvariantCulture)
                Dim startPoint As SheetPoint = ViewPointToSheetPoint(measurementView, startViewX, startViewY)
                Dim endPoint As SheetPoint = ViewPointToSheetPoint(measurementView, endViewX, endViewY)
                Dim lengthMm As Double = DistanceMm(startPoint, endPoint)

                If lengthMm < MinimumValidLineLengthMm Then
                    _log.Write("Source=" & source &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Motivo=Longitud cero LengthMm=" & FormatNumber(lengthMm),
                               "GEOM_AUDIT", "LINE", "REJECT")
                    Continue For
                End If

                AddMeasuredLine(data, source, index, startPoint, endPoint, Nothing)

                If logDetails Then
                    _log.Write("Source=" & source &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " P1View=(" & FormatNumber(startViewX) & "," & FormatNumber(startViewY) & ")" &
                               " P2View=(" & FormatNumber(endViewX) & "," & FormatNumber(endViewY) & ")" &
                               " P1Sheet=" & FormatPoint(startPoint) &
                               " P2Sheet=" & FormatPoint(endPoint) &
                               " LengthMm=" & FormatNumber(lengthMm) &
                               " AngleDeg=" & FormatNumber(CalculateAngleDeg(startPoint, endPoint)),
                               "GEOM_AUDIT", "LINE")
                End If
            Next
        End Sub

        Private Sub ExtractDisplayDataArcs(measurementView As SolidEdgeDraft.DrawingView,
                                           data As MeasurementGeometryData,
                                           displayData As Object,
                                           source As String,
                                           logDetails As Boolean)
            Dim count As Integer = Convert.ToInt32(InvokeComMethod(displayData, "GetArcCount"), CultureInfo.InvariantCulture)
            _log.Write("Source=" & source & ".Arcs Count=" & count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")

            For index As Integer = 0 To count - 1
                Dim args As Object() = New Object() {index, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R}
                InvokeComMethod(displayData, "GetArcAtIndex", args)

                Dim startView As New ViewPoint(Convert.ToDouble(args(1), CultureInfo.InvariantCulture),
                                               Convert.ToDouble(args(2), CultureInfo.InvariantCulture))
                Dim midView As New ViewPoint(Convert.ToDouble(args(4), CultureInfo.InvariantCulture),
                                             Convert.ToDouble(args(5), CultureInfo.InvariantCulture))
                Dim endView As New ViewPoint(Convert.ToDouble(args(7), CultureInfo.InvariantCulture),
                                             Convert.ToDouble(args(8), CultureInfo.InvariantCulture))
                Dim startSheet As SheetPoint = ViewPointToSheetPoint(measurementView, startView.X, startView.Y)
                Dim midSheet As SheetPoint = ViewPointToSheetPoint(measurementView, midView.X, midView.Y)
                Dim endSheet As SheetPoint = ViewPointToSheetPoint(measurementView, endView.X, endView.Y)
                Dim arcData As ComputedArc = ComputeArcFromThreePoints(startSheet, midSheet, endSheet)

                If arcData Is Nothing OrElse arcData.RadiusMm <= 0.1R Then
                    Continue For
                End If

                data.Arcs.Add(New MeasuredArc() With {
                    .Index = index,
                    .ArcObject = Nothing,
                    .CenterPoint = arcData.CenterPoint,
                    .RadiusMm = arcData.RadiusMm,
                    .StartAngleDeg = arcData.StartAngleDeg,
                    .EndAngleDeg = arcData.EndAngleDeg
                })
                data.Points.Add(arcData.CenterPoint)

                If logDetails Then
                    _log.Write("Source=" & source &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " CenterView=(NA,NA)" &
                               " CenterSheet=" & FormatPoint(arcData.CenterPoint) &
                               " RadiusMm=" & FormatNumber(arcData.RadiusMm) &
                               " StartAngleDeg=" & FormatNumber(arcData.StartAngleDeg) &
                               " EndAngleDeg=" & FormatNumber(arcData.EndAngleDeg),
                               "GEOM_AUDIT", "ARC")
                End If
            Next
        End Sub

        Private Sub ExtractDisplayDataLinestrings(measurementView As SolidEdgeDraft.DrawingView,
                                                  data As MeasurementGeometryData,
                                                  displayData As Object,
                                                  source As String,
                                                  logDetails As Boolean)
            Dim count As Integer = Convert.ToInt32(InvokeComMethod(displayData, "GetLinestringCount"), CultureInfo.InvariantCulture)
            _log.Write("Source=" & source & ".Linestrings Count=" & count.ToString(CultureInfo.InvariantCulture),
                       "GEOM_AUDIT", "SOURCE", "OK")

            For index As Integer = 0 To count - 1
                Dim size As Integer =
                    Convert.ToInt32(InvokeComMethod(displayData, "GetLinestringSizeAtIndex", New Object() {index}), CultureInfo.InvariantCulture)
                Dim vertices As Double() = New Double(Math.Max(size * 3 - 1, 0)) {}
                Dim args As Object() = New Object() {index, size, vertices}
                InvokeComMethod(displayData, "GetLinestringAtIndex", args)

                Dim updatedVertices As Double() = ToDoubleArray(args(2))

                If updatedVertices.Length < 6 Then
                    Continue For
                End If

                For pointIndex As Integer = 0 To (updatedVertices.Length \ 3) - 2
                    Dim offset1 As Integer = pointIndex * 3
                    Dim offset2 As Integer = (pointIndex + 1) * 3
                    Dim startViewX As Double = updatedVertices(offset1)
                    Dim startViewY As Double = updatedVertices(offset1 + 1)
                    Dim endViewX As Double = updatedVertices(offset2)
                    Dim endViewY As Double = updatedVertices(offset2 + 1)
                    Dim startPoint As SheetPoint = ViewPointToSheetPoint(measurementView, startViewX, startViewY)
                    Dim endPoint As SheetPoint = ViewPointToSheetPoint(measurementView, endViewX, endViewY)
                    Dim lengthMm As Double = DistanceMm(startPoint, endPoint)

                    If lengthMm < MinimumValidLineLengthMm Then
                        Continue For
                    End If

                    AddMeasuredLine(data, source & ".Linestring", index, startPoint, endPoint, Nothing)

                    If logDetails Then
                        _log.Write("Source=" & source & ".Linestring" &
                                   " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " P1View=(" & FormatNumber(startViewX) & "," & FormatNumber(startViewY) & ")" &
                                   " P2View=(" & FormatNumber(endViewX) & "," & FormatNumber(endViewY) & ")" &
                                   " P1Sheet=" & FormatPoint(startPoint) &
                                   " P2Sheet=" & FormatPoint(endPoint) &
                                   " LengthMm=" & FormatNumber(lengthMm) &
                                   " AngleDeg=" & FormatNumber(CalculateAngleDeg(startPoint, endPoint)),
                                   "GEOM_AUDIT", "LINE")
                    End If
                Next
            Next
        End Sub

        Private Sub AddMeasuredLine(data As MeasurementGeometryData,
                                    source As String,
                                    index As Integer,
                                    startPoint As SheetPoint,
                                    endPoint As SheetPoint,
                                    lineObject As SolidEdgeDraft.DVLine2d)
            data.Lines.Add(New MeasuredLine() With {
                .Index = index,
                .Source = source,
                .LineObject = lineObject,
                .StartPoint = startPoint,
                .EndPoint = endPoint,
                .LengthMm = DistanceMm(startPoint, endPoint),
                .AngleDeg = CalculateAngleDeg(startPoint, endPoint)
            })
            data.Points.Add(startPoint)
            data.Points.Add(endPoint)
            data.ContourPoints.Add(startPoint)
            data.ContourPoints.Add(endPoint)
        End Sub

        Private Function CreateOpeningMeasurementLines(data As MeasurementGeometryData,
                                                       expectedRadialWidthMm As Double) As Double
            Dim openingEdges As List(Of MeasuredLine) =
                SelectOpeningEdges(data, expectedRadialWidthMm)

            If openingEdges.Count <> 2 Then
                FailMeasurement("No se han localizado dos bordes reales de abertura fiables.")
                Return 0.0R
            End If

            Dim lines As SolidEdgeFrameworkSupport.Lines2d =
                CType(data.Sheet.Lines2d, SolidEdgeFrameworkSupport.Lines2d)

            _log.Write("Line=1 From=" & FormatPoint(openingEdges(0).StartPoint) &
                       " To=" & FormatPoint(openingEdges(0).EndPoint),
                       "OPENING", "LINE", "ADD", "TRY")
            lines.AddBy2Points(openingEdges(0).StartPoint.X,
                              openingEdges(0).StartPoint.Y,
                              openingEdges(0).EndPoint.X,
                              openingEdges(0).EndPoint.Y)
            _log.Write("Line=1", "OPENING", "LINE", "ADD", "OK")

            _log.Write("Line=2 From=" & FormatPoint(openingEdges(1).StartPoint) &
                       " To=" & FormatPoint(openingEdges(1).EndPoint),
                       "OPENING", "LINE", "ADD", "TRY")
            lines.AddBy2Points(openingEdges(1).StartPoint.X,
                              openingEdges(1).StartPoint.Y,
                              openingEdges(1).EndPoint.X,
                              openingEdges(1).EndPoint.Y)
            _log.Write("Line=2", "OPENING", "LINE", "ADD", "OK")

            _log.Write(String.Empty, "OPENING", "ANGLE", "CALC", "TRY")
            Dim angleDeg As Double = CalculateUndirectedLineAngleDeg(openingEdges(0), openingEdges(1))

            ValidateOpeningAngle(angleDeg)
            _log.Write("AngleDeg=" & FormatNumber(angleDeg),
                       "OPENING", "ANGLE", "CALC", "OK")

            Return angleDeg
        End Function

        Private Function MeasureInnerHoleDiameterFromDevelopmentView(data As MeasurementGeometryData,
                                                                     expectedRadialWidthMm As Double) As Double
            _log.Write(String.Empty, "INNER_HOLE", "GEOM", "START")

            Dim circleCandidate As MeasuredCircle = SelectSmallestCircle(data.Circles)

            If circleCandidate IsNot Nothing Then
                Dim diameterMm As Double = circleCandidate.RadiusMm * 2.0R
                ValidateInnerDiameter(diameterMm, expectedRadialWidthMm)
                _log.Write("Index=" & circleCandidate.Index.ToString(CultureInfo.InvariantCulture) &
                           " Sheet=" & FormatPoint(circleCandidate.CenterPoint) &
                           " Motivo=Círculo interior de menor radio",
                           "INNER_HOLE", "POINT", "CANDIDATE")
                _log.Write("P1=[CIRCLE] P2=[CIRCLE] DistanceMm=" & FormatNumber(diameterMm),
                           "INNER_HOLE", "PAIR", "SELECTED")
                _log.Write(String.Empty, "INNER_HOLE", "GEOM", "END")
                Return diameterMm
            End If

            Dim arcCandidate As MeasuredArc = SelectSmallestArc(data.Arcs)

            If arcCandidate IsNot Nothing Then
                Dim diameterMm As Double = arcCandidate.RadiusMm * 2.0R
                ValidateInnerDiameter(diameterMm, expectedRadialWidthMm)
                _log.Write("Index=" & arcCandidate.Index.ToString(CultureInfo.InvariantCulture) &
                           " Sheet=" & FormatPoint(arcCandidate.CenterPoint) &
                           " Motivo=Arco interior de menor radio",
                           "INNER_HOLE", "POINT", "CANDIDATE")
                _log.Write("P1=[ARC] P2=[ARC] DistanceMm=" & FormatNumber(diameterMm),
                           "INNER_HOLE", "PAIR", "SELECTED")
                _log.Write(String.Empty, "INNER_HOLE", "GEOM", "END")
                Return diameterMm
            End If

            Dim selectedPair As PointPair = SelectInnerHolePointPair(data, expectedRadialWidthMm)

            If selectedPair Is Nothing Then
                FailMeasurement("No se ha podido medir el diámetro interior en la vista de desarrollo.")
                Return 0.0R
            End If

            _log.Write("P1=" & FormatPoint(selectedPair.Point1) &
                       " P2=" & FormatPoint(selectedPair.Point2) &
                       " DistanceMm=" & FormatNumber(selectedPair.DistanceMm),
                       "INNER_HOLE", "PAIR", "SELECTED")
            _log.Write(String.Empty, "INNER_HOLE", "GEOM", "END")
            Return selectedPair.DistanceMm
        End Function

        Private Shared Function BuildViewCandidate(sheet As SolidEdgeDraft.Sheet,
                                                   drawingView As SolidEdgeDraft.DrawingView,
                                                   sheetName As String,
                                                   viewIndex As Integer) As ViewCandidate
            Dim minX As Double
            Dim minY As Double
            Dim maxX As Double
            Dim maxY As Double
            drawingView.Range(minX, minY, maxX, maxY)

            Return New ViewCandidate() With {
                .Sheet = sheet,
                .DrawingView = drawingView,
                .SheetName = sheetName,
                .ViewName = SafeDrawingViewName(drawingView, viewIndex),
                .ModelPath = SafeDrawingViewModelPath(drawingView),
                .MinX = minX,
                .MinY = minY,
                .MaxX = maxX,
                .MaxY = maxY,
                .Scale = drawingView.ScaleFactor
            }
        End Function

        Private Function SelectFlatDevelopmentViewFromTemplate(dftDoc As SolidEdgeDraft.DraftDocument,
                                                               generatedEspiraParPath As String,
                                                               log As Action(Of String)) As SolidEdgeDraft.DrawingView
            Dim selected As ViewCandidate = Nothing
            Dim bestTemplateScore As Double = Double.MaxValue
            Dim sheets As SolidEdgeDraft.Sheets = CType(dftDoc.Sheets, SolidEdgeDraft.Sheets)

            For sheetIndex As Integer = 1 To sheets.Count
                Dim sheet As SolidEdgeDraft.Sheet = CType(sheets.Item(sheetIndex), SolidEdgeDraft.Sheet)
                Dim drawingViews As SolidEdgeDraft.DrawingViews =
                    CType(sheet.DrawingViews, SolidEdgeDraft.DrawingViews)
                Dim sheetName As String = SafeSheetName(sheet, sheetIndex)

                For viewIndex As Integer = 1 To drawingViews.Count
                    Dim drawingView As SolidEdgeDraft.DrawingView =
                        CType(drawingViews.Item(viewIndex), SolidEdgeDraft.DrawingView)
                    Dim candidate As ViewCandidate = BuildViewCandidate(sheet, drawingView, sheetName, viewIndex)

                    If Not IsFlatTemplateCandidate(candidate, generatedEspiraParPath) Then
                        Continue For
                    End If

                    log.Invoke("[MEASURE_VIEW][FLAT_CANDIDATE] View=" & candidate.ViewName &
                               " Model=" & candidate.ModelPath &
                               " Scale=" & FormatNumber(candidate.Scale) &
                               " Center=(" & FormatNumber(candidate.CenterX) & "," & FormatNumber(candidate.CenterY) & ")" &
                               " Size=(" & FormatNumber(candidate.Width) & "," & FormatNumber(candidate.Height) & ")" &
                               " Reason=TemplatePosition")

                    Dim templateScore As Double = CalculateFlatTemplatePositionScore(candidate)

                    If selected Is Nothing OrElse templateScore < bestTemplateScore Then
                        selected = candidate
                        bestTemplateScore = templateScore
                    End If
                Next
            Next

            If selected Is Nothing Then
                log.Invoke("[MEASURE_VIEW][FLAT_SELECTED][ERROR] No se ha podido localizar la vista flat/desarrollada del PAR principal")
                Return Nothing
            End If

            log.Invoke("[MEASURE_VIEW][FLAT_SELECTED] View=" & selected.ViewName &
                       " Reason=Vista flat/desarrollada de " & Path.GetFileName(generatedEspiraParPath))

            Return selected.DrawingView
        End Function

        Private Function SelectFlatDevelopmentViewByGeometry(candidates As IList(Of ViewCandidate),
                                                           log As Action(Of String)) As ViewCandidate
            If candidates Is Nothing OrElse candidates.Count = 0 Then
                Return Nothing
            End If

            For Each candidate As ViewCandidate In candidates.OrderByDescending(Function(item) CalculateFlatViewSelectionScore(item))
                log.Invoke("[MEASURE_VIEW][FLAT_GEOM_CANDIDATE] View=" & candidate.ViewName &
                           " Score=" & FormatNumber(CalculateFlatViewSelectionScore(candidate)) &
                           " Scale=" & FormatNumber(candidate.Scale) &
                           " Center=(" & FormatNumber(candidate.CenterX) & "," & FormatNumber(candidate.CenterY) & ")" &
                           " Size=(" & FormatNumber(candidate.Width) & "," & FormatNumber(candidate.Height) & ")" &
                           " Splines=" & candidate.GeometrySplines.ToString(CultureInfo.InvariantCulture) &
                           " Arcs=" & candidate.GeometryArcs.ToString(CultureInfo.InvariantCulture) &
                           " Lines=" & candidate.GeometryLines.ToString(CultureInfo.InvariantCulture))
            Next

            Dim bestCandidate As ViewCandidate =
                candidates.Where(Function(candidate) IsLikelyFlatDevelopmentView(candidate)).
                           OrderByDescending(Function(candidate) CalculateFlatViewSelectionScore(candidate)).
                           FirstOrDefault()

            If bestCandidate Is Nothing Then
                bestCandidate = candidates.OrderByDescending(Function(candidate) CalculateFlatViewSelectionScore(candidate)).
                                         FirstOrDefault()
            End If

            If bestCandidate IsNot Nothing Then
                log.Invoke("[MEASURE_VIEW][FLAT_SELECTED] View=" & bestCandidate.ViewName &
                           " Reason=Heurística geométrica (splines/arcos/posición fuera de A4)" &
                           " Score=" & FormatNumber(CalculateFlatViewSelectionScore(bestCandidate)))
            End If

            Return bestCandidate
        End Function

        Private Shared Function IsLikelyFlatDevelopmentView(candidate As ViewCandidate) As Boolean
            If candidate Is Nothing Then
                Return False
            End If

            If candidate.GeometrySplines >= 2 Then
                Return True
            End If

            If candidate.GeometryArcs >= 2 AndAlso candidate.GeometryLines >= 2 Then
                Return True
            End If

            If candidate.MinX > 0.29R OrElse candidate.CenterX > 0.29R Then
                Return candidate.GeometrySplines > 0 OrElse
                       candidate.GeometryArcs > 0 OrElse
                       candidate.GeometryLines >= 2
            End If

            Return False
        End Function

        Private Shared Function CalculateFlatViewSelectionScore(candidate As ViewCandidate) As Double
            If candidate Is Nothing Then
                Return 0.0R
            End If

            Dim score As Double = candidate.GeometryScore
            score += candidate.GeometrySplines * 25.0R
            score += candidate.GeometryArcs * 8.0R
            score += candidate.GeometryLines * 2.0R

            If candidate.MinX > 0.29R OrElse candidate.CenterX > 0.29R Then
                score += 60.0R
            End If

            If Math.Abs(candidate.Scale - 0.2R) <= 0.08R Then
                score += 25.0R
            End If

            If Math.Abs(candidate.Scale - 0.4R) <= 0.05R AndAlso candidate.CenterX < 0.25R Then
                score -= 120.0R
            End If

            Return score
        End Function

        Private Shared Function CountDvSplines(drawingView As SolidEdgeDraft.DrawingView) As Integer
            If drawingView Is Nothing Then
                Return 0
            End If

            Try
                Dim splines As SolidEdgeDraft.DVBSplineCurves2d =
                    CType(drawingView.DVBSplineCurves2d, SolidEdgeDraft.DVBSplineCurves2d)
                Return splines.Count
            Catch ex As Exception
                Return 0
            End Try
        End Function

        Private Shared Function IsFlatTemplateCandidate(candidate As ViewCandidate,
                                                       generatedEspiraParPath As String) As Boolean
            If candidate Is Nothing Then
                Return False
            End If

            Return IsSamePath(candidate.ModelPath, generatedEspiraParPath) AndAlso
                   candidate.Scale >= 0.12R AndAlso
                   candidate.Scale <= 0.28R AndAlso
                   candidate.CenterX > 0.29R AndAlso
                   candidate.CenterY > 0.15R
        End Function

        Private Shared Function CalculateFlatTemplatePositionScore(candidate As ViewCandidate) As Double
            Const expectedScale As Double = 0.2R
            Const expectedCenterX As Double = 0.451R
            Const expectedCenterY As Double = 0.423R
            Const expectedWidth As Double = 0.263R
            Const expectedHeight As Double = 0.261R

            Return Math.Abs(candidate.Scale - expectedScale) * 10.0R +
                   Math.Abs(candidate.CenterX - expectedCenterX) +
                   Math.Abs(candidate.CenterY - expectedCenterY) +
                   Math.Abs(candidate.Width - expectedWidth) +
                   Math.Abs(candidate.Height - expectedHeight) +
                   Math.Abs(candidate.Width - candidate.Height)
        End Function

        Private Function ExtractFlatViewArcGeometry(flatView As SolidEdgeDraft.DrawingView,
                                                    log As Action(Of String)) As FlatArcGeometryResult
            Dim sheet As SolidEdgeDraft.Sheet = CType(flatView.Sheet, SolidEdgeDraft.Sheet)
            Return ExtractFlatViewArcsFromSheetAndGraphics(sheet, flatView, log)
        End Function

        Private Function ExtractFlatViewArcsFromSheetAndGraphics(sheet As SolidEdgeDraft.Sheet,
                                                                 flatView As SolidEdgeDraft.DrawingView,
                                                                 log As Action(Of String)) As FlatArcGeometryResult
            Dim result As New FlatArcGeometryResult()
            Dim viewName As String = SafeDrawingViewName(flatView)
            Dim flatRange As FlatViewRange = GetFlatViewRange(flatView)

            log.Invoke("[FLAT_ARC][AUDIT][START] View=" & viewName)
            AuditFlatSupportGeometry(flatView, log)
            AuditSheetSupportGeometry(sheet, log)

            Try
                log.Invoke("[FLAT_ARC][SOURCE][TRY] Source=DVArcs2d")
                Dim arcs As SolidEdgeDraft.DVArcs2d =
                    CType(flatView.DVArcs2d, SolidEdgeDraft.DVArcs2d)

                For index As Integer = 1 To arcs.Count
                    Try
                        Dim arc As SolidEdgeDraft.DVArc2d =
                            CType(arcs.Item(index), SolidEdgeDraft.DVArc2d)
                        Dim arcInfo As FlatArcInfo = CreateFlatArcInfo(flatView, arc, index, "DVArc2d")
                        arcInfo.IsInsideFlatRange = IsArcInsideFlatRange(arcInfo, flatRange)
                        result.Arcs.Add(arcInfo)

                        log.Invoke("[FLAT_ARC][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Source=DVArc2d" &
                                   " CenterView=(" & FormatNumber(arcInfo.CenterViewX) & "," & FormatNumber(arcInfo.CenterViewY) & ")" &
                                   " CenterSheet=(" & FormatNumber(arcInfo.CenterSheetX) & "," & FormatNumber(arcInfo.CenterSheetY) & ")" &
                                   " RadiusMm=" & FormatNumber(arcInfo.RadiusMm) &
                                   " StartAngleDeg=" & FormatNumber(arcInfo.StartAngleDeg) &
                                   " EndAngleDeg=" & FormatNumber(arcInfo.EndAngleDeg) &
                                   " StartSheet=(" & FormatNumber(arcInfo.StartSheetX) & "," & FormatNumber(arcInfo.StartSheetY) & ")" &
                                   " EndSheet=(" & FormatNumber(arcInfo.EndSheetX) & "," & FormatNumber(arcInfo.EndSheetY) & ")")
                    Catch ex As Exception
                        log.Invoke("[FLAT_ARC][ITEM][ERROR] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                    End Try
                Next
                log.Invoke("[FLAT_ARC][SOURCE][END] Source=DVArcs2d Count=" & arcs.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[FLAT_ARC][ERROR] Message=" & ex.Message)
                log.Invoke("[FLAT_ARC][SOURCE][END] Source=DVArcs2d Count=0")
            End Try

            ExtractFlatSheetArcGeometry(sheet, flatRange, result, log)
            ExtractFlatGraphicMemberArcGeometry(flatView, flatRange, result, log)
            ExtractFlatDisplayDataArcGeometry(flatView, flatRange, result, log)

            log.Invoke("[FLAT_ARC][AUDIT][END] Count=" & result.Arcs.Count.ToString(CultureInfo.InvariantCulture))

            If Not String.IsNullOrWhiteSpace(result.FailureReason) Then
                Return result
            End If

            If result.Arcs.Count < 2 Then
                log.Invoke("[FLAT_ARC][ERROR] No se han encontrado arcos reales suficientes en ninguna fuente")
                log.Invoke("[FLAT_ARC][ERROR] No hay arcos suficientes en la vista flat")
                result.IsReliable = False
                result.FailureReason = "No hay arcos suficientes en la vista flat."
                Return result
            End If

            If Not SelectInnerAndOuterFlatArcs(result, log) Then
                Return result
            End If

            result.InnerDiameterMm = result.InnerArc.RadiusMm * 2.0R
            log.Invoke("[INNER_HOLE][ARC_SELECTED] Source=" & result.InnerArc.Source &
                       " Index=" & result.InnerArc.Index.ToString(CultureInfo.InvariantCulture) &
                       " RadiusMm=" & FormatNumber(result.InnerArc.RadiusMm))
            log.Invoke("[INNER_HOLE][DIAMETER][CALC] DiameterMm=" & FormatNumber(result.InnerDiameterMm))

            Dim pairing As FlatOpeningPairing = SelectOpeningEndpointPairing(result.InnerArc, result.OuterArc, log)
            If pairing Is Nothing Then
                result.IsReliable = False
                result.FailureReason = "No se han podido emparejar los extremos de los arcos flat."
                Return result
            End If

            log.Invoke("[OPENING][POINTS] Line1Inner=" & FormatPoint(pairing.Line1Inner) &
                       " Line1Outer=" & FormatPoint(pairing.Line1Outer) &
                       " Line2Inner=" & FormatPoint(pairing.Line2Inner) &
                       " Line2Outer=" & FormatPoint(pairing.Line2Outer))

            If Not AddOpeningAuxiliaryLines(flatView, pairing, result, log) Then
                Return result
            End If

            result.OpeningAngleDeg = CalculateOpeningAngleFromPairing(pairing)
            log.Invoke("[OPENING][ANGLE][CALC] AngleDeg=" & FormatNumber(result.OpeningAngleDeg))

            If Not IsOpeningAngleWithinTolerance(result.OpeningAngleDeg) Then
                log.Invoke("[OPENING][ANGLE][ERROR] AngleDeg=" & FormatNumber(result.OpeningAngleDeg) &
                           " Motivo=Fuera de rango razonable")
                result.IsReliable = False
                result.FailureReason = "Ángulo de apertura medido por DVArc2d fuera de rango razonable."
                Return result
            End If

            result.IsReliable = True
            result.FailureReason = String.Empty
            Return result
        End Function

        Private Sub AuditFlatSupportGeometry(flatView As SolidEdgeDraft.DrawingView,
                                             log As Action(Of String))
            Try
                Dim lines As SolidEdgeDraft.DVLines2d =
                    CType(flatView.DVLines2d, SolidEdgeDraft.DVLines2d)
                log.Invoke("[FLAT_GEOM][DIAG] Source=DVLines2d Count=" & lines.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[FLAT_GEOM][DIAG][ERROR] Source=DVLines2d Message=" & ex.Message)
            End Try

            Try
                Dim circles As SolidEdgeDraft.DVCircles2d =
                    CType(flatView.DVCircles2d, SolidEdgeDraft.DVCircles2d)
                log.Invoke("[FLAT_GEOM][DIAG] Source=DVCircles2d Count=" & circles.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[FLAT_GEOM][DIAG][ERROR] Source=DVCircles2d Message=" & ex.Message)
            End Try

            Try
                Dim points As SolidEdgeDraft.DVPoints2d =
                    CType(flatView.DVPoints2d, SolidEdgeDraft.DVPoints2d)
                log.Invoke("[FLAT_GEOM][DIAG] Source=DVPoints2d Count=" & points.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[FLAT_GEOM][DIAG][ERROR] Source=DVPoints2d Message=" & ex.Message)
            End Try

            AuditFlatGraphicMembers(flatView, log)
        End Sub

        Private Sub AuditSheetSupportGeometry(sheet As SolidEdgeDraft.Sheet,
                                              log As Action(Of String))
            Try
                Dim lines As SolidEdgeFrameworkSupport.Lines2d =
                    CType(sheet.Lines2d, SolidEdgeFrameworkSupport.Lines2d)
                log.Invoke("[SHEET_GEOM][DIAG] Source=Sheet.Lines2d Count=" & lines.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[SHEET_GEOM][DIAG][ERROR] Source=Sheet.Lines2d Message=" & ex.Message)
            End Try

            Try
                Dim arcs As SolidEdgeFrameworkSupport.Arcs2d =
                    CType(sheet.Arcs2d, SolidEdgeFrameworkSupport.Arcs2d)
                log.Invoke("[SHEET_GEOM][DIAG] Source=Sheet.Arcs2d Count=" & arcs.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[SHEET_GEOM][DIAG][ERROR] Source=Sheet.Arcs2d Message=" & ex.Message)
            End Try

            Try
                Dim circles As SolidEdgeFrameworkSupport.Circles2d =
                    CType(sheet.Circles2d, SolidEdgeFrameworkSupport.Circles2d)
                log.Invoke("[SHEET_GEOM][DIAG] Source=Sheet.Circles2d Count=" & circles.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[SHEET_GEOM][DIAG][ERROR] Source=Sheet.Circles2d Message=" & ex.Message)
            End Try

            Try
                Dim ellipses As Object = sheet.GetType().InvokeMember("Ellipses2d",
                                                                      BindingFlags.GetProperty,
                                                                      Nothing,
                                                                      sheet,
                                                                      New Object() {},
                                                                      CultureInfo.InvariantCulture)
                log.Invoke("[SHEET_GEOM][DIAG] Source=Sheet.Ellipses2d Count=" & SafeComProperty(ellipses, "Count"))
            Catch ex As Exception
                log.Invoke("[SHEET_GEOM][DIAG][ERROR] Source=Sheet.Ellipses2d Message=" & ex.Message)
            End Try

            Try
                Dim ellipticalArcs As Object = sheet.GetType().InvokeMember("EllipticalArcs2d",
                                                                            BindingFlags.GetProperty,
                                                                            Nothing,
                                                                            sheet,
                                                                            New Object() {},
                                                                            CultureInfo.InvariantCulture)
                log.Invoke("[SHEET_GEOM][DIAG] Source=Sheet.EllipticalArcs2d Count=" & SafeComProperty(ellipticalArcs, "Count"))
            Catch ex As Exception
                log.Invoke("[SHEET_GEOM][DIAG][ERROR] Source=Sheet.EllipticalArcs2d Message=" & ex.Message)
            End Try
        End Sub

        Private Sub ExtractFlatSheetArcGeometry(sheet As SolidEdgeDraft.Sheet,
                                                flatRange As FlatViewRange,
                                                result As FlatArcGeometryResult,
                                                log As Action(Of String))
            Dim acceptedCount As Integer = 0

            log.Invoke("[FLAT_ARC][SOURCE][TRY] Source=Sheet.Arcs2d")
            log.Invoke("[ARC_SEARCH][SHEET_ARCS][START]")

            Try
                Dim arcs As SolidEdgeFrameworkSupport.Arcs2d =
                    CType(sheet.Arcs2d, SolidEdgeFrameworkSupport.Arcs2d)

                For index As Integer = 1 To arcs.Count
                    Try
                        Dim arc As SolidEdgeFrameworkSupport.Arc2d =
                            CType(arcs.Item(index), SolidEdgeFrameworkSupport.Arc2d)
                        Dim arcInfo As FlatArcInfo =
                            CreateFlatArcInfoFromSheetArc(arc, index, "Sheet.Arcs2d")
                        arcInfo.IsInsideFlatRange = IsArcInsideFlatRange(arcInfo, flatRange)

                        log.Invoke("[ARC_SEARCH][SHEET_ARCS][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Center=(" & FormatNumber(arcInfo.CenterSheetX) & "," & FormatNumber(arcInfo.CenterSheetY) & ")" &
                                   " RadiusMm=" & FormatNumber(arcInfo.RadiusMm) &
                                   " StartAngle=" & FormatNumber(arcInfo.StartAngleDeg) &
                                   " EndAngle=" & FormatNumber(arcInfo.EndAngleDeg) &
                                   " Range=" & FormatRange(arcInfo.RangeMinX, arcInfo.RangeMinY, arcInfo.RangeMaxX, arcInfo.RangeMaxY))

                        If arcInfo.IsInsideFlatRange Then
                            result.Arcs.Add(arcInfo)
                            acceptedCount += 1
                            log.Invoke("[ARC_SEARCH][SHEET_ARCS][ACCEPT] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                       " Motivo=Dentro del Range de la vista flat")
                        Else
                            log.Invoke("[ARC_SEARCH][SHEET_ARCS][REJECT] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                       " Motivo=Fuera del Range de la vista flat")
                        End If
                    Catch ex As Exception
                        log.Invoke("[ARC_SEARCH][SHEET_ARCS][ITEM][ERROR] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                    End Try
                Next

                log.Invoke("[ARC_SEARCH][SHEET_ARCS][END] Count=" & arcs.Count.ToString(CultureInfo.InvariantCulture) &
                           " Accepted=" & acceptedCount.ToString(CultureInfo.InvariantCulture))
                log.Invoke("[FLAT_ARC][SOURCE][END] Source=Sheet.Arcs2d Count=" & acceptedCount.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[ARC_SEARCH][SHEET_ARCS][ERROR] Message=" & ex.Message)
                log.Invoke("[FLAT_ARC][SOURCE][END] Source=Sheet.Arcs2d Count=0")
            End Try
        End Sub

        Private Sub AuditFlatGraphicMembers(flatView As SolidEdgeDraft.DrawingView,
                                            log As Action(Of String))
            Try
                Dim graphicMembers As SolidEdgeDraft.GraphicMembers =
                    CType(flatView.GraphicMembers, SolidEdgeDraft.GraphicMembers)

                log.Invoke("[FLAT_GM][AUDIT][START] Count=" & graphicMembers.Count.ToString(CultureInfo.InvariantCulture))

                For index As Integer = 1 To graphicMembers.Count
                    Dim member As Object = graphicMembers.Item(index)
                    Dim runtimeTypeName As String = member.GetType().FullName
                    Dim comType As String = SafeComProperty(member, "Type")
                    Dim name As String = SafeComProperty(member, "Name")
                    Dim edgeType As String = SafeComProperty(member, "EdgeType")
                    Dim keyPointCount As String = SafeComProperty(member, "KeyPointCount")
                    Dim radius As String = SafeComProperty(member, "Radius")
                    Dim startAngle As String = SafeComProperty(member, "StartAngle")
                    Dim sweepAngle As String = SafeComProperty(member, "SweepAngle")
                    Dim castInfo As String = BuildGraphicMemberCastInfo(member)

                    log.Invoke("[FLAT_GM][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " RuntimeType=" & runtimeTypeName &
                               " Type=" & comType &
                               " Name=" & name &
                               " EdgeType=" & edgeType &
                               " KeyPointCount=" & keyPointCount &
                               " Radius=" & radius &
                               " StartAngle=" & startAngle &
                               " SweepAngle=" & sweepAngle &
                               " Casts=" & castInfo)
                    log.Invoke("[GRAPHIC_MEMBER][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " TypeName=" & runtimeTypeName &
                               " ComType=" & comType)
                    log.Invoke("[GRAPHIC_MEMBER][PROPS] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Props=" & BuildAvailableGraphicMemberProps(member))

                    AuditGraphicMemberRange(member, index, log)
                    AuditGraphicMemberArcMethods(flatView, member, index, log)
                Next

                log.Invoke("[FLAT_GM][AUDIT][END] Count=" & graphicMembers.Count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[FLAT_GM][AUDIT][ERROR] Message=" & ex.Message)
            End Try
        End Sub

        Private Sub AuditGraphicMemberRange(member As Object,
                                            index As Integer,
                                            log As Action(Of String))
            Try
                Dim args As Object() = New Object() {0.0R, 0.0R, 0.0R, 0.0R}
                InvokeComMethod(member, "Range", args)
                log.Invoke("[FLAT_GM][RANGE] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Range=(" & FormatNumber(Convert.ToDouble(args(0), CultureInfo.InvariantCulture)) & "," &
                           FormatNumber(Convert.ToDouble(args(1), CultureInfo.InvariantCulture)) & "," &
                           FormatNumber(Convert.ToDouble(args(2), CultureInfo.InvariantCulture)) & "," &
                           FormatNumber(Convert.ToDouble(args(3), CultureInfo.InvariantCulture)) & ")")
            Catch ex As Exception
                log.Invoke("[FLAT_GM][RANGE][ERROR] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Message=" & ex.Message)
            End Try
        End Sub

        Private Sub AuditGraphicMemberArcMethods(flatView As SolidEdgeDraft.DrawingView,
                                                 member As Object,
                                                 index As Integer,
                                                 log As Action(Of String))
            Try
                Dim centerView As ViewPoint = InvokeComPoint(member, "GetCenterPoint")
                Dim startView As ViewPoint = InvokeComPoint(member, "GetStartPoint")
                Dim endView As ViewPoint = InvokeComPoint(member, "GetEndPoint")
                Dim centerSheet As SheetPoint = ViewPointToSheetPoint(flatView, centerView.X, centerView.Y)
                Dim startSheet As SheetPoint = ViewPointToSheetPoint(flatView, startView.X, startView.Y)
                Dim endSheet As SheetPoint = ViewPointToSheetPoint(flatView, endView.X, endView.Y)

                log.Invoke("[FLAT_GM][ARC_METHODS] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " CenterView=(" & FormatNumber(centerView.X) & "," & FormatNumber(centerView.Y) & ")" &
                           " CenterSheet=" & FormatPoint(centerSheet) &
                           " StartSheet=" & FormatPoint(startSheet) &
                           " EndSheet=" & FormatPoint(endSheet))
            Catch ex As Exception
                log.Invoke("[FLAT_GM][ARC_METHODS][ERROR] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Message=" & ex.Message)
            End Try
        End Sub

        Private Sub ExtractFlatGraphicMemberArcGeometry(flatView As SolidEdgeDraft.DrawingView,
                                                        flatRange As FlatViewRange,
                                                        result As FlatArcGeometryResult,
                                                        log As Action(Of String))
            Dim foundCount As Integer = 0

            log.Invoke("[FLAT_ARC][SOURCE][TRY] Source=GraphicMembers")

            Try
                Dim graphicMembers As SolidEdgeDraft.GraphicMembers =
                    CType(flatView.GraphicMembers, SolidEdgeDraft.GraphicMembers)

                For index As Integer = 1 To graphicMembers.Count
                    Dim member As Object = graphicMembers.Item(index)

                    Try
                        Dim arcInfo As FlatArcInfo =
                            CreateFlatArcInfoFromGraphicMember(flatView, member, index)

                        If arcInfo Is Nothing Then
                            Continue For
                        End If

                        If result.Arcs.Any(Function(existing) AreSameFlatArc(existing, arcInfo)) Then
                            Continue For
                        End If

                        arcInfo.IsInsideFlatRange = IsArcInsideFlatRange(arcInfo, flatRange)

                        If arcInfo.IsInsideFlatRange Then
                            result.Arcs.Add(arcInfo)
                            foundCount += 1
                            log.Invoke("[GRAPHIC_MEMBER][ARC][FOUND] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                       " Center=(" & FormatNumber(arcInfo.CenterSheetX) & "," & FormatNumber(arcInfo.CenterSheetY) & ")" &
                                       " RadiusMm=" & FormatNumber(arcInfo.RadiusMm) &
                                       " StartAngle=" & FormatNumber(arcInfo.StartAngleDeg) &
                                       " EndAngle=" & FormatNumber(arcInfo.EndAngleDeg))
                            log.Invoke("[FLAT_ARC][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                       " Source=GraphicMember" &
                                       " CenterView=(" & FormatNumber(arcInfo.CenterViewX) & "," & FormatNumber(arcInfo.CenterViewY) & ")" &
                                       " CenterSheet=(" & FormatNumber(arcInfo.CenterSheetX) & "," & FormatNumber(arcInfo.CenterSheetY) & ")" &
                                       " RadiusMm=" & FormatNumber(arcInfo.RadiusMm) &
                                       " StartAngleDeg=" & FormatNumber(arcInfo.StartAngleDeg) &
                                       " EndAngleDeg=" & FormatNumber(arcInfo.EndAngleDeg) &
                                       " StartSheet=(" & FormatNumber(arcInfo.StartSheetX) & "," & FormatNumber(arcInfo.StartSheetY) & ")" &
                                       " EndSheet=(" & FormatNumber(arcInfo.EndSheetX) & "," & FormatNumber(arcInfo.EndSheetY) & ")")
                        End If
                    Catch ex As Exception
                        log.Invoke("[FLAT_ARC][ITEM][ERROR] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Source=GraphicMember Message=" & ex.Message)
                    End Try
                Next
            Catch ex As Exception
                log.Invoke("[FLAT_GM][ARC_EXTRACT][ERROR] Message=" & ex.Message)
            End Try

            log.Invoke("[FLAT_ARC][SOURCE][END] Source=GraphicMembers Count=" & foundCount.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Sub ExtractFlatDisplayDataArcGeometry(flatView As SolidEdgeDraft.DrawingView,
                                                      flatRange As FlatViewRange,
                                                      result As FlatArcGeometryResult,
                                                      log As Action(Of String))
            Dim foundCount As Integer = 0
            Dim displayDataOkCount As Integer = 0
            Dim displayDataErrorCount As Integer = 0

            log.Invoke("[FLAT_ARC][SOURCE][TRY] Source=DisplayData")

            Try
                Dim graphicMembers As SolidEdgeDraft.GraphicMembers =
                    CType(flatView.GraphicMembers, SolidEdgeDraft.GraphicMembers)

                For memberIndex As Integer = 1 To graphicMembers.Count
                    Dim member As Object = graphicMembers.Item(memberIndex)
                    Dim displayData As Object = Nothing

                    Try
                        displayData = InvokeComMethod(member, "GetDisplayData")
                        displayDataOkCount += 1
                    Catch ex As Exception
                        displayDataErrorCount += 1
                        log.Invoke("[GEOM_AUDIT][SOURCE][ERROR] Source=DisplayData Index=" &
                                   memberIndex.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                        Continue For
                    End Try

                    If displayData Is Nothing Then
                        Continue For
                    End If

                    Dim arcCount As Integer = 0

                    Try
                        arcCount = Convert.ToInt32(InvokeComMethod(displayData, "GetArcCount"), CultureInfo.InvariantCulture)
                    Catch ex As Exception
                        log.Invoke("[DISPLAY_DATA][ARC][ERROR] MemberIndex=" &
                                   memberIndex.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                        Continue For
                    End Try

                    For arcIndex As Integer = 0 To arcCount - 1
                        Try
                            Dim args As Object() = New Object() {arcIndex, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R, 0.0R}
                            InvokeComMethod(displayData, "GetArcAtIndex", args)

                            Dim arcInfo As FlatArcInfo =
                                CreateFlatArcInfoFromDisplayDataArc(flatView, args, memberIndex, arcIndex)
                            arcInfo.IsInsideFlatRange = IsArcInsideFlatRange(arcInfo, flatRange)

                            If Not arcInfo.IsInsideFlatRange Then
                                Continue For
                            End If

                            If result.Arcs.Any(Function(existing) AreSameFlatArc(existing, arcInfo)) Then
                                Continue For
                            End If

                            result.Arcs.Add(arcInfo)
                            foundCount += 1
                            log.Invoke("[FLAT_ARC][ITEM] Index=" & arcInfo.Index.ToString(CultureInfo.InvariantCulture) &
                                       " Source=DisplayData" &
                                       " CenterSheet=(" & FormatNumber(arcInfo.CenterSheetX) & "," & FormatNumber(arcInfo.CenterSheetY) & ")" &
                                       " RadiusMm=" & FormatNumber(arcInfo.RadiusMm) &
                                       " StartAngleDeg=" & FormatNumber(arcInfo.StartAngleDeg) &
                                       " EndAngleDeg=" & FormatNumber(arcInfo.EndAngleDeg) &
                                       " StartSheet=(" & FormatNumber(arcInfo.StartSheetX) & "," & FormatNumber(arcInfo.StartSheetY) & ")" &
                                       " EndSheet=(" & FormatNumber(arcInfo.EndSheetX) & "," & FormatNumber(arcInfo.EndSheetY) & ")")
                        Catch ex As Exception
                            log.Invoke("[DISPLAY_DATA][ARC][ERROR] MemberIndex=" &
                                       memberIndex.ToString(CultureInfo.InvariantCulture) &
                                       " ArcIndex=" & arcIndex.ToString(CultureInfo.InvariantCulture) &
                                       " Message=" & ex.Message)
                        End Try
                    Next
                Next

                If displayDataOkCount = 0 AndAlso displayDataErrorCount > 0 Then
                    log.Invoke("[GEOM_AUDIT][SOURCE][ERROR] Source=DisplayData Motivo=No accesible en estos GraphicMembers")
                End If
            Catch ex As Exception
                log.Invoke("[DISPLAY_DATA][ARC][ERROR] Message=" & ex.Message)
            End Try

            log.Invoke("[FLAT_ARC][SOURCE][END] Source=DisplayData Count=" & foundCount.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Shared Function CreateFlatArcInfoFromGraphicMember(flatView As SolidEdgeDraft.DrawingView,
                                                                   member As Object,
                                                                   index As Integer) As FlatArcInfo
            Dim centerView As ViewPoint = InvokeComPoint(member, "GetCenterPoint")
            Dim startView As ViewPoint = InvokeComPoint(member, "GetStartPoint")
            Dim endView As ViewPoint = InvokeComPoint(member, "GetEndPoint")
            Dim radiusObj As Object = InvokeComPropertyGet(member, "Radius")
            Dim radiusMm As Double = Convert.ToDouble(radiusObj, CultureInfo.InvariantCulture) * 1000.0R

            If radiusMm <= 1.0R Then
                Return Nothing
            End If

            Dim centerSheet As SheetPoint = ViewPointToSheetPoint(flatView, centerView.X, centerView.Y)
            Dim startSheet As SheetPoint = ViewPointToSheetPoint(flatView, startView.X, startView.Y)
            Dim endSheet As SheetPoint = ViewPointToSheetPoint(flatView, endView.X, endView.Y)
            Dim radiusM As Double = radiusMm / 1000.0R
            Dim startAngleDeg As Double = 0.0R
            Dim endAngleDeg As Double = 0.0R

            Try
                Dim startAngleRad As Double =
                    Convert.ToDouble(InvokeComPropertyGet(member, "StartAngle"), CultureInfo.InvariantCulture)
                Dim sweepAngleRad As Double =
                    Convert.ToDouble(InvokeComPropertyGet(member, "SweepAngle"), CultureInfo.InvariantCulture)
                startAngleDeg = startAngleRad * 180.0R / Math.PI
                endAngleDeg = (startAngleRad + sweepAngleRad) * 180.0R / Math.PI
            Catch ex As Exception
                startAngleDeg = CalculateAngleDeg(centerSheet, startSheet)
                endAngleDeg = CalculateAngleDeg(centerSheet, endSheet)
            End Try

            Return New FlatArcInfo() With {
                .Index = index,
                .Source = "GraphicMember",
                .CenterViewX = centerView.X,
                .CenterViewY = centerView.Y,
                .CenterSheetX = centerSheet.X,
                .CenterSheetY = centerSheet.Y,
                .RadiusMm = radiusMm,
                .StartAngleDeg = startAngleDeg,
                .EndAngleDeg = endAngleDeg,
                .StartViewX = startView.X,
                .StartViewY = startView.Y,
                .EndViewX = endView.X,
                .EndViewY = endView.Y,
                .StartSheetX = startSheet.X,
                .StartSheetY = startSheet.Y,
                .EndSheetX = endSheet.X,
                .EndSheetY = endSheet.Y,
                .RangeMinX = centerSheet.X - radiusM,
                .RangeMinY = centerSheet.Y - radiusM,
                .RangeMaxX = centerSheet.X + radiusM,
                .RangeMaxY = centerSheet.Y + radiusM,
                .IsValid = True,
                .FailureReason = String.Empty
            }
        End Function

        Private Shared Function CreateFlatArcInfoFromSheetArc(arc As SolidEdgeFrameworkSupport.Arc2d,
                                                              index As Integer,
                                                              source As String) As FlatArcInfo
            Dim centerX As Double
            Dim centerY As Double
            Dim startX As Double
            Dim startY As Double
            Dim endX As Double
            Dim endY As Double
            Dim minX As Double
            Dim minY As Double
            Dim maxX As Double
            Dim maxY As Double

            arc.GetCenterPoint(centerX, centerY)
            arc.GetStartPoint(startX, startY)
            arc.GetEndPoint(endX, endY)
            arc.Range(minX, minY, maxX, maxY)

            Dim radiusMm As Double = CDbl(arc.Radius) * 1000.0R
            Dim startAngleDeg As Double = CDbl(arc.StartAngle) * 180.0R / Math.PI
            Dim endAngleDeg As Double = (CDbl(arc.StartAngle) + CDbl(arc.SweepAngle)) * 180.0R / Math.PI

            Return New FlatArcInfo() With {
                .Index = index,
                .Source = source,
                .CenterViewX = 0.0R,
                .CenterViewY = 0.0R,
                .CenterSheetX = centerX,
                .CenterSheetY = centerY,
                .RadiusMm = radiusMm,
                .StartAngleDeg = startAngleDeg,
                .EndAngleDeg = endAngleDeg,
                .StartViewX = 0.0R,
                .StartViewY = 0.0R,
                .EndViewX = 0.0R,
                .EndViewY = 0.0R,
                .StartSheetX = startX,
                .StartSheetY = startY,
                .EndSheetX = endX,
                .EndSheetY = endY,
                .RangeMinX = minX,
                .RangeMinY = minY,
                .RangeMaxX = maxX,
                .RangeMaxY = maxY,
                .IsValid = radiusMm > 1.0R,
                .FailureReason = If(radiusMm > 1.0R, String.Empty, "Radio casi cero.")
            }
        End Function

        Private Shared Function CreateFlatArcInfoFromDisplayDataArc(flatView As SolidEdgeDraft.DrawingView,
                                                                    args As Object(),
                                                                    memberIndex As Integer,
                                                                    arcIndex As Integer) As FlatArcInfo
            Dim startView As New ViewPoint(Convert.ToDouble(args(1), CultureInfo.InvariantCulture),
                                           Convert.ToDouble(args(2), CultureInfo.InvariantCulture))
            Dim midView As New ViewPoint(Convert.ToDouble(args(4), CultureInfo.InvariantCulture),
                                         Convert.ToDouble(args(5), CultureInfo.InvariantCulture))
            Dim endView As New ViewPoint(Convert.ToDouble(args(7), CultureInfo.InvariantCulture),
                                         Convert.ToDouble(args(8), CultureInfo.InvariantCulture))
            Dim startSheet As SheetPoint = ViewPointToSheetPoint(flatView, startView.X, startView.Y)
            Dim midSheet As SheetPoint = ViewPointToSheetPoint(flatView, midView.X, midView.Y)
            Dim endSheet As SheetPoint = ViewPointToSheetPoint(flatView, endView.X, endView.Y)
            Dim arcData As ComputedArc = ComputeArcFromThreePoints(startSheet, midSheet, endSheet)

            If arcData Is Nothing Then
                Throw New InvalidOperationException("No se puede calcular arco desde tres puntos DisplayData.")
            End If

            Dim radiusM As Double = arcData.RadiusMm / 1000.0R
            Dim index As Integer = memberIndex * 1000 + arcIndex

            Return New FlatArcInfo() With {
                .Index = index,
                .Source = "DisplayData",
                .CenterViewX = 0.0R,
                .CenterViewY = 0.0R,
                .CenterSheetX = arcData.CenterPoint.X,
                .CenterSheetY = arcData.CenterPoint.Y,
                .RadiusMm = arcData.RadiusMm,
                .StartAngleDeg = arcData.StartAngleDeg,
                .EndAngleDeg = arcData.EndAngleDeg,
                .StartViewX = startView.X,
                .StartViewY = startView.Y,
                .EndViewX = endView.X,
                .EndViewY = endView.Y,
                .StartSheetX = startSheet.X,
                .StartSheetY = startSheet.Y,
                .EndSheetX = endSheet.X,
                .EndSheetY = endSheet.Y,
                .RangeMinX = arcData.CenterPoint.X - radiusM,
                .RangeMinY = arcData.CenterPoint.Y - radiusM,
                .RangeMaxX = arcData.CenterPoint.X + radiusM,
                .RangeMaxY = arcData.CenterPoint.Y + radiusM,
                .IsValid = arcData.RadiusMm > 1.0R,
                .FailureReason = If(arcData.RadiusMm > 1.0R, String.Empty, "Radio casi cero.")
            }
        End Function

        Private Shared Function CreateFlatArcInfo(flatView As SolidEdgeDraft.DrawingView,
                                                  arc As SolidEdgeDraft.DVArc2d,
                                                  index As Integer,
                                                  source As String) As FlatArcInfo
            Dim centerViewX As Double
            Dim centerViewY As Double
            Dim startViewX As Double
            Dim startViewY As Double
            Dim endViewX As Double
            Dim endViewY As Double

            arc.GetCenterPoint(centerViewX, centerViewY)
            arc.GetStartPoint(startViewX, startViewY)
            arc.GetEndPoint(endViewX, endViewY)

            Dim centerSheet As SheetPoint = ViewPointToSheetPoint(flatView, centerViewX, centerViewY)
            Dim startSheet As SheetPoint = ViewPointToSheetPoint(flatView, startViewX, startViewY)
            Dim endSheet As SheetPoint = ViewPointToSheetPoint(flatView, endViewX, endViewY)
            Dim radiusMm As Double = CDbl(arc.Radius) * 1000.0R
            Dim radiusM As Double = CDbl(arc.Radius)
            Dim startAngleDeg As Double = CDbl(arc.StartAngle) * 180.0R / Math.PI
            Dim endAngleDeg As Double = (CDbl(arc.StartAngle) + CDbl(arc.SweepAngle)) * 180.0R / Math.PI

            Dim result As New FlatArcInfo() With {
                .Index = index,
                .Source = source,
                .CenterViewX = centerViewX,
                .CenterViewY = centerViewY,
                .CenterSheetX = centerSheet.X,
                .CenterSheetY = centerSheet.Y,
                .RadiusMm = radiusMm,
                .StartAngleDeg = startAngleDeg,
                .EndAngleDeg = endAngleDeg,
                .StartViewX = startViewX,
                .StartViewY = startViewY,
                .EndViewX = endViewX,
                .EndViewY = endViewY,
                .StartSheetX = startSheet.X,
                .StartSheetY = startSheet.Y,
                .EndSheetX = endSheet.X,
                .EndSheetY = endSheet.Y
            }

            result.RangeMinX = centerSheet.X - radiusM
            result.RangeMinY = centerSheet.Y - radiusM
            result.RangeMaxX = centerSheet.X + radiusM
            result.RangeMaxY = centerSheet.Y + radiusM

            If radiusMm > 1.0R Then
                result.IsValid = True
                result.FailureReason = String.Empty
            Else
                result.IsValid = False
                result.FailureReason = "Radio casi cero."
            End If

            Return result
        End Function

        Private Function SelectInnerAndOuterFlatArcs(result As FlatArcGeometryResult,
                                                     log As Action(Of String)) As Boolean
            Dim validArcs As List(Of FlatArcInfo) =
                result.Arcs.Where(Function(arc) arc.IsValid AndAlso
                                                arc.RadiusMm > 1.0R AndAlso
                                                arc.IsInsideFlatRange).
                            OrderByDescending(Function(arc) arc.RadiusMm).
                            ToList()

            For Each arc As FlatArcInfo In validArcs
                log.Invoke("[FLAT_ARC][CANDIDATE] Source=" & arc.Source &
                           " Index=" & arc.Index.ToString(CultureInfo.InvariantCulture) &
                           " RadiusMm=" & FormatNumber(arc.RadiusMm) &
                           " CenterSheet=(" & FormatNumber(arc.CenterSheetX) & "," & FormatNumber(arc.CenterSheetY) & ")")
            Next

            If validArcs.Count < 2 Then
                log.Invoke("[FLAT_ARC][SELECT][ERROR] No se ha podido identificar arco exterior/interior")
                result.IsReliable = False
                result.FailureReason = "No hay al menos dos arcos válidos en la vista flat."
                Return False
            End If

            Dim selectedOuter As FlatArcInfo = Nothing
            Dim selectedInner As FlatArcInfo = Nothing
            Dim bestScore As Double = Double.MinValue

            For outerIndex As Integer = 0 To validArcs.Count - 2
                For innerIndex As Integer = outerIndex + 1 To validArcs.Count - 1
                    Dim candidateOuter As FlatArcInfo = validArcs(outerIndex)
                    Dim candidateInner As FlatArcInfo = validArcs(innerIndex)
                    Dim centerDistanceMm As Double =
                        DistanceMm(GetCenterSheetPoint(candidateOuter), GetCenterSheetPoint(candidateInner))
                    Dim centerToleranceMm As Double =
                        Math.Max(10.0R, candidateOuter.RadiusMm * 0.02R)

                    If centerDistanceMm > centerToleranceMm Then
                        Continue For
                    End If

                    Dim score As Double =
                        candidateOuter.RadiusMm + candidateInner.RadiusMm - centerDistanceMm * 10.0R

                    If score > bestScore Then
                        selectedOuter = candidateOuter
                        selectedInner = candidateInner
                        bestScore = score
                    End If
                Next
            Next

            If selectedOuter Is Nothing OrElse
               selectedInner Is Nothing OrElse
               selectedOuter.RadiusMm <= selectedInner.RadiusMm Then
                log.Invoke("[FLAT_ARC][SELECT][ERROR] No se ha podido identificar arco exterior/interior")
                result.IsReliable = False
                result.FailureReason = "No se ha podido identificar arco exterior/interior con centro común."
                Return False
            End If

            result.OuterArc = selectedOuter
            result.InnerArc = selectedInner

            log.Invoke("[FLAT_ARC][SELECT][OUTER] Source=" & selectedOuter.Source &
                       " Index=" & selectedOuter.Index.ToString(CultureInfo.InvariantCulture) &
                       " RadiusMm=" & FormatNumber(selectedOuter.RadiusMm))
            log.Invoke("[FLAT_ARC][SELECT][INNER] Source=" & selectedInner.Source &
                       " Index=" & selectedInner.Index.ToString(CultureInfo.InvariantCulture) &
                       " RadiusMm=" & FormatNumber(selectedInner.RadiusMm))
            Return True
        End Function

        Private Shared Function SelectOpeningEndpointPairing(innerArc As FlatArcInfo,
                                                             outerArc As FlatArcInfo,
                                                             log As Action(Of String)) As FlatOpeningPairing
            Dim innerStart As SheetPoint = GetStartSheetPoint(innerArc)
            Dim innerEnd As SheetPoint = GetEndSheetPoint(innerArc)
            Dim outerStart As SheetPoint = GetStartSheetPoint(outerArc)
            Dim outerEnd As SheetPoint = GetEndSheetPoint(outerArc)

            Dim aD1 As Double = DistanceMm(innerStart, outerStart)
            Dim aD2 As Double = DistanceMm(innerEnd, outerEnd)
            Dim aSum As Double = aD1 + aD2
            Dim bD1 As Double = DistanceMm(innerStart, outerEnd)
            Dim bD2 As Double = DistanceMm(innerEnd, outerStart)
            Dim bSum As Double = bD1 + bD2

            log.Invoke("[OPENING][PAIRING][TRY_A] D1=" & FormatNumber(aD1) &
                       " D2=" & FormatNumber(aD2) &
                       " Sum=" & FormatNumber(aSum))
            log.Invoke("[OPENING][PAIRING][TRY_B] D1=" & FormatNumber(bD1) &
                       " D2=" & FormatNumber(bD2) &
                       " Sum=" & FormatNumber(bSum))

            If aSum <= bSum Then
                log.Invoke("[OPENING][PAIRING][SELECTED] Option=A")
                Return New FlatOpeningPairing() With {
                    .Line1Inner = innerStart,
                    .Line1Outer = outerStart,
                    .Line2Inner = innerEnd,
                    .Line2Outer = outerEnd,
                    .OptionName = "A"
                }
            End If

            log.Invoke("[OPENING][PAIRING][SELECTED] Option=B")
            Return New FlatOpeningPairing() With {
                .Line1Inner = innerStart,
                .Line1Outer = outerEnd,
                .Line2Inner = innerEnd,
                .Line2Outer = outerStart,
                .OptionName = "B"
            }
        End Function

        Private Function AddOpeningAuxiliaryLines(flatView As SolidEdgeDraft.DrawingView,
                                                  pairing As FlatOpeningPairing,
                                                  result As FlatArcGeometryResult,
                                                  log As Action(Of String)) As Boolean
            Try
                Dim sheet As SolidEdgeDraft.Sheet = CType(flatView.Sheet, SolidEdgeDraft.Sheet)
                Dim lines As SolidEdgeFrameworkSupport.Lines2d =
                    CType(sheet.Lines2d, SolidEdgeFrameworkSupport.Lines2d)

                log.Invoke("[OPENING][AUX_LINE][ADD][TRY] Line=1 From=" & FormatPoint(pairing.Line1Inner) &
                           " To=" & FormatPoint(pairing.Line1Outer))
                result.OpeningLine1 = lines.AddBy2Points(pairing.Line1Inner.X,
                                                          pairing.Line1Inner.Y,
                                                          pairing.Line1Outer.X,
                                                          pairing.Line1Outer.Y)
                log.Invoke("[OPENING][AUX_LINE][ADD][OK] Line=1")

                log.Invoke("[OPENING][AUX_LINE][ADD][TRY] Line=2 From=" & FormatPoint(pairing.Line2Inner) &
                           " To=" & FormatPoint(pairing.Line2Outer))
                result.OpeningLine2 = lines.AddBy2Points(pairing.Line2Inner.X,
                                                          pairing.Line2Inner.Y,
                                                          pairing.Line2Outer.X,
                                                          pairing.Line2Outer.Y)
                log.Invoke("[OPENING][AUX_LINE][ADD][OK] Line=2")
                Return True
            Catch ex As Exception
                log.Invoke("[OPENING][AUX_LINE][ADD][ERROR] Message=" & ex.Message)
                result.IsReliable = False
                result.FailureReason = "No se han podido dibujar las líneas auxiliares de apertura."
                Return False
            End Try
        End Function

        Private Shared Function CalculateOpeningAngleFromPairing(pairing As FlatOpeningPairing) As Double
            Dim v1X As Double = pairing.Line1Outer.X - pairing.Line1Inner.X
            Dim v1Y As Double = pairing.Line1Outer.Y - pairing.Line1Inner.Y
            Dim v2X As Double = pairing.Line2Outer.X - pairing.Line2Inner.X
            Dim v2Y As Double = pairing.Line2Outer.Y - pairing.Line2Inner.Y
            Dim length1 As Double = Math.Sqrt(v1X * v1X + v1Y * v1Y)
            Dim length2 As Double = Math.Sqrt(v2X * v2X + v2Y * v2Y)

            If length1 <= 0.000000001R OrElse length2 <= 0.000000001R Then
                Return 0.0R
            End If

            Dim cosine As Double = (v1X * v2X + v1Y * v2Y) / (length1 * length2)
            cosine = Math.Max(-1.0R, Math.Min(1.0R, cosine))

            Dim angleDeg As Double = Math.Acos(cosine) * 180.0R / Math.PI

            If angleDeg > 180.0R Then
                angleDeg = 360.0R - angleDeg
            End If

            If angleDeg > 90.0R Then
                angleDeg = 180.0R - angleDeg
            End If

            Return Math.Abs(angleDeg)
        End Function

        Private Sub ValidateFlatArcMeasurement(flatArcGeometry As FlatArcGeometryResult,
                                               expectedRadialWidthMm As Double)
            If flatArcGeometry Is Nothing OrElse Not flatArcGeometry.IsReliable Then
                FailMeasurement("La medición por DVArc2d no es fiable.")
            End If

            If flatArcGeometry.InnerDiameterMm <= 0.0R Then
                _log.Write("Motivo=InnerDiameterMm no positivo",
                           "FLAT_MEASURE", "CHECK", "ERROR")
                FailMeasurement("Diámetro interior medido por DVArc2d no positivo.")
            End If

            If flatArcGeometry.InnerDiameterMm >= expectedRadialWidthMm Then
                _log.Write("Motivo=InnerDiameterMm mayor o igual que AnchoRadialMm" &
                           " InnerDiameterMm=" & FormatNumber(flatArcGeometry.InnerDiameterMm) &
                           " AnchoRadialMm=" & FormatNumber(expectedRadialWidthMm),
                           "FLAT_MEASURE", "CHECK", "ERROR")
                FailMeasurement("Diámetro interior medido por DVArc2d incoherente.")
            End If

            If flatArcGeometry.OuterArc Is Nothing OrElse
               flatArcGeometry.InnerArc Is Nothing OrElse
               flatArcGeometry.OuterArc.RadiusMm <= flatArcGeometry.InnerArc.RadiusMm Then
                _log.Write("Motivo=OuterArc.RadiusMm no es mayor que InnerArc.RadiusMm",
                           "FLAT_MEASURE", "CHECK", "ERROR")
                FailMeasurement("Arcos interior/exterior incoherentes en la vista flat.")
            End If

            If Not IsOpeningAngleWithinTolerance(flatArcGeometry.OpeningAngleDeg) Then
                _log.Write("Motivo=OpeningAngleDeg fuera de rango" &
                           " OpeningAngleDeg=" & FormatNumber(flatArcGeometry.OpeningAngleDeg),
                           "FLAT_MEASURE", "CHECK", "ERROR")
                FailMeasurement("Ángulo de apertura medido por DVArc2d fuera de rango.")
            End If

            _log.Write("InnerDiameterMm=" & FormatNumber(flatArcGeometry.InnerDiameterMm),
                       "FLAT_MEASURE", "CHECK", "INNER_DIAM", "OK")
            _log.Write("OpeningAngleDeg=" & FormatNumber(flatArcGeometry.OpeningAngleDeg),
                       "FLAT_MEASURE", "CHECK", "ANGLE", "OK")
        End Sub

        Private Function ExtractFlatDVGeometryFromDrawingView(flatView As SolidEdgeDraft.DrawingView,
                                                              sheet As SolidEdgeDraft.Sheet,
                                                              log As Action(Of String)) As FlatDVGeometryResult
            Dim result As New FlatDVGeometryResult()

            LogDVMethodSignatures(log)
            DebugOneSplineCoordinateExtraction(flatView, log)
            DebugOneDVLineCoordinateExtraction(flatView, log)
            ExtractDirectDVBSplineCurves(flatView, result, log)
            ExtractDirectDVLines(flatView, result, log)
            ExtractDirectDVLineStrings(flatView, result, log)
            AuditDirectDVPoints(flatView, log)

            If Not result.Splines.Any(Function(curve) curve.IsValid) AndAlso
               Not result.Lines.Any(Function(line) line.IsValid) Then
                log.Invoke("[FLAT_DVGEOM][FAILED] Las colecciones existen pero los métodos de extracción devuelven puntos nulos/default")
                result.IsReliable = False
                result.FailureReason = "No se pudieron leer coordenadas reales de las splines DV; revisar firma SDK/COM o usar fallback DXF/manual."
                Return result
            End If

            If result.Splines.Any(Function(curve) curve.IsValid) Then
                log.Invoke("[FLAT_DVGEOM][POINTS][OK] Puntos reales obtenidos de DVBSplineCurve2d")
            End If

            If Not SelectFlatDVCurves(result, log) Then
                Return result
            End If

            If Not CalculateInnerDiameterFromDV(result, log) Then
                Return result
            End If

            Dim pairing As FlatOpeningPairing = SelectOpeningPairingFromFlatDV(result, log)

            If pairing Is Nothing Then
                result.IsReliable = False
                result.FailureReason = "No se pudieron identificar las dos líneas de apertura desde DV geometry."
                Return result
            End If

            If Not AddOpeningAuxiliaryLines(flatView, pairing, New FlatArcGeometryResult(), log) Then
                result.IsReliable = False
                result.FailureReason = "No se pudieron dibujar las líneas auxiliares de apertura."
                Return result
            End If

            result.OpeningAngleTotalDeg = CalculateOpeningAngleFromPairing(pairing)
            log.Invoke("[OPENING][ANGLE][CALC] AngleDeg=" & FormatNumber(result.OpeningAngleTotalDeg))

            If Not IsOpeningAngleWithinTolerance(result.OpeningAngleTotalDeg) Then
                log.Invoke("[OPENING][ANGLE][ERROR] AngleDeg=" & FormatNumber(result.OpeningAngleTotalDeg) &
                           " Motivo=Fuera de rango razonable")
                result.IsReliable = False
                result.FailureReason = "Ángulo de apertura calculado desde DV geometry fuera de rango."
                Return result
            End If

            result.IsReliable = True
            result.FailureReason = String.Empty
            Return result
        End Function

        Private Shared Sub LogDVMethodSignatures(log As Action(Of String))
            log.Invoke("[SDK_SIG][DVBSplineCurve2d.GetKeyPoint] Interop: Public Sub GetKeyPoint(ByVal Index As Integer, ByRef x As Double, ByRef y As Double, ByRef z As Double, ByRef KeypointType As SolidEdgeFramework.KeyPointType, ByRef HandleType As Integer)")
            log.Invoke("[SDK_SIG][DVBSplineCurve2d.GetNode] Interop: Public Sub GetNode(ByVal Index As Integer, ByRef x As Double, ByRef y As Double)")
            log.Invoke("[SDK_SIG][DVBSplineCurve2d.GetPole] Interop: Public Sub GetPole(ByVal Index As Integer, ByRef x As Double, ByRef y As Double)")
            log.Invoke("[SDK_SIG][DVLine2d.GetStartPoint] Public Sub GetStartPoint(ByRef x As Double, ByRef y As Double)")
            log.Invoke("[SDK_SIG][DVLine2d.GetEndPoint] Public Sub GetEndPoint(ByRef x As Double, ByRef y As Double)")
        End Sub

        Private Sub DebugOneSplineCoordinateExtraction(flatView As SolidEdgeDraft.DrawingView,
                                                       log As Action(Of String))
            Try
                Dim splines As SolidEdgeDraft.DVBSplineCurves2d =
                    CType(flatView.DVBSplineCurves2d, SolidEdgeDraft.DVBSplineCurves2d)
                Dim selected As SolidEdgeDraft.DVBSplineCurve2d = Nothing
                Dim selectedLengthMm As Double = -1.0R

                For index As Integer = 1 To splines.Count
                    Dim spline As SolidEdgeDraft.DVBSplineCurve2d =
                        CType(splines.Item(index), SolidEdgeDraft.DVBSplineCurve2d)
                    Dim lengthMm As Double = SafeComDoubleProperty(spline, "Length") * 1000.0R

                    If lengthMm > selectedLengthMm Then
                        selected = spline
                        selectedLengthMm = lengthMm
                    End If
                Next

                If selected Is Nothing Then
                    Return
                End If

                Dim name As String = SafeComProperty(selected, "Name")
                Dim keyPointCount As Integer = SafeComIntegerProperty(selected, "KeyPointCount")
                Dim nodeCount As Integer = SafeComIntegerProperty(selected, "NodeCount")
                Dim poleCount As Integer = SafeComIntegerProperty(selected, "PoleCount")
                Dim rawPoints As New List(Of SheetPoint)()

                log.Invoke("[DEBUG_SPLINE][SELECTED] Name=" & name &
                           " LengthMm=" & FormatNumber(selectedLengthMm) &
                           " KeyPointCount=" & keyPointCount.ToString(CultureInfo.InvariantCulture) &
                           " NodeCount=" & nodeCount.ToString(CultureInfo.InvariantCulture) &
                           " PoleCount=" & poleCount.ToString(CultureInfo.InvariantCulture))

                log.Invoke("[DEBUG_SPLINE][METHOD][TRY] GetKeyPoint")
                For index As Integer = 0 To Math.Max(0, keyPointCount - 1)
                    Try
                        Dim x As Double = 0.0R
                        Dim y As Double = 0.0R
                        Dim z As Double = 0.0R
                        Dim keyPointType As SolidEdgeFramework.KeyPointType =
                            CType(0, SolidEdgeFramework.KeyPointType)
                        Dim handleType As Integer = 0
                        selected.GetKeyPoint(CInt(index), x, y, z, keyPointType, handleType)
                        rawPoints.Add(New SheetPoint(x, y))
                        log.Invoke("[DEBUG_SPLINE][POINT] Method=GetKeyPoint Index=" &
                                   index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=" & FormatRawPoint(x, y, z))
                    Catch ex As Exception
                        log.Invoke("[DEBUG_SPLINE][POINT][ERROR] Method=GetKeyPoint Index=" &
                                   index.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                    End Try
                Next

                log.Invoke("[DEBUG_SPLINE][METHOD][TRY] GetNode")
                For index As Integer = 0 To Math.Max(0, nodeCount - 1)
                    Try
                        Dim x As Double = 0.0R
                        Dim y As Double = 0.0R
                        selected.GetNode(CInt(index), x, y)
                        rawPoints.Add(New SheetPoint(x, y))
                        log.Invoke("[DEBUG_SPLINE][POINT] Method=GetNode Index=" &
                                   index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=(" & FormatNumber(x) & "," & FormatNumber(y) & ")")
                    Catch ex As Exception
                        log.Invoke("[DEBUG_SPLINE][POINT][ERROR] Method=GetNode Index=" &
                                   index.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                    End Try
                Next

                log.Invoke("[DEBUG_SPLINE][METHOD][TRY] GetPole")
                For index As Integer = 0 To Math.Max(0, Math.Min(poleCount - 1, 20))
                    Try
                        Dim x As Double = 0.0R
                        Dim y As Double = 0.0R
                        selected.GetPole(CInt(index), x, y)
                        rawPoints.Add(New SheetPoint(x, y))
                        log.Invoke("[DEBUG_SPLINE][POINT] Method=GetPole Index=" &
                                   index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=(" & FormatNumber(x) & "," & FormatNumber(y) & ")")
                    Catch ex As Exception
                        log.Invoke("[DEBUG_SPLINE][POINT][ERROR] Method=GetPole Index=" &
                                   index.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                    End Try
                Next

                LogRawPointSummary("DEBUG_SPLINE", name, rawPoints, log)

                If CalculateDistinctPointCount(rawPoints) < 2 Then
                    log.Invoke("[DEBUG_SPLINE][FAILED] La llamada COM no está devolviendo coordenadas; revisar firma o usar otro método SDK")
                End If
            Catch ex As Exception
                log.Invoke("[DEBUG_SPLINE][FAILED] Message=" & ex.Message)
            End Try
        End Sub

        Private Sub DebugOneDVLineCoordinateExtraction(flatView As SolidEdgeDraft.DrawingView,
                                                       log As Action(Of String))
            Try
                Dim lines As SolidEdgeDraft.DVLines2d =
                    CType(flatView.DVLines2d, SolidEdgeDraft.DVLines2d)

                If lines.Count <= 0 Then
                    Return
                End If

                Dim line As SolidEdgeDraft.DVLine2d = CType(lines.Item(1), SolidEdgeDraft.DVLine2d)
                Dim name As String = SafeComProperty(line, "Name")
                Dim keyPointCount As Integer = SafeComIntegerProperty(line, "KeyPointCount")
                log.Invoke("[DEBUG_DVLINE][SELECTED] Name=" & name &
                           " KeyPointCount=" & keyPointCount.ToString(CultureInfo.InvariantCulture))

                Dim startX As Double = 0.0R
                Dim startY As Double = 0.0R
                Dim endX As Double = 0.0R
                Dim endY As Double = 0.0R
                line.GetStartPoint(startX, startY)
                line.GetEndPoint(endX, endY)
                Dim lengthMm As Double = DistanceMm(New SheetPoint(startX, startY), New SheetPoint(endX, endY))
                log.Invoke("[DEBUG_DVLINE][START_END] Start=" & FormatRawPoint(startX, startY, 0.0R) &
                           " End=" & FormatRawPoint(endX, endY, 0.0R) &
                           " LengthMm=" & FormatNumber(lengthMm))
            Catch ex As Exception
                log.Invoke("[DEBUG_DVLINE][FAILED] Message=" & ex.Message)
            End Try
        End Sub

        Private Sub ExtractDirectDVBSplineCurves(flatView As SolidEdgeDraft.DrawingView,
                                                 result As FlatDVGeometryResult,
                                                 log As Action(Of String))
            log.Invoke("[FLAT_DVBSPLINE][SOURCE][TRY] Source=DrawingView.DVBSplineCurves2d")

            Try
                Dim splines As SolidEdgeDraft.DVBSplineCurves2d =
                    CType(flatView.DVBSplineCurves2d, SolidEdgeDraft.DVBSplineCurves2d)
                log.Invoke("[FLAT_DVBSPLINE][SOURCE][OK] Count=" & splines.Count.ToString(CultureInfo.InvariantCulture))

                For index As Integer = 1 To splines.Count
                    Dim spline As SolidEdgeDraft.DVBSplineCurve2d =
                        CType(splines.Item(index), SolidEdgeDraft.DVBSplineCurve2d)
                    Dim curve As FlatCurveInfo = ReadFlatDVSplineCurveInfo(spline, index, log)

                    ExtractDVSplineKeyPoints(flatView, spline, curve, log)

                    If curve.PointsSheet.Count < 2 Then
                        ExtractDVSplineNodes(flatView, spline, curve, log)
                    Else
                        ' Node points add real curve samples and improve diameter estimation when available.
                        ExtractDVSplineNodes(flatView, spline, curve, log)
                    End If

                    If curve.PointsSheet.Count < 2 Then
                        ExtractDVSplinePoles(flatView, spline, curve, log)
                    End If

                    FinalizeFlatCurveInfo(curve)
                    ValidateCurvePointSet(curve, "FLAT_DVBSPLINE", log)
                    result.Splines.Add(curve)
                Next
            Catch ex As Exception
                log.Invoke("[FLAT_DVBSPLINE][SOURCE][ERROR] Message=" & ex.Message)
            End Try
        End Sub

        Private Function ReadFlatDVSplineCurveInfo(spline As SolidEdgeDraft.DVBSplineCurve2d,
                                                   index As Integer,
                                                   log As Action(Of String)) As FlatCurveInfo
            Dim curve As New FlatCurveInfo() With {
                .Index = index,
                .Kind = "DVBSplineCurve2d",
                .Source = "DrawingView.DVBSplineCurves2d",
                .Name = ReadLoggedStringProperty(spline, "Name", index, "FLAT_DVBSPLINE", log),
                .KeyPointCount = ReadLoggedIntegerProperty(spline, "KeyPointCount", index, "FLAT_DVBSPLINE", log),
                .NodeCount = ReadLoggedIntegerProperty(spline, "NodeCount", index, "FLAT_DVBSPLINE", log),
                .PoleCount = ReadLoggedIntegerProperty(spline, "PoleCount", index, "FLAT_DVBSPLINE", log),
                .LengthMm = ReadLoggedDoubleProperty(spline, "Length", index, "FLAT_DVBSPLINE", log) * 1000.0R
            }

            If String.IsNullOrWhiteSpace(curve.Name) Then
                curve.Name = "DVBSplineCurve2d " & index.ToString(CultureInfo.InvariantCulture)
            End If

            Dim rangeText As String = ReadLoggedRange(spline, index, "FLAT_DVBSPLINE", log)
            log.Invoke("[FLAT_DVBSPLINE][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                       " Name=" & curve.Name &
                       " LengthMm=" & FormatNumber(curve.LengthMm) &
                       " KeyPointCount=" & curve.KeyPointCount.ToString(CultureInfo.InvariantCulture) &
                       " NodeCount=" & curve.NodeCount.ToString(CultureInfo.InvariantCulture) &
                       " PoleCount=" & curve.PoleCount.ToString(CultureInfo.InvariantCulture) &
                       " Range=" & rangeText)

            Return curve
        End Function

        Private Sub ExtractDVSplineKeyPoints(flatView As SolidEdgeDraft.DrawingView,
                                             spline As SolidEdgeDraft.DVBSplineCurve2d,
                                             curve As FlatCurveInfo,
                                             log As Action(Of String))
            Dim before As Integer = curve.PointsSheet.Count
            Dim indexBase As String = ExtractDVSplineKeyPointsTyped(flatView, spline, curve, log)

            If curve.PointsSheet.Count = before AndAlso curve.KeyPointCount > 0 Then
                log.Invoke("[FLAT_DVBSPLINE][KEYPOINT][RETRY] Curve=" & curve.Name & " TryingLateBound")
                indexBase = ExtractDVKeyPoints(flatView,
                                               spline,
                                               curve,
                                               curve.KeyPointCount,
                                               "FLAT_DVBSPLINE",
                                               "KEYPOINT",
                                               log)
            End If

            Dim added As Integer = curve.PointsSheet.Count - before

            log.Invoke("[FLAT_DVBSPLINE][KEYPOINT][SUMMARY] Curve=" & curve.Name &
                       " Points=" & added.ToString(CultureInfo.InvariantCulture) &
                       " IndexBase=" & indexBase)
        End Sub

        Private Sub ExtractDVSplineNodes(flatView As SolidEdgeDraft.DrawingView,
                                         spline As SolidEdgeDraft.DVBSplineCurve2d,
                                         curve As FlatCurveInfo,
                                         log As Action(Of String))
            Dim before As Integer = curve.PointsSheet.Count
            Dim indexBase As String = ExtractDVSplineNodesTyped(flatView, spline, curve, log)

            If curve.PointsSheet.Count = before AndAlso curve.NodeCount > 0 Then
                log.Invoke("[FLAT_DVBSPLINE][NODE][RETRY] Curve=" & curve.Name & " TryingLateBound")
                indexBase = ExtractDVIndexedXYPoints(flatView,
                                                     spline,
                                                     curve,
                                                     "GetNode",
                                                     curve.NodeCount,
                                                     "FLAT_DVBSPLINE",
                                                     "NODE",
                                                     log)
            End If

            Dim added As Integer = curve.PointsSheet.Count - before
            log.Invoke("[FLAT_DVBSPLINE][NODE][SUMMARY] Curve=" & curve.Name &
                       " Points=" & added.ToString(CultureInfo.InvariantCulture) &
                       " IndexBase=" & indexBase)
        End Sub

        Private Sub ExtractDVSplinePoles(flatView As SolidEdgeDraft.DrawingView,
                                         spline As SolidEdgeDraft.DVBSplineCurve2d,
                                         curve As FlatCurveInfo,
                                         log As Action(Of String))
            Dim before As Integer = curve.PointsSheet.Count
            Dim indexBase As String = ExtractDVSplinePolesTyped(flatView, spline, curve, log)

            If curve.PointsSheet.Count = before AndAlso curve.PoleCount > 0 Then
                log.Invoke("[FLAT_DVBSPLINE][POLE][RETRY] Curve=" & curve.Name & " TryingLateBound")
                indexBase = ExtractDVIndexedXYPoints(flatView,
                                                     spline,
                                                     curve,
                                                     "GetPole",
                                                     curve.PoleCount,
                                                     "FLAT_DVBSPLINE",
                                                     "POLE",
                                                     log)
            End If

            Dim added As Integer = curve.PointsSheet.Count - before

            If added > 0 Then
                log.Invoke("[FLAT_DVBSPLINE][POLE][WARN] Usando poles como aproximación geométrica")
            End If

            log.Invoke("[FLAT_DVBSPLINE][POLE][SUMMARY] Curve=" & curve.Name &
                       " Points=" & added.ToString(CultureInfo.InvariantCulture) &
                       " IndexBase=" & indexBase)
        End Sub

        Private Function ExtractDVSplineKeyPointsTyped(flatView As SolidEdgeDraft.DrawingView,
                                                       spline As SolidEdgeDraft.DVBSplineCurve2d,
                                                       curve As FlatCurveInfo,
                                                       log As Action(Of String)) As String
            If curve.KeyPointCount <= 0 Then
                Return "none"
            End If

            Dim addedBase0 As Integer =
                ExtractDVSplineKeyPointsTypedForBase(flatView, spline, curve, 0, log)

            If addedBase0 > 0 Then
                Return "0"
            End If

            log.Invoke("[FLAT_DVBSPLINE][KEYPOINT][RETRY] Curve=" & curve.Name & " TryingBase=1")
            Dim addedBase1 As Integer =
                ExtractDVSplineKeyPointsTypedForBase(flatView, spline, curve, 1, log)

            If addedBase1 > 0 Then
                Return "1"
            End If

            Return "none"
        End Function

        Private Function ExtractDVSplineKeyPointsTypedForBase(flatView As SolidEdgeDraft.DrawingView,
                                                              spline As SolidEdgeDraft.DVBSplineCurve2d,
                                                              curve As FlatCurveInfo,
                                                              indexBase As Integer,
                                                              log As Action(Of String)) As Integer
            Dim firstIndex As Integer = If(indexBase = 0, 0, 1)
            Dim lastIndex As Integer = If(indexBase = 0, curve.KeyPointCount - 1, curve.KeyPointCount)
            Dim before As Integer = curve.PointsSheet.Count

            For index As Integer = firstIndex To lastIndex
                log.Invoke("[FLAT_DVBSPLINE][KEYPOINT][TRY] Curve=" & curve.Name &
                           " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Base=" & indexBase.ToString(CultureInfo.InvariantCulture))

                Try
                    Dim x As Double = 0.0R
                    Dim y As Double = 0.0R
                    Dim z As Double = 0.0R
                    Dim keyPointType As SolidEdgeFramework.KeyPointType =
                        CType(0, SolidEdgeFramework.KeyPointType)
                    Dim handleType As Integer = 0
                    spline.GetKeyPoint(CInt(index), x, y, z, keyPointType, handleType)

                    If AddTypedRawPoint(flatView, curve, "FLAT_DVBSPLINE", "KEYPOINT", index, x, y, z, log) Then
                        log.Invoke("[EARLYBOUND][DVBSPLINE][KEYPOINT][OK] Index=" &
                                   index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=" & FormatRawPoint(x, y, z))
                    Else
                        log.Invoke("[FLAT_DVBSPLINE][KEYPOINT][ZERO_WARN] Curve=" & curve.Name &
                                   " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " La llamada no actualizó coordenadas útiles")
                    End If
                Catch ex As Exception
                    log.Invoke("[FLAT_DVBSPLINE][KEYPOINT][ERROR] Curve=" & curve.Name &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Base=" & indexBase.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message)
                End Try
            Next

            Return curve.PointsSheet.Count - before
        End Function

        Private Function ExtractDVSplineNodesTyped(flatView As SolidEdgeDraft.DrawingView,
                                                   spline As SolidEdgeDraft.DVBSplineCurve2d,
                                                   curve As FlatCurveInfo,
                                                   log As Action(Of String)) As String
            Return ExtractDVSplineXYTyped(flatView,
                                          spline,
                                          curve,
                                          "GetNode",
                                          curve.NodeCount,
                                          "NODE",
                                          log)
        End Function

        Private Function ExtractDVSplinePolesTyped(flatView As SolidEdgeDraft.DrawingView,
                                                   spline As SolidEdgeDraft.DVBSplineCurve2d,
                                                   curve As FlatCurveInfo,
                                                   log As Action(Of String)) As String
            Return ExtractDVSplineXYTyped(flatView,
                                          spline,
                                          curve,
                                          "GetPole",
                                          curve.PoleCount,
                                          "POLE",
                                          log)
        End Function

        Private Function ExtractDVSplineXYTyped(flatView As SolidEdgeDraft.DrawingView,
                                                spline As SolidEdgeDraft.DVBSplineCurve2d,
                                                curve As FlatCurveInfo,
                                                methodName As String,
                                                pointCount As Integer,
                                                pointLabel As String,
                                                log As Action(Of String)) As String
            If pointCount <= 0 Then
                Return "none"
            End If

            Dim addedBase0 As Integer =
                ExtractDVSplineXYTypedForBase(flatView, spline, curve, methodName, pointCount, pointLabel, 0, log)

            If addedBase0 > 0 Then
                Return "0"
            End If

            Dim addedBase1 As Integer =
                ExtractDVSplineXYTypedForBase(flatView, spline, curve, methodName, pointCount, pointLabel, 1, log)

            If addedBase1 > 0 Then
                Return "1"
            End If

            Return "none"
        End Function

        Private Function ExtractDVSplineXYTypedForBase(flatView As SolidEdgeDraft.DrawingView,
                                                       spline As SolidEdgeDraft.DVBSplineCurve2d,
                                                       curve As FlatCurveInfo,
                                                       methodName As String,
                                                       pointCount As Integer,
                                                       pointLabel As String,
                                                       indexBase As Integer,
                                                       log As Action(Of String)) As Integer
            Dim firstIndex As Integer = If(indexBase = 0, 0, 1)
            Dim lastIndex As Integer = If(indexBase = 0, pointCount - 1, pointCount)
            Dim before As Integer = curve.PointsSheet.Count

            For index As Integer = firstIndex To lastIndex
                log.Invoke("[FLAT_DVBSPLINE][" & pointLabel & "][TRY] Curve=" & curve.Name &
                           " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Base=" & indexBase.ToString(CultureInfo.InvariantCulture))

                Try
                    Dim x As Double = 0.0R
                    Dim y As Double = 0.0R

                    If methodName = "GetNode" Then
                        spline.GetNode(CInt(index), x, y)
                    Else
                        spline.GetPole(CInt(index), x, y)
                    End If

                    If AddTypedRawPoint(flatView, curve, "FLAT_DVBSPLINE", pointLabel, index, x, y, 0.0R, log) Then
                        log.Invoke("[FLAT_DVBSPLINE][" & pointLabel & "][OK] Curve=" & curve.Name &
                                   " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=(" & FormatNumber(x) & "," & FormatNumber(y) & ")" &
                                   " Sheet=" & FormatPoint(curve.PointsSheet(curve.PointsSheet.Count - 1)))
                    Else
                        log.Invoke("[FLAT_DVBSPLINE][" & pointLabel & "][ZERO_WARN] Curve=" & curve.Name &
                                   " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " La llamada no actualizó coordenadas útiles")
                    End If
                Catch ex As Exception
                    log.Invoke("[FLAT_DVBSPLINE][" & pointLabel & "][ERROR] Curve=" & curve.Name &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message)
                End Try
            Next

            Return curve.PointsSheet.Count - before
        End Function

        Private Function ExtractDVKeyPoints(flatView As SolidEdgeDraft.DrawingView,
                                            member As Object,
                                            curve As FlatCurveInfo,
                                            keyPointCount As Integer,
                                            logPrefix As String,
                                            pointLabel As String,
                                            log As Action(Of String)) As String
            If keyPointCount <= 0 Then
                Return "none"
            End If

            Dim addedBase0 As Integer =
                ExtractDVKeyPointsForBase(flatView, member, curve, keyPointCount, 0, logPrefix, pointLabel, log)

            If addedBase0 > 0 Then
                Return "0"
            End If

            If logPrefix = "FLAT_DVBSPLINE" AndAlso pointLabel = "KEYPOINT" Then
                log.Invoke("[FLAT_DVBSPLINE][KEYPOINT][RETRY] Curve=" & curve.Name & " TryingBase=1")
            End If

            Dim addedBase1 As Integer =
                ExtractDVKeyPointsForBase(flatView, member, curve, keyPointCount, 1, logPrefix, pointLabel, log)

            If addedBase1 > 0 Then
                Return "1"
            End If

            Return "none"
        End Function

        Private Function ExtractDVKeyPointsForBase(flatView As SolidEdgeDraft.DrawingView,
                                                   member As Object,
                                                   curve As FlatCurveInfo,
                                                   keyPointCount As Integer,
                                                   indexBase As Integer,
                                                   logPrefix As String,
                                                   pointLabel As String,
                                                   log As Action(Of String)) As Integer
            Dim firstIndex As Integer = If(indexBase = 0, 0, 1)
            Dim lastIndex As Integer = If(indexBase = 0, keyPointCount - 1, keyPointCount)
            Dim before As Integer = curve.PointsSheet.Count

            For index As Integer = firstIndex To lastIndex
                Dim itemLabel As String = If(curve.Kind = "DVLine2d",
                                             "Index=" & curve.Index.ToString(CultureInfo.InvariantCulture) &
                                             " KeyPointIndex=" & index.ToString(CultureInfo.InvariantCulture),
                                             "Curve=" & curve.Name &
                                             " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                             " Base=" & indexBase.ToString(CultureInfo.InvariantCulture))
                log.Invoke("[" & logPrefix & "][" & pointLabel & "][TRY] " & itemLabel)

                Try
                    Dim args As Object() = New Object() {CLng(index), 0.0R, 0.0R, 0.0R, 0, 0}
                    InvokeComMethod(member, "GetKeyPoint", args)

                    Dim rawX As Double = Convert.ToDouble(args(1), CultureInfo.InvariantCulture)
                    Dim rawY As Double = Convert.ToDouble(args(2), CultureInfo.InvariantCulture)
                    Dim rawZ As Double = Convert.ToDouble(args(3), CultureInfo.InvariantCulture)
                    Dim keyPointType As String = Convert.ToString(args(4), CultureInfo.InvariantCulture)
                    Dim handleType As String = Convert.ToString(args(5), CultureInfo.InvariantCulture)

                    Dim sheetPoint As SheetPoint =
                        ConvertRawDVPointToSheet(flatView,
                                                 curve.Source & "." & pointLabel,
                                                 rawX,
                                                 rawY,
                                                 rawZ,
                                                 log)

                    If sheetPoint Is Nothing Then
                        Throw New InvalidOperationException("Punto rechazado por coordenadas no válidas.")
                    End If

                    AddUniquePoint(curve.PointsSheet, sheetPoint)

                    If curve.Kind = "DVLine2d" Then
                        log.Invoke("[" & logPrefix & "][" & pointLabel & "][OK] Index=" &
                                   curve.Index.ToString(CultureInfo.InvariantCulture) &
                                   " KeyPointIndex=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=" & FormatRawPoint(rawX, rawY, rawZ) &
                                   " Sheet=" & FormatPoint(sheetPoint))
                    Else
                        log.Invoke("[" & logPrefix & "][" & pointLabel & "][OK] Curve=" & curve.Name &
                                   " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=" & FormatRawPoint(rawX, rawY, rawZ) &
                                   " Sheet=" & FormatPoint(sheetPoint) &
                                   " KeyPointType=" & keyPointType &
                                   " HandleType=" & handleType)
                    End If
                Catch ex As Exception
                    If curve.Kind = "DVLine2d" Then
                        log.Invoke("[" & logPrefix & "][" & pointLabel & "][ERROR] Index=" &
                                   curve.Index.ToString(CultureInfo.InvariantCulture) &
                                   " KeyPointIndex=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                    Else
                        log.Invoke("[" & logPrefix & "][" & pointLabel & "][ERROR] Curve=" & curve.Name &
                                   " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Base=" & indexBase.ToString(CultureInfo.InvariantCulture) &
                                   " Message=" & ex.Message)
                    End If
                End Try
            Next

            Return curve.PointsSheet.Count - before
        End Function

        Private Function ExtractDVIndexedXYPoints(flatView As SolidEdgeDraft.DrawingView,
                                                  member As Object,
                                                  curve As FlatCurveInfo,
                                                  methodName As String,
                                                  pointCount As Integer,
                                                  logPrefix As String,
                                                  pointLabel As String,
                                                  log As Action(Of String)) As String
            If pointCount <= 0 Then
                Return "none"
            End If

            Dim addedBase0 As Integer =
                ExtractDVIndexedXYPointsForBase(flatView, member, curve, methodName, pointCount, 0, logPrefix, pointLabel, log)

            If addedBase0 > 0 Then
                Return "0"
            End If

            Dim addedBase1 As Integer =
                ExtractDVIndexedXYPointsForBase(flatView, member, curve, methodName, pointCount, 1, logPrefix, pointLabel, log)

            If addedBase1 > 0 Then
                Return "1"
            End If

            Return "none"
        End Function

        Private Function ExtractDVIndexedXYPointsForBase(flatView As SolidEdgeDraft.DrawingView,
                                                         member As Object,
                                                         curve As FlatCurveInfo,
                                                         methodName As String,
                                                         pointCount As Integer,
                                                         indexBase As Integer,
                                                         logPrefix As String,
                                                         pointLabel As String,
                                                         log As Action(Of String)) As Integer
            Dim firstIndex As Integer = If(indexBase = 0, 0, 1)
            Dim lastIndex As Integer = If(indexBase = 0, pointCount - 1, pointCount)
            Dim before As Integer = curve.PointsSheet.Count

            For index As Integer = firstIndex To lastIndex
                log.Invoke("[" & logPrefix & "][" & pointLabel & "][TRY] Curve=" & curve.Name &
                           " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Base=" & indexBase.ToString(CultureInfo.InvariantCulture))

                Try
                    Dim args As Object() = New Object() {CLng(index), 0.0R, 0.0R}
                    InvokeComMethod(member, methodName, args)

                    Dim rawX As Double = Convert.ToDouble(args(1), CultureInfo.InvariantCulture)
                    Dim rawY As Double = Convert.ToDouble(args(2), CultureInfo.InvariantCulture)
                    Dim sheetPoint As SheetPoint =
                        ConvertRawDVPointToSheet(flatView,
                                                 curve.Source & "." & pointLabel,
                                                 rawX,
                                                 rawY,
                                                 0.0R,
                                                 log)

                    If sheetPoint Is Nothing Then
                        Throw New InvalidOperationException("Punto rechazado por coordenadas no válidas.")
                    End If

                    AddUniquePoint(curve.PointsSheet, sheetPoint)

                    log.Invoke("[" & logPrefix & "][" & pointLabel & "][OK] Curve=" & curve.Name &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Raw=(" & FormatNumber(rawX) & "," & FormatNumber(rawY) & ")" &
                               " Sheet=" & FormatPoint(sheetPoint))
                Catch ex As Exception
                    log.Invoke("[" & logPrefix & "][" & pointLabel & "][ERROR] Curve=" & curve.Name &
                               " Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message)
                End Try
            Next

            Return curve.PointsSheet.Count - before
        End Function

        Private Sub ExtractDirectDVLines(flatView As SolidEdgeDraft.DrawingView,
                                         result As FlatDVGeometryResult,
                                         log As Action(Of String))
            log.Invoke("[FLAT_DVLINE][SOURCE][TRY] Source=DrawingView.DVLines2d")

            Try
                Dim lines As SolidEdgeDraft.DVLines2d =
                    CType(flatView.DVLines2d, SolidEdgeDraft.DVLines2d)
                log.Invoke("[FLAT_DVLINE][SOURCE][OK] Count=" & lines.Count.ToString(CultureInfo.InvariantCulture))

                For index As Integer = 1 To lines.Count
                    Dim line As SolidEdgeDraft.DVLine2d =
                        CType(lines.Item(index), SolidEdgeDraft.DVLine2d)
                    Dim curve As FlatCurveInfo = ReadFlatDVLineInfo(line, index, log)

                    If Not ExtractDVLineStartEnd(flatView, line, curve, log) Then
                        ExtractDVLineKeyPoints(flatView, line, curve, log)
                    End If

                    FinalizeFlatCurveInfo(curve)
                    ValidateCurvePointSet(curve, "FLAT_DVLINE", log)
                    result.Lines.Add(curve)
                Next
            Catch ex As Exception
                log.Invoke("[FLAT_DVLINE][SOURCE][ERROR] Message=" & ex.Message)
            End Try
        End Sub

        Private Sub ExtractDirectDVLineStrings(flatView As SolidEdgeDraft.DrawingView,
                                               result As FlatDVGeometryResult,
                                               log As Action(Of String))
            log.Invoke("[FLAT_DVLINESTRING][SOURCE][TRY] Source=DrawingView.DVLineStrings2d")

            Try
                Dim lineStrings As Object = InvokeComPropertyGet(flatView, "DVLineStrings2d")
                Dim count As Integer = Convert.ToInt32(InvokeComPropertyGet(lineStrings, "Count"), CultureInfo.InvariantCulture)
                log.Invoke("[FLAT_DVLINESTRING][SOURCE][OK] Count=" & count.ToString(CultureInfo.InvariantCulture))

                For index As Integer = 1 To count
                    Dim lineString As Object = InvokeComMethod(lineStrings, "Item", New Object() {index})
                    Dim curve As New FlatCurveInfo() With {
                        .Index = index,
                        .Kind = "DVLineString2d",
                        .Source = "DrawingView.DVLineStrings2d",
                        .Name = ReadLoggedStringProperty(lineString, "Name", index, "FLAT_DVLINESTRING", log),
                        .KeyPointCount = ReadLoggedIntegerProperty(lineString, "KeyPointCount", index, "FLAT_DVLINESTRING", log),
                        .LengthMm = ReadLoggedDoubleProperty(lineString, "Length", index, "FLAT_DVLINESTRING", log) * 1000.0R
                    }

                    If String.IsNullOrWhiteSpace(curve.Name) Then
                        curve.Name = "DVLineString2d " & index.ToString(CultureInfo.InvariantCulture)
                    End If

                    log.Invoke("[FLAT_DVLINESTRING][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Name=" & curve.Name &
                               " KeyPointCount=" & curve.KeyPointCount.ToString(CultureInfo.InvariantCulture) &
                               " LengthPropertyMm=" & FormatNumber(curve.LengthMm))

                    ExtractDVKeyPoints(flatView,
                                       lineString,
                                       curve,
                                       curve.KeyPointCount,
                                       "FLAT_DVLINESTRING",
                                       "KEYPOINT",
                                       log)

                    FinalizeFlatCurveInfo(curve)
                    ValidateCurvePointSet(curve, "FLAT_DVLINESTRING", log)
                    result.Lines.Add(curve)
                Next
            Catch ex As Exception
                log.Invoke("[FLAT_DVLINESTRING][SOURCE][ERROR] Message=" & ex.Message)
            End Try
        End Sub

        Private Sub AuditDirectDVPoints(flatView As SolidEdgeDraft.DrawingView,
                                        log As Action(Of String))
            log.Invoke("[FLAT_DVPOINT][SOURCE][TRY] Source=DrawingView.DVPoints2d")

            Try
                Dim points As Object = InvokeComPropertyGet(flatView, "DVPoints2d")
                Dim count As Integer = Convert.ToInt32(InvokeComPropertyGet(points, "Count"), CultureInfo.InvariantCulture)
                log.Invoke("[FLAT_DVPOINT][SOURCE][OK] Count=" & count.ToString(CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[FLAT_DVPOINT][SOURCE][ERROR] Message=" & ex.Message)
            End Try
        End Sub

        Private Function ReadFlatDVLineInfo(line As SolidEdgeDraft.DVLine2d,
                                            index As Integer,
                                            log As Action(Of String)) As FlatCurveInfo
            Dim curve As New FlatCurveInfo() With {
                .Index = index,
                .Kind = "DVLine2d",
                .Source = "DrawingView.DVLines2d",
                .Name = ReadLoggedStringProperty(line, "Name", index, "FLAT_DVLINE", log),
                .KeyPointCount = ReadLoggedIntegerProperty(line, "KeyPointCount", index, "FLAT_DVLINE", log),
                .LengthMm = ReadLoggedDoubleProperty(line, "Length", index, "FLAT_DVLINE", log) * 1000.0R
            }

            If String.IsNullOrWhiteSpace(curve.Name) Then
                curve.Name = "DVLine2d " & index.ToString(CultureInfo.InvariantCulture)
            End If

            log.Invoke("[FLAT_DVLINE][ITEM] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                       " Name=" & curve.Name &
                       " KeyPointCount=" & curve.KeyPointCount.ToString(CultureInfo.InvariantCulture) &
                       " LengthPropertyMm=" & FormatNumber(curve.LengthMm))
            Return curve
        End Function

        Private Function ExtractDVLineStartEnd(flatView As SolidEdgeDraft.DrawingView,
                                               line As SolidEdgeDraft.DVLine2d,
                                               curve As FlatCurveInfo,
                                               log As Action(Of String)) As Boolean
            log.Invoke("[FLAT_DVLINE][START_END][TRY] Index=" & curve.Index.ToString(CultureInfo.InvariantCulture))

            Try
                Dim startRawX As Double = 0.0R
                Dim startRawY As Double = 0.0R
                Dim endRawX As Double = 0.0R
                Dim endRawY As Double = 0.0R
                line.GetStartPoint(startRawX, startRawY)
                line.GetEndPoint(endRawX, endRawY)

                Dim addedStart As Boolean =
                    AddTypedRawPoint(flatView, curve, "FLAT_DVLINE", "START_END", 0, startRawX, startRawY, 0.0R, log)
                Dim addedEnd As Boolean =
                    AddTypedRawPoint(flatView, curve, "FLAT_DVLINE", "START_END", 1, endRawX, endRawY, 0.0R, log)

                If Not addedStart OrElse Not addedEnd Then
                    log.Invoke("[FLAT_DVLINE][START_END][ZERO_WARN] Index=" &
                               curve.Index.ToString(CultureInfo.InvariantCulture) &
                               " StartRaw=" & FormatRawPoint(startRawX, startRawY, 0.0R) &
                               " EndRaw=" & FormatRawPoint(endRawX, endRawY, 0.0R))
                    Return False
                End If

                Dim startSheet As SheetPoint = curve.PointsSheet(curve.PointsSheet.Count - 2)
                Dim endSheet As SheetPoint = curve.PointsSheet(curve.PointsSheet.Count - 1)

                Dim lengthMm As Double = DistanceMm(startSheet, endSheet)
                curve.LengthMm = Math.Max(curve.LengthMm, lengthMm)

                log.Invoke("[FLAT_DVLINE][START_END][OK] Index=" & curve.Index.ToString(CultureInfo.InvariantCulture) &
                           " StartRaw=" & FormatRawPoint(startRawX, startRawY, 0.0R) &
                           " EndRaw=" & FormatRawPoint(endRawX, endRawY, 0.0R) &
                           " StartSheet=" & FormatPoint(startSheet) &
                           " EndSheet=" & FormatPoint(endSheet) &
                           " LengthMm=" & FormatNumber(lengthMm))
                Return lengthMm > 1.0R
            Catch ex As Exception
                log.Invoke("[FLAT_DVLINE][START_END][ERROR] Index=" &
                           curve.Index.ToString(CultureInfo.InvariantCulture) &
                           " Message=" & ex.Message)
                Return False
            End Try
        End Function

        Private Sub ExtractDVLineKeyPoints(flatView As SolidEdgeDraft.DrawingView,
                                           line As SolidEdgeDraft.DVLine2d,
                                           curve As FlatCurveInfo,
                                           log As Action(Of String))
            ExtractDVLineKeyPointsTyped(flatView, line, curve, log)
        End Sub

        Private Function ExtractDVLineKeyPointsTyped(flatView As SolidEdgeDraft.DrawingView,
                                                     line As SolidEdgeDraft.DVLine2d,
                                                     curve As FlatCurveInfo,
                                                     log As Action(Of String)) As String
            If curve.KeyPointCount <= 0 Then
                Return "none"
            End If

            Dim addedBase0 As Integer =
                ExtractDVLineKeyPointsTypedForBase(flatView, line, curve, 0, log)

            If addedBase0 > 0 Then
                Return "0"
            End If

            Dim addedBase1 As Integer =
                ExtractDVLineKeyPointsTypedForBase(flatView, line, curve, 1, log)

            If addedBase1 > 0 Then
                Return "1"
            End If

            Return "none"
        End Function

        Private Function ExtractDVLineKeyPointsTypedForBase(flatView As SolidEdgeDraft.DrawingView,
                                                            line As SolidEdgeDraft.DVLine2d,
                                                            curve As FlatCurveInfo,
                                                            indexBase As Integer,
                                                            log As Action(Of String)) As Integer
            Dim firstIndex As Integer = If(indexBase = 0, 0, 1)
            Dim lastIndex As Integer = If(indexBase = 0, curve.KeyPointCount - 1, curve.KeyPointCount)
            Dim before As Integer = curve.PointsSheet.Count

            For index As Integer = firstIndex To lastIndex
                log.Invoke("[FLAT_DVLINE][KEYPOINT][TRY] Index=" &
                           curve.Index.ToString(CultureInfo.InvariantCulture) &
                           " KeyPointIndex=" & index.ToString(CultureInfo.InvariantCulture))

                Try
                    Dim x As Double = 0.0R
                    Dim y As Double = 0.0R
                    Dim z As Double = 0.0R
                    Dim keyPointType As SolidEdgeFramework.KeyPointType =
                        CType(0, SolidEdgeFramework.KeyPointType)
                    Dim handleType As Integer = 0
                    line.GetKeyPoint(CInt(index), x, y, z, keyPointType, handleType)

                    If AddTypedRawPoint(flatView, curve, "FLAT_DVLINE", "KEYPOINT", index, x, y, z, log) Then
                        log.Invoke("[FLAT_DVLINE][KEYPOINT][OK] Index=" &
                                   curve.Index.ToString(CultureInfo.InvariantCulture) &
                                   " KeyPointIndex=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " Raw=" & FormatRawPoint(x, y, z) &
                                   " Sheet=" & FormatPoint(curve.PointsSheet(curve.PointsSheet.Count - 1)))
                    Else
                        log.Invoke("[FLAT_DVLINE][KEYPOINT][ZERO_WARN] Index=" &
                                   curve.Index.ToString(CultureInfo.InvariantCulture) &
                                   " KeyPointIndex=" & index.ToString(CultureInfo.InvariantCulture) &
                                   " La llamada no actualizó coordenadas útiles")
                    End If
                Catch ex As Exception
                    log.Invoke("[FLAT_DVLINE][KEYPOINT][ERROR] Index=" &
                               curve.Index.ToString(CultureInfo.InvariantCulture) &
                               " KeyPointIndex=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message)
                End Try
            Next

            Return curve.PointsSheet.Count - before
        End Function

        Private Function AddTypedRawPoint(flatView As SolidEdgeDraft.DrawingView,
                                          curve As FlatCurveInfo,
                                          logPrefix As String,
                                          pointLabel As String,
                                          index As Integer,
                                          rawX As Double,
                                          rawY As Double,
                                          rawZ As Double,
                                          log As Action(Of String)) As Boolean
            curve.RawPointCount += 1

            If IsDefaultRawPoint(rawX, rawY, rawZ) Then
                curve.DefaultRawPointCount += 1
                Return False
            End If

            Dim sheetPoint As SheetPoint =
                ConvertRawDVPointToSheet(flatView,
                                         curve.Source & "." & pointLabel,
                                         rawX,
                                         rawY,
                                         rawZ,
                                         log)

            If sheetPoint Is Nothing Then
                Return False
            End If

            Dim before As Integer = curve.PointsSheet.Count
            AddUniquePoint(curve.PointsSheet, sheetPoint)
            Return curve.PointsSheet.Count > before
        End Function

        Private Shared Function IsDefaultRawPoint(rawX As Double,
                                                  rawY As Double,
                                                  rawZ As Double) As Boolean
            If IsAbsurdCoordinate(rawX) OrElse IsAbsurdCoordinate(rawY) OrElse IsAbsurdCoordinate(rawZ) Then
                Return True
            End If

            Return Math.Abs(rawX) < 0.000000001R AndAlso
                   Math.Abs(rawY) < 0.000000001R AndAlso
                   Math.Abs(rawZ) < 0.000000001R
        End Function

        Private Sub ValidateCurvePointSet(curve As FlatCurveInfo,
                                          logPrefix As String,
                                          log As Action(Of String))
            Dim distinctPoints As Integer = CalculateDistinctPointCount(curve.PointsSheet)
            curve.MaxPairDistanceMm = CalculateMaxPairDistanceMm(curve.PointsSheet)

            log.Invoke("[" & logPrefix & "][POINTS][SUMMARY] Curve=" & curve.Name &
                       " RawPoints=" & curve.RawPointCount.ToString(CultureInfo.InvariantCulture) &
                       " DistinctPoints=" & distinctPoints.ToString(CultureInfo.InvariantCulture) &
                       " MaxPairDistanceMm=" & FormatNumber(curve.MaxPairDistanceMm))

            If distinctPoints < 2 OrElse curve.MaxPairDistanceMm < GetMinimumCurveSpanMm() Then
                curve.IsValid = False
                curve.FailureReason = "Todos los puntos devueltos son iguales o cero."
                log.Invoke("[" & logPrefix & "][POINTS][INVALID] Curve=" & curve.Name &
                           " Motivo=Todos los puntos devueltos son iguales o cero" &
                           " MinSpanMm=" & FormatNumber(GetMinimumCurveSpanMm()) &
                           " MaxPairDistanceMm=" & FormatNumber(curve.MaxPairDistanceMm))
                Return
            End If

            curve.IsValid = True
            curve.FailureReason = String.Empty
        End Sub

        Private Function SelectFlatDVCurves(result As FlatDVGeometryResult,
                                            log As Action(Of String)) As Boolean
            Dim candidates As List(Of FlatCurveInfo) =
                result.Splines.Where(Function(curve) curve.IsValid AndAlso curve.PointsSheet.Count >= 2).
                               OrderByDescending(Function(curve) Math.Max(curve.LengthMm, curve.MaxPairDistanceMm)).
                               ToList()

            For Each curve As FlatCurveInfo In candidates
                log.Invoke("[FLAT_CURVE][CANDIDATE] Name=" & curve.Name &
                           " Kind=" & curve.Kind &
                           " Points=" & curve.PointsSheet.Count.ToString(CultureInfo.InvariantCulture) &
                           " LengthMm=" & FormatNumber(curve.LengthMm) &
                           " Range=" & FormatRange(curve.RangeMinX, curve.RangeMinY, curve.RangeMaxX, curve.RangeMaxY) &
                           " MaxPairDistanceMm=" & FormatNumber(curve.MaxPairDistanceMm))
            Next

            If candidates.Count < 2 Then
                log.Invoke("[FLAT_CURVE][SELECT][ERROR] No se pudieron identificar curva interior/exterior")
                result.IsReliable = False
                result.FailureReason = "No se pudieron identificar curva interior/exterior desde DVBSplineCurves2d."
                Return False
            End If

            Dim first As FlatCurveInfo = candidates(0)
            Dim second As FlatCurveInfo = candidates(1)

            If first.MaxPairDistanceMm >= second.MaxPairDistanceMm Then
                result.OuterCurve = first
                result.InnerCurve = second
            Else
                result.OuterCurve = second
                result.InnerCurve = first
            End If

            log.Invoke("[FLAT_CURVE][SELECT][OUTER] Name=" & result.OuterCurve.Name &
                       " Reason=Mayor rango/distancia máxima entre splines principales")
            log.Invoke("[FLAT_CURVE][SELECT][INNER] Name=" & result.InnerCurve.Name &
                       " Reason=Menor rango/distancia máxima entre las dos splines principales")
            Return True
        End Function

        Private Function CalculateInnerDiameterFromDV(result As FlatDVGeometryResult,
                                                      log As Action(Of String)) As Boolean
            If result.InnerCurve Is Nothing OrElse result.InnerCurve.PointsSheet.Count < 2 Then
                log.Invoke("[INNER_HOLE][DIAMETER][ERROR] Motivo=Curva interior sin puntos suficientes")
                result.IsReliable = False
                result.FailureReason = "Curva interior sin puntos suficientes."
                Return False
            End If

            log.Invoke("[INNER_HOLE][SPLINE][SELECTED] Curve=" & result.InnerCurve.Name &
                       " Points=" & result.InnerCurve.PointsSheet.Count.ToString(CultureInfo.InvariantCulture) &
                       " Reason=Curva interior seleccionada por rango menor")

            Dim bestDistanceMm As Double = 0.0R
            Dim bestHorizontalDistanceMm As Double = 0.0R
            Dim selectedMethod As String = "MaxPairDistance"

            For i As Integer = 0 To result.InnerCurve.PointsSheet.Count - 2
                For j As Integer = i + 1 To result.InnerCurve.PointsSheet.Count - 1
                    Dim p1 As SheetPoint = result.InnerCurve.PointsSheet(i)
                    Dim p2 As SheetPoint = result.InnerCurve.PointsSheet(j)
                    Dim dxMm As Double = Math.Abs(p2.X - p1.X) * 1000.0R
                    Dim dyMm As Double = Math.Abs(p2.Y - p1.Y) * 1000.0R
                    Dim pairDistanceMm As Double = DistanceMm(p1, p2)
                    Dim horizontalRatio As Double =
                        If(pairDistanceMm > 0.000001R, dyMm / pairDistanceMm, Double.MaxValue)
                    log.Invoke("[INNER_HOLE][PAIR][CANDIDATE] P1=" & FormatPoint(p1) &
                               " P2=" & FormatPoint(p2) &
                               " DxMm=" & FormatNumber(dxMm) &
                               " DyMm=" & FormatNumber(dyMm) &
                               " DistanceMm=" & FormatNumber(pairDistanceMm) &
                               " HorizontalRatio=" & FormatNumber(horizontalRatio))

                    If pairDistanceMm > 0.0R AndAlso
                       (dyMm <= 5.0R OrElse horizontalRatio <= 0.05R) Then
                        log.Invoke("[INNER_HOLE][PAIR][HORIZONTAL_CANDIDATE] DistanceMm=" &
                                   FormatNumber(pairDistanceMm))

                        If pairDistanceMm > bestHorizontalDistanceMm Then
                            bestHorizontalDistanceMm = pairDistanceMm
                        End If
                    End If

                    If pairDistanceMm > bestDistanceMm Then
                        bestDistanceMm = pairDistanceMm
                    End If
                Next
            Next

            If bestHorizontalDistanceMm > 0.0R Then
                bestDistanceMm = bestHorizontalDistanceMm
                selectedMethod = "LargestNearHorizontalChord"
                log.Invoke("[INNER_HOLE][PAIR][SELECTED] Method=LargestNearHorizontalChord DistanceMm=" &
                           FormatNumber(bestDistanceMm))
            Else
                log.Invoke("[INNER_HOLE][PAIR][WARN] No hay pareja horizontal clara; usando MaxPairDistance como fallback")
            End If

            result.InnerHoleDiameterMm = bestDistanceMm
            log.Invoke("[INNER_HOLE][DIAMETER][CALC] Method=" & selectedMethod &
                       " DiameterMm=" & FormatNumber(bestDistanceMm))

            If bestDistanceMm <= 0.0R Then
                log.Invoke("[INNER_HOLE][DIAMETER][ERROR] Motivo=Diámetro no positivo")
                result.IsReliable = False
                result.FailureReason = "Diámetro interior calculado no positivo."
                Return False
            End If

            Return True
        End Function

        Private Function SelectOpeningPairingFromFlatDV(result As FlatDVGeometryResult,
                                                        log As Action(Of String)) As FlatOpeningPairing
            Dim validLines As List(Of FlatCurveInfo) =
                result.Lines.Where(Function(line) line.IsValid AndAlso GetFlatCurveLengthMm(line) > 1.0R).
                             OrderByDescending(Function(line) GetFlatCurveLengthMm(line)).
                             ToList()

            For Each line As FlatCurveInfo In validLines
                Dim linePair As Tuple(Of SheetPoint, SheetPoint) = GetFarthestPointPair(line.PointsSheet)
                log.Invoke("[OPENING][LINE][CANDIDATE] Source=" & line.Kind &
                           " Name=" & line.Name &
                           " LengthMm=" & FormatNumber(GetFlatCurveLengthMm(line)) &
                           " AngleDeg=" & FormatNumber(CalculateLineAngleDeg(linePair)))
            Next

            If validLines.Count >= 2 Then
                Dim firstLine As FlatCurveInfo = validLines(0)
                Dim secondLine As FlatCurveInfo = validLines(1)
                log.Invoke("[OPENING][LINE][SELECTED] Line1=" & firstLine.Name &
                           " Line2=" & secondLine.Name &
                           " Reason=Dos líneas DV válidas de mayor longitud")

                Dim line1 As Tuple(Of SheetPoint, SheetPoint) = GetFarthestPointPair(firstLine.PointsSheet)
                Dim line2 As Tuple(Of SheetPoint, SheetPoint) = GetFarthestPointPair(secondLine.PointsSheet)
                result.OpeningLine1Points = line1
                result.OpeningLine2Points = line2

                Return New FlatOpeningPairing() With {
                    .Line1Inner = line1.Item1,
                    .Line1Outer = line1.Item2,
                    .Line2Inner = line2.Item1,
                    .Line2Outer = line2.Item2,
                    .OptionName = "DVLine2d"
                }
            End If

            If result.InnerCurve Is Nothing OrElse result.OuterCurve Is Nothing Then
                Return Nothing
            End If

            Dim innerStart As SheetPoint = result.InnerCurve.PointsSheet(0)
            Dim innerEnd As SheetPoint = result.InnerCurve.PointsSheet(Math.Min(1, result.InnerCurve.PointsSheet.Count - 1))
            Dim outerStart As SheetPoint = result.OuterCurve.PointsSheet(0)
            Dim outerEnd As SheetPoint = result.OuterCurve.PointsSheet(Math.Min(1, result.OuterCurve.PointsSheet.Count - 1))

            Dim aSum As Double = DistanceMm(innerStart, outerStart) + DistanceMm(innerEnd, outerEnd)
            Dim bSum As Double = DistanceMm(innerStart, outerEnd) + DistanceMm(innerEnd, outerStart)

            log.Invoke("[OPENING][SPLINE_ENDPOINTS][PAIRING][TRY_A] Sum=" & FormatNumber(aSum))
            log.Invoke("[OPENING][SPLINE_ENDPOINTS][PAIRING][TRY_B] Sum=" & FormatNumber(bSum))

            If aSum <= bSum Then
                log.Invoke("[OPENING][SPLINE_ENDPOINTS][PAIRING][SELECTED] Option=A")
                result.OpeningLine1Points = Tuple.Create(innerStart, outerStart)
                result.OpeningLine2Points = Tuple.Create(innerEnd, outerEnd)
                Return New FlatOpeningPairing() With {
                    .Line1Inner = innerStart,
                    .Line1Outer = outerStart,
                    .Line2Inner = innerEnd,
                    .Line2Outer = outerEnd,
                    .OptionName = "A"
                }
            End If

            log.Invoke("[OPENING][SPLINE_ENDPOINTS][PAIRING][SELECTED] Option=B")
            result.OpeningLine1Points = Tuple.Create(innerStart, outerEnd)
            result.OpeningLine2Points = Tuple.Create(innerEnd, outerStart)
            Return New FlatOpeningPairing() With {
                .Line1Inner = innerStart,
                .Line1Outer = outerEnd,
                .Line2Inner = innerEnd,
                .Line2Outer = outerStart,
                .OptionName = "B"
            }
        End Function

        Private Sub ValidateFlatDVMeasurement(flatDVGeometry As FlatDVGeometryResult,
                                              expectedDevelopedInnerDiameterMm As Double,
                                              expectedRadialWidthMm As Double)
            If flatDVGeometry Is Nothing OrElse Not flatDVGeometry.IsReliable Then
                FailMeasurement("La medición por DVBSplineCurves2d/DVLines2d no es fiable.")
            End If

            If flatDVGeometry.InnerHoleDiameterMm <= 0.0R Then
                _log.Write("Motivo=InnerHoleDiameterMm incoherente" &
                           " InnerHoleDiameterMm=" & FormatNumber(flatDVGeometry.InnerHoleDiameterMm) &
                           " DiametroInteriorDesarrolladoMm=" & FormatNumber(expectedDevelopedInnerDiameterMm) &
                           " AnchoRadialMm=" & FormatNumber(expectedRadialWidthMm),
                           "INNER_HOLE", "DIAMETER", "ERROR")
                FailMeasurement("Diámetro interior medido por DV geometry incoherente.")
            End If

            If expectedDevelopedInnerDiameterMm > 0.0R AndAlso
               flatDVGeometry.InnerHoleDiameterMm > expectedDevelopedInnerDiameterMm * InnerDiameterDevelopedMaxFactor Then
                _log.Write("Motivo=Diámetro demasiado grande frente al diámetro interior desarrollado" &
                           " InnerHoleDiameterMm=" & FormatNumber(flatDVGeometry.InnerHoleDiameterMm) &
                           " DiametroInteriorDesarrolladoMm=" & FormatNumber(expectedDevelopedInnerDiameterMm) &
                           " LimiteMm=" & FormatNumber(expectedDevelopedInnerDiameterMm * InnerDiameterDevelopedMaxFactor),
                           "INNER_HOLE", "DIAMETER", "ERROR")
                FailMeasurement("Diámetro interior medido por DV geometry incoherente frente al diámetro desarrollado.")
            End If

            _log.Write("InnerHoleDiameterMm=" & FormatNumber(flatDVGeometry.InnerHoleDiameterMm) &
                       " DiametroInteriorDesarrolladoMm=" & FormatNumber(expectedDevelopedInnerDiameterMm) &
                       " AnchoRadialMm=" & FormatNumber(expectedRadialWidthMm),
                       "INNER_HOLE", "DIAMETER", "CHECK", "OK")

            If Not IsOpeningAngleWithinTolerance(flatDVGeometry.OpeningAngleTotalDeg) Then
                _log.Write("AngleDeg=" & FormatNumber(flatDVGeometry.OpeningAngleTotalDeg),
                           "OPENING", "ANGLE", "ERROR")
                FailMeasurement("Ángulo de apertura medido por DV geometry fuera de rango.")
            End If
        End Sub

        Private Function ExtractFlatSplineGeometry(flatView As SolidEdgeDraft.DrawingView,
                                                   sheet As SolidEdgeDraft.Sheet,
                                                   log As Action(Of String)) As FlatSplineGeometryResult
            Dim result As New FlatSplineGeometryResult()

            log.Invoke("[FLAT_SPLINE][AUDIT][START]")

            Try
                Dim graphicMembers As SolidEdgeDraft.GraphicMembers =
                    CType(flatView.GraphicMembers, SolidEdgeDraft.GraphicMembers)

                For index As Integer = 1 To graphicMembers.Count
                    Dim member As Object = graphicMembers.Item(index)
                    Dim name As String = SafeComProperty(member, "Name")
                    Dim kind As String = GetFlatGraphicMemberKind(name)

                    If String.IsNullOrWhiteSpace(kind) Then
                        Continue For
                    End If

                    Dim keyPointCount As Integer = SafeComIntegerProperty(member, "KeyPointCount")
                    Dim lengthMm As Double = SafeComDoubleProperty(member, "Length") * 1000.0R
                    Dim curve As New FlatCurveInfo() With {
                        .Index = index,
                        .Name = name,
                        .Kind = kind,
                        .KeyPointCount = keyPointCount,
                        .LengthMm = lengthMm
                    }

                    log.Invoke("[FLAT_SPLINE][GM][ITEM] Name=" & name &
                               " KeyPointCount=" & keyPointCount.ToString(CultureInfo.InvariantCulture) &
                               " LengthMm=" & FormatNumber(lengthMm))

                    ExtractFlatCurveKeyPoints(flatView, member, curve, log)

                    If kind = "DVBSplineCurve2d" Then
                        ExtractFlatSplineNodesAndPoles(flatView, member, curve, log)
                    End If

                    FinalizeFlatCurveInfo(curve)

                    If curve.PointsSheet.Count >= 2 Then
                        curve.IsValid = True
                        curve.FailureReason = String.Empty
                    Else
                        curve.IsValid = False
                        curve.FailureReason = "No se pudieron extraer keypoints suficientes."
                    End If

                    If kind = "DVLine2d" Then
                        result.Lines.Add(curve)
                    ElseIf kind = "DVBSplineCurve2d" Then
                        result.Curves.Add(curve)
                    End If
                Next
            Catch ex As Exception
                result.IsReliable = False
                result.FailureReason = "No se pudieron recorrer los GraphicMembers de la vista flat."
                log.Invoke("[FLAT_SPLINE][ERROR] " & result.FailureReason & " Message=" & ex.Message)
                Return result
            End Try

            If Not result.Curves.Any(Function(curve) curve.IsValid) AndAlso
               Not result.Lines.Any(Function(line) line.IsValid) Then
                log.Invoke("[FLAT_SPLINE][ERROR] No se pudieron extraer keypoints suficientes")
                result.IsReliable = False
                result.FailureReason = "No se pudieron extraer keypoints de DVBSplineCurve2d/DVLine2d."
                Return result
            End If

            If Not SelectFlatSplineCurves(result, log) Then
                Return result
            End If

            If Not CalculateInnerDiameterFromSpline(result, log) Then
                Return result
            End If

            Dim pairing As FlatOpeningPairing = SelectOpeningPairingFromFlatSpline(result, log)

            If pairing Is Nothing Then
                result.IsReliable = False
                result.FailureReason = "No se pudieron identificar líneas de apertura desde splines/líneas."
                Return result
            End If

            If Not AddOpeningAuxiliaryLines(flatView, pairing, New FlatArcGeometryResult(), log) Then
                result.IsReliable = False
                result.FailureReason = "No se pudieron dibujar líneas auxiliares de apertura."
                Return result
            End If

            result.OpeningAngleTotalDeg = CalculateOpeningAngleFromPairing(pairing)
            log.Invoke("[OPENING][ANGLE][CALC] AngleDeg=" & FormatNumber(result.OpeningAngleTotalDeg))

            If Not IsOpeningAngleWithinTolerance(result.OpeningAngleTotalDeg) Then
                log.Invoke("[OPENING][ANGLE][ERROR] AngleDeg=" & FormatNumber(result.OpeningAngleTotalDeg) &
                           " Motivo=Fuera de rango razonable")
                result.IsReliable = False
                result.FailureReason = "Ángulo de apertura calculado desde splines/líneas fuera de rango."
                Return result
            End If

            result.IsReliable = True
            result.FailureReason = String.Empty
            Return result
        End Function

        Private Sub ExtractFlatCurveKeyPoints(flatView As SolidEdgeDraft.DrawingView,
                                              member As Object,
                                              curve As FlatCurveInfo,
                                              log As Action(Of String))
            log.Invoke("[FLAT_KEYPOINT][START] Member=" & curve.Name &
                       " KeyPointCount=" & curve.KeyPointCount.ToString(CultureInfo.InvariantCulture))

            Dim indices As New List(Of Integer)()

            For index As Integer = 0 To curve.KeyPointCount
                If Not indices.Contains(index) Then
                    indices.Add(index)
                End If
            Next

            For index As Integer = 1 To curve.KeyPointCount
                If Not indices.Contains(index) Then
                    indices.Add(index)
                End If
            Next

            For Each keyPointIndex As Integer In indices
                log.Invoke("[FLAT_KEYPOINT][TRY] Member=" & curve.Name &
                           " Index=" & keyPointIndex.ToString(CultureInfo.InvariantCulture))

                Try
                    Dim args As Object() = New Object() {
                        CLng(keyPointIndex),
                        0.0R,
                        0.0R,
                        0.0R,
                        0,
                        0
                    }
                    InvokeComMethod(member, "GetKeyPoint", args)

                    Dim viewPoint As New SheetPoint(Convert.ToDouble(args(1), CultureInfo.InvariantCulture),
                                                    Convert.ToDouble(args(2), CultureInfo.InvariantCulture))
                    Dim sheetPoint As SheetPoint =
                        ViewPointToSheetPoint(flatView, viewPoint.X, viewPoint.Y)

                    AddUniquePoint(curve.PointsView, viewPoint)
                    AddUniquePoint(curve.PointsSheet, sheetPoint)

                    log.Invoke("[FLAT_KEYPOINT][OK] Member=" & curve.Name &
                               " Index=" & keyPointIndex.ToString(CultureInfo.InvariantCulture) &
                               " View=" & FormatPoint(viewPoint) &
                               " Sheet=" & FormatPoint(sheetPoint))
                Catch ex As Exception
                    log.Invoke("[FLAT_KEYPOINT][ERROR] Member=" & curve.Name &
                               " Index=" & keyPointIndex.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message)
                End Try
            Next

            log.Invoke("[FLAT_KEYPOINT][END] Member=" & curve.Name &
                       " Points=" & curve.PointsSheet.Count.ToString(CultureInfo.InvariantCulture))
        End Sub

        Private Sub ExtractFlatSplineNodesAndPoles(flatView As SolidEdgeDraft.DrawingView,
                                                   member As Object,
                                                   curve As FlatCurveInfo,
                                                   log As Action(Of String))
            Dim initialCount As Integer = curve.PointsSheet.Count

            ExtractIndexedFlatSplinePoints(flatView, member, curve, "GetNode", "NodeCount", log)
            ExtractIndexedFlatSplinePoints(flatView, member, curve, "GetPole", "PoleCount", log)

            If curve.PointsSheet.Count > initialCount Then
                log.Invoke("[INNER_HOLE][SPLINE][SAMPLED] Count=" &
                           curve.PointsSheet.Count.ToString(CultureInfo.InvariantCulture))
            End If
        End Sub

        Private Sub ExtractIndexedFlatSplinePoints(flatView As SolidEdgeDraft.DrawingView,
                                                   member As Object,
                                                   curve As FlatCurveInfo,
                                                   methodName As String,
                                                   countPropertyName As String,
                                                   log As Action(Of String))
            Dim count As Integer = SafeComIntegerProperty(member, countPropertyName)

            If count <= 0 Then
                Return
            End If

            For index As Integer = 0 To count
                Try
                    Dim args As Object() = New Object() {CLng(index), 0.0R, 0.0R}
                    InvokeComMethod(member, methodName, args)
                    Dim viewPoint As New SheetPoint(Convert.ToDouble(args(1), CultureInfo.InvariantCulture),
                                                    Convert.ToDouble(args(2), CultureInfo.InvariantCulture))
                    Dim sheetPoint As SheetPoint =
                        ViewPointToSheetPoint(flatView, viewPoint.X, viewPoint.Y)

                    AddUniquePoint(curve.PointsView, viewPoint)
                    AddUniquePoint(curve.PointsSheet, sheetPoint)
                Catch ex As Exception
                End Try
            Next
        End Sub

        Private Shared Sub FinalizeFlatCurveInfo(curve As FlatCurveInfo)
            If curve.PointsSheet.Count = 0 Then
                Return
            End If

            curve.RangeMinX = curve.PointsSheet.Min(Function(point) point.X)
            curve.RangeMinY = curve.PointsSheet.Min(Function(point) point.Y)
            curve.RangeMaxX = curve.PointsSheet.Max(Function(point) point.X)
            curve.RangeMaxY = curve.PointsSheet.Max(Function(point) point.Y)
            curve.MaxPairDistanceMm = CalculateMaxPairDistanceMm(curve.PointsSheet)

            If curve.LengthMm <= 0.0R Then
                curve.LengthMm = CalculatePolylineLengthMm(curve.PointsSheet)
            End If
        End Sub

        Private Function SelectFlatSplineCurves(result As FlatSplineGeometryResult,
                                                log As Action(Of String)) As Boolean
            Dim candidates As List(Of FlatCurveInfo) =
                result.Curves.Where(Function(curve) curve.IsValid AndAlso curve.PointsSheet.Count >= 2).
                              OrderByDescending(Function(curve) Math.Max(curve.LengthMm, curve.RangeDiagonalMm)).
                              ToList()

            For Each curve As FlatCurveInfo In candidates
                log.Invoke("[FLAT_SPLINE][CANDIDATE] Name=" & curve.Name &
                           " KeyPoints=" & curve.PointsSheet.Count.ToString(CultureInfo.InvariantCulture) &
                           " LengthMm=" & FormatNumber(curve.LengthMm) &
                           " Range=" & FormatRange(curve.RangeMinX, curve.RangeMinY, curve.RangeMaxX, curve.RangeMaxY))
            Next

            If candidates.Count < 2 Then
                log.Invoke("[FLAT_SPLINE][SELECT][ERROR] No se han podido identificar curva exterior e interior")
                result.IsReliable = False
                result.FailureReason = "No se pudieron identificar dos curvas spline principales."
                Return False
            End If

            Dim first As FlatCurveInfo = candidates(0)
            Dim second As FlatCurveInfo = candidates(1)

            If first.RangeDiagonalMm >= second.RangeDiagonalMm Then
                result.OuterCurve = first
                result.InnerCurve = second
            Else
                result.OuterCurve = second
                result.InnerCurve = first
            End If

            log.Invoke("[FLAT_SPLINE][SELECT][OUTER] Name=" & result.OuterCurve.Name &
                       " Reason=Mayor longitud/rango entre splines principales")
            log.Invoke("[FLAT_SPLINE][SELECT][INNER] Name=" & result.InnerCurve.Name &
                       " Reason=Segunda curva principal; menor rango que exterior")
            Return True
        End Function

        Private Function CalculateInnerDiameterFromSpline(result As FlatSplineGeometryResult,
                                                          log As Action(Of String)) As Boolean
            If result.InnerCurve Is Nothing OrElse result.InnerCurve.PointsSheet.Count < 2 Then
                log.Invoke("[FLAT_SPLINE][ERROR] No se pudieron extraer keypoints suficientes")
                result.IsReliable = False
                result.FailureReason = "No hay puntos suficientes en la curva interior."
                Return False
            End If

            log.Invoke("[INNER_HOLE][SPLINE][POINTS] Name=" & result.InnerCurve.Name &
                       " Count=" & result.InnerCurve.PointsSheet.Count.ToString(CultureInfo.InvariantCulture))

            Dim bestDistanceMm As Double = 0.0R

            For i As Integer = 0 To result.InnerCurve.PointsSheet.Count - 2
                For j As Integer = i + 1 To result.InnerCurve.PointsSheet.Count - 1
                    Dim p1 As SheetPoint = result.InnerCurve.PointsSheet(i)
                    Dim p2 As SheetPoint = result.InnerCurve.PointsSheet(j)
                    Dim pairDistanceMm As Double = DistanceMm(p1, p2)

                    log.Invoke("[INNER_HOLE][PAIR][CANDIDATE] P1=" & FormatPoint(p1) &
                               " P2=" & FormatPoint(p2) &
                               " DistanceMm=" & FormatNumber(pairDistanceMm))

                    If pairDistanceMm > bestDistanceMm Then
                        bestDistanceMm = pairDistanceMm
                    End If
                Next
            Next

            If result.InnerCurve.PointsSheet.Count <= 2 Then
                log.Invoke("[INNER_HOLE][DIAMETER][WARN] Diámetro obtenido solo con keypoints; puede requerir muestreo de spline")
            End If

            result.InnerHoleDiameterMm = bestDistanceMm
            log.Invoke("[INNER_HOLE][DIAMETER][CALC] DiameterMm=" & FormatNumber(bestDistanceMm))
            Return bestDistanceMm > 0.0R
        End Function

        Private Function SelectOpeningPairingFromFlatSpline(result As FlatSplineGeometryResult,
                                                            log As Action(Of String)) As FlatOpeningPairing
            Dim validLines As List(Of FlatCurveInfo) =
                result.Lines.Where(Function(line) line.IsValid AndAlso GetFlatCurveLengthMm(line) > 1.0R).
                             ToList()

            For Each line As FlatCurveInfo In validLines
                log.Invoke("[FLAT_LINE][CANDIDATE] Name=" & line.Name &
                           " LengthMm=" & FormatNumber(GetFlatCurveLengthMm(line)) &
                           " Points=" & line.PointsSheet.Count.ToString(CultureInfo.InvariantCulture))
            Next

            If validLines.Count = 2 Then
                log.Invoke("[FLAT_LINE][SELECTED] Name=" & validLines(0).Name)
                log.Invoke("[FLAT_LINE][SELECTED] Name=" & validLines(1).Name)

                Dim line1 As Tuple(Of SheetPoint, SheetPoint) = GetFarthestPointPair(validLines(0).PointsSheet)
                Dim line2 As Tuple(Of SheetPoint, SheetPoint) = GetFarthestPointPair(validLines(1).PointsSheet)
                result.OpeningLine1Points = line1
                result.OpeningLine2Points = line2

                Return New FlatOpeningPairing() With {
                    .Line1Inner = line1.Item1,
                    .Line1Outer = line1.Item2,
                    .Line2Inner = line2.Item1,
                    .Line2Outer = line2.Item2,
                    .OptionName = "DVLine2d"
                }
            End If

            If result.InnerCurve Is Nothing OrElse result.OuterCurve Is Nothing Then
                Return Nothing
            End If

            Dim innerStart As SheetPoint = result.InnerCurve.PointsSheet(0)
            Dim innerEnd As SheetPoint = result.InnerCurve.PointsSheet(Math.Min(1, result.InnerCurve.PointsSheet.Count - 1))
            Dim outerStart As SheetPoint = result.OuterCurve.PointsSheet(0)
            Dim outerEnd As SheetPoint = result.OuterCurve.PointsSheet(Math.Min(1, result.OuterCurve.PointsSheet.Count - 1))

            Dim aD1 As Double = DistanceMm(innerStart, outerStart)
            Dim aD2 As Double = DistanceMm(innerEnd, outerEnd)
            Dim aSum As Double = aD1 + aD2
            Dim bD1 As Double = DistanceMm(innerStart, outerEnd)
            Dim bD2 As Double = DistanceMm(innerEnd, outerStart)
            Dim bSum As Double = bD1 + bD2

            log.Invoke("[OPENING][PAIRING][TRY_A] Sum=" & FormatNumber(aSum))
            log.Invoke("[OPENING][PAIRING][TRY_B] Sum=" & FormatNumber(bSum))

            If aSum <= bSum Then
                log.Invoke("[OPENING][PAIRING][SELECTED] Option=A")
                result.OpeningLine1Points = Tuple.Create(innerStart, outerStart)
                result.OpeningLine2Points = Tuple.Create(innerEnd, outerEnd)
                Return New FlatOpeningPairing() With {
                    .Line1Inner = innerStart,
                    .Line1Outer = outerStart,
                    .Line2Inner = innerEnd,
                    .Line2Outer = outerEnd,
                    .OptionName = "A"
                }
            End If

            log.Invoke("[OPENING][PAIRING][SELECTED] Option=B")
            result.OpeningLine1Points = Tuple.Create(innerStart, outerEnd)
            result.OpeningLine2Points = Tuple.Create(innerEnd, outerStart)
            Return New FlatOpeningPairing() With {
                .Line1Inner = innerStart,
                .Line1Outer = outerEnd,
                .Line2Inner = innerEnd,
                .Line2Outer = outerStart,
                .OptionName = "B"
            }
        End Function

        Private Sub ValidateFlatSplineMeasurement(flatSplineGeometry As FlatSplineGeometryResult,
                                                  expectedRadialWidthMm As Double)
            If flatSplineGeometry Is Nothing OrElse Not flatSplineGeometry.IsReliable Then
                FailMeasurement("La medición por DVBSplineCurve2d/DVLine2d no es fiable.")
            End If

            If flatSplineGeometry.InnerHoleDiameterMm <= 0.0R OrElse
               flatSplineGeometry.InnerHoleDiameterMm >= expectedRadialWidthMm Then
                _log.Write("Motivo=InnerHoleDiameterMm incoherente" &
                           " InnerHoleDiameterMm=" & FormatNumber(flatSplineGeometry.InnerHoleDiameterMm) &
                           " AnchoRadialMm=" & FormatNumber(expectedRadialWidthMm),
                           "FLAT_SPLINE", "CHECK", "ERROR")
                FailMeasurement("Diámetro interior medido por splines/líneas incoherente.")
            End If

            If Not IsOpeningAngleWithinTolerance(flatSplineGeometry.OpeningAngleTotalDeg) Then
                _log.Write("AngleDeg=" & FormatNumber(flatSplineGeometry.OpeningAngleTotalDeg),
                           "OPENING", "ANGLE", "ERROR")
                FailMeasurement("Ángulo de apertura medido por splines/líneas fuera de rango.")
            End If
        End Sub

        Private Sub ValidateGeometryReliability(data As MeasurementGeometryData)
            If data.Lines.Count = 0 Then
                data.IsReliable = False
                data.FailureReason = "No hay líneas válidas en la vista de medición."
            ElseIf data.Circles.Count = 0 AndAlso data.Arcs.Count = 0 AndAlso data.ValidPoints.Count < 2 Then
                data.IsReliable = False
                data.FailureReason = "No hay geometría fiable para el agujero interior."
            Else
                data.IsReliable = True
                data.FailureReason = String.Empty
            End If

            If data.IsReliable Then
                _log.Write(String.Empty, "MEASURE_GEOM", "RELIABILITY", "OK")
            Else
                _log.Write("La vista flat seleccionada no devuelve geometría fiable por API",
                           "MEASURE_VIEW", "FLAT_GEOM", "WARN")
                _log.Write("Motivo=" & data.FailureReason, "MEASURE_GEOM", "RELIABILITY", "ERROR")
                TryDxfGeometryFallback()
                FailMeasurement(data.FailureReason)
            End If
        End Sub

        Private Sub TryDxfGeometryFallback()
            _log.Write(String.Empty, "MEASURE", "FALLBACK_DXF", "TRY")
            _log.Write("No implementado todavía", "MEASURE", "FALLBACK_DXF", "WARN")
        End Sub

        Private Function SelectOpeningEdges(data As MeasurementGeometryData,
                                            expectedRadialWidthMm As Double) As List(Of MeasuredLine)
            Dim candidates As New List(Of MeasuredLine)()
            Dim minLengthMm As Double = expectedRadialWidthMm * 0.5R
            Dim maxLengthMm As Double = expectedRadialWidthMm * 1.5R

            For Each line As MeasuredLine In data.Lines
                If line.LengthMm > minLengthMm AndAlso line.LengthMm < maxLengthMm Then
                    _log.Write("Index=" & line.Index.ToString(CultureInfo.InvariantCulture) &
                               " LengthMm=" & FormatNumber(line.LengthMm) &
                               " ExpectedRadialWidthMm=" & FormatNumber(expectedRadialWidthMm) &
                               " AngleDeg=" & FormatNumber(line.AngleDeg),
                               "OPENING", "EDGE", "CANDIDATE")
                    candidates.Add(line)
                Else
                    _log.Write("Index=" & line.Index.ToString(CultureInfo.InvariantCulture) &
                               " Motivo=Longitud no coherente LengthMm=" & FormatNumber(line.LengthMm) &
                               " ExpectedRadialWidthMm=" & FormatNumber(expectedRadialWidthMm),
                               "OPENING", "EDGE", "REJECT")
                End If
            Next

            Dim selected1 As MeasuredLine = Nothing
            Dim selected2 As MeasuredLine = Nothing
            Dim bestScore As Double = Double.MaxValue

            For i As Integer = 0 To candidates.Count - 1
                For j As Integer = i + 1 To candidates.Count - 1
                    Dim angleDeg As Double = CalculateUndirectedLineAngleDeg(candidates(i), candidates(j))

                    Dim angleLimits As Tuple(Of Double, Double) = GetOpeningAngleLimits(_currentExpectedOpeningAngleDeg)

                    If angleDeg < angleLimits.Item1 OrElse angleDeg > angleLimits.Item2 Then
                        Continue For
                    End If

                    Dim score As Double =
                        Math.Abs(candidates(i).LengthMm - expectedRadialWidthMm) +
                        Math.Abs(candidates(j).LengthMm - expectedRadialWidthMm)

                    If score < bestScore Then
                        bestScore = score
                        selected1 = candidates(i)
                        selected2 = candidates(j)
                    End If
                Next
            Next

            If selected1 Is Nothing OrElse selected2 Is Nothing Then
                _log.Write("Motivo=No hay pareja de bordes con ángulo razonable",
                           "OPENING", "EDGE", "REJECT")
                Return New List(Of MeasuredLine)()
            End If

            _log.Write("Index=" & selected1.Index.ToString(CultureInfo.InvariantCulture),
                       "OPENING", "EDGE", "SELECTED_1")
            _log.Write("Index=" & selected2.Index.ToString(CultureInfo.InvariantCulture),
                       "OPENING", "EDGE", "SELECTED_2")

            Dim measuredRadialWidthMm As Double = (selected1.LengthMm + selected2.LengthMm) / 2.0R
            Dim diffMm As Double = Math.Abs(measuredRadialWidthMm - expectedRadialWidthMm)
            _log.Write("MeasuredMm=" & FormatNumber(measuredRadialWidthMm) &
                       " ExpectedMm=" & FormatNumber(expectedRadialWidthMm) &
                       " DiffMm=" & FormatNumber(diffMm),
                       "DFT", "CHECK", "RADIAL_WIDTH")

            If diffMm <= 0.5R Then
                _log.Write(String.Empty, "DFT", "CHECK", "RADIAL_WIDTH", "OK")
            Else
                _log.Write("La cota del DFT no coincide con AnchoRadialMm",
                           "DFT", "CHECK", "RADIAL_WIDTH", "WARN")
            End If

            Return New List(Of MeasuredLine)() From {selected1, selected2}
        End Function

        Private Function SelectInnerHolePointPair(data As MeasurementGeometryData,
                                                  expectedRadialWidthMm As Double) As PointPair
            Dim points As List(Of SheetPoint) = BuildUniquePoints(data.ValidPoints)
            Dim selected As PointPair = Nothing

            If points.Count < 2 Then
                Return Nothing
            End If

            For i As Integer = 0 To points.Count - 1
                For j As Integer = i + 1 To points.Count - 1
                    Dim pair As New PointPair(points(i), points(j))

                    _log.Write("P1=" & FormatPoint(pair.Point1) &
                               " P2=" & FormatPoint(pair.Point2) &
                               " DistanceMm=" & FormatNumber(pair.DistanceMm),
                               "INNER_HOLE", "PAIR", "CANDIDATE")

                    If pair.DistanceMm <= 0.0R Then
                        _log.Write("DistanceMm=" & FormatNumber(pair.DistanceMm) &
                                   " Motivo=Distancia no positiva",
                                   "INNER_HOLE", "PAIR", "REJECT")
                        Continue For
                    End If

                    If pair.DistanceMm >= expectedRadialWidthMm Then
                        _log.Write("DistanceMm=" & FormatNumber(pair.DistanceMm) &
                                   " Motivo=Distancia igual o mayor que AnchoRadialMm",
                                   "INNER_HOLE", "PAIR", "REJECT")
                        Continue For
                    End If

                    If pair.DistanceMm > expectedRadialWidthMm * InnerDiameterWarningFactor Then
                        _log.Write("DistanceMm=" & FormatNumber(pair.DistanceMm) &
                                   " Motivo=Distancia demasiado próxima al ancho radial",
                                   "INNER_HOLE", "PAIR", "REJECT")
                        Continue For
                    End If

                    If selected Is Nothing OrElse pair.DistanceMm > selected.DistanceMm Then
                        selected = pair
                    End If
                Next
            Next

            If selected IsNot Nothing Then
                ValidateInnerDiameter(selected.DistanceMm, expectedRadialWidthMm)
            End If

            Return selected
        End Function

        Private Shared Function SelectSmallestCircle(circles As IList(Of MeasuredCircle)) As MeasuredCircle
            Return circles.Where(Function(circle) circle.RadiusMm > 0.1R).
                           OrderBy(Function(circle) circle.RadiusMm).
                           FirstOrDefault()
        End Function

        Private Shared Function SelectSmallestArc(arcs As IList(Of MeasuredArc)) As MeasuredArc
            Return arcs.Where(Function(arc) arc.RadiusMm > 0.1R).
                        OrderBy(Function(arc) arc.RadiusMm).
                        FirstOrDefault()
        End Function

        Private Shared Function GetLinePoint(view As SolidEdgeDraft.DrawingView,
                                             line As SolidEdgeDraft.DVLine2d,
                                             isStart As Boolean) As SheetPoint
            Dim xView As Double
            Dim yView As Double

            If isStart Then
                line.GetStartPoint(xView, yView)
            Else
                line.GetEndPoint(xView, yView)
            End If

            Return ViewPointToSheetPoint(view, xView, yView)
        End Function

        Private Shared Function GetArcCenter(view As SolidEdgeDraft.DrawingView,
                                             arc As SolidEdgeDraft.DVArc2d) As SheetPoint
            Dim xView As Double
            Dim yView As Double
            arc.GetCenterPoint(xView, yView)
            Return ViewPointToSheetPoint(view, xView, yView)
        End Function

        Private Shared Function GetCircleCenter(view As SolidEdgeDraft.DrawingView,
                                                circle As SolidEdgeDraft.DVCircle2d) As SheetPoint
            Dim xView As Double
            Dim yView As Double
            circle.GetCenterPoint(xView, yView)
            Return ViewPointToSheetPoint(view, xView, yView)
        End Function

        Private Shared Function GetDvPoint(view As SolidEdgeDraft.DrawingView,
                                           point As SolidEdgeDraft.DVPoint2d) As SheetPoint
            Dim xView As Double
            Dim yView As Double
            point.GetPoint(xView, yView)
            Return ViewPointToSheetPoint(view, xView, yView)
        End Function

        Private Shared Function ViewPointToSheetPoint(view As SolidEdgeDraft.DrawingView,
                                                      xView As Double,
                                                      yView As Double) As SheetPoint
            Dim xSheet As Double
            Dim ySheet As Double
            view.ViewToSheet(xView, yView, xSheet, ySheet)
            Return New SheetPoint(xSheet, ySheet)
        End Function

        Private Shared Function ConvertRawDVPointToSheet(view As SolidEdgeDraft.DrawingView,
                                                         source As String,
                                                         rawX As Double,
                                                         rawY As Double,
                                                         rawZ As Double,
                                                         log As Action(Of String)) As SheetPoint
            If IsAbsurdCoordinate(rawX) OrElse IsAbsurdCoordinate(rawY) OrElse IsAbsurdCoordinate(rawZ) Then
                log.Invoke("[COORD][VIEWTOSHEET][WARN] Coordenada raw no válida; punto descartado Source=" & source &
                           " Raw=" & FormatRawPoint(rawX, rawY, rawZ))
                Return Nothing
            End If

            If IsPointInsideDrawingViewRange(view, rawX, rawY) Then
                Dim directSheetPoint As New SheetPoint(rawX, rawY)
                log.Invoke("[COORD][SHEET_DIRECT] Source=" & source &
                           " Raw=" & FormatRawPoint(rawX, rawY, rawZ) &
                           " Sheet=" & FormatPoint(directSheetPoint))
                Return directSheetPoint
            End If

            Try
                Dim sheetPoint As SheetPoint = ViewPointToSheetPoint(view, rawX, rawY)
                Dim isInsideViewRange As Boolean = IsPointInsideDrawingViewRange(view, rawX, rawY)
                Dim isInsideSheetRange As Boolean = IsPointInsideSheetRange(view, sheetPoint)

                log.Invoke("[COORD][MODE_TEST] Raw=(" & FormatNumber(rawX) & "," & FormatNumber(rawY) & ")" &
                           " IsInsideViewRange=" & isInsideViewRange.ToString(CultureInfo.InvariantCulture) &
                           " ViewToSheet=" & FormatPoint(sheetPoint) &
                           " IsInsideSheetRange=" & isInsideSheetRange.ToString(CultureInfo.InvariantCulture))

                If IsAbsurdCoordinate(sheetPoint.X) OrElse IsAbsurdCoordinate(sheetPoint.Y) Then
                    log.Invoke("[COORD][VIEWTOSHEET][WARN] Coordenada convertida parece fuera de rango; se conserva Raw provisionalmente" &
                               " Source=" & source &
                               " Raw=" & FormatRawPoint(rawX, rawY, rawZ) &
                               " ViewToSheet=" & FormatPoint(sheetPoint))
                    Return New SheetPoint(rawX, rawY)
                End If

                log.Invoke("[COORD][POINT] Source=" & source &
                           " Raw=" & FormatRawPoint(rawX, rawY, rawZ) &
                           " ViewToSheet=" & FormatPoint(sheetPoint))
                Return sheetPoint
            Catch ex As Exception
                log.Invoke("[COORD][VIEWTOSHEET][ERROR] Source=" & source &
                           " Message=" & ex.Message)
                Return New SheetPoint(rawX, rawY)
            End Try
        End Function

        Private Shared Function IsPointInsideDrawingViewRange(view As SolidEdgeDraft.DrawingView,
                                                              x As Double,
                                                              y As Double) As Boolean
            Try
                Dim minX As Double
                Dim minY As Double
                Dim maxX As Double
                Dim maxY As Double
                view.Range(minX, minY, maxX, maxY)
                Return x >= minX AndAlso x <= maxX AndAlso y >= minY AndAlso y <= maxY
            Catch ex As Exception
                Return False
            End Try
        End Function

        Private Shared Function IsPointInsideSheetRange(view As SolidEdgeDraft.DrawingView,
                                                        point As SheetPoint) As Boolean
            Try
                Dim sheet As SolidEdgeDraft.Sheet = CType(view.Sheet, SolidEdgeDraft.Sheet)
                Dim setup As SolidEdgeDraft.SheetSetup = CType(sheet.SheetSetup, SolidEdgeDraft.SheetSetup)
                Return point.X >= 0.0R AndAlso
                       point.Y >= 0.0R AndAlso
                       point.X <= setup.SheetWidth AndAlso
                       point.Y <= setup.SheetHeight
            Catch ex As Exception
                Return False
            End Try
        End Function

        Private Shared Function IsAbsurdCoordinate(value As Double) As Boolean
            Return Double.IsNaN(value) OrElse
                   Double.IsInfinity(value) OrElse
                   Math.Abs(value) > 1.0E+20R
        End Function

        Private Shared Function CalculateUndirectedLineAngleDeg(line1 As MeasuredLine,
                                                                line2 As MeasuredLine) As Double
            Dim diff As Double = Math.Abs(NormalizeAngleDeg(line1.AngleDeg - line2.AngleDeg))

            If diff > 90.0R Then
                diff = 180.0R - diff
            End If

            Return Math.Abs(diff)
        End Function

        Private Shared Function NormalizeAngleDeg(angleDeg As Double) As Double
            Dim result As Double = angleDeg Mod 180.0R

            If result < 0.0R Then
                result += 180.0R
            End If

            Return result
        End Function

        Private Sub BeginGeometryExpectationContext(input As EspiraCalculationInput,
                                                    result As EspiraCalculationResult)
            _currentExpectedRadialWidthMm = If(result Is Nothing, 0.0R, result.AnchoRadialMm)
            _currentExpectedOpeningAngleDeg = If(result Is Nothing, 0.0R, result.AnguloAperturaTotalDeg)
            _currentExpectedDevelopedInnerDiameterMm =
                If(result Is Nothing, 0.0R, result.DiametroInteriorDesarrolladoMm)

            If input Is Nothing OrElse result Is Nothing Then
                Return
            End If

            Dim limits As Tuple(Of Double, Double) = GetOpeningAngleLimits(_currentExpectedOpeningAngleDeg)

            _log.Write("Dext=" & FormatNumber(input.DiametroExteriorMm) &
                       " Dint=" & FormatNumber(input.DiametroInteriorMm) &
                       " Paso=" & FormatNumber(input.PasoMm) &
                       " Espesor=" & FormatNumber(input.EspesorChapaMm),
                       "MEASURE", "GEOM_EXPECT", "INPUT")
            _log.Write("AnchoRadialMm=" & FormatNumber(_currentExpectedRadialWidthMm) &
                       " DiamInteriorDesarrolladoMm=" & FormatNumber(_currentExpectedDevelopedInnerDiameterMm) &
                       " AnguloAperturaCalcDeg=" & FormatNumber(_currentExpectedOpeningAngleDeg) &
                       " AnguloLimiteMinDeg=" & FormatNumber(limits.Item1) &
                       " AnguloLimiteMaxDeg=" & FormatNumber(limits.Item2) &
                       " MinCurveSpanMm=" & FormatNumber(GetMinimumCurveSpanMm()),
                       "MEASURE", "GEOM_EXPECT", "CALC")

            If Not IsOpeningAngleWithinTolerance(_currentExpectedOpeningAngleDeg) Then
                _log.Write("El ángulo de apertura calculado queda fuera del rango fijo histórico (" &
                           FormatNumber(MinimumOpeningAngleDeg) & "-" & FormatNumber(MaximumOpeningAngleDeg) &
                           "°); se usará tolerancia adaptada al cálculo",
                           "MEASURE", "GEOM_EXPECT", "WARN")
            End If
        End Sub

        Private Function GetOpeningAngleLimits(expectedOpeningAngleDeg As Double) As Tuple(Of Double, Double)
            If expectedOpeningAngleDeg <= 0.0R Then
                Return Tuple.Create(MinimumOpeningAngleDeg, MaximumOpeningAngleDeg)
            End If

            Dim minAngle As Double =
                Math.Max(MinimumOpeningAngleDeg, expectedOpeningAngleDeg * OpeningAngleToleranceFactorLow)
            Dim maxAngle As Double =
                Math.Min(175.0R, expectedOpeningAngleDeg * OpeningAngleToleranceFactorHigh + OpeningAngleToleranceOffsetDeg)

            If maxAngle < minAngle + 1.0R Then
                maxAngle = minAngle + 20.0R
            End If

            Return Tuple.Create(minAngle, maxAngle)
        End Function

        Private Function IsOpeningAngleWithinTolerance(angleDeg As Double) As Boolean
            Dim limits As Tuple(Of Double, Double) = GetOpeningAngleLimits(_currentExpectedOpeningAngleDeg)

            If angleDeg < limits.Item1 OrElse angleDeg > limits.Item2 Then
                Return False
            End If

            If Math.Abs(angleDeg - 180.0R) < 0.000001R Then
                Return False
            End If

            Return True
        End Function

        Private Function GetMinimumCurveSpanMm() As Double
            If _currentExpectedRadialWidthMm <= 0.0R Then
                Return MinimumValidLineLengthMm
            End If

            Return Math.Max(MinimumValidLineLengthMm, _currentExpectedRadialWidthMm * 0.02R)
        End Function

        Private Function TryCreateMeasuredDataFromCalculatedGeometry(input As EspiraCalculationInput,
                                                                     result As EspiraCalculationResult,
                                                                     failureReason As String,
                                                                     ByRef measuredData As CorteMeasuredData) As Boolean
            measuredData = Nothing

            If input Is Nothing OrElse result Is Nothing Then
                Return False
            End If

            If result.DiametroInteriorDesarrolladoMm <= 0.0R OrElse result.AnchoRadialMm <= 0.0R Then
                Return False
            End If

            If Not IsOpeningAngleWithinTolerance(result.AnguloAperturaTotalDeg) Then
                _log.Write("No se aplica fallback calculado; ángulo fuera de tolerancia AngleDeg=" &
                           FormatNumber(result.AnguloAperturaTotalDeg),
                           "MEASURE", "FALLBACK_CALC", "REJECT")
                Return False
            End If

            _log.Write("MotivoDFT=" & failureReason, "MEASURE", "FALLBACK_CALC", "WARN")
            _log.Write("InnerHoleDiameterMm=" & FormatNumber(result.DiametroInteriorDesarrolladoMm) &
                       " OpeningAngleTotalDeg=" & FormatNumber(result.AnguloAperturaTotalDeg),
                       "MEASURE", "FALLBACK_CALC", "USE")

            measuredData = CreateMeasuredData(result.DiametroInteriorDesarrolladoMm,
                                              result.AnguloAperturaTotalDeg,
                                              input,
                                              result,
                                              "EspiraCalculator")
            Return True
        End Function

        Private Function BuildGeometryFailureMessage(dftFailureReason As String,
                                                     result As EspiraCalculationResult) As String
            Dim builder As New System.Text.StringBuilder()
            builder.Append(dftFailureReason)

            If result IsNot Nothing AndAlso result.AnguloAperturaTotalDeg > MaximumOpeningAngleDeg Then
                builder.Append(" Ángulo de apertura calculado=")
                builder.Append(FormatNumber(result.AnguloAperturaTotalDeg))
                builder.Append("°; supera el rango fijo histórico de ")
                builder.Append(FormatNumber(MaximumOpeningAngleDeg))
                builder.Append("°. Prueba reducir el paso o revisar diámetros.")
            End If

            Return builder.ToString()
        End Function

        Private Sub ValidateOpeningAngle(angleDeg As Double)
            If Not IsOpeningAngleWithinTolerance(angleDeg) Then
                Dim limits As Tuple(Of Double, Double) = GetOpeningAngleLimits(_currentExpectedOpeningAngleDeg)
                _log.Write("Ángulo fuera de tolerancia AngleDeg=" & FormatNumber(angleDeg) &
                           " Esperado=" & FormatNumber(_currentExpectedOpeningAngleDeg) &
                           " LimiteMin=" & FormatNumber(limits.Item1) &
                           " LimiteMax=" & FormatNumber(limits.Item2),
                           "OPENING", "ANGLE", "ERROR")
                FailMeasurement("Ángulo de apertura fuera de rango razonable.")
            End If
        End Sub

        Private Sub ValidateInnerDiameter(innerDiameterMm As Double,
                                          expectedRadialWidthMm As Double)
            If innerDiameterMm <= 0.0R Then
                _log.Write("Diámetro interior inválido; valor no positivo",
                           "INNER_HOLE", "DIAMETER", "ERROR")
                FailMeasurement("Diámetro interior medido no positivo.")
            End If

            If innerDiameterMm >= expectedRadialWidthMm Then
                _log.Write("Diámetro interior inválido; probablemente se han usado puntos de abertura o ancho radial",
                           "INNER_HOLE", "DIAMETER", "ERROR")
                FailMeasurement("Diámetro interior medido igual o mayor que el ancho radial.")
            End If

            If innerDiameterMm > expectedRadialWidthMm * InnerDiameterWarningFactor Then
                _log.Write("Diámetro interior inválido; demasiado próximo al ancho radial",
                           "INNER_HOLE", "DIAMETER", "ERROR")
                FailMeasurement("Diámetro interior medido demasiado próximo al ancho radial.")
            End If
        End Sub

        Private Sub FailMeasurement(reason As String)
            _log.Write("No se genera PAR de corte automáticamente", "MEASURE", "FAILED")
            _log.Write("Introducir diámetro interior y ángulo de apertura manualmente",
                       "MEASURE", "ACTION_REQUIRED")
            Throw New InvalidOperationException(reason)
        End Sub

        Private Shared Function GetSheetWidth(sheet As SolidEdgeDraft.Sheet) As Double
            Try
                Dim setup As SolidEdgeDraft.SheetSetup =
                    CType(sheet.SheetSetup, SolidEdgeDraft.SheetSetup)
                Dim width As Double = CDbl(setup.SheetWidth)

                If width > 0.0R Then
                    Return width
                End If
            Catch ex As Exception
            End Try

            Return 0.210R
        End Function

        Private Shared Function CalculateGeometryScore(data As MeasurementGeometryData) As Double
            If data Is Nothing Then
                Return 0.0R
            End If

            Return data.Lines.Count * 10.0R +
                   data.Arcs.Count * 6.0R +
                   data.Circles.Count * 8.0R +
                   data.ValidPoints.Count * 1.0R
        End Function

        Private Shared Function CalculateAngleDeg(startPoint As SheetPoint,
                                                  endPoint As SheetPoint) As Double
            Return Math.Atan2(endPoint.Y - startPoint.Y,
                              endPoint.X - startPoint.X) * 180.0R / Math.PI
        End Function

        Private Shared Function ComputeArcFromThreePoints(point1 As SheetPoint,
                                                          point2 As SheetPoint,
                                                          point3 As SheetPoint) As ComputedArc
            Dim a As Double = point1.X * (point2.Y - point3.Y) -
                              point1.Y * (point2.X - point3.X) +
                              point2.X * point3.Y -
                              point3.X * point2.Y

            If Math.Abs(a) < 0.000000001R Then
                Return Nothing
            End If

            Dim b As Double = (point1.X * point1.X + point1.Y * point1.Y) * (point3.Y - point2.Y) +
                              (point2.X * point2.X + point2.Y * point2.Y) * (point1.Y - point3.Y) +
                              (point3.X * point3.X + point3.Y * point3.Y) * (point2.Y - point1.Y)
            Dim c As Double = (point1.X * point1.X + point1.Y * point1.Y) * (point2.X - point3.X) +
                              (point2.X * point2.X + point2.Y * point2.Y) * (point3.X - point1.X) +
                              (point3.X * point3.X + point3.Y * point3.Y) * (point1.X - point2.X)

            Dim center As New SheetPoint(-b / (2.0R * a), -c / (2.0R * a))
            Dim radiusMm As Double = DistanceMm(center, point1)

            Return New ComputedArc() With {
                .CenterPoint = center,
                .RadiusMm = radiusMm,
                .StartAngleDeg = CalculateAngleDeg(center, point1),
                .EndAngleDeg = CalculateAngleDeg(center, point3)
            }
        End Function

        Private Shared Function InvokeComMethod(target As Object,
                                                methodName As String,
                                                Optional args As Object() = Nothing) As Object
            If args Is Nothing Then
                args = New Object() {}
            End If

            Return target.GetType().InvokeMember(methodName,
                                                 BindingFlags.InvokeMethod,
                                                 Nothing,
                                                 target,
                                                 args,
                                                 CultureInfo.InvariantCulture)
        End Function

        Private Shared Function InvokeComPropertyGet(target As Object,
                                                     propertyName As String) As Object
            Return target.GetType().InvokeMember(propertyName,
                                                 BindingFlags.GetProperty,
                                                 Nothing,
                                                 target,
                                                 New Object() {},
                                                 CultureInfo.InvariantCulture)
        End Function

        Private Shared Function InvokeComPoint(target As Object,
                                               methodName As String) As ViewPoint
            Dim args As Object() = New Object() {0.0R, 0.0R}
            InvokeComMethod(target, methodName, args)
            Return New ViewPoint(Convert.ToDouble(args(0), CultureInfo.InvariantCulture),
                                 Convert.ToDouble(args(1), CultureInfo.InvariantCulture))
        End Function

        Private Shared Function SafeComProperty(target As Object,
                                                propertyName As String) As String
            Try
                Dim value As Object = InvokeComPropertyGet(target, propertyName)

                If value Is Nothing Then
                    Return "[NULL]"
                End If

                Return Convert.ToString(value, CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "[NO:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeComIntegerProperty(target As Object,
                                                       propertyName As String) As Integer
            Try
                Return Convert.ToInt32(InvokeComPropertyGet(target, propertyName), CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return 0
            End Try
        End Function

        Private Shared Function SafeComDoubleProperty(target As Object,
                                                      propertyName As String) As Double
            Try
                Return Convert.ToDouble(InvokeComPropertyGet(target, propertyName), CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return 0.0R
            End Try
        End Function

        Private Shared Function ReadLoggedStringProperty(target As Object,
                                                         propertyName As String,
                                                         index As Integer,
                                                         logPrefix As String,
                                                         log As Action(Of String)) As String
            Try
                Dim value As Object = InvokeComPropertyGet(target, propertyName)
                If value Is Nothing Then
                    Return String.Empty
                End If

                Return Convert.ToString(value, CultureInfo.InvariantCulture)
            Catch ex As Exception
                log.Invoke("[" & logPrefix & "][ITEM][WARN] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Property=" & propertyName &
                           " Message=" & ex.Message)
                Return String.Empty
            End Try
        End Function

        Private Shared Function ReadLoggedIntegerProperty(target As Object,
                                                          propertyName As String,
                                                          index As Integer,
                                                          logPrefix As String,
                                                          log As Action(Of String)) As Integer
            Try
                Return Convert.ToInt32(InvokeComPropertyGet(target, propertyName), CultureInfo.InvariantCulture)
            Catch ex As Exception
                log.Invoke("[" & logPrefix & "][ITEM][WARN] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Property=" & propertyName &
                           " Message=" & ex.Message)
                Return 0
            End Try
        End Function

        Private Shared Function ReadLoggedDoubleProperty(target As Object,
                                                         propertyName As String,
                                                         index As Integer,
                                                         logPrefix As String,
                                                         log As Action(Of String)) As Double
            Try
                Return Convert.ToDouble(InvokeComPropertyGet(target, propertyName), CultureInfo.InvariantCulture)
            Catch ex As Exception
                log.Invoke("[" & logPrefix & "][ITEM][WARN] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Property=" & propertyName &
                           " Message=" & ex.Message)
                Return 0.0R
            End Try
        End Function

        Private Shared Function ReadLoggedRange(target As Object,
                                                index As Integer,
                                                logPrefix As String,
                                                log As Action(Of String)) As String
            Try
                Dim args As Object() = New Object() {0.0R, 0.0R, 0.0R, 0.0R}
                InvokeComMethod(target, "Range", args)
                Return FormatRange(Convert.ToDouble(args(0), CultureInfo.InvariantCulture),
                                   Convert.ToDouble(args(1), CultureInfo.InvariantCulture),
                                   Convert.ToDouble(args(2), CultureInfo.InvariantCulture),
                                   Convert.ToDouble(args(3), CultureInfo.InvariantCulture))
            Catch ex As Exception
                log.Invoke("[" & logPrefix & "][ITEM][WARN] Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " Property=Range" &
                           " Message=" & ex.Message)
                Return "(0,0,0,0)"
            End Try
        End Function

        Private Shared Function GetFlatGraphicMemberKind(name As String) As String
            If String.IsNullOrWhiteSpace(name) Then
                Return String.Empty
            End If

            If name.IndexOf("DVBSplineCurve2d", StringComparison.OrdinalIgnoreCase) >= 0 Then
                Return "DVBSplineCurve2d"
            End If

            If name.IndexOf("DVLine2d", StringComparison.OrdinalIgnoreCase) >= 0 Then
                Return "DVLine2d"
            End If

            Return String.Empty
        End Function

        Private Shared Function BuildGraphicMemberCastInfo(member As Object) As String
            Dim casts As New List(Of String)()

            If TryCast(member, SolidEdgeDraft.DVArc2d) IsNot Nothing Then
                casts.Add("DVArc2d")
            End If

            If TryCast(member, SolidEdgeDraft.DVCircle2d) IsNot Nothing Then
                casts.Add("DVCircle2d")
            End If

            If TryCast(member, SolidEdgeDraft.DVLine2d) IsNot Nothing Then
                casts.Add("DVLine2d")
            End If

            If TryCast(member, SolidEdgeDraft.DVBSplineCurve2d) IsNot Nothing Then
                casts.Add("DVBSplineCurve2d")
            End If

            If TryCast(member, SolidEdgeDraft.DVPoint2d) IsNot Nothing Then
                casts.Add("DVPoint2d")
            End If

            If casts.Count = 0 Then
                Return "[NINGUNO]"
            End If

            Return String.Join(",", casts)
        End Function

        Private Shared Function BuildAvailableGraphicMemberProps(member As Object) As String
            Dim available As New List(Of String)()
            Dim propertyNames As String() = New String() {
                "Type",
                "Name",
                "EdgeType",
                "KeyPointCount",
                "Radius",
                "StartAngle",
                "SweepAngle",
                "Length",
                "Style"
            }

            For Each propertyName As String In propertyNames
                Try
                    InvokeComPropertyGet(member, propertyName)
                    available.Add(propertyName)
                Catch ex As Exception
                End Try
            Next

            If available.Count = 0 Then
                Return "[NINGUNA]"
            End If

            Return String.Join(",", available)
        End Function

        Private Shared Function AreSameFlatArc(first As FlatArcInfo,
                                               second As FlatArcInfo) As Boolean
            If first Is Nothing OrElse second Is Nothing Then
                Return False
            End If

            If Math.Abs(first.RadiusMm - second.RadiusMm) > 0.01R Then
                Return False
            End If

            Dim firstCenter As New SheetPoint(first.CenterSheetX, first.CenterSheetY)
            Dim secondCenter As New SheetPoint(second.CenterSheetX, second.CenterSheetY)

            Return DistanceMm(firstCenter, secondCenter) < 0.1R
        End Function

        Private Shared Function ToDoubleArray(value As Object) As Double()
            Dim typed As Double() = TryCast(value, Double())

            If typed IsNot Nothing Then
                Return typed
            End If

            Dim arrayValue As Array = TryCast(value, Array)

            If arrayValue Is Nothing Then
                Return New Double() {}
            End If

            Dim result(arrayValue.Length - 1) As Double

            For index As Integer = 0 To arrayValue.Length - 1
                result(index) = Convert.ToDouble(arrayValue.GetValue(index), CultureInfo.InvariantCulture)
            Next

            Return result
        End Function

        Private Shared Function BuildUniquePoints(points As IList(Of SheetPoint)) As List(Of SheetPoint)
            Dim result As New List(Of SheetPoint)()

            For Each point As SheetPoint In points
                If Not result.Any(Function(existing) DistanceMm(existing, point) < 0.1R) Then
                    result.Add(point)
                End If
            Next

            Return result
        End Function

        Private Shared Function DistanceMm(point1 As SheetPoint, point2 As SheetPoint) As Double
            Dim dx As Double = point2.X - point1.X
            Dim dy As Double = point2.Y - point1.Y
            Return Math.Sqrt(dx * dx + dy * dy) * 1000.0R
        End Function

        Private Shared Sub AddUniquePoint(points As IList(Of SheetPoint),
                                          point As SheetPoint)
            If Not points.Any(Function(existing) DistanceMm(existing, point) < 0.01R) Then
                points.Add(point)
            End If
        End Sub

        Private Shared Function CalculatePolylineLengthMm(points As IList(Of SheetPoint)) As Double
            If points Is Nothing OrElse points.Count < 2 Then
                Return 0.0R
            End If

            Dim total As Double = 0.0R

            For index As Integer = 0 To points.Count - 2
                total += DistanceMm(points(index), points(index + 1))
            Next

            Return total
        End Function

        Private Shared Function GetFlatCurveLengthMm(curve As FlatCurveInfo) As Double
            If curve Is Nothing Then
                Return 0.0R
            End If

            If curve.LengthMm > 0.0R Then
                Return curve.LengthMm
            End If

            Return CalculatePolylineLengthMm(curve.PointsSheet)
        End Function

        Private Shared Function GetFarthestPointPair(points As IList(Of SheetPoint)) As Tuple(Of SheetPoint, SheetPoint)
            Dim bestStart As SheetPoint = points(0)
            Dim bestEnd As SheetPoint = points(Math.Min(1, points.Count - 1))
            Dim bestDistance As Double = -1.0R

            For i As Integer = 0 To points.Count - 2
                For j As Integer = i + 1 To points.Count - 1
                    Dim distance As Double = DistanceMm(points(i), points(j))

                    If distance > bestDistance Then
                        bestDistance = distance
                        bestStart = points(i)
                        bestEnd = points(j)
                    End If
                Next
            Next

            Return Tuple.Create(bestStart, bestEnd)
        End Function

        Private Shared Function CalculateMaxPairDistanceMm(points As IList(Of SheetPoint)) As Double
            If points Is Nothing OrElse points.Count < 2 Then
                Return 0.0R
            End If

            Dim bestDistance As Double = 0.0R

            For i As Integer = 0 To points.Count - 2
                For j As Integer = i + 1 To points.Count - 1
                    bestDistance = Math.Max(bestDistance, DistanceMm(points(i), points(j)))
                Next
            Next

            Return bestDistance
        End Function

        Private Shared Function CalculateDistinctPointCount(points As IList(Of SheetPoint)) As Integer
            If points Is Nothing OrElse points.Count = 0 Then
                Return 0
            End If

            Return BuildUniquePoints(points).Count
        End Function

        Private Shared Sub LogRawPointSummary(prefix As String,
                                              name As String,
                                              points As IList(Of SheetPoint),
                                              log As Action(Of String))
            Dim distinctPoints As Integer = CalculateDistinctPointCount(points)
            Dim maxPairDistanceMm As Double = CalculateMaxPairDistanceMm(points)
            log.Invoke("[" & prefix & "][POINTS][SUMMARY] Name=" & name &
                       " RawPoints=" & If(points Is Nothing, 0, points.Count).ToString(CultureInfo.InvariantCulture) &
                       " DistinctPoints=" & distinctPoints.ToString(CultureInfo.InvariantCulture) &
                       " MaxPairDistanceMm=" & FormatNumber(maxPairDistanceMm))
        End Sub

        Private Shared Function CalculateLineAngleDeg(line As Tuple(Of SheetPoint, SheetPoint)) As Double
            Dim angle As Double =
                Math.Atan2(line.Item2.Y - line.Item1.Y, line.Item2.X - line.Item1.X) * 180.0R / Math.PI

            If angle < 0.0R Then
                angle += 180.0R
            End If

            If angle >= 180.0R Then
                angle -= 180.0R
            End If

            Return angle
        End Function

        Private Shared Function GetFlatViewRange(flatView As SolidEdgeDraft.DrawingView) As FlatViewRange
            Dim minX As Double
            Dim minY As Double
            Dim maxX As Double
            Dim maxY As Double
            flatView.Range(minX, minY, maxX, maxY)

            Return New FlatViewRange() With {
                .MinX = minX,
                .MinY = minY,
                .MaxX = maxX,
                .MaxY = maxY
            }
        End Function

        Private Shared Function IsArcInsideFlatRange(arc As FlatArcInfo,
                                                     flatRange As FlatViewRange) As Boolean
            Const margin As Double = 0.02R

            If arc Is Nothing OrElse flatRange Is Nothing Then
                Return False
            End If

            Dim expandedMinX As Double = flatRange.MinX - margin
            Dim expandedMinY As Double = flatRange.MinY - margin
            Dim expandedMaxX As Double = flatRange.MaxX + margin
            Dim expandedMaxY As Double = flatRange.MaxY + margin

            Dim centerInside As Boolean =
                arc.CenterSheetX >= expandedMinX AndAlso
                arc.CenterSheetX <= expandedMaxX AndAlso
                arc.CenterSheetY >= expandedMinY AndAlso
                arc.CenterSheetY <= expandedMaxY

            Dim rangeIntersects As Boolean =
                arc.RangeMaxX >= expandedMinX AndAlso
                arc.RangeMinX <= expandedMaxX AndAlso
                arc.RangeMaxY >= expandedMinY AndAlso
                arc.RangeMinY <= expandedMaxY

            Return centerInside OrElse rangeIntersects
        End Function

        Private Shared Function GetCenterSheetPoint(arc As FlatArcInfo) As SheetPoint
            Return New SheetPoint(arc.CenterSheetX, arc.CenterSheetY)
        End Function

        Private Shared Function GetStartSheetPoint(arc As FlatArcInfo) As SheetPoint
            Return New SheetPoint(arc.StartSheetX, arc.StartSheetY)
        End Function

        Private Shared Function GetEndSheetPoint(arc As FlatArcInfo) As SheetPoint
            Return New SheetPoint(arc.EndSheetX, arc.EndSheetY)
        End Function

        Private Shared Function IsSamePath(path1 As String, path2 As String) As Boolean
            Return EspiraPathHelper.AreEquivalentPaths(path1, path2)
        End Function

        Private Shared Function IsSameDrawingView(candidate As SolidEdgeDraft.DrawingView,
                                                  selected As SolidEdgeDraft.DrawingView) As Boolean
            If candidate Is Nothing OrElse selected Is Nothing Then
                Return False
            End If

            If candidate Is selected Then
                Return True
            End If

            Try
                Return String.Equals(Convert.ToString(candidate.Name, CultureInfo.InvariantCulture),
                                     Convert.ToString(selected.Name, CultureInfo.InvariantCulture),
                                     StringComparison.OrdinalIgnoreCase)
            Catch ex As Exception
                Return False
            End Try
        End Function

        Private Shared Function SafeSheetName(sheet As SolidEdgeDraft.Sheet,
                                              index As Integer) As String
            Try
                Return Convert.ToString(sheet.Name, CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "SheetIndex=" & index.ToString(CultureInfo.InvariantCulture)
            End Try
        End Function

        Private Shared Function SafeDrawingViewName(drawingView As SolidEdgeDraft.DrawingView,
                                                    Optional index As Integer = 0) As String
            Try
                Dim name As String = Convert.ToString(drawingView.Name, CultureInfo.InvariantCulture)

                If Not String.IsNullOrWhiteSpace(name) Then
                    Return name
                End If
            Catch ex As Exception
            End Try

            If index > 0 Then
                Return index.ToString(CultureInfo.InvariantCulture)
            End If

            Return "[SIN_NOMBRE]"
        End Function

        Private Shared Function SafeDrawingViewModelPath(drawingView As SolidEdgeDraft.DrawingView) As String
            Try
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(drawingView.ModelLink, SolidEdgeDraft.ModelLink)

                If modelLink IsNot Nothing Then
                    Return Convert.ToString(modelLink.FileName, CultureInfo.InvariantCulture)
                End If
            Catch ex As Exception
            End Try

            Return String.Empty
        End Function

        Private Shared Function FormatRange(minX As Double,
                                            minY As Double,
                                            maxX As Double,
                                            maxY As Double) As String
            Return "(" & FormatNumber(minX) & "," &
                   FormatNumber(minY) & "," &
                   FormatNumber(maxX) & "," &
                   FormatNumber(maxY) & ")"
        End Function

        Private Shared Function FormatPoint(point As SheetPoint) As String
            Return "(" & FormatNumber(point.X) & "," & FormatNumber(point.Y) & ")"
        End Function

        Private Shared Function FormatRawPoint(x As Double,
                                               y As Double,
                                               z As Double) As String
            Return "(" & FormatNumber(x) & "," & FormatNumber(y) & "," & FormatNumber(z) & ")"
        End Function

        Private Shared Function FormatNumber(value As Double) As String
            Return value.ToString("0.###", CultureInfo.InvariantCulture)
        End Function

        Private Class MeasurementGeometryData
            Public Property DrawingView As SolidEdgeDraft.DrawingView
            Public Property Sheet As SolidEdgeDraft.Sheet
            Public Property ExpectedRadialWidthMm As Double
            Public Property IsReliable As Boolean
            Public Property FailureReason As String
            Public ReadOnly Property Lines As New List(Of MeasuredLine)()
            Public ReadOnly Property Arcs As New List(Of MeasuredArc)()
            Public ReadOnly Property Circles As New List(Of MeasuredCircle)()
            Public ReadOnly Property Points As New List(Of SheetPoint)()
            Public ReadOnly Property ValidPoints As New List(Of SheetPoint)()
            Public ReadOnly Property ContourPoints As New List(Of SheetPoint)()
        End Class

        Private Class FlatArcInfo
            Public Property Index As Integer
            Public Property Source As String
            Public Property CenterViewX As Double
            Public Property CenterViewY As Double
            Public Property CenterSheetX As Double
            Public Property CenterSheetY As Double
            Public Property RadiusMm As Double
            Public Property StartAngleDeg As Double
            Public Property EndAngleDeg As Double
            Public Property StartViewX As Double
            Public Property StartViewY As Double
            Public Property EndViewX As Double
            Public Property EndViewY As Double
            Public Property StartSheetX As Double
            Public Property StartSheetY As Double
            Public Property EndSheetX As Double
            Public Property EndSheetY As Double
            Public Property RangeMinX As Double
            Public Property RangeMinY As Double
            Public Property RangeMaxX As Double
            Public Property RangeMaxY As Double
            Public Property IsInsideFlatRange As Boolean
            Public Property IsValid As Boolean
            Public Property FailureReason As String
        End Class

        Private Class FlatViewRange
            Public Property MinX As Double
            Public Property MinY As Double
            Public Property MaxX As Double
            Public Property MaxY As Double
        End Class

        Private Class FlatArcGeometryResult
            Public ReadOnly Property Arcs As New List(Of FlatArcInfo)()
            Public Property InnerArc As FlatArcInfo
            Public Property OuterArc As FlatArcInfo
            Public Property OpeningLine1 As Object
            Public Property OpeningLine2 As Object
            Public Property OpeningAngleDeg As Double
            Public Property InnerDiameterMm As Double
            Public Property IsReliable As Boolean
            Public Property FailureReason As String
        End Class

        Private Class FlatCurveInfo
            Public Property Index As Integer
            Public Property Name As String
            Public Property Kind As String
            Public Property Source As String
            Public Property KeyPointCount As Integer
            Public Property NodeCount As Integer
            Public Property PoleCount As Integer
            Public Property LengthMm As Double
            Public ReadOnly Property PointsView As New List(Of SheetPoint)()
            Public ReadOnly Property PointsSheet As New List(Of SheetPoint)()
            Public Property RawPointCount As Integer
            Public Property DefaultRawPointCount As Integer
            Public Property RangeMinX As Double
            Public Property RangeMinY As Double
            Public Property RangeMaxX As Double
            Public Property RangeMaxY As Double
            Public Property MaxPairDistanceMm As Double
            Public Property IsValid As Boolean
            Public Property FailureReason As String

            Public ReadOnly Property RangeDiagonalMm As Double
                Get
                    Dim minPoint As New SheetPoint(RangeMinX, RangeMinY)
                    Dim maxPoint As New SheetPoint(RangeMaxX, RangeMaxY)
                    Return DistanceMm(minPoint, maxPoint)
                End Get
            End Property
        End Class

        Private Class FlatSplineGeometryResult
            Public ReadOnly Property Curves As New List(Of FlatCurveInfo)()
            Public ReadOnly Property Lines As New List(Of FlatCurveInfo)()
            Public Property OuterCurve As FlatCurveInfo
            Public Property InnerCurve As FlatCurveInfo
            Public Property OpeningLine1Points As Tuple(Of SheetPoint, SheetPoint)
            Public Property OpeningLine2Points As Tuple(Of SheetPoint, SheetPoint)
            Public Property InnerHoleDiameterMm As Double
            Public Property OpeningAngleTotalDeg As Double
            Public Property IsReliable As Boolean
            Public Property FailureReason As String
        End Class

        Private Class FlatDVGeometryResult
            Inherits FlatSplineGeometryResult

            Public ReadOnly Property Splines As List(Of FlatCurveInfo)
                Get
                    Return Curves
                End Get
            End Property
        End Class

        Private Class FlatOpeningPairing
            Public Property Line1Inner As SheetPoint
            Public Property Line1Outer As SheetPoint
            Public Property Line2Inner As SheetPoint
            Public Property Line2Outer As SheetPoint
            Public Property OptionName As String
        End Class

        Private Class ViewCandidate
            Public Property Sheet As SolidEdgeDraft.Sheet
            Public Property DrawingView As SolidEdgeDraft.DrawingView
            Public Property SheetName As String
            Public Property ViewName As String
            Public Property ModelPath As String
            Public Property MinX As Double
            Public Property MinY As Double
            Public Property MaxX As Double
            Public Property MaxY As Double
            Public Property Scale As Double
            Public Property GeometryScore As Double
            Public Property GeometryLines As Integer
            Public Property GeometryArcs As Integer
            Public Property GeometryCircles As Integer
            Public Property GeometryPoints As Integer
            Public Property GeometrySplines As Integer
            Public Property OriginalState As MeasurementViewState

            Public ReadOnly Property CenterX As Double
                Get
                    Return (MinX + MaxX) / 2.0R
                End Get
            End Property

            Public ReadOnly Property CenterY As Double
                Get
                    Return (MinY + MaxY) / 2.0R
                End Get
            End Property

            Public ReadOnly Property Width As Double
                Get
                    Return MaxX - MinX
                End Get
            End Property

            Public ReadOnly Property Height As Double
                Get
                    Return MaxY - MinY
                End Get
            End Property

            Public ReadOnly Property Area As Double
                Get
                    Return Width * Height
                End Get
            End Property
        End Class

        Private Class SheetPoint
            Public Sub New(x As Double, y As Double)
                Me.X = x
                Me.Y = y
            End Sub

            Public Property X As Double
            Public Property Y As Double
        End Class

        Private Class ViewPoint
            Public Sub New(x As Double, y As Double)
                Me.X = x
                Me.Y = y
            End Sub

            Public Property X As Double
            Public Property Y As Double
        End Class

        Private Class PointPair
            Public Sub New(point1 As SheetPoint, point2 As SheetPoint)
                Me.Point1 = point1
                Me.Point2 = point2
                DistanceMm = DevelopmentMeasurementService.DistanceMm(point1, point2)
            End Sub

            Public Property Point1 As SheetPoint
            Public Property Point2 As SheetPoint
            Public Property DistanceMm As Double
        End Class

        Private Class MeasuredLine
            Public Property Index As Integer
            Public Property Source As String
            Public Property LineObject As SolidEdgeDraft.DVLine2d
            Public Property StartPoint As SheetPoint
            Public Property EndPoint As SheetPoint
            Public Property LengthMm As Double
            Public Property AngleDeg As Double
        End Class

        Private Class MeasuredArc
            Public Property Index As Integer
            Public Property ArcObject As SolidEdgeDraft.DVArc2d
            Public Property CenterPoint As SheetPoint
            Public Property RadiusMm As Double
            Public Property StartAngleDeg As Double
            Public Property EndAngleDeg As Double
        End Class

        Private Class MeasuredCircle
            Public Property Index As Integer
            Public Property CircleObject As SolidEdgeDraft.DVCircle2d
            Public Property CenterPoint As SheetPoint
            Public Property RadiusMm As Double
        End Class

        Private Class ComputedArc
            Public Property CenterPoint As SheetPoint
            Public Property RadiusMm As Double
            Public Property StartAngleDeg As Double
            Public Property EndAngleDeg As Double
        End Class

        Private Class RangeInfo
            Public Property MinX As Double
            Public Property MinY As Double
            Public Property MaxX As Double
            Public Property MaxY As Double
        End Class
    End Class
End Namespace
