# Spec interna 050 — Líneas de Rotura: crear y editar

**Estado:** Hecha con reservas (01/12/2026; aprobada ese día con D-1 a D-4, y D-5 a D-7 con el plan; validación en `VALIDACION_050.md`) · **Fase:** E2 · **Depende de:** 005 (superficies con roturas), 021 (puntos), 045 (menú), 049 (edición de polilíneas) · **Estimación:** L (4-5 días)

## Contexto y objetivo
Del menú *Líneas Rotura* de MDT25, la parte que **crea y edita** las líneas: siete entradas «(pendiente)» y dos en parte (*Convertir a 3D* y *Asignar Cotas de Superficie*). Verificar, importar y exportar van en la 051; *Calcular Talud*, en la 052.

## Lo observado y lo que se sabe
[APP] es `Funciones_probadas.md` **§66** y §13 (datos en `_pruebas\roturas_050\`); [REF] es `03_Modulos\Lineas_de_rotura.md`; [CÓDIGO] es el repo.
- **[APP]** Las líneas son polilíneas corrientes, normalmente 3D, sin datos extendidos.
- **[APP]** *Código* solo une los puntos que tienen **exactamente** ese código: deja fuera los marcados como inicio (`BT I`).
- **[APP]** Un arco en *Punto más Cercano* convierte la línea en **2D a cota 0** y se pierden las cotas.
- **[APP]** La paralela con *Pendiente* **pierde la cota base** en los vértices intermedios (con *Extremos*) o da una cota incoherente en una esquina.
- **[APP]** *Asignar Cotas de Superficie* inserta un vértice en cada cruce con una arista. **[CÓDIGO]** `ITELEVSUP` no lo hace.

## Usuarios
Topógrafos y delineantes que preparan las líneas de rotura antes de triangular.

## Historias
- H1: Quiero **dibujar una rotura a partir de los puntos** (con clics, por números, por intervalo o por código) sin referencias a objetos.
- H2: Quiero **sacar el segundo borde** de un camino o muro del que solo medí uno.
- H3: Quiero **corregir una rotura** sin redibujarla.
- H4: Quiero **pasar las roturas de 2D a 3D y al revés**, con cotas fiables.

## Requisitos funcionales
### Crear a partir de puntos
Comunes: se elige antes la **capa** (existente, designada o nueva con nombre, color y tipo de línea); se propone `ROT-LINEAS`. La línea es una **polilínea 3D** con X, Y y Z de los puntos y se ve mientras se dibuja [APP][REF].
- RF-1 (`ITROTPUNTO`): cada punto indicado toma el **punto topográfico más cercano** en planta. Opciones **Cerrar**, **Deshacer** y **Arco** (punto de paso y punto final). Intro acaba la línea y pide otra; Intro en el primer punto termina [APP].
- RF-2: Con **arco**, la línea **sigue siendo 3D**: el arco que pasa por los tres puntos se divide en tramos rectos (flecha máxima 0,05 m, elegible) y las cotas se reparten por longitud entre los puntos (**D-2**) [APP][CÓDIGO].
- RF-3 (`ITROTNUM`): se teclean los nombres de los puntos; un nombre que no existe se avisa y se vuelve a pedir; el mismo punto dos veces seguidas no se repite; **C** cierra; Intro acaba la línea [APP]. Se admite además **Deshacer** (`D`), que tcpMDT no tiene.
- RF-4 (`ITROTINT`): pide punto inicial, final e intervalo entero (propone −1 si el final es menor) y une los que **existen** de la serie, aunque falten los extremos; con menos de dos, o con el signo al revés, **lo dice** y no dibuja. Si el inicial tiene un texto delante del número (`TPS1`), la serie usa ese mismo texto [APP][REF].
- RF-5 (`ITROTCOD`, con **D-6** y **D-7**): pide un código, tecleado o de la lista de los que hay en el dibujo (separando los compuestos), y la capa, que se propone **con el nombre del código**. Un punto vale si uno de sus códigos, separados por comas, es ese [APP]. Los puntos con marca de línea cuentan y la marca manda: **cada `I` empieza una línea nueva**, `F` la termina y `C` la cierra (**D-1**). Opción **solo puntos consecutivos**: parte además la línea donde salta la numeración [APP]. Con menos de dos puntos no se dibuja.

### Contorno e islas
- RF-6 (`ITROTCONTORNO`, `ITROTISLAS`): como RF-1, en la capa `ROT-CONTORNO` o `ROT-ISLAS` (se crean si faltan); la polilínea queda **cerrada** al pulsar Intro y la orden termina. Hacen falta tres puntos. Las entradas del menú *Línea de Contorno* e *Islas* pasan a lanzar estas órdenes (**D-4**) [APP][CÓDIGO].

### Desplazada paralela (`ITROTPARALELA`)
- RF-7: Un cuadro, con vista previa, pide: origen (**polilínea** designada o **puntos**, que primero dibuja la base como en RF-1), capa (`ROT-PARALELA`), cotas, y si se **crean puntos** (nivel y código). Después, el **lado** y la **separación**, con la opción **Extremos** (una separación al principio y otra al final, repartida por longitud). Manda el lado; el signo de la separación se ignora [APP].
- RF-8: En planta, las esquinas van en **inglete**. Cotas: **Repetir**; **Desplazar** (incremento); **Constante**; **Pendiente** (cota del vértice **más** el tanto por ciento de la separación en ese vértice, en todos: **D-3**); **Variable manual** (pide cada vértice, propone la original, con *Atrás*); **Variable por códigos** (el código del punto de cada vértice es un incremento en centímetros; sin número, cero y se cuenta) [APP][REF].
- RF-9: Con *Crear puntos*, un punto por vértice, numerado a continuación del último, con su cota, nivel y código; informa de cuántos [APP].

### Modificar líneas (`ITROTMODIFICAR`)
- RF-10: Se designa la polilínea por un tramo, que se resalta, y se ofrecen **Mover** (por defecto), **Insertar**, **Borrar**, **Siguiente**, **Anterior** y **Unir**; se repite hasta Intro, y después otra polilínea hasta Intro [APP].
- RF-11: **Mover** lleva el vértice señalado al punto topográfico más cercano a donde se indique; **Insertar** pone ese punto en el tramo señalado; **Borrar** quita el vértice designado (nunca dejando menos de dos). La polilínea conserva capa y propiedades. En una 2D solo cambia X e Y [APP].
- RF-12: **Unir** añade otra polilínea que **comparta un extremo** (a menos de 0,001 m) y la borra; si no, «**No se han unido las polilíneas**» y no cambia nada [APP][REF].

### Convertir y dar cota
- RF-13 (`ITROTDOSD`): por capas o designando, deja las polilíneas en **2D a cota 0**; con *solo si los vértices coinciden con puntos* (marcado) se saltan las demás; informa de cuántas [APP].
- RF-14 (`ITROTTRESD`): por capas o designando, pasa a **3D** sin añadir vértices. Orden de las cotas, cada fuente con su casilla (*Puntos* marcada; *Superficie* e *Interpolar* sin marcar): **punto** coincidente en planta; **superficie** actual; **interpolación** lineal por longitud en planta, prolongando la pendiente contigua en los extremos [APP][REF].
- RF-15: Una polilínea con algún vértice que **se quede sin cota** con las fuentes marcadas **no se convierte** y se dice cuántas; sin ninguna casilla, «**Elija algún método para asignar la cota**» [REF].
- RF-16 (`ITROTCOTAS`): con la superficie actual, da cota a las polilíneas designadas e **inserta un vértice en cada cruce con una arista** de los triángulos; el resultado es 3D. Lo que queda fuera conserva su cota, con un vértice en el borde, y **se avisa** de cuántos vértices quedan fuera. Sin superficie, «**No hay superficie**» [APP].

### Comunes
- RF-17: Las nueve entradas (y *Línea de Contorno* e *Islas*) dejan de estar pendientes o en parte; cinta, `ITAYUDA`, README y cuadros con vista previa donde hay opciones [CÓDIGO].

## Requisitos no funcionales
- RNF-1: La geometría va en el núcleo, sin CAD, probada en `CoreTests` con los volcados de §66; sin dependencias ni formatos de fichero nuevos; la configuración gana una sección **opcional** que recuerda las opciones.
- RNF-2: Cada orden se deshace con un solo `U`.
- RNF-3: Las órdenes que ya existen (`ITELEVSUP`, `ITSUPCREAR`, `ITPUNCOD`) no cambian de comportamiento.

## Casos límite
Sin puntos en el dibujo; puntos con el mismo nombre (el primero, y se dice) o la misma posición; puntos sin cota (se usa 0 y se avisa); deshacer sin vértices; cerrar con menos de tres; arco con tres puntos alineados (tramo recto); separación cero; paralela de una polilínea cerrada, con arcos o con una esquina muy aguda; polilínea en capa bloqueada; polilínea ajustada con `PEDIT` (no se edita y se dice); `LINE` en las órdenes de conversión (se saltan y se cuentan); superficie en malla en *Asignar Cotas*; tramo de una 2D con arco al insertar o borrar (queda recto).

## Fuera de alcance
Verificar líneas y sus errores, e importar y exportar `.ROT` (051); *Calcular Talud* (052); ocultar puntos; dibujar por códigos con bloques y arcos (ya está `ITPUNCOD`).

## Criterios de finalización
1. **Números e intervalo:** los mismos vértices que tcpMDT en `v2` y `v3`.
2. **Código:** `LTE` da lo mismo que `v6` más el punto 40, que es un inicio; `BT` da **tres líneas** que empiezan en 29, 48 y 93 (diferencia decidida en D-1 frente a `v4` y `v5`).
3. **Paralela:** *Repetir* y *Desplazar*, los vértices de `v12` y `v13` (≤ 1 mm); *Pendiente* con *Extremos*, los dos extremos de `v14`.
4. **Cotas de superficie:** los vértices de `v18` (≤ 1 mm; se admite fundir los que distan menos de 1 mm).
5. **2D y 3D:** lo de `v20`, `v22` y `v24` (≤ 0,001).
6. **Modificar:** los vértices de `v26`, `v27` y `v29`.
7. **BricsCAD V25:** sonda de las órdenes y una pasada en pantalla de cada una.

## Decisiones de Samuel (01/12/2026)
Aprobó la spec («Sí, apruebo») con las cuatro propuestas.
- **D-1 — Marcas de línea en *Código*.** Decidido: **respetarlas** (`I` empieza, `F` termina, `C` cierra). Alternativa: como tcpMDT, dejar fuera los puntos marcados.
- **D-2 — Arcos en *Punto más Cercano*.** Decidido: **línea 3D** con el arco en tramos rectos y cotas repartidas. Alternativa: como tcpMDT, 2D con arco y sin cotas.
- **D-3 — Cotas con *Pendiente*.** Decidido: **cota original + % × separación** en todos los vértices. No se propone copiar el defecto.
- **D-4 — Contorno e islas.** Decidido: **entran en la 050** (hoy el menú lanza `ITSUPCREAR`, que no las dibuja).

Al aprobar el plan (01/12/2026, «Sí, apruebo el plan», con sus tres recomendaciones):
- **D-5 — Esquinas muy agudas en la paralela:** si el inglete se aleja más de **10 veces** la separación, se **achaflana** (dos vértices) y se avisa.
- **D-6 — Puntos en capas apagadas o inutilizadas:** no cuentan en *Punto más Cercano*, *Modificar* ni *Código*; en *Números* e *Intervalo* sí, porque se piden por su nombre.
- **D-7 — Marcas de arco en *Código*** (`CI`, `CC`, `CF`, `CP`): vértices unidos con rectas; `CP` cierra; se avisa de que los arcos los dibuja `ITPUNCOD`.

## Revisión de clarificación
- **Nombres de orden (01/12/2026, en el desarrollo):** la tabla de la cinta solo admite letras, así que las órdenes de RF-13 y RF-14 se llaman `ITROTDOSD` e `ITROTTRESD`.
- **«Punto topográfico»:** los puntos de IM-Terra y los que ya leen sus órdenes de puntos, con su nombre y su código.
- **«Coincidente en planta»:** a 0,001 m o menos (*Dist. Máx. entre Vértices y Puntos* de tcpMDT) [REF].
- **Editar en su sitio:** IM-Terra conserva la entidad cuando el tipo no cambia (como en la 049); tcpMDT la sustituye. Al pasar de 2D a 3D o al revés, la entidad es nueva y copia capa, color, tipo de línea y datos extendidos.
- **Deshacer en *Números de Punto*** y los **avisos** de RF-4, RF-15 y RF-16 son añadidos: tcpMDT calla.

## Dudas abiertas
Ninguna que impida el plan. Sin observar (§66): prefijos en *Intervalo*; *Constante*, *Variable por códigos* y modo *Puntos* de la paralela; arcos en las conversiones, cotas y modificación; *Unir* sin contacto (mensaje del manual). En la paralela con *Extremos*, la posición en planta de los vértices intermedios de tcpMDT no sigue la regla del inglete: IM-Terra corta los dos tramos desplazados.
