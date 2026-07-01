Option Strict Off

Imports System
Imports System.Collections.Generic
Imports System.Globalization

Namespace Phase1Dimensioning

  ''' <summary>
  ''' Regla 9: evita repetir la misma dimension funcional en una vista y totales/Ø a nivel documento.
  ''' </summary>
  Public NotInheritable Class Phase1DimensionDuplicateRegistry
    Public Shared ReadOnly Property Enabled As Boolean
      Get
        Return Phase1PlacementPreferences.SkipDuplicatesOnCreate
      End Get
    End Property

    Private ReadOnly _viewKeys As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly _documentKeys As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

    Public Function ShouldSkipViewDuplicate(ruleId As Phase1MatrixRuleId, viewName As String, modelValue As Double) As Boolean
      If Not Enabled Then Return False
      Dim key = BuildViewKey(ruleId, viewName, modelValue)
      If String.IsNullOrWhiteSpace(key) Then Return False
      Return _viewKeys.Contains(key)
    End Function

    Public Function ShouldSkipDocumentDuplicate(ruleId As Phase1MatrixRuleId, modelValue As Double) As Boolean
      If Not Enabled Then Return False
      Dim key = BuildDocumentKey(ruleId, modelValue)
      If String.IsNullOrWhiteSpace(key) Then Return False
      Return _documentKeys.Contains(key)
    End Function

    Public Sub RegisterAccepted(ruleId As Phase1MatrixRuleId, viewName As String, modelValue As Double)
      Dim viewKey = BuildViewKey(ruleId, viewName, modelValue)
      If Not String.IsNullOrWhiteSpace(viewKey) Then _viewKeys.Add(viewKey)

      Dim docKey = BuildDocumentKey(ruleId, modelValue)
      If Not String.IsNullOrWhiteSpace(docKey) Then _documentKeys.Add(docKey)
    End Sub

    Private Shared Function BuildViewKey(ruleId As Phase1MatrixRuleId, viewName As String, modelValue As Double) As String
      If String.IsNullOrWhiteSpace(viewName) OrElse Double.IsNaN(modelValue) Then Return String.Empty
      Return viewName & "|" & ruleId.ToString() & "|" & RoundValue(modelValue)
    End Function

    Private Shared Function BuildDocumentKey(ruleId As Phase1MatrixRuleId, modelValue As Double) As String
      ' Anti-duplicado solo por vista: principal y flat comparten mismos valores pero deben acotarse ambas.
      Return String.Empty
    End Function

    Private Shared Function RoundValue(value As Double) As String
      Return Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
