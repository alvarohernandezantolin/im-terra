# Plan 038 — Mediciones de áreas

**Spec:** [`spec_038.md`](spec_038.md) (Aprobada 26/11/2026) · **Estado:** Hecha con reservas (27/11/2026) · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Un módulo nuevo del núcleo, `IMTerra.Core/Areas/`, mide **perfiles de proyecto** (la sección de cada PK clasificada por tramos) contra el terreno. Cada medición por PK se multiplica por la distancia al PK siguiente y se acumula, como en tcpMDT (spec RF-3). Para poder medir cunetas, geología y tierra vegetal se amplía `TypicalSection` (opcional, compatible hacia atrás) y `SectionSolver` (solo la cuneta, solo cuando está definida). Cuatro comandos finos de CAD y una sonda cierran la parte visible.

## Módulos (todos en el núcleo salvo la capa CAD)
| Módulo | Qué hace | RF |
|---|---|---|
| `Section/TypicalSection.cs` (ampliado) | `DitchPoint` (dx, dz), `Ditch` por lado (vacío = sin cuneta), `Geology` (espesor de tierra y de tránsito), `TopsoilThickness`, `WallHeight` por lado (solo dato) | 2, 6 |
| `Section/SectionSolver.cs` (ampliado) | Tras el pie de firme de un lado **en desmonte** y con cuneta definida, inserta los vértices de la cuneta (código nuevo `"150"`) y el talud arranca de su borde exterior; sin cuneta, resultado idéntico | 2 |
| `Segment/SectionFile.cs` (ampliado) | Líneas opcionales `cuneta_izquierda=`, `cuneta_derecha=` (`dx:dz;dx:dz`), `geologia=tierra:e;transito:e`, `tierra_vegetal=e`, `muro_izquierda=`/`muro_derecha=` (altura); un `.ITSEC` anterior se lee y escribe igual | 2 |
| `Areas/ProjectProfile.cs` | `ProfileStretch` (tipo, lado, extremos, longitud en planta y desarrollada) y `ProjectProfile` (rasante y subrasante clasificadas + terreno). Se construye **desde `SectionSolver`** (`ProjectProfile.FromSection`) o **desde polilíneas ya hechas** (`ProjectProfile.FromPolylines`, para los oráculos) | 1, 8, 9 |
| `Areas/AreaMeasure.cs` | Área terreno–subrasante en desmonte y terraplén (con factores), reparto en tierra/tránsito/roca, tierra vegetal, anchura desarrollada (ocupación) y anchura de la base del terraplén (asiento) | 4, 5, 6 |
| `Areas/CoronationMeasure.cs` | Coronación (anchura de la polilínea de la capa elegida repartida entre terraplén y desmonte por rasante frente a terreno), taludes, cuneta, muro y la regla de la **cara de firme** con talud sin asignar (D-3) | 8, 9, 10 |
| `Areas/PlatformMeasure.cs` | Anchura en planta o desarrollada por vector de la plataforma | 7 |
| `Areas/AreasTables.cs` | Las cuatro tablas (`AreasResult`, `PlatformResult`, `TransversalsResult`, `SlopesResult`): filas de tramo y de acumulado, totales, planta/desarrollada/longitudes | 3, 10, 11 |
| `Areas/AreasListing.cs` | Texto, CSV y `ListingTable` de cada tabla con las cabeceras y el pie de tcpMDT | 11 |
| `Areas/AreasSegment.cs` | Une todo con un `.ITSEG` (`SegmentFiles.Load`): PK de `PavementSegment.Pks`, rasante, peralte, sobreancho, terreno del `.TRA` del segmento, avisos (sin terreno, sin talud, sin rasante) | 1, 12 |
| `src/IMTerra/Commands/AreasCommands.cs`, `UI/AreasSettings.cs`, `UI/PreviewsAreas.cs`, `Cad/AreasProbe.cs`, cuadro de sección (`SectionBaseOptions`) | Comandos `ITAREAS`, `ITMEDPLATAFORMA`, `ITMEDTRANSVERSALES`, `ITMEDTALUDES`; cuneta, geología y tierra vegetal en las opciones de la sección; sonda `ITPRUEBAAREAS` | 12, 13, 14 |

## Decisiones técnicas
- **T-1 Perfil por polilíneas (alternativa descartada: medir siempre desde el solver).** El oráculo es la sección real de `firme.SEG`, con taludes asignados por tramos que el modelo uniforme de IM-Terra no puede reproducir (D-5). `ProjectProfile.FromPolylines` permite probar las reglas de medición con los 115 perfiles del volcado sin tocar el solver; el solver se prueba aparte con secciones construidas. [APP §53]
- **T-2 Capas de firme elegidas.** La «capa» de Transversales selecciona la línea de la sección que se mide: rasante (`PERTRAN-FIRMESALVA`), subrasante (`PERTRAN-RASDEF`) o el nivel de una capa intermedia. Las áreas del Listado de Áreas usan **siempre la subrasante**. [APP §53, regla 3 y deducción 27/11]
- **T-3 Factores.** `AreaFactors { Cut, Fill }` con 1,0 por defecto (manual) y valores libres; las pruebas con Ejemplo10 usan 1,1 y 0,9. Alternativa descartada: fijar 1,1/0,9 en el código (no son valores del manual). Los mismos 0,9 aclaran el volumen de firme de 032b2: se propone **corregir 032b2** con un factor configurable en una tarea aparte (fuera de esta spec; se ofrece al cerrar). [APP §50, §53]
- **T-4 Regla de la cara de firme (D-3).** Con un lado sin talud, la polilínea acaba en la cara lateral del firme; se cuenta en la columna «Terraplén» a la derecha y «Desmonte» a la izquierda de Transversales y no cuenta en Taludes. En el solver, «sin talud» = lado fuera de `SlopeSides` o sin pie de talud. [APP §53, regla 4]
- **T-5 Cuneta.** Solo se inserta en desmonte (en tcpMDT no hay cuneta bajo terraplén en el oráculo), con los vértices dados en desplazamiento/descenso relativos al pie de firme; geometría de cuneta mínima, sin librería. Alternativa descartada: reproducir la librería de cunetas de tcpMDT (fuera de alcance). [APP §53]
- **T-6 Alzado.** Longitud desarrollada de cada vector = `Dx/cos(atan(pendiente))`; en Ejemplo10 coincide con planta. Sin oráculo con pendiente. [REF; APP §53]
- **T-7 Muro.** Solo `WallHeight` por lado: añade un tramo vertical de esa altura en el borde de la plataforma (longitud = altura, planta 0, desarrollada = altura × distancia). Sin geometría ni oráculo (D-4).
- **T-8 Terreno.** De `SegmentData.Tra` (mismos PK que la lista); si falta un PK en el `.TRA`, se interpola entre vecinos y se avisa; sin `.TRA` solo funciona Plataforma. [CÓDIGO]
- **T-9 Residuo.** Las diferencias de hasta 0,5 m² en las áreas de los PK con lados sin talud (T-1 los reproduce con polilíneas) se estudian con `FromPolylines` en la tarea del Listado de Áreas: si la causa es la cara de firme contada como área, se corrige la regla; si no, se declara.

## Riesgos
1. **Residuo de áreas** (T-9): puede quedarse como reserva con tolerancia ≤ 0,5 m².
2. **Cambio en `SectionSolver`:** la cuneta toca el solver de 007/032d. Mitigación: solo actúa con cuneta definida; las pruebas de 007 y 032 (CoreTests) deben seguir intactas.
3. **Datos del volcado fuera del repo:** `perfiles_dump.txt` está en `Referencias\...\_pruebas\areas_038`; las pruebas con él se saltan si no está (como los demás oráculos).
4. **Sin oráculo** para geología, tierra vegetal, muros y alzado con pendiente (reservas del spec).
5. **AutoCAD** no probado.

## Estrategia de pruebas
- **`CoreTests`** (nuevo `AreasTests.cs`, registrado en `Program.cs`): (a) los 115 perfiles del volcado (`FromPolylines`) frente a `areas_ej10.txt`, `plataforma_*`, `medtra_*`, `medtal_*` (tolerancias del spec); (b) secciones construidas de resultado analítico: reparto de geología, tierra vegetal, arcén y mediana, muro, alzado con pendiente, cuneta en el solver y su ausencia (resultado idéntico al de 007); (c) propiedades (acumulado = suma de tramos, planta ≤ desarrollada, longitudes × distancia = superficies, desmonte = tierra + tránsito + roca); (d) `.ITSEC` con y sin las líneas nuevas; (e) `AreasSegment` sobre eje y rasante reales de Ejemplo10 (PK, avisos, 10 000 PK ≤ 5 s); (f) listados en texto, CSV y `ListingTable`.
- **BricsCAD V25** (Completa y Mínima) sin errores y sonda `ITPRUEBAAREAS` con los cuatro listados, la cuneta y los mensajes de error; informe en `areas_probe_038.txt`. **AutoCAD** no probado.
- `MenuTests`: panel «Segmentos» de 21 a 25 botones y 183 en total.

## Dependencias y cambios de formato
- **Sin dependencias nuevas.**
- **Formato `.ITSEC`:** líneas opcionales nuevas (RF-2), compatibles hacia atrás.
- **Configuración:** nueva sección `Areas` en `config.xml` (opciones de los cuatro comandos), solo campos nuevos.

## Cobertura de RF
RF-1 `ProjectProfile`; RF-2 `TypicalSection`, `SectionSolver`, `SectionFile`; RF-3 `AreasTables`; RF-4 y RF-5 `AreaMeasure`; RF-6 `AreaMeasure` y geología; RF-7 `PlatformMeasure`; RF-8 a RF-10 `CoronationMeasure`; RF-11 `AreasListing`; RF-12 a RF-14 capa CAD.
