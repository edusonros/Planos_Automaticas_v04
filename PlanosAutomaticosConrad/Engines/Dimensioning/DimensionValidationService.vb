Imports System
Imports System.Collections.Generic
Imports System.Globalization

Public NotInheritable Class DimensionValidationService
    Private Const MinTrackDistanceM As Double = 0.003R
    Private Const MaxTrackDistanceM As Double = 0.08R
    Private Const BorderMarginM As Double = 0.002R

    Private Sub New()
    End Sub

    Public Shared Function ValidateAndNormalize(
        sheet As Object,
        dimensionObj As Object,
        candidate As DimensionCandidate,
        viewInfo As DrawingViewGeometryInfo,
        protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
        fingerprints As ISet(Of String),
        logger As AppLogger,
        result As DimensionResult) As Boolean

        If dimensionObj Is Nothing Then Return False

        Dim lineCount As Integer = 0
        Dim textCount As Integer = 0
        Dim arcCount As Integer = 0
        DimensionPlacementService.TryReadDisplayDataCounts(dimensionObj, lineCount, arcCount, textCount)
        logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[DIMV2][VALIDATE][DISPLAYDATA] candidate={0} lineCount={1} arcCount={2} textCount={3}",
                                  SafeLabel(candidate),
                                  lineCount,
                                  arcCount,
                                  textCount))

        If lineCount <= 0 OrElse textCount <= 0 Then
            logger?.Warn("[DIMV2][VALIDATE][GHOST] candidate=" & SafeLabel(candidate) & " delete=True")
            DimensionPlacementService.TryDeleteDimension(dimensionObj)
            If result IsNot Nothing Then
                result.DimensionsDeleted += 1
                result.DimensionsGhostDeleted += 1
            End If
            Return False
        End If

        Dim minX As Double = 0, minY As Double = 0, maxX As Double = 0, maxY As Double = 0
        Dim hasRange As Boolean = DimensionPlacementService.TryReadDimensionRangeValues(dimensionObj, minX, minY, maxX, maxY)
        logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[DIMV2][VALIDATE][RANGE] candidate={0} hasRange={1} minX={2:0.######} minY={3:0.######} maxX={4:0.######} maxY={5:0.######}",
                                  SafeLabel(candidate),
                                  hasRange,
                                  minX,
                                  minY,
                                  maxX,
                                  maxY))

        Dim trackDistance As Double = Math.Abs(DimensionPlacementService.TryReadTrackDistance(dimensionObj))
        logger?.Log(String.Format(CultureInfo.InvariantCulture,
                                  "[DIMV2][VALIDATE][TRACKDISTANCE] candidate={0} value={1:0.######}",
                                  SafeLabel(candidate),
                                  trackDistance))

        Dim relocated As Boolean = False
        If viewInfo IsNot Nothing Then
            If (hasRange AndAlso IsSuspiciousRange(minX, minY, maxX, maxY, viewInfo, candidate)) OrElse
               trackDistance < MinTrackDistanceM OrElse trackDistance > MaxTrackDistanceM Then
                logger?.Log("[DIMV2][RELOCATE][TRY] candidate=" & SafeLabel(candidate))
                relocated = DimensionPlacementService.TryRelocateDimension(dimensionObj, candidate, viewInfo, logger)
                logger?.Log("[DIMV2][RELOCATE][" & If(relocated, "OK", "FAIL") & "] candidate=" & SafeLabel(candidate))
                If relocated AndAlso result IsNot Nothing Then result.DimensionsRepositioned += 1
                If relocated Then
                    hasRange = DimensionPlacementService.TryReadDimensionRangeValues(dimensionObj, minX, minY, maxX, maxY)
                    trackDistance = Math.Abs(DimensionPlacementService.TryReadTrackDistance(dimensionObj))
                End If
            End If
        End If

        If Not hasRange Then
            logger?.Warn("[DIMV2][VALIDATE][FAIL] candidate=" & SafeLabel(candidate) & " reason=no_dimension_range")
            DimensionPlacementService.TryDeleteDimension(dimensionObj)
            If result IsNot Nothing Then result.DimensionsDeleted += 1
            Return False
        End If

        If trackDistance < MinTrackDistanceM OrElse trackDistance > MaxTrackDistanceM Then
            logger?.Warn("[DIMV2][VALIDATE][FAIL] candidate=" & SafeLabel(candidate) & " reason=trackdistance_out_of_range")
            DimensionPlacementService.TryDeleteDimension(dimensionObj)
            If result IsNot Nothing Then result.DimensionsDeleted += 1
            Return False
        End If

        If viewInfo IsNot Nothing AndAlso IsSuspiciousRange(minX, minY, maxX, maxY, viewInfo, candidate) Then
            logger?.Warn("[DIMV2][VALIDATE][FAIL] candidate=" & SafeLabel(candidate) & " reason=suspicious_range")
            DimensionPlacementService.TryDeleteDimension(dimensionObj)
            If result IsNot Nothing Then result.DimensionsDeleted += 1
            Return False
        End If

        If IsOutsideSheet(sheet, minX, minY, maxX, maxY) Then
            logger?.Warn("[DIMV2][VALIDATE][FAIL] candidate=" & SafeLabel(candidate) & " reason=outside_sheet")
            DimensionPlacementService.TryDeleteDimension(dimensionObj)
            If result IsNot Nothing Then result.DimensionsDeleted += 1
            Return False
        End If

        If IntersectsProtectedZone(minX, minY, maxX, maxY, protectedZones, logger, candidate) Then
            If viewInfo IsNot Nothing AndAlso Not relocated Then
                logger?.Log("[DIMV2][RELOCATE][TRY] candidate=" & SafeLabel(candidate) & " reason=zone_overlap")
                relocated = DimensionPlacementService.TryRelocateDimension(dimensionObj, candidate, viewInfo, logger)
                logger?.Log("[DIMV2][RELOCATE][" & If(relocated, "OK", "FAIL") & "] candidate=" & SafeLabel(candidate) & " reason=zone_overlap")
                If relocated AndAlso result IsNot Nothing Then result.DimensionsRepositioned += 1
                hasRange = DimensionPlacementService.TryReadDimensionRangeValues(dimensionObj, minX, minY, maxX, maxY)
                trackDistance = Math.Abs(DimensionPlacementService.TryReadTrackDistance(dimensionObj))
            End If

            If Not hasRange OrElse
               trackDistance < MinTrackDistanceM OrElse
               trackDistance > MaxTrackDistanceM OrElse
               IntersectsProtectedZone(minX, minY, maxX, maxY, protectedZones, Nothing, candidate) Then
                logger?.Warn("[DIMV2][VALIDATE][FAIL] candidate=" & SafeLabel(candidate) & " reason=protected_zone_overlap")
                DimensionPlacementService.TryDeleteDimension(dimensionObj)
                If result IsNot Nothing Then result.DimensionsDeleted += 1
                Return False
            End If
        End If

        Dim fingerprint As String = BuildFingerprint(candidate, minX, minY, maxX, maxY, lineCount, textCount)
        logger?.Log("[DIMV2][FINGERPRINT][ADD] " & fingerprint)
        If fingerprints IsNot Nothing AndAlso Not fingerprints.Add(fingerprint) Then
            logger?.Warn("[DIMV2][FINGERPRINT][DUPLICATE][DELETE] candidate=" & SafeLabel(candidate))
            DimensionPlacementService.TryDeleteDimension(dimensionObj)
            If result IsNot Nothing Then
                result.DimensionsDeleted += 1
                result.DimensionsDuplicateDeleted += 1
            End If
            Return False
        End If

        logger?.Log("[DIMV2][VALIDATE][OK] candidate=" & SafeLabel(candidate))
        If result IsNot Nothing Then result.DimensionsValidated += 1
        Return True
    End Function

    Private Shared Function IsOutsideSheet(sheet As Object, minX As Double, minY As Double, maxX As Double, maxY As Double) As Boolean
        If sheet Is Nothing Then Return False
        Try
            Dim x1 As Double = 0, y1 As Double = 0, x2 As Double = 0, y2 As Double = 0
            CallByName(sheet, "Range", CallType.Method, x1, y1, x2, y2)
            Dim sMinX As Double = Math.Min(x1, x2) - BorderMarginM
            Dim sMinY As Double = Math.Min(y1, y2) - BorderMarginM
            Dim sMaxX As Double = Math.Max(x1, x2) + BorderMarginM
            Dim sMaxY As Double = Math.Max(y1, y2) + BorderMarginM
            Return minX < sMinX OrElse maxX > sMaxX OrElse minY < sMinY OrElse maxY > sMaxY
        Catch
            Return False
        End Try
    End Function

    Private Shared Function IntersectsProtectedZone(
        minX As Double,
        minY As Double,
        maxX As Double,
        maxY As Double,
        protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
        logger As AppLogger,
        candidate As DimensionCandidate) As Boolean

        If protectedZones Is Nothing Then Return False
        For Each zone In protectedZones
            If zone Is Nothing Then Continue For
            If Not zone.IsProtectedForDimensions Then Continue For
            If Not (maxX < zone.MinX OrElse minX > zone.MaxX OrElse maxY < zone.MinY OrElse minY > zone.MaxY) Then
                If logger IsNot Nothing Then
                    logger.Warn("[DIMV2][ZONE][" & zone.Name & "] candidate=" & SafeLabel(candidate))
                End If
                Return True
            End If
        Next
        Return False
    End Function

    Private Shared Function IsSuspiciousRange(
        minX As Double,
        minY As Double,
        maxX As Double,
        maxY As Double,
        viewInfo As DrawingViewGeometryInfo,
        candidate As DimensionCandidate) As Boolean

        If viewInfo Is Nothing Then Return False

        Dim centerX As Double = (minX + maxX) * 0.5R
        Dim centerY As Double = (minY + maxY) * 0.5R
        Dim dimWidth As Double = Math.Abs(maxX - minX)
        Dim dimHeight As Double = Math.Abs(maxY - minY)
        Dim allowedOffset As Double = Math.Max(viewInfo.Width, viewInfo.Height) * 3.0R + 0.03R

        If Math.Abs(centerX - viewInfo.CenterX) > allowedOffset OrElse Math.Abs(centerY - viewInfo.CenterY) > allowedOffset Then
            Return True
        End If

        If candidate IsNot Nothing Then
            If candidate.CandidateType = DimensionCandidateType.HorizontalTotal OrElse candidate.CandidateType = DimensionCandidateType.HolePositionX Then
                If dimWidth > Math.Max(candidate.ExpectedValue, 0.001R) * 10.0R Then Return True
            End If
            If candidate.CandidateType = DimensionCandidateType.VerticalTotal OrElse candidate.CandidateType = DimensionCandidateType.HolePositionY Then
                If dimHeight > Math.Max(candidate.ExpectedValue, 0.001R) * 10.0R Then Return True
            End If
        End If

        Return False
    End Function

    Private Shared Function BuildFingerprint(
        candidate As DimensionCandidate,
        minX As Double,
        minY As Double,
        maxX As Double,
        maxY As Double,
        lineCount As Integer,
        textCount As Integer) As String

        Dim nominal As Double = 0R
        If candidate IsNot Nothing Then nominal = Math.Round(candidate.ExpectedValue, 4, MidpointRounding.AwayFromZero)
        Return String.Format(CultureInfo.InvariantCulture,
                             "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}",
                             If(candidate Is Nothing, "NO_VIEW", candidate.ViewName),
                             If(candidate Is Nothing, "NO_ROLE", candidate.ViewRole),
                             If(candidate Is Nothing, "NO_TYPE", candidate.CandidateType.ToString()),
                             nominal,
                             If(candidate Is Nothing, "NO_SIDE", candidate.PlacementSide.ToString()),
                             If(candidate Is Nothing OrElse String.IsNullOrWhiteSpace(candidate.Signature), "NO_SIG", candidate.Signature),
                             Math.Round((minX + maxX) * 0.5R, 3, MidpointRounding.AwayFromZero),
                             Math.Round((minY + maxY) * 0.5R, 3, MidpointRounding.AwayFromZero),
                             lineCount,
                             textCount)
    End Function

    Private Shared Function SafeLabel(candidate As DimensionCandidate) As String
        If candidate Is Nothing OrElse String.IsNullOrWhiteSpace(candidate.Label) Then Return "(sin_label)"
        Return candidate.Label
    End Function
End Class
