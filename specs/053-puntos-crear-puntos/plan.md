# Plan 053 — Puntos ▸ Crear Puntos: convertir y entrada de puntos

**Estado:** Aprobado (02/12/2026, «Sí, apruebo»: P-1 a P-4 como se proponían) · **Spec:** `spec_053.md` (aprobada el 02/12/2026, D-1 a D-6) · **Rama:** `desarrollo_samuel`

## Resumen
Cinco órdenes nuevas sobre lo que ya existe en IM-Terra: la lógica (qué puntos salen, con qué nombre, código y nivel, y qué se descarta) va al núcleo en `PointEdit`, devolviendo un `EditResult` como `Generate.Grid`; el CAD solo pide los datos, enseña el cuadro y dibuja con `PointEditService.Apply` en **una transacción** (un solo `U`).

## Módulos
### Núcleo (`src/IMTerra.Core/PointEdit/`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `PointConvert.cs` | `PointConvert.FromSurface(Tin, nombre, existentes, nivel)`, `FromCross(PlanAxis, TraDocument, CrossPointOptions, existentes)`, `FromProfile(PlanAxis, LonDocument, ProfilePointOptions, existentes)`. Devuelven `ConvertResult { EditResult Points; List<XYZ[]> Profiles; XYZ[] Contour; int Duplicates, OutOfAxis, OutOfRange; Warnings }`. Posición en planta con `AxisQuery.PointAt` + `CrossPlanDraw.At` (derecha positiva, ya probado en la 034b). | RF-1, RF-2, RF-3 |
| `NearPointIndex.cs` | Rejilla de celdas de 1 mm para saber si hay un punto a ≤ 1 mm en planta (existentes + los ya creados), sin coste cuadrático (**D-2**, RNF-2). | RF-1-3 |
| `PointNumbering.cs` | Primer número = mayor nombre numérico + 1 (misma regla que `NameAllocator`) y **contador por candidato** (el nombre avanza aunque el punto se descarte, **D-1**). | RF-1-3, RF-5 |
| `AttributeText.cs` | Reglas de *Atributos a texto*: qué atributos dan texto (los visibles y no vacíos), en qué capa va cada uno (`NUMERO` → nombre, `COTA` → cota, `CODIGO` → código, otros → capa del nombre) y colores de las capas por defecto (2, 7, 1, 3) (**D-4**). | RF-4 |
| `PointEntryTable.cs` | La tabla de la entrada: filas, campo fijo/no fijo, nombre siguiente (mayor numérico de dibujo y tabla + 1), validación de una fila (X e Y obligatorias, Z opcional, nivel 0-4), marcas de nombre o coordenadas repetidos (**D-5**), borrar y editar fila. Sin WinForms, como `CrossManual` para `ManualEntryForm`. | RF-5 |

### CAD (`src/IMTerra`)
| Fichero | Contenido | RF |
|---|---|---|
| `Commands/PointCreateCommands.cs` | `ITPUNVERSUP`, `ITPUNEJETRA`, `ITPUNEJELON`, `ITPUNATRTXT`, `ITPUNENTRADA`; cada una con un `Run…` interno que usa la sonda. Eje: «Seleccione el eje [Fichero]» (eje dibujado con `CrossCommands.PickAxis` o `.EJE` con `LoadAxisFile`); `.TRA`/`.LON` con el selector de ficheros. | RF-6 a RF-10 |
| `Cad/PointCreateService.cs` | Dibujo en una transacción: puntos (`PointEditService.Apply`), polilíneas 3D de perfiles en `PERTRAN-TRANS` y contorno cerrado en `ROT-CONTORNO` (color 7), y la conversión de atributos (lee de cada `AttributeReference` el texto, la posición y el punto de alineación, la altura, el giro, el estilo, la alineación y si es invisible; crea `DBPoint` + `DBText`; borra el bloque si se pide). No cambia la capa actual. | RF-7, RF-9, RF-11 |
| `UI/PointCreateSettings.cs` | `CrossPointsSettings` (PK inicial, PK final —0 = fin del eje—, Nivel, Asignar códigos, Dibujar en planta, Dibujar contorno), `ProfilePointsSettings` (PK inicial, PK final, Nivel), `AttrTextSettings` (4 capas y Borrar puntos). Sección **opcional** `PointEdit.Create` de `config.xml`. | RF-7-9, RF-11 |
| `UI/PreviewsPointCreate.cs` | Vistas previas de los tres cuadros (eje con dos perfiles y los puntos con nombre y código; perfil sobre el eje; un punto y sus textos en las cuatro capas). | RF-7-9 |
| `UI/PointEntryForm.cs` | Cuadro **«Entrada de puntos»** como `ManualEntryForm`: `ListView` (Nombre, Nivel, X, Y, Z, Código, con las filas repetidas en otro color), fila de entrada con casilla por campo, Intro = campo siguiente y en el último añade, *Borrar*, *Nivel…*, *Código…* (listas de los existentes), doble clic edita, **vista previa en planta** de las filas y de los puntos cercanos del dibujo, aviso al anular (**D-6**). | RF-10 |
| `Cad/PointCreateProbe.cs` | Sonda `ITPRUEBA053` (BricsCAD V25 con `/b guion.scr`): las cinco órdenes por sus `Run…` sobre una copia de `Solera.dwg`, recuento de entidades y capas, un solo marcador de deshacer por orden, y el cuadro de la entrada pintado con `DrawToBitmap`. Informe línea a línea. | todos |
| Menú, cinta, ayuda | `MdtMenuData` (5 líneas), `CommandTable` (5 botones en el panel de creación de puntos), `Plugin.cs` (`ITAYUDA`), README. | RF-11 |

## Decisiones del plan (para aprobar)
- **P-1 `ITPUNVERSUP` sin cuadro** (como tcpMDT): nivel 0, capa y estilo de puntos de la configuración; usa la superficie actual y, si no la hay, pide un `.SUP`/`.MDE` (una malla `.MDE` daría un punto por nodo: se avisa y se pide confirmación si pasa de 100 000). Alternativa: un cuadro con nivel y código.
- **P-2 Solo `.TRA`**: los transversales esviados (`.TRE`, spec 037) quedan fuera; si un perfil del `.TRA` trae esviaje distinto de 0 se avisa y se usa la perpendicular. (`.SEG` de tcpMDT tampoco: IM-Terra no lo lee; la duda abierta de la spec queda resuelta así.)
- **P-3 Textos de cota** (`ITPUNATRTXT`): el texto es el del atributo **tal como se ve** (con los decimales de la configuración de puntos), no la cota recalculada.
- **P-4 Contorno**: se construye en el núcleo a partir de los perfiles en planta (primer perfil entero, extremos derechos, último al revés, extremos izquierdos) y se compara vértice a vértice con `v2_ejetra_polys.txt`.

## Estrategia de pruebas
- **`CoreTests` → `Puntos053Tests.cs`** con los volcados de §69 (`_pruebas\puntos_053\`, vía `ITCP_PRUEBAS25`):
  - `v1_versup.txt` + `Solera.SUP`: 1321 puntos, nombre *i* = vértice *i − 1* (≤ 1e-6), `SUP-SOLERA`; segunda pasada con ellos como existentes → 0 (D-2).
  - `v2_ejetra_pts.txt` + `Solera.EJE/.TRA`: 1764 puntos con el mismo nombre a ≤ 0,01 m, sin 83, 1674, 1695, 1726 (D-1, D-2); códigos `MDT`; `v2_ejetra_polys.txt`: 86 perfiles y contorno de 206 vértices a ≤ 0,01 m.
  - `v3_ejetra_100_200.txt`: 487 puntos, nivel 2, código `P.K.:…`, nombres 1-487.
  - `v4_ejelon.txt` + `.LON`: los 91 de tcpMDT a ≤ 0,01 m con su código y el 92.º (PK 358,332) dentro de la tolerancia de 1 mm (D-3).
  - `v6_intro.txt`: las cuatro filas tecleadas dan los cuatro puntos; marcas de repetidos (D-5); nombre siguiente.
  - `AttributeText`: reglas de capas y visibilidad; casos límite (atributo vacío o invisible, nombre no numérico, PK fuera, rango vacío, perfil de un vértice).
  - Rendimiento: 100 000 vértices en < 10 s.
  - `MenuTests`: recuentos del menú y la cinta y los cinco pares texto = orden.
- **Sonda `ITPRUEBA053`** en BricsCAD V25 (cerrada, `config.xml` copiado y restaurado): recuentos y capas iguales al núcleo, 364 objetos de texto por 91 puntos con *Borrar puntos* y los bloques borrados, un deshacer por orden.
- **Pasada en pantalla** (con aviso previo) de las cinco órdenes y del cuadro de la entrada tecleando de verdad.

## Riesgos
- La tolerancia de 1 mm decide los 4 descartes: si algún par queda entre 0,7 y 1,3 mm con nuestro `PointAt` (diferencias de hasta 5 mm frente a tcpMDT en las curvas) podría salir un descarte distinto: se comprueba en la prueba y, si pasa, se dice.
- Leer la alineación de un `AttributeReference` difiere entre AutoCAD y BricsCAD (`Position` frente a `AlignmentPoint`): se prueba en la sonda; AutoCAD no se puede compilar aquí.
- El cuadro de la entrada es nuevo (no `OptionsForm`): se revisa en pantalla.

## Sin cambios de formato ni dependencias
Solo una sección opcional nueva en `config.xml` (`PointEdit.Create`); no se escribe ningún fichero.

## Tareas (se detallan en `tasks_053.md` tras aprobar)
T0 pruebas del núcleo en rojo · T1 `NearPointIndex` y `PointNumbering` · T2 `FromSurface` · T3 `FromCross` (puntos, perfiles, contorno) · T4 `FromProfile` · T5 `AttributeText` y `PointEntryTable` · T6 órdenes y servicio CAD · T7 cuadros, vistas previas y `PointEntryForm` · T8 menú, cinta, ayuda, README y sonda · T9 sonda, pasada en pantalla, validación y cierre.
