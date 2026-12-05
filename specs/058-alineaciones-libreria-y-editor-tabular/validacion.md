# Validación 058 — Alineaciones ▸ Librería y editor tabular

**Fecha:** 05/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado»)

## Cómo se ha comprobado
- **Núcleo:**
  - 6 pruebas «Alineaciones 058» en `CoreTests`, con los oráculos de tcpMDT de §74 (`_pruebas\alineaciones_058\`: `tipos_058.ALN`, `tipos_valores.ALN`, `libAlin_tcp.ini`, `volcado.txt`) y `Ejemplo13\resultados\Eje1.EJE`.
  - Suite completa: **593 bien** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
  - `MenuTests` al día: 318 entradas hechas, 30 en parte y 247 pendientes; 290 botones.
- **CAD (sonda):** `ITPRUEBA058` en BricsCAD V25 minimizado (05/12/2026, con permiso de Samuel: «Ya puedes»), sobre una copia de `sonda056.dwg`: **todo correcto a la primera, 24 comprobaciones**.
  - Editor con `Eje1.EJE`: abrir (9 alineaciones, 13 elementos), *Dibujar* (13 sueltos con `ALIN`), *Aceptar* (eje nuevo versión 3, 751,501 m), *Fijar* la giratoria 3 y *Aceptar* sobre el eje de partida (lo sustituye).
  - *Guardar* `.EJE` (se vuelve a leer con sus 9 alineaciones); con un enlace, el `.EJE` se niega y se guarda `.ALN` con el código 50; el `.ALN` de tcpMDT con los 11 tipos se abre.
  - Eje sin alineaciones → 3 fijas que dan el mismo eje; grupo de elementos → 3 fijas.
  - Librería: categoría nueva (fichero de 12 bytes como el de tcpMDT), guardar un grupo de 5 piezas con `.BAK`, dibujarlo agrupado desde el PK 50 con la misma longitud, «El elemento no esta agrupado» y la importación de la de tcpMDT con el mismo texto.
  - Los 5 cuadros pintados (capturas `pr058_dlg_*.png` revisadas), menú, cinta con glifos Font-GIS e `ITAYUDA`.
- **Pantalla:** BricsCAD V25 con una copia del dibujo de la sonda (`_pruebas\alineaciones_058\pantalla\pantalla058.dwg`) y la librería en una copia de la de tcpMDT (`pantalla\libAlin.ini`, por `ITCP_LIBALIN`).
  - **`ITALINCALCULAR`** desde el menú IM-Terra ▸ Alineaciones, designando el eje «Eje1»: el editor con sus 9 alineaciones y «Eje calculado: 13 elementos, longitud 751.501 m.».
    - *Fijar* sobre una fija → «La alineación ya es fija». Sobre la giratoria 8 → Fija 2P1R con P1 419000,995 / 4167157,479 y P2 419017,072 / 4167146,474, y el eje sigue igual (751,501 m).
    - *Insertar después <* designando el eje entero → «Seleccione una recta o una curva» y vuelve a preguntar; con *Escape* vuelve el editor **con los cambios** (P-3).
    - *Insertar después* por tipo (cuadro «Insertar despues») → fila 10 con la cabecera en rojo y «Alineación 10: No se ha designado el punto inicial»; la vista previa se queda vacía. *Borrar* la quita y el eje vuelve a calcularse.
    - Pestaña «Eje»: los 13 elementos con PK, coordenadas, azimut, radio, parámetro y longitud.
    - *Aceptar* → cuadro «Calcular Alineaciones» (Eje1, PK 0, 751.501, 80, la categoría) → «Eje «Eje1» sustituido: 9 alineaciones, 13 elementos, longitud 751.501 m.»; en el dibujo sigue habiendo un solo «Eje1», con otro manejador.
  - **`ITALINLIBRERIA`:** se abre con «Prueba» (Ovoide, Vertice) y su vista previa.
    - *Detalles…* de «Vertice»: recta L 62,329, clotoide Re 0 Rs −60 A 40 L 26,667 y curva R −60 L 175,162.
    - *Dibujar…* con *Designar <* para el origen, azimut 100 y PK 50 → «Vertice» dibujado: 3 elementos agrupados desde el PK 50.
    - *Nueva…* «Curvas» y *Nuevo <* «V2» designando el arco dibujado → «Elemento «V2» guardado en «Curvas»: 3 piezas». En el fichero, «V2» tiene **las mismas tres líneas que «Vertice»** y el `.BAK` es el fichero anterior.
  - Al acabar: `OSMODE` 14890 sin cambios, copia guardada en `_pruebas`, BricsCAD cerrado con `QUIT` y `config.xml` restaurado (*Aceptar* había guardado la categoría «Carretera general» como última usada, que es lo previsto).
  - **Incidencia:** las dos primeras veces lancé por error *Calcular Alineaciones* del menú **MDT25, que es el de tcpMDT**. Solo mostró su aviso «La entidad seleccionada no es un elemento de trazado» y no cambió nada; después se usó el menú IM-Terra.
- Compila para BricsCAD V25 (*Completa* y *Mínima*) y está instalada. **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 tipos | Cumplido | Los 11 tipos con sus campos; Fija 3P → 2P1R; los demás se conservan y dan «Alineación no soportada» |
| RF-2 ficheros | Cumplido | `.ALN` de §74 y bloque del `.EJE`: ida y vuelta con el mismo texto; los tipos nuevos, en los datos del eje como el texto de su línea |
| RF-3 modelo del editor | Cumplido **con tolerancia** | Subir, bajar, insertar, borrar, invertir (D-3), *Fijar* y A/L. *Fijar* la giratoria 3: P1 a ≤ 5 mm de tcpMDT, pero P2 a 8,5 mm y A2 a 0,007 (tolerancia de 1 cm; las dos versiones de tcpMDT ya difieren 5 mm) |
| RF-4 librería | Cumplido | «Vertice» y «Ovoide» dan el `libAlin.ini` de tcpMDT texto a texto; dibujar «Vertice» da la recta, la clotoide, el centro y los PK de §74.2; nombres, cortes y límite de 100 piezas |
| RF-5 `ITALINCALCULAR` | Cumplido | Eje con alineaciones en pantalla; eje sin alineaciones, grupo y `.ALN` en la sonda; designaciones cerrando y reabriendo el cuadro |
| RF-6 salidas | Cumplido | *Guardar* `.EJE`/`.ALN` y *Dibujar* en la sonda; *Aceptar* sustituyendo el eje en pantalla y en la sonda, y creando uno nuevo en la sonda |
| RF-7 `ITALINLIBRERIA` | Cumplido | Categoría nueva, *Nuevo <*, *Detalles…*, *Dibujar…* con *Designar <*, en pantalla; «El elemento no esta agrupado» en la sonda |
| RF-8 fichero | Cumplido | Formato de tcpMDT con `.BAK`; importación en la sonda; el de tcpMDT no se toca (no se abrió nunca para escribir) |
| RF-9 menú y ayuda | Cumplido | Las 2 entradas del menú, botones de la cinta, `ITAYUDA` y README; el menú *Alineaciones* queda completo |
| RNF-2 rendimiento | Cumplido | 100 alineaciones en ≤ 300 ms (`TestSpeed058`) |

## Diferencias declaradas con tcpMDT
- **Tipos no calculados** (D-1): Móvil Especial, Retrogiratoria, Acopladas, Retroacopladas, Enlace y Fija C+R+Az se editan y se conservan, pero dan «Alineación no soportada».
- ***Invertir*** intercambia también A1/A2 (D-3); tcpMDT no lo hace y la fila queda sin calcular.
- **Sin el botón *A1 A2*** (D-4).
- ***Dibujar*** deja elementos sueltos con datos `ALIN` (D-5); los de tcpMDT no llevan datos.
- **La librería** va en `%APPDATA%\IMTerra\libAlin.ini` (D-7) y tiene vista previa y *Detalles…* (D-8).
- **El editor** se cierra y se reabre para cada designación; con una fila que no se calcula, la vista previa y la pestaña «Eje» se quedan vacías.

## Lo que no queda verificado
- **Cálculo de los tipos nuevos** (salvo Fija 3P): fuera de alcance, propuesto para una spec 059.
- **Fija 3P** sin oráculo de tcpMDT: P3 se toma como punto intermedio (P-2, supuesto).
- ***Fijar*** solo a 1 cm del recálculo de tcpMDT en P2 y A2.
- **En pantalla no se han probado:** *Abrir…* y *Guardar…* con sus selectores, *Nuevo* y *Fichero* en la pregunta inicial, *Cancelar* con cambios, *Subir/Bajar/Invertir* y la importación de la librería de tcpMDT; sí están en la sonda o en las pruebas del núcleo.
- **`ITEJEINFO`** no se lanzó sobre el eje creado; la sonda lo vuelve a leer con el mismo lector de los datos del eje.
- **Interfaz:** un clic en la cabecera de fila no cambia la fila elegida (hay que pulsar en una celda). No impide nada.
- **AutoCAD:** no se puede compilar aquí.
