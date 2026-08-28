Option Strict Off

Imports System.Globalization

Namespace Phase1Dimensioning

  ''' <summary>Texto de visualización en cotas (Prefix Solid Edge).</summary>
  Public NotInheritable Class Phase1DimensionDisplayHelper
    Private Sub New()
    End Sub

    Public Shared Function BuildQuantityPrefix(count As Integer) As String
      If count <= 1 Then Return String.Empty
      Return count.ToString(CultureInfo.InvariantCulture) & " x "
    End Function

    Public Shared Function TryApplyQuantityPrefix(dimObj As Object,
                                                  count As Integer,
                                                  logger As AppLogger,
                                                  Optional label As String = Nothing) As Boolean
      If dimObj Is Nothing OrElse count <= 1 Then Return False
      ' Dimension.Prefix no existe en este SDK (DISP_E_UNKNOWNNAME). No intentar COM.
      Return False
    End Function
  End Class

End Namespace
