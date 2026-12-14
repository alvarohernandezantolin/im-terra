# Spec interna 053 — Puntos ▸ Crear Puntos: convertir y entrada de puntos

**Estado:** Hecha con reservas (02/12/2026; ver `validacion.md`) · aprobada (02/12/2026, «Sí, apruebo»: D-1 a D-6 como se proponían) · **Fase:** E2 · **Depende de:** 001 (puntos `ITCP_PUNTO`, `PointService`), 021 (`PointEdit`: `EditPoint`, `EditResult`, `NameAllocator`, niveles), 016/020/034a (`.EJE`, `.LON`, `.TRA`: `AxisEje`, `LonFile`, `CrossFiles`; `AxisQuery.PointAt`), 005 (`SupFile`, superficie actual), 045 (menú) · **Estimación:** M (3 días)

## Contexto y objetivo
Primera de las tres specs que completan el menú *Puntos* de MDT25 (053 Crear Puntos; 054 Modificar y localizar; 055 Códigos y resto). Cubre las cinco entradas pendientes de **Puntos ▸ Crear Puntos**: **Convertir Atributos a Texto**, **Convertir Vértices de Superficie**, **Convertir Eje y Perfiles Transversales**, **Convertir Eje y Perfil Longitudinal** y **Entrada de Puntos**. Las cuatro primeras crean puntos (o textos) a partir de datos que ya existen; la quinta es una entrada en tabla de puntos tecleados.

## Lo observado y lo que se sabe
[APP] es `Funciones_probadas.md` **§69** (volcados en `_pruebas\puntos_053\`, `Ejemplo09`); [REF] es `03_Modulos\Puntos.md` (líneas 251-293) y `02_Dialogos\dialogos_PUNTOS.md` (`att2txt`, `convejetra85`, `convejelon`, `entradapun75`); [CÓDIGO] es el repo.
- **[APP] Vértices de superficie:** un punto por vértice de la superficie (elige un `.SUP` si no hay actual); el punto *i* es el **vértice *i − 1* del `.SUP`** (exacto), nombres **1…N** con el dibujo vacío, **código `SUP-<NOMBRE>`** (`SUP-SOLERA`), nivel 0, capa `PUNTOS`. Repetida: «**0 puntos creados**»: no duplica vértices que ya tienen punto.
- **[APP] Eje y transversales:** eje (dibujado o *Fichero* `.EJE`/`.SEG`) + `.TRA`; cuadro con *PK Inicial/Final* (0 y fin del eje), *Nivel*, *Dibujar Puntos*, *Asignar Códigos a Puntos*, *Dibujar en planta*, *Dibujar contorno*. Un punto por **vértice del perfil**: en el PK, a la **distancia perpendicular al eje, positiva a la derecha** (≤ 0,005 m con `AxisQuery.PointAt`), **cota del perfil**. **Nombre = un contador que avanza por fila** del `.TRA` dentro del rango (1…1768 en `Solera.TRA`), también en las filas que no dan punto. **Puntos a ≤ 1 mm en planta** de otro no se crean (4 de 1768). **Código:** el del vértice con la casilla; sin ella, **`P.K.:<pk, 3 decimales>`**. *Dibujar en planta*: una polilínea 3D abierta por perfil en **`PERTRAN-TRANS`**; *Dibujar contorno*: una polilínea 3D cerrada en **`ROT-CONTORNO`** (206 vértices: el primer y el último perfil enteros y los extremos de los demás). Rango de PK con los extremos incluidos.
- **[APP] Eje y longitudinal:** eje + `.LON`; cuadro *PK Inicial/Final*, *Nivel*, *Dibujar Puntos*. Un punto por **vértice del perfil sobre el eje** en su PK (≤ 0,0004 m), **cota y código del vértice** (sin casilla). El vértice de **PK 358,332, más allá del fin del eje (358,3316), no da punto**; en el `.TRA` el perfil de ese mismo PK sí lo dio.
- **[APP] Atributos a texto:** capas **`PUNTOS_1`**, **`PUNTOS-N_1`**, **`PUNTOS-Z_1`**, **`PUNTOS-CODIGOS_1`** (colores 2, 7, 1, 3), *Borrar Puntos*, *Seleccionar Puntos…* (sin él, todos). Por punto: un **`POINT`** en `PUNTOS_1` y **tres `TEXT`** con la posición, altura (1,5), estilo (`MDT_Punto`) y color (9, 7, 8) **del atributo tal como se ve** (nombre arriba a la izquierda, cota con 2 decimales y código a la derecha), a la cota del punto. Con *Borrar Puntos* los puntos se borran.
- **[APP] Entrada de puntos:** tabla (Nombre, Nivel, X, Y, Z, Código) y una fila de entrada con casilla por campo; *Nombre* propone **el mayor nombre numérico + 1**; nivel 0 y código «**Insertado**»; **Intro pasa al campo siguiente y en el último añade la fila** (el nombre sube en 1, X Y Z se vacían, nivel y código se mantienen); casilla desmarcada = campo fijo (el nombre se numera solo); *Borrar*, *Nivel…*, *Código…*; **no avisa de repetidos**; *Anular* con filas: «Se perderán puntos introducidos ¿Continuar?».
- **[APP] Defectos de tcpMDT que no se copian:** `U` no deshace sus puntos; pregunta si «destruir la superficie actual» cuando faltan puntos (en IM-Terra la superficie no depende de los puntos del dibujo).
- **[CÓDIGO]** Puntos de IM-Terra = bloque **`ITCP_PUNTO`** con atributos `NUMERO`, `COTA`, `CODIGO` y nivel en los datos extendidos (`PointService`); `Generate.Grid/Interpolate/Slope` devuelven un `EditResult` que `PointEditCommands.Apply` dibuja (capa de puntos de la configuración, `NameAllocator` para los nombres). `AxisEje.Read`, `CrossCommands.PickAxis` (eje dibujado), `CrossFiles.Read` (`.TRA`), `LonFile` (`.LON`), `SupFile.Read`/`SurfaceManager` (superficie). Ya hay `ITPUNCONV` (vértices de polilínea, caras 3D, entidades) y `RemoveDuplicates` (0,5 mm).

## Usuarios
Topógrafos y proyectistas que pasan a puntos lo que ya tienen en superficies, ejes y perfiles (para replantear, exportar o triangular), que quieren dejar el dibujo sin bloques de IM-Terra (textos simples para otra oficina) o que teclean puntos de una libreta.

## Historias
- H1: Quiero **los vértices de una superficie como puntos**.
- H2: Quiero **los perfiles transversales o el longitudinal de un eje como puntos** en planta, con su cota y su código, y si acaso el dibujo de los cortes y su contorno.
- H3: Quiero **convertir los puntos en textos y puntos simples** del CAD, en capas separadas.
- H4: Quiero **teclear puntos en una tabla**, viendo la lista antes de crearlos.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/PointEdit/`, sin CAD)
- RF-1 (**vértices de superficie**): dada una superficie (`Tin`) y los puntos existentes, da un punto por vértice en el **orden de los vértices**, código **`SUP-<NOMBRE EN MAYÚSCULAS>`**, nivel elegido (0 por defecto), nombres numéricos consecutivos desde el siguiente libre (**D-1**), **sin crear los que coinciden a ≤ 1 mm en planta** con un punto existente o ya creado (**D-2**) [APP §69].
- RF-2 (**eje y transversales**): dado un eje, un `.TRA`, un rango de PK (extremos incluidos), un nivel y *Asignar códigos*, da un punto por vértice de cada perfil en el rango: (x, y) = punto del eje en el PK desplazado la distancia del vértice **perpendicular, positiva a la derecha**; z = la del vértice; código = el del vértice o **`P.K.:<pk con 3 decimales>`**; nombre = contador por fila del rango (**D-1**); sin duplicados (**D-2**). Da además, si se piden, **una polilínea 3D por perfil** (sus vértices en planta) y **el contorno**: polilínea 3D cerrada con **todos los vértices del primer perfil**, el **extremo derecho** de cada perfil intermedio, **todos los del último** (al revés) y los **extremos izquierdos** de vuelta (206 vértices en `Solera`) [APP §69; el orden exacto se fija con `v2_ejetra_polys.txt`].
- RF-3 (**eje y longitudinal**): dado un eje, un `.LON`, un rango de PK y un nivel, da un punto por vértice del perfil en el rango **sobre el eje** en su PK, con su cota y **su código**; un vértice con PK fuera del eje no da punto (**D-3**) [APP §69].
- RF-4 (**atributos a texto**): dado un punto con la posición, altura, giro, estilo y alineación de cada atributo visible, da un punto simple y un texto por atributo visible con su valor tal como se ve [APP §69, **D-4**].
- RF-5 (**entrada de puntos**): validación de una fila (nombre no vacío si es manual, X e Y numéricas, Z opcional, nivel 0-4 o los del dibujo), nombre siguiente (**mayor nombre numérico + 1**, también tras las filas ya tecleadas) y aviso no bloqueante de nombre o coordenadas repetidos (**D-5**) [APP §69].
### CAD (`src/IMTerra`)
- RF-6 (`ITPUNVERSUP`): con la superficie actual (o, si no hay, la que se elija), crea los puntos de RF-1 en la capa de puntos y dice «*n* puntos creados (*m* ya existían)».
- RF-7 (`ITPUNEJETRA`): eje dibujado o fichero `.EJE` (opción *Fichero*), `.TRA`, y un **cuadro con vista previa** (*PK inicial*, *PK final* —por defecto los del eje—, *Nivel*, *Asignar códigos*, *Dibujar en planta*, *Dibujar contorno*); dibuja los puntos de RF-2, las polilínea de los perfiles en **`PERTRAN-TRANS`** y el contorno en **`ROT-CONTORNO`** (capas creadas si faltan, color 7). Recuerda lo último.
- RF-8 (`ITPUNEJELON`): eje y `.LON` como RF-7, cuadro con vista previa (*PK inicial*, *PK final*, *Nivel*); dibuja los puntos de RF-3.
- RF-9 (`ITPUNATRTXT`): cuadro con vista previa (las cuatro **capas**, por defecto `PUNTOS_1`, `PUNTOS-N_1`, `PUNTOS-Z_1`, `PUNTOS-CODIGOS_1`, con los colores de tcpMDT 2, 7, 1 y 3; *Borrar puntos*) y la selección de puntos (Intro = todos); crea los puntos simples y los textos de RF-4 y, con *Borrar puntos*, borra los bloques.
- RF-10 (`ITPUNENTRADA`): **cuadro propio con la tabla** y una fila de entrada como tcpMDT (casilla por campo para dejarlo fijo; Intro pasa de campo y añade; *Borrar*, *Nivel…*, *Código…* con los existentes; doble clic edita una fila) y una vista previa en planta de las filas; *Aceptar* crea los puntos, *Anular* con filas pregunta «Se perderán los puntos introducidos. ¿Continuar?» (**D-6**).
- RF-11: Todas crean los puntos con el estilo y la capa de puntos de la configuración, **no cambian la superficie**, cuentan lo creado y se deshacen con **un solo `U`**. El menú *Crear Puntos* queda sin pendientes; botones en la cinta, `ITAYUDA` y README; ajustes recordados (`AppSettings`, secciones opcionales).

## Requisitos no funcionales
- RNF-1: La geometría y las reglas en el núcleo, probadas en `CoreTests` con los volcados de §69 (`v1` a `v6`); sin dependencias ni formatos nuevos; la configuración gana secciones opcionales.
- RNF-2: 100 000 vértices de superficie a puntos en ≤ 10 s (la búsqueda de duplicados con rejilla, no cuadrática).
- RNF-3: `ITPUNCONV`, `ITPUNREJILLA`, `ITPUNINTERP` y las órdenes de transversales no cambian.

## Casos límite
Superficie sin nombre (código `SUP-`); vértices repetidos en el `.SUP`; `.TRA` de otro eje (los puntos salen donde diga el eje elegido: se avisa si el PK del `.TRA` cae fuera); perfil con un solo vértice; PK inicial > final (se intercambian); rango sin perfiles (se avisa); eje con clotoides y arcos; `.LON` con PK repetidos; nombres no numéricos en el dibujo (el siguiente numérico ignora los demás); atributos invisibles o vacíos; puntos en capas bloqueadas; textos de cota con otro formato de decimales; tabla vacía al aceptar; coordenadas con coma decimal.

## Fuera de alcance
- *Dibujar Puntos* desmarcada (tcpMDT crea puntos «solo en memoria»: en IM-Terra los puntos son el dibujo).
- Ejes de segmento (`.SEG`) en RF-7/RF-8 si no se leen ya en IM-Terra (se verá en el plan).
- La pregunta de tcpMDT de «destruir la superficie actual».
- Convertir a bloques con atributos (los puntos de IM-Terra ya lo son).

## Criterios de finalización
1. `Solera.SUP` → 1321 puntos: el *i* en el vértice *i − 1* (≤ 1e-6 m), código `SUP-SOLERA`; repetida, 0 creados.
2. `Solera.EJE` + `Solera.TRA` → los 1764 puntos de tcpMDT en (x, y, z) a ≤ 0,01 m con el mismo nombre (sin 83, 1674, 1695, 1726); código `MDT` o `P.K.:…`; 86 polilíneas de perfil y el contorno de 206 vértices como `v2_ejetra_polys.txt` (≤ 0,01 m); rango 100-200 → 487 puntos.
3. `Solera.EJE` + `Solera.LON` → los 91 puntos de tcpMDT a ≤ 0,01 m con su código (o 92 según **D-3**).
4. Atributos a texto: por punto un `POINT` y tres `TEXT` en las cuatro capas, con el valor y la posición de cada atributo; con *Borrar puntos* los bloques desaparecen.
5. Entrada: los cuatro puntos de `v6_intro.txt` tecleados en la tabla salen con su nombre, nivel, coordenadas y código.
6. BricsCAD V25: sonda `ITPRUEBA053` y pasada en pantalla de las cinco órdenes; un solo `U` en cada una.

## Decisiones (aprobadas el 02/12/2026 como se proponían)
- **D-1 Numeración.** tcpMDT numera desde 1 con el dibujo vacío y, en el `.TRA`, avanza el contador también en las filas que no dan punto (quedan huecos). **Propuesta:** empezar en el **mayor nombre numérico del dibujo + 1** (como la *Entrada de Puntos* de tcpMDT; con el dibujo vacío, 1) y **dejar los mismos huecos** que tcpMDT (el nombre sigue a la fila: se reconoce de qué fila salió). Alternativa: numeración sin huecos.
- **D-2 Puntos coincidentes.** tcpMDT no crea un punto a ≤ ~1 mm en planta de otro (existente o del mismo cálculo; a 1,3 mm crea los dos). **Propuesta:** tolerancia **1 mm en planta**, se conserva **el primero** (en tcpMDT, en una fila el primero y en otras el de una fila posterior: no se copia) y se cuenta en el mensaje.
- **D-3 PK fuera del eje.** tcpMDT descarta en el `.LON` el vértice 0,4 mm más allá del fin del eje y convierte en el `.TRA` el perfil del mismo PK. **Propuesta:** en los dos, aceptar hasta **1 mm** fuera de los extremos del eje (prolongando la tangente) y descartar el resto con aviso: el `.LON` de `Solera` daría **92** puntos (uno más que tcpMDT, declarado). Alternativa: copiar las dos reglas de tcpMDT.
- **D-4 Atributos a texto.** Los puntos de IM-Terra son bloques con atributos (no la entidad de tcpMDT). **Propuesta:** un texto **por atributo visible** con su posición, altura, giro, estilo y alineación reales (lo que se ve), en la capa de su tipo y con color *PorCapa* (las capas llevan los colores de tcpMDT); los atributos ocultos no dan texto. Alternativa: la colocación fija de tcpMDT (altura 1,5 y desplazamientos del estilo `MDT_Punto`).
- **D-5 Repetidos en la entrada.** tcpMDT no avisa. **Propuesta:** marcar en la tabla (sin impedir) los nombres repetidos (en la tabla o en el dibujo) y las coordenadas repetidas, y decirlo al aceptar.
- **D-6 Cuadro de la entrada.** **Propuesta:** un cuadro propio de WinForms con la tabla, la fila de entrada y la vista previa en planta (el `OptionsForm` de IM-Terra no tiene tablas). Alternativa: pedir los puntos en la línea de comandos como `ITPUNINS`.

## Dudas abiertas
- ¿Lee ya IM-Terra un eje de segmento (`.SEG`) como eje en planta? Se mira en el plan; si no, queda fuera (RF-7/RF-8 solo `.EJE` y eje dibujado).
