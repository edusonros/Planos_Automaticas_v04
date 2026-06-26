Option Strict On

Namespace Phase1Dimensioning

  ''' <summary>
  ''' CHECKPOINT IMPORTANTE — No alterar el flujo de acotacion Fase 1 sin revisar este punto.
  ''' Fecha: 2026-06-26
  ''' Estado: el motor Matriz Fase 1 coloca muchas cotas azules (posicion retrabajable a mano en Solid Edge).
  ''' Siguiente hito: PART LIST + cajetin via DrawingMetadataService.
  ''' Restaurar codigo: git checkout checkpoint/phase1-cotas-2026-06-26
  ''' </summary>
  Public NotInheritable Class Phase1DevelopmentCheckpoint
    Public Const Tag As String = "checkpoint/phase1-cotas-2026-06-26"
    Public Const DateLabel As String = "2026-06-26"

    Public Const Summary As String =
      "Fase 1 coloca cotas masivamente; retrabajo manual de posicion OK. Pendiente: metadatos PART LIST + cajetin."

    ''' <summary>Acotacion Fase 1 considerada util como base de retrabajo.</summary>
    Public Const DimensionsStable As Boolean = True

    ''' <summary>PART LIST y cajetin aun no son fiables en este checkpoint.</summary>
    Public Const MetadataStable As Boolean = False

    Private Sub New()
    End Sub
  End Class

End Namespace
