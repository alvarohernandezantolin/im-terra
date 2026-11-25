# Plan — Spec 024: Transformaciones de coordenadas y sistemas locales (fase 1)

**Estado del plan:** Planificada (22/11/2026; pendiente de aprobación de Samuel) · **Spec:** [`spec.md`](spec.md) (Aprobada 22/11/2026, D-A a D-F; 11 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[REF]` `Geodesia.md` (Manual de Topografía pp. 54-68); `[CÓDIGO]` leído en `im-terra`. **No hay `[APP]`**: el módulo de topografía de tcpMDT no está en la licencia (Paso 0 bloqueado).

## 1. Qué se construye
- **Núcleo sin CAD** (`IMTerra.Core/Transforms/`): una transformación es un objeto `LocalTransform` con un método (`TransformMethod`), sus parámetros, estadísticos y su inversa. Se calcula con `LocalTransformFit.Fit(pares, método)` (función pura) y se aplica a puntos `XYZ`. Más lectura/escritura de `.NTR`, informe y la homotecia planas↔proyectadas.
- **CAD** (`src/IMTerra`): `TransformService` (lee pares y entidades, aplica), `TransformCommands` con 6 comandos, cuadros con vista previa, panel «Transformaciones» en cinta y menú, `ITAYUDA`, README y la sonda `ITPRUEBATRANS`.
- **Sin dependencias nuevas**; `config.xml` gana la sección opcional `Transforms`; `Transform2D` e `ITIMGREF` no cambian.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `Transform2D` | Solo como **oráculo de pruebas** (Helmert/afín deben dar lo mismo); no se modifica |
| `PointFile`, `PointFormat`, `PointRecord` | Leer y escribir ficheros de puntos (RF-7) |
| `EditPoint`, `EditResult`, `PointEditService.ReadIds/Apply` (021) | `ITTRPUNTOS` produce un `EditResult` (Modified o Added) y reutiliza su aplicación, capas y nivel |
| `CadUtil`, `Prompts.Select`, `OptionsForm`, `Previews*`, `AppSettings`, `CommandTable`, `Plugin.cs` | Designaciones, cuadros, opciones, cinta y ayuda |
| `CurveService` (022b) | Modelo para leer/crear entidades con las propiedades de la original |

## 3. Módulos (`IMTerra.Core/Transforms/`)
| Archivo | Contenido | RF |
|---|---|---|
| `ControlPair.cs`, `TransformMethod.cs` | Par de control (nombre, origen, destino, usado, control 3D/H/V) y enumeración de métodos | RF-1, RF-2 |
| `LeastSquares.cs` | Resolución de sistemas lineales (normales con Cholesky/Gauss y pivoteo), matriz de cofactores, desviación estándar y redundancia | RF-1 a RF-3 |
| `LocalTransform.cs` | Parámetros, `Apply`/`ApplyInverse`, matriz 3×3/4×4 para semejanzas, inversa, ECM y residuos | RF-3, RF-4 |
| `LocalTransformFit.cs` | Ajuste de cada método: traslación 2D/3D, Helmert 2D, afín 2D, proyectiva 2D (lineal, 8 incógnitas), Helmert 3D (Gauss-Newton), 2D+1D con y sin pendientes | RF-1, RF-2 |
| `NtrFile.cs` | Lectura y escritura del `.NTR` de todos los métodos | RF-5 |
| `TransformReport.cs` | Informe en texto y HTML | RF-5 |
| `ScaleHomothety.cs` | Planas↔proyectadas: factor (manual o UTM), origen (centroide, base o coordenadas), aplicación | RF-6 |
| `PairFiles.cs` | Casar dos ficheros de puntos por identificador y transformar un fichero | RF-7 |

CAD: `Cad/TransformService.cs`, `Commands/TransformCommands.cs`, `UI/TransformSettings.cs`, `UI/PreviewsTransform.cs`, `Cad/TransformProbe.cs`.

## 4. Decisiones (con alternativa descartada)
1. **Ecuaciones normales con matriz de cofactores** (RF-1/3): da a la vez los parámetros y su desviación estándar σ0·√Qii con redundancia = ecuaciones − incógnitas; con redundancia 0 la desviación es 0 y se indica. *Descartado:* QR/SVD (más código sin necesidad con ≤ 8 incógnitas); se centran las coordenadas en el centroide para evitar mal condicionamiento.
2. **Helmert 2D y traslaciones por forma cerrada** (como `Transform2D`); **afín y proyectiva lineales** (la proyectiva con ecuaciones x' = (a1x+b1y+c1)/(a3x+b3y+1), linealizadas multiplicando por el denominador); los residuos se calculan siempre sobre la transformación final aplicada. *Descartado:* ajuste no lineal de la proyectiva (mejor residuo, pero no está pedido).
3. **Helmert 3D** (D-C): M = Rx(ω)·Ry(φ)·Rz(κ), Gauss-Newton con jacobiano numérico central y arranque con una semejanza lineal (3 pares); tope de 50 iteraciones y tolerancia 1e-12, si no, error «El sistema no converge». *Descartado:* ángulos pequeños linealizados (no sirve con giros grandes, p. ej. el −135° del ejemplo del manual).
4. **Un solo objeto para todos los métodos** (`LocalTransform` con vector de parámetros nombrado y matriz opcional): simplifica `.NTR`, informe e inversa. La inversa de afín/semejanza es analítica; la de proyectiva es la matriz 3×3 inversa; la de Helmert 3D, la semejanza inversa; **2D+1D con pendientes se invierte resolviendo** (lineal en z).
5. **Entidades** (D-F): `TransformService` clasifica cada entidad: *de vértices* (línea, polilínea, polilínea 2D/3D, punto, cara 3D) se rehacen vértice a vértice (una `Polyline` con `bulge` se discretiza como en la 022b); *de semejanza* (círculo, arco, texto, bloque, relleno…) usan `Entity.TransformBy(Matrix3d)` solo si el método es semejanza; el resto → no convertida (capa con prefijo y lista de errores). Una transformación con rotación o escala no uniforme en Z se descarta para las de matriz.
6. **Puntos** (RF-9): `ITTRPUNTOS` convierte los `EditPoint` con `LocalTransform` y devuelve un `EditResult` (`Modified`, o `Added` con prefijo `T.`, nivel y código), aplicado por `PointEditService.Apply` (ya hace capas, un solo `U`).
7. **`.NTR`** (D-A, D-D): secciones del manual en el mismo orden, números con punto decimal y notación invariante, ángulos en radianes; la sección `[Type]` lleva el texto del tipo (Helmert 3D = «3D Helmert (7-parameter similarity transformation)» del manual; los demás, textos análogos documentados). El lector es tolerante (líneas en blanco, mayúsculas) y rechaza un tipo desconocido con mensaje claro.
8. **Una sola fuente** (spec 012): sin `Platform/` salvo hallazgo; en BricsCAD no hay `CGEOCS` y no se usa (fuera de alcance).

## 5. Fases (se detallan en `tasks.md`)
T0 esqueleto, tipos y ayudantes de prueba · T1 mínimos cuadrados y métodos 2D (traslación, Helmert, afín, proyectiva) · T2 métodos 3D y 2D+1D · T3 estadísticos, inversa y aplicar · T4 `.NTR` e informe · T5 planas↔proyectadas y ficheros de pares · T6 CAD: servicio, comandos, cuadros, cinta · T7 sonda en BricsCAD V25, documentación y validación.

## 6. Estrategia de pruebas
- **Sin oráculo de tcpMDT**: todo con casos construidos (D-A). Parámetros conocidos → pares exactos → el ajuste los recupera a 1e-9 y residuos ~0, para cada método.
- **Contra `Transform2D`:** con pares con ruido, Helmert y afín dan los mismos A…F y ECM.
- **Forma cerrada:** Helmert 2D con 2 pares y con ruido calculado a mano; traslación con media de diferencias; 2D+1D con pendientes contra un plano conocido.
- **Propiedades:** inversa(directa(p)) = p; ECM no aumenta al quitar un punto con error grosero; el `.NTR` escrito y leído da los mismos parámetros y pares; el orden y los nombres de secciones del Helmert 3D son los del manual.
- **Homotecia:** factor y origen conocidos, inversa exacta, centroide, UTM (E = 500 000 → 0,9996; d = 200 km → 0,9996·(1+ d²/(2R²)) calculado a mano).
- **Rendimiento (RNF-2):** 10 000 pares y 1 000 000 de puntos en ≤ 5 s.
- **CAD:** compilación de BricsCAD V25 (completa y mínima), sonda `ITPRUEBATRANS` (puntos con y sin originales, una entidad de cada clase, no convertidas, fichero) y `ITTRDEFINIR` con su cuadro; **un solo `U` por comando** comprobado con el número de entidades.

## 7. Cobertura de RF
| RF | Parte del plan | Prueba |
|---|---|---|
| RF-1 | `LocalTransformFit` 2D, `LeastSquares` | Casos construidos y contra `Transform2D` |
| RF-2 | `LocalTransformFit` 3D y 2D+1D | Casos construidos (giro de −135° incluido) |
| RF-3 | `LocalTransform`, `LeastSquares` | Estadísticos calculados a mano; inversa |
| RF-4 | `LocalTransform.Apply`, parámetros | Ida y vuelta, ángulos sexagesimales |
| RF-5 | `NtrFile`, `TransformReport` | Ida y vuelta y estructura |
| RF-6 | `ScaleHomothety` | Casos construidos |
| RF-7 | `PairFiles` | Ficheros construidos en prueba |
| RF-8 a RF-11 | CAD y `config.xml` | Sonda y BricsCAD V25 |

## 8. Riesgos
- **R1:** el `.NTR` y la convención de ángulos pueden no coincidir con los de tcpMDT (D-A, D-B, D-C); se avisa en la ayuda y en el PR y se pide un `.NTR` real a Samuel antes de integrar.
- **R2:** Helmert 3D con pocos pares, mal condicionado o no convergente: arranque lineal, tope de iteraciones y mensaje claro; con 3 pares redundancia 0.
- **R3:** la proyectiva con 4 puntos casi alineados: se detecta por determinante y se avisa.
- **R4:** entidades que `TransformBy` no sabe girar o que no admite (bloques con atributos, imágenes): se tratan como no convertidas, con la lista.
- **R5:** la interfaz de `ITTRDEFINIR` (tabla de pares editable) es la parte más grande del CAD: primera versión con pares desde ficheros o designados en el dibujo y parámetros en el cuadro de opciones; edición manual fila a fila queda para una mejora.

## 9. Dependencias y cambios de formato
- Sin dependencias nuevas. `config.xml` gana `Transforms` (opcional). `CommandTable` gana el panel «Transformaciones» (6 botones más). El `.NTR` es un formato propio de lectura/escritura (documentado en README y ayuda).
