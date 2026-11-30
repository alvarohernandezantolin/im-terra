# Validación — Spec 027b: Listados de replanteo por segmento

**Fecha:** 30/11/2026 · **Spec:** [`spec_027b.md`](spec.md) (Aprobada 30/11/2026) · **Plan:** [`plan_027b.md`](plan.md) (aprobado 30/11/2026) · **Rama:** `desarrollo_samuel`
**Veredicto: cumplida con reservas.** Dando al núcleo la geometría de tcpMDT, **Líneas, Cunetas, Taludes, Plataformas y Capas** reproducen los listados de tcpMDT 25 (Ejemplo10) a **≤ 0,0011 m**, sin filas de más ni de menos en los P.K. comunes, y **Transversales** reproduce sus 1 339 filas distintas a ≤ 0,0011 m. La ruta desde un segmento propio (`.ITSEG`) solo se ha validado por coherencia, porque IM-Terra no lee el `.SEG` de tcpMDT.

## Resultados de las pruebas
- `CoreTests`: **489 correctas** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); **ocho pruebas nuevas «Listados: … (spec 027b)»** en `tests/CoreTests/SegmentStakeTests.cs`, y `MenuTests` con 209 botones.
- BricsCAD V25 **Completa**: sonda `ITPRUEBAREPSEG` ([`repseg_probe_027b_completa.txt`](repseg_probe_027b_completa.txt)): **todas las comprobaciones correctas** (los seis listados con su fichero de texto, CSV y `.PUN`, capa y espesor, transversales, bases del dibujo con bisección, errores, vistas previas y botones). **Mínima** compila (0 errores).
- Cuadro de `ITREPSEGMENTO` abierto en pantalla (secciones, selector y vista previa). Allí se vio que «Resultado» salía antes que «Cotas y capas»; se corrigió renumerando las categorías (compila; no se volvió a mirar).

## Oráculos de tcpMDT 25 (Ejemplo10, `_pruebas\replanteo_027b` y `replanteo_027`)
| Listado | Filas contrastadas | Desplazamiento | X e Y | Cota | Terreno |
|---|---|---|---|---|---|
| Líneas | 474 de 488 | 0,0005 | 0,0011 | 0,0005 | — |
| Cunetas | 126 de 130 | 0,0004 | 0,0009 | 0,0005 | 0,0005 |
| Taludes | 91 de 93 | 0,0005 | 0,0007 | 0,0005 | 0,0005 |
| Plataformas | 15 de 15 | ≤ 0,001 | 0,0007 | 0,0003 | 0,0005 (pendiente idéntica) |
| Capas | 192 de 198 | exacto | 0,0007 | 0,0005 | — (mismos «PSing») |
| Transversales | 1 339 distintas de 1 505 | exacto | 0,0011 | exacta | — |
| P.K. y singulares | 65 de 65 | — | — | — | — |

Las filas sin contrastar de Líneas, Cunetas, Taludes y Capas son las del P.K. final (507,067), que no está en el volcado de perfiles (llega a 505).

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | P.K. del listado | `TestSegmentStations`: los 65 de tcpMDT, sin repetidos, singulares, rango, adicionales, intervalo en curva y errores — correcto (el intervalo distinto en curva, sin observar) |
| RF-2 | Nombres de las líneas | `TestSectionLines`: PK 0 de Ejemplo10; sección sintética con banqueta, arcén, dos carriles, berma y muro — correcto |
| RF-3 | Replanteo de líneas | `TestSegmentListings` (oráculo), filtros por familia y lado, espesor solo en la plataforma — correcto |
| RF-4 | Tabla de cotas | `TestSegmentPlatformAndElevations`: columnas de izquierda a derecha, 369,518 en el eje del PK 100 y hueco en el PK 105 como tcpMDT — correcto con reservas (sin exportación de tcpMDT) |
| RF-5 | Plataformas y cunetas | Oráculos — correcto; pendiente de cunetas distinta (reserva 3) |
| RF-6 | Taludes | Oráculo; sin terreno o talud que no llega, no se informa y se avisa — correcto |
| RF-7 | Capas | `TestLayerListing`: oráculo; capas inferiores, subrasante, fuera de la plataforma, capa inexistente — correcto con reservas (reserva 2) |
| RF-8 | Transversales | `TestTraStakeout` (oráculo), lado, rango, código inexistente — correcto |
| RF-9 | Bases | `TestSegmentStakeFromSegment` y sonda: azimut y distancia con las rutinas de la 027a — correcto (sin oráculo propio: las de la 027a sí lo tienen) |
| RF-10 | Salidas | `TestSegmentStakeFormats`: líneas de texto **iguales carácter a carácter** a las de tcpMDT; tabla, CSV y `.PUN` — correcto |
| RF-11 | Comandos, cuadro y vista previa | Sonda y cuadro en pantalla — correcto con reservas (reserva 6) |
| RF-12 | Panel, ayuda, README, `MenuTests`, ajustes y sonda | 209 botones, `ITAYUDA`, README, `AppSettings.Replanteo`, sonda correcta — correcto |
| RNF-1 | Núcleo sin CAD, sin dependencias ni formatos nuevos | `CoreTests` — correcto |
| RNF-2 | 20 km cada 10 m en ≤ 10 s | 2 001 P.K., 18 009 filas de líneas y los demás listados en **0,14 s** (sin la ventana ni la tabla del dibujo) — correcto |
| RNF-3 | Mismas cotas que la 038 | `TestSegmentStakeFromSegment`: idénticas en cada P.K. — correcto |

## Reservas
1. **Ruta desde `.ITSEG`:** sin oráculo de tcpMDT (no se lee su `.SEG`). Los oráculos de segmento se comprueban con la geometría de tcpMDT (perfiles de la 038) anclada en la cota de la rasante de `firme.RAS`.
2. **Capas de firme inferiores:** en tcpMDT solo se observó la primera capa (que da la rasante). Para las demás se toma **su cara superior** y solo baja las líneas de la plataforma. Fuera de la plataforma, Capas sale sin cota.
3. **Pendiente en Cunetas y Taludes:** tcpMDT escribe `0.0000`; IM-Terra escribe la pendiente real del tramo hacia el eje (como pide la RF-5), positiva si cae hacia fuera. En Plataformas coincide con tcpMDT; el signo de un tramo que suba no se observó.
4. **Defectos no replicados (D-4):** P.K. final repetido; **además, hallado al implementar**, en Transversales tcpMDT repite los 14 perfiles de P.K. singular fuera de la rejilla (por eso su fichero tiene 1 505 filas y no 1 339; se corrigió el criterio 1 de la spec); azimut y distancia al origen en Capas; pendiente `100000000.0000` en el eje.
5. **Códigos propios** donde tcpMDT no se observó: `Arcén n`, `Berma n` y `Cun fondo` (este solo en la tabla de cotas), y 45 y 48 en Plataformas. Una cuneta de más de dos tramos da todos sus vértices interiores como fondo.
6. **Cuadros:** no se recorrió con el ratón la ejecución de los dos comandos desde su cuadro (sí sus rutinas en la sonda); el cuadro de `ITREPTRANSVERSALES` no se abrió en pantalla.
7. **X e Y a 0,0011 m** en Líneas y Transversales: 0,0001 por encima del 0,001 que pedía el criterio 1, por el redondeo a tres decimales de los desplazamientos de entrada.
8. **Fuera de alcance:** Muros y Cajeo (sin datos), Sección Sencilla, diferencia de cota, códigos especiales, distancias al eje y retranqueo en Líneas, vértices de rasante y cambios de sección como P.K., *Dibujar* e *Imprimir*.
9. **AutoCAD:** no probado (las DLL no están instaladas aquí).

## Cambios en código compartido
`AreasSegment.At` (los perfiles en unos P.K. dados; `Build` lo usa y no cambia su resultado), `StakeTable` y `StakeListing` (dos tipos de tabla más), `Previews.For`, `StakeSettings`, `CommandTable`, `Plugin.cs` y `MenuTests`.
