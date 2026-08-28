Option Strict Off

Imports System.Collections.Generic
Imports System.Linq
Imports PlanosAutomaticosConrad.GeometryStudy

Namespace Phase1Dimensioning

  Public Enum Phase1ViewPlacementRole
    Unknown = 0
    ''' <summary>Vista cara/placa principal (agujeros, cadenas): H arriba, V izquierda.</summary>
    PlateFace = 1
    ''' <summary>Desarrollo plano flat pattern.</summary>
    FlatPattern = 2
    ''' <summary>Vista canto horizontal (p.ej. 1120 de ancho): total H abajo.</summary>
    EdgeHorizontal = 3
    ''' <summary>Vista canto vertical (p.ej. 240 alto): total V derecha.</summary>
    EdgeVertical = 4
  End Enum

  ''' <summary>Lado preferido de TrackDistance según rol de vista en el plano.</summary>
  Public NotInheritable Class Phase1ViewPlacementProfile
    Private Sub New()
    End Sub

    Public Shared Function ResolveRole(ctx As Phase1ViewContext,
                                       Optional allContexts As IList(Of Phase1ViewContext) = Nothing) As Phase1ViewPlacementRole
      If ctx Is Nothing OrElse ctx.View Is Nothing Then Return Phase1ViewPlacementRole.Unknown
      If ctx.IsFlatView OrElse Phase1DimensionViewPolicy.IsDesignatedFlatView(ctx) Then
        Return Phase1ViewPlacementRole.FlatPattern
      End If

      Dim flat = FindReferenceContext(allContexts)
      If flat IsNot Nothing AndAlso Phase1DimensionViewPolicy.IsThinEdgeProjection(
          ctx.HorizontalSpan, ctx.VerticalSpan, flat.HorizontalSpan, flat.VerticalSpan) Then
        If Phase1DimensionValueHelper.ValuesCloseModel(ctx.HorizontalSpan, flat.HorizontalSpan) AndAlso
           Not Double.IsNaN(ctx.VerticalSpan) AndAlso Not Double.IsNaN(flat.VerticalSpan) AndAlso
           ctx.VerticalSpan < flat.VerticalSpan * 0.18R Then
          Return Phase1ViewPlacementRole.EdgeHorizontal
        End If
        ' Canto vertical: eje fino en H y altura útil en V (puede ser 240 plegado, no 295 del flat).
        If Not Double.IsNaN(ctx.HorizontalSpan) AndAlso Not Double.IsNaN(flat.HorizontalSpan) AndAlso
           ctx.HorizontalSpan < flat.HorizontalSpan * 0.18R AndAlso
           Not Double.IsNaN(ctx.VerticalSpan) AndAlso ctx.VerticalSpan > ctx.HorizontalSpan * 2.5R Then
          Return Phase1ViewPlacementRole.EdgeVertical
        End If
      End If

      If ctx.IsPrincipal OrElse Phase1DimensionViewPolicy.IsPlateLikeSpan(ctx.HorizontalSpan, ctx.VerticalSpan) Then
        Return Phase1ViewPlacementRole.PlateFace
      End If

      Return Phase1ViewPlacementRole.PlateFace
    End Function

    Public Shared Function PreferredHorizontalSide(role As Phase1ViewPlacementRole) As DimensionPlacementSide
      Select Case role
        Case Phase1ViewPlacementRole.EdgeHorizontal
          Return DimensionPlacementSide.Bottom
        Case Else
          Return If(Phase1PlacementPreferences.PreferHorizontalTop,
                    DimensionPlacementSide.Top,
                    DimensionPlacementSide.Bottom)
      End Select
    End Function

    Public Shared Function PreferredVerticalSide(role As Phase1ViewPlacementRole) As DimensionPlacementSide
      Select Case role
        Case Phase1ViewPlacementRole.EdgeVertical
          Return DimensionPlacementSide.Right
        Case Else
          Return If(Phase1PlacementPreferences.PreferVerticalLeft,
                    DimensionPlacementSide.Left,
                    DimensionPlacementSide.Right)
      End Select
    End Function

    Public Shared Function ShouldApplyInsideVerticalFilter(role As Phase1ViewPlacementRole) As Boolean
      Return role = Phase1ViewPlacementRole.PlateFace OrElse role = Phase1ViewPlacementRole.FlatPattern
    End Function

    Public Shared Function ShouldApplyRightOfPieceFilter(role As Phase1ViewPlacementRole) As Boolean
      Return role = Phase1ViewPlacementRole.PlateFace OrElse role = Phase1ViewPlacementRole.FlatPattern
    End Function

    Public Shared Function ShouldApplyBelowPieceFilter(role As Phase1ViewPlacementRole) As Boolean
      Return role = Phase1ViewPlacementRole.PlateFace OrElse role = Phase1ViewPlacementRole.FlatPattern
    End Function

    Public Shared Function ShouldCreateHorizontalTotal(role As Phase1ViewPlacementRole) As Boolean
      Return role <> Phase1ViewPlacementRole.EdgeVertical
    End Function

    Public Shared Function ShouldCreateVerticalTotal(role As Phase1ViewPlacementRole) As Boolean
      Return role <> Phase1ViewPlacementRole.EdgeHorizontal
    End Function

    Public Shared Function ResolveReferenceHorizontalSpan(ctx As Phase1ViewContext,
                                                         allContexts As IList(Of Phase1ViewContext),
                                                         role As Phase1ViewPlacementRole) As Double
      If role = Phase1ViewPlacementRole.EdgeHorizontal Then
        Dim ref = FindReferenceContext(allContexts)
        If ref IsNot Nothing AndAlso Not Double.IsNaN(ref.HorizontalSpan) Then Return ref.HorizontalSpan
      End If
      If ctx Is Nothing Then Return Double.NaN
      Return ctx.HorizontalSpan
    End Function

    Public Shared Function ResolveReferenceVerticalSpan(ctx As Phase1ViewContext,
                                                        allContexts As IList(Of Phase1ViewContext),
                                                        role As Phase1ViewPlacementRole) As Double
      If role = Phase1ViewPlacementRole.EdgeVertical Then
        Dim principal = FindPrincipalContext(allContexts)
        If principal IsNot Nothing AndAlso Not Double.IsNaN(principal.VerticalSpan) Then Return principal.VerticalSpan
        Dim flat = FindFlatContext(allContexts)
        If flat IsNot Nothing AndAlso Not Double.IsNaN(flat.VerticalSpan) Then Return flat.VerticalSpan
      End If
      If ctx Is Nothing Then Return Double.NaN
      Return ctx.VerticalSpan
    End Function

    Public Shared Function ShouldCreateSheetThickness(role As Phase1ViewPlacementRole) As Boolean
      Return role = Phase1ViewPlacementRole.EdgeHorizontal OrElse role = Phase1ViewPlacementRole.EdgeVertical
    End Function

    Private Shared Function FindReferenceContext(allContexts As IList(Of Phase1ViewContext)) As Phase1ViewContext
      Dim flat = FindFlatContext(allContexts)
      If flat IsNot Nothing Then Return flat
      Return FindPrincipalContext(allContexts)
    End Function

    Private Shared Function FindFlatContext(allContexts As IList(Of Phase1ViewContext)) As Phase1ViewContext
      If allContexts Is Nothing Then Return Nothing
      Return allContexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.IsFlatView)
    End Function

    Private Shared Function FindPrincipalContext(allContexts As IList(Of Phase1ViewContext)) As Phase1ViewContext
      If allContexts Is Nothing Then Return Nothing
      Return allContexts.FirstOrDefault(Function(c) c IsNot Nothing AndAlso c.IsPrincipal)
    End Function
  End Class

End Namespace
