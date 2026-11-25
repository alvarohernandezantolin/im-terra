# Validación de la spec 034

# Validación de la spec 034a — Transversales como fichero (`.TRA`)

Fecha: 2026-11-24 · Rama `desarrollo_samuel` (commits T0–T10 de la 034a) · Plataforma probada: BricsCAD V25 Pro (AutoCAD no está instalado, sin probar).

## Resultado

**Validada con reservas.** P1 (obtener, varias superficies, varios ejes, listar, editar) y P2 (unir, concatenar, recortar, comparar, cotas de longitudinal, insertar polilíneas) están implementadas, probadas en `CoreTests` y recorridas en BricsCAD V25 con la sonda `ITPRUEBATRA` (31 comprobaciones, todas correctas; informe en `tra_probe_V25.txt`). P3 (convertir desde puntos/perfiles/curvas, interpolar cortes, entrada manual) **no está hecho: pasa a la spec 034c**.

## Pruebas

| Prueba | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25`) | solo los 6 fallos conocidos de antes (faltan ejemplos de MDT 7.5 y una prueba de códigos); todas las de `Transversales:` pasan |
| Compilación BricsCAD V25 Completa y Mínima | 0 errores |
| `ITPRUEBATRA` en BricsCAD V25 | 31 OK, «RESULTADO: todo correcto» (`tra_probe_V25.txt`) |
| Menú (`MenuTests`) | 24 paneles y 149 botones (panel «Transversales» con 11) |

La sonda se ajustó en vivo dos veces: Solera tiene perfiles estrechos (≈ ±6 m) y las polilíneas de prueba de «Recortar» caían fuera (prueba vacía) y, siendo cuerdas entre PK, se apartan algo en curva. Era un defecto de la sonda, no del código; ahora comprueba que el recorte reduce vértices (142 → 90) y que «Insertar» añade vértices `POL` (142 → 151).

## Cobertura de requisitos

| RF | Estado | Evidencia |
|---|---|---|
| RF-1 obtener (rango, anchuras, extremos, intervalo y curvas, singulares) | ✔ con reserva | regla de PK reproduce los 6 conjuntos observados; 192 de 194 perfiles de Solera idénticos (±1,5 mm) a tcpMDT; sonda: 194 perfiles PK 0–358,332 |
| RF-2 escribir/leer `.TRA` y cabecera | ✔ con desviación | cabecera de **una línea** (el eje), como se observó; la spec decía dos; se escribe también el `.tgn` |
| RF-3 varias superficies (`<superficie>_<eje>.TRA`, aviso por nombre repetido) | ✔ | `CrossMulti`, sonda (Solera_Solera.TRA) |
| RF-4 varios ejes | ✔ | sonda (Var_Solera.TRA) |
| RF-5 desplazar PK/eje/cotas, prolongar, invertir, filtrar (distancia, regresión, PK) | ✔ | oráculos de tcpMDT (§42); sonda: las 8 operaciones con copia `.BAK` |
| RF-6 cabecera conservada, sin líneas basura al invertir | ✔ | `CoreTests` |
| RF-7 listar por PK y vértices de un PK | ✔ | `CoreTests`, sonda (194 filas, 16 vértices, CSV) |
| RF-8 unir, concatenar, recortar, comparar | ✔ sin oráculo | casos construidos en `CoreTests` y sonda |
| RF-9 cotas de longitudinal, insertar polilíneas | ✔ sin oráculo | ejemplo del manual (134,200 → 135,265) y sonda (eje 1234,881 = rasante) |
| RF-10 / RF-14 convertir, interpolar cortes, manual | ✘ → **034c** | — |
| RF-11 / RF-12 / RF-13 comandos con cuadro y vista previa | ✔ | 11 vistas previas PNG generadas; `ITTRAOBTENER`, `ITTRAVARIASSUP`, `ITTRAVARIOSEJES`, `ITTRALISTAR`, `ITTRAEDITAR`, `ITTRAUNIR`, `ITTRACONCATENAR`, `ITTRARECORTAR`, `ITTRACOMPARAR`, `ITTRACOTASLON`, `ITTRAINSERTARPOL` |
| RF-15 panel, `ITAYUDA`, README | ✔ | `CommandTable`, `Plugin.cs`, README |

## Reservas

1. **«Interpolar» extremos:** la cota extrapolada exacta de tcpMDT no se reproduce (IM-Terra usa la pendiente de los dos vértices extremos); la prueba lo admite y está documentado.
2. **2 de 194 perfiles de Solera** (p. ej. el PK 140, con vértice doble en el límite de un elemento) no son idénticos.
3. **Utilidades de P2 sin oráculo:** unir, concatenar, recortar, comparar, cotas de longitudinal e insertar polilíneas se basan en el manual y en casos construidos; no se contrastaron con tcpMDT. Conviene observarlas antes de darlas por equivalentes.
4. **Cabecera de una línea:** la spec 034a decía dos; se implementó lo observado (solo el eje). La spec no se ha tocado.
5. **P3 en la 034c:** convertir, interpolar cortes, entrada manual.
6. **No incluido:** perfiles esviados, editor gráfico de transversales, dibujo de los cortes y de los perfiles (034b) y guitarras `.GTR` (spec 035; binario sin descifrar).
7. **AutoCAD sin probar** (no instalado); el código es compartido y solo difiere en `Platform/`.
8. Los diálogos de opciones se comprobaron en vista previa (PNG), no con clics en el cuadro real.

## Siguiente

Integración solo cuando se diga «prepara la integración» (copia con fecha en una rama nueva; la 032a ya está subida como `desarrollo_samuel_2026-11-24`).


---

# Validación de la spec 034b — Dibujo de transversales

Fecha: 2026-11-24 · Rama `desarrollo_samuel` (commits T0–T10 de la 034b) · Plataforma probada: BricsCAD V25 Pro (AutoCAD no está instalado, sin probar).

## Resultado

**Validada con reservas.** Dibujar (matriz con guitarra, elementos sobre el perfil, rejilla/regla, sentido, textos agrupados, estilo `.ITTDB`), cortes en planta, proyectar polilíneas y puntos, rotular, buscar y borrar están implementados. El núcleo reproduce los dibujos de tcpMDT 25 con los volcados `d01b`–`d05b` de `Solera8.TRA`; la sonda `ITPRUEBADIB` hace 17 comprobaciones en BricsCAD V25, todas correctas (`dib_probe_V25.txt`).

## Pruebas

| Prueba | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25`) | solo los 6 fallos conocidos de antes; pasan todas las de `Dibujo:` |
| Matriz por defecto frente a `d05b` (títulos, PK, terreno, eje, guitarra con 1013 entidades) | coincide por tipo, capa, texto y posición ≤ 0,01 |
| Guitarra con marcas a intervalo frente a `d01b` | coincide |
| Elementos sobre el perfil frente a `d02b` (1661 entidades) | coincide (≤ 0,01) |
| Cortes en planta frente a `d04b` (262 entidades) | coincide (≤ 0,02) |
| Proyectar polilínea frente a `d05b` (7 bloques) | coincide (≤ 0,02) |
| Compilación BricsCAD V25 Completa y Mínima | 0 errores |
| `MenuTests` | 24 paneles, 156 botones (panel «Transversales» con 18) |
| `ITPRUEBADIB` en BricsCAD V25 | 17 OK: Solera (86 perfiles) en 0,3 s y 13 499 entidades; buscar; planta (1682 tramos); proyectar polilínea (43 cruces) y puntos (2 de 3 con aviso); rotular; borrar 2 perfiles y toda la matriz; 7 vistas previas |

## Cobertura de requisitos

| RF | Estado | Evidencia |
|---|---|---|
| RF-1 disposición (celda, paso, orden, invertido) | ✔ con reserva | celda 22 × 70, paso 26 × 84, por columnas (`d05b`, `d03b`); filas × columnas y origen automático: reglas propias |
| RF-2 primitivas de la matriz y guitarra | ✔ | `d05b`, `d01b` |
| RF-3 textos y guitarra configurables | ✔ parcial | casos construidos; **la distancia parcial `DP=` y la guitarra «sobre el terreno» no se observaron** (la segunda no se implementó) |
| RF-4 elementos sobre el perfil | ✔ | `d02b` |
| RF-5 avanzadas | ✔ con reserva | invertido por la disposición; rejilla, regla y textos agrupados con **geometría propia** (solo coinciden los recuentos de `d03b`) |
| RF-6 estilo `.ITTDB` | ✔ | ida y vuelta, claves desconocidas, errores |
| RF-7 cortes en planta | ✔ | `d04b` |
| RF-8 proyectar polilíneas | ✔ | `d05b` y sonda |
| RF-9 proyectar puntos | ✔ sin oráculo | casos construidos y sonda; el resultado de tcpMDT no se vio |
| RF-10 rotular distancia y cota | ✔ sin oráculo | casos construidos y sonda |
| RF-11 vínculo, buscar y borrar | ✔ | `Xrecord` + datos extendidos; sonda |
| RF-12 comandos (cuadro, vista previa, una transacción) | ✔ | siete comandos; el «un solo `U`» se cumple por diseño (una transacción por comando) y **no se comprobó en vivo** (dentro de un mismo comando todo es un único paso de deshacer) |
| RF-13 panel, `ITAYUDA`, README | ✔ | `CommandTable`, `Plugin.cs`, README |

## Reservas

1. **Reglas propias:** filas × columnas (⌈√(1,15·n)⌉; con 7 perfiles da 3 × 3 y tcpMDT 4 × 2), longitud de celda (máx(22, 2·máx|distancia| + 6)) y origen «automático» (esquina superior izquierda de la vista; tcpMDT usa otro).
2. **Rejilla, regla vertical, textos agrupados y distancia parcial:** geometría propia; tcpMDT desplaza además todo el perfil con la rejilla (no reproducido).
3. **Guitarra «sobre el terreno»** (RF-3): no implementada. El «Intervalo 20» del cuadro de tcpMDT solo se aplica si se reescribe; por defecto la guitarra marca todos los vértices.
4. **Constantes de posición** deducidas con altura de texto 1,5, celda 70 y escala 1:1000; no se comprobó con otras alturas ni escalas.
5. **Proyectar puntos, rotular y buscar/borrar** sin oráculo de tcpMDT; tcpMDT solo acepta puntos de MDT con cota, IM-Terra también `POINT` y bloques con Z.
6. **Vínculo:** no reconoce matrices dibujadas por tcpMDT.
7. **Fuera de alcance:** dibujar en fases y «Terrenos…», añadir perfiles, esviados (037), dibujar cortes y convertir (034c), guitarras configurables (035), actualización automática, dibujo con segmento, formato de hoja, proyectar puntos en planta.
8. **AutoCAD** sin probar (código compartido; solo difiere `Platform/`). El bloque de alzado `Alz-*` depende de que exista en el dibujo (no se busca en la carpeta de tcpMDT).
9. Tiempo: 86 perfiles de Solera en 0,3 s; los 194 perfiles del `.TRA` de 2 m no se midieron (se espera lineal).

## Siguiente

Integración solo cuando se diga «prepara la integración» (copia con fecha; `desarrollo_samuel_2026-11-24` ya está subida con la 032a y la 034a).


---

# Validación de la spec 034c — Crear transversales

Fecha: 2026-11-25 · Rama `desarrollo_samuel` (commits T0–T10 de la 034c) · Plataforma probada: BricsCAD V25 Pro (AutoCAD no está instalado, sin probar).

## Resultado

**Validada con reservas.** Convertir longitudinal, puntos, sección sencilla, líneas en planta y perfiles dibujados (por vínculo y por capas), interpolar cortes y entrada manual están implementados en el núcleo y en siete comandos. El núcleo reproduce los `.TRA` de tcpMDT 25 (`lon_a`, `lon_b`, `pun_a`, `sec_a`, `interp_a`, `manual_a` y `planta_a`); la sonda `ITPRUEBACONV` hace 21 comprobaciones en BricsCAD V25, todas correctas (`conv_probe_V25.txt`).

## Pruebas

| Prueba | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25`) | solo los 6 fallos conocidos de antes; pasan las 14 de «Crear transversales» |
| `lon_a` (99 cortes) y `lon_b` | coinciden a ±1,5 mm |
| `pun_a` (79 vértices, orden de tcpMDT) | coincide: franja y distancia sobre la perpendicular del corte, bisectriz en los vértices del eje |
| `sec_a` (7 PK × 5 vértices) | coincide a ±1,5 mm |
| `interp_a` (12 cortes, 33–44 vértices) | coincide a ±1,5 mm (cruces duplicados y último vértice perdido, como tcpMDT) |
| `planta_a` | PK 5, 10 y 17,5 a ±1,5 mm; PK 30 a ±10 cm (línea dibujada a mano); la esviada por propiedades |
| `manual_a` | idéntico byte a byte |
| Perfiles dibujados | ida y vuelta exacta con `ITTRADIBUJAR` (vínculo, retocado, capas) con dibujos construidos |
| Rendimiento | 5 000 PK y 20 000 puntos en ≪ 2 s |
| Compilación BricsCAD V25 Completa y Mínima | 0 errores |
| `MenuTests` | 24 paneles, 163 botones (panel «Transversales» con 25) |
| `ITPRUEBACONV` en BricsCAD V25 | 21 OK: longitudinal de Solera (99 cortes, `.BAK`), interpolar (731 cortes), sección sencilla con y sin rasante y peraltes de fichero, puntos, planta, perfiles dibujados por vínculo y por capas (12 perfiles, ±1 mm), ningún comando toca el dibujo, entrada manual, 7 vistas previas |

## Cobertura de requisitos

| RF | Estado | Evidencia |
|---|---|---|
| RF-1 Longitudinal | ✔ | `lon_a`, `lon_b`, límites, sonda |
| RF-2 Puntos | ✔ | `pun_a`, 20 000 puntos, sonda |
| RF-3 Sección sencilla | ✔ con reservas | `sec_a`; rasante, peralte de fichero y plataforma designada con casos construidos |
| RF-4 Interpolar | ✔ | `interp_a`, propiedades |
| RF-5 Planta | ✔ con reservas | `planta_a`; el código `Esviado` no lo escribió tcpMDT |
| RF-6 Perfiles dibujados | ✔ sin oráculo | ida y vuelta con `ITTRADIBUJAR`, capas con casos construidos y sonda |
| RF-7 Entrada manual | ✔ | `manual_a`, casos; la ventana no se pulsó |
| RF-8 Comandos (cuadro, vista previa) | ✔ | siete comandos; ningún comando escribe en el dibujo, así que no hay transacción que deshacer |
| RF-9 Panel, `ITAYUDA`, README | ✔ | `CommandTable`, `Plugin.cs`, README |

## Reservas

1. **Convertir Puntos:** la franja y la distancia se dedujeron de un solo oráculo (`pun_a`); el fichero se escribe **ordenado por PK y sin el corte final repetido** (tcpMDT lo deja en el orden de cálculo, con PK que decrecen, que `TraFile` rechaza al escribir según la spec 020). Los puntos con código vacío llevan solo el número.
2. **Sección sencilla:** si el borde de la plataforma queda fuera del terreno del corte, el talud corta un terreno prolongado a la cota del último vértice (observado a la izquierda en 7 PK); a la derecha se supone la del primero (**sin observar**). Rasante, peralte de fichero y plataforma designada (X = distancia, Y = cota respecto del eje, convención propia) sin oráculo.
3. **Planta:** el PK 30 y la línea esviada de `planta_a` se dibujaron a mano y no se conservaron sus coordenadas (tolerancia ±10 cm y comprobación por propiedades); tcpMDT no añade vértice de eje ni escribió `Esviado`: el código solo se escribe si se marca la opción.
4. **Perfiles dibujados de otro software:** reglas del manual (prefijos `P.K.=` y `Zt=`, referencia de cota y factor vertical) sin oráculo; la cota va en la capa de la guitarra (`PERTRAN-GUITARRA_N`) en las matrices de `ITTRADIBUJAR`.
5. **Entrada manual:** la ventana (`ManualEntryForm`) no se pulsó en vivo (los diálogos bloquean el puente); su lógica es la de `CrossManual`, probada. El modo sustituir de tcpMDT no se observó.
6. **tcpMDT solo ve los puntos que importó él mismo**; IM-Terra lee los suyos, los `POINT`, bloques y textos con cota, o un fichero.
7. **Fuera de alcance:** modo manual de perfiles dibujados y Dibujar/Convertir Cortes (designar puntos uno a uno), perfiles esviados con editor (037).
8. **AutoCAD** sin probar (código compartido; solo difiere `Platform/`).

## Siguiente

Integración solo cuando se diga «prepara la integración» (copia con fecha; `desarrollo_samuel_2026-11-24` ya está subida hasta la 034b).
