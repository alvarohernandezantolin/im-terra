# Plan 039 — Cubicación por segmento

**Spec:** [`spec_039.md`](spec_039.md) (Aprobada 27/11/2026) · **Estado:** Hecha con reservas (27/11/2026) · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Un módulo pequeño del núcleo, `IMTerra.Core/Cubication/`, que parte de las áreas por PK de la 038 (`AreasSegment.Build` y `AreaMeasure`) y les aplica el cálculo de volúmenes de tcpMDT (áreas medias o prismatoide, acumulado con volúmenes de partida, tipo normal o acumulado, por lados). Dos comandos finos de CAD (`ITSEGCUBICAR`, `ITSEGVOLUMENES`) y una sonda cierran la parte visible. No cambia ningún formato.

## Módulos
| Módulo | Qué hace | RF |
|---|---|---|
| `Areas/AreaMeasure.cs` (ampliado) | Además del total, separa el desmonte, el terraplén y la tierra vegetal **a izquierda y derecha del eje** (`ProfileAreas.CutLeft/CutRight/…`) y la anchura de huella bajo desmonte y bajo terraplén. El total no cambia | 1, 4, 5 |
| `Cubication/CubicationCalc.cs` | `VolumeMethod {AverageAreas, Prismatoid}`, `CubicationOptions` (método, volúmenes de partida, factores, superficie mínima) y `Volume(L, S1, S2, method)`; `Build(pks, profiles, options)` devuelve filas por PK con superficies, volumen de tramo y acumulado, por lados y los totales | 1, 2, 4 |
| `Cubication/CubicationTables.cs` | Las dos tablas: **Listado de Cubicación** (normal, acumulado, por lados) y **Listado de Volúmenes** (por tramo con Veg.Des, Veg.Ter, Cajeo, desbroce y pie de totales) | 3, 4, 5 |
| `Cubication/CubicationListing.cs` | Texto con el formato de tcpMDT (§54), CSV y `ListingTable` de cada variante | 7 |
| `Cubication/CubicationSegment.cs` | Une todo con un `.ITSEG` (`AreasSegment.Build`: PK, perfiles, terreno del `.TRA`, avisos; recorte por PK inicial y final) | 6 |
| `src/IMTerra/Commands/CubicationCommands.cs`, `UI/CubicationSettings.cs`, `UI/PreviewsCubication.cs`, `Cad/CubicationProbe.cs` | Comandos `ITSEGCUBICAR` e `ITSEGVOLUMENES` con opciones y vista previa, sonda `ITPRUEBACUBICA`; entradas de `Plugin.cs`, botones (+2), README y `MenuTests` (27 botones, 185 en total) | 8, 9 |

## Decisiones técnicas
- **T-1 Superficies = las de la 038.** El Listado de Cubicación muestra las áreas del Listado de Áreas (con factores y superficie mínima ya aplicados, §54); los volúmenes se calculan sobre esas áreas ya factorizadas, que es lo que hace tcpMDT (29,508 en el PK 0 y volumen 139,924 al PK 5). Alternativa descartada: aplicar el factor al volumen al final (daría las mismas cifras con áreas medias, pero no con prismatoide, donde la raíz sí depende de la superficie factorizada).
- **T-2 Cálculo con los PK redondeados al milímetro** (como en 032b2 y 038, §50). 
- **T-3 Por lados.** Se parte cada perfil en el eje (x = 0) y se mide cada lado por separado; **la superficie mínima por tramo elemental se aplica antes de partir en el eje** (como el total), para que izquierda + derecha = total. Si el oráculo por lados obliga a otra regla (mínimo por lado), se ajusta y se declara en la validación. [APP §54]
- **T-4 Tierra vegetal.** T.Vegetal = espesor × anchura de la huella; Veg.Des = espesor × (anchura − base del terraplén); Veg.Ter = espesor × base del terraplén; Superficie de Desbroce = anchura de la huella × distancia. Sin oráculo (D-4). Cajeo = 0.
- **T-5 Valores por defecto.** Factores 1 y 1 (los del manual) y superficie mínima 0,2 (la de tcpMDT, igual que la 038); las pruebas con Ejemplo10 usan 1,1 y 0,9 (D-2). 
- **T-6 Intervalo parcial.** El PK inicial y final recortan la lista como en `PavementSegment.Pks`; el primer PK de la lista no tiene volumen de tramo y el acumulado empieza en los volúmenes de partida.

## Riesgos
1. **Por lados:** la regla de la superficie mínima por lado puede no coincidir con el oráculo (T-3); se resuelve en el test con los datos de `cubica_lados_am_ej10.txt`.
2. **Último PK:** el volcado de la 038 no trae el perfil del PK 507,067; los listados completos se contrastan hasta el PK 505 y el último tramo con el perfil repetido (≈ 0,5 m³ de diferencia, declarado).
3. **Redondeo de los PK** del listado (3 decimales): tolerancias como en la 038.
4. **Sin oráculo:** tierra vegetal, volúmenes de partida y factores distintos de los de fábrica.
5. **AutoCAD** no probado.

## Estrategia de pruebas
- **`CoreTests`** (nuevo `CubicationTests.cs`): (a) los 115 perfiles del volcado (reutilizados de `AreasTests`) frente a `cubica_normal_am_ej10.txt`, `cubica_normal_prisma_ej10.txt`, `cubica_acum_am_ej10.txt`, `cubica_lados_am_ej10.txt` y `volumenes_ej10.txt`; (b) casos construidos de resultado analítico: volumen de dos PK por los dos métodos, prismatoide con superficie 0, volúmenes de partida, tierra vegetal repartida entre desmonte y terraplén, perfil en desmonte y en terraplén, un lado vacío; (c) propiedades (suma de tramos = acumulado, izquierda + derecha = total, prismatoide ≤ áreas medias con áreas crecientes); (d) textos, CSV y `ListingTable` de las cinco variantes; (e) `CubicationSegment` sobre Ejemplo10 (eje y rasante reales), errores y 10 000 PK en ≤ 5 s.
- **BricsCAD V25** (Completa y Mínima) y sonda `ITPRUEBACUBICA` con los dos listados, errores y vistas previas; AutoCAD sin probar.
- `MenuTests`: panel «Segmentos» de 27 botones y 185 en total.

## Dependencias y cambios de formato
- Sin dependencias nuevas ni cambios de formato de fichero.
- Configuración: sección opcional `Cubicacion` de `config.xml` (solo campos nuevos).

## Cobertura de RF
RF-1 `CubicationCalc` y `AreaMeasure`; RF-2 `CubicationCalc`; RF-3 y RF-4 `CubicationTables`; RF-5 `CubicationTables`; RF-6 `CubicationSegment`; RF-7 `CubicationListing`; RF-8 y RF-9 capa CAD.
