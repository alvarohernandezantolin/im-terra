# Tareas 027a — Bases de replanteo y replanteo por eje, por PK y por puntos

**Spec:** [`spec_027.md`](spec_027.md) · **Plan:** [`plan_027.md`](plan_027.md) (aprobado 28/11/2026) · **Rama:** `desarrollo_samuel` · Una subtarea = un commit; las pruebas van primero.

## T1 — Bases (núcleo)
- [x] **T1.1** Prueba y `Staking/StakeBase.cs`: validación del nombre (hasta 8 alfanuméricos) y del código (hasta 14), duplicado por nombre o por X, Y, y `StakeCode.Format` con el redondeo `%.0f` (110,5 → 110; −2,5 → −2). **RF-1.** Hecho cuando: casos válidos e inválidos, duplicados y los códigos `PK100,-5`, `PK110,3`, `PK250,10`, `PK507,-2` pasan.
- [x] **T1.2** Prueba y `Staking/BaseFile.cs`: lectura y escritura del `.BSE`. **RF-2.** Hecho cuando: `bases1.BSE` se lee, se reescribe **idéntico byte a byte** y las líneas ilegibles, con comas o tabuladores, dan aviso.

## T2 — Cálculo de replanteo (núcleo)
- [x] **T2.1** Prueba y `Staking/Staking.cs` (azimut en gon, distancia, `AngleUnit`). **RF-3.** Hecho cuando: A→B y B→A difieren en 200 g, los cuatro cuadrantes, el punto coincidente y la conversión a grados pasan, y BR1→PK100/+5 da 193,8343 g y 10,000 m.
- [x] **T2.2** Prueba y `StakeFrame` (polar, bisección según coordenadas, cero recíproco, cabecera con `C.H`). **RF-4.** Hecho cuando: las filas de `rep_eje_pol.txt` y las de las capturas de bisección y cero recíproco (160,8031 g; 188,4934/399,9999; 354,6374/5,8591) salen a 0,0001 g y 0,001 m.

## T3 — Cálculo por eje (núcleo)
- [x] **T3.1** Prueba y `Staking/StakeAxis.cs` (`Pks`, `Offsets`). **RF-5.** Hecho cuando: la lista de PK y las marcas de `rep_eje_a.txt` salen idénticas (singulares sin fundir y delante) y los PK invertidos o el intervalo ≤ 0 dan error.
- [x] **T3.2** Prueba, `StakeAxis.PointsAt` y `Staking/PkdFile.cs`. **RF-6, RF-8.** Hecho cuando: `pkd1.PKD` da las cinco filas de `pkd_listado.txt` (X, Y a 0,001, azimut y radio a 0,001) y avisa del PK 600.
- [x] **T3.3** Prueba y `StakeAxis.ProjectPoints`. **RF-7.** Hecho cuando: los puntos `BR1…BR4` dan PK 100/8/60 (59,999)/495,2 y desplazamiento −5 ordenados por PK, y la ida y vuelta PK y desplazamiento ↔ X, Y es de 1 mm.

## T4 — Tablas y salidas (núcleo)
- [x] **T4.1** Prueba y `StakeTables.cs`/`StakeListing.cs` (tabla, texto, CSV, `.PUN`, listado completo). **RF-9.** Hecho cuando: los textos de `rep_eje_pol.txt`, `pkd_listado.txt`, `reppun_pol.txt` y el `.PUN` salen **iguales línea a línea** y el texto de la bisección y el CSV tienen las columnas esperadas.
- [x] **T4.2** Prueba y `StakeOut` (une eje, bases, método y opciones y devuelve la tabla; PK/desplazamiento, `.PKD` y puntos). **RF-5 a RF-9.** Hecho cuando: el replanteo del eje de `firme.EJE` con BR1/BR2 da la tabla de las capturas, 100 000 PK en ≤ 3 s y los errores esperados (eje sin tramos, estación = referencia).

## T5 — Bases en el dibujo (CAD)
- [x] **T5.1** `Cad/StakeBaseService.cs`: bloque `BASE`, capa `TOPO-BASES`, insertar, leer, actualizar y borrar. **RF-10.** Hecho cuando: compila (AutoCAD y BricsCAD) y la sonda dibuja y relee cuatro bases con los atributos y desplazamientos observados.
- [x] **T5.2** `Commands/StakeBaseCommands.cs` (diez comandos) y `UI/StakeSettings.cs` con la vista previa. **RF-10, RF-14.** Hecho cuando: compila, cada comando tiene su `Run` interno y la sonda los ejerce (insertar, eje, puntos, a puntos, importar, exportar, listar, editar, cota, borrar).

## T6 — Replanteo (CAD)
- [x] **T6.1** `Commands/StakeoutCommands.cs` (`ITREPEJE`, `ITREPPKDESP`, `ITREPPUNTOS`, `ITREPPUNTOSEJE`) y `PreviewsStake.cs`. **RF-11 a RF-13.** Hecho cuando: compilan y la sonda ejerce las cuatro rutinas con las dos salidas (listado y texto).
- [x] **T6.2** Panel y botones, `Plugin.cs`, README, `ITAYUDA`, `MenuTests` y sonda `ITPRUEBAREP`. **RF-14.** Hecho cuando: los conteos de `MenuTests` cuadran y la sonda de BricsCAD V25 (Completa) da todo correcto; la etapa Mínima solo compila.

## T7 — Validación
- [x] **T7.1** `VALIDACION_027.md` (RF por RF y reservas), `specs/027-bases-y-replanteo/` en el repo, filas en `ORDEN.md` y `specs/README.md`, `REGISTRO.md`. **Todos.** Hecho cuando: `CoreTests` solo con los 5 fallos conocidos, sonda correcta y veredicto escrito.
