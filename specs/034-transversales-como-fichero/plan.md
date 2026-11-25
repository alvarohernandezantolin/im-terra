# Plan 034 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Plan interno 034a — Transversales como fichero (`.TRA`)

**Estado:** Hecha con reservas: 034a a 034c (24-25/11/2026)

## Enfoque
Núcleo puro en `src/IMTerra.Core/Cross/` (net46 + net8.0, sin CAD, C# 8 sin ValueTuple) que trabaja sobre `TraDocument` (020) y reutiliza `Alignment`/`Section`/`ISurface` de `Profile.cs` (el muestreo de `ITPERTRANS`). Cada operación es una **función pura** que recibe un `TraDocument` y devuelve otro (como `PointEdit` en la 021). La capa CAD sigue el patrón de la 028 y la 032a: cuadro con vista previa, servicio, comandos, panel, sonda; ningún comando de 034a modifica el dibujo.

## Módulos (RF que cubre cada uno)
| Módulo | Contenido | RF |
|---|---|---|
| `Cross/CrossSampler.cs` | Lista de PK de un eje: PK inicial + n × intervalo en recta, **intervalo en curvas** dentro de curvas y clotoides, puntos singulares (vértices del eje), PK concretos (`.DST`), PK final, primer PK, sentido directo/inverso | RF-1 |
| `Cross/CrossGenerate.cs` | Eje (`PlanAxis` → `Alignment` discretizado) + superficie(s) → `TraDocument`: anchura izquierda/derecha, extremos Cortar / Repetir / Interpolar (vértice a la distancia pedida con código `Interpolado`), límites de cota, interpolar cota de eje, códigos de la fuente (`MDT`) | RF-1 |
| `Cross/CrossHeader.cs` y `Cross/CrossTgn.cs` | Cabecera `*` (una línea en varias superficies y varios ejes, dos en una superficie) y fichero auxiliar `.tgn` (parámetros de la generación, texto con tabuladores) | RF-2, RF-3 |
| `Cross/CrossMulti.cs` | Varias superficies (ficheros `.SUP`/`.MDE` y superficie actual) → un `TraDocument` por superficie con nombre `<superficie>_<eje>.TRA` y **aviso de nombres repetidos**; varios ejes → un `.TRA` por eje | RF-3, RF-4 |
| `Cross/CrossEdit.cs` | `ShiftPk`, `ShiftAxis`, `ShiftElevation`, `Extend` (Horizontal/Pendiente, lado, rango de PK), `Invert` (avance y/o distancias), `ThinByDistance` (adelgazamiento observado), `ThinByRegression` (Douglas-Peucker vertical) y `FilterByPk` (intervalo o lista); copia `.BAK` | RF-5, RF-6 |
| `Cross/CrossMerge.cs` | `Join` (completar perfiles / extremos con taludes verticales), `Concatenate` (carpeta, mezcla de PK comunes), `TrimByPolylines`, `Compare` (P.K., distancia, cota 1, cota 2, diferencia), `AdjustToProfile` (a la posición de eje / a los vértices de eje, interpolando) e `InsertPolylines` (código `POL`) | RF-8, RF-9 |
| `Cross/CrossListing.cs` | Listados con `ListingTable` (009): por PK (P.K., cota de eje, nº de vértices) y vértices de un PK | RF-7 |
| `IMTerra/UI/CrossSettings.cs`, `PreviewsCross.cs` | Opciones por comando (sección opcional `Transversales` de `config.xml`) y vista previa (un perfil de muestra con sus vértices y los extremos añadidos) | RF-11, RF-12, RF-13 |
| `IMTerra/Cad/CrossService.cs`, `Commands/CrossCommands.cs` | Cargar eje y superficies (fichero o dibujo), escribir/leer ficheros, mensajes; `ITTRAOBTENER`, `ITTRAVARIASSUP`, `ITTRAVARIOSEJES`, `ITTRALISTAR`, `ITTRAEDITAR`, `ITTRAUNIR`, `ITTRACONCATENAR`, `ITTRARECORTAR`, `ITTRACOMPARAR`, `ITTRACOTASLON`, `ITTRAINSERTARPOL` | RF-11 a RF-13 |
| Panel «Transversales», `ITAYUDA`, README | `CommandTable`, `MenuTests` (recuento) | RF-15 |
| `Cad/CrossProbe.cs` | Sonda `ITPRUEBATRA` | Criterio 4 |

## Decisiones de diseño (con la alternativa descartada)
- **Función pura sobre `TraDocument`:** se prueba en el núcleo con los ficheros de §42/§43 y se reutiliza desde el segmento y la 034b. Alternativa descartada: operar directamente sobre ficheros, que impide comparar sin escribir.
- **Muestreo propio (`CrossSampler`) y no `Alignment.Stations`:** `Stations` toma PK **múltiplos** del intervalo y tcpMDT toma **PK inicial + n × intervalo** (33, 38, 43, 48; §43). `Section` y el muestreo de la superficie se reutilizan tal cual.
- **Eje desde `.EJE` o desde el dibujo:** se construye un `Alignment` discretizado desde `PlanAxis` (arcos y clotoides cada ≤ 1 m, como `AlignmentFrom`); los PK se miden **sobre el eje exacto** (`AxisQuery`), no sobre la poligonal, para que 19,458 y 51,349 salgan como en tcpMDT.
- **Cabecera conservada al editar (hueco 3):** los oráculos de §42 se comparan ignorando cabecera; alternativa descartada: descartarla como tcpMDT (pierde el vínculo con el eje).
- **Filtrar por distancia = adelgazamiento** y **por regresión = Douglas-Peucker vertical** (hueco 4): dos funciones separadas con nombres distintos en el cuadro para no confundirlas.
- **Nombres de fichero** `<superficie>_<eje>.TRA` con aviso en lugar de sobrescribir (D-2).
- **Un `.TRA` de salida por operación, `.BAK` del original** si se escribe sobre el mismo fichero (como tcpMDT).

## Riesgos
1. **El muestreo no reproduce los PK de tcpMDT** (medio): la regla observada es PK inicial + n × intervalo, intervalo en curvas dentro de curvas y singulares insertados; falta saber si, tras un punto singular, la malla de curva se reinicia o sigue en múltiplos. T0 lo deduce de `Solera_Solera.TRA` (194 PK) y de los cinco ficheros `obt_*`; si queda duda se consulta.
2. **Cotas de la superficie** (medio): tcpMDT corta las aristas del TIN y recoge todos los vértices (17 en el PK 0); IM-Terra debe producir el mismo conjunto. Se reutiliza `Alignment.Sample` (spec 008/ITPERTRANS); si no coincide a ±1 mm se ajusta.
3. **Filtrar por distancia: 3 de 86 perfiles distintos** (bajo): el límite exacto 0,100 depende de valores sin redondear de tcpMDT; se acepta la tolerancia de la spec (≥ 83/86 idénticos).
4. **Utilidades de P2 sin oráculo** (medio): se prueban con los ejemplos numéricos del manual y casos construidos; la validación lo dirá expresamente.
5. **Dependencia con ficheros de superficie** (bajo): `.SUP`/`.MDE` se leen con `SupFile`/`GridDem`; si el `.SUP` es grande el rendimiento (RNF-2) se mide en la sonda.

## Estrategia de pruebas
| Prueba (`CoreTests`) | Oráculo | RF |
|---|---|---|
| Muestreo de PK: recta (33–50, 5), curva (60–100, 10/2), extremos (0–20) | `obt_recta`, `obt_curva`, `obt_ext_*` (columna de PK) | RF-1 |
| Generar los cinco casos completos (perfil por perfil, ±1 mm) | `obt_recta.TRA`, `obt_curva.TRA`, `obt_ext_cortar/repetir/interpolar.TRA` | RF-1 |
| Generar todo `Solera.EJE` con `Solera.SUP` (intervalo 2) | `Solera.TRA` y `Solera_Solera_SUP_original.TRA` (194 PK) | RF-1 |
| Varias superficies: nombres, aviso de repetidos, cabecera de una línea | `Solera2_Solera.TRA` y casos construidos | RF-3 |
| Desplazar PK +250 | `out_despk_250b.TRA` (ignorando cabecera) | RF-5 |
| Invertir avance, distancias y ambas | `inv_avance`, `inv_dist`, `inv_both` (menos las dos líneas basura) | RF-5 |
| Prolongar 10 en modo Pendiente | `out_prolong_10_pend.TRA` | RF-5 |
| Filtrar por distancia 0,100 | `out_filt_010.TRA` (≥ 83/86 perfiles) | RF-5 |
| Propiedades: invertir dos veces, desplazar ±, filtrar idempotente, prolongar no cambia lo existente | Casos construidos y `Solera.TRA` | RF-5 |
| Filtrar por regresión y por PK, desplazar eje y cotas | Casos construidos y ejemplos del manual | RF-5 |
| Unir, concatenar, recortar, comparar, cotas de longitudinal, insertar polilíneas | Ejemplos numéricos del manual (p. 361-366) | RF-8, RF-9 |
| Listados (por PK y vértices) | Formato de la 009 | RF-7 |
| Rendimiento: 5 000 cortes de 40 vértices en ≤ 2 s; 1 800 líneas en ≤ 100 ms | Sintético | RNF-2 |
| Sonda `ITPRUEBATRA` en BricsCAD V25 y un comando con su cuadro | Informe `tra_probe.txt` | Criterio 4 |

Las pruebas con oráculo se omiten con aviso si faltan `C:\MDT25_Ejemplos` o `_pruebas` (como en las specs anteriores); los oráculos nuevos viven en `Referencias\Analisis_tcp_MDT\_pruebas\transversales_034` y `transversales_varias_sup`.

## Dependencias y cambios de formato
Sin dependencias nuevas. Sin cambios en formatos de fichero (se escribe el `.TRA` de la 020 y el `.tgn` observado). Configuración: sección opcional nueva `Transversales` en `config.xml`.

## Orden de trabajo
T0 deducir el muestreo (PK) de los oráculos y esqueleto de `Cross/` con las pruebas en rojo → T1 muestreo y generación (RF-1) → T2 cabeceras, `.tgn` y varias superficies/ejes (RF-2 a RF-4) → T3 ediciones P1 (RF-5, RF-6) → T4 filtros y filtrar por PK → T5 listados → T6 CAD de P1 (RF-11, RF-12) → T7 unir, concatenar, recortar, comparar, cotas de longitudinal e insertar polilíneas (RF-8, RF-9) → T8 CAD de P2 (RF-13) → T9 interfaz (panel, ayuda, README) → T10 sonda y BricsCAD → T11 validación.


---

# Plan interno 034b — Dibujo de transversales (matriz con guitarra, planta, proyecciones, rotulado)

**Estado:** Hecha con reservas: 034a a 034c (24-25/11/2026)

## Enfoque
Como en la 034a, **toda la geometría se calcula en el núcleo sin CAD** y el CAD solo la materializa. El núcleo produce una **lista de primitivas** (línea, polilínea, texto, círculo, inserción, punto; cada una con capa, color lógico y, si es texto, altura, giro y justificación) a partir de un `TraDocument` y unas opciones. Eso permite probar contra los volcados CSV de tcpMDT (`_pruebas\transversales_034b\d01…d05`) **sin abrir BricsCAD**: se comparan número de entidades por tipo y capa y posiciones (≤ 0,01). El dibujo en el CAD (capas, bloque `CAJETIN`, vínculo con el `.TRA`, transacción única) es una capa fina encima. `ITPERTRANS` y `ITSEGPERFILES` no se tocan (D-3).

## Módulos (RF que cubre cada uno)
| Módulo | Contenido | RF |
|---|---|---|
| `CrossDraw/DrawPlan.cs` | `DrawPrim` (tipo, capa, puntos, texto, altura, giro, justificación, nombre de bloque y escala) y `DrawPlan` con utilidades de comparación (recuento por tipo y capa, desplazamiento global, reflejo) | RF-1 a RF-7 |
| `CrossDraw/CrossDrawOptions.cs` | Opciones del dibujo: rango de PK, filas × columnas, celda, escalas, altura de texto, título, sentido, elementos (prefijos, decimales, color), guitarra (elementos, alineación, posición, intervalo), elementos sobre el perfil, rejilla/regla, posición de textos, prefijo de capa; valores por defecto observados (§41.2, §44) | RF-1 a RF-5 |
| `CrossDraw/CrossLayout.cs` | Propuesta de filas × columnas (**regla propia**, editable), celda a partir del perfil más ancho (longitud) y 70 de altura, paso (celda + 4, celda + 14), orden por columnas normal/invertido, origen | RF-1 |
| `CrossDraw/CrossDrawer.cs` | Primitivas de la matriz: título y escala, `P.K.=`/`Perfil nº`/`Zt=`, terreno, eje, elementos sobre el perfil (cotas, distancias, pendientes, marcas) | RF-2, RF-3, RF-4 |
| `CrossDraw/CrossGuitar.cs` | Filas de la guitarra (distancias a eje, cotas de terreno, códigos), texto vertical por vértice, títulos de fila, alineación y posición, control de solapes | RF-2, RF-3 |
| `CrossDraw/CrossGrid.cs` | Rejilla y regla vertical (bloque `CAJETIN` con capas `CAJETIN_*`) y posición de textos agrupados/individuales | RF-5 |
| `CrossDraw/CrossStyleFile.cs` | Lectura/escritura del estilo `.ITTDB` (texto, UTF-8 sin BOM, un campo por línea, rutas relativas) | RF-6 |
| `CrossDraw/CrossPlanDraw.cs` | Cortes en planta: una línea por tramo, número, PK (lado, decimales) y pendientes con control de solape, capa elegida | RF-7 |
| `CrossDraw/CrossProject.cs` | Proyección sobre perfiles dibujados: polilínea 3D → cruces (perfil, desplazamiento, cota) → posición en la matriz; punto → PK, desplazamiento, tolerancia y distancia máxima; rotular distancia y cota | RF-8, RF-9, RF-10 |
| `CrossDraw/CrossLink.cs` | Modelo del vínculo de una matriz (título, `.TRA`, eje, origen, celda, paso, índice de perfil, manejadores) y su serialización; buscar por título y PK | RF-11 |
| `IMTerra/Cad/CrossDrawService.cs` | Escribir un `DrawPlan` (capas con color, estilo de texto, bloque `CAJETIN`, un `Transaction`), vincular la matriz (diccionario `ITCP_TRADIB` con un `Xrecord` por matriz y XData en la línea de eje de cada perfil), leer matrices, borrar | RF-11, RF-12 |
| `IMTerra/Commands/CrossDrawCommands.cs` | `ITTRADIBUJAR`, `ITTRAPLANTA`, `ITTRAPROYPOL`, `ITTRAPROYPUN`, `ITTRAROTULAR`, `ITTRABUSCAR`, `ITTRABORRAR` | RF-12 |
| `IMTerra/UI/CrossDrawSettings.cs`, `PreviewsCrossDraw.cs` | Opciones por comando (sección `Transversales` de `config.xml`) y vista previa de la disposición (celdas, orden, primer perfil) | RF-12 |
| Panel «Transversales», `ITAYUDA`, README | `CommandTable` (11 → 18 botones; `MenuTests`) con la nota de lo no hecho | RF-13 |
| `Cad/CrossDrawProbe.cs` | Sonda `ITPRUEBADIB` | Criterio 4 |

## Decisiones de diseño (con la alternativa descartada)
1. **Primitivas en el núcleo, CAD solo escribe.** Descartado: dibujar directamente con la API del CAD (como `ProfileDrawer`): no se podría probar contra los CSV sin BricsCAD ni reutilizar entre AutoCAD y BricsCAD. [spec RNF-1, criterio 1]
2. **Oráculos como CSV propios** (`vuelca.lsp` mejorado: vértices de polilíneas 2D/3D y punto de alineación de los textos) cargados por `CoreTests`; el dibujo de tcpMDT es de 1000-18000 entidades y no se versiona (la carpeta `_pruebas` no está en Git; los tests se saltan sin `ITCP_PRUEBAS25`, como en la 034a). [APP §44]
3. **Filas × columnas: regla propia** `filas = ⌈√(1,15·n)⌉`, `columnas = ⌈n / filas⌉` (reproduce 15 × 13 para 194 perfiles; para 7 da 3 × 3 y no el 4 × 2 de tcpMDT), editable; las pruebas con oráculo fijan filas y columnas. Descartado: seguir buscando la regla de tcpMDT (dos puntos no bastan). [Resolución del hueco 2]
4. **Origen «Automático» = esquina superior izquierda de la vista actual.** Descartado: el 0,0 (tcpMDT no lo usa). Un origen designado manda siempre.
5. **Vínculo:** un `Xrecord` por matriz en el diccionario `ITCP_TRADIB` (título, `.TRA`, eje, origen, celda, paso, y los manejadores de las entidades de cada perfil) **más** XData `ITCP_TRADIB` (título, índice y PK) en la línea `-EJE` de cada perfil. Se localiza por título y PK, no por posición; borrar usa los manejadores. Descartado: borrar por rectángulo de celda (se llevaría entidades ajenas). [Resolución del hueco 6]
6. **Bloque `CAJETIN` definido por código** en el dibujo (líneas y textos de la rejilla) y no leído de un `.dwg` externo: sin dependencia de ficheros de tcpMDT. El contenido exacto se deduce del oráculo `d03` (T0.3).
7. **Proyectar polilíneas:** por defecto **marca** (círculo y texto con cota) en la capa de la polilínea; el **bloque de alzado** `Alz-*` (como tcpMDT) se ofrece cuando `BlockLocator` (spec 010) encuentra la carpeta de bloques de tcpMDT. Descartado: exigir siempre un bloque (tcpMDT lo exige; IM-Terra no tiene los suyos). [APP §44.6]
8. **Proyectar puntos:** acepta los **puntos de IM-Terra/MDT con cota** (`PointService`) y entidades `POINT`/bloques con Z como «coordenadas del dibujo» (más permisivo que tcpMDT, que rechaza un `POINT` crudo). [APP §44.6]
9. **Un solo `Transaction` por comando** y creación de entidades por lotes: con 18 000 textos el cuello de botella es `Database.TransactionManager`, no el cálculo (RNF-2).
10. **Estilo `.ITTDB`:** texto `clave=valor` con versión; descartado: serializar la clase de opciones en XML (no legible ni editable a mano) y leer el `.TDB` de tcpMDT (binario no deducido). [D-4]

## Riesgos
- **Deducir las reglas del oráculo** (posición de cada texto de la guitarra, anclas y justificaciones, alturas con rejilla, contenido del `CAJETIN`) puede costar más de lo previsto; mitigación: T0 y T1 avanzan por capas (terreno → título → guitarra) y se acepta tolerancia mayor en lo que no se deduzca, declarándolo en la validación.
- **Falta de oráculo** para Proyectar Puntos (resultado), Rotular, Buscar y Borrar: reglas propias, declaradas como reserva (spec, criterio 3).
- **Rendimiento** con 194 perfiles (RNF-2): medir pronto (T6) y paginar la escritura si hace falta.
- **BricsCAD:** diálogos modales de tcpMDT bloquean el puente; la sonda `ITPRUEBADIB` no usa tcpMDT.
- **Capas `PERTRAN-*`** compartidas con `ITPERTRANS`: prefijo configurable (hueco 7); se avisa si ya hay contenido con ese prefijo.

## Estrategia de pruebas
| Prueba (`CoreTests`) | Oráculo | RF |
|---|---|---|
| Disposición: celda 22 × 70, paso 26 × 84, 4 × 2, orden por columnas; invertido | `d01`, `d03` | RF-1 |
| Primitivas de la matriz por defecto: 1013 entidades por tipo y capa, posiciones ≤ 0,01 | `d01_defecto` | RF-2 |
| Elementos sobre el perfil (cotas, distancias, pendientes, círculos y `TEXTO_L`) | `d02_perfil_marcas` | RF-3, RF-4 |
| Rejilla, invertido y textos agrupados | `d03_rejilla_invertido_agrupado` | RF-5 |
| Estilo `.ITTDB`: ida y vuelta y valores por defecto | Propiedad | RF-6 |
| Planta: 124 líneas + 138 textos en `PERTRAN-TRANS` | `d04_planta` | RF-7 |
| Proyectar polilínea: 7 cruces con X = eje + desplazamiento, Y = cota | `d05_proyectar_pol` | RF-8 |
| Proyectar puntos, rotular, buscar y borrar | Casos construidos (reglas propias) | RF-9 a RF-11 |
| Propiedades: el origen desplaza todo; invertido = reflejo del orden; la rejilla no cambia el terreno; las primitivas no dependen del CAD | Propiedad | Criterio 2 |
| Rendimiento: 194 perfiles × 20 vértices, primitivas en ≤ 1 s | Sintético | RNF-2 |
| Sonda `ITPRUEBADIB` en BricsCAD V25 (dibujar, planta, proyectar, rotular, buscar y borrar; un solo `U`) y tiempo de 194 perfiles | Informe `dib_probe.txt` | Criterio 4, RNF-2 |

## Dependencias y cambios de formato
Sin dependencias nuevas. **Fichero nuevo `.ITTDB`** (estilo de representación, texto propio) y datos extendidos `ITCP_TRADIB` y diccionario `ITCP_TRADIB` en el dibujo (propios; no tocan `INGEMISUR_TCP`). Sección `Transversales` de `config.xml` ampliada con las opciones de dibujo. Se documentan en `docs/` al integrar.

## Orden de trabajo
1. **T0 — Oráculos y esqueleto** (tests en rojo): volcador mejorado y re-captura de `d01…d05` (BricsCAD), cargador de CSV en `CoreTests`, `DrawPlan` y comparadores.
2. **T1 — Disposición y terreno:** `CrossLayout` y las primitivas de título, `Zt=`, terreno y eje contra `d01`.
3. **T2 — Guitarra y textos configurables** contra `d01`.
4. **T3 — Elementos sobre el perfil** contra `d02`.
5. **T4 — Avanzadas** (invertido, rejilla/`CAJETIN`, agrupados) y **estilo `.ITTDB`** contra `d03`.
6. **T5 — Planta** contra `d04`.
7. **T6 — CAD de la matriz:** `CrossDrawService`, `ITTRADIBUJAR`, opciones y vista previa, vínculo; compila en V25 completa y mínima; medir 194 perfiles.
8. **T7 — Proyección y rotulado:** `CrossProject` contra `d05` y casos construidos; `ITTRAPROYPOL`, `ITTRAPROYPUN`, `ITTRAROTULAR`.
9. **T8 — Buscar y borrar** (`CrossLink`, `ITTRABUSCAR`, `ITTRABORRAR`) y `ITTRAPLANTA`.
10. **T9 — Interfaz:** panel con 7 botones nuevos (`CommandTable`, `MenuTests`), `ITAYUDA`, README.
11. **T10 — Sonda `ITPRUEBADIB`** y recorrido en BricsCAD V25.
12. **T11 — Validación** (`VALIDACION_034b.md`) y la integración solo cuando se diga.


---

# Plan interno 034c — Crear transversales (convertir, interpolar, entrada manual)

**Estado:** Hecha con reservas: 034a a 034c (24-25/11/2026)

## Enfoque
Como en la 034a y la 034b, **el cálculo va en el núcleo sin CAD** y se prueba contra los ficheros de tcpMDT (`_pruebas\transversales_034c`: `lon_a`, `lon_b`, `pun_a`, `sec_a`, `interp_a`, `planta_a`, `manual_a`). Cada fuente es una función pura que devuelve un `TraDocument` (el escritor `TraFile` y `CrossEdit.Save` ya existen). El CAD solo pide datos, lee entidades (puntos, polilíneas, líneas de planta, perfiles dibujados) y escribe ficheros. Cada conversión es un módulo independiente; el orden de trabajo va de la más sencilla (longitudinal, interpolar) a las que tocan el dibujo.

## Módulos (RF que cubre cada uno)
| Módulo | Contenido | RF |
|---|---|---|
| `Cross/CrossFromLon.cs` | Longitudinal → `.TRA`: PK (múltiplos del intervalo desde el PK inicial hasta el final y, con puntos singulares, los vértices del `.LON`), distancias (desde el borde izquierdo cada intervalo, eje con código `Eje`, desde el eje a la derecha), cota del `.LON` + pendiente × distancia | RF-1 |
| `Cross/CrossFromPoints.cs` | Eje + puntos → `.TRA`: PK del intervalo y singulares en el orden de tcpMDT, un vértice por punto dentro de la franja y de la anchura, código `<código>,<número>`; PK exactos opcionales | RF-2 |
| `Cross/CrossSimpleSection.cs` | Terreno `.TRA` + cota del eje (fija o `.RAS` + incremento), peralte (fijo o `.PER`), plataforma (anchuras o polilínea) y taludes → cinco vértices por PK con códigos `0`, `80`, `119`, `139` | RF-3 |
| `Cross/CrossInterpolate.cs` | Cortes nuevos en los múltiplos del intervalo o en PK concretos: unión de los vértices de los dos vecinos, cota media ponderada con extrapolación del primer y último tramo, código `Interpolado` | RF-4 |
| `Cross/CrossFromPlan.cs` | Líneas en planta (extremos en coordenadas) + eje + superficie → un corte por línea con la triangulación que corta, distancia a lo largo de la línea desde su cruce con el eje, PK redondeado a 0,5 y código `Esviado` si se pide y supera 1° | RF-5 |
| `Cross/CrossFromDrawing.cs` | Perfiles dibujados → `.TRA`: los de `ITTRADIBUJAR` por el vínculo (`CrossLink`) y los de otro software por capas (terreno, texto de PK, texto de cota, eje) con prefijos, referencia de cota y factor vertical | RF-6 |
| `Cross/CrossManual.cs` | Operaciones de la entrada manual sobre un `TraDocument`: insertar o sustituir vértice y corte, borrar, heredar el código | RF-7 |
| `IMTerra/UI/CrossConvertSettings.cs`, `PreviewsCrossConvert.cs` | Opciones de cada comando (sección `Transversales` de `config.xml`) y vista previa (esquema de cada conversión) | RF-8 |
| `IMTerra/UI/ManualEntryForm.cs` | Ventana modal con la tabla editable (P.K., distancia, cota, código), Intro para añadir, modo inserción/sustitución, pedir códigos y borrar | RF-7, RF-8 |
| `IMTerra/Commands/CrossConvertCommands.cs`, `Cad/CrossConvertService.cs` | `ITTRACONVLON`, `ITTRACONVPUN`, `ITTRACONVSEC`, `ITTRACONVPLANTA`, `ITTRACONVDIB`, `ITTRAINTERPOLAR`, `ITTRAMANUAL`; lectura de puntos, polilíneas, líneas y perfiles del dibujo | RF-8 |
| Panel «Transversales», `ITAYUDA`, README | `CommandTable` (18 → 25 botones; `MenuTests`) | RF-9 |
| `Cad/CrossConvertProbe.cs` | Sonda `ITPRUEBACONV` | Criterio 4 |

## Decisiones de diseño (con la alternativa descartada)
1. **Funciones puras sobre `TraDocument`**, probadas sin CAD contra los `.TRA` observados. Descartado: calcular dentro de los comandos (no se podría comparar con los ficheros de tcpMDT sin BricsCAD). [spec RNF-1, criterio 1]
2. **Reutilizar el generador de la 034a** para Planta: un corte a lo largo de una línea cualquiera es el generador existente (`CrossGenerate.Profile`, que muestrea la superficie por una línea) con el PK redondeado; no se escribe otro. [APP §45.7]
3. **Orden de los PK de Convertir Puntos como tcpMDT** (intervalo, singulares sin ordenar y final repetido) [Resolución del hueco 3]; la lectura (`TraFile`) ya tolera PK desordenados y los comandos nuevos los ordenan al consumirlos. Descartado: ordenar al escribir (fichero distinto del oráculo).
4. **Franja de regresión:** se calcula con la hipótesis que reproduzca `pun_a` (T0.3: se prueban |PK − PK corte| ≤ franja/2, ≤ franja y la distancia en planta a la perpendicular); si ninguna encaja, regla propia |PK − PK corte| ≤ franja/2 declarada como reserva [hueco 2].
5. **Interpolar** reúne los vértices de los dos cortes vecinos **sin quitar repetidos** y pondera la cota con el PK (extrapolación con el primer o último tramo del corte que no llega a esa distancia): es lo observado (33 = 17 + 16 vértices). Descartado: mezclar y deduplicar (no reproduce `interp_a`).
6. **Sección sencilla:** el talud corta el terreno por la **intersección geométrica de la recta del talud con el corte** (el terreno natural del `.TRA`); cota del eje fija con oráculo; rasante y peralte de fichero con los lectores `RasFile`/`PerFile` y casos construidos. Los códigos 0, 80, 119 y 139 salen de `CodSec.dat` (explanada, terraplén, desmonte).
7. **Perfiles dibujados:** primero el caso con vínculo (inverso exacto de `ITTRADIBUJAR`: (x − eje, cota del eje + (y − y del eje) / exageración) y el código del vértice original por orden) y después el de otro software por capas con las reglas del manual; sin oráculo, con dibujos construidos.
8. **Entrada manual:** una ventana WinForms con tabla propia (no el cuadro de propiedades), con la misma lógica de `CrossManual` que se prueba en el núcleo; en el CAD solo se muestra y se guarda.
9. **Un solo `Transaction`** por comando que escriba en el dibujo y **respaldo `.BAK`** si el fichero de salida existe (como en la 034a); estas conversiones **no escriben cabecera** [hueco 6].
10. **Puntos de entrada:** `PointService` (puntos de IM-Terra) y entidades `POINT`/bloques con cota; tcpMDT no ve los de IM-Terra, IM-Terra sí [clarificación 5].

## Riesgos
- **Deducir la franja** y el orden/duplicados de Convertir Puntos puede no cerrar con un solo oráculo; mitigación: reserva declarada.
- **Perfiles dibujados de otro software** sin oráculo: solo reglas del manual.
- **La ventana de la entrada manual** es la pieza de interfaz más pesada (foco, edición de celdas, atajos); mitigación: núcleo probado y ventana mínima.
- **BricsCAD:** diálogos de tcpMDT bloquean el puente; la sonda `ITPRUEBACONV` no usa tcpMDT.

## Estrategia de pruebas
| Prueba (`CoreTests`) | Oráculo | RF |
|---|---|---|
| Longitudinal: 99 PK, distancias, pendientes y código `Eje` | `lon_a.TRA` | RF-1 |
| Longitudinal sin puntos singulares: 0, 100, 200, 300 y distancias −10, −6, −2, 0, 4, 7 | `lon_b.TRA` | RF-1 |
| Puntos: PK, vértices por franja y anchura, códigos y orden | `pun_a.TRA` (`Demo1.pun`, `Eje1.EJE`) | RF-2 |
| Sección sencilla: cinco vértices por PK con taludes de terraplén y desmonte | `sec_a.TRA` (`Solera8.TRA`) | RF-3 |
| Interpolar: 5 cortes nuevos, 33 vértices en el PK 2,5, cota ponderada, originales intactos | `interp_a.TRA` | RF-4 |
| Planta: PK redondeados a 0,5 y vértices de la triangulación | `planta_a.TRA` (`Solera.SUP`, `Solera.EJE`) | RF-5 |
| Perfiles dibujados: ida y vuelta con `ITTRADIBUJAR` (vínculo) y por capas | Dibujos construidos | RF-6 |
| Entrada manual: insertar, sustituir, borrar, heredar código | `manual_a.TRA` y casos | RF-7 |
| Propiedades: interpolar en un PK existente no cambia el corte; la sección sencilla con peralte 0 es simétrica; longitudinal de cota constante da cortes horizontales | Propiedad | Criterio 2 |
| Rendimiento: 5 000 PK de un longitudinal y 20 000 puntos en ≤ 2 s | Sintético | RNF-2 |
| Sonda `ITPRUEBACONV` en BricsCAD V25 y un cuadro por comando | Informe `conv_probe.txt` | Criterio 4 |

## Dependencias y cambios de formato
Sin dependencias nuevas ni formatos nuevos (los `.TRA` se escriben con `TraFile`); sección `Transversales` de `config.xml` ampliada con las opciones de conversión.

## Orden de trabajo
1. **T0 — Oráculos y esqueleto** (pruebas en rojo): cargar los `.TRA` observados, opciones de cada conversión y firmas.
2. **T1 — Longitudinal** (`lon_a`, `lon_b`).
3. **T2 — Interpolar cortes** (`interp_a`).
4. **T3 — Sección sencilla** (`sec_a`, y casos con rasante y peralte).
5. **T4 — Puntos** (`pun_a`, deducción de la franja).
6. **T5 — Planta** (`planta_a`).
7. **T6 — Perfiles dibujados** (vínculo y por capas).
8. **T7 — Entrada manual** (núcleo y ventana).
9. **T8 — Comandos del CAD** (siete comandos, opciones, vistas previas; compila en V25).
10. **T9 — Interfaz:** panel con siete botones nuevos, `ITAYUDA` y README.
11. **T10 — Sonda `ITPRUEBACONV`** y recorrido en BricsCAD V25.
12. **T11 — Validación** (`VALIDACION_034c.md`) y la integración solo cuando se diga.
