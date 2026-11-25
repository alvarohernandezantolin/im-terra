# Tareas — Spec 023: Mapas del terreno

**Estado:** Hecha con reservas (21/11/2026)
Una subtarea = un commit en `desarrollo_samuel` (`T2.1 (RF-7): …`). **Tests primero.** Tras cada subtarea: `dotnet build` del núcleo (net46 y net8.0), `CoreTests`, y cuando toque el CAD, compilación de BricsCAD V25 (`-p:BricsDir="C:\Program Files\Bricsys\BricsCAD V25 en_US" -p:Etapa=Completa` y `Minima`). Las pruebas con oráculos leen `ITCP_EJEMPLOS25` (`C:\MDT25_Ejemplos`) e `ITCP_PRUEBAS25` (`…\_pruebas`) y se omiten con aviso si faltan.

## T0 — Oráculos y esqueleto
- [x] **T0.1** (RF-1…RF-11) Carpeta `IMTerra.Core/TerrainMaps/`, `TerrainMapTests*.cs` con ayudantes para leer `.MDE`/GeoTIFF, `.tif` RGB, `.tfw` y los volcados `.txt` de `_pruebas\mapas023`; prueba «oráculos presentes» (falla a propósito sin `ITCP_PRUEBAS25` solo si no se define `ITCP_SIN_EJEMPLOS25`, como las demás). *Hecho cuando:* compila y la prueba lee los 5 volcados y 4 imágenes.

## T1 — Paletas (RF-1, RF-2)
- [x] **T1.1** Test + `Palette`: intervalos `[mín, máx)`, color `R+256G+65536B`, clasificación y recuento de sin color. *Hecho cuando:* `alturas.plm` y `pendientes.plm` clasifican las cotas/pendientes de sus filas y el color `14251977` = (201,119,217).
- [x] **T1.2** Test + `PaletteIO`: leer/escribir `.plm` (primer entero conservado), leer `colores*.dat` (`$BBGGRR`) y `paletas.dat` (24 paletas). *Hecho cuando:* ida y vuelta de `.plm` idéntica; lee las 5 `colores*.dat` de `_fuentes_locales`.
- [x] **T1.3** Test + paleta automática (N intervalos iguales entre mín y máx, invertir). *Hecho cuando:* con 45,085-52,663 y N=10 da los límites de §27.

## T2 — Alturas y rugosidad (RF-3, RF-7) — exactos
- [x] **T2.1** Test + `Roughness`: máx − mín 3×3, sin dato si falta alguna. *Hecho cuando:* `Ejemplo04` frente a `..._roughness.tif` ≤ 10⁻⁵ y mismo patrón de sin dato; sintética a mano.
- [x] **T2.2** Test + `HeightMap`: celdas de 4 nodos válidos y color por la cota máxima. *Hecho cuando:* `Ejemplo04` frente a `Mapas_elevation.tif` ≥ 99,99 % y `prueba_puntos.MDE` frente a `alt_caras.txt` (182 caras).
- [x] **T2.3** `.MDE` de rugosidad con la misma rejilla (escritor de `GridDem`, si falta) y paleta automática de rugosidad. *Hecho cuando:* lee el `.MDE` escrito y coincide con la rugosidad.

## T3 — Pendientes, orientaciones y flechas (RF-4, RF-4b, RF-5, RF-6)
- [x] **T3.1** Test + `SlopeMap` pendiente máxima por triángulo con paleta y sin color ≥ 100 %. *Hecho cuando:* `pend_maxima_caras.txt` (167 coloreadas, 11 sin color).
- [x] **T3.2** Test + pendiente con signo por dirección (N-S, S-N, E-O, O-E, dos puntos), «Ignorar sentido», «Aplicar rango», positivas/negativas. *Hecho cuando:* `pend_NS.txt` (177 coloreadas, 1 sin color) y sintéticas del signo.
- [x] **T3.3** Test + `AspectMap`: 8 sectores de 50 gon por acimut de descenso; horizontal sin color. *Hecho cuando:* `dir_caras.txt` (178 triángulos) y límites de sector exactos.
- [x] **T3.4** Test + `ArrowMap`: texto con la pendiente a 3 decimales, giro (ángulo matemático − 90°), baricentro y escala propios. *Hecho cuando:* texto y giro iguales a `flechas.txt` y 177 flechas de 178.
- [x] **T3.5** Test + `ZoneContours`: agrupa triángulos conexos de la misma clase y extrae su contorno. *Hecho cuando:* sintética de 3 zonas con sus polilíneas cerradas.
- [x] **T3.6** Triangulación de malla por celda para las pendientes de malla (diseño propio). *Hecho cuando:* sintética de un plano inclinado da la misma pendiente en todas las celdas.

## T4 — Visibilidad y línea de visibilidad (RF-8, RF-9) — riesgo R1
- [x] **T4.1** **Prototipo medido** de `Viewshed` (tipo `gdal_viewshed`: por celda, comparando con la pendiente interpolada entre las dos celdas que cruza el rayo; altura del observador sobre el terreno, destino 0, sin curvatura) contra `prueba_puntos_viewshed.tif` y `Ejemplo04`. *Hecho cuando:* se anota el porcentaje alcanzado; **si no llega al 100 % / 99,9 %, se para y se avisa a Samuel con la diferencia**.
- [x] **T4.2** Test + `Viewshed` final: unión de observadores, distancia máxima, sin dato oculto, áreas visible/oculta. *Hecho cuando:* los oráculos del criterio 5.
- [x] **T4.3** Test + `TinRaster` (rasterizar un `Tin` a píxel dado, tope de 4 millones de píxeles) y visibilidad de un TIN. *Hecho cuando:* el ráster de `prueba_puntos.SUP` iguala a `prueba_puntos.tif` (≤ 10⁻⁴ m en píxeles válidos) y la visibilidad coincide.
- [x] **T4.4** Test + `SightLine`: segmentos visibles/ocultos con el terreno interpolado (diseño propio). *Hecho cuando:* sintética con una colina entre dos puntos.

## T5 — Sombreado (RF-10)
- [x] **T5.1** Test + `Hillshade` (Horn, azimut/altitud, 1-255, 0 sin dato). *Hecho cuando:* correlación ≥ 0,999 con `…_2024_12_2-9_45.tif` con 177,8° y 43,3°; se anota el ajuste exacto de la fórmula de GDAL.

## T6 — Imagen (RF-11)
- [x] **T6.1** Test + `MapImage`: TIFF RGB/gris sin compresión por tiras + `.tfw` + transparencia. *Hecho cuando:* se lee de vuelta con `GeoTiff`/LibTiff y el `.tfw` coincide; 363 852 píxeles ≤ 2 s.

## T7 — CAD (RF-12 a RF-16)
- [x] **T7.1** `TerrainMapOptions` + sección `TerrainMaps` de `AppSettings` (con y sin ella). *Hecho cuando:* ida y vuelta de `config.xml`.
- [x] **T7.2** `TerrainMapService`: caras 3D por capa con color (`420`+`62`), leyenda, «Limpiar/Aislar capa», exageración de cota, aviso de celdas, **una transacción** por mapa. *Hecho cuando:* compila en BricsCAD V25.
- [x] **T7.3** Comandos `ITMAPALT`, `ITMAPPEND`, `ITMAPDIR` con cuadros y vista previa; panel «Mapas» en `CommandTable`. *Hecho cuando:* ejecutados en BricsCAD con `prueba_puntos`: mismas caras y colores que tcpMDT.
- [x] **T7.4** `ITMAPFLE`, `ITMAPRUG`, `ITMAPSOMB` (+ inserción de imagen con `ITIMGINS`). *Hecho cuando:* ejecutados en BricsCAD con `Ejemplo04`.
- [x] **T7.5** `ITMAPVIS` e `ITLINVIS` (puntos o capa de observadores; avisos de cota 0 y sin puntos). *Hecho cuando:* `prueba_puntos` con la capa de observadores iguala la imagen de tcpMDT.
- [x] **T7.6** Errores claros y sin entidades a medias (RF-16); un solo `U` deshace cada mapa. *Hecho cuando:* probado sin superficie, sin observador y cancelando.
- [x] **T7.7** `ITAYUDA`, README y botones; marcar como diseño propio flechas, zonas y línea de visibilidad. *Hecho cuando:* `ITAYUDA` lista los 8 comandos.

## T8 — Documentación y validación
- [x] **T8.1** `docs/pruebas-bricscad.md` (API medida, resultados frente a tcpMDT, rendimiento) y `docs/plataformas.md` si procede.
- [x] **T8.2** `VALIDACION.md` RF por RF con veredicto y `pr.md`; estado `Hecha` en `REGISTRO.md` y `ORDEN.md`.
