# RETICULA — Retícula de coordenadas en Espacio Papel

# Desarrollada por INGEMISUR, S.L.

Rutina AutoLISP que dibuja marcas de coordenadas (ticks + etiquetas + cruces interiores) sobre el borde de una ventana gráfica (viewport) en un layout de AutoCAD. Soporta cualquier ángulo de rotación de la vista, incluyendo 0°, 90° y valores arbitrarios aplicados con `MVSETUP`.

> **Versión actual: v6** (`RETICULA.lsp`). Desde v6 el archivo es **único y sin número de versión en el nombre**: para actualizar basta reemplazar `RETICULA.lsp` y recargarlo, sin cambiar la ruta en `APPLOAD`. El historial de versiones se documenta en el encabezado del propio LISP.

---

## Historial de versiones

| Versión | Qué implementa |
|---|---|
| **v1** | Versión base sin rotación. Ticks y etiquetas en los 4 bordes, cruces interiores, formato con separador de miles, selección de paso. Asume vista a 0° (norte arriba). |
| **v2** | **Soporte de rotación de viewport** (`MVSETUP` twist). El giro se deduce de las **esquinas reales** del viewport con `trans` (PSDCS→WCS), sin depender de DXF 51 (que `MVSETUP` no actualiza). El borde superior muestra siempre la coordenada cuyas líneas son verticales en papel; el izquierdo la horizontal. Las cruces giran con la vista. |
| **v3** | **Bloqueo automático de la capa** `MARCO COORDENADAS` al terminar el trazado (protege las cruces, que son líneas sueltas). `BORRARETICULA` desbloquea antes de borrar. Además, las **marcas del marco se inclinan** paralelas a la cuadrícula (acompañan a las cruces); el texto se mantiene horizontal. |
| **v4** | **Límite de texto**: si una etiqueta de coordenada se saldría de la ventana se omite el texto pero se mantiene la marca. **Límite de cruces**: una cruz solo se dibuja si cabe entera dentro del marco (antes asomaban brazos al estar cerca del borde). |
| **v5** | **Etiquetas "(ETRS89)"** en los márgenes, con dinámica anti-solape: se intenta el par diagonal (inferior-izquierda + superior-derecha); si alguna chocaría con una coordenada, se coloca solo la superior-izquierda. Cada etiqueta tiene separación **horizontal y vertical propias** (las superiores van 1 ud más arriba). Nueva **opción para marcar solo un eje** (`Ambos/Horizontal/Vertical`, con botones de palabra clave e iniciales `A`/`H`/`V`). **Selección del viewport con un solo clic** (sin pulsar Enter), compatible con `SELECTIONCYCLING` y con polilíneas delineando el marco. Capa renombrada a **`MARCO COORDENADAS`**. |
| **v6** | **Archivo único** `RETICULA.lsp` (sin versión en el nombre; historial en el encabezado del LISP). **Selección como AUTOESC**: clic en cualquier punto **interior** de la ventana gráfica (localización por contención, sin designar el borde). **Etiquetas de eje siempre en diagonal** (inferior-izquierda + superior-derecha, posición fija, sin lógica de prioridad) y con **identificación del eje**: "X ETRS89" / "Y ETRS89" según el giro de la vista. **Anti-solape conservado**: ahora es la etiqueta de coordenada cercana a la esquina la que se omite (conservando su marca) si invadiría la etiqueta de eje. |

---

## Instalación

1. Copiar `RETICULA.lsp` en una carpeta accesible (p. ej. `C:\LSP\`).
2. En AutoCAD, ejecutar el comando `APPLOAD` (o `AP`).
3. Seleccionar el archivo y pulsar **Cargar**. El mensaje de confirmación aparece en la línea de comandos.
4. Opcional: añadir el archivo a la lista de carga automática en la misma ventana de `APPLOAD` para que esté disponible en todas las sesiones.
5. Para **actualizar** a una versión nueva: reemplazar el archivo `RETICULA.lsp` en la misma ruta y recargarlo (o reiniciar AutoCAD). No es necesario tocar `APPLOAD`.

> **Requisito:** AutoCAD 2000 o posterior (necesita Visual LISP: `vl-catch-all-apply`, `textbox`). No compatible con AutoCAD LT.

---

## Comandos disponibles

### `RETICULA`

Dibuja la retícula sobre la ventana gráfica seleccionada.

**Pasos:**

1. Estar en un **Layout** (espacio presentación, `TILEMODE = 0`).
2. Ejecutar `RETICULA`.
3. Hacer clic en **cualquier punto interior** de la ventana gráfica a etiquetar (como en `AUTOESC`): la ventana se localiza por **contención del punto**, sin necesidad de designar el borde ni de precisión. Se continúa **sin pulsar Enter**. Ignora polilíneas superpuestas y es compatible con `SELECTIONCYCLING`. El `OSNAP` se desactiva solo durante este prompt. Si hay ventanas solapadas o anidadas, se toma la de **menor área** que contenga el punto.
4. Introducir el **paso** de la retícula (separación entre marcas, en metros de modelo).
5. Elegir qué **bordes marcar** (`Ambos` por defecto).
6. La rutina dibuja los ticks, etiquetas y cruces, bloquea la capa y muestra un resumen.

**Mensajes informativos antes del paso:**

```
  Escala          : 1:5000
  Giro de vista   : 90.00 grados
  Extension X     : -6.458 a 6.458
  Extension Y     : -9.218 a 9.218
  Paso [100/200/500/1.000/2.000/5.000/Personalizado]:
```

| Campo | Descripción |
|---|---|
| Escala | Denominador de la escala del viewport |
| Giro de vista | Ángulo de rotación detectado (0° = sin rotación) |
| Extensión X / Y | Rango de coordenadas de modelo visible en el viewport |

**Opciones de paso:**

| Entrada | Paso resultante |
|---|---|
| `100` | 100 m |
| `200` | 200 m |
| `500` | 500 m |
| `1000` o `1.000` | 1 000 m |
| `2000` o `2.000` | 2 000 m |
| `5000` o `5.000` | 5 000 m |
| `Personalizado` | Solicita valor libre con `getreal` |
| Cualquier número | Se acepta directamente (p. ej. `250`) |

Si el número de ticks supera 80 en algún eje se muestra advertencia `[Si/No]` antes de continuar.

**Bordes a marcar:**

```
  Horizontal = bordes superior e inferior ; Vertical = bordes izquierdo y derecho
  Bordes a marcar [Ambos/Horizontal/Vertical] <Ambos>:
```

| Opción | Atajo | Efecto |
|---|---|---|
| `Ambos` *(por defecto)* | `A` | Marca y etiqueta los dos pares de bordes |
| `Horizontal` | `H` | Solo bordes **superior + inferior** (etiqueta en el superior) |
| `Vertical` | `V` | Solo bordes **izquierdo + derecho** (etiqueta en el izquierdo) |

> Se puede teclear la inicial (`A`/`H`/`V`), pulsar el botón de palabra clave en la línea de comandos, o Intro para `Ambos`. La opción se refiere a la **orientación del borde en papel** (no a la coordenada de modelo), por lo que es inequívoca con la vista girada. Las cruces interiores y las etiquetas de eje se dibujan en cualquier caso.

**Resumen final:**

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

---

### `BORRARETICULA`

Desbloquea la capa `MARCO COORDENADAS` y elimina todos sus objetos.

```
Comando: BORRARETICULA
58 objetos de MARCO COORDENADAS eliminados.
```

No pide confirmación. Si la capa no existe, lo indica y termina sin error.

> Desde v3 la capa queda **bloqueada** tras `RETICULA`. `BORRARETICULA` la desbloquea automáticamente antes de borrar; no es necesario hacerlo a mano.

---

## Geometría y estilo de los elementos

Todas las medidas están en **unidades de papel** (las mismas que usa AutoCAD para la hoja del layout).

### Ticks en borde superior e izquierdo (primarios)

Estos bordes llevan la etiqueta de coordenada.

```
         ┌─ TICK-OUT = 1.0 ─ fuera del borde
  ───────┤
         └─ TICK-IN  = 3.0 ─ dentro del borde
```

| Constante | Valor | Descripción |
|---|---|---|
| `TICK-OUT` | 1.0 ud | Longitud del tick hacia fuera del viewport |
| `TICK-IN` | 3.0 ud | Longitud del tick hacia dentro del viewport |
| `TX-X-OUT` | 2.0 ud | Distancia del texto al borde exterior (borde superior) |
| `TX-Y-OUT` | 2.0 ud | Distancia del texto al borde exterior (borde izquierdo) |

> **Desde v3:** en vistas giradas, las marcas se inclinan paralelas a la línea de cuadrícula que las genera (misma orientación que los brazos de las cruces). A 0° y 90° quedan ortogonales como antes.

> **Desde v4:** si la etiqueta de coordenada se saldría de la ventana (marca muy cerca de una esquina), se **omite el texto** pero la marca se dibuja igualmente. El borde superior controla el desbordamiento lateral; el izquierdo, el vertical.
>
> **Desde v6:** el mismo criterio se aplica frente a las etiquetas de eje "X/Y ETRS89" (posición fija en cada esquina): si la etiqueta de coordenada más próxima a la esquina invadiría la caja de la etiqueta de eje, se **omite su texto** (manteniendo la marca). Holgura de seguridad: `ETRS-GAP = 1.0` ud.

### Ticks en borde inferior y derecho (secundarios)

Marcan la posición de la línea de retícula sin etiqueta, más cortos para no sobrecargar la composición.

| Constante | Valor | Descripción |
|---|---|---|
| `TICK-SM-OUT` | 0.2 ud | Longitud hacia fuera del viewport |
| `TICK-SM-IN` | 0.4 ud | Longitud hacia dentro del viewport |

### Cruces interiores

En cada intersección de la cuadrícula dentro del viewport se dibuja una cruz de dos brazos perpendiculares que siguen la orientación de los **ejes del modelo** en papel. Para θ = 0° los brazos son horizontal/vertical; para θ arbitrario la cruz queda girada el mismo ángulo que la vista.

| Constante | Valor | Descripción |
|---|---|---|
| `CROSS-ARM` | 2.0 ud | Semilongitud de cada brazo (longitud total = 4 ud) |

> **Desde v4:** una cruz solo se dibuja si **cabe entera** dentro del marco. Se calcula el margen `cross-mrg = CROSS-ARM · max(|cosθ|,|senθ|)` y la cruz se omite si su caja envolvente toca o rebasa la ventana.

### Etiquetas de eje "X ETRS89" / "Y ETRS89" *(desde v5, comportamiento actual desde v6)*

Etiquetas del sistema de coordenadas, estilo `ARIAL`, altura 2, en los márgenes. Se dibujan **siempre las dos de la diagonal** (sin lógica de prioridad):

| Posición | Identifica | Justificación | Separación al vértice | Constantes |
|---|---|---|---|---|
| Superior derecha | el eje del **borde superior** | medio-derecha (`72=2, 73=2`) | 0 ud horiz · 3 ud arriba | `ETRS-TR-H = 0`, `ETRS-TR-V = 3` |
| Inferior izquierda | el eje del **borde izquierdo** | inferior-derecha (`72=2, 73=1`) | 2 ud izq · 0 ud vert | `ETRS-BL-H = 2`, `ETRS-BL-V = 0` |

**Identificación del eje según el giro de la vista:**

El texto antepone `X ` o `Y ` a la constante `ETRS-TXT` según qué coordenada del modelo muestra cada borde:

| Giro de vista | Superior derecha (borde superior) | Inferior izquierda (borde izquierdo) |
|---|---|---|
| 0° (norte arriba) | `X ETRS89` | `Y ETRS89` |
| 90° | `Y ETRS89` | `X ETRS89` |
| θ arbitrario | El eje cuyas líneas quedan **verticales** en papel | El eje cuyas líneas quedan **horizontales** en papel |

> Las etiquetas del marco superior van 1 ud más arriba que las coordenadas (V = 3 frente a `TX-X-OUT = 2`) para no solaparse con ellas.

**Política anti-solape (v6):** la posición de las etiquetas de eje es **fija** (no compiten por hueco entre sí); es la **etiqueta de coordenada** cercana a cada esquina la que cede: si su caja invadiría la de la etiqueta de eje (con la holgura `ETRS-GAP`), se omite su texto y se conserva únicamente la marca — el mismo mecanismo que usa el límite de texto de v4 frente al borde del viewport. Cada esquina se comprueba contra su etiqueta correspondiente: el extremo del borde superior contra la etiqueta superior-derecha, y el extremo del borde izquierdo contra la inferior-izquierda.

### Texto de etiquetas de coordenada

| Parámetro | Valor |
|---|---|
| Estilo | `ARIAL` |
| Altura | 2.0 ud de papel |
| Borde superior | Centrado horizontalmente (`72=1, 73=0`), baseline a `TX-X-OUT` sobre el borde |
| Borde izquierdo | Derecha-medio (`72=2, 73=2`), punto de alineación a `TX-Y-OUT` a la izquierda del borde |

**Formato de número:** separador de miles con punto.

| Valor | Texto mostrado |
|---|---|
| 500000 | `500.000` |
| -1000000 | `-1.000.000` |
| 0 | `0` |

### Capa

Todos los objetos (ticks, textos, cruces y etiquetas de eje) se crean en la capa **`MARCO COORDENADAS`**, que se genera automáticamente si no existe (color 7, línea continua). **Desde v3 queda bloqueada** al finalizar el trazado.

---

## Comportamiento con viewports rotados

La rutina detecta el giro de la vista **sin depender de DXF 51** (que `MVSETUP` no actualiza). El proceso es:

1. Entra brevemente al espacio modelo (`MSPACE`) y activa la ventana gráfica seleccionada.
2. Transforma tres esquinas del viewport de coordenadas de papel (PSDCS, código 3) a coordenadas de modelo WCS (código 0) mediante la función `trans`.
3. Del vector del borde inferior real `(m-bl → m-br)` calcula el ángulo de giro `θ` sin ambigüedad de signo.
4. Regresa a paper space (`PSPACE`) y usa θ para todas las fórmulas.

| Giro | Borde superior muestra | Borde izquierdo muestra | Cruces / marcas |
|---|---|---|---|
| 0° | Coordenada X del modelo | Coordenada Y del modelo | Ortogonales |
| 90° | Coordenada Y del modelo | Coordenada X del modelo | Ortogonales |
| θ arbitrario | Coordenada cuyas líneas son más verticales en papel | La perpendicular | Giradas θ |

**Respaldo:** si `trans` no está disponible, utiliza el campo DXF 51 del viewport.

---

## Posibles problemas

| Síntoma | Causa probable | Solución |
|---|---|---|
| `"Ejecutar en Espacio Presentacion"` | El comando se ejecutó en espacio modelo | Cambiar a un Layout y volver a ejecutar |
| `"El punto no está dentro de ninguna ventana gráfica"` | Se hizo clic fuera de todas las ventanas gráficas del layout | La rutina vuelve a pedir el punto automáticamente: hacer clic **dentro** del viewport (o `Esc` para cancelar) |
| El texto aparece con estilo incorrecto | El estilo `ARIAL` no existe en el dibujo | Crear el estilo de texto `ARIAL` antes de ejecutar, o editar la constante `7 . "ARIAL"` en `RETICULA-txt` |
| Ticks en posición incorrecta tras rotación | El respaldo DXF 51 se activó porque el viewport no pudo activarse | Verificar que el viewport no esté apagado ni congelado en la capa |
| No se puede mover/borrar la retícula a mano | La capa `MARCO COORDENADAS` está bloqueada (desde v3) | Usar `BORRARETICULA`, o desbloquear la capa manualmente |
| `BORRARETICULA` no elimina objetos | Los objetos están en un Xref o en un bloque | La capa `MARCO COORDENADAS` debe estar en el propio dibujo |

---

## Estructura interna del archivo (v6)

```
RETICULA.lsp
│
├── RETICULA-ceil    Calcula el mínimo múltiplo de step ≥ valor
├── RETICULA-fmt     Formatea entero con separador de miles "."
├── RETICULA-twidth  Anchura de un texto (textbox, con respaldo estimado)
├── RETICULA-txt     Crea entidad TEXT con justificación arbitraria
├── RETICULA-tick    Crea entidad LINE (tick o brazo de cruz)
├── RETICULA-mark    Crea una marca del marco inclinada con la cuadrícula
├── RETICULA-lock    Bloquea/desbloquea una capa (bit 4 del grupo 70)
├── RETICULA-vpen    Viewport que CONTIENE un punto de papel (como AUTOESC)
│
├── c:BORRARETICULA  Desbloquea y elimina los objetos de MARCO COORDENADAS
│
└── c:RETICULA
    ├── Verificación paper space
    ├── Selección del viewport (getpoint + contención — clic interior, sin Enter)
    ├── Lectura DXF: centro papel, tamaño papel, centro modelo, altura modelo
    ├── Detección del giro por esquinas reales (MSPACE + trans)
    ├── Cálculo de escala, bordes y bounding box del modelo
    ├── Selección del paso (getstring con while)
    ├── Opción de bordes a marcar (getkword: Ambos/Horizontal/Vertical)
    ├── Advertencia si n_ticks > 80
    ├── Creación / desbloqueo de capa MARCO COORDENADAS
    ├── Loop A — ticks borde superior (primario) + inferior (secundario)  [si do-A]
    ├── Loop B — ticks borde izquierdo (primario) + derecho (secundario)  [si do-B]
    ├── Loop cruces — intersecciones X/Y que caben dentro del viewport
    ├── Etiquetas de eje "X/Y ETRS89" — siempre la diagonal (sup-der + inf-izq)
    ├── Bloqueo de la capa
    └── REGEN + mensaje de resumen
```

---

## Personalización rápida

Las constantes de geometría están al inicio de `c:RETICULA` y pueden modificarse sin alterar la lógica:

```lisp
(setq TX-H        2.0       ; altura del texto de etiquetas
      TICK-OUT    1.0       ; tick fuera del borde en bordes primarios
      TICK-IN     3.0       ; tick dentro del borde en bordes primarios
      TX-X-OUT    2.0       ; separación texto-borde en borde superior
      TX-Y-OUT    2.0       ; separación texto-borde en borde izquierdo
      TICK-SM-OUT 0.2       ; tick fuera en bordes secundarios
      TICK-SM-IN  0.4       ; tick dentro en bordes secundarios
      CROSS-ARM   2.0       ; semilongitud de cada brazo de cruz
      ETRS-TXT    "ETRS89"  ; sistema de coordenadas (se antepone "X "/"Y ")
      ETRS-BL-H   2.0       ; inf-izq: separación horizontal al vértice
      ETRS-BL-V   0.0       ; inf-izq: separación vertical al vértice
      ETRS-TR-H   0.0       ; sup-der: separación horizontal al vértice
      ETRS-TR-V   3.0       ; sup-der: separación vertical al vértice
      ETRS-GAP    1.0)      ; holgura mínima etiqueta-eje / coordenada (anti-solape)
```

Para cambiar el estilo de texto, editar `'(7 . "ARIAL")` en la función `RETICULA-txt`.

Para otro sistema de coordenadas (p. ej. UTM), cambiar `ETRS-TXT`: el prefijo `X `/`Y ` se antepone automáticamente. Para subir o bajar la etiqueta del marco superior, ajustar `ETRS-TR-V`; la separación lateral de cada etiqueta se controla con su `*-H` correspondiente.
