# Plan 061 — Ejes ▸ Acotar y rotular

**Spec:** `spec_061.md` (aprobada el 08/12/2026, «Sí, apruebo»; D-1 a D-8 como se proponen) · **Estado:** hecho (aprobado el 08/12/2026) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`PlanAxis` / `AxisElement` (006, 057-060):** elementos (recta, arco, clotoide con A y radios), `PointAt(s)` con azimut, `RadiusAt`, `EndAzimuth`, `ToNodes`; `AxisQuery.PointAt/Project`.
- **`AxisService` (CAD):** `IsAxis`, `Load`, `Create`, `VerticesOf`; los comandos de la 060 sustituyen el eje **en el sitio** (mismo manejador), de modo que el enlace por manejador de la acotación sobrevive a *Invertir*, *Desplazar PK* y *Recortar*.
- **`CadUtil`:** `EnsureLayer`, `EnsureTextStyle`, `SetXData/XKind/GetXData`, `TextStyleNames`; `Prompts.Select/ZoomTo` y los cuadros de la 060 (`AxisCreateForms`, `TraceAxisForm`, `TraceUi`) como patrón.
- **`GeomUtil.FormatPk`** da «0+748.027»; tcpMDT **quita los ceros finales** (« 0+700 », « 0+000 »), así que hace falta un formateador propio en el núcleo.
- **Ajustes (`config.xml`):** las clases de `Settings.cs` con atributos y el cuadro `SettingsPanel`.

## Cambios en el núcleo (`src/IMTerra.Core/Axis/`)
- **`AxisUnits` (nuevo, RF-1):** recorre `PlanAxis.Elements` y agrupa **unidades de curva**: clotoide de entrada (si la hay) + arco (o clotoide entre dos radios) + clotoide de salida (si la hay). Un arco tras otro es otra unidad. Cada unidad da inicio y fin (PK, punto, azimut), PI (intersección de las tangentes), radio con signo, parámetros A de entrada/salida, longitudes (total, circular, de clotoide) y tangentes (circular `T`, con signo según §77.3: la tangente de la unidad Clotoide-Circular sale negativa). Devuelve también la lista de **vértices** (inicio, una por unidad, final) con su número `V-n`.
- **`AxisDimFormat` (nuevo):** `Pk(pk)` → « 0+762.798 » (km, «+», metros con tres cifras enteras y hasta tres decimales sin ceros finales, espacios a ambos lados), `Radius(r)` → «R=97.727»/«R=40» y `Parameter(a)` → «A=42.574» (tres decimales sin ceros finales).
- **`AxisDimOptions` y `DimMarkOptions` (nuevos, RF-2/RF-5):** intervalo corto/largo, longitud, prolongación y modo de texto (`None/Left/Center/Right`) de cada marca; singulares con `Interior/Exterior/Ignore`; PI; invertir; lista de PKs específicos; escala, altura de texto, capa, estilo y rotular nombre. Valores por defecto de tcpMDT (10/100, 3/0/Sin, 7/15/Izquierda, 7/30/Derecha/Interior, escala 1000, altura 1,5, `EJE-ACOTACION`, `STANDARD`).
- **`AxisDimensioning` (nuevo, RF-2):** `Build(PlanAxis, AxisDimOptions)` → `DimResult` con `DimLine` (dos puntos, tipo de línea) y `DimText` (contenido, punto de inserción, punto de alineación, altura, giro, justificación H/V) y el rótulo del nombre en la capa `EJE_PK`.
  - Marcas centradas en el eje y perpendiculares; la prolongación va al lado del texto; todas las medidas × escala/1000.
  - Cortas cada intervalo de PK saltando las posiciones de las largas y de los nodos; largas cada intervalo largo; singulares en cada nodo con los textos del elemento que acaba y del que empieza; el último nodo solo «RECTA».
  - *Invertir*: giro + π e intercambio de justificaciones; **PI**: tangentes de cada unidad (`AxisUnits`); **PKs específicos**: marcas largas con su texto (sin duplicar).
  - Las posiciones exactas de textos (punto de inserción y de alineación) se ajustan con los volcados `acot_*.txt` en T1 (ver Riesgos).
- **`AxisAlignmentTables` (nuevo, RF-3):** por unidad, `Title` y la lista de pares etiqueta/valor (`Circular`: VERTICE3; `Circular-Clotoide` y `Clotoide-Circular`: VERTICE6; resto: genérico, D-2), más `Block(n)`: el rectángulo (20 de ancho, título de 2, filas de 2, borde inferior 1) y las posiciones de las etiquetas (0,25) y los valores (19,75, alineados a la derecha) y `Place(...)`: posición de cada cuadro (el primero en el punto indicado; los demás por la regla ajustada en T3).
- **`CurvatureDiagram` (nuevo, RF-4):** línea base, vértices de la polilínea (ordenada = Factor/R con signo; 0 en rectas; escalón en cambios de radio; rampa en clotoides) y textos (PK de inicio sin formato km, «L=», «R=»/«A=»/«RECTA», PK final y nombre del eje).

## CAD (`src/IMTerra`)
- **`Cad/AxisDimensionService.cs` (nuevo):**
  - `Dimension(tr, db, id, options)` dibuja el `DimResult` (LINE y DBText con alineación de dos puntos), en capas con color, con datos extendidos `INGEMISUR_TCP` («ACOTACION» + manejador del eje); **borra antes** la acotación anterior de ese eje (por datos extendidos). Carga el tipo de línea `ISO03W100` (`acadiso.lin`; si falta, `ACAD_ISO03W100`, que es como se llama en el `acad.lin` de AutoCAD; después `DASHDOT` o `TRAZO_Y_PUNTO`, su nombre en AutoCAD en castellano; y si no, continuo).
  - `Clear(tr, db, id)` borra las entidades con el manejador de ese eje y devuelve cuántas; el nombre del eje va a `EJE_PK`.
  - `RotateTables(...)` crea las definiciones `ITCP_VERTICE3`/`ITCP_VERTICE6` (rectángulo, definiciones de atributos `T`, `C1..Cn`, `V1..Vn` y texto de altura 1) si no existen e inserta un bloque por unidad con sus atributos, en la capa actual, con la escala elegida.
  - `Curvature(...)` dibuja la línea y la polilínea en `PERLONG-CURVATURA` (color 42) y los textos en `PERLONG-CURVATURA_TEXTOS` (color 42; los textos en color 7) y el nombre del eje en la capa actual.
- **`Commands/AxisDimensionCommands.cs` (nuevo, RF-6):** `ITEJEACOTAR` («Seleccione un <eje>/Varios/Todos:»), `ITEJEDESACOTAR`, `ITEJEROTULAR` y `ITEJECURVATURA`, con los textos de tcpMDT; *Todos* recorre los ejes con `AxisService.IsAxis` y desactiva «PKs Específicos». Los cuadros guardan lo último elegido (D-3).
- **`UI/AxisDimensionForms.cs` (nuevo):** «Acotación de ejes» (con vista previa de las marcas, RNF-3), «Marcas de Acotación» (normal y con Interior/Exterior/Ignorar), «PKs del eje» (lista con *Designar <*, *Cambiar*, *Borrar*, *Leer*, *Grabar*, *Limpiar*), «Rotular de Alineaciones» (MDT y MOP Chile con aviso, D-6) y «Dibujo de Diagrama de Curvatura».
- **Casillas «Acotar Eje» (RF-7):** `TraceAxisForm` y los comandos de la 057/058/060 (`ITALINEJE`, `ITALINCALCULAR`, `ITEJEDIBUJAR`, `ITEJECIRCULAR`, `ITEJEENTRADA`) habilitan la casilla y llaman a `Dimension` con los valores guardados al aceptar.
- **Ajustes:** nueva sección `AxisDimension` en `config.xml` (cambio de configuración declarado en la spec, D-3); lectura tolerante de versiones anteriores.
- **Menú, cinta y ayuda (RF-8):** `MdtMenuData` (*Acotar Eje*, *Borrar acotación*, *Dibujar Diagrama Curvatura*, *Rotular Alineaciones*), `CommandTable` (panel «Acotar y rotular ejes», 4 botones), `Plugin.cs` (ayuda) y README.

## Pruebas (`tests/CoreTests/Ejes061Tests.cs`, primero)
- **Lector de volcados** (`DumpReader`): lee los `acot_*.txt`, `curv_textos.txt` y `rotalin_*.txt` de `ITCP_PRUEBAS25\ejes_061\` y los convierte en listas de `LINE`/`TEXT`/atributos. Se compara **por emparejamiento**, no por orden (el volcado va en orden inverso de creación): cada oráculo se empareja con el elemento generado de mismo contenido (o mismos extremos) más cercano; tolerancia 3 mm y 1e-3 rad; el contenido de los textos, idéntico.
- **Oráculos de §77** (eje: `t09b_adaptar_recta.EJE`, `ejes_060\`):
  - acotación por defecto: 87 `LINE` y 38 `TEXT`; *Invertir*; PI (8 líneas); escala 500 y nombre (`eje_pk_capa.txt`); textos a la derecha/izquierda con prolongación; PKs específicos (55, 275,25 y 500);
  - unidades de curva y atributos de los cuatro cuadros MDT (`rotalin_mdt_inserts.txt`) y de los seis de `Eje1` (`rotalin_todos_inserts.txt`); posiciones de los cuadros a ≤ 1 m (D-1);
  - diagrama: 20 vértices (`curv_polilinea_vertices.txt`), textos y capas.
- **Casos límite:** eje sin curvas (sin PI ni cuadros), intervalo 0, PK específico fuera de rango, escala 1000 frente a 500, ida y vuelta de las opciones en `config.xml`.
- **`MenuTests`:** 4 entradas más cubiertas y el panel nuevo (conteo de botones).
- **Rendimiento:** acotar un eje de 200 elementos y 5 km con marcas cada 10 m ≤ 300 ms en el núcleo.

## Sonda (`Cad/AxisDimensionProbe.cs`, `ITPRUEBA061`)
- Con `Run…` y sin cuadros: crea el eje de `t09b` en un dibujo nuevo, lo acota con los valores por defecto y comprueba el recuento (125) y las capas; acota con PI/escala/invertir; *Borrar acotación* deja 0 y el mensaje con un eje sin acotar; *Todos* con tres ejes y borrar uno deja los otros; rotula con estilo MDT (4 bloques con los atributos de §77.3, y bloques `ITCP_VERTICE3/6` definidos); dibuja el diagrama (2 + 31 entidades).
- Cuadros pintados y capturas; casillas «Acotar Eje» de los cuadros existentes; menú, cinta y ayuda.

## Riesgos
- **Posición exacta de los textos** (punto de inserción + de alineación) y de los cuadros: sin fórmula documentada; se ajusta con los volcados. Si alguna no cuadra, se declara una diferencia con la distancia medida.
- **Tipos de unidad sin oráculo** (clotoide-circular-clotoide, compuestas): cuadro genérico, no verificado (D-2).
- **Tipo de línea `ISO03W100`:** puede no estar cargado en AutoCAD/BricsCAD según el `acad.lin`; plan B descrito.
- **Datos extendidos de la acotación:** si un eje se sustituye con un manejador nuevo (no ocurre en la 060), la acotación queda huérfana; *Borrar acotación* la limpia por manejador.
- **AutoCAD** no se compila aquí: las fuentes compartidas usan las mismas API que la 060.

## Decisiones del plan (a confirmar)
- **P-1, núcleo sin CAD:** toda la geometría de marcas, textos, cuadros y diagrama va en el núcleo; el CAD solo dibuja.
- **P-2, primitivas neutras:** `DimLine` y `DimText` (justificación H/V y punto de alineación); el CAD las pasa a `Line` y `DBText`. *Alternativa descartada:* `MText` (tcpMDT usa `TEXT`).
- **P-3, enlace por manejador del eje** con datos extendidos de IM-Terra (D-8); el cuadro *Borrar acotación* usa ese enlace.
- **P-4, bloques propios** `ITCP_VERTICE3/6` creados por código con la geometría observada (D-4); sin leer los DWG de tcpMDT.
- **P-5, comparación por emparejamiento** con los volcados de tcpMDT (tolerancia 3 mm).
- **P-6, formateador de PK propio** (`AxisDimFormat`), sin cambiar `GeomUtil.FormatPk`.
- **P-7, estilo MOP Chile:** solo el aviso (D-6); los volcados `rotalin_mop_*` quedan para una spec posterior.

## Tareas (borrador para `tasks_061.md`)
- T0: pruebas y lector de volcados.
- T1: `AxisDimFormat`, `AxisDimOptions` y `AxisDimensioning` (marcas, textos, invertir, PI, PKs, nombre).
- T2: `AxisUnits`.
- T3: `AxisAlignmentTables` (valores, bloque y colocación).
- T4: `CurvatureDiagram`.
- T5: servicio del CAD (acotar, borrar, bloques, diagrama), ajustes y enlace por manejador.
- T6: órdenes y cuadros; casillas «Acotar Eje» de los cuadros existentes.
- T7: menú, cinta, ayuda y README.
- T8: sonda `ITPRUEBA061`.
- T9: comprobación (CoreTests, compilación, sonda, pantalla), validación y commit local.
