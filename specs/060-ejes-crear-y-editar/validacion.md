# Validación 060 — Ejes ▸ Crear y editar

**Fecha:** 07/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado»). **RF-10 (Dibujar como Eje Civil) queda sin hacer.**

## Cómo se ha comprobado
- **Núcleo:** 7 pruebas «Ejes 060» en `CoreTests` con los oráculos de §76 (`_pruebas\ejes_060\`): desplazar PK, invertir (nodos y las 9 alineaciones), recortar (dentro de clotoides y de arcos), eje circular, paralela (195 vértices y 6 bulges), entrada por tabla, dibujar punto a punto, adaptar a curva y editar vértice, y rendimiento.
  - Suite completa: **605 bien** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
  - Pruebas antiguas ajustadas al cambio aprobado: `ClothoidTests` (A = 0 ahora vale, y se puede recortar dentro de una clotoide), `AlignmentTests` (invertir conserva las alineaciones) y `MenuTests` (un panel nuevo de 10 botones, 300 en total; 327 hechas, 27 en parte y 241 pendientes).
- **CAD (sonda):** `ITPRUEBA060` en BricsCAD V25 minimizado (07/12/2026, «Ya puedes»): **todo correcto, 20 comprobaciones**. Primero salieron cuatro fallos, todos de la sonda y no del código: partía de un eje sin el PK 1000 y sin invertir (la base de los oráculos de tcpMDT), el eje circular tomaba el centro como origen, un `VIEWCTR` que no es `Point2d` y un rechazo de «PK inicial > final» que IM-Terra no hace a propósito (los toma en orden). El zoom al PK se comprobó en pantalla porque con la ventana minimizada BricsCAD ajusta el `VIEWSIZE`.
  - Desplazar PK, invertir, los dos recortes y la paralela (195 vértices) a ≤ 3 cm de tcpMDT (15,4; 15,4; 13,4; 10,1 y 15,7 mm).
  - Eje circular de cuatro arcos y 2πR, con los mismos cinco nodos que `Circ1.EJE`.
  - Entrada de Eje: la tabla de `Eje1` da la misma longitud (0,0 mm) y sustituir un eje deja uno solo.
  - Buscar Eje: un eje en el dibujo; *Zoom al Eje* lo deja seleccionado; *Zoom al P.K.* centra la vista en el punto.
  - Adaptar a Curva (R 40) y Editar Vértice (R 80) sobre dos rectas.
- **Pantalla:** BricsCAD V25 con una copia del dibujo de pruebas (`_pruebas\ejes_060\sonda\pantalla060.dwg`), con el IM-Terra instalado:
  - **Entrada de Eje**, «Fichero», `Eje1_pantalla.EJE`: tabla con las trece filas; cambiar el radio de una curva recalcula las siguientes. **Defecto encontrado y arreglado:** cualquier cambio dejaba `NaN` en las filas que siguen a una clotoide de salida (empezaba en curvatura 0 en vez de la de la curva anterior). Ahora la clotoide de salida empieza con el radio de la curva anterior; hay una prueba nueva. *Aceptar* creó el eje en la capa `EJE`.
  - **Buscar Eje** («Localizar Eje»): lista con nombre, PK y longitud; *Zoom al Eje* encuadra (**defecto arreglado:** no lo dejaba seleccionado por pasar por el comando `ZOOM`; ahora cambia la vista sin comando y selecciona después). *Zoom al P.K.* con PK 300 y radio: la vista queda centrada en el punto y `VIEWSIZE` = radio (2025 con el campo que no se limpió; el radio se toma tal cual).
  - **Paralela a Eje:** +20 y −20 seguidos sin salir de la orden (D-3); dos polilíneas a cada lado y el eje intacto (4 entidades en la capa `EJE`).
  - **Dibujar Eje:** origen y azimut, curva por su punto final (R 100, longitud 157,080) con el cuadro «Dibujar Eje» (Azimut, Radio, Parámetro, Longitud y «No mostrar esta ventana»), *Terminar* y el cuadro final con Nombre, P.K., Longitud 257,080, Velocidad, Categoría y «Exportar a fichero». Crea el eje.
  - **Recortar Eje:** PK 50 a 200 → «Eje recortado. Eje «Eje1»: 2 elementos, longitud 150 m (PK 50 a 200)».
  - **Editar Vértice:** «Editar Alineacion» con Radio 100 y parámetros 0; en una curva que no está entre dos rectas da «La curva no está entre dos rectas: no se puede adaptar a recta» (el eje recortado acababa dentro de la curva).
  - **Dibujar como Eje Civil:** no se hizo (ver abajo).
  - Al acabar: BricsCAD cerrado con «No» a guardar (copia de pruebas), `OSNAP` devuelto con F3 y `config.xml` restaurado (la orden guarda el último nombre y categoría).
- Compila para BricsCAD V25 (*Completa* y *Mínima*) y está instalada. **AutoCAD no se puede compilar aquí.**

## Precisión frente a tcpMDT
| Oráculo | Resultado |
|---|---|
| `t13` Desplazar PK +1000 | 15,4 mm (sonda); nodos a ≤ 1 mm (núcleo) |
| `t15` Invertir | 15,4 mm (sonda); nodos a ≤ 1 mm, alineaciones: tipo, radio, P1 y P2 iguales (núcleo) |
| `t14` Recortar 1030-1700 (en clotoides) | 13,4 mm (sonda); arco de 1 m al inicio y nodo final con la A y el radio del original |
| `t14b` Recortar 1100-1300 (en arcos) | 10,1 mm (sonda) |
| Paralela +20 (`paralela_mas20_vertices.txt`) | 195 vértices; 15,7 mm y bulges a ≤ 1e-4 (sonda); 1 mm (núcleo) |
| `Circ1` Eje Circular | cinco nodos como tcpMDT |
| `t04` Entrada de Eje | nodos a ≤ 1 mm |
- El azimut de algunos nodos de `Eje1.EJE` no es coherente en el propio tcpMDT (0,0036 gon en el nodo 9): por eso las comparaciones de azimut admiten 2e-3 gon (5e-3 al recalcular `Eje1` entero en la tabla).

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 Geometría y PK | Cumplido | `t13`, `t14`, `t14b`, `t15` |
| RF-2 Eje circular | Cumplido | `Circ1` |
| RF-3 Entrada tabulada | Cumplido | `t04`; recalcular `Eje1` entero; clotoides de entrada y de salida |
| RF-4 Dibujar punto a punto | Cumplido **en parte** | Recta, curva y clotoide de entrada frente a `Eje2.EJE`; **la clotoide de salida es una suposición** (no hay oráculo) |
| RF-5 `.EJE` | Cumplido | Arco de 1 m al recortar en clotoide; nodo final con la A y el radio del original |
| RF-6 Adaptar a Curva y Editar Vértice | Cumplido **en parte** | Sin oráculo de tcpMDT (no se pudieron observar): se ajustan a los mensajes de `ejes.msg` y se prueban en el núcleo, la sonda y la pantalla |
| RF-7 Órdenes | Cumplido | Las diez órdenes con los textos de tcpMDT |
| RF-8 Buscar Eje | Cumplido | Pantalla y sonda; *Listar Eje…* lanza `ITEJELISTAR`, no comprobado en pantalla |
| RF-9 Paralela | Cumplido | Pantalla y sonda |
| RF-10 Dibujar como Eje Civil | **No cumplido** | La API .NET de BricsCAD V25 no expone alineaciones (`BrxMgd.dll` solo tiene tipos de valor sin miembros) y la orden nativa `ALIGNMENT` («Select TIN surface or [Pick pi point/selection options]») no convierte una polilínea: al designarla vuelve a pedir lo mismo. La entrada del menú sigue pendiente |
| RF-11 Menú, cinta y ayuda | Cumplido | Panel «Crear y editar ejes» (10 botones), `ITAYUDA`, README |

## Diferencias declaradas con tcpMDT
- **D-4, Invertir:** intercambia A1 y A2 (tcpMDT no).
- **D-5, Recortar:** descarta las alineaciones y lo avisa.
- **D-6:** no mantiene el enlace dibujo ↔ `.EJE`; los comandos que cambian un eje lo sustituyen en el sitio y ofrecen *Exportar* (*Dibujar Eje*, *Eje Circular*).
- **D-8, Entrada de Eje:** no redondea las coordenadas a tres cifras.
- **D-9, último nodo:** radio 0, salvo cuando se recorta una clotoide.
- **Clotoide de entrada en la tabla:** la longitud es A²/R aunque la curva anterior tenga el mismo radio (como el oráculo `t04`).

## Lo que no queda verificado
- **Dibujar como Eje Civil** (RF-10): sin hacer. Queda el motivo y una posible vía (conducir *Alignment by PI* con los vértices del eje, que no cubre arcos ni clotoides) para otra spec.
- **Adaptar a Curva, Editar Vértice y la clotoide de salida de Dibujar Eje:** sin comparación con tcpMDT.
- **Los mensajes y cuadros** se han comparado con las capturas y los textos de §76, no con una ejecución paralela.
- **Entrada de Eje, rutas «Seleccione eje» y «Nuevo»:** en pantalla solo la de «Fichero»; «Nuevo» y la de seleccionar un eje del dibujo se prueban en la sonda con el núcleo.
- **AutoCAD:** no compilado aquí.
