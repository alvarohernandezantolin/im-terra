# Spec interna 042 — Comparar superficies en perfiles (`ITCOMPARAR`) y superficies del trabajo

**Estado:** Hecha con reservas (28/11/2026; aprobada por Samuel el 28/11/2026; ver `validacion.md`) · **Fase:** E2 · **Depende de:** 034a/034b (`CrossSampler`, `TraFile`, dibujo de transversales), 035 (guitarras), 036 (`TraVolume`, cubicación por perfiles), 016 (perfil longitudinal), 008 (`ITVOLUMEN`), `SurfaceManager` (superficie actual) · **Estimación:** M-L (8-12 días)

## Contexto y objetivo
Comparar dos o más superficies (el terreno original, un estado de obra, el proyecto…) en **un solo perfil** es una de las tareas más habituales de un jefe de obra. En tcpMDT son **tres comandos y una aplicación externa**: *Obtener de Varias Superficies* (un fichero `.TRA` por superficie), *Dibujar en Fases* (se abre el «Editor de transversales», se cierra y aparece otro cuadro) y *Diferencia de Perfiles* para el volumen; el dibujo **no rellena** nada entre las superficies, no da áreas y no se relaciona con los otros resultados (`Funciones_probadas.md` §58, §41 y §19). **Perfil Rápido** hace lo mismo con una línea cualquiera, pero abre otro editor externo.
Esta spec reúne todo en **un comando, `ITCOMPARAR`**, con un cuadro con vista previa, y en una lista de **superficies del trabajo** que se define una vez y vive en el dibujo, de modo que las demás herramientas (esta, la cubicación y los movimientos de tierras de la 043) no pidan ficheros cada vez. Sigue el principio 6 de la constitución (baja fricción, opciones recordadas).

## Lo observado y lo que se sabe
- **[APP §58] Dibujar en Fases:** multiselección de `.TRA` → editor externo con una pestaña por fichero, lista de PK, deslizador y perfiles superpuestos en colores distintos (sin relleno) → cuadro «Dibujo de Perfiles Transversales» con la lista **Perfil / Capa / Tipo línea / Color** (color 3 y 13 por defecto), límites de PK (por defecto el **último PK común**), formato, escalas H y V 1000, filas y columnas, celda 110 × 40 y *Rotular Leyenda* → origen y dibujo: 98 perfiles en matriz, **una POLYLINE por perfil y superficie en la capa `<fichero>.TRA`** con su color y un `Zt=` por superficie, más las capas compartidas `PERTRAN-EJE`, `-TEXTO`, `-GUITARRA` y `-GUITARRA_N`. El ajuste del editor «Solo PKs comunes» marcado: se dibujan solo los PK que tienen todos los ficheros.
- **[APP §58] Perfil Rápido:** pregunta «Primer punto/Superficies:», con **lista de superficies** (varias), puntos de la polilínea de corte y abre un editor externo de longitudinales; crea la capa `PERFIL_RAPIDO`. No se observó más (acceso al editor no concedido).
- **[APP §41.1] Obtener de Varias Superficies:** un `.TRA` por superficie con nombre `<superficie>_<eje>.TRA`, cabecera de una línea (`*<eje>`), mismo muestreo para todas; **sobrescribe sin avisar** si dos superficies se llaman igual.
- **[APP §19, spec 036] Diferencia de Perfiles:** áreas de desmonte y terraplén por PK, volúmenes por áreas medias o prismatoide, tierra vegetal, factores, taludes y fronteras; reproducido por `ITTRAVOLUMEN` con 0 diferencias en las superficies de Ejemplo03.
- **[CÓDIGO]** `ITTRAVARIASSUP` (034a) ya escribe los `.TRA`; `ITTRADIBUJAR` (034b) dibuja la matriz y la guitarra (035); `ITTRAVOLUMEN` (036) mide y dibuja dos perfiles; `ITPERTRANS` e `ITPERLON` aceptan una 2.ª superficie; `SurfaceManager` guarda la actual en el dibujo.
- **[AUDITORÍA 28/11/2026]** Faltan *Dibujar en Fases* (transversal y longitudinal), *Perfil Rápido* y *Añadir Perfiles al Dibujo*; el resto de Transversales está hecho (33 de 41 entradas).

## Usuarios
Jefes de obra, topógrafos y proyectistas que comparan el terreno original con el estado de obra o el proyecto, y quieren ver las superficies superpuestas, qué se ha excavado o rellenado y cuánto.

## Historias
- H1: Quiero definir una vez mis superficies del trabajo (nombre, color y función) y que todas las herramientas las usen.
- H2: Quiero designar un eje o una línea (o dar dos puntos para un perfil rápido) y ver **todas las superficies elegidas superpuestas en cada transversal**, cada una en su color.
- H3: Quiero ver sombreado lo que **se excava y lo que se rellena** entre dos de ellas, con la superficie de cada PK, el total y el volumen.
- H4: Quiero lo mismo en el **perfil longitudinal**, con las superficies superpuestas.
- H5: Quiero los ficheros `.TRA` (y `.LON`) de cada superficie, con los nombres de tcpMDT, por si los necesito.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Compare/`, sin CAD)
- RF-1: **Conjunto de superficies:** modelo de una lista ordenada de superficies del trabajo (nombre único, origen —la actual, un fichero `.SUP`/LandXML/malla o una superficie del dibujo—, función —terreno original, estado actual, proyecto u otra—, color AutoCAD y visibilidad) con lectura y escritura en texto, sin límite de superficies (D-1).
- RF-2: **Muestreo común:** para una línea (eje de un `.EJE`/`.ITSEG` o una polilínea cualquiera, con PK desde 0 o desde el PK dado) y una lista de superficies, **los perfiles transversales de todas con los mismos PK** (intervalo, intervalo en curva, puntos singulares y anchos como `ITTRAOBTENER`), por defecto solo los PK que tienen todas («PKs comunes», [APP §58]).
- RF-3: **Perfil rápido:** una polilínea de corte sin eje da un perfil longitudinal por superficie desde el PK 0 y, si se pide, transversales a su paso; es el mismo cálculo con un eje auxiliar.
- RF-4: **Áreas entre dos superficies** (la de referencia y la comparada, elegibles entre las del conjunto): desmonte y terraplén por PK, con la zona común, los cruces y la superficie mínima por tramo elemental de la spec 036 [CÓDIGO]; más de un par se calcula a la vez (cada superficie contra la de referencia).
- RF-5: **Volúmenes** por tramo y acumulados de cada par por áreas medias o prismatoide, con los factores de la 036.
- RF-6: **Ficheros:** un `.TRA` por superficie con el nombre `<superficie>_<eje>.TRA` y cabecera de una línea, y un `.LON` por superficie con el perfil longitudinal, **siempre** (D-3, como tcpMDT); **aviso** si dos superficies dan el mismo nombre de fichero (tcpMDT sobrescribe sin avisar) [APP §41.1].
### CAD (`src/IMTerra`)
- RF-7: **`ITSUPCONJUNTO`:** cuadro con la tabla de superficies del trabajo (añadir la actual o un fichero, quitar, ordenar, nombre, función y color) guardada en el dibujo (diccionario propio, sin tocar los identificadores heredados) y recordada al reabrir.
- RF-8: **`ITCOMPARAR`:** cuadro con vista previa de cada parámetro: línea (designar un eje o una polilínea, o dar dos puntos), superficies del conjunto con casillas, par de referencia y comparada, intervalo y anchos, qué dibujar (transversales, longitudinal o ambos), relleno, leyenda, tabla y volumen, y ficheros. **Transversales:** la matriz de `ITTRADIBUJAR` con **una polilínea por superficie en la capa `<superficie>` y su color**, el `Zt=` de cada una, la guitarra de la 035, el **relleno de desmonte y terraplén** entre el par y la leyenda. **Longitudinal:** el perfil de `ITPERLON` con las superficies superpuestas y el mismo relleno. Capas con el prefijo `PERTRAN` por defecto, como tcpMDT.
- RF-9: **Salidas:** listado de áreas y volúmenes por PK (ventana, tabla del dibujo, CSV o texto) y resumen de totales en la línea de comandos.
- RF-10: Panel «Superficies del trabajo» (2 botones), `ITAYUDA`, README, `MenuTests` y sonda `ITPRUEBACOMPARAR`.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; **sin dependencias nuevas ni cambios de formato de fichero** (`.TRA` y `.LON` como los de tcpMDT; el conjunto es una entrada nueva del diccionario del dibujo).
- RNF-2: 200 perfiles de 5 superficies en ≤ 10 s.
- RNF-3: Un clic en el uso diario: con un conjunto definido y un eje designado, el comando dibuja sin más preguntas; las opciones se recuerdan.

## Casos límite
Una sola superficie (solo se dibuja); superficies que no cubren todo el eje (PK comunes y aviso de los omitidos); dos superficies con el mismo nombre o el mismo fichero; superficie sin cobertura en un PK; línea sin eje (perfil rápido); polilínea que se corta a sí misma; superficies con distinto sistema de coordenadas; par de referencia igual al comparado; todas por encima o por debajo (sin relleno); conjunto vacío o con una superficie borrada del disco; PK final menor que el inicial.

## Fuera de alcance
El **editor externo** de tcpMDT («Editor de transversales» y «de Longitudinales») y su edición de vértices; **Añadir Perfiles al Dibujo**, **Dibujar Perfiles Esviados** y **Dibujar Cortes**; la actualización automática del dibujo al cambiar la superficie (el dibujo queda vinculado al `.TRA`, como en la 034b); los formatos de hoja; la rasante del segmento (la usa `ITSEGPERFILES`); los movimientos de tierras y el diagrama de masas (specs 043 y 044).

## Criterios de finalización
1. **Oráculo Ejemplo03** (`_pruebas\comparar_042`): los `.TRA` de las dos superficies salen iguales a los `Resultados` de tcpMDT a ≤ 1,5 mm (la 034a ya lo hace con 192 de 194 perfiles en Solera); las áreas y volúmenes del par Inicial-Final coinciden con `ITTRAVOLUMEN` (0 diferencias en las superficies, spec 036).
2. **Dibujo frente a «Dibujar en Fases»:** con las dos superficies y 11 × 9 y celda 110 × 40, **las mismas capas** (`<fichero>.TRA`, `PERTRAN-EJE`, `-TEXTO`, `-GUITARRA`, `-GUITARRA_N`), una polilínea por perfil y superficie en su color y **posiciones a ≤ 0,01** (98 perfiles); lo nuevo (relleno, leyenda y tabla) se comprueba con casos construidos.
3. **Propiedades:** el relleno entre dos superficies idénticas es nulo; desmonte de A→B = terraplén de B→A; la suma de áreas del par coincide con la tabla.
4. **BricsCAD V25:** sonda `ITPRUEBACOMPARAR` con el conjunto, los transversales y el longitudinal, los ficheros y la tabla; AutoCAD sin probar.

## Decisiones (D-1 a D-4 confirmadas por Samuel el 28/11/2026)
- **D-1 (superficies a la vez):** sin límite, cada una con su color; el relleno se calcula entre la de referencia y las demás.
- **D-2 (conjunto de superficies):** se guarda en el propio dibujo y lo usan todas las herramientas.
- **D-3 (ficheros):** se escribe un `.TRA` (y un `.LON`) por superficie **siempre**, como tcpMDT, con aviso si se repite el nombre; es una casilla marcada por defecto en el cuadro.
- **D-4 (alcance):** transversales **y** longitudinal, con el mismo comando.
- **D-5 (colores por defecto, propuesta):** los de tcpMDT (3 y 13) para las dos primeras superficies y la rueda de colores del CAD para las demás; relleno de desmonte y de terraplén con los colores de la 036.
- **D-6 (par de referencia, propuesta):** la primera superficie del conjunto es la de referencia (el terreno original) y se compara con las demás; se puede cambiar en el cuadro.

## Dudas abiertas
1. Cómo dibujar el relleno con **más de un par** a la vez (una trama por par, o solo el par elegido): propuesta, solo el par elegido en pantalla y las áreas de todos en la tabla.
2. El «Editor de Longitudinales» de *Perfil Rápido* no se pudo observar: el perfil rápido se diseña sin él.
3. Colores y tipos de línea reales de tcpMDT cuando hay más de dos ficheros (solo se observaron dos).
4. Si el longitudinal necesita la rasante del segmento para el perfil compuesto (hoy `ITSEGPERFILES`).
