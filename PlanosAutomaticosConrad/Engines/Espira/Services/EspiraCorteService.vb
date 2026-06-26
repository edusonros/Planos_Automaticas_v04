Option Strict On

Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports SolidEdgeFramework
Imports SolidEdgePart

Namespace EspiraConrad_Automatizacion.Services
    Public Class EspiraCorteService
        Private Const DEBUG_VARIABLE_AUDIT As Boolean = False
        Private Const CorteTemplatePath As String = "C:\Program Files\Siemens\Solid Edge 2026\Template\Conrad\ESPIRA\Espira_corte.par"

        Private ReadOnly _log As LogService
        Private ReadOnly _variableService As VariableService

        Public Sub New(log As LogService, variableService As VariableService)
            If log Is Nothing Then
                Throw New ArgumentNullException(NameOf(log))
            End If

            If variableService Is Nothing Then
                Throw New ArgumentNullException(NameOf(variableService))
            End If

            _log = log
            _variableService = variableService
        End Sub

        Public Function GenerateCorteParFromTemplate(application As SolidEdgeFramework.Application,
                                                     input As EspiraCalculationInput,
                                                     result As EspiraCalculationResult,
                                                     measuredData As CorteMeasuredData) As String
            If application Is Nothing Then
                Throw New ArgumentNullException(NameOf(application))
            End If

            If input Is Nothing Then
                Throw New ArgumentNullException(NameOf(input))
            End If

            If result Is Nothing Then
                Throw New ArgumentNullException(NameOf(result))
            End If

            If measuredData Is Nothing Then
                Throw New ArgumentNullException(NameOf(measuredData))
            End If

            If Not File.Exists(CorteTemplatePath) Then
                _log.Write("No existe la plantilla: " & CorteTemplatePath, "CORTE", "TEMPLATE", "ERROR")
                Throw New FileNotFoundException("No existe la plantilla de corte.", CorteTemplatePath)
            End If

            _log.Write("Path=" & CorteTemplatePath, "CORTE", "TEMPLATE", "OK")

            If String.IsNullOrWhiteSpace(input.CarpetaSalida) OrElse Not Directory.Exists(input.CarpetaSalida) Then
                _log.Write("No existe la carpeta: " & input.CarpetaSalida, "CORTE", "OUTPUT_FOLDER", "ERROR")
                Throw New DirectoryNotFoundException("No existe la carpeta de salida: " & input.CarpetaSalida)
            End If

            _log.Write("Path=" & input.CarpetaSalida, "CORTE", "OUTPUT_FOLDER", "OK")

            Dim outputPath As String = BuildCorteParPath(input)
            EnsureOutputFileAvailable(outputPath)

            Try
                _log.Write("Template=" & CorteTemplatePath, "CORTE", "CREATE", "TRY")

                Dim documents As SolidEdgeFramework.Documents = application.Documents
                Dim corteDocument As SolidEdgeFramework.SolidEdgeDocument =
                    CType(documents.Open(CorteTemplatePath), SolidEdgeFramework.SolidEdgeDocument)

                application.DoIdle()
                _log.Write("Template abierto", "CORTE", "CREATE", "OK")

                If DEBUG_VARIABLE_AUDIT Then
                    _variableService.DumpCorteVariables(corteDocument, _log)
                    _variableService.DumpCorteLockedDimensions(corteDocument, _log)
                End If

                ApplyCorteVariables(corteDocument, input, result, measuredData)
                UpdateCorteModel(corteDocument, application)
                VerifyCorteVariables(corteDocument, input, result, measuredData)

                _log.Write("Path=" & outputPath, "CORTE", "SAVEAS", "TRY")
                corteDocument.SaveAs(outputPath)
                application.DoIdle()
                _log.Write("Path=" & outputPath, "CORTE", "SAVEAS", "OK")

                If File.Exists(outputPath) Then
                    _log.Write("Existe archivo generado: " & outputPath, "CORTE", "VERIFY", "OK")
                Else
                    _log.Write("No existe archivo generado: " & outputPath, "CORTE", "VERIFY", "ERROR")
                    Throw New FileNotFoundException("No se genero el archivo de corte.", outputPath)
                End If

                Return outputPath
            Catch ex As COMException
                _log.WriteComError("CORTE", "GENERATE", ex)
                Throw
            Catch ex As Exception
                _log.WriteError("CORTE", "GENERATE", ex)
                Throw
            End Try
        End Function

        Private Sub ApplyCorteVariables(corteDocument As SolidEdgeFramework.SolidEdgeDocument,
                                        input As EspiraCalculationInput,
                                        result As EspiraCalculationResult,
                                        measuredData As CorteMeasuredData)
            SetRequiredDistance(corteDocument,
                                "DiametroInteriorAbertura",
                                "V664",
                                measuredData.InnerHoleDiameterMm)

            SetRequiredDistance(corteDocument,
                                "AnchoRadialCorte",
                                "V1140",
                                result.AnchoRadialMm)

            SetRequiredAngle(corteDocument,
                             "MediaAbertura",
                             "V860",
                             measuredData.OpeningAngleHalfDeg,
                             measuredData.OpeningAngleHalfRad)

            SetRequiredDistance(corteDocument,
                                "EspesorExtrusion",
                                "ExtrudedProtrusion_1_FiniteDepth",
                                input.EspesorChapaMm)

            SetRequiredDistance(corteDocument,
                                "BlankThickness",
                                "Blank_3_Blank_Thickness",
                                input.EspesorChapaMm)
        End Sub

        Private Sub SetRequiredDistance(corteDocument As SolidEdgeFramework.SolidEdgeDocument,
                                        logicalName As String,
                                        variableName As String,
                                        valueMm As Double)
            Dim variableObject As Object =
                FindRequiredCorteVariable(corteDocument, logicalName, variableName)

            _log.Write(variableName & "=" & FormatNumber(valueMm) & " mm",
                       "CORTE", "VAR", "SET", "TRY")

            If Not _variableService.TrySetCorteDistanceFormulaVerified(variableObject, logicalName, valueMm, _log) Then
                Throw New InvalidOperationException("No se pudo asignar " & logicalName & " en " & variableName & ".")
            End If

            _log.Write(variableName & "=" & FormatNumber(valueMm) & " mm",
                       "CORTE", "VAR", "SET", "OK")
        End Sub

        Private Sub SetRequiredAngle(corteDocument As SolidEdgeFramework.SolidEdgeDocument,
                                     logicalName As String,
                                     variableName As String,
                                     valueDeg As Double,
                                     valueRad As Double)
            Dim variableObject As Object =
                FindRequiredCorteVariable(corteDocument, logicalName, variableName)

            Dim degFormula As String = valueDeg.ToString("0.###", CultureInfo.InvariantCulture) & " deg"

            _log.Write(variableName & "=" & FormatNumber(valueDeg) & " deg",
                       "CORTE", "VAR", "SET", "TRY")

            If _variableService.TrySetCorteAngleFormulaVerified(variableObject, logicalName, valueDeg, degFormula, _log) Then
                _log.Write(variableName & "=" & FormatNumber(valueDeg) & " deg",
                           "CORTE", "VAR", "SET", "OK")
                Return
            End If

            Dim degreeSymbolFormula As String =
                valueDeg.ToString("0.###", CultureInfo.InvariantCulture) & " " & ChrW(176)

            If _variableService.TrySetCorteAngleFormulaVerified(variableObject, logicalName, valueDeg, degreeSymbolFormula, _log) Then
                _log.Write(variableName & "=" & FormatNumber(valueDeg) & " deg",
                           "CORTE", "VAR", "SET", "OK")
                Return
            End If

            If _variableService.TrySetCorteAngleRawValueVerified(variableObject, logicalName, valueDeg, valueRad, _log) Then
                _log.Write(variableName & "=" & FormatNumber(valueDeg) & " deg",
                           "CORTE", "VAR", "SET", "OK")
                Return
            End If

            Throw New InvalidOperationException("No se pudo asignar " & logicalName & " en " & variableName & ".")
        End Sub

        Private Function FindRequiredCorteVariable(corteDocument As SolidEdgeFramework.SolidEdgeDocument,
                                                   logicalName As String,
                                                   variableName As String) As Object
            Dim variableObject As Object =
                _variableService.FindVariableByPossibleNames(corteDocument,
                                                             logicalName,
                                                             New String() {variableName},
                                                             _log)

            If variableObject Is Nothing Then
                Throw New InvalidOperationException("Variable obligatoria no encontrada en Espira_corte.par: " & variableName)
            End If

            Return variableObject
        End Function

        Private Sub UpdateCorteModel(corteDocument As SolidEdgeFramework.SolidEdgeDocument,
                                     application As SolidEdgeFramework.Application)
            _log.Write("Actualizando modelo de corte", "CORTE", "UPDATE", "TRY")

            Try
                Dim partDocument As SolidEdgePart.PartDocument =
                    TryCast(corteDocument, SolidEdgePart.PartDocument)

                If partDocument IsNot Nothing Then
                    partDocument.UpdateOnFileSave = True
                End If

                application.DoIdle()
                _log.Write("Modelo de corte actualizado", "CORTE", "UPDATE", "OK")
            Catch ex As Exception
                _log.Write("Message=" & ex.Message, "CORTE", "UPDATE", "ERROR")
                Throw
            End Try
        End Sub

        Private Sub VerifyCorteVariables(corteDocument As SolidEdgeFramework.SolidEdgeDocument,
                                         input As EspiraCalculationInput,
                                         result As EspiraCalculationResult,
                                         measuredData As CorteMeasuredData)
            Dim v664 As Object = FindRequiredCorteVariable(corteDocument, "DiametroInteriorAbertura", "V664")
            Dim v1140 As Object = FindRequiredCorteVariable(corteDocument, "AnchoRadialCorte", "V1140")
            Dim v860 As Object = FindRequiredCorteVariable(corteDocument, "MediaAbertura", "V860")
            Dim espesorExtrusion As Object = FindRequiredCorteVariable(corteDocument, "EspesorExtrusion", "ExtrudedProtrusion_1_FiniteDepth")
            Dim blankThickness As Object = FindRequiredCorteVariable(corteDocument, "BlankThickness", "Blank_3_Blank_Thickness")

            VerifyDistance("V664_INNER_DIAM", "V664", v664, measuredData.InnerHoleDiameterMm)
            VerifyDistance("V1140_RADIAL_WIDTH", "V1140", v1140, result.AnchoRadialMm)
            VerifyAngle("V860", v860, measuredData.OpeningAngleHalfDeg)
            VerifyDistance("THICKNESS_EXTRUSION", espesorExtrusion, input.EspesorChapaMm)
            VerifyDistance("BLANK_THICKNESS", blankThickness, input.EspesorChapaMm)

            Dim v860Deg As Double

            If _variableService.TryGetValueDeg(v860, v860Deg) Then
                Dim totalOpeningDeg As Double = v860Deg * 2.0R
                Dim angleDiffDeg As Double = Math.Abs(totalOpeningDeg - measuredData.OpeningAngleTotalDeg)

                If angleDiffDeg <= 0.01R Then
                    _log.Write("V860Deg=" & FormatNumber(v860Deg) &
                               " TotalDeg=" & FormatNumber(totalOpeningDeg),
                               "CORTE", "VERIFY", "ANGLE", "OK")
                Else
                    _log.Write("V860Deg=" & FormatNumber(v860Deg) &
                               " TotalDeg=" & FormatNumber(totalOpeningDeg) &
                               " ExpectedTotalDeg=" & FormatNumber(measuredData.OpeningAngleTotalDeg),
                               "CORTE", "VERIFY", "ANGLE", "ERROR")
                End If
            End If

            AuditEspesor(corteDocument, input.EspesorChapaMm)
        End Sub

        Private Function VerifyDistance(label As String,
                                        variableObject As Object,
                                        expectedMm As Double) As Double
            Return VerifyDistance(label, label, variableObject, expectedMm)
        End Function

        Private Function VerifyDistance(label As String,
                                        variableName As String,
                                        variableObject As Object,
                                        expectedMm As Double) As Double
            Dim currentMm As Double

            If Not _variableService.TryGetValueMm(variableObject, currentMm) Then
                _log.Write("ExpectedMm=" & FormatNumber(expectedMm) &
                           " CurrentMm=[NO_DISPONIBLE] DiffMm=[NO_DISPONIBLE]",
                           "CORTE", "VERIFY", label)
                Return 0.0R
            End If

            Dim diffMm As Double = Math.Abs(currentMm - expectedMm)
            _log.Write(variableName & "=" & FormatNumber(currentMm) &
                       " ExpectedMm=" & FormatNumber(expectedMm) &
                       " CurrentMm=" & FormatNumber(currentMm) &
                       " DiffMm=" & FormatNumber(diffMm),
                       "CORTE", "VERIFY", label)

            If diffMm <= 0.01R Then
                _log.Write(variableName & "=" & FormatNumber(currentMm),
                           "CORTE", "VERIFY", label, "OK")
            Else
                _log.Write("ExpectedMm=" & FormatNumber(expectedMm) &
                           " CurrentMm=" & FormatNumber(currentMm),
                           "CORTE", "VERIFY", label, "ERROR")
            End If

            Return currentMm
        End Function

        Private Sub VerifyAngle(label As String,
                                variableObject As Object,
                                expectedDeg As Double)
            Dim currentDeg As Double

            If Not _variableService.TryGetValueDeg(variableObject, currentDeg) Then
                _log.Write("ExpectedDeg=" & FormatNumber(expectedDeg) &
                           " CurrentDeg=[NO_DISPONIBLE] DiffDeg=[NO_DISPONIBLE]",
                           "CORTE", "VERIFY", label)
                Return
            End If

            Dim diffDeg As Double = Math.Abs(currentDeg - expectedDeg)
            _log.Write("ExpectedDeg=" & FormatNumber(expectedDeg) &
                       " CurrentDeg=" & FormatNumber(currentDeg) &
                       " DiffDeg=" & FormatNumber(diffDeg),
                       "CORTE", "VERIFY", label)
        End Sub

        Private Sub AuditEspesor(corteDocument As SolidEdgeFramework.SolidEdgeDocument,
                                 expectedMm As Double)
            Dim espesor As Object =
                _variableService.FindVariableByPossibleNames(corteDocument,
                                                             "Espesor",
                                                             New String() {"Espesor"},
                                                             _log)

            If espesor Is Nothing Then
                _log.Write("CurrentMm=[NO_ENCONTRADO]", "CORTE", "ESPESOR", "AUDIT")
                Return
            End If

            Dim currentMm As Double

            If Not _variableService.TryGetValueMm(espesor, currentMm) Then
                _log.Write("CurrentMm=[NO_DISPONIBLE]", "CORTE", "ESPESOR", "AUDIT")
                Return
            End If

            _log.Write("CurrentMm=" & FormatNumber(currentMm), "CORTE", "ESPESOR", "AUDIT")

            If Math.Abs(currentMm - expectedMm) <= 0.01R Then
                _log.Write("Espesor=" & FormatNumber(currentMm) & " mm", "CORTE", "ESPESOR", "AUDIT", "OK")
            Else
                _log.Write("Espesor sigue en " & FormatNumber(currentMm) &
                           " mm; variable probablemente readonly o derivada",
                           "CORTE", "ESPESOR", "AUDIT", "WARN")
            End If
        End Sub

        Private Sub EnsureOutputFileAvailable(outputPath As String)
            If Not File.Exists(outputPath) Then
                Return
            End If

            Try
                File.Delete(outputPath)
                _log.Write("Path=" & outputPath, "SAVEAS", "DELETE_EXISTING", "OK")
            Catch ex As IOException
                _log.Write("Path=" & outputPath & " Mensaje=" & ex.Message,
                           "SAVEAS", "DELETE_EXISTING", "LOCKED")
                Throw
            Catch ex As UnauthorizedAccessException
                _log.Write("Path=" & outputPath & " Mensaje=" & ex.Message,
                           "SAVEAS", "DELETE_EXISTING", "DENIED")
                Throw
            End Try
        End Sub

        Private Shared Function BuildCorteParPath(input As EspiraCalculationInput) As String
            Dim safePedido As String = SanitizeFileName(input.NumeroPedido)
            Return IO.Path.Combine(input.CarpetaSalida, safePedido & "_espira_corte.par")
        End Function

        Private Shared Function SanitizeFileName(value As String) As String
            Dim invalidChars As Char() = IO.Path.GetInvalidFileNameChars()
            Dim result As String = If(value, String.Empty).Trim()

            For Each invalidChar As Char In invalidChars
                result = result.Replace(invalidChar, "_"c)
            Next

            If result.Length = 0 Then
                Return "sin_pedido"
            End If

            Return result
        End Function

        Private Shared Function FormatNumber(value As Double) As String
            Return value.ToString("0.###", CultureInfo.InvariantCulture)
        End Function
    End Class
End Namespace
