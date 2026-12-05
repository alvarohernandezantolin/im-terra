# Plan 058 — Alineaciones ▸ Librería y editor tabular

**Estado:** Aprobado (05/12/2026, «Sí, apruebo»: P-1 a P-6 como se proponían) · **Spec:** `spec_058.md` (aprobada el 05/12/2026, D-1 a D-9) · **Rama:** `desarrollo_samuel`

## Resumen
- **Núcleo:**
  - los **11 tipos** de alineación con sus campos y ficheros (`.ALN` y bloque del `.EJE`);
  - un **modelo del editor** (lista de alineaciones, operaciones y resultado por fila) sobre el solucionador del 006d, que pasa a decir qué elementos salen de cada alineación;
  - la **librería** con el formato de `libAlin.ini` de tcpMDT.
- **CAD:**
  - `ITALINCALCULAR` abre el **editor** «Cálculo de Alineaciones» en lugar del cuadro de opciones;
  - `ITALINLIBRERIA` abre la **librería**.
- Todo lo que se dibuja o se crea en el eje usa lo que ya hay: elementos de trazado (056-057) y `AxisService` (006d).

## Módulos
### Núcleo (`src/IMTerra.Core`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `Axis/AxisAlignment.cs` | `AlignmentKind` gana `Fixed3P` (11), `MobileSpecial` (21), `RetroRotating` (31), `CoupledP1`/`CoupledP2` (40/41), `RetroCoupledP1`/`RetroCoupledP2` (42/43) y `Link` (50).<br>`AxisAlignment` gana `X3, Y3` (tercer punto de la 3P), `Length` y `CoupledLength` (acopladas y enlace) y `Flag` (el entero «00» de las acopladas, como texto).<br>`AlignmentCodes`: código ↔ tipo, nombre de tcpMDT [MSG 25] y qué columnas usa cada tipo.<br>`AlignmentLines` lee y escribe todos los códigos con el centinela −9876543210.123457. | RF-1, RF-2 |
| `Axis/AlnFile.cs` *(nuevo)* | `.ALN`: solo el bloque de alineaciones (tabuladores, 6 decimales, CRLF). `Read`, `Write` y `ToText`. Ida y vuelta con el mismo texto. | RF-2 |
| `Axis/AlignmentSolver.cs` | `TrySolve(alineaciones, pk)` → `AlignmentSolution`:<br>• el eje;<br>• **la alineación de cada elemento**;<br>• la fila que falla y su mensaje.<br>`Solve` sigue igual por fuera. La Fija 3P se resuelve como 2P1R (P-2); los tipos no soportados dan «Alineación no soportada» [MSG 26,15]. | RF-1, RF-3 |
| `Axis/AlignmentEditor.cs` *(nuevo)* | El modelo del editor:<br>• `Rows` y `Evaluate()` (estado por fila: calculada, con error o pendiente);<br>• `MoveUp`, `MoveDown`, `Insert(i, tipo)`, `InsertFrom(i, elemento de trazado)` y `Remove`;<br>• `Invert` (D-3: −R, P1↔P2 y A1↔A2) y `Fix` (P1/P2 de su tramo calculado; P-1);<br>• `FromAxis` (D-2, P-4) y `DrawElements()` (los `TraceElement` sueltos del eje calculado, D-5). | RF-3 |
| `Alignments/TraceLibrary.cs` *(nuevo)* | `TraceLibrary` (categorías → elementos → piezas):<br>• `Parse`/`ToText` de `libAlin.ini` con el formato de tcpMDT (tabulador, «, », 6 decimales, curva + a izquierdas, elementos ordenados por nombre);<br>• `FromGroup` (cadena desde el inicio hasta el primer corte, con el informe de la 057);<br>• `Draw(origen, azimut, pk)` → `TraceGroup`;<br>• validaciones [MSG 21] (P-5). | RF-4 |

### CAD (`src/IMTerra`)
| Fichero | Contenido | RF |
|---|---|---|
| `Commands/AlignEditorCommands.cs` *(nuevo)* | **`ITALINCALCULAR`** (sustituye al de `AxisCommands`):<br>• «Seleccione eje o alineacion/Fichero/Nuevo:»;<br>• abre el editor en bucle para las designaciones (P-3);<br>• *Dibujar*: elementos sueltos con `TraceService`;<br>• *Guardar…*: `.EJE` o `.ALN`;<br>• *Aceptar*: «Calcular Alineaciones» y eje con `AxisService.Create`, o sustitución del de partida (D-6).<br>Cada salida tiene su `Run…` para la sonda. | RF-5, RF-6 |
| `UI/AlignEditorForm.cs` *(nuevo)* | «Cálculo de Alineaciones»:<br>• pestaña **«Alineaciones»**: `DataGridView` con *Tipo* en desplegable, celdas activas según el tipo y cabecera roja con el mensaje en la línea de estado;<br>• pestaña **«Eje»**: Alin., tipo (Cur/Clt/Rec), P.K., X, Y, Azimut, Radio, Parámetro y Longitud;<br>• botones de §74.1 sin *A1 A2* (D-4);<br>• *A/L*, ☑ *Calcular*;<br>• **vista previa** del eje con la alineación elegida resaltada.<br>Más el cuadro «Insertar» (tipo o «<») y el cuadro final «Calcular Alineaciones». | RF-5, RF-6 |
| `Commands/TraceLibraryCommands.cs` *(nuevo)* | **`ITALINLIBRERIA`**: fichero propio `%APPDATA%\IMTerra\libAlin.ini` con importación del de tcpMDT (D-7, P-6), *Nuevo <* con designación y el informe de continuidad de la 057, y *Dibujar…* con `TraceGroupService.Draw`. | RF-7, RF-8 |
| `UI/TraceLibraryForms.cs` *(nuevo)* | «Librería de Alineaciones» (categorías, elementos, vista previa dibujada, *Detalles…* con las piezas; D-8), «Categoría», «Alineación» (nombre y *Designar <*) y «Alineación» para dibujar (X, Y, *Designar <*, Azimut, PK). | RF-7 |
| `Cad/AlignEditorProbe.cs` *(nuevo)* | Sonda `ITPRUEBA058`. | todos |
| Menú, cinta, ayuda | *Librería de Alineaciones…* → `ITALINLIBRERIA`. Botón en el panel «Alineaciones». `ITAYUDA` y README. El cuadro de opciones de `ITALINCALCULAR` (`AlignCalcOptions`) se queda solo para su `Run…`. | RF-9 |

## Decisiones del plan (aprobadas el 05/12/2026)
- **P-1 Resultado por fila y alineación de cada elemento:**
  - `TrySolve` no corta el editor:
    - la fila que falla sale en rojo con su mensaje;
    - las siguientes quedan como «sin calcular»;
    - la pestaña «Eje» muestra los elementos calculados hasta ese punto.
  - Para eso el solucionador anota en cada elemento el número de alineación que lo produce. Es lo que usan *Fijar* (el tramo de esa alineación) y la columna Alin.
  - *Alternativa:* recalcular cada fila por separado, que no sirve porque las giratorias y las móviles dependen de sus vecinas.
- **P-2 Fija 3P:**
  - Se guarda con P1 (inicio), P2 (final) y P3 (punto intermedio, los dos campos finales del código 11).
  - En cuanto tiene los tres puntos, el editor la convierte en Fija 2P1R con el radio de la circunferencia que pasa por ellos (con signo según el sentido), como hace tcpMDT.
  - **Supuesto sin oráculo:** qué punto es el intermedio no se pudo ver (la tabla solo enseña P1 y P2).
- **P-3 Designaciones desde el editor:**
  - El cuadro es modal.
  - «<» (*Insertar desde elemento*) y «…» (punto de una celda) lo cierran, la orden designa y el cuadro se vuelve a abrir con el mismo estado, como los cuadros de la 056.
  - tcpMDT deja el editor abierto sin bloquear el dibujo; eso en BricsCAD y AutoCAD se comporta distinto y es frágil.
- **P-4 Eje sin alineaciones → fijas (D-2):**
  - **Rectas:** Fija 2P1R con R 0 y sus extremos.
  - **Curvas:** Fija 2P1R con su radio y sus extremos; las clotoides 0↔R pegadas a ellas pasan a su A1/A2.
  - **Clotoides entre radios** o que no estén junto a una curva: no se pueden expresar como fijas. Se dice y no se abre.
  - **Grupos de elementos de trazado** (056-057): lo mismo, sobre los elementos del grupo.
- **P-5 Librería:**
  - Nombres sin `[`, `]` ni `*`, sin repetir (sin distinguir mayúsculas).
  - **100 piezas** como máximo por elemento («Demasiados elementos»).
  - El fichero se lee y se escribe en **Windows-1252 con CRLF**, como tcpMDT, y se guarda una copia `.BAK` antes de cada cambio.
- **P-6 Importar la librería de tcpMDT:**
  - Al abrir `ITALINLIBRERIA`, si no hay fichero propio y existe `Config\es\libAlin.ini` de tcpMDT, se pregunta si se copia.
  - El de tcpMDT solo se lee.

## Estrategia de pruebas
- **`CoreTests` → `Alineaciones058Tests.cs`**, escritas antes que el código, con los oráculos de §74 y §15:
  - **`.ALN`:** `tipos_058.ALN` y `tipos_valores.ALN` → los 11 tipos con sus campos (R 100, A1 11, A2 22, L 33, LA 44 en la acoplada, etc.); ida y vuelta con el mismo texto; el `.EJE` con un tipo no soportado se conserva.
  - **Editor con `Eje1.EJE`:**
    - *Fijar* la giratoria 3 → P1 418609,456 / 4167267,556 y P2 418632,880 / 4167277,484 (≤ 5 mm);
    - *Invertir* dos veces → igual que al principio;
    - *Invertir* el eje entero → mismo trazado al revés;
    - *Subir/Bajar/Borrar* → estado por fila;
    - *Dibujar* → los 13 elementos de §74.1 (≤ 5 mm).
  - **Fija 3P** → 2P1R con el radio de los tres puntos. **Eje sin alineaciones** → fijas y el mismo eje al recalcular.
  - **Librería:**
    - «Vertice» y «Ovoide» (geometría de `paso0_057.dwg` / §73) → el **mismo texto** que `libAlin_tcp.ini`;
    - leer ese fichero y dibujar «Vertice» en 420000 / 4168500, azimut 100, PK 50 → recta hasta 420062,3287, clotoide hasta 420088,864 / 4168501,9684, centro del arco 420075,6401 / 4168560,493 y PK 50; 112,329; 138,995;
    - nombres no válidos, repetidos y el límite de piezas.
  - **Rendimiento:** 100 alineaciones ≤ 300 ms (RNF-2).
  - **`MenuTests`:** *Librería de Alineaciones…* → `ITALINLIBRERIA`.
- **Sonda `ITPRUEBA058`** en BricsCAD V25, con BricsCAD cerrado, copia de `config.xml` y restauración al acabar:
  - el editor por sus `Run…` (abrir `Eje1.EJE`, *Fijar*, *Dibujar*, *Aceptar* con eje nuevo y sustituyendo uno, *Guardar* `.EJE`/`.ALN`);
  - la librería en un fichero de pruebas (sin tocar el de `%APPDATA%`): crear, guardar, dibujar e importar;
  - los cuadros pintados y la cinta.
- **Pasada en pantalla** de las dos órdenes, con aviso previo.

## Riesgos
- **Tocar el solucionador del 006d** (P-1): se reduce con la batería actual de alineaciones (`Eje1.EJE` a ≤ 3 mm) sin cambios y con `Solve` igual por fuera.
- **Tabla del editor en BricsCAD:** las `DataGridView` con desplegables en celdas no se han usado aún en IM-Terra. Se comprueba pronto en la sonda (captura) y en pantalla.
- **Fija 3P** sin oráculo (P-2).
- AutoCAD no se puede compilar aquí.

## Cambios de formato y dependencias
- `.ALN` nuevo (lectura y escritura).
- **Bloque de alineaciones del `.EJE`:** los códigos 11-50 se leen y se escriben con sus campos, ya no como línea desconocida. Un IM-Terra anterior los seguía conservando como texto.
- **Datos del eje en el dibujo (versión 3):** los tipos nuevos se guardan con su código y sus campos.
  - Hasta ahora una alineación desconocida iba como texto.
  - Se añaden los campos que faltan (X3, Y3, Longitud, Long. acoplado) **solo** en esas alineaciones.
- Fichero `%APPDATA%\IMTerra\libAlin.ini` nuevo. `config.xml` no cambia. Ninguna dependencia nueva.

## Tareas (se detallan en `tasks_058.md` tras aprobar)
- **T0:** pruebas del núcleo (`Alineaciones058Tests.cs`), primero.
- **T1:** tipos, códigos, `AlignmentLines` y `AlnFile`.
- **T2:** `TrySolve` con la alineación de cada elemento; Fija 3P.
- **T3:** `AlignmentEditor` (operaciones, *Fijar*, *Invertir*, `FromAxis`, *Dibujar*).
- **T4:** `TraceLibrary`.
- **T5:** editor en el CAD: orden, cuadro, *Guardar*, *Dibujar*, *Aceptar*.
- **T6:** librería en el CAD: orden, cuadros, importación.
- **T7:** menú, cinta, ayuda, README y la sonda.
- **T8:** sonda, pasada en pantalla, validación y cierre.
