# PROMPT CURSOR — Insertar ejes automáticos en DFT (Fase 1 conservadora)

> Prompt operativo para Cursor Agent. Implementación en `PlanosAutomaticosConrad`.

## Rol y modo de trabajo

Actúa como implementador **conservador** en un proyecto **VB.NET WinForms + Solid Edge COM**.

**NO implementes nada hasta completar el diagnóstico previo obligatorio.** Tras el diagnóstico, continúa con Fase 1 si las firmas SDK mínimas están confirmadas.

## Objetivo

Función identificable en log y comentarios como **`insertar ejes automáticos en DFT`**.

Nombre de código: `InsertarEjesAutomaticosDft` / `DftAutomaticAxesEngine`.

Colocar automáticamente sobre DFT activo o seleccionado:

1. **CenterMarks** en círculos/agujeros visibles (Fase 1).
2. **CenterLines** simetría/ranuras (Fase 2, desactivado por defecto).
3. Estructura para PCD / patrones circulares / arcos concéntricos (futuro).

## Restricciones obligatorias

1. Diagnosticar antes de modificar código.
2. No borrar, mover ni renombrar archivos.
3. No tocar `Form1.Designer.vb` salvo necesidad extrema justificada.
4. No romper vistas, cotas, DXF ni PDF.
5. Cambios mínimos; sin refactorizaciones mezcladas.
6. No inventar métodos SDK; confirmar en HTML.
7. Firmas no confirmadas → `PENDIENTE_SDK`, no usar productivamente.
8. No aplicar en isométricas; no geometría dudosa; no duplicar.
9. Log detallado; compilar al final.

## SDK — consultar HTML antes de usar

Rutas: `docs\SDK_HTML`, `docs\SDK_INDEX`, rutas `C:\CONRAD\...\SDK_HTML`.

HTML clave: `CenterMarks~Add`, `CenterMark~ConnectObject`, `DrawingView~ViewToSheet`, `DVCircles2d`, etc.

## Diagnóstico previo obligatorio

1. Rama Git y `git status --short`.
2. Conexión SE, DraftDocument, Sheets/DrawingViews.
3. Exclusión isométricas, extractores DV2d, ViewToSheet, logs.
4. Archivos a tocar, cambios, riesgos, pruebas.

## Contexto repo (reutilizar)

- COM: `StaComInvoker`, `OleMessageFilter`, `SolidEdgeDraftOpener`.
- DFT UI: `txtDimensionDftPath`, `ResolveDirectDimensioningDftPath()` sin copia.
- Geometría: `DrawingViewGeometryExtractor`, `SdkDrawingViewCoordinateTransform`.
- Multi-hoja: patrón `UnifiedDimensioningEngineV1.EnumerateSheets`.
- CenterLines ref: `DimensioningHolePatternCoreV21.TryCreateAxisLine`.
- Logs: `AppLogger`, `AppendDimensionLog`, log en directorio del DFT.

## Fase 1

- Recorrer hojas y vistas; excluir isométricas.
- `DVCircles2d` → CenterMark solo si círculo claro, sin duplicado.
- SDK confirmado: `Sheet.CenterMarks.Add(x, y, z)` (coords hoja).
- Post-creación: `Range`, `KeyPointCount`, `ConnectObject`, `GetCenterPoint`.
- **No CenterLines** en Fase 1.

## Log

`<directorio_dft>\<nombre>_ejes_automaticos_dft.txt` con secciones `[HEADER]`, `[SETTINGS]`, `[SHEETS]`, `[DRAWINGVIEWS]`, `[GEOMETRY_CIRCLES]`, `[CENTERMARKS_EXISTING]`, `[CENTERMARKS_CREATED]`, `[SUMMARY]`.

## Entregable

Diagnóstico, archivos tocados, SDK confirmado/pendiente, compilación, pruebas, ejemplo de log, riesgos.

## Prioridad

1. CenterMarks claros. 2. No duplicar. 3. Excluir isométricas. 4. Log. 5. CenterLines Fase 2 solo si seguro.
