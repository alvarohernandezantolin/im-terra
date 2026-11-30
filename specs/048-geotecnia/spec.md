# Spec interna 048 — Geotecnia: prospecciones y superficie geotécnica

**Estado:** Hecha con reservas (30/11/2026; aprobada ese día: «Aprobada, al plan»; D-1 decidida; validación en `VALIDACION_048.md`) · **Fase:** E2 · **Depende de:** 001 y 021 (puntos), 005 y 022a (superficies y mallas `.MDE`), 009 (listados), 045 (menú) · **Estimación:** M (2-3 días)

## Contexto y objetivo
Son las **cuatro entradas del menú *Superficies* que siguen «(pendiente)»**: *Crear*, *Listar* y *Borrar Prospecciones* y *Crear Superficie Geotécnica*. Sirven para guardar en cada punto la profundidad a la que aparece una capa del terreno (un sondeo o una cata) y obtener con ello la superficie de esa capa. Aprobado el siguiente grupo por Samuel el 30/11/2026 («Sí, adelante»). Con ellas, de *Superficies* solo queda completar *Obtener Terreno Modificado* (hoy en parte), que depende de la cadena del vial y va en su propia función.

## Lo observado y lo que se sabe
[APP] es `Funciones_probadas.md` **§64** (datos en `_pruebas\geotecnia_048\`); [REF] es `03_Modulos\Superficies.md`; [CÓDIGO] es el repo.
- **[APP]** La profundidad se guarda en el propio punto, **una por capa**; repetir una capa la sustituye.
- **[APP]** Cuatro modos para calcularla: con una superficie (cota de la superficie menos la del punto), la cota del punto, un valor escrito o el valor *n* de un código separado por comas.
- **[APP]** El listado es una tabla *Nombre, X, Y, Z* y una columna por capa; el borrado pide confirmación con el número de prospecciones.
- **[APP]** La superficie es una **malla `.MDE`**: cota = superficie de referencia menos profundidad, con la profundidad interpolada por **inverso de la distancia de potencia 1 sobre todos los sondeos de la capa**. Reproducido en **8 mallas de tcpMDT** (12 798 nodos) con 0,00006 m de diferencia máxima, que es el redondeo de la comparación.
- **[REF]** El valor es el **espesor bajo la capa superior** que se elija como referencia: usando la malla de una capa como referencia de la siguiente se encadenan estratos.
- **[CÓDIGO]** IM-Terra tiene sus puntos (con nombre, cota, código y nivel), lee y escribe `.MDE`, y tiene la ventana de listados de la 009.

## Usuarios
Geólogos, proyectistas y jefes de obra que quieren el techo de una capa a partir de sondeos o catas.

## Historias
- H1: Quiero **apuntar en cada sondeo** a qué profundidad aparece cada capa, sin teclearlas una a una si ya vienen en la cota o en el código.
- H2: Quiero **ver y corregir** lo que hay guardado.
- H3: Quiero la **superficie de una capa** para dibujarla, compararla o cubicar sobre ella.

## Requisitos funcionales
### Crear prospecciones (`ITPROSPCREAR`)
- RF-1: Con un **nombre de capa** (propone `UG1` y después el siguiente `UGn` libre), un modo y una selección de puntos de IM-Terra, guarda en cada punto la profundidad de esa capa y responde «**N puntos cambiados**» [APP]. El cuadro recuerda el modo [APP].
- RF-2: Modos [APP]: **con superficie** (la actual, una del conjunto o un fichero) = cota de la superficie − cota del punto; **coordenada Z** = la cota del punto; **manual** (0,500 de inicio) = el valor escrito; **código** = el valor de la posición 1 a 5 de un código separado por comas.
- RF-3: Un punto sin lo necesario (sin cota, fuera de la superficie, sin esa posición o con un texto que no es número) **no cambia**, y se dice cuántos y por qué [CÓDIGO]. Una profundidad **negativa** (punto por encima de la superficie) se guarda y se avisa [CÓDIGO].
- RF-4: Repetir una capa en un punto **sustituye** su valor; un punto puede tener muchas capas [APP]. El dato **viaja con el punto**: se conserva al guardar y reabrir el dibujo, al copiarlo y al editarlo con las órdenes de puntos de IM-Terra [CÓDIGO].

### Listar y borrar (`ITPROSPLISTAR`, `ITPROSPBORRAR`)
- RF-5: *Listar* deja elegir las capas y su **orden** y muestra *Nombre, X, Y, Z* y una columna por capa, con 3 decimales; salen los puntos que tengan alguna de las elegidas, con la casilla vacía donde falte [APP]. Se puede guardar o insertar en el dibujo como los demás listados [CÓDIGO].
- RF-6: *Borrar* deja elegir las capas y, por cada una, pregunta «**¿Seguro que quiere borrar las N prospecciones de la capa 'X'?**» (por defecto, No); solo quita esas capas, sin tocar los puntos [APP].

### Crear superficie geotécnica (`ITSUPGEOTEC`)
- RF-7: Con una **superficie de referencia** (la actual, una del conjunto o un fichero; triangulación o malla) y una **capa** de las que haya en el dibujo, escribe una malla `.MDE` **nueva** (propone `<referencia>-<capa>.MDE`; nunca sobrescribe sin preguntar) [APP][CÓDIGO].
- RF-8: Cota de cada nodo = cota de la referencia en él **menos** la profundidad; la profundidad es Σ(dᵢ/rᵢ) / Σ(1/rᵢ) sobre **todos** los sondeos de la capa, y en un sondeo, la suya [APP].
- RF-9: Nodos en **múltiplos** de la *dimensión de celda* (1,000), solo donde la referencia tiene cota [APP].
- RF-10: **Profundidad mínima** (marcada, 0,000): la profundidad no baja de ella [APP].
- RF-11: **Línea de contorno** (capa de polilíneas cerradas): solo quedan los nodos de dentro, borde incluido; no cambia cotas [APP]. **Ventana de actuación** (dos puntos): igual con un rectángulo [REF].
- RF-12: **Islas** (capa de polilíneas cerradas): dentro, borde incluido, la profundidad es la mínima (0 si no se marca) [APP]. Alrededor influyen: entran en la interpolación puntos con la profundidad mínima **a lo largo de todo el contorno de cada isla**, en sus vértices y cada *celda* como máximo, sin repetir (**decisión D-1**: tcpMDT solo usa el último lado dibujado).
- RF-13: Informa de los sondeos usados, los nodos creados y la profundidad mínima y máxima. Opciones **Añadir al conjunto** y **Hacerla la superficie actual**, desmarcadas [CÓDIGO]. No dibuja nada [APP].

### Comunes
- RF-14: Cuadros con vista previa; las cuatro entradas del menú lanzan su orden y dejan de estar pendientes; cinta, `ITAYUDA` y README [CÓDIGO].

## Requisitos no funcionales
- RNF-1: La geometría y el cálculo van en el núcleo, sin CAD, probados en `CoreTests` con las mallas de tcpMDT; sin dependencias nuevas.
- RNF-2: **Dato nuevo en el dibujo:** las prospecciones se guardan en cada punto **aparte** de los datos actuales, de modo que los puntos y dibujos que no las usen no cambian. No cambia ningún formato de fichero; la configuración gana las opciones de los cuadros.
- RNF-3: 500 sondeos y una malla de un millón de nodos en 10 s como mucho.

## Casos límite
Ningún punto con prospecciones; capa con **un solo** sondeo (toda la malla a esa profundidad); dos sondeos en el mismo sitio con distinta profundidad (se usa la media y se avisa); sondeo fuera de la referencia (cuenta en la interpolación, como tcpMDT con los de fuera del contorno); nombre de capa vacío; capa de contorno o de islas sin polilíneas cerradas; contorno que no deja ningún nodo; celda mayor que la superficie; malla de más de 4 millones de nodos (se pide confirmación); isla fuera de la superficie.

## Fuera de alcance
Prospecciones sobre los **puntos propios de tcpMDT** y lectura de las que él haya guardado en un dibujo (aquí, sobre puntos de IM-Terra); perfiles con estratos; impedir que dos capas se crucen; editar una profundidad suelta desde el listado; completar *Obtener Terreno Modificado*.

## Criterios de finalización
1. **Mallas de tcpMDT sin islas** (`terreno-UG1`, `ug1_min3`, `ug1_contorno`, `ug9_37`, `ug1_celda7`): los mismos nodos con dato y cotas a ≤ 0,001 m.
2. **Con islas** (`ug1_isla0`, `ug1_isla2`, `ug1_opciones`): los mismos nodos con dato; **dentro** de la isla, cotas a ≤ 0,001 m. Fuera, IM-Terra da **el mismo resultado** con `GEO-ISLA` y con `GEO-ISLA2` (D-1). Como control del cálculo, el núcleo reproduce las tres a ≤ 0,001 m cuando se le dan solo los puntos del último lado.
3. **Profundidades por modo** sobre los 7 puntos de prueba, a ≤ 0,001 m de las de tcpMDT: superficie (2, 6, 3, 8, 5, 1, 4), código posición 2, coordenada Z y manual 0,750, que sustituye a la anterior.
4. **Listado** con las mismas filas y columnas que el de tcpMDT, y **borrado** de una capa que deja intactas las demás.
5. **BricsCAD V25:** sonda de las cuatro órdenes y una pasada en pantalla de cada una; el dato sobrevive a guardar, reabrir y copiar un punto; **tcpMDT abre** la malla creada y sus cotas coinciden con las de la suya.

## Decisiones de Samuel (30/11/2026)
- **D-1 — Islas:** «Todo el contorno». La isla influye alrededor por todos sus lados y el resultado no depende de cómo se dibujó.

## Revisión de clarificación
- **Qué sondeos entran:** todos los puntos de IM-Terra del dibujo que tengan la capa, estén o no dentro de la referencia, del contorno o de la ventana [APP].
- **Sondeo sobre un nodo:** el nodo toma su profundidad; después se aplican las islas y la profundidad mínima.
- **Orden de las reglas** en cada nodo: contorno y ventana deciden si existe; en isla, la mínima; si no, interpolación y recorte por la mínima [APP].
- **Sin marcar la profundidad mínima:** no hay recorte y las islas valen 0.
- **Capas y mayúsculas:** `ug1` y `UG1` son la misma capa y se conserva el primer nombre escrito.
- **Referencia con malla:** se interpola en ella como en el resto de IM-Terra.

## Dudas abiertas
Ninguna que impida el plan. Sin observar en tcpMDT (§64): la ventana de actuación, una profundidad negativa, varias islas, una capa con un solo sondeo, puntos sin cota y las selecciones distintas de *Todos*.
