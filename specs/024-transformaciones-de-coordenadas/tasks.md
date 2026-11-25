# Tareas — Spec 024: Transformaciones de coordenadas y sistemas locales (fase 1)

**Plan:** [`plan.md`](plan.md) (Aprobado 22/11/2026) · **Spec:** [`spec.md`](spec.md) · Tests primero; un commit por bloque en `desarrollo_samuel`. Pruebas del núcleo en `tests/CoreTests/TransformTests.cs`; no hay oráculo de tcpMDT (todo con casos construidos).

## T0 — Esqueleto y ayudantes de prueba
- [x] **T0.1** (RF-1) Tipos `TransformMethod`, `ControlPair`, `ControlUse` (3D/H/V) y `LocalTransform` vacío en `IMTerra.Core/Transforms/`; ayudante de prueba que genera pares exactos a partir de parámetros. *Hecho cuando:* compila en net46 y net8.0 y CoreTests sigue igual (218 OK + 11 previos).
- [x] **T0.2** (RF-1) `LeastSquares` (normales, Cholesky/Gauss con pivoteo, cofactores). *Hecho cuando:* resuelve sistemas conocidos y detecta matriz singular.

## T1 — Métodos 2D
- [x] **T1.1** (RF-1, RF-3) Pruebas y ajuste de **traslaciones 2D** y **Helmert 2D** (forma cerrada; mismo resultado que `Transform2D`). *Hecho cuando:* parámetros a 1e-9 sin ruido y ECM/residuos iguales a `Transform2D` con ruido; errores de pares insuficientes, coincidentes y escala 0.
- [x] **T1.2** (RF-1) **Afín 2D** (≥3, A…F, escalas y ángulos). *Hecho cuando:* igual a `Transform2D`; puntos alineados → error.
- [x] **T1.3** (RF-1) **Proyectiva 2D** (≥4, 8 parámetros). *Hecho cuando:* lleva 4 esquinas a 4 esquinas y recupera parámetros conocidos; casi alineados → aviso.

## T2 — 3D y 2D+1D
- [x] **T2.1** (RF-2) **Traslaciones 3D** y pares con control 3D/H/V. *Hecho cuando:* media de diferencias; V solo usa Z, H solo X,Y.
- [x] **T2.2** (RF-2) **Helmert 3D** por Gauss-Newton (M = Rx·Ry·Rz). *Hecho cuando:* recupera ω, φ, κ, escala y T de un caso construido con giros de 2°17′ y −135°27′ a 1e-9; error «El sistema no converge» con datos imposibles.
- [x] **T2.3** (RF-2) **2D+1D**: Helmert 2D con desplazamiento vertical y con pendientes. *Hecho cuando:* recupera Tz, Px, Py de un plano conocido; mínimos de pares según la spec.

## T3 — Estadísticos, inversa y aplicar
- [x] **T3.1** (RF-3) Desviación estándar de parámetros, ECM (H, V, 3D), residuos y residuo máximo con su punto; pares «no usado». *Hecho cuando:* valores calculados a mano en un caso de 4 pares; redundancia 0 → desviación 0 indicada.
- [x] **T3.2** (RF-3, RF-4) `Apply`/`ApplyInverse` y parámetros de la inversa. *Hecho cuando:* inversa(directa(p)) = p a 1e-9 en todos los métodos.
- [x] **T3.3** (RF-4) Definir por parámetros (ángulos sexagesimales ↔ radianes, antihorario desde el Este) y matriz de semejanza para entidades. *Hecho cuando:* ida y vuelta de ángulos; la matriz da el mismo resultado que `Apply`.

## T4 — `.NTR` e informe
- [x] **T4.1** (RF-5) `NtrFile.Write/Read` del Helmert 3D con la estructura del manual. *Hecho cuando:* secciones y orden del manual; ida y vuelta idéntica.
- [x] **T4.2** (RF-5) `.NTR` de los demás métodos (D-D) y errores del lector (tipo desconocido, líneas en blanco, mayúsculas). *Hecho cuando:* ida y vuelta de los 9 métodos.
- [x] **T4.3** (RF-5) `TransformReport` texto y HTML. *Hecho cuando:* contiene tipo, parámetros ± desviación, estadísticos y pares con residuos.

## T5 — Planas↔proyectadas y ficheros
- [x] **T5.1** (RF-6) `ScaleHomothety`: factor manual y UTM, origen (centroide/base/coordenadas), directa e inversa, Z intacta. *Hecho cuando:* E = 500 000 → 0,9996; d = 200 km calculado a mano; inversa exacta; sin puntos → «Imposible calcular centroide».
- [x] **T5.2** (RF-7) `PairFiles`: casar dos ficheros por identificador y transformar un fichero (`N sep X sep Y sep Z`, salida con espacio). *Hecho cuando:* ficheros construidos; origen = destino, `.NTR` no válido y Z ausente dan su mensaje.
- [x] **T5.3** (RNF-2) Prueba de rendimiento (10 000 pares, 1 000 000 de puntos). *Hecho cuando:* ≤ 5 s.

## T6 — CAD
- [x] **T6.1** (RF-11) `TransformSettings` y `AppSettings.Transforms` (`config.xml` opcional, último `.NTR`). *Hecho cuando:* compila en BricsCAD (Completa y Mínima) y se guarda/lee.
- [x] **T6.2** (RF-9) `TransformService` de puntos + `ITTRPUNTOS` (en su sitio o con originales, prefijo `T.`, nivel y código) con cuadro y vista previa. *Hecho cuando:* compila.
- [x] **T6.3** (RF-10) `TransformService` de entidades (vértices, semejanza, no convertidas con prefijo y lista) + `ITTRDIBUJO`, `ITPLANAPROY` e `ITPROYAPLANA` (dibujo completo, capas o entidades). *Hecho cuando:* compila.
- [x] **T6.4** (RF-7, RF-8) `ITTRFICHERO` y `ITTRDEFINIR` (método, pares desde ficheros o designados, parámetros, informe, guardar/abrir `.NTR`). *Hecho cuando:* compila.
- [x] **T6.5** (RF-8) Panel «Transformaciones» en `CommandTable` (6 botones; `MenuTests` 90), `ITAYUDA` y README. *Hecho cuando:* CoreTests con el nuevo recuento.

## T7 — Sonda, documentación y validación
- [x] **T7.1** (RF-8 a RF-10) Sonda `ITPRUEBATRANS` y prueba en BricsCAD V25: puntos con y sin originales, una entidad de cada clase, no convertidas, fichero, un solo `U`. *Hecho cuando:* todas las comprobaciones correctas.
- [x] **T7.2** (RF-8) `ITTRDEFINIR` con su cuadro en BricsCAD V25. *Hecho cuando:* cuadro y resultado verificados en pantalla.
- [x] **T7.3** Documentar en `docs/pruebas-bricscad.md` y README (formato `.NTR` y convenciones); `VALIDACION_024.md` RF por RF y `pr_024.md`; marcar `ORDEN.md` y `REGISTRO.md`. *Hecho cuando:* veredicto escrito.
