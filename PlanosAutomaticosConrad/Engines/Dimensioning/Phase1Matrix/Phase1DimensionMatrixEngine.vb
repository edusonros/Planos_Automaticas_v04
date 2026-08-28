Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.DimensioningCommon
Imports PlanosAutomaticosConrad.GeometryStudy
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport
Imports Dimension = SolidEdgeFrameworkSupport.Dimension

Namespace Phase1Dimensioning

  Public Class Phase1DimensionMatrixEngine
    Private ReadOnly _logger As AppLogger
    Private _activeViews As IList(Of SdkDimensionViewInfo)
    Private _viewContexts As IList(Of Phase1ViewContext)
    Private _principalViewName As String

    Public Sub New(logger As AppLogger)
      _logger = If(logger, New AppLogger())
    End Sub

    Public Function Run(draft As DraftDocument, dftPath As String) As Phase1DimensionDocumentResult
      Dim runStartedAt As DateTime = DateTime.UtcNow
      Dim docResult As New Phase1DimensionDocumentResult With {.DftPath = dftPath}
      If draft Is Nothing Then
        docResult.Messages.Add("DraftDocument nulo.")
        Return docResult
      End If

      Try
        _logger.Log("[PHASE1][CHECKPOINT] " & Phase1DevelopmentCheckpoint.Tag & " — " & Phase1DevelopmentCheckpoint.Summary)
        Phase1DimensionPlacementAudit.Reset()
        If Phase1PlacementPreferences.EnableDimensionPlacementAudit Then
          _logger.Log("[PHASE1][DIM_AUDIT] ON — log TrackDistance/Range/DisplayLineCount sobre Dimension")
        End If
        If Phase1PlacementPreferences.UseExteriorLanePlacement Then
          _logger.Log("[PHASE1][PLACEMENT] Exterior ON — H=" & If(Phase1PlacementPreferences.PreferHorizontalTop, "TOP", "BOTTOM") &
                      " V=" & If(Phase1PlacementPreferences.PreferVerticalLeft, "LEFT", "RIGHT") &
                      " dedupe=" & Phase1PlacementPreferences.RemoveDuplicatesPerView.ToString())
        Else
          _logger.Log("[PHASE1][PLACEMENT] Exterior OFF (comportamiento anterior)")
        End If

        Dim sheet As Sheet = draft.ActiveSheet
        If sheet Is Nothing Then
          docResult.Messages.Add("ActiveSheet nulo.")
          Return docResult
        End If

        Dim dims = CType(sheet.Dimensions, Dimensions)
        Dim views = ScanViews(sheet)
        _activeViews = views
        docResult.ViewsScanned = views.Count

        Dim viewContexts = Phase1DimensionViewPolicy.BuildContexts(views)
        _viewContexts = viewContexts
        docResult.ViewAuditLines = Phase1DimensionViewPolicy.BuildViewAuditLines(viewContexts)
        For Each line In docResult.ViewAuditLines
          _logger.Log(line)
        Next
        Dim principal = viewContexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.IsPrincipal)
        If principal IsNot Nothing AndAlso principal.View IsNot Nothing Then
          docResult.PrincipalViewName = principal.View.ViewName
          docResult.PrincipalSelectionNote = principal.View.PrincipalSelectionNote
          _principalViewName = principal.View.ViewName
          _logger.Log("[PHASE1][PRINCIPAL] view=" & principal.View.ViewName &
                      " note=" & If(principal.View.PrincipalSelectionNote, ""))
        End If
        Dim flatCtx = viewContexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.IsFlatView)
        If flatCtx IsNot Nothing AndAlso flatCtx.View IsNot Nothing Then
          _logger.Log("[PHASE1][FLAT] view=" & flatCtx.View.ViewName & " circles=" & flatCtx.View.Circles.ToString(CultureInfo.InvariantCulture))
        End If

        Dim geomList = views.Where(Function(v) v.Geometry IsNot Nothing).Select(Function(v) v.Geometry).ToList()
        Dim protectedZones = Phase1DimensionAcceptanceGate.BuildProtectedZones(sheet, geomList, _logger)
        Dim laneStacks As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Dim duplicateRegistry As New Phase1DimensionDuplicateRegistry()
        Dim acceptedDimensions As New List(Of Dimension)()

        Dim orderedContexts = viewContexts.
            Where(Function(c) c IsNot Nothing AndAlso c.View IsNot Nothing).
            OrderBy(Function(c) ViewDimensioningOrder(c)).
            ToList()

        For Each ctx In orderedContexts
          Dim view = ctx.View
          If view Is Nothing Then Continue For

          If view.IsIsometric OrElse Not view.IsDimensionable Then
            docResult.ViewsExcluded += 1
            Dim skipAttempt As New Phase1DimensionAttempt With {
              .RuleId = Phase1MatrixRuleId.ExcludeIsometric,
              .RuleName = "Excluir isometrica",
              .ViewIndex = view.ViewIndex,
              .ViewName = view.ViewName,
              .Accepted = False,
              .RejectReason = "VIEW_SKIP",
              .Notes = If(view.IsIsometric, "SkippedIsometric", "NotDimensionable")
            }
            AddFilteredAttempt(docResult, skipAttempt)
            Continue For
          End If

          If Phase1DimensionViewPolicy.ShouldSkipEntireView(ctx) Then
            docResult.ViewsExcluded += 1
            Dim skipAttempt As New Phase1DimensionAttempt With {
              .RuleId = Phase1MatrixRuleId.ExcludeIsometric,
              .RuleName = "Excluir vista auxiliar",
              .ViewIndex = view.ViewIndex,
              .ViewName = view.ViewName,
              .Accepted = False,
              .RejectReason = "VIEW_SKIP_AUXILIARY",
              .Notes = "inclinedRatio=" & Fmt(ctx.InclinedLineRatio) & " edgeLike=" & ctx.IsEdgeLike.ToString()
            }
            AddFilteredAttempt(docResult, skipAttempt)
            Continue For
          End If

          Dim horizontalSpan = ctx.HorizontalSpan
          Dim verticalSpan = ctx.VerticalSpan
          _logger.Log("[PHASE1][SPAN] view=" & view.ViewName &
                      " principal=" & ctx.IsPrincipal.ToString() &
                      " flat=" & ctx.IsFlatView.ToString() &
                      " role=" & Phase1ViewPlacementProfile.ResolveRole(ctx, orderedContexts).ToString() &
                      " horizontalSpan=" & Fmt(horizontalSpan) &
                      " verticalSpan=" & Fmt(verticalSpan))

          If Phase1DimensionViewPolicy.ShouldCreateTotals(ctx, orderedContexts) Then
            CreateExteriorTotals(docResult, dims, view, ctx, protectedZones, laneStacks, horizontalSpan, verticalSpan, duplicateRegistry, acceptedDimensions)
          Else
            Dim edgeSkip = Phase1DimensionViewPolicy.ShouldSkipAsEdgeProjection(ctx, orderedContexts)
            RegisterSkippedPolicy(docResult, view, Phase1MatrixRuleId.TotalHorizontalSpanX,
                                "Total horizontal span X",
                                If(edgeSkip, "VIEW_SKIP_EDGE_PROJECTION", "VIEW_SKIP_AUXILIARY_TOTAL"),
                                If(edgeSkip, "Vista canto omitida; cotas en desarrollo plano", "Totales omitidos en vista auxiliar/no dimensionable"))
            RegisterSkippedPolicy(docResult, view, Phase1MatrixRuleId.TotalVerticalSpanY,
                                "Total vertical span Y",
                                If(edgeSkip, "VIEW_SKIP_EDGE_PROJECTION", "VIEW_SKIP_AUXILIARY_TOTAL"),
                                If(edgeSkip, "Vista canto omitida; cotas en desarrollo plano", "Totales omitidos en vista auxiliar/no dimensionable"))
          End If

          If Phase1DimensionViewPolicy.ShouldCreateHoleChains(ctx, orderedContexts) Then
            CreateHoleChains(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          End If

          If Phase1DimensionViewPolicy.ShouldCreateDiameters(ctx, orderedContexts) Then
            CreateDiameters(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          Else
            RegisterSkippedPolicy(docResult, view, Phase1MatrixRuleId.CircularDiameter,
                                    "Diametro agujero visible", "VIEW_SKIP_NON_PLATE",
                                    "Diametros solo en vista principal o flat")
          End If

          If Phase1DimensionViewPolicy.ShouldCreatePartials(ctx, orderedContexts) Then
            CreatePartialLengths(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          End If

          If Phase1DimensionViewPolicy.ShouldCreateRadii(ctx, orderedContexts) Then
            CreateRadii(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          End If
        Next

        If Phase1PlacementPreferences.UseExteriorLanePlacement OrElse Phase1PlacementPreferences.RemoveDuplicatesPerView Then
          Phase1ExteriorPlacementService.AdjustAcceptedDimensions(acceptedDimensions, _activeViews, _logger)
          Phase1ExteriorPlacementService.RemoveDuplicateDimensionsPerView(acceptedDimensions, _activeViews, _logger)
        End If

        docResult.DimensionsColoredBlue = Phase1DimensionAcceptanceGate.ApplyBlueColorBatch(acceptedDimensions, _logger)
        If Phase1PlacementPreferences.EnableViewCorridorAdjustment Then
          Phase1ViewCorridorService.AdjustViewsForAcceptedDimensions(_activeViews, acceptedDimensions, _principalViewName, _logger)
        End If
        ' Tras acotar: PART LIST + cajetin (L/H/D desde cotas totales, espesor desde la pieza).
        DrawingMetadataService.TryRefreshPartListFromDraftDocument(draft, dftPath, _logger)
        _logger.Log("[PHASE1][METADATA] " & Phase1DevelopmentCheckpoint.Summary)
        draft.Save()
        docResult.Saved = True
        docResult.Processed = True
        docResult.DimensionsAccepted = docResult.Attempts.Where(Function(a) a.Accepted).Count()
        docResult.DimensionsRejected = docResult.Attempts.Where(Function(a) a.Created AndAlso Not a.Accepted).Count()
        docResult.DimensionsSkipped = docResult.Attempts.Where(Function(a) Not a.Created AndAlso
                                                                           Not String.IsNullOrWhiteSpace(a.RejectReason) AndAlso
                                                                           a.RejectReason.StartsWith("SKIP_", StringComparison.OrdinalIgnoreCase)).Count() +
                                        docResult.Attempts.Where(Function(a) Not a.Created AndAlso
                                                                           Not String.IsNullOrWhiteSpace(a.RejectReason) AndAlso
                                                                           a.RejectReason.StartsWith("VIEW_SKIP_", StringComparison.OrdinalIgnoreCase)).Count()
        Phase1DimensionFilterCatalog.LogRejectionSummary(_logger, docResult.Attempts)
        docResult.DimensionAuditReportPath = Phase1DimensionPlacementAudit.WriteReport(
            dftPath, acceptedDimensions.Cast(Of Object)().ToList(), _activeViews, _logger)
      Catch ex As Exception
        docResult.ComErrors += 1
        docResult.Messages.Add(ex.Message)
        _logger.Error("[PHASE1][FAIL] " & ex.Message)
      End Try

      Dim runFinishedAt As DateTime = DateTime.UtcNow
      docResult.ComparableRunResult = DimensioningComparisonReportWriter.FromPhase1(docResult, runStartedAt, runFinishedAt)

      Return docResult
    End Function

    Private Sub RegisterSkippedPolicy(docResult As Phase1DimensionDocumentResult,
                                      view As SdkDimensionViewInfo,
                                      ruleId As Phase1MatrixRuleId,
                                      ruleName As String,
                                      rejectReason As String,
                                      notes As String)
      AddFilteredAttempt(docResult, New Phase1DimensionAttempt With {
        .RuleId = ruleId,
        .RuleName = ruleName,
        .ViewIndex = view.ViewIndex,
        .ViewName = view.ViewName,
        .Accepted = False,
        .RejectReason = rejectReason,
        .Notes = notes
      })
    End Sub

    Private Sub AddFilteredAttempt(docResult As Phase1DimensionDocumentResult, attempt As Phase1DimensionAttempt)
      If attempt Is Nothing Then Return
      Phase1DimensionFilterCatalog.LogSkippedByFilter(_logger, attempt)
      docResult.Attempts.Add(attempt)
    End Sub

    Private Sub CreateDiameters(docResult As Phase1DimensionDocumentResult,
                                dims As Dimensions,
                                view As SdkDimensionViewInfo,
                                ctx As Phase1ViewContext,
                                protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                laneStacks As Dictionary(Of String, Integer),
                                duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                acceptedDimensions As IList(Of Dimension))
      If view.Geometry Is Nothing OrElse view.Geometry.Circles Is Nothing Then Return

      Dim groups = view.Geometry.Circles.
        GroupBy(Function(c) Math.Round(ResolveExpectedModelDiameter(c, view), 4)).
        OrderBy(Function(g) g.Key).
        ToList()

      For Each grp In groups
        Dim circle = grp.First()
        Dim holeCount = grp.Count()
        Dim expectedModel = ResolveExpectedModelDiameter(circle, view)
        Dim attempt As New Phase1DimensionAttempt With {
          .RuleId = Phase1MatrixRuleId.CircularDiameter,
          .RuleName = "Diametro agujero visible",
          .ViewIndex = view.ViewIndex,
          .ViewName = view.ViewName,
          .MethodName = "AddCircularDiameter",
          .ExpectedModelValue = expectedModel,
          .ExpectedSheetValue = circle.Radius * 2.0R
        }
        If holeCount > 1 Then
          attempt.RuleId = Phase1MatrixRuleId.PatternQuantityDiameter
          attempt.RuleName = "Diametro patron con cantidad"
          attempt.Notes = holeCount.ToString(CultureInfo.InvariantCulture) & "x diametro patron"
        End If

        If duplicateRegistry.ShouldSkipViewDuplicate(Phase1MatrixRuleId.CircularDiameter, view.ViewName, expectedModel) OrElse
           duplicateRegistry.ShouldSkipDocumentDuplicate(Phase1MatrixRuleId.CircularDiameter, expectedModel) Then
          attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
          attempt.RuleName = "No repetir dimension funcional"
          attempt.RejectReason = "SKIP_DUPLICATE"
          attempt.Notes = "Diametro equivalente ya aceptado"
          AddFilteredAttempt(docResult, attempt)
          Continue For
        End If

        Try
          Dim created As Object = Nothing
          Dim methodUsed As String = String.Empty
          Dim transform = SdkDrawingViewCoordinateTransform.TryBuildCircleProximityPoint(view.ViewObject, circle, view)
          Dim anchorX = If(transform.TransformStatus = "Ok", transform.SheetX, circle.CenterX)
          Dim anchorY = If(transform.TransformStatus = "Ok", transform.SheetY, circle.CenterY)
          If Not DimensionPlacementService.TryCreateDiameter(dims, circle.Obj, anchorX, anchorY, _logger, "PHASE1_DIA_" & view.ViewName, created, methodUsed) Then
            attempt.RejectReason = "CREATE_FAIL"
            AddFilteredAttempt(docResult, attempt)
            Continue For
          End If

          ApplyLanePlacement(created, view, laneStacks)
          Dim dimObj = TryCast(created, Dimension)
          If dimObj IsNot Nothing AndAlso FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
            duplicateRegistry.RegisterAccepted(Phase1MatrixRuleId.CircularDiameter, view.ViewName, attempt.CreatedValue)
          End If
          docResult.Attempts.Add(attempt)
        Catch ex As Exception
          attempt.RejectReason = "COM_ERROR"
          attempt.Notes = ex.Message
          docResult.ComErrors += 1
          AddFilteredAttempt(docResult, attempt)
        End Try
      Next
    End Sub

    Private Sub CreateRadii(docResult As Phase1DimensionDocumentResult,
                            dims As Dimensions,
                            view As SdkDimensionViewInfo,
                            ctx As Phase1ViewContext,
                            protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                            laneStacks As Dictionary(Of String, Integer),
                            duplicateRegistry As Phase1DimensionDuplicateRegistry,
                            acceptedDimensions As IList(Of Dimension))
      If view.Geometry Is Nothing OrElse view.Geometry.Arcs Is Nothing Then Return

      For Each arc In view.Geometry.Arcs
        Dim expectedModel = ResolveExpectedModelRadius(arc, view)
        If Double.IsNaN(expectedModel) OrElse expectedModel > 0.02R Then
          If Not Double.IsNaN(expectedModel) AndAlso expectedModel > 0.02R Then
            AddFilteredAttempt(docResult, New Phase1DimensionAttempt With {
              .RuleId = Phase1MatrixRuleId.BasicRadius,
              .RuleName = "Radio basico arco",
              .ViewIndex = view.ViewIndex,
              .ViewName = view.ViewName,
              .MethodName = "AddRadius",
              .ExpectedModelValue = expectedModel,
              .Accepted = False,
              .RejectReason = "SKIP_RADIUS_TOO_LARGE",
              .Notes = "radioModelo=" & Fmt(expectedModel) & " max=0.02"
            })
          End If
          Continue For
        End If

        Dim attempt As New Phase1DimensionAttempt With {
          .RuleId = Phase1MatrixRuleId.BasicRadius,
          .RuleName = "Radio basico arco",
          .ViewIndex = view.ViewIndex,
          .ViewName = view.ViewName,
          .MethodName = "AddRadius",
          .ExpectedModelValue = expectedModel,
          .ExpectedSheetValue = arc.Radius
        }

        If duplicateRegistry.ShouldSkipViewDuplicate(Phase1MatrixRuleId.BasicRadius, view.ViewName, expectedModel) Then
          attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
          attempt.RuleName = "No repetir dimension funcional"
          attempt.RejectReason = "SKIP_DUPLICATE"
          attempt.Notes = "Radio equivalente ya aceptado en vista"
          AddFilteredAttempt(docResult, attempt)
          Continue For
        End If

        Try
          Dim created As Object = Nothing
          Dim methodUsed As String = String.Empty
          Dim transform = SdkDrawingViewCoordinateTransform.TryTransformViewPoint(view.ViewObject, arc.ViewCenterX, arc.ViewCenterY, view)
          Dim anchorX = If(transform.TransformStatus = "Ok", transform.SheetX, arc.CenterX)
          Dim anchorY = If(transform.TransformStatus = "Ok", transform.SheetY, arc.CenterY)
          If Not DimensionPlacementService.TryCreateRadius(dims, arc.Obj, anchorX, anchorY, _logger, "PHASE1_R_" & view.ViewName, created, methodUsed) Then
            attempt.RejectReason = "CREATE_FAIL"
            AddFilteredAttempt(docResult, attempt)
            Continue For
          End If

          ApplyLanePlacement(created, view, laneStacks)
          Dim dimObj = TryCast(created, Dimension)
          If dimObj IsNot Nothing AndAlso FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
            Dim registerValue = If(Double.IsNaN(attempt.CreatedValue), expectedModel, attempt.CreatedValue)
            duplicateRegistry.RegisterAccepted(Phase1MatrixRuleId.BasicRadius, view.ViewName, registerValue)
          End If
          docResult.Attempts.Add(attempt)
        Catch ex As Exception
          attempt.RejectReason = "COM_ERROR"
          attempt.Notes = ex.Message
          docResult.ComErrors += 1
          AddFilteredAttempt(docResult, attempt)
        End Try
      Next
    End Sub

    Private Sub CreateHoleChains(docResult As Phase1DimensionDocumentResult,
                                 dims As Dimensions,
                                 view As SdkDimensionViewInfo,
                                 ctx As Phase1ViewContext,
                                 protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                 laneStacks As Dictionary(Of String, Integer),
                                 duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                 acceptedDimensions As IList(Of Dimension))
      Dim horizontal = Phase1HolePatternService.BuildHorizontalChain(view)
      Dim vertical = Phase1HolePatternService.BuildVerticalChain(view)
      CreateChainSegments(docResult, dims, view, horizontal, Phase1MatrixRuleId.HoleChainHorizontal, "Cadena reparato horizontal", protectedZones, laneStacks, duplicateRegistry, acceptedDimensions, ctx)
      CreateChainSegments(docResult, dims, view, vertical, Phase1MatrixRuleId.HoleChainVertical, "Cadena reparato vertical", protectedZones, laneStacks, duplicateRegistry, acceptedDimensions, ctx)

      If ctx IsNot Nothing AndAlso Phase1DimensionViewPolicy.ShouldDimensionLikePrincipal(ctx) Then
        If Phase1PlacementPreferences.CreateBottomHoleChains Then
          Dim horizontalBottom = Phase1HolePatternService.BuildHorizontalChain(view, preferTop:=False)
          CreateChainSegments(docResult, dims, view, horizontalBottom, Phase1MatrixRuleId.HoleChainHorizontal, "Cadena reparato horizontal inferior", protectedZones, laneStacks, duplicateRegistry, acceptedDimensions, ctx)
        End If
        If Phase1PlacementPreferences.CreateRightHoleChains Then
          Dim verticalRight = Phase1HolePatternService.BuildVerticalChain(view, preferRightColumn:=True)
          CreateChainSegments(docResult, dims, view, verticalRight, Phase1MatrixRuleId.HoleChainVertical, "Cadena reparato vertical derecha", protectedZones, laneStacks, duplicateRegistry, acceptedDimensions, ctx)
        End If
      End If
    End Sub

    Private Sub CreateChainSegments(docResult As Phase1DimensionDocumentResult,
                                    dims As Dimensions,
                                    view As SdkDimensionViewInfo,
                                    segments As IList(Of Phase1ChainSegment),
                                    ruleId As Phase1MatrixRuleId,
                                    ruleName As String,
                                    protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                    laneStacks As Dictionary(Of String, Integer),
                                    duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                    acceptedDimensions As IList(Of Dimension),
                                    ctx As Phase1ViewContext)
      If segments Is Nothing OrElse segments.Count = 0 Then Return

      For Each segment In segments
        Dim attempt As New Phase1DimensionAttempt With {
          .RuleId = ruleId,
          .RuleName = ruleName,
          .ViewIndex = view.ViewIndex,
          .ViewName = view.ViewName,
          .MethodName = "AddDistanceBetweenObjects",
          .ExpectedModelValue = segment.ExpectedModel,
          .Notes = segment.Label
        }

        If duplicateRegistry.ShouldSkipViewDuplicate(ruleId, view.ViewName, segment.ExpectedModel) Then
          attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
          attempt.RuleName = "No repetir dimension funcional"
          attempt.RejectReason = "SKIP_DUPLICATE"
          attempt.Notes = segment.Label & " duplicado"
          AddFilteredAttempt(docResult, attempt)
          Continue For
        End If

        Try
          Dim created As Object = Nothing
          Dim methodUsed As String = String.Empty
          Dim obj1 = ResolveSdkObject(segment.Obj1)
          Dim obj2 = ResolveSdkObject(segment.Obj2)
          If Not DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
              dims, obj1, obj2, segment.SheetX1, segment.SheetY1, segment.SheetX2, segment.SheetY2,
              _logger, "PHASE1_" & segment.Label & "_" & view.ViewName, segment.PreferKeyPoints, created, methodUsed) Then
            attempt.RejectReason = "CREATE_FAIL"
            AddFilteredAttempt(docResult, attempt)
            Continue For
          End If

          ApplyLanePlacement(created, view, laneStacks, view.ViewName & "_" & segment.Axis & "_CHAIN", ruleId, segment.Label, attempt)
          attempt.MethodName = methodUsed
          Dim dimObj = TryCast(created, Dimension)
          If dimObj IsNot Nothing AndAlso FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
            duplicateRegistry.RegisterAccepted(ruleId, view.ViewName, attempt.CreatedValue)
          End If
          docResult.Attempts.Add(attempt)
        Catch ex As Exception
          attempt.RejectReason = "COM_ERROR"
          attempt.Notes = ex.Message
          docResult.ComErrors += 1
          AddFilteredAttempt(docResult, attempt)
        End Try
      Next
    End Sub

    Private Sub CreatePartialLengths(docResult As Phase1DimensionDocumentResult,
                                     dims As Dimensions,
                                     view As SdkDimensionViewInfo,
                                     ctx As Phase1ViewContext,
                                     protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                     laneStacks As Dictionary(Of String, Integer),
                                     duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                     acceptedDimensions As IList(Of Dimension))
      Dim expandPrincipal = ctx IsNot Nothing AndAlso Phase1DimensionViewPolicy.ShouldDimensionLikePrincipal(ctx)
      Dim candidates = Phase1PartialDimensionService.BuildPartialLengthCandidates(view, expandPrincipal)
      For Each line In candidates
        Dim modelLen = Math.Sqrt(((line.ViewX2 - line.ViewX1) * (line.ViewX2 - line.ViewX1)) + ((line.ViewY2 - line.ViewY1) * (line.ViewY2 - line.ViewY1)))
        Dim attempt As New Phase1DimensionAttempt With {
          .RuleId = Phase1MatrixRuleId.PartialLength,
          .RuleName = "Cota parcial lateral",
          .ViewIndex = view.ViewIndex,
          .ViewName = view.ViewName,
          .MethodName = "AddLength",
          .ExpectedModelValue = modelLen,
          .ExpectedSheetValue = line.Length
        }

        If duplicateRegistry.ShouldSkipViewDuplicate(Phase1MatrixRuleId.PartialLength, view.ViewName, modelLen) Then
          attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
          attempt.RuleName = "No repetir dimension funcional"
          attempt.RejectReason = "SKIP_DUPLICATE"
          attempt.Notes = "Parcial equivalente ya aceptado"
          AddFilteredAttempt(docResult, attempt)
          Continue For
        End If

        Try
          Dim dimObj = TryCreateLength(dims, line)
          If dimObj Is Nothing Then
            attempt.RejectReason = "CREATE_FAIL"
            AddFilteredAttempt(docResult, attempt)
            Continue For
          End If

          ApplyLanePlacement(dimObj, view, laneStacks, view.ViewName & "_PARTIAL")
          If FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
            duplicateRegistry.RegisterAccepted(Phase1MatrixRuleId.PartialLength, view.ViewName, attempt.CreatedValue)
          End If
          docResult.Attempts.Add(attempt)
        Catch ex As Exception
          attempt.RejectReason = "COM_ERROR"
          attempt.Notes = ex.Message
          docResult.ComErrors += 1
          AddFilteredAttempt(docResult, attempt)
        End Try
      Next
    End Sub

    Private Sub CreateExteriorTotals(docResult As Phase1DimensionDocumentResult,
                                     dims As Dimensions,
                                     view As SdkDimensionViewInfo,
                                     ctx As Phase1ViewContext,
                                     protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                     laneStacks As Dictionary(Of String, Integer),
                                     horizontalSpan As Double,
                                     verticalSpan As Double,
                                     duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                     acceptedDimensions As IList(Of Dimension))
      Dim role = Phase1ViewPlacementProfile.ResolveRole(ctx, _viewContexts)
      Dim refHorizontal = Phase1ViewPlacementProfile.ResolveReferenceHorizontalSpan(ctx, _viewContexts, role)
      Dim refVertical = Phase1ViewPlacementProfile.ResolveReferenceVerticalSpan(ctx, _viewContexts, role)

      Dim rectangles = SdkIntersectionTestPlanner.BuildRectangles(view.Geometry, _logger)
      Dim hasRectangle = rectangles IsNot Nothing AndAlso rectangles.Count > 0

      If Phase1ViewPlacementProfile.ShouldCreateHorizontalTotal(role) Then
        Dim rectH = If(hasRectangle, SelectRectangleForAxis(rectangles, view, refHorizontal, refVertical, isHorizontal:=True), Nothing)
        CreateHorizontalTotal(docResult, dims, view, rectH, protectedZones, laneStacks, refHorizontal, duplicateRegistry, acceptedDimensions)
      End If

      If Phase1ViewPlacementProfile.ShouldCreateVerticalTotal(role) Then
        Dim rectV = If(hasRectangle, SelectRectangleForAxis(rectangles, view, refHorizontal, refVertical, isHorizontal:=False), Nothing)
        CreateVerticalTotal(docResult, dims, view, rectV, protectedZones, laneStacks, refHorizontal, refVertical, duplicateRegistry, acceptedDimensions)
      End If

      If Phase1ViewPlacementProfile.ShouldCreateSheetThickness(role) Then
        CreateSheetThickness(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
      End If

      If Not hasRectangle Then
        _logger.Log("[PHASE1][RECT] view=" & view.ViewName & " role=" & role.ToString() & " sin rectangulo; totales por lineas exteriores si geometria lo permite")
      End If
    End Sub

    Private Sub CreateSheetThickness(docResult As Phase1DimensionDocumentResult,
                                     dims As Dimensions,
                                     view As SdkDimensionViewInfo,
                                     ctx As Phase1ViewContext,
                                     protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                     laneStacks As Dictionary(Of String, Integer),
                                     duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                     acceptedDimensions As IList(Of Dimension))
      Dim role = Phase1ViewPlacementProfile.ResolveRole(ctx, _viewContexts)
      Dim segment = Phase1SheetThicknessService.TryBuildThicknessSegment(view, role)
      If segment Is Nothing Then Return

      CreateChainSegments(docResult, dims, view,
                          New List(Of Phase1ChainSegment) From {segment},
                          Phase1MatrixRuleId.SheetThickness,
                          "Espesor chapa (lineas paralelas)",
                          protectedZones, laneStacks, duplicateRegistry, acceptedDimensions, ctx)
    End Sub

    Private Shared Function SelectRectangleForAxis(rectangles As IList(Of SdkRectangleCandidate),
                                                   view As SdkDimensionViewInfo,
                                                   horizontalSpan As Double,
                                                   verticalSpan As Double,
                                                   isHorizontal As Boolean) As SdkRectangleCandidate
      If rectangles Is Nothing OrElse rectangles.Count = 0 Then Return Nothing
      Dim scale = If(view Is Nothing OrElse view.ScaleFactor <= 0.0R, 1.0R, view.ScaleFactor)
      Dim targetSpan = If(isHorizontal, horizontalSpan, verticalSpan)
      Dim axisSpan = Function(r As SdkRectangleCandidate) As Double
                       If r Is Nothing Then Return 0.0R
                       Return If(isHorizontal, r.Width, r.Height) / scale
                     End Function

      Dim exteriorCandidates = rectangles.Where(
          Function(r) Double.IsNaN(targetSpan) OrElse axisSpan(r) >= targetSpan * 0.985R).ToList()
      If exteriorCandidates.Count = 0 Then exteriorCandidates = rectangles.ToList()

      Return exteriorCandidates.
        OrderBy(Function(r) AxisSpanMismatchMeters(r, scale, horizontalSpan, verticalSpan, isHorizontal)).
        ThenByDescending(Function(r) If(r.IsExteriorLike, 1, 0)).
        ThenByDescending(Function(r) axisSpan(r)).
        ThenByDescending(Function(r) r.Area).
        First()
    End Function

    Private Shared Function AxisSpanMismatchMeters(rect As SdkRectangleCandidate,
                                                   scale As Double,
                                                   horizontalSpan As Double,
                                                   verticalSpan As Double,
                                                   isHorizontal As Boolean) As Double
      If rect Is Nothing Then Return Double.MaxValue
      If isHorizontal Then
        If Double.IsNaN(horizontalSpan) Then Return 0.0R
        Return Math.Abs((rect.Width / scale) - horizontalSpan)
      End If
      If Double.IsNaN(verticalSpan) Then Return 0.0R
      Return Math.Abs((rect.Height / scale) - verticalSpan)
    End Function

    Private Shared Function ResolveExteriorSpanExpected(bboxSpan As Double, anchorSpan As Double) As Double
      If Double.IsNaN(bboxSpan) Then Return anchorSpan
      If Double.IsNaN(anchorSpan) Then Return bboxSpan
      If anchorSpan < bboxSpan - 0.003R Then Return bboxSpan
      If Phase1DimensionValueHelper.ValuesCloseModel(anchorSpan, bboxSpan) Then Return anchorSpan
      Return bboxSpan
    End Function

    Private Sub CreateHorizontalTotal(docResult As Phase1DimensionDocumentResult,
                                      dims As Dimensions,
                                      view As SdkDimensionViewInfo,
                                      rect As SdkRectangleCandidate,
                                      protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                      laneStacks As Dictionary(Of String, Integer),
                                      horizontalSpan As Double,
                                      duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                      acceptedDimensions As IList(Of Dimension))
      Dim attempt As New Phase1DimensionAttempt With {
        .RuleId = Phase1MatrixRuleId.TotalHorizontalSpanX,
        .RuleName = "Total horizontal span X",
        .ViewIndex = view.ViewIndex,
        .ViewName = view.ViewName,
        .MethodName = "AddDistanceIntersectionToIntersection",
        .ExpectedModelValue = horizontalSpan,
        .HorizontalSpan = horizontalSpan,
        .VerticalSpan = ComputeVerticalSpan(view)
      }

      Dim ptLeft As SdkSheetPointTransformResult = Nothing
      Dim ptRight As SdkSheetPointTransformResult = Nothing
      Dim extBottomLine As DrawingViewLineInfo = Nothing
      Dim extLeftLine As DrawingViewLineInfo = Nothing
      Dim extRightLine As DrawingViewLineInfo = Nothing
      Dim useLineOnly = (rect Is Nothing)
      Dim useBboxAnchors = False
      Dim bboxAnchors As Phase1ExteriorTotalAnchorHelper.BboxTotalAnchors = Nothing

      If useLineOnly Then
        If Not Phase1ExteriorTotalAnchorHelper.TryBuildHorizontalExteriorAnchors(
            view, ptLeft, ptRight, extBottomLine, extLeftLine, extRightLine) Then
          If Phase1ExteriorTotalAnchorHelper.TryBuildHorizontalBboxAnchors(view, bboxAnchors) Then
            ptLeft = bboxAnchors.PointA
            ptRight = bboxAnchors.PointB
            useBboxAnchors = True
            attempt.Notes = If(attempt.Notes, "") & " anchors=bbox_envelope"
          Else
            attempt.RejectReason = "NO_EXTREME_LINES_H"
            attempt.Notes = "Sin lineas exteriores ni envolvente bbox para total horizontal"
            AddFilteredAttempt(docResult, attempt)
            Return
          End If
        Else
          attempt.Notes = If(attempt.Notes, "") & " anchors=exterior_lines"
        End If
      Else
        ptLeft = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomLeft, view)
        ptRight = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomRight, view)
        If Not IsTransformUsable(ptLeft) OrElse Not IsTransformUsable(ptRight) Then
          attempt.RejectReason = "TRANSFORM_FAIL"
          AddFilteredAttempt(docResult, attempt)
          Return
        End If
      End If

      Dim anchorSpan = Phase1DimensionValueHelper.ComputeModelAnchorDistance(ptLeft, ptRight)
      attempt.ExpectedModelValue = ResolveExteriorSpanExpected(horizontalSpan, anchorSpan)

      Dim useExteriorAnchors = useLineOnly OrElse
        Phase1ExteriorTotalAnchorHelper.NeedsExteriorHorizontalAnchors(view, ptLeft, ptRight, horizontalSpan)
      If Not useLineOnly AndAlso useExteriorAnchors Then
        ' Intento sobre puntos temporales: si falla, conservamos las esquinas del
        ' rectangulo (ptLeft/ptRight ya validos) para no perder la cota ni provocar NRE.
        Dim extPtLeft As SdkSheetPointTransformResult = Nothing
        Dim extPtRight As SdkSheetPointTransformResult = Nothing
        Dim extBottomTry As DrawingViewLineInfo = Nothing
        Dim extLeftTry As DrawingViewLineInfo = Nothing
        Dim extRightTry As DrawingViewLineInfo = Nothing
        If Phase1ExteriorTotalAnchorHelper.TryBuildHorizontalExteriorAnchors(view, extPtLeft, extPtRight, extBottomTry, extLeftTry, extRightTry) Then
          ptLeft = extPtLeft
          ptRight = extPtRight
          extBottomLine = extBottomTry
          extLeftLine = extLeftTry
          extRightLine = extRightTry
          attempt.Notes = If(attempt.Notes, "") & " anchors=exterior_bbox"
        Else
          useExteriorAnchors = False
        End If
      ElseIf useLineOnly Then
        useExteriorAnchors = True
      Else
        useExteriorAnchors = False
      End If

      If duplicateRegistry.ShouldSkipViewDuplicate(Phase1MatrixRuleId.TotalHorizontalSpanX, view.ViewName, attempt.ExpectedModelValue) OrElse
         duplicateRegistry.ShouldSkipDocumentDuplicate(Phase1MatrixRuleId.TotalHorizontalSpanX, attempt.ExpectedModelValue) Then
        attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
        attempt.RuleName = "No repetir dimension funcional"
        attempt.RejectReason = "SKIP_DUPLICATE"
        attempt.Notes = "Total horizontal equivalente ya aceptado"
        AddFilteredAttempt(docResult, attempt)
        Return
      End If

      If Not useBboxAnchors AndAlso (ptLeft Is Nothing OrElse ptRight Is Nothing) Then
        attempt.RejectReason = "TRANSFORM_FAIL"
        attempt.Notes = "Anclajes H no disponibles tras intento exterior"
        AddFilteredAttempt(docResult, attempt)
        Return
      End If

      If Not useBboxAnchors AndAlso Math.Abs(ptLeft.RawY - ptRight.RawY) > Math.Max(Math.Abs(horizontalSpan) * 0.05R, 0.002R) Then
        attempt.RejectReason = "AXIS_ANCHOR_INVALID_H"
        attempt.Notes = "Anclajes H sin misma Y"
        AddFilteredAttempt(docResult, attempt)
        Return
      End If

      Try
        Dim dimObj As Dimension = Nothing
        If useBboxAnchors Then
          dimObj = TryCreateBboxTotalDimension(dims, bboxAnchors, attempt, view.ViewName & "_H_TOTAL")
        End If
        If dimObj Is Nothing AndAlso useExteriorAnchors AndAlso extBottomLine IsNot Nothing AndAlso extLeftLine IsNot Nothing AndAlso extRightLine IsNot Nothing Then
          dimObj = TryCreateHorizontalIntersectionDimension(dims, extBottomLine, extLeftLine, extRightLine, ptLeft, ptRight)
        End If
        If dimObj Is Nothing AndAlso Not useLineOnly AndAlso rect IsNot Nothing Then
          dimObj = TryCreateIntersectionDimension(dims, rect, ptLeft, ptRight)
        End If
        If dimObj Is Nothing Then
          attempt.RejectReason = "CREATE_FAIL"
          AddFilteredAttempt(docResult, attempt)
          Return
        End If
        ApplyTotalLanePlacement(dimObj, view, laneStacks, view.ViewName & "_H_TOTAL", isHorizontal:=True, attempt, Phase1MatrixRuleId.TotalHorizontalSpanX)
        If FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
          duplicateRegistry.RegisterAccepted(Phase1MatrixRuleId.TotalHorizontalSpanX, view.ViewName, attempt.CreatedValue)
        End If
        docResult.Attempts.Add(attempt)
      Catch ex As Exception
        attempt.RejectReason = "COM_ERROR"
        attempt.Notes = ex.Message
        docResult.ComErrors += 1
        AddFilteredAttempt(docResult, attempt)
      End Try
    End Sub

    Private Sub CreateVerticalTotal(docResult As Phase1DimensionDocumentResult,
                                    dims As Dimensions,
                                    view As SdkDimensionViewInfo,
                                    rect As SdkRectangleCandidate,
                                    protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                    laneStacks As Dictionary(Of String, Integer),
                                    horizontalSpan As Double,
                                    verticalSpan As Double,
                                    duplicateRegistry As Phase1DimensionDuplicateRegistry,
                                    acceptedDimensions As IList(Of Dimension))
      Dim attempt As New Phase1DimensionAttempt With {
        .RuleId = Phase1MatrixRuleId.TotalVerticalSpanY,
        .RuleName = "Total vertical span Y",
        .ViewIndex = view.ViewIndex,
        .ViewName = view.ViewName,
        .MethodName = "AddDistanceIntersectionToIntersection",
        .ExpectedModelValue = verticalSpan,
        .HorizontalSpan = horizontalSpan,
        .VerticalSpan = verticalSpan
      }

      Dim ptBottom As SdkSheetPointTransformResult = Nothing
      Dim ptTop As SdkSheetPointTransformResult = Nothing
      Dim extBottomLine As DrawingViewLineInfo = Nothing
      Dim extTopLine As DrawingViewLineInfo = Nothing
      Dim extLeftLine As DrawingViewLineInfo = Nothing
      Dim useLineOnly = (rect Is Nothing)
      Dim useBboxAnchors = False
      Dim bboxAnchors As Phase1ExteriorTotalAnchorHelper.BboxTotalAnchors = Nothing

      If useLineOnly Then
        If Not Phase1ExteriorTotalAnchorHelper.TryBuildVerticalExteriorAnchors(
            view, ptBottom, ptTop, extBottomLine, extTopLine, extLeftLine) Then
          If Phase1ExteriorTotalAnchorHelper.TryBuildVerticalBboxAnchors(view, bboxAnchors) Then
            ptBottom = bboxAnchors.PointA
            ptTop = bboxAnchors.PointB
            useBboxAnchors = True
            attempt.Notes = If(attempt.Notes, "") & " anchors=bbox_envelope"
          Else
            attempt.RejectReason = "NO_EXTREME_LINES_V"
            attempt.Notes = "Sin lineas exteriores ni envolvente bbox para total vertical"
            AddFilteredAttempt(docResult, attempt)
            Return
          End If
        Else
          attempt.Notes = If(attempt.Notes, "") & " anchors=exterior_lines"
        End If
      Else
        ptBottom = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomLeft, view)
        ptTop = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.TopLeft, view)
        If Not IsTransformUsable(ptBottom) OrElse Not IsTransformUsable(ptTop) Then
          attempt.RejectReason = "TRANSFORM_FAIL"
          AddFilteredAttempt(docResult, attempt)
          Return
        End If
      End If

      Dim anchorSpan = Phase1DimensionValueHelper.ComputeModelAnchorDistance(ptBottom, ptTop)
      attempt.ExpectedModelValue = ResolveExteriorSpanExpected(verticalSpan, anchorSpan)

      Dim useExteriorAnchors = useLineOnly OrElse
        Phase1ExteriorTotalAnchorHelper.NeedsExteriorVerticalAnchors(view, ptBottom, ptTop, verticalSpan)
      If Not useLineOnly AndAlso useExteriorAnchors Then
        ' Intento sobre puntos temporales: si falla, conservamos las esquinas del
        ' rectangulo (ptBottom/ptTop ya validos) para no perder la cota ni provocar NRE.
        Dim extPtBottom As SdkSheetPointTransformResult = Nothing
        Dim extPtTop As SdkSheetPointTransformResult = Nothing
        Dim extBottomTry As DrawingViewLineInfo = Nothing
        Dim extTopTry As DrawingViewLineInfo = Nothing
        Dim extLeftTry As DrawingViewLineInfo = Nothing
        If Phase1ExteriorTotalAnchorHelper.TryBuildVerticalExteriorAnchors(view, extPtBottom, extPtTop, extBottomTry, extTopTry, extLeftTry) Then
          ptBottom = extPtBottom
          ptTop = extPtTop
          extBottomLine = extBottomTry
          extTopLine = extTopTry
          extLeftLine = extLeftTry
          attempt.Notes = If(attempt.Notes, "") & " anchors=exterior_bbox"
        Else
          useExteriorAnchors = False
        End If
      ElseIf useLineOnly Then
        useExteriorAnchors = True
      Else
        useExteriorAnchors = False
      End If

      If duplicateRegistry.ShouldSkipViewDuplicate(Phase1MatrixRuleId.TotalVerticalSpanY, view.ViewName, attempt.ExpectedModelValue) OrElse
         duplicateRegistry.ShouldSkipDocumentDuplicate(Phase1MatrixRuleId.TotalVerticalSpanY, attempt.ExpectedModelValue) Then
        attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
        attempt.RuleName = "No repetir dimension funcional"
        attempt.RejectReason = "SKIP_DUPLICATE"
        attempt.Notes = "Total vertical equivalente ya aceptado"
        AddFilteredAttempt(docResult, attempt)
        Return
      End If

      If Not useBboxAnchors AndAlso (ptBottom Is Nothing OrElse ptTop Is Nothing) Then
        attempt.RejectReason = "TRANSFORM_FAIL"
        attempt.Notes = "Anclajes V no disponibles tras intento exterior"
        AddFilteredAttempt(docResult, attempt)
        Return
      End If

      If Not useBboxAnchors AndAlso Math.Abs(ptBottom.RawX - ptTop.RawX) > Math.Max(Math.Abs(verticalSpan) * 0.05R, 0.002R) Then
        attempt.RejectReason = "AXIS_ANCHOR_INVALID_V"
        attempt.Notes = "Anclajes V sin misma X"
        AddFilteredAttempt(docResult, attempt)
        Return
      End If

      Try
        Dim dimObj As Dimension = Nothing
        If useBboxAnchors Then
          dimObj = TryCreateBboxTotalDimension(dims, bboxAnchors, attempt, view.ViewName & "_V_TOTAL")
        End If
        If dimObj Is Nothing AndAlso useExteriorAnchors AndAlso extBottomLine IsNot Nothing AndAlso extTopLine IsNot Nothing AndAlso extLeftLine IsNot Nothing Then
          dimObj = TryCreateVerticalIntersectionDimension(dims, extBottomLine, extTopLine, extLeftLine, ptBottom, ptTop)
        End If
        If dimObj Is Nothing AndAlso Not useLineOnly AndAlso rect IsNot Nothing Then
          dimObj = TryCreateVerticalIntersectionDimension(dims, rect, ptBottom, ptTop)
        End If
        If dimObj Is Nothing Then
          attempt.RejectReason = "CREATE_FAIL"
          AddFilteredAttempt(docResult, attempt)
          Return
        End If
        ApplyTotalLanePlacement(dimObj, view, laneStacks, view.ViewName & "_V_TOTAL", isHorizontal:=False, attempt, Phase1MatrixRuleId.TotalVerticalSpanY)
        If FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
          duplicateRegistry.RegisterAccepted(Phase1MatrixRuleId.TotalVerticalSpanY, view.ViewName, attempt.CreatedValue)
        End If
        docResult.Attempts.Add(attempt)
      Catch ex As Exception
        attempt.RejectReason = "COM_ERROR"
        attempt.Notes = ex.Message
        docResult.ComErrors += 1
        AddFilteredAttempt(docResult, attempt)
      End Try
    End Sub

    Private Function ResolvePlacementRole(view As SdkDimensionViewInfo) As Phase1ViewPlacementRole
      Dim ctx = Phase1DimensionViewPolicy.TryGetContext(_viewContexts, view)
      Return Phase1ViewPlacementProfile.ResolveRole(ctx, _viewContexts)
    End Function

    Private Sub ApplyTotalLanePlacement(dimObj As Object,
                                        view As SdkDimensionViewInfo,
                                        laneStacks As Dictionary(Of String, Integer),
                                        laneKey As String,
                                        isHorizontal As Boolean,
                                        attempt As Phase1DimensionAttempt,
                                        ruleId As Phase1MatrixRuleId)
      If dimObj Is Nothing OrElse view Is Nothing Then Return
      Dim key = If(String.IsNullOrWhiteSpace(laneKey), view.ViewName, laneKey)
      Dim lane As Integer = 0
      If laneStacks.ContainsKey(key) Then lane = laneStacks(key) Else laneStacks(key) = 0
      laneStacks(key) = lane + 1

      Dim trial As New SdkDimensionTrialRecord With {.StackLaneIndex = lane, .ProximityCoordMode = "Sheet"}
      SdkDimensionPostPlacementHelper.ApplyPostCreatePipeline(dimObj, view, trial, _logger)

      If Phase1PlacementPreferences.UseExteriorLanePlacement Then
        If isHorizontal Then
          Phase1TotalPlacementHelper.EnsureHorizontalTotalOutsidePiece(dimObj, view, lane, _logger)
        Else
          Phase1TotalPlacementHelper.EnsureVerticalTotalOutsidePiece(dimObj, view, lane, _logger)
        End If
      Else
        Phase1PreferredTrackPlacement.ApplyForRule(dimObj, view, ruleId, lane, Nothing, attempt, _logger, ResolvePlacementRole(view))
      End If
    End Sub

    Private Function FinalizeDimension(dimObj As Dimension,
                                       view As SdkDimensionViewInfo,
                                       attempt As Phase1DimensionAttempt,
                                       protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                       acceptedDimensions As IList(Of Dimension)) As Boolean
      Return Phase1DimensionAcceptanceGate.EvaluateAndFinalize(
          dimObj, view, attempt, protectedZones, _logger, acceptedDimensions, _activeViews, _principalViewName, _viewContexts)
    End Function

    Private Function TryCreateBboxTotalDimension(dims As Dimensions,
                                                 anchors As Phase1ExteriorTotalAnchorHelper.BboxTotalAnchors,
                                                 attempt As Phase1DimensionAttempt,
                                                 label As String) As Dimension
      If dims Is Nothing OrElse anchors Is Nothing OrElse
         anchors.ObjectA Is Nothing OrElse anchors.ObjectB Is Nothing OrElse
         anchors.PointA Is Nothing OrElse anchors.PointB Is Nothing Then
        Return Nothing
      End If

      Dim created As Object = Nothing
      Dim methodUsed As String = Nothing
      If Not DimensionPlacementService.TryAddDistanceBetweenObjectsGeneric(
          dims, anchors.ObjectA, anchors.ObjectB,
          anchors.PointA.SheetX, anchors.PointA.SheetY,
          anchors.PointB.SheetX, anchors.PointB.SheetY,
          _logger, "PHASE1_BBOX_TOTAL_" & label, preferKeyPoints:=False, created, methodUsed) Then
        Return Nothing
      End If

      attempt.MethodName = If(String.IsNullOrWhiteSpace(methodUsed), "AddDistanceBetweenObjects", methodUsed)
      Return TryCast(created, Dimension)
    End Function

    Private Shared Function TryCreateIntersectionDimension(dims As Dimensions,
                                                           rect As SdkRectangleCandidate,
                                                           ptLeft As SdkSheetPointTransformResult,
                                                           ptRight As SdkSheetPointTransformResult) As Dimension
      Return TryCast(InvokeDimensionsMethod(dims, "AddDistanceIntersectionToIntersection",
        ResolveSdkObject(rect.BottomLine), ptLeft.SheetX, ptLeft.SheetY, 0.0R,
        ResolveSdkObject(rect.LeftLine), ptLeft.SheetX, ptLeft.SheetY, 0.0R,
        ResolveSdkObject(rect.BottomLine), ptRight.SheetX, ptRight.SheetY, 0.0R,
        ResolveSdkObject(rect.RightLine), ptRight.SheetX, ptRight.SheetY, 0.0R), Dimension)
    End Function

    Private Shared Function TryCreateHorizontalIntersectionDimension(dims As Dimensions,
                                                                   bottomLine As DrawingViewLineInfo,
                                                                   leftLine As DrawingViewLineInfo,
                                                                   rightLine As DrawingViewLineInfo,
                                                                   ptLeft As SdkSheetPointTransformResult,
                                                                   ptRight As SdkSheetPointTransformResult) As Dimension
      Return TryCast(InvokeDimensionsMethod(dims, "AddDistanceIntersectionToIntersection",
        ResolveSdkObject(bottomLine), ptLeft.SheetX, ptLeft.SheetY, 0.0R,
        ResolveSdkObject(leftLine), ptLeft.SheetX, ptLeft.SheetY, 0.0R,
        ResolveSdkObject(bottomLine), ptRight.SheetX, ptRight.SheetY, 0.0R,
        ResolveSdkObject(rightLine), ptRight.SheetX, ptRight.SheetY, 0.0R), Dimension)
    End Function

    Private Shared Function TryCreateVerticalIntersectionDimension(dims As Dimensions,
                                                                   bottomLine As DrawingViewLineInfo,
                                                                   topLine As DrawingViewLineInfo,
                                                                   leftLine As DrawingViewLineInfo,
                                                                   ptBottom As SdkSheetPointTransformResult,
                                                                   ptTop As SdkSheetPointTransformResult) As Dimension
      Return TryCast(InvokeDimensionsMethod(dims, "AddDistanceIntersectionToIntersection",
        ResolveSdkObject(bottomLine), ptBottom.SheetX, ptBottom.SheetY, 0.0R,
        ResolveSdkObject(leftLine), ptBottom.SheetX, ptBottom.SheetY, 0.0R,
        ResolveSdkObject(topLine), ptTop.SheetX, ptTop.SheetY, 0.0R,
        ResolveSdkObject(leftLine), ptTop.SheetX, ptTop.SheetY, 0.0R), Dimension)
    End Function

    Private Shared Function TryCreateVerticalIntersectionDimension(dims As Dimensions,
                                                                   rect As SdkRectangleCandidate,
                                                                   ptBottom As SdkSheetPointTransformResult,
                                                                   ptTop As SdkSheetPointTransformResult) As Dimension
      Return TryCast(InvokeDimensionsMethod(dims, "AddDistanceIntersectionToIntersection",
        ResolveSdkObject(rect.BottomLine), ptBottom.SheetX, ptBottom.SheetY, 0.0R,
        ResolveSdkObject(rect.LeftLine), ptBottom.SheetX, ptBottom.SheetY, 0.0R,
        ResolveSdkObject(rect.TopLine), ptTop.SheetX, ptTop.SheetY, 0.0R,
        ResolveSdkObject(rect.LeftLine), ptTop.SheetX, ptTop.SheetY, 0.0R), Dimension)
    End Function

    Private Shared Function TryCreateLength(dims As Dimensions, line As DrawingViewLineInfo) As Dimension
      If dims Is Nothing OrElse line Is Nothing Then Return Nothing
      Dim obj = ResolveSdkObject(line)
      Return TryCast(InvokeDimensionsMethod(dims, "AddLength", obj), Dimension)
    End Function

    Private Sub ApplyLanePlacement(dimObj As Object,
                                   view As SdkDimensionViewInfo,
                                   laneStacks As Dictionary(Of String, Integer),
                                   Optional laneKey As String = Nothing,
                                   Optional ruleId As Phase1MatrixRuleId = Phase1MatrixRuleId.LaneSeparation,
                                   Optional segmentLabel As String = Nothing,
                                   Optional attempt As Phase1DimensionAttempt = Nothing)
      If dimObj Is Nothing OrElse view Is Nothing Then Return
      Dim key = If(String.IsNullOrWhiteSpace(laneKey), view.ViewName, laneKey)
      Dim lane As Integer = 0
      If laneStacks.ContainsKey(key) Then lane = laneStacks(key) Else laneStacks(key) = 0
      laneStacks(key) = lane + 1

      Dim trial As New SdkDimensionTrialRecord With {.StackLaneIndex = lane, .ProximityCoordMode = "Sheet"}
      SdkDimensionPostPlacementHelper.ApplyPostCreatePipeline(dimObj, view, trial, _logger)

      If Not Phase1PlacementPreferences.UseExteriorLanePlacement AndAlso attempt IsNot Nothing AndAlso
         (ruleId = Phase1MatrixRuleId.HoleChainHorizontal OrElse
          ruleId = Phase1MatrixRuleId.HoleChainVertical OrElse
          ruleId = Phase1MatrixRuleId.SheetThickness) Then
        Phase1PreferredTrackPlacement.ApplyForRule(dimObj, view, ruleId, lane, segmentLabel, attempt, _logger, ResolvePlacementRole(view))
      End If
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

        If isIsometric AndAlso Phase1DimensionViewPolicy.ShouldTreatAsOrthographicFace(info) Then
          isIsometric = False
          info.ViewType = "Primary"
          _logger.Log("[PHASE1][VIEW_RECLASS] view=" & viewName & " iso->cara agujeros=" & info.Circles.ToString(CultureInfo.InvariantCulture))
        End If

        info.IsIsometric = isIsometric
        info.IsDimensionable = geom IsNot Nothing AndAlso Not isIsometric

        result.Add(info)
      Next
      Return result
    End Function

    Private Shared Function ResolveExpectedModelDiameter(circle As DrawingViewCircleInfo, view As SdkDimensionViewInfo) As Double
      Dim modelDiameter = Phase1DimensionValueHelper.ComputeModelDiameter(circle.Obj)
      If Not Double.IsNaN(modelDiameter) Then Return modelDiameter
      Return Phase1DimensionValueHelper.ComputeExpectedModelFromSheet(circle.Radius * 2.0R, If(view Is Nothing, Double.NaN, view.ScaleFactor))
    End Function

    Private Shared Function ResolveExpectedModelRadius(arc As DrawingViewArcInfo, view As SdkDimensionViewInfo) As Double
      Dim modelRadius = Phase1DimensionValueHelper.TryReadModelRadius(arc.Obj)
      If Not Double.IsNaN(modelRadius) Then Return modelRadius
      Return Phase1DimensionValueHelper.ComputeExpectedModelFromSheet(arc.Radius, If(view Is Nothing, Double.NaN, view.ScaleFactor))
    End Function

    Private Shared Function ComputeHorizontalSpan(view As SdkDimensionViewInfo) As Double
      If view Is Nothing OrElse Double.IsNaN(view.RawBBoxMinX) OrElse Double.IsNaN(view.RawBBoxMaxX) Then Return Double.NaN
      Return Math.Abs(view.RawBBoxMaxX - view.RawBBoxMinX)
    End Function

    Private Shared Function ComputeVerticalSpan(view As SdkDimensionViewInfo) As Double
      If view Is Nothing OrElse Double.IsNaN(view.RawBBoxMinY) OrElse Double.IsNaN(view.RawBBoxMaxY) Then Return Double.NaN
      Return Math.Abs(view.RawBBoxMaxY - view.RawBBoxMinY)
    End Function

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
      info.ConversionStatus = If(Double.IsNaN(scaleFactor) OrElse scaleFactor <= 0R, "ScaleUnavailable", "Ok")
    End Sub

    Private Shared Function ResolveSdkObject(target As Object) As Object
      Dim sdkObj As Object = target
      If TypeOf target Is DrawingViewLineInfo Then sdkObj = DirectCast(target, DrawingViewLineInfo).Obj
      If TypeOf target Is DrawingViewCircleInfo Then sdkObj = DirectCast(target, DrawingViewCircleInfo).Obj
      If TypeOf target Is DrawingViewArcInfo Then sdkObj = DirectCast(target, DrawingViewArcInfo).Obj
      Dim refObj = TryGetReference(sdkObj)
      Return If(refObj, sdkObj)
    End Function

    Private Shared Function TryGetReference(srcObj As Object) As Object
      If srcObj Is Nothing Then Return Nothing
      Try
        Return CallByName(srcObj, "Reference", CallType.Get)
      Catch
        Return Nothing
      End Try
    End Function

    Private Shared Function InvokeDimensionsMethod(dims As Dimensions, methodName As String, ParamArray args As Object()) As Object
      Dim safeArgs = If(args, New Object() {})
      Try
        Return dims.GetType().InvokeMember(methodName, BindingFlags.InvokeMethod, Nothing, dims, safeArgs, CultureInfo.InvariantCulture)
      Catch ex As TargetInvocationException
        If ex.InnerException IsNot Nothing Then Throw ex.InnerException
        Throw
      End Try
    End Function

    Private Shared Function IsTransformUsable(transform As SdkSheetPointTransformResult) As Boolean
      Return transform IsNot Nothing AndAlso String.Equals(transform.TransformStatus, "Ok", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function MapViewType(classified As IntersectionViewType) As String
      Select Case classified
        Case IntersectionViewType.IsometricView : Return "Isometric"
        Case IntersectionViewType.MainView : Return "Primary"
        Case Else : Return "Orthographic"
      End Select
    End Function

    Private Shared Function ViewDimensioningOrder(ctx As Phase1ViewContext) As Integer
      If ctx Is Nothing Then Return 99
      If ctx.IsFlatView Then Return 1
      If ctx.IsPrincipal Then Return 2
      Return 3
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

    Private Shared Function ReadDoubleProperty(instance As Object, propertyName As String) As Double
      Try
        Return Convert.ToDouble(CallByName(instance, propertyName, CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return Double.NaN
      End Try
    End Function

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return "NaN"
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
