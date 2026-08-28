Imports System.Globalization
Imports System.IO
Imports System.Reflection
Imports SolidEdgeDraft
Imports SolidEdgePart

''' <summary>Utilidades compartidas para PSM: desarrollo/flat pattern y vistas de chapa.</summary>
Public NotInheritable Class PsmSheetMetalHelper
    Private Sub New()
    End Sub

    Public Shared Sub EnsureFlatPatternReady(app As Object,
                                             modelPath As String,
                                             Optional createIfMissing As Boolean = False,
                                             Optional log As Action(Of String) = Nothing)
        If app Is Nothing OrElse String.IsNullOrWhiteSpace(modelPath) Then Return
        If Not modelPath.EndsWith(".psm", StringComparison.OrdinalIgnoreCase) Then Return

        Dim doc As Object = Nothing
        Try
            Dim documents As Object = CallByName(app, "Documents", CallType.Get)
            doc = CallByName(documents, "Open", CallType.Method, modelPath)
            DoIdleSafe(app)

            Dim sm = TryCast(doc, SheetMetalDocument)
            If sm Is Nothing Then
                log?.Invoke("[PSM][FLAT][WARN] no SheetMetalDocument path=" & Path.GetFileName(modelPath))
                Return
            End If

            Dim count As Integer = 0
            Try
                count = sm.FlatPatternModels.Count
            Catch
            End Try

            If count <= 0 AndAlso createIfMissing Then
                log?.Invoke("[PSM][FLAT][CREATE][TRY] path=" & Path.GetFileName(modelPath))
                TryCreateMissingFlatPattern(sm, log)
                Try
                    count = sm.FlatPatternModels.Count
                Catch
                    count = 0
                End Try
                log?.Invoke("[PSM][FLAT][CREATE][COUNT] count=" & count.ToString(CultureInfo.InvariantCulture))
            End If

            Try : doc.UpdateAll() : Catch : End Try
            DoIdleSafe(app)
        Catch ex As Exception
            log?.Invoke("[PSM][FLAT][WARN] " & ex.Message)
        Finally
            Try
                If doc IsNot Nothing Then CallByName(doc, "Close", CallType.Method, False)
            Catch
            End Try
            DoIdleSafe(app)
        End Try
    End Sub

    Public Shared Function TryInsertFlatDrawingView(drawingViews As Object,
                                                    modelLink As Object,
                                                    scale As Double,
                                                    centerX As Double,
                                                    centerY As Double,
                                                    log As Action(Of String)) As Object
        If drawingViews Is Nothing OrElse modelLink Is Nothing Then Return Nothing

        Try
            Dim dvs = TryCast(drawingViews, DrawingViews)
            Dim link = TryCast(modelLink, ModelLink)
            If dvs IsNot Nothing AndAlso link IsNot Nothing Then
                Dim dv = CType(
                    dvs.AddSheetMetalView(
                        link,
                        ViewOrientationConstants.igTopView,
                        scale,
                        centerX,
                        centerY,
                        SheetMetalDrawingViewTypeConstants.seSheetMetalFlatView),
                    DrawingView)
                If dv IsNot Nothing Then
                    log?.Invoke("[FLAT][INSERT][OK] AddSheetMetalView seSheetMetalFlatView")
                    Return dv
                End If
            End If
        Catch ex As Exception
            log?.Invoke("[FLAT][INSERT][WARN] AddSheetMetalView " & ex.Message)
        End Try

        Dim flat As DrawingView = Nothing
        If TryCreateFlatViewByReflection(drawingViews, modelLink, scale, centerX, centerY, flat) AndAlso flat IsNot Nothing Then
            log?.Invoke("[FLAT][INSERT][OK] reflection")
            Return flat
        End If

        Return Nothing
    End Function

    Private Shared Sub TryCreateMissingFlatPattern(sm As SheetMetalDocument, log As Action(Of String))
        If sm Is Nothing Then Return

        Dim methodNames As String() = {
            "CreateFlatPattern",
            "GenerateFlatPattern",
            "CreateFlatPatternModel"
        }

        For Each methodName In methodNames
            Try
                CallByName(sm, methodName, CallType.Method)
                log?.Invoke("[PSM][FLAT][CREATE][OK] method=" & methodName)
                Return
            Catch
            End Try
        Next

        Try
            CallByName(sm.FlatPatternModels, "Add", CallType.Method)
            log?.Invoke("[PSM][FLAT][CREATE][OK] FlatPatternModels.Add")
        Catch ex As Exception
            log?.Invoke("[PSM][FLAT][CREATE][WARN] " & ex.Message)
        End Try
    End Sub

    Private Shared Function TryCreateFlatViewByReflection(drawingViews As Object,
                                                            modelLink As Object,
                                                            scale As Double,
                                                            centerX As Double,
                                                            centerY As Double,
                                                            ByRef flat As DrawingView) As Boolean
        flat = Nothing
        Dim dvs = TryCast(drawingViews, DrawingViews)
        Dim link = TryCast(modelLink, ModelLink)
        If dvs Is Nothing OrElse link Is Nothing Then Return False

        Dim argSets As Object()() = {
            New Object() {link, centerX, centerY, scale},
            New Object() {link, scale, centerX, centerY},
            New Object() {link, centerX, centerY},
            New Object() {link, CInt(ViewOrientationConstants.igTopView), scale, centerX, centerY}
        }

        Dim methods = dvs.GetType().GetMethods(BindingFlags.Instance Or BindingFlags.Public).
            Where(Function(mi)
                      Dim n = mi.Name
                      Return n.IndexOf("Develop", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                             n.IndexOf("Flat", StringComparison.OrdinalIgnoreCase) >= 0
                  End Function).ToList()

        For Each mi In methods
            Dim pc = mi.GetParameters().Length
            For Each args In argSets
                If args.Length <> pc Then Continue For
                Try
                    Dim obj = mi.Invoke(dvs, args)
                    flat = TryCast(obj, DrawingView)
                    If flat IsNot Nothing Then Return True
                Catch
                End Try
            Next
        Next

        Return False
    End Function

    Private Shared Sub DoIdleSafe(app As Object)
        If app Is Nothing Then Return
        Try : CallByName(app, "DoIdle", CallType.Method) : Catch : End Try
    End Sub
End Class
