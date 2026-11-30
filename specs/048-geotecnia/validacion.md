# Validación — Spec 048: Geotecnia, prospecciones y superficie geotécnica

**Fecha:** 30/11/2026 · **Spec:** [`spec_048.md`](spec.md) · **Rama:** `desarrollo_samuel`
**Veredicto: cumplida con reservas.** Los **cinco criterios de finalización** se cumplen.

## Pruebas ejecutadas
- `CoreTests`: **507 correctas** y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`). Cinco pruebas nuevas de la 048, dos con salidas de tcpMDT.
- BricsCAD V25, `ITPRUEBA048` (informe `pr048_probe.txt`), sobre la versión final instalada: **28 comprobaciones correctas, ninguna fallida**.
- **En pantalla**, las cuatro órdenes: *Crear Prospecciones* lanzada **desde el menú IM-Terra** (propone `UG3`; modo código; Intro: 7 puntos), *Listar* (bajando `UG1`, el listado sale `UG2, UG1, UG3`), *Borrar* (solo `UG3`; pregunta «¿Seguro que quiere borrar las 7 prospecciones de la capa 'UG3'?», No por defecto) y *Superficie geotécnica* (contorno, isla y mínima 1; propone `terreno-UG1.MDE`; 6 916 nodos).
- **tcpMDT 25** abre las mallas de IM-Terra. Cada una puesta como actual antes de pedir *Información de Malla*:

| Malla | Límites X; Y | Cotas | Área en planta / real | Celdas |
|---|---|---|---|---|
| `terreno-UG1.MDE` de **tcpMDT** | 1000–1101; 2000–2101 | 114,900–126,134 | 10 000,000 / 10 050,792 | 10 000 |
| La misma capa, de **IM-Terra** | iguales | 114,900–126,134 | 10 000,000 / 10 050,792 | 10 000 |
| La de pantalla (contorno e isla) | 1000–1101; 2000–2101 | 119,000–127,904 | 6 750,000 / 6 789,968 | 6 750 |

  *Nota:* en la ventana de tcpMDT, elegir otro fichero con «…» cambia el nombre pero **no las cifras**. Una primera comparación hecha así no valía y se repitió.
- Compilan BricsCAD **Completa** y **Mínima**.

## Criterios de finalización
| Criterio | Resultado |
|---|---|
| 1. Mallas sin islas | **Cumplido**: las 5 con las mismas dimensiones, origen, cabecera y nodos sin dato; diferencia máxima 0,000008 m |
| 2. Con islas | **Cumplido**: dentro, igual que tcpMDT; con las dos formas de dibujar la isla IM-Terra da lo mismo; dándole los puntos del último lado, las 3 mallas salen enteras como las de tcpMDT. **Fuera de la isla, con su contorno entero, se aparta de tcpMDT hasta 1,65 m** en el caso de prueba (D-1) |
| 3. Profundidades por modo | **Cumplido**: 0,000000 m frente a los volcados de tcpMDT; la manual sustituye |
| 4. Listado y borrado | **Cumplido** |
| 5. BricsCAD y tcpMDT | **Cumplido** (arriba): el dato sobrevive a copiar el punto, a editarlo con las órdenes de IM-Terra y a guardar y volver a leer el dibujo |

## RF por RF
| RF | Cómo se comprobó |
|---|---|
| RF-1 | Sonda y pantalla. Que el cuadro recuerde el modo, sin comprobar en pantalla |
| RF-2 | Núcleo (frente a tcpMDT), sonda (fichero, código, cota y manual) y pantalla (código). Reserva 4 |
| RF-3 | Núcleo; en el CAD, el caso «sin valor en esa posición» |
| RF-4 | Núcleo y sonda (copiar, editar, guardar y releer) |
| RF-5 | Núcleo, sonda y pantalla (orden de columnas). Reserva 4 |
| RF-6 | Sonda y pantalla |
| RF-7 | Sonda (referencia de fichero y actual) y pantalla. Reserva 4 |
| RF-8, RF-9, RF-10 | 8 mallas de tcpMDT en el núcleo; 4 también en la sonda |
| RF-11 | Contorno: tcpMDT, sonda y pantalla. Ventana: núcleo y sonda. Reserva 4 |
| RF-12 | Núcleo, sonda y pantalla |
| RF-13 | Sonda (informe, conjunto y actual) |
| RF-14 | Cuadros en pantalla y dibujados por la sonda, vistas previas, menú (pruebas y una entrada lanzada), cinta e `ITAYUDA` (sonda) y README. Reserva 4 |
| RNF-1 | Geometría en el núcleo; sin dependencias nuevas |
| RNF-2 | Registro `ITCP_GEOTECNIA` en el diccionario de extensión de cada punto; los datos extendidos del punto no cambian. La configuración gana las opciones de los dos cuadros |
| RNF-3 | 500 sondeos y 1 002 001 nodos: **0,1 s** en este equipo (24 procesadores) |

Menú: **250 entradas hechas, 62 en parte, 7 del CAD, 37 que no aplican y 283 pendientes** (639). En *Superficies* **no queda ninguna pendiente** (38 hechas, 1 en parte y 1 del CAD). Cinta: 220 botones.

## Fallos encontrados y corregidos al probar
1. La vista previa de la superficie casi no distinguía profundidades por el color.
2. La primera opción de *Crear prospecciones* salía cortada.
3. La *Capa de geotecnia* era una casilla de texto en vez de una lista de las capas del dibujo.

## Reservas
1. **Islas distintas de tcpMDT fuera de ellas** (decisión D-1). En la pregunta se dijo «hasta 1 m»: esa era la diferencia entre las dos formas de dibujar la isla en tcpMDT. Entre IM-Terra y tcpMDT llega a **1,65 m** en el caso de prueba (mínima 0, isla de 20 m).
2. Las prospecciones van en **puntos de IM-Terra**: no se usan los puntos propios de tcpMDT ni se leen las que él haya guardado.
3. **Sin observar en tcpMDT:** ventana de actuación, profundidad negativa, varias islas, capa con un solo sondeo y puntos sin cota. Dos sondeos en el mismo sitio se promedian por decisión propia.
4. **No probado en el CAD:** superficie del conjunto (ni la actual para *crear* prospecciones), una malla como referencia, los botones de guardar e insertar del listado, la ventana de actuación señalada con clics, las otras tres entradas del menú y los botones de la cinta.
5. **AutoCAD** no está instalado: sin probar.
