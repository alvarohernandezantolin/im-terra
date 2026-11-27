# Spec interna 039 — Cubicación por segmento: Listado de Cubicación y Listado de Volúmenes

**Estado:** Hecha con reservas (27/11/2026) · **Fase:** E2 · **Depende de:** 038 (`AreasSegment`, `AreaMeasure`, `ProjectProfile`, `AreasTables`), 036 (métodos de volumen), 032a (`.ITSEG`), 009/016 (`ListingTable`) · **Estimación:** M (3-5 días)

## Contexto y objetivo
tcpMDT cubica un vial definido como segmento con dos comandos de «Mediciones ▸ Volúmenes»: **Listado de Cubicación** (superficies por PK y volúmenes acumulados) y **Listado de Volúmenes** (volumen de cada tramo). IM-Terra ya tiene las áreas de desmonte, terraplén y tierra vegetal de cada PK de un segmento (038) y los métodos de volumen (036); esta spec los une en dos comandos sobre un `.ITSEG`. El Paso 0 (`Funciones_probadas.md` §54, `_pruebas\cubica_039`) da oráculos de los dos listados en Ejemplo10, **y explica de dónde salen los factores 1,1 y 0,9**: son los valores por defecto del propio cuadro de cubicación.

## Lo observado y lo que se sabe
- **[APP §54]** **Listado de Cubicación**, columnas `P.K., Sup.Des., Sup.Ter., Sup.Veg., Vol.Des., Vol.Ter., Vol.Veg.`, una fila por PK; **las superficies son las del Listado de Áreas con los factores aplicados** (PK 0: 29,508) y **los volúmenes son los acumulados**; pie con Volumen Desmonte 27 624,477, Terraplén 2 089,823, Tierra Vegetal, Neto 25 534,654 y Superficie de Desbroce.
- **[APP §54]** **Áreas medias** `L·(S1+S2)/2` y **prismatoide** `L/3·(S1+S2+√(S1·S2))` entre dos PK (comprobados a mano: 139,924 y 139,855 en el PK 5); totales con prismatoide 27 573,478 / 2 062,363 / neto 25 511,115.
- **[APP §54]** **Tipo «Acumulado»**: añade entre dos PK una fila sin PK con el volumen del tramo. **«Cubicación por Lados»**: superficies y volúmenes separados a izquierda y derecha **del eje** y pie Izquierda / Derecha / Total (desmonte 21 028,867 + 6 595,610).
- **[APP §54]** **Listado de Volúmenes**: `PK, Terraplén, Desmonte, T.Vegetal, Veg.Des, Veg.Ter, Cajeo` con el volumen **del tramo** que acaba en cada PK, y pie con totales.
- **[APP §54, cuadro]** Parámetros: superficie mínima 0,2, decimales 3, volúmenes acumulados de partida (desmonte, terraplén, tierra vegetal), factores (1,1 y 0,9), método, corrección por curvatura y cuneta de salvaguarda.
- **[REF Mediciones_volumenes.md, «Listado de Cubicación», «Listado de Volúmenes»]** columnas y botones (Dibujar, Excel, Presupuestos, Consumos); «Superficie mínima» evita errores de redondeo; tierra vegetal en desmonte y en terraplén y cajeo son columnas de `listvol`.
- **[CÓDIGO]** `AreasSegment.Build` (perfiles por PK), `AreaMeasure` (factores, superficie mínima, geología, tierra vegetal), `PavementSegment.Pks`, `CrossVolumeCalc` (036), `ListingTable/ListingCsv/ListingText`, `ListingCommands.Deliver`.

## Usuarios
Ingenieros de obra lineal que cubican un vial a partir de su segmento y necesitan el listado por PK y los totales de desmonte, terraplén y tierra vegetal.

## Historias
- H1: Quiero el **listado de cubicación** del segmento con las superficies por PK y los volúmenes acumulados.
- H2: Quiero elegir **áreas medias o prismatoide**, los **factores**, los **volúmenes de partida** y el intervalo de PK.
- H3: Quiero verlo **por lados** (izquierda y derecha del eje) y con el **volumen de cada tramo**.
- H4: Quiero el **listado de volúmenes** por tramo con los totales.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Cubication/`, sin CAD)
- RF-1: EL SISTEMA obtendrá, para cada PK de un segmento, las superficies de **desmonte, terraplén y tierra vegetal** con los factores y la superficie mínima, a partir de los perfiles de proyecto de la 038 [APP §54; CÓDIGO].
- RF-2: EL VOLUMEN de cada tramo entre dos PK será, por columna, **áreas medias** (`L·(S1+S2)/2`) o **prismatoide** (`L/3·(S1+S2+√(S1·S2))`), con L la diferencia de los PK redondeados al milímetro; el volumen **acumulado** parte de los volúmenes de partida dados (0 por defecto) [APP §54].
- RF-3: **Listado de Cubicación**: una fila por PK con las superficies y los volúmenes acumulados; el tipo **Acumulado** añade entre cada dos PK la fila del tramo; pie con **Volumen Desmonte, Terraplén, Tierra Vegetal, Neto (desmonte − terraplén) y Superficie de Desbroce** [APP §54].
- RF-4: **Por lados**: las superficies de cada columna se separan a izquierda y derecha del eje (la parte del perfil con desplazamiento negativo y positivo) y el pie da Izquierda, Derecha y Total [APP §54].
- RF-5: **Listado de Volúmenes**: una fila por PK, salvo el primero, con el volumen del tramo que acaba en él (Terraplén, Desmonte, T.Vegetal, Veg.Des, Veg.Ter, Cajeo) y pie con los totales [APP §54]. **Tierra vegetal por el manual, sin oráculo (D-4):** T.Vegetal = espesor × anchura en planta de la huella del perfil; Veg.Des = la parte bajo el desmonte (anchura − base del terraplén) y Veg.Ter = la parte bajo el terraplén (base del terraplén); **Superficie de Desbroce** = anchura en planta de la huella × distancia (como la ocupación de la 038), con su «- Desmonte» y «- Terraplén»; **Cajeo = 0** (no hay cajeo en la sección tipo).
- RF-6: EL INTERVALO de PK, el intervalo entre PK y los singulares seguirán las reglas de `ITFIRMEMEDICIONES` y `ITAREAS`; un PK inicial o final intermedio recorta la lista.
- RF-7: Las salidas serán `ListingTable` (ventana o tabla), texto con el formato de tcpMDT y CSV, como en la 038.
### CAD (`src/IMTerra`)
- RF-8: Comandos **`ITSEGCUBICAR`** (Listado de Cubicación) e **`ITSEGVOLUMENES`** (Listado de Volúmenes): cuadro de opciones con vista previa (segmento `.ITSEG`, PK inicial y final, intervalo y singulares, método, factores de desmonte y terraplén, superficie mínima, volúmenes de partida, por lados, tipo normal o acumulado, decimales y fichero de salida), listado en ventana, tabla del dibujo y CSV, con el resumen de totales en la línea de comandos y los avisos del terreno.
- RF-9: Panel «Segmentos» (+2 botones), `ITAYUDA`, README, `MenuTests` y sonda `ITPRUEBACUBICA`.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; sin dependencias nuevas ni cambios de formato de fichero.
- RNF-2: 10 000 PK en ≤ 5 s.

## Casos límite
Segmento sin transversales del terreno, sin sección o sin rasante (mismos mensajes que la 038); PK inicial mayor que el final; un solo PK (sin tramos); superficies mínimas mayores que todas las áreas; factores 0; método prismatoide con una superficie 0 (la raíz vale 0); volúmenes de partida negativos; tierra vegetal sin espesor definido.

## Fuera de alcance (a confirmar)
**Corrección por curvatura** (la 036 solo logró una aproximación de Pappus; sin oráculo en segmento), **cuneta de salvaguarda**, botones **Dibujar**, **Presupuestos** y **Consumos** (el último necesita unidades de obra en taludes, que IM-Terra no modela), varios segmentos a la vez con resumen y *Detalles*, Excel (CSV y texto bastan) y **cajeo** (no hay cajeo en la sección tipo).

## Criterios de finalización
1. **Oráculos de `cubica_039`** con los perfiles del volcado de la 038 (los 115 PK; el perfil del PK final se repite): superficies a 0,003 m²; volúmenes por tramo y acumulados con áreas medias y prismatoide a 0,02 m³ (más el redondeo de los PK); los cuatro pies de totales a 0,5 m³; por lados, izquierda y derecha a 0,01 m² y la suma igual al total; Listado de Volúmenes por tramo.
2. **Propiedades:** suma de tramos = acumulado final; prismatoide ≤ áreas medias para áreas crecientes y decrecientes; izquierda + derecha = total; volúmenes de partida se suman.
3. **Sin oráculo:** tierra vegetal, volúmenes de partida y factores distintos de los de fábrica, con casos construidos.
4. **BricsCAD V25:** sonda `ITPRUEBACUBICA` con ambos listados; AutoCAD sin probar.

## Decisiones propuestas (a confirmar con Samuel)
- **D-1 (alcance):** Listado de Cubicación y Listado de Volúmenes con áreas medias y prismatoide, por lados, acumulado, factores y volúmenes de partida; **sin** curvatura, cuneta de salvaguarda, Dibujar, Presupuestos, Consumos ni cajeo.
- **D-2 (factores):** valores por defecto 1 y 1 (los del manual) con los de tcpMDT (1,1 y 0,9) solo en las pruebas contra el oráculo; alternativa descartada: fijarlos a 1,1/0,9 (no son valores generales).
- **D-3 (oráculo):** las superficies de la 038 sin cambios; solo se suman volúmenes.
- **D-4 (tierra vegetal, 27/11/2026, de Samuel «por el manual, declarado»):** Veg.Des, Veg.Ter y Superficie de Desbroce se calculan por perfil con la regla de RF-5 y se declaran sin oráculo. **D-1 y D-4 confirmados por Samuel el 27/11/2026.**

## Dudas abiertas
1. ~~Veg.Des, Veg.Ter y desbroce~~ Resuelta con D-4: por el manual, sin oráculo (la sección de Ejemplo10 no tiene tierra vegetal).
2. **Superficie de Desbroce:** 0 en el oráculo; la regla de RF-5 (huella × distancia) es propia.
3. **Corrección por curvatura:** si se quiere, aproximación de Pappus como en la 036.
