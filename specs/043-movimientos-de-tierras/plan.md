# Plan 043 — Movimientos de tierras (`ITMOVTIERRAS`), vaciado y fusión de superficies

**Spec:** [`spec_043.md`](spec_043.md) (Aprobada 28/11/2026) · **Estado:** Planificada (pendiente de aprobación) · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Un módulo nuevo del núcleo, `IMTerra.Core/Earthworks/`, que no usa ningún CAD y se apoya en lo que ya existe: `TriMesh`/`MeshEditor`/`SurfaceBuilder`/`SupWriter` (005) para editar y escribir la superficie, `VolumeEngine` (008) para los volúmenes y `SurfaceSet` (042) para sumar el resultado al conjunto. Aporta cuatro piezas nuevas:
1. **El techo de taludes** (`SlopeRoof`): una poligonal cerrada simple + cota + taludes por lado → conjunto de **facetas planas** (techo de cuatro aguas con inglete), hacia fuera o hacia dentro.
2. **El contacto con el terreno** (`EarthContact`): intersección de esas facetas con los triángulos del TIN → anillo de contacto sobre aristas, anillo de la explanada con sus cruces y los puntos de inflexión.
3. **La superficie nueva** (`EarthSurface`): el terreno con el interior del contacto sustituido por explanada + taludes triangulados por facetas; el exterior no se toca.
4. **El volumen objetivo** (`TargetVolume`) y **vaciado / fusión** (`SurfaceClip`, `SurfaceMerge`).
En el CAD, `ITMOVTIERRAS` (un cuadro con vista previa y el modo en una lista), `ITSUPVACIAR` e `ITSUPFUSIONAR`, un panel «Movimientos de tierras» y una sonda. El `.SUP` es siempre **nuevo** y la superficie resultante entra en el conjunto de la 042 como «Proyecto». No cambia ningún formato.

## Módulos
| Módulo | Qué hace | RF |
|---|---|---|
| `Earthworks/EarthPolygon.cs` | Poligonal cerrada simple (lista de `XYZ`, arcos ya discretizados por el CAD): validación (cierre, ≥ 3 vértices, sin autointersección, sin vértices duplicados), orientación, normales exteriores por lado, taludes por lado (`SlopePair` desmonte/terraplén con el general por defecto), cota constante o por vértice, aviso de cóncava | 1, 9 |
| `Earthworks/SlopeRoof.cs` | **Techo de taludes:** para cada lado una **faceta convexa** que es el plano del lado (pendiente 1/talud, perpendicular) recortado por los semiplanos «mi plano es el más alto (desmonte) o más bajo (terraplén)» frente a los otros lados. Da `Z(x, y)`, la lista de facetas (polígonos 3D) y los **puntos de inflexión** (donde cambia de faceta). Convexas: es la fórmula de la spec (mayor distancia a las rectas con el exterior del punto), contrastada con la de 79 contactos de tcpMDT. Cóncavas: cada faceta se limita además a la franja del lado y a la cuña de las bisectrices de sus esquinas (propagación del frente); se declara sin oráculo. Dos techos por polígono: **desmonte** (sube hacia fuera) y **terraplén** (baja) | 1 |
| `Earthworks/EarthContact.cs` | **Contacto:** `ByExplanada(tin, poligono, cota, taludes, modo)`: intersecta cada faceta con cada triángulo del terreno (rejilla de cajas), obtiene segmentos con la cota del terreno, los encadena en uno o varios anillos y fija los vértices sobre aristas del TIN. La explanada gana los cruces de sus lados con aristas del TIN. `ByTerreno(...)`: la polilínea es el contacto (cada vértice con la cota del terreno); las facetas parten del lado inclinado y bajan o suben hacia dentro hasta cortar la cota de la explanada; el contorno de esa intersección es la explanada. Las cuatro variantes (solo desmonte o solo terraplén) usan solo el techo que toca | 2, 3, 4 |
| `Earthworks/EarthSurface.cs` | **Superficie nueva:** clona el TIN; inserta los vértices del contacto sobre aristas (`InsertPoint`) y fuerza sus aristas (`IncorporateBreakline`); borra triángulos y puntos del interior del contacto; triangula el interior con los vértices de la explanada y del contacto **por facetas** (aristas forzadas desde cada vértice de la explanada a su punto de inflexión, para que cada triángulo caiga en un solo plano) y une todo compartiendo los vértices del anillo de contacto; marca roturas (explanada, contacto) en capas `SUP-EXPLANADA`, `SUP-CONTACTOS`, `SUP-INFLEXION`; opciones *Modificar Puntos* y *Cortar Líneas de Rotura*; `SupWriter` con nombre no existente | 5 |
| `Earthworks/TargetVolume.cs` | **Volumen objetivo:** función cota → (desmonte, terraplén) con `VolumeEngine` (mallas 1 m o TIN exacto) y la **interpolación lineal** de la diferencia entre la cota inicial y una segunda cota (por defecto, 5 m hacia la media del terreno bajo la polilínea) hasta que la diferencia esté dentro de la tolerancia (10 %) o se agoten 20 iteraciones; tierra vegetal y esponjamiento; tabla *cota · desmonte · terraplén · diferencia* | 6 |
| `Earthworks/EarthVolume.cs` | Resumen de desmonte, terraplén, neto y áreas de la superficie nueva frente a la de partida (celda 1 m como tcpMDT o TIN exacto) y texto de resumen | 7 |
| `Earthworks/SurfaceClip.cs` | **Vaciado:** inserta la polilínea cerrada como rotura, borra triángulos de dentro o de fuera (por baricentro), y opcionalmente puntos y roturas sueltos | 8 |
| `Earthworks/SurfaceMerge.cs` | **Fusión:** vaciado de la actual con el contorno de la otra (insertando los vértices del contorno de la otra con su cota), copia de sus vértices y triángulos y unión por los vértices del contorno | 8 |
| `src/IMTerra/Cad/EarthworksService.cs` | Lee la polilínea (rectas y arcos a puntos con flecha ≤ 0,01 m; cota desde la superficie o la propia polilínea), carga la superficie de partida (actual o del conjunto), dibuja las polilíneas y puntos de inflexión en sus capas y suma el resultado al conjunto como «Proyecto» (`SurfaceSetService`) | 9, 10 |
| `src/IMTerra/Commands/EarthworksCommands.cs`, `UI/EarthworksSettings.cs`, `UI/PreviewsEarthworks.cs`, `Cad/EarthworksProbe.cs` | `ITMOVTIERRAS` (modo en lista, designar polilínea, cota o volumen objetivo, taludes general y por lado con la vista previa del polígono con los lados numerados y de la sección tipo), `ITSUPVACIAR`, `ITSUPFUSIONAR`, ajustes `AppSettings.Tierras`, `Run` interno para la sonda `ITPRUEBATIERRAS` | 9 a 11 |
| `Plugin.cs`, `CommandTable.cs`, `README.md`, `MenuTests` | Panel «Movimientos de tierras» (3 botones; 206 en total), `ITAYUDA`, fila del README | 11 |

## Decisiones técnicas
- **T-1 Techo por facetas planas** (no por distancia al polígono): cada faceta es un polígono 3D convexo, de modo que el contacto con el terreno es una intersección plano-triángulo exacta y cada triángulo de talud cae dentro de **un solo plano**. Con un cono salían 66 de 79 contactos; con facetas, 79 de 79 [APP §59]. Alternativa descartada: muestrear `Z(x, y)` en una malla y triangular (el talud quedaría redondeado y el contacto no caería sobre aristas del TIN).
- **T-2 Pendiente por lado = relación horizontal/vertical:** el plano de cada lado sube o baja `d / talud`; con taludes distintos por lado, el techo es la envolvente de los planos (con el mismo talud en todos, es la fórmula observada). *El caso de taludes distintos por lado no se observó en tcpMDT* (duda abierta de `Terreno4`): se prueba contra `Terreno4.SUP` con las dos asignaciones posibles (orden de los lados desde el primer vértice o por orientación) y se declara el resultado.
- **T-3 Edición local del TIN, no reconstrucción:** el exterior del contacto conserva **todos** sus vértices y triángulos (criterio 4 de la spec; en tcpMDT 1 516 de 1 534 triángulos iguales). Alternativa descartada: volver a triangular todo con `SurfaceBuilder` (cambiaría triángulos del exterior y deshace roturas del terreno original).
- **T-4 Triangulación del interior por facetas con aristas de inflexión forzadas:** así los triángulos no atraviesan dos planos del techo y la cota interpolada coincide con el techo en cualquier punto (criterio 1: ≤ 0,05 m en 20 000 puntos). Las líneas de inflexión quedan en la capa `SUP-INFLEXION` como en tcpMDT.
- **T-5 `por Cota de Terreno` como el problema inverso:** el contacto es dato; las facetas parten de aristas 3D (cada una con la cota de sus extremos) y la explanada es el corte a la cota dada. Mismo `SlopeRoof` con aristas inclinadas.
- **T-6 Volumen objetivo = interpolación lineal** (secante) de la diferencia desmonte − terraplén entre dos cotas, como tcpMDT (580 → 575 → 579,428). La segunda cota por defecto es propia (5 m hacia la media del terreno); la prueba del oráculo da 575 explícita, que es lo que usó tcpMDT. Alternativa descartada: bisección (más lenta y no reproduce el valor de tcpMDT).
- **T-7 Resultado siempre un `.SUP` nuevo + entrada del conjunto «Proyecto»** (D-3): no hay «Deshacer». El nombre propuesto no existe en la carpeta (`<partida>_MT.SUP`, `_MT2`…).
- **T-8 Vaciado y fusión con las mismas piezas** (`IncorporateBreakline`, `RemoveTriangles`), sin triangulador nuevo; la fusión une por los vértices del contorno de la otra superficie, no por coincidencia de coordenadas.
- **T-9 Núcleo sin CAD ni `ValueTuple`:** los arcos se discretizan en el CAD; el núcleo recibe puntos (`XYZ`). El polígono se trabaja en el sistema de coordenadas de la superficie (restando el centro para no perder precisión: UTM ≈ 4 × 10⁶).

## Riesgos
1. **Polígonos cóncavos** (esquinas entrantes): el techo por propagación del frente puede cruzarse; sin oráculo de tcpMDT. Se prueba con L y T construidas (contacto sobre el techo ±ε, malla válida sin triángulos invertidos) y se declara.
2. **`Terreno4`/taludes por lado:** la asignación podría no deducirse del oráculo; entonces el criterio 5 se declara no cumplido, sin bloquear el resto.
3. **Contacto con varias componentes** (isla de terreno dentro de la explanada, contacto que sale por el borde de la superficie): se anillan todas; los que salen de la superficie se avisan y se recortan (casos límite de la spec).
4. **Robustez numérica** de la intersección faceta-triángulo con triángulos casi horizontales (talud contra terreno plano): tolerancia 1e-9 relativa y tests con terreno plano (cota = terreno ⇒ talud de longitud 0).
5. **Rendimiento:** RNF-2 (100 vértices sobre 100 000 triángulos en ≤ 5 s) depende de la rejilla de cajas y de recortar por la caja del techo; se mide en la sonda y en `CoreTests` con un TIN grande sintético.
6. **Redondear Esquinas:** no probado en tcpMDT; queda fuera (spec), por lo que las esquinas convexas llevan siempre inglete.
7. **AutoCAD** sin probar (solo se compila el proyecto de BricsCAD, igual que las anteriores).

## Estrategia de pruebas
- **`CoreTests`** (nuevo `EarthworksTests.cs`, con `ITCP_PRUEBAS25` → `_pruebas\movtierras_043`):
  - (a) `SlopeRoof`: cuadrado y rectángulo con cota 0 y taludes 0,667/1,5 contra la fórmula; los **79 contactos** de `Terreno2.SUP` sobre el techo a ±0,06; envolvente con taludes distintos; cóncavas en L y T (propiedades).
  - (b) `EarthContact`: con `Terreno.SUP` + `Explanada1` + cota 579,428 → contacto de 79 vértices ± 3 sobre aristas y a la cota del terreno; con terreno plano y cota igual al terreno → sin talud; todo desmonte → «La explanada debe intersectar con la cota».
  - (c) `EarthSurface`: **oráculo 1:** `Terreno2.SUP` de tcpMDT, |ΔZ| ≤ 0,05 en 20 000 puntos al azar, volumen ≤ 0,2 %, vértices del exterior idénticos; **oráculo 2:** `Terreno3.SUP` con `Explanada2` a 575 por *Cota de Terreno* (985 vértices ± 5); `Terreno4` con las dos asignaciones; `SupWriter` y relectura sin errores de topología.
  - (d) `TargetVolume`: 580 → 575 → **579,428 ± 0,005**; la tabla de iteraciones; tolerancia respetada.
  - (e) propiedades: desmonte + terraplén de superficies intercambiadas = lo mismo con signo cambiado; vaciar y fundir lo vaciado devuelve el volumen original; el vaciado interior + exterior suman el total.
  - (f) rendimiento con un TIN sintético de 100 000 triángulos.
- **BricsCAD V25** (Completa): sonda `ITPRUEBATIERRAS` con las tres operaciones sobre una copia de Ejemplo12 en `_pruebas`, la suma al conjunto, las capas del dibujo, el resumen y la vista previa; Mínima solo compila; AutoCAD sin probar.
- `MenuTests`: panel «Movimientos de tierras» y 206 botones.

## Dependencias y cambios de formato
Sin dependencias nuevas ni cambios de formato (`.SUP` como los de tcpMDT; el conjunto es el de la 042). La configuración gana la sección opcional `Tierras`.

## Cobertura de RF
RF-1 `EarthPolygon` y `SlopeRoof`; RF-2, RF-3 y RF-4 `EarthContact`; RF-5 `EarthSurface`; RF-6 `TargetVolume`; RF-7 `EarthVolume`; RF-8 `SurfaceClip` y `SurfaceMerge`; RF-9 y RF-10 `EarthworksService` y comandos; RF-11 panel, ayuda, README, `MenuTests`, ajustes y sonda.
