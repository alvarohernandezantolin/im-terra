# Plan interno 007 — Plataformas y taludes: sección tipo, terreno modificado y superficie de proyecto

**Estado:** Hecha con reservas (23/11/2026)

## Enfoque
Núcleo puro en `src/IMTerra.Core/Section/` (net46 + net8.0, sin CAD, C# 8 sin ValueTuple) que reutiliza `PlanAxis`/`AxisQuery` (eje), `GradeLine`/`GradeQuery` (rasante), `PerFile`/`SobFile`/`TraFile` (020), `Alignment.Sample` + `ISurface` (terreno, como `ITPERTRANS`) y `TriMesh`/`SurfaceBuilder` (superficie). La capa CAD sigue el patrón de las 006: servicio, comandos con cuadro y vista previa, cinta/menú/`ITAYUDA`/README, sonda en BricsCAD. **Pruebas primero con el oráculo de tcpMDT** (`_pruebas\sec007\modif_firme_rasante.TRA` y `modif_tierra_rasante.TRA`) y casos sintéticos con resultado analítico.

## Geometría del cálculo (de §34; se valida en T0–T3)
Por PK y lado (`s = −1` izquierda, `+1` derecha; `x` = desplazamiento al eje, `z` = cota):
1. **Plataforma:** `x0 = 0`, `z0` = cota de la rasante en el PK (`GradeQuery`). Cada vector `i` (carril, arcén, berma) avanza `DX_i (+ sobreancho si es carril)` con pendiente `p_i` (%/100, positiva si sube hacia fuera): `z_i = z_{i−1} + p_i·DX_i`. Carril y arcén toman el peralte del `.PER` (o el bombeo) y la berma su pendiente fija (en Solera 2 %, 2 % y 4 %). Códigos `0, 30, 45, 48`.
2. **Subrasante:** recta `zs(x) = z0 − e − q·|x|` (espesor `e`, pendiente `q` = 4 %).
3. **Pie de firme (`80`):** desde el borde `(xb, zb)` baja el talud de firme `f` (x/y): `x = xb + f·t`, `z = zb − t`; se corta con la subrasante: `t = (zb − zs(xb)) / (1 − f·q)`.
4. **Talud:** desde el pie `(xp, zp)`, con la pendiente `m` (x/y) de la tabla (desmonte hacia arriba, terraplén hacia abajo): `z = zp ± (x − xp)/m`. Se resuelve contra la polilínea del terreno del PK (primera intersección con `x > xp`); el sentido se decide con el terreno junto al pie (por encima o por debajo); la altura para elegir la fila de la tabla es la distancia vertical pie–terreno (iterativa si la tabla tiene varias filas). Códigos `139` (desmonte) y `119` (terraplén).
5. **Terreno que corta el talud de firme antes del pie** (PK 5, izquierda): vértices `80,99` (el corte) y `100` (el terreno sobre él).
6. Si la intersección no existe dentro de `MaxDistance`: aviso (PK, lado, motivo) y la sección acaba en el último punto.

## Módulos (núcleo)
| Fichero | Contenido | RF |
|---|---|---|
| `Section/TypicalSection.cs` | `PlatformVector` (tipo, DX, pendiente %, peraltable), `SlopeTable` (altura → x/y), `TypicalSection` (vectores por lado, firme, subrasante, cuneta, tablas, distancia máxima) y `Validate()` | RF-1 |
| `Section/SectionParameters.cs` | Peralte y sobreancho por PK y lado: bombeo fijo o `.PER`/`.SOB` interpolados | RF-2 |
| `Section/SectionGeometry.cs` | Intersecciones recta–polilínea y recta–recta, interpolación en la polilínea del terreno | RF-4, RF-5 |
| `Section/SectionSolver.cs` | `Solve(sección, pk, z0, parámetros, terreno)` → `ProjectSection` (puntos con desplazamiento, cota y código; avisos); plataforma, subrasante, pie de firme, cuneta, talud, casos especiales | RF-3 a RF-6 |
| `Section/SectionPks.cs` | Lista de PK (intervalo + PK singulares del eje, la rasante, el `.PER` y el `.SOB`, con los duplicados a 1 mm) | RF-7 |
| `Section/SectionTra.cs` | `ProjectSection` ⇄ `TraDocument` (códigos de tcpMDT en la última columna) y lectura del terreno de un `.TRA` | RF-8 |
| `Section/SectionPlan.cs` | Puntos 3D en planta de cada código (con `AxisQuery`) y polilíneas por código | RF-8, RF-9 |
| `Section/SectionSurface.cs` | `TriMesh` de la superficie de proyecto uniendo transversales consecutivas por código, con líneas de rotura | RF-8 |
| `Section/SectionReport.cs` | Resumen de avisos (taludes que no cortan, PK y lado) y listado | RF-6, RF-11 |

## Módulos (CAD)
- `Cad/SectionService.cs`: leer el eje (polilínea de la 006 o `.EJE`) y la rasante (polilínea de la 006c o `.RAS`); terreno por `ISurface` (muestreo del transversal con `Alignment.Sample` + roturas) o `.TRA`; dibujar planta (polilíneas 3D por código en capas `SEC-<código>`), transversales (reutiliza `ProfileDrawer.DrawSections` con el terreno y el proyecto como dos «superficies») y superficie de proyecto (reutiliza el dibujo de superficies de la 005).
- `Commands/SectionCommands.cs`: `ITSECPLANTA`, `ITSECDIBUJAR`, `ITSECSUPERFICIE`, `ITSECEXPORTAR` con `Run*` internos; una transacción por comando.
- `UI/SectionSettings.cs`: `SectionOptions` común (rutas de eje, rasante, terreno, `.PER`, `.SOB`; intervalo; vectores de plataforma por lado con sus anchos y pendientes; firme; cuneta; tablas de taludes en texto «altura:x/y;…») y opciones de cada comando; sección `Sections` de `config.xml`.
- `UI/PreviewsSection.cs`: vista previa con una sección de muestra: plataforma, firme, subrasante, pie de firme, talud en desmonte a un lado y en terraplén al otro, y el terreno.
- `Cad/SectionProbe.cs`: `ITPRUEBASEC` (informe en `ITCP_PRUEBA_SALIDA`, `secciones_probe.txt`).
- Ediciones: `Settings.cs`, `Previews.cs`, `CommandTable.cs` (panel «Secciones», 4 botones; 113 en total en `MenuTests`), `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/pruebas-bricscad.md`, `tests/CoreTests/Program.cs`.

## Decisiones técnicas y alternativas descartadas
1. **Resolver por geometría analítica contra la polilínea del terreno** (intersección de la recta del talud con cada segmento del transversal): exacto y sin iterar, salvo la elección de fila de la tabla por altura (se itera 3 veces). *Descartado:* muestreo y bisección (menos preciso en los saltos).
2. **Terreno del PK = transversal exacto de la TIN** (`Alignment.Sample` con aristas) en vez de un muestreo regular: es lo que dibuja `ITPERTRANS` y coincide con los vértices del `.TRA` de tcpMDT.
3. **Códigos de punto de tcpMDT en la sección** y no una estructura propia: el mismo resultado sirve para el `.TRA`, la planta y la superficie (D-F).
4. **Sin guardar el resultado en el dibujo** (D-E): cada comando recalcula desde las entradas, que son ficheros y la configuración.
5. **Sección tipo en `config.xml`** (D-D): sin `.SCC`. *Descartado:* un fichero propio de sección (más formatos que mantener) y el `.SCC` (binario sin descifrar).
6. **Superficie de proyecto por bandas entre transversales consecutivas** con los puntos del mismo código: en curvas cerradas puede cruzarse; se avisa y se limita el ángulo (casos límite de la spec).
7. **PK del resultado:** primero se deduce la regla del oráculo (T0); si no se puede, se usa «cada intervalo más los PK singulares» con tolerancia al comparar por PK.

## Estrategia de pruebas (primero)
`tests/CoreTests/SectionTests.cs`, `SectionSolverTests.cs`, `SectionOracleTests.cs`:
- **Oráculo:** con `Solera.EJE`, `Solera.RAS`, `Solera.SUP` (transversal exacto de la TIN), `solera.PER` y `Solera.SOB` de `Ejemplo11` (`ITCP_EJEMPLOS25`) y la sección de §34, el cálculo reproduce `modif_firme_rasante.TRA` (92 PK, 1 011 puntos, mismos códigos, a ≤ 5 mm) y `modif_tierra_rasante.TRA` (`ITCP_PRUEBAS25`); se omiten con aviso si faltan.
- **Casos analíticos:** plano inclinado (talud que corta en un punto conocido), ladera (desmonte a un lado y terraplén al otro), cono (talud circular), simetría con peralte 0, altura que cambia de fila de la tabla, talud que no corta, terreno ausente a un lado, terreno por encima de la plataforma, terreno que corta el talud de firme.
- **Propiedades:** `z` de cada vector = `z0 + Σ p_i·DX_i`; el pie de firme está sobre la subrasante; continuidad; suma de DX = ancho; códigos en orden de desplazamiento; resultado idéntico al leer y escribir el `.TRA`.
- **Superficie:** malla cerrada y válida (sin triángulos de área 0, orientación coherente) para un tramo recto y para uno en curva.
- **Rendimiento (RNF-2):** 5 000 transversales sobre 100 000 puntos de terreno ≤ 5 s.
En BricsCAD V25: `ITPRUEBASEC` y un comando con su cuadro; un solo `U` por comando (desde la interfaz).

## Fases e hitos (commits en `desarrollo_samuel`)
1. T0 Esqueleto y pruebas del oráculo (rojas) + análisis de los PK del `.TRA` → T1 modelo de sección, parámetros (`.PER`, `.SOB`) y plataforma (RF-1 a RF-3).
2. T2 Subrasante y pie de firme (RF-4). T3 Taludes, terreno y casos especiales (RF-5, RF-6). T4 PK y sección de proyecto completa contra el oráculo (RF-7). T5 `.TRA`, planta y superficie (RF-8).
3. T6 Ajustes y servicio CAD (RF-10). T7 Comandos y cuadros con vista previa (RF-9, RF-11). T8 Cinta, menú, `ITAYUDA`, README. T9 Sonda `ITPRUEBASEC` y recorrido en BricsCAD. T10 Validación y `pr_007.md`.

## Riesgos
- **Regla de los PK del `.TRA`** (92 PK, duplicados a 1 mm): se analiza en T0; si no se deduce, se valida por PK comunes.
- **Tabla de taludes por altura sin observar** y **cunetas sin observar**: diseño propio según el manual; se documentan como diferencias y se anota la observación corta pendiente.
- **Caso `80,99`/`100`** deducido de un solo PK; se prueba con él y con un caso sintético.
- **Curvas cerradas:** cruce de taludes entre transversales; se avisa.
- **Superficie con curvas y clotoides:** tamaño (muchos transversales); límite de triángulos con aviso.
- **Terreno de un `.TRA`** (en vez de una superficie): solo vale en los PK del fichero.
- **net46:** sin tuplas ni `Span`; clases.
- **AutoCAD sin probar** (solo API común; lo prueba Álvaro).

## Criterios de salida
Los de la spec (oráculo, casos sintéticos, propiedades, sonda en BricsCAD, compila en V25 completa y mínima), con `CoreTests` sin fallos nuevos sobre los 11 conocidos.
