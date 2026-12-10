# Tareas 062d — Ejes ▸ Utilidades ▸ Listado de Visibilidad

**Spec:** `spec_062d.md` · **Plan:** `plan_062d.md` (aprobados el 10/12/2026) · Tests primero; una subtarea cada vez.

- [x] **T1 — Distancia de parada (RF-1, RF-2)**
  - [x] T1.1 `Ejes062dTests`: `StoppingDistance` frente a las 204 filas de `ES-Visibilidad.dat` (si está instalado) y `SpeedFor` frente a las velocidades de `v01`; tabla *D.Parada* frente a `v01`, `v03`, `v06` y `w01`. *Hecho cuando:* falla por no existir las clases.
  - [x] T1.2 `Axis/Visibility/StoppingDistance.cs` y la parte de parada de `VisibilityStudy`. *Hecho cuando:* T1.1 pasa.
- [x] **T2 — Distancia disponible (RF-3, RF-4)**
  - [x] T2.1 Pruebas: V1, V2 y V3 montados desde `_pruebas\visib_062d\` con la sección de tcpMDT; `w01`, `w06` y `w04` fila a fila; `w02`, `w03` y `w05` con como mucho 3 filas distintas, las conocidas (P-1); obstáculo y despeje (−8,000) solo cuando D < D.Necesaria. *Hecho cuando:* falla por no existir el modelo.
  - [x] T2.2 `VisibilityModel.cs` y la regla de `VisibilityStudy`. *Hecho cuando:* T2.1 pasa.
- [x] **T3 — Casos límite y tablas (RF-5)**
  - [x] T3.1 Pruebas de los casos límite de la spec y de `ToTables()` (títulos, columnas y decimales de tcpMDT); implementación de lo que falte. *Hecho cuando:* pasan.
- [x] **T4 — CAD (RF-6 a RF-8)**
  - [x] T4.1 `ListingForm` con varias tablas en pestañas (P-5).
  - [x] T4.2 `UI/VisibilityForm.cs`, ajustes `Visib*` en `AxisUtilSettings` y `Commands/AxisVisibilityCommands.cs` (`ITEJEVISIBILIDAD`).
  - [x] T4.3 Menú, cinta, `Plugin.cs`, README y `MenuTests`. *Hecho cuando:* compila en BricsCAD Completa y Mínima y `MenuTests` pasa.
- [x] **T5 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T5.1 Sonda `ITPRUEBA062D` en verde en BricsCAD V25. *(18 comprobaciones, TODO CORRECTO.)*
  - [x] T5.2 Pasada en pantalla de `ITEJEVISIBILIDAD`.
- [x] **T6 — Validación y cierre**
  - [x] T6.1 `CoreTests` completo, `VALIDACION_062d.md`, ORDEN, FICHA, REGISTRO, memoria, copia en `im-terra\specs\`; reinstalar; commit local.
