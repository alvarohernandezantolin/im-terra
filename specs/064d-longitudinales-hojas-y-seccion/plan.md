# Plan 064d — Longitudinales ▸ Hojas de Cartografía y Sección en Perfil

**Spec:** `spec_064d.md` (aprobada el 11/12/2026, «Sí, apruebo»; D-22 a D-28) · **Estado:** aprobado (11/12/2026, «Sí, apruebo»; P-1 a P-5 como se proponen); hecho (11/12/2026, `VALIDACION_064d.md`) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **064b:**
  - `ProfileLink` (texto `CLAVE=valor`; las claves que no conoce se ignoran, así que añadir una no rompe los vínculos guardados);
  - `ProfileLinkService` (`Register`, `CreatedSince`, `LinkOf`);
  - `LonDrawnCommands.DrawLinked`, `PickProfile`/`ProfileOf` y `LayerOr`;
  - *Borrar Perfil* borra todos los extras.
- **`AreasSegment.At(d, pks, true)`** (spec 038): el perfil de proyecto (`ProjectProfile`: vértices de la sección y terreno del `.TRA`, interpolado si no hay perfil en ese PK) de un segmento en unos PK.
- **`AreaMeasure.Measure(p, AreaOptions)`**: áreas `Cut` (desmonte) y `Fill` (terraplén), las mismas que da `ITAREAS`.
- **`SegmentFiles.Load`**, **`SegmentCommands.LoadSegment`** e **`ITSEGPERFILES`**.
- **`AxisQuery.PointAt`/`Project`** y **`AxisEje.Read`**.
- **`BdcLocator.DefaultTcpMdtRoots()`/`DefaultLanguages()`** para encontrar `Config\<idioma>\perfiles\HOJAS.DAT` de tcpMDT.
- **`OptionsForm`** con vista previa.

## Núcleo (`IMTerra.Core/LongProfile/`)
- **`PaperFormats.cs`** (RF-1):
  - `PaperFormat { Name; Width; Height; Left; Right; Top; Bottom }` (mm);
  - `Read(path)`: una línea por formato, «nombre ancho alto m1 m2 m3 m4»;
  - `Defaults`: los cinco de tcpMDT (DIN-A0 a A3 y USER);
  - `Find(roots, langs)`: la ruta del `HOJAS.DAT` de tcpMDT, si existe.
- **`CartoSheets.cs`** (RF-2 y RF-3):
  - `LengthPerSheet(format, hScale, titles = 100)` = (ancho − m1 − m2 − títulos) × escala / 1000;
  - `Build(axis, pk0, pk1, length, before, after, height, hScale)` → `List<CartoSheet>`;
  - `CartoSheet { Index; PkStart; PkEnd; Corners[4] }`;
  - cada hoja i va de PK₀ + i·L − antes a PK₀ + (i+1)·L + después. El rectángulo tiene ese largo y el ancho de la ocupación × escala / 1000, sobre la cuerda entre los puntos del eje en esos PK; más allá del eje se sigue su tangente;
  - el anclaje exacto (P-3) se ajusta con los 4 marcos del DXF: primero centrado en el punto medio de la cuerda y, si no cuadra, se prueban el inicio y el centro de la cuerda.
- **`ProfileSection.cs`** (RF-4):
  - `ProfileSection.At(SegmentData d, double pk, AreaOptions o)` → `ProfileSectionResult { Pk; UsedPk; Profile (ProjectProfile); Cut; Fill; Text }`;
  - usa `AreasSegment.At(d, [pk], true)`. Fuera del rango del segmento, o si el cálculo falla, prueba el PK calculable más cercano (los de `PavementSegment.Pks` con intervalo 5) y lo dice en el texto;
  - el texto es «P.K.:%0.3f  Sd:%0.3f  St:%0.3f», como `long.msg` 4,64;
  - `Drawing(result, x, y, zAxis, exaggeration, margin)` → polilíneas de la sección y del terreno, rectángulo del marco y posición del texto. D-28: escala 1:1 en horizontal, exageración vertical del perfil, la rasante del eje en (x, y) y 2 m de margen.
- **`ProfileLink`:** campo nuevo `SegmentPath` (línea `SEGMENT=` en Base64) (D-24).

## CAD (`src/IMTerra`)
- **`Commands/LonSheetCommands.cs` (nuevo)**, con las 2 órdenes de D-22.
  - **`ITPERHOJAS`:**
    1. cuadro `LonSheetsOptions`;
    2. eje: designado o `.EJE` (`CrossCommands.PickAxis`/`LoadAxisFile`);
    3. *Limpiar Capa* borra antes las polilíneas de la capa con datos extendidos «HOJACARTO»;
    4. dibuja una polilínea cerrada por hoja en la capa del cuadro (D-27), con datos extendidos «HOJACARTO» (escala H, escala V, solape anterior, solape posterior, papel, número) y el número como texto en el centro (P-2);
    5. mensaje con el número de hojas y la longitud por hoja.
  - **`ITPERSECCION`:**
    1. cuadro `LonSectionOptions`;
    2. perfil (`PickProfile`) → segmento: `link.SegmentPath` o, si no hay, un `.ITSEG` pedido (y se guarda en el vínculo) → `SegmentFiles.Load`;
    3. puntos del perfil uno tras otro (Intro para terminar). Cada punto se pasa a PK con el marco, `ProfileSection.At` calcula la sección y la cota de la rasante en el eje es la del perfil en ese PK;
    4. dibuja terreno y sección (si están marcados), el marco y el texto. Con *Representar como bloque*, todo va en un bloque anónimo insertado en el punto designado;
    5. todo va a los extras «SECCION» del vínculo.
- **`ITSEGPERFILES`** (RF-7): la longitudinal se dibuja con `LonDrawnCommands.DrawLinked`, y no con `ProfileDrawer.DrawLongitudinal` directamente. El vínculo guarda `SegmentPath`. Los transversales siguen igual.
- **`UI/LonDrawnSettings.cs`:**
  - `LonSheetsOptions`: papel (lista de `HOJAS.DAT`), escalas H y V, longitud por hoja (0 = calculada, D-26), solapes, ocupación (0 = la mitad de la altura del papel), capa HOJAS, limpiar capa y altura del número;
  - `LonSectionOptions`: terreno, sección, textos, marco, como bloque, altura de texto, margen (2 m) y capa (vacía = la actual);
  - las dos en la sección `Longitudinales` de `config.xml`.
- **`UI/PreviewsLonSheets.cs`:** un eje de muestra con los marcos y su solape; una sección de muestra con marco y texto.
- **Menú y cinta:**
  - `MdtMenuData`: las 2 entradas;
  - 2 botones en «Perfiles» (29; 347 en total);
  - `Plugin.cs`, README y `MenuTests` (en el menú, hechas +2 y pendientes −2).
- **Sonda `Cad/LonSheetProbe.cs` (`ITPRUEBA064D`):**
  1. `ITPERHOJAS` con `Solera.EJE`, DIN-A3, 1:500 y 1:100 → 4 marcos frente a `paso0_064d_hojas.dxf`, con su capa, sus datos extendidos y *Limpiar Capa*;
  2. un `.ITSEG` montado en la carpeta de salida con los componentes de Ejemplo08 (`Solera.EJE`, `.LON`, `.RAS`, `.TRA`, `.PER`, `.SOB`) y la sección tipo `.ITSEC` de la prueba → `ITSEGPERFILES` con vínculo y `SegmentPath`;
  3. `ITPERSECCION` en dos PK, comprobando el texto, las áreas frente a `ITAREAS`, el marco y el bloque;
  4. *Borrar Perfil* quita también las secciones;
  5. ajustes, vistas previas, menú y cinta.

## Pruebas (`tests/CoreTests/Longitudinales064dTests.cs`, primero)
Oráculos en `ITCP_PRUEBAS25\longitudinales_064d`; `HOJAS.DAT` se copia a esa carpeta para la prueba.
- **`TestPaperFormats064d`:** `HOJAS.DAT` (5 formatos y márgenes); los valores por defecto coinciden con el fichero.
- **`TestSheetLength064d`:** DIN-A3 a 1:500 da 110 m (lo que mostró tcpMDT en §87) y a 1:1000, 220 m. Los demás papeles solo se comprueban con la fórmula, porque en §87 no se vio su longitud por hoja.
- **`TestCartoSheets064d`:** `Solera.EJE`, DIN-A3, 1:500, solapes 5 y 5, ocupación 148,5:
  - 4 hojas;
  - las esquinas de los 4 marcos de `paso0_064d_hojas.dxf` a 0,01 m;
  - PK inicial y final de cada hoja.
- **`TestProfileSection064d`:** con el segmento de Solera de la prueba (componentes de Ejemplo08 y `.ITSEC` sencilla), en dos PK:
  - `Cut` y `Fill` iguales a los de `AreasSegment` + `AreaMeasure` (lo que lista `ITAREAS`);
  - el texto con 3 decimales;
  - un PK fuera del segmento usa el más cercano y lo dice;
  - la geometría del dibujo: rasante del eje en el punto, exageración y marco con margen.
- **`TestProfileLinkSegment064d`:** `SEGMENT=` de ida y vuelta; un vínculo antiguo sin la línea sigue leyéndose.

## Riesgos
- **La sección tipo de Ejemplo08** es un `.SCC` binario de tcpMDT, e IM-Terra no lo lee (su sección tipo es el `.ITSEC` de texto). La prueba y la sonda usan un segmento de Solera con eje, rasante, `.TRA`, peraltes y sobreanchos de Ejemplo08 y una sección tipo `.ITSEC` sencilla escrita para la prueba (calzada, arcén, cuneta y taludes). Se declara.
- **El anclaje de los marcos (P-3)** puede no cuadrar a 0,01 m con ninguna regla simple; entonces se declara la diferencia máxima.
- **El panel «Perfiles»** pasa a 29 botones.

## Decisiones del plan (aprobadas el 11/12/2026)
- **P-1 (resuelve la duda de la spec):** el terreno de la sección es el del `.TRA` del segmento, con `AreasSegment.At`, igual que `ITAREAS`. Si el segmento no tiene `.TRA`, aviso, sin recurrir a la superficie actual. Así las áreas coinciden con las de `ITAREAS`.
- **P-2:** el número de hoja se escribe como texto en el centro del marco, con la altura del cuadro (por defecto 5 mm de papel).
- **P-3:** el anclaje del marco se fija con las pruebas frente al DXF (ver núcleo).
- **P-4:** las secciones con *Representar como bloque* son bloques anónimos, para no llenar la tabla de bloques con nombres.
- **P-5:** `ITSEGPERFILES` pasa a dibujar la longitudinal con el vínculo de la 064b. El dibujo es el mismo; cambia que *Borrar Perfil*, *Propiedades* y las demás órdenes del perfil dibujado lo reconocen.
