# Spec interna 038 — Mediciones de áreas: Listado de Áreas y Mediciones de Plataforma, de Transversales y de Taludes

**Estado:** Hecha con reservas (27/11/2026) · **Fase:** E2 · **Depende de:** 007 (`TypicalSection`, `SectionSolver`), 032a (`.ITSEG`), 032b1/b2 (`PavementSegment.Pks`, `PavementMediciones`, listados), 034 (`.TRA` del segmento), 036 (áreas entre perfiles, `CrossVolumeSection`), 009/016 (`ListingTable`) · **Estimación:** L (6-9 días)

## Contexto y objetivo
El submenú **Mediciones ▸ Áreas** de tcpMDT tiene cinco listados; «Mediciones de Firmes» ya está hecha (032b2). Esta spec cubre los otros cuatro, **los cuatro a la vez** (decisión de Samuel, 26/11/2026): **Listado de Áreas**, **Mediciones de Plataforma**, **Mediciones de Transversales** y **Mediciones de Taludes**. Los cuatro leen un segmento (eje, rasante, sección tipo y transversales del terreno), construyen la sección de proyecto de cada PK y la miden: áreas de desmonte y terraplén, ocupación y asiento, anchura de cada vector de la plataforma, coronación, taludes, cunetas y muros. Hace falta ampliar la sección tipo con **cuneta, geología (tierra / tránsito / roca) y tierra vegetal**, que IM-Terra aún no modela.

## Lo observado y lo que se sabe
- **[APP §53, Ejemplo10, `firme.SEG`]** Ocho listados exportados a `_pruebas\areas_038\` y la sección real (dibujo de perfiles, volcado `perfiles_dump.txt` de 115 perfiles: terreno, subrasante y rasante de cada PK). Sección: dos carriles de 12,0227 y 8,9492, caras de firme de 1,005 (0,67 × 1,5), cuneta triangular a la izquierda, taludes de desmonte a la izquierda y de terraplén a la derecha en los primeros PK (advertencias 22 y 23: sin talud asignado a la izquierda de 105 a 495 y a la derecha desde 65); sin arcén, mediana, muro ni geología.
- **[APP §53] Reglas ya deducidas y comprobadas contra los listados:**
  1. **Valor de tramo = medida del perfil del PK × distancia al PK siguiente** (no la media de los dos perfiles); dos filas por PK (tramo y acumulado) en Plataforma, Transversales y Taludes; el último PK no tiene tramo.
  2. **Plataforma:** anchura del vector × distancia (planta = alzado en esta sección, sin pendiente transversal que desarrollar); total 10 634,136, el mismo de «S.CALZADA» de §50; el último tramo sale con valor.
  3. **Coronación** (Transversales) = **anchura de toda la polilínea de proyecto**, repartida entre «Terraplén» y «Desmonte» por la comparación de la **rasante** con el terreno (PK 0: 10,031 y 17,550, con el cruce en x = 27,636). **Taludes:** su anchura en planta (PK 0: 2,5787 de desmonte y 0,2128 de terraplén). **Cuneta:** 1,8079 en planta y 2,3149 desarrollada. **Longitudes** = superficie en planta / distancia.
  4. **Sin talud asignado** a un lado, «Transversales» cuenta la cara lateral del firme (1,005) como «Terraplén» a la derecha y como «Desmonte» a la izquierda aunque el terreno esté por encima; «Taludes» solo cuenta taludes reales.
  5. **Listado de Áreas:** Sup. Ocupación y As. Terraplén son del tramo entre el PK anterior y el actual (PK 0 vale 0): ocupación = anchura desarrollada de la sección × distancia; asiento = anchura de la base del terraplén × distancia; todo el desmonte sale como «Roca» si no hay geología; T. Vegetal = 0 si no hay tierra vegetal. Totales: ocupación 14 543,255, asiento 3 273,369.
- **[APP §53, deducido el 27/11/2026]** Las **áreas de terraplén y desmonte por PK** del listado son las áreas entre el terreno y la **subrasante** multiplicadas por **0,9 (terraplén) y 1,1 (desmonte)**: PK 10: 13,996 × 1,1 = 15,396 (listado 15,344) y 4,516 × 0,9 = 4,064 (4,065); sobre los 115 PK la diferencia máxima es 0,5 m² en desmonte y 0,3 en terraplén (más en los PK sin talud asignado). Los mismos 0,9 explican el volumen de firme de §50 (13,2504 ≈ 0,9 × 14,724).
- **[REF Manual de Referencia, «Listado de Áreas», «Mediciones de Plataformas/Transversales/Taludes»]** definen los listados y columnas; **«Mediciones de Plataforma»** admite elegir los vectores y planta o alzado; **geología:** los espesores de tierra, tránsito y roca de la sección tipo reparten el desmonte; **ocupación:** ancho de la sección desarrollada × diferencia de PK.
- **[CÓDIGO] Ya existe:** `SectionSolver` (sección de proyecto por PK con códigos de punto y avisos), `SectionProject.SolveAll`, `PavementSegment.Pks` (PK de 5 m + singulares), `PavementMediciones` (dos filas por PK, totales), `CrossVolumeSection` (superficies entre dos perfiles), `ListingTable/ListingCsv/ListingText`, `SegmentFiles.Load` (`.ITSEG`).
- **[NO EXISTE]** Cuneta, geología (tierra/tránsito/roca), tierra vegetal y muros en `TypicalSection`; asignación de taludes por tramo de PK (solo hay una tabla de taludes para todo el segmento y `SlopeSides`).

## Usuarios
Ingenieros de obra lineal que necesitan, por PK y en total, las superficies de ocupación, coronación, taludes, cunetas y plataformas de un vial para presupuestos y expropiaciones.

## Historias
- H1: Quiero el **listado de áreas** (tierra vegetal, terraplén, desmonte por tipo de terreno, ocupación y asiento de terraplén) por PK y con totales.
- H2: Quiero la **superficie de cada vector de la plataforma** (planta o alzado) por PK.
- H3: Quiero las **superficies o longitudes** de coronación, taludes, muros y cunetas del vial terminado, por la capa de firme que elija.
- H4: Quiero las superficies o longitudes de los **taludes** de desmonte (por tipo de terreno) y terraplén, por lado.
- H5: Quiero **definir en la sección tipo** la cuneta, la geología y la tierra vegetal que esos listados necesitan.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Areas/`, sin CAD)
- RF-1: EL SISTEMA construirá, para cada PK de un segmento, el **perfil de proyecto** con sus tramos clasificados (vector de plataforma por tipo y lado, cara de firme, cuneta, talud de desmonte, talud de terraplén, muro) a partir de `SectionSolver`, para la **capa de firme elegida** (rasante, capas intermedias o subrasante) [APP §53, regla 3].
- RF-2: LA SECCIÓN tipo admitirá, además de lo actual, **cuneta por lado** (polilínea de desplazamientos dx/dy desde el borde), **geología** (espesores de tierra y tránsito; el resto roca), **espesor de tierra vegetal** y **muro** (solo como dato: longitud y altura, sin geometría de cálculo; **reserva**), con líneas opcionales nuevas del `.ITSEC` (un `.ITSEC` anterior se lee igual y sale idéntico) [REF; APP §53 para la cuneta].
- RF-3: **Valor de tramo.** Toda medición por PK será la del perfil del PK × la distancia al PK siguiente, con una fila de tramo y otra de acumulado y los totales; el último PK no genera tramo [APP §53, regla 1].
- RF-4: **Listado de Áreas.** Por PK: tierra vegetal, terraplén, desmonte (tierra, tránsito, roca), superficie de ocupación y asiento de terraplén; la ocupación y el asiento son del tramo desde el PK anterior (el primero vale 0); totales de ocupación y asiento [APP §53, regla 5; REF].
- RF-5: LAS ÁREAS de terraplén y desmonte por PK serán el área entre el terreno y la **subrasante** del perfil de proyecto, multiplicada por los **factores de terraplén y de desmonte** (configurables; en el listado de Ejemplo10 cuadran con **0,9 y 1,1**: diferencia ≤ 0,003 en la mayoría de los 115 PK y ≤ 0,5 m² en los PK con lados sin talud; ese residuo se estudiará en el plan y se declarará) [APP §53].
- RF-6: EL DESMONTE se repartirá en tierra, tránsito y roca por los espesores de la geología (hacia abajo desde el terreno); sin geología, todo roca; la tierra vegetal será el espesor × la anchura desbrozada [REF; APP §53, regla 5; **reserva:** sin oráculo con geología].
- RF-7: **Mediciones de Plataforma.** Por PK y por vector elegido (de los vectores de la plataforma de cada lado), anchura en planta o desarrollada (alzado) × distancia, con totales por vector [APP §53, regla 2; REF].
- RF-8: **Mediciones de Transversales.** Superficies (en planta o desarrolladas) o longitudes de: coronación de terraplén y de desmonte, taludes de terraplén y de desmonte, muro izquierdo y derecho y cuneta izquierda y derecha, más la longitud de cuneta y de muro en planta por lado; la coronación es la anchura de toda la polilínea de proyecto repartida por rasante frente a terreno; con talud sin asignar, la cara del firme cuenta como terraplén a la derecha y como desmonte a la izquierda [APP §53, reglas 3 y 4].
- RF-9: **Mediciones de Taludes.** Superficies (en planta o desarrolladas) o longitudes de taludes de terraplén izquierdo y derecho y de desmonte izquierdo y derecho, y el desmonte por tierra, tránsito y roca; solo cuentan taludes reales [APP §53, regla 4; REF].
- RF-10: Las **longitudes** serán la superficie en planta del tramo dividida por su distancia [APP §53, regla 3].
- RF-11: LA SALIDA será una tabla con el formato de tcpMDT (dos filas por PK donde corresponda y pie de totales) en `ListingTable`, texto y CSV [APP §53].
### CAD (`src/IMTerra`)
- RF-12: Comandos **`ITAREAS`** (Listado de Áreas), **`ITMEDPLATAFORMA`**, **`ITMEDTRANSVERSALES`** y **`ITMEDTALUDES`**: cuadro de opciones con vista previa (segmento `.ITSEG`, PK inicial y final, intervalo y singulares; planta o alzado, superficies o longitudes, capa de firme, vectores a listar), listado en ventana, tabla del dibujo y CSV, con aviso de los PK sin terreno o sin talud asignado.
- RF-13: EL CUADRO de la sección tipo permitirá definir **cuneta, geología y tierra vegetal** (RF-2).
- RF-14: Panel «Segmentos» (+4 botones), `ITAYUDA`, README, `MenuTests` y sonda `ITPRUEBAAREAS`.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; sin dependencias nuevas; formatos de fichero sin cambios salvo las líneas opcionales del `.ITSEC` (RF-2).
- RNF-2: 10 000 PK de un segmento en ≤ 5 s.

## Casos límite
PK fuera del eje o de la rasante; segmento sin sección, sin rasante o sin transversales del terreno (se avisa y no hay áreas, solo plataforma); terreno que no cubre la sección; perfil sin talud asignado a un lado; sección sin cuneta, sin geología o sin tierra vegetal; vector con pendiente (alzado distinto de planta); último PK; intervalo vacío o invertido; segmento sin capas de firme (solo rasante).

## Fuera de alcance
«Mediciones de Firmes» (032b2); asignación de taludes, cunetas o geología **por tramo de PK** (el modelo es uno para todo el segmento); geometría de muros y estructuras; refuerzos; cuneta de salvaguarda; Excel (CSV y texto bastan); lectura de las secciones binarias de tcpMDT.

## Criterios de finalización
1. **Oráculos de `areas_038`** con los perfiles del volcado: plataforma (planta y alzado) a 1 mm, ocupación y asiento a 3 mm por tramo, coronación (terraplén y desmonte), taludes, cuneta, longitudes y los totales de «Transversales» y «Taludes» a 0,02 m²; áreas de terraplén y desmonte con la tolerancia que fije el plan y **la diferencia declarada** si no se reproduce.
2. **Propiedades:** suma de tramos = acumulado; planta ≤ desarrollada; longitudes × distancia = superficies en planta; desmonte = tierra + tránsito + roca; ocupación ≥ coronación en planta menos diferencias declaradas.
3. **Sin oráculo:** geología, tierra vegetal, arcén y mediana, muro y alzado con pendiente, con secciones construidas de resultado analítico.
4. **BricsCAD V25:** sonda `ITPRUEBAAREAS` con los cuatro listados; AutoCAD sin probar.

## Decisiones propuestas (a confirmar con Samuel)
- **D-1 (alcance, 26/11/2026, de Samuel):** los cuatro listados a la vez; se amplía la sección tipo.
- **D-2 (oráculo, 26/11/2026, de Samuel):** se observó antes la sección real de `firme.SEG` (§53).
- **D-3 (reglas de tcpMDT dudosas):** se **replica** la cara de firme como terraplén (derecha) o desmonte (izquierda) con talud sin asignar y se declara; alternativa descartada: clasificar por terreno (no reproduce el listado).
- **D-4 (muros):** solo dato (longitud y altura), columnas a 0 sin muro; sin geometría.
- **D-5 (asignación por tramo):** no se modela; las pruebas con el oráculo de Ejemplo10 usan los perfiles del volcado, no el solver.

## Dudas abiertas
1. **Factores 1,1 y 0,9** (RF-5): ¿de dónde salen en tcpMDT (configuración de volúmenes, sección tipo)? Se hacen configurables con esos valores por defecto en las pruebas contra el oráculo; el residuo de los PK sin talud asignado queda por explicar.
2. **Geología y tierra vegetal:** sin observar en tcpMDT (Ejemplo10 no las tiene); se implementan por el manual y casos construidos.
3. **Muros y arcenes:** sin oráculo; `Solera.SEG` no abre la ventana de listados.
4. **«Alzado» con pendiente:** en Ejemplo10 es igual a planta; el desarrollo con pendiente es el cálculo geométrico natural, sin oráculo.

