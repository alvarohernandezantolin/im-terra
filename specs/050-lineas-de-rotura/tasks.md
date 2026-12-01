# Tareas 050

En cada tarea van primero las pruebas.

- [x] **T0** Batería de partida sobre `d94809f`: 513 OK y 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`), ninguna omitida (cierre de la 049, mismo commit). Hecho cuando: anotado.
- [x] **T1** `PointSequence` y `ThreePointArc` con sus pruebas: punto más cercano, puntos no visibles, series por nombres y por intervalo (prefijo, huecos, extremos que faltan, signo al revés), repetidos seguidos, arco y puntos alineados; volcados `v2` y `v3`. **RF-1 a RF-4.** Hecho cuando: criterio 1 en el núcleo.
- [x] **T2** `CodeBreaklines`: compuestos, `I`, `F`, `C`, sin marcas, marcas de arco, consecutivos, códigos inexistentes; `v4` a `v6` con la diferencia de D-1. **RF-5.** Hecho cuando: criterio 2.
- [x] **T3** `ParallelLine`: lado, inglete y chaflán, extremos, cerradas, arcos, las seis cotas; `v12`, `v13` y `v14`. **RF-7, RF-8.** Hecho cuando: criterio 3.
- [x] **T4** `ElevationAssign` y `SurfaceDrape`: orden de fuentes, interpolación y extrapolación, cerradas, vértices sin cota, fuera de la superficie; `v18`, `v20`, `v22` y `v24`. **RF-13 a RF-16.** Hecho cuando: criterios 4 y 5.
- [ ] **T5** `CurveVertexEdit`: mover, quitar y unir; `v26`, `v27` y `v29`. **RF-10 a RF-12.** Hecho cuando: criterio 6.
- [ ] **T6** CAD: servicio, las once órdenes, cuadros con vista previa y configuración. Compila *Completa* y *Mínima*. **RF-1 a RF-16, RNF-1.**
- [ ] **T7** Menú, cinta (236), `ITAYUDA`, README y `MenuTests`. **RF-17.**
- [ ] **T8** `ITPRUEBA050` en BricsCAD V25 (avisando antes). **Criterio 7 (sonda), RNF-2, RNF-3.**
- [ ] **T9** Pasada en pantalla de cada orden, con el menú y un solo `U` por orden. **Criterio 7 (pantalla).**
- [ ] **T10** Validación RF por RF, batería completa, copia en `specs/`, `specs/README.md`, `ORDEN.md`, registro, memoria y versión instalada.
