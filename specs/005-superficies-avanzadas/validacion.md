# Validación de la spec 005

# Validación — Spec 005: superficies avanzadas (roturas, contorno, islas, edición y escritura de `.SUP`)

**Fecha:** 20/11/2026 · **Spec:** [`spec.md`](spec.md) · **Plan:** [`plan.md`](plan.md) · **Tareas:** [`tasks.md`](tasks.md) (43/44; queda T0.1, la medición del indicador de contorno/islas en tcpMDT) · **Salida de pruebas:** [`final_coretests.txt`](final_coretests.txt)

**Veredicto: cumplida con reservas** (abajo). Los 25 requisitos están implementados y los 6 criterios cumplidos con pruebas, con **tcpMDT 25 abriendo los `.SUP` escritos por IM-Terra** (también con contorno e isla) y con los comandos ejecutados en BricsCAD V25 tras reiniciarlo (§3b). Queda sin probar AutoCAD y sin medir el indicador de contorno/islas del `.SUP`.

## 1. Pruebas ejecutadas
| Qué | Resultado |
|---|---|
| `CoreTests` (net48 con el núcleo net46; con `ITCP_PRUEBAS25`) | **131 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5: `C:\MDT75 Ejemplos`). **33 pruebas nuevas «Superficie: …»**, todas OK |
| Núcleo en **net8.0** (`net8_harness`, mismas pruebas) | **33 de 33 OK**, mismos números |
| Compilación con el proyecto de **BricsCAD V25** (`-p:Etapa=Completa -p:BricsTarget=net48`) | 0 errores. El proyecto de AutoCAD no se puede compilar en este equipo (faltan sus DLL) |
| **`.SUP` escritos por IM-Terra abiertos en tcpMDT 25** (BricsCAD V25) | 3 de 3 se abren y dan lo esperado (§3) |
| Prueba de arquitectura de `CoreTests` | OK: ningún CAD en el núcleo; todos los tipos nuevos en `IMTerra.Core` (carpeta `Surface/`) |
| Edición aleatoria | 1 500 ediciones: 1 090 aplicadas, 410 rechazadas, **siempre malla válida** y las rechazadas no cambian nada |
| Rendimiento | 200 000 puntos con 100 roturas (2 262 tramos, 431 cruces): **0,9 s** (límite 30 s) |

## 2. Requisitos
| RF | Cobertura | Prueba / evidencia |
|---|---|---|
| RF-1 roturas como aristas | ✔ | `forzado de segmentos` (+ estrés con puntos degenerados), `triangulación con roturas y estrés` (15 semillas × 12 roturas); `prueba_rotura` frente a tcpMDT 25; Delaunay libre de `prueba_puntos` = **178 triángulos con los mismos que tcpMDT** |
| RF-2 cruces con vértice y aviso | ✔ | `cruces de roturas…` (X, T, tres por un punto, solapes); cota = media con nota en el aviso; marca en el CAD con círculo en `SUP-ERROR-CRUCES` |
| RF-3 contorno | ✔ | áreas exactas (cuadrado, L); error con 2 contornos y con contorno abierto; contorno que deja fuera todo → error |
| RF-4 islas (unión de las que se tocan) | ✔ | isla, islas solapadas (2 575), isla fuera con aviso, isla sin contorno |
| RF-5 entradas 2D/3D/arcos y cota por punto coincidente | ✔ | `normalización de líneas de rotura…`; en BricsCAD con una 3D polilínea y una polilínea 2D a elevación 47 |
| RF-6 vértices 3D de las roturas | ✔ | `IncludeBreaklineVertices` con prueba |
| RF-7 curvas de nivel como roturas, ventana | ✔ | ventana (límites incluidos), triángulos planos fuera; las curvas de nivel valen como capa de roturas |
| RF-8 filtros de longitud | ✔ | mínima (descarta el posterior), máxima solo exterior (reproduce los 11 triángulos de tcpMDT), contadores |
| RF-9 avisos | ✔ | roturas fuera del contorno, sin apoyo en puntos, cota nula, puntos de cota 0 |
| RF-10 hallar contorno | ✔ | `prueba_rotura`: **19 vértices, iguales a los de tcpMDT** (los de la malla de IM-Terra coinciden vértice a vértice); contorno + huecos = área de la malla en los `.SUP` de ejemplo |
| RF-11 escritura verificada | ✔ | bytes frente al formato; **tcpMDT 25 abre los escritos** (§3) |
| RF-12 comprobación previa | ✔ | malla no válida → no se escribe (sin fichero) |
| RF-13 atómica y sin sobrescribir | ✔ | destino existente, carpeta inexistente, sin temporales |
| RF-14 leer y reescribir los ejemplos | ◐ | **23 de los 29 `.SUP` de ejemplo** se leen, escriben y releen sin pérdida (18 comprobados byte a byte); `MollinaEje2.SUP` ya se lee (reserva resuelta: segundo grupo de capas); **6** tienen triángulos solapados o invertidos (reserva 4) |
| RF-15 ficheros no válidos | ✔ | vacío, texto, truncado en 7 puntos, número de aristas corrupto |
| RF-16 invertir diagonal | ✔ | convexa, borde, cóncava, con indicador; deshacer |
| RF-17 insertar línea | ✔ | oblicua, por vértices intermedios, cruce → error sin cambios |
| RF-18 borrar triángulo y líneas | ✔ | borde, interior (hueco), abanico que dejaría un vértice suelto (se rechaza) |
| RF-19 editar y borrar vértice | ✔ | cota y bloqueo, mover, borrar interior (−1 vértice, −2 triángulos) y de borde; los de rotura se rechazan |
| RF-20 incorporar puntos y roturas | ✔ | dentro, sobre arista, sobre vértice, fuera de la superficie; rotura con capa |
| RF-21 cambiar cotas | ✔ | incremento a todos los no bloqueados |
| RF-22 válida tras cada edición, deshacer | ✔ | instantáneas (10 pasos), edición aleatoria |
| RF-23 ampliar el comando de crear | ✔ | ejecutado en BricsCAD V25 (§3b) |
| RF-24 comandos de guardar, contorno y edición | ✔ | los tres ejecutados en BricsCAD V25 (§3b) |
| RF-25 progreso y cancelación | ✔ | progreso creciente y cancelación sin resultado parcial en el núcleo; el CAD reutiliza el de la 008 (la Esc no se probó en vivo) |

## 3. Escritura frente a tcpMDT 25 (BricsCAD V25, *Establecer Superficie Actual* + *Información*)
| Fichero escrito por IM-Terra | Información de tcpMDT 25 |
|---|---|
| `imt_puntos.SUP` (16 652 bytes, como el original) | 178 triángulos, 101 vértices, perímetro 371,965 / 372,602, superficie 5 660,628 / 5 818,085, cotas 45,030 / 52,810: **idéntico al original** |
| `imt_rotura.SUP` (puntos + 2 roturas cruzadas, vértice en el cruce) | 187 triángulos, 104 vértices, superficie 5 798,910 / 5 957,863 (el original de tcpMDT, sin vértice en el cruce: 185 y 103) |
| `imt_topoInicial.SUP` (reescritura de `Ejemplo03\topograficoInicial.SUP`) | 1 328 triángulos, 742 vértices, perímetro 1 612,493 / 1 622,144, superficie 63 420,046 / 64 340,681 |

La cabecera se escribe «limpia» (solo los campos conocidos, el resto a cero): tcpMDT la acepta y propone la capa `SUP-<nombre>`.

## 3b. Comandos en BricsCAD V25 (tras reiniciarlo con la compilación nueva)
Dibujo de prueba: 101 puntos de `prueba_puntos`, una polilínea 3D y una 2D a elevación 47 (roturas que se cruzan), un contorno en L y una isla.
| Comando | Resultado |
|---|---|
| `ITSUPCREAR` | El diálogo nuevo con la vista previa de roturas, contorno e islas; con las capas puestas: avisos de los 2 cruces (uno rotura-contorno en (255; 280) y otro entre roturas en (259,876; 280), cota 46,978 con la nota de la media), círculos en `SUP-ERROR-CRUCES`, **81 vértices y 138 triángulos**, guardado como `.SUP` |
| `.SUP` creado, abierto con tcpMDT 25 | **138 triángulos, 81 vértices, perímetro 2D 323,223, superficie 3 738,976**: la misma área que calcula IM-Terra; la isla sale como hueco |
| `ITSUPCONTORNO` | 1 polilínea 3D de 20 vértices en `ROT-CONTORNO` y 1 isla en `ROT-ISLAS` |
| `ITSUPGUARDAR` | `.SUP` con 138 triángulos, 6 aristas de rotura y la capa `ROT-IMT` al releerlo |
| `ITSUPEDITAR` | Cotas +5 (81 vértices), deshacer, borrar vértice (138 → 136 triángulos), invertir diagonal, salir; la superficie queda modificada y se guarda con `ITSUPGUARDAR` (80 vértices, 136 triángulos, malla válida) |
Dos fallos encontrados y corregidos en esta prueba: el aviso «vértices de rotura sin cota» contaba los del contorno y las islas, y al releer un `.SUP` con hueco se ignoraban sus aristas de rotura (la cabecera cuenta los triángulos reales); además, una superficie cargada de un `.SUP` perdía sus roturas al editarla y guardarla (ahora se relee con la topología; **corrección no ejecutada en vivo**).

## 4. Criterios de finalización
| # | Criterio | Estado |
|---|---|---|
| 1 | Roturas, contorno e islas con pruebas sintéticas | ✔ |
| 2 | Ejemplos de tcpMDT 25: 178 triángulos, segmentos como aristas, contorno de 19 vértices | ✔ (el contorno de 19 es el de `prueba_rotura`; `prueba_puntos` sola tiene 22) |
| 3 | Reescritura sin pérdida y **apertura en tcpMDT 25** | ✔ (6 ficheros reales con triángulos solapados no se reescriben, reserva 4) |
| 4 | Edición válida tras cada operación | ✔ |
| 5 | 200 000 puntos con roturas < 30 s | ✔ (0,9 s) |
| 6 | Comandos probados en BricsCAD; README e `ITAYUDA` | ✔ (BricsCAD V25; AutoCAD lo prueba Álvaro) |

## 5. Reservas
1. **Pruebas en vivo hechas en BricsCAD V25** (§3b); no se probó la cancelación con Esc ni «Incorporar» (requiere designar entidades con el ratón), y la corrección de relectura de `.SUP` con roturas tras la última compilación no se ha vuelto a ejecutar.
2. **AutoCAD sin probar**; el proyecto de AutoCAD no se compila en este equipo. Lo prueba Álvaro.
3. **T0.1 sin medir:** si tcpMDT usa un indicador propio para las aristas de contorno e islas al guardar una superficie con ellos. En ningún `.SUP` de ejemplo de 25 aparece (solo 0 y 4); IM-Terra escribe esas aristas con indicador 0, igual que el borde de `prueba_puntos`, y tcpMDT abre el fichero con hueco y da la misma área.
4. **6 `.SUP` reales** (Solera, Solera2, redes, superficie, Eje1-Eje2-Final-Izquierda, topograficoFinal) tienen triángulos solapados o invertidos de área casi nula entre vértices a 1 mm: se leen con `SupFile.Read` pero no se cargan como malla editable ni se reescriben.
5. **Longitud máxima «solo exterior»:** se reproduce con `prueba_puntos` (178), pero no se ha medido en tcpMDT con un caso que distinga triángulos interiores y exteriores.
6. **Decisiones propias no medidas en tcpMDT:** vértice en el cruce de roturas con la **media** de las cotas (tcpMDT no lo inserta; decisión de Samuel); los vértices de contorno e islas **sin cota** toman la de la superficie de los puntos (tcpMDT exige puntos en esos vértices); la cota nula de una rotura queda en 0 con aviso; la longitud máxima de la cabecera del `.SUP` se escribe como se pide (0 por defecto; tcpMDT acepta 0 y 50).
7. **Lectura más estricta** de `.SUP` (tamaño de la cola, longitud de cabecera): comprobada con los 29 ejemplos de 25 de este equipo, pero no con los de MDT 7.5 (`C:\MDT75 Ejemplos`, que no está aquí; son 2 de los 11 fallos previos).
8. **Límites de la edición:** los vértices de líneas de rotura no se mueven ni se borran (hay que borrar la línea); un punto exterior solo se une si ve el borde sin cruzar otras zonas; no se recuperan en el CAD las roturas de un `.SUP` (solo la tabla de capas, y el indicador de arista de rotura en la malla del núcleo).
9. **Iconos de la cinta provisionales** (`0xEAE1`, `0xEB41`, `0xEA6A`).
