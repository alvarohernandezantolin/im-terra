# Validación — Spec 043: Movimientos de tierras (`ITMOVTIERRAS`), vaciado y fusión de superficies

**Fecha:** 28/11/2026 · **Spec:** [`spec_043.md`](spec_043.md) (Aprobada 28/11/2026) · **Plan:** [`plan_043.md`](plan_043.md) (aprobado 28/11/2026) · **Rama:** `desarrollo_samuel`
**Veredicto: cumplida con reservas.** El núcleo reproduce los oráculos de tcpMDT 25 (Ejemplo12) con diferencias de cota **menores de 1 mm** y los mismos volúmenes: `Terreno2.SUP` (por cota de explanada y volumen objetivo), `Terreno3.SUP` (por cota de terreno) y `Terreno4.SUP` de la guía (taludes distintos por lado). Las variantes «solo desmonte / solo terraplén» también dan la superficie cuando la explanada corta el terreno en parte en desmonte y en parte en terraplén (T3.3). Quedan **con reservas**: las polilíneas cóncavas (sin oráculo), el contraste de las variantes con tcpMDT (solo por propiedades y volúmenes) y los cuadros sin recorrer con clics.

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); doce pruebas nuevas «Tierras: …» en `tests/CoreTests/EarthworksTests.cs` (techo de taludes, taludes por lado y cóncavas, contacto por cota de explanada, por cota de terreno, variantes, superficie nueva y la de las variantes, oráculos Terreno2/3/4, volumen objetivo, vaciado, fusión, fusión con Ejemplo12 y rendimiento) y `MenuTests` con el panel nuevo «Movimientos de tierras» (3 botones) y **206 botones** en total.
- BricsCAD V25 **Completa**: sonda `ITPRUEBATIERRAS` (`tierras_probe_043_completa.txt`): **16 comprobaciones, todas correctas** (`.SUP` escrito y releído, cota frente a `Terreno2.SUP` y `Terreno3.SUP`, conjunto, capas y puntos del dibujo, volumen objetivo, Pie de Desmonte y Cabeza de Terraplén, errores, vaciado, fusión y vistas previas). **Mínima:** compila sin errores.
- La sonda destapó dos fallos reales, ya corregidos: la fusión de un hueco con su pieza dejaba puntos casi coincidentes con el borde (`TinCrossings` daba cruces falsos con aristas casi colineales) y la prueba de «fuera» usaba un punto fuera de la superficie.

## Oráculos de tcpMDT 25 (Ejemplo12, `_pruebas\movtierras_043` y `Resultados`)
| Prueba | Resultado |
|---|---|
| Los 79 contactos de `Terreno2.SUP` sobre el techo de taludes (RF-1) | Error máximo **0,0000 m** (la spec pedía ±0,06) |
| Contacto de `Terreno.SUP` + `Explanada1` a 579,428 (RF-2) | 79 vértices propios frente a 79 de tcpMDT, **0 sin pareja** a 1 cm |
| Explanada de `Terreno3.SUP` (por cota de terreno, RF-3) | Los 66 vértices de tcpMDT caen sobre la explanada propia, distancia máxima **0,0000 m** |
| Superficie nueva frente a `Terreno2.SUP` (RF-5) | 17 384 puntos al azar: \|ΔZ\| máx **0,0000 m**; desmonte 88 947,6 y terraplén 88 453,7 m³ (idénticos); 817 vértices frente a 818 |
| Superficie nueva frente a `Terreno3.SUP` (RF-3, RF-5) | 20 000 puntos: \|ΔZ\| máx **0,0000 m**; desmonte 46 595,6 m³ (idéntico); 954 vértices frente a 984 |
| Terreno4 de la guía, taludes por lado (RF-1) | \|ΔZ\| máx **0,0004 m**; desmonte 47 442,5 y terraplén 97 261,9 frente a 97 262,1 m³; 1 060 vértices frente a 1 061. Los taludes por lado se aplican **por lado** (S 0,667/1,5, E 1,5/1, N 0,667/1,5, O 1,5/1), no por un orden distinto |
| Volumen objetivo 580 → 575 (RF-6) | Cota **579,430** (tcpMDT 579,428) en 3 intentos con la tolerancia del 10 % |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Techo de cuatro aguas con inglete, taludes por lado, cota por vértice y cóncavas | `TestSlopeRoofConvex` y `TestSlopeRoofGeneral`: fórmula de la spec, los 79 contactos, L y U sin huecos — correcto; cóncavas sin oráculo |
| RF-2 | Contacto por cota de explanada | `TestEarthContactExplanada`: terraplén y desmonte llanos, ladera y Ejemplo12 — correcto |
| RF-3 | Contacto por cota de terreno | `TestEarthContactTerreno` y oráculo Terreno3 — correcto; contacto con partes en desmonte y en terraplén = «Explanada errónea» |
| RF-4 | Solo desmonte o solo terraplén | `TestEarthContactVariants` y `TestEarthVariantSurface`: ladera y Ejemplo12 (solo desmonte 88 953,0 m³ sin terraplén y solo terraplén 88 459,1 m³ sin desmonte, frente a los 88 947,6 y 88 453,7 de tcpMDT con ambos); cota igual a la esperada en 4 000 puntos; la suma de las dos variantes da el movimiento completo — correcto |
| RF-5 | Superficie nueva | `TestEarthSurface` y oráculos: exterior intacto (vértices y triángulos), válida, `.SUP` escrito y releído — correcto |
| RF-6 | Volumen objetivo | `TestEarthVolume`: 580 → 575 → 579,430; tolerancia fina converge; diferencia deseada ≠ 0 — correcto |
| RF-7 | Resumen de volúmenes | `TestEarthVolume`: mallas = tcpMDT, TIN exacto al 1 %, factores, intercambio — correcto |
| RF-8 | Vaciado y fusión | `TestSurfaceClip`, `TestSurfaceMerge`, `TestSurfaceMergeEjemplo12`: interior + exterior = total; vaciar y fundir devuelve el original — correcto |
| RF-9 | `ITMOVTIERRAS` | Sonda: `.SUP`, conjunto, capas `SUP-EXPLANADA`, `SUP-CONTACTOS`, `SUP-INFLEXION`, resumen y volumen objetivo — correcto con reservas |
| RF-10 | `ITSUPVACIAR` e `ITSUPFUSIONAR` | Sonda — correcto con reservas |
| RF-11 | Panel, ayuda, README, `MenuTests`, ajustes y sonda | 206 botones, `ITAYUDA`, README, vista previa (PNG), `AppSettings.Tierras`, sonda 16/16 — correcto |
| RNF-2 | 100 vértices sobre 100 000 triángulos en ≤ 5 s | Contacto y superficie en 0,6 s; volumen objetivo (3 intentos) en 2,6 s — correcto |

## Reservas
1. **Variantes solo desmonte / solo terraplén (T3.3):** la zona modificada la limitan el contacto y la curva de nivel de la cota de la explanada dentro de ella; las líneas de la explanada y de inglete se recortan a esa zona. Los volúmenes de cada tipo cuadran con los de tcpMDT con ambos (0,006 %) pero **no se contrastaron con el programa** (no se probó *Pie de Desmonte* en tcpMDT) y la explanada debe tener cota constante. *Por cota de terreno* con una variante exige que el terreno bajo todo el contacto quede del lado correcto.
2. **Poligonales cóncavas:** el techo se construye por propagación de las bisectrices y se prueba con L y U (cubre todo el exterior y es continuo), pero tcpMDT no se observó con cóncavas y no hay oráculo.
3. **Vértices de más en tcpMDT:** `Terreno3.SUP` lleva 30 vértices más que la superficie propia (954 frente a 984; tcpMDT añade cruces con aristas del TIN en la explanada y en el contacto). La superficie es la misma (|ΔZ| = 0), pero el criterio de vértices ±5 de la spec se cumple solo para `Terreno2.SUP` y `Terreno4.SUP`.
4. **Terreno4:** las esquinas de la explanada se tomaron de los vértices a 557 de `Terreno4.SUP` y no de `Explanada3.dwg`; la asignación de taludes por lado se dedujo con ellas y por orientación (S, E, N, O), que coincide con el orden desde el primer vértice.
5. **Segunda cota del volumen objetivo:** la automática (5 m hacia la media del terreno bajo la polilínea) es propia; tcpMDT usó 575 (oráculo con la segunda cota dada).
6. **Fusión:** la superficie incluida debe quedar dentro de la base o encajar en su hueco (si no, error claro); la fusión por contorno con vértices a otra cota abre escalones entre triángulos.
7. **Contacto con varios anillos:** solo se usa el que rodea a la explanada (se avisa de los demás).
8. **Fuera de alcance (spec):** talud entre superficies, relleno a cota, terreno modificado, redondear esquinas, peines, unidades de obra y deshacer (043b).
9. **Cuadros** de los tres comandos no recorridos con clics (se ejecutaron sus rutinas y se generó la vista previa de cada uno).
10. **AutoCAD:** no probado (las DLL no están instaladas aquí; solo se compiló el proyecto de BricsCAD).

## Cambios en código compartido
- `Tin.TrianglesInBox`, `TriMesh.InsertPoint(..., legalize)` (sin intercambiar diagonales, para que el exterior no cambie) y un comparador de claves de arista (`LongKeyComparer`) en `TriMesh` y `SupWriter`: el predeterminado agrupaba en pocas cubetas las aristas de mallas numeradas en orden y la construcción de vecinos era cuadrática (un TIN de rejilla de 100 000 triángulos tardaba minutos; ahora 28 ms). Beneficia a todas las superficies grandes.
