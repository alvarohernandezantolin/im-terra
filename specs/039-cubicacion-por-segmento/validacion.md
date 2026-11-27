# Validación — Spec 039: Cubicación por segmento (Listado de Cubicación y Listado de Volúmenes)

**Fecha:** 27/11/2026 · **Spec:** [`spec_039.md`](spec_039.md) (Aprobada 27/11/2026) · **Plan:** [`plan_039.md`](plan_039.md) (aprobado 27/11/2026) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** Los cinco listados de tcpMDT 25 se reproducen con Ejemplo10, **desde los 115 perfiles reales de su sección** (volcado de la 038), no desde el solver de IM-Terra (D-5 de la 038: la sección real tiene taludes asignados por tramos que el modelo uniforme no puede reproducir).

## Resultados de las pruebas
- `CoreTests`: **434 correctas y solo los 5 fallos conocidos** (faltan ejemplos de MDT 7.5, `Ejemplo04\topografico.SUP`); 5 pruebas nuevas «Cubicación: … (spec 039)» en `tests/CoreTests/CubicationTests.cs`.
- BricsCAD V25 (Completa y Mínima): 0 errores. Sonda `ITPRUEBACUBICA` (`cubica_probe_039.txt`): **13 comprobaciones, todas correctas** (la primera ejecución tuvo una comprobación mal planteada en la propia sonda —un solo PK, que con intervalo y PK final nunca se da—, retirada y repetida). AutoCAD no está instalado: no compilado contra sus DLL.
- Rendimiento (RNF-2): 10 000 tramos de un segmento sintético en el tiempo de la 038 (< 0,1 s).

## Oráculos de tcpMDT 25 (Ejemplo10, `_pruebas\cubica_039`)
| Listado | Resultado |
|---|---|
| Normal, áreas medias | Superficies ≤ 0,002 m²; volúmenes acumulados de los 116 PK ≤ 0,083 m³; totales 27 624,560 / 2 089,823 frente a 27 624,477 / 2 089,823 |
| Normal, prismatoide | Igual; totales 27 573,561 / 2 062,362 frente a 27 573,478 / 2 062,363 |
| Acumulado | El texto coincide línea a línea (mismas palabras y números a 0,2) con el exportado |
| Por lados | Áreas izquierda y derecha ≤ 0,002 m²; izquierda + derecha = total; texto igual línea a línea |
| Listado de Volúmenes | 115 tramos de terraplén y desmonte ≤ 0,007 m³; total desmonte 27 624,560 frente a 27 624,477; texto igual línea a línea |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Superficies por PK con factores y superficie mínima | `AreaMeasure` de la 038 reutilizado; las superficies del listado coinciden con las del Listado de Áreas — correcto |
| RF-2 | Volumen por áreas medias y prismatoide, acumulado con volúmenes de partida | Los 116 PK de Ejemplo10 en los dos métodos (0,083 m³); casos analíticos (PK 5: 139,925 y 139,855; superficie 0: L/3·S y L·S/2); volúmenes de partida solo al total — correcto |
| RF-3 | Listado normal y acumulado, con pie de totales | Textos iguales línea a línea a los de tcpMDT — correcto |
| RF-4 | Por lados | Áreas por lados frente a tcpMDT (la superficie mínima se aplica **antes** de partir en el eje, T-3: confirmado por el oráculo); suma = total — correcto |
| RF-5 | Listado de Volúmenes | Tramos y totales de Ejemplo10; tierra vegetal, vegetal bajo desmonte y terraplén, desbroce y cajeo = 0 con perfiles de resultado analítico — correcto, **sin oráculo** (D-4) |
| RF-6 | Segmento, PK, avisos | `CubicationSegment` con eje y rasante reales de Ejemplo10; recorte por PK, volumen de partida, errores (sin `.TRA`, sin rasante, sin sección, rango invertido) — correcto |
| RF-7 | Salidas | Texto, CSV y `ListingTable` de las cinco variantes — correcto |
| RF-8 | `ITSEGCUBICAR`, `ITSEGVOLUMENES` | Compilan; la sonda ejecuta las rutinas de ambos con normal, acumulado, por lados, prismatoides, volúmenes de partida, intervalo y errores; la entrega del listado va por `ListingCommands.Deliver` |
| RF-9 | Panel, ayuda, README, sonda | `MenuTests`: panel «Segmentos» de 27 botones y 185 en total; `ITAYUDA`, README y sonda |

## Reglas deducidas de tcpMDT (`Funciones_probadas.md` §54)
Las superficies del Listado de Cubicación son las del Listado de Áreas con los factores ya aplicados; los volúmenes se acumulan por áreas medias o prismatoide (el total del prismatoide se calcula con las superficies totales, no sumando los lados); «Acumulado» añade la fila de tramo; «por lados» parte la sección en el eje; el Listado de Volúmenes da el volumen del tramo que acaba en cada PK; los factores 1,1 y 0,9 son los valores por defecto del cuadro de cubicación de esta instalación.

## Reservas
1. **El solver no reproduce el oráculo** (igual que la 038): las pruebas contra tcpMDT usan los perfiles del volcado; sobre `.ITSEG` se probó con eje y rasante reales y una sección construida, sin oráculo numérico.
2. **Último PK:** el volcado no trae el perfil del PK 507,067; sus superficies se tomaron del listado de tcpMDT por lados para comparar los totales.
3. **Sin oráculo:** tierra vegetal, Veg.Des, Veg.Ter y superficie de desbroce (regla propia por el manual, D-4), volúmenes de partida (se suman al total y no a los lados) y factores distintos de los de fábrica.
4. **Fuera de alcance (D-1):** corrección por curvatura, cuneta de salvaguarda, Dibujar, Presupuestos, Consumos, cajeo (columna a 0) y varios segmentos a la vez.
5. **Por lados con prismatoide:** sin oráculo (solo se observó con áreas medias); el total usa las superficies totales.
6. **Los cuadros** de los dos comandos y la entrega del listado en ventana o tabla no se recorrieron a mano con clics; se ejecutaron sus rutinas.
7. **AutoCAD:** no probado.
