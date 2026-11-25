# Spec 029 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Spec interna 029a — Hojas: esquema de hojas, numeración, presentaciones, partir y guardar el dibujo

**Estado:** Hecha con reservas: 029a y 029b (23/11/2026) · **Fase:** E2 · **Depende de:** 017 (presentaciones, hecha), 012 (capa de compatibilidad CAD, en curso) · **Estimación:** 8-12 días · **Referencia de Álvaro:** no existe.
**Alcance:** solo el módulo **Hojas** de tcpMDT. Las utilidades de dibujo que usa el gabinete a diario (elevación de entidades a la superficie, rotular pendiente, longitud de polilíneas, aislar y limpiar capas) irán en una **spec 029b** posterior (decisión de Samuel, 23/11/2026).

## Contexto y objetivo
IM-Terra no puede dividir un dibujo grande en hojas: tcpMDT dibuja una matriz de marcos numerados sobre la cartografía, crea una presentación por hoja, parte las líneas en los bordes y guarda cada hoja en un `.dwg`. Esta función reproduce ese flujo en AutoCAD y BricsCAD con la misma geometría y numeración que tcpMDT 25.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\03_Modulos\Hojas.md` y `06_Observaciones_en_vivo\Funciones_probadas.md` **§36** (observado en BricsCAD V25, 23/11/2026); notas de trabajo en `OBSERVACIONES_paso0.md`.
- **[APP §36] Esquema:** marcos de hoja = `LWPOLYLINE` cerrada de 4 vértices con XDATA `MDT` `{1070 0, 1040 escala}`; texto `prefijo + nº (2 cifras)` en `(x0 + 0,4·ancho, y0 + 0,4·alto)`, altura = alt. texto × escala / 1000; capa por defecto `ESQ_HOJAS`; defecto DIN-A0 1188 × 840, redondeo 100, escala 1000, prefijo `h`, alt. texto 10; número estimado de filas/columnas = ventana / dimensión redondeada al entero más próximo; solo se dibujan las hojas con algo dentro.
- **[APP §36] Numeración:** tres sentidos: «Sup izq → derecha» (filas de arriba abajo, cada una de izquierda a derecha), «Sup izq → abajo» (columnas de izquierda a derecha, cada una de arriba abajo), «Inf izq → arriba» (filas de abajo arriba, de izquierda a derecha); solo cuentan las hojas existentes.
- **[APP §36] Partir:** solo `LINE` y `LWPOLYLINE` (con arcos); `ARC`, `CIRCLE` y `TEXT` no se parten.
- **[APP §36] Guardar:** un `.dwg` por hoja con nombre `elegido + texto de la hoja`; se quitan del dibujo los marcos y las entidades guardadas; quedan los textos y lo que no entró en ninguna hoja.
- **[APP §36] Presentaciones:** una por hoja con el texto como nombre, papel ISO A0 (1189 × 841 mm), bloque cajetín `DIN-A0` con atributos (`ESCALAS`, `TITULO`, `REFERENCIA`, `HOJA`, `NHOJAS`, `DESIGNACION`, `FECHA`) y una ventana centrada en el marco.
- **No observado:** *Esquema a partir de Entidades*, el editor de formatos, bloques/hatches/splines en Partir, el aviso de esquema existente.

## Usuarios
Gabinetes de cartografía que entregan por hojas (planos de planta a escala fija, carpetas de DWG por hoja).

## Historias
- H1: Como técnico quiero **dibujar el esquema de hojas** sobre una ventana o sobre las entidades que designo, con el formato, la escala y el sentido de numeración que elijo.
- H2: Como técnico quiero **renumerar y borrar hojas** (por ejemplo las que quedan vacías) sin rehacer el esquema.
- H3: Como técnico quiero **crear una presentación por hoja** con su cajetín y su ventana encuadrada.
- H4: Como técnico quiero **partir el dibujo** en los bordes de las hojas y **guardar cada hoja en un `.dwg`**.

## Requisitos funcionales
**Núcleo (`IMTerra.Core`, sin CAD)**
- RF-1: EL SISTEMA calculará la matriz de hojas a partir de la ventana, la dimensión de la hoja, la escala y el redondeo (origen redondeado al múltiplo; estimación de filas y columnas; dimensión efectiva = parámetro × escala / 1000) [APP §36].
- RF-2: EL SISTEMA numerará las hojas existentes en los tres sentidos con el orden observado y con el texto `prefijo + nº` de al menos 2 cifras [APP §36].
- RF-3: EL SISTEMA decidirá qué hojas se crean: **solo las que contienen alguna parte de una entidad** (criterio geométrico exacto; tcpMDT es aproximado y omitió una hoja que una línea solo rozaba — D-C) [APP §36].
- RF-4: EL SISTEMA partirá segmentos y polilíneas (con tramos curvos) por los bordes de las hojas, devolviendo los tramos con su hoja [APP §36].
**Comandos (`IMTerra`)**
- RF-5: `ITHOJAS` (esquema): diálogo con formato (lista de `Perfiles\Hojas.dat` o propia), anchura, altura, redondeo, sentido, capa, alt. texto, prefijo, escala y ventana (dos puntos o **entidades designadas**), vista previa de la matriz; crea marcos (polilínea cerrada + XDATA propios) y textos en la capa elegida y avisa «n hojas creadas»; si ya hay esquema, pregunta si se borra [APP §36, REF cap.22].
- RF-6: `ITHOJASNUM` (renumerar) y `ITHOJASBORRAR` (por marco o texto): reescriben los textos y retiran marco y texto de la hoja [APP §36].
- RF-7: `ITHOJASPRES`: crea una presentación por hoja (todas o un intervalo; actualizar las existentes) con el nombre de la hoja, papel del formato, ventana encuadrada al marco a la escala del esquema y, si hay un bloque de cajetín configurado, su inserción con `HOJA`, `NHOJAS`, `ESCALAS`, `DESIGNACION` y `FECHA` rellenados [APP §36; D-D].
- RF-8: `ITHOJASPARTIR` y `ITHOJASGUARDAR`: parten líneas y polilíneas, y escriben un `.dwg` por hoja llamado `nombre + texto de la hoja` (D-E sobre arcos y círculos); las entidades guardadas se quitan del dibujo y se avisa de lo que no entró en ninguna hoja [APP §36].
- RF-9: EL SISTEMA añadirá panel «Hojas» a la cinta y al menú, entradas en `ITAYUDA`, filas del README, opciones en `config.xml` (sección `Hojas`) y **un solo `U` por comando**.
- RF-10: EL SISTEMA dará mensajes claros (sin ventana, sin hojas dibujadas, solape, prefijo con `:` o `\`, fichero existente sin permiso, nombres que difieren de la numeración).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Esquema de 500 hojas y partir 50 000 segmentos en ≤ 2 s en el núcleo.
- RNF-3: Sin dependencias nuevas; los `.dwg` de bloques de cajetín de tcpMDT no se copian al repo.

## Casos límite
Ventana de una sola hoja; ventana invertida (dos puntos en cualquier orden); origen no múltiplo del redondeo; dibujo sin entidades; hoja con entidades solo en el borde; más de 99 hojas (3 cifras); texto o marco borrado a mano (no coinciden); prefijo con caracteres prohibidos; presentaciones existentes con el mismo nombre (BricsCAD no admite dos); ventana de presentación en BricsCAD (riesgo V-24 / 012); polilíneas cerradas, con bulge o 3D; entidades en capas bloqueadas o congeladas; nombre de fichero repetido.

## Fuera de alcance
`MDT25_HOJAS_ANADE` y `MDT25_HOJAS_MUEVE` (comandos sin menú ni manual); el editor de `fmtHojas.dat`/`Hojas.dat` (se usa una tabla propia en `config.xml`); partir arcos, círculos, textos, bloques y *hatch* si no se decide otra cosa (D-E); las utilidades de dibujo (spec 029b).

## Criterios de finalización
1. **Oráculo numérico (§36):** con ventana 0,0–5000,5000, DIN-A0, escala 1000, redondeo 100, sentido «Sup izq → derecha», prefijo `h` y el dibujo de prueba, el núcleo da la misma geometría de marcos y las mismas posiciones y numeración de textos (con las 10 hojas de tcpMDT; la hoja que tcpMDT omitió se documenta como diferencia consciente); los otros dos sentidos reproducen las numeraciones `hk` y `m` observadas.
2. **Partir:** las líneas del dibujo de prueba dan los mismos 14 tramos que tcpMDT (coordenadas ≤ 1 mm) y la polilínea con arco se parte en x = 1188 con dos polilíneas de 3 vértices.
3. **Guardar:** nombres `shm01.dwg`… y que cada `.dwg` abra con solo su contenido.
4. **Presentaciones:** una por hoja con el nombre del texto, ventana centrada en el marco y atributos del cajetín rellenos.
5. En BricsCAD V25: sonda `ITPRUEBAHOJAS` (esquema, renumerar, partir, guardar, presentaciones y borrar sobre un dibujo sintético) y los comandos con cuadro y vista previa; **un solo `U` por comando**.
6. Compila en BricsCAD V25 (completa y mínima); en AutoCAD lo prueba Álvaro.

## Decisiones (D-A y D-B las ha tomado Samuel el 23/11/2026; el resto es propuesta a aprobar con la spec)
- **D-A** Esta spec cubre solo Hojas (029a); las utilidades diarias van en la 029b [Samuel].
- **D-B** Observación en vivo solo del módulo Hojas [Samuel].
- **D-C** (propuesta) Qué hojas se crean: criterio **geométrico exacto** (hojas atravesadas por alguna entidad), no el aproximado de tcpMDT.
- **D-D** (propuesta) Presentaciones: papel del formato de hoja, una ventana encuadrada al marco a la **escala del esquema**, con margen configurable (tcpMDT deja 80 mm, escala no estándar) y **cajetín opcional**: un bloque con atributos elegido en el cuadro (sin él, solo la ventana). No se copia el `DIN-A0` de tcpMDT.
- **D-E** (propuesta) Partir: `LINE`, `LWPOLYLINE` y además **`ARC` y `CIRCLE`** se parten en lugar de dejarlos enteros (tcpMDT no lo hace y deja entidades sin guardar); `TEXT`, bloques e *hatch* van a la hoja de su punto de inserción. Alternativa: copiar exactamente tcpMDT (más fiel, pero deja huecos).
- **D-F** (propuesta) Los marcos se marcan con XDATA propio `INGEMISUR_TCP`/`HOJA` (no se reutiliza el `MDT` de tcpMDT) y el texto enlaza por un identificador, no por la elevación Z.
- **D-G** (propuesta) Nombres `ITHOJAS`, `ITHOJASNUM`, `ITHOJASBORRAR`, `ITHOJASPRES`, `ITHOJASPARTIR`, `ITHOJASGUARDAR`.
- **D-H** (propuesta) Los formatos de hoja salen de una tabla propia en `config.xml` con DIN-A0…A3 y «USER» (valores de `Hojas.dat` observados), no de los ficheros de tcpMDT.

## Dudas abiertas
[NECESITA ACLARACIÓN: ¿qué escala y qué márgenes de ventana quiere el gabinete en las presentaciones (tcpMDT las deja con una vista de 1:1,2 sin relación con la escala del esquema)?]; [NECESITA ACLARACIÓN: ¿cajetín propio o el de tcpMDT?]; qué hace tcpMDT con bloques, *hatch* y *splines* en Partir; el aviso con esquema existente; si «Guardar Hojas» sobrescribe sin preguntar.


---

# Spec interna 029b — Utilidades de dibujo de uso diario: elevar a la superficie, rotular pendiente, longitud de polilíneas, aislar y limpiar capas

**Estado:** Hecha con reservas: 029a y 029b (23/11/2026) · **Fase:** E2 · **Depende de:** 001 (superficie actual y TIN), 012 (capa de compatibilidad CAD) · **Estimación:** 5-8 días · **Referencia de Álvaro:** no existe.
**Alcance:** solo las utilidades que el gabinete usa a diario (decisión de Samuel, 23/11/2026). Quedan fuera las demás de `Utilidades.md` (cruces, peines, marco, identificar coordenadas, numerar, extraer vértices, acotar polilíneas, modificar textos, renombrar capas, zoom a escala, modos de elevación distintos de «Superficie», visión, menús, configuración, soporte y licencia).

## Contexto y objetivo
IM-Terra no tiene estas utilidades de tcpMDT. Esta función las reproduce en AutoCAD y BricsCAD con una sola fuente: **elevar entidades 2D a la cota de la superficie actual**, **rotular la pendiente** entre dos puntos o a lo largo de una línea, **medir y rotular la longitud 2D y 3D de polilíneas** y **aislar o limpiar capas** con listas `.CAP`.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\03_Modulos\Utilidades.md` y `06_Observaciones_en_vivo\Funciones_probadas.md` **§37** (observado en BricsCAD V25, 23/11/2026, sobre `_pruebas\utilidades029\u029.dwg`).
- **[APP §37] Elevar a la superficie:** a cada vértice de las entidades designadas se le asigna la cota de la superficie actual; la `LWPOLYLINE` 2D pasa a `POLYLINE` 3D; los vértices **fuera de la triangulación conservan su cota** (sin aviso). Oráculos: `LINE` desde (270, 250) → cota 45,49915; vértice (290, 310) de la polilínea → cota 47,61057 (con `u029.SUP`).
- **[APP §37] Longitud de polilíneas:** rotula en el primer vértice de cada polilínea un texto multilínea `Pol n⏎Dist 2D:67.678⏎Dist 3D:116.878` (altura = escala, 1,50 por defecto) en la capa actual, con opciones 2D, 3D o ambas y «Rotular nombre»; además lista en la ventana de texto. Oráculos: 2D = 67,678 y 3D = 116,878 para (260,300,0), (290,310,47,611), (320,290,0).
- **[APP §37] Aislar y limpiar capas:** aislar deja descongeladas las capas elegidas y **congela las demás**, incluida la `0`; limpiar borra todas las entidades de las capas elegidas aunque estén congeladas. `.CAP` = texto, una capa por línea, CRLF, sin cabecera.
- **[APP §37, parcial] Rotular pendiente:** textos `-297.4%` (un decimal) en capas `FLECHAS-` (rojo) y `FLECHAS+` (azul) con un bloque de flecha; la posición del texto y la regla de la flecha **no están cerradas**.

## Usuarios
Gabinetes de cartografía y vial que preparan planos y listados.

## Historias
- H1: Como técnico quiero **pasar líneas, polilíneas y arcos 2D a 3D con la cota de la superficie** para obtener perfiles o curvas.
- H2: Como técnico quiero **rotular la pendiente** entre dos puntos o de una línea con cota.
- H3: Como técnico quiero **medir y rotular la longitud 2D y 3D** de varias polilíneas y ver un listado.
- H4: Como técnico quiero **aislar** las capas que me interesan, **guardar y cargar** listas `.CAP` y **limpiar** capas sin borrarlas.

## Requisitos funcionales
**Núcleo (`IMTerra.Core`, sin CAD)**
- RF-1: EL SISTEMA calculará la cota de una superficie en un punto (TIN actual) y la de cada vértice de una polilínea, e indicará cuáles quedan fuera de la superficie [APP §37]. **Oráculo:** 45,49915 en (270, 250) y 47,61057 en (290, 310) con `u029.SUP` (≤ 1 mm).
- RF-2: EL SISTEMA calculará la longitud 2D y 3D de una polilínea (con tramos curvos por su desarrollo) y la pendiente entre dos puntos (%) [APP §37]. **Oráculo:** 67,678 y 116,878.
- RF-3: EL SISTEMA leerá y escribirá listas `.CAP` (texto, una capa por línea, CRLF) [APP §37].
**Comandos (`IMTerra`)**
- RF-4: `ITELEVSUP`: elevar a la superficie actual las líneas, polilíneas y arcos designados (los arcos se discretizan; las `LWPOLYLINE` pasan a polilínea 3D); opciones: incluir las polilíneas ya 3D, discretización de arcos y cambio de color; avisa de los vértices fuera de la superficie y **no cambia** su cota (como tcpMDT) [APP §37, REF cap.21 p.646-647].
- RF-5: `ITPENDIENTE`: rotular la pendiente de dos puntos con cota, de una línea o de los tramos de una polilínea, con texto en % con un decimal sobre capas `FLECHAS+` y `FLECHAS-` y una flecha; la posición exacta del texto se decide en el plan [APP §37 parcial; D-D].
- RF-6: `ITLONGPOL`: rotular en el primer vértice de cada polilínea designada `Pol n / Dist 2D / Dist 3D` (según opciones 2D, 3D o ambos y «Rotular nombre») con la altura de texto elegida, y mostrar el listado con totales 2D y 3D [APP §37, REF cap.21 p.652].
- RF-7: `ITCAPASAISLAR` y `ITCAPASLIMPIAR`: cuadro con lista de capas disponibles y seleccionadas (también por designación gráfica), **Guardar** y **Cargar** `.CAP`; aislar congela las demás capas (y descongela las elegidas), limpiar borra las entidades de las elegidas aunque estén congeladas [APP §37].
- RF-8: EL SISTEMA añadirá panel «Utilidades» (botones en la cinta y el menú), entradas en `ITAYUDA`, filas del README, opciones en `config.xml` (sección `Utilidades`) y **un solo `U` por comando**.
- RF-9: EL SISTEMA dará mensajes claros (sin superficie actual, entidad no válida, sin cota, lista vacía, capas que no existen en un `.CAP`, capa actual, número de entidades borradas).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Elevar 100 000 vértices a una superficie de 100 000 triángulos en ≤ 2 s.
- RNF-3: Sin dependencias nuevas.

## Casos límite
Entidad ya 3D; polilínea cerrada; arco (discretización); entidad totalmente fuera de la superficie; superficie ausente; polilínea con un solo vértice; línea de longitud cero; pendiente con distinta cota nula; capa actual en las capas a congelar (aislar) o en las de limpiar; capas bloqueadas o de xref; `.CAP` con capas inexistentes; muchas polilíneas (rotulado y listado).

## Fuera de alcance
Modos de elevación distintos de «Superficie» (cero, constante, extremos, variable, múltiple, inclinada), «Incorporar cortes con el modelo», elevar textos y bloques, el resto de utilidades de `Utilidades.md`, el listado en impresora, Word o Excel (el listado va a la línea de comandos).

## Criterios de finalización
1. **Oráculos numéricos:** cota de la superficie en los dos puntos (≤ 1 mm), longitudes 2D y 3D (≤ 1 mm) y el `.CAP` idéntico byte a byte al de tcpMDT (`EJE⏎SUP-PRUEBA_PUNTOS` con CRLF).
2. **Casos sintéticos** (`CoreTests`): vértices fuera de la superficie, polilíneas con arcos, cerradas, de un vértice, pendientes con signo, `.CAP` con líneas vacías o repetidas, rendimiento.
3. En BricsCAD V25: sonda `ITPRUEBAUTIL` (elevar, longitud, pendiente, aislar, limpiar, guardar y cargar `.CAP`) y los comandos con su cuadro; **un solo `U` por comando**.
4. Compila en BricsCAD V25 (completa y mínima); en AutoCAD lo prueba Álvaro.

## Decisiones (D-A y D-B las ha tomado Samuel el 23/11/2026; el resto es propuesta a aprobar con la spec)
- **D-A** Alcance: elevación a la superficie, rotular pendiente, longitud de polilíneas y aislar/limpiar capas [Samuel].
- **D-B** Esta spec es la 029b; la 029a (Hojas) ya está hecha [Samuel].
- **D-C** (propuesta) **Vértices fuera de la superficie:** se conserva su cota y se **avisa** con el número de vértices (tcpMDT no avisa).
- **D-D** (propuesta) **Rotular pendiente:** texto `n.n%` con un decimal, a mitad del tramo y girado según la dirección (legible), en las capas `FLECHAS+` (pendiente positiva) y `FLECHAS-` (negativa); la flecha es una polilínea o un bloque propio (no se copia el de tcpMDT); en la capa actual **no** se cambia (tcpMDT sí la cambia).
- **D-E** (propuesta) **Longitud de polilíneas:** el texto se inserta en el primer vértice como en tcpMDT, pero en una capa elegida en el cuadro (por defecto, la capa de la polilínea) en lugar de la capa actual.
- **D-F** (propuesta) **Aislar capas:** se congelan las demás capas salvo la `0` y la capa actual si es una de las elegidas; si la capa actual no está entre las elegidas, pasa a ser la primera elegida (como tcpMDT, que además congela la `0`: no se copia este detalle).
- **D-G** (propuesta) Nombres `ITELEVSUP`, `ITPENDIENTE`, `ITLONGPOL`, `ITCAPASAISLAR`, `ITCAPASLIMPIAR`, y los `.CAP` se guardan en la carpeta del dibujo.

## Dudas abiertas
[NECESITA ACLARACIÓN: ¿qué aspecto quiere el gabinete para la flecha y el texto de la pendiente (posición, tamaño y bloque)? tcpMDT no se pudo observar limpio]; [NECESITA ACLARACIÓN: ¿la capa de los rótulos de longitud debe ser la actual (como tcpMDT) o la de cada polilínea?]; si tcpMDT asigna cota a los vértices fuera de la superficie por extrapolación en superficies con contorno; el comportamiento con arcos y con entidades 3D ya elevadas; el formato de la ventana de texto del listado de longitudes.
