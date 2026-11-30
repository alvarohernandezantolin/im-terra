# Plan 048 — Geotecnia: prospecciones y superficie geotécnica

**Spec:** [`spec_048.md`](spec.md) (Aprobada 30/11/2026) · **Estado:** Aprobado (30/11/2026: «Plan aprobado») · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Cada punto de IM-Terra puede llevar, aparte de sus datos de siempre, una lista **capa → profundidad**. Tres órdenes la crean, la listan y la borran. La cuarta recoge los sondeos de una capa y calcula una malla:

> **cota del nodo = cota de la referencia − profundidad**, con la profundidad interpolada por inverso de la distancia sobre todos los sondeos.

La fórmula ya está comprobada frente a las 8 mallas de tcpMDT (0,00006 m, el redondeo de la comparación).

| Entrada de MDT | Orden |
|---|---|
| Crear Prospecciones | `ITPROSPCREAR` |
| Listar Prospecciones | `ITPROSPLISTAR` |
| Borrar Prospecciones | `ITPROSPBORRAR` |
| Crear Superficie Geotécnica | `ITSUPGEOTEC` |

## Módulos del núcleo (`IMTerra.Core/Geotech/`)
| Módulo | Qué hace | RF |
|---|---|---|
| `Boreholes.cs` | Las capas de un punto (sin distinguir mayúsculas, conserva el primer nombre), su paso a registros y vuelta, el siguiente nombre `UGn` libre y la profundidad según el modo, con el motivo cuando un punto no se puede calcular | 1-4, 6 |
| `BoreholeListing.cs` | La tabla *Nombre, X, Y, Z* y una columna por capa, en el orden elegido, como `ListingTable` de la 009 | 5 |
| `GeotechSurface.cs` | La malla: nodos en múltiplos de la celda, interpolación, profundidad mínima, contorno, ventana, islas (puntos a lo largo de todo su contorno), sondeos repetidos e informe | 7-13 |

La malla resultante es la `GridDem` que ya existe y se escribe con `MdeWriter` (023). Las dimensiones y el origen siguen a tcpMDT: desde el múltiplo de la celda anterior al mínimo hasta el siguiente al máximo.

## CAD (`src/IMTerra`)
| Fichero | Qué hace | RF |
|---|---|---|
| `Cad/GeotechService.cs` | Lee y escribe las prospecciones de un punto; reúne los sondeos y las capas del dibujo; lee las polilíneas de contorno e islas | 1, 4, 6, 7, 11, 12 |
| `Commands/GeotechCommands.cs` | Las cuatro órdenes, con rutinas internas `Run…` sin cuadros para la sonda; los listados usan la ventana de la 009 | 1-13 |
| `UI/GeotechSettings.cs`, `UI/PreviewsGeotech.cs` | Dos cuadros con vista previa: un sondeo en sección con los cuatro modos, y una planta con sondeos, contorno e isla | 2, 14 |
| `UI/LayerPickForm.cs` | Elegir capas de prospecciones y su orden (casillas, *Subir*, *Bajar*, *Todas*, *Ninguna*); lo usan *Listar* y *Borrar* | 5, 6 |
| `Cad/GeotechProbe.cs` | `ITPRUEBA048`, con el informe línea a línea | todos |
| `Plugin.cs`, `CommandTable.cs`, `MdtMenuData.cs`, README, `MenuTests` | Panel *Superficies* de 14 a 18 botones (216 → **220**); menú a **250** hechas y **283** pendientes | 14 |

## Decisiones técnicas
- **T-1 — Dónde van las prospecciones:** un registro propio del punto (diccionario de extensión, `ITCP_GEOTECNIA`), con una pareja capa-profundidad por entrada. Los datos actuales del punto no cambian. *Descartado:* añadir valores a sus datos extendidos, porque las órdenes de puntos los reescriben enteros y se perderían, y los puntos de siempre cambiarían de formato [CÓDIGO].
- **T-2 — Interpolación directa,** sin triangular ni buscar vecinos: es lo que hace tcpMDT [APP §64]. Con muchos nodos se calcula por filas en paralelo.
- **T-3 — Islas (D-1):** en cada lado, puntos equiespaciados a no más de una celda, con los vértices y sin repetir. Para comprobar el cálculo frente a tcpMDT, el núcleo permite **darle esos puntos hechos**; las órdenes no usan esa vía.
- **T-4 — La salida es una malla `.MDE`,** como en tcpMDT. Quien quiera una triangulación tiene *Crear superficie a partir de malla* (046). *Descartado:* escribir además un `.SUP`.
- **T-5 — Un diálogo propio para elegir capas,** porque el orden de las columnas importa y los cuadros de opciones no lo dan.
- **T-6 — Sin dependencias nuevas.** El único dato nuevo es el registro de T-1, declarado en la spec (RNF-2). La configuración gana las opciones de los dos cuadros.

## Estrategia de pruebas
**`CoreTests` sin datos externos:** los cuatro modos y sus motivos de rechazo; capas repetidas y mayúsculas; un solo sondeo; dos en el mismo sitio; sondeo sobre un nodo; contorno, ventana, isla y mínima por separado y juntos; la isla dibujada en los dos sentidos da lo mismo; tabla del listado; error cuando no queda ningún nodo.

**Con las salidas de tcpMDT** (`_pruebas\geotecnia_048\`; las pruebas se omiten si faltan):
| Oráculo | Criterio |
|---|---|
| Volcados de los puntos `vol2.txt`, `vol3.txt` | 3: profundidades por modo, a ≤ 0,001 m |
| `terreno-UG1`, `ug1_min3`, `ug1_contorno`, `ug9_37`, `ug1_celda7` | 1: mismas dimensiones, origen y nodos sin dato; cotas a ≤ 0,001 m |
| `ug1_isla0`, `ug1_isla2`, `ug1_opciones` | 2: dentro de la isla ≤ 0,001 m; con los puntos del último lado, toda la malla; con el contorno completo, el mismo resultado en los dos sentidos |
| Tabla observada en §64 | 4: filas y columnas del listado |

**En BricsCAD V25:** `ITPRUEBA048` con un guion de arranque, **con BricsCAD cerrado** (si hay uno abierto, el guion no se ejecuta: se pregunta). Comprueba además que el dato sobrevive a **copiar** un punto, a editarlo con las órdenes de IM-Terra y a **guardar y volver a leer** el dibujo. Después, una pasada en pantalla de cada orden y **tcpMDT abre** la malla creada (criterio 5). Compilar *Completa* y *Mínima*.

## Riesgos
1. **El registro del punto en BricsCAD:** su API puede portarse distinto de la de AutoCAD (ya ha pasado). La sonda lo comprueba antes de la pasada en pantalla.
2. **Rendimiento (RNF-3):** 500 sondeos por un millón de nodos son 500 millones de distancias. Se mide en la tarea del núcleo.
3. **Puntos de tcpMDT:** quien tenga sus sondeos como puntos de tcpMDT tendrá que importarlos como puntos de IM-Terra; está fuera de alcance.
4. **Fuera de las islas el resultado no será el de tcpMDT,** por la decisión D-1.
5. **Sin observar en tcpMDT:** ventana de actuación, profundidad negativa, varias islas, un solo sondeo y puntos sin cota.

## Orden de trabajo previsto
1. Datos, modos y listado en el núcleo. 2. La malla, frente a las 8 de tcpMDT. 3. Las cuatro órdenes y sus cuadros. 4. Menú, cinta, ayuda y README. 5. Sonda, BricsCAD, pantalla y tcpMDT. 6. Validación.
