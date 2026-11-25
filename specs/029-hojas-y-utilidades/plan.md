# Plan 029 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Plan interno 029a — Hojas

**Estado:** Hecha con reservas: 029a y 029b (23/11/2026)

## Visión general
Dos capas: un **núcleo geométrico sin CAD** (`IMTerra.Core\Sheets\`) que calcula la matriz de hojas, la numeración, la asignación de entidades a hojas y el partido de segmentos/polilíneas/arcos/círculos; y una **capa CAD** (`IMTerra\Cad\SheetService.cs` + `Commands\SheetCommands.cs` + `UI\SheetSettings.cs`, `PreviewsSheet.cs`) que dibuja marcos y textos, crea presentaciones, parte entidades y escribe los `.dwg`. Misma estructura que 007 y 028 (copias para BricsCAD por `BricsCad.map`).

## Módulos
| Módulo | Contenido | RF |
|---|---|---|
| `Core\Sheets\SheetGrid.cs` | `SheetFormat` (ancho, alto), `SheetGrid.Create(window, format, scale, rounding)`: dimensión efectiva = parámetro × escala / 1000; origen redondeado; filas/columnas (estimación al entero más próximo y matriz real que cubre la ventana); `Sheet` (índice estable, columna, fila, esquina). | RF-1 |
| `Core\Sheets\SheetNumbering.cs` | `Number(sheets, sense)` con los tres sentidos observados y `Label(prefix, n, digits)` (≥ 2 cifras). | RF-2 |
| `Core\Sheets\SheetSplit.cs` | Entidades como datos (segmentos, polilíneas con bulge, arcos, círculos, puntos): qué hojas toca cada una (intersección exacta con los rectángulos) y partido en los bordes (segmentos y tramos de polilínea, **arcos y círculos por ángulos**; D-E). Devuelve tramos con su hoja. | RF-3, RF-4 |
| `Core\Sheets\SheetNames.cs` | Nombres de fichero y de presentación (`nombre + texto`), validación del prefijo (sin `:` ni `\`), caracteres no válidos. | RF-8, RF-10 |
| `Cad\SheetService.cs` | Dibujar marcos (`Polyline` cerrada) y textos en la capa; **XDATA propio** (aplicación `INGEMISUR_TCP`, clave `HOJA`: id de hoja, escala) en marco y texto (D-F); localizar el esquema (para borrar, renumerar, presentaciones); recoger entidades del dibujo como datos del núcleo; aplicar el partido. | RF-5, RF-6, RF-8 |
| `Cad\SheetLayouts.cs` | Crear/actualizar presentaciones por hoja con el nombre del texto, papel del formato, ventana encuadrada al marco con margen y a la escala del esquema (D-D), y cajetín opcional (inserción de un bloque con atributos `HOJA`, `NHOJAS`, `ESCALAS`, `DESIGNACION`, `FECHA`). Las diferencias AutoCAD/BricsCAD en ventanas, si aparecen, van a `Platform\`. | RF-7 |
| `Cad\SheetSaver.cs` | Un `.dwg` por hoja (clonar las entidades de la hoja a una base nueva con `WblockCloneObjects`/`Database.Wblock`), quitarlas del dibujo y avisar de lo que queda sin hoja. | RF-8 |
| `Commands\SheetCommands.cs` | `ITHOJAS`, `ITHOJASNUM`, `ITHOJASBORRAR`, `ITHOJASPRES`, `ITHOJASPARTIR`, `ITHOJASGUARDAR` con `OptionsForm.Edit` y vista previa; un solo `U` por comando. | RF-5…RF-10 |
| `UI\SheetSettings.cs`, `PreviewsSheet.cs` | Clases de opciones con atributos (`Category/DisplayName/Description/Limits/EnabledIf/Editor`), `AppSettings.Sheets`, sección `Hojas` de `config.xml`, tabla de formatos propia (DIN-A0…A3 y USER: valores de `Perfiles\Hojas.dat`), vista previa que dibuja la matriz sobre la ventana. | RF-5, RF-9 |
| Registro | `CommandTable` (panel «Hojas» y su entrada en el menú), `MenuTests`, `ITAYUDA` en `Plugin.cs`, README, `docs\pruebas-bricscad.md`, sonda `Cad\SheetProbe.cs` (`ITPRUEBAHOJAS`). | RF-9 |

## Decisiones de diseño (con la alternativa descartada)
1. **Núcleo con entidades como datos, no con tipos del CAD.** Alternativa: partir con las clases del CAD directamente; descartada porque no se puede probar sin CAD ni reutilizar para AutoCAD y BricsCAD. Fuente: arquitectura de 007/028.
2. **Partido exacto por intersección con rectángulos** y asignación de cada tramo a la hoja que contiene su punto medio; evita los huecos que dejó tcpMDT (hoja rozada, círculo y arco sin guardar). Alternativa: copiar tcpMDT (solo líneas y polilíneas); descartada por D-E (Samuel aprueba la propuesta). [APP §36]
3. **Hojas existentes = las atravesadas por alguna entidad (geométrico)**, no por vértices o muestreo. [D-C]
4. **Identidad de hoja por id en XDATA**, no por la elevación Z del texto como hace tcpMDT; marco y texto comparten el id, así «Borrar», «Renumerar» y «Presentaciones» no dependen de la posición. Alternativa: copiar la Z de tcpMDT; descartada por frágil (D-F). Consecuencia: los esquemas de tcpMDT **no** se reconocen (se podría añadir leyendo su XDATA `MDT` más adelante).
5. **Presentaciones con ventana a escala del esquema con margen configurable** y cajetín **opcional** elegido en el cuadro; sin cajetín, solo la ventana. Alternativa: reproducir la ventana de tcpMDT (1028 × 680, vista de 840 u de alto, sin relación con la escala): descartada por incoherente. [D-D; APP §36]
6. **`WblockCloneObjects` para guardar hojas**: copia entidades con capas, tipos de línea y estilos a una base nueva. Riesgo en BricsCAD: ver abajo.
7. **Formatos de hoja en una tabla propia en `config.xml`**; no se leen `Hojas.dat` ni `fmtHojas.dat`. [D-H]

## Estrategia de pruebas
- **`CoreTests` (`SheetsTests.cs`, `SheetsUnitTests.cs`), con los oráculos del §36:**
  - ventana 0,0–5000,5000, DIN-A0, escala 1000, redondeo 100: estimación «24 hojas (6 × 4)»; los 10 marcos observados (esquinas exactas) y las 10 posiciones de texto (`x0 + 0,4·ancho`, `y0 + 0,4·alto`), con la hoja que tcpMDT omitió documentada como diferencia (criterio geométrico exacto da una hoja más);
  - numeración: los tres sentidos reproducen `h01…h10`, `hk01…hk10` y `m01…m10` de las observaciones;
  - partido: las 2 líneas del dibujo de prueba dan los 14 tramos observados (coordenadas ≤ 1 mm); polilínea con arco partida en x = 1188 en dos polilíneas de 3 vértices (la comprobación de tramos curvos con bulge);
  - casos sintéticos: ventana de una hoja, ventana invertida, origen no múltiplo, más de 99 hojas, hoja rozada, círculo y arco sobre un borde (ángulos), polilínea cerrada y con bulge, nombres con caracteres prohibidos; rendimiento (500 hojas, 50 000 segmentos en ≤ 2 s).
- **BricsCAD V25:** sonda `ITPRUEBAHOJAS` sobre un dibujo sintético: esquema, renumerar en dos sentidos, borrar una hoja, partir, presentaciones (nombre, papel, ventana centrada y a escala, atributos), guardar (nombres y contenido de cada `.dwg` leído de vuelta) y recuento de `U`; capturas del cuadro y de la vista previa. Comparación con el §36 en la medida en que el resultado deba coincidir.
- **AutoCAD:** no instalado; solo compila, lo prueba Álvaro.

## Riesgos
- **Ventanas de presentación en BricsCAD** (V-24, riesgo de la 012): crear y encuadrar un `Viewport` por código puede diferir de AutoCAD; mitigación: probar pronto en BricsCAD (T-presentaciones) y aislar lo distinto en `Platform\`.
- **`WblockCloneObjects` en BricsCAD:** si no existe o falla con ciertas entidades, alternativa `Database.Wblock` o `DeepCloneObjects` a una base nueva; se prueba antes de montar el comando.
- **Cajetín:** el bloque con atributos debe existir en el dibujo (no se copia el de tcpMDT); si falta, se avisa y se crea la presentación sin él.
- **Una presentación por hoja ralentiza** dibujos con cientos de hojas; límite razonable y aviso.
- **Entidades fuera de la lista** (bloques, hatch, splines, 3D): van a la hoja de su punto de inserción o del centro de su extensión; no se parten (D-E) y se documentan.
- **Datos extendidos propios**: nueva clave `HOJA` bajo la aplicación `INGEMISUR_TCP` (aplicación ya existente; no es un cambio de formato de fichero de tcpMDT).

## Dependencias nuevas y cambios de formato
Ninguna dependencia nueva. Configuración nueva: sección opcional `Hojas` en `config.xml` (formatos, valores de los cuadros, cajetín). Sin cambios en formatos de fichero.

## Orden de implementación (se detalla en `tasks_029.md`)
1. Núcleo: matriz y numeración (con los oráculos). 2. Núcleo: partido y asignación. 3. Capa CAD: esquema, renumerar, borrar. 4. Presentaciones (prueba temprana en BricsCAD). 5. Partir y guardar. 6. Cuadros, vista previa y registro (cinta, menú, `ITAYUDA`, README). 7. Sonda, validación y `pr_029.md`.


---

# Plan interno 029b — Utilidades de dibujo de uso diario

**Estado:** Hecha con reservas: 029a y 029b (23/11/2026)

## Visión general
Mismo esquema que 007, 028 y 029a: un **núcleo pequeño sin CAD** (`IMTerra.Core\Utilities\`) con los cálculos que tienen oráculo (cotas de vértices frente a una superficie, longitudes 2D y 3D, pendiente, lista `.CAP`) y una **capa CAD** (`Cad\UtilService.cs`, `Commands\UtilCommands.cs`, `UI\UtilSettings.cs`, `PreviewsUtil.cs`) que lee y modifica entidades. Reutiliza `ISurface.TryGetZ` y `Prompts.CurrentSurface` (superficie actual de `ITSUPACT`/`ITSUPCREAR`).

## Módulos
| Módulo | Contenido | RF |
|---|---|---|
| `Core\Utilities\Elevation.cs` | `Elevation.OfPolyline(ISurface, vértices)` → cotas por vértice + lista de vértices fuera de la superficie; `Elevation.DiscretizeArc(...)` para arcos (paso por flecha o por ángulo, igual que la discretización que ya usan las curvas). Un vértice fuera conserva su cota previa (D-C) y se cuenta. | RF-1, RF-4 |
| `Core\Utilities\PolyMeasure.cs` | Longitud 2D y 3D de una polilínea (segmentos rectos y tramos con bulge, por su desarrollo en 2D; la 3D con la cota lineal a lo largo del tramo), totales, `Slope(z0, z1, d)` en %. | RF-2, RF-5, RF-6 |
| `Core\Utilities\LayerList.cs` | `.CAP`: leer (líneas no vacías, sin duplicados, ignora `\r`), escribir (CRLF, sin cabecera, sin línea final vacía como tcpMDT) y resolver contra las capas del dibujo (existentes / inexistentes). | RF-3 |
| `Cad\UtilService.cs` | Convertir entidades a datos del núcleo y aplicar el resultado: reemplazar `Line`/`LWPOLYLINE`/`Arc` por polilínea 3D (`Polyline3d`) conservando capa, color, tipo de línea y XDATA; cambiar color opcional; rotular texto de longitud; congelar/descongelar capas; borrar entidades de capas (incluso congeladas). | RF-4…RF-7 |
| `Commands\UtilCommands.cs` | `ITELEVSUP`, `ITPENDIENTE`, `ITLONGPOL`, `ITCAPASAISLAR`, `ITCAPASLIMPIAR` con `OptionsForm.Edit` y vista previa; `Run*` internos para la sonda; un solo `U` por comando. | RF-4…RF-9 |
| `UI\UtilSettings.cs`, `PreviewsUtil.cs` | Clases de opciones con atributos, `AppSettings.Utils` (sección `Utilidades` de `config.xml`), editor de la lista de capas (dos listas con `>>`, `>`, `<`, `<<`, designar, guardar y cargar), vistas previas. | RF-8 |
| Registro | `CommandTable` (panel «Utilidades»), `MenuTests`, `ITAYUDA`, README, `docs\pruebas-bricscad.md`, sonda `Cad\UtilProbe.cs` (`ITPRUEBAUTIL`). | RF-8 |

## Decisiones de diseño (con la alternativa descartada)
1. **Polilínea 3D en lugar de `LWPOLYLINE` con elevación:** una `LWPOLYLINE` solo admite una cota; tcpMDT produce `POLYLINE` 3D con cota por vértice [APP §37]. Alternativa: dejar la 2D con `Elevation` media; descartada por perder la forma.
2. **Cota solo en los vértices** (no se añaden vértices en los cambios de pendiente del TIN): es lo que hace tcpMDT sin «Incorporar cortes con el modelo»; esa opción queda fuera de alcance (podría reutilizar `ISurface.AddBreaks` más adelante).
3. **Avisar de los vértices fuera de la superficie sin cambiar su cota** (D-C): mantiene el resultado de tcpMDT y añade información. Alternativa: borrar o extrapolar; descartada por distinto de tcpMDT.
4. **Pendiente con flecha propia:** el bloque `FLECHAS+/-` de tcpMDT no se copia (RNF-3 y AGENTS.md); la flecha será una polilínea cerrada pequeña (triángulo) en la capa correspondiente, con tamaño proporcional a la altura del texto. La posición exacta (a mitad del tramo, texto girado y legible) y el tamaño se confirman con Samuel antes de implementar T3 (duda abierta de la spec).
5. **Aislar con congelado de capas (`Layer.IsFrozen`)**, no con `IsOff`, para reproducir tcpMDT [APP §37]; la capa actual no se puede congelar: si no está entre las elegidas, la actual pasa a ser la primera elegida (D-F). La capa `0` no se congela (D-F, distinto de tcpMDT).
6. **Limpiar** abre las capas congeladas o bloqueadas de forma temporal para borrar y restaura su estado, en la misma transacción.
7. **Listado de longitudes en la línea de comandos** (sin impresora, Word o Excel) [spec, fuera de alcance].

## Estrategia de pruebas
- **`CoreTests` (`UtilitiesTests.cs`):**
  - cota en (270, 250) = 45,49915 y (290, 310) = 47,61057 con `u029.SUP` (oráculo §37, ruta de `ITCP_PRUEBAS25`), ≤ 1 mm; un punto fuera de la triangulación queda marcado y conserva su cota;
  - longitudes 2D 67,678 y 3D 116,878 de la polilínea del §37; línea de longitud cero, un vértice, cerrada, con arco (desarrollo del bulge); pendiente con signo y distinta cota nula;
  - `.CAP` leído y reescrito idéntico byte a byte a `u029.CAP` (`EJE⏎SUP-PRUEBA_PUNTOS` con CRLF), con líneas vacías y repetidas y capas inexistentes;
  - rendimiento: 100 000 vértices sobre una superficie de 100 000 triángulos ≤ 2 s.
- **BricsCAD V25:** sonda `ITPRUEBAUTIL` en un dibujo nuevo con una superficie sintética: elevar una `LINE`, una `LWPOLYLINE` y un `ARC` (comprobar la cota en los vértices, que la `LWPOLYLINE` pase a 3D y que conserve capa y color), longitud 2D/3D (texto exacto `Pol 1⏎Dist 2D:…⏎Dist 3D:…`), pendiente (textos y capas), aislar (capas elegidas descongeladas y las demás congeladas; actual y `0`), limpiar (también una capa congelada), guardar y cargar `.CAP`; capturas del cuadro y de la vista previa.
- **AutoCAD:** no instalado; solo compila.

## Riesgos
- **Rotular pendiente:** lo observado en tcpMDT es parcial (D-D y duda abierta); se pide confirmación del aspecto antes de T3.
- **Reemplazar entidades por `Polyline3d`:** en BricsCAD el alta de vértices `PolylineVertex3d` y la copia de propiedades pueden diferir (visto en 029a con `RemoveVertexAt`): se crea la polilínea nueva con `SetPropertiesFrom` y se prueba en vivo.
- **Superficies de malla (MDE) frente a TIN:** `ISurface.TryGetZ` ya cubre las dos; el oráculo es un TIN.
- **Congelar la capa actual:** AutoCAD y BricsCAD lo prohíben; se resuelve cambiando la actual antes (D-F).
- **Capas de xref o bloqueadas** en limpiar: se avisa y se omiten las de xref.

## Dependencias nuevas y cambios de formato
Ninguna dependencia nueva. Configuración nueva: sección opcional `Utilidades` en `config.xml`. Formato nuevo de fichero propio: ninguno (el `.CAP` es el de tcpMDT).

## Orden de implementación (se detalla en `tasks_029b.md`)
1. Núcleo: cotas, longitudes y `.CAP` con sus oráculos. 2. Capa CAD: elevar. 3. Longitud de polilíneas. 4. Aislar y limpiar capas con `.CAP`. 5. Rotular pendiente (tras confirmar el aspecto). 6. Cuadros, vistas previas y registro. 7. Sonda, validación y `pr_029b.md`.
