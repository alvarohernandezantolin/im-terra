# Plan 050 — Líneas de Rotura: crear y editar

**Estado:** Aprobado (01/12/2026, «Sí, apruebo el plan»; P-1 a P-3 como se recomendaban, en la spec D-5 a D-7) · Spec: `spec_050.md` (aprobada el 01/12/2026) · Partida: `desarrollo_samuel` en `d94809f`; `upstream/main` sin nada nuevo.

## Comprobado antes de planificar
Con el núcleo ya compilado y `base050.SUP`, usar `ISurface.AddBreaks` + `TryGetZ` sobre las dos polilíneas de `v17` da **los vértices de `v18`**: 14 de 14 y 17 de 17, a 0,0001 m (el redondeo del volcado). Las dos cotas de superficie de `v22` también coinciden.

## Módulos
### Núcleo (`IMTerra.Core\Breaklines\`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `PointSequence.cs` | Punto más cercano en planta; serie por nombres y por intervalo (con prefijo); vértices repetidos seguidos | 1, 3, 4, 11 |
| `ThreePointArc.cs` | Arco por tres puntos dividido en tramos rectos, cotas por longitud | 2 |
| `CodeBreaklines.cs` | Líneas de un código: trocea con `CodeMatcher`, respeta `I`, `F`, `C`; orden por número; solo consecutivos | 5 |
| `ParallelLine.cs` | Lado, inglete, separación variable, las seis formas de cota | 7, 8 |
| `ElevationAssign.cs` | Cotas por punto, superficie e interpolación; dice si algún vértice se queda sin cota | 14, 15 |
| `SurfaceDrape.cs` | Vértices en los cruces con las aristas | 16 |
| `Curves\CurveVertexEdit.cs` (ampliar) | Mover, quitar y unir, como `VertexEdit` | 10-12 |

### CAD (`IMTerra`)
- `Cad\BreaklineService.cs`: leer los puntos, crear la polilínea, convertir entre 2D y 3D copiando propiedades, aplicar la edición con `ContourEditService.Apply`.
- `Commands\BreaklineCommands.cs`: `ITROTPUNTO`, `ITROTNUM`, `ITROTINT`, `ITROTCOD`, `ITROTCONTORNO`, `ITROTISLAS`, `ITROTPARALELA`, `ITROTMODIFICAR`, `ITROTDOSD`, `ITROTTRESD`, `ITROTCOTAS`; cada una con su `Run…` interno para la sonda.
- `UI\BreaklineSettings.cs` y `UI\PreviewsBreakline.cs`: cuadros y vistas previas; sección opcional `LineasRotura` en `config.xml`.
- `Cad\BreaklineProbe.cs`: `ITPRUEBA050`.
- `CommandTable.cs` (panel nuevo «Líneas de rotura», 11 botones: cinta de 225 a 236), `MdtMenuData.cs`, `Plugin.cs` (`ITAYUDA`) y `README.md`. Menú: de 278 a **271 pendientes** y de 62 a **60 en parte** (RF-17).

## Decisiones técnicas
| Id | Decisión | Alternativa descartada y motivo |
|---|---|---|
| T-1 | Los puntos son los `ITCP_PUNTO` del dibujo, leídos una vez por orden (`PointService.AllEditPoints`), como `ITPUNCOD` | Leer cualquier bloque o punto: no tienen nombre ni código fiables |
| T-2 | *Código* tiene su propio agrupador sobre `CodeMatcher`. Una línea se abre también **con el primer punto sin marca**; así los códigos sin marcas se unen enteros, como en tcpMDT | `LineBuilder`: exige que el código esté en la base de códigos y descarta los puntos anteriores a una `I` |
| T-3 | Mientras se dibuja, la línea es un **gráfico temporal** (`TempGraphics`) y la entidad se crea al acabarla | Crear y reescribir la entidad en cada vértice: más frágil en BricsCAD |
| T-4 | *Asignar Cotas* usa `ISurface.AddBreaks`: sirve para triangulaciones y mallas. `ITELEVSUP` no se toca (RNF-3) | Cambiar `ITELEVSUP`: alteraría una orden que ya se usa |
| T-5 | Editar en su sitio (RF-10 a RF-12) con lo de la 049: se conservan entidad, propiedades y los arcos de los tramos no tocados; las ajustadas con `PEDIT` se rechazan | Sustituir la entidad como tcpMDT: pierde datos |
| T-6 | Paralela: los arcos de la base se dividen antes (flecha 0,05 m); las cerradas salen cerradas | Desplazar con el `Offset` del CAD: no admite separación variable ni cotas |
| T-7 | Capa: cuadro con nombre (lista o escrito), color y tipo de línea (se usan solo al crearla), y la opción *Designar capa* en el primer aviso | Una ventana de capas propia: más código para lo mismo |
| T-8 | Coincidencia de punto y vértice a 0,001 m. *Interpolar* necesita **dos** cotas conocidas; en cerradas se interpola dando la vuelta | Extender una sola cota como constante: inventa un dato |

## Dudas, con mi recomendación
- **P-1 — Esquinas muy agudas en la paralela.** El inglete puede irse muy lejos. **Recomiendo** achaflanarla (dos vértices) cuando se aleje más de **10 veces** la separación, y avisarlo. Alternativa: inglete siempre. *No observado en tcpMDT.*
- **P-2 — Puntos en capas apagadas o inutilizadas.** **Recomiendo** que no cuenten en *Punto más Cercano*, *Modificar* y *Código* (como en la 049 con las curvas); en *Números* e *Intervalo* cuentan, porque se piden por su nombre.
- **P-3 — Marcas de arco en *Código* (`CI`, `CC`, `CF`, `CP`).** **Recomiendo** tratarlos como vértices rectos (`CP` cierra) y avisar de que para dibujar los arcos está `ITPUNCOD`. Alternativa: curvarlos también aquí.

## Riesgos
1. **Órdenes muy interactivas** (bucles con opciones): la sonda prueba los `Run…`, no los avisos; hay que **recorrer las once en pantalla**. En BricsCAD las opciones se declaran con `Keywords.Add`.
2. **AutoCAD** sin compilar ni probar en este equipo.
3. **Cambio entre 2D y 3D:** es una entidad nueva; se pierden las referencias externas a ella (asociatividad, grupos). Se avisa en el README.
4. **Posición en planta** de la paralela con *Extremos* distinta de la de tcpMDT en los vértices intermedios (declarado en la spec).
5. En capas bloqueadas, convertir y editar **saltan** la polilínea y lo dicen.

## Pruebas
`tests\CoreTests\Breaklines050Tests.cs`, escritas antes que el código. Las coordenadas de §66 van dentro de las pruebas; la superficie se lee de `_pruebas\roturas_050\base050.SUP` con `ITCP_PRUEBAS25`, como en la 049.

| Prueba | Oráculo | Criterio |
|---|---|---|
| Números e intervalo | `v2`, `v3` | 1 |
| Código `LTE` y `BT`, consecutivos, sin marcas | `v6`; `v4` y `v5` con la diferencia de D-1 | 2 |
| Paralela | `v12`, `v13`, extremos de `v14`; las otras formas de cota, por cálculo; P-1 | 3 |
| Cotas en las aristas | `v18` (≤ 1 mm) | 4 |
| 2D y 3D | `v20`, `v22`, `v24` | 5 |
| Mover, insertar, quitar y unir | `v26`, `v27`, `v29` | 6 |
| Menú y cinta | recuentos de arriba | RF-17 |

**En el CAD:** `ITPRUEBA050` con BricsCAD cerrado (propiedades, 2D↔3D, capas bloqueadas, un solo `U`, cuadros y vistas previas) y pasada en pantalla de las once órdenes. **Antes de abrir BricsCAD o tomar el control, aviso y espero.** tcpMDT ya no hace falta: la 050 no escribe ficheros.

## Tareas previstas
T0 `tasks.md` · T1 puntos, números, intervalo y arco · T2 código · T3 paralela · T4 cotas, 2D, 3D y aristas · T5 edición de vértices · T6 órdenes y cuadros · T7 menú, cinta y ayuda · T8 sonda, pantalla y validación. De T1 a T5 es solo núcleo, sin CAD.
