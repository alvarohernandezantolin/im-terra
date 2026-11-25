# Plan — Spec 023: Mapas del terreno

**Estado del plan:** Planificada (21/11/2026; pendiente de aprobación de Samuel) · **Spec:** [`spec.md`](spec.md) (Aprobada 21/11/2026, D-A a D-I; 16 RF + RF-4b) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado en tcpMDT 25 (`Funciones_probadas.md` §26 y §27, `_pruebas\mapas023`); `[CÓDIGO]` leído en `im-terra`; `[REF]` `Mapas_realismo.md`.

## 1. Qué se construye
- **Núcleo sin CAD** (`IMTerra.Core/TerrainMaps/`): paletas (`.plm`, `colores*.dat`), clasificación, mapas de alturas, pendientes, orientaciones, flechas, rugosidad, visibilidad, línea de visibilidad y sombreado; rasterizado de un TIN; escritor de imagen TIFF + `.tfw`. Funciones puras que devuelven datos (caras con color, píxeles, estadísticas); el CAD solo las dibuja.
- **CAD** (`src/IMTerra`): `TerrainMapService` (dibuja caras 3D, flechas, leyenda, polilíneas de zonas e inserta la imagen en **una transacción**), `TerrainMapCommands` con 8 comandos, cuadros de opciones con vista previa, panel «Mapas» en cinta y menú, `ITAYUDA`, README.
- **Sin dependencias nuevas**: `BitMiracle.LibTiff.NET` ya está en el núcleo `[CÓDIGO IMTerra.Core.csproj]`. Sin cambios de formato de fichero; `config.xml` gana la sección opcional `TerrainMaps`.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `ISurface`, `Tin` (`X,Y,Z,T`, `FindTriangle`), `GridDem` (`Cols, Rows, X0, Y0, Dx, Dy, Data`, `ReadMde`, `Load`) | Entrada de cada mapa: TIN (triángulos) o malla (celdas) |
| `SurfaceManager.Get/Set` y `SurfacePicker` de `ITVOLUMEN` (`VolumeCommands.PickSurface`) | Superficie actual o fichero |
| `WorldFile` | Escribir el `.tfw` |
| `BitMiracle.LibTiff.NET` (`GeoTiff.cs`) | Escribir el TIFF |
| `ImageService.Insert` (`ITIMGINS`) | Insertar la imagen |
| `OptionsForm`, `Previews*`, `AppSettings` (`Settings.cs`) | Cuadros con vista previa y opciones |
| `CommandTable` (`IMTerra.Core`) | Botones de cinta y menú (una sola tabla) |
| `TerrainService` / `VolumeService` | Patrón para dibujar caras 3D por capa, leyenda y transacción |
| `RasterOps.SlopeAndRoughness` | **No se reutiliza**: su rugosidad es una desviación típica, la de tcpMDT es máx − mín |

## 3. Módulos (carpeta `IMTerra.Core/TerrainMaps/`)
| Archivo | Contenido | RF |
|---|---|---|
| `Palette.cs`, `PaletteIO.cs` | Intervalos `[mín, máx)`, color `R+256G+65536B`, paleta automática de N intervalos, 24 paletas, invertir; leer/escribir `.plm`, leer `colores*.dat` y `paletas.dat` | RF-1, RF-2 |
| `HeightMap.cs` | Celdas de 4 nodos válidos, color por la cota máxima | RF-3 |
| `SlopeMap.cs` | Pendiente por triángulo y con signo por dirección (N-S, S-N, E-O, O-E, dos puntos), ignorar sentido, rango, positivas/negativas, sin color | RF-4, RF-4b |
| `AspectMap.cs` | 8 sectores de 50 gon por acimut de descenso; horizontal sin color | RF-5 |
| `ArrowMap.cs` | Flechas: baricentro, escala, giro, texto | RF-6 |
| `Roughness.cs` | Máx − mín 3×3, sin dato si falta alguna cota | RF-7 |
| `Viewshed.cs` | Algoritmo de GDAL `gdal_viewshed` sobre un ráster de cotas, unión de observadores, áreas | RF-8 |
| `SightLine.cs` | Línea de visibilidad por segmentos (diseño propio) | RF-9 |
| `Hillshade.cs` | Sombreado de Horn con azimut/altitud, 1-255, 0 sin dato | RF-10 |
| `TinRaster.cs` | Rasteriza un `Tin` a un `GridDem` de píxel dado (1 m por defecto, tope de 4 millones de píxeles) | RF-8 |
| `ZoneContours.cs` | Agrupa triángulos conexos de la misma clase y extrae su contorno | RF-4b |
| `MapImage.cs` | TIFF RGB/gris sin compresión + `.tfw` y transparencia | RF-11 |
| `TerrainMapOptions.cs` | Opciones (paleta, N, capa, píxel, alturas, ángulos, factores) | RF-15 |

CAD: `Cad/TerrainMapService.cs`, `Commands/TerrainMapCommands.cs` (`ITMAPALT`, `ITMAPPEND`, `ITMAPDIR`, `ITMAPFLE`, `ITMAPRUG`, `ITMAPVIS`, `ITLINVIS`, `ITMAPSOMB`), `UI/PreviewsTerrainMap.cs`, `UI/TerrainMapSettings.cs`, panel «Mapas» en `CommandTable`.

## 4. Decisiones (con alternativa descartada)
1. **Visibilidad con el algoritmo de GDAL reimplementado, no llamando a GDAL.** `[APP §27]` tcpMDT = `gdal_viewshed` (100 % en `prueba_puntos`). *Descartado:* llamar a `gdal_viewshed.exe` (dependencia de binarios y licencias; RNF-3). *Riesgo:* mi primer intento (rayos con muestreo cada 40 m e interpolación bilineal) solo llegó al 95,9 % en `Ejemplo04`; el método de GDAL recorre cada celda comparando con la pendiente interpolada entre las dos celdas que cruza el rayo. La subtarea de visibilidad empieza por **un prototipo medido contra el oráculo** (T4.1) antes de comprometer el diseño.
2. **Pendiente por triángulo**, no por celda `[APP §27]`: es lo que dibuja tcpMDT; para una malla se triangula cada celda en dos triángulos (diagonal fija, **a verificar**: tcpMDT usa la malla en alturas por celda; las pendientes de malla no se observaron). *Descartado:* Horn por nodo.
3. **Alturas por celda con la cota máxima de los 4 nodos** `[APP §27]` (no la media).
4. **Rasterizar el TIN en memoria (1 m)** como tcpMDT y calcular sobre el ráster `[APP §27, D-A, D-I]`. *Descartado:* rayos directamente sobre el TIN (no coincidiría con tcpMDT al píxel).
5. **TIFF con LibTiff** y `.tfw` `[D-E]`, ya presente; *descartado:* PNG propio.
6. **Núcleo sin CAD y una sola fuente** (spec 012): todo lo geométrico va a `IMTerra.Core`; el CAD solo dibuja con la API común (`3DFACE`, `LINE`, `TEXT`, `Polyline`, `BlockReference`, `RasterImage`). Sin `Platform/` salvo hallazgo en BricsCAD.
7. **Flechas y zonas de diseño propio** `[D-D, RF-6]`: marcadas en la ayuda; no se promete igualar a tcpMDT.

## 5. Fases (se detallan en `tasks.md`)
T0 oráculos y esqueleto · T1 paletas · T2 alturas y rugosidad (exactos) · T3 pendientes, orientaciones y flechas · T4 visibilidad y línea de visibilidad · T5 sombreado · T6 imagen TIFF y rasterizado del TIN · T7 CAD: servicio, comandos, cuadros y cinta · T8 documentación y validación en BricsCAD V25.

## 6. Estrategia de pruebas
- **Núcleo, sin CAD** (`CoreTests`, `Program.cs`): pruebas sintéticas en memoria (mallas y TIN pequeños con respuesta calculada a mano) que **siempre** corren, y pruebas con oráculos reales que leen carpetas **externas** (`ITCP_EJEMPLOS25`, `ITCP_PRUEBAS25`) y se omiten con aviso si faltan (igual que las demás funciones).
- **Oráculos:**
  - Rugosidad: `Ejemplo04\1066_LID_X8.MDE` frente a `..._roughness.tif` (≤ 10⁻⁵; patrón de sin dato idéntico) `[RF-7, criterio 1]`.
  - Alturas: `alturas.plm` frente a `Mapas_elevation.tif` (≥ 99,99 %) y `prueba_puntos.MDE` frente a `alt_caras.txt` (182 caras, mismo color y vértices) `[RF-3, criterio 2]`.
  - Pendientes: `pend_maxima_caras.txt` y `pend_NS.txt` (mismo color, mismos sin color) `[RF-4, criterio 3]`.
  - Orientaciones: `dir_caras.txt` `[RF-5, criterio 4]`.
  - Flechas: `flechas.txt` (texto, giro, 177 de 178) `[RF-6, criterio 7]`.
  - Visibilidad: `prueba_puntos_viewshed.tif` (100 % de píxeles válidos) y `Ejemplo04` (≥ 99,9 %) `[RF-8, criterio 5]`.
  - Sombras: correlación ≥ 0,999 con `…_2024_12_2-9_45.tif` `[RF-10, criterio 6]`.
- **Datos derivados de tcpMDT** (los volcados `.txt` y `.tif`) viven en `Referencias\…\_pruebas\mapas023`; **no se copian al repositorio** (AGENTS.md). El repositorio solo lleva las pruebas y datos sintéticos.
- **CAD:** compilación del proyecto de BricsCAD V25 (etapas completa y mínima) y ejecución de los 8 comandos en BricsCAD V25 con `prueba_puntos` y `Ejemplo04` (cuenta de entidades, color de las caras, píxeles de la imagen). AutoCAD: lo prueba Álvaro (no se puede compilar aquí).
- **Rendimiento:** visibilidad y rugosidad de 363 852 celdas ≤ 10 s; pendientes de 200 000 triángulos ≤ 10 s (RNF-2).

## 7. Cobertura de RF
| RF | Parte del plan | Prueba |
|---|---|---|
| RF-1, RF-2 | `Palette*` | Sintéticas + lectura de `alturas.plm`, `pendientes.plm`, `colores*.dat` |
| RF-3 | `HeightMap` | Oráculo alturas |
| RF-4, RF-4b | `SlopeMap`, `ZoneContours` | Oráculo pendientes; zonas con malla pequeña |
| RF-5 | `AspectMap` | Oráculo orientaciones |
| RF-6 | `ArrowMap` | Oráculo flechas (texto y giro); posición y escala sintéticas |
| RF-7 | `Roughness` | Oráculo rugosidad |
| RF-8 | `Viewshed`, `TinRaster` | Oráculos de visibilidad |
| RF-9 | `SightLine` | Sintéticas (colina entre dos puntos) |
| RF-10 | `Hillshade` | Oráculo sombras |
| RF-11 | `MapImage` | Lectura del TIFF y del `.tfw` escritos |
| RF-12 a RF-16 | CAD | BricsCAD V25 |

## 8. Riesgos
- **R1 (alto): reproducir `gdal_viewshed`.** Mitigación: prototipo medido (T4.1) y, si no se llega al 100 %, se fija el umbral con lo logrado, se documenta la diferencia y se avisa a Samuel antes de seguir. Ya hay un oráculo de 5 220 píxeles visibles y 4 328 ocultos.
- **R2: malla triangulada por celda para las pendientes** (no observado): se marca como diseño propio hasta observarlo.
- **R3: sombras sin fecha/hora** (fuera de alcance) y parámetros de azimut/altitud ajustados, no medidos en la aplicación.
- **R4: imágenes enormes** (`Ejemplo04` = 363 852 celdas): escribir el TIFF por tiras y limitar el tamaño; aviso de celdas excesivas.
- **R5: caras 3D en AutoCAD/BricsCAD**: miles de entidades; una sola transacción y aviso previo.
- **R6: TIFF en AutoCAD/BricsCAD**: `RasterImage` admite TIFF; si falla en BricsCAD se mide y se cae a PNG.

## 9. Dependencias y cambios de formato
- Sin dependencias nuevas. Sin cambio de formato de datos; `config.xml` gana `TerrainMaps` (opcional).
- `CommandTable` gana el panel «Mapas» (los botones de la cinta y del menú salen de esa tabla). Si Álvaro unifica la «definición única de comandos» (T5 de la 012), el panel se adapta.
