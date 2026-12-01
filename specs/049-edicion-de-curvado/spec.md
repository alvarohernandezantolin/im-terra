# Spec interna 049 — Edición de curvado: cotas especiales, modificar, añadir vértices, borrar y detectar errores

**Estado:** Hecha con reservas (01/12/2026; aprobada ese día; D-1 y D-2 decididas el 30/11/2026 y D-3 a D-5 con el plan; validación en `validacion.md`) · **Fase:** E2 · **Depende de:** 001 (curvado y etiquetas), 022b (curvas), 045 (menú) · **Estimación:** M (2-3 días)

## Contexto y objetivo
Son las **cinco entradas del menú *Curvado/Cartografía* que siguen «(pendiente)»**. Aprobado el grupo por Samuel el 30/11/2026 («Sí, adelante»). Con ellas ese menú queda sin pendientes.

## Lo observado y lo que se sabe
[APP] es `Funciones_probadas.md` **§65** (datos en `_pruebas\curvado_049\`); [REF] es `03_Modulos\Curvado.md`; [CÓDIGO] es el repo.
- **[APP] Cotas especiales:** una cota cada vez, en `CV-ESPECIAL`; el cuadro se repite hasta *Anular*. Las curvas de tcpMDT **coinciden exactamente** con las del motor de curvado de IM-Terra.
- **[APP] Detectar errores:** pone en rojo las curvas que, a lo largo de una línea, no cambian en el intervalo exacto; el sentido lo sacan las dos primeras; no dice cuántas.
- **[APP] Modificar curvas:** con una polilínea de referencia, quita el vértice más cercano a cada extremo y los de en medio y pone los de la referencia, que se borra. Por dos puntos, quita el lado con menos vértices tratando la curva como cerrada.
- **[APP] Añadir vértices:** entre los dos vértices del tramo señalado, con *Siguiente* y *Anterior*.
- **[APP] Borrar curvado:** confirma (No por defecto) y borra las capas del curvado y sus rótulos; «No hay curvado» si no queda.
- **[CÓDIGO]** IM-Terra curva con `ITCURVAR` (capas configurables), etiqueta con `ITETIQ`, borra rótulos con `ITBORRAETIQ` y edita curvas (022b).

## Usuarios
Topógrafos y delineantes que repasan el curvado antes de entregar un plano.

## Historias
- H1: Quiero una **curva a una cota concreta** sin volver a curvar todo.
- H2: Quiero **corregir a mano el trazado** de una curva sin redibujarla.
- H3: Quiero **encontrar las curvas con la cota mal**.
- H4: Quiero **quitar todo el curvado** de una vez sin tocar lo demás.

## Requisitos funcionales
### Cotas especiales (`ITCURVAESP`)
- RF-1: Con la superficie actual, un cuadro pide la **cota** y muestra la mínima y la máxima; dibuja las curvas de esa cota en la capa `CV-ESPECIAL` (elegible; amarilla si se crea), como polilínea o polilínea 3D, e informa «**N curvas dibujadas en la cota X**» [APP][CÓDIGO].
- RF-2: Después **vuelve al cuadro** con la misma cota, hasta *Cancelar*. Una cota fuera de la superficie dice «**Cota no definida en modelo digital**» y no dibuja [APP].

### Detectar errores (`ITCVERRORES`)
- RF-3: Pide punto inicial, punto final e **intervalo de cota** (mayor que cero) y toma las curvas **con cota constante** que la línea corta, de cualquier capa **visible** (las apagadas o inutilizadas no cuentan, decisión **D-5**), **en orden desde el punto inicial** [APP].
- RF-4: Marca en **rojo** cada curva, desde la segunda, cuya diferencia con la anterior no sea el intervalo en el **sentido de la serie** (±0,0001 m). El sentido es el de **la mayoría de los saltos** (decisión **D-2**); en empate, el del primero que no sea cero [APP].
- RF-5: Informa de **cuántas** ha cortado y **cuántas** ha marcado; las cortadas sin cota constante no cuentan y se dice [REF][CÓDIGO].

### Modificar curvas (`ITCVMODIFICAR`)
- RF-6: Se elige el método, **dos puntos** (por defecto) o **polilínea de referencia**, y se repite curva tras curva hasta Intro o Esc [APP].
- RF-7: **Referencia:** para cada extremo de la referencia se toma el vértice más cercano de la curva (en planta); se quitan esos dos y los de en medio y en su lugar van **todos los vértices de la referencia**, en el orden que sigue el sentido de la curva. La curva conserva capa, cota y propiedades; **la referencia se borra**. En una **cerrada**, de los dos lados que hay entre esos vértices se quita el **más corto** (decisión **D-4**) y la referencia se coloca en el sentido que empalma [APP].
- RF-8: **Dos puntos:** cada punto debe estar sobre la curva; en una curva **abierta** se quitan los vértices que quedan **entre** ellos, sin tocar los extremos; en una **cerrada**, los del lado **más corto**, medido **en metros en planta** (con empate, el de menos vértices; decisiones **D-1** y **D-3**). Si un punto no está en la curva: «**Algún punto no pertenece a la polilínea**» [APP][REF].

### Añadir vértices (`ITCVVERTICE`)
- RF-9: Se designa la curva por un **tramo**, que se resalta; se pide el punto con las opciones **Siguiente** y **Anterior** para cambiar de tramo, y el vértice se inserta entre sus extremos. La curva conserva capa, cota y propiedades. Se repite hasta Intro o Esc [APP].

### Borrar curvado (`ITCVBORRAR`)
- RF-10: Borra las curvas de las capas del curvado (las **normales** y **directoras** configuradas en *Curvar* y la de **cotas especiales**; la lista se puede cambiar antes) y, si se quiere, los **rótulos de curvas**; las cotas situadas no [APP][CÓDIGO].
- RF-11: Antes pregunta «**¿Seguro que desea borrar el curvado?**» diciendo cuántas curvas hay en cada capa y cuántos rótulos (**No** por defecto); si no hay nada, «**No hay curvado**» [APP].

### Comunes
- RF-12: Las cinco entradas del menú lanzan su orden y dejan de estar pendientes; cinta, `ITAYUDA`, README, y cuadro con vista previa donde hay opciones [CÓDIGO].

## Requisitos no funcionales
- RNF-1: La geometría va en el núcleo, sin CAD, probada en `CoreTests` con los volcados de tcpMDT; sin dependencias nuevas ni cambios de formato de fichero; la configuración gana una sección **opcional** que recuerda las opciones de estas órdenes.
- RNF-2: Cada orden se deshace con un solo `U`.

## Casos límite
Cota igual a la mínima o máxima de la superficie; superficie en malla; línea de comprobación que no corta nada o una sola curva; todas las curvas a la misma cota; intervalo decimal; curva cortada dos veces (cuenta cada corte, en su sitio de la serie); los dos extremos de la referencia junto al mismo vértice (se sustituye ese vértice); referencia igual a la curva; curva cerrada; curva 3D (los vértices nuevos toman la cota interpolada entre sus vecinos); tramo con arco (al insertar o quitar queda recto); polilínea en capa bloqueada; capas de curvado con entidades que no son curvas (no se tocan); polilínea ajustada con `PEDIT` (curva o *spline*): *Modificar* y *Añadir* no la editan y lo dicen, *Detectar errores* sí la cuenta, por su trazado.

## Fuera de alcance
Las entidades «Curva de Nivel» propias de tcpMDT; suavizar al curvar (ya está *Suavizado*); quitar las marcas rojas automáticamente (se deshacen con `U`); curvar zonas altas y bajas.

## Criterios de finalización
1. **Cotas especiales** en `hoyo.SUP` a 102,5 y 106,25: los mismos vértices que tcpMDT (≤ 1 mm), 1 y 4 curvas, y el aviso con una cota de 115.
2. **Errores:** con las dos primeras series de §65 marca **las mismas** curvas que tcpMDT; con la tercera (101, 100, 101, 102, 103) marca **solo la de 100** (D-2).
3. **Modificar:** con referencia, los mismos vértices que tcpMDT en sus dos ensayos; por dos puntos, igual que tcpMDT con los vértices 3 y 5, y con 2 y 5 quedan 1, 2, 5, 6 y 7 (D-1).
4. **Añadir:** los mismos vértices que tcpMDT.
5. **Borrar:** quedan las polilíneas de otras capas; sin curvado, «No hay curvado».
6. **BricsCAD V25:** sonda de las cinco órdenes y una pasada en pantalla de cada una.

## Decisiones de Samuel (30/11/2026)
- **D-1 — Modificar por dos puntos:** «Quitar los intermedios».
- **D-2 — Sentido en Detectar errores:** «El sentido de la mayoría».

Al aprobar el plan (01/12/2026, «Plan aprobado», con sus tres recomendaciones):
- **D-3 — «Lado más corto»:** en metros, en planta; con empate, el de menos vértices.
- **D-4 — Referencia sobre una curva cerrada:** se quita el lado más corto.
- **D-5 — Capas no visibles en Detectar errores:** no cuentan.

## Revisión de clarificación
- **Rojo:** se cambia el color propio de la entidad a 1, como tcpMDT; no se toca la capa.
- **Cota de una curva:** la elevación de una polilínea 2D, o la Z común de una 3D, línea o spline plana.
- **«Sobre la curva»** en RF-8: dentro de la distancia de designación del CAD; se toma el **vértice** más cercano al punto.
- **Dos puntos en el mismo vértice o en vértices contiguos:** no hay nada que quitar y se dice.
- **Rótulos en *Borrar curvado*:** los que IM-Terra reconoce como etiquetas de curva; los textos de otros programas se preguntan, como en `ITBORRAETIQ`.

## Dudas abiertas
Ninguna que impida el plan. Sin observar en tcpMDT (§65): detectar errores con las dos primeras a la misma cota o con curvas cortadas dos veces; modificar curvas cerradas, 3D o con arcos; borrar curvado con otras capas.
