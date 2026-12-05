# Plan 056 — Alineaciones ▸ Dibujo de elementos

**Estado:** Aprobado (05/12/2026, «Sí, apruebo»: P-1 a P-6 como se proponían; RF-8 corregido en la spec) · **Spec:** `spec_056.md` (aprobada el 05/12/2026, D-1 a D-7) · **Rama:** `desarrollo_samuel`

## Resumen
Un modelo nuevo de **elemento de trazado** en el núcleo (recta, curva y clotoide general, también entre dos radios finitos), con sus *Detalles*, y un **solucionador por procedimiento**. Cada solucionador devuelve:
- los elementos nuevos;
- cómo quedan las referencias (recortadas, prolongadas o con el sentido cambiado);
- el encadenamiento.

El CAD lee las referencias, que pueden ser elementos propios, de tcpMDT o `LINE`/`ARC` sueltos. Después dibuja el resultado en **una transacción**, para que un solo `U` lo deshaga todo. `AxisElement` y el eje (`ITEJE`, `.EJE`) no cambian en la 056 (ver P-1).

## Corrección de la spec
En RF-8, la *C-C de vértice* dice «L = R·θ/2 cada una». Lo correcto es **L = R·θ** (cada clotoide gira τ = L/2R = θ/2), y es lo que da el oráculo de §72: deflexión 50 gon = 0,7854 rad, R 50 → L 39,270 → A = √(50 · 39,270) = **44,311** ✓. Si apruebas el plan, lo corrijo en la spec.

## Módulos
### Núcleo (`src/IMTerra.Core/Alignments/`, sin CAD; espacio de nombres `IMTerra.Core`)
| Fichero | Contenido | RF |
|---|---|---|
| `TraceElement.cs` | `TraceKind` Line/Arc/Clothoid. `TraceElement { X, Y, Azimuth (gon), Length, Radius (curva, + horario), Re, Rs (clotoide; 0 = infinito), A, Pk }`. La clotoide general se calcula como un tramo de la clotoide de origen en curvatura 0: se desplaza desde s₀ = A²/Re hasta s₀ + L, que vale para 0 ↔ R, R ↔ 0 y R1 ↔ R2 del mismo signo, con `ClothoidMath.Local`. Métodos: `PointAt(s)`, `AzimuthAt(s)`, `RadiusAt(s)`, `End`, `EndAzimuth`, `Center` (curva), `Reversed()` (origen = final, Az + 200, radios con el signo cambiado), `Sample(intervalo)` (un vértice cada 1 m más el final, RF-12) y `ToAxisElement()` (solo para 0 ↔ R; lo usará la 057). Validaciones de RF-3 con los mensajes de `alin.msg`. | RF-1, RF-3, RF-12 |
| `TraceDetails.cs` | `Line(e)`, `Arc(e)` y `Clothoid(e)` → filas `{Nombre, Valor, Unidad}` con I/F/Az/L; Te, Ts, O, V, B, M, R, TeV, VB, D, C, C/2, BM, Ac, Av, Atc; Ot, Ts, V, R, A, L, X, Y, X0, Y0, TC, TL, Tau, incR, con las definiciones que reproducen §72. | RF-2 |
| `TraceRef.cs` | La referencia designada: recta (dos puntos, tomada infinita) o circunferencia (centro, R, arco inicial y final, sentido), el punto de designación y si sus extremos están libres. `FromLine`, `FromArc`, `FromTrace`. | RF-5 a RF-11 |
| `TraceBuild.cs` | Aislados y por puntos: `Line(origen, az, L)`, `Arc(origen, az, R, L | arco | azSalida)` con el recálculo R/L/arco, `Clothoid(origen, az, Re, Rs, A | L | azSalida)`, `ArcThreePoints`, `ArcOriginCenter` (D-6: camino más corto desde el origen; enfrente → horario). | RF-3, RF-4 |
| `TraceCurves.cs` | `ArcTangent(ref1, ref2, parámetro, valor)` con Radio / Longitud / Cuerda / Tangente / **Flecha = sagita** (D-7) / Punto de paso (la circunferencia por el punto tangente a las dos rectas; de las dos soluciones, la del lado del pick). `ArcBetween(ref1, ref2, R)` entre recta-curva o curva-curva: circunferencias desplazadas R ± Ri, hasta 4 soluciones ordenadas como el cuadro `cur2cur`, y la automática por D-4. `LineBetween(c1, c2)`: las 4 tangentes comunes y la más próxima a los picks. | RF-5 a RF-7 |
| `TraceClothoids.cs` | `CurveClothoidLines` (C-C-C: reutiliza la geometría de `AxisClothoid.Insert`, con A1 ≠ A2 o L1, L2), `ClothoidClothoidLines` (C-C de vértice, L = R·θ), `ClothoidLineClothoid` (C-R-C: tangente común a las circunferencias desplazadas por el retranqueo p(A, R)), `ClothoidClothoidCurves` (C-C entre curvas, en S o en C: Newton sobre A con la razón A1/A2 dada), `ClothoidBetweenCurves` (clotoide R1 ↔ R2: Newton sobre A hasta que la distancia entre centros sea la de las dos curvas), `ClothoidLineCurve` (A tal que p(A, R) = distancia recta-circunferencia) y `ClothoidLineEndPoint` (L y A tales que el final caiga en el punto; de ahí Rs). Cada uno con sus errores de `alin.msg`. | RF-8 a RF-10 |
| `TraceFit.cs` | `TraceResult { Nuevos, Referencias (recortadas, prolongadas o invertidas), Cadena (orden, sentido y PK desde 0), Mensaje }`. Recorte en los puntos de tangencia y prolongación sin pasar de la circunferencia completa. Si una referencia queda con longitud ≤ 0, no hay solución. Tolerancias 0,0001 gon y 0,001 m. Con *Modificar elementos* apagado (D-5) solo se devuelven los nuevos, que tampoco se encadenan. | RF-11 |

### CAD (`src/IMTerra`)
| Fichero | Contenido | RF |
|---|---|---|
| `Cad/TraceService.cs` | **Dibujar**: `LINE`, `ARC` y `LWPOLYLINE` (vértices sin abombamiento) en la capa y con los colores de la configuración (color en la entidad, o «por capa» si se elige). Datos `INGEMISUR_TCP`/`ALIN` (ver P-2). **Leer** una referencia en este orden: datos propios; XDATA `MDT` de tcpMDT (8772, 8771 con su sentido, 8769 con Re, Rs y A); `LINE`/`ARC` o polilínea de un tramo sin datos. **Aplicar** un `TraceResult`: crear, cambiar las referencias en el sitio (P-3) y escribir la cadena en todos. Todo en una transacción. | RF-13, RF-17, RF-18 |
| `Commands/TraceCommands.cs` | Las 14 órdenes `ITALIN…` y `ITALINDIBUJAR`, cada una con su `Run…` interno para la sonda. Las preguntas y los mensajes son los de tcpMDT («Seleccione una recta/curva», «Curva R=… L=…», …). Los parámetros de las órdenes de línea de comandos (opción de la curva tangente, A1/A2, R…) se piden con palabras clave, como tcpMDT, y se recuerdan. | RF-14, RF-17, RF-18 |
| `UI/TraceForms.cs` | Cuadros «Recta», «Curva circular» y «Clotoide»: campos de §72, «<» para designar, recálculo al confirmar cada campo, *Aplicar*, *Detalles…* e *Invertir* (ver P-4). Cuadro de *Detalles* con la tabla de RF-2 y el dibujo explicativo. Cuadro `cur2cur` con las 4 soluciones dibujadas y *Automático*. Paleta `ITALINDIBUJAR`: lista con iconos de los 14 y *Configuración…*. | RF-15, RF-16, RF-6 |
| `UI/TraceSettings.cs` | `TraceConfig` (capa `EJE-ALINEACIONES`, colores 3/2/1 o por capa, intervalo de la clotoide 1 m, tolerancias 0,0001 y 0,001, *Modificar elementos de referencia* sí) y lo último usado en cada orden. Sección **opcional** de `config.xml` (implementada como `Axis.AlignDraw`, junto a las demás opciones de ejes y alineaciones). | RF-16, RF-19 |
| `UI/PreviewsTrace.cs` | Vistas previas de cada parámetro: recta (origen, azimut y longitud), curva (radio, longitud, arco y azimut de salida), clotoide (Re, Rs, A y L con el cambio de curvatura), configuración (capa y colores con los tres elementos) y paleta (el croquis de cada procedimiento). | RF-15, RF-16 |
| `Cad/TraceProbe.cs` | Sonda `ITPRUEBA056` en BricsCAD V25 (`/b guion.scr`, dibujo nuevo). Comprueba:<br>• Las 14 órdenes por sus `Run…`, con la geometría de §72: entidades, capa, colores, datos y cadena.<br>• Las referencias recortadas y un solo `U` por orden.<br>• La lectura de los elementos de tcpMDT de una **copia** de `paso0_056.dwg` como referencias (base de datos aparte).<br>• Los cuadros pintados y los glifos de la cinta. | todos |
| Menú, cinta, ayuda | En `MdtMenuData`, las 15 líneas pasan a su orden completa (`Texto|ITALIN…`). `CommandTable` gana un panel «Dibujar alineaciones» con 15 botones y glifos Font-GIS comprobados. También `Plugin.cs` (`ITAYUDA`) y el README. | RF-19 |

## Decisiones del plan (a aprobar)
- **P-1 Elemento de trazado aparte de `AxisElement`:** la clotoide general (R1 ↔ R2) va en una clase nueva, `TraceElement`. `AxisElement`, `PlanAxis`, `ITEJE` y el `.EJE` no se tocan en la 056.
  - La 057 (*Convertir a Eje*) ampliará `AxisElement` cuando haga falta, con sus pruebas de eje.
  - Así la 056 no arriesga nada de lo que ya funciona.
  - *Alternativa:* ampliar ya `AxisElement`, lo que toca el dibujo del eje, el `.EJE` y las alineaciones tipadas.
- **P-2 Formato de los datos:** `INGEMISUR_TCP`, con el tipo `ALIN` y estos campos:
  - versión, tipo (R/C/K), sentido;
  - Re, Rs, A, azimut inicial y longitud;
  - PK;
  - anterior y siguiente como **manejadores 1005**, que el CAD traduce al copiar o insertar.
  - La geometría se recalcula desde estos datos y no desde los vértices, como hace tcpMDT.
- **P-3 Referencias cambiadas en el sitio:** al recortar o invertir se cambia la misma entidad, que **conserva su manejador**, y se actualizan sus datos.
  - tcpMDT las borra y las crea de nuevo con otro manejador; con el cambio en el sitio, las cadenas existentes no se rompen.
  - Un `ARC` invertido no cambia en el dibujo (un `ARC` siempre es antihorario); cambia el sentido en los datos, como el ±1 de tcpMDT.
  - Una `LINE` invertida intercambia sus extremos.
- **P-4 Cuadros de los aislados con bucle:** el cuadro se cierra al pulsar «<» o *Aplicar*, la orden designa o dibuja, y el cuadro se vuelve a abrir con los mismos valores.
  - Es como funcionan los cuadros DCL de tcpMDT y no hace falta interactuar con el CAD con el cuadro abierto, lo que en BricsCAD y AutoCAD se comporta distinto.
- **P-5 Elementos de tcpMDT que se recortan:** si una referencia lleva XDATA `MDT`, IM-Terra cambia su geometría, **le quita el XDATA `MDT`** (su PK y sus enlaces ya no valdrían) y le pone los datos propios, y lo dice en el mensaje.
  - *Alternativa:* no modificar los elementos de tcpMDT (usarlos solo como referencia y avisar).
- **P-6 Parámetros por línea de comandos:** las 11 órdenes que no son aisladas preguntan en la línea de comandos, como tcpMDT. Por ejemplo, «Radio/Longitud/Cuerda/Tangente/Flecha/Punto de paso <Radio>:» y luego el valor, con lo último usado por defecto.
  - Sin cuadro, y por tanto sin vista previa, igual que tcpMDT.
  - El cuadro de 4 soluciones de D-4 sí se abre.

## Estrategia de pruebas
- **`CoreTests` → `Alineaciones056Tests.cs`:** los oráculos de §72, a 0,001 m y 1e-5 gon:
  - *Detalles* de la curva aislada (Te, Ts, O, V, B, TeV 21,140, VB 4,285, C 38,942, BM 3,947, Ac, Av, Atc) y de la clotoide (Az 100, Re 0, Rs 100, A 60: Ts, V, X 35,884, Y 2,155, X0, Y0, TC 12,037, TL 24,041, Tau 11,459156, incR 0,539); *Invertir* → Az 311,459156, Re −100.
  - Curva tangente con R / L / C / T / F / P → radios 50, 63,662, 52,263, 60,355, 65,685 y 135,327.
  - C-C-C → L 32; C-C → A 44,311; clotoide entre curvas → A 70,137; tangente a recta y curva → A 41,661; tangente a recta y punto → Rs −33,898 y A 47,293.
  - **Sin oráculo** (se comprueban por tangencia a 0,001 m y 1e-5 gon): C-R-C, C-C entre curvas (D-4), curva entre recta y curva, recta entre curvas y curva por tres puntos.
  - Clotoide general: continuidad de punto, azimut y curvatura en los extremos; `Reversed()` dos veces = el original; `Sample` con un vértice por metro.
  - Errores: rectas paralelas, curvas concéntricas, círculos que se cortan, punto no proyectable, referencia recortada a ≤ 0.
  - Rendimiento (RNF-2) y `MenuTests` (recuentos y los 15 pares texto = orden).
- **Sonda `ITPRUEBA056`** en BricsCAD V25, con BricsCAD cerrado, copia de `config.xml` y restauración al acabar.
- **Pasada en pantalla** de las 15 órdenes, con aviso previo porque entras por Escritorio remoto de Chrome. Incluye los cuadros con «<», *Aplicar*, *Detalles* e *Invertir*, y la paleta.

## Riesgos
- **Convergencia** de los Newton de las clotoides entre curvas: se acotan y se usa bisección de respaldo. Si no converge, sale «No hay soluciones» y no se dibuja nada.
- **Elección de solución (D-4):** en *Curva tangente* con punto de paso y en *C-C entre curvas* hay dos soluciones válidas. Las pruebas fijan cuál se elige con los picks de §72.
- **Sentido de los `ARC` de tcpMDT (−1/+1):** se lee del XDATA. Si alguno contradice lo observado, se dirá.
- AutoCAD no se puede compilar aquí: lo específico de CAD queda sin probar en AutoCAD.

## Sin cambios de formato ni dependencias
- `config.xml` gana la sección opcional `Axis.AlignDraw`.
- `INGEMISUR_TCP` gana un **tipo nuevo**, `ALIN`; los datos del eje (`EJE`) no cambian.
- Ninguna dependencia nueva.

## Tareas (se detallan en `tasks_056.md` tras aprobar)
- **T0:** pruebas del núcleo con los oráculos de §72.
- **T1:** `TraceElement` (clotoide general), `TraceDetails` y `TraceBuild`.
- **T2:** `TraceRef`, `TraceCurves` y `TraceFit`.
- **T3:** `TraceClothoids`.
- **T4:** `TraceService`: dibujar, leer (propios, tcpMDT y sueltos) y aplicar.
- **T5:** las 14 órdenes y la paleta.
- **T6:** cuadros, configuración y vistas previas.
- **T7:** menú, cinta, ayuda, README y la sonda.
- **T8:** sonda, pasada en pantalla, validación y cierre.
