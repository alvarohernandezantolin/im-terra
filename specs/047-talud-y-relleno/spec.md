# Spec interna 047 — Movimientos de tierras: Talud entre Superficies y Relleno a Cota

**Estado:** Hecha con reservas (30/11/2026; aprobada ese día: «Aprobada, al plan»; D-1 y D-2 decididas; validación en `VALIDACION_047.md`) · **Fase:** E2 · **Depende de:** 043 (movimientos de tierras), 005, 008, 042, 046 · **Estimación:** M-L (4-6 días)

## Contexto y objetivo
Dos de los ocho *Movimientos de Tierras* quedaron fuera de la 043 porque no se pudieron observar. Aprobado el grupo por Samuel el 30/11/2026 («Sí, adelante»).
- **Talud entre Superficies:** desde un contorno dibujado en el terreno, taludes hasta **otra superficie** en vez de hasta una cota: excavar hasta el muro de una capa, apoyar un relleno en una base.
- **Relleno a Cota:** llenar un hoyo o una balsa hasta una cota y saber su volumen y su recinto.

## Lo observado y lo que se sabe
Lo marcado [APP] está en `Funciones_probadas.md` **§63** (datos en `_pruebas\movtierras_047\`) y §59; [REF] es `03_Modulos\Superficies.md`; [CÓDIGO] es el repo.
- **[APP] Talud entre Superficies:** la polilínea cerrada es el **contacto** en el terreno; taludes **ascendente 1,5** y **descendente 0,667** (horizontal/vertical); hace falta una **superficie límite**. El talud sube o baja según el terreno quede por debajo o por encima de la límite, y **al llegar a ella la sigue**. *Interior*: fuera del contorno no cambia nada. *Exterior*: dentro no cambia nada y fuera, pasado el talud, queda **la límite en toda su extensión**, aunque salga del terreno.
- **[APP] Relleno a Cota:** se señala un punto; el recinto es el corte del terreno con la cota alrededor de él; dentro, la superficie queda **plana a esa cota** sin los vértices que había. «**Explanada errónea**» si el corte no se cierra; «**La cota debe ser mayor que …**» si no supera la del terreno en el punto.
- **[CÓDIGO]** La 043 da el techo de taludes con inglete (`SlopeRoof`), el contacto contra el TIN, la superficie nueva (`EarthSurface`), los volúmenes (008) y la suma al conjunto de superficies del trabajo (042). Hoy el objetivo del talud es siempre **una cota** o el terreno.

## Usuarios
Proyectistas y jefes de obra: excavaciones hasta una capa, balsas, huecos y acopios.

## Historias
- H1: Quiero excavar desde un contorno **hasta una superficie** (muro de capa, fondo previsto) y saber cuánto sale.
- H2: Quiero saber **cuánta agua o material cabe** en un hueco hasta una cota y ver su orilla.
- H3: Quiero que el resultado sea una superficie más del trabajo, sin tocar la de partida.

## Requisitos funcionales
### Talud entre Superficies (`ITTALUDSUP`)
- RF-1: Con una **polilínea cerrada**, una **superficie límite** (de fichero o del conjunto del trabajo) y los taludes ascendente (1,5) y descendente (0,667), generales o **distintos por lado**, se crea la superficie nueva [APP][CÓDIGO].
- RF-2: La polilínea toma la cota del terreno; en cada punto el talud **baja** si el terreno está por encima de la límite y **sube** si está por debajo; donde coinciden, mide cero [APP].
- RF-3: El talud termina donde encuentra la límite y a partir de ahí la superficie **sigue la límite** [APP].
- RF-4: **Hacia el interior:** fuera de la polilínea no cambia nada [APP].
- RF-5: **Hacia el exterior:** dentro de la polilínea no cambia nada; fuera, talud y después la límite, **solo donde hay terreno de partida**: el resultado no se sale de él (decisión D-1) [APP].
- RF-6: Si los taludes de lados opuestos se cruzan antes de llegar a la límite, el fondo queda donde se encuentran [CÓDIGO]; si en alguna parte la límite no existe o el talud no la alcanza, se avisa y **no se crea** una superficie incompleta.

### Relleno a Cota (`ITRELLENOCOTA`)
- RF-7: Se señala un punto; se propone la cota del terreno en él y se pide la cota de relleno, **mayor** que ella (si no, «La cota debe ser mayor que …») [APP].
- RF-8: El recinto es la curva cerrada del terreno a esa cota que **rodea el punto**; las zonas que sobresalen dentro (islas) quedan como están [APP]; el resto del interior queda plano a la cota.
- RF-9: Si la curva no se cierra dentro de la superficie, el relleno **rebosa**: se avisa «Explanada errónea», **se dice hasta qué cota se puede rellenar sin que rebose** y no se crea nada (decisión D-2) [APP].
- RF-10: Informa del **volumen**, el **área** del recinto y la profundidad máxima.

### Comunes
- RF-11: El resultado se escribe en un `.SUP` **nuevo** (el de partida no se toca), se suma al conjunto del trabajo como «Proyecto», se dibujan los contornos (`SUP-CONTACTOS` en el talud; `SUP-EXPLANADA` en el relleno) y se dan **desmonte y terraplén** frente a la superficie de partida (TIN exacto o mallas de 1 m), como en la 043 [APP][CÓDIGO]. En *Hacia el exterior* se dan **dos cifras** con su área: la **del talud** (hasta su contacto con la límite, que es lo que mide tcpMDT al contestar *No*) y la **total** de la superficie nueva, que incluye todo lo que queda sobre la límite y puede ser mucho mayor [APP].
- RF-12: Cuadros con vista previa; las dos entradas del menú lanzan su orden y dejan de estar pendientes; cinta, `ITAYUDA` y README [CÓDIGO].

## Requisitos no funcionales
- RNF-1: Geometría en el núcleo, sin CAD, probada en `CoreTests` con las salidas de tcpMDT; sin dependencias nuevas ni cambios de formato.
- RNF-2: Un contorno de 100 vértices sobre dos superficies de 100 000 triángulos en ≤ 10 s.

## Casos límite
Polilínea no cerrada o que se cruza; fuera del terreno; límite que no cubre la zona; límite igual al terreno; talud vertical (0); contorno cóncavo; punto fuera de la superficie; punto en una cresta (no hay hueco); cota igual a la de un vértice del terreno; varios hoyos unidos al subir la cota; relleno que toca el borde de la superficie.

## Fuera de alcance
*Designar* contacto o explanada; redondear esquinas y peines; unidades de obra; material y textura de agua; usar la superficie límite como referencia de los volúmenes (la pregunta de tcpMDT); *Obtener Terreno Modificado* y Geotecnia.

## Criterios de finalización
1. **Relleno** de `hoyo.SUP` en (1030, 2030) a 102: recinto con los 18 vértices de tcpMDT (≤ 1 mm) y **1 155,556 m²** (± 0,01) *[corregido al validar: decía 1 155,566, calculado con los vértices redondeados de tcpMDT; el valor exacto es 10400/9]*; volumen exacto **1 051,852 m³** (± 0,01) y, por mallas de 1 m, a ≤ 0,5 % de 1 047,000; la superficie coincide con `hoyo2.SUP` (cotas ≤ 1 mm en 10 000 puntos). Con 107 avisa de que rebosa y dice que se puede rellenar **hasta 104,500** (sin llegar a ella), y con 99, la cota mínima.
2. **Talud interior** con `limite.SUP`: cotas a ≤ 0,05 m de `terreno2.SUP` en 10 000 puntos y desmonte a ≤ 0,5 % de 13 703,971 m³.
3. **Talud que cruza** (`limite_cruza.SUP`): igual criterio frente a `terreno4.SUP`; desmonte a ≤ 0,5 % de 598,078 y terraplén de 546,840 m³.
4. **Talud exterior:** cotas a ≤ 0,05 m de `terreno3.SUP` en 10 000 puntos **dentro del terreno de partida**; la superficie no se sale de él y dentro de la polilínea no cambia. Las cifras del talud y total son las del volumen exacto entre las superficies (estimadas en el Paso 0 en unos 15 800 y 108 300 m³). Los 13 817,383 m³ de tcpMDT no se exigen: solo cuentan las celdas de 1 m enteras dentro del contorno (1 801 de unos 1 946 m²).
5. **BricsCAD V25:** sonda de las dos órdenes y una pasada en pantalla de cada una; tcpMDT abre los `.SUP` resultantes.

## Decisiones de Samuel (30/11/2026)
- **D-1 — Talud hacia el exterior:** «Solo donde hay terreno».
- **D-2 — Relleno que rebosa:** «Decir la cota máxima».

## Revisión de clarificación
- **El recinto** (RF-8) es la parte conectada del terreno **por debajo** de la cota que contiene el punto; su contorno exterior es la orilla y sus huecos, las islas. Si al subir la cota se unen dos hoyos sin llegar al borde, sigue siendo un recinto válido.
- **Cota máxima** (RF-9): la más baja a la que ese recinto toca el borde de la superficie; se puede rellenar **por debajo** de ella.
- **Sentido del talud** (RF-2): lo decide en cada punto el terreno frente a la límite, no el usuario; los dos taludes se piden siempre.
- **Volúmenes con la límite:** la pregunta de tcpMDT no se reproduce; las dos cifras de RF-11 cubren las dos lecturas.
- **Órdenes separadas** para las dos entradas del menú, para que cada una abra su cuadro.

## Dudas abiertas
Ninguna que impida el plan. Sin observar en tcpMDT (§63): una límite que los taludes no alcancen, una isla dentro del relleno y el exterior con la límite por encima.
