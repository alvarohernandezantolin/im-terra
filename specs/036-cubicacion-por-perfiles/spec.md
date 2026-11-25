# Spec interna 036 — Cubicación por perfiles: diferencia de dos `.TRA`

**Estado:** Hecha con reservas (25/11/2026) · **Fase:** E2 · **Depende de:** 034a (`TraFile`, `CrossGenerate`), 034b (`CrossDrawer`, dibujo en matriz), 020 (`EjeFile`), 009 (`ListingTable`, listados en ventana/tabla/CSV), 008 (informe de volúmenes) · **Estimación:** 5-8 días

## Contexto y objetivo
tcpMDT calcula el volumen entre dos terrenos a partir de dos `.TRA` con los mismos P.K. («Diferencia de Perfiles»): superficies de desmonte y terraplén por P.K. y volúmenes acumulados, con tierra vegetal, factores, taludes y corrección por curvatura. IM-Terra ya cubica con mallas y TIN (`ITVOLUMEN`, 008); esta spec añade el método **por perfiles**, que es el de las obras lineales (y el que se compara con el proyecto). Es núcleo de cálculo sin CAD más un comando con listado, CSV y dibujo.

## Decisiones de Samuel (25/11/2026)
1. **Alcance completo:** áreas medias y prismatoide, corrección por curvatura (con `.EJE`), taludes verticales o por talud / código de corte, prolongar extremos, tierra vegetal, superficie mínima, factores, volúmenes de partida, fronteras e intervalos de cubicación.
2. **Paso 0 en tcpMDT antes de la spec** (hecho: `Funciones_probadas.md` §47, oráculo en `_pruebas\cubicacion_036\`).
3. **Salida:** listado en ventana y tabla del dibujo, CSV/Excel y dibujo de los perfiles con el corte.

## Lo observado y lo que se sabe
- **[APP §47]** Con `topograficoInicial.TRA` y `topograficoFinal.TRA` (Ejemplo03, 98 P.K.) tcpMDT da cuatro listados (A áreas medias, B prismatoide, C prismatoide con curvatura, D áreas medias con tierra vegetal 0,3 y factores 1,1 y 0,9) y sus totales. Reglas deducidas y reproducidas en `analisis.py`: superficie por P.K. con corte vertical en el perfil más corto; **superficie mínima 0,2 aplicada a cada tramo elemental**; áreas medias `L·(S₁+S₂)/2`; prismatoide `L/3·(S₁+S₂+√(S₁S₂))`; tierra vegetal = perfil inicial rebajado antes de restar, `Sup.Veg = anchura × espesor`; factores sobre las superficies. 0 diferencias en las superficies de A y D; volúmenes con error ≤ 0,015 m³ de 18 515.
- **[APP §47, sin deducir]** La **corrección por curvatura** en curva: no se ha podido reproducir (Pappus con el centroide medido desde el eje da 1 400 m³ de diferencia en el terraplén); en recta es exacta.
- **[REF Mediciones_volumenes.md, cap. 17 pp. 530-534]** Cuadro `voltran90`: taludes verticales o desmonte/terraplén, prolongar extremos, código de corte (completa desde los extremos del 2.º transversal hasta el vértice del 1.º), espesor de tierra vegetal, superficie mínima, método, corrección por curvatura, factores, volúmenes de partida, fronteras (polilíneas en planta) e intervalos de cubicación; avisa «Existen zonas posiblemente no cubicables» si hay huecos entre P.K.; listado normal o acumulado; Dibujar y Excel.
- **[CÓDIGO]** `TraFile/TraDocument`, `CrossGenerate`, `CrossDrawer`/`CrossDrawService` (dibujo en matriz), `EjeFile/AxisQuery`, `ListingTable` (009).

## Usuarios
Ingenieros de obra lineal que comparan el terreno natural con el modificado (o el proyecto) por perfiles y necesitan el listado por P.K. y los totales de desmonte, terraplén y tierra vegetal.

## Historias
- H1: Quiero **cubicar** entre dos `.TRA` y obtener el listado por P.K. y los totales.
- H2: Quiero elegir **áreas medias o prismatoide** y aplicar tierra vegetal, factores y volúmenes de partida.
- H3: Quiero limitar el cálculo a un **intervalo de P.K.**, excluir tramos y **recortar con fronteras**.
- H4: Quiero **dibujar** los dos perfiles superpuestos con el corte y **exportar** el listado.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Volume/CrossVolume*.cs`, sin CAD)**
- RF-1: EL SISTEMA calculará por cada P.K. común las **superficies de desmonte y terraplén** entre los dos perfiles: recorte a la zona común (corte vertical en el perfil más corto), tramos entre vértices y cruces, signo por el perfil que queda encima, y **descarte de cada tramo elemental de menos de la superficie mínima** [APP §47].
- RF-2: EL SISTEMA acumulará los volúmenes por **áreas medias** (`L·(S₁+S₂)/2`) o **prismatoide** (`L/3·(S₁+S₂+√(S₁S₂))`) entre P.K. consecutivos, a partir de los volúmenes de partida dados [APP §47].
- RF-3: Con **tierra vegetal** de espesor e, EL SISTEMA rebajará el perfil inicial e antes del cálculo y dará `Sup.Veg = anchura del perfil inicial × e` y su volumen acumulado; **superficie de desbroce** = volumen vegetal / e [APP §47].
- RF-4: EL SISTEMA aplicará los **factores** de desmonte y terraplén a las superficies del listado (y con ellas a los volúmenes) [APP §47].
- RF-5: EL SISTEMA aplicará **taludes** cuando los perfiles no coinciden en anchura: verticales (por defecto) o con talud de desmonte y terraplén, **prolongando extremos** (interpolando con los dos últimos vértices) y, opcionalmente, el **código de corte** [REF cap. 17 p. 531]. **[NECESITA ACLARACIÓN: no observado en tcpMDT; ¿se hace el Paso 0 de taludes no verticales?]**
- RF-6: EL SISTEMA restringirá el cálculo a un **intervalo de P.K.**, a los **intervalos de cubicación** elegidos y a las **fronteras** (polilíneas en planta que limitan la superficie por perfil), y avisará de los **huecos** entre P.K. («zonas posiblemente no cubicables») [REF cap. 17 pp. 531-534].
- RF-7: EL SISTEMA aplicará la **corrección por curvatura** con un `.EJE` mediante la **fórmula clásica de Pappus** (volumen de cada intervalo × (1 − e/R), con e la excentricidad del centroide del área respecto del eje y R el radio del eje; sin corrección en recta) y lo **declarará como aproximación**: no reproduce la corrección de tcpMDT en curva (decisión de Samuel, 25/11/2026) [APP §47: en recta es exacta; en curva no se dedujo la fórmula].
- RF-8: EL SISTEMA producirá el **listado** (P.K., Sup.Des., Sup.Ter., Sup.Veg., Vol.Des., Vol.Ter., Vol.Veg.) normal o acumulado y los **totales** (desmonte, terraplén, tierra vegetal, neto = desmonte − terraplén, superficie de desbroce) [APP §47].
**CAD (`src/IMTerra`)**
- RF-9: Comando `ITTRAVOLUMEN`: cuadro de opciones con vista previa (dos `.TRA`, método, intervalo, taludes, tierra vegetal, superficie mínima, factores, volúmenes de partida, fronteras, eje y curvatura); listado en ventana, tabla del dibujo y **CSV**; informe de los totales [REF cap. 17].
- RF-10: «Dibujar»: con la 034b, dibujar en matriz los perfiles inicial y final superpuestos con el área de desmonte y de terraplén rellenas y los valores por P.K.
- RF-11: Panel de cinta, `ITAYUDA`, README y vista previa del cuadro (`AGENTS.md`).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; AutoCAD y BricsCAD con la misma fuente.
- RNF-2: 200 P.K. de 50 vértices en ≤ 0,5 s.

## Casos límite
P.K. no comunes (solo se calculan los comunes y se avisa); perfiles sin zona común; perfiles de un vértice; P.K. repetidos; perfiles con vértices a la misma distancia (cota doble); superficie mínima 0 o mayor que todas las superficies; tierra vegetal mayor que el desnivel; factores 0; intervalo vacío o invertido; ejes sin curvas; un solo P.K.

## Fuera de alcance
Cubicación por celdas (008), volumen por parcelas y acopios, cubicación por segmento con secciones tipo y cunetas de salvaguarda, perfiles esviados `.TRE`.

## Criterios de finalización
1. Con Ejemplo03, los listados A y D coinciden con los de tcpMDT en las superficies (≤ 0,003 m²) y los volúmenes (≤ 0,02 m³); B, con el prismatoide (≤ 0,003); los totales de los cuatro (A–D) coinciden.
2. Con curvatura, el resultado en recta es el de sin curvatura; en curva es el de Pappus y la diferencia con el listado C de tcpMDT (terraplén 17318,589; desmonte 1094,251) se declara en la validación.
3. Casos construidos para taludes, fronteras e intervalos; compila en AutoCAD (no probado) y en BricsCAD V25 (Completa y Mínima); sonda `ITPRUEBATRAVOL` en V25; `CoreTests` sin más fallos que los 6 conocidos.

## Dudas abiertas
- RF-5 (taludes no verticales): sin observar en tcpMDT; se implementa por el manual y casos construidos salvo que se pida el Paso 0.
- RF-7 resuelta: Pappus aproximado.
- Por qué los totales de tcpMDT difieren hasta 0,03 m³ del último valor acumulado del listado (en D: 1021,161 y 1021,191).
- Formato exacto del botón «Excel» (el DCL solo trae Imprimir, Dibujar y Grabar) y del «Grabar…».
