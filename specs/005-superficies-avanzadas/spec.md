# Spec 005 — Superficies avanzadas (Fase D)

**Estado:** Borrador · **Fase:** D · **Depende de:** 001 · **Estimación:** 12-20 días

## Contexto y objetivo
Hoy la triangulación es Delaunay libre: no respeta cunetas, cresteríos, pies de talud ni bordes de pista, y no puede excluir huecos ni recortar el contorno. Además las superficies no pueden devolverse a tcpMDT. Esta spec cubre ambas carencias.

## Usuarios / actores
Topógrafos y técnicos que crean superficies a partir de puntos y líneas.

## Historias de usuario
- H1: Como técnico quiero que las líneas de rotura sean aristas de la triangulación para que el modelo respete taludes y cunetas.
- H2: Como técnico quiero un contorno exterior e islas para que no se triangule fuera del terreno ni sobre lagunas o edificios.
- H3: Como técnico quiero guardar la superficie como `.SUP` para abrirla en tcpMDT de otros equipos.

## Requisitos funcionales
- RF-1: CUANDO se designen polilíneas como líneas de rotura, EL SISTEMA triangulará de modo que cada segmento de rotura sea una arista del modelo.
- RF-2: SI dos líneas de rotura se cruzan, ENTONCES EL SISTEMA insertará un vértice en la intersección con la cota interpolada y lo avisará.
- RF-3: CUANDO se designe una polilínea cerrada como contorno exterior, EL SISTEMA descartará los triángulos fuera de ella.
- RF-4: CUANDO se designen polilíneas cerradas como islas, EL SISTEMA descartará los triángulos dentro de ellas.
- RF-5: CUANDO se pida exportar a `.SUP`, EL SISTEMA escribirá un fichero con vértices, aristas y capas que **tcpMDT abra** y que reproduzca la cota de cada vértice.
- RF-6: EL SISTEMA verificará antes de escribir la relación de Euler y la consistencia de la topología, y no escribirá un fichero inconsistente.
- RF-7: SI la superficie procede de curvas de nivel (sin MDT), ENTONCES EL SISTEMA la triangulará igualmente con las curvas como líneas de rotura opcionales.

## Requisitos no funcionales
Triangular 200.000 puntos con roturas en menos de 30 s en un equipo de oficina. Núcleo sin dependencias de CAD (constitución, principio 2).

## Casos límite
Roturas coincidentes con el contorno; roturas con vértices duplicados; islas que se tocan; roturas sin cota (Z=0); puntos exactamente sobre una rotura.

## Fuera de alcance
Superficies por mallas regulares (ya soportadas); edición interactiva de aristas.

## Criterios de finalización
Pruebas sintéticas de rotura, contorno e islas en `CoreTests`; `.SUP` escrito y releído por el propio lector con cota exacta en todos los vértices; un `.SUP` abierto con éxito en tcpMDT (comprobación del equipo).

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿qué versión de tcpMDT debe abrir el `.SUP` escrito (7.5, 9…)? El formato se dedujo de ejemplos de 7.5.]
- [NECESITA ACLARACIÓN: ¿las líneas de rotura son sólo polilíneas 3D o también 2D con elevación?]
