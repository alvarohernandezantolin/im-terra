# Plan 064c — Longitudinales ▸ Líneas Eléctricas (catenaria)

**Spec:** `spec_064c.md` (aprobada el 11/12/2026, «Sí, apruebo»; D-17 a D-21) · **Estado:** aprobado (11/12/2026, «Sí, apruebo»; P-1 a P-5 como se proponen); hecho (11/12/2026, `VALIDACION_064c.md`) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **064b:**
  - `ProfileLink` con sus extras y `ProfileLinkService` (`LinkOf`, `Register`, `CreatedSince`, `EraseHandles`);
  - en `LonDrawnCommands`: `PickProfile`/`ProfileOf` (vínculo y marco de cualquier entidad del perfil), `TerrainOf` (vértices del `.LON` vinculado o de la polilínea dibujada), `LayerOr` y `ShowListing`;
  - *Borrar Perfil* ya borra todos los extras: la catenaria registrada se va con él sin tocar nada.
- **`ProfileFrame.ToDrawing/FromDrawing`** para pasar de (PK, cota) al dibujo y al revés.
- **`CadUtil.SetXData/GetXData`** (aplicación `INGEMISUR_TCP`) para marcar las entidades.
- **Ventana de listados** (`ListingTable`, `ListingForm`), con imprimir y exportar.
- **`LonEntryForm`:** modelo del cuadro con tabla editable y vista previa.

## Núcleo (`IMTerra.Core/LongProfile/`)
- **`CatenaryFile.cs`** (RF-1, D-18):
  - `CatenaryDoc { int Header = 1; double K = 2000, MinClearance = 5, Insulator = 0.5; List<CatenarySupport> Supports }`;
  - `CatenarySupport { Name; Pk; Height; Angle; bool Suspension }`;
  - `Read(path)`/`Read(byte[])`: cabecera de 32 bytes y 48 por apoyo, little-endian y sin relleno; el nombre se corta en el primer 0;
  - `Write(path)`/`ToBytes()`: el mismo formato, con el resto del nombre a ceros; nombres de más de 19 caracteres, error;
  - error claro si el tamaño no es 32 + 48·n.
- **`Catenary.cs`** (RF-2 a RF-5):
  - `Span(a, za, b, zb, K)` → `m` y `c` en forma cerrada, y `Z(pk)`;
  - `Build(doc, terrain, step = 0.5)` → `CatenaryLine`:
    - los apoyos ordenados por PK;
    - por apoyo: PK, cota del terreno (interpolada en los vértices del terreno) y cota de la cabeza;
    - los puntos de la curva (PK, z) de cada vano, desde su apoyo inicial cada `step` y el apoyo final, sin repetir los de los apoyos;
    - avisos: menos de 2 apoyos, apoyos fuera del terreno, dos en el mismo PK.
  - `Verify(line, terrain, minClearance)` → filas (PK, z catenaria, z terreno, diferencia) con diferencia < 0;
  - `ErrorTable(rows)` y `ListingTable(doc)` → filas para la ventana de listados con los títulos de tcpMDT («Catenaria. Errores de distancia», «Catenaria. Listados de Vanos»).

## CAD (`src/IMTerra`)
- **`Commands/CatenaryCommands.cs` (nuevo)**, con las 3 órdenes de D-17:
  - **`ITPERCATENARIA`:**
    1. perfil (`PickProfile`, también sin vínculo);
    2. `.CTN`: diálogo de guardar con «abrir si existe»; por defecto, el nombre del dibujo en su carpeta;
    3. si existe, `CatenaryFile.Read`; si no, los valores por defecto de los ajustes;
    4. abre `CatenaryForm`.
  - **`RunDraw(db, picked, doc, options)`:**
    1. borra la catenaria anterior de ese perfil (D-20), la del grupo `CATENARIA` del vínculo o, sin vínculo, las entidades con sus datos extendidos;
    2. dibuja un LINE por apoyo en `CATENARIA_APOYO` (color 2) y una `Polyline` 2D en `CATENARIA`;
    3. pone datos extendidos `CATENARIA` con el `.CTN` y el manejador del terreno (P-1);
    4. registra lo creado en el vínculo como extra «CATENARIA» (`CreatedSince`).
  - **`ITPERCATBORRAR`:** perfil → borra el grupo «CATENARIA» del vínculo y las entidades marcadas con el manejador de ese terreno (D-21) → mensaje con el número borrado.
  - **`ITPERCATLISTAR`:** perfil (Intro para saltarlo) → `.CTN` (abrir) → `ListingTable` en la ventana de listados.
- **`UI/CatenaryForm.cs` (nuevo):** cuadro propio, no un `OptionsForm`, porque lleva una tabla (P-5).
  - Parámetros K, distancia mínima y cadena, con límites (K > 0, el resto ≥ 0).
  - Tabla de apoyos (Nombre, PK, Altura, Ángulo, Tipo):
    - *Insertar* añade una fila con el nombre siguiente, PK 0, altura 20 y amarre;
    - *Designar <* oculta el cuadro, pide un punto del perfil y añade una fila con su PK;
    - *Borrar* quita la fila.
  - *Verificar* da el aviso o la lista de errores; *Dibujar* llama a `RunDraw` y, si hay errores, enseña antes la lista (D-20); los dos dejan el cuadro abierto.
  - *Aceptar* escribe el `.CTN`; *Cancelar*, no.
  - Vista previa: el terreno, los apoyos y la curva, con los puntos que no cumplen en rojo.
- **`UI/LonDrawnSettings.cs`:** `LonCatenaryOptions` en `Longitudinales`:
  - valores para un `.CTN` nuevo: K 2000, distancia 5, cadena 0,5, altura 20;
  - capas `CATENARIA` y `CATENARIA_APOYO`, color 2 de los apoyos;
  - paso 0,5.
- **Menú y cinta:**
  - `MdtMenuData`: las 3 entradas de *Líneas Eléctricas* con su orden;
  - 3 botones en el panel «Perfiles» (27; 345 en total);
  - `Plugin.cs`, README y `MenuTests` (en el menú, hechas +3 y pendientes −3).
- **Sonda `Cad/CatenaryProbe.cs` (`ITPRUEBA064C`):**
  1. dibuja `Solera.LON` con `ITPERLON` (origen fijo, H 1000/V 100) y lee `Solera.CTN`;
  2. con `RunDraw`, comprueba los 3 LINE y los vértices de la curva frente a `paso0_064c.dxf`, relativos al marco;
  3. comprueba los datos extendidos y el grupo del vínculo;
  4. vuelve a dibujar y comprueba que sustituye la anterior;
  5. con K 50 comprueba la lista de errores;
  6. borra la catenaria con `ITPERCATBORRAR` y comprueba que no queda nada;
  7. vuelve a dibujarla, borra el perfil con `ITPERBORRAR` y comprueba que la catenaria se va con él;
  8. comprueba los ajustes, la vista previa, el menú y la cinta.

## Pruebas (`tests/CoreTests/Longitudinales064cTests.cs`, primero)
Con los oráculos de `ITCP_PRUEBAS25\longitudinales_064c`; las posiciones del DXF se pasan al marco de tcpMDT (x₀ 468962,697; y₀ 4169442,89; plano de comparación 1232,50; 10 de Y por metro).
- **`TestCtnFile064c`:**
  - `Solera.CTN` → K 2000, 5, 0,5 y los 3 apoyos;
  - escribir y volver a leer da lo mismo;
  - los bytes coinciden con el original salvo los del nombre que siguen al 0;
  - un fichero truncado da error.
- **`TestCatenaryCurve064c`:** `Solera.LON` y `Solera.CTN` →
  - las 3 cabezas y bases de los LINE;
  - los 601 puntos distintos de la LWPOLYLINE, a 1e-4.
- **`TestCatenaryVerify064c`:**
  - con K 2000 y con K 200, ningún error;
  - con K 50, el primer error en el PK 8,000 y las 8 filas observadas (z catenaria, z terreno, diferencia) a 1e-3.
- **`TestCatenaryListing064c`:** la tabla de *Listar* con las filas de `l01_listar.txt` (parámetros y apoyos).
- **`TestCatenaryEdge064c`:** menos de 2 apoyos, apoyo fuera del terreno y dos en el mismo PK dan sus avisos.

## Riesgos
- **La lista de errores de tcpMDT** solo se vio desde el PK 8,000 (la ventana mostraba 8 filas). Si la primera fila no era la primera de la lista, la prueba compara solo esas filas y no «el primer error».
- **La cota del terreno:** tcpMDT la interpola en el `.LON`. Sin vínculo se usan los vértices de la polilínea dibujada, que son los mismos.
- **Dibujar con errores:** no se probó en tcpMDT (D-20 decide avisar y dibujar).

## Decisiones del plan (aprobadas el 11/12/2026)
- **P-1:** las entidades de la catenaria llevan datos extendidos `CATENARIA` con el `.CTN` y el manejador del terreno, además del grupo «CATENARIA» del vínculo. Así *Borrar Catenaria* funciona también en perfiles sin vínculo.
- **P-2 (precisa la duda P-2 de la spec):** la cota del terreno sale de `TerrainOf` de la 064b: el `.LON` vinculado si existe y, si no, la polilínea dibujada. Así usa los mismos datos que tcpMDT.
- **P-3:** el muestreo empieza en el apoyo inicial de cada vano, cada 0,5 m, y acaba en el apoyo final. Es lo que da el DXF de tcpMDT, sin el vértice repetido.
- **P-4:** sin vínculo, la catenaria se dibuja igual y se avisa de que *Borrar Perfil* no la quitará.
- **P-5:** el cuadro es propio (`CatenaryForm`) y no un `OptionsForm`, por la tabla de apoyos. Lo que sí está en `config.xml` (valores para un `.CTN` nuevo, capas y paso) se edita con `OptionsForm` desde un botón *Opciones…* del cuadro.
