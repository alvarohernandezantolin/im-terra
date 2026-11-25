# Tareas internas 007 — Plataformas y taludes: sección tipo, terreno modificado y superficie de proyecto

**Estado:** Hecha con reservas (23/11/2026)
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel`. Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los 11 conocidos) y marcar aquí. **Si el oráculo no se reproduce a 5 mm: parar y consultar a Samuel.**

## T0 — Esqueleto, oráculo y análisis de los PK (rojas)
- [x] T0.1 Tipos vacíos de `TypicalSection`, `PlatformVector`, `SlopeTable`, `ProjectSection`, `SectionSolver` y `SectionParameters` en `IMTerra.Core/Section/` (compila en net46 y net8.0). (RNF-1)
- [x] T0.2 `tests/CoreTests/SectionOracleTests.cs`: lectura de `modif_firme_rasante.TRA` y `modif_tierra_rasante.TRA`, la sección de §34 y la comprobación global (92 PK, 1 011 puntos, códigos, ≤ 5 mm); omitir con aviso si faltan las carpetas. (Criterio 1)
- [x] T0.3 Análisis de los PK del oráculo (cada 5 m, qué vértices del eje, la rasante, el `.PER` y el `.SOB`, y los duplicados a 1 mm) y su regla en un test verde. (RF-7)

## T1 — Modelo, parámetros y plataforma
- [x] T1.1 `TypicalSection` con vectores por lado, firme, cuneta y tablas, y `Validate()` (DX > 0, espesores, tablas ordenadas). (RF-1)
- [x] T1.2 `SectionParameters`: bombeo fijo o `.PER`/`.SOB` interpolados por PK y lado; los extremos del fichero para PK fuera. (RF-2)
- [x] T1.3 Plataforma de un PK (eje a la cota de rasante, vectores con su pendiente y sobreancho, códigos 0/30/45/48); el PK 0 y el 358,332 del oráculo. (RF-3) Commit.

## T2 — Subrasante y pie de firme
- [x] T2.1 Subrasante por pendiente y pie de firme (código 80) como intersección del talud de firme con la subrasante; PK 0 del oráculo a 1 mm. (RF-4)
- [x] T2.2 Nivel *Tierra* (subrasante en vez de plataforma) contra `modif_tierra_rasante.TRA` en los PK sin talud. (RF-4) Commit.

## T3 — Taludes y terreno
- [x] T3.1 `SectionGeometry`: intersección recta–polilínea del terreno, interpolación y sentido (desmonte o terraplén por el terreno junto al pie). (RF-5)
- [x] T3.2 Talud desde el pie hasta cortar el terreno con códigos 139 y 119; tabla por altura (elección de fila). (RF-5)
- [x] T3.3 Casos: terreno que corta el talud de firme (`80,99` y `100`), talud que no corta, terreno ausente a un lado, terreno por encima de la plataforma; avisos con PK y lado. (RF-5, RF-6) Commit.

## T4 — Sección de proyecto completa
- [x] T4.1 `SectionPks` y `SolveAll` sobre una lista de PK con el terreno exacto de una superficie (`Alignment.Sample` + aristas); eje y rasante reales. (RF-7)
- [x] T4.2 `modif_firme_rasante.TRA` completo (92 PK, 1 011 puntos) a ≤ 5 mm y `modif_tierra_rasante.TRA`. (RF-7)
- [x] T4.3 Casos analíticos: plano inclinado, ladera, cono, transición desmonte–terraplén, simetría con peralte 0; rendimiento de 5 000 transversales. Commit.

## T5 — `.TRA`, planta y superficie
- [x] T5.1 `SectionTra`: escribir y leer el `.TRA` modificado con los códigos; ida y vuelta idéntica. (RF-8)
- [x] T5.2 `SectionPlan`: polilíneas 3D por código a lo largo del eje (con curvas y clotoides). (RF-8)
- [x] T5.3 `SectionSurface`: `TriMesh` por bandas entre transversales con roturas por código; malla válida en tramo recto y en curva. (RF-8) Commit.

## T6 — Ajustes y servicio CAD
- [x] T6.1 `SectionSettings` (sección opcional `Sections` en `Settings.cs`): rutas, vectores, firme, cuneta y tablas de taludes en texto. (RF-10)
- [x] T6.2 `SectionService`: leer el eje y la rasante (polilínea de la 006/006c o fichero) y el terreno (superficie o `.TRA`); dibujar planta, transversales (terreno y proyecto) y superficie. (RF-9, RF-10) Compila en BricsCAD V25 (completa y mínima). Commit.

## T7 — Comandos y cuadros
- [x] T7.1 `ITSECPLANTA` con cuadro y vista previa (`PreviewsSection`), una transacción. (RF-9)
- [x] T7.2 `ITSECDIBUJAR` e `ITSECSUPERFICIE`. (RF-9)
- [x] T7.3 `ITSECEXPORTAR` y el resumen de avisos de los taludes que no cortan. (RF-9, RF-11) Commit.

## T8 — Integración en la interfaz
- [x] T8.1 Panel «Secciones» en `CommandTable` (4 botones; 113 en total), `MenuTests`, `ITAYUDA` y README. (RF-9) Commit.

## T9 — Sonda y recorrido en BricsCAD
- [x] T9.1 `SectionProbe` (`ITPRUEBASEC`, informe `secciones_probe.txt`); compilar V25 completa y mínima. Commit.
- [x] T9.2 Recorrido en BricsCAD V25 (sonda y un comando con su cuadro; un solo `U` desde la interfaz); sección en `docs/pruebas-bricscad.md`. Commit.

## T10 — Validación
- [x] T10.1 `VALIDACION_007.md` (RF por RF, reservas) y `pr_007.md`; actualizar REGISTRO y ORDEN. Sin push ni PR hasta que Samuel lo diga (el PR #3 llega hasta la 006b).
