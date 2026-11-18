# Tareas — Spec 019 (esbozo; se afina tras aprobar spec y plan)

- [x] T0. Estudio de viabilidad y coste. Hecho cuando: [`estudio.md`](estudio.md) revisado por los responsables.
- [ ] T1. Aprobar el alcance. Hecho cuando: respondidas las dudas (quién lo usa, formato de entrega, publicación) y elegida la opción E, P0, M o P.
  - [ ] T1.1 Entrevista a los posibles usuarios GIS.
  - [ ] T1.2 Decisión registrada en esta spec.
- [ ] T2. Opción E: exportación a formatos GIS desde IM-Terra. (si se aprueba) Hecho cuando: GeoPackage y GeoTIFF generados y abiertos en QGIS.
- [ ] T3. P0: prueba de concepto. (RF-1, RF-2) Hecho cuando: un `.SUP` de ejemplo cargado en QGIS con curvas que coinciden con las de IM-Terra.
  - [ ] T3.1 Esqueleto del complemento y del proveedor de Procesos.
  - [ ] T3.2 Lector de `.SUP` en Python.
  - [ ] T3.3 Curvas de nivel y comparación numérica con `CoreTests`.
- [ ] T4. M: plugin mínimo. (RF-1…RF-6) Hecho cuando: criterios de finalización de la spec cumplidos en QGIS 3 y 4.
  - [ ] T4.1 Lectores `.MDE` y `.PUN`.
  - [ ] T4.2 Superficie desde puntos y líneas.
  - [ ] T4.3 Algoritmo de perfil.
  - [ ] T4.4 Casos de prueba compartidos con IM-Terra.
  - [ ] T4.5 Publicación y versiones.
