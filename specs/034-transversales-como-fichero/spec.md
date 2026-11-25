# Spec 034 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Spec interna 034a — Transversales como fichero (`.TRA`): obtener, varias superficies, edición y conversiones

**Estado:** Hecha con reservas: 034a a 034c (24-25/11/2026) · **Fase:** E2 · **Depende de:** 020 (`TraFile`, `LonFile`, `EjeFile`), 006 (eje y rasante), `ITPERTRANS` (muestreo de transversales, `Alignment.Stations/Section`), 009 (listados), 032a (segmento) · **Estimación:** 25-40 días (por prioridades P1-P3) · **Referencia de Álvaro:** no existe.

## Contexto y objetivo
tcpMDT separa **obtener** los perfiles transversales a un fichero `.TRA`, **editar** ese fichero y **dibujarlo**. IM-Terra hoy calcula transversales y los dibuja en el mismo paso (`ITPERTRANS`) y no escribe ni edita `.TRA` salvo `ITSECEXPORTAR` y el segmento. Esta spec añade el **fichero de transversales como entidad de trabajo**: obtener (de una superficie, de **varias superficies** y de **varios ejes**), listar, **editar** con las utilidades de tcpMDT y **convertir** otras fuentes a `.TRA`. El **dibujo** (matriz, guitarra, fases, proyecciones) es la 034b; los esviados `.TRE` y el editor gráfico, la 037; la cubicación por perfiles, la 036.

## Lo observado y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\03_Modulos\Perfiles_transversales.md`, `04_Formatos_y_configuracion\formato_TRA.md` y `06_Observaciones_en_vivo\Funciones_probadas.md` **§7, §41 y §42**.
- **[APP §7] Obtener Perfiles:** diálogo «Perfil Transversal» con superficie, fichero, origen, distancias, PK inicial/final, Longitud izquierda/derecha (30 por defecto), Extremos (Cortar/Repetir/Interpolar), Muestreo (puntos singulares, distancias, intersección con ejes, intervalo 2 m, intervalo en curvas 2 m, primer PK), sentido y opciones; `.TRA` con `PK  distancia  cota  código` y cabecera de dos líneas `*ruta.EJE` / `*ruta.SUP`.
- **[APP §41.1] Varias superficies:** lista de superficies, un eje, un único muestreo; **un `.TRA` por superficie con nombre `<superficie>_<eje>.TRA`** junto al eje y **cabecera de una línea** `*<eje>`; dos superficies con el mismo nombre se sobrescriben sin aviso.
- **[APP §42] Edición:** *Desplazar P.K.* suma el desplazamiento a los PK y **descarta la cabecera**; *Invertir* (avance: PK nuevo = PK inicial + PK final − PK antiguo; distancias: cambia el signo y reordena; ambas por defecto) escribe en el sitio con `.BAK` y **convierte la cabecera en dos líneas basura** (no se reproduce); *Filtrar* es un **adelgazamiento por distancia horizontal mínima** (83 de 86 perfiles idénticos con regla simple); *Prolongar* añade un vértice a la distancia pedida con código `Pendiente` (cota por la pendiente de los dos últimos vértices) y no toca los perfiles que ya llegan.
- **[REF Perfiles_transversales §3]** reglas del resto (Desplazar Eje/Cotas, Filtrar por PK, Unir, Concatenar, Recortar, Comparar, Cotas de Longitudinal, Insertar Polilíneas, Interpolar, Entrada Manual, y los «Convertir…»), **sin observar en la aplicación**.
- **[CÓDIGO] Ya existe:** `Road/TraFile` (lectura y escritura exactas, `TraDocument/TraProfile/TraPoint`), `Road/LonFile`, `Profile.cs` (`Alignment`, `Stations`, `Section`, `CrossSection`), `ITPERTRANS`, `Listing/` (spec 009), `Segment/` (032a).

## Usuarios
Ingenieros de pistas y viales que obtienen los transversales una vez, los corrigen y reutilizan en otros comandos (secciones, volumen, dibujo, segmento).

## Historias
- H1 (P1): Quiero **obtener** los transversales de un eje a un `.TRA` con los mismos parámetros de muestreo que tcpMDT y reutilizarlo después.
- H2 (P1): Quiero obtener los transversales de **varias superficies** (un `.TRA` por superficie) o de **varios ejes** con un único muestreo.
- H3 (P1): Quiero **corregir** un `.TRA`: desplazar PK, eje o cotas, prolongar los cortes, invertirlos, filtrar vértices o PK.
- H4 (P2): Quiero **unir, concatenar, recortar y comparar** `.TRA`, ajustar sus cotas a un longitudinal e insertar polilíneas 3D.
- H5 (P3): Quiero **convertir** puntos, perfiles dibujados, líneas en planta, un longitudinal, una sección sencilla o cortes dibujados a `.TRA`, **interpolar** cortes y teclearlos a mano.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Cross/`, sin CAD)**
- RF-1 (P1): EL SISTEMA obtendrá los transversales de un eje y una superficie con las opciones de [APP §7] (rango de PK, anchura izquierda/derecha, extremos Cortar/Repetir/Interpolar, puntos singulares, distancias, intersección con ejes, intervalo y intervalo en curvas, primer PK, límites de cota, líneas de corte, sentido, interpolar cota de eje) y devolverá un `TraDocument` con los códigos de la fuente (`MDT`).
- RF-2 (P1): EL SISTEMA escribirá y leerá el `.TRA` con `TraFile` (020) y la cabecera de [APP §7] (dos líneas: eje y superficie).
- RF-3 (P1): EL SISTEMA obtendrá los transversales de **varias superficies** con un único muestreo y escribirá un `.TRA` por superficie con nombre `<superficie>_<eje>.TRA` en la carpeta del eje y cabecera de una línea `*<eje>` [APP §41.1]; **avisará** si dos superficies tienen el mismo nombre en vez de sobrescribir.
- RF-4 (P1): EL SISTEMA obtendrá los transversales de **varios ejes** con los mismos parámetros, un `.TRA` por eje con el nombre del eje como sufijo [REF §3.3].
- RF-5 (P1): EL SISTEMA aplicará a un `.TRA` las ediciones de fichero: **desplazar PK** (nuevo PK inicial), **desplazar eje** (suma a todas las distancias) y **desplazar cotas** (suma a las cotas) [REF §3.14-3.16; APP §42.1]; **prolongar** cortes a una distancia, por lado o ambos, en modo horizontal o pendiente, con código `Pendiente`/`Horizontal` [APP §42.4]; **invertir** avance y/o distancias [APP §42.2]; **filtrar por distancia** (espaciado mínimo de vértices) [APP §42.3] y **filtrar por regresión** (simplificación de vértices por franja) [REF §3.19]; **filtrar por PK** (intervalo o lista) [REF §3.20].
- RF-6 (P1): EL SISTEMA no escribirá las líneas basura de la cabecera que deja tcpMDT al invertir y conservará (o creará) la cabecera según el fichero; tras editar **dejará copia `.BAK`** como tcpMDT [APP §42.2; REF §3.14].
- RF-7 (P1): EL SISTEMA listará un `.TRA` por PK (P.K., cota de eje, nº de vértices) y los vértices de un PK, con la tabla de la 009 [REF §3.32].
- RF-8 (P2): EL SISTEMA **unirá** dos `.TRA` (completar perfiles; extremos con taludes verticales), **concatenará** todos los `.TRA` de una carpeta (mezclando los PK comunes), **recortará** cortes con polilíneas en planta y **comparará** dos `.TRA` (P.K., distancia, cota 1, cota 2, diferencia) [REF §3.34-3.37].
- RF-9 (P2): EL SISTEMA ajustará las cotas de un `.TRA` a un `.LON` (a la posición de eje con desplazamiento de todo el corte, o solo a los vértices de eje, interpolando) [REF §3.38] y **insertará vértices** de polilíneas 3D en cada corte con código `POL` [REF §3.39].
- RF-10 (**034c, fuera de alcance de 034a**): EL SISTEMA **convertirá** a `.TRA` desde: puntos [REF §3.5], perfiles dibujados (modos manual y automático) [REF §3.6], líneas en planta [REF §3.7], un longitudinal con anchura y pendiente fijas [REF §3.8], una sección sencilla [REF §3.9] y cortes dibujados a mano [REF §3.10]; **interpolará cortes** [DCL transverinterpola] y permitirá la **entrada manual** de cortes [REF §3.12].

**CAD (comunes a AutoCAD y BricsCAD; fuentes compartidas)**
- RF-11 (P1): EL SISTEMA ofrecerá `ITTRAOBTENER`, `ITTRAVARIASSUP` e `ITTRAVARIOSEJES` (cuadro con vista previa, una transacción por comando, sin modificar el dibujo salvo el dibujo opcional de cortes en planta) y `ITTRALISTAR`.
- RF-12 (P1): EL SISTEMA ofrecerá `ITTRAEDITAR` (cada operación con fichero de origen y de destino) (operación a elegir: desplazar PK/eje/cotas, prolongar, invertir, filtrar por distancia, por regresión o por PK) con fichero de origen y de destino.
- RF-13 (P2): EL SISTEMA ofrecerá `ITTRAUNIR`, `ITTRACONCATENAR`, `ITTRARECORTAR`, `ITTRACOMPARAR`, `ITTRACOTASLON` e `ITTRAINSERTARPOL`.
- RF-14 (**034c**): EL SISTEMA ofrecerá `ITTRACONVERTIR` (fuente a elegir), `ITTRAINTERPOLAR` e `ITTRAMANUAL`.
- RF-15: Panel «Transversales» en la cinta y el menú (por `CommandTable`), `ITAYUDA` y README.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes; diferencias entre CAD solo en `Platform/`.
- RNF-2: Obtener 5 000 cortes de 40 vértices y editarlos (cualquier utilidad de RF-5) en ≤ 2 s; filtrar o desplazar un `.TRA` de 1 800 líneas en ≤ 100 ms.
- RNF-3: Sin dependencias nuevas; los `.TRA` se escriben con las convenciones de la 020 (Latin-1, CRLF, `%8.3f`).

## Casos límite
Eje que sale de la superficie (extremos a Cortar/Repetir/Interpolar); corte con datos solo a un lado; islas (huecos sin superficie); dos superficies con el mismo nombre; PK duplicados o decrecientes en un `.TRA` de entrada; `.TRA` vacío o con líneas desconocidas (`RawLines`); invertir dos veces = original; prolongar un perfil que ya llega más lejos; filtrar con franja 0; filtrar por PK sin ningún PK en el fichero; concatenar ficheros con PK solapados; ajustar cotas con PK fuera del `.LON`; cabecera ausente o de una línea; rutas con espacios (`|`) y caracteres no ASCII (020).

## Fuera de alcance
Dibujar los perfiles, guitarras, dibujo en fases, proyectar polilíneas y puntos y dibujo en planta (034b); guitarras configurables (035); cubicación por perfiles (036); perfiles esviados `.TRE` y el editor gráfico «Revisar Perfiles» (037); importar y exportar a otros formatos (`convtransver`, formatos sin documentar); actualización automática del dibujo al cambiar el eje o la superficie; túneles `.TRI`/`.TRS`.

## Criterios de finalización
1. **Oráculos de ficheros (tcpMDT 25):**
   - Desplazar PK +250 sobre `Solera.TRA` = `out_despk_250b.TRA` (byte a byte, sin cabecera).
   - Invertir (avance, distancias y ambas) sobre `Solera.TRA` = `inv_avance`, `inv_dist` e `inv_both` **salvo las dos líneas basura de cabecera** (documentada).
   - Prolongar 10 en modo Pendiente = `out_prolong_10_pend.TRA` (byte a byte).
   - Filtrar 0,100 = `out_filt_010.TRA` en ≥ 83 de 86 perfiles y los 3 restantes con una diferencia de un vértice con distancia 0,100 entre vecinos.
   - Obtener de varias superficies sobre `Solera.SUP` y `Resultados\Solera2.SUP` = `Solera_Solera.TRA` y `Solera2_Solera.TRA` con la tolerancia que fije el plan (cota ±1 mm; mismo conjunto de 194 PK).
2. **Propiedades:** invertir dos veces devuelve el original; desplazar +d y −d devuelve el original; filtrar es idempotente; unir y concatenar conservan el número de PK; comparar un fichero consigo mismo da diferencias nulas; prolongar no cambia los vértices existentes.
3. **Sin oráculo de tcpMDT** (reglas del manual; se prueban con ejemplos numéricos del propio manual y casos construidos): desplazar eje y cotas, filtrar por PK y por regresión, unir, concatenar, recortar, comparar, cotas de longitudinal, insertar polilíneas, conversiones e interpolar. **Cada uno queda documentado como tal en la validación.**
4. **BricsCAD V25:** una sonda `ITPRUEBATRA` (obtener, varias superficies, editar, listar) y un comando con cuadro; **un solo `U` por comando**. Compila en BricsCAD V25 (completa y mínima); AutoCAD lo prueba Álvaro.

## Decisiones (tomadas por Samuel el 24/11/2026)
- **D-1 (alcance):** todo el menú de ficheros de transversales: obtener, varias superficies/ejes, edición, unir/concatenar/…, conversiones, interpolar y entrada manual (con prioridades P1-P3 de arriba).
- **D-2 (compatibilidad):** nombres `<superficie>_<eje>.TRA` y cabecera de una línea como tcpMDT; con aviso si hay nombres repetidos.
- **D-3 (filtrar):** se reproduce el adelgazamiento por distancia observado (§42.3) **y además** se añade un filtro por **regresión real** (simplificación por franja), como comandos separados.

## Dudas abiertas (las resueltas están en «Resolución de los huecos»)
1. Reglas del muestreo de «Obtener Perfiles» que no se observaron (Intervalo en curvas frente a intervalo en recta, «Primer PK», líneas de corte, límites de cota y «Capa Refuerzo-Desbroce», «Interpolar cota de eje»).
2. Todas las utilidades de RF-8, RF-9 y RF-10 sin observar en la aplicación (ver §42.5).
3. Código de los vértices añadidos por *Prolongar* en modo Horizontal y por *Unir* e *Interpolar*.
4. Tratamiento de las islas (huecos) al obtener y al filtrar.

## Clarificación (revisión QA de la propia spec, 24/11/2026)
Huecos y contradicciones detectados; **no se resuelven aquí**, se deciden con Samuel al aprobar:
1. **El alcance de D-1 es muy grande y lo no observado domina:** RF-8, RF-9 y RF-10 (≈ la mitad de los requisitos) no tienen oráculo y varios ni siquiera tienen reglas numéricas en el manual. [NECESITA ACLARACIÓN: ¿se hace un Paso 0 ampliado (observar cada utilidad) antes de aprobar, o se implementan P1 y P2 y se difiere P3 hasta observarlo?]
2. **RF-1 no define el algoritmo:** de «Obtener Perfiles» solo se observó el diálogo y un fichero (`prueba_puntos.TRA`); cómo se eligen los PK entre puntos singulares, intervalo y intervalo en curva, y cómo se tratan los extremos y las islas no está escrito. [NECESITA ACLARACIÓN: ¿cuántos casos de oráculo con tcpMDT hacen falta (por ejemplo, rectas, curvas, eje que sale de la superficie y cada modo de extremo) antes de fijar el plan?]
3. **Cabecera:** tcpMDT escribe dos líneas al obtener, una en varias superficies y **ninguna** tras Desplazar PK. RF-6 dice «conservar o crear según el fichero» sin fijar qué hace IM-Terra tras editar: ¿conservar siempre la cabecera original (mejor para quien la use, distinto de tcpMDT) o descartarla como tcpMDT?
4. **Filtrar por regresión (D-3):** no existe en tcpMDT, no hay oráculo ni algoritmo definido (franja respecto a qué recta, qué vértices se conservan). Hay que fijar la regla antes del plan.
5. **Nombres y comandos:** los `IT…` no admiten cifras (`ITSEGAPOLILINEA` se renombró en la 032a); conviene fijar ya los nombres definitivos de RF-11 a RF-14.
6. **Dibujo opcional de los cortes en planta** (`Representar Cortes`, capa `TRANS`) pertenece a 034b; RF-11 lo menciona pero no lo cubre.
7. **Selección de la superficie** de cada `.TRA` obtenido: tcpMDT lee `.SUP`/`.MDE`; IM-Terra trabaja con superficies cargadas en el dibujo y con curvas de nivel. [NECESITA ACLARACIÓN: ¿varias superficies = varios ficheros `.SUP`, superficies abiertas en el dibujo o ambos?]
8. **Rendimiento (RNF-2):** no hay medida de referencia en tcpMDT; es una meta propia.

### Resolución de los huecos (Samuel, 24/11/2026)
| Hueco | Decisión |
|---|---|
| 1 Alcance | **P1 y P2 en 034a; P3 (RF-10 «Convertir…», interpolar cortes y entrada manual, RF-14) pasa a la spec 034c** y se desarrollará tras observarlo en tcpMDT. |
| 2 Algoritmo de «Obtener» | Se **reutiliza el muestreo de `ITPERTRANS`** (`Alignment.Stations/Section`) y, **antes del plan**, se generan con tcpMDT **4 ficheros de oráculo**: eje recto, eje con curva, eje que sale de la superficie y cada modo de extremo (Cortar/Repetir/Interpolar); con ellos se ajustan las reglas de RF-1. |
| 3 Cabecera | Las ediciones **conservan la cabecera `*` del fichero de origen** (o ninguna si no la tenía); los oráculos de §42 se comparan **ignorando la cabecera** (RF-6). |
| 4 Filtrar por regresión | **Douglas-Peucker con franja vertical** (tolerancia en cota; siempre conserva los extremos y el vértice del eje), como comando distinto del filtro por distancia de tcpMDT (RF-5). |
| 5-6 Comandos | `ITTRAOBTENER`, `ITTRAVARIASSUP`, `ITTRAVARIOSEJES`, `ITTRALISTAR`, `ITTRAEDITAR`, `ITTRAUNIR`, `ITTRACONCATENAR`, `ITTRARECORTAR`, `ITTRACOMPARAR`, `ITTRACOTASLON`, `ITTRAINSERTARPOL`; el dibujo de cortes en planta se quita de 034a (va a 034b) y `ITTRAOBTENER` no modifica el dibujo (RF-11, RF-13). |
| 7 Superficies | La lista de «varias superficies» admite **ficheros `.SUP`/`.MDE` y la superficie actual del dibujo** (RF-3). |
| 8 Rendimiento | RNF-2 se queda como meta propia. |

**Hecho (24/11/2026):** los oráculos de «Obtener» del hueco 2 están en `Funciones_probadas.md` §43 (`obt_recta`, `obt_curva`, `obt_ext_cortar`, `obt_ext_repetir`, `obt_ext_interpolar`): PK = inicial + n × intervalo y el final; en curva rige el intervalo de curvas; los puntos singulares del eje se insertan; Repetir e Interpolar añaden un vértice a la distancia pedida con código `Interpolado`; cabecera de una línea (eje). **Pendiente de aprobar la spec.**


---

# Spec interna 034b — Dibujo de transversales: matriz de perfiles con guitarra, planta, proyecciones y rotulado

**Estado:** Hecha con reservas: 034a a 034c (24-25/11/2026) · **Fase:** E2 · **Depende de:** 034a (`TraFile`, `Cross/`), 020 (`TraDocument`, `EjeFile`), 006 (eje), 009 (tablas), `ProfileDrawer` de `ITPERTRANS` (solo como referencia de estilo; no se modifica) ·

## Contexto y objetivo
tcpMDT separa **obtener** los perfiles a un `.TRA` (034a, hecha), **editarlos** y **dibujarlos**. IM-Terra hoy calcula y dibuja los transversales en un solo paso (`ITPERTRANS`, `ITSEGPERFILES`) con una disposición propia; **no dibuja un `.TRA` existente** ni reproduce la matriz de tcpMDT. Esta spec añade el **dibujo a partir de un `.TRA`**: matriz de perfiles con la guitarra y los textos de tcpMDT, el dibujo de los cortes en planta, la proyección de polilíneas y puntos sobre los perfiles dibujados, su rotulado y su borrado. Los comandos de 034a no cambian.

## Lo observado y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\03_Modulos\Perfiles_transversales.md` §3.22-§3.31 y `06_Observaciones_en_vivo\Funciones_probadas.md` **§41.2** y **§44** (Paso 0 de esta spec; volcados CSV en `_pruebas\transversales_034b\`).
- **[APP §41.2, §44.1] Dibujar Perfiles:** cuadro con fichero, límites de PK, espacio, filas × columnas, título, papel «Continuo», escalas, altura de texto, celda, estilo de representación y «Elementos…», «Avanzadas…», «Terrenos…». Con `Solera8.TRA` (7 PK) propone **4 filas × 2 columnas**, celda **22 × 70**; el dibujo (**1013 entidades**) sale en las capas `PERTRAN-TERRENO` (una polilínea por perfil), `-EJE` (línea vertical de 17,5), `-TEXTO` (título, `ESCALA 1:1000`, `P.K.=  0.000 - Perfil nº 1` de altura 3, `Zt=…` de altura 1,5), `-GUITARRA` y `-GUITARRA_N` (líneas y textos verticales por vértice). **Matriz por columnas** de arriba abajo; paso 84 en vertical (70 + 14) y 26 en horizontal (22 + 4).
- **[APP §44.2] Elementos sobre el perfil:** cotas, distancias (verticales) y pendientes (`-26.36%`, inclinadas) a altura de texto **h/4**, marca por vértice (círculo o línea en `PERTRAN-TEXTO_L`).
- **[APP §44.3] Avanzadas:** sentido invertido (perfil 1 abajo, numeración hacia arriba), rejilla (bloque `CAJETIN` por perfil con capas `CAJETIN_ABSCISAS`, `_ORDENADAS` y `_TEXTO`), textos agrupados/individuales.
- **[APP §44.4] Dibujar en Planta:** cuadro `planta90`; una línea por tramo de cada corte y textos de número, PK (altura 3) y pendiente (altura 0,6, 1 decimal, `V.` en vertical) en `PERTRAN-TRANS`.
- **[APP §44.6] Proyectar Polilíneas:** bloque de alzado obligatorio, designar la polilínea 3D, el eje y un eje de perfil; inserta un bloque por perfil cruzado, en la capa de la polilínea, en X = eje + desplazamiento e Y = cota del cruce. **Proyectar Puntos:** cuadro con tolerancia de PK (0,05), distancia máxima al eje (20), bloques o marcas y rótulos; solo acepta puntos de MDT con cota; resultado no visto.
- **[REF §3.13, §3.21, §3.31] Rotular Distancia y Cota, Buscar y Borrar:** sin observar.
- **[CÓDIGO] Ya existe:** `ProfileDrawer.DrawSections` (disposición propia), `CadUtil` (capas, textos, polilíneas), `Listing/`, `Cross/` (034a), la vista previa de diálogos (`Previews`).

## Usuarios
Ingenieros de pistas y viales que dibujan transversales de un `.TRA` para entregarlos, revisarlos y completarlos con tuberías, líneas o puntos de replanteo.

## Historias
- H1: Quiero **dibujar un `.TRA`** en una matriz de perfiles con título, cota del eje, terreno, eje y guitarra como en tcpMDT.
- H2: Quiero **elegir qué se rotula** (PK, numeración, cotas, distancias, pendientes, guitarra), el sentido, la rejilla y guardar ese **estilo** para reutilizarlo.
- H3: Quiero ver los **cortes en planta** sobre el eje con su número, PK y pendientes.
- H4: Quiero **proyectar polilíneas 3D y puntos** del plano sobre los perfiles ya dibujados y **rotular** distancia y cota de puntos.
- H5: Quiero **encontrar y borrar** un grupo de perfiles dibujado por su título.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/CrossDraw/`, sin CAD): el dibujo se calcula como una lista de primitivas (línea, polilínea, texto, círculo, inserción) con capa, y el CAD solo las crea.**
- RF-1: EL SISTEMA calculará la **disposición** de un `.TRA`: filas y columnas propuestas, celda (longitud = anchura del perfil más ancho; altura 70), paso (celda + 4 en horizontal, celda + 14 en vertical), orden por columnas de arriba abajo (invertido: de abajo arriba) y origen (propuesta de filas × columnas casi cuadrada, **regla propia**, editable) [APP §41.2, §44.1, §44.3].
- RF-2: EL SISTEMA generará por cada perfil las primitivas de la matriz: título general y escala, texto `P.K.=` y `Perfil nº`, `Zt=` (cota del eje), polilínea de terreno, línea de eje y **guitarra** con filas de distancias, cotas de terreno y códigos (texto vertical por vértice, títulos de fila) en las capas `PERTRAN-TEXTO`, `-TERRENO`, `-EJE`, `-GUITARRA` y `-GUITARRA_N` (prefijo `PERTRAN` configurable) [APP §44.1].
- RF-3: EL SISTEMA aplicará los **elementos configurables**: rotular o no cada texto (numeración, PK, `Zt=`, distancia parcial `DP=`; `X=`/`Y=` quedan fuera: solo existen con segmento), su prefijo, decimales y color, y la guitarra (distancias a eje, cotas de terreno, códigos; alineación horizontal o vertical; posición en guitarra o sobre el terreno; título; intervalo entre elementos; control de solapes) [APP §41.2; REF §3.22.1].
- RF-4: EL SISTEMA dibujará, a petición, **cotas, distancias y pendientes sobre el perfil** (altura de texto h/4, orientación, 2 decimales, marcas de vértice como círculos o líneas en `PERTRAN-TEXTO_L`) [APP §44.2].
- RF-5: EL SISTEMA aplicará las opciones **avanzadas**: sentido normal o invertido, rejilla (bloque `CAJETIN` y capas `CAJETIN_*`) o regla vertical, posición de los textos (agrupados o individuales; horizontal y vertical), estilo de texto del CAD [APP §44.3; REF §3.22.2].
- RF-6: EL SISTEMA **grabará y recuperará el estilo de representación** (todas las opciones de RF-1 a RF-5) en un fichero de texto propio `.ITTDB` con rutas relativas y sin leer el de tcpMDT [D-4].
- RF-7: EL SISTEMA dibujará los **cortes en planta** de un `.TRA` sobre un eje: una línea por tramo de cada corte (anchura del `.TRA` o definida), número, PK (lado y decimales) y pendientes (con control de solape), en una capa elegida (`PERTRAN-TRANS`), con la opción de limpiar la capa [APP §44.4].
- RF-8: EL SISTEMA **proyectará polilíneas 3D** (por capas o entidades) sobre los perfiles de una matriz dibujada, como polilínea o bloque de alzado [REF §3.28].
- RF-9: EL SISTEMA **proyectará puntos** (de MDT o coordenadas del dibujo) sobre los perfiles: proyecta al eje, calcula el PK, busca el corte dentro de una tolerancia y una distancia máxima al eje, y rotula número, desplazamiento, cota o código; avisa de los puntos que no proyectan [REF §3.29].
- RF-10: EL SISTEMA **rotulará la distancia y la cota** de puntos de un perfil dibujado (sentido, qué rotular, prefijos, altura y decimales) [REF §3.31].
- RF-11: EL SISTEMA **vinculará cada matriz dibujada** a su título, eje y `.TRA` (datos extendidos propios en la línea de eje de cada perfil) para **buscar** y **borrar** perfiles por título o por PK, y para que RF-8 a RF-10 reconozcan los perfiles al designar uno [REF §3.13, §3.21].
**CAD**
- RF-12: EL SISTEMA ofrecerá `ITTRADIBUJAR` (cuadro con vista previa de la disposición), `ITTRAPLANTA`, `ITTRAPROYPOL`, `ITTRAPROYPUN`, `ITTRAROTULAR`, `ITTRABUSCAR` e `ITTRABORRAR`, cada uno en **una transacción** (un solo `U`), con las opciones guardadas en la sección «Transversales» de `config.xml`.
- RF-13: Panel «Transversales» ampliado con los siete botones, `ITAYUDA` y README, con la nota de lo no hecho.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes; diferencias entre CAD solo en `Platform/`.
- RNF-2: Dibujar 194 perfiles de 20 vértices con guitarra y elementos en ≤ 15 s (tcpMDT tarda ≈ 50 s con 194 perfiles) y la disposición/primitivas en el núcleo en ≤ 1 s.
- RNF-3: Sin dependencias nuevas; el estilo `.ITTDB` en UTF-8 sin BOM, un campo por línea.

## Casos límite
`.TRA` con un solo perfil o con perfiles sin vértices a un lado; PK fuera del eje; filas × columnas que no encajan (celdas vacías); perfiles muy anchos o con cotas muy distintas (altura de celda); capas ya existentes y bloque `CAJETIN` ya definido; matriz dibujada dos veces con el mismo título; proyectar sobre una matriz borrada.

## Fuera de alcance
**Dibujar en Fases** y «Terrenos…» (varios `.TRA` superpuestos; editor externo no accesible), **Añadir Perfiles al Dibujo**, **perfiles esviados** (037), **Dibujar Cortes** y convertir (034c), guitarras configurables y `.GTR` (035), **actualización automática** al cambiar el eje o la superficie, dibujo con segmento (rasante, rojas, firmes, tramas, bloques de firme), **formato de hoja** (`HOJAS.DAT`) y presentaciones, **Proyectar Puntos en Planta**, cubicación por perfiles (036).

## Criterios de finalización
1. **Oráculos del dibujo (tcpMDT 25, `_pruebas\transversales_034b`):** con `Solera8.TRA` y los ajustes de cada prueba, el plan de primitivas del núcleo coincide con los volcados CSV: **mismo número de entidades por tipo y capa** y posiciones a ≤ 0,01 en `d01_defecto` (1013 entidades), `d02_perfil_marcas`, `d03_rejilla_invertido_agrupado` y `d04_planta` (262).
2. **Propiedades:** el origen desplaza todo el dibujo sin cambiar su forma; el invertido es el reflejo vertical del orden; la rejilla no cambia el terreno; las primitivas no dependen del CAD.
3. **Sin oráculo** (reglas del manual, ejemplos construidos): proyectar polilíneas y puntos, rotular, buscar y borrar, filas × columnas propuestas, textos agrupados, regla vertical.
4. **BricsCAD V25:** sonda `ITPRUEBADIB` (dibujar un `.TRA`, planta, proyectar, rotular, buscar y borrar); un solo `U` por comando; compila en V25 completa y mínima; AutoCAD sin probar.

## Decisiones (tomadas por Samuel el 24/11/2026)
- **D-1 (alcance):** Dibujar Perfiles + Planta + Proyectar (polilíneas y puntos) + Rotular + Buscar/Borrar; fuera Fases, Añadir, esviados, Cortes.
- **D-2 (Paso 0):** observar en tcpMDT las opciones de dibujo con un `.TRA` corto (hecho; §44).
- **D-3 (ITPERTRANS):** `ITTRADIBUJAR` nuevo desde `.TRA`; `ITPERTRANS` y `ITSEGPERFILES` no cambian.
- **D-4 (formato):** solo continuo; estilo de representación en fichero propio `.ITTDB`; hojas y presentaciones, después.

## Dudas abiertas
1. **Filas × columnas propuestas:** 7 perfiles → 4 × 2 y 194 → 15 × 13 (§41.2, §44.1); no se deduce la regla (no es √n). [NECESITA ACLARACIÓN]
2. **Origen «Automático»:** el dibujo no cae en el 0,0 (aquí título en x = 441,4); no se sabe de qué depende.
3. **Marcas de guitarra por intervalo** (20 por defecto): con este fichero sale un texto por vértice; falta observarlo con un perfil más ancho que el intervalo.
4. **Textos agrupados**, **regla vertical** y el contenido exacto del bloque `CAJETIN`: efecto no separado en `d03`.
5. **Vínculo del dibujo con el `.TRA`:** tcpMDT lo guarda en un mecanismo no documentado; IM-Terra usa datos extendidos propios (RF-11) y no puede reconocer matrices dibujadas por tcpMDT.
6. Resultado de Proyectar Puntos (con puntos de MDT), Rotular Distancia y Cota, Buscar y Borrar: sin observar (la segunda tanda observó Proyectar Polilíneas y el cuadro de Proyectar Puntos).

## Clarificación (revisión QA de la propia spec, 24/11/2026)
Huecos y contradicciones detectados; **no se resuelven aquí**, se deciden con Samuel al aprobar:
1. **Alcance grande con mucho sin oráculo:** RF-1 a RF-7 tienen oráculos de CSV, pero RF-8 a RF-11 (≈ un tercio) no. ¿Se aprueban así (reglas propias) o se observan primero Proyectar y Rotular?
2. **RF-1 depende de las dudas 1 y 2:** sin la regla de filas × columnas y del origen automático, la disposición propuesta no coincidirá con la de tcpMDT; se podría proponer una regla propia (aproximadamente cuadrada) y declararlo como reserva.
3. **RF-3 menciona `X=`/`Y=`** que en tcpMDT solo salen con segmento; sobra o se aplaza a una spec con segmento (ahora fuera de alcance). Se propone quitarlo del requisito.
4. **«Actualizar tras cambios en el eje o superficie»** aparece en el cuadro de tcpMDT (activa por defecto) pero queda fuera: ¿se muestra desactivada o se omite en el cuadro?
5. **Nombres de comandos:** `ITTRAPROYPOL`/`ITTRAPROYPUN` y el resto (sin cifras, `^IT[A-Z]+$`); conviene fijarlos ahora.
6. **RF-11 (vínculo):** datos extendidos propios frente a un diccionario por matriz; ¿qué pasa si el usuario copia o mueve la matriz? Se propone localizar por título y PK, no por posición.
7. **Capas y estilo:** las capas `PERTRAN-*` ya las usa `ITPERTRANS` (distinta disposición); dibujar los dos en el mismo dibujo mezclaría el contenido: ¿se añade un prefijo configurable (como `LayerPrefix` de `ITPERTRANS`)?
8. **RNF-2** (15 s) sin medición de IM-Terra.

## Resolución de los huecos (Samuel, 24/11/2026)
| Hueco | Decisión |
|---|---|
| 1 Sin oráculo | **Observar Proyectar y Rotular en tcpMDT antes del plan** (segunda tanda del Paso 0); Buscar y Borrar con reglas propias. |
| 2 Filas × columnas y origen | **Regla propia casi cuadrada**, filas y columnas editables, declarada como reserva; el origen por defecto es el punto designado. Celda, paso y orden siguen a tcpMDT. |
| 3 `X=`/`Y=` | **Se quitan del RF-3** (solo con segmento; fuera de alcance). |
| 4 «Actualizar tras cambios» | **Se omite** en el cuadro; se anota en README y validación. |
| 5 Nombres | `ITTRADIBUJAR`, `ITTRAPLANTA`, `ITTRAPROYPOL`, `ITTRAPROYPUN`, `ITTRAROTULAR`, `ITTRABUSCAR`, `ITTRABORRAR`. |
| 6 Vínculo | **Datos extendidos propios** (título, PK, eje y `.TRA`) en la línea de eje de cada perfil; se localiza por título y PK, no por posición; no reconoce matrices de tcpMDT. |
| 7 Capas | Las `PERTRAN-*` de tcpMDT con **prefijo configurable** para no mezclar con `ITPERTRANS`. |
| 8 RNF-2 | Se deja y **se mide en la validación** (Solera completa en BricsCAD). |
Estado de las dudas abiertas 1 y 2: resueltas como reserva; 3-4: se observan en la segunda tanda si es posible; 5 y 6: ver arriba.


---

# Spec interna 034c — Crear transversales: convertir desde longitudinal, puntos, sección sencilla, planta y perfiles dibujados; interpolar cortes y entrada manual

**Estado:** Hecha con reservas: 034a a 034c (24-25/11/2026) · **Fase:** E2 · **Depende de:** 034a (`Cross/`, `TraFile`), 034b (vínculo de la matriz, `CrossLink`), 020 (`LonFile`, `RasFile`, `PerFile`, `EjeFile`), 006 (eje y rasante), 007 (secciones y taludes), 018/001 (superficie actual), 009 (tablas) ·

## Contexto y objetivo
La 034a obtiene transversales de una superficie y la 034b los dibuja. tcpMDT tiene además una familia «Crear Perfiles» que genera un `.TRA` desde otras fuentes. Esta spec añade la parte de **cálculo y de datos** de esa familia que se puede hacer bien (decisión de Samuel, 24/11/2026): Convertir **Longitudinal**, **Puntos**, **Sección Sencilla**, **Planta** y **Perfiles Dibujados** (modo automático), **Interpolar Cortes** y la **Entrada Manual** con tabla editable. Quedan fuera el modo manual de Perfiles Dibujados y Dibujar/Convertir Cortes (designar puntos uno a uno).

## Lo observado y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\03_Modulos\Perfiles_transversales.md` §3.5-§3.12 y `06_Observaciones_en_vivo\Funciones_probadas.md` **§45** (Paso 0 de esta spec; oráculos en `_pruebas\transversales_034c\`).
- **[APP §45.1] Longitudinal:** `lon_a.TRA` (99 PK = vértices del `.LON` + múltiplos del intervalo; distancias cada 5 con el eje, código `Eje`; pendiente a cada lado) y `lon_b.TRA` (sin puntos singulares: solo 0, 100, 200 y 300; distancias −10, −6, −2, 0, 4, 7 = desde el borde izquierdo y desde el eje).
- **[APP §45.2] Puntos:** `pun_a.TRA`: usa los puntos de MDT de tcpMDT; un vértice por punto dentro de la franja y la anchura, código `<código>,<número>`; PK del intervalo y después los singulares, sin ordenar.
- **[APP §45.3] Sección sencilla:** `sec_a.TRA`: cinco vértices por PK (talud izquierdo `119`/`139`, borde `80`, eje `0`, borde `80`, talud derecho).
- **[APP §45.4] Interpolar:** `interp_a.TRA`: conserva los cortes y añade los de los múltiplos del intervalo con código `Interpolado`, con los vértices de los dos vecinos y la cota media ponderada.
- **[APP §45.5] Entrada manual:** lista de P.K., distancia, cota y código con Intro para añadir; escribe `  10.000   -3.000  100.500 AB`.
- **[REF §3.7, §3.6] Planta y perfiles dibujados:** reglas del manual sin observar (esviados con código `Esviado` a más de 1°, redondear PK a 0,5; capas, prefijos `P.K.=` y `Zt=`, referencia de cota y factor vertical).
- **[CÓDIGO] Ya existe:** `TraFile/TraDocument`, `CrossGenerate/CrossEdit/CrossDrawer/CrossLink` (034a/b), `LonFile`, `RasFile`, `PerFile`, `AxisQuery`, `SectionSolver` (007), `Alignment.Stations`, `PointService`.

## Usuarios
Ingenieros de pistas y viales que necesitan transversales de un proyecto que no viene de una superficie (longitudinal con pendientes, puntos de topografía, sección tipo, líneas dibujadas) o que corrigen un `.TRA` a mano.

## Historias
- H1: Quiero generar un `.TRA` desde un **longitudinal** con anchura y pendientes, o desde una **nube de puntos** y un eje.
- H2: Quiero una **sección sencilla** (plataforma y taludes) sobre un terreno natural sin definir una sección tipo.
- H3: Quiero **interpolar** cortes intermedios a un intervalo o en PK concretos.
- H4: Quiero convertir **líneas de planta** y **perfiles dibujados** (por ejemplo, los de `ITTRADIBUJAR` retocados) a un `.TRA`.
- H5: Quiero **teclear** y corregir cortes en una tabla.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Cross/`, sin CAD)**
- RF-1: EL SISTEMA generará un `.TRA` desde un **longitudinal** (`.LON`) con intervalo entre PK, intervalo entre vértices, anchura izquierda y derecha, pendientes a cada lado y puntos singulares: PK = múltiplos del intervalo desde el PK inicial (hasta el final) más, con puntos singulares, los vértices del `.LON`; distancias desde el borde izquierdo cada intervalo, el eje con código `Eje` y desde el eje a la derecha; cota del `.LON` más pendiente × distancia (a la izquierda, hacia arriba para pendiente positiva) [APP §45.1].
- RF-2: EL SISTEMA generará un `.TRA` desde un **eje y una nube de puntos**: PK del intervalo (más el final) y los singulares del eje, un vértice por punto dentro de la franja de regresión y de la anchura (distancia con signo, cota del punto, código `<código>,<número>`), en el orden de tcpMDT, y con las opciones de rango y «Distancias» (PK exactos) [APP §45.2; REF §3.5].
- RF-3 (rasante, peralte de fichero y plataforma designada con casos construidos): EL SISTEMA generará una **sección sencilla** sobre un `.TRA` de terreno: cota del eje fija o de una rasante `.RAS` (con incremento), peralte fijo o de un `.PER`, plataforma de ancho a cada lado o una polilínea designada con un vértice en el eje, y taludes de desmonte y terraplén (> 0); por PK, borde izquierdo (`80`), eje (`0`), borde derecho (`80`) y los taludes que cortan el terreno (`119` terraplén, `139` desmonte) [APP §45.3; REF §3.9].
- RF-4: EL SISTEMA **interpolará cortes** de un `.TRA` en un rango de PK a un intervalo o en PK concretos: cada corte nuevo reúne los vértices de sus dos vecinos con código `Interpolado` y la cota media ponderada por el PK a cada distancia; los cortes existentes se conservan [APP §45.4].
- RF-5: EL SISTEMA convertirá **líneas dibujadas en planta** (por entidades o capas) en cortes: PK de su cruce con el eje, extremos como distancias izquierda y derecha, cotas de la superficie en esos puntos, cortes no normales al eje (más de 1°) con código `Esviado` si se pide y PK redondeado a 0,5 si se pide [REF §3.7].
- RF-6: EL SISTEMA convertirá **perfiles dibujados** a `.TRA`: los de `ITTRADIBUJAR` (por el vínculo de la 034b, aunque se hayan retocado) y los de otro software por capas (terreno, texto del PK, texto de la cota, línea de eje; prefijos `P.K.=` y `Zt=`; cota referida a la intersección con el eje o a un punto fijo del eje; factor vertical) [REF §3.6].
- RF-7: EL SISTEMA ofrecerá las operaciones de la **entrada manual** sobre un `TraDocument`: insertar un vértice en un PK (crea el corte si no existe), sustituir el corte seleccionado, borrar vértices o un corte, y heredar el código del vértice anterior si no se piden códigos [APP §45.5; REF §3.12].
**CAD**
- RF-8: EL SISTEMA ofrecerá `ITTRACONVLON`, `ITTRACONVPUN`, `ITTRACONVSEC`, `ITTRACONVPLANTA`, `ITTRACONVDIB`, `ITTRAINTERPOLAR` e `ITTRAMANUAL` (cuadro con vista previa y una transacción donde toque el dibujo); la entrada manual es una **ventana con una tabla editable** (P.K., distancia, cota, código; Intro añade; modo inserción/sustitución; pedir códigos; borrar).
- RF-9: Panel «Transversales» ampliado con los siete botones, `ITAYUDA` y README, con la nota de lo no hecho.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes; diferencias entre CAD solo en `Platform/`.
- RNF-2: Convertir 5 000 PK de un longitudinal o 20 000 puntos sobre un eje de 2 km en ≤ 2 s.
- RNF-3: Los `.TRA` se escriben como los de tcpMDT en estas funciones: Latin-1, CRLF, `%8.3f`, **sin cabecera** (o con la que pida el flujo), y la salida existente se respalda con `.BAK`.

## Casos límite
`.LON` sin vértices en el rango; anchura 0; pendiente ±100 %; PK fuera del eje o del `.LON`; ningún punto en una franja (corte vacío: no se escribe); puntos sin cota; taludes que no cortan el terreno; terreno con un solo vértice; línea de planta que no cruza el eje; perfil dibujado sin eje o sin texto de PK; interpolar con un solo corte o fuera del rango.

## Fuera de alcance
Modo manual de Perfiles Dibujados, Dibujar y Convertir Cortes (designar puntos uno a uno), Perfiles Esviados completos `.TRE` (037), dibujar (034b), guitarras (035) y cubicación por perfiles (036).

## Criterios de finalización
1. **Oráculos de ficheros (tcpMDT 25, `_pruebas\transversales_034c`):** `lon_a` y `lon_b` (cota ±1 mm, mismos PK, distancias y códigos), `pun_a` (mismos vértices y orden), `sec_a`, `interp_a` (conservando los 7 cortes y con los 5 interpolados) y `manual_a` (línea exacta).
2. **Propiedades:** interpolar un corte en un PK existente no lo cambia; la sección sencilla con peralte 0 es simétrica; un longitudinal de cota constante y pendientes 0 da cortes horizontales; entrada manual: insertar y borrar son inversas.
3. **Sin oráculo** (reglas del manual, ejemplos construidos): planta, perfiles dibujados, rasante y peralte en la sección sencilla, plataforma designada, «Distancias» y pedir códigos.
4. **BricsCAD V25:** sonda `ITPRUEBACONV` (cada conversión sobre los ficheros de Solera y Eje1/Demo1, entrada manual sin ventana) y un cuadro por comando; compila en V25 completa y mínima; AutoCAD sin probar.

## Decisiones (tomadas por Samuel el 24/11/2026)
- **D-1 (alcance):** Longitudinal, Puntos, Sección Sencilla, Planta, Perfiles Dibujados (automático), Interpolar y Entrada Manual; fuera el modo manual de dibujados y Dibujar/Convertir Cortes.
- **D-2 (Paso 0):** observar las de cálculo (hecho; §45).
- **D-3 (entrada manual):** ventana con tabla editable.

## Dudas abiertas
1. **Franja de regresión de Convertir Puntos:** qué mide exactamente (con 5: ¿±2,5 o ±5 del PK?); el nombre sugiere una regresión pero el oráculo da los puntos tal cual. Se deduce de `pun_a` en el plan.
2. **Orden de los PK de Convertir Puntos** (intervalo y luego singulares, el final repetido): ¿se reproduce tal cual o se ordena y se quita el duplicado?
3. **Botón «Distancias…»** de Puntos e Interpolar (lista de PK exactos): sin observar.
4. **Convertir Planta:** de dónde salen las cotas (¿la superficie actual?) y qué anchura tienen los cortes; sin observar.
5. **Perfiles dibujados de otro software:** reglas del manual sin oráculo; ¿se prueban con dibujos construidos de `ITTRADIBUJAR`?
6. **Sección sencilla con rasante y peralte de fichero:** cómo se combinan `.RAS` y `.PER` con el PK de cada corte; sin observar.
7. **Cabecera de los `.TRA` convertidos:** tcpMDT no escribe ninguna; ¿se añade la del eje como en la 034a?
8. **Códigos numéricos `0`, `80`, `119`, `139`:** ¿son los de la tabla de códigos de tcpMDT? Hay que confirmarlo.

## Clarificación (revisión QA de la propia spec, 24/11/2026)
Huecos y contradicciones; **no se resuelven aquí**, se deciden con Samuel al aprobar:
1. **RF-5 y RF-6 sin oráculo:** el 40 % de los requisitos son reglas del manual; ¿se aprueban así, se observan antes (hay que dibujar líneas y matrices en tcpMDT) o se aplazan?
2. **Dudas 1-3:** si no se deduce la franja, se propone una regla propia (puntos con |PK − PK del corte| ≤ franja / 2) declarada como reserva.
3. **RF-3** cubre rasante, peralte y plataforma designada sin observar; se propone implementar cota fija, peralte fijo y plataforma por anchuras con oráculo y dejar los otros con casos construidos.
4. **Nombres de comandos:** `ITTRACONVLON`, `ITTRACONVPUN`, `ITTRACONVSEC`, `ITTRACONVPLANTA`, `ITTRACONVDIB`, `ITTRAINTERPOLAR` e `ITTRAMANUAL` (sin cifras); la spec 034a hablaba de un único `ITTRACONVERTIR`: se prefiere un comando por fuente (cada una tiene su cuadro).
5. **Puntos de MDT frente a puntos de IM-Terra:** tcpMDT no ve los de IM-Terra; IM-Terra sí debería leer los suyos y los `POINT` con cota.
6. **RNF-2** sin medición.
7. **Entrada manual:** una ventana WinForms propia con tabla; la accesibilidad en AutoCAD y BricsCAD es la misma (diálogo modal), pero es la pieza de interfaz más pesada.

## Resolución de los huecos (Samuel, 24/11/2026)
| Hueco | Decisión |
|---|---|
| 1 Planta y perfiles dibujados sin oráculo | **Observarlos antes del plan** (segunda tanda del Paso 0: dibujar líneas en planta y una matriz en tcpMDT y convertir). |
| 2 Franja de regresión | **Deducirla de `pun_a` en el plan**; si ninguna hipótesis encaja, regla propia |PK − PK del corte| ≤ franja/2 declarada como reserva. |
| 3 Orden de los PK de Convertir Puntos | **Igual que tcpMDT** (los del intervalo, luego los singulares sin ordenar y el final repetido); el resto de comandos de IM-Terra deben tolerar PK desordenados al leerlos. |
| 4 Sección sencilla con rasante, peralte de fichero y plataforma designada | **Se implementan con casos construidos** (cota fija, peralte fijo y anchuras con oráculo `sec_a`). |
| 5 Comandos | **Un comando por fuente** (los siete del RF-8). |
| 6 Cabecera | **Sin cabecera**, como tcpMDT. |
| 7 Códigos 0, 80, 119 y 139 | **Fijos**, comprobando su significado en la tabla de códigos de tcpMDT durante la observación. |
Estado de las dudas abiertas 1, 2, 7 y 8: 1 y 7 resueltas (comandos y cabecera); 2 y 3 a deducir o declarar en el plan; 4, 5 y 8 en la segunda tanda del Paso 0.

## Segunda tanda del Paso 0 (24/11/2026)
- **Convertir Planta observado** (`planta_a.TRA`, `Funciones_probadas.md` §45.7): usa la **superficie activa** y la **polilínea de eje del dibujo**; cada línea da un corte con los vértices de la triangulación que corta (código `MDT`, distancia a lo largo de la línea), PK redondeado a 0,5; el «esviado» no añade código. **RF-5** se ajusta a eso: núcleo = generador de la 034a sobre una línea cualquiera con PK redondeado.
- **Códigos confirmados** (`CodSec.dat`): 10-80 explanada, 101-119 terraplén, 120-139 desmonte; 0 = eje (resuelve la duda 8).
- **Convertir Perfiles Dibujados no se pudo observar** (la matriz no se dibujó en la sesión): RF-6 queda con las reglas del manual y casos construidos (duda 5), declarado como reserva.
