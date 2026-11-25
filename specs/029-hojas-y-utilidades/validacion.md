# Validación de la spec 029

# Validación — Spec 029a: Hojas (esquema, numeración, presentaciones, partir y guardar)

**Fecha:** 23/11/2026 · **Spec:** [`spec_029.md`](spec_029.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `9cbe5bc`, `2e417ed`, `a7fcc55`, `d7cf43b`, `dc77fd0`, `f552d2b`, `4a66fc5`, `fff8e53` y `5530c64`)
**Veredicto: spec cumplida con reservas.** El núcleo reproduce lo que tcpMDT 25 hace con el dibujo de prueba del §36 (matriz, estimación, numeración en los tres sentidos y los tramos del partido) y la sonda `ITPRUEBAHOJAS` pasa 33 comprobaciones en BricsCAD V25. Las reservas son de alcance: los cuadros de cinco de los seis comandos no se abrieron a mano, no hay prueba en AutoCAD, y los esquemas dibujados por tcpMDT no se reconocen.

## Resultados de las pruebas
- `CoreTests`: pruebas nuevas `Hojas:` (matriz y numeración, asignación y partido, nombres y rendimiento) **OK**; mismos **11 fallos previos** (faltan los ejemplos de MDT 7.5), ninguno nuevo.
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- BricsCAD V25.2: **`ITPRUEBAHOJAS` con 33 comprobaciones correctas** y 4 vistas previas dibujadas a PNG. El cuadro de `ITHOJAS` se abrió a mano: formato, escala, sentido, capa y zona, con la vista previa de la matriz.
- Rendimiento (RNF-2): 500 hojas y 50 000 segmentos en < 2 s en el núcleo.

## Oráculos (criterios 1 y 2)
| Observado en tcpMDT 25 (§36) | Resultado |
|---|---|
| Ventana 0,0–5000,5000, DIN-A0, escala 1000, redondeo 100: «24 hojas (6 × 4)» | idéntico (estimación por redondeo al entero más próximo) |
| Esquinas de las 10 hojas y texto en `(x0 + 0,4·ancho, y0 + 0,4·alto)`, altura = alt. texto × escala / 1000 | idéntico |
| Numeración `h01…h10`, `hk01…hk10`, `m01…m10` (tres sentidos) | idéntica |
| Línea diagonal en 7 tramos y casi vertical en 6 (coordenadas de los cortes) | ≤ 1 mm |
| Polilínea con arco cortada en x = 1188, y = 355,0926, dos trozos de 3 vértices | idéntico |
| Hoja rozada que tcpMDT omitió ((0,840), 185 u de línea) | **diferencia consciente** (D-C): IM-Terra la incluye |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Matriz: dimensión efectiva, origen redondeado, estimación | `TestSheetGrid` (oráculo §36, ventana invertida, origen redondeado hacia abajo, una hoja, error con anchura nula) OK |
| RF-2 | Numeración en tres sentidos y etiqueta de ≥ 2 cifras | `TestSheetGrid` OK; sonda: renumerar «Sup izq → abajo» y «Inf izq → arriba» OK |
| RF-3 | Hojas con alguna parte de alguna entidad (criterio exacto) | `TestSheetSplit` (diagonal toca 7 hojas, incluye la rozada) y sonda (12 hojas: las 10 de tcpMDT más 2 que el criterio exacto añade) OK |
| RF-4 | Partido de líneas, polilíneas (con bulge), arcos y círculos | `TestSheetSplit`; sonda: 2 líneas → 13 tramos, polilínea, arco (2) y círculo (2 arcos), longitud conservada, idempotente OK |
| RF-5 | `ITHOJAS`: cuadro, vista previa, marcos y textos con XDATA propio, ventana o entidades, aviso de esquema existente | Sonda (marco cerrado de 4 vértices en la capa, texto y altura, errores) y cuadro abierto a mano OK; **zona por entidades y la pregunta «¿Quiere borrar…?» no probadas en vivo** |
| RF-6 | `ITHOJASNUM` y `ITHOJASBORRAR` | Sonda OK (borrar con renumeración; una entidad que no es hoja da error) |
| RF-7 | `ITHOJASPRES`: nombre, papel, ventana a escala y cajetín opcional | Sonda: 12 de 12, papel `ISO_A0_(1189 × 841)`, ventana centrada y a escala 1, cajetín con `HOJA`, `NHOJAS`, `ESCALAS`, `DESIGNACION`, intervalo, sin actualizar y margen que reduce la escala OK |
| RF-8 | `ITHOJASPARTIR` y `ITHOJASGUARDAR` | Sonda: 12 `.dwg` `shm01…`, se abre uno con su contenido, desaparecen marcos y entidades, quedan los textos, sin esquema da error OK; **sobrescribir/no sobrescribir no probado en vivo** |
| RF-9 | Panel «Hojas» (124 botones), `ITAYUDA`, README, `config.xml` | `MenuTests` OK, README y `ITAYUDA` actualizados; **la sección `Hojas` de `config.xml` no se comprobó en vivo; un solo `U` por comando no se comprobó** |
| RF-10 | Mensajes claros | Sonda: esquema existente, ventana sin dimensión, prefijo con «:», sin hojas dibujadas, entidad que no es hoja OK |

## Hallazgos y reservas
- **No hay prueba en AutoCAD** (no instalado); en BricsCAD se vieron diferencias de API (ventana de papel n.º 1, `eNullObjectId` sin dispositivo de trazado, `RemoveVertexAt`) que están aisladas y comprobadas; en AutoCAD pueden ser distintas.
- **Esquemas de tcpMDT:** los marcos llevan XDATA propio (`INGEMISUR_TCP`/`HOJA`), así que un esquema dibujado por tcpMDT no se reconoce; se podría leer su XDATA `MDT` más adelante.
- **Ventana de la presentación:** a escala del esquema sin margen (como D-D). Si el marco no cabe, la escala se reduce y se avisa; con un papel demasiado pequeño se usa el mayor del CAD (en ese caso puede salir sin girar: «No se pudo girar el papel»).
- **Anchos de polilínea:** al partir se conservan el ancho constante, pero se pierden los anchos variables por vértice.
- **No hecho en vivo:** los cuadros de `ITHOJASNUM`, `ITHOJASBORRAR`, `ITHOJASPRES`, `ITHOJASPARTIR` e `ITHOJASGUARDAR`; la selección por entidades; el recuento de `U`.
- **Fuera de alcance (spec):** `MDT25_HOJAS_ANADE` y `MDT25_HOJAS_MUEVE`; editor de formatos; partir bloques, hatch y splines (van a la hoja de su centro).
- **Prueba en vivo:** BricsCAD se cerró y relanzó cuatro veces (autorizado por Samuel); `config.xml` restaurado y BricsCAD relanzado sin variables de prueba. Las primeras ejecuciones de la sonda fallaron por defectos propios (ventana de presentación, papel, partir polilíneas), ya corregidos.


---

# Validación — Spec 029b: Utilidades de dibujo de uso diario

**Fecha:** 23/11/2026 · **Spec:** [`spec_029b.md`](spec_029b.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `17c8c9e`, `10aca9a`, `8dbaa3d`, `1e0d64c`, `8c86271` y el de la sonda)
**Veredicto: spec cumplida con reservas.** El núcleo reproduce los oráculos de tcpMDT 25 (cotas, longitudes y el `.CAP` byte a byte) y la sonda `ITPRUEBAUTIL` pasa 28 comprobaciones en BricsCAD V25 a la primera. Las reservas son de alcance: no hay prueba en AutoCAD, los cuadros de los cinco comandos no se abrieron a mano y la pendiente sigue el diseño acordado con Samuel porque tcpMDT no se pudo reproducir limpio.

## Resultados de las pruebas
- `CoreTests`: pruebas nuevas `Utilidades:` (elevación, longitudes y pendiente, `.CAP`, rótulo de pendiente y rendimiento) **OK**; mismos **11 fallos previos** (faltan los ejemplos de MDT 7.5). Los oráculos de `u029.SUP` y `u029.CAP` se ejecutan (no se omiten).
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- BricsCAD V25.2: **`ITPRUEBAUTIL` con 28 comprobaciones correctas** y 4 vistas previas dibujadas a PNG (revisadas a ojo: elevación, pendiente).
- Rendimiento (RNF-2): 100 000 vértices sobre una superficie de 50 000 puntos en ~55 ms.

## Oráculos (criterio 1)
| Observado en tcpMDT 25 (§37) | Resultado |
|---|---|
| Cota de `u029.SUP` en (270, 250) = 45,49915 y en (290, 310) = 47,61057 | idéntico (≤ 1 mm) |
| (310, 350) y (320, 290) quedan fuera de la triangulación (cota 0 en tcpMDT) | idéntico (`TryGetZ` falso) |
| Polilínea (260,300,0), (290,310,47,611), (320,290,0): 2D 67,678 y 3D 116,878 | idéntico (≤ 0,5 mm) |
| `.CAP` de `EJE` y `SUP-PRUEBA_PUNTOS` | idéntico byte a byte (CRLF, salto final) |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Cota por vértice y vértices fuera de la superficie | `TestUtilElevation` (plano, arco por bulge, cerrada, vacía, oráculo `u029.SUP`) OK |
| RF-2 | Longitud 2D y 3D con tramos curvos; pendiente | `TestUtilMeasure` (oráculo 67,678 y 116,878, 3-4-5, cuadrado cerrado, semicircunferencia π·r, arco con desnivel, casos límite) OK |
| RF-3 | Listas `.CAP` | `TestUtilLayerList` (texto, leer, repetidos, LF y CRLF, resolver, fichero idéntico a tcpMDT) OK |
| RF-4 | `ITELEVSUP` | Sonda: línea (12 y 16), `LWPOLYLINE` → polilínea 3D con capa y color, tramo con bulge discretizado (22 vértices), vértice fuera conserva su cota (5), arco → polilínea 3D, polilínea 3D solo con «incluir 3D», cambio de color, sin superficie da error y el mensaje cuenta los puntos fuera OK |
| RF-5 | `ITPENDIENTE` | `TestUtilSlopeMark` (signo, texto «-10.0%», texto legible sin giro de 180°, flecha hacia la cota menor, tramo vertical y sin longitud) y sonda (textos en `FLECHAS+`/`FLECHAS-`, una flecha triangular por tramo, capas azul y roja, tramo sin longitud saltado) OK; **aspecto acordado con Samuel (texto + flecha a mitad del tramo)** |
| RF-6 | `ITLONGPOL` | Sonda: `Pol 1⏎Dist 2D:80.000⏎Dist 3D:80.399` en el primer vértice y en la capa de la polilínea (o la elegida), solo 2D sin nombre, sin dibujar, listado con totales y error sin polilíneas OK |
| RF-7 | `ITCAPASAISLAR` y `ITCAPASLIMPIAR` | Sonda: aislar (elegida visible, demás congeladas, `0` no, actual pasa a la primera), guardar y cargar `.CAP`, capa inexistente avisada; limpiar capas bloqueada y congelada y por designación de entidades; sin capas da error OK |
| RF-8 | Panel «Utilidades» (129 botones), `ITAYUDA`, README, `config.xml` | `MenuTests` OK, README y `ITAYUDA` actualizados; **la sección `Utilidades` de `config.xml` no se comprobó en vivo; un solo `U` por comando no se comprobó** |
| RF-9 | Mensajes | Sonda: sin superficie, sin polilíneas, sin tramos, sin capas elegidas, capa inexistente, polilíneas 3D no tocadas, puntos fuera de la superficie OK |

## Hallazgos y reservas
- **Cuadro de capas simplificado:** tcpMDT usa dos listas con `>>`, `>`, `<`, `<<`; IM-Terra usa el editor de casillas existente más cargar y guardar `.CAP` y designar entidades (el resultado es el mismo).
- **Diferencias con tcpMDT a propósito (D-C a D-G):** avisa de los puntos fuera de la superficie (tcpMDT no); el rótulo de longitud va en la capa de la polilínea o en la elegida (tcpMDT, en la capa actual) y es un `MText`; aislar no congela la capa `0`; el rótulo de pendiente es propio (texto con un decimal y flecha triangular) porque el de tcpMDT no se pudo reproducir limpio.
- **Cota fuera de la superficie:** se conserva la previa (como tcpMDT); no se probó si tcpMDT extrapola con superficies con contorno.
- **Polilíneas con ancho variable:** al pasar a 3D se pierden los anchos (la polilínea 3D no los tiene).
- **No hecho en vivo:** los cuadros de los cinco comandos abiertos a mano, la designación por pantalla, el recuento de `U` y AutoCAD.
- **Fuera de alcance (spec):** los demás modos de elevación, «Incorporar cortes con el modelo», elevar textos y bloques, el resto de utilidades de tcpMDT y el listado en impresora, Word o Excel.
- **Prueba en vivo:** BricsCAD se cerró y relanzó dos veces para esta función (autorizado por Samuel); `config.xml` restaurado y BricsCAD relanzado sin variables de prueba.
