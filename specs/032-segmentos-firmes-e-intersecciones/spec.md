# Spec interna 032a — Segmento de vial propio: contenedor, extracción, conversiones, dibujo y extras

**Estado:** 032a hecha con reservas (24/11/2026); 032b a 032d sin spec · **Fase:** E2 · **Depende de:** 006 (eje y rasante), 007 (sección tipo y terreno modificado), 008 (cubicación), 020 (ficheros de vial), 028 (peraltes y sobreanchos), 016 (perfiles), 029a (hojas) · **Estimación:** 15-25 días (por prioridades P1-P3) · **Referencia de Álvaro:** no existe.

## Contexto y objetivo
En tcpMDT un **segmento** (`.SEG`, binario) agrupa el eje, el longitudinal, los transversales, la rasante, la sección, los peraltes, los sobreanchos y los bloques de un vial, para no pedir cada fichero en cada comando. IM-Terra ya tiene todas esas piezas por separado (006, 007, 020, 028) y cada comando las pide una a una. Esta spec añade un **segmento propio** (contenedor en un fichero de texto de IM-Terra, **sin leer ni escribir el `.SEG`/`.SCC` de tcpMDT**: binarios sin descifrar, V-12) y las herramientas que cuelgan de él: informe y verificación, extraer entre dos PK, convertir polilínea 3D ↔ segmento, segmento desde eje y puntos, dibujo y revisión, y, como extras, marcas viales, gálibo y bloques por PK.

## Lo observado y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\03_Modulos\Segmentos.md`, `Vial_firmes_intersecciones.md` y `06_Observaciones_en_vivo\Funciones_probadas.md` **§34** y **§38**.
- **[APP §38] Extraer Segmento:** pide el segmento, `P.K. inicial` (sin valor por defecto), `P.K. final` (por defecto el final del vial) y el segmento de salida; no crea subcarpeta. El `.SEG` extraído (135 061 bytes frente a 222 145) **guarda la ruta del segmento de origen y las rutas absolutas del `.EJE` y el `.LON` originales**.
- **[APP §38] Convertir Segmento a Polilínea 3D:** cuadro «Rotular en Planta» (acuerdos, pendientes, discretizar rectas, altura de texto 1,5, intervalo 0,5); dibuja **una polilínea 3D de 533 vértices** sobre Solera (358,33 m) y, en la capa `PERLONG-RASPRV`, círculos, bloques, líneas y textos de pendiente (`-1.101%`…). Con el segmento extraído da el **mismo resultado** (no cerrado si lee el contenido o las rutas).
- **[REF Segmentos.md §3] Componentes y reglas:** eje y longitudinal obligatorios; transversales, rasante, sobreanchos, secciones, peraltes y bloques opcionales; «Automático» importa los ficheros de la carpeta con el mismo nombre; informe por rango de PK con puntos singulares y/o intervalo; lista de errores y advertencias de generación (tabla de §3 «Errores y advertencias»); marcas viales, gálibo y bloques por PK según §3.
- **[CÓDIGO] Ya existe:** `Road/` (`EjeFile`, `LonFile`, `TraFile`, `RasFile`, `PerFile`, `SobFile`), `Axis/` (`PlanAxis`), `Section/` (`SectionProject`, `SectionSolver`, `SectionTra`, `SectionSurface`), `Superelevation/` (`Generators`), comandos `ITSEC*`, `ITPERLON`/`ITPERTRANS`, `ITVOLUMEN`.
- **No observado (hueco del Paso 0):** Informe, Verificar y Revisar del cuadro «Definir/Editar»; Convertir Polilínea 3D a Segmento; Segmento a partir de Eje y Puntos; Control Gálibo; Marcas Viales; Definición de Bloques; el contenido del `.SEG`.

## Usuarios
Ingenieros de pistas, accesos y plataformas que quieren tratar un vial como una unidad: abrirlo, comprobarlo, cortarlo por tramos, dibujarlo y pasarlo a la cubicación sin repetir ficheros.

## Historias
- H1 (P1): Como ingeniero quiero **agrupar** eje, longitudinal, rasante, transversales, peraltes, sobreanchos y sección tipo en **un segmento** y abrirlo en cualquier comando.
- H2 (P1): Quiero un **informe** por rango de PK y una **verificación** que me diga qué falta o no cuadra (PK fuera de rango, componentes ausentes).
- H3 (P2): Quiero **extraer** un tramo entre dos PK y **convertir** entre polilínea 3D y segmento, o construir un segmento desde un eje y unos puntos.
- H4 (P2): Quiero **dibujar** los perfiles transversales y el longitudinal del segmento y **revisarlo** PK a PK.
- H5 (P3): Quiero **marcas viales**, **control de gálibo** entre dos viales y **bloques por PK**.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Segment/`, sin CAD)**
- RF-1 (P1): EL SISTEMA definirá el **segmento** (`RoadSegment`) con nombre y los componentes eje y longitudinal (obligatorios) y rasante, transversales, peraltes, sobreanchos, sección tipo y bloques (opcionales), y lo validará: sin eje o longitudinal no es válido [REF Segmentos §3].
- RF-2 (P1): EL SISTEMA guardará y leerá el segmento en un **fichero de texto propio** (extensión `.ITSEG`, con referencias a los componentes; D-2 y D-4) con rutas **relativas** a la carpeta del segmento y la fecha de cada componente, y **no leerá ni escribirá `.SEG`/`.SCC`** de tcpMDT. **La sección tipo es un componente con fichero propio `.ITSEC`** (texto, referenciado como los demás; ver «Resolución de los huecos») [REF V-12; EJEMPLO §38: las rutas absolutas del `.SEG` de tcpMDT impiden moverlo].
- RF-3 (P1): EL SISTEMA ofrecerá **«Automático»**: dado un nombre, tomará de la misma carpeta los ficheros con ese nombre y la extensión de cada componente (`.EJE .LON .TRA .RAS .PER .SOB`) [REF Segmentos §3].
- RF-4 (P1): EL SISTEMA generará el **informe** de un rango de PK: por elemento (eje, longitudinal, transversal, rasante, peraltes, sobreanchos), los puntos singulares y/o un intervalo, en texto y CSV con el formato de la 009 [REF Segmentos §3 «Informe»].
- RF-5 (P1): EL SISTEMA **verificará** el segmento y devolverá una lista de **errores y advertencias** con PK inicial, PK final, código y descripción, con los mensajes de la tabla de Segmentos.md §3 que correspondan a lo que IM-Terra calcula (sin rasante, PK fuera de la rasante o del eje, transversal sin información a un lado, taludes que no cortan) [REF Segmentos §3; 007 RF-6].
- RF-6 (P2): EL SISTEMA **extraerá** de un segmento el tramo entre dos PK, recortando eje, longitudinal, rasante, transversales, peraltes y sobreanchos, conservando los PK originales (D-3), y lo guardará como segmento nuevo con sus componentes en una subcarpeta [REF Segmentos §3; APP §38].
- RF-7 (P2): EL SISTEMA convertirá un **segmento en polilínea 3D** (eje en planta y cota de la rasante, con intervalos por recta y curva) y una **polilínea 3D en segmento** (eje y longitudinal) [REF Segmentos §3].
- RF-8 (P2): EL SISTEMA creará un segmento a partir de un **eje y unos puntos**: cada vértice de rasante es la proyección de un punto (PK = proyección sobre el eje, cota = cota del punto), tomando los puntos de una franja a cada lado [REF Segmentos §3].
- RF-9 (**fuera de alcance, D-1 y hueco 10**): EL SISTEMA calculará el **control de gálibo**: dados dos ejes con rasante, el PK y la cota de cada uno en su cruce y la diferencia de cota, con listado [REF Segmentos §3].
- RF-10 (**fuera de alcance, D-1 y hueco 10**): EL SISTEMA modelará las **marcas viales** longitudinales (grupo, código, descripción, grosor, desplazamientos transversales y tramos pintura/separación) y las **definiciones de bloques por PK** (tipo, bloque, PK inicial y final, lado, intervalo, desplazamientos) [REF Segmentos §3].

**CAD (comunes a AutoCAD y BricsCAD; fuentes compartidas)**
- RF-11 (P1): EL SISTEMA ofrecerá `ITSEGDEFINIR` (cuadro con la lista de componentes, «Automático», añadir, quitar y ver), `ITSEGINFORME` e `ITSEGVERIFICAR`, con vista previa y una transacción por comando.
- RF-12 (P1): LOS comandos `ITSEC*` y `ITPERLON`/`ITPERTRANS` (**no `ITVOLUMEN`**; `ITPERLON`/`ITPERTRANS` no leen ficheros de vial, así que no hay qué sustituir: ver tasks T6.3) **aceptarán un segmento** como alternativa a pedir cada fichero, sin cambiar su comportamiento actual con ficheros sueltos.
- RF-13 (P2): EL SISTEMA ofrecerá `ITSEGEXTRAER`, `ITSEGAPOLILINEA`, `ITSEGDEPOLILINEA` e `ITSEGDEPUNTOS`.
- RF-14 (P2): EL SISTEMA ofrecerá `ITSEGPERFILES` (dibujo de los transversales y el longitudinal del segmento, reutilizando `ProfileDrawer` y la 029a) e `ITSEGREVISAR` (**reducido** a una vista de segmento por PK; el visor completo pasa a 032a-bis).
- RF-15 (**fuera de alcance, D-1 y hueco 10**): EL SISTEMA ofrecerá `ITSEGMARCAS`, `ITSEGGALIBO` e `ITSEGBLOQUES`.
- RF-16: Panel «Segmentos» en la cinta y el menú (por `CommandTable`), `ITAYUDA` y README.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes; diferencias entre CAD solo en `Platform/`.
- RNF-2: Un segmento de 5 km con 5 000 transversales se carga y verifica en ≤ 2 s.
- RNF-3: Sin dependencias nuevas; el segmento se puede mover de carpeta si lleva sus componentes (rutas relativas).

## Casos límite
Segmento sin transversales o sin rasante; componentes con PK distintos (la rasante más corta que el eje); fichero de componente ausente o modificado después; PK inicial ≥ final al extraer; extraer fuera del rango; extracción que parte un acuerdo vertical (hay que recalcular el vértice del extremo); eje con clotoides al convertir; polilínea 3D con vértices duplicados o no monótona; puntos de la franja sin proyección sobre el eje; ejes que no se cruzan en el gálibo; dos segmentos con el mismo nombre en carpetas distintas.

## Fuera de alcance
Leer o escribir el `.SEG`, `.SCC` y `.BLK` de tcpMDT; exportar a MDT V9 o anterior; terreno modificado (ya en la 007; aquí solo se llama desde el segmento); firmes, refuerzos, intersecciones y unidades de obra (032b-d); representar en 3D, exportar a `.OBJ`/`.KML`; saneo de terraplén; tuberías; vista rápida flotante; conversión de peraltes de otros programas.

## Criterios de finalización
1. **Sin oráculo de formato:** el segmento propio se guarda y se lee sin pérdida (ida y vuelta) y no depende de rutas absolutas.
2. **Oráculo de tcpMDT:** la polilínea 3D de Solera tiene **533 vértices** y longitud 358,331 m; los extremos y las pendientes rotuladas (`-1,101 %`, `1,497 %`, `-0,633 %`, `3,304 %`, `-1,419 %`, `0,824 %`) coinciden con §38 [EJEMPLO/APP]. [NECESITA ACLARACIÓN: la regla de los 533 vértices (intervalo de discretización y puntos singulares) se deduce al desarrollar.]
3. **Propiedades:** al extraer y volver a unir dos tramos se recupera el segmento original (a 1 mm); la rasante extraída reproduce las cotas originales en cada PK; la verificación señala exactamente los defectos introducidos en casos sintéticos.
4. **BricsCAD V25:** una sonda `ITPRUEBASEG` (definir, informe, verificar, extraer y convertir sobre Solera) y un comando con cuadro; **un solo `U` por comando**. Compila en BricsCAD V25 (completa y mínima); AutoCAD lo prueba Álvaro.

## Decisiones (tomadas por Samuel el 24/11/2026: aceptó las recomendadas)
- **D-1 (alcance y prioridades):** P1 = RF-1 a RF-5, RF-11, RF-12 y RF-16; P2 = RF-6 a RF-8, RF-13 y RF-14; P3 = RF-9, RF-10 y RF-15. Se desarrolla P1, luego P2, y P3 queda para cuando haya caso real.
- **D-2 (formato):** fichero de texto con **referencias** a los componentes (se editan por separado, como el flujo de la 020); no incrusta copias.
- **D-3 (PK en el extraído):** se **conserva el PK original** (las rasantes y el terreno siguen cuadrando); RF-6 queda así.
- **D-4 (extensión):** **`.ITSEG`** (no `.SEG`, para no confundirlo con el de tcpMDT).

## Dudas abiertas
1. Qué recorta realmente «Extraer Segmento» de tcpMDT (eje y rasante o solo transversales): con `Solera.SEG` y con el extraído, «Convertir a Polilínea 3D» da la misma polilínea completa (§38).
2. Contenido de Informe, Verificar y Revisar en el cuadro de segmento de tcpMDT (sin observar).
3. Marca de «Rotular en Planta»: capas `RASDEF` y `PERALTES` se crean vacías; ver qué las usa.
4. Convención de signos del `.PER` y significado de `B` (Segmentos.md §8.2); lo resuelve la 028.

## Clarificación (revisión QA de la propia spec, 24/11/2026)
Huecos y contradicciones detectados; **no se resuelven aquí**, se deciden con Samuel al aprobar:
1. **La sección tipo no tiene fichero.** La 007 (D-D) la guarda en `config.xml`, sin fichero propio y con una sola asignación para todo el eje, pero RF-1 y RF-2 la tratan como un componente del segmento. [NECESITA ACLARACIÓN: ¿el `.ITSEG` incluye la sección tipo dentro del propio fichero, o se crea un fichero de sección?]
2. **RF-12 es ambiguo:** `ITVOLUMEN` (008) compara dos superficies y no usa ejes ni transversales, así que no tiene qué tomar de un segmento. [NECESITA ACLARACIÓN: ¿qué comandos concretos aceptan el segmento? Propuesta: `ITSEC*` y `ITPERLON`/`ITPERTRANS`; `ITVOLUMEN` fuera.]
3. **RF-5 no enumera los mensajes.** Falta la lista exacta de errores y advertencias que IM-Terra detecta, con su código y su PK; hay que fijarla antes del plan.
4. **RF-6 no define cómo se recorta un acuerdo vertical** que cae en el límite del tramo: ¿se recalcula el vértice del extremo o se mantiene la cota? Tampoco fija la carpeta de salida (subcarpeta con el nombre del segmento, como las bocinas de tcpMDT).
5. **RF-7 (polilínea 3D a segmento)** no dice cómo se obtiene el longitudinal (¿hace falta terreno?) ni qué opciones de rotulado tiene la conversión inversa; el cuadro «Rotular en Planta» de tcpMDT no está cubierto en ningún RF.
6. **RF-8:** el manual habla de franjas de regresión a izquierda y derecha, pero no dice cuántos puntos ni qué ajuste usa; solo se sabe que cada vértice es la proyección de un punto.
7. **Criterio 2:** la regla de los 533 vértices no está deducida; hasta entonces el oráculo solo comprueba longitud y extremos.
8. **«Segmento obsoleto»:** no se define qué pasa si un componente cambió después de guardar el segmento (aviso, error o recarga), aunque RF-2 guarda su fecha.
9. **RF-14 «Revisar»** es muy grande (visor por PK con terreno, rasante, peraltes y cotas) y no está observado; conviene partirlo o reducirlo a un cuadro por PK.
10. **RF-9 a RF-10 (P3)** no tienen ningún oráculo ni observación; si se aplazan, deben salir del alcance de la 032a en lugar de quedar como RF.
11. **Sin RF de migración:** quien ya tenga un `.SEG` de tcpMDT no tiene camino hacia el `.ITSEG` salvo «Automático» con los ficheros sueltos; conviene decirlo en el README.

### Resolución de los huecos (Samuel, 24/11/2026)
| Hueco | Decisión |
|---|---|
| 1 Sección tipo | **Fichero propio `.ITSEC`**, referenciado por el `.ITSEG` como el resto de componentes (D-2); permite sección distinta por segmento. La 007 sigue con `config.xml` para el caso sin segmento. |
| 2 RF-12 | Aceptan segmento **`ITSEC*` e `ITPERLON`/`ITPERTRANS`**; `ITVOLUMEN` fuera. |
| 3 Mensajes RF-5 | **Observar «Verificar» en tcpMDT antes** de cerrarlos (pendiente Paso 0). |
| 4 Extraer y acuerdo | **Cortar y recalcular**: la rasante se recorta en los PK límite conservando la cota exacta; el acuerdo cortado pasa a vértices propios. Salida: nuevo `.ITSEG` junto al original, componentes recortados en subcarpeta con el nombre del segmento. |
| 5-7 Conversiones y 533 vértices | **Observar en tcpMDT** Polilínea 3D→Segmento y Segmento desde eje y puntos; la regla de vértices se deduce de la polilínea guardada (pendiente Paso 0). |
| 8 Obsoleto | Segmento obsoleto = algún componente referenciado ausente o más nuevo que la fecha guardada en el `.ITSEG`: aviso en informe/verificación, recarga a petición. |
| 9 Revisar | Se reduce a `ITSEGPERFILES` y vista de segmento por PK; el visor completo pasa a 032a-bis. |
| 10 P3 | RF-9, RF-10 y RF-15 **salen del alcance** de la 032a hasta que haya caso real. |
| 11 Migración | Sin migración: el `.SEG` no se lee; se rehace desde «Automático» (ficheros sueltos) o desde eje y puntos. Se dice en el README. |

**Paso 0 extra hecho (24/11/2026, `Funciones_probadas.md` §39):**
- **Verificar** en tcpMDT = *generar las transversales* del segmento; estados «No Generado» / «Generado sin errores». No se vio ninguna lista de mensajes de error. **RF-5 se define con mensajes propios de IM-Terra** [APP propio, sin oráculo] y el estado «No generado / Generado sin errores / Generado con avisos».
- **Informe** sin eje: [MSG] «Para generar el informe debe importar el Eje en el Vial/Segmento»; IM-Terra lo reproduce.
- El cuadro Pro confirma las columnas del `.ITSEG`: **Elemento, Fichero, PK Inicial, PK Final, Fecha**, más Automático, Listar, Recalcular y las opciones Modificado, Sobreanchos, Vista en Planta, Cubicación (estas dos últimas ya cubiertas por 007/008).
- **Siguen sin observar:** contenido del Informe con datos, Revisar, Polilínea 3D→Segmento y Segmento desde eje y puntos. Se mantienen las reglas propias de la tabla anterior para RF-7 y RF-8 [NECESITA ACLARACIÓN]; se rehacen con Samuel si se quieren observar.
