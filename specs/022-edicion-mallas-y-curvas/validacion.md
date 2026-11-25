# Validación de la spec 022

# Validación — Spec 022a: Edición de mallas

**Fecha:** 21/11/2026 · **Spec:** [`spec.md`](spec.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `3779194` y `fc856f6` más la documentación)
**Veredicto: spec cumplida con reservas** (AutoCAD sin probar; varios algoritmos de diseño propio; solo un comando recorrido con su cuadro en vivo).

## Resultados de las pruebas
- `CoreTests`: **211 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno es nuevo). Las 16 pruebas `Mallas: …` pasan; el núcleo compila en net46 y net8.0.
- Proyecto de **BricsCAD V25** (etapas Completa y Mínima): 0 errores y 0 avisos. El de AutoCAD no se pudo compilar aquí (sin sus DLL).
- BricsCAD V25.2 Pro: `ITPRUEBAMALLAS` (las operaciones sin diálogos) y `ITMALSUAVIZAR` hasta su cuadro con vista previa. Detalle en `docs/pruebas-bricscad.md`.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Crear desde superficie, contorno y extrapolar | `TestGridFromSurfaceOracle`: `prueba_puntos.SUP` a 5 m = **224 de 224 nodos de tcpMDT**, misma extensión (dif. ≤ 10⁻³); sintéticas de contorno y extrapolar (este último de diseño propio) |
| RF-2 | Crear desde puntos y curvas | `TestGridFromPoints`: un plano dado por puntos da el plano; el límite de interpolación quita nodos; la cima de un cono por curvas ≈ 10. **Diseño propio** (Delaunay muestreado en los nodos) |
| RF-3 | Leer malla de caras 3D | `TestGridFromFaces`: 3 × 3 nodos, hueco por una cara que falta, errores por cuadrados desiguales y cotas no compartidas |
| RF-4 | Suavizar | `TestGridSmoothOracle`: **4 oráculos de tcpMDT iguales** (impulso radio 1 y 2, celda de 2 m, malla variada con bordes) a ≤ 10⁻⁵; conserva la masa; informe de nodos modificados; contorno (diseño propio); 363 852 nodos en ≤ 5 s |
| RF-5 | Eliminar picos | `TestGridDespikeOracle`: **`out_picos_r1_i1_t5` y `r2_i1_t5` iguales**, el grupo de 2 × 2 intacto, tolerancia por defecto 1,035. **Los valores por defecto de tcpMDT (radio 4, 4 iteraciones) no se reproducen** (no modificaron nada) |
| RF-6 | Rellenar huecos | `TestGridFillHolesOracle`: **10 nodos rellenados y el hueco abierto intacto**, dif. máx. **0,117 m** (≤ 0,15) con la ponderación 1/d² (de diseño propio) |
| RF-7 | Filtrar | Sintéticas: intervalo de cotas, diferencia con la mediana, intervalo invertido. **Diseño propio** (el manual y el DCL de tcpMDT se contradicen) |
| RF-8 | Remuestrear | Sintéticas: una rampa a otra celda y a una ventana; las tres validaciones del manual con su texto |
| RF-9 | Vaciar | Sintéticas: interior sin dato, isla por la regla par-impar, sin polilínea = error |
| RF-10 | Fusionar | `TestGridMergeOracle`: **`out_fus_AB` igual**; la última de la lista prevalece; celdas distintas se remuestrean (diseño propio); una sola malla = error |
| RF-11 | Desplazar | Sintética: X, Y y Z |
| RF-12 | Información | Sintética: 100 celdas y 100 m² en planta, área 3D = área × √(1+a²+b²), histograma; malla plana |
| RF-13 | Solo `.MDE` | `TestGridWriteBack`: ida y vuelta de cuatro resultados; `MdeWriter` ya reescribía byte a byte un `.MDE` de tcpMDT |
| RF-14 | 11 comandos, cuadros, vista previa, cinta, menú, `ITAYUDA`, README | Panel «Mallas» (73 botones en `CommandTable`, prueba actualizada); `ITAYUDA` y README al día; cuadro con vista previa antes/después comprobado en `ITMALSUAVIZAR` |
| RF-15 | Informe y cargar como superficie actual | Mensajes de cada operación (vértices modificados, rellenados, vaciados…); la opción «Cargar como superficie actual» no se probó en vivo |
| RF-16 | Opciones en `config.xml` y errores claros | `AppSettings.Grids` (sección opcional); avisos de tamaño (`ConfirmSize`) y mensajes claros ante polilínea no válida, celda nula o malla no cuadrada; el `config.xml` de Samuel se restauró tras las pruebas |

## Criterios de finalización de la spec
1. Suavizar ≤ 10⁻⁵ con los 4 oráculos → **cumplido** (dif. 0).
2. Crear desde superficie = 224 nodos → **cumplido**.
3. Rellenar huecos: 10 nodos, abierto intacto, ≤ 0,15 m → **cumplido** (0,117 m).
4. Fusionar = `out_fus_AB` → **cumplido**.
5. Eliminar picos r1 y r2 → **cumplido** (los valores por defecto de tcpMDT, no reproducidos y documentados).
6. Casos construidos del resto → **cumplido**.
7. Compila en BricsCAD V25 y los comandos se ejecutan → **cumplido** (con las reservas de abajo); AutoCAD lo prueba Álvaro.

## Reservas
- **AutoCAD** sin compilar ni probar; BricsCAD V26 (.NET 8) sin equipo.
- **Diseño propio (no observado en tcpMDT):** crear desde puntos y curvas, extrapolar el perímetro, el contorno del suavizado, la regla de filtrar, el remuestreo bilineal, la fusión de mallas no alineadas, la ponderación de rellenar huecos, y el algoritmo de eliminar picos fuera de los dos casos observados.
- **Eliminar picos:** los valores por defecto de tcpMDT no se explican; IM-Terra usa radio 2, 1 iteración y el 5 % del rango.
- **Sin recorrer con su cuadro en vivo:** diez comandos (el mismo código sí se ejecutó con la sonda); la designación de polilíneas con el ratón, los puntos y curvas del dibujo como origen, `ITMALLEER` con caras reales y «Cargar como superficie actual».
- **Fusionar:** no se comprobó si prevalece la última del par por el orden de selección o por otro criterio.
- **022b (curvas):** pendiente, spec propia.
- Los oráculos de tcpMDT viven fuera del repo (`ITCP_PRUEBAS25`); sin ellos esas pruebas se omiten con aviso.


---

# Validación — Spec 022b: Edición de curvas de nivel

**Fecha:** 21/11/2026 · **Spec:** [`spec_022b.md`](spec_022b.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `6146f2f`, `36fc969` y `7a8431a`)
**Veredicto: spec cumplida con reservas** (AutoCAD sin probar; algoritmos clásicos que no coinciden con los de tcpMDT; un solo comando recorrido con su cuadro en vivo; la edición «en su sitio» solo en polilíneas LWPOLYLINE planas).

## Resultados de las pruebas
- `CoreTests`: **218 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno es nuevo): +7 pruebas `Curvas: …`. El núcleo compila en net46 y net8.0.
- Proyecto de **BricsCAD V25** (completa y mínima): 0 errores. El de AutoCAD no se pudo compilar aquí.
- BricsCAD V25.2 Pro: `ITPRUEBACURVAS` (**15 comprobaciones correctas**) e `ITCVGENERALIZAR` hasta su cuadro y aceptado: 41 → 32 vértices en el mismo objeto y **un solo `U`** lo revierte.
- Rendimiento (RNF-2), 100 000 polilíneas de 50 vértices: Douglas-Peucker 0,34 s, Visvalingam 0,44 s, Túnel 0,20 s, suavizar 1,15 s; unir 20 000 polilíneas encadenadas en 0,4 s.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Generalizar | Zig-zag con tolerancia conocida, recta, cerrada (4 esquinas), tolerancia 0, error con negativa; propiedad «ningún vértice quitado supera la tolerancia» en 20 curvas aleatorias; Visvalingam con áreas calculadas; tolerancia propuesta 0,0002 × escala (1 000 → 0,2; 10 000 → 2,0). **No coincide vértice a vértice con tcpMDT** |
| RF-2 | Filtrar | Túnel (añadir y quitar con distancia y ángulo), Punto medio, Segmento interior, error con máxima < mínima. Diseño propio (D-B) |
| RF-3 | Suavizar | Catmull-Rom: 3 vértices con factor 3 = 7 puntos pasando por los originales, cota conservada, cerrada, factor fuera de 1-10 = error |
| RF-4 | Unir | Tres tramos en uno (longitud conservada), vértice intermedio, eliminar extremos, capa, cota con marca, sin lazo; **en BricsCAD** con la sonda (también las cotas distintas con marca en `CV-ERRORES`) |
| RF-5 | Partir | Un cruce = 2 tramos con la cota interpolada; dos cruces = 3; sin cruce no parte; longitud conservada; sonda en BricsCAD |
| RF-6 | Recortar | Interior + exterior = original (20 m), isla por par-impar, dentro y fuera, error sin borde; sonda en BricsCAD |
| RF-7 | Separar | Múltiplo con y sin tolerancia; sonda: 100 directora y 102 normal |
| RF-8 | Cota y elevar | Completa, vértice, interpolado, entre dos vértices, errores «Vértice no encontrado» y «Debe ser un vértice intermedio»; elevar con 2 cruces (105, 115) e interpolando el vértice intermedio; sonda en BricsCAD |
| RF-9 | Interpolar | 1 y 4 curvas equidistantes con la cota por incremento, casado con distinto número de vértices, errores de la misma cota y abierta/cerrada; sonda: 2 + 4 curvas |
| RF-10 | Discretizar | Recta de 10 m a 2 m = 6 vértices, cuadrado cerrado, intervalo mayor; arco con `bulge` leído discretizado (33 vértices en la sonda) |
| RF-11 | 11 comandos, cuadros con vista previa, cinta, menú, `ITAYUDA`, README, una transacción | Panel «Curvas» (84 botones en `CommandTable`, prueba actualizada); `ITAYUDA` y README al día; cuadro de `ITCVGENERALIZAR` con vista previa comprobado; un `U` por comando comprobado solo en ese. **Desviación:** se edita en su sitio solo una LWPOLYLINE con resultado plano; si cambia el número de entidades o el resultado tiene cotas distintas se crea otra y se borra la original conservando capa, color, tipo y grosor |
| RF-12 | Opciones, escala y errores claros | `AppSettings.Curves` (sección opcional); la escala del dibujo es un campo del cuadro de generalizar (no una pregunta aparte) y propone la tolerancia; mensajes claros (polilínea no válida, vértice no encontrado, máxima < mínima…) |

## Hallazgos y reservas
- **BricsCAD:** `Polyline.RemoveVertexAt` falla (`eDegenerateGeometry`) al quitar todos los vértices; corregido añadiendo antes los nuevos.
- **Etiquetas:** no se mueven con la edición; se avisa si hay entidades en la capa de etiquetas.
- **Sin probar en vivo:** diez comandos con su cuadro, designación con el ratón, todo en AutoCAD.
