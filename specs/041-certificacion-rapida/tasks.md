# Tareas 041 — Certificación Rápida

**Spec:** [`spec_041.md`](spec_041.md) · **Plan:** [`plan_041.md`](plan_041.md) · Una subtarea = un commit en `desarrollo_samuel`; tests primero.
Oráculos en `Referencias\Analisis_tcp_MDT\_pruebas\cert_041\` (variable `ITCP_PRUEBAS25`), `obra_040\` (terreno original y proyecto) y los perfiles de `areas_038\perfiles_dump.txt`.

## T1 — Núcleo
- [x] **T1.1** (RF-1, RF-2) `MeasuredLevels`: proyección de los puntos sobre el eje, banda de distancia, promedio por PK, interpolación y avisos. *Hecho cuando:* la cota medida de las 24 filas de `cert_sup_C.txt` a 0,002 con `ptsC_eje_e50.PUN` y los casos construidos.
- [x] **T1.2** (RF-3, RF-4) `CertificationWork` y `EstimatedState`: total, ejecutada (terraplén sin factor), falta, porcentaje y totales. *Hecho cuando:* las 24 filas con las tolerancias de la spec (desmonte = total a 0,2; terraplén ±3 % por PK y ±1 % en la suma; porcentaje a 2 puntos; cota teórica a 0,002) y las propiedades.
- [x] **T1.3** (RF-5) `ExecutedTableRow.ZTheo/ZMeas` y `CertificationTables.Surfaces/Volumes`. *Hecho cuando:* los pies de totales del oráculo C y el volumen por áreas medias con casos analíticos.
- [x] **T1.4** (RF-5, RF-7) `ExecutedListing` con las columnas de cotas: texto, CSV y `ListingTable`. *Hecho cuando:* el texto de `cert_sup_C.txt` coincide línea a línea (cabecera, separadores, anchuras y pie) con las filas del oráculo como entrada.
- [x] **T1.5** (RF-1, RF-2, RF-6) `CertificationSegment` sobre `.ITSEG` y fichero de puntos, con salida opcional del `.TRA` estimado; avisos y errores; 10 000 PK y 10 000 puntos en ≤ 5 s.

## T2 — CAD
- [x] **T2.1** (RF-8, RF-9) Opciones, vista previa y comando `ITCERTRAPIDA`; entrada de `Plugin.cs`, botón (+1), README y `MenuTests`.
- [x] **T2.2** (RF-9) Sonda `ITPRUEBACERT` y prueba en BricsCAD V25 (Completa; Mínima solo compila).

## T3 — Validación
- [x] **T3.1** `VALIDACION_041.md` RF por RF y reservas; «Hecha» en `ORDEN.md` y `specs/README.md`; spec copiada a `im-terra/specs/`.
