# Plan 047 — Talud entre Superficies y Relleno a Cota

**Spec:** [`spec_047.md`](spec.md) (Aprobada 30/11/2026) · **Estado:** Aprobado (30/11/2026: «Plan aprobado») · **Rama:** `desarrollo_samuel`

## Resumen de la solución
**Talud entre Superficies** es la 043 con un objetivo que ya no es una cota sino una superficie. Con los dos techos que ya sabe construir (`SlopeRoof`) desde el contorno con la cota del terreno:

> **cota nueva = la de la superficie límite, sin bajar del techo descendente ni subir del ascendente**

En el contorno los dos techos valen la cota del terreno, así que la superficie arranca en él; al alejarse, el margen entre ambos se abre y en cuanto la límite cabe, se sigue. Una sola fórmula cubre bajar, subir, mezcla de ambos, interior y exterior.

**Comprobado antes de planificar** (prototipo sobre `SlopeRoof` actual, 20 000 puntos al azar por caso):

| Caso | Diferencia máxima con tcpMDT |
|---|---|
| Interior, límite por debajo (`terreno2`) | **0,000 m** |
| Interior, límite que cruza (`terreno4`) | **0,000 m** |
| Exterior, dentro del terreno (`terreno3`) | **0,000 m** |

**Relleno a Cota** no usa taludes: es la parte del terreno por debajo de la cota conectada con el punto.

| Entrada de MDT | Orden |
|---|---|
| por Talud entre Superficies | `ITTALUDSUP` |
| por Relleno a Cota | `ITRELLENOCOTA` |

## Módulos del núcleo (`IMTerra.Core/Earthworks/`)
| Módulo | Qué hace | RF |
|---|---|---|
| `PondFill.cs` | Recinto de relleno recorriendo triángulos desde el punto: orilla, islas, si rebosa y **cota máxima sin rebosar**; superficie nueva (recinto plano, triangulado sin vértices interiores), volumen exacto, área y profundidad máxima | 7-10 |
| `SurfaceOverlay.cs` | Construye la superficie **exacta** de la fórmula: la límite recortada a la zona; cada triángulo se parte por las caras de los dos techos y por las líneas donde la límite los cruza (con `ConvexClip`); después se sueldan vértices y se evita que quede un vértice a media arista del vecino | 2, 3, 6 |
| `SlopeToSurface.cs` | Contorno con la cota del terreno (cruces con sus aristas, taludes por lado), zona interior o exterior, unión con el terreno que no cambia, contornos de encuentro, avisos y errores, y la parte de talud por separado para su volumen | 1, 4, 5, 11 |
| `EarthSurface.cs` (ampliado) | El relleno de una zona con islas y el copiado de roturas pasan a ser reutilizables, sin cambiar lo que hace hoy | 8 |

## CAD (`src/IMTerra`)
| Fichero | Qué hace | RF |
|---|---|---|
| `Commands/PondSlopeCommands.cs` | Las dos órdenes, con rutinas internas `Run…` sin cuadro para la sonda; guardan, suman al conjunto y dan volúmenes con lo que ya usa la 043 (`EarthworksService`, `EarthVolume`) | 1, 7, 10, 11 |
| `UI/PondSlopeSettings.cs`, `UI/PreviewsPondSlope.cs` | Dos cuadros con vista previa: una sección con terreno, límite y taludes; y un hueco en sección con la lámina a la cota | 12 |
| `Cad/PondSlopeProbe.cs` | `ITPRUEBA047`, con el informe línea a línea | todos |
| `Plugin.cs`, `CommandTable.cs`, `MdtMenuData.cs`, README, `MenuTests` | Panel *Movimientos de tierras* de 3 a 5 botones (214 → **216**); menú a 246 hechas y 287 pendientes | 12 |

## Decisiones técnicas
- **T-1 — La fórmula del recorte entre techos** [comprobada arriba]. *Descartado:* generalizar `EarthContact.ByTerreno`, que busca una curva de nivel horizontal y no admite que el contorno tenga partes en desmonte y en terraplén.
- **T-2 — Superficie exacta, no por muestreo.** Las tres superficies (límite y los dos techos) son planas a trozos, así que se puede partir cada trozo y obtener la superficie sin aproximar. *Descartado:* triangular una nube de puntos de una rejilla (pierde las aristas y el volumen cambia con la celda).
- **T-3 — Lo que se conserva no se toca.** El terreno fuera de la zona (o dentro, en el exterior) se recorta con `SurfaceClip`, que no intercambia diagonales, y solo gana vértices sobre el contorno.
- **T-4 — Si los dos techos se contradicen** (el descendente por encima del ascendente, posible si el terreno bajo el contorno es más empinado que los taludes) se toma la media y se **avisa**. No se vio en tcpMDT.
- **T-5 — Cota máxima del relleno:** la menor, entre todos los caminos desde el punto hasta el borde, de la cota más alta de cada camino. Es exacta en un terreno triangulado.
- **T-6 — Órdenes propias** y no modos de `ITMOVTIERRAS`: cada entrada del menú abre su cuadro, y el relleno no usa ni polilínea ni taludes.
- **T-7 — Sin dependencias nuevas ni cambios de formato.** Los ajustes ganan las opciones de los dos cuadros; la configuración actual sigue valiendo.

## Estrategia de pruebas
**`CoreTests` sin datos externos:** un cono invertido y una balsa de fondo plano (orilla, isla, rebose y cota máxima); un contorno sobre planos conocidos con la límite debajo, encima y cruzando, interior y exterior, cóncavo y con taludes distintos por lado; límite que no cubre; talud que se sale del terreno; la malla resultante válida y lo conservado idéntico.

**Con las salidas de tcpMDT** (`_pruebas\movtierras_047\`):
| Oráculo | Criterio |
|---|---|
| `hoyo2.SUP` y la orilla de §63 | 1: 18 vértices, 1 155,556 m² (corregido al validar), 1 051,852 m³, cota máxima 104,500 y los dos avisos |
| `terreno2.SUP` | 2: ≤ 0,05 m en 10 000 puntos y desmonte ≤ 0,5 % de 13 703,971 m³ |
| `terreno4.SUP` | 3: igual; desmonte 598,078 y terraplén 546,840 m³ |
| `terreno3.SUP` | 4: ≤ 0,05 m dentro del terreno; nada fuera de él; las dos cifras |

**En BricsCAD V25:** `ITPRUEBA047` lanzada con un guion de arranque; una pasada en pantalla de cada orden; **tcpMDT abre** los `.SUP` creados (criterio 5). Compilar *Completa* y *Mínima*.

## Riesgos
1. **Trozos muy finos** al partir la superficie pueden dar una malla inconsistente. Por eso `SurfaceOverlay` se hace y se prueba solo, con `Validate` y contornos casi alineados con las aristas, antes de unirlo a lo demás.
2. **Rendimiento** (RNF-2): cada triángulo solo se cruza con las caras de techo cuya caja lo toca. Se mide con superficies de 100 000 triángulos.
3. **Exterior pegado al borde del terreno:** por RF-6, si el talud llega al borde sin alcanzar la límite **no se crea** la superficie, y el mensaje dirá dónde. Es estricto: si prefieres que se cree con el borde en talud y un aviso, habría que cambiar RF-6 antes de aprobar el plan.
4. **Volúmenes:** los de tcpMDT son por celdas de 1 m enteras; se comparan por mallas donde la zona coincide y se dan además los exactos.
5. **Sin observar en tcpMDT:** límite inalcanzable, isla dentro del relleno y exterior con la límite por encima.

## Orden de trabajo previsto
1. Relleno a Cota en el núcleo. 2. Partición de la superficie (`SurfaceOverlay`). 3. Talud entre Superficies. 4. Las dos órdenes y sus cuadros. 5. Menú, cinta, ayuda y README. 6. Sonda, BricsCAD, pantalla y tcpMDT. 7. Validación.
