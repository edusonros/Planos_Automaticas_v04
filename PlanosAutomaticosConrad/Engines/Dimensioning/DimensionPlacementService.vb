Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports PlanosAutomaticosConrad.SdkMethodTests

Public NotInheritable Class DimensionPlacementService
    Public Class RectangleZoneInfo
        Public Property Name As String
        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double
        Public Property IsProtectedForDimensions As Boolean = True
    End Class

    Private Sub New()
    End Sub

    Public Shared Function TryAddDistanceBetweenObjectsGeneric(
        dims As Object,
        object1 As Object,
        object2 As Object,
        x1 As Double,
        y1 As Double,
        x2 As Double,
        y2 As Double,
        logger As AppLogger,
        candidateLabel As String,
        preferKeyPoints As Boolean,
        ByRef createdDimension As Object,
        ByRef methodUsed As String) As Boolean

        createdDimension = Nothing
        methodUsed = String.Empty
        logger?.Log("[ADBO][CREATE][TRY] candidate=" & candidateLabel & " preferKeyPoints=" & preferKeyPoints.ToString())
        logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[ADBO_ARGS] candidate={0} object1={1} object2={2} p1=({3:0.############},{4:0.############}) p2=({5:0.############},{6:0.############})",
                                  candidateLabel,
                                  If(object1 Is Nothing, "Nothing", TypeName(object1)),
                                  If(object2 Is Nothing, "Nothing", TypeName(object2)),
                                  x1,
                                  y1,
                                  x2,
                                  y2))
        Dim keyPointPairs As New List(Of KeyValuePair(Of Boolean, Boolean))()

        If preferKeyPoints Then
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(True, True))
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(True, False))
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(False, True))
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(False, False))
        Else
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(False, False))
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(True, True))
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(True, False))
            keyPointPairs.Add(New KeyValuePair(Of Boolean, Boolean)(False, True))
        End If

        For Each pair In keyPointPairs
            Try
                logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO][CREATE][TRY] candidate={0} method=AddDistanceBetweenObjects kp1={1} kp2={2} p1=({3:0.######},{4:0.######}) p2=({5:0.######},{6:0.######})",
                                          candidateLabel, pair.Key, pair.Value, x1, y1, x2, y2))
                logger?.Log("[DIM][CREATE][ADBO][TRY] candidate=" & candidateLabel & " kp1=" & pair.Key.ToString() & " kp2=" & pair.Value.ToString())
                Dim d As Object = CallByName(dims, "AddDistanceBetweenObjects", CallType.Method,
                                             object1, x1, y1, 0.0R, pair.Key,
                                             object2, x2, y2, 0.0R, pair.Value)
                If d IsNot Nothing Then
                    TrySetConstraintFalse(d)
                    createdDimension = d
                    methodUsed = "AddDistanceBetweenObjects"
                    logger?.Log("[ADBO][CREATE][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                    logger?.Log("[DIM][CREATE][ADBO][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                    Return True
                End If
            Catch ex As Exception
                logger?.Warn("[ADBO][CREATE][FAIL] candidate=" & candidateLabel & " method=AddDistanceBetweenObjects hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) & " error=" & ex.Message)
                logger?.Warn("[DIM][CREATE][ADBO][FAIL] candidate=" & candidateLabel & " method=AddDistanceBetweenObjects hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) & " error=" & ex.Message)
            End Try
        Next

        For Each pair In keyPointPairs
            Try
                logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                          "[ADBO][CREATE][TRY] candidate={0} method=AddDistanceBetweenObjectsEX kp1={1} kp2={2} p1=({3:0.######},{4:0.######}) p2=({5:0.######},{6:0.######})",
                                          candidateLabel, pair.Key, pair.Value, x1, y1, x2, y2))
                logger?.Log("[DIM][CREATE][ADBO][TRY] candidate=" & candidateLabel & " method=AddDistanceBetweenObjectsEX kp1=" & pair.Key.ToString() & " kp2=" & pair.Value.ToString())
                Dim d As Object = CallByName(dims, "AddDistanceBetweenObjectsEX", CallType.Method,
                                             object1, x1, y1, 0.0R, pair.Key, False,
                                             object2, x2, y2, 0.0R, pair.Value, False)
                If d IsNot Nothing Then
                    TrySetConstraintFalse(d)
                    createdDimension = d
                    methodUsed = "AddDistanceBetweenObjectsEX"
                    logger?.Log("[ADBO][CREATE][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                    logger?.Log("[DIM][CREATE][ADBO][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                    Return True
                End If
            Catch ex As Exception
                logger?.Warn("[ADBO][CREATE][FAIL] candidate=" & candidateLabel & " method=AddDistanceBetweenObjectsEX hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) & " error=" & ex.Message)
                logger?.Warn("[DIM][CREATE][ADBO][FAIL] candidate=" & candidateLabel & " method=AddDistanceBetweenObjectsEX hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) & " error=" & ex.Message)
            End Try
        Next

        Dim ref1 As Object = TryGetReference(object1)
        Dim ref2 As Object = TryGetReference(object2)
        If ref1 IsNot Nothing AndAlso ref2 IsNot Nothing Then
            logger?.Log("[ADBO][CREATE][TRY] candidate=" & candidateLabel & " phase=reference_fallback")
            For Each pair In keyPointPairs
                Try
                    Dim d As Object = CallByName(dims, "AddDistanceBetweenObjects", CallType.Method,
                                                 ref1, x1, y1, 0.0R, pair.Key,
                                                 ref2, x2, y2, 0.0R, pair.Value)
                    If d IsNot Nothing Then
                        TrySetConstraintFalse(d)
                        createdDimension = d
                        methodUsed = "AddDistanceBetweenObjects(Reference)"
                        logger?.Log("[ADBO][CREATE][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                        Return True
                    End If
                Catch ex As Exception
                    logger?.Warn("[ADBO][CREATE][FAIL] candidate=" & candidateLabel & " method=AddDistanceBetweenObjects(Reference) hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) & " error=" & ex.Message)
                End Try
            Next
        End If

        logger?.Warn("[ADBO][CREATE][FAIL] candidate=" & candidateLabel & " all routes exhausted (Nothing returned, no exception)")
        Return False
    End Function

    Public Shared Function TryCreateDiameter(
        dims As Object,
        circleObj As Object,
        anchorX As Double,
        anchorY As Double,
        logger As AppLogger,
        candidateLabel As String,
        ByRef createdDimension As Object,
        ByRef methodUsed As String) As Boolean

        createdDimension = Nothing
        methodUsed = String.Empty

        Dim refObj As Object = TryGetReference(circleObj)
        Const methodName As String = "AddCircularDiameter"

        If refObj IsNot Nothing Then
            Try
                logger?.Log("[DIM][CREATE][TRY] candidate=" & candidateLabel &
                            " method=" & methodName &
                            " source=Reference" &
                            " objType=" & GetComTypeLabel(refObj))
                Dim d As Object = CallByName(dims, methodName, CallType.Method, refObj)
                If d IsNot Nothing Then
                    TrySetConstraintFalse(d)
                    createdDimension = d
                    methodUsed = methodName & "(Reference)"
                    logger?.Log("[DIM][CREATE][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                    Return True
                End If
            Catch ex As Exception
                logger?.Warn("[DIM][CREATE][FAIL] candidate=" & candidateLabel &
                             " method=" & methodName &
                             " source=Reference" &
                             " objType=" & GetComTypeLabel(refObj) &
                             " hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) &
                             " error=" & ex.Message)
            End Try
        End If

        Try
            logger?.Log("[DIM][CREATE][TRY] candidate=" & candidateLabel &
                        " method=" & methodName &
                        " source=SourceObject" &
                        " objType=" & GetComTypeLabel(circleObj))
            Dim d As Object = CallByName(dims, methodName, CallType.Method, circleObj)
            If d IsNot Nothing Then
                TrySetConstraintFalse(d)
                createdDimension = d
                methodUsed = methodName
                logger?.Log("[DIM][CREATE][OK] candidate=" & candidateLabel & " method=" & methodName)
                Return True
            End If
        Catch ex As Exception
            logger?.Warn("[DIM][CREATE][FAIL] candidate=" & candidateLabel &
                         " method=" & methodName &
                         " source=SourceObject" &
                         " objType=" & GetComTypeLabel(circleObj) &
                         " hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) &
                         " error=" & ex.Message)
        End Try

        Return False
    End Function

    Public Shared Function TryCreateRadius(
        dims As Object,
        arcObj As Object,
        anchorX As Double,
        anchorY As Double,
        logger As AppLogger,
        candidateLabel As String,
        ByRef createdDimension As Object,
        ByRef methodUsed As String) As Boolean

        createdDimension = Nothing
        methodUsed = String.Empty

        Dim refObj As Object = TryGetReference(arcObj)
        Const methodName As String = "AddRadialDiameter"

        If refObj IsNot Nothing Then
            Try
                logger?.Log("[DIM][CREATE][TRY] candidate=" & candidateLabel &
                            " method=" & methodName &
                            " source=Reference" &
                            " objType=" & GetComTypeLabel(refObj))
                Dim d As Object = CallByName(dims, methodName, CallType.Method, refObj)
                If d IsNot Nothing Then
                    TrySetConstraintFalse(d)
                    createdDimension = d
                    methodUsed = methodName & "(Reference)"
                    logger?.Log("[DIM][CREATE][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                    Return True
                End If
            Catch ex As Exception
                logger?.Warn("[DIM][CREATE][FAIL] candidate=" & candidateLabel &
                             " method=" & methodName &
                             " source=Reference" &
                             " objType=" & GetComTypeLabel(refObj) &
                             " hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) &
                             " error=" & ex.Message)
            End Try
        End If

        Try
            logger?.Log("[DIM][CREATE][TRY] candidate=" & candidateLabel &
                        " method=" & methodName &
                        " source=SourceObject" &
                        " objType=" & GetComTypeLabel(arcObj))
            Dim d As Object = CallByName(dims, methodName, CallType.Method, arcObj)
            If d IsNot Nothing Then
                TrySetConstraintFalse(d)
                createdDimension = d
                methodUsed = methodName
                logger?.Log("[DIM][CREATE][OK] candidate=" & candidateLabel & " method=" & methodUsed)
                Return True
            End If
        Catch ex As Exception
            logger?.Warn("[DIM][CREATE][FAIL] candidate=" & candidateLabel &
                         " method=" & methodName &
                         " source=SourceObject" &
                         " objType=" & GetComTypeLabel(arcObj) &
                         " hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) &
                         " error=" & ex.Message)
        End Try

        Return False
    End Function

    Private Shared Function GetComTypeLabel(obj As Object) As String
        If obj Is Nothing Then Return "Nothing"
        Try
            Return TypeName(obj)
        Catch
            Try
                Return obj.GetType().FullName
            Catch
                Return "Unknown"
            End Try
        End Try
    End Function

    Public Shared Function DiagnoseCreatedDimensionState(dimensionObj As Object) As DimensionCreationState
        If dimensionObj Is Nothing Then Return DimensionCreationState.Failed

        Dim status As Integer = TryReadDimensionStatus(dimensionObj)
        Dim relatedCount As Integer = TryReadRelatedCount(dimensionObj)

        If relatedCount > 0 Then
            If status = 1 OrElse status = 5 Then
                Return DimensionCreationState.FloatingButVisible
            End If
            Return DimensionCreationState.Connected
        End If

        If status = 2 Then
            Return DimensionCreationState.Failed
        End If

        If status = 3 OrElse status = 4 Then
            Return DimensionCreationState.Connected
        End If

        Try
            Dim relatedCountLegacy As Integer = Convert.ToInt32(CallByName(dimensionObj, "GetRelatedCount", CallType.Method), CultureInfo.InvariantCulture)
            If relatedCountLegacy > 0 Then Return DimensionCreationState.Connected
        Catch
        End Try

        If TryReadDimensionRange(dimensionObj) Then
            Return DimensionCreationState.FloatingButVisible
        End If

        Return DimensionCreationState.Failed
    End Function

    Public Shared Function TryReadDimensionRange(dimensionObj As Object) As Boolean
        Dim minX As Double = 0R, minY As Double = 0R, maxX As Double = 0R, maxY As Double = 0R
        Return TryReadDimensionRangeValues(dimensionObj, minX, minY, maxX, maxY)
    End Function

    Public Shared Function TryReadDimensionRangeValues(dimensionObj As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double) As Boolean
        Return SdkDrawingViewCoordinateTransform.TryReadDimensionRange(dimensionObj, minX, minY, maxX, maxY)
    End Function

    Public Shared Function TryReadTrackDistance(dimensionObj As Object) As Double
        If dimensionObj Is Nothing Then Return 0R
        Try
            Return Convert.ToDouble(CallByName(dimensionObj, "TrackDistance", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0R
        End Try
    End Function

    Public Shared Function TryReadDisplayDataCounts(dimensionObj As Object, ByRef lineCount As Integer, ByRef arcCount As Integer, ByRef textCount As Integer) As Boolean
        lineCount = 0 : arcCount = 0 : textCount = 0
        If dimensionObj Is Nothing Then Return False
        Try
            Dim dd As Object = CallByName(dimensionObj, "GetDisplayData", CallType.Method)
            If dd Is Nothing Then Return False

            Try
                lineCount = Convert.ToInt32(CallByName(dd, "GetLineCount", CallType.Method), CultureInfo.InvariantCulture)
            Catch
                lineCount = 0
            End Try

            Try
                arcCount = Convert.ToInt32(CallByName(dd, "GetArcCount", CallType.Method), CultureInfo.InvariantCulture)
            Catch
                arcCount = 0
            End Try

            Try
                textCount = Convert.ToInt32(CallByName(dd, "GetTextCount", CallType.Method), CultureInfo.InvariantCulture)
            Catch
                textCount = 0
            End Try

            Return True
        Catch
            Return False
        End Try
    End Function

    ''' <summary>TrackDistance tipico para cotas TOTAL fuera de pieza (metros). Manual bandeja: ~66 mm sobre span ~1,12 m.</summary>
    Public Shared Function ComputeTotalTrackDistanceMeters(viewSpanMeters As Double,
                                                           side As DimensionPlacementSide,
                                                           Optional stackLane As Integer = 0) As Double
        If viewSpanMeters <= 0R Then viewSpanMeters = 0.01R
        Dim laneBoost As Double = 1.0R + (Math.Max(stackLane, 0) * 0.15R)
        Dim baseTrack As Double = Math.Max(viewSpanMeters * 0.06R * laneBoost, 0.011R)
        Dim maxTrack As Double = Math.Min(Math.Max(viewSpanMeters * 0.08R, 0.04R), Phase1Dimensioning.Phase1PlacementPreferences.MaxTotalTrackMeters)
        Return SignedTrackOffsetMeters(side, Math.Min(baseTrack, maxTrack))
    End Function

    Public Shared Function BuildExteriorTrackCandidates(spanMeters As Double,
                                                        side As DimensionPlacementSide,
                                                        stackLane As Integer) As IList(Of Double)
        Dim seen As New HashSet(Of Double)()
        Dim results As New List(Of Double)()

        For lane = Math.Max(stackLane, 0) To Math.Max(stackLane, 0) + 3
            Dim track = ComputeTotalTrackDistanceMeters(spanMeters, side, lane)
            Dim key = Math.Round(track, 6)
            If seen.Add(key) Then results.Add(track)
        Next

        For Each magnitude In Phase1Dimensioning.Phase1PlacementPreferences.ExteriorTrackLadderMeters
            Dim track = SignedTrackOffsetMeters(side, magnitude)
            Dim key = Math.Round(track, 6)
            If seen.Add(key) Then results.Add(track)
        Next

        results.Sort(Function(a, b) Math.Abs(a).CompareTo(Math.Abs(b)))
        Return results
    End Function

    Public Shared Function IsReasonableTotalTrackDistance(trackMeters As Double, viewSpanMeters As Double) As Boolean
        If Double.IsNaN(trackMeters) Then Return False
        Dim absTrack = Math.Abs(NormalizeTrackDistanceMeters(trackMeters))
        If absTrack < 0.006R Then Return False
        Dim maxAllowed = Math.Min(Math.Max(viewSpanMeters * 0.15R, 0.04R), Phase1Dimensioning.Phase1PlacementPreferences.MaxTotalTrackMeters + 0.01R)
        Return absTrack <= maxAllowed
    End Function

    Public Shared Function TrySetTotalTrackDistanceAbsolute(dimensionObj As Object,
                                                            side As DimensionPlacementSide,
                                                            viewSpanMeters As Double,
                                                            stackLane As Integer,
                                                            label As String,
                                                            logger As AppLogger) As Boolean
        If dimensionObj Is Nothing Then Return False
        Try
            Dim targetTrack = ComputeTotalTrackDistanceMeters(viewSpanMeters, side, stackLane)
            CallByName(dimensionObj, "TrackDistance", CallType.Let, targetTrack)
            Try
                CallByName(dimensionObj, "UpdateStatus", CallType.Method)
            Catch
            End Try
            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMV2][TOTAL_TRACK][SET] label={0} side={1} span={2:0.######} track={3:0.######}",
                                      label, side.ToString(), viewSpanMeters, targetTrack))
            Return True
        Catch ex As Exception
            logger?.Warn("[DIMV2][TOTAL_TRACK][FAIL] label=" & label & " error=" & ex.Message)
            Return False
        End Try
    End Function

    Public Shared Function TryRelocateDimension(dimensionObj As Object, candidate As DimensionCandidate, viewInfo As DrawingViewGeometryInfo, logger As AppLogger) As Boolean
        If dimensionObj Is Nothing OrElse candidate Is Nothing OrElse viewInfo Is Nothing Then Return False
        Try
            Dim coordsAreMillimeters As Boolean = SheetCoordinatesLookLikeMillimeters(viewInfo)
            Dim spanMeters As Double = ToSheetMeters(Math.Max(viewInfo.Width, viewInfo.Height), coordsAreMillimeters)
            Dim offsetMeters As Double = Math.Max(spanMeters * 0.18R, 0.008R)
            Dim usesExplicitAnchor As Boolean =
                Math.Abs(candidate.AnchorX) > 0.0000001R OrElse Math.Abs(candidate.AnchorY) > 0.0000001R

            Dim labelText As String = If(candidate.Label, String.Empty)
            If labelText.IndexOf("TOTAL", StringComparison.OrdinalIgnoreCase) >= 0 AndAlso Not usesExplicitAnchor Then
                Return TrySetTotalTrackDistanceAbsolute(
                    dimensionObj,
                    candidate.PlacementSide,
                    spanMeters,
                    0,
                    labelText,
                    logger)
            End If

            Dim targetX As Double = If(usesExplicitAnchor, candidate.AnchorX, viewInfo.CenterX)
            Dim targetY As Double = If(usesExplicitAnchor, candidate.AnchorY, viewInfo.CenterY)

            If Not usesExplicitAnchor Then
                Dim offNative = If(coordsAreMillimeters, offsetMeters * 1000.0R, offsetMeters)
                Select Case candidate.PlacementSide
                    Case DimensionPlacementSide.Top
                        targetX = SelectMidpointX(candidate, viewInfo)
                        targetY = viewInfo.MaxY + offNative
                    Case DimensionPlacementSide.Bottom
                        targetX = SelectMidpointX(candidate, viewInfo)
                        targetY = viewInfo.MinY - offNative
                    Case DimensionPlacementSide.Left
                        targetX = viewInfo.MinX - offNative
                        targetY = SelectMidpointY(candidate, viewInfo)
                    Case Else
                        targetX = viewInfo.MaxX + offNative
                        targetY = SelectMidpointY(candidate, viewInfo)
                End Select
            End If

            Dim minX As Double = 0R, minY As Double = 0R, maxX As Double = 0R, maxY As Double = 0R
            Dim hasRange As Boolean = TryReadDimensionRangeValues(dimensionObj, minX, minY, maxX, maxY)
            Dim currentTrack As Double = NormalizeTrackDistanceMeters(TryReadTrackDistance(dimensionObj))
            Dim targetTrack As Double
            Dim rangeUsesMillimeters As Boolean = ResolveDimensionRangeUsesMillimeters(minX, minY, maxX, maxY, viewInfo)
            Dim anchorUsesMillimeters As Boolean = coordsAreMillimeters

            ' Solid Edge: TrackDistance en metros = desplazamiento de la linea de cota respecto a la geometria.
            If hasRange Then
                If candidate.PlacementSide = DimensionPlacementSide.Top OrElse candidate.PlacementSide = DimensionPlacementSide.Bottom Then
                    Dim lineYMeters As Double = ToSheetMeters((minY + maxY) * 0.5R, rangeUsesMillimeters)
                    Dim desiredYMeters As Double = ToSheetMeters(targetY, anchorUsesMillimeters)
                    targetTrack = currentTrack + (desiredYMeters - lineYMeters)
                Else
                    Dim lineXMeters As Double = ToSheetMeters((minX + maxX) * 0.5R, rangeUsesMillimeters)
                    Dim desiredXMeters As Double = ToSheetMeters(targetX, anchorUsesMillimeters)
                    targetTrack = currentTrack + (desiredXMeters - lineXMeters)
                End If
            ElseIf Math.Abs(currentTrack) > 0.0000001R Then
                targetTrack = currentTrack
            Else
                targetTrack = SignedTrackOffsetMeters(candidate.PlacementSide, offsetMeters)
            End If

            targetTrack = ClampTrackDistanceToMeters(targetTrack)
            If labelText.IndexOf("TOTAL", StringComparison.OrdinalIgnoreCase) >= 0 Then
                Dim cappedTrack = ComputeTotalTrackDistanceMeters(spanMeters, candidate.PlacementSide, 0)
                If Math.Abs(targetTrack) > Math.Abs(cappedTrack) * 1.25R Then
                    targetTrack = cappedTrack
                End If
            End If
            CallByName(dimensionObj, "TrackDistance", CallType.Let, targetTrack)

            Try
                CallByName(dimensionObj, "UpdateStatus", CallType.Method)
            Catch
            End Try

            logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                      "[DIMV2][PLACE][POINT] candidate={0} x={1:0.######} y={2:0.######} track={3:0.######}",
                                      candidate.Label,
                                      targetX,
                                      targetY,
                                      targetTrack))
            Return True
        Catch ex As Exception
            logger?.Warn("[DIMV2][RELOCATE][FAIL] candidate=" & candidate.Label & " error=" & ex.Message)
            Return False
        End Try
    End Function

    Public Shared Sub TryDeleteDimension(dimensionObj As Object)
        If dimensionObj Is Nothing Then Return
        Try
            CallByName(dimensionObj, "Delete", CallType.Method)
        Catch
        End Try
    End Sub

    Public Shared Sub TryApplyStyle(dimensionObj As Object, styleObj As Object, logger As AppLogger)
        If dimensionObj Is Nothing OrElse styleObj Is Nothing Then Return
        Try
            logger?.Log("[DIM][STYLE][APPLY][TRY] " & SafeString(CallByName(styleObj, "Name", CallType.Get)))
            CallByName(dimensionObj, "Style", CallType.Let, styleObj)
            logger?.Log("[DIM][STYLE][APPLY][OK] " & SafeString(CallByName(styleObj, "Name", CallType.Get)))
        Catch ex As Exception
            logger?.Warn("[DIM][STYLE][APPLY][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Sub TrySetConstraintFalse(dimensionObj As Object)
        If dimensionObj Is Nothing Then Return
        Try
            CallByName(dimensionObj, "Constraint", CallType.Let, False)
        Catch
        End Try
    End Sub

    Private Shared Function TryGetReference(srcObj As Object) As Object
        If srcObj Is Nothing Then Return Nothing
        Try
            Return CallByName(srcObj, "Reference", CallType.Get)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function TryReadDimensionStatus(dimensionObj As Object) As Integer
        If dimensionObj Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(dimensionObj, "StatusOfDimension", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function TryReadRelatedCount(dimensionObj As Object) As Integer
        If dimensionObj Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(dimensionObj, "GetRelatedCount", CallType.Method), CultureInfo.InvariantCulture)
        Catch
        End Try

        Try
            Dim count As Integer = 0
            CallByName(dimensionObj, "GetRelatedCount", CallType.Method, count)
            Return count
        Catch
        End Try

        Return 0
    End Function

    Private Shared Function SafeString(value As Object) As String
        If value Is Nothing Then Return String.Empty
        Try
            Return Convert.ToString(value, CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function SelectMidpointX(candidate As DimensionCandidate, viewInfo As DrawingViewGeometryInfo) As Double
        If candidate IsNot Nothing AndAlso candidate.PickPoint1 IsNot Nothing AndAlso candidate.PickPoint2 IsNot Nothing Then
            Return (candidate.PickPoint1.X + candidate.PickPoint2.X) * 0.5R
        End If
        Return viewInfo.CenterX
    End Function

    Private Shared Function SelectMidpointY(candidate As DimensionCandidate, viewInfo As DrawingViewGeometryInfo) As Double
        If candidate IsNot Nothing AndAlso candidate.PickPoint1 IsNot Nothing AndAlso candidate.PickPoint2 IsNot Nothing Then
            Return (candidate.PickPoint1.Y + candidate.PickPoint2.Y) * 0.5R
        End If
        Return viewInfo.CenterY
    End Function

    Private Shared Function AreFinite(ParamArray values As Double()) As Boolean
        For Each value In values
            If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return False
        Next
        Return True
    End Function

    ''' <summary>Offset exterior tipico en metros para TrackDistance.</summary>
    Public Shared Function ComputeExteriorOffsetMeters(viewInfo As DrawingViewGeometryInfo) As Double
        If viewInfo Is Nothing Then Return 0.008R
        Dim coordsAreMillimeters As Boolean = SheetCoordinatesLookLikeMillimeters(viewInfo)
        Dim spanMeters = ToSheetMeters(Math.Max(viewInfo.Width, viewInfo.Height), coordsAreMillimeters)
        Return Math.Max(spanMeters * 0.18R, 0.008R)
    End Function

    ''' <summary>Solid Edge usa metros en TrackDistance. Corrige valores claramente en mm.</summary>
    Public Shared Function ClampTrackDistanceToMeters(track As Double) As Double
        If Double.IsNaN(track) OrElse track = 0R Then Return track
        Dim absTrack = Math.Abs(track)
        If absTrack >= 1.0R AndAlso absTrack < 500.0R Then Return track / 1000.0R
        Return track
    End Function

    Public Shared Function NormalizeTrackDistanceMeters(track As Double) As Double
        Return ClampTrackDistanceToMeters(track)
    End Function

    Public Shared Function NormalizeGeometrySpanToMeters(span As Double) As Double
        Return ToSheetMeters(span, SheetCoordinatesLookLikeMillimetersFromSpan(span))
    End Function

    Public Shared Function SheetCoordinatesLookLikeMillimeters(viewInfo As DrawingViewGeometryInfo) As Boolean
        If viewInfo Is Nothing Then Return False
        Return SheetCoordinatesLookLikeMillimetersFromSpan(Math.Max(viewInfo.Width, viewInfo.Height))
    End Function

    Public Shared Function ToSheetMeters(value As Double, coordsAreMillimeters As Boolean) As Double
        If Double.IsNaN(value) Then Return value
        If coordsAreMillimeters Then Return value / 1000.0R
        Return value
    End Function

    Public Shared Function SheetCoordinatesLookLikeMillimetersFromSpan(span As Double) As Boolean
        If Double.IsNaN(span) OrElse span <= 0R Then Return False
        Return span >= 5.0R
    End Function

    Public Shared Function ResolveDimensionRangeUsesMillimeters(minX As Double,
                                                              minY As Double,
                                                              maxX As Double,
                                                              maxY As Double,
                                                              viewInfo As DrawingViewGeometryInfo) As Boolean
        Dim rangeSpan = Math.Max(Math.Abs(maxX - minX), Math.Abs(maxY - minY))
        Dim maxAbs = Math.Max(Math.Max(Math.Abs(minX), Math.Abs(maxX)), Math.Max(Math.Abs(minY), Math.Abs(maxY)))
        If SheetCoordinatesLookLikeMillimetersFromSpan(rangeSpan) OrElse maxAbs >= 5.0R Then
            Return True
        End If
        If viewInfo IsNot Nothing AndAlso SheetCoordinatesLookLikeMillimeters(viewInfo) Then
            Return True
        End If
        Return False
    End Function

    Public Shared Function ResolveDimensionRangeUsesMillimeters(minX As Double,
                                                              minY As Double,
                                                              maxX As Double,
                                                              maxY As Double,
                                                              view As SdkDimensionViewInfo) As Boolean
        If view IsNot Nothing Then
            Dim rawAligned = SdkDrawingViewCoordinateTransform.RangeAlignsWithRawBBox(minX, minY, maxX, maxY, view)
            Dim sheetAligned = SdkDrawingViewCoordinateTransform.RangeAlignsWithSheetBBox(minX, minY, maxX, maxY, view)
            If rawAligned AndAlso Not sheetAligned Then
                Dim rawSpan = Math.Max(Math.Abs(view.RawBBoxMaxX - view.RawBBoxMinX), Math.Abs(view.RawBBoxMaxY - view.RawBBoxMinY))
                Return SheetCoordinatesLookLikeMillimetersFromSpan(rawSpan)
            End If
            If sheetAligned AndAlso Not rawAligned Then
                Dim sheetSpan = Math.Max(Math.Abs(view.SheetBBoxMaxX - view.SheetBBoxMinX), Math.Abs(view.SheetBBoxMaxY - view.SheetBBoxMinY))
                Return SheetCoordinatesLookLikeMillimetersFromSpan(sheetSpan)
            End If
            Return ResolveDimensionRangeUsesMillimeters(minX, minY, maxX, maxY, view.Geometry)
        End If
        Return ResolveDimensionRangeUsesMillimeters(minX, minY, maxX, maxY, CType(Nothing, DrawingViewGeometryInfo))
    End Function

    Public Shared Function TryBumpTrackDistanceOutside(dimensionObj As Object,
                                                       side As DimensionPlacementSide,
                                                       viewSpanMeters As Double,
                                                       logger As AppLogger,
                                                       label As String) As Boolean
        If dimensionObj Is Nothing OrElse viewSpanMeters <= 0R Then Return False

        For lane As Integer = 0 To 3
            If TrySetTotalTrackDistanceAbsolute(dimensionObj, side, viewSpanMeters, lane, label, logger) Then
                Return True
            End If
        Next

        Return False
    End Function

    Private Shared Function SignedTrackOffsetMeters(side As DimensionPlacementSide, offsetMeters As Double) As Double
        Dim off = Math.Max(Math.Abs(offsetMeters), 0.008R)
        Select Case side
            Case DimensionPlacementSide.Bottom, DimensionPlacementSide.Left
                Return -off
            Case Else
                Return off
        End Select
    End Function
End Class
