Option Strict Off

Imports System
Imports System.Globalization
Imports Microsoft.VisualBasic
Imports PlanosAutomaticosConrad.SdkMethodTests

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Valores esperados y tolerancias alineados con SDKTEST:
  ''' Dimension.Value devuelve magnitud en espacio modelo/vista; no en hoja.
  ''' </summary>
  Public NotInheritable Class Phase1DimensionValueHelper
    ''' <summary>Tolerancia absoluta usada en SDKTEST (ValuesClose).</summary>
    Public Const AbsoluteToleranceMeters As Double = 0.01R

    ''' <summary>Tolerancia absoluta para valores pequeños (radios, espesores).</summary>
    Public Const SmallValueAbsoluteToleranceMeters As Double = 0.001R

    ''' <summary>Umbral por debajo del cual se aplica tolerancia pequeña.</summary>
    Public Const SmallValueThresholdMeters As Double = 0.02R

    ''' <summary>Tolerancia relativa para cotas de envolvente (2%).</summary>
    Public Const RelativeToleranceRatio As Double = 0.02R

    Private Sub New()
    End Sub

    Public Shared Function TryReadModelRadius(graphicObj As Object) As Double
      If graphicObj Is Nothing Then Return Double.NaN
      Try
        Return Convert.ToDouble(CallByName(graphicObj, "Radius", CallType.Get), CultureInfo.InvariantCulture)
      Catch
        Return Double.NaN
      End Try
    End Function

    Public Shared Function ComputeModelDiameter(graphicObj As Object) As Double
      Dim radius = TryReadModelRadius(graphicObj)
      If Double.IsNaN(radius) Then Return Double.NaN
      Return radius * 2.0R
    End Function

    Public Shared Function ComputeModelAnchorDistance(ptA As SdkSheetPointTransformResult,
                                                      ptB As SdkSheetPointTransformResult) As Double
      If ptA Is Nothing OrElse ptB Is Nothing Then Return Double.NaN
      If ptA.TransformStatus <> "Ok" OrElse ptB.TransformStatus <> "Ok" Then Return Double.NaN
      Dim dx = ptB.RawX - ptA.RawX
      Dim dy = ptB.RawY - ptA.RawY
      Return Math.Sqrt((dx * dx) + (dy * dy))
    End Function

    Public Shared Function ComputeExpectedModelFromSheet(sheetValue As Double, scaleFactor As Double) As Double
      If Double.IsNaN(sheetValue) OrElse Double.IsNaN(scaleFactor) OrElse scaleFactor <= 0.0R Then Return Double.NaN
      Return sheetValue / scaleFactor
    End Function

    ''' <summary>
    ''' Compara Dimension.Value (modelo) con valor esperado en modelo.
    ''' Acepta coincidencia relativa, absoluta (SDKTEST) o coherencia sheet->modelo.
    ''' </summary>
    Public Shared Function ValueMatchesModel(createdValue As Double,
                                           expectedModel As Double,
                                           Optional expectedSheet As Double = Double.NaN,
                                           Optional scaleFactor As Double = Double.NaN,
                                           Optional useSmallTolerance As Boolean = False) As Boolean
      If Double.IsNaN(createdValue) Then Return False

      If Not Double.IsNaN(expectedModel) AndAlso ValuesCloseModel(createdValue, expectedModel, useSmallTolerance) Then
        Return True
      End If

      If Not Double.IsNaN(expectedSheet) AndAlso Not Double.IsNaN(scaleFactor) AndAlso scaleFactor > 0.0R Then
        Dim modelFromSheet = ComputeExpectedModelFromSheet(expectedSheet, scaleFactor)
        If ValuesCloseModel(createdValue, modelFromSheet, useSmallTolerance) Then Return True
      End If

      Return False
    End Function

    ''' <summary>
    ''' Valida radio: AddRadius puede devolver diametro (2x). Rechaza coincidencia solo con el doble.
    ''' </summary>
    Public Shared Function ValueMatchesRadius(createdValue As Double,
                                              expectedRadiusModel As Double,
                                              Optional expectedSheet As Double = Double.NaN,
                                              Optional scaleFactor As Double = Double.NaN) As Boolean
      If Double.IsNaN(createdValue) OrElse Double.IsNaN(expectedRadiusModel) Then Return False

      If ValueMatchesModel(createdValue, expectedRadiusModel, expectedSheet, scaleFactor, useSmallTolerance:=True) Then
        Return True
      End If

      Dim diameterModel = expectedRadiusModel * 2.0R
      If ValuesCloseModel(createdValue, diameterModel, useSmallTolerance:=True) Then
        Return False
      End If

      Return False
    End Function

    Public Shared Function ValuesCloseModel(left As Double, right As Double,
                                            Optional useSmallTolerance As Boolean = False) As Boolean
      If Double.IsNaN(left) OrElse Double.IsNaN(right) Then Return False
      Dim absTol = ResolveAbsoluteTolerance(left, right, useSmallTolerance)
      If Math.Abs(left - right) <= absTol Then Return True
      Dim denom = Math.Max(Math.Abs(right), 0.000001R)
      Return Math.Abs(left - right) / denom <= RelativeToleranceRatio
    End Function

    Private Shared Function ResolveAbsoluteTolerance(left As Double, right As Double,
                                                     useSmallTolerance As Boolean) As Double
      If useSmallTolerance Then Return SmallValueAbsoluteToleranceMeters
      If Math.Max(Math.Abs(left), Math.Abs(right)) <= SmallValueThresholdMeters Then
        Return SmallValueAbsoluteToleranceMeters
      End If
      Return AbsoluteToleranceMeters
    End Function
  End Class

End Namespace
