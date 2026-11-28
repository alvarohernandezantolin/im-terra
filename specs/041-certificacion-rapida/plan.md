# Plan 041 — Certificación Rápida

**Spec:** [`spec_041.md`](spec_041.md) (Aprobada 28/11/2026) · **Estado:** Hecha con reservas (28/11/2026) · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Se amplía el módulo `IMTerra.Core/Execution/` de la 040 con la parte que construye el **estado actual desde puntos medidos**: se proyectan los puntos sobre el eje, se interpola su cota por PK, se construye por PK un estado estimado (el perfil de proyecto con la plataforma a la cota medida) y se mide con `ExecutedMeasure` de la 040. Los listados reutilizan `ExecutedTable`, que gana dos columnas opcionales (Z.Teórica y Z.Medida). Un comando fino de CAD (`ITCERTRAPIDA`) y una sonda cierran la parte visible. No cambia ningún formato.

## Módulos
| Módulo | Qué hace | RF |
|---|---|---|
| `Execution/MeasuredLevels.cs` | `MeasuredLevels.FromPoints(axis, puntos, distanciaMáx)`: proyecta cada punto sobre el eje (`AxisQuery.Project`), descarta los que quedan a más de la distancia máxima, ordena por PK, promedia los de un mismo PK (< 1 cm) e interpola linealmente (`At(pk)`, NaN fuera del rango); informa de los descartados | 1, 2 |
| `Execution/CertificationWork.cs` | `CertificationOptions` (áreas, capa), `CertificationRow` (PK, Z.Teórica, Z.Medida y `ExecutedAreas`), `EstimatedState.Profile(perfil, zMedida, capa)` (polilínea de proyecto con los vértices a la cota teórica llevados a la cota medida) y `Build(pks, perfiles, niveles)`: total con factores, **ejecutada de desmonte con factor y de terraplén sin él**, falta = total − ejecutada, porcentaje | 2, 3, 4 |
| `Execution/ExecutedTables.cs` (ampliado) | `ExecutedTableRow.ZTheo` y `ZMeas` (NaN si no hay) y `CertificationTables.Surfaces/Volumes` (los volúmenes con la misma regla de áreas medias de la 040) | 4, 5 |
| `Execution/ExecutedListing.cs` (ampliado) | Texto, CSV y tabla con las columnas `Z.Teorica` y `Z.Medida` y el título «Cubicación Rápida - Listado de Superficies / Volúmenes» cuando la tabla trae cotas | 5, 7 |
| `Execution/CertificationSegment.cs` | Une todo con un `.ITSEG`, el fichero de puntos (`PointFile`) y, opcionalmente, escribe el estado estimado como `.TRA` (`TraFile.Write`); avisos de puntos descartados y de PK sin cota medida | 1, 2, 6 |
| `src/IMTerra/Commands/CertificationCommands.cs`, `UI/CertificationSettings.cs`, `UI/PreviewsCertification.cs`, `Cad/CertificationProbe.cs` | Comando `ITCERTRAPIDA` con opciones y vista previa, sonda `ITPRUEBACERT`; entradas de `Plugin.cs`, botón (+1), README y `MenuTests` (29 botones, 187 en total); `AppSettings.CertRapida` | 8, 9 |

## Decisiones técnicas
- **T-1 El modelo del estado estimado es el que cuadró en la exploración (`CertificationTests.cs`, Paso 0):** perfil de proyecto con los vértices a la cota teórica llevados a la cota medida; se mide con la regla de la 040; la ejecutada de terraplén **sin** el factor de terraplén y el desmonte con el suyo, topado por el total. Residuo medido: terraplén a ±1-2 % por PK, porcentaje a 0,55 puntos de media. [APP §56; CÓDIGO]
- **T-2 Reutilizar la 040:** `ExecutedMeasure.Measure` ya devuelve total, ejecutada y exceso; la certificación lo llama dos veces (con el factor de terraplén para el total y sin él para la ejecutada de terraplén) o añade un parámetro `FillDoneFactor`; se elige en la tarea con la prueba. Alternativa descartada: copiar la medición. [CÓDIGO]
- **T-3 Cota teórica** = cota de la capa elegida en el eje (`ProjectProfile.Vertices` con X = 0). [APP §56]
- **T-4 PK del listado** = los de `AreasSegment.Build` (intervalo + singulares), sin extrapolar fuera de los puntos. [APP §56; spec D-2]
- **T-5 Puntos:** `PointFile.Read` con el formato `N X Y Z` por defecto (`.PUN`), distancia máxima al eje configurable (5 m). [CÓDIGO; spec D-2]
- **T-6 Estado estimado como `.TRA`** con los puntos de la polilínea estimada de cada PK (no el de tcpMDT, D-4). [spec D-4]

## Riesgos
1. **Residuo del terraplén y primer PK** ya medidos; se declaran como reservas.
2. **Cota medida por encima de la teórica:** la regla de la 040 da un resultado distinto del de tcpMDT; queda sin oráculo.
3. **Puntos medidos de verdad** distintos de los sintéticos (el 50 % se construyó por interpolación).
4. **AutoCAD** no probado.

## Estrategia de pruebas
- **`CoreTests`** (nuevo `CertificationTests.cs`, a partir de la exploración): (a) lectura de `cert_sup_C.txt` y de `ptsC_eje_e50.PUN`; (b) cotas medida y teórica de las 24 filas a 0,002; (c) 24 filas frente al listado con las tolerancias de la spec (total, desmonte, terraplén por PK y suma, porcentaje); (d) casos construidos: puntos en una recta, varios puntos al mismo PK, puntos fuera de banda o del tramo, PK fuera del rango, cota medida igual a la teórica y por debajo del terreno, total 0; (e) propiedades; (f) textos, CSV y `ListingTable`; (g) `CertificationSegment` con eje y rasante de Ejemplo10, errores y 10 000 PK con 10 000 puntos en ≤ 5 s.
- **BricsCAD V25** (Completa) y sonda `ITPRUEBACERT`; Mínima solo compila; AutoCAD sin probar.
- `MenuTests`: panel «Segmentos» de 29 botones y 187 en total.

## Dependencias y cambios de formato
Sin dependencias nuevas ni cambios de formato. Configuración: sección opcional `CertRapida` de `config.xml`.

## Cobertura de RF
RF-1 y RF-2 `MeasuredLevels`; RF-3 y RF-4 `CertificationWork`; RF-5 y RF-7 tablas y listado; RF-6 `CertificationSegment`; RF-8 y RF-9 capa CAD.
