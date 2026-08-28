Option Strict Off

Imports System
Imports System.Globalization
Imports Microsoft.VisualBasic
Imports SolidEdgeFrameworkSupport

Namespace SdkMethodTests

    Public Enum SdkCoordinateTransformSource
        ReusedExistingEngine
        LocalSdkTestTransform
        MissingTransform
    End Enum

    Public Class SdkSheetPointTransformResult
        Public Property RawX As Double = Double.NaN
        Public Property RawY As Double = Double.NaN
        Public Property SheetX As Double = Double.NaN
        Public Property SheetY As Double = Double.NaN
        Public Property TransformSource As SdkCoordinateTransformSource = SdkCoordinateTransformSource.MissingTransform
        Public Property TransformStatus As String = "NotApplied"
        Public Property DistanceToViewCenter As Double = Double.NaN
        Public Property InsideReasonableZone As Boolean
        Public Property Notes As String
    End Class

    ''' <summary>
    ''' Transformacion view/raw -> sheet usando DrawingView.ViewToSheet,
    ''' mismo patron que CleanDimensioningEngineV1 y DrawingViewGeometryExtractor.
    ''' </summary>
    Public NotInheritable Class SdkDrawingViewCoordinateTransform
        Private Sub New()
        End Sub

        Public Shared Function TryViewToSheet(view As Object,
                                              rawX As Double,
                                              rawY As Double,
                                              ByRef sheetX As Double,
                                              ByRef sheetY As Double) As Boolean
            sheetX = Double.NaN
            sheetY = Double.NaN
            If view Is Nothing OrElse Not AreFinite(rawX, rawY) Then Return False

            Try
                Dim dv = TryCast(view, SolidEdgeDraft.DrawingView)
                If dv IsNot Nothing Then
                    dv.ViewToSheet(rawX, rawY, sheetX, sheetY)
                    Return AreFinite(sheetX, sheetY)
                End If
            Catch
            End Try

            Try
                CallByName(view, "ViewToSheet", CallType.Method, rawX, rawY, sheetX, sheetY)
                Return AreFinite(sheetX, sheetY)
            Catch
                Return False
            End Try
        End Function

        Public Shared Function TryTransformViewPoint(view As Object,
                                                   rawX As Double,
                                                   rawY As Double,
                                                   viewInfo As SdkDimensionViewInfo) As SdkSheetPointTransformResult
            Dim result As New SdkSheetPointTransformResult With {
                .RawX = rawX,
                .RawY = rawY,
                .TransformSource = SdkCoordinateTransformSource.ReusedExistingEngine
            }

            Dim sheetX As Double = 0R
            Dim sheetY As Double = 0R
            If TryViewToSheet(view, rawX, rawY, sheetX, sheetY) Then
                result.SheetX = sheetX
                result.SheetY = sheetY
                result.TransformStatus = "Ok"
            Else
                result.TransformStatus = "Invalid"
                result.TransformSource = SdkCoordinateTransformSource.MissingTransform
                result.Notes = "ViewToSheet fallo para raw=(" & Fmt(rawX) & "," & Fmt(rawY) & ")"
                Return result
            End If

            ApplyZoneValidation(result, viewInfo)
            Return result
        End Function

        Public Shared Function TryBuildLineProximityPoint(view As Object,
                                                          line As DrawingViewLineInfo,
                                                          viewInfo As SdkDimensionViewInfo) As SdkSheetPointTransformResult
            If line Is Nothing Then
                Return New SdkSheetPointTransformResult With {
                    .TransformStatus = "Invalid",
                    .TransformSource = SdkCoordinateTransformSource.MissingTransform,
                    .Notes = "line_missing"
                }
            End If

            Dim rawX = (line.ViewX1 + line.ViewX2) * 0.5R
            Dim rawY = (line.ViewY1 + line.ViewY2) * 0.5R
            Dim result = TryTransformViewPoint(view, rawX, rawY, viewInfo)
            If result.TransformStatus = "Ok" Then
                result.Notes = "line_mid_raw_to_sheet"
            End If
            Return result
        End Function

        Public Shared Function TryBuildCircleProximityPoint(view As Object,
                                                            circle As DrawingViewCircleInfo,
                                                            viewInfo As SdkDimensionViewInfo) As SdkSheetPointTransformResult
            If circle Is Nothing Then
                Return New SdkSheetPointTransformResult With {
                    .TransformStatus = "Invalid",
                    .TransformSource = SdkCoordinateTransformSource.MissingTransform,
                    .Notes = "circle_missing"
                }
            End If

            Dim result = TryTransformViewPoint(view, circle.ViewCenterX, circle.ViewCenterY, viewInfo)
            If result.TransformStatus = "Ok" Then
                result.Notes = "circle_center_raw_to_sheet"
            End If
            Return result
        End Function

        Public Shared Function TryBuildLineIntersectionPoint(view As Object,
                                                             horizontal As DrawingViewLineInfo,
                                                             vertical As DrawingViewLineInfo,
                                                             viewInfo As SdkDimensionViewInfo) As SdkSheetPointTransformResult
            If horizontal Is Nothing OrElse vertical Is Nothing Then
                Return New SdkSheetPointTransformResult With {
                    .TransformStatus = "Invalid",
                    .TransformSource = SdkCoordinateTransformSource.MissingTransform,
                    .Notes = "intersection_lines_missing"
                }
            End If

            Dim rawX = (vertical.ViewX1 + vertical.ViewX2) * 0.5R
            Dim rawY = (horizontal.ViewY1 + horizontal.ViewY2) * 0.5R
            Dim result = TryTransformViewPoint(view, rawX, rawY, viewInfo)
            If result.TransformStatus = "Ok" Then
                result.Notes = "line_intersection_raw_to_sheet"
            End If
            Return result
        End Function

        Public Shared Function TryBuildCornerPoint(view As Object,
                                                   corner As SdkIntersectionCornerCandidate,
                                                   viewInfo As SdkDimensionViewInfo) As SdkSheetPointTransformResult
            If corner Is Nothing Then
                Return New SdkSheetPointTransformResult With {
                    .TransformStatus = "Invalid",
                    .TransformSource = SdkCoordinateTransformSource.MissingTransform,
                    .Notes = "corner_missing"
                }
            End If

            If corner.HorizontalLine IsNot Nothing AndAlso corner.VerticalLine IsNot Nothing Then
                Return TryBuildLineIntersectionPoint(view, corner.HorizontalLine, corner.VerticalLine, viewInfo)
            End If

            Return TryTransformViewPoint(view, corner.RawX, corner.RawY, viewInfo)
        End Function

        Public Shared Sub ApplyTransformToTrial(trial As SdkDimensionTrialRecord,
                                              label As String,
                                              transform As SdkSheetPointTransformResult,
                                              Optional setB As Boolean = False)
            If trial Is Nothing OrElse transform Is Nothing Then Return
            If setB Then
                trial.RawXB = transform.RawX
                trial.RawYB = transform.RawY
                trial.SheetXB = transform.SheetX
                trial.SheetYB = transform.SheetY
            Else
                trial.RawXA = transform.RawX
                trial.RawYA = transform.RawY
                trial.SheetXA = transform.SheetX
                trial.SheetYA = transform.SheetY
            End If
            trial.TransformSource = transform.TransformSource.ToString()
            trial.TransformStatus = transform.TransformStatus
            trial.DistanceToViewCenter = transform.DistanceToViewCenter
            If String.IsNullOrWhiteSpace(trial.Notes) Then
                trial.Notes = label & ":" & If(transform.Notes, "")
            End If
        End Sub

        Private Shared Sub ApplyZoneValidation(result As SdkSheetPointTransformResult, viewInfo As SdkDimensionViewInfo)
            If result Is Nothing OrElse viewInfo Is Nothing Then Return
            If result.TransformStatus <> "Ok" Then Return

            Dim centerX = (viewInfo.SheetBBoxMinX + viewInfo.SheetBBoxMaxX) * 0.5R
            Dim centerY = (viewInfo.SheetBBoxMinY + viewInfo.SheetBBoxMaxY) * 0.5R
            result.DistanceToViewCenter = Distance(result.SheetX, result.SheetY, centerX, centerY)

            If Double.IsNaN(viewInfo.SheetBBoxMinX) OrElse Double.IsNaN(viewInfo.SheetBBoxMaxX) Then
                result.InsideReasonableZone = True
                Return
            End If

            Dim span = Math.Max(Math.Abs(viewInfo.SheetBBoxMaxX - viewInfo.SheetBBoxMinX),
                                Math.Abs(viewInfo.SheetBBoxMaxY - viewInfo.SheetBBoxMinY))
            Dim margin = Math.Max(span * 0.75R, 0.05R)
            result.InsideReasonableZone =
                result.SheetX >= viewInfo.SheetBBoxMinX - margin AndAlso
                result.SheetX <= viewInfo.SheetBBoxMaxX + margin AndAlso
                result.SheetY >= viewInfo.SheetBBoxMinY - margin AndAlso
                result.SheetY <= viewInfo.SheetBBoxMaxY + margin

            If Not result.InsideReasonableZone Then
                result.TransformStatus = "Invalid"
                result.Notes = If(result.Notes, "") & "|outside_sheet_bbox"
            End If
        End Sub

        Private Shared Function AreFinite(ParamArray values As Double()) As Boolean
            If values Is Nothing Then Return False
            For Each value In values
                If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
            Next
            Return True
        End Function

        Private Shared Function Distance(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As Double
            Dim dx = x2 - x1
            Dim dy = y2 - y1
            Return Math.Sqrt((dx * dx) + (dy * dy))
        End Function

        Public Shared Sub EvaluateCreatedDimensionRange(dimObj As Object,
                                                        view As SdkDimensionViewInfo,
                                                        trial As SdkDimensionTrialRecord)
            If dimObj Is Nothing OrElse view Is Nothing OrElse trial Is Nothing Then Return

            SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)

            Dim minX As Double = 0R, minY As Double = 0R, maxX As Double = 0R, maxY As Double = 0R
            If Not TryReadDimensionRange(dimObj, minX, minY, maxX, maxY) Then Return

            trial.DimRangeMinX = minX
            trial.DimRangeMinY = minY
            trial.DimRangeMaxX = maxX
            trial.DimRangeMaxY = maxY

            Dim width = Math.Abs(maxX - minX)
            Dim height = Math.Abs(maxY - minY)
            trial.DimRangeDegenerate = (width + height) <= 0.000001R
            trial.DimRangeSheetSafe = IsRangeInsideBBox(minX, minY, maxX, maxY, width, height,
                view.SheetBBoxMinX, view.SheetBBoxMinY, view.SheetBBoxMaxX, view.SheetBBoxMaxY, 0.75R, 1.5R, 3.0R, 5.0R)
            trial.DimRangeRawSafe = IsRangeInsideBBox(minX, minY, maxX, maxY, width, height,
                view.RawBBoxMinX, view.RawBBoxMinY, view.RawBBoxMaxX, view.RawBBoxMaxY, 0.35R, 0.6R, 2.0R, 3.0R)
        End Sub

        ''' <summary>Lee Dimension.Range con COM tipado (ByRef). CallByName devuelve (0,0)-(0,0).</summary>
        Public Shared Function TryReadDimensionRange(dimObj As Object,
                                                     ByRef minX As Double,
                                                     ByRef minY As Double,
                                                     ByRef maxX As Double,
                                                     ByRef maxY As Double,
                                                     Optional ByRef methodUsed As String = "",
                                                     Optional ByRef failureReason As String = "") As Boolean
            minX = 0R : minY = 0R : maxX = 0R : maxY = 0R
            methodUsed = ""
            failureReason = ""
            If dimObj Is Nothing Then
                failureReason = "Dimension object is Nothing."
                Return False
            End If

            Try
                Dim typed = TryCast(dimObj, Dimension)
                If typed IsNot Nothing Then
                    Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
                    typed.Range(x1, y1, x2, y2)
                    minX = Math.Min(x1, x2)
                    minY = Math.Min(y1, y2)
                    maxX = Math.Max(x1, x2)
                    maxY = Math.Max(y1, y2)
                    methodUsed = "TypedCOM:SolidEdgeFrameworkSupport.Dimension.Range"
                    If IsNonDegenerateRange(minX, minY, maxX, maxY) Then Return True
                    failureReason = "Typed COM returned degenerate or invalid range."
                End If
            Catch ex As Exception
                failureReason = ex.Message
            End Try

            Try
                Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
                CallByName(dimObj, "Range", CallType.Method, x1, y1, x2, y2)
                minX = Math.Min(x1, x2)
                minY = Math.Min(y1, y2)
                maxX = Math.Max(x1, x2)
                maxY = Math.Max(y1, y2)
                methodUsed = "FallbackReflection:CallByName(Range)"
                If IsNonDegenerateRange(minX, minY, maxX, maxY) Then Return True
                failureReason = "Reflection fallback returned degenerate or invalid range."
                Return False
            Catch ex As Exception
                If String.IsNullOrWhiteSpace(failureReason) Then failureReason = ex.Message
                Return False
            End Try
        End Function

        Private Shared Function IsNonDegenerateRange(minX As Double, minY As Double, maxX As Double, maxY As Double) As Boolean
            If Not AreFinite(minX, minY, maxX, maxY) Then Return False
            Return (Math.Abs(maxX - minX) + Math.Abs(maxY - minY)) > 0.000001R
        End Function

        Public Shared Function IsPlacementSuspectForView(dimObj As Object, view As SdkDimensionViewInfo) As Boolean
            If dimObj Is Nothing OrElse view Is Nothing Then Return False
            Dim probe As New SdkDimensionTrialRecord()
            EvaluateCreatedDimensionRange(dimObj, view, probe)
            If probe.DimRangeSheetSafe Then Return False
            If probe.DimRangeRawSafe AndAlso Not probe.DimRangeSheetSafe Then Return True
            Return Not probe.DimRangeSheetSafe AndAlso Not probe.DimRangeRawSafe
        End Function

        Public Shared Function RangeAlignsWithSheetBBox(minX As Double,
                                                        minY As Double,
                                                        maxX As Double,
                                                        maxY As Double,
                                                        view As SdkDimensionViewInfo) As Boolean
            If view Is Nothing Then Return False
            Dim width = Math.Abs(maxX - minX)
            Dim height = Math.Abs(maxY - minY)
            Return IsRangeInsideBBox(minX, minY, maxX, maxY, width, height,
                view.SheetBBoxMinX, view.SheetBBoxMinY, view.SheetBBoxMaxX, view.SheetBBoxMaxY, 0.75R, 1.5R, 3.0R, 5.0R)
        End Function

        Public Shared Function RangeAlignsWithRawBBox(minX As Double,
                                                      minY As Double,
                                                      maxX As Double,
                                                      maxY As Double,
                                                      view As SdkDimensionViewInfo) As Boolean
            If view Is Nothing Then Return False
            Dim width = Math.Abs(maxX - minX)
            Dim height = Math.Abs(maxY - minY)
            Return IsRangeInsideBBox(minX, minY, maxX, maxY, width, height,
                view.RawBBoxMinX, view.RawBBoxMinY, view.RawBBoxMaxX, view.RawBBoxMaxY, 0.35R, 0.6R, 2.0R, 3.0R)
        End Function

        Private Shared Function IsRangeInsideBBox(minX As Double,
                                                  minY As Double,
                                                  maxX As Double,
                                                  maxY As Double,
                                                  width As Double,
                                                  height As Double,
                                                  bboxMinX As Double,
                                                  bboxMinY As Double,
                                                  bboxMaxX As Double,
                                                  bboxMaxY As Double,
                                                  marginFactorX As Double,
                                                  marginFactorY As Double,
                                                  maxWidthFactor As Double,
                                                  maxHeightFactor As Double) As Boolean
            If Double.IsNaN(bboxMinX) OrElse Double.IsNaN(bboxMaxX) OrElse Double.IsNaN(bboxMinY) OrElse Double.IsNaN(bboxMaxY) Then
                Return False
            End If
            Dim spanX = Math.Max(bboxMaxX - bboxMinX, 0.001R)
            Dim spanY = Math.Max(bboxMaxY - bboxMinY, 0.001R)
            Dim mx = Math.Max(spanX * marginFactorX, 0.04R)
            Dim my = Math.Max(spanY * marginFactorY, 0.04R)
            Return minX >= bboxMinX - mx AndAlso maxX <= bboxMaxX + mx AndAlso
                   minY >= bboxMinY - my AndAlso maxY <= bboxMaxY + my AndAlso
                   width <= spanX * maxWidthFactor AndAlso height <= spanY * maxHeightFactor
        End Function

        Private Shared Function Fmt(value As Double) As String
            If Double.IsNaN(value) Then Return "NaN"
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function
    End Class

End Namespace
