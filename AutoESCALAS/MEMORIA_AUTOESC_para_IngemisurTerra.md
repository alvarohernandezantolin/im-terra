# Memoria técnica: AUTOESC (escala del cajetín) para integrarla en INGEMISUR Terra

> **Para quién es este documento.** Para la instancia de Claude Code que trabaja en el complemento
> **INGEMISUR Terra** (`ingemisur_tcp/src/IngemisurTerra`, C# / AutoCAD .NET, `net46`, AutoCAD 2018–2024).
> Hay que reproducir en Terra **exactamente la misma función** que la rutina AutoLISP `AUTOESC.lsp` (v11),
> que hoy se usa en INGEMISUR para rellenar la escala del cajetín de los planos.
>
> La rutina original está en `C:\Users\usuario\Downloads\Scripts y Código\AutoESCALAS\AUTOESC.lsp`
> (copia íntegra en el **Anexo A**). Su manual de usuario es `Manual_AUTOESC.md` en la misma carpeta.
> Si este documento y el código LISP no coinciden en algo, **manda el código** y conviene avisar al usuario.

---

## 1. Qué hace y por qué existe

Cada presentación (layout) de un plano de INGEMISUR lleva en el cajetín un bloque **`AE_ESCALAS`** con:

- la **escala numérica** (`1:10.000`), y
- una **escala gráfica** (regleta) de geometría **fija** con 6 rótulos numéricos (`0`, `50`, `100`… `250m`).

La barra física mide lo mismo en papel a cualquier escala; lo único que cambia de una escala a otra son los
**números**. AUTOESC calcula esos 7 textos a partir del denominador de la escala y los escribe en los
atributos del bloque. La escala se obtiene **con un clic dentro del viewport** (se lee de la ventana) o
**tecleando el número**, en el mismo prompt.

**Criterio de diseño del usuario: "baja resistencia".** El mínimo de gestos: sin diálogos, sin cambiar de
modo, sin tener que apuntar con precisión. Flujo diario: `AE` → clic en cualquier punto del viewport → listo.
Esto **condiciona la implementación en Terra** (ver §8.3: el comando no debe abrir un diálogo en cada ejecución,
aunque otros comandos de Terra sí lo hagan).

---

## 2. El bloque `AE_ESCALAS`

| Tag del atributo | Contenido | Ejemplo a 1:10.000 |
|---|---|---|
| `ESC_NUM` | Escala numérica | `1:10.000` |
| `M1` | Origen (fijo) | `0` |
| `M2` | E / 200 | `50` |
| `M3` | E / 100 | `100` |
| `M4` | E/100 + E/200 | `150` |
| `M5` | E/100 + 2·(E/200) | `200` |
| `M6` | E/100 + 3·(E/200), **con sufijo `m`** | `250m` |

(E = denominador de la escala 1:E.)

- Los 7 son `ATTDEF` **Predefinidos** (Preset), para que la inserción no pida valores.
- **El nombre NO puede ser `ESCALAS`.** Hasta la v10 se llamaba así, pero **el programa de referencia usa un bloque
  `ESCALAS`** para la escala de trazado de perfiles, y dos bloques con el mismo nombre no pueden convivir en
  un dibujo. Por eso se renombró a `AE_ESCALAS` en la v11. Como Terra reproduce las funciones de el programa de referencia
  (incluidos los perfiles), esto es doblemente importante: **no creéis ni uséis en Terra ningún bloque llamado
  `ESCALAS`** para esta función.
- El bloque maestro es `ESCALAS.dwg` en la carpeta de AutoESCALAS, pendiente de guardarse como
  `AE_ESCALAS.dwg`. Al insertar un `.dwg` como bloque, AutoCAD le pone el nombre del archivo.
- **Flujo real de la oficina:** el bloque se inserta una vez y luego **se copia y pega entre presentaciones**
  del mismo plano, en lugar de insertarlo desde el menú. Por eso cada presentación tiene su propia inserción
  y debe conservar su propia escala (ver regla R4).

---

## 3. Reglas no negociables (acordadas con el usuario)

| # | Regla | Motivo / historia |
|---|---|---|
| R1 | **No tocar la geometría de la regleta.** Solo se escriben textos en atributos. | La barra vale para todas las escalas. |
| R2 | **Fórmulas de las marcas** exactamente las de §2. | Definidas por el usuario. |
| R3 | **Cualquier escala**, sin límite de tamaño. | La v1 usaba `getint` (máx. 32.767) y falló con 1:50.000. En C# usar `double`/`long`, nunca `short`. |
| R4 | Actualiza **todas** las inserciones del bloque **de la presentación actual**, y **solo** esas. | Hasta la v9 actualizaba las de todo el dibujo; al copiar el bloque entre presentaciones, ejecutar en una cambiaba todas. Corregido en la v10. |
| R5 | **Prompt unificado:** un único prompt admite clic **o** número tecleado. | Sin Intro previo para cambiar de modo (v6). |
| R6 | **El clic no requiere precisión:** el viewport se localiza porque **contiene el punto**, nunca designando una entidad. | Los planos tienen polilíneas de marco superpuestas al borde del viewport y `SELECTIONCYCLING` activado. Ver §4.3. |
| R7 | La **inserción y los atributos** se fuerzan a la capa **`CAJETIN`** en cada ejecución (se crea si no existe: color 7, Continuous). | v8: atributos que nacían en la capa activa (p. ej. `ACCESOS`). v9: inserciones hechas con otra capa activa. |
| R8 | **Bloques dinámicos:** se compara el **nombre efectivo**, sin distinguir mayúsculas. | Las inserciones dinámicas se renombran a anónimas `*U…` (v2). |

---

## 4. Especificación funcional detallada

### 4.1 Entrada (un único prompt)

Texto del prompt (LISP): `Pincha dentro de la ventana grafica o teclea la escala 1: `

Bucle hasta obtener una escala válida o cancelar:

| Entrada del usuario | Comportamiento |
|---|---|
| **Clic** (punto) | Buscar el viewport de la presentación actual que contiene el punto (§4.3). Si hay: leer su escala (§4.2) y mostrar `Escala leida del viewport: 1:10.000`. Si no hay ninguno: `** Ese punto no cae dentro de ninguna ventana grafica. Repite, o teclea la escala.` y volver a pedir. |
| **Texto** | Convertir a número (LISP: `distof` en modo decimal). Si es > 0, la escala es el entero más próximo. Si no: `** Escala no valida. Repite.` y volver a pedir. |
| **Intro en vacío** | Cancelar: `** Operacion cancelada o escala no valida.` |
| **Esc** | Cancelación de AutoCAD. Se debe restaurar `OSMODE` igualmente (en C#, `try/finally`). |

**`OSMODE` se pone a 0 durante el prompt** y se restaura después, para que la referencia a objetos no
"imante" el clic hacia otro sitio.

**Equivalente en .NET** (el `initget 128` + `getpoint` de LISP):

```csharp
var o = new PromptPointOptions("\nPincha dentro de la ventana gráfica o teclea la escala 1: ")
{
    AllowNone = true,            // Intro vacío -> PromptStatus.None -> cancelar
    AllowArbitraryInput = true   // texto libre -> PromptStatus.Keyword, en r.StringResult
};
var r = ed.GetPoint(o);
// OK -> punto (en SCP: pasar a SCU con Ed.CurrentUserCoordinateSystem, como hace Prompts.Point)
// Keyword -> r.StringResult es el número tecleado
// None -> cancelar ; Cancel -> Esc
```

Comprobadlo en AutoCAD 2018. Si `AllowArbitraryInput` no devolviera el texto como se espera, la alternativa es
`Keywords` con `AllowArbitraryInput`, pero **el resultado debe ser el mismo: un solo prompt para las dos
cosas.**

### 4.2 Lectura de la escala de un viewport

```
N = round( (altura de la vista en MODELO / altura de la ventana en PAPEL) × factor )
```

| Dato | DXF (LISP) | .NET (`Viewport`) |
|---|---|---|
| Altura de la vista en unidades de modelo | 45 | `vp.ViewHeight` |
| Altura de la ventana en unidades de papel (mm) | 41 | `vp.Height` |
| Factor: mm de papel por unidad de modelo | `esc:factor` = **1000.0** | configurable (modelo en metros = 1000; mm = 1; cm = 10) |

Equivale a `factor / vp.CustomScale`. Redondeo al entero más próximo (`fix (+ x 0.5)`).
Si `esc:factor` está mal, la escala sale ×1000 o ÷1000.

Es **la misma relación que usa RETICULA.lsp** (la rutina hermana que dibuja la retícula de coordenadas sobre un
viewport). Cajetín y retícula **nunca deben discrepar** sobre un mismo viewport. Si un día Terra incorpora la
retícula, debe usar la misma función de escala.

Si el viewport tiene un zoom manual sin escala ajustada, saldrá una escala "rara" (p. ej. 1:9.873) y se
escribe tal cual. Es lo esperado, porque así se detectan viewports mal ajustados. **No hay que redondear a
escalas normalizadas.**

### 4.3 Localización del viewport por contención del punto (R6)

Esta es la pieza que más iteraciones costó (ver §6). Algoritmo (`esc:vpen`):

1. Recorrer los `VIEWPORT` **de la presentación actual** (filtro DXF 410 = `CTAB`).
2. **Descartar el viewport general de papel** (DXF 69 = 1, es decir, `Viewport.Number == 1`; en .NET también es
   `layout.GetViewports()[0]`).
3. Para cada uno, comprobar si el punto cae dentro del **rectángulo** con centro en DXF 10 (`vp.CenterPoint`,
   coordenadas de papel), ancho DXF 40 (`vp.Width`) y alto DXF 41 (`vp.Height`), **con una holgura de 0,1**
   unidades de papel (así vale un clic justo sobre el borde):
   `|x − cx| ≤ w/2 + 0,1  y  |y − cy| ≤ h/2 + 0,1`
4. Si varios lo contienen (anidados o solapados), elegir el de **menor área** (`w·h`), que es el que
   intuitivamente se está pinchando.
5. Viewports recortados o poligonales: se usa su rectángulo envolvente (limitación asumida).

No se usa `GetEntity`, `GetSelection`, ventana de captura ni pickbox. Es un prompt de **punto**.

**Equivalente en .NET:** obtener la presentación actual (`LayoutManager.Current.CurrentLayout` →
`Layout.BlockTableRecordId`) y recorrer su `BlockTableRecord` buscando objetos `Viewport`.
`Ed.SelectAll` con filtro `0=VIEWPORT` y `410=<layout>` también vale.

**Caso que el LISP no resuelve y conviene cuidar en Terra:** si el usuario está **dentro** de un viewport
(espacio modelo flotante, `CVPORT` > 1), `getpoint` devuelve coordenadas **de modelo** y la contención falla.
Mejora propuesta, coherente con la "baja resistencia": en ese caso, usar directamente el viewport activo
(`Ed.CurrentViewportObjectId`) o transformar el punto a papel. **Consultadlo con el usuario antes de hacerlo.**

En la pestaña **Modelo** (`TILEMODE` = 1) no hay viewports de presentación. El clic nunca encuentra nada, pero
se puede teclear la escala, y entonces se actualizan las inserciones de espacio modelo (410 = `Model`).
Mantened este comportamiento.

### 4.4 Cálculo y formato de los 7 valores

Con `E` entero > 0, `m2 = E/200` y `m3 = E/100` (en coma flotante):

| Tag | Valor |
|---|---|
| `ESC_NUM` | `"1:" + miles(E)` |
| `M1` | `"0"` |
| `M2` | `fmt(m2)` |
| `M3` | `fmt(m3)` |
| `M4` | `fmt(m3 + m2)` |
| `M5` | `fmt(m3 + 2·m2)` |
| `M6` | `fmt(m3 + 3·m2) + "m"` |

- **`miles(n)`**: entero con **punto** como separador de miles: `500`, `2.000`, `10.000`, `1.000.000`.
- **`fmt(v)`**: si `|v − trunc(v)| < 1e-6`, el entero sin decimales (`50`, `1000`; ojo: **sin** separador de
  miles en las marcas). Si no, máximo **2 decimales con coma** decimal: `2,5`, `12,5`, `1,67`.
- **Atención a un detalle del LISP:** usa `(rtos v 2 2)`, que respeta la variable `DIMZIN`. Con `DIMZIN` = 8
  (plantillas métricas) da `2.5`, que tras cambiar el punto por coma queda `2,5`. Con `DIMZIN` = 0 daría `2,50`.
  **La salida validada por el usuario es la de los ceros finales suprimidos (`2,5`, `12,5m`).** En C#,
  formatear de forma determinista, sin depender de `DIMZIN`: `v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',')`.

**Casos de prueba validados** (deben salir idénticos):

| E | `ESC_NUM` | M1 / M2 / M3 / M4 / M5 / M6 |
|---|---|---|
| 500 | `1:500` | `0` / `2,5` / `5` / `7,5` / `10` / `12,5m` |
| 2000 | `1:2.000` | `0` / `10` / `20` / `30` / `40` / `50m` |
| 5000 | `1:5.000` | `0` / `25` / `50` / `75` / `100` / `125m` |
| 10000 | `1:10.000` | `0` / `50` / `100` / `150` / `200` / `250m` |
| 25000 | `1:25.000` | `0` / `125` / `250` / `375` / `500` / `625m` |
| 50000 | `1:50.000` | `0` / `250` / `500` / `750` / `1000` / `1250m` |

Casos adicionales para las pruebas (se deducen de las mismas reglas): E = 2500 → `12,5` / `25` / `37,5` /
`50` / `62,5m`; E = 1000000 → `1:1.000.000`, M6 = `25000m`; E = 333 → M2 = `1,67` (redondeo a 2 decimales).

### 4.5 Actualización del dibujo

1. Asegurar que existe la capa `CAJETIN` (color 7, Continuous). En Terra ya existe `CadUtil.EnsureLayer`.
2. Seleccionar los `INSERT` **de la presentación actual** (410 = `CTAB`).
   *Ojo:* el comentario de `CadUtil.SelectAll` dice "de espacio modelo", pero `Editor.SelectAll` selecciona en
   **todos** los espacios. Hay que añadir el filtro 410 o recorrer directamente el `BlockTableRecord` de la
   presentación.
3. Quedarse con las de nombre efectivo `AE_ESCALAS`, sin distinguir mayúsculas. En .NET:
   `((BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead)).Name` (patrón que ya existe
   en `PointService.cs` y `VegetationCommands.cs`).
4. Para cada inserción:
   - Si su capa no es `CAJETIN` (sin distinguir mayúsculas), cambiarla a `CAJETIN`.
   - Si tiene atributos: para cada `AttributeReference` cuyo `Tag` (sin distinguir mayúsculas) esté entre los 7,
     poner `TextString` = valor y `Layer` = `CAJETIN`. Los atributos con otros tags no se tocan.
   - En .NET, tras cambiar `TextString` de un atributo **con justificación distinta de Izquierda/Base**, llamar
     a `AdjustAlignment(db)` con `WorkingDatabase` = db (patrón ya existente en `CadUtil.AddText`). Si no, el
     texto puede quedar mal colocado hasta un `REGEN`.
   - Contar: inserciones con atributos (`cnt`) e inserciones sin atributos (`sinatt`).
5. Mensaje final (prefijos: `>>` éxito, `**` aviso o error):

| Situación | Mensaje (LISP, sin tildes) |
|---|---|
| `cnt` > 0 | `>> Escala actualizada a 1:10.000 en N insercion(es) de esta presentacion.` y, si además `sinatt` > 0: `** Aviso: N insercion(es) de "AE_ESCALAS" SIN atributos (no actualizadas).` |
| Solo `sinatt` > 0 | `** El bloque "AE_ESCALAS" existe (N insercion(es)) pero NO tiene atributos.` y `** Revisa que los textos sean ATTDEF y redefine el bloque (BEDIT + ATTSYNC).` |
| Ninguna | `** No se encontro ninguna insercion del bloque "AE_ESCALAS" en la presentacion actual (<nombre>).` |

En Terra los mensajes pueden llevar tildes, como el resto de los mensajes del complemento. Lo de quitarlas es
solo por la consola de AutoLISP.

---

## 5. Defectos o puntos débiles del LISP que Terra puede corregir

Ninguno de estos cambios cambia lo que el usuario ve en el flujo normal, pero **conviene confirmarlos con el
usuario** antes de aplicarlos, porque cambian el comportamiento en casos límite:

1. **Escala tecleada con punto de miles.** `distof "50.000"` devuelve **50**, no 50.000, así que teclear
   `50.000` (la forma natural de escribirlo en España) pone el cajetín a 1:50 sin avisar. Propuesta: aceptar
   `50000`, `50.000`, `50 000` y `1:50.000`. Una escala es un entero, así que el punto se puede tratar como
   separador de miles si el texto encaja con `^\d{1,3}(\.\d{3})+$`.
2. **Recuento demasiado optimista.** El LISP cuenta como "actualizada" toda inserción con atributos, aunque
   ninguno de sus tags coincida con `ESC_NUM`/`M1`…`M6`. Propuesta: contar solo las que tienen al menos un tag
   actualizado y avisar de los tags que faltan.
3. **Capas bloqueadas.** Si `CAJETIN` o la capa de la inserción están bloqueadas, `entmod` falla sin avisar en
   el LISP. En .NET, abrir `ForWrite` lanza `eOnLockedLayer`. Hay que decidir si desbloquear temporalmente o
   avisar; en cualquier caso, no fallar sin mensaje.
4. **Deshacer.** En .NET, hacer toda la actualización en **una transacción**, para que `H`/`U` la deshaga de
   una vez.
5. **Espacio modelo flotante** (§4.3): usar el viewport activo.
6. **Formato dependiente de `DIMZIN`** (§4.4): resuelto si se formatea en C#.

---

## 6. Historia de diseño (para no volver a cometer los mismos errores)

| Versión | Cambio | Lección |
|---|---|---|
| v1 | Escala por teclado, 7 atributos, todas las inserciones. | — |
| v2 | Nombre efectivo (bloques dinámicos) y mensajes de autodiagnóstico. | Las inserciones dinámicas se llaman `*U…`. |
| v3 | `getreal` en lugar de `getint`. | `getint` no pasa de 32.767 (1:50.000 fallaba). |
| v4 | Lectura de la escala del viewport (DXF 45/41). Selección con `entsel`. | `entsel` cogía la **polilínea del marco** superpuesta al borde del viewport. |
| v5 | `ssget "_+.:E:S"` con filtro `VIEWPORT`. | Funcionaba, pero obligaba a pulsar Intro para pasar a teclear la escala. |
| v6 | Prompt unificado (`initget 128` + `getpoint`) con micro-ventana de captura. | Exigía apuntar con precisión al borde, y OSNAP desviaba el clic. |
| **v7** | **Contención del punto** + OSNAP desactivado durante el prompt. **Solución definitiva.** | Cualquier clic dentro de la ventana vale. No volver a la designación. |
| v8 | Atributos forzados a la capa `CAJETIN`. | Los atributos nacían en la capa activa. |
| v9 | La inserción también se fuerza a `CAJETIN`. | AutoCAD inserta en la capa actual. |
| v10 | Ámbito limitado a la presentación actual (410 = `CTAB`). | Copiar el bloque entre presentaciones hacía que una ejecución cambiara todas. |
| v11 | Bloque renombrado `ESCALAS` → `AE_ESCALAS`. | Conflicto con el bloque `ESCALAS` de el programa de referencia (perfiles). |

---

## 7. Configuración

| Parámetro (LISP) | Valor | Significado |
|---|---|---|
| `esc:factor` | `1000.0` | mm de papel por unidad de modelo (modelo en metros, lo habitual en topografía) |
| `esc:nomblq` | `"AE_ESCALAS"` | Nombre del bloque. **Nunca `ESCALAS`.** |
| `esc:capa` | `"CAJETIN"` | Capa a la que se fuerzan la inserción y los atributos |

En Terra lo natural es una clase de opciones nueva en `UI/Settings.cs` (por ejemplo `ScaleBarOptions`, con
`Category`/`DisplayName`/`Description` en castellano como las demás), guardada en `config.xml`. Ver §8.3 sobre
cuándo mostrarla.

---

## 8. Propuesta de integración en INGEMISUR Terra

Esto es una propuesta para respetar la arquitectura de Terra (`Core` sin AutoCAD, `Cad` servicios, `Commands`
comandos `ITxxx`, `UI` diálogos y cinta). **El nombre del comando y el panel de la cinta los decide el usuario.**

### 8.1 Dónde va cada cosa

- **`Core/ScaleBar.cs`** (sin dependencias de AutoCAD): cálculo y formato de los 7 valores (§4.4), análisis del
  texto tecleado (§5.1) y fórmula escala ← (altura de vista, altura de papel, factor). Así se puede probar en
  `tests/CoreTests` con la tabla de §4.4.
- **`Cad/ScaleBarService.cs`**: localizar el viewport por contención (§4.3) y actualizar las inserciones de la
  presentación actual en una transacción (§4.5).
- **`Commands/`**: el comando, con `[CommandMethod("ITCP", "...", CommandFlags.Modal)]`, entrada en
  `GeneralCommands.Commands` (para `ITAYUDA`), botón en `RibbonBuilder`, fila en la tabla de comandos del
  `README.md` y, si procede, un paso en `ITPRUEBA`.

### 8.2 Nombre del comando

Siguiendo la convención de Terra, algo como **`ITESCALA`** (o `ITCAJESC`). El usuario está acostumbrado a
teclear **`AE`**:

- Mientras siga cargado `AUTOESC.lsp`, **no** registréis un comando .NET llamado `AE` ni `AUTOESC`. Dos
  definiciones con el mismo nombre (LISP y .NET) dan un comportamiento confuso, porque no queda claro cuál se
  ejecuta.
- Cuando Terra sustituya al LISP, el alias `AE` puede añadirse a Terra, o mantenerse en el `acad.pgp`. Que lo
  decida el usuario.

### 8.3 Sin diálogo en cada ejecución

Varios comandos de Terra abren `OptionsForm.Edit(...)` al empezar. **Este no debe hacerlo**: rompería la "baja
resistencia" (R5). Opciones aceptables: una palabra clave en el mismo prompt (por ejemplo `[Opciones]`, si no
complica la entrada arbitraria del número), un botón de opciones aparte en la cinta, o solo `config.xml`.

### 8.4 Criterios de aceptación

1. Plano con 3 presentaciones, cada una con su `AE_ESCALAS` **copiado y pegado** y su viewport a 1:1.000,
   1:5.000 y 1:10.000. Ejecutar el comando en cada una con un clic **en el interior** del viewport: cada
   cajetín queda con su escala y **los de las otras presentaciones no cambian**.
2. Clic dentro de un viewport cuyo borde tiene encima una polilínea de marco y con `SELECTIONCYCLING` = 2:
   se lee la escala del viewport, sin menú de ciclado de selección.
3. Viewport pequeño dentro de otro mayor: un clic en el pequeño lee el pequeño.
4. Clic fuera de todo viewport: mensaje y se vuelve a pedir, sin salir del comando.
5. Teclear `50000` en el mismo prompt, sin Intro previo: 1:50.000. (Si se aplica §5.1, también `50.000`).
6. Intro vacío: cancela sin tocar nada. Esc: cancela y `OSMODE` queda como estaba.
7. Bloque `AE_ESCALAS` dinámico, inserción insertada en otra capa y atributos en otra capa: todo acaba en
   `CAJETIN` con los valores correctos.
8. Dibujo que contiene **también** el bloque `ESCALAS` de el programa de referencia: no se toca.
9. Valores de la tabla de §4.4 exactos, con `DIMZIN` = 0 y con `DIMZIN` = 8.
10. Un solo `H` deshace toda la actualización.

---

## 9. Limitaciones conocidas y asumidas

- No actúa sobre bloques anidados dentro de otros bloques ni sobre xrefs.
- Los viewports dentro de bloques no se detectan.
- En viewports poligonales o recortados se usa el rectángulo envolvente.
- Solo la presentación activa (decisión de diseño, R4).

## 10. Glosario

**Regleta**: escala gráfica del cajetín (barra fija + rótulos `M1`…`M6`). **Cajetín**: rotulación del plano;
también es el nombre de la capa destino `CAJETIN`. **E**: denominador de la escala 1:E. **AE**: alias del
comando y nombre coloquial de la rutina. **Presentación**: layout de AutoCAD. **ATTSYNC**: paso obligado tras
redefinir los atributos del bloque. **RETICULA**: rutina LISP hermana (retícula de coordenadas ETRS89 sobre un
viewport) que comparte la localización por contención y la fórmula de la escala.

---

## Anexo A: código fuente de `AUTOESC.lsp` v11 (referencia)

```lisp
;;; ============================================================
;;; AUTOESC.lsp v11 - Actualiza escala numerica y grafica
;;; Rutina LISP desarrollada por INGEMISUR, S.L.
;;; v11: bloque renombrado de ESCALAS a AE_ESCALAS. El nombre
;;;      ESCALAS entraba en conflicto con el bloque homonimo que
;;;      usa REF para la escala de trazado de perfiles.
;;; v10: actua SOLO sobre la presentacion actual (filtro DXF 410
;;;      = CTAB). Cada layout conserva su propia escala: copiar el
;;;      bloque de una presentacion a otra ya no provoca que una
;;;      ejecucion cambie el cajetin de todas las presentaciones.
;;; v9: tambien la INSERCION del bloque se fuerza a la capa
;;;     CAJETIN (corrige inserciones hechas con otra capa activa).
;;; v8: los atributos se fuerzan a la capa CAJETIN al actualizar
;;;     (se crea si no existe). Configurable en esc:capa.
;;; v7: el clic localiza el viewport por CONTENCION del punto:
;;;     basta pinchar en cualquier lugar dentro de la ventana,
;;;     sin precision. OSNAP desactivado durante el prompt.
;;; v6: prompt UNIFICADO (initget 128 + getpoint): un clic designa
;;;     el viewport, o se teclea la escala directamente. Sin Enter
;;;     intermedio para cambiar de modo.
;;; v5: filtro (0 . "VIEWPORT") en la designacion: ignora
;;;     polilineas superpuestas y SELECTIONCYCLING.
;;; v4: lectura automatica de escala desde viewport.
;;; Bloque: AE_ESCALAS con atributos ESC_NUM, M1..M6
;;;
;;; Comandos: AUTOESC o AE (los dos son equivalentes)
;;;   - Pincha en cualquier punto DENTRO de la ventana grafica
;;;     para leer su escala,
;;;   - o teclea directamente la escala (ej. 50000) y Enter.
;;;   - Enter en vacio: cancela.
;;;
;;; v3: admite cualquier escala (getreal en vez de getint).
;;; v2: busqueda por nombre efectivo (bloques dinamicos).
;;; ============================================================

;; --------------------------------------------------------------
;; CONFIGURACION
;; --------------------------------------------------------------
;; Unidad del espacio modelo expresada en mm (papel siempre en mm):
;;   modelo en METROS      -> 1000.0   (topografia, lo habitual)
;;   modelo en MILIMETROS  -> 1.0
;;   modelo en CENTIMETROS -> 10.0
(setq esc:factor 1000.0)

;; Nombre del bloque de escala. NO usar "ESCALAS": es el nombre del
;; bloque de escala de perfiles de REF y entraria en conflicto.
(setq esc:nomblq "AE_ESCALAS")

;; Capa en la que deben quedar los atributos (numeros) del bloque.
;; Se fuerza en cada actualizacion; si no existe, se crea.
(setq esc:capa "CAJETIN")

;; --------------------------------------------------------------
;; AUXILIARES
;; --------------------------------------------------------------

;; Formatea un numero: entero sin decimales, si no con 2 (coma)
(defun esc:fmt (v)
  (if (< (abs (- v (fix v))) 1e-6)
    (itoa (fix v))
    (vl-string-translate "." "," (rtos v 2 2))
  )
)

;; Separador de miles con punto: 10000 -> "10.000"
(defun esc:miles (n / s len res i)
  (setq s (itoa n) len (strlen s) res "" i 0)
  (while (< i len)
    (setq res (strcat (substr s (- len i) 1) res)
          i   (1+ i))
    (if (and (= (rem i 3) 0) (< i len))
      (setq res (strcat "." res))
    )
  )
  res
)

;; Lee la escala 1:N de una ventana grafica (entidad VIEWPORT).
;; DXF 45 = altura de la vista en unidades de modelo
;; DXF 41 = altura de la ventana en unidades de papel (mm)
;; N = (45/41) * esc:factor, redondeado a entero.
;; Devuelve N (entero) o nil si la entidad no es un viewport.
(defun esc:vpescala (ent / ed)
  (setq ed (entget ent))
  (if (and ed (= (cdr (assoc 0 ed)) "VIEWPORT"))
    (fix (+ 0.5 (* esc:factor
                   (/ (cdr (assoc 45 ed)) (cdr (assoc 41 ed))))))
    nil
  )
)

;; Crea la capa si no existe (color blanco/negro 7, linea continua)
(defun esc:asegcapa (capa)
  (if (not (tblsearch "LAYER" capa))
    (entmake (list '(0 . "LAYER")
                   '(100 . "AcDbSymbolTableRecord")
                   '(100 . "AcDbLayerTableRecord")
                   (cons 2 capa)
                   '(70 . 0)
                   '(62 . 7)
                   '(6 . "Continuous")))
  )
)

;; Devuelve el VIEWPORT de la presentacion actual que CONTIENE el
;; punto pt (coords. de papel), o nil si no hay ninguno.
;; - Descarta el viewport principal de papel (DXF 69 = 1).
;; - Si hay varios anidados/solapados, devuelve el de menor area.
;; - Ventanas recortadas no rectangulares: se usa su rectangulo
;;   envolvente (centro 10, ancho 40, alto 41).
(defun esc:vpen (pt / ss n ename ed cx cy w h a best besta x y)
  (setq ss (ssget "_X"
             (list '(0 . "VIEWPORT") (cons 410 (getvar "CTAB")))))
  (setq x (car pt) y (cadr pt) best nil besta nil n 0)
  (if ss
    (repeat (sslength ss)
      (setq ename (ssname ss n)
            ed    (entget ename))
      (if (/= (cdr (assoc 69 ed)) 1)     ; no es el vp. de papel
        (progn
          (setq cx (car  (cdr (assoc 10 ed)))
                cy (cadr (cdr (assoc 10 ed)))
                w  (cdr (assoc 40 ed))
                h  (cdr (assoc 41 ed)))
          (if (and (<= (abs (- x cx)) (+ (/ w 2.0) 0.1))
                   (<= (abs (- y cy)) (+ (/ h 2.0) 0.1)))
            (progn
              (setq a (* w h))
              (if (or (null besta) (< a besta))
                (setq best ename besta a)
              )
            )
          )
        )
      )
      (setq n (1+ n))
    )
  )
  best
)

;; --------------------------------------------------------------
;; COMANDO PRINCIPAL
;; --------------------------------------------------------------
(defun c:AUTOESC (/ e r in vp osm fin m2 m3 vals ss n ename obj ed ent
                 tag par cnt sinatt efn)
  (vl-load-com)
  (setq e nil)

  ;; ---------- ENTRADA: clic en viewport O teclear la escala ----------
  ;; initget 128 (entrada arbitraria) + getpoint: el mismo prompt
  ;; acepta un CLIC (devuelve punto) o TECLEAR el numero (devuelve
  ;; cadena). Sin cambio de modo.
  ;; El clic puede caer en CUALQUIER punto INTERIOR del viewport
  ;; (o su borde): se localiza por contencion del punto, no por
  ;; designacion, asi que no requiere precision, ignora polilineas
  ;; superpuestas y no interfiere con SELECTIONCYCLING.
  ;; El OSNAP se desactiva solo durante este prompt.
  (setq osm (getvar "OSMODE"))
  (setvar "OSMODE" 0)
  (while (and (null e) (/= fin T))
    (initget 128)
    (setq in (getpoint
      "\nPincha dentro de la ventana grafica o teclea la escala 1: "))
    (cond
      ;; --- Clic: localizar el viewport que contiene el punto ---
      ((listp in)
       (setq vp (esc:vpen in))
       (if vp
         (progn
           (setq e (esc:vpescala vp))
           (if e
             (princ (strcat "\nEscala leida del viewport: 1:"
                            (esc:miles e)))
           )
         )
         (princ "\n** Ese punto no cae dentro de ninguna ventana grafica. Repite, o teclea la escala.")
       )
      )
      ;; --- Cadena tecleada: interpretarla como numero ---
      ((= (type in) 'STR)
       (setq r (distof in 2))
       (if (and r (> r 0.0))
         (setq e (fix (+ r 0.5)))
         (princ "\n** Escala no valida. Repite.")
       )
      )
      ;; --- Enter en vacio: cancelar ---
      (T (setq fin T))
    )
  )
  (setvar "OSMODE" osm)

  ;; ---------- PROCESO ----------
  (if (and e (> e 0))
    (progn
      (setq m2   (/ e 200.0)
            m3   (/ e 100.0)
            vals (list
                   (cons "ESC_NUM" (strcat "1:" (esc:miles e)))
                   (cons "M1" "0")
                   (cons "M2" (esc:fmt m2))
                   (cons "M3" (esc:fmt m3))
                   (cons "M4" (esc:fmt (+ m3 m2)))
                   (cons "M5" (esc:fmt (+ m3 (* 2 m2))))
                   (cons "M6" (strcat (esc:fmt (+ m3 (* 3 m2))) "m"))
                 )
            cnt    0
            sinatt 0
      )
      ;; Garantiza que la capa de destino existe
      (esc:asegcapa esc:capa)
      ;; Solo las inserciones de la PRESENTACION ACTUAL (DXF 410 =
      ;; CTAB): cada layout conserva su propia escala. El nombre se
      ;; comprueba por nombre EFECTIVO (compatible con bloques
      ;; dinamicos)
      (setq ss (ssget "_X"
                 (list '(0 . "INSERT") (cons 410 (getvar "CTAB")))))
      (if ss
        (progn
          (setq n 0)
          (repeat (sslength ss)
            (setq ename (ssname ss n)
                  obj   (vlax-ename->vla-object ename)
                  efn   (strcase
                          (if (vlax-property-available-p obj 'EffectiveName)
                            (vla-get-effectivename obj)
                            (vla-get-name obj)))
            )
            (if (= efn (strcase esc:nomblq))
              (progn
                ;; fuerza la capa de la INSERCION del bloque (DXF 8):
                ;; corrige bloques insertados con otra capa activa
                (setq ed (entget ename))
                (if (/= (strcase (cdr (assoc 8 ed))) (strcase esc:capa))
                  (progn
                    (entmod (subst (cons 8 esc:capa) (assoc 8 ed) ed))
                    (entupd ename)
                  )
                )
                (if (= 1 (cdr (assoc 66 (entget ename))))
                  (progn
                    (setq ent (entnext ename))
                    (while (and ent
                                (= (cdr (assoc 0 (setq ed (entget ent))))
                                   "ATTRIB"))
                      (setq tag (strcase (cdr (assoc 2 ed))))
                      (if (setq par (assoc tag vals))
                        (progn
                          ;; actualiza el valor del atributo
                          (setq ed (subst (cons 1 (cdr par)) (assoc 1 ed) ed))
                          ;; fuerza la capa de destino (DXF 8)
                          (setq ed (subst (cons 8 esc:capa) (assoc 8 ed) ed))
                          (entmod ed)
                          (entupd ent)
                        )
                      )
                      (setq ent (entnext ent))
                    )
                    (setq cnt (1+ cnt))
                  )
                  (setq sinatt (1+ sinatt))
                )
              )
            )
            (setq n (1+ n))
          )
        )
      )
      ;; ---------- RESULTADO ----------
      (cond
        ((> cnt 0)
         (princ (strcat "\n>> Escala actualizada a 1:" (esc:miles e)
                        " en " (itoa cnt)
                        " insercion(es) de esta presentacion."))
         (if (> sinatt 0)
           (princ (strcat "\n** Aviso: " (itoa sinatt)
                          " insercion(es) de \"" esc:nomblq
                          "\" SIN atributos (no actualizadas)."))
         )
        )
        ((> sinatt 0)
         (princ (strcat "\n** El bloque \"" esc:nomblq "\" existe ("
                        (itoa sinatt)
                        " insercion(es)) pero NO tiene atributos."
                        "\n** Revisa que los textos sean ATTDEF y "
                        "redefine el bloque (BEDIT + ATTSYNC)."))
        )
        (T
         (princ (strcat "\n** No se encontro ninguna insercion del bloque \""
                        esc:nomblq "\" en la presentacion actual ("
                        (getvar "CTAB") ")."))
        )
      )
    )
    (princ "\n** Operacion cancelada o escala no valida.")
  )
  (princ)
)

;; --------------------------------------------------------------
;; ALIAS DEL COMANDO
;; Los tres nombres ejecutan la misma rutina:
;;   AUTOESC    - nombre original
;;   AE      - atajo rapido (2 teclas)
;; --------------------------------------------------------------
(defun c:AE      () (c:AUTOESC))

(princ "\nAUTOESC.lsp v11 cargado (bloque AE_ESCALAS). Comandos: AUTOESC o AE -> pincha dentro del viewport o teclea la escala (solo presentacion actual).")
(princ)

```
