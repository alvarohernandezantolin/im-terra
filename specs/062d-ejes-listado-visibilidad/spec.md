# Spec 062d — Ejes ▸ Utilidades ▸ Listado de Visibilidad

**Estado:** Hecha con reservas (10/12/2026; ver `validacion.md`) · aprobada (10/12/2026, «Sí, apruebo»; D-4 a D-9 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:** 032a (segmento `.ITSEG`), 020 (`.EJE`, `.RAS`, `.TRA`, `.PER`, `.SOB`), 007 (sección tipo y `SectionSolver.Platform`), 009 (ventana de listados), 062c (reparto D-1), 045 (menú) · **Estimación:** 3-4 días

## Contexto y objetivo
Es la última entrada pendiente del submenú *Ejes* (`MdtMenuData`: «Listado de Visibilidad... (pendiente)», macro `ejes_lisvis`). La 062c la separó (D-1) para deducir antes la distancia disponible de tcpMDT, y ya está deducida (`Funciones_probadas.md` §80.1 y §81).

## Usuarios
Proyectistas de carreteras que comprueban, por PK, si la visibilidad disponible alcanza la distancia de parada de la norma 3.1-IC.

## Historias
- **H1:** sobre el segmento de un vial, obtengo por PK la distancia de parada necesaria y la disponible, en el sentido directo o en el inverso.
- **H2:** veo dónde falta visibilidad, qué la tapa y a qué velocidad equivale la distancia disponible.

## Lo observado (§80.1 y §81)
- **Entrada:** un segmento y el cuadro «Estudio de Visibilidad»:
  - PK inicial y final, intervalo (5);
  - sentido directo o inverso;
  - velocidad de proyecto u operación;
  - altura de vista 1,10, altura del obstáculo 0,50, desplazamiento del conductor 1,50;
  - *Barreras visuales*.
- **Salida:** pestañas *General*, *D.Parada* (PK, Radio, Inclinación %, Kv, Fl, Velocidad, Dist.Parada) y *Visibilidad* (PK, D.Disponible, D.Necesaria, Obstáculo, Despeje, Velocidad).
- **Distancia de parada:** `Dp = V·2/3,6 + V²/(254·(fl + i))`, exacta en 279 filas. El fl de cada velocidad sale de `ES-Visibilidad.dat` (norma 3.1-IC, 3.2.1): 0,432 · 0,411 · 0,390 · 0,369 · 0,348 · 0,334 · 0,320 · 0,306 · 0,291 · 0,277 · 0,263 · 0,263, de 40 a 150 km/h.
- **Distancia disponible** (§81, deducida con tres viales de prueba):
  - **Observador:** desplazado a la derecha del eje, también en inverso (mínimo 0,5); ojo a 1,10 sobre la rasante.
  - **Objetivo:** mismo desplazamiento, a 0,50 sobre la rasante.
  - **Qué se prueba:** solo los PK de las secciones del segmento, en el sentido de marcha, menos la del final del eje. La visual se comprueba en las secciones intermedias contra el perfil, que es el terreno del `.TRA` o la calzada, lo que esté más alto (el desmonte no cuenta).
  - **Resultado:**
    - la distancia al último objetivo visible;
    - vacía si se ve hasta el final;
    - *Obstáculo* y *Despeje* (desplazamiento del vértice que tapa) solo si la disponible es menor que la necesaria;
    - *Velocidad*: la de proyecto, o la V con `Dp(V) = D.Disponible` usando el fl de la velocidad de proyecto.
- **Fallos de tcpMDT:**
  - cambiar las alturas o marcar *Barreras visuales* da «Imposible abrir fichero 'Generica.dat'»;
  - la velocidad de operación da lo mismo que la de proyecto.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, distancia de parada:**
  - `Dp(V, i)` con t = 2 s, y fl de la tabla por velocidad, con interpolación lineal entre velocidades. [§80.1; `ES-Visibilidad.dat`; 3.1-IC 3.2.1]
  - `V(Dp, i)` inversa, con el fl de la velocidad de proyecto. [§80.1]
  - En inverso, la inclinación cambia de signo.
- **RF-2, tabla de parada por PK:** del PK inicial al final, de intervalo en intervalo, con:
  - radio en planta y su signo;
  - inclinación de la rasante (%) y Kv del acuerdo;
  - fl, velocidad y distancia de parada.

  Mismas columnas que *D.Parada*. [§80.1, oráculos `v01`/`v03`/`v06_dparada`]
- **RF-3, modelo de visibilidad del segmento:** en cada sección del segmento (los PK de sus transversales), un perfil de obstrucción que es la envolvente superior de:
  - el terreno del `.TRA`;
  - la plataforma de la sección tipo, con su ancho y sobreancho, a la cota de la rasante en todo el ancho.

  [§81: el desmonte no cuenta; tcpMDT no tiene en cuenta el bombeo, corregido en la implementación, plan P-2]
- **RF-4, distancia disponible:** la regla de §81 completa: observador, objetivo, secciones probadas e intermedias, última sección excluida, fila vacía, obstáculo, despeje y velocidad equivalente. Desplazamiento efectivo = máx(pedido, 0,5). [§81]
- **RF-5, resultado:** tres tablas (*General*, *D.Parada*, *Visibilidad*), con los nombres, columnas y decimales de tcpMDT. [§80.1]

### CAD (`src/IMTerra`)
- **RF-6, orden `ITEJEVISIBILIDAD`:**
  - pide el segmento `.ITSEG` con el selector de ficheros (D-2);
  - abre el cuadro «Estudio de Visibilidad» con los campos de tcpMDT, salvo *Barreras visuales* (D-3), y vista previa de la regla (observador, objetivo y alturas);
  - recuerda los valores en `config.xml`;
  - avisa si el segmento no tiene rasante, transversales o sección.
- **RF-7, ventana de resultado:** la ventana de listados con las tres tablas en pestañas, con Copiar, CSV y tabla en el dibujo como la 009.
- **RF-8, menú, cinta y ayuda:**
  - *Ejes ▸ Utilidades ▸ Listado de Visibilidad…* → `ITEJEVISIBILIDAD` (sin «(pendiente)»);
  - un botón en «Utilidades de ejes»;
  - `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** pruebas en `CoreTests` con los oráculos de `_pruebas\visib_062d\` (`w01`…`w06`) y `_pruebas\ejes_062c\` (`v01`…`v06`):
  - los viales V1-V3 se montan en la prueba desde sus ficheros de texto, con una sección tipo como la de tcpMDT (calzada de 3,5 m y arcén de 2,5 m por lado, bombeo 2 %).
- **RNF-2:** ningún fichero de tcpMDT en el repo: ni `ES-Visibilidad.dat` ni los `.SEG`. La tabla de fl va en el código, con su fuente. AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- Segmento sin rasante, sin transversales o sin sección: aviso y no se calcula. tcpMDT da «No se encuentran asignaciones».
- PK inicial mayor que el final, intervalo 0 o negativo: aviso.
- Rango fuera del eje: se recorta al eje.
- Objetivo tapado desde la primera sección: D.Disponible 0. Visual que se sale del perfil de una sección: no tapa.
- Velocidad fuera de 40-150 km/h: se usa el fl del extremo, con aviso.
- Pendiente que anula `fl + i`: la fila lo dice en lugar de dar un número.

## Fuera de alcance
- *Barreras visuales* y distancia de adelantamiento (D-3).
- Normativas de otros países (las tablas `br`, `co`, `generic`).
- Leer segmentos `.SEG` de tcpMDT.
- Visibilidad en planta sobre el MDT (`TerrainMaps/Viewshed`, 023): es otra orden.

## Decisiones (tomadas el 10/12/2026)
- **D-1, enfoque:** Paso 0 bis corto y cálculo propio que siga la regla deducida, contrastado con los viales de prueba.
- **D-2, entrada:** segmento `.ITSEG`.
- **D-3, alcance:** parada y visibilidad; sin adelantamiento ni barreras.

## Decisiones aprobadas con la spec (10/12/2026)
- **D-4, perfil de obstrucción:** como tcpMDT, envolvente de terreno y plataforma, sin el desmonte. Es conservador: en desmonte tapa el terreno original. *Alternativa:* el terreno final, con el desmonte excavado, que es más real pero se aparta de tcpMDT.
- **D-5, desplazamiento mínimo de 0,5:** como tcpMDT (con 0 calcula como con 0,5). *Alternativa:* usar el valor pedido tal cual.
- **D-6, columna *Obstáculo*:** tcpMDT siempre escribe «Eje». Propuesta: escribir qué tapa, «Terreno» o «Calzada», y declararlo como diferencia. *Alternativa:* «Eje», como tcpMDT.
- **D-7, velocidad de operación:** se deja la opción y, como en tcpMDT, da lo mismo que la de proyecto mientras el segmento no tenga velocidades de operación. Se declara.
- **D-8, nombre:** `ITEJEVISIBILIDAD`.
- **D-9, ventana:** ampliar la ventana de listados (009) para varias tablas en pestañas, como el visor de tcpMDT. *Alternativa:* tres ventanas seguidas, como la 062b.

## Dudas abiertas (se resuelven en el plan)
- **P-1:** en V2 directo, inverso y con desplazamiento 1 quedan 2-3 filas de 141 distintas, todas con visuales rasantes (0,1 m de holgura). Se declaran como tolerancia del oráculo, salvo que el plan encuentre la causa.
- **P-2:** el peralte y el sobreancho no se observaron en tcpMDT (V1-V3 no los tienen). Se aplican como en la 007 y se declara.
- **P-3:** el despeje se definió con una sola pared (V2: −8,000). La regla exacta («primer vértice del perfil por encima de la visual», del lado de la obstrucción) se fija en el plan.

## Criterios de finalización
1. *D.Parada* coincide con tcpMDT a 0,001 m en `v01`, `v03` y `v06` (Solera y Ejemplo14) y en `w01` (V1).
2. *Visibilidad* coincide fila a fila con `w01` (V1), `w06` (V3) y `w04` (V2, desplazamiento 0). En `w02`, `w03` y `w05` (V2), como mucho 3 filas distintas por listado, explicadas.
3. Sonda `ITPRUEBA062D` en BricsCAD V25 en verde y pasada en pantalla de `ITEJEVISIBILIDAD`.
4. Menú, cinta y ayuda al día. `CoreTests` sin fallos nuevos.
