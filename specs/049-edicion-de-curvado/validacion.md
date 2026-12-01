# Validación 049 — Edición de curvado

**Fecha:** 01/12/2026 · **Veredicto: spec cumplida, con reservas** (ninguna impide usar las cinco órdenes en BricsCAD V25).

## Resultados
| Comprobación | Resultado |
|---|---|
| `CoreTests` (`C:\MDT25_Ejemplos`, `ITCP_SIN_RED=1`, `ITCP_PRUEBAS25`) | **513 OK y 5 fallos conocidos** (falta `Ejemplo04\topografico.SUP`), ninguna omitida. De partida, 507 y los mismos 5; las 6 nuevas son las de *Curvado 049* |
| Compilación BricsCAD V25 | *Completa* y *Mínima* sin errores (los 5 avisos de *Completa* son anteriores) |
| Núcleo | Compila para net46 y net8.0 |
| `ITPRUEBA049` en BricsCAD V25 | **58 OK, 0 fallos** (`pr049_probe.txt`); `config.xml` sin cambios |
| Pasada en pantalla | Las cinco órdenes, ver abajo |
| AutoCAD | **Sin compilar ni probar** (no hay AutoCAD en este equipo) |

## Requisito por requisito
`N` = prueba del núcleo · `S` = sonda en BricsCAD · `P` = pasada en pantalla.

| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 | N y S: `hoyo.SUP` a 102,5 y 106,25 da 1 y 4 curvas con los vértices de tcpMDT (≤ 1 mm); capa amarilla; polilínea 3D. P: el cuadro enseña mínima 100 y máxima 109; «1 curva dibujada en la cota 102.5» y «4 curvas…» | Cumple |
| RF-2 | P: el cuadro vuelve con la misma cota hasta *Cancelar*; con 115, «Cota no definida en modelo digital». S: no dibuja | Cumple |
| RF-3 | N: orden, corte en un vértice, dos veces, sin cota constante. S: polilínea, línea, 3D, spline y arco; apagadas e inutilizadas fuera. P: dos puntos e intervalo | Cumple |
| RF-4 | N: tres series de §65, empate, tolerancia. S: las mismas rojas que tcpMDT en las dos primeras y solo la de 100 en la tercera. P: las 4 de la primera serie | Cumple |
| RF-5 | S y P: cortadas, marcadas, sin cota constante y capas bloqueadas | Cumple |
| RF-6 | P: *Puntos* y *Referencia*, curva tras curva, Intro termina. Se propone dos puntos la primera vez y después el último método usado (plan, T-7) | Cumple |
| RF-7 | N y S: los vértices de tcpMDT en sus dos ensayos; misma entidad, capa, cota, color y datos extendidos; referencia borrada; cerrada (D-4). P: con la polilínea magenta | Cumple |
| RF-8 | N y S: 3 y 5 como tcpMDT; 2 y 5 deja 1, 2, 5, 6 y 7; punto fuera; contiguos; lado corto en metros (N). P: punto fuera y vértices 2 y 5 | Cumple |
| RF-9 | N y S: los vértices de tcpMDT; arcos, anchos, 3D, 2D antigua y reflejada. P: tramo resaltado, *Siguiente*, *Anterior* con vuelta, Esc | Cumple |
| RF-10 | S: capas elegidas y rótulos; quedan la cota situada, otra capa, un punto y la capa bloqueada. P: capas propuestas `Cv_1m`, `Cv_5m`, `CV-ESPECIAL` | Cumple |
| RF-11 | P: pregunta con las curvas de cada capa, **No** con Intro, «Curvado borrado» y «No hay curvado». S: con el número de rótulos | Cumple |
| RF-12 | N: menú 255 hechas, 62 en parte, 278 pendientes; cinta 225. S: `ITAYUDA`, cinta y menú; vistas previas y cuadros. P: menú sin «(pendiente)» y los cinco botones de la cinta | Cumple |
| RNF-1 | Geometría en `IMTerra.Core\Curves` sin CAD; sin dependencias ni formatos nuevos; sección opcional `EdicionCurvado` en `config.xml` | Cumple |
| RNF-2 | P: un solo `U` deshace cada una de las cinco, también *Modificar* con dos curvas en la misma orden y cotas especiales con dos cotas | Cumple |

**Criterios de finalización:** 1 a 5, cumplidos en el núcleo y en la sonda; 6, sonda y pasada en pantalla de las cinco órdenes.

## Encontrado y corregido durante las pruebas
1. El cuadro de cotas especiales **no admitía cotas negativas** y redondeaba a 2 decimales: ahora, de −100 000 a 100 000 con 3 (nuevo atributo `DecimalPlaces` de los cuadros).
2. En la vista previa de *Borrar curvado* se cortaban la lista de capas y el aviso.
3. El tramo resaltado de *Añadir vértice* era una línea de 1 píxel: ahora lleva grueso.
4. «1 rótulos».
5. La primera sonda dio 7 fallos, de la propia sonda (leía entidades fuera de la transacción, un punto mal calculado y el ancho mirado con `ConstantWidth`); en esa ejecución BricsCAD no se cerró solo y un cuadro apareció cerrado. No se ha repetido en las cuatro ejecuciones siguientes y no se llegó a saber la causa.

## Cambios en código compartido
- `ContourService`: la creación de la curva está aparte (`CreateCurve`). *Curvar* sigue dando las 16 + 4 curvas de tcpMDT (S).
- `ContourLabeler`: buscar y borrar rótulos, separados (`FindTexts`). *Borrar etiquetas* se comprueba en la sonda: rótulos por un lado y cota con marcadores por otro.
- `TempGraphics.AddPolyline`: cota y grueso opcionales.
- `SettingsPanel`: respeta `DecimalPlaces` si la opción lo lleva; el resto no cambia.

## Reservas
1. **AutoCAD** sin compilar ni probar.
2. **Sin oráculo de tcpMDT** (no observado en §65; manda la spec): primeras dos curvas a la misma cota o cortadas dos veces; modificar cerradas, 3D o con arcos; *Anterior* en los extremos; borrar con otras capas.
3. **Diferencias decididas:** por dos puntos (D-1), sentido de *Detectar errores* (D-2); la curva modificada conserva el sentido (tcpMDT la invierte); sin las dos líneas elásticas de tcpMDT al añadir.
4. **Solo en la sonda, no en pantalla:** curvas cerradas, 3D, con arcos o ajustadas; capas bloqueadas o apagadas; borrar rótulos y la pregunta por los textos de otros programas (la sonda le da la respuesta; el mensaje en la línea de órdenes no se ha visto).
5. En el cuadro *Borrar curvado*, la lista de capas es la común de IM-Terra: las marcadas pueden quedar fuera de la parte visible. La vista previa y la confirmación las dicen.
6. **tcpMDT abre las salidas: no aplica** (la 049 no escribe ficheros).

## Datos
`Referencias\Analisis_tcp_MDT\_pruebas\curvado_049\sonda\`: dibujos y guiones de la sonda y de la pantalla, informe, vistas previas, cuadros y copia de `config.xml`.
