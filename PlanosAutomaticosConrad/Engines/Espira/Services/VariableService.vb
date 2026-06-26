Option Strict On

Imports System.Globalization
Imports System.Runtime.InteropServices
Imports SolidEdgeConstants
Imports SolidEdgeFramework
Imports SolidEdgeFrameworkSupport

Namespace EspiraConrad_Automatizacion.Services
    Public Class VariableService
        Public Sub DumpVariables(doc As SolidEdgeFramework.SolidEdgeDocument, log As LogService)
            If doc Is Nothing Then
                Throw New ArgumentNullException(NameOf(doc))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            log.Write("Documento=" & SafeDocumentName(doc), "VARS", "DUMP", "START")

            Try
                Dim variables As SolidEdgeFramework.Variables =
                    CType(doc.Variables, SolidEdgeFramework.Variables)

                Dim variableList As SolidEdgeFramework.VariableList =
                    CType(variables.Query("*",
                                          SolidEdgeConstants.VariableNameBy.seVariableNameByBoth,
                                          SolidEdgeConstants.VariableVarType.SeVariableVarTypeBoth,
                                          True),
                          SolidEdgeFramework.VariableList)

                log.Write("Total=" & variableList.Count.ToString(CultureInfo.InvariantCulture),
                          "VARS", "DUMP", "COUNT")

                For index As Integer = 1 To variableList.Count
                    Dim item As Object = variableList.Item(index)
                    If IsSupportedVariableTableObject(item) Then
                        log.Write(FormatVariableTableObject(item), "VARS", "DUMP")
                    Else
                        log.Write("Elemento no convertible a variable/dimension Index=" &
                                  index.ToString(CultureInfo.InvariantCulture),
                                  "VARS", "DUMP", "SKIP")
                    End If
                Next

                log.Write("Listado de variables completado", "VARS", "DUMP", "OK")
            Catch ex As COMException
                log.WriteComError("VARS", "DUMP", ex)
                Throw
            Catch ex As Exception
                log.WriteError("VARS", "DUMP", ex)
                Throw
            End Try
        End Sub

        Public Sub DumpLockedDimensions(doc As SolidEdgeFramework.SolidEdgeDocument, log As LogService)
            If doc Is Nothing Then
                Throw New ArgumentNullException(NameOf(doc))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            log.Write("Documento=" & SafeDocumentName(doc), "VARS", "LOCKED", "START")

            Try
                Dim variables As SolidEdgeFramework.Variables =
                    CType(doc.Variables, SolidEdgeFramework.Variables)
                Dim variableList As SolidEdgeFramework.VariableList =
                    CType(variables.Query("*",
                                          SolidEdgeConstants.VariableNameBy.seVariableNameByBoth,
                                          SolidEdgeConstants.VariableVarType.SeVariableVarTypeBoth,
                                          True),
                          SolidEdgeFramework.VariableList)
                Dim lockedCount As Integer = 0

                For index As Integer = 1 To variableList.Count
                    Dim item As Object = variableList.Item(index)

                    If IsConstrainedDimension(item) Then
                        lockedCount += 1
                        log.Write(FormatVariableTableObject(item), "VARS", "LOCKED")
                        log.Write("LockedName=" & SafeName(item) &
                                  " ValueMm=" & SafeValueMm(item) &
                                  " Formula=" & SafeFormula(item),
                                  "VARS", "LOCKED", "NAME")
                    End If
                Next

                log.Write("TotalCandado=" & lockedCount.ToString(CultureInfo.InvariantCulture),
                          "VARS", "LOCKED", "OK")
            Catch ex As COMException
                log.WriteComError("VARS", "LOCKED", ex)
                Throw
            Catch ex As Exception
                log.WriteError("VARS", "LOCKED", ex)
                Throw
            End Try
        End Sub

        Public Sub DumpCorteVariables(doc As SolidEdgeFramework.SolidEdgeDocument, log As LogService)
            If doc Is Nothing Then
                Throw New ArgumentNullException(NameOf(doc))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            log.Write("Documento=" & SafeDocumentName(doc), "CORTE", "VARS", "LIST_START")

            Dim variables As SolidEdgeFramework.Variables =
                CType(doc.Variables, SolidEdgeFramework.Variables)
            Dim variableList As SolidEdgeFramework.VariableList =
                CType(variables.Query("*",
                                      SolidEdgeConstants.VariableNameBy.seVariableNameByBoth,
                                      SolidEdgeConstants.VariableVarType.SeVariableVarTypeBoth,
                                      True),
                      SolidEdgeFramework.VariableList)

            For index As Integer = 1 To variableList.Count
                Dim item As Object = variableList.Item(index)

                If IsSupportedVariableTableObject(item) Then
                    log.Write(FormatVariableTableObject(item), "CORTE", "VAR")
                End If
            Next

            log.Write("Count=" & variableList.Count.ToString(CultureInfo.InvariantCulture),
                      "CORTE", "VARS", "LIST_END")
        End Sub

        Public Sub DumpCorteLockedDimensions(doc As SolidEdgeFramework.SolidEdgeDocument, log As LogService)
            If doc Is Nothing Then
                Throw New ArgumentNullException(NameOf(doc))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            log.Write(String.Empty, "CORTE", "VARS", "LOCKED", "START")

            Dim variables As SolidEdgeFramework.Variables =
                CType(doc.Variables, SolidEdgeFramework.Variables)
            Dim variableList As SolidEdgeFramework.VariableList =
                CType(variables.Query("*",
                                      SolidEdgeConstants.VariableNameBy.seVariableNameByBoth,
                                      SolidEdgeConstants.VariableVarType.SeVariableVarTypeBoth,
                                      True),
                      SolidEdgeFramework.VariableList)
            Dim lockedCount As Integer = 0

            For index As Integer = 1 To variableList.Count
                Dim item As Object = variableList.Item(index)

                If IsConstrainedDimension(item) Then
                    lockedCount += 1
                    log.Write(FormatVariableTableObject(item), "CORTE", "VARS", "LOCKED")
                End If
            Next

            log.Write("TotalCandado=" & lockedCount.ToString(CultureInfo.InvariantCulture),
                      "CORTE", "VARS", "LOCKED", "OK")
        End Sub

        Public Function FindVariableByName(doc As SolidEdgeFramework.SolidEdgeDocument,
                                           variableName As String,
                                           log As LogService) As Object
            If doc Is Nothing Then
                Throw New ArgumentNullException(NameOf(doc))
            End If

            If String.IsNullOrWhiteSpace(variableName) Then
                Throw New ArgumentException("El nombre de variable es obligatorio.", NameOf(variableName))
            End If

            log.Write("Name=" & variableName, "VARS", "FIND", "TRY")

            Dim variables As SolidEdgeFramework.Variables =
                CType(doc.Variables, SolidEdgeFramework.Variables)
            Dim variableList As SolidEdgeFramework.VariableList =
                CType(variables.Query("*",
                                      SolidEdgeConstants.VariableNameBy.seVariableNameByBoth,
                                      SolidEdgeConstants.VariableVarType.SeVariableVarTypeBoth,
                                      True),
                      SolidEdgeFramework.VariableList)
            Dim matches As New List(Of Object)()

            For index As Integer = 1 To variableList.Count
                Dim item As Object = variableList.Item(index)
                Dim itemName As String = SafeName(item)

                    If IsSupportedVariableTableObject(item) AndAlso
                       MatchesAnyDocumentedName(item, variableName) Then
                        log.Write("SearchName=" & variableName &
                                  " MatchedBy=" & GetMatchedNameSource(item, variableName) &
                                  " Name=" & itemName &
                                  " VariableTableName=" & SafeVariableTableName(item) &
                                  " DisplayName=" & SafeDisplayName(item) &
                                  " SystemName=" & SafeSystemName(item),
                                  "VARS", "FIND", "MATCH")
                    matches.Add(item)
                End If
            Next

            If matches.Count = 1 Then
                Dim onlyMatch As Object = matches(0)
                log.Write("Name=" & variableName &
                          " Type=" & GetVariableTableObjectTypeName(onlyMatch) &
                          " Constraint=" & SafeConstraint(onlyMatch),
                          "VARS", "FIND", "OK")
                Return onlyMatch
            End If

            If matches.Count > 1 Then
                log.Write("Name=" & variableName & " Coincidencias=" & matches.Count.ToString(CultureInfo.InvariantCulture),
                          "VARS", "FIND", "MULTIPLE")

                For Each match As Object In matches
                    log.Write("Candidate " & FormatVariableTableObject(match), "VARS", "FIND", "CANDIDATE")
                Next

                For Each match As Object In matches
                    If IsConstrainedDimension(match) Then
                        log.Write("Name=" & variableName &
                                  " Type=" & GetVariableTableObjectTypeName(match) &
                                  " Constraint=True",
                                  "VARS", "FIND", "SELECTED")
                        Return match
                    End If
                Next

                Dim fallback As Object = matches(matches.Count - 1)
                log.Write("Name=" & variableName &
                          " Type=" & GetVariableTableObjectTypeName(fallback) &
                          " Constraint=" & SafeConstraint(fallback) &
                          " Motivo=Sin Constraint=True; se usa ultima coincidencia",
                          "VARS", "FIND", "SELECTED")
                Return fallback
            End If

            log.Write("Name=" & variableName, "VARS", "FIND", "NOT_FOUND")
            Return Nothing
        End Function

        Public Function FindVariableByPossibleNames(doc As SolidEdgeFramework.SolidEdgeDocument,
                                                    logicalName As String,
                                                    possibleNames As IEnumerable(Of String),
                                                    log As LogService) As Object
            If possibleNames Is Nothing Then
                Throw New ArgumentNullException(NameOf(possibleNames))
            End If

            For Each possibleName As String In possibleNames
                Dim variableObject As Object = FindVariableByName(doc, possibleName, log)

                If variableObject IsNot Nothing Then
                    log.Write("LogicalName=" & logicalName &
                              " ActualName=" & SafeBestName(variableObject),
                              "CORTE", "MAP", "FOUND")
                    Return variableObject
                End If
            Next

            log.Write("LogicalName=" & logicalName, "CORTE", "MAP", "MISSING")
            Return Nothing
        End Function

        Public Sub SetDistanceVariableMm(doc As SolidEdgeFramework.SolidEdgeDocument,
                                         variableName As String,
                                         valueMm As Double,
                                         log As LogService)
            Dim variableObject As Object = FindVariableByName(doc, variableName, log)

            If variableObject Is Nothing Then
                Throw New InvalidOperationException("Variable no encontrada: " & variableName)
            End If

            SetDistanceObjectMm(variableObject, variableName, valueMm, log)
        End Sub

        Public Function FindProtrusionPitchVariable(doc As SolidEdgeFramework.SolidEdgeDocument,
                                                   log As LogService) As Object
            If doc Is Nothing Then
                Throw New ArgumentNullException(NameOf(doc))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            log.Write("Buscando parametro de paso de protrusion", "VARS", "PROTRUSION_PITCH", "TRY")

            Dim variables As SolidEdgeFramework.Variables =
                CType(doc.Variables, SolidEdgeFramework.Variables)
            Dim variableList As SolidEdgeFramework.VariableList =
                CType(variables.Query("*",
                                      SolidEdgeConstants.VariableNameBy.seVariableNameByBoth,
                                      SolidEdgeConstants.VariableVarType.SeVariableVarTypeBoth,
                                      True),
                      SolidEdgeFramework.VariableList)
            Dim strongMatches As New List(Of Object)()
            Dim weakMatches As New List(Of Object)()

            For index As Integer = 1 To variableList.Count
                Dim item As Object = variableList.Item(index)

                If Not IsSupportedVariableTableObject(item) Then
                    Continue For
                End If

                Dim searchableText As String = BuildSearchableText(item)
                Dim hasPitchName As Boolean = ContainsAny(searchableText, "paso", "pitch")
                Dim hasProtrusionName As Boolean = ContainsAny(searchableText, "protusion", "protrusion")

                If hasPitchName Then
                    log.Write("HasProtrusion=" & hasProtrusionName.ToString(CultureInfo.InvariantCulture) &
                              " " & FormatVariableTableObject(item),
                              "VARS", "PROTRUSION_PITCH", "CANDIDATE")
                End If

                If hasPitchName AndAlso hasProtrusionName Then
                    strongMatches.Add(item)
                ElseIf hasPitchName AndAlso
                       Not ContainsAny(searchableText, "boceto", "sketch") Then
                    weakMatches.Add(item)
                End If
            Next

            Dim selected As Object = SelectUniqueMatch(strongMatches)

            If selected IsNot Nothing Then
                log.Write("SelectedBy=ProtrusionAndPitch " & FormatVariableTableObject(selected),
                          "VARS", "PROTRUSION_PITCH", "SELECTED")
                Return selected
            End If

            If strongMatches.Count > 1 Then
                log.Write("Coincidencias=" & strongMatches.Count.ToString(CultureInfo.InvariantCulture) &
                          " Motivo=Hay mas de un parametro con protrusion y paso; no se modifica automaticamente",
                          "VARS", "PROTRUSION_PITCH", "AMBIGUOUS")
                Return Nothing
            End If

            selected = SelectUniqueMatch(weakMatches)

            If selected IsNot Nothing Then
                log.Write("SelectedBy=PitchWithoutSketch " & FormatVariableTableObject(selected),
                          "VARS", "PROTRUSION_PITCH", "SELECTED")
                Return selected
            End If

            If weakMatches.Count > 1 Then
                log.Write("Coincidencias=" & weakMatches.Count.ToString(CultureInfo.InvariantCulture) &
                          " Motivo=Hay mas de un parametro de paso; no se modifica automaticamente",
                          "VARS", "PROTRUSION_PITCH", "AMBIGUOUS")
                Return Nothing
            End If

            log.Write("No se encontro una variable clara para el paso de protrusion",
                      "VARS", "PROTRUSION_PITCH", "NOT_FOUND")
            Return Nothing
        End Function

        Public Function FindLockedDimensionByCurrentValueMm(doc As SolidEdgeFramework.SolidEdgeDocument,
                                                           logicalName As String,
                                                           expectedValueMm As Double,
                                                           log As LogService) As Object
            If doc Is Nothing Then
                Throw New ArgumentNullException(NameOf(doc))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            Const toleranceMm As Double = 0.01R
            Dim matches As New List(Of Object)()

            log.Write("LogicalName=" & logicalName &
                      " ExpectedValueMm=" & expectedValueMm.ToString("0.###", CultureInfo.InvariantCulture),
                      "VARS", "MAP", "TRY")

            Dim variables As SolidEdgeFramework.Variables =
                CType(doc.Variables, SolidEdgeFramework.Variables)
            Dim variableList As SolidEdgeFramework.VariableList =
                CType(variables.Query("*",
                                      SolidEdgeConstants.VariableNameBy.seVariableNameByBoth,
                                      SolidEdgeConstants.VariableVarType.SeVariableVarTypeBoth,
                                      True),
                      SolidEdgeFramework.VariableList)

            For index As Integer = 1 To variableList.Count
                Dim item As Object = variableList.Item(index)
                Dim valueMm As Double

                If IsConstrainedDimension(item) AndAlso TryGetDistanceValueMm(item, valueMm) Then
                    If Math.Abs(valueMm - expectedValueMm) <= toleranceMm Then
                        matches.Add(item)
                        log.Write("LogicalName=" & logicalName &
                                  " CandidateName=" & SafeName(item) &
                                  " ValueMm=" & valueMm.ToString("0.###", CultureInfo.InvariantCulture),
                                  "VARS", "MAP", "CANDIDATE")
                    End If
                End If
            Next

            If matches.Count = 0 Then
                log.Write("LogicalName=" & logicalName &
                          " ExpectedValueMm=" & expectedValueMm.ToString("0.###", CultureInfo.InvariantCulture),
                          "VARS", "MAP", "NOT_FOUND")
                Return Nothing
            End If

            If matches.Count > 1 Then
                log.Write("LogicalName=" & logicalName &
                          " Coincidencias=" & matches.Count.ToString(CultureInfo.InvariantCulture) &
                          " Motivo=Se usa la primera coincidencia por valor",
                          "VARS", "MAP", "MULTIPLE")
            End If

            Dim selected As Object = matches(0)
            log.Write("LogicalName=" & logicalName &
                      " SelectedName=" & SafeName(selected) &
                      " ValueMm=" & SafeValueMm(selected),
                      "VARS", "MAP", "SELECTED")
            Return selected
        End Function

        Public Sub SetDistanceObjectMm(variableObject As Object,
                                       logicalName As String,
                                       valueMm As Double,
                                       log As LogService)
            If variableObject Is Nothing Then
                Throw New ArgumentNullException(NameOf(variableObject))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            Dim oldFormula As String = SafeFormula(variableObject)
            Dim oldValue As String = SafeValue(variableObject)
            Dim oldValueMm As String = SafeValueMm(variableObject)
            Dim oldUnits As String = SafeUnits(variableObject)
            Dim newFormula As String = valueMm.ToString("0.###", CultureInfo.InvariantCulture) & " mm"

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeName(variableObject) &
                      " Type=" & GetVariableTableObjectTypeName(variableObject) &
                      " OldFormula=" & oldFormula &
                      " OldValue=" & oldValue &
                      " OldValueMm=" & oldValueMm &
                      " Units=" & oldUnits &
                      " NewFormula=" & newFormula,
                      "VARS", "SET", "TRY")

            SetFormula(variableObject, newFormula)

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeName(variableObject) &
                      " NewFormula=" & SafeFormula(variableObject) &
                      " NewValue=" & SafeValue(variableObject) &
                      " NewValueMm=" & SafeValueMm(variableObject) &
                      " Units=" & SafeUnits(variableObject),
                      "VARS", "SET", "OK")
        End Sub

        Public Sub SetFormulaObject(variableObject As Object,
                                    logicalName As String,
                                    newFormula As String,
                                    log As LogService)
            If variableObject Is Nothing Then
                Throw New ArgumentNullException(NameOf(variableObject))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            If String.IsNullOrWhiteSpace(newFormula) Then
                Throw New ArgumentException("La formula nueva es obligatoria.", NameOf(newFormula))
            End If

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeName(variableObject) &
                      " VariableTableName=" & SafeVariableTableName(variableObject) &
                      " Type=" & GetVariableTableObjectTypeName(variableObject) &
                      " OldFormula=" & SafeFormula(variableObject) &
                      " OldValue=" & SafeValue(variableObject) &
                      " Units=" & SafeUnits(variableObject) &
                      " NewFormula=" & newFormula,
                      "VARS", "SET", "TRY")

            SetFormula(variableObject, newFormula)

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeName(variableObject) &
                      " VariableTableName=" & SafeVariableTableName(variableObject) &
                      " NewFormula=" & SafeFormula(variableObject) &
                      " NewValue=" & SafeValue(variableObject) &
                      " Units=" & SafeUnits(variableObject),
                      "VARS", "SET", "OK")
        End Sub

        Public Function TrySetCorteFormula(variableObject As Object,
                                           logicalName As String,
                                           newFormula As String,
                                           log As LogService) As Boolean
            If variableObject Is Nothing Then
                Throw New ArgumentNullException(NameOf(variableObject))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewFormula=" & newFormula,
                      "CORTE", "VAR", "SET", "TRY")

            Try
                SetFormula(variableObject, newFormula)
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " NewFormula=" & SafeFormula(variableObject) &
                          " NewValue=" & SafeValue(variableObject) &
                          " NewValueMm=" & SafeValueMm(variableObject) &
                          " NewValueDeg=" & SafeValueDeg(variableObject),
                          "CORTE", "VAR", "SET", "OK")
                Return True
            Catch ex As COMException
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=HRESULT=0x" & ex.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) &
                          " " & ex.Message,
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            Catch ex As Exception
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=" & ex.Message,
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            End Try
        End Function

        Public Function GetUnitsTypeText(variableObject As Object) As String
            If variableObject Is Nothing Then
                Throw New ArgumentNullException(NameOf(variableObject))
            End If

            Return SafeUnits(variableObject)
        End Function

        Public Function GetBestVariableName(variableObject As Object) As String
            If variableObject Is Nothing Then
                Throw New ArgumentNullException(NameOf(variableObject))
            End If

            Return SafeBestName(variableObject)
        End Function

        Public Function TryGetValueMm(variableObject As Object, ByRef valueMm As Double) As Boolean
            Return TryGetDistanceValueMm(variableObject, valueMm)
        End Function

        Public Function TryGetValueDeg(variableObject As Object, ByRef valueDeg As Double) As Boolean
            Dim valueRad As Double

            If Not TryGetRawValue(variableObject, valueRad) Then
                valueDeg = 0.0R
                Return False
            End If

            valueDeg = valueRad * 180.0R / Math.PI
            Return True
        End Function

        Public Function TrySetCorteRawValue(variableObject As Object,
                                            logicalName As String,
                                            value As Double,
                                            log As LogService) As Boolean
            If variableObject Is Nothing Then
                Throw New ArgumentNullException(NameOf(variableObject))
            End If

            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewValue=" & value.ToString("0.############", CultureInfo.InvariantCulture),
                      "CORTE", "VAR", "SET_VALUE", "TRY")

            Try
                SetValue(variableObject, value)
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " NewValue=" & SafeValue(variableObject) &
                          " NewValueDeg=" & SafeValueDeg(variableObject),
                          "CORTE", "VAR", "SET_VALUE", "OK")
                Return True
            Catch ex As COMException
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=HRESULT=0x" & ex.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) &
                          " " & ex.Message,
                          "CORTE", "VAR", "SET_VALUE", "ERROR")
                Return False
            Catch ex As Exception
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=" & ex.Message,
                          "CORTE", "VAR", "SET_VALUE", "ERROR")
                Return False
            End Try
        End Function

        Public Function TrySetCorteDistanceFormulaVerified(variableObject As Object,
                                                           logicalName As String,
                                                           valueMm As Double,
                                                           log As LogService) As Boolean
            Dim newFormula As String = valueMm.ToString("0.###", CultureInfo.InvariantCulture) & " mm"

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewFormula=" & newFormula,
                      "CORTE", "VAR", "SET", "TRY")

            Try
                SetFormula(variableObject, newFormula)
            Catch ex As Exception
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=" & ex.Message,
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            End Try

            Dim currentMm As Double

            If Not TryGetDistanceValueMm(variableObject, currentMm) Then
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=No se pudo releer valor en mm",
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            End If

            Dim diffMm As Double = Math.Abs(currentMm - valueMm)

            If diffMm > 0.01R Then
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " ExpectedMm=" & FormatNumber(valueMm) &
                          " CurrentMm=" & FormatNumber(currentMm) &
                          " DiffMm=" & FormatNumber(diffMm),
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            End If

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewValueMm=" & FormatNumber(currentMm),
                      "CORTE", "VAR", "SET", "OK")
            Return True
        End Function

        Public Function TrySetCorteAngleFormulaVerified(variableObject As Object,
                                                        logicalName As String,
                                                        expectedDeg As Double,
                                                        formula As String,
                                                        log As LogService) As Boolean
            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewFormula=" & formula,
                      "CORTE", "VAR", "SET", "TRY")

            Try
                SetFormula(variableObject, formula)
            Catch ex As Exception
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=" & ex.Message,
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            End Try

            Dim currentDeg As Double

            If Not TryGetValueDeg(variableObject, currentDeg) Then
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=No se pudo releer valor angular",
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            End If

            Dim diffDeg As Double = Math.Abs(currentDeg - expectedDeg)

            If diffDeg > 0.01R Then
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " ExpectedDeg=" & FormatNumber(expectedDeg) &
                          " CurrentDeg=" & FormatNumber(currentDeg) &
                          " DiffDeg=" & FormatNumber(diffDeg),
                          "CORTE", "VAR", "SET", "ERROR")
                Return False
            End If

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewValueDeg=" & FormatNumber(currentDeg),
                      "CORTE", "VAR", "SET", "OK")
            Return True
        End Function

        Public Function TrySetCorteAngleRawValueVerified(variableObject As Object,
                                                         logicalName As String,
                                                         expectedDeg As Double,
                                                         valueRad As Double,
                                                         log As LogService) As Boolean
            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewValueRad=" & valueRad.ToString("0.############", CultureInfo.InvariantCulture),
                      "CORTE", "VAR", "SET_VALUE", "TRY")

            Try
                SetValue(variableObject, valueRad)
            Catch ex As Exception
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=" & ex.Message,
                          "CORTE", "VAR", "SET_VALUE", "ERROR")
                Return False
            End Try

            Dim currentDeg As Double

            If Not TryGetValueDeg(variableObject, currentDeg) Then
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " Message=No se pudo releer valor angular",
                          "CORTE", "VAR", "SET_VALUE", "ERROR")
                Return False
            End If

            Dim diffDeg As Double = Math.Abs(currentDeg - expectedDeg)

            If diffDeg > 0.01R Then
                log.Write("LogicalName=" & logicalName &
                          " ActualName=" & SafeBestName(variableObject) &
                          " ExpectedDeg=" & FormatNumber(expectedDeg) &
                          " CurrentDeg=" & FormatNumber(currentDeg) &
                          " DiffDeg=" & FormatNumber(diffDeg),
                          "CORTE", "VAR", "SET_VALUE", "ERROR")
                Return False
            End If

            log.Write("LogicalName=" & logicalName &
                      " ActualName=" & SafeBestName(variableObject) &
                      " NewValueDeg=" & FormatNumber(currentDeg),
                      "CORTE", "VAR", "SET", "OK")
            Return True
        End Function

        Private Shared Function FormatNumber(value As Double) As String
            Return value.ToString("0.###", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function FormatVariableTableObject(variableObject As Object) As String
            Return "Type=" & GetVariableTableObjectTypeName(variableObject) &
                   " Name=" & SafeName(variableObject) &
                   " VariableTableName=" & SafeVariableTableName(variableObject) &
                   " DisplayName=" & SafeDisplayName(variableObject) &
                   " SystemName=" & SafeSystemName(variableObject) &
                   " ExposeName=" & SafeExposeName(variableObject) &
                   " ObjectType=" & SafeObjectType(variableObject) &
                   " VariableType=" & SafeVariableType(variableObject) &
                   " Index=" & SafeIndex(variableObject) &
                   " Constraint=" & SafeConstraint(variableObject) &
                   " IsReadOnly=" & SafeIsReadOnly(variableObject) &
                   " Formula=" & SafeFormula(variableObject) &
                   " Value=" & SafeValue(variableObject) &
                   " ValueMm=" & SafeValueMm(variableObject) &
                   " UnitsType=" & SafeUnits(variableObject)
        End Function

        Private Shared Function SafeBestName(variableObject As Object) As String
            Dim variableTableName As String = SafeVariableTableName(variableObject)

            If Not String.IsNullOrWhiteSpace(variableTableName) AndAlso
               Not variableTableName.StartsWith("[", StringComparison.Ordinal) Then
                Return variableTableName
            End If

            Return SafeName(variableObject)
        End Function

        Private Shared Function SafeDocumentName(doc As SolidEdgeFramework.SolidEdgeDocument) As String
            Try
                Return Convert.ToString(doc.Name, CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "[NO_DOCUMENTADO_EN_SDK_LOCAL:Name]"
            End Try
        End Function

        Private Shared Function MatchesAnyDocumentedName(variableObject As Object, expectedName As String) As Boolean
            Return IsSameName(SafeName(variableObject), expectedName) OrElse
                   IsSameName(SafeVariableTableName(variableObject), expectedName) OrElse
                   IsSameName(SafeDisplayName(variableObject), expectedName) OrElse
                   IsSameName(SafeSystemName(variableObject), expectedName) OrElse
                   IsSameName(SafeExposeName(variableObject), expectedName)
        End Function

        Private Shared Function GetMatchedNameSource(variableObject As Object, expectedName As String) As String
            If IsSameName(SafeName(variableObject), expectedName) Then
                Return "Name"
            End If

            If IsSameName(SafeVariableTableName(variableObject), expectedName) Then
                Return "VariableTableName"
            End If

            If IsSameName(SafeDisplayName(variableObject), expectedName) Then
                Return "DisplayName"
            End If

            If IsSameName(SafeSystemName(variableObject), expectedName) Then
                Return "SystemName"
            End If

            If IsSameName(SafeExposeName(variableObject), expectedName) Then
                Return "ExposeName"
            End If

            Return "None"
        End Function

        Private Shared Function IsSameName(actualName As String, expectedName As String) As Boolean
            If String.IsNullOrWhiteSpace(actualName) OrElse actualName.StartsWith("[", StringComparison.Ordinal) Then
                Return False
            End If

            Return String.Equals(actualName.Trim(), expectedName.Trim(), StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function BuildSearchableText(variableObject As Object) As String
            Dim text As String = String.Join(" ",
                                             New String() {
                                                 SafeName(variableObject),
                                                 SafeVariableTableName(variableObject),
                                                 SafeDisplayName(variableObject),
                                                 SafeSystemName(variableObject),
                                                 SafeExposeName(variableObject),
                                                 SafeFormula(variableObject)
                                             })
            Return NormalizeSearchText(text)
        End Function

        Private Shared Function ContainsAny(text As String, ParamArray tokens As String()) As Boolean
            For Each token As String In tokens
                If text.Contains(NormalizeSearchText(token)) Then
                    Return True
                End If
            Next

            Return False
        End Function

        Private Shared Function NormalizeSearchText(value As String) As String
            Return If(value, String.Empty).
                ToLowerInvariant().
                Replace("á", "a").
                Replace("é", "e").
                Replace("í", "i").
                Replace("ó", "o").
                Replace("ú", "u").
                Replace("ü", "u")
        End Function

        Private Shared Function SelectUniqueMatch(matches As IList(Of Object)) As Object
            If matches.Count = 1 Then
                Return matches(0)
            End If

            If matches.Count = 0 Then
                Return Nothing
            End If

            Dim constrainedMatches As New List(Of Object)()

            For Each match As Object In matches
                If IsConstrainedDimension(match) Then
                    constrainedMatches.Add(match)
                End If
            Next

            If constrainedMatches.Count = 1 Then
                Return constrainedMatches(0)
            End If

            Return Nothing
        End Function

        Private Shared Function IsSupportedVariableTableObject(variableObject As Object) As Boolean
            Return TryCast(variableObject, SolidEdgeFramework.variable) IsNot Nothing OrElse
                   TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension) IsNot Nothing
        End Function

        Private Shared Function GetVariableTableObjectTypeName(variableObject As Object) As String
            If TryCast(variableObject, SolidEdgeFramework.variable) IsNot Nothing Then
                Return "Var"
            End If

            If TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension) IsNot Nothing Then
                Return "Dim"
            End If

            Return "Unknown"
        End Function

        Private Shared Function IsConstrainedDimension(variableObject As Object) As Boolean
            Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

            If dimension Is Nothing Then
                Return False
            End If

            Try
                Return dimension.Constraint
            Catch ex As Exception
                Return False
            End Try
        End Function

        Private Shared Sub SetFormula(variableObject As Object, formula As String)
            Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

            If variable IsNot Nothing Then
                variable.Formula = formula
                Return
            End If

            Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

            If dimension IsNot Nothing Then
                dimension.Formula = formula
                Return
            End If

            Throw New InvalidOperationException("Objeto de tabla de variables no soportado.")
        End Sub

        Private Shared Sub SetValue(variableObject As Object, value As Double)
            Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

            If variable IsNot Nothing Then
                variable.Value = value
                Return
            End If

            Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

            If dimension IsNot Nothing Then
                dimension.Value = value
                Return
            End If

            Throw New InvalidOperationException("Objeto de tabla de variables no soportado.")
        End Sub

        Private Shared Function SafeName(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.Name
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.Name
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeVariableTableName(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.VariableTableName
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.VariableTableName
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeDisplayName(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.DisplayName
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.DisplayName
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeSystemName(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.SystemName
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.SystemName
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeExposeName(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.ExposeName
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.ExposeName
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeObjectType(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.Type.ToString()
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.Type.ToString()
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeVariableType(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.VariableType.ToString()
                End If

                Return "N/A"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeIndex(variableObject As Object) As String
            Try
                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.Index.ToString(CultureInfo.InvariantCulture)
                End If

                Return "N/A"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeFormula(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.Formula
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.Formula
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeValue(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.Value.ToString(CultureInfo.InvariantCulture)
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.Value.ToString(CultureInfo.InvariantCulture)
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeValueMm(variableObject As Object) As String
            Dim valueMm As Double

            If Not TryGetDistanceValueMm(variableObject, valueMm) Then
                Return "[NO_DISPONIBLE]"
            End If

            Return valueMm.ToString("0.###", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function SafeValueDeg(variableObject As Object) As String
            Dim valueRad As Double

            If Not TryGetRawValue(variableObject, valueRad) Then
                Return "[NO_DISPONIBLE]"
            End If

            Return (valueRad * 180.0R / Math.PI).ToString("0.###", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function TryGetRawValue(variableObject As Object, ByRef value As Double) As Boolean
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    value = CDbl(variable.Value)
                    Return True
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    value = CDbl(dimension.Value)
                    Return True
                End If

                value = 0.0R
                Return False
            Catch ex As Exception
                value = 0.0R
                Return False
            End Try
        End Function

        Private Shared Function TryGetDistanceValueMm(variableObject As Object, ByRef valueMm As Double) As Boolean
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    valueMm = CDbl(variable.Value) * 1000.0R
                    Return True
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    valueMm = CDbl(dimension.Value) * 1000.0R
                    Return True
                End If

                valueMm = 0.0R
                Return False
            Catch ex As Exception
                valueMm = 0.0R
                Return False
            End Try
        End Function

        Private Shared Function SafeUnits(variableObject As Object) As String
            Try
                Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

                If variable IsNot Nothing Then
                    Return variable.UnitsType.ToString(CultureInfo.InvariantCulture)
                End If

                Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                    TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

                If dimension IsNot Nothing Then
                    Return dimension.UnitsType.ToString(CultureInfo.InvariantCulture)
                End If

                Return "[TIPO_NO_SOPORTADO]"
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeConstraint(variableObject As Object) As String
            Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

            If dimension Is Nothing Then
                Return "N/A"
            End If

            Try
                Return dimension.Constraint.ToString(CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeIsReadOnly(variableObject As Object) As String
            Dim variable As SolidEdgeFramework.variable = TryCast(variableObject, SolidEdgeFramework.variable)

            If variable IsNot Nothing Then
                Try
                    Return variable.IsReadOnly.ToString(CultureInfo.InvariantCulture)
                Catch ex As Exception
                    Return "[ERROR:" & ex.Message & "]"
                End Try
            End If

            Dim dimension As SolidEdgeFrameworkSupport.Dimension =
                TryCast(variableObject, SolidEdgeFrameworkSupport.Dimension)

            If dimension Is Nothing Then
                Return "N/A"
            End If

            Try
                Return dimension.IsReadOnly.ToString(CultureInfo.InvariantCulture)
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function

        Private Shared Function SafeVariableName(variable As SolidEdgeFramework.variable) As String
            Try
                Return variable.Name
            Catch ex As Exception
                Return "[ERROR:" & ex.Message & "]"
            End Try
        End Function
    End Class
End Namespace
