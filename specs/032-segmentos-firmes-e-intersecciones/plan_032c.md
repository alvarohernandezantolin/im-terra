# Plan interno 032c — Unidades de obra: asignación, informe, consumos y emisiones, presupuesto y BC3

**Estado:** Aprobado (26/11/2026) · **Spec:** `spec_032c.md` (Aprobada 26/11/2026) · **Sin código en este documento.**

## 1. Resumen de la solución
Un módulo nuevo `IMTerra.Core/WorkUnits/` (sin CAD) con tres piezas: **bases** (lector BC3 y lector ACV), **modelo de asignación** (código + medición + densidad + dotación + complementarias, con su texto de ida y vuelta) y **cálculo** (filas del informe, consumos, presupuesto, exportación BC3). Las capas de firme llevan sus asignaciones en el `.ITSEC` (líneas opcionales) y las entidades en datos extendidos; la medición geométrica de las capas sale de `PavementMeasure`/`PavementMediciones` de la 032b. La capa CAD añade cuatro comandos y el botón de `ITFIRMECAPAS`. Si el tamaño lo exige, la spec permite partir en 032c1 (todo menos RF-4, RF-6 y RF-11) y 032c2.

## 2. Módulos
### 2.1 Núcleo (`IMTerra.Core`, sin CAD)
| Módulo | Contenido | RF |
|---|---|---|
| `WorkUnits/Bc3File.cs` (nuevo) | `PriceBase` desde un `.bc3` (cp1252): registros `~V` (propietario, versión), `~K` (decimales), `~C` (código, unidad, resumen, precio, fecha, tipo), `~D` (padre, hijos con factor y rendimiento) y tolerancia a `~T`, `~M`, `~L` y los demás; códigos de capítulo con `#`; `PriceConcept` con `Code, Unit, Summary, Price, Type, Chapter` (capítulo calculado con la jerarquía `~D`); `Find(code)`, `Search(text)`; errores con el número de línea. | RF-1 |
| `WorkUnits/AcvFile.cs` (nuevo) | `AcvBase` desde `acv.csv` (punto y coma, punto decimal): seis factores por código; `Find(code)`. | RF-2 |
| `WorkUnits/WorkUnitAssignment.cs` (nuevo) | `WorkUnitUse { Code, Measure, Density, Dotation, ApplyTo }`, `WorkUnitAssignment { Principal, Complementary[] }`, `WorkUnitMeasure` (Volume, TopSurface, BottomSurface, Length, Unit) y su **texto** de ida y vuelta (`code,medición,densidad,dotación` y complementarias separadas por `~`), con validación (código no vacío, factores finitos y > 0, sin los separadores del fichero). | RF-3 |
| `Section/TypicalSection.cs`, `Segment/SectionFile.cs` (cambio pequeño) | `PavementLayer.Assignment`; líneas opcionales `uo_izquierda=` y `uo_derecha=` con la misma estructura por vector (`\|`) y capa (`;`) que `capas_*`; **un `.ITSEC` sin ellas se lee y se escribe sin cambios**. | RF-4 |
| `WorkUnits/WorkUnitMeasures.cs` (nuevo) | Medición geométrica de una capa de un vector por tramo: volumen, superficie superior e inferior (ancho horizontal × distancia), longitud y unidad, desde `PavementGeometry`; para entidades: longitud de una polilínea (lista de vértices) y 1 por bloque. | RF-5, RF-6 |
| `WorkUnits/WorkUnitReport.cs` (nuevo) | `ReportRow` (Capítulo, Unidad Obra, Código, Descripción, Med. Geométrica, Ud.Medición, Densidad, Dotación, Total, Unidad, precio, factores ACV); `Build(entradas, PriceBase, AcvBase)` con una fila por asignación (principal y complementarias); consumos = Total × factor; presupuesto = precio × Total con subtotales por capítulo y total general. | RF-7, RF-8, RF-9 |
| `WorkUnits/WorkUnitListings.cs` (nuevo) | `ListingTable`, texto y CSV de los tres informes (con las cabeceras del manual). | RF-7 a RF-9 |
| `WorkUnits/Bc3Writer.cs` (nuevo) | Exporta el presupuesto a FIEBDC-3/2012 (`~V`, `~K`, `~C` raíz, capítulos, conceptos, `~D` con rendimiento y `~M` de mediciones); se vuelve a leer con `Bc3File`. | RF-9 |
| `WorkUnits/WorkUnitFiles.cs` (nuevo) | Ruta de las bases (`Config\es\BIM` de MDT si existe; si no, ninguna y los códigos se escriben a mano). | RNF-1 |
### 2.2 CAD / UI (`src/IMTerra`, fuentes compartidas)
| Módulo | Contenido | RF |
|---|---|---|
| `Cad/WorkUnitService.cs` (nuevo) | Lectura y escritura de la asignación en datos extendidos `IMTERRA_UO` de línea, polilínea, polilínea 3D y bloque; recogida de las entidades con asignación y de su longitud. | RF-5, RF-10 |
| `Commands/WorkUnitCommands.cs` (nuevo) | `ITUOASIGNAR` (designa entidades; cuadro con buscador de la base, medición, densidad, dotación y complementarias; opción de quitar), `ITUOINFORME`, `ITUOCONSUMOS` e `ITUOPRESUPUESTO` (segmento `.ITSEG` con rango e intervalo como `ITFIRMEMEDIR` y casilla «Entidades del dibujo»; salida en pantalla, texto o CSV; el presupuesto también a BC3). | RF-10 |
| `UI/WorkUnitSettings.cs`, `UI/WorkUnitForm.cs`, `UI/PreviewsWorkUnit.cs` (nuevos) | Opciones de los comandos y su sección `UnidadesObra` de `config.xml`; cuadro de asignación y buscador de la base; vista previa con una fila de ejemplo de cada informe. | RF-10, RF-12 |
| `UI/PavementLayersForm.cs`, `Core/Pavement/PavementLayersModel.cs` (cambio) | Columna y botón «Unidades de obra…» por capa en el cuadro de `ITFIRMECAPAS`. | RF-11 |
| `Plugin.cs`, `CommandTable.cs`, `README.md`, `Cad/WorkUnitProbe.cs` | `ITAYUDA`, botones (panel Segmentos o uno nuevo «Unidades de obra»), fila del README, cuentas de `MenuTests` y sonda `ITPRUEBAUO`. | RF-12 |

## 3. Decisiones de diseño (con alternativa descartada)
1. **Modelo y formatos propios** (D-1); *descartada:* intentar escribir en `.SEG/.SCC` (binarios).
2. **La asignación es texto** (una cadena por capa o entidad) con separadores prohibidos en los códigos; sirve igual en `.ITSEC` y en datos extendidos y se prueba sin CAD.
3. **El lector BC3 es tolerante y solo lee lo que necesita** (conceptos, jerarquía, precios); *descartada:* un lector completo de FIEBDC (mediciones, pliegos, textos largos).
4. **Capítulo de una unidad** = el concepto padre (en `~D`) cuyo código acaba en `#`, el más cercano a la raíz que no sea la raíz; sin padre, «Sin capítulo».
5. **Presupuesto = Total × precio** con el Total de la fila (medición × densidad × dotación), como el manual; el precio es el de la base (no se edita).
6. **El BC3 exportado es mínimo pero válido** (raíz, capítulos, conceptos y descomposición con rendimiento = Total); se comprueba releyéndolo.
7. **Mediciones de capas con PK redondeados al milímetro** como en `PavementMediciones` (misma regla de distancias).
8. **Sin material de solape ni taludes ni `.MT`** (D-3).

## 4. Orden de trabajo (detalle en `tasks_032c.md`)
T0 datos de prueba (base BC3 y ACV sintéticas y las reales si hay MDT) → T1 lector BC3 → T2 lector ACV → T3 modelo de asignación y texto → T4 `.ITSEC` con asignaciones → T5 medición de capas y entidades → T6 informes y consumos → T7 presupuesto y BC3 → T8 listados → T9 datos extendidos y `ITUOASIGNAR` → T10 comandos de informes → T11 botón en `ITFIRMECAPAS` → T12 integración y sonda → T13 validación y `specs/`.

## 5. Estrategia de pruebas
| Prueba (`CoreTests`, `TestWorkUnit…`) | Oráculo / propiedad | RF |
|---|---|---|
| `Bc3Real` | `BPDGC_nov2016.bc3` y `BCCA_2017_v1.0.bc3` sin errores; `202.0020` = «CEMENTO PARA ESTABILIZACIÓN DE SUELOS…», 67,15, t; capítulos conocidos; 3,5 MB ≤ 3 s (se salta sin MDT) | RF-1 |
| `Bc3Small` | base sintética: capítulos anidados, precios, registros desconocidos, errores con línea | RF-1 |
| `AcvReal` / `AcvSmall` | `acv.csv`: seis factores de `202.0020` y `211.0000`; ficheros mal formados | RF-2 |
| `WorkUnitText` | ida y vuelta del texto de asignación; separadores; factores no válidos | RF-3 |
| `WorkUnitSectionFile` | `.ITSEC` con y sin asignaciones; un `.ITSEC` antiguo idéntico byte a byte | RF-4 |
| `WorkUnitMeasures` | volumen, superficies y longitud de las capas de Ejemplo10 = `PavementMeasure`/`PavementMediciones`; longitud de polilíneas y bloque | RF-5, RF-6 |
| `WorkUnitReport` | Total = medición × densidad × dotación; consumos = Total × factor; sin ACV no hay fila de consumos; presupuesto con subtotales y total; principal y complementarias | RF-7 a RF-9 |
| `WorkUnitBc3Writer` | el BC3 escrito se relee: capítulos, conceptos, precios y total | RF-9 |
| `WorkUnitListings` | cabeceras, texto y CSV | RF-7 a RF-9 |
| Sonda `ITPRUEBAUO` (BricsCAD V25) | asignación a una entidad real (datos extendidos), informes y BC3 con la base de MDT; recorrido manual de los cuadros | RF-5, RF-10 a RF-12 |

## 6. Riesgos
1. **Sin oráculo de tcpMDT** (D-2): los informes siguen el manual; reserva declarada.
2. **BC3 aceptado por los programas de presupuestos:** solo se comprueba con el lector propio y las bases de MDT.
3. **Tamaño:** el módulo, cuatro comandos y el cuadro de capas son muchos cambios; punto de corte natural tras T9 (032c1).
4. **Cambio del `.ITSEC`:** cubierto con la prueba de ida y vuelta de los ficheros anteriores.
5. **Datos extendidos y copias de entidades:** una entidad copiada copia su asignación (esperado); sin prueba especial.
6. **BricsCAD y el puente LISP:** la sonda evita depender del puente en la medida de lo posible.

## 7. Cobertura de requisitos
RF-1 (T1) · RF-2 (T2) · RF-3 (T3) · RF-4 (T4) · RF-5, RF-6 (T5, T9) · RF-7 a RF-9 (T6, T7, T8) · RF-10 (T9, T10) · RF-11 (T11) · RF-12 (T12). RNF-3 (10 000 filas ≤ 2 s) se mide en T6.

## 8. Dependencias, formatos y configuración
Sin dependencias nuevas. Formatos: líneas opcionales `uo_*` del `.ITSEC` y datos extendidos `IMTERRA_UO` (aprobados, D-4). Configuración: sección nueva `UnidadesObra` en `config.xml` (rutas de la base BC3 y de la ACV y opciones de los comandos), solo campos nuevos.
