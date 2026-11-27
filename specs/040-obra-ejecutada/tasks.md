# Tareas 040 — Obra ejecutada

**Spec:** [`spec_040.md`](spec_040.md) · **Plan:** [`plan_040.md`](plan_040.md) · Una subtarea = un commit en `desarrollo_samuel`; tests primero.
Oráculos en `Referencias\Analisis_tcp_MDT\_pruebas\obra_040\` (variable `ITCP_PRUEBAS25`) y los perfiles de `areas_038\perfiles_dump.txt`.

## T1 — Núcleo
- [x] **T1.1** (RF-2) Cargadores de los oráculos y **deducción de la regla de la superficie ejecutada** con los `.TRA` de los estados. *Hecho cuando:* una regla cuadra a 0,003 en el 0 y el 100 % y el 25 y el 50 % salen dentro de las tolerancias de la spec (o el residuo queda medido y declarado).
- [x] **T1.2** (RF-1, RF-3, RF-5) `ExecutedWork`: total, ejecutada, falta y porcentaje por PK, anomalías de tcpMDT. *Hecho cuando:* los 115 PK de los cuatro estados frente a los listados.
- [x] **T1.3** (RF-3, RF-4) `ExecutedTables`: totales y listado de volúmenes por áreas medias. *Hecho cuando:* los pies de totales de los cuatro estados y `obra_vol_e50.txt` (PK 0: 62,939 y 19,634).
- [x] **T1.4** (RF-6) `ExecutedListing`: texto, CSV y `ListingTable` de superficies y volúmenes. *Hecho cuando:* los textos coinciden línea a línea con los exportados.
- [x] **T1.5** (RF-1, RF-2, RF-7) `ExecutedSegment` sobre `.ITSEG` y `.TRA` actual: interpolación, avisos y errores; 10 000 PK en ≤ 5 s.

## T2 — CAD
- [x] **T2.1** (RF-7, RF-8) Opciones, vista previa y comando `ITOBRAEJECUTADA`; entrada de `Plugin.cs`, botón (+1), README y `MenuTests`.
- [x] **T2.2** (RF-8) Sonda `ITPRUEBAOBRA` y prueba en BricsCAD V25 (Completa y Mínima).

## T3 — Validación
- [x] **T3.1** `VALIDACION_040.md` RF por RF y reservas; «Hecha» en `ORDEN.md` y `specs/README.md`; spec copiada a `im-terra/specs/`.
