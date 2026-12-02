# Tareas 053 — Puntos ▸ Crear Puntos

Spec `spec_053.md` (aprobada 02/12/2026) · Plan `plan_053.md` (aprobado 02/12/2026) · Rama `desarrollo_samuel`. Pruebas primero.

- [x] **T0** Pruebas del núcleo en rojo (`tests/CoreTests/Puntos053Tests.cs`) con los volcados `v1` a `v6` de §69; registro en `Program.cs`. *Hecho cuando* compila y fallan por falta de implementación. (RF-1 a RF-5)
- [x] **T1** `NearPointIndex` (≤ 1 mm en planta, rejilla) y numeración por candidato desde el mayor nombre numérico + 1. *Hecho cuando* pasan sus pruebas unitarias. (D-1, D-2)
- [x] **T2** `PointConvert.FromSurface`: 1321 puntos de `Solera.SUP` (vértice *i − 1*, `SUP-SOLERA`), segunda pasada 0. (RF-1)
- [x] **T3** `PointConvert.FromCross`: puntos de `Solera.TRA` (1764 a ≤ 0,01 m, nombres, códigos), rango 100-200 (487, nivel 2, `P.K.:…`), 86 perfiles y contorno de 206 vértices. (RF-2, D-2, D-3)
- [x] **T4** `PointConvert.FromProfile`: 91 puntos de tcpMDT + el 92.º (D-3), códigos del `.LON`. (RF-3)
- [x] **T5** `AttributeText` (capas, colores, visibles) y `PointEntryTable` (nombre siguiente, validación, repetidos; `v6_intro.txt`). Casos límite y rendimiento. (RF-4, RF-5, RNF-2)
- [x] **T6** CAD: `PointCreateCommands` (`ITPUNVERSUP`, `ITPUNEJETRA`, `ITPUNEJELON`, `ITPUNATRTXT`, `ITPUNENTRADA`) y `PointCreateService` (una transacción, capas, polilíneas, textos). (RF-6 a RF-9, RF-11)
- [x] **T7** `PointCreateSettings`, vistas previas y `PointEntryForm`. (RF-7 a RF-10)
- [x] **T8** Menú (`MdtMenuData`), cinta (`CommandTable`), `ITAYUDA`, README, `MenuTests`; sonda `ITPRUEBA053`. (RF-11)
- [x] **T9** Compilar BricsCAD, instalar, sonda en verde, pasada en pantalla (con aviso), `VALIDACION_053.md`, estados y copia a `im-terra\specs\053-puntos-crear-puntos\`. (RF-6 a RF-11)

## Notas (02/12/2026)
- T0-T5: `Puntos053Tests.cs` (8 pruebas) en verde. **Diferencias declaradas:** (1) el punto 83 del `.TRA` (distancia 0,000 tras −0,001 en el PK 19,458) queda con nuestro eje a 1,02 mm del 82 y, con la tolerancia de 1 mm (D-2), se crea: 1765 puntos frente a 1764 de tcpMDT, que sí conserva dos puntos a 1,000 mm (filas 4 y 5); (2) en el grupo de 4 puntos coincidentes del final (filas 1674, 1695, 1726, 1748) dejamos el primero (1674) y tcpMDT el último (1748) (D-2); (3) tcpMDT repite el primer vértice al final del contorno cerrado (206): nosotros no (205); (4) el `.LON` da 92 puntos (D-3). Malla como superficie (P-1): `PointConvert.FromGrid`.
- T6-T8: `PointCreateCommands`, `PointCreateService`, `PointCreateSettings`, `PreviewsPointCreate`, `PointEntryForm`, menú (276/59/260), cinta (Edición de puntos 18; 248), `ITAYUDA`, README, sonda `ITPRUEBA053`. Compila para BricsCAD V25 (*Completa*) e instalada (0 errores).
- T9 (sonda, con permiso de Samuel): primera pasada «TODO CORRECTO», pero las capturas destaparon tres fallos que la sonda no veía: (1) `pr053_dlg_entrada.png` en blanco (`DrawToBitmap` sin mostrar el cuadro: ahora se muestra fuera de la pantalla y se oculta); (2) vistas previas con el dibujo pegado abajo en paneles altos (marco centrado en el hueco libre); (3) notas de tres líneas y etiquetas («fuera del eje», «código → …») cortadas (la nota mide su altura). La sonda comprueba ahora que cada imagen tiene contenido (colores distintos) y que la tabla muestra 4 filas. Segunda pasada: **TODO CORRECTO**, `config.xml` sin cambios, capturas revisadas. CoreTests: los 5 fallos conocidos (`Ejemplo04\topografico.SUP`).
- T9 (pantalla, «haz pruebas tomando el control de pantalla»): las cinco órdenes sobre una copia de `Solera.dwg`, con un `U` tras cada una; menú y cinta. Corregido: iconos de la cinta con iniciales (códigos de Segoe MDL2 en lugar de Font-GIS; la sonda comprueba ahora todos los de la cinta), rótulos de PK pegados en el cuadro (dos alturas) y «1 puntos». Recompilado, reinstalado, sonda en verde e iconos vistos en pantalla; `config.xml` restaurado. Ver `VALIDACION_053.md`.
