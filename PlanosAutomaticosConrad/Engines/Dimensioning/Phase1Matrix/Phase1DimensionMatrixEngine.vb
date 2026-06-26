Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.GeometryStudy
Imports PlanosAutomaticosConrad.SdkMethodTests
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport
Imports Dimension = SolidEdgeFrameworkSupport.Dimension

Namespace Phase1Dimensioning

  Public Class Phase1DimensionMatrixEngine
    Private ReadOnly _logger As AppLogger
    Private _activeViews As IList(Of SdkDimensionViewInfo)
    Private _principalViewName As String

    Public Sub New(logger As AppLogger)
      _logger = If(logger, New AppLogger())
    End Sub

    Public Function Run(draft As DraftDocument, dftPath As String) As Phase1DimensionDocumentResult
      Dim docResult As New Phase1DimensionDocumentResult With {.DftPath = dftPath}
      If draft Is Nothing Then
        docResult.Messages.Add("DraftDocument nulo.")
        Return docResult
      End If

      Try
        _logger.Log("[PHASE1][CHECKPOINT] " & Phase1DevelopmentCheckpoint.Tag & " — " & Phase1DevelopmentCheckpoint.Summary)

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
        Dim principal = viewContexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.IsPrincipal)
        If principal IsNot Nothing AndAlso principal.View IsNot Nothing Then
          docResult.PrincipalViewName = principal.View.ViewName
          _principalViewName = principal.View.ViewName
          _logger.Log("[PHASE1][PRINCIPAL] view=" & principal.View.ViewName)
        End If
        Dim flatCtx = viewContexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.IsFlatView AndAlso Not c.IsPrincipal)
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
            docResult.Attempts.Add(New Phase1DimensionAttempt With {
              .RuleId = Phase1MatrixRuleId.ExcludeIsometric,
              .RuleName = "Excluir isometrica",
              .ViewIndex = view.ViewIndex,
              .ViewName = view.ViewName,
              .Accepted = False,
              .RejectReason = "VIEW_SKIP",
              .Notes = If(view.IsIsometric, "SkippedIsometric", "NotDimensionable")
            })
            Continue For
          End If

          If Phase1DimensionViewPolicy.ShouldSkipEntireView(ctx) Then
            docResult.ViewsExcluded += 1
            docResult.Attempts.Add(New Phase1DimensionAttempt With {
              .RuleId = Phase1MatrixRuleId.ExcludeIsometric,
              .RuleName = "Excluir vista auxiliar",
              .ViewIndex = view.ViewIndex,
              .ViewName = view.ViewName,
              .Accepted = False,
              .RejectReason = "VIEW_SKIP_AUXILIARY",
              .Notes = "inclinedRatio=" & Fmt(ctx.InclinedLineRatio) & " edgeLike=" & ctx.IsEdgeLike.ToString()
            })
            Continue For
          End If

          Dim horizontalSpan = ctx.HorizontalSpan
          Dim verticalSpan = ctx.VerticalSpan
          _logger.Log("[PHASE1][SPAN] view=" & view.ViewName &
                      " principal=" & ctx.IsPrincipal.ToString() &
                      " flat=" & ctx.IsFlatView.ToString() &
                      " horizontalSpan=" & Fmt(horizontalSpan) &
                      " verticalSpan=" & Fmt(verticalSpan))

          If Phase1DimensionViewPolicy.ShouldCreateTotals(ctx) Then
            CreateExteriorTotals(docResult, dims, view, ctx, protectedZones, laneStacks, horizontalSpan, verticalSpan, duplicateRegistry, acceptedDimensions)
          Else
            RegisterSkippedPolicy(docResult, view, Phase1MatrixRuleId.TotalHorizontalSpanX,
                                "Total horizontal span X", "VIEW_SKIP_AUXILIARY_TOTAL",
                                "Totales omitidos en vista auxiliar/no dimensionable")
            RegisterSkippedPolicy(docResult, view, Phase1MatrixRuleId.TotalVerticalSpanY,
                                "Total vertical span Y", "VIEW_SKIP_AUXILIARY_TOTAL",
                                "Totales omitidos en vista auxiliar/no dimensionable")
          End If

          If Phase1DimensionViewPolicy.ShouldCreateHoleChains(ctx) Then
            CreateHoleChains(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          End If

          If Phase1DimensionViewPolicy.ShouldCreateDiameters(ctx) Then
            CreateDiameters(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          Else
            RegisterSkippedPolicy(docResult, view, Phase1MatrixRuleId.CircularDiameter,
                                    "Diametro agujero visible", "VIEW_SKIP_NON_PLATE",
                                    "Diametros solo en vista principal o flat")
          End If

          If Phase1DimensionViewPolicy.ShouldCreatePartials(ctx) Then
            CreatePartialLengths(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          End If

          If Phase1DimensionViewPolicy.ShouldCreateRadii(ctx) Then
            CreateRadii(docResult, dims, view, ctx, protectedZones, laneStacks, duplicateRegistry, acceptedDimensions)
          End If
        Next

        docResult.DimensionsColoredBlue = Phase1DimensionAcceptanceGate.ApplyBlueColorBatch(acceptedDimensions, _logger)
        Phase1ViewCorridorService.AdjustViewsForAcceptedDimensions(_activeViews, acceptedDimensions, _principalViewName, _logger)
        ' Tras acotar: PART LIST + cajetin (L/H/D desde cotas totales, espesor PSM). No alterar flujo de cotas anterior.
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
      Catch ex As Exception
        docResult.ComErrors += 1
        docResult.Messages.Add(ex.Message)
        _logger.Error("[PHASE1][FAIL] " & ex.Message)
      End Try

      Return docResult
    End Function

    Private Sub RegisterSkippedPolicy(docResult As Phase1DimensionDocumentResult,
                                      view As SdkDimensionViewInfo,
                                      ruleId As Phase1MatrixRuleId,
                                      ruleName As String,
                                      rejectReason As String,
                                      notes As String)
      docResult.Attempts.Add(New Phase1DimensionAttempt With {
        .RuleId = ruleId,
        .RuleName = ruleName,
        .ViewIndex = view.ViewIndex,
        .ViewName = view.ViewName,
        .Accepted = False,
        .RejectReason = rejectReason,
        .Notes = notes
      })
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
          docResult.Attempts.Add(attempt)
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
            docResult.Attempts.Add(attempt)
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
          docResult.Attempts.Add(attempt)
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
        If Double.IsNaN(expectedModel) OrElse expectedModel > 0.02R Then Continue For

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
          docResult.Attempts.Add(attempt)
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
            docResult.Attempts.Add(attempt)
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
          docResult.Attempts.Add(attempt)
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
        Dim horizontalBottom = Phase1HolePatternService.BuildHorizontalChain(view, preferTop:=False)
        Dim verticalRight = Phase1HolePatternService.BuildVerticalChain(view, preferRightColumn:=True)
        CreateChainSegments(docResult, dims, view, horizontalBottom, Phase1MatrixRuleId.HoleChainHorizontal, "Cadena reparato horizontal inferior", protectedZones, laneStacks, duplicateRegistry, acceptedDimensions, ctx)
        CreateChainSegments(docResult, dims, view, verticalRight, Phase1MatrixRuleId.HoleChainVertical, "Cadena reparato vertical derecha", protectedZones, laneStacks, duplicateRegistry, acceptedDimensions, ctx)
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
          docResult.Attempts.Add(attempt)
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
            docResult.Attempts.Add(attempt)
            Continue For
          End If

          ApplyLanePlacement(created, view, laneStacks, view.ViewName & "_" & segment.Axis & "_CHAIN")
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
          docResult.Attempts.Add(attempt)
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
          docResult.Attempts.Add(attempt)
          Continue For
        End If

        Try
          Dim dimObj = TryCreateLength(dims, line)
          If dimObj Is Nothing Then
            attempt.RejectReason = "CREATE_FAIL"
            docResult.Attempts.Add(attempt)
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
          docResult.Attempts.Add(attempt)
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
      Dim rectangles = SdkIntersectionTestPlanner.BuildRectangles(view.Geometry, _logger)
      If rectangles Is Nothing OrElse rectangles.Count = 0 Then
        docResult.Attempts.Add(New Phase1DimensionAttempt With {
          .RuleId = Phase1MatrixRuleId.SafeIntersections,
          .RuleName = "Intersecciones seguras",
          .ViewIndex = view.ViewIndex,
          .ViewName = view.ViewName,
          .RejectReason = "NO_RECTANGLE",
          .Notes = "Sin rectangulo exterior detectado"
        })
        Return
      End If

      Dim rect = rectangles.OrderByDescending(Function(r) If(r.IsExteriorLike, 1, 0)).ThenByDescending(Function(r) r.Area).First()
      CreateHorizontalTotal(docResult, dims, view, rect, protectedZones, laneStacks, horizontalSpan, duplicateRegistry, acceptedDimensions)
      CreateVerticalTotal(docResult, dims, view, rect, protectedZones, laneStacks, horizontalSpan, verticalSpan, duplicateRegistry, acceptedDimensions)
    End Sub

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

      Dim ptLeft = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomLeft, view)
      Dim ptRight = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomRight, view)
      If Not IsTransformUsable(ptLeft) OrElse Not IsTransformUsable(ptRight) Then
        attempt.RejectReason = "TRANSFORM_FAIL"
        docResult.Attempts.Add(attempt)
        Return
      End If

      Dim anchorSpan = Phase1DimensionValueHelper.ComputeModelAnchorDistance(ptLeft, ptRight)
      attempt.ExpectedModelValue = If(Double.IsNaN(anchorSpan), horizontalSpan, anchorSpan)

      If duplicateRegistry.ShouldSkipViewDuplicate(Phase1MatrixRuleId.TotalHorizontalSpanX, view.ViewName, attempt.ExpectedModelValue) OrElse
         duplicateRegistry.ShouldSkipDocumentDuplicate(Phase1MatrixRuleId.TotalHorizontalSpanX, attempt.ExpectedModelValue) Then
        attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
        attempt.RuleName = "No repetir dimension funcional"
        attempt.RejectReason = "SKIP_DUPLICATE"
        attempt.Notes = "Total horizontal equivalente ya aceptado"
        docResult.Attempts.Add(attempt)
        Return
      End If

      If Math.Abs(ptLeft.RawY - ptRight.RawY) > Math.Max(Math.Abs(horizontalSpan) * 0.05R, 0.002R) Then
        attempt.RejectReason = "AXIS_ANCHOR_INVALID_H"
        attempt.Notes = "Anclajes H sin misma Y"
        docResult.Attempts.Add(attempt)
        Return
      End If

      Try
        Dim dimObj = TryCreateIntersectionDimension(dims, rect, ptLeft, ptRight)
        If dimObj Is Nothing Then
          attempt.RejectReason = "CREATE_FAIL"
          docResult.Attempts.Add(attempt)
          Return
        End If
        ApplyTotalLanePlacement(dimObj, view, laneStacks, view.ViewName & "_H_TOTAL", isHorizontal:=True)
        If FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
          duplicateRegistry.RegisterAccepted(Phase1MatrixRuleId.TotalHorizontalSpanX, view.ViewName, attempt.CreatedValue)
        End If
        docResult.Attempts.Add(attempt)
      Catch ex As Exception
        attempt.RejectReason = "COM_ERROR"
        attempt.Notes = ex.Message
        docResult.ComErrors += 1
        docResult.Attempts.Add(attempt)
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

      Dim ptBottom = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.BottomLeft, view)
      Dim ptTop = SdkDrawingViewCoordinateTransform.TryBuildCornerPoint(view.ViewObject, rect.TopLeft, view)
      If Not IsTransformUsable(ptBottom) OrElse Not IsTransformUsable(ptTop) Then
        attempt.RejectReason = "TRANSFORM_FAIL"
        docResult.Attempts.Add(attempt)
        Return
      End If

      Dim anchorSpan = Phase1DimensionValueHelper.ComputeModelAnchorDistance(ptBottom, ptTop)
      attempt.ExpectedModelValue = If(Double.IsNaN(anchorSpan), verticalSpan, anchorSpan)

      If duplicateRegistry.ShouldSkipViewDuplicate(Phase1MatrixRuleId.TotalVerticalSpanY, view.ViewName, attempt.ExpectedModelValue) OrElse
         duplicateRegistry.ShouldSkipDocumentDuplicate(Phase1MatrixRuleId.TotalVerticalSpanY, attempt.ExpectedModelValue) Then
        attempt.RuleId = Phase1MatrixRuleId.NoDuplicate
        attempt.RuleName = "No repetir dimension funcional"
        attempt.RejectReason = "SKIP_DUPLICATE"
        attempt.Notes = "Total vertical equivalente ya aceptado"
        docResult.Attempts.Add(attempt)
        Return
      End If

      If Math.Abs(ptBottom.RawX - ptTop.RawX) > Math.Max(Math.Abs(verticalSpan) * 0.05R, 0.002R) Then
        attempt.RejectReason = "AXIS_ANCHOR_INVALID_V"
        attempt.Notes = "Anclajes V sin misma X"
        docResult.Attempts.Add(attempt)
        Return
      End If

      Try
        Dim dimObj = TryCreateVerticalIntersectionDimension(dims, rect, ptBottom, ptTop)
        If dimObj Is Nothing Then
          attempt.RejectReason = "CREATE_FAIL"
          docResult.Attempts.Add(attempt)
          Return
        End If
        ApplyTotalLanePlacement(dimObj, view, laneStacks, view.ViewName & "_V_TOTAL", isHorizontal:=False)
        If FinalizeDimension(dimObj, view, attempt, protectedZones, acceptedDimensions) Then
          duplicateRegistry.RegisterAccepted(Phase1MatrixRuleId.TotalVerticalSpanY, view.ViewName, attempt.CreatedValue)
        End If
        docResult.Attempts.Add(attempt)
      Catch ex As Exception
        attempt.RejectReason = "COM_ERROR"
        attempt.Notes = ex.Message
        docResult.ComErrors += 1
        docResult.Attempts.Add(attempt)
      End Try
    End Sub

    Private Sub ApplyTotalLanePlacement(dimObj As Object,
                                        view As SdkDimensionViewInfo,
                                        laneStacks As Dictionary(Of String, Integer),
                                        laneKey As String,
                                        isHorizontal As Boolean)
      If dimObj Is Nothing OrElse view Is Nothing Then Return
      Dim key = If(String.IsNullOrWhiteSpace(laneKey), view.ViewName, laneKey)
      Dim lane As Integer = 0
      If laneStacks.ContainsKey(key) Then lane = laneStacks(key) Else laneStacks(key) = 0
      laneStacks(key) = lane + 1

      Dim trial As New SdkDimensionTrialRecord With {.StackLaneIndex = lane, .ProximityCoordMode = "Sheet"}
      SdkDimensionPostPlacementHelper.ApplyPostCreatePipeline(dimObj, view, trial, _logger)
      If isHorizontal Then
        Phase1TotalPlacementHelper.EnsureHorizontalTotalOutsidePiece(dimObj, view, lane, _logger)
      Else
        Phase1TotalPlacementHelper.EnsureVerticalTotalOutsidePiece(dimObj, view, lane, _logger)
      End If
    End Sub

    Private Function FinalizeDimension(dimObj As Dimension,
                                       view As SdkDimensionViewInfo,
                                       attempt As Phase1DimensionAttempt,
                                       protectedZones As IList(Of DimensionPlacementService.RectangleZoneInfo),
                                       acceptedDimensions As IList(Of Dimension)) As Boolean
      Return Phase1DimensionAcceptanceGate.EvaluateAndFinalize(
          dimObj, view, attempt, protectedZones, _logger, acceptedDimensions, _activeViews, _principalViewName)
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

    Private Sub ApplyLanePlacement(dimObj As Object, view As SdkDimensionViewInfo, laneStacks As Dictionary(Of String, Integer))
      ApplyLanePlacement(dimObj, view, laneStacks, view.ViewName)
    End Sub

    Private Sub ApplyLanePlacement(dimObj As Object, view As SdkDimensionViewInfo, laneStacks As Dictionary(Of String, Integer), laneKey As String)
      If dimObj Is Nothing OrElse view Is Nothing Then Return
      Dim key = If(String.IsNullOrWhiteSpace(laneKey), view.ViewName, laneKey)
      Dim lane As Integer = 0
      If laneStacks.ContainsKey(key) Then lane = laneStacks(key) Else laneStacks(key) = 0
      laneStacks(key) = lane + 1

      Dim trial As New SdkDimensionTrialRecord With {.StackLaneIndex = lane, .ProximityCoordMode = "Sheet"}
      SdkDimensionPostPlacementHelper.ApplyPostCreatePipeline(dimObj, view, trial, _logger)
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
      If ctx.IsPrincipal Then Return 2
      If ctx.IsFlatView Then Return 3
      Return 1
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
