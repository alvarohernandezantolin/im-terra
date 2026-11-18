# Spec 007 — Plataformas y taludes (Fase E2)

**Estado:** Borrador · **Fase:** E2 · **Depende de:** 006 · **Estimación:** 15-25 días

## Contexto y objetivo
Sobre un eje con rasante, generar la plataforma (calzada, cunetas) y los taludes de desmonte y terraplén que la unen con el terreno, para obtener la superficie de proyecto.

## Usuarios / actores
Ingenieros de diseño de pistas, accesos y plataformas mineras.

## Historias de usuario
- H1: Como ingeniero quiero definir una sección tipo (ancho, bombeo, cunetas) y aplicarla a lo largo del eje.
- H2: Como ingeniero quiero taludes con pendiente según la altura de desmonte o terraplén y ver dónde cortan el terreno.
- H3: Como ingeniero quiero la superficie de proyecto para compararla con el terreno.

## Requisitos funcionales
- RF-1: CUANDO se defina una sección tipo, EL SISTEMA la aplicará en cada transversal del eje a la cota de rasante.
- RF-2: EL SISTEMA calculará en cada transversal el talud (desmonte o terraplén) con la pendiente de la tabla elegida hasta cortar el terreno.
- RF-3: SI el talud no corta el terreno dentro de la distancia máxima, ENTONCES EL SISTEMA lo señalará sin interrumpir el cálculo.
- RF-4: EL SISTEMA dibujará en planta las líneas de coronación, pie de talud y bordes de plataforma.
- RF-5: EL SISTEMA dibujará las secciones transversales con terreno, plataforma y taludes.
- RF-6: EL SISTEMA generará la superficie de proyecto como superficie triangulada.

## Requisitos no funcionales
Núcleo sin CAD; transversales a intervalo configurable de hasta 1 m.

## Casos límite
Curvas cerradas con cruce de taludes; transiciones desmonte-terraplén; cunetas que cortan el terreno.

## Fuera de alcance
Muros, escolleras, drenaje transversal, explanaciones fuera de un eje (plataformas por contorno).

## Criterios de finalización
Casos sintéticos (plano inclinado, ladera, cono) en `CoreTests` con resultado analítico; revisión de un caso real.

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿se necesitan también plataformas definidas por contorno (sin eje)?]
- [NECESITA ACLARACIÓN: ¿tabla de taludes de referencia del gabinete (alturas y pendientes)?]
