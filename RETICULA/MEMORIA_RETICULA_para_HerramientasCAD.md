# MEMORIA TÉCNICA Y FUNCIONAL — RETICULA (marco de coordenadas en espacio papel)

**Destino:** conversación de Claude Code de *HerramientasCAD, INGEMISUR Terra* (aplicación en desarrollo).
**Objetivo de la integración:** que la aplicación tenga **exactamente la misma función** que la rutina AutoLISP `RETICULA.lsp`.
**Versión documentada:** RETICULA v6 (archivo único `RETICULA.lsp`, 791 líneas). **Redactado:** 2026-10-22.
**Autoría de la rutina:** INGEMISUR, S.L.

---

## 0. Cómo usar este documento

### Instrucciones para el Claude Code que reciba esto

1. Lee el documento entero antes de tocar código. **§3 es el contrato** (qué debe verse en el dibujo); **§4–§5 son el algoritmo**; **§6–§7 el estilo y las reglas de omisión**; **§8 los casos de prueba**.
2. La meta es reproducir **exactamente** lo que dibuja `RETICULA.lsp` (mismas marcas, textos, posiciones y reglas). **No rediseñes el aspecto**: cada detalle visual es resultado de decisiones del usuario tomadas a lo largo de seis iteraciones (§10).
3. **Antes de implementar**, inspecciona la aplicación y responde las preguntas de §12 (stack, API CAD, punto de enchufe). Si hay decisiones abiertas de §12 que cambian el diseño, plantéalas al usuario antes de escribir código.
4. Implementa un **núcleo geométrico sin dependencias CAD** (entrada: datos del viewport; salida: lista de líneas y textos) y valídalo con los vectores de §8 y con el port del Anexo A. Después añade el adaptador a la API CAD.
5. **No copies los rodeos propios de AutoLISP** (§9.2): `MSPACE`/`PSPACE`, `OSMODE`, particularidades de `getkword`, etc.
6. **Fuente de verdad:** `RETICULA.lsp`. Este documento se redactó a partir del código, no al revés. Si encuentras una discrepancia entre ambos, gana el código y avisa al usuario.

### Archivos que deben acompañar a este documento

| Archivo | Para qué |
|---|---|
| `RETICULA.lsp` | Código fuente vigente (verdad absoluta del comportamiento). Mapa de código en el Anexo B. |
| `Manual_RETICULA.md` / `.pdf` | Manual de usuario (el `.pdf` puede estar desactualizado respecto al `.md`). |
| `PRUEBA_LISP.dwg` | Dibujo de prueba del usuario con viewports a distintos giros: sirve para comparar la salida de la app con la del LISP. |

### Estado de verificación (leer con honestidad)

| Aspecto | Estado |
|---|---|
| Fórmulas de bordes, ejes y cruces con giro | **Verificadas fuera de AutoCAD** con un port en Python (Anexo A) contra una intersección recta-borde independiente: 15 ángulos (0°, 10°, 25°, 44°, 46°, 65°, 90°, 115°, 135°, 180°, 200°, 270°, −25°, −90°, −135°), **0 fallos**. Comprobado además que no se pierde ningún tick, que el giro y el centro se recuperan de las 3 esquinas y que las cruces quedan dentro del marco. |
| Port Python == LISP | **No comprobado ejecutando el LISP.** El port reproduce el código línea a línea, pero no se ha comparado con salida real de AutoCAD. |
| Probado por el usuario en AutoCAD | Vistas a 0°, 90° y una vista "N-25° E"; selección de viewport con `SELECTIONCYCLING` activo; bloqueo/borrado de capa; opción de bordes; marcas inclinadas; límite de cruces. |
| Implementado pero **sin confirmación explícita** del usuario | v6: etiquetas `X/Y ETRS89` fijas con anti-solape sobre las coordenadas cercanas; selección por contención del punto. |
| No probado | 180°/270°/ángulos negativos en AutoCAD real; vistas que no sean en planta; UCS de papel distinto de World; ventanas recortadas no rectangulares. |

---

## 1. Resumen ejecutivo

`RETICULA` dibuja, sobre **una ventana gráfica (viewport) de un layout** de AutoCAD, un **marco de coordenadas** de estilo cartográfico:

- **Marcas (ticks) y etiquetas de coordenada** en los bordes del viewport, a intervalos regulares (**paso**) en coordenadas de modelo.
- **Cruces interiores** (`+`) en cada intersección de la cuadrícula, en lugar de líneas completas (para no tapar la cartografía).
- **Dos etiquetas de eje** (`X ETRS89` / `Y ETRS89`) en esquinas opuestas.
- Funciona con **cualquier giro de la vista** (norte arriba, 90°, ángulos arbitrarios): las etiquetas muestran siempre la coordenada correcta, el texto permanece horizontal y las marcas/cruces se inclinan con la cuadrícula.
- Todo se crea en la capa `MARCO COORDENADAS`, que queda **bloqueada** al terminar. Un segundo comando la desbloquea y la vacía.

Lo difícil, y donde está casi todo el valor, es el **tratamiento del giro** (§4) y las **reglas de omisión/anti-solape** (§7).

---

## 2. Contexto y motivación

- **Dominio:** planos de ingeniería/cartografía en AutoCAD, modelo en **metros** (coordenadas proyectadas; los ejemplos del usuario son UTM ETRS89: X ≈ 5xx.xxx, Y ≈ 4.1xx.xxx) y presentación en **espacio papel** (unidades de papel = mm: texto de altura 2).
- **Problema:** el plano debe mostrar un marco de coordenadas en los márgenes del viewport. Hacerlo a mano es lento y se rompe al cambiar escala o giro.
- **Giro de vista:** el usuario gira a menudo la vista del viewport (`MVSETUP`, 90° o ángulos arbitrarios como "N-25° E"), de modo que el norte **no** apunta arriba. Entonces el borde superior del marco ya no muestra X sino Y (o una mezcla), y esto debe resolverse automáticamente.
- **Por qué cruces y no rejilla completa:** la rejilla completa taparía el contenido del plano. Una cruz pequeña (±2 ud) en cada intersección basta para leer coordenadas sin ensuciar.
- **Por qué se bloquea la capa:** las cruces son **líneas sueltas** (no bloques) y es fácil moverlas o borrarlas por error en espacio papel.

---

## 3. Contrato funcional (lo que ve el usuario)

### 3.1 Comandos

| Comando | Efecto |
|---|---|
| `RETICULA` | Pide viewport, paso y bordes; dibuja la retícula; bloquea la capa. |
| `BORRARETICULA` | Desbloquea la capa `MARCO COORDENADAS` y **borra todos sus objetos**. Sin confirmación. |

### 3.2 Flujo de `RETICULA`

1. **Precondición:** estar en un layout (`TILEMODE = 0`). Si no, aviso y salida.
2. **Seleccionar el viewport:** un clic en **cualquier punto interior** del viewport deseado (no hace falta precisión ni designar el borde; no hay que pulsar Enter). Si el punto no cae en ninguna ventana, se vuelve a pedir. *(Origen: rutina `AUTOESC`.)*
3. **Información** (solo informativa): escala, giro detectado, extensión X/Y visible.
4. **Paso** (**obligatorio, sin valor por defecto**): `100`, `200`, `500`, `1000`/`1.000`, `2000`/`2.000`, `5000`/`5.000`, `Personalizado` (pide un real positivo) o cualquier número. Vacío o ≤ 0 → se vuelve a pedir.
5. **Bordes a marcar:** `Ambos` (por defecto) / `Horizontal` (bordes superior + inferior) / `Vertical` (bordes izquierdo + derecho). La opción se refiere a la **orientación del borde en papel**, no a la coordenada de modelo (así es inequívoca con la vista girada). Cruces y etiquetas de eje se dibujan siempre.
6. **Aviso** si el número estimado de marcas supera 80 en algún eje: `[Si/No] <Si>`; solo `No` cancela.
7. Se dibuja, se bloquea la capa, se regenera y se imprime un resumen.

### 3.3 Salidas

- **Entidades:** `LINE` (marcas y brazos de cruz) y `TEXT` (coordenadas y etiquetas de eje), todas en la capa `MARCO COORDENADAS`, en el **espacio papel del layout** actual.
- **Capa:** si no existe se crea (color 7, línea continua). Si existe, se **desbloquea** antes de dibujar y se **vuelve a bloquear** al final.
- **Mensaje final:**

```
Reticula creada (v6):
  Paso      : 5.000 m
  Bordes    : Ambos
  Ticks sup : 12
  Ticks izq : 8
  Etiquetas : X ETRS89 (sup-der) / Y ETRS89 (inf-izq)
  Capa      : MARCO COORDENADAS (BLOQUEADA)
  (Ejecuta BORRARETICULA para desbloquear y eliminarla)
```

### 3.4 Qué se dibuja (vista esquemática, giro 0°)

```
                 coordenada sup.: texto CENTRADO, línea base a +2 del borde        X ETRS89  ← sup-der
                                                                                   (derecha-medio, +3 sobre el vértice)
              533.500       534.000       534.500       ...
   ┌───────────────┴─────────────┴─────────────┴──────────────────────────────┐
 4.106.000 ─┤                                                                 │   marcas sup./izq.: 1 FUERA + 3 DENTRO
 ↑ texto    │         +             +             +             +             │   marcas inf./der.: 0.2 FUERA + 0.4 DENTRO
 derecha-   │                                                                 │   cruces: ±2 ud, giradas con la vista
 medio,     │         +             +             +             +             │
 a −2 del   │                                                                 │
 borde  4.105.500 ─┤                                                          │
   └───────────────┬─────────────┬─────────────┬──────────────────────────────┘
 Y ETRS89          (marcas cortas sin texto)
 (inf-izq, derecha-inferior, a −2 horizontal del vértice)
```

Elementos y reglas (valores en §6):

| Elemento | Dónde | Geometría | Texto |
|---|---|---|---|
| Marca **primaria** | Bordes superior e izquierdo | 1 ud hacia fuera + 3 hacia dentro | Coordenada, **horizontal**, formato `1.234.567` |
| Marca **secundaria** | Bordes inferior y derecho | 0.2 fuera + 0.4 dentro | Ninguno |
| Cruz | Cada intersección (múltiplos **absolutos** del paso) dentro del viewport | Dos brazos de ±2 ud siguiendo los ejes del modelo | Ninguno |
| Etiqueta de eje | Esquinas sup-der e inf-izq (**siempre las dos**) | Posición fija | `X ETRS89` / `Y ETRS89` según giro |

---

## 4. Modelo geométrico

### 4.1 Datos de entrada del viewport

| Símbolo | Significado | Origen en AutoCAD (grupo DXF) |
|---|---|---|
| `ps_cx, ps_cy` | Centro del viewport en papel | 10 |
| `ps_w, ps_h` | Ancho y alto del viewport en papel | 40, 41 |
| `ms_h` | Alto de la vista en unidades de modelo | 45 |
| `ms_cx, ms_cy` | Centro de la vista en modelo **(WCS)** | **Ver §4.3**: no se toma del grupo 12 |
| `θ` | Giro de la vista (rad, antihorario) | **Se deduce de las esquinas reales (§4.3)**, no de 51 |
| `vp_id` | Número de viewport | 69 (el 1 es el "viewport de papel" y se descarta) |

Derivados:

```
sc    = ps_h / ms_h          (unidades de papel por unidad de modelo)
ms_w  = ps_w / sc
x1 = ps_cx − ps_w/2 ; x2 = ps_cx + ps_w/2          (marco del viewport en papel)
y1 = ps_cy − ps_h/2 ; y2 = ps_cy + ps_h/2
```

> **Aviso:** el LISP imprime `Escala : 1:N` con `N = 1/sc`. Eso es "unidades de modelo por unidad de papel", **no** la escala cartográfica (con papel en mm y modelo en m, 1:50 impreso equivale a 1:50.000). Es solo informativo; la app debe calcular y mostrar la escala correctamente.

### 4.2 Convención de giro y transformación modelo → papel

`θ` se define de forma **no ambigua** así: la vista es el modelo girado **θ antihorario** sobre la hoja.

```
dx  = X − ms_cx          dy = Y − ms_cy
psx = ps_cx + sc·( dx·cosθ − dy·sinθ )
psy = ps_cy + sc·( dx·sinθ + dy·cosθ )
```

Inversa (papel → modelo):

```
dx = ( (psx−ps_cx)·cosθ + (psy−ps_cy)·sinθ ) / sc
dy = (−(psx−ps_cx)·sinθ + (psy−ps_cy)·cosθ ) / sc
```

Consecuencias: `θ = 0` → norte arriba. Con `θ = 90°`, **el este queda arriba y el norte a la izquierda**: el borde superior muestra Y *decreciente* de izquierda a derecha y el izquierdo muestra X creciente de abajo arriba (§8). Los ejes del modelo se proyectan en papel como:

```
eje X del modelo  →  ( cosθ,  sinθ )
eje Y del modelo  →  (−sinθ,  cosθ )
```

> No se establece aquí relación alguna con el ángulo que el usuario teclea en `MVSETUP`: el signo de esa convención es justo lo que dio problemas y se evitó deduciendo `θ` de la geometría real (§4.3).

### 4.3 Obtención de `θ` y del centro del modelo (lo más delicado)

**Método del LISP (comportamiento de referencia):**

1. Entrar al espacio modelo (`MSPACE`) y activar el viewport elegido (`CVPORT = vp_id`).
2. Tomar tres esquinas del viewport **en papel (PSDCS)**: `BL = (x1,y1)`, `BR = (x2,y1)`, `TL = (x1,y2)`.
3. Pasarlas a **WCS de modelo** con `trans`: `PSDCS(3) → DCS(2) → WCS(0)`.
4. Con `u = BR − BL` y `v = TL − BL` (vectores **en modelo**):

```
θ      = atan2( −u_y , u_x )
ms_cx  = BL_x + 0.5·u_x + 0.5·v_x         ← centro REAL del modelo (sustituye al grupo 12)
ms_cy  = BL_y + 0.5·u_y + 0.5·v_y
```

5. Volver a espacio papel (`PSPACE`).

Comprobado con el port: construyendo las esquinas a partir de un `θ` y un centro conocidos y aplicando este paso, se recuperan ambos para todos los ángulos probados.

**Por qué no se usa DXF 51 / DXF 12 directamente:** con ellos el resultado salía como sin giro o con el signo invertido. **La causa exacta no se llegó a diagnosticar**; hipótesis razonables: convención de signo de 51 y que el grupo 12 es un punto en **DCS** (relativo al objetivo de la vista), no en WCS. Por eso el LISP calcula las esquinas reales y descarta ambos. El LISP conserva un *respaldo* con DXF 51 (`θ_efectivo = −DXF51`, centro = grupo 12) que **nunca se validó**: no replicarlo.

**Recomendación para la app:** el rodeo `MSPACE`/`CVPORT` es un apaño de AutoLISP (ver §9.2). Si la API de la app permite construir la matriz DCS→WCS del viewport (dirección de vista, objetivo, giro, centro de vista, altura de vista), **úsala y deriva `θ` y el centro de forma directa**, pero **valida el signo con la regla de las 3 esquinas** (aplicar `atan2(−u_y, u_x)` a las esquinas obtenidas) y con los vectores de §8. Si hay duda de signo, el criterio de aceptación es: *`θ` y centro deben coincidir con los que da el método de las esquinas*.

> Se asume **vista en planta** (dirección de vista = Z). Con vistas 3D no hay garantías.

### 4.4 Rango visible en modelo y rango de iteración

El viewport girado cubre en modelo un rectángulo girado; se itera sobre su **caja envolvente alineada con los ejes**:

```
bx = ms_w/2·|cosθ| + ms_h/2·|sinθ|          by = ms_w/2·|sinθ| + ms_h/2·|cosθ|
X ∈ [ms_cx − bx , ms_cx + bx]               Y ∈ [ms_cy − by , ms_cy + by]
```

Las cuadrículas son los **múltiplos absolutos** del paso (origen en 0, no relativo al viewport). Primer valor: `ceil_mult(min, paso)` = mínimo múltiplo ≥ min (con tolerancia 1e-9); se itera hasta `max + 1e-6`.

### 4.5 ¿Qué eje va en cada borde? (`xVert`)

```
xVert = ( |cosθ| ≥ |sinθ| )
```

| | `xVert = T` (θ ≈ 0°/180°) | `xVert = F` (θ ≈ 90°/270°) |
|---|---|---|
| Bordes **superior/inferior** iteran… | **X** | **Y** |
| Bordes **izquierdo/derecho** iteran… | **Y** | **X** |
| Etiqueta de eje sup-der | `X ETRS89` | `Y ETRS89` |
| Etiqueta de eje inf-izq | `Y ETRS89` | `X ETRS89` |

Idea: el borde superior marca la familia de líneas de cuadrícula **más verticales** en papel; el izquierdo, la **más horizontal**. En θ = 45° exacto, `xVert = T` (por el `≥`). **Hay una discontinuidad en ±45° y ±135°** (el eje de cada borde cambia de golpe): es intencionado y está probado (44° vs 46° en §8).
Además, con `xVert = T` se garantiza `|cosθ| ≥ 0.707` y con `F`, `|sinθ| > 0.707`, así que **las divisiones de §4.6 nunca son por ~0**.

### 4.6 Posición de cada marca sobre el borde

Para el valor de cuadrícula `a` (borde horizontal, `B = y2` o `y1`) o `b` (borde vertical, `C = x1` o `x2`):

```
Borde horizontal (psx de la marca):
  xVert:  psx = ps_cx + sc·(a − ms_cx)/cosθ − (B − ps_cy)·sinθ/cosθ        (a es una X)
  si no:  psx = ps_cx + (B − ps_cy)·cosθ/sinθ − sc·(a − ms_cy)/sinθ        (a es una Y)

Borde vertical (psy de la marca):
  xVert:  psy = ps_cy + sc·(b − ms_cy)/cosθ + (C − ps_cx)·sinθ/cosθ        (b es una Y)
  si no:  psy = ps_cy + sc·(b − ms_cx)/sinθ + (ps_cx − C)·cosθ/sinθ        (b es una X)
```

La marca existe **solo si** la posición cae dentro del tramo del borde (`x1 ≤ psx ≤ x2` o `y1 ≤ psy ≤ y2`, inclusivo). Estas fórmulas son exactamente la **intersección de la recta de cuadrícula con la recta del borde**; **verificado** que coinciden con una intersección geométrica genérica (Anexo A). Se puede implementar cualquiera de las dos formas, siempre que el resultado sea el mismo.

### 4.7 Dirección de las marcas y de los brazos de las cruces

- **Cruz** en `(X,Y)` con centro papel `c = m2p(X,Y)`: brazo X de `c − ARM·(cosθ, sinθ)` a `c + ARM·(cosθ, sinθ)`; brazo Y de `c + ARM·(sinθ, −cosθ)` a `c − ARM·(sinθ, −cosθ)`. A 0° son horizontal/vertical.
- **Marcas del marco (desde v3):** no son ortogonales al borde sino **paralelas a la línea de cuadrícula que las genera**, para que acompañen a las cruces y no haya efecto "desacompasado" en vistas giradas. Dirección de la línea:
  - bordes sup/inf: `xVert ? (−sinθ, cosθ) : (cosθ, sinθ)`
  - bordes izq/der: `xVert ? (cosθ, sinθ) : (−sinθ, cosθ)`
- **Construcción de la marca** (`RETICULA-mark`): con la normal exterior del borde `n` (sup `(0,1)`, inf `(0,−1)`, izq `(−1,0)`, der `(1,0)`), se orienta la dirección `d` para que `d·n ≥ 0` (si `d·n < 1e-6`, usar `n`). La marca va de `c + lout·d` (fuera) a `c − lin·d` (dentro). **Las longitudes se miden a lo largo de la línea inclinada.**
- **El texto no se inclina:** siempre horizontal.

---

## 5. Algoritmo completo (pseudocódigo)

```
RETICULA():
  exigir layout (TILEMODE=0)
  vp  ← viewport que CONTIENE el punto clicado           (§9.1: contención, menor área, descartar vp_id=1)
  leer ps_c, ps_w, ps_h, ms_h
  (θ, ms_c) ← giro y centro desde las 3 esquinas reales   (§4.3)
  validar ps_w, ps_h, ms_h no nulos
  derivar sc, ms_w, x1,y1,x2,y2, caja envolvente en modelo, xVert, direcciones tA/tB
  cross_mrg ← CROSS_ARM · max(|cosθ|, |sinθ|)

  # etiquetas de eje: posición FIJA; se calculan ANTES de los bucles porque
  # las etiquetas de coordenada deben comparar contra su caja
  tr_txt ← (xVert ? "X " : "Y ") + ETRS_TXT              # borde superior
  bl_txt ← (xVert ? "Y " : "X ") + ETRS_TXT              # borde izquierdo
  tr_box ← caja(x2 − TR_H , y2 + TR_V , ancho(tr_txt), TX_H, just=derecha-medio)
  bl_box ← caja(x1 − BL_H , y1 + BL_V , ancho(bl_txt), TX_H, just=derecha-inferior)

  mostrar escala / giro / extensión
  paso   ← pedir paso (obligatorio)
  bordes ← pedir {Ambos|Horizontal|Vertical}   (defecto Ambos)
  si estimación_marcas_X > 80 o _Y > 80: preguntar continuar (solo "No" cancela)
  crear capa si no existe; si existe, desbloquearla

  LOOP A  (si bordes ∈ {Ambos, Horizontal}):   # superior (primario) + inferior (secundario)
    para a en múltiplos del paso de (xVert ? X : Y):
      px ← posición en borde superior (§4.6)
      si x1 ≤ px ≤ x2:
         marca(px,y2, dir tA, normal (0,1), OUT=1, IN=3)
         t ← formato(a) ; w ← ancho(t)
         si (px − w/2 ≥ x1) y (px + w/2 ≤ x2) y NO solapa(caja_centrada_base(px,y2+2,w), tr_box, GAP):
              texto(t, (px, y2+2), altura 2, centro/línea-base)
         cnt_sup++                                    # cuenta marcas, con o sin texto
      px ← posición en borde inferior
      si x1 ≤ px ≤ x2:  marca(px,y1, dir tA, normal (0,−1), OUT=0.2, IN=0.4)

  LOOP B  (si bordes ∈ {Ambos, Vertical}):     # izquierdo (primario) + derecho (secundario)
    para b en múltiplos del paso de (xVert ? Y : X):
      py ← posición en borde izquierdo
      si y1 ≤ py ≤ y2:
         marca(x1,py, dir tB, normal (−1,0), OUT=1, IN=3)
         t ← formato(b) ; w ← ancho(t)
         si (py − TX_H/2 ≥ y1) y (py + TX_H/2 ≤ y2) y NO solapa(caja_derecha_medio(x1−2,py,w), bl_box, GAP):
              texto(t, (x1−2, py), altura 2, derecha/medio)
         cnt_izq++
      py ← posición en borde derecho
      si y1 ≤ py ≤ y2:  marca(x2,py, dir tB, normal (1,0), OUT=0.2, IN=0.4)

  CRUCES (siempre):
    para Y en múltiplos del paso en [my_min, my_max]:
      para X en múltiplos del paso en [mx_min, mx_max]:
        c ← m2p(X,Y)
        si x1 < c.x − mrg  y  c.x + mrg < x2  y  y1 < c.y − mrg  y  c.y + mrg < y2:   # estrictos
            dibujar los dos brazos (§4.7)

  ETIQUETAS DE EJE (siempre las dos, posición fija):
    texto(tr_txt, (x2 − TR_H, y2 + TR_V), derecha/medio)
    texto(bl_txt, (x1 − BL_H, y1 + BL_V), derecha/inferior)

  bloquear capa ; regenerar ; mostrar resumen

BORRARETICULA():
  si la capa existe: desbloquear ; borrar TODOS los objetos de la capa ; informar cuántos
```

---

## 6. Especificación visual y de estilo

Todas las medidas en **unidades de papel** (mm en los dibujos del usuario).

### 6.1 Constantes

| Constante | Valor | Significado |
|---|---|---|
| `TX_H` | 2.0 | Altura de todos los textos |
| `TICK_OUT` / `TICK_IN` | 1.0 / 3.0 | Marca primaria (borde sup. e izq.): hacia fuera / hacia dentro |
| `TICK_SM_OUT` / `TICK_SM_IN` | 0.2 / 0.4 | Marca secundaria (borde inf. y der.) |
| `TX_X_OUT` | 2.0 | Anclaje del texto superior: **2 sobre el borde = 1 ud tras la punta exterior de la marca** |
| `TX_Y_OUT` | 2.0 | Anclaje del texto izquierdo: 2 a la izquierda del borde |
| `CROSS_ARM` | 2.0 | Semilongitud de cada brazo de cruz (cruz total 4 ud) |
| `ETRS_TXT` | `"ETRS89"` | Sistema de coordenadas; se antepone `X ` o `Y ` |
| `ETRS_TR_H` / `ETRS_TR_V` | 0.0 / 3.0 | Etiqueta sup-der respecto al vértice |
| `ETRS_BL_H` / `ETRS_BL_V` | 2.0 / 0.0 | Etiqueta inf-izq respecto al vértice |
| `ETRS_GAP` | 1.0 | Holgura de seguridad del anti-solape |

Convención de los `H/V` de las etiquetas de eje: **H > 0 desplaza hacia la izquierda; V > 0 hacia arriba** (en ambas). La etiqueta sup-der va a V = 3 (1 ud más arriba que las coordenadas, que están a 2) para no pisarlas.

### 6.2 Textos: justificación

Se usan los códigos de justificación de AutoCAD (DXF 72 horizontal, 73 vertical). El punto de inserción y el de alineación son el **mismo punto**.

| Texto | Punto | Horizontal (72) | Vertical (73) |
|---|---|---|---|
| Coordenada, borde **superior** | `(psx, y2 + 2)` | 1 = centro | 0 = línea base |
| Coordenada, borde **izquierdo** | `(x1 − 2, psy)` | 2 = derecha | 2 = medio |
| Etiqueta de eje **sup-der** | `(x2 − 0, y2 + 3)` | 2 = derecha | 2 = medio |
| Etiqueta de eje **inf-izq** | `(x1 − 2, y1 + 0)` | 2 = derecha | 1 = inferior |

Estilo de texto `ARIAL` (debe existir en el dibujo). Todos horizontales.

### 6.3 Formato de la coordenada

Entero con **separador de miles `.`** y signo `-` si procede: `500000 → 500.000`, `1000000 → 1.000.000`, `-1000000 → -1.000.000`, `0 → 0`. El valor se **trunca a entero** (`fix`): ver limitaciones (§11).

### 6.4 Capa y entidades

- Capa `MARCO COORDENADAS`: color 7, tipo de línea Continuous. **Bloqueada** al terminar (bit 4 del grupo DXF 70).
- `LINE` y `TEXT` con color/tipo de línea *por capa*; sin grosor de línea fijado.

---

## 7. Reglas de omisión y anti-solape (consolidado)

| Elemento | Se omite cuando… | Qué se conserva |
|---|---|---|
| **Marca** (cualquier borde) | La intersección de la línea con el borde cae fuera del tramo del borde | — (no existe) |
| **Texto de coordenada, borde superior** | Su caja se sale por la izquierda/derecha del viewport, **o** su caja (con holgura `GAP`) solapa la caja de la etiqueta de eje sup-der | **La marca**, siempre |
| **Texto de coordenada, borde izquierdo** | Su caja se sale por arriba/abajo del viewport, **o** su caja (con holgura `GAP`) solapa la caja de la etiqueta de eje inf-izq | **La marca**, siempre |
| **Cruz** | Su caja envolvente (`±cross_mrg`) **toca o rebasa** el marco (comparación **estricta**) | — |
| **Etiqueta de eje** | **Nunca** se omite ni se mueve | — |

Puntos clave de la política anti-solape (v6):

- La **posición de las etiquetas de eje es fija** y siempre se dibujan las dos de la diagonal. **No** hay prioridad ni reubicación (así era en v5: par diagonal o, si chocaba, solo la superior-izquierda; el usuario lo sustituyó).
- Quien **cede** es la **etiqueta de coordenada** cercana a la esquina: pierde el texto pero conserva la marca.
- Cada etiqueta de coordenada solo se compara con **su** esquina: el borde superior con `tr_box`, el izquierdo con `bl_box`. (Las otras combinaciones están a una altura de viewport de distancia y no pueden chocar.)
- Solape entre cajas `a`, `b` con holgura `g`: `a.x1−g < b.x2 ∧ a.x2+g > b.x1 ∧ a.y1−g < b.y2 ∧ a.y2+g > b.y1`.
- Las cajas dependen de la **anchura real del texto** (el LISP la mide con `textbox` y la fuente ARIAL; si falla, estima `n_caracteres · altura · 0.62`). Ver §11 sobre la fiabilidad del estimador.
- Caja de un texto con justificación horizontal `jh` y vertical `jv` en `(px,py)`, anchura `w`, altura `h`: `x ∈ [px, px+w]` si izq, `[px−w/2, px+w/2]` si centro, `[px−w, px]` si derecha; `y ∈ [py−h/2, py+h/2]` si medio, `[py, py+h]` en otro caso.

---

## 8. Casos de prueba de referencia

> **Procedencia:** generados con el port Python del Anexo A (verificado en autoconsistencia, §0). **No** se han contrastado con salida real de AutoCAD. Recomendado: ejecutar `RETICULA.lsp` sobre `PRUEBA_LISP.dwg` y comparar.
> Para que el cálculo de omisión de texto sea reproducible se usó una anchura **estimada** `0.62·h·n_caracteres`; con las métricas reales de la fuente las omisiones pueden variar. **Las posiciones de marcas, cruces, ejes y textos no dependen de la fuente.**
>
> **Convención numérica de este apartado:** los decimales llevan **punto** (`33.705` es 33 y 705 milésimas). Las etiquetas de coordenada se escriben **entre comillas** porque llevan punto como separador de miles (`"534.000"` es la cadena de texto del dibujo). En las tablas, `"etiqueta" @ psx` significa "texto `etiqueta` colocado en esa coordenada de papel".

**Parámetros comunes:** centro papel `(200, 150)`, `ps_w = 360`, `ps_h = 240` → marco `x∈[20, 380]`, `y∈[30, 270]`; centro modelo `(535000, 4105000)`; `ms_h = 2400` → `sc = 0.1` (1 ud papel = 10 ud modelo), `ms_w = 3600`; **paso = 500**; bordes = `Ambos`.

### 8.1 θ = 0°

`xVert = T`. Caja modelo: X∈[533200, 536800], Y∈[4103800, 4106200].

| Borde superior (`"etiqueta" @ psx`) | Borde izquierdo (`"etiqueta" @ psy`) |
|---|---|
| `"533.500"` @ 50, `"534.000"` @ 100, `"534.500"` @ 150, `"535.000"` @ 200, `"535.500"` @ 250, `"536.000"` @ 300, `"536.500"` @ 350 | `"4.104.000"` @ 50, `"4.104.500"` @ 100, `"4.105.000"` @ 150, `"4.105.500"` @ 200, `"4.106.000"` @ 250 |

7 marcas arriba, 5 a la izquierda, **35 cruces**. Etiquetas: sup-der `"X ETRS89"`, inf-izq `"Y ETRS89"`. Primera marca superior: `(50, 271)–(50, 267)`. La cruz del centro `(535000, 4105000)` cae en `(200, 150)`.

### 8.2 θ = 90°

`xVert = F`. `cosθ = 0`, `sinθ = 1`. Caja modelo: X∈[533800, 536200], Y∈[4103200, 4106800].

| Borde superior (valores de **Y**, decrecen hacia la derecha) | Borde izquierdo (valores de **X**, crecen hacia arriba) |
|---|---|
| `"4.103.500"` @ 350, `"4.104.000"` @ 300, `"4.104.500"` @ 250, `"4.105.000"` @ 200, `"4.105.500"` @ 150, `"4.106.000"` @ 100, `"4.106.500"` @ 50 | `"534.000"` @ 50, `"534.500"` @ 100, `"535.000"` @ 150, `"535.500"` @ 200, `"536.000"` @ 250 |

7 + 5 marcas, **35 cruces**. Etiquetas: sup-der `"Y ETRS89"`, inf-izq `"X ETRS89"`. Primera marca superior: `(350, 271)–(350, 267)`.

### 8.3 θ = 25°

`xVert = T`. `cosθ = 0.906308`, `sinθ = 0.422618`. Caja modelo: X∈[532861.504, 537138.496], Y∈[4103151.718, 4106848.282].
Esquinas del viewport en modelo: BL `(532861.504, 4104673.144)`, BR `(536124.212, 4103151.718)`, TL `(533875.788, 4106848.282)`, TR `(537138.496, 4105326.856)` → de ellas `atan2(−u_y, u_x) = 25.000°`.

| Borde superior (`"etiqueta" @ psx`) | Borde izquierdo (`"etiqueta" @ psy`) |
|---|---|
| `"534.000"` @ 33.705, `"534.500"` @ 88.874, `"535.000"` @ 144.043, `"535.500"` @ 199.212, `"536.000"` @ 254.381, `"536.500"` @ 309.550, `"537.000"` @ 364.719 *(separación 55.169 = 50/cos25°)* | `"4.105.000"` @ 66.065, `"4.105.500"` @ 121.234, `"4.106.000"` @ 176.402, `"4.106.500"` @ 231.571 |

7 marcas arriba, 4 a la izquierda, **33 cruces**. Etiquetas: `"X ETRS89"` / `"Y ETRS89"`.

Geometría exacta de algunos elementos (tolerancia recomendada ~1e-4):

- Marca superior de `X = 535000`: cruce con el borde en `(144.0431, 270)`; extremos `(143.6205, 270.9063)` y `(145.3109, 267.2811)` (la marca va **inclinada**, 1 fuera y 3 dentro medidos a lo largo de la línea).
- Marca izquierda de `Y = 4105000`: cruce `(20, 66.0646)`; extremos `(19.0937, 65.6420)` y `(22.7189, 67.3325)`.
- Cruz en modelo `(535500, 4105500)`: centro `(224.1845, 216.4463)`, `cross_mrg = 1.8126`; brazo X `(222.3719, 215.6011)–(225.9971, 217.2915)`; brazo Y `(225.0297, 214.6337)–(223.3392, 218.2589)`.
- La cruz de modelo `(536000, 4106000)` cae en `(248.37, 282.89)`: **fuera** del marco → no se dibuja.

### 8.4 Casos límite que la implementación debe superar

| Caso | Qué comprobar |
|---|---|
| θ = 44° vs 46° | Cambia el eje de cada borde y las etiquetas de eje (`X↔Y`) de golpe. A 44° `xVert = T`; a 46° `xVert = F`. |
| θ = 45° exacto | `xVert = T` (por `≥`). |
| θ = 180°, 200°, 270°, −25°, −90°, −135° | Fórmulas correctas con `cos` o `sin` negativos; los valores de un borde pueden decrecer de izquierda a derecha. Pasaron la verificación del port. |
| Marca justo en el vértice | Comparaciones de pertenencia al borde **inclusivas** (`≤`); recomendable una tolerancia ~1e-9 para evitar parpadeo por redondeo. |
| Cruz tangente al marco | **No** se dibuja (comparación estricta). |

---

## 9. Qué replicar y qué no

### 9.1 Replicar exactamente (comportamiento observable)

- Todo lo de §3, §6 y §7: posiciones, longitudes, justificaciones, formato de número, capa, bloqueo, reglas de omisión.
- **Selección del viewport por contención** (como `AUTOESC`): el punto del usuario se compara con el rectángulo de cada viewport del layout actual (centro, ancho, alto, con tolerancia 0.1), se **descarta el viewport de papel** (id 1) y si hay varios anidados/solapados se toma el de **menor área**. Las ventanas recortadas no rectangulares se tratan por su rectángulo envolvente.
- Cruces y etiquetas de eje se dibujan **siempre**; la opción de bordes solo afecta a las marcas del marco.
- Las marcas se **cuentan** aunque su texto se omita (`Ticks sup/izq`).

### 9.2 NO replicar (rodeos de AutoLISP)

| Rodeo en el LISP | Por qué existe | En la app |
|---|---|---|
| `MSPACE` + `setvar CVPORT` + `PSPACE` | `trans` desde PSDCS exige tener activo el viewport en espacio modelo | Calcular la transformación con la API/matemática, sin cambiar de espacio (§4.3) |
| `OSMODE` a 0 durante el prompt y restaurado | Que el refine de objeto no desvíe el punto clicado | Depende de la UI de la app |
| `getkword` con corchetes limpios y aclaración fuera | Los paréntesis dentro de `[...]` rompen los botones de palabra clave de AutoCAD | Solo afecta si hay prompt de línea de comandos |
| `textbox` con respaldo `0.62·h·n` | Medir el ancho del texto en LISP | Usar la métrica real de la fuente de la app |
| `REGEN` final | Refrescar la vista | Según la API |
| Respaldo DXF 51 | Plan B si falla `trans` | **No replicar** (nunca se validó) |

---

## 10. Historial y decisiones (por qué es como es)

| Versión | Cambio | Motivo / decisión del usuario |
|---|---|---|
| v1 | Base: marcas y etiquetas en 4 bordes, cruces, miles, paso | Rutina para marcar coordenadas X/Y en la ventana gráfica |
| v2 | **Soporte de giro** de vista | El usuario gira la vista con `MVSETUP`; los ejes deben invertirse y el formato conservarse "independientemente de los ejes" |
| v3 | Capa bloqueada al acabar; marcas inclinadas con la cuadrícula | Las cruces son líneas sueltas y se tocan por error; en vistas giradas las marcas ortogonales con cruces girando se veían "desacompasadas" |
| v4 | Omitir texto que se sale; no dibujar cruces que tocan el marco | Cruz asomando fuera en la vista N-25° E, coordenada 522.500 / 4.097.500 |
| v5 | Etiquetas "(ETRS89)"; opción de bordes; selección con un clic; capa `MARCO COORDENADAS` | Identificar el sistema; etiquetar solo un eje; evitar el Enter |
| v6 | Archivo único `RETICULA.lsp` (historial dentro del LISP); picker por contención como `AUTOESC`; etiquetas `X/Y ETRS89` siempre en diagonal con identificación del eje; anti-solape conservado | Poder actualizar arrastrando el archivo sin recargar `APPLOAD`; no tener que apuntar al borde; abandonar la lógica de prioridad |

### Callejones sin salida (para no repetirlos)

1. **DXF 51 + grupo 12 + fórmula de signo "a ojo"** → etiquetas incorrectas con giro. Se intentó corregir el signo (`st = −sin`) sin éxito.
2. **`setvar "CVPORT"` desde espacio papel** → error `Parámetro de variable de AutoCAD rechazado`. Hay que entrar antes en espacio modelo.
3. **`(vl-catch-all-apply 'command …)`** → `función errónea: COMMAND`; hay que envolver `command` en un `lambda`.
4. **Selección con `entsel`/`ssget ":S"`** → obligaba a apuntar al borde, pedía Enter, y chocaba con `SELECTIONCYCLING` (el usuario lo tiene activo para ciclar hasta el viewport; en otros casos hay una polilínea que delinea la ventana encima del viewport). Desactivar `SELECTIONCYCLING` a mano se descartó por frágil (qué pasa con `Esc`, restauraciones…). **Solución final y más ligera:** `getpoint` + contención.
5. **Texto entre paréntesis dentro de `[...]` de un prompt de palabras clave** → los botones insertaban un guion. Corchetes limpios y la aclaración aparte.
6. **Priorizar la posición de la etiqueta de eje** (v5) → sustituido en v6 por posición fija + anti-solape sobre las coordenadas.

### Preferencia general del usuario

Prefiere soluciones **ligeras y robustas** a soluciones con muchos pasos o estados que restaurar. Ante dos caminos, elegir el que tenga menos piezas móviles.

---

## 11. Limitaciones y comportamientos conocidos del original

Honestidad sobre lo que **no** es perfecto (decidir caso a caso si la app lo replica o lo mejora):

1. **Paso entero.** Las etiquetas usan `fix` (truncado). Con pasos no enteros se pierde precisión; además el bucle acumula `a += paso`. Para pasos decimales, formatear con redondeo y calcular `k·paso` en vez de acumular.
2. **Ambigüedad del `.` en el paso tecleado.** Solo `1.000`, `2.000` y `5.000` se interpretan como miles; `10.000` se leería como `10`. La app debería usar un campo numérico claro.
3. **Mensaje `Escala 1:N`** no es la escala cartográfica (§4.1).
4. **`BORRARETICULA` es global:** borra *todos* los objetos de la capa en el **dibujo entero** (todos los layouts), no solo los de un viewport. No hay forma de asociar una retícula a su viewport. **Decisión abierta para la app** (§12).
5. **Anchura del texto.** Con `textbox` se mide con la fuente real. El estimador de respaldo (`0.62·h·n`) es una aproximación **cuya exactitud no se ha contrastado** con las métricas reales de ARIAL. Si la app no puede medir el texto, conviene aplicar más holgura (`ETRS_GAP`) o medir con la fuente.
6. **El estilo `ARIAL` debe existir** en el dibujo; si no, la creación del texto puede fallar.
7. **Coordenadas en WCS.** Las etiquetas son coordenadas WCS del modelo, no del UCS activo.
8. **Punto clicado en UCS.** `getpoint` devuelve el punto en el UCS actual y se compara directamente con las coordenadas del viewport; si el UCS de papel no fuera World habría un desfase.
9. **Orden de validaciones.** El LISP valida `ps_w/ps_h/ms_h` *después* de usarlos en el bloque de giro; con datos nulos fallaría con error aritmético en vez de aviso limpio.
10. **Cobertura:** solo vistas en planta; ventanas recortadas se tratan por su rectángulo envolvente.
11. **Tope de aviso:** el aviso de >80 marcas es por eje, no por producto; las cruces pueden llegar a ~80×80.

---

## 12. Decisiones abiertas y preguntas para la integración

Para resolver **antes** de implementar (inspeccionando la app o preguntando al usuario):

1. **Stack y API CAD:** ¿la app corre dentro de AutoCAD (plugin .NET/ObjectARX/COM/LISP) o es independiente (lee/escribe DXF/DWG con alguna librería)? Esto decide cómo se obtienen los viewports y cómo se crean `LINE`/`TEXT`.
2. **Transformación del viewport:** ¿qué API expone dirección de vista/objetivo/giro/centro/altura, o equivalente a `trans`? Aplicar la recomendación de §4.3 y validar con §8.
3. **Interfaz:** ¿comando de línea, cuadro de diálogo, botón de paleta? El LISP es 100 % línea de comandos: la app puede pedir paso/bordes de otra forma, pero el resultado dibujado debe ser idéntico.
4. **Paso:** ¿campo numérico libre + atajos (100, 200, 500, 1000, 2000, 5000)? Mantener la regla de "**sin valor por defecto**" salvo que el usuario diga otra cosa.
5. **Parametrización:** ¿las constantes de §6.1 y el texto `ETRS89` deben ser configurables (por proyecto/usuario)? ¿Se necesita otro sistema (p. ej. UTM, `ETRS89 / UTM 30N`)? El prefijo `X `/`Y ` se antepone automáticamente.
6. **Asociación retícula ↔ viewport:** para borrar/regenerar por viewport habría que **etiquetar las entidades** (XData, agrupación, handle del viewport en un diccionario). El LISP no lo hace; la app probablemente debería.
7. **Una ventana por ejecución.** El usuario dijo expresamente que **no** etiquetará dos ventanas a la vez; no hace falta multi-selección.
8. **Capa:** nombre `MARCO COORDENADAS`, color 7, bloqueada al terminar: ¿se mantiene, o se toma del estándar de capas de INGEMISUR Terra?
9. **Undo:** conviene agrupar la creación de todo en una sola operación deshacible.
10. **Datos reales para validar:** pedir al usuario un volcado (`entget` del viewport + las 3 esquinas convertidas) de los viewports de `PRUEBA_LISP.dwg` a 0°, 90° y 25° para añadir casos de prueba reales a §8.

---

## Anexo A — Port de referencia (Python)

Algoritmo completo de v6 sin dependencias CAD: recibe el viewport y devuelve primitivas (`LINE`/`TEXT`) en coordenadas de papel. **Verificado** contra una intersección recta-borde independiente (15 ángulos, 0 fallos). No es el original; sirve para entender el algoritmo y generar casos de prueba. Para la función real de medir texto, sustituir `default_width` por la métrica de la fuente.

Verificaciones realizadas sobre este port (por cada ángulo): (a) `θ` y centro recuperados de 3 esquinas; (b) fórmulas de borde = intersección genérica (sup, inf, izq, der); (c) nº de marcas sup/izq = nº de rectas de la familia que cruzan el borde (nada se pierde); (d) toda cruz con sus extremos estrictamente dentro del marco.

```python
import math

# ---- constantes (unidades de papel) ------------------------------------
TX_H = 2.0
TICK_OUT, TICK_IN = 1.0, 3.0          # bordes sup / izq (con etiqueta)
TX_X_OUT, TX_Y_OUT = 2.0, 2.0         # anclaje del texto respecto al borde
TICK_SM_OUT, TICK_SM_IN = 0.2, 0.4    # bordes inf / der (sin etiqueta)
CROSS_ARM = 2.0
ETRS_TXT = "ETRS89"
ETRS_BL_H, ETRS_BL_V = 2.0, 0.0
ETRS_TR_H, ETRS_TR_V = 0.0, 3.0
ETRS_GAP = 1.0
LAYER = "MARCO COORDENADAS"


def ceil_mult(v, s):
    """Minimo multiplo de s >= v (igual que RETICULA-ceil)."""
    q = v / s
    fr = q - math.trunc(q)
    if abs(fr) < 1e-9:
        fr = 0.0
    return s * ((math.trunc(q) + 1) if fr > 0 else math.trunc(q))


def fmt(n):
    """Entero con separador de miles '.' (igual que RETICULA-fmt)."""
    neg = n < 0
    s = f"{int(abs(n)):,}".replace(",", ".")
    return ("-" + s) if neg else s


def theta_from_corners(m_bl, m_br, m_tl):
    """Giro y centro del modelo a partir de 3 esquinas del viewport EN MODELO."""
    ux, uy = m_br[0] - m_bl[0], m_br[1] - m_bl[1]
    vx, vy = m_tl[0] - m_bl[0], m_tl[1] - m_bl[1]
    theta = math.atan2(-uy, ux)
    c = (m_bl[0] + 0.5 * ux + 0.5 * vx, m_bl[1] + 0.5 * uy + 0.5 * vy)
    return theta, c


class View:
    def __init__(self, ps_c, ps_w, ps_h, ms_c, ms_h, theta):
        self.ps_cx, self.ps_cy = ps_c
        self.ps_w, self.ps_h = ps_w, ps_h
        self.ms_cx, self.ms_cy = ms_c
        self.ms_h = ms_h
        self.theta = theta
        self.ct, self.st = math.cos(theta), math.sin(theta)
        self.sc = ps_h / ms_h                      # papel / modelo
        self.ms_w = ps_w / self.sc
        self.x1, self.x2 = self.ps_cx - ps_w / 2, self.ps_cx + ps_w / 2
        self.y1, self.y2 = self.ps_cy - ps_h / 2, self.ps_cy + ps_h / 2
        # caja envolvente axis-aligned del viewport girado, en modelo
        bxh = self.ms_w * 0.5 * abs(self.ct) + self.ms_h * 0.5 * abs(self.st)
        byh = self.ms_w * 0.5 * abs(self.st) + self.ms_h * 0.5 * abs(self.ct)
        self.mx_min, self.mx_max = self.ms_cx - bxh, self.ms_cx + bxh
        self.my_min, self.my_max = self.ms_cy - byh, self.ms_cy + byh
        # T -> las lineas de X constante son las "mas verticales" en papel
        self.x_vert = abs(self.ct) >= abs(self.st)

    def m2p(self, x, y):
        dx, dy = x - self.ms_cx, y - self.ms_cy
        return (self.ps_cx + self.sc * (dx * self.ct - dy * self.st),
                self.ps_cy + self.sc * (dx * self.st + dy * self.ct))

    # --- interseccion de la linea de cuadricula (valor a) con cada borde ---
    def psx_on_horizontal_border(self, a, border_y):
        ct, st, sc = self.ct, self.st, self.sc
        if self.x_vert:    # a = coordenada X
            return (self.ps_cx + sc * (a - self.ms_cx) / ct
                    - (border_y - self.ps_cy) * st / ct)
        return (self.ps_cx + (border_y - self.ps_cy) * ct / st
                - sc * (a - self.ms_cy) / st)          # a = coordenada Y

    def psy_on_vertical_border(self, b, border_x):
        ct, st, sc = self.ct, self.st, self.sc
        if self.x_vert:    # b = coordenada Y
            return (self.ps_cy + sc * (b - self.ms_cy) / ct
                    + (border_x - self.ps_cx) * st / ct)
        return (self.ps_cy + sc * (b - self.ms_cx) / st
                + (self.ps_cx - border_x) * ct / st)    # b = coordenada X


def mark(cx, cy, dx, dy, nox, noy, lout, lin):
    """Marca inclinada segun la linea de cuadricula (RETICULA-mark)."""
    dot = dx * nox + dy * noy
    if dot < 0.0:
        dx, dy, dot = -dx, -dy, -dot
    if dot < 1e-6:
        dx, dy = nox, noy
    return ("LINE", (cx + lout * dx, cy + lout * dy),
            (cx - lin * dx, cy - lin * dy), LAYER)


def box(px, py, w, h, jh, jv):
    """Caja (x1,y1,x2,y2) de un texto segun justificacion (RETICULA-box)."""
    if jh == 0:
        x1, x2 = px, px + w
    elif jh == 1:
        x1, x2 = px - 0.5 * w, px + 0.5 * w
    else:
        x1, x2 = px - w, px
    if jv == 2:
        y1, y2 = py - 0.5 * h, py + 0.5 * h
    else:
        y1, y2 = py, py + h
    return (x1, y1, x2, y2)


def overlap(a, b, g):
    return (a[0] - g < b[2] and a[2] + g > b[0]
            and a[1] - g < b[3] and a[3] + g > b[1])


def default_width(s, h):
    """Anchura ESTIMADA (la rutina real mide con la fuente ARIAL)."""
    return len(s) * h * 0.62


def generate(v, step, axis="Ambos", width=default_width):
    """Devuelve (primitivas, info). axis in {'Ambos','Horizontal','Vertical'}."""
    do_a = axis in ("Ambos", "Horizontal")
    do_b = axis in ("Ambos", "Vertical")
    ct, st, xv = v.ct, v.st, v.x_vert
    prims, info = [], {"cnt_top": 0, "cnt_left": 0, "omitted_text": []}

    # direcciones de las marcas (paralelas a la cuadricula)
    tA = (-st, ct) if xv else (ct, st)     # bordes sup/inf
    tB = (ct, st) if xv else (-st, ct)     # bordes izq/der

    # etiquetas de eje (posicion fija) y sus cajas
    tr_txt = ("X " if xv else "Y ") + ETRS_TXT
    bl_txt = ("Y " if xv else "X ") + ETRS_TXT
    tr_pt = (v.x2 - ETRS_TR_H, v.y2 + ETRS_TR_V)
    bl_pt = (v.x1 - ETRS_BL_H, v.y1 + ETRS_BL_V)
    tr_box = box(*tr_pt, width(tr_txt, TX_H), TX_H, 2, 2)
    bl_box = box(*bl_pt, width(bl_txt, TX_H), TX_H, 2, 1)

    # LOOP A: bordes superior (con texto) e inferior (marca corta)
    if do_a:
        a = ceil_mult(v.mx_min if xv else v.my_min, step)
        a_max = v.mx_max if xv else v.my_max
        while a <= a_max + 1e-6:
            px = v.psx_on_horizontal_border(a, v.y2)
            if v.x1 <= px <= v.x2:
                prims.append(mark(px, v.y2, *tA, 0.0, 1.0, TICK_OUT, TICK_IN))
                txt = fmt(a)
                w = width(txt, TX_H)
                tb = box(px, v.y2 + TX_X_OUT, w, TX_H, 1, 0)
                if (px - 0.5 * w >= v.x1 and px + 0.5 * w <= v.x2
                        and not overlap(tb, tr_box, ETRS_GAP)):
                    prims.append(("TEXT", (px, v.y2 + TX_X_OUT), TX_H, txt, 1, 0, LAYER))
                else:
                    info["omitted_text"].append(("top", txt))
                info["cnt_top"] += 1
            px = v.psx_on_horizontal_border(a, v.y1)
            if v.x1 <= px <= v.x2:
                prims.append(mark(px, v.y1, *tA, 0.0, -1.0, TICK_SM_OUT, TICK_SM_IN))
            a += step

    # LOOP B: bordes izquierdo (con texto) y derecho (marca corta)
    if do_b:
        b = ceil_mult(v.my_min if xv else v.mx_min, step)
        b_max = v.my_max if xv else v.mx_max
        while b <= b_max + 1e-6:
            py = v.psy_on_vertical_border(b, v.x1)
            if v.y1 <= py <= v.y2:
                prims.append(mark(v.x1, py, *tB, -1.0, 0.0, TICK_OUT, TICK_IN))
                txt = fmt(b)
                w = width(txt, TX_H)
                tb = box(v.x1 - TX_Y_OUT, py, w, TX_H, 2, 2)
                if (py - 0.5 * TX_H >= v.y1 and py + 0.5 * TX_H <= v.y2
                        and not overlap(tb, bl_box, ETRS_GAP)):
                    prims.append(("TEXT", (v.x1 - TX_Y_OUT, py), TX_H, txt, 2, 2, LAYER))
                else:
                    info["omitted_text"].append(("left", txt))
                info["cnt_left"] += 1
            py = v.psy_on_vertical_border(b, v.x2)
            if v.y1 <= py <= v.y2:
                prims.append(mark(v.x2, py, *tB, 1.0, 0.0, TICK_SM_OUT, TICK_SM_IN))
            b += step

    # CRUCES: solo si la caja de la cruz cabe estrictamente dentro
    mrg = CROSS_ARM * max(abs(ct), abs(st))
    info["crosses"] = 0
    y = ceil_mult(v.my_min, step)
    while y <= v.my_max + 1e-6:
        x = ceil_mult(v.mx_min, step)
        while x <= v.mx_max + 1e-6:
            px, py = v.m2p(x, y)
            if (px - mrg > v.x1 and px + mrg < v.x2
                    and py - mrg > v.y1 and py + mrg < v.y2):
                prims.append(("LINE", (px - CROSS_ARM * ct, py - CROSS_ARM * st),
                              (px + CROSS_ARM * ct, py + CROSS_ARM * st), LAYER))
                prims.append(("LINE", (px + CROSS_ARM * st, py - CROSS_ARM * ct),
                              (px - CROSS_ARM * st, py + CROSS_ARM * ct), LAYER))
                info["crosses"] += 1
            x += step
        y += step

    # ETIQUETAS DE EJE (siempre la diagonal)
    prims.append(("TEXT", tr_pt, TX_H, tr_txt, 2, 2, LAYER))
    prims.append(("TEXT", bl_pt, TX_H, bl_txt, 2, 1, LAYER))
    info["axis_labels"] = {"top_right": tr_txt, "bottom_left": bl_txt}
    return prims, info
```

Uso mínimo:

```python
v = View(ps_c=(200, 150), ps_w=360, ps_h=240, ms_c=(535000, 4105000), ms_h=2400, theta=math.radians(25))
prims, info = generate(v, step=500.0, axis="Ambos")
```

---

## Anexo B — Mapa de `RETICULA.lsp` (v6, 791 líneas)

| Líneas | Contenido |
|---|---|
| 1–47 | Cabecera y **historial de versiones** (se actualiza aquí; el archivo se reemplaza sin tocar `APPLOAD`) |
| 53–58 | `RETICULA-ceil` — mínimo múltiplo ≥ v |
| 65–80 | `RETICULA-fmt` — entero con separador de miles |
| 90–97 | `RETICULA-twidth` — anchura de texto (`textbox` + respaldo) |
| 106–113 | `RETICULA-box` — caja envolvente de un texto según justificación |
| 120–125 | `RETICULA-bovl` — solape de dos cajas con holgura |
| 137–149 | `RETICULA-txt` — crea `TEXT` justificado (estilo `ARIAL`) |
| 157–164 | `RETICULA-tick` — crea `LINE` |
| 179–189 | `RETICULA-mark` — marca inclinada orientada hacia fuera |
| 199–212 | `RETICULA-lock` — (des)bloquea capa (bit 4 del grupo 70) |
| 225–254 | `RETICULA-vpen` — viewport que **contiene** un punto (criterio `AUTOESC`) |
| 260–281 | `c:BORRARETICULA` |
| 287–787 | `c:RETICULA` |
| 310–324 | · Constantes de geometría |
| 326–332 | · Exigir layout |
| 334–355 | · Selección del viewport (clic interior, `OSMODE` a 0 y restaurado) |
| 357–371 | · Lectura de propiedades del viewport |
| 373–431 | · **Detección del giro** por esquinas reales (+ respaldo DXF 51) |
| 433–448 | · Validación, escala, marco en papel |
| 450–468 | · Caja envolvente en modelo y `xVert` |
| 470–481 | · Textos y **cajas de las etiquetas de eje** (antes de los bucles) |
| 483–497 | · Direcciones de marcas y margen de cruces |
| 499–538 | · Información al usuario y **petición del paso** |
| 540–553 | · Opción de bordes (`Ambos/Horizontal/Vertical`) |
| 555–589 | · Aviso >80 y creación/desbloqueo de capa |
| 591–648 | · **Loop A** (borde superior + inferior) |
| 650–707 | · **Loop B** (borde izquierdo + derecho) |
| 709–740 | · **Cruces** |
| 742–769 | · **Etiquetas de eje** |
| 771–785 | · Bloqueo de capa, `REGEN`, resumen final |
