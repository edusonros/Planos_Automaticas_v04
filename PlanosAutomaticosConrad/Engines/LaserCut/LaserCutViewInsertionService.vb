Option Strict Off

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports SolidEdgeDraft
Imports SolidEdgeFramework
Imports SolidEdgePart

''' <summary>Inserta vistas 1:1 en el plano de corte láser (portado de Planos_Automaticos-main).</summary>
Public NotInheritable Class LaserCutViewInsertionService
    Private Const RightRotRad As Double = 1.5707963267949
    Private Const LaserMainViewAspectRotate As Double = 2.5

    Private Sub New()
    End Sub

    Public Shared Function InsertLaserCutPieceView(app As Application,
                                                 draftDoc As DraftDocument,
                                                 sheet As Sheet,
                                                 modelPath As String,
                                                 templatePath As String,
                                                 insertX As Double,
                                                 insertY As Double,
                                                 scale As Double,
                                                 preferSheetMetalFlat As Boolean,
                                                 log As Action(Of String)) As DrawingView
        If app Is Nothing OrElse draftDoc Is Nothing OrElse sheet Is Nothing OrElse String.IsNullOrWhiteSpace(modelPath) Then Return Nothing

        Dim fullPath As String = Path.GetFullPath(modelPath.Trim())
        If Not File.Exists(fullPath) Then
            log?.Invoke("[LASER][VIEW][FAIL] file not found path=" & fullPath)
            Return Nothing
        End If

        Dim isPsm As Boolean = fullPath.EndsWith(".psm", StringComparison.OrdinalIgnoreCase)
        If isPsm Then EnsureFlatPatternReady(app, fullPath)

        Dim link As ModelLink = Nothing
        Try
            link = draftDoc.ModelLinks.Add(fullPath)
            DoIdleSafe(app)
        Catch ex As Exception
            log?.Invoke("[LASER][VIEW][FAIL] ModelLink " & ex.Message)
            Return Nothing
        End Try
        If link Is Nothing Then
            log?.Invoke("[LASER][VIEW][FAIL] ModelLink=null path=" & fullPath)
            Return Nothing
        End If

        Dim dvs As DrawingViews = sheet.DrawingViews
        Dim dv As DrawingView = Nothing
        If isPsm Then
            If preferSheetMetalFlat Then
                dv = TryInsertLaserPsmFlatView(app, dvs, link, scale, insertX, insertY, log)
                If dv Is Nothing Then
                    log?.Invoke("[LASER][VIEW][FALLBACK] PSM sin flat usable, probando vista principal")
                    dv = TryInsertLaserPsmMainView(app, dvs, link, fullPath, templatePath, scale, insertX, insertY, log)
                End If
            Else
                dv = TryInsertLaserPsmMainView(app, dvs, link, fullPath, templatePath, scale, insertX, insertY, log)
            End If
        Else
            dv = TryInsertLaserParMainView(app, dvs, link, fullPath, templatePath, scale, insertX, insertY, log)
        End If

        If dv Is Nothing Then Return Nothing

        SafeUpdateView(dv)
        DoIdleSafe(app)
        SafeUpdateView(dv)
        DoIdleSafe(app)

        Dim xmin As Double, ymin As Double, xmax As Double, ymax As Double
        If TryGetViewRange(dv, xmin, ymin, xmax, ymax) Then
            Dim w As Double = Math.Max(0.0R, xmax - xmin)
            Dim h As Double = Math.Max(0.0R, ymax - ymin)
            log?.Invoke("[LASER][VIEW][RANGE] w=" & w.ToString("0.0000", CultureInfo.InvariantCulture) &
                        " h=" & h.ToString("0.0000", CultureInfo.InvariantCulture))
            If w < 0.000001R OrElse h < 0.000001R Then
                log?.Invoke("[LASER][VIEW][FAIL] zero range path=" & Path.GetFileName(fullPath))
                Return Nothing
            End If
        Else
            log?.Invoke("[LASER][VIEW][WARN] no Range() path=" & Path.GetFileName(fullPath))
        End If

        log?.Invoke("[LASER][VIEW][ADD] file=" & Path.GetFileName(fullPath) & " scale=" & scale.ToString("0.####", CultureInfo.InvariantCulture))
        Return dv
    End Function

    Public Shared Function TryGetViewRangePublic(dv As DrawingView,
                                               ByRef xmin As Double,
                                               ByRef ymin As Double,
                                               ByRef xmax As Double,
                                               ByRef ymax As Double) As Boolean
        Return TryGetViewRange(dv, xmin, ymin, xmax, ymax)
    End Function

    Public Shared Sub MoveViewTopLeft(app As Application, dv As DrawingView, targetLeft As Double, targetTop As Double)
        If dv Is Nothing OrElse app Is Nothing Then Return
        If Not IsFiniteCoord(targetLeft) OrElse Not IsFiniteCoord(targetTop) Then Return

        Dim xmin As Double, ymin As Double, xmax As Double, ymax As Double
        If Not TryGetViewRange(dv, xmin, ymin, xmax, ymax) Then Return

        Dim left As Double = Math.Min(xmin, xmax)
        Dim top As Double = Math.Max(ymin, ymax)
        Dim ox As Double = 0, oy As Double = 0
        Try
            dv.GetOrigin(ox, oy)
            dv.SetOrigin(ox + (targetLeft - left), oy + (targetTop - top))
            DoIdleSafe(app)
        Catch
        End Try
    End Sub

    Public Shared Sub SafeUpdateView(dv As DrawingView)
        If dv Is Nothing Then Return
        Try : dv.Update() : Catch : End Try
    End Sub

    Public Shared Sub DoIdleSafe(app As Application)
        If app Is Nothing Then Return
        Try : app.DoIdle() : Catch : End Try
    End Sub

    Private Shared Function IsFiniteCoord(v As Double) As Boolean
        Return Not Double.IsNaN(v) AndAlso Not Double.IsInfinity(v)
    End Function

    Private Shared Sub EnsureFlatPatternReady(app As Application, modelPath As String)
        If Not modelPath.EndsWith(".psm", StringComparison.OrdinalIgnoreCase) Then Return

        Dim doc As Object = Nothing
        Try
            doc = app.Documents.Open(modelPath)
            Dim sm = TryCast(doc, SheetMetalDocument)
            If sm IsNot Nothing Then
                Try
                    Dim cnt As Integer = sm.FlatPatternModels.Count
                Catch
                End Try
            End If
            app.DoIdle()
            Try : doc.UpdateAll() : Catch : End Try
            app.DoIdle()
        Catch
        Finally
            Try
                If doc IsNot Nothing Then doc.Close(False)
            Catch
            End Try
            DoIdleSafe(app)
        End Try
    End Sub

    Private Shared Function TryInsertLaserPsmFlatView(app As Application,
                                                      dvs As DrawingViews,
                                                      link As ModelLink,
                                                      scale As Double,
                                                      insertX As Double,
                                                      insertY As Double,
                                                      log As Action(Of String)) As DrawingView
        Try
            Dim dv = CType(
                dvs.AddSheetMetalView(
                    link,
                    ViewOrientationConstants.igTopView,
                    scale,
                    insertX,
                    insertY,
                    SheetMetalDrawingViewTypeConstants.seSheetMetalFlatView),
                DrawingView)
            If dv IsNot Nothing Then
                log?.Invoke("[LASER][VIEW][INSERT] PSM flat AddSheetMetalView")
                Return dv
            End If
        Catch ex As Exception
            log?.Invoke("[LASER][VIEW][FAIL] PSM flat " & ex.Message)
        End Try

        Dim flat As DrawingView = Nothing
        If TryCreateFlatViewByReflection(dvs, link, scale, flat) AndAlso flat IsNot Nothing Then
            log?.Invoke("[LASER][VIEW][INSERT] PSM flat reflection")
            Return flat
        End If

        Return Nothing
    End Function

    Private Shared Function TryInsertLaserPsmMainView(app As Application,
                                                       dvs As DrawingViews,
                                                       link As ModelLink,
                                                       modelPath As String,
                                                       templatePath As String,
                                                       scale As Double,
                                                       insertX As Double,
                                                       insertY As Double,
                                                       log As Action(Of String)) As DrawingView
        Return TryInsertLaserDesignedMainView(app, dvs, link, modelPath, scale, insertX, insertY, isSheetMetal:=True, log)
    End Function

    Private Shared Function TryInsertLaserParMainView(app As Application,
                                                      dvs As DrawingViews,
                                                      link As ModelLink,
                                                      modelPath As String,
                                                      templatePath As String,
                                                      scale As Double,
                                                      insertX As Double,
                                                      insertY As Double,
                                                      log As Action(Of String)) As DrawingView
        Return TryInsertLaserDesignedMainView(app, dvs, link, modelPath, scale, insertX, insertY, isSheetMetal:=False, log)
    End Function

    Private Shared Function TryInsertLaserDesignedMainView(app As Application,
                                                           dvs As DrawingViews,
                                                           link As ModelLink,
                                                           modelPath As String,
                                                           scale As Double,
                                                           insertX As Double,
                                                           insertY As Double,
                                                           isSheetMetal As Boolean,
                                                           log As Action(Of String)) As DrawingView
        Dim dv As DrawingView = TryInsertLaserMainViewByLargestRange(
            app, dvs, link, modelPath, scale, insertX, insertY, isSheetMetal, usePartViewFallback:=False, log)
        If dv IsNot Nothing Then Return dv
        If isSheetMetal Then
            log?.Invoke("[LASER][VIEW][FALLBACK] PSM principal: reintento con AddPartView")
            Return TryInsertLaserMainViewByLargestRange(
                app, dvs, link, modelPath, scale, insertX, insertY, isSheetMetal:=False, usePartViewFallback:=True, log)
        End If
        Return Nothing
    End Function

    Private Shared Function TryInsertLaserMainViewByLargestRange(app As Application,
                                                                 dvs As DrawingViews,
                                                                 link As ModelLink,
                                                                 modelPath As String,
                                                                 scale As Double,
                                                                 insertX As Double,
                                                                 insertY As Double,
                                                                 isSheetMetal As Boolean,
                                                                 usePartViewFallback As Boolean,
                                                                 log As Action(Of String)) As DrawingView
        If dvs Is Nothing OrElse link Is Nothing Then Return Nothing

        Dim probeOris As Integer() = {
            CInt(ViewOrientationConstants.igFrontView),
            CInt(ViewOrientationConstants.igTopView),
            CInt(ViewOrientationConstants.igRightView),
            CInt(ViewOrientationConstants.igLeftView)
        }

        Dim bestView As DrawingView = Nothing
        Dim bestArea As Double = -1.0R
        Dim bestOri As Integer = probeOris(0)
        Dim bestW As Double = 0.0R
        Dim bestH As Double = 0.0R
        Dim kindTag As String = If(isSheetMetal AndAlso Not usePartViewFallback, "PSM", "PAR")

        For Each ori In probeOris
            Dim dv As DrawingView = Nothing
            Try
                If isSheetMetal AndAlso Not usePartViewFallback Then
                    dv = dvs.AddSheetMetalView(
                        link, ori, scale, insertX, insertY,
                        SheetMetalDrawingViewTypeConstants.seSheetMetalDesignedView)
                Else
                    dv = dvs.AddPartView(link, ori, scale, insertX, insertY, PartDrawingViewTypeConstants.sePartDesignedView)
                End If
                If dv Is Nothing Then Continue For

                ForceViewOrientationStandard(dv, ori)
                SafeUpdateView(dv)
                DoIdleSafe(app)

                Dim xmin As Double, ymin As Double, xmax As Double, ymax As Double
                If Not TryGetViewRange(dv, xmin, ymin, xmax, ymax) Then
                    Try : dv.Delete() : Catch : End Try
                    Continue For
                End If

                Dim w As Double = Math.Max(0.0R, Math.Abs(xmax - xmin))
                Dim h As Double = Math.Max(0.0R, Math.Abs(ymax - ymin))
                Dim area As Double = w * h
                If area < 0.000001R Then
                    Try : dv.Delete() : Catch : End Try
                    Continue For
                End If

                log?.Invoke("[LASER][VIEW][PROBE] " & kindTag & " ori=" & OriToConstantName(ori) &
                            " rangeW=" & w.ToString("0.0000", CultureInfo.InvariantCulture) &
                            " rangeH=" & h.ToString("0.0000", CultureInfo.InvariantCulture))

                If area > bestArea Then
                    If bestView IsNot Nothing Then
                        Try : bestView.Delete() : Catch : End Try
                    End If
                    bestView = dv
                    bestArea = area
                    bestOri = ori
                    bestW = w
                    bestH = h
                Else
                    Try : dv.Delete() : Catch : End Try
                End If
            Catch
                Try
                    If dv IsNot Nothing Then dv.Delete()
                Catch
                End Try
            End Try
        Next

        If bestView Is Nothing Then
            log?.Invoke("[LASER][VIEW][FAIL] " & kindTag & " principal sin range path=" & Path.GetFileName(modelPath))
            Return Nothing
        End If

        If bestW > 0.000001R AndAlso bestH >= LaserMainViewAspectRotate * bestW Then
            Try
                SafeSetRotationAngle(bestView, -RightRotRad)
                SafeUpdateView(bestView)
                DoIdleSafe(app)
                log?.Invoke("[LASER][VIEW][ROTATE] " & kindTag & " -90°")
            Catch
            End Try
        End If

        log?.Invoke("[LASER][VIEW][INSERT] " & kindTag & " principal WIN ori=" & OriToConstantName(bestOri) &
                    If(usePartViewFallback, " via=AddPartView", ""))
        Return bestView
    End Function

    Private Shared Function TryGetViewRange(dv As DrawingView,
                                            ByRef xmin As Double,
                                            ByRef ymin As Double,
                                            ByRef xmax As Double,
                                            ByRef ymax As Double) As Boolean
        xmin = 0 : ymin = 0 : xmax = 0 : ymax = 0
        Try
            dv.Range(xmin, ymin, xmax, ymax)
            Dim x1 = xmin, y1 = ymin, x2 = xmax, y2 = ymax
            xmin = Math.Min(x1, x2) : ymin = Math.Min(y1, y2)
            xmax = Math.Max(x1, x2) : ymax = Math.Max(y1, y2)
            Return True
        Catch
            Return False
        End Try
    End Function

    Private Shared Sub ForceViewOrientationStandard(dv As DrawingView, ori As Integer)
        If dv Is Nothing Then Return
        Try
            dv.SetViewOrientationStandard(CType(ori, ViewOrientationConstants))
        Catch
        End Try
    End Sub

    Private Shared Sub SafeSetRotationAngle(v As DrawingView, angleRad As Double)
        If v Is Nothing Then Return
        Try : v.SetRotationAngle(angleRad) : Catch : End Try
    End Sub

    Private Shared Function OriToConstantName(ori As Integer) As String
        Select Case CType(ori, ViewOrientationConstants)
            Case ViewOrientationConstants.igFrontView : Return "igFrontView"
            Case ViewOrientationConstants.igTopView : Return "igTopView"
            Case ViewOrientationConstants.igRightView : Return "igRightView"
            Case ViewOrientationConstants.igLeftView : Return "igLeftView"
            Case Else : Return "Ori(" & ori.ToString(CultureInfo.InvariantCulture) & ")"
        End Select
    End Function

    Private Shared Function TryCreateFlatViewByReflection(dvs As DrawingViews, modelLink As ModelLink, scale As Double, ByRef flat As DrawingView) As Boolean
        flat = Nothing
        Dim x As Double = 0.1, y As Double = 0.1
        Dim argSets As Object()() = {
            New Object() {modelLink, x, y, scale},
            New Object() {modelLink, scale, x, y},
            New Object() {modelLink, x, y},
            New Object() {modelLink, CInt(ViewOrientationConstants.igFrontView), scale, x, y}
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
End Class
