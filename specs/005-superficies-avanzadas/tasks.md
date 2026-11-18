# Tareas — Spec 005 (esbozo; se afina tras aprobar spec y plan)

- [ ] T1. Delaunay restringida (núcleo). (RF-1, RF-2) Hecho cuando: pruebas sintéticas con roturas que se cruzan y coinciden en `CoreTests`.
  - [ ] T1.1 Estructura de segmentos obligatorios sobre la triangulación.
  - [ ] T1.2 Inserción de segmentos con volteo de aristas.
  - [ ] T1.3 Intersecciones entre roturas: vértice interpolado.
  - [ ] T1.4 Pruebas de rendimiento (200.000 puntos).
- [ ] T2. Contorno exterior e islas. (RF-3, RF-4) Hecho cuando: triángulos fuera o dentro descartados.
  - [ ] T2.1 Punto en polígono sobre centroides.
  - [ ] T2.2 Contorno con arcos (discretización).
  - [ ] T2.3 Pruebas con islas que se tocan.
- [ ] T3. Escritura de `.SUP`. (RF-5, RF-6) Hecho cuando: releído con cota exacta y Euler correcto.
  - [ ] T3.1 Cabecera y tabla de capas.
  - [ ] T3.2 Vértices y aristas *winged-edge*.
  - [ ] T3.3 Verificación de topología previa a escribir.
  - [ ] T3.4 Comprobación del equipo: abrir el fichero en tcpMDT.
- [ ] T4. Integración en `ITSUPCREAR` (selección de roturas, contorno e islas, curvas como roturas). (RF-1, RF-3, RF-4, RF-7) Hecho cuando: opciones con vista previa y prueba `ITPRUEBA`.
- [ ] T5. Exportar a `.SUP` desde `ITSUPEXP`. (RF-5) Hecho cuando: opción disponible y documentada.
- [ ] T6. Documentación (README, `ITAYUDA`) y validación RF por RF.
