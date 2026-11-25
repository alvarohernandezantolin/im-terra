# Tareas 022 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Tareas — Spec 022a: Edición de mallas

**Estado:** Hecha con reservas: 022a y 022b (21/11/2026)
Una subtarea = un commit en `desarrollo_samuel` (`T1.1 (RF-4): …`). **Tests primero.** Tras cada subtarea: `dotnet build` del núcleo (net46 y net8.0), `CoreTests`, y cuando toque el CAD, compilación de BricsCAD V25 (`-p:BricsDir="C:\Program Files\Bricsys\BricsCAD V25 en_US" -p:Etapa=Completa` y `Minima`). Las pruebas con oráculos leen `ITCP_PRUEBAS25` (`…\_pruebas`) y se omiten con aviso si faltan.

## T0 — Oráculos y esqueleto
- [x] **T0.1** (todos) Carpeta `IMTerra.Core/Grids/`, `GridReport`, ayudantes de prueba (leer `.MDE` de `_pruebas\mallas022a`, comparar mallas con tolerancia y patrón de sin dato, generar mallas sintéticas) y prueba «oráculos presentes». *Hecho cuando:* compila y la prueba lee las 8 entradas y 11 salidas.

## T1 — Suavizar y crear desde superficie (exactos)
- [x] **T1.1** (RF-4) Test + `GridSmooth` (media de la ventana (2r+1)² recortada, r = radio/celda, iteraciones, sin dato fijo, informe). *Hecho cuando:* los 4 oráculos `out_suav_*` a ≤ 10⁻⁵ y mismo nº de vértices modificados.
- [x] **T1.2** (RF-4) Contorno opcional del suavizado (solo los nodos dentro de las polilíneas; diseño propio). *Hecho cuando:* sintética con un anillo.
- [x] **T1.3** (RF-1) Test + `GridFromSurface`: nodos en múltiplos de la celda, muestreo del TIN o de otra malla, sin dato fuera. *Hecho cuando:* `prueba_puntos.SUP` a 5 m = los 224 nodos de `prueba_puntos_5m.MDE` (≤ 10⁻³) y misma extensión.
- [x] **T1.4** (RF-1) Contorno y extrapolar celdas del perímetro (D-C). *Hecho cuando:* sintéticas.

## T2 — Rellenar huecos, fusionar y picos
- [x] **T2.1** (RF-6) Test + `GridFillHoles` (huecos cerrados, 1/d² por las cuatro direcciones, informe de nodos rellenados). *Hecho cuando:* `out_huecos`: 10 nodos, el abierto intacto, ≤ 0,15 m.
- [x] **T2.2** (RF-10) Test + `GridMerge` (extensión unión, la última prevalece, mismas celdas). *Hecho cuando:* `out_fus_AB` igual.
- [x] **T2.3** (RF-10) Celdas o alineaciones distintas: remuestreo bilineal previo (D-G). *Hecho cuando:* sintética con celda 1 y 2.
- [x] **T2.4** (RF-5) Test + `GridDespike` (D-A). *Hecho cuando:* `out_picos_r1_i1_t5` y `out_picos_r2_i1_t5` (pico a 100,7; el grupo de 2 × 2 intacto) y tolerancia por defecto = 5 % del rango.

## T3 — Filtrar, remuestrear, vaciar, desplazar, información
- [x] **T3.1** (RF-7) Test + `GridFilter` (intervalo de cotas y diferencia con la mediana del entorno). *Hecho cuando:* sintéticas.
- [x] **T3.2** (RF-8) Test + `GridResample` (celda, ventana, bilineal, validaciones). *Hecho cuando:* una rampa remuestreada sigue siendo la rampa; los errores del manual.
- [x] **T3.3** (RF-9) Test + `GridCutOut` (anillos par-impar). *Hecho cuando:* isla con hueco interior.
- [x] **T3.4** (RF-11) Test + `GridShift`. *Hecho cuando:* sintética (relativo y de origen a destino).
- [x] **T3.5** (RF-12) Test + `GridInfo` (límites, dimensiones, áreas 2D y 3D, celdas, histograma). *Hecho cuando:* una rampa da el área 3D teórica.
- [x] **T3.6** (RF-13) Ida y vuelta con `MdeWriter` de cada resultado y rendimiento (363 852 nodos ≤ 5 s por operación). *Hecho cuando:* se mide.

## T4 — Crear desde puntos y curvas, leer del dibujo
- [x] **T4.1** (RF-2) Test + `GridFromPoints` (Delaunay muestreado en los nodos, límite de interpolación, D-B). *Hecho cuando:* un plano dado por puntos da el plano en los nodos y el límite deja sin dato.
- [x] **T4.2** (RF-2) Vértices de curvas de nivel como entrada. *Hecho cuando:* curvas sintéticas de un cono.
- [x] **T4.3** (RF-3) Test + `GridFromFaces`. *Hecho cuando:* una malla de caras con huecos y un error por cuadrados desiguales.

## T5 — CAD (RF-14 a RF-16)
- [x] **T5.1** `GridSettings` + sección `Grids` de `AppSettings` (con y sin ella).
- [x] **T5.2** `GridService`: entrada (superficie actual o fichero), salida `.MDE` sin pisar, contorno y vaciado desde polilíneas, caras 3D, carga como superficie actual.
- [x] **T5.3** Comandos `ITMALSUAVIZAR`, `ITMALPICOS`, `ITMALHUECOS`, `ITMALFILTRAR` con cuadros y vista previa; panel «Mallas» en `CommandTable`.
- [x] **T5.4** `ITMALCREAR`, `ITMALLEER`, `ITMALREMUESTREAR`, `ITMALVACIAR`.
- [x] **T5.5** `ITMALFUSIONAR`, `ITMALDESPLAZAR`, `ITMALINFO`; `ITPRUEBAMALLAS` (sonda sin diálogos).
- [x] **T5.6** Errores claros y avisos de tamaño; `ITAYUDA`, README y botones. *Hecho cuando:* en BricsCAD V25 los comandos con la sonda y tres con su cuadro dan lo esperado.

## T6 — Documentación y validación
- [x] **T6.1** `docs/pruebas-bricscad.md` (API, resultados frente a tcpMDT, rendimiento).
- [x] **T6.2** `VALIDACION.md` RF por RF con veredicto y `pr.md`; estado `Hecha` en `REGISTRO.md` y `ORDEN.md`.


---

# Tareas — Spec 022b: Edición de curvas de nivel

**Estado:** Hecha con reservas: 022a y 022b (21/11/2026)
Una subtarea = un commit en `desarrollo_samuel` (`T1.1 (RF-1): …`). **Tests primero.** Tras cada bloque: `dotnet build` del núcleo (net46 y net8.0), `CoreTests` y, cuando toque el CAD, compilación de BricsCAD V25 (`-p:BricsDir="C:\Program Files\Bricsys\BricsCAD V25 en_US" -p:Etapa=Completa` y `Minima`).

## T0 — Esqueleto
- [x] **T0.1** `IMTerra.Core/Curves/`, `CurveLine`, `CurveReport` y ayudantes de prueba (construir polilíneas, comparar con tolerancia, longitud, simetría). *Hecho cuando:* compila y las ayudas pasan una prueba mínima.

## T1 — Generalizar y filtrar (RF-1, RF-2)
- [x] **T1.1** Test + Douglas-Peucker. *Hecho cuando:* zig-zag con tolerancia conocida, recta (solo extremos), cerrada, tolerancia 0 sin cambios, extremos conservados.
- [x] **T1.2** Test + Visvalingam (área efectiva). *Hecho cuando:* casos construidos y propiedad «nunca aumenta los vértices».
- [x] **T1.3** Tolerancia por defecto 0,0002 × escala. *Hecho cuando:* 1 000 → 0,2 y 10 000 → 2,0 (tcpMDT §29).
- [x] **T1.4** Test + filtrado Túnel (añadir y eliminar con distancia y ángulo). *Hecho cuando:* casos construidos.
- [x] **T1.5** Test + Punto Medio y Segmento Interior (D-B). *Hecho cuando:* casos construidos.

## T2 — Suavizar y discretizar (RF-3, RF-10)
- [x] **T2.1** Test + suavizado Catmull-Rom con factor 1-10 (D-A). *Hecho cuando:* pasa por los vértices originales, conserva cota y extremos, más factor = más vértices.
- [x] **T2.2** Test + discretizar rectas y arcos por intervalo. *Hecho cuando:* una recta de 10 m a 2 m da 6 vértices; un arco discretizado por intervalos.

## T3 — Unir, partir y recortar (RF-4 a RF-6)
- [x] **T3.1** Test + unir (tolerancia, vértice intermedio, eliminar extremos, capa, cota, marcar). *Hecho cuando:* tres tramos dan una; la longitud se conserva; el lazo no se forma.
- [x] **T3.2** Test + partir por una polilínea de referencia. *Hecho cuando:* una recta cruzada por otra da dos con el vértice de cruce.
- [x] **T3.3** Test + recortar por borde (interior o exterior). *Hecho cuando:* interior + exterior = original; corte exacto en el cruce; tangente y vértice sobre el borde.

## T4 — Separar, cota, elevar e interpolar (RF-7 a RF-9)
- [x] **T4.1** Test + separar normales y directoras (múltiplo y tolerancia). *Hecho cuando:* cotas 100-110 con múltiplo 5.
- [x] **T4.2** Test + cambiar cota (vértice directo o interpolado, dos vértices, completa). *Hecho cuando:* casos construidos y errores («debe ser un vértice intermedio»).
- [x] **T4.3** Test + elevar polilíneas a las curvas (D-E). *Hecho cuando:* cono: la polilínea cruza las curvas con su cota.
- [x] **T4.4** Test + interpolar N curvas por casado de vértices. *Hecho cuando:* dos rectas paralelas dan N rectas equidistantes con la cota por incremento; errores (cerrada/abierta, misma cota).

## T5 — CAD (RF-11, RF-12)
- [x] **T5.1** `CurveSettings` + sección `Curves` de `AppSettings` (con y sin ella).
- [x] **T5.2** `CurveService`: leer polilíneas (arcos discretizados), escribir en su sitio o reemplazar conservando propiedades, una transacción.
- [x] **T5.3** `ITCVGENERALIZAR`, `ITCVFILTRAR`, `ITCVSUAVIZAR`, `ITCVDISCRETIZAR` con cuadros y vista previa (escala del dibujo y tolerancia propuesta); panel «Curvas» en `CommandTable`.
- [x] **T5.4** `ITCVUNIR`, `ITCVPARTIR`, `ITCVRECORTAR`.
- [x] **T5.5** `ITCVSEPARAR`, `ITCVCOTA`, `ITCVELEVAR`, `ITCVINTERPOLAR`; sonda `ITPRUEBACURVAS`.
- [x] **T5.6** Errores claros, aviso de etiquetas, `ITAYUDA`, README y botones. *Hecho cuando:* en BricsCAD V25 la sonda y dos comandos con su cuadro dan lo esperado y **un solo `U` revierte cada comando**.

## T6 — Documentación y validación
- [x] **T6.1** `docs/pruebas-bricscad.md`.
- [x] **T6.2** `VALIDACION_022b.md` RF por RF con veredicto y `pr_022b.md`; estado `Hecha` en `REGISTRO.md` y `ORDEN.md`.
