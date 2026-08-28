Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text

''' <summary>
''' Planificador solo lectura de elementos faltantes para acercar DFT 00 → 01.
''' No crea geometría ni cotas.
''' </summary>
Public NotInheritable Class DftFabricationMissingItemsPlanner
    Private Const ValueToleranceMeters As Double = 0.0005R

    Private Sub New()
    End Sub

    Public Shared Function BuildPlan(context As DftFabricationPlanContext) As DftFabricationPlanResult
        Dim result As New DftFabricationPlanResult With {
            .DftPath00 = If(context?.DftPath00, String.Empty),
            .DftPath01 = If(context?.DftPath01, String.Empty),
            .SheetName = If(context?.SheetName, String.Empty)
        }
        If context Is Nothing Then Return result

        Dim priority As Integer = 1

        ' F — TextBox: no crear si ya existe en 00
        If context.BridaNoteExistsIn00 Then
            result.Candidates.Add(New DftMissingItemCandidate With {
                .Id = "F1",
                .Category = DftMissingItemCategory.TextBox,
                .ExpectedValueMm = 0R,
                .ExpectedValueText = "Brida EMPALMAR",
                .ViewIndex = 0,
                .ViewName = context.SheetName,
                .SdkMethodProbable = "TextBoxes.Add (NO aplicar)",
                .Priority = 0,
                .Risk = "BAJO",
                .Confidence = "ALTA",
                .Status = DftMissingItemStatus.NoAutomatic,
                .RecommendedMode = "no automatico",
                .Notes = "La nota ya existe en 00 y en 01; no duplicar."
            })
        End If

        ' D — CenterLines faltantes en 00
        Dim centerLinesAdded = Math.Max(0, context.CenterLines01Count - context.CenterLines00Count)
        For i As Integer = 1 To centerLinesAdded
            Dim clIndex = i
            Dim cl = If(context.CenterLines01 IsNot Nothing AndAlso clIndex <= context.CenterLines01.Count,
                        context.CenterLines01(clIndex - 1),
                        Nothing)
            Dim clIdText = If(cl Is Nothing, clIndex.ToString(CultureInfo.InvariantCulture), cl.Index.ToString(CultureInfo.InvariantCulture))
            Dim usedByDim = context.AddedDimensions.Any(Function(d) d.UsesCenterLine AndAlso
                d.RelatedObjects.Any(Function(r) String.Equals(r.TypeName, "CenterLine", StringComparison.OrdinalIgnoreCase) AndAlso
                    String.Equals(r.IdText, clIdText, StringComparison.OrdinalIgnoreCase)))
            result.Candidates.Add(New DftMissingItemCandidate With {
                .Id = "D" & i.ToString(CultureInfo.InvariantCulture),
                .Category = DftMissingItemCategory.CenterLine,
                .ExpectedValueMm = 0R,
                .ExpectedValueText = If(cl Is Nothing, "CenterLine", "CL#" & cl.Index.ToString(CultureInfo.InvariantCulture)),
                .ViewIndex = 0,
                .ViewName = context.SheetName,
                .GeometryOrigin = FormatSegment(cl),
                .GeometryDestination = String.Empty,
                .SdkMethodProbable = InferCenterLineSdkMethod(cl),
                .ExpectedRelatedObjects = "CenterLine",
                .ExpectedRange = If(cl Is Nothing, String.Empty, cl.RangeText),
                .RequiresCenterLine = False,
                .RequiresBoltHoleCircle = False,
                .RequiresDvCircle = False,
                .RequiresDvLine = False,
                .RequiresTextBox = False,
                .Priority = priority,
                .Risk = If(usedByDim, "MEDIO", "BAJO"),
                .Confidence = If(usedByDim, "ALTA", "MEDIA"),
                .Status = DftMissingItemStatus.Ready,
                .RecommendedMode = "experimental",
                .Notes = If(usedByDim, "Usada como related object de cotas 60/150 en 01.", "CenterLine auxiliar en 01.")
            })
            priority += 1
        Next

        ' E — BoltHoleCircle
        If context.BoltHoleCircles01Count > context.BoltHoleCircles00Count Then
            Dim bhc = If(context.BoltHoleCircles01 IsNot Nothing AndAlso context.BoltHoleCircles01.Count > 0,
                         context.BoltHoleCircles01(0),
                         Nothing)
            result.Candidates.Add(New DftMissingItemCandidate With {
                .Id = "E1",
                .Category = DftMissingItemCategory.BoltHoleCircle,
                .ExpectedValueMm = If(bhc Is Nothing, 580R, bhc.DiameterMm),
                .ExpectedValueText = "Ø580",
                .ViewIndex = 1,
                .ViewName = InferViewName(context, 1),
                .GeometryOrigin = If(bhc Is Nothing, String.Empty, "centro=(" & bhc.CenterX.ToString("0.######", CultureInfo.InvariantCulture) & "," & bhc.CenterY.ToString("0.######", CultureInfo.InvariantCulture) & ") radio=" & bhc.RadiusMeters.ToString("0.######", CultureInfo.InvariantCulture)),
                .SdkMethodProbable = "BoltHoleCircles.AddBoltHoleCircleByCenterAndRadius (PENDIENTE_SDK firma)",
                .ExpectedRelatedObjects = "BoltHoleCircle",
                .ExpectedRange = If(bhc Is Nothing, String.Empty, bhc.RangeText),
                .RequiresBoltHoleCircle = True,
                .Priority = priority,
                .Risk = "ALTO",
                .Confidence = "MEDIA",
                .Status = DftMissingItemStatus.NeedBoltHoleCircle,
                .RecommendedMode = "pendiente SDK",
                .Notes = "Prerequisito de cota Ø580 en 01."
            })
            priority += 1
        End If

        ' A/B/C — cotas añadidas en 01
        For Each dimAdded In context.AddedDimensions
            Dim viewIndex = InferViewIndexForDimension(dimAdded, context)
            Dim category = ClassifyDimensionCategory(dimAdded)
            Dim status = ClassifyDimensionStatus(dimAdded, context)
            Dim candidate As New DftMissingItemCandidate With {
                .Id = "P" & priority.ToString(CultureInfo.InvariantCulture),
                .Category = category,
                .ExpectedValueMm = dimAdded.ValueMeters * 1000.0R,
                .ExpectedValueText = FormatValueText(dimAdded),
                .ViewIndex = viewIndex,
                .ViewName = InferViewName(context, viewIndex),
                .GeometryOrigin = DescribeRelated(dimAdded, 0),
                .GeometryDestination = DescribeRelated(dimAdded, 1),
                .SdkMethodProbable = InferDimensionSdkMethod(dimAdded),
                .ExpectedRelatedObjects = String.Join(";", dimAdded.RelatedObjects.Select(Function(r) r.TypeName & "#" & r.IdText)),
                .ExpectedRange = dimAdded.RangeText,
                .ExpectedTrackDistance = dimAdded.TrackDistance,
                .RequiresCenterLine = dimAdded.UsesCenterLine,
                .RequiresBoltHoleCircle = dimAdded.UsesBoltHoleCircle,
                .RequiresDvCircle = dimAdded.UsesDvCircle,
                .RequiresDvLine = dimAdded.UsesDvLine OrElse dimAdded.RelatedObjects.Any(Function(r) String.Equals(r.TypeName, "Reference", StringComparison.OrdinalIgnoreCase)),
                .RequiresTextBox = False,
                .Priority = priority,
                .Risk = InferRisk(dimAdded),
                .Confidence = InferConfidence(dimAdded),
                .Status = status,
                .RecommendedMode = InferRecommendedMode(status),
                .SourceDimensionIndex01 = dimAdded.Index,
                .Notes = String.Empty
            }
            candidate.RelatedAnchors.AddRange(dimAdded.RelatedObjects)
            result.Candidates.Add(candidate)
            priority += 1
        Next

        ' Cotas sospechosas en 00
        For Each suspicious In context.SuspiciousDimensions00
            result.SuspiciousItems.Add(New DftSuspiciousItemCandidate With {
                .Id = "S" & suspicious.Index.ToString(CultureInfo.InvariantCulture),
                .ValueText = FormatValueText(suspicious),
                .ViewIndex = InferViewIndexForDimension(suspicious, context),
                .RelatedObjects = String.Join(";", suspicious.RelatedObjects.Select(Function(r) r.ToShortText())),
                .Explanation = If(Math.Abs(suspicious.ValueMeters - 0.00391147459779459R) < 0.0001R,
                                  "Cota residual ~3,91 mm entre DVLine2d muy proximos en vista inferior.",
                                  "No tiene equivalente claro en 01."),
                .Recommendation = If(Math.Abs(suspicious.ValueMeters - 0.00391147459779459R) < 0.0001R,
                                     "eliminar en fase futura",
                                     "pendiente de decision del usuario")
            })
        Next

        result.Summary.TotalCandidates = result.Candidates.Count
        result.Summary.CenterLineItems = result.Candidates.Where(Function(c) c.Category = DftMissingItemCategory.CenterLine).Count()
        result.Summary.BoltHoleCircleItems = result.Candidates.Where(Function(c) c.Category = DftMissingItemCategory.BoltHoleCircle).Count()
        result.Summary.DimensionItems = result.Candidates.Where(Function(c) c.Category = DftMissingItemCategory.LinearSimple OrElse
                                                                            c.Category = DftMissingItemCategory.LinearBetweenCenterLines OrElse
                                                                            c.Category = DftMissingItemCategory.Diameter).Count()
        result.Summary.ReadyCount = result.Candidates.Where(Function(c) c.Status = DftMissingItemStatus.Ready).Count()
        result.Summary.ExperimentalCount = result.Candidates.Where(Function(c) c.RecommendedMode = "experimental").Count()
        result.Summary.SuspiciousIn00 = result.SuspiciousItems.Count
        Return result
    End Function

    Public Shared Function WritePlanLog(result As DftFabricationPlanResult, outputFilePath As String) As String
        If result Is Nothing Then Return String.Empty
        If String.IsNullOrWhiteSpace(outputFilePath) Then Return String.Empty

        Dim sb As New StringBuilder()
        sb.AppendLine("[HEADER]")
        sb.AppendLine("Fecha=" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
        sb.AppendLine("Modo=SOLO_LECTURA_PLANIFICADOR")
        sb.AppendLine("DFT 00=" & result.DftPath00)
        sb.AppendLine("DFT 01=" & result.DftPath01)
        sb.AppendLine("Hoja=" & result.SheetName)
        sb.AppendLine("")

        sb.AppendLine("[PLAN_SUMMARY]")
        sb.AppendLine("Total candidatos=" & result.Summary.TotalCandidates.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("CenterLines=" & result.Summary.CenterLineItems.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("BoltHoleCircles=" & result.Summary.BoltHoleCircleItems.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Cotas=" & result.Summary.DimensionItems.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Estado READY=" & result.Summary.ReadyCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Modo experimental recomendado=" & result.Summary.ExperimentalCount.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("Sospechosas en 00=" & result.Summary.SuspiciousIn00.ToString(CultureInfo.InvariantCulture))
        sb.AppendLine("")

        sb.AppendLine("[CANDIDATES_BY_CATEGORY]")
        For Each group In result.Candidates.GroupBy(Function(c) c.Category).OrderBy(Function(g) CategoryOrder(g.Key))
            sb.AppendLine("Categoria=" & CategoryLabel(group.Key) & " count=" & group.Count().ToString(CultureInfo.InvariantCulture))
            For Each c In group.OrderBy(Function(x) x.Priority)
                AppendCandidateBlock(sb, c)
            Next
            sb.AppendLine("")
        Next

        sb.AppendLine("[EXPERIMENTAL_PHASE3_SHORTLIST]")
        Dim shortlist = result.Candidates.
            Where(Function(c) c.RecommendedMode = "experimental" AndAlso c.Status <> DftMissingItemStatus.NoAutomatic).
            OrderBy(Function(c) c.Priority).
            Take(3)
        For Each c In shortlist
            sb.AppendLine("ID=" & c.Id &
                          " categoria=" & CategoryLabel(c.Category) &
                          " valor=" & c.ExpectedValueText &
                          " vista=" & c.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                          " sdk=" & c.SdkMethodProbable &
                          " estado=" & c.Status.ToString())
        Next
        If Not shortlist.Any() Then sb.AppendLine("(ninguno)")
        sb.AppendLine("")

        sb.AppendLine("[SUSPICIOUS_IN_00]")
        If result.SuspiciousItems.Count = 0 Then
            sb.AppendLine("(ninguna)")
        Else
            For Each s In result.SuspiciousItems
                sb.AppendLine("ID=" & s.Id & " valor=" & s.ValueText & " vista=" & s.ViewIndex.ToString(CultureInfo.InvariantCulture))
                sb.AppendLine("  explicacion=" & s.Explanation)
                sb.AppendLine("  recomendacion=" & s.Recommendation)
                sb.AppendLine("  related=" & s.RelatedObjects)
            Next
        End If
        sb.AppendLine("")

        sb.AppendLine("[MISSING_ITEMS_PLAN]")
        For Each c In result.Candidates.Where(Function(x) x.Priority > 0).OrderBy(Function(x) x.Priority)
            sb.AppendLine("ID=" & c.Id &
                          " categoria=" & CategoryLabel(c.Category) &
                          " valor=" & c.ExpectedValueText &
                          " vista=" & c.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                          " origen=" & c.GeometryOrigin &
                          " destino=" & c.GeometryDestination &
                          " sdk=" & c.SdkMethodProbable &
                          " related=" & c.ExpectedRelatedObjects &
                          " range=" & c.ExpectedRange &
                          " track=" & c.ExpectedTrackDistance.ToString("0.######", CultureInfo.InvariantCulture) &
                          " prioridad=" & c.Priority.ToString(CultureInfo.InvariantCulture) &
                          " riesgo=" & c.Risk &
                          " confianza=" & c.Confidence &
                          " estado=" & c.Status.ToString() &
                          " modo=" & c.RecommendedMode &
                          " deps=" & FormatDependencies(c))
            If Not String.IsNullOrWhiteSpace(c.Notes) Then sb.AppendLine("  notas=" & c.Notes)
        Next

        Dim dir = Path.GetDirectoryName(outputFilePath)
        If Not String.IsNullOrWhiteSpace(dir) AndAlso Not Directory.Exists(dir) Then Directory.CreateDirectory(dir)
        File.WriteAllText(outputFilePath, sb.ToString(), Encoding.UTF8)
        Return outputFilePath
    End Function

    Public Shared Sub AppendPlanSection(sb As StringBuilder, result As DftFabricationPlanResult)
        If sb Is Nothing OrElse result Is Nothing Then Return
        sb.AppendLine("[MISSING_ITEMS_PLAN]")
        For Each c In result.Candidates.Where(Function(x) x.Priority > 0).OrderBy(Function(x) x.Priority)
            sb.AppendLine("ID=" & c.Id &
                          " categoria=" & CategoryLabel(c.Category) &
                          " valor=" & c.ExpectedValueText &
                          " vista=" & c.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                          " sdk=" & c.SdkMethodProbable &
                          " estado=" & c.Status.ToString() &
                          " prioridad=" & c.Priority.ToString(CultureInfo.InvariantCulture) &
                          " riesgo=" & c.Risk &
                          " confianza=" & c.Confidence &
                          " modo=" & c.RecommendedMode &
                          " deps=" & FormatDependencies(c))
        Next
        sb.AppendLine("")
    End Sub

    Private Shared Sub AppendCandidateBlock(sb As StringBuilder, c As DftMissingItemCandidate)
        sb.AppendLine("  [ITEM] id=" & c.Id &
                      " prioridad=" & c.Priority.ToString(CultureInfo.InvariantCulture) &
                      " valor=" & c.ExpectedValueText &
                      " vista=" & c.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                      " (" & c.ViewName & ")")
        sb.AppendLine("    estado=" & c.Status.ToString() &
                      " riesgo=" & c.Risk &
                      " confianza=" & c.Confidence &
                      " modo=" & c.RecommendedMode)
        sb.AppendLine("    sdk=" & c.SdkMethodProbable)
        sb.AppendLine("    origen=" & c.GeometryOrigin & " destino=" & c.GeometryDestination)
        sb.AppendLine("    related=" & c.ExpectedRelatedObjects)
        sb.AppendLine("    range=" & c.ExpectedRange & " track=" & c.ExpectedTrackDistance.ToString("0.######", CultureInfo.InvariantCulture))
        If Not String.IsNullOrWhiteSpace(c.Notes) Then sb.AppendLine("    notas=" & c.Notes)
    End Sub

    Private Shared Function ClassifyDimensionCategory(d As DftFabricationDimensionInfo) As DftMissingItemCategory
        If d.UsesBoltHoleCircle OrElse IsDiameterType(d.TypeCode) Then Return DftMissingItemCategory.Diameter
        If d.UsesCenterLine Then Return DftMissingItemCategory.LinearBetweenCenterLines
        Return DftMissingItemCategory.LinearSimple
    End Function

    Private Shared Function ClassifyDimensionStatus(d As DftFabricationDimensionInfo, ctx As DftFabricationPlanContext) As DftMissingItemStatus
        If d.UsesBoltHoleCircle AndAlso ctx.BoltHoleCircles00Count <= 0 Then Return DftMissingItemStatus.NeedBoltHoleCircle
        If d.UsesCenterLine AndAlso ctx.CenterLines00Count <= 0 Then Return DftMissingItemStatus.NeedCenterLine
        If d.UsesCenterLine AndAlso ctx.CenterLines00Count > 0 Then Return DftMissingItemStatus.Ready
        If HasUsableReferenceGeometry(d) Then Return DftMissingItemStatus.Ready
        If Not d.UsesDvLine AndAlso Not d.UsesDvCircle AndAlso Not d.UsesCenterLine AndAlso Not d.UsesBoltHoleCircle Then
            Return DftMissingItemStatus.Ambiguous
        End If
        If d.PrimaryViewIndex <= 0 AndAlso InferViewIndexForDimension(d, ctx) <= 0 Then Return DftMissingItemStatus.Ambiguous
        Return DftMissingItemStatus.Ready
    End Function

    Private Shared Function HasUsableReferenceGeometry(d As DftFabricationDimensionInfo) As Boolean
        If d Is Nothing OrElse d.RelatedObjects Is Nothing Then Return False
        Return d.RelatedObjects.Any(Function(r) r IsNot Nothing AndAlso
            (String.Equals(r.TypeName, "Reference", StringComparison.OrdinalIgnoreCase) OrElse
             r.TypeName.IndexOf("DVLine", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
             r.TypeName.IndexOf("DVCircle", StringComparison.OrdinalIgnoreCase) >= 0) AndAlso
            (Math.Abs(r.X) > 0.000001R OrElse Math.Abs(r.Y) > 0.000001R))
    End Function

    Private Shared Function InferViewIndexForDimension(d As DftFabricationDimensionInfo, ctx As DftFabricationPlanContext) As Integer
        If d Is Nothing Then Return 0
        If d.PrimaryViewIndex > 0 Then Return d.PrimaryViewIndex

        Dim probeX As Double = 0R
        Dim probeY As Double = 0R
        Dim hasProbe = False
        For Each r In d.RelatedObjects
            If r Is Nothing Then Continue For
            If Math.Abs(r.X) > 0.000001R OrElse Math.Abs(r.Y) > 0.000001R Then
                probeX = r.X
                probeY = r.Y
                hasProbe = True
                Exit For
            End If
        Next
        If Not hasProbe AndAlso Not String.IsNullOrWhiteSpace(d.RangeText) Then
            TryParseRangeCenter(d.RangeText, probeX, probeY)
            hasProbe = True
        End If
        If Not hasProbe OrElse ctx.Views01 Is Nothing Then Return 0

        For Each v In ctx.Views01
            If ViewRangeContains(v.RangeText, probeX, probeY) Then Return v.Index
        Next
        Return 0
    End Function

    Private Shared Function ViewRangeContains(rangeText As String, x As Double, y As Double) As Boolean
        If String.IsNullOrWhiteSpace(rangeText) Then Return False
        Dim x1 As Double, y1 As Double, x2 As Double, y2 As Double
        If Not TryParseRange(rangeText, x1, y1, x2, y2) Then Return False
        Dim minX = Math.Min(x1, x2) - 0.001R
        Dim maxX = Math.Max(x1, x2) + 0.001R
        Dim minY = Math.Min(y1, y2) - 0.001R
        Dim maxY = Math.Max(y1, y2) + 0.001R
        Return x >= minX AndAlso x <= maxX AndAlso y >= minY AndAlso y <= maxY
    End Function

    Private Shared Function TryParseRange(rangeText As String, ByRef x1 As Double, ByRef y1 As Double, ByRef x2 As Double, ByRef y2 As Double) As Boolean
        x1 = 0R : y1 = 0R : x2 = 0R : y2 = 0R
        If String.IsNullOrWhiteSpace(rangeText) Then Return False
        Dim trimmed = rangeText.Trim()
        If Not trimmed.StartsWith("(", StringComparison.Ordinal) OrElse trimmed.IndexOf(")-(", StringComparison.Ordinal) < 0 Then Return False
        Dim mid = trimmed.IndexOf(")-(", StringComparison.Ordinal)
        Dim p1 = trimmed.Substring(1, mid - 1)
        Dim p2 = trimmed.Substring(mid + 3).TrimEnd(")"c)
        Dim s1 = p1.Split(","c)
        Dim s2 = p2.Split(","c)
        If s1.Length < 2 OrElse s2.Length < 2 Then Return False
        Return Double.TryParse(s1(0), NumberStyles.Float, CultureInfo.InvariantCulture, x1) AndAlso
               Double.TryParse(s1(1), NumberStyles.Float, CultureInfo.InvariantCulture, y1) AndAlso
               Double.TryParse(s2(0), NumberStyles.Float, CultureInfo.InvariantCulture, x2) AndAlso
               Double.TryParse(s2(1), NumberStyles.Float, CultureInfo.InvariantCulture, y2)
    End Function

    Private Shared Sub TryParseRangeCenter(rangeText As String, ByRef cx As Double, ByRef cy As Double)
        Dim x1 As Double, y1 As Double, x2 As Double, y2 As Double
        If TryParseRange(rangeText, x1, y1, x2, y2) Then
            cx = (x1 + x2) * 0.5R
            cy = (y1 + y2) * 0.5R
        End If
    End Sub

    Private Shared Function InferViewName(ctx As DftFabricationPlanContext, viewIndex As Integer) As String
        If ctx?.Views01 Is Nothing OrElse viewIndex <= 0 Then Return If(ctx?.SheetName, String.Empty)
        Dim v = ctx.Views01.FirstOrDefault(Function(x) x.Index = viewIndex)
        Return If(v Is Nothing, "Vista" & viewIndex.ToString(CultureInfo.InvariantCulture), v.Name)
    End Function

    Private Shared Function InferDimensionSdkMethod(d As DftFabricationDimensionInfo) As String
        If d.UsesBoltHoleCircle Then Return "Dimensions.AddCircularDiameter sobre BoltHoleCircle"
        If IsDiameterType(d.TypeCode) Then Return "Dimensions.AddCircularDiameter o AddRadialDiameter"
        If d.UsesCenterLine Then Return "Dimensions.AddDistanceBetweenObjects (CenterLine, CenterLine|Reference)"
        Return "Dimensions.AddDistanceBetweenObjects"
    End Function

    Private Shared Function InferCenterLineSdkMethod(cl As DftFabricationCenterLineInfo) As String
        If cl Is Nothing Then Return "CenterLines.AddBetweenTwoLines o AddByStartEnd (PENDIENTE_SDK)"
        Dim orientation = ClassifySegmentOrientation(cl.StartX, cl.StartY, cl.EndX, cl.EndY)
        If String.Equals(orientation, "Horizontal", StringComparison.OrdinalIgnoreCase) Then
            Return "CenterLines.AddBetweenTwoLines / AddByStartEnd"
        End If
        If String.Equals(orientation, "Vertical", StringComparison.OrdinalIgnoreCase) Then
            Return "CenterLines.Add / AddByStartEnd"
        End If
        Return "CenterLines.AddByStartEnd (PENDIENTE_SDK orientacion)"
    End Function

    Private Shared Function ClassifySegmentOrientation(x1 As Double, y1 As Double, x2 As Double, y2 As Double) As String
        If Math.Abs(y2 - y1) <= Math.Abs(x2 - x1) * 0.05R Then Return "Horizontal"
        If Math.Abs(x2 - x1) <= Math.Abs(y2 - y1) * 0.05R Then Return "Vertical"
        Return "Inclined"
    End Function

    Private Shared Function InferRisk(d As DftFabricationDimensionInfo) As String
        If d.UsesBoltHoleCircle Then Return "ALTO"
        If d.UsesCenterLine Then Return "MEDIO"
        If Math.Abs(d.ValueMeters - 0.01R) < 0.002R Then Return "MEDIO"
        Return "BAJO"
    End Function

    Private Shared Function InferConfidence(d As DftFabricationDimensionInfo) As String
        If d.UsesCenterLine OrElse d.UsesBoltHoleCircle Then Return "ALTA"
        If d.UsesDvLine OrElse d.UsesDvCircle Then Return "MEDIA"
        Return "BAJA"
    End Function

    Private Shared Function InferRecommendedMode(status As DftMissingItemStatus) As String
        Select Case status
            Case DftMissingItemStatus.NeedBoltHoleCircle, DftMissingItemStatus.PendienteSdk
                Return "pendiente SDK"
            Case DftMissingItemStatus.NeedCenterLine
                Return "NEED_CENTERLINE"
            Case DftMissingItemStatus.NoAutomatic
                Return "no automatico"
            Case DftMissingItemStatus.Ambiguous
                Return "revision manual"
            Case Else
                Return "experimental"
        End Select
    End Function

    Private Shared Function IsDiameterType(typeCode As String) As Boolean
        Return typeCode = "4" OrElse typeCode = "5"
    End Function

    Private Shared Function FormatValueText(d As DftFabricationDimensionInfo) As String
        If d Is Nothing Then Return String.Empty
        Dim mm = d.ValueMeters * 1000.0R
        If IsDiameterType(d.TypeCode) Then Return "Ø" & mm.ToString("0.##", CultureInfo.InvariantCulture)
        Return mm.ToString("0.##", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function DescribeRelated(d As DftFabricationDimensionInfo, index As Integer) As String
        If d Is Nothing OrElse d.RelatedObjects Is Nothing OrElse d.RelatedObjects.Count <= index Then Return String.Empty
        Return d.RelatedObjects(index).ToShortText()
    End Function

    Private Shared Function FormatSegment(cl As DftFabricationCenterLineInfo) As String
        If cl Is Nothing Then Return String.Empty
        Return String.Format(CultureInfo.InvariantCulture,
            "({0:0.######},{1:0.######})-({2:0.######},{3:0.######})",
            cl.StartX, cl.StartY, cl.EndX, cl.EndY)
    End Function

    Private Shared Function FormatDependencies(c As DftMissingItemCandidate) As String
        Dim deps As New List(Of String)()
        If c.RequiresCenterLine Then deps.Add("CenterLine")
        If c.RequiresBoltHoleCircle Then deps.Add("BoltHoleCircle")
        If c.RequiresDvCircle Then deps.Add("DVCircle2d")
        If c.RequiresDvLine Then deps.Add("DVLine2d")
        If c.RequiresTextBox Then deps.Add("TextBox")
        Return String.Join(",", deps)
    End Function

    Private Shared Function CategoryLabel(category As DftMissingItemCategory) As String
        Select Case category
            Case DftMissingItemCategory.LinearSimple : Return "A.LinearSimple"
            Case DftMissingItemCategory.LinearBetweenCenterLines : Return "B.LinearCenterLines"
            Case DftMissingItemCategory.Diameter : Return "C.Diameter"
            Case DftMissingItemCategory.CenterLine : Return "D.CenterLine"
            Case DftMissingItemCategory.BoltHoleCircle : Return "E.BoltHoleCircle"
            Case DftMissingItemCategory.TextBox : Return "F.TextBox"
            Case Else : Return category.ToString()
        End Select
    End Function

    Private Shared Function CategoryOrder(category As DftMissingItemCategory) As Integer
        Select Case category
            Case DftMissingItemCategory.CenterLine : Return 1
            Case DftMissingItemCategory.BoltHoleCircle : Return 2
            Case DftMissingItemCategory.LinearBetweenCenterLines : Return 3
            Case DftMissingItemCategory.Diameter : Return 4
            Case DftMissingItemCategory.LinearSimple : Return 5
            Case DftMissingItemCategory.TextBox : Return 6
            Case Else : Return 99
        End Select
    End Function
End Class

Public Enum DftMissingItemCategory
    LinearSimple
    LinearBetweenCenterLines
    Diameter
    CenterLine
    BoltHoleCircle
    TextBox
End Enum

Public Enum DftMissingItemStatus
    Ready
    NeedCenterLine
    NeedBoltHoleCircle
    PendienteSdk
    Ambiguous
    NoAutomatic
End Enum

Public Class DftFabricationPlanContext
    Public Property DftPath00 As String
    Public Property DftPath01 As String
    Public Property SheetName As String
    Public Property CenterLines00Count As Integer
    Public Property CenterLines01Count As Integer
    Public Property BoltHoleCircles00Count As Integer
    Public Property BoltHoleCircles01Count As Integer
    Public Property BridaNoteExistsIn00 As Boolean
    Public Property Views01 As New List(Of DftFabricationViewInfo)()
    Public Property CenterLines01 As New List(Of DftFabricationCenterLineInfo)()
    Public Property BoltHoleCircles01 As New List(Of DftFabricationBoltHoleCircleInfo)()
    Public Property AddedDimensions As New List(Of DftFabricationDimensionInfo)()
    Public Property SuspiciousDimensions00 As New List(Of DftFabricationDimensionInfo)()
End Class

Public Class DftFabricationPlanResult
    Public Property DftPath00 As String
    Public Property DftPath01 As String
    Public Property SheetName As String
    Public Property Candidates As New List(Of DftMissingItemCandidate)()
    Public Property SuspiciousItems As New List(Of DftSuspiciousItemCandidate)()
    Public Property Summary As New DftFabricationPlanSummary()
End Class

Public Class DftFabricationPlanSummary
    Public Property TotalCandidates As Integer
    Public Property CenterLineItems As Integer
    Public Property BoltHoleCircleItems As Integer
    Public Property DimensionItems As Integer
    Public Property ReadyCount As Integer
    Public Property ExperimentalCount As Integer
    Public Property SuspiciousIn00 As Integer
End Class

Public Class DftMissingItemCandidate
    Public Property Id As String
    Public Property Category As DftMissingItemCategory
    Public Property ExpectedValueMm As Double
    Public Property ExpectedValueText As String
    Public Property ViewIndex As Integer
    Public Property ViewName As String
    Public Property GeometryOrigin As String
    Public Property GeometryDestination As String
    Public Property SdkMethodProbable As String
    Public Property ExpectedRelatedObjects As String
    Public Property ExpectedRange As String
    Public Property ExpectedTrackDistance As Double
    Public Property RequiresCenterLine As Boolean
    Public Property RequiresBoltHoleCircle As Boolean
    Public Property RequiresDvCircle As Boolean
    Public Property RequiresDvLine As Boolean
    Public Property RequiresTextBox As Boolean
    Public Property Priority As Integer
    Public Property Risk As String
    Public Property Confidence As String
    Public Property Status As DftMissingItemStatus
    Public Property RecommendedMode As String
    Public Property SourceDimensionIndex01 As Integer
    Public Property Notes As String
    Public Property RelatedAnchors As New List(Of DftFabricationRelatedInfo)()
End Class

Public Class DftSuspiciousItemCandidate
    Public Property Id As String
    Public Property ValueText As String
    Public Property ViewIndex As Integer
    Public Property RelatedObjects As String
    Public Property Explanation As String
    Public Property Recommendation As String
End Class

Public Class DftFabricationViewInfo
    Public Property Index As Integer
    Public Property Name As String
    Public Property RangeText As String
    Public Property ScaleFactor As Double
End Class

Public Class DftFabricationCenterLineInfo
    Public Property Index As Integer
    Public Property StartX As Double
    Public Property StartY As Double
    Public Property EndX As Double
    Public Property EndY As Double
    Public Property RangeText As String
    Public Property KeyPointCount As Integer
End Class

Public Class DftFabricationBoltHoleCircleInfo
    Public Property Index As Integer
    Public Property CenterX As Double
    Public Property CenterY As Double
    Public Property RadiusMeters As Double
    Public Property DiameterMm As Double
    Public Property RangeText As String
End Class

Public Class DftFabricationDimensionInfo
    Public Property Index As Integer
    Public Property TypeCode As String
    Public Property ValueMeters As Double
    Public Property RangeText As String
    Public Property TrackDistance As Double
    Public Property PrimaryViewIndex As Integer
    Public Property UsesCenterLine As Boolean
    Public Property UsesBoltHoleCircle As Boolean
    Public Property UsesDvLine As Boolean
    Public Property UsesDvCircle As Boolean
    Public Property RelatedObjects As New List(Of DftFabricationRelatedInfo)()
End Class

Public Class DftFabricationRelatedInfo
    Public Property TypeName As String
    Public Property IdText As String
    Public Property KeyPoint As Boolean
    Public Property X As Double
    Public Property Y As Double
    Public Property Z As Double

    Public Function ToShortText() As String
        Return TypeName & "#" & IdText & " kp=" & KeyPoint.ToString() &
               " (" & X.ToString("0.######", CultureInfo.InvariantCulture) & "," &
               Y.ToString("0.######", CultureInfo.InvariantCulture) & ")"
    End Function
End Class
