Option Strict On

Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports SolidEdgeFramework

Namespace EspiraConrad_Automatizacion.Services
    Public Class EspiraModelService
        Private Const DEBUG_VARIABLE_AUDIT As Boolean = False
        Private Const TemplateEspesorMm As Double = 10.0R
        Private Const TemplateDiametroExteriorMm As Double = 1180.0R
        Private Const TemplateDiametroInteriorMm As Double = 168.3R
        Private Const TemplatePasoBocetoMm As Double = 600.0R
        Private Const ProtrusionPitchVariableName As String = "ProtrusiónHelicoidal_1_Paso"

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

        Public Function CreateEspiraParFromTemplate(application As SolidEdgeFramework.Application,
                                                    templatePath As String,
                                                    outputPath As String,
                                                    input As EspiraCalculationInput) As SolidEdgeFramework.SolidEdgeDocument
            If application Is Nothing Then
                Throw New ArgumentNullException(NameOf(application))
            End If

            If input Is Nothing Then
                Throw New ArgumentNullException(NameOf(input))
            End If

            If String.IsNullOrWhiteSpace(templatePath) Then
                Throw New ArgumentException("La ruta de la plantilla PAR es obligatoria.", NameOf(templatePath))
            End If

            If Not File.Exists(templatePath) Then
                Throw New FileNotFoundException("No se encontro la plantilla PAR.", templatePath)
            End If

            If String.IsNullOrWhiteSpace(outputPath) Then
                Throw New ArgumentException("La ruta de salida PAR es obligatoria.", NameOf(outputPath))
            End If

            EnsureOutputDirectory(outputPath)

            Try
                _log.Write("Template=" & templatePath, "PAR", "CREATE", "TRY")

                Dim documents As SolidEdgeFramework.Documents = application.Documents
                Dim partDocument As SolidEdgeFramework.SolidEdgeDocument =
                    CType(documents.Open(templatePath), SolidEdgeFramework.SolidEdgeDocument)

                application.DoIdle()
                _log.Write("Template abierto", "PAR", "CREATE", "OK")

                If DEBUG_VARIABLE_AUDIT Then
                    _variableService.DumpLockedDimensions(partDocument, _log)
                End If

                SetDistanceByVariableTableNameOrTemplateValue(partDocument, "Espesor_", TemplateEspesorMm, input.EspesorChapaMm)
                SetDistanceByVariableTableNameOrTemplateValue(partDocument, "Diametro_exterior", TemplateDiametroExteriorMm, input.DiametroExteriorMm)
                SetDistanceByPossibleVariableTableNamesOrTemplateValue(partDocument,
                                                                       "Diametro_interior",
                                                                       New String() {"Diámetro_interior", "Diametro_interior"},
                                                                       TemplateDiametroInteriorMm,
                                                                       input.DiametroInteriorMm)
                SetDistanceByVariableTableNameOrTemplateValue(partDocument, "Paso_boceto", TemplatePasoBocetoMm, input.PasoMm)
                SetProtrusionPitch(partDocument, input.PasoMm)

                _log.Write("Path=" & outputPath, "PAR", "SAVEAS", "TRY")
                partDocument.SaveAs(outputPath)
                application.DoIdle()
                _log.Write("Path=" & outputPath, "PAR", "SAVEAS", "OK")

                Return partDocument
            Catch ex As COMException
                _log.WriteComError("PAR", "CREATE_OR_SAVEAS", ex)
                Throw
            Catch ex As Exception
                _log.WriteError("PAR", "CREATE_OR_SAVEAS", ex)
                Throw
            End Try
        End Function

        Private Sub SetDistanceByVariableTableNameOrTemplateValue(partDocument As SolidEdgeFramework.SolidEdgeDocument,
                                                                  logicalName As String,
                                                                  templateValueMm As Double,
                                                                  newValueMm As Double)
            Dim variableObject As Object = _variableService.FindVariableByName(partDocument, logicalName, _log)

            If variableObject Is Nothing AndAlso DEBUG_VARIABLE_AUDIT Then
                _log.Write("LogicalName=" & logicalName &
                           " Motivo=No encontrado por nombres documentados; se intenta por valor de plantilla",
                           "VARS", "FIND", "FALLBACK_VALUE")

                variableObject =
                    _variableService.FindLockedDimensionByCurrentValueMm(partDocument, logicalName, templateValueMm, _log)
            End If

            If variableObject Is Nothing Then
                Throw New InvalidOperationException("Cota de candado no encontrada: " &
                                                    logicalName &
                                                    " con valor de plantilla " &
                                                    templateValueMm.ToString(CultureInfo.InvariantCulture) &
                                                    " mm")
            End If

            _log.Write(logicalName & "=" & FormatNumber(newValueMm) & " mm",
                       "PAR", "VAR", "SET", "TRY")
            _variableService.SetDistanceObjectMm(variableObject, logicalName, newValueMm, _log)
            _log.Write(logicalName & "=" & FormatNumber(newValueMm) & " mm",
                       "PAR", "VAR", "SET", "OK")
        End Sub

        Private Sub SetDistanceByPossibleVariableTableNamesOrTemplateValue(partDocument As SolidEdgeFramework.SolidEdgeDocument,
                                                                           logicalName As String,
                                                                           possibleNames As IEnumerable(Of String),
                                                                           templateValueMm As Double,
                                                                           newValueMm As Double)
            Dim variableObject As Object = Nothing

            For Each possibleName As String In possibleNames
                variableObject = _variableService.FindVariableByName(partDocument, possibleName, _log)

                If variableObject IsNot Nothing Then
                    _log.Write("LogicalName=" & logicalName &
                               " SelectedName=" & possibleName,
                               "VARS", "FIND", "SELECTED_NAME")
                    Exit For
                End If
            Next

            If variableObject Is Nothing AndAlso DEBUG_VARIABLE_AUDIT Then
                _log.Write("LogicalName=" & logicalName &
                           " Motivo=No encontrado por nombres documentados; se intenta por valor de plantilla",
                           "VARS", "FIND", "FALLBACK_VALUE")

                variableObject =
                    _variableService.FindLockedDimensionByCurrentValueMm(partDocument, logicalName, templateValueMm, _log)
            End If

            If variableObject Is Nothing Then
                Throw New InvalidOperationException("Cota de candado no encontrada: " &
                                                    logicalName &
                                                    " con valor de plantilla " &
                                                    templateValueMm.ToString(CultureInfo.InvariantCulture) &
                                                    " mm")
            End If

            _log.Write(logicalName & "=" & FormatNumber(newValueMm) & " mm",
                       "PAR", "VAR", "SET", "TRY")
            _variableService.SetDistanceObjectMm(variableObject, logicalName, newValueMm, _log)
            _log.Write(logicalName & "=" & FormatNumber(newValueMm) & " mm",
                       "PAR", "VAR", "SET", "OK")
        End Sub

        Private Sub SetProtrusionPitch(partDocument As SolidEdgeFramework.SolidEdgeDocument,
                                       pasoMm As Double)
            Dim protrusionPitch As Object =
                _variableService.FindVariableByName(partDocument, ProtrusionPitchVariableName, _log)

            If protrusionPitch Is Nothing AndAlso DEBUG_VARIABLE_AUDIT Then
                _log.Write("Name=" & ProtrusionPitchVariableName &
                           " Motivo=No encontrado por nombre exacto; se intenta busqueda por paso/protrusion",
                           "VARS", "PROTRUSION_PITCH", "FALLBACK")

                protrusionPitch = _variableService.FindProtrusionPitchVariable(partDocument, _log)
            End If

            If protrusionPitch Is Nothing Then
                Throw New InvalidOperationException("Parametro de paso de protrusion no encontrado. Revisa el log [VARS][PROTRUSION_PITCH][CANDIDATE] y nombra esa variable en la tabla.")
            End If

            _log.Write(ProtrusionPitchVariableName & "=" & FormatNumber(pasoMm) & " mm",
                       "PAR", "VAR", "SET", "TRY")
            _variableService.SetDistanceObjectMm(protrusionPitch,
                                                 "Paso_protrusion",
                                                 pasoMm,
                                                 _log)
            _log.Write(ProtrusionPitchVariableName & "=" & FormatNumber(pasoMm) & " mm",
                       "PAR", "VAR", "SET", "OK")
        End Sub

        Private Shared Sub EnsureOutputDirectory(path As String)
            Dim directoryPath As String = IO.Path.GetDirectoryName(path)

            If Not String.IsNullOrWhiteSpace(directoryPath) Then
                Directory.CreateDirectory(directoryPath)
            End If
        End Sub

        Private Shared Function FormatNumber(value As Double) As String
            Return value.ToString("0.###", CultureInfo.InvariantCulture)
        End Function
    End Class
End Namespace
