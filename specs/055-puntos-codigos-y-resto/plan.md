# Plan 055 — Puntos ▸ Códigos y resto

**Estado:** Aprobado (04/12/2026, «Sí, apruebo»: P-1 a P-5 como se proponían; D-4 cambiado en la spec) · **Spec:** `spec_055.md` (aprobada el 04/12/2026, D-1 a D-7) · **Rama:** `desarrollo_samuel`

## Resumen
Seis órdenes nuevas. Las reglas (nivel por código, códigos por vértices de polilíneas, códigos diferentes, escritura de filas de BDC, comparación de dos ficheros y reparto en tablas) van al núcleo; el CAD lee puntos y polilíneas, enseña los cuadros con vista previa y cambia el dibujo en **una transacción** (un solo `U`). *Clasificar* y *Asignar Códigos* devuelven un `EditResult` y usan `PointEditService.Apply` (modifica el bloque en el sitio y conserva hipervínculo e incertidumbres de la 054). *Rotular* reutiliza `PointListing` y `ListingService` (spec 009), que ya hacen la «Tabla de Puntos» de tcpMDT. *Insertar Nube* llama a la orden del CAD.

## Dudas de la spec resueltas
- **Orden de nubes (D-7):** BricsCAD V25 tiene `POINTCLOUDATTACH` (cuadro) y **`-POINTCLOUDATTACH`** (línea de órdenes), los dos con la licencia PRO (comprobado en `commands.xml` de la instalación). AutoCAD tiene las dos con el mismo nombre, pero solo admite `.rcp`/`.rcs` (REF, tabla de formatos). Las preguntas de `-POINTCLOUDATTACH` (inserción, escala, giro) se comprueban en la sonda antes de fijarlas.
- **Dónde se escribe la BDC (D-4):** la spec 010 solo prohíbe **subir la BDC de tcpMDT al repositorio** («no se copia al repositorio»); una copia en el equipo del usuario no está prohibida. Ver **P-2**, que cambia D-4.

## Módulos
### Núcleo (`src/IMTerra.Core/Codes/` y `Listing/`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `Codes/CodeLevels.cs` | `LevelFor(código, tabla)`: componentes por comas, cortados en el **primer espacio**, `CodeMatcher.Find` (mayúsculas y comodines), sin prefijos numéricos; el primero que esté en la BDC; `null` si ninguno. `Classify(puntos, tabla, nivelSinFila?)` → `EditResult` con los que cambian (**D-1**: `null` = dejarlos). | RF-1 |
| `Codes/CodeFromPolylines.cs` | `CodePolyline { Layer, List<(X,Y)> }` (clase, sin `ValueTuple`); `Assign(puntos, polilíneas, tolerancia, añadir)`: vértices a ≤ tolerancia en planta (con la rejilla de `NearPointIndex` de la 053), capas en el orden de selección sin repetir, *Sustituir* = las capas unidas con «, », *Añadir* = al final con «, » si no está (**D-3**); tolerancia ≤ 0 → error «La tolerancia debe ser distinta de 0». | RF-2 |
| `Codes/DistinctCodes.cs` | `Count(códigos, tabla)` → filas `{Código, Puntos, EnBdc, Descripción}`: comas, espacios, primer espacio, mayúsculas, **sin dígitos iniciales**, sin vacíos, orden alfabético ordinal. `ToListing()` → `ListingTable` «Listado de códigos diferentes» (para guardar CSV o texto con el mismo formato que `ITPUNLIST`). | RF-3 |
| `Codes/BdcWriter.cs` | `Row(entrada)` en el formato de las filas de tcpMDT (13 columnas con tabuladores: código, nivel `%3d`, tipo, capa, color `%3d`, elemento, `-3.000`, `-`, `-`, descripción, escalas `1.000`); `Append(ruta, entradas)` añade al final **sin reescribir** el resto, con la codificación y el fin de línea del fichero (detectados como en `BdcFile.Read`); `Defaults(código)` = nivel 1, `P`, capa = código, color 7, elemento `-` (**D-4**); omite los que ya estén. | RF-4 |
| `Compare/PointFileCompare.cs` | `Compare(lista1, lista2)` → filas `{Nombre1, Nombre2, dX, dY, dZ, D2, D3, AzimutGon, Estado}` con `Estado` = emparejado / solo en el primero / solo en el segundo; azimut 0 = +Y, 100 = +X, vacío si D2 = 0; repetidos avisados; `ToListing()` y resumen (emparejados, solo en uno, mayor D3). | RF-5 |
| `Listing/ListingSplit.cs` (añadir) | `LinesFor(filas, tablas)` = ⌈filas / tablas⌉ y `TablesFor(filas, líneas)` = ⌈filas / líneas⌉ (el cuadro recalcula una con la otra). | RF-6 |

### CAD (`src/IMTerra`)
| Fichero | Contenido | RF |
|---|---|---|
| `Commands/PointCodeCommands.cs` | `ITPUNCLASIFICAR`, `ITPUNCODPOL`, `ITPUNCODDIF`, `ITPUNROTULAR`, `ITPUNCOMPARAR`, `ITPUNNUBE`, cada una con su `Run…` interno para la sonda. La BDC con `BdcLocator` como `ITPUNCOD` (y dice cuál usa); puntos con `ChoosePoints`/`ReadAll` y `PointEditService.Apply`; polilíneas ligeras, 2D y 3D leídas en WCS (como en la 054). | RF-7 a RF-12 |
| `Cad/PointCloudService.cs` + `Platform/` | `Attach(ruta)`: en BricsCAD y AutoCAD, `-POINTCLOUDATTACH` con la ruta y las respuestas por defecto (lo que pida se fija tras la sonda); si falla o el formato no vale en ese CAD (AutoCAD con LAS/LAZ), mensaje claro. La lista de formatos por CAD en `Platform/`. | RF-12 |
| `UI/CodesForm.cs` | Ventana del listado de códigos diferentes (tabla ordenable, selección múltiple, *Añadir a BDC*, *Añadir todos a BDC*, *Guardar…*, *Cerrar*) y la de comparación de ficheros (tabla, resumen, *Guardar…*). | RF-9, RF-11 |
| `UI/PointCodeSettings.cs` | `ClassifyOptions` (*Puntos cuyo código no está en la BDC*: dejarlos / nivel 0-4), `CodePolyOptions` (sustituir/añadir, tolerancia 0,010), `RotulateOptions` (elementos, tablas, líneas, tabla del CAD, altura, capa `TOPO-ROTULOS`), `CompareFilesOptions` (formato y separador, como `AxisSwapFileOptions`). Secciones **opcionales** de `config.xml`. | todos |
| `UI/PreviewsPointCode.cs` | Vistas previas: clasificar (un punto con su código y el nivel antes y después), códigos por polilíneas (una polilínea por tres puntos, el círculo de tolerancia en un vértice y el código resultante con sustituir/añadir), rotular (la tabla con las columnas y el reparto en *n* tablas), comparar (dos puntos y el vector de diferencia con su azimut). | RF-7, RF-8, RF-10, RF-11 |
| `Cad/PointCodeProbe.cs` | Sonda `ITPRUEBA055` (BricsCAD V25 con `/b guion.scr`) sobre un dibujo nuevo con `Demo1.pun` y los códigos de prueba de §71: las seis órdenes por sus `Run…`, los valores de los criterios de la spec, un marcador de deshacer por orden, hipervínculo e incertidumbres conservados tras *Clasificar* y *Asignar Códigos*, la BDC escrita en una **copia** en la carpeta de la sonda, los cuadros pintados y los glifos de la cinta. La nube con el `.laz` de `Ejemplo07` y la entidad que queda. | todos |
| Menú, cinta, ayuda | `MdtMenuData` (6 líneas: *Rotular Puntos…* y *Comparación de puntos…* dejan `~ITPUNLIST`/`~ITPUNCOMP`; *Clasificar* deja `~ITPUNNIVEL`; *Análisis de Puntos con Respecto a Superficie* sigue en `~ITPUNCOMP`), `CommandTable` (6 botones, glifos Font-GIS comprobados), `Plugin.cs` (`ITAYUDA`), README. | RF-13 |

## Decisiones del plan (a aprobar)
- **P-1 *Rotular* sin tabla del CAD:** se dibuja con el respaldo de textos y líneas que ya tiene `ListingService` (con título y una línea por fila, igual que la tabla del CAD), no con el aspecto exacto de tcpMDT (sin título y sin líneas por fila). Así las dos formas dan la misma tabla. Alternativa: un tercer dibujo copiando a tcpMDT.
- **P-2 *Añadir a BDC* con la BDC de tcpMDT en uso (cambia D-4):** la orden ofrece crear la **BDC propia** en `%APPDATA%\IMTerra\Codigos.BDC` (o donde se elija) **como copia local de la BDC de tcpMDT más las filas nuevas**, y dejarla configurada; así `ITPUNCOD` y *Clasificar* siguen teniendo todos los códigos. La copia queda solo en el equipo del usuario (la spec 010 solo prohíbe subirla al repositorio). D-4 decía «sin copiar», lo que dejaría la BDC propia con solo los códigos nuevos y `ITPUNCOD` perdería los de tcpMDT. **Si apruebas P-2, cambio D-4 en la spec.** Alternativa: lo de D-4 tal cual.
- **P-3 *Clasificar* y *Asignar Códigos* sobre qué puntos:** *Clasificar* con la selección común (Intro = todos, D-2); *Asignar Códigos* a **todos los puntos del dibujo** (como tcpMDT: solo se eligen las polilíneas).
- **P-4 *Listado de Códigos Diferentes* sobre qué puntos:** todos los del dibujo (como tcpMDT), sin selección.
- **P-5 Formato de los ficheros de *Comparación*:** se pide formato y separador en un cuadro (como la entrada de *Intercambio de Ejes*, por defecto NXYZ con espacio), antes de los dos ficheros; tcpMDT usa el formato de su importación.

## Estrategia de pruebas
- **`CoreTests` → `Puntos055Tests.cs`** (datos de `_pruebas\puntos_055\` vía `ITCP_PRUEBAS25`; la BDC de tcpMDT se lee de la copia `MDT_es_copia.BDC`, nunca de la instalación):
  - `CodeLevels`: los 101 puntos de `r0` con sus códigos dan exactamente los niveles de `r1` con *nivel 1 sin fila*; los casos de `r2`/`r3` (`BR5`, `EJE1`, `XX,BT`, `BT,XX`, `bt`, `BT F`, `BTX`, `1BT`, `CAS`, `GUARDARRAIL`) y de `r4` (vacío, `ZZZ`, `BR5,BT`, `BT,BR5`, `BT  I`) con los de tcpMDT; con *dejarlos*, los sin fila no cambian; el recuento = los que cambian.
  - `CodeFromPolylines`: las dos polilíneas de §71: tolerancia 0,1 *Sustituir* → 110 y 111 con `PR_VERTICES`, ni el 109 (0,30) ni el 112 (a mitad de tramo); 0,5 *Añadir* → 109 `LBD, PR_VERTICES` y 110/111 **sin** repetir; tolerancia 0 → error; varias capas en un punto.
  - `DistinctCodes`: con los códigos de `r6`, las 19 filas de `r7_coddif.txt` con los mismos números y Sí/No.
  - `BdcWriter`: añadir dos códigos a una copia en la salida de las pruebas; `BdcFile` la vuelve a leer con las filas de antes intactas (mismos bytes al principio) y las nuevas con los valores por defecto; no duplica; UTF-8 y ANSI.
  - `PointFileCompare`: `Demo1.pun` frente a `Demo1_mod.pun` → los valores de `r8_comparacion.txt` en los emparejados (3: dZ 0,100; 5: dX 0,100, azimut 100; 10: dZ −0,130), el 8 «solo en el primero», el 200 «solo en el segundo»; azimut en los cuatro cuadrantes; nombres repetidos.
  - `ListingSplit`: 101 filas en 2 tablas → 51 líneas; 51 líneas → 2 tablas.
  - Rendimiento (RNF-3) y `MenuTests` (recuentos y los seis pares texto = orden).
- **Sonda `ITPRUEBA055`** en BricsCAD V25 (cerrado; copia de `config.xml` y restauración): lo de arriba dentro del CAD y la nube. **Sin usar el puente mientras BricsCAD procesa la nube.**
- **Pasada en pantalla** (con aviso previo; entras por Escritorio remoto de Chrome) de las seis órdenes, con la nube de verdad.

## Riesgos
- **`-POINTCLOUDATTACH`** puede preguntar cosas distintas en cada CAD o versión; si no se puede automatizar bien, se lanza `POINTCLOUDATTACH` con su cuadro y el fichero ya elegido no se usa (se dirá). BricsCAD se colgó tras la nube en el Paso 0: se vigila.
- **Escribir la BDC:** conservar la codificación (UTF-8 o ANSI) y el fin de línea del fichero; nunca se escribe en `Program Files` ni en la carpeta de tcpMDT (se comprueba antes de escribir).
- **Polilíneas 2D con elevación o en otro SCP:** se leen en WCS y se compara en planta.
- AutoCAD no se puede compilar aquí: lo específico de CAD (sobre todo la nube) queda sin probar en AutoCAD.

## Sin cambios de formato ni dependencias
Secciones opcionales nuevas en `config.xml` (`PointEdit.Classify`, `CodePoly`, `Rotulate`, `CompareFiles`) y, con P-2, la ruta de la BDC propia en el ajuste que ya existe (`BdcPath`). Ninguna dependencia nueva; `INGEMISUR_TCP` no cambia.

## Tareas (se detallan en `tasks_055.md` tras aprobar)
T0 pruebas del núcleo con los datos de §71 · T1 `CodeLevels` y `CodeFromPolylines` · T2 `DistinctCodes` y `BdcWriter` · T3 `PointFileCompare` y `ListingSplit` · T4 servicio de nubes y `Platform/` · T5 las seis órdenes · T6 ajustes, ventanas y vistas previas · T7 menú, cinta, ayuda, README y sonda · T8 sonda, pasada en pantalla, validación y cierre.
