# Tareas 039 — Cubicación por segmento

**Spec:** [`spec_039.md`](spec_039.md) · **Plan:** [`plan_039.md`](plan_039.md) · Una subtarea = un commit en `desarrollo_samuel`; tests primero.
Oráculos en `Referencias\Analisis_tcp_MDT\_pruebas\cubica_039\` (variable `ITCP_PRUEBAS25`) y los perfiles de `areas_038\perfiles_dump.txt`.

## T1 — Núcleo
- [x] **T1.1** (RF-1, RF-4) `AreaMeasure`: áreas y tierra vegetal a cada lado del eje y huella bajo desmonte y terraplén. *Hecho cuando:* izquierda + derecha = total y la superficie por lados de Ejemplo10 (`cubica_lados_am_ej10.txt`) cuadra a 0,01; el Listado de Áreas de la 038 sigue igual.
- [x] **T1.2** (RF-2) `CubicationCalc`: volumen de tramo por áreas medias y prismatoide, acumulado con volúmenes de partida. *Hecho cuando:* volúmenes acumulados de los 115 PK frente a `cubica_normal_am_ej10.txt` y `cubica_normal_prisma_ej10.txt` (0,02 más el redondeo de los PK) y casos analíticos.
- [x] **T1.3** (RF-3, RF-4, RF-5) `CubicationTables`: Listado de Cubicación (normal, acumulado, por lados) y Listado de Volúmenes con pie de totales y tierra vegetal por el manual. *Hecho cuando:* los cuatro pies de totales a 0,5 y `volumenes_ej10.txt` por tramo.
- [x] **T1.4** (RF-7) `CubicationListing`: texto, CSV y `ListingTable`. *Hecho cuando:* cabeceras y pie de tcpMDT en las cinco variantes.
- [x] **T1.5** (RF-6) `CubicationSegment` sobre `.ITSEG`: PK inicial y final, avisos y errores; 10 000 PK en ≤ 5 s. *Hecho cuando:* Ejemplo10 con eje y rasante reales.

## T2 — CAD
- [x] **T2.1** (RF-8, RF-9) Opciones, vista previa y comandos `ITSEGCUBICAR` e `ITSEGVOLUMENES`; entradas de `Plugin.cs`, botones (+2), README y `MenuTests`.
- [x] **T2.2** (RF-9) Sonda `ITPRUEBACUBICA` y prueba en BricsCAD V25 (Completa y Mínima).

## T3 — Validación
- [x] **T3.1** `VALIDACION_039.md` RF por RF y reservas; «Hecha» en `ORDEN.md` y `specs/README.md`; spec copiada a `im-terra/specs/`.
