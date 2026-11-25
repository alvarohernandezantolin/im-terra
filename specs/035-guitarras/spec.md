# Spec interna 035 — Guitarras definibles: composición de elementos, importación de `.GTR`, uso en longitudinales y transversales

**Estado:** Hecha con reservas (25/11/2026) · **Fase:** E2 · **Depende de:** 034b (`CrossDrawer`, guitarra fija), 016 (`ProfileDrawer`, guitarra fija del longitudinal), 006c (rasante, rojas, pendientes), 020 (`LonFile`, `RasFile`), 012 (capa de plataforma) · **Estimación:** 8-12 días

## Contexto y objetivo
`ITPERLON`, `ITPERTRANS` e `ITTRADIBUJAR` dibujan hoy una guitarra **fija** (cotas, distancias, parciales; distancias, cotas y códigos). tcpMDT permite **definirla**: una lista ordenada de elementos del catálogo (29), con opciones, formato y representación, guardada en un `.GTR`. Esta spec añade esa definición: un modelo de guitarra en el núcleo, su fichero propio de texto `.ITGTR`, la **importación** de los `.GTR` de tcpMDT en lo que se puede leer, las ocho guitarras de tcpMDT como plantillas, el comando «Definición de Guitarras» y su uso en los tres dibujos.

## Decisiones de Samuel (25/11/2026)
1. **Formato:** se **intenta leer el `.GTR`** de tcpMDT (se desaconsejaba en `formato_GTR.md` §4). Se guarda además en un formato propio, porque no se puede garantizar escribir un `.GTR` válido.
2. **Elementos:** **todos los del catálogo que no dependan de otros módulos** (sin catenaria ni redes: Apoyos, Altura Libre, Distancia entre Apoyos, Tipo de Cadena, Tramos, Nodos-Tramos; sin Intersección con Viales).
3. **Uso:** `ITPERLON` (simple y compuesto), `ITTRADIBUJAR` y un cuadro **Definición de Guitarras**.
4. **Alcance:** guitarra **y perfil compuesto con rasante** (que `ITPERLON` use la guitarra `mdt` con todos sus elementos). **Dibujar en Fases** queda fuera (editor externo sin observar).

## Lo observado y lo que se sabe
- **[APP §41.3]** La ventana «Definición de Guitarras» (`defguit751`): nombre, lista de elementos en orden, opciones (Puntos Singulares, Distancias Especificadas, Acuerdos Verticales, Máximos y Mínimos de Rasante, Perfil en Sierra), formato (papel, escalas), colores y textos, Rotular Marco; «Composición» con elementos disponibles, `>` `<` `Editar…` `Borrar Todo` `Arriba` `Abajo`; el **Plano comparación** va siempre el primero.
- **[APP §41.2, §44]** La guitarra de transversales: filas «Distancias», «Cota Terreno», «Códigos», texto vertical por marca, intervalo entre filas 8 (+4), control de solapes, marcas por vértice o por intervalo (ya implementado en 034b).
- **[BINARIO, análisis de esta spec, 25/11/2026]** Lectura de los ocho `.GTR` de `Config\es\guitarras` (cabecera de 640 bytes + 1 096 por elemento):
  * **Elemento:** entero en el desplazamiento 0 = **tipo** (1 Pendientes, 2 Rojas desmonte, 3 Rojas terraplén, 4 Cotas de rasante, 5 Cotas de terreno, 6 Distancias a origen, 7 Distancias parciales, 14 Apoyos, 15 Altura libre, 34 Tramos); `double` en el 4 = **altura de la fila** (8,0; 3,0 en Pendientes); el nombre «@…» desde el 12; marca de **2.º terreno** en el 284 y de **2.ª rasante** en el 280 (`Doster` y `Dosras` la tienen en su segundo elemento).
  * **Cabecera:** `double` en 300 = escala horizontal (1000), 308 = vertical (500, o 100 en las de dos terrenos/rasantes), 316 = curvatura/peralte (100 o 500), 324 = otro valor de escala (1,5 o 2); entero en 636 = **número de elementos** (3, 5, 6, 7). El entero en 296 vale 1 en `simple`, `chile`, `colombia`, `electrica` y 0 en las demás (significado sin deducir).
  * **No se pudo deducir:** decimales, colores, alturas de texto, posiciones y las plantillas de rótulo por elemento: en el resto del registro hay punteros de memoria y restos sin inicializar (`formato_GTR.md` §3). De un `.GTR` se importan **tipo, orden, 2.º terreno/rasante, altura de fila, escalas y nombre**; lo demás toma los valores por defecto.
- **[APP §46, Paso 0, 25/11/2026]** Con `mdt` y `Solera.SEG`, tcpMDT dibuja siete filas **de abajo arriba** (Parciales, Dist. origen, Terreno, Rasante, Rojas terraplén, Rojas desmonte, Pendientes), de 16 de alto, títulos a la izquierda (altura 3), textos verticales de altura 2 con 3 decimales, puntos singulares repetidos, rojas solo donde corresponde su signo y pendientes `i = …%  d = …` (4 decimales) horizontales si caben. Oráculo: `_pruebas\guitarras_035\solera_mdt.csv`.
- **[CÓDIGO]** `CrossDrawer.AddGuitar` (filas fijas), `ProfileDrawer` (filas por perfil y por distancia parcial) y `GradeService.AddGuitar` (filas COTA RASANTE, COTA ROJA, PENDIENTE añadidas al vínculo) ya existen y se conservan como resultado por defecto.

## Usuarios
Ingenieros de viales, pistas y obras lineales que necesitan guitarras distintas según el país y el tipo de obra (con rojas, con pendientes, con dos terrenos o rasantes) y reutilizar las guitarras de tcpMDT.

## Historias
- H1: Quiero **elegir una guitarra** (plantilla o propia) al dibujar un perfil longitudinal o transversal.
- H2: Quiero **definir** mi guitarra: elementos, orden, opciones y escalas, y guardarla.
- H3: Quiero **importar** las guitarras `.GTR` de tcpMDT para no rehacerlas.
- H4: Quiero que el perfil compuesto muestre rojas, pendientes y rasante en la guitarra.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Guitar/`, sin CAD)**
- RF-1: EL SISTEMA tendrá un modelo `GuitarDefinition` (nombre, lista ordenada de `GuitarElement`, opciones, escalas, rótulo del marco) con el **catálogo** de tipos del alcance (decisión 2) y, por elemento: tipo, n.º de terreno/rasante (1.º o 2.º), altura de fila, decimales, título y color [APP §41.3; BINARIO].
- RF-2: EL SISTEMA guardará y leerá la guitarra en un fichero de texto `.ITGTR` (una línea por dato, ida y vuelta sin pérdida) y entregará las **ocho guitarras de tcpMDT** como plantillas propias (simple, mdt, Doster, Dosras, colombia, chile, y de `electrica` y `tuberia` solo los elementos soportados) [formato_GTR.md §2].
- RF-3: EL SISTEMA **importará un `.GTR`** de tcpMDT: valida el tamaño (640 + 1 096·n con n en el entero del 636), toma tipo, orden, 2.º terreno/rasante, altura de fila, escalas y nombre; un tipo desconocido se conserva como «Elemento 〈n〉» desactivado y se avisa; un fichero con tamaño inesperado se rechaza sin excepción [BINARIO].
- RF-4: EL SISTEMA calculará, para cada elemento y cada marca (PK o distancia), el **texto de la fila**: cotas de terreno y rasante, rojas (desmonte/terraplén según el signo), pendientes (% o `i = …`), distancias a origen y parciales, numeración de perfiles, códigos, kilometraje (`0+120`), distancia a origen 3D, ángulos de rasante y de giro, curvatura y peralte (si hay `.EJE`/`.PER`), sobreanchos, pendientes del terreno, cotas rasante/terreno y diferencia de pendientes, y el elemento «Usuario»/«Definido por parámetros» (texto fijo o fórmula sencilla de `%P`, `%D`, `%Z`) [REF cap. 9 pp. 240-267; PER Longitudinales cap. 10].
- RF-5: EL SISTEMA devolverá la **disposición de la guitarra** (filas con su título, altura, líneas y textos por marca, control de solapes) como primitivas independientes del CAD, de modo que `ProfileDrawer` y `CrossDrawer` solo las dibujen [CÓDIGO].
- RF-6: Con la **guitarra por defecto** de cada dibujo, el resultado será **idéntico al actual** (misma disposición de `ITPERLON`, `ITPERTRANS` e `ITTRADIBUJAR`; la prueba compara con la salida previa a la 035) [CÓDIGO].
**CAD (`src/IMTerra`)**
- RF-7: EL SISTEMA añadirá el comando `ITGUITARRA` («Definición de Guitarras»): cuadro con la lista de elementos disponibles y la composición, `>` `<` `Arriba` `Abajo` `Editar…` `Borrar Todo`, opciones, escalas, nombre; abrir `.ITGTR` o importar `.GTR`; guardar [APP §41.3].
- RF-8: `ITPERLON` ofrecerá la opción **Guitarra** (plantilla o fichero; por defecto `simple` en el dibujo simple y `mdt` en el compuesto) y dibujará sus elementos; con la rasante y el terreno del perfil, el compuesto escribirá rojas, rasante y pendientes en la guitarra [PER cap. 10 p. 31; CÓDIGO 006c].
- RF-9: `ITTRADIBUJAR` ofrecerá la opción **Guitarra** con las mismas fuentes; por defecto, la fija actual (Distancias, Cota Terreno, Códigos); con otra guitarra, sus elementos que tengan sentido en transversales (distancias a eje, cotas de terreno y rasante, rojas, códigos, numeración) [APP §41.2].
- RF-10: Cada guitarra se **guarda con el perfil dibujado** (datos extendidos y vínculo, como ya se hace con las filas añadidas) para que `ITRASANTE…` y la actualización lean sus filas [CÓDIGO].
- RF-11: Panel de cinta, `ITAYUDA`, README y vista previa del cuadro con cada parámetro (`AGENTS.md`).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; compatible con net46 (sin `ValueTuple`); AutoCAD y BricsCAD con la misma fuente.
- RNF-2: Calcular la disposición de una guitarra de 7 elementos con 200 marcas en ≤ 100 ms.
- RNF-3: La importación de `.GTR` es de **solo lectura** y nunca escribe `.GTR`.

## Casos límite
`.GTR` truncado o de otra versión (tamaño inesperado); elemento de tipo desconocido; guitarra sin elementos (solo el plano de comparación); rasante ausente con elementos de rojas o pendientes (fila vacía con aviso); dos terrenos pedidos y un solo terreno disponible; marcas coincidentes (control de solapes); PK en formato `0+000` frente a decimal.

## Fuera de alcance
Escribir `.GTR`; Apoyos, Altura Libre, Distancia entre Apoyos, Tipo de Cadena, Tramos, Nodos-Tramos e Intersección con Viales; Dibujar en Fases; formatos de hoja; actualización automática de la guitarra al cambiar el eje o la superficie; colores y textos por elemento deducidos del binario.

## Criterios de finalización
1. Importar cada uno de los 8 `.GTR` da los tipos, el orden y el número de elementos de `formato_GTR.md` §2, y un `.ITGTR` leído tras escribirlo es igual.
2. Con la guitarra por defecto, `ITPERLON`, `ITPERTRANS` e `ITTRADIBUJAR` dibujan las mismas entidades que antes (por tipo, capa, texto y posición ≤ 0,01).
3. Con `mdt` y una rasante, el compuesto tiene las filas Pendientes, Rojas desmonte, Rojas terraplén, Cotas de rasante, Cotas de terreno, Distancias a origen y parciales, en ese orden.
4. `CoreTests` sin más fallos que los conocidos; compilación de AutoCAD y de BricsCAD V25 (Completa y Mínima) sin errores; sonda `ITPRUEBAGUIT` en BricsCAD V25.

## Dudas abiertas
- **Paso 0 parcial (resuelta a medias):** hay oráculo de `mdt` (rojas, pendientes, distancias, cotas). **Sin oráculo** quedan `Doster`, `Dosras`, `simple`, kilometraje, curvatura, peraltes, ángulos, sobreanchos, distancia 3D y usuario: se implementan con las reglas del manual, se prueban con casos construidos y la validación los declara «sin oráculo».
- Significado del entero 296 de la cabecera, del 324 y de la marca «2.º» para tipos distintos de terreno y rasante.
- Plantilla de rótulo de Pendientes (`i = %P%  d = %D` frente a ` = %P%  d = %D`) y cuándo se aplica cada una.
- Número de las filas de elemento por perfil transversal con rojas (el `.TRA` no lleva rasante): ¿vienen de un `.RAS` o de la sección?
