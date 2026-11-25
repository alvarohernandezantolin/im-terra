# Ficheros del vial de el programa de referencia que lee y escribe IM-Terra

Descripción de los formatos de texto con los que el programa de referencia guarda la obra lineal y de cómo los tratan las clases de `IMTerra.Core` (`src/IMTerra.Core/Road/`). Todo lo que se dice aquí se dedujo **observando los ficheros de ejemplo de el programa de referencia y los que genera la propia aplicación**; no reproduce documentación de terceros. Lo que no se ha podido confirmar está marcado como *sin confirmar*.

Las clases no dependen de ningún CAD: se prueban con `tests/CoreTests` (ver el final).

## Convenciones comunes

- **Texto.** Se lee y se escribe como **Latin-1 (un byte por carácter)**: así los bytes vuelven idénticos aunque una misma cabecera mezcle ANSI y UTF-8 (`RoadText.ReadAllText` / `WriteAllText`).
- **Fin de línea.** Todos los ficheros de datos de los ejemplos usan CRLF y terminan en salto de línea. La lectura acepta también LF y la falta de salto final; la escritura **siempre** produce CRLF y salto final.
- **Números.** Siempre con punto decimal, sea cual sea la cultura del equipo (`RoadText.TryParseNumber`). Se rechazan la coma decimal, `NaN` y los infinitos. El **cero negativo** (`-0.000`) aparece en ficheros reales y se conserva: `RoadText.FormatFixed` reproduce `printf("%W.Df")` con su signo y es idéntico en .NET Framework y en .NET 8 (`ToString("F3")` no lo es).
- **Columnas de ancho fijo.** El ancho incluye el hueco entre campos (no hay separador adicional salvo que se indique). Un valor más ancho que su columna no se trunca.
- **Líneas en blanco** al principio, entre registros o al final se ignoran al leer.
- **Lo que no se reconoce.** Una línea que no encaja en ninguna estructura del formato se conserva y se anota como aviso (`Issues`, con fichero y número de línea); una línea reconocible con un valor no numérico es un error (`RoadFormatException`, sin datos parciales).
- **Escritura.** `ToText(documento)` devuelve el texto y `Write(documento, ruta, sobrescribir)` lo guarda de forma atómica (fichero temporal en la misma carpeta; no toca un destino existente salvo que se pida). Un modelo incoherente (PK que decrecen, valores no finitos, textos con saltos de línea…) no se escribe (`ArgumentException`). **No se valida la geometría** (relación entre longitud, radio y azimut, solape de acuerdos…).

## `.EJE` — eje en planta (`EjeFile`)

```
* <norma> <velocidad> <entero>        cabecera opcional, p. ej. «* Generica   80.000 0»
<línea en blanco>                     solo si hay cabecera
<elemento 1>
…
<elemento N>                          el último es el punto final
<línea en blanco><línea en blanco>    solo si el eje conserva sus alineaciones
<alineación 1>
…
```

- **Cabecera:** `* ` + norma (sin espacios) + espacio + velocidad `%8.3f` + espacio + un entero (0 en todos los ejemplos; significado sin confirmar, se conserva como texto). Valores vistos: `Generica`, `ES-31IC-1`, `ES-REF3`. Hay ejes sin cabecera (de versiones anteriores).
- **Elemento** (inicio de una recta, arco o clotoide): `%15.8f%21.8f%21.8f%16.8f%16.8f%16.8f` = PK, X, Y, **azimut en grados centesimales**, parámetro A de clotoide y radio con signo (positivo a derechas, negativo a izquierdas; 0 en rectas). La longitud de cada elemento es la diferencia de PK con el siguiente.
- **Alineaciones** (tabuladores; números con seis decimales; el primer campo es el código):

| Código | Tipo (nombre de la ventana «Calcular Alineaciones») | Campos |
|---|---|---|
| `10` | Fija 2P1R (dos puntos y un radio) | `X1 Y1 X2 Y2 Radio A1 A2 Retranqueo` (radio 0 = recta; A1 y A2 son las clotoides de entrada y salida) |
| `20` | Móvil | `Radio A1 A2` |
| `30` | Giratoria | `X Y Radio A1 A2 Distancia` (X, Y es el punto de paso) |

  Otros códigos o números de campos se conservan sin interpretar (`EjeAlignment`, con aviso). Los códigos de las demás alineaciones de el programa de referencia (acopladas, retroacopladas, enlace, fija con tres puntos…) *no se han observado*.
- Calcular o resolver alineaciones no es cosa de estas clases: el programa de referencia recalcula el eje con un método iterativo y sus nodos pueden diferir unos milímetros al recalcular.

## `.LON` — perfil longitudinal del terreno (`LonFile`)

```
*<ruta del .EJE>                      0, 1 o 2 líneas de cabecera: eje y/o superficie
*<ruta de la superficie>
<PK %8.3f><cota %9.3f> <comentario>   una línea por corte; el comentario es opcional
```

El comentario es texto libre (`REF`, `Punto Singular,REF`…); los PK pueden repetirse pero no decrecen. Los ficheros de otras versiones usan PK de 9 o 10 caracteres: se leen igual y se reescriben con el ancho de el programa de referencia.

## `.TRA` — perfiles transversales (`TraFile`)

```
*<ruta del .EJE>                      0, 1 o 2 líneas de cabecera
*<ruta de la superficie>
<PK %8.3f><desplazamiento %9.3f><cota %9.3f> <capa>
```

Un perfil son las líneas consecutivas con el mismo PK; el desplazamiento es negativo a la izquierda del eje y crece dentro del perfil. La capa (`REF` en los ejemplos) es el resto de la línea. Una línea con `*` tras los datos (perfil incompleto, según la documentación del programa; sin ejemplo real) se conserva como línea no reconocida.

## Rutas de las cabeceras `*ruta` (`.LON` y `.TRA`)

- Los **espacios de la ruta se escriben como `|`** (`ruta|ñandú`); `|` no puede estar en una ruta de Windows, así que es reversible.
- La **codificación no es uniforme** dentro de un mismo fichero: el programa de referencia escribe la ruta del eje en ANSI (Windows-1252) y la de la superficie en UTF-8. Se leen ambas (`RoadText.DecodePath`: UTF-8 si los bytes lo son, y si no Windows-1252) y el texto bruto de cada línea se conserva (`HeaderLines`) para reescribir los mismos bytes.
- El eje y la superficie se distinguen por la extensión (`.EJE` frente a lo demás), porque una cabecera puede traer solo una. `SetEjePath` / `SetSurfacePath` codifican una ruta nueva (espacios como `|`; eje en ANSI y superficie en UTF-8). *Sin confirmar:* qué codificaciones admite el programa de referencia para una ruta nueva.

## `.RAS` — rasante (`RasFile`)

Un vértice por línea (los vértices son las intersecciones de las rectas de la rasante; la cota es la del vértice, no la del punto de tangencia):

```
<PK %13.6f><cota %12.6f><parámetro %10.3f><tangente %9.3f><flecha %9.3f> <letra>[<parámetro salida %9.3f><tangente salida %9.3f>]
<PK %10.3f><cota %9.3f>               variante corta de dos columnas, con un espacio final
```

- La **letra** es el tipo de acuerdo: `P` parabólico (parámetro = Kv) y `C` circular (parámetro = radio). Los vértices sin acuerdo (extremos) llevan `P` y ceros.
- Acuerdo parabólico: tangente = Kv·|Δi|/2 y flecha = tangente²/(2·Kv) (Δi, diferencia de pendientes en tanto por uno). Circular: tangente = R·tan(Δ/2).
- **Acuerdo asimétrico:** tras la letra se añaden dos campos con el parámetro y la tangente de la rama de salida.
- *Sin confirmar:* acuerdos circulares asimétricos y rasantes con dos calzadas.

## `.PER` y `.SOB` — peraltes y sobreanchos (solo lectura: `PerFile`, `SobFile`)

`.PER`: `<PK %8.3f> <valor %6.3f> <valor %6.3f>[ B]`. `.SOB`: `<PK %9.3f> <valor %6.3f> <valor %6.3f>`. Los dos valores son el de cada lado (peralte en % o sobreancho en m); el orden izquierda/derecha y el significado de la marca `B` (aparece en tramos de bombeo) están *sin confirmar* y se entregan tal cual.

## `.PRJ` — proyecto (solo lectura: `PrjFile`)

XML UTF-8 con raíz `ProyectoREF5`: elementos `Elemento` (`Fichero` relativo a la carpeta del proyecto, `Descripcion`, `Obsoleto`, `Expandido`, y opcionalmente `Influencias` y `Dependencias` con nombres de ficheros), `Parametro` (`Nombre`, `Valor`) y `TabIndex`. Se procesa con el DTD prohibido y sin resolver recursos externos. Ojo: **otros ficheros con la misma extensión no son proyectos** (p. ej. la proyección de un shapefile, texto WKT): se rechazan con «no es un proyecto de REF».

## `.lgn` y `.tgn` — parámetros de generación de perfiles (solo lectura: `ProfileParamFile`)

Acompañan a los `.LON` (`.lgn`) y a los `.TRA` (`.tgn`) que genera el programa de referencia. Tres líneas con rutas (perfil, eje y superficie o malla; aquí los espacios **no** se sustituyen y la tercera ruta va en UTF-8) y después líneas de valores separados por tabuladores, copia de lo introducido en el diálogo de generación. el programa de referencia no los necesita para abrir un perfil, solo para regenerarlo; se entregan sin interpretar.

## Pruebas

`tests/CoreTests` contiene las pruebas `Vial: …` (métodos `TestRoad*`). Las que usan ficheros de el programa de referencia necesitan carpetas **externas al repositorio** (no se suben ficheros ni dibujos de terceros):

- `ITCP_EJEMPLOS25`: ejemplos de el programa de referencia (por defecto `C:\REF25_Ejemplos`).
- `ITCP_PRUEBAS25`: ficheros generados con el programa de referencia para las pruebas (sin valor por defecto; sin ella esas pruebas se omiten con aviso).
- `ITCP_SIN_EJEMPLOS25=1`: omite todas las que necesitan datos externos.

Las pruebas sintéticas (textos en memoria) se ejecutan siempre.
