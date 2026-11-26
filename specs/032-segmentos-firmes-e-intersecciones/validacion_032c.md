# Validación — Spec 032c: Unidades de obra (asignación, informe, consumos y emisiones, presupuesto y BC3)

**Fecha:** 26/11/2026 · **Spec:** [`spec_032c.md`](spec_032c.md) (Aprobada 26/11/2026) · **Plan:** [`plan_032c.md`](plan_032c.md) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas grandes.** El núcleo se comprueba con casos construidos y con las bases BC3 y ACV **reales de MDT**; **no hay oráculo de tcpMDT para los informes** (las asignaciones de tcpMDT son binarias y el Paso 0 no consiguió listados con datos, `Funciones_probadas.md` §51). La capa CAD se comprobó en BricsCAD V25 con la sonda `ITPRUEBAUO` (`uo_probe_032c.txt`, 17 comprobaciones correctas).

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos previos (faltan ejemplos de MDT 7.5); 11 pruebas nuevas `Unidades de obra:`.
- BricsCAD V25 (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- Sonda `ITPRUEBAUO`: asignación a una línea y a una polilínea 3D con datos extendidos, los tres informes, BC3 exportado y releído, informe con las capas de un segmento de Ejemplo10, ajustes, cuadro y vistas previas.
- Rendimiento: BC3 de 3,5 MB en menos de 3 s (RF-1); 10 000 filas de informe en menos de 2 s (RNF-3).

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Lector BC3 | `Bc3Small` (capítulos anidados, precios múltiples, registros de varias líneas, desconocidos y errores con línea) y `Bc3Real`: `BPDGC_nov2016.bc3` 2024 conceptos y `202.0020` = «CEMENTO PARA ESTABILIZACIÓN DE SUELOS…», 67,15 t; `BCCA_2017_v1.0.bc3` > 10 000 conceptos |
| RF-2 | Lector de ACV | `AcvSmall` y `AcvReal`: seis factores de `202.0020` y `211.0000` del `acv.csv` de MDT |
| RF-3 | Modelo de asignación | `WorkUnitText`: principal y complementarias, mediciones V/SS/SI/L/U, factores y separadores no válidos |
| RF-4 | Unidades de obra de las capas en el `.ITSEC` | `WorkUnitSectionFile`: ida y vuelta con y sin asignaciones; un `.ITSEC` de la 032b sale idéntico |
| RF-5 | Entidades con datos extendidos | Sonda: `IMTERRA_UO` en línea y polilínea 3D; longitudes 50 y 17 (3D) |
| RF-6 | Medición geométrica de las capas | `WorkUnitMeasures`: superficie superior = ancho × distancia (20,9719 m), inferior con el talud del borde, volumen = `PavementMediciones`; con el segmento de Ejemplo10: Gravacemento 4,818 m² × 507,067 m |
| RF-7 | Informe de unidades de obra | `WorkUnitReport`/`WorkUnitListings`: Total = medición × densidad × dotación; capítulo, descripción y precio de la base; avisos de códigos que no están |
| RF-8 | Consumos y emisiones | Total × cada factor; solo filas con ACV; sonda: CO₂ 134 × 740,816 + 67 × 206,059 |
| RF-9 | Presupuesto y BC3 | Subtotales por capítulo y total; el BC3 exportado se **vuelve a leer** con capítulos, unidades, precios, total y mediciones (`Children`) |
| RF-10 | `ITUOASIGNAR`, `ITUOINFORME`, `ITUOCONSUMOS`, `ITUOPRESUPUESTO` | Compilan; la sonda recorre las rutinas de los cuatro (servicio de asignación e informes con las mismas funciones que los comandos) |
| RF-11 | Unidades de obra por capa en `ITFIRMECAPAS` | `WorkUnitLayersModel`: asignar, quitar, conservar al editar la capa, mover y guardar en el `.ITSEC` |
| RF-12 | Panel, `ITAYUDA`, README | `MenuTests`: panel Segmentos de 16 botones, 174 en total |

## Reservas
1. **Sin oráculo de tcpMDT (D-2):** los informes siguen la definición del manual (Total = medición × densidad × dotación; consumos = Total × factor; presupuesto = precio × medición); no se han contrastado con ningún listado de tcpMDT ni se sabe dónde guarda tcpMDT la asignación a entidades.
2. **BC3 exportado:** solo se comprueba releyéndolo con el lector propio; **no se ha abierto en un programa de presupuestos** (Presto, Arquímedes…). El BC3 es mínimo: raíz, capítulos, unidades y descomposición, sin mediciones detalladas ni pliegos.
3. **Mediciones de las capas:** «superficie superior/inferior» (ancho horizontal × distancia) y «unidad» (una por tramo) son definiciones propias; la longitud de entidades es 3D.
4. **Nombre de «Unidad Obra»** en los informes: el de la capa o la entidad; densidad y dotación por defecto 1.
5. **Alcance:** fuera movimientos de tierras (`.MT`), taludes con unidades de obra, material de solape e IFC.
6. **Los cuadros** (`WorkUnitForm`, buscador, `ITFIRMECAPAS` con el botón) se construyen y se dibujan a PNG en la sonda, pero **no se han recorrido a mano con clics**; los comandos completos no se ejecutaron en BricsCAD (se ejecutaron sus rutinas).
7. **Capítulo de una unidad:** el de primer nivel de la jerarquía `~D` (el más cercano a la raíz); si la unidad cuelga de varios capítulos, el primero.
8. **AutoCAD:** no probado.
