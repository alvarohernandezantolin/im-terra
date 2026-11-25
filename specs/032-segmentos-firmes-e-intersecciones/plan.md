# Plan interno 032a — Segmento de vial propio

**Estado:** 032a hecha con reservas (24/11/2026); 032b a 032d sin spec

## Enfoque
Núcleo puro en `src/IMTerra.Core/Segment/` (net46 + net8.0, sin CAD, C# 8 sin ValueTuple) que **agrupa por referencia** los componentes ya existentes (`Road/`, `Axis/`, `Section/`, `Superelevation/`) y añade el contenedor `.ITSEG`, el informe, la verificación, la extracción y las conversiones. La capa CAD sigue el patrón de la 006c, la 007 y la 028: cuadro con vista previa, servicio, comandos, panel, sonda. **Se desarrolla P1 y luego P2** (D-1); RF-9, RF-10 y RF-15 (gálibo, marcas, bloques) quedan fuera.

## Módulos (RF que cubre cada uno)
| Módulo | Contenido | RF |
|---|---|---|
| `Segment/RoadSegment.cs` | Modelo: nombre y referencias (eje, longitudinal obligatorios; rasante, transversales, peraltes, sobreanchos, sección `.ITSEC`; fecha y PK inicial/final por componente); validación | RF-1 |
| `Segment/SegmentText.cs` | Lectura/escritura del `.ITSEG` (texto, rutas **relativas**, CRLF, fecha de cada componente; mismo estilo que `SectionText`) | RF-2 |
| `Segment/SectionFile.cs` | Fichero de sección tipo `.ITSEC` (reutiliza `TypicalSection`/`SectionText` de la 007; el `config.xml` sigue sirviendo sin segmento) | RF-1, RF-2 |
| `Segment/SegmentAuto.cs` | «Automático»: por nombre, busca `.EJE .LON .TRA .RAS .PER .SOB (.ITSEC)` en la carpeta | RF-3 |
| `Segment/SegmentReport.cs` | Informe por rango de PK (por elemento, puntos singulares y/o intervalo), texto y CSV con el formato de la 009; aviso «debe importar el Eje» si falta [MSG §39] | RF-4 |
| `Segment/SegmentVerify.cs` | Verificación → lista (PK ini, PK fin, código, descripción) y estado «No generado / Generado sin errores / Generado con avisos»; incluye componente ausente o más nuevo («obsoleto») | RF-5 |
| `Segment/SegmentExtract.cs` | Recorte entre dos PK de eje, longitudinal, rasante, transversales, peraltes y sobreanchos conservando el PK original; el acuerdo cortado se recalcula (cota exacta en el límite); salida en subcarpeta con el nombre del segmento | RF-6 |
| `Segment/SegmentPolyline.cs` | Segmento → vértices 3D (con intervalos por recta/curva) y vértices 3D → eje + longitudinal | RF-7 |
| `Segment/SegmentFromPoints.cs` | Eje + puntos → rasante (PK por proyección, cota del punto, franja a cada lado) | RF-8 |
| `IMTerra/UI/SegmentSettings.cs`, `PreviewsSegment.cs` | Opciones por comando (sección opcional `Segmentos` de `config.xml`) y vista previa | RF-11, RF-13 |
| `IMTerra/Cad/SegmentService.cs`, `Commands/SegmentCommands.cs` | Cargar, guardar, informe, verificar, extraer, convertir; una transacción por comando; `ITSEGDEFINIR`, `ITSEGINFORME`, `ITSEGVERIFICAR`, `ITSEGEXTRAER`, `ITSEGAPOLILINEA`, `ITSEGDEPOLILINEA`, `ITSEGDEPUNTOS` | RF-11, RF-13 |
| Adaptación de `ITSEC*`, `ITPERLON`/`ITPERTRANS` | Aceptar un segmento como alternativa a pedir cada fichero; `ITVOLUMEN` queda igual | RF-12 |
| `Cad/SegmentDraw.cs` | `ITSEGPERFILES` (reutiliza `ProfileDrawer` y 029a) e `ITSEGREVISAR` reducido a vista por PK | RF-14 |
| Panel «Segmentos», `ITAYUDA`, README | `CommandTable`; en el README, nota de que el `.SEG` de tcpMDT no se lee | RF-16 |
| `Cad/SegmentProbe.cs` | Sonda `ITPRUEBASEG` | Criterio 4 |

## Decisiones de diseño (con la alternativa descartada)
- **Referencias relativas, no copias (D-2):** se editan los componentes por separado, como en la 020. Alternativa descartada: incrustarlos, que obligaría a reescribir el segmento en cada edición.
- **Sección tipo con `.ITSEC` propio:** permite una sección por segmento. Alternativa descartada: seguir con la asignación única de `config.xml` (007 D-D), que no distingue segmentos; esa ruta se conserva para el uso sin segmento.
- **Verificar = generar/comprobar transversales** como en tcpMDT [§39] y devolver un estado de tres valores; los mensajes son propios (sin oráculo; en tcpMDT solo se vio el estado y el aviso del informe).
- **Extraer corta el acuerdo y recalcula** el vértice del límite (hueco 4); el segmento extraído **no guarda rutas absolutas** (en tcpMDT sí, §38).
- **Obsoleto = ausente o más nuevo** que la fecha guardada: aviso, recarga a petición.
- **Sin lectura de `.SEG`/`.SCC`** y sin migración (hueco 11).

## Riesgos
1. **Regla de los 533 vértices sin deducir** (medio): T0 la deduce de la polilínea de Solera (intervalo por recta y curva, más puntos singulares); si no basta, el criterio 2 se limita a longitud, extremos y pendientes y se avisa.
2. **Polilínea 3D→segmento y segmento desde puntos sin observar** (medio): se parte de reglas propias; si Samuel quiere oráculo, se observa en tcpMDT antes de T5.
3. **Recalcular el acuerdo cortado** (medio): fórmula del acuerdo parabólico de `RasFile`; se prueba con la propiedad «extraer y unir = original a 1 mm».
4. **Adaptar `ITSEC*` e `ITPERLON/ITPERTRANS`** (bajo-medio): se añade el segmento como alternativa sin cambiar el flujo con ficheros sueltos; pruebas de regresión con los comandos existentes.
5. **Dependencias:** de 006, 007, 020, 028, 016 y 029a (todas hechas en `desarrollo_samuel`).

## Estrategia de pruebas
| Prueba (`CoreTests`) | Oráculo | RF |
|---|---|---|
| Guardar y leer `.ITSEG` (ida y vuelta, rutas relativas, carpeta movida) | Casos construidos | RF-2 |
| «Automático» con Solera | Ficheros de `_pruebas\seg032\Ejemplo11` | RF-3 |
| Informe de Solera por rango | Valores de `.EJE`/`.RAS`/`.PER`; formato 009 | RF-4 |
| Verificación: sin rasante, PK fuera de rango, componente ausente, obsoleto | Defectos introducidos en casos sintéticos | RF-5 |
| Extraer 100-200 y unir con el resto = original (1 mm); cotas iguales en cada PK | Propiedad sobre Solera | RF-6 |
| Polilínea de Solera: 533 vértices, 358,331 m, extremos y pendientes | §38 (EJEMPLO/APP) | RF-7 |
| Polilínea → segmento → polilínea (ida y vuelta) | Caso construido | RF-7 |
| Segmento desde puntos sobre un eje recto | Resultado analítico | RF-8 |
| Rendimiento: 5 km, 5 000 transversales cargan y verifican ≤ 2 s | Sintético | RNF-2 |
| Sonda `ITPRUEBASEG` en BricsCAD V25 y un comando con cuadro | Informe `seg_probe.txt` | Criterio 4 |

Las pruebas con oráculo se omiten con aviso si faltan `C:\MDT25_Ejemplos` o `_pruebas` (como en la 007 y la 028).

## Dependencias y cambios de formato
Sin dependencias nuevas. Dos formatos de texto **nuevos y propios**: `.ITSEG` y `.ITSEC` (sin cambios en los de tcpMDT). Configuración: sección opcional nueva `Segmentos` en `config.xml`.

## Orden de trabajo
T0 deducir la regla de vértices de la polilínea (y observar en tcpMDT lo que Samuel quiera) → T1 modelo, `.ITSEC` y `.ITSEG` → T2 «Automático» e informe → T3 verificación → T4 extraer → T5 conversiones y desde puntos → T6 CAD de P1 (`ITSEGDEFINIR/INFORME/VERIFICAR` y adaptación de comandos) → T7 CAD de P2 (extraer, convertir, perfiles, revisar) → T8 interfaz (panel, ayuda, README) → T9 sonda y BricsCAD → T10 validación.
