# Tareas 038 — Mediciones de áreas

**Spec:** [`spec_038.md`](spec_038.md) · **Plan:** [`plan_038.md`](plan_038.md) (aprobado 27/11/2026) · Una subtarea = un commit en `desarrollo_samuel`; tests primero.
Oráculos en `Referencias\Analisis_tcp_MDT\_pruebas\areas_038\` (variable `ITCP_PRUEBAS25`): `areas_ej10.txt`, `plataforma_*`, `medtra_*`, `medtal_*` y `perfiles_dump.txt`.

## T1 — Sección tipo ampliada
- [x] **T1.1** (RF-2) `TypicalSection`: `Ditch` por lado, `Geology`, `TopsoilThickness`, `WallHeight`; líneas opcionales del `.ITSEC` (`cuneta_*`, `geologia`, `tierra_vegetal`, `muro_*`); validación. *Hecho cuando:* ida y vuelta de texto, un `.ITSEC` anterior sale idéntico, errores de formato claros.
- [x] **T1.2** (RF-2) `SectionSolver`: cuneta en desmonte tras el pie de firme (código `"150"`); sin cuneta, resultado idéntico. *Hecho cuando:* sección construida con cuneta de resultado analítico y las pruebas de 007/032 intactas.

## T2 — Núcleo de medición
- [x] **T2.1** (RF-1) `ProjectProfile`/`ProfileStretch`: `FromPolylines` (volcado del oráculo) y `FromSection` (solver); cargador de `perfiles_dump.txt` para las pruebas. *Hecho cuando:* los 115 perfiles se cargan y sus anchuras totales coinciden con la coronación del listado (PK 0: 27,581).
- [x] **T2.2** (RF-4, RF-5) `AreaMeasure`: áreas terreno–subrasante con factores, ocupación, asiento. *Hecho cuando:* Listado de Áreas de Ejemplo10 (116 PK) dentro de la tolerancia del plan y el residuo estudiado y declarado.
- [x] **T2.3** (RF-6) Geología (tierra/tránsito/roca) y tierra vegetal. *Hecho cuando:* secciones construidas de resultado analítico; sin geología todo roca.
- [x] **T2.4** (RF-7) `PlatformMeasure` (planta y alzado). *Hecho cuando:* 114 tramos de `plataforma_*` a 1 mm; alzado con pendiente analítico.
- [x] **T2.5** (RF-8, RF-9, RF-10) `CoronationMeasure`: coronación repartida por rasante frente a terreno, taludes, cuneta, muro, cara de firme (D-3), longitudes. *Hecho cuando:* `medtra_*` y `medtal_*` (tramos y totales a 0,02).

## T3 — Tablas y listados
- [x] **T3.1** (RF-3, RF-11) `AreasTables` (filas de tramo y acumulado, totales) y `AreasListing` (texto, CSV, `ListingTable`). *Hecho cuando:* los cuatro listados reproducen las cabeceras y el pie de tcpMDT y suma de tramos = acumulado.

## T4 — Segmento
- [x] **T4.1** (RF-1, RF-12) `AreasSegment` sobre `.ITSEG` (PK, terreno del `.TRA`, avisos) con eje y rasante reales de Ejemplo10; 10 000 PK en ≤ 5 s. *Hecho cuando:* los avisos y errores salen con los textos de la spec.

## T5 — CAD
- [x] **T5.1** (RF-12, RF-14) `AreasSettings` + `PreviewsAreas` + `AreasCommands` (`ITAREAS`, `ITMEDPLATAFORMA`, `ITMEDTRANSVERSALES`, `ITMEDTALUDES`), entradas de `Plugin.cs`, botones, README y `MenuTests`.
- [x] **T5.2** (RF-13) Cuneta, geología y tierra vegetal en las opciones de la sección tipo.
- [x] **T5.3** (RF-14) Sonda `ITPRUEBAAREAS` y prueba en BricsCAD V25 (Completa y Mínima).

## T6 — Validación
- [x] **T6.1** `VALIDACION_038.md` RF por RF, reservas; «Hecha» en `ORDEN.md` y `specs/README.md`; spec copiada a `im-terra/specs/`.
