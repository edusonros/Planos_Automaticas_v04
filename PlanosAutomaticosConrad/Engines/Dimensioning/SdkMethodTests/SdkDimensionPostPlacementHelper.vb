Option Strict Off

Imports System
Imports System.Globalization
Imports Microsoft.VisualBasic
Imports SolidEdgeFrameworkSupport

Namespace SdkMethodTests

    ''' <summary>
    ''' Post-colocacion de laboratorio: UpdateStatus, TrackDistance apilado y relocate via DimensionPlacementService.
    ''' </summary>
    Public NotInheritable Class SdkDimensionPostPlacementHelper
        ''' <summary>
        ''' Off: no tocar TrackDistance tras crear (2C estable).
        ''' SafeIncremental: incrementos pequeños acotados al span de la vista (metros).
        ''' RelocateSides: legacy 2D roto — TryRelocateDimension con anclas lejanas.
        ''' </summary>
        Public Const TrackStackMode As String = "Off"

        Private Sub New()
        End Sub

        Public Shared Function TryUpdateStatus(dimObj As Object) As Boolean
            If dimObj Is Nothing Then Return False
            Try
                CallByName(dimObj, "UpdateStatus", CallType.Method)
                Return True
            Catch
                Return False
            End Try
        End Function

        Public Shared Function TryApplyMinimalOutsideBodyPlacement(dimObj As Object,
                                                                 view As SdkDimensionViewInfo,
                                                                 logger As AppLogger) As Boolean
            Dim offsetMeters = Math.Max(ComputeViewSpan(view) * 0.12R, 0.008R)
            Dim coordsAreMillimeters = DimensionPlacementService.SheetCoordinatesLookLikeMillimeters(view.Geometry)
            Dim offsetNative = If(coordsAreMillimeters, offsetMeters * 1000.0R, offsetMeters)
            Return TryApplyOutsideBodyPlacement(dimObj, view, DimensionPlacementSide.Bottom,
                offsetNative, "SDKTEST_POST_PLACE", logger)
        End Function

        Public Shared Function TryApplySafeIncrementalTrack(dimObj As Object,
                                                            view As SdkDimensionViewInfo,
                                                            stackIndex As Integer,
                                                            logger As AppLogger) As Boolean
            If dimObj Is Nothing OrElse view Is Nothing OrElse stackIndex < 0 Then Return False

            Dim span = NormalizeViewSpanMeters(view)
            Dim stepSize = Math.Max(span * 0.035R, 0.003R)
            Dim current = DimensionPlacementService.NormalizeTrackDistanceMeters(DimensionPlacementService.TryReadTrackDistance(dimObj))
            Dim baseAbs = Math.Max(Math.Abs(current), Math.Max(span * 0.06R, 0.006R))
            Dim targetAbs = baseAbs + (stepSize * (1.0R + (stackIndex * 0.55R)))
            Dim maxAllowed = Math.Max(span * 0.2R, 0.012R)
            targetAbs = Math.Min(targetAbs, maxAllowed)

            Dim sign = 1.0R
            If Math.Abs(current) > 0.0000001R Then
                sign = Math.Sign(current)
            ElseIf (stackIndex Mod 2) = 1 Then
                sign = -1.0R
            End If

            Dim targetTrack = DimensionPlacementService.NormalizeTrackDistanceMeters(sign * targetAbs)
            Try
                CallByName(dimObj, "TrackDistance", CallType.Let, targetTrack)
                TryUpdateStatus(dimObj)
                logger?.Log("[SDKTEST][TRACK_SAFE][APPLY] view=" & view.ViewName &
                            " lane=" & stackIndex.ToString(CultureInfo.InvariantCulture) &
                            " span=" & Fmt(span) &
                            " trackBefore=" & Fmt(current) &
                            " trackAfter=" & Fmt(targetTrack) &
                            " maxAllowed=" & Fmt(maxAllowed))
                Return True
            Catch ex As Exception
                logger?.Warn("[SDKTEST][TRACK_SAFE][FAIL] " & ex.Message)
                Return False
            End Try
        End Function

        Public Shared Function TryApplyStackedOutsideBodyPlacement(dimObj As Object,
                                                                 view As SdkDimensionViewInfo,
                                                                 stackIndex As Integer,
                                                                 logger As AppLogger) As Boolean
            If stackIndex < 0 Then Return False
            Dim sides As DimensionPlacementSide() = {
                DimensionPlacementSide.Bottom,
                DimensionPlacementSide.Top,
                DimensionPlacementSide.Right,
                DimensionPlacementSide.Left
            }
            Dim side = sides(stackIndex Mod sides.Length)
            Dim span = NormalizeViewSpanMeters(view)
            Dim offsetMeters = Math.Max(span * 0.12R, 0.008R)
            Dim laneBoost = 1.0R + ((stackIndex \ sides.Length) * 0.85R)
            Dim coordsAreMillimeters = DimensionPlacementService.SheetCoordinatesLookLikeMillimeters(view.Geometry)
            Dim offsetNative = If(coordsAreMillimeters, offsetMeters * laneBoost * 1000.0R, offsetMeters * laneBoost)
            Return TryApplyOutsideBodyPlacement(dimObj, view, side, offsetNative,
                "SDKTEST_TRACK_STACK_" & stackIndex.ToString(CultureInfo.InvariantCulture), logger)
        End Function

        Private Shared Function TryApplyOutsideBodyPlacement(dimObj As Object,
                                                           view As SdkDimensionViewInfo,
                                                           side As DimensionPlacementSide,
                                                           offset As Double,
                                                           label As String,
                                                           logger As AppLogger) As Boolean
            If dimObj Is Nothing OrElse view Is Nothing OrElse view.Geometry Is Nothing Then Return False
            If Double.IsNaN(view.SheetBBoxMinX) OrElse Double.IsNaN(view.SheetBBoxMaxX) Then Return False

            Dim anchorX = (view.SheetBBoxMinX + view.SheetBBoxMaxX) * 0.5R
            Dim anchorY = (view.SheetBBoxMinY + view.SheetBBoxMaxY) * 0.5R
            Select Case side
                Case DimensionPlacementSide.Top
                    anchorY = view.SheetBBoxMaxY + offset
                Case DimensionPlacementSide.Bottom
                    anchorY = view.SheetBBoxMinY - offset
                Case DimensionPlacementSide.Left
                    anchorX = view.SheetBBoxMinX - offset
                Case Else
                    anchorX = view.SheetBBoxMaxX + offset
            End Select

            Dim candidate As New DimensionCandidate With {
                .ViewName = view.ViewName,
                .PlacementSide = side,
                .AnchorX = anchorX,
                .AnchorY = anchorY,
                .Label = label
            }

            logger?.Log("[SDKTEST][TRACK_STACK][TRY] view=" & view.ViewName &
                          " side=" & side.ToString() &
                          " stackOffset=" & Fmt(offset) &
                          " anchor=(" & Fmt(anchorX) & "," & Fmt(anchorY) & ")")
            Return DimensionPlacementService.TryRelocateDimension(dimObj, candidate, view.Geometry, logger)
        End Function

        Public Shared Sub ApplyPostCreatePipeline(dimObj As Object,
                                                view As SdkDimensionViewInfo,
                                                trial As SdkDimensionTrialRecord,
                                                logger As AppLogger)
            If dimObj Is Nothing OrElse view Is Nothing OrElse trial Is Nothing Then Return

            trial.PostPlacementStatus = "None"
            trial.TrackDistanceStatus = "None"
            TryUpdateStatus(dimObj)
            SdkDrawingViewCoordinateTransform.EvaluateCreatedDimensionRange(dimObj, view, trial)

            Dim needsRawFix = trial.DimRangeDegenerate OrElse
                              (trial.DimRangeRawSafe AndAlso Not trial.DimRangeSheetSafe)
            If needsRawFix Then
                ApplyRawSpaceFix(dimObj, view, trial, logger)
            End If

            If ShouldApplyTrackStack(trial) Then
                ApplyTrackDistanceStack(dimObj, view, trial, logger)
            ElseIf trial.StackLaneIndex >= 0 AndAlso
                   Not String.Equals(trial.ProximityCoordMode, "Raw", StringComparison.OrdinalIgnoreCase) Then
                trial.TrackDistanceStatus = "Skipped"
            End If
        End Sub

        Private Shared Sub ApplyRawSpaceFix(dimObj As Object,
                                            view As SdkDimensionViewInfo,
                                            trial As SdkDimensionTrialRecord,
                                            logger As AppLogger)
            Dim sheetSafeBefore = trial.DimRangeSheetSafe
            If TryApplyMinimalOutsideBodyPlacement(dimObj, view, logger) Then
                trial.PostPlacementStatus = "Applied"
                TryUpdateStatus(dimObj)
                SdkDrawingViewCoordinateTransform.EvaluateCreatedDimensionRange(dimObj, view, trial)
                If trial.DimRangeSheetSafe AndAlso Not sheetSafeBefore Then
                    trial.PostPlacementStatus = "Improved"
                ElseIf trial.DimRangeSheetSafe = sheetSafeBefore Then
                    trial.PostPlacementStatus = "NoChange"
                End If
            Else
                trial.PostPlacementStatus = "Failed"
            End If

            logger?.Log("[SDKTEST][POST_PLACE][RESULT] method=" & trial.MethodName &
                        " view=" & trial.ViewName &
                        " status=" & If(trial.PostPlacementStatus, "") &
                        " dimRange=(" & Fmt(trial.DimRangeMinX) & "," & Fmt(trial.DimRangeMinY) & ")-(" & Fmt(trial.DimRangeMaxX) & "," & Fmt(trial.DimRangeMaxY) & ")" &
                        " sheetSafe=" & trial.DimRangeSheetSafe.ToString() &
                        " rawSafe=" & trial.DimRangeRawSafe.ToString())
        End Sub

        Private Shared Sub ApplyTrackDistanceStack(dimObj As Object,
                                                   view As SdkDimensionViewInfo,
                                                   trial As SdkDimensionTrialRecord,
                                                   logger As AppLogger)
            Dim trackBefore = DimensionPlacementService.TryReadTrackDistance(dimObj)
            Dim sides As DimensionPlacementSide() = {
                DimensionPlacementSide.Bottom,
                DimensionPlacementSide.Top,
                DimensionPlacementSide.Right,
                DimensionPlacementSide.Left
            }
            trial.PlacementSideUsed = sides(trial.StackLaneIndex Mod sides.Length).ToString()

            Dim applied As Boolean = False
            If String.Equals(TrackStackMode, "SafeIncremental", StringComparison.OrdinalIgnoreCase) Then
                trial.PlacementSideUsed = "Incremental"
                applied = TryApplySafeIncrementalTrack(dimObj, view, trial.StackLaneIndex, logger)
            ElseIf String.Equals(TrackStackMode, "RelocateSides", StringComparison.OrdinalIgnoreCase) Then
                applied = TryApplyStackedOutsideBodyPlacement(dimObj, view, trial.StackLaneIndex, logger)
            Else
                trial.TrackDistanceStatus = "Skipped"
                Return
            End If

            If applied Then
                trial.TrackDistanceStatus = "Applied"
                trial.TrackDistanceApplied = DimensionPlacementService.TryReadTrackDistance(dimObj)
                TryUpdateStatus(dimObj)
                SdkDrawingViewCoordinateTransform.EvaluateCreatedDimensionRange(dimObj, view, trial)
                logger?.Log("[SDKTEST][TRACK_STACK][RESULT] method=" & trial.MethodName &
                            " view=" & trial.ViewName &
                            " lane=" & trial.StackLaneIndex.ToString(CultureInfo.InvariantCulture) &
                            " side=" & If(trial.PlacementSideUsed, "") &
                            " trackBefore=" & Fmt(trackBefore) &
                            " trackAfter=" & Fmt(trial.TrackDistanceApplied) &
                            " dimRange=(" & Fmt(trial.DimRangeMinX) & "," & Fmt(trial.DimRangeMinY) & ")-(" & Fmt(trial.DimRangeMaxX) & "," & Fmt(trial.DimRangeMaxY) & ")")
            Else
                trial.TrackDistanceStatus = "Failed"
            End If
        End Sub

        Private Shared Function ShouldApplyTrackStack(trial As SdkDimensionTrialRecord) As Boolean
            If trial Is Nothing OrElse trial.StackLaneIndex < 0 Then Return False
            If String.Equals(trial.ProximityCoordMode, "Raw", StringComparison.OrdinalIgnoreCase) Then Return False
            If String.Equals(trial.MethodName, "VIEW_SKIP", StringComparison.OrdinalIgnoreCase) Then Return False
            Return String.Equals(TrackStackMode, "SafeIncremental", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(TrackStackMode, "RelocateSides", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function ComputeViewSpan(view As SdkDimensionViewInfo) As Double
            Return NormalizeViewSpanMeters(view)
        End Function

        Private Shared Function NormalizeViewSpanMeters(view As SdkDimensionViewInfo) As Double
            If view Is Nothing Then Return 0.01R
            Dim span = Math.Max(view.SheetBBoxMaxX - view.SheetBBoxMinX, view.SheetBBoxMaxY - view.SheetBBoxMinY)
            Return DimensionPlacementService.NormalizeGeometrySpanToMeters(span)
        End Function

        Private Shared Function Fmt(value As Double) As String
            If Double.IsNaN(value) Then Return "NaN"
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function
    End Class

End Namespace
