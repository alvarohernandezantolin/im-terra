# Plan 064b — Longitudinales ▸ perfil dibujado

**Spec:** `spec_064b.md` (aprobada el 11/12/2026, «Sí, apruebo»; D-8 a D-16) · **Estado:** aprobado (11/12/2026, «Sí, apruebo»; P-1 a P-5 como se proponen); hecho (11/12/2026, `VALIDACION_064b.md`) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`ProfileDrawer.DrawLongitudinal` y `ComputeLayout`:** dibujan el perfil con su guitarra. El terreno lleva los datos `PERFIL` (marco: origen, plano de comparación, exageración, PK inicial, filas de guitarra).
- **`ProfileFrame.ToDrawing/FromDrawing`** y **`ProfileDrawer.AddGuitarRow`** (lo usan las rasantes).
- **El vínculo de las matrices de transversales (034b):**
  - `CrossLink` con `ToText`/`Parse`;
  - `CrossDrawService.SaveLink`/`UpdateLink`/`DeleteLink`/`LoadLinks`, con un `Xrecord` por matriz en el diccionario `ITCP_TRADIB`.

  Es el modelo del vínculo del perfil.
- **063b:** `ITTRAPLANTAPUN` (círculos, bloque o círculo en planta y listado) y `ITTRAPROPIEDADES` (cuadro de solo lectura).
- **064a:** `LonFile`, `LonEdit` (desplazar, invertir) y `LonEntryForm`.
- **`AxisQuery.Project`/`PointAt`**, **`CrossCommands.PickAxis`/`LoadAxisFile`**, **`CrossConvertService.ReadPoints`**, ventana de listados y `OptionsForm` con vista previa.

## Núcleo (`IMTerra.Core/LongProfile/`)
- **`ProfileLink.cs`** (RF-1):
  - `ProfileLink { Name; LonPath; AxisPath; SurfacePath; ProfileFrame Frame; Length; OptionsXml; List<string> Base; List<ProfileLinkExtra> Extras }`;
  - `ProfileLinkExtra { Kind ("TERRENO", "PROYPUN", "PROYPOL", "PLANTA", "ROTULO", "BLOQUE", "TEXTO"); Name; List<string> Handles }`;
  - `ToText`/`Parse` como `CrossLink`.
- **`ProfileTools.cs`** (RF-2 a RF-6):
  - `Properties(IList<LonPoint>)` → PK inicial, final, longitud, cotas inicial, final, mín., máx. y media = (mín + máx)/2, y sus filas para el cuadro;
  - `ProjectPoints(axis, frame, length, points, options)` → por punto: PK, desplazamiento, cota, (x, y) en el perfil, si es exterior y el texto («N / D:desp / código / Z:cota», según lo marcado). Exterior = PK fuera del perfil o cota por debajo del plano de comparación (P-5);
  - `ProjectPolyline(axis, frame, vertices)` → vértices en el perfil (PK y cota), omitiendo los que caen fuera del eje;
  - `PlanPoint(axis, frame, x, y)` → PK, cota, X, Y (RET 0); `PlanPolyline(axis, lon)` → XYZ de cada vértice; filas del listado «Puntos»;
  - `Label(frame, x, y, options)` → textos «PK …» y «Cota …»;
  - `BlockAt(frame, terrain, x, height)` → posición del bloque (cota del terreno + altura) y del texto vertical (5 alturas por debajo);
  - `TextBetween(p1, p2)` → punto medio y anchura.

## CAD (`src/IMTerra`)
- **`Cad/ProfileLinkService.cs`:**
  - diccionario `ITCP_PERLON`, con un `Xrecord` por perfil (P-1);
  - `Save`, `Update`, `Delete` y `LoadAll`;
  - `LinkOf(tr, db, id, out key)`: busca el perfil al que pertenece cualquier entidad, por manejador;
  - `Register(key, kind, name, ids)`: añade lo creado a los extras del vínculo.
- **`ITPERLON`** (RF-7, D-12):
  - nuevo origen «Fichero .LON» (`OrigenTerreno.Fichero` y `LonFile` en `LongProfileOptions`): el perfil es el del fichero, sobre una alineación recta de su longitud y con PK inicial el del primer vértice;
  - al dibujar, los manejadores de lo creado se toman de las entidades con manejador mayor que el `HandSeed` previo (P-3);
  - se guarda el vínculo con el nombre, los ficheros, el marco, las opciones en XML y los manejadores base;
  - la clave del vínculo va al final de los datos `PERFIL` del terreno (`ReadProfile` sigue leyendo los 17 primeros).
- **`Commands/LonDrawnCommands.cs` (nuevo)**, con las 11 órdenes de D-11:
  - `ITPERBORRAR`: entidad → vínculo → borra base y extras (D-13) y el vínculo; mensaje con el número borrado.
  - `ITPERPROPIEDADES`: entidad → vínculo → `ProfileTools.Properties` del `.LON` (o del terreno dibujado si no hay `.LON`) → cuadro de solo lectura, como `ITTRAPROPIEDADES`.
  - `ITPERREVISAR`: entidad (o Intro → `.LON`) → `LonEntryForm` con tres botones nuevos (*Desplazar P.K.*, *Desplazar Cotas* e *Invertir*, con `LonEdit`).
    - Al aceptar se guarda el `.LON` con `.BAK` y se redibuja la base del perfil en el mismo origen con las opciones guardadas. Los extras se conservan (P-4).
    - Sin `.LON` en el vínculo, se pide uno para guardarlo.
  - `ITPERINCORPORA`: entidad → `.LON` → cuadro (capa `PERLONG-TERRENO2`, color, nombre de la fila) → polilínea con el marco y fila de guitarra con `AddGuitarRow` (P-2) → extras «TERRENO».
  - `ITPERPROYPUN`:
    1. entidad → eje (el del vínculo si existe; si no, designado o `.EJE`);
    2. cuadro: puntos del dibujo, designados o de fichero; marca o bloque; número, desplazamiento, cota y código; ignorar exteriores; altura; capa;
    3. por punto, una línea de la flecha al texto y un MText (D-14) → extras «PROYPUN».
  - `ITPERPROYPOL`: entidad → eje → designar polilíneas 3D o una capa → polilíneas en «capa + _Alzado» → extras «PROYPOL».
  - `ITPERPLANTAPUN`: como `ITTRAPLANTAPUN`:
    - entidad → eje → cuadro (bloque del dibujo o círculo, escala 0,1, capas `LONG_PTPROY_ALZADO`/`_PLANTA`) → clics;
    - círculo de radio 0,1 en el perfil y bloque o círculo en planta con Z;
    - listado «Puntos»;
    - los círculos del perfil van a los extras «PLANTA».
  - `ITPERAPLANTA`: entidad o `.LON` → eje → `Polyline3d` en la capa elegida.
  - `ITPERROTULAR`, `ITPERBLOQUE` e `ITPERTEXTO`: cuadro → entidad → clics → TEXT, INSERT y MText (D-15) → extras.
- **`UI/LonDrawnSettings.cs`:** ajustes `Incorpora`, `ProjectPoints`, `ProjectPolyline`, `PlanPoints`, `ToPlan`, `Label`, `Block` y `Text` en la sección `Longitudinales` de `config.xml`, con los valores por defecto de tcpMDT y la *Capa* de D-16.
- **`UI/PreviewsLonDrawn.cs`:** vista previa de cada cuadro sobre un perfil de muestra (marcas con sus textos, polilínea proyectada, círculo y bloque, rótulos con prefijo y decimales, bloque con su altura, texto entre dos puntos).
- **Menú y cinta:**
  - `MdtMenuData`: las 11 entradas;
  - 11 botones en el panel «Perfiles» de `CommandTable`;
  - `Plugin.cs`, README y `MenuTests` (en el menú, hechas +11 y pendientes −11).
- **Sonda `Cad/LonDrawnProbe.cs` (`ITPRUEBA064B`):**
  - dibuja `Solera.LON` con `ITPERLON` (origen fijo y H 1000/V 100) y comprueba el marco frente a tcpMDT (plano de comparación 1232,50);
  - pasa las rutinas de las 11 órdenes comparando posiciones relativas al marco con `paso0_064b.dxf`:
    - marcas;
    - polilínea `_Alzado`;
    - círculos y listado;
    - polilínea en planta;
    - rótulos, bloque y texto;
  - *Borrar* deja el dibujo sin las entidades del perfil;
  - comprueba ajustes, vistas previas, menú y cinta.

## Pruebas (`tests/CoreTests/Longitudinales064bTests.cs`, primero)
Con los oráculos de `ITCP_PRUEBAS25\longitudinales_064b`; las posiciones del DXF se pasan al marco de tcpMDT (x₀ 468962,697; y₀ 4169442,89; plano de comparación 1232,50; 10 de Y por metro).
- `TestProfileLink064b`: el vínculo de ida y vuelta (con manejadores y extras).
- `TestProfileProperties064b`: `Solera.LON` → 0; 358,332; 358,332; 1234,047; 1234,412; 1232,863; 1235,102; 1233,982.
- `TestProjectPoints064b`: los 14 puntos de `puntos_regresion2.txt` con `Solera.EJE` → (PK, cota) y textos de las 14 MLEADER (número, D con 3 decimales, código, Z con 3). Con *ignorar exteriores*, los 14 fuera, como tcpMDT.
- `TestProjectPolyline064b`: `polilinea3d.txt` → los 4 vértices de la POLYLINE `_Alzado`.
- `TestPlanPoints064b`: los dos clics (círculos del DXF) → las filas del listado (PK 66,725 y 211,278; X, Y y Z). `Solera.LON` → los 92 vértices de la POLYLINE de planta.
- `TestLabels064b`:
  - rótulo del clic → «PK 265.48» y «Cota 1235.70»;
  - bloque con altura 2 en el PK 324,225 → (469286,922; 4169487,785) y texto en (−, −7,5);
  - texto entre dos puntos → anchura y punto medio.

## Riesgos
- **Marco igual que tcpMDT:** `ComputeLayout` elige su propio plano de comparación. Si no da 1232,50 con `Solera.LON`, la sonda compara posiciones relativas al marco y la diferencia se declara.
- **Manejadores por `HandSeed`:** si otra orden crea entidades a la vez (no pasa en una orden modal), se colarían en el vínculo. Se comprueba que todas estén en el espacio modelo y en las capas del perfil.
- **Tamaño del panel «Perfiles»:** pasa de 4 a 15 botones; si molesta, se agrupan en un desplegable en la cinta.

## Decisiones del plan (aprobadas el 11/12/2026)
- **P-1:** el vínculo va en un `Xrecord` por perfil en el diccionario `ITCP_PERLON`, como el de transversales.
- **P-2:** en *Incorpora*, la fila nueva va debajo de la guitarra (`AddGuitarRow`), sin redibujar el perfil.
- **P-3:** los manejadores de lo que dibuja `ITPERLON` se recogen por `HandSeed`.
- **P-4:** *Revisar* redibuja solo la base del perfil; lo incorporado y lo añadido se conservan registrados.
- **P-5:** un punto es exterior si su PK está fuera del perfil o su cota por debajo del plano de comparación. Es lo que hizo tcpMDT con los 14 puntos del Paso 0.
