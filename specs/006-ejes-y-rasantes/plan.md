# Plan 006 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Plan interno 006a — Núcleo de eje en planta y «Convertir polilínea a eje»

**Estado:** Hecha: 006a a 006d (22-23/11/2026)

## Enfoque
Núcleo puro en `src/IMTerra.Core/Axis/` (net46 + net8.0, sin CAD, C# 8 sin ValueTuple) y una capa fina de CAD en `src/IMTerra` (fuentes compartidas con nombres de AutoCAD; BricsCAD las copia con `BricsCad.map`). Mismo patrón que la 024: núcleo con pruebas primero, luego servicio CAD, comandos, cuadros con vista previa, cinta/menú/`ITAYUDA`/README, sonda en BricsCAD.

## Módulos (núcleo)
| Fichero | Contenido | RF |
|---|---|---|
| `Axis/AxisElement.cs` | `AxisElement` (Line/Arc: PK inicial, X, Y inicial, azimut inicial gon, longitud, radio con signo, centro) y `AxisKind` | RF-1 |
| `Axis/Axis.cs` | Lista de elementos + metadatos (nombre, PK inicial, velocidad, categoría); `Length`, `StartPk`, `EndPk`; invertir, desplazar PK, recortar | RF-1, RF-5 |
| `Axis/AxisBuilder.cs` | `FromVertices(x, y, bulge)` → eje + avisos (tangencia 0,0001 gon, quiebros D-C, vértices coincidentes, cerrada, autocorte); `InsertCurves(radio)` (T = R·tan(Δ/2), avisa si no cabe) | RF-1, RF-2, RF-3 |
| `Axis/AxisQuery.cs` | `PointAt(pk)` (punto, azimut, radio), `Project(x, y)` → PK + desplazamiento (D-D, prolongación en extremos), listado por intervalo | RF-4, RF-6 |
| `Axis/AxisEje.cs` | Conversión `Axis` ⇄ `EjeDocument` (un nodo por elemento, último nodo repite azimut, 8 decimales); rechaza clotoides con mensaje | RF-7 |
| `Axis/AxisReport.cs` | Texto del listado de elementos y de puntos por intervalo | RF-6 |
| `Axis/AxisChecksum.cs` | Suma de control (FNV-1a de vértices redondeados a 1e-6) | RF-10 |

Se reutiliza `EjeFile.ToText/Parse` sin cambios. Convención: azimut desde el Norte, horario, [0,400) gon; radio negativo = izquierda; desplazamiento positivo a la derecha.

## Módulos (CAD)
- `Cad/AxisService.cs`: leer polilínea (`Polyline` y `Polyline2d` con bulge) → vértices; crear la polilínea 2D en capa `EJE` con XDATA `INGEMISUR_TCP` (`CadUtil.SetXData`, tipo `EJE`: versión, nombre, PK inicial, azimut inicial, velocidad, categoría, ruta `.EJE`, nº de elementos, suma de control); reconstruir el eje desde una polilínea con XDATA y avisar de la inconsistencia; marcar tangencias en capa `ERROR_EJE`; borrar o conservar la original.
- `UI/AxisSettings.cs`: `AxisConvertOptions`, `AxisQueryOptions`, `AxisExportOptions`, `AxisSettings` (sección opcional `Axis` en `AppSettings`); categorías con prefijos «1. », «2. ».
- `Commands/AxisCommands.cs`: `ITEJE`, `ITEJEINFO`, `ITEJELISTAR`, `ITEJEEXPORTAR`, `ITEJEIMPORTAR` con `Run*` internos; una transacción por comando.
- `UI/PreviewsAxis.cs`: vistas previas exactas por tipo (conversión con curvas, consulta).
- `Cad/AxisProbe.cs`: `ITPRUEBAEJE` (informe en `ITCP_PRUEBA_SALIDA`).
- Ediciones: `Settings.cs`, `Previews.cs`, `CommandTable.cs` (panel «Ejes», `MenuTests` con 95 botones y títulos), `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/pruebas-bricscad.md`, `tests/CoreTests/Program.cs`.

## Decisiones técnicas y alternativas descartadas
1. **Representación en el dibujo:** polilínea 2D (un vértice por recta/curva, arco = bulge) + XDATA propio. *Descartado:* escribir el XDATA `MDT` (no decodificado); entidad propia/objeto personalizado (no portable a BricsCAD sin ObjectARX/BRX).
2. **Un vértice no tangente es quiebro** (D-C): se construye igual. *Descartado:* rechazar la conversión (no se ha observado qué hace tcpMDT; es más útil avisar).
3. **Geometría del eje como lista de elementos, no de puntos muestreados:** el PK y la proyección son exactos en arcos. *Descartado:* reutilizar `Alignment` de perfiles (discretiza arcos; pierde el radio).
4. **Proyección:** recorrer todos los elementos (O(n)) y quedarse con el más cercano; para RNF-2 (100 000 consultas sobre 10 000 elementos) la consulta por **PK** usa búsqueda binaria; la proyección de punto es O(n) y no entra en el RNF (se mide aparte; si fuese lenta, se añade un índice por cajas envolventes).
5. **Nodos `.EJE`:** un nodo por elemento más un último nodo con el azimut repetido (oráculos §31); radios con 8 decimales; cálculos en `double` sin redondeo (D-E).
6. **Opciones:** sección opcional `Axis` en `config.xml` (no cambia el formato existente).

## Estrategia de pruebas (primero)
`tests/CoreTests/AxisTests.cs`:
- Oráculos: `rectas_curvas.EJE` (4 vértices rectos, R = 200 → 6 nodos a 1 mm y 1e-6 gon) y `recta_arco_recta.EJE` (bulge 0,41421356 → 4 nodos); exportación idéntica en texto; `Eje1.EJE` se lee y reescribe sin cambios. Ruta por `ITCP_PRUEBAS25` (si falta, se omite con aviso, como en la 024).
- Propiedades: PK(punto(PK)) = PK; longitud = suma de elementos; invertir dos veces = original; desplazamiento de un punto del eje = 0; recortar conserva la geometría.
- Casos: tangencias, radio que no cabe, semicircunferencia, cerrada, proyección en arco y fuera de extremos, vértices coincidentes, PK inicial negativo, rechazo de clotoides al importar.
- Rendimiento (RNF-2): 10 000 elementos y 100 000 consultas de PK ≤ 2 s.
En BricsCAD V25: `ITPRUEBAEJE` y un comando con su cuadro; un solo `U` por comando.

## Fases e hitos (commits en `desarrollo_samuel`)
1. T0 Esqueleto del núcleo + pruebas de oráculos (rojas) → T1 `AxisBuilder`/`Axis` (RF-1, 2, 3).
2. T2 `AxisQuery` y `AxisReport` (RF-4, 6). T3 recorte/invertir/desplazar (RF-5). T4 `AxisEje` (RF-7).
3. T5 Ajustes y `AxisService` (RF-9, 10, 11). T6 Comandos + cuadros + vista previa. T7 Cinta, menú, `ITAYUDA`, README. T8 Sonda `ITPRUEBAEJE` y recorrido en BricsCAD. T9 Validación y `pr_006a.md`.

## Riesgos
- **Sin observar** vértices no tangentes, cerradas o autocortes en tcpMDT → se documentan como diferencias; opcional segunda observación corta antes de T1.
- **Rotura de net46** por tuplas/`Span`: usar clases.
- **Polilíneas 2D con ajuste de curva (spline)** y `Polyline2d`: se leen solo vértices de control; documentado.
- **XDATA grande/mal formado:** versión en el registro y lectura tolerante; si falla, se trata como polilínea sin eje.
- **AutoCAD sin probar** (solo API común, lo prueba Álvaro).

## Criterios de salida
Los de la spec (oráculos, propiedades, casos, sonda en BricsCAD, compila en V25 completa y mínima), con `CoreTests` sin fallos nuevos sobre los 11 conocidos.


---

# Plan interno 006b — Clotoides en el eje: adaptar a clotoide, adaptar a recta y `.EJE` con clotoides

**Estado:** Hecha: 006a a 006d (22-23/11/2026)

## Enfoque
Se amplía el núcleo de la 006a (`src/IMTerra.Core/Axis/`, net46 + net8.0, sin CAD, C# 8 sin ValueTuple) con un elemento **clotoide** y se reutilizan `PlanAxis`, `AxisQuery`, `AxisEdit`, `AxisReport`, `AxisEje` y `EjeFile` (que ya lee y escribe el parámetro A). La capa CAD amplía `AxisService` (versión 2 de los datos del eje) y añade dos comandos. Mismo patrón que 006a y 006c: pruebas primero con los oráculos de tcpMDT (`clot_A40_R100_A30.EJE` y `Ejemplo03\Eje1.EJE`), núcleo, servicio CAD, comandos con cuadro y vista previa, cinta/menú/`ITAYUDA`/README y una sonda en BricsCAD.

## Matemática (núcleo)
- **Clotoide** en el marco local del extremo de curvatura 0 (eje x = tangente, y hacia el centro): con `θ(s) = s²/(2A²)`, `x(s) = s·Σ (−1)ⁿ θ²ⁿ / ((4n+1)(2n)!)` e `y(s) = s·Σ (−1)ⁿ θ²ⁿ⁺¹ / ((4n+3)(2n+1)!)`; la curvatura en `s` es `s/A²` (radio `A²/s`). Convergencia con ≤ 20 términos hasta `θ = π`; sin integración numérica ni pasos acumulados (error ≪ 1 µm).
- **Clotoide de entrada** (curvatura 0 → 1/R): el punto a la distancia `s` es `P0 + Rot(az0)·(x(s), σ·y(s))`, con `σ = +1` a derechas y `−1` a izquierdas. **De salida** (1/R → 0): es la de entrada recorrida al revés desde su fin, de modo que `P(s) = Pfin + Rot(azfin)·(−x(t), σ·y(t))` con `t = L − s`; `Pfin` se obtiene del inicio con la misma fórmula en `t = L` (forma cerrada).
- **Adaptar a clotoide** en el vértice `V` entre dos rectas con ángulo de giro `Δ` y sentido `σ`, `R`, `L1 = A1²/R`, `L2 = A2²/R`: `τi = Li/(2R)`; desplazamiento `pi = yi(Li) − R(1 − cos τi)` y abscisa `mi = xi(Li) − R·sen τi` de cada clotoide; el **centro** del arco está a `R + p1` de la recta de entrada y a `R + p2` de la de salida (intersección de dos paralelas, valida el caso asimétrico); `TS = pie del centro sobre la recta de entrada − m1` y `ST = pie sobre la de salida + m2` (tangentes `T1 = |V − TS|`, `T2 = |ST − V|`); arco de ángulo `Δ − τ1 − τ2`. No cabe si ese ángulo es negativo, si `T1` supera la recta anterior o `T2` la posterior.
- **Adaptar a recta**: se toma el grupo contiguo (clotoide de entrada, arco y clotoide de salida, o solo el arco) alrededor del elemento señalado; las rectas vecinas se prolongan hasta su **intersección** `V` y los PK se recalculan; las rectas paralelas o ausentes dan error.
- **Proyección en la clotoide**: se busca el pie por muestreo grueso (8 intervalos) y refinado con bisección/Newton sobre `f(s) = (P(s) − Q)·T(s)` hasta 1e-9 m.

## Módulos (núcleo)
| Fichero | Contenido | RF |
|---|---|---|
| `Axis/Clothoid.cs` (nuevo) | `ClothoidMath`: series `x(s)`, `y(s)`, `θ(s)`; marco local → global (entrada y salida); proyección | RF-1, RF-6 |
| `Axis/AxisElement.cs` | `AxisKind.Clothoid`; campos `ClothoidA` y `Entering`; `Radius` = radio del extremo curvo (con signo); `PointAt`, `EndAzimuth` y radio en `s` para la clotoide | RF-1 |
| `Axis/AxisQuery.cs` | `PointAt` con radio instantáneo; `Project` con el pie sobre clotoides | RF-6 |
| `Axis/AxisEje.cs`, `PlanAxis.cs` | `ToNodes` con A (entrada: A y R; salida: A y R = 0) y `FromDocument` con clotoides, coherencia nodo a nodo (1 mm, 1e-5 gon), clotoide de salida con el radio del elemento anterior, clotoide entre curvas rechazada | RF-2, RF-7 |
| `Axis/AxisClothoid.cs` (nuevo) | `Insert(axis, vértice, R, A1, A2 o L1, L2)` y `ToLine(axis, elemento)`; avisos «no cabe» con ángulo, tangente y longitud | RF-3, RF-4, RF-5 |
| `Axis/AxisEdit.cs` | `Reverse` con clotoides (entrada ↔ salida); `Trim` dentro de una clotoide: error claro | RF-1 |
| `Axis/AxisReport.cs` | Filas «Clotoide» (A, L, radios) y puntos singulares TS, SC, CS, ST | RF-8 |
| `Axis/AxisChecksum.cs` | Sin cambios (suma de los vértices dibujados) | RF-10 |

## Módulos (CAD)
- `Cad/AxisService.cs`: `VerticesOf` con las clotoides **discretizadas** cada `ClothoidInterval` (1 m por defecto) y **datos extendidos versión 2**: a los campos de la versión 1 se añaden el número de elementos, el primer punto (X, Y) y el azimut, y por elemento `tipo, longitud, radio, A` (30 bytes); la geometría se encadena desde el primer punto (lectura de la v1 intacta: se reconstruye de los vértices). Si hay más de 400 elementos se avisa y no se guarda en el dibujo.
- `Commands/AxisCommands.cs`: `ITEJECLOTOIDE` (eje, punto cerca del vértice, radio, dato A o longitud de entrada y de salida) e `ITEJERECTA` (eje, punto sobre la curva); ambos redibujan el eje (borran el anterior y crean el nuevo con el mismo nombre, capa y ruta del `.EJE`; casilla «Actualizar el .EJE exportado»); `ITEJEIMPORTAR`/`ITEJEEXPORTAR`/`ITEJEINFO`/`ITEJELISTAR` pasan a admitir clotoides sin cambios de interfaz; internas `RunClothoid`/`RunToLine`.
- `UI/AxisSettings.cs`: `AxisClothoidOptions`, `AxisToLineOptions`; `Axis.ClothoidInterval` (sección opcional `Axis` de `config.xml`).
- `UI/PreviewsAxis.cs`: vista previa con dos rectas, el vértice, la clotoide de entrada (azul), el arco (verde) y la de salida (naranja), TS, SC, CS, ST y las tangentes `T1` y `T2`.
- `Cad/ClothoidProbe.cs`: `ITPRUEBACLOT` (informe en `ITCP_PRUEBA_SALIDA`, `clotoide_probe.txt`).
- Ediciones: `Settings.cs`, `Previews.cs`, `CommandTable.cs` (panel «Ejes» con 7 botones; 104 en total en `MenuTests`), `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/pruebas-bricscad.md`, `tests/CoreTests/Program.cs`.

## Decisiones técnicas y alternativas descartadas
1. **Serie de potencias exacta** en lugar de integrar por pasos o de aproximar con arcos: error ≪ 1 µm sin acumulación. *Descartado:* integración numérica (acumula error) y discretizar el eje en arcos (no es una clotoide).
2. **Salida como entrada al revés**: una sola función de cálculo y formas cerradas en ambas. *Descartado:* integrar la salida desde el inicio.
3. **Centro del arco con dos paralelas (`R + p1`, `R + p2`)**: sirve para clotoides distintas, que es lo observado (A 40 y A 30). *Descartado:* la fórmula simétrica con `tan(Δ/2)` (solo vale con A1 = A2).
4. **Elementos encadenados en XDATA** (decisión D-B de Samuel): 30 bytes por elemento y la geometría sale de encadenar; al leer un `.EJE` con coherencia de 1 mm el eje se rehace desde el primer nodo y se puede desviar de los nodos en ese orden. *Descartado:* guardar X, Y y azimut por elemento (66 bytes; solo 240 elementos).
5. **Criterio «no cabe»** (D-E): arco negativo o tangente mayor que la recta disponible. La 006a usa la mitad del tramo para las curvas del `ITEJE`; aquí cada recta se acorta de verdad en su extremo, así que el límite natural es la recta completa. Queda como duda anotada hasta ver el solape exacto de tcpMDT.
6. **Clotoide entre curvas y aislada fuera** (D-A): el `.EJE` no tiene ejemplo; se rechazan con mensaje.
7. **Recortar dentro de una clotoide** no se admite (el trozo no es una clotoide de curvatura 0 en un extremo).

## Estrategia de pruebas (primero)
`tests/CoreTests/ClothoidTests.cs`, `ClothoidQueryTests.cs`, `ClothoidEjeTests.cs`:
- **Oráculos:** desde las rectas de `_pruebas\Eje1.EJE`, `Insert` en el vértice de PK 82,536 con A = 40, R = 100, A = 30 reproduce los 9 nodos de `clot_A40_R100_A30.EJE` a 1 mm y 1e-6 gon (y L = 16 y 9 m, arco 6,9986 m); `Ejemplo03\Eje1.EJE` (14 nodos, 3 clotoides) se lee sin avisos de coherencia y se reescribe con los mismos campos; `ToLine` tras `Insert` devuelve el eje original. Rutas por `ITCP_PRUEBAS25` y `ITCP_EJEMPLOS25` (se omiten con aviso si faltan).
- **Propiedades:** `L = A²/|R|`; azimut y curvatura continuos en TS, SC, CS y ST (1e-9); PK(punto(PK)) = PK a lo largo de todo el eje con clotoides; proyección de un punto del eje desplazado ±5 m con desplazamiento ±5; clotoide frente a una integración numérica de referencia (Simpson con 10⁶ pasos): error < 1 µm hasta θ = 1 rad y < 1 mm en 1 km; invertir dos veces = original; ida y vuelta del `.EJE`.
- **Casos:** no cabe (ángulo y tangente), arco de longitud 0, giro a derechas, A ↔ L, A1 ≠ A2, vértice junto a un arco o clotoide, recta de 0,033 m, `-0.00000000`, PK inicial ≠ 0, clotoide entre curvas rechazada, `Trim` en clotoide.
- **Rendimiento (RNF-2):** 10 000 elementos y 100 000 consultas ≤ 2 s.
En BricsCAD V25: `ITPRUEBACLOT` y un comando con su cuadro; un solo `U` por comando (comprobando desde la interfaz).

## Fases e hitos (commits en `desarrollo_samuel`)
1. T0 Pruebas de oráculos (rojas) y esqueleto `Clothoid.cs`/`AxisClothoid.cs`/elemento → T1 matemática de la clotoide y `AxisElement` (RF-1).
2. T2 Consultas y proyección con clotoides (RF-6). T3 `.EJE` con clotoides: nodos y coherencia (RF-2, RF-7). T4 Adaptar a clotoide y a recta (RF-3, RF-4, RF-5). T5 Invertir, recortar y listado (RF-1, RF-8).
3. T6 Servicio CAD: dibujo discretizado y datos versión 2 (RF-10) y ajustes (RF-12). T7 Comandos y cuadros con vista previa (RF-9, RF-11). T8 Cinta, menú, `ITAYUDA`, README. T9 Sonda `ITPRUEBACLOT` y recorrido en BricsCAD. T10 Validación y `pr_006b.md`.

## Riesgos
- **Sin observar en tcpMDT:** solape exacto, giro a derechas, *Adaptar a Recta* de un grupo y clotoide entre curvas → se documentan como diferencias; opcional observación corta de *Adaptar a Recta* y del giro a derechas antes de T4.
- **Ocho arcos de los ejemplos** con `L ≠ |R|·Δaz` (posibles arcos entre dos clotoides): si `Ejemplo03` tuviera alguno, la lectura avisa de incoherencia; se anota y no se corrige.
- **Datos versión 2:** los ejes de la 006a siguen leyéndose igual (versión 1); un eje v2 abierto con una versión antigua de IM-Terra se tomaría como polilínea sin datos.
- **Tamaño del XDATA** (≤ 16 KB): límite de 400 elementos con aviso.
- **Proyección en clotoides:** convergencia de Newton cerca del vértice de curvatura nula; se acota con bisección.
- **net46:** sin tuplas ni `Span`; clases.
- **AutoCAD sin probar** (solo API común; lo prueba Álvaro).

## Criterios de salida
Los de la spec (oráculos, propiedades, casos, sonda en BricsCAD, compila en V25 completa y mínima), con `CoreTests` sin fallos nuevos sobre los 11 conocidos.


---

# Plan interno 006c — Rasante: acuerdos verticales, cota roja y dibujo sobre el perfil

**Estado:** Hecha: 006a a 006d (22-23/11/2026)

## Enfoque
Núcleo puro en `src/IMTerra.Core/Grade/` (net46 + net8.0, sin CAD, C# 8 sin ValueTuple) y capa CAD en `src/IMTerra` (fuentes compartidas; BricsCAD las copia con `BricsCad.map`). Mismo patrón que la 006a: pruebas primero con los oráculos de tcpMDT, luego servicio CAD, comandos, cuadros con vista previa, cinta/menú/`ITAYUDA`/README y una sonda en BricsCAD. Se reutiliza `RasFile` (sin cambios de formato), `Alignment.ZAt` para el terreno, `ProfileDrawer` (con una ampliación pequeña) y `PlanAxis` para la planta.

## Módulos (núcleo)
| Fichero | Contenido | RF |
|---|---|---|
| `Grade/GradeVertex.cs` | `GradeVertex` (PK, cota, `GradeCurve` None/Parabolic/Circular, Kv o radio, tangente, flecha, `HasExit`, Kv y tangente de salida), `GradeIssue` (aviso con PK y valor) | RF-1 |
| `Grade/GradeLine.cs` | Lista de vértices + metadatos (nombre, tipo por defecto); `StartPk`, `EndPk`, pendientes de tramo, puntos de tangencia | RF-1 |
| `Grade/GradeCurves.cs` | Relaciones Kv↔T↔F y R↔T↔F (parabólico y circular), con la pendiente de entrada y de salida; resolución en los dos sentidos | RF-2 |
| `Grade/GradeQuery.cs` | `ElevationAt(pk)` y `SlopeAt(pk)` (búsqueda binaria; rectas, parábola, circular como parábola de parámetro R, asimétrico como el listado), puntos singulares | RF-3 |
| `Grade/GradeCheck.cs` | Validación: PK crecientes, extremos sin acuerdo, solapes con PK y valor, pendiente máxima | RF-4 |
| `Grade/GradeEdit.cs` | Insertar, borrar, mover, cambiar acuerdo (Kv, radio, T, F), punto de paso, desplazar PK, desplazar cotas, invertir | RF-5 |
| `Grade/GradeReport.cs` | Listado (vértices, tangencias, intervalo, distancias) y cota roja (terreno ± signo, máximos) | RF-6 |
| `Grade/GradeBuild.cs` | Rasante desde vértices PK/cota con acuerdo por defecto y «acuerdo automático»; desde un terreno (`ProfilePoint`); conversión de coordenadas de perfil (`ProfileFrame`) | RF-7 |
| `Grade/GradeRas.cs` | `GradeLine` ⇄ `RasDocument` (2/6/8 campos, `P`/`C`) | RF-1 |
| `Grade/GradeChecksum.cs` | Suma de control de los vértices de la polilínea (reutiliza la lógica de `AxisChecksum`) | RF-11 |

Convenciones: pendiente en tanto por uno (como el listado de tcpMDT); cota de rasante = línea ∓ flecha en los vértices con acuerdo; terraplén positivo.

## Módulos (CAD)
- `Cad/ProfileDrawer.cs` (ampliación de la 016): etiqueta la polilínea del terreno del perfil con XDATA tipo `PERFIL` (origen, cota de referencia, exageración, PK inicial, longitud, altura de texto, filas de guitarra); función para **añadir filas a la guitarra** (COTA RASANTE, COTA ROJA, PENDIENTE) bajo las existentes. Sin cambiar el aspecto de los perfiles actuales.
- `Cad/GradeService.cs`: leer el marco de un perfil (`ProfileFrame` desde el XDATA), dibujar la rasante (polilínea `PERLONG-RASANTE` con muestreo de acuerdos, rótulos, tramos en rojo), guardarla con XDATA `RASANTE`, reconstruirla y avisar de la inconsistencia, borrar la dibujada, filas de guitarra.
- `UI/GradeSettings.cs`: `GradeDefineOptions`, `GradeEditOptions`, `GradeListOptions`, `GradeImportOptions`, `GradeExportOptions`, `GradeTerrainOptions`, `GradePlanOptions`, `GradeSettings` (sección opcional `Grade` en `AppSettings`; categorías con prefijos «1. », «2. »).
- `Commands/GradeCommands.cs`: `ITRASDEFINIR`, `ITRASEDITAR`, `ITRASLISTAR`, `ITRASIMPORTAR`, `ITRASEXPORTAR`, `ITRASTERRENO`, `ITRASPLANTA` con `Run*` internos; una transacción por comando.
- `UI/PreviewsGrade.cs`: vista previa con una rasante de muestra (vértices, acuerdo parabólico o circular, tangentes, cota roja sombreada y pendiente máxima).
- `Cad/GradeProbe.cs`: `ITPRUEBARAS` (informe en `ITCP_PRUEBA_SALIDA`, `rasante_probe.txt`).
- Ediciones: `Settings.cs`, `Previews.cs`, `CommandTable.cs` (panel «Rasantes», `MenuTests` con 102 botones y la lista de títulos), `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/pruebas-bricscad.md`, `tests/CoreTests/Program.cs`.

## Decisiones técnicas y alternativas descartadas
1. **Circular = parábola de parámetro R** entre los puntos de tangencia, con T y F del círculo: reproduce 10 cotas a 1 mm. *Descartado:* círculo exacto (con 3 decimales no se distingue y contradice la pendiente lineal observada).
2. **Asimétrico como el listado de tcpMDT** (D-B): una sola ruta de evaluación; Kv 2 y T 2 viajan en el modelo y el `.RAS`. *Descartado:* modelo físico de dos ramas (no coincide con lo observado).
3. **Marco del perfil en XDATA de la polilínea del terreno** (D-D): la rasante no depende de leer coordenadas del dibujo. *Descartado:* pedir origen, cota de referencia y exageración al usuario en cada comando (error frecuente) y deducirlos de los textos de la guitarra (frágil).
4. **Una sola polilínea de rasante** con muestreo (D-F). *Descartado:* dibujar arcos (una parábola no es un arco) y la «previa» de tcpMDT.
5. **Solape por tangentes** (`T_i + T_{i+1} ≤ distancia`): si tcpMDT mide la tangente sobre la rasante y no en horizontal, difiere en ~0,03 m (duda anotada); se documenta en la validación.
6. **Edición por PK en un cuadro**, no gráfica: es lo que fija la spec (fuera de alcance la edición con el ratón).
7. **Cota roja** con el primer terreno del perfil e interpolación lineal (`Alignment.ZAt`); los NaN se saltan.
8. **Acuerdo por punto de paso:** se resuelve en cerrado (Kv tal que la parábola pasa por (PK, cota)); queda marcado como **no observado** en tcpMDT.

## Estrategia de pruebas (primero)
`tests/CoreTests/GradeTests.cs`, `GradeQueryTests.cs`, `GradeEditTests.cs`, `GradeFilesTests.cs`:
- **Oráculos:** `Solera.RAS` reconstruido desde PK, cota y Kv y escrito byte a byte idéntico; cotas del listado de tcpMDT (PK 50 → 1233,809; 100 → 1233,331; 300 → 1234,893; tangencias 13,739 y 28,315; cota del vértice 315,143 → 1235,000 y pendiente −0,00297406); las 21 filas del §32 de `Rasante_circular_asimetrica.RAS` (circular y asimétrico «como tcpMDT»); `Eje1.RAS` (36 vértices) generado desde `Eje1.LON`. Rutas por `ITCP_PRUEBAS25` (se omiten con aviso si falta).
- **Propiedades:** pendiente continua y cota continua en las tangencias (1e-5 en el circular); `T`/`F`/`Kv` consistentes en los dos sentidos; invertir dos veces = original; desplazar PK y cotas conmutan; cota roja = rasante − terreno.
- **Casos:** solape (con PK y valor), PK repetido o decreciente, extremos con acuerdo, pendiente máxima, punto de paso, rasante de 2 vértices, Δi = 0, 2/6/8 columnas, acuerdo automático.
- **Rendimiento (RNF-2):** 1 000 vértices y 100 000 evaluaciones ≤ 2 s.
En BricsCAD V25: `ITPRUEBARAS` y un comando con su cuadro; un solo `U` por comando (comprobando desde la interfaz, no por el puente).

## Fases e hitos (commits en `desarrollo_samuel`)
1. T0 Esqueleto del núcleo + pruebas de oráculos → T1 modelo, relaciones Kv/T/F y evaluación (RF-1, 2, 3).
2. T2 Validaciones (solapes, pendiente máxima) y listado con cota roja (RF-4, 6). T3 Edición (RF-5). T4 Construcción desde vértices, terreno y marco del perfil + `.RAS` (RF-7).
3. T5 Ampliación de `ProfileDrawer` (XDATA del perfil y filas de guitarra) y ajustes (RF-8, RF-12). T6 `GradeService` y dibujo (RF-10, RF-11). T7 Comandos y cuadros con vista previa (RF-9). T8 Cinta, menú, `ITAYUDA`, README. T9 Sonda `ITPRUEBARAS` y recorrido en BricsCAD. T10 Validación y `pr_006c.md`.

## Riesgos
- **Sin observar en tcpMDT:** dibujo del asimétrico, solape exacto, cota roja con terreno, punto de paso y rasante automática → se documentan como diferencias; opcional observación corta de *Dibujar Rasante* antes de T6.
- **Cambio en la 016:** el XDATA del perfil no debe alterar el dibujo ni las pruebas existentes; se valida con `ITPERLON` y la sonda de la 016.
- **Guitarra:** añadir filas debajo de una guitarra ya dibujada exige conocer sus filas y su altura (XDATA del perfil); los perfiles anteriores se rechazan con un mensaje.
- **Tamaño del XDATA** (≤ 16 KB): límite de 250 vértices con aviso.
- **net46:** sin tuplas ni `Span`; clases.
- **AutoCAD sin probar** (solo API común, lo prueba Álvaro).

## Criterios de salida
Los de la spec (oráculos, propiedades, casos, sonda en BricsCAD, compila en V25 completa y mínima), con `CoreTests` sin fallos nuevos sobre los 11 conocidos.


---

# Plan interno 006d — Alineaciones tipadas del eje: fija, giratoria y móvil, y su solucionador

**Estado:** Hecha: 006a a 006d (22-23/11/2026)

## Enfoque
Núcleo puro en `src/IMTerra.Core/Axis/` (net46 + net8.0, sin CAD, C# 8 sin ValueTuple) que reutiliza `PlanAxis`/`AxisElement` (rectas, arcos y clotoides de la 006a/006b), `AxisClothoid`/`ClothoidMath` y `EjeFile` (que ya conserva el bloque de alineaciones como líneas sin interpretar). La capa CAD amplía `AxisService` (versión 3 de los datos del eje) y añade 5 comandos con cuadro y vista previa. Mismo patrón que 006a/b/c: **pruebas primero con los oráculos de tcpMDT**, núcleo, servicio CAD, comandos, cinta/menú/`ITAYUDA`/README y una sonda en BricsCAD. Como el solucionador no está documentado, la primera tarea es un **análisis numérico del oráculo** (T0) que fija las ecuaciones antes de programarlas.

## Cómo se entiende el oráculo (análisis a mano de `Ejemplo13\resultados\Eje1.EJE`; se valida en T0)
Las 9 alineaciones y los 14 nodos cuadran con este modelo:
- **Fija 2P1R = un lugar geométrico**, no un tramo: con radio 0 es la **recta** que pasa por P1 y P2; con radio R ≠ 0 es la **circunferencia de radio |R| que pasa por P1 y P2** (signo = sentido). Los extremos del tramo **no son P1 y P2**: los fijan los vecinos (en la alineación 1, P2 está a 28,69 m del inicio del arco y el arco llega a 34,79 m; en la 5, P1 y P2 son puntos interiores del arco). A1 y A2 son las clotoides de entrada y de salida de la fija.
- **Giratoria** (R, A1, A2, punto de paso Q): circunferencia de radio |R| **tangente a la alineación anterior** (recta, o circunferencia con signo contrario) que **pasa por Q**; la clotoide de salida se acopla a la siguiente alineación fija y **A2 sale del cálculo** (en `Eje1_recalculado.EJE` el A2 de la primera giratoria cambia de 48,3196 a 48,3236: no es un dato libre).
- **Móvil** (R, A1 = A2 = 0): circunferencia de radio |R| **tangente a las circunferencias de la fija anterior y de la siguiente**; con dos soluciones, la de desarrollo más corto. Las longitudes de las dos vecinas se ajustan.
- **Verificación aritmética de los nodos:** `L = A²/R` en las 5 clotoides (63,865; 51,884; 22,787; 45,314; 34,79 → 98,655), arcos con `L = R·Δazimut` (38,197; 118,816; 83,136; 19,675 …) y rectas con el azimut de P1→P2 (56,234 gon; 129,429; 86,5).

## Módulos (núcleo)
| Fichero | Contenido | RF |
|---|---|---|
| `Axis/AxisAlignment.cs` (nuevo) | `AxisAlignment` (`AlignmentKind` Fixed/Rotating/Mobile; X1 Y1 X2 Y2, radio, A1, A2, retranqueo o distancia, punto de paso), `AlignmentLines` (de y a las líneas del bloque: códigos 10/30/20, orden de campos, tabuladores, 6 decimales) | RF-1 |
| `Axis/AlignmentGeometry.cs` (nuevo) | Lugares geométricos `Locus` (recta o circunferencia por dos puntos y radio), intersecciones y tangencias recta–circunferencia y circunferencia–circunferencia (interna y externa), clotoide de unión recta ↔ circunferencia (centro a `R + p` de la recta) | RF-2 a RF-4 |
| `Axis/AlignmentSolver.cs` (nuevo) | `Solve(alignments, startPk, startX…)` → `PlanAxis`: orden de resolución (fijas, luego giratorias y móviles con sus vecinas), unión de clotoides, A2 de la giratoria por bisección, elección de la solución más corta, avisos y errores con los textos de tcpMDT | RF-2 a RF-6 |
| `Axis/PlanAxis.cs` | Lista `Alignments` (vacía si el eje viene de elementos); `Clone` | RF-7 |
| `Axis/AxisEje.cs` | `FromDocument` conserva las alineaciones (sustituye el aviso «se ignoran…» por su lectura; códigos desconocidos se conservan como texto); `ToDocument` escribe nodos y bloque; la lectura **no recalcula** (usa los nodos del fichero) | RF-7 |
| `Axis/AxisClothoid.cs` | `Insert`/`ToLine` sin alineaciones tras la edición: `Alignments.Clear()` y aviso | RF-8 |

Convenciones: azimut en gon desde el Norte, radio positivo = derechas (006a); tolerancias de continuidad 1 mm y 1e-4 gon (igual que tcpMDT, ≈ 3 mm entre sus propios recálculos).

## Módulos (CAD)
- `Cad/AxisService.cs`: **datos extendidos versión 3**: a los de la versión 1 (nombre, PK inicial, azimut, velocidad, categoría, ruta del `.EJE`, número de elementos, suma de control de los vértices dibujados) se añaden el primer punto y, por alineación, `tipo, X1, Y1, X2, Y2, radio, A1, A2, retranqueo o distancia, X, Y` (≈ 80 bytes; máximo 150); al cargar se **recalcula** el eje con `AlignmentSolver` (los de la versión 1 y 2 se leen igual). Aviso «Inconsistencia entre los vértices» si la polilínea se ha deformado (se usan los datos guardados). Si hay más de 150 alineaciones se avisa y no se guarda.
- `Commands/AxisCommands.cs` (o `AlignmentCommands.cs`): `ITALINCALCULAR` (eje del dibujo o `.EJE`; recalcula y redibuja; opción de reescribir el `.EJE`), `ITALINLISTAR` (alineaciones y elementos, consola y fichero), `ITALINEDITAR` (alineación por número: tipo, radio, A1, A2, puntos, retranqueo o distancia; recalcula), `ITALINEXPORTAR` e `ITALINIMPORTAR` (`.EJE` con alineaciones); internas `Run*`; una transacción por comando. `ITEJECLOTOIDE`/`ITEJERECTA` avisan de que eliminan las alineaciones.
- `UI/AxisSettings.cs`: `AlignCalcOptions`, `AlignListOptions`, `AlignEditOptions`, `AlignExportOptions`, `AlignImportOptions` y su subsección en `Axis`.
- `UI/PreviewsAxis.cs`: vista previa con una fija recta, una giratoria y otra fija (el arco de la giratoria, su punto de paso y las clotoides), con los datos de R, A1, A2 y el desarrollo.
- `Cad/AlignmentProbe.cs`: `ITPRUEBAALIN` (informe en `ITCP_PRUEBA_SALIDA`, `alineaciones_probe.txt`).
- Ediciones: `Settings.cs`, `Previews.cs`, `CommandTable.cs` (panel nuevo «Alineaciones», 5 botones; 109 en total en `MenuTests`), `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/pruebas-bricscad.md`, `tests/CoreTests/Program.cs`.

## Ajustes que este plan pide a la spec (a aprobar con el plan)
1. **RF-4 (móvil) y clotoides entre curvas:** una clotoide entre dos circunferencias es la «clotoide entre curvas», fuera de alcance de la 006b y sin ejemplo. La móvil se resuelve con **A1 = A2 = 0** (tangente directa a las dos circunferencias, como en el oráculo); con A ≠ 0 se da el error «Móvil con clotoides: no se admite todavía» y se anota. La **giratoria** y la **fija** admiten clotoides solo contra una **recta** (A1 si la anterior es recta; A2 si la siguiente es recta), como en el oráculo.
2. **RF-3 (giratoria):** A2 es **resultado** del cálculo (no un dato libre); si el dato de entrada es distinto se sustituye y se avisa del valor calculado.
3. **Distancia al punto de paso** de la giratoria: se admite el campo, pero sin oráculo (siempre 0); se resuelve como desplazamiento del punto de paso sobre la normal de la circunferencia y queda marcada como no contrastada.

## Decisiones técnicas y alternativas descartadas
1. **Resolver con geometría analítica** (lugares geométricos + tangencias + clotoide de unión con `R + p`) en vez de reproducir la iteración de tcpMDT: coincide con el oráculo a ≲ 5 mm y es determinista (D-E). *Descartado:* intentar copiar el algoritmo iterativo (no documentado; la diferencia consigo mismo ya es de 3 mm).
2. **A2 de la giratoria por bisección** sobre la condición «centro a `R + p(A)` de la recta siguiente» (`p` crece con A de forma monótona): robusto y sin derivadas. *Descartado:* Newton (puede divergir con A pequeñas).
3. **El eje se recalcula al cargar** y solo se guardan las alineaciones (D-C): 80 bytes por alineación frente a 30 por elemento y siempre coherentes. *Descartado:* guardar los elementos además (dos fuentes de verdad).
4. **La lectura de un `.EJE` no recalcula**: usa los nodos del fichero (que son los que ve tcpMDT) y conserva las alineaciones para recalcular cuando se pida; así un `.EJE` leído y reescrito sale idéntico.
5. **Solución más corta de la móvil** por desarrollo total (arcos de las dos vecinas + móvil) cuando hay dos tangencias posibles (REF); la otra solución («Móvil Especial») fuera de alcance.
6. **Sin XDATA `MDT`**: igual que la 006a (D-A): no está decodificado.

## Estrategia de pruebas (primero)
`tests/CoreTests/AlignmentTests.cs` y `AlignmentSolverTests.cs`:
- **T0, análisis del oráculo (rojas → verdes en T2–T4):** dados los 9 registros de `Ejemplo13\resultados\Eje1.EJE`, `AlignmentSolver.Solve` reproduce los **14 nodos** del original y de `_pruebas\Eje1_recalculado.EJE` a **5 mm y 1e-4 gon**, con A2 de las giratorias dentro de 0,01 (`ITCP_EJEMPLOS25` e `ITCP_PRUEBAS25`; se omiten con aviso si faltan). Antes se escriben las comprobaciones intermedias que localizan el fallo: lugar geométrico de cada fija (distancia de P1 y P2 al arco, azimut de la recta), tangencia de la giratoria con la anterior, paso por Q y tangencia de la móvil con las dos circunferencias.
- **Bloque `.EJE`:** el bloque de `Ejemplo13\resultados\Eje1.EJE` se lee y se reescribe **idéntico** (también el de `Eje1_recalculado.EJE`).
- **Propiedades:** continuidad (1 mm, 1e-4 gon), paso por Q (1 mm), tangencia de la móvil, solución más corta, recalcular dos veces da lo mismo, A de las fijas respetados, `L = A²/R`.
- **Casos:** móvil con dos soluciones, sin solución por radio y por solape, giratoria entre dos rectas (sin solución), punto de paso perdido, fija con retranqueo, eje de una alineación, códigos desconocidos conservados, valores vacíos, PK inicial ≠ 0.
- **Rendimiento (RNF-2):** 200 alineaciones en ≤ 2 s.
En BricsCAD V25: `ITPRUEBAALIN` y un comando con su cuadro; un solo `U` por comando (desde la interfaz).

## Fases e hitos (commits en `desarrollo_samuel`)
1. T0 **Análisis del oráculo** (comprobaciones intermedias en rojo y notas de las ecuaciones) + esqueleto → T1 modelo y bloque del `.EJE` (RF-1, RF-7).
2. T2 Lugares geométricos, tangencias y clotoide de unión (RF-2). T3 Giratoria (RF-3). T4 Móvil y recálculo completo contra el oráculo (RF-4, RF-5). T5 Errores y avisos de tcpMDT, edición que elimina alineaciones (RF-6, RF-8).
3. T6 Servicio CAD: datos versión 3 y recálculo al cargar, ajustes (RF-10, RF-11). T7 Comandos y cuadros con vista previa (RF-9). T8 Cinta, menú, `ITAYUDA`, README. T9 Sonda `ITPRUEBAALIN` y recorrido en BricsCAD. T10 Validación y `pr_006d.md`.

## Riesgos
- **Algoritmo no documentado:** si el modelo de T0 no reproduce algún nodo a 5 mm se **para y se consulta a Samuel** (opción: observar en tcpMDT la edición de una giratoria o de una fija); no se inventa.
- **Soluciones múltiples** (giratoria y móvil): la elección se valida con el oráculo; el resto de casos se documenta como diferencia.
- **Solo tres tipos y clotoides solo contra rectas:** limita lo que se puede recalcular; un `.EJE` con acopladas u otros códigos se lee y se conserva, pero no se recalcula (aviso).
- **Tolerancia:** el propio tcpMDT difiere de sí mismo ≈ 3 mm; si el recálculo propio queda a 4-5 mm del original no hay forma de decidir cuál es «correcto».
- **Tamaño del XDATA** (≤ 16 KB): 150 alineaciones.
- **net46:** sin tuplas ni `Span`; clases.
- **AutoCAD sin probar** (solo API común; lo prueba Álvaro).

## Criterios de salida
Los de la spec (oráculos, propiedades, casos, sonda en BricsCAD, compila en V25 completa y mínima), con `CoreTests` sin fallos nuevos sobre los 11 conocidos.
