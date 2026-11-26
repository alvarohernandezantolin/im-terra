# Validación — Spec 038: Mediciones de áreas (Listado de Áreas y Mediciones de Plataforma, de Transversales y de Taludes)

**Fecha:** 27/11/2026 · **Spec:** [`spec_038.md`](spec_038.md) (Aprobada 26/11/2026) · **Plan:** [`plan_038.md`](plan_038.md) (aprobado 27/11/2026) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** Los cuatro listados de tcpMDT se reproducen con Ejemplo10 **desde los perfiles reales de su sección** (volcado de 115 perfiles, `Funciones_probadas.md` §53), no desde el solver de IM-Terra (D-5): la sección real de `firme.SEG` tiene taludes asignados por tramos que el modelo uniforme no puede reproducir.

## Resultados de las pruebas
- `CoreTests`: **429 correctas y solo los 5 fallos conocidos** (faltan ejemplos de MDT 7.5, `Ejemplo04\topografico.SUP`); 11 pruebas nuevas «Áreas:» (`tests/CoreTests/AreasTests.cs`).
- BricsCAD V25 (Completa y Mínima): 0 errores. Sonda `ITPRUEBAAREAS` (`areas_probe_038.txt`): **21 comprobaciones, todas correctas**. AutoCAD no está instalado: no compilado contra sus DLL.
- Rendimiento (RNF-2): 10 000 tramos de un segmento sintético (perfiles, solver y terreno interpolado) en 0,05 s.

## Oráculos de tcpMDT 25 (Ejemplo10, `_pruebas\areas_038`)
| Listado | Resultado |
|---|---|
| Áreas (116 PK) | Desmonte ≤ 0,002 m² y terraplén ≤ 0,001 m² en los 115 PK con factores **1,1 y 0,9** y **superficie mínima 0,2** por tramo elemental; ocupación (media de las anchuras en planta × distancia) ≤ 0,001; asiento (media de las bases de terraplén × distancia) ≤ 0,004 |
| Plataforma (planta y alzado) | 114 tramos a 1,5 mm (los PK del listado van redondeados); total 10 634,136; alzado = planta (plataforma plana) |
| Transversales (planta, desarrolladas, longitudes) | Taludes y cunetas por tramo ≤ 0,006; coronación entera (terraplén + desmonte) por tramo ≤ 0,03; totales ≤ 0,35 (tolerancia de PK redondeados); longitud de cuneta en planta 482,067 |
| Taludes (planta y desarrolladas) | Todas las columnas por tramo ≤ 0,006 y totales ≤ 0,35 |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Perfil de proyecto por PK | `ProjectProfile` desde las polilíneas del volcado (anchura 27,581 en el PK 0; estructura de los 115 perfiles) y desde el solver (tramos y niveles) — correcto |
| RF-2 | Sección tipo con cuneta, geología, tierra vegetal y muro | `.ITSEC` con y sin las líneas nuevas (un fichero anterior sale idéntico), errores de formato, `SectionSolver` con cuneta solo en desmonte (cálculo a mano) — correcto |
| RF-3 | Valor de tramo = perfil del PK × distancia, dos filas por PK | `AreasTables`: suma de tramos = acumulado; PK redondeados a 3 decimales — correcto |
| RF-4, RF-5 | Listado de Áreas | Oráculo de 115 PK a 0,003 m² (residuo que se había previsto en el plan **resuelto**: superficie mínima de 0,2 por tramo) — correcto |
| RF-6 | Geología y tierra vegetal | Perfiles construidos de resultado analítico (plano e inclinado, con cruces de espesores); sin geología todo roca — correcto, **sin oráculo** |
| RF-7 | Mediciones de Plataforma | 114 tramos de Ejemplo10; vectores con pendiente (hipotenusa) — correcto |
| RF-8, RF-10 | Mediciones de Transversales | Oráculo en planta, desarrolladas y longitudes (tabla anterior) con la regla del lado sin talud (D-3) refinada: tramo exterior (cara del firme o pared de la cuneta) — correcto |
| RF-9 | Mediciones de Taludes | Oráculo en planta y desarrolladas; reparto por geología con un talud construido — correcto |
| RF-11 | Listados | Texto con la cabecera y el pie de tcpMDT (la primera línea coincide con el exportado en la sonda), CSV y `ListingTable` — correcto |
| RF-12 | `ITAREAS`, `ITMEDPLATAFORMA`, `ITMEDTRANSVERSALES`, `ITMEDTALUDES` | Compilan; la sonda ejecuta las rutinas de los cuatro (planta y alzado, un vector elegido, longitudes con subrasante, errores) y la entrega del listado va por `ListingCommands.Deliver` |
| RF-13 | Cuneta, geología, tierra vegetal y muro en el cuadro de la sección | `SectionBaseOptions` y `SectionText.ApplyExtras`; la sonda comprueba que llegan a la sección y al `.ITSEC` |
| RF-14 | Panel, ayuda, README, sonda | `MenuTests`: panel «Segmentos» de 25 botones y 183 en total; `ITAYUDA`, README y sonda |

## Reglas deducidas de tcpMDT (todas en `Funciones_probadas.md` §53)
Valor de tramo del PK × distancia; coronación = toda la polilínea repartida por **rasante frente a terreno**; áreas = terreno frente a **subrasante** × 1,1/0,9 con **superficie mínima 0,2**; con un lado sin talud, «Transversales» cuenta su **tramo exterior** (cara del firme o pared de la cuneta) y «Taludes» solo la pared de la cuneta; longitud de cuneta en planta = tramos con cuneta en sus dos PK; los 0,9 coinciden con la razón 13,2504/14,724 del volumen de firme de 032b2.

## Reservas
1. **El solver no reproduce el oráculo:** las pruebas contra tcpMDT usan los perfiles del volcado; con una sección uniforme el solver no puede reproducir los taludes asignados por tramos de PK (D-5). Las mediciones sobre `.ITSEG` se probaron con eje y rasante reales y una sección construida, sin oráculo numérico.
2. **Reparto terraplén/desmonte de la coronación** por tramo: hasta 0,72 m² de diferencia en PK con terreno casi paralelo a la rasante (las cotas del volcado van a 4 decimales); la suma de las dos columnas cuadra a 0,014.
3. **Sin oráculo:** geología, tierra vegetal, arcén y mediana, muros (solo dato: altura; en planta 0), alzado con pendiente, capa distinta de la rasante en Transversales.
4. **Factores 1,1 y 0,9:** no se sabe de dónde salen en tcpMDT (configuración de volúmenes o sección tipo); por defecto 1 y 1 en IM-Terra.
5. **PK final:** el volcado no trae el perfil del PK 507,067; su fila del Listado de Áreas se calculó con el perfil del PK 505 (totales de ocupación y asiento a 1,5 m²).
6. **Cuneta:** una sola forma por lado para todo el segmento, solo en desmonte; sin librería de cunetas.
7. **Los cuadros** de los cuatro comandos y la entrega del listado en ventana o tabla no se recorrieron a mano con clics; se ejecutaron sus rutinas.
8. **AutoCAD:** no probado.

## Aviso para 032b2
Los 0,9 aclaran el «VOL.FIRME ≈ 0,9 × suma de capas» que 032b2 dejó como reserva. Corregirlo (factor configurable) queda como tarea aparte.
