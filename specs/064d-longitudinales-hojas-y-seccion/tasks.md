# Tareas 064d — Longitudinales ▸ Hojas de Cartografía y Sección en Perfil

Plan aprobado el 11/12/2026 («Sí, apruebo»; P-1 a P-5). Primero las pruebas; oráculos en `_pruebas\longitudinales_064d\`.

- [x] **T1 — Núcleo** (RF-1 a RF-4)
  - [x] T1.1 `Longitudinales064dTests`: `HOJAS.DAT`, longitud por hoja, los 4 marcos del DXF, sección y áreas frente a `ITAREAS`, `SEGMENT=` del vínculo.
  - [x] T1.2 `PaperFormats`, `CartoSheets` y `ProfileSection` en `IMTerra.Core/LongProfile/`; `SegmentPath` en `ProfileLink`.
- [x] **T2 — CAD** (RF-5 a RF-8)
  - [x] T2.1 `ITPERHOJAS` (`LonSheetCommands`) con `LonSheetsOptions` y vista previa.
  - [x] T2.2 `ITPERSECCION` con `LonSectionOptions` y vista previa; `ITSEGPERFILES` con vínculo y segmento.
  - [x] T2.3 Menú, cinta, `ITAYUDA`, README y `MenuTests`; sonda `ITPRUEBA064D`; compilar BricsCAD Completa y Mínima.
- [x] **T3 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T3.1 Sonda `ITPRUEBA064D` en verde. *(23 comprobaciones, TODO CORRECTO.)*
  - [x] T3.2 Pasada en pantalla. *(Las 2 órdenes, `ITSEGPERFILES` y *Borrar Perfil* desde el menú; ver `VALIDACION_064d.md`.)*
- [x] **T4 — Validación y cierre**
  - [x] T4.1 `CoreTests` completo, `VALIDACION_064d.md`, ORDEN, FICHA, REGISTRO, memoria y copia en `im-terra\specs\`; reinstalar; commit local.
