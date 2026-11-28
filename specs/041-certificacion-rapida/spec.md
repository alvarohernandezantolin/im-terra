# Spec interna 041 — Certificación Rápida: obra ejecutada de un segmento a partir de puntos medidos sobre la plataforma

**Estado:** Hecha con reservas (28/11/2026; aprobada por Samuel el 28/11/2026; validación en `VALIDACION_041.md`) · **Fase:** E2 · **Depende de:** 040 (`ExecutedMeasure`, `ExecutedTables`, `ExecutedListing`), 038 (`AreasSegment`, `ProjectProfile`), 034 (`TraFile`), 032a (`.ITSEG`), 001 (ficheros de puntos), 009/016 (`ListingTable`) · **Estimación:** M (3-4 días)

## Contexto y objetivo
Durante la obra, la forma más rápida de saber cuánto se ha ejecutado es medir con GPS o estación unos puntos a lo largo de la plataforma (sobre el eje) y compararlos con la rasante de proyecto. El comando **Certificación Rápida** de tcpMDT (`mdt25_transver_cubrap`) toma un segmento y un fichero `.PUN` de esos puntos, estima por PK la cota a la que está la plataforma y da el porcentaje y la superficie (o el volumen) de desmonte y terraplén **ejecutada y por ejecutar**. La spec 040 ya mide la obra ejecutada contra un segundo `.TRA`; esta añade el paso que construye el estado actual **desde los puntos**. El Paso 0 (`Funciones_probadas.md` §56, `_pruebas\cert_041`) da listados de Ejemplo10 con puntos sacados del estado del 50 % de la 040.

## Lo observado y lo que se sabe
- **[APP §56]** Flujo: segmento → capa de firme → cuadro con **PK inicial y final, fichero de puntos `.PUN` (`num x y z`), tipo de listado (superficies o volúmenes) y fichero `.TRA` de salida** (el estado estimado) → listado «Cubicación Rápida - Listado de Superficies» (pregunta al final si se dibujan los perfiles transversales).
- **[APP §56]** La entrada son puntos **sobre el eje**: cada punto se proyecta sobre el eje y **Z.Medida de cada PK es la interpolación de la cota de los puntos a lo largo del eje** (369,125 en el PK 100 frente a 369,124 del punto). Los PK del listado son los del intervalo del segmento **más los singulares del eje**, no los de los puntos. **Z.Teórica es la cota de la capa elegida en el eje.**
- **[APP §56]** Columnas `P.K., Z.Teorica, Z.Medida, Porcent (%)` y `Ejecutada, Falta Ej.` de desmonte y de terraplén; pie con el mismo formato que Obra Ejecutada. **Ejecutada + Falta = Total** de Obra Ejecutada (con los factores 1,1 y 0,9) y **Porcent = (ejecutada desmonte + terraplén) / (total desmonte + terraplén)**.
- **[APP §56 + exploración propia]** Modelo que cuadra: el estado actual del PK es el perfil de proyecto con la **plataforma a Z.Medida** (cuneta y taludes como en el proyecto); se mide con la regla de la 040 (terreno original frente a ese estado, sin pasar del proyecto, en toda la anchura común, con la superficie mínima). **El desmonte ejecutado sale igual al total** con la cota medida por debajo de la teórica y el **terraplén ejecutado va sin el factor de terraplén** (el total sí lo lleva): a ±1-2 % por PK y −0,1 % en la suma; porcentaje por PK a 0,55 puntos de media (máximo 1,39).
- **[APP §56] No reproduce:** el primer PK del intervalo (3,039 de desmonte frente a 3,125), el desmonte con la cota medida **por encima** de la teórica (aparece desmonte por ejecutar de forma discontinua: 2,342 de 3,204 con solo 3 mm) y el **`.TRA` estimado** que guarda tcpMDT (deja parte de la sección igual al terreno aunque el listado cuenta el terraplén).
- **[REF Manual de Referencia, «Certificación Rápida»]** Los puntos no tienen que coincidir con PK; la «Cota teórica» es a la que se debe llegar y la «Cota» a la que está el terreno; «Visualizar Transversales» dibuja los teóricos con los del estado actual.
- **[CÓDIGO]** `ExecutedMeasure`, `ExecutedTables` y `ExecutedListing` (040), `AreasSegment.Build` (perfiles y terreno por PK), `AxisQuery.Project` (PK y desplazamiento de un punto), `TraFile`, lectores de puntos de la 001.

## Usuarios
Directores y topógrafos de obra que miden el avance de una explanación con unos pocos puntos GPS sobre la plataforma, sin levantar un transversal completo.

## Historias
- H1: Quiero dar un fichero de puntos medidos sobre la plataforma y saber, por PK, el porcentaje de obra ejecutada y lo que falta de desmonte y de terraplén.
- H2: Quiero ver por PK la cota teórica y la cota medida, y los totales de obra ejecutada y por ejecutar.
- H3: Quiero elegir superficies o volúmenes, la capa (rasante o subrasante) y un intervalo de PK, y guardar el estado estimado como `.TRA` para seguir con `ITOBRAEJECUTADA`.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Execution/`, sin CAD)
- RF-1: EL SISTEMA proyectará cada punto medido sobre el eje del segmento (PK y desplazamiento) y descartará, con aviso, los que queden a más de la **distancia máxima al eje** (D-2) o fuera del tramo de PK del segmento.
- RF-2: EL SISTEMA obtendrá la **cota medida de cada PK** del listado interpolando linealmente entre los puntos consecutivos a lo largo del eje (varios puntos al mismo PK se promedian, D-2) y la **cota teórica** como la cota de la capa elegida en el eje; un PK fuera del rango de los puntos se omite con aviso (no se extrapola).
- RF-3: EL SISTEMA construirá, para cada PK, el **estado estimado** como el perfil de proyecto de la capa elegida con la plataforma a la cota medida [APP §56, D-3] y obtendrá con él la superficie **total** (la de la 040), la **ejecutada** y la que **falta**, de desmonte y de terraplén; **la ejecutada de terraplén no lleva el factor de terraplén** y falta = total − ejecutada [APP §56].
- RF-4: EL PORCENTAJE de cada PK será (ejecutada de desmonte + de terraplén) / (total de ambos) y los totales darán ejecutado, por ejecutar y porcentaje de desmonte, de terraplén y total, como en la 040.
- RF-5: **Listado de superficies** con las columnas `P.K., Z.Teorica, Z.Medida, Porcent (%)` y ejecutada y falta de desmonte y de terraplén (las de un tipo ausente en blanco) y el pie de totales; **listado de volúmenes** con el volumen de cada tramo por áreas medias de las superficies ejecutada y por ejecutar, como en la 040 (sin oráculo, D-5).
- RF-6: EL SISTEMA podrá escribir el **estado estimado como `.TRA`** (los perfiles del estado de RF-3 con el terreno fuera del proyecto), pensado para encadenar con la 040; **no es el `.TRA` de tcpMDT** (D-4).
- RF-7: LA SALIDA será `ListingTable`, texto con el formato de tcpMDT («Cubicación Rápida - Listado de Superficies / Volúmenes») y CSV.
### CAD (`src/IMTerra`)
- RF-8: Comando **`ITCERTRAPIDA`**: cuadro de opciones con vista previa (segmento `.ITSEG`, fichero de puntos, distancia máxima al eje, PK inicial y final, intervalo y singulares, capa rasante o subrasante, tipo superficies o volúmenes, factores, superficie mínima, decimales, `.TRA` de salida opcional y fichero de salida), listado en ventana, tabla y CSV, resumen de totales y avisos (puntos descartados, PK sin cota medida).
- RF-9: Panel «Segmentos» (+1 botón), `ITAYUDA`, README, `MenuTests` y sonda `ITPRUEBACERT`.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; sin dependencias nuevas ni cambios de formato de fichero.
- RNF-2: 10 000 PK con 10 000 puntos en ≤ 5 s.

## Casos límite
Fichero de puntos vacío o de un solo punto; puntos todos fuera de la banda o del eje; puntos desordenados o repetidos; varios puntos al mismo PK; PK del listado fuera del rango de los puntos; cota medida por encima de la teórica (desmonte por ejecutar, sin oráculo); perfil sin desmonte o sin terraplén; total 0 (porcentaje 0); intervalo vacío o invertido; segmento sin terreno, sin sección o sin rasante.

## Fuera de alcance
«Visualizar Transversales» y **Dibujar** los perfiles, la variante con columna **«Estaca»**, puntos fuera del eje como transversales completos (varios desplazamientos por PK), otras capas de firme que no sean rasante y subrasante, y la regla de tcpMDT para el primer PK y para la cota medida por encima de la teórica.

## Criterios de finalización
1. **Oráculos de `cert_041`** (`cert_sup_C.txt` con `ptsC_eje_e50.PUN`, segmento de Ejemplo10 con los perfiles del volcado): Z.Teórica a 0,002 y Z.Medida a 0,002 en las 24 filas; **Ejecutada + Falta igual al total de la 040** a 0,003 (salvo el primer PK, declarado); desmonte ejecutado igual al total a 0,2; terraplén ejecutado a ±3 % por PK y ±1 % en la suma; porcentaje por PK a 2 puntos; **texto con las mismas columnas y pie** que el exportado.
2. **Propiedades:** ejecutada + falta = total; porcentaje entre 0 y 100; cota medida igual a la teórica = todo ejecutado; igual al terreno en el eje = lo ejecutado de terraplén es 0.
3. **Sin oráculo:** listado de volúmenes, subrasante, cota medida por encima de la teórica y puntos fuera de banda, con casos construidos.
4. **BricsCAD V25:** sonda `ITPRUEBACERT` con los dos tipos de listado; AutoCAD sin probar.

## Decisiones (confirmadas por Samuel el 28/11/2026)
- **D-1 (alcance, confirmada el 28/11/2026):** aproximar y declarar: el modelo «plataforma a la cota medida» con residuo medido; sin Dibujar ni Estaca.
- **D-2 (entrada):** reglas propias, porque tcpMDT con varios puntos por PK toma uno sin criterio claro: se aceptan puntos a **≤ 5 m del eje** (configurable), se ordenan por PK y la cota por PK se **interpola linealmente**; varios puntos al mismo PK (a menos de 1 cm) se **promedian**; sin extrapolar fuera del primer y último punto.
- **D-3 (estado estimado):** perfil de proyecto con los vértices de la plataforma (a la cota teórica) llevados a la cota medida, sin tocar cuneta ni taludes.
- **D-4 (salida `.TRA`):** se ofrece el estado estimado propio como `.TRA` aunque no coincida con el de tcpMDT, que no reproduce su propio listado.
- **D-5 (volúmenes):** áreas medias como en la 040, sin oráculo (no observado).
- **D-6 (factores):** por defecto 1 y 1 con 1,1 y 0,9 en las pruebas contra el oráculo; **la ejecutada de terraplén no lleva el factor** (replica de tcpMDT, declarada en el listado y la ayuda).

## Dudas abiertas
1. **Primer PK del intervalo** (3,039 frente a 3,125): sin deducir.
2. **Cota medida por encima de la teórica:** sin observar con puntos sobre el eje; la regla de la 040 da un desmonte por ejecutar continuo y tcpMDT uno discontinuo.
3. **Volúmenes y «Estaca»** sin observar.
