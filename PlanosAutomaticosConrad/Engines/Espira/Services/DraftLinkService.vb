Option Strict On

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports SolidEdgeDraft
Imports SolidEdgeFramework

Namespace EspiraConrad_Automatizacion.Services
    Public Class DraftLinkService
        Private Const ENABLE_FINAL_LAYOUT_FIT As Boolean = False
        Private Shared ReadOnly NormalizedScales As Double() =
            New Double() {1.0R, 0.75R, 0.5R, 0.4R, 0.333R, 0.25R, 0.2R, 0.15R, 0.1R, 0.075R, 0.05R}

        Private ReadOnly _log As LogService

        Public Sub New(log As LogService)
            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            _log = log
        End Sub

        Public Function CreateDraftFromTemplate(application As SolidEdgeFramework.Application,
                                                templatePath As String,
                                                outputPath As String) As SolidEdgeDraft.DraftDocument
            If application Is Nothing Then
                Throw New ArgumentNullException(NameOf(application))
            End If

            If String.IsNullOrWhiteSpace(templatePath) Then
                Throw New ArgumentException("La ruta de la plantilla DFT es obligatoria.", NameOf(templatePath))
            End If

            If Not File.Exists(templatePath) Then
                Throw New FileNotFoundException("No se encontro la plantilla DFT.", templatePath)
            End If

            If String.IsNullOrWhiteSpace(outputPath) Then
                Throw New ArgumentException("La ruta de salida DFT es obligatoria.", NameOf(outputPath))
            End If

            EnsureOutputDirectory(outputPath)

            Try
                _log.Write("Template=" & templatePath, "DFT", "CREATE", "TRY")

                Dim documents As SolidEdgeFramework.Documents = application.Documents
                Dim draftDocument As SolidEdgeDraft.DraftDocument =
                    CType(documents.Open(templatePath), SolidEdgeDraft.DraftDocument)

                application.DoIdle()
                _log.Write("Template abierto", "DFT", "CREATE", "OK")

                _log.Write("Path=" & outputPath, "DFT", "SAVEAS", "TRY")
                draftDocument.SaveAs(outputPath)
                application.DoIdle()
                _log.Write("Path=" & outputPath, "DFT", "SAVEAS", "OK")

                Return draftDocument
            Catch ex As COMException
                _log.WriteComError("DFT", "CREATE_OR_SAVEAS", ex)
                Throw
            Catch ex As Exception
                _log.WriteError("DFT", "CREATE_OR_SAVEAS", ex)
                Throw
            End Try
        End Function

        Public Sub LinkDraftForMeasurement(dftDoc As SolidEdgeDraft.DraftDocument,
                                           generatedEspiraParPath As String,
                                           application As SolidEdgeFramework.Application)
            _log.Write("Enlace inicial para medición", "DFT", "LINK", "PHASE1", "START")
            _log.Write(generatedEspiraParPath, "DFT", "LINK", "TARGET_ESPIRA_PAR")

            If dftDoc Is Nothing Then
                Throw New ArgumentNullException(NameOf(dftDoc))
            End If

            If String.IsNullOrWhiteSpace(generatedEspiraParPath) OrElse Not File.Exists(generatedEspiraParPath) Then
                _log.Write("No existe el PAR principal generado: " & generatedEspiraParPath, "DFT", "LINK", "ERROR")
                Throw New FileNotFoundException("No existe el PAR principal generado.", generatedEspiraParPath)
            End If

            Dim modelLinks As SolidEdgeDraft.ModelLinks = CType(dftDoc.ModelLinks, SolidEdgeDraft.ModelLinks)

            LogModelLinks(modelLinks, "LIST")

            If modelLinks.Count = 0 Then
                _log.Write("No se han encontrado ModelLinks en el DFT", "DFT", "LINK", "WARN")
                Throw New InvalidOperationException("No se han encontrado ModelLinks en el DFT.")
            End If

            Dim replacedCount As Integer = ReplaceMeasurementModelLinks(modelLinks,
                                                                        generatedEspiraParPath,
                                                                        application)

            If replacedCount = 0 Then
                _log.Write("No se ha encontrado enlace antiguo a Espira.par", "DFT", "LINK", "WARN")
                Throw New InvalidOperationException("No se ha encontrado enlace antiguo a Espira.par.")
            End If

            VerifyModelLinks(modelLinks)
            UpdateDraftViews(dftDoc, modelLinks, application)
        End Sub

        Public Sub LinkDraftToGeneratedParts(dftDoc As SolidEdgeDraft.DraftDocument,
                                             generatedEspiraParPath As String,
                                             generatedCorteParPath As String,
                                             application As SolidEdgeFramework.Application,
                                             measurementView As SolidEdgeDraft.DrawingView,
                                             restoreMeasurementView As Action)
            _log.Write("Enlace final con PAR de corte", "DFT", "LINK", "PHASE2", "START")
            _log.Write(generatedEspiraParPath, "DFT", "LINK", "TARGET_ESPIRA_PAR")
            _log.Write(generatedCorteParPath, "DFT", "LINK", "TARGET_CORTE_PAR")

            If dftDoc Is Nothing Then
                Throw New ArgumentNullException(NameOf(dftDoc))
            End If

            If String.IsNullOrWhiteSpace(generatedEspiraParPath) OrElse Not File.Exists(generatedEspiraParPath) Then
                _log.Write("No existe el PAR principal generado: " & generatedEspiraParPath, "DFT", "LINK", "ERROR")
                Throw New FileNotFoundException("No existe el PAR principal generado.", generatedEspiraParPath)
            End If

            If String.IsNullOrWhiteSpace(generatedCorteParPath) OrElse Not File.Exists(generatedCorteParPath) Then
                _log.Write("No existe el PAR de corte generado: " & generatedCorteParPath, "DFT", "LINK", "ERROR")
                Throw New FileNotFoundException("No existe el PAR de corte generado.", generatedCorteParPath)
            End If

            Dim modelLinks As SolidEdgeDraft.ModelLinks = CType(dftDoc.ModelLinks, SolidEdgeDraft.ModelLinks)
            Dim linkCount As Integer = modelLinks.Count

            LogModelLinks(modelLinks, "LIST")

            If linkCount = 0 Then
                _log.Write("No se han encontrado ModelLinks en el DFT", "DFT", "LINK", "WARN")
                Throw New InvalidOperationException("No se han encontrado ModelLinks en el DFT.")
            End If

            Dim replacedCount As Integer = ReplaceTemplateModelLinks(modelLinks,
                                                                      generatedEspiraParPath,
                                                                      generatedCorteParPath,
                                                                      application)

            If replacedCount = 0 Then
                _log.Write("No se han encontrado enlaces antiguos a Espira.par ni Espira_corte.par", "DFT", "LINK", "WARN")
                Throw New InvalidOperationException("No se han encontrado enlaces antiguos a Espira.par ni Espira_corte.par.")
            End If

            Dim refreshedModelLinks As SolidEdgeDraft.ModelLinks =
                CType(dftDoc.ModelLinks, SolidEdgeDraft.ModelLinks)

            If Not VerifyGeneratedModelLinks(refreshedModelLinks,
                                             generatedEspiraParPath,
                                             generatedCorteParPath) Then
                Throw New InvalidOperationException("El DFT no ha quedado enlazado a los PAR generados.")
            End If

            If restoreMeasurementView IsNot Nothing Then
                restoreMeasurementView.Invoke()
            End If

            UpdateDraftViews(dftDoc, refreshedModelLinks, application)
            FitViewsToA4Vertical(dftDoc, measurementView)

            _log.Write("Guardando DFT final", "DFT", "SAVE", "TRY")
            dftDoc.Save()
            If application IsNot Nothing Then
                application.DoIdle()
            End If
            _log.Write(String.Empty, "DFT", "SAVE", "OK")
            _log.Write("DFT enlazado correctamente con PAR principal y PAR de corte", "DFT", "LINK", "OK")
        End Sub

        Public Function RecreateFinalDraftFromTemplate(application As SolidEdgeFramework.Application,
                                                       templatePath As String,
                                                       outputPath As String,
                                                       measurementDraftDocument As SolidEdgeDraft.DraftDocument,
                                                       generatedEspiraParPath As String,
                                                       generatedCorteParPath As String) As SolidEdgeDraft.DraftDocument
            _log.Write("Motivo=Relink phase2 in-place falló", "DFT", "FINAL_RECREATE", "TRY")

            TryCloseDraftWithoutSaving(measurementDraftDocument, application)

            If File.Exists(outputPath) Then
                File.Delete(outputPath)
            End If

            Dim finalDraft As SolidEdgeDraft.DraftDocument =
                CreateDraftFromTemplate(application, templatePath, outputPath)
            _log.Write(String.Empty, "DFT", "FINAL_RECREATE", "CREATE_FROM_TEMPLATE", "OK")

            Dim modelLinks As SolidEdgeDraft.ModelLinks =
                CType(finalDraft.ModelLinks, SolidEdgeDraft.ModelLinks)

            _log.Write(String.Empty, "DFT", "FINAL_RECREATE", "LINK_BOTH", "TRY")
            ReplaceTemplateModelLinks(modelLinks,
                                      generatedEspiraParPath,
                                      generatedCorteParPath,
                                      application)

            If Not VerifyGeneratedModelLinks(CType(finalDraft.ModelLinks, SolidEdgeDraft.ModelLinks),
                                             generatedEspiraParPath,
                                             generatedCorteParPath) Then
                Throw New InvalidOperationException("El DFT final recreado no ha quedado enlazado a los PAR generados.")
            End If

            _log.Write(String.Empty, "DFT", "FINAL_RECREATE", "LINK_BOTH", "OK")
            UpdateDraftViews(finalDraft, CType(finalDraft.ModelLinks, SolidEdgeDraft.ModelLinks), application)

            _log.Write(String.Empty, "DFT", "FINAL_RECREATE", "SAVE", "TRY")
            finalDraft.Save()

            If application IsNot Nothing Then
                application.DoIdle()
            End If

            _log.Write(String.Empty, "DFT", "FINAL_RECREATE", "SAVE", "OK")
            Return finalDraft
        End Function

        Public Function CreateCleanFinalDraftFromTemplate(application As SolidEdgeFramework.Application,
                                                         templatePath As String,
                                                         outputPath As String,
                                                         measurementDraftDocument As SolidEdgeDraft.DraftDocument,
                                                         generatedEspiraParPath As String,
                                                         generatedCorteParPath As String) As SolidEdgeDraft.DraftDocument
            _log.Write("Template=" & templatePath, "DFT", "FINAL", "CREATE", "TRY")
            TryCloseDraftWithoutSaving(measurementDraftDocument, application)

            If File.Exists(outputPath) Then
                File.Delete(outputPath)
            End If

            Dim finalDraft As SolidEdgeDraft.DraftDocument =
                CreateDraftFromTemplate(application, templatePath, outputPath)
            _log.Write(String.Empty, "DFT", "FINAL", "CREATE", "OK")

            _log.Write(String.Empty, "DFT", "FINAL", "LINK", "TRY")
            Dim modelLinks As SolidEdgeDraft.ModelLinks =
                CType(finalDraft.ModelLinks, SolidEdgeDraft.ModelLinks)
            ReplaceTemplateModelLinks(modelLinks,
                                      generatedEspiraParPath,
                                      generatedCorteParPath,
                                      application)

            If Not VerifyGeneratedModelLinks(CType(finalDraft.ModelLinks, SolidEdgeDraft.ModelLinks),
                                             generatedEspiraParPath,
                                             generatedCorteParPath) Then
                Throw New InvalidOperationException("El DFT final limpio no ha quedado enlazado a los PAR generados.")
            End If

            UpdateDraftViews(finalDraft, CType(finalDraft.ModelLinks, SolidEdgeDraft.ModelLinks), application)
            _log.Write(String.Empty, "DFT", "FINAL", "VIEWS", "UPDATE", "OK")

            ApplyNormalizedFinalLayout(finalDraft,
                                       generatedEspiraParPath,
                                       generatedCorteParPath,
                                       application)

            _log.Write("Guardando DFT final ajustado", "DFT", "SAVE", "TRY")
            finalDraft.Save()

            If application IsNot Nothing Then
                application.DoIdle()
            End If

            _log.Write("Path=" & outputPath, "DFT", "SAVE", "OK")
            Return finalDraft
        End Function

        Public Function ExportPdf(finalDraft As SolidEdgeDraft.DraftDocument,
                                  pdfPath As String,
                                  application As SolidEdgeFramework.Application) As String
            If finalDraft Is Nothing Then
                Throw New ArgumentNullException(NameOf(finalDraft))
            End If

            EnsureOutputDirectory(pdfPath)

            If File.Exists(pdfPath) Then
                File.Delete(pdfPath)
            End If

            _log.Write("Source=DFT final Target=" & pdfPath, "PDF", "EXPORT", "TRY")
            finalDraft.SaveAs(pdfPath)

            If application IsNot Nothing Then
                application.DoIdle()
            End If

            If Not File.Exists(pdfPath) Then
                Throw New FileNotFoundException("No se ha generado el PDF.", pdfPath)
            End If

            _log.Write("Path=" & pdfPath, "PDF", "EXPORT", "OK")
            _log.Write("Path=" & pdfPath, "PDF", "VERIFY", "OK")
            Return pdfPath
        End Function

        Public Function ExportCorteDxf1To1(application As SolidEdgeFramework.Application,
                                           dxfTemplatePath As String,
                                           tempDftPath As String,
                                           generatedCorteParPath As String,
                                           dxfPath As String) As String
            If application Is Nothing Then
                Throw New ArgumentNullException(NameOf(application))
            End If

            If String.IsNullOrWhiteSpace(generatedCorteParPath) OrElse Not File.Exists(generatedCorteParPath) Then
                Throw New FileNotFoundException("No existe el PAR de corte para DXF.", generatedCorteParPath)
            End If

            EnsureOutputDirectory(tempDftPath)
            EnsureOutputDirectory(dxfPath)

            If File.Exists(tempDftPath) Then
                File.Delete(tempDftPath)
            End If

            If File.Exists(dxfPath) Then
                File.Delete(dxfPath)
            End If

            Dim dxfDraft As SolidEdgeDraft.DraftDocument = Nothing

            Try
                _log.Write("Template=" & dxfTemplatePath, "DXF", "CREATE_DFT", "TRY")

                If Not String.IsNullOrWhiteSpace(dxfTemplatePath) AndAlso File.Exists(dxfTemplatePath) Then
                    dxfDraft = CreateDraftFromTemplate(application, dxfTemplatePath, tempDftPath)
                Else
                    _log.Write("No existe DXF_LIMPIO.dft; se crea un Draft temporal con plantilla normal de Solid Edge",
                               "DXF", "CREATE_DFT", "WARN")
                    dxfDraft = CType(application.Documents.Add("SolidEdge.DraftDocument"), SolidEdgeDraft.DraftDocument)
                    application.DoIdle()
                    dxfDraft.SaveAs(tempDftPath)
                    application.DoIdle()
                End If

                _log.Write(String.Empty, "DXF", "CREATE_DFT", "OK")

                Dim modelLinks As SolidEdgeDraft.ModelLinks =
                    CType(dxfDraft.ModelLinks, SolidEdgeDraft.ModelLinks)
                Dim corteLink As SolidEdgeDraft.ModelLink = modelLinks.Add(generatedCorteParPath)
                Dim sheet As SolidEdgeDraft.Sheet =
                    CType(CType(dxfDraft.Sheets, SolidEdgeDraft.Sheets).Item(1), SolidEdgeDraft.Sheet)
                Dim drawingViews As SolidEdgeDraft.DrawingViews =
                    CType(sheet.DrawingViews, SolidEdgeDraft.DrawingViews)

                _log.Write("Model=" & generatedCorteParPath & " Scale=1.0", "DXF", "VIEW", "ADD", "TRY")
                Dim corteView As SolidEdgeDraft.DrawingView =
                    drawingViews.AddPartView(corteLink,
                                             SolidEdgeDraft.ViewOrientationConstants.igTopView,
                                             1.0R,
                                             0.1R,
                                             0.1R,
                                             SolidEdgeDraft.PartDrawingViewTypeConstants.sePartDesignedView)
                corteView.Update()
                corteView.ForceUpdate()
                _log.Write("Scale=" & FormatNumber(corteView.ScaleFactor), "DXF", "VIEW", "ADD", "OK")

                _log.Write("Path=" & dxfPath, "DXF", "EXPORT", "TRY")
                dxfDraft.SaveAs(dxfPath)
                application.DoIdle()

                If Not File.Exists(dxfPath) Then
                    Throw New FileNotFoundException("No se ha generado el DXF.", dxfPath)
                End If

                _log.Write("Path=" & dxfPath, "DXF", "EXPORT", "OK")
                _log.Write("Existe archivo DXF", "DXF", "VERIFY", "OK")

                If Math.Abs(corteView.ScaleFactor - 1.0R) > 0.000001R Then
                    Throw New InvalidOperationException("La vista usada para DXF no está a escala 1:1.")
                End If

                _log.Write("Vista exportada a escala 1:1", "DXF", "VERIFY", "SCALE", "OK")
                Return dxfPath
            Finally
                TryCloseDraftWithoutSaving(dxfDraft, application)

                Try
                    If File.Exists(tempDftPath) Then
                        File.Delete(tempDftPath)
                    End If
                Catch ex As Exception
                    _log.Write("Path=" & tempDftPath & " Message=" & ex.Message,
                               "DXF", "CREATE_DFT", "TEMP_DELETE", "WARN")
                End Try
            End Try
        End Function

        Public Sub VerifyFinalOutputs(dftDoc As SolidEdgeDraft.DraftDocument,
                                      generatedEspiraParPath As String,
                                      generatedCorteParPath As String,
                                      generatedDftPath As String)
            VerifyGeneratedFileExists(generatedEspiraParPath, "ESPIRA_PAR")
            VerifyGeneratedFileExists(generatedCorteParPath, "CORTE_PAR")
            VerifyGeneratedFileExists(generatedDftPath, "DFT")

            If dftDoc Is Nothing Then
                Throw New InvalidOperationException("No hay DFT abierto para verificar enlaces finales.")
            End If

            If Not VerifyGeneratedModelLinks(CType(dftDoc.ModelLinks, SolidEdgeDraft.ModelLinks),
                                             generatedEspiraParPath,
                                             generatedCorteParPath) Then
                Throw New InvalidOperationException("El DFT final no ha quedado enlazado a los PAR generados.")
            End If
        End Sub

        Public Sub VerifyFinalPackage(dftDoc As SolidEdgeDraft.DraftDocument,
                                      generatedEspiraParPath As String,
                                      generatedCorteParPath As String,
                                      generatedDftPath As String,
                                      generatedPdfPath As String,
                                      generatedDxfPath As String,
                                      dxfScaleOneToOne As Boolean)
            VerifyFinalOutputs(dftDoc,
                               generatedEspiraParPath,
                               generatedCorteParPath,
                               generatedDftPath)
            _log.Write("PAR principal existe", "FINAL", "VERIFY", "OK")
            _log.Write("PAR corte existe", "FINAL", "VERIFY", "OK")
            _log.Write("DFT final existe", "FINAL", "VERIFY", "OK")
            _log.Write("DFT enlazado a PAR principal", "FINAL", "VERIFY", "OK")
            _log.Write("DFT enlazado a PAR corte", "FINAL", "VERIFY", "OK")

            If Not File.Exists(generatedPdfPath) Then
                Throw New FileNotFoundException("No existe el PDF final.", generatedPdfPath)
            End If

            _log.Write("PDF existe", "FINAL", "VERIFY", "OK")

            If Not File.Exists(generatedDxfPath) Then
                Throw New FileNotFoundException("No existe el DXF final.", generatedDxfPath)
            End If

            _log.Write("DXF existe", "FINAL", "VERIFY", "OK")

            If Not dxfScaleOneToOne Then
                Throw New InvalidOperationException("El DXF no se ha generado desde una vista 1:1.")
            End If

            _log.Write("DXF 1:1", "FINAL", "VERIFY", "OK")
        End Sub

        Private Sub LogModelLinks(modelLinks As SolidEdgeDraft.ModelLinks, phase As String)
            Dim count As Integer = modelLinks.Count

            _log.Write(String.Empty, "DFT", "LINK", phase & "_START")

            For index As Integer = 1 To count
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(modelLinks.Item(index), SolidEdgeDraft.ModelLink)
                _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " OldPath=" & SafeModelLinkFileName(modelLink),
                           "DFT", "LINK", "ITEM")
            Next

            _log.Write("Count=" & count.ToString(CultureInfo.InvariantCulture),
                       "DFT", "LINK", phase & "_END")
        End Sub

        Private Sub VerifyModelLinks(modelLinks As SolidEdgeDraft.ModelLinks)
            Dim count As Integer = modelLinks.Count

            _log.Write(String.Empty, "DFT", "LINK", "VERIFY_START")

            For index As Integer = 1 To count
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(modelLinks.Item(index), SolidEdgeDraft.ModelLink)
                _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " CurrentPath=" & SafeModelLinkFileName(modelLink),
                           "DFT", "LINK", "VERIFY")
            Next

            _log.Write("Count=" & count.ToString(CultureInfo.InvariantCulture),
                       "DFT", "LINK", "VERIFY_END")
        End Sub

        Private Function ReplaceTemplateModelLinks(modelLinks As SolidEdgeDraft.ModelLinks,
                                                   generatedEspiraParPath As String,
                                                   generatedCorteParPath As String,
                                                   application As SolidEdgeFramework.Application) As Integer
            Dim replacedCount As Integer = 0

            For index As Integer = 1 To modelLinks.Count
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(modelLinks.Item(index), SolidEdgeDraft.ModelLink)
                Dim oldPath As String = SafeModelLinkFileName(modelLink)
                Dim oldFileName As String = IO.Path.GetFileName(oldPath)
                Dim newPath As String = ResolveGeneratedPathForTemplateLink(oldPath,
                                                                            generatedEspiraParPath,
                                                                            generatedCorteParPath)

                If String.IsNullOrWhiteSpace(newPath) Then
                    Continue For
                End If

                _log.Write("OldFile=" & oldFileName &
                           " NewFile=" & IO.Path.GetFileName(newPath),
                           "DFT", "LINK", "MAP")

                _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " OldPath=" & oldPath &
                           " NewPath=" & newPath,
                           "DFT", "LINK", "REPLACE", "TRY")

                Try
                    ReplaceModelLinkSource(modelLink, index, newPath, application)
                    replacedCount += 1

                    _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture),
                               "DFT", "LINK", "REPLACE", "OK")
                Catch ex As COMException
                    _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Message=HRESULT=0x" & ex.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) &
                               " " & ex.Message,
                               "DFT", "LINK", "REPLACE", "ERROR")
                    Throw
                Catch ex As Exception
                    _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message,
                               "DFT", "LINK", "REPLACE", "ERROR")
                    Throw
                End Try
            Next

            Return replacedCount
        End Function

        Private Sub ReplaceModelLinkSource(modelLink As SolidEdgeDraft.ModelLink,
                                           index As Integer,
                                           newPath As String,
                                           application As SolidEdgeFramework.Application)
            _log.Write("Method=ChangeSource", "DFT", "LINK", "METHOD", "TRY")

            Try
                modelLink.ChangeSource(newPath)

                If application IsNot Nothing Then
                    application.DoIdle()
                End If

                _log.Write("Method=ChangeSource", "DFT", "LINK", "METHOD", "OK")
            Catch ex As Exception
                _log.Write("Method=ChangeSource Message=" & ex.Message,
                           "DFT", "LINK", "METHOD", "ERROR")
                Throw
            End Try

            If IsSamePath(SafeModelLinkFileName(modelLink), newPath) Then
                Return
            End If

            _log.Write("Method=FileName", "DFT", "LINK", "METHOD", "TRY")

            Try
                modelLink.GetType().InvokeMember("FileName",
                                                 Reflection.BindingFlags.SetProperty,
                                                 Nothing,
                                                 modelLink,
                                                 New Object() {newPath},
                                                 CultureInfo.InvariantCulture)

                If application IsNot Nothing Then
                    application.DoIdle()
                End If

                _log.Write("Method=FileName", "DFT", "LINK", "METHOD", "OK")
            Catch ex As Exception
                _log.Write("Method=FileName Message=" & ex.Message,
                           "DFT", "LINK", "METHOD", "ERROR")
            End Try

            If Not IsSamePath(SafeModelLinkFileName(modelLink), newPath) Then
                Throw New InvalidOperationException("El ModelLink no ha cambiado al PAR generado tras ChangeSource/FileName.")
            End If
        End Sub

        Private Function VerifyGeneratedModelLinks(modelLinks As SolidEdgeDraft.ModelLinks,
                                                   generatedEspiraParPath As String,
                                                   generatedCorteParPath As String) As Boolean
            Dim espiraOk As Boolean = False
            Dim corteOk As Boolean = False

            _log.Write(String.Empty, "DFT", "LINK", "VERIFY_START")

            For index As Integer = 1 To modelLinks.Count
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(modelLinks.Item(index), SolidEdgeDraft.ModelLink)
                Dim currentPath As String = SafeModelLinkFileName(modelLink)

                _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " CurrentPath=" & currentPath,
                           "DFT", "LINK", "VERIFY")

                If IsSamePath(currentPath, generatedEspiraParPath) Then
                    espiraOk = True
                    _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture),
                               "DFT", "LINK", "VERIFY", "OK")
                ElseIf IsSamePath(currentPath, generatedCorteParPath) Then
                    corteOk = True
                    _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture),
                               "DFT", "LINK", "VERIFY", "OK")
                ElseIf String.Equals(IO.Path.GetFileName(currentPath),
                                     "Espira_corte.par",
                                     StringComparison.OrdinalIgnoreCase) Then
                    _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Expected=" & generatedCorteParPath &
                               " Current=" & currentPath,
                               "DFT", "LINK", "VERIFY", "ERROR")
                End If
            Next

            If Not espiraOk Then
                _log.Write("Expected=" & generatedEspiraParPath,
                           "DFT", "LINK", "VERIFY_ESPIRA", "ERROR")
            End If

            If Not corteOk Then
                _log.Write("Expected=" & generatedCorteParPath,
                           "DFT", "LINK", "VERIFY_CORTE", "ERROR")
            End If

            _log.Write("Count=" & modelLinks.Count.ToString(CultureInfo.InvariantCulture),
                       "DFT", "LINK", "VERIFY_END")

            Return espiraOk AndAlso corteOk
        End Function

        Private Function ReplaceMeasurementModelLinks(modelLinks As SolidEdgeDraft.ModelLinks,
                                                      generatedEspiraParPath As String,
                                                      application As SolidEdgeFramework.Application) As Integer
            Dim replacedCount As Integer = 0

            For index As Integer = 1 To modelLinks.Count
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(modelLinks.Item(index), SolidEdgeDraft.ModelLink)
                Dim oldPath As String = SafeModelLinkFileName(modelLink)
                Dim oldFileName As String = IO.Path.GetFileName(oldPath)

                If String.Equals(oldFileName, "Espira_corte.par", StringComparison.OrdinalIgnoreCase) Then
                    _log.Write("OldFile=" & oldFileName &
                               " Motivo=PAR de corte todavía no calculado",
                               "DFT", "LINK", "SKIP")
                    Continue For
                End If

                If Not String.Equals(oldFileName, "Espira.par", StringComparison.OrdinalIgnoreCase) Then
                    Continue For
                End If

                _log.Write("OldFile=" & oldFileName &
                           " NewFile=" & IO.Path.GetFileName(generatedEspiraParPath),
                           "DFT", "LINK", "MAP")

                _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                           " OldPath=" & oldPath &
                           " NewPath=" & generatedEspiraParPath,
                           "DFT", "LINK", "REPLACE", "TRY")

                modelLink.ChangeSource(generatedEspiraParPath)
                replacedCount += 1

                If application IsNot Nothing Then
                    application.DoIdle()
                End If

                _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture),
                           "DFT", "LINK", "REPLACE", "OK")
            Next

            Return replacedCount
        End Function

        Private Sub UpdateDraftViews(dftDoc As SolidEdgeDraft.DraftDocument,
                                     modelLinks As SolidEdgeDraft.ModelLinks,
                                     application As SolidEdgeFramework.Application)
            _log.Write(String.Empty, "DFT", "VIEWS", "UPDATE", "START")

            For index As Integer = 1 To modelLinks.Count
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(modelLinks.Item(index), SolidEdgeDraft.ModelLink)

                Try
                    modelLink.UpdateViews()
                    If application IsNot Nothing Then
                        application.DoIdle()
                    End If
                    modelLink.ForceUpdateViews()
                    If application IsNot Nothing Then
                        application.DoIdle()
                    End If
                Catch ex As Exception
                    _log.Write("Index=" & index.ToString(CultureInfo.InvariantCulture) &
                               " Message=" & ex.Message,
                               "DFT", "VIEWS", "UPDATE", "WARN")
                End Try
            Next

            Dim sheets As SolidEdgeDraft.Sheets = CType(dftDoc.Sheets, SolidEdgeDraft.Sheets)

            For sheetIndex As Integer = 1 To sheets.Count
                Dim sheet As SolidEdgeDraft.Sheet =
                    CType(sheets.Item(sheetIndex), SolidEdgeDraft.Sheet)
                Dim drawingViews As SolidEdgeDraft.DrawingViews =
                    CType(sheet.DrawingViews, SolidEdgeDraft.DrawingViews)
                Dim sheetName As String = SafeSheetName(sheet, sheetIndex)

                For viewIndex As Integer = 1 To drawingViews.Count
                    Dim drawingView As SolidEdgeDraft.DrawingView =
                        CType(drawingViews.Item(viewIndex), SolidEdgeDraft.DrawingView)
                    Dim viewLabel As String = SafeDrawingViewLabel(drawingView, viewIndex)

                    _log.Write("Sheet=" & sheetName & " View=" & viewLabel,
                               "DFT", "VIEW", "UPDATE", "TRY")

                    Try
                        drawingView.Update()
                        If application IsNot Nothing Then
                            application.DoIdle()
                        End If
                        drawingView.ForceUpdate()
                        If application IsNot Nothing Then
                            application.DoIdle()
                        End If
                        _log.Write("Sheet=" & sheetName & " View=" & viewLabel,
                                   "DFT", "VIEW", "UPDATE", "OK")
                    Catch ex As Exception
                        _log.Write("Sheet=" & sheetName &
                                   " View=" & viewLabel &
                                   " Message=" & ex.Message,
                                   "DFT", "VIEW", "UPDATE", "ERROR")
                    End Try
                Next
            Next

            _log.Write(String.Empty, "DFT", "VIEWS", "UPDATE", "OK")
        End Sub

        Private Sub ApplyNormalizedFinalLayout(dftDoc As SolidEdgeDraft.DraftDocument,
                                               generatedEspiraParPath As String,
                                               generatedCorteParPath As String,
                                               application As SolidEdgeFramework.Application)
            Const xMin As Double = 0.01R
            Const xMax As Double = 0.287R
            Const yMin As Double = 0.045R
            Const yMax As Double = 0.39R

            _log.Write("xMin=0.010 xMax=0.287 yMin=0.045 yMax=0.390", "LAYOUT", "USEFUL_AREA")

            Dim views As List(Of ViewLayoutInfo) = CollectDrawingViews(dftDoc, Nothing)

            For Each view As ViewLayoutInfo In views
                view.ModelPath = SafeDrawingViewModelPath(view.DrawingView)
                view.Role = ClassifyFinalLayoutRole(view,
                                                    generatedEspiraParPath,
                                                    generatedCorteParPath)

                _log.Write("View=" & view.Label &
                           " Model=" & view.ModelPath &
                           " Range=" & FormatRange(view.MinX, view.MinY, view.MaxX, view.MaxY) &
                           " Center=(" & FormatNumber(view.CenterX) & "," & FormatNumber(view.CenterY) & ")" &
                           " Scale=" & FormatNumber(view.Scale) &
                           " Size=(" & FormatNumber(view.Width) & "," & FormatNumber(view.Height) & ")",
                           "LAYOUT", "VIEW", "AUDIT")
                _log.Write("View=" & view.Label &
                           " Role=" & view.Role &
                           " Reason=" & BuildLayoutRoleReason(view, generatedEspiraParPath, generatedCorteParPath),
                           "LAYOUT", "ROLE")
            Next

            For Each view As ViewLayoutInfo In views
                Select Case view.Role
                    Case "MAIN"
                        ApplyViewFixedScaleToCenter(view, 0.4R, 0.113R, 0.304R, application)
                    Case "AUX"
                        ApplyViewFixedScaleToCenter(view, 0.2R, 0.209R, 0.281R, application)
                    Case "CUT"
                        ApplyViewFixedScaleToCenter(view, 0.25R, 0.15R, 0.155R, application)
                    Case "TEMPLATE_FLAT_OFFSHEET"
                        ApplyViewFixedScaleToCenter(view, 0.2R, 0.356R, 0.327R, application)
                        _log.Write("View=" & view.Label &
                                   " Motivo=Vista flat de plantilla mantenida fuera del formato",
                                   "LAYOUT", "SKIP")
                End Select
            Next

            UpdateAllDrawingViews(dftDoc, application)
            CheckFinalLayout(dftDoc,
                             xMin,
                             xMax,
                             yMin,
                             yMax,
                             generatedEspiraParPath,
                             generatedCorteParPath)
        End Sub

        Private Sub ApplyViewFixedScaleToCenter(view As ViewLayoutInfo,
                                                targetScale As Double,
                                                targetCenterX As Double,
                                                targetCenterY As Double,
                                                application As SolidEdgeFramework.Application)
            _log.Write("View=" & view.Label &
                       " Scale=" & FormatNumber(targetScale) &
                       " Center=(" & FormatNumber(targetCenterX) & "," & FormatNumber(targetCenterY) & ")",
                       "LAYOUT", "SCALE", "SELECTED")
            view.DrawingView.ScaleFactor = targetScale

            If application IsNot Nothing Then
                application.DoIdle()
            End If

            Dim minX As Double
            Dim minY As Double
            Dim maxX As Double
            Dim maxY As Double
            view.DrawingView.Range(minX, minY, maxX, maxY)

            Dim currentCenterX As Double = (minX + maxX) / 2.0R
            Dim currentCenterY As Double = (minY + maxY) / 2.0R
            Dim originX As Double
            Dim originY As Double
            view.DrawingView.GetOrigin(originX, originY)
            view.DrawingView.SetOrigin(originX + targetCenterX - currentCenterX,
                                       originY + targetCenterY - currentCenterY)

            If application IsNot Nothing Then
                application.DoIdle()
            End If
        End Sub

        Private Sub ApplyViewToZone(view As ViewLayoutInfo,
                                    zone As LayoutZone,
                                    application As SolidEdgeFramework.Application)
            If view.Scale <= 0.0R OrElse view.Width <= 0.0R OrElse view.Height <= 0.0R Then
                _log.Write("View=" & view.Label & " Motivo=Scale/Size inválidos",
                           "LAYOUT", "SCALE", "ERROR")
                Return
            End If

            Dim baseWidth As Double = view.Width / view.Scale
            Dim baseHeight As Double = view.Height / view.Scale
            Dim selectedScale As Double = 0.0R

            For Each candidateScale As Double In NormalizedScales
                Dim fits As Boolean =
                    baseWidth * candidateScale <= zone.Width AndAlso
                    baseHeight * candidateScale <= zone.Height
                _log.Write("View=" & view.Label &
                           " Scale=" & FormatNumber(candidateScale) &
                           " Fits=" & fits.ToString(CultureInfo.InvariantCulture),
                           "LAYOUT", "SCALE", "CANDIDATE")

                If fits Then
                    selectedScale = candidateScale
                    Exit For
                End If
            Next

            If selectedScale <= 0.0R Then
                _log.Write("La vista no cabe con escala mínima razonable; revisar layout o formato View=" & view.Label,
                           "LAYOUT", "SCALE", "ERROR")
                selectedScale = 0.05R
            End If

            _log.Write("View=" & view.Label & " Scale=" & FormatNumber(selectedScale),
                       "LAYOUT", "SCALE", "SELECTED")
            view.DrawingView.ScaleFactor = selectedScale

            If application IsNot Nothing Then
                application.DoIdle()
            End If

            Dim minX As Double
            Dim minY As Double
            Dim maxX As Double
            Dim maxY As Double
            view.DrawingView.Range(minX, minY, maxX, maxY)

            Dim currentCenterX As Double = (minX + maxX) / 2.0R
            Dim currentCenterY As Double = (minY + maxY) / 2.0R
            Dim originX As Double
            Dim originY As Double
            view.DrawingView.GetOrigin(originX, originY)
            view.DrawingView.SetOrigin(originX + zone.CenterX - currentCenterX,
                                       originY + zone.CenterY - currentCenterY)

            If application IsNot Nothing Then
                application.DoIdle()
            End If
        End Sub

        Private Sub UpdateAllDrawingViews(dftDoc As SolidEdgeDraft.DraftDocument,
                                          application As SolidEdgeFramework.Application)
            Dim sheets As SolidEdgeDraft.Sheets = CType(dftDoc.Sheets, SolidEdgeDraft.Sheets)

            For sheetIndex As Integer = 1 To sheets.Count
                Dim sheet As SolidEdgeDraft.Sheet = CType(sheets.Item(sheetIndex), SolidEdgeDraft.Sheet)
                Dim drawingViews As SolidEdgeDraft.DrawingViews =
                    CType(sheet.DrawingViews, SolidEdgeDraft.DrawingViews)

                For viewIndex As Integer = 1 To drawingViews.Count
                    Dim drawingView As SolidEdgeDraft.DrawingView =
                        CType(drawingViews.Item(viewIndex), SolidEdgeDraft.DrawingView)

                    Try
                        drawingView.Update()
                        drawingView.ForceUpdate()
                        If application IsNot Nothing Then
                            application.DoIdle()
                        End If
                    Catch ex As Exception
                        _log.Write("View=" & SafeDrawingViewLabel(drawingView, viewIndex) &
                                   " Message=" & ex.Message,
                                   "LAYOUT", "VIEW", "UPDATE", "WARN")
                    End Try
                Next
            Next
        End Sub

        Private Sub CheckFinalLayout(dftDoc As SolidEdgeDraft.DraftDocument,
                                     xMin As Double,
                                     xMax As Double,
                                     yMin As Double,
                                     yMax As Double,
                                     generatedEspiraParPath As String,
                                     generatedCorteParPath As String)
            Dim views As List(Of ViewLayoutInfo) = CollectDrawingViews(dftDoc, Nothing)
            Dim allInside As Boolean = True

            For Each view As ViewLayoutInfo In views
                view.ModelPath = SafeDrawingViewModelPath(view.DrawingView)
                view.Role = ClassifyFinalLayoutRole(view,
                                                    generatedEspiraParPath,
                                                    generatedCorteParPath)
                _log.Write("View=" & view.Label &
                           " Range=" & FormatRange(view.MinX, view.MinY, view.MaxX, view.MaxY) &
                           " Scale=" & FormatNumber(view.Scale),
                           "LAYOUT", "VIEW", "AFTER")

                If String.Equals(view.Role, "TEMPLATE_FLAT_OFFSHEET", StringComparison.OrdinalIgnoreCase) Then
                    _log.Write("View=" & view.Label &
                               " Motivo=Vista auxiliar fuera de formato no exportada en PDF",
                               "LAYOUT", "CHECK", "SKIP")
                    Continue For
                End If

                If Not IsInsideUsefulArea(New RangeInfo With {
                                           .MinX = view.MinX,
                                           .MinY = view.MinY,
                                           .MaxX = view.MaxX,
                                           .MaxY = view.MaxY
                                       }, xMin, xMax, yMin, yMax) Then
                    allInside = False
                    _log.Write("View=" & view.Label &
                               " Range=" & FormatRange(view.MinX, view.MinY, view.MaxX, view.MaxY) &
                               " Motivo=Fuera del área útil",
                               "LAYOUT", "CHECK", "WARN")
                End If
            Next

            If allInside Then
                _log.Write("Todas las vistas finales están dentro del A4", "LAYOUT", "CHECK", "OK")
            End If
        End Sub

        Private Shared Function ClassifyFinalLayoutRole(view As ViewLayoutInfo,
                                                        generatedEspiraParPath As String,
                                                        generatedCorteParPath As String) As String
            If IsSamePath(view.ModelPath, generatedCorteParPath) Then
                Return "CUT"
            End If

            If IsSamePath(view.ModelPath, generatedEspiraParPath) Then
                If view.MinX > 0.29R OrElse view.CenterX > 0.29R Then
                    Return "TEMPLATE_FLAT_OFFSHEET"
                End If

                If Math.Abs(view.Scale - 0.4R) <= 0.05R Then
                    Return "MAIN"
                End If

                If Math.Abs(view.Scale - 0.2R) <= 0.05R Then
                    Return "AUX"
                End If

                If view.Width > 0.0R AndAlso view.Height > 0.0R Then
                    Dim ratio As Double = view.Width / view.Height
                    If ratio >= 0.75R AndAlso ratio <= 1.35R Then
                        Return "MAIN"
                    End If

                    If ratio > 1.35R Then
                        Return "MAIN"
                    End If
                End If

                Return "AUX"
            End If

            Return "UNKNOWN"
        End Function

        Private Shared Function BuildLayoutRoleReason(view As ViewLayoutInfo,
                                                      generatedEspiraParPath As String,
                                                      generatedCorteParPath As String) As String
            If IsSamePath(view.ModelPath, generatedCorteParPath) Then
                Return "Modelo enlazado al PAR de corte generado"
            End If

            If IsSamePath(view.ModelPath, generatedEspiraParPath) Then
                If view.MinX > 0.29R OrElse view.CenterX > 0.29R Then
                    Return "Vista flat/desarrollo de plantilla situada fuera del formato"
                End If

                If Math.Abs(view.Scale - 0.4R) <= 0.05R Then
                    Return "Vista principal por escala/posición de plantilla"
                End If

                If Math.Abs(view.Scale - 0.2R) <= 0.05R Then
                    Return "Vista auxiliar por escala/posición de plantilla"
                End If

                Return "Modelo enlazado al PAR principal; rol inferido por proporción/tamaño"
            End If

            Return "Modelo no coincide con los PAR generados"
        End Function

        Private Sub FitViewsToA4Vertical(dftDoc As SolidEdgeDraft.DraftDocument,
                                         measurementView As SolidEdgeDraft.DrawingView)
            If Not ENABLE_FINAL_LAYOUT_FIT Then
                _log.Write("Ajuste final desactivado temporalmente hasta corregir relink y mapeo de corte",
                           "LAYOUT", "SKIP")
                Return
            End If

            Const xMin As Double = 0.01R
            Const xMax As Double = 0.2R
            Const yMin As Double = 0.045R
            Const yMax As Double = 0.287R
            Const minScaleFactor As Double = 0.05R

            _log.Write(String.Empty, "LAYOUT", "START")

            Dim views As List(Of ViewLayoutInfo) = CollectDrawingViews(dftDoc, measurementView)

            If views.Count = 0 Then
                _log.Write("No hay vistas para ajustar", "LAYOUT", "CHECK", "WARN")
                Return
            End If

            For Each view As ViewLayoutInfo In views
                _log.Write("View=" & view.Label &
                           " Range=" & FormatRange(view.MinX, view.MinY, view.MaxX, view.MaxY) &
                           " Scale=" & FormatNumber(view.Scale),
                           "LAYOUT", "VIEW", "BEFORE")
            Next

            Dim groupBefore As RangeInfo = CalculateGroupRange(views)
            _log.Write("Range=" & FormatRange(groupBefore.MinX, groupBefore.MinY, groupBefore.MaxX, groupBefore.MaxY),
                       "LAYOUT", "GROUP", "BEFORE")

            If IsInsideUsefulArea(groupBefore, xMin, xMax, yMin, yMax) Then
                _log.Write("Todas las vistas dentro del área útil", "LAYOUT", "CHECK", "OK")
                Return
            End If

            Dim usefulWidth As Double = xMax - xMin
            Dim usefulHeight As Double = yMax - yMin
            Dim widthFactor As Double = usefulWidth / Math.Max(groupBefore.Width, 0.000001R)
            Dim heightFactor As Double = usefulHeight / Math.Max(groupBefore.Height, 0.000001R)
            Dim centeredFactor As Double =
                CalculateScaleOnlyFactor(groupBefore, xMin, xMax, yMin, yMax)
            Dim factor As Double = Math.Min(Math.Min(widthFactor, heightFactor), centeredFactor)
            factor = Math.Min(factor, 1.0R)

            If factor < minScaleFactor Then
                _log.Write("Factor=" & FormatNumber(factor) &
                           " Minimo=" & FormatNumber(minScaleFactor) &
                           " Motivo=No se usa escala absurda",
                           "LAYOUT", "SCALE", "WARN")
                factor = minScaleFactor
            End If

            _log.Write("Factor=" & FormatNumber(factor), "LAYOUT", "SCALE", "TRY")

            For Each view As ViewLayoutInfo In views
                Dim oldScale As Double = view.Scale
                Dim newScale As Double = oldScale * factor

                Try
                    view.DrawingView.ScaleFactor = newScale
                    _log.Write("View=" & view.Label &
                               " OldScale=" & FormatNumber(oldScale) &
                               " NewScale=" & FormatNumber(newScale),
                               "LAYOUT", "SCALE", "VIEW")
                Catch ex As Exception
                    _log.Write("View=" & view.Label &
                               " Message=" & ex.Message,
                               "LAYOUT", "SCALE", "WARN")
                End Try
            Next

            views = CollectDrawingViews(dftDoc, measurementView)
            Dim groupScaled As RangeInfo = CalculateGroupRange(views)
            Dim targetCenterX As Double = (xMin + xMax) / 2.0R
            Dim targetCenterY As Double = (yMin + yMax) / 2.0R
            Dim moveX As Double = targetCenterX - groupScaled.CenterX
            Dim moveY As Double = targetCenterY - groupScaled.CenterY

            For Each view As ViewLayoutInfo In views
                Dim oldOriginX As Double
                Dim oldOriginY As Double
                view.DrawingView.GetOrigin(oldOriginX, oldOriginY)
                view.DrawingView.SetOrigin(oldOriginX + moveX, oldOriginY + moveY)

                _log.Write("View=" & view.Label &
                           " OldCenter=(" & FormatNumber(view.CenterX) & "," & FormatNumber(view.CenterY) & ")" &
                           " NewCenter=(" & FormatNumber(view.CenterX + moveX) & "," & FormatNumber(view.CenterY + moveY) & ")",
                           "LAYOUT", "MOVE", "VIEW")
            Next

            Dim afterViews As List(Of ViewLayoutInfo) = CollectDrawingViews(dftDoc, measurementView)
            Dim groupAfter As RangeInfo = CalculateGroupRange(afterViews)

            _log.Write("Range=" & FormatRange(groupAfter.MinX, groupAfter.MinY, groupAfter.MaxX, groupAfter.MaxY),
                       "LAYOUT", "GROUP", "AFTER")

            If IsInsideUsefulArea(groupAfter, xMin, xMax, yMin, yMax) Then
                _log.Write("Vistas finales dentro del A4", "LAYOUT", "CHECK", "OK")
            Else
                _log.Write("Range=" & FormatRange(groupAfter.MinX, groupAfter.MinY, groupAfter.MaxX, groupAfter.MaxY) &
                           " UsefulArea=" & FormatRange(xMin, yMin, xMax, yMax),
                           "LAYOUT", "CHECK", "WARN")
            End If

            _log.Write(String.Empty, "LAYOUT", "END")
        End Sub

        Private Function CollectDrawingViews(dftDoc As SolidEdgeDraft.DraftDocument,
                                             measurementView As SolidEdgeDraft.DrawingView) As List(Of ViewLayoutInfo)
            Dim result As New List(Of ViewLayoutInfo)()
            Dim sheets As SolidEdgeDraft.Sheets = CType(dftDoc.Sheets, SolidEdgeDraft.Sheets)

            For sheetIndex As Integer = 1 To sheets.Count
                Dim sheet As SolidEdgeDraft.Sheet =
                    CType(sheets.Item(sheetIndex), SolidEdgeDraft.Sheet)
                Dim drawingViews As SolidEdgeDraft.DrawingViews =
                    CType(sheet.DrawingViews, SolidEdgeDraft.DrawingViews)
                Dim sheetName As String = SafeSheetName(sheet, sheetIndex)

                For viewIndex As Integer = 1 To drawingViews.Count
                    Dim drawingView As SolidEdgeDraft.DrawingView =
                        CType(drawingViews.Item(viewIndex), SolidEdgeDraft.DrawingView)
                    Dim viewLabel As String = sheetName & "/" & SafeDrawingViewLabel(drawingView, viewIndex)

                    If IsSameDrawingView(drawingView, measurementView) Then
                        _log.Write("View=" & viewLabel &
                                   " Motivo=Vista auxiliar de medición 1:1 fuera de formato",
                                   "LAYOUT", "SKIP")
                        Continue For
                    End If

                    Dim minX As Double
                    Dim minY As Double
                    Dim maxX As Double
                    Dim maxY As Double

                    Try
                        drawingView.Range(minX, minY, maxX, maxY)
                        result.Add(New ViewLayoutInfo With {
                            .DrawingView = drawingView,
                            .Label = viewLabel,
                            .MinX = minX,
                            .MinY = minY,
                            .MaxX = maxX,
                            .MaxY = maxY,
                            .Scale = drawingView.ScaleFactor,
                            .ModelPath = SafeDrawingViewModelPath(drawingView)
                        })
                    Catch ex As Exception
                        _log.Write("Sheet=" & sheetName &
                                   " View=" & SafeDrawingViewLabel(drawingView, viewIndex) &
                                   " Message=" & ex.Message,
                                   "LAYOUT", "VIEW", "WARN")
                    End Try
                Next
            Next

            Return result
        End Function

        Private Shared Function IsSameDrawingView(candidate As SolidEdgeDraft.DrawingView,
                                                  measurementView As SolidEdgeDraft.DrawingView) As Boolean
            If candidate Is Nothing OrElse measurementView Is Nothing Then
                Return False
            End If

            If candidate Is measurementView Then
                Return True
            End If

            Try
                Return String.Equals(Convert.ToString(candidate.Name, CultureInfo.InvariantCulture),
                                     Convert.ToString(measurementView.Name, CultureInfo.InvariantCulture),
                                     StringComparison.OrdinalIgnoreCase)
            Catch ex As Exception
                Return False
            End Try
        End Function

        Private Shared Function CalculateGroupRange(views As IList(Of ViewLayoutInfo)) As RangeInfo
            Dim result As New RangeInfo With {
                .MinX = Double.MaxValue,
                .MinY = Double.MaxValue,
                .MaxX = Double.MinValue,
                .MaxY = Double.MinValue
            }

            For Each view As ViewLayoutInfo In views
                result.MinX = Math.Min(result.MinX, view.MinX)
                result.MinY = Math.Min(result.MinY, view.MinY)
                result.MaxX = Math.Max(result.MaxX, view.MaxX)
                result.MaxY = Math.Max(result.MaxY, view.MaxY)
            Next

            Return result
        End Function

        Private Shared Function IsInsideUsefulArea(range As RangeInfo,
                                                   xMin As Double,
                                                   xMax As Double,
                                                   yMin As Double,
                                                   yMax As Double) As Boolean
            Const tolerance As Double = 0.0005R
            Return range.MinX >= xMin - tolerance AndAlso
                   range.MaxX <= xMax + tolerance AndAlso
                   range.MinY >= yMin - tolerance AndAlso
                   range.MaxY <= yMax + tolerance
        End Function

        Private Shared Function CalculateScaleOnlyFactor(range As RangeInfo,
                                                         xMin As Double,
                                                         xMax As Double,
                                                         yMin As Double,
                                                         yMax As Double) As Double
            Dim factors As New List(Of Double)()

            AddScaleOnlyFactor(factors, range.CenterX - xMin, range.CenterX - range.MinX)
            AddScaleOnlyFactor(factors, xMax - range.CenterX, range.MaxX - range.CenterX)
            AddScaleOnlyFactor(factors, range.CenterY - yMin, range.CenterY - range.MinY)
            AddScaleOnlyFactor(factors, yMax - range.CenterY, range.MaxY - range.CenterY)

            If factors.Count = 0 Then
                Return 1.0R
            End If

            Dim result As Double = 1.0R

            For Each factor As Double In factors
                result = Math.Min(result, factor)
            Next

            Return result
        End Function

        Private Shared Sub AddScaleOnlyFactor(factors As IList(Of Double),
                                              available As Double,
                                              required As Double)
            If required <= 0.000001R Then
                Return
            End If

            If available <= 0.0R Then
                factors.Add(0.0R)
                Return
            End If

            factors.Add(available / required)
        End Sub

        Private Shared Function ResolveGeneratedPathForTemplateLink(oldPath As String,
                                                                    generatedEspiraParPath As String,
                                                                    generatedCorteParPath As String) As String
            If String.IsNullOrWhiteSpace(oldPath) Then
                Return String.Empty
            End If

            If Not String.Equals(IO.Path.GetExtension(oldPath), ".par", StringComparison.OrdinalIgnoreCase) Then
                Return String.Empty
            End If

            Dim oldFileName As String = IO.Path.GetFileName(oldPath).ToLowerInvariant()

            If oldFileName = "espira.par" Then
                Return generatedEspiraParPath
            End If

            If oldFileName = "espira_corte.par" Then
                Return generatedCorteParPath
            End If

            Return String.Empty
        End Function

        Private Shared Function SafeModelLinkFileName(modelLink As SolidEdgeDraft.ModelLink) As String
            Try
                Return Convert.ToString(modelLink.FileName, CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function IsSamePath(path1 As String, path2 As String) As Boolean
            If String.IsNullOrWhiteSpace(path1) OrElse String.IsNullOrWhiteSpace(path2) Then
                Return False
            End If

            Try
                Return String.Equals(IO.Path.GetFullPath(path1),
                                     IO.Path.GetFullPath(path2),
                                     StringComparison.OrdinalIgnoreCase)
            Catch ex As Exception
                Return String.Equals(path1, path2, StringComparison.OrdinalIgnoreCase)
            End Try
        End Function

        Private Sub TryCloseDraftWithoutSaving(dftDoc As SolidEdgeDraft.DraftDocument,
                                               application As SolidEdgeFramework.Application)
            If dftDoc Is Nothing Then
                Return
            End If

            Try
                _log.Write(String.Empty, "DFT", "FINAL_RECREATE", "CLOSE_MEASUREMENT", "TRY")
                dftDoc.GetType().InvokeMember("Close",
                                              Reflection.BindingFlags.InvokeMethod,
                                              Nothing,
                                              dftDoc,
                                              New Object() {False},
                                              CultureInfo.InvariantCulture)

                If application IsNot Nothing Then
                    application.DoIdle()
                End If

                _log.Write(String.Empty, "DFT", "FINAL_RECREATE", "CLOSE_MEASUREMENT", "OK")
            Catch ex As Exception
                _log.Write("Message=" & ex.Message,
                           "DFT", "FINAL_RECREATE", "CLOSE_MEASUREMENT", "WARN")
            End Try
        End Sub

        Private Sub VerifyGeneratedFileExists(path As String,
                                              label As String)
            If File.Exists(path) Then
                _log.Write("File=" & path, "RESULT", "FILE", label, "OK")
                Return
            End If

            _log.Write("File=" & path, "RESULT", "FILE", label, "ERROR")
            Throw New FileNotFoundException("No existe el archivo final generado.", path)
        End Sub

        Private Shared Function SafeSheetName(sheet As SolidEdgeDraft.Sheet, index As Integer) As String
            Try
                Return Convert.ToString(sheet.Name, CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "SheetIndex=" & index.ToString(CultureInfo.InvariantCulture)
            End Try
        End Function

        Private Shared Function SafeDrawingViewLabel(drawingView As SolidEdgeDraft.DrawingView,
                                                     index As Integer) As String
            Try
                Dim name As String = Convert.ToString(drawingView.Name, CultureInfo.InvariantCulture)

                If Not String.IsNullOrWhiteSpace(name) Then
                    Return name
                End If
            Catch ex As Exception
            End Try

            Return index.ToString(CultureInfo.InvariantCulture)
        End Function

        Private Shared Function SafeDrawingViewModelPath(drawingView As SolidEdgeDraft.DrawingView) As String
            Try
                Dim modelLink As SolidEdgeDraft.ModelLink =
                    CType(drawingView.ModelLink, SolidEdgeDraft.ModelLink)

                If modelLink IsNot Nothing Then
                    Return Convert.ToString(modelLink.FileName, CultureInfo.InvariantCulture)
                End If
            Catch ex As Exception
            End Try

            Return String.Empty
        End Function

        Private Shared Sub EnsureOutputDirectory(path As String)
            Dim directoryPath As String = IO.Path.GetDirectoryName(path)

            If Not String.IsNullOrWhiteSpace(directoryPath) Then
                Directory.CreateDirectory(directoryPath)
            End If
        End Sub

        Private Shared Function FormatRange(minX As Double,
                                            minY As Double,
                                            maxX As Double,
                                            maxY As Double) As String
            Return "(" & FormatNumber(minX) & "," &
                   FormatNumber(minY) & "," &
                   FormatNumber(maxX) & "," &
                   FormatNumber(maxY) & ")"
        End Function

        Private Shared Function FormatNumber(value As Double) As String
            Return value.ToString("0.###", CultureInfo.InvariantCulture)
        End Function

        Private Class ViewLayoutInfo
            Public Property DrawingView As SolidEdgeDraft.DrawingView
            Public Property Label As String
            Public Property ModelPath As String
            Public Property Role As String
            Public Property MinX As Double
            Public Property MinY As Double
            Public Property MaxX As Double
            Public Property MaxY As Double
            Public Property Scale As Double

            Public ReadOnly Property Width As Double
                Get
                    Return MaxX - MinX
                End Get
            End Property

            Public ReadOnly Property Height As Double
                Get
                    Return MaxY - MinY
                End Get
            End Property

            Public ReadOnly Property Area As Double
                Get
                    Return Math.Max(0.0R, Width) * Math.Max(0.0R, Height)
                End Get
            End Property

            Public ReadOnly Property CenterX As Double
                Get
                    Return (MinX + MaxX) / 2.0R
                End Get
            End Property

            Public ReadOnly Property CenterY As Double
                Get
                    Return (MinY + MaxY) / 2.0R
                End Get
            End Property
        End Class

        Private Class LayoutZone
            Public Sub New(name As String,
                           minX As Double,
                           maxX As Double,
                           minY As Double,
                           maxY As Double)
                Me.Name = name
                Me.MinX = minX
                Me.MaxX = maxX
                Me.MinY = minY
                Me.MaxY = maxY
            End Sub

            Public Property Name As String
            Public Property MinX As Double
            Public Property MaxX As Double
            Public Property MinY As Double
            Public Property MaxY As Double

            Public ReadOnly Property Width As Double
                Get
                    Return MaxX - MinX
                End Get
            End Property

            Public ReadOnly Property Height As Double
                Get
                    Return MaxY - MinY
                End Get
            End Property

            Public ReadOnly Property CenterX As Double
                Get
                    Return (MinX + MaxX) / 2.0R
                End Get
            End Property

            Public ReadOnly Property CenterY As Double
                Get
                    Return (MinY + MaxY) / 2.0R
                End Get
            End Property
        End Class

        Private Class RangeInfo
            Public Property MinX As Double
            Public Property MinY As Double
            Public Property MaxX As Double
            Public Property MaxY As Double

            Public ReadOnly Property Width As Double
                Get
                    Return MaxX - MinX
                End Get
            End Property

            Public ReadOnly Property Height As Double
                Get
                    Return MaxY - MinY
                End Get
            End Property

            Public ReadOnly Property CenterX As Double
                Get
                    Return (MinX + MaxX) / 2.0R
                End Get
            End Property

            Public ReadOnly Property CenterY As Double
                Get
                    Return (MinY + MaxY) / 2.0R
                End Get
            End Property
        End Class
    End Class
End Namespace
