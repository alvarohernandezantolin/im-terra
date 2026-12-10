# Tareas 062c — Ejes ▸ Convertir Ejes y Revisar Eje

**Spec:** `spec_062c.md` · **Plan:** `plan_062c.md` (aprobados el 10/12/2026) · Tests primero; una subtarea cada vez. · **Hecha con reservas** (10/12/2026, `VALIDACION_062c.md`)

- [x] **T0 — Paso 0 bis en tcpMDT (P-1 del plan; con el «Ya puedes» de Samuel, todo por pantalla)**
  - [x] T0.1 `Solera.EJE` y `N4_clotmin.EJE` (copias en `_pruebas\ejes_062c\`) a los 6 formatos (`c11`…`c16`, `c21`…`c26`) y vuelta a `.EJE` desde Topograph y Tritón (`r14`, `r15`, `r24`, `r25`); notas en `Funciones_probadas.md` §80.5. *Hecho cuando:* los ficheros están y §80.5 dice el código 2 de Topograph, la primera fila de Tritón e Inroads con el eje empezando en recta y cómo salen dos curvas contiguas.
- [x] **T1 — Base y LandXML (RF-1, RF-2, RF-3)**
  - [x] T1.1 `Ejes062cTests`: comparador de texto campo a campo (números a ±1 en el último decimal), carga de `Eje1` y pruebas de LandXML: escritura contra `c01` (como XML, sin fecha ni hora; `Application` propio), lectura de `c01` y de `e02` (nodos de `Eje1`), dos alineaciones, `staStart` 100, `Spiral cubic` y pies (rechazo). *Hecho cuando:* falla por no existir `AxisFormat`/`LandXmlAxis`.
  - [x] T1.2 `Axis/Convert/AxisFormat.cs`, `AxisConverter.cs` (fachada `Write`/`Read`/`AlignmentNames`) y `LandXmlAxis.cs`. *Hecho cuando:* T1.1 pasa.
- [x] **T2 — Clip PLT y Ferrovial (RF-2, RF-3)**
  - [x] T2.1 Pruebas: escritura contra `c02` y `c06`, lectura de los dos → nodos de `Eje1`, vuelta de Clip contra `r02`. *Hecho cuando:* fallan por no existir los formatos.
  - [x] T2.2 `ClipPltAxis.cs` y `FerrovialAxis.cs`. *Hecho cuando:* T2.1 pasa.
- [x] **T3 — Inroads, Topograph y Tritón (RF-2, RF-3, D-4)**
  - [x] T3.1 Pruebas: escritura contra `c03`, `c04`, `c05` (con la primera curva corregida, D-4, y el ángulo de `R` a 1e-6); lectura → nodos de `Eje1` (14, A de Inroads = 77,892); vueltas contra `r01`, `r03`, `r04`, `r05` con D-4; y, si T0 está hecha, los oráculos `c1x`/`c2x`. *Hecho cuando:* fallan por no existir los formatos.
  - [x] T3.2 `InroadsAxis.cs` (Windows-1252), `TopographAxis.cs` y `TritonAxis.cs`. *Hecho cuando:* T3.1 pasa.
- [x] **T4 — Ida y vuelta y casos límite (RF-4)**
  - [x] T4.1 Pruebas: `Eje1`, `Solera`, `N4_clotmin`, `N5_vertice` y un eje con ovoide hecho en la prueba, escritos y leídos en los 6 formatos (nodos a la precisión del formato); eje que empieza en clotoide, de un tramo, fichero vacío (mensaje con línea), destino existente. *Hecho cuando:* pasan (corrigiendo lo que haga falta en T1-T3).
- [x] **T5 — Tabla de nodos (RF-6)**
  - [x] T5.1 Pruebas de `AxisEntryTable.Append`, `ShiftPk` y `Reverse` sobre `Eje1` (nodos iguales a `AxisEdit`). *Hecho cuando:* fallan por no existir.
  - [x] T5.2 Los tres métodos en `AxisEntryTable`. *Hecho cuando:* T5.1 pasa.
- [x] **T6 — `ITEJECONVERTIR` (RF-5, D-6, D-7)**
  - [x] T6.1 `UI/AxisConvertForm.cs`, ajustes en `AxisUtilSettings` (formatos, velocidad, categoría) y `Commands/AxisConvertCommands.cs` (desde MDT y a MDT, con dibujo por `RunImport`). *Hecho cuando:* compila en AutoCAD y en BricsCAD Completa y Mínima.
- [x] **T7 — `ITEJEREVISAR` y botones de la tabla (RF-6, P-3, P-5)**
  - [x] T7.1 Botones *Insertar…*, *Desplazar P.K.…* e *Invertir* en `AxisEntryForm`; `ITEJEREVISAR` (eje, `.EJE` o LandXML; guardar `.EJE`/LandXML; alineaciones según P-3). *Hecho cuando:* compila en las tres configuraciones.
- [x] **T8 — Menú, cinta y ayuda (RF-7)**
  - [x] T8.1 `MdtMenuData`, `CommandTable`, `Plugin.cs`, README y `MenuTests`. *Hecho cuando:* `MenuTests` pasa con los conteos nuevos.
- [x] **T9 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T9.1 Sonda `ITPRUEBA062C` (`Cad/AxisConvertProbe.cs`) y su informe en verde en BricsCAD V25.
  - [x] T9.2 Pasada en pantalla de `ITEJECONVERTIR` y `ITEJEREVISAR`.
- [x] **T10 — Validación y cierre**
  - [x] T10.1 `CoreTests` completo, `VALIDACION_062c.md`, ORDEN, FICHA, REGISTRO, memoria; reinstalar; restaurar `config.xml` y OSMODE; commit local en `desarrollo_samuel`.
