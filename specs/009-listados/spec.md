# Spec interna 009 — Listados de puntos y perfiles (ventana, tabla en el dibujo, CSV y texto)

**Estado:** Hecha con reservas (21/11/2026) · **Fase:** F1 · **Depende de:** 001, 016 (hechas) y 020 (lector de `.LON`, hecha) · **Estimación de esta spec interna:** 8-10 días (la 009 de Álvaro es de 5-8; aquí se añaden transversales y el listado de texto) · **Referencia (solo lectura):** `im-terra\specs\009-listados\spec.md`.

## Contexto y objetivo
Hoy IM-Terra saca los puntos (`ITPUNEXP`) y los perfiles (opción «Exportar CSV» de `ITPERLON` e `ITPERTRANS`) únicamente a fichero CSV, y solo en el momento de generarlos. tcpMDT ofrece además **listados presentables**: una ventana de listado, una **tabla en el dibujo** («Rotular Puntos») y un listado impreso. Esta spec añade esos listados de **puntos**, **perfil longitudinal** y **perfiles transversales** con cuatro salidas: **ventana**, **tabla en el dibujo** (nativa, con respaldo de textos y líneas), **fichero CSV** (para Excel) y **listado de texto de ancho fijo** (`.PRN`).

## Lo observado (Paso 0, 21/11/2026) y lo que se sabe
Detalle y capturas en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` §23.
- **[APP] Listar Puntos (tcpMDT 25, BricsCAD V25):** tras la selección de puntos (por nivel, código, cotas, números, grupo, gráfico, capa…; «Todos»), ventana con **Nombre · Nivel · Coord. X · Coord. Y · Coord. Z · Código**, ordenada por nombre, X/Y/Z con **3 decimales y punto**; botones Aceptar, Localizar, Borrar, Editar, Imprimir, Atributos, Ayuda. **No tiene «Exportar…»**. «Imprimir…» abre el **motor de listados** (`Aplitop.Lst.Client`, ventana «IMPRIMIR»; ver abajo).
- **[APP] Rotular Puntos:** diálogo con Elementos (Nombre, Coordenadas X,Y, Códigos, Coordenada Z), Tablas, «Utilizar tablas», Líneas por tabla, Altura Texto (desactivada al usar tabla) y Capa (`TOPO-ROTULOS`); pide el origen. Resultado en BricsCAD: **una `ACAD_TABLE` nativa** de 103 × 5 (título «LISTADO DE PUNTOS», cabecera «Nombre · Coord. X · Coord. Y · Coord. Z · Código», 101 filas con 3 decimales). **BricsCAD admite tablas nativas y tcpMDT las usa en él.** [REF Puntos cap.2 p.43-44]: sin tablas nativas, textos y líneas.
- **[APP] Listar Perfil (`.LON`):** ventana **Distancia · Cota · Parcial · Pendiente · Código**; **la pendiente en tanto por uno con 6 decimales**; el *parcial* y la *pendiente* de cada fila son los del **tramo que empieza en ella** (0,000 → 2,052 m; 45,432 → 45,487: 0,026803). Coincide con `Eje1.LON`. Oráculo reutilizable: `_pruebas\Eje1.LON` y su listado.
- **[APP] Motor de listados (ventana «IMPRIMIR»), observado el 21/11/2026 tras conceder acceso a su ventana:** vista previa paginada («LISTADO DE PUNTOS», «LISTADO DE PERFILES LONGITUDINALES»), perfil de impresión, impresora, papel, márgenes, encabezado/pie, tipografía y los botones **Excel** (un `.xls` de Excel 97-2003 escrito con NPOI: título en B2, cabecera y números como números), **Word**, **.txt** (*Generar archivo de texto* o *Añadir a existente*) y **CAD**. **El listado de texto `.txt` es el oráculo del `.PRN`** (`_pruebas\listados009\listar_puntos_tcpmdt.txt` y `listar_perfil_tcpmdt.txt`): **UTF-8 sin BOM, CRLF, sin fecha**; línea de título con sangría; cabecera; línea de guiones; filas; **cada columna mide lo que su texto más largo (cabecera incluida), con un espacio de separación y otro al final de cada línea**; **tres líneas vacías al final**; los números van **a la derecha** y el texto, según la columna, **a la izquierda (puntos) o a la derecha (el Código del perfil)**; sangría del título = `⌊(ancho − largo del título − 4) / 2⌋` en las dos muestras (16 y 10). **Defecto de tcpMDT, que no se imita:** el listado impreso del perfil añade **dos filas «0.000 0.000 0.000» al principio** (las dos líneas de cabecera `*ruta` del `.LON` leídas como puntos). En la ventana del perfil la **última fila** (121.272 · 51.541) sale con **Parcial y Pendiente vacíos**.
- **[EJEMPLO] `Ejemplo16\Resultados\DOLMENES.PRN`** (informe de compensación, no de puntos): otra muestra del estilo de texto de tcpMDT (título centrado, fecha, guiones, CRLF, ANSI); **no se sigue**: el oráculo es el listado del motor, sin fecha y en UTF-8.
- **[CÓDIGO]** `ITPUNEXP` (`ExportPointsForm`, `PointFile.Write`: campos, separador, decimales, cabecera) y `ProfileExport.WriteLongitudinalCsv/WriteSectionsCsv` ya existen; `IMTerra.Core.Road.LonFile.Read` (spec 020) lee `.LON`. **IM-Terra no guarda el perfil en el dibujo**: se calcula con `ITPERLON`/`ITPERTRANS` (eje + superficie o curvas), por lo que el listado de un perfil sale **de lo calculado en ese momento** o de un `.LON`.
- **[REF] Álvaro:** campos y orden elegidos, tabla dividida en bloques si supera un máximo de filas, números con los decimales y la coma configurados, y la duda CSV/`.xlsx`, tabla nativa/textos.

## Usuarios
Delineantes y técnicos que entregan listados con el plano y los pasan a Excel.

## Historias
- H1: Como técnico quiero listar los puntos de una selección (nombre, X, Y, Z, código) en una ventana, en una tabla del dibujo, en CSV o en texto.
- H2: Como técnico quiero listar un perfil longitudinal (PK, distancia, parcial, cota, desnivel, pendiente, código), calculado con `ITPERLON` o leído de un `.LON`, con las mismas cuatro salidas.
- H3: Como técnico quiero el listado de los perfiles transversales con las mismas salidas.
- H4: Como responsable quiero que la tabla del dibujo funcione en AutoCAD y BricsCAD, con un respaldo si un CAD no admite tablas.

## Requisitos funcionales
- RF-1: CUANDO se pida el listado de puntos (`ITPUNLIST`), EL SISTEMA pedirá la selección (como `ITPUNEXP`: designar o Intro = todos los puntos) y mostrará los campos elegidos (Nombre, X, Y, Z, Código) en el orden elegido, **ordenados por nombre** (numérico si son números). *[APP Listar Puntos; CÓDIGO PointService]*
- RF-2: CUANDO se pida el listado de un perfil longitudinal (`ITPERLIST`), EL SISTEMA aceptará como origen un **fichero `.LON`** o el perfil **recién calculado** por `ITPERLON`, y listará por defecto por fila **P.K., Cota, Parcial, Pendiente y Código** (las columnas del listado de tcpMDT) y, si se eligen, también la **Distancia acumulada** y el **Desnivel** del tramo. *[APP Listar Perfil e IMPRIMIR; REF Álvaro RF-2]*
- RF-3: EL **parcial, el desnivel y la pendiente** de cada fila serán los **del tramo que empieza en esa fila** (como tcpMDT) y **en la última fila quedarán vacíos**; la pendiente irá **en tanto por uno con 6 decimales** o, si se elige, en porcentaje con los decimales configurados. *[APP 23.3 y 23.5]*
- RF-4: CUANDO se pida el listado de perfiles transversales, EL SISTEMA listará por sección y punto: **PK, superficie, desplazamiento, X, Y, Z** (los campos del CSV actual), con las mismas salidas. *[CÓDIGO WriteSectionsCsv; NECESITA ACLARACIÓN: el listado de transversales de tcpMDT no se observó]*
- RF-5: DONDE se elija **ventana**, EL SISTEMA mostrará el listado en una tabla de solo lectura con los botones Copiar al portapapeles, Tabla en el dibujo, Guardar CSV, Guardar texto y Cerrar. *[APP: ventana de tcpMDT; la edición de puntos/PK desde el listado queda fuera]*
- RF-6: DONDE se elija **tabla en el dibujo**, EL SISTEMA pedirá el origen y creará una **entidad de tabla nativa** con título («LISTADO DE PUNTOS», «LISTADO DE PERFIL…»), fila de cabecera y los datos, en una capa propia (por defecto `ITCP-LISTADOS`), con estilo de tabla y altura de texto configurables; si supera las **líneas por tabla** configuradas, la dividirá en varias tablas contiguas. *[APP Rotular Puntos; REF Puntos p.43-44; REF Álvaro RF-3]*
- RF-7: SI el CAD no puede crear tablas nativas (o falla su creación), ENTONCES EL SISTEMA dibujará **textos y líneas** con el mismo contenido y el mismo reparto en tablas, avisando una vez. *[REF Puntos p.44; Riesgo de la ficha]*
- RF-8: DONDE se elija **fichero CSV**, EL SISTEMA escribirá el listado con el **separador y los decimales (punto o coma) elegidos**, cabecera opcional y **UTF-8 con BOM** (para que Excel muestre bien los acentos); los campos vacíos quedan vacíos y los números con los decimales configurados. *[REF Álvaro RF-4, RF-5; CÓDIGO ExportOptions]*
- RF-9: DONDE se elija **listado de texto** (`.PRN`), EL SISTEMA escribirá un fichero de **ancho fijo idéntico al «.txt» del motor de listados de tcpMDT**: línea de título con sangría `⌊(ancho − largo − 4)/2⌋`, cabecera, línea de guiones por columna, filas (cada columna del ancho de su texto más largo, un espacio entre columnas y otro al final de la línea; números a la derecha; texto a la izquierda o a la derecha según la columna), **tres líneas vacías al final**, **CRLF, UTF-8 sin BOM y sin fecha**. *[APP IMPRIMIR; oráculos `listar_puntos_tcpmdt.txt` y `listar_perfil_tcpmdt.txt`]*
- RF-10: EL SISTEMA formateará todos los números de **una misma forma** en las cuatro salidas (mismos decimales; coma o punto decimal según la opción), de modo que la tabla, el CSV y el texto den las mismas cifras. *[REF Álvaro RF-5; APP 3 decimales]*
- RF-11: EL SISTEMA guardará en la configuración (`config.xml`) las opciones del listado (campos y orden, decimales, separador, coma decimal, cabecera, líneas por tabla, altura de texto, capa, estilo de tabla y última carpeta), con los valores por defecto de tcpMDT. *[CÓDIGO AppSettings]*
- RF-12: ADEMÁS de los comandos nuevos, **`ITPERLON` e `ITPERTRANS`** ofrecerán, junto a «Exportar CSV», **«Listado»** con el destino elegido, reutilizando el mismo listado. *[CÓDIGO opciones ExportCsv]*

## Requisitos no funcionales
- **Una sola fuente** para AutoCAD y BricsCAD: la lógica de datos y de formato (columnas, redondeo, CSV, texto, reparto en tablas) va en `IMTerra.Core` **sin CAD** y se prueba con `CoreTests`; el CAD solo dibuja. Si la API de tablas difiere, la diferencia va en `Platform/` (como `ImageHost`), nunca en condicionales del código compartido.
- **Rendimiento:** 10.000 filas en tabla nativa sin bloquear el CAD durante más de unos segundos; el CSV y el texto se escriben en una pasada.
- **Sin dependencias nuevas** (el `.xlsx` queda para otra spec).

## Casos límite
Listados de más de 10.000 filas (reparto en tablas); campos vacíos; puntos sin código o sin cota; nombres no numéricos y repetidos; códigos con espacios, comas o comillas (CSV); decimales 0 y 8; coma decimal con separador «coma» (conflicto: se avisa y se usa punto y coma); `.LON` con una sola fila o con cotas repetidas (parcial 0); perfil sin datos; fichero de destino abierto en Excel (error claro); ruta con acentos y espacios; dibujo sin estilo de tabla; BricsCAD sin API de tablas; altura de texto muy pequeña; unidades distintas de metros.

## Fuera de alcance
- **`.xlsx` nativo** (spec aparte, con su dependencia): la decisión de Samuel es «CSV ahora y `.xlsx` después» (tcpMDT escribe `.xls` con NPOI). También quedan fuera **Word** y el botón **CAD** del motor de listados.
- **Editar** puntos o vértices desde la ventana (el *Editar/Insertar/Borrar* de tcpMDT) y localizar/zoom: otras specs (021 y 006).
- Listados de **rasantes**, comparación de perfiles, catenarias y de otros módulos (en la 009 de Álvaro no están).
- Imprimir por impresora (se usa el visor del sistema sobre el `.PRN`/CSV) e informes con plantillas libres y gráficos.
- Selección avanzada de puntos por nivel/grupo/BDC (spec 010/021): aquí, designación en pantalla o todos.

## Criterios de finalización
1. **Puntos:** el listado de los 101 puntos de `listados009.dwg` en tabla nativa tiene **103 × 5** (título, cabecera y datos) con las **mismas cifras (3 decimales)** que la tabla de tcpMDT y que el CSV y el texto generados.
2. **Perfil:** el listado de `Eje1.LON` da **P.K., Cota, Parcial, Pendiente y Código idénticos** a los de tcpMDT (comparado con `listar_perfil_tcpmdt.txt` **sin sus dos filas «0.000» de cabecera**, incluida la última fila con parcial y pendiente vacíos) y ninguna diferencia en las otras salidas.
3. **Tabla:** en BricsCAD V25 se crea como **`ACAD_TABLE`** y, con el respaldo forzado, como textos y líneas con el mismo contenido y reparto; el reparto en N tablas respeta las líneas por tabla.
4. **CSV y texto:** el CSV se abre sin error en Excel (acentos) y el **listado de texto de puntos y de perfil es idéntico byte a byte** al `.txt` de tcpMDT (el de puntos, sin la columna «Nivel», que IM-Terra no tiene; el de perfil, sin sus dos filas «0.000»); pruebas de `CoreTests` comparan el contenido exacto.
5. `CoreTests` con las pruebas nuevas y las anteriores sin cambios, compilación para BricsCAD sin errores ni avisos y prueba en vivo en BricsCAD V25 (AutoCAD lo comprobará Álvaro).

## Decisiones de Samuel (21/11/2026)
- **Fichero:** **CSV ahora y `.xlsx` después** (el `.xlsx` es otra spec, por la dependencia nueva).
- **Tabla en el dibujo:** **tabla nativa con respaldo de textos y líneas.**
- **Alcance:** puntos, perfil longitudinal **y transversales**.
- **Listado de texto:** **sí**, de ancho fijo estilo `.PRN`.

## Revisión de la propia spec (clarificación)
- **Hueco 1 (RF-3, última fila): RESUELTO (T0.1):** tcpMDT deja el parcial y la pendiente **vacíos** en la última fila.
- **Hueco 2 (RF-4):** el listado de transversales de tcpMDT no se observó; se parte del CSV de IM-Terra. Si Samuel conoce el formato que espera, se ajusta.
- **Hueco 3 (RF-2):** IM-Terra no guarda perfiles en el dibujo: el listado sale de un `.LON` o de lo recién calculado. Queda **fuera** listar un perfil ya dibujado (haría falta guardar sus datos en el dibujo: spec 006/016).
- **Hueco 4 (RF-6/RF-7):** la API de tablas de BricsCAD y la de AutoCAD no son idénticas (celdas, estilo, altura); se mide al empezar (T0 del plan) y se decide si hace falta un `TableHost` por plataforma; la tabla nativa solo se ha comprobado **creada por tcpMDT**, no por código .NET propio.
- **Hueco 5 (RF-9): RESUELTO (T0.1):** el listado de texto de tcpMDT se obtuvo con el botón «.txt» de su ventana IMPRIMIR. Solo hay **dos muestras** (puntos y perfil) y la regla de la sangría del título cuadra con ambas pero no se ha comprobado con otras columnas.
- **Hueco 6 (RF-8):** UTF-8 con BOM frente a ANSI: se elige BOM por los acentos; si Samuel usa Excel que prefiera ANSI, se añade la opción.
- **Choque con la constitución:** ninguno (sin dependencias nuevas ni cambios de formato de proyecto; `config.xml` gana una sección de listados, compatible hacia atrás).

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿el listado de transversales debe tener otro formato que el CSV actual (PK, superficie, desplazamiento, X, Y, Z)?]
- (Ninguna medición pendiente.)
