Imports System.Globalization
Imports System.IO
Imports System.Linq

Public Class FlatPatternViewService
    Private Const SheetMetalFlatViewType As Integer = 2
    Private Const FlatOrientationTop As Integer = 1
    Private Const ReferenceSheetWidth As Double = 0.42
    Private Const ReferenceSheetHeight As Double = 0.297
    Private Const SlotMinX As Double = 0.0156
    Private Const SlotMinY As Double = 0.01
    Private Const SlotMaxX As Double = 0.2198
    Private Const SlotMaxY As Double = 0.0869
    Private Const SlotPaddingFactor As Double = 0.9
    Private Const ClearanceMargin As Double = 0.003

    Private ReadOnly _logger As AppLogger

    Public Sub New(logger As AppLogger)
        _logger = If(logger, New AppLogger())
    End Sub

    Public Function TryInsertFlatViewForPsm(app As Object,
                                            draft As Object,
                                            sheet As Object,
                                            options As ViewPlacementOptions,
                                            result As ViewPlacementResult,
                                            profile As SheetLayoutProfile) As Boolean
        Log(result, "[FLAT][ENTER]")

        Dim continueWithoutFlat As Boolean = (options Is Nothing) OrElse options.ContinueWithoutFlatPattern
        Dim modelType As String = If(IsPsmModel(options), "PSM", "NO_PSM")
        Log(result, "[FLAT][MODELTYPE] " & modelType)

        If options Is Nothing OrElse Not options.CreateFlatPatternView Then
            result.FlatPatternRequested = False
            result.FlatPatternInserted = False
            result.FlatPatternMissing = False
            If options IsNot Nothing AndAlso Not IsPsmModel(options) Then
                result.FlatPatternMessage = "No aplica: modelo no PSM"
            End If
            Log(result, "[FLAT][REQUESTED] False")
            Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
            Return False
        End If

        If Not IsPsmModel(options) Then
            result.FlatPatternRequested = False
            result.FlatPatternInserted = False
            result.FlatPatternMissing = False
            result.FlatPatternMessage = "No aplica: modelo no PSM"
            Log(result, "[FLAT][REQUESTED] False")
            Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
            Return False
        End If

        result.FlatPatternRequested = True
        Log(result, "[FLAT][REQUESTED] True")

        Dim flatPatternCount As Integer = 0
        Dim flatView As Object = Nothing

        Try
            flatPatternCount = GetFlatPatternCount(draft, options.ModelPath)
            Log(result, "[FLAT][CHECK][FLATPATTERNMODELS][COUNT] count=" & flatPatternCount.ToString(CultureInfo.InvariantCulture))

            If flatPatternCount <= 0 Then
                result.FlatPatternMissing = True
                result.FlatPatternInserted = False
                result.FlatPatternMessage = "La pieza PSM no tiene desarrollo/flat pattern creado. Se continúa sin vista flat."
                Warn(result, "[FLAT][MISSING][WARN] " & result.FlatPatternMessage)
                Log(result, "[FLAT][SUMMARY] inserted=False missing=True continue=" & continueWithoutFlat.ToString())
                Return False
            End If

            Dim modelLink As Object = GetOrCreateModelLink(draft, options.ModelPath)
            Log(result, "[FLAT][MLINK][READY]")

            Dim drawingViews As Object = CallByName(sheet, "DrawingViews", CallType.Get)
            If drawingViews Is Nothing Then
                Throw New InvalidOperationException("No se pudo obtener DrawingViews para insertar la vista flat.")
            End If

            Dim slot As FlatSlot = ResolveFlatSlot(profile, result)
            Dim initialScale As Double = 0.1
            Dim centerX As Double = (slot.MinX + slot.MaxX) / 2.0
            Dim centerY As Double = (slot.MinY + slot.MaxY) / 2.0

            Log(result, "[FLAT][INSERT][TRY] method=AddSheetMetalView from=ModelLink orientation=igTopView viewType=2")
            flatView = CallByName(drawingViews, "AddSheetMetalView", CallType.Method, modelLink, FlatOrientationTop, initialScale, centerX, centerY, SheetMetalFlatViewType)
            Log(result, "[FLAT][INSERT][OK]")

            SafeUpdateView(app, flatView)

            Dim range As FlatRange = Nothing
            If Not TryReadRange(flatView, range) Then
                result.FlatPatternInserted = False
                result.FlatPatternMissing = False
                result.FlatPatternMessage = "Existe desarrollo, pero Solid Edge no ha generado geometría válida para la vista flat. Se continúa sin flat."
                Warn(result, "[FLAT][RANGE][INVALID]")
                DeleteInvalidView(flatView, result)
                Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
                Return False
            End If

            RotateFlatToMatchMainLayout(app, flatView, range, result)
            If Not TryReadRange(flatView, range) Then
                result.FlatPatternInserted = False
                result.FlatPatternMissing = False
                result.FlatPatternMessage = "Existe desarrollo, pero Solid Edge no ha generado geometría válida para la vista flat tras ajustar la orientación. Se continúa sin flat."
                Warn(result, "[FLAT][RANGE][INVALID]")
                DeleteInvalidView(flatView, result)
                Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
                Return False
            End If

            result.FlatPatternRangeMinX = range.MinX
            result.FlatPatternRangeMinY = range.MinY
            result.FlatPatternRangeMaxX = range.MaxX
            result.FlatPatternRangeMaxY = range.MaxY
            Log(result, "[FLAT][RANGE][OK]")

            Dim slotWidth As Double = slot.MaxX - slot.MinX
            Dim slotHeight As Double = slot.MaxY - slot.MinY
            Dim scaleRawFlat As Double = Math.Min(slotWidth / Math.Max(range.Width, 0.000001),
                                                  slotHeight / Math.Max(range.Height, 0.000001)) * SlotPaddingFactor
            result.FlatPatternScale = scaleRawFlat
            Log(result, "[FLAT][SCALE][RAW] " & FormatInvariant(scaleRawFlat))

            Dim standardScale As Double = GetNearestStandardScaleBelow(scaleRawFlat)
            result.FlatPatternScale = standardScale
            Log(result, "[FLAT][SCALE][STANDARD] " & FormatInvariant(standardScale))

            Dim finalScale As Double = standardScale
            Dim validationMessage As String = String.Empty
            Dim fitted As Boolean = False

            Do While finalScale > 0
                Log(result, "[FLAT][FIT][TRY] scale=" & FormatInvariant(finalScale))

                If Not ApplyScale(flatView, finalScale) Then
                    result.FlatPatternInserted = False
                    result.FlatPatternMissing = False
                    result.FlatPatternMessage = "Existe desarrollo, pero no se pudo aplicar una escala válida a la vista flat. Se continúa sin flat."
                    Warn(result, "[FLAT][VALIDATE][WARN] no_se_pudo_aplicar_escala")
                    DeleteInvalidView(flatView, result)
                    Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
                    Return False
                End If

                SafeUpdateView(app, flatView)

                If Not TryReadRange(flatView, range) Then
                    result.FlatPatternInserted = False
                    result.FlatPatternMissing = False
                    result.FlatPatternMessage = "Existe desarrollo, pero Solid Edge no ha generado geometría válida para la vista flat. Se continúa sin flat."
                    Warn(result, "[FLAT][RANGE][INVALID]")
                    DeleteInvalidView(flatView, result)
                    Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
                    Return False
                End If

                If Not CenterView(app, flatView, centerX, centerY) Then
                    result.FlatPatternInserted = False
                    result.FlatPatternMissing = False
                    result.FlatPatternMessage = "Existe desarrollo, pero no se pudo centrar la vista flat en la zona prevista. Se continúa sin flat."
                    Warn(result, "[FLAT][CENTER][OK] False")
                    DeleteInvalidView(flatView, result)
                    Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
                    Return False
                End If
                Log(result, "[FLAT][CENTER][OK]")

                SafeUpdateView(app, flatView)

                If Not TryReadRange(flatView, range) Then
                    result.FlatPatternInserted = False
                    result.FlatPatternMissing = False
                    result.FlatPatternMessage = "Existe desarrollo, pero Solid Edge no ha generado geometría válida para la vista flat. Se continúa sin flat."
                    Warn(result, "[FLAT][RANGE][INVALID]")
                    DeleteInvalidView(flatView, result)
                    Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
                    Return False
                End If

                result.FlatPatternRangeMinX = range.MinX
                result.FlatPatternRangeMinY = range.MinY
                result.FlatPatternRangeMaxX = range.MaxX
                result.FlatPatternRangeMaxY = range.MaxY

                validationMessage = String.Empty
                If ValidateFlatPlacement(range, slot, profile, result, validationMessage) Then
                    fitted = True
                    Exit Do
                End If

                Dim nextScale As Double = GetNextStandardScaleBelow(finalScale)
                If nextScale <= 0 OrElse Math.Abs(nextScale - finalScale) < 0.0000001 Then
                    Exit Do
                End If

                Warn(result, "[FLAT][FIT][RETRY_SCALE_DOWN] " & FormatInvariant(nextScale))
                finalScale = nextScale
            Loop

            If Not fitted Then
                result.FlatPatternInserted = False
                result.FlatPatternMissing = False
                result.FlatPatternMessage = validationMessage
                Warn(result, "[FLAT][VALIDATE][WARN] " & validationMessage)
                DeleteInvalidView(flatView, result)
                Log(result, "[FLAT][SUMMARY] inserted=False missing=False continue=" & continueWithoutFlat.ToString())
                Return False
            End If

            result.FlatPatternInserted = True
            result.FlatPatternMissing = False
            result.FlatPatternMessage = "Vista flat insertada correctamente."
            result.PlacedViews.Add(New PlacedViewInfo() With {
                .ViewName = SafeGetString(flatView, "Name"),
                .ViewRole = "Flat",
                .OrientationName = "Top",
                .X = range.CenterX,
                .Y = range.CenterY,
                .Scale = finalScale,
                .RangeMinX = range.MinX,
                .RangeMinY = range.MinY,
                .RangeMaxX = range.MaxX,
                .RangeMaxY = range.MaxY,
                .Width = range.Width,
                .Height = range.Height,
                .IsFlatPattern = True,
                .IsIsometric = False
            })
            Log(result, "[FLAT][VALIDATE][OK]")
            Log(result, "[FLAT][SUMMARY] inserted=True missing=False continue=" & continueWithoutFlat.ToString())
            Return True
        Catch ex As Exception
            result.FlatPatternInserted = False
            result.FlatPatternMissing = (flatPatternCount <= 0)
            result.FlatPatternMessage = "Existe desarrollo, pero la vista flat no pudo insertarse de forma segura. Se continúa sin flat. " & ex.Message
            Warn(result, "[FLAT][VALIDATE][WARN] " & ex.Message)

            If flatView IsNot Nothing Then
                DeleteInvalidView(flatView, result)
            End If

            Log(result, "[FLAT][SUMMARY] inserted=False missing=" & result.FlatPatternMissing.ToString() & " continue=" & continueWithoutFlat.ToString())

            If continueWithoutFlat Then
                Return False
            End If

            Throw
        End Try
    End Function

    Private Function IsPsmModel(options As ViewPlacementOptions) As Boolean
        If options Is Nothing OrElse String.IsNullOrWhiteSpace(options.ModelPath) Then
            Return False
        End If

        Return String.Equals(Path.GetExtension(options.ModelPath), ".psm", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Function GetFlatPatternCount(draft As Object, modelPath As String) As Integer
        Dim modelLink As Object = GetOrCreateModelLink(draft, modelPath)
        Dim modelDocument As Object = Nothing

        Try
            modelDocument = CallByName(modelLink, "ModelDocument", CallType.Get)
        Catch
        End Try

        If modelDocument Is Nothing Then
            Try
                modelDocument = CallByName(modelLink, "Document", CallType.Get)
            Catch
            End Try
        End If

        If modelDocument Is Nothing Then
            Return 0
        End If

        Dim flatPatternModels As Object = CallByName(modelDocument, "FlatPatternModels", CallType.Get)
        If flatPatternModels Is Nothing Then
            Return 0
        End If

        Try
            Return Convert.ToInt32(CallByName(flatPatternModels, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    Private Function GetOrCreateModelLink(draft As Object, modelPath As String) As Object
        Dim links As Object = CallByName(draft, "ModelLinks", CallType.Get)

        Try
            For Each existingLink As Object In links
                Dim existingPath As String = SafeGetString(existingLink, "FileName")
                If String.Equals(existingPath, modelPath, StringComparison.OrdinalIgnoreCase) Then
                    Return existingLink
                End If
            Next
        Catch
        End Try

        Return CallByName(links, "Add", CallType.Method, modelPath)
    End Function

    Private Sub SafeUpdateView(app As Object, view As Object)
        Try
            CallByName(view, "ForceUpdate", CallType.Method)
        Catch
            Try
                CallByName(view, "Update", CallType.Method)
            Catch
            End Try
        End Try

        Try
            CallByName(app, "DoIdle", CallType.Method)
        Catch
        End Try
    End Sub

    Private Function TryReadRange(view As Object, ByRef range As FlatRange) As Boolean
        Dim x1 As Double = 0.0
        Dim y1 As Double = 0.0
        Dim x2 As Double = 0.0
        Dim y2 As Double = 0.0

        Try
            view.Range(x1, y1, x2, y2)
        Catch
            Try
                CallByName(view, "Range", CallType.Method, x1, y1, x2, y2)
            Catch
                range = Nothing
                Return False
            End Try
        End Try

        range = New FlatRange(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2))
        Return range.Width > 0 AndAlso range.Height > 0
    End Function

    Private Function ApplyScale(view As Object, scale As Double) As Boolean
        Try
            CallByName(view, "ScaleFactor", CallType.Let, scale)
            Return True
        Catch
        End Try

        Try
            CallByName(view, "Scale", CallType.Let, scale)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function CenterView(app As Object, view As Object, targetCenterX As Double, targetCenterY As Double) As Boolean
        Dim currentRange As FlatRange = Nothing
        If Not TryReadRange(view, currentRange) Then
            Return False
        End If

        Try
            CallByName(view, "SetOrigin", CallType.Method, targetCenterX, targetCenterY)
            SafeUpdateView(app, view)
            Return True
        Catch
        End Try

        Try
            CallByName(view, "OriginX", CallType.Let, targetCenterX)
            CallByName(view, "OriginY", CallType.Let, targetCenterY)
            SafeUpdateView(app, view)
            Return True
        Catch
        End Try

        Try
            Dim dx As Double = targetCenterX - currentRange.CenterX
            Dim dy As Double = targetCenterY - currentRange.CenterY
            CallByName(view, "Move", CallType.Method, dx, dy)
            SafeUpdateView(app, view)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Function ValidateFlatPlacement(range As FlatRange,
                                           slot As FlatSlot,
                                           profile As SheetLayoutProfile,
                                           result As ViewPlacementResult,
                                           ByRef message As String) As Boolean
        If range Is Nothing Then
            message = "Existe desarrollo, pero Solid Edge no ha generado geometría válida para la vista flat. Se continúa sin flat."
            Return False
        End If

        If range.MinX < slot.MinX OrElse range.MaxX > slot.MaxX OrElse range.MinY < slot.MinY OrElse range.MaxY > slot.MaxY Then
            message = "La vista flat no cabe en el slot reservado sin mover el layout. Se continúa sin flat."
            Return False
        End If

        If profile IsNot Nothing Then
            If range.MinX < profile.SafeMinX OrElse range.MaxX > profile.SafeMaxX OrElse range.MinY < profile.SafeMinY OrElse range.MaxY > profile.SafeMaxY Then
                message = "La vista flat invade el borde seguro de la hoja. Se continúa sin flat."
                Return False
            End If
        End If

        For Each zone In result.ReservedZones
            If String.Equals(zone.ZoneName, "BORDER", StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If

            If Intersects(range, zone) Then
                message = "La vista flat invade una zona reservada (" & zone.ZoneName & "). Se continúa sin flat."
                Return False
            End If
        Next

        For Each placed In result.PlacedViews.Where(Function(v) v IsNot Nothing AndAlso Not String.Equals(v.ViewRole, "Flat", StringComparison.OrdinalIgnoreCase))
            If Intersects(range, placed) Then
                message = "La vista flat no cabe debajo del layout normal sin solaparse. Se continúa sin flat."
                Return False
            End If
        Next

        message = String.Empty
        Return True
    End Function

    Private Function Intersects(range As FlatRange, zone As ReservedZone) As Boolean
        Return range.MinX < zone.MaxX - ClearanceMargin AndAlso
               range.MaxX > zone.MinX + ClearanceMargin AndAlso
               range.MinY < zone.MaxY - ClearanceMargin AndAlso
               range.MaxY > zone.MinY + ClearanceMargin
    End Function

    Private Function Intersects(range As FlatRange, placed As PlacedViewInfo) As Boolean
        Return range.MinX < placed.RangeMaxX - ClearanceMargin AndAlso
               range.MaxX > placed.RangeMinX + ClearanceMargin AndAlso
               range.MinY < placed.RangeMaxY - ClearanceMargin AndAlso
               range.MaxY > placed.RangeMinY + ClearanceMargin
    End Function

    Private Function ResolveFlatSlot(profile As SheetLayoutProfile, result As ViewPlacementResult) As FlatSlot
        Dim sheetWidth As Double = If(profile Is Nothing, ReferenceSheetWidth, profile.SheetWidth)
        Dim sheetHeight As Double = If(profile Is Nothing, ReferenceSheetHeight, profile.SheetHeight)
        Dim safeMinX As Double = If(profile Is Nothing, 0.01, profile.SafeMinX)
        Dim safeMinY As Double = If(profile Is Nothing, 0.01, profile.SafeMinY)
        Dim safeMaxX As Double = If(profile Is Nothing, sheetWidth - 0.01, profile.SafeMaxX)

        Dim mainViews = result.PlacedViews.
            Where(Function(v) v IsNot Nothing AndAlso
                              (String.Equals(v.ViewRole, "Base", StringComparison.OrdinalIgnoreCase) OrElse
                               String.Equals(v.ViewRole, "Right", StringComparison.OrdinalIgnoreCase) OrElse
                               String.Equals(v.ViewRole, "Below", StringComparison.OrdinalIgnoreCase))).
            ToList()

        If mainViews.Count > 0 Then
            Dim groupMinX As Double = mainViews.Min(Function(v) v.RangeMinX)
            Dim groupMaxX As Double = mainViews.Max(Function(v) v.RangeMaxX)
            Dim groupMinY As Double = mainViews.Min(Function(v) v.RangeMinY)
            Dim groupWidth As Double = Math.Max(0.08, groupMaxX - groupMinX)

            Dim minX As Double = Math.Max(groupMinX, safeMinX + 0.02)
            Dim maxX As Double = Math.Min(groupMinX + Math.Max(0.1, groupWidth * 0.52), groupMaxX - 0.02)
            Dim minY As Double = safeMinY + 0.03
            Dim maxY As Double = Math.Min(groupMinY - 0.012, safeMinY + 0.1)

            If maxX - minX >= 0.06 AndAlso maxY - minY >= 0.035 Then
                Return New FlatSlot(minX, minY, maxX, maxY)
            End If
        End If

        Dim slot As New FlatSlot(SlotMinX / ReferenceSheetWidth * sheetWidth,
                                 SlotMinY / ReferenceSheetHeight * sheetHeight,
                                 SlotMaxX / ReferenceSheetWidth * sheetWidth,
                                 SlotMaxY / ReferenceSheetHeight * sheetHeight)

        If profile Is Nothing Then
            Return slot
        End If

        Return New FlatSlot(Math.Max(slot.MinX, profile.SafeMinX),
                            Math.Max(slot.MinY, profile.SafeMinY),
                            Math.Min(slot.MaxX, profile.SafeMaxX),
                            Math.Min(slot.MaxY, profile.SafeMaxY))
    End Function

    Private Sub RotateFlatToMatchMainLayout(app As Object, view As Object, range As FlatRange, result As ViewPlacementResult)
        If view Is Nothing OrElse range Is Nothing Then
            Return
        End If

        Dim baseView = result.PlacedViews.FirstOrDefault(Function(v) v IsNot Nothing AndAlso String.Equals(v.ViewRole, "Base", StringComparison.OrdinalIgnoreCase))
        If baseView Is Nothing Then
            Return
        End If

        Dim shouldBeHorizontal As Boolean = baseView.Width > baseView.Height
        If Not shouldBeHorizontal OrElse range.Width >= range.Height Then
            Return
        End If

        Try
            Dim currentRotation As Double = 0.0
            Try
                CallByName(view, "GetRotationAngle", CallType.Method, currentRotation)
            Catch
                Try
                    currentRotation = Convert.ToDouble(CallByName(view, "RotationAngle", CallType.Get), CultureInfo.InvariantCulture)
                Catch
                    currentRotation = 0.0
                End Try
            End Try

            Try
                CallByName(view, "SetRotationAngle", CallType.Method, currentRotation - (Math.PI / 2.0))
            Catch
                CallByName(view, "RotationAngle", CallType.Let, currentRotation - (Math.PI / 2.0))
            End Try

            Log(result, "[FLAT][ROTATE][APPLY] -90")
            SafeUpdateView(app, view)
        Catch ex As Exception
            Warn(result, "[FLAT][ROTATE][WARN] " & ex.Message)
        End Try
    End Sub

    Private Function GetNearestStandardScaleBelow(value As Double) As Double
        Dim allowed As Double() = {1.0, 0.75, 0.5, 0.4, 0.333333, 0.25, 0.2, 0.1, 0.05, 0.025, 0.02, 0.01}

        If value >= 1.0 Then
            Return 1.0
        End If

        For Each scale In allowed
            If scale <= value + 0.0000001 Then
                Return scale
            End If
        Next

        Return 0.01
    End Function

    Private Function GetNextStandardScaleBelow(current As Double) As Double
        Dim allowed As Double() = {1.0, 0.75, 0.5, 0.4, 0.333333, 0.25, 0.2, 0.1, 0.05, 0.025, 0.02, 0.01}

        For index As Integer = 0 To allowed.Length - 1
            If Math.Abs(allowed(index) - current) < 0.0000001 Then
                If index + 1 < allowed.Length Then
                    Return allowed(index + 1)
                End If
                Return 0.0
            End If
        Next

        For Each scale In allowed
            If scale < current - 0.0000001 Then
                Return scale
            End If
        Next

        Return 0.0
    End Function

    Private Sub DeleteInvalidView(view As Object, result As ViewPlacementResult)
        Try
            CallByName(view, "Delete", CallType.Method)
            Log(result, "[FLAT][DELETE_INVALID][OK]")
        Catch ex As Exception
            Warn(result, "[FLAT][DELETE_INVALID][WARN] " & ex.Message)
        End Try
    End Sub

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

    Private Sub Log(result As ViewPlacementResult, message As String)
        If result IsNot Nothing Then
            result.Messages.Add(message)
        End If
        _logger.Log(message)
    End Sub

    Private Sub Warn(result As ViewPlacementResult, message As String)
        If result IsNot Nothing Then
            result.Warnings.Add(message)
        End If
        _logger.Warn(message)
    End Sub

    Private NotInheritable Class FlatSlot
        Public Sub New(minX As Double, minY As Double, maxX As Double, maxY As Double)
            Me.MinX = minX
            Me.MinY = minY
            Me.MaxX = maxX
            Me.MaxY = maxY
        End Sub

        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double
    End Class

    Private NotInheritable Class FlatRange
        Public Sub New(minX As Double, minY As Double, maxX As Double, maxY As Double)
            Me.MinX = minX
            Me.MinY = minY
            Me.MaxX = maxX
            Me.MaxY = maxY
        End Sub

        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double

        Public ReadOnly Property Width As Double
            Get
                Return Math.Abs(MaxX - MinX)
            End Get
        End Property

        Public ReadOnly Property Height As Double
            Get
                Return Math.Abs(MaxY - MinY)
            End Get
        End Property

        Public ReadOnly Property CenterX As Double
            Get
                Return (MinX + MaxX) / 2.0
            End Get
        End Property

        Public ReadOnly Property CenterY As Double
            Get
                Return (MinY + MaxY) / 2.0
            End Get
        End Property
    End Class
End Class
