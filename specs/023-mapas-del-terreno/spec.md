# Spec interna 023 — Mapas del terreno (alturas, pendientes, orientaciones, flechas, rugosidad, visibilidad y sombras)

**Estado:** Hecha con reservas (21/11/2026) · **Fase:** F2 · **Depende de:** 001 (hecha), 005 (superficies), 018 (imágenes y georreferencia, hecha), 012 (capa de compatibilidad) · **Estimación:** 12-18 días (M-L) · **Referencia de Álvaro:** no existe spec de Álvaro para esta función (la spec 023 de este fichero es interna y provisional).

## Contexto y objetivo
IM-Terra no tiene mapas temáticos del terreno. tcpMDT 25 (menú «Mapas») los genera a partir de una superficie (`.SUP`) o malla (`.MDE`): **alturas, pendientes, orientaciones, flechas de pendiente, visibilidad, línea de visibilidad, sombras y rugosidad**, como caras 3D por capa o como imagen georreferenciada. Esta función los añade con **las reglas que tcpMDT aplica de verdad** (observadas en BricsCAD V25 y reconstruidas con `Ejemplo04`), con un **núcleo sin CAD** (`IMTerra.Core/TerrainMaps/`) y comandos `IT…` para AutoCAD y BricsCAD. El núcleo tiene hoy `RasterOps.SlopeAndRoughness`, pero **su rugosidad es una desviación típica y no la de tcpMDT** (máx − mín): no se reutiliza para este fin.

## Lo observado (Paso 0) y lo que se sabe
Detalle y volcados en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§26** (reconstrucción con los `.tif` de `Ejemplo04`) y **§27** (ejecución en BricsCAD V25, `_pruebas\mapas023\`).
- **[APP] Pendiente por triángulo:** `100·|∇z|` del plano de cada triángulo; color por intervalo `[mín, máx)` de la paleta; ≥ 100 % sin color y se avisa del número. Con una dirección (N-S…) la pendiente lleva **signo (positivo si el terreno sube en esa dirección)** y se usa la paleta de positivas (0-100) o de negativas (−10000-0). [§27]
- **[APP] Orientación:** 8 sectores de 50 gon centrados en N, NE, E, SE, S, SW, W, NW, medidos como **acimut del descenso en gon desde el norte, sentido horario**. [§27]
- **[APP] Alturas:** una cara 3D de cuatro vértices por celda con los cuatro nodos válidos; **color = intervalo de la cota máxima de los cuatro nodos**; paleta automática de **10 intervalos iguales** entre la cota mínima y la máxima de la malla. [§26, §27]
- **[APP] Rugosidad:** **máximo − mínimo de las 9 cotas de la ventana 3×3**, sin dato si falta alguna (bordes incluidos); exacto a 3,8·10⁻⁶. [§26]
- **[APP] Visibilidad:** primero rasteriza el TIN a un GeoTIFF de cotas (píxel de 1 m en la prueba) y calcula la visibilidad sobre ese ráster con **el algoritmo de GDAL `gdal_viewshed`** (altura del observador sobre el terreno, destino a 0): **100 %** de coincidencia en `prueba_puntos`, **99,91 %** en `Ejemplo04`. [§27]
- **[APP] Flechas:** una inserción del bloque `FLECHA` y un texto (pendiente % a 3 decimales) por triángulo; giro = acimut de descenso en ángulo matemático − 90°. **Posición y escala sin reconstruir.** [§27]
- **[EJEMPLO] Sombras:** valores continuos 1-255 (sombreado), 0 sin dato; ajuste con azimut ≈ 177,8° y altitud ≈ 43,3° (correlación 0,9999). Fecha/hora y la aplicación sin observar. [§26]
- **[EJEMPLO] Color y paletas:** entero `R + 256·G + 65536·B` (en `.dat`, `$BBGGRR`); `.plm` = línea con un entero + filas `color,mín,máx,rótulo` (el entero inicial no es el nº de filas); `colores*.dat` = `mín⇥máx⇥índice CAD⇥$BBGGRR⇥leyenda`. [Funciones_probadas §26; Formatos_de_fichero]
- **[CÓDIGO]** `GridDem` (`ReadMde`, GeoTIFF, ASC), `ISurface`, `Tin`, `SupFile`, `WorldFile`, `GeoTiff.ReadDem`, `ITIMGINS` (inserta imagen con fichero de mundo) y `ITSUPDIB` (dibuja caras 3D) existen. No hay escritor de GeoTIFF/imagen ni paletas.

## Usuarios
Ingenieros y topógrafos que presentan o analizan un terreno: estudios de pistas y taludes (pendientes), visibilidad desde torres o antenas, orientación de laderas, sombreado para planos y comprobación de modelos.

## Historias
- H1: Como delineante quiero colorear una superficie o malla por **altura, pendiente u orientación** y dibujarla como caras 3D o como imagen georreferenciada con su leyenda.
- H2: Como proyectista quiero un **mapa de pendientes en una dirección** (con signo) para ver tramos de más del X % y delimitar zonas.
- H3: Como técnico quiero un **mapa de visibilidad** desde uno o varios puntos (altura y alcance) y una **línea de visibilidad** entre dos puntos.
- H4: Como usuario quiero **rugosidad** y **sombreado** para presentar el relieve.
- H5: Como usuario quiero **cargar, editar y guardar paletas** (`.plm`) para reutilizar colores y rangos.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/TerrainMaps/`, sin CAD)**
- RF-1: EL SISTEMA leerá y escribirá **paletas** `.plm` y leerá `colores*.dat`/`paletas.dat`; el color se codifica `R + 256·G + 65536·B`; la clasificación usa intervalos `[mín, máx)`; los valores fuera de la paleta quedan **sin color** y se cuentan [Funciones_probadas §26, §27].
- RF-2: EL SISTEMA generará una **paleta automática** con N intervalos iguales entre la cota mínima y la máxima (por defecto 10) y de una paleta de colores con opción de invertirla (24 paletas de `paletas.dat`) [Mapas_realismo §3.0; Funciones_probadas §27].
- RF-3: EL SISTEMA calculará el **mapa de alturas** por celda con cuatro nodos válidos: color por la **cota máxima de los cuatro nodos**, celdas con algún nodo sin dato no se dibujan [§27].
- RF-4: EL SISTEMA calculará la **pendiente por triángulo** como `100·|∇z|` y, con una dirección (Norte-Sur, Sur-Norte, Este-Oeste, Oeste-Este o dada por dos puntos, e «Ignorar sentido»), la **pendiente con signo** (positivo si el terreno sube en esa dirección); aplicará el rango opcional («Aplicar rango») y las paletas de positivas y negativas; los triángulos sin color se contarán y se avisará [§27].
- RF-4b: «**Designar**» toma la dirección y sentido de dos puntos; «**Ignorar sentido**» usa el valor absoluto; «**Aplicar rango**» deja sin color lo que quede fuera de [mín, máx]; «**Contornos de zonas**» dibuja polilíneas cerradas alrededor de cada agrupación conexa de triángulos de la misma clase, en una capa por clase con el rango en el nombre [D-D, diseño propio: no observado en tcpMDT].
- RF-5: EL SISTEMA calculará la **orientación** en 8 sectores de 50 gon como acimut del descenso, gon desde el norte en sentido horario, con los límites de `coloresDirPendientes.dat` [§27]. Un triángulo **horizontal** no tiene sentido de descenso: queda **sin color** y se cuenta en el aviso [D-B, diseño propio].
- RF-6: EL SISTEMA calculará las **flechas de pendiente** (una por triángulo no vertical): texto con la pendiente % a 3 decimales, giro igual al acimut de descenso en ángulo matemático menos 90°, **posición en el baricentro y tamaño proporcional al triángulo por el factor de escala (diseño propio, no observado en tcpMDT)** [§27; decisión de Samuel 21/11/2026].
- RF-7: EL SISTEMA calculará la **rugosidad** como máximo menos mínimo de la ventana 3×3 y dejará **sin dato** la celda si falta alguna de las 9 cotas [§26]; un `.MDE` de rugosidad con la misma rejilla.
- RF-8: EL SISTEMA calculará la **visibilidad** desde uno o varios observadores con **el algoritmo de `gdal_viewshed`** sobre un ráster de cotas (altura del observador sobre el terreno, destino a 0, distancia máxima, sin curvatura), con la unión de los observadores; el sin dato es oculto; informará el área visible y oculta (m² y %) [§27; GDAL `gdal_viewshed`]. Si la entrada es un TIN, se rasteriza antes [§27] (tamaño del píxel configurable, **1 m por defecto** como en la prueba de tcpMDT; si el ráster pasara de 4 millones de píxeles se agranda el píxel y se avisa) [D-A].
- RF-9: EL SISTEMA calculará la **línea de visibilidad** entre un observador y destinos: el tramo se divide en segmentos del intervalo de discretización y cada segmento se marca visible u oculto con el terreno interpolado [DCL `lineaVisibilidad`]; **diseño propio** [D-C]: un segmento es visible si el rayo desde el ojo del observador (cota del terreno + altura) no queda por debajo de la superficie interpolada en ningún punto entre el observador y el final del segmento.
- RF-10: EL SISTEMA calculará el **sombreado** de una malla con el gradiente de Horn y azimut/altitud solares manuales, con valores 1-255 y 0 sin dato [§26; decisión de Samuel 21/11/2026: fecha y hora, fuera].
- RF-11: EL SISTEMA escribirá las **imágenes** como **TIFF** sin compresión de 24 bits (8 bits en sombras), como el de tcpMDT, con su fichero de mundo `.tfw` y transparencia opcional [D-E]; la paleta automática de rugosidad es la misma que la de alturas (10 intervalos iguales entre mínimo y máximo) [D-F]; nombres `<malla>_elevation`, `_slope_dir`, `_roughness`, `_viewshed` [§26; Mapas_realismo §8.10: nombres POR VERIFICAR, la aplicación toma el del fichero o el del dibujo].
**CAD (AutoCAD y BricsCAD, una sola fuente)**
- RF-12: EL SISTEMA ofrecerá los comandos `ITMAPALT`, `ITMAPPEND`, `ITMAPDIR`, `ITMAPFLE`, `ITMAPRUG`, `ITMAPVIS`, `ITLINVIS` e `ITMAPSOMB` con cuadros de opciones y **vista previa**, panel «Mapas» en cinta y menú, `ITAYUDA` y README.
- RF-13: EL SISTEMA dibujará las caras 3D en las capas `MAPA-ALTURAS`, `MAPA-PENDIENTES`, `MAPA-PENDIENTES-DIR`, `MAPA-FLECHAS`, `MAPA-VISIBILIDAD` y `MAPA-SOMBRAS-<fecha>-<hora>`, con **leyenda** (posición y altura), «Limpiar capa», «Aislar capa» y «Exageración de cota»; avisará del número de celdas antes de dibujar mucho [Mapas_realismo §3.1; MSG mapas.msg 33,1].
- RF-14: EL SISTEMA insertará la imagen resultante con la función de imágenes existente (`ITIMGINS`).
- RF-15: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `TerrainMaps`; sin ella, valores por defecto).
- RF-16: CUANDO falten datos (sin superficie o malla actual, sin observador, cota 0, rango vacío), EL SISTEMA dará un mensaje claro sin dibujar nada ni dejar entidades a medias; una sola transacción por mapa (un paso de deshacer).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Rendimiento: visibilidad y rugosidad de 363 852 celdas en ≤ 10 s; pendientes/alturas de un TIN de 200 000 triángulos en ≤ 10 s.
- RNF-3: Sin dependencias nuevas (no se llama a GDAL; solo se usa como referencia de la prueba).
- RNF-4: Salida determinista (mismos datos → mismos píxeles).

## Casos límite
Malla con nodos sin dato (huecos); triángulos verticales (se omiten) y horizontales; superficies de un solo triángulo; observador fuera de la superficie o sobre un hueco; observador con cota 0 [MSG mapas.msg 41,7: pregunta si añadirlo]; distancia máxima menor que la celda; paleta con huecos o solapes; imagen de decenas de millones de píxeles; dibujo en SRC distinto del de la superficie.

## Fuera de alcance
Dibujar sólidos, materiales y texturas, objetos 3D, Visor 3D, recorridos y vídeo, anaglifos, servicios web (WMS/WMTS/WFS), exportación a OBJ/FBX, **sombras por fecha y hora** (decisión de Samuel), curvatura y refracción en la visibilidad.

## Criterios de finalización (oráculos)
1. **Rugosidad:** sobre `Ejemplo04\1066_LID_X8.MDE`, el resultado difiere ≤ 10⁻⁵ del `..._roughness.tif`, con el mismo patrón de sin dato.
2. **Alturas:** celdas coloreadas con `alturas.plm` coinciden ≥ 99,99 % con `Mapas_elevation.tif`; en `prueba_puntos.MDE`, las 182 caras con el mismo color y vértices que `alt_caras.txt`.
3. **Pendientes:** las 167/177 caras de `pend_maxima_caras.txt` y `pend_NS.txt` con el mismo color; las sin color, las mismas.
4. **Orientación:** las 178 caras de `dir_caras.txt` con el mismo sector/color.
5. **Visibilidad:** 100 % de los píxeles válidos de `prueba_puntos_viewshed.tif` (observadores y alcance de §27) y ≥ 99,9 % en `Ejemplo04` (el `.tif` de referencia está en JPEG).
6. **Sombras:** correlación ≥ 0,999 con `1066_LID_X8_2024_12_2-9_45.tif` con los azimut y altitud ajustados.
7. Flechas: texto, giro y número de flechas (177 de 178) iguales a `flechas.txt`.
8. Compila en BricsCAD V25 (completa y mínima) sin errores y los comandos se ejecutan en BricsCAD V25; en AutoCAD lo prueba Álvaro.

## Decisiones (clarificación cerrada por Samuel, 21/11/2026: «Diseño propio y aprueba»)
- **D-A** Tamaño del píxel al rasterizar un TIN: configurable, 1 m por defecto (el de tcpMDT en la prueba), con tope de 4 millones de píxeles.
- **D-B** Triángulo horizontal en orientaciones: sin color, contado en el aviso.
- **D-C** Línea de visibilidad: método propio (rayo contra la superficie interpolada); intervalo de discretización mínimo 0,1 m.
- **D-D** «Designar», «Ignorar sentido», «Aplicar rango» y «Contornos de zonas»: diseño propio según RF-4b; se anotará como tal en la ayuda.
- **D-E** Imagen de salida: TIFF de 24 bits (8 bits en sombras) con `.tfw`, como tcpMDT, escrito con `BitMiracle.LibTiff.NET` (ya está en el núcleo; no es dependencia nueva); no se escribe GeoTIFF de cotas. (Ajuste del 21/11/2026 al ver que LibTiff ya está: sustituye al PNG del primer borrador.)
- **D-F** Paleta automática de rugosidad = la de alturas.
- **D-G** Flechas, visibilidad, sombras, salida y alcance: las decisiones del 21/11/2026 recogidas en RF-6, RF-8, RF-10 y RF-11.
- **D-H** Nombres de los ficheros de salida: `<malla o superficie>_elevation|_slope_dir|_slope|_roughness|_viewshed|_hillshade`, junto al dibujo si no hay fichero de origen.
- **D-I** Visibilidad en un TIN: el ráster intermedio se guarda en memoria, no en disco.

## Dudas abiertas
Ninguna bloqueante. Lo que sigue sin observar en tcpMDT (modo «Imagen» de pendientes/alturas/direcciones, línea de visibilidad, «Designar», «Aplicar rango», «Contornos de zonas», mapas de rugosidad y sombras en la aplicación) se cubre con las decisiones D-C a D-F de diseño propio. La relación de azimut/altitud con la fecha y la hora de las sombras queda fuera de alcance.
