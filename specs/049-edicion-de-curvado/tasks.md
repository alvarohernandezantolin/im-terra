# Tareas 049

En cada tarea van primero las pruebas.

- [x] **T0** Batería de partida sobre `91f839e` (507 OK y 5 fallos conocidos, ninguna omitida). Hecho cuando: anotado el número de pruebas y los fallos conocidos.
- [x] **T1** `ContourCheck` con sus pruebas: series de §65, empate, misma cota, intervalo decimal, curva cortada dos veces, corte en un vértice, línea vacía o con una sola, curvas sin cota constante; y los volcados `v2` a `v4`. **RF-3 a RF-5.** Hecho cuando: criterio 2 en el núcleo.
- [x] **T2** `CurveVertexEdit` con sus pruebas: referencia (abierta, cerrada, mismo vértice, al revés, igual a la curva), dos puntos, inserción, tramo más cercano, arcos y cota en 3D; y los volcados `v5`, `v6`, `v8`, `v9` y `v10`. **RF-7 a RF-9.** Hecho cuando: criterios 3 y 4 en el núcleo.
- [x] **T3** `SpecialContour` con sus pruebas frente a `hoyo.SUP` y `v1_curvado.txt`. **RF-1, RF-2.** Hecho cuando: criterio 1 en el núcleo.
- [x] **T4** CAD: servicio, las cinco órdenes, los dos cuadros con vista previa y la configuración; separar la creación de la curva y la búsqueda de rótulos. Compila *Completa* y *Mínima*. **RF-1 a RF-11, RNF-1.**
- [x] **T5** Menú, cinta (225), `ITAYUDA`, README y `MenuTests`. **RF-12.**
- [x] **T6** `ITPRUEBA049` en BricsCAD V25: criterios 1 a 5 sobre entidades, arcos, 3D, cerradas, normal invertida, capa bloqueada, ajustadas, datos extendidos y rótulos. **Criterio 6 (sonda).**
- [ ] **T7** Pasada en pantalla de cada orden, con el menú y un solo `U` por orden. **Criterio 6 (pantalla), RNF-2.**
- [ ] **T8** Validación RF por RF, batería completa, copia en `specs/`, `specs/README.md`, `ORDEN.md`, registro, memoria y versión instalada.
