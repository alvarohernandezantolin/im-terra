# Spec interna 057 — Alineaciones ▸ Edición y agrupación de elementos

**Estado:** Hecha con reservas (05/12/2026; ver `validacion.md`) · aprobada (05/12/2026, Samuel: «Sí, apruebo») · **Fase:** E2 · **Depende de:** 056 (`IMTerra.Core/Alignments`, datos `INGEMISUR_TCP`/`ALIN`, `TraceService`, cuadros de los aislados), 006a-006d (`PlanAxis`, `AxisElement`, `AxisService`), 020 (`.EJE`), 045 (menú) · **Estimación:** L (5 días)

## Contexto y objetivo
Segunda de las tres specs que completan el menú *Alineaciones* de MDT25:
- 056, dibujo de elementos: hecha.
- **057, edición y agrupación**: esta.
- 058, librería y editor tabular.

Cubre 13 entradas del menú:
- *Editar…*, *Borrar*, *Partir*, *Unir*, *Copiar*, *Desplazar*, *Girar*, *Sustituir* y *Adaptar a Rectas*. Hoy apuntan en el menú a `~ITALINEDITAR`, que edita las alineaciones tipadas de un eje y no elementos sueltos.
- *Conectar Elementos*, *Agrupar Elementos* y *Desagrupar Elementos*, que hoy no tienen orden.
- *Convertir a Eje…*, que hoy apunta a `~ITALINCALCULAR`.

El objetivo es cerrar el ciclo de diseño de la planta: se dibujan los elementos (056), se editan, se encadenan y se agrupan, y se convierten en un **eje** de IM-Terra que ya usan perfiles, rasantes y transversales.

## Lo observado y lo que se sabe
**Fuentes:**
- [APP] `Funciones_probadas.md` **§73**, con los volcados A-R en `_pruebas\alineaciones_057\volcado.txt` y los dibujos `alineaciones_057.dwg` y `paso0_057.dwg`. También §72 (056) y §15.
- [REF] `03_Modulos\Alineaciones.md` §3 (de *Editar* a *Convertir a Eje*), §3.0, §5 y §11, y `02_Dialogos\dialogos_Alin.md` (`editalin`, `editpkalin`, `curva`, `_ag`, `_ant_sig`).
- [MSG] `alin.msg`, grupos 9-17.
- [CÓDIGO] el repo.

**Lo que se sabe:**
- **[APP §72 y 73] El grupo es una cadena:**
  - Cada elemento guarda su PK y los manejadores del anterior y del siguiente.
  - No hay un registro de grupo aparte.
  - La 056 ya escribe lo mismo en `INGEMISUR_TCP`/`ALIN` y lee el XDATA `MDT`.
- **[APP §73.1] tcpMDT vuelve a crear las entidades** en todas las órdenes, con manejadores nuevos, salvo en *Desagrupar*.
  - Unas veces quedan en la capa actual (*Unir*, *Girar*) y otras en `EJE-ALINEACIONES`.
  - Los bloques de alineaciones tipadas se arrastran sin recalcular, salvo en *Editar*.
- **[APP §73.2] Cada orden:**
  - **Partir:** por PK si está agrupado, o por longitud si está suelto. Luego «¿Partir agrupacion? <S>»:
    - con S, dos grupos, y el segundo conserva sus PK;
    - con N, un grupo de un elemento más.
    - Por punto tecleado no partió («(25 0)»).
  - **Unir:** dos elementos del mismo tipo en uno («Dos curvas unidas»); si no son del mismo tipo, «Ambos elementos deben ser del mismo tipo».
  - **Borrar:** borra el grupo entero, sin preguntar.
  - **Copiar:**
    - total: traslada el grupo a unas coordenadas, sin giro, con los mismos PK;
    - parcial: el tramo entre dos elementos, agrupado, más **dos `LINE` de marca** que unen el tramo original con la copia.
  - **Desplazar:** el grupo, a unas coordenadas. Con «Referencia» solo movió el primer elemento, lo que parece un fallo.
  - **Girar:** **azimut absoluto** del primer elemento, alrededor del origen del grupo.
  - **Sustituir:** no se consiguió ejecutar.
  - **Adaptar a Rectas:** prolonga las dos rectas hasta su intersección, borra lo intermedio y deja las rectas agrupadas.
  - **Conectar:** invierte el elemento si hace falta, lo traslada y lo gira hasta el final del destino, tangente. **No agrupa.**
  - **Agrupar:**
    - admite selección en desorden;
    - el origen es el extremo designado, y **invierte** los elementos para recorrerlos desde él;
    - pide el PK inicial;
    - si no todo encaja: «No todos los elementos seleccionados se pueden agrupar ¿Quiere continuar?», y agrupa solo la cadena desde el origen, **sin listado de errores**.
  - **Desagrupar:**
    - «Ninguno/Seleccionar/<Todos>»;
    - con Todos, los mismos manejadores, enlaces vacíos y PK 0;
    - con un eje: borra el eje y dibuja sus elementos agrupados («3 elementos creados»).
  - **Convertir a Eje:**
    - cuadro con Nombre, P.K., Longitud, Velocidad, Categoría, *Exportar a fichero* y *Acotar Eje*;
    - borra los elementos y crea la polilínea del eje en la capa `EJE`;
    - el `.EJE` sale **sin bloque de alineaciones**.
  - **Editar:**
    - un elemento agrupado abre el cuadro «Alineaciones» (lista del grupo con *Editar*, *Detalles*, *Borrar*, *P.K.* e *Invertir*; *Insertar* y *Peraltes* desactivados);
    - con una curva entre dos rectas, *Editar…* abre **«Edición de Curva»** (clotoide, curva y clotoide);
    - un elemento suelto abre el cuadro de la 056.
    - Con una sola clotoide de entrada (A 40), tcpMDT **dibujó un arco erróneo**: unos 167°, que no acaba en la recta siguiente.
- **[REF §3]** Además:
  - *Eliminar* desde la lista desplaza los siguientes para mantener la continuidad;
  - *P.K.* cambia el PK de un elemento y reajusta los demás;
  - los cuadros `_ag` llevan *Anterior/Siguiente*;
  - un elemento solo puede estar en un grupo;
  - *Convertir a Eje* con varios elementos sueltos pide el origen y muestra `comptan`/`compdis` si no son tangentes o continuos;
  - las tolerancias son 0,0001 gon y 0,001 m.
- **[CÓDIGO] Ya existe:**
  - **056:**
    - `TraceElement` (recta, curva y clotoide R1↔R2, con `Reversed`, `PointAt` y `Sample`);
    - `TraceFit` (recortes, `AssignPk`);
    - `TraceClothoids` (C-C-C entre rectas);
    - `TraceService` (`ReadData` de `ALIN` y de `MDT`, `WriteData`, `Reshape` en el sitio, `Renumber`);
    - `TraceElementForm` y `TraceDetailsForm`.
  - **Ejes:**
    - `PlanAxis`/`AxisElement`, donde la clotoide **solo va de 0 a R**;
    - `AxisService.Create/Load` (capa `EJE`, datos `INGEMISUR_TCP`/`EJE`) y `AxisService.MarkIssues` (`ERROR_EJE`);
    - `AxisEje.Write` (`.EJE`).

## Usuarios
Proyectistas de trazado que ya han dibujado sus rectas, curvas y clotoides (056) y necesitan:
- retocarlas;
- encadenarlas en el orden de avance;
- moverlas como un bloque;
- convertirlas en el eje del proyecto.

## Historias
- **H1:** Quiero **editar un elemento**, por ejemplo el radio de una curva o las clotoides de un vértice, y que el resto del grupo siga continuo.
- **H2:** Quiero **agrupar** elementos dibujados en cualquier orden, eligiendo el origen y el PK, y saber qué no encaja.
- **H3:** Quiero **partir, unir, borrar, copiar, mover y girar** elementos o grupos sin romper sus datos.
- **H4:** Quiero **conectar** un elemento suelto al final de otro y **adaptar** un vértice a sus dos rectas.
- **H5:** Quiero **sustituir** un tramo del grupo por otra versión que he copiado y retocado aparte.
- **H6:** Quiero **convertir el grupo en eje**, con su nombre, PK, velocidad, categoría y `.EJE`, y poder deshacerlo con *Desagrupar*.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, grupo de elementos:**
  - Es una lista ordenada de `TraceElement` con un PK inicial.
  - Ofrece:
    - longitud;
    - PK de cada elemento;
    - localización por PK;
    - **comprobación de continuidad** entre consecutivos: posición a 0,001 m, azimut a 0,0001 gon y curvatura solo en las uniones con clotoide, como en la 056;
    - **renumeración** de los PK;
    - **inversión** del grupo: orden al revés, cada elemento invertido (RF-1 de la 056) y PK desde el inicial.
- **RF-2, Partir:**
  - Un elemento se parte en dos por un punto (su proyección sobre el elemento) o por una longitud o un PK.
  - La recta y la curva dan dos del mismo tipo.
  - La clotoide da **dos clotoides** (R1↔Rm y Rm↔R2, con el mismo A), con la geometría general de la 056.
  - El corte debe quedar a más de 0,001 m de los extremos.
  - Fuentes: [APP §73.2] [MSG 9].
- **RF-3, Unir:**
  - Dos elementos distintos, consecutivos (extremo común a 0,001 m), del mismo tipo y con azimut continuo (0,0001 gon) se juntan en uno:
    - las rectas, en línea;
    - las curvas, con el mismo centro y el mismo radio;
    - las clotoides, con el mismo A y radios encadenados (Rs₁ = Re₂).
  - Mensajes de [MSG 10]: «Ambos elementos deben ser distintos», «Ambos elementos deben ser del mismo tipo», «Los elementos no tienen un punto en comun.» y «Los azimuts no son iguales».
- **RF-4, Transformaciones de un grupo:**
  - **Trasladar** el origen a un punto.
  - **Girar** alrededor del origen hasta que el primer elemento tenga un azimut dado, que es un valor **absoluto** [APP §73.2].
  - **Copiar**: el grupo entero, o el tramo entre dos elementos, con los mismos PK.
- **RF-5, Agrupar:**
  - Recibe un conjunto de elementos en cualquier orden, un punto de origen y el PK inicial.
  - El primer elemento es el que tiene un extremo más próximo al origen; se invierte si ese extremo es su final.
  - Se encadena por extremos coincidentes (0,001 m), invirtiendo los elementos que haga falta, mientras haya continuidad (RF-1).
  - Devuelve el grupo y los elementos que no entran, cada uno con su motivo [MSG 15]:
    - «Hay elementos con azimuts no tangenciados»;
    - «Hay elementos que no son conecutivos»;
    - «No hay continuidad en la curvatura entre los elementos de trazado %d y %d»;
    - «ATENCION: Hay %d posibles elementos en la posición %d».
- **RF-6, Adaptar a Rectas:**
  - Recibe dos rectas de un grupo.
  - Las prolonga o recorta hasta su intersección y quita los elementos que hay entre ellas.
  - Errores: rectas paralelas, o intersección detrás del inicio de la primera o delante del final de la segunda.
  - Fuentes: [APP §73.2] [REF p.162].
- **RF-7, Conectar:**
  - El elemento que se conecta (o su grupo entero, si está agrupado) se invierte si el extremo designado es su final.
  - Luego se traslada y se gira hasta que su inicio coincide con el extremo del destino más próximo a su designación, con el azimut del destino en ese punto.
  - No agrupa [APP §73.2].
  - Fuentes: [REF p.164] [MSG 14].
- **RF-8, Edición dentro de un grupo:**
  - **Vértice (D-4):** una curva entre dos rectas, con o sin clotoides a cada lado, se recalcula como **C-C-C entre las dos rectas tomadas como infinitas**, con A1, R y A2. Un A = 0 significa que no hay clotoide en ese lado, así que la curva puede ser asimétrica.
    - Las rectas se recortan o se prolongan.
    - Si cambia la longitud del tramo, los PK siguientes se renumeran.
  - **Otro elemento:** sus nuevos datos (reglas de recálculo de la 056: el radio conserva el arco, etc.) y **los elementos siguientes se mueven sin deformarse**, trasladados y girados, para seguir continuos [REF p.158].
  - **Borrar uno:** se quita y los siguientes se mueven sin deformarse hasta el final del anterior [REF p.158].
  - **P.K.:** el PK de un elemento cambia el PK inicial del grupo para que ese elemento tenga el pedido.
  - **Invertir** el grupo (RF-1).
- **RF-9, Sustituir (D-5):**
  - Recibe un grupo destino, un tramo que se inserta y el extremo del destino donde empieza.
  - El tramo se traslada hasta que su inicio coincide con ese extremo y debe tener el mismo azimut allí.
  - Su final debe coincidir (0,001 m y 0,0001 gon) con un **nudo** del grupo destino, es decir, la unión entre dos elementos o un extremo, que esté más adelante.
  - Los elementos del destino entre los dos nudos se sustituyen por los del tramo, y los PK se renumeran.
  - Mensaje «Los azimuts son distintos» [MSG 12].
- **RF-10, De grupo a eje:**
  - El grupo se convierte en un `PlanAxis` con PK inicial, nombre, velocidad y categoría.
  - Hay un **informe de continuidad**, como `comptan`/`compdis`: PK, azimut de entrada y de salida y su diferencia, o X, Y y distancia, en cada unión que no cumple.
  - Con elementos sueltos, se encadenan como en RF-5 desde el origen elegido.
  - El eje admite la **clotoide entre dos radios finitos** (D-8).
  - Al revés: un `PlanAxis` da su lista de elementos (para *Desagrupar*).

### CAD (`src/IMTerra`)
- **RF-11, lectura y escritura de grupos:**
  - Un grupo se recorre por los manejadores, tanto los de `ALIN` (IM-Terra) como los de `MDT` (tcpMDT).
  - Al escribir siempre van datos `ALIN`, con PK y manejadores. Un elemento de tcpMDT que se modifica pierde su XDATA `MDT`, como en la P-5 de la 056.
  - Un elemento solo puede estar en un grupo.
- **RF-12, órdenes (D-9):** una por entrada, con los mensajes de tcpMDT:
  - `ITALINMODIFICAR` (Editar…), `ITALINBORRAR`, `ITALINPARTIR`, `ITALINUNIR`, `ITALINCOPIAR`, `ITALINDESPLAZAR`, `ITALINGIRAR`, `ITALINSUSTITUIR`, `ITALINADAPTAR`;
  - `ITALINCONECTAR`, `ITALINAGRUPAR`, `ITALINDESAGRUPAR`, `ITALINEJE` (Convertir a Eje…).
  - Se designa con un clic. Una designación que no es un elemento de trazado: «La entidad seleccionada no es un elemento de trazado» y se repite la pregunta.
- **RF-13, cuadros de *Editar*:**
  - **Elemento suelto:** el cuadro de la 056 (*Aplicar*, *Detalles*, *Invertir*).
  - **Elemento agrupado:**
    - cuadro **«Alineaciones»**: lista con Tipo, P.K., X, Y, Azimut, Longitud, Radio, Parámetro y Radio Final, con la fila del elemento resaltada;
    - botones *Editar…*, *Detalles…*, *Borrar…*, *P.K…* e *Invertir*;
    - *Editar…* abre «Edición de Curva» (Clotoide, Curva circular, Clotoide; A o L en cada una) si el elemento es una curva entre rectas, y si no, el cuadro del elemento con *Anterior…/Siguiente…* (`_ag`);
    - los cambios se ven en la vista previa del dibujo y se aplican al aceptar la lista.
  - Fuentes: [APP §73.2] [REF p.157-160].
- **RF-14, Partir y Unir:**
  - *Partir*:
    - «Punto de Corte <Punto>/pK:» si está agrupado y «<Punto>/Longitud:» si está suelto;
    - después «Elemento partido. ¿Partir agrupacion? <S>»;
    - con S, el grupo se parte en dos y cada parte conserva sus PK [APP §73.2].
  - *Unir*: «Seleccione elemento a unir:» y los mensajes de RF-3.
- **RF-15, Borrar:** borra el elemento y **todo su grupo**, como tcpMDT, sin pregunta [APP §73.2]. Un solo `U` lo recupera.
- **RF-16, Copiar, Desplazar y Girar:**
  - «Seleccione un grupo de elementos de trazado:», «Tipo de copia <Total>/Parcial:» y, en la parcial, el primer y el último elemento.
  - «Seleccione Referencia/<Coordenadas>:» y «Seleccione Referencia/<Azimut>:».
  - Con **Referencia** se designa otro elemento, y el punto o el azimut se toman de su extremo más próximo a la designación (D-6).
  - La copia parcial dibuja las **dos líneas de marca** (D-7).
- **RF-17, Sustituir, Adaptar y Conectar:** los mensajes de [MSG 12-14]. *Conectar* se repite hasta Esc.
- **RF-18, Agrupar y Desagrupar:**
  - *Agrupar*:
    - selección con ventana, «Seleccione origen:» y «PK inicial:»;
    - si algún elemento ya está agrupado: «Ha elegido elementos que ya estan agrupados. Quiere incluir todos los elementos del grupo»;
    - si no todo encaja: el aviso de tcpMDT y, además, **la lista de motivos** de RF-5 en la línea de comandos (D-10);
    - al acabar: «%d Elementos agrupados / Longitud total %0.3lf».
  - *Desagrupar*:
    - «Seleccione alineacion o eje:» y «Desagrupar elementos Ninguno/Seleccionar/<Todos>:»;
    - con Seleccionar, solo se sueltan los elementos designados y el resto queda en grupos consecutivos;
    - con un **eje** de IM-Terra se dibujan sus elementos agrupados («%d elementos creados») y se borra el eje (D-8).
- **RF-19, Convertir a Eje:**
  - Con un elemento de un grupo se toma el grupo entero. Con varios sueltos: «Seleccione elementos adicionales» y origen.
  - Cuadro «Convertir a Eje»:
    - Nombre;
    - P.K. (el del primer elemento);
    - Longitud, solo de lectura;
    - Velocidad y Categoría (las de la configuración de ejes);
    - *Exportar a fichero*.
  - Al aceptar:
    - se crea el eje con `AxisService.Create` en la capa `EJE`;
    - se **borran los elementos** (D-8);
    - si se pidió, se escribe el `.EJE` (020);
    - mensaje «%d Alineaciones convertidas a eje. Longitud total %0.3lf».
  - Si no hay continuidad: lista de RF-10 con *Dibujar*, que marca en `ERROR_EJE` con `MarkIssues`, y la pregunta «No todos los elementos seleccionados se pueden incluir en el eje ¿Quiere continuar?».
- **RF-20, resultado en el dibujo (D-2):**
  - Las entidades se cambian **en el sitio** siempre que se pueda y conservan su manejador. Solo se crean las nuevas (una parte de *Partir*, las copias, los elementos de un eje) y se borran las que sobran.
  - Capa y colores, siempre los de la configuración de la 056.
  - **Un solo `U`** deshace cada orden.
- **RF-21, menú y ayuda:**
  - Las 13 entradas de *Alineaciones* del menú pasan a su orden.
  - Botones en un panel de la cinta, «Editar alineaciones», con glifos Font-GIS comprobados.
  - `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** las operaciones sobre grupos (RF-1 a RF-10) están en el núcleo y se prueban en `CoreTests` con los casos de §73. La configuración no gana nada nuevo; si hace falta algo, va en una sección opcional.
- **RNF-2:** una operación sobre un grupo de 100 elementos tarda ≤ 200 ms en el núcleo.
- **RNF-3:** se compila para AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- **Grupo con enlaces rotos:** un manejador que no existe, o un anterior o siguiente que no apunta de vuelta. El grupo se corta ahí, se avisa y se sigue con lo que hay.
- **Grupo cerrado** (el último enlaza con el primero): se lee como abierto empezando por el designado y se avisa.
- **Partir:** por un punto que no cae dentro del elemento, o a menos de 0,001 m de un extremo. Se dice y no se parte.
- **Unir:** curvas del mismo radio con centros distintos, o clotoides con distinto A. Se dice y no se une.
- **Agrupar:**
  - con dos elementos que pueden seguir al mismo, aviso «ATENCION…» y se toma el primero;
  - con un solo elemento, grupo de uno.
- **Convertir a Eje** con un solo elemento, o con más de los que caben en los datos del eje (`MaxElements`): se dice.
- **Desagrupar un eje** con alineaciones tipadas (006d): se dibujan sus elementos y las alineaciones se pierden, avisándolo.

## Fuera de alcance
- *Insertar Antes/Después* y *Peraltes…* del cuadro «Alineaciones», que están desactivados en tcpMDT.
- *Acotar Eje*: IM-Terra aún no tiene esa orden (es otra entrada del menú *Ejes*).
- *Parámetros de Instrucción* de «Edición de Curva», que está desactivado en tcpMDT.
- `editlonclot`, la pregunta de qué conservar en la clotoide: se usan las reglas de recálculo de la 056.
- Escribir el XDATA `MDT` y los bloques de alineaciones tipadas (D-3). Librería y editor tabular (058).
- AutoCAD sin probar en vivo.

## Decisiones (aprobadas el 05/12/2026)
- **D-1, modelo de grupo:** la **cadena de manejadores** que ya escribe la 056 (anterior, siguiente y PK en `ALIN`), como tcpMDT. No hay registro aparte.
  - *Alternativa:* un diccionario de grupos en el dibujo. Duplicaría datos y se desincronizaría con *Copiar* y *Borrar* del CAD.
- **D-2, entidades:** **cambiar en el sitio** (se conserva el manejador, como la P-3 de la 056), siempre en la capa y con los colores de la configuración.
  - Es una diferencia declarada con tcpMDT, que las vuelve a crear y a veces las deja en la capa actual.
- **D-3, alineaciones tipadas:** **no se guardan** en los elementos (como en la 056), y *Editar* recalcula por geometría (RF-8).
  - *Convertir a Eje* da un eje sin alineaciones tipadas, igual que el `.EJE` de tcpMDT [APP §73.2].
- **D-4, editar un vértice:** «Edición de Curva» recalcula el **C-C-C asimétrico** entre las dos rectas (A1, R, A2, con A = 0 sin clotoide).
  - Con una sola clotoide, IM-Terra da la solución correcta. tcpMDT dibujó un arco erróneo, así que no se copia: diferencia declarada.
- **D-5, Sustituir:** según el manual (RF-9), porque no se pudo observar en tcpMDT. Se valida con la geometría, no con un oráculo.
- **D-6, Referencia en *Desplazar* y *Girar*:** el punto o el azimut se toman del extremo del elemento de referencia más próximo a la designación.
  - tcpMDT movió solo el primer elemento, lo que parece un fallo; no se copia.
- **D-7, Copiar parcial:** con las **dos líneas de marca**, como tcpMDT, en la capa actual y sin datos.
  - Así *Sustituir* tiene a la vista de dónde salió el tramo.
- **D-8, Convertir a Eje y Desagrupar un eje:**
  - Como tcpMDT, el eje **sustituye** a los elementos, que se borran, y *Desagrupar* un eje los vuelve a dibujar agrupados y borra el eje.
  - El eje tiene que admitir la **clotoide entre dos radios finitos**, que hoy `AxisElement` no tiene. Cómo hacerlo se decide en el plan.
- **D-9, órdenes:**
  - Una por entrada, con nombres sin cifras.
  - *Editar…* se llama **`ITALINMODIFICAR`**, porque `ITALINEDITAR` ya edita las alineaciones tipadas de un eje (006d) y se conserva.
- **D-10, errores de *Agrupar*:** además del aviso de tcpMDT, IM-Terra **lista los motivos** de los elementos que no entran (RF-5), que tcpMDT no muestra aunque tiene los mensajes [MSG 15].

## Criterios de finalización
1. **Pruebas del núcleo:**
   - con los casos de §73:
     - *Partir* la curva R 52,263 en PK 98,876 (dos arcos con el mismo centro, PK 78,352 y 98,876);
     - *Unir* de vuelta;
     - *Agrupar* en desorden desde el final (inversión, PK 1000; 1072,792; 1124,381);
     - *Adaptar a Rectas* (vértice 420100, 4170000; PK 0 y 100);
     - *Conectar* (centro 420406,066, 4173035,355, inversión);
     - *Girar* a 50 gon (centro 420010,355, 4169645,711);
     - *Copiar* y *Desplazar* (traslaciones);
     - *Convertir a Eje* (nodos del `.EJE` de §73 a 0,001 m);
   - y por geometría: *Partir* una clotoide, el C-C-C asimétrico, *Sustituir* y la continuidad después de cada operación.
2. **Las 13 órdenes funcionan en BricsCAD V25:** sonda `ITPRUEBA057` y pasada en pantalla, con un solo `U` y los grupos de tcpMDT de `paso0_056.dwg` leídos y editados.
3. **El eje creado** se lee con `ITEJEINFO` y su `.EJE` lo abre `ITEJEIMPORTAR`.
4. **Menú:** las 13 entradas cubiertas. `CoreTests` sin fallos nuevos.

## Clarificación (revisión propia, 05/12/2026)
- **PK tras *Partir* con «S»:** tcpMDT conserva el PK del segundo grupo. Se hace igual, y *Agrupar* permite renumerar.
- **Sentido de los elementos al agrupar:** se invierten los que lo necesitan, como tcpMDT. Una curva invertida cambia de signo de radio, no de geometría.
- **Grupos de tcpMDT:** se leen y se editan. Al tocarlos, sus elementos pierden el XDATA `MDT` y pasan a `ALIN`, igual que en la 056. tcpMDT dejará de verlos como grupo (interoperabilidad no comprobada, como en la 056).
- **Editar en grupo con clotoides entre curvas** (C-R-C, C-C): no es un vértice entre rectas, así que se edita el elemento y los siguientes se mueven (RF-8). Recalcular la construcción «entre curvas» queda fuera.

## Dudas abiertas
- ~~D-8: cómo se amplía el eje para la clotoide entre dos radios finitos.~~ Resuelto en el plan (P-1: `AxisElement.Radius2`) y en la pasada en pantalla: tcpMDT escribe esa clotoide en el `.EJE` con A y el radio de su final (§73.3).
