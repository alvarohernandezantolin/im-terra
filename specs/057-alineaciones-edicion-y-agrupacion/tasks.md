# Tareas 057 — Alineaciones ▸ Edición y agrupación de elementos

**Plan:** `plan_057.md` (aprobado el 05/12/2026) · Primero las pruebas (T0), después el código.

## T0 — Pruebas del núcleo (`tests/CoreTests/Alineaciones057Tests.cs`) — hecha (RF-1 a RF-10; 8 pruebas, todas bien)
Datos de entrada de `_pruebas\alineaciones_057\volcado.txt` (§73), escritos en la prueba.
- [x] **Partir y Unir:**
  - la curva del grupo 1715-1717 (R 52,2625, PK 78,352) en PK 98,876 → dos arcos con el mismo centro y a1 = 5,105096;
  - con «S», el segundo grupo conserva el PK 98,876 y hay un corte en la cadena;
  - *Unir* de vuelta → la curva original;
  - la clotoide R1↔R2 partida → R1↔Rm y Rm↔R2 continuas.
  - Errores: corte a ≤ 0,001 m de un extremo; *Unir* con distinto tipo, sin punto común, con azimuts distintos y el mismo elemento.
- [x] **Agrupar:**
  - 1721, 171F y 1720 en desorden, con el origen en el final de 1721 y PK 1000 → inversión y PK 1000, 1072,79223457405 y 1124,3813924511 (longitud 197,174);
  - dos curvas que no se tocan → una en el grupo y el motivo «no son consecutivos».
- [x] **Transformaciones:**
  - *Copiar* total 170B-170D a 420000, 4168900 → traslación con los mismos PK;
  - *Desplazar* 1E3E-1E3F a 420000, 4169550;
  - *Girar* 1E4F-1E50 a 50 → centro 420010,3553, 4169645,7107;
  - *Copiar* parcial → el tramo con sus PK.
- [x] **Adaptar a Rectas** 1724-1726 → vértice 420100, 4170000; PK 0 y 100.
- [x] **Conectar** 1E39 (pick en su final) a 1DE6 → centro 420406,066, 4173035,3553, R 50, sin agrupar.
- [x] **Edición en grupo:**
  - vértice 170B-170D con R 60 → L 47,124 y rectas recortadas;
  - C-C-C asimétrico (A1 40, A2 0) continuo;
  - editar un elemento → los siguientes se mueven sin deformarse;
  - *Borrar* uno → los siguientes llegan al final del anterior;
  - *P.K.* y *Invertir*.
- [x] **Sustituir:** la curva de 170B-170D partida en dos y trasladada vuelve a su sitio en lugar de la curva; azimut distinto → «Los azimuts son distintos»; final fuera de un nudo → error.
- [x] **Eje:**
  - 170B-170D → nodos del `alineaciones_057.EJE` a 0,001 m;
  - eje → grupo;
  - `AxisElement` con `Radius2` igual que `TraceElement` R1↔R2;
  - datos versión 2 con los tipos 4/5;
  - `.EJE` con clotoide entre radios → error.
- [x] **Rendimiento:** grupo de 100 elementos ≤ 200 ms.
- [x] **`MenuTests`:** las 13 entradas con su orden.

## T1 — Eje ampliado (P-1) — hecha (RF-10, D-8)
- [x] `AxisElement.Radius2` (`PointAt`, `RadiusAt`, `EndAzimuth`), copias e inversiones.
- [x] `AxisReport` y `AxisClothoid`.
- [x] Datos del eje con los tipos 4/5.
- [x] `AxisEje` rechaza la escritura de la clotoide entre radios.
- [x] `TraceElement.ToAxisElement`/`FromAxisElement`.

## T2-T4 — Grupo y operaciones (`TraceGroup`, `TraceGroupOps`, `TraceAxis`) — hechas (RF-1 a RF-10)
- [x] Grupo, continuidad, inversión, renumeración.
- [x] `Split`, `Join`, `Translate`, `RotateTo`, `CopyRange`.
- [x] `Chain`, `AdaptToLines`, `Connect`, `Substitute`.
- [x] `EditVertex` (`CurveClothoidLines` con A = 0), `EditElement`, `Remove`, `SetPk`.
- [x] `TraceAxis.ToAxis`/`FromAxis`.

## T5-T6 — CAD — hechas (RF-11, RF-12, RF-14 a RF-20)
- [x] `TraceGroupService`: `ReadGroup` (`ALIN`, `MDT` y mezcla; enlaces rotos y grupos cerrados) y `ApplyGroup` (en el sitio, `Reshape` de clotoides `LWPOLYLINE`/`POLYLINE`).
- [x] `TraceEditCommands`: las 13 órdenes con sus `Run…`.

## T7 — Cuadros — hecha (RF-13, RF-19)
- [x] «Alineaciones» con vista previa.
- [x] «Edición de Curva».
- [x] *Anterior/Siguiente* en los cuadros de la 056.
- [x] «Convertir a Eje» e informe de continuidad.

## T8 — Menú, cinta, ayuda y sonda — hecha (RF-21; la sonda está escrita, falta ejecutarla)
- [x] `MdtMenuData` y panel «Editar alineaciones».
- [x] `ITAYUDA` y README.
- [x] `ITPRUEBA057`.

## T9 — Comprobación y cierre — hecha
- [x] `CoreTests` (587 bien; solo los 5 fallos conocidos de `Ejemplo04\topografico.SUP`) y compilación para BricsCAD, etapas Completa y Mínima.
- [x] Sonda `ITPRUEBA057` (con permiso, «Ya puedes»): todo correcto, 59 comprobaciones.
- [x] Pasada en pantalla de las 13 órdenes y oráculo del `.EJE` de tcpMDT con una clotoide entre curvas (§73.3); el `.EJE` ya se escribe y se lee.
- [x] Validación (`VALIDACION_057.md`), documentación y commit local.
