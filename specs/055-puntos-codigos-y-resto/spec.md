# Spec interna 055 — Puntos ▸ Códigos y resto

**Estado:** Hecha con reservas (04/12/2026; ver `validacion.md`) · aprobada (04/12/2026, «Sí, apruebo»: D-1 a D-7 como se proponían; D-4 cambiado con el plan, P-2) · **Fase:** E2 · **Depende de:** 001 (puntos `ITCP_PUNTO`), 009 (`ITPUNLIST`, `ListingService`), 010 (BDC: `BdcFile`, `BdcLocator`, `CodeMatcher`), 021 (`ChoosePoints`, niveles), 053, 054, 045 (menú) · **Estimación:** M (3 días)

## Contexto y objetivo
Última de las tres specs que completan el menú *Puntos* de MDT25 (053 Crear Puntos, 054 Modificar y localizar, **055 Códigos y resto**). Cubre las seis entradas que quedan: **Clasificar Puntos por Niveles** (hoy «en parte» con `ITPUNNIVEL`, que cambia el nivel a mano), **Asignar Códigos a partir de Polilíneas**, **Listado de Códigos Diferentes…**, **Rotular Puntos…** (hoy «en parte» con `ITPUNLIST`), **Comparación de puntos…** (hoy apunta a `ITPUNCOMP`, que hace otra cosa) e **Insertar Nube de Puntos…**. Con ellas el submenú *Puntos* queda sin pendientes.

## Lo observado y lo que se sabe
[APP] es `Funciones_probadas.md` **§71** (volcados `r0`-`r6`, `r7_coddif.txt`, `r8_comparacion.txt`, `Demo1.pun`, `Demo1_mod.pun` en `_pruebas\puntos_055\`); [REF] es `03_Modulos\Puntos.md` (l. 191, 434, 466-493, 506) y `02_Dialogos\dialogos_PUNTOS.md`; [CÓDIGO] es el repo.
- **[APP] Nivel del punto** = grupo 280 del `PUNTO MDT V5`. BDC usada por tcpMDT: `Config\es\Puntos\MDT.BDC` de la instalación.
- **[APP] Clasificar:** sin preguntas, a todos los puntos. El código se corta en el **primer espacio** (sufijos ` I`, ` F`…), sin mayúsculas, con comodines; en compuestos (`A,B`) manda **el primer componente que está en la BDC**; **sin coincidencia pone el nivel 1** (también a los que estaban en 4); no quita dígitos iniciales (`1BT` → 1). «*n* puntos clasificados» cuenta solo los que **cambian**.
- **[APP] Asignar Códigos a partir de Polilíneas:** cuadro *Sustituir* / *Añadir* y *Tolerancia* (0,010; recordada; ≠ 0 según [REF]); el código es el **nombre de la capa**; solo los puntos a ≤ tolerancia **de un vértice, en planta** (un punto a mitad de tramo no); «*n* códigos asignados». *Añadir* une con «, » y **repite** el código si ya estaba. No toca el nivel.
- **[APP] Listado de Códigos Diferentes:** *N.Puntos*, *Código*, *Existe en BDC*, *Descripción BDC*; separa compuestos, corta en el primer espacio, mayúsculas y **quita dígitos iniciales**; orden alfabético; sin fila para los vacíos; cada aparición cuenta. *Imprimir* (impresora, Excel, Word, `.txt` de ancho fijo), *Añadir a BDC* (fila elegida) y *Añadir Todos a BDC*. **No se vio qué escribe** *Añadir a BDC* (no se pulsó: escribiría en la BDC de la instalación).
- **[APP] Rotular Puntos:** selección de puntos → «Tabla de Puntos»: *Elementos* (Nombre, Códigos, Coordenadas X,Y, Coordenada Z), *Tablas* y *Líneas* (una recalcula la otra), *Utilizar tablas*, *Altura Texto* (solo sin tablas, 1,5), *Capa* `TOPO-ROTULOS` → «Seleccione origen del listado». Con tabla: una tabla del CAD con título «LISTADO DE PUNTOS», cabecera «Nombre / Coord. X / Coord. Y / Coord. Z / Código», filas por nombre con 3 decimales. Sin tabla: textos y líneas (cabecera a 1,5 × altura, filas cada 2 × altura, marco y columnas, sin título), varias tablas una al lado de otra.
- **[APP] Comparación de puntos:** **compara dos ficheros de puntos** (no con la superficie, al contrario de [REF]): «Primer fichero de puntos», «Segundo…» y ventana con *Número P1*, *Número P2*, *Diferencia X/Y/Z*, *Distancia 2D/3D*, *Azimut (g)* (de P1 a P2; NaN si la distancia 2D es 0); una fila por punto del primero, emparejado **por nombre**. Defectos: números vacíos, el punto sin pareja se compara con el primero del otro fichero, los que solo están en el segundo no salen.
- **[APP] Insertar Nube de Puntos:** exige el dibujo guardado; pide el fichero (`*.e57, *.las, *.laz, *.pts…`) y llama a la orden del CAD; BricsCAD V25 enlaza el `.laz` creando `.rcp`/`.rcs` junto a él. Después BricsCAD dejó de responder (coincidió con una llamada del puente: causa sin aclarar). [REF]: formatos por CAD (AutoCAD solo RCP/RCS; BricsCAD E57, PTX, PTS, LAS/LAZ, HSPC).
- **[CÓDIGO]** `BdcLocator` elige la BDC (configurada → la de tcpMDT → una de ejemplo propia `%APPDATA%\IMTerra\Codigos.BDC`; **nunca copia la de tcpMDT**); `BdcFile` solo lee; `CodeMatcher.Resolve` trocea por comas, reconoce sufijos (última palabra) y prefijos numéricos, `Find` con comodines. Nivel de los puntos de IM-Terra en `INGEMISUR_TCP` (`Levels.SetLevel`); `ChoosePoints` (selección, nivel, grupo; Intro = todos). `ITPUNLIST` + `ListingService.DrawTables`: tabla del CAD o textos y líneas, *Líneas por tabla*, capa `ITCP-LISTADOS`. `ITPUNCOMP` compara cotas con la superficie actual y en el menú es también *Análisis de Puntos con Respecto a Superficie*. `PointFile`/`PointFormat` leen ficheros de puntos. No hay escritura de BDC ni nubes de puntos.

## Usuarios
Topógrafos que, tras importar un levantamiento, ponen el nivel de cada punto según su código, codifican puntos dibujando polilíneas por capas, revisan qué códigos han usado los operarios frente a la BDC, rotulan tablas de coordenadas en el plano, comparan dos levantamientos del mismo replanteo o insertan una nube LiDAR de referencia.

## Historias
- H1: Quiero **poner a cada punto el nivel de su código** según la BDC.
- H2: Quiero **dar código a los puntos por los que pasa una polilínea** (el nombre de su capa).
- H3: Quiero **ver los códigos distintos** del trabajo, cuántos puntos tiene cada uno y si están en la BDC, y **añadir a la BDC** los que falten.
- H4: Quiero **rotular en el plano una tabla** con los puntos elegidos.
- H5: Quiero **comparar dos ficheros de puntos** del mismo nombre y ver sus diferencias.
- H6: Quiero **insertar una nube de puntos** en el dibujo desde el menú de puntos.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- RF-1 (**clasificar**): dado el código de un punto y la BDC, el nivel es el de la fila del **primer componente** (separados por comas) que está en la BDC, con el componente cortado en su **primer espacio**, sin mayúsculas y con comodines (`CodeMatcher.Find`), **sin** quitar dígitos iniciales; sin coincidencia, según **D-1**. Devuelve los puntos que cambian [APP §71].
- RF-2 (**códigos por polilíneas**): dado un conjunto de polilíneas (vértices X, Y y nombre de capa), los puntos y una tolerancia > 0, cada punto a ≤ tolerancia **en planta** de algún vértice recibe el nombre de la capa: *Sustituir* lo pone como código; *Añadir* lo agrega al final con «, » **si no está ya** (**D-3**); un punto cercano a vértices de varias capas recibe todas, en el orden de selección. «La tolerancia debe ser distinta de 0» [APP §71] [REF msg 5,1].
- RF-3 (**códigos diferentes**): lista de códigos distintos con nº de apariciones, si existen en la BDC y su descripción: trocea por comas, quita espacios, corta en el primer espacio, mayúsculas y **quita dígitos iniciales**; ignora los vacíos; orden alfabético [APP §71].
- RF-4 (**escritura de BDC**): añade filas a una BDC en el formato de tcpMDT (columnas separadas por tabuladores, como la lee `BdcFile`) sin tocar las que hay; una fila nueva lleva los valores por defecto de **D-4**; no añade un código que ya está [REF cap.2 p.64].
- RF-5 (**comparación de ficheros**): dadas dos listas de puntos, empareja **por nombre** (sin espacios alrededor, sin mayúsculas): por cada punto del primero, en su orden, nombre P1, nombre P2, dX, dY, dZ (P2 − P1), distancia 2D y 3D y azimut en gon de P1 a P2 (0 = +Y, 100 = +X; vacío si la distancia 2D es 0); los que no tienen pareja salen como «solo en el primero» y, al final, los del segundo que no están en el primero como «solo en el segundo» (**D-6**). Con cota ausente, dZ y 3D vacíos [APP §71].
- RF-6 (**rotulación**): reparto en tablas: con *n* filas y *t* tablas, líneas = ⌈*n* / *t*⌉ y, al revés, tablas = ⌈*n* / líneas⌉; columnas según los elementos elegidos (Nombre, Código, X e Y, Z) en ese orden de tcpMDT: Nombre, X, Y, Z, Código [APP §71].

### CAD (`src/IMTerra`)
- RF-7 (`ITPUNCLASIFICAR`, *Clasificar Puntos por Niveles*): toma la BDC de `ITPUNCOD` (`BdcLocator`, dice cuál usa), la selección común (Intro = todos, **D-2**) y aplica RF-1 cambiando solo el nivel; «*n* puntos clasificados»; avisa si no hay BDC.
- RF-8 (`ITPUNCODPOL`, *Asignar Códigos a partir de Polilíneas*): cuadro con vista previa (*Sustituir*/*Añadir*, *Tolerancia* 0,010, recordados) y selección de polilíneas ligeras, 2D y 3D; aplica RF-2 a todos los puntos del dibujo; «*n* códigos asignados». No cambia el nivel.
- RF-9 (`ITPUNCODDIF`, *Listado de Códigos Diferentes…*): ventana con RF-3 (*N. Puntos*, *Código*, *En BDC*, *Descripción BDC*), *Guardar…* (CSV o texto de ancho fijo como el de tcpMDT), *Añadir a BDC* (los elegidos) y *Añadir todos a BDC* (los que no estén) según **D-4**; tras añadir, la columna *En BDC* se actualiza.
- RF-10 (`ITPUNROTULAR`, *Rotular Puntos…*): selección común y cuadro «Tabla de puntos» con vista previa (*Elementos*, *Tablas*, *Líneas* que se recalculan entre sí, *Usar tabla del CAD*, *Altura del texto*, *Capa* `TOPO-ROTULOS`), «Origen del listado (esquina superior izquierda):»; con tabla, tabla(s) del CAD con título «LISTADO DE PUNTOS»; sin ella, textos y líneas como en [APP §71]; reutiliza `ListingService` (**D-5**). Filas por nombre, decimales de `ITPUNLIST`.
- RF-11 (`ITPUNCOMPARAR`, *Comparación de puntos…*): formato de los ficheros (`PointFormat`, recordado), «Primer fichero de puntos» y «Segundo fichero de puntos»; ventana con RF-5 y resumen (emparejados, solo en uno, mayor distancia 3D) y *Guardar…* (CSV o texto). `ITPUNCOMP` sigue como *Análisis de Puntos con Respecto a Superficie* (**D-6**).
- RF-12 (`ITPUNNUBE`, *Insertar Nube de Puntos…*): pide el fichero (filtro de los formatos del CAD en que corre) y llama a la orden de nubes de puntos del CAD con ese fichero (**D-7**); si el CAD no la tiene o no admite el formato, lo dice. La diferencia entre CAD va en `Platform/`.
- RF-13: Las órdenes que cambian el dibujo se deshacen con **un solo `U`** y dicen lo que hacen. Menú: las seis entradas con su orden (*Puntos* sin pendientes); botones en la cinta (glifos Font-GIS comprobados), `ITAYUDA` y README; ajustes recordados en secciones opcionales de `AppSettings`.

## Requisitos no funcionales
- RNF-1: Reglas en el núcleo, probadas en `CoreTests` con los volcados y listados de §71; `INGEMISUR_TCP` no cambia de forma; la configuración gana secciones opcionales.
- RNF-2: **Nunca se escribe en la BDC de la instalación de tcpMDT** (**D-4**); la escritura conserva las filas, el orden y la codificación del fichero.
- RNF-3: 10 000 puntos en *Clasificar*, *Asignar Códigos* (con 100 polilíneas de 100 vértices) y *Listado* en ≤ 2 s; comparar dos ficheros de 100 000 puntos en ≤ 2 s.

## Casos límite
- Punto sin código: *Clasificar* según D-1; no sale en el listado; *Asignar* con *Añadir* deja solo la capa (sin «, » delante).
- Código con espacio delante (`" BT"`): se quitan los espacios (tcpMDT no lo reconoce: no se copia, D-5 de la 054).
- Varios puntos con el mismo nombre en un fichero de *Comparación*: se empareja el primero y se avisa de los repetidos.
- Polilínea con arcos: cuentan sus vértices; polilínea de un solo vértice: se ignora.
- BDC con errores de lectura: se avisa (como `ITPUNCOD`) y se sigue con las filas válidas.
- *Rotular* con 0 elementos marcados: no se deja aceptar.

## Fuera de alcance
- Leer LAS/LAZ/E57 para **crear puntos** o superficies desde la nube (dependencia nueva; posible spec aparte).
- Editar la BDC (*Base de Datos de Códigos…*: lo hace `ITPUNCOD`/spec 010 hasta donde llegue).
- Comparar los puntos del dibujo con un fichero (tcpMDT tampoco lo hace en esta entrada).
- *Imprimir* a impresora, Excel o Word (se guarda CSV o texto, como `ITPUNLIST`).

## Decisiones (propuestas; a aprobar)
- **D-1 Nivel sin coincidencia en *Clasificar*.** tcpMDT pone el nivel 1 (machaca, por ejemplo, un 4 de replanteo puesto a mano). **Propuesta:** opción *Puntos cuyo código no está en la BDC*: **«Dejarlos como están»** (por defecto) o «Poner nivel …» (0-4, 1 como tcpMDT). Alternativa: copiar tcpMDT (siempre 1).
- **D-2 A qué puntos.** tcpMDT clasifica todos sin preguntar. **Propuesta:** la selección común (Intro = todos), como el resto de órdenes de puntos de IM-Terra; con Intro hace lo mismo que tcpMDT.
- **D-3 *Añadir* repetido.** tcpMDT repite el código (`PR_VERTICES, PR_VERTICES`). **Propuesta:** no añadirlo si el punto ya lo tiene (no se copia el defecto). Además, solo **vértices** (como tcpMDT), sin los tramos.
- **D-4 Dónde escribe *Añadir a BDC* y con qué valores.** La BDC en uso puede ser la de la instalación de tcpMDT, que no debe tocarse. **Propuesta:** se escribe en la **BDC propia de IM-Terra** (la configurada o la de ejemplo de `%APPDATA%\IMTerra`); si la que se usa es la de tcpMDT, la orden ofrece **crear una BDC propia** (cuadro de guardar, por defecto `%APPDATA%\IMTerra\Codigos.BDC`) como **copia local de la de tcpMDT más las filas nuevas** y dejarla configurada, avisando de que desde entonces se usará esa. **Cambiado el 04/12/2026 al aprobar el plan (P-2):** la versión anterior («sin copiar la de tcpMDT») dejaba la BDC propia solo con los códigos nuevos; la spec 010 solo prohíbe subir la BDC de tcpMDT al repositorio, y la copia queda en el equipo del usuario. Fila nueva: nivel 1, tipo punto `P`, capa = el código, color 7, elemento `-`, escalas 1, descripción vacía (lo que tcpMDT pone **no se ha observado**). Alternativa: solo guardar las filas en un fichero aparte, sin configurarlo.
- **D-5 *Rotular Puntos*.** **Propuesta:** orden nueva `ITPUNROTULAR` con el cuadro de tcpMDT que reutiliza el dibujo de tablas de `ITPUNLIST`; capa `TOPO-ROTULOS` como tcpMDT. Alternativa: dejar *Rotular Puntos* en `ITPUNLIST` con destino «Tabla» y solo añadir el título y el reparto por número de tablas.
- **D-6 *Comparación de puntos*.** **Propuesta:** orden nueva `ITPUNCOMPARAR` que compara dos ficheros como tcpMDT, **sin sus defectos** (números rellenos, sin parejas falsas, también los que solo están en el segundo); `ITPUNCOMP` queda en *Análisis de Puntos con Respecto a Superficie*.
- **D-7 *Insertar Nube de Puntos*.** **Propuesta:** `ITPUNNUBE` llama a la orden de nubes de puntos del propio CAD (lo mismo que tcpMDT), sin exigir el dibujo guardado salvo que el CAD lo pida; la orden exacta de cada CAD se comprueba en el plan. Alternativa: leer LAS/LAZ con una librería (dependencia nueva) y dibujar puntos: fuera de alcance.

## Criterios de finalización
- `CoreTests`: RF-1 reproduce los niveles de `r1`, `r3` y `r4` (con D-1 en «nivel 1» da exactamente lo de tcpMDT; con «dejarlos» cambia solo lo que tiene fila); RF-2 reproduce `r5` (sustituir, tolerancia 0,1: 110 y 111) y `r6` (añadir, 0,5: 109, 110, 111) salvo la repetición (D-3); RF-3 da las 19 filas de `r7_coddif.txt` con los mismos números; RF-5 da con `Demo1.pun`/`Demo1_mod.pun` las diferencias de `r8_comparacion.txt` en los emparejados (dZ 0,100; dX 0,100 con azimut 100; dZ −0,130), el 8 como «solo en el primero» y el 200 como «solo en el segundo»; RF-4 añade filas que `BdcFile` vuelve a leer igual; RF-6 reparte 101 filas en 2 tablas de 51.
- Sonda `ITPRUEBA055` en BricsCAD V25 con las seis órdenes (vista previa y cuadros dibujados) y pasada en pantalla con aviso, incluida la nube con el `.laz` de `Ejemplo07`.
- Menú *Puntos* sin pendientes; cinta, `ITAYUDA`, README; `MenuTests` al día; un solo `U` por orden.

## Clarificación (revisión propia, 04/12/2026)
- RF-2 con *Sustituir* y un punto junto a vértices de **varias capas**: se propone que el código sea todas, unidas con «, » en el orden de selección (tcpMDT no se probó así).
- RF-7: con D-1 en «Poner nivel», el recuento incluye los puntos sin fila que cambian; con «Dejarlos», solo los que tienen fila y otro nivel.
- RF-10: en tcpMDT la altura solo vale sin tabla (con tabla manda el estilo); se propone que valga en los dos modos, como en `ITPUNLIST`.
- RF-5: el emparejado sin mayúsculas no se ha comprobado en tcpMDT (los nombres de la prueba eran números).
- RF-12 y D-7: la orden de cada CAD, sus formatos y si exige el dibujo guardado se comprueban en el plan; si la de AutoCAD no admite LAS/LAZ, se avisa en lugar de convertir.

## Dudas abiertas
- Qué valores pone tcpMDT a una fila nueva con *Añadir a BDC* (no observado; ver D-4).
- La orden de nubes de puntos de AutoCAD y de BricsCAD y si se puede llamar con el fichero sin cuadro (plan).
- Por qué se colgó BricsCAD tras insertar la nube en tcpMDT (se vigilará en la pasada en pantalla, sin usar el puente mientras calcula).
