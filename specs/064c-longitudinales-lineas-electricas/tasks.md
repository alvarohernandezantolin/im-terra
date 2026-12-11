# Tareas 064c — Longitudinales ▸ Líneas Eléctricas (catenaria)

Plan aprobado el 11/12/2026 («Sí, apruebo»; P-1 a P-5). Primero las pruebas; oráculos en `_pruebas\longitudinales_064c\`.

- [x] **T1 — Núcleo** (RF-1 a RF-5)
  - [x] T1.1 `Longitudinales064cTests`: `.CTN` (lectura, escritura, truncado), curva y postes, verificación (K 2000, 200 y 50), listado y casos límite.
  - [x] T1.2 `CatenaryFile` y `Catenary` en `IMTerra.Core/LongProfile/`.
- [x] **T2 — CAD** (RF-6 a RF-10)
  - [x] T2.1 `CatenaryCommands` (`ITPERCATENARIA`, `ITPERCATBORRAR`, `ITPERCATLISTAR`) con `RunDraw`, datos extendidos y grupo del vínculo.
  - [x] T2.2 `CatenaryForm` con tabla, *Designar <*, *Verificar*, *Dibujar*, *Opciones…* y vista previa; `LonCatenaryOptions`.
  - [x] T2.3 Menú, cinta, `ITAYUDA`, README y `MenuTests`; sonda `ITPRUEBA064C`; compilar BricsCAD Completa y Mínima.
- [x] **T3 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T3.1 Sonda `ITPRUEBA064C` en verde. *(17 comprobaciones, TODO CORRECTO.)*
  - [x] T3.2 Pasada en pantalla. *(Las 3 órdenes desde el menú; ver `VALIDACION_064c.md`.)*
- [x] **T4 — Validación y cierre**
  - [x] T4.1 `CoreTests` completo, `VALIDACION_064c.md`, ORDEN, FICHA, REGISTRO, memoria y copia en `im-terra\specs\`; reinstalar; commit local.
