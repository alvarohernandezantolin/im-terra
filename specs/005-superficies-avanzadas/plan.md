# Plan — Spec 005: superficies avanzadas (roturas, contorno, islas, edición y escritura de `.SUP`)

**Estado del plan:** Aprobado (20/11/2026, por Samuel: cruce = media, nombres de comandos, F0 antes de F3) · **Spec:** [`spec.md`](spec.md) (Aprobada 20/11/2026; 25 RF, 7 dudas) · **Sin código**: aquí solo el CÓMO.
**Fuentes** (no están en Git): `Referencias\Analisis_tcp_MDT\04_Formatos_y_configuracion\formato_SUP.md` y `formato_ROT.md`, `03_Modulos\Superficies.md` y `Lineas_de_rotura.md`, `06_Observaciones_en_vivo\Funciones_probadas.md` §2, §13, §20, y `05_Mapa_hacia_IM-Terra\Vacios_y_decisiones_abiertas.md` (V-01, V-02). Citas: `[APP]` = observado con tcpMDT 25; `[EJEMPLO]` = `C:\MDT25_Ejemplos`; `[CÓDIGO]` = API existente leída para este plan.

## 1. Qué se construye
- **Núcleo** (`IMTerra.Core`, sin CAD, `net46` y `net8.0`): una **malla triangular con topología** (`TriMesh`) sobre la que se hacen la triangulación restringida, el contorno y las islas, las ediciones y la escritura del `.SUP`. Carpeta `Surface/`, todos los tipos en el espacio de nombres `IMTerra.Core`.
- **CAD** (`src/IMTerra`, fuentes compartidas): ampliar `ITSUPCREAR` con roturas, contorno, islas y filtros; comandos para guardar `.SUP`, hallar el contorno y editar la superficie. `src/IMTerra.BricsCad` no se toca (copias generadas).
- **Cambios de formato/configuración:** el `.SUP` que se escribe (ya descrito en `formato_SUP.md`) y campos **opcionales** nuevos en `SurfaceCreateOptions` de `config.xml` (ausentes = valores por defecto). Ninguna dependencia nueva.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `Delaunator` (`Triangles`, `Halfedges`, `Hull`; arrays planos) | Triangulación de partida (Delaunay libre, O(n log n)) |
| `TinBuilder.Build(puntos, opciones)` (duplicados, traslado al centro, longitud máxima, triángulos planos) | Se mantiene como camino rápido sin restricciones y su lógica de duplicados y traslado se reutiliza |
| `Tin` (arrays `X, Y, Z, T`, índice espacial, `TryGetZ`, `Contour`) | Salida de la triangulación y entrada de la edición (`Tin` ↔ `TriMesh`) |
| `SupFile.Read` (35 de 36 ejemplos) | Base del lector que conserva topología e indicadores |
| `LandXml.Write`, `SurfaceIO`, `SurfaceManager`, `SurfaceService.Create/Draw`, `SurfaceCreateOptions`, `OptionsForm`, `Prompts`, `CadUtil.CurveVertices` | Comandos, opciones y dibujo |
| `RoadText.WriteNewBytes` (escritura atómica) | Escritura del `.SUP` |
| Patrón de la 008: progreso con `Func<double,bool>` y Esc, `VolumeException`-like, arnés net8 externo | Progreso, errores claros y paridad |

## 3. Módulos (archivos nuevos en `src/IMTerra.Core/Surface/`)
| Módulo | Responsabilidad | RF |
|---|---|---|
| `TriMesh` | Malla: vértices, triángulos antihorarios, vecinos, indicadores de arista (rotura, contorno, isla), `Validate()` (Euler, orientación, vecinos), conversión a/desde `Tin`, recorrido y localización de triángulos | RF-12, 14, 22 |
| `GeomPredicates` | `Orient2D` e `InCircle` con filtro de error en `double` y respaldo exacto, coordenadas relativas a un origen | RF-1…4 |
| `ConstrainedTriangulator` | Delaunay → inserción de aristas forzadas por intercambios (Sloan), cruces, puntos sobre segmentos, cotas | RF-1, 2, 5, 6 |
| `BreaklineSet` | Normaliza roturas (2D/3D/arcos discretizados), cotas por punto coincidente, cruces y avisos | RF-2, 5, 9 |
| `SurfaceBuilder` | Orquesta: puntos + roturas + curvas + ventana + filtros + contorno + islas → `TriMesh`; avisos y contadores | RF-1…10 |
| `ContourFinder` | Envolvente de una superficie (polilínea 3D cerrada) | RF-10 |
| `SupWriter` (y `SupFile.ReadMesh`) | Lectura con topología e indicadores; escritura con el diseño verificado; comprobación previa | RF-11…15 |
| `MeshEditor` | Operaciones de edición con instantáneas para deshacer | RF-16…22 |
| `SurfaceReport` (avisos) | Mensajes y contadores de la triangulación | RF-9 |
| `tests/CoreTests/Surface*Tests.cs` | Ver §6 | todos |
| `src/IMTerra/…` | Opciones, vista previa, comandos | RF-23…25 |

### Forma del modelo (sin código)
- `TriMesh` guarda triángulos como tripletas de vértices **antihorarias** y sus tres vecinos (o −1 en el borde); un triángulo borrado se marca y se compacta al terminar. Las aristas con indicadores se guardan en un diccionario por par de vértices ordenado.
- `SurfaceBuilder.Build(puntos, opciones, progreso)` devuelve un resultado con la malla, los **avisos** (cruces, roturas fuera del contorno, cotas nulas, descartes por longitud) y los contadores; los errores de entrada (varios contornos, contorno que deja fuera todo) lanzan una excepción propia con mensaje en castellano, sin resultado parcial.
- Ningún tipo usa `ValueTuple`; las opciones son clases simples.

## 4. Decisiones de diseño (con alternativa descartada y fuente)
| # | Decisión | Alternativa descartada | Fuente / motivo |
|---|---|---|---|
| D-1 | **Malla con vecinos por triángulo** (`TriMesh`), una única estructura para crear, editar y escribir. | Trabajar sobre `Tin` (arrays sin topología) o sobre los `Halfedges` de `Delaunator`: sin forma sencilla de intercambiar aristas ni de borrar. | [CÓDIGO]; el `.SUP` es una estructura de aristas con vecinos [APP] |
| D-2 | **Delaunay + inserción de aristas forzadas por intercambios** (Sloan): se triangula todo y cada rotura se fuerza quitando las aristas que la cortan. No añade vértices salvo los de cruce. | Delaunay *conforme* (partir los segmentos con vértices extra): añade vértices que tcpMDT no tiene [APP: 185 triángulos con 2 roturas]; CDT incremental desde cero: más código sin ganancia. | RF-1; V-02 |
| D-3 | **Predicados robustos:** `Orient2D` e `InCircle` con filtro de error y, si no decide, **cálculo exacto** con `decimal` (los datos topográficos tienen pocos decimales), con coordenadas relativas al centro de la nube. | Aritmética exacta tipo Shewchuk completa o `BigInteger`: código largo y dependencia de `System.Numerics`; solo `double`: fallos en casos colineales. | Casos límite de la spec |
| D-4 | **Cruces de roturas:** se calculan **antes** de triangular y se parte cada segmento con un **vértice insertado** en la intersección; la cota de ese vértice sigue la **duda abierta 1** (hasta decidirla: media de las dos cotas interpoladas, con aviso). | Dejar el cruce como tcpMDT: la triangulación queda inconsistente (aristas que se cortan). | Decisión de Samuel (cruces); V-02 |
| D-5 | **Puntos sobre una rotura:** un punto a ≤ tolerancia de un segmento parte ese segmento en él (si no, la rotura lo cruzaría). | Mover el punto: cambia datos. | Caso límite |
| D-6 | **Cota de los vértices de rotura:** punto coincidente a ≤ 0,001 m (búsqueda en rejilla); si no hay, elevación/Z de la polilínea; cota nula con aviso. | Interpolar en una superficie previa: no hay superficie previa. | Ya contestado en V-02 |
| D-7 | **Contorno e islas** se fuerzan también como aristas restringidas y los triángulos exteriores/interiores se eliminan por **relleno desde el exterior sin cruzar aristas restringidas** (el contorno cierra el recinto; las islas se tratan con el mismo relleno por dentro). | Probar el baricentro de cada triángulo contra el polígono: falla con triángulos finos sobre el borde y es O(n·m). | RF-3, RF-4 |
| D-8 | **Filtros** (longitud mínima, máxima, triángulos planos, ventana, cotas cero) en el mismo orden que tcpMDT y con contadores. | Filtros aparte en el CAD: no reutilizables en el núcleo. | `Superficies.md`; mensajes de `sup.msg` |
| D-9 | **Escritura del `.SUP` con plantilla de cabecera embutida** (208 bytes de un fichero de 25, con ranuras de nombre a cero salvo el nombre, contadores y tabla de capas parcheados), aristas en orden de aparición, marca a cero (4 en roturas) y cola por vértice. | Copiar la cabecera de un `.SUP` externo en tiempo de ejecución: dependencia de un fichero; escribir campo a campo sin plantilla: hay campos sin significado conocido. | `formato_SUP.md` §1-3, verificado en tcpMDT 25 |
| D-10 | **Lectura con topología (`SupFile.ReadMesh`)** que conserva indicadores y capas; `SupFile.Read` sigue devolviendo `Tin` (compatibilidad). | Cambiar `Read`: rompe los usos actuales. | [CÓDIGO] |
| D-11 | **Edición sobre `TriMesh` con instantáneas** (hasta 10 niveles) para «deshacer». | Deshacer por diferencias: más código; tras cada edición se valida la malla. | RF-22 |
| D-12 | **Borrar vértice e insertar línea retriangulan solo el entorno** (cavidad poligonal triangulada por orejas con criterio de Delaunay y luego intercambios). | Reconstruir todo: pierde las ediciones manuales. | RF-17, RF-19; tcpMDT «retriangula el entorno» |
| D-13 | **Editar vértice:** cambiar solo la cota modifica el vértice; cambiar XY = borrar e insertar. | Mover el vértice en sitio: puede invertir triángulos. | `Superficies.md` («Editar Vértice») |
| D-14 | **Progreso y cancelación** con `Func<double,bool>` (Esc, `GetAsyncKeyState`) como en la 008; errores con una excepción propia (`SurfaceException`) sin resultado parcial. | Hilos: el CAD no admite tocar su base de datos fuera del hilo de la interfaz. | Patrón de la 008 |
| D-15 | **CAD:** se amplía `ITSUPCREAR` (nuevas opciones en `SurfaceCreateOptions`, opcionales en `config.xml`) y se añaden `ITSUPGUARDAR` (`.SUP`), `ITSUPCONTORNO` y `ITSUPEDITAR` (palabras clave: Invertir, Insertar, BorrarTriángulo, BorrarLíneas, EditarVértice, BorrarVértice, Incorporar, CambiarCotas). *Nombres provisionales (duda 6).* | Un comando por operación: 8 comandos y 8 diálogos. | RF-23, RF-24 |
| D-16 | **El `.SUP` se guarda con el nombre `SUP-<nombre>`** en la cabecera, como hace tcpMDT. | Nombre libre: tcpMDT propone la capa a partir de él [APP]. | `formato_SUP.md` §3 |

## 5. Mediciones previas en tcpMDT (fase F0; no bloquean F1)
| # | Qué | Para qué |
|---|---|---|
| T0.1 | Guardar con tcpMDT una superficie con **contorno**, otra con **islas** y otra con ambas, y comparar su `.SUP` (indicadores de arista, ranuras de nombre, contadores) | Duda 2: marcas de contorno e islas |
| T0.2 | Abrir en tcpMDT el `.SUP` con la **ranura a cero** (`proto_puntos_ceros.SUP`) | D-9: la cabecera sin basura |
| T0.3 | **Estudiar `MollinaEje2.SUP`** (1,7 MB) con el analizador y decidir variante o «no soportado» | Duda 3; RF-14 |
| T0.4 | **Triangular con roturas cruzadas** con tcpMDT y mirar el modelo en el cruce (vértice añadido o no, `Información`) | D-4 |
| T0.5 | Comprobar cómo marca tcpMDT el **nombre de capa de rotura** de cada arista (tabla de capas frente a indicador) | Escritura de varias capas |

## 6. Estrategia de pruebas (`tests/CoreTests/Surface*Tests.cs`, métodos `TestSurface*`)
| Prueba | Oráculo | RF |
|---|---|---|
| `TriMesh.Validate` con mallas de Delaunator y de los `.SUP` de ejemplo | Euler `A = V + T − 1`, triángulos antihorarios, vecinos recíprocos | RF-12 |
| Predicados: colineales, casi colineales, UTM grandes | Valores exactos con `decimal` | RF-1 |
| Roturas sintéticas: diagonal forzada en una malla regular; varias roturas; rotura que pasa por un punto; rotura en el borde | Cada segmento es arista; el resto cumple Delaunay | RF-1, 5 |
| Cruces: X, T, varias, solapadas | Vértice insertado, ambos segmentos partidos, aviso, sin aristas que se corten | RF-2 |
| Contorno e islas: cuadrados, formas en L, islas que se tocan, isla fuera, contorno que deja fuera todo | Triángulos descartados = los esperados; error claro | RF-3, 4 |
| Filtros: longitud mínima/máxima, planos, ventana | Contadores y triángulos esperados | RF-7, 8 |
| Aviso de roturas fuera, sin apoyo, cota nula, puntos de cota 0 | Mensajes | RF-9 |
| `prueba_puntos` (101 puntos) | **178 triángulos** (Delaunay libre) | Criterio 2 |
| `prueba_rotura` (con sus 2 roturas) | Los segmentos son aristas | Criterio 2 |
| Hallar contorno de `prueba_rotura` | Polilínea 3D de **19 vértices** (`prueba_puntos` sola: 22) | RF-10 |
| Escritura: leer los `.SUP` de ejemplo (35) → `Tin` → escribir → leer | Mismos vértices, cotas y triángulos | RF-14 |
| Escritura: bytes del `.SUP` escrito frente al formato (cabecera, tamaños, cola) y errores (fichero existente, topología inconsistente) | `formato_SUP.md` | RF-11, 12, 13 |
| **tcpMDT 25 abre un `.SUP` escrito por IM-Terra** (en BricsCAD V25): *Información* | Mismos triángulos, vértices, áreas, perímetros | Criterio 3 |
| Edición: cada operación sobre mallas pequeñas y sobre una de ejemplo; propiedad: tras miles de ediciones aleatorias la malla sigue válida | `Validate` | RF-16…22 |
| Deshacer | Malla idéntica a la anterior | RF-22 |
| Rendimiento: 200 000 puntos con roturas | < 30 s | RNF |
| Arquitectura (existente) y paridad **net8.0** (arnés externo) | Sin CAD; mismos números | RNF |
| **BricsCAD V25**: `ITSUPCREAR` con roturas, `ITSUPGUARDAR`, `ITSUPCONTORNO`, `ITSUPEDITAR` con `prueba_*` y `Ejemplo03` | Resultado esperado; los prueba Álvaro en AutoCAD | RF-23…25 |

## 7. Cobertura de RF
| RF | Módulo(s) | Fase |
|---|---|---|
| RF-1, RF-5, RF-6 | `ConstrainedTriangulator`, `BreaklineSet` | F1 |
| RF-2 | `BreaklineSet` (cruces) | F1 |
| RF-3, RF-4 | `SurfaceBuilder` (contorno e islas) | F2 |
| RF-7, RF-8, RF-9 | `SurfaceBuilder`, `SurfaceReport` | F2 |
| RF-10 | `ContourFinder` | F2 |
| RF-11…RF-15 | `SupWriter`, `SupFile.ReadMesh`, `TriMesh.Validate` | F3 |
| RF-16…RF-22 | `MeshEditor` | F5 |
| RF-23, RF-25 | `SurfaceCommands`, `SurfaceCreateOptions`, vista previa | F4 |
| RF-24 | `ITSUPGUARDAR`, `ITSUPCONTORNO` (F4); `ITSUPEDITAR` (F6) | F4, F6 |

## 8. Orden de trabajo (fases; se detallan en `tasks.md`)
**F0** mediciones (§5) → **F1** `TriMesh` + predicados + triangulación restringida + cruces → **F2** contorno, islas, filtros, hallar contorno → **F3** lectura con topología y escritura del `.SUP` (con la prueba en tcpMDT) → **F4** comandos de creación y guardado en CAD → **F5** edición en el núcleo → **F6** comando de edición en CAD → **F7** paridad net8, validación y preparación del PR (en `desarrollo_samuel`, sin subir).
La fase A de la spec es F1-F4; la B, F5-F6. Cada fase deja el repositorio verde.

## 9. Riesgos
| # | Riesgo | Mitigación |
|---|---|---|
| R-1 | Casos degenerados (colineales, duplicados, puntos sobre rotura) | Predicados robustos (D-3), tolerancia de duplicados ya existente, pruebas de propiedad con datos aleatorios y degenerados |
| R-2 | La inserción de aristas por intercambios puede no terminar o dejar triángulos invertidos | Validar tras cada rotura en las pruebas; límite de iteraciones con error claro |
| R-3 | Indicadores de contorno e islas desconocidos | F0 (T0.1); si no se descubren, escribir sin ellos y documentarlo (el fichero ya se abre) |
| R-4 | `MollinaEje2.SUP` | F0 (T0.3); si no se entiende, error claro y reserva en la validación |
| R-5 | Rendimiento con 200 000 puntos y muchas roturas | Localización por paseo desde el último triángulo, rejilla para cotas; medir en F1 |
| R-6 | Retriangular cavidades (borrar vértice, insertar línea) con contorno cóncavo | Orejas con criterio de Delaunay y comprobación de validez; pruebas con cavidades cóncavas |
| R-7 | Diferencias entre CAD (selección de polilíneas, cinta) | Pruebas en BricsCAD V25; diferencias a `Platform/`; AutoCAD lo prueba Álvaro |
| R-8 | El alcance (16-26 días) crece | Fases cerradas con commits verdes; la B (edición) se puede aplazar sin romper la A |

## 10. Dependencias y cambios de formato
- **Dependencias nuevas:** ninguna.
- **Formato de fichero:** se **escribe** el `.SUP` (diseño verificado, `formato_SUP.md`); no se cambia ningún formato existente.
- **Configuración:** campos opcionales nuevos en `SurfaceCreateOptions` (roturas, contorno, islas, filtros, ventana).
- **Documentación en el repo:** `docs/formato-sup.md` (descripción con palabras propias, sin copiar documentación de Aplitop), fila de los comandos nuevos en README e `ITAYUDA`.

## 11. Preguntas para Samuel en la aprobación del plan
1. **Duda 1:** ¿cota del vértice insertado en un cruce con cotas distintas? (propongo la **media** con aviso).
2. **D-15:** ¿te valen los nombres `ITSUPGUARDAR`, `ITSUPCONTORNO` e `ITSUPEDITAR` (y ampliar `ITSUPCREAR`)?
3. **F0:** ¿hago las mediciones T0.1-T0.5 antes de F3 (recomendado) o las dejo para el final?
