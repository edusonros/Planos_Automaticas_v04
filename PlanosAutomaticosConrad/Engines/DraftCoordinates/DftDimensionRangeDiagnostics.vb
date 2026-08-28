Option Strict Off

Imports System
Imports System.Collections.Generic

Namespace DraftCoordinates
    Public NotInheritable Class DftDimensionRangeDiagnostics
        Private Sub New()
        End Sub

        Public Shared Function ClassifyRawDimensionRange(rawRange As RawDimensionRange,
                                                         view As Object,
                                                         Optional context As DftDimensionRangeDiagnosticContext = Nothing,
                                                         Optional declaredViewIndex As Integer = 0) As DftDimensionRangeClassificationResult
            Dim result As New DftDimensionRangeClassificationResult With {
                .RawRange = rawRange,
                .DrawingView = DftSheetCoordinateResolver.CaptureDrawingViewSnapshot(view, declaredViewIndex)
            }

            result.HypothesisSheet = EvaluateSheetHypothesis(rawRange, context)
            result.HypothesisViewLocal = EvaluateViewLocalHypothesis(rawRange, view, context, declaredViewIndex)

            If result.HypothesisSheet.Success AndAlso Not result.HypothesisViewLocal.Success Then
                result.Classification = DftDimensionRangeClassification.Sheet
                result.ClassificationReason = "Solo la hipótesis Sheet produjo una interpretación válida."
                Return result
            End If

            If result.HypothesisViewLocal.Success AndAlso Not result.HypothesisSheet.Success Then
                result.Classification = DftDimensionRangeClassification.ViewLocal
                result.ClassificationReason = "Solo la hipótesis ViewLocal produjo una interpretación válida."
                Return result
            End If

            If context IsNot Nothing AndAlso context.HasBodySheet Then
                Dim sheetInside = result.HypothesisSheet.Success AndAlso result.HypothesisSheet.InsideBodySheet.HasValue AndAlso result.HypothesisSheet.InsideBodySheet.Value
                Dim viewInside = result.HypothesisViewLocal.Success AndAlso result.HypothesisViewLocal.InsideBodySheet.HasValue AndAlso result.HypothesisViewLocal.InsideBodySheet.Value
                Dim sheetIntersects = result.HypothesisSheet.Success AndAlso result.HypothesisSheet.IntersectsBodySheet.HasValue AndAlso result.HypothesisSheet.IntersectsBodySheet.Value
                Dim viewIntersects = result.HypothesisViewLocal.Success AndAlso result.HypothesisViewLocal.IntersectsBodySheet.HasValue AndAlso result.HypothesisViewLocal.IntersectsBodySheet.Value

                If sheetInside AndAlso Not viewIntersects Then
                    result.Classification = DftDimensionRangeClassification.Sheet
                    result.ClassificationReason = "La hipótesis Sheet queda contenida en BodySheet y la hipótesis ViewLocal ni siquiera intersecta BodySheet."
                    Return result
                End If

                If viewInside AndAlso Not sheetIntersects Then
                    result.Classification = DftDimensionRangeClassification.ViewLocal
                    result.ClassificationReason = "La hipótesis ViewLocal queda contenida en BodySheet y la hipótesis Sheet ni siquiera intersecta BodySheet."
                    Return result
                End If
            End If

            If context IsNot Nothing AndAlso context.HasTargetSheet Then
                Dim sheetContainsTarget = result.HypothesisSheet.Success AndAlso result.HypothesisSheet.ContainsTargetSheet.HasValue AndAlso result.HypothesisSheet.ContainsTargetSheet.Value
                Dim viewContainsTarget = result.HypothesisViewLocal.Success AndAlso result.HypothesisViewLocal.ContainsTargetSheet.HasValue AndAlso result.HypothesisViewLocal.ContainsTargetSheet.Value
                If sheetContainsTarget Xor viewContainsTarget Then
                    result.Classification = If(sheetContainsTarget, DftDimensionRangeClassification.Sheet, DftDimensionRangeClassification.ViewLocal)
                    result.ClassificationReason = "Solo una hipótesis contiene TargetSheet dentro del rango interpretado."
                    Return result
                End If
            End If

            result.Classification = DftDimensionRangeClassification.Unknown
            result.ClassificationReason = "La evidencia diagnóstica no permite certificar Sheet ni ViewLocal con seguridad."
            Return result
        End Function

        Private Shared Function EvaluateSheetHypothesis(rawRange As RawDimensionRange,
                                                        context As DftDimensionRangeDiagnosticContext) As DftDimensionRangeHypothesisEvaluation
            Dim eval As New DftDimensionRangeHypothesisEvaluation With {
                .HypothesisName = "HIPOTESIS_A_RANGE_YA_EN_SHEET",
                .AssumedSpace = DftCoordinateSpace.Sheet,
                .Success = True,
                .SheetRange = New SheetRange(rawRange.MinX, rawRange.MinY, rawRange.MaxX, rawRange.MaxY),
                .TransformDiagnostic = New DftCoordinateRangeDiagnostic With {
                    .SourceSpace = DftCoordinateSpace.Sheet,
                    .DestinationSpace = DftCoordinateSpace.Sheet,
                    .SourceMinX = rawRange.MinX,
                    .SourceMinY = rawRange.MinY,
                    .SourceMaxX = rawRange.MaxX,
                    .SourceMaxY = rawRange.MaxY,
                    .ResultMinX = rawRange.MinX,
                    .ResultMinY = rawRange.MinY,
                    .ResultMaxX = rawRange.MaxX,
                    .ResultMaxY = rawRange.MaxY,
                    .MethodUsed = "Identity assumption (diagnostic only)",
                    .Success = True
                }
            }
            eval.Evidence.Add("Se interpreta RawDimensionRange directamente como SheetRange solo dentro del diagnóstico.")
            ApplyContextEvidence(eval, context)
            Return eval
        End Function

        Private Shared Function EvaluateViewLocalHypothesis(rawRange As RawDimensionRange,
                                                            view As Object,
                                                            context As DftDimensionRangeDiagnosticContext,
                                                            declaredViewIndex As Integer) As DftDimensionRangeHypothesisEvaluation
            Dim eval As New DftDimensionRangeHypothesisEvaluation With {
                .HypothesisName = "HIPOTESIS_B_RANGE_EN_VIEWLOCAL",
                .AssumedSpace = DftCoordinateSpace.ViewLocal,
                .TransformDiagnostic = New DftCoordinateRangeDiagnostic()
            }

            Dim sheetRange As SheetRange
            If Not DftSheetCoordinateResolver.TryViewRangeToSheet(view, rawRange.AsViewRangeForDiagnosticsOnly(), sheetRange, eval.TransformDiagnostic, declaredViewIndex) Then
                eval.Success = False
                eval.FailureReason = eval.TransformDiagnostic.FailureReason
                eval.Evidence.Add("No fue posible convertir RawDimensionRange tratado temporalmente como ViewRange.")
                Return eval
            End If

            eval.Success = True
            eval.SheetRange = sheetRange
            eval.Evidence.Add("Se trató RawDimensionRange como ViewRange solo dentro del diagnóstico y se transformaron sus cuatro esquinas con ViewToSheet.")
            ApplyContextEvidence(eval, context)
            Return eval
        End Function

        Private Shared Sub ApplyContextEvidence(eval As DftDimensionRangeHypothesisEvaluation,
                                                context As DftDimensionRangeDiagnosticContext)
            If eval Is Nothing OrElse Not eval.Success OrElse context Is Nothing Then Return

            If context.HasBodySheet Then
                eval.InsideBodySheet = context.BodySheet.ContainsRange(eval.SheetRange)
                eval.IntersectsBodySheet = context.BodySheet.Intersects(eval.SheetRange)
                eval.DistanceFromBodyCenter = Distance(eval.SheetRange.Center, context.BodySheet.Center)
                eval.Evidence.Add("BodySheet.ContainsRange=" & eval.InsideBodySheet.Value.ToString())
                eval.Evidence.Add("BodySheet.Intersects=" & eval.IntersectsBodySheet.Value.ToString())
                eval.Evidence.Add("DistanceToBodyCenter=" & eval.DistanceFromBodyCenter.ToString("0.######", Globalization.CultureInfo.InvariantCulture))
            End If

            If context.HasTargetSheet Then
                eval.ContainsTargetSheet = eval.SheetRange.ContainsPoint(context.TargetSheet)
                eval.DistanceFromTargetToRangeCenter = Distance(eval.SheetRange.Center, context.TargetSheet)
                eval.Evidence.Add("ContainsTargetSheet=" & eval.ContainsTargetSheet.Value.ToString())
                eval.Evidence.Add("DistanceTargetToRangeCenter=" & eval.DistanceFromTargetToRangeCenter.ToString("0.######", Globalization.CultureInfo.InvariantCulture))
            End If

            If context.KnownGeometrySheetPoints IsNot Nothing AndAlso context.KnownGeometrySheetPoints.Count > 0 Then
                Dim best As Double = Double.PositiveInfinity
                For Each point In context.KnownGeometrySheetPoints
                    Dim candidate = Distance(eval.SheetRange.Center, point)
                    If candidate < best Then best = candidate
                Next
                If Not Double.IsInfinity(best) Then
                    eval.DistanceFromNearestKnownGeometryPointToRangeCenter = best
                    eval.Evidence.Add("DistanceNearestKnownGeometryToRangeCenter=" & best.ToString("0.######", Globalization.CultureInfo.InvariantCulture))
                End If
            End If
        End Sub

        Private Shared Function Distance(a As SheetPoint, b As SheetPoint) As Double
            Return Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)))
        End Function
    End Class
End Namespace
