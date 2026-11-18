# Tareas — Spec 001 (retroactiva)

- [x] T1. Puntos: importar, exportar, insertar, convertir, visibilidad, información. (RF-1, RF-2) Hecho cuando: `ITPUNIMP`…`ITPUNINFO` y prueba de ida y vuelta en `ITPRUEBA`.
- [x] T2. Superficies: actual, crear, dibujar, consultar, exportar. (RF-3, RF-4) Hecho cuando: SUP, MDE, GeoTIFF, ASC y LandXML leídos y verificados.
  - [x] T2.1 Formato `.SUP` (winged-edge) y `.MDE` (MLB, MLC).
  - [x] T2.2 Delaunay y TIN; LandXML de ida y vuelta.
  - [x] T2.3 Superficie actual unificada (incluida la malla).
- [x] T3. Curvado. (RF-5) Hecho cuando: `ITCURVAR` produce curvas normales y directoras.
- [x] T4. Etiquetado de curvas. (RF-6, RF-7) Hecho cuando: modos manual, por separación, alineado y por líneas de dirección; borrado por tipo.
  - [x] T4.1 Líneas de máxima pendiente y etiquetado en columnas.
  - [x] T4.2 Etiquetas sobre caminos y relleno de huecos.
- [x] T5. Cotas. (RF-8) Hecho cuando: `ITCOTAS` en todos los modos, sin exactos ni solapes.
- [ ] T6. Validación en pantalla de `ITCOTAS`. (spec 000, T2)
