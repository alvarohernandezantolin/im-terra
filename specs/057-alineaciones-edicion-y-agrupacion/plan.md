# Plan 057 — Alineaciones ▸ Edición y agrupación de elementos

**Estado:** Aprobado (05/12/2026, «Sí, apruebo»: P-1 a P-6 como se proponían) · **Spec:** `spec_057.md` (aprobada el 05/12/2026, D-1 a D-10) · **Rama:** `desarrollo_samuel`

## Resumen
- **Núcleo:**
  - un **grupo de elementos** (`TraceGroup`): la lista ordenada de `TraceElement` de la 056 con su PK inicial;
  - un conjunto de **operaciones puras** sobre grupos (`TraceGroupOps`), una por orden, que devuelven el grupo nuevo y los mensajes de tcpMDT;
  - el paso de grupo a eje y de eje a grupo.
- **D-8 (lo que quedaba abierto en la spec):** se amplía `AxisElement` con la clotoide entre dos radios finitos (P-1), sin cambiar nada de lo que ya hay.
- **CAD:**
  - se lee la cadena de manejadores del elemento designado, ya sea de IM-Terra (`ALIN`) o de tcpMDT (`MDT`);
  - se aplica el resultado **en el sitio**, en una sola transacción (un solo `U`);
  - se escriben los enlaces de nuevo.
- **Cuadros nuevos:**
  - «Alineaciones», la lista del grupo;
  - «Edición de Curva», el vértice;
  - «Convertir a Eje».

## Módulos
### Núcleo (`src/IMTerra.Core/Alignments/` y `Axis/`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `Alignments/TraceGroup.cs` *(nuevo)* | `TraceGroup { List<TraceElement> Elements; StartPk }`, con `Length`, `Renumber()`, `IndexAtPk(pk)`, `Reversed()` (orden al revés, cada elemento con `Reversed()`, PK desde el inicial) y `Clone()`. `Continuity(group)` → lista de `TraceJoint { Index, Pk, X, Y, AzIn, AzOut, Gap, CurvatureJump }` con lo que no cumple: 0,001 m, 0,0001 gon y curvatura solo en las uniones con clotoide, como en la 056. | RF-1, RF-10 |
| `Alignments/TraceGroupOps.cs` *(nuevo)* | Operaciones puras; cada una devuelve un `TraceEdit` con el grupo o los grupos resultantes, qué índices se conservan, se crean o se quitan, y el mensaje:<br>• `Split(e, s)`: recta y curva en dos del mismo tipo; clotoide en R1↔Rm y Rm↔R2 con el mismo A.<br>• `Join(a, b)`, con los cuatro mensajes de [MSG 10].<br>• `Translate`, `RotateTo(azimut absoluto)` alrededor del origen, `CopyRange(i, j)`.<br>• `Chain(elementos, origen, pk0)` para *Agrupar*: el elemento más próximo al origen, encadenado por extremos e invertido donde haga falta; devuelve los motivos de lo que no entra [MSG 15].<br>• `AdaptToLines(i, j)`, `Connect(móvil, destino, pick)`.<br>• `EditVertex(i, A1, R, A2)` y `EditElement(i, nuevo)`, que mueve rígidos los siguientes.<br>• `Remove(i)`, `SetPk(i, pk)` y `Substitute(destino, nudo, tramo)`. | RF-2 a RF-9 |
| `Alignments/TraceClothoids.cs` | `CurveClothoidLines` admite **A1 = 0 o A2 = 0**: sin clotoide en ese lado, m = p = 0. Hoy exige A > 0. Así lo usa *Edición de Curva* para el C-C-C asimétrico de D-4. | RF-8 |
| `Alignments/TraceElement.cs` | `ToAxisElement()` ya no lanza con R1↔R2: da el `AxisElement` ampliado (P-1). Nuevo `FromAxisElement(e)` para *Desagrupar* un eje. | RF-10 |
| `Axis/AxisElement.cs` | Campo nuevo **`Radius2`** (P-1): el radio del extremo menos curvo de la clotoide, con 0 = infinito, que es lo que hay hoy. `PointAt`, `RadiusAt` y `EndAzimuth` lo usan; con `Radius2 = 0` el cálculo es exactamente el actual. | RF-10, D-8 |
| `Axis/AxisEdit.cs`, `AxisClothoid.cs`, `PlanAxis.cs`, `AxisReport.cs` | Copian e invierten `Radius2`. `AxisReport` escribe «(entre radios R1–R2)». `AxisClothoid` (*Editar Vértice* de ejes) rechaza con un mensaje un vértice con una clotoide entre radios. | D-8 |
| `Axis/TraceAxis.cs` *(nuevo)* | `ToAxis(grupo, nombre, pk, velocidad, categoría)` → `PlanAxis` más el informe de continuidad (filas de `comptan`/`compdis`); `FromAxis(eje)` → `TraceGroup`. | RF-10 |

### CAD (`src/IMTerra`)
| Fichero | Contenido | RF |
|---|---|---|
| `Cad/TraceGroupService.cs` *(nuevo)* | **`ReadGroup(id)`**:<br>• recorre los enlaces hacia atrás hasta el primero y luego hacia delante;<br>• sirve para `ALIN` y para `MDT`, y para una mezcla de los dos;<br>• devuelve los ids, los elementos, el PK inicial y los avisos (enlace roto, grupo cerrado; casos límite de la spec).<br>**`ApplyGroup(edit)`**:<br>• cambia en el sitio las entidades que se conservan (`Reshape`, ampliado a la clotoide `LWPOLYLINE` y a la `POLYLINE` de tcpMDT);<br>• crea las nuevas y borra las que sobran;<br>• pone siempre la capa y los colores de la configuración;<br>• escribe `ALIN` con PK y enlaces en todo el grupo y quita el `MDT` (P-5 de la 056).<br>Si una entidad no puede cambiar de forma en el sitio (por ejemplo, tcpMDT la dibujó con otro tipo), se borra y se crea otra, y se rehacen los enlaces de sus vecinos. | RF-11, RF-20 |
| `Commands/TraceEditCommands.cs` *(nuevo)* | Las 13 órdenes de D-9, cada una con su `Run…` interno para la sonda. Designación con un clic y el mensaje «La entidad seleccionada no es un elemento de trazado».<br>• Preguntas de tcpMDT: «Punto de Corte <Punto>/pK:», «¿Partir agrupacion? <S>», «Tipo de copia <Total>/Parcial:», «Seleccione Referencia/<Coordenadas>:», «Desagrupar elementos Ninguno/Seleccionar/<Todos>:»…<br>• *Conectar* se repite hasta Esc.<br>• *Agrupar* lista los motivos (D-10). | RF-12, RF-14 a RF-18 |
| `UI/TraceGroupForms.cs` *(nuevo)* | Cuadros:<br>• **«Alineaciones»**: lista con Tipo, P.K., X, Y, Azimut, Longitud, Radio, Parámetro y Radio Final, más la fila del final; *Editar…*, *Detalles…*, *Borrar…*, *P.K…*, *Invertir*, *Aceptar* y *Anular*; y una **vista previa del grupo** con el elemento elegido resaltado (P-3).<br>• **«Edición de Curva»**: Clotoide (A o L), Curva circular (R o L) y Clotoide (A o L), con recálculo al confirmar cada campo.<br>• **«Convertir a Eje»**: Nombre, P.K., Longitud (solo lectura), Velocidad, Categoría y *Exportar a fichero*.<br>• **Informe de continuidad**, con *Dibujar*.<br>Los cuadros de la 056 (`TraceElementForm`) ganan *Anterior…/Siguiente…* cuando se abren desde la lista. | RF-13, RF-19 |
| `Cad/TraceEditProbe.cs` *(nuevo)* | Sonda `ITPRUEBA057` (ver *Estrategia de pruebas*). | todos |
| Menú, cinta, ayuda | `MdtMenuData`: las 13 entradas pasan a su orden. `CommandTable`: panel «Editar alineaciones» con 13 botones y glifos Font-GIS comprobados. `ITAYUDA` y el README. | RF-21 |

## Decisiones del plan (aprobadas el 05/12/2026)
- **P-1 (D-8) Clotoide entre dos radios en el eje: se amplía `AxisElement`.**
  - **En el elemento:**
    - Campo nuevo `Radius2`: el radio con signo del extremo **menos curvo**, con 0 = infinito.
    - `Radius` sigue siendo el del extremo más curvo, y `Entering` dice si la curvatura crece.
    - Con `Radius2 = 0` todo es como hoy, así que **los ejes, perfiles, transversales y peraltes existentes no cambian**. Las pruebas actuales de ejes tienen que seguir pasando sin tocarlas.
  - **En los datos del eje en el dibujo** (versión 2):
    - dos tipos nuevos, **4** (entrada) y **5** (salida), con los mismos cuatro valores (longitud, radio, A);
    - `Radius2` se deduce de L = A²·|1/R − 1/R2|, así que el registro no crece.
  - **En el `.EJE`:** no se sabe cómo codifica tcpMDT esta clotoide (vacío V-06, `Ejes.md` §8: «no se sabe cómo se guarda el radio inicial»). Por eso:
    - *Convertir a Eje* con *Exportar a fichero* y una clotoide entre radios **crea el eje en el dibujo pero no escribe el `.EJE`**, y lo dice;
    - en la misma sesión de tcpMDT de la pasada en pantalla (con aviso previo) intento obtener el oráculo: *Convertir a Eje* de un grupo de tcpMDT con *Clotoide entre dos curvas* y leer su `.EJE`;
    - si sale, se escribe y se lee igual dentro de la 057; si no, queda como hasta ahora y se anota.
  - *Alternativa:* rechazar esos grupos en *Convertir a Eje* con un mensaje. Es más simple, pero deja fuera los ovoides, que son corrientes en trazado.
  - **Resuelto en la pasada en pantalla (05/12/2026):** tcpMDT escribe esa clotoide como un nodo con A y el radio de su final; el inicial es el del elemento anterior (`Funciones_probadas.md` §73.3). IM-Terra la escribe y la lee igual dentro de la 057.
- **P-2 Operaciones puras y aplicación única:**
  - Cada orden = lectura del grupo → operación del núcleo (sin CAD, probada en `CoreTests`) → `ApplyGroup` en una transacción.
  - Ninguna orden toca el dibujo hasta tener el resultado completo, así que un error no deja el grupo a medias.
- **P-3 Vista previa de «Alineaciones» dentro del cuadro:**
  - El grupo se dibuja en el propio cuadro, con el elemento elegido resaltado, como las vistas previas de ejes (`PreviewsAxis`).
  - Los cambios se acumulan en una copia y se aplican al pulsar *Aceptar* (*Anular* no toca nada, al contrario que tcpMDT, que recrea la entidad).
  - Así no hacen falta gráficos temporales en el dibujo, que en BricsCAD y AutoCAD se comportan distinto.
- **P-4 Identificación de lo que se conserva:**
  - Las operaciones dicen qué elemento del resultado viene de cuál del original.
  - **Partir:** el original queda como primera parte y se crea la segunda.
  - **Unir:** se conserva el primero y se borra el segundo.
  - **Editar vértice:**
    - las rectas y la curva se conservan;
    - una clotoide que pasa a A = 0 se borra;
    - una clotoide nueva se crea.
  - Así se cumple D-2: se conservan todos los manejadores que se pueden.
- **P-5 Destino de *Sustituir* (D-5):**
  - «Seleccione la agrupacion a insertar»: un elemento del tramo, que se toma entero.
  - «Seleccione el destino»: un elemento del grupo destino. Se toma el **nudo más próximo a la designación** como inicio y se busca más adelante el nudo donde acaba el tramo trasladado.
  - El tramo insertado se borra de su sitio y sus entidades pasan al grupo destino.
- **P-6 Desagrupar un eje:**
  - Lee el eje con `AxisService.Load` y dibuja sus elementos agrupados con los PK del eje, en la capa de la 056.
  - Borra la polilínea del eje.
  - Si el eje tenía alineaciones tipadas, avisa de que se pierden.
  - El `.EJE` exportado, si lo hay, no se toca.

## Estrategia de pruebas
- **`CoreTests` → `Alineaciones057Tests.cs`**, escritas antes que el código, con los oráculos de §73 a 0,001 m y 1e-5 gon:
  - **Partir** la curva R 52,2625 en PK 98,876 → dos arcos con el mismo centro, PK 78,352 y 98,876. **Unir** de vuelta → la curva original.
  - **Agrupar** las tres desagrupadas en desorden, con el origen en el final de la última recta y PK 1000 → inversión, PK 1000, 1072,79223457405 y 1124,3813924511, y longitud 197,174.
  - **Adaptar a Rectas** → vértice 420100, 4170000; PK 0 y 100.
  - **Conectar** → curva invertida con centro 420406,066, 4173035,3553.
  - **Girar** a 50 gon → centro del arco 420010,3553, 4169645,7107.
  - **Copiar** y **Desplazar** → traslaciones con los PK conservados.
  - **Convertir a Eje** → nodos del `alineaciones_057.EJE` a 0,001 m.
  - **Edición de Curva** con R −60 → L 47,124, conservando el ángulo.
  - **Sin oráculo** (por geometría):
    - *Partir* una clotoide (R1↔Rm↔R2 continua en punto, azimut y curvatura);
    - el C-C-C asimétrico (A1 40, A2 0);
    - *Sustituir*;
    - *Borrar* dentro del grupo;
    - *P.K.*;
    - la continuidad después de cada operación.
  - **Eje ampliado:** `AxisElement` con `Radius2` igual a `TraceElement` R1↔R2 en 50 puntos; ida y vuelta por los datos versión 2 (tipos 4/5); los ejes de las pruebas actuales sin cambios.
  - **Errores:** los mensajes de [MSG 9-15] y los casos límite de la spec.
  - **Rendimiento:** un grupo de 100 elementos en ≤ 200 ms (RNF-2).
  - **`MenuTests`:** recuentos y los 13 pares texto = orden.
- **Sonda `ITPRUEBA057`** en BricsCAD V25, con BricsCAD cerrado, copia de `config.xml` y restauración al acabar:
  - las 13 órdenes por sus `Run…`, sobre un dibujo nuevo y sobre una **copia** de `paso0_056.dwg` (grupos de tcpMDT);
  - en cada una: manejadores conservados, capa y colores, enlaces y PK, y un solo `U`;
  - *Convertir a Eje*, con el eje leído por `ITEJEINFO` y el `.EJE` abierto por `ITEJEIMPORTAR`;
  - los cuadros pintados y los glifos de la cinta.
- **Pasada en pantalla** de las 13 órdenes y los tres cuadros, **con aviso previo** porque entras por Escritorio remoto de Chrome. En la misma sesión, el oráculo de tcpMDT de P-1 si se puede.

## Riesgos
- **Ampliar `AxisElement`:** lo usan perfiles, transversales, peraltes y enlaces.
  - Se reduce con `Radius2 = 0` por defecto y con toda la batería de `CoreTests` de ejes sin cambios.
  - Las ramas que miran `Entering` (`AxisReport`, `AxisClothoid`, `PreviewsAxis`, `AxisSegments`) se revisan una a una.
- **Entidades de tcpMDT** que no se pueden cambiar en el sitio, como una clotoide dibujada como `POLYLINE` 2D: se recrean y se rehacen los enlaces de sus vecinos (P-4). Se comprueba en la sonda con la copia de `paso0_056.dwg`.
- **Sustituir** no tiene oráculo; la elección del nudo final puede no coincidir con lo que pretendía tcpMDT.
- **Interoperabilidad con tcpMDT:** los grupos tocados pierden el `MDT` y tcpMDT deja de verlos como grupo, igual que en la 056. Sin comprobar.
- AutoCAD no se puede compilar aquí.

## Cambios de formato y dependencias
- **Datos del eje (`INGEMISUR_TCP`/`EJE`, versión 2):** dos tipos de elemento nuevos, 4 y 5 (P-1).
  - Un IM-Terra anterior a la 057 los leería como clotoides de salida.
  - Solo aparecen en ejes con clotoides entre radios, que hoy no se pueden crear.
- `ALIN` y `config.xml` no cambian. Ninguna dependencia nueva.

## Tareas (se detallan en `tasks_057.md` tras aprobar)
- **T0:** pruebas del núcleo (`Alineaciones057Tests.cs`) y las del eje ampliado, primero.
- **T1:** `AxisElement.Radius2` y sus consumidores, datos versión 2 con tipos 4/5, y `ToAxisElement`/`FromAxisElement`.
- **T2:** `TraceGroup`, continuidad e inversión; `Split`, `Join`, `Translate`, `RotateTo` y `CopyRange`.
- **T3:** `Chain` (*Agrupar*), `AdaptToLines`, `Connect` y `Substitute`.
- **T4:** `EditVertex` (C-C-C asimétrico), `EditElement`, `Remove` y `SetPk`; `TraceAxis`.
- **T5:** `TraceGroupService`: lectura de cadenas `ALIN`/`MDT` y `ApplyGroup`.
- **T6:** las 13 órdenes.
- **T7:** cuadros «Alineaciones», «Edición de Curva», «Convertir a Eje» y el informe.
- **T8:** menú, cinta, ayuda, README y la sonda.
- **T9:** sonda, pasada en pantalla (con el oráculo del `.EJE` si se puede), validación y cierre.
