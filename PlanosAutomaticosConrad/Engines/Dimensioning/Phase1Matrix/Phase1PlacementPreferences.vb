Option Strict Off

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Preferencias de colocación Fase 1. Cambiar a False para volver al comportamiento anterior.
  ''' </summary>
  Public NotInheritable Class Phase1PlacementPreferences
    ''' <summary>Recoloca cotas lineales fuera de la pieza (H arriba, V izquierda).</summary>
    Public Const UseExteriorLanePlacement As Boolean = False

    ''' <summary>Cotas horizontales preferentemente en carril superior.</summary>
    Public Const PreferHorizontalTop As Boolean = True

    ''' <summary>Cotas verticales preferentemente en carril izquierdo.</summary>
    Public Const PreferVerticalLeft As Boolean = True

    ''' <summary>Elimina duplicadas por vista + valor + posición aproximada.</summary>
    Public Const RemoveDuplicatesPerView As Boolean = False

    ''' <summary>Anti-duplicado al crear (registro por vista).</summary>
    Public Const SkipDuplicatesOnCreate As Boolean = False

    Public Const RequiredLaneMeters As Double = 0.012R
    Public Const MaxConservativeTrackMeters As Double = 0.015R
    Public Const MinOutsideMarginMeters As Double = 0.003R
    Public Const MaxTrackBumpAttempts As Integer = 4

    ''' <summary>Tope TrackDistance totales (manual bandeja ~66 mm).</summary>
    Public Const MaxTotalTrackMeters As Double = 0.07R

    ''' <summary>Escalera de magnitudes en metros para barrido exterior.</summary>
    Public Shared ReadOnly ExteriorTrackLadderMeters As Double() = {0.011R, 0.026R, 0.04R, 0.055R, 0.067R}

    ''' <summary>Loguea TrackDistance/Range/DisplayLineCount sobre cada Dimension (auditoría COM).</summary>
    Public Const EnableDimensionPlacementAudit As Boolean = False

    ''' <summary>Mover vistas secundarias al final si solapan cotas. Desactivado: desplazaba vistas acotadas fuera de la hoja.</summary>
    Public Const EnableViewCorridorAdjustment As Boolean = False

    ''' <summary>No crear cadenas horizontales en fila inferior de agujeros (duplican las de arriba).</summary>
    Public Const CreateBottomHoleChains As Boolean = False

    ''' <summary>Elimina cotas horizontales cuya línea queda por debajo de la envolvente de la pieza.</summary>
    Public Const RemoveBelowPieceHorizontalDimensions As Boolean = True

    ''' <summary>No crear cadenas verticales en columna derecha (duplican las de la izquierda).</summary>
    Public Const CreateRightHoleChains As Boolean = False

    ''' <summary>Elimina cotas verticales cuya línea queda a la derecha de la envolvente de la pieza.</summary>
    Public Const RemoveRightOfPieceVerticalDimensions As Boolean = True

    ''' <summary>Omitir vistas canto/proyección fina cuando hay vista flat en el mismo plano.</summary>
    Public Const SkipEdgeViewsWhenFlatPresent As Boolean = False

    ''' <summary>Cadenas y diámetros solo en flat si hay desarrollo plano (4503 sigue como cara principal).</summary>
    Public Const RestrictChainsAndDiametersToFlatView As Boolean = False

    ''' <summary>Rechaza cotas verticales cuya línea queda dentro de la pieza (tras colocación).</summary>
    Public Const RemoveInsidePieceVerticalDimensions As Boolean = True

    Private Sub New()
    End Sub
  End Class

End Namespace
