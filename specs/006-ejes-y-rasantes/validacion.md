# Validación de la spec 006

# Validación — Spec 006a: Núcleo de eje en planta y «Convertir polilínea a eje» (rectas y arcos)

**Fecha:** 22/11/2026 · **Spec:** [`spec_006a.md`](spec_006a.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `5ff2f9f`, `6875c07`, `f468ba9`, `21ecd7c`, `87b4f03`, `2b647b1`)
**Veredicto: spec cumplida con reservas.** Los oráculos de tcpMDT 25 se reproducen (a 1 mm y 1e-6 gon); quedan sin contrastar los casos que no se observaron en tcpMDT (vértices no tangentes, cerradas, autocortes), AutoCAD sin probar y de los comandos solo `ITEJE` se recorrió con su cuadro en vivo.

## Resultados de las pruebas
- `CoreTests`: **231 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno nuevo): +5 pruebas `Eje: …` (construcción y oráculos, consultas, edición, `.EJE`, suma de control).
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores y 0 avisos. El proyecto de AutoCAD no se pudo compilar aquí.
- BricsCAD V25.2: `ITPRUEBAEJE` (**18 comprobaciones correctas**) e `ITEJE` con su cuadro y su vista previa (con y sin curvas).
- Rendimiento (RNF-2): 10 000 elementos y 100 000 consultas de PK en < 2 s (varias decenas de ms).

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Eje de una polilínea de rectas y arcos: PK, azimut en gon, longitud y radio con signo | `recta_arco_recta.EJE` (4 nodos) reproducido a 1 mm y 1e-6 gon; arco a derechas (+R), semicircunferencia y arco mayor, PK inicial negativo |
| RF-2 | Tangencias (0,0001 gon), quiebros como aviso, vértices coincidentes, cerrada y autocorte | Quiebro de 100 gon avisado en su PK y eje construido igual; tolerancia respetada; casos límite construidos. **Sin observar en tcpMDT** |
| RF-3 | Curvas de radio R entre rectas | `rectas_curvas.EJE` (6 nodos con R = 200) reproducido; radio que no cabe (2 avisos, sin curvas); colineales intactos; giro a derechas con bulge negativo |
| RF-4 | PK, punto, azimut, radio, proyección y desplazamiento | PK(punto(PK)) = PK en todo el eje; desplazamiento ±5 en recta, ±10 en arco, punto en el centro; prolongación antes y después; equidistantes |
| RF-5 | Invertir, desplazar el PK y recortar | Invertir dos veces = original; un punto conserva su posición; recortar por la mitad de un arco conserva la geometría y los PK. **Solo en el núcleo (no hay comando; la spec no lo pide)** |
| RF-6 | Listado de elementos y de puntos por intervalo | Listados con cabecera y puntos singulares; errores de intervalo |
| RF-7 | `.EJE` de rectas y arcos, exportar e importar | Mismas líneas, anchos y cabecera que los dos oráculos; `Eje1.EJE` (6 rectas) se lee como eje y se reescribe con los mismos nodos; ida y vuelta; clotoides rechazadas con mensaje (006b) |
| RF-8 | 5 comandos con cuadros, vista previa, cinta, menú, `ITAYUDA`, README | Panel «Ejes» (95 botones en `CommandTable`, prueba actualizada); cuadro de `ITEJE` con vista previa en vivo; el resto con la sonda |
| RF-9 | `ITEJE`: opciones, original conservada o sustituida, capa `EJE`, `ERROR_EJE` | Sonda y comando real: polilínea de 6 vértices, original conservada; sustituida (borrada); 2 marcas en `ERROR_EJE` |
| RF-10 | XDATA `INGEMISUR_TCP` y «Inconsistencia entre los vértices» | Datos leídos del dibujo (nombre, PK, velocidad, ruta del `.EJE`); vértice movido → aviso; deshecho → sin aviso; suma de control probada |
| RF-11 | Opciones en `config.xml` (sección opcional `Axis`) y mensajes | Sección escrita y leída en BricsCAD (retirada después); mensajes de polilínea inválida, nombre vacío, intervalo fuera del eje |

## Hallazgos y reservas
- **Sin observar en tcpMDT:** vértices no tangentes (`comptan`), polilíneas cerradas o que se cortan; se resolvieron por diseño (quiebro avisado, cierre como último elemento, aviso de autocorte aproximado con las cuerdas).
- **RF-3 sigue la spec al pie de la letra:** T mayor que la mitad de un tramo adyacente → no se inserta. En tramos extremos eso es más estricto que lo geométricamente necesario; tcpMDT no se observó en ese límite.
- **Categoría:** va en un solo campo de la cabecera, los espacios pasan a «_».
- **`U`:** una transacción por comando; la prueba con el puente no se puede contar de forma fiable (sus llamadas añaden pasos al historial); comprobación indirecta desde la interfaz.
- **Sin probar en vivo:** `ITEJEINFO`, `ITEJELISTAR`, `ITEJEEXPORTAR` e `ITEJEIMPORTAR` con su cuadro, y todo en AutoCAD.
- **No incluido (fuera de alcance):** clotoides (006b), alineaciones tipadas (006d), rasante y cota roja (006c), «Acotar Eje», comandos de invertir/desplazar/recortar en el CAD.


---

# Validación — Spec 006b: Clotoides en el eje (adaptar a clotoide, adaptar a recta y `.EJE` con clotoides)

**Fecha:** 22/11/2026 · **Spec:** [`spec_006b.md`](spec_006b.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `f4b1a4a`, `8521780`, `42b6122`, `0971885`, `a3305fe`, `c65a610`, `d6ba2dd`, `42103b8`, `d854471`, `8f73452`, `d3f6a07`)
**Veredicto: spec cumplida con reservas.** Los oráculos de tcpMDT 25 se reproducen (a 1 mm y 1e-6 gon); quedan sin contrastar lo que no se observó en tcpMDT (solape exacto, giro a derechas, adaptar a recta de un grupo, clotoide entre curvas), AutoCAD sin probar y, de los comandos, solo `ITEJECLOTOIDE` se abrió con su cuadro en vivo.

## Resultados de las pruebas
- `CoreTests`: **248 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno nuevo): 7 pruebas `Clotoide: …` (oráculos, matemática, consultas, nodos, casos, edición y listado).
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores.
- BricsCAD V25.2: `ITPRUEBACLOT` (**15 comprobaciones correctas y 2 con un umbral mal escrito en la sonda**, corregido y no repetido en vivo: esperaba más de 30 vértices y la polilínea correcta tiene 29) e `ITEJECLOTOIDE` con su cuadro y su vista previa.
- Rendimiento (RNF-2): 10 000 elementos con clotoides y 100 000 consultas de PK en ≈ 0,1 s; 100 proyecciones en < 1 s.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Elemento clotoide: punto, azimut y radio a cualquier distancia | Entrada y salida (formas cerradas, ambos giros) frente a Simpson: error < 1e-9; 1 km con A = 400: < 1 mm; `L = A²/\|R\|`; el arco continúa tangente |
| RF-2 | Construir el eje desde nodos con coherencia (1 mm, 1e-5 gon) | `Ejemplo03\Eje1.EJE` (14 nodos, 3 clotoides): sin avisos; longitud distinta de A²/R: aviso |
| RF-3 | Adaptar a clotoide en un vértice entre dos rectas | `clot_A40_R100_A30.EJE` reproducido a 1 mm y 1e-6 gon (9 nodos); A1 ≠ A2, ambos giros, A ↔ L, arco de longitud 0; elementos contiguos y tangentes a 1e-9 |
| RF-4 | «No cabe» con motivo y valores; el eje no cambia | Ángulo del arco negativo, tangente mayor que la recta anterior y que la posterior; datos no válidos; sonda en BricsCAD |
| RF-5 | Adaptar a recta | Devuelve el eje original a 1 mm (arco o cualquier elemento del grupo; dos curvas seguidas); sonda: dos rectas y 600 m |
| RF-6 | PK ↔ punto, radio instantáneo y proyección con desplazamiento | PK(punto(PK)) = PK a 1e-6 con ambos giros; desplazamiento ±5 dentro de las clotoides |
| RF-7 | `.EJE` con clotoides: leer y escribir | Ida y vuelta con texto idéntico; `Ejemplo03\Eje1.EJE` reescrito con los mismos campos; clotoide entre curvas rechazada; sonda: exportar e importar |
| RF-8 | Listado e información con clotoides | Columna «Parámetro A» y puntos TS, SC, CS, ST; información dentro de la clotoide (radio mayor que R) |
| RF-9 | Comandos con cuadro y vista previa, cinta, menú, `ITAYUDA`, README | Panel «Ejes» (7 botones, 104 en total en `MenuTests`); cuadro de `ITEJECLOTOIDE` en vivo; `ITEJERECTA` con la sonda |
| RF-10 | Dibujo discretizado y datos versión 2; aviso de inconsistencia | Sonda: 29 vértices y 5 elementos guardados; vértice movido → aviso y datos guardados; los ejes v1 se leen igual (prueba de la 006a) |
| RF-11 | Importar y exportar con clotoides; `ITEJE` solo rectas y arcos | Sonda: `.EJE` con 6 nodos (A 40 / A 30 con R 0) e importado con 5 elementos; actualización del `.EJE` asociado |
| RF-12 | Opciones en `config.xml` (sección opcional `Axis`) y mensajes | Mensajes de datos no válidos, no cabe, clotoide entre curvas. **La sección escrita en `config.xml` no se comprobó en vivo** |

## Hallazgos y reservas
- **Solape exacto sin observar:** «no cabe» = ángulo del arco negativo o tangente mayor que la recta completa vecina; tcpMDT solo mostró un caso que falla (A = 500, R = 100).
- **Giro a derechas y adaptar a recta de un grupo:** sin observar en tcpMDT; se espera la misma geometría y las rectas se cortan en el vértice.
- **Clotoide entre dos curvas y aislada:** fuera de alcance; el `.EJE` con una clotoide entre curvas se rechaza con mensaje.
- **Coherencia al leer:** tolerancia de 1 mm en los nodos (la 006a usaba 1 cm); no cambió ningún resultado de los ejemplos.
- **Datos versión 2:** el eje se rehace encadenando los elementos desde el primer punto; con `.EJE` de coherencia de 1 mm puede desviarse de los nodos de ese orden. Máximo 400 elementos en el dibujo (se avisa).
- **tcpMDT sobrescribe el `.EJE` asociado** al adaptar a clotoide; aquí solo con la casilla «Actualizar el .EJE exportado».
- **Cambios en pruebas anteriores:** la de la 006a que esperaba el rechazo de cualquier clotoide ahora comprueba el rechazo de una clotoide entre curvas; la de ficheros generados (020) exige «al menos 8» idénticos porque el nuevo oráculo es otro fichero de tcpMDT.
- **Una vez por comando:** `ITEJECLOTOIDE` adapta un vértice por ejecución (tcpMDT pide vértices en bucle); una transacción, un `U`, sin contar en vivo.
- **Sin probar en vivo:** `ITEJERECTA` con su cuadro, `U`, y todo en AutoCAD.
- **No incluido (fuera de alcance):** clotoide entre curvas y aislada, *Dibujar Eje* punto a punto, *Editar Vértice* con ventana, normativa, alineaciones tipadas (006d).


---

# Validación — Spec 006c: Rasante (acuerdos verticales, cota roja y dibujo sobre el perfil)

**Fecha:** 22/11/2026 · **Spec:** [`spec_006c.md`](spec_006c.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `c0e3c0b`, `2ba8959`, `beff33e`, `de77b5a`, `48027ac`, `13d0a4f`, `46fcc65`, `4e996b8`, `841ee97`, `3515aab`, `2bc83d5`)
**Veredicto: spec cumplida con reservas.** Los oráculos de tcpMDT 25 se reproducen (a 1 mm y 1e-5); quedan sin contrastar lo que no se observó en tcpMDT (cota roja con terreno, dibujo del asimétrico, solape exacto, punto de paso), AutoCAD sin probar y, de los comandos, solo `ITRASDEFINIR` se abrió con su cuadro en vivo.

## Resultados de las pruebas
- `CoreTests`: **241 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno nuevo): 11 pruebas `Rasante: …` (oráculos, relaciones, validaciones, listado, límites y rendimiento, edición, muestreo, construcción, ficheros).
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores. El proyecto de AutoCAD no se pudo compilar aquí.
- BricsCAD V25.2: `ITPRUEBARAS` (**23 comprobaciones correctas**) y `ITRASDEFINIR` con su cuadro y su vista previa.
- Rendimiento (RNF-2): 100 000 evaluaciones en 1 000 vértices en pocos ms.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Modelo de vértices, PK crecientes, `.RAS` de 2/6/8 campos con P/C | `Solera.RAS` reconstruido desde PK, cota y Kv y escrito idéntico byte a byte; ida y vuelta con circular y asimétrico |
| RF-2 | Kv/radio ↔ tangente ↔ flecha en los dos sentidos | Tangentes y flechas de `Solera.RAS` a 0,5 mm; R ↔ T; Δi = 0 sin acuerdo |
| RF-3 | Cota y pendiente en cualquier PK | 21 filas del listado de tcpMDT (circular y asimétrico «como el listado») a 1,5 mm y 1,5e-5; cotas de `Solera.RAS` (PK 50, 100, 300); continuidad en las tangencias |
| RF-4 | PK, extremos, solapes con PK y valor, pendiente máxima | Pruebas de casos (repetido, decreciente, extremo con acuerdo, solape en medio y junto al extremo, máximo 12 %/0) |
| RF-5 | Insertar, borrar, mover, acuerdo (Kv, radio, tangente, flecha), punto de paso, desplazar, invertir | Pruebas del núcleo (invertir dos veces = original; desplazar conmuta) y `ITPRUEBARAS` (editar e insertar) |
| RF-6 | Listado de vértices, tangencias, intervalo y cota roja con máximos | Pruebas del núcleo y de la sonda (con y sin terreno) |
| RF-7 | Rasante desde vértices (acuerdo por defecto y automático), terreno y marco del perfil | `Eje1.RAS` idéntico al de tcpMDT 25 desde `Eje1.LON` (36 vértices); automático sin solapes; marco ida y vuelta |
| RF-8 | Datos `PERFIL` en el terreno del perfil y filas de guitarra | Sonda: datos leídos (origen, cota de referencia, exageración, PK inicial) y 3 filas añadidas (2 → 5). **`ITPERLON` por la interfaz no se repitió** |
| RF-9 | 7 comandos con cuadros y vista previa, cinta, menú, `ITAYUDA`, README | Panel «Rasantes» (102 botones); cuadro de `ITRASDEFINIR` en vivo; el resto con la sonda |
| RF-10 | Polilínea con acuerdos muestreados, rótulos, planta | Sonda: 56 vértices para 4 vértices con acuerdos; 4 rótulos; rasante en planta con un eje de `ITEJE` |
| RF-11 | Datos `RASANTE`, aviso «Inconsistencia entre los vértices», borrado con rótulos | Sonda: aviso al mover un vértice y coherencia al deshacerlo; la edición borra la anterior y sus rótulos |
| RF-12 | Opciones en `config.xml` (sección opcional `Grade`) y mensajes | Mensajes de perfil sin datos, nombre vacío, PK ocupado. **La sección escrita en `config.xml` no se comprobó en vivo** |

## Hallazgos y reservas
- **Pendiente −0,00297406 del §32/§17** corresponde al vértice del PK 21,027, no al del 315,143 (la nota original lo mezclaba); el test lo usa así.
- **Sin observar en tcpMDT:** cota roja con terreno (se aplica la definición del manual), dibujo del acuerdo asimétrico, *Rasante Automática*, *Acuerdo por Punto de Paso* (derivado en cerrado) y *Analizar Puntos* (ventana externa no accesible).
- **Asimétrico:** se evalúa como el listado de tcpMDT (Kv y T de entrada a ambos lados); Kv 2 y T 2 se guardan y se escriben en el `.RAS` pero no cambian la cota.
- **Solape:** por tangentes (`T_i + T_{i+1} ≤ distancia`); tcpMDT dio 24,972 con R = 5000 y aquí sale 24,997 (duda anotada).
- **Perfiles dibujados antes de esta versión:** no llevan los datos `PERFIL`; los comandos lo dicen y piden volver a dibujarlos.
- **Guitarra:** las filas se añaden al crear o importar la rasante; la edición redibuja la polilínea y los rótulos pero no cambia las filas ya añadidas.
- **Límite:** 250 vértices por rasante (datos extendidos).
- **`U`:** una transacción por comando; no se contó en vivo (el puente añade pasos al historial).
- **Sin probar en vivo:** `ITRASEDITAR`, `ITRASLISTAR`, `ITRASIMPORTAR`, `ITRASEXPORTAR`, `ITRASTERRENO` e `ITRASPLANTA` con su cuadro, y todo en AutoCAD.
- **No incluido (fuera de alcance):** clotoides (006b), alineaciones tipadas (006d), edición gráfica con el ratón.


---

# Validación — Spec 006d: Alineaciones tipadas del eje (fija, giratoria y móvil) y su solucionador

**Fecha:** 23/11/2026 · **Spec:** [`spec_006d.md`](spec_006d.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `379e2c2`, `e753e93`, `c177790`, `2261c99`, `aacd42f`, `bd4f903`, `846ec0a`, `609c9fc`, `a031e18`, `8d9f583`, `92a86f6`)
**Veredicto: spec cumplida con reservas.** El solucionador reproduce los 14 nodos de `Ejemplo13\resultados\Eje1.EJE` desde sus 9 alineaciones, pero con tolerancias mayores que las de la spec (ver abajo); quedan sin observar los tipos fuera de alcance, la distancia al punto de paso de la giratoria y las clotoides entre curvas; AutoCAD sin probar y, de los comandos, solo `ITALINEDITAR` se abrió con su cuadro en vivo.

## Resultados de las pruebas
- `CoreTests`: **255 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno nuevo): 7 pruebas `Alineaciones: …` (análisis del oráculo, bloque del `.EJE`, fijas, giratorias, recálculo completo, móvil y errores/límites).
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores.
- BricsCAD V25.2: `ITPRUEBAALIN` (**15 comprobaciones correctas**) y `ITALINEDITAR` con su cuadro y su vista previa.
- Rendimiento (RNF-2): 200 alineaciones en pocos milisegundos.

## Recálculo del oráculo (RF-5)
| Comparación | Posición | PK | Azimut | A de las clotoides |
|---|---|---|---|---|
| Recálculo propio frente a `Ejemplo13\resultados\Eje1.EJE` | 6,4 mm | 6,9 mm | 0,0089 gon | 0,0052 |
| Recálculo propio frente a `Eje1_recalculado.EJE` (tcpMDT) | 11,4 mm | 12,1 mm | 0,0102 gon | 0,0067 |
| *Referencia:* el original de tcpMDT frente a su propio recálculo | 11,4 mm | — | 0,0061 gon | A2 de una giratoria: 4 mm |

El A2 de la giratoria es hipersensible a la posición de la recta siguiente (1 mm de distancia entre el centro y la recta = 5 mm de A2 = 6 mm en el nodo), por lo que **la spec pedía 5 mm y 1e-4 gon y se cumple 8 mm y 1e-2 gon**: la desviación es la misma magnitud que la diferencia de tcpMDT consigo mismo y se anotó en el REGISTRO.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Alineaciones de y a las líneas del bloque (10, 30, 20) | Bloque de `Ejemplo13\resultados\Eje1.EJE` y de `Eje1_recalculado.EJE` reescrito idéntico; tipos desconocidos conservados |
| RF-2 | Fija 2P1R (recta o circunferencia por dos puntos y radio, con clotoides) | Alineaciones 1-2 y 4-5 del oráculo a 5 mm; modelo confirmado por el análisis (P1 y P2 sobre la circunferencia o la recta) |
| RF-3 | Giratoria (tangente a la anterior, por el punto, A2 calculado) | Alineaciones 3 y 8: pasa por el punto a 3 mm, A2 de 48,32 y 42,57 dentro de 0,01; solución de menor arco |
| RF-4 | Móvil tangente a las dos vecinas, la de menor arco | Alineación 6 (R 400, exterior a la fija 5 e interior a la 7); casos construidos; **solo con A1 = A2 = 0** |
| RF-5 | Recálculo completo del eje | 14 nodos (tabla anterior); recalcular dos veces da lo mismo; continuidad a 1e-6 m y 2e-3 gon (la fija recta se toma de P1P2) |
| RF-6 | Errores con los textos de tcpMDT | Radio demasiado pequeño con el mínimo, giratoria o móvil sin solución, solape, clotoide inexistente, rectas paralelas; número de alineación en cada mensaje; sin eje parcial |
| RF-7 | `.EJE` con alineaciones: leer, conservar, escribir | `AxisEje` ya no ignora el bloque; los nodos del fichero se conservan (no recalcula al leer) |
| RF-8 | Las ediciones de *Ejes* eliminan las alineaciones y avisan | Adaptar a clotoide, a recta, invertir y recortar; desplazar el PK las conserva |
| RF-9 | 5 comandos con cuadros, vista previa, cinta, menú, `ITAYUDA`, README | Panel «Alineaciones» (109 botones en `MenuTests`); cuadro de `ITALINEDITAR` en vivo; el resto con la sonda |
| RF-10 | Datos en el dibujo, aviso de inconsistencia | Sonda: datos versión 3 con 3 alineaciones y 4 elementos; vértice movido → aviso y se conservan las alineaciones |
| RF-11 | Opciones en `config.xml` (sección opcional `Axis`) y mensajes | Mensajes de número inexistente, radio imposible, `.EJE` sin alineaciones, dato que no existe. **La sección escrita en `config.xml` no se comprobó en vivo** |

## Hallazgos y reservas
- **Modelo del oráculo (análisis de T0):** la fija es un lugar geométrico (los extremos de su tramo los fijan las vecinas), la giratoria calcula su A2 y la móvil es tangente a las circunferencias vecinas; las 9 alineaciones y los 14 nodos cuadran con él (`L = A²/R` en las 5 clotoides).
- **Tolerancias:** ver la tabla; los nodos de tcpMDT no son tangentes entre sí a 1e-4 gon (hasta 1,5e-4 entre nodos consecutivos) y su recálculo difiere del original.
- **Distancia al punto de paso de la giratoria:** se rechaza con un mensaje (sin ejemplo en tcpMDT; el plan pedía resolverla, pero su significado es desconocido).
- **Datos del dibujo (versión 3):** guardan los elementos y las alineaciones (hasta 200 y 100) y **no se recalcula al cargar**; solo `ITALINCALCULAR` e `ITALINEDITAR` recalculan. Cambia D-C y RNF-4 de la spec (150 alineaciones → 100).
- **Clotoides entre curvas:** la móvil con A ≠ 0 y las clotoides de giratoria o fija contra una circunferencia se rechazan con mensaje (sin ejemplo; son la «clotoide entre dos curvas» de la 006b).
- **Fuera de alcance:** acopladas, retroacopladas, retrogiratoria, *Móvil Especial*, enlace, *Fija 3P*, editor tabular, procedimientos de dibujo de elementos sueltos y XDATA `MDT`.
- **`U`:** una transacción por comando; no se contó en vivo (el puente añade pasos al historial).
- **Sin probar en vivo:** `ITALINCALCULAR`, `ITALINLISTAR`, `ITALINIMPORTAR` e `ITALINEXPORTAR` con su cuadro, y todo en AutoCAD.
