# Spec 010 — Dibujo automático por códigos de punto (Fase F2)

**Estado:** Borrador · **Fase:** F2 · **Depende de:** 001 · **Estimación:** 8-12 días

## Contexto y objetivo
En campo cada punto lleva un código (borde de pista, pie de talud, arqueta…). El dibujo automático por códigos une los puntos que comparten código en líneas y coloca símbolos, siguiendo una tabla de códigos configurable.

## Usuarios / actores
Topógrafos y delineantes que reciben levantamientos con códigos.

## Historias de usuario
- H1: Como delineante quiero que los puntos con el mismo código se unan en una línea con la capa y el tipo de línea que toque.
- H2: Como delineante quiero que ciertos códigos pongan un bloque (símbolo) en el punto.

## Requisitos funcionales
- RF-1: EL SISTEMA cargará una tabla de códigos con, por código: tipo (línea, símbolo, ambos), capa, color, tipo de línea, bloque y escala, y la guardará con la configuración.
- RF-2: CUANDO se pida dibujar por códigos, EL SISTEMA unirá en orden de número los puntos con el mismo código que sean de tipo línea.
- RF-3: DONDE el código lleve marca de cierre (p. ej. sufijo), EL SISTEMA cerrará la línea.
- RF-4: DONDE el código sea de símbolo, EL SISTEMA insertará el bloque en el punto con su escala y, si procede, giro.
- RF-5: SI un código no está en la tabla, ENTONCES EL SISTEMA lo listará sin dibujarlo.
- RF-6: SI se ejecuta de nuevo sobre los mismos puntos, ENTONCES EL SISTEMA no duplicará lo ya dibujado.

## Requisitos no funcionales
Tabla de códigos editable en un diálogo y exportable; funciona con nubes de decenas de miles de puntos.

## Casos límite
Líneas interrumpidas (varios tramos del mismo código); puntos sin número; códigos en minúsculas o con espacios; bloques inexistentes.

## Fuera de alcance
Interpretación de códigos de otros fabricantes (formatos propietarios).

## Criterios de finalización
Prueba con un levantamiento real con códigos: líneas y símbolos revisados por el equipo.

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿cuál es la convención de códigos del gabinete (tabla vigente en tcpMDT)?]
- [NECESITA ACLARACIÓN: ¿cómo se indican los inicios y fines de línea en campo?]
