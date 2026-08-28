Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.GeometryStudy
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  Public Class Phase1ViewContext
    Public Property View As SdkDimensionViewInfo
    Public Property ClassifiedType As IntersectionViewType = IntersectionViewType.UnknownView
    Public Property HorizontalSpan As Double = Double.NaN
    Public Property VerticalSpan As Double = Double.NaN
    Public Property RawArea As Double = Double.NaN
    Public Property InclinedLineRatio As Double = 0.0R
    Public Property IsEdgeLike As Boolean
    Public Property IsFlatView As Boolean
    Public Property IsAuxiliary As Boolean
    Public Property IsPrincipal As Boolean
  End Class

  ''' <summary>
  ''' Seleccion de vista principal, exclusion de auxiliares/cantos y politica de cotas por vista.
  ''' </summary>
  Public NotInheritable Class Phase1DimensionViewPolicy
    Public Const InclinedAuxiliaryRatio As Double = 0.18R
    Public Const EdgeLikeSpanRatio As Double = 0.06R
    ''' <summary>Espesor maximo (m) para considerar vista canto/edge frente a cara principal.</summary>
    Public Const CantoMaxMinSpanMeters As Double = 0.10R
    Public Const CantoMaxAreaFraction As Double = 0.25R
    ''' <summary>Minimo span (m) en ambos ejes para considerar vista cara (no canto).</summary>
    Public Const MinFaceSpanMeters As Double = 0.015R
    Public Const MinFaceAspectRatio As Double = 0.12R
    ''' <summary>Espesor maximo (m) del lado fino en vista canto chapa.</summary>
    Public Const MaxSheetEdgeMinSpanMeters As Double = 0.015R

    Private Sub New()
    End Sub

    Public Shared Function BuildContexts(views As IList(Of SdkDimensionViewInfo)) As List(Of Phase1ViewContext)
      Dim contexts As New List(Of Phase1ViewContext)()
      If views Is Nothing Then Return contexts

      For Each view In views
        If view Is Nothing Then Continue For
        Dim h = ComputeHorizontalSpan(view)
        Dim v = ComputeVerticalSpan(view)
        Dim classified = ClassifyViewType(view)
        contexts.Add(New Phase1ViewContext With {
          .View = view,
          .ClassifiedType = classified,
          .HorizontalSpan = h,
          .VerticalSpan = v,
          .RawArea = ComputeRawArea(h, v),
          .InclinedLineRatio = ComputeInclinedLineRatio(view)
        })
      Next

      For Each ctx In contexts
        ctx.IsFlatView = IsFlatView(ctx)
      Next

      ApplyDesignatedFlatViews(contexts)

      Dim principal = SelectPrincipalView(contexts)
      If principal IsNot Nothing Then
        principal.IsPrincipal = True
        principal.View.PrincipalSelectionNote = DescribePrincipalSelection(principal, contexts)
      End If

      If Not contexts.Any(Function(c) c IsNot Nothing AndAlso c.IsFlatView) Then
        MarkFlatPatternViews(contexts, principal)
      End If

      For Each ctx In contexts
        ctx.IsEdgeLike = IsEdgeLikeSpan(ctx.HorizontalSpan, ctx.VerticalSpan)
        If ctx.IsFlatView OrElse IsDesignatedFlatView(ctx) Then
          ctx.IsFlatView = True
          ctx.IsAuxiliary = False
        ElseIf ctx.IsPrincipal Then
          ctx.IsAuxiliary = False
        Else
          ctx.IsAuxiliary = IsAuxiliaryCandidate(ctx, contexts)
        End If
      Next

      If principal IsNot Nothing AndAlso principal.IsFlatView Then
        principal.IsPrincipal = False
        principal = SelectPrincipalView(contexts)
        If principal IsNot Nothing Then principal.IsPrincipal = True
        MarkFlatPatternViews(contexts, principal)
        For Each ctx In contexts
          If ctx.IsFlatView Then ctx.IsAuxiliary = False
        Next
      End If

      Return contexts
    End Function

    Public Shared Function BuildViewAuditLines(contexts As IList(Of Phase1ViewContext)) As List(Of String)
      Dim lines As New List(Of String)()
      If contexts Is Nothing Then Return lines
      For Each ctx In contexts
        If ctx Is Nothing OrElse ctx.View Is Nothing Then Continue For
        Dim face = IsFaceLikeSpan(ctx.HorizontalSpan, ctx.VerticalSpan)
        Dim edge = IsSheetMetalEdgeSpan(ctx.HorizontalSpan, ctx.VerticalSpan)
        lines.Add("[PHASE1][VIEW] name=" & ctx.View.ViewName &
                  " iso=" & ctx.View.IsIsometric.ToString() &
                  " principal=" & ctx.IsPrincipal.ToString() &
                  " flat=" & ctx.IsFlatView.ToString() &
                  " face=" & face.ToString() &
                  " edge=" & edge.ToString() &
                  " h=" & FmtSpan(ctx.HorizontalSpan) &
                  " v=" & FmtSpan(ctx.VerticalSpan) &
                  " circles=" & ctx.View.Circles.ToString(CultureInfo.InvariantCulture))
      Next
      Return lines
    End Function

    Public Shared Function TryGetContext(contexts As IList(Of Phase1ViewContext), view As SdkDimensionViewInfo) As Phase1ViewContext
      If contexts Is Nothing OrElse view Is Nothing Then Return Nothing
      Return contexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.View Is view)
    End Function

    Public Shared Function ShouldSkipEntireView(ctx As Phase1ViewContext) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return True
      If ctx.IsFlatView OrElse IsDesignatedFlatView(ctx) Then Return False
      If ctx.IsPrincipal Then Return False
      If ctx.View.IsIsometric OrElse Not ctx.View.IsDimensionable Then Return True
      Return ctx.IsAuxiliary
    End Function

    ''' <summary>Vista principal o flat: reciben cadenas, diametros y cotas parciales completas.</summary>
    Public Shared Function ShouldDimensionLikePrincipal(ctx As Phase1ViewContext) As Boolean
      Return ctx IsNot Nothing AndAlso (ctx.IsPrincipal OrElse ctx.IsFlatView)
    End Function

    Public Shared Function ShouldCreateTotals(ctx As Phase1ViewContext,
                                              Optional allContexts As IList(Of Phase1ViewContext) = Nothing) As Boolean
      Return ShouldCreateExteriorDimensions(ctx, allContexts)
    End Function

    ''' <summary>Toda vista ortografica util recibe totales H/V exteriores si la geometria lo permite.</summary>
    Public Shared Function ShouldCreateExteriorDimensions(ctx As Phase1ViewContext,
                                                          Optional allContexts As IList(Of Phase1ViewContext) = Nothing) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return False
      If ctx.View.IsIsometric OrElse Not ctx.View.IsDimensionable Then Return False
      If ctx.IsAuxiliary Then Return False
      If Phase1PlacementPreferences.SkipEdgeViewsWhenFlatPresent AndAlso
         allContexts IsNot Nothing AndAlso IsEdgeProjectionOfFlat(ctx, allContexts) Then Return False
      Return True
    End Function

    Private Shared Function HasFlatView(allContexts As IList(Of Phase1ViewContext)) As Boolean
      Return allContexts IsNot Nothing AndAlso allContexts.Any(Function(c) c IsNot Nothing AndAlso c.IsFlatView)
    End Function

    Private Shared Function ShouldRestrictDetailToFlatView(ctx As Phase1ViewContext,
                                                           allContexts As IList(Of Phase1ViewContext)) As Boolean
      Return Phase1PlacementPreferences.RestrictChainsAndDiametersToFlatView AndAlso
             allContexts IsNot Nothing AndAlso HasFlatView(allContexts) AndAlso
             Not ctx.IsFlatView AndAlso Not ctx.IsPrincipal AndAlso
             IsEdgeProjectionOfFlat(ctx, allContexts)
    End Function

    Public Shared Function ShouldCreateDiameters(ctx As Phase1ViewContext,
                                                 Optional allContexts As IList(Of Phase1ViewContext) = Nothing) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return False
      If ctx.View.IsIsometric OrElse Not ctx.View.IsDimensionable Then Return False
      If ctx.IsAuxiliary Then Return False
      If ShouldRestrictDetailToFlatView(ctx, allContexts) Then Return False
      If Phase1PlacementPreferences.SkipEdgeViewsWhenFlatPresent AndAlso
         allContexts IsNot Nothing AndAlso IsEdgeProjectionOfFlat(ctx, allContexts) Then Return False
      If ShouldDimensionLikePrincipal(ctx) Then Return True
      Return ctx.View.Circles > 0
    End Function

    Public Shared Function ShouldCreateRadii(ctx As Phase1ViewContext,
                                             Optional allContexts As IList(Of Phase1ViewContext) = Nothing) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return False
      If ctx.View.IsIsometric OrElse Not ctx.View.IsDimensionable Then Return False
      If ctx.IsAuxiliary Then Return False
      If Phase1PlacementPreferences.SkipEdgeViewsWhenFlatPresent AndAlso
         allContexts IsNot Nothing AndAlso IsEdgeProjectionOfFlat(ctx, allContexts) Then Return False
      If ShouldDimensionLikePrincipal(ctx) Then Return True
      Return Not ctx.IsEdgeLike
    End Function

    Public Shared Function ShouldCreateHoleChains(ctx As Phase1ViewContext,
                                                  Optional allContexts As IList(Of Phase1ViewContext) = Nothing) As Boolean
      If Not ShouldCreateExteriorDimensions(ctx, allContexts) Then Return False
      If ShouldRestrictDetailToFlatView(ctx, allContexts) Then Return False
      Return True
    End Function

    Public Shared Function ShouldCreatePartials(ctx As Phase1ViewContext,
                                                Optional allContexts As IList(Of Phase1ViewContext) = Nothing) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return False
      If ctx.View.IsIsometric OrElse Not ctx.View.IsDimensionable Then Return False
      If ctx.IsAuxiliary Then Return False
      If Phase1PlacementPreferences.SkipEdgeViewsWhenFlatPresent AndAlso
         allContexts IsNot Nothing AndAlso IsEdgeProjectionOfFlat(ctx, allContexts) Then Return False
      Return True
    End Function

    Public Shared Function ShouldSkipAsEdgeProjection(ctx As Phase1ViewContext,
                                                      allContexts As IList(Of Phase1ViewContext)) As Boolean
      Return Phase1PlacementPreferences.SkipEdgeViewsWhenFlatPresent AndAlso
             allContexts IsNot Nothing AndAlso
             IsEdgeProjectionOfFlat(ctx, allContexts)
    End Function

    Private Shared Sub ApplyDesignatedFlatViews(contexts As IList(Of Phase1ViewContext))
      If contexts Is Nothing Then Return
      For Each ctx In contexts
        If ctx Is Nothing Then Continue For
        If IsDesignatedFlatView(ctx) Then
          ctx.IsFlatView = True
          ctx.IsAuxiliary = False
        End If
      Next
    End Sub

    Public Shared Function IsDesignatedFlatView(ctx As Phase1ViewContext) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return False
      If ctx.ClassifiedType = IntersectionViewType.FlatView Then Return True
      Dim name = If(ctx.View.ViewName, "")
      Return name.IndexOf("4516", StringComparison.Ordinal) >= 0
    End Function

    Public Shared Function IsThinEdgeProjection(h As Double,
                                              v As Double,
                                              flatH As Double,
                                              flatV As Double) As Boolean
      Const thinRatio As Double = 0.18R
      If Not Double.IsNaN(h) AndAlso Not Double.IsNaN(flatH) AndAlso
         Phase1DimensionValueHelper.ValuesCloseModel(h, flatH) AndAlso
         Not Double.IsNaN(v) AndAlso Not Double.IsNaN(flatV) AndAlso v < flatV * thinRatio Then Return True
      If Not Double.IsNaN(v) AndAlso Not Double.IsNaN(flatV) AndAlso
         Phase1DimensionValueHelper.ValuesCloseModel(v, flatV) AndAlso
         Not Double.IsNaN(h) AndAlso Not Double.IsNaN(flatH) AndAlso h < flatH * thinRatio Then Return True
      If Not Double.IsNaN(h) AndAlso Not Double.IsNaN(flatH) AndAlso
         h < flatH * thinRatio AndAlso
         Not Double.IsNaN(v) AndAlso v > h * 2.5R Then Return True
      Return False
    End Function

    Public Shared Function IsPlateLikeSpan(h As Double, v As Double) As Boolean
      Return IsPlateLike(h, v)
    End Function

    Private Shared Function IsEdgeProjectionOfFlat(ctx As Phase1ViewContext,
                                                   allContexts As IList(Of Phase1ViewContext)) As Boolean
      If ctx Is Nothing OrElse allContexts Is Nothing Then Return False
      Dim flat = allContexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.IsFlatView)
      If flat Is Nothing OrElse ctx Is flat Then Return False
      Return IsThinEdgeProjection(ctx.HorizontalSpan, ctx.VerticalSpan, flat.HorizontalSpan, flat.VerticalSpan)
    End Function

    Private Shared Function SelectPrincipalView(contexts As IList(Of Phase1ViewContext)) As Phase1ViewContext
      Dim candidates = contexts.Where(Function(c) c IsNot Nothing AndAlso
                                                  c.View IsNot Nothing AndAlso
                                                  c.View.IsDimensionable AndAlso
                                                  Not c.View.IsIsometric AndAlso
                                                  Not c.IsFlatView).ToList()
      If candidates.Count = 0 Then Return Nothing

      Dim maxArea = candidates.Where(Function(c) Not Double.IsNaN(c.RawArea)).
        Select(Function(c) c.RawArea).DefaultIfEmpty(0.0R).Max()

      Dim faceCandidates = candidates.Where(
          Function(c) IsFaceLikeSpan(c.HorizontalSpan, c.VerticalSpan)).ToList()
      If faceCandidates.Count > 0 Then
        Return faceCandidates.OrderByDescending(Function(c) PrincipalScore(c, maxArea)).
          ThenBy(Function(c) c.View.ViewIndex).First()
      End If

      Dim nonEdgeCandidates = candidates.Where(
          Function(c) Not IsSheetMetalEdgeSpan(c.HorizontalSpan, c.VerticalSpan)).ToList()
      If nonEdgeCandidates.Count > 0 Then
        Return nonEdgeCandidates.OrderByDescending(Function(c) PrincipalScore(c, maxArea)).
          ThenBy(Function(c) c.View.ViewIndex).First()
      End If

      Dim withHoles = candidates.Where(Function(c) c.View.Circles >= 2).ToList()
      If withHoles.Count > 0 Then
        Return withHoles.OrderByDescending(Function(c) c.View.Circles).
          ThenByDescending(Function(c) Math.Max(c.HorizontalSpan, c.VerticalSpan)).
          ThenBy(Function(c) c.View.ViewIndex).First()
      End If

      Return candidates.OrderByDescending(Function(c) Math.Max(c.HorizontalSpan, c.VerticalSpan)).
        ThenByDescending(Function(c) c.RawArea).
        ThenBy(Function(c) c.View.ViewIndex).First()
    End Function

    Public Shared Function DescribePrincipalSelection(principal As Phase1ViewContext,
                                                      contexts As IList(Of Phase1ViewContext)) As String
      If principal Is Nothing OrElse principal.View Is Nothing Then Return ""
      Dim role = If(IsFaceLikeSpan(principal.HorizontalSpan, principal.VerticalSpan), "cara",
                If(IsSheetMetalEdgeSpan(principal.HorizontalSpan, principal.VerticalSpan), "canto", "ortografica"))
      Return role & " h=" & FmtSpan(principal.HorizontalSpan) &
             " v=" & FmtSpan(principal.VerticalSpan) &
             " circles=" & principal.View.Circles.ToString(CultureInfo.InvariantCulture) &
             " iso=" & principal.View.IsIsometric.ToString()
    End Function

    Public Shared Function ShouldTreatAsOrthographicFace(view As SdkDimensionViewInfo) As Boolean
      If view Is Nothing Then Return False
      Dim h = ComputeHorizontalSpan(view)
      Dim v = ComputeVerticalSpan(view)
      If view.Circles >= 2 AndAlso IsFaceLikeSpan(h, v) Then Return True
      If view.Circles >= 4 AndAlso Not IsSheetMetalEdgeSpan(h, v) AndAlso
         Not Double.IsNaN(h) AndAlso Not Double.IsNaN(v) AndAlso Math.Abs(h * v) > 0.01R Then Return True
      Return False
    End Function

    Public Shared Function IsFaceLikeSpan(h As Double, v As Double) As Boolean
      If Double.IsNaN(h) OrElse Double.IsNaN(v) Then Return False
      Dim minSpan = Math.Min(Math.Abs(h), Math.Abs(v))
      Dim maxSpan = Math.Max(Math.Abs(h), Math.Abs(v))
      If minSpan < MinFaceSpanMeters OrElse maxSpan <= 0.000001R Then Return False
      Return minSpan / maxSpan >= MinFaceAspectRatio
    End Function

    Public Shared Function IsSheetMetalEdgeSpan(h As Double, v As Double) As Boolean
      If Double.IsNaN(h) OrElse Double.IsNaN(v) Then Return False
      Dim minSpan = Math.Min(Math.Abs(h), Math.Abs(v))
      Dim maxSpan = Math.Max(Math.Abs(h), Math.Abs(v))
      If maxSpan <= 0.000001R Then Return False
      Return minSpan <= MaxSheetEdgeMinSpanMeters AndAlso maxSpan / minSpan >= 2.5R
    End Function

    Private Shared Function FmtSpan(value As Double) As String
      If Double.IsNaN(value) Then Return "NaN"
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function

    Private Shared Function PrincipalScore(ctx As Phase1ViewContext, maxArea As Double) As Double
      If ctx Is Nothing OrElse ctx.IsFlatView Then Return Double.NegativeInfinity
      Dim score = 0.0R
      If ctx.View.Circles > 0 Then score += ctx.View.Circles * 10000.0R
      If ctx.View.Circles >= 2 Then score += 5000.0R
      If String.Equals(ctx.View.ViewType, "Primary", StringComparison.OrdinalIgnoreCase) Then
        If ctx.View.Circles >= 2 Then score += 500.0R
      End If
      If ctx.ClassifiedType = IntersectionViewType.MainView Then score += 300.0R
      If ctx.ClassifiedType = IntersectionViewType.OrthographicView Then score += 150.0R
      If IsFaceLikeSpan(ctx.HorizontalSpan, ctx.VerticalSpan) Then score += 500.0R
      If IsSheetMetalEdgeSpan(ctx.HorizontalSpan, ctx.VerticalSpan) Then score -= 500000.0R
      If Not Double.IsNaN(ctx.RawArea) AndAlso maxArea > 0.0R Then
        score += (ctx.RawArea / maxArea) * 800.0R
      End If
      If ctx.View.GeometryElementCount > 0 Then score += ctx.View.GeometryElementCount * 2.0R
      If IsCantoLike(ctx, maxArea) Then score -= 100000.0R
      If ctx.IsEdgeLike AndAlso ctx.View.Circles <= 0 Then score -= 25000.0R
      score -= ctx.InclinedLineRatio * 100.0R
      Return score
    End Function

    Private Shared Function IsCantoLike(ctx As Phase1ViewContext, maxArea As Double) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return False
      If ctx.View.Circles >= 2 Then Return False

      Dim h = ctx.HorizontalSpan
      Dim v = ctx.VerticalSpan
      If Double.IsNaN(h) OrElse Double.IsNaN(v) Then Return False
      Dim minSpan = Math.Min(Math.Abs(h), Math.Abs(v))
      Dim maxSpan = Math.Max(Math.Abs(h), Math.Abs(v))
      If minSpan <= 0.000001R OrElse maxSpan <= 0.000001R Then Return False
      If minSpan > CantoMaxMinSpanMeters Then Return False
      If maxSpan / minSpan < 2.0R Then Return False

      If Not Double.IsNaN(ctx.RawArea) AndAlso maxArea > 0.0R AndAlso ctx.RawArea < maxArea * CantoMaxAreaFraction Then
        Return True
      End If

      If minSpan < 0.08R AndAlso ctx.View.Circles < 2 Then Return True
      Return False
    End Function

    Private Shared Function IsAuxiliaryCandidate(ctx As Phase1ViewContext, all As IList(Of Phase1ViewContext)) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return True
      If ctx.IsFlatView OrElse IsDesignatedFlatView(ctx) Then Return False
      If ctx.IsPrincipal Then Return False
      If ctx.View.IsIsometric Then Return True
      If ctx.ClassifiedType = IntersectionViewType.DetailView Then Return True
      If ctx.InclinedLineRatio >= InclinedAuxiliaryRatio Then Return True

      Dim name = If(ctx.View.ViewName, "").ToLowerInvariant()
      If name.Contains("aux") OrElse name.Contains("section") OrElse name.Contains("corte") OrElse name.Contains("project") Then
        Return True
      End If

      For Each other In all
        If other Is Nothing OrElse other.View Is Nothing OrElse other.View Is ctx.View Then Continue For
        If Not Phase1DimensionValueHelper.ValuesCloseModel(ctx.HorizontalSpan, other.HorizontalSpan) Then Continue For
        If Phase1DimensionValueHelper.ValuesCloseModel(ctx.VerticalSpan, other.VerticalSpan) Then Continue For
        If ctx.InclinedLineRatio > other.InclinedLineRatio + 0.02R Then Return True
        If Math.Abs(ctx.InclinedLineRatio - other.InclinedLineRatio) <= 0.02R AndAlso
           ctx.View.Circles > 0 AndAlso ctx.View.Circles = other.View.Circles Then
          ' Misma anchura y mismos agujeros: la vista con mayor V suele ser proyeccion auxiliar (p.ej. 43°).
          If ctx.VerticalSpan > other.VerticalSpan + 0.01R Then Return True
        End If
      Next

      Return False
    End Function

    ''' <summary>Vista flat/desarrollo: nunca principal; heuristica geometrica si el nombre no lo indica.</summary>
    Private Shared Function IsFlatView(ctx As Phase1ViewContext) As Boolean
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return False
      If ctx.ClassifiedType = IntersectionViewType.FlatView Then Return True
      Dim name = If(ctx.View.ViewName, "").ToLowerInvariant()
      Return name.Contains("flat") OrElse name.Contains("desarrollo") OrElse name.Contains("despleg") OrElse name.Contains("pattern")
    End Function

    Private Shared Sub MarkFlatPatternViews(contexts As IList(Of Phase1ViewContext), principal As Phase1ViewContext)
      If contexts Is Nothing OrElse principal Is Nothing OrElse principal.View Is Nothing Then Return
      If contexts.Any(Function(c) c IsNot Nothing AndAlso c.IsFlatView AndAlso Not c.IsPrincipal) Then Return

      Dim flatCandidates = contexts.Where(Function(c) c IsNot Nothing AndAlso
                                                    c.View IsNot Nothing AndAlso
                                                    Not c.IsPrincipal AndAlso
                                                    Not c.View.IsIsometric AndAlso
                                                    c.View.IsDimensionable AndAlso
                                                    c.View.Circles >= 2).ToList()
      If flatCandidates.Count = 0 Then Return

      Dim flat = flatCandidates.Where(Function(c) c.View.Circles = principal.View.Circles AndAlso
                                                  Phase1DimensionValueHelper.ValuesCloseModel(c.HorizontalSpan, principal.HorizontalSpan) AndAlso
                                                  Phase1DimensionValueHelper.ValuesCloseModel(c.VerticalSpan, principal.VerticalSpan)).
        OrderByDescending(Function(c) c.RawArea).FirstOrDefault()

      If flat Is Nothing Then
        flat = flatCandidates.Where(Function(c) c.View.Circles = principal.View.Circles AndAlso
                                                Phase1DimensionValueHelper.ValuesCloseModel(c.HorizontalSpan, principal.HorizontalSpan) AndAlso
                                                (IsPlateLike(c.HorizontalSpan, c.VerticalSpan) OrElse
                                                 (Not Double.IsNaN(c.RawArea) AndAlso Not Double.IsNaN(principal.RawArea) AndAlso c.RawArea >= principal.RawArea * 0.25R))).
          OrderByDescending(Function(c) c.RawArea).ThenByDescending(Function(c) c.View.Circles).FirstOrDefault()
      End If

      If flat Is Nothing Then
        flat = flatCandidates.Where(Function(c) IsPlateLike(c.HorizontalSpan, c.VerticalSpan) AndAlso
                                                Phase1DimensionValueHelper.ValuesCloseModel(c.HorizontalSpan, principal.HorizontalSpan)).
          OrderByDescending(Function(c) c.View.Circles).ThenByDescending(Function(c) c.RawArea).FirstOrDefault()
      End If

      If flat Is Nothing Then
        flat = flatCandidates.Where(Function(c) Phase1DimensionValueHelper.ValuesCloseModel(c.HorizontalSpan, principal.HorizontalSpan) AndAlso
                                                Not Double.IsNaN(c.RawArea) AndAlso Not Double.IsNaN(principal.RawArea) AndAlso
                                                c.RawArea >= principal.RawArea * 0.15R).
          OrderByDescending(Function(c) c.View.Circles).ThenByDescending(Function(c) c.RawArea).FirstOrDefault()
      End If

      If flat IsNot Nothing Then
        flat.IsFlatView = True
        flat.IsAuxiliary = False
      End If
    End Sub

    Private Shared Function ClassifyViewType(view As SdkDimensionViewInfo) As IntersectionViewType
      If view Is Nothing Then Return IntersectionViewType.UnknownView
      Dim posX = ReadDoubleProperty(view.ViewObject, "OriginX")
      Dim posY = ReadDoubleProperty(view.ViewObject, "OriginY")
      Return DrawingViewIntersectionClassifier.ClassifyView(view.ViewName, view.Geometry, posX, posY)
    End Function

    Private Shared Function ComputeInclinedLineRatio(view As SdkDimensionViewInfo) As Double
      If view Is Nothing OrElse view.Geometry Is Nothing OrElse view.Geometry.Lines Is Nothing Then Return 0.0R
      Dim total = view.Geometry.Lines.Count
      If total <= 0 Then Return 0.0R
      Dim inclined = view.Geometry.Lines.Where(Function(l) String.Equals(l.Orientation, "Inclined", StringComparison.OrdinalIgnoreCase)).Count()
      Return inclined / CDbl(total)
    End Function

    Private Shared Function ComputeHorizontalSpan(view As SdkDimensionViewInfo) As Double
      If view Is Nothing OrElse Double.IsNaN(view.RawBBoxMinX) OrElse Double.IsNaN(view.RawBBoxMaxX) Then Return Double.NaN
      Return Math.Abs(view.RawBBoxMaxX - view.RawBBoxMinX)
    End Function

    Private Shared Function ComputeVerticalSpan(view As SdkDimensionViewInfo) As Double
      If view Is Nothing OrElse Double.IsNaN(view.RawBBoxMinY) OrElse Double.IsNaN(view.RawBBoxMaxY) Then Return Double.NaN
      Return Math.Abs(view.RawBBoxMaxY - view.RawBBoxMinY)
    End Function

    Private Shared Function ComputeRawArea(h As Double, v As Double) As Double
      If Double.IsNaN(h) OrElse Double.IsNaN(v) Then Return Double.NaN
      Return Math.Abs(h * v)
    End Function

    Private Shared Function IsEdgeLikeSpan(h As Double, v As Double) As Boolean
      If Double.IsNaN(h) OrElse Double.IsNaN(v) Then Return False
      Dim maxSpan = Math.Max(Math.Abs(h), Math.Abs(v))
      If maxSpan <= 0.000001R Then Return False
      Return Math.Min(Math.Abs(h), Math.Abs(v)) / maxSpan < EdgeLikeSpanRatio
    End Function

    Private Shared Function IsPlateLike(h As Double, v As Double) As Boolean
      If Double.IsNaN(h) OrElse Double.IsNaN(v) Then Return False
      Dim maxSpan = Math.Max(Math.Abs(h), Math.Abs(v))
      Dim minSpan = Math.Min(Math.Abs(h), Math.Abs(v))
      If minSpan <= 0.000001R Then Return False
      Return maxSpan / minSpan >= 2.5R
    End Function

    Private Shared Function ReadDoubleProperty(instance As Object, propertyName As String) As Double
      Try
        Return Convert.ToDouble(CallByName(instance, propertyName, CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return Double.NaN
      End Try
    End Function
  End Class

End Namespace
