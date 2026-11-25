# Validación de la spec 023

# Validación — Spec 023: Mapas del terreno

**Fecha:** 21/11/2026 · **Spec:** [`spec.md`](spec.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits T0.1 a T8.1)
**Veredicto: spec cumplida con reservas** (AutoCAD sin probar; flechas, zonas y línea de visibilidad de diseño propio; cinco comandos solo recorridos con la sonda, no con su diálogo).

## Resultados de las pruebas
- `CoreTests`: **195 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno es nuevo). Las 22 pruebas `Mapas: …` pasan; el núcleo compila en net46 y net8.0.
- Proyecto de **BricsCAD V25** (etapas Completa y Mínima): 0 errores y 0 avisos. El proyecto de AutoCAD **no se pudo compilar** aquí (sin sus DLL).
- BricsCAD V25.2 Pro: `ITPRUEBAMAPAS` (los 8 mapas sin diálogos con `prueba_puntos.SUP`) y los comandos reales `ITMAPALT`, `ITMAPPEND` (167 caras 3D, las de tcpMDT) e `ITMAPVIS` hasta su cuadro; cancelar no deja entidades. Detalle en `docs/pruebas-bricscad.md`.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Paletas `.plm`, `colores*.dat`, `paletas.dat`; color `R+256G+65536B`; `[mín, máx)` | `TestPaletteClassify`, `TestPaletteIO`: OK; lee los `.plm` de `Ejemplo04` y las 7 `colores*.dat`; ida y vuelta de `.plm` idéntica |
| RF-2 | Paleta automática de N intervalos | `TestPaletteAuto`: los 10 colores de las alturas de tcpMDT, iguales |
| RF-3 | Alturas por celda, máximo de 4 nodos | `TestHeightMap`: `Ejemplo04` frente a `Mapas_elevation.tif` **11 de 359 231 celdas distintas (0,003 %)**; `prueba_puntos`: 182 caras, color y cota iguales |
| RF-4 | Pendiente por triángulo, con signo, rango, negativas | `TestSlopeMap` (a mano) y `TestSlopeMapOracle`: **167 coloreadas y 11 sin color** (máxima) y **177 y 1** (Norte-Sur), colores iguales a los de tcpMDT |
| RF-4b | Designar, ignorar sentido, rango, contornos de zonas | Sintéticas OK; en BricsCAD, 101 contornos de zonas de Norte-Sur. **Diseño propio** (no observado en tcpMDT) |
| RF-5 | Orientación en 8 sectores de 50 gon | `TestAspectMap`, `TestAspectMapOracle`: **177 de 177 triángulos con el mismo color**; el horizontal queda sin color, como en tcpMDT |
| RF-6 | Flechas: texto, giro, posición, escala | `TestArrowMapOracle`: **177 flechas, texto y giro iguales**; posición (baricentro) y escala **de diseño propio** |
| RF-7 | Rugosidad máx − mín 3×3, sin dato | `TestRoughness`: `Ejemplo04` **dif. máx. 0** y mismo patrón de sin dato que el `.tif`; `MdeWriter` reescribe `1066_LID_X8.MDE` byte a byte |
| RF-8 | Visibilidad con `gdal_viewshed`; TIN → ráster de 1 m | `TestViewshedOracle`: `prueba_puntos` **0 de 5 650 píxeles distintos**; `Ejemplo04` **99,908 %** (332 distintos por el JPEG del `.tif`); ráster del TIN **5 650 de 5 650 iguales** (muestreo en la esquina inferior izquierda); 14 ms para 362 603 píxeles y 3 observadores |
| RF-9 | Línea de visibilidad | `TestSightLine` (colina, rampa, errores): OK. **Diseño propio**; en BricsCAD 1 `Polyline3d` |
| RF-10 | Sombreado con azimut y altitud | `TestHillshade`: igual a `gdaldem hillshade` salvo ±1 nivel; frente al mapa de sombras de tcpMDT **correlación 0,9999 y mismo patrón de sin dato**. La fórmula exacta de tcpMDT y su relación con la fecha y la hora no se reprodujeron |
| RF-11 | Imágenes TIFF + `.tfw`, transparencia | `TestMapImage`: RGB y 8 bits leídos de vuelta, mundo correcto, 757 × 479 píxeles en ms; la transparencia es `RasterImage.Fade`. Nombres de salida `<superficie>_elevation/_slope/_slope_direction/_slope_dir/_roughness/_viewshed/_hillshade` (D-H) |
| RF-12 | 8 comandos con cuadro y vista previa, cinta, menú, `ITAYUDA`, README | Panel «Mapas» (62 botones en `CommandTable`, prueba actualizada); `ITAYUDA` y README al día. Vistas previas comprobadas a mano en `ITMAPALT`, `ITMAPPEND` e `ITMAPVIS` |
| RF-13 | Capas `MAPA-*`, leyenda, limpiar/aislar capa, exageración, aviso de celdas | En BricsCAD: caras en `MAPA-ALTURAS`, `MAPA-PENDIENTES`, `MAPA-PENDIENTES-DIR`…; leyenda con título y filas de color; «Aislar» y la exageración sin probar en vivo |
| RF-14 | Imagen insertada con `ImageService` | 1 `RasterImage` por mapa de imagen en BricsCAD |
| RF-15 | Sección `TerrainMaps` de `config.xml` | `AppSettings.TerrainMaps` serializa con y sin sección (el `config.xml` de Samuel se restauró tras las pruebas); sin la sección, valores por defecto |
| RF-16 | Errores claros y una transacción por mapa | Sin observadores, sin superficie, observador fuera o sobre un hueco: mensaje claro; cancelar el cuadro no deja entidades. Un solo `U` por mapa **no se comprobó** (una transacción por mapa por diseño) |

## Criterios de finalización de la spec
1. Rugosidad ≤ 10⁻⁵ y mismo sin dato → **cumplido** (dif. 0).
2. Alturas ≥ 99,99 % y 182 caras → **cumplido** (99,997 % y 182 caras iguales).
3. Pendientes (167/177 caras y sin color) → **cumplido**.
4. Orientaciones → **cumplido** (177 de 177; el triángulo horizontal sin color como tcpMDT).
5. Visibilidad 100 % y ≥ 99,9 % → **cumplido** (100 % y 99,908 %).
6. Sombras correlación ≥ 0,999 → **cumplido** (0,9999).
7. Flechas: texto, giro y número → **cumplido** (177 de 178).
8. Compila en BricsCAD V25 y los comandos se ejecutan → **cumplido** (con las reservas de abajo); AutoCAD lo prueba Álvaro.

## Reservas
- **AutoCAD:** sin compilar ni probar; las fuentes compartidas usan la API común, medida en BricsCAD. BricsCAD V26 (.NET 8) sin equipo.
- **Diseño propio (no observado en tcpMDT):** posición y escala de las flechas, «Designar», «Ignorar sentido», «Aplicar rango», contornos de zonas, línea de visibilidad, triangulación por celda para las pendientes de una malla y las paletas por defecto de IM-Terra.
- **Sombras:** sin fecha y hora; la fórmula exacta de tcpMDT sin reproducir (±6 niveles).
- **Comandos sin recorrer con su diálogo en vivo:** `ITMAPDIR`, `ITMAPFLE`, `ITMAPRUG`, `ITMAPSOMB`, `ITLINVIS`; la designación de observadores con el ratón; «Aislar capa», la exageración de cota y la transparencia.
- **Oráculos de tcpMDT:** viven fuera del repo (`ITCP_EJEMPLOS25`, `ITCP_PRUEBAS25`); sin ellos esas pruebas se omiten con aviso.
- El `prueba_puntos.MDE` de 5 m original se perdió al ejecutar la visibilidad (tcpMDT lo sobrescribe) y se reconstruyó desde sus caras 3D.
