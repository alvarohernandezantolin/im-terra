# Spec interna 027a — Bases de replanteo y replanteo por eje, por PK y por puntos

**Estado:** Hecha con reservas (28/11/2026; aprobada por Samuel el 28/11/2026; validación en `VALIDACION_027.md`) · **Fase:** E2 · **Depende de:** 001 (`PointFile`, `PointRecord`), 006 (`AxisQuery`, `PlanAxis`, ejes `.EJE`), 009/016 (`ListingTable`), 021 (puntos del dibujo), 032a (`.ITSEG`, solo para la cota de rasante, fase posterior) · **Estimación:** M-L (5-7 días)

## Contexto y objetivo
Replantear es llevar al terreno lo que está en el plano: dado un punto del proyecto (o un PK y un desplazamiento de un eje), el topógrafo necesita **sus coordenadas** y, si trabaja con estación total, **el azimut y la distancia desde una base** (estación) o desde dos (bisección). tcpMDT lo reparte en dos menús: **Bases** (las estaciones y referencias, dibujadas como bloques con atributos) y **Replanteo** (listados). Esta spec cubre la **parte de bases y el replanteo por eje, por PK y desplazamiento y por puntos**, que es lo observado en tcpMDT 25 (`Funciones_probadas.md` §57). Los listados que salen de un **segmento** (Cotas, Plataformas, Líneas, Cunetas, Taludes, Capas, Muros, Cajeo) quedan para una **027b**.

## Lo observado y lo que se sabe
- **[APP §57] Bases.** Una base es un bloque **`BASE`** en la capa **`TOPO-BASES`**, insertado en X, Y, **Z** de la base, con los atributos `NOMBRE`, `COTA` (dos decimales), `ANAMORF` (`1.00000000`) y `COMENT` (el código), de 1,5 de alto. «Crear a partir de eje» pide número de base inicial y, por cada desplazamiento, parejas PK-cota; llama a las bases `BR1…` con el código `PK<PK>,<desp>` (redondeo de `%.0f`). **Exportar Bases** escribe **`nombre X Y Z anamorfosis código`**, uno por línea, con espacios y CRLF, sin cabecera (X, Y, Z con tres decimales, anamorfosis con ocho). **Crear puntos a partir de bases** pide el nivel y da puntos con el nombre de la base y su código.
- **[REF Replanteo.md §3]** Los demás comandos de bases (insertar con nombre ≤ 8 y código ≤ 14, importar sin duplicar —misma X, Y o mismo nombre—, crear desde puntos con nombre `P<n>`, editar, mover, cambiar cotas absoluta o relativa, borrar, listar) están descritos en el manual pero **no observados**.
- **[APP §57] Cálculo.** **Azimut centesimal (gon) desde el norte en sentido horario**, de la base al punto: `atan2(dX, dY)`. **Polar:** azimut y distancia de la estación al punto. **Bisección según coordenadas:** los de la estación y los de la referencia, cada uno al punto. **Cero recíproco:** el azimut de la estación se mide desde la dirección a la referencia (`az(E→P) − az(E→R)`, mod 400) y el de la referencia desde la dirección a la estación (`az(R→P) − az(R→E)`); en la cabecera, `C.H = 400 − az(E→R)`. La cabecera da el azimut y la distancia de la estación a la referencia.
- **[APP §57] Replanteo de puntos del eje.** PK inicial, cada intervalo (desde el PK inicial), PK final y, con *Puntos Singulares*, los inicios de elemento del eje marcados con `*`; **sin fundir los que coinciden** (el PK 0 y el 10 salen dos veces), con el singular delante. El **desplazamiento es un valor absoluto** y *Replantear* elige **Izquierda, Derecha o Ambos** (Ambos da la fila −d antes que la +d). Columnas `P.K., RET, X, Y, Z, [Azimut, Distancia | Az/Dist 1, Az/Dist 2], Código`; sin segmento Z es 0.
- **[APP §57] Calcular puntos por PK y desplazamiento.** Entrada por teclado o fichero **`.PKD`** (`PK desplazamiento`); salida ordenada por PK, **sin los PK fuera del eje** y sin aviso; **azimut de la perpendicular del punto al eje** (el del eje más 100 gon a la izquierda, menos 100 a la derecha y el del eje con desplazamiento 0; deducido en T3.2) y radio con signo del eje en ese PK; código `PK<PK>,<desp>`; desplazamiento firmado.
- **[APP §57] Replanteo de puntos** (puntos MDT con *Selección de Puntos*) y **con respecto a eje** (añade PK y desplazamiento; ordena por PK; el código es el nombre del punto). El código del listado de puntos es `nombre,código`.
- **[APP §57] Salidas.** Texto sin cabecera con columnas fijas (PK y RET con tres decimales, azimut con cuatro y distancia con tres), fichero de puntos `.PUN` (renumerado, con `nombre,código`) y listado completo de PK y desplazamiento. **El texto sin bases arrastra dos columnas espurias** (azimut y distancia al origen) y **la bisección exporta un fichero vacío**: no se replican (D-4).
- **[CÓDIGO]** `AxisQuery.PointAt` (X, Y de un PK y desplazamiento) y `AxisQuery.Project` (PK y desplazamiento de un punto), `EjeFile`, `PointFile`, `ListingTable` y las utilidades de texto de `ExecutedListing`.

## Usuarios
Topógrafos de obra y jefes de topografía que replantean un trazado, una explanada o puntos de proyecto con estación total o con GNSS (en cuyo caso solo se usan las coordenadas).

## Historias
- H1: Quiero registrar mis **bases** (estación y referencias) en el dibujo y en un `.BSE`, crearlas desde un eje, desde puntos o a mano, y volver a cargarlas.
- H2: Quiero **replantear los puntos de un eje** (cada n metros, en los puntos singulares, a un lado, al otro o a ambos) con coordenadas y, si indico bases, azimut y distancia.
- H3: Quiero las **coordenadas de una lista de PK y desplazamientos** (`.PKD` o a mano) y, al revés, **el PK y el desplazamiento de unos puntos**.
- H4: Quiero **replantear puntos del dibujo** por polares o por bisección y guardar el listado y los puntos.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Staking/`, sin CAD)
- RF-1: **Bases.** El modelo `StakeBase` (nombre de hasta 8 caracteres alfanuméricos, X, Y, Z, anamorfosis y código de hasta 14) validará el nombre y el código [REF] y detectará duplicados por **mismo nombre o mismas X, Y** [REF].
- RF-2: **`.BSE`.** Lectura y escritura de ficheros de bases en el formato observado `nombre X Y Z anamorfosis código` (CRLF, sin cabecera, X, Y, Z con tres decimales y anamorfosis con ocho) [APP §57]; la lectura tolera varios espacios, tabuladores, comentarios `*` y líneas vacías, y avisa de las líneas ilegibles.
- RF-3: **Azimut y distancia.** `Staking.Azimuth(from, to)` en gon, de 0 a 400 desde el norte en sentido horario, y `Distance`; el resultado a 0,0001 g y 0,001 m de los oráculos [APP §57]. Opción de unidad (D-3).
- RF-4: **Métodos.** Polar, bisección según coordenadas y bisección por cero recíproco, con las fórmulas observadas, la cabecera de la estación y la **lectura `C.H`** [APP §57].
- RF-5: **PK de replanteo del eje.** `StakeAxis.Pks(axis, pkStart, pkEnd, interval, singulars)` devolverá el PK inicial, los intervalos, el PK final y los singulares (marcados) en el orden observado, sin fundir los coincidentes [APP §57]; error con intervalo ≤ 0 o PK invertidos [REF mensajes 1,18, 1,69-1,71].
- RF-6: **Puntos del eje y del PK/desplazamiento.** Dado un eje, una lista de (PK, desplazamiento) y un lado (izquierda/derecha/ambos), calculará X, Y, el **azimut de la perpendicular del punto al eje** (y el del eje) y el **radio del eje** en ese PK; los PK fuera del eje se omitirán con aviso en la salida (tcpMDT los omite sin avisar) [APP §57].
- RF-7: **PK y desplazamiento de puntos.** Dado un eje y unos puntos, devolverá PK, desplazamiento firmado y coordenadas, **ordenados por PK**, omitiendo con aviso los que no proyectan sobre el eje [APP §57, REF cap.16].
- RF-8: **`.PKD`.** Lectura de ficheros de PK y desplazamiento (dos columnas separadas por espacios o tabuladores) [REF cap.16 p.500, APP §57].
- RF-9: **Tablas y textos.** Salida como `ListingTable`, texto con el formato observado (columnas fijas, sin cabecera), CSV y `.PUN` (renumerado, `nombre,código`) [APP §57].
### CAD (`src/IMTerra`)
- RF-10: **Bases en el dibujo.** Dibujar, leer, editar y borrar bases como el bloque `BASE` de la capa `TOPO-BASES` con los atributos `NOMBRE`, `COTA`, `ANAMORF` y `COMENT` de tcpMDT (D-2). Comandos para: **insertar** a mano, **crear desde eje**, **crear desde puntos**, **puntos desde bases**, **importar**, **exportar**, **listar** (tabla con localizar) y **editar o borrar**; el nombre y las X, Y repetidos se rechazan.
- RF-11: **`ITREPEJE`** (replanteo de puntos del eje): eje (`.EJE` o `.ITSEG`), bases y método (opcionales), PK inicial y final, intervalo, desplazamiento, lado, singulares; listado en ventana, tabla, CSV y texto.
- RF-12: **`ITREPPKDESP`** (puntos por PK y desplazamiento): teclado o `.PKD`; mismas salidas más `.PUN`.
- RF-13: **`ITREPPUNTOS`** y **`ITREPPUNTOSEJE`** (replanteo de puntos y de puntos con respecto a un eje): puntos del dibujo o de un fichero.
- RF-14: **Ajustes** (`AppSettings`): capa de bases, extensión `.BSE`, decimales de la cota, unidad del azimut; panel, `ITAYUDA`, README, `MenuTests` y sondas.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; sin dependencias nuevas. **No se cambia ningún formato**: se **añade** `.BSE`/`.PKD` (los de tcpMDT) y una sección opcional de `config.xml`.
- RNF-2: 100 000 PK de replanteo en ≤ 3 s.
- RNF-3: Mensajes en castellano con tildes; texto exportable idéntico al de tcpMDT en lo observado.

## Casos límite
Eje sin tramos; PK inicial mayor que el final; intervalo 0 o negativo; desplazamiento 0 con *Ambos* (dos filas iguales); estación y referencia en el mismo punto (azimut indeterminado: aviso); punto en la propia estación (azimut 0 y distancia 0); base con nombre inválido (más de 8 caracteres, espacios, signos), duplicada o con Z vacía; `.BSE` con líneas cortas, comas decimales o repetidas; `.PKD` vacío o con PK fuera del eje; puntos que no proyectan sobre el eje; nombre de base que coincide con una existente al importar.

## Fuera de alcance
- **Listados por segmento (027b):** Cotas, Plataformas, Líneas, Cunetas, Taludes, Muros, Cajeo, Capas, Transversales y Sección Sencilla; la cota de rasante y el espesor de capa (los PK/desplazamiento con segmento).
- **Vértices de polilínea y Polilíneas con respecto a eje**, **Analizar puntos** (con perfil y rasante exportables), **Rotular puntos sobre eje**, los análisis de **cota real frente a teórica** (vial, superficie, entre viales) y **vértices de capas de firme**.
- **Cambiar escala** de bases, **Convertir Bases**, **`.REP`**, **`.ANL`**, **`.PKC`**, la **reducción al elipsoide** y **Dibujar Puntos**.
- Impresión de los listados de tcpMDT (se usa la ventana o el texto).

## Criterios de finalización
1. **Oráculos de `_pruebas\replanteo_027`** (eje de Ejemplo10 y bases `BR1…BR4`): lista de PK de `rep_eje_a.txt` idéntica (PK y marcas); filas de `rep_eje_pol.txt` (azimut a 0,0001 g, distancia a 0,001 m, X e Y a 0,001); cero recíproco y bisección con los números de las capturas (`Az/Dist 1` y `2`, `C.H`); `pkd_listado.txt` línea por línea; `reppun_pol.txt` y `.PUN`; **`.BSE` de `bases1.BSE` idéntico byte a byte**.
2. **Propiedades:** azimut de A→B y de B→A difieren en 200 g; polar y bisección coinciden en la parte de la estación; el cero recíproco con la referencia como punto da 0 g; ida y vuelta (PK y desplazamiento → X, Y → PK y desplazamiento) a 1 mm.
3. **Sin oráculo:** insertar, importar, editar, mover, cambiar cotas, borrar y listar bases; unidad sexagesimal; los PK fuera del eje; el texto de la bisección. Casos construidos.
4. **BricsCAD V25:** sondas con las bases dibujadas, leídas y reescritas y los cuatro replanteos; AutoCAD sin probar.

## Decisiones (D-1 a D-4 y D-6 confirmadas por Samuel el 28/11/2026; D-5 propuesta)
- **D-1 (alcance, confirmada el 28/11/2026):** 027a (bases y replanteo por eje, por PK y por puntos); la 027b trae los listados de segmento.
- **D-2 (bloque de bases):** replicar **exactamente** el bloque de tcpMDT (`BASE`, capa `TOPO-BASES`, atributos `NOMBRE`, `COTA`, `ANAMORF`, `COMENT`) para que los dibujos se intercambien en los dos sentidos. Recomendada.
- **D-3 (unidad del azimut):** gon (centesimal) por defecto, que es lo observado; opción de **grados decimales** (sin grados-minutos-segundos). tcpMDT la toma de la configuración de ángulos [TOP p.4], que no se ha observado. Recomendada.
- **D-4 (rarezas de tcpMDT):** **no replicar** las dos columnas de azimut y distancia al origen del texto sin bases, ni el fichero vacío de la bisección; en su lugar, el texto con bases y el `.BSE` exactos y un texto de bisección con las dos parejas. Se declaran en `VALIDACION_027.md`.
- **D-5 (entrada de puntos):** del dibujo (los puntos de la spec 021) o de un fichero `.PUN`/texto (los de la 001); en las bases, como bloques de `TOPO-BASES`. Recomendada.
- **D-6 (bases sin observar):** implementar insertar, importar, editar, mover, cambiar cotas, borrar y listar **según el manual**, declarándolos sin oráculo, y dejar `crear desde puntos` con el nombre `P<n>` del manual.

## Dudas abiertas
1. Unidad del azimut según la configuración de ángulos de tcpMDT (sin observar): ¿gon, grados decimales, grados-minutos-segundos?
2. Reducción al elipsoide (desactivada por defecto): sin observar.
3. Nombre de base repetida al importar (mensaje y orden): sin observar.
4. Redondeo del PK con medio entero en los códigos (`%.0f`: 110,5 → 110): confirmado solo con dos casos.
5. Cota de la fila sin segmento: tcpMDT escribe 0; ¿mejor vacía?
