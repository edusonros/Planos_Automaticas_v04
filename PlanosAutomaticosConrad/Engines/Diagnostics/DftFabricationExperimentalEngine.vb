Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports SolidEdgeDraft
Imports SolidEdgeFramework
Imports SolidEdgeFrameworkSupport

''' <summary>
''' Modo experimental en COPIA del DFT 00. Fase 4a/4b: ejes cortos + cota 60 CL#5-Reference (vista raw / Reference).
''' </summary>
Public NotInheritable Class DftFabricationExperimentalEngine
    Private Const LengthTolerance As Double = 0.002R
    Private Const ValueToleranceMeters As Double = 0.005R

    Private Const PartLeftX As Double = 0.045588784716R
    Private Const PartRightMaxX As Double = 0.223588784716R
    Private Const CenterLineHalfSpan As Double = 0.028R

    Private Const SheetPointMatchTolerance As Double = 0.006R

    Private Sub New()
    End Sub

    Public Shared Function RunOnCopy(dftPath00 As String,
                                     plan As DftFabricationPlanResult,
                                     logger As AppLogger,
                                     settings As DftFabricationExperimentalSettings,
                                     sessionFolder As String) As DftFabricationExperimentalResult
        Dim result As New DftFabricationExperimentalResult With {
            .Enabled = settings IsNot Nothing AndAlso settings.Enabled,
            .MaxElements = If(settings Is Nothing, 0, settings.MaxElements)
        }

        If settings Is Nothing OrElse Not settings.Enabled Then
            result.SkippedReason = "Modo experimental desactivado."
            Return result
        End If
        If String.IsNullOrWhiteSpace(dftPath00) OrElse Not File.Exists(dftPath00) Then
            result.SkippedReason = "DFT 00 no encontrado."
            Return result
        End If
        If plan Is Nothing Then
            result.SkippedReason = "Plan vacio."
            Return result
        End If

        Dim copySuffix = If(settings.UseCleanOutputSuffix, "_experimental_clean", "_experimental")
        Dim copyPath = Path.Combine(sessionFolder, Path.GetFileNameWithoutExtension(dftPath00) & copySuffix & ".dft")
        Try
            File.Copy(dftPath00, copyPath, True)
            result.WorkingCopyPath = copyPath
            logger?.Log("[DFT][EXP][COPY] " & copyPath)
        Catch ex As Exception
            result.SkippedReason = "No se pudo copiar DFT 00: " & ex.Message
            Return result
        End Try

        Dim app As Application = Nothing
        Dim createdApp As Boolean = False
        Dim draft As DraftDocument = Nothing

        Try
            OleMessageFilter.Register()
            ConnectSolidEdge(app, createdApp, logger)
            If app Is Nothing Then
                result.SkippedReason = "No se pudo conectar con Solid Edge."
                Return result
            End If

            draft = CType(app.Documents.Open(copyPath), DraftDocument)
            If draft Is Nothing Then
                result.SkippedReason = "No se pudo abrir la copia experimental."
                Return result
            End If

            Dim sheet = FindSheet(draft, plan.SheetName)
            If sheet Is Nothing Then
                result.SkippedReason = "Hoja objetivo no encontrada: " & plan.SheetName
                Return result
            End If

            Dim created As Integer = 0
            Dim dim150Candidate = FindCenterLineDimensionCandidate(plan, 150.0R)

            If settings.CreateFullCenterLineChain Then
                created += RunPhase3cFullChain(draft, sheet, plan, dim150Candidate, settings, result, logger)
                If settings.CreateDimension60 AndAlso created < settings.MaxElements Then
                    created += RunPhase4aDimension60(draft, sheet, plan, settings, result, logger)
                End If
                If settings.CreateDimension150BetweenCenterLines AndAlso created < settings.MaxElements Then
                    created += RunPhase4cDimension150Chain(draft, sheet, plan, created, settings, result, logger)
                End If
            Else
                created += RunPhase3Shortlist(draft, sheet, plan, dim150Candidate, settings, result, logger)
            End If

            If settings.CreateDimension10 AndAlso created < settings.MaxElements Then
                Dim view3 = FindDrawingView(sheet, 3)
                If view3 IsNot Nothing AndAlso TryCreateThickness10(view3, sheet, result, logger) Then
                    created += 1
                End If
            End If

            If settings.CreateDimension760 AndAlso created < settings.MaxElements Then
                Dim view2 = FindDrawingView(sheet, 2)
                If view2 IsNot Nothing AndAlso TryCreateTotal760(view2, sheet, result, logger) Then
                    created += 1
                End If
            End If

            result.ElementsCreated = created
            If created > 0 Then
                Try
                    draft.Save()
                    logger?.Log("[DFT][EXP][SAVE] " & copyPath)
                Catch ex As Exception
                    result.ComErrors.Add("Save: " & ex.Message)
                End Try
            End If

            Dim logPath = Path.Combine(sessionFolder, "Costillas_refuerzo_80x10_EXPERIMENTAL_00.txt")
            WriteExperimentalLog(result, plan, logPath)
            result.LogPath = logPath
            logger?.Log("[DFT][EXP][OK] elementos=" & created.ToString(CultureInfo.InvariantCulture) & " log=" & logPath)
            Return result
        Catch ex As Exception
            result.ComErrors.Add(ex.Message)
            result.SkippedReason = ex.Message
            Return result
        Finally
            Try
                If draft IsNot Nothing Then draft.Close(True)
            Catch
            End Try
            TryReleaseComObject(draft)
            If createdApp AndAlso app IsNot Nothing Then
                Try : app.Quit() : Catch : End Try
            End If
            TryReleaseComObject(app)
            Try : OleMessageFilter.Revoke() : Catch : End Try
        End Try
    End Function

    Private Shared Function RunPhase3Shortlist(draft As DraftDocument,
                                               sheet As Sheet,
                                               plan As DftFabricationPlanResult,
                                               dim150Candidate As DftMissingItemCandidate,
                                               settings As DftFabricationExperimentalSettings,
                                               result As DftFabricationExperimentalResult,
                                               logger As AppLogger) As Integer
        Dim created As Integer = 0
        Dim clA As CenterLine = Nothing
        Dim clB As CenterLine = Nothing

        If settings.CreateCenterLines AndAlso created < settings.MaxElements Then
            Dim spec5 = ResolveCenterLineSpec(5)
            clA = TryCreateReferenceCenterLine(sheet, draft, spec5, "CL#5_ref", settings, result, logger)
            If clA IsNot Nothing Then created += 1
        End If

        If settings.CreateCenterLines AndAlso created < settings.MaxElements Then
            Dim spec4 = ResolveCenterLineSpec(4)
            clB = TryCreateReferenceCenterLine(sheet, draft, spec4, "CL#4_ref", settings, result, logger)
            If clB IsNot Nothing Then created += 1
        End If

        If settings.CreateDimension150BetweenCenterLines AndAlso created < settings.MaxElements AndAlso clA IsNot Nothing AndAlso clB IsNot Nothing Then
            If TryCreateDimension150Between(sheet, draft, clA, clB, 5, 4, dim150Candidate,
                                            ResolveTrackDistance(dim150Candidate), False, settings, result, logger) Then
                created += 1
            End If
        End If

        Return created
    End Function

    Private Shared Function RunPhase3cFullChain(draft As DraftDocument,
                                                sheet As Sheet,
                                                plan As DftFabricationPlanResult,
                                                dim150Candidate As DftMissingItemCandidate,
                                                settings As DftFabricationExperimentalSettings,
                                                result As DftFabricationExperimentalResult,
                                                logger As AppLogger) As Integer
        Dim created As Integer = 0
        Dim chain = BuildCenterLineChainSpecs(plan)
        Dim createdLines As New List(Of CenterLine)()

        logger?.Log("[DFT][EXP][3D] Creando " & chain.Count.ToString(CultureInfo.InvariantCulture) & " ejes cortos (CL#1..5)")

        For Each spec In chain
            If created >= settings.MaxElements Then Exit For
            If Not settings.CreateCenterLines Then Exit For

            Dim cl = TryCreateReferenceCenterLine(sheet, draft, spec,
                                                  "CL#" & spec.Index.ToString(CultureInfo.InvariantCulture), settings, result, logger)
            If cl IsNot Nothing Then
                createdLines.Add(cl)
                created += 1
            End If
        Next

        SafeDocumentUpdateAll(draft, logger)

        ' Las cotas 150 las crea RunPhase4cDimension150Chain cuando CreateFullCenterLineChain=True.
        If settings.CreateFullCenterLineChain OrElse Not settings.CreateDimension150BetweenCenterLines Then
            Return created
        End If

        Dim cl5 = GetCenterLineByLogicalIndex(createdLines, sheet, 5)
        Dim cl4 = GetCenterLineByLogicalIndex(createdLines, sheet, 4)
        If cl5 IsNot Nothing AndAlso cl4 IsNot Nothing AndAlso created < settings.MaxElements Then
            logger?.Log("[DFT][EXP][3D] Unico intento cota 150 CL#5-CL#4 (cotas fallidas se borran)")
            If TryCreateDimension150Between(sheet, draft, cl5, cl4, 5, 4, dim150Candidate,
                                            ResolveTrackDistance(dim150Candidate), False, settings, result, logger) Then
                created += 1
            End If
        End If

        Return created
    End Function

    Private Shared Function RunPhase4aDimension60(draft As DraftDocument,
                                                  sheet As Sheet,
                                                  plan As DftFabricationPlanResult,
                                                  settings As DftFabricationExperimentalSettings,
                                                  result As DftFabricationExperimentalResult,
                                                  logger As AppLogger) As Integer
        Dim cl5 = GetCenterLineByLogicalIndex(Nothing, sheet, 5)
        If cl5 Is Nothing Then
            logger?.Log("[DFT][EXP][4A][SKIP] CL#5 no encontrado.")
            Return 0
        End If

        Dim view1 = FindDrawingView(sheet, 1)
        If view1 Is Nothing Then
            logger?.Log("[DFT][EXP][4A][SKIP] Vista 1 no encontrada.")
            Return 0
        End If

        Dim dim60Candidate = FindCenterLineDimensionCandidate(plan, 60.0R)
        Dim refX = 0.045588784716R
        Dim refY = 0.247882565113R
        Dim clX = 0.053438784632R
        Dim clY = 0.235882565113R
        If dim60Candidate IsNot Nothing AndAlso dim60Candidate.RelatedAnchors IsNot Nothing AndAlso dim60Candidate.RelatedAnchors.Count >= 2 Then
            Dim a1 = dim60Candidate.RelatedAnchors(0)
            Dim a2 = dim60Candidate.RelatedAnchors(1)
            If String.Equals(a1.TypeName, "CenterLine", StringComparison.OrdinalIgnoreCase) Then
                clX = a1.X : clY = a1.Y
                refX = a2.X : refY = a2.Y
            Else
                refX = a1.X : refY = a1.Y
                clX = a2.X : clY = a2.Y
            End If
        End If

        Dim track = ResolveTrackDistance(dim60Candidate, 0.017786866054R)
        Dim refHit = FindDvLineNearSheetPoint(view1, refX, refY, SheetPointMatchTolerance, preferHorizontal:=True)
        If refHit Is Nothing Then
            result.ComErrors.Add("No se encontro DVLine2d cerca de Reference (" & F(refX) & "," & F(refY) & ").")
            logger?.Log("[DFT][EXP][4A][SKIP] Sin DVLine2d en esquina superior izquierda.")
            Return 0
        End If

        Dim refGraphic = TryGetGraphicReference(refHit.Line)
        Dim refObj As Object = If(refGraphic IsNot Nothing, refGraphic, refHit.Line)
        Dim refObjLabel = If(refGraphic IsNot Nothing, "Reference", "DVLine2d")
        logger?.Log("[DFT][EXP][4B] Cota 60 CL#5-" & refObjLabel &
                    " lineIdx=" & refHit.LineIndex.ToString(CultureInfo.InvariantCulture) &
                    " orient=" & refHit.Orientation &
                    " refSheet=(" & F(refHit.SheetX) & "," & F(refHit.SheetY) & ")" &
                    " refView=(" & F(refHit.ViewX) & "," & F(refHit.ViewY) & ")" &
                    " track=" & F(track))

        ' En el 01, valor=60 coincide con delta-Y en coordenadas de vista (0.38-0.32=0.06), no con distancia euclidea en hoja.
        Dim clViewX As Double = -0.405R
        Dim clViewY As Double = 0.32R
        Dim refViewX As Double = -0.445R
        Dim refViewY As Double = 0.38R
        TryResolveViewRawPoint(view1, clX, clY, clViewX, clViewY)
        TryResolveViewRawPoint(view1, refX, refY, refViewX, refViewY)

        Dim strategies As New List(Of DftDistanceCreateStrategy) From {
            New DftDistanceCreateStrategy With {
                .TargetId = "60_REF_H_SHEET",
                .CoordSystem = "SHEET",
                .X1 = clX, .Y1 = clY, .Kp1 = False,
                .X2 = refHit.SheetX, .Y2 = refHit.SheetY, .Kp2 = False,
                .Obj2 = refObj, .Obj2Type = refObjLabel
            },
            New DftDistanceCreateStrategy With {
                .TargetId = "60_REF_VIEW_RAW",
                .CoordSystem = "VIEW_RAW",
                .X1 = clViewX, .Y1 = clViewY, .Kp1 = False,
                .X2 = refViewX, .Y2 = refViewY, .Kp2 = False,
                .Obj2 = refObj, .Obj2Type = refObjLabel
            },
            New DftDistanceCreateStrategy With {
                .TargetId = "60_DVL_SHEET",
                .CoordSystem = "SHEET",
                .X1 = clX, .Y1 = clY, .Kp1 = False,
                .X2 = refHit.SheetX, .Y2 = refHit.SheetY, .Kp2 = False,
                .Obj2 = refHit.Line, .Obj2Type = "DVLine2d"
            },
            New DftDistanceCreateStrategy With {
                .TargetId = "60_DVL_VIEW_RAW",
                .CoordSystem = "VIEW_RAW",
                .X1 = clViewX, .Y1 = clViewY, .Kp1 = False,
                .X2 = refViewX, .Y2 = refViewY, .Kp2 = False,
                .Obj2 = refHit.Line, .Obj2Type = "DVLine2d"
            }
        }

        For Each strategy In strategies
            logger?.Log("[DFT][EXP][4B][TRY] " & strategy.TargetId &
                        " coord=" & strategy.CoordSystem &
                        " obj2=" & strategy.Obj2Type &
                        " p1=(" & F(strategy.X1) & "," & F(strategy.Y1) & ") kp1=" & strategy.Kp1.ToString() &
                        " p2=(" & F(strategy.X2) & "," & F(strategy.Y2) & ") kp2=" & strategy.Kp2.ToString())
            If TryCreateDistanceAtPoints(draft, sheet, cl5, strategy.X1, strategy.Y1, strategy.Kp1,
                                         strategy.Obj2, strategy.X2, strategy.Y2, strategy.Kp2,
                                         0.06R, track, strategy.TargetId, strategy.CoordSystem,
                                         settings, result, logger) Then
                Return 1
            End If
        Next

        logger?.Log("[DFT][EXP][4B] Reintento via DimensionPlacementService (Reference fallback)")
        If TryCreateDistanceViaPlacementService(sheet, cl5, clX, clY, refObj, refHit.SheetX, refHit.SheetY,
                                                  0.06R, track, "60_PLACEMENT_REF", settings, result, logger) Then
            Return 1
        End If

        Return 0
    End Function

    Private Shared Function RunPhase4cDimension150Chain(draft As DraftDocument,
                                                        sheet As Sheet,
                                                        plan As DftFabricationPlanResult,
                                                        elementsSoFar As Integer,
                                                        settings As DftFabricationExperimentalSettings,
                                                        result As DftFabricationExperimentalResult,
                                                        logger As AppLogger) As Integer
        Dim segments As (HighIndex As Integer, LowIndex As Integer, Track As Double, UseKeyPoints As Boolean)() = {
            (5, 4, 0.018004195765R, False),
            (4, 3, 0.022603819147R, True),
            (3, 2, 0.032776046544R, True),
            (2, 1, 0.04316560179R, True)
        }

        Dim created As Integer = 0
        logger?.Log("[DFT][EXP][4C] Cadena cotas 150 CL#5..CL#1 (max " & segments.Length.ToString(CultureInfo.InvariantCulture) & " segmentos)")

        For Each segment In segments
            If elementsSoFar + created >= settings.MaxElements Then
                logger?.Log("[DFT][EXP][4C][STOP] MaxElements alcanzado (" & (elementsSoFar + created).ToString(CultureInfo.InvariantCulture) & ").")
                Exit For
            End If

            Dim clHigh = GetCenterLineByLogicalIndex(Nothing, sheet, segment.HighIndex)
            Dim clLow = GetCenterLineByLogicalIndex(Nothing, sheet, segment.LowIndex)
            If clHigh Is Nothing OrElse clLow Is Nothing Then
                logger?.Log("[DFT][EXP][4C][SKIP] CL#" & segment.HighIndex.ToString(CultureInfo.InvariantCulture) &
                            "-CL#" & segment.LowIndex.ToString(CultureInfo.InvariantCulture) & " no encontrados.")
                Continue For
            End If

            Dim candidate = FindCenterLinePairDimensionCandidate(plan, 150.0R, segment.HighIndex, segment.LowIndex)
            Dim track = ResolveTrackDistance(candidate, segment.Track)
            logger?.Log("[DFT][EXP][4C] Intento 150 CL#" & segment.HighIndex.ToString(CultureInfo.InvariantCulture) &
                        "-CL#" & segment.LowIndex.ToString(CultureInfo.InvariantCulture) &
                        " track=" & F(track) & " kp=" & segment.UseKeyPoints.ToString())
            If TryCreateDimension150Between(sheet, draft, clHigh, clLow, segment.HighIndex, segment.LowIndex,
                                            candidate, track, segment.UseKeyPoints, settings, result, logger) Then
                created += 1
            End If
        Next

        Return created
    End Function

    Private Structure DftDistanceCreateStrategy
        Public TargetId As String
        Public CoordSystem As String
        Public X1 As Double
        Public Y1 As Double
        Public Kp1 As Boolean
        Public X2 As Double
        Public Y2 As Double
        Public Kp2 As Boolean
        Public Obj2 As Object
        Public Obj2Type As String
    End Structure

    Private Class DftSheetGeometryHit
        Public Property Line As DVLine2d
        Public Property LineIndex As Integer
        Public Property SheetX As Double
        Public Property SheetY As Double
        Public Property ViewX As Double
        Public Property ViewY As Double
        Public Property UseKeyPoint As Boolean
        Public Property Orientation As String
    End Class

    Private Shared Function TryGetGraphicReference(srcObj As Object) As Object
        If srcObj Is Nothing Then Return Nothing
        Try
            Return CallByName(srcObj, "Reference", CallType.Get)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Function TryResolveViewRawPoint(view As DrawingView,
                                                   sheetX As Double,
                                                   sheetY As Double,
                                                   ByRef viewX As Double,
                                                   ByRef viewY As Double) As Boolean
        If view Is Nothing Then Return False
        Try
            CallByName(view, "SheetToView", CallType.Method, sheetX, sheetY, viewX, viewY)
            Return Not Double.IsNaN(viewX) AndAlso Not Double.IsNaN(viewY)
        Catch
            Return False
        End Try
    End Function

    Private Shared Function TryCreateDistanceViaPlacementService(sheet As Sheet,
                                                                 obj1 As Object,
                                                                 x1 As Double,
                                                                 y1 As Double,
                                                                 obj2 As Object,
                                                                 x2 As Double,
                                                                 y2 As Double,
                                                                 expectedMeters As Double,
                                                                 trackMeters As Double,
                                                                 targetId As String,
                                                                 settings As DftFabricationExperimentalSettings,
                                                                 result As DftFabricationExperimentalResult,
                                                                 logger As AppLogger) As Boolean
        Dim attempt As New DftFabricationCreateAttempt With {
            .TargetId = targetId,
            .SdkMethod = "DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric",
            .ViewName = sheet.Name,
            .Object1Type = TypeName(obj1),
            .Object2Type = TypeName(obj2),
            .X1 = x1,
            .Y1 = y1,
            .X2 = x2,
            .Y2 = y2,
            .KeyPoint1 = False,
            .KeyPoint2 = False,
            .CoordinateSystem = "SHEET",
            .ExpectedValueMeters = expectedMeters
        }
        LogCreateAttempt(logger, attempt)

        Dim dimObj As Object = Nothing
        Dim methodUsed As String = String.Empty
        If Not DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
                sheet.Dimensions, obj1, obj2, x1, y1, x2, y2, logger, targetId, False, dimObj, methodUsed) Then
            attempt.FinalStatus = "COM_ERROR"
            attempt.Notes = "PlacementService exhausted"
            result.Attempts.Add(attempt)
            Return False
        End If

        attempt.SdkMethod = methodUsed
        Dim typedDim = TryCast(dimObj, Dimension)
        If typedDim IsNot Nothing AndAlso trackMeters > 0R Then
            TrySetTrackDistance(typedDim, trackMeters, New StringBuilder())
        End If
        Return FinalizeDimensionAttempt(typedDim, expectedMeters, attempt, settings, result, logger)
    End Function

    Private Shared Function FindDvLineNearSheetPoint(view As DrawingView,
                                                       targetX As Double,
                                                       targetY As Double,
                                                       tolerance As Double,
                                                       Optional preferHorizontal As Boolean = False) As DftSheetGeometryHit
        If view Is Nothing Then Return Nothing
        Dim candidates As New List(Of DftSheetGeometryHit)()
        Dim count As Integer = 0
        Try
            count = CInt(view.DVLines2d.Count)
        Catch
            Return Nothing
        End Try

        For i As Integer = 1 To count
            Dim ln As DVLine2d = Nothing
            Try
                ln = CType(view.DVLines2d.Item(i), DVLine2d)
            Catch
                Continue For
            End Try
            If ln Is Nothing Then Continue For

            Dim rx1 As Double = 0R, ry1 As Double = 0R, rx2 As Double = 0R, ry2 As Double = 0R
            Try
                ln.GetStartPoint(rx1, ry1)
                ln.GetEndPoint(rx2, ry2)
            Catch
                Continue For
            End Try

            Dim sx1 As Double = 0R, sy1 As Double = 0R, sx2 As Double = 0R, sy2 As Double = 0R
            Try
                view.ViewToSheet(rx1, ry1, sx1, sy1)
                view.ViewToSheet(rx2, ry2, sx2, sy2)
            Catch
                Continue For
            End Try

            Dim orientation = If(Math.Abs(sy2 - sy1) < 0.0001R, "Horizontal", If(Math.Abs(sx2 - sx1) < 0.0001R, "Vertical", "Diagonal"))
            ConsiderSheetPointCandidate(candidates, tolerance, ln, i, sx1, sy1, rx1, ry1, targetX, targetY, False, orientation)
            ConsiderSheetPointCandidate(candidates, tolerance, ln, i, sx2, sy2, rx2, ry2, targetX, targetY, False, orientation)
            ConsiderSegmentCandidate(candidates, tolerance, ln, i, sx1, sy1, sx2, sy2, rx1, ry1, rx2, ry2, targetX, targetY, orientation)
        Next

        If candidates.Count = 0 Then Return Nothing
        If preferHorizontal Then
            Dim horizontal = candidates.Where(Function(c) String.Equals(c.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).ToList()
            If horizontal.Count > 0 Then
                Return horizontal.OrderBy(Function(c) Distance2D(c.SheetX, c.SheetY, targetX, targetY)).First()
            End If
        End If
        Return candidates.OrderBy(Function(c) Distance2D(c.SheetX, c.SheetY, targetX, targetY)).First()
    End Function

    Private Shared Sub ConsiderSheetPointCandidate(candidates As List(Of DftSheetGeometryHit),
                                                  tolerance As Double,
                                                  ln As DVLine2d,
                                                  lineIndex As Integer,
                                                  sheetX As Double,
                                                  sheetY As Double,
                                                  viewX As Double,
                                                  viewY As Double,
                                                  targetX As Double,
                                                  targetY As Double,
                                                  useKeyPoint As Boolean,
                                                  orientation As String)
        If Distance2D(sheetX, sheetY, targetX, targetY) > tolerance Then Return
        candidates.Add(New DftSheetGeometryHit With {
            .Line = ln,
            .LineIndex = lineIndex,
            .SheetX = sheetX,
            .SheetY = sheetY,
            .ViewX = viewX,
            .ViewY = viewY,
            .UseKeyPoint = useKeyPoint,
            .Orientation = orientation
        })
    End Sub

    Private Shared Sub ConsiderSegmentCandidate(candidates As List(Of DftSheetGeometryHit),
                                                tolerance As Double,
                                                ln As DVLine2d,
                                                lineIndex As Integer,
                                                sx1 As Double,
                                                sy1 As Double,
                                                sx2 As Double,
                                                sy2 As Double,
                                                rx1 As Double,
                                                ry1 As Double,
                                                rx2 As Double,
                                                ry2 As Double,
                                                targetX As Double,
                                                targetY As Double,
                                                orientation As String)
        Dim dx = sx2 - sx1
        Dim dy = sy2 - sy1
        Dim lenSq = dx * dx + dy * dy
        If lenSq < 0.0000000001R Then Return
        Dim t = ((targetX - sx1) * dx + (targetY - sy1) * dy) / lenSq
        t = Math.Max(0R, Math.Min(1R, t))
        Dim px = sx1 + t * dx
        Dim py = sy1 + t * dy
        Dim vx = rx1 + t * (rx2 - rx1)
        Dim vy = ry1 + t * (ry2 - ry1)
        ConsiderSheetPointCandidate(candidates, tolerance, ln, lineIndex, px, py, vx, vy, targetX, targetY, False, orientation)
    End Sub

    Private Shared Function Distance2D(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As Double
        Dim dx = x1 - x2
        Dim dy = y1 - y2
        Return Math.Sqrt(dx * dx + dy * dy)
    End Function

    Private Shared Function TryCreateDimension150Between(sheet As Sheet,
                                                       draft As DraftDocument,
                                                       clHigh As CenterLine,
                                                       clLow As CenterLine,
                                                       highIndex As Integer,
                                                       lowIndex As Integer,
                                                       dim150Candidate As DftMissingItemCandidate,
                                                       trackMeters As Double,
                                                       useKeyPoints As Boolean,
                                                       settings As DftFabricationExperimentalSettings,
                                                       result As DftFabricationExperimentalResult,
                                                       logger As AppLogger) As Boolean
        Dim defaultHigh = ResolveCenterLineSpec(highIndex)
        Dim defaultLow = ResolveCenterLineSpec(lowIndex)
        Dim anchors = ResolveDimensionAnchors(dim150Candidate,
                                            defaultHigh.AnchorX, defaultHigh.Y,
                                            defaultLow.AnchorX, defaultLow.Y)
        If useKeyPoints Then
            anchors.KeyPoint1 = True
            anchors.KeyPoint2 = True
        Else
            anchors.KeyPoint1 = False
            anchors.KeyPoint2 = False
        End If

        Dim highView = ResolveCenterLineViewRaw(highIndex)
        Dim lowView = ResolveCenterLineViewRaw(lowIndex)
        Dim targetId = "150_CL" & highIndex.ToString(CultureInfo.InvariantCulture) & "_CL" & lowIndex.ToString(CultureInfo.InvariantCulture)

        Dim strategies As New List(Of DftDistanceCreateStrategy) From {
            New DftDistanceCreateStrategy With {
                .TargetId = targetId & "_SHEET",
                .CoordSystem = "SHEET",
                .X1 = anchors.X1, .Y1 = anchors.Y1, .Kp1 = anchors.KeyPoint1,
                .X2 = anchors.X2, .Y2 = anchors.Y2, .Kp2 = anchors.KeyPoint2,
                .Obj2 = clLow, .Obj2Type = "CenterLine"
            }
        }
        If highView.HasValue AndAlso lowView.HasValue Then
            strategies.Insert(0, New DftDistanceCreateStrategy With {
                .TargetId = targetId & "_VIEW_RAW",
                .CoordSystem = "VIEW_RAW",
                .X1 = highView.Value.ViewX, .Y1 = highView.Value.ViewY, .Kp1 = anchors.KeyPoint1,
                .X2 = lowView.Value.ViewX, .Y2 = lowView.Value.ViewY, .Kp2 = anchors.KeyPoint2,
                .Obj2 = clLow, .Obj2Type = "CenterLine"
            })
        End If

        For Each strategy In strategies
            logger?.Log("[DFT][EXP][4C][TRY] " & strategy.TargetId &
                        " coord=" & strategy.CoordSystem &
                        " p1=(" & F(strategy.X1) & "," & F(strategy.Y1) & ") kp1=" & strategy.Kp1.ToString() &
                        " p2=(" & F(strategy.X2) & "," & F(strategy.Y2) & ") kp2=" & strategy.Kp2.ToString())
            If TryCreateDistanceAtPoints(draft, sheet, clHigh, strategy.X1, strategy.Y1, strategy.Kp1,
                                         strategy.Obj2, strategy.X2, strategy.Y2, strategy.Kp2,
                                         0.15R, trackMeters, strategy.TargetId, strategy.CoordSystem,
                                         settings, result, logger) Then
                Return True
            End If
        Next

        Return False
    End Function

    Private Structure DftCenterLineViewRawPoint
        Public ViewX As Double
        Public ViewY As Double
    End Structure

    Private Shared Function ResolveCenterLineViewRaw(index As Integer) As DftCenterLineViewRawPoint?
        Select Case index
            Case 5 : Return New DftCenterLineViewRawPoint With {.ViewX = -0.405R, .ViewY = 0.32R}
            Case 4 : Return New DftCenterLineViewRawPoint With {.ViewX = -0.383089R, .ViewY = 0.17R}
            Case 3 : Return New DftCenterLineViewRawPoint With {.ViewX = -0.331141R, .ViewY = 0.02R}
            Case 2 : Return New DftCenterLineViewRawPoint With {.ViewX = -0.279193R, .ViewY = -0.13R}
            Case 1 : Return New DftCenterLineViewRawPoint With {.ViewX = -0.176635R, .ViewY = -0.28R}
            Case Else : Return Nothing
        End Select
    End Function

    Private Shared Function ResolveTrackDistance(candidate As DftMissingItemCandidate, defaultValue As Double) As Double
        If candidate IsNot Nothing AndAlso candidate.ExpectedTrackDistance > 0R Then
            Return candidate.ExpectedTrackDistance
        End If
        Return defaultValue
    End Function

    Private Shared Function ResolveTrackDistance(dim150Candidate As DftMissingItemCandidate) As Double
        Return ResolveTrackDistance(dim150Candidate, 0.018004195765R)
    End Function

    Private Shared Function GetCenterLineByLogicalIndex(createdLines As List(Of CenterLine),
                                                        sheet As Sheet,
                                                        logicalIndex As Integer) As CenterLine
        If createdLines IsNot Nothing AndAlso logicalIndex > 0 AndAlso logicalIndex <= createdLines.Count Then
            Return createdLines(logicalIndex - 1)
        End If
        If sheet Is Nothing OrElse logicalIndex <= 0 Then Return Nothing
        Try
            Return CType(sheet.CenterLines.Item(logicalIndex), CenterLine)
        Catch
            Return Nothing
        End Try
    End Function

    Private Class DftCenterLineSpec
        Public Property Index As Integer
        Public Property Y As Double
        Public Property AnchorX As Double
        Public Property LeftX As Double = 0.045588784716R
        Public Property RightX As Double = 0.223588784716R
    End Class

    Private Shared Function BuildCenterLineChainSpecs(plan As DftFabricationPlanResult) As List(Of DftCenterLineSpec)
        Dim specs As New List(Of DftCenterLineSpec)()
        For i As Integer = 1 To 5
            specs.Add(ResolveCenterLineSpec(i))
        Next
        Return specs
    End Function

    Private Shared Function ResolveCenterLineSpec(index As Integer) As DftCenterLineSpec
        Dim spec As DftCenterLineSpec
        Select Case index
            Case 1
                spec = New DftCenterLineSpec With {.Index = 1, .Y = 0.115882565113R, .AnchorX = 0.099112R}
            Case 2
                spec = New DftCenterLineSpec With {.Index = 2, .Y = 0.145882565113R, .AnchorX = 0.0786R}
            Case 3
                spec = New DftCenterLineSpec With {.Index = 3, .Y = 0.175882565113R, .AnchorX = 0.068211R}
            Case 4
                spec = New DftCenterLineSpec With {.Index = 4, .Y = 0.205882565113R, .AnchorX = 0.057821079552R}
            Case Else
                spec = New DftCenterLineSpec With {.Index = 5, .Y = 0.235882565113R, .AnchorX = 0.053438784632R}
        End Select
        ApplyShortCenterLineSegment(spec)
        Return spec
    End Function

    Private Shared Sub ApplyShortCenterLineSegment(spec As DftCenterLineSpec)
        If spec Is Nothing Then Return
        Dim left = Math.Max(PartLeftX, spec.AnchorX - CenterLineHalfSpan)
        Dim right = Math.Min(PartRightMaxX, spec.AnchorX + CenterLineHalfSpan)
        If right - left < 0.012R Then
            right = Math.Min(PartRightMaxX, left + 0.02R)
        End If
        spec.LeftX = left
        spec.RightX = right
    End Sub

    Private Shared Function TryCreateReferenceCenterLine(sheet As Sheet,
                                                         draft As DraftDocument,
                                                         spec As DftCenterLineSpec,
                                                         targetId As String,
                                                         settings As DftFabricationExperimentalSettings,
                                                         result As DftFabricationExperimentalResult,
                                                         logger As AppLogger) As CenterLine
        If spec Is Nothing Then Return Nothing
        Return TryCreateReferenceCenterLine(sheet, draft, spec.Y, spec.LeftX, spec.RightX, spec.AnchorX,
                                            targetId, settings, result, logger)
    End Function

    Private Shared Function TryCreateReferenceCenterLine(sheet As Sheet,
                                                         draft As DraftDocument,
                                                         y As Double,
                                                         x1 As Double,
                                                         x2 As Double,
                                                         anchorX As Double,
                                                         targetId As String,
                                                         settings As DftFabricationExperimentalSettings,
                                                         result As DftFabricationExperimentalResult,
                                                         logger As AppLogger) As CenterLine
        Dim attempt As New DftFabricationCreateAttempt With {
            .TargetId = targetId,
            .SdkMethod = "CenterLines.Add",
            .ViewName = sheet.Name,
            .Object1Type = "Sheet",
            .Object2Type = "CenterLine",
            .X1 = x1,
            .Y1 = y,
            .Z1 = 0R,
            .X2 = x2,
            .Y2 = y,
            .Z2 = 0R,
            .CoordinateSystem = "SHEET",
            .ExpectedValueMeters = 0R
        }
        LogCreateAttempt(logger, attempt)

        Try
            Dim centerLines As CenterLines = sheet.CenterLines
            Dim cl As CenterLine = CType(CallByName(centerLines, "Add", CallType.Method, x1, y, 0.0R, x2, y, 0.0R), CenterLine)
            attempt.ReturnedObjectType = If(cl Is Nothing, "Nothing", TypeName(cl))
            If cl Is Nothing Then
                attempt.FinalStatus = "COM_ERROR"
                result.Attempts.Add(attempt)
                Return Nothing
            End If

            Dim sx1 As Double = 0R, sy1 As Double = 0R, sz1 As Double = 0R
            Dim sx2 As Double = 0R, sy2 As Double = 0R, sz2 As Double = 0R
            cl.GetStartPoint(sx1, sy1, sz1)
            cl.GetEndPoint(sx2, sy2, sz2)
            attempt.ReadValueMeters = Math.Abs(sy2 - sy1)
            ValidateCenterLine(cl, attempt)
            LogCreateValidate(logger, attempt)
            result.Attempts.Add(attempt)

            If settings IsNot Nothing AndAlso settings.AdjustCenterLineEndpoints AndAlso Not settings.UseShortCenterLineSegments Then
                TryExtendCenterLineEndKeyPoints(cl, draft, y, x1, x2, anchorX, targetId, logger)
            End If

            Return cl
        Catch ex As Exception
            attempt.FinalStatus = "COM_ERROR"
            attempt.Notes = ex.Message
            result.ComErrors.Add(targetId & ": " & ex.Message)
            result.Attempts.Add(attempt)
            logger?.Error("[DFT][EXP][CL][FAIL] " & ex.Message)
            Return Nothing
        End Try
    End Function

    Private Shared Function TryCreateDistanceAtPoints(draft As DraftDocument,
                                                      sheet As Sheet,
                                                      obj1 As Object,
                                                      x1 As Double,
                                                      y1 As Double,
                                                      kp1 As Boolean,
                                                      obj2 As Object,
                                                      x2 As Double,
                                                      y2 As Double,
                                                      kp2 As Boolean,
                                                      expectedMeters As Double,
                                                      trackMeters As Double,
                                                      targetId As String,
                                                      coordinateSystem As String,
                                                      settings As DftFabricationExperimentalSettings,
                                                      result As DftFabricationExperimentalResult,
                                                      logger As AppLogger) As Boolean
        Dim attempt As New DftFabricationCreateAttempt With {
            .TargetId = targetId,
            .SdkMethod = "Dimensions.AddDistanceBetweenObjects",
            .ViewName = sheet.Name,
            .Object1Type = TypeName(obj1),
            .Object2Type = TypeName(obj2),
            .X1 = x1,
            .Y1 = y1,
            .Z1 = 0R,
            .X2 = x2,
            .Y2 = y2,
            .Z2 = 0R,
            .KeyPoint1 = kp1,
            .KeyPoint2 = kp2,
            .CoordinateSystem = coordinateSystem,
            .ExpectedValueMeters = expectedMeters
        }
        LogCreateAttempt(logger, attempt)

        Try
            Dim dims As Dimensions = sheet.Dimensions
            Dim dimObj As Dimension = dims.AddDistanceBetweenObjects(obj1, x1, y1, 0.0R, kp1, obj2, x2, y2, 0.0R, kp2)
            If dimObj IsNot Nothing AndAlso trackMeters > 0R Then
                TrySetTrackDistance(dimObj, trackMeters, New StringBuilder())
                SafeDocumentUpdateAll(draft, logger)
            End If
            Return FinalizeDimensionAttempt(dimObj, expectedMeters, attempt, settings, result, logger)
        Catch ex As Exception
            attempt.FinalStatus = "COM_ERROR"
            attempt.Notes = ex.Message
            result.ComErrors.Add(targetId & ": " & ex.Message)
            result.Attempts.Add(attempt)
            logger?.Error("[DFT][EXP][ADBO][FAIL] " & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Function TryCreateDistanceBetweenObjects(sheet As Sheet,
                                                            obj1 As Object,
                                                            kp1 As Boolean,
                                                            obj2 As Object,
                                                            kp2 As Boolean,
                                                            expectedMeters As Double,
                                                            targetId As String,
                                                            result As DftFabricationExperimentalResult,
                                                            logger As AppLogger) As Boolean
        Dim attempt As New DftFabricationCreateAttempt With {
            .TargetId = targetId,
            .SdkMethod = "Dimensions.AddDistanceBetweenObjects",
            .ViewName = sheet.Name,
            .Object1Type = TypeName(obj1),
            .Object2Type = TypeName(obj2),
            .KeyPoint1 = kp1,
            .KeyPoint2 = kp2,
            .CoordinateSystem = "SHEET",
            .ExpectedValueMeters = expectedMeters
        }
        TryReadObjectPoint(obj1, attempt.X1, attempt.Y1)
        TryReadObjectPoint(obj2, attempt.X2, attempt.Y2)
        LogCreateAttempt(logger, attempt)

        Try
            Dim dims As Dimensions = sheet.Dimensions
            Dim dimObj As Dimension = CType(CallByName(dims, "AddDistanceBetweenObjects", CallType.Method,
                obj1, attempt.X1, attempt.Y1, 0.0R, kp1,
                obj2, attempt.X2, attempt.Y2, 0.0R, kp2), Dimension)
            Return FinalizeDimensionAttempt(dimObj, expectedMeters, attempt, Nothing, result, logger)
        Catch ex As Exception
            attempt.FinalStatus = "COM_ERROR"
            attempt.Notes = ex.Message
            result.ComErrors.Add(targetId & ": " & ex.Message)
            result.Attempts.Add(attempt)
            logger?.Error("[DFT][EXP][ADBO][FAIL] " & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Function TryCreateThickness10(view As DrawingView,
                                                 sheet As Sheet,
                                                 result As DftFabricationExperimentalResult,
                                                 logger As AppLogger) As Boolean
        Dim line = FindLineByLength(view, 0.01R)
        If line Is Nothing Then
            result.ComErrors.Add("No se encontro DVLine2d length~0.01 en vista 3.")
            Return False
        End If

        Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
        line.GetStartPoint(x1, y1)
        line.GetEndPoint(x2, y2)
        Dim sx1 As Double = 0R, sy1 As Double = 0R, sx2 As Double = 0R, sy2 As Double = 0R
        view.ViewToSheet(x1, y1, sx1, sy1)
        view.ViewToSheet(x2, y2, sx2, sy2)

        Dim attempt As New DftFabricationCreateAttempt With {
            .TargetId = "10_vista3",
            .SdkMethod = "Dimensions.AddDistanceBetweenObjects",
            .ViewName = view.Name,
            .Object1Type = "DVLine2d",
            .Object2Type = "DVLine2d",
            .X1 = sx1,
            .Y1 = sy1,
            .Z1 = 0R,
            .X2 = sx2,
            .Y2 = sy2,
            .Z2 = 0R,
            .KeyPoint1 = True,
            .KeyPoint2 = True,
            .CoordinateSystem = "SHEET",
            .ExpectedValueMeters = 0.01R
        }
        LogCreateAttempt(logger, attempt)

        Try
            Dim dims As Dimensions = sheet.Dimensions
            Dim dimObj As Dimension = dims.AddDistanceBetweenObjects(line, sx1, sy1, 0.0R, True, line, sx2, sy2, 0.0R, True)
            Return FinalizeDimensionAttempt(dimObj, 0.01R, attempt, Nothing, result, logger)
        Catch ex As Exception
            attempt.FinalStatus = "COM_ERROR"
            attempt.Notes = ex.Message
            result.ComErrors.Add("10_vista3: " & ex.Message)
            result.Attempts.Add(attempt)
            Return False
        End Try
    End Function

    Private Shared Function TryCreateTotal760(view As DrawingView,
                                             sheet As Sheet,
                                             result As DftFabricationExperimentalResult,
                                             logger As AppLogger) As Boolean
        Dim pair = FindVerticalSpanPair(view, 0.76R)
        If pair Is Nothing Then
            result.ComErrors.Add("No se encontro par DVLine2d span~0.76 en vista 2.")
            Return False
        End If

        Return TryCreateDistanceBetweenObjects(sheet, pair.Item1, True, pair.Item2, True, 0.76R, "760_vista2", result, logger)
    End Function

    Private Shared Function FinalizeDimensionAttempt(dimObj As Dimension,
                                                     expectedMeters As Double,
                                                     attempt As DftFabricationCreateAttempt,
                                                     settings As DftFabricationExperimentalSettings,
                                                     result As DftFabricationExperimentalResult,
                                                     logger As AppLogger) As Boolean
        attempt.ReturnedObjectType = If(dimObj Is Nothing, "Nothing", TypeName(dimObj))
        If dimObj Is Nothing Then
            attempt.FinalStatus = "COM_ERROR"
            result.Attempts.Add(attempt)
            Return False
        End If

        Try
            attempt.ReadValueMeters = Convert.ToDouble(dimObj.Value, CultureInfo.InvariantCulture)
            attempt.TrackDistanceFinal = Convert.ToDouble(dimObj.TrackDistance, CultureInfo.InvariantCulture)
            Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
            dimObj.Range(x1, y1, x2, y2)
            attempt.RangeAfter = FormatRange(x1, y1, x2, y2)
        Catch ex As Exception
            attempt.Notes = ex.Message
        End Try

        Dim relatedCount As Integer = 0
        Try
            dimObj.GetRelatedCount(relatedCount)
            attempt.RelatedCountAfter = relatedCount
        Catch ex As Exception
            attempt.Notes = If(attempt.Notes, "") & " GetRelatedCount:" & ex.Message
        End Try

        Dim delta = Math.Abs(attempt.ReadValueMeters - expectedMeters)
        attempt.ValueDeltaMeters = delta
        If relatedCount <= 0 Then
            attempt.FinalStatus = "CREATED_FLOATING_SUSPECT"
        ElseIf delta > ValueToleranceMeters Then
            attempt.FinalStatus = "CREATED_WRONG_VALUE"
        Else
            attempt.FinalStatus = "CREATED_OK_CONNECTED"
        End If

        LogCreateValidate(logger, attempt)
        result.Attempts.Add(attempt)

        Dim ok = attempt.FinalStatus = "CREATED_OK_CONNECTED"
        If Not ok AndAlso settings IsNot Nothing AndAlso settings.DeleteFailedDimensions Then
            TryDeleteDimension(dimObj, logger, attempt)
        End If
        Return ok
    End Function

    Private Shared Sub TryDeleteDimension(dimObj As Dimension, logger As AppLogger, attempt As DftFabricationCreateAttempt)
        If dimObj Is Nothing Then Return
        Try
            dimObj.Delete()
            attempt.Notes = If(attempt.Notes, "") & " DELETED_FROM_DFT"
            logger?.Log("[DFT][EXP][DELETE] target=" & attempt.TargetId & " motivo=" & attempt.FinalStatus)
        Catch ex As Exception
            attempt.Notes = If(attempt.Notes, "") & " DELETE_FAIL=" & ex.Message
            logger?.Log("[DFT][EXP][DELETE][FAIL] " & ex.Message)
        End Try
    End Sub

    Private Shared Sub ValidateCenterLine(cl As CenterLine, attempt As DftFabricationCreateAttempt)
        Try
            Dim kp As Integer = CInt(cl.KeyPointCount)
            attempt.RelatedCountAfter = kp
            Dim x1 As Double = 0R, y1 As Double = 0R, z1 As Double = 0R
            Dim x2 As Double = 0R, y2 As Double = 0R, z2 As Double = 0R
            cl.GetStartPoint(x1, y1, z1)
            cl.GetEndPoint(x2, y2, z2)
            attempt.RangeAfter = FormatRange(x1, y1, x2, y2)
            If Math.Abs(x2 - x1) < 0.0001R AndAlso Math.Abs(y2 - y1) < 0.0001R Then
                attempt.FinalStatus = "CREATED_RANGE_BAD"
            Else
                attempt.FinalStatus = "CREATED_OK_CONNECTED"
            End If
        Catch ex As Exception
            attempt.FinalStatus = "COM_ERROR"
            attempt.Notes = ex.Message
        End Try
    End Sub

    Private Shared Function FindCenterLineDimensionCandidate(plan As DftFabricationPlanResult, valueMm As Double) As DftMissingItemCandidate
        If plan Is Nothing OrElse plan.Candidates Is Nothing Then Return Nothing
        Return plan.Candidates.FirstOrDefault(Function(c)
                                                  Return c.Category = DftMissingItemCategory.LinearBetweenCenterLines AndAlso
                                                         Math.Abs(c.ExpectedValueMm - valueMm) < 0.05R
                                              End Function)
    End Function

    Private Shared Function FindCenterLinePairDimensionCandidate(plan As DftFabricationPlanResult,
                                                                 valueMm As Double,
                                                                 highIndex As Integer,
                                                                 lowIndex As Integer) As DftMissingItemCandidate
        If plan Is Nothing OrElse plan.Candidates Is Nothing Then Return Nothing
        Return plan.Candidates.FirstOrDefault(Function(c)
                                                  If c.Category <> DftMissingItemCategory.LinearBetweenCenterLines Then Return False
                                                  If Math.Abs(c.ExpectedValueMm - valueMm) > 0.05R Then Return False
                                                  If c.RelatedAnchors Is Nothing OrElse c.RelatedAnchors.Count < 2 Then Return False
                                                  Dim clIndexes = c.RelatedAnchors.
                                                      Where(Function(a) String.Equals(a.TypeName, "CenterLine", StringComparison.OrdinalIgnoreCase)).
                                                      Select(Function(a)
                                                                 Dim parsed As Integer = 0
                                                                 Integer.TryParse(a.IdText, parsed)
                                                                 Return parsed
                                                             End Function).ToList()
                                                  Return clIndexes.Contains(highIndex) AndAlso clIndexes.Contains(lowIndex)
                                              End Function)
    End Function

    Private Structure DftFabricationAnchorPair
        Public X1 As Double
        Public Y1 As Double
        Public KeyPoint1 As Boolean
        Public X2 As Double
        Public Y2 As Double
        Public KeyPoint2 As Boolean
    End Structure

    Private Shared Function ResolveDimensionAnchors(candidate As DftMissingItemCandidate,
                                                  defaultX1 As Double,
                                                  defaultY1 As Double,
                                                  defaultX2 As Double,
                                                  defaultY2 As Double) As DftFabricationAnchorPair
        Dim anchors As New DftFabricationAnchorPair With {
            .X1 = defaultX1,
            .Y1 = defaultY1,
            .KeyPoint1 = False,
            .X2 = defaultX2,
            .Y2 = defaultY2,
            .KeyPoint2 = False
        }
        If candidate Is Nothing OrElse candidate.RelatedAnchors Is Nothing OrElse candidate.RelatedAnchors.Count < 2 Then
            Return anchors
        End If

        Dim a1 = candidate.RelatedAnchors(0)
        Dim a2 = candidate.RelatedAnchors(1)
        If Not String.Equals(a1.TypeName, "Nothing", StringComparison.OrdinalIgnoreCase) Then
            anchors.X1 = a1.X
            anchors.Y1 = a1.Y
            anchors.KeyPoint1 = a1.KeyPoint
        End If
        If Not String.Equals(a2.TypeName, "Nothing", StringComparison.OrdinalIgnoreCase) Then
            anchors.X2 = a2.X
            anchors.Y2 = a2.Y
            anchors.KeyPoint2 = a2.KeyPoint
        End If
        Return anchors
    End Function

    Private Shared Sub TryExtendCenterLineEndKeyPoints(cl As CenterLine,
                                                       draft As DraftDocument,
                                                       y As Double,
                                                       leftX As Double,
                                                       rightX As Double,
                                                       anchorX As Double,
                                                       targetId As String,
                                                       logger As AppLogger)
        If cl Is Nothing Then Return

        Dim notes As New StringBuilder()
        notes.Append("CL_EXTEND " & targetId)

        TrySetCenterLineEndpoint(cl, True, leftX, y, notes)
        TrySetCenterLineEndpoint(cl, False, rightX, y, notes)
        SafeDocumentUpdateAll(draft, logger)

        logger?.Log("[KEYPOINT_ADJUST] " & notes.ToString())
    End Sub

    Private Shared Function TrySetCenterLineEndpoint(cl As CenterLine, isStart As Boolean, x As Double, y As Double, notes As StringBuilder) As Boolean
        If cl Is Nothing Then Return False
        Try
            If isStart Then
                CallByName(cl, "SetStartPoint", CallType.Method, x, y, 0.0R)
                notes.Append(" SetStartPoint=(" & F(x) & "," & F(y) & ")")
            Else
                CallByName(cl, "SetEndPoint", CallType.Method, x, y, 0.0R)
                notes.Append(" SetEndPoint=(" & F(x) & "," & F(y) & ")")
            End If
            Return True
        Catch ex As Exception
            notes.Append(" " & If(isStart, "SetStartPoint", "SetEndPoint") & "_FAIL=" & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Sub ReadCenterLineKeyPoint(cl As CenterLine, index As Integer, notes As StringBuilder)
        If cl Is Nothing Then Return
        Try
            Dim x As Double = 0R, y As Double = 0R, z As Double = 0R
            CallByName(cl, "GetKeyPoint", CallType.Method, index, x, y, z)
            notes.Append(" CL.GetKeyPoint(" & index.ToString(CultureInfo.InvariantCulture) & ")=(" & F(x) & "," & F(y) & ")")
        Catch
        End Try
    End Sub

    Private Shared Function TrySetCenterLineKeyPoint(cl As CenterLine, index As Integer, x As Double, y As Double, notes As StringBuilder) As Boolean
        If cl Is Nothing Then Return False
        Try
            CallByName(cl, "SetKeyPoint", CallType.Method, index, x, y, 0.0R)
            notes.Append(" CL.SetKeyPoint(" & index.ToString(CultureInfo.InvariantCulture) & ",(" & F(x) & "," & F(y) & "))")
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Shared Sub TryReanchorCreatedDimension(draft As DraftDocument,
                                                   dimObj As Dimension,
                                                   x1 As Double,
                                                   y1 As Double,
                                                   x2 As Double,
                                                   y2 As Double,
                                                   trackMeters As Double,
                                                   expectedMeters As Double,
                                                   attempt As DftFabricationCreateAttempt,
                                                   logger As AppLogger)
        If dimObj Is Nothing Then Return

        Dim notes As New StringBuilder()
        notes.Append("DIM_REANCHOR")

        For Each profile In BuildReanchorProfiles(x1, y1, x2, y2, expectedMeters)
            notes.Append(" profile=" & profile.Label)
            Try
                dimObj.SetKeyPoint(0, profile.X1, profile.Y1, 0.0R)
                dimObj.SetKeyPoint(1, profile.X2, profile.Y2, 0.0R)
                TrySetTrackDistance(dimObj, trackMeters, notes)
                SafeDocumentUpdateAll(draft, logger)

                Dim value = ReadDimensionValueMeters(dimObj)
                notes.Append(" valor=" & F(value))
                If Math.Abs(value - expectedMeters) <= ValueToleranceMeters Then
                    attempt.Notes = notes.ToString()
                    logger?.Log("[KEYPOINT_ADJUST][OK] " & notes.ToString())
                    Return
                End If
            Catch ex As Exception
                notes.Append(" FAIL=" & ex.Message)
            End Try
        Next

        attempt.Notes = notes.ToString()
        logger?.Log("[KEYPOINT_ADJUST][PARTIAL] " & notes.ToString())
    End Sub

    Private Class DftReanchorProfile
        Public Property Label As String
        Public Property X1 As Double
        Public Property Y1 As Double
        Public Property X2 As Double
        Public Property Y2 As Double
    End Class

    Private Shared Function BuildReanchorProfiles(x1 As Double,
                                                  y1 As Double,
                                                  x2 As Double,
                                                  y2 As Double,
                                                  expectedMeters As Double) As List(Of DftReanchorProfile)
        Dim profiles As New List(Of DftReanchorProfile)()
        profiles.Add(New DftReanchorProfile With {.Label = "plan", .X1 = x1, .Y1 = y1, .X2 = x2, .Y2 = y2})
        profiles.Add(New DftReanchorProfile With {.Label = "vertical_x1", .X1 = x1, .Y1 = y1, .X2 = x1, .Y2 = y1 - expectedMeters})
        profiles.Add(New DftReanchorProfile With {.Label = "vertical_x2", .X1 = x2, .Y1 = y2 + expectedMeters, .X2 = x2, .Y2 = y2})
        profiles.Add(New DftReanchorProfile With {.Label = "swap", .X1 = x2, .Y1 = y2, .X2 = x1, .Y2 = y1})
        Return profiles
    End Function

    Private Shared Sub TrySetTrackDistance(dimObj As Dimension, trackMeters As Double, notes As StringBuilder)
        If dimObj Is Nothing OrElse trackMeters <= 0R Then Return
        Try
            CallByName(dimObj, "TrackDistance", CallType.Let, trackMeters)
            notes.Append(" TrackDistance=" & F(trackMeters))
        Catch ex As Exception
            notes.Append(" TrackDistance_FAIL=" & ex.Message)
        End Try
    End Sub

    Private Shared Function ReadDimensionValueMeters(dimObj As Dimension) As Double
        If dimObj Is Nothing Then Return 0R
        Try
            Return Convert.ToDouble(dimObj.Value, CultureInfo.InvariantCulture)
        Catch
            Return 0R
        End Try
    End Function

    Private Shared Sub SafeDocumentUpdateAll(draft As DraftDocument, logger As AppLogger)
        If draft Is Nothing Then Return
        Try
            CallByName(draft, "UpdateAll", CallType.Method, True)
        Catch ex As Exception
            logger?.Log("[KEYPOINT_ADJUST][UpdateAll] " & ex.Message)
        End Try
    End Sub

    Private Shared Function FindLineByLength(view As DrawingView, targetLength As Double) As DVLine2d
        If view Is Nothing Then Return Nothing
        Dim count As Integer = 0
        Try
            count = CInt(view.DVLines2d.Count)
        Catch
            Return Nothing
        End Try
        For i As Integer = 1 To count
            Try
                Dim ln As DVLine2d = CType(view.DVLines2d.Item(i), DVLine2d)
                Dim length As Double = Convert.ToDouble(CallByName(ln, "Length", CallType.Get), CultureInfo.InvariantCulture)
                If Math.Abs(length - targetLength) <= LengthTolerance Then Return ln
            Catch
            End Try
        Next
        Return Nothing
    End Function

    Private Shared Function FindVerticalSpanPair(view As DrawingView, targetSpan As Double) As Tuple(Of DVLine2d, DVLine2d)
        If view Is Nothing Then Return Nothing
        Dim lines As New List(Of Tuple(Of DVLine2d, Double, Double))()
        Dim count As Integer = 0
        Try
            count = CInt(view.DVLines2d.Count)
        Catch
            Return Nothing
        End Try

        For i As Integer = 1 To count
            Try
                Dim ln As DVLine2d = CType(view.DVLines2d.Item(i), DVLine2d)
                Dim x1 As Double = 0R, y1 As Double = 0R, x2 As Double = 0R, y2 As Double = 0R
                ln.GetStartPoint(x1, y1)
                ln.GetEndPoint(x2, y2)
                If Math.Abs(x2 - x1) > Math.Abs(y2 - y1) Then
                    Dim sy = (y1 + y2) * 0.5R
                    lines.Add(Tuple.Create(ln, sy, Math.Abs(x2 - x1)))
                End If
            Catch
            End Try
        Next

        If lines.Count < 2 Then Return Nothing
        lines = lines.OrderBy(Function(t) t.Item2).ToList()
        Dim bottom = lines.First()
        Dim top = lines.Last()
        Dim span = Math.Abs(top.Item2 - bottom.Item2)
        If Math.Abs(span - targetSpan) > 0.02R Then Return Nothing
        Return Tuple.Create(bottom.Item1, top.Item1)
    End Function

    Private Shared Function FindSheet(draft As DraftDocument, sheetName As String) As Sheet
        If draft Is Nothing Then Return Nothing
        For i As Integer = 1 To CInt(draft.Sheets.Count)
            Dim sh As Sheet = CType(draft.Sheets.Item(i), Sheet)
            If String.Equals(sh.Name, sheetName, StringComparison.OrdinalIgnoreCase) Then Return sh
        Next
        Return Nothing
    End Function

    Private Shared Function FindDrawingView(sheet As Sheet, index As Integer) As DrawingView
        If sheet Is Nothing OrElse index <= 0 Then Return Nothing
        Try
            Return CType(sheet.DrawingViews.Item(index), DrawingView)
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Sub TryReadObjectPoint(obj As Object, ByRef x As Double, ByRef y As Double)
        x = 0R : y = 0R
        If obj Is Nothing Then Return
        Try
            Dim cl As CenterLine = TryCast(obj, CenterLine)
            If cl IsNot Nothing Then
                cl.GetStartPoint(x, y, 0R)
                Return
            End If
        Catch
        End Try
    End Sub

    Private Shared Sub LogCreateAttempt(logger As AppLogger, attempt As DftFabricationCreateAttempt)
        logger?.Log("[CREATE_ATTEMPT] target=" & attempt.TargetId &
                    " sdk=" & attempt.SdkMethod &
                    " view=" & attempt.ViewName &
                    " obj1=" & attempt.Object1Type &
                    " obj2=" & attempt.Object2Type &
                    " coord=" & attempt.CoordinateSystem &
                    " pt1=(" & F(attempt.X1) & "," & F(attempt.Y1) & "," & F(attempt.Z1) & ")" &
                    " pt2=(" & F(attempt.X2) & "," & F(attempt.Y2) & "," & F(attempt.Z2) & ")" &
                    " kp1=" & attempt.KeyPoint1.ToString() &
                    " kp2=" & attempt.KeyPoint2.ToString())
    End Sub

    Private Shared Sub LogCreateValidate(logger As AppLogger, attempt As DftFabricationCreateAttempt)
        logger?.Log("[CREATE_VALIDATE] target=" & attempt.TargetId &
                    " estado=" & attempt.FinalStatus &
                    " relatedCount=" & attempt.RelatedCountAfter.ToString(CultureInfo.InvariantCulture) &
                    " valor=" & F(attempt.ReadValueMeters) &
                    " esperado=" & F(attempt.ExpectedValueMeters) &
                    " delta=" & F(attempt.ValueDeltaMeters) &
                    " track=" & F(attempt.TrackDistanceFinal) &
                    " range=" & attempt.RangeAfter)
    End Sub

    Private Shared Sub WriteExperimentalLog(result As DftFabricationExperimentalResult,
                                            plan As DftFabricationPlanResult,
                                            path As String)
        Dim sb As New StringBuilder()
        sb.AppendLine("[HEADER]")
        sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
        sb.AppendLine("Modo=EXPERIMENTAL_FASE4A")
        sb.AppendLine("ShortCenterLines=True")
        sb.AppendLine("DeleteFailedDimensions=True")
        sb.AppendLine("Dimension60=" & result.Attempts.Any(Function(a) a.TargetId.StartsWith("60_", StringComparison.OrdinalIgnoreCase) AndAlso a.FinalStatus = "CREATED_OK_CONNECTED").ToString())
        sb.AppendLine("Enabled=" & result.Enabled.ToString())
        sb.AppendLine("MaxElements=" & result.MaxElements.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("WorkingCopy=" & result.WorkingCopyPath)
        sb.AppendLine("ElementosCreados=" & result.ElementsCreated.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("SkippedReason=" & If(result.SkippedReason, ""))
        sb.AppendLine("")

        For Each attempt In result.Attempts
            sb.AppendLine("[CREATE_ATTEMPT]")
            sb.AppendLine("Target=" & attempt.TargetId)
            sb.AppendLine("SdkMethod=" & attempt.SdkMethod)
            sb.AppendLine("View=" & attempt.ViewName)
            sb.AppendLine("Object1Type=" & attempt.Object1Type)
            sb.AppendLine("Object2Type=" & attempt.Object2Type)
            sb.AppendLine("CoordinateSystem=" & attempt.CoordinateSystem)
            sb.AppendLine("x1/y1/z1=" & F(attempt.X1) & "/" & F(attempt.Y1) & "/" & F(attempt.Z1))
            sb.AppendLine("x2/y2/z2=" & F(attempt.X2) & "/" & F(attempt.Y2) & "/" & F(attempt.Z2))
            sb.AppendLine("keyPoint1=" & attempt.KeyPoint1.ToString())
            sb.AppendLine("keyPoint2=" & attempt.KeyPoint2.ToString())
            sb.AppendLine("[CREATE_VALIDATE]")
            sb.AppendLine("ReturnedType=" & attempt.ReturnedObjectType)
            sb.AppendLine("GetRelatedCount=" & attempt.RelatedCountAfter.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Range=" & attempt.RangeAfter)
            sb.AppendLine("TrackDistance=" & F(attempt.TrackDistanceFinal))
            sb.AppendLine("ValorLeido=" & F(attempt.ReadValueMeters))
            sb.AppendLine("ValorEsperado=" & F(attempt.ExpectedValueMeters))
            sb.AppendLine("Delta=" & F(attempt.ValueDeltaMeters))
            sb.AppendLine("Estado=" & attempt.FinalStatus)
            If Not String.IsNullOrWhiteSpace(attempt.Notes) Then sb.AppendLine("Notas=" & attempt.Notes)
            sb.AppendLine("")
        Next

        sb.AppendLine("[SUMMARY]")
        sb.AppendLine("OK=" & result.Attempts.Where(Function(a) a.FinalStatus = "CREATED_OK_CONNECTED").Count().ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("SUSPECT=" & result.Attempts.Where(Function(a) a.FinalStatus = "CREATED_FLOATING_SUSPECT").Count().ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("WRONG_VALUE=" & result.Attempts.Where(Function(a) a.FinalStatus = "CREATED_WRONG_VALUE").Count().ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("COM_ERROR=" & result.Attempts.Where(Function(a) a.FinalStatus = "COM_ERROR").Count().ToString(CultureInfo.InvariantCulture))
        For Each comErr In result.ComErrors
            sb.AppendLine("COM_ERR=" & comErr)
        Next

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8)
    End Sub

    Private Shared Function FormatRange(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As String
        Return String.Format(CultureInfo.InvariantCulture,
            "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})", x1, y1, x2, y2)
    End Function

    Private Shared Function F(v As Double) As String
        Return v.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Sub ConnectSolidEdge(ByRef app As Application, ByRef createdByUs As Boolean, logger As AppLogger)
        app = Nothing
        createdByUs = False
        Try
            app = CType(Marshal.GetActiveObject("SolidEdge.Application"), Application)
        Catch
            Dim t = Type.GetTypeFromProgID("SolidEdge.Application")
            If t IsNot Nothing Then
                app = CType(Activator.CreateInstance(t), Application)
                createdByUs = True
            End If
        End Try
        If app IsNot Nothing Then
            Try : app.Visible = True : Catch : End Try
            Try : app.DisplayAlerts = False : Catch : End Try
            logger?.Log("[DFT][EXP] Conectado a Solid Edge.")
        End If
    End Sub

    Private Shared Sub TryReleaseComObject(obj As Object)
        If obj Is Nothing Then Return
        Try
            If Marshal.IsComObject(obj) Then Marshal.ReleaseComObject(obj)
        Catch
        End Try
    End Sub
End Class

Public Class DftFabricationExperimentalSettings
  Public Property Enabled As Boolean = False
  Public Property MaxElements As Integer = 3
  Public Property CreateCenterLines As Boolean = True
  Public Property CreateDimension150BetweenCenterLines As Boolean = True
  Public Property CreateDimension60 As Boolean = False
  Public Property CreateDimension10 As Boolean = False
  Public Property CreateDimension760 As Boolean = False
  Public Property AdjustCenterLineEndpoints As Boolean = True
  Public Property AdjustDimensionKeyPoints As Boolean = True
  Public Property CreateFullCenterLineChain As Boolean = False
  Public Property UseShortCenterLineSegments As Boolean = True
  Public Property DeleteFailedDimensions As Boolean = True
  Public Property UseCleanOutputSuffix As Boolean = True
End Class

Public Class DftFabricationExperimentalResult
  Public Property Enabled As Boolean
  Public Property MaxElements As Integer
  Public Property WorkingCopyPath As String
  Public Property LogPath As String
  Public Property ElementsCreated As Integer
  Public Property SkippedReason As String
  Public Property Attempts As New List(Of DftFabricationCreateAttempt)()
  Public Property ComErrors As New List(Of String)()
End Class

Public Class DftFabricationCreateAttempt
  Public Property TargetId As String
  Public Property SdkMethod As String
  Public Property ViewName As String
  Public Property Object1Type As String
  Public Property Object2Type As String
  Public Property X1 As Double
  Public Property Y1 As Double
  Public Property Z1 As Double
  Public Property X2 As Double
  Public Property Y2 As Double
  Public Property Z2 As Double
  Public Property KeyPoint1 As Boolean
  Public Property KeyPoint2 As Boolean
  Public Property CoordinateSystem As String
  Public Property ExpectedValueMeters As Double
  Public Property ReturnedObjectType As String
  Public Property RelatedCountAfter As Integer
  Public Property RangeAfter As String
  Public Property TrackDistanceFinal As Double
  Public Property ReadValueMeters As Double
  Public Property ValueDeltaMeters As Double
  Public Property FinalStatus As String
  Public Property Notes As String
End Class
