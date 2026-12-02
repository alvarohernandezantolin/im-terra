# Tareas 052 — Líneas de Rotura: Calcular Talud

Plan aprobado el 02/12/2026 («Sí, apruebo»; P-1 a P-3 como se recomendaban). Tests primero; una subtarea cada vez; cada una compila y pasa `CoreTests` antes de la siguiente. Oráculos: `Referencias\Analisis_tcp_MDT\_pruebas\talud_052\` (`t1` a `t8`, `Terreno.SUP`).

- [x] **T0** — `tasks_052.md` y anotación de la aprobación (RF todos).
- [x] **T1** — `OpenSlopeRoof` (RF-1). T1.1 prueba: los vértices de contacto de `t2`, `t3`, `t4` y `t5` cumplen la cota del techo del lado (rising/falling, taludes por tramo) a ≤ 0,01 m. T1.2 `OpenSlopeRoof.Build` (planos por tramo, tapones, cuñas, lado izquierdo, derecho y *Ambos*). **Hecho cuando** pasan.
- [x] **T2** — Contacto de la abierta (RF-2). T2.1 `EarthContact.CollectFacets` (cambio mínimo, la batería de la 047 igual). T2.2 `SlopeContact` (cadenas continuas) para abiertas; prueba contra `t2` a `t5`: cada vértice de tcpMDT tiene uno nuestro a ≤ 0,01 m y los nuestros incluyen el tramo que tcpMDT no dibuja. **Hecho cuando** pasan y la 047 sigue verde.
- [x] **T3** — Cerradas (RF-2): `SlopeContact` con `SlopeRoof` fuera y dentro, modos ascendente, descendente y ambos; pruebas con `t1` (83) y `t8` (67).
- [x] **T4** — Líneas de rotura (RF-3): punto de la polilínea de la faceta que gobierna; recuentos 79, 63, 15, 6, 33 y 16 (`t1`, `t8`, `t2`, `t3`, `t4`, `t5`).
- [x] **T5** — Peines (RF-4): `SlopeCombs`; recuentos y longitudes con `t1` (299 + 331 ± 3 %) y `t2`.
- [x] **T6** — Redondeo y cota variable (RF-5, P-1): `SlopeCorners` y cota por vértice; `t6` y `t7`.
- [x] **T7** — CAD (RF-6 a RF-8): `SlopeService`, `ITROTTALUD`, ajustes, cuadro y vistas previas.
- [x] **T8** — Menú, cinta, `ITAYUDA`, README y `MenuTests` (RF-9; 271 / 59 / 265, cinta 243).
- [x] **T9** (02/12/2026: sonda en verde, pasada en pantalla y `VALIDACION_052.md`) — Sonda `ITPRUEBA052` con BricsCAD cerrado (copia de `config.xml`); aviso y espera antes de abrir BricsCAD; pasada en pantalla; `VALIDACION_052.md` RF por RF; copia a `im-terra\specs\052-…\`, `ORDEN.md`, `REGISTRO.md`, memoria y versión en desarrollo instalada.

## Notas de la ejecución (02/12/2026)
- T1 a T6: `OpenSlopeRoof`, `SlopeContact` (cadenas continuas, líneas de rotura con abanico en las esquinas y extremos), `SlopeCombs`, `SlopeCorners` (cono de 5°) y `EarthContact.CollectFacets`; 9 pruebas «Talud 052» en verde. **Diferencias con tcpMDT, declaradas en las pruebas:** el contacto continuo tiene 2 vértices menos que las dos polilíneas de tcpMDT en la cerrada hacia fuera (sus 2 puntos de unión repetidos); hacia dentro, 2 vértices y 2 líneas de rotura más (los cruces del contacto con dos ingletes, que tcpMDT no pone); en las abiertas, alguna línea más en el abanico del tapón; peines ±3 % fuera y ±6 % dentro; con redondeo, el cono de 5° tiene un error de la cota de ≈ 0,1 % de r/talud (0,13 m a 200 m en `t7`). `t7` tenía «Redondear» marcado: sus extremos son conos.
- T7 y T8: `TaludService`, `TaludCommands` (`ITROTTALUD`), `TaludSettings`, `PreviewsTalud`, `TaludProbe` (`ITPRUEBA052`); menú 271/59/265, cinta 243 (panel «Líneas de rotura» 18), `ITAYUDA` y README. Compila para BricsCAD V25 (*Completa*).
