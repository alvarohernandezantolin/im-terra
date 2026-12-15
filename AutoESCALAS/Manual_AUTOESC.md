# AUTOESC — Escala numérica y gráfica automática en el cajetín

# Desarrollada por INGEMISUR, S.L.

Rutina AutoLISP que actualiza simultáneamente la **escala numérica** (p. ej. `1:10.000`) y los **valores de la escala gráfica** (regleta) del cajetín, en todas las inserciones del bloque `AE_ESCALAS` de la **presentación actual**. La escala se obtiene con un clic dentro de la ventana gráfica (lectura automática) o tecleándola directamente. La geometría de la regleta no se modifica: la misma barra es válida para todas las escalas; solo cambian los rótulos.

> **Versión actual: v11** (`AUTOESC.lsp`). Cada versión sustituye a la anterior en el mismo archivo; el mensaje de carga en la línea de comandos indica la versión activa.

---

## Historial de versiones

| Versión | Qué implementa |
|---|---|
| **v1** | Versión base. Comando que pide la escala por teclado y actualiza los 7 atributos del bloque (`ESC_NUM`, `M1`…`M6`) en **todas** las inserciones del dibujo. Formato con separador de miles (`1:10.000`), decimales con coma solo cuando son necesarios (`2,5`), sufijo `m` en la última marca. |
| **v2** | **Búsqueda por nombre efectivo** (`EffectiveName`): compatible con bloques dinámicos, cuyas inserciones AutoCAD renombra internamente como anónimas (`*U…`). Mensajes de **autodiagnóstico**: distingue entre "el bloque no existe", "existe pero sin atributos" (indica reparar con `BEDIT` + `ATTSYNC`) e informa de inserciones no actualizadas. |
| **v3** | **Cualquier escala**: entrada con `getreal` en lugar de `getint`, que estaba limitado a ±32.767 e impedía escalas como 1:50.000. Redondeo a entero de la cifra introducida. |
| **v4** | **Lectura automática de la escala desde una ventana gráfica**: designando un viewport, la escala se deduce de la relación entre la altura de vista en modelo (DXF 45) y la altura de la ventana en papel (DXF 41), multiplicada por el factor de unidades `esc:factor`. |
| **v5** | **Filtro de designación** `(0 . "VIEWPORT")` con `ssget "_+.:E:S"` (mecanismo heredado de RETICULA): la selección ignora polilíneas superpuestas al borde del viewport y es compatible con `SELECTIONCYCLING` activado. |
| **v6** | **Prompt unificado** (`initget 128` + `getpoint`): un único mensaje acepta el clic sobre el viewport **o** teclear la escala directamente, sin Enter intermedio para cambiar de modo. Bucle con reintento ante entradas no válidas. |
| **v7** | **Localización del viewport por contención del punto**: basta pinchar en **cualquier punto interior** de la ventana gráfica (no hace falta acertar el borde ni existe pickbox). Se descarta el viewport de papel del layout, se busca solo en la presentación activa y, con viewports solapados, se elige el de menor área. `OSNAP` desactivado solo durante el prompt (se restaura después). |
| **v8** | **Capa forzada**: los atributos se colocan en la capa **`CAJETIN`** al actualizar (configurable en `esc:capa`), creándola si no existe (color 7, línea continua). Corrige el caso de bloques cuyos atributos nacían en la capa activa de su creación (p. ej. `ACCESOS`). |
| **v9** | **Capa forzada también en la inserción**: la propia entidad `INSERT` del bloque se mueve a `CAJETIN` si está en otra capa. Corrige inserciones realizadas con otra capa activa (comportamiento estándar de AutoCAD: los bloques se insertan en la capa actual). |
| **v10** | **Ámbito limitado a la presentación actual** (filtro DXF 410 = `CTAB`): solo se actualizan las inserciones del layout activo. Cada presentación conserva su propia escala, lo que permite el flujo de oficina de **copiar y pegar el bloque entre presentaciones** de un mismo plano sin que una ejecución sobrescriba el cajetín de las demás. |
| **v11** | **Bloque renombrado a `AE_ESCALAS`** (antes `ESCALAS`). El nombre anterior entraba en conflicto con el bloque `ESCALAS` que usan **otros programas de perfiles** para la escala de trazado de perfiles: al coincidir los nombres, un dibujo solo puede contener una de las dos definiciones. |

---

## Requisitos del bloque

La rutina opera sobre un bloque llamado **`AE_ESCALAS`** (configurable) que debe contener **7 atributos** (`ATTDEF`), con estas etiquetas exactas:

| Tag | Contenido | Ejemplo (1:10.000) |
|---|---|---|
| `ESC_NUM` | Escala numérica | `1:10.000` |
| `M1` | Marca 1 (origen, fijo) | `0` |
| `M2` | Marca 2 = E / 200 | `50` |
| `M3` | Marca 3 = E / 100 | `100` |
| `M4` | Marca 4 = E/100 + E/200 | `150` |
| `M5` | Marca 5 = E/100 + (E/200)·2 | `200` |
| `M6` | Marca 6 = E/100 + (E/200)·3, con sufijo `m` | `250m` |

Recomendaciones para la definición del bloque:

- Marcar los atributos como **Predefinido** (Preset) para que la inserción no pregunte valores.
- Definir los `ATTDEF` en capa **`CAJETIN`** (o en capa `0` para que hereden la capa de inserción). Desde v8 la rutina fuerza la capa en cada actualización, pero es preferible que el bloque nazca correcto.
- Tras modificar la definición, ejecutar `ATTSYNC` → Nombre → `AE_ESCALAS` para propagar a las inserciones existentes.
- La regleta (geometría de barras) es fija y no se toca: mide lo mismo en papel a cualquier escala.

### Ejemplos de resultado

| Escala introducida | `ESC_NUM` | Marcas de la regleta |
|---|---|---|
| 500 | `1:500` | 0 / 2,5 / 5 / 7,5 / 10 / 12,5m |
| 2000 | `1:2.000` | 0 / 10 / 20 / 30 / 40 / 50m |
| 5000 | `1:5.000` | 0 / 25 / 50 / 75 / 100 / 125m |
| 10000 | `1:10.000` | 0 / 50 / 100 / 150 / 200 / 250m |
| 25000 | `1:25.000` | 0 / 125 / 250 / 375 / 500 / 625m |
| 50000 | `1:50.000` | 0 / 250 / 500 / 750 / 1000 / 1250m |

---

## Instalación

1. Copiar `AUTOESC.lsp` en una carpeta accesible (p. ej. `C:\LSP\` o carpeta de red).
2. En AutoCAD, ejecutar el comando `APPLOAD` (o `AP`).
3. Seleccionar el archivo y pulsar **Cargar**. La línea de comandos debe mostrar: `AUTOESC.lsp v11 cargado (bloque AE_ESCALAS). Comandos: AUTOESC o AE …` (verificar el número de versión).
4. Recomendado: añadir el archivo al **Grupo de aplicaciones de inicio** (Startup Suite) en la misma ventana de `APPLOAD` para que se cargue automáticamente en todas las sesiones.

> **Requisito:** AutoCAD 2000 o posterior (necesita Visual LISP: `vl-load-com`, `vlax-ename->vla-object`, `vla-get-effectivename`). No compatible con AutoCAD LT clásico (sin LISP).

---

## Comandos disponibles

### `AUTOESC` / `AE`

Los dos nombres ejecutan la misma rutina (`AE` es el atajo rápido de dos teclas).

**Pasos:**

1. Estar en la **presentación** (Layout) cuyo cajetín se quiere actualizar. Desde v10 solo se actualizan las inserciones de `AE_ESCALAS` de la **presentación activa**: cada layout conserva su propia escala.
2. Ejecutar `AE` (o `AUTOESC`).
3. Ante el prompt único:

```
Pincha dentro de la ventana grafica o teclea la escala 1:
```

   - **Clic** en cualquier punto **interior** de la ventana gráfica (no hace falta puntería ni buscar el borde): la escala se lee del viewport y se muestra como confirmación.
   - **O teclear** el denominador de la escala (p. ej. `50000`) y Enter.
   - **Enter en vacío**: cancela la operación.

4. La rutina calcula los 6 valores, actualiza `ESC_NUM` y `M1`…`M6` en todas las inserciones de `AE_ESCALAS` de la presentación activa, fuerza su capa a `CAJETIN` y muestra el resumen.

**Mensajes de la rutina:**

```
Escala leida del viewport: 1:10.000
>> Escala actualizada a 1:10.000 en 1 insercion(es) de esta presentacion.
```

| Situación | Mensaje |
|---|---|
| Clic fuera de todo viewport | `** Ese punto no cae dentro de ninguna ventana grafica. Repite, o teclea la escala.` *(vuelve a pedir entrada)* |
| Texto tecleado no numérico o ≤ 0 | `** Escala no valida. Repite.` *(vuelve a pedir entrada)* |
| Enter en vacío | `** Operacion cancelada o escala no valida.` |
| Bloque presente pero sin atributos | `** El bloque "AE_ESCALAS" existe (n insercion(es)) pero NO tiene atributos.` + indicación de reparación |
| Bloque inexistente en la presentación activa | `** No se encontro ninguna insercion del bloque "AE_ESCALAS" en la presentacion actual (…).` |
| Mezcla de inserciones con y sin atributos | Resumen de actualizadas + `** Aviso: n insercion(es) de "AE_ESCALAS" SIN atributos (no actualizadas).` |

---

## Lectura de la escala desde el viewport

La escala 1:N se calcula a partir de dos códigos DXF de la entidad `VIEWPORT`:

```
N = (DXF 45 / DXF 41) · esc:factor
```

| Código | Significado |
|---|---|
| DXF 45 | Altura de la vista en unidades de **modelo** |
| DXF 41 | Altura de la ventana en unidades de **papel** (mm) |
| `esc:factor` | Milímetros por unidad de modelo (ver Configuración) |

El resultado se redondea al entero más próximo. Es la **misma relación que emplea RETICULA**, por lo que cajetín y retícula nunca pueden discrepar sobre un mismo viewport.

> Si un viewport tiene una escala "rara" (p. ej. 1:9.873 por un zoom manual sin bloquear), la rutina la reflejará tal cual — lo que de paso sirve para detectar presentaciones con la escala sin ajustar.

### Localización del viewport pinchado (v7)

El clic no "designa" una entidad: la rutina recorre los viewports de la **presentación activa** (filtro DXF 410 = `CTAB`) y determina cuál **contiene** el punto:

- Se descarta el viewport principal de papel (DXF 69 = 1).
- El test de contención usa el rectángulo del viewport (centro DXF 10, ancho DXF 40, alto DXF 41) con holgura de 0,1 ud para admitir clics sobre el borde.
- Con viewports solapados o anidados, se elige el de **menor área** (el que intuitivamente se está pinchando).
- Ventanas recortadas no rectangulares: se usa su rectángulo envolvente.

Por este mecanismo no existe pickbox en el cursor (es un prompt de punto, no de selección) y **no se requiere precisión alguna**: cualquier punto del interior vale. Es indiferente que haya polilíneas de marco superpuestas y no interfiere con `SELECTIONCYCLING`. El `OSNAP` se desactiva durante el prompt y se restaura al terminar.

---

## Cálculo y formato de los valores

Con `E` = denominador de la escala:

| Atributo | Fórmula | Notas |
|---|---|---|
| `ESC_NUM` | `"1:" + E` | Separador de miles con punto: `1:10.000` |
| `M1` | `0` | Fijo |
| `M2` | `E / 200` | Subdivisión base |
| `M3` | `E / 100` | Valor principal |
| `M4` | `E/100 + E/200` | |
| `M5` | `E/100 + (E/200)·2` | |
| `M6` | `E/100 + (E/200)·3` | Con sufijo `m` |

**Formato numérico de las marcas:**

| Caso | Ejemplo |
|---|---|
| Valor entero | `50`, `1000` (sin decimales) |
| Valor no entero | `2,5`, `7,5` (dos decimales máx., **coma** decimal) |

---

## Capa de los atributos y del bloque (v8/v9)

Al actualizar, cada atributo **y la propia inserción del bloque** se mueven a la capa definida en `esc:capa` (**`CAJETIN`** por defecto):

- Si la capa no existe en el dibujo, se **crea automáticamente** (color 7, línea continua).
- El forzado se aplica en cada ejecución: aunque el bloque se haya insertado con otra capa activa (p. ej. `ACCESOS`) o sus atributos hayan nacido en otra capa, tras ejecutar `AE` todo queda en `CAJETIN`.
- La geometría interna de la regleta conserva su capa de definición (si está en capa `0`, hereda la de inserción: `CAJETIN`).

> **Consejo para insertar bien de origen:** si se usa una paleta de herramientas, asignar `CAJETIN` en las propiedades de la herramienta del bloque (clic derecho → Propiedades → Capa); así la inserción nace en la capa correcta sin depender de la capa activa.

---

## Configuración

Las tres variables de configuración están al inicio del archivo:

```lisp
;; Unidad del espacio modelo expresada en mm (papel siempre en mm):
;;   modelo en METROS      -> 1000.0   (topografia, lo habitual)
;;   modelo en MILIMETROS  -> 1.0
;;   modelo en CENTIMETROS -> 10.0
(setq esc:factor 1000.0)

;; Nombre del bloque de escala:
(setq esc:nomblq "AE_ESCALAS")

;; Capa en la que deben quedar los atributos (numeros) del bloque:
(setq esc:capa "CAJETIN")
```

| Variable | Valor por defecto | Cuándo cambiarla |
|---|---|---|
| `esc:factor` | `1000.0` | Si el modelo no está en metros. Síntoma de factor incorrecto: la escala leída del viewport sale multiplicada o dividida por 1.000. |
| `esc:nomblq` | `"AE_ESCALAS"` | Si el bloque del cajetín se renombra. |
| `esc:capa` | `"CAJETIN"` | Si cambia el estándar de capas de la oficina. |

---

## Posibles problemas

| Síntoma | Causa probable | Solución |
|---|---|---|
| `Requiere un nº entero entre -32768 y 32767` | Se está ejecutando una versión anterior a v3 | Cargar el archivo actual y comprobar el mensaje de versión al cargar |
| `** No se encontro ninguna insercion del bloque "AE_ESCALAS"` | Bloque con otro nombre, en **otra presentación** (desde v10 solo se actualiza la activa), o dentro de un xref/bloque anidado | Verificar que el bloque está en el layout activo; verificar el nombre real (`LIST` sobre el bloque) y ajustar `esc:nomblq`. El bloque debe estar insertado directamente en la presentación, no anidado en otro bloque ni en un xref |
| `** No se encontro…` en un plano anterior a v11 | El cajetín del plano aún usa el nombre antiguo `ESCALAS` | En ese plano: `RENAME` → Bloques → `ESCALAS` → `AE_ESCALAS` (solo si ese `ESCALAS` es el del cajetín, **no** el de otro programa de perfiles) |
| Al ejecutar en una presentación cambian los cajetines de todas | Versión anterior a v10 (`ssget "_X"` sin filtro de layout) | Cargar la v10: el ámbito queda limitado a la presentación activa |
| `** …existe pero NO tiene atributos` | Los textos del bloque son TEXT normales, o los atributos se añadieron sin redefinir | En `BEDIT`, sustituir los textos por `ATTDEF` con los tags correctos; guardar y ejecutar `ATTSYNC` → `AE_ESCALAS` |
| El clic no encuentra el viewport | Presentación distinta de la activa, o viewport dentro de un bloque | Ejecutar el comando con la presentación correcta activa; los viewports deben estar directamente en el layout |
| Escala leída ×1.000 o ÷1.000 | `esc:factor` no corresponde a las unidades del modelo | Ajustar `esc:factor` (ver Configuración) |
| Escala leída con valor extraño (p. ej. 1:9.873) | El viewport tiene zoom manual sin escala ajustada/bloqueada | Ajustar la escala del viewport y bloquear su visualización; volver a ejecutar |
| Los números aparecen en otra capa | Versión anterior a v8 | Cargar la v8; los atributos se fuerzan a `CAJETIN` en cada actualización |
| Cambios no visibles tras ejecutar | Falta regeneración en pantallas antiguas | Ejecutar `REGEN`; la rutina ya actualiza entidad a entidad con `entupd` |

---

## Estructura interna del archivo (v11)

```
AUTOESC.lsp
│
├── esc:factor        Configuración: mm por unidad de modelo (1000 = metros)
├── esc:nomblq        Configuración: nombre del bloque ("AE_ESCALAS")
├── esc:capa          Configuración: capa de destino ("CAJETIN")
│
├── esc:fmt           Formatea nº: entero sin decimales; si no, 2 dec. con coma
├── esc:miles         Separador de miles con punto (10000 → "10.000")
├── esc:vpescala      Escala 1:N de un viewport (DXF 45/41 · esc:factor)
├── esc:asegcapa      Crea la capa de destino si no existe (entmake LAYER)
├── esc:vpen          Viewport de la presentación activa que CONTIENE un punto
│                     (descarta vp. de papel; solapados → menor área)
│
├── c:AUTOESC
│   ├── Prompt unificado (initget 128 + getpoint, OSNAP off temporal)
│   │   ├── Clic   → esc:vpen + esc:vpescala (lectura automática)
│   │   ├── Cadena → distof (escala tecleada)
│   │   └── Enter  → cancelar          [bucle con reintento]
│   ├── Cálculo de los 6 valores + ESC_NUM (fórmulas E/200, E/100, …)
│   ├── esc:asegcapa (garantiza capa CAJETIN)
│   ├── ssget "_X" de INSERT filtrado por presentación actual (DXF 410
│   │   = CTAB) + comparación por nombre EFECTIVO
│   ├── Bucle de atributos: entmod del valor (DXF 1) y capa (DXF 8) + entupd
│   └── Resumen / autodiagnóstico (actualizadas, sin atributos, inexistente)
│
└── c:AE              Alias de c:AUTOESC
```

---

## Personalización rápida

- **Fórmulas de la regleta**: en la lista `vals` dentro de `c:AUTOESC`. Cada línea `(cons "Mx" …)` es independiente; puede cambiarse la subdivisión (E/200), añadirse marcas (crear el `ATTDEF` `M7` en el bloque y su línea en `vals`) o quitarse el sufijo `m`.
- **Decimales**: `esc:fmt` usa 2 decimales con coma; cambiar el `2` de `(rtos v 2 2)` para otra precisión, o eliminar `vl-string-translate` para punto decimal.
- **Separador de miles**: `esc:miles` agrupa de 3 en 3 con punto; sustituir `"."` por `" "` para espacio fino.
- **Color/tipo de línea de la capa creada**: en `esc:asegcapa`, códigos `62` (color) y `6` (tipo de línea).
- **Nuevos alias de comando**: añadir al final `(defun c:NOMBRE () (c:AUTOESC))`.

---

## Despliegue en oficina (recomendado)

1. **Bloque maestro**: exportar `AE_ESCALAS` con `WBLOCK` a la biblioteca de red (p. ej. `\\NAS\CAD\BLOQUES\AE_ESCALAS.dwg`), como fuente única de verdad.
2. **Plantilla**: insertar el bloque en la plantilla `.dwt` corporativa (ya colocado en el cajetín de cada presentación), de modo que todo plano nuevo nazca con él.
3. **Rutina**: `AUTOESC.lsp` en carpeta de red, cargado desde el Startup Suite de cada puesto (o vía `acaddoc.lsp` compartido para despliegue centralizado).
4. **Actualizar un plano antiguo**: `INSERT` tecleando `AE_ESCALAS=` (con signo igual) para redefinir la versión local del bloque desde la biblioteca, y `ATTSYNC` → `AE_ESCALAS`.

Flujo diario resultante: abrir la presentación → `AE` → clic dentro del viewport → cajetín completo (escala numérica + regleta, en la capa correcta) en un solo gesto.
