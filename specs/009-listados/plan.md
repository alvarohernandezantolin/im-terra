# Plan — Spec 009: Listados de puntos y perfiles (ventana, tabla en el dibujo, CSV y texto)

**Estado del plan:** Borrador, pendiente de tu aprobación (21/11/2026) · **Spec:** [`spec.md`](spec.md) (Aprobada 21/11/2026; 12 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado en tcpMDT 25 (`Funciones_probadas.md` §23); `[CÓDIGO]` leído en `im-terra`; `[REF]` análisis de referencias; `[EJEMPLO]` `DOLMENES.PRN`.

## 1. Qué se construye
- **Núcleo sin CAD** (`IMTerra.Core`, carpeta `Listing/`): un modelo de **listado** (título, columnas, filas) y todo lo que no es dibujar: formato de números **una sola vez** (RF-10), reparto en tablas, **CSV**, **listado de texto** `.PRN`, y los tres constructores de listados (puntos, perfil longitudinal desde `.LON` o desde lo calculado, transversales).
- **CAD** (`src/IMTerra`): comandos `ITPUNLIST` e `ITPERLIST`; la opción «Listado» de `ITPERLON` e `ITPERTRANS`; la **ventana** de listado; el **servicio de tabla en el dibujo** (nativa con respaldo de textos y líneas); sección `Listing` en `config.xml`; botones de cinta y menú (por la tabla única `CommandTable`) y entrada en `ITAYUDA`.
- **Sin dependencias nuevas**, sin cambios en los formatos de proyecto; `config.xml` gana una sección (compatible hacia atrás).

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `Core/PointFile.cs` (`PointRecord`, `PointFormat`, `FieldSeparator`, `Write`) y `Cad/PointService.cs` (`Collect`, `AllPointIds`, `RemoveDuplicates`, `AutoName`) | Reunir los puntos de la selección y sus campos; el separador y los decimales se comparten con `ITPUNEXP` |
| `Core/Profile.cs` (`ProfilePoint`, `ProfileExport.WriteLongitudinalCsv/WriteSectionsCsv`, `CrossSection`, `GeomUtil.FormatPk`) | Datos y formato de PK de lo calculado por `ITPERLON`/`ITPERTRANS`; los CSV actuales se conservan |
| `Core/Road/LonFile.cs` (`LonDocument`, `LonPoint`: PK, cota, comentario) | Origen `.LON` del listado de perfil (spec 020) |
| `UI/Settings.cs` (`AppSettings`, `ExportOptions`, `LongProfileOptions.ExportCsv`, `CrossOptions.ExportCsv`, `SiNoConverter`) y `UI/OptionsForm.cs` | Sección `Listing`, opciones con diálogo y vista previa como el resto |
| `Cad/Prompts.cs`, `CadUtil.cs` (`EnsureLayer`, `Add`, `Msg`) | Selección, capa, mensajes |
| `Cad/ImageHost.cs` + `Platform/Completa/ImageHost.cs` (spec 015) | **Modelo** de cómo aislar una diferencia de API entre AutoCAD y BricsCAD (aquí, si hace falta, `TableHost`) |
| `Core/CommandTable.cs` (spec 033) | Botones nuevos en los paneles Puntos y Perfiles; menú y cinta los toman solos |
| `tests/CoreTests` (133 OK + 11 previos) | Pruebas con oráculos |

## 3. Módulos
| Módulo | Responsabilidad | RF |
|---|---|---|
| `Core/Listing/ListingTable.cs` | `ListingColumn` (cabecera, alineación, decimales) y `ListingTable` (título, columnas, filas de valores; `Format(...)` → celdas ya en texto con **una** regla de decimales y coma/punto) | RF-10 |
| `Core/Listing/ListingSplit.cs` | Reparto en bloques de N líneas (título y cabecera repetidos en cada bloque) | RF-6, RF-7 |
| `Core/Listing/ListingCsv.cs` | CSV: separador, coma decimal, cabecera opcional, UTF-8 con BOM, escape de comillas y separadores en el texto | RF-8 |
| `Core/Listing/ListingText.cs` | Listado de texto **como el de tcpMDT**: título con sangría, cabecera, guiones por columna, alineación por columna, tres líneas vacías finales, CRLF, UTF-8 sin BOM | RF-9 |
| `Core/Listing/PointListing.cs` | Puntos → listado: campos y orden elegidos, ordenado por nombre (numérico si lo son), código vacío | RF-1 |
| `Core/Listing/ProfileListing.cs` | Perfil → listado (PK, Distancia acumulada, Parcial, Cota, Desnivel, Pendiente, Código) desde `LonDocument` o `ProfilePoint`; reglas del tramo que **empieza** en la fila; pendiente en tanto por uno (6 dec.) o %; última fila según T0.1 | RF-2, RF-3 |
| `Core/Listing/SectionListing.cs` | Transversales → listado (PK, Superficie, Desplazamiento, X, Y, Z) | RF-4 |
| `UI/Settings.cs` (`ListingOptions`) | Campos, decimales, separador, coma decimal, cabecera, líneas por tabla, altura de texto, capa (`ITCP-LISTADOS`), estilo de tabla, unidad de pendiente, última carpeta | RF-11 |
| `UI/ListingForm.cs` | Ventana de solo lectura (rejilla) con Copiar, Tabla en el dibujo, Guardar CSV, Guardar texto | RF-5 |
| `Cad/ListingService.cs` | Crear la **tabla nativa** (título, cabecera, datos, estilo, altura, capa, N tablas contiguas) y, si falla, el **respaldo** de textos y líneas con el mismo contenido | RF-6, RF-7 |
| `Platform/Completa/TableHost.cs` + `Cad/TableHost.cs` (**solo si** T0.3 demuestra que la API difiere) | Lo que cambie de la API de tablas entre AutoCAD y BricsCAD | RF-6 |
| `Commands/ListingCommands.cs` | `ITPUNLIST` (selección + opciones + destino) e `ITPERLIST` (`.LON` o perfil calculado) | RF-1 a RF-5 |
| `Commands/ProfileCommands.cs` (cambio) | Opción «Listado» junto a «Exportar CSV» en `ITPERLON` e `ITPERTRANS` (el CSV sigue como estaba) | RF-12 |
| `Core/CommandTable.cs`, `Plugin.cs` (`ITAYUDA`), `README.md` | Botones «Listar» en Puntos y Perfiles; entradas de ayuda y README | AGENTS.md |

## 4. Decisiones (con alternativa descartada)
| # | Decisión | Alternativa descartada | Fuente / motivo |
|---|---|---|---|
| D-1 | **Todo el contenido se calcula en el núcleo y llega al CAD ya en texto** (celdas formateadas) | Formatear en cada salida | RF-10: las cuatro salidas dan las mismas cifras; se prueba sin CAD |
| D-2 | **Un modelo de listado** (`ListingTable`) con cuatro escritores (rejilla, tabla, CSV, texto) | Un generador por salida | Menos código y un solo sitio para cambiar columnas |
| D-3 | **Tabla nativa con respaldo** (`ListingService`): primero `Table` del CAD; si falla (API, estilo, versión) → textos y líneas | Solo textos | Decisión de Samuel (21/11/2026); `[APP]` tcpMDT usa `ACAD_TABLE` en BricsCAD |
| D-4 | **`TableHost` por plataforma solo si T0.3 lo exige** (no se crea por adelantado) | Crearlo siempre | Regla de la 012: las diferencias en `Platform/`; evitar código muerto |
| D-5 | Perfil: **tramo que empieza en la fila** (parcial, desnivel, pendiente) y **pendiente en tanto por uno, 6 decimales**, con opción de porcentaje | Tramo que termina en la fila (como Álvaro podría suponer) | `[APP]` §23.3 (comprobado con 8 filas) |
| D-6 | Columnas del perfil **por defecto las 5 de tcpMDT (P.K., Cota, Parcial, Pendiente, Código)**; **Distancia acumulada** y **Desnivel** (de Álvaro) como columnas opcionales | Todas por defecto | `[APP]` IMPRIMIR: con las 5 el texto sale idéntico al de tcpMDT; `[REF]` Álvaro RF-2 |
| D-7 | CSV en **UTF-8 con BOM** | UTF-8 sin BOM / ANSI | Excel en español abre bien los acentos con BOM; el resto de CSV de IM-Terra (sin BOM) no cambia |
| D-8 | Listado de texto **idéntico al «.txt» de tcpMDT**: UTF-8 sin BOM, CRLF, sin fecha; columnas del ancho de su texto más largo, un espacio entre columnas y otro al final de línea; título con sangría `⌊(ancho − largo − 4)/2⌋`; guiones; **tres líneas vacías al final**; alineación a la derecha para números y por columna para texto | El estilo de `DOLMENES.PRN` (Latin-1, con fecha) | `[APP]` IMPRIMIR (§23.4): oráculos `listar_puntos_tcpmdt.txt` y `listar_perfil_tcpmdt.txt` |
| D-9 | `ITPERLIST` lee un `.LON` con `LonFile.Read`; el perfil **recién calculado** pasa por la misma ruta de código que el `.LON` (lista de PK/cota) | Re-implementar la lectura | Spec 020; un solo cálculo de parcial/pendiente |
| D-10 | La ventana es **de solo lectura** (sin Editar/Insertar/Borrar) | Editor completo como tcpMDT | Fuera de alcance (spec) |
| D-11 | Capa por defecto **`ITCP-LISTADOS`** | `TOPO-ROTULOS` de tcpMDT | Convención `ITCP-*` de IM-Terra (cambiable) |
| D-12 | Un **comando por cosa** (`ITPUNLIST`, `ITPERLIST`) además de la opción en `ITPERLON`/`ITPERTRANS` | Solo la opción en los perfiles | `.LON` de tcpMDT sin recalcular; coherencia con `ITPUNEXP` |

## 5. Fases (se detallan en `tasks.md`)
**F0 Mediciones y oráculos** (última fila del perfil en tcpMDT, contenido de la tabla de tcpMDT como oráculo, API de tablas de BricsCAD desde .NET, CSV en Excel) → **F1 Núcleo: modelo, formato, reparto, CSV y texto** (tests primero) → **F2 Constructores** (puntos, perfil, transversales) → **F3 Opciones y ventana** → **F4 Tabla en el dibujo** (nativa y respaldo) → **F5 Comandos y cinta** (`ITPUNLIST`, `ITPERLIST`, «Listado» en perfiles) → **F6 Prueba en BricsCAD, documentación, validación y PR** (en `desarrollo_samuel`, sin subir).

## 6. Estrategia de pruebas
| Prueba | Cómo | RF |
|---|---|---|
| Puntos contra tcpMDT | **Oráculo:** contenido de la tabla de tcpMDT (101 filas de `listados009.dwg`, extraído con LISP a `_pruebas\listados009\tabla_tcpmdt.csv`) frente a `PointListing` + `ListingTable` con 3 decimales | RF-1, RF-10 |
| Perfil contra tcpMDT | **Oráculo:** `Eje1.LON` y las filas observadas del listado de tcpMDT (+ la fórmula del tramo: parcial = ΔPK, pendiente = Δcota/parcial); última fila según T0.1 | RF-2, RF-3 |
| Formato de números | Decimales 0 a 8, coma/punto, negativos, NaN, redondeo (0,0005; -0,0004), `-0.000` | RF-10 |
| CSV | Contenido exacto con cada separador y coma decimal; comillas y separadores dentro del texto; BOM; vacíos; conflicto coma decimal/coma | RF-8 |
| Texto | **Byte a byte contra los `.txt` de tcpMDT**: puntos (quitando la columna «Nivel») y perfil `Eje1.LON` (quitando sus dos filas «0.000»); más casos propios (título más largo que la tabla, columna de texto vacía, acentos) | RF-9 |
| Reparto | 0, 1, N, N+1 y 10.000 filas con N líneas: número de bloques, título y cabecera repetidos | RF-6, RF-7 |
| Transversales | Listado a partir de las secciones de `ITPERTRANS` (datos de `Ejemplo`/sintéticos) frente al CSV actual (mismos datos) | RF-4 |
| Configuración | Lectura/escritura de `config.xml` con y sin la sección nueva | RF-11 |
| En BricsCAD V25 (puente + pantalla) | `ITPUNLIST` y `ITPERLIST` con las cuatro salidas; **la tabla creada por código se compara con la de tcpMDT** (filas, columnas, textos); respaldo forzado con una variable de entorno de prueba (`ITCP_SIN_TABLA=1`); CSV abierto con Excel/LibreOffice | RF-5, RF-6, RF-7 |
| Regresión | `CoreTests` (133 OK + 11 previos + nuevas), compilación BricsCAD 0/0, `CommandTable` actualizada, `ITPERLON`/`ITPERTRANS` sin «Listado» iguales que antes | NFR |
| AutoCAD | No se puede compilar aquí: la tabla nativa usa la API compartida; lo comprobará Álvaro | NFR |

## 7. Cobertura de RF
| RF | Parte del plan | Fase |
|---|---|---|
| RF-1 listado de puntos | `PointListing`, `ListingCommands` | F2, F5 |
| RF-2, RF-3 perfil | `ProfileListing`, `ListingCommands` | F0, F2, F5 |
| RF-4 transversales | `SectionListing` | F2, F5 |
| RF-5 ventana | `ListingForm` | F3 |
| RF-6 tabla nativa | `ListingService`, `ListingSplit`, `TableHost` (si procede) | F1, F4 |
| RF-7 respaldo | `ListingService` | F4 |
| RF-8 CSV | `ListingCsv` | F1 |
| RF-9 texto | `ListingText` | F1 |
| RF-10 mismas cifras | `ListingTable.Format` | F1 |
| RF-11 configuración | `ListingOptions` | F3 |
| RF-12 opción en perfiles | `ProfileCommands` | F5 |

## 8. Riesgos
| # | Riesgo | Mitigación |
|---|---|---|
| R-1 | La API .NET de tablas de BricsCAD no coincide con la de AutoCAD (celdas, estilo, altura) | T0.3 la mide con una sonda; `TableHost` solo si hace falta; respaldo de textos y líneas siempre disponible |
| R-2 | Tablas de 10.000 filas lentas o inestables | Reparto en bloques (por defecto 100 líneas, como tcpMDT en su ejemplo), creación en una transacción y prueba de rendimiento |
| R-3 | El listado de transversales difiere de tcpMDT (la última fila del perfil ya está resuelta: vacía) | Duda abierta de la spec: se parte del CSV actual |
| R-4 | La regla de la sangría del título solo está comprobada con dos muestras | Pruebas con las dos; si otras columnas difieren, se ajusta con una tercera muestra de tcpMDT |
| R-5 | El cambio en `ProfileCommands` altera el CSV existente | Solo se añade una opción nueva; prueba de que el CSV es idéntico al de antes |
| R-6 | AutoCAD no compilable aquí | Código de tabla en una sola clase con `try/catch` y respaldo; lo comprueba Álvaro; aviso en el PR |
| R-7 | Choque con la T5 de la 012 (de Álvaro) y con la 021 (edición de puntos) | `CommandTable` y el listado son piezas aisladas; la edición desde la ventana queda fuera |

## 9. Dependencias y cambios de formato
- **Dependencias nuevas:** ninguna (el `.xlsx` queda para otra spec). **Formatos de proyecto:** sin cambios. **`config.xml`:** sección nueva `Listing` (se ignora en versiones antiguas).
- **Repo (Álvaro):** `src/IMTerra.Core/Listing/` (nuevo), `src/IMTerra/Commands/ListingCommands.cs`, `Cad/ListingService.cs`, `UI/ListingForm.cs`, `UI/Settings.cs`, `ProfileCommands.cs` (opción nueva), `Core/CommandTable.cs`, `Plugin.cs` (`ITAYUDA`), `README.md`, `docs/`, `tests/CoreTests`, y `Platform/` si hace falta `TableHost`.
- **Fuera del repo:** oráculos y capturas en `Referencias\Analisis_tcp_MDT` (`Funciones_probadas.md` §23, `_pruebas\listados009`).
