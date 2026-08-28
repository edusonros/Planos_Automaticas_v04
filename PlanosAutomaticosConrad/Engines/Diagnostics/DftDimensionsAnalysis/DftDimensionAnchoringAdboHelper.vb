Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport

''' <summary>Crea cotas ADBO a partir de un candidato ANCHOR_PAIR (compartido por LAB y baseline).</summary>
Public NotInheritable Class DftDimensionAnchoringAdboHelper
    Private Const MinPointSeparation As Double = 0.0001R
    Private Const MaxAttemptLogLines As Integer = 12

    Private Sub New()
    End Sub

    Public Class AdboCreateResult
        Public Property Success As Boolean
        Public Property NewDimensionIndex As Integer
        Public Property MethodUsed As String
        Public Property RelatedInvalid As Boolean
        Public Property PrimaryState As String
        Public Property ValueText As String
        Public Property Detail As String
        Public Property AttemptLog As String
    End Class

    Private NotInheritable Class AdboAttemptCollector
        Private ReadOnly _outer As AppLogger
        Private ReadOnly _lines As New List(Of String)()

        Public Sub New(outer As AppLogger)
            _outer = outer
        End Sub

        Public Sub Log(message As String)
            _lines.Add(message)
            If _outer IsNot Nothing Then _outer.Log(message)
        End Sub

        Public Sub Warn(message As String)
            Dim text = "WARN " & message
            _lines.Add(text)
            If _outer IsNot Nothing Then _outer.Warn(message)
        End Sub

        Public Function BuildSummary() As String
            If _lines.Count = 0 Then Return ""
            Dim tail = _lines.Skip(Math.Max(0, _lines.Count - MaxAttemptLogLines)).ToList()
            Return String.Join(" || ", tail.ToArray())
        End Function

        Public Function LastFailureHint() As String
            Dim fail = _lines.LastOrDefault(Function(l) _
                l.IndexOf("FAIL", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                l.StartsWith("WARN", StringComparison.OrdinalIgnoreCase))
            Return If(fail, "")
        End Function
    End Class

    Private Structure SheetPoint2d
        Public X As Double
        Public Y As Double
        Public Label As String
    End Structure

    Public Shared Function TryCreateFromCandidate(dims As Object,
                                                  draftObj As Object,
                                                  sourceDim As Object,
                                                  inferredView As ViewDiagnosticSnapshot,
                                                  candidate As ReconnectionCandidateSnapshot,
                                                  logger As AppLogger) As AdboCreateResult
        Dim output As New AdboCreateResult()
        Dim attempts As New AdboAttemptCollector(logger)

        If dims Is Nothing OrElse inferredView Is Nothing OrElse candidate Is Nothing OrElse inferredView.Geometry Is Nothing Then
            output.Detail = "dims/vista/candidato no disponibles"
            output.AttemptLog = attempts.BuildSummary()
            Return output
        End If

        Dim lineA = FindLine(inferredView.Geometry, candidate.EntityIndex)
        Dim lineB = FindLine(inferredView.Geometry, candidate.SecondEntityIndex)
        If lineA Is Nothing OrElse lineB Is Nothing Then
            output.Detail = "DVLine2d metadata no encontradas idx=" &
                candidate.EntityIndex.ToString(CultureInfo.InvariantCulture) & "+" &
                candidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture)
            output.AttemptLog = attempts.BuildSummary()
            Return output
        End If

        TryDrawingViewUpdate(inferredView.ViewObject, attempts)
        TryDocumentUpdateAll(draftObj)

        Dim freshA = TryRefreshLineObject(inferredView.ViewObject, candidate.EntityIndex)
        Dim freshB = TryRefreshLineObject(inferredView.ViewObject, candidate.SecondEntityIndex)
        If freshA IsNot Nothing Then lineA.Obj = freshA
        If freshB IsNot Nothing Then lineB.Obj = freshB

        If lineA.Obj Is Nothing OrElse lineB.Obj Is Nothing Then
            output.Detail = "DVLine2d COM no disponibles idx=" &
                candidate.EntityIndex.ToString(CultureInfo.InvariantCulture) & "+" &
                candidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture) &
                " objA=" & If(lineA.Obj Is Nothing, "Nothing", TypeName(lineA.Obj)) &
                " objB=" & If(lineB.Obj Is Nothing, "Nothing", TypeName(lineB.Obj))
            output.AttemptLog = attempts.BuildSummary()
            Return output
        End If

        Dim refA = TryResolveGraphicReference(inferredView.ViewObject, lineA.Obj)
        Dim refB = TryResolveGraphicReference(inferredView.ViewObject, lineB.Obj)
        attempts.Log("[ANCHOR-ADBO][PROBE] lineA=" & candidate.EntityIndex.ToString(CultureInfo.InvariantCulture) &
            " typeA=" & TypeName(lineA.Obj) & " refA=" & TypeName(refA) &
            " lineB=" & candidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture) &
            " typeB=" & TypeName(lineB.Obj) & " refB=" & TypeName(refB))

        Dim pointVariants = BuildPointVariants(lineA, lineB, candidate)
        If pointVariants.Count = 0 Then
            output.Detail = "sin variantes de punto validas"
            output.AttemptLog = attempts.BuildSummary()
            Return output
        End If

        Dim objectPairs = BuildObjectPairVariants(lineA.Obj, lineB.Obj, refA, refB)
        Dim countBefore = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
        Dim newDim As Object = Nothing
        Dim methodUsed As String = ""
        Dim created As Boolean = False
        Dim winningLabel As String = ""
        Dim winP1X As Double = 0R, winP1Y As Double = 0R, winP2X As Double = 0R, winP2Y As Double = 0R

        For Each ptPair In BuildPointPairVariants(pointVariants)
            If created Then Exit For
            Dim span = Math.Sqrt((ptPair.P2X - ptPair.P1X) * (ptPair.P2X - ptPair.P1X) +
                                 (ptPair.P2Y - ptPair.P1Y) * (ptPair.P2Y - ptPair.P1Y))
            If span < MinPointSeparation Then
                attempts.Warn("[ANCHOR-ADBO][SKIP] puntos degenerados label=" & ptPair.Label &
                    " p1=(" & ptPair.P1X.ToString("0.######", CultureInfo.InvariantCulture) & "," &
                    ptPair.P1Y.ToString("0.######", CultureInfo.InvariantCulture) & ") p2=(" &
                    ptPair.P2X.ToString("0.######", CultureInfo.InvariantCulture) & "," &
                    ptPair.P2Y.ToString("0.######", CultureInfo.InvariantCulture) & ") span=" &
                    span.ToString("0.######", CultureInfo.InvariantCulture))
                Continue For
            End If

            For Each pair In objectPairs
                If created Then Exit For
                Dim pairLabel = ptPair.Label & " objs=" & TypeName(pair.Key) & "+" & TypeName(pair.Value)
                attempts.Log("[ANCHOR-ADBO][TRY] " & pairLabel)
                Dim adboLogger As New AppLogger(Sub(m) attempts.Log(m))
                created = DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
                    dims, pair.Key, pair.Value, ptPair.P1X, ptPair.P1Y, ptPair.P2X, ptPair.P2Y, adboLogger,
                    "ANCHOR-ADBO lines=" & candidate.EntityIndex.ToString(CultureInfo.InvariantCulture) &
                    "+" & candidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture) & " " & pairLabel,
                    True, newDim, methodUsed)
                If created AndAlso newDim IsNot Nothing Then
                    winningLabel = pairLabel
                    winP1X = ptPair.P1X : winP1Y = ptPair.P1Y
                    winP2X = ptPair.P2X : winP2Y = ptPair.P2Y
                    Exit For
                End If
            Next
        Next

        output.AttemptLog = attempts.BuildSummary()

        If Not created OrElse newDim Is Nothing Then
            attempts.Warn("[ANCHOR-ADBO][FAIL] todas las rutas agotadas sin crear dimension")
            Dim hint = attempts.LastFailureHint()
            output.Detail = "AddDistanceBetweenObjects fallo" &
                If(String.IsNullOrWhiteSpace(hint), "", " last=" & hint)
            Log(logger, "[ANCHOR-ADBO][FAIL] lines=" & candidate.EntityIndex.ToString(CultureInfo.InvariantCulture) &
                "+" & candidate.SecondEntityIndex.ToString(CultureInfo.InvariantCulture) & " " & output.Detail)
            Return output
        End If

        TryCopyPlacementFromOriginal(sourceDim, newDim)
        TryDocumentUpdateAll(draftObj)

        Dim countAfter = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
        output.NewDimensionIndex = If(countAfter > countBefore, countAfter, FindDimensionIndex(dims, newDim))
        output.MethodUsed = methodUsed

        Dim scratch As New DftDimensionsAnalysisResult()
        Dim snap As New DimensionDiagnosticSnapshot With {
            .SheetName = "",
            .Index = output.NewDimensionIndex,
            .InferredViewName = inferredView.ViewName,
            .InferredViewKind = inferredView.ViewKind
        }
        Dim rangeValue = DftDimensionsAnalysisRunner.ReadRangePublic(newDim, Nothing, scratch)
        snap.RangeMinX = rangeValue.MinX : snap.RangeMaxX = rangeValue.MaxX
        snap.RangeMinY = rangeValue.MinY : snap.RangeMaxY = rangeValue.MaxY
        snap.RangeValid = rangeValue.Valid AndAlso
            (Math.Abs(rangeValue.MaxX - rangeValue.MinX) > 0.000001R OrElse Math.Abs(rangeValue.MaxY - rangeValue.MinY) > 0.000001R)

        Dim relatedCountProbe = DftDimensionsAnalysisRunner.ProbeGetRelatedCountPublic(newDim, scratch)
        Integer.TryParse(relatedCountProbe.ValueText, snap.RelatedCount)
        DftDimensionsAnalysisRunner.ProbeRelatedObjectsDetailedPublic(newDim, snap.RelatedCount, scratch, snap)
        snap.PrimaryState = DftDisconnectedDimensionsMatcher.ClassifyPrimaryState(snap)
        Dim valueProbe = DftDimensionsAnalysisRunner.ProbePropertyPublic(newDim, "Value", scratch)
        output.ValueText = DftDimensionsAnalysisRunner.ProbeTextPublic(valueProbe)
        output.RelatedInvalid = snap.RelatedInvalid
        output.PrimaryState = snap.PrimaryState
        output.Success = Not snap.RelatedInvalid
        output.Detail = "method=" & methodUsed & " route=" & winningLabel &
            " p1=(" & winP1X.ToString("0.######", CultureInfo.InvariantCulture) & "," &
            winP1Y.ToString("0.######", CultureInfo.InvariantCulture) & ") p2=(" &
            winP2X.ToString("0.######", CultureInfo.InvariantCulture) & "," &
            winP2Y.ToString("0.######", CultureInfo.InvariantCulture) & ") newIdx=" &
            output.NewDimensionIndex.ToString(CultureInfo.InvariantCulture) & " primary=" & output.PrimaryState
        Log(logger, "[ANCHOR-ADBO][OK] newIndex=" & output.NewDimensionIndex.ToString(CultureInfo.InvariantCulture) &
            " primary=" & output.PrimaryState & " route=" & winningLabel)
        Return output
    End Function

    Private Structure PointPairVariant
        Public P1X As Double
        Public P1Y As Double
        Public P2X As Double
        Public P2Y As Double
        Public Label As String
    End Structure

    Private Shared Function BuildPointPairVariants(points As List(Of SheetPoint2d)) As List(Of PointPairVariant)
        Dim pairs As New List(Of PointPairVariant)()
        If points Is Nothing OrElse points.Count < 2 Then Return pairs

        Dim snapA = points.FirstOrDefault(Function(p) p.Label = "snapA")
        Dim snapB = points.FirstOrDefault(Function(p) p.Label = "snapB")
        Dim nearA = points.FirstOrDefault(Function(p) p.Label = "nearA")
        Dim nearB = points.FirstOrDefault(Function(p) p.Label = "nearB")
        Dim touchA = points.FirstOrDefault(Function(p) p.Label = "touchA")
        Dim touchB = points.FirstOrDefault(Function(p) p.Label = "touchB")

        If snapA.Label = "snapA" AndAlso snapB.Label = "snapB" Then
            pairs.Add(MakePointPair(snapA, snapB))
        End If
        If nearA.Label = "nearA" AndAlso nearB.Label = "nearB" Then
            pairs.Add(MakePointPair(nearA, nearB))
        End If
        If touchA.Label = "touchA" AndAlso touchB.Label = "touchB" Then
            pairs.Add(MakePointPair(touchA, touchB))
        End If
        If snapA.Label = "snapA" AndAlso nearB.Label = "nearB" Then
            pairs.Add(MakePointPair(snapA, nearB))
        End If
        If nearA.Label = "nearA" AndAlso snapB.Label = "snapB" Then
            pairs.Add(MakePointPair(nearA, snapB))
        End If

        Return pairs
    End Function

    Private Shared Function MakePointPair(p1 As SheetPoint2d, p2 As SheetPoint2d) As PointPairVariant
        Return New PointPairVariant With {
            .P1X = p1.X, .P1Y = p1.Y, .P2X = p2.X, .P2Y = p2.Y,
            .Label = p1.Label & "+" & p2.Label
        }
    End Function

    Private Shared Function BuildPointVariants(lineA As DrawingViewLineInfo,
                                               lineB As DrawingViewLineInfo,
                                               candidate As ReconnectionCandidateSnapshot) As List(Of SheetPoint2d)
        Dim points As New List(Of SheetPoint2d)()

        points.Add(New SheetPoint2d With {
            .X = candidate.TargetSheetX0,
            .Y = candidate.TargetSheetY0,
            .Label = "snapA"
        })
        points.Add(New SheetPoint2d With {
            .X = candidate.TargetSheetX1,
            .Y = candidate.TargetSheetY1,
            .Label = "snapB"
        })

        Dim nearA = NearestPointOnLine(lineA, candidate.TargetSheetX0, candidate.TargetSheetY0)
        Dim nearB = NearestPointOnLine(lineB, candidate.TargetSheetX1, candidate.TargetSheetY1)
        points.Add(New SheetPoint2d With {.X = nearA.X, .Y = nearA.Y, .Label = "nearA"})
        points.Add(New SheetPoint2d With {.X = nearB.X, .Y = nearB.Y, .Label = "nearB"})

        Dim touchA = ADBOReferencePointKit.ChooseTouchPointForLine(lineA)
        Dim touchB = ADBOReferencePointKit.ChooseTouchPointForLine(lineB)
        If touchA IsNot Nothing Then
            points.Add(New SheetPoint2d With {.X = touchA.X, .Y = touchA.Y, .Label = "touchA"})
        End If
        If touchB IsNot Nothing Then
            points.Add(New SheetPoint2d With {.X = touchB.X, .Y = touchB.Y, .Label = "touchB"})
        End If

        Return points
    End Function

    Private Shared Function BuildObjectPairVariants(objA As Object,
                                                    objB As Object,
                                                    refA As Object,
                                                    refB As Object) As List(Of KeyValuePair(Of Object, Object))
        Dim pairs As New List(Of KeyValuePair(Of Object, Object))()
        AddObjectPairIfNew(pairs, refA, refB)
        AddObjectPairIfNew(pairs, objA, objB)
        AddObjectPairIfNew(pairs, refA, objB)
        AddObjectPairIfNew(pairs, objA, refB)
        AddObjectPairIfNew(pairs, objB, objA)
        AddObjectPairIfNew(pairs, refB, refA)
        Return pairs
    End Function

    Private Shared Sub AddObjectPairIfNew(pairs As List(Of KeyValuePair(Of Object, Object)),
                                          left As Object,
                                          right As Object)
        If pairs Is Nothing OrElse left Is Nothing OrElse right Is Nothing Then Return
        For Each existing In pairs
            If Object.ReferenceEquals(existing.Key, left) AndAlso Object.ReferenceEquals(existing.Value, right) Then Return
        Next
        pairs.Add(New KeyValuePair(Of Object, Object)(left, right))
    End Sub

    Private Shared Function NearestPointOnLine(line As DrawingViewLineInfo, px As Double, py As Double) As SheetPoint2d
        If line Is Nothing Then Return New SheetPoint2d With {.X = px, .Y = py}
        Dim dx = line.X2 - line.X1
        Dim dy = line.Y2 - line.Y1
        Dim lenSq = dx * dx + dy * dy
        If lenSq <= 0.0000001R Then Return New SheetPoint2d With {.X = line.X1, .Y = line.Y1}
        Dim t = ((px - line.X1) * dx + (py - line.Y1) * dy) / lenSq
        t = Math.Max(0.0R, Math.Min(1.0R, t))
        Return New SheetPoint2d With {.X = line.X1 + t * dx, .Y = line.Y1 + t * dy}
    End Function

    Private Shared Function TryRefreshLineObject(viewObj As Object, lineIndex As Integer) As Object
        If viewObj Is Nothing OrElse lineIndex <= 0 Then Return Nothing
        Try
            Dim lines = DftDimensionsAnalysisRunner.CallByNameSafePublic(viewObj, "DVLines2d")
            Return DftDimensionsAnalysisRunner.SafeItemPublic(lines, lineIndex)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Sub TryDrawingViewUpdate(viewObj As Object, attempts As AdboAttemptCollector)
        If viewObj Is Nothing Then
            attempts.Warn("[ANCHOR-ADBO] DrawingView.Update skip ViewObject=Nothing")
            Return
        End If
        Try
            If TypeOf viewObj Is DrawingView Then
                CType(viewObj, DrawingView).Update()
            Else
                CallByName(viewObj, "Update", CallType.Method)
            End If
            attempts.Log("[ANCHOR-ADBO] DrawingView.Update OK")
        Catch ex As Exception
            attempts.Warn("[ANCHOR-ADBO] DrawingView.Update FAIL " & ex.Message)
        End Try
    End Sub

    Private Shared Function FindLine(geom As DrawingViewGeometryInfo, index As Integer) As DrawingViewLineInfo
        If geom Is Nothing OrElse geom.Lines Is Nothing Then Return Nothing
        Return geom.Lines.FirstOrDefault(Function(l) l IsNot Nothing AndAlso l.Index = index)
    End Function

    Private Shared Function TryResolveGraphicReference(viewObj As Object, graphicMember As Object) As Object
        If graphicMember Is Nothing Then Return Nothing
        If viewObj IsNot Nothing Then
            Try
                Dim refObj = CallByName(viewObj, "GetReferenceToGraphicMember2", CallType.Method, graphicMember)
                If refObj IsNot Nothing Then Return refObj
            Catch
            End Try
        End If
        Try
            Return CallByName(graphicMember, "Reference", CallType.Get)
        Catch
            Return graphicMember
        End Try
    End Function

    Private Shared Sub TryCopyPlacementFromOriginal(sourceDim As Object, targetDim As Object)
        If sourceDim Is Nothing OrElse targetDim Is Nothing Then Return
        Try
            Dim axis = DftDimensionsAnalysisRunner.CallByNameSafePublic(sourceDim, "MeasurementAxisEx")
            If axis IsNot Nothing Then CallByName(targetDim, "MeasurementAxisEx", CallType.Let, axis)
        Catch
        End Try
        Try
            Dim track = DftDimensionsAnalysisRunner.CallByNameSafePublic(sourceDim, "TrackDistance")
            If track IsNot Nothing Then
                Dim trackValue = Convert.ToDouble(track, CultureInfo.InvariantCulture)
                trackValue = DimensionPlacementService.NormalizeTrackDistanceMeters(trackValue)
                CallByName(targetDim, "TrackDistance", CallType.Let, trackValue)
            End If
        Catch
        End Try
    End Sub

    Private Shared Sub TryDocumentUpdateAll(draftObj As Object)
        If draftObj Is Nothing Then Return
        Try
            If TypeOf draftObj Is DraftDocument Then
                CType(draftObj, DraftDocument).UpdateAll(True)
            Else
                CallByName(draftObj, "UpdateAll", CallType.Method, True)
            End If
        Catch
        End Try
    End Sub

    Private Shared Function FindDimensionIndex(dims As Object, dimObj As Object) As Integer
        If dims Is Nothing OrElse dimObj Is Nothing Then Return 0
        Dim count = DftDimensionsAnalysisRunner.SafeCountPublic(dims)
        For i As Integer = 1 To count
            Dim item = DftDimensionsAnalysisRunner.SafeItemPublic(dims, i)
            If Object.ReferenceEquals(item, dimObj) Then Return i
        Next
        Return 0
    End Function

    Private Shared Sub Log(logger As AppLogger, message As String)
        If logger Is Nothing Then Return
        logger.Log(message)
    End Sub
End Class
