# Tareas internas 032d — Intersecciones de viales en bocina

**Spec:** `spec_032d.md` (Aprobada 26/11/2026) · **Plan:** `plan_032d.md` (Aprobado 26/11/2026) · Una subtarea = un commit en `desarrollo_samuel`, en castellano: `Tn.m (RF-…): …`. Tests primero. Referencias de Ejemplo14 de `C:\MDT25_Ejemplos` (variable `ITCP_EJEMPLOS`; se saltan si faltan). Cada tarea compila BricsCAD Completa y Mínima y pasa `CoreTests` (solo los 5 fallos conocidos).

## Parte 032d1 — eje y rasante (RF-1 a RF-5)
### T0. Referencias
- [x] T0.1 Prueba `JunctionReference`: los `.EJE`, `.RAS` y `.PER` de las dos bocinas de Ejemplo14 se leen con las rutinas de IM-Terra y cumplen sus invariantes (radios 314,16 y 20,66, parámetro 10, largos 26,470 y 24,000, Kv 49,205 y 32,409, una fila de peralte por metro).
### T1. Eje recta–curva–recta (RF-1, RF-2)
- [x] T1.1 Pruebas rojas `JunctionAxisRcr` (viales rectos a 90° y a ángulo agudo, enganches a izquierda y derecha, tangencia continua a 1e-6 rad, radio y longitud analítica; errores: sin intersección, tangencia fuera del eje, radio que no cabe) con esqueleto de `JunctionAxis`.
- [x] T1.2 `JunctionAxis.Build` (enganche, tangentes con signo de marcha, PI y arco con `AxisBuilder`). *Hecho cuando:* `JunctionAxisRcr` en verde.
### T2. Clotoide–curva–clotoide y «Designar» (RF-1, RF-2, RNF-2)
- [x] T2.1 Pruebas rojas `JunctionAxisClothoid` (parámetros y radio dados, tangencia, largo analítico, parámetros que no caben) y `JunctionAxisDesignated` (eje dado tangente o no); medida de RNF-2.
- [x] T2.2 Tipo clotoide con `AxisClothoid.Insert` y «Designar». *Hecho cuando:* en verde.
### T3. Segmento de la bocina (RF-3)
- [x] T3.1 Pruebas rojas `JunctionSegment` (nombre `<principal>-<secundario>-Final-<lado>`, subcarpeta, `.EJE` y `.ITSEG` escritos, relectura y nombres no válidos).
- [x] T3.2 `JunctionSegment.Create`. *Hecho cuando:* en verde.
### T4. Rasante del enlace (RF-4)
- [x] T4.1 Pruebas rojas `JunctionGrade` (cota de los extremos = la de cada vial en su tangencia, vértice intermedio en el P.K. medio, inserción de vértices en los cruces con cada vial, acuerdo vertical y relectura del `.RAS`).
- [x] T4.2 `JunctionGrade` y su incorporación al segmento. *Hecho cuando:* en verde.
### T5. Comandos (RF-5)
- [x] T5.1 `JunctionSettings` (sección `Enlaces`), opciones de `ITENLACECREAR` e `ITENLACERASANTE`, cuadros y vista previa de la alineación sobre dos viales de muestra.
- [x] T5.2 Los dos comandos (con «Dibujar alineación» de prueba). *Hecho cuando:* compilan en ambas etapas.
### T6. Integración (RF-10)
- [x] T6.1 `ITAYUDA`, botones del panel, fila del README y cuentas de `MenuTests`.
- [x] T6.2 Sonda `ITPRUEBAENLACE` (eje, segmento y rasante con dos viales de prueba, vistas previas) y ejecución en BricsCAD V25. *Hecho cuando:* informe sin fallos y copia en esta carpeta.
### T7. Validación 032d1
- [x] T7.1 `VALIDACION_032d1.md` RF por RF; reservas (sin oráculo de entrada, enganche, reglas de la alineación, rasante por defecto); estado en `ORDEN.md` y `specs/README.md`; copia a `specs/` con commit propio.

## Parte 032d2 — transversales, sección y terreno modificado (RF-6 a RF-9)
### T8. Transversales del enlace (RF-6)
- [x] T8.1 Pruebas rojas `JunctionTransversals` (terreno plano e inclinado: perfiles normales al eje de la bocina con la longitud y el intervalo dados, recorte por una o dos líneas de frontera con vértice interpolado en el corte, lado sin frontera completo, error «El eje de enlace no corta con la superficie», 500 perfiles ≤ 2 s) con esqueleto de `JunctionTransversals`.
- [x] T8.2 `JunctionTransversals.Generate` y su incorporación al segmento (`.TRA`). *Hecho cuando:* en verde.
### T9. Sección y peralte (RF-7)
- [x] T9.1 Pruebas rojas `JunctionSection`: sección por defecto del ejemplo (carril 2,5 + arcén 1,5, sin firme, taludes solo en el lado exterior, ambos peraltables), `TypicalSection.SlopeSide` y su línea opcional del `.ITSEC` (un `.ITSEC` anterior idéntico), peralte por la polilínea 3D de referencia (pendiente conocida; izquierda = −derecha; lado de la polilínea; sin corte), errores de la polilínea 2D y del segmento sin rasante.
- [x] T9.2 `TypicalSection.SlopeSide` con `SectionSolver` y `SectionFile`, y `JunctionSection` (sección, peralte `.PER` y componentes del segmento). *Hecho cuando:* en verde y las pruebas de la 007 y 032 intactas.
### T10. Terreno modificado (RF-8)
- [x] T10.1 Pruebas rojas `JunctionTerrain`: terreno plano con la bocina en terraplén y en desmonte (taludes solo en el lado exterior, cota del pie y del talud analíticas), `.TRA` del modificado, superficie de proyecto, aviso de enlaces de intersecciones distintas, unión de las superficies de las dos bocinas.
- [x] T10.2 `JunctionTerrain` (terreno modificado con `SectionProject.SolveAll`, `SectionTra`/`SectionSurface` y comprobación de la intersección). *Hecho cuando:* en verde.
### T11. Comandos (RF-9)
- [x] T11.1 Opciones, cuadros y vista previa de `ITENLACETRANS`, `ITENLACESECCION` e `ITENLACEDIBUJAR`.
- [x] T11.2 Los tres comandos (fronteras y polilínea de referencia designadas en el dibujo). *Hecho cuando:* compilan en ambas etapas.
### T12. Integración (RF-10)
- [x] T12.1 `ITAYUDA`, botones del panel, fila del README y cuentas de `MenuTests`.
- [x] T12.2 Ampliar la sonda `ITPRUEBAENLACE` (transversales con fronteras, sección con peralte, terreno modificado y superficie de proyecto) y ejecutarla en BricsCAD V25. *Hecho cuando:* informe sin fallos y copia en esta carpeta.
### T13. Validación
- [x] T13.1 `VALIDACION_032d2.md` RF por RF; reservas (sin oráculo, reglas propias del peralte y de las fronteras, fusión de bocinas reducida); estado en `ORDEN.md` y `specs/README.md`; copia a `specs/` con commit propio.
