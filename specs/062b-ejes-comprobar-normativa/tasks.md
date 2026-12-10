# Tareas 062b — Ejes ▸ Comprobar Normativa (planta, 3.1-IC)

**Spec:** `spec_062b.md` · **Plan:** `plan_062b.md` (aprobados el 10/12/2026) · Tests primero; una subtarea cada vez.

- [x] **T1 — Alineaciones (RF-1)**
  - [x] T1.1 `Ejes062bTests` con el lector de listados y la prueba de `Split` sobre `Eje1` (9 alineaciones, PK, R, Ae/As, Ω) y casos (recta sola, clotoide-clotoide, ovoide, dos rectas seguidas). *Hecho cuando:* falla por no existir `NormAlignments`.
  - [x] T1.2 `NormAlignments.Split`. *Hecho cuando:* T1.1 pasa.
- [x] **T2 — Norma (RF-2)**
  - [x] T2.1 Pruebas de `Norm31IC`: tablas con la búsqueda de §79.1, `F`, `G`, `Rind`, `Amax`, III.1-III.3 con los puntos de §79. *Hecho cuando:* fallan por no existir.
  - [x] T2.2 `Norm31IC`. *Hecho cuando:* T2.1 pasa.
- [x] **T3 — Comprobaciones (RF-3, RF-4)**
  - [x] T3.1 Pruebas con `normativa_eje1_planta.txt` y `r01`…`r16` (corrección D-2 del oráculo; 4.4.1 aparte en grupos 1-2) y cumplimientos de `r01`/`r15`. *Hecho cuando:* fallan por no existir `NormCheck31IC`.
  - [x] T3.2 `NormCheck31IC.Check` y `ToTable`. *Hecho cuando:* T3.1 pasa y los casos límite también.
- [x] **T4 — CAD (RF-5, RF-6)**
  - [x] T4.1 Ajustes `Norm*` en `AxisUtilSettings`, `AxisNormCommands` (`ITEJENORMATIVA`). *Hecho cuando:* compila en BricsCAD Completa y Mínima.
  - [x] T4.2 Menú, cinta, `Plugin.cs`, README y `MenuTests`. *Hecho cuando:* `MenuTests` pasa con los nuevos conteos.
- [x] **T5 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T5.1 Sonda `ITPRUEBA062B` y su informe.
  - [x] T5.2 Pasada en pantalla de `ITEJENORMATIVA`.
- [x] **T6 — Validación y cierre**
  - [x] T6.1 `CoreTests` completo, `VALIDACION_062b.md`, ORDEN, FICHA, REGISTRO, `specs\README.md` y copia en `im-terra\specs\`; memoria; reinstalar; commit local.
