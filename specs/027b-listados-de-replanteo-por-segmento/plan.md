# Plan 027b — Listados de replanteo por segmento

**Spec:** [`spec_027b.md`](spec.md) (Aprobada 30/11/2026) · **Estado:** Aprobado (30/11/2026) e implementado · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Todos los listados de segmento salen de **una sola fuente**: el perfil de proyecto de cada PK (`ProjectProfile`, spec 038), el mismo que miden las áreas. Sobre él, el núcleo **nombra las líneas** de la sección (eje, carriles, pie de firme, cuneta, cabeza y pie de talud) y cada listado es una forma distinta de recorrer esas líneas. Transversales es independiente: solo eje y `.TRA`. Las salidas, las bases y los métodos son los de la 027a. En el CAD hay dos comandos con cuadro y vista previa.

## Módulos del núcleo (`IMTerra.Core/Staking/`)
| Módulo | Qué hace | RF |
|---|---|---|
| `SegmentStations.cs` | PK del listado: inicial, intervalo en recta y en curva o clotoide (contado desde el inicio de cada tramo curvo si es distinto), singulares = inicios de elemento del eje, PKs adicionales y final; ordenados y sin repetidos (0,0005 m); cada PK dice si es singular | 1 |
| `SectionLines.cs` | De un `ProjectProfile`, la lista de líneas con nombre, lado, número desde el eje, desplazamiento, cota de rasante y código de tcpMDT; cabeza o pie de talud solo si el extremo toca el terreno (tolerancia 0,01 m), con aviso si no llega | 2, 6 |
| `SegmentListing.cs` | **Líneas** (líneas elegidas, lado, capa o espesor), **Taludes** (código 200), **Plataformas** (80, 30, 0) y **Cunetas** (98 y 97) con cota roja y pendiente, y **Cotas** (tabla PK × línea) | 3, 4, 5, 6 |
| `LayerListing.cs` | **Capas:** cota de la rasante con peralte en cada distancia al eje, interpolada en los tramos de plataforma del perfil, menos la profundidad de la capa elegida o el espesor; `PSing` | 7 |
| `TraStakeout.cs` | **Transversales:** vértices del `.TRA` por código y lado, con X e Y sobre el eje | 8 |
| `StakeTable.cs` y `StakeListing.cs` (ampliados) | Tipos nuevos de tabla: «líneas» (texto `PK RET X Y Z azimut distancia código`) y «plataforma» (`PK RET X Y Zrasante pendiente Zterreno código`); `ListingTable`, CSV, texto y `.PUN`; lecturas de bases con `StakeFrame` | 9, 10 |

## CAD (`src/IMTerra`)
| Fichero | Qué hace | RF |
|---|---|---|
| `Commands/SegmentStakeCommands.cs` | `ITREPSEGMENTO` (selector de listado) e `ITREPTRANSVERSALES`; cargan el segmento como `AreasCommands`; entregan el listado con `ListingCommands.Deliver` y escriben texto, CSV o `.PUN`; rutinas internas `Run…` sin cuadro para la sonda | 9-11 |
| `UI/SegmentStakeSettings.cs` | Opciones de los dos cuadros, con `EnabledIf` según el listado; las líneas se eligen por familias (Eje, Carriles, Arcenes, Bermas, Pie de firme, Cunetas, Cabeza y pie de talud) | 11 |
| `UI/PreviewsSegmentStake.cs` | Vista previa: una sección de muestra con las líneas elegidas resaltadas y, en Transversales, un perfil con los puntos del código | 11 |
| `Cad/SegmentStakeProbe.cs` | `ITPRUEBAREPSEG` | 12 |
| `Plugin.cs`, `CommandTable.cs`, README, `MenuTests`, `AppSettings.Replanteo` | 2 botones en el panel «Replanteo» (207 → **209**) y ajustes | 12 |

## Decisiones técnicas
- **T-1 — Una sola fuente, `ProjectProfile`.** Las líneas se deducen del **tipo de cada tramo** (`StretchKind`), no de los códigos del solver. Así el mismo código sirve para el segmento propio y para la geometría de tcpMDT de los oráculos, y las cotas no pueden separarse de las de la 038 (RNF-3). *Descartado:* llamar a `SectionSolver` aparte y usar sus códigos (dos fuentes que pueden divergir y sin forma de probarlo contra tcpMDT).
- **T-2 — Numeración de líneas.** Desde el eje hacia fuera, por lado: `Carril 1`, `Carril 2`…; cuneta: el vértice entre el pie de firme y el talud más alejado es el **borde** (`Cun`, 98) y el más bajo, el **fondo** (97). Una cuneta de más de dos tramos informa sus vértices intermedios como fondo y lo declara. [APP §61]
- **T-3 — Capa de firme.** Elegir una capa da **su cara superior**: rasante menos los espesores de las capas de encima (con la primera capa sale la rasante, lo observado). Se aplica solo a las líneas de la plataforma (eje, carriles, arcenes, bermas); cuneta y taludes quedan como están. Las capas inferiores **no se observaron**: queda declarado.
- **T-4 — PK sin los del `.PER` y el `.SOB`.** A diferencia de las mediciones de firmes (`PavementSegment.Pks`), los singulares son solo los inicios de elemento del eje, que es lo observado [APP §61]; no se reutiliza esa función ni `StakeAxis.Pks` (que conserva repetidos, como la 027a).
- **T-5 — Sin formatos ni dependencias nuevas.** Solo se escriben texto, CSV y `.PUN`, ya existentes.

## Riesgos
1. **Secciones con bermas de talud o varias filas de talud:** habrá vértices intermedios de talud; solo el extremo exterior es cabeza o pie. Se prueba con una sección sintética.
2. **Muros** (`StretchKind.Wall`): sus vértices no se nombran (Muros está fuera de alcance); no deben romper la numeración.
3. **PK final de Ejemplo10** (507,067): no está en el volcado de perfiles (llega a 505), así que sus 14 filas de Líneas, 4 de Cunetas y 2 de Taludes no se contrastan.
4. **Pendiente en Plataformas y Cunetas:** el texto de Cunetas observado trae `0.0000` en todas las filas y el de Plataformas porcentajes; hay que fijar la regla de cada uno al escribir la prueba y declararla si no cuadra.
5. **Clasificación de la cuneta en los perfiles del oráculo:** `FromPolylines` recibe cuántos tramos son cuneta (2 a la izquierda en Ejemplo10); desde `.ITSEG` los da el solver.

## Estrategia de pruebas
- **`CoreTests`** (nuevo `SegmentStakeTests.cs`, `ITCP_PRUEBAS25`):
  - `SegmentStations`: los 65 PK de `lineas_todo.txt` desde `firme.EJE` (RF-1), repetidos, intervalo en curva y errores.
  - **Transversales:** las 1 339 filas distintas de `transversales_mdt.txt` (1 505 con las repetidas) desde `firme.EJE` y `firme.TRA`, a ≤ 0,001 (criterio 1).
  - **Líneas, Cunetas y Taludes:** con los perfiles de `areas_038\perfiles_dump.txt`, `firme.EJE` y la cota del eje de `firme.RAS`, las filas de los PK ≤ 505: 474, 126 y 91 filas, desplazamiento, X, Y y Z a ≤ 0,003 y misma línea (criterios 2 y 4). La viabilidad ya está comprobada: desplazamientos a ≤ 0,0005 y cota coherente a ≤ 0,0009 en esas filas.
  - **Capas:** `capas_mezcla.txt` (criterio 3), a ≤ 0,003.
  - **Plataformas y Cotas:** `replanteo_027\platafor_list.txt` y los valores del PK 100 de §57.
  - **Segmento propio:** con una sección y un terreno sintéticos, las cotas de los listados son las del perfil de la 038 (criterio 5); bermas, sin cuneta, talud que no llega, muro.
  - Textos: formato de línea frente a los ficheros de tcpMDT sin los defectos (D-4); bases con los métodos de la 027a.
  - Rendimiento: 20 km cada 10 m en ≤ 10 s (RNF-2).
- **BricsCAD V25:** `ITPRUEBAREPSEG` (cada listado, sus salidas, vistas previas y botones), en Completa; compilar también Mínima. Los cuadros se miran en pantalla. AutoCAD sin probar.

## Cobertura RF → partes
RF-1 `SegmentStations` · RF-2 `SectionLines` · RF-3 a RF-6 `SegmentListing` · RF-7 `LayerListing` · RF-8 `TraStakeout` · RF-9 y RF-10 `StakeTable`/`StakeListing` · RF-11 comandos, ajustes y vista previa · RF-12 panel, ayuda, README, `MenuTests` y sonda.
