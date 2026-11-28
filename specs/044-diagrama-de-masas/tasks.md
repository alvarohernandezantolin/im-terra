# Tareas 044 — Diagrama de masas (`ITMASAS`)

**Spec:** [`spec_044.md`](spec_044.md) · **Plan:** [`plan_044.md`](plan_044.md) (aprobado 29/11/2026) · **Rama:** `desarrollo_samuel` · Una subtarea = un commit; las pruebas van primero.

## T0 — Estudio del `.DMS` de tcpMDT (puerta go/no-go, D-2)
- [x] **T0.1** Generar con tcpMDT `.DMS` de **datos distintos** (par de `.TRA` recortado a otro número de perfiles, con y sin vertederos y acopios) y comparar bytes con `Ejemplo03.DMS`; documentar los campos de la cabecera en `Referencias` (`formato_DMS.md`). **RF-7.** Hecho cuando: hay una tabla de campos con los que dependen del número de perfiles y de vertederos y acopios, y una decisión **go / no-go** escrita en `REGISTRO.md`.
- [~] **T0.2** *(descartada: no-go, 29/11/2026; ver `formato_DMS.md`)* Escribir un `.DMS` con la plantilla de tcpMDT y comprobar en tcpMDT que lo abre y dibuja lo mismo. **RF-7.** Hecho cuando: el diagrama dibujado desde el `.DMS` escrito por IM-Terra coincide con el de `Ejemplo03.DMS`.

## T1 — Tramos y bloques (núcleo)
- [x] **T1.1** Prueba y `Masas/MassStretch.cs` + `MassCalc.cs`: tramos desde `CrossVolumeResult` (diferencia de acumulados) y desde `CubicationResult`, con factores. **RF-1.** Hecho cuando: con Ejemplo03 y factores 1,1/0,9 los tramos coinciden con los registros del `.DMS` de tcpMDT a ≤ 0,01 m³ y con factores 1,0 coinciden con `ITTRAVOLUMEN`.
- [x] **T1.2** Prueba y `Masas/MassBlocks.cs`. **RF-2.** Hecho cuando: salen T1 PK 5-185 (4 950,8), D1 185-320 (1 174,7) y T2 320-421,096 (11 640,5) y se cumplen las propiedades (suma de bloques = suma de tramos).
- [x] **T1.3** Prueba y `Masas/MassCurve.cs`. **RF-3.** Hecho cuando: los vértices coinciden con `dump_lineal.txt` (99 vértices, abscisas = PK − 5, máximos 295,521 y −897,834) a ≤ 0,001.

## T2 — Vertederos, acopios, costes y movimientos (núcleo)
- [x] **T2.1** Prueba y `Masas/MassModel.cs`: sitios, tabla de costes (escalón inferior) y validaciones. **RF-4, RF-5.** Hecho cuando: tarifa 0,72 a 182,5 y 1 167,5 m y 0,75 a 2 000 m; errores de nombre repetido, capacidad y PK fuera del eje.
- [x] **T2.2** Prueba y `Masas/MassModel.cs`: vertedero, acopio, compensar, borrar y borrar todo. **RF-6.** Hecho cuando: D1 → V1 da 1 174,656 m³, 182,5 m y 154,35 €, quedan 3 825,344 en el vertedero; D1 → V2 da 1 167,5 m y 987,42 €; mover y borrar deja los volúmenes como estaban.

## T3 — Fichero `.DMS` (núcleo)
- [x] **T3.1** Prueba y `Masas/DmsFile.cs`: **escritura y lectura de un `.DMS` propio de texto** (firma `IMTERRA-DMS 1`) y **lectura de mejor esfuerzo de uno de tcpMDT** (Tabla 2 de 40 B por PK y vertederos del final). **RF-7.** Hecho cuando: ida y vuelta sin pérdidas; se leen de `A0.DMS` los 98 perfiles (PK y neto, a ≤ 1e-6) y de `Ejemplo03.DMS` los vertederos V1 y V2.

## T4 — Dibujo (núcleo)
- [x] **T4.1** Prueba y `Masas/MassDraw.cs`: `DrawPlan` de la curva por tramos y de los bloques con capas, colores y textos de tcpMDT. **RF-3, RF-8.** Hecho cuando: capas, número de entidades y posiciones de `dump_lineal.txt` y `dump_acumulado.txt` coinciden (≤ 0,001) salvo las polilíneas duplicadas.

## T5 — CAD
- [x] **T5.1** `Cad/MassService.cs`, `UI/MassSettings.cs`, `UI/PreviewsMass.cs` e `ITMASAS` (cálculo, dibujo, `.DMS` y resumen) con rutina interna. **RF-8.** Hecho cuando: compila (BricsCAD Completa y Mínima) y su rutina interna dibuja los dos diagramas en sus capas.
- [x] **T5.2** Cuadro con tablas editables y movimientos por clic sobre el borde del bloque (con la lista como respaldo), `Aplicar` y `Localizar`. **RF-9.** Hecho cuando: compila y la rutina interna crea y borra un movimiento a un vertedero.
- [x] **T5.3** Panel «Diagrama de masas», `Plugin.cs`, README, `MenuTests` (207 botones) y sonda `ITPRUEBAMASAS`. **RF-10.** Hecho cuando: los recuentos cuadran y la sonda de BricsCAD V25 (Completa) da todo correcto.

## T6 — Validación
- [x] **T6.1** `VALIDACION_044.md`, `specs/044-diagrama-de-masas/` en el repo, filas en `ORDEN.md` y `specs/README.md`, `REGISTRO.md`. **Todos.** Hecho cuando: `CoreTests` solo con los 5 fallos conocidos, sonda correcta y veredicto escrito.
