Option Strict On

Imports System.Collections.Generic
Imports System.IO

Namespace EspiraConrad_Automatizacion
    Public Class EspiraCalculationInput
        Public Property NumeroPedido As String
        Public Property DiametroExteriorMm As Double
        Public Property DiametroInteriorMm As Double
        Public Property PasoMm As Double
        Public Property EspesorChapaMm As Double
        Public Property CarpetaSalida As String
    End Class

    Public Class EspiraCalculationResult
        Public Property RadioExteriorMm As Double
        Public Property RadioInteriorMm As Double
        Public Property AnchoRadialMm As Double
        Public Property LongitudHelicoidalExteriorMm As Double
        Public Property LongitudHelicoidalInteriorMm As Double
        Public Property AnguloDesarrolloRad As Double
        Public Property AnguloDesarrolloDeg As Double
        Public Property AnguloAperturaTotalDeg As Double
        Public Property AnguloAperturaMediaDeg As Double
        Public Property AnguloAperturaMediaRad As Double
        Public Property RadioExteriorDesarrolladoMm As Double
        Public Property RadioInteriorDesarrolladoMm As Double
        Public Property DiametroExteriorDesarrolladoMm As Double
        Public Property DiametroInteriorDesarrolladoMm As Double
    End Class

    Public NotInheritable Class EspiraCalculator
        Private Sub New()
        End Sub

        Public Shared Function ValidateInput(input As EspiraCalculationInput) As IList(Of String)
            Dim errors As New List(Of String)()

            If input Is Nothing Then
                errors.Add("No hay datos de entrada.")
                Return errors
            End If

            If String.IsNullOrWhiteSpace(input.NumeroPedido) Then
                errors.Add("NumeroPedido no puede estar vacio.")
            End If

            If input.DiametroExteriorMm <= 0 Then
                errors.Add("DiametroExterior debe ser mayor que 0.")
            End If

            If input.DiametroInteriorMm <= 0 Then
                errors.Add("DiametroInterior debe ser mayor que 0.")
            End If

            If input.DiametroExteriorMm <= input.DiametroInteriorMm Then
                errors.Add("DiametroExterior debe ser mayor que DiametroInterior.")
            End If

            If input.PasoMm <= 0 Then
                errors.Add("Paso debe ser mayor que 0.")
            End If

            If input.EspesorChapaMm <= 0 Then
                errors.Add("EspesorChapa debe ser mayor que 0.")
            End If

            If String.IsNullOrWhiteSpace(input.CarpetaSalida) OrElse Not Directory.Exists(input.CarpetaSalida) Then
                errors.Add("CarpetaSalida debe existir.")
            End If

            Return errors
        End Function

        Public Shared Function Calculate(input As EspiraCalculationInput) As EspiraCalculationResult
            Dim errors As IList(Of String) = ValidateInput(input)

            If errors.Count > 0 Then
                Throw New ArgumentException(String.Join(" ", errors))
            End If

            Dim result As New EspiraCalculationResult()

            result.RadioExteriorMm = input.DiametroExteriorMm / 2.0R
            result.RadioInteriorMm = input.DiametroInteriorMm / 2.0R
            result.AnchoRadialMm = result.RadioExteriorMm - result.RadioInteriorMm

            result.LongitudHelicoidalExteriorMm =
                Math.Sqrt(Math.Pow(Math.PI * input.DiametroExteriorMm, 2.0R) + Math.Pow(input.PasoMm, 2.0R))
            result.LongitudHelicoidalInteriorMm =
                Math.Sqrt(Math.Pow(Math.PI * input.DiametroInteriorMm, 2.0R) + Math.Pow(input.PasoMm, 2.0R))

            result.AnguloDesarrolloRad =
                (result.LongitudHelicoidalExteriorMm - result.LongitudHelicoidalInteriorMm) / result.AnchoRadialMm
            result.AnguloDesarrolloDeg = result.AnguloDesarrolloRad * 180.0R / Math.PI
            result.AnguloAperturaTotalDeg = 360.0R - result.AnguloDesarrolloDeg
            result.AnguloAperturaMediaDeg = result.AnguloAperturaTotalDeg / 2.0R
            result.AnguloAperturaMediaRad = result.AnguloAperturaMediaDeg * Math.PI / 180.0R

            result.RadioExteriorDesarrolladoMm = result.LongitudHelicoidalExteriorMm / result.AnguloDesarrolloRad
            result.RadioInteriorDesarrolladoMm = result.LongitudHelicoidalInteriorMm / result.AnguloDesarrolloRad
            result.DiametroExteriorDesarrolladoMm = result.RadioExteriorDesarrolladoMm * 2.0R
            result.DiametroInteriorDesarrolladoMm = result.RadioInteriorDesarrolladoMm * 2.0R

            Return result
        End Function
    End Class
End Namespace
