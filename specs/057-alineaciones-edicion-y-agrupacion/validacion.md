# Validación 057 — Alineaciones ▸ Edición y agrupación de elementos

**Fecha:** 05/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado»)

## Cómo se ha comprobado
- **Núcleo:**
  - 8 pruebas «Alineaciones 057» en `CoreTests`, con la geometría de entrada y los resultados de tcpMDT de §73 (`_pruebas\alineaciones_057\volcado.txt`) y el `.EJE` de la clotoide entre curvas obtenido en la pasada en pantalla.
  - Suite completa: **587 bien** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
  - `MenuTests` al día: 317 entradas hechas, 30 en parte y 248 pendientes; 32 paneles y 289 botones.
- **CAD (sonda):** `ITPRUEBA057` en BricsCAD V25 minimizado (05/12/2026, con permiso de Samuel: «Ya puedes»).
  - Primera pasada: 1 fallo, de la propia sonda: tras borrar la curva, la recta que la sigue queda alineada y su azimut invertido es 300, no 250.
  - Segunda y tercera pasada (la tercera, tras escribir el `.EJE` del ovoide): **todo correcto, 59 comprobaciones**.
  - Incluye los grupos de tcpMDT de una copia de `paso0_056.dwg`: *Partir* el 1715-1717 (mismos manejadores, sin XDATA `MDT`) y *Edición de Curva* en el C-C-C 1729-17B3, cuyas clotoides `POLYLINE` se sustituyen por `LWPOLYLINE` y se rehacen los enlaces.
  - Capturas `pr057_*.png` revisadas. En «Alineaciones» las columnas *Parámetro* y *Radio Final* salían cortadas; corregido.
- **Pantalla:** BricsCAD V25 con una copia de `paso0_056.dwg` (`_pruebas\alineaciones_057\pantalla\pantalla057.dwg`), sobre los grupos de tcpMDT.
  - **Partir** 1716 por «pK» 98,876 y «No» → «Curva partida en dos.» y el aviso de los datos de tcpMDT quitados; cadena 1715-1716-1E3A-1717.
  - **Unir** las dos mitades → la curva 1716 original (R 52,2625, de 4,712 a 5,498 rad). Con una recta y una curva sale el aviso «Ambos elementos deben ser del mismo tipo».
  - **Editar** (agrupado):
    - cuadro «Alineaciones» → *Editar…* sobre la curva → «Edición de Curva»;
    - con A 40 en la entrada y R −60 → clotoide L 26,667 y curva L 33,791 que **sí acaba en la segunda recta** (tcpMDT dibujó un arco de unos 167° que no llegaba);
    - al aceptar: «Agrupación modificada: 4 elementos, longitud 197.236»;
    - **un solo `U` tecleado en pantalla** lo deja como estaba (cadena 1715-1716-1717, R 52,2625).
  - **Editar** (recta agrupada): cuadro «Recta» con el origen y el azimut bloqueados, *Anterior…/Siguiente…* e *Invertir* desactivado. *Anterior…* aplica el cambio en la lista (L 50 → final en PK 168,559) y abre «Edición de Curva» de la curva anterior. *Anular* en los dos cuadros no cambia el dibujo (P-3).
  - **Editar** (suelto): el cuadro «Curva Circular» de la 056; R −70 conserva el ángulo (L 56) y cambia la misma entidad 1DE7.
  - **Copiar:**
    - total de 170B-170D a 420000, 4168900 → grupo nuevo 1E3D-1E3F;
    - parcial de la curva y la recta → 1E43-1E44 agrupadas y dos `LINE` de marca en la capa actual.
    - Con el zoom de toda la extensión, la designación del cuadro de selección (~25 m) cogió la recta en los dos clics y copió un solo elemento; con un zoom ajustado, bien. Es de la designación, no de la orden.
  - **Sustituir** la copia parcial en 170B-170D desde el inicio de la curva → «2 elementos sustituidos por 2», cadena 170B-1E43-1E44. Antes, el destino cayó en una línea de marca y la orden dijo «La entidad seleccionada no es un elemento de trazado» y volvió a preguntar.
  - **Conectar** la curva suelta 1DE7, designada cerca de su final, al final de 1DE6 → empieza en 420370,7107 / 4173070,7107, tangente e invertida, con el mismo manejador.
  - **Desplazar** la copia con «Referencia» a 1DE6, cerca de su inicio → origen en 420300 / 4173000 (D-6). **Girar** a 50 → la primera recta a azimut 50.
  - **Adaptar a Rectas** 1724-1726 → 1724 hasta 420100 / 4170000, la curva 1725 borrada, cadena 1724-1726.
  - **Desagrupar** (Todos) 171F-1721 → mismos manejadores, enlaces vacíos y PK 0.
  - **Agrupar** 1721, 171F y 1720 con una ventana, origen en el final de 1721 y PK 1000 → cadena 1721-1720-171F invertida con **PK 1000; 1072,79223457405; 1124,3813924511**, iguales que tcpMDT. Designando solo un elemento de un grupo, «Ha elegido elementos que ya estan agrupados…» con «Si» incluye todo el grupo.
  - **Convertir a Eje:**
    - el cuadro con Eje1, PK 1000, longitud 197,174, 80 y la categoría de la configuración;
    - el selector «Fichero de eje» propone el nombre del dibujo;
    - la polilínea queda en la capa `EJE` y los elementos se borran;
    - el `.EJE` (`pantalla057.EJE`) tiene el formato de tcpMDT, con 4 nodos y sin bloque de alineaciones.
  - **Desagrupar** ese eje → 3 elementos agrupados (1E49-1E4B) y el eje borrado. **Borrar** → los 3 borrados.
  - Al acabar: `OSMODE` restaurado (14890), `FILEDIA` 1, copia guardada en `_pruebas`, BricsCAD cerrado con `QUIT` (esta vez sin `.dmp`) y `config.xml` restaurado (había guardado los últimos valores de *Convertir a Eje*).
- **Oráculo nuevo de tcpMDT (P-1, vacío V-06):**
  - *Convertir a Eje* de tcpMDT sobre su grupo 1D7C-1D7D-1DE5: curva R 100, clotoide R 100 → R 50 (A 70,137) y curva R 50.
  - El `.EJE` (`ovoide_tcp.EJE`) escribe la clotoide como **un nodo con A y el radio de su final** (50). El radio inicial es el del elemento anterior.
  - Es la misma regla que las clotoides de entrada (radio de la curva) y de salida (radio 0). IM-Terra ya escribe y lee así esa clotoide.
- Compila para BricsCAD V25 (*Completa* y *Mínima*) y está instalada. **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 grupo | Cumplido | Continuidad (0,001 m, 0,0001 gon, curvatura con clotoides), renumeración e inversión; invertir dos veces = el original |
| RF-2 Partir | Cumplido | La curva 1716 en PK 98,876: mismo centro y a1 = 5,105096 como tcpMDT; con «S», el segundo grupo conserva su PK; la clotoide R1↔R2 da dos clotoides continuas con el mismo A |
| RF-3 Unir | Cumplido | Las mitades dan la curva original; los cuatro mensajes de [MSG 10]; dos grupos se juntan por sus extremos |
| RF-4 transformaciones | Cumplido | Copia total (traslación sin giro, mismos PK), desplazar y girar a 50 absoluto alrededor del origen: centro 420010,3553 / 4169645,7107 como tcpMDT |
| RF-5 Agrupar | Cumplido | PK 1000; 1072,792; 1124,381 e inversión como tcpMDT; motivos de lo que no entra (D-10) |
| RF-6 Adaptar | Cumplido | Vértice 420100 / 4170000 y PK 0 y 100 como tcpMDT; paralelas y una curva dan error |
| RF-7 Conectar | Cumplido | Centro 420406,066 / 4173035,3553 e inversión como tcpMDT; sin agrupar; también al inicio del destino |
| RF-8 edición en grupo | Cumplido | R −60 → L 47,124; C-C-C asimétrico correcto (D-4); los siguientes se mueven sin deformarse; borrar, P.K. e invertir |
| RF-9 Sustituir | Cumplido **sin oráculo** | Por geometría (D-5): el tramo vuelve a su sitio, mensajes de azimut y de nudo |
| RF-10 grupo ↔ eje | Cumplido | Nodos del `.EJE` de §73 a 0,001; informe de continuidad; eje → elementos; clotoide entre radios en el eje y en el `.EJE` (oráculo nuevo, azimut a la tolerancia de tcpMDT) |
| RF-11 lectura y escritura | Cumplido | Cadenas `ALIN`, `MDT` y mezcla; enlaces rotos y grupos cerrados con aviso; el XDATA `MDT` se quita al modificar |
| RF-12 órdenes | Cumplido | Las 13, con los mensajes de tcpMDT; designación que no es elemento → aviso y nueva pregunta |
| RF-13 cuadros de Editar | Cumplido | «Alineaciones», «Edición de Curva», cuadro `_ag` con *Anterior/Siguiente*, suelto con el cuadro de la 056 |
| RF-14 a RF-18 | Cumplido | En pantalla y en la sonda (ver arriba) |
| RF-19 Convertir a Eje | Cumplido | Cuadro, selector, capa `EJE`, elementos borrados, `.EJE`; el informe de continuidad solo en la sonda (captura) |
| RF-20 en el sitio y un `U` | Cumplido | Manejadores conservados en la sonda y en pantalla; un solo `U` en pantalla tras *Editar* |
| RF-21 menú y ayuda | Cumplido | 13 entradas, panel «Editar alineaciones» con glifos Font-GIS, `ITAYUDA` y README |

## Diferencias declaradas con tcpMDT
- **Entidades:** se cambian en el sitio y siempre van en `EJE-ALINEACIONES` con sus colores (D-2). tcpMDT las vuelve a crear y a veces las deja en la capa actual.
- **Alineaciones tipadas:** no se guardan (D-3).
- **Edición de Curva con una sola clotoide:** IM-Terra da la solución correcta (D-4); tcpMDT dibujó un arco erróneo.
- **«Referencia» en *Desplazar*:** mueve todo el grupo (D-6); tcpMDT movió solo el primer elemento.
- **Agrupar:** además del aviso, lista los motivos de lo que no entra (D-10).
- **Anular en «Alineaciones»:** no cambia nada; tcpMDT recrea la entidad.
- **Clotoides de tcpMDT (`POLYLINE`):** al editarlas se sustituyen por `LWPOLYLINE` con otro manejador; las rectas y curvas conservan el suyo.

## Lo que no queda verificado
- **Sustituir** sin oráculo de tcpMDT (no se consiguió ejecutar en el Paso 0): validado solo por geometría.
- **Interoperabilidad:** que tcpMDT reconozca como grupo los elementos que IM-Terra ha modificado (llevan `ALIN` y ya no `MDT`).
- **Desagrupar** con «Seleccionar», el informe de continuidad de *Convertir a Eje* y la lista de motivos de *Agrupar* solo se han probado en la sonda, no en pantalla.
- **AutoCAD:** no se puede compilar aquí.
