# Spec 064a — Longitudinales ▸ ficheros `.LON` (Crear, Editar, Utilidades y Regresión)

**Estado:** Aprobada (11/12/2026, «Sí, apruebo»; D-4 a D-7 como se proponen); hecha con reservas (11/12/2026, `VALIDACION_064a.md`) · **Rama:** `desarrollo_samuel` · **Depende de:**
- 020 (`LonFile`, `TraFile`);
- 016 y 006c (`ITPERLON`, `ProfileDrawer` y los datos `PERFIL` del terreno dibujado);
- 060 (`PlanAxis`, `AxisQuery.Project`);
- 063 (`GradeCompare`, el listado de *Comparar Rasantes*);
- 034 (`ManualEntryForm` de la entrada manual de transversales, `ITTRAEDITAR` como modelo de editor);
- 009 (listados);
- 045 (menú).

**Estimación:** 3 días.

## Contexto y objetivo
Primera parte de la 064 (D-1): las 11 entradas del menú *Longitudinales* que trabajan sobre ficheros `.LON`.
- *Crear Perfil*: Convertir Perfil de Dibujo, Convertir de Transversales, Convertir un PK de Transversales y Entrada de Perfil.
- *Editar*: Desplazar P.K., Desplazar Cotas e Invertir Perfil.
- *Utilidades*: Mezclar Longitudinales, Mezclar con Transversales y Comparación de Perfiles.
- *Obtener Perfil por Regresión*.

El Paso 0 (`Funciones_probadas.md` §84) las hizo todas en tcpMDT. Los oráculos están en `_pruebas\longitudinales_064a\`.

## Usuarios
Proyectistas y topógrafos que preparan perfiles longitudinales para dibujarlos o para la rasante.

## Historias
- **H1:** quiero corregir un `.LON` sin editarlo a mano: cambiar su PK de origen, subir o bajar todas las cotas, o darle la vuelta.
- **H2:** quiero juntar dos perfiles del mismo eje, o completar uno con la cota de eje de los transversales, y ver en qué se diferencian dos perfiles.
- **H3:** quiero sacar un longitudinal de un `.TRA` (por el eje o a una distancia), o un corte concreto como perfil.
- **H4:** quiero escribir un perfil a mano, o recuperarlo de un perfil dibujado o de una polilínea.
- **H5:** en una línea eléctrica o un camino sin superficie, quiero el perfil de los puntos levantados junto al eje, sin triangular.

## Lo observado (§84)
- **Editar.** Las tres órdenes reescriben el `.LON` dejando un `.BAK`:
  - *Desplazar P.K.* suma una constante a las distancias (PK inicial nuevo);
  - *Desplazar Cotas* suma una constante a las cotas;
  - *Invertir* da d' = Lmax − d en orden creciente, con cotas y códigos.

  Fallos de tcpMDT: las tres pierden la cabecera `*`; *Invertir* corta el código en el primer espacio y convierte las líneas `*` en dos vértices (Lmax; 0).
- **Mezclar Longitudinales:** primer y segundo `.LON` y salida.
  - Une los vértices ordenados por PK y **conserva los PK repetidos** (primero el del primer fichero).
  - Lleva la cabecera del primero.
- **Mezclar con Transversales:** `.LON` y `.TRA`, sin salida: reescribe el `.LON` con `.BAK`.
  - En cada PK del `.TRA`, la cota y el código del vértice del eje sustituyen al vértice del mismo PK o se añaden.
  - El resto de vértices se queda.
- **Comparación de Perfiles:** los dos `.LON` → PK inicial y final y cortes (vértices, intervalo 10, distancias) → listado P.K., Cota Perfil 1, Cota Perfil 2 y Dif. Cota (1 − 2), con el pie con los dos nombres. Es el esquema de *Comparar Rasantes*.
- **Convertir de Transversales:** un vértice por corte del `.TRA`, sin código.
  - Con *Distancia a Eje* 0, la cota del eje.
  - Con otro valor, la cota interpolada en el corte a esa distancia.
- **Convertir un PK de Transversales:** el corte de un PK como perfil, con distancia = desplazamiento − primer desplazamiento, y cotas y códigos del corte.
- **Entrada de Perfil:** `.LON` nuevo o existente (lo carga) → tabla Distancia, Cota y Código.
  - Intro añade el vértice en su sitio por distancia; una distancia repetida da «ERROR: Vértice repetido».
  - Al elegir una fila, sus valores pasan a los campos. Sin *Modo Inserción*, Intro modifica esa fila.
  - *Borrar* quita la fila elegida; *Anular* no escribe.
- **Obtener Perfil por Regresión:** eje (o `.EJE`) → cuadro → salida.
  - Opciones del cuadro: PK inicial y final, PK adicionales, *Franja de Regresión* (5), *Interpolar Extremos*, *Interpolar Vértices con Cota Nula*, *Seleccionar Puntos* y código del punto o número del punto.
  - Los puntos a ≤ franja a cada lado del eje se proyectan y conservan su cota. En un PK repetido se queda el primero.
  - Los extremos se extrapolan con los dos vértices vecinos.
  - Las cotas 0 se interpolan entre sus vecinos.
  - Los PK adicionales se interpolan, con el código «Distancia Especificada».
- **Convertir Perfil de Dibujo:**
  - perfil de MDT → intervalo de PK → los vértices dentro del intervalo, sin interpolar en los cortes;
  - polilínea suelta → PK inicial, cota inicial y escalas H y V → PK = PK₀ + Δx·H/1000 y cota = cota₀ + Δy·V/1000 desde el primer vértice.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Profile/` o `Road/`, sin CAD)
- **RF-1, editar un `.LON`:** desplazar PK (PK inicial nuevo), desplazar cotas (constante) e invertir (d' = Lmax − d, orden creciente). Conservan la cabecera, los códigos enteros y los vértices repetidos. [§84, `e01`-`e03`; D-6]
- **RF-2, mezclar dos `.LON`:** unión ordenada y estable por PK, con los repetidos y la cabecera del primero. [§84, `m01_mezclar.LON`]
- **RF-3, mezclar con un `.TRA`:** para cada perfil del `.TRA`:
  - la cota del eje es la del vértice de desplazamiento 0, o la interpolada en 0 si no lo hay;
  - el código es el de ese vértice, o ninguno;
  - sustituye al vértice del `.LON` con el mismo PK (tolerancia 1 mm) o se inserta en su sitio. [§84, `x01_mezclatra.LON`]
- **RF-4, comparar dos `.LON`:** las filas de `GradeCompare` (inicio, final, vértices de los dos, múltiplos del intervalo desde el PK inicial y PK dados), con la cota de cada perfil interpolada y Dif. = 1 − 2.
  - Fuera de un perfil la cota queda en blanco.
  - Listado «Comparación de Longitudinales» con los nombres de los dos. [§84, `c01_comparar.txt`]
- **RF-5, longitudinal desde un `.TRA`:** un vértice por perfil con la cota a la *distancia a eje* dada (interpolada linealmente entre los vértices del corte).
  - Si la distancia cae fuera de un corte, ese PK se omite con aviso.
  - Sin código. [§84, `t01_tra_d0.LON`, `t02_tra_d2_5.LON`]
- **RF-6, un corte como perfil:** el perfil del PK pedido (tolerancia 1 mm; si no está, error con los PK disponibles), con distancia = desplazamiento − primer desplazamiento y cotas y códigos del corte. [§84, `p01_pk5.LON`]
- **RF-7, perfil por regresión:**
  - **Entrada:** eje en planta, puntos (X, Y, Z, número y código) y opciones (PK inicial y final, franja > 0, PK adicionales, extremos sí/no, cota nula sí/no, código o número).
  - **Puntos:** se proyectan sobre el eje (`AxisQuery.Project`). Entran los que tienen |desplazamiento| ≤ franja, PK en [inicial, final] y no caen en la prolongación del eje. En un PK repetido (1 mm) se queda el primero, en el orden de entrada.
  - **Cota nula:** con la opción activada, las cotas 0 se interpolan entre los vecinos con cota. Con la opción desactivada, esos vértices se quitan (D-7).
  - **PK adicionales:** se interpolan después de resolver las cotas nulas, con el código «Distancia Especificada».
  - **Extremos:** si se piden, se añaden el PK inicial y el final, extrapolados con los dos primeros y los dos últimos vértices (D-7).
  - **Errores:** con menos de dos vértices, error.
  - **Oráculos:** [§84, `r02`-`r04`, salvo lo que cambia D-7]
- **RF-8, perfil desde un dibujo:**
  - para un perfil de IM-Terra, con su marco: PK = PK₀ + (x − x₀), cota = plano de comparación + (y − y₀)/exageración;
  - para una polilínea suelta, PK = PK₀ + Δx·H/1000 y cota = cota₀ + Δy·V/1000, desde el primer vértice;
  - en los dos casos, solo los vértices dentro del intervalo de PK pedido, sin interpolar en los cortes. [§84, `d01`, `d02`; DXF `paso0_064a.dxf`]
- **RF-9, entrada manual:** modelo de la tabla, sin CAD:
  - insertar en orden por distancia, rechazando una distancia repetida («Vértice repetido»);
  - modificar una fila (si cambia la distancia, se reordena);
  - borrar una fila;
  - cargar un `.LON` existente. [§84, `n01_entrada.LON`]

### CAD (`src/IMTerra`)
- **RF-10, Editar** (`ITPEREDITAR`): un cuadro de opciones con la operación (Desplazar P.K., Desplazar Cotas o Invertir), el valor, el fichero y el fichero de salida.
  - Con salida vacía, reescribe el mismo fichero dejando un `.BAK`, como tcpMDT e `ITTRAEDITAR`.
  - Las tres entradas del menú llaman a esta orden.
- **RF-11, Mezclar Longitudinales** (`ITPERMEZCLAR`): primer y segundo `.LON` y salida → RF-2 → mensaje con los vértices de cada uno y los del resultado.
- **RF-12, Mezclar con Transversales** (`ITPERMEZCLATRA`): `.LON` y `.TRA` → RF-3 → reescribe el `.LON` con `.BAK` (o una salida opcional) y da un mensaje con los vértices sustituidos y añadidos.
- **RF-13, Comparación de Perfiles** (`ITPERCOMPARAR`): los dos `.LON` → cuadro con PK inicial y final, vértices, intervalo y distancias → RF-4 en la ventana de listados (txt, csv e impresión de la 009).
- **RF-14, Convertir de Transversales** (`ITPERDETRA`): `.TRA`, distancia a eje y salida → RF-5.
- **RF-15, Convertir un PK de Transversales** (`ITPERPKTRA`): `.TRA`, PK (lista con los del fichero) y salida → RF-6.
- **RF-16, Entrada de Perfil** (`ITPERENTRADA`): `.LON` nuevo o existente → cuadro con la tabla (RF-9), los campos Distancia, Cota y Código, *Modo Inserción* y *Borrar*.
  - *Aceptar* escribe el fichero; *Cancelar* no escribe nada.
  - Si el fichero ya existía, deja un `.BAK`.
- **RF-17, Obtener Perfil por Regresión** (`ITPERREGRESION`): eje dibujado o `.EJE` → cuadro con las opciones de RF-7.
  - Los puntos son todos los puntos de IM-Terra del dibujo, o los designados con *Seleccionar puntos*.
  - Después pide la salida, escribe el `.LON` (RF-7) y da un mensaje con los puntos usados, los descartados por la franja y los de PK repetido.
- **RF-18, Convertir Perfil de Dibujo** (`ITPERDEDIBUJO`): designar el terreno de un perfil de IM-Terra o una polilínea → (polilínea: PK inicial, cota inicial y escalas H y V) → intervalo de PK (todo por defecto) → salida → RF-8.
- **RF-19, menú, cinta y ayuda:** las nueve órdenes en el menú (las 11 entradas pasan a hechas) y en la cinta, con `ITAYUDA` y el README.

## Requisitos no funcionales
- **RNF-1, pruebas del núcleo:** en `CoreTests`, con los oráculos de `_pruebas\longitudinales_064a` (`ITCP_PRUEBAS25`), comparando los valores con 0,001:
  - `e01`-`e03`, sin las dos líneas (Lmax; 0) del fallo de *Invertir*;
  - `m01`, `x01` (desde `SoleraB.LON` y `Solera8.TRA`) y `c01`;
  - `t01`, `t02` y `p01`;
  - `r03` y `r04` (salvo el extremo final, D-7);
  - `d02` desde los vértices del DXF;
  - y la entrada manual con los pasos de `n01`.
- **RNF-2, sonda en BricsCAD:** `ITPRUEBA064A`, en BricsCAD V25:
  - *Regresión* con los puntos de `puntos_regresion2.txt` insertados en el dibujo;
  - *Convertir Perfil de Dibujo* con un perfil de `ITPERLON` y con la polilínea de `paso0_064a.dxf`.
- **RNF-3, formato:** todos los `.LON` se escriben con `LonFile` (`%8.3f%9.3f` y código, CRLF), no con la variedad de formatos de tcpMDT (D-5). Ningún fichero de tcpMDT en el repo; AutoCAD y BricsCAD comparten las fuentes.

## Casos límite
- **Ficheros:** `.LON` sin vértices o con PK que decrecen (*Mezclar* y *Comparar* los ordenan antes, con aviso). La salida igual a una de las entradas: se pide confirmación, como al sobrescribir.
- **Invertir** un perfil de un solo vértice, que queda igual.
- **Regresión:**
  - sin puntos en la franja: error;
  - todos los puntos con cota 0: error;
  - PK inicial mayor que el final, o franja ≤ 0: error, como el aviso de tcpMDT «La franja de regresion no puede ser nula».
- **Perfil desde un dibujo:** un perfil de IM-Terra sin datos `PERFIL` (versión anterior) se trata como polilínea suelta, con aviso.

## Fuera de alcance
- El botón *Dibujar…* del listado de *Comparación*: el dibujo de dos perfiles juntos ya lo hace `ITCOMPARAR`.
- *Pedir Códigos* de la entrada manual: en tcpMDT estaba desmarcado y el código se pedía igual.
- Reproducir los formatos de cada orden de tcpMDT y sus fallos (D-5 a D-7).
- Las entradas del perfil dibujado (064b) y la catenaria (064c).

## Decisiones (11/12/2026)
- **D-1:** reparto 064a, 064b y 064c.
- **D-2:** *Líneas Eléctricas* al final.
- **D-3:** *Revisar Perfil* como tabla propia, en la 064b.

## Decisiones aprobadas con la spec (11/12/2026)
- **D-4, nombres:** `ITPEREDITAR` (las tres de *Editar*), `ITPERMEZCLAR`, `ITPERMEZCLATRA`, `ITPERCOMPARAR`, `ITPERDETRA`, `ITPERPKTRA`, `ITPERENTRADA`, `ITPERREGRESION` e `ITPERDEDIBUJO`.
  - Siguen el prefijo de `ITPERLON` e `ITPERLIST`.
  - *Editar* va en una sola orden, como `ITRASEDITAR` e `ITTRAEDITAR`.
- **D-5, formato y cabecera:** un solo formato (`LonFile`).
  - Las órdenes que reescriben un `.LON` conservan su cabecera `*`.
  - Las que lo crean desde un `.TRA` copian la del `.TRA`; *Regresión* pone la del eje si viene de un `.EJE`.
  - tcpMDT pierde la cabecera en casi todas.
- **D-6, Invertir:** sin los fallos de tcpMDT: conserva el código entero y no convierte la cabecera en vértices.
- **D-7, Regresión según el manual, no según tcpMDT:**
  - el extremo final llega al PK final con los dos últimos vértices; tcpMDT llega al final del eje con la recta primer-último;
  - con *cota nula* desactivada, el vértice se quita; tcpMDT lo deja con cota 0;
  - los PK adicionales se interpolan después de las cotas nulas; tcpMDT da 691,03 y 547,18 en `r02`.
  - Se declara en la validación como diferencia buscada.

## Dudas abiertas (se resuelven en el plan)
- **P-1:** *Mezclar con Transversales* en un PK del `.TRA` que esté fuera del `.LON` (antes del primero o después del último): tcpMDT lo añade (PK 0 a 25 entraban). Propuesta: añadirlo igual.
- **P-2:** *Convertir de Transversales* con una distancia a eje fuera de algunos cortes. No se probó en tcpMDT. Propuesta: omitir esos PK con aviso, como dice RF-5.

## Criterios de finalización
1. RF-1 a RF-6 y RF-8 reproducen los oráculos de tcpMDT con 0,001, salvo las diferencias declaradas (D-5, D-6).
2. *Regresión* reproduce `r03` y `r04` (sin el extremo final) y da los valores del manual en los casos de D-7.
3. La entrada manual repite los pasos de `n01` (orden, repetido, modificar y borrar) y da su fichero.
4. Sonda `ITPRUEBA064A` en verde en BricsCAD V25 y pasada en pantalla de los cuadros.
5. Menú, cinta y ayuda al día; `CoreTests` sin fallos nuevos.
