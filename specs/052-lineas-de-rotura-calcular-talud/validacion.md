# Validación 052 — Líneas de Rotura: Calcular Talud

**Fecha:** 02/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado» y las diferencias declaradas)

## Cómo se ha comprobado
- **Núcleo:** 9 pruebas «Talud 052» en `CoreTests` con los volcados de tcpMDT `t1` a `t8` (`_pruebas\talud_052\`, §68). Suite completa: 547 OK y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); la batería de la 047 sigue en verde tras el cambio de `EarthContact`.
- **CAD (sonda):** `ITPRUEBA052` en BricsCAD V25 con BricsCAD cerrado y `config.xml` restaurado: **todo correcto** (informe `_pruebas\talud_052\sonda\pr052_probe.txt`).
- **Pantalla (BricsCAD V25, 02/12/2026, con Samuel por Escritorio remoto):** `ITROTTALUD` tecleada de verdad sobre una copia de `Explanada1.dwg` (`_pruebas\talud_052\pantalla\`): abierta hacia un lado, *Ambos* y cerrada hacia fuera; un solo `U`; selección de un clic y cota con tres decimales tras corregirlos.
- Compila para BricsCAD V25 (*Completa*). **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 techo de la abierta | Cumplido | Los vértices de contacto de `t2`, `t3`, `t4` y `t5` (un lado, solo ascendente, *Ambos*, talud por tramo) caen en nuestro techo a ≤ 0,01 m; tapones en los extremos |
| RF-2 contacto | Cumplido | Cada vértice de tcpMDT tiene uno nuestro a ≤ 0,01 m (`t1` a `t5`, `t8`); cadenas continuas (D-2): en la abierta se dibuja el tramo ascendente que tcpMDT no dibuja; cerrada fuera 1 anillo de 81 vértices (tcpMDT 83 en dos polilíneas con 2 puntos comunes), dentro 67 |
| RF-3 líneas de rotura | Cumplido con diferencias | `t1`: 79, todas iguales (también las del vértice de la esquina); `t8`: las 63 de tcpMDT más 2 nuestras (kinks del contacto sobre dos ingletes); abiertas: todas las de tcpMDT más alguna del abanico del tapón |
| RF-4 peines | Cumplido | `t1`: 298 + 329 (tcpMDT 299 + 331), dentro ±6 %; el largo llega al contacto y el corto mide 1/3; con un talud desactivado no se dibuja nada de ese lado (D-3); posición del primer trazo a media separación (D-6, no la de tcpMDT) |
| RF-5 redondeo | Cumplido con reservas | Cono centrado en el vértice (también en los extremos); los puntos de `t6` están en nuestro contacto a ≤ 0,05 m; el cono de 5° se aparta ≈ 0,1 % de r/talud (0,13 m a 200 m en `t7`); el nº de vértices no se compara |
| RF-6 sin contacto | Cumplido | «No hay taludes que calcular» y nada dibujado (`t7`, polilínea fuera de la superficie, casos límite); **D-5** (cortar en el borde y avisar): si el talud no alcanza el terreno dentro de la superficie no se dibuja contacto |
| RF-7 orden y cuadro | Cumplido | `ITROTTALUD`: polilínea de un clic, «Seleccione punto exterior (dirección de los taludes) [Ambos]», cotas del terreno bajo la polilínea en la línea de comandos, cuadro con vista previa que recuerda lo último |
| RF-8 dibujo | Cumplido | `SUP-CONTACTOS` (6), `SUP-TALUDES` (5), `SUP-TALUD-PEINES` (7, peines 1 y 4); no cambia la capa actual ni la superficie; **un solo `U`** lo deshace todo (pantalla: «Undo: [ITROTTALUD]») |
| RF-9 menú, cinta, ayuda | Cumplido | Menú 271 / 59 / 265, *Líneas Rotura* sin pendientes; cinta 243 (panel 18); `ITAYUDA` y README |
| RNF-1 núcleo sin CAD | Cumplido | `OpenSlopeRoof`, `SlopeContact`, `SlopeCombs`, `SlopeCorners` en `IMTerra.Core` |
| RNF-2 rendimiento | Cumplido | 100 vértices sobre ~100 000 triángulos en menos de 0,1 s |
| RNF-3 sin cambiar lo anterior | Cumplido | `EarthContact.Collect` pasa por `CollectFacets` sin cambio de resultado (047 en verde) |

## Criterios de finalización
1. Cerrada fuera (`t1`): los 83 vértices a ≤ 0,01 m, 79 líneas iguales, peines ±3 %. **Cumplido** (con el anillo continuo de 81).
2. Cerrada dentro (`t8`): 67 vértices; 63 líneas de tcpMDT + 2 nuestras. **Cumplido con la diferencia declarada.**
3. Abiertas (`t2`, `t3`, `t4`): vértices de tcpMDT, el tramo que tcpMDT no dibuja, líneas de tcpMDT presentes. **Cumplido** (algunas líneas más en el abanico).
4. Talud por tramo (`t5`): *d = 1,000·Δz*. **Cumplido** (y en pantalla y sonda el punto 376 212,945 / 4 085 613,016 / 583,649).
5. Redondeo y cota variable (`t6`, `t7`): **cumplido con la tolerancia del cono** (0,05 m; 0,2 m a 200 m).
6. Propiedades: contacto a la cota del terreno, superficie sin cambios. **Cumplido.**
7. BricsCAD V25: sonda y pasada en pantalla. **Cumplido.**

## Incidencias de la pasada en pantalla (corregidas)
- La polilínea se pedía con una selección (había que pulsar Intro): ahora es **un clic**, como tcpMDT.
- La **cota de partida** se veía con dos decimales (579,43): ahora con tres.
- La vista previa dejaba el contacto pegado a la polilínea: se rehízo con un terreno de muestra más inclinado.

## Lo que no queda verificado
- La selección de un clic y los tres decimales se vieron en pantalla; la vista previa nueva, solo en la sonda (imagen).
- **Taludes por tramo del descendente** e *Intervalo* de tramos de tcpMDT no se observaron; nuestro texto por tramo («2=1/1.5») es propio y la numeración de tramos de tcpMDT no se dedujo.
- **Polilíneas cóncavas o con arcos**: sin oráculo (criterio de la 047; arcos en tramos rectos).
- **Posición de los peines**: no se dedujo la de tcpMDT (D-6).
- **AutoCAD**: no se puede compilar aquí.
