# Tareas 055 — Puntos ▸ Códigos y resto

Spec `spec_055.md` (aprobada 04/12/2026; D-4 cambiado con P-2) · Plan `plan_055.md` (aprobado 04/12/2026) · Rama `desarrollo_samuel`. Pruebas primero.

- [x] **T0** Pruebas del núcleo (`tests/CoreTests/Puntos055Tests.cs`) con los datos de §71 (`r0`-`r6`, `r7_coddif.txt`, `r8_comparacion.txt`, `Demo1.pun`, `Demo1_mod.pun`, `MDT_es_copia.BDC`); registro en `Program.cs`. (RF-1 a RF-6)
- [x] **T1** `CodeLevels` (nivel por código, D-1) y `CodeFromPolylines` (vértices en planta, sustituir/añadir sin repetir, D-3). (RF-1, RF-2)
- [x] **T2** `DistinctCodes` (listado y `ListingTable`) y `BdcWriter` (filas de tcpMDT, añadir sin reescribir, codificación del fichero, valores por defecto de D-4). (RF-3, RF-4)
- [x] **T3** `PointFileCompare` (emparejado por nombre, solo en uno, azimut en gon) y `ListingSplit.LinesFor`/`TablesFor`; rendimiento. (RF-5, RF-6, RNF-3)
- [x] **T4** `PointCloudService` con `-POINTCLOUDATTACH` y formatos por CAD en `Platform/`. (RF-12, D-7)
- [x] **T5** `PointCodeCommands`: `ITPUNCLASIFICAR`, `ITPUNCODPOL`, `ITPUNCODDIF` (con *Añadir a BDC* y P-2), `ITPUNROTULAR`, `ITPUNCOMPARAR`, `ITPUNNUBE`. (RF-7 a RF-12, P-1 a P-5)
- [x] **T6** `PointCodeSettings`, `CodesForm` (códigos diferentes y comparación), `PreviewsPointCode`. (RF-7 a RF-11)
- [x] **T7** Menú, cinta, `ITAYUDA`, README, `MenuTests`; sonda `ITPRUEBA055`. (RF-13)
- [x] **T8** Compilar BricsCAD, instalar, sonda en verde (con permiso), pasada en pantalla (con aviso), `VALIDACION_055.md`, estados y copia a `im-terra\specs\055-puntos-codigos-y-resto\`. (todos)

## Notas
- **04/12/2026, T0-T7:** pruebas escritas antes que el núcleo (`Puntos055Tests.cs`, 7 pruebas); el núcleo salió en verde a la primera, así que no hubo una pasada «en rojo» más allá de no compilar. Reproducen los volcados de tcpMDT: 64, 10 y 6 puntos clasificados con los mismos niveles (salvo « BT», que aquí se reconoce: D-5 de la 054); códigos por polilíneas iguales que `r5`/`r6` salvo la repetición (D-3); las 19 filas de `r7_coddif.txt`; las diferencias de `r8_comparacion.txt` sin sus defectos.
- `CodeLevels`, `CodeFromPolylines`, `DistinctCodes`, `BdcWriter` (añade al final sin reescribir, con la codificación del fichero; nunca en `Program Files` ni en carpetas de Aplitop), `PointFileCompare`, `ListingSplit.LinesFor/TablesFor`.
- Nube: `PointCloudHost` en `Cad/` (AutoCAD: RCP, RCS) y en `Platform/Completa` (BricsCAD: E57, LAS, LAZ, PTS, PTX, HSPC), excluido en `generar-fuentes.ps1`; la orden manda `_.-POINTCLOUDATTACH "ruta"` y deja el resto de preguntas al usuario (se ve en pantalla).
- `ListingService.DrawTables` admite dibujar directamente con textos y líneas (P-1). `AddCodes` separa «dejar configurada la BDC» para que la sonda no toque `config.xml`.
- T8, sonda (con permiso de Samuel: «Sí, lanza la sonda»): `ITPRUEBA055` **TODO CORRECTO** a la primera (niveles iguales que tcpMDT en los 101 puntos; códigos por polilíneas; hipervínculo e incertidumbres conservados; BDC propia creada como copia + 8 códigos sin tocar la de tcpMDT; tablas de 103 × 5 y de textos y líneas; comparación; formatos de nube). `config.xml` y la copia de la BDC sin cambios. Las capturas destaparon tres defectos de las vistas previas (cabeceras pisadas en *Rotular*, etiquetas sobre la línea en *Asignar Códigos*, «dX» tapada en *Comparar*), corregidos y vistos de nuevo; tercera pasada **TODO CORRECTO**. Falta la pasada en pantalla (la nube de verdad).
- Menú 289 hechas / 55 en parte / 251 pendientes; *Puntos* sin pendientes ni «en parte»; cinta: *Edición de puntos* 31 botones, 261 en total. Compila para BricsCAD V25 (*Completa*) e instalada (0 errores).
- T8, pasada en pantalla (04/12/2026, «Ya puedes»; repetida la apertura porque la licencia en red estaba ocupada): las seis órdenes en BricsCAD V25 con `Demo1.pun`; un `U` tras *Clasificar* y *Rotular*; *Añadir todos a BDC* crea la BDC propia (copia de la de tcpMDT + 8) sin tocar la de tcpMDT; la nube `.laz` se inserta y BricsCAD sigue respondiendo. Defecto corregido: *Líneas* a 0 en el cuadro de *Rotular* (copia por XML de las opciones; `RowCount` y `Lines` pasan a serializarse; la sonda lo comprueba). En BricsCAD la lista de autocompletar corta el tecleo de órdenes: se escriben tecla a tecla. Detalle en `VALIDACION_055.md`.
