# Validación 056 — Alineaciones ▸ Dibujo de elementos

**Fecha:** 05/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado»)

## Cómo se ha comprobado
- **Núcleo:**
  - 10 pruebas «Alineaciones 056» en `CoreTests`, con la geometría de entrada y los resultados de tcpMDT de §72 (`_pruebas\alineaciones_056\volcado.txt`).
  - Suite completa: **578 bien** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
- **CAD (sonda):** `ITPRUEBA056` en BricsCAD V25 minimizado (05/12/2026, con permiso de Samuel: «Sí, ambas»).
  - Primera pasada: 3 fallos. Uno real: las referencias recortadas no pasaban a la capa y el color de los elementos; corregido. Dos de la propia sonda: el umbral de clotoides de tcpMDT y un radio sin solución.
  - Segunda pasada: **todo correcto**.
  - `config.xml` y `paso0_056.dwg` sin cambios; capturas `pr056_*.png` revisadas.
- **Pantalla:** BricsCAD V25 con una copia de `alineaciones_056.dwg` (`_pruebas\alineaciones_056\pantalla\`), con rectas y arcos de prueba creados con el puente.
  - *Curva tangente a dos rectas* con *Flecha 5* → «Curva R=65.685 L=51.589» (tcpMDT: 65,685), las rectas recortadas en `EJE-ALINEACIONES` y verdes, y **un solo `U`** lo deja todo como estaba.
  - *Curva tangente* entre dos curvas con R 40: el cuadro «Tipo de Curva» con las 4 soluciones. Se eligió la tercera y se aceptó; las curvas se prolongan como en tcpMDT.
  - Paleta *Dibujar Alineaciones* con sus iconos y el cuadro de *Configuración* con vista previa (se canceló). Desde la paleta, *Clotoide Aislada*:
    - el parámetro 60 recalcula L 36 y el azimut de salida 111,459156;
    - *Invertir* da Az 311,459156, Re −100, Rs 0 y azimut de salida 300;
    - se abrieron los *Detalles* de la invertida;
    - *Aplicar* dibuja y vuelve a abrir el cuadro;
    - «<» del azimut designa en el dibujo.
  - *Clotoide-Curva-Clotoide* con las opciones por defecto → «Clotoide A=40 L=32, Curva R=50 L=7.27, Clotoide A=40 L=32».
  - *Tangente a Recta y Punto Final*: designar un arco repite «Seleccione una recta»; con la recta y un punto, una polilínea roja en `EJE-ALINEACIONES`.
  - Al acabar: `OSMODE` restaurado (14890), copia guardada en `_pruebas`, BricsCAD cerrado y `config.xml` restaurado (había guardado los últimos valores usados).
- Compila para BricsCAD V25 (*Completa*) e instalada. **AutoCAD no se puede compilar aquí.**

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 elemento | Cumplido | Recta, curva y clotoide 0 ↔ R iguales a `AxisElement` (1e-9); clotoide R1 ↔ R2 = tramo de la clotoide base (1e-9); invertir dos veces = el original |
| RF-2 detalles | Cumplido | Curva y clotoide de §72 a 0,001 m y 1e-6 gon (Te, Ts, O, V, B, TeV, VB, C, BM, Ac, Av, Atc; Ts, V, X, Y, X0, Y0, TC, TL, Tau, incR) |
| RF-3 aislados | Cumplido | Recta, curva (R/L/arco/azimut de salida) y clotoide (A/L/azimut de salida) de §72; validaciones de los límites |
| RF-4 curvas por puntos | Cumplido | Tres puntos: el `ARC` de tcpMDT (centro, R y ángulos). Origen y centro: el `ARC` de π/2 a π como tcpMDT, recorrido desde el origen (D-6) |
| RF-5 curva tangente a rectas | Cumplido | Los 6 datos → radios 50, 63,662, 52,263, 60,355, 65,685 y 135,327, con los recortes y los PK de tcpMDT; Flecha = sagita (D-7); rectas paralelas, curva que no cabe y punto sobre una recta |
| RF-6 curva entre recta/curvas | Cumplido | Todas las soluciones tangentes (0,001); cuadro de 4 soluciones en pantalla; la automática es la de los picks (D-4). **Sin oráculo de tcpMDT** |
| RF-7 recta entre curvas | Cumplido | La recta y los arcos recortados en π/2 como tcpMDT, con los PK (47,124 y 247,124) |
| RF-8 clotoides entre rectas | Cumplido | C-C-C: L 32, recortes y PK de tcpMDT; C-C: A 44,311 y recortes de tcpMDT (L = R·θ, RF-8 corregido) |
| RF-9 clotoides entre curvas | Cumplido con reservas | C-R-C: los puntos de tcpMDT a 0,001. Clotoide entre dos curvas: A y puntos **a la tolerancia de tcpMDT** (ver abajo). C-C entre curvas: otra raíz válida, no la de tcpMDT (D-4) |
| RF-10 clotoides tangentes | Cumplido con reservas | Tangente a recta y punto: Rs y A a 0,001 y final exacto; la recta no se agrupa (como tcpMDT). Tangente a recta y curva: **a la tolerancia de tcpMDT** |
| RF-11 encaje | Cumplido | Recortes y prolongaciones sin pasar de la circunferencia; cadena con PK desde 0 |
| RF-12 discretización | Cumplido | 33/37/51 vértices para L 32/36/49,19, como tcpMDT |
| RF-13 representación | Cumplido | `LINE` 3, `ARC` 2 y `LWPOLYLINE` 1 en `EJE-ALINEACIONES` (D-1); datos `ALIN` con manejadores 1005; se leen los 21 + 29 + 14 elementos de tcpMDT de `paso0_056.dwg` y sus rectas y curvas valen como referencias |
| RF-14 órdenes | Cumplido | 15 órdenes (D-2); `ITALINCURVA3P` pasa a `ITALINCURVATRESP` (las órdenes no llevan cifras) |
| RF-15 cuadros | Cumplido | Recta, curva y clotoide con «<», recálculo con Intro, *Aplicar*, *Detalles* e *Invertir* (P-4), vistos en pantalla con la clotoide |
| RF-16 paleta y configuración | Cumplido | Paleta con los 14 iconos; configuración con vista previa; *Modificar elementos* apagado probado en la sonda (D-5) |
| RF-17 selección | Cumplido | Designación no válida repite la pregunta (pantalla); `LINE`, `ARC`, polilínea de un tramo y elementos de tcpMDT |
| RF-18 resultado | Cumplido | Referencias cambiadas en el sitio con su manejador (P-3), en la capa y el color de los elementos; extremo ya unido → aviso y sin tocar (D-3); al recortar un elemento de tcpMDT se le quita el XDATA `MDT` (P-5); un solo `U` (pantalla) |
| RF-19 menú y ayuda | Cumplido | Menú *Alineaciones*: 15 entradas cubiertas (304 / 40 / 251); panel «Dibujar alineaciones» de 15 botones con glifos de Font-GIS; `ITAYUDA`; README; sección `Axis.AlignDraw` |
| RNF-1 a RNF-3 | Cumplido | Geometría en `IMTerra.Core`; una construcción ≤ 50 ms; clotoide de 2 km < 1 s; fuentes compartidas |

## Comparaciones solo a la tolerancia de tcpMDT (no a 0,001 m)
tcpMDT deja de iterar al llegar a su tolerancia; nuestra solución es exacta y se comprueba la condición geométrica a 1e-9.
- **Tangente a recta y curva:** con la A de tcpMDT (41,66098) el retranqueo es 0,99984, no 1. Nuestra A es 41,66270 y el recorte de la recta difiere **1,4 mm**.
- **Clotoide entre dos curvas:** A 70,1368 frente a 70,1375 y azimut a 0,0005 gon. Los centros de tcpMDT están a 0,0001 m de los de las curvas.
- **Tangente a recta y punto:** el radio de salida difiere en 2e-5.

## Diferencias declaradas con tcpMDT (decisiones aprobadas)
1. Clotoide como `LWPOLYLINE` y datos propios en `INGEMISUR_TCP`; no se escribe el XDATA `MDT` (D-1).
2. Las referencias se cambian en el sitio y conservan su manejador; tcpMDT las borra y las crea de nuevo (P-3).
3. Soluciones múltiples por los puntos de designación (D-4). En *C-C entre curvas* sale otra solución válida (A 43,946 / 58,594 frente a 55,516 / 74,021); la razón A1/A2 = R1/R2 es la de tcpMDT.
4. *Curva por origen y centro* se guarda recorrida desde el origen (D-6); tcpMDT parece guardarla al revés (sin verificar).

## Incidencias corregidas
- Las referencias recortadas se quedaban en su capa y color (sonda): ahora pasan a `EJE-ALINEACIONES` con el color del tipo, como en tcpMDT.
- La nota del cuadro de los aislados quedaba tapada por los botones (captura de la sonda).
- Las preguntas con opciones repetían el texto que BricsCAD ya añade (pantalla). Corregido después de la pasada: **el texto nuevo no se ha vuelto a ver en pantalla**.
- `MenuTests` exige órdenes sin cifras: `ITALINCURVATRESP`.

## Lo que no queda verificado
- **En pantalla no se recorrieron:**
  - *Recta Aislada*, *Curva Aislada*, *Curva por origen y centro*, *Curva por tres puntos* y *Recta entre curvas*;
  - *C-C entre rectas*, *C-R-C*, *C-C entre curvas*, *Clotoide entre dos curvas* y *Tangente a Recta y Curva*.

  Sí están en la sonda, con sus `Run…`, pero sin sus preguntas reales.
- **Sin oráculo de tcpMDT:** *Curva tangente* recta-curva y entre dos curvas, y *C-C entre curvas* en S. Solo se comprueban por tangencia.
- **AutoCAD:** sin compilar ni probar.
- **Interoperabilidad:** no se ha comprobado qué hace tcpMDT con los elementos dibujados por IM-Terra. Es previsible que los vea como `LINE`/`ARC` sueltos.
