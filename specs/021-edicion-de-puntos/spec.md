# Spec interna 021 — Edición y utilidades de puntos

**Estado:** Hecha con reservas (21/11/2026) · **Fase:** F2 · **Depende de:** 001 (hecha), 009 y 010 (hechas) · **Estimación:** 8-12 días (M) · **Referencia de Álvaro:** no existe spec de Álvaro para esta función (se redacta aquí desde lo observado en tcpMDT).

## Contexto y objetivo
Hoy IM-Terra importa y exporta puntos, los lista (009) y dibuja con sus códigos (010), pero **no permite editarlos**: para cambiar una cota, un código o la numeración hay que reimportar. tcpMDT 25 tiene un grupo de utilidades que el gabinete usa a diario. Esta spec añade a IM-Terra **las mismas operaciones de edición, con las mismas reglas observadas**, sobre los puntos `ITCP_PUNTO`, y añade lo que tcpMDT guarda en cada punto y IM-Terra no (**nivel**) y los **grupos** de puntos, para que un gabinete obtenga los mismos resultados sin la llave.

## Lo observado (Paso 0) y lo que se sabe
Detalle y volcados en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§25** (21/11/2026, `_pruebas\puntos021\`, tcpMDT 25 en BricsCAD V25.2 con `Demo1.pun`, 101 puntos).
- **[APP] Selección común** («Selección de Puntos»): por nivel, código, cotas, números, grupo, gráfico, capa, polilínea, área, desarrollo, atributo adicional, última selección; «todos»; invertir. [§25.1]
- **[APP] Cambiar cotas:** absoluta o relativa (por defecto relativa); relativa +2,5 suma 2,5 a la Z. [§25.3]
- **[APP] Códigos:** añadir al **primero o último** con separador opcional (`,`): `""`→`PT`, `ALB`→`ALB,PT`, `ALB I`→`ALB I,PT`; **quitar** devuelve el código exacto anterior. [§25.4]
- **[APP] Nivel:** 0 Por_defecto, 1 Relleno, 2 Rotura, 3 Información, 4 Replanteo; en tcpMDT está en el punto (código de grupo 280). [§25.1, §25.5]
- **[APP] Capa por código:** el **primer componente del código antes de coma o espacio**; sin código, la capa `PUNTOS`; se crean las capas que falten. [§25.5]
- **[APP] Renumerar:** con «respetar saltos» `nuevo = nuevoInicio + (viejo − inicial)`; sin respetarlos, correlativo `nuevoInicio + i·incremento` en el orden antiguo. [§25.6]
- **[APP] Filtrar:** distancia mínima 2D (opción 3D), borrar o cambiar capa; con 0,5 m en Demo1 quedan 97 de 101 y **se conserva el punto de número menor** de cada pareja. [§25.2]
- **[APP] Girar:** ángulo en **gradianes, sentido horario**, alrededor de un origen; **Trasladar:** planimétrico por defecto, desplazamiento relativo o absoluto. [§25.7]
- **[APP] Mezclar al importar:** los puntos con **nombre repetido se descartan sin avisar**; los de **coordenadas repetidas se rechazan y se informan** («Coordenada existente en el dibujo»); los existentes no cambian. [§25.8]
- **[APP] Interpolar:** `Número` = n puntos estrictamente entre los extremos, Z lineal, código «Interpolado», nombres tras el máximo; **rejilla**: el borde lejano no entra, numeración por filas, código y nivel dados. [§25.9]
- **[APP] Grupos:** objeto `Grupo MDT v5` en un diccionario, con el **nombre y los números de punto**; el campo admite rangos que se expanden a los puntos existentes. [§25.1]
- **[APP] En pendiente (§25.11):** plano inclinado por el punto de partida, pendiente en % con signo a lo largo de la dirección de la primera coordenada; no usa la superficie; código `Insertado`.
- **[APP] Comparar con la superficie (§25.12):** tabla Núm., X, Y, Z, Cota Sup., Z − CS; fuera de la superficie «--»; sin resumen.
- **[APP] Casos adicionales (§25.13):** cota de la superficie (Z = cota de la superficie, el punto fuera no cambia), cambiar códigos (sustituye el código completo), filtro 3D y «Cambiar capa» (mueve los eliminados a una capa elegida), traslado absoluto con Z (destino − origen), giro absoluto/relativo con ángulo de referencia (giro = Ángulo − Referencia) y origen por punto; aviso «La superficie no reflejará los cambios».
- **SIN OBSERVAR (fuera de la 021):** giro 3D, clasificar por niveles, mover y puntos disponibles. [§25.13]
- **[CÓDIGO]** IM-Terra guarda cada punto como bloque `ITCP_PUNTO` (atributos `NUMERO`, `COTA`, `CODIGO`) con XData `INGEMISUR_TCP` (tipo `PUNTO`, nombre, ¿tiene Z?, Z, código); `PointService.Read/AllPointIds/Insert/NextNumber`, `PointRecord{Name,X,Y,Z,Code}`; `ITSUPZ` da la cota de la superficie activa; `Core` ya tiene `PointFile`, `CodeMatcher` y `PointSelector` (rango y orden numérico).

## Usuarios
Delineantes y topógrafos que corrigen un levantamiento (cotas, códigos, capas, numeración), lo depuran (duplicados cercanos), lo giran o trasladan a otro sistema y completan con puntos creados (interpolados, en rejilla, en pendiente) o comparan con una superficie.

## Historias
- H1: Como delineante quiero cambiar la cota, el código, la capa y el nivel de un conjunto de puntos elegido por número, código, nivel, grupo, capa, cota o ventana.
- H2: Como delineante quiero renumerar y filtrar (quitar puntos casi iguales) y mezclar un fichero nuevo sin pisar lo que ya hay.
- H3: Como topógrafo quiero girar y trasladar puntos con los mismos ángulos (gradianes) que tcpMDT.
- H4: Como delineante quiero crear puntos interpolados, en rejilla y en pendiente y comparar los puntos con la superficie.
- H5: Como responsable quiero guardar grupos de puntos y poder seleccionarlos por su nombre.
- H6: Como usuario quiero poder deshacer cada operación con el comando de deshacer del CAD.

## Requisitos funcionales
- RF-1: EL SISTEMA ofrecerá una **selección común de puntos** ITCP (en el núcleo, sin CAD): por **números** (lista y rangos `a-b`, que se expanden a los puntos existentes), por **código** (comparación sin distinguir mayúsculas, `?` y `*`, y partes separadas por comas), por **nivel**, por **grupo**, por **capa**, por **rango de cotas**, por **ventana o selección gráfica**, **todos**, **invertir** y **última selección**; y la contará («n puntos seleccionados de N»). *[APP §25.1; CÓDIGO CodeMatcher, PointSelector]*
- RF-2: CUANDO se cambie la cota, EL SISTEMA aplicará **cota absoluta** (todos los seleccionados al valor escrito) o **relativa** (suma, por defecto), actualizará `COTA`, la XData y la posición Z (si el punto se dibuja en 3D) y dejará sin cambios los puntos sin Z en la relativa. Con «**cota de la superficie**» (activa solo con superficie) cada punto tomará **Z = cota de la superficie en su X, Y (+ el valor relativo)** y **un punto fuera de la superficie no cambiará**. *[APP §25.3, §25.13; CÓDIGO ITSUPZ]*
- RF-3: EL SISTEMA añadirá un código al **primero o último** lugar del código de cada punto, con separador opcional (por defecto `,`), exactamente como en §25.4 (un código vacío queda solo con el nuevo; sin separador se concatena tal cual); **quitará** un código (la parte exacta, sin distinguir mayúsculas, recomponiendo el resto sin separadores sobrantes) y **sustituirá** el código completo de todos los seleccionados por el elegido (sin mezclar con el anterior). El código se podrá elegir de la BDC, de los códigos del dibujo o escribir. *[APP §25.4, §25.13]*
- RF-4: EL SISTEMA cambiará la capa de los puntos seleccionados a una **capa elegida** o a **la capa de su código** (primer componente antes de coma o espacio; sin código, la capa `PUNTOS` configurada), creando las capas que falten y **sin tocar las capas con nombre no válido** (se informa). *[APP §25.5; CÓDIGO CadUtil.EnsureLayer, CleanSymbolName]*
- RF-5: EL SISTEMA guardará el **nivel** de cada punto (0 Por_defecto, 1 Relleno, 2 Rotura, 3 Información, 4 Replanteo; por defecto 0) **en la XData `INGEMISUR_TCP` del punto, añadido al final** (los puntos sin ese dato valen 0 y las versiones anteriores siguen leyendo el resto), lo permitirá **cambiar** y **seleccionar por él** (RF-1), y lo mostrará en los listados de la 009. *[APP §25.5; decisión de Samuel «Código, niveles y grupos»; propuesta de almacenamiento: ver Decisiones]*
- RF-6: EL SISTEMA gestionará **grupos de puntos**: crear, editar, borrar y listar grupos con nombre único, guardados **en el dibujo** como un diccionario `ITCP_GRUPOS` (un registro por grupo con su nombre y los nombres de punto), sin marcar los puntos; un grupo se usará en RF-1; si se renumera o borra un punto, el grupo se **actualiza** (renumerar) o **pierde** ese punto (borrar). *[APP §25.1; propuesta de almacenamiento: ver Decisiones]*
- RF-7: EL SISTEMA renumerará un rango de puntos con **nuevo inicio**, **respetar saltos** (`nuevo = nuevoInicio + (viejo − inicial)`), **incremento** (correlativo en el orden numérico antiguo cuando no se respetan saltos) e **ignorar alfanuméricos**; **avisará si el resultado repite un nombre** existente fuera del rango y **no aplicará nada** en ese caso (mejora sobre tcpMDT, que no se probó); actualizará los grupos (RF-6). *[APP §25.6]*
- RF-8: EL SISTEMA filtrará los puntos con una **distancia mínima** (2D o 3D) y **borrará** los sobrantes o los **moverá a una capa elegida** (lista de capas o nueva); de cada conjunto de puntos más cercanos que la distancia **conservará el de menor número** (3D: con 20,05 m sobre una rejilla de 20 m con Z variable sobreviven los vecinos cuya distancia 3D supera el umbral), informará «n puntos, m eliminados, k válidos» y permitirá **comprobar sin aplicar**. *[APP §25.2, §25.13; desempate por número o por orden de creación: ver Dudas]*
- RF-9: CUANDO se importe con la operación **Mezclar** (casilla en `ITPUNIMP`), EL SISTEMA añadirá solo los puntos cuyo **nombre y coordenadas no existan**, no modificará los existentes e **informará**, con su razón, de los descartados por «nombre existente» y por «coordenada existente en el dibujo» (tcpMDT informa solo el segundo; mostrar los dos es una mejora). *[APP §25.8]*
- RF-10: EL SISTEMA girará los puntos seleccionados alrededor de un **origen** (coordenadas o **punto** por su nombre, que queda fijo) en **gradianes y sentido horario**: en modo **Absoluto** el giro es el ángulo escrito; en modo **Relativo** (por defecto) el giro es **Ángulo − Ángulo de referencia**; conserva Z y el resto de datos y recoloca los atributos. *[APP §25.7, §25.13]*
- RF-11: EL SISTEMA trasladará los puntos con un **desplazamiento relativo** (X, Y y, solo si se desactiva «solo planimétrico» —activado por defecto—, Z) o **absoluto** (desplazamiento = coordenadas de destino − coordenadas de origen; con Z si «solo planimétrico» está desmarcado, p. ej. (10, 10, 100) → (1010, 2010, 105) = (1000, 2000, +5)). *[APP §25.7, §25.13]*
- RF-12: EL SISTEMA creará puntos **interpolados** entre dos puntos por **número** (n puntos estrictamente entre los extremos), **distancia**, **incremento de distancia**, **cota**, **incremento de cota** o **coordenadas designadas**, con Z lineal, código por defecto «Interpolado», nivel elegido y nombres a continuación del mayor nombre numérico; informará de la distancia y las cotas de los extremos. *[APP §25.9]*
- RF-13: EL SISTEMA creará puntos **en rejilla** rectangular o triangular entre dos esquinas (o esquina y dirección X) con intervalos X/Y, **sin incluir el borde lejano**, numeración por filas (o en zigzag), nombre inicial, código, nivel y cota **constante o de la superficie**. *[APP §25.9]*
- RF-14: EL SISTEMA insertará puntos **en pendiente** a partir de un punto de partida (señalado o por su número) y una **pendiente en % con signo**: la primera coordenada indicada define la dirección u y cada punto nuevo (nombre = primer libre, código `Insertado`, nivel 0) toma `Z = Z₀ + pendiente·((P − P₀)·u)`; **no usa la superficie**; una coordenada que ya existe se rechaza con «coordenadas repetidas» y el comando sigue pidiendo puntos hasta Intro. *[APP §25.11]*
- RF-15: EL SISTEMA **comparará** los puntos seleccionados con la superficie activa y mostrará una **tabla «Diferencia de Cotas»** con, por punto y en orden de numeración, Núm., X, Y, Z, Cota Sup. y **Z − CS (cota del punto menos cota de la superficie, 3 decimales)**; un punto fuera de la superficie se lista con «--» en las dos últimas columnas; permitirá **imprimir y exportar** la tabla (con la 009) y, **como mejora sobre tcpMDT**, añadirá un resumen (máximo, mínimo, media y puntos fuera); sin superficie dirá «No hay superficie». *[APP §25.12]*
- RF-16: CADA operación que modifique el dibujo se ejecutará en **una sola transacción** con **un único paso de deshacer** del CAD, y **no tocará** el bloque `ITCP_PUNTO`, sus atributos visibles ni su XData salvo los campos que cambia; los puntos que no sean `ITCP_PUNTO` se ignoran. Si hay una **superficie activa** al mover puntos (importar, trasladar, girar, cambiar cota, renumerar…), avisará de que la superficie **no refleja los cambios** y la **conservará** (tcpMDT pregunta si destruirla; aquí no se destruye). *[AGENTS.md; §25.13; mejora sobre tcpMDT, que no deshace (§25 intro)]*
- RF-17: EL SISTEMA añadirá los comandos `ITPUNCOTA`, `ITPUNCODIGO`, `ITPUNCAPA`, `ITPUNNIVEL`, `ITPUNGRUPO`, `ITPUNRENUM`, `ITPUNFILTRO`, `ITPUNGIRAR`, `ITPUNTRASL`, `ITPUNINTERP`, `ITPUNREJILLA`, `ITPUNPEND` y `ITPUNCOMP` a `GeneralCommands.Commands` (ITAYUDA), botones en el panel Puntos de la cinta y del menú (`CommandTable`) y filas en el README; **mezclar** es una opción de `ITPUNIMP`. *[AGENTS.md; spec 033]*
- RF-18: LOS diálogos de las operaciones llevarán **vista previa** donde proceda (rejilla, interpolación, giro, traslado y filtro muestran el resultado en el dibujo antes de aplicar) y guardarán sus últimos valores en `config.xml` (sección nueva, compatible hacia atrás). *[AGENTS.md]*
- RF-19: CON nubes de **decenas de miles de puntos**, EL SISTEMA seleccionará, filtrará (búsqueda por rejilla espacial, no O(n²)) y editará en una sola transacción. *[Rendimiento de la 010]*

## Requisitos no funcionales
- **Una sola fuente** para AutoCAD y BricsCAD: la selección, los cálculos (cotas, códigos, renumeración, filtro, giro, traslado, interpolación, rejilla, pendiente, comparación) y el modelo de grupos van en `IMTerra.Core` (carpeta `PointEdit`) **sin CAD**, y se prueban con `CoreTests`; el CAD solo lee y escribe entidades, XData y diccionarios con la API común (diferencias en `Platform/`).
- **Sin dependencias nuevas.** Cambio de **formato de datos compatible hacia atrás**: el nivel se añade al final de la XData existente y los grupos usan un diccionario nuevo; no se renombra nada heredado (`ITCP_*`, `INGEMISUR_TCP`). `config.xml` gana una sección.
- Los volcados de tcpMDT de `_pruebas\puntos021\` son datos de prueba (sin datos reales de proyecto).

## Casos límite
Selección vacía; puntos sin Z o sin código; nombres no numéricos y repetidos; renumeración que repite nombres; rango inicial > final; incremento 0 o negativo; ángulo 0, 400 gon o negativo; giro con origen sobre un punto; traslado 0; filtro con distancia 0 o enorme, con puntos idénticos y con tres puntos en cadena (A–B y B–C cercanos); interpolar entre dos puntos iguales o con número 0; rejilla con esquinas coincidentes, intervalo mayor que el lado o esquinas en orden inverso; capa con caracteres no válidos o bloqueada; código con comas, espacios y minúsculas; grupo vacío o con puntos que ya no existen; dibujo sin superficie; 50 000 puntos; deshacer tras cada operación.

## Fuera de alcance
- **Clasificar puntos por niveles con la BDC** (no se observó cómo usa tcpMDT la columna de nivel de la BDC) y «Listado de códigos diferentes».
- **Giro 3D** (`mdt25_puntos_giro_3d`), **Mover puntos**, **Puntos disponibles**, hipervínculos, atributos adicionales y selección por polilínea/área/desarrollo (se podrán añadir después; la selección por ventana cubre el uso común).
- **Entidades `PUNTO MDT V5`** de tcpMDT: IM-Terra edita solo sus puntos `ITCP_PUNTO` (V-04).
- Edición de mallas y curvas (022) y topografía de campo (025).

## Criterios de finalización
1. **Cotas, códigos, capa y nivel:** sobre `Demo1.pun` importado con `ITPUNIMP`, las operaciones de §25.3-§25.5 dan **los mismos valores que los volcados de tcpMDT** (`p2…p6`): Z+2,5; `PT` al último con coma y su retirada exacta; capa por primer componente del código; nivel 3.
2. **Renumerar:** los dos casos de §25.6 (`p7` respetando saltos, `p8` correlativo con incremento 10) dan los mismos nombres que tcpMDT.
3. **Filtrar:** con 0,5 m 2D sobre Demo1: **101 → 97**, eliminados 99, 96, 94 y 92 (`p1`).
4. **Girar y trasladar:** los volcados `p9` (90 gon alrededor de (250, 250)) y `p10` (relativo (10, −5)) se reproducen con tolerancia 10⁻³.
5. **Mezclar:** `mezcla_prueba.pun` añade solo el 7000, informa el 7001 (coordenada existente) y los nombres 5 y 15, y no modifica nada (`p13`).
6. **Crear:** interpolar `Número = 3` y rejilla (0,0)-(30,20) a 10 × 10 dan los puntos de `p11` y `p12`.
7. **Grupos:** crear `G1` = `5-35` expande a los puntos existentes (`p15`), se selecciona y se actualiza al renumerar.
8. **Pendiente y comparación:** con el punto 15 de `plano_prueba` y 5 %, los puntos de `p16b`–`p16d` (p. ej. (45, 45) → 106,354; (25, 35) → 105,293; −5 % en (47, 47) → 105,505). La comparación con la superficie: la tabla de `plano_prueba` (puntos 37-47: −1,500, +1,500, −1,500, −0,793, −0,396, +1,043, −1,482, +0,714, −1,545, +1,545 y el 47 fuera con «--»).
9. **Deshacer:** cada operación se deshace de una vez en BricsCAD V25.
10. `CoreTests` con las pruebas nuevas y las anteriores sin cambios, compilación para BricsCAD sin errores ni avisos y prueba en vivo en BricsCAD V25 (AutoCAD lo comprobará Álvaro).

## Decisiones de Samuel (21/11/2026)
- **Alcance:** las cuatro familias: (1) cambiar cota, código y capa; (2) renumerar, filtrar y mezclar; (3) girar y trasladar; (4) crear (interpolar, rejilla, en pendiente) y comparar con la superficie.
- **Niveles y grupos:** se necesitan («Código, niveles y grupos»).

## Decisiones propuestas por mí (para tu visto bueno al aprobar)
- **D-A Dónde se guarda el nivel:** en la **XData `INGEMISUR_TCP` del propio punto**, un entero al final (por defecto 0). Alternativa descartada: atributo nuevo en el bloque (rompería bloques ya dibujados).
- **D-B Dónde se guardan los grupos:** **diccionario `ITCP_GRUPOS`** del dibujo, un registro por grupo con nombre y nombres de punto, igual que tcpMDT (objeto en un diccionario, puntos por número). Alternativa descartada: marcar cada punto (cambiaría el punto y se perdería al editarlo con otras herramientas).
- **D-C Avisos de más que tcpMDT:** informar también los nombres repetidos al mezclar y no aplicar una renumeración que cree nombres repetidos.
- **D-D Deshacer:** un solo paso por operación (tcpMDT no deshace).

## Revisión de la propia spec (clarificación)
- **Hueco 1 (RF-14 y RF-15): RESUELTO en T0.1 y T0.2.** «En pendiente» no usa la superficie (§25.11); «comparar» muestra una tabla sin resumen (§25.12; el resumen de IM-Terra es una mejora).
- **Hueco 2 (RF-8):** al filtrar no se distinguió «menor número» de «primero creado» (en Demo1 coinciden); IM-Terra conserva el menor número.
- **Hueco 3 (RF-2, RF-3, RF-8, RF-10):** cota absoluta, cota de superficie, sustituir código, filtro 3D y «Cambiar capa», ángulo de referencia y origen por punto **no se observaron**: se implementan según su descripción y se contrastan en el plan.
- **Hueco 4 (RF-1):** el campo de números de tcpMDT no aceptó listas con comas ni espacios (solo rangos): IM-Terra aceptará listas con comas **y** rangos (más permisivo; se documenta).
- **Hueco 5 (RF-4):** tcpMDT crea la capa con el nombre del código sin más; los caracteres no válidos de IM-Terra (`CleanSymbolName`) pueden alterar el nombre.
- **Choque con la constitución:** ninguno (sin dependencias; formatos compatibles hacia atrás).

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿Apruebas **D-A y D-B** (nivel en la XData del punto y grupos en un diccionario)? Afecta al formato de datos.]
- [NECESITA ACLARACIÓN: ¿Quieres que antes de implementar «en pendiente» y «comparar con superficie» observe esas dos funciones en tcpMDT con una superficie de prueba (T0 del plan), o las diseño por mi cuenta?]
- [NECESITA ACLARACIÓN: RF-9 y RF-7 avisan más que tcpMDT (D-C). ¿Bien, o prefieres el mismo comportamiento silencioso?]
