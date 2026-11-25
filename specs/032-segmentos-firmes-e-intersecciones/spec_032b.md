# Spec interna 032b — Firmes: capas de firme, catálogo, medición de capas y dibujo (032b1 y 032b2)

**Estado:** Aprobada (25/11/2026; se desarrolla la 032b1) · **Fase:** E2 · **Depende de:** 007 (`TypicalSection`, `SectionSolver`), 032a (`.ITSEC`, `.ITSEG`, `RoadSegment`), 034b (`CrossDrawer`), 036 (cubicación por perfiles), 009/016 (listados) · **Estimación:** L (6-9 días)

## Contexto y objetivo
La sección tipo de la 007 tiene un único espesor de firme (criterio pendiente, talud 1,5). tcpMDT permite además **definir las capas del firme** de cada vector de calzada (nombre, espesor, material), proponerlas desde un **catálogo de firmes** (Norma 6.1 IC), **medir el volumen de cada capa por P.K.** («Medición de Capas de Firme»), listar longitudes y superficies de firme («Mediciones de Firmes») y **dibujar las capas** en los perfiles. Esta spec lleva todo eso a IM-Terra sobre la sección tipo `.ITSEC` (el `.SCC` de tcpMDT es una imagen de memoria ilegible) y el segmento de la 032a. Las unidades de obra y el BC3 son la 032c; los refuerzos y las intersecciones quedan fuera.

## Lo observado y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§49** (Paso 0; ficheros en `_pruebas\firmes_032b\`), `03_Modulos\Secciones.md` (pestaña Firmes) y `Mediciones_volumenes.md`.
- **[APP §49.1] Medición de Capas de Firme** (`mdt25_transver_facfirme`) sobre `firme.SEG` (Ejemplo10): cuadro con cálculo de vectores (*singulares: carril, arcén y berma* / *todos sin solapes*), P.K. inicial y final, *considerar estructuras*, *vial completo / carril-arcén-berma / auxiliares* y listado *por PK / por material*. Datos en `$$$.fir`: `PK ⇥ capa ⇥ superficie ⇥ volumen ⇥ volumen con factor` y «Volumen Total». Resultado: 116 PK × 3 capas, **Mezcla B. 4,254 m², Gravacemento 4,818 m², Suelocemento 5,652 m²**, total 6387,679 m³.
- **[APP §49.2] Dibujar Capas de Firme** (opción *Activar* de Avanzadas): tres capas de **0,25 / 0,22 / 0,20 m** bajo la cabeza del firme, con **talud de firme 1,5** a cada lado; dos líneas de capa por perfil en la capa `CAPASFIRME`, partidas en el eje, en los bordes de la plataforma y en la prolongación del talud. **Las superficies del listado son los trapecios exactos entre esas líneas** (a 1 mm).
- **[APP/CATÁLOGO] `Config\es\Secciones\firmes.cat`** (ASCII): `*Normativa: …` y una fila `código,abreviatura espesor,…` por sección (`T00-E3-0033,MB 0.200,GC 0.220,SC 0.250`, que es exactamente el firme observado). **`mdt.mtr`** (ASCII): `color,factor de compactación,factor de esponjamiento,nombre,abreviatura` (MB = Mezcla B., GC = Gravacemento, SC = Suelocemento, ZA = Zahorra Art., HF, HM…). `MDT.fir`: firme por defecto (espesor 0,5 y taludes 1,5).
- **[REF §3.3]** reglas del manual: la suma de espesores de las capas no supera el espesor del firme; las capas solo van en vectores de carril, arcén y berma (los demás vectores pueden tener las suyas); «Mezcla B.» se divide en tres; el nombre de la capa se exporta a IFC; los factores de compactación y esponjamiento de cada material influyen en el listado [REF cap.12 p.381-386, cap.17 p.549-550].
- **[APP] Volumen:** volumen de un PK = superficie × distancia al PK siguiente (Gravacemento y Suelocemento exactos; el último PK vale 0); **Mezcla B. usa la mitad, sin explicar**. La 5.ª columna es el volumen por un factor del material (0,986 / 0,958 / 0,928 en el ejemplo, factores del `.SCC` no legibles).
- **[CÓDIGO] Ya existe:** `TypicalSection` (vectores, `FirmThickness`, `FirmRatio`), `SectionSolver.Solve`, `SectionFile` (`.ITSEC`), `RoadSegment` y sus componentes (032a), `CrossDrawer`/`DrawPlan` (034b), `CrossVolume` (036), `ListingTable`, `CommandTable`.
- **Sin observar:** «Mediciones de Firmes» (`mdt25_transver_medfirme`: longitudes de bandas, superficies de calzada y arcén y volumen de firme), el cuadro de definición de capas de la sección tipo, «Dibujar Texturas», «Considerar Estructuras», «Vectores auxiliares», el cálculo con un vector peraltado o con pendiente.

## Usuarios
Ingenieros de viales y de obra que miden las capas de firme de un proyecto y las dibujan en los perfiles.

## Historias
- H1: Quiero **definir las capas** de cada vector de la sección tipo (a mano o desde el catálogo de firmes) con su material y su espesor.
- H2: Quiero **medir el volumen de cada capa** por P.K. y por material, con los factores del material, y exportarlo.
- H3: Quiero **dibujar las capas** en los perfiles transversales de un segmento.
- H4: Quiero **listar longitudes y superficies de firme** por P.K. (Mediciones de Firmes).

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Pavement/`, sin CAD)
- RF-1: EL SISTEMA modelará las **capas de firme** de cada vector de calzada, arcén o berma de la sección tipo: de arriba abajo, nombre, material (abreviatura) y espesor, con un talud exterior de firme (x/y), y las guardará en el `.ITSEC` sin romper la lectura de los ficheros anteriores [REF §3.3; APP §49.2].
- RF-2: EL SISTEMA validará las capas: espesores positivos, suma de espesores ≤ espesor del firme del vector y capas solo en carril, arcén y berma, con los mensajes del manual («El espesor de firme debe de ser igual o superior al de sus capas de firme») [REF §3.3; MSG seccion.msg 9,39].
- RF-3: EL SISTEMA leerá el **catálogo de firmes** `firmes.cat` (normativa y secciones `código,abreviatura espesor,…`) y la **librería de materiales** `mdt.mtr` (color, factores de compactación y esponjamiento, nombre, abreviatura), y aplicará una sección del catálogo a un vector (por ejemplo `T00-E3-0033` = 0,20 + 0,22 + 0,25) [APP catálogo].
- RF-4: EL SISTEMA calculará la **geometría de las capas** de un P.K.: las líneas de capa bajo la cabeza del firme (cada vector, paralelas a su pendiente, a la profundidad acumulada de la capa) prolongadas a cada lado con el talud exterior del firme, y el polígono de cada capa; reproducirá las líneas de `dib_capas_ej10.csv` a 1 mm [APP §49.2].
- RF-5: EL SISTEMA calculará la **superficie de cada capa** por P.K. como el área de su polígono y reproducirá las superficies de `med_capas_ej10_porPK_defecto.fir` a 1 mm (4,254, 4,818 y 5,652 m²) [APP §49.1].
- RF-6: EL SISTEMA calculará el **volumen de cada capa** por P.K. = superficie × distancia al P.K. siguiente (el último vale 0), con los PK de un intervalo configurable más los singulares del segmento, y el volumen con el factor de compactación o esponjamiento del material; con la opción de áreas medias o prismatoide de la 036 [APP §49.1; decisión D-2].
- RF-7: EL SISTEMA producirá el **listado** por P.K. y por material (`ListingTable`: texto, CSV y tabla) con los totales por capa y el «Volumen Total», con el rango de P.K. y la elección de vectores (singulares / todos / auxiliares) del cuadro de tcpMDT [APP §49.1].
- RF-8 **(032b2)**: EL SISTEMA producirá el listado de **Mediciones de Firmes** (longitudes de bandas, superficies de calzada y arcén y volumen de firme por P.K.) [REF Mediciones §Mediciones de Firmes; **sin oráculo, ver dudas**].
### CAD
- RF-9: EL SISTEMA ofrecerá los comandos `ITFIRMECAPAS` (definir y editar las capas de una sección `.ITSEC`: tabla por vector, elegir una sección del catálogo, materiales y factores) e `ITFIRMEMEDIR` (medición de capas del segmento con vista previa del cuadro) y, en la **032b2**, `ITFIRMEMEDICIONES` (Mediciones de Firmes) [REF §3.3].
- RF-10 **(032b2)**: `ITTRADIBUJAR` tendrá la opción **«Dibujar capas de firme»** (con un segmento `.ITSEG` y su sección): añadirá a cada perfil las líneas de capa en la capa `CAPASFIRME`, partidas en el eje, en los bordes de la plataforma y en la prolongación del talud, y el dibujo de los oráculos coincidirá a 1 cm [APP §49.2].
- RF-11: Panel, `ITAYUDA`, README y sondas `ITPRUEBAFIRME` con los botones y la vista previa de cada cuadro.

## Requisitos no funcionales
- RNF-1: Núcleo sin CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes; diferencias entre CAD solo en `Platform/`.
- RNF-2: Medir 10 000 PK de un segmento de 5 km con tres capas en ≤ 5 s.
- RNF-3: Los `.ITSEC` antiguos (sin capas) se leen sin cambios y se escriben igual; las capas son un bloque nuevo y opcional (cambio de formato a aprobar).

## Casos límite
Vector sin capas; capas cuya suma supera el firme; talud de firme 0; vectores con peralte y pendiente distinta en cada lado (capas paralelas a cada vector); PK fuera del eje; sección sin firme; catálogo con una sola capa o con abreviaturas desconocidas; PK repetidos o un solo PK; factor 0; superficie de capa negativa por vectores que se cruzan.

## Fuera de alcance
Refuerzo sobre firme existente, «Dibujar Texturas», unidades de obra y BC3 (032c), IFC, leer o escribir `.SCC`, intersecciones (032d), capas en vectores que no sean carril, arcén o berma, multi-calzada con mediana (dos firmes).

## Criterios de finalización
1. **Oráculos (tcpMDT 25, `_pruebas\firmes_032b`):** superficies de `med_capas_ej10_porPK_defecto.fir` a 1 mm; volúmenes de Gravacemento y Suelocemento a 1 mm (Mezcla B. como diferencia declarada); catálogo `firmes.cat` leído entero (62 líneas) y librería `mdt.mtr`; líneas de capa de `dib_capas_ej10.csv` a 1 mm.
2. **Propiedades:** la suma de las superficies de las capas = superficie del firme completo; con talud 0 la capa es un rectángulo ancho × espesor; añadir un factor 1 no cambia nada; ida y vuelta del `.ITSEC` con y sin capas.
3. **Sin oráculo:** capas con peralte y bombeo, áreas medias y prismatoide, «Mediciones de Firmes» (hasta su Paso 0).
4. **BricsCAD V25:** sonda `ITPRUEBAFIRME` (medición del segmento de Ejemplo10 comparada con el `.fir`, dibujo con capas comparado con el volcado) y un recorrido manual del cuadro; compila Completa y Mínima; AutoCAD sin probar.

## Decisiones (tomadas por Samuel el 25/11/2026)
- **D-1 (definición):** las capas se definen en la **sección tipo `.ITSEC`** (por vector, de arriba abajo, con talud exterior y material).
- **D-2 (volumen):** superficie × distancia al PK siguiente, **igual en todas las capas** (Mezcla B. queda como diferencia declarada de tcpMDT); con opción de áreas medias o prismatoide.
- **D-3 (alcance):** entran los factores por material, el dibujo de capas en `ITTRADIBUJAR`, el catálogo de firmes y «Mediciones de Firmes» (esta última con un Paso 0 pendiente).
- **D-4 (partes):** la 032 queda como **032b firmes, 032c unidades de obra con ACV y 032d intersecciones**.
- **D-5 (división):** la 032b se parte en **032b1** (RF-1 a RF-7, RF-9 sin `ITFIRMEMEDICIONES`, RF-11: capas, catálogo, factores y medición) y **032b2** (RF-8 Mediciones de Firmes y RF-10 dibujo de capas, con su Paso 0 propio). **Se desarrolla primero la 032b1.**
- **D-6 (reservas):** se aceptan como reserva declarada la diferencia de **Mezcla B.** (misma regla en todas las capas) y las **capas bajo vectores con pendiente o peralte** (paralelas a cada vector, regla del manual con casos construidos).
- **D-7 (catálogo y materiales):** `firmes.cat` y `mdt.mtr` se leen de una **ruta configurable** (por defecto `Config\es\Secciones` de MDT si está instalado), sin copiarlos al repositorio; sin MDT las capas se definen a mano.
- **D-8 (formato y nombres):** se aprueba el **bloque opcional de capas del `.ITSEC`** (compatible hacia atrás), los comandos `ITFIRMECAPAS`, `ITFIRMEMEDIR` e `ITFIRMEMEDICIONES`, y los **dos firmes con mediana fuera de alcance**.

## Dudas abiertas
1. **Mezcla B. usa la mitad del volumen** de tcpMDT: ¿es una capa «dividida en tres», un solape o un factor?; sin explicar (probar otro segmento).
2. **Capas bajo vectores con pendiente o peralte:** el oráculo tiene la plataforma horizontal; la regla «paralela al vector» sale del manual, sin observar.
3. **«Mediciones de Firmes»** (RF-8): sin observar (Paso 0 posterior); si no se obtiene oráculo, se difiere.
4. **Factores de material:** los del ejemplo (0,986 / 0,958 / 0,928) no están en `mdt.mtr` (todos 1,000); ¿vienen del `.SCC`?; el modelo los lleva por sección.
5. **Cabeza del firme y rasante:** en el oráculo la cabeza del firme (202,5071) está 0,67 sobre la subrasante (201,8371); falta confirmar que es la rasante del eje y cómo se relaciona con el espesor del firme de la 007.
6. **Vectores singulares frente a todos / auxiliares / estructuras:** efecto sin observar.
7. **Pestaña de capas del cuadro de la sección tipo:** forma exacta de tcpMDT sin observar; se propone la del manual.

## Clarificación (revisión QA de la propia spec, 25/11/2026)
Huecos y contradicciones; **no se resuelven aquí**, se deciden con Samuel al aprobar:
1. **Tamaño:** RF-8 y el dibujo (RF-10) arrastran observaciones que faltan; se propone dividir en **032b1** (RF-1 a RF-7, RF-9 parcial y RF-11: capas, catálogo, medición) y **032b2** (RF-8, RF-10 y lo observable después).
2. **RF-6** declara una diferencia con tcpMDT (Mezcla B.); ¿es aceptable entregar con ella como reserva?
3. **RF-4** supone capas paralelas a cada vector; con vectores a distinta pendiente cambia el ancho de la capa: sin oráculo; ¿se aprueba como regla propia?
4. **RF-3** lee ficheros de la instalación de MDT (`firmes.cat`, `mdt.mtr`): no se copian al repositorio (derechos); ¿se piden por ruta configurable o se copia un catálogo propio mínimo?
5. **RF-1** cambia el formato `.ITSEC` (bloque nuevo y opcional): requiere aprobación (AGENTS.md).
6. **Dos firmes con mediana:** fuera de alcance, pero el cuadro de tcpMDT los tiene; ¿se declara?
7. **RF-9** tres comandos nuevos más pestaña: nombres `ITFIRMECAPAS`, `ITFIRMEMEDIR` e `ITFIRMEMEDICIONES` por confirmar.
