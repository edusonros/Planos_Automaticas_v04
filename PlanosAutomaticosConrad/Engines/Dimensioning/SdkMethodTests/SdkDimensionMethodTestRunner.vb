Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports PlanosAutomaticosConrad.GeometryStudy
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport
Imports Dimension = SolidEdgeFrameworkSupport.Dimension

Namespace SdkMethodTests

    Public Class SdkDimensionMethodTestRunner
        Private Const ExternalSdkIndexPath As String = "C:\CONRAD\Planos_Automaticos-main\docs\SDK_INDEX"
        Private Const ExternalSdkHtmlPath As String = "C:\CONRAD\Planos_Automaticos-main\docs\SDK_HTML"
        Private Const TestModeRawSheetOnly As Boolean = True
        Private ReadOnly _viewPlacementStacks As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Private Shared ReadOnly DefaultDftPaths As String() = {
            "C:\PLANOS AUTOMATICOS salida y log buenos V00\Nueva carpeta (3)\1196.8985.S03.003.003  Chapa Bandeja Superior Final 43º _001.dft"
        }

        Private ReadOnly _logger As AppLogger

        Public Sub New(logger As AppLogger)
            _logger = If(logger, New AppLogger())
        End Sub

        Public Function RunConfiguredSuite() As SdkDimensionMethodSuiteResult
            Return RunConfiguredSuite(DefaultDftPaths)
        End Function

        Public Function RunConfiguredSuite(sourcePaths As IEnumerable(Of String)) As SdkDimensionMethodSuiteResult
            Dim suite As New SdkDimensionMethodSuiteResult()
            Dim normalizedPaths = If(sourcePaths, Enumerable.Empty(Of String)()).
                Where(Function(path) Not String.IsNullOrWhiteSpace(path)).
                Select(Function(path) path.Trim()).
                Distinct(StringComparer.OrdinalIgnoreCase).
                ToList()

            suite.SourcePaths.AddRange(normalizedPaths)
            suite.OutputFolder = MasterOutputPathService.GetSessionFolder()
            suite.TestMode = If(TestModeRawSheetOnly, "RawSheetOnly+PostPlace2D-Safe", "Full")
            suite.CoordinateUnits = "meters (Solid Edge sheet/model/TrackDistance)"
            suite.TrackStackMode = SdkDimensionPostPlacementHelper.TrackStackMode
            suite.Methods.AddRange(BuildMethodSpecs())
            suite.Success = False

            _logger.Log("[SDKTEST][START]")
            _logger.Log("[SDKTEST][TEST_MODE] " & suite.TestMode)
            _logger.Log("[SDKTEST][SOURCE_COUNT] " & suite.SourcePaths.Count.ToString(CultureInfo.InvariantCulture))
            PopulateGitSnapshot(suite)
            ResolveSdkDocsPaths(suite)
            AuditSdkHtmlAvailability(suite)

            Dim session As New SolidEdgeSession(_logger)
            Try
                If Not session.Connect(True) Then
                    Return suite
                End If

                Dim app = session.ApplicationObject
                For Each sourcePath In suite.SourcePaths
                    suite.Documents.Add(ProcessOneDft(app, suite, sourcePath))
                Next

                Directory.CreateDirectory(suite.OutputFolder)
                For Each doc In suite.Documents.Where(Function(d) d IsNot Nothing AndAlso d.Exists)
                    Try
                        SdkDimensionMethodTestReportWriter.WriteDocumentArtifacts(doc, suite.OutputFolder)
                    Catch ex As Exception
                        _logger.Error("[SDKTEST][REPORT_FAIL] dft=" & If(doc.DftOriginal, "") & " error=" & OneLine(ex.Message))
                        doc.SummaryNotes.Add("No se pudo escribir informe parcial: " & OneLine(ex.Message))
                    End Try
                Next
                Try
                    SdkDimensionMethodTestReportWriter.WriteGlobalSummary(suite, suite.OutputFolder)
                Catch ex As Exception
                    _logger.Error("[SDKTEST][REPORT_FAIL] global error=" & OneLine(ex.Message))
                End Try
                suite.Success = suite.Documents.Any(Function(d) d IsNot Nothing AndAlso d.Processed)
            Finally
                session.Disconnect()
            End Try

            _logger.Log("[SDKTEST][SUMMARY] processed=" & suite.Documents.Where(Function(d) d IsNot Nothing AndAlso d.Processed).Count().ToString(CultureInfo.InvariantCulture) &
                        " total=" & suite.Documents.Count.ToString(CultureInfo.InvariantCulture))
            Return suite
        End Function

        Private Function ProcessOneDft(app As Object,
                                       suite As SdkDimensionMethodSuiteResult,
                                       sourcePath As String) As SdkDimensionDocumentRunResult
            Dim docResult As New SdkDimensionDocumentRunResult With {
                .DftOriginal = sourcePath,
                .Exists = File.Exists(sourcePath)
            }

            _logger.Log("[SDKTEST][DFT_ORIGINAL] path=" & sourcePath & " exists=" & docResult.Exists.ToString())
            If Not docResult.Exists Then
                docResult.SummaryNotes.Add("DFT no encontrado.")
                Return docResult
            End If

            _viewPlacementStacks.Clear()
            Directory.CreateDirectory(suite.OutputFolder)
            docResult.SequenceNumber = 0
            Dim backupPath As String = FileBackupBeforeModifyService.CreateBackupBeforeModify(
                sourcePath,
                Sub(message) _logger.Log(message))
            docResult.DftCopy = sourcePath
            docResult.CopyCreated = Not String.IsNullOrWhiteSpace(backupPath)
            _logger.Log("[SDKTEST][DFT_WORK] path=" & docResult.DftCopy)

            Dim draftDoc As DraftDocument = Nothing
            Dim sheet As Sheet = Nothing
            Try
                draftDoc = CType(CallByName(CallByName(app, "Documents", CallType.Get), "Open", CallType.Method, docResult.DftCopy), DraftDocument)
                sheet = CType(CallByName(draftDoc, "ActiveSheet", CallType.Get), Sheet)
                Dim dims = CType(CallByName(sheet, "Dimensions", CallType.Get), Dimensions)

                Dim views = ScanViews(sheet)
                docResult.ViewCount = views.Count
                docResult.ViewsExcluded = views.Where(Function(v) v.IsIsometric OrElse Not v.IsDimensionable).Count()
                docResult.Views.AddRange(views)

                For Each view In views
                    _logger.Log("[SDKTEST][VIEW_CLASSIFY] index=" & view.ViewIndex.ToString(CultureInfo.InvariantCulture) &
                                " name=" & view.ViewName &
                                " type=" & view.ViewType &
                                " dimensionable=" & view.IsDimensionable.ToString() &
                                " isometric=" & view.IsIsometric.ToString() &
                                " scale=" & Fmt(view.ScaleFactor) &
                                " rawBbox=" & FormatBBox(view.RawBBoxMinX, view.RawBBoxMinY, view.RawBBoxMaxX, view.RawBBoxMaxY) &
                                " sheetBbox=" & FormatBBox(view.SheetBBoxMinX, view.SheetBBoxMinY, view.SheetBBoxMaxX, view.SheetBBoxMaxY) &
                                " conversion=" & If(view.ConversionStatus, ""))
                    If view.IsIsometric Then
                        docResult.Trials.Add(New SdkDimensionTrialRecord With {
                            .MethodName = "VIEW_SKIP",
                            .MethodGroup = "VIEW",
                            .ViewIndex = view.ViewIndex,
                            .ViewName = view.ViewName,
                            .ViewType = view.ViewType,
                            .ResultCode = SdkDimensionTrialResultCode.SkippedIsometric,
                            .Notes = "Vista isometrica excluida."
                        })
                        Continue For
                    End If
                    If Not view.IsDimensionable OrElse view.Geometry Is Nothing Then
                        docResult.Trials.Add(New SdkDimensionTrialRecord With {
                            .MethodName = "VIEW_SKIP",
                            .MethodGroup = "VIEW",
                            .ViewIndex = view.ViewIndex,
                            .ViewName = view.ViewName,
                            .ViewType = view.ViewType,
                            .ResultCode = SdkDimensionTrialResultCode.SkippedNoGeometry,
                            .Notes = "Vista sin geometria util."
                        })
                        Continue For
                    End If

                    RunGeometryTests(docResult, dims, view, suite.Methods)
                Next

                docResult.RectanglesDetected = docResult.Views.Sum(Function(v) v.Rectangles)
                RecomputeDocumentCounters(docResult)
                docResult.Processed = True

                If docResult.DimensionsCreated > 0 Then
                    Try
                        draftDoc.Save()
                        docResult.Saved = True
                    Catch ex As Exception
                        docResult.SummaryNotes.Add("No se pudo guardar la copia: " & OneLine(ex.Message))
                    End Try
                End If
            Catch ex As Exception
                docResult.SummaryNotes.Add("Fallo general de procesamiento: " & OneLine(ex.Message))
                _logger.Error("[SDKTEST][METHOD_FAIL] dft=" & sourcePath & " error=" & ex.Message)
            Finally
                Try
                    If draftDoc IsNot Nothing Then draftDoc.Activate()
                Catch
                End Try
            End Try

            Return docResult
        End Function

        Private Sub RunGeometryTests(docResult As SdkDimensionDocumentRunResult,
                                     dims As Dimensions,
                                     view As SdkDimensionViewInfo,
                                     methods As IList(Of SdkDimensionMethodSpec))
            Dim geom = view.Geometry
            _logger.Log("[SDKTEST][GEOM_SCAN] view=" & view.ViewName &
                        " lines=" & geom.Lines.Count.ToString(CultureInfo.InvariantCulture) &
                        " circles=" & geom.Circles.Count.ToString(CultureInfo.InvariantCulture) &
                        " arcs=" & geom.Arcs.Count.ToString(CultureInfo.InvariantCulture))

            Dim rectangles = SdkIntersectionTestPlanner.BuildRectangles(geom, _logger)
            view.Rectangles = rectangles.Count
            view.GeometryElementCount = geom.Lines.Count + geom.Circles.Count + geom.Arcs.Count
            If view.GeometryElementCount > 0 Then
                view.CandidateRatio = rectangles.Count / CDbl(view.GeometryElementCount)
            End If
            If rectangles.Count > 12 Then
                _logger.Warn("[SDKTEST][RECTANGLE_WARN] view=" & view.ViewName &
                             " rectangles=" & rectangles.Count.ToString(CultureInfo.InvariantCulture) &
                             " geometry=" & view.GeometryElementCount.ToString(CultureInfo.InvariantCulture) &
                             " ratio=" & Fmt(view.CandidateRatio))
            End If

            RunRawSheetOnlyTests(docResult, dims, view, rectangles)
            If Not TestModeRawSheetOnly Then
                RunIntersectionTests(docResult, dims, view, rectangles)
                RunAdboTests(docResult, dims, view)
                RunLengthTests(docResult, dims, view)
                RunDiameterTests(docResult, dims, view)
                RunAngleTests(docResult, dims, view)
                RunPendingMethodPlaceholders(docResult, view, methods)
            End If
        End Sub

        Private Sub RunRawSheetOnlyTests(docResult As SdkDimensionDocumentRunResult,
                                         dims As Dimensions,
                                         view As SdkDimensionViewInfo,
                                         rectangles As IList(Of SdkRectangleCandidate))
            RunLengthTests(docResult, dims, view)
            RunDiameterTestsRawSheetOnly(docResult, dims, view)
            RunAdboTestsRawSheetOnly(docResult, dims, view)
            RunIntersectionRawSheetOnly(docResult, dims, view, rectangles)
        End Sub

        Private Sub RunAdboTestsRawSheetOnly(docResult As SdkDimensionDocumentRunResult,
                                             dims As Dimensions,
                                             view As SdkDimensionViewInfo)
            Dim geom = view.Geometry
            Dim horizontal = geom.Lines.Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).OrderByDescending(Function(l) l.Length).ToList()
            Dim vertical = geom.Lines.Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).OrderByDescending(Function(l) l.Length).ToList()
            If horizontal.Count >= 2 Then
                AddTrial(docResult, TryCreateDistanceBetweenObjects(docResult, dims, view,
                    horizontal(0), horizontal(1), False, False,
                    Math.Abs(horizontal(0).MidY - horizontal(1).MidY), "H pair"))
            End If
            If vertical.Count >= 2 Then
                AddTrial(docResult, TryCreateDistanceBetweenObjects(docResult, dims, view,
                    vertical(0), vertical(1), False, False,
                    Math.Abs(vertical(0).MidX - vertical(1).MidX), "V pair"))
                If view.ViewIndex = 1 OrElse
                   (Not String.IsNullOrWhiteSpace(view.ViewName) AndAlso view.ViewName.IndexOf("4503", StringComparison.OrdinalIgnoreCase) >= 0) Then
                    AddTrial(docResult, TryCreateDistanceBetweenObjects(docResult, dims, view,
                        vertical(0), vertical(1), False, False,
                        Math.Abs(vertical(0).MidX - vertical(1).MidX), "V pair_raw_experiment", True))
                End If
            End If
            If geom.Circles.Count >= 1 AndAlso vertical.Count >= 1 Then
                Dim line = vertical(0)
                Dim circle = geom.Circles(0)
                Dim ptLine = SdkDrawingViewCoordinateTransform.TryBuildLineProximityPoint(view.ViewObject, line, view)
                Dim ptCircle = SdkDrawingViewCoordinateTransform.TryBuildCircleProximityPoint(view.ViewObject, circle, view)
                Dim expectedModel = ComputeRawViewEuclideanDistance(line, circle)
                Dim expectedSheet = ComputeSheetExpectedFromModel(expectedModel, view.ScaleFactor, ptLine, ptCircle)
                AddTrial(docResult, TryCreateDistanceBetweenObjects(docResult, dims, view,
                    line, circle, False, True, expectedSheet, "line_circle",
                    expectedModelValue:=expectedModel, valueExpectationMode:="ModelEuclidean"))
                If view.ViewIndex = 1 OrElse
                   (Not String.IsNullOrWhiteSpace(view.ViewName) AndAlso view.ViewName.IndexOf("4503", StringComparison.OrdinalIgnoreCase) >= 0) Then
                    AddTrial(docResult, TryCreateDistanceBetweenObjects(docResult, dims, view,
                        line, circle, False, False, expectedSheet, "line_circle_no_keypoint",
                        expectedModelValue:=expectedModel, valueExpectationMode:="ModelEuclidean"))
                End If
            End If
        End Sub

        Private Sub RunIntersectionRawSheetOnly(docResult As SdkDimensionDocumentRunResult,
                                                dims As Dimensions,
                                                view As SdkDimensionViewInfo,
                                                rectangles As IList(Of SdkRectangleCandidate))
            If rectangles Is Nothing OrElse rectangles.Count = 0 Then
                docResult.Trials.Add(New SdkDimensionTrialRecord With {
                    .MethodName = "AddDistanceIntersectionToIntersection",
                    .MethodGroup = "Intersections",
                    .DftOriginal = docResult.DftOriginal,
                    .DftCopy = docResult.DftCopy,
                    .ViewIndex = view.ViewIndex,
                    .ViewName = view.ViewName,
                    .ViewType = view.ViewType,
                    .ResultCode = SdkDimensionTrialResultCode.SkippedNoRectangle,
                    .PlacementStatus = "UnsafeSkipped",
                    .Notes = "No se detectaron rectangulos candidatos."
                })
                Return
            End If

            Dim rect = rectangles.OrderByDescending(Function(r) If(r.IsExteriorLike, 1, 0)).ThenByDescending(Function(r) r.Area).First()
            _logger.Log("[SDKTEST][INTERSECTION_CANDIDATE] view=" & view.ViewName & " rectangle=" & rect.Label)

            Dim ptLeft = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomLeft, view)
            Dim ptRight = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomRight, view)
            AddTrial(docResult, TryCreateIntersectionToIntersection(docResult, dims, view, rect,
                ptLeft, ptRight, rect.Width))
        End Sub

        Private Sub RunIntersectionTests(docResult As SdkDimensionDocumentRunResult,
                                         dims As Dimensions,
                                         view As SdkDimensionViewInfo,
                                         rectangles As IList(Of SdkRectangleCandidate))
            If rectangles Is Nothing OrElse rectangles.Count = 0 Then
                docResult.Trials.Add(New SdkDimensionTrialRecord With {
                    .MethodName = "AddDistanceIntersectionToIntersection",
                    .MethodGroup = "Intersections",
                    .DftOriginal = docResult.DftOriginal,
                    .DftCopy = docResult.DftCopy,
                    .ViewIndex = view.ViewIndex,
                    .ViewName = view.ViewName,
                    .ViewType = view.ViewType,
                    .ResultCode = SdkDimensionTrialResultCode.SkippedNoRectangle,
                    .Notes = "No se detectaron rectangulos candidatos."
                })
                Return
            End If

            Dim rect = rectangles.OrderByDescending(Function(r) If(r.IsExteriorLike, 1, 0)).ThenByDescending(Function(r) r.Area).First()
            _logger.Log("[SDKTEST][INTERSECTION_CANDIDATE] view=" & view.ViewName & " rectangle=" & rect.Label)

            AddTrial(docResult, TryCreateDimension(docResult, dims, view, "AddDistanceIntersectionToIntersection", "Intersections",
                rect.BottomLine.Obj, rect.BottomRight.SheetX, rect.BottomRight.SheetY, 0.0R,
                rect.BottomLine.Obj, rect.BottomLeft.SheetX, rect.BottomLeft.SheetY, 0.0R,
                rect.BottomLeft.HorizontalLine.Obj, rect.BottomLeft.SheetX, rect.BottomLeft.SheetY, 0.0R,
                rect.BottomRight.HorizontalLine.Obj, rect.BottomRight.SheetX, rect.BottomRight.SheetY, 0.0R,
                expectedValue(rect.Width),
                geometryA("DVLine2d"), geometryB("DVLine2d"),
                ia(rect.BottomLeft.IntersectionType), ib(rect.BottomRight.IntersectionType)))

            AddTrial(docResult, TryCreateDimension(docResult, dims, view, "AddDistanceIntersectionToObject", "Intersections",
                rect.TopLine.Obj, rect.TopLeft.SheetX, rect.TopLeft.SheetY, 0.0R,
                rect.LeftLine.Obj, rect.TopLeft.SheetX, rect.TopLeft.SheetY, 0.0R,
                FindFirstCircleObject(view.Geometry), rect.TopLeft.SheetX, rect.TopLeft.SheetY, 0.0R, True,
                expectedValue(FindExpectedCornerToCircle(rect, view.Geometry)),
                geometryA("DVLine2d"), geometryB(If(FindFirstCircleObject(view.Geometry) Is Nothing, "None", "DVCircle2d")),
                ia(rect.TopLeft.IntersectionType), ib("OBJECT")))

            AddTrial(docResult, TryCreateDimension(docResult, dims, view, "AddDistanceObjectToIntersection", "Intersections",
                FindFirstCircleObject(view.Geometry), rect.BottomLeft.SheetX, rect.BottomLeft.SheetY, 0.0R, True,
                rect.BottomLine.Obj, rect.BottomLeft.SheetX, rect.BottomLeft.SheetY, 0.0R,
                rect.LeftLine.Obj, rect.BottomLeft.SheetX, rect.BottomLeft.SheetY, 0.0R,
                expectedValue(FindExpectedCornerToCircle(rect, view.Geometry)),
                geometryA(If(FindFirstCircleObject(view.Geometry) Is Nothing, "None", "DVCircle2d")), geometryB("DVLine2d"),
                ia("OBJECT"), ib(rect.BottomLeft.IntersectionType)))
        End Sub

        Private Sub RunAdboTests(docResult As SdkDimensionDocumentRunResult,
                                 dims As Dimensions,
                                 view As SdkDimensionViewInfo)
            Dim geom = view.Geometry
            Dim horizontal = geom.Lines.Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).OrderByDescending(Function(l) l.Length).ToList()
            Dim vertical = geom.Lines.Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).OrderByDescending(Function(l) l.Length).ToList()
            If horizontal.Count >= 2 Then
                Dim left = horizontal(0)
                Dim right = horizontal(1)
                AddTrial(docResult, TryCreateDimension(docResult, dims, view, "AddDistanceBetweenObjects", "DistanceBetweenObjects",
                    left.Obj, left.MidX, left.MidY, 0.0R, False,
                    right.Obj, right.MidX, right.MidY, 0.0R, False,
                    expectedValue(Math.Abs(left.MidY - right.MidY)),
                    geometryA("DVLine2d"), geometryB("DVLine2d")))
                AddTrial(docResult, TryCreateDimension(docResult, dims, view, "AddDistanceBetweenObjectsEX", "DistanceBetweenObjects",
                    left.Obj, left.MidX, left.MidY, 0.0R, False, False,
                    right.Obj, right.MidX, right.MidY, 0.0R, False, False,
                    expectedValue(Math.Abs(left.MidY - right.MidY)),
                    geometryA("DVLine2d"), geometryB("DVLine2d")))
            End If
            If vertical.Count >= 2 Then
                Dim a = vertical(0)
                Dim b = vertical(1)
                AddTrial(docResult, TryCreateDimension(docResult, dims, view, "AddDistanceBetweenObjects", "DistanceBetweenObjects",
                    a.Obj, a.MidX, a.MidY, 0.0R, False,
                    b.Obj, b.MidX, b.MidY, 0.0R, False,
                    expectedValue(Math.Abs(a.MidX - b.MidX)),
                    geometryA("DVLine2d"), geometryB("DVLine2d")))
            End If
            If geom.Circles.Count >= 1 AndAlso vertical.Count >= 1 Then
                Dim line = vertical(0)
                Dim circle = geom.Circles(0)
                AddTrial(docResult, TryCreateDimension(docResult, dims, view, "AddDistanceBetweenObjects", "DistanceBetweenObjects",
                    line.Obj, line.MidX, line.MidY, 0.0R, False,
                    circle.Obj, circle.CenterX, circle.CenterY, 0.0R, True,
                    expectedValue(Math.Abs(circle.CenterX - line.MidX)),
                    geometryA("DVLine2d"), geometryB("DVCircle2d")))
            End If
        End Sub

        Private Sub RunLengthTests(docResult As SdkDimensionDocumentRunResult,
                                   dims As Dimensions,
                                   view As SdkDimensionViewInfo)
            Dim target = view.Geometry.Lines.OrderByDescending(Function(l) l.Length).FirstOrDefault()
            If target Is Nothing Then Return

            AddTrial(docResult, TryCreateSingleObjectDimension(docResult, dims, view, "AddLength", "Lengths", target, target.Length, "DVLine2d"))
        End Sub

        Private Sub RunDiameterTestsRawSheetOnly(docResult As SdkDimensionDocumentRunResult,
                                               dims As Dimensions,
                                               view As SdkDimensionViewInfo)
            Dim circle = view.Geometry.Circles.FirstOrDefault()
            If circle IsNot Nothing Then
                AddTrial(docResult, TryCreateSingleObjectDimension(docResult, dims, view, "AddCircularDiameter", "DiameterRadius", circle, circle.Radius * 2.0R, "DVCircle2d"))
            End If
        End Sub

        Private Sub RunDiameterTests(docResult As SdkDimensionDocumentRunResult,
                                     dims As Dimensions,
                                     view As SdkDimensionViewInfo)
            Dim circle = view.Geometry.Circles.FirstOrDefault()
            If circle IsNot Nothing Then
                AddTrial(docResult, TryCreateSingleObjectDimension(docResult, dims, view, "AddCircularDiameter", "DiameterRadius", circle, circle.Radius * 2.0R, "DVCircle2d"))
                AddTrial(docResult, TryCreateSingleObjectDimension(docResult, dims, view, "AddRadialDiameter", "DiameterRadius", circle, circle.Radius * 2.0R, "DVCircle2d"))
            End If

            Dim arc = view.Geometry.Arcs.FirstOrDefault()
            If arc IsNot Nothing Then
                AddTrial(docResult, TryCreateSingleObjectDimension(docResult, dims, view, "AddRadius", "DiameterRadius", arc, arc.Radius, "DVArc2d"))
            End If
        End Sub

        Private Sub RunAngleTests(docResult As SdkDimensionDocumentRunResult,
                                  dims As Dimensions,
                                  view As SdkDimensionViewInfo)
            Dim line = view.Geometry.Lines.OrderByDescending(Function(l) l.Length).FirstOrDefault()
            If line Is Nothing Then Return
            AddTrial(docResult, TryCreateSingleObjectDimension(docResult, dims, view, "AddAngle", "Angles", line, Double.NaN, "DVLine2d"))
            Dim arc = view.Geometry.Arcs.FirstOrDefault()
            If arc IsNot Nothing Then
                AddTrial(docResult, TryCreateSingleObjectDimension(docResult, dims, view, "AddAngle", "Angles", arc, Double.NaN, "DVArc2d"))
            End If
        End Sub

        Private Sub RunPendingMethodPlaceholders(docResult As SdkDimensionDocumentRunResult,
                                                 view As SdkDimensionViewInfo,
                                                 methods As IList(Of SdkDimensionMethodSpec))
            Dim advancedMethods = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
                "AddCoordinate", "AddCoordinateEx", "AddCoordinateOrigin", "AddCoordinateOriginEx",
                "AddAngularCoordinate", "AddAngularCoordinateOrigin", "AddDimension", "DimInitData"
            }
            For Each method In methods.Where(Function(m) m.SignatureStatus <> SdkMethodSignatureStatus.Confirmed)
                If docResult.Trials.Any(Function(t) String.Equals(t.MethodName, method.MethodName, StringComparison.OrdinalIgnoreCase) AndAlso t.ViewIndex = view.ViewIndex) Then
                    Continue For
                End If
                Dim resultCode As SdkDimensionTrialResultCode
                Dim notes = method.SignatureEvidence
                If String.Equals(method.MethodName, "AddConnectedDimensionsToSelectSet", StringComparison.OrdinalIgnoreCase) Then
                    resultCode = SdkDimensionTrialResultCode.SkippedAdvanced
                    notes = "Metodo de DrawingView para validar/seleccionar cotas conectadas; no crea cotas."
                ElseIf advancedMethods.Contains(method.MethodName) Then
                    resultCode = SdkDimensionTrialResultCode.SkippedAdvanced
                ElseIf method.MethodName = "AddDimension" Then
                    resultCode = SdkDimensionTrialResultCode.PendingAdvancedTest
                Else
                    resultCode = SdkDimensionTrialResultCode.SkippedPendingSignature
                End If
                docResult.Trials.Add(New SdkDimensionTrialRecord With {
                    .MethodName = method.MethodName,
                    .MethodGroup = method.MethodGroup,
                    .DftOriginal = docResult.DftOriginal,
                    .DftCopy = docResult.DftCopy,
                    .ViewIndex = view.ViewIndex,
                    .ViewName = view.ViewName,
                    .ViewType = view.ViewType,
                    .ResultCode = resultCode,
                    .Notes = notes
                })
            Next
        End Sub

        Private Function ScanViews(sheet As Sheet) As List(Of SdkDimensionViewInfo)
            Dim result As New List(Of SdkDimensionViewInfo)()
            Dim views As Object = sheet.DrawingViews
            Dim count As Integer = SafeCount(views)
            For i As Integer = 1 To count
                Dim viewObj As Object = Nothing
                Try : viewObj = views.Item(i) : Catch : viewObj = Nothing : End Try
                If viewObj Is Nothing Then Continue For
                Dim geom = DrawingViewGeometryExtractor.Extract(viewObj, _logger)
                Dim viewName = SafeString(CallByNameSafe(viewObj, "Name"))
                Dim posX = ReadDoubleProperty(viewObj, "OriginX")
                Dim posY = ReadDoubleProperty(viewObj, "OriginY")
                Dim scaleFactor = ReadDoubleProperty(viewObj, "ScaleFactor")
                Dim classified = DrawingViewIntersectionClassifier.ClassifyView(viewName, geom, posX, posY)
                Dim isIsometric = (classified = IntersectionViewType.IsometricView)
                Dim info As New SdkDimensionViewInfo With {
                    .ViewIndex = i,
                    .ViewName = viewName,
                    .ViewObject = viewObj,
                    .Geometry = geom,
                    .ScaleFactor = scaleFactor,
                    .IsDimensionable = geom IsNot Nothing AndAlso Not isIsometric,
                    .IsIsometric = isIsometric,
                    .ViewType = MapViewType(classified)
                }
                If geom IsNot Nothing Then
                    info.Width = geom.Width
                    info.Height = geom.Height
                    info.Lines = geom.Lines.Count
                    info.Circles = geom.Circles.Count
                    info.Arcs = geom.Arcs.Count
                    info.GeometryElementCount = info.Lines + info.Circles + info.Arcs
                    PopulateViewCoordinateMetadata(info, geom, scaleFactor)
                End If
                result.Add(info)
                _logger.Log("[SDKTEST][VIEW_SCAN] index=" & i.ToString(CultureInfo.InvariantCulture) &
                            " name=" & info.ViewName &
                            " type=" & info.ViewType &
                            " scale=" & Fmt(info.ScaleFactor))
            Next
            Return result
        End Function

        Private Function BuildMethodSpecs() As List(Of SdkDimensionMethodSpec)
            Return New List(Of SdkDimensionMethodSpec) From {
                New SdkDimensionMethodSpec With {.MethodName = "AddDistanceBetweenObjects", .MethodGroup = "A", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddDistanceBetweenObjects.html", .SignatureText = "Dimensions.AddDistanceBetweenObjects(Object1, x1, y1, z1, keyPoint1, Object2, x2, y2, z2, keyPoint2)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma ya documentada en CleanDimensioningSdkStudy y usada en repo.", .Priority = 10},
                New SdkDimensionMethodSpec With {.MethodName = "AddDistanceBetweenObjectsEX", .MethodGroup = "A", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddDistanceBetweenObjectsEX.html", .SignatureText = "Dimensions.AddDistanceBetweenObjectsEX(Object1, x1, y1, z1, keyPoint1, tangent1, Object2, x2, y2, z2, keyPoint2, tangent2)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma ya documentada en CleanDimensioningSdkStudy y usada en repo.", .Priority = 11},
                New SdkDimensionMethodSpec With {.MethodName = "AddDistanceIntersectionToIntersection", .MethodGroup = "B", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddDistanceIntersectionToIntersection.html", .SignatureText = "Dimensions.AddDistanceIntersectionToIntersection(Obj1, pt1, Obj2, pt2, Obj3, pt3, Obj4, pt4)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma registrada en CleanDimensioningSdkStudy y casos de prueba en DimensioningHolePatternCoreV21.", .Priority = 1},
                New SdkDimensionMethodSpec With {.MethodName = "AddDistanceIntersectionToObject", .MethodGroup = "B", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddDistanceIntersectionToObject.html", .SignatureText = "Dimensions.AddDistanceIntersectionToObject(Obj1, pt1, Obj2, pt2, Obj3, pt3, keyPoint3)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma registrada en CleanDimensioningSdkStudy y casos de prueba en DimensioningHolePatternCoreV21.", .Priority = 2},
                New SdkDimensionMethodSpec With {.MethodName = "AddDistanceObjectToIntersection", .MethodGroup = "B", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddDistanceObjectToIntersection.html", .SignatureText = "Dimensions.AddDistanceObjectToIntersection(Obj1, pt1, keyPoint1, Obj2, pt2, Obj3, pt3)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma registrada en CleanDimensioningSdkStudy y casos de prueba en DimensioningHolePatternCoreV21.", .Priority = 3},
                New SdkDimensionMethodSpec With {.MethodName = "AddLength", .MethodGroup = "C", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddLength.html", .SignatureText = "Dimensions.AddLength(Object)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Usado en varios motores y recogido en CleanDimensioningSdkStudy.", .Priority = 20},
                New SdkDimensionMethodSpec With {.MethodName = "AddCircularDiameter", .MethodGroup = "D", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddCircularDiameter.html", .SignatureText = "Dimensions.AddCircularDiameter(Object)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Usado en DimensionPlacementService/CleanDimensioningSdkStudy.", .Priority = 21},
                New SdkDimensionMethodSpec With {.MethodName = "AddRadialDiameter", .MethodGroup = "D", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddRadialDiameter.html", .SignatureText = "Dimensions.AddRadialDiameter(Object)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma HTML oficial: solo Object.", .Priority = 22},
                New SdkDimensionMethodSpec With {.MethodName = "AddRadius", .MethodGroup = "D", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddRadius.html", .SignatureText = "Dimensions.AddRadius(Object)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma HTML oficial: solo Object.", .Priority = 23},
                New SdkDimensionMethodSpec With {.MethodName = "AddSymmetricalDiameter", .MethodGroup = "D", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddSymmetricalDiameter.html", .SignatureText = "", .SignatureStatus = SdkMethodSignatureStatus.PendingSignatureConfirmation, .SignatureEvidence = "No hay evidencia local suficiente de firma exacta.", .Priority = 24},
                New SdkDimensionMethodSpec With {.MethodName = "AddAngle", .MethodGroup = "E", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddAngle.html", .SignatureText = "Dimensions.AddAngle(Object)", .SignatureStatus = SdkMethodSignatureStatus.Confirmed, .SignatureEvidence = "Firma HTML oficial: solo Object.", .Priority = 30},
                New SdkDimensionMethodSpec With {.MethodName = "AddAngleBetweenObjects", .MethodGroup = "E", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddAngleBetweenObjects.html", .SignatureText = "Dimensions.AddAngleBetweenObjects(Object1, x1, y1, z1, Object2, x2, y2, z2)", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Firma inferida desde CleanDimensioningSdkStudy; queda revisar HTML.", .Priority = 31},
                New SdkDimensionMethodSpec With {.MethodName = "AddAngleBetween3Objects", .MethodGroup = "E", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddAngleBetween3Objects.html", .SignatureText = "Dimensions.AddAngleBetween3Objects(Object1, Object2, Object3)", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Firma inferida desde CleanDimensioningSdkStudy; queda revisar HTML.", .Priority = 32},
                New SdkDimensionMethodSpec With {.MethodName = "AddChamfer", .MethodGroup = "E", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddChamfer.html", .SignatureText = "", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Sin HTML local localizado para una firma segura.", .Priority = 33},
                New SdkDimensionMethodSpec With {.MethodName = "AddCoordinate", .MethodGroup = "F", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddCoordinate.html", .SignatureText = "", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Sin HTML local localizado para una firma segura.", .Priority = 40},
                New SdkDimensionMethodSpec With {.MethodName = "AddCoordinateEx", .MethodGroup = "F", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddCoordinateEx.html", .SignatureText = "Dimensions.AddCoordinateEx(Object, x, y, z, keyPoint)", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Firma inferida desde CleanDimensioningSdkStudy.", .Priority = 41},
                New SdkDimensionMethodSpec With {.MethodName = "AddCoordinateOrigin", .MethodGroup = "F", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddCoordinateOrigin.html", .SignatureText = "", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Sin HTML local localizado para una firma segura.", .Priority = 42},
                New SdkDimensionMethodSpec With {.MethodName = "AddCoordinateOriginEx", .MethodGroup = "F", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddCoordinateOriginEx.html", .SignatureText = "Dimensions.AddCoordinateOriginEx(Object, x, y, z, keyPoint)", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Firma inferida desde CleanDimensioningSdkStudy.", .Priority = 43},
                New SdkDimensionMethodSpec With {.MethodName = "AddAngularCoordinate", .MethodGroup = "F", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddAngularCoordinate.html", .SignatureText = "", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Sin HTML local localizado para una firma segura.", .Priority = 44},
                New SdkDimensionMethodSpec With {.MethodName = "AddAngularCoordinateOrigin", .MethodGroup = "F", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddAngularCoordinateOrigin.html", .SignatureText = "", .SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview, .SignatureEvidence = "Sin HTML local localizado para una firma segura.", .Priority = 45},
                New SdkDimensionMethodSpec With {.MethodName = "AddDimension", .MethodGroup = "G", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~AddDimension.html", .SignatureText = "Dimensions.AddDimension(DimInitData)", .SignatureStatus = SdkMethodSignatureStatus.PendingSignatureConfirmation, .SignatureEvidence = "Hay sonda en DimensioningHolePatternCoreV21 pero se reporta alta fragilidad.", .Priority = 50},
                New SdkDimensionMethodSpec With {.MethodName = "DimInitData", .MethodGroup = "G", .ParentObject = "Dimensions", .HtmlFileName = "SolidEdgeFrameworkSupport~Dimensions~DimInitData.html", .SignatureText = "Dimensions.DimInitData", .SignatureStatus = SdkMethodSignatureStatus.PendingSignatureConfirmation, .SignatureEvidence = "Propiedad observada en sonda avanzada; falta confirmacion HTML local.", .Priority = 51},
                New SdkDimensionMethodSpec With {.MethodName = "AddConnectedDimensionsToSelectSet", .MethodGroup = "H", .ParentObject = "DrawingView", .HtmlFileName = "SolidEdgeDraft~DrawingView~AddConnectedDimensionsToSelectSet.html", .SignatureText = "DrawingView.AddConnectedDimensionsToSelectSet()", .SignatureStatus = SdkMethodSignatureStatus.NotApplicableToDft, .SignatureEvidence = "Metodo de DrawingView para seleccionar/validar cotas conectadas; no crea cotas.", .Priority = 60}
            }
        End Function

        Private Sub PopulateGitSnapshot(suite As SdkDimensionMethodSuiteResult)
            suite.GitBranch = SafeGitRead("git -c safe.directory=C:/Users/Tecnica4/Planos_Automaticos_v03 branch --show-current")
            suite.GitStatusSummary = SafeGitRead("git -c safe.directory=C:/Users/Tecnica4/Planos_Automaticos_v03 status --short")
            suite.GitRisk = "Hay cambios locales previos en el arbol; el laboratorio se mantiene aislado para no mezclar logica productiva."
            _logger.Log("[SDKTEST][GIT] branch=" & suite.GitBranch)
        End Sub

        Private Sub ResolveSdkDocsPaths(suite As SdkDimensionMethodSuiteResult)
            Dim indexCandidates = New String() {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "docs\SDK_INDEX"),
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..\..\docs\SDK_INDEX")),
                ExternalSdkIndexPath
            }
            Dim htmlCandidates = New String() {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "docs\SDK_HTML"),
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..\..\docs\SDK_HTML")),
                "C:\CONRAD\motor-de-colocacion-de-vistas-solidedge\docs\SDK_HTML",
                ExternalSdkHtmlPath
            }

            suite.SdkIndexPath = FirstExistingDirectory(indexCandidates)
            suite.SdkHtmlPath = FirstExistingDirectory(htmlCandidates)
            suite.SdkDocsExternalFallback =
                (Not String.IsNullOrWhiteSpace(suite.SdkIndexPath) AndAlso String.Equals(Path.GetFullPath(suite.SdkIndexPath), Path.GetFullPath(ExternalSdkIndexPath), StringComparison.OrdinalIgnoreCase)) OrElse
                (Not String.IsNullOrWhiteSpace(suite.SdkHtmlPath) AndAlso String.Equals(Path.GetFullPath(suite.SdkHtmlPath), Path.GetFullPath(ExternalSdkHtmlPath), StringComparison.OrdinalIgnoreCase))

            _logger.Log("[SDKTEST][SDK_DOCS] index=" & If(suite.SdkIndexPath, "(none)") &
                        " html=" & If(suite.SdkHtmlPath, "(none)") &
                        " externalFallback=" & suite.SdkDocsExternalFallback.ToString())
        End Sub

        Private Sub AuditSdkHtmlAvailability(suite As SdkDimensionMethodSuiteResult)
            Dim htmlRoots As New List(Of String)()
            If Not String.IsNullOrWhiteSpace(suite.SdkHtmlPath) AndAlso Directory.Exists(suite.SdkHtmlPath) Then
                htmlRoots.Add(suite.SdkHtmlPath)
            End If
            htmlRoots.AddRange(New String() {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "docs\SDK_HTML"),
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..\..\docs\SDK_HTML")),
                "C:\CONRAD\motor-de-colocacion-de-vistas-solidedge\docs\SDK_HTML",
                ExternalSdkHtmlPath
            })
            htmlRoots = htmlRoots.Where(Function(root) Not String.IsNullOrWhiteSpace(root) AndAlso Directory.Exists(root)).
                Distinct(StringComparer.OrdinalIgnoreCase).ToList()

            For Each method In suite.Methods
                Dim foundRoot = htmlRoots.FirstOrDefault(Function(root) Not String.IsNullOrWhiteSpace(method.HtmlFileName) AndAlso File.Exists(Path.Combine(root, method.HtmlFileName)))
                If Not String.IsNullOrWhiteSpace(foundRoot) Then
                    _logger.Log("[SDKTEST][METHOD_PLAN] method=" & method.MethodName & " html=" & Path.Combine(foundRoot, method.HtmlFileName))
                    If method.SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview AndAlso
                       method.SignatureEvidence IsNot Nothing AndAlso
                       method.SignatureEvidence.IndexOf("Sin HTML local", StringComparison.OrdinalIgnoreCase) >= 0 Then
                        method.SignatureEvidence = "HTML localizado en " & foundRoot & If(String.Equals(Path.GetFullPath(foundRoot), Path.GetFullPath(ExternalSdkHtmlPath), StringComparison.OrdinalIgnoreCase), " (fallback externo).", ".")
                    End If
                ElseIf method.SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview Then
                    method.SignatureStatus = SdkMethodSignatureStatus.PendingHtmlReview
                ElseIf method.SignatureStatus <> SdkMethodSignatureStatus.Confirmed AndAlso
                       method.SignatureStatus <> SdkMethodSignatureStatus.NotApplicableToDft Then
                    method.SignatureStatus = If(method.SignatureStatus = SdkMethodSignatureStatus.PendingSignatureConfirmation, method.SignatureStatus, SdkMethodSignatureStatus.PendingHtmlReview)
                End If
            Next
        End Sub

        Private Function TryCreateDistanceBetweenObjects(docResult As SdkDimensionDocumentRunResult,
                                                         dims As Dimensions,
                                                         view As SdkDimensionViewInfo,
                                                         targetA As Object,
                                                         targetB As Object,
                                                         keyPointA As Boolean,
                                                         keyPointB As Boolean,
                                                         expectedValue As Double,
                                                         caseLabel As String,
                                                         Optional useRawProximity As Boolean = False,
                                                         Optional expectedModelValue As Double = Double.NaN,
                                                         Optional valueExpectationMode As String = Nothing) As SdkDimensionTrialRecord
            Dim trial As New SdkDimensionTrialRecord With {
                .MethodName = "AddDistanceBetweenObjects",
                .MethodGroup = "DistanceBetweenObjects",
                .DftOriginal = docResult.DftOriginal,
                .DftCopy = docResult.DftCopy,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType,
                .ExpectedValue = expectedValue,
                .ExpectedRawValue = expectedModelValue,
                .ValueExpectationMode = valueExpectationMode,
                .GeometryAType = DescribeGeometryType(targetA),
                .GeometryBType = DescribeGeometryType(targetB),
                .ProximityCoordMode = If(useRawProximity, "Raw", "Sheet")
            }

            Dim ptA = BuildProximityTransform(view, targetA)
            Dim ptB = BuildProximityTransform(view, targetB)
            SdkDrawingViewCoordinateTransform.ApplyTransformToTrial(trial, caseLabel & "_A", ptA)
            SdkDrawingViewCoordinateTransform.ApplyTransformToTrial(trial, caseLabel & "_B", ptB, True)
            If Not IsTransformUsable(ptA) OrElse Not IsTransformUsable(ptB) Then
                Return FinalizeSkippedTransform(trial, ptA, ptB)
            End If

            Dim proxAX = If(useRawProximity, ptA.RawX, ptA.SheetX)
            Dim proxAY = If(useRawProximity, ptA.RawY, ptA.SheetY)
            Dim proxBX = If(useRawProximity, ptB.RawX, ptB.SheetX)
            Dim proxBY = If(useRawProximity, ptB.RawY, ptB.SheetY)
            If useRawProximity Then
                trial.Notes = If(trial.Notes, "") & " proximityCoord=raw experiment"
            End If

            Dim objA = ResolveSdkObject(targetA)
            Dim objB = ResolveSdkObject(targetB)
            Try
                LogTransformAttempt(trial.MethodName, view.ViewName, ptA, ptB)
                Dim dimObj = TryCast(InvokeDimensionsMethod(dims, trial.MethodName,
                    objA, proxAX, proxAY, 0.0R, keyPointA,
                    objB, proxBX, proxBY, 0.0R, keyPointB), Dimension)
                FinalizeTrialFromDimension(trial, view, dimObj, expectedValue, expectedModelValue, valueExpectationMode)
            Catch ex As Exception
                RegisterException(trial, ex)
            End Try
            Return trial
        End Function

        Private Function TryCreateIntersectionToIntersection(docResult As SdkDimensionDocumentRunResult,
                                                           dims As Dimensions,
                                                           view As SdkDimensionViewInfo,
                                                           rect As SdkRectangleCandidate,
                                                           ptLeft As SdkSheetPointTransformResult,
                                                           ptRight As SdkSheetPointTransformResult,
                                                           expectedValue As Double) As SdkDimensionTrialRecord
            Dim trial As New SdkDimensionTrialRecord With {
                .MethodName = "AddDistanceIntersectionToIntersection",
                .MethodGroup = "Intersections",
                .DftOriginal = docResult.DftOriginal,
                .DftCopy = docResult.DftCopy,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType,
                .ExpectedValue = expectedValue,
                .GeometryAType = "DVLine2d",
                .GeometryBType = "DVLine2d",
                .IntersectionAType = If(rect.BottomLeft Is Nothing, "", rect.BottomLeft.IntersectionType),
                .IntersectionBType = If(rect.BottomRight Is Nothing, "", rect.BottomRight.IntersectionType)
            }

            SdkDrawingViewCoordinateTransform.ApplyTransformToTrial(trial, "intersection_left", ptLeft)
            SdkDrawingViewCoordinateTransform.ApplyTransformToTrial(trial, "intersection_right", ptRight, True)
            trial.Notes = "rawIntersection1=(" & Fmt(ptLeft.RawX) & "," & Fmt(ptLeft.RawY) & ") sheetIntersection1=(" & Fmt(ptLeft.SheetX) & "," & Fmt(ptLeft.SheetY) & ")" &
                          " rawIntersection2=(" & Fmt(ptRight.RawX) & "," & Fmt(ptRight.RawY) & ") sheetIntersection2=(" & Fmt(ptRight.SheetX) & "," & Fmt(ptRight.SheetY) & ")"

            If Not IsTransformUsable(ptLeft) OrElse Not IsTransformUsable(ptRight) Then
                Return FinalizeSkippedTransform(trial, ptLeft, ptRight)
            End If

            Try
                LogTransformAttempt(trial.MethodName, view.ViewName, ptLeft, ptRight)
                Dim dimObj = TryCast(InvokeDimensionsMethod(dims, trial.MethodName,
                    ResolveSdkObject(rect.BottomLine), ptLeft.SheetX, ptLeft.SheetY, 0.0R,
                    ResolveSdkObject(rect.LeftLine), ptLeft.SheetX, ptLeft.SheetY, 0.0R,
                    ResolveSdkObject(rect.BottomLine), ptRight.SheetX, ptRight.SheetY, 0.0R,
                    ResolveSdkObject(rect.RightLine), ptRight.SheetX, ptRight.SheetY, 0.0R), Dimension)
                FinalizeTrialFromDimension(trial, view, dimObj, expectedValue)
            Catch ex As Exception
                RegisterException(trial, ex)
            End Try
            Return trial
        End Function

        Private Function TryCreateSingleObjectDimension(docResult As SdkDimensionDocumentRunResult,
                                                        dims As Dimensions,
                                                        view As SdkDimensionViewInfo,
                                                        methodName As String,
                                                        groupName As String,
                                                        target As Object,
                                                        expectedValue As Double,
                                                        geometryType As String) As SdkDimensionTrialRecord
            Dim trial As New SdkDimensionTrialRecord With {
                .MethodName = methodName,
                .MethodGroup = groupName,
                .DftOriginal = docResult.DftOriginal,
                .DftCopy = docResult.DftCopy,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType,
                .GeometryAType = geometryType,
                .ExpectedValue = expectedValue
            }
            FillGeometryTrialPoints(trial, target, view)
            Dim sdkTarget = ResolveSdkObject(target)
            If trial.TransformStatus <> "Ok" Then
                Return FinalizeSkippedTransform(trial, Nothing, Nothing)
            End If
            Try
                LogTransformAttempt(methodName, view.ViewName,
                    New SdkSheetPointTransformResult With {.RawX = trial.RawXA, .RawY = trial.RawYA, .SheetX = trial.SheetXA, .SheetY = trial.SheetYA, .TransformSource = SdkCoordinateTransformSource.ReusedExistingEngine, .TransformStatus = trial.TransformStatus},
                    Nothing)
                Dim dimObj = TryCast(InvokeDimensionsMethod(dims, methodName, sdkTarget), Dimension)
                FinalizeTrialFromDimension(trial, view, dimObj, expectedValue)
            Catch ex As Exception
                RegisterException(trial, ex)
            End Try
            Return trial
        End Function

        Private Function TryCreatePointedObjectDimension(docResult As SdkDimensionDocumentRunResult,
                                                         dims As Dimensions,
                                                         view As SdkDimensionViewInfo,
                                                         methodName As String,
                                                         groupName As String,
                                                         target As Object,
                                                         x As Double,
                                                         y As Double,
                                                         expectedValue As Double,
                                                         geometryType As String) As SdkDimensionTrialRecord
            Dim trial As New SdkDimensionTrialRecord With {
                .MethodName = methodName,
                .MethodGroup = groupName,
                .DftOriginal = docResult.DftOriginal,
                .DftCopy = docResult.DftCopy,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType,
                .GeometryAType = geometryType,
                .SheetXA = x,
                .SheetYA = y,
                .ExpectedValue = expectedValue
            }
            Try
                _logger.Log("[SDKTEST][METHOD_TRY] method=" & methodName & " view=" & view.ViewName)
                Dim dimObj As Dimension = Nothing
                If IsRadiusLikeMethod(methodName) Then
                    dimObj = TryCreateRadiusLikeDimension(dims, methodName, target, trial)
                Else
                    dimObj = TryCast(InvokeDimensionsMethod(dims, methodName, target, x, y, 0.0R), Dimension)
                End If
                FinalizeTrialFromDimension(trial, view, dimObj, expectedValue)
            Catch ex As Exception
                RegisterException(trial, ex)
            End Try
            Return trial
        End Function

        Private Function TryCreateDimension(docResult As SdkDimensionDocumentRunResult,
                                            dims As Dimensions,
                                            view As SdkDimensionViewInfo,
                                            methodName As String,
                                            groupName As String,
                                            ParamArray args As Object()) As SdkDimensionTrialRecord
            Dim trial As New SdkDimensionTrialRecord With {
                .MethodName = methodName,
                .MethodGroup = groupName,
                .DftOriginal = docResult.DftOriginal,
                .DftCopy = docResult.DftCopy,
                .ViewIndex = view.ViewIndex,
                .ViewName = view.ViewName,
                .ViewType = view.ViewType
            }

            Dim expectedValue As Double = ExtractTrailingExpectedValue(args)
            trial.ExpectedValue = expectedValue
            FillTrialMetadataFromArgs(trial, args)

            Try
                Dim callArgs = StripMetadataArgs(args)
                _logger.Log("[SDKTEST][INTERSECTION_TEST] method=" & methodName & " view=" & view.ViewName)
                Dim created = InvokeDimensionsMethod(dims, methodName, callArgs)
                FinalizeTrialFromDimension(trial, view, TryCast(created, Dimension), expectedValue)
            Catch ex As Exception
                RegisterException(trial, ex)
            End Try
            Return trial
        End Function

        Private Sub FinalizeTrialFromDimension(trial As SdkDimensionTrialRecord,
                                               view As SdkDimensionViewInfo,
                                               dimObj As Dimension,
                                               expectedSheetValue As Double,
                                               Optional expectedModelOverride As Double = Double.NaN,
                                               Optional valueExpectationMode As String = Nothing)
            If dimObj Is Nothing Then
                trial.ResultCode = SdkDimensionTrialResultCode.FailUnsupportedGeometry
                trial.ComMessage = "Metodo devolvio Nothing."
                Return
            End If

            trial.Created = True
            trial.CreatedValue = ReadDimensionValue(dimObj)
            trial.ExpectedValue = expectedSheetValue
            If Not String.IsNullOrWhiteSpace(valueExpectationMode) Then
                trial.ValueExpectationMode = valueExpectationMode
            End If
            If Not Double.IsNaN(expectedModelOverride) Then
                trial.ExpectedModelValue = expectedModelOverride
                trial.ExpectedRawValue = expectedModelOverride
            Else
                trial.ExpectedModelValue = ComputeExpectedModelValue(expectedSheetValue, If(view Is Nothing, Double.NaN, view.ScaleFactor))
            End If

            Dim compareExpected = If(String.Equals(trial.ValueExpectationMode, "ModelEuclidean", StringComparison.OrdinalIgnoreCase),
                                     trial.ExpectedModelValue,
                                     expectedSheetValue)
            If Not Double.IsNaN(compareExpected) AndAlso Not Double.IsNaN(trial.CreatedValue) AndAlso Math.Abs(compareExpected) > 0.0000001R Then
                trial.ValueRatio = trial.CreatedValue / compareExpected
            End If
            If Not Double.IsNaN(compareExpected) AndAlso Not Double.IsNaN(trial.CreatedValue) Then
                trial.Delta = Math.Abs(compareExpected - trial.CreatedValue)
            End If

            If Not String.Equals(trial.ProximityCoordMode, "Raw", StringComparison.OrdinalIgnoreCase) Then
                trial.StackLaneIndex = TakeNextPlacementStack(view)
            End If

            Dim state = DimensionPlacementService.DiagnoseCreatedDimensionState(dimObj)
            trial.DimensionState = state.ToString()
            trial.IsConnected = (state = DimensionCreationState.Connected)
            trial.IsFloating = (state = DimensionCreationState.FloatingButVisible)
            trial.IsVisible = DimensionPlacementService.TryReadDimensionRange(dimObj)

            Dim matchesRaw = ValuesClose(trial.CreatedValue, expectedSheetValue)
            Dim matchesModel = ValuesClose(trial.CreatedValue, trial.ExpectedModelValue)
            If String.Equals(trial.ValueExpectationMode, "ModelEuclidean", StringComparison.OrdinalIgnoreCase) Then
                matchesRaw = False
            End If
            SdkDimensionPostPlacementHelper.ApplyPostCreatePipeline(dimObj, view, trial, _logger)
            Dim placementSuspect = trial.DimRangeDegenerate OrElse (trial.DimRangeRawSafe AndAlso Not trial.DimRangeSheetSafe)
            If trial.DimRangeRawSafe AndAlso Not trial.DimRangeSheetSafe Then
                trial.Notes = If(trial.Notes, "") & " dimRangeCoord=raw_not_sheet"
            End If
            If trial.DimRangeDegenerate Then
                trial.Notes = If(trial.Notes, "") & " dimRangeDegenerate=True"
            End If

            If trial.Created AndAlso trial.IsConnected AndAlso trial.IsVisible Then
                If Math.Abs(trial.CreatedValue) <= 0.000001R Then
                    trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleZeroValueSuspect
                    trial.PlacementStatus = "Suspect"
                ElseIf placementSuspect OrElse trial.TransformStatus <> "Ok" Then
                    trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisiblePlacementSuspect
                    trial.PlacementStatus = "Suspect"
                ElseIf matchesRaw Then
                    trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisible
                    trial.PlacementStatus = "Ok"
                ElseIf matchesModel Then
                    trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValueOkAfterScale
                    trial.PlacementStatus = "Ok"
                ElseIf Not Double.IsNaN(trial.Delta) AndAlso trial.Delta > 0.01R Then
                    trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValuePendingScale
                    trial.PlacementStatus = "Ok"
                Else
                    trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisiblePlacementOk
                    trial.PlacementStatus = "Ok"
                End If
            ElseIf trial.IsConnected Then
                If matchesRaw Then
                    trial.ResultCode = SdkDimensionTrialResultCode.OkConnected
                ElseIf matchesModel Then
                    trial.ResultCode = SdkDimensionTrialResultCode.OkValueMatchesAfterScale
                ElseIf Not Double.IsNaN(trial.Delta) AndAlso trial.Delta > 0.01R Then
                    trial.ResultCode = SdkDimensionTrialResultCode.OkCreatedValueWrong
                Else
                    trial.ResultCode = SdkDimensionTrialResultCode.OkConnected
                End If
            ElseIf trial.IsFloating Then
                If matchesModel AndAlso Not matchesRaw Then
                    trial.ResultCode = SdkDimensionTrialResultCode.OkValueMatchesAfterScale
                Else
                    trial.ResultCode = SdkDimensionTrialResultCode.OkFloatingVisible
                End If
            ElseIf trial.Created AndAlso Not trial.IsVisible Then
                trial.ResultCode = SdkDimensionTrialResultCode.OkCreatedNotVisible
            ElseIf trial.Created AndAlso Not matchesRaw AndAlso Not matchesModel AndAlso Not Double.IsNaN(trial.Delta) AndAlso trial.Delta > 0.01R Then
                trial.ResultCode = SdkDimensionTrialResultCode.OkCreatedValueWrong
            ElseIf trial.Created AndAlso matchesModel AndAlso Not matchesRaw Then
                trial.ResultCode = SdkDimensionTrialResultCode.OkValueMatchesAfterScale
            Else
                trial.ResultCode = SdkDimensionTrialResultCode.FailUnsupportedGeometry
            End If

            _logger.Log("[SDKTEST][DIM_CREATED] method=" & trial.MethodName & " view=" & trial.ViewName & " result=" & trial.ResultCode.ToString())
            If trial.IsConnected Then _logger.Log("[SDKTEST][DIM_CONNECTED] method=" & trial.MethodName & " view=" & trial.ViewName)
            If trial.IsFloating Then _logger.Log("[SDKTEST][DIM_FLOATING] method=" & trial.MethodName & " view=" & trial.ViewName)
            If trial.IsVisible Then _logger.Log("[SDKTEST][DIM_VISIBLE] method=" & trial.MethodName & " view=" & trial.ViewName)
            _logger.Log("[SDKTEST][VALUE_CHECK] method=" & trial.MethodName &
                        " created=" & Fmt(trial.CreatedValue) &
                        " expectedSheet=" & Fmt(expectedSheetValue) &
                        " expectedModel=" & Fmt(trial.ExpectedModelValue) &
                        " ratio=" & Fmt(trial.ValueRatio) &
                        " delta=" & Fmt(trial.Delta) &
                        " transform=" & If(trial.TransformStatus, "") &
                        " placement=" & If(trial.PlacementStatus, "") &
                        " postPlace=" & If(trial.PostPlacementStatus, "") &
                        " trackStack=" & If(trial.TrackDistanceStatus, "") &
                        " lane=" & trial.StackLaneIndex.ToString(CultureInfo.InvariantCulture) &
                        " side=" & If(trial.PlacementSideUsed, "") &
                        " track=" & Fmt(trial.TrackDistanceApplied) &
                        " valueMode=" & If(trial.ValueExpectationMode, "") &
                        " proximityMode=" & If(trial.ProximityCoordMode, "") &
                        " dimRange=(" & Fmt(trial.DimRangeMinX) & "," & Fmt(trial.DimRangeMinY) & ")-(" & Fmt(trial.DimRangeMaxX) & "," & Fmt(trial.DimRangeMaxY) & ")" &
                        " sheetSafe=" & trial.DimRangeSheetSafe.ToString() &
                        " rawSafe=" & trial.DimRangeRawSafe.ToString() &
                        " degenerate=" & trial.DimRangeDegenerate.ToString())

            If trial.TransformStatus = "Ok" AndAlso trial.PlacementStatus = "Ok" AndAlso trial.DimRangeSheetSafe AndAlso
               Not trial.DimRangeDegenerate AndAlso
               String.Equals(If(trial.ProximityCoordMode, "Sheet"), "Sheet", StringComparison.OrdinalIgnoreCase) AndAlso
               trial.Created AndAlso trial.IsConnected AndAlso trial.IsVisible AndAlso
               Math.Abs(trial.CreatedValue) > 0.000001R AndAlso
               (trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisible OrElse
                trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisiblePlacementOk OrElse
                trial.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValueOkAfterScale) Then
                trial.RecommendedForEngine = "Candidate"
            Else
                trial.RecommendedForEngine = "No"
            End If
        End Sub

        Private Sub RegisterException(trial As SdkDimensionTrialRecord, ex As Exception)
            trial.ComHResult = ex.HResult
            trial.ComMessage = OneLine(ex.Message)
            trial.ResultCode = ClassifyComFailure(trial.MethodName, ex)
            trial.Notes = trial.ResultCode.ToString()
            _logger.Warn("[SDKTEST][COM_EXCEPTION] method=" & trial.MethodName &
                         " result=" & trial.ResultCode.ToString() &
                         " hresult=" & ex.HResult.ToString(CultureInfo.InvariantCulture) &
                         " error=" & ex.Message)
        End Sub

        Private Shared Sub AddTrial(docResult As SdkDimensionDocumentRunResult, trial As SdkDimensionTrialRecord)
            If docResult Is Nothing OrElse trial Is Nothing Then Return
            docResult.Trials.Add(trial)
            If trial.ResultCode.ToString().StartsWith("Fail", StringComparison.OrdinalIgnoreCase) Then
                docResult.TrialFailures += 1
            End If
            If trial.ComHResult.HasValue Then
                docResult.ComErrors += 1
            End If
        End Sub

        Private Shared Function FindFirstCircleObject(geom As DrawingViewGeometryInfo) As Object
            Dim circle = If(geom Is Nothing, Nothing, geom.Circles.FirstOrDefault())
            Return If(circle Is Nothing, Nothing, circle.Obj)
        End Function

        Private Shared Function FindExpectedCornerToCircle(rect As SdkRectangleCandidate, geom As DrawingViewGeometryInfo) As Double
            Dim circle = If(geom Is Nothing, Nothing, geom.Circles.FirstOrDefault())
            If rect Is Nothing OrElse circle Is Nothing Then Return Double.NaN
            Return Math.Sqrt(((circle.CenterX - rect.TopLeft.SheetX) ^ 2) + ((circle.CenterY - rect.TopLeft.SheetY) ^ 2))
        End Function

        Private Shared Function MapViewType(viewType As IntersectionViewType) As String
            Select Case viewType
                Case IntersectionViewType.IsometricView
                    Return "Isometric"
                Case IntersectionViewType.FlatView
                    Return "Flat"
                Case IntersectionViewType.MainView
                    Return "Primary"
                Case IntersectionViewType.DetailView
                    Return "Detail"
                Case IntersectionViewType.OrthographicView
                    Return "Orthographic"
                Case Else
                    Return "Unknown"
            End Select
        End Function

        Private Shared Function ReadDoubleProperty(instance As Object, propertyName As String) As Double
            If instance Is Nothing OrElse String.IsNullOrWhiteSpace(propertyName) Then Return Double.NaN
            Try
                Return Convert.ToDouble(CallByName(instance, propertyName, CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return Double.NaN
            End Try
        End Function

        Private Function TakeNextPlacementStack(view As SdkDimensionViewInfo) As Integer
            If view Is Nothing Then Return 0
            Dim key = view.ViewIndex.ToString(CultureInfo.InvariantCulture) & "|" & If(view.ViewName, "")
            Dim lane = 0
            If _viewPlacementStacks.ContainsKey(key) Then
                lane = _viewPlacementStacks(key)
            End If
            _viewPlacementStacks(key) = lane + 1
            Return lane
        End Function

        Private Shared Function ComputeRawViewEuclideanDistance(line As DrawingViewLineInfo,
                                                              circle As DrawingViewCircleInfo) As Double
            If line Is Nothing OrElse circle Is Nothing Then Return Double.NaN
            Dim lineMidX = (line.ViewX1 + line.ViewX2) * 0.5R
            Dim lineMidY = (line.ViewY1 + line.ViewY2) * 0.5R
            Dim dx = circle.ViewCenterX - lineMidX
            Dim dy = circle.ViewCenterY - lineMidY
            Return Math.Sqrt((dx * dx) + (dy * dy))
        End Function

        Private Shared Function ComputeSheetExpectedFromModel(expectedModel As Double,
                                                              scaleFactor As Double,
                                                              ptLine As SdkSheetPointTransformResult,
                                                              ptCircle As SdkSheetPointTransformResult) As Double
            If Not Double.IsNaN(expectedModel) AndAlso Not Double.IsNaN(scaleFactor) AndAlso scaleFactor > 0.0R Then
                Return expectedModel * scaleFactor
            End If
            If IsTransformUsable(ptLine) AndAlso IsTransformUsable(ptCircle) Then
                Dim dx = ptCircle.SheetX - ptLine.SheetX
                Dim dy = ptCircle.SheetY - ptLine.SheetY
                Return Math.Sqrt((dx * dx) + (dy * dy))
            End If
            Return Double.NaN
        End Function

        Private Shared Function ComputeExpectedModelValue(expectedSheetValue As Double, scaleFactor As Double) As Double
            If Double.IsNaN(expectedSheetValue) OrElse Double.IsNaN(scaleFactor) OrElse scaleFactor <= 0.0R Then Return Double.NaN
            Return expectedSheetValue / scaleFactor
        End Function

        Private Shared Function ValuesClose(left As Double, right As Double) As Boolean
            If Double.IsNaN(left) OrElse Double.IsNaN(right) Then Return False
            Return Math.Abs(left - right) <= 0.01R
        End Function

        Private Shared Function IsRadiusLikeMethod(methodName As String) As Boolean
            Return String.Equals(methodName, "AddRadius", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(methodName, "AddRadialDiameter", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function IsIntersectionDistanceMethod(methodName As String) As Boolean
            Return String.Equals(methodName, "AddDistanceIntersectionToIntersection", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(methodName, "AddDistanceIntersectionToObject", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(methodName, "AddDistanceObjectToIntersection", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(methodName, "AddDistanceBetweenObjects", StringComparison.OrdinalIgnoreCase) OrElse
                   String.Equals(methodName, "AddDistanceBetweenObjectsEX", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function ClassifyComFailure(methodName As String, ex As Exception) As SdkDimensionTrialResultCode
            Dim message = If(ex Is Nothing, "", ex.Message)
            Dim lower = message.ToLowerInvariant()
            If ex IsNot Nothing AndAlso (ex.HResult = &H80020005 OrElse lower.Contains("typemismatch") OrElse lower.Contains("disp_e_typemismatch")) Then
                If IsIntersectionDistanceMethod(methodName) Then
                    Return SdkDimensionTrialResultCode.ComTypeMismatch
                End If
                Return SdkDimensionTrialResultCode.FailComException
            End If
            If lower.Contains("número de parámetros") OrElse lower.Contains("numero de parametros") OrElse
               lower.Contains("parameter count") OrElse lower.Contains("parameters specified") Then
                If IsRadiusLikeMethod(methodName) Then
                    Return SdkDimensionTrialResultCode.SignaturePending
                End If
                Return SdkDimensionTrialResultCode.WrongParameterCount
            End If
            If lower.Contains("no es válida") AndAlso lower.Contains("integer") AndAlso lower.Contains("cadena") Then
                Return SdkDimensionTrialResultCode.SkippedUnknownMethod
            End If
            Return SdkDimensionTrialResultCode.FailComException
        End Function

        Private Shared Function TryCreateRadiusLikeDimension(dims As Dimensions,
                                                             methodName As String,
                                                             target As Object,
                                                             trial As SdkDimensionTrialRecord) As Dimension
            Dim refObj = TryGetReference(ResolveSdkObject(target))
            Return TryCast(InvokeDimensionsMethod(dims, methodName, If(refObj, ResolveSdkObject(target))), Dimension)
        End Function

        Private Shared Function TryGetReference(srcObj As Object) As Object
            If srcObj Is Nothing Then Return Nothing
            Try
                Return CallByName(srcObj, "Reference", CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Shared Function InvokeDimensionsMethod(dims As Dimensions,
                                                       methodName As String,
                                                       ParamArray args As Object()) As Object
            If dims Is Nothing Then Throw New ArgumentNullException(NameOf(dims))
            If String.IsNullOrWhiteSpace(methodName) Then Throw New ArgumentException("Nombre de metodo SDK vacio.", NameOf(methodName))

            Dim safeArgs = If(args, New Object() {})
            Try
                Return dims.GetType().InvokeMember(methodName,
                                                     BindingFlags.InvokeMethod,
                                                     Nothing,
                                                     dims,
                                                     safeArgs,
                                                     CultureInfo.InvariantCulture)
            Catch ex As TargetInvocationException
                If ex.InnerException IsNot Nothing Then Throw ex.InnerException
                Throw
            End Try
        End Function

        Private Shared Function SafeCount(collection As Object) As Integer
            If collection Is Nothing Then Return 0
            Try
                Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return 0
            End Try
        End Function

        Private Shared Function CallByNameSafe(instance As Object, memberName As String) As Object
            Try
                Return CallByName(instance, memberName, CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Shared Function SafeString(value As Object) As String
            Try
                Return Convert.ToString(value, CultureInfo.InvariantCulture)
            Catch
                Return String.Empty
            End Try
        End Function

        Private Shared Function ReadDimensionValue(dimObj As Dimension) As Double
            If dimObj Is Nothing Then Return Double.NaN
            Try
                Return Convert.ToDouble(CallByName(dimObj, "Value", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return Double.NaN
            End Try
        End Function

        Private Shared Function ExtractTrailingExpectedValue(args As Object()) As Double
            Dim values = args.OfType(Of NamedMetaArgument)().Where(Function(m) String.Equals(m.Name, "expectedValue", StringComparison.OrdinalIgnoreCase)).ToList()
            If values.Count = 0 Then Return Double.NaN
            Return Convert.ToDouble(values(0).Value, CultureInfo.InvariantCulture)
        End Function

        Private Shared Sub FillTrialMetadataFromArgs(trial As SdkDimensionTrialRecord, args As Object())
            For Each meta In args.OfType(Of NamedMetaArgument)()
                Select Case meta.Name.ToLowerInvariant()
                    Case "geometrya" : trial.GeometryAType = Convert.ToString(meta.Value, CultureInfo.InvariantCulture)
                    Case "geometryb" : trial.GeometryBType = Convert.ToString(meta.Value, CultureInfo.InvariantCulture)
                    Case "ia" : trial.IntersectionAType = Convert.ToString(meta.Value, CultureInfo.InvariantCulture)
                    Case "ib" : trial.IntersectionBType = Convert.ToString(meta.Value, CultureInfo.InvariantCulture)
                End Select
            Next
        End Sub

        Private Shared Function StripMetadataArgs(args As Object()) As Object()
            Return args.Where(Function(a) Not TypeOf a Is NamedMetaArgument).ToArray()
        End Function

        Private Shared Function SafeGitRead(command As String) As String
            Try
                Dim psi As New ProcessStartInfo("powershell", "-NoProfile -Command " & command) With {
                    .CreateNoWindow = True,
                    .UseShellExecute = False,
                    .RedirectStandardOutput = True,
                    .RedirectStandardError = True,
                    .WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
                }
                Using proc = Process.Start(psi)
                    Dim output = proc.StandardOutput.ReadToEnd()
                    proc.WaitForExit(3000)
                    Return output.Trim()
                End Using
            Catch
                Return String.Empty
            End Try
        End Function

        Private Shared Function OneLine(text As String) As String
            Return If(text, "").Replace(vbCr, " ").Replace(vbLf, " ").Trim()
        End Function

        Private Shared Sub RecomputeDocumentCounters(docResult As SdkDimensionDocumentRunResult)
            If docResult Is Nothing Then Return
            Dim trials = docResult.Trials
            docResult.DimensionsCreated = trials.Where(Function(t) t.Created).Count()
            docResult.DimensionsConnected = trials.Where(Function(t) t.IsConnected).Count()
            docResult.DimensionsVisible = trials.Where(Function(t) t.IsVisible).Count()
            docResult.DimensionsFloating = trials.Where(Function(t) t.IsFloating).Count()
            docResult.DimensionsCreatedButValueMismatch = trials.Where(Function(t) t.Created AndAlso
                (t.ResultCode = SdkDimensionTrialResultCode.OkCreatedValueWrong OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValuePendingScale)).Count()
            docResult.DimensionsValueOkAfterScale = trials.Where(Function(t) t.Created AndAlso
                (t.ResultCode = SdkDimensionTrialResultCode.OkValueMatchesAfterScale OrElse
                 t.ResultCode = SdkDimensionTrialResultCode.CreatedConnectedVisibleValueOkAfterScale)).Count()
            docResult.TrialFailures = trials.Where(Function(t) t.ResultCode.ToString().StartsWith("Fail", StringComparison.OrdinalIgnoreCase) AndAlso
                t.ResultCode <> SdkDimensionTrialResultCode.FailComTypeMismatch).Count()
            docResult.ComErrors = trials.Where(Function(t) t.ComHResult.HasValue).Count()
        End Sub

        Private Shared Sub PopulateViewCoordinateMetadata(info As SdkDimensionViewInfo, geom As DrawingViewGeometryInfo, scaleFactor As Double)
            If info Is Nothing OrElse geom Is Nothing Then Return
            info.SheetBBoxMinX = geom.MinX
            info.SheetBBoxMinY = geom.MinY
            info.SheetBBoxMaxX = geom.MaxX
            info.SheetBBoxMaxY = geom.MaxY

            Dim rawPoints As New List(Of Tuple(Of Double, Double))()
            For Each line In geom.Lines
                rawPoints.Add(Tuple.Create(line.ViewX1, line.ViewY1))
                rawPoints.Add(Tuple.Create(line.ViewX2, line.ViewY2))
            Next
            For Each circle In geom.Circles
                rawPoints.Add(Tuple.Create(circle.ViewCenterX, circle.ViewCenterY))
            Next
            For Each arc In geom.Arcs
                rawPoints.Add(Tuple.Create(arc.ViewCenterX, arc.ViewCenterY))
            Next
            rawPoints = rawPoints.Where(Function(p) Not Double.IsNaN(p.Item1) AndAlso Not Double.IsNaN(p.Item2)).ToList()
            If rawPoints.Count > 0 Then
                info.RawBBoxMinX = rawPoints.Min(Function(p) p.Item1)
                info.RawBBoxMinY = rawPoints.Min(Function(p) p.Item2)
                info.RawBBoxMaxX = rawPoints.Max(Function(p) p.Item1)
                info.RawBBoxMaxY = rawPoints.Max(Function(p) p.Item2)
            End If

            Dim statusParts As New List(Of String)()
            If Double.IsNaN(scaleFactor) OrElse scaleFactor <= 0.0R Then
                statusParts.Add("ScaleUnavailable")
            End If
            If rawPoints.Count = 0 OrElse Double.IsNaN(info.SheetBBoxMinX) Then
                statusParts.Add("RawSheetConversionUnavailable")
            Else
                Dim probeRawX = rawPoints(0).Item1
                Dim probeRawY = rawPoints(0).Item2
                Dim probeSheetX As Double = 0R
                Dim probeSheetY As Double = 0R
                If Not SdkDrawingViewCoordinateTransform.TryViewToSheet(info.ViewObject, probeRawX, probeRawY, probeSheetX, probeSheetY) Then
                    statusParts.Add("ViewToSheetProbeFailed")
                ElseIf Math.Abs(probeSheetX - info.SheetBBoxMinX) > Math.Max(Math.Abs(info.SheetBBoxMaxX - info.SheetBBoxMinX), 1.0R) * 5.0R Then
                    statusParts.Add("ViewToSheetProbeSuspect")
                ElseIf statusParts.Count = 0 Then
                    statusParts.Add("Ok")
                End If
            End If
            If statusParts.Count = 0 Then statusParts.Add("Ok")
            info.ConversionStatus = String.Join("|", statusParts)
        End Sub

        Private Shared Function ResolveSdkObject(target As Object) As Object
            Dim sdkObj As Object = target
            If TypeOf target Is DrawingViewLineInfo Then sdkObj = DirectCast(target, DrawingViewLineInfo).Obj
            If TypeOf target Is DrawingViewCircleInfo Then sdkObj = DirectCast(target, DrawingViewCircleInfo).Obj
            If TypeOf target Is DrawingViewArcInfo Then sdkObj = DirectCast(target, DrawingViewArcInfo).Obj
            Dim refObj = TryGetReference(sdkObj)
            Return If(refObj, sdkObj)
        End Function

        Private Shared Sub FillGeometryTrialPoints(trial As SdkDimensionTrialRecord, target As Object, view As SdkDimensionViewInfo)
            If trial Is Nothing OrElse target Is Nothing OrElse view Is Nothing Then Return
            Dim transform As SdkSheetPointTransformResult = Nothing
            If TypeOf target Is DrawingViewLineInfo Then
                transform = SdkDrawingViewCoordinateTransform.TryBuildLineProximityPoint(view.ViewObject, DirectCast(target, DrawingViewLineInfo), view)
            ElseIf TypeOf target Is DrawingViewCircleInfo Then
                transform = SdkDrawingViewCoordinateTransform.TryBuildCircleProximityPoint(view.ViewObject, DirectCast(target, DrawingViewCircleInfo), view)
            ElseIf TypeOf target Is DrawingViewArcInfo Then
                Dim arc = DirectCast(target, DrawingViewArcInfo)
                transform = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, arc.ViewCenterX, arc.ViewCenterY, view)
            End If
            If transform IsNot Nothing Then
                SdkDrawingViewCoordinateTransform.ApplyTransformToTrial(trial, "geometry", transform)
            End If
        End Sub

        Private Shared Function BuildProximityTransform(view As SdkDimensionViewInfo, target As Object) As SdkSheetPointTransformResult
            If view Is Nothing OrElse target Is Nothing Then
                Return New SdkSheetPointTransformResult With {.TransformStatus = "Invalid", .TransformSource = SdkCoordinateTransformSource.MissingTransform}
            End If
            If TypeOf target Is DrawingViewLineInfo Then
                Return SdkDrawingViewCoordinateTransform.TryBuildLineProximityPoint(view.ViewObject, DirectCast(target, DrawingViewLineInfo), view)
            End If
            If TypeOf target Is DrawingViewCircleInfo Then
                Return SdkDrawingViewCoordinateTransform.TryBuildCircleProximityPoint(view.ViewObject, DirectCast(target, DrawingViewCircleInfo), view)
            End If
            Return New SdkSheetPointTransformResult With {.TransformStatus = "Invalid", .TransformSource = SdkCoordinateTransformSource.MissingTransform, .Notes = "unsupported_geometry"}
        End Function

        Private Shared Function IsTransformUsable(transform As SdkSheetPointTransformResult) As Boolean
            Return transform IsNot Nothing AndAlso String.Equals(transform.TransformStatus, "Ok", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Function FinalizeSkippedTransform(trial As SdkDimensionTrialRecord,
                                                  ptA As SdkSheetPointTransformResult,
                                                  ptB As SdkSheetPointTransformResult) As SdkDimensionTrialRecord
            trial.ResultCode = SdkDimensionTrialResultCode.SkippedRawSheetTransformInvalid
            trial.PlacementStatus = "UnsafeSkipped"
            trial.TransformStatus = If(ptA Is Nothing, "Invalid", ptA.TransformStatus)
            If ptB IsNot Nothing AndAlso ptB.TransformStatus = "Invalid" Then trial.TransformStatus = "Invalid"
            trial.RecommendedForEngine = "No"
            _logger.Warn("[SDKTEST][TRANSFORM_SKIP] method=" & trial.MethodName &
                         " view=" & trial.ViewName &
                         " status=" & If(trial.TransformStatus, "") &
                         " rawA=(" & Fmt(trial.RawXA) & "," & Fmt(trial.RawYA) & ")" &
                         " sheetA=(" & Fmt(trial.SheetXA) & "," & Fmt(trial.SheetYA) & ")")
            Return trial
        End Function

        Private Sub LogTransformAttempt(methodName As String,
                                        viewName As String,
                                        ptA As SdkSheetPointTransformResult,
                                        ptB As SdkSheetPointTransformResult)
            _logger.Log("[SDKTEST][TRANSFORM] method=" & methodName &
                        " view=" & viewName &
                        " source=" & If(ptA Is Nothing, "", ptA.TransformSource.ToString()) &
                        " rawA=(" & Fmt(If(ptA Is Nothing, Double.NaN, ptA.RawX)) & "," & Fmt(If(ptA Is Nothing, Double.NaN, ptA.RawY)) & ")" &
                        " sheetA=(" & Fmt(If(ptA Is Nothing, Double.NaN, ptA.SheetX)) & "," & Fmt(If(ptA Is Nothing, Double.NaN, ptA.SheetY)) & ")" &
                        If(ptB Is Nothing, "",
                           " rawB=(" & Fmt(ptB.RawX) & "," & Fmt(ptB.RawY) & ") sheetB=(" & Fmt(ptB.SheetX) & "," & Fmt(ptB.SheetY) & ")") &
                        " status=" & If(ptA Is Nothing, "", ptA.TransformStatus))
        End Sub

        Private Shared Function DescribeGeometryType(target As Object) As String
            If TypeOf target Is DrawingViewLineInfo Then Return "DVLine2d"
            If TypeOf target Is DrawingViewCircleInfo Then Return "DVCircle2d"
            If TypeOf target Is DrawingViewArcInfo Then Return "DVArc2d"
            Return "Unknown"
        End Function

        Private Shared Function FirstExistingDirectory(candidates As IEnumerable(Of String)) As String
            For Each candidate In candidates
                If String.IsNullOrWhiteSpace(candidate) Then Continue For
                Try
                    Dim full = Path.GetFullPath(candidate)
                    If Directory.Exists(full) Then Return full
                Catch
                End Try
            Next
            Return String.Empty
        End Function

        Private Shared Function FormatBBox(minX As Double, minY As Double, maxX As Double, maxY As Double) As String
            Return "(" & Fmt(minX) & "," & Fmt(minY) & ")-(" & Fmt(maxX) & "," & Fmt(maxY) & ")"
        End Function

        Private Shared Function Fmt(value As Double) As String
            If Double.IsNaN(value) Then Return "NaN"
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function

        Private NotInheritable Class NamedMetaArgument
            Public Property Name As String
            Public Property Value As Object
        End Class

        Private Shared Function expectedValue(value As Double) As NamedMetaArgument
            Return New NamedMetaArgument With {.Name = "expectedValue", .Value = value}
        End Function

        Private Shared Function geometryA(value As String) As NamedMetaArgument
            Return New NamedMetaArgument With {.Name = "geometryA", .Value = value}
        End Function

        Private Shared Function geometryB(value As String) As NamedMetaArgument
            Return New NamedMetaArgument With {.Name = "geometryB", .Value = value}
        End Function

        Private Shared Function ia(value As String) As NamedMetaArgument
            Return New NamedMetaArgument With {.Name = "ia", .Value = value}
        End Function

        Private Shared Function ib(value As String) As NamedMetaArgument
            Return New NamedMetaArgument With {.Name = "ib", .Value = value}
        End Function
    End Class

End Namespace
