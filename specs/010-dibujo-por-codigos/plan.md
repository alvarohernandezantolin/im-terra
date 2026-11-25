# Plan — Spec 010: Dibujo a partir de códigos de punto (líneas, cierres, arcos y símbolos)

**Estado del plan:** Aprobado (21/11/2026, por Samuel) · **Spec:** [`spec.md`](spec.md) (Aprobada 21/11/2026; 16 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado en tcpMDT 25 (`Funciones_probadas.md` §12 y §24); `[CÓDIGO]` leído en `im-terra`; `[REF]` manual (Puntos cap.2 p.45-46); `[EJEMPLO]` `MDT.BDC` y `formato_DAT.md`.

## 1. Qué se construye
- **Núcleo sin CAD** (`IMTerra.Core`, carpeta `Codes/`): lector de la **BDC**, coincidencia de códigos (comodines, compuestos, sufijos, prefijos), selección y orden de puntos (rango, conjuntos alfanuméricos), **constructor de líneas** (con y sin sufijos, cierres, arcos por tres puntos) y **plan de dibujo** (líneas, símbolos, informe). Todo se prueba sin CAD contra los volcados de tcpMDT.
- **CAD** (`src/IMTerra`): servicio que crea capas, tipos de línea, polilíneas (2D con elevación o 3D), inserciones de bloque (del dibujo o de un `.dwg`) y borra lo anterior; comando `ITPUNCOD`; casilla «Dibujar a partir de códigos» en `ITPUNIMP`; opciones con vista previa; sección `Codes` de `config.xml`; botón de cinta y menú; ayuda y README.
- **Sin dependencias nuevas**; formatos de proyecto sin cambios; `config.xml` gana una sección (compatible hacia atrás). La BDC de tcpMDT se lee y **no se modifica** ni se copia al repo.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `Core/PointFile.cs` (`PointRecord{Name,X,Y,Z,Code}`) y `Cad/PointService.cs` (`AllPointIds`, `Read`, `IsPoint`) | Entrada: los puntos de IM-Terra del dibujo (o los recién importados) |
| `Cad/CadUtil.cs` (`EnsureLayer`, `ModelSpace`, `Add`, `EraseOnLayer(layer, predicado)`, `CleanSymbolName`, `Msg`) | Capas, alta de entidades, borrado por capa con filtro de tipo, mensajes |
| `Commands/PointCommands.cs` (`ITPUNIMP`) y `UI/ImportPointsForm.cs` | Casilla «Dibujar a partir de códigos» tras importar |
| `UI/Settings.cs` (`AppSettings`, `PointDrawOptions`, `ListingOptions` como modelo de sección) y `UI/OptionsForm.cs` + `UI/Previews*.cs` | Sección `Codes`, diálogo con vista previa (patrón de `PreviewsListing.cs`) |
| `Core/CommandTable.cs` (spec 033) y `Plugin.cs` (`GeneralCommands.Commands`) | Botón «Códigos» en Puntos (cinta y menú) y `ITAYUDA` |
| `Core/GeomUtil.cs`, `Core/Geom.cs` | Circunferencia por tres puntos para el `bulge` |
| `tests/CoreTests` (140 OK + 11 previos) con `Pruebas25(rel)` y `ITCP_PRUEBAS25` | Oráculos de `_pruebas\codigos010` |
| `Cad/ImageHost.cs` + `Platform/Completa/ImageHost.cs` (015) | Modelo de aislar una diferencia de API entre AutoCAD y BricsCAD **solo si** la sonda T0.3 lo exige |

## 3. Módulos
| Módulo | Responsabilidad | RF |
|---|---|---|
| `Core/Codes/CodeEntry.cs`, `BdcFile.cs` | Fila de la BDC (código con `?`/`*`, nivel, tipo `P`/`L`/`2`/`3`, capa, color, elemento, grosor, alzado, 3D, descripción, 3 escalas) y lector tolerante: tabuladores, CRLF, 13 columnas (y 10 de la BDC antigua), UTF-8 o ANSI, filas no válidas informadas; BDC de ejemplo propia | RF-1, RF-2 |
| `Core/Codes/CodeSuffixes.cs`, `CodeMatcher.cs` | Sufijos configurables (`I F C CI CC CF CP`); troceo del código del punto (comas → partes; última palabra = sufijo si coincide); comparación sin mayúsculas con `?`/`*`; fila exacta antes que comodín; prefijo numérico (`1CAMINO` → prefijo `1`, código `CAMINO`) | RF-4 |
| `Core/Codes/PointSelector.cs` | Rango Inicial/Final, orden numérico de nombres, nombres no numéricos (conjuntos alfanuméricos por prefijo de letras o al final) | RF-3, RF-5 |
| `Core/Codes/LineBuilder.cs` | **Con sufijos:** estado de línea abierta por (código real, prefijo): ` I` abre/reemplaza, sin sufijo añade, ` F` añade y cierra, ` C` añade y cierra cerrada, sin línea abierta se ignora, líneas de 1 vértice descartadas. **Sin sufijos:** una línea por (código real, prefijo) con todos los puntos. Devuelve vértices con su Z y `bulge` | RF-6, RF-7, RF-8 |
| `Core/Codes/ArcBuilder.cs` | `CI`,`CC`,`CF` consecutivos → arco por tres puntos como dos tramos con `bulge = tan(θ/4)` de cada tramo (con `CC` en medio da `tan(barrido/8)`; con tres puntos alineados, tramos rectos); `CP` cierra repitiendo el primer vértice; `CI`/`CC`/`CF` sueltos quedan como vértices rectos | RF-10 |
| `Core/Codes/CodeDrawPlan.cs` | Resultado sin CAD: `CodeLine{Entry, Prefix, Vertices(x,y,z,bulge), Closed, ConstantZ}`, `CodeSymbol{Entry, Point, Scale}`, informe (códigos sin definición con nº de puntos, tipos `2`/`3`/área no soportados, líneas descartadas, arcos, totales); escala del símbolo = factor × escala/1000 | RF-9, RF-11, RF-12 |
| `UI/Settings.cs` (`CodeOptions`) | `BdcPath`, `BlocksFolder`, seis/siete sufijos, `UseSuffixes`, `UsePrefixes`, `AlphaSets`, `EraseLayers`, `BlockScale` (1000), rango Inicial/Final (0 = todos), código elegido (vacío = todos), `DrawAfterImport`, `LastFolder` | RF-3, RF-14 |
| `UI/PreviewsCodes.cs` (+ alta en `Previews.cs`) | Vista previa: un mini levantamiento con `I`, `F`, `C`, un arco y un símbolo dibujado con el **mismo** `LineBuilder` y las opciones elegidas | RF-14 |
| `Cad/CodeDrawService.cs` | Capas (color de la BDC), tipo de línea (cargarlo o avisar «Tipo de línea '%s' no cargado»), `Polyline` con elevación y `bulge` o `Polyline3d`, bloque del dibujo o de `<nombre>.dwg` (carpeta configurada y, si existe, la de tcpMDT, buscando en subcarpetas), `BlockReference` con escala y giro 0, borrado previo solo de polilíneas e inserciones (no puntos) en las capas procesadas, aviso «Bloque '%s' no encontrado (código '%s')» | RF-9, RF-11, RF-13 |
| `Commands/CodeCommands.cs` | `ITPUNCOD` (diálogo de opciones → puntos → plan → dibujo → informe) y la llamada desde `ITPUNIMP` con los puntos importados | RF-3, RF-12, RF-15 |
| `Core/CommandTable.cs`, `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/pruebas-bricscad.md` | Botón «Códigos» (panel Puntos), ayuda, fila de README, método de prueba | RF-15 |

## 4. Decisiones (con alternativa descartada)
| # | Decisión | Alternativa descartada | Fuente / motivo |
|---|---|---|---|
| D-1 | **Toda la regla va en el núcleo** y produce un **plan** (líneas con vértices y bulges, símbolos, informe); el CAD solo lo dibuja | Construir las polilíneas leyendo el dibujo y decidiendo en el CAD | RF-16 y NFR «una sola fuente»; se prueba sin CAD con los volcados de tcpMDT |
| D-2 | **BDC de tcpMDT leída tal cual**, de solo lectura, tolerante a columnas dudosas (no se usan nivel, grosor, alzado, 3D) | Formato propio con importador | Decisión de Samuel; `[EJEMPLO]` formato_DAT §1.1 |
| D-3 | **Estado de línea por (código real, prefijo)**: ` I` reemplaza la línea abierta del mismo grupo; sin ` I` no se abre | Una línea abierta global | `[APP]` §24.1: intercalado de códigos, `EJE1`/`EJE2` separados |
| D-4 | **Arco por tres puntos con bulges propios de cada tramo** (`tan(θ/4)` del ángulo que subtiende cada tramo) | Fijar el mismo bulge en los dos tramos | `[APP]` §24.7 (T0.2): con `CC` en el medio da `tan(barrido/8)` y con `CC` fuera del medio tcpMDT usa el bulge de cada tramo (0,2679 y 0,5773) |
| D-5 | **Los arcos de cuerda `CI`–`CF` horizontal, que tcpMDT no dibuja, se dibujan igualmente**; se documenta | Imitar el fallo | Spec RF-10, hueco 1 (T0.2: 4 de 4 casos); parece un defecto, no una regla |
| D-6 | **`LWPOLYLINE` con elevación si la Z es igual en todos los vértices; `Polyline3d` si no** (con arcos en 3D: tramos rectos y aviso) | Siempre 3D | `[APP]` §24.1; arcos en 3D no observados |
| D-7 | **Color de la BDC en la capa**, entidades `PorCapa`; tipo de línea explícito de la BDC | Color y tipo en cada entidad | `[APP]` §24.1: las entidades salen `PorCapa`, `Continuous` explícito y la capa trae el color |
| D-8 | **Bloques**: primero el del dibujo, después `<nombre>.dwg` buscado recursivamente en la carpeta configurada y en la de tcpMDT si existe; escala = factor × escala/1000; giro 0 | Solo la carpeta de tcpMDT | Spec hueco 6; sin tcpMDT debe poder funcionar |
| D-9 | **«Borrar capas»** borra solo `Polyline`/`Polyline2d`/`Polyline3d` e `INSERT` que no sean puntos de IM-Terra, en las capas de los códigos procesados | Borrar todo lo de la capa | `[APP]` §24.3 (no tocó `LINE`/`CIRCLE`) y no destruir puntos ni dibujo manual |
| D-10 | **Orden numérico** de los nombres; los no numéricos, tras los numéricos (y por prefijo de letras con «conjuntos alfanuméricos») | Orden de fichero | `[APP]` §24.1; `[REF]` p.45; observación de alfanuméricos no concluyente (hueco 3) |
| D-11 | **Dibujar en una sola transacción** y agrupar con diccionarios (O(n)); sin refresco por entidad | Una transacción por entidad | RF-16 |
| D-12 | **Sonda en BricsCAD hecha (T0.3, 21/11/2026): no hace falta `Platform/`.** `Database.Insert` desde `.dwg`, `Polyline` con elevación y `bulge`, `Polyline3d`, `BlockReference` con escala y borrado por capa funcionan con la API de AutoCAD; los tipos de línea se cargan probando `acad.lin`, `acadiso.lin`, `default.lin` e `iso.lin` (BricsCAD solo tiene los dos últimos) | Aislar por adelantado | Regla de la 012; `docs/pruebas-bricscad.md` |

## 5. Fases (se detallan en `tasks.md`)
**F0 Mediciones y oráculos** (vértices de `Demo1.pun`, los huecos 2-5 de la spec con tcpMDT, sonda de API en BricsCAD, lectura de las BDC disponibles) → **F1 Núcleo: BDC, códigos, selector** (tests primero) → **F2 Núcleo: líneas, cierres, arcos, plan** → **F3 Opciones y vista previa** → **F4 Dibujo en el CAD y comandos** (`ITPUNCOD`, `ITPUNIMP`) → **F5 Cinta, menú, ayuda y documentación** → **F6 Prueba en BricsCAD con los mismos ficheros que en tcpMDT, validación y PR** (en `desarrollo_samuel`, sin subir).

## 6. Estrategia de pruebas
| Prueba | Cómo | RF |
|---|---|---|
| BDC | `MDT.BDC` (19 códigos), `Blocks.BDC` (71) y `Signals.BDC` (79) de la instalación leídas sin errores (campos, comodines, escalas); BDC de 10 columnas (Brasil) y filas rotas/vacías; UTF-8 y ANSI | RF-1 |
| Coincidencia | Tabla de casos: mayúsculas, `BR*`/`EJE*`/`?`, compuestos `LBI I,CAS`, exacta antes que comodín, sufijo y prefijo, código sin definición | RF-4 |
| Líneas con sufijos | **Oráculos:** `salida_1`, `salida_3` y `salida_11` (vértice a vértice, cierres, elevación/3D, `AT` con dos ` I`, `EJE1` sin `EJE2`, intercalados) con `codigos_prueba.pun` | RF-5 a RF-9 |
| Sin sufijos y prefijos | **Oráculo:** `salida_2` (una línea por código; `CAMINO`, `1CAMINO`, `2CAMINO`; LBD con 60-64 y 120-121) | RF-8 |
| Arcos | **Oráculos:** `salida_7` y `salida_8` (`bulge` 0,0655 a 0,6682 y 0,4142; `CP`) con tolerancia 10⁻⁴; casos límite (`CI` sin `CC`, alineados, `CC` fuera del medio) | RF-10 |
| Símbolos y escalas | **Oráculo:** `salida_11` (escala 0,5 y 5 con 500) y `salida_1` (1 y 10); bloque inexistente e informe | RF-11, RF-12 |
| Demo1 | **Oráculo:** `Demo1.pun` + `MDT.BDC` → las 6 polilíneas y 4 bloques de tcpMDT con los vértices volcados en T0.1 | Criterio 1 |
| Rango y selector | Rango 40-135, invertido, vacío; nombres no numéricos; 50.000 puntos (tiempo) | RF-3, RF-5, RF-16 |
| Configuración | Lectura/escritura de `config.xml` con y sin la sección | RF-14 |
| En BricsCAD V25 (puente + pantalla) | `ITPUNCOD` y `ITPUNIMP` con `codigos_prueba.pun`, `arcos2` y `arcos3`: **el volcado de IM-Terra se compara con el de tcpMDT** entidad a entidad; repetición con y sin «Borrar capas»; bloque que falta; vista previa | RF-9 a RF-15 |
| Regresión | `CoreTests` (140 OK + 11 previos + nuevas), compilación BricsCAD 0/0 en etapas completa y mínima, `CommandTable` con 41 botones, `ITPUNIMP` sin la casilla igual que antes | NFR |
| AutoCAD | No compilable aquí: el servicio usa la API compartida; lo comprobará Álvaro | NFR |

## 7. Cobertura de RF
| RF | Parte del plan | Fase |
|---|---|---|
| RF-1, RF-2 BDC y ruta | `BdcFile`, `CodeOptions` | F1, F3 |
| RF-3 opciones y puntos de entrada | `PointSelector`, `CodeCommands`, `CodeOptions` | F1, F3, F4 |
| RF-4 coincidencia | `CodeMatcher`, `CodeSuffixes` | F1 |
| RF-5 orden | `PointSelector` | F1 |
| RF-6, RF-7 sufijos y cierre | `LineBuilder` | F2 |
| RF-8 sin sufijos y prefijos | `LineBuilder` | F2 |
| RF-9 tipo de entidad y propiedades | `CodeDrawPlan`, `CodeDrawService` | F2, F4 |
| RF-10 arcos | `ArcBuilder` | F2 |
| RF-11 símbolos | `CodeDrawPlan`, `CodeDrawService` | F2, F4 |
| RF-12 informe | `CodeDrawPlan`, `CodeCommands` | F2, F4 |
| RF-13 borrar capas | `CodeDrawService` | F4 |
| RF-14 configuración y vista previa | `CodeOptions`, `PreviewsCodes` | F3 |
| RF-15 comando y cinta | `CodeCommands`, `CommandTable`, `Plugin.cs`, README | F4, F5 |
| RF-16 rendimiento | `LineBuilder` (diccionarios), `CodeDrawService` (una transacción) | F2, F4, F6 |

## 8. Riesgos
| # | Riesgo | Mitigación |
|---|---|---|
| R-1 | Reglas de tcpMDT no observadas (prioridad exacta/comodín, alfanuméricos, `1CAMINO I`, `CC` fuera del medio, `CP` en 3D) | T0.2 las mide; si no se pueden determinar se elige la opción documentada y se anota en la validación |
| R-2 | Los 3 arcos que tcpMDT no dibuja hacen que el dibujo difiera | Decisión D-5 documentada; las pruebas excluyen esos tres casos y los fijan como diferencia conocida |
| R-3 | `Database.Insert` de un `.dwg` o la carga de `acad.lin` difieren en BricsCAD | T0.3 los prueba con la DLL real; `Platform/` solo si hace falta; aviso y continuar si no se puede |
| R-4 | Bloques de la BDC no disponibles sin tcpMDT | Carpeta de bloques configurable + informe de bloques no encontrados; duda abierta de la spec |
| R-5 | 50.000 puntos lentos en la selección/orden o en el dibujo | Diccionarios y una transacción; prueba de tiempo en T2.5 y T6.4 |
| R-6 | «Borrar capas» elimina dibujo manual del usuario (polilíneas de esas capas) | Solo borra polilíneas e inserciones, igual que tcpMDT; se avisa en el diálogo y en la ayuda |
| R-7 | AutoCAD no compilable aquí | Servicio con `try/catch` por entidad y mensajes; lo comprueba Álvaro; aviso en el PR |
| R-8 | La BDC de tcpMDT es de un producto comercial | No se copia al repo; tests la leen de `ITCP_PRUEBAS25`; la BDC de ejemplo es propia |
| R-9 | Choque con la 021 (edición de puntos, «Clasificar por niveles») y la T5 de la 012 | Piezas aisladas; nivel de la BDC solo se lee |

## 9. Dependencias y cambios de formato
- **Dependencias nuevas:** ninguna. **Formatos de proyecto:** sin cambios (la BDC es de solo lectura). **`config.xml`:** sección nueva `Codes`.
- **Repo (Álvaro):** `src/IMTerra.Core/Codes/` (nuevo), `src/IMTerra/Cad/CodeDrawService.cs`, `Commands/CodeCommands.cs`, `UI/PreviewsCodes.cs`, `UI/Settings.cs`, `UI/ImportPointsForm.cs` y `Commands/PointCommands.cs` (casilla), `Core/CommandTable.cs`, `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/`, `tests/CoreTests` y `Platform/` solo si T0.3 lo exige.
- **Fuera del repo:** oráculos y capturas en `Referencias\Analisis_tcp_MDT` (`Funciones_probadas.md` §12 y §24, `_pruebas\codigos010`).
