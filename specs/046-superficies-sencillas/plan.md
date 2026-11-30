# Plan 046 — Superficies: cinco funciones sencillas

**Spec:** [`spec_046.md`](spec.md) (Aprobada 30/11/2026) · **Estado:** Aprobado (30/11/2026: «Plan aprobado») e implementado · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Cinco órdenes nuevas sobre lo que ya hay: la geometría va al núcleo sobre `TriMesh` (la malla con topología de la 005) y el CAD solo pide opciones, dibuja y guarda. Antes hay que arreglar un límite de `TriMesh`: **no admite dos zonas unidas por un solo vértice**, y *A partir de Malla* las produce.

| Entrada de MDT | Orden nueva |
|---|---|
| A partir de Malla | `ITSUPDEMALLA` |
| Representar Como | `ITSUPCOMO` |
| Rellenar Huecos | `ITSUPHUECOS` |
| Caida de Gota | `ITSUPGOTA` |
| Borrar Superficie | `ITSUPBORRAR` |

## Módulos del núcleo (`IMTerra.Core/Surface/`)
| Módulo | Qué hace | RF |
|---|---|---|
| `TriMesh` (ampliado) | Admite **vértices de pinza** cuando se pide: validación, búsqueda de aristas y de triángulos de un vértice en **todos sus abanicos**; nueva lista de **contornos simples** (parte en el vértice de pinza un contorno que pasa dos veces) | 7 |
| `SupFile`, `SupWriter`, `MeshEditor`, `ContourFinder` | Usan lo anterior: leer, escribir, editar y hallar contorno con pinzas. Borrar un vértice de pinza se rechaza con su motivo | 7 |
| `GridTriangulation.cs` | De una malla: remuestreo (nodos en múltiplos de la celda, bilineal), nodos válidos (con dato y dentro del contorno), 2 o 4 triángulos por celda; **recuento previo** sin construir la superficie | 1-6, 20 |
| `HoleFiller.cs` | Huecos = contornos simples en sentido horario; reconoce islas (marca en la malla o polilínea coincidente a 1 mm); triangula cada hueco solo con sus vértices y mejora **solo las diagonales nuevas** | 12-16 |
| `DropPath.cs` | Recorrido de máxima pendiente sobre la malla: en cara, en arista de vaguada y en vértice; motivo de parada y longitudes 3D y en planta | 17, 19, 20 |

## CAD (`src/IMTerra`)
| Fichero | Qué hace | RF |
|---|---|---|
| `Commands/SurfaceToolsCommands.cs` | Las cinco órdenes, con rutinas internas `Run…` sin cuadro para la sonda | 1-22 |
| `Cad/SurfaceToolsService.cs` | Dibujo con sólidos, polilíneas y malla policara (repartida si pasa de 32 767 vértices), aislar capa y zoom; gotas con círculo y grupo; búsqueda de polilíneas de isla | 9-11, 16, 18 |
| `Cad/TerrainService.cs`, `Cad/SurfaceManager.cs` | **Marca** en todo lo que se dibuja de una superficie; quitar la superficie actual y borrar solo lo marcado con su nombre | 21, 22 |
| `UI/SurfaceToolsSettings.cs`, `UI/PreviewsSurfaceTools.cs` | Cuadros de *A partir de Malla* (con los recuentos reales), *Representar Como* y *Caída de Gota*, con vista previa | 4-6, 10, 18 |
| `Cad/SurfaceToolsProbe.cs` | `ITPRUEBASUP046` | todos |
| `Plugin.cs`, `CommandTable.cs`, `MdtMenuData.cs`, README, `MenuTests` | 5 botones en el panel *Superficies* (209 → **214**); 5 entradas del menú pasan a hechas (244 hechas, 62 en parte, 289 pendientes) | 23 |

## Decisiones técnicas
- **T-1 — Pinzas admitidas, no evitadas.** Un vértice compartido se queda **único**, como lo escribe tcpMDT [APP §62]. La comprobación de Euler se hace contando cada abanico aparte; los vértices normales no cambian. Cuando el vértice es de pinza, la búsqueda recorre todos los triángulos: es lento solo en ese caso, raro, y no hay que mantener índices en cada edición. *Descartado:* duplicar el vértice (dos puntos en el mismo sitio estropean localizar, editar y guardar) y quitar una celda más para deshacer la pinza (pierde terreno y no coincide con tcpMDT).
- **T-2 — Solo donde hace falta.** La tolerancia a pinzas es un **parámetro** que activan leer, escribir y editar superficies. Movimientos de tierras, recorte y fusión (043) siguen **estrictos**, para no cambiar su comportamiento sin spec. *Descartado:* relajar la validación para todos.
- **T-3 — Una sola triangulación de mallas.** `GridTriangulation` sirve a *A partir de Malla* y a la gota sobre una malla (RF-20). El remuestreo exige dato solo en los nodos que **pesan** en la interpolación, de modo que un punto que cae en un nodo no se pierde por un vecino vacío; se contrasta con `p25_2tri`. *Descartado:* reutilizar `GridGeom.Bilinear`, que pide siempre los cuatro, y cambiarlo afectaría a la 022a.
- **T-4 — Relleno sin tocar lo existente.** Cada hueco se triangula por recorte de orejas y después solo se intercambian diagonales **entre triángulos nuevos**. *Descartado:* el ajuste Delaunay actual, que puede cambiar triángulos de fuera del hueco (contra RF-14).
- **T-5 — La gota para al llegar al borde** o cuando ninguna dirección baja. Como la cota baja en cada paso, siempre termina. En una vaguada se queda en la arista mientras el terreno de los dos lados vierta a ella [APP §62]. *Descartado:* avanzar a pasos fijos (como las flechas de la 023), que no reproduce los vértices de tcpMDT.
- **T-6 — Marca por entidad** con los datos extendidos que ya usa IM-Terra (`INGEMISUR_TCP`, tipo `SUPDIB` y nombre de la superficie). Se borra lo marcado con el **nombre de la superficie actual**, esté en la capa que esté. *Descartado:* guardar en el dibujo una lista de entidades (se queda vieja al copiar, borrar o deshacer).
- **T-7 — Orden propia para *Representar Como*.** `ITSUPDIB` no cambia (sigue siendo *Dibujar…*), como en MDT, donde son dos entradas [REF].
- **T-8 — Sin dependencias nuevas ni cambio de formato `.SUP`.** Los ajustes ganan las opciones de los tres cuadros nuevos (`config.xml`; los ficheros antiguos siguen valiendo).

## Estrategia de pruebas
**`CoreTests`, sin datos externos** (en `Surface046Tests.cs`):
- Pinza: crear, validar, escribir, releer, editar a su alrededor; la validación estricta la sigue rechazando.
- `GridTriangulation` con mallas pequeñas construidas en la prueba: diagonal, centro, sin dato, contorno, otra dimensión y recuento previo igual a lo creado.
- `HoleFiller`: dos huecos y una muesca; isla por marca y por polilínea; hueco que toca el borde en un vértice; triángulos antiguos intactos.
- `DropPath` sobre planos conocidos: cara, vaguada, hoyo, zona plana, fuera y borde.

**`CoreTests` con las salidas de tcpMDT** (`_pruebas\superficies_046\`; se omiten si no están):
| Oráculo | Criterio |
|---|---|
| `m1_2tri`, `m1_4tri`, `m2b_2tri`, `m2b_4tri`, `p10_2tri`, `p25_2tri`, `p5_contorno` | 1: mismos triángulos y cotas a ≤ 1 mm (RF-1 a RF-5) |
| 4 recorridos de §62 (copiados como números en la prueba; las superficies, del mismo lugar) | 2: vértices a ≤ 1 mm y distancias (RF-17, RF-19) |
| `huecos.SUP` y `huecos_relleno.SUP` | 3: 68 triángulos, mismos vértices y área; muesca intacta (RF-12 a RF-14) |

**En BricsCAD V25** (`ITPRUEBASUP046`, con la versión instalada): las cuatro representaciones de `hoyo.SUP` contadas por tipo (criterio 4), borrado con una línea ajena en la misma capa (criterio 5), gota con círculo y grupo, relleno e islas por polilínea, y el menú (`ITPRUEBAMENUMDT`). **En tcpMDT:** abrir el `.SUP` que IM-Terra genere desde `m2_sindato.MDE` y mirar *Información* (criterio 6). Compilar BricsCAD *Completa* y *Mínima*; AutoCAD no está instalado.

## Riesgos
1. **Las pinzas tocan una pieza central** (`TriMesh`) que usan la 005 y la 043. Se hacen primero, solas, con toda la batería de pruebas antes de seguir (T-2 limita el alcance).
2. **tcpMDT podría no abrir bien** nuestro `.SUP` con pinza (criterio 6). Si pasa, se comparan los bytes con `m2b_2tri.SUP`, que es suyo.
3. **Reglas de la gota no observadas** (arista horizontal, salida por un vértice del borde, empate entre dos bajadas iguales): se aplican parada en llano o en borde y, en empate, la primera hallada; se declaran.
4. **Mallas grandes:** triangular millones de celdas gasta mucha memoria; el cuadro muestra los triángulos y pide confirmación a partir de 2 millones.
5. **Malla policara y sólidos en BricsCAD:** no se han usado aún desde IM-Terra; se comprueban en la sonda antes de dar el RF-9 por hecho.
6. **Deshacer:** *Rellenar Huecos* no escribe ficheros, pero la `U` del CAD no recupera la superficie en memoria; para volver atrás se activa de nuevo el fichero. La orden lo avisa.

## Orden de trabajo previsto
1. Pinzas en `TriMesh`. 2. A partir de Malla. 3. Caída de Gota. 4. Rellenar Huecos. 5. Representar Como, marca y Borrar Superficie. 6. Menú, cinta, ayuda y README. 7. Sonda, BricsCAD, tcpMDT y validación.
