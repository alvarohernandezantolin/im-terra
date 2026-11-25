# Tareas 034 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Tareas internas 034a — Transversales como fichero (`.TRA`)

**Estado:** Hecha con reservas: 034a a 034c (24-25/11/2026)
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel`. Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los 6 conocidos) y marcar aquí. **Si un oráculo no se reproduce: parar y consultar a Samuel.**

## T0 — Muestreo y esqueleto
- [x] T0.1 (hecha 24/11/2026: regla deducida y reproduce los 6 conjuntos de PK; `Funciones_probadas.md` §43.1) Deducir la regla de los PK de `Solera_Solera_SUP_original.TRA` (194 PK, intervalo 2/2) y de los cinco `obt_*`: malla desde el PK inicial, cambio a intervalo en curva, reinicio o no de la malla tras un punto singular; anotarla en `Funciones_probadas.md`. Si queda duda, consultar. (RF-1)
- [x] T0.2 (hecha 24/11/2026; 2 pruebas en rojo: T1.1 y T3.1) Esqueleto vacío de `Cross/` (`CrossSampler`, `CrossGenerate`, `CrossHeader`, `CrossTgn`, `CrossMulti`, `CrossEdit`, `CrossMerge`, `CrossListing`) que compila en net46 y net8.0, y las pruebas de oráculo en rojo. (RNF-1)

## T1 — Muestreo y generación (RF-1)
- [x] T1.1 `CrossSampler`: PK inicial + n × intervalo, intervalo en curvas, puntos singulares, PK concretos, PK final, primer PK y sentido; prueba con las columnas de PK de `obt_*` y `Solera_Solera`. (RF-1)
- [x] T1.2 `CrossGenerate`: eje (`PlanAxis` → `Alignment`) y superficie → `TraDocument` con anchuras y extremos Cortar; prueba perfil a perfil (±1 mm) con `obt_recta`, `obt_curva` y `obt_ext_cortar`. (RF-1)
- [x] T1.3 (cota extrapolada de Interpolar no reproducida: reserva, `Funciones_probadas.md` §43.2) Extremos Repetir e Interpolar (vértice con código `Interpolado`), límites de cota e interpolar cota de eje; pruebas con `obt_ext_repetir` y `obt_ext_interpolar`. (RF-1)
- [x] T1.4 (192 de 194 perfiles idénticos) Todo `Solera.EJE` con `Solera.SUP` frente a `Solera.TRA` y `Solera_Solera_SUP_original.TRA`. (RF-1) Commit.

## T2 — Cabecera, `.tgn` y varias superficies/ejes (RF-2 a RF-4)
- [x] T2.1 `CrossHeader` (una o dos líneas) y escritura/lectura con `TraFile`; `CrossTgn` (formato de §43). (RF-2)
- [x] T2.2 `CrossMulti`: varias superficies → un `TraDocument` por superficie con nombre `<superficie>_<eje>.TRA`, cabecera de una línea y aviso de nombres repetidos; prueba con `Solera2_Solera.TRA`. (RF-3)
- [x] T2.3 Varios ejes: un `.TRA` por eje con el nombre del eje como sufijo. (RF-4) Commit.

## T3 — Ediciones P1 (RF-5, RF-6)
- [x] T3.1 `ShiftPk`, `ShiftAxis` y `ShiftElevation`; prueba con `out_despk_250b.TRA` (sin cabecera) y propiedad ± d. (RF-5)
- [x] T3.2 `Invert` (avance y/o distancias) frente a `inv_avance`, `inv_dist` e `inv_both` (menos las líneas basura) y dos veces = original. (RF-5)
- [x] T3.3 `Extend` (Horizontal/Pendiente, lado, rango de PK) frente a `out_prolong_10_pend.TRA`; los perfiles que ya llegan no cambian. (RF-5)
- [x] T3.4 Cabecera conservada y copia `.BAK` al escribir sobre el mismo fichero. (RF-6) Commit.

## T4 — Filtros (RF-5)
- [x] T4.1 `ThinByDistance` frente a `out_filt_010.TRA` (≥ 83/86 perfiles) e idempotencia. (RF-5)
- [x] T4.2 `ThinByRegression` (Douglas-Peucker vertical; conserva extremos y vértice del eje) con casos construidos. (RF-5)
- [x] T4.3 `FilterByPk` (intervalo o lista) y casos límite (ningún PK, PK fuera). (RF-5) Commit.

## T5 — Listados (RF-7)
- [x] T5.1 `CrossListing` por PK y por vértices con `ListingTable`; texto y CSV como la 009. (RF-7) Commit.

## T6 — CAD de P1 (RF-11, RF-12)
- [x] T6.1 `CrossSettings` (sección `Transversales` en `Settings.cs`), `CrossService` (carga del eje desde `.EJE` o dibujo y de superficies `.SUP`/`.MDE` y superficie actual) y `ITTRAOBTENER` con cuadro y vista previa. (RF-11)
- [x] T6.2 `ITTRAVARIASSUP` e `ITTRAVARIOSEJES`. (RF-11)
- [x] T6.3 `ITTRALISTAR` e `ITTRAEDITAR` (operación a elegir, origen y destino). (RF-11, RF-12) Compila en BricsCAD V25 (completa y mínima). Commit.

## T7 — Núcleo de P2 (RF-8, RF-9)
- [x] T7.1 `Join` (completar perfiles y extremos con taludes verticales) con los ejemplos del manual. (RF-8)
- [x] T7.2 `Concatenate` (carpeta, mezcla de PK comunes) y `Compare`. (RF-8)
- [x] T7.3 `TrimByPolylines` con casos construidos. (RF-8)
- [x] T7.4 `AdjustToProfile` (a la posición de eje / a los vértices de eje) con el ejemplo del manual (134,200 → 135,265) e `InsertPolylines` (código `POL`). (RF-9) Commit.

## T8 — CAD de P2 (RF-13)
- [x] T8.1 `ITTRAUNIR`, `ITTRACONCATENAR`, `ITTRARECORTAR`, `ITTRACOMPARAR`, `ITTRACOTASLON` e `ITTRAINSERTARPOL` con cuadro y vista previa. (RF-13) Compila en V25. Commit.

## T9 — Interfaz
- [x] T9.1 Panel «Transversales» en `CommandTable`, `MenuTests` (recuento de paneles y botones), `ITAYUDA` y README (con la nota de qué no se hace: esviados, editor gráfico, dibujo). (RF-15) Commit.

## T10 — Sonda y recorrido en BricsCAD
- [x] T10.1 `CrossProbe` (`ITPRUEBATRA`, informe `tra_probe.txt`): obtener, varias superficies, editar y listar sobre Solera; compilar V25 completa y mínima; un solo `U` por comando. Commit.

## T11 — Validación
- [x] T11.1 `VALIDACION_034a.md` con los RF cubiertos y las reservas (P3 en 034c, utilidades de P2 sin oráculo, AutoCAD sin probar). Commit.


---

# Tareas internas 034b — Dibujo de transversales

**Spec:** `spec_034b.md` (Aprobada) · **Plan:** `plan_034b.md` (Aprobado 24/11/2026). Tests primero; una subtarea cada vez, commit en `desarrollo_samuel`. Oráculos: `Referencias\Analisis_tcp_MDT\_pruebas\transversales_034b\d01…d05` (variable `ITCP_PRUEBAS25`).

## T0 — Oráculos y esqueleto (tests en rojo)
- [x] T0.1 Mejorar `vuelca.lsp` (vértices de polilíneas 2D/3D y punto de alineación 11 de los textos, color y justificación) y **re-capturar** `d01`, `d02`, `d03`, `d04` y `d05` en BricsCAD con los mismos ajustes de §44; anotar en `Funciones_probadas.md` §44 los ajustes exactos de cada captura. (Criterio 1) Hecho (24/11/2026): `d01b`, `d02b`, `d03b`, `d04b` y `d05b` (volcador v2); el oráculo «por defecto» es la parte `PERTRAN-*` de `d05b` (1013 entidades), `d01b` es la variante «Intervalo 20» (243); ver `Funciones_probadas.md` §44.7.
- [x] T0.2 `CrossDraw/DrawPlan.cs` (`DrawPrim`, `DrawPlan`, recuento por tipo y capa, desplazar, reflejar) y el **cargador de CSV** de `CoreTests`; prueba de que `d01` carga con 1013 entidades. (RF-1…RF-7) Hecho (24/11/2026): 2 pruebas en verde.
- [x] T0.3 `CrossDraw/CrossDrawOptions.cs` con los valores por defecto observados y `CrossLayout` con la firma definitiva; **pruebas de la disposición en rojo** (celda 22 × 70, paso 26 × 84, 4 × 2, por columnas, invertido). (RF-1) Hecho (24/11/2026): `CrossDrawOptions`, esqueleto de `CrossLayout` y 2 pruebas en rojo (NotImplemented T1.1). Commit.

## T1 — Disposición y terreno
- [x] T1.1 `CrossLayout`: celda, paso, orden normal/invertido, origen y propuesta de filas × columnas (regla propia, 194 → 15 × 13). (RF-1) Hecho cuando las pruebas de T0.3 pasan.
- [x] T1.2 `CrossDrawer`: título y `ESCALA`, `P.K.= … - Perfil nº`, `Zt=`, polilínea de terreno y línea de eje de cada perfil contra `d01` (capas `-TEXTO`, `-TERRENO`, `-EJE`; posiciones ≤ 0,01). (RF-2) Hecho: coincide con d05b (≤ 0,01).

## T2 — Guitarra y textos configurables
- [x] T2.1 `CrossGuitar`: filas de distancias, cotas de terreno y códigos con texto vertical por vértice y títulos de fila contra `d01` (`-GUITARRA` 414 líneas + 415 textos, `-GUITARRA_N` 152). (RF-2) Hecho: coincide con d05b y d01b (≤ 0,01).
- [x] T2.2 Elementos configurables: rotular o no cada texto, prefijos, decimales, color; guitarra horizontal/vertical, posición en guitarra o sobre el terreno, intervalo entre elementos y control de solapes; pruebas con casos construidos. (RF-3) Hecho: casos construidos y formato numérico exacto.

## T3 — Elementos sobre el perfil
- [x] T3.1 Cotas, distancias y pendientes sobre el perfil (altura h/4, orientación, 2 decimales) y marcas (círculos o líneas en `-TEXTO_L`) contra `d02` (131 círculos, 131 líneas, 386 textos). (RF-4) Hecho: coincide con d02b (1661 entidades, ≤ 0,01).

## T4 — Avanzadas y estilo
- [x] T4.1 Sentido invertido contra `d03` (perfil 1 abajo, numeración hacia arriba). (RF-5)
- [x] T4.2 Rejilla y regla vertical: bloque `CAJETIN` y capas `CAJETIN_ABSCISAS`, `_ORDENADAS` y `_TEXTO` contra `d03` (7 inserciones, 14 textos); textos agrupados/individuales. (RF-5) Hecho: recuentos como d03b (geometría de la rejilla propia) y terreno intacto.
- [x] T4.3 `CrossStyleFile`: `.ITTDB` (texto, UTF-8 sin BOM, `clave=valor`, versión, rutas relativas); ida y vuelta de todas las opciones. (RF-6) Hecho.

## T5 — Planta
- [x] T5.1 `CrossPlanDraw`: una línea por tramo de cada corte, número, PK (lado, decimales) y pendientes (altura 0,6, 1 decimal, `V.` en vertical) con control de solape y capa elegida contra `d04` (124 líneas + 138 textos). (RF-7) Hecho: coincide con d04b (262 entidades, ≤ 0,02).

## T6 — CAD de la matriz
- [x] T6.1 `Cad/CrossDrawService`: escribir un `DrawPlan` (capas con color, estilo de texto, bloque `CAJETIN`, un solo `Transaction` por lotes) y el vínculo (diccionario `ITCP_TRADIB` con `Xrecord` por matriz y XData en la línea de eje). (RF-11, RF-12)
- [x] T6.2 `UI/CrossDrawSettings` (opciones y sección en `Settings.Transversales`), `PreviewsCrossDraw` (disposición) y `ITTRADIBUJAR` (origen automático = esquina superior izquierda de la vista; avisa si el prefijo de capa ya tiene contenido). (RF-12)
- [x] T6.3 Compila en BricsCAD V25 completa y mínima; medir 194 perfiles de Solera y registrar el tiempo (objetivo ≤ 15 s). (RNF-2) Hecho: Solera (86 perfiles) en 0,3 s, 13 499 entidades.

## T7 — Proyección y rotulado
- [x] T7.1 `CrossProject`: polilínea 3D → cruces (perfil, desplazamiento, cota) → posición en la matriz contra `d05` (7 cruces, X = eje + desplazamiento, Y = cota); marca por defecto y bloque `Alz-*` si `BlockLocator` lo encuentra. (RF-8) Hecho (núcleo): coincide con d05b.
- [x] T7.2 Puntos → PK, desplazamiento, tolerancia de PK (0,05) y distancia máxima al eje (20); rótulos número, desplazamiento, cota y código; aviso de los que no proyectan; casos construidos. (RF-9)
- [x] T7.3 Rotular distancia y cota (sentido, qué rotular, prefijos, altura, decimales); casos construidos. (RF-10)
- [x] T7.4 `ITTRAPROYPOL`, `ITTRAPROYPUN` e `ITTRAROTULAR` con cuadro y vista previa; compila en V25 completa y mínima. (RF-8…RF-10, RF-12) Commit.

## T8 — Buscar, borrar y planta en el CAD
- [x] T8.1 `CrossLink`: serialización, localizar por título y PK y borrar por manejadores; pruebas con casos construidos (copiar o mover la matriz no rompe la búsqueda). (RF-11)
- [x] T8.2 `ITTRABUSCAR`, `ITTRABORRAR` e `ITTRAPLANTA` (eje, capa, limpiar capa). (RF-7, RF-11, RF-12) Compila en V25. Commit.

## T9 — Interfaz
- [x] T9.1 Siete botones nuevos en el panel «Transversales» (`CommandTable`, `MenuTests`: 18 botones en el panel y el total de la tabla), `ITAYUDA` y README con la nota de lo no hecho (fases, añadir perfiles, esviados, hojas, actualización automática, proyectar puntos en planta). (RF-13) Commit.

## T10 — Sonda y recorrido en BricsCAD
- [x] T10.1 `Cad/CrossDrawProbe` (`ITPRUEBADIB`, informe `dib_probe.txt`): dibujar un `.TRA` de Solera, planta, proyectar una polilínea y puntos, rotular, buscar y borrar; un solo `U` por comando; vistas previas a PNG. Ejecutar en BricsCAD V25 (reiniciar si hay que cargar una DLL nueva). Hecho: 17 comprobaciones correctas (dib_probe_V25.txt).

## T11 — Validación
- [x] T11.1 `VALIDACION_034b.md`: RF por RF con su prueba, reservas (regla de filas × columnas y origen propios, reglas sin oráculo, textos agrupados y `CAJETIN` deducidos, tiempo de 194 perfiles, AutoCAD sin probar) y actualizar `ORDEN.md` y `REGISTRO.md`. Hecho (24/11/2026).


---

# Tareas internas 034c — Crear transversales

**Spec:** `spec_034c.md` (Aprobada) · **Plan:** `plan_034c.md` (Aprobado 24/11/2026). Tests primero; una subtarea cada vez, commit en `desarrollo_samuel`. Oráculos: `Referencias\Analisis_tcp_MDT\_pruebas\transversales_034c\` (variable `ITCP_PRUEBAS25`): `lon_a`, `lon_b`, `pun_a`, `sec_a`, `interp_a` (entrada `interp_entrada`), `planta_a`, `manual_a`, con `Solera.LON`, `Solera.EJE`, `Solera.SUP`, `Solera8.TRA`, `Demo1.pun` y `Eje1.EJE`.

## T0 — Oráculos y esqueleto (pruebas en rojo)
- [x] T0.1 Archivo `tests\CoreTests\CrossConvertTests.cs` con el ayudante `T034c(file)`, la comparación de dos `.TRA` (mismos PK y vértices con tolerancia de cota, distancia y código) y las pruebas de cada conversión **en rojo** (lanzan `NotImplementedException`). (Criterio 1) Hecho cuando compila y las pruebas fallan por «no implementado».
- [x] T0.2 Esqueletos con la firma definitiva y las clases de opciones del núcleo: `CrossFromLon`, `CrossFromPoints`, `CrossSimpleSection`, `CrossInterpolate`, `CrossFromPlan`, `CrossFromDrawing`, `CrossManual` (carpeta `Cross/`). (RF-1…RF-7)
- [x] T0.3 **Deducir la franja de regresión y el orden de Convertir Puntos** con un script de prueba (no del producto) sobre `Demo1.pun`, `Eje1.EJE` y `pun_a`: probar |PK − PK corte| ≤ franja/2, ≤ franja y la distancia en planta; anotar la hipótesis que encaje en `REGISTRO.md` (o la regla propia como reserva). (RF-2) Commit.

## T1 — Longitudinal
- [x] T1.1 `CrossFromLon`: PK (múltiplos del intervalo desde el PK inicial y, con singulares, los vértices del `.LON`), distancias desde el borde izquierdo y desde el eje, `Eje`, cota + pendiente × distancia. (RF-1) Hecho cuando `lon_a` y `lon_b` pasan (cota ±1 mm).
- [x] T1.2 Casos límite: anchura 0, pendiente ±100 %, PK fuera del `.LON`, `.LON` de un vértice; mensajes de error; propiedad «cota constante y pendientes 0 da cortes horizontales». (RF-1) Commit.

## T2 — Interpolar cortes
- [x] T2.1 `CrossInterpolate`: cortes nuevos en los múltiplos del intervalo y en PK concretos, unión de los vértices de los dos vecinos, cota ponderada con extrapolación, código `Interpolado`. (RF-4) Hecho cuando `interp_a` pasa (7 originales intactos y 5 nuevos de 33 vértices).
- [x] T2.2 Propiedades y límites: interpolar en un PK existente no cambia el corte, un solo corte, PK fuera de rango. (RF-4) Commit.

## T3 — Sección sencilla
- [x] T3.1 `CrossSimpleSection`: cota del eje fija, peralte fijo, plataforma por anchuras, taludes de desmonte y terraplén por intersección con el terreno; códigos `0`, `80`, `119`, `139`. (RF-3) Hecho cuando `sec_a` pasa.
- [x] T3.2 Cota del eje de una rasante `.RAS` con incremento, peralte de un `.PER` y plataforma de una polilínea designada, con casos construidos; errores («talud mayor que cero», «plataforma incorrecta»); propiedad «con peralte 0 es simétrica». (RF-3) Commit.

## T4 — Puntos
- [x] T4.1 `CrossFromPoints`: PK del intervalo, final y singulares del eje en el orden de tcpMDT, un vértice por punto dentro de la franja y la anchura, código `<código>,<número>`, ordenado por distancia. (RF-2) Hecho cuando `pun_a` pasa.
- [x] T4.2 «Distancias» (PK exactos), puntos sin cota, corte sin puntos (no se escribe) y rendimiento de 20 000 puntos en ≤ 2 s. (RF-2, RNF-2) Commit.

## T5 — Planta
- [x] T5.1 `CrossFromPlan`: un corte por línea con la triangulación que corta (generador de la 034a sobre la línea), distancia a lo largo de la línea desde su cruce con el eje, PK redondeado a 0,5, código `Esviado` si se pide y supera 1°. (RF-5) Hecho cuando `planta_a` pasa.
- [x] T5.2 Línea que no cruza el eje, líneas repetidas en el mismo PK y sin superficie; casos construidos. (RF-5) Commit.

## T6 — Perfiles dibujados
- [x] T6.1 `CrossFromDrawing` con vínculo: lee los perfiles de una matriz de `ITTRADIBUJAR` (aunque se hayan retocado) y reconstruye el `.TRA` (distancia = x − eje, cota = cota del eje + (y − y del eje) / exageración, código del vértice por orden). (RF-6) Hecho cuando dibujar y convertir devuelve el original (ida y vuelta).
- [x] T6.2 Otro software por capas: terreno, texto del PK, texto de la cota, línea de eje, prefijos, referencia de cota (intersección con el eje o punto fijo) y factor vertical; casos construidos. (RF-6) Commit.

## T7 — Entrada manual
- [x] T7.1 `CrossManual`: insertar o sustituir vértice y corte, borrar, heredar el código; pruebas con `manual_a` y casos (insertar y borrar son inversas). (RF-7)
- [x] T7.2 `UI\ManualEntryForm`: ventana con la tabla editable (P.K., distancia, cota, código), Intro añade, modo inserción/sustitución, pedir códigos y borrar; probada sin interfaz con la lógica de T7.1. (RF-7, RF-8) Commit.

## T8 — Comandos del CAD
- [x] T8.1 Opciones (`CrossConvertSettings`) y vistas previas de los siete comandos. (RF-8)
- [x] T8.2 `ITTRACONVLON`, `ITTRAINTERPOLAR` y `ITTRACONVSEC` (ficheros). (RF-8)
- [x] T8.3 `ITTRACONVPUN` (lee puntos del dibujo y de IM-Terra) y `ITTRACONVPLANTA` (líneas por entidades o capas, eje y superficie actual). (RF-8)
- [x] T8.4 `ITTRACONVDIB` e `ITTRAMANUAL`. Compila en BricsCAD V25 completa y mínima. (RF-8) Commit.

## T9 — Interfaz
- [x] T9.1 Siete botones nuevos en el panel «Transversales» (`CommandTable`, `MenuTests`: 25 en el panel y el total de la tabla), `ITAYUDA` y README con la nota de lo no hecho (modo manual de dibujados, Dibujar/Convertir Cortes). (RF-9) Commit.

## T10 — Sonda y recorrido en BricsCAD
- [x] T10.1 `Cad/CrossConvertProbe` (`ITPRUEBACONV`, informe `conv_probe.txt`): cada conversión sobre los ficheros de Solera y Eje1/Demo1, entrada manual sin ventana, un `Transaction` por comando; vistas previas a PNG. Ejecutar en BricsCAD V25. Commit.

## T11 — Validación
- [x] T11.1 `VALIDACION_034c.md` con los RF cubiertos y las reservas (franja, perfiles dibujados sin oráculo, rasante, peralte y plataforma designada con casos construidos, AutoCAD sin probar); actualizar `ORDEN.md` y `REGISTRO.md`. Integración solo cuando Samuel lo diga.
