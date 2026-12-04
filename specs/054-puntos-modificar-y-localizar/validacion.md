# Validación 054 — Puntos ▸ Modificar y localizar

**Fecha:** 04/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver las diferencias con la spec y «Lo que no queda verificado»)

## Cómo se ha comprobado
- **Núcleo:** 7 pruebas «Puntos 054» en `CoreTests` con los datos de §70 (`_pruebas\puntos_054\`): el giro 3D con los **101 puntos** de los volcados de tcpMDT (`q0` → `q6x` → `q6z`, ≤ 1,5 mm) y el intercambio de ejes frente a `Demo1_ejes.PUN`. Suite completa tras el último cambio (la pregunta de *Eliminar*): **562 OK** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
- **CAD (sonda):** `ITPRUEBA054` en BricsCAD V25, con BricsCAD cerrado y `config.xml` sin cambios (03/12/2026): **todo correcto** en la segunda pasada (informe `_pruebas\puntos_054\sonda\pr054_probe.txt`, capturas `pr054_*.png` revisadas una a una).
- **Pantalla (BricsCAD V25, 04/12/2026, con permiso de Samuel: «Ya puedes»):** las siete órdenes tecleadas de verdad sobre una copia de `Solera.dwg` con `Demo1.pun` importado (`_pruebas\puntos_054\pantalla\`), con sus cuadros, vistas previas, mensajes y un `U` tras cada una; `ITPUNINFO`, panel *Edición de puntos* de la cinta y menú *IM-Terra ▸ Puntos* / *Modificar Puntos*. Copia cerrada sin guardar y `config.xml` restaurado (las órdenes lo habían cambiado).
- Compila para BricsCAD V25 (*Completa*), instalada (0 errores). **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 búsqueda | Cumplido | Núcleo: nombre exacto tras quitar espacios, sin mayúsculas; vista centrada con alto 2 × margen. Sonda: el 5 con margen 10 → alto 20 |
| RF-2 escala | Cumplido | Núcleo: altura por escala, factor y bloques a ≤ 1 mm (sin `ITCP_PUNTO` ni `BASE`; los girados o no uniformes, fuera con la casilla). Sonda: cambia el bloque a 0,5 mm y no el de 2 mm ni el girado |
| RF-3 incertidumbres | Cumplido | Núcleo y sonda: asignar 0,01 a 16, luego 0,05 a todos sin sobrescribir → cambian 85, como tcpMDT; eliminar; recuento |
| RF-4 giro 3D | Cumplido | Los 101 puntos de tcpMDT en X y después en Z; puntos sin cota omitidos en X e Y con aviso |
| RF-5 intercambio de ejes | Cumplido | Operación, avisos (coordenada sin usar o repetida), 14 formatos; fichero con nombre, código y 3 decimales |
| RF-6 formato | Cumplido | `PointStyle` por defecto = `ITCP_PUNTO` de siempre; 20 símbolos de tcpMDT |
| RF-7 `ITPUNBUSCAR` | Cumplido con matiz | Pantalla: el 49 → vista de alto 40 y «Punto 49: X 292.213 Y 322.195 Z 47.800 código BT»; *M* = 5 → el 110 con alto 10; el 50 (no existe en `Demo1`) → «Punto no encontrado.» y sigue. La pregunta es «Nombre del punto (M = margen, ahora 20) <Intro = terminar>:» en lugar de «[Margen]»: BricsCAD recorta lo que va detrás de los corchetes |
| RF-8 `ITPUNHIPER` | Cumplido con reserva | Pantalla: *Asignar* con el cuadro de abrir en la carpeta del dibujo («Hipervínculo asignado a 1 punto.»); un clic en el símbolo **abrió `hipervinculo_prueba.txt` en el Bloc de notas**; *Quitar* («Hipervínculos quitados de 1 punto.») y después «El punto no tiene hipervínculo.». La paleta de propiedades de BricsCAD muestra el enlace (es el suyo, D-1). La lista de varios y «No se encuentra el fichero» solo en la sonda. Ver Ctrl+clic abajo |
| RF-9 `ITPUNESCALA` | Cumplido | Pantalla: al poner 1:500 la altura pasa a 0,250 en el momento y la vista previa la sigue; «Seleccione puntos <Intro = todos>»; «Cambiar escala: 101 puntos y 0 bloques cambiados (altura 0.25, escala 1/500).», con símbolo, textos y separación a la mitad. Bloques: sonda |
| RF-10 `ITPUNINC` | Cumplido | Pantalla: «101 puntos en el dibujo, 0 con incertidumbres.»; cuadro *Asignar*/*Eliminar* con vista previa; selección común filtrando por números 90 y 110 («2 de 101») → «Incertidumbres asignadas a 2 puntos. Con incertidumbres: 2 de 101.»; `ITPUNINFO` dice «Con incertidumbres: 2; con hipervínculo: 1»; *Eliminar* pregunta y quita las 2. La pregunta decía «de 101 puntos» (los elegidos): corregida, ver incidencias |
| RF-11 `ITPUNFORMATO` | Cumplido con diferencia | Pantalla: «Seleccione un punto modelo [Último] <Último>:» → «Formato tomado del punto 110.»; color 1, 3 decimales, cota justificada a la derecha y «× con círculo», con vista previa al día; selección del 110 → rojo, «48.250», y el símbolo nuevo en **todo** el dibujo (se ve en el 90), con su aviso. *Aplicar a* no está en el cuadro: es la selección común de después (P-1, P-2) |
| RF-12 `ITPUNGIRARTRESD` | Cumplido con matiz | Pantalla: selección (todos), cuadro con origen (250, 250, 40), eje X, 100 gon y vista previa con el sentido; «Designe el origen del giro <Intro = usar las opciones (250.000, 250.000, 40.000)>:» → «Giro 3D: 101 puntos modificados.»; *Buscar* el 5 da **(260,736; 242,870; 74,925), igual que tcpMDT**. El origen se designa con esa pregunta después del cuadro, no con un botón «<» dentro |
| RF-13 `ITPUNEJES` | Cumplido | Pantalla: «[Polilíneas/Fichero] <Polilíneas>»; cuadro con −X y la vista previa «(1, 2, 3) → (−1, 2, 3)» y la nota de simetría; «Intercambio de ejes: 230 polilíneas cambiadas.» (designadas con `ALL`, los puntos no entran). *Fichero*: recuerda la operación, cuadros de abrir y guardar (propone `Demo1_ejes.pun`), «101 puntos grabados»: `5 284.925 -260.736 47.130`, `110 237.945 -315.551 48.250 LBD` y el 112 **sin** código. Arcos y cambio de plano: sonda |
| RF-14 comunes | Cumplido | **Un solo `U`** en pantalla tras cada orden («Undo: (ITPUNESCALA)», «(ITPUNFORMATO)», también el símbolo, «(ITPUNEJES)»; el giro y el hipervínculo vuelven); panel *Edición de puntos* con los siete botones y sus iconos; menú *Buscar Punto*, *Abrir Hipervínculo*, *Cambiar Escala…* y, en *Modificar Puntos*, *Cambiar Formato…*, *Cambiar Incertidumbres…*, *Girar Puntos (3D)…* (*Intercambio de Ejes*, más abajo en el submenú, solo en la sonda; recuento 283 / 58 / 254); `ITAYUDA` y README |
| RNF-1 núcleo sin CAD | Cumplido | `PointLocate`, `PointScale`, `Uncertainty`, `Transform.Rotate3D`, `AxisSwap`, `PointStyle` en `IMTerra.Core`; `INGEMISUR_TCP` sin cambiar de forma (incertidumbres en `ITCP_INC`, hipervínculo en el del CAD) |
| RNF-2 órdenes de edición | Cumplido | Sonda: tras nombre, código, nivel, capa, X, cota y giro, el punto conserva hipervínculo (`PE_URL`) e incertidumbres |
| RNF-3 rendimiento | Cumplido en el núcleo | `TestSpeed054` en `CoreTests`; en el CAD solo con 101 puntos |

## Diferencias declaradas con tcpMDT (decisiones aprobadas)
1. **Hipervínculo** propio del CAD (D-1) e **incertidumbres** en `ITCP_INC` (D-2), no en las cadenas del punto.
2. **Cambiar Formato no borra el hipervínculo** (tcpMDT sí) y el fichero de **Intercambio de Ejes** conserva nombre y decimales y no pone a un punto sin código el del anterior (D-5).
3. **Cambiar Escala** es una orden nueva sin bases; `ITPUNVIS` no cambia (D-3).
4. Formato por punto; símbolo y tamaño del dibujo; nivel y grupo solo eligen puntos (D-4).

## Incidencias de la sonda y de la pasada en pantalla (corregidas)
- Sonda: alto de la vista de *Buscar Punto* en la primera llamada en modo guion (llamada de calentamiento); vista previa de la escala desbordada; flecha del giro 3D sobre la «Y»; rutas largas cortadas en la lista de hipervínculos.
- Pantalla: *Eliminar* incertidumbres preguntaba «¿Quitar las incertidumbres de 101 puntos?» cuando solo 2 las tenían. Ahora pregunta por los que las tienen y, si ninguno, lo dice y no pregunta. Compilado e instalado; **el texto nuevo no se ha visto en pantalla**.

## Lo que no queda verificado
- **Ctrl+clic** en BricsCAD V25 no abrió el hipervínculo (la paleta sí lo muestra; nuestra orden sí lo abre). La spec lo daba como ventaja de D-1; en BricsCAD no se cumple con la configuración actual. El clic derecho lanza *Select similar*.
- En pantalla no se probaron: la **lista de varios hipervínculos**, «No se encuentra el fichero …», los **bloques** de *Cambiar Escala*, los **arcos** y el **cambio de plano** de *Intercambio de Ejes* ni *Girar 3D* en Y o con puntos sin cota (todo ello sí en la sonda o en `CoreTests`). La geometría de las 230 polilíneas tras la simetría se comprobó por el mensaje y el `U`, no a la vista.
- **Limitación conocida (D-4):** los decimales de la cota de un formato se pierden si después se edita el punto con las órdenes de siempre.
- **AutoCAD**: no se puede compilar aquí.
