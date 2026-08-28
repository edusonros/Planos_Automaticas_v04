Imports System.IO
Imports System.Globalization
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports System.Threading.Tasks
Imports PlanosAutomaticosConrad.Phase1Dimensioning
Imports SolidEdgeDraft
Public Partial Class Form1
    Private Function GetSelectedDimensionDftPaths() As List(Of String)
        If _resolvingDimensionDftSelection Then
            Return New List(Of String)(_selectedDimensionDftPaths)
        End If

        _resolvingDimensionDftSelection = True
        Try
            Dim summary As String = BuildDimensionDftSelectionSummary(_selectedDimensionDftPaths)
            Dim rawText As String = txtDimensionDftPath.Text.Trim()

            If Not String.Equals(rawText, summary, StringComparison.Ordinal) Then
                _selectedDimensionDftPaths = ParseDimensionDftSelection(rawText)
            End If

            Dim validPaths = _selectedDimensionDftPaths.
                Where(Function(path) Not String.IsNullOrWhiteSpace(path) AndAlso File.Exists(path)).
                Distinct(StringComparer.OrdinalIgnoreCase).
                ToList()

            If validPaths.Count = 0 AndAlso File.Exists(txtDraftOutputPreview.Text.Trim()) Then
                validPaths.Add(txtDraftOutputPreview.Text.Trim())
            End If

            Dim summaryAfter As String = BuildDimensionDftSelectionSummary(validPaths)
            If Not DimensionDftPathsEqual(_selectedDimensionDftPaths, validPaths) OrElse
               Not String.Equals(rawText, summaryAfter, StringComparison.Ordinal) Then
                SetSelectedDimensionDftPaths(validPaths)
            Else
                _selectedDimensionDftPaths = validPaths
            End If

            Return New List(Of String)(validPaths)
        Finally
            _resolvingDimensionDftSelection = False
        End Try
    End Function

    Private Function ResolveDimensioningDftPath() As String
        Return GetSelectedDimensionDftPaths().FirstOrDefault()
    End Function

    Private Function ResolveDirectDimensioningDftPath() As String
        Dim path As String = ResolveDimensioningDftPath()
        If String.IsNullOrWhiteSpace(path) Then Return String.Empty

        Try
            Return IO.Path.GetFullPath(path.Trim())
        Catch
            Return path.Trim()
        End Try
    End Function

    Private Sub SetSelectedDimensionDftPaths(paths As IEnumerable(Of String))
        Dim normalized = If(paths, Enumerable.Empty(Of String)()).
            Where(Function(path) Not String.IsNullOrWhiteSpace(path)).
            Select(Function(path) path.Trim()).
            Distinct(StringComparer.OrdinalIgnoreCase).
            ToList()

        _selectedDimensionDftPaths = normalized

        Dim summary As String = BuildDimensionDftSelectionSummary(normalized)
        If txtDimensionDftPath IsNot Nothing AndAlso
           Not String.Equals(txtDimensionDftPath.Text.Trim(), summary, StringComparison.Ordinal) Then
            txtDimensionDftPath.Text = summary
        End If

        SyncMetadataDftPathFromWorkspace()
    End Sub

    Private Shared Function DimensionDftPathsEqual(left As IList(Of String), right As IList(Of String)) As Boolean
        If left Is Nothing AndAlso right Is Nothing Then Return True
        If left Is Nothing OrElse right Is Nothing Then Return False
        If left.Count <> right.Count Then Return False
        For index As Integer = 0 To left.Count - 1
            If Not String.Equals(left(index), right(index), StringComparison.OrdinalIgnoreCase) Then
                Return False
            End If
        Next
        Return True
    End Function

    Private Function ParseDimensionDftSelection(rawText As String) As List(Of String)
        If String.IsNullOrWhiteSpace(rawText) Then
            Return New List(Of String)()
        End If

        Return rawText.
            Split(New String() {Environment.NewLine, ";", "|"}, StringSplitOptions.RemoveEmptyEntries).
            Select(Function(token) token.Trim()).
            Where(Function(token) token.Length > 0).
            Distinct(StringComparer.OrdinalIgnoreCase).
            ToList()
    End Function

    Private Function BuildDimensionDftSelectionSummary(dftPaths As IList(Of String)) As String
        If dftPaths Is Nothing OrElse dftPaths.Count = 0 Then
            Return String.Empty
        End If

        If dftPaths.Count = 1 Then
            Return dftPaths(0)
        End If

        Return String.Format(CultureInfo.InvariantCulture, "{0} DFT seleccionados", dftPaths.Count)
    End Function

    Private Function GetSelectedDimensionDftPathsOrWarn(tag As String, actionText As String) As List(Of String)
        Dim dftPaths = GetSelectedDimensionDftPaths()
        If dftPaths.Count = 0 Then
            AppendDimensionLog("[" & tag & "][WARN] Selecciona al menos un DFT valido para " & actionText & ".")
        End If

        Return dftPaths
    End Function

    Private Sub AppendDimensionBatchHeader(tag As String, dftPaths As IList(Of String))
        AppendDimensionLog("[" & tag & "][UI] DFT seleccionados: " & dftPaths.Count.ToString(CultureInfo.InvariantCulture))
        For Each dftPath In dftPaths
            AppendDimensionLog("[" & tag & "][UI][DFT] " & dftPath)
        Next
    End Sub

    Private Sub SetCleanDimensioningButtonsEnabled(enabled As Boolean)
        If btnRunIntersectionGeometryStudy IsNot Nothing Then btnRunIntersectionGeometryStudy.Enabled = enabled
        If btnRunSdkDimensionMethodLab IsNot Nothing Then btnRunSdkDimensionMethodLab.Enabled = enabled
        If btnRunPhase1DimensionMatrix IsNot Nothing Then btnRunPhase1DimensionMatrix.Enabled = enabled
        If btnDeleteDraftDimensions IsNot Nothing Then btnDeleteDraftDimensions.Enabled = enabled
        If btnPassDimensionsToBlue IsNot Nothing Then btnPassDimensionsToBlue.Enabled = enabled
        If btnInsertAutomaticAxes IsNot Nothing Then btnInsertAutomaticAxes.Enabled = enabled
        If btnAnalyzeDftDimensionsInDimensioning IsNot Nothing Then btnAnalyzeDftDimensionsInDimensioning.Enabled = enabled
    End Sub


    Private Sub InitializeDimensioningOutputFolderRow()
        If txtDimensionOutputFolder IsNot Nothing Then Return

        lblDimensionOutputFolder = New Label() With {
            .Text = "Carpeta de salida",
            .AutoSize = True,
            .Location = New Point(12, 42)
        }

        txtDimensionOutputFolder = New TextBox() With {
            .Location = New Point(142, 39),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        }

        btnSelectDimensionOutputFolder = New Button() With {
            .Text = "Seleccionar",
            .Location = New Point(765, 37),
            .Size = New Size(75, 23),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
            .UseVisualStyleBackColor = True
        }

        AddHandler btnSelectDimensionOutputFolder.Click, AddressOf btnSelectDimensionOutputFolder_Click
        AddHandler txtDimensionOutputFolder.TextChanged, AddressOf txtDimensionOutputFolder_TextChanged

        tabDimensioning.Controls.Add(lblDimensionOutputFolder)
        tabDimensioning.Controls.Add(txtDimensionOutputFolder)
        tabDimensioning.Controls.Add(btnSelectDimensionOutputFolder)

        ResizeDimensioningOutputFolderRow()

        Dim folder As String = MasterOutputPathService.GetSessionFolder()
        If String.IsNullOrWhiteSpace(folder) Then folder = MasterOutputPathService.RootFolder
        txtDimensionOutputFolder.Text = folder

    End Sub

    Private Sub ResizeDimensioningOutputFolderRow()
        If txtDimensionOutputFolder Is Nothing OrElse btnSelectDimensionOutputFolder Is Nothing Then Return
        Dim rightMargin As Integer = 12
        Dim selectWidth As Integer = btnSelectDimensionOutputFolder.Width
        txtDimensionOutputFolder.Width = Math.Max(120, tabDimensioning.ClientSize.Width - txtDimensionOutputFolder.Left - selectWidth - rightMargin - 6)
        btnSelectDimensionOutputFolder.Left = Math.Max(txtDimensionOutputFolder.Right + 6, tabDimensioning.ClientSize.Width - selectWidth - rightMargin)
    End Sub

    Private Sub btnSelectDimensionOutputFolder_Click(sender As Object, e As EventArgs)
        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Seleccionar carpeta de salida"
            Dim currentPath As String = If(txtDimensionOutputFolder Is Nothing, String.Empty, txtDimensionOutputFolder.Text.Trim())
            If Directory.Exists(currentPath) Then
                dialog.SelectedPath = currentPath
            End If
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
            _dimensionOutputFolderSelectedManually = True
            txtDimensionOutputFolder.Text = dialog.SelectedPath
        End Using
    End Sub

    Private Sub txtDimensionOutputFolder_TextChanged(sender As Object, e As EventArgs)
        If txtDimensionOutputFolder IsNot Nothing AndAlso txtDimensionOutputFolder.Focused Then
            _dimensionOutputFolderSelectedManually = True
        End If
    End Sub

    Private Sub InitializeDimensioningProgressMirror()
        If tabDimensioning Is Nothing OrElse progressDimensioning IsNot Nothing Then Return

        InitializeDimensioningOutputFolderRow()
        EnsureDimensioningLabTab()

        btnPassDimensionsToBlue = New Button() With {
            .Name = "btnPassDimensionsToBlue",
            .Text = "Pasar cotas a Azul",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnPassDimensionsToBlue.Click, AddressOf btnPassDimensionsToBlue_Click

        btnInsertAutomaticAxes = New Button() With {
            .Name = "btnInsertAutomaticAxes",
            .Text = "Insertar ejes automáticos en DFT",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnInsertAutomaticAxes.Click, AddressOf btnInsertAutomaticAxes_Click

        btnAnalyzeDftDimensionsInDimensioning = New Button() With {
            .Name = "btnAnalyzeDftDimensionsInDimensioning",
            .Text = "Análisis del DFT y sus dimensions",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnAnalyzeDftDimensionsInDimensioning.Click, AddressOf btnAnalyzeDftDimensions_Click

        btnDeleteDraftDimensions = New Button() With {
            .Name = "btnDeleteDraftDimensions",
            .Text = "Borrar cotas del DFT seleccionado",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnDeleteDraftDimensions.Click, AddressOf btnDeleteDraftDimensions_Click

        btnRunIntersectionGeometryStudy = New Button() With {
            .Name = "btnRunIntersectionGeometryStudy",
            .Text = "Estudio geométrico de intersecciones",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunIntersectionGeometryStudy.Click, AddressOf btnRunIntersectionGeometryStudy_Click

        btnRunSdkDimensionMethodLab = New Button() With {
            .Name = "btnRunSdkDimensionMethodLab",
            .Text = "Laboratorio SDK de cotas (in situ)",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunSdkDimensionMethodLab.Click, AddressOf btnRunSdkDimensionMethodLab_Click

        btnRunDimensionAnchoringLab = New Button() With {
            .Name = "btnRunDimensionAnchoringLab",
            .Text = "LAB - Enganche cotas (GetKeyPoint/SetKeyPoint)",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunDimensionAnchoringLab.Click, AddressOf btnRunDimensionAnchoringLab_Click

        btnRunDimensionBaselineEnganche = New Button() With {
            .Name = "btnRunDimensionBaselineEnganche",
            .Text = "Baseline enganche cotas (antes/despues fuente)",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunDimensionBaselineEnganche.Click, AddressOf btnRunDimensionBaselineEnganche_Click

        btnVerifyDimensionEnganche = New Button() With {
            .Name = "btnVerifyDimensionEnganche",
            .Text = "Verificar enganche cota (indice)",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnVerifyDimensionEnganche.Click, AddressOf btnVerifyDimensionEnganche_Click

        btnRunPhase1DimensionMatrix = New Button() With {
            .Name = "btnRunPhase1DimensionMatrix",
            .Text = "Motor Matriz Fase 1 (DFT real)",
            .UseVisualStyleBackColor = True
        }
        AddHandler btnRunPhase1DimensionMatrix.Click, AddressOf btnRunPhase1DimensionMatrix_Click

        lblDimensionProductionGroup = CreateDimensionSectionLabel("Producción / uso normal")
        lblDimensionDiagnosticsGroup = CreateDimensionSectionLabel("Laboratorio / diagnóstico")
        lblDimensionLabHint = New Label() With {
            .Text = "Selecciona el DFT en la pestaña Acotación. Los logs y el progreso siguen mostrándose allí.",
            .AutoSize = False,
            .Height = 32,
            .ForeColor = Color.FromArgb(80, 80, 80),
            .TextAlign = ContentAlignment.MiddleLeft
        }

        lblDimensioningProgressStatus = CreateProgressMirrorStatusLabel()
        progressDimensioning = CreateProgressMirrorBar()

        tabDimensioning.Controls.Add(btnPassDimensionsToBlue)
        tabDimensioning.Controls.Add(btnInsertAutomaticAxes)
        tabDimensioning.Controls.Add(btnDeleteDraftDimensions)
        tabDimensioning.Controls.Add(lblDimensionProductionGroup)
        tabDimensioning.Controls.Add(lblDimensioningProgressStatus)
        tabDimensioning.Controls.Add(progressDimensioning)

        _tabDimensioningLab.Controls.Add(lblDimensionDiagnosticsGroup)
        _tabDimensioningLab.Controls.Add(lblDimensionLabHint)
        _tabDimensioningLab.Controls.Add(btnRunDimensioningV2)
        _tabDimensioningLab.Controls.Add(btnRunDimensioningV2Recovered)
        _tabDimensioningLab.Controls.Add(btnRunDimCoreRecommended)
        _tabDimensioningLab.Controls.Add(btnRunDimCoreMultiWindow)
        _tabDimensioningLab.Controls.Add(btnRunAdboProbe)
        _tabDimensioningLab.Controls.Add(btnRunAnchorPointLab)
        _tabDimensioningLab.Controls.Add(btnAnalyzeDftDimensionsInDimensioning)
        _tabDimensioningLab.Controls.Add(btnRunIntersectionGeometryStudy)
        _tabDimensioningLab.Controls.Add(btnRunSdkDimensionMethodLab)
        _tabDimensioningLab.Controls.Add(btnRunDimensionAnchoringLab)
        _tabDimensioningLab.Controls.Add(btnRunDimensionBaselineEnganche)
        _tabDimensioningLab.Controls.Add(btnVerifyDimensionEnganche)
        _tabDimensioningLab.Controls.Add(btnRunPhase1DimensionMatrix)

        RegisterProgressMirror(progressDimensioning, lblDimensioningProgressStatus)

        If Not _dimensioningLayoutHooked Then
            AddHandler tabDimensioning.Resize, AddressOf tabDimensioning_LayoutChanged
            AddHandler _tabDimensioningLab.Resize, AddressOf tabDimensioningLab_LayoutChanged
            _dimensioningLayoutHooked = True
        End If

        LayoutDimensioningActionButtons()
        LayoutDimensioningLabButtons()
    End Sub

    Private Sub EnsureDimensioningLabTab()
        If _tabDimensioningLab IsNot Nothing Then Return

        _tabDimensioningLab = New TabPage("Acotación LAB") With {
            .UseVisualStyleBackColor = True
        }

        Dim insertIndex As Integer = tabMain.TabPages.IndexOf(tabDimensioning) + 1
        If insertIndex <= 0 Then insertIndex = tabMain.TabPages.Count
        tabMain.TabPages.Insert(insertIndex, _tabDimensioningLab)
    End Sub

    Private Sub tabDimensioning_LayoutChanged(sender As Object, e As EventArgs)
        ResizeDimensioningOutputFolderRow()
        LayoutDimensioningActionButtons()
    End Sub

    Private Sub tabDimensioningLab_LayoutChanged(sender As Object, e As EventArgs)
        LayoutDimensioningLabButtons()
    End Sub

    Private Function GetDimensionButtonsHeaderTop() As Integer
        Return 74 + DimensionOutputFolderRowHeight
    End Function

    Private Function GetDimensionButtonsTopBase() As Integer
        Return GetDimensionButtonsHeaderTop() + 22
    End Function

    Private Sub LayoutDimensioningActionButtons()
        If tabDimensioning Is Nothing Then Return

        Dim headerTop As Integer = GetDimensionButtonsHeaderTop()
        Dim topBase As Integer = GetDimensionButtonsTopBase()
        Dim margin As Integer = DimensionButtonMargin
        Dim contentWidth As Integer = Math.Max(100, tabDimensioning.ClientSize.Width - margin * 2)
        Dim productionButtons As Button() = {
            btnRunDimPatternRecommended,
            btnPassDimensionsToBlue,
            btnDeleteDraftDimensions,
            btnInsertAutomaticAxes
        }

        If lblDimensionProductionGroup IsNot Nothing Then
            lblDimensionProductionGroup.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            lblDimensionProductionGroup.SetBounds(margin, headerTop, contentWidth, 18)
        End If

        LayoutDimensioningButtonColumn(productionButtons, margin, topBase, contentWidth, DimensionButtonRowHeight, DimensionButtonRowStep)

        Dim rowCount As Integer = CountDimensioningButtons(productionButtons)
        Dim progressTop As Integer = topBase + rowCount * DimensionButtonRowStep + 4

        If lblDimensioningProgressStatus IsNot Nothing Then
            lblDimensioningProgressStatus.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            lblDimensioningProgressStatus.SetBounds(margin, progressTop, contentWidth, 18)
        End If

        If progressDimensioning IsNot Nothing Then
            progressDimensioning.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            progressDimensioning.SetBounds(margin, progressTop + 21, contentWidth, 18)
        End If

        If txtDimensionLog IsNot Nothing Then
            txtDimensionLog.Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            txtDimensionLog.SetBounds(margin,
                                      progressTop + 46,
                                      contentWidth,
                                      Math.Max(120, tabDimensioning.ClientSize.Height - progressTop - 58))
        End If
    End Sub

    Private Sub LayoutDimensioningLabButtons()
        If _tabDimensioningLab Is Nothing Then Return

        Dim margin As Integer = 12
        Dim headerTop As Integer = 14
        Dim contentWidth As Integer = Math.Max(100, _tabDimensioningLab.ClientSize.Width - margin * 2)

        If lblDimensionDiagnosticsGroup IsNot Nothing Then
            lblDimensionDiagnosticsGroup.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            lblDimensionDiagnosticsGroup.SetBounds(margin, headerTop, contentWidth, 18)
        End If

        If lblDimensionLabHint IsNot Nothing Then
            lblDimensionLabHint.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            lblDimensionLabHint.SetBounds(margin, headerTop + 22, contentWidth, 32)
        End If

        Dim labButtons As Button() = {
            btnRunDimensioningV2,
            btnRunDimensioningV2Recovered,
            btnRunDimCoreRecommended,
            btnRunDimCoreMultiWindow,
            btnRunAdboProbe,
            btnRunAnchorPointLab,
            btnAnalyzeDftDimensionsInDimensioning,
            btnRunIntersectionGeometryStudy,
            btnRunSdkDimensionMethodLab,
            btnRunDimensionAnchoringLab,
            btnRunDimensionBaselineEnganche,
            btnVerifyDimensionEnganche,
            btnRunPhase1DimensionMatrix
        }

        LayoutDimensioningButtonColumn(labButtons, margin, headerTop + 62, contentWidth, DimensionButtonRowHeight, DimensionButtonRowStep)
    End Sub

    Private Shared Function CreateDimensionSectionLabel(text As String) As Label
        Return New Label() With {
            .Text = text,
            .AutoSize = False,
            .Height = 18,
            .Font = New Font(SystemFonts.DefaultFont, FontStyle.Bold),
            .ForeColor = Color.FromArgb(55, 55, 55),
            .TextAlign = ContentAlignment.MiddleLeft
        }
    End Function

    Private Shared Sub LayoutDimensioningButtonColumn(buttons As Button(),
                                                      x As Integer,
                                                      topBase As Integer,
                                                      width As Integer,
                                                      height As Integer,
                                                      rowStep As Integer)
        For i As Integer = 0 To buttons.Length - 1
            Dim button As Button = buttons(i)
            If button Is Nothing Then Continue For
            button.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            button.SetBounds(x, topBase + i * rowStep, width, height)
        Next
    End Sub

    Private Shared Function CountDimensioningButtons(buttons As Button()) As Integer
        Dim count As Integer = 0
        For Each button As Button In buttons
            If button IsNot Nothing Then count += 1
        Next
        Return count
    End Function


    Private Function DeleteAllDimensionsFromDraft(dftPath As String) As DraftDimensionDeletionResult
        Dim result As New DraftDimensionDeletionResult()
        Dim app As SolidEdgeFramework.Application = Nothing
        Dim draft As DraftDocument = Nothing
        Dim openedHere As Boolean = False
        Dim createdApp As Boolean = False

        Try
            OleMessageFilter.Register()
            Try
                app = CType(Marshal.GetActiveObject("SolidEdge.Application"), SolidEdgeFramework.Application)
            Catch
                Dim appType As Type = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
                If appType Is Nothing Then Throw New InvalidOperationException("Solid Edge no está registrado como SolidEdge.Application.")
                app = CType(Activator.CreateInstance(appType), SolidEdgeFramework.Application)
                createdApp = True
            End Try

            If app Is Nothing Then Throw New InvalidOperationException("No se pudo abrir Solid Edge.")
            Try
                app.Visible = True
            Catch
            End Try

            Dim openDoc As Object = FindOpenDraftDocument(app, dftPath)
            If openDoc Is Nothing Then
                openDoc = app.Documents.Open(dftPath)
                openedHere = True
            End If

            draft = TryCast(openDoc, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento seleccionado no es DraftDocument.")

            Dim sheets As Object = Nothing
            Try
                sheets = draft.Sheets
            Catch ex As Exception
                Throw New InvalidOperationException("No se pudieron leer las hojas del DFT: " & ex.Message, ex)
            End Try

            Dim sheetCount As Integer = SafeCollectionCount(sheets)
            For i As Integer = 1 To sheetCount
                Dim sheet As Object = Nothing
                Try
                    sheet = CallByName(sheets, "Item", CallType.Method, i)
                Catch ex As Exception
                    result.Errors.Add("No se pudo acceder a la hoja #" & i.ToString(CultureInfo.InvariantCulture) & ": " & ex.Message)
                    Continue For
                End Try

                result.SheetsVisited += 1
                DeleteDimensionsFromSheet(sheet, result)
            Next

            Try
                If result.DimensionsDeleted > 0 Then draft.Save()
            Catch ex As Exception
                result.Errors.Add("No se pudo guardar el DFT tras borrar cotas: " & ex.Message)
            End Try

            result.Success = result.Errors.Count = 0
            Return result
        Finally
            Try
                If draft IsNot Nothing Then draft.Activate()
            Catch
            End Try
            Try
                If draft IsNot Nothing AndAlso Marshal.IsComObject(draft) Then Marshal.ReleaseComObject(draft)
            Catch
            End Try
            Try
                If createdApp AndAlso app IsNot Nothing Then app.Quit()
            Catch
            End Try
            Try
                If app IsNot Nothing AndAlso Marshal.IsComObject(app) Then Marshal.ReleaseComObject(app)
            Catch
            End Try
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Private Function ApplyBlueColorToAllDimensionsInDraft(dftPath As String) As DraftDimensionBlueColorResult
        Dim result As New DraftDimensionBlueColorResult()
        Dim app As SolidEdgeFramework.Application = Nothing
        Dim draft As DraftDocument = Nothing
        Dim createdApp As Boolean = False

        Try
            OleMessageFilter.Register()
            Try
                app = CType(Marshal.GetActiveObject("SolidEdge.Application"), SolidEdgeFramework.Application)
            Catch
                Dim appType As Type = Type.GetTypeFromProgID("SolidEdge.Application", throwOnError:=False)
                If appType Is Nothing Then Throw New InvalidOperationException("Solid Edge no está registrado como SolidEdge.Application.")
                app = CType(Activator.CreateInstance(appType), SolidEdgeFramework.Application)
                createdApp = True
            End Try

            If app Is Nothing Then Throw New InvalidOperationException("No se pudo abrir Solid Edge.")
            Try
                app.Visible = True
            Catch
            End Try

            Dim normalizedPath As String = Path.GetFullPath(dftPath)
            Dim openDoc As Object = FindOpenDraftDocument(app, normalizedPath)
            If openDoc Is Nothing Then
                openDoc = app.Documents.Open(normalizedPath)
            End If

            draft = TryCast(openDoc, DraftDocument)
            If draft Is Nothing Then Throw New InvalidCastException("El documento seleccionado no es DraftDocument.")

            Dim selectSet As Object = Nothing
            Try
                selectSet = draft.SelectSet
                selectSet.RemoveAll()
            Catch ex As Exception
                result.Errors.Add("No se pudo preparar SelectSet: " & ex.Message)
            End Try

            Dim sheets As Object = Nothing
            Try
                sheets = draft.Sheets
            Catch ex As Exception
                Throw New InvalidOperationException("No se pudieron leer las hojas del DFT: " & ex.Message, ex)
            End Try

            Dim sheetCount As Integer = SafeCollectionCount(sheets)
            For i As Integer = 1 To sheetCount
                Dim sheet As Object = Nothing
                Try
                    sheet = CallByName(sheets, "Item", CallType.Method, i)
                Catch ex As Exception
                    result.Errors.Add("No se pudo acceder a la hoja #" & i.ToString(CultureInfo.InvariantCulture) & ": " & ex.Message)
                    Continue For
                End Try

                result.SheetsVisited += 1
                ApplyBlueColorToSheetDimensions(sheet, selectSet, result)
            Next

            Try
                If result.DimensionsColored > 0 Then draft.Save()
            Catch ex As Exception
                result.Errors.Add("No se pudo guardar el DFT tras colorear cotas: " & ex.Message)
            End Try

            result.Success = result.Errors.Count = 0
            Return result
        Finally
            Try
                If draft IsNot Nothing Then draft.Activate()
            Catch
            End Try
            Try
                If draft IsNot Nothing AndAlso Marshal.IsComObject(draft) Then Marshal.ReleaseComObject(draft)
            Catch
            End Try
            Try
                If createdApp AndAlso app IsNot Nothing Then app.Quit()
            Catch
            End Try
            Try
                If app IsNot Nothing AndAlso Marshal.IsComObject(app) Then Marshal.ReleaseComObject(app)
            Catch
            End Try
            Try
                OleMessageFilter.Revoke()
            Catch
            End Try
        End Try
    End Function

    Private Sub ApplyBlueColorToSheetDimensions(sheet As Object,
                                                selectSet As Object,
                                                result As DraftDimensionBlueColorResult)
        If sheet Is Nothing OrElse result Is Nothing Then Return

        Dim dims As Object = Nothing
        Try
            dims = CallByName(sheet, "Dimensions", CallType.Get)
        Catch ex As Exception
            result.Errors.Add("No se pudo acceder a Dimensions de una hoja: " & ex.Message)
            Return
        End Try

        Dim count As Integer = SafeCollectionCount(dims)
        result.DimensionsFound += count
        If count <= 0 Then Return

        For i As Integer = 1 To count
            Dim dimObj As Object = Nothing
            Try
                dimObj = CallByName(dims, "Item", CallType.Method, i)
            Catch ex As Exception
                result.DimensionsFailed += 1
                result.Errors.Add("No se pudo leer una cota: " & ex.Message)
                Continue For
            End Try

            If Phase1DimensionAcceptanceGate.TryApplyBlueColor(dimObj) Then
                result.DimensionsColored += 1
            Else
                result.DimensionsFailed += 1
            End If

            If selectSet Is Nothing Then Continue For
            Try
                selectSet.Add(dimObj)
                result.DimensionsSelected += 1
            Catch ex As Exception
                result.Errors.Add("No se pudo seleccionar una cota: " & ex.Message)
            End Try
        Next
    End Sub

    Private Sub DeleteDimensionsFromSheet(sheet As Object, result As DraftDimensionDeletionResult)
        If sheet Is Nothing OrElse result Is Nothing Then Return

        Dim dims As Object = Nothing
        Try
            dims = CallByName(sheet, "Dimensions", CallType.Get)
        Catch ex As Exception
            result.Errors.Add("No se pudo acceder a Dimensions de una hoja: " & ex.Message)
            Return
        End Try

        Dim count As Integer = SafeCollectionCount(dims)
        result.DimensionsFound += count
        If count <= 0 Then Return

        Dim snapshot As New List(Of Object)()
        For i As Integer = 1 To count
            Try
                Dim dimObj As Object = CallByName(dims, "Item", CallType.Method, i)
                If dimObj IsNot Nothing Then snapshot.Add(dimObj)
            Catch ex As Exception
                result.Errors.Add("No se pudo leer una cota de la hoja: " & ex.Message)
            End Try
        Next

        For Each dimObj In snapshot
            Try
                CallByName(dimObj, "Delete", CallType.Method)
                result.DimensionsDeleted += 1
            Catch ex As Exception
                result.Errors.Add("No se pudo borrar una cota: " & ex.Message)
            End Try
        Next
    End Sub

    Private Function SafeCollectionCount(collection As Object) As Integer
        If collection Is Nothing Then Return 0
        Try
            Return Convert.ToInt32(CallByName(collection, "Count", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            Return 0
        End Try
    End Function

    ' Moved to partial class: Dimensioning.Lab

    ' Moved to partial class: Dimensioning.Common

    Private Class DraftDimensionDeletionResult
        Public Property Success As Boolean
        Public Property SheetsVisited As Integer
        Public Property DimensionsFound As Integer
        Public Property DimensionsDeleted As Integer
        Public Property Errors As New List(Of String)()
    End Class

    Private Class DraftDimensionBlueColorResult
        Public Property Success As Boolean
        Public Property SheetsVisited As Integer
        Public Property DimensionsFound As Integer
        Public Property DimensionsColored As Integer
        Public Property DimensionsSelected As Integer
        Public Property DimensionsFailed As Integer
        Public Property Errors As New List(Of String)()
    End Class
End Class
