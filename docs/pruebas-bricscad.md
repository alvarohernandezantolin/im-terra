# IM-Terra en BricsCAD: cómo arrancarlo y probarlo

Guía para quien tenga BricsCAD (**Pro o superior**) y vaya a compilar, cargar y probar IM-Terra. El objetivo no es que todo funcione a la primera, sino **descubrir con datos qué funciona y qué no** y enviar el resultado. Esto es la tarea T3 de la [spec 012](../specs/012-capa-de-compatibilidad-cad/spec.md).

> **Edición de BricsCAD.** Según Bricsys, la API .NET sólo está en la edición Pro o superior. Con la edición base IM-Terra no puede cargarse: si `NETLOAD` falla por eso, anótelo y pare.

## Qué se va a hacer
1. Averiguar la versión de BricsCAD y qué entorno .NET usa (de ella depende cómo se compila).
2. Dejar que una herramienta lea las DLL de BricsCAD y **proponga la correspondencia de nombres** con AutoCAD.
3. Compilar la **etapa mínima** (sólo arranque y diagnóstico), cargarla y generar el informe `ITDIAG`.
4. Compilar la **etapa completa** (todos los comandos) y ejecutar el [guion de pruebas](guion-pruebas.md).
5. Enviar el material (véase al final).

IM-Terra se escribe una sola vez con los nombres de AutoCAD; para BricsCAD se genera una copia de las fuentes cambiando los espacios de nombres según el fichero [`deploy/hosts/BricsCad.map`](../deploy/hosts/BricsCad.map). **Ese fichero no está verificado**: corregirlo es parte de la prueba, y no hace falta tocar código.

## Requisitos
- **.NET SDK 8** o posterior (`dotnet --version`). Descarga: <https://dotnet.microsoft.com/download>.
- **Git** y el repositorio clonado (ver [GITHUB.md](GITHUB.md)), o la carpeta del proyecto que le hayan pasado.
- BricsCAD **Pro o superior** instalado. Trabaje con **dibujos de prueba o copias**: `ITDIAG` no modifica el dibujo, pero otros comandos del guion sí.

## Paso 0. Versión y entorno .NET
En BricsCAD, comando `ABOUT` (o *Ayuda > Acerca de*): anote la **versión** y la **edición**. Localice la carpeta de instalación (la que contiene `BricsCAD.exe`, `BrxMgd.dll` y `TD_Mgd.dll`; suele ser `C:\Program Files\Bricsys\BricsCAD V26 es_ES`).

| BricsCAD | Entorno .NET | Parámetro de compilación |
|---|---|---|
| V26 y posteriores | .NET 8 | `-p:BricsTarget=net8.0-windows` (es el valor por defecto) |
| V25 y anteriores | .NET Framework 4.8 | `-p:BricsTarget=net48` |

## Paso 1. Descubrir la correspondencia de nombres
Desde la carpeta del proyecto:

```bash
dotnet run --project tools/DescubrirApi -- "C:\Program Files\Bricsys\BricsCAD V26 es_ES" --salida descubrir.txt
```

La herramienta **no carga** las DLL; lee sus metadatos y escribe, entre otras cosas, la sección «Correspondencia propuesta». Compárela con `deploy/hosts/BricsCad.map` y corrija el `.map` (una línea `Autodesk.AutoCAD.X=Espacio.De.Nombres` por espacio). Las líneas de `...ApplicationServices.Core.Application` van **antes** que las de `...ApplicationServices`.

## Paso 2. Etapa mínima
```bash
dotnet build src/IMTerra.BricsCad -c Release -p:BricsDir="C:\Program Files\Bricsys\BricsCAD V26 es_ES"
```
(añada `-p:BricsTarget=net48` si su BricsCAD es V25 o anterior.) Si falla:
- **«no existe el espacio de nombres …»**: la correspondencia del `.map` es incorrecta para ese espacio; corríjala con el resultado del paso 1 y repita.
- **«no se encuentra BrxMgd.dll / TD_Mgd.dll»**: `BricsDir` no apunta a la carpeta correcta.
- **Cualquier otro error**: guarde la salida completa; es justo lo que necesita saber el desarrollador. Los errores indican el fichero original (no el generado) gracias a `#line`.

Resultado: `src\IMTerra.BricsCad\bin\Release\<entorno>\IMTerra.dll`.

## Paso 3. Cargar y diagnosticar
1. En BricsCAD: `NETLOAD` y elija `IMTerra.dll`. Si pregunta por confiar en el ensamblado, acepte. Debe aparecer *«IM-Terra (etapa mínima) cargado…»*.
2. Ejecute **`ITDIAG`**. Escribe el informe en `%TEMP%\IMTerra-diagnostico-BricsCAD.txt` y resume el resultado en la línea de comandos.
3. Abra el informe. Las líneas `OK` son lo que funciona; las `FALLO` llevan la excepción. Tres `FALLO` de la sección «capacidades» (`OpenFileDialog`, `RibbonControl`, `ComponentManager`) son esperables y sólo informan de que esos tipos tienen otro nombre u otro sitio en BricsCAD: las líneas de la sección «Tipos que usa IM-Terra» dicen dónde.

## Paso 4. Etapa completa
```bash
dotnet build src/IMTerra.BricsCad -c Release -p:BricsDir="C:\Program Files\Bricsys\BricsCAD V26 es_ES" -p:Etapa=Completa
```
Aquí es normal que aparezcan errores de compilación: cada uno es una diferencia de API que hay que resolver. **No los corrija a mano en el código compartido**; envíelos (véase abajo). Si compila:
1. Cierre BricsCAD (un ensamblado .NET cargado no se puede sustituir) y vuélvalo a abrir.
2. `NETLOAD` de la nueva `IMTerra.dll`. Escriba `ITAYUDA`: debe listar los comandos. En BricsCAD V25 aparece además la **pestaña «IM-Terra» de la cinta** (véase más abajo); si la cinta no existe, IM-Terra lo avisa a los 20 s y los comandos `IT…` se escriben igual.
3. Ejecute el [guion de pruebas](guion-pruebas.md) y rellene la columna de resultado.

## Qué enviar
1. `descubrir.txt` (paso 1) y, si lo ha cambiado, su `BricsCad.map`.
2. La **salida completa** de `dotnet build` de cada intento que falle.
3. `IMTerra-diagnostico-BricsCAD.txt` (paso 3).
4. La tabla del guion con el resultado de cada fila y, en los fallos, el texto del error o una captura.
5. Versión y edición exactas de BricsCAD y el entorno .NET usado.

Con eso el desarrollador ajusta el `.map` y la carpeta `src/IMTerra.BricsCad/Platform` y vuelve a generar. Si trabaja con Claude Code, el fichero `AGENTS.md` y la spec 012 le dan el contexto; la regla es la misma: **los cambios de comportamiento empiezan por la spec**.

## Alternativa: paquete NuGet de BricsCAD (V26 y posteriores)
En vez de apuntar a la carpeta de instalación se puede usar el paquete NuGet oficial de Bricsys (`BricsCAD.26.NET`, ensamblados para .NET 8): `-p:BricsNuGet=26.2.3` (la versión que corresponda). Requiere descargarlo de nuget.org y sigue necesitando BricsCAD instalado para ejecutar.

## Notas
- `ITDIAG` y la etapa mínima no dejan rastro en el dibujo: las pruebas de escritura se hacen en transacciones que se descartan.
- ZWCAD queda aplazado hasta tener acceso a él; cuando exista, se hará con el mismo mecanismo (otro `.map` y otro proyecto).

## La cinta de IM-Terra en BricsCAD (spec 015)
Medido en **BricsCAD V25 Pro** (.NET Framework 4.8): al cargar IM-Terra se crea la pestaña **«IM-Terra»** con los mismos paneles y botones que en AutoCAD (la tabla de botones es la misma, `UI/RibbonBuilder.cs`). Lo que difiere de AutoCAD va en `src/IMTerra.BricsCad/Platform/Completa/RibbonHost.cs`:
- La cinta ya existe cuando el complemento se carga; si no existiera, se espera en inactividad y a los 20 s se avisa («esta versión de BricsCAD no ofrece la cinta: escriba los comandos IT…»). Para forzar ese aviso en una prueba, defina la variable de entorno `ITCP_SIN_CINTA=1` antes de abrir BricsCAD.
- BricsCAD **borra las pestañas creadas por API al cambiar de espacio de trabajo** (también las de el programa de referencia); IM-Terra comprueba cada medio segundo, en inactividad, que su pestaña sigue ahí y la reconstruye.
- Si tiene muchas pestañas (por ejemplo las de el programa de referencia, cargadas antes), la pestaña «IM-Terra» queda **al final y puede caer en el menú de desbordamiento** (botón ⌄ a la derecha de la cinta): ábralo y elija «IM-Terra». Con la carga automática (abajo) IM-Terra se carga antes que el programa de referencia y su pestaña sale entre las primeras.
- El menú de la barra: ver la sección siguiente (spec 033).

## El menú «IM-Terra» de la barra de BricsCAD (spec 033)
Además de la pestaña de la cinta, IM-Terra añade a la barra de menús (tras «REF25», si está el programa de referencia) un menú **«IM-Terra»** con un submenú por panel de la cinta (Puntos, Superficies, Curvado, Perfiles, Volúmenes, Viales, Infraestructuras, Imágenes, Presentación, Ayuda) y **los mismos comandos y nombres**: salen de la misma tabla (`IMTerra.Core/CommandTable.cs`, que también lee `UI/RibbonBuilder.cs`), así que un botón nuevo aparece en cinta y menú. La API .NET no crea menús, pero sí carga un `.cui` parcial (`Application.LoadPartialMenu`), que es lo que hace el programa de referencia con el suyo:
- `IMTerra.Core/MenuCui.cs` genera el `.cui` (texto puro, probado en `CoreTests`) y `src/IMTerra.BricsCad/Platform/Completa/MenuHost.cs` lo escribe en `%LOCALAPPDATA%\IMTerra\menu\imterra.cui` y lo carga en la primera inactividad. Es idempotente: si el grupo ya está cargado con el mismo contenido no hace nada; si el contenido cambió (versión nueva), descarga el antiguo y carga el nuevo.
- **BricsCAD anota el parcial en su interfaz activa** (`classic-ribbon.cui`: una línea `PartialMenuFile` y una entrada por espacio de trabajo), por lo que **el menú sale solo al reiniciar, incluso antes de cargar IM-Terra**, y se mantiene al cambiar de espacio de trabajo y de tema. No hay vigilancia en inactividad como la de la cinta.
- Si no se puede cargar el menú se avisa una sola vez y la cinta y los comandos `IT…` siguen. Para forzarlo en una prueba: variable de entorno `ITCP_SIN_MENU=1` antes de abrir BricsCAD.
- En los nombres de menú no se puede usar «&» (BricsCAD lo toma por tecla de acceso y lo quita); una prueba de `CoreTests` lo impide.
- **Para quitarlo**: `deploy\bricscad\desinstalar-bricscad.ps1` borra `%LOCALAPPDATA%\IMTerra\menu` y, **solo con BricsCAD cerrado** y tras guardar una copia en `%APPDATA%\IMTerra\copias-cui`, la línea y las entradas de IM-Terra de los `.cui` de la carpeta `Support` del usuario. Con BricsCAD abierto avisa y no toca nada; dentro de BricsCAD también vale `CUIUNLOAD` y elegir `IMTERRA`. Si alguien borra a mano la carpeta del menú mientras BricsCAD lo tiene anotado, al volver a cargarlo queda una segunda línea igual en el `.cui` (inocua: BricsCAD la normaliza al reiniciar).
- AutoCAD no tiene este menú (solo la cinta); `UI/MenuHost.cs` de AutoCAD no hace nada.

## Carga automática (sin NETLOAD) en BricsCAD V25
Medido en V25: **no cargan solos** un .NET registrado en la clave `Applications` del registro (ninguno de los valores `LoadCtrls`), ni un paquete `ApplicationPlugins` con `PackageContents.xml`, ni la lista de inicio de `APPLOAD`. **Sí funciona** `on_start.lsp` (una vez por arranque, en la carpeta `Support` del usuario): ejecuta un `NETLOAD`.

Para instalarlo y quitarlo, de forma reversible (desde la carpeta del proyecto, tras compilar la etapa completa):
```powershell
powershell -ExecutionPolicy Bypass -File deploy\bricscad\instalar-bricscad.ps1 -SoloMostrar   # solo lista lo que haría
powershell -ExecutionPolicy Bypass -File deploy\bricscad\instalar-bricscad.ps1
powershell -ExecutionPolicy Bypass -File deploy\bricscad\desinstalar-bricscad.ps1
```
El instalador **solo toca**: una carpeta propia y nueva por instalación en `%LOCALAPPDATA%\IMTerra\BricsCAD\<versión>-<fecha>` (nunca sobrescribe una DLL que BricsCAD tenga cargada), un bloque delimitado en `%APPDATA%\Bricsys\BricsCAD\V25x64\en_US\Support\on_start.lsp` (si el fichero no existe lo crea y el desinstalador lo borra; si existe, respeta el resto) y el registro `%APPDATA%\IMTerra\instalacion-bricscad.json` de lo que hizo. No modifica el registro de Windows, Program Files ni los `.cui`. Con BricsCAD abierto también funciona, pero **la versión nueva se carga al reiniciarlo** (un ensamblado .NET cargado no se sustituye); si al desinstalar BricsCAD tiene en uso una carpeta, el desinstalador la deja anotada y se vuelve a ejecutar con BricsCAD cerrado. Otro idioma o versión: `-Version` e `-Idioma`.

## Resultado del guion en BricsCAD V25 (20/11/2026)
Probado en BricsCAD V25 Pro 25.2.10 (.NET Framework 4.8) con la etapa completa, sobre dibujos y datos de prueba (el dibujo `ida-y-vuelta-autocad.dwg`, una superficie de 6 puntos, una imagen PNG con `.pgw` generada para la prueba). **22 de 22 filas `OK`**; tres necesitaron un arreglo en IM-Terra:

| Fila | Resultado | Observación |
|---|---|---|
| A1-A3 | OK | `ITDIAG`: 20 correctas, 0 con fallo; `ITAYUDA` lista los comandos |
| B1 | OK | Puntos 5; X, Y, Z (928,130 en P5) y códigos como en AutoCAD |
| B2 | OK tras arreglo | Fallaba (`eNullObjectId`): `DynamicBlockTableRecord` es nulo en BricsCAD si el bloque no es dinámico |
| B3 | OK | Oculta y muestra la cota (5 puntos actualizados) |
| C1 | OK | Bloques `ITCP_PUNTO` con número y cota |
| C2 | OK tras arreglo | Mismo fallo que B2; 4 triángulos en `ITCP-SUPERFICIE`; ofrece guardar el `.SUP` |
| C3-C6 | OK | Cota interpolada exacta (103,500 sobre la diagonal); 10 curvas normales + 1 directora; etiqueta «105» con máscara; cota «103.60» con cruz |
| D1-D3 | OK | Perfil con guitarra y capas `PERLONG-*`; perfil desde curvas, invertido (11 puntos); transversales (`PERTRANS-*`; con intervalo por defecto 20 m salen 2 perfiles) |
| E1-E3 | OK | Con ventana girada 25° y a 1:1.500: marcas inclinadas, etiquetas `X/Y ETRS89`, capa `MARCO COORDENADAS` bloqueada; `BORRARETICULA` borra 10 objetos; `AE`: `1:10.000`, `0/50/100/150/200/250m`, capa `CAJETIN` |
| F1 | OK tras arreglo | Se cerraba el comando sin mensaje (violación de acceso nativa en `RasterImageDef.Load()` y `NotImplementedException` en `EnableReactors`/`AssociateRasterDef`); ahora inserta, da zoom y apaga la rejilla; el cuadro de archivos abre al instante |
| F2-F3 | OK | Sitúa con el `.pgw`; guarda el fichero de mundo y la copia `.bak` |
| G1 | OK | Sin origen configurado indica cómo hacerlo; no falla |

Además se probó el botón «Hallar contorno» de la cinta (lanza `ITSUPCONTORNO`) y, con anterioridad, los comandos de las specs 005 (`ITSUPCREAR`, `ITSUPCONTORNO`, `ITSUPGUARDAR`, `ITSUPEDITAR`) y 008 (`ITVOLUMEN`). **No probado:** BricsCAD V26 (.NET 8), AutoCAD (lo prueba quien lo tenga) y datos reales de proyecto.

## Listados de puntos y perfiles en BricsCAD V25 (spec 009)
Comandos `ITPUNLIST` (puntos), `ITPERLIST` (perfil longitudinal de un `.LON` de el programa de referencia) y la opción **«Listado»** de `ITPERLON` e `ITPERTRANS`. Cada listado va a una **ventana** de solo lectura, a una **tabla en el dibujo**, a un **CSV** (UTF-8 con BOM, para Excel) o a un **listado de texto** de ancho fijo; las opciones (campos, decimales, coma decimal, destino, líneas por tabla, altura de texto, capa, separador del CSV) están en el diálogo de cada comando y se guardan en `config.xml` (sección `Listing`; sin ella se usan los valores por defecto de el programa de referencia).
- **El listado de texto es idéntico al «.txt» del motor de listados de el programa de referencia** (UTF-8 sin BOM, CRLF, sin fecha; título con sangría `⌊(ancho − largo − 4)/2⌋`, cabecera, guiones, columnas del ancho del texto más largo con un espacio de separación y otro al final de cada línea, tres líneas vacías al final). `CoreTests` lo compara byte a byte con el de los 101 puntos de un dibujo de el programa de referencia y con el de `Eje1.LON` (que añade al imprimir dos filas «0.000» de cabecera, un defecto que no se imita).
- **Perfil:** columnas por defecto P.K., Cota, Parcial, Pendiente y Código como el programa de referencia (Distancia y Desnivel opcionales); parcial, desnivel y pendiente son los del tramo que **empieza** en cada fila, la pendiente va en tanto por uno con 6 decimales (o en %) y la **última fila** los deja vacíos.
- **Tabla en el dibujo:** entidad de tabla nativa (`ACAD_TABLE`: título combinado, cabecera y datos) repartida en tablas de «Líneas por tabla» filas (100 por defecto); la API de tablas es la misma en AutoCAD y BricsCAD (no hace falta código por plataforma). Si el CAD no puede crearla, se dibuja el mismo contenido con textos y líneas y se avisa una vez; para forzarlo en una prueba, variable de entorno `ITCP_SIN_TABLA=1` antes de abrir BricsCAD.
- **Resultados medidos (BricsCAD V25.2):** las tablas nativas de los 101 puntos tienen **las mismas 505 celdas que la tabla de «Rotular Puntos» de el programa de referencia** (0 diferencias) y el respaldo dibuja exactamente esos textos (505 textos y 119 líneas en 2 bloques); el listado de texto y el CSV de `Eje1.LON` coinciden con el programa de referencia en las 36 filas; un `.LON` de **10.000 puntos** abre la ventana al instante (rejilla virtual) y se reparte en **100 tablas nativas (10.305 filas) en unos 10 s**; `ITPERLON` con «Listado» abre el listado del perfil recién calculado. No medido: respaldo con 10.000 filas, AutoCAD y V26, ni Excel (no está instalado; LibreOffice abre bien el CSV con y sin BOM).
- Límites: el listado de un perfil sale de un `.LON` o del perfil recién calculado (IM-Terra no guarda los perfiles en el dibujo); no hay `.xlsx` (el programa de referencia escribe `.xls`; queda para otra spec); los listados de transversales no se han comparado con el programa de referencia.

## API del dibujo por códigos medida en BricsCAD V25.2 (spec 010, T0.3)
Antes de escribir el servicio de dibujo por códigos se midió, con una DLL de sonda (fuera del repositorio) que usa los mismos nombres de API que el código compartido, qué funciona igual que en AutoCAD:

| Operación (nombre de AutoCAD) | Resultado en BricsCAD V25.2 |
|---|---|
| `Database.Insert(nombre, Database origen, false)` tras `ReadDwgFile(...)` para meter un `.dwg` (p. ej. `Arbol.dwg` de el programa de referencia) como definición de bloque | **OK:** la definición queda en la tabla de bloques con sus 20 entidades |
| `BlockReference` con `ScaleFactors = new Scale3d(5)`, giro 0, capa y punto de inserción | **OK:** escala y giro leídos de vuelta 5 y 0 |
| `Polyline` con `Elevation`, `AddVertexAt(i, punto, bulge, 0, 0)`, `Closed` y `Linetype` | **OK:** elevación 50,25, cerrada y `bulge` 0,4142 leídos de vuelta |
| `Polyline3d(Poly3dType.SimplePoly, Point3dCollection, false)` añadida al espacio modelo | **OK:** 3 vértices (la polilínea 3D no admite `bulge`) |
| Crear la capa con color de índice (`LayerTableRecord` + `Color.FromColorIndex`) | **OK** |
| Borrar por capa las `Polyline`, `Polyline2d`, `Polyline3d` y `BlockReference` (`UpgradeOpen` + `Erase`) | **OK:** 3 de 3 |
| `Database.LoadLineTypeFile("DASHED", fichero)` | **Depende del fichero:** `acad.lin` y `acadiso.lin` dan `eCantOpenFile` (BricsCAD usa `default.lin` e `iso.lin`); **`default.lin` carga el tipo**; `iso.lin` da `eDuplicateRecordName` (ya cargado por `default.lin`: el tipo existe) |

**Consecuencia para el diseño (plan D-12):** no hace falta `Platform/` para estas operaciones. Para los tipos de línea el servicio probará, en orden, `acad.lin`, `acadiso.lin`, `default.lin` e `iso.lin` capturando `eCantOpenFile`, y comprobará con `LinetypeTable.Has` si el tipo existe después (incluido el caso «duplicado»); si no existe avisará «Tipo de línea '%s' no cargado» y usará `Continuous`. La sonda no se ha ejecutado en AutoCAD: lo comprobará Álvaro.

## Dibujo a partir de códigos de punto en BricsCAD V25 (spec 010)
Comando **`ITPUNCOD`** (botón «Códigos» del panel Puntos y del menú) y casilla **«Dibujar por códigos»** de `ITPUNIMP`. Dibuja polilíneas y bloques con los códigos de los puntos de IM-Terra y la **BDC de el programa de referencia** (fichero `.BDC` de tabuladores, solo lectura).
- **BDC:** la de la opción «Fichero BDC»; si no hay o no existe (se avisa), `Config\<idioma>\Puntos\REF.BDC` de el programa de referencia (idiomas es, el de la interfaz, en, pt y br); y si tampoco, una **BDC de ejemplo propia** que se crea una vez en `%APPDATA%\IMTerra\Codigos.BDC` y se puede editar a mano. Se leen las seis BDC de la instalación de el programa de referencia (UTF-8 o Windows-1252, 13, 12 y 10 columnas).
- **Reglas como el programa de referencia** (medidas en V25, `Funciones_probadas.md` §12 y §24): ` I` abre una línea y recoge los puntos siguientes del mismo código (aunque no sean consecutivos); ` F` la termina y ` C` la cierra (sin repetir el primer vértice); un código sin ` I` no inicia línea; un grupo por código real (`EJE1` y `EJE2` aunque casen con `EJE*`); orden por número de punto; códigos compuestos con coma por partes; sin mayúsculas; prefijos numéricos (`1CAMINO`, `2CAMINO`); **sin sufijos**, una línea por código con todos sus puntos. Z constante → `LWPOLYLINE` con elevación; Z variable → polilínea 3D. **Arcos:** `CI`, `CC` y `CF` seguidos dan dos tramos con `bulge = tan(θ/4)` de su ángulo; `CP` cierra repitiendo el primer vértice.
- **Bloques** (código de tipo `P`): escala = factor de planta de la BDC × (escala de bloques / 1000); el `.dwg` se busca en la carpeta configurada y en `Bloques` de el programa de referencia; si falta se avisa «Bloque 'X' no encontrado (código 'Y')» y se sigue.
- **«Borrar capas»** (por defecto sí): antes de dibujar borra las polilíneas e inserciones de las capas de los códigos procesados, también las dibujadas a mano; no toca `LINE`, `CIRCLE` ni los puntos de IM-Terra.
- **Informe** en la línea de comandos: totales, puntos fuera del rango, líneas de un solo punto descartadas, **códigos sin definición**, tipos de fila no admitidos y avisos (tipo de línea o bloque no encontrados).
- **Diferencias con el programa de referencia (conocidas):** (1) con la **cuerda `CI`–`CF` horizontal** el programa de referencia no dibuja el arco (probable defecto) e IM-Terra sí; (2) las filas de tipo `2` y `3` (bloque de 2 y 3 puntos) y las de área no se dibujan todavía (se informan); (3) los conjuntos alfanuméricos sin sufijos se tratan por prefijo de letras (el comportamiento de el programa de referencia no está claro); (4) un punto con coordenadas repetidas lo rechaza la importación de el programa de referencia, no la de IM-Terra; (5) las líneas 3D no admiten arcos (se dibujan rectas con aviso).
- **Resultados medidos (BricsCAD V25.2, 63 puntos de `codigos_prueba.pun` importados con `ITPUNIMP`):** `ITPUNCOD` con las opciones por defecto da **19 entidades** (13 polilíneas y 6 bloques) **idénticas a las de el programa de referencia** salvo la diferencia (1); la repetición borra 20 (13 líneas, 6 bloques y una polilínea manual) y crea 19 sin duplicados y sin tocar una `LINE`, un `CIRCLE` ni los puntos; rango 40–135 con escala 500 reproduce el dibujo de el programa de referencia (bloques a 0,5 y 5); sin sufijos reproduce sus 16 entidades; con un tipo de línea y un bloque inexistentes avisa y sigue (`Continuous`). `Demo1.pun` con `REF.BDC` da en `CoreTests` las 6 polilíneas y 4 bloques de el programa de referencia vértice a vértice.
- **Cómo repetirlo:** ficheros y volcados de el programa de referencia en `Referencias\Analisis_el programa de referencia\_pruebas\codigos010` (`codigos_prueba.pun`, `arcos*_prueba.pun`, `huecos_prueba.pun`, `salida_*.txt`); `NETLOAD` de `IMTerra.dll`, `ITPUNIMP` con el fichero y `ITPUNCOD`; el volcado de entidades se compara con `comparar.js`. Los casos que no se pueden pulsar con el ratón se lanzan con una DLL de sonda que llama a `CodeCommands.DrawFromPoints` con las opciones elegidas.

### Comparación final con el programa de referencia (spec 010, T6.1; BricsCAD V25.2 con la DLL final)
| Prueba (puntos de IM-Terra importados con `ITPUNIMP` y la casilla «Dibujar por códigos») | Resultado frente a el programa de referencia |
|---|---|
| `codigos_prueba.pun` (63 puntos, opciones por defecto) | 19 entidades **idénticas** salvo el arco de cuerda horizontal de `EXP` |
| `arcos3_prueba.pun` (6 arcos de 30° a 270°) | **6 de 6 idénticas**, curvaturas incluidas |
| `huecos_prueba.pun` (`CC` fuera del medio, arcos horarios, prefijos, conjuntos) | **9 de 9 idénticas** salvo el arco de cuerda horizontal de `LBI` |
| Botón «Códigos» en la pestaña IM-Terra de la cinta (panel Puntos) | visible y operativo (captura `capturas\funciones\010_imterra_cinta_codigos.jpg`) |
| Diálogo de opciones con vista previa | captura `capturas\funciones\010_imterra_opciones_codigos.jpg` |

## Edición de puntos en BricsCAD V25: nivel, grupos y deshacer (spec 021, T0.4)
Sonda externa (`Referencias\Analisis_el programa de referencia\_pruebas\sonda037`, no es del repo) cargada con `NETLOAD` sobre la DLL de IM-Terra de BricsCAD V25.2. Resultado con la API de AutoCAD, **sin `Platform/`**:
| Prueba | Resultado |
|---|---|
| Añadir un **7.º valor `Int16` (nivel)** a la XData `INGEMISUR_TCP` de un `ITCP_PUNTO` (`CadUtil.SetXData` con el valor al final) | **OK.** `PointService.Read` lee igual nombre, Z, código (y la Z ausente `NaN`); la XData pasa de 6 a 7 valores |
| Diccionario **`ITCP_GRUPOS`** en el diccionario de objetos con nombre, un `Xrecord` por grupo (nombre y nombres de punto como `DxfCode.Text`) | **OK:** `G1\|1\|2\|A7` |
| **Guardar y reabrir** el `.dwg` (base de datos lateral con `SaveAs` y `ReadDwgFile`) | **OK:** puntos con nivel y el grupo intactos |
| **Una operación = un paso de deshacer** (una transacción que inserta puntos, escribe la XData y crea el diccionario; después `U`) | **OK:** un solo `U` quita puntos, XData y diccionario |
| Insertar `ITCP_PUNTO` en una base de datos lateral | Hay que fijar `HostApplicationServices.WorkingDatabase` (si no, `eWrongDatabase` en `EnsureBlock`) |

### Operaciones de edición de puntos frente a el programa de referencia (spec 021, F5-F7; BricsCAD V25.2 con la DLL final)
Con una sonda externa (`_pruebas\sonda039`, no es del repo) que ejecuta las operaciones con el **mismo núcleo y el mismo `PointEditService` que los comandos** (sin diálogos), sobre `Demo1.pun` importado con `PointService.Insert`, y se compara cada estado con el volcado de el programa de referencia (`comparar.js`, por nombre de punto, tolerancia 2·10⁻³):
| Operación (como en el programa de referencia) | Volcado de el programa de referencia | Resultado |
|---|---|---|
| Filtrar 0,5 m en 2D (101 → 97) | `p1` | idéntico (97 puntos) |
| Cota relativa +2,5 | `p2` | idéntico |
| Añadir `PT` al último / quitar `PT` | `p3` / `p4` | idénticos (códigos) |
| Nivel 3 | `p5` | idéntico (nivel guardado como 7.º valor de la XData) |
| Capa por código | `p6` | idéntico (capas y niveles) |
| Renumerar respetando saltos / correlativo con incremento 10 | `p7` / `p8` | idénticos |
| Girar 90 gon en (250, 250) / trasladar (10, −5) | `p9` / `p10` | idénticos |
- **Coherencia del dibujo:** tras mover los 97 puntos, la posición del bloque es X, Y, Z, los atributos `NUMERO`, `COTA` y `CODIGO` llevan los textos y se han movido con el bloque (0 incoherentes de 97).
- **Deshacer:** un solo `U` revierte un traslado de 97 puntos (97 de 97 vuelven a su sitio).
- **Crear:** interpolar 3 puntos entre el 5 y el 15 da los puntos a 1/4, 1/2 y 3/4 con la cota lineal y nombres desde el siguiente al mayor; la rejilla (0,0)-(30,20) a 10 × 10 da **los mismos 6 puntos que `p12`**; mezclar `mezcla_prueba.pun` no importa el 5 ni el 15 («Nombre existente en el dibujo»).
- **Casos límite en vivo:** con **la capa de los puntos bloqueada** los puntos se modifican igualmente (108 de 108); «mover a capa» crea la capa que falta; un nombre de capa no válido se limpia con `CleanSymbolName`.
- **Rendimiento (50.600 puntos):** crear la rejilla 2,2 s; cambiar la cota de 50.708 puntos 2,4 s; cambiar de capa por código 1,9 s; filtrar a 2 m 0,6 s (4 eliminados); renumerar 50.704 puntos 2,0 s (todo en una transacción cada operación).
- **Comandos reales con diálogo:** `ITPUNCOTA` (selección común con vista previa «6 de 108» + opciones con vista previa + aviso de superficie), `ITPUNGRUPO` (crear `GR1` con `969-974` y listar) e `ITPUNCOMP` (ventana «Diferencia de Cotas» con 108 puntos comparados). Capturas en `Referencias\Analisis_el programa de referencia\capturas\funciones\021_*.jpg`.
- **Lo que no se hizo en vivo:** `ITPUNGIRAR`, `ITPUNTRASL`, `ITPUNFILTRO`, `ITPUNRENUM`, `ITPUNINTERP`, `ITPUNREJILLA` e `ITPUNPEND` **con sus diálogos** (se ejecutó el mismo código con la sonda); la operación «Mezclar» dentro del diálogo de `ITPUNIMP`; y todo en AutoCAD.
- **Hallazgo de la prueba:** en BricsCAD, tras `BlockReference.TransformBy` los atributos abiertos dejan de estar abiertos para escritura (`eNotOpenForWrite`); `PointEditService` cambia primero los textos y después mueve el bloque (commit `946dec9`).

## Mapas del terreno en BricsCAD V25 (spec 023)
Los ocho comandos (`ITMAPALT`, `ITMAPPEND`, `ITMAPDIR`, `ITMAPFLE`, `ITMAPRUG`, `ITMAPVIS`, `ITLINVIS`, `ITMAPSOMB`) usan solo la API común de AutoCAD (`Face`, `BlockReference`, `DBText`, `Polyline`, `Polyline3d`, `RasterImage`) y **no necesitan `Platform/`**. El cálculo está en `IMTerra.Core/TerrainMaps`.
- **Cómo repetirlo:** `ITPRUEBAMAPAS` ejecuta los mapas con las opciones por defecto, sin diálogos, sobre la superficie de la variable de entorno `ITCP_PRUEBA_SUPERFICIE` y escribe `mapas_probe.txt` en `ITCP_PRUEBA_SALIDA`. Con `prueba_puntos.SUP` (178 triángulos), en BricsCAD V25.2: **alturas** 5 446 caras 3D (TIN a malla de 1 m) y 11 textos de leyenda; **pendientes máxima** 172 caras (167 triángulos + 5 de leyenda), como las 167 de el programa de referencia; **Norte-Sur** 187 (177 + 10) y 101 contornos de zonas; **direcciones** 185 (177 triángulos no horizontales + 8 de leyenda); **flechas** 177 bloques `ITCP_FLECHA` y 177 textos, como el programa de referencia; **rugosidad**, **visibilidad** y **sombras**, una imagen cada una; **línea de visibilidad**, una `Polyline3d`. Cada mapa tarda de 20 a 180 ms.
- **Imágenes:** TIFF sin compresión (RGB u 8 bits) con `.tfw`; `RasterImage` los acepta en BricsCAD y `ImageService.Insert` las sitúa con su fichero de mundo. `RasterImage.Fade` es un `byte` (la transparencia %).
- **Comandos reales con diálogo:** `ITMAPALT`, `ITMAPPEND` e `ITMAPVIS` hasta su cuadro (con vista previa del relieve de muestra pintado con las opciones); `ITMAPPEND` aceptado dibujó **167 caras 3D en `MAPA-PENDIENTES`** (las mismas que el programa de referencia); **cancelar el cuadro no deja entidades** (5 457 caras antes y después).
- **Lo que no se hizo en vivo:** `ITMAPDIR`, `ITMAPFLE`, `ITMAPRUG`, `ITMAPSOMB` e `ITLINVIS` **con sus diálogos** (se ejecutó el mismo código con la sonda); la designación de observadores con el ratón y los puntos del dibujo (la sonda usó coordenadas); un solo `U` por mapa (cada mapa es una transacción, no se comprobó con `U`).
- **Hallazgo de la prueba:** el comando `command` del puente LISP con un `\n` inicial repite el último comando; para contestar prompts hay que enviar el texto con `escape_first: false`. Cuadros modales de WinForms roban el foco a BricsCAD cuando se lanzan por el puente.
- **Colores:** el color de las paletas y de los `.plm` es `R + 256·G + 65536·B`; el de DXF (código 420) es `R·65536 + G·256 + B`.

## Edición de mallas en BricsCAD V25 (spec 022a)
Los 11 comandos (`ITMALCREAR`, `ITMALLEER`, `ITMALSUAVIZAR`, `ITMALPICOS`, `ITMALHUECOS`, `ITMALFILTRAR`, `ITMALREMUESTREAR`, `ITMALVACIAR`, `ITMALFUSIONAR`, `ITMALDESPLAZAR`, `ITMALINFO`) usan solo la API común (diálogos de Windows, `Curve`, `Face`, `BlockReference`) y **no necesitan `Platform/`**. El cálculo está en `IMTerra.Core/Grids`; la salida es siempre un `.MDE` escrito con `MdeWriter` (fichero temporal y mover).
- **Cómo repetirlo:** `ITPRUEBAMALLAS` ejecuta las operaciones sin diálogos con las mallas de la carpeta `ITCP_PRUEBA_MALLAS` y escribe los resultados e `mallas_probe.txt` en `ITCP_PRUEBA_SALIDA`. Con las mallas de `_pruebas\mallas022a` y `prueba_puntos.SUP`, en BricsCAD V25.2: **suavizar, eliminar picos y fusionar dan malla idéntica a la de el programa de referencia** (dif. 0) y **rellenar huecos a 0,117 m** (límite 0,15); crear desde la superficie da 14 × 32 nodos con 224 con cota (los de el programa de referencia) y desde los puntos 254; filtrar, remuestrear, desplazar y vaciar y la información (área 3D de 172,6 m² de una malla de 121 m²) responden. Cada operación tarda de 6 a 18 ms.
- **Comando real con diálogo:** `ITMALSUAVIZAR` hasta su cuadro «Suavizar malla»: selector de la malla, cuadro con opciones y **vista previa antes/después** de una malla de muestra; cancelar no escribe nada.
- **Lo que no se hizo en vivo:** los demás comandos **con su diálogo** (se ejecutó el mismo código con la sonda), «Cargar como superficie actual», el contorno y el vaciado con polilíneas designadas con el ratón, los puntos y curvas del dibujo como origen de `ITMALCREAR` (la sonda usa los vértices del TIN) y `ITMALLEER` con caras 3D reales.
- **Hallazgo de la prueba:** los selectores de ficheros de BricsCAD se abren a veces en otro monitor; se les devuelve el foco con `SetForegroundWindow` sobre el proceso. Dos instancias de BricsCAD a la vez dejan el puente LISP en la primera.

## Edición de curvas de nivel en BricsCAD V25 (spec 022b)
Los 11 comandos (`ITCVGENERALIZAR`, `ITCVFILTRAR`, `ITCVSUAVIZAR`, `ITCVDISCRETIZAR`, `ITCVUNIR`, `ITCVPARTIR`, `ITCVRECORTAR`, `ITCVSEPARAR`, `ITCVCOTA`, `ITCVELEVAR`, `ITCVINTERPOLAR`) usan solo la API común (`Polyline`, `Polyline3d`, `Circle`) y **no necesitan `Platform/`**. El cálculo está en `IMTerra.Core/Curves`.
- **Cómo repetirlo:** `ITPRUEBACURVAS` dibuja polilíneas de prueba en la capa `PRB-CV`, ejecuta cada operación con las rutinas de los comandos, comprueba el resultado leyendo el dibujo, borra lo creado y escribe `curvas_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **15 comprobaciones correctas** (generalizar, suavizar, discretizar, filtrar, unir, unir con cotas distintas, partir, recortar, separar, cota completa / de un vértice / interpolada, error «Vértice no encontrado», elevar a las curvas, interpolar y arco con `bulge`).
- **Comando real con diálogo:** `ITCVGENERALIZAR` hasta su cuadro «Generalizar curvas» con vista previa antes/después; aceptado, una polilínea de 41 vértices pasó a **32 en su mismo objeto** y **un solo `U` devolvió los 41**.
- **Lo que no se hizo en vivo:** los otros diez comandos **con su cuadro** (el mismo código se ejecutó con la sonda), la designación con el ratón de polilíneas, bordes y vértices, y todo en AutoCAD.
- **Hallazgo de la prueba:** en BricsCAD `Polyline.RemoveVertexAt` falla con `eDegenerateGeometry` al quitar todos los vértices; `CurveService` añade primero los nuevos y quita después los antiguos. Los `U` enviados por el puente se gastan en los pasos de deshacer de los propios envíos: hay que repetirlos hasta ver el efecto.

## Transformaciones de coordenadas locales en BricsCAD V25 (spec 024)
Los 6 comandos (`ITTRDEFINIR`, `ITTRPUNTOS`, `ITTRDIBUJO`, `ITTRFICHERO`, `ITPLANAPROY`, `ITPROYAPLANA`) usan solo la API común de AutoCAD y BricsCAD; el cálculo está en `IMTerra.Core\Transforms`. **No hay oráculo de el programa de referencia**: en el BricsCAD V25 de pruebas sus comandos de geodesia (`REF25_GEO_TRANSFORMACION`, `REF25_GEO_CALCULADORA`) solo muestran «Comando disponible en el módulo de topografía» (módulo sin licencia), así que las pruebas son analíticas.
- **Cómo repetirlo:** `ITPRUEBATRANS` crea entidades de cada clase en la capa `PRB-TR` (línea, polilínea plana, polilínea con arco, círculo, texto, polilínea 3D, punto y cara 3D) y puntos de IM-Terra, ejecuta cada operación con las rutinas de los comandos, comprueba el resultado leyendo el dibujo, borra lo creado y escribe `transformaciones_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **todas las comprobaciones correctas** (Helmert por ficheros con `.NTR` e informe HTML, parámetros a mano, error con un giro no válido, transformar un fichero, una semejanza con giro de 90° sobre 8 entidades, un afín con 5 convertidas y 3 pasadas a la capa `_SIN_CONVERTIR_PRB-TR`, planas a proyectadas y su inversa, el centroide como origen y transformar puntos en su sitio y con originales).
- **Comando real con diálogo:** `ITPLANAPROY` hasta su cuadro «Planas a proyectadas» con la vista previa; aceptado, una línea de (0,0)-(100,100) pasó a (0,02, 0,02)-(99,98, 99,98) (factor 0,9996 desde el centroide) y los `U` la devolvieron al estado original. `ITTRDEFINIR` hasta su cuadro «Sistemas locales» y cancelado.
- **Lo que no se hizo en vivo:** los otros comandos **con su cuadro** (el mismo código se ejecutó con la sonda), los pares designados en el dibujo con el ratón, `ITTRFICHERO` y `ITTRPUNTOS` con sus cuadros y todo en AutoCAD. Ningún `.NTR` se ha contrastado con uno de el programa de referencia.
- **Hallazgo de la prueba:** el comando `command` del puente agota el tiempo mientras hay un cuadro abierto; para pulsar se devuelve el foco con `SetForegroundWindow` y luego se hace clic. Con otra instancia (BricsCAD V26) arrancada por el propio puente, este contesta desde ella: se cierra y se vuelve a comprobar `bridge_status` (ping «BricsCAD 25.0»).

## Eje en planta en BricsCAD V25 (spec 006a)
Los 5 comandos (`ITEJE`, `ITEJEINFO`, `ITEJELISTAR`, `ITEJEEXPORTAR`, `ITEJEIMPORTAR`) usan solo la API común de AutoCAD y BricsCAD; el cálculo está en `IMTerra.Core\Axis`. Oráculos de el programa de referencia en `_pruebas\eje006` (`rectas_curvas.EJE`, `recta_arco_recta.EJE`).
- **Cómo repetirlo:** `ITPRUEBAEJE` dibuja una polilínea en la capa `PRB-EJE-ORIG`, ejecuta las rutinas de los comandos (convertir con curvas conservando la original y exportando, reconstruir el eje, vértice movido, información, listado, exportar, importar, convertir sin curvas sustituyendo la original, marcas en `ERROR_EJE`, errores), comprueba el dibujo, borra lo creado y escribe `eje_probe.txt` en `ITCP_PRUEBA_SALIDA` (si no está definida, en la carpeta temporal). En BricsCAD V25.2: **18 comprobaciones correctas**.
- **Comando real con diálogo:** `ITEJE` con su cuadro (vista previa con y sin curvas) sobre una polilínea (0,0)-(100,0)-(200,50)-(300,50) con R = 200: «Insertadas 2 curvas de radio 200. Eje «Eje1» creado: 5 elementos, longitud total 308,408 m», polilínea de 6 vértices con datos `INGEMISUR_TCP` y la original conservada.
- **`U`:** el comando es una sola transacción; con el puente (`command`/`eval`) cada llamada añade pasos propios al historial y los `U` no se pueden contar de forma fiable. Con `ITEJE` lanzado y deshecho desde la interfaz, el recuento de entidades volvió al de antes de ejecutarlo, pero no se contó justo tras el comando: queda como comprobación indirecta.
- **Lo que no se hizo en vivo:** `ITEJEINFO`, `ITEJELISTAR`, `ITEJEEXPORTAR` e `ITEJEIMPORTAR` con su cuadro (sí con la sonda), polilíneas cerradas o con tangencias rotas con el cuadro, y todo en AutoCAD.
- **Hallazgos de la prueba:** `NETLOAD` desde el puente con la ruta entre comillas abre el selector de ficheros (había que escribir la ruta a mano) y deja el puente sin respuesta hasta cerrarlo; la sonda escribe en la carpeta temporal si el entorno de BricsCAD no define `ITCP_PRUEBA_SALIDA` antes de arrancar (un `setenv` posterior no lo cambió).

## Rasante en BricsCAD V25 (spec 006c)
Los 7 comandos (`ITRASDEFINIR`, `ITRASEDITAR`, `ITRASLISTAR`, `ITRASIMPORTAR`, `ITRASEXPORTAR`, `ITRASTERRENO`, `ITRASPLANTA`) usan solo la API común; el cálculo está en `IMTerra.Core\Grade`. Oráculos de el programa de referencia: `Solera.RAS`, `Eje1.RAS` desde `Eje1.LON` y las 21 filas del listado de `Rasante_circular_asimetrica.RAS` (`Funciones_probadas.md` §32).
- **Cómo repetirlo:** `ITPRUEBARAS` dibuja un perfil de muestra con `ProfileDrawer` (PK inicial 1000, exageración 10), define la rasante desde una polilínea, comprueba los datos `RASANTE` y `PERFIL`, las 3 filas añadidas a la guitarra, el aviso de inconsistencia, el listado con cota roja, la edición (Kv, insertar), exportar e importar `.RAS`, copiar el terreno, la rasante en planta con un eje de `ITEJE` y los errores; borra lo creado (las capas `PRB-*` quedan) y escribe `rasante_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **23 comprobaciones correctas**.
- **Comando real con diálogo:** `ITRASDEFINIR` con su cuadro y su vista previa (rasante de muestra, tangentes y acuerdos); cancelado.
- **Para cargar una DLL nueva** hay que cerrar BricsCAD y relanzarlo (la anterior queda bloqueada); si el puente arranca una V26, cerrarla.
- **Lo que no se hizo en vivo:** los otros seis comandos con su cuadro (sí con la sonda), el recuento de `U` por comando (cada comando es una transacción), `ITPERLON` por la interfaz tras añadir los datos `PERFIL`, y todo en AutoCAD.

## Clotoides en el eje en BricsCAD V25 (spec 006b)
`ITEJECLOTOIDE` e `ITEJERECTA` usan solo la API común; el cálculo está en `IMTerra.Core\Axis` (`Clothoid.cs`, `AxisClothoid.cs`). Oráculos de el programa de referencia en `_pruebas`: `clot_A40_R100_A30.EJE` (*Adaptar a Clotoide*, `Funciones_probadas.md` §33) y `Ejemplo03\Eje1.EJE` (3 clotoides).
- **Cómo repetirlo:** `ITPRUEBACLOT` dibuja dos rectas, las convierte en eje (con su `.EJE` asociado), adapta el vértice a clotoide (A 40, R 100, A 30, actualizando el `.EJE`), comprueba los datos versión 2 y la polilínea discretizada (29 vértices), el aviso de inconsistencia, la información y el listado (TS, SC, CS, ST), exporta e importa el `.EJE` con clotoides, adapta a recta (se recuperan las dos rectas y los 600 m) y prueba los errores («No puede adaptarse a clotoide» con el motivo); borra lo creado y escribe `clotoide_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **15 comprobaciones correctas y 2 con el umbral mal escrito en la sonda** (esperaba más de 30 vértices y la polilínea correcta tiene 29: recta, 16 de la clotoide de entrada, arco, 9 de la salida, recta y final); el umbral se corrigió en el código y **no se volvió a ejecutar** (habría exigido cerrar BricsCAD otra vez); el valor real (29 vértices, 5 elementos) coincide con el esperado.
- **Comando real con diálogo:** `ITEJECLOTOIDE` con su cuadro y su vista previa (recta, clotoide de entrada en azul, arco en verde, clotoide de salida en naranja, TS/SC/CS/ST); cancelado.
- **Lo que no se hizo en vivo:** `ITEJERECTA` con su cuadro (sí con la sonda), el recuento de `U` por comando (cada comando es una transacción), un eje con clotoides abierto con una versión antigua de IM-Terra, y todo en AutoCAD.
- **Aviso de el programa de referencia:** *Adaptar a Clotoide* sobrescribe el `.EJE` asociado al eje importado; para observar sin tocar un oráculo hay que importar una copia.

## Alineaciones tipadas en BricsCAD V25 (spec 006d)
Los 5 comandos (`ITALINCALCULAR`, `ITALINLISTAR`, `ITALINEDITAR`, `ITALINIMPORTAR`, `ITALINEXPORTAR`) usan solo la API común; el cálculo está en `IMTerra.Core\Axis` (`AlignmentGeometry.cs`, `AlignmentSolver.cs`). Oráculo de el programa de referencia: `Ejemplo13\resultados\Eje1.EJE` (14 nodos y 9 alineaciones) y su recálculo `_pruebas\Eje1_recalculado.EJE`.
- **Cómo repetirlo:** `ITPRUEBAALIN` escribe un `.EJE` con una fija, una giratoria (R 45) y otra fija (alineaciones 2-4 del oráculo, trasladadas), lo importa, comprueba los datos versión 3, el listado, el aviso de inconsistencia, edita el radio de la giratoria (R 50; su A2 pasa de 48,32 a 38,72), recalcula el eje del dibujo y desde el `.EJE`, exporta con el bloque y prueba los errores (número inexistente, radio imposible, `.EJE` sin alineaciones, dato inexistente); borra lo creado y escribe `alineaciones_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **15 comprobaciones correctas**.
- **Comando real con diálogo:** `ITALINEDITAR` con su cuadro y vista previa (fija, giratoria con su punto de paso y fija, y el A2 calculado); cancelado.
- **Lo que no se hizo en vivo:** los otros cuatro comandos con su cuadro (sí con la sonda), el recuento de `U` por comando (cada comando es una transacción) y todo en AutoCAD.
- **Tolerancias:** el recálculo del oráculo completo (14 nodos, incluida la móvil) queda a 6,4 mm del original; el programa de referencia difiere de sí mismo hasta 11,4 mm entre el original y su recálculo.

## Plataformas y taludes en BricsCAD V25 (spec 007)
Los 4 comandos (`ITSECPLANTA`, `ITSECDIBUJAR`, `ITSECSUPERFICIE`, `ITSECEXPORTAR`) usan solo la API común (`Polyline3d`, `Face`, `Polyline`); el cálculo está en `IMTerra.Core\Section`. Oráculos de el programa de referencia: `modif_firme_rasante.TRA` y `modif_tierra_rasante.TRA` de Solera (`Funciones_probadas.md` §34).
- **Cómo repetirlo:** `ITPRUEBASEC` dibuja un perfil de muestra, define una rasante, convierte un eje de 300 m (PK 1000 a 1300) y fija una superficie inclinada en memoria; ejecuta la planta, las transversales, la superficie y la exportación del `.TRA` (nivel Firme y Tierra), dibuja la vista previa de los dos niveles a PNG y comprueba los errores; borra lo creado y escribe `secciones_probe.txt` y los PNG en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **11 comprobaciones correctas**.
- **Para cargar una DLL nueva** hay que cerrar BricsCAD y relanzarlo (la anterior queda bloqueada).
- **Lo que no se hizo en vivo:** los cuadros de los comandos abiertos a mano, el recuento de `U` por comando y todo en AutoCAD.

## Peraltes y sobreanchos en BricsCAD V25 (spec 028)
Los 5 comandos (`ITPERALGEN`, `ITSOBGEN`, `ITPERALLIST`, `ITSOBLIST`, `ITPERALINV`) usan solo la API común; el cálculo está en `IMTerra.Core\Superelevation` y `Road`. Oráculos de el programa de referencia: `solera.PER`, `Solera.SOB` (Turismo y Camión articulado) y seis ejes sintéticos (`Funciones_probadas.md` §35).
- **Cómo repetirlo:** `ITPRUEBAPERAL` convierte una polilínea en L en eje con una curva de R 100, genera el `.PER` y el `.SOB` con tablas propias, los lista (vértices e intervalo), inserta y borra un vértice, invierte el peralte dos veces, desplaza el PK inicial del `.SOB`, dibuja la vista previa del peralte y del sobreancho a PNG y comprueba los errores (sin tabla, velocidad ausente, no sobrescribir); borra lo creado y escribe `peralte_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **14 comprobaciones correctas** (la primera ejecución falló por dos defectos que se corrigieron: radio de la curva que no cabía en la prueba y velocidad ausente sin curvas).
- **Para cargar una DLL nueva** hay que cerrar BricsCAD y relanzarlo (la anterior queda bloqueada).
- **Lo que no se hizo en vivo:** los cuadros de los comandos abiertos a mano, el recuento de `U` por comando y todo en AutoCAD.

## Hojas en BricsCAD V25 (spec 029a)
Los 6 comandos (`ITHOJAS`, `ITHOJASNUM`, `ITHOJASBORRAR`, `ITHOJASPRES`, `ITHOJASPARTIR`, `ITHOJASGUARDAR`) usan solo la API común; la geometría (matriz, numeración, asignación y partido) está en `IMTerra.Core\Sheets`. Se comparó con lo observado en el programa de referencia (`Funciones_probadas.md` §36).
- **Cómo repetirlo:** `ITPRUEBAHOJAS`, **en un dibujo nuevo** (se niega si ya hay un esquema): crea 2 líneas, una polilínea con arco, un arco, un círculo y un texto, dibuja el esquema (12 hojas), comprueba números, texto y marco, los errores (esquema existente, ventana sin dimensión, prefijo con «:»), renumera en dos sentidos, crea las presentaciones (nombre, papel ISO A0 horizontal, ventana centrada en el marco a escala 1:1000, con y sin cajetín con atributos, intervalo, sin actualizar y margen que obliga a reducir la escala), parte el dibujo (13 tramos de línea como el programa de referencia, polilínea y arco partidos, círculo en dos arcos, longitud conservada, idempotente), guarda las 12 hojas (`shm01.dwg`…, se vuelve a abrir una), borra una hoja con renumeración y dibuja las 4 vistas previas a PNG; borra lo creado y escribe `hojas_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **33 comprobaciones correctas** (las primeras ejecuciones fallaron por defectos propios, ya corregidos).
- **Particularidades de BricsCAD:** `LayoutManager.CreateLayout` no crea una ventana de papel previa (la propia queda como la n.º 1); sin dispositivo de trazado `SetCanonicalMediaName`, `SetPlotRotation` y `SetPlotType` lanzan `eNullObjectId` aunque el papel se aplica (se comprueba leyéndolo de vuelta); `Polyline.RemoveVertexAt` falla al vaciar un clon (se crea una polilínea nueva con `SetPropertiesFrom`); `ZOOM E` dentro de una presentación desencuadra su ventana.
- **Para cargar una DLL nueva** hay que cerrar BricsCAD y relanzarlo (la anterior queda bloqueada).
- **Lo que no se hizo en vivo:** el cuadro de `ITHOJAS` se abrió a mano (vista previa y opciones correctas), pero no los de los otros cinco comandos ni un recorrido completo con el ratón; el recuento de `U` por comando; esquemas de el programa de referencia (no se reconocen); y todo en AutoCAD.

## Utilidades de dibujo en BricsCAD V25 (spec 029b)
Los 5 comandos (`ITELEVSUP`, `ITPENDIENTE`, `ITLONGPOL`, `ITCAPASAISLAR`, `ITCAPASLIMPIAR`) usan solo la API común; el cálculo está en `IMTerra.Core\Utilities` (`Elevation`, `PolyMeasure`, `SlopeMark`, `LayerList`). Oráculos de el programa de referencia (`Funciones_probadas.md` §37): cotas 45,49915 y 47,61057 con `u029.SUP`, longitudes 2D 67,678 y 3D 116,878 y el `.CAP`.
- **Cómo repetirlo:** `ITPRUEBAUTIL`, **en un dibujo nuevo**: con una superficie sintética (plano z = 10 + 0,1·x) eleva una línea, una polilínea con arco y un vértice fuera de la superficie, un arco y una polilínea 3D (con y sin «incluir 3D», con cambio de color); mide y rotula longitudes (texto `Pol 1 / Dist 2D / Dist 3D` exacto, solo 2D, sin dibujar); rotula pendientes (textos `-10.0%` y `10.0%`, flechas y capas azul y roja); aísla (capas elegidas visibles, demás congeladas, la `0` no, la actual pasa a la primera elegida) y limpia (capas bloqueada y congelada, y por designación de entidades) con listas `.CAP` (guardar, cargar y capa inexistente); dibuja las 4 vistas previas a PNG; después restaura el estado de las capas, borra lo creado y escribe `util_probe.txt` en `ITCP_PRUEBA_SALIDA`. En BricsCAD V25.2: **28 comprobaciones correctas** a la primera.
- **Para cargar una DLL nueva** hay que cerrar BricsCAD y relanzarlo (la anterior queda bloqueada).
- **Lo que no se hizo en vivo:** los cuadros de los cinco comandos abiertos a mano, la selección por pantalla (se probó con los `Run…` internos), el recuento de `U` por comando y todo en AutoCAD.
