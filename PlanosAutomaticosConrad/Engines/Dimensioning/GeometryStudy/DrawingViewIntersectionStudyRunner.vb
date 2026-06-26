Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports SolidEdgeDraft

Namespace GeometryStudy

    Public Class DrawingViewIntersectionStudyRunner
        Private Shared ReadOnly DefaultDftPaths As String() = {
            "C:\PLANOS AUTOMATICOS salida y log buenos V00\Nueva carpeta (3)\1196.8985.S03.003.003  Chapa Bandeja Superior Final 43º .dft",
            "C:\PLANOS AUTOMATICOS salida y log buenos V00\Nueva carpeta (3)\1196.8985.S03.003.003  Chapa Bandeja Superior Final 43º _001.dft",
            "C:\PLANOS AUTOMATICOS salida y log buenos V00\Nueva carpeta (3)\1196.8985.S03.006 Chapa abovedada Bandeja Superior primera con agujero boca entrada 43º.dft",
            "C:\PLANOS AUTOMATICOS salida y log buenos V00\Nueva carpeta (3)\1196.8985.S03.006 Chapa abovedada Bandeja Superior primera con agujero boca entrada 43º_001.dft"
        }

        Private ReadOnly _logger As AppLogger

        Public Sub New(logger As AppLogger)
            _logger = If(logger, New AppLogger())
        End Sub

        Public Function RunConfiguredStudy() As IntersectionStudySuiteResult
            Return RunConfiguredStudy(DefaultDftPaths)
        End Function

        Public Function RunConfiguredStudy(sourcePaths As IEnumerable(Of String)) As IntersectionStudySuiteResult
            Dim suite As New IntersectionStudySuiteResult With {
                .OutputFolder = MasterOutputPathService.GetSessionFolder(),
                .GitRisk = "Laboratorio geometrico aislado, sin tocar motores productivos ni DFT originales."
            }
            Dim normalizedPaths = If(sourcePaths, Enumerable.Empty(Of String)()).
                Where(Function(path) Not String.IsNullOrWhiteSpace(path)).
                Select(Function(path) path.Trim()).
                Distinct(StringComparer.OrdinalIgnoreCase).
                ToList()

            PopulateGitSnapshot(suite)
            _logger.Log("[INTERSECT][START]")
            _logger.Log("[INTERSECT][SOURCE_COUNT] " & normalizedPaths.Count.ToString(CultureInfo.InvariantCulture))

            Dim session As New SolidEdgeSession(_logger)
            Try
                If Not session.Connect(True) Then Return suite
                For Each dftPath In normalizedPaths
                    suite.DftResults.Add(ProcessDft(session.ApplicationObject, dftPath))
                Next
            Finally
                session.Disconnect()
            End Try

            Directory.CreateDirectory(suite.OutputFolder)
            For Each item In suite.DftResults.Where(Function(d) d IsNot Nothing)
                DrawingViewIntersectionReportWriter.WriteDftArtifacts(item, suite.OutputFolder)
            Next
            DrawingViewIntersectionReportWriter.WriteGlobalSummary(suite, suite.OutputFolder)
            suite.Success = suite.DftResults.Any(Function(d) d IsNot Nothing AndAlso d.Exists)
            Return suite
        End Function

        Private Function ProcessDft(app As Object, dftPath As String) As IntersectionStudyDftResult
            Dim result As New IntersectionStudyDftResult With {
                .DftOriginal = dftPath,
                .Exists = File.Exists(dftPath)
            }

            _logger.Log("[INTERSECT][DFT] path=" & dftPath & " exists=" & result.Exists.ToString())
            If Not result.Exists Then
                result.Notes.Add("DFT_NOT_FOUND")
                Return result
            End If

            Try
                result.DftPath = MasterOutputPathService.CopySourceToSession(dftPath)
                result.SequenceNumber = 0
                _logger.Log("[INTERSECT][DFT_COPY] -> " & result.DftPath)
            Catch ex As Exception
                result.Notes.Add("DFT_COPY_FAIL: " & ex.Message)
                Return result
            End Try

            Dim draft As DraftDocument = Nothing
            Try
                draft = CType(CallByName(CallByName(app, "Documents", CallType.Get), "Open", CallType.Method, result.DftPath), DraftDocument)
                Dim sheets As Object = CallByName(draft, "Sheets", CallType.Get)
                Dim sheetCount As Integer = SafeCount(sheets)
                For i As Integer = 1 To sheetCount
                    Dim sheet As Sheet = Nothing
                    Try : sheet = CType(sheets.Item(i), Sheet) : Catch : sheet = Nothing : End Try
                    If sheet Is Nothing Then Continue For
                    result.SheetsProcessed += 1
                    _logger.Log("[INTERSECT][SHEET] name=" & SafeString(CallByName(sheet, "Name", CallType.Get)))
                    ProcessSheet(result, sheet)
                Next
            Catch ex As Exception
                result.Notes.Add("[INTERSECT][ERROR] " & ex.Message)
            Finally
                Try
                    If draft IsNot Nothing Then draft.Activate()
                Catch
                End Try
            End Try

            result.GeometryElements = result.Views.Sum(Function(v) v.GeometryElements.Count)
            result.IntersectionsDetected = result.Views.Sum(Function(v) v.Intersections.Count)
            result.UsefulIntersections = result.Views.Sum(Function(v) v.Intersections.Where(Function(ii) ii.Quality <> IntersectionQuality.Rejected).Count())
            result.RejectedIntersections = result.Views.Sum(Function(v) v.Intersections.Where(Function(ii) ii.Quality = IntersectionQuality.Rejected).Count())
            result.RectanglesDetected = result.Views.Sum(Function(v) v.Rectangles.Count)
            result.CandidatesDetected = result.Views.Sum(Function(v) v.DimensionCandidates.Count)
            Return result
        End Function

        Private Sub ProcessSheet(result As IntersectionStudyDftResult, sheet As Sheet)
            Dim drawingViews As Object = Nothing
            Try : drawingViews = CallByName(sheet, "DrawingViews", CallType.Get) : Catch : drawingViews = Nothing : End Try
            Dim viewCount As Integer = SafeCount(drawingViews)
            For i As Integer = 1 To viewCount
                Dim viewObj As Object = Nothing
                Try : viewObj = drawingViews.Item(i) : Catch : viewObj = Nothing : End Try
                If viewObj Is Nothing Then Continue For

                _logger.Log("[INTERSECT][VIEW_SCAN] index=" & i.ToString(CultureInfo.InvariantCulture))
                Dim geom = DrawingViewGeometryExtractor.Extract(viewObj, _logger)
                Dim viewName = SafeString(CallByNameSafe(viewObj, "Name"))
                Dim posX = ReadDouble(viewObj, "OriginX")
                Dim posY = ReadDouble(viewObj, "OriginY")
                Dim scale = ReadDouble(viewObj, "ScaleFactor")
                Dim viewType = DrawingViewIntersectionClassifier.ClassifyView(viewName, geom, posX, posY)

                Dim record As New IntersectionStudyViewRecord With {
                    .DftPath = result.DftPath,
                    .SheetName = SafeString(CallByName(sheet, "Name", CallType.Get)),
                    .ViewIndex = i,
                    .ViewName = viewName,
                    .PositionX = posX,
                    .PositionY = posY,
                    .Scale = scale,
                    .ViewObject = viewObj,
                    .GeometryInfo = geom,
                    .ViewType = viewType,
                    .IsDimensionable = (geom IsNot Nothing AndAlso viewType <> IntersectionViewType.IsometricView)
                }

                If geom IsNot Nothing Then
                    record.Width = geom.Width
                    record.Height = geom.Height
                    record.LinesCount = geom.Lines.Count
                    record.ArcsCount = geom.Arcs.Count
                    record.CirclesCount = geom.Circles.Count
                    record.EllipsesCount = SafeCount(CallByNameSafe(viewObj, "DVEllipses2d"))
                    record.HorizontalLinesCount = geom.Lines.Where(Function(l) String.Equals(l.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase)).Count()
                    record.VerticalLinesCount = geom.Lines.Where(Function(l) String.Equals(l.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase)).Count()
                    record.InclinedLinesCount = geom.Lines.Where(Function(l) String.Equals(l.Orientation, "Inclined", StringComparison.OrdinalIgnoreCase)).Count()
                    record.InclinedLinesRatio = If(record.LinesCount > 0, CDbl(record.InclinedLinesCount) / CDbl(record.LinesCount), 0R)
                End If

                record.InclusionReason = If(record.IsDimensionable, "dimensionable", If(viewType = IntersectionViewType.IsometricView, "excluded_isometric", "no_valid_geometry"))
                _logger.Log("[INTERSECT][VIEW_CLASSIFY] name=" & record.ViewName & " type=" & record.ViewType.ToString() & " include=" & record.IsDimensionable.ToString())
                result.Views.Add(record)

                If Not record.IsDimensionable Then
                    result.ViewsExcluded += 1
                    Continue For
                End If

                result.ViewsProcessed += 1
                record.GeometryElements = DrawingViewIntersectionDetector.BuildGeometryElements(result.DftPath, record.SheetName, record, _logger)
                Dim tolerance As Double = Math.Max(Math.Max(record.Width, record.Height) * 0.005R, 0.001R)
                record.Intersections = DrawingViewIntersectionDetector.DetectIntersections(record, tolerance, _logger)
                record.Rectangles = DrawingViewIntersectionDetector.DetectRectangles(record, tolerance, _logger)
                record.DimensionCandidates = DrawingViewDimensionCandidateBuilder.BuildCandidates(record, _logger)
            Next
        End Sub

        Private Sub PopulateGitSnapshot(suite As IntersectionStudySuiteResult)
            suite.BranchName = SafeGitRead("git -c safe.directory=C:/Users/Tecnica4/Planos_Automaticos_v03 branch --show-current")
            suite.GitStatusSummary = SafeGitRead("git -c safe.directory=C:/Users/Tecnica4/Planos_Automaticos_v03 status --short")
        End Sub

        Private Shared Function SafeCount(collection As Object) As Integer
            If collection Is Nothing Then Return 0
            Try
                Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return 0
            End Try
        End Function

        Private Shared Function SafeString(value As Object) As String
            Try
                Return Convert.ToString(value, CultureInfo.InvariantCulture)
            Catch
                Return String.Empty
            End Try
        End Function

        Private Shared Function CallByNameSafe(instance As Object, memberName As String) As Object
            Try
                Return CallByName(instance, memberName, CallType.Get)
            Catch
                Return Nothing
            End Try
        End Function

        Private Shared Function ReadDouble(instance As Object, memberName As String) As Double
            Try
                Return Convert.ToDouble(CallByName(instance, memberName, CallType.Get), CultureInfo.InvariantCulture)
            Catch
                Return Double.NaN
            End Try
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
    End Class

End Namespace
