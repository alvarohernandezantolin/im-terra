# Spec interna 037 — Transversales esviados (`.TRE`) y editor de perfiles por P.K.

**Estado:** Hecha con reservas (25/11/2026) · **Fase:** E2 · **Depende de:** 034a (`CrossGenerate`, `CrossSampler`, `TraDocument`), 034b (`CrossDrawer`, `CrossLink`), 034c (`CrossManual`, listado), 020 (`TraFile`, `EjeFile`), 016 (listados) · **Estimación:** 037a M (4-6 días), 037b L (6-9 días)

## Contexto y objetivo
La 034 cubre los transversales **normales** al eje (`.TRA`). tcpMDT tiene además los **esviados**: cortes que no son perpendiculares al eje, cada uno con su esviaje, guardados en un `.TRE`; y una aplicación externa, **«Editor de transversales»** (Revisar Perfiles), para recorrer los cortes por P.K., ver los vecinos y editar los vértices con la tabla o con el ratón. Esta spec cubre las dos cosas, en dos partes que comparten el fichero de especificación:
- **037a — esviados:** obtener, leer, escribir, listar y dibujar `.TRE`, y la lista de PK esviados `.TED`.
- **037b — editor:** una ventana propia de IM-Terra equivalente al editor de tcpMDT, sobre un `.TRA`.

## Lo observado y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§48** (Paso 0 de esta spec; oráculos en `_pruebas\transversales_037\`) y `03_Modulos\Perfiles_transversales.md` §3.2, §3.26, §3.32, §3.33.
- **[APP §48.1] `.TRE`:** ASCII CRLF **sin cabecera `*ruta`**; por corte una línea `n,esviaje` (`20,20.000`) y `n` vértices como los del `.TRA`. Oráculo A: seis cortes (PK 10, 20, 30 con esviaje 20 y PK 40, 45, 50 con −30, longitud 30/30, Cortar); oráculo B: esviajes 0, 60 y 100 con Repetir (con 0 el corte es idéntico al de `Solera.TRA`).
- **[APP §48.1] Distancias sobre la línea esviada** (PK 10: −4,497 a +5,963 frente a −4,109 a +5,814 en el normal), cota del eje sin cambio. El cuadro pide grupos «Pk Inicial, Pk Final, Intervalo, Esviaje» (Pk Inicial = Pk Final da «Pks incorrectos»), longitud izquierda y derecha y Extremos Cortar/Repetir/Interpolar; no escribe `.tgn`.
- **[APP §48.1] `.TED`** (Leer/Grabar): CSV `PkInicial,PkFinal,Intervalo,Esviaje` (`10.000,11.000,1,0.000`).
- **[APP §48.2] Dibujar** un `.TRE` abre el cuadro del dibujo esviado (el de normales más la casilla «Esviaje»: texto `Esv=20.0` en `PERTRAN-TEXTO`); **listar** da la tabla P.K./Esviaje.
- **[APP §48.3] Editor:** barra (abrir, guardar, rejilla, marcas lineales, fondo, capas, grosor, factor vertical, cortes anteriores y posteriores), edición (deshacer/rehacer, dibujar polilínea, insertar, eliminar vértice, rango, ventana, fusionar y fusión rápida de polilíneas, medir, medir XY, borrar entidades, referencias a entidades, zoom), panel de vértices Distancia/Cota/Código con papelera y «+», lista de PK, barra de navegación, ajustes (tema, color, idioma; colores de cursor y selección; zoom automático, solo PK comunes, dibujo único). Guarda un `.TRA` con otro formato (6 decimales), numéricamente idéntico salvo lo editado.
- **[REF §3.33] Manual:** hasta 3 cortes previos y 3 posteriores en rojo/amarillo/verde (atrás) y azul/magenta/blanco (adelante), el actual en cian; en terreno no se admiten dos cotas a la misma distancia; mover un vértice mantiene su distancia entre la del anterior y la del posterior; «Eliminar PK» pide confirmación y no se deshace.
- **[CÓDIGO] Ya existe:** `TraDocument/TraProfile/TraPoint`, `CrossGenerate.Profile`, `CrossSampler`, `CrossEdit`, `CrossManual` (insertar, sustituir, borrar vértice o corte), `CrossListing`, `CrossDrawer` + `CrossDrawOptions`, `ListingForm`, `ManualEntryForm`.

## Usuarios
Ingenieros de viales y minas que necesitan cortes no normales al eje (cruces, estructuras, taludes oblicuos) y que revisan o corrigen visualmente los perfiles de un `.TRA`.

## Historias
- H1: Quiero **obtener perfiles esviados** de una superficie y un eje con un esviaje por grupo de PK, y guardar o cargar la lista de PK.
- H2: Quiero **listar y dibujar** un `.TRE` como hago con un `.TRA`, con el esviaje rotulado si lo pido.
- H3: Quiero **recorrer los perfiles** de un `.TRA` por P.K. viendo los vecinos y **corregir** vértices en una tabla.
- H4: Quiero **corregir con el ratón**: mover, insertar y borrar vértices, dibujar un corte nuevo y medir.

## Requisitos funcionales
### 037a — Esviados (núcleo en `IMTerra.Core/Cross/`, sin CAD)
- RF-1: EL SISTEMA leerá y escribirá un `.TRE` (línea `n,esviaje` por corte y vértices en el formato del `.TRA`, Latin-1, CRLF, sin cabecera) y la lectura de un fichero de tcpMDT seguida de la escritura lo dejará idéntico byte a byte [APP §48.1].
- RF-2: EL SISTEMA leerá y escribirá la lista de PK esviados `.TED` (`PkInicial,PkFinal,Intervalo,Esviaje`) y la expandirá a la lista de cortes (PK inicial + n × intervalo y el PK final, con el esviaje del grupo) [APP §48.1].
- RF-3: CUANDO se pidan cortes esviados sobre un eje y una superficie, EL SISTEMA generará cada corte sobre la recta que pasa por el eje en ese PK girada el esviaje (grados centesimales entre −100 y +100) respecto de la normal, con distancias medidas sobre esa recta, longitud izquierda y derecha y Extremos Cortar/Repetir/Interpolar, y reproducirá los oráculos A y B vértice a vértice con tolerancia ≤ 1,5 mm [APP §48.1].
- RF-4: CUANDO el esviaje sea 0, EL SISTEMA producirá exactamente el corte de `CrossGenerate.Profile` (el normal) [APP §48.1, oráculo B].
- RF-5: EL SISTEMA rechazará con el mensaje de tcpMDT un grupo con PK final menor o igual que el inicial («Pks incorrectos»), con intervalo no positivo («Intervalo incorrecto»), con esviaje fuera de −100 a +100 («Esviaje incorrecto») o con un PK repetido con el mismo esviaje («Existen pks con esviaje duplicado»), y avisará si no hay ningún corte («No ha introducido cortes a procesar») [MSG transver.msg 5,65-5,68; APP §48.1].
- RF-6: EL SISTEMA producirá el listado P.K./Esviaje de un `.TRE` (`ListingTable`, ventana, texto, CSV y tabla) con tres decimales [APP §48.2].
- RF-7: EL SISTEMA dibujará un `.TRE` en matriz con las mismas reglas que un `.TRA` (034b) y, si se pide «Esviaje», rotulará `Esv=` con los mismos decimales que `Zt=` (3 por defecto) en la capa de textos junto al corte; el dibujo de los oráculos tendrá las mismas entidades por capa que `dib_esv_a` y `dib_esv_b` [APP §48.2].
### 037a — CAD
- RF-8: EL SISTEMA ofrecerá `ITTRAESVIADOS`: cuadro con superficie, fichero de salida, tabla de grupos (Insertar, Editar, Borrar, Leer, Grabar `.TED`), longitud izquierda y derecha y Extremos, con vista previa, y escribirá el `.TRE` (respaldo `.BAK` si existe).
- RF-9: *(Retirado por la decisión D-4: «Designar <» pasa a una fase posterior; se conserva el número para no renumerar.)*
- RF-10: LOS comandos `ITTRALISTAR` e `ITTRADIBUJAR` aceptarán un `.TRE` (extensión del fichero) y usarán RF-6 y RF-7; `ITTRADIBUJAR` añadirá la casilla «Esviaje».
- RF-11: Panel «Transversales» con el botón nuevo, `ITAYUDA`, README, vista previa del cuadro y sonda `ITPRUEBAESV`.
### 037b — Editor (núcleo en `IMTerra.Core/Cross/` sin CAD; ventana en `src/IMTerra/UI/`)
- RF-12: EL SISTEMA tendrá un **modelo de edición** sin CAD sobre un `TraDocument`: P.K. actual, vértice(s) seleccionado(s), y operaciones mover (distancia y cota), cambiar cota o código, insertar, eliminar uno, un rango o los de una ventana, **dibujar** un corte nuevo a partir de una lista de puntos, eliminar el PK, fusionar polilíneas y deshacer/rehacer por PK, con las reglas del manual: sin dos cotas a la misma distancia, un vértice movido se queda entre sus vecinos y el vértice del eje se conserva [REF §3.33].
- RF-13: EL SISTEMA ofrecerá `ITTRAREVISAR`: ventana con la **lista de PK** del fichero (clic para ir), barra de navegación (primero, anterior, caja del PK, deslizador, siguiente, último, flechas del teclado), **tabla** Distancia/Cota/Código editable con «+» y papelera por vértice, pie con elementos, PK y cota del eje, **visor** del corte con rejilla, marcas lineales, factor vertical, zoom (más, menos, ventana, extensión, automático) y rótulo del PK, y **previsualización** de 0 a 3 cortes anteriores y posteriores en los colores del manual (el actual en cian) [APP §48.3; REF §3.33].
- RF-14: EL SISTEMA permitirá la **edición con el ratón** sobre el visor: arrastrar un vértice, insertar uno sobre la línea, eliminar uno, un rango o los de una ventana, dibujar una polilínea (corte nuevo), fusionar polilíneas, con referencia a los vértices y puntos medios como imán, deshacer y rehacer, y **medir** distancia, pendiente y diferencia XY entre dos puntos [APP §48.3].
- RF-15: EL SISTEMA guardará el `.TRA` editado con el formato estándar de IM-Terra (columnas fijas, 3 decimales, cabecera conservada) y respaldo `.BAK`; sin ediciones, guardar deja el fichero idéntico; con una edición, solo cambia ese vértice [APP §48.3; decisión D-3].
- RF-16: EL SISTEMA recordará en la configuración los **ajustes del editor** (zoom automático, solo PK comunes, dibujo único, colores del cursor y de la selección, escala de las marcas, cortes previos y posteriores) y `ITTRALISTAR` ofrecerá «Visualizar…» para abrir el corte seleccionado en el editor [REF §3.32; APP §48.3].
- RF-17: Panel «Transversales», `ITAYUDA`, README, vista previa de los ajustes y sonda `ITPRUEBAREVISAR` (operaciones del modelo de edición sin ventana).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes; diferencias entre CAD solo en `Platform/`; la ventana usa solo WinForms y GDI+ (sin dependencias nuevas).
- RNF-2: Generar 500 cortes esviados de un eje de 2 km en ≤ 3 s; abrir un `.TRA` de 2 000 cortes en el editor y cambiar de PK en ≤ 100 ms.
- RNF-3: Los `.TRE` se escriben como los de tcpMDT (Latin-1, CRLF, `%8.3f`, sin cabecera); la salida existente se respalda con `.BAK`.
- RNF-4: El editor funciona igual en AutoCAD y BricsCAD (ventana modal, sin tocar el dibujo).

## Casos límite
Esviaje ±100 (corte paralelo al eje: sin cruces útiles; tcpMDT escribe 28 vértices, se reproduce o se declara); superficie que no cubre el corte (corte sin vértices: no se escribe); PK fuera del eje; eje con clotoides y curvas; `.TRE` vacío o con un `n` que no coincide con las líneas; `.TRA` de un solo corte; corte de un solo vértice; arrastrar un vértice más allá de sus vecinos; deshacer tras borrar el PK; fichero de solo lectura; 10 000 vértices en un corte.

## Fuera de alcance
«Designar <» de Obtener Perfiles Esviados (D-4), perfiles esviados con segmento (`.SEG`, «Dibujar Perfiles Esviados», dimensión variable de la celda), cubicación por perfiles de `.TRE`, ficheros `.TRI` (túnel) y `.TRS` (puntos de transversal) y la extracción de perfiles desde puntos, exportar a DXF y JPG+JPW, carga de varios `.TRA` a la vez con control de capas y «Dibujar en Fases», temas e idiomas del editor, actualización automática de un `.TRE` al cambiar el eje o la superficie (no hay `.tgn` en tcpMDT).

## Criterios de finalización
1. **Oráculos de ficheros (tcpMDT 25, `_pruebas\transversales_037`):** `esv_a_cortar.TRE` y `esv_b_repetir.TRE` (mismos cortes, vértices ±1,5 mm, códigos y orden; lectura + escritura idéntica byte a byte), `pks_b.TED`, el listado de seis filas, `dib_esv_a/b.csv` (entidades por capa y vértices de las polilíneas ±1,5 mm) y `editor_a.TRA` (la edición de un vértice con el modelo reproduce los números del editor).
2. **Propiedades:** esviaje 0 = corte normal; el corte esviado pasa por el eje con la cota del eje; esviajes +e y −e dan cortes simétricos respecto de la normal en un terreno plano; deshacer tras cualquier operación devuelve el documento; guardar sin editar no cambia nada; el modelo nunca deja dos cotas a la misma distancia.
3. **Sin oráculo** (reglas del manual, casos construidos): previsualización de 3 cortes, medidas, fusión de polilíneas, arrastre con imán.
4. **BricsCAD V25:** sondas `ITPRUEBAESV` (obtener, listar y dibujar los `.TRE` de Solera) e `ITPRUEBAREVISAR` (modelo de edición) y un recorrido manual de la ventana del editor; compila en V25 completa y mínima; AutoCAD sin probar.

## Decisiones (tomadas por Samuel el 25/11/2026)
- **D-1 (alcance):** dos partes en una spec: 037a esviados y 037b editor; la 037a primero.
- **D-2 (editor):** ventana propia con visor, tabla **y edición con el ratón** (insertar, mover, eliminar, rango, ventana, dibujar, fusionar, medir).
- **D-3 (guardado):** el editor guarda en el formato estándar de IM-Terra/tcpMDT (columnas fijas, 3 decimales), no en el de 6 decimales del Cross Sections Editor.

- **D-4 (Designar):** «Designar <» (trazos en planta → PK y esviaje) queda **fuera de la 037**, para una fase posterior que reutilice Convertir Planta (034c). RF-9 retirado.
- **D-5 (ratón):** la edición con el ratón (RF-14) se hace como **mejor esfuerzo**: mover, insertar, eliminar, rango y ventana con las reglas del manual; fusionar, dibujar polilínea e imanes con una regla razonable propia; todo se declara como **reserva** en la validación (sin oráculo de tcpMDT).
- **D-6 (ventana):** el editor es una **ventana modal** (como los demás cuadros de IM-Terra).
- **D-7 (configuración):** se aprueba una **sección nueva en `config.xml`** para los ajustes del editor (RF-16); solo se añaden campos y se conserva la lectura de configuraciones antiguas.
- **D-8 (nombres):** `ITTRAESVIADOS` e `ITTRAREVISAR`.

## Dudas abiertas
1. **Signo del esviaje:** si el esviaje positivo gira el corte hacia el PK creciente o hacia el decreciente; se deduce del oráculo A en el plan (dos candidatos, una sola reproduce los vértices).
2. **Esviaje ±100:** qué hace tcpMDT con un corte paralelo al eje (escribió 28 vértices con 100); se estudia con `esv_b_repetir.TRE` y, si no se reproduce, se declara.
3. **Relación entre la longitud del perfil y el esviaje:** si la longitud izquierda y derecha se miden sobre la línea esviada (lo que dicen las distancias del oráculo A) o se proyectan.
4. **Designar < (RF-9):** cómo se obtiene el esviaje de cada trazo y la regla de redondeo del PK; en tcpMDT se vio para «Convertir Planta» (PK redondeado a 0,5, §45) pero no aquí.
5. **Fusionar polilíneas y fusión rápida** del editor: qué unen exactamente y con qué regla (en el editor de longitudinales «fusionar» une dos polilíneas de entidades); sin observar.
6. **Dibujar polilínea del editor:** si crea un corte nuevo en un PK pedido o sustituye el actual; sin observar.
7. **Dibujo esviado:** la dimensión de la celda es «variable según el esviaje» (manual §3.26) y el volcado con valores por defecto muestra la misma celda que en los normales; sin deducir.
8. **Redondeo del esviaje en el rótulo** (`Esv=20.0`, una cifra) frente a `Esv=%0.3lf` del mensaje.

## Clarificación (revisión QA de la propia spec, 25/11/2026)
Huecos y contradicciones; **no se resuelven aquí**, se deciden con Samuel al aprobar:
1. **Tamaño de la 037b:** la edición con el ratón (RF-14) es la parte más grande y menos observada; solo hay oráculo de la tabla y del guardado. Se propone dejar el comportamiento fino (imanes, fusiones, dibujar) como «mejor esfuerzo» con casos construidos y declararlo como reserva.
2. **RF-9 (Designar)** está en la 037a sin oráculo; se podría pasar a la 037b o dejar para una segunda fase.
3. **RF-7** (dibujo): la «dimensión variable» queda fuera; si se quiere reproducir, hace falta observar un `.TRE` con esviajes muy distintos.
4. **RF-12** mezcla modelo y reglas del manual de longitudinales; conviene confirmar en la ventana de tcpMDT la regla de «un vértice movido se queda entre sus vecinos» (Paso 0 corto) antes de fijarla.
5. **RF-16** (ajustes y «Visualizar…») toca la configuración (`config.xml`): cambio de formato de configuración, a aprobar.
6. **Ventana modal:** se supone que el editor bloquea el CAD mientras está abierto; el de tcpMDT es otra aplicación (no modal). Confirmar si se prefiere no modal (más complejo en AutoCAD).
7. **RNF-2** sin medición hasta la implementación.
8. **Nombres:** `ITTRAESVIADOS` e `ITTRAREVISAR`; confirmar.
