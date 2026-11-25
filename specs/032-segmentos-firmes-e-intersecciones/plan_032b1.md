# Plan interno 032b1 — Capas de firme, catálogo, factores y medición de capas

**Estado:** Aprobado (25/11/2026) · **Spec:** `spec_032b.md` (aprobada; este plan cubre la **032b1**: RF-1 a RF-7, RF-9 sin `ITFIRMEMEDICIONES` y RF-11) · **Sin código en este documento.**

## 1. Resumen de la solución
Las capas viven en la **sección tipo** (`PlatformVector.Layers`) y se guardan en un bloque opcional del `.ITSEC`. Un nuevo módulo `IMTerra.Core/Pavement/` calcula, para cada P.K., la **geometría de las capas** (la plataforma resuelta por `SectionSolver`, desplazada hacia abajo la profundidad acumulada y prolongada con el talud del firme), su **superficie** (polígono) y su **volumen** por P.K., con los factores de la librería de materiales, y produce el **listado**. El catálogo `firmes.cat` y los materiales `mdt.mtr` se leen de una ruta configurable. Dos comandos nuevos (`ITFIRMECAPAS`, `ITFIRMEMEDIR`) con cuadro, vista previa y sonda. El dibujo de capas y Mediciones de Firmes quedan para la 032b2.

## 2. Módulos
### 2.1 Núcleo (`IMTerra.Core`, sin CAD)
| Módulo | Contenido | RF |
|---|---|---|
| `Section/TypicalSection.cs` (cambio) | `PlatformVector.Layers` (lista de `PavementLayer {Name, Material, Thickness}` de arriba abajo, vacía por defecto); `TypicalSection.Validate` comprueba capas (RF-2). El talud exterior de las capas es `FirmRatio`. | RF-1, RF-2 |
| `Pavement/PavementLayers.cs` (nuevo) | `PavementLayer`, `PavementCheck.Validate(section)` (espesores > 0, suma ≤ `FirmThickness` con el mensaje del manual, solo carril/arcén/berma). | RF-1, RF-2 |
| `Segment/SectionFile.cs` (cambio) | Bloque opcional: líneas `capas_izquierda=` y `capas_derecha=` con **un vector por campo separado por `\|`** (mismo orden que `izquierda=`/`derecha=`) y las capas de cada vector como `nombre,abrev,espesor;…` (vacío = sin capas). Ausentes = comportamiento actual; escritura idéntica a la actual si no hay capas. | RF-1 |
| `Pavement/MtrFile.cs` (nuevo) | `MaterialLibrary` desde `mdt.mtr`: `color,compactación,esponjamiento,nombre,abreviatura`; búsqueda por abreviatura y por nombre. | RF-3 |
| `Pavement/CatFile.cs` (nuevo) | `FirmCatalog` desde `firmes.cat`: `*Normativa: …` y filas `código,abrev espesor,…`; `Apply(code, library, vector)` → capas con su nombre de material. | RF-3 |
| `Section/SectionSolver.cs` (cambio pequeño) | `SectionSolver.Platform(...)`: puntos de la plataforma (códigos 30, 45, 48 y eje) de un P.K. sin el terreno ni los taludes; `Solve` lo reutiliza. | RF-4 |
| `Pavement/PavementGeometry.cs` (nuevo) | `Layers(section, platformPoints)` → por vector y capa: línea superior e inferior (la plataforma bajada la profundidad acumulada y prolongada a cada extremo `FirmRatio × profundidad`) y polígono; `Lines(...)` para el dibujo de la 032b2. | RF-4 |
| `Pavement/PavementMeasure.cs` (nuevo) | Para una lista de P.K.: superficie de cada capa (fórmula del polígono), volumen por P.K. (superficie × distancia al siguiente; áreas medias; prismatoide), volumen con el factor de esponjamiento del material, totales por capa y por material; opciones (rango, intervalo, filtro de vectores: todos o solo carril-arcén-berma). | RF-5, RF-6 |
| `Pavement/PavementListing.cs` (nuevo) | `ListingTable` por P.K. y por material, con totales y «Volumen Total»; CSV y texto por `ListingCsv/ListingText`. | RF-7 |
| `Pavement/PavementFiles.cs` (nuevo) | Rutas configurables del catálogo y los materiales (por defecto `Config\es\Secciones` de MDT si existe). | RF-3 |
### 2.2 CAD / UI (`src/IMTerra`, fuentes compartidas)
| Módulo | Contenido | RF |
|---|---|---|
| `Commands/PavementCommands.cs` | `ITFIRMECAPAS` (abre un `.ITSEC`, edita las capas con el cuadro, guarda con `.BAK`) e `ITFIRMEMEDIR` (segmento `.ITSEG`: P.K. inicial y final, intervalo, vectores, listado por P.K. o por material; salida en pantalla, texto o CSV). | RF-9 |
| `UI/PavementLayersForm.cs` | Ventana modal con la tabla de capas por vector (nombre, material, espesor), «Aplicar sección del catálogo», materiales y factores, y comprobación en línea (RF-2). | RF-9 |
| `UI/PavementSettings.cs`, `UI/PreviewsPavement.cs` | Opciones de `ITFIRMEMEDIR` y de las rutas del catálogo (sección nueva `Firmes` de `config.xml`, solo campos nuevos); vista previa del cuadro con un firme de tres capas y la medida del P.K. | RF-9, RF-11 |
| `Plugin.cs`, `CommandTable.cs`, `README.md`, `Cad/PavementProbe.cs` | `ITAYUDA`, botones (panel Segmentos), fila del README, cuentas de `MenuTests` y sonda `ITPRUEBAFIRME`. | RF-11 |

## 3. Decisiones de diseño (con alternativa descartada)
1. **Capas por vector dentro de `PlatformVector`** (decisión D-1). *Descartada:* una lista de capas aparte de la sección (se desincronizaría al insertar o borrar un vector).
2. **Capa = región entre dos copias de la plataforma bajadas la profundidad acumulada**, con prolongación horizontal en los extremos = `FirmRatio` × profundidad; reproduce las líneas y las superficies del oráculo [APP §49.2]. Con vectores de pendiente distinta cada capa sigue a su vector (regla del manual, reserva D-6). *Descartada:* medir capas horizontales (no sirve con bombeo).
3. **Cabeza del firme = rasante del eje** (en el oráculo la cabeza está a 0,67 sobre la subrasante): se confirma con `SectionSolver` en el plan de pruebas; si no coincidiera, se declara.
4. **Volumen = superficie × distancia al P.K. siguiente** en todas las capas (D-2), con el último P.K. a 0 y los P.K. del segmento: intervalo configurable más los singulares del eje, de la rasante y del `.PER`; opciones de áreas medias y prismatoide.
5. **Factor de esponjamiento del material** para la 5.ª columna (el manual dice «esponjamiento» para esta medición); la compactación se guarda en el modelo para la 032c. *Reserva:* los factores del oráculo (0,986 / 0,958 / 0,928) no están en `mdt.mtr`, así que la comparación de esa columna se hace aplicando los factores del oráculo.
6. **Catálogo y materiales por ruta configurable** (D-7): `PavementFiles.Resolve` busca `Config\es\Secciones` de MDT; sin ficheros, `ITFIRMECAPAS` funciona a mano y los tests de catálogo se saltan.
7. **Formato del `.ITSEC` opcional** (D-8): un `.ITSEC` sin las líneas de capas se lee y se escribe sin cambios (prueba de ida y vuelta de los ficheros existentes).
8. **Mezcla B.** se calcula con la misma regla (D-6); el oráculo de volúmenes de Mezcla se compara a la mitad solo para documentar la diferencia, sin que falle la prueba.

## 4. Orden de trabajo (bloques; las tareas se detallan en `tasks_032b1.md`)
T0 cargador de oráculos y lectura de `firmes.cat`/`mdt.mtr` → T1 modelo de capas y `.ITSEC` → T2 geometría (`SectionSolver.Platform`, líneas y polígonos) → T3 superficies → T4 volúmenes y listado → T5 catálogo aplicado a un vector → T6 `ITFIRMECAPAS` y cuadro → T7 `ITFIRMEMEDIR` y vista previa → T8 panel, ayuda, README, sonda → T9 validación y `specs/`.

## 5. Estrategia de pruebas
| Prueba (`CoreTests`, `TestPavement…`) | Oráculo / propiedad | RF |
|---|---|---|
| `PavementCatalog` | `firmes.cat` de MDT (62 líneas, 0 errores; `T00-E3-0033` = MB 0,20 + GC 0,22 + SC 0,25) y `mdt.mtr` (16 materiales); se salta si no hay MDT | RF-3 |
| `PavementLayersFile` | ida y vuelta del `.ITSEC` con y sin capas; un `.ITSEC` antiguo idéntico byte a byte | RF-1 |
| `PavementValidation` | suma > espesor, espesor ≤ 0, capas en un vector no permitido, mensaje del manual | RF-2 |
| `PavementGeometryOracle` | líneas de `dib_capas_ej10.csv` a 1 mm con la plataforma de `firme` (ancho 20,9719, talud 1,5, capas 0,20/0,22/0,25) | RF-4 |
| `PavementAreaOracle` | superficies 4,254 / 4,818 / 5,652 a 1 mm; suma = firme completo; talud 0 = rectángulo | RF-5 |
| `PavementVolumeOracle` | `med_capas_ej10_porPK_defecto.fir`: Gravacemento y Suelocemento a 1 mm en los 116 PK, el último a 0; Mezcla B. documentada; factores del oráculo en la 5.ª columna | RF-6 |
| `PavementListing` | listado por PK y por material, totales y «Volumen Total», CSV | RF-7 |
| `PavementSlopedCase` | capas con bombeo y peralte: área = ancho × espesor medio (casos construidos) | RF-4, RF-5 |
| Sonda `ITPRUEBAFIRME` (BricsCAD V25) | medición del segmento de Ejemplo10 frente al `.fir` y recorrido de los dos cuadros | RF-9, RF-11 |

## 6. Riesgos
1. **El segmento de Ejemplo10 (`firme.SEG`) es binario:** la prueba usa el eje, la rasante y la sección definidos en IM-Terra con los datos observados (plataforma, 0,67 de firme) y no el `.SEG`; se reconstruye la sección `firme` a mano.
2. **Cabeza del firme frente a la rasante:** si el oráculo no se reproduce con la rasante de `firme.RAS`, se ajusta el criterio (duda 5 de la spec) antes de seguir.
3. **Mezcla B. a la mitad:** si resulta ser una regla general (p. ej. «dividida en tres»), la reserva cambia.
4. **Ficheros de MDT ausentes en otros equipos:** los tests de catálogo se saltan y el comando funciona a mano.
5. **Cambio del `.ITSEC`:** cubierto con la prueba de ida y vuelta de los ficheros anteriores.

## 7. Cobertura de requisitos
RF-1 (T1) · RF-2 (T1) · RF-3 (T0, T5) · RF-4 (T2) · RF-5 (T3) · RF-6, RF-7 (T4) · RF-9 (T6, T7) · RF-11 (T8). RF-8 y RF-10 pasan a la 032b2. RNF-2 (10 000 PK en ≤ 5 s) se mide en T4.

## 8. Dependencias, formatos y configuración
Sin dependencias nuevas. Formato: bloque opcional de capas en `.ITSEC` (aprobado, D-8). Configuración: sección nueva `Firmes` en `config.xml` (rutas del catálogo y opciones de `ITFIRMEMEDIR`), solo campos nuevos.
