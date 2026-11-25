# Tareas internas 032a — Segmento de vial propio

**Estado:** 032a hecha con reservas (24/11/2026); 032b a 032d sin spec
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel` (sin push ni PR hasta que Samuel lo diga). Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los conocidos) y marcar aquí. **Si un oráculo no se reproduce: parar y consultar a Samuel.**

## T0 — Análisis y oráculos
- [x] T0.1 (hecha 24/11/2026: la regla exacta no se deduce; criterio 2 limitado a longitud, extremos, nº de vértices con tolerancia y pendientes; ver `Funciones_probadas.md` §40) Deducir la regla de los 533 vértices de la polilínea de Solera (358,331 m; intervalo por recta y curva y puntos singulares) a partir de `Solera.EJE/.LON/.RAS` y de la polilínea guardada de §38; anotarla en `Funciones_probadas.md` y dejar el test en rojo. Si no se deduce, el criterio 2 se limita a longitud, extremos y pendientes y se avisa. (RF-7)
- [x] T0.2 (hecha 24/11/2026; 3 pruebas en rojo: T1.3, T2.1, T3.1) Esqueleto vacío de `Segment/` (`RoadSegment`, `SegmentText`, `SectionFile`, `SegmentAuto`, `SegmentReport`, `SegmentVerify`, `SegmentExtract`, `SegmentPolyline`, `SegmentFromPoints`) que compila en net46 y net8.0, y los tests de oráculo en rojo. (RNF-1)
- [ ] T0.3 *(opcional, si Samuel lo pide)* Observar en tcpMDT Polilínea 3D→Segmento y Segmento desde eje y puntos. (RF-7, RF-8)

## T1 — Modelo y ficheros
- [x] T1.1 `RoadSegment`: nombre y referencias (eje y longitudinal obligatorios; rasante, transversales, peraltes, sobreanchos, sección y bloques opcionales), fecha y PK inicial/final por componente; validación. (RF-1)
- [x] T1.2 `SectionFile` (`.ITSEC`) reutilizando `TypicalSection`/`SectionText`; ida y vuelta sin pérdida. (RF-1, RF-2)
- [x] T1.3 `SegmentText` (`.ITSEG`): rutas relativas, CRLF, fechas; ida y vuelta y carpeta movida con sus componentes; no lee ni escribe `.SEG`/`.SCC`. (RF-2) Commit.

## T2 — «Automático» e informe
- [x] T2.1 `SegmentAuto`: por nombre toma `.EJE .LON .TRA .RAS .PER .SOB (.ITSEC)` de la carpeta; prueba con Solera. (RF-3)
- [x] T2.2 `SegmentReport`: informe por rango de PK (por elemento, puntos singulares y/o intervalo), texto y CSV con el formato de la 009; aviso «debe importar el Eje» si falta. (RF-4) Commit.

## T3 — Verificación
- [x] T3.1 `SegmentVerify`: estados «No generado / Generado sin errores / Generado con avisos» y lista (PK ini, PK fin, código, descripción); sin rasante, PK fuera de rango, componente ausente. (RF-5)
- [x] T3.2 Obsoleto (componente ausente o más nuevo que la fecha guardada) y casos sintéticos con los defectos introducidos; rendimiento de 5 km con 5 000 transversales ≤ 2 s. (RF-5, RNF-2) Commit.

## T4 — Extraer
- [x] T4.1 `SegmentExtract` de eje, longitudinal, transversales, peraltes y sobreanchos entre dos PK con PK originales (D-3); PK inicial ≥ final y fuera de rango. (RF-6)
- [x] T4.2 Rasante: recorte con recálculo del acuerdo cortado (cota exacta en el límite); salida en subcarpeta con el nombre del segmento y rutas relativas. (RF-6)
- [x] T4.3 Propiedad: extraer y unir = original a 1 mm; cotas iguales en cada PK sobre Solera. (RF-6) Commit.

## T5 — Conversiones y desde puntos
- [x] T5.1 `SegmentPolyline` segmento → vértices 3D con la regla de T0.1; Solera: 533 vértices, 358,331 m, extremos y pendientes de §38. (RF-7)
- [x] T5.2 Vértices 3D → eje y longitudinal; ida y vuelta; vértices duplicados y no monótonos. (RF-7)
- [x] T5.3 `SegmentFromPoints`: PK por proyección, cota del punto, franja a cada lado; eje recto con resultado analítico. (RF-8) Commit.

## T6 — CAD de P1
- [x] T6.1 `SegmentSettings` (sección opcional `Segmentos` en `config.xml`), `SegmentService` y `ITSEGDEFINIR` con cuadro (lista de componentes, Automático, añadir, quitar, ver). (RF-11)
- [x] T6.2 `ITSEGINFORME` e `ITSEGVERIFICAR` con vista previa, una transacción por comando. (RF-11)
- [x] T6.3 (hecha 24/11/2026: `ITSEC*` toman sección, peralte y sobreancho del segmento con la opción «Segmento (.ITSEG)»; `ITPERLON`/`ITPERTRANS` no leen ficheros de vial, solo ejes y superficies del dibujo, así que no hay qué sustituir y `ITSEGPERFILES` de T7.2 cubre los perfiles del segmento) `ITSEC*` e `ITPERLON`/`ITPERTRANS` aceptan un segmento sin cambiar el flujo con ficheros sueltos; `ITVOLUMEN` intacto. (RF-12) Compila en BricsCAD V25 (completa y mínima). Commit.

## T7 — CAD de P2
- [x] T7.1 `ITSEGEXTRAER`, `ITSEGAPOLILINEA`, `ITSEGDEPOLILINEA` e `ITSEGDEPUNTOS`. (RF-13)
- [x] T7.2 `ITSEGPERFILES` (reutiliza `ProfileDrawer` y 029a) e `ITSEGREVISAR` reducido a vista por PK. (RF-14) Compila en V25. Commit.

## T8 — Interfaz
- [x] T8.1 Panel «Segmentos» en `CommandTable`, `MenuTests` (recuento de botones), `ITAYUDA` y README (con la nota de que el `.SEG` de tcpMDT no se lee). (RF-16) Commit.

## T9 — Sonda y recorrido en BricsCAD
- [x] T9.1 (hecha 24/11/2026: 22 comprobaciones correctas en BricsCAD V25; compila en V25 completa y mínima) `SegmentProbe` (`ITPRUEBASEG`, informe `seg_probe.txt`): definir, informe, verificar, extraer y convertir sobre Solera; compilar V25 completa y mínima; un solo `U` por comando. Commit.

## T10 — Validación
- [x] T10.1 `VALIDACION_032a.md` con los RF cubiertos y las reservas (P3 fuera de alcance, AutoCAD sin probar). Commit.
