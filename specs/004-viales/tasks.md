# Tareas — Spec 004 (retroactiva)

- [x] T1. Seguir pista: camino de mínimo coste, recentrado y bordes. (RF-1, RF-8) Hecho cuando: pruebas de ladera y cono en `CoreTests`.
- [x] T2. Bordes con arcos tangentes y sobreancho. (RF-2) Hecho cuando: prueba de arcos tangentes y de herradura sin bucles.
- [x] T3. Un borde o ambos; no duplicar; avisos. (RF-3, RF-6) Hecho cuando: pruebas de selección y de duplicado.
- [x] T4. Asfalto o tierra y unión de extremos. (RF-4, RF-5) Hecho cuando: prueba de firme gris y de 2 extremos unidos.
- [x] T5a. Detección automática (con ortofoto o por franjas llanas). (RF-7) Hecho cuando: `ITPISTADETECTAR` funcional.
- [ ] T5. Mejora: detección en zonas llanas sin ortofoto. (RF-7) Hecho cuando: un caso real documentado se detecta.
  - [ ] T5.1 Reunir el caso real (dibujo y zona).
  - [ ] T5.2 Reproducir el fallo con una prueba en `CoreTests`.
  - [ ] T5.3 Ajustar el criterio y repetir.
- [ ] T6. Validación en pantalla de las herraduras. (spec 000, T2)
