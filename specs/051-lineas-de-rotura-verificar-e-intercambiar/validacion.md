# Validación 051 — Líneas de Rotura: verificar e intercambiar `.ROT`

**Fecha:** 02/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado»)

## Cómo se ha comprobado
- **Núcleo:** `Rot051Tests` y `Rot051VerifyTests` en `CoreTests` (13 pruebas «Roturas 051»), con los ficheros de §67 (`_pruebas\roturas_051\`). Suite completa: solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
- **CAD (sonda):** `ITPRUEBA051` en BricsCAD V25 con BricsCAD cerrado y `config.xml` restaurado: **59 OK, 0 fallos**. Informe: `_pruebas\roturas_051\sonda\pr051_probe.txt`.
- **Pantalla (BricsCAD V25, 02/12/2026, con Samuel por Escritorio remoto):** las seis órdenes tecleadas de verdad sobre una copia de `base050.dwg` (`_pruebas\roturas_051\pantalla\`), en un dibujo con la vista en 3D.
- Compila para BricsCAD V25 (*Completa*). **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 cuadro de verificar | Cumplido | Cuadro visto en pantalla con vista previa; recuerda capas y casillas entre usos. Sin clase: lo dice (sonda) |
| RF-2 vértice suelto | Cumplido | `w1` (seis) en núcleo y sonda; en pantalla 37 marcas en `SUP-ERROR-VERTICES` sin puntos en el dibujo, y con ellos bajan |
| RF-3 punto en línea | Cumplido | `w1` (el punto 65, 306,602 ; 235,064) en núcleo y sonda |
| RF-4 cruce | Cumplido | Los dos cruces de `w1` (259,876 y 263,328 ; 280) y 5 en la pantalla |
| RF-5 cota distinta (D-2) | Cumplido, **sin oráculo** | tcpMDT no marcó nada; se comprueba contra la definición (sonda: dos vértices; pantalla: 3) |
| RF-6 segmento sin incluir | Cumplido en núcleo y sonda | Cinco segmentos de `w7` con centro y radio ≤ 1 mm; no se ha vuelto a ver en pantalla |
| RF-7 mensajes | Cumplido | Textos de tcpMDT; «No se han encontrado errores»; aviso sin puntos |
| RF-8 crear puntos y limpiar | Cumplido en sonda | Seis puntos del 113 al 118, código `ERROR`; en pantalla solo se usó *Marcar* |
| RF-9 Siguiente error | Cumplido | Vista centrada en la marca con 2 × margen de alto, comprobada en la sonda y **en pantalla** (altura 40 y 20 con margen 10; destino = la marca); pregunta la clase con *Vértices/Cruces/Todos* y recuerda la última |
| RF-10 Margen | Cumplido | Lo recuerda (probado 10 y vuelta a 20) |
| RF-11 Borrar errores | Cumplido | «42 marcas de error borradas (las capas y los puntos creados se quedan)» |
| RF-12 Exportar: cuadro y capas | Cumplido | Cuadro visto; capas por defecto las de roturas; no cambia el dibujo |
| RF-13 TCP | Cumplido | Sale **idéntico a `exp_tcp.ROT`** (`w8`), por capa y como conjunto; en pantalla, el formato con CRLF y líneas en blanco |
| RF-14 aviso de omitidas | Cumplido | «No se han escrito 5 polilíneas porque algún vértice no coincide con ningún punto» (pantalla); `ROT-MIXTA` (1) en la sonda |
| RF-15 ASCII | Cumplido | Igual que `exp_ascii.txt` con la diferencia deliberada de D-4 (Z en la 3D de cota constante) |
| RF-16 mensajes de exportar | Cumplido en parte | «N polilíneas exportadas» y la ruta; la confirmación al sobrescribir es la del selector de ficheros y no se ha ejercido |
| RF-17 importar: cuadro y capas nuevas | Cumplido | 3D, capa y color de la cabecera; pantalla con ASCII (11 polilíneas, 4 capas) y TCP `imp3.ROT` (6 en 6 capas) |
| RF-18 importar TCP | Cumplido | `w10`, cierre de `IMP-I` (D-5), arco partido en rectos en 3D con aviso, `Punto '99999' inexistente en línea 2` |
| RF-19 importar ASCII | Cumplido | `w11`: 3D, 2D, arco como arco, cerradas, PorCapa |
| RF-20 Borrar capas | Cumplido | En pantalla: «Se van a borrar 13 polilíneas de ROT-LINEAS, ROT-ARCO, ROT-CERRADA, ROT-MIXTA… ¿Continuar?» (por defecto *No*); en ASCII; capa bloqueada saltada (sonda) |
| RF-21 menú, cinta, ayuda | Cumplido | 270 hechas / 59 en parte / 266 pendientes; cinta 242 botones; `ITAYUDA` y README |
| RNF-1 núcleo sin CAD | Cumplido | Todo en `IMTerra.Core` con pruebas |
| RNF-2 un solo `U` | Cumplido | En pantalla, `U` tras importar quitó polilíneas y capas nuevas de una vez («Undo: [ITROTIMPORTAR]») y `REDO` las devolvió |
| RNF-3 sin cambiar lo anterior | Cumplido | `ITSUPCREAR`, `ITELEVSUP` y la 050 sin tocar; suite igual que antes |
| RNF-4 rendimiento | Cumplido | 20 000 tramos en 0,15 s |

## Criterios de finalización
1 a 5: cumplidos en `CoreTests` y repetidos en la sonda con los mismos oráculos. 6: cumplido en la sonda y en pantalla. 7: sonda en verde y pasada en pantalla de las seis órdenes.

## Incidencias de la pasada en pantalla (corregidas)
- **Vista de *Siguiente error*:** la primera versión calculaba el centro con la matriz de pantalla; con una vista no en planta salía fuera. Ahora la marca pasa a ser el destino de la vista y su centro. Visto en pantalla con una vista 3D.
- **Notas de las vistas previas** de exportar e importar se cortaban en el panel: acortadas.
- **Avisos duplicados:** *Siguiente error* repetía las opciones entre corchetes (BricsCAD ya las añade); quitadas del mensaje. *Margen* no enseñaba el valor actual: ahora va delante, `<20>`.

## Lo que no queda verificado
- **Las dos últimas correcciones de avisos** (opciones de *Siguiente error* y valor por defecto de *Margen*) están compiladas y la sonda sigue en verde, pero **no se han vuelto a ver en pantalla**.
- **D-2 (cotas):** sin oráculo en tcpMDT; es la definición de la spec.
- *Puntos en línea* tras crear puntos: tcpMDT dio 0; aquí el punto sigue sobre el tramo y se marca (definición de la spec).
- Los arcos al importar con tcpMDT en 2D no se observaron; el criterio es D-6.
- **Codificación** de los ficheros con caracteres no ASCII: no se ha comparado con tcpMDT (Latin-1 como el resto).
- **Modo *Crear puntos*, *Superficie* y la confirmación de sobrescribir** solo están probados por la sonda o no se han ejercido en pantalla.
- **AutoCAD:** no se puede compilar aquí; las fuentes compartidas llevan nombres de AutoCAD y la ruta *Completa* de BricsCAD las genera sin errores.
- Se probó con un dibujo cuya vista estaba en 3D; en una vista en planta el cálculo es el mismo (destino = marca), pero no se ha mirado.
