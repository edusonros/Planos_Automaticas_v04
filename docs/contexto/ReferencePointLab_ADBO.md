# ReferencePointLab_ADBO

Este documento resume el contexto del chat del 21/05/2026 sobre el kit de puntos fiables para trabajar con AddDistanceBetweenObjects en Solid Edge Draft.

## Objetivo

Recuperar y aprovechar el laboratorio de puntos específicos para poder crear cotas con:

AddDistanceBetweenObjects(sheet)

usando puntos de proximidad calculados por nosotros sobre geometría de DrawingView.

## Contexto

En conversaciones anteriores se investigó que para acotar geometría procedente de DrawingView no basta con llamar directamente a AddLength(DVLine2d), porque en varios contextos COM devuelve NoInvokableOverload o no es invocable.

La vía más prometedora es usar AddDistanceBetweenObjects sobre la hoja, pasando:

- entidad 1 de geometría DV
- entidad 2 de geometría DV
- punto de proximidad 1
- punto de proximidad 2
- posición exterior de la cota

## Geometría a analizar

El motor debe extraer de cada DrawingView:

- DVLines2d
- DVCircles2d
- DVArcs2d
- DVPoints2d si existen
- bounding box de entidades
- extremos de líneas
- centros de círculos
- puntos medios
- puntos de proximidad seguros

## Kit de puntos fiables

Para líneas DVLine2d:

- punto inicial
- punto final
- punto medio
- punto de proximidad hacia el exterior
- punto proyectado sobre línea si hiciera falta

Para círculos DVCircle2d:

- centro
- punto izquierda
- punto derecha
- punto superior
- punto inferior
- puntos por cuadrantes

Para arcos DVArc2d:

- centro si está disponible
- punto inicial
- punto final
- punto medio aproximado del arco
- extremos de bbox del arco

## Uso esperado en AddDistanceBetweenObjects

Para una cota horizontal total:

- buscar la vertical extrema izquierda
- buscar la vertical extrema derecha
- calcular puntos medios o puntos de proximidad sobre ambas entidades
- colocar la cota fuera del bbox, arriba o abajo

Para una cota vertical total:

- buscar la horizontal inferior
- buscar la horizontal superior
- calcular puntos medios o puntos de proximidad sobre ambas entidades
- colocar la cota fuera del bbox, izquierda o derecha

## Regla importante

No limitarse al ModelMember.

Primero debe intentarse con la geometría global de la DrawingView.

Si no hay pareja dentro de un ModelMember:

no_parallel_pair_in_member
→ expandir búsqueda a geometría global de vista
→ generar par por extremos globales
→ probar AddDistanceBetweenObjects

## Logs obligatorios

El motor debe registrar:

[ADBO][ENTER]
[ADBO][VIEW]
[ADBO][GEOM][LINE]
[ADBO][GEOM][CIRCLE]
[ADBO][GEOM][ARC]
[ADBO][POINTKIT][LINE]
[ADBO][POINTKIT][CIRCLE]
[ADBO][POINTKIT][ARC]
[ADBO][CAND][H_TOTAL]
[ADBO][CAND][V_TOTAL]
[ADBO][CREATE][TRY]
[ADBO][CREATE][OK]
[ADBO][CREATE][FAIL]
[ADBO][VALIDATE]
[ADBO][SUMMARY]

## Prohibiciones temporales

- no usar Drop
- no usar 2D Model
- no depender de GetKeyPoint sobre DV si no está demostrado
- no usar AddLength(DVLine2d) como ruta principal
- no terminar con delta=0 sin haber probado AddDistanceBetweenObjects real

## Objetivo inmediato

Crear primero cotas visibles, aunque inicialmente sean flotantes, para poder depurar después conectividad, formato y posición.

La prioridad es:

1. ver cotas en pantalla
2. registrar con qué entidades y puntos se crearon
3. conservar temporalmente las cotas visibles
4. distinguir entre:
   - connected
   - floating_visible
   - invalid_deleted
