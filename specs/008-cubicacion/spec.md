# Spec 008 — Cubicación entre superficies (Fase E3)

**Estado:** Borrador · **Fase:** E3 · **Depende de:** 001, 005 · **Estimación:** 8-12 días

## Contexto y objetivo
Calcular volúmenes de desmonte y terraplén entre dos superficies (terreno y proyecto, o dos levantamientos) para mediciones de obra y avance de explotación.

## Usuarios / actores
Ingenieros y topógrafos de mediciones.

## Historias de usuario
- H1: Como técnico quiero el volumen entre dos superficies en una zona.
- H2: Como técnico quiero ver dónde hay desmonte y dónde terraplén.
- H3: Como técnico quiero un informe que pueda adjuntar a una certificación.

## Requisitos funcionales
- RF-1: CUANDO se elijan dos superficies y una zona (polilínea cerrada o todo el solape), EL SISTEMA calculará volumen de desmonte, de terraplén y neto.
- RF-2: DONDE se elija el método de mallas, EL SISTEMA usará el paso de celda indicado; DONDE se elija el método de triángulos, usará la superficie diferencia exacta.
- RF-3: EL SISTEMA dibujará un mapa de diferencias de cota con una paleta de colores y su leyenda.
- RF-4: EL SISTEMA generará la tabla de resultados en el dibujo y/o en CSV con zona, método, volúmenes y fecha.
- RF-5: SI las superficies no se solapan en la zona, ENTONCES EL SISTEMA lo indicará y no calculará.
- RF-6: EL SISTEMA aplicará un coeficiente de esponjamiento opcional al desmonte.

## Requisitos no funcionales
Resultados reproducibles: mismo dato y misma zona dan el mismo volumen. Núcleo sin CAD.

## Casos límite
Superficies con distinta extensión; zonas con islas; diferencias de cota nulas; superficies de curvas sin MDT.

## Fuera de alcance
Cubicación por perfiles transversales de obra lineal (puede añadirse después).

## Criterios de finalización
Volúmenes de casos analíticos (prismas, cuñas) con error menor del 0,1 % en `CoreTests`; comparación con un cálculo de tcpMDT.

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿qué método usa tcpMDT en su cubicación, para cuadrar resultados (mallas o triángulos)?]
