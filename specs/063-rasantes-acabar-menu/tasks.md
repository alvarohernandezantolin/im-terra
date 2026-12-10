# Tareas 063 — Rasantes ▸ lo que falta del menú

Plan aprobado el 10/12/2026 («Sí, apruebo»; P-1 a P-6). Primero las pruebas; oráculos en `_pruebas\rasantes_063\`.

- [x] **T1 — Analizar Puntos** (RF-1)
  - [x] T1.1 `TestAnalyze063` con `o01`: lista de PK, cotas, roja (D-5) y pendiente de cuerda (P-1).
  - [x] T1.2 `GradeAnalysis` (`PkList`, `Rows`, `ChordSlope`, `ToTable`).
- [x] **T2 — Comparar y rasante a .LON** (RF-2, RF-3)
  - [x] T2.1 `TestCompare063` (`o02`) y `TestToLon063` (`o04`, `o05` byte a byte).
  - [x] T2.2 `GradeCompare` y `GradeToLon`.
- [x] **T3 — Adaptar y Rasante Automática** (RF-4, RF-5)
  - [x] T3.1 `TestAdapt063` (`o06`), `TestAuto063` (A1 = `a01`; A2-A4 cumplen o avisan) y `TestGradeEdge063`.
  - [x] T3.2 `GradeAdapt` y `GradeAuto`.
- [x] **T4 — CAD** (RF-6, RF-7, D-5)
  - [x] T4.1 Cota roja terreno − rasante en `GradeReport` (pruebas de la 006c al día).
  - [x] T4.2 `ITRASANALIZAR` (`GradeAnalyzeForm`), `ITRASCOMPARAR`, `ITRASALON`, `ITRASADAPTAR` e `ITRASAUTO`, con sus ajustes y vistas previas.
  - [x] T4.3 `ITRASREVISAR` (`GradeEntryForm`).
  - [x] T4.4 Menú, cinta, `ITAYUDA`, README y `MenuTests`; compilar BricsCAD Completa y Mínima.
- [x] **T5 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T5.1 Sonda `ITPRUEBA063` en verde en BricsCAD V25. *(25 comprobaciones, TODO CORRECTO.)*
  - [x] T5.2 Pasada en pantalla.
- [x] **T6 — Validación y cierre**
  - [x] T6.1 `CoreTests` completo, `VALIDACION_063.md`, ORDEN, FICHA, REGISTRO, memoria y copia en `im-terra\specs\`; reinstalar; commit local.
