# Spec 061 — Ejes ▸ Acotar y rotular

**Estado:** hecha con reservas (08/12/2026; aprobada con D-1 a D-8) · **Rama:** `desarrollo_samuel` · **Depende de:** 060 (eje en planta), 056-059 (alineaciones), 045 (menú) · **Estimación:** 4-6 días

## Contexto y objetivo
Del menú *Ejes* de tcpMDT quedan por hacer las entradas que **dibujan marcas, textos y cuadros sobre un eje ya existente**: *Acotar Eje*, *Borrar acotación*, *Rotular Alineaciones* y *Dibujar Diagrama Curvatura*. Esta spec las cubre con lo observado en el Paso 0 (`Funciones_probadas.md` §77; oráculos numéricos en `_pruebas\ejes_061\`) y deja operativa la casilla *Acotar Eje* de los cuadros que ya existen (*Convertir a Eje*, *Dibujar Eje*, *Eje Circular*, *Calcular Alineaciones*).

## Usuarios
Proyectistas de viales y minería que necesitan el eje acotado (PK cada 10/100 m, puntos singulares con sus radios y parámetros), con su cuadro de elementos de curva y su diagrama de curvatura, como en tcpMDT.

## Lo observado (§77)
- ***Acotar Eje*:** pregunta «Seleccione un <eje>/Varios/Todos:» y abre «Acotacion de Ejes» (intervalos 10 y 100, opciones de cada marca, puntos singulares, puntos de intersección, invertir verticalmente, PKs específicos, escala, altura de texto, capa, estilo y nombre del eje). Dibuja `LINE` y `TEXT` en `EJE-ACOTACION` con datos extendidos que apuntan al eje; con los valores por defecto, 125 entidades sobre el eje de prueba (oráculo). **Reacotar sustituye** la acotación anterior. Las dimensiones escalan con escala/1000.
- ***Borrar acotación*:** borra solo las entidades de ese eje; «El eje no esta acotado» si no tiene.
- ***Rotular Alineaciones*:** estilos *MDT* y *MOP Chile*; el estilo MDT inserta un bloque con atributos por unidad de curva (`VERTICE3` circular, `VERTICE6` circular-clotoide y clotoide-circular); el primer cuadro va en el punto indicado.
- ***Dibujar Diagrama Curvatura*:** línea base y polilínea con ordenada Factor/R (con el signo del radio) y textos de PK y de elementos en `PERLONG-CURVATURA` y `PERLONG-CURVATURA_TEXTOS`.
- **Sin observar:** la opción *Fichero* de *Rotular Alineaciones* y del diagrama; el resto de tipos de unidad de curva (clotoide-circular-clotoide, curvas compuestas, enlaces) y los títulos y filas de `VERTICE4/5/7/8`; *Varios* con más de un eje; el nombre del eje «Azimut inicial / Perpendicular»; *Puntos de Intersección* con otros ejes; la regla exacta de colocación de los cuadros.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, unidades de curva (`AxisUnits`):** a partir del eje, la lista de *vértices* en el orden de tcpMDT: inicio, una **unidad por cada curva** (clotoide de entrada + arco + clotoide de salida, o un arco suelto; un arco tras otro es otra unidad) con su PI, longitudes, radio, parámetros y tangentes, y final. Los quiebros sin curva no son vértices [§77.3].
- **RF-2, acotación (`AxisDimensioning`):**
  - A partir del eje y de las opciones (intervalos, longitud, prolongación y texto de cada marca, puntos singulares con Interior/Exterior/Ignorar, PI, invertir, PKs específicos, escala, altura, nombre), devuelve las **marcas** (`LINE`, con tipo de línea) y los **textos** (contenido, punto de inserción, segundo punto de alineación, altura, giro, justificación) en el orden y con las posiciones de tcpMDT [§77.1].
  - **Marcas:** cortas cada intervalo de PK, largas cada intervalo largo, singulares en cada nodo; las cortas no repiten las posiciones de las largas ni de los nodos. Centradas en el eje, perpendiculares, con la prolongación al lado del texto. Longitudes y alturas × escala/1000.
  - **Textos:** PK como « 0+762.798 »; en los nodos, tipo del elemento que acaba y del que empieza («RECTA», «A=42.574», «R=97.727»); *Invertir verticalmente* gira cada texto 180° e intercambia las justificaciones.
  - **PI:** las tangentes de cada unidad de curva, encadenadas, con tipo de línea de trazos y punto.
  - **PKs específicos:** marcas largas con su texto; si el PK ya tiene marca larga no se repite.
  - **Nombre del eje:** un texto en la capa `EJE_PK`.
- **RF-3, cuadros de alineaciones (`AxisAlignmentTables`):** para cada unidad de curva, el título y los pares «etiqueta / valor» de tcpMDT (§77.3): *Curva Circular* (Radio, Longitud, Tangente), *Circular-Clotoide* y *Clotoide-Circular* (Long.Total, Radio, Long.Cir., Tang.Cir, Parametro, Long.Clot en el orden de §77.3), con tres decimales. Para los tipos sin observar, un cuadro **genérico** con los mismos pares (D-2).
- **RF-4, diagrama de curvatura (`CurvatureDiagram`):** dados el eje, PK inicial y final, factor y altura de textos, devuelve la línea base, los vértices de la polilínea (ordenada Factor/R con signo, 0 en rectas, escalón en cambios de radio, rampa en clotoides) y los textos (PK de inicio sin formato km, «L=», «R=»/«A=»/«RECTA», PK final y nombre del eje) [§77.4].
- **RF-5, datos de la acotación:** las opciones de acotación (con los valores de tcpMDT por defecto) se guardan y se leen en `config.xml` (D-3).

### CAD (`src/IMTerra`)
- **RF-6, órdenes** (sin cifras): `ITEJEACOTAR`, `ITEJEDESACOTAR`, `ITEJEROTULAR` e `ITEJECURVATURA`, con los textos de tcpMDT.
  - *Acotar Eje:* «Seleccione un <eje>/Varios/Todos:» y el cuadro «Acotación de ejes» con las opciones de §77.1, sus cuadros *Opciones…* («Marcas de Acotación») y *PKs del eje* (lista de distancias con *Designar <*, *Cambiar*, *Borrar*, *Leer*, *Grabar*, *Limpiar*) (D-5). Con *Todos*, PKs específicos desactivado. Dibuja en `EJE-ACOTACION` (y `EJE_PK`) con datos extendidos que apuntan al eje; **sustituye** la acotación anterior de cada eje.
  - *Borrar acotación:* «Seleccione eje:»; borra solo las entidades de ese eje; «El eje no esta acotado».
  - *Rotular Alineaciones:* «Seleccione eje:» → cuadro «Rotular de Alineaciones» (*MDT* y *MOP Chile*) → «Designe una posicion para el <vertice inicial>/Escala:». Estilo MDT: **bloques con atributos** (definidos por IM-Terra, no los de tcpMDT) en la capa actual, uno por unidad de curva; el primero en el punto indicado (D-1, D-4).
  - *Diagrama de curvatura:* «Seleccione eje:» → cuadro con PK inicial/final, Factor y Altura → «Punto de inserción:»; capas `PERLONG-CURVATURA` y `PERLONG-CURVATURA_TEXTOS`.
- **RF-7, casillas «Acotar Eje»:** *Convertir a Eje* (`ITALINEJE`), *Dibujar Eje*, *Eje Circular*, *Entrada de Eje* y *Calcular Alineaciones* llaman a la acotación con los valores guardados (RF-5) al aceptar.
- **RF-8, menú, cinta y ayuda:** *Acotar Eje* y *Borrar acotación* (menú Ejes), *Dibujar Diagrama Curvatura* y *Rotular Alineaciones* (Utilidades); botones en un panel «Acotar y rotular ejes»; `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** el núcleo se prueba en `CoreTests` con los volcados de §77: posiciones de marcas y textos a 3 mm y 1e-3 rad; contenido de textos idéntico.
- **RNF-2:** AutoCAD y BricsCAD con las fuentes compartidas (sin `Platform/`).
- **RNF-3:** los cuadros de opciones llevan vista previa de la marca (miniatura con marcas cortas, largas y singulares).

## Casos límite
- Designar algo que no es un eje: sin acción, como tcpMDT (o «La entidad no es un eje»); con *Borrar acotación*, ofrecer convertir si es una polilínea.
- Eje sin tramos de curva: sin PI y sin cuadros («no hay alineaciones»).
- Intervalos 0 o negativos; PK inicial ≥ final en el diagrama; PK específicos fuera del eje (se ignoran con aviso).
- Capa de acotación apagada o bloqueada: se avisa.
- Reacotar tras *Invertir* o *Desplazar PK* (060): las marcas antiguas se borran por el eje.

## Fuera de alcance
- La opción *Fichero* de *Rotular Alineaciones* y del diagrama (D-7).
- El estilo *MOP Chile* (D-6).
- Los tipos de unidad de curva sin observar, salvo el cuadro genérico (D-2).
- *Puntos de Intersección* con otros ejes del proyecto; el nombre del eje «Azimut inicial/Perpendicular» (configuración de Ejes).
- *Convertir Ejes*, *Distancias entre Ejes*, *Intersecciones*, *Visibilidad*, *Normativa* y *Revisar Eje* (062); *Dibujar como Eje Civil* (060, pendiente).

## Decisiones propuestas (a confirmar)
- **D-1, rotular alineaciones:** estilo MDT con los tres tipos observados y la colocación «el primero en el punto indicado; los demás junto a su curva en el lado exterior y a la misma distancia aproximada» (la regla exacta no se dedujo; **diferencia declarada**, se ajusta con las cuatro posiciones del volcado hasta ≤ 1 m).
- **D-2, tipos sin observar:** un cuadro genérico con los pares del tipo más parecido; **no verificado** contra tcpMDT, se declara en la validación.
- **D-3, datos de la acotación:** en `config.xml` (último valor) en vez de en los datos extendidos del eje; tcpMDT guarda las opciones **en cada eje**. **Diferencia declarada**; evita cambiar el formato de los datos del eje.
- **D-4, bloques y capas:** IM-Terra crea sus propios bloques con la geometría de `VERTICE3` y `VERTICE6` (rectángulo de 20 × 9 o 20 × 15 con título y filas) nombrados `ITCP_VERTICE3` e `ITCP_VERTICE6`, sin copiar los DWG de tcpMDT; las capas y el tipo de línea de los PI son los de tcpMDT.
- **D-5, PKs específicos:** cuadro con lista de distancias (*Designar <*, *Cambiar*, *Borrar*, *Leer*, *Grabar*, *Limpiar*); sin *Puntos…* (no observado).
- **D-6, estilo MOP Chile:** aparece en la lista pero avisa «estilo pendiente» y no dibuja.
- **D-7, *Fichero*:** solo ejes del dibujo; la opción *Fichero* no se ofrece.
- **D-8, enlace con el eje:** las entidades de la acotación llevan datos extendidos `INGEMISUR_TCP` con el handle del eje (no los datos `MDT` de tcpMDT); no se reconocen acotaciones hechas por tcpMDT.

## Criterios de finalización
1. **Pruebas del núcleo** con los volcados de §77 (`_pruebas\ejes_061\`):
   - acotación por defecto (125 entidades: tipo, posición, contenido);
   - con *Invertir*, con PI (8 líneas), con escala 500 y nombre, con textos a la derecha/izquierda y PKs específicos (`acot_*.txt`);
   - unidades de curva y valores de los cuadros (`rotalin_mdt_inserts.txt`);
   - diagrama (`curv_polilinea_vertices.txt` y `curv_textos.txt`).
2. **Las órdenes en BricsCAD V25:** sonda `ITPRUEBA061` y pasada en pantalla de las cuatro.
3. **Menú:** las cuatro entradas cubiertas; el grupo *Ejes* con solo 062 (y Eje Civil) por hacer; `CoreTests` sin fallos nuevos.

## Dudas abiertas
- Regla exacta de colocación de los cuadros (D-1) y significado de *Puntos…* en *PKs del eje*.
- Títulos y filas de los demás tipos de unidad (`VERTICE4/5/7/8`).
- Si «Distancia (mtrs)» en *PKs del eje* es un PK o una distancia desde el inicio (el eje de prueba empieza en 0).
