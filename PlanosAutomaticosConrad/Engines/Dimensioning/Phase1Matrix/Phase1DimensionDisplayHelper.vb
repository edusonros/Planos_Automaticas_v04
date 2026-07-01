Option Strict Off

Imports System.Globalization
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.SdkMethodTests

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
      Dim prefix = BuildQuantityPrefix(count)
      If String.IsNullOrWhiteSpace(prefix) Then Return False
      Try
        CallByName(dimObj, "Prefix", CallType.Let, prefix)
        SdkDimensionPostPlacementHelper.TryUpdateStatus(dimObj)
        logger?.Log("[PHASE1][DIA_PREFIX][OK] label=" & If(label, "?") &
                    " count=" & count.ToString(CultureInfo.InvariantCulture) &
                    " prefix=" & prefix)
        Return True
      Catch ex As Exception
        logger?.Warn("[PHASE1][DIA_PREFIX][FAIL] label=" & If(label, "?") &
                     " error=" & ex.Message)
        Return False
      End Try
    End Function
  End Class

End Namespace
