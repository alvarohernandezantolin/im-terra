# Spec interna 010 — Dibujo a partir de códigos de punto (líneas, cierres, arcos y símbolos)

**Estado:** Hecha con reservas (21/11/2026) · **Fase:** F2 · **Depende de:** 001 (hecha) · **Estimación de esta spec interna:** 8-12 días (igual que la 010 de Álvaro; aquí entran arcos y las reglas observadas en tcpMDT) · **Referencia (solo lectura):** `im-terra\specs\010-dibujo-por-codigos\spec.md` (Borrador, con dos dudas abiertas que esta spec resuelve con lo observado).

## Contexto y objetivo
En campo cada punto lleva un código (`BT`, `EXP`, `ARBOL`…) y, a veces, una marca de inicio, fin o cierre de línea (` I`, ` F`, ` C`). tcpMDT dibuja con ellos **polilíneas y símbolos** a partir de su **Base de Datos de Códigos (BDC)**, un fichero de texto compartido por todos los proyectos. Esta spec añade el mismo comando a IM-Terra: lee la **misma BDC** (`.BDC` de tcpMDT), agrupa los puntos de IM-Terra por código y dibuja líneas (con cierres y arcos) y bloques, **con las reglas que tcpMDT aplica de verdad** (observadas en BricsCAD V25), para que un gabinete que ya tiene su BDC y sus ficheros de puntos obtenga el mismo dibujo.

## Lo observado (Paso 0) y lo que se sabe
Detalle y volcados en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§12** (oráculo `Demo1.pun` + `MDT.BDC`) y **§24** (21/11/2026: 11 ejecuciones sobre `_pruebas\codigos010\`). Resumen:
- **[APP] Diálogo «Dibujar a partir de Códigos»** (`mdt25_puntos_dibcod`; también ☑ al importar): Punto Inicial/Final, ☐ conjuntos alfanuméricos, ☑ Todos (o un código), ☑ Considerar Sufijos, ☑ Considerar Prefijos, ☑ Borrar Capas, Escala de Bloques (50…50 000, por defecto 1000). Sufijos por defecto: **inicio `I`, final `F`, cierre `C`; arcos: `CI` inicial, `CC` medio, `CF` final, `CP` cierre**. [APP §24; DCL `configcod`]
- **[APP] Reglas con sufijos:** ` I` abre línea; las siguientes del mismo código se añaden aunque no sean consecutivas; ` F` la termina; ` C` la cierra; otro ` I` del mismo código abre otra; **sin ` I` no se inicia línea**; dos ` I` seguidos dejan una línea de 1 punto que no se dibuja; insensible a mayúsculas; los códigos compuestos con coma se tratan por partes; un código fuera de la BDC no dibuja; **cada código real es un grupo propio aunque coincida con el mismo comodín** (`EJE1`/`EJE2`); orden por número de punto; **Z constante → `LWPOLYLINE` con elevación, Z variable → `POLYLINE` 3D**. [APP §24.1]
- **[APP] Sin sufijos:** una polilínea por código con todos sus puntos; con prefijos numéricos, `1CAMINO` y `2CAMINO` forman dos polilíneas en la capa `CAMINO`. [APP §24.2]
- **[APP] Bloques:** `INSERT` en el punto, giro 0, escala = **factor de planta de la BDC × (Escala de Bloques / 1000)**; si no existe: aviso «Bloque '%s' no encontrado» y sigue. [APP §24.1; MSG `puntos.msg` 50]
- **[APP] Arcos:** `CI`, `CC` y `CF` consecutivos dan **dos tramos, cada uno con `bulge = tan(θ/4)` de su ángulo** (CI→CC y CC→CF; con `CC` en el medio, `tan(barrido/8)`), comprobado de 30° a 270° y con `CC` fuera del medio; `CP` cierra repitiendo el primer vértice; **no se dibuja el arco si faltan `CC` o si la cuerda `CI`–`CF` es horizontal** (hipótesis confirmada en T0.2; un punto normal antes de `CI` no lo impide). [APP §24.4, §24.7]
- **[APP] «Borrar Capas»** reemplaza lo dibujado (polilíneas e `INSERT`) pero no tocó una `LINE` ni un `CIRCLE` manuales de esas capas. [APP §24.3]
- **[EJEMPLO] `MDT.BDC`** (19 códigos): tabuladores, CRLF, 13 columnas: código (comodín `*`) · nivel · tipo (`P` bloque de un punto, `L` línea, `2`/`3` bloque de 2/3 puntos) · capa · color · elemento (bloque o tipo de línea) · `-3.000` · `-` · objeto 3D · descripción · 3 escalas. El significado de las columnas 2, 7, 8 y 9 es POR VERIFICAR. [formato_DAT §1.1]
- **[REF] Manual** (Puntos cap.2 p.45-46): bloques `.DWG` independientes en `Planta\<categoría>` del directorio de bloques (usuario o instalación); líneas «polilíneas… capa, color y tipo de línea vienen de la BDC»; ejemplos `PRUEBA.PUN` (`PT I`…`PT F`, `CP I`…`CP C`) y `PRUEBA2.PUN` (`1CAMINO`/`2CAMINO`).
- **[CÓDIGO]** IM-Terra guarda cada punto como bloque `ITCP_PUNTO` con atributos (`PointService.AllPointIds`, `Read` → `PointRecord{Name,X,Y,Z,Code}`) y ya sabe importar `.pun`/CSV (`ITPUNIMP`).

## Usuarios
Delineantes y topógrafos que reciben levantamientos con códigos y quieren el plano de líneas y símbolos sin dibujarlo a mano.

## Historias
- H1: Como delineante quiero que los puntos con un mismo código se unan en líneas, con la capa, el color y el tipo de línea de mi BDC, y que ` I`, ` F` y ` C` abran, terminen y cierren las líneas como en tcpMDT.
- H2: Como delineante quiero que los códigos de bloque pongan su símbolo en el punto, con la escala del dibujo.
- H3: Como delineante quiero arcos con `CI`/`CC`/`CF` y varias líneas del mismo código con prefijo numérico (`1CAMINO`/`2CAMINO`).
- H4: Como responsable quiero repetir el dibujo sin duplicar y saber qué códigos o bloques faltan.

## Requisitos funcionales
- RF-1: EL SISTEMA leerá una **BDC en el formato de tcpMDT** (texto, tabuladores, CRLF; 13 columnas, admitiendo también la antigua de 10; codificación UTF-8 o ANSI detectada por fichero) y construirá la tabla de códigos con, por fila: código (con `?` y `*`), nivel, tipo (`P`, `L`, `2`, `3`), capa, color, elemento (bloque o tipo de línea), grosor, bloque de alzado, objeto 3D, descripción y las tres escalas. Las filas no válidas se ignoran y se informan. *[EJEMPLO formato_DAT §1.1; APP §24]*
- RF-2: EL SISTEMA tomará la BDC de la **ruta configurada** y, si no hay ninguna, buscará la de tcpMDT (`Config\<idioma>\Puntos\MDT.BDC`) y, si tampoco existe, creará en `%APPDATA%\IMTerra\` una BDC de ejemplo propia (códigos genéricos, mismo formato) que el usuario podrá editar a mano. *[Decisión de Samuel; CÓDIGO AppSettings]*
- RF-3: CUANDO se pida dibujar por códigos (`ITPUNCOD`, y la casilla «Dibujar a partir de códigos» de `ITPUNIMP`), EL SISTEMA pedirá el rango de puntos, si usar sufijos, prefijos y conjuntos alfanuméricos, los códigos a procesar («Todos» o uno), borrar capas y la escala de bloques, con los valores por defecto de tcpMDT (sufijos ☑, prefijos ☑, borrar ☑, escala 1000), y trabajará con los puntos de IM-Terra del dibujo (los de `ITCP_PUNTO` o, con `ITPUNIMP`, los recién importados). *[APP §24; DCL `dibcodigos9`; CÓDIGO PointService]*
- RF-4: EL SISTEMA comparará los códigos **sin distinguir mayúsculas de minúsculas**, con `?` (un carácter) y `*` (cualquier cadena), separará los **códigos compuestos por comas** y tratará cada parte por separado; **cada código real** (`EJE1`, `EJE2`) formará su propio grupo aunque casen con la misma fila con comodín; si un código casa con una fila exacta y con un comodín, **gana la exacta** (no observado en tcpMDT: ver Dudas). *[APP §24.1; REF Puntos p.13, 15]*
- RF-5: EL SISTEMA recorrerá los puntos en **orden numérico de su nombre** (los nombres no numéricos, solo con «conjuntos alfanuméricos» o sin rango), sin importar el orden del fichero. *[APP §24.1]*
- RF-6: CUANDO se usen sufijos, EL SISTEMA abrirá una polilínea en el punto con ` I`, añadirá a ella los siguientes puntos de **ese código** (consecutivos o no, ignorando los de otros códigos o sin código), la terminará en el punto con ` F` o en el siguiente ` I` del mismo código, y NO iniciará línea con un punto sin ` I`. *[APP §24.1; REF Puntos p.45-46]*
- RF-7: CUANDO un punto lleve el sufijo de cierre (` C`), EL SISTEMA añadirá el punto y cerrará la polilínea sin repetir el primer vértice. *[APP §24.1]*
- RF-8: CUANDO se desactiven los sufijos, EL SISTEMA dibujará **una polilínea por código** con todos sus puntos en orden, sin interpretar ` I`, ` F` ni ` C`, y con **prefijos numéricos** activados dibujará por separado cada prefijo (`1CAMINO`, `2CAMINO`) en la capa de `CAMINO`. *[APP §24.2; REF Puntos p.45]*
- RF-9: EL SISTEMA dibujará las líneas como **`LWPOLYLINE` con elevación cuando todos sus puntos tengan la misma Z y como polilínea 3D cuando no**, en la capa, con el color y el tipo de línea de la BDC (creando la capa si falta y avisando «Tipo de línea '%s' no cargado» si el tipo no existe), y **no dibujará líneas de un solo vértice**. *[APP §24.1; MSG `puntos.msg` 50]*
- RF-10: CUANDO se usen sufijos y un punto lleve `CI`, el siguiente `CC` y el siguiente `CF` (consecutivos en su código), EL SISTEMA sustituirá esos tres vértices por un **arco por tres puntos** representado como dos tramos de la polilínea, cada uno con su propia curvatura (`CI→CC` y `CC→CF`, `bulge = tan(θ/4)` del ángulo θ que subtiende el tramo; con `CC` en el medio del arco da `tan(barrido/8)` en los dos; positivo antihorario) *[T0.2: comprobado con `CC` fuera del medio]*; el sufijo `CP` cerrará la línea **repitiendo el primer vértice**. *[APP §24.4; REF Puntos p.45-46]*
- RF-11: PARA los códigos de tipo `P` con bloque, EL SISTEMA insertará el bloque en el punto, **giro 0**, en la capa de la BDC, con escala = **factor de planta × (escala de bloques / 1000)**; el bloque se tomará del dibujo si ya está definido y, si no, del fichero `<nombre>.dwg` buscado en la **carpeta de bloques configurada** (y, si existe, en la de tcpMDT `Bloques\<idioma>\Planta\**`); si no se encuentra, avisará «Bloque '%s' no encontrado (código '%s')» y continuará sin él. *[APP §24.1; REF Puntos p.45; EJEMPLO formato_DAT §1.1]*
- RF-12: SI los puntos no entran en el rango o su código no está en la BDC, ENTONCES EL SISTEMA no dibujará nada para ellos y al final **informará** de los códigos sin definición con su número de puntos, de los bloques no encontrados y del número de líneas, cierres, arcos y bloques dibujados. *[APP §12; Álvaro RF-5]*
- RF-13: DONDE «Borrar capas» esté marcado, EL SISTEMA borrará antes **solo las polilíneas e inserciones de las capas de los códigos procesados, incluidas las dibujadas a mano** (no líneas, círculos ni otras entidades manuales; **sí** las polilíneas manuales, como tcpMDT, T0.2) y volverá a dibujarlas; sin marcar, acumulará. *[APP §24.3; decisión de Samuel «como tcpMDT»]*
- RF-14: EL SISTEMA guardará en `config.xml` las opciones (ruta de la BDC, carpeta de bloques, sufijos configurables `I`/`F`/`C`/`CI`/`CC`/`CF`/`CP`, sufijos y prefijos activados, borrar capas, escala de bloques, última carpeta) y mostrará un diálogo de opciones **con vista previa** que dibuje las líneas, cierres y arcos con los parámetros elegidos. *[CÓDIGO AppSettings; AGENTS.md]*
- RF-15: EL SISTEMA añadirá el comando **`ITPUNCOD`** a `GeneralCommands.Commands` (ITAYUDA), un botón «Códigos» en el panel Puntos de la cinta y del menú (`CommandTable`) y su fila en el README. *[AGENTS.md; spec 033]*
- RF-16: CON nubes de **decenas de miles de puntos**, EL SISTEMA agrupará y construirá las líneas en tiempo O(n log n) y dibujará en una sola transacción. *[REF Álvaro RNF]*

## Requisitos no funcionales
- **Una sola fuente** para AutoCAD y BricsCAD: lectura de la BDC, coincidencia de códigos, agrupación, sufijos, cierres, arcos y reglas de tipo de entidad van en `IMTerra.Core` (carpeta `Codes`), **sin CAD**, y se prueban con `CoreTests`; el CAD solo crea capas, entidades y bloques (diferencias, si las hubiera, en `Platform/`).
- **Sin dependencias nuevas** ni cambios de formato (el `.BDC` es el de tcpMDT, de solo lectura; `config.xml` gana una sección, compatible hacia atrás).
- La BDC de tcpMDT es un fichero de configuración de una aplicación comercial: **no se copia al repositorio**; los tests la leen de `_pruebas` (variable `ITCP_PRUEBAS25`) y la BDC de ejemplo de IM-Terra es propia.

## Casos límite
Puntos sin número o sin código; códigos con espacios, minúsculas, comas o comillas; el mismo nombre repetido; fila de la BDC con menos columnas o con tipo desconocido; **`bloque` o `tipo de línea` inexistentes**; capa con caracteres no válidos; línea de 1 vértice; ` F` sin ` I` previo; ` C` con menos de 3 vértices; `CI`/`CF` sin `CC` o `CC` fuera del arco (tcpMDT no lo dibujó o no se probó); tres puntos de arco alineados (radio infinito → tramos rectos); Z variable que cambia entre vértices; BDC de Brasil de 10 columnas; rango invertido; 50 000 puntos; ejecutar dos veces; dibujo sin puntos.

## Fuera de alcance
- **Editor de la BDC** (diálogo «Base de Datos de Códigos…»): se edita a mano; spec aparte si se quiere.
- **Clasificar puntos por niveles** con la BDC, «Listado de códigos diferentes» y «Expandir códigos» (otras funciones del módulo).
- **Tipos `2` y `3`** (bloque de 2 y 3 puntos): se informa «tipo no soportado»; falta observar su geometría (tcpMDT descartó «Dibujo de bloque… en puntos %s y %s» y no se vio un caso bueno), y el tipo **Área** con trama.
- **Bloques de alzado y objetos 3D** de la BDC (columnas 9 y 10) y los factores de alzado/3D.
- Códigos de otros fabricantes (formatos propietarios) y la edición de la configuración de sufijos de tcpMDT (aquí se configuran en IM-Terra).

## Criterios de finalización
1. **Demo1:** con `Demo1.pun` (importado con `ITPUNIMP`) y `MDT.BDC`, IM-Terra dibuja **las mismas entidades que tcpMDT** (§12): 3 `BT` + 1 `EXP` + 1 `LBI` + 1 `LBD` y 1 `ARBOL` + 3 `CAS`, con los mismos vértices (el oráculo de vértices se vuelca en T0 del plan).
2. **Reglas con sufijos:** con `codigos_prueba.pun` el dibujo de IM-Terra coincide con los volcados de tcpMDT `salida_2_sin_sufijos.txt` (sin sufijos y con prefijos), `salida_3_alfanumericos.txt` y `salida_1_todo_por_defecto.txt` (con sufijos: `BT`×3, `CT` cerrada con elevación 5, `EJE1` 3D con 3 vértices, `LBI`/`LBD` intercaladas, `AT` con dos ` I`, `CAMINO` en orden numérico) y `salida_11_rango40_135_escala500.txt` (rango y escalas 0,5/5), **vértice a vértice y bloque a bloque**.
3. **Arcos:** `arcos2_prueba.pun` y `arcos3_prueba.pun` dan los **bulges** de `salida_7` y `salida_8` (0,0655 a 0,6682 y 0,4142 con `CP`), con tolerancia 10⁻⁴; los 3 casos que tcpMDT no dibuja se documentan como diferencia.
4. **BDC:** la `MDT.BDC` instalada se lee sin errores (19 códigos) y la de 10 columnas de Brasil también.
5. **Informe:** los códigos sin definición (`XXX`, `CMI`…) y el bloque `prueba` (tipos 2/3) salen en el informe.
6. `CoreTests` con las pruebas nuevas y las anteriores sin cambios, compilación para BricsCAD sin errores ni avisos y prueba en vivo en BricsCAD V25 (AutoCAD lo comprobará Álvaro).

## Decisiones de Samuel (21/11/2026)
- **Tabla de códigos:** leer el **`.BDC` de tcpMDT** (ruta configurable, editable a mano; diálogo de edición después).
- **Inicio/fin de línea:** **igual que tcpMDT** (` I`, ` F`, ` C`, sufijos configurables; con y sin sufijos; prefijos numéricos).
- **Arcos:** **incluir** (regla observada; se documentan las diferencias).
- **Volver a ejecutar:** **como tcpMDT** («Borrar capas», sin marcar acumula).

## Revisión de la propia spec (clarificación)
- **Hueco 1 (RF-10): RESUELTO (T0.2).** tcpMDT **no dibuja el arco cuando la cuerda `CI`–`CF` es horizontal** (4 de 4 casos; probable defecto); un punto normal antes de `CI` no lo impide, y con `CC` fuera del medio cada tramo lleva su propio `bulge`. IM-Terra dibujará el arco siempre que haya `CI`, `CC`, `CF` consecutivos; la diferencia (cuerda horizontal) queda documentada.
- **Hueco 2 (RF-4): NO MEDIBLE** con la `MDT.BDC` instalada (ningún código casa a la vez con una fila exacta y con un comodín) sin editar la BDC o la configuración de tcpMDT; se mantiene «gana la exacta» como decisión propia.
- **Hueco 3 (RF-5): PARCIAL (T0.2).** Con sufijos, los conjuntos (`A…`, `B…`, numéricos) **no se cruzan**; sin sufijos y con ☑ alfanuméricos el comportamiento de tcpMDT sigue **sin concluir** (con rango `A1`–`B2` solo dibuja `A`). IM-Terra: conjuntos por prefijo de letras y nunca una línea cruza conjuntos; sin la opción solo entran nombres numéricos en un rango.
- **Hueco 4 (RF-8): RESUELTO (T0.2).** `1CAMINO I`…`1CAMINO F` y `2CAMINO I`… con sufijos forman **dos polilíneas** (una por prefijo; ` F` solo termina su grupo).
- **Hueco 5 (RF-13): RESUELTO (T0.2).** «Borrar capas» borra **también las polilíneas dibujadas a mano** en esas capas (no `LINE` ni `CIRCLE`); IM-Terra igual, y lo avisa en la ayuda y el diálogo.
- **Hueco 6 (RF-11):** `Arbol.dwg`/`Cas.dwg` viven en `Bloques\es\Planta\Vegetacion|Varios` de tcpMDT; sin tcpMDT hace falta una **carpeta de bloques** propia. Habrá que decidir con el gabinete de dónde salen.
- **Hueco 7 (RF-1):** el significado de las columnas 2 (nivel), 7, 8 y 9 de la BDC no está confirmado; se leen y conservan pero **no se usan** para dibujar (el nivel sí lo usará la futura «Clasificar por niveles»).
- **Hueco 8 (RF-9):** el grosor de la BDC (columna 7, `-3.000`) no se observó en las entidades: se dibujan sin grosor (`PorCapa`).
- **Choque con la constitución:** ninguno (sin dependencias ni cambios de formato de proyecto).

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿de dónde salen los bloques `.dwg` (carpeta propia del gabinete o la de tcpMDT)? RF-11, hueco 6]
- [NECESITA ACLARACIÓN: ¿existe una BDC propia del gabinete distinta de `MDT.BDC` (V-08)? Si no, se parte de la de tcpMDT.]
- (Los huecos medibles se midieron en T0.2: quedan sin concluir la prioridad exacta/comodín y los conjuntos alfanuméricos sin sufijos.)
