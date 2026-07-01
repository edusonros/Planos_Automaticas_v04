Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

Namespace Phase1Dimensioning

  ''' <summary>Catálogo de filtros del motor Matriz Fase 1 (validación y eliminación de cotas).</summary>
  Public NotInheritable Class Phase1DimensionFilterCatalog
    Public Class FilterDefinition
      Public Property Code As String
      Public Property Label As String
      Public Property Stage As String
      Public Property Description As String
      Public Property DeletesDimension As Boolean
    End Class

    Private Shared ReadOnly Filters As FilterDefinition() = {
      New FilterDefinition With {
        .Code = "VIEW_SKIP",
        .Label = "Excluir vista isométrica / no acotable",
        .Stage = "Política de vista",
        .Description = "Salta vistas isométricas o marcadas como no dimensionables.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "VIEW_SKIP_AUXILIARY",
        .Label = "Excluir vista auxiliar",
        .Stage = "Política de vista",
        .Description = "Salta vistas auxiliares, de detalle, con muchas líneas inclinadas o duplicadas geométricamente.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "VIEW_SKIP_AUXILIARY_TOTAL",
        .Label = "Sin totales en vista auxiliar",
        .Stage = "Política de vista",
        .Description = "No crea cotas totales H/V en vistas auxiliares o no aptas.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "VIEW_SKIP_NON_PLATE",
        .Label = "Diámetros solo en principal/flat",
        .Stage = "Política de vista",
        .Description = "Omite diámetros en vistas que no son principal ni desarrollo plano.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "SKIP_DUPLICATE",
        .Label = "No repetir cota funcional",
        .Stage = "Pre-creación",
        .Description = "Evita duplicar la misma cota en la misma vista (registro anti-duplicado; puede estar desactivado).",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "SKIP_RADIUS_TOO_LARGE",
        .Label = "Radio demasiado grande",
        .Stage = "Pre-creación",
        .Description = "No crea radios de arco mayores de 20 mm en modelo.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "NO_RECTANGLE",
        .Label = "Sin rectángulo exterior",
        .Stage = "Pre-creación",
        .Description = "No hay envolvente rectangular válida para cotas totales.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "TRANSFORM_FAIL",
        .Label = "Transformación vista→hoja fallida",
        .Stage = "Pre-creación",
        .Description = "No se pudieron transformar anclajes de la cota a coordenadas de hoja.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "AXIS_ANCHOR_INVALID_H",
        .Label = "Anclaje horizontal inválido",
        .Stage = "Pre-creación",
        .Description = "Los puntos de anclaje de la cota total horizontal no son válidos.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "AXIS_ANCHOR_INVALID_V",
        .Label = "Anclaje vertical inválido",
        .Stage = "Pre-creación",
        .Description = "Los puntos de anclaje de la cota total vertical no son válidos.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "CREATE_FAIL",
        .Label = "Fallo al crear cota (SDK)",
        .Stage = "Pre-creación",
        .Description = "Solid Edge no creó la cota (AddLength, AddRadius, etc.).",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "COM_ERROR",
        .Label = "Error COM al crear cota",
        .Stage = "Pre-creación",
        .Description = "Excepción COM durante la creación de la cota.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "DIM_NULL",
        .Label = "Cota o vista nula",
        .Stage = "Gate de aceptación",
        .Description = "Objeto de cota, vista o intento nulo al validar.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "REJECT_RAW_NOT_SHEET",
        .Label = "Coordenadas RAW (no hoja)",
        .Stage = "Gate de aceptación",
        .Description = "La cota tiene rango en coordenadas RAW y no en hoja; se elimina.",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "REJECT_UNSAFE",
        .Label = "Señal insegura de colocación",
        .Stage = "Gate de aceptación",
        .Description = "Modo Raw, no sheet-safe, estado Suspect o notas raw_not_sheet (parciales/diámetros/radios).",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "REJECT_POST_VALIDATION",
        .Label = "Validación post-creación",
        .Stage = "Gate de aceptación",
        .Description = "Cota no conectada, no visible o con rango degenerado; se elimina.",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "REJECT_PROTECTED_ZONE",
        .Label = "Zona protegida (cajetín/márgenes)",
        .Stage = "Gate de aceptación",
        .Description = "La cota intersecta cajetín, revisión o márgenes de formato; se elimina.",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "REJECT_TRACK_ABSURD",
        .Label = "Línea de cota absurda",
        .Stage = "Gate de aceptación",
        .Description = "Distancia de línea de cota desproporcionada respecto al tamaño de pieza (totales/cadenas).",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "REJECT_BELOW_PIECE",
        .Label = "Cota horizontal bajo la pieza",
        .Stage = "Gate de aceptación",
        .Description = "La línea de cota horizontal queda por debajo de la envolvente de la pieza; se elimina.",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "REJECT_RIGHT_OF_PIECE",
        .Label = "Cota vertical a la derecha de la pieza",
        .Stage = "Gate de aceptación",
        .Description = "La línea de cota vertical queda a la derecha de la envolvente (duplicado de columna izquierda); se elimina.",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "VIEW_SKIP_EDGE_PROJECTION",
        .Label = "Omitir vista canto con flat presente",
        .Stage = "Política de vista",
        .Description = "Vista de canto/proyección fina omitida porque el desarrollo plano ya recibe cotas exteriores.",
        .DeletesDimension = False
      },
      New FilterDefinition With {
        .Code = "REJECT_INSIDE_PIECE",
        .Label = "Cota vertical dentro de la pieza",
        .Stage = "Gate de aceptación",
        .Description = "La línea de cota vertical queda dentro de la envolvente; se elimina (debe ir a la izquierda).",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "REJECT_VALUE_DELTA",
        .Label = "Valor incorrecto vs modelo",
        .Stage = "Gate de aceptación",
        .Description = "El valor creado no coincide con el esperado del modelo (tolerancia relativa).",
        .DeletesDimension = True
      },
      New FilterDefinition With {
        .Code = "AXIS_CONFUSION_H_AS_V",
        .Label = "Confusión eje H/V",
        .Stage = "Gate de aceptación",
        .Description = "La cota vertical mide el span horizontal; se elimina.",
        .DeletesDimension = True
      }
    }

    Private Sub New()
    End Sub

    Public Shared Function GetAllFilters() As IReadOnlyList(Of FilterDefinition)
      Return Filters
    End Function

    Public Shared Function TryGetFilter(code As String) As FilterDefinition
      If String.IsNullOrWhiteSpace(code) Then Return Nothing
      Return Filters.FirstOrDefault(Function(f) String.Equals(f.Code, code, StringComparison.OrdinalIgnoreCase))
    End Function

    Public Shared Function GetFilterLabel(code As String) As String
      Dim filterDef = TryGetFilter(code)
      If filterDef IsNot Nothing Then Return filterDef.Label
      Return If(code, "Desconocido")
    End Function

    Public Shared Function GetFilterStage(code As String) As String
      Dim filterDef = TryGetFilter(code)
      Return If(filterDef Is Nothing, "Otro", filterDef.Stage)
    End Function

    Public Shared Sub LogActiveFilterCatalog(logger As AppLogger)
      If logger Is Nothing Then Return
      logger.Log("[PHASE1][FILTERS][START] Catálogo de filtros activos del motor Matriz Fase 1")
      Dim byStage = Filters.GroupBy(Function(f) f.Stage).OrderBy(Function(g) g.Key)
      For Each stageGroup In byStage
        logger.Log("[PHASE1][FILTERS][STAGE] " & stageGroup.Key)
        For Each filterDef In stageGroup
          Dim actionText As String = If(filterDef.DeletesDimension, "ELIMINA cota", "evita crear / salta")
          logger.Log("[PHASE1][FILTERS][RULE] " & filterDef.Code &
                     " | " & filterDef.Label &
                     " | " & actionText &
                     " | " & filterDef.Description)
        Next
      Next
      logger.Log("[PHASE1][FILTERS][END] total=" & Filters.Length.ToString(CultureInfo.InvariantCulture))
    End Sub

    Public Shared Sub LogSkippedByFilter(logger As AppLogger, attempt As Phase1DimensionAttempt)
      If logger Is Nothing OrElse attempt Is Nothing Then Return
      If String.IsNullOrWhiteSpace(attempt.RejectReason) Then Return

      attempt.RemovedByFilter = GetFilterLabel(attempt.RejectReason)
      logger.Log("[PHASE1][FILTER][SKIP] filtro=" & attempt.RejectReason &
                 " | " & attempt.RemovedByFilter &
                 " | view=" & If(attempt.ViewName, "") &
                 " | rule=" & If(attempt.RuleName, "") &
                 If(String.IsNullOrWhiteSpace(attempt.Notes), "", " | notes=" & attempt.Notes))
    End Sub

    Public Shared Sub LogDeletedByFilter(logger As AppLogger,
                                         attempt As Phase1DimensionAttempt,
                                         filterCode As String,
                                         Optional extraDetail As String = Nothing)
      If logger Is Nothing OrElse attempt Is Nothing Then Return

      attempt.RejectReason = filterCode
      attempt.RemovedByFilter = GetFilterLabel(filterCode)
      Dim detail As String = " filtro=" & filterCode &
                             " | " & attempt.RemovedByFilter &
                             " | view=" & If(attempt.ViewName, "") &
                             " | rule=" & If(attempt.RuleName, "") &
                             " | method=" & If(attempt.MethodName, "") &
                             " | value=" & Fmt(attempt.CreatedValue) &
                             " | expected=" & Fmt(attempt.ExpectedModelValue)
      If Not String.IsNullOrWhiteSpace(extraDetail) Then detail &= " | " & extraDetail
      If Not String.IsNullOrWhiteSpace(attempt.Notes) Then detail &= " | notes=" & attempt.Notes
      logger.Warn("[PHASE1][FILTER][DELETE]" & detail)
    End Sub

    Public Shared Sub LogRejectionSummary(logger As AppLogger, attempts As IEnumerable(Of Phase1DimensionAttempt))
      If logger Is Nothing OrElse attempts Is Nothing Then Return

      Dim rejected = attempts.Where(Function(a) a IsNot Nothing AndAlso
                                              ((a.Created AndAlso Not a.Accepted) OrElse
                                               (Not String.IsNullOrWhiteSpace(a.RejectReason) AndAlso Not a.Accepted))).
        ToList()
      If rejected.Count = 0 Then
        logger.Log("[PHASE1][FILTERS][SUMMARY] Sin rechazos registrados.")
        Return
      End If

      logger.Log("[PHASE1][FILTERS][SUMMARY] Rechazos por filtro:")
      For Each grp In rejected.GroupBy(Function(a) If(a.RejectReason, "")).OrderByDescending(Function(g) g.Count())
        Dim code As String = grp.Key
        If String.IsNullOrWhiteSpace(code) Then code = "(sin código)"
        logger.Log("[PHASE1][FILTERS][COUNT] " & code &
                   " | " & GetFilterLabel(code) &
                   " | n=" & grp.Count().ToString(CultureInfo.InvariantCulture) &
                   " | elimina=" & If(TryGetFilter(code)?.DeletesDimension = True, "SI", "NO"))
      Next
    End Sub

    Private Shared Function Fmt(value As Double) As String
      If Double.IsNaN(value) Then Return "NaN"
      Return value.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
  End Class

End Namespace
