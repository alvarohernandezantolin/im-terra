# Plan 022 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Plan — Spec 022a: Edición de mallas

**Estado del plan:** Planificada (21/11/2026; pendiente de aprobación de Samuel) · **Spec:** [`spec.md`](spec.md) (Aprobada 21/11/2026, D-A a D-G; 16 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado en tcpMDT 25 (`Funciones_probadas.md` §28, `_pruebas\mallas022a`); `[CÓDIGO]` leído en `im-terra`; `[REF]` `Mallas.md`.

## 1. Qué se construye
- **Núcleo sin CAD** (`IMTerra.Core/Grids/`): operaciones **puras** sobre `GridDem` que devuelven una malla nueva y un informe (`GridReport`: nodos modificados, desplazamiento máximo con posición y medio). Nada escribe ficheros salvo `MdeWriter` (ya existe).
- **CAD** (`src/IMTerra`): `GridCommands` con 11 comandos `ITMAL…`, `GridService` (entrada: superficie actual o fichero; polilíneas de contorno y vaciado; caras 3D; carga del resultado como superficie actual), cuadros con **vista previa**, panel «Mallas» en cinta y menú, `ITAYUDA` y README.
- **Sin dependencias nuevas.** `config.xml` gana la sección opcional `Grids`. Salida solo `.MDE` por `MdeWriter` (temporal + mover; sin pisar sin preguntar).

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `GridDem` (`Cols, Rows, X0, Y0, Dx, Dy, Data`, `CellX/CellY`, `ReadMde`, GeoTIFF, ASC, `Subsample`) | Entrada y salida de cada operación; los nodos de tcpMDT son las celdas del `GridDem` |
| `MdeWriter.Write` | Escribir el `.MDE` de cada resultado (sin dato = −9,876543·10⁹) |
| `Tin`, `Delaunator`, `TinBuilder`, `ISurface.TryGetZ` | Crear desde superficie, puntos y curvas |
| `VolumeCommands.PickSurface`, `SurfaceManager` | Elegir la superficie actual o un fichero |
| `PointService` (lectura de puntos), `CadUtil.CurveVertices` | Puntos y curvas del dibujo |
| `OptionsForm`, `Previews*`, `AppSettings`, `CommandTable`, `Plugin.cs` (`ITAYUDA`) | Cuadros, opciones, cinta y menú |
| `ContourSurface`/`Footprints` (punto en polígono, si existe) | Contorno y vaciado; si no, una función propia de punto en anillo con islas (par-impar) |

## 3. Módulos (`IMTerra.Core/Grids/`)
| Archivo | Contenido | RF |
|---|---|---|
| `GridReport.cs` | Resultado común (nodos tocados, máx. y medio, posición) | RF-4 a RF-7 |
| `GridFromSurface.cs` | Nodos en múltiplos de la celda, muestreo del TIN o de otra malla, contorno y extrapolación del perímetro (D-C) | RF-1 |
| `GridFromPoints.cs` | Delaunay de puntos o vértices de curvas muestreado en los nodos, límite de interpolación (D-B) | RF-2 |
| `GridFromFaces.cs` | Cuadrados regulares con vértices compartidos → malla | RF-3 |
| `GridSmooth.cs` | Media de la ventana (2r+1)² con ventana recortada, iteraciones, contorno opcional | RF-4 |
| `GridDespike.cs` | Eliminar picos (D-A) | RF-5 |
| `GridFillHoles.cs` | Huecos cerrados por componentes conexas sin tocar el borde; ponderación 1/d² (D-D) | RF-6 |
| `GridFilter.cs` | Intervalo de cotas y diferencia con la mediana del entorno (D-E) | RF-7 |
| `GridResample.cs` | Nueva celda y ventana, bilineal (D-F), validaciones del manual | RF-8 |
| `GridCutOut.cs` | Vaciado por anillos (par-impar) | RF-9 |
| `GridMerge.cs` | Unión de extensiones, la última prevalece, remuestreo previo (D-G) | RF-10 |
| `GridShift.cs` | Traslación X, Y, Z | RF-11 |
| `GridInfo.cs` | Límites, dimensiones, áreas 2D y 3D, celdas con y sin cota, histograma | RF-12 |

CAD: `Commands/GridCommands.cs`, `Cad/GridService.cs`, `UI/GridSettings.cs`, `UI/PreviewsGrid.cs`, panel «Mallas» en `CommandTable`.

## 4. Decisiones (con alternativa descartada)
1. **Suavizar = media de ventana cuadrada recortada** `[APP §28]` (exacto). *Descartado:* gaussiano o ponderado (no coincide).
2. **Crear desde superficie con nodos en múltiplos de la celda y muestreo en el nodo** `[APP §28]`. *Distinto de `TinRaster`* (que muestrea en la esquina del píxel para la visibilidad): se escribe `GridFromSurface` aparte, sin tocar `TinRaster`.
3. **Operaciones puras que devuelven una malla nueva**, no mutan la de entrada: permite pruebas por comparación y deshacer a nivel de fichero.
4. **Eliminar picos (D-A):** un nodo es pico si `|z − media del anillo a distancia radio|` supera la tolerancia y es máximo o mínimo local en su ventana de radio; se sustituye por la media del anillo; se repite `iteraciones` veces. *Alternativa descartada:* mediana (menos fiel al plano del entorno `[APP]`). Riesgo: los valores por defecto de tcpMDT no se reproducen (R2).
5. **Rellenar huecos (D-D):** 1/d² con los cuatro nodos válidos más cercanos por dirección; tolerancia de 0,15 m frente a tcpMDT; *descartado:* relajación de Laplace (exacta en planos y por eso distinta de lo observado).
6. **Fusionar (D-G):** la lista define el orden y la última prevalece; con celdas o alineaciones distintas se remuestrea (bilineal) a la celda elegida con el origen de la primera.
7. **Núcleo sin CAD, una sola fuente** (spec 012); sin `Platform/` salvo hallazgo.

## 5. Fases (se detallan en `tasks.md`)
T0 oráculos y esqueleto · T1 suavizar y crear desde superficie (exactos) · T2 rellenar huecos, fusionar y picos · T3 filtrar, remuestrear, vaciar, desplazar, información · T4 crear desde puntos y curvas, leer del dibujo · T5 CAD: servicio, comandos, cuadros y cinta · T6 documentación y validación en BricsCAD V25.

## 6. Estrategia de pruebas
- **Núcleo** (`CoreTests`): pruebas sintéticas en memoria que **siempre** corren y pruebas con oráculos reales de `_pruebas\mallas022a` (`ITCP_PRUEBAS25`), que se omiten con aviso si faltan. Las mallas de entrada `in_*.MDE` y las salidas de tcpMDT `out_*.MDE` **no se copian al repo** (datos derivados de tcpMDT); las pruebas del repo generan sus propias mallas sintéticas con el mismo patrón.
- **Oráculos:** suavizar (`out_suav_r1_i1b`, `out_suav_r2_i1`, `out_suav_c2_r2_i1`, `out_suav_var_r1_i1`: ≤ 10⁻⁵); crear desde superficie (`prueba_puntos_5m.MDE`: 224 nodos ≤ 10⁻³); rellenar huecos (`out_huecos`: 10 nodos, ≤ 0,15 m); fusionar (`out_fus_AB`: igual); picos (`out_picos_r1_i1_t5`, `out_picos_r2_i1_t5`).
- **CAD:** compilación de BricsCAD V25 (completa y mínima) y un comando de sonda `ITPRUEBAMALLAS` (sin diálogos, como `ITPRUEBAMAPAS`) con las 11 operaciones sobre las mallas de prueba; los tres comandos más usados con su cuadro. AutoCAD: lo prueba Álvaro.
- **Rendimiento:** 363 852 nodos ≤ 5 s por operación (RNF-2).

## 7. Cobertura de RF
| RF | Parte del plan | Prueba |
|---|---|---|
| RF-1 | `GridFromSurface` | Oráculo `prueba_puntos_5m` + sintéticas (contorno, extrapolar) |
| RF-2 | `GridFromPoints` | Sintéticas (plano, límite de interpolación) |
| RF-3 | `GridFromFaces` | Sintéticas (malla de caras con y sin huecos) |
| RF-4 | `GridSmooth` | Oráculos de suavizado |
| RF-5 | `GridDespike` | Oráculos de picos (r=1, 2) + sintéticas |
| RF-6 | `GridFillHoles` | Oráculo `out_huecos` |
| RF-7 | `GridFilter` | Sintéticas |
| RF-8 | `GridResample` | Sintéticas (celda mayor y menor, ventana, errores) |
| RF-9 | `GridCutOut` | Sintéticas (isla, polilínea fuera) |
| RF-10 | `GridMerge` | Oráculo `out_fus_AB` + celdas distintas sintéticas |
| RF-11 | `GridShift` | Sintéticas |
| RF-12 | `GridInfo` | Sintéticas (áreas 2D y 3D de una rampa, histograma) |
| RF-13 | `MdeWriter` (ya hecho) | Ida y vuelta de cada resultado |
| RF-14 a RF-16 | CAD | BricsCAD V25 |

## 8. Riesgos
- **R1:** crear desde puntos y curvas (D-B) y extrapolar (D-C) sin oráculo: se documentan como diseño propio.
- **R2: eliminar picos:** los valores por defecto de tcpMDT no se explican; mitigación: valores por defecto propios y avisar en la ayuda.
- **R3: rellenar huecos:** la ponderación no es exacta (±0,15 m); mitigación: tolerancia en el criterio.
- **R4: mallas grandes** (millones de nodos): `float[]` y operaciones por filas; aviso previo con tamaño estimado.
- **R5:** `ITSUPACT` con mallas de más de 200 000 nodos puede ser lento al dibujar: no es objeto de esta spec.

## 9. Dependencias y cambios de formato
- Sin dependencias nuevas ni cambio de formato de datos; `config.xml` gana `Grids` (opcional). `CommandTable` gana el panel «Mallas» (11 botones más).


---

# Plan — Spec 022b: Edición de curvas de nivel

**Estado del plan:** Planificada (21/11/2026; pendiente de aprobación de Samuel) · **Spec:** [`spec_022b.md`](spec_022b.md) (Aprobada 21/11/2026, D-A a D-E; 12 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado en tcpMDT 25 (`Funciones_probadas.md` §29); `[CÓDIGO]` leído en `im-terra`; `[REF]` `Curvado.md`.

## 1. Qué se construye
- **Núcleo sin CAD** (`IMTerra.Core/Curves/`): una polilínea es `CurveLine` (lista de `XYZ` y `Closed`). Cada operación es una **función pura** que recibe polilíneas y devuelve polilíneas nuevas y un informe (`CurveReport`: vértices quitados, polilíneas unidas, cortadas…).
- **CAD** (`src/IMTerra`): `CurveService` (lee polilíneas del dibujo con arcos discretizados, escribe el resultado **en el mismo objeto** o reemplaza/añade entidades en una transacción), `CurveCommands` con 11 comandos `ITCV…`, cuadros con **vista previa**, panel «Curvas» en cinta y menú, `ITAYUDA`, README y la sonda `ITPRUEBACURVAS`.
- **Sin dependencias nuevas**; `config.xml` gana la sección opcional `Curves`.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `CadUtil.CurveVertices` (arcos discretizados), `CadUtil.AddPolyline`, `Polyline`/`Polyline3d` | Leer y escribir polilíneas |
| `Geom.cs` (`XYZ`, `Bounds2`), `PolylineTools.cs` | Geometría, longitudes y cruces |
| `ISurface.TryGetZ` | Elevar a la superficie |
| `OptionsForm`, `Previews*`, `AppSettings`, `CommandTable`, `Plugin.cs` | Cuadros, opciones, cinta y ayuda |
| `Prompts.Select/Point/Double`, `ViewportService` | Designaciones y escala del dibujo |
| Capas de `ITCURVAR` (`CV-NORMALES`, `CV-MAESTRAS`) | Valores por defecto de separar |

## 3. Módulos (`IMTerra.Core/Curves/`)
| Archivo | Contenido | RF |
|---|---|---|
| `CurveLine.cs`, `CurveReport.cs` | Polilínea de núcleo y resultado | todos |
| `CurveGeneralize.cs` | Douglas-Peucker (iterativo, sin recursión) y Visvalingam (cola de prioridad), tolerancia por defecto 0,0002 × escala | RF-1 |
| `CurveFilter.cs` | Túnel, Punto Medio y Segmento Interior | RF-2 |
| `CurveSmooth.cs` | Catmull-Rom muestreada por factor 1-10 | RF-3 |
| `CurveJoin.cs` | Unión por extremos con tolerancia y opciones | RF-4 |
| `CurveSplit.cs` | Partir por polilínea de referencia (cruces) | RF-5 |
| `CurveClip.cs` | Recortar por borde (interior o exterior) con corte exacto | RF-6 |
| `CurveContourTools.cs` | Separar normales/directoras, cambiar cota, elevar a las curvas | RF-7, RF-8 |
| `CurveInterpolate.cs` | Casado de vértices y N curvas intermedias | RF-9 |
| `CurveDiscretize.cs` | Vértices cada intervalo en rectas y arcos | RF-10 |

CAD: `Cad/CurveService.cs`, `Commands/CurveCommands.cs`, `UI/CurveSettings.cs`, `UI/PreviewsCurves.cs`, `Cad/CurveProbe.cs`.

## 4. Decisiones (con alternativa descartada)
1. **Algoritmos clásicos como referencia** (los de tcpMDT no se reconstruyeron `[APP §29]`): Douglas-Peucker con distancia perpendicular (D-C), Visvalingam con el área del triángulo con los vecinos. *Descartado:* intentar imitar el resultado observado (sin oráculo suficiente).
2. **Suavizado Catmull-Rom** (D-A), conserva los vértices originales como puntos de paso y la cota; *descartado:* B-spline (se separa de la curva original y mueve los extremos).
3. **Polilíneas editadas en su sitio** (como tcpMDT, RF-11): se abren con `UpgradeOpen` y se reescriben los vértices; para operaciones que cambian el número de entidades (partir, unir, recortar, interpolar) se borran y se crean con las propiedades de la original (capa, color, cota). Una transacción por comando.
4. **Arcos con `bulge` se discretizan** antes de generalizar, filtrar o suavizar (`CadUtil.CurveVertices` con paso en arco), y el resultado es una polilínea recta; documentado en la ayuda.
5. **Núcleo sin CAD y una sola fuente** (spec 012); sin `Platform/` salvo hallazgo.

## 5. Fases (se detallan en `tasks.md` de la 022b)
T0 esqueleto y ayudantes de prueba · T1 generalizar y filtrar · T2 suavizar y discretizar · T3 unir, partir y recortar · T4 separar, cota, elevar e interpolar · T5 CAD: servicio, comandos, cuadros, cinta · T6 documentación y validación en BricsCAD V25.

## 6. Estrategia de pruebas
- **Núcleo** (`CoreTests`): casos construidos con resultado calculado a priori (zig-zag con tolerancia conocida, línea recta, cerrada; unión de tres tramos; partir una polilínea por una recta; recorte de un cuadrado; casado de vértices entre dos rectas; etc.). No hay oráculo de tcpMDT salvo la tolerancia propuesta (0,0002 × escala) `[APP §29]`, que se comprueba tal cual.
- **Propiedades:** generalizar conserva los extremos y nunca aumenta los vértices; DP con tolerancia 0 no quita nada; suavizar conserva la cota; unir conserva la longitud total; recortar interior + exterior = original.
- **CAD:** compilación de BricsCAD V25 (completa y mínima), sonda `ITPRUEBACURVAS` con polilíneas creadas por LISP y dos comandos con su cuadro; **un solo `U` por comando** comprobado con el número de entidades.
- **Rendimiento:** 100 000 polilíneas de 50 vértices en ≤ 5 s por operación (RNF-2).

## 7. Cobertura de RF
| RF | Parte del plan | Prueba |
|---|---|---|
| RF-1 | `CurveGeneralize` | Casos construidos y propiedades |
| RF-2 | `CurveFilter` | Casos construidos |
| RF-3 | `CurveSmooth` | Casos construidos y propiedades |
| RF-4 | `CurveJoin` | Casos construidos |
| RF-5 | `CurveSplit` | Casos construidos |
| RF-6 | `CurveClip` | Casos construidos y propiedad interior + exterior |
| RF-7, RF-8 | `CurveContourTools` | Casos construidos (cono para elevar) |
| RF-9 | `CurveInterpolate` | Casos construidos |
| RF-10 | `CurveDiscretize` | Casos construidos |
| RF-11, RF-12 | CAD | BricsCAD V25 |

## 8. Riesgos
- **R1:** el resultado de generalizar, filtrar y suavizar no coincidirá con el de tcpMDT; se avisa en la ayuda y en el PR.
- **R2:** recortar y partir con casos degenerados (tangentes, vértices sobre el borde): tolerancias y pruebas específicas.
- **R3:** unir con lazos o varios candidatos por extremo: regla fija de la spec (D-D) y mensaje.
- **R4:** editar en su sitio objetos con XData/etiquetas (`CV-COTAS`): se conservan las propiedades y no se tocan las etiquetas (se avisa si hay).

## 9. Dependencias y cambios de formato
- Sin dependencias nuevas ni cambio de formato de datos; `config.xml` gana `Curves` (opcional). `CommandTable` gana el panel «Curvas» (11 botones más).
