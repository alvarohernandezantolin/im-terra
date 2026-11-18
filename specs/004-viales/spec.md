# Spec 004 — Viales: seguir pista, bordes y clasificación (Fase C)

**Estado:** Hecha (retroactiva); 1 mejora abierta · **Fase:** C · **Depende de:** 001, 002, 018 · **Estimación:** 2-4 días (mejora)

## Contexto y objetivo
Delinear pistas y caminos a partir del MDT (y de la ortofoto si existe): recorrido, eje centrado y ambos bordes, dibujados como en los planos de INGEMISUR.

## Usuarios / actores
Delineantes y topógrafos.

## Historias de usuario
- H1: Como delineante quiero marcar puntos sobre una pista y obtener su recorrido y sus dos bordes.
- H2: Como delineante quiero bordes a partir de ejes ya dibujados (míos o del IGN).
- H3: Como delineante quiero que el programa detecte pistas en una zona.

## Requisitos funcionales
- RF-1: CUANDO se marquen puntos sobre una pista, EL SISTEMA trazará el camino de mínimo coste por el MDT, recentrará el eje y dibujará los bordes por perfiles transversales (talud, escalón y, si hay ortofoto, cambio de color).
- RF-2: EL SISTEMA dibujará los bordes sólo con arcos tangentes entre sí, sin tramos rectos ni esquinas, con sobreancho en las curvas.
- RF-3: DONDE se elija un solo borde, EL SISTEMA dibujará el izquierdo, el derecho o el más cercano a los puntos marcados.
- RF-4: SI la ortofoto lo permite, ENTONCES EL SISTEMA clasificará cada vial como asfaltado (gris no muy claro) o tierra (claro u ocre) y lo dibujará en la capa de cada tipo.
- RF-5: CUANDO el extremo de un borde quede cerca de un borde ya dibujado, EL SISTEMA lo unirá a él.
- RF-6: SI un tramo ya está delineado, ENTONCES EL SISTEMA no lo duplicará; y avisará de los tramos fuera de pista.
- RF-7: CUANDO se pida detección automática en una zona, EL SISTEMA propondrá pistas (franjas casi planas en terreno inclinado) con sus bordes.
- RF-8: MIENTRAS se marcan puntos, EL SISTEMA mostrará el recorrido provisional sin que desaparezca al hacer zoom o encuadre.

## Requisitos no funcionales
Los avisos y prompts caben en la línea de comandos estrecha del usuario.

## Casos límite
Herraduras (ida y vuelta por el mismo sitio: una sola pista, sin bucles); cruces y bifurcaciones; presentación bloqueada en vista.

## Fuera de alcance
Pistas sin MDT; diseño de pistas nuevas (spec 006).

## Criterios de finalización
Pruebas de pistas en `CoreTests` (ladera, cono, herradura, ida y vuelta) y `ITPRUEBA`; validación en pantalla de las herraduras (spec 000, T2).

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿Qué caso real de zona llana sin ortofoto debe resolver la detección automática (mejora T5)?]
