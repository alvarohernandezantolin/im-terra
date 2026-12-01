# Plan 049 — Edición de curvado

**Spec:** [`spec.md`](spec.md) (Aprobada 01/12/2026) · **Estado:** Aprobado (01/12/2026: «Plan aprobado») · **Rama:** `desarrollo_samuel` (desde `91f839e`; `upstream/main` sin nada nuevo)

## Para decidir antes de aprobar
Han salido al planificar. Aprobar el plan sin más es aceptar las tres recomendaciones.

| | Duda | Recomendación | Alternativa |
|---|---|---|---|
| **P-1** | D-1 en curva cerrada: «el lado **más corto**» (RF-8) puede medirse en metros o en vértices | **En metros** (en planta; con empate, el de menos vértices). Con vértices, un detalle corto y muy denso haría borrar casi toda la curva | Por número de vértices, como tcpMDT [APP §65] |
| **P-2** | Referencia sobre una curva **cerrada** (RF-7 no lo dice y no se observó): entre los dos vértices más cercanos hay dos lados | **Quitar el lado más corto**, igual que P-1, y colocar la referencia en el sentido que empalma. Las curvas de nivel suelen ser cerradas | Quitar siempre el tramo que va del primero al segundo en el orden de los vértices |
| **P-3** | *Detectar errores* con curvas en capas **apagadas o inutilizadas** («de cualquier capa», RF-3) | **No contarlas**: no se ven y romperían la serie sin motivo aparente | Contarlas todas |

## Resumen de la solución
La geometría nueva va en el núcleo, sin CAD. Las órdenes solo designan, llaman al núcleo y escriben.

| Entrada de MDT | Orden | Diálogo |
|---|---|---|
| Curvar Cotas Especiales... | `ITCURVAESP` | Cota, capa y tipo, con vista previa |
| Detectar Errores | `ITCVERRORES` | Línea de comandos |
| Modificar Curvas | `ITCVMODIFICAR` | Línea de comandos |
| Añadir Vertices | `ITCVVERTICE` | Línea de comandos |
| Borrar Curvado | `ITCVBORRAR` | Capas y rótulos, con vista previa, y confirmación |

Menú: de 250 a **255** entradas hechas, 62 en parte y de 283 a **278** pendientes; *Curvado/Cartografía* queda sin pendientes. Cinta: de 220 a **225** botones (*Curvado* +2: cotas especiales y borrar curvado; *Curvas* +3: modificar, añadir vértice y detectar errores).

## Núcleo (`IMTerra.Core/Curves/`)
| Fichero | Qué hace | RF |
|---|---|---|
| `ContourCheck.cs` (nuevo) | Cortes de la línea de comprobación con las curvas, ordenados desde el punto inicial (cada corte cuenta; dos cortes en el mismo punto de una curva, en un vértice, cuentan uno); sentido por mayoría de los saltos y curvas que se marcan; recuento de cortadas, marcadas y sin cota constante | 3-5 |
| `CurveVertexEdit.cs` (nuevo) | Cambio por referencia, quitado entre dos puntos, tramo más cercano e inserción. No devuelve una polilínea nueva, sino **qué vértices quedan, cuáles se quitan, cuáles entran y qué tramos pasan a rectos** | 7-9 |
| `SpecialContour.cs` (nuevo, pequeño) | Si la cota está dentro de la superficie y las curvas de esa cota con su cierre, con el `Contour` de siempre | 1, 2 |

## CAD (`src/IMTerra`)
| Fichero | Qué hace | RF |
|---|---|---|
| `Commands/ContourEditCommands.cs` (nuevo) | Las cinco órdenes, con rutinas internas `Run…` sin cuadros para la sonda | 1-11 |
| `Cad/ContourEditService.cs` (nuevo) | Leer los vértices de una polilínea **con sus arcos**, aplicar el cambio en su sitio, cota constante de una entidad, capas bloqueadas, distancia de designación y recuento del curvado | 3-11 |
| `Cad/TerrainService.cs` | `ContourService`: sacar a una función la creación de la polilínea 2D o 3D, para usarla en *Curvar* y en cotas especiales sin cambiar *Curvar*. `ContourLabeler`: separar **buscar** los rótulos de **borrarlos**, para poder contarlos antes de preguntar | 1, 10, 11 |
| `UI/ContourEditSettings.cs`, `UI/PreviewsContourEdit.cs` (nuevos) | Opciones y vistas previas de los dos cuadros | 1, 2, 10, 12 |
| `Cad/ContourEditProbe.cs` (nuevo) | `ITPRUEBA049`, con el informe línea a línea | todos |
| `UI/Settings.cs`, `Plugin.cs`, `CommandTable.cs`, `MdtMenuData.cs`, README, `MenuTests.cs` | Sección de configuración, `ITAYUDA`, cinta, menú y README; en `MenuTests`, otra entrada pendiente como ejemplo | 12 |

## Decisiones técnicas
- **T-1 — No se reutiliza `CurveService.Read` para editar.** Esa lectura (022b) convierte **todos** los arcos en tramos rectos. Aquí solo puede quedar recto el tramo que se toca (spec, casos límite), así que se trabaja sobre los vértices reales. *Descartado:* reconstruir la polilínea desde la lectura discretizada [CÓDIGO].
- **T-2 — La curva se edita en su sitio:** es la misma entidad, con su capa, cota, color, anchos y datos extendidos, y **conserva su sentido**. tcpMDT crea otra con los vértices en orden inverso [APP §65]: los vértices coinciden, el orden no, y las pruebas lo comparan admitiendo el inverso. En 3D (y polilíneas antiguas) se intenta también en su sitio; si BricsCAD no lo admite, se crea otra copiando propiedades y datos extendidos, y se dirá en la validación.
- **T-3 — Polilíneas ajustadas** (curva o *spline* de `PEDIT`): *Modificar* y *Añadir* no las editan y lo dicen, porque sus vértices visibles no son los que definen la curva. *Detectar errores* sí las cuenta, por su trazado.
- **T-4 — Sistema de la entidad:** los puntos designados se pasan de SCU a universales y de ahí al sistema de la polilínea, para que funcione también con polilíneas reflejadas (normal hacia abajo).
- **T-5 — «Sobre la curva» (RF-8):** distancia en planta no mayor que la caja de designación del CAD (`PICKBOX` en unidades de la vista), con un mínimo de 1 mm.
- **T-6 — Tramo señalado (RF-9):** se resalta con gráficos provisionales (`TempGraphics`). *Siguiente* y *Anterior* dan la vuelta al llegar al final; en una cerrada incluyen el tramo de cierre. Las dos líneas elásticas de tcpMDT no se hacen: RF-9 solo pide resaltar.
- **T-7 — Configuración:** `config.xml` gana una sección opcional `EdicionCurvado` (cota, capa y tipo de las cotas especiales; capas y rótulos al borrar; último intervalo y método). La lista de capas a borrar se guarda **solo si se cambia**; si no, sigue a las de *Curvar* más la especial. Es una opción nueva en la configuración, así que **RNF-1 de la spec se precisa** (la 048 lo declaró igual).
- **T-8 — Rótulos antes que curvas:** los textos de otros programas se reconocen porque están sobre una curva de su cota, así que se clasifican antes de borrar las curvas. Se borran con la regla de `ITBORRAETIQ`; las cotas situadas, no.
- **T-9 — Capas bloqueadas:** no se tocan; se dice cuántas entidades se han quedado sin marcar, editar o borrar.
- **T-10 — Sin dependencias ni formatos de fichero nuevos.**

## Cambios en la spec al aprobar
RF-7 (curva cerrada, P-2), RF-8 (cómo se mide, P-1), RF-3 (capas no visibles, P-3), RNF-1 (sección de configuración, T-7) y un caso límite (polilíneas ajustadas, T-3).

## Estrategia de pruebas
**`CoreTests` sin datos externos:** las tres series de §65; empate de sentidos; todas a la misma cota; intervalo decimal y tolerancia de 0,0001; curva cortada dos veces; línea que no corta nada o corta una sola; referencia con los dos extremos en el mismo vértice, igual a la curva y dibujada al revés; curva abierta y cerrada; 3D con cota interpolada; tramos con arco (solo queda recto el tocado); dos puntos en el mismo vértice o en contiguos; cerrada que quedaría con menos de tres vértices; tramo más cercano, también el de cierre.

**Con las salidas de tcpMDT** (`_pruebas\curvado_049\`, con `ITCP_PRUEBAS25`; se omiten si faltan):

| Oráculo | Criterio de la spec |
|---|---|
| `hoyo.SUP` y `v1_curvado.txt` | 1: a 102,5 y 106,25, 1 y 4 curvas con los mismos vértices (≤ 1 mm, sin mirar sentido ni vértice inicial); 115 está fuera |
| `v2`, `v3`, `v4` (`_errores…`) | 2: las mismas rojas en las dos primeras series; en la tercera, solo la de 100 (difiere de tcpMDT por D-2) |
| `v5`, `v6` (`_modif_ref…`) | 3: mismos vértices en los dos ensayos con referencia |
| `v8` y `v9` | 3: con 3 y 5, igual que tcpMDT; con 2 y 5 quedan 1, 2, 5, 6 y 7 (difiere por D-1) |
| `v10_anadir.txt` | 4: mismos vértices |
| `v10` → `v11_borrado.txt` | 5: qué se borra y qué se queda (se comprueba en la sonda) |

Las entradas de `v6`, `v8` y `v9` no están en un volcado anterior: se toman de `pruebas.lsp` y `pruebas3.lsp` a `pruebas5.lsp`.

**En BricsCAD V25:** `ITPRUEBA049` con guion de arranque, **con BricsCAD cerrado** (si está abierto, pregunto), con copia y restauración de `config.xml`. Repite los criterios 1 a 5 sobre entidades reales y comprueba arcos, 3D, cerradas, normal invertida, capa bloqueada, que sobreviven los datos extendidos y el manejador, y los rótulos propios y ajenos. Luego, **pasada en pantalla de cada orden**, incluidos el menú, *Siguiente/Anterior*, Intro/Esc y **un solo `U`** por orden (RNF-2). Compilar *Completa* y *Mínima*.

**tcpMDT abre las salidas: no aplica.** La 049 no escribe ficheros; la comparación con tcpMDT son los volcados de entidades del Paso 0, que no repito.

## Riesgos
1. **API de BricsCAD:** insertar y quitar vértices en 3D o en polilíneas antiguas, el resaltado provisional y las variables de la caja de designación pueden portarse distinto que en AutoCAD. La sonda lo comprueba antes de la pasada en pantalla.
2. **Un solo `U`** en órdenes que repiten varias transacciones: solo se puede comprobar en pantalla.
3. **AutoCAD:** no se puede compilar ni probar en este equipo.
4. **Sin observar en tcpMDT** (§65): primeras dos curvas a la misma cota, curva cortada dos veces, modificar cerradas, 3D o con arcos, *Anterior* en los extremos y borrar con otras capas. Ahí manda la spec; no habrá comparación con tcpMDT.
5. **Rótulos al borrar el curvado:** se borran todos los rótulos de curvas reconocidos, también los de curvas que estén en capas fuera de la lista (como `ITBORRAETIQ`). La confirmación dice cuántos son y se puede desmarcar.

## Orden de trabajo previsto
0. Batería de partida (referencia: 507 OK y 5 fallos conocidos). 1. Detectar errores en el núcleo. 2. Edición de vértices en el núcleo. 3. Cotas especiales frente a tcpMDT. 4. Las cinco órdenes y sus cuadros. 5. Menú, cinta, ayuda y README. 6. Sonda, BricsCAD y pantalla. 7. Validación, copia en `specs/049-edicion-de-curvado/`, `specs/README.md`, `ORDEN.md`, registro, memoria y `actualizar-desarrollo.ps1`.

En cada tarea van primero las pruebas. Un commit por subtarea en `desarrollo_samuel`, sin subir.
