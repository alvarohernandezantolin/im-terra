# Validación — Spec 047: Movimientos de tierras, Talud entre Superficies y Relleno a Cota

**Fecha:** 30/11/2026 · **Spec:** [`spec_047.md`](spec.md) · **Rama:** `desarrollo_samuel`
**Veredicto: cumplida con reservas.** Los **cinco criterios de finalización** se cumplen (el primero, con una cifra de la spec corregida).

## Pruebas ejecutadas
- `CoreTests`: **502 correctas** y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`). Cinco pruebas nuevas de la 047, dos con salidas de tcpMDT.
- BricsCAD V25, `ITPRUEBA047` (informe `pr047_probe.txt`), sobre la versión final instalada: **20 comprobaciones correctas, ninguna fallida**.
- **En pantalla**, las dos órdenes con sus cuadros: `ITTALUDSUP` (cuadro, selector de la superficie límite, polilínea designada con un clic, hacia el interior: desmonte 13 704,0 m³ y dos polilíneas en `SUP-CONTACTOS`) e `ITRELLENOCOTA` (cuadro, punto señalado, con 107 «Se puede rellenar hasta 104.500» y vuelve a pedir la cota; con 102, 1 051,9 m³, 1 155,6 m² y la orilla dibujada).
- **tcpMDT 25** abre los `.SUP` creados en pantalla, y su ventana *Detalles de la Superficie* da las mismas cifras que para las superficies que creó él:

| Superficie | Triángulos / vértices | Perímetro 2D / 3D | Área en planta / real | Cotas |
|---|---|---|---|---|
| `hoyo_REL_2.SUP` (IM-Terra) | 82 / 54 | 240,000 / 243,457 | 3 600,000 / 3 691,741 | 102 a 109 |
| `hoyo2.SUP` (tcpMDT) | 82 / 54 | 240,000 / 243,457 | 3 600,000 / 3 691,741 | 102 a 109 |
| `terreno_TAL_4.SUP` (IM-Terra) | 390 / 216 | 400,000 / 400,679 | 10 000,000 / 10 966,369 | 110,039 a 130,000 |
| `terreno2.SUP` (tcpMDT) | 266 / 154 | 400,000 / 400,679 | 10 000,000 / 10 966,369 | 110,039 a 130,000 |

- Compilan BricsCAD **Completa** y **Mínima**.

## Criterios de finalización
| Criterio | Resultado |
|---|---|
| 1. Relleno de `hoyo.SUP` | **Cumplido** con la cifra corregida: 18 vértices; área **1 155,556 m²** (10400/9; la spec decía 1 155,566, calculada con los vértices redondeados de tcpMDT); 1 051,852 m³ exactos; 1 046,100 m³ por mallas (0,09 % de 1 047,000); superficie igual a `hoyo2.SUP` (0,0000 m en 10 000 puntos). Con 107 dice que se puede rellenar hasta 104,500; con 99, la cota mínima |
| 2. Talud interior | **Cumplido**: 0,0000 m frente a `terreno2.SUP`; desmonte por mallas 13 703,971 m³, la cifra de tcpMDT |
| 3. Talud que cruza | **Cumplido**: 0,0000 m frente a `terreno4.SUP`; desmonte 598,078 y terraplén 546,800 m³ (tcpMDT 546,840; 0,007 %) |
| 4. Talud exterior | **Cumplido**: 0,0000 m frente a `terreno3.SUP` dentro del terreno; no se sale de él y dentro de la polilínea no cambia. Solo el talud: 15 835 m³ exactos (15 773 por mallas) en 1 945 m². Total: 108 298 m³ exactos (108 277 por mallas) |
| 5. BricsCAD y tcpMDT | **Cumplido** (arriba) |

## RF por RF
| RF | Cómo se comprobó |
|---|---|
| RF-1 | Sonda (límite de fichero y del conjunto) y pantalla (fichero pedido al no indicarlo). Taludes por lado, solo en el núcleo. Reserva 3 |
| RF-2, RF-3 | `terreno2`, `terreno4` y casos de volumen conocido |
| RF-4 | Núcleo y `terreno2` |
| RF-5 | `terreno3`: nada fuera del terreno y nada cambia dentro. Reserva 2 |
| RF-6 | Núcleo (pirámide cuyos taludes se encuentran; límite que no cubre; talud que llega al borde; polilínea que se cruza) y sonda (límite que no cubre). Reserva 2 |
| RF-7 | Sonda y pantalla |
| RF-8 | `hoyo2` y casos del núcleo. Las islas, solo en el núcleo. Reserva 3 |
| RF-9 | Núcleo, sonda y pantalla |
| RF-10 | Sonda y pantalla |
| RF-11 | Sonda (`.SUP` nuevo, el de partida no cambia, conjunto como «Proyecto», contornos, dos cifras en el exterior) y pantalla |
| RF-12 | Cuadros en pantalla, vistas previas al tamaño del cuadro, pruebas del menú y de la cinta, `ITAYUDA` (sonda) y README. Reserva 3 |
| RNF-1 | Geometría en el núcleo; sin dependencias ni cambios de formato. La configuración gana las opciones de los dos cuadros |
| RNF-2 | 100 vértices sobre dos superficies de 100 352 triángulos: **3,1 s** hacia el interior y **8,4 s** hacia el exterior, en este equipo. Reserva 4 |

Menú: **246 entradas hechas, 62 en parte, 7 del CAD, 37 que no aplican y 287 pendientes** (639). En *Superficies* quedan 4 de 40. Cinta: 216 botones.

## Fallos encontrados y corregidos al probar
1. Al unir la zona nueva con el terreno salían triángulos sin superficie y la malla no era válida. La unión suelda y reparte ahora los vértices de los dos lados igual que la superficie de los taludes.
2. Un error en el índice por casillas (claves repetidas con coordenadas negativas) hacía rechazar **22 de 40** contornos irregulares hacia el interior. Corregido: se calculan los 60 de la prueba.
3. En los cuadros, las dos opciones de *Sentido* y varias frases de las vistas previas salían cortadas; un rótulo pisaba a otro y quedaba media vista previa vacía.
4. El aviso decía «Dibujadas 1 polilíneas».

## Reservas
1. **Escalones en contornos irregulares.** El techo de taludes con inglete de la 043 no es continuo en algunas esquinas. En **21 de 60** contornos al azar sobre superficies onduladas hay un escalón (mediana 0,115 m, máximo 0,399 m), que se resuelve con una cara inclinada; la orden avisa con la altura. En los tres casos comparados con tcpMDT no aparece. No se ha comparado con tcpMDT qué hace él en esos contornos.
2. **Exterior estricto:** si en cualquier punto el talud llega al borde del terreno sin alcanzar la límite, no se crea nada, aunque falte muy poco.
3. **No recorrido en pantalla:** hacia el exterior, límite elegida del conjunto, taludes por lado, varias polilíneas a la vez, relleno con islas, los dos botones de la cinta y las dos entradas del menú (el exterior y la límite del conjunto sí pasan por la sonda).
4. **Rendimiento:** el exterior tarda 8,4 s de los 10 admitidos; en un equipo más lento puede pasarse. La prueba automática solo falla a partir de 20 s, para no dar falsos fallos.
5. **Sin observar en tcpMDT:** una límite que los taludes no alcancen, una isla dentro del relleno y el exterior con la límite por encima. Cuando los dos techos se contradicen (terreno más empinado que los taludes bajo el contorno) se toma la media y se avisa; ese caso **no tiene una prueba propia**.
6. Los 13 817,383 m³ de tcpMDT en el talud exterior no se reproducen: solo cuentan las celdas de 1 m enteras dentro del contorno.
7. **AutoCAD** no está instalado: sin probar.
