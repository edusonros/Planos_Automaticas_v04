Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports SolidEdgeDraft

Namespace DraftCoordinates
    Public NotInheritable Class DftSheetCoordinateResolver
        Private Sub New()
        End Sub

        Public Shared Function TryViewPointToSheet(view As Object,
                                                   source As ViewPoint,
                                                   ByRef result As SheetPoint,
                                                   Optional diagnostic As DftCoordinatePointDiagnostic = Nothing,
                                                   Optional declaredViewIndex As Integer = 0) As Boolean
            result = New SheetPoint(Double.NaN, Double.NaN)
            PopulatePointDiagnostic(diagnostic, view, declaredViewIndex, DftCoordinateSpace.ViewLocal, source.X, source.Y, DftCoordinateSpace.Sheet, "DrawingView.ViewToSheet")

            If view Is Nothing Then
                SetPointFailure(diagnostic, "DrawingView is Nothing.")
                Return False
            End If
            If Not AreFinite(source.X, source.Y) Then
                SetPointFailure(diagnostic, "ViewPoint contains non-finite coordinates.")
                Return False
            End If

            Dim sx As Double = Double.NaN
            Dim sy As Double = Double.NaN

            Try
                Dim dv = TryCast(view, DrawingView)
                If dv IsNot Nothing Then
                    dv.ViewToSheet(source.X, source.Y, sx, sy)
                Else
                    CallByName(view, "ViewToSheet", CallType.Method, source.X, source.Y, sx, sy)
                End If
            Catch ex As Exception
                SetPointFailure(diagnostic, ex.Message)
                Return False
            End Try

            If Not AreFinite(sx, sy) Then
                SetPointFailure(diagnostic, "ViewToSheet returned non-finite coordinates.")
                Return False
            End If

            result = New SheetPoint(sx, sy)
            SetPointSuccess(diagnostic, result.X, result.Y)
            Return True
        End Function

        Public Shared Function TrySheetPointToView(view As Object,
                                                   source As SheetPoint,
                                                   ByRef result As ViewPoint,
                                                   Optional diagnostic As DftCoordinatePointDiagnostic = Nothing,
                                                   Optional declaredViewIndex As Integer = 0) As Boolean
            result = New ViewPoint(Double.NaN, Double.NaN)
            PopulatePointDiagnostic(diagnostic, view, declaredViewIndex, DftCoordinateSpace.Sheet, source.X, source.Y, DftCoordinateSpace.ViewLocal, "DrawingView.SheetToView")

            If view Is Nothing Then
                SetPointFailure(diagnostic, "DrawingView is Nothing.")
                Return False
            End If
            If Not AreFinite(source.X, source.Y) Then
                SetPointFailure(diagnostic, "SheetPoint contains non-finite coordinates.")
                Return False
            End If

            Dim vx As Double = Double.NaN
            Dim vy As Double = Double.NaN

            Try
                Dim dv = TryCast(view, DrawingView)
                If dv IsNot Nothing Then
                    dv.SheetToView(source.X, source.Y, vx, vy)
                Else
                    CallByName(view, "SheetToView", CallType.Method, source.X, source.Y, vx, vy)
                End If
            Catch ex As Exception
                SetPointFailure(diagnostic, ex.Message)
                Return False
            End Try

            If Not AreFinite(vx, vy) Then
                SetPointFailure(diagnostic, "SheetToView returned non-finite coordinates.")
                Return False
            End If

            result = New ViewPoint(vx, vy)
            SetPointSuccess(diagnostic, result.X, result.Y)
            Return True
        End Function

        Public Shared Function TryViewRangeToSheet(view As Object,
                                                   source As ViewRange,
                                                   ByRef result As SheetRange,
                                                   Optional diagnostic As DftCoordinateRangeDiagnostic = Nothing,
                                                   Optional declaredViewIndex As Integer = 0) As Boolean
            result = New SheetRange(Double.NaN, Double.NaN, Double.NaN, Double.NaN)
            PopulateRangeDiagnostic(diagnostic, view, declaredViewIndex, DftCoordinateSpace.ViewLocal, source.MinX, source.MinY, source.MaxX, source.MaxY, DftCoordinateSpace.Sheet, "DrawingView.ViewToSheet[4 corners -> AABB]")

            Dim cornerInputs As New List(Of KeyValuePair(Of String, ViewPoint)) From {
                New KeyValuePair(Of String, ViewPoint)("TopLeft", source.TopLeft),
                New KeyValuePair(Of String, ViewPoint)("TopRight", source.TopRight),
                New KeyValuePair(Of String, ViewPoint)("BottomRight", source.BottomRight),
                New KeyValuePair(Of String, ViewPoint)("BottomLeft", source.BottomLeft)
            }

            Dim outputs As New List(Of SheetPoint)()
            For Each item In cornerInputs
                Dim cornerDiag As DftCoordinatePointDiagnostic = Nothing
                Dim rangeCorner As DftCoordinateRangeCornerDiagnostic = Nothing
                If diagnostic IsNot Nothing Then
                    cornerDiag = New DftCoordinatePointDiagnostic()
                    rangeCorner = New DftCoordinateRangeCornerDiagnostic With {
                        .CornerName = item.Key,
                        .SourceX = item.Value.X,
                        .SourceY = item.Value.Y
                    }
                End If

                Dim sheetCorner As SheetPoint
                If Not TryViewPointToSheet(view, item.Value, sheetCorner, cornerDiag, declaredViewIndex) Then
                    If rangeCorner IsNot Nothing Then
                        rangeCorner.Success = False
                        rangeCorner.FailureReason = If(cornerDiag Is Nothing, "ViewToSheet failed.", cornerDiag.FailureReason)
                        diagnostic.Corners.Add(rangeCorner)
                    End If
                    SetRangeFailure(diagnostic, "ViewRange corner transform failed at " & item.Key & ".")
                    Return False
                End If

                outputs.Add(sheetCorner)
                If rangeCorner IsNot Nothing Then
                    rangeCorner.Success = True
                    rangeCorner.ResultX = sheetCorner.X
                    rangeCorner.ResultY = sheetCorner.Y
                    diagnostic.Corners.Add(rangeCorner)
                End If
            Next

            result = BuildSheetAabb(outputs)
            SetRangeSuccess(diagnostic, result)
            Return True
        End Function

        Public Shared Function TryReadDimensionRangeRaw(dimensionObj As Object,
                                                        ByRef rawRange As RawDimensionRange,
                                                        Optional ByRef failureReason As String = "",
                                                        Optional ByRef methodUsed As String = "") As Boolean
            rawRange = New RawDimensionRange(Double.NaN, Double.NaN, Double.NaN, Double.NaN)
            failureReason = ""
            methodUsed = ""

            Dim minX As Double = Double.NaN
            Dim minY As Double = Double.NaN
            Dim maxX As Double = Double.NaN
            Dim maxY As Double = Double.NaN
            If Not SdkDrawingViewCoordinateTransform.TryReadDimensionRange(dimensionObj, minX, minY, maxX, maxY, methodUsed, failureReason) Then
                Return False
            End If

            rawRange = New RawDimensionRange(minX, minY, maxX, maxY)
            Return True
        End Function

        Public Shared Function CaptureDrawingViewSnapshot(view As Object,
                                                          Optional declaredViewIndex As Integer = 0) As DftDrawingViewSnapshot
            Dim snapshot As New DftDrawingViewSnapshot()
            snapshot.DrawingViewName = SafeReadString(view, "Name")
            snapshot.DrawingViewIndex = If(declaredViewIndex > 0, declaredViewIndex, ResolveDrawingViewIndex(view))
            snapshot.ScaleFactor = SafeReadDouble(view, "ScaleFactor", SafeReadDouble(view, "Scale", Double.NaN))
            snapshot.RotationAngle = SafeReadDouble(view, "RotationAngle", Double.NaN)

            Dim ox As Double = Double.NaN
            Dim oy As Double = Double.NaN
            If TryReadDrawingViewOrigin(view, ox, oy) Then
                snapshot.OriginAvailable = True
                snapshot.OriginX = ox
                snapshot.OriginY = oy
            Else
                snapshot.CaptureErrors.Add("GetOrigin unavailable or failed.")
            End If

            Dim vx1 As Double = Double.NaN
            Dim vy1 As Double = Double.NaN
            Dim vx2 As Double = Double.NaN
            Dim vy2 As Double = Double.NaN
            Dim rangeError As String = ""
            If TryReadViewRange(view, vx1, vy1, vx2, vy2, rangeError) Then
                snapshot.ViewRangeAvailable = True
                snapshot.ViewRange = New ViewRange(vx1, vy1, vx2, vy2)
            Else
                snapshot.CaptureErrors.Add("View.Range: " & rangeError)
            End If

            Return snapshot
        End Function

        Public Shared Function TryRoundTripSheetToViewToSheet(view As Object,
                                                              source As SheetPoint,
                                                              ByRef finalPoint As SheetPoint,
                                                              ByRef forwardDiagnostic As DftCoordinatePointDiagnostic,
                                                              ByRef backwardDiagnostic As DftCoordinatePointDiagnostic,
                                                              Optional declaredViewIndex As Integer = 0) As Boolean
            finalPoint = New SheetPoint(Double.NaN, Double.NaN)
            forwardDiagnostic = New DftCoordinatePointDiagnostic()
            backwardDiagnostic = New DftCoordinatePointDiagnostic()

            Dim viewPoint As ViewPoint
            If Not TrySheetPointToView(view, source, viewPoint, forwardDiagnostic, declaredViewIndex) Then Return False
            Return TryViewPointToSheet(view, viewPoint, finalPoint, backwardDiagnostic, declaredViewIndex)
        End Function

        Public Shared Function TryRoundTripViewToSheetToView(view As Object,
                                                              source As ViewPoint,
                                                              ByRef finalPoint As ViewPoint,
                                                              ByRef forwardDiagnostic As DftCoordinatePointDiagnostic,
                                                              ByRef backwardDiagnostic As DftCoordinatePointDiagnostic,
                                                              Optional declaredViewIndex As Integer = 0) As Boolean
            finalPoint = New ViewPoint(Double.NaN, Double.NaN)
            forwardDiagnostic = New DftCoordinatePointDiagnostic()
            backwardDiagnostic = New DftCoordinatePointDiagnostic()

            Dim sheetPoint As SheetPoint
            If Not TryViewPointToSheet(view, source, sheetPoint, forwardDiagnostic, declaredViewIndex) Then Return False
            Return TrySheetPointToView(view, sheetPoint, finalPoint, backwardDiagnostic, declaredViewIndex)
        End Function

        Private Shared Function BuildSheetAabb(points As IList(Of SheetPoint)) As SheetRange
            Dim minX As Double = Double.PositiveInfinity
            Dim minY As Double = Double.PositiveInfinity
            Dim maxX As Double = Double.NegativeInfinity
            Dim maxY As Double = Double.NegativeInfinity

            For Each point In points
                If point.X < minX Then minX = point.X
                If point.Y < minY Then minY = point.Y
                If point.X > maxX Then maxX = point.X
                If point.Y > maxY Then maxY = point.Y
            Next

            Return New SheetRange(minX, minY, maxX, maxY)
        End Function

        Private Shared Function ResolveDrawingViewIndex(view As Object) As Integer
            If view Is Nothing Then Return 0
            Try
                Dim parentSheet = CallByName(view, "Parent", CallType.Get)
                If parentSheet Is Nothing Then Return 0
                Dim drawingViews = CallByName(parentSheet, "DrawingViews", CallType.Get)
                If drawingViews Is Nothing Then Return 0
                Dim count As Integer = Convert.ToInt32(CallByName(drawingViews, "Count", CallType.Get), CultureInfo.InvariantCulture)
                For i As Integer = 1 To count
                    Dim candidate = CallByName(drawingViews, "Item", CallType.Method, i)
                    If Object.ReferenceEquals(candidate, view) Then Return i
                Next
            Catch
            End Try
            Return 0
        End Function

        Private Shared Function TryReadDrawingViewOrigin(view As Object, ByRef originX As Double, ByRef originY As Double) As Boolean
            originX = Double.NaN
            originY = Double.NaN
            If view Is Nothing Then Return False
            Try
                Dim dv = TryCast(view, DrawingView)
                If dv IsNot Nothing Then
                    dv.GetOrigin(originX, originY)
                Else
                    CallByName(view, "GetOrigin", CallType.Method, originX, originY)
                End If
                Return AreFinite(originX, originY)
            Catch
                Return False
            End Try
        End Function

        Private Shared Function TryReadViewRange(view As Object,
                                                 ByRef x1 As Double,
                                                 ByRef y1 As Double,
                                                 ByRef x2 As Double,
                                                 ByRef y2 As Double,
                                                 ByRef failureReason As String) As Boolean
            x1 = Double.NaN : y1 = Double.NaN : x2 = Double.NaN : y2 = Double.NaN
            failureReason = ""
            If view Is Nothing Then
                failureReason = "DrawingView is Nothing."
                Return False
            End If
            Try
                Dim dv = TryCast(view, DrawingView)
                If dv IsNot Nothing Then
                    dv.Range(x1, y1, x2, y2)
                Else
                    CallByName(view, "Range", CallType.Method, x1, y1, x2, y2)
                End If
                If Not AreFinite(x1, y1, x2, y2) Then
                    failureReason = "DrawingView.Range returned non-finite coordinates."
                    Return False
                End If
                Return True
            Catch ex As Exception
                failureReason = ex.Message
                Return False
            End Try
        End Function

        Private Shared Function SafeReadString(target As Object, memberName As String) As String
            If target Is Nothing Then Return ""
            Try
                Dim value = CallByName(target, memberName, CallType.Get)
                If value Is Nothing Then Return ""
                Return Convert.ToString(value, CultureInfo.InvariantCulture)
            Catch
                Return ""
            End Try
        End Function

        Private Shared Function SafeReadDouble(target As Object, memberName As String, fallback As Double) As Double
            If target Is Nothing Then Return fallback
            Try
                Dim value = CallByName(target, memberName, CallType.Get)
                If value Is Nothing Then Return fallback
                Return Convert.ToDouble(value, CultureInfo.InvariantCulture)
            Catch
                Return fallback
            End Try
        End Function

        Private Shared Function AreFinite(ParamArray values() As Double) As Boolean
            If values Is Nothing OrElse values.Length = 0 Then Return False
            For Each value In values
                If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
            Next
            Return True
        End Function

        Private Shared Sub PopulatePointDiagnostic(diagnostic As DftCoordinatePointDiagnostic,
                                                   view As Object,
                                                   declaredViewIndex As Integer,
                                                   sourceSpace As DftCoordinateSpace,
                                                   sourceX As Double,
                                                   sourceY As Double,
                                                   destinationSpace As DftCoordinateSpace,
                                                   methodUsed As String)
            If diagnostic Is Nothing Then Return
            Dim snapshot = CaptureDrawingViewSnapshot(view, declaredViewIndex)
            diagnostic.SourceSpace = sourceSpace
            diagnostic.SourceX = sourceX
            diagnostic.SourceY = sourceY
            diagnostic.DestinationSpace = destinationSpace
            diagnostic.DrawingViewName = snapshot.DrawingViewName
            diagnostic.DrawingViewIndex = snapshot.DrawingViewIndex
            diagnostic.ScaleFactor = snapshot.ScaleFactor
            diagnostic.RotationAngle = snapshot.RotationAngle
            diagnostic.OriginX = snapshot.OriginX
            diagnostic.OriginY = snapshot.OriginY
            diagnostic.MethodUsed = methodUsed
        End Sub

        Private Shared Sub PopulateRangeDiagnostic(diagnostic As DftCoordinateRangeDiagnostic,
                                                   view As Object,
                                                   declaredViewIndex As Integer,
                                                   sourceSpace As DftCoordinateSpace,
                                                   minX As Double,
                                                   minY As Double,
                                                   maxX As Double,
                                                   maxY As Double,
                                                   destinationSpace As DftCoordinateSpace,
                                                   methodUsed As String)
            If diagnostic Is Nothing Then Return
            Dim snapshot = CaptureDrawingViewSnapshot(view, declaredViewIndex)
            diagnostic.SourceSpace = sourceSpace
            diagnostic.SourceMinX = minX
            diagnostic.SourceMinY = minY
            diagnostic.SourceMaxX = maxX
            diagnostic.SourceMaxY = maxY
            diagnostic.DestinationSpace = destinationSpace
            diagnostic.DrawingViewName = snapshot.DrawingViewName
            diagnostic.DrawingViewIndex = snapshot.DrawingViewIndex
            diagnostic.ScaleFactor = snapshot.ScaleFactor
            diagnostic.RotationAngle = snapshot.RotationAngle
            diagnostic.OriginX = snapshot.OriginX
            diagnostic.OriginY = snapshot.OriginY
            diagnostic.MethodUsed = methodUsed
            diagnostic.Corners.Clear()
        End Sub

        Private Shared Sub SetPointSuccess(diagnostic As DftCoordinatePointDiagnostic, resultX As Double, resultY As Double)
            If diagnostic Is Nothing Then Return
            diagnostic.ResultX = resultX
            diagnostic.ResultY = resultY
            diagnostic.Success = True
            diagnostic.FailureReason = ""
        End Sub

        Private Shared Sub SetPointFailure(diagnostic As DftCoordinatePointDiagnostic, failureReason As String)
            If diagnostic Is Nothing Then Return
            diagnostic.Success = False
            diagnostic.FailureReason = If(failureReason, "")
        End Sub

        Private Shared Sub SetRangeSuccess(diagnostic As DftCoordinateRangeDiagnostic, result As SheetRange)
            If diagnostic Is Nothing Then Return
            diagnostic.ResultMinX = result.MinX
            diagnostic.ResultMinY = result.MinY
            diagnostic.ResultMaxX = result.MaxX
            diagnostic.ResultMaxY = result.MaxY
            diagnostic.Success = True
            diagnostic.FailureReason = ""
        End Sub

        Private Shared Sub SetRangeFailure(diagnostic As DftCoordinateRangeDiagnostic, failureReason As String)
            If diagnostic Is Nothing Then Return
            diagnostic.Success = False
            diagnostic.FailureReason = If(failureReason, "")
        End Sub
    End Class
End Namespace
