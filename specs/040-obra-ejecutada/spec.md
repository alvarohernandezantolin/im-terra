# Spec interna 040 — Obra ejecutada: Listado de Obra Ejecutada de un segmento frente a un `.TRA` del estado actual

**Estado:** Hecha con reservas (27/11/2026; aprobada por Samuel el 27/11/2026; validación en `VALIDACION_040.md`) · **Fase:** E2 · **Depende de:** 038 (`AreasSegment`, `AreaMeasure`, `ProjectProfile`), 039 (`CubicationCalc`, volumen por tramos), 034 (`TraFile`), 032a (`.ITSEG`), 009/016 (`ListingTable`) · **Estimación:** M (3-5 días)

## Contexto y objetivo
Durante la obra se compara el terreno realmente excavado o rellenado con el teórico del proyecto. El comando **Obra Ejecutada** de tcpMDT (`mdt25_transver_obraejec`) toma un segmento y un `.TRA` del estado actual del terreno y da, por PK, la superficie (o el volumen) de desmonte y terraplén **ejecutada y por ejecutar** con su porcentaje, y los totales. IM-Terra ya tiene el perfil de proyecto y las áreas contra el terreno por PK (038) y los volúmenes por tramos (039); esta spec añade la comparación con un tercer terreno, el actual. El Paso 0 (`Funciones_probadas.md` §55, `_pruebas\obra_040`) da cinco listados de Ejemplo10 con estados del 0, 25, 50 y 100 % (el 100 % es el terreno modificado que genera tcpMDT).

## Lo observado y lo que se sabe
- **[APP §55]** Flujo: segmento → `.TRA` del estado actual → cuadro con PK inicial y final y **tipo de listado (superficies o volúmenes)** → capa de firme → listado. Columnas `P.K., Porcent (%), Total, Ejecutada, Falta Ej.` para desmonte y otras tres para terraplén; pie con ejecutado, por ejecutar y porcentaje de desmonte, terraplén y total.
- **[APP §55]** **Total** de cada PK = área entre el terreno y la polilínea de la **capa elegida** con los factores (1,1 y 0,9) y la superficie mínima de la 038 (PK 0: 17,675 y 3,694). **Porcent = (ejecutada desmonte + ejecutada terraplén) / (total desmonte + total terraplén)** del PK.
- **[APP §55]** **0 %** (terreno original): todo por ejecutar. **100 %** (terreno modificado de tcpMDT): 100,00 en todos los PK, totales 5 020,783 de desmonte y 954,677 de terraplén. **25 %** y **50 %**: 26,36 y 52,94 % de desmonte, 24,05 y 49,51 % de terraplén; por PK casi lineal, con desviaciones donde el desmonte es delgado.
- **[APP §55]** **Listado de Volúmenes:** el valor de cada fila es el volumen del tramo que **empieza** en el PK por **áreas medias** de las superficies Ejecutada y Falta; la columna «Total» sale a 0.
- **[APP §55] Anomalías de tcpMDT:** el desmonte del **PK 0** y el **último PK** salen ejecutados al 100 % con estados parciales; filas de desmonte o terraplén de menos de ~0,25 m² salen al 0 %. **Se replican y se declaran** (D-2).
- **[REF Manual de Referencia, «Obra Ejecutada»]** Mismas columnas que la Certificación Rápida: P.K., cota teórica, cota actual, ejecutada y falta, en superficie o volumen, con totales y porcentaje de levantamiento.
- **[CÓDIGO]** `AreasSegment.Build` (perfiles y terreno por PK), `AreaMeasure` (áreas con factores y superficie mínima), `TraFile/TraDocument`, `AreasSegment.TerrainAt`, `CubicationCalc.Volume`, `ListingTable/ListingCsv/ListingText`.

## Usuarios
Directores y topógrafos de obra que miden el avance de una explanación comparando el terreno actual (de un levantamiento) con el proyecto.

## Historias
- H1: Quiero saber, por PK, qué parte del desmonte y del terraplén del proyecto está **ejecutada** y cuánta **falta**, con su porcentaje.
- H2: Quiero los **totales** de obra ejecutada y por ejecutar de desmonte, terraplén y conjunto.
- H3: Quiero elegirlo en **superficies o en volúmenes**, para una **capa** de la sección (rasante o subrasante) y un intervalo de PK.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Execution/`, sin CAD)
- RF-1: EL SISTEMA obtendrá, para cada PK de un segmento, la superficie **total** de desmonte y de terraplén entre el terreno original y la polilínea de proyecto de la **capa elegida** (rasante o subrasante), con los factores y la superficie mínima de la 038 [APP §55].
- RF-2: EL SISTEMA obtendrá, con el `.TRA` del estado actual (que se interpola entre PK como en la 038), la superficie **ejecutada** de desmonte y de terraplén y la que **falta** (total − ejecutada) por PK [APP §55; **[NECESITA ACLARACIÓN]** regla exacta: se deduce en el plan con los cinco listados]. Con el terreno original todo falta; con el proyecto todo está ejecutado.
- RF-3: EL PORCENTAJE de cada PK será la suma de lo ejecutado de desmonte y terraplén entre la suma de los totales; los totales darán ejecutado, por ejecutar y porcentaje de desmonte, de terraplén y total [APP §55].
- RF-4: **Listado de superficies**: una fila por PK con las seis columnas (las de un tipo ausente no se listan) y el pie de totales; **listado de volúmenes**: cada fila es el volumen del tramo que empieza en el PK por áreas medias de las superficies ejecutada y por ejecutar, con la columna «Total» a 0 como tcpMDT [APP §55].
- RF-5: **Anomalías heredadas (D-2):** el desmonte del primer PK y todo el último PK salen ejecutados al 100 % con estados parciales, y las filas de menos de la superficie mínima salen al 0 % [APP §55].
- RF-6: LA SALIDA será `ListingTable`, texto con el formato de tcpMDT (cabecera «Obra Ejecutada - Listado de Superficies / Volúmenes», pie «TOTALES / Volumen») y CSV.
### CAD (`src/IMTerra`)
- RF-7: Comando **`ITOBRAEJECUTADA`**: cuadro de opciones con vista previa (segmento `.ITSEG`, `.TRA` del estado actual, PK inicial y final, intervalo y singulares, tipo superficies o volúmenes, capa rasante o subrasante, factores, superficie mínima, decimales y fichero de salida), listado en ventana, tabla y CSV, resumen de totales y avisos (PK sin transversal actual, terreno sin cubrir).
- RF-8: Panel «Segmentos» (+1 botón), `ITAYUDA`, README, `MenuTests` y sonda `ITPRUEBAOBRA`.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; sin dependencias nuevas ni cambios de formato de fichero.
- RNF-2: 10 000 PK en ≤ 5 s.

## Casos límite
`.TRA` actual sin transversal en un PK (se interpola o se avisa como en la 038); `.TRA` que no cubre el intervalo; estado actual por debajo del proyecto en desmonte o por encima en terraplén (obra ejecutada de más: no suma, el exceso se avisa); perfil sin desmonte o sin terraplén; total 0 (porcentaje 0, no división por cero); intervalo vacío o invertido; segmento sin terreno, sin sección o sin rasante.

## Fuera de alcance
**Certificación Rápida** (fichero de puntos medidos; spec aparte, D-1), «Visualizar Transversales», dibujo del estado actual frente al teórico, columnas de cota teórica y cota actual, capas intermedias de firme distintas de rasante y subrasante, exceso ejecutado («Dentro/Exceso» de «Ejecución de Obra por Transversales»).

## Criterios de finalización
1. **Oráculos de `obra_040`** con los perfiles del volcado de la 038 (los 115 PK) y los `.TRA` de los estados (`firme.TRA`, `mod_tierra.TRA`, `estado25.TRA`, `estado50.TRA`): totales por PK a 0,003 m² (los iguales en todos los estados); **0 % y 100 % idénticos** a los de tcpMDT (ejecutada, falta y porcentaje); 25 y 50 %: el porcentaje de cada PK a ≤ 5 puntos y los totales a ≤ 1 punto, **tolerancias que el plan estrechará** al deducir la regla; listado de volúmenes por áreas medias (PK 0: 62,939 y 19,634).
2. **Propiedades:** ejecutada + falta = total; porcentaje entre 0 y 100; 0 % y 100 % exactos; ejecutada monótona al avanzar el estado.
3. **Sin oráculo:** subrasante, exceso ejecutado y `.TRA` con otros PK, con casos construidos.
4. **BricsCAD V25:** sonda `ITPRUEBAOBRA` con los dos tipos de listado; AutoCAD sin probar.

## Decisiones (confirmadas por Samuel el 27/11/2026)
- **D-1 (alcance):** solo Obra Ejecutada (con un `.TRA` de estado actual); la **Certificación Rápida** queda para otra spec.
- **D-2 (anomalías):** se **replican y se declaran** (desmonte del primer PK y último PK al 100 %).
- **D-3 (factores):** por defecto 1 y 1 (los del manual) con 1,1 y 0,9 en las pruebas contra el oráculo, como en la 038 y la 039.

## Dudas abiertas
1. **Regla de la superficie ejecutada** (RF-2): sin deducir; se estudia en el plan con los cinco listados (`firme.TRA` y `mod_tierra.TRA` de Ejemplo10 dan los extremos).
2. **Causa de las anomalías** del PK 0 y del último PK: se reproducen sin entenderlas.
3. **«Total» a 0 en el listado de volúmenes:** parece un fallo de tcpMDT; se replica.
