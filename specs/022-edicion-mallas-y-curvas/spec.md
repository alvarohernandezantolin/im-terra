# Spec 022 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Spec interna 022a — Edición de mallas

**Estado:** Hecha con reservas: 022a y 022b (21/11/2026) · **Fase:** F2 · **Depende de:** 001 (hecha) y 023 (hecha: `MdeWriter`, `TinRaster`, `GridDem`) · **Estimación:** 12-18 días (M-L) · **Referencia de Álvaro:** no existe spec de Álvaro para esta función. **Es la primera mitad de la 022:** la 022b (edición de curvas de nivel) se redactará después.

## Contexto y objetivo
IM-Terra lee mallas `.MDE` (y GeoTIFF/ASC) y desde la 023 también las **escribe** (`MdeWriter`), pero no sabe crearlas ni editarlas. tcpMDT 25 (menú «Mallas») ofrece crear una malla desde una superficie, puntos o curvas, y limpiarla (suavizar, quitar picos, rellenar huecos, filtrar), recortarla, unirla y trasladarla. Esta función añade esas herramientas con **las reglas que tcpMDT aplica de verdad donde se han podido observar** y con diseño propio, marcado, donde no. **Núcleo sin CAD** (`IMTerra.Core/Grids/`) y comandos `IT…` para AutoCAD y BricsCAD.

## Lo observado (Paso 0) y lo que se sabe
Detalle y datos en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§28** y `_pruebas\mallas022a\` (21/11/2026, tcpMDT 25 en BricsCAD V25 con mallas sintéticas).
- **[APP] Suavizar:** cada nodo pasa a ser la **media de los nodos que existen en la ventana de (2r+1)²** de la malla anterior, con **r = radio/celda** (radio en metros: 1 m → 3×3 con celda de 1 m; 2 m → 3×3 con celda de 2 m); las iteraciones repiten el filtro; los bordes usan la ventana recortada; un nodo sin dato sigue sin dato; informa de vértices modificados y del desplazamiento máximo y medio. Reproducido a 3,8·10⁻⁶. [§28]
- **[APP] Crear desde superficie:** cada nodo vale la cota del TIN en su posición, con los nodos en **múltiplos de la celda** (de ⌊mín/celda⌋·celda a ⌈máx/celda⌉·celda); 224 de 224 nodos iguales; fuera del TIN, sin dato. [§28]
- **[APP] Rellenar huecos:** solo huecos **cerrados** (los que tocan el borde no se tocan); informa del nº de vértices a los que da cota (10 en la prueba); la cota es una media ponderada por la inversa de la distancia en las cuatro direcciones (no exacta: ±0,15 m). [§28]
- **[APP] Fusionar:** unión de las extensiones; en el solape vale la cota de la segunda malla; sin dato donde no hay ninguna. [§28]
- **[APP] Eliminar picos (parcial):** por defecto radio 4, 4 iteraciones y tolerancia = 5 % del rango de cotas (con los valores por defecto no modificó nada en la prueba); con radio 1 o 2, 1 iteración y tolerancia 5 elimina el pico de un nodo dejando la cota del plano del entorno y no toca un grupo de 2 × 2. [§28]
- **[REF] Manual (`Mallas.md`):** remuestrear (nueva celda y ventana, mensajes de validación), filtrar (cotas válidas, incremento y diferencia máxima entre vecinas con radio; la descripción del manual y del DCL se contradicen), vaciado (isla por polilínea cerrada), desplazar (origen y destino), leer malla del dibujo (caras 3D cuadradas con vértices compartidos), información (límites, dimensiones, áreas 2D y 3D, celdas y histograma).
- **[CÓDIGO]** `GridDem` (`ReadMde`, GeoTIFF, ASC; nodos = celdas del `GridDem`), `MdeWriter`, `TinRaster` (muestrea en la esquina inferior izquierda del píxel: distinto del muestreo en el nodo de tcpMDT para mallas), `Tin`, `SurfaceManager`, `ISurface`, `ITSUPACT` (carga una malla como superficie), `ITSUPDIB`.

## Usuarios
Topógrafos e ingenieros que preparan mallas de terreno (de LIDAR o de un modelo) para cubicar, hacer mapas o editar a mano: crearlas, limpiarlas de ruido, picos y huecos, recortarlas y unirlas.

## Historias
- H1: Como topógrafo quiero **crear una malla** a la celda que elija desde la superficie actual, desde puntos o desde curvas de nivel.
- H2: Como técnico quiero **limpiar** una malla: suavizar, quitar picos aislados, rellenar huecos cerrados y filtrar cotas imposibles.
- H3: Como técnico quiero **recortar** una malla con una polilínea (vaciado), **remuestrearla** a otra celda, **fusionar** varias y **desplazarla**.
- H4: Como usuario quiero ver el **informe** de una malla (límites, áreas, celdas, histograma).
- H5: Como usuario quiero **leer una malla del dibujo** (caras 3D regulares).

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Grids/`, sin CAD)**
- RF-1: EL SISTEMA creará una malla **desde una superficie** (TIN o malla) con la dimensión de celda dada: nodos en múltiplos de la celda, cota de la superficie en cada nodo, sin dato fuera de ella, opción de **contorno** (solo dentro de polilíneas cerradas) y de **extrapolar celdas del perímetro** [APP §28; REF Mallas «Crear desde Superficie»]. La extrapolación del perímetro: [D-C, diseño propio].
- RF-2: EL SISTEMA creará una malla **desde puntos** (y desde los vértices de las **curvas de nivel**): triangulación Delaunay de los datos muestreada en los nodos (como RF-1), con **límite de interpolación** (distancia máxima de un nodo al dato más cercano; más lejos queda sin dato) [REF Mallas; **diseño propio D-B**: el algoritmo de tcpMDT no está documentado].
- RF-3: EL SISTEMA leerá una **malla de caras 3D** dibujadas (cuadrados del mismo lado con cotas compartidas) [REF Mallas «Leer Malla de Dibujo»].
- RF-4: EL SISTEMA **suavizará** una malla con radio (m), iteraciones y contorno opcional, con la regla observada y el informe de nodos modificados y desplazamiento máximo (con posición) y medio [APP §28].
- RF-5: EL SISTEMA **eliminará picos** (radio, iteraciones, tolerancia por defecto el 5 % del rango de cotas): un nodo es pico si supera a su entorno de radio en más que la tolerancia y se sustituye por la cota del entorno; informa del nº de vértices modificados [APP §28 (parcial); diseño propio D-A para lo no observado].
- RF-6: EL SISTEMA **rellenará huecos cerrados** (nodos sin dato con dato en las cuatro direcciones; los abiertos no se tocan) con la media ponderada por la inversa de la distancia al cuadrado de los nodos válidos más cercanos en las cuatro direcciones, e informará del nº de vértices rellenados [APP §28; ponderación de diseño propio D-D, dentro de 0,15 m de tcpMDT].
- RF-7: EL SISTEMA **filtrará** una malla: **intervalo de cotas válidas** (fuera, sin dato) y **diferencia máxima con las vecinas dentro de un radio** (el nodo que difiere de la mediana de su entorno en más que ese valor pasa a sin dato) [REF Mallas «Filtrar»; la contradicción manual/DCL «incremento mínimo o máximo»: D-E, diseño propio].
- RF-8: EL SISTEMA **remuestreará** una malla a otra celda y/o ventana, con las validaciones del manual (coordenada mínima no menor que la de la malla, anchura y altura no nulas) [REF Mallas «Remuestrear»; interpolación bilineal, D-F].
- RF-9: EL SISTEMA **vaciará** una malla: los nodos dentro de polilíneas cerradas pasan a sin dato [REF Mallas «Vaciado»].
- RF-10: EL SISTEMA **fusionará** dos o más mallas: extensión unión; en el solape vale la cota de la **última** de la lista; con celdas distintas se pide la celda de destino y se remuestrea antes [APP §28 para celdas iguales; resto REF].
- RF-11: EL SISTEMA **desplazará** una malla en X, Y y Z (relativo, o de un origen a un destino) [REF Mallas «Desplazar»].
- RF-12: EL SISTEMA calculará la **información** de una malla: límites, dimensiones, áreas topográfica (2D) y natural (3D), celdas con y sin cota e **histograma** de cotas [REF Mallas «Información»].
- RF-13: EL SISTEMA escribirá siempre **`.MDE`** (`MdeWriter`); no escribe `.MLL` [decisión de Samuel 21/11/2026].
**CAD (AutoCAD y BricsCAD, una sola fuente)**
- RF-14: EL SISTEMA ofrecerá los comandos `ITMALCREAR`, `ITMALLEER`, `ITMALSUAVIZAR`, `ITMALPICOS`, `ITMALHUECOS`, `ITMALFILTRAR`, `ITMALREMUESTREAR`, `ITMALVACIAR`, `ITMALFUSIONAR`, `ITMALDESPLAZAR` e `ITMALINFO` con cuadros de opciones con vista previa, panel «Mallas» en cinta y menú, `ITAYUDA` y README; la malla de entrada es un fichero `.MDE` (o GeoTIFF/ASC) o la superficie actual, y la de salida un `.MDE` nuevo que no pisa nada sin preguntar.
- RF-15: CUANDO la operación acabe, EL SISTEMA informará de lo hecho (nodos modificados, rellenados o eliminados) y, si se pide, cargará el resultado como superficie actual.
- RF-16: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `Grids`) y dará mensajes claros ante entradas no válidas (sin superficie, polilínea no cerrada, celda no válida o excesiva: aviso del nº de celdas y del tamaño del fichero antes de crear).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Una malla de 363 852 nodos se suaviza (radio 1, 1 iteración), se rellena y se fusiona en ≤ 5 s cada operación.
- RNF-3: Sin dependencias nuevas; ningún fichero queda a medias (se escribe en uno temporal y se coloca al terminar).

## Casos límite
Malla con todos los nodos sin dato; radio menor que la celda (se usa 1 celda); celdas con y sin la misma alineación en la fusión; fusionar una malla consigo misma; polilínea de vaciado fuera de la malla; histograma de una malla plana; malla de un solo nodo; huecos adyacentes que forman un hueco abierto; remuestreo a una celda mayor que la malla.

## Fuera de alcance
**La 022b** (edición de curvas de nivel); `.MLL` (ASCII); importar LAS/LAZ y la lista de formatos de Importar y Exportar Malla; «Dibujar Malla» (se cubre con `ITSUPDIB` y `ITMAPALT`); «Convertir Malla a puntos»; la exageración de cota y la imagen TIF de «Dibujar Malla».

## Criterios de finalización (oráculos)
1. **Suavizar:** las salidas `out_suav_*` de tcpMDT (impulso a radio 1 y 2, celda de 2 m, variada con bordes) se reproducen a ≤ 10⁻⁵ m, y el informe da el mismo nº de vértices modificados.
2. **Crear desde superficie:** `prueba_puntos.SUP` a 5 m da los **224 nodos** de `prueba_puntos_5m.MDE` con dif. ≤ 10⁻³ m y la misma extensión.
3. **Rellenar huecos:** 10 nodos rellenados, el hueco abierto intacto y diferencia ≤ 0,15 m con `out_huecos.MDE`.
4. **Fusionar:** `out_fus_AB.MDE` idéntico en extensión y valores.
5. **Eliminar picos:** con radio 1 y 2, 1 iteración y tolerancia 5 el pico queda a 100,7 y el grupo de 2 × 2 intacto (`out_picos_r1_i1_t5`, `out_picos_r2_i1_t5`).
6. Los demás se comprueban con casos construidos a mano (remuestrear, vaciar, desplazar, información, filtrar, crear desde puntos y desde curvas).
7. Compila en BricsCAD V25 y los comandos se ejecutan en BricsCAD V25; en AutoCAD lo prueba Álvaro.

## Dudas abiertas
1. [NECESITA ACLARACIÓN] **Eliminar picos:** con los valores por defecto de tcpMDT (radio 4, 4 iteraciones, tolerancia 1,035) no modificó nada y no se explica; **D-A** propone el diseño de RF-5 y dejar los valores por defecto propios (radio 2, 1 iteración, 5 % del rango).
2. [NECESITA ACLARACIÓN] **Crear desde puntos y desde curvas:** el algoritmo de tcpMDT no está documentado (**D-B**: Delaunay muestreado en los nodos).
3. [NECESITA ACLARACIÓN] **Extrapolar celdas del perímetro:** **D-C**: añadir los nodos a un nodo de distancia del borde con la cota del triángulo más próximo.
4. **Rellenar huecos:** **D-D** ponderación 1/d²; **Filtrar:** **D-E** como RF-7; **Remuestrear:** **D-F** bilineal.
5. [NECESITA ACLARACIÓN] **Fusionar** con mallas no alineadas: **D-G**: se remuestrean a la celda elegida con el origen de la primera.


---

# Spec interna 022b — Edición de curvas de nivel

**Estado:** Hecha con reservas: 022a y 022b (21/11/2026) · **Fase:** F2 · **Depende de:** 001 (hecha) y de las polilíneas de `ITCURVAR`/`ITETIQ` · **Estimación:** 12-18 días (M-L) · **Referencia de Álvaro:** no existe. **Segunda mitad de la 022**; la primera (mallas, 022a) está hecha. Este fichero es la spec 022b; `spec.md` es la 022a.

## Contexto y objetivo
IM-Terra curva (`ITCURVAR`), etiqueta (`ITETIQ`) y usa curvas en perfiles, pero no permite **editarlas**. tcpMDT 25 («Curvado/Cartografía») tiene un grupo de utilidades que el gabinete usa para depurar cartografía importada: simplificar y suavizar curvas, unirlas, partirlas, recortarlas, separar normales de directoras, subirlas a su cota e interpolar curvas entre dos. Esta función las añade con **núcleo sin CAD** (`IMTerra.Core/Curves/`) y comandos `IT…` para AutoCAD y BricsCAD. **Los algoritmos de tcpMDT no están documentados y el único observado (Generalización) no se reconstruyó**; por eso casi todo es diseño propio, con los algoritmos clásicos y las reglas del manual.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§29** y en `Curvado.md`.
- **[APP] Generalización:** sin cuadro; pide la escala del dibujo y una tolerancia propuesta de **0,0002 × la escala** (0,2 mm de papel). Con tolerancia 0,5 dejó 16 de 31 vértices de una polilínea de prueba, **resultado que no coincide con Douglas-Peucker ni con Visvalingam** (se queda con vértices a más de la tolerancia). El mismo objeto queda editado (no se crea otro). [§29]
- **[REF] Manual (`Curvado.md` §3):** Douglas-Peucker (por defecto) y Visvalingam (área efectiva) en Generalización; Filtrado con Túnel (añadir vértices en segmentos largos, eliminar el vértice con distancia y ángulo menores que los dados), Punto Medio y Segmento Interior; Suavizado con factor 1-10 (3 por defecto); Interpolar curvas por casado de vértices; Partir con una polilínea de referencia; Unión con tolerancia, vértice intermedio o eliminar extremos, capa y cota; Recortar por un borde (interior o exterior); Separar normales y directoras por múltiplo de cota con tolerancia; Cambiar cota (vértice, interpolar, polilínea completa); Elevar polilíneas a las curvas; Discretizar rectas y curvas con intervalos.
- **[CÓDIGO]** `ITCURVAR` y `ITETIQ` (capas `CV-NORMALES`, `CV-MAESTRAS`, `CV-COTAS`), `CadUtil.CurveVertices`, `PolylineTools.cs` y `Geom.cs` del núcleo, `Tin`/`ISurface.TryGetZ` para elevar a la superficie.

## Usuarios
Delineantes y topógrafos que limpian cartografía importada o curvas generadas: reducen vértices, suavizan para la presentación, unen tramos, parten por hojas, recortan por un borde, separan normales de directoras y elevan polilíneas a la cota del terreno.

## Historias
- H1: Como delineante quiero **simplificar** curvas (menos vértices con una tolerancia) y **filtrar** vértices erróneos.
- H2: Como delineante quiero **suavizar** curvas para la presentación final.
- H3: Como topógrafo quiero **unir**, **partir** y **recortar** curvas.
- H4: Como topógrafo quiero **separar** normales y directoras, **cambiar la cota** y **elevar** polilíneas a las curvas.
- H5: Como técnico quiero **interpolar** curvas entre dos y **discretizar** polilíneas.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Curves/`, sin CAD; una polilínea es una lista de `XYZ` con un indicador de cerrada)**
- RF-1: EL SISTEMA **generalizará** una polilínea con **Douglas-Peucker** (tolerancia lineal) o **Visvalingam** (área efectiva mínima), conservando siempre los extremos (y el primer vértice de una cerrada) [REF Curvado «Generalización»]; la tolerancia por defecto será **0,0002 × la escala del dibujo** [APP §29]. «Distancia constante» no se implementa (no documentada).
- RF-2: EL SISTEMA **filtrará** una polilínea con **Túnel** (añadir vértices cada distancia en segmentos más largos; eliminar un vértice si sus distancias a los vecinos no superan la distancia y el ángulo entre segmentos no supera el ángulo dados), **Punto Medio** (polilínea nueva con los puntos medios de los segmentos tras subdividir los mayores que la longitud máxima y agrupar los menores que la mínima) o **Segmento Interior** (quitar vértices progresivamente hasta que ningún segmento sea más corto que el tamaño dado) [REF; D-B diseño propio donde el manual es ambiguo].
- RF-3: EL SISTEMA **suavizará** una polilínea con un factor de 1 a 10 (3 por defecto) con una **spline cúbica de Catmull-Rom** muestreada: más factor = más suave; no cambia la cota ni los extremos y no crea autointersecciones nuevas si el factor es moderado [D-A diseño propio; tcpMDT usa X-Spline].
- RF-4: EL SISTEMA **unirá** polilíneas de extremos coincidentes dentro de la **tolerancia de unión**, con las opciones de insertar vértice intermedio o eliminar los vértices extremos, considerar la capa, considerar la cota con su tolerancia, y marcar uniones y errores [REF «Unión de Curvas»].
- RF-5: EL SISTEMA **partirá** polilíneas por una polilínea de referencia (cada cruce parte la polilínea en dos, con el vértice de cruce en ambas) e informará de las polilíneas cortadas [REF «Partir Curvas»].
- RF-6: EL SISTEMA **recortará** polilíneas por un borde cerrado, borrando el interior o el exterior (con corte exacto en el cruce) y, si se pide, el resto de entidades [REF «Recortar Curvado»; DCL `recortar`].
- RF-7: EL SISTEMA **separará** curvas en normales y directoras: la que tiene cota múltiplo de un número (con una tolerancia opcional) pasa a la capa de directoras [REF «Separar Curvas de Nivel»].
- RF-8: EL SISTEMA **cambiará la cota** de un vértice (directamente o interpolando entre sus vecinos), de dos vértices (interpolando los intermedios) o de toda la polilínea, y **elevará polilíneas a las curvas**: añade vértices en los cruces con las curvas de nivel con la cota de la curva [REF «Cambiar Cota», «Elevar Polilínea a Curvas de Nivel»].
- RF-9: EL SISTEMA **interpolará N curvas** entre dos polilíneas por **casado de vértices** (de cada par de vértices por la menor de las tres distancias, con interpolación lineal de la posición y de la cota por el incremento) y avisará si no son ambas abiertas o cerradas o tienen la misma cota [REF «Interpolar Curvas»].
- RF-10: EL SISTEMA **discretizará** polilíneas añadiendo vértices cada cierto intervalo en rectas y en arcos por separado [REF «Discretizar Polilíneas»].
**CAD (AutoCAD y BricsCAD, una sola fuente)**
- RF-11: EL SISTEMA ofrecerá `ITCVGENERALIZAR`, `ITCVFILTRAR`, `ITCVSUAVIZAR`, `ITCVUNIR`, `ITCVPARTIR`, `ITCVRECORTAR`, `ITCVSEPARAR`, `ITCVCOTA`, `ITCVELEVAR`, `ITCVINTERPOLAR` e `ITCVDISCRETIZAR` con cuadros de opciones con vista previa, panel «Curvas» en cinta y menú, `ITAYUDA` y README; las polilíneas se modifican **en su sitio** (mismo objeto, como tcpMDT) en **una transacción por comando** (un solo `U`) y se informa del resultado («N vértices eliminados», «N polilíneas unidas»…).
- RF-12: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `Curves`), pedirá la escala del dibujo al generalizar con la tolerancia propuesta, y dará mensajes claros ante entradas no válidas.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Generalizar, filtrar, suavizar y unir 100 000 polilíneas de 50 vértices en ≤ 5 s cada operación.
- RNF-3: Sin dependencias nuevas.

## Casos límite
Polilínea de 2 o 3 vértices; cerrada frente a abierta; vértices coincidentes; arcos con `bulge` (se discretizan antes de generalizar); polilíneas con cota variable (3D) o con elevación; unión que formaría un lazo; tolerancia mayor que la polilínea; borde de recorte que no cruza; cruces tangentes; interpolación de curvas con distinto número de vértices.

## Fuera de alcance
Detectar errores, añadir vértices, modificar curvas por sustitución, borrar curvado, extraer vértices a `.VRT`, convertir splines, convertir cartografía, «curva de nivel» como entidad MDT, el algoritmo X-Spline exacto de tcpMDT y la generalización por distancia constante.

## Criterios de finalización
1. **Generalizar:** Douglas-Peucker y Visvalingam dan el resultado clásico en casos construidos (zig-zag con tolerancia conocida, línea recta, cerrada); la tolerancia propuesta es 0,0002 × escala.
2. **Filtrar, suavizar, unir, partir, recortar, separar, cota, elevar, interpolar y discretizar** se comprueban con casos construidos a mano (resultados calculados a priori).
3. En BricsCAD V25: las operaciones con la sonda `ITPRUEBACURVAS` sobre polilíneas creadas por LISP, y dos comandos con su cuadro; **un solo `U` por comando**.
4. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.

## Decisiones (diseño propio, a aprobar con la spec)
- **D-A** Suavizado: spline de Catmull-Rom muestreada (factor → puntos por tramo).
- **D-B** Filtrado: Punto Medio y Segmento Interior como se describen en RF-2.
- **D-C** Generalización: la tolerancia de Douglas-Peucker es la distancia perpendicular máxima; la de Visvalingam, el área efectiva en la unidad del dibujo² (se informa en el cuadro).
- **D-D** Unión: se une por el extremo más cercano dentro de la tolerancia, sin formar lazos y a la cota de la primera polilínea; el orden de recorrido es el de la designación.
- **D-E** Elevar: las polilíneas 2D se convierten en 3D con los vértices de cruce con las curvas.

## Dudas abiertas
Ninguna bloqueante: el algoritmo exacto de tcpMDT en Generalización, Filtrado y Suavizado no se reconstruyó y se resuelve con las decisiones D-A a D-E (el resultado diferirá del de tcpMDT; se avisará en la ayuda).
