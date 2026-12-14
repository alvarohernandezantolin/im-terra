# Spec 064b — Longitudinales ▸ perfil dibujado

**Estado:** Hecha con reservas (11/12/2026; ver `validacion.md`) · aprobada (11/12/2026, «Sí, apruebo»; D-11 a D-16 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:**
- 016, 006c y 035 (`ITPERLON`, `ProfileDrawer`, datos `PERFIL`, guitarras);
- 064a (`LonFile`, `LonEntryForm`, `LonEdit`);
- 034b (vínculo de las matrices de transversales, modelo del vínculo del perfil);
- 063b (`ITTRAPLANTAPUN`, `ITTRAPROPIEDADES`);
- 060 (`PlanAxis`, `AxisQuery`);
- 009 (listados);
- 045 (menú).

**Estimación:** 4 días.

## Contexto y objetivo
Segunda parte de la 064. D-8 deja en esta spec 11 de las 13 entradas que trabajan sobre un perfil longitudinal ya dibujado; *Dibujar Hojas de Cartografía* y *Dibujar Sección en Perfil* van a una 064d.
- *Borrar Perfil*, *Revisar Perfil* y *Propiedades*.
- *Dibujo*:
  - Incorpora Perfil al Dibujo;
  - Proyectar Polilínea en Perfil, Proyectar Puntos en Perfil, Proyectar Puntos en Planta y Proyectar Longitudinal en Planta;
  - Rotular P.K. y Cota en Perfil, Insertar Bloques e Insertar Textos.

El Paso 0 (`Funciones_probadas.md` §85, oráculos en `_pruebas\longitudinales_064b\`) las hizo en tcpMDT, salvo *Revisar Perfil*: D-3 ya decidió una tabla propia en lugar del editor externo de Aplitop. Decisiones del 11/12/2026:
- D-9: `ITPERLON` guarda un vínculo con el perfil dibujado;
- D-10: *Propiedades* solo informa.

## Usuarios
Proyectistas que trabajan sobre el perfil longitudinal dibujado: lo completan con otros terrenos, puntos y líneas, lo rotulan y lo llevan a planta.

## Historias
- **H1:** quiero borrar de una vez un perfil dibujado y todo lo que le añadí.
- **H2:** quiero ver de qué fichero, eje y superficie sale un perfil, y sus PK y cotas.
- **H3:** quiero corregir el `.LON` de un perfil en una tabla y que el dibujo se actualice.
- **H4:** quiero ver sobre el perfil otro terreno, los puntos levantados y las líneas 3D (bordes, servicios), con sus datos.
- **H5:** quiero llevar a planta puntos que marco en el perfil, o el perfil entero como polilínea 3D.
- **H6:** quiero rotular PK y cota, poner bloques (árboles, postes) y textos sobre el perfil.

## Lo observado (§85)
- **Marco:** x = x₀ + PK e y = y₀ + (cota − plano de comparación)·H/V (H 1000 y V 100: 10 de Y por metro).
- **Cómo se pide el perfil:** las órdenes piden el terreno y casi todas después el eje (o `.EJE`). Lo nuevo va a la capa actual, salvo:
  - `LONG_PTPROY_ALZADO` y `LONG_PTPROY_PLANTA` (*Proyectar Puntos en Planta*);
  - la capa de la polilínea + «_Alzado» (*Proyectar Polilínea*).
- **Propiedades:** fichero, eje y superficie, PK inicial/final/longitud, cotas inicial/final/mín./máx. y media = (mín + máx)/2; *Actualizar automáticamente* atenuado.
- **Incorpora:** `.LON` → terreno → capa, color y nombre de la fila. Redibuja el perfil con el terreno nuevo en su capa y la fila encima de la guitarra.
- **Proyectar Puntos en Perfil:**
  - opciones: puntos de MDT o del dibujo, bloques o marcas, número/desplazamiento/cota/código, *Ignorar puntos exteriores* y altura;
  - con marcas, una directriz por punto: flecha en (PK, cota) y texto «N / D:desp / código / Z:cota»;
  - *Ignorar exteriores* descarta los puntos fuera del marco en cota.
- **Proyectar Polilínea:** cada polilínea 3D sale en el perfil con un vértice por vértice: PK proyectado y su cota.
- **Proyectar Puntos en Planta:** clics en el perfil → círculo de radio 0,1 en el perfil; bloque (escala 0,1) en X, Y del eje con Z = cota del clic; listado P.K., RET, X, Y, Z.
- **Proyectar Longitudinal en Planta:** polilínea 3D con un vértice por vértice del `.LON`, en el eje y con su cota.
- **Rotular P.K. y Cota:** horizontal/vertical, distancias y/o cotas, prefijo, altura y decimales. Por cada clic, «PK 265.48» y «Cota 1235.70», con la cota del punto designado.
- **Insertar Bloques:** bloque en el PK designado, a la cota del terreno + la altura; texto vertical debajo.
- **Insertar Textos:** hasta 4 líneas centradas (o a izquierda o derecha) entre dos puntos, con la anchura entre ellos.
- **Borrar Perfil:** borra el terreno, la guitarra, las ordenadas, el título y el eje del perfil; deja lo incorporado y lo añadido después.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, vínculo del perfil** (`ProfileLink`), con su texto de ida y vuelta:
  - nombre;
  - `.LON` de origen (o ninguno si sale de la superficie);
  - eje y superficie;
  - marco (origen, plano de comparación, exageración, PK inicial);
  - longitud y opciones de dibujo;
  - manejadores de sus entidades, agrupados: base, terrenos incorporados y añadidos (proyecciones, rótulos, bloques y textos).
- **RF-2, propiedades:** PK inicial y final, longitud, cotas inicial, final, mínima, máxima y media = (mín + máx)/2, como tcpMDT, del primer terreno. [§85: 0; 358,332; 358,332; 1234,047; 1234,412; 1232,863; 1235,102; 1233,982]
- **RF-3, proyección de puntos al perfil:** para cada punto (X, Y, Z, número, código), el PK y el desplazamiento sobre el eje y su posición en el perfil, con el texto de la marca según las opciones. *Ignorar exteriores* quita los que caen fuera del marco (en PK o por debajo del plano de comparación). [§85: los 14 de `puntos_regresion2.txt`, flechas y textos del DXF]
- **RF-4, proyección de polilíneas 3D:** un vértice del perfil por vértice de la polilínea (PK proyectado y cota). Los que caen fuera del eje se omiten. [§85: los 4 vértices de `polilinea3d.txt` → la POLYLINE `_Alzado`]
- **RF-5, del perfil a planta:**
  - punto designado (x, y del perfil) → PK, cota y X, Y del eje en ese PK;
  - el perfil entero → polilínea 3D con los vértices del `.LON` sobre el eje. [§85: listado de los PK 66,725 y 211,278; POLYLINE de 92 vértices]
- **RF-6, rótulos e inserciones:**
  - PK y cota de un punto designado, con prefijo y decimales;
  - posición del bloque: el PK designado, a la cota del terreno + la altura;
  - texto vertical bajo el bloque;
  - anchura y punto medio del texto entre dos puntos. [§85]

### CAD (`src/IMTerra`)
- **RF-7, `ITPERLON` guarda el vínculo** (D-9) y puede dibujar **un `.LON`** como terreno (D-12), además de la superficie y las curvas.
- **RF-8, Borrar Perfil** (`ITPERBORRAR`): designar cualquier entidad de un perfil con vínculo → borra todas las suyas (D-13) y el vínculo.
- **RF-9, Revisar Perfil** (`ITPERREVISAR`):
  - designar el perfil (o elegir un `.LON`) → `LonEntryForm` con *Desplazar P.K.*, *Desplazar Cotas* e *Invertir* (D-3);
  - al aceptar se guarda el `.LON` (con `.BAK`) y, si es un perfil dibujado, se redibuja en el mismo sitio con sus opciones.
- **RF-10, Propiedades** (`ITPERPROPIEDADES`): cuadro de solo lectura con RF-2, el fichero, el eje, la superficie, el nombre y el número de terrenos incorporados (D-10).
- **RF-11, Incorpora Perfil** (`ITPERINCORPORA`): perfil → `.LON` → cuadro (capa, color, nombre de la fila) → polilínea con el marco del perfil y una fila de guitarra con sus cotas (`AddGuitarRow`), registrados en el vínculo.
- **RF-12, Proyectar Puntos en Perfil** (`ITPERPROYPUN`):
  - perfil → eje (del vínculo o designado) → cuadro (origen de los puntos, marca o bloque, datos a rotular, ignorar exteriores, altura, capa) → marcas;
  - cada marca es una línea de la posición del punto al texto y un MText con los datos (D-14).
- **RF-13, Proyectar Polilínea en Perfil** (`ITPERPROYPOL`): perfil → eje → polilíneas 3D (designadas o de una capa) → polilíneas en el perfil en la capa «capa de origen + _Alzado».
- **RF-14, Proyectar Puntos en Planta** (`ITPERPLANTAPUN`):
  - perfil → eje → cuadro (bloque del dibujo o círculo, escala, capas `LONG_PTPROY_ALZADO`/`_PLANTA`) → clics;
  - círculo en el perfil y bloque en planta con Z;
  - al final, el listado «Puntos» (P.K., RET, X, Y, Z) en la ventana de listados.
- **RF-15, Proyectar Longitudinal en Planta** (`ITPERAPLANTA`): perfil o `.LON` → eje → polilínea 3D en la capa elegida.
- **RF-16, Rotular P.K. y Cota** (`ITPERROTULAR`): cuadro (sentido, PK y/o cota, prefijo, altura, decimales, capa) → perfil → clics. Dos textos por punto («PK …» y «Cota …»), con la cota del punto designado como tcpMDT (D-15).
- **RF-17, Insertar Bloques** (`ITPERBLOQUE`): cuadro (bloque del dibujo, factor de anchura, altura sobre el perfil, altura y texto, capa) → perfil → clics.
- **RF-18, Insertar Textos** (`ITPERTEXTO`): cuadro (estilo, altura, justificación, 4 líneas, capa) → dos puntos → MText.
- **RF-19, capas:** cada orden tiene en su cuadro una *Capa*. Vacía significa la capa actual, como tcpMDT, salvo las capas fijas de tcpMDT, que se proponen por defecto (D-16).
- **RF-20, menú, cinta y ayuda:**
  - las 11 entradas en el menú y en la cinta;
  - *Dibujar Perfil Simple* sigue en `ITPERLON`, ahora también con `.LON`;
  - `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1, pruebas del núcleo** (`CoreTests`), con los valores de `paso0_064b.dxf` y el marco del perfil de tcpMDT:
  - el vínculo de ida y vuelta;
  - las propiedades de `Solera.LON`;
  - las 14 marcas (PK, cota, texto);
  - la polilínea `_Alzado`;
  - el listado de *Proyectar Puntos en Planta*;
  - los 92 vértices en planta;
  - los rótulos, el bloque y el texto.
- **RNF-2, sonda `ITPRUEBA064B`** en BricsCAD V25: dibuja `Solera.LON` con `ITPERLON` y pasa las rutinas de las 11 órdenes, comparando con el DXF de tcpMDT (las posiciones relativas al marco).
- **RNF-3:** ningún fichero de tcpMDT en el repo. AutoCAD y BricsCAD con las fuentes compartidas. Los perfiles dibujados con versiones anteriores se tratan como «sin vínculo» con aviso, y piden redibujarlos.

## Casos límite
- **Perfil sin vínculo** (versión anterior o de tcpMDT): aviso y nada más. Las órdenes que solo necesitan el marco (rotular, bloques, textos, planta) siguen si el terreno tiene los datos `PERFIL`.
- **Puntos y polilíneas:** un punto o un vértice fuera del eje se omite con aviso; una polilínea que no es 3D da aviso, como «No es una polilínea 3D» de tcpMDT.
- **Revisar:** un perfil sin `.LON` (dibujado desde la superficie) se revisa sobre un `.LON` nuevo que se pide guardar.
- **Borrar:** una entidad del vínculo que el usuario ya borró se ignora.

## Fuera de alcance
- *Dibujar Hojas de Cartografía* y *Dibujar Sección en Perfil* (064d, D-8).
- *Actualizar automáticamente* (D-10).
- El editor gráfico de Aplitop y los ficheros `.LNS` (D-3).
- Las directrices múltiples (MLEADER) de tcpMDT: aquí son línea y MText (D-14).

## Decisiones (11/12/2026)
- **D-8:** 11 entradas ahora; *Hojas de Cartografía* y *Sección en Perfil* para una 064d.
- **D-9:** vínculo del perfil dibujado en `ITPERLON`.
- **D-10:** *Propiedades* solo informa.

## Decisiones aprobadas con la spec (11/12/2026)
- **D-11, nombres:** `ITPERBORRAR`, `ITPERREVISAR`, `ITPERPROPIEDADES`, `ITPERINCORPORA`, `ITPERPROYPUN`, `ITPERPROYPOL`, `ITPERPLANTAPUN`, `ITPERAPLANTA`, `ITPERROTULAR`, `ITPERBLOQUE` e `ITPERTEXTO`.
- **D-12, `ITPERLON` con `.LON`:** nuevo origen de terreno «Fichero .LON», como el *Dibujar Perfil Simple* de tcpMDT. Es necesario para *Revisar*, *Incorpora* y para comparar con tcpMDT.
- **D-13, Borrar:** borra todo lo registrado en el vínculo, también lo incorporado y lo añadido después; tcpMDT deja esas cosas sueltas en el dibujo.
- **D-14, marcas de puntos:** línea + MText en lugar de MLEADER, con el mismo texto y la misma posición relativa.
- **D-15, Rotular:** dos TEXT por punto, en lugar del bloque `rotinfodc` con las etiquetas cruzadas; los mismos textos («PK 265.48», «Cota 1235.70»).
- **D-16, capas:** las fijas de tcpMDT (`LONG_PTPROY_*`, «_Alzado») por defecto; en las demás, la capa actual si se deja vacía.

## Dudas abiertas (se resuelven en el plan)
- **P-1:** dónde guardar el vínculo: un `Xrecord` en el diccionario del dibujo, como el de las matrices de transversales (034b), o en los datos extendidos del terreno. Propuesta: `Xrecord`, por el tamaño de la lista de manejadores.
- **P-2:** en *Incorpora*, la fila nueva va debajo de la guitarra (`AddGuitarRow`) en lugar de encima, como tcpMDT. Propuesta: debajo, para no redibujar el perfil.

## Criterios de finalización
1. Las pruebas del núcleo reproducen las posiciones y textos de `paso0_064b.dxf`, el cuadro de *Propiedades* y el listado de *Proyectar Puntos en Planta*.
2. `ITPERLON` dibuja `Solera.LON` con el mismo marco que tcpMDT (H 1000, V 100, plano de comparación 1232,50).
3. Sonda `ITPRUEBA064B` en verde y pasada en pantalla.
4. Menú, cinta y ayuda al día; `CoreTests` sin fallos nuevos.
