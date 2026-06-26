Option Strict Off

Imports System
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text

Namespace SdkMethodTests

    Public NotInheritable Class SdkDimensionMethodTestReportWriter
        Private Sub New()
        End Sub

        Public Shared Sub WriteDocumentArtifacts(result As SdkDimensionDocumentRunResult, outputFolder As String)
            If result Is Nothing Then Return
            If String.IsNullOrWhiteSpace(outputFolder) Then Return
            Directory.CreateDirectory(outputFolder)

            Dim sourceName As String = If(Not String.IsNullOrWhiteSpace(result.DftOriginal), result.DftOriginal, result.DftCopy)
            Dim txtPath As String = MasterOutputPathService.BuildTextLogPath(sourceName)
            Dim csvPath As String = MasterOutputPathService.BuildCsvPath(sourceName)

            Dim txt As New StringBuilder()
            txt.AppendLine("## Resumen DFT")
            txt.AppendLine("OutputFolder=" & MasterOutputPathService.GetSessionFolder())
            txt.AppendLine("Original=" & result.DftOriginal)
            txt.AppendLine("Copia=" & result.DftCopy)
            txt.AppendLine("Procesado=" & result.Processed.ToString())
            txt.AppendLine("Guardado=" & result.Saved.ToString())
            txt.AppendLine("Views=" & result.ViewCount.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("ViewsExcluded=" & result.ViewsExcluded.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("RectanglesDetected=" & result.RectanglesDetected.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("DimensionsCreated=" & result.DimensionsCreated.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("DimensionsConnected=" & result.DimensionsConnected.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("DimensionsVisible=" & result.DimensionsVisible.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("DimensionsFloating=" & result.DimensionsFloating.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("DimensionsCreatedButValueMismatch=" & result.DimensionsCreatedButValueMismatch.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("DimensionsValueOkAfterScale=" & result.DimensionsValueOkAfterScale.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("TrialFailures=" & result.TrialFailures.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("ComErrors=" & result.ComErrors.ToString(CultureInfo.InvariantCulture))
            txt.AppendLine("COORDINATE_UNITS=meters (Solid Edge sheet/model/TrackDistance)")
            txt.AppendLine("TRACK_STACK_MODE=" & SdkDimensionPostPlacementHelper.TrackStackMode)
            txt.AppendLine("")
            txt.AppendLine("## Vistas")
            For Each view In result.Views
                txt.AppendLine(String.Format(CultureInfo.InvariantCulture,
                                             "index={0} name={1} type={2} dimensionable={3} scale={4} rawBbox={5} sheetBbox={6} conversion={7}",
                                             view.ViewIndex,
                                             view.ViewName,
                                             view.ViewType,
                                             view.IsDimensionable.ToString(),
                                             Fmt(view.ScaleFactor),
                                             FormatBBox(view.RawBBoxMinX, view.RawBBoxMinY, view.RawBBoxMaxX, view.RawBBoxMaxY),
                                             FormatBBox(view.SheetBBoxMinX, view.SheetBBoxMinY, view.SheetBBoxMaxX, view.SheetBBoxMaxY),
                                             If(view.ConversionStatus, "")))
            Next
            txt.AppendLine("")
            txt.AppendLine("## Notas")
            For Each note In result.SummaryNotes
                txt.AppendLine(note)
            Next
            txt.AppendLine("")
            txt.AppendLine("## Trials")
            For Each trial In result.Trials
                txt.AppendLine(String.Format(CultureInfo.InvariantCulture,
                                             "{0} | {1} | {2} | created={3} connected={4} visible={5} value={6} expectedSheet={7} expectedModel={8} ratio={9} delta={10} rawPointUsed=({11},{12}) sheetPointUsed=({13},{14}) transformSource={15} transformStatus={16} placementStatus={17} postPlace={18} trackStack={19} lane={20} side={21} track={22} valueMode={23} proximityMode={24} dimRange=({25},{26})-({27},{28}) sheetSafe={29} rawSafe={30} degenerate={31} note={32}",
                                             trial.MethodName,
                                             trial.ViewName,
                                             trial.ResultCode.ToString(),
                                             trial.Created.ToString(),
                                             trial.IsConnected.ToString(),
                                             trial.IsVisible.ToString(),
                                             Fmt(trial.CreatedValue),
                                             Fmt(trial.ExpectedValue),
                                             Fmt(trial.ExpectedModelValue),
                                             Fmt(trial.ValueRatio),
                                             Fmt(trial.Delta),
                                             Fmt(trial.RawXA),
                                             Fmt(trial.RawYA),
                                             Fmt(trial.SheetXA),
                                             Fmt(trial.SheetYA),
                                             If(trial.TransformSource, ""),
                                             If(trial.TransformStatus, ""),
                                             If(trial.PlacementStatus, ""),
                                             If(trial.PostPlacementStatus, ""),
                                             If(trial.TrackDistanceStatus, ""),
                                             trial.StackLaneIndex.ToString(CultureInfo.InvariantCulture),
                                             If(trial.PlacementSideUsed, ""),
                                             Fmt(trial.TrackDistanceApplied),
                                             If(trial.ValueExpectationMode, ""),
                                             If(trial.ProximityCoordMode, ""),
                                             Fmt(trial.DimRangeMinX),
                                             Fmt(trial.DimRangeMinY),
                                             Fmt(trial.DimRangeMaxX),
                                             Fmt(trial.DimRangeMaxY),
                                             trial.DimRangeSheetSafe.ToString(),
                                             trial.DimRangeRawSafe.ToString(),
                                             trial.DimRangeDegenerate.ToString(),
                                             If(trial.Notes, "")))
            Next
            File.WriteAllText(txtPath, txt.ToString(), Encoding.UTF8)

            Dim csv As New StringBuilder()
            csv.AppendLine("MethodName;MethodGroup;DftOriginal;DftCopy;ViewIndex;ViewName;ViewType;GeometryAType;GeometryBType;IntersectionAType;IntersectionBType;RawXA;RawYA;RawXB;RawYB;SheetXA;SheetYA;SheetXB;SheetYB;ExpectedValue;ExpectedModelValue;CreatedValue;ValueRatio;Delta;TransformSource;TransformStatus;PlacementStatus;PostPlacementStatus;TrackDistanceStatus;StackLaneIndex;PlacementSideUsed;TrackDistanceApplied;ValueExpectationMode;ProximityCoordMode;DimRangeDegenerate;DistanceToViewCenter;ResultCode;ComHResult;ComMessage;RecommendedForEngine;Notes")
            For Each trial In result.Trials
                csv.AppendLine(String.Join(";", New String() {
                    Csv(trial.MethodName),
                    Csv(trial.MethodGroup),
                    Csv(result.DftOriginal),
                    Csv(result.DftCopy),
                    Csv(trial.ViewIndex.ToString(CultureInfo.InvariantCulture)),
                    Csv(trial.ViewName),
                    Csv(trial.ViewType),
                    Csv(trial.GeometryAType),
                    Csv(trial.GeometryBType),
                    Csv(trial.IntersectionAType),
                    Csv(trial.IntersectionBType),
                    Csv(Fmt(trial.RawXA)),
                    Csv(Fmt(trial.RawYA)),
                    Csv(Fmt(trial.RawXB)),
                    Csv(Fmt(trial.RawYB)),
                    Csv(Fmt(trial.SheetXA)),
                    Csv(Fmt(trial.SheetYA)),
                    Csv(Fmt(trial.SheetXB)),
                    Csv(Fmt(trial.SheetYB)),
                    Csv(Fmt(trial.ExpectedValue)),
                    Csv(Fmt(trial.ExpectedModelValue)),
                    Csv(Fmt(trial.CreatedValue)),
                    Csv(Fmt(trial.ValueRatio)),
                    Csv(Fmt(trial.Delta)),
                    Csv(trial.TransformSource),
                    Csv(trial.TransformStatus),
                    Csv(trial.PlacementStatus),
                    Csv(trial.PostPlacementStatus),
                    Csv(trial.TrackDistanceStatus),
                    Csv(trial.StackLaneIndex.ToString(CultureInfo.InvariantCulture)),
                    Csv(trial.PlacementSideUsed),
                    Csv(Fmt(trial.TrackDistanceApplied)),
                    Csv(trial.ValueExpectationMode),
                    Csv(trial.ProximityCoordMode),
                    Csv(trial.DimRangeDegenerate.ToString()),
                    Csv(Fmt(trial.DistanceToViewCenter)),
                    Csv(trial.ResultCode.ToString()),
                    Csv(If(trial.ComHResult.HasValue, trial.ComHResult.Value.ToString(CultureInfo.InvariantCulture), "")),
                    Csv(trial.ComMessage),
                    Csv(trial.RecommendedForEngine),
                    Csv(trial.Notes)
                }))
            Next
            File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8)

            result.LogTxtPath = txtPath
            result.LogCsvPath = csvPath
        End Sub

        Public Shared Function WriteGlobalSummary(suite As SdkDimensionMethodSuiteResult, outputFolder As String) As String
            If suite Is Nothing Then Return String.Empty
            If String.IsNullOrWhiteSpace(outputFolder) Then Return String.Empty
            Directory.CreateDirectory(outputFolder)

            Dim summaryPath As String = MasterOutputPathService.BuildGlobalSummaryPath("resumen_sdk.txt")
            Dim sb As New StringBuilder()
            Dim allTrials = suite.Documents.SelectMany(Function(d) d.Trials).ToList()
            Dim connected = allTrials.Where(Function(t) t IsNot Nothing AndAlso t.IsConnected).Count()
            Dim visible = allTrials.Where(Function(t) t IsNot Nothing AndAlso t.IsVisible).Count()
            Dim floating = allTrials.Where(Function(t) t IsNot Nothing AndAlso t.IsFloating).Count()
            Dim scaleMatched = allTrials.Where(Function(t) t IsNot Nothing AndAlso
                (t.ResultCode = SdkDimensionTrialResultCode.OkValueMatchesAfterScale OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValueOkAfterScale)).Count()
            Dim valueMismatch = allTrials.Where(Function(t) t IsNot Nothing AndAlso t.Created AndAlso
                (t.ResultCode = SdkDimensionTrialResultCode.OkCreatedValueWrong OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValuePendingScale)).Count()
            Dim failures = allTrials.Where(Function(t) t IsNot Nothing AndAlso t.ResultCode.ToString().StartsWith("Fail", StringComparison.OrdinalIgnoreCase) AndAlso
                t.ResultCode <> SdkDimensionTrialResultCode.FailComTypeMismatch).Count()
            Dim experimental = allTrials.Where(Function(t) t IsNot Nothing AndAlso
                (t.ResultCode = SdkDimensionTrialResultCode.ComTypeMismatch OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.FailComTypeMismatch OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.WrongParameterCount OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.FailComWrongParameterCount OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.SignaturePending OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.FailSignaturePending)).Count()
            Dim pending = suite.Methods.Where(Function(m) m.SignatureStatus <> SdkMethodSignatureStatus.Confirmed).ToList()

            sb.AppendLine("## Resumen global")
            sb.AppendLine("TEST_MODE=" & If(suite.TestMode, ""))
            sb.AppendLine("COORDINATE_UNITS=" & If(suite.CoordinateUnits, "meters (Solid Edge sheet/model/TrackDistance)"))
            sb.AppendLine("TRACK_STACK_MODE=" & If(suite.TrackStackMode, SdkDimensionPostPlacementHelper.TrackStackMode))
            sb.AppendLine("SDK_INDEX=" & If(suite.SdkIndexPath, "(none)"))
            sb.AppendLine("SDK_HTML=" & If(suite.SdkHtmlPath, "(none)"))
            sb.AppendLine("SDK_DOCS_EXTERNAL_FALLBACK=" & suite.SdkDocsExternalFallback.ToString())
            sb.AppendLine("DFT procesados=" & suite.Documents.Where(Function(d) d.Processed).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Vistas procesadas=" & suite.Documents.Sum(Function(d) d.ViewCount).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Vistas excluidas=" & suite.Documents.Sum(Function(d) d.ViewsExcluded).ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Metodos probados=" & allTrials.Select(Function(t) t.MethodName).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Metodos no probados=" & pending.Count.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas creadas=" & allTrials.Where(Function(t) t.Created).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas conectadas=" & connected.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas visibles=" & visible.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas con valor coherente tras escala=" & scaleMatched.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas creadas con valor pendiente de escala=" & valueMismatch.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas flotantes=" & floating.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas fallidas=" & failures.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Fallos experimentales COM=" & experimental.ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Errores COM=" & allTrials.Where(Function(t) t.ComHResult.HasValue).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas con postPlace mejorado=" & allTrials.Where(Function(t) t IsNot Nothing AndAlso String.Equals(t.PostPlacementStatus, "Improved", StringComparison.OrdinalIgnoreCase)).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas con trackStack aplicado=" & allTrials.Where(Function(t) t IsNot Nothing AndAlso String.Equals(t.TrackDistanceStatus, "Applied", StringComparison.OrdinalIgnoreCase)).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas con trackStack omitido=" & allTrials.Where(Function(t) t IsNot Nothing AndAlso String.Equals(t.TrackDistanceStatus, "Skipped", StringComparison.OrdinalIgnoreCase)).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas con track sospechoso (>25% span vista)=" & allTrials.Where(Function(t) t IsNot Nothing AndAlso IsTrackDistanceSuspect(t)).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("Cotas con dimRange degenerado=" & allTrials.Where(Function(t) t IsNot Nothing AndAlso t.DimRangeDegenerate).Count().ToString(CultureInfo.InvariantCulture))
            sb.AppendLine("")
            sb.AppendLine("## Ranking de metodos")
            sb.AppendLine("### Metodos fiables")
            For Each item In RankMethods(allTrials, Function(t)
                Return t.TransformStatus = "Ok" AndAlso
                       t.DimRangeSheetSafe AndAlso
                       Not t.DimRangeDegenerate AndAlso
                       String.Equals(If(t.ProximityCoordMode, "Sheet"), "Sheet", StringComparison.OrdinalIgnoreCase) AndAlso
                       (t.PlacementStatus = "Ok" OrElse String.IsNullOrWhiteSpace(t.PlacementStatus)) AndAlso
                       (t.ResultCode = SdkDimensionTrialResultCode.OkConnected OrElse
                        t.ResultCode = SdkDimensionTrialResultCode.OkValueMatchesAfterScale OrElse
                        t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisible OrElse
                        t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisiblePlacementOk OrElse
                        t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValueOkAfterScale)
            End Function)
                sb.AppendLine(item)
            Next
            sb.AppendLine("")
            sb.AppendLine("### Metodos utiles pero peligrosos")
            For Each item In RankMethods(allTrials, Function(t)
                Return t.ResultCode = SdkDimensionTrialResultCode.OkFloatingVisible OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.OkCreatedValueWrong OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValuePendingScale OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisiblePlacementSuspect
            End Function)
                sb.AppendLine(item)
            Next
            sb.AppendLine("")
            sb.AppendLine("### Metodos experimentales / COM pendientes")
            For Each item In RankMethods(allTrials, Function(t)
                Return t.ResultCode = SdkDimensionTrialResultCode.ComTypeMismatch OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.FailComTypeMismatch OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.WrongParameterCount OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.FailComWrongParameterCount OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.SignaturePending OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.FailSignaturePending OrElse
                       t.ResultCode = SdkDimensionTrialResultCode.SkippedUnknownMethod
            End Function)
                sb.AppendLine(item)
            Next
            sb.AppendLine("")
            sb.AppendLine("### Metodos no recomendados")
            For Each item In RankMethods(allTrials, Function(t) t.ResultCode.ToString().StartsWith("Fail", StringComparison.OrdinalIgnoreCase))
                sb.AppendLine(item)
            Next
            sb.AppendLine("")
            sb.AppendLine("### Metodos pendientes")
            For Each method In pending.OrderBy(Function(m) m.Priority).ThenBy(Function(m) m.MethodName)
                sb.AppendLine(method.MethodName & " | " & method.SignatureStatus.ToString() & " | " & method.SignatureEvidence)
            Next
            sb.AppendLine("")
            sb.AppendLine("## Conclusion especial sobre intersecciones")
            For Each methodName In New String() {"AddDistanceIntersectionToIntersection", "AddDistanceIntersectionToObject", "AddDistanceObjectToIntersection"}
                Dim items = allTrials.Where(Function(t) String.Equals(t.MethodName, methodName, StringComparison.OrdinalIgnoreCase)).ToList()
                sb.AppendLine(methodName & " | trials=" & items.Count.ToString(CultureInfo.InvariantCulture) &
                              " | connected=" & items.Where(Function(t) t.IsConnected).Count().ToString(CultureInfo.InvariantCulture) &
                              " | floating=" & items.Where(Function(t) t.ResultCode = SdkDimensionTrialResultCode.OkFloatingVisible).Count().ToString(CultureInfo.InvariantCulture) &
                              " | typeMismatch=" & items.Where(Function(t) t.ResultCode = SdkDimensionTrialResultCode.FailComTypeMismatch).Count().ToString(CultureInfo.InvariantCulture) &
                              " | failures=" & items.Where(Function(t) t.ResultCode.ToString().StartsWith("Fail", StringComparison.OrdinalIgnoreCase)).Count().ToString(CultureInfo.InvariantCulture))
            Next
            sb.AppendLine("")
            sb.AppendLine("### Firmas pendientes de confirmar")
            For Each item In RankMethods(allTrials, Function(t) t.ResultCode = SdkDimensionTrialResultCode.FailSignaturePending)
                sb.AppendLine(item)
            Next

            File.WriteAllText(summaryPath, sb.ToString(), Encoding.UTF8)
            suite.GlobalSummaryPath = summaryPath
            Return summaryPath
        End Function

        Private Shared Function RankMethods(trials As IEnumerable(Of SdkDimensionTrialRecord),
                                            predicate As Func(Of SdkDimensionTrialRecord, Boolean)) As IEnumerable(Of String)
            Return trials.
                Where(Function(t) t IsNot Nothing AndAlso predicate(t)).
                GroupBy(Function(t) t.MethodName, StringComparer.OrdinalIgnoreCase).
                OrderByDescending(Function(g) g.Count()).
                ThenBy(Function(g) g.Key).
                Select(Function(g) g.Key & " | count=" & g.Count().ToString(CultureInfo.InvariantCulture))
        End Function

        Private Shared Function IsTrackDistanceSuspect(trial As SdkDimensionTrialRecord) As Boolean
            If trial Is Nothing OrElse Not String.Equals(trial.TrackDistanceStatus, "Applied", StringComparison.OrdinalIgnoreCase) Then
                Return False
            End If
            If Double.IsNaN(trial.TrackDistanceApplied) Then Return False
            Dim dimSpan = Math.Max(Math.Abs(trial.DimRangeMaxX - trial.DimRangeMinX),
                                   Math.Abs(trial.DimRangeMaxY - trial.DimRangeMinY))
            Dim refSpan = If(dimSpan > 0.001R, dimSpan, 0.05R)
            Return Math.Abs(trial.TrackDistanceApplied) > Math.Max(refSpan * 0.45R, 0.03R)
        End Function

        Private Shared Function Csv(value As String) As String
            Dim text = If(value, "")
            Return text.Replace(";", ",").Replace(vbCr, " ").Replace(vbLf, " ")
        End Function

        Private Shared Function MakeSafeName(value As String) As String
            If String.IsNullOrWhiteSpace(value) Then Return "unknown"
            For Each ch In Path.GetInvalidFileNameChars()
                value = value.Replace(ch, "_"c)
            Next
            Return value
        End Function

        Private Shared Function Fmt(value As Double) As String
            If Double.IsNaN(value) Then Return ""
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function FormatBBox(minX As Double, minY As Double, maxX As Double, maxY As Double) As String
            Return "(" & Fmt(minX) & "," & Fmt(minY) & ")-(" & Fmt(maxX) & "," & Fmt(maxY) & ")"
        End Function
    End Class

End Namespace
