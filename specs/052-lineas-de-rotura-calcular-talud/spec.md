# Spec interna 052 — Líneas de Rotura: Calcular Talud

**Estado:** Hecha con reservas (02/12/2026; aprobada ese día con D-1 a D-6 como se proponían; validación en `VALIDACION_052.md`) · **Fase:** E2 · **Depende de:** 047 (techo de taludes `SlopeRoof`, contacto con el TIN `EarthContact`, taludes por lado), 050 (líneas de rotura), 005 (superficies, `Tin`), 045 (menú) · **Estimación:** M (3-4 días)

## Contexto y objetivo
Última entrada pendiente del menú *Líneas Rotura* de MDT25: **Calcular Talud**. A partir de una polilínea a una cota (constante o variable), un sentido y unos taludes, calcula la **polilínea de contacto** de los taludes con la superficie actual y, si se pide, dibuja las **líneas de rotura** entre la polilínea y el contacto y los **peines** (trazos largos y cortos). **No cambia la superficie**: sus salidas son dibujo. Es el «hermano pequeño» de *Movimientos de Tierras* (047): mismo techo de taludes, sin escribir un `.SUP`.

## Lo observado y lo que se sabe
[APP] es `Funciones_probadas.md` **§68** (volcados `t1` a `t8` en `_pruebas\talud_052\`) y §59; [REF] es `03_Modulos\Lineas_de_rotura.md` y el manual (cap. 3 pp. 73-75); [CÓDIGO] es el repo.
- **[APP]** Flujo: «Seleccione una polilinea», «<Seleccione punto exterior (direccion de los taludes)>/Ambos:» y un cuadro «Calculo de Talud»: *Cotas en la Polilínea* (mínima, media y máxima **del terreno** bajo ella) y *Cota de partida* (la de la polilínea, o «Variable» si sus vértices tienen cotas distintas); *Taludes* Ascendente (0,667) y Descendente (1,5) con «…» para uno por tramo; *Redondear Esquinas* con «…» (todos los vértices marcados por defecto); *Dibujar Lineas de Rotura*; *Dibujar Peines* con «…» (capas `SUP-TALUD-PEINES` roja y cian, 3 líneas cortas, separación 1, corta 1, larga 3, *Dibujar en 3D*). Recuerda las casillas.
- **[APP]** Crea **solo dibujo**: el contacto es una `POLYLINE` **3D** en `SUP-CONTACTOS` (a la cota del terreno); las líneas de rotura, `POLYLINE` 3D de dos vértices en `SUP-TALUDES` (una por vértice de contacto con distancia > 0); los peines, `LINE` en `SUP-TALUD-PEINES`, **roja = ascendente, cian = descendente**, con el trazo largo hasta el contacto y los cortos a **un tercio**.
- **[APP]** **Geometría exacta:** el contacto de una **cerrada** es el del techo de cuatro aguas de §59 —hacia fuera, *d* = la mayor distancia perpendicular a las rectas de los lados; hacia dentro, la menor—, con **83 y 67 vértices de contacto a ≤ 0,0001 m**. Una **abierta** usa la distancia perpendicular a cada tramo y, en los extremos, un «tapón» perpendicular a la polilínea; **solo el lado indicado** (o los dos con *Ambos*). El talud de cada tramo gobierna su franja. Ascendente = el terreno queda por encima de la cota (*z = c + d/t*, *t* = horizontal/vertical); descendente = por debajo (*z = c − d/t*).
- **[APP]** **Defectos de tcpMDT que no se copian:** dibuja **menos polilíneas de contacto de las que hay** (en una abierta con los dos taludes pierde el tramo ascendente de un lado, aunque sí dibuja sus líneas y peines); lanza a veces avisos del cuadro de *Movimientos de Tierras* («Falta el nombre del fichero de volumen», «…de la superficie con la modificación»); con una cota que el talud no alcanza no avisa y el contacto sigue sobre el talud hasta el borde de la superficie.
- **[CÓDIGO]** `SlopeRoof` (techo por lados con talud propio, hacia fuera o dentro; `EarthPolygon.CreateWithZ` admite cotas distintas por vértice) y `EarthContact.ByExplanada` (anillos y líneas abiertas del contacto con el `Tin`, ya dan el resultado de §59). **Falta** el techo de una polilínea **abierta** (tramos y tapones) y los peines. `BreaklineService` (050) crea y lee polilíneas y puntos; `Tin`/`SurfaceManager` dan la superficie actual.

## Usuarios
Proyectistas y topógrafos que necesitan ver dónde llega un talud antes de triangular o diseñar (caminos, plataformas, escombreras): el contacto y sus peines, y las líneas de rotura para cerrar la superficie.

## Historias
- H1: Quiero **ver el pie o la cabeza de un talud** que sale de una polilínea contra el terreno.
- H2: Quiero **peines** y **líneas de rotura** del talud para dibujar el plano y para triangular.
- H3: Quiero **taludes distintos por tramo** y **esquinas redondeadas**.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Earthworks/`, sin CAD)
- RF-1 (**techo de una polilínea abierta**): dada una polilínea abierta (rectas y arcos discretizados), su cota (constante o por vértice), el lado y los taludes ascendente y descendente (uno por tramo), da la **cota del talud en cada punto del lado indicado** como la **mayor distancia perpendicular** a las rectas de los tramos y a los tapones de los extremos [APP §68]. En una cerrada se usa el techo de la 047, hacia fuera o hacia dentro.
- RF-2 (**contacto**): el contacto es la intersección del techo con cada triángulo del terreno: segmentos sobre aristas del TIN, a la cota del terreno, con vértices en los cruces; **todas las cadenas** (descendente y ascendente, de un lado y del otro), cada una como una polilínea que **no** se corta donde cambia entre ascendente y descendente [APP §68, **D-2**].
- RF-3 (**líneas de rotura**): por cada vértice de contacto con distancia > 0, un segmento 3D del punto de la polilínea más próximo (pie de la perpendicular o esquina del abanico) a la cota de partida hasta el vértice de contacto [APP §68].
- RF-4 (**peines**): sobre cada lado, cada «separación» a lo largo de la polilínea, un trazo hacia el contacto: el **largo llega al contacto** y los **cortos** (el número configurado entre dos largos) miden *corta/larga* de la distancia; color de desmonte para el ascendente y de terraplén para el descendente; con el talud de un lado desactivado no se dibuja nada de ese lado (**D-3**) [APP §68].
- RF-5 (**redondeo**): con *Redondear* y los vértices elegidos (por defecto todos los convexos), en cada vértice elegido el techo es un **cono** centrado en él (*d* = distancia al vértice), no la esquina con inglete; dos vértices del contacto de `t6` lo cumplen a ≤ 0,001 m [APP §68]; **la discretización (nº de vértices) no se dedujo**.
- RF-6: Sin contacto en la superficie (el talud no la alcanza o la polilínea queda fuera) o con la polilínea fuera de la superficie: se **avisa** («No hay taludes que calcular», como tcpMDT) y no se dibuja nada; si el contacto llega al borde de la superficie, se corta ahí y se avisa (**D-5**).
### CAD (`src/IMTerra`)
- RF-7 (`ITROTTALUD`): pide la polilínea (o la toma de la selección) y el **sentido** (punto, o la opción *Ambos* en una abierta; una cerrada: dentro o fuera) y abre **un cuadro con vista previa** de la sección y de los peines: **Cota de partida** (la de la polilínea o una cifra; muestra las cotas del terreno bajo ella), **Taludes** ascendente y descendente (activables) con **uno por tramo** (editor de la 047), **Redondear esquinas** con los vértices (todos / ninguno / designar), **Dibujar líneas de rotura**, **Dibujar peines** con sus parámetros y capas. Recuerda lo último.
- RF-8: Dibuja el contacto en `SUP-CONTACTOS` (polilíneas 3D, magenta), las líneas de rotura en `SUP-TALUDES` (azul) y los peines en `SUP-TALUD-PEINES` (rojo y cian, 3D opcional), **creando las capas que falten** con esos nombres y colores, **sin cambiar la capa actual** ni el dibujo existente; cuenta lo dibujado en la línea de comandos. Se deshace con **un solo `U`**.
- RF-9: El menú *Calcular Talud…* deja de estar pendiente; botón en la cinta, `ITAYUDA` y README; ajustes recordados (`AppSettings`).

## Requisitos no funcionales
- RNF-1: El cálculo va en el núcleo, sin CAD, probado en `CoreTests` con los volcados de §68; sin dependencias ni formatos nuevos; la configuración gana opciones **opcionales**.
- RNF-2: Una polilínea de 100 vértices sobre un TIN de 100 000 triángulos en ≤ 5 s.
- RNF-3: `ITMOVTIERRAS`, las órdenes de la 050 y la 051 no cambian de comportamiento.

## Casos límite
Polilínea con arcos; abierta de un solo tramo; cerrada cóncava (sin oráculo, igual que la 047); polilínea con cotas distintas y «Variable»; talud 0 (vertical) o negativo; cota de partida igual a la del terreno (distancia 0); contacto que cruza otro contacto o el borde de la superficie; sin superficie actual (se dice); superficie de malla regular (se convierte a TIN como la 047); varias polilíneas a la vez (una por una); polilínea en capa bloqueada o apagada; peines de longitud cero; punto de sentido sobre la polilínea.

## Fuera de alcance
Escribir un `.SUP` (es *Movimientos de Tierras*); unidades de obra y volúmenes; reproducir los avisos espurios del cuadro de tcpMDT; *Intervalo* de tramos con tres puntos (se designan de uno en uno o con la vista previa); el redondeo exacto de tcpMDT (se declara).

## Criterios de finalización
1. **Cerrada hacia fuera** (`Explanada1`, *c* = 579,428, 0,667 y 1,5; `t1`): los **83 vértices de contacto** de tcpMDT, cada uno con uno nuestro a **≤ 0,01 m** (y z ≤ 0,01), y **79 líneas de rotura**; los peines: **299 rojos y 331 cian**, con la longitud de los largos y de los cortos ≤ 1 cm de la distancia al contacto en su lugar.
2. **Cerrada hacia dentro** (`t8`): **67** vértices de contacto y **63** líneas de rotura (misma tolerancia).
3. **Abierta, un lado y los dos taludes** (`t2`): la parte descendente (10 vértices) a ≤ 0,01 m, y la ascendente (7 vértices, `t3`) **dibujada** por nosotros aunque tcpMDT no la dibujara (D-2); **15 líneas de rotura**. Con **solo Ascendente** (`t3`): 7 vértices y 6 líneas. Con ***Ambos*** (`t4`): 10 + 7 vértices y 33 líneas.
4. **Taludes por tramo** (`t5`): con el tramo diagonal a 1,000, el contacto cumple *d = 1,000·Δz* perpendicular a ese tramo (≤ 0,01 m) y **16 líneas de rotura**.
5. **3D con cota «Variable» y redondeo** (`t6`) y **cota 1000 solo descendente** (`t7`): cada vértice de nuestro contacto cumple la cota del techo (con el cono del redondeo) a ≤ 0,01 m y queda sobre el terreno; el **nº de vértices** del redondeo **no** se exige igual al de tcpMDT (47).
6. **Propiedades:** el contacto cae sobre aristas del TIN y a la cota del terreno; ascendente y descendente suman todo el contacto; el techo cumple *z = c ± d/t*; **la superficie no cambia**.
7. **BricsCAD V25:** sonda de `ITROTTALUD` con las tres situaciones (cerrada, abierta, *Ambos*) y una pasada en pantalla; AutoCAD sin compilar aquí.

## Decisiones propuestas (D-1 a D-6)
- **D-1 — Alcance.** Propuesta: **cerradas (fuera y dentro) y abiertas (un lado o *Ambos*)**, con taludes por tramo, redondeo, líneas de rotura y peines. Alternativa: solo cerradas (reusa la 047 y deja las abiertas para después).
- **D-2 — Contacto completo.** tcpMDT deja sin dibujar el tramo ascendente (o descendente) de un lado en las abiertas y dibuja dos polilíneas en las cerradas. Propuesta: **dibujar todas las cadenas**, una polilínea por cadena **continua** (sin cortarla donde cambia de ascendente a descendente). Alternativa: copiar lo de tcpMDT (menos polilíneas).
- **D-3 — Talud desactivado.** Propuesta: sin la casilla de un talud **no se calcula ni se dibuja** nada de ese lado (tcpMDT dibuja peines de longitud cero). Alternativa: copiar los peines vacíos.
- **D-4 — Comando y capas.** Propuesta: un solo **`ITROTTALUD`** (panel «Líneas de rotura»), capas **`SUP-CONTACTOS`, `SUP-TALUDES` y `SUP-TALUD-PEINES`** como tcpMDT (el manual dice `SUP-TALUDES-PEINES`; la aplicación, la primera). Alternativa: `SUP-TALUDES-PEINES` del manual.
- **D-5 — Talud que no alcanza el terreno.** tcpMDT no avisa y dibuja el contacto sobre el talud hasta el borde de la superficie. Propuesta: **cortar en el borde de la superficie y avisar** de cuántos puntos quedaron sobre el talud. Alternativa: copiar tcpMDT sin aviso.
- **D-6 — Peines: posición.** tcpMDT empieza el primer trazo a 0,275 m del inicio de un tramo (no se dedujo por qué). Propuesta: **primer trazo a media separación del inicio** y exigir en las pruebas el número aproximado (±3 %) y las longitudes, no la posición. Alternativa: copiar 0,275 m.

## Revisión de clarificación
- **Superficie actual:** como la 047, la actual o una del conjunto; sin superficie se dice y no se hace nada.
- **«Cotas en la polilínea» del cuadro:** son del **terreno** bajo la polilínea (mínima, media, máxima), no de la polilínea.
- **Nombres:** la orden es `ITROTTALUD` (la cinta solo admite letras).
- **No se escribe `.SUP`** ni se suma al conjunto de superficies (a diferencia de `ITMOVTIERRAS`).
- **Capa actual:** tcpMDT deja `SUP-CONTACTOS` como actual; IM-Terra **no** la cambia (como en la 051).

## Dudas abiertas
Ninguna que impida el plan. Sin observar en tcpMDT (§68): talud por tramo del terraplén e *Intervalo* de tramos; forma exacta del redondeo; polilíneas con arcos o cóncavas; el contacto que cruza el borde de la superficie; *Dibujar en 3D* de los peines; el mensaje «Calculando Taludes»; la numeración de los tramos.
