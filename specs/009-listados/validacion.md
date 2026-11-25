# Validación de la spec 009

# Validación — Spec 009: Listados de puntos y perfiles (ventana, tabla en el dibujo, CSV y texto)

**Fecha:** 21/11/2026 · **Spec:** [`spec.md`](spec.md) · **Plan:** [`plan.md`](plan.md) · **Tareas:** [`tasks.md`](tasks.md) (27/27) · **Rama:** `desarrollo_samuel` (commits `6abee27` a `eb2992f`; sin push ni PR)

**Veredicto: cumplida con reservas** (abajo). IM-Terra lista puntos, el perfil de un `.LON` y los transversales en una ventana, en una tabla del dibujo (nativa, con respaldo), en CSV y en un listado de texto **idéntico al de tcpMDT**; los oráculos de tcpMDT (101 puntos y `Eje1.LON`) se reproducen celda a celda y, en el texto, byte a byte. Falta AutoCAD (código de tabla no compilable aquí), V26, Excel real y el listado de transversales de tcpMDT, que no se observó.

## 1. Pruebas ejecutadas
| Qué | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25` e `ITCP_SIN_RED`) | **140 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5): **+7 pruebas nuevas** (`Listados: …`) y las 133 anteriores sin cambios; `Arquitectura` (el núcleo no referencia ningún CAD) en OK |
| Compilación | `IMTerra.Core` net46 y net8.0 y proyecto de BricsCAD V25 (etapas **completa y mínima**): 0 errores y 0 avisos. **Proyecto de AutoCAD: no compilable aquí** |
| Listado de texto frente a tcpMDT | **Byte a byte:** los 101 puntos (con la columna «Nivel» que IM-Terra no tiene añadida en la prueba) y `Eje1.LON` (con las 2 filas «0.000» de cabecera que añade tcpMDT) coinciden con los `.txt` del motor de listados de tcpMDT 25 |
| Puntos | `PointListing` devuelve las **101 filas de la tabla de tcpMDT** celda a celda aunque entren mezcladas (orden numérico por nombre) |
| Perfil | `ProfileListing` da las **36 filas** de tcpMDT (P.K., Cota, Parcial, Pendiente, Código; última fila con parcial y pendiente vacíos); en BricsCAD, `ITPERLIST` con `Eje1.LON` produce `.prn` y `.csv` con **0 diferencias de valores** frente al listado de tcpMDT |
| Transversales | CSV del listado **idéntico** al que escribe `ProfileExport.WriteSectionsCsv` (`ITPERTRANS`) |
| Tabla nativa en BricsCAD V25 | 101 puntos de IM-Terra importados de la tabla de tcpMDT → **2 `ACAD_TABLE`** (102×5 y 3×5, capa `ITCP-LISTADOS`) con **las mismas 505 celdas** que la tabla de «Rotular Puntos» de tcpMDT (**0 diferencias**) |
| Respaldo de textos y líneas | Con `ITCP_SIN_TABLA=1`: **505 textos y 119 líneas** (2 bloques), el mismo contenido que la tabla de tcpMDT (**0 diferencias**) |
| Ventana, CSV y texto | `ITPUNLIST` e `ITPERLIST` abren la ventana (5 y 36 filas); «Guardar texto» y «Guardar CSV» escriben los ficheros (CSV con BOM, separador `;`); el destino elegido se recuerda en `config.xml` |
| `ITPERLON` con «Listado» | Tras dibujar el perfil (`P-1`, 121,27 m, 60 puntos) se abre el listado de 60 filas |
| Rendimiento | `.LON` de **10.000 puntos**: la ventana abre al instante (rejilla virtual) y las **100 tablas nativas (10.305 filas) se crean en unos 10 s** |
| Rutas y ficheros bloqueados | `CoreTests`: ruta con acentos y espacios y CSV abierto en otro programa (`IOException`) |
| Opciones | Diálogo con vista previa que dibuja un listado de puntos y otro de perfil con los parámetros elegidos (captura `009_imterra_opciones_listado.jpg`) |
| Cinta y menú | `ITPUNLIST` (panel Puntos) e `ITPERLIST` (panel Perfiles) en `CommandTable`; la prueba de la tabla da 7 y 3 botones (40 en total) |

## 2. Requisitos
| RF | Cobertura | Evidencia |
|---|---|---|
| RF-1 listado de puntos | ✔ | `PointListing`, `ITPUNLIST`; oráculo de 101 puntos |
| RF-2 listado de perfil | ✔ (◐ origen) | `ProfileListing`, `ITPERLIST` (un `.LON`) y opción «Listado» de `ITPERLON` para el perfil recién calculado; el origen del perfil es un `.LON` o lo calculado en ese momento |
| RF-3 tramo que empieza en la fila, última fila vacía, pendiente en tanto por uno | ✔ | 36 filas de `Eje1.LON` = tcpMDT |
| RF-4 transversales | ✔ (◐ sin oráculo) | `SectionListing`, opción «Listado» de `ITPERTRANS`; CSV igual al actual; **el listado de transversales de tcpMDT no se observó** |
| RF-5 ventana | ✔ | `ListingForm` (rejilla virtual, Copiar, Tabla, CSV, texto) |
| RF-6 tabla nativa dividida | ✔ | `ListingService`, `ListingSplit`; 2 tablas de 100+1 filas; 100 tablas de 10.000 filas |
| RF-7 respaldo | ✔ | `ITCP_SIN_TABLA=1`; mismo contenido y reparto |
| RF-8 CSV | ✔ | `ListingCsv`: separador, coma decimal, cabecera, BOM, escape |
| RF-9 listado de texto idéntico al de tcpMDT | ✔ | Byte a byte con los dos oráculos |
| RF-10 mismas cifras en las cuatro salidas | ✔ | `ListingTable.Format` única; tabla, texto y CSV comparados |
| RF-11 configuración | ✔ | `ListingOptions` en `config.xml`; el destino se recordó entre ejecuciones |
| RF-12 opción en `ITPERLON`/`ITPERTRANS` | ✔ (◐ transversales) | `ITPERLON` comprobado en vivo; `ITPERTRANS` por código y por prueba del listado, no ejecutado en pantalla |

## 3. Criterios de finalización
1. **Puntos:** ✔ 103 × 5 en tcpMDT; IM-Terra produce 102 × 5 + 3 × 5 con **las mismas 505 celdas** (100 líneas por tabla; con 101 líneas por tabla sería una sola de 103 × 5).
2. **Perfil:** ✔ 36 filas idénticas a las de tcpMDT, última fila vacía.
3. **Tabla:** ✔ `ACAD_TABLE` en BricsCAD V25 y respaldo con el mismo contenido.
4. **CSV y texto:** ◐ el texto es idéntico byte a byte a tcpMDT; el CSV se comprobó con LibreOffice (con y sin BOM), **no con Excel** (no está instalado).
5. `CoreTests`, compilación BricsCAD y prueba en vivo: ✔; AutoCAD: sin compilar aquí.

## 4. Reservas y lo que NO se ha probado
- **AutoCAD:** no compilable aquí. `ListingService` usa solo la API de tablas común a AutoCAD y BricsCAD (`SetSize`, `SetTextString` de 4 parámetros, `SetAlignment`, `MergeCells`, `GenerateLayout`), pero **no se ha ejecutado en AutoCAD**; el respaldo cubre un fallo. Lo comprobará Álvaro.
- **V26 y otros CAD:** sin equipo.
- **Excel:** no está instalado; se mantiene el BOM por la convención de Excel en Windows. tcpMDT escribe `.xls` (NPOI): `.xlsx` queda para otra spec.
- **Listado de transversales:** el de tcpMDT no se observó; se partió del CSV de `ITPERTRANS`. `ITPERTRANS` con «Listado» no se ejecutó en pantalla.
- **Regla de la sangría del título:** `⌊(ancho − largo − 4)/2⌋` solo está comprobada con las dos muestras (puntos y perfil); con otras columnas podría diferir.
- **Defecto de tcpMDT que no se imita:** el listado impreso del perfil añade dos filas «0.000» al principio (las líneas `*ruta` del `.LON`).
- **No se compararon con tcpMDT:** la «Altura de texto» ni el estilo de tabla (tcpMDT usa el estilo `Standard`); la separación entre tablas contiguas; Word y el botón CAD del motor de listados.
- **Respaldo con 10.000 filas:** no se midió (≈ 50.000 textos y 10.000 líneas).
- **Incidentes de prueba:** *Listar Perfil* de tcpMDT reescribió `Eje1.LON` (sin cabecera y con otro ancho): se restauró y `CoreTests` no cambió; la copia con el defecto queda en `listados009\Eje1_reescrito_por_tcpmdt.LON`. Al cargar IM-Terra para las pruebas, BricsCAD volvió a anotar su menú de la barra en tu `classic-ribbon.cui`: se retiró con `CUIUNLOAD` y se borró `%LOCALAPPDATA%\IMTerra\menu`.
