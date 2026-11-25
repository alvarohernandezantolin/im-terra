# Tareas 006 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Tareas internas 006a — Núcleo de eje en planta y «Convertir polilínea a eje»

**Estado:** Hecha: 006a a 006d (22-23/11/2026)
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel`. Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los 11 conocidos) y marcar aquí.

## T0 — Esqueleto y pruebas de oráculos (rojas)
- [x] T0.1 Crear `AxisElement`, `Axis` y firmas vacías de `AxisBuilder`/`AxisQuery`/`AxisEje` en `IMTerra.Core/Axis/` (compila en net46 y net8.0). (RNF-1)
- [x] T0.2 `tests/CoreTests/AxisTests.cs` con los oráculos `rectas_curvas.EJE` y `recta_arco_recta.EJE` y `Eje1.EJE` (ida y vuelta); registrar en `Program.cs`; omitir con aviso si falta `ITCP_PRUEBAS25`. (Criterio 1)

## T1 — Construcción del eje
- [x] T1.1 `AxisBuilder.FromVertices`: PK, coordenadas, azimut (gon), longitud y radio con signo por elemento. (RF-1)
- [x] T1.2 Comprobación de tangencias (0,0001 gon), quiebros (D-C), vértices coincidentes, cerrada y autocorte, con avisos. (RF-2, RF-11)
- [x] T1.3 `InsertCurves(radio)`: arco tangente T = R·tan(Δ/2), aviso si no cabe; oráculo de 6 nodos. (RF-3)
- [x] T1.4 Casos: arco de bulge enorme/semicircunferencia, PK inicial negativo. Commit.

## T2 — Consultas y listado
- [x] T2.1 `PointAt(pk)` (punto, azimut, radio) con búsqueda binaria. (RF-4)
- [x] T2.2 `Project(x, y)` con desplazamiento con signo, proyección en arcos, prolongación en extremos, equidistantes y centro de arco (D-D). (RF-4)
- [x] T2.3 `AxisReport`: listado de elementos y de puntos por intervalo de PK. (RF-6)
- [x] T2.4 Propiedades: PK(punto(PK)) = PK; desplazamiento 0 en el eje; longitud = suma. Rendimiento RNF-2. Commit.

## T3 — Edición
- [x] T3.1 Invertir (dos veces = original), desplazar PK inicial y recortar a [PK1, PK2] conservando la geometría. (RF-5) Commit.

## T4 — `.EJE`
- [x] T4.1 `AxisEje`: Axis → `EjeDocument` (cabecera `* categoría velocidad 0`, un nodo por elemento, último repite azimut, 8 decimales); texto idéntico al oráculo. (RF-7)
- [x] T4.2 `.EJE` → Axis para rectas y arcos; rechazo de clotoides con mensaje. (RF-7) Commit.

## T5 — Ajustes y servicio CAD
- [x] T5.1 `AxisChecksum` y `AxisSettings` (sección opcional `Axis`) en `Settings.cs`. (RF-10, RF-11)
- [x] T5.2 `AxisService`: leer polilínea (con bulge), crear la polilínea 2D en capa `EJE` con XDATA `INGEMISUR_TCP`, conservar o sustituir la original, capa `ERROR_EJE`, aviso de inconsistencia. (RF-9, RF-10) Compila en BricsCAD V25 (completa y mínima). Commit.

## T6 — Comandos y cuadros
- [x] T6.1 `ITEJE` con cuadro y vista previa (`PreviewsAxis`), una transacción. (RF-8, RF-9)
- [x] T6.2 `ITEJEINFO` e `ITEJELISTAR`. (RF-8)
- [x] T6.3 `ITEJEEXPORTAR` e `ITEJEIMPORTAR`. (RF-8) Commit.

## T7 — Integración en la interfaz
- [x] T7.1 Panel «Ejes» en `CommandTable` (cinta y menú), `MenuTests` actualizado, `ITAYUDA` (`Plugin.cs`) y filas del README. (RF-8) Commit.

## T8 — Sonda y recorrido en BricsCAD V25
- [x] T8.1 `ITPRUEBAEJE` (conversión con y sin curvas, original conservada o sustituida, `.EJE`, información, listado, inconsistencia). (Criterio 4)
- [x] T8.2 Recorrer `ITEJE` con su cuadro en vivo; comprobar un solo `U`. Sección en `docs/pruebas-bricscad.md`. Commit.

## T9 — Validación
- [x] T9.1 `VALIDACION_006a.md` (RF-1 a RF-11 con prueba y resultado), `pr_006a.md` y REGISTRO final. Sin push, PR ni copia con fecha hasta «prepara la integración».


---

# Tareas internas 006b — Clotoides en el eje: adaptar a clotoide, adaptar a recta y `.EJE` con clotoides

**Estado:** Hecha: 006a a 006d (22-23/11/2026)
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel`. Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los 11 conocidos) y marcar aquí.

## T0 — Esqueleto y pruebas de oráculos (rojas)
- [x] T0.1 `AxisKind.Clothoid`, campos `ClothoidA` y `Entering` en `AxisElement`, y firmas vacías de `ClothoidMath`/`AxisClothoid` en `IMTerra.Core/Axis/` (compila en net46 y net8.0). (RNF-1)
- [x] T0.2 `tests/CoreTests/ClothoidTests.cs` y `ClothoidEjeTests.cs` con los oráculos `clot_A40_R100_A30.EJE` (desde `_pruebas\Eje1.EJE`) y `Ejemplo03\Eje1.EJE` (lectura, coherencia, ida y vuelta); registrar en `Program.cs`; omitir con aviso si faltan `ITCP_PRUEBAS25` o los ejemplos. (Criterio 1)

## T1 — Matemática de la clotoide
- [x] T1.1 `ClothoidMath`: `θ(s)`, `x(s)`, `y(s)` por serie, marco local → global de la entrada y de la salida (forma cerrada). (RF-1)
- [x] T1.2 `AxisElement`: `PointAt`, `EndAzimuth`, radio en `s` y `EndPoint` para la clotoide. (RF-1)
- [x] T1.3 Propiedades: `L = A²/|R|`, continuidad de azimut y curvatura en los extremos, comparación con Simpson (< 1 µm hasta θ = 1 rad, < 1 mm en 1 km). Commit.

## T2 — Consultas y proyección
- [x] T2.1 `AxisQuery.PointAt` con el radio instantáneo de la clotoide. (RF-6)
- [x] T2.2 `AxisQuery.Project` con el pie sobre clotoides (muestreo y refinado con bisección/Newton a 1e-9 m). (RF-6)
- [x] T2.3 Propiedades: PK(punto(PK)) = PK en todo el eje con clotoides; desplazamiento ±5 de un punto desplazado; rendimiento (10 000 elementos, 100 000 consultas ≤ 2 s). Commit.

## T3 — `.EJE` con clotoides
- [x] T3.1 `PlanAxis.ToNodes`: nodo de entrada (A y R) y de salida (A y R = 0); texto idéntico al oráculo. (RF-7)
- [x] T3.2 `AxisEje.FromDocument`: elementos con clotoides, radio de la salida tomado del elemento anterior, coherencia nodo a nodo (1 mm, 1e-5 gon) con avisos, clotoide entre curvas rechazada con mensaje. (RF-2, RF-7)
- [x] T3.3 `Ejemplo03\Eje1.EJE` leído sin avisos y reescrito con los mismos campos (≤ 1e-6); `-0.00000000` y recta de 0,033 m. Commit.

## T4 — Adaptar a clotoide y a recta
- [x] T4.1 `AxisClothoid.Insert`: centro con dos paralelas, TS y ST, arco, PK recalculados; oráculo de 9 nodos a 1 mm y 1e-6 gon. (RF-3)
- [x] T4.2 «No cabe»: ángulo del arco negativo y tangente mayor que la recta disponible, con el aviso y los valores; el eje no cambia. A ↔ L, A1 ≠ A2, giro a derechas, arco de longitud 0. (RF-3, RF-4)
- [x] T4.3 `AxisClothoid.ToLine`: grupo clotoide–arco–clotoide o arco → intersección de las rectas; adaptar a clotoide y luego a recta devuelve el eje original (1 mm). (RF-5) Commit.

## T5 — Edición y listado
- [x] T5.1 `AxisEdit.Reverse` con clotoides (dos veces = original) y `Trim` dentro de una clotoide con error claro. (RF-1)
- [x] T5.2 `AxisReport`: filas «Clotoide» (A, L, radios inicial y final) y puntos singulares TS, SC, CS, ST. (RF-8) Commit.

## T6 — Ajustes y servicio CAD
- [x] T6.1 `AxisSettings`: `AxisClothoidOptions`, `AxisToLineOptions` y `ClothoidInterval` (sección opcional `Axis`) en `Settings.cs`. (RF-12) (en vivo en T9)
- [x] T6.2 `AxisService`: dibujo con las clotoides discretizadas y datos extendidos versión 2 (elementos encadenados, límite de 400); lectura de la v1 y de la v2; aviso de inconsistencia. (RF-10) Compila en BricsCAD V25 (completa y mínima). Commit. (en vivo en T9)

## T7 — Comandos y cuadros
- [x] T7.1 `ITEJECLOTOIDE` con cuadro y vista previa (`PreviewsAxis`), una transacción; redibuja el eje y, si se pide, actualiza el `.EJE`. (RF-9) (cuadro en vivo en T9)
- [x] T7.2 `ITEJERECTA` con cuadro y vista previa. (RF-9) (cuadro en vivo en T9)
- [x] T7.3 `ITEJEIMPORTAR`, `ITEJEEXPORTAR`, `ITEJEINFO` e `ITEJELISTAR` con clotoides (se retira el rechazo de la 006a). (RF-11) Commit. (cuadro en vivo en T9)

## T8 — Integración en la interfaz
- [x] T8.1 Botones en el panel «Ejes» (7; 104 en total), `MenuTests`, `ITAYUDA` y README. (RF-9) Commit.

## T9 — Sonda y recorrido en BricsCAD
- [x] T9.1 `ClothoidProbe` (`ITPRUEBACLOT`, informe `clotoide_probe.txt`); compilar V25 completa y mínima. Commit.
- [x] T9.2 Recorrido en BricsCAD V25 (sonda y un comando con su cuadro; un solo `U` desde la interfaz); sección en `docs/pruebas-bricscad.md`. Commit.

## T10 — Validación
- [x] T10.1 `VALIDACION_006b.md` (RF por RF, reservas) y `pr_006b.md`; actualizar REGISTRO y ORDEN. Sin push ni PR.


---

# Tareas internas 006c — Rasante: acuerdos verticales, cota roja y dibujo sobre el perfil

**Estado:** Hecha: 006a a 006d (22-23/11/2026)
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel`. Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los 11 conocidos) y marcar aquí.

## T0 — Esqueleto y pruebas de oráculos (rojas)
- [x] T0.1 Crear `GradeVertex`, `GradeIssue`, `GradeLine` y firmas vacías de `GradeCurves`/`GradeQuery`/`GradeRas` en `IMTerra.Core/Grade/` (net46 y net8.0, C# 8, sin tuplas). (RNF-1)
- [x] T0.2 `tests/CoreTests/GradeTests.cs` y `GradeFilesTests.cs` con los oráculos: `Solera.RAS` (reconstruir y escribir idéntico), cotas del listado de tcpMDT (PK 50, 100, 300, tangencias, vértice 315,143), 21 filas del §32 y `Eje1.RAS` desde `Eje1.LON`; registrar en `Program.cs`; omitir con aviso si falta `ITCP_PRUEBAS25`. (Criterio 1)

## T1 — Modelo, relaciones y evaluación
- [x] T1.1 `GradeCurves`: relaciones Kv↔T↔F y R↔T↔F en los dos sentidos. (RF-2)
- [x] T1.2 `GradeLine`: vértices, `StartPk`/`EndPk`, pendientes de tramo, puntos de tangencia. (RF-1)
- [x] T1.3 `GradeQuery.ElevationAt`/`SlopeAt` (rectas, parábola, circular como parábola de parámetro R, asimétrico como el listado) con búsqueda binaria. (RF-3)
- [x] T1.4 Propiedades: cota y pendiente continuas en tangencias; Kv/T/F consistentes. Commit.

## T2 — Validaciones y listado
- [x] T2.1 `GradeCheck`: PK crecientes, extremos sin acuerdo, solapes (PK y valor), pendiente máxima. (RF-4)
- [x] T2.2 `GradeReport`: listado de vértices, tangencias, intervalo y cota roja (terreno, signo, máximos). (RF-6)
- [x] T2.3 Casos límite: Δi = 0, 2 vértices, PK repetido o decreciente; rendimiento (1 000 vértices, 100 000 evaluaciones ≤ 2 s). Commit.

## T3 — Edición
- [x] T3.1 `GradeEdit`: insertar, borrar, mover, cambiar acuerdo (Kv, radio, T, F), punto de paso, desplazar PK y cotas, invertir (dos veces = original). (RF-5) Commit.

## T4 — Construcción y `.RAS`
- [x] T4.1 `GradeBuild`: desde vértices (acuerdo por defecto y automático), desde un terreno (`ProfilePoint`) y `ProfileFrame`. (RF-7)
- [x] T4.2 `GradeRas`: `GradeLine` ⇄ `RasDocument` (2/6/8 campos, `P`/`C`), escritura idéntica al oráculo. (RF-1) Commit.

## T5 — Ajustes y ampliación del perfil
- [x] T5.1 `GradeChecksum` y `GradeSettings` (sección opcional `Grade`) en `Settings.cs`. (RF-11, RF-12)
- [x] T5.2 Ampliar `ProfileDrawer`: XDATA `PERFIL` en la polilínea del terreno y función para añadir filas de guitarra; sin cambiar el aspecto actual (comprobar con `ITPERLON`). (RF-8) Compila en BricsCAD V25 (completa y mínima). Commit.

## T6 — Servicio CAD y dibujo
- [x] T6.1 `GradeService`: leer el marco del perfil, dibujar la rasante (`PERLONG-RASANTE`, rótulos, tramos en rojo) con XDATA `RASANTE`. (RF-10) (comprobado en vivo en T9)
- [x] T6.2 Reconstruir, aviso de inconsistencia, borrar y filas de guitarra (COTA RASANTE, COTA ROJA, PENDIENTE); límite de 250 vértices. (RF-10, RF-11) Commit. (comprobado en vivo en T9)

## T7 — Comandos y cuadros
- [x] T7.1 `ITRASDEFINIR` e `ITRASEDITAR` con cuadro y vista previa (`PreviewsGrade`), una transacción. (RF-9) (cuadro en vivo en T9)
- [x] T7.2 `ITRASLISTAR`, `ITRASIMPORTAR` e `ITRASEXPORTAR`. (RF-9) (cuadro en vivo en T9)
- [x] T7.3 `ITRASTERRENO` e `ITRASPLANTA`. (RF-9) Commit. (cuadro en vivo en T9)

## T8 — Integración en la interfaz
- [x] T8.1 Panel «Rasantes» en `CommandTable` (102 botones), `MenuTests`, `ITAYUDA` y README. Commit.

## T9 — Sonda y recorrido en BricsCAD
- [x] T9.1 `GradeProbe` (`ITPRUEBARAS`, informe `rasante_probe.txt`); compilar V25 completa y mínima. Commit.
- [x] T9.2 Recorrido en BricsCAD V25 (sonda y un comando con su cuadro; un solo `U` desde la interfaz); sección en `docs/pruebas-bricscad.md`. Commit.

## T10 — Validación
- [x] T10.1 `VALIDACION_006c.md` (RF por RF, reservas) y `pr_006c.md`; actualizar REGISTRO y ORDEN. Sin push ni PR.


---

# Tareas internas 006d — Alineaciones tipadas del eje: fija, giratoria y móvil, y su solucionador

**Estado:** Hecha: 006a a 006d (22-23/11/2026)
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel`. Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los 11 conocidos) y marcar aquí. **Si T0 o T2–T4 no reproducen un nodo a 5 mm: parar y consultar a Samuel.**

## T0 — Análisis del oráculo y esqueleto (rojas)
- [x] T0.1 `AxisAlignment`, `AlignmentKind`, `AlignmentGeometry` y `AlignmentSolver` con firmas vacías en `IMTerra.Core/Axis/`; lista `Alignments` en `PlanAxis` (compila en net46 y net8.0). (RNF-1)
- [x] T0.2 `tests/CoreTests/AlignmentTests.cs` con las comprobaciones intermedias del oráculo `Ejemplo13\resultados\Eje1.EJE` (lugar geométrico de cada fija, paso de la giratoria por su punto y tangencia, tangencia de la móvil) y la prueba global de los 14 nodos a 5 mm y 1e-4 gon frente al original y a `Eje1_recalculado.EJE`; omitir con aviso si faltan las carpetas. (Criterio 1)

## T1 — Modelo y bloque del `.EJE`
- [x] T1.1 `AlignmentLines`: de y a las líneas del bloque (códigos 10, 30 y 20, orden de campos, tabuladores, 6 decimales); el bloque de `Eje1.EJE` y el de `Eje1_recalculado.EJE` se reescriben idénticos. (RF-1)
- [x] T1.2 `AxisEje.FromDocument` conserva las alineaciones (códigos desconocidos como texto) sin recalcular y `ToDocument` escribe nodos y bloque; el eje leído y reescrito sale idéntico. (RF-7) Commit.

## T2 — Lugares geométricos y fijas
- [x] T2.1 `AlignmentGeometry`: recta por dos puntos, circunferencia por dos puntos y radio con signo, tangencias recta–circunferencia y circunferencia–circunferencia (interna y externa). (RF-2)
- [x] T2.2 Clotoide de unión recta ↔ circunferencia (entrada y salida) con el centro a `R + p` de la recta; comprobación con `AxisClothoid`. (RF-2)
- [x] T2.3 `AlignmentSolver` de fijas con sus vecinas fijas: reproduce los nodos de las alineaciones 1, 2, 4, 5, 7 y 9 del oráculo; fija con retranqueo. (RF-2) Commit.

## T3 — Giratoria
- [x] T3.1 Circunferencia tangente a la anterior (recta o circunferencia) por el punto de paso; elección de la solución. (RF-3)
- [x] T3.2 A2 por bisección hasta que la clotoide de salida cierra contra la recta siguiente; el A2 de entrada se sustituye con aviso; distancia al punto de paso marcada como no contrastada. (RF-3)
- [x] T3.3 Alineaciones 3 y 8 del oráculo (A2 de 48,32 y 42,57 dentro de 0,01; paso por Q a 1 mm). Commit.

## T4 — Móvil y recálculo completo
- [x] T4.1 Móvil con A1 = A2 = 0: circunferencia tangente a las de la anterior y la siguiente, solución de menor desarrollo; con A distinto de 0, error claro. (RF-4)
- [x] T4.2 Recálculo de las 9 alineaciones: los 14 nodos del original y de `Eje1_recalculado.EJE` a 5 mm y 1e-4 gon; recalcular dos veces da lo mismo. (RF-5) Commit.

## T5 — Errores y edición
- [x] T5.1 Errores y avisos con los textos de tcpMDT (radio demasiado pequeño con el mínimo, giratoria o móvil sin solución, solape de clotoides, punto de paso perdido, giratoria entre dos rectas); sin eje parcial. (RF-6)
- [x] T5.2 `AxisClothoid.Insert`/`ToLine` eliminan las alineaciones y lo avisan; casos límite (una alineación, PK inicial ≠ 0, valores vacíos); rendimiento de 200 alineaciones ≤ 2 s. (RF-8, RNF-2) Commit.

## T6 — Ajustes y servicio CAD
- [x] T6.1 `AxisSettings`: opciones de las cinco órdenes y su subsección en `Axis` (sección opcional de `config.xml`). (RF-11) (en vivo en T9)
- [x] T6.2 `AxisService`: datos extendidos versión 3 (alineaciones), recálculo al cargar, lectura de las versiones 1 y 2, aviso de inconsistencia y límite de 150. (RF-10) Compila en BricsCAD V25 (completa y mínima). Commit. (en vivo en T9)

## T7 — Comandos y cuadros
- [x] T7.1 `ITALINCALCULAR` con cuadro y vista previa (`PreviewsAxis`), una transacción; opción de reescribir el `.EJE`. (RF-9) (cuadro en vivo en T9)
- [x] T7.2 `ITALINLISTAR` e `ITALINEDITAR`. (RF-9) (cuadro en vivo en T9)
- [x] T7.3 `ITALINEXPORTAR` e `ITALINIMPORTAR`; aviso en `ITEJECLOTOIDE` e `ITEJERECTA`. (RF-9, RF-8) Commit. (cuadro en vivo en T9)

## T8 — Integración en la interfaz
- [x] T8.1 Panel «Alineaciones» en `CommandTable` (5 botones; 109 en total), `MenuTests`, `ITAYUDA` y README. (RF-9) Commit.

## T9 — Sonda y recorrido en BricsCAD
- [x] T9.1 `AlignmentProbe` (`ITPRUEBAALIN`, informe `alineaciones_probe.txt`); compilar V25 completa y mínima. Commit.
- [x] T9.2 Recorrido en BricsCAD V25 (sonda y un comando con su cuadro; un solo `U` desde la interfaz); sección en `docs/pruebas-bricscad.md`. Commit.

## T10 — Validación
- [x] T10.1 `VALIDACION_006d.md` (RF por RF, reservas) y `pr_006d.md`; actualizar REGISTRO y ORDEN. Sin push ni PR hasta que Samuel lo diga (el PR #3 no incluye la 006d).
