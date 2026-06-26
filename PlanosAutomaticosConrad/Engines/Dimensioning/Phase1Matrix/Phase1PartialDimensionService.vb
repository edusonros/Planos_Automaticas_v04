Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Regla 8: cotas parciales simples (AddLength) en aristas no cubiertas por totales.
  ''' </summary>
  Public NotInheritable Class Phase1PartialDimensionService
    Private Const MinPartialModel As Double = 0.012R
    Private Const MaxPartialModel As Double = 0.05R
    Private Const PrincipalMinPartialModel As Double = 0.008R
    Private Const PrincipalMaxPartialModel As Double = 0.10R
    Private Const PrincipalMaxCandidates As Integer = 10

    Private Sub New()
    End Sub

    Public Shared Function BuildPartialLengthCandidates(view As SdkDimensionViewInfo,
                                                        Optional expandForPrincipal As Boolean = False) As List(Of DrawingViewLineInfo)
      Dim result As New List(Of DrawingViewLineInfo)()
      If view Is Nothing OrElse view.Geometry Is Nothing OrElse view.Geometry.Lines Is Nothing Then Return result

      Dim minPartial = If(expandForPrincipal, PrincipalMinPartialModel, MinPartialModel)
      Dim maxPartial = If(expandForPrincipal, PrincipalMaxPartialModel, MaxPartialModel)

      For Each line In view.Geometry.Lines
        If Not String.Equals(line.Orientation, "Horizontal", StringComparison.OrdinalIgnoreCase) AndAlso
           Not String.Equals(line.Orientation, "Vertical", StringComparison.OrdinalIgnoreCase) Then
          Continue For
        End If

        Dim modelLen = ComputeModelLength(line)
        If Double.IsNaN(modelLen) Then Continue For
        If modelLen < minPartial OrElse modelLen > maxPartial Then Continue For
        If IsOuterEnvelopeLine(view, line, modelLen) Then Continue For
        result.Add(line)
      Next

      Dim grouped = result.
        GroupBy(Function(l) Math.Round(ComputeModelLength(l), 4)).
        Select(Function(g) g.OrderByDescending(Function(l) l.Length).First()).
        OrderByDescending(Function(l) l.Length).
        ToList()

      If expandForPrincipal AndAlso grouped.Count > PrincipalMaxCandidates Then
        Return grouped.Take(PrincipalMaxCandidates).ToList()
      End If
      Return grouped
    End Function

    Private Shared Function ComputeModelLength(line As DrawingViewLineInfo) As Double
      If line Is Nothing Then Return Double.NaN
      Dim dx = line.ViewX2 - line.ViewX1
      Dim dy = line.ViewY2 - line.ViewY1
      Return Math.Sqrt((dx * dx) + (dy * dy))
    End Function

    Private Shared Function IsOuterEnvelopeLine(view As SdkDimensionViewInfo, line As DrawingViewLineInfo, modelLen As Double) As Boolean
      If view Is Nothing OrElse Double.IsNaN(modelLen) Then Return False
      Dim hSpan = Math.Abs(view.RawBBoxMaxX - view.RawBBoxMinX)
      Dim vSpan = Math.Abs(view.RawBBoxMaxY - view.RawBBoxMinY)
      If Not Double.IsNaN(hSpan) AndAlso modelLen >= hSpan * 0.85R Then Return True
      If Not Double.IsNaN(vSpan) AndAlso modelLen >= vSpan * 0.85R Then Return True
      Return False
    End Function
  End Class

End Namespace
