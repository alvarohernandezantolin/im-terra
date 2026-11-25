# Validación de la spec 010

# Validación — Spec 010: Dibujo a partir de códigos de punto (líneas, cierres, arcos y símbolos)

**Fecha:** 21/11/2026 · **Spec:** [`spec.md`](spec.md) · **Plan:** [`plan.md`](plan.md) · **Tareas:** [`tasks.md`](tasks.md) (28/28) · **Rama:** `desarrollo_samuel` (commits `4418bef` a `f44c9aa`, más `6388615` de T0.3; sin push ni PR)

**Veredicto: cumplida con reservas** (abajo). IM-Terra dibuja con los códigos de los puntos y la BDC de tcpMDT las mismas polilíneas y bloques que tcpMDT 25: `Demo1.pun` coincide **vértice a vértice** (6 polilíneas y 4 bloques), y en BricsCAD V25 los ficheros de prueba dan entidades **idénticas salvo el arco de cuerda horizontal**, que tcpMDT no dibuja (probable defecto) e IM-Terra sí. Falta AutoCAD (no compilable aquí), V26, los tipos de fila `2`/`3`/área y el comportamiento de los conjuntos alfanuméricos sin sufijos.

## 1. Pruebas ejecutadas
| Qué | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25` e `ITCP_SIN_RED`) | **155 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5): **+15 pruebas nuevas de «Códigos»** y las 140 anteriores sin cambios; `Arquitectura` (el núcleo no referencia ningún CAD) en OK |
| Compilación | Núcleo net46 y net8.0, `CoreTests` y proyecto de BricsCAD V25 (etapas **completa y mínima**): 0 errores y 0 avisos (queda un aviso antiguo de `SurfaceEditTests`, ajeno a esta spec). **Proyecto de AutoCAD: no compilable aquí** |
| `Demo1.pun` + `MDT.BDC` frente a tcpMDT | **6 polilíneas y 4 bloques idénticos vértice a vértice** (capa, tipo `LWPOLYLINE` con elevación o 3D, vértices, bloque, punto y escala) y los 7 códigos sin definición |
| Reglas con sufijos, sin sufijos, rango, escala | `codigos_prueba.pun` reproduce los volcados de tcpMDT (`salida_3`, `salida_2`, `salida_11`): líneas por código, cierre, elevación/3D, prefijos, bloques a escala 1000 y 500 |
| Arcos | Curvaturas de 30° a 270° (0,0655 a 0,6682), cierre `CP` (0,4142), `CC` fuera del medio (0,2679 y 0,5773) y arcos horarios (−0,4142, −0,4078, −0,357): `arcos_prueba`, `arcos2`, `arcos3` y `huecos` de tcpMDT, tolerancia 3·10⁻⁴ |
| En BricsCAD V25.2 con la DLL final (puntos importados con `ITPUNIMP`) | `codigos_prueba.pun`: **19 entidades idénticas** salvo el arco de `EXP`; `arcos3_prueba.pun`: **6 de 6**; `huecos_prueba.pun`: **9 de 9** salvo el arco de `LBI`; casilla «Dibujar por códigos» y botón «Códigos» operativos |
| Repetición y «Borrar capas» (en vivo) | 20 entidades borradas (13 líneas, 6 bloques y una polilínea manual) y 19 creadas, **sin duplicados**; una `LINE` y un `CIRCLE` manuales y los 63 puntos intactos |
| Opciones (en vivo) | Rango 40–135 con escala 500 (bloques a 0,5 y 5) y sin sufijos (16 entidades) = tcpMDT |
| Casos límite (en vivo) | BDC de Brasil (ANSI, 10 columnas), BDC inexistente (se usa la de tcpMDT), BDC vacía, rango invertido y no numérico, escala 0, código inexistente, sufijos vacíos, capas bloqueadas, tipo de línea y bloque inexistentes: sin excepciones y con avisos |
| Rendimiento | `CoreTests`: 50.000 puntos → plan en 104 ms; BricsCAD: 31.500 puntos (3.000 líneas con arcos y 1.500 bloques) → plan y dibujo en **143 ms** |
| Configuración | `CodeOptions` en `config.xml` (ida y vuelta, sin la sección, sección parcial, ruta con acentos) con una sonda externa sobre la DLL de BricsCAD: todo OK |

## 2. Requisitos
| RF | Cobertura | Evidencia |
|---|---|---|
| RF-1 BDC en formato de tcpMDT | ✔ | `BdcFile`; `TestBdcFormat` y `TestBdcFiles` con las seis BDC reales (13, 12 y 10 columnas; UTF-8 y Windows-1252) |
| RF-2 ruta, tcpMDT y BDC de ejemplo | ✔ (◐ ejemplo) | `BdcLocator`; `TestBdcLocator`; en vivo se usó la BDC de tcpMDT y se probó la ruta inexistente; **la creación de la BDC de ejemplo solo se probó en `CoreTests`** |
| RF-3 opciones y puntos de entrada | ✔ | Diálogo con vista previa (captura `010_imterra_opciones_codigos.jpg`), `ITPUNCOD`, casilla de `ITPUNIMP`; valores por defecto de tcpMDT |
| RF-4 coincidencia de códigos | ✔ (◐ exacta/comodín) | `CodeMatcher`; `TestCodeMatcher`; la prioridad exacta antes que comodín **no se pudo medir en tcpMDT** (decisión propia) |
| RF-5 orden numérico | ✔ (◐ alfanuméricos) | `PointSelector`; los conjuntos alfanuméricos sin sufijos no están claros en tcpMDT |
| RF-6 inicio y fin | ✔ | `LineBuilder`; 13 líneas de `codigos_prueba.pun` = tcpMDT; en vivo |
| RF-7 cierre | ✔ | `CT` cerrada con elevación 5; con menos de 3 vértices queda abierta (decisión propia) |
| RF-8 sin sufijos y prefijos | ✔ | 10 líneas de `salida_2`; en vivo 16 entidades idénticas |
| RF-9 tipo de entidad y propiedades | ✔ | `LWPOLYLINE`/3D, capa y color de la BDC, tipo de línea con aviso; en vivo |
| RF-10 arcos | ✔ (◐ cuerda horizontal) | `ArcBuilder`; oráculos `arcos2`, `arcos3`, `huecos`; **IM-Terra dibuja el arco de cuerda horizontal que tcpMDT no dibuja** |
| RF-11 bloques | ✔ | Escala = factor × escala/1000; `.dwg` de la carpeta configurada o de `Bloques` de tcpMDT (`BlockLocator`); aviso si falta; en vivo |
| RF-12 informe | ✔ | Códigos sin definición, tipos no admitidos, descartadas, totales: `TestCodePlan`; el texto en la línea de comandos **no se capturó en pantalla** |
| RF-13 borrar capas | ✔ | Polilíneas e inserciones (también manuales), no `LINE`/`CIRCLE`/puntos; en vivo |
| RF-14 configuración y vista previa | ✔ | `CodeOptions` + `PreviewsCodes` (captura); sonda sobre `config.xml` |
| RF-15 comando, cinta, menú y ayuda | ✔ | `ITPUNCOD`, botón «Códigos» (captura `010_imterra_cinta_codigos.jpg`), `CommandTable` (41 botones, menú por la misma tabla), `ITAYUDA`, README |
| RF-16 decenas de miles de puntos | ✔ | 50.000 puntos en 104 ms (plan) y 31.500 en 143 ms (BricsCAD) |

## 3. Criterios de finalización
1. **Demo1:** ✔ idéntico a tcpMDT, vértice a vértice (`TestCodeDemo1`).
2. **Reglas con sufijos:** ✔ `salida_1`/`salida_3`, `salida_2` y `salida_11` reproducidas; el arco de `EXP` difiere por la cuerda horizontal (conocido).
3. **Arcos:** ✔ bulges de `salida_7` y `salida_8` (y `salida_6`, `salida_13`) con tolerancia 3·10⁻⁴; los casos de cuerda horizontal se documentan como diferencia.
4. **BDC:** ✔ las seis de la instalación se leen sin avisos.
5. **Informe:** ✔ `XXX` (sin definición) y `ARBOL2`/`ARBOL3` (sin soporte) en `TestCodePlan`.
6. `CoreTests`, compilación de BricsCAD y prueba en vivo: ✔; AutoCAD: sin compilar aquí.

## 4. Reservas y lo que NO se ha probado
- **AutoCAD:** no compilable aquí. `CodeDrawService` usa solo la API común, medida en BricsCAD V25 (T0.3: `Database.Insert` desde `.dwg`, polilíneas con `bulge`, `Polyline3d`, borrado por capa). Los tipos de línea se cargan probando `acad.lin`, `acadiso.lin`, `default.lin` e `iso.lin`. **Lo comprobará Álvaro.**
- **V26 y otros CAD:** sin equipo.
- **Diferencias con tcpMDT:** (1) arco de **cuerda `CI`–`CF` horizontal** (tcpMDT no lo dibuja); (2) **tipos de fila `2`, `3` y área**: se informan y no se dibujan (falta observar su geometría); (3) **conjuntos alfanuméricos sin sufijos**: tcpMDT no está claro (se trata por prefijo de letras); (4) un punto con **coordenadas repetidas** lo rechaza la importación de tcpMDT y no la de IM-Terra; (5) las **líneas 3D no admiten arcos** (se dibujan rectas con aviso).
- **No medido en tcpMDT:** prioridad entre una fila exacta y una con comodín; cierre con menos de 3 vértices; `CC` fuera del arco en líneas 3D.
- **No probado en vivo:** creación de la BDC de ejemplo; `arcos_prueba.pun` y `arcos2_prueba.pun` en BricsCAD (los cubre `CoreTests`); el texto del informe en la línea de comandos; la carpeta de bloques propia del usuario (solo `CoreTests`); el menú «IM-Terra» (se lanzó BricsCAD con `ITCP_SIN_MENU=1` para no anotarlo en tu `.cui`; el menú se genera de la misma `CommandTable`, probada en `CoreTests`).
- **Bloques:** `Arbol.dwg`, `Cas.dwg` y demás salen de `Bloques` de tcpMDT; sin tcpMDT hace falta una carpeta propia (opción «Carpeta de bloques»). Los bloques de alzado y los objetos 3D de la BDC no se usan.
- **Incidentes de prueba:** al lanzar los lotes de clics, varias veces otra aplicación tomó el primer plano (Explorador, Craft Anything) y se repitieron; un texto de comando acabó en una orden de BricsCAD («Select insertion point») y se canceló con Esc. Se reinició BricsCAD (con `estado_neutro.dwg`, sin guardar nada) para cargar la DLL final; **tu `config.xml` de IM-Terra se restauró** a la copia anterior y no quedó el menú anotado en el `.cui`.
