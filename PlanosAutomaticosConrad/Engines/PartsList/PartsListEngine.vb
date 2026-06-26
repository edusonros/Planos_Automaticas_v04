Imports System.Collections
Imports System.Globalization
Imports System.Linq

Public Class PartsListEngine
    Private Const PreferredSavedSettings As String = "PART_LIST"
    Private Const PreferredTableStyle As String = "PART_LIST"
    Private Const DefaultOriginX As Double = 0.01
    Private Const DefaultOriginOffsetFromBottom As Double = 0.01
    Private Const MeasuredWidth As Double = 0.278
    Private Const MeasuredHeight As Double = 0.0105
    Private Const PartListTopOffset As Double = 0.01
    Private Const PartListBottomOffset As Double = 0.0205

    Private ReadOnly _logger As AppLogger

    Public Sub New()
        Me.New(Nothing)
    End Sub

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function EnsurePartList(draft As Object,
                                   sheet As Object,
                                   baseView As Object,
                                   placedViews As IList(Of PlacedViewInfo),
                                   result As ViewPlacementResult,
                                   profile As SheetLayoutProfile) As Boolean
        LogMessage("[PARTSLIST][ENTER]")

        ApplyZonesToResult(result, BuildDefaultReservedZones(profile), includeLogs:=True)

        If draft Is Nothing OrElse sheet Is Nothing Then
            LogWarning("[PARTSLIST][SUMMARY] success=False reason=draft_or_sheet_missing")
            Return False
        End If

        Dim referenceView As Object = Nothing
        Dim selectedRole As String = String.Empty
        Dim selectedArea As Double = 0.0

        referenceView = SelectReferenceView(sheet, baseView, placedViews, selectedRole, selectedArea)
        If referenceView Is Nothing Then
            LogWarning("[PARTSLIST][SUMMARY] success=False reason=reference_view_missing")
            Return False
        End If

        LogMessage("[PARTSLIST][VIEW][SELECTED] name=" & SafeGetString(referenceView, "Name") &
                   " role=" & selectedRole &
                   " area=" & FormatInvariant(selectedArea))

        Dim partsLists As Object = GetPartsListsCollection(draft)
        If partsLists Is Nothing Then
            LogWarning("[PARTSLIST][SUMMARY] success=False reason=collection_missing")
            Return False
        End If

        Dim existingCount As Integer = GetCollectionCount(partsLists)
        LogMessage("[PARTSLIST][EXISTING][FOUND] count=" & existingCount.ToString(CultureInfo.InvariantCulture))

        Dim partList As Object = Nothing
        Dim created As Boolean = False
        Dim usedMethod As String = String.Empty

        If existingCount > 0 Then
            partList = GetFirstItem(partsLists)
        Else
            LogMessage("[PARTSLIST][CREATE][ENTER]")
            partList = CreatePartList(partsLists, referenceView, usedMethod)
            created = partList IsNot Nothing
        End If

        result.PartsListCreated = created

        If created Then
            LogMessage("[PARTSLIST][ADD][OK]")
        ElseIf existingCount = 0 Then
            LogWarning("[PARTSLIST][ADD][FAIL]")
            LogMessage("[PARTSLIST][SUMMARY] success=False")
            Return False
        End If

        If existingCount = 0 AndAlso created Then
            result.PartsListMethodUsed = usedMethod
        ElseIf existingCount > 0 Then
            result.PartsListMethodUsed = "Existing"
        End If

        ApplyTableStyle(partList, result)
        ApplySavedSettings(partList, result)

        Dim updated As Boolean = UpdatePartList(partList)
        result.PartsListUpdated = updated

        SetPartListOrigin(partList, profile)

        Dim zone As ReservedZone = MeasurePartListZone(partList)
        If zone Is Nothing Then
            zone = BuildFallbackPartListZone(profile, "fallback_measure")
        End If

        result.PartsListZone = zone
        ApplyZonesToResult(result, BuildDefaultReservedZones(profile, zone), includeLogs:=True)

        AuditPartList(partList, result)
        LogMessage("[PARTSLIST][SUMMARY] success=" & (partList IsNot Nothing).ToString())

        Return partList IsNot Nothing
    End Function

    Public Function BuildDefaultReservedZones(profile As SheetLayoutProfile,
                                              Optional partListZone As ReservedZone = Nothing) As List(Of ReservedZone)
        Dim effectiveProfile As SheetLayoutProfile = If(profile, SheetLayoutProfile.CreateA3())
        Dim zones As New List(Of ReservedZone)()

        Dim effectivePartList As ReservedZone = If(partListZone, BuildFallbackPartListZone(effectiveProfile, "fallback_profile"))
        zones.Add(effectivePartList)

        zones.Add(New ReservedZone() With {
            .ZoneName = "TITLEBLOCK",
            .MinX = effectiveProfile.SheetWidth - 0.17,
            .MinY = effectiveProfile.SheetHeight - 0.052,
            .MaxX = effectiveProfile.SheetWidth - 0.005,
            .MaxY = effectiveProfile.SheetHeight - 0.005,
            .Notes = "approx"
        })

        zones.Add(New ReservedZone() With {
            .ZoneName = "REVISION",
            .MinX = effectiveProfile.SheetWidth - 0.21,
            .MinY = effectiveProfile.SheetHeight - 0.037,
            .MaxX = effectiveProfile.SheetWidth - 0.1,
            .MaxY = effectiveProfile.SheetHeight - 0.005,
            .Notes = "approx"
        })

        zones.Add(New ReservedZone() With {
            .ZoneName = "BORDER",
            .MinX = effectiveProfile.SafeMinX,
            .MinY = effectiveProfile.SafeMinY,
            .MaxX = effectiveProfile.SafeMaxX,
            .MaxY = effectiveProfile.SafeMaxY,
            .Notes = "sheetApproxW=" & FormatInvariant(effectiveProfile.SheetWidth) &
                     " sheetApproxH=" & FormatInvariant(effectiveProfile.SheetHeight) &
                     " margin=" & FormatInvariant(effectiveProfile.SafeMargin)
        })

        Return zones
    End Function

    Private Function SelectReferenceView(sheet As Object,
                                         baseView As Object,
                                         placedViews As IList(Of PlacedViewInfo),
                                         ByRef selectedRole As String,
                                         ByRef selectedArea As Double) As Object
        If baseView IsNot Nothing Then
            selectedRole = "Base"
            selectedArea = GetPlacedAreaByRole(placedViews, "Base")
            If selectedArea <= 0 Then
                selectedArea = GetViewArea(baseView)
            End If
            Return baseView
        End If

        Dim drawingViews As Object = Nothing
        Try
            drawingViews = CallByName(sheet, "DrawingViews", CallType.Get)
        Catch
            drawingViews = Nothing
        End Try

        If drawingViews Is Nothing Then Return Nothing

        Dim bestView As Object = Nothing
        Dim bestArea As Double = Double.MinValue

        For Each view As Object In EnumerateCollection(drawingViews)
            Dim roleName As String = InferViewRole(view, placedViews)
            If String.Equals(roleName, "Isometric", StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(roleName, "Flat", StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If

            Dim area As Double = GetViewArea(view)
            If area > bestArea Then
                bestArea = area
                bestView = view
                selectedRole = If(String.IsNullOrWhiteSpace(roleName), "LargestArea", roleName)
            End If
        Next

        selectedArea = If(bestArea > 0, bestArea, 0.0)
        Return bestView
    End Function

    Private Function CreatePartList(partsLists As Object, referenceView As Object, ByRef usedMethod As String) As Object
        LogMessage("[PARTSLIST][ADD][TRY] method=AddEx savedSettings=PART_LIST")

        Dim partList As Object = TryAddPartList(partsLists, referenceView, "AddEx", usedMethod, 0, PreferredSavedSettings, 0, 1)
        If partList IsNot Nothing Then Return partList

        LogWarning("[PARTSLIST][ADD][FAIL] method=AddEx")
        LogMessage("[PARTSLIST][ADD][TRY] method=Add savedSettings=PART_LIST")

        partList = TryAddPartList(partsLists, referenceView, "Add", usedMethod, PreferredSavedSettings, 0, 1)
        If partList IsNot Nothing Then Return partList

        LogWarning("[PARTSLIST][ADD][FAIL] method=Add")
        Return Nothing
    End Function

    Private Function TryAddPartList(partsLists As Object,
                                    referenceView As Object,
                                    methodName As String,
                                    ByRef usedMethod As String,
                                    ParamArray args() As Object) As Object
        Dim variants As New List(Of Object())()
        variants.Add(PrependReferenceView(referenceView, args))

        For Each callArgs In variants
            Try
                Dim candidate As Object = CallByName(partsLists, methodName, CallType.Method, callArgs)
                usedMethod = methodName
                Return candidate
            Catch
            End Try
        Next

        usedMethod = String.Empty
        Return Nothing
    End Function

    Private Function PrependReferenceView(referenceView As Object, args() As Object) As Object()
        Dim merged(args.Length) As Object
        merged(0) = referenceView
        Array.Copy(args, 0, merged, 1, args.Length)
        Return merged
    End Function

    Private Sub ApplyTableStyle(partList As Object, result As ViewPlacementResult)
        LogMessage("[PARTSLIST][TABLESTYLE][TRY] PART_LIST")

        If TrySetProperty(partList, "TableStyle", PreferredTableStyle) OrElse
           TrySetProperty(partList, "Style", PreferredTableStyle) Then
            result.PartsListTableStyle = PreferredTableStyle
            LogMessage("[PARTSLIST][TABLESTYLE][OK] PART_LIST")
        Else
            result.PartsListTableStyle = SafeGetString(partList, "TableStyle")
            LogWarning("[PARTSLIST][TABLESTYLE][WARN] PART_LIST")
        End If
    End Sub

    Private Sub ApplySavedSettings(partList As Object, result As ViewPlacementResult)
        LogMessage("[PARTSLIST][SAVEDSETTINGS][TRY] PART_LIST")

        If TrySetProperty(partList, "SavedSettings", PreferredSavedSettings) OrElse
           TryInvokeMethod(partList, "LoadSavedSettings", PreferredSavedSettings) OrElse
           TryInvokeMethod(partList, "ApplySavedSettings", PreferredSavedSettings) Then
            result.PartsListSavedSettings = PreferredSavedSettings
            LogMessage("[PARTSLIST][SAVEDSETTINGS][OK] PART_LIST")
        Else
            result.PartsListSavedSettings = SafeGetString(partList, "SavedSettings")
            LogWarning("[PARTSLIST][SAVEDSETTINGS][WARN] PART_LIST")
        End If
    End Sub

    Private Function UpdatePartList(partList As Object) As Boolean
        LogMessage("[PARTSLIST][UPDATE][TRY]")

        If TryInvokeMethod(partList, "Update") OrElse
           TryInvokeMethod(partList, "ForceUpdate") Then
            LogMessage("[PARTSLIST][UPDATE][OK]")
            Return True
        End If

        LogWarning("[PARTSLIST][UPDATE][WARN]")
        Return False
    End Function

    Private Sub SetPartListOrigin(partList As Object, profile As SheetLayoutProfile)
        If partList Is Nothing Then Exit Sub

        Dim effectiveProfile As SheetLayoutProfile = If(profile, SheetLayoutProfile.CreateA3())
        Dim targetX As Double = DefaultOriginX
        Dim targetY As Double = effectiveProfile.SheetHeight - DefaultOriginOffsetFromBottom

        LogMessage("[PARTSLIST][ORIGIN][SET] x=" & FormatInvariant(targetX) & " y=" & FormatInvariant(targetY))

        If Not (TryInvokeMethod(partList, "SetOrigin", targetX, targetY) OrElse
                TrySetProperty(partList, "OriginX", targetX, "OriginY", targetY) OrElse
                TrySetProperty(partList, "XOrigin", targetX, "YOrigin", targetY)) Then
            LogWarning("[PARTSLIST][ORIGIN][WARN] no_se_pudo_posicionar")
        End If

        Dim actualX As Double = 0.0
        Dim actualY As Double = 0.0
        If TryGetOrigin(partList, actualX, actualY) Then
            LogMessage("[PARTSLIST][ORIGIN][AFTER] x=" & FormatInvariant(actualX) & " y=" & FormatInvariant(actualY))
        Else
            LogWarning("[PARTSLIST][ORIGIN][AFTER] x=? y=?")
        End If
    End Sub

    Private Function MeasurePartListZone(partList As Object) As ReservedZone
        If partList Is Nothing Then Return Nothing

        Dim minX As Double = 0.0
        Dim minY As Double = 0.0
        Dim maxX As Double = 0.0
        Dim maxY As Double = 0.0

        If TryGetRange(partList, minX, minY, maxX, maxY) Then
            Return New ReservedZone() With {
                .ZoneName = "PARTSLIST",
                .MinX = Math.Min(minX, maxX),
                .MinY = Math.Min(minY, maxY),
                .MaxX = Math.Max(minX, maxX),
                .MaxY = Math.Max(minY, maxY),
                .Notes = "measured"
            }
        End If

        Dim originX As Double = 0.0
        Dim originY As Double = 0.0
        If TryGetOrigin(partList, originX, originY) Then
            Dim width As Double = MeasureTotalColumnWidth(partList)
            Dim height As Double = MeasureTotalHeight(partList)

            If originX > 0 AndAlso originY > 0 AndAlso width > 0 AndAlso height > 0 Then
                Return New ReservedZone() With {
                    .ZoneName = "PARTSLIST",
                    .MinX = originX,
                    .MinY = originY - height,
                    .MaxX = originX + width,
                    .MaxY = originY,
                    .Notes = "origin_width_height"
                }
            End If
        End If

        Return Nothing
    End Function

    Private Function MeasureTotalColumnWidth(partList As Object) As Double
        Try
            Dim columns As Object = CallByName(partList, "Columns", CallType.Get)
            Dim count As Integer = GetCollectionCount(columns)
            Dim totalWidth As Double = 0.0

            For index As Integer = 1 To count
                Dim column As Object = CallByName(columns, "Item", CallType.Method, index)
                totalWidth += ReadNumeric(column, "Width")
            Next

            Return totalWidth
        Catch
            Return 0.0
        End Try
    End Function

    Private Function MeasureTotalHeight(partList As Object) As Double
        Dim headerRows As Integer = Math.Max(0, CInt(ReadNumeric(partList, "NumberOfHeaderRows")))
        Dim dataRows As Integer = GetCollectionCountFromProperty(partList, "Rows")
        Dim headerHeight As Double = ReadNumeric(partList, "HeaderFixedRowHeight")
        Dim dataHeight As Double = ReadNumeric(partList, "DataFixedRowHeight")

        If headerHeight <= 0 AndAlso dataHeight <= 0 Then
            Return 0.0
        End If

        Return (headerRows * headerHeight) + (dataRows * dataHeight)
    End Function

    Private Sub AuditPartList(partList As Object, result As ViewPlacementResult)
        Dim rows As Integer = GetCollectionCountFromProperty(partList, "Rows")
        Dim cols As Integer = GetCollectionCountFromProperty(partList, "Columns")
        Dim isUpToDate As String = SafeGetString(partList, "IsUpToDate")
        If String.IsNullOrWhiteSpace(isUpToDate) Then
            isUpToDate = "?"
        End If

        If String.IsNullOrWhiteSpace(result.PartsListTableStyle) Then
            result.PartsListTableStyle = SafeGetString(partList, "TableStyle")
        End If

        result.PartsListRows = rows
        result.PartsListColumns = cols

        LogMessage("[PARTSLIST][AUDIT] rows=" & rows.ToString(CultureInfo.InvariantCulture) &
                   " cols=" & cols.ToString(CultureInfo.InvariantCulture) &
                   " isUpToDate=" & isUpToDate &
                   " tableStyle=" & If(String.IsNullOrWhiteSpace(result.PartsListTableStyle), "?", result.PartsListTableStyle))
    End Sub

    Private Function BuildFallbackPartListZone(profile As SheetLayoutProfile, notes As String) As ReservedZone
        Dim effectiveProfile As SheetLayoutProfile = If(profile, SheetLayoutProfile.CreateA3())
        Dim minX As Double = DefaultOriginX
        Dim minY As Double = effectiveProfile.SheetHeight - PartListBottomOffset
        Dim maxX As Double = Math.Min(effectiveProfile.SheetWidth - DefaultOriginX, DefaultOriginX + MeasuredWidth)
        Dim maxY As Double = effectiveProfile.SheetHeight - PartListTopOffset

        Return New ReservedZone() With {
            .ZoneName = "PARTSLIST",
            .MinX = minX,
            .MinY = minY,
            .MaxX = maxX,
            .MaxY = maxY,
            .Notes = notes & "_measured_278x10.5mm"
        }
    End Function

    Private Sub ApplyZonesToResult(result As ViewPlacementResult, zones As IEnumerable(Of ReservedZone), includeLogs As Boolean)
        If result.ReservedZones Is Nothing Then
            result.ReservedZones = New List(Of ReservedZone)()
        End If

        For Each zone In zones
            Dim existing As ReservedZone = result.ReservedZones.FirstOrDefault(Function(z) String.Equals(z.ZoneName, zone.ZoneName, StringComparison.OrdinalIgnoreCase))
            If existing IsNot Nothing Then
                result.ReservedZones.Remove(existing)
            End If

            result.ReservedZones.Add(zone)

            If includeLogs Then
                If String.Equals(zone.ZoneName, "BORDER", StringComparison.OrdinalIgnoreCase) Then
                    LogMessage("[ZONE][BORDER] sheetApproxW=" & FormatInvariant(zone.MaxX - zone.MinX + 2 * 0.005) &
                               " sheetApproxH=" & FormatInvariant(zone.MaxY - zone.MinY + 2 * 0.005) &
                               " margin=0.005")
                Else
                    LogMessage("[ZONE][" & zone.ZoneName & "] " & zone.ToLogString())
                End If
            End If
        Next
    End Sub

    Private Function GetPartsListsCollection(draft As Object) As Object
        For Each propertyName As String In New String() {"PartsLists", "PartsListTables"}
            Try
                Dim candidate As Object = CallByName(draft, propertyName, CallType.Get)
                If candidate IsNot Nothing Then Return candidate
            Catch
            End Try
        Next

        Return Nothing
    End Function

    Private Function GetFirstItem(collection As Object) As Object
        If collection Is Nothing Then Return Nothing

        Try
            Return CallByName(collection, "Item", CallType.Method, 1)
        Catch
        End Try

        For Each item As Object In EnumerateCollection(collection)
            Return item
        Next

        Return Nothing
    End Function

    Private Function GetPlacedAreaByRole(placedViews As IList(Of PlacedViewInfo), role As String) As Double
        If placedViews Is Nothing Then Return 0.0

        For Each placedView In placedViews
            If String.Equals(placedView.ViewRole, role, StringComparison.OrdinalIgnoreCase) Then
                Return Math.Abs(placedView.Width * placedView.Height)
            End If
        Next

        Return 0.0
    End Function

    Private Function InferViewRole(view As Object, placedViews As IList(Of PlacedViewInfo)) As String
        Dim viewName As String = SafeGetString(view, "Name")
        If placedViews IsNot Nothing Then
            For Each placedView In placedViews
                If String.Equals(placedView.ViewName, viewName, StringComparison.OrdinalIgnoreCase) Then
                    Return placedView.ViewRole
                End If
            Next
        End If

        Return String.Empty
    End Function

    Private Function GetViewArea(view As Object) As Double
        Dim minX As Double = 0.0
        Dim minY As Double = 0.0
        Dim maxX As Double = 0.0
        Dim maxY As Double = 0.0

        If TryGetRange(view, minX, minY, maxX, maxY) Then
            Return Math.Abs(maxX - minX) * Math.Abs(maxY - minY)
        End If

        Return 0.0
    End Function

    Private Function TryGetRange(target As Object, ByRef minX As Double, ByRef minY As Double, ByRef maxX As Double, ByRef maxY As Double) As Boolean
        Try
            CallByName(target, "Range", CallType.Method, minX, minY, maxX, maxY)
            Return True
        Catch
        End Try

        Try
            target.Range(minX, minY, maxX, maxY)
            Return True
        Catch
        End Try

        Return False
    End Function

    Private Function TryGetOrigin(target As Object, ByRef x As Double, ByRef y As Double) As Boolean
        Try
            target.GetOrigin(x, y)
            Return True
        Catch
        End Try

        Try
            CallByName(target, "GetOrigin", CallType.Method, x, y)
            Return True
        Catch
        End Try

        Try
            x = Convert.ToDouble(CallByName(target, "OriginX", CallType.Get), CultureInfo.InvariantCulture)
            y = Convert.ToDouble(CallByName(target, "OriginY", CallType.Get), CultureInfo.InvariantCulture)
            Return True
        Catch
        End Try

        Try
            x = Convert.ToDouble(CallByName(target, "XOrigin", CallType.Get), CultureInfo.InvariantCulture)
            y = Convert.ToDouble(CallByName(target, "YOrigin", CallType.Get), CultureInfo.InvariantCulture)
            Return True
        Catch
        End Try

        Return False
    End Function

    Private Function TryInvokeMethod(target As Object, methodName As String, ParamArray args() As Object) As Boolean
        Try
            CallByName(target, methodName, CallType.Method, args)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function TrySetProperty(target As Object, propertyName As String, value As Object) As Boolean
        Try
            CallByName(target, propertyName, CallType.Let, value)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function TrySetProperty(target As Object, propertyName1 As String, value1 As Object, propertyName2 As String, value2 As Object) As Boolean
        Dim firstOk As Boolean = TrySetProperty(target, propertyName1, value1)
        Dim secondOk As Boolean = TrySetProperty(target, propertyName2, value2)
        Return firstOk AndAlso secondOk
    End Function

    Private Function GetCollectionCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0

        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
        End Try

        Dim count As Integer = 0
        For Each item As Object In EnumerateCollection(collection)
            count += 1
        Next
        Return count
    End Function

    Private Function GetCollectionCountFromProperty(target As Object, propertyName As String) As Integer
        Try
            Dim collection As Object = CallByName(target, propertyName, CallType.Get)
            Return GetCollectionCount(collection)
        Catch
            Return 0
        End Try
    End Function

    Private Function EnumerateCollection(collection As Object) As IEnumerable
        If collection Is Nothing Then
            Return Enumerable.Empty(Of Object)()
        End If

        Dim sourceEnumerable As IEnumerable = TryCast(collection, IEnumerable)
        If sourceEnumerable IsNot Nothing Then
            Return sourceEnumerable
        End If

        Return Enumerable.Empty(Of Object)()
    End Function

    Private Function ReadNumeric(target As Object, propertyName As String) As Double
        Try
            Return Convert.ToDouble(CallByName(target, propertyName, CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0.0
        End Try
    End Function

    Private Function SafeGetString(target As Object, propertyName As String) As String
        Try
            Return Convert.ToString(CallByName(target, propertyName, CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Function FormatInvariant(value As Double) As String
        Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Sub LogMessage(message As String)
        _logger.Log(message)
    End Sub

    Private Sub LogWarning(message As String)
        _logger.Warn(message)
    End Sub
End Class
