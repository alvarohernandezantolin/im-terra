# Validación 055 — Puntos ▸ Códigos y resto

**Fecha:** 04/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado»)

## Cómo se ha comprobado
- **Núcleo:** 7 pruebas «Puntos 055» en `CoreTests` con los volcados de tcpMDT de §71 (`r0`-`r6`, `r7_coddif.txt`, `r8_comparacion.txt`, `Demo1.pun`, `Demo1_mod.pun` y la copia de la BDC en `_pruebas\puntos_055\`). Suite completa: **569 OK** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); después solo cambiaron ficheros del CAD (vistas previas y el ajuste de *Rotular*), comprobados con la sonda.
- **CAD (sonda):** `ITPRUEBA055` en BricsCAD V25 minimizado (04/12/2026, con permiso de Samuel): **todo correcto** en las cuatro pasadas; `config.xml` y la copia de la BDC sin cambios; capturas `pr055_*.png` revisadas.
- **Pantalla (BricsCAD V25, 04/12/2026, con permiso de Samuel: «Ya puedes»; la primera apertura coincidió con la licencia en red ocupada y se repitió):** copia de `Solera.dwg` con `Demo1.pun` (`_pruebas\puntos_055\pantalla\`): las seis órdenes con sus cuadros, ventanas y mensajes, un `U` y `REDO` tras *Clasificar* y *Rotular*, y la nube `.laz` de `Ejemplo07` insertada de verdad. Copia cerrada sin guardar y `config.xml` restaurado.
- Compila para BricsCAD V25 (*Completa*) e instalada (0 errores). **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 clasificar | Cumplido | Núcleo: los 101 puntos de `r0` → niveles de `r1` (64 cambios), los casos de `r2`/`r3` (10) y de `r4` (6), iguales que tcpMDT salvo « BT» (se quitan los espacios: no se copia el fallo). Comodines, sufijos, mayúsculas y «el primer componente que está en la BDC» |
| RF-2 códigos por polilíneas | Cumplido | Núcleo y sonda: *Sustituir* 0,1 → 110 y 111 como `r5`; *Añadir* 0,5 → 109 «LBD, PR_VERTICES» como `r6`, sin repetir en 110 y 111 (D-3); un punto a mitad de tramo no recibe código; tolerancia 0 rechazada |
| RF-3 códigos diferentes | Cumplido | Las 19 filas de `r7_coddif.txt` con los mismos números y Sí/No (sin dígitos iniciales, orden alfabético) |
| RF-4 escritura de BDC | Cumplido | Añade al final sin reescribir (los bytes de antes iguales), con la codificación del fichero, sin duplicar; filas de 13 columnas que `BdcFile` vuelve a leer; nunca en `Program Files` ni en carpetas de Aplitop |
| RF-5 comparación | Cumplido | `Demo1.pun` frente a `Demo1_mod.pun`: dZ 0,100, dX 0,100 con azimut 100 g, dZ −0,130 como `r8`; el 8 «solo en el primero», el 200 «solo en el segundo» (D-6) |
| RF-6 reparto | Cumplido | 101 filas en 2 tablas de 51 |
| RF-7 `ITPUNCLASIFICAR` | Cumplido | Pantalla: dice la BDC que usa (la de tcpMDT, 19 códigos); cuadro con vista previa; selección común; «68 puntos clasificados. 33 puntos con códigos que no están en la BDC (sin cambiar).» (64 como tcpMDT más 4 de nivel 1 que aquí partían de 0); «Undo: (ITPUNCLASIFICAR)» y `REDO` |
| RF-8 `ITPUNCODPOL` | Cumplido | Pantalla: cuadro con vista previa, tolerancia 0,1, «Seleccione polilíneas» (con `L`), «2 códigos asignados.»; la sonda lee también una polilínea 3D; hipervínculo e incertidumbres conservados |
| RF-9 `ITPUNCODDIF` | Cumplido | Pantalla: «14 códigos distintos; 8 no están en la BDC (MDT.BDC)»; *Añadir todos a BDC* pregunta, propone `%APPDATA%\IMTerra\Codigos.BDC` (se guardó en la carpeta de la prueba), crea la copia de la BDC de tcpMDT + 8 códigos (27 filas), la deja configurada y la ventana pasa a «0 no están»; **la BDC de tcpMDT no cambia** (mismo hash) |
| RF-10 `ITPUNROTULAR` | Cumplido con corrección | Pantalla: selección, cuadro «Tabla de puntos», origen; dos tablas del CAD con título y cabecera, la segunda desde el 62, en `TOPO-ROTULOS`; un `U` la quita. **Defecto visto y corregido:** *Líneas* salía a 0 (el cuadro trabaja con una copia por XML y perdía el número de puntos); la sonda lo comprueba ahora, pero **el cuadro corregido no se ha vuelto a ver en pantalla** |
| RF-11 `ITPUNCOMPARAR` | Cumplido | Pantalla: formato, «Primer/Segundo fichero de puntos», ventana de 102 filas con los números rellenos, «Solo en el primero» en el 8 y el resumen «100 emparejados por nombre; 1 solo en el primero; 1 solo en el segundo. Mayor distancia: 0.130 (punto 10).» |
| RF-12 `ITPUNNUBE` | Cumplido | Pantalla: filtro «Nubes de puntos (*.e57, *.las, *.laz, …)»; `-POINTCLOUDATTACH` toma el fichero y pregunta nombre, unidades, inserción, giro y escala (se aceptan con Intro); «Ready indexing data … (02 s)», la nube aparece en color en la capa `PointCloud` y **BricsCAD sigue respondiendo** (en el Paso 0 con tcpMDT se colgó) |
| RF-13 comunes | Cumplido | Un solo `U` (visto en *Clasificar* y *Rotular*; *Asignar Códigos* usa la misma transacción de `PointEditService.Apply`); menú *Puntos* sin pendientes ni «en parte» (289 / 55 / 251); cinta 31 botones en *Edición de puntos* (261) con iconos de Font-GIS; `ITAYUDA` y README |
| RNF-1 núcleo | Cumplido | `CodeLevels`, `CodeFromPolylines`, `DistinctCodes`, `BdcWriter`, `PointFileCompare` en `IMTerra.Core`; secciones opcionales de configuración; `INGEMISUR_TCP` sin cambios |
| RNF-2 BDC de tcpMDT | Cumplido | Ni la sonda ni la pasada en pantalla la cambian (hash); escribir en una carpeta de instalación se rechaza |
| RNF-3 rendimiento | Cumplido | 10 000 puntos en clasificar, asignar (100 × 100 vértices) y listar ≤ 2 s; comparar 100 000 ≤ 2 s |

## Diferencias declaradas con tcpMDT (decisiones aprobadas)
1. *Clasificar*: los puntos sin fila en la BDC se dejan como están por defecto (tcpMDT les pone el 1; opción) (D-1); usa la selección común (D-2); un código con un espacio delante se reconoce.
2. *Añadir* no repite un código que el punto ya tiene (D-3).
3. *Añadir a BDC* nunca escribe en la BDC de tcpMDT: crea una propia como copia más los nuevos (D-4 tras P-2).
4. *Rotular* sin tabla del CAD usa los textos y líneas de `ITPUNLIST` (con título y una línea por fila) (P-1).
5. *Comparación* sin los defectos de tcpMDT (números vacíos, parejas falsas, sin los del segundo) (D-6); `ITPUNCOMP` sigue para la superficie.

## Incidencias corregidas
- Vistas previas: cabeceras pisadas en *Rotular*, etiquetas sobre la línea en *Asignar Códigos*, «dX» tapada en *Comparar* (capturas de la sonda).
- *Rotular*: *Líneas* a 0 y sin el número de puntos en el cuadro (pasada en pantalla).

## Lo que no queda verificado
- El cuadro de *Rotular* corregido, en pantalla (sí en la sonda).
- *Rotular* sin tabla del CAD y *Guardar texto/CSV* en pantalla (sí en la sonda o reutilizan `ITPUNLIST`); *Añadir a BDC* con una fila elegida (sí *Añadir todos*).
- Qué valores pone tcpMDT a una fila nueva de la BDC (no se pudo pulsar en el Paso 0; los de IM-Terra son los propuestos en D-4).
- Por qué se colgó BricsCAD con tcpMDT al insertar la nube (con IM-Terra no se colgó).
- **AutoCAD**: no se puede compilar aquí; su `PointCloudHost` (solo RCP/RCS) queda sin probar.
