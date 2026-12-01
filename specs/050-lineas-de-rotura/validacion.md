# Validación 050 — Líneas de Rotura: crear y editar

**Fecha:** 01/12/2026 · **Veredicto: spec cumplida, con reservas** (ninguna impide usar las órdenes en BricsCAD V25).

## Resultados
| Comprobación | Resultado |
|---|---|
| `CoreTests` (`C:\MDT25_Ejemplos`, `ITCP_SIN_RED=1`, `ITCP_PRUEBAS25`) | **526 OK y 5 fallos conocidos** (falta `Ejemplo04\topografico.SUP`), ninguna omitida. De partida, 513 y los mismos 5; las 13 nuevas son las de *Roturas 050* |
| Compilación BricsCAD V25 | *Completa* y *Mínima* sin errores (los 5 avisos de *Completa* son anteriores) |
| Núcleo | Compila para net46 y net8.0 |
| `ITPRUEBA050` en BricsCAD V25 | **63 OK, 0 fallos** (`pr050_probe.txt`); `config.xml` sin cambios |
| `ITPRUEBA049` (regresión de la 049) | **58 OK, 0 fallos** |
| Pasada en pantalla | Las once órdenes, ver abajo; `config.xml` restaurado |
| AutoCAD | **Sin compilar ni probar** (no hay AutoCAD en este equipo) |

## Requisito por requisito
`N` = prueba del núcleo · `S` = sonda en BricsCAD · `P` = pasada en pantalla.

| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 | N y S: punto más cercano como `v8`; puntos apagados. P: desde el menú, dos líneas, una cerrada con `C`; la opción *Capa* pide la entidad | Cumple |
| RF-2 | N: arco por tres puntos, flecha y cotas. S: se añade y *Deshacer* lo quita entero. P: se ve mientras se dibuja y *Deshacer* lo quita | Cumple |
| RF-3 | N, S y P: `v2`; número inexistente, deshacer y cerrar (repetido seguido: N y S) | Cumple |
| RF-4 | N y S: `v3`, extremos que faltan, signo al revés, prefijo (N). P: dos series y −1 propuesto. El aviso de nombres repetidos **no tiene prueba** | Cumple |
| RF-5 | N: compuestos y marcas; la lista de códigos es la de tcpMDT; `v5` y `v6` con D-1. S: `LTE`, `BT`, consecutivos y el cuadro con los 13 códigos. P: lista desplegada y las tres líneas de `BT` | Cumple |
| RF-6 | P: contorno e isla cerradas en su capa (`ROT-ISLAS` creada); el contorno da los vértices de `v9` | Cumple (sin sonda) |
| RF-7 | N: lado e inglete. S: base en capa bloqueada y base 2D con arco. P: designar, lado, *Extremos* 2 y 6. **El origen «Puntos» no se ha ejecutado en el CAD** | Cumple con reserva |
| RF-8 | N y S: `v12` y `v13`; extremos de `v14`; pendiente en todos los vértices; constante, manual y chaflán (N); códigos (N y S). P: manual con *Atrás* | Cumple |
| RF-9 | S: puntos 113 a 116 con código y nivel. P: cuatro puntos del 113 al 116 | Cumple |
| RF-10 | P: tramo y vértice resaltados, *Siguiente*, *Anterior* y encadenar opciones | Cumple |
| RF-11 | N y S: `v26` y `v27`; 2D con arcos; 3D. P: la secuencia de tcpMDT | Cumple |
| RF-12 | N y S: `v29`, sin tocarse, arcos, reflejada, 3D con arco. P: `v29` vértice a vértice y misma entidad | Cumple |
| RF-13 | N y S: `v20`, capas, bloqueadas y `LINE`. P: una convertida y otra contada | Cumple |
| RF-14 | N y S: `v22` y `v24`. P: las cotas de tcpMDT (46,5895; 49,4331; 53,6984) | Cumple, con la diferencia de los arcos (abajo) |
| RF-15 | N y S: sin cota no se convierte; sin métodos; sin superficie | Cumple |
| RF-16 | N, S y P: `v18`, 14 y 17 vértices, sin diferencias en pantalla. P: el aviso sin superficie | Cumple |
| RF-17 | N: menú 264 hechas, 60 en parte, 271 pendientes; cinta 236. S: ayuda, cinta y menú. P: menú sin «(pendiente)» (quedan las de la 051 y la 052) y los once botones | Cumple |
| RNF-1 | Geometría en `IMTerra.Core` sin CAD; sin dependencias ni formatos nuevos; sección opcional `LineasRotura` | Cumple |
| RNF-2 | P: un solo `U` deshace cada orden en diez de las once, incluidas varias líneas en la misma orden, la paralela con sus puntos y mover, insertar, borrar y unir. **Islas** no se deshizo aparte (comparte código con *Contorno*) | Cumple con reserva |
| RNF-3 | `ITELEVSUP`, `ITSUPCREAR` e `ITPUNCOD` sin cambios en su código | Cumple |

## Encontrado y corregido durante las pruebas
1. El cuadro *Por código* **no ofrecía la lista de códigos**: el panel de opciones ignoraba el editor. La sonda no lo veía; ahora lo comprueba.
2. BricsCAD **recorta lo que va detrás de las opciones** de una pregunta: no se veían la cota propuesta ni indicaciones como «Intro acaba la línea». Ahora van delante.
3. En *Por números*, «[C = cerrar, D = deshacer]» salía pintado como botones que no lo eran: ahora entre paréntesis.
4. Los cuadros de *Por números* e *Intervalo* enseñaban la flecha de los arcos, que no usan.
5. Una vista previa decía «Por_defecto».

Tras corregir 2 a 4 se repitieron la sonda y, en pantalla, *Modificar*, *2D*, *3D*, *Cotas* y las preguntas de *Por números* y *Punto más cercano*. **La pregunta de cotas a mano de la paralela no se ha vuelto a ver en pantalla** (solo cambia el orden del texto).

## Diferencias respecto a la spec aprobada
- **Nombres:** `ITROTDOSD` e `ITROTTRESD` (la cinta solo admite letras).
- **Arcos al pasar a 3D (RF-14):** una 3D no admite arcos, así que se **dividen en tramos rectos** (flecha 0,05 m), lo que añade vértices, y se avisa. Comunicado a Samuel el 01/12/2026; sin respuesta expresa.

## Reservas
1. **AutoCAD** sin compilar ni probar.
2. **Sin ejecutar en el CAD:** el origen «Puntos» de la paralela y el aviso de nombres repetidos de *Intervalo*.
3. **Solo en la sonda o el núcleo, no en pantalla:** capas bloqueadas o apagadas, conversión por capas, *Unir* sin contacto, paralela constante, por códigos y con chaflán; un arco que se quede en la línea final; elegir la entidad en la opción *Capa*.
4. **Sin oráculo de tcpMDT** (§66; manda la spec): prefijos en *Intervalo*, paralela constante, por códigos y desde puntos, arcos al convertir o editar, *Unir* sin contacto. En *Extremos*, la posición en planta de los vértices intermedios difiere de la de tcpMDT.
5. Al cambiar de 2D a 3D o al revés la entidad es nueva: conserva capa, color, tipo de línea y datos extendidos, no los grupos ni las referencias a ella.
6. **tcpMDT abre las salidas: no aplica** (la 050 no escribe ficheros).

## Datos
`Referencias\Analisis_tcp_MDT\_pruebas\roturas_050\sonda\`: dibujos y guion de la sonda, informe, vistas previas, cuadros, volcados de la pantalla (`p1.txt` a `p10.txt`) y copias de `config.xml`.
