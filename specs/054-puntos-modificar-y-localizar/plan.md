# Plan 054 — Puntos ▸ Modificar y localizar

**Estado:** Aprobado (03/12/2026, «Sí, apruebo»: P-1 a P-5 como se proponían) · **Spec:** `spec_054.md` (aprobada el 03/12/2026, D-1 a D-7) · **Rama:** `desarrollo_samuel`

## Resumen
Siete órdenes nuevas. Las reglas (búsqueda, factores de escala, qué bloques coinciden con un punto, incertidumbres, giro 3D, intercambio de ejes y el modelo de formato con sus 20 símbolos) van al núcleo en `PointEdit`; el CAD pide los datos, enseña los cuadros con vista previa y cambia el dibujo en **una transacción** (un solo `U`). Las órdenes que mueven puntos (giro 3D) devuelven un `EditResult` y usan `PointEditService.Apply`, que **modifica el bloque en el sitio**; las que cambian aspecto o datos nuevos (escala, formato, incertidumbres, hipervínculo) tienen su propio servicio.

## Duda de la spec resuelta
**D-1:** la API de BricsCAD V25 tiene `Entity.Hyperlinks` (`Teigha.DatabaseServices.HyperLinkCollection`, con `HyperLink.Name`, `Description` y `SubLocation`), igual que AutoCAD. Comprobado leyendo los metadatos de `TD_Mgd.dll` sin cargarla. Se usa el hipervínculo propio del CAD; la rama de datos extendidos no hace falta.

## Módulos
### Núcleo (`src/IMTerra.Core/PointEdit/`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `PointLocate.cs` | `Find(puntos, nombre)` (exacto tras `Trim`, sin distinguir mayúsculas; devuelve todos los que coinciden) y `View(punto, margen)` → centro y altura 2 × margen; margen ≤ 0 no se acepta. | RF-1 |
| `PointScale.cs` | `HeightForScale(altura, vieja, nueva)`; `Factor(alturaActual, nueva)`; `MatchBlocks(bloques, puntos, saltarDosTres)`: inserciones a ≤ 1 mm en planta de un punto (con `NearPointIndex` de la 053), sin `ITCP_PUNTO` ni `BASE`, y sin las de escala no uniforme o giro ≠ 0 si se pide (**D-3**). Los bloques se describen con una clase simple (nombre, X, Y, escalas, giro, etiqueta). | RF-2 |
| `Uncertainty.cs` | `PointUncertainty { X, Y, Z }`, `Assign(actual, nueva, sobrescribir)` (devuelve el valor final o `null` si no cambia), validación (≥ 0) y recuento. | RF-3 |
| `Transform.cs` (añadir) | `Rotate3D(puntos, ox, oy, oz, eje, ánguloGon)`: rotación por la regla de la mano derecha alrededor de la paralela al eje por el origen; puntos sin cota: en Z con z = 0 (siguen sin cota), en X e Y se omiten con aviso (**D-6**). Devuelve `EditResult`. | RF-4 |
| `AxisSwap.cs` | `AxisSwapOp` (para X, Y, Z nuevas: `X`, `MinusX`, `Y`, `MinusY`, `Z`, `MinusZ`), `Apply(x, y, z)`, `Warnings()` (coordenada sin usar o repetida), `KeepsPlan` (Z nueva = ±Z vieja: las X e Y solo se permutan o cambian de signo) y `MirrorsPlan` (la parte en planta invierte la orientación: los abultamientos cambian de signo). `SwapFile(entrada, formatoEntrada, op, formatoSalida)` con `PointFile`/`PointFormat`: las líneas que no cumplen el formato se cuentan; la salida conserva nombre, código y decimales (3 por defecto, **D-5**). Los 14 formatos de la spec se traducen a `PointFormat.Fields` (NCXYZ = nombre, código, X, Y, Z). | RF-5 |
| `PointStyle.cs` | `PointStyle` (3D, color, decimales, y `AttrStyle` por atributo: visible, altura, anchura, ángulo, dx, dy, justificación, color, estilo de texto) con `Default` = el `ITCP_PUNTO` actual (x 0,5; y 0,4 / −0,9 / −2,2; altura 1); `PointSymbol.Geometry(código, tamaño)` → segmentos y círculos de los 20 símbolos de tcpMDT (`PDMODE` 0-4 con +32 círculo, +64 cuadrado, +96 ambos); por defecto el actual (aspa ±0,3 y punto). | RF-6 |

### CAD (`src/IMTerra`)
| Fichero | Contenido | RF |
|---|---|---|
| `Commands/PointModifyCommands.cs` | `ITPUNBUSCAR`, `ITPUNHIPER`, `ITPUNESCALA`, `ITPUNINC`, `ITPUNFORMATO`, `ITPUNGIRARTRESD`, `ITPUNEJES`; cada una con un `Run…` interno que usa la sonda. `ITPUNBUSCAR` usa `Prompts.ZoomCenter`; `ITPUNGIRARTRESD` usa `ChoosePoints` y `PointEditService.Apply` (se hacen accesibles desde `PointEditCommands`). | RF-7 a RF-13 |
| `Cad/PointModifyService.cs` | Hipervínculos (leer, añadir, quitar; abrir con `Process.Start` y `UseShellExecute`, ruta relativa desde la carpeta del dibujo o `HYPERLINKBASE`); incertidumbres en la aplicación **`ITCP_INC`** (tres reales; se registra la aplicación; sin incertidumbres no hay datos, **D-2**); escala de un punto entero (escala del bloque y, en cada atributo, altura y posición respecto de la inserción, con la comprobación y corrección de `PointEditService.Modify`) y de los bloques que coinciden; aplicar un `PointStyle` a un punto (color, 3D, texto de la cota, propiedades de cada atributo); redefinir el símbolo de `ITCP_PUNTO` (sustituye las entidades que no son atributos y guarda símbolo y tamaño en los datos extendidos del bloque); intercambio de ejes en polilíneas (ligera, 2D y 3D: en el sitio; sustitución por 3D en la misma capa y con las mismas propiedades solo si las cotas dejan de ser iguales, **D-7**). | RF-8 a RF-13 |
| `Cad/CadUtil.cs` (añadir) | `EnsureRegApp(tr, db, nombre)` para una aplicación distinta de `INGEMISUR_TCP`. | RF-10 |
| `Commands/PointCommands.cs` | `ITPUNINFO`: línea «Con incertidumbres: *m*» (y «Con hipervínculo: *k*»). | RF-10 |
| `UI/PointModifySettings.cs` | `LocateOptions` (margen 20), `ScaleEditOptions` (altura, escala 1000, bloques, saltar dos y tres puntos), `UncertaintyOptions` (X, Y, Z 0,010, sobrescribir), `PointStyleSettings` (el formato), `Rotate3DOptions` (origen, punto origen, eje, ángulo), `AxisSwapOptions` (operación y formatos y separadores de entrada y salida). Secciones **opcionales** en `PointEdit` de `config.xml`. | todos |
| `UI/PreviewsPointModify.cs` | Vistas previas: escala (un punto con sus textos a la altura actual y la nueva, y un bloque que coincide), incertidumbres (elipse y barra de error en un punto), formato (el punto con su símbolo y sus tres textos tal como quedarán), giro 3D (tres ejes en perspectiva, el eje elegido y la flecha del sentido), intercambio (el ejemplo «(1, 2, 3) → (…)» y los ejes). | RF-9 a RF-13 |
| `UI/HyperlinkListForm.cs` | Lista de hipervínculos de un punto con *Abrir* (solo si tiene más de uno). | RF-8 |
| `Cad/PointModifyProbe.cs` | Sonda `ITPRUEBA054` (BricsCAD V25 con `/b guion.scr`) sobre un dibujo nuevo con `Demo1.pun`: las siete órdenes por sus `Run…`, los valores de los criterios de la spec, **RNF-2** (tras `ITPUNCOTA`, `ITPUNCODIGO`, `ITPUNNIVEL`, `ITPUNCAPA`, `ITPUNTRASL`, `ITPUNGIRAR` y `ITPUNRENUM` siguen el hipervínculo y `ITCP_INC`), un marcador de deshacer por orden, los cuadros pintados (`DrawToBitmap` fuera de pantalla, recuento de colores) y los glifos de la cinta. | todos |
| Menú, cinta, ayuda | `MdtMenuData` (7 líneas: *Cambiar Escala…* pasa de `~ITPUNVIS` a `ITPUNESCALA`), `CommandTable` (7 botones en *Edición de puntos*, glifos Font-GIS comprobados con `MissingGlyphs`), `Plugin.cs` (`ITAYUDA`), README. | RF-14 |

## Decisiones del plan (aprobadas el 03/12/2026)
- **P-1 A qué puntos se aplica el formato:** se usa el cuadro común **«Selección de puntos»** (`ChoosePoints`: todos, en pantalla, y los criterios por nivel y por grupo que ya tiene) en vez de repetir *Todos / Selección / Nivel / Grupo* en el cuadro de formato. Orden: primero el formato y después la selección, como tcpMDT. Lo mismo en `ITPUNINC` y `ITPUNGIRARTRESD`; `ITPUNESCALA` usa «Seleccione puntos <Intro = todos>», como `ITPUNVIS` y tcpMDT.
- **P-2 *Designar <* del formato:** antes del cuadro, «Seleccione un punto modelo [Último] <Último>:». Con un punto, el cuadro se abre con su formato; con Intro, con el último usado.
- **P-3 Abultamientos en *Intercambio de Ejes*:** si el plano se conserva (`KeepsPlan`), los arcos se conservan y cambian de signo cuando hay simetría (`MirrorsPlan`); si no, se quedan solo los vértices y se avisa «*n* arcos convertidos en tramos rectos».
- **P-4 Símbolo actual del dibujo:** se guarda en los datos extendidos de la definición `ITCP_PUNTO` (`INGEMISUR_TCP`, «SIMBOLO», código, tamaño); sin ellos, el aspa de siempre. `EnsureBlock` no lo toca.
- **P-5 `ITPUNVIS` tras un formato:** sigue devolviendo los atributos a la definición del bloque (es su función; *Redibujar Puntos* del menú). Se dice en su ayuda: «restablece la posición y la altura de los textos».

## Estrategia de pruebas
- **`CoreTests` → `Puntos054Tests.cs`** (valores de §70 y datos de `_pruebas\puntos_054\` vía `ITCP_PRUEBAS25`):
  - `PointLocate`: el punto 5 de `Demo1.pun`, margen 10 → centro (260,736; 284,925), altura 20; nombres con espacios y minúsculas; repetidos; inexistente.
  - `PointScale`: 2 a 1:1000 → 1 a 1:500; factor; `MatchBlocks` con un bloque a 0,5 mm (sí), a 2 mm (no), `BASE` (no), girado o no uniforme según la casilla.
  - `Uncertainty`: la secuencia de §70 (16 con 0,01; asignar 0,05 sin sobrescribir → 16 + 85; eliminar los 16 → 85); negativos rechazados.
  - `Rotate3D`: el punto 5 con origen (250, 250, 40), eje X 100 → (260,736; 242,870; 74,925) y después eje Z 100 → (257,130; 260,736; 74,925) a ≤ 0,001; eje Y con un caso calculado a mano; 0 y 400 gon; puntos sin cota.
  - `AxisSwap`: (100, 200, 10) con X ← Y, Y ← −X → (200, −100, 10); avisos de coordenada sin usar o repetida; `KeepsPlan`/`MirrorsPlan`; `Demo1.pun` → NXYZ con 101 líneas, nombre y 3 decimales, y cada valor a ≤ 0,5 del de `Demo1_ejes.PUN` de tcpMDT (enteros); líneas malas contadas.
  - `PointStyle`: el formato por defecto da exactamente la geometría y las posiciones del `ITCP_PUNTO` actual; los 20 símbolos dan geometría dentro de ±tamaño/2.
  - Rendimiento: `MatchBlocks` con 10 000 puntos y 10 000 bloques en < 1 s; `Find` con 100 000 puntos en < 0,5 s.
  - `MenuTests`: recuentos del menú y la cinta y los siete pares texto = orden.
- **Sonda `ITPRUEBA054`** en BricsCAD V25 (cerrado; copia de `config.xml` y restauración): lo de arriba dentro del CAD, más RNF-2 y un deshacer por orden.
- **Pasada en pantalla** (con aviso previo, entras por Escritorio remoto de Chrome) de las siete órdenes: el hipervínculo abriendo de verdad, los cuadros y sus vistas previas, el formato y la escala a la vista.

## Riesgos
- **Escribir datos extendidos** con `o.XData = …` sustituye solo la aplicación que se pasa en AutoCAD; en BricsCAD se comprueba en la sonda (RNF-2), porque si borrase las demás se perderían hipervínculo e incertidumbres al editar.
- **Atributos al escalar:** algunos CAD no arrastran los atributos con el bloque (ya visto en la 021); se escalan uno a uno y se comprueba.
- **Hipervínculo en BricsCAD:** dónde lo guarda (en AutoCAD, datos extendidos `PE_URL`) y si Ctrl+clic lo abre: se mira en la sonda y en pantalla.
- **Sustituir una polilínea por una 3D** pierde el manejador (solo en ese caso, como dice la spec); se cuenta en el mensaje.
- AutoCAD no se puede compilar aquí: lo específico de CAD queda sin probar en AutoCAD.

## Sin cambios de formato ni dependencias
Secciones opcionales nuevas en `config.xml` (`PointEdit.Locate`, `Scale`, `Uncertainty`, `Format`, `Rotate3D`, `AxisSwap`). En el dibujo: la aplicación de datos extendidos `ITCP_INC` (nueva, aparte) y los datos «SIMBOLO» en la definición del bloque; `INGEMISUR_TCP` de los puntos no cambia de forma.

## Tareas (se detallan en `tasks_054.md` tras aprobar)
T0 pruebas del núcleo en rojo · T1 `PointLocate` y `PointScale` · T2 `Uncertainty` y `Rotate3D` · T3 `AxisSwap` (polilíneas y fichero) · T4 `PointStyle` y los 20 símbolos · T5 servicio CAD (hipervínculos, incertidumbres, escala, formato, símbolo, polilíneas) · T6 las siete órdenes · T7 ajustes, cuadros, vistas previas y `HyperlinkListForm` · T8 menú, cinta, ayuda, README y sonda · T9 sonda, pasada en pantalla, validación y cierre.
