Imports System
Imports System.Collections.Generic
Imports System.Globalization

Public NotInheritable Class DimensionDuplicateCleanup
    Private Const ViewMatchMarginM As Double = 0.01R

    Private Sub New()
    End Sub

    Public Shared Function RemoveOverlappingDuplicates(sheet As Object,
                                                       viewInfos As IList(Of DrawingViewGeometryInfo),
                                                       logger As AppLogger) As Integer
        If sheet Is Nothing Then Return 0

        Dim dims As Object = Nothing
        Try
            dims = CallByName(sheet, "Dimensions", CallType.Get)
        Catch
            Return 0
        End Try

        Dim count As Integer = SafeCount(dims)
        If count <= 1 Then Return 0

        Dim snapshot As New List(Of Object)()
        For i As Integer = 1 To count
            Try
                Dim dimObj As Object = CallByName(dims, "Item", CallType.Method, i)
                If dimObj IsNot Nothing Then snapshot.Add(dimObj)
            Catch
            End Try
        Next

        Dim survivors As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim deleted As Integer = 0

        For Each dimObj In snapshot
            Dim entry As DimensionDuplicateEntry = CreateEntry(dimObj, viewInfos)
            If entry Is Nothing Then Continue For

            If survivors.Add(entry.DuplicateKey) Then Continue For

            DimensionPlacementService.TryDeleteDimension(dimObj)
            deleted += 1
            logger?.Warn("[DIMV2][POST_DUPLICATE][DELETE] key=" & entry.DuplicateKey)
        Next

        If deleted > 0 Then
            logger?.Log("[DIMV2][POST_DUPLICATE][SUMMARY] deleted=" & deleted.ToString(CultureInfo.InvariantCulture))
        End If

        Return deleted
    End Function

    Private Shared Function CreateEntry(dimObj As Object,
                                        viewInfos As IList(Of DrawingViewGeometryInfo)) As DimensionDuplicateEntry
        If dimObj Is Nothing Then Return Nothing

        Dim minX As Double = 0R
        Dim minY As Double = 0R
        Dim maxX As Double = 0R
        Dim maxY As Double = 0R
        If Not DimensionPlacementService.TryReadDimensionRangeValues(dimObj, minX, minY, maxX, maxY) Then Return Nothing

        Dim width As Double = Math.Abs(maxX - minX)
        Dim height As Double = Math.Abs(maxY - minY)
        Dim centerX As Double = (minX + maxX) * 0.5R
        Dim centerY As Double = (minY + maxY) * 0.5R
        Dim nominal As Double = Math.Round(ReadDimensionValue(dimObj), 4, MidpointRounding.AwayFromZero)
        Dim lineCount As Integer = 0
        Dim arcCount As Integer = 0
        Dim textCount As Integer = 0
        DimensionPlacementService.TryReadDisplayDataCounts(dimObj, lineCount, arcCount, textCount)

        Dim hostView As DrawingViewGeometryInfo = MatchView(viewInfos, centerX, centerY)
        Dim viewName As String = If(hostView Is Nothing OrElse String.IsNullOrWhiteSpace(hostView.ViewName), "NO_VIEW", hostView.ViewName)

        Dim orientation As String = "Radial"
        Dim side As String = "Centered"
        If width >= height * 1.25R Then
            orientation = "Horizontal"
            If hostView IsNot Nothing Then
                side = If(centerY >= hostView.CenterY, "Top", "Bottom")
            End If
        ElseIf height >= width * 1.25R Then
            orientation = "Vertical"
            If hostView IsNot Nothing Then
                side = If(centerX >= hostView.CenterX, "Right", "Left")
            End If
        End If

        Dim duplicateKey As String = String.Format(CultureInfo.InvariantCulture,
                                                   "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}",
                                                   viewName,
                                                   orientation,
                                                   side,
                                                   nominal,
                                                   Math.Round(centerX, 3, MidpointRounding.AwayFromZero),
                                                   Math.Round(centerY, 3, MidpointRounding.AwayFromZero),
                                                   Math.Round(width, 3, MidpointRounding.AwayFromZero),
                                                   Math.Round(height, 3, MidpointRounding.AwayFromZero),
                                                   textCount)

        Return New DimensionDuplicateEntry With {
            .DuplicateKey = duplicateKey
        }
    End Function

    Private Shared Function MatchView(viewInfos As IList(Of DrawingViewGeometryInfo),
                                      centerX As Double,
                                      centerY As Double) As DrawingViewGeometryInfo
        If viewInfos Is Nothing Then Return Nothing

        For Each viewInfo In viewInfos
            If viewInfo Is Nothing Then Continue For
            If centerX >= viewInfo.MinX - ViewMatchMarginM AndAlso
               centerX <= viewInfo.MaxX + ViewMatchMarginM AndAlso
               centerY >= viewInfo.MinY - ViewMatchMarginM AndAlso
               centerY <= viewInfo.MaxY + ViewMatchMarginM Then
                Return viewInfo
            End If
        Next

        Return Nothing
    End Function

    Private Shared Function ReadDimensionValue(dimObj As Object) As Double
        If dimObj Is Nothing Then Return Double.NaN

        Try
            Return Convert.ToDouble(CallByName(dimObj, "Value", CallType.Get), CultureInfo.InvariantCulture)
        Catch
        End Try

        Try
            Return Convert.ToDouble(CallByName(dimObj, "DisplayValue", CallType.Get), CultureInfo.InvariantCulture)
        Catch
        End Try

        Return Double.NaN
    End Function

    Private Shared Function SafeCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private NotInheritable Class DimensionDuplicateEntry
        Public Property DuplicateKey As String
    End Class
End Class
