# Plan 040 — Obra ejecutada

**Spec:** [`spec_040.md`](spec_040.md) (Aprobada 27/11/2026) · **Estado:** Hecha con reservas (27/11/2026) · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Un módulo del núcleo, `IMTerra.Core/Execution/`, que parte del perfil de proyecto y del terreno original de cada PK (038, `AreasSegment.Build`) y añade un **tercer terreno**, el `.TRA` del estado actual. Por PK mide el **total** (terreno original frente a la polilínea de la capa elegida), lo **ejecutado** (terreno original frente al estado actual, acotado por el proyecto) y lo que **falta**; los volúmenes por tramos son áreas medias (039). Un comando fino de CAD (`ITOBRAEJECUTADA`) y una sonda cierran la parte visible. No cambia ningún formato.

## Módulos
| Módulo | Qué hace | RF |
|---|---|---|
| `Execution/ExecutedWork.cs` | `ExecutedOptions` (áreas, capa rasante/subrasante), `ExecutedRow` (PK, total, ejecutada y falta de desmonte y de terraplén, porcentaje) y `Build(pks, perfiles, estadosActuales)`; replica las anomalías de tcpMDT (D-2) | 1, 2, 3, 5 |
| `Execution/ExecutedTables.cs` | Totales (ejecutado, por ejecutar y porcentaje de desmonte, terraplén y total) y el **listado de volúmenes** (áreas medias por tramo, «Total» a 0) | 3, 4 |
| `Execution/ExecutedListing.cs` | Texto con el formato de tcpMDT (§55), CSV y `ListingTable` de los dos tipos | 6 |
| `Execution/ExecutedSegment.cs` | Une todo con un `.ITSEG` y un `.TRA` actual (`AreasSegment.Build`, `AreasSegment.TerrainAt` sobre el estado actual, avisos) | 1, 2, 7 |
| `src/IMTerra/Commands/ExecutedCommands.cs`, `UI/ExecutedSettings.cs`, `UI/PreviewsExecuted.cs`, `Cad/ExecutedProbe.cs` | Comando `ITOBRAEJECUTADA` con opciones y vista previa, sonda `ITPRUEBAOBRA`; entradas de `Plugin.cs`, botón (+1), README y `MenuTests` (28 botones, 186 en total) | 7, 8 |

## Decisiones técnicas
- **T-1 La regla de la superficie ejecutada se deduce primero (tarea T1.1), con un cargador de los cinco oráculos y tres hipótesis a contrastar** (la tarea no cierra hasta tener una que cuadre a 0,003 en el 0 y el 100 % y estreche el 25 y el 50 %): (a) área entre el terreno original y el actual, acotada por el proyecto, sobre todo el ancho del perfil; (b) lo mismo medido solo en la **plataforma** y contando los taludes y la cuneta como ejecutados cuando el proyecto ya los tiene a cota de terreno (pistas: con el 100 % todo vale 100 % y con el 25 % el desmonte del PK 0 sale 100 %); (c) cota teórica del PK anterior (el manual). [APP §55; REF]
- **T-2 Terreno actual como otro `.TRA`.** Se lee con `TraFile` y se interpola entre PK con `AreasSegment.TerrainAt` (aviso si falta). Alternativa descartada: pedir los mismos PK que el segmento (restringe al usuario). [CÓDIGO]
- **T-3 Capa elegida.** Rasante (`PERTRAN-FIRMESALVA`, por defecto) o subrasante (`PERTRAN-RASDEF`); las capas intermedias quedan fuera (spec). La polilínea de proyecto sale de `ProjectProfile`. [APP §55]
- **T-4 Totales.** Los de Total, Ejecutado y Falta son **la suma de las filas**, no la suma ponderada por distancia: con el 100 % la suma de los PK da 5 020,783 y 954,677 (se comprueba en la tarea). El listado de volúmenes sí pondera con las áreas medias del tramo. [APP §55]
- **T-5 Anomalías (D-2).** Desmonte del primer PK y todo el último PK ejecutados al 100 % con estados parciales; filas por debajo de la superficie mínima al 0 %. Se implementan como reglas explícitas, con una opción interna para desactivarlas en las pruebas.
- **T-6 Factores y superficie mínima** como en 038 y 039: por defecto 1, 1 y 0,2; las pruebas contra el oráculo usan 1,1 y 0,9.

## Riesgos
1. **No encontrar la regla exacta** (T-1): se declara con tolerancia (25/50 % a ≤ 5 puntos por PK, a ≤ 1 en totales) y se anota como reserva, como las demás.
2. **Estados sintéticos:** el 25 y el 50 % los construí por interpolación lineal entre el terreno original y el modificado, no son levantamientos reales.
3. **Anomalías por replicar sin entender** (PK 0 y último).
4. **AutoCAD** no probado.

## Estrategia de pruebas
- **`CoreTests`** (nuevo `ExecutionTests.cs`): (a) cargadores de `obra_sup_e0/e25/e50/e100.txt` y `obra_vol_e50.txt`; (b) 115 perfiles del volcado + los `.TRA` de los estados frente a los listados (0 y 100 % idénticos; 25 y 50 % a las tolerancias del plan); (c) casos construidos de resultado analítico: perfil plano en desmonte con el estado a la mitad, terraplén, estado por debajo del proyecto (exceso), porcentaje con total 0; (d) propiedades (ejecutada + falta = total, monotonía); (e) textos, CSV y `ListingTable`; (f) `ExecutedSegment` con eje y rasante reales, errores y 10 000 PK en ≤ 5 s.
- **BricsCAD V25** (Completa y Mínima) y sonda `ITPRUEBAOBRA`; AutoCAD sin probar.
- `MenuTests`: panel «Segmentos» de 28 botones y 186 en total.

## Dependencias y cambios de formato
Sin dependencias nuevas ni cambios de formato. Configuración: sección opcional `ObraEjecutada` de `config.xml`.

## Cobertura de RF
RF-1 a RF-3 y RF-5 `ExecutedWork`; RF-4 `ExecutedTables`; RF-6 `ExecutedListing`; RF-7 y RF-8 capa CAD.
