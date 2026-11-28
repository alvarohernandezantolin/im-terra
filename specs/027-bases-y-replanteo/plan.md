# Plan 027a — Bases de replanteo y replanteo por eje, por PK y por puntos

**Spec:** [`spec_027.md`](spec_027.md) (Aprobada 28/11/2026) · **Estado:** Hecha con reservas (28/11/2026) · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Un módulo nuevo del núcleo, `IMTerra.Core/Staking/`, con tres piezas puras: el **modelo de base y su fichero** (`StakeBase`, `BaseFile`), el **cálculo de replanteo** (azimut, distancia, polar, bisección, cero recíproco) y el **cálculo por eje** (lista de PK, puntos a PK y desplazamiento, PK y desplazamiento de puntos), más las **tablas y textos** con el formato de tcpMDT. La capa CAD añade un servicio que dibuja y lee las bases como el bloque `BASE` de tcpMDT y comandos finos (diez de bases y cuatro de replanteo) con cuadro de opciones y vista previa, como las demás funciones. Se reutilizan sin cambios `AxisQuery` (X, Y, azimut y radio de un PK; PK y desplazamiento de un punto), `EjeFile`/`AxisEje`, `PointFile`/`PointRecord`, `PointService` y `ListingTable`. No cambia ningún formato existente.

## Módulos
| Módulo | Qué hace | RF |
|---|---|---|
| `Staking/StakeBase.cs` | Modelo (nombre, X, Y, Z, anamorfosis, código), validación (nombre alfanumérico de hasta 8, código de hasta 14), clave de duplicado (mismo nombre o mismas X, Y a 0,5 mm) y `StakeCode.Format(pk, desplazamiento)` = `PK<pk>,<desp>` con el redondeo de `%.0f` (`MidpointRounding.ToEven`) | 1 |
| `Staking/BaseFile.cs` | Lectura y escritura del `.BSE`: `nombre X Y Z anamorfosis código` con CRLF, tres decimales y ocho en la anamorfosis; lectura tolerante (espacios, tabuladores, comas, líneas vacías y `*`) con avisos | 2 |
| `Staking/Staking.cs` | `Azimuth(x1,y1,x2,y2)` en gon (`atan2(dX, dY)`, 0-400), `Distance`, `AngleUnit` (Gon, Grados) y conversión; `StakeFrame` (estación, referencia, método) con la cabecera (azimut, distancia entre bases, `C.H`) y `Read(x, y)` → azimut y distancia 1 y 2 (polar, bisección según coordenadas y cero recíproco) | 3, 4 |
| `Staking/StakeAxis.cs` | `Pks(axis, pk0, pk1, intervalo, singulares)` (inicial, intervalos, final y singulares marcados, sin fundir, con el singular primero); `Offsets(valor, lado)` (−d, +d); `PointsAt(axis, pares PK-desplazamiento)` (X, Y, azimut y radio del eje; omite con aviso los PK fuera); `ProjectPoints(axis, puntos)` (PK y desplazamiento, orden por PK; omite con aviso los que no proyectan) | 5, 6, 7 |
| `Staking/PkdFile.cs` | Lectura del `.PKD` (dos columnas, espacios o tabuladores, comas decimales) con avisos | 8 |
| `Staking/StakeTables.cs`, `StakeListing.cs` | `StakeRow` (PK, desplazamiento, X, Y, Z, azimut/distancia 1 y 2, radio, código, singular) y `StakeTable` (cabecera de bases); `StakeListing.Text/Csv/Table/Pun` con los formatos observados: polar `PK RET X Y Z Az Dist Código`, bisección con dos parejas por punto, **listado completo** (PK, desp, X, Y, Z, azimut a 3 decimales, radio, código), puntos (`nombre,código`, renumerado) | 9 |
| `src/IMTerra/Cad/StakeBaseService.cs` | `EnsureBlock` (bloque `BASE` con los atributos `NOMBRE`, `COTA`, `ANAMORF`, `COMENT` de altura 1,5 en los desplazamientos observados), `Insert/ReadAll/Update/Delete` sobre la capa `TOPO-BASES` (azul), con la cota como Z del bloque | 10 |
| `src/IMTerra/Commands/StakeBaseCommands.cs` | `ITBASEINSERTAR`, `ITBASEEJE`, `ITBASEPUNTOS`, `ITBASEAPUNTOS`, `ITBASEIMPORTAR`, `ITBASEEXPORTAR`, `ITBASELISTAR` (tabla con localizar), `ITBASEEDITAR`, `ITBASECOTA` (absoluta o relativa) e `ITBASEBORRAR` | 10 |
| `src/IMTerra/Commands/StakeoutCommands.cs` | `ITREPEJE`, `ITREPPKDESP`, `ITREPPUNTOS`, `ITREPPUNTOSEJE`: elegir eje y bases, calcular, escribir texto, CSV o `.PUN`, entregar el listado | 11, 12, 13 |
| `src/IMTerra/UI/StakeSettings.cs`, `PreviewsStake.cs`, `Cad/StakeProbe.cs` | `AppSettings.Replanteo` (capa, extensión, decimales de la cota, unidad del azimut, decimales del listado), vistas previas y sonda `ITPRUEBAREP` | 14 |

## Decisiones técnicas
- **T-1 Azimut y distancia en `Staking`, no en `AxisQuery`:** `AxisQuery` ya da azimut del eje en gon; el de replanteo (de una base a un punto) es otra cosa y se escribe aparte con las fórmulas observadas (`C.H = 400 − az(E→R)`, azimut desde la dirección a la otra base). Alternativa descartada: reutilizar `AxisMath` (queda para el eje). [APP §57; CÓDIGO]
- **T-2 PK de replanteo:** lista propia (`StakeAxis.Pks`) y no `PavementMeasure.PkList` porque tcpMDT **no funde** los PK coincidentes y deja el singular delante; el singular es el inicio de cada elemento del eje. [APP §57; CÓDIGO]
- **T-3 El desplazamiento y el lado:** el desplazamiento se guarda con signo (izquierda negativo, derecha positivo) y `Offsets` genera −d, +d o solo uno según el lado; en «Ambos» sale primero −d. [APP §57]
- **T-4 Z de las filas:** vacía en el núcleo (`NaN`) y **0.000** en el texto y la tabla, como tcpMDT. [APP §57; duda 5 de la spec]
- **T-5 Bloque `BASE`:** se crea a partir de una definición idéntica a la observada (atributos, alturas y desplazamientos); si el dibujo ya trae el bloque de tcpMDT se **usa tal cual** (mismos nombres). La cota se lee de `COTA` si la Z del bloque es 0 por si un dibujo viene de otro origen. [APP §57; spec D-2]
- **T-6 `.BSE`:** fin de línea CRLF, `CultureInfo.InvariantCulture`, nombres en orden de nombre al escribir. [APP §57]
- **T-7 Puntos del dibujo:** los de IM-Terra (`PointService.Collect` con la selección de `PointEditCommands.ChoosePoints`); «puntos desde bases» los inserta con `PointService.Insert` con el nombre y el código de la base. [CÓDIGO; spec D-5]
- **T-8 Texto:** se escribe con columnas fijas y con el redondeo de .NET `ToString("0.000")`; el **texto sin bases lleva 6 columnas y la bisección dos parejas**, sin las rarezas de tcpMDT. [spec D-4]
- **T-9 Unidad del azimut:** `AngleUnit` en los ajustes; el núcleo trabaja siempre en gon y convierte en las tablas. [spec D-3]

## Riesgos
1. **Bases sin observar** (insertar, importar, listar, editar, mover, cotas, borrar, desde puntos): se implementan con el manual y se declaran sin oráculo.
2. **Bloque `BASE`:** posición de los atributos observada con un solo dibujo; si otro dibujo de tcpMDT trae otras alturas, se respetan las suyas (T-5).
3. **Anamorfosis** (cambiar escala del bloque) sin observar: se guarda en `ANAMORF` y se usa como escala de inserción.
4. **Orden de los PK coincidentes** observado en un solo eje.
5. **Azimut en grados** sin observar en tcpMDT: opción propia.
6. **AutoCAD** no probado; BricsCAD V25 con sondas.

## Estrategia de pruebas
- **`CoreTests`** (nuevo `StakingTests.cs`, con `ITCP_PRUEBAS25` → `_pruebas\replanteo_027`): (a) `.BSE` de `bases1.BSE` leído y reescrito **idéntico byte a byte**; (b) `rep_eje_a.txt`: lista de PK y marcas idéntica y X, Y de cada fila a 0,001 con el eje `firme.EJE`; (c) `rep_eje_pol.txt` (azimut a 0,0001 g, distancia a 0,001 m, X e Y a 0,001); (d) bisección y cero recíproco con los números de las capturas (`Az/Dist 1` y `2`, `C.H`, distancia entre bases); (e) `pkd_listado.txt` línea por línea con `pkd1.PKD` (PK 600 omitido); (f) `reppun_pol.txt`/`.PUN` y la tabla de puntos respecto a eje; (g) propiedades (A→B y B→A a 200 g; cero recíproco con la referencia = 0 g; ida y vuelta PK/desplazamiento ↔ X, Y a 1 mm; singulares sin fundir); (h) casos límite (eje sin tramos, intervalo ≤ 0, PK invertidos, estación = referencia, nombre inválido, duplicados, `.BSE` con líneas ilegibles, `.PKD` vacío); (i) rendimiento: 100 000 PK en ≤ 3 s.
- **BricsCAD V25** (Completa) con la sonda `ITPRUEBAREP` (bases dibujadas, leídas, editadas y reescritas; los cuatro replanteos con las dos salidas); Mínima solo compila; AutoCAD sin probar.
- `MenuTests`: panel nuevo y total de botones actualizados.

## Dependencias y cambios de formato
Sin dependencias nuevas. Se **añaden** los formatos `.BSE` y `.PKD` (los de tcpMDT, ya existentes en su mundo) y la sección opcional `Replanteo` de `config.xml`; no se cambia ningún formato existente.

## Cobertura de RF
RF-1 `StakeBase`; RF-2 `BaseFile`; RF-3 y RF-4 `Staking`; RF-5, RF-6 y RF-7 `StakeAxis`; RF-8 `PkdFile`; RF-9 `StakeTables`/`StakeListing`; RF-10 `StakeBaseService` y `StakeBaseCommands`; RF-11, RF-12 y RF-13 `StakeoutCommands`; RF-14 `StakeSettings`, `PreviewsStake`, README, `ITAYUDA` y sonda.
