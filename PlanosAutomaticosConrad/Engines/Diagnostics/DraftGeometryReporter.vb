Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFramework

''' <summary>
''' Genera el log de geometría existente del DFT (DVLines2d, DVArcs2d, DVCircles2d, etc.).
''' Pensado para invocarse JUSTO DESPUÉS de crear el DFT y antes de cerrarlo (no abre nada por sí mismo).
'''
''' Si la lectura de una propiedad COM falla, registra <c>[GEOM][WARN] method=... object=... index=...</c>
''' en el logger y continúa con el resto. NUNCA detiene el proceso.
''' </summary>
Public NotInheritable Class DraftGeometryReporter
    Private Sub New()
    End Sub

    Public Shared Sub ExportDraftGeometryLog(dft As DraftDocument, outFilePath As String, logger As AppLogger)
        If dft Is Nothing Then
            logger?.Log("[GEOM][ERR] DraftDocument Nothing.")
            Return
        End If
        If String.IsNullOrWhiteSpace(outFilePath) Then
            logger?.Log("[GEOM][ERR] outFilePath vacío.")
            Return
        End If

        Dim sb As New StringBuilder()
        sb.AppendLine("=== DFT GEOMETRY LOG ===")
        sb.AppendLine("File=" & SafeRead(Function() dft.FullName, "FullName", "DraftDocument", logger))
        sb.AppendLine("GeneratedUtc=" & DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture))
        sb.AppendLine("ExtractorVersion=2 (GetStartPoint/GetEndPoint/GetCenterPoint + ViewToSheet)")

        Dim sheets As Sheets = Nothing
        Try
            sheets = dft.Sheets
        Catch ex As Exception
            LogGeomWarn(logger, "DraftDocument.Sheets", ex)
        End Try
        Dim sheetCount As Integer = SafeCount(sheets)
        sb.AppendLine("SheetCount=" & sheetCount.ToString(CultureInfo.InvariantCulture))

        For si As Integer = 1 To sheetCount
            Dim sh As Sheet = Nothing
            Try
                sh = CType(sheets.Item(si), Sheet)
            Catch ex As Exception
                LogGeomWarn(logger, "Sheets.Item", ex)
                Continue For
            End Try
            If sh Is Nothing Then Continue For

            Dim shName As String = SafeRead(Function() sh.Name, "Name", "Sheet", logger)
            sb.AppendLine("")
            sb.AppendLine($"[SHEET] idx={si} name={shName}")

            Dim views As DrawingViews = Nothing
            Try
                views = sh.DrawingViews
            Catch ex As Exception
                LogGeomWarn(logger, "Sheet.DrawingViews", ex)
            End Try
            Dim viewCount As Integer = SafeCount(views)
            sb.AppendLine($"  [SHEET][VIEWS] count={viewCount}")

            For vi As Integer = 1 To viewCount
                Dim dv As DrawingView = Nothing
                Try
                    dv = CType(views.Item(vi), DrawingView)
                Catch ex As Exception
                    LogGeomWarn(logger, "DrawingViews.Item", ex)
                    Continue For
                End Try
                If dv Is Nothing Then Continue For

                Dim dvName As String = SafeRead(Function() dv.Name, "Name", "DrawingView", logger)
                Dim dvScale As String = SafeRead(Function() dv.ScaleFactor.ToString("0.######", CultureInfo.InvariantCulture), "ScaleFactor", "DrawingView", logger)
                Dim dvRange As String = TryReadRange(dv, logger)
                sb.AppendLine("")
                sb.AppendLine($"  [VIEW] idx={vi} name={dvName} scaleFactor={dvScale} range={dvRange}")

                DumpDVLines2d(sb, dv, vi, logger)
                DumpDVArcs2d(sb, dv, vi, logger)
                DumpDVCircles2d(sb, dv, vi, logger)
            Next
        Next

        Try
            Dim dir As String = Path.GetDirectoryName(outFilePath)
            If Not String.IsNullOrWhiteSpace(dir) AndAlso Not Directory.Exists(dir) Then Directory.CreateDirectory(dir)
            File.WriteAllText(outFilePath, sb.ToString(), Encoding.UTF8)
            logger?.Log("[GEOM][OK] " & outFilePath)
        Catch ex As Exception
            logger?.Error("[GEOM][FAIL] WriteAllText: " & ex.Message)
        End Try
    End Sub

    Private Shared Sub DumpDVLines2d(sb As StringBuilder, dv As DrawingView, viewIndex As Integer, logger As AppLogger)
        Dim col As Object = Nothing
        Try
            col = CallByName(dv, "DVLines2d", CallType.Get)
        Catch ex As Exception
            LogGeomWarn(logger, "DrawingView.DVLines2d", ex)
        End Try
        Dim n As Integer = SafeCount(col)
        sb.AppendLine($"    [DVLines2d] count={n}")
        For i As Integer = 1 To n
            Dim ln As Object = Nothing
            Try
                ln = CallByName(col, "Item", CallType.Method, i)
            Catch ex As Exception
                LogGeomWarn(logger, "DVLines2d.Item", ex)
                Continue For
            End Try
            If ln Is Nothing Then Continue For

            Dim sx As Double = 0R, sy As Double = 0R, ex2 As Double = 0R, ey As Double = 0R
            Dim hasEndpoints = TryGetDvLineEndpoints(ln, sx, sy, ex2, ey, logger, i)
            Dim ssx As Double = 0R, ssy As Double = 0R, sex As Double = 0R, sey As Double = 0R
            Dim hasSheetStart = hasEndpoints AndAlso TryViewToSheetPoint(dv, sx, sy, ssx, ssy, logger, "DVLine2d", i, "start")
            Dim hasSheetEnd = hasEndpoints AndAlso TryViewToSheetPoint(dv, ex2, ey, sex, sey, logger, "DVLine2d", i, "end")

            Dim rangeText = TryGetObjectRangeText(ln, logger, "DVLine2d", i)
            Dim lenStr As String = SafeRead(Function() CallByName(ln, "Length", CallType.Get).ToString(), "Length", "DVLine2d", logger, i)
            Dim kpSummary = TryReadKeyPointsSummary(ln, dv, logger, "DVLine2d", i)
            Dim refIsNothing As Boolean = CheckReferenceIsNothing(ln, "DVLine2d", i, logger)
            Dim modelMemberIsNothing As Boolean = CheckModelMemberIsNothing(ln, "DVLine2d", i, logger)
            Dim edgeType As String = SafeRead(Function() CallByName(ln, "EdgeType", CallType.Get).ToString(), "EdgeType", "DVLine2d", logger, i)

            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "      [LINE] idx={0} rawStart={1} rawEnd={2} sheetStart={3} sheetEnd={4} length={5} range={6} keyPoints={7} refKey={8} refIsNothing={9} modelMemberIsNothing={10} edgeType={11}",
                i,
                FormatPointOrUnknown(hasEndpoints, sx, sy),
                FormatPointOrUnknown(hasEndpoints, ex2, ey),
                FormatPointOrUnknown(hasSheetStart, ssx, ssy),
                FormatPointOrUnknown(hasSheetEnd, sex, sey),
                lenStr,
                rangeText,
                kpSummary,
                "PENDIENTE_SDK",
                refIsNothing,
                modelMemberIsNothing,
                edgeType))
        Next
    End Sub

    Private Shared Sub DumpDVArcs2d(sb As StringBuilder, dv As DrawingView, viewIndex As Integer, logger As AppLogger)
        Dim col As Object = Nothing
        Try
            col = CallByName(dv, "DVArcs2d", CallType.Get)
        Catch ex As Exception
            LogGeomWarn(logger, "DrawingView.DVArcs2d", ex)
        End Try
        Dim n As Integer = SafeCount(col)
        sb.AppendLine($"    [DVArcs2d] count={n}")
        For i As Integer = 1 To n
            Dim arc As Object = Nothing
            Try
                arc = CallByName(col, "Item", CallType.Method, i)
            Catch ex As Exception
                LogGeomWarn(logger, "DVArcs2d.Item", ex)
                Continue For
            End Try
            If arc Is Nothing Then Continue For

            Dim cx As Double = 0R, cy As Double = 0R
            Dim hasCenter = TryGetDvArcCenter(arc, cx, cy, logger, i)
            Dim scx As Double = 0R, scy As Double = 0R
            Dim hasSheetCenter = hasCenter AndAlso TryViewToSheetPoint(dv, cx, cy, scx, scy, logger, "DVArc2d", i, "center")

            Dim sx As Double = 0R, sy As Double = 0R, ex2 As Double = 0R, ey As Double = 0R
            Dim hasStart = TryGetDvArcEndpoint(arc, True, sx, sy, logger, i)
            Dim hasEnd = TryGetDvArcEndpoint(arc, False, ex2, ey, logger, i)

            Dim radius As String = SafeRead(Function() CallByName(arc, "Radius", CallType.Get).ToString(), "Radius", "DVArc2d", logger, i)
            Dim sweep As String = SafeRead(Function() CallByName(arc, "SweepAngle", CallType.Get).ToString(), "SweepAngle", "DVArc2d", logger, i)
            Dim startAngle As String = SafeRead(Function() CallByName(arc, "StartAngle", CallType.Get).ToString(), "StartAngle", "DVArc2d", logger, i)
            Dim rangeText = TryGetObjectRangeText(arc, logger, "DVArc2d", i)
            Dim kpSummary = TryReadKeyPointsSummary(arc, dv, logger, "DVArc2d", i)
            Dim refIsNothing As Boolean = CheckReferenceIsNothing(arc, "DVArc2d", i, logger)

            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "      [ARC] idx={0} rawCenter={1} sheetCenter={2} rawStart={3} rawEnd={4} radius={5} startAngle={6} sweepAngle={7} range={8} keyPoints={9} refIsNothing={10}",
                i,
                FormatPointOrUnknown(hasCenter, cx, cy),
                FormatPointOrUnknown(hasSheetCenter, scx, scy),
                FormatPointOrUnknown(hasStart, sx, sy),
                FormatPointOrUnknown(hasEnd, ex2, ey),
                radius,
                startAngle,
                sweep,
                rangeText,
                kpSummary,
                refIsNothing))
        Next
    End Sub

    Private Shared Sub DumpDVCircles2d(sb As StringBuilder, dv As DrawingView, viewIndex As Integer, logger As AppLogger)
        Dim col As Object = Nothing
        Try
            col = CallByName(dv, "DVCircles2d", CallType.Get)
        Catch ex As Exception
            LogGeomWarn(logger, "DrawingView.DVCircles2d", ex)
        End Try
        Dim n As Integer = SafeCount(col)
        sb.AppendLine($"    [DVCircles2d] count={n}")
        For i As Integer = 1 To n
            Dim c As Object = Nothing
            Try
                c = CallByName(col, "Item", CallType.Method, i)
            Catch ex As Exception
                LogGeomWarn(logger, "DVCircles2d.Item", ex)
                Continue For
            End Try
            If c Is Nothing Then Continue For

            Dim cx As Double = 0R, cy As Double = 0R
            Dim hasCenter = TryGetDvCircleCenter(c, cx, cy, logger, i)
            Dim scx As Double = 0R, scy As Double = 0R
            Dim hasSheetCenter = hasCenter AndAlso TryViewToSheetPoint(dv, cx, cy, scx, scy, logger, "DVCircle2d", i, "center")

            Dim radiusValue As Double = 0R
            Dim hasRadius = TryGetRadius(c, radiusValue, logger, "DVCircle2d", i)
            Dim diameterText = If(hasRadius, (radiusValue * 2.0R).ToString("0.######", CultureInfo.InvariantCulture), "?")
            Dim radiusText = If(hasRadius, radiusValue.ToString("0.######", CultureInfo.InvariantCulture), "?")
            Dim rangeText = TryGetObjectRangeText(c, logger, "DVCircle2d", i)
            Dim kpSummary = TryReadKeyPointsSummary(c, dv, logger, "DVCircle2d", i)
            Dim refIsNothing As Boolean = CheckReferenceIsNothing(c, "DVCircle2d", i, logger)

            sb.AppendLine(String.Format(CultureInfo.InvariantCulture,
                "      [CIRCLE] idx={0} rawCenter={1} sheetCenter={2} radius={3} diameter={4} range={5} keyPoints={6} refKey={7} refIsNothing={8}",
                i,
                FormatPointOrUnknown(hasCenter, cx, cy),
                FormatPointOrUnknown(hasSheetCenter, scx, scy),
                radiusText,
                diameterText,
                rangeText,
                kpSummary,
                "PENDIENTE_SDK",
                refIsNothing))
        Next
    End Sub

    ' --- lectura SDK tipada (mismo patrón que DVGeom2Extractor) -----------

    Private Shared Function TryGetDvLineEndpoints(lineObj As Object,
                                                  ByRef x1 As Double,
                                                  ByRef y1 As Double,
                                                  ByRef x2 As Double,
                                                  ByRef y2 As Double,
                                                  logger As AppLogger,
                                                  index As Integer) As Boolean
        x1 = 0R : y1 = 0R : x2 = 0R : y2 = 0R
        If lineObj Is Nothing Then Return False
        Try
            Dim line As DVLine2d = CType(lineObj, DVLine2d)
            line.GetStartPoint(x1, y1)
            line.GetEndPoint(x2, y2)
            Return True
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=GetStartPoint/GetEndPoint object=DVLine2d index={index} ex={ex.Message}")
            Return False
        End Try
    End Function

    Private Shared Function TryGetDvArcCenter(arcObj As Object,
                                              ByRef cx As Double,
                                              ByRef cy As Double,
                                              logger As AppLogger,
                                              index As Integer) As Boolean
        cx = 0R : cy = 0R
        If arcObj Is Nothing Then Return False
        Try
            Dim arc As DVArc2d = CType(arcObj, DVArc2d)
            arc.GetCenterPoint(cx, cy)
            Return True
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=GetCenterPoint object=DVArc2d index={index} ex={ex.Message}")
            Return False
        End Try
    End Function

    Private Shared Function TryGetDvArcEndpoint(arcObj As Object,
                                              isStart As Boolean,
                                              ByRef x As Double,
                                              ByRef y As Double,
                                              logger As AppLogger,
                                              index As Integer) As Boolean
        x = 0R : y = 0R
        If arcObj Is Nothing Then Return False
        Try
            Dim arc As DVArc2d = CType(arcObj, DVArc2d)
            If isStart Then
                arc.GetStartPoint(x, y)
            Else
                arc.GetEndPoint(x, y)
            End If
            Return True
        Catch ex As Exception
            Dim methodName = If(isStart, "GetStartPoint", "GetEndPoint")
            logger?.Log($"[GEOM][WARN] method={methodName} object=DVArc2d index={index} ex={ex.Message}")
            Return False
        End Try
    End Function

    Private Shared Function TryGetDvCircleCenter(circleObj As Object,
                                                 ByRef cx As Double,
                                                 ByRef cy As Double,
                                                 logger As AppLogger,
                                                 index As Integer) As Boolean
        cx = 0R : cy = 0R
        If circleObj Is Nothing Then Return False
        Try
            Dim circle As DVCircle2d = CType(circleObj, DVCircle2d)
            circle.GetCenterPoint(cx, cy)
            Return True
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=GetCenterPoint object=DVCircle2d index={index} ex={ex.Message}")
            Return False
        End Try
    End Function

    Private Shared Function TryGetRadius(obj As Object,
                                         ByRef radius As Double,
                                         logger As AppLogger,
                                         objectKind As String,
                                         index As Integer) As Boolean
        radius = 0R
        If obj Is Nothing Then Return False
        Try
            radius = Convert.ToDouble(CallByName(obj, "Radius", CallType.Get), CultureInfo.InvariantCulture)
            Return True
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=Radius object={objectKind} index={index} ex={ex.Message}")
            Return False
        End Try
    End Function

    Private Shared Function TryGetObjectRangeText(obj As Object,
                                                    logger As AppLogger,
                                                    objectKind As String,
                                                    index As Integer) As String
        If obj Is Nothing Then Return "?"
        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            CallByName(obj, "Range", CallType.Method, x1, y1, x2, y2)
            Return String.Format(CultureInfo.InvariantCulture,
                "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})",
                x1, y1, x2, y2)
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=Range object={objectKind} index={index} ex={ex.Message}")
            Return "?"
        End Try
    End Function

    Private Shared Function TryViewToSheetPoint(dv As DrawingView,
                                                rawX As Double,
                                                rawY As Double,
                                                ByRef sheetX As Double,
                                                ByRef sheetY As Double,
                                                logger As AppLogger,
                                                objectKind As String,
                                                index As Integer,
                                                pointLabel As String) As Boolean
        sheetX = 0R : sheetY = 0R
        If dv Is Nothing Then Return False
        Try
            dv.ViewToSheet(rawX, rawY, sheetX, sheetY)
            Return True
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=ViewToSheet object={objectKind} index={index} point={pointLabel} ex={ex.Message}")
            Return False
        End Try
    End Function

    Private Shared Function TryReadKeyPointsSummary(obj As Object,
                                                    dv As DrawingView,
                                                    logger As AppLogger,
                                                    objectKind As String,
                                                    index As Integer) As String
        If obj Is Nothing Then Return "?"
        Dim kpCount As Integer = 0
        Try
            kpCount = Convert.ToInt32(CallByName(obj, "KeyPointCount", CallType.Get), CultureInfo.InvariantCulture)
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=KeyPointCount object={objectKind} index={index} ex={ex.Message}")
            Return "?"
        End Try

        If kpCount <= 0 Then Return "0"

        Dim parts As New List(Of String)()
        parts.Add(kpCount.ToString(CultureInfo.InvariantCulture))
        Dim limit = Math.Min(kpCount, 6)
        For ki As Integer = 0 To limit - 1
            Try
                Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
                Dim kpType As Object = Nothing
                Dim handleType As Object = Nothing
                CallByName(obj, "GetKeyPoint", CallType.Method, ki, x, y, z, kpType, handleType)
                Dim sx As Double = 0R, sy As Double = 0R
                Dim sheetText = "?"
                If dv IsNot Nothing AndAlso TryViewToSheetPoint(dv, x, y, sx, sy, Nothing, objectKind, index, "kp" & ki.ToString(CultureInfo.InvariantCulture)) Then
                    sheetText = FormatPoint(True, sx, sy)
                End If
                parts.Add(String.Format(CultureInfo.InvariantCulture,
                    "kp{0}:raw{1}:sheet{2}",
                    ki,
                    FormatPoint(True, x, y),
                    sheetText))
            Catch ex As Exception
                logger?.Log($"[GEOM][WARN] method=GetKeyPoint object={objectKind} index={index} kp={ki} ex={ex.Message}")
                parts.Add("kp" & ki.ToString(CultureInfo.InvariantCulture) & ":PENDIENTE_SDK")
            End Try
        Next
        Return String.Join("|", parts)
    End Function

    Private Shared Function FormatPointOrUnknown(ok As Boolean, x As Double, y As Double) As String
        If Not ok Then Return "?"
        Return FormatPoint(True, x, y)
    End Function

    Private Shared Function FormatPoint(ok As Boolean, x As Double, y As Double) As String
        If Not ok Then Return "?"
        Return String.Format(CultureInfo.InvariantCulture, "({0:0.######},{1:0.######})", x, y)
    End Function

    ' --- helpers ---------------------------------------------------------

    Private Shared Function SafeCount(obj As Object) As Integer
        If obj Is Nothing Then Return 0
        Try
            Return CInt(CallByName(obj, "Count", CallType.Get))
        Catch
            Return 0
        End Try
    End Function

    Private Shared Function TryReadRange(dv As DrawingView, logger As AppLogger) As String
        If dv Is Nothing Then Return ""
        Try
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            dv.Range(x1, y1, x2, y2)
            Return String.Format(CultureInfo.InvariantCulture,
                "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})",
                x1, y1, x2, y2)
        Catch ex As Exception
            logger?.Log("[GEOM][WARN] method=Range object=DrawingView ex=" & ex.Message)
            Return ""
        End Try
    End Function

    Private Shared Function CheckReferenceIsNothing(obj As Object, objectKind As String, index As Integer, logger As AppLogger) As Boolean
        If obj Is Nothing Then Return True
        Try
            Dim ref As Object = CallByName(obj, "Reference", CallType.Get)
            Return ref Is Nothing
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=Reference object={objectKind} index={index} ex={ex.Message}")
            Return True
        End Try
    End Function

    Private Shared Function CheckModelMemberIsNothing(obj As Object, objectKind As String, index As Integer, logger As AppLogger) As Boolean
        If obj Is Nothing Then Return True
        Try
            Dim mm As Object = CallByName(obj, "ModelMember", CallType.Get)
            Return mm Is Nothing
        Catch ex As Exception
            logger?.Log($"[GEOM][WARN] method=ModelMember object={objectKind} index={index} ex={ex.Message}")
            Return True
        End Try
    End Function

    Private Shared Function SafeRead(reader As Func(Of String),
                                     methodName As String,
                                     objectKind As String,
                                     logger As AppLogger,
                                     Optional index As Integer = -1) As String
        If reader Is Nothing Then Return ""
        Try
            Return reader.Invoke()
        Catch ex As Exception
            Dim suffix As String = If(index >= 0, " index=" & index.ToString(CultureInfo.InvariantCulture), "")
            logger?.Log($"[GEOM][WARN] method={methodName} object={objectKind}{suffix} ex={ex.Message}")
            Return ""
        End Try
    End Function

    Private Shared Sub LogGeomWarn(logger As AppLogger, context As String, ex As Exception)
        logger?.Warn("[GEOM][WARN] " & context & " -> " & If(ex Is Nothing, String.Empty, ex.Message))
    End Sub
End Class
