# Validación — Spec 046: A partir de Malla, Representar Como, Rellenar Huecos, Caída de Gota y Borrar Superficie

**Fecha:** 30/11/2026 · **Spec:** [`spec_046.md`](spec.md) · **Rama:** `desarrollo_samuel`
**Veredicto: cumplida con reservas.** Los **seis criterios de finalización** se cumplen.

## Pruebas ejecutadas
- `CoreTests`: **497 correctas** y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`). Siete pruebas nuevas de la 046, tres con salidas de tcpMDT.
- BricsCAD V25, `ITPRUEBASUP046` (`sup046_probe.txt`): **todo correcto**. `ITPRUEBAMENUMDT`: 256 órdenes registradas, 215 en el menú, ninguna de las 546 macros lanza una orden desconocida.
- **En pantalla**, las cinco órdenes con sus avisos y cuadros: `ITSUPDEMALLA` (182 celdas y 364 triángulos; con factor 1/2, 728 y 1 456, guardados), `ITSUPCOMO` (1 456 caras 3D y zoom), `ITSUPGOTA` (clic en el dibujo, recorrido, círculo y distancias), `ITSUPHUECOS` (*Buscar*, clic, *Todos*: 61 → 68) e `ITSUPBORRAR` (confirmación con *No* por defecto).
- **tcpMDT 25** abre el `.SUP` que IM-Terra crea desde `m2_sindato.MDE`: 22 triángulos, 23 vértices, 1 100,000 m² en planta, 1 220,717 m² reales y 160,000 m de perímetro; las áreas coinciden con las de la superficie que creó el propio tcpMDT.
- Compilan BricsCAD **Completa** y **Mínima**.

## Criterios de finalización
| Criterio | Resultado |
|---|---|
| 1. Superficies desde mallas | **Cumplido**: las 7 salidas de tcpMDT con los mismos triángulos (≤ 1 mm). En `p5_contorno` tcpMDT guarda además un vértice suelto que no usa ningún triángulo; IM-Terra no |
| 2. Caída de gota | **Cumplido**: los 4 recorridos vértice a vértice; 88,023 / 86,638 m y 31,604 / 31,126 m |
| 3. Rellenar huecos | **Cumplido**: 68 triángulos, mismos vértices y área, muesca intacta y los 61 originales sin cambios. 2 triángulos con otra diagonal (previsto) |
| 4. Representar como | **Cumplido**: 72 caras, 72 sólidos a cota 0, 72 polilíneas cerradas o 1 policara de 49 vértices y 72 caras |
| 5. Borrar superficie | **Cumplido**: quita las 144 entidades marcadas, siguen las dos líneas ajenas, sin superficie actual y el `.SUP` no cambia |
| 6. tcpMDT abre el `.SUP` | **Cumplido** |

## RF por RF
| RF | Cómo se comprobó |
|---|---|
| RF-1 | Pantalla y sonda (`.MDE`). Reserva 1 |
| RF-2, RF-3 | Salidas `m1_*` y `m2b_*` de tcpMDT |
| RF-4 | `p10`, `p25` de tcpMDT; factor en pantalla. La dimensión escrita, solo en el núcleo |
| RF-5 | `p5_contorno`. Reserva 2 |
| RF-6 | Pantalla: recuentos reales al cambiar el factor |
| RF-7 | Pruebas (escribir, releer, editar), sonda y tcpMDT. Además, `topograficoFinal.SUP` de los ejemplos de tcpMDT, que antes no se podía cargar como editable, ahora se carga y va y vuelve sin pérdidas |
| RF-8 | Sonda y pantalla |
| RF-9 a RF-11 | Sonda (cuatro entidades, limpiar y aislar capa) y pantalla (caras y zoom) |
| RF-12, RF-14 | Pruebas y `huecos_relleno.SUP` |
| RF-13, RF-15 | Pantalla y sonda. Reserva 2 |
| RF-16 | Pruebas (marca y polilínea) y sonda (polilínea en `ROT-ISLAS`, *Todos* la respeta). Reserva 2 |
| RF-17, RF-19 | Cuatro recorridos de tcpMDT; pantalla y sonda (fuera y punto plano) |
| RF-18 | Sonda (círculo, grupo, color 4, polilínea plana) y pantalla |
| RF-20 | Triangulación probada en el núcleo. Reserva 1 |
| RF-21, RF-22 | Sonda y pantalla. Reserva 2 |
| RF-23 | Pruebas del menú y `ITPRUEBAMENUMDT`. Reserva 2 |
| RNF-1 | Geometría en el núcleo; sin dependencias ni cambios del formato `.SUP` |
| RNF-2 | Vista previa en los tres cuadros. El aviso a partir de 2 millones de triángulos no se probó con una malla tan grande |

## Fallos encontrados y corregidos al probar en el CAD
1. `ITSUPGOTA` daba error en BricsCAD (`eNotImplementedYet`) por una llamada de refresco que solo admite AutoCAD.
2. `ITSUPHUECOS` no enseñaba *Buscar / Todos*; el primer arreglo hacía que la orden fallara («There is no keyword list with brackets»). Ahora las opciones se declaran como en el resto de órdenes.
3. El texto de la opción de 4 triángulos salía cortado.
4. En el núcleo, un fallo latente al añadir triángulos a una malla ya ampliada.

## Reservas
1. **No probado en el CAD:** mallas `.ASC` y GeoTIFF en `ITSUPDEMALLA`, y una **malla como superficie actual** en `ITSUPGOTA` o `ITSUPCOMO`.
2. **Caminos no recorridos en pantalla:** designar el contorno en `ITSUPDEMALLA`, la confirmación de una isla, «No hay huecos», reabrir el dibujo tras borrar la superficie y los cinco botones de la cinta.
3. **Reglas sin observar en tcpMDT:** la gota ante una arista horizontal o al llegar a un vértice del borde; la polilínea plana al desmarcar *polilínea 3D*; rellenar por coordenada y con islas.
4. **Islas:** el `.SUP` no las conserva; tras reabrirlo solo se reconocen si su polilínea sigue en el dibujo.
5. Lo dibujado de una superficie **antes de esta versión** no lleva marca y *Borrar superficie* no lo quita.
6. **AutoCAD** no está instalado: sin probar.

## Cambio de comportamiento en lo ya hecho (005)
Leer, guardar, editar y hallar el contorno admiten ahora superficies con zonas unidas por un solo vértice. El editor sigue sin permitir **crear** una unión nueva, y movimientos de tierras (043) no cambia. Tres comprobaciones de las pruebas anteriores se ajustaron porque contaban `topograficoFinal.SUP` como no cargable.
