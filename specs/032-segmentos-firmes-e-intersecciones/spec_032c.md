# Spec interna 032c — Unidades de obra: asignación, informe, consumos y emisiones, presupuesto y BC3

**Estado:** Aprobado (26/11/2026) · **Fase:** E2 · **Depende de:** 032b1 (capas, `PavementMeasure`, `PavementSegment`), 032b2 (listados de firmes), 032a (`.ITSEG`), 009/016 (`ListingTable`) · **Estimación:** L (5-7 días)

## Contexto y objetivo
tcpMDT permite asignar **unidades de obra** (UO) de una base de precios BC3 a las capas de firme, a los movimientos de tierras y a entidades del dibujo, y genera con ellas tres informes: **Informe de Unidades de Obra**, **Informe de Consumos y Emisiones (ACV)** y **Presupuesto de Ejecución Material**, este último exportable a **BC3**. Esta spec reproduce esas funciones con un **modelo propio de IM-Terra**, porque las asignaciones de tcpMDT están en binario (`.SEG/.SCC`, `.MT.uobras_*`) y no se han podido observar con datos (Paso 0 parcial, `Funciones_probadas.md` §51). **No hay oráculo de tcpMDT para los informes**: se siguen las definiciones del manual de referencia (cap. 16, pp. 34-38) y se comprueban con casos construidos y con las bases reales de MDT.

## Lo observado y lo que se sabe
- **[APP §51] Legibles:** las bases **BC3** de `Config\es\BIM` (`BPDGC_nov2016.bc3` 650 KB, `BCCA_2017_v1.0.bc3` 3,5 MB…; FIEBDC-3/2012, cp1252: registros `~V`, `~K`, `~C|código|unidad|resumen|precio|fecha|tipo|`, `~D|padre|hijo\factor\rendimiento\…|`, capítulos con código terminado en `#`) y la base **ACV `acv.csv`** (`Código Ud. Obra;Emision CO2(Kg);Consumo Comb.(l);Consumo Energia (MJ);Consumo Energia (Kwh);Consumo Agua(l);Residuos(t)`).
- **[APP §51] Ilegibles:** las asignaciones a capas y a movimientos de tierras (`.SEG/.SCC`, `.MT`) son binarias; el `.dwg` de Ejemplo21 no guarda la asignación en las entidades (sin XData ni diccionario); **no se sabe dónde la guarda tcpMDT**.
- **[APP §51] Cuadro de asignación a entidades:** unidad principal (código con buscador sobre la base BC3: `202.0020 CEMENTO PARA ESTABILIZACIÓN…`), unidad, precio, densidad, dotación, descripción, bloque ACV y «Aplicar en» (Volumen, Superficie superior, Superficie inferior, Longitud, Unidad), más una tabla de unidades **complementarias** con Insertar/Editar/Borrar.
- **[REF cap.16 pp.34-38]** *Informe:* columnas Capítulo, Unidad Obra, Código, Descripción, Med. Geométrica, Ud.Medición, Densidad, Dotación, **Total = Med. geométrica × Densidad × Dotación**, Unidad. *Consumos y emisiones:* para cada UO con consumo asignado, tomando la medición calculada (Total), Emisiones CO₂ (kg), Combustible (l), Agua (l), Energía (MJ), Energía (kWh) y Residuos (t). *Presupuesto:* Capítulo, Unidad Obra, Código, Descripción, Medición (= Total), Unidad, Precio/Ud., Total (= precio × medición) y total general; «Exportar a BC3».
- **[REF cap.12 pp.18-20]** una UO principal por capa (material de calzada y de solape) y varias complementarias, asignable a cinco mediciones.
- **[CÓDIGO] Ya existe:** `PavementLayer`, `PavementMeasure` y `PavementSegment` (superficie y volumen por capa y PK), `SectionFile` (`.ITSEC` con bloque opcional de capas), `ListingTable`, `AppSettings`, `OptionsForm`, patrones de datos extendidos de las funciones de puntos.

## Usuarios
Gabinetes de proyecto que presupuestan firmes y obras lineales y exportan el resultado a un programa de presupuestos.

## Historias de usuario
- H1: Quiero **cargar una base de precios BC3** y buscar unidades de obra por código o texto.
- H2: Quiero **asignar unidades de obra a las capas de firme** de la sección tipo y a **entidades** del dibujo (líneas, polilíneas, bloques).
- H3: Quiero un **informe de unidades de obra** con mediciones y totales.
- H4: Quiero el **consumo y las emisiones** (ACV) de lo asignado.
- H5: Quiero un **presupuesto de ejecución material** y exportarlo a **BC3**.

## Requisitos funcionales
### Bases
- RF-1: EL SISTEMA leerá una base de precios **BC3 (FIEBDC-3)**: concepto (código, unidad, resumen, precio, tipo), jerarquía de capítulos por `~D` y capítulo de cada unidad; lectura tolerante a registros desconocidos y con error indicando la línea; 3,5 MB en ≤ 3 s; búsqueda por código y por texto.
- RF-2: EL SISTEMA leerá la base de **ACV** (`acv.csv`): seis factores por código de unidad de obra.
### Asignación
- RF-3: UNA asignación de unidad de obra será: código de la base, **medición** (Volumen, Superficie superior, Superficie inferior, Longitud o Unidad), **densidad** y **dotación** (por defecto 1), y varias **complementarias** con la misma estructura; el precio, el resumen y la unidad se toman de la base.
- RF-4: LAS capas de firme de un vector llevarán **una asignación principal y varias complementarias** guardadas en el `.ITSEC` (líneas opcionales `uo_izquierda=` y `uo_derecha=`, con la misma estructura por vector y capa que `capas_*`); un `.ITSEC` sin ellas se lee y se escribe sin cambios.
- RF-5: LAS entidades (línea, polilínea, polilínea 3D, bloque) llevarán la asignación en **datos extendidos** de IM-Terra (aplicación `IMTERRA_UO`); la medición geométrica es la **longitud** de la línea o polilínea y **1 unidad** por bloque.
- RF-6: LA medición geométrica de una capa de firme se obtiene de la medición de la 032b: **volumen** (superficie × distancia), **superficie superior** (ancho horizontal de la cara superior × distancia), **superficie inferior** (ídem de la inferior) y **longitud** (distancia entre PK); «Unidad» = 1 por capa y tramo.
### Informes
- RF-7: EL SISTEMA generará el **Informe de Unidades de Obra**: una fila por asignación (capa de firme o entidad; principal y complementarias) con Capítulo, Unidad Obra, Código, Descripción, Med. Geométrica, Ud.Medición, Densidad, Dotación, **Total = Med. geométrica × Densidad × Dotación** y Unidad; con totales por código; texto, CSV y `ListingTable`.
- RF-8: EL SISTEMA generará el **Informe de Consumos y Emisiones**: para cada fila con factores de ACV, Total × factor para CO₂ (kg), combustible (l), agua (l), energía (MJ y kWh) y residuos (t), con totales.
- RF-9: EL SISTEMA generará el **Presupuesto de Ejecución Material**: Capítulo, Unidad Obra, Código, Descripción, Medición (= Total), Unidad, Precio/Ud. y Total (= precio × medición), subtotales por capítulo y total general; y lo **exportará a BC3** (FIEBDC-3: cabecera, capítulos, conceptos, descomposición y mediciones) legible por un programa de presupuestos.
### CAD
- RF-10: Comandos **`ITUOASIGNAR`** (designa entidades y asigna o quita la unidad de obra con un cuadro: código con buscador en la base, medición, densidad, dotación y complementarias), **`ITUOINFORME`**, **`ITUOCONSUMOS`** y **`ITUOPRESUPUESTO`** (con «Exportar a BC3»); los tres informes toman un segmento `.ITSEG` (capas con unidades de obra, con intervalo y rango de PK como `ITFIRMEMEDIR`) y/o las entidades del dibujo con asignación.
- RF-11: **`ITFIRMECAPAS`** gana la columna y el botón «Unidades de obra…» por capa para asignarlas desde el cuadro de capas.
- RF-12: Panel, `ITAYUDA`, README, `MenuTests` y sonda `ITPRUEBAUO` con vista previa de cada cuadro.

## Requisitos no funcionales
- RNF-1: Sin dependencias nuevas; la configuración (`AppSettings`) gana la sección `UnidadesObra` solo con campos nuevos (ruta de la base BC3 y de la base ACV; por defecto `Config\es\BIM` de MDT si está instalado y, si no, sin base: se pueden escribir códigos a mano).
- RNF-2: Las bases de MDT se leen de su instalación y **no se copian al repositorio**; los ficheros de prueba son sintéticos o se saltan si faltan.
- RNF-3: 10 000 filas de informe en ≤ 2 s.

## Criterios de aceptación y pruebas
1. **Bases reales de MDT:** `BPDGC_nov2016.bc3` y `BCCA_2017_v1.0.bc3` se leen sin errores (recuento de capítulos y conceptos, `202.0020` = «CEMENTO PARA ESTABILIZACIÓN DE SUELOS…», 67,15, t, capítulo conocido) y `acv.csv` da los seis factores de `202.0020` y `211.0000`. Se saltan si no hay MDT.
2. **Cálculo (casos construidos):** Total = medición × densidad × dotación; consumos = Total × factor; presupuesto = precio × medición con subtotales y total; sin factores de ACV la fila no aparece en consumos.
3. **Formatos:** ida y vuelta del `.ITSEC` con y sin unidades de obra (un `.ITSEC` antiguo idéntico byte a byte); ida y vuelta del texto de datos extendidos; el **BC3 exportado se vuelve a leer** con `BC3Reader` y conserva capítulos, conceptos y totales.
4. **Mediciones de capas:** con la sección de Ejemplo10, volumen, superficies y longitud coinciden con `PavementMeasure`/`PavementMediciones`.
5. **BricsCAD V25:** sonda con asignación a una entidad real, informes y BC3; recorrido manual de los cuadros; compila Completa y Mínima; AutoCAD sin probar.

## Decisiones tomadas
- **D-1 (modelo propio, 26/11/2026):** las unidades de obra se guardan en formatos propios de IM-Terra; **no se leen ni escriben** las asignaciones binarias de tcpMDT (`.SEG`, `.SCC`, `.MT`, `.uobras_*`).
- **D-2 (sin oráculo, 26/11/2026):** los informes siguen las definiciones del manual y se comprueban con casos construidos; la **reserva de no haber contrastado con tcpMDT** se declara en la validación.
- **D-3 (alcance):** capas de firme (principal y complementarias; **sin material de solape**) y entidades; quedan fuera los **movimientos de tierras (`.MT`)** y los **taludes de desmonte y terraplén** con unidades de obra.
- **D-4 (almacenamiento):** capas → líneas opcionales del `.ITSEC`; entidades → datos extendidos `IMTERRA_UO` (nombre nuevo, no los heredados).

## Dudas abiertas
1. **Dónde guarda tcpMDT la asignación a entidades** (no se pudo observar); el modelo propio no depende de ello.
2. **Medición «Superficie superior/inferior» y «Unidad»** de las capas: definición propia (ancho horizontal × distancia y 1 por tramo); sin oráculo.
3. **Nombre de la «Unidad Obra»** en el informe (¿el de la capa, el del material o el del resumen BC3?): se usa el de la capa o la entidad.
4. **Estructura exacta del BC3 que acepta cada programa de presupuestos** (Presto, Arquímedes…): se escribe FIEBDC-3/2012 estándar y se comprueba solo con el lector propio y las bases de MDT.
5. **Densidad y dotación por defecto** (1) y su unidad: sin observar.
6. **Tamaño:** si resulta excesivo, partir en **032c1** (bases, modelo, entidades, informes y BC3) y **032c2** (capas desde `ITFIRMECAPAS`, RF-4, RF-6, RF-11).

## Fuera de alcance
Movimientos de tierras (`.MT`) y Diagrama de Masas, taludes con unidades de obra, material de solape, IFC (Pset de unidades de obra y ACV), edición de la base BC3 («Base de Datos de Precios») y de la base ACV, importación de BC3 de proyecto, tablas de presupuesto en IFC.
