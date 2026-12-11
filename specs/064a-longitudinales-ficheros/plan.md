# Plan 064a — Longitudinales ▸ ficheros `.LON`

**Spec:** `spec_064a.md` (aprobada el 11/12/2026, «Sí, apruebo»; D-4 a D-7) · **Estado:** aprobado (11/12/2026, «Sí, apruebo»; P-1 a P-6 como se proponen); hecho (11/12/2026, `VALIDACION_064a.md`) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`LonFile`/`LonDocument` (020):** lectura y escritura del `.LON` (`%8.3f%9.3f` y código, cabecera `*` tal cual). Admite PK repetidos y rechaza los que decrecen.
- **`TraFile`/`TraDocument`:** perfiles con PK y vértices (desplazamiento, cota y código en `TraPoint.Layer`).
- **`CrossEdit.Save`:** escritura con `.BAK`, el modelo de `ITTRAEDITAR`. Se copia su comportamiento.
- **`GradeCompare` (063):** las reglas de los cortes de *Comparar Rasantes* (inicio, final, vértices, intervalo y distancias) y su `GradeCompareOptions`.
- **`AxisQuery.Project`:** PK y desplazamiento con signo de un punto. En la prolongación del eje marca `Excess ≠ 0`.
- **`AxisEje.FromDocument` y `PlanAxis`:** el eje desde un `.EJE` o uno dibujado, como en `ITTRAPLANTAPUN`.
- **`ProfileFrame.FromDrawing` y `ProfileDrawer.ReadProfile`:** el marco del terreno dibujado por `ITPERLON` (datos `PERFIL`): x = OriginX + (pk − Pk0) e y = OriginY + (z − Datum)·Exaggeration.
- **`PointService`:** los puntos de IM-Terra del dibujo (número, código, X, Y, Z). Lo usa `CrossToolsCommands.DrawingPoints`.
- **`ManualEntryForm` (034):** la tabla de entrada manual de transversales, con *Modo Inserción* y *Borrar*. Es el modelo del cuadro nuevo.
- **`OptionsForm`, ajustes con atributos y ventana de listados (009).**

## Núcleo (`IMTerra.Core/LongProfile/`, carpeta nueva)
- **`LonEdit.cs`** (RF-1 a RF-3):
  - `ShiftPk(doc, newStartPk)`, `ShiftElevation(doc, delta)` e `Invert(doc)`. Devuelven un documento nuevo con la cabecera y los códigos enteros. `Invert` da d' = Lmax − d, recorre los vértices al revés y conserva el orden de los repetidos (D-6).
  - `Merge(first, second)`: unión estable por PK, con los repetidos y la cabecera del primero.
  - `MergeTra(lon, tra, out int replaced, out int added)`, con P-1:
    - en cada perfil, el vértice del eje es el de |desplazamiento| ≤ 1 mm, o el interpolado en 0 sin código;
    - sustituye al vértice del mismo PK o se inserta en su sitio.
  - `Save(doc, path, backup)`: como `CrossEdit.Save`.
- **`LonCompare.cs`** (RF-4):
  - `Rows(LonDocument a, LonDocument b, GradeCompareOptions o)`: los cortes de `GradeCompare` con la cota interpolada de cada perfil. Fuera de un perfil, `NaN` (P-5).
  - `ToTable(rows, name1, name2)`: «Comparación de Longitudinales (1: …; 2: …)» con P.K., Cota Perfil 1, Cota Perfil 2 y Dif. Cota.
  - `ElevationAt(points, pk)`: interpolación lineal que devuelve `NaN` fuera del perfil. La de `CrossFromLon` prolonga los extremos y no sirve aquí.
- **`LonFromTra.cs`** (RF-5, RF-6):
  - `AtOffset(tra, offset, warnings)`: un vértice por perfil, sin código, con la cabecera del `.TRA`. Los PK donde la distancia cae fuera del corte se omiten y se avisa (P-2).
  - `FromSection(tra, pk)`: distancia = desplazamiento − primero, con cotas y códigos. Si el PK no está (1 mm), error con los PK disponibles.
- **`LonRegression.cs`** (RF-7, D-7):
  - `LonRegressionOptions { Start; End; Band; Extra; Extremes; InterpolateZero; UseNumber }` y un informe con los puntos usados, los fuera de franja, los fuera de PK y los repetidos.
  - `Build(PlanAxis axis, IList<PointRecord> points, options, report)`. Pasos:
    1. proyectar cada punto;
    2. filtrar por |desplazamiento| ≤ franja, `Excess == 0` y PK en [Start, End];
    3. ordenar de forma estable y quitar los repetidos (1 mm), quedándose el primero;
    4. resolver las cotas 0: interpolar entre los vecinos con cota, o quitarlas;
    5. añadir los PK adicionales interpolados, con el código «Distancia Especificada»;
    6. si se piden extremos, añadir Start y End extrapolados con los dos vértices vecinos, sin código;
    7. con menos de dos vértices, error.
  - El código del vértice es el del punto o su número (`Name`). Un punto sin código no lleva código (P-3).
- **`LonFromDrawing.cs`** (RF-8):
  - `FromFrame(IList<XY> vertices, ProfileFrame f, pk1, pk2)`;
  - `FromPolyline(IList<XY> vertices, pk0, z0, h, v, pk1, pk2)`.

  Los dos devuelven los vértices dentro de [pk1, pk2], ordenados, sin interpolar en los cortes.
- **`LonManual.cs`** (RF-9): `Insert(points, pk, z, code)`, que rechaza un PK repetido con «Vértice repetido»; `Replace(points, index, pk, z, code)`, que reordena y rechaza un repetido; y `Remove(points, index)`.

## CAD (`src/IMTerra`)
- **`Commands/LonToolsCommands.cs` (nuevo)**, con las nueve órdenes de D-4:
  - `ITPEREDITAR`: `OptionsForm` con la operación (Desplazar P.K., Desplazar Cotas o Invertir), el valor, el `.LON` y la salida (vacía = el mismo, con `.BAK`). Mensaje como el de `ITTRAEDITAR`.
  - `ITPERMEZCLAR` e `ITPERMEZCLATRA`: `OptionsForm` con los ficheros. `ITPERMEZCLATRA` tiene una salida opcional; sin ella, reescribe con `.BAK`.
  - `ITPERCOMPARAR`: `OptionsForm` con los dos `.LON`, PK inicial y final (vacíos = todo el primero), vértices, intervalo y distancias → ventana de listados.
  - `ITPERDETRA` e `ITPERPKTRA`: `OptionsForm` con el `.TRA`, la distancia a eje o el PK (desplegable con los del fichero) y la salida.
  - `ITPERENTRADA`: selector «Guardar» `.LON` (si existe, se carga) → `LonEntryForm` → escribe con `.BAK` si existía.
  - `ITPERREGRESION`:
    1. eje dibujado o `.EJE`, como `ITTRAPLANTAPUN`;
    2. `OptionsForm` con las opciones de RF-7 y *Puntos*: todos los del dibujo o designados (se piden al cerrar el cuadro, P-4);
    3. salida;
    4. mensaje con el informe.
  - `ITPERDEDIBUJO`:
    1. designar una polilínea;
    2. si es el terreno de un perfil de IM-Terra, se usa su marco; si no, un `OptionsForm` con PK inicial, cota inicial y escalas H 1000 y V 100;
    3. intervalo de PK (todo por defecto);
    4. salida.
- **`UI/LonEntryForm.cs` (nuevo):** la tabla Distancia, Cota y Código sobre `LonManual`, hecha como `ManualEntryForm`, pero sin columna de PK de perfil (P-6).
  - Al elegir una fila, sus valores pasan a los campos.
  - *Modo Inserción* sí; sin él, Intro modifica la fila.
  - *Borrar* quita la fila. Los errores se muestran en la barra del cuadro.
- **`UI/LonToolsSettings.cs` (nuevo):**
  - ajustes `LonEdit`, `LonMerge`, `LonMergeTra`, `LonCompare`, `LonFromTra`, `LonPkTra`, `LonRegression` y `LonFromDrawing` en `config.xml`, con valores por defecto de tcpMDT (intervalo 10, franja 5, extremos y cota nula sí, código del punto, escalas 1000 y 100);
  - `LonToolsPreview`: un perfil de muestra que dibuja el efecto de cada opción (desplazamiento, inversión, franja con puntos dentro y fuera, extremos, cortes de la comparación, escalas).
- **Menú y cinta:**
  - `MdtMenuData`: las 11 entradas con su orden (las tres de *Editar* → `ITPEREDITAR`);
  - nueve botones en el panel «Longitudinales» de `CommandTable`;
  - `Plugin.cs` (`ITAYUDA`) y README;
  - `MenuTests`: en el menú, hechas +11 y pendientes −11; en el panel, +9 botones.
- **Sonda `Cad/LonToolsProbe.cs` (`ITPRUEBA064A`):**
  - inserta los 14 puntos de `puntos_regresion2.txt` como puntos de IM-Terra y lanza la rutina de `ITPERREGRESION` con `Solera.EJE`: compara con `r03` y con `r04` (salvo el extremo final, D-7);
  - dibuja `n01_entrada.LON` con la rutina de `ITPERLON` y lo convierte con el intervalo 10-40: un solo vértice (20; 101,7);
  - dibuja la polilínea de `paso0_064a.dxf` y la convierte con 100, 500, 1000 y 100: compara con `d02`;
  - comprueba los cuadros, las vistas previas, el menú y la cinta.

## Pruebas (`tests/CoreTests/Longitudinales064aTests.cs`, primero)
Con los oráculos de `ITCP_PRUEBAS25\longitudinales_064a` (se omiten si faltan) y valores con 0,001:
- `TestLonEdit064a`: `Solera.LON` → `e01` (PK 1000) y `e02` (+50). `e03` sin sus dos últimas líneas, con los códigos enteros de `Solera.LON` (D-6), y con la cabecera conservada.
- `TestLonMerge064a`: `Solera.LON` + `SoleraB.LON` → los 105 vértices de `m01`, en su orden (PK 0 del primero antes que el del segundo).
- `TestLonMergeTra064a`: `SoleraB.LON` + `Solera8.TRA` → `x01`, con 3 sustituidos y 4 añadidos.
- `TestLonCompare064a`: las 131 filas de `c01_comparar.txt`.
- `TestLonFromTra064a`: `t01` (distancia 0), `t02` (2,5) y `p01` (PK 5), más el error con un PK que no existe.
- `TestLonRegression064a`: `Solera.EJE` y `puntos_regresion2.txt`:
  - `r03` (5-150, franja 2,5, sin extremos, número del punto);
  - `r04` (20-85, extremos, cota nula) hasta el PK 80, más el extremo del PK 85 con los dos últimos vértices (D-7);
  - con cota nula desactivada, sin el PK 46;
  - con PK adicionales 50 y 100, 46 → 1230,805 y 50 interpolado entre 46 y 55;
  - franja 0 da error.
- `TestLonFromDrawing064a`: los tres vértices de la polilínea de `paso0_064a.dxf` → `d02`; el terreno de `n01` con su marco (origen, plano 100, exageración 10) y el intervalo 10-40 → `d01`.
- `TestLonManual064a`: los pasos de `n01`:
  1. 0, 50 y 20 insertados en orden;
  2. el 20 repetido se rechaza;
  3. el 20 se modifica a 101,7 D;
  4. se inserta el 80 y se borra.

  El resultado es el contenido de `n01`.

## Riesgos
- **Proyección de los puntos en las curvas del eje:** los PK de `puntos_regresion2.txt` se calcularon con el mismo eje. `r03` da los PK exactos (12, 17…), así que una diferencia apuntaría a `AxisQuery`.
- **Perfiles de IM-Terra partidos en varias polilíneas** (huecos sin cota): solo la primera lleva los datos `PERFIL`. Se busca el marco por la primera y las demás se tratan como polilíneas con ese marco si se designan.
- **Ajustes nuevos en `config.xml`:** se añaden con valores por defecto y no cambian los existentes.

## Decisiones del plan (aprobadas el 11/12/2026)
- **P-1:** *Mezclar con Transversales* añade también los PK del `.TRA` que caen fuera del `.LON`, como tcpMDT.
- **P-2:** *Convertir de Transversales* omite, con aviso, los PK donde la distancia cae fuera del corte.
- **P-3:** en *Regresión*, un punto sin código da un vértice sin código. tcpMDT escribe un espacio final.
- **P-4:** los puntos de *Regresión* son por defecto todos los del dibujo, con la opción de designarlos, en lugar del botón *Seleccionar Puntos* de tcpMDT.
- **P-5:** en *Comparación*, la cota de un perfil fuera de su tramo queda en blanco y no se extrapola.
- **P-6:** *Entrada de Perfil* tiene su propio cuadro (`LonEntryForm`) en vez de adaptar `ManualEntryForm`, que lleva el PK de cada perfil y otro modelo.
