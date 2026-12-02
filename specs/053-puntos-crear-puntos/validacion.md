# Validación 053 — Puntos ▸ Crear Puntos

**Fecha:** 02/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado» y las diferencias declaradas)

## Cómo se ha comprobado
- **Núcleo:** 8 pruebas «Puntos 053» en `CoreTests` con los volcados de tcpMDT `v1` a `v6` (`_pruebas\puntos_053\`, §69). Suite completa (tras el último cambio, el de los iconos): 555 OK y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
- **CAD (sonda):** `ITPRUEBA053` en BricsCAD V25 con BricsCAD cerrado y `config.xml` sin cambios: **todo correcto** (informe `_pruebas\puntos_053\sonda\pr053_probe.txt`, capturas `pr053_*.png` revisadas). La sonda comprueba además que cada captura tiene contenido y que **todos los iconos de la cinta existen en Font-GIS**.
- **Pantalla (BricsCAD V25, 02/12/2026, con permiso de Samuel):** las cinco órdenes tecleadas de verdad sobre una copia de `Solera.dwg` (`_pruebas\puntos_053\pantalla\`), con sus cuadros, vistas previas, mensajes y un `U` tras cada una; menú *IM-Terra ▸ Puntos ▸ Crear Puntos* y panel *Edición de puntos* de la cinta. Copia cerrada sin guardar y `config.xml` restaurado.
- Compila para BricsCAD V25 (*Completa*). **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 vértices de superficie | Cumplido | `Solera.SUP`: 1321 puntos, vértice *i* → punto *i* exacto, código `SUP-SOLERA`; segunda pasada: 0 creados (D-2). Malla como superficie (P-1): un punto por nodo con cota |
| RF-2 eje y transversales | Cumplido con diferencias | 1765 puntos (tcpMDT 1764) a ≤ 0,01 m (≤ 0,005 m en bruto), nombres por fila, códigos; rango 100-200 con nivel 2: 487 y código `P.K.:…`; 86 perfiles iguales; contorno de 205 vértices (tcpMDT 206). Diferencias abajo |
| RF-3 eje y longitudinal | Cumplido con diferencia | 92 puntos (tcpMDT 91) a ≤ 0,0004 m con los códigos del `.LON`; el 92.º está 0,4 mm tras el final del eje y se acepta (D-3) |
| RF-4 atributos a texto | Cumplido | Un punto simple y un texto por atributo visible con su posición, altura, giro, estilo y alineación; en pantalla, 92 puntos → 92 simples y 276 textos (nombre blanco, cota roja, código verde) |
| RF-5 entrada (núcleo) | Cumplido | Nombre siguiente (mayor numérico + 1, también tras las filas tecleadas), validación (coma decimal aceptada), repetidos marcados sin bloquear (`v6_intro`: los 4 puntos de tcpMDT) |
| RF-6 `ITPUNVERSUP` | Cumplido con matiz | Sin superficie actual pide el fichero; «Convertir vértices de superficie: 1321 puntos creados.» Los que ya existían se cuentan en un aviso aparte («*m* puntos coinciden (a 1 mm o menos) con otro y no se han creado»), no entre paréntesis como decía la spec |
| RF-7 `ITPUNEJETRA` | Cumplido | «Seleccione el eje [Fichero]» → `.EJE` → `.TRA` → cuadro con vista previa que sigue a cada casilla; perfiles en `PERTRAN-TRANS`, contorno en `ROT-CONTORNO` (color 7); aviso de los 3 coincidentes; recuerda lo último. PK 0 = todo el eje |
| RF-8 `ITPUNEJELON` | Cumplido | Eje por fichero, `.LON`, cuadro con vista previa; «92 puntos creados» |
| RF-9 `ITPUNATRTXT` | Cumplido | Cuadro con las cuatro capas (desplegable y *Designar <*), *Borrar puntos* y vista previa; «Seleccione los puntos … <Intro = todos>»; capas 2/7/1/3; con *Borrar puntos* (sonda) quedan 0 puntos y los textos |
| RF-10 `ITPUNENTRADA` | Cumplido con reservas | Tabla propia: Intro de campo en campo y añade; nombre siguiente 93 → 94 (y 94 al volver, con 93 ya en el dibujo); «Nombre repetido.» y fila y punto en rojo; *Nivel…* rellena el nivel; puntos del dibujo cercanos en gris en la vista previa; *Aceptar* crea y avisa; *Anular* pregunta y con «No» sigue abierto. Ver «Lo que no queda verificado» |
| RF-11 comunes | Cumplido | Capa y estilo de puntos de la configuración; no cambia la capa actual ni la superficie; **un solo `U`** deshace cada orden (pantalla: «Undo: [ITPUNVERSUP]», también tras `ITPUNEJETRA` e `ITPUNATRTXT`, con las capas nuevas); menú *Crear Puntos* sin pendientes (276 / 59 / 260); cinta (panel 18, total 248) con iconos; `ITAYUDA` y README |
| RNF-1 núcleo sin CAD | Cumplido | `PointConvert`, `NearPointIndex`, `AttributeText`, `PointEntryTable` en `IMTerra.Core`; secciones de configuración opcionales |
| RNF-2 rendimiento | Cumplido | 100 000 vértices (316²) a puntos en 0,06 s |
| RNF-3 sin cambiar lo anterior | Cumplido | `CoreTests` completa en verde salvo los 5 conocidos |

## Diferencias declaradas con tcpMDT
1. **`.TRA`, 1765 frente a 1764:** el punto 83 queda con nuestro eje a 1,02 mm del 82 y la tolerancia aprobada es 1 mm (D-2), así que se crea; tcpMDT lo quita, aunque conserva otros dos a 1,000 mm.
2. **Grupo de 4 coincidentes del final** (filas 1674, 1695, 1726, 1748): dejamos el primero (D-2); tcpMDT el último.
3. **Contorno:** tcpMDT repite el primer vértice al cerrar (206); nosotros no (205, polilínea cerrada).
4. **`.LON`, 92 frente a 91** (D-3).

## Incidencias de la sonda y de la pasada en pantalla (corregidas)
- La captura del cuadro *Entrada de puntos* salía **en blanco** y la sonda la daba por buena: ahora el cuadro se muestra fuera de la pantalla para pintarlo y la sonda exige contenido y 4 filas.
- Vistas previas con el dibujo pegado abajo en paneles altos y **notas o etiquetas cortadas** («fuera del eje», «código → …»): marco centrado y nota que mide su altura.
- Rótulos de PK **pegados** en el panel estrecho del cuadro: en dos alturas.
- **Iconos de la cinta con iniciales** («Ve», «Ej», «En», «At»): los códigos eran de Segoe MDL2, no de Font-GIS; cambiados por glifos de la fuente (`0xEA59`, `0xEA5A`, `0xEB52`, `0xEB51`, `0xEAC1`) y vistos en pantalla.
- «1 puntos en la tabla» → «1 punto en la tabla».

## Lo que no queda verificado
- En *Entrada de puntos*, **doble clic para editar una fila**, *Borrar* y *Código…* no se probaron en pantalla (la lógica de sustituir y quitar filas, sí en `CoreTests`). El texto corregido «1 punto» se vio solo en el código.
- La **selección del eje con un clic** en el dibujo (se probó la opción *Fichero*) y `ITPUNVERSUP` **con superficie actual** cargada (se probó eligiendo el fichero).
- `ITPUNVERSUP` con una **malla** de más de 100 000 nodos (pregunta de confirmación): solo en el núcleo.
- **AutoCAD**: no se puede compilar aquí.
