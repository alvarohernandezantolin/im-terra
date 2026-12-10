# Tareas 062 — Ejes ▸ Utilidades: Distancias, Intersecciones y Convertir a Polilínea

**Spec:** `spec_062.md` · **Plan:** `plan_062.md` (aprobado el 08/12/2026) · Tests primero; una subtarea cada vez.

- [x] **T1 — Eje a polilínea (RF-4)**
  - [x] T1.1 `Ejes062Tests` + lector de volcados; prueba de `eje2poli_i5_vertices.txt` (49 vértices a 3 mm, bulges a 1e-6) con `Eje1.EJE`. *Hecho cuando:* la prueba falla por no existir `AxisToPolyline`.
  - [x] T1.2 `AxisToPolyline.Build` (rectas, arcos con bulge, clotoides cada intervalo y en el final). *Hecho cuando:* T1.1 pasa; casos límite (intervalo mayor que la clotoide, eje de un elemento).
- [x] **T2 — Distancias (RF-1)**
  - [x] T2.1 Pruebas con A y B y los cuatro `dist_*.txt` (filas completas, quiebres, rayos coincidentes, desplazamientos). *Hecho cuando:* fallan por no existir `AxisDistances`.
  - [x] T2.2 `AxisDistances.Compute` (modos, raíces por muestreo y bisección, acimutes, signo). *Hecho cuando:* T2.1 pasa.
- [x] **T3 — Intersecciones (RF-2, RF-3)**
  - [x] T3.1 Pruebas: dos cruces con `Eje1`/`Cruce1`/`Cruce2`, los 8 `MTEXT`, cruce con curva y con clotoide contra una discretización fina, sin cruces. *Hecho cuando:* fallan por no existir `AxisIntersections`.
  - [x] T3.2 `AxisIntersections.Between/All/Labels`. *Hecho cuando:* T3.1 pasa.
- [x] **T4 — Ajustes (D-8)** (probados en la sonda: ida y vuelta XML)
  - [x] T4.1 `AxisUtilSettings` (valores por defecto, `Set`, ida y vuelta XML) con su prueba. *Hecho cuando:* pasa y la sección es opcional en un `config.xml` antiguo.
- [x] **T5 — CAD (RF-5)**
  - [x] T5.1 `AxisUtilityService` (polilínea, `MTEXT`, carga de `.EJE`).
  - [x] T5.2 `AxisUtilityForms` (cuatro cuadros) y `AxisUtilityCommands` (`ITEJEDISTANCIAS`, `ITEJEINTERSEC`, `ITEJEAPOLI`). *Hecho cuando:* compila en BricsCAD Completa y Mínima.
- [x] **T6 — Menú, cinta y ayuda (RF-6)**
  - [x] T6.1 `MdtMenuData`, `CommandTable` (panel «Utilidades de ejes»), `Plugin.cs`, README y `MenuTests`. *Hecho cuando:* `MenuTests` pasa con los nuevos conteos.
- [x] **T7 — Comprobación en el CAD**
  - [x] T7.1 Sonda `ITPRUEBA062` y su informe (con permiso de Samuel para abrir BricsCAD).
  - [x] T7.2 Pasada en pantalla de las tres órdenes y los cuadros (con permiso).
- [x] **T8 — Validación y cierre**
  - [x] T8.1 `CoreTests` completo y `VALIDACION_062.md` (RF por RF); ORDEN, FICHA, REGISTRO, `specs\README.md` del repo y copia de la spec; memoria; reinstalar la versión de desarrollo; commit local.
