# Tareas 064a — Longitudinales ▸ ficheros `.LON`

Plan aprobado el 11/12/2026 («Sí, apruebo»; P-1 a P-6). Primero las pruebas; oráculos en `_pruebas\longitudinales_064a\`.

- [x] **T1 — Núcleo** (RF-1 a RF-9)
  - [x] T1.1 `Longitudinales064aTests`: editar (`e01`-`e03`), mezclar (`m01`), mezclar con `.TRA` (`x01`), comparar (`c01`), desde `.TRA` (`t01`, `t02`, `p01`), regresión (`r03`, `r04` y los casos de D-7), desde el dibujo (`d01`, `d02`) y entrada manual (`n01`).
  - [x] T1.2 `LonEdit`, `LonCompare`, `LonFromTra`, `LonRegression`, `LonFromDrawing` y `LonManual` en `IMTerra.Core/LongProfile/`.
- [x] **T2 — CAD** (RF-10 a RF-19)
  - [x] T2.1 `ITPEREDITAR`, `ITPERMEZCLAR`, `ITPERMEZCLATRA`, `ITPERCOMPARAR`, `ITPERDETRA` e `ITPERPKTRA`, con sus ajustes y vistas previas.
  - [x] T2.2 `ITPERENTRADA` (`LonEntryForm`), `ITPERREGRESION` e `ITPERDEDIBUJO`.
  - [x] T2.3 Menú, cinta, `ITAYUDA`, README y `MenuTests`; compilar AutoCAD y BricsCAD Completa y Mínima. *(BricsCAD Completa y Mínima correctas; AutoCAD no se puede compilar en este equipo: faltan sus DLL, como en las specs anteriores.)*
- [x] **T3 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T3.1 Sonda `ITPRUEBA064A` en verde. *(27 comprobaciones, TODO CORRECTO.)*
  - [x] T3.2 Pasada en pantalla. *(Siete órdenes; ver `VALIDACION_064a.md`.)*
- [x] **T4 — Validación y cierre**
  - [x] T4.1 `CoreTests` completo, `VALIDACION_064a.md`, ORDEN, FICHA, REGISTRO, memoria y copia en `im-terra\specs\`; reinstalar; commit local.
