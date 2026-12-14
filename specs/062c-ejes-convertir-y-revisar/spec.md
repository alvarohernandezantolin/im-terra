# Spec 062c — Ejes ▸ Convertir Ejes y Revisar Eje

**Estado:** Hecha con reservas (10/12/2026; ver `validacion.md`) · aprobada (10/12/2026, «Sí, apruebo»; D-5 a D-7 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:** 060 (`PlanAxis`, `AxisService`, `AxisEntryTable`, `AxisEntryForm`, `ITEJEENTRADA`, `ITEJEIMPORTAR`), 020 (`EjeFile`), 045 (menú) · **Estimación:** 3-4 días

## Contexto y objetivo
Quedan tres entradas del submenú *Ejes*. Samuel decidió el 10/12/2026 repartirlas así (D-1):
- esta spec: *Utilidades ▸ Convertir Ejes…* (`ejes_convertir`) y *Revisar Eje…* (`ejes_visualizar`);
- la 062d: *Listado de Visibilidad*.

Las dos se observaron en tcpMDT 25 en el Paso 0 (`Funciones_probadas.md` **§80.2 y §80.3**; ficheros en `_pruebas\ejes_062c\`). Con esta spec y la 062d, el submenú *Ejes* queda sin entradas pendientes, salvo *Dibujar como Eje Civil* (060: BricsCAD no tiene API para ello).

## Usuarios
Proyectistas que reciben o entregan ejes de otros programas (Istram, Clip, Inroads, Civil 3D por LandXML, colectoras Tritón/FastSurvey/SurvCE…), y quien quiere repasar o retocar los nodos de un eje o de un `.EJE` sin tener el dibujo.

## Historias
- **H1:** convierto un `.EJE`, o un eje del dibujo, a LandXML, Clip PLT, Inroads, Topograph, Tritón o Ferrovial, y el otro programa lo lee como lo escribe tcpMDT.
- **H2:** convierto un fichero de esos formatos a `.EJE` y tengo el mismo eje que daría tcpMDT, sin sus fallos.
- **H3:** reviso un eje del dibujo, un `.EJE` o un LandXML en una tabla de nodos editable, y lo guardo como `.EJE` o LandXML.

## Lo observado (§80.2 y §80.3)
- **Convertir:**
  - Cuadro «Conversion de Ficheros de Ejes» con 12 formatos de entrada y 6 de salida; *Configurar…* siempre desactivado.
  - **Salida:** «Seleccione eje/Fichero:» y el fichero de salida.
  - **Entrada:** el fichero de origen, el `.EJE` de destino y el cuadro «Norma de Peraltes» (Velocidad 80, Categoría «Carretera general»). Después dibuja el eje con su acotación. El `.EJE` escrito lleva la cabecera `* Generica   80.000 0`.
- **Formatos** (oráculos `c01` a `c06` de `Eje1.EJE`; vueltas `r01` a `r05`):
  - **LandXML 1.0:** `Curve`/`Spiral`/`Line`, Y antes que X, direcciones = acimut en grados centesimales, 6 decimales.
  - **Clip PLT** `.asc`: `*PLT1`; cada fila lleva el radio y el parámetro del tramo que **acaba** en ella.
  - **Inroads** `.asc`: LIN/SPI/CIR, `0+000.000`.
  - **Topograph** `.TGH`: LIN/ARC/ESP con código, longitud y parámetro.
  - **Tritón** `.CL`: PC/R/PT/SP/L con Y,X.
  - **Ferrovial** `.ODB`: es CSV, con radio inicial, A, radio final y tipo.
- **Fallos de tcpMDT** (D-4):
  - Las vueltas pierden el bloque de alineaciones del `.EJE`.
  - Inroads y Topograph escriben como recta una curva que empieza en el PK 0. Topograph además quita ese tramo en la vuelta (13 nodos en lugar de 14).
  - Al leer Inroads, la longitud de la clotoide va a la columna del parámetro (63,865 en lugar de 77,892).
- **Revisar Eje:**
  - Con *Fichero* abre el «Editor de ejes» externo: visor, tabla de nodos editable, desplazar PK, invertir, guardar `.eje`/LandXML/DXF/JPG.
  - Su `.eje` pierde las alineaciones.
  - Su LandXML usa otra referencia de direcciones y escribe mal el mes de la fecha.
  - Designando un eje del dibujo no abre nada.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, modelo común:** cada formato se lee y escribe desde la lista de nodos del `.EJE` (PK, X, Y, acimut, parámetro, radio; la de `EjeFile`). Un fichero de otro programa da esa lista y, a partir de ella, un `PlanAxis`. [§80.2; formato `.EJE` de la 020]
- **RF-2, escritores:** uno por formato de salida (LandXML, Clip PLT, Inroads, Topograph, Tritón/FastSurvey/SurvCE, Ferrovial). Cada uno con la estructura, el orden de campos, los decimales y la extensión de los oráculos `c01` a `c06`. **Solo difieren donde D-4 corrige un fallo.** [§80.2]
- **RF-3, lectores:** uno por cada uno de esos seis formatos, que devuelve los nodos del eje:
  - LandXML: si el fichero trae varias alineaciones, se elige cuál; acepta los LandXML de otros programas (`Alignments`/`Alignment`/`CoordGeom` con `Line`, `Curve`, `Spiral`).
  - Los demás: el formato que escribe RF-2. [§80.2; `selxmleje` de `ejesLandxml.dcl`]
- **RF-4, conversión sin pérdidas propias:**
  - Escribir y volver a leer un eje en cualquiera de los seis formatos da los mismos nodos, con la precisión del formato.
  - Al convertir **a** `.EJE`, la cabecera lleva la velocidad y la categoría pedidas.
  - El bloque de alineaciones se conserva cuando el origen es un `.EJE` y el destino también. [D-4]

### CAD (`src/IMTerra`)
- **RF-5, orden `ITEJECONVERTIR`:** cuadro con las listas *Formato de entrada* (los 6 de RF-3) y *Formato de salida* (los 6 de RF-2), y los botones *Convertir a MDT…* y *Convertir desde MDT…*, activos al elegir un formato.
  - **Desde MDT:** «Seleccione eje/Fichero:» (eje del dibujo o `.EJE`) y el fichero de salida con la extensión del formato.
  - **A MDT:** el fichero de origen, el `.EJE` de destino y la velocidad y la categoría (D-6). Después se dibuja el eje como en `ITEJEIMPORTAR`.
  - Un mensaje final dice qué se escribió.
- **RF-6, orden `ITEJEREVISAR`:** «Seleccione eje/Fichero:» (eje del dibujo, `.EJE` o LandXML) abre la tabla de nodos de *Entrada de Eje* (060). Hoy la tabla edita y borra. Se le añaden tres botones, como el panel del editor de tcpMDT:
  - **Insertar:** un tramo al final.
  - **Desplazar P.K.:** nuevo PK inicial (`AxisEdit.ShiftPk`).
  - **Invertir** (`AxisEdit.Reverse`).

  *Entrada de Eje* también gana estos botones.
  - Al aceptar, con un eje del dibujo se actualiza el eje. Con un fichero, se pide dónde guardarlo como `.EJE` o LandXML (RF-2).
  - **Diseño gráfico:** la vista es el propio dibujo del CAD (D-3). [§80.3]
- **RF-7, menú, cinta y ayuda:**
  - Menú: *Ejes ▸ Utilidades ▸ Convertir Ejes…* → `ITEJECONVERTIR`; *Ejes ▸ Revisar Eje…* → `ITEJEREVISAR`.
  - Cinta: dos botones nuevos, en «Utilidades de ejes» y en «Crear y editar ejes».
  - `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** pruebas en `CoreTests` con los oráculos de `_pruebas\ejes_062c\`:
  - `Eje1.EJE` escrito en los seis formatos se compara campo a campo con `c01` a `c06` (texto igual salvo fecha y hora del LandXML y lo que corrige D-4).
  - Leer `c01` a `c05` y `c06` da los nodos de `Eje1` a la precisión del formato.
  - Las vueltas comparan con `r01` a `r05` aplicando D-4.
- **RNF-2:** ningún fichero de tcpMDT en el repo. Los oráculos se copian a la carpeta de pruebas, como en las specs anteriores; son ficheros de texto generados a partir de un eje de ejemplo. AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- Eje que empieza o acaba en curva o clotoide.
- Clotoide entre dos curvas (radio inicial y final finitos) y curvas contiguas sin recta.
- Eje de un solo tramo.
- LandXML sin `Alignments`, con varias alineaciones, con `Spiral` de otro tipo que `clothoid` (se rechaza con un mensaje) o con `staStart` distinto de 0.
- Fichero vacío o mal formado: mensaje con la línea.
- Destino existente (se pregunta, como el selector de ficheros).

## Fuera de alcance (con su destino)
- **Los otros seis formatos de entrada** (Clip LZ, Inroads XML, NetCAD, Traza, HTrazado, Ispol): no hay ejemplo ni oráculo (D-2). Se pueden añadir si llega un fichero real.
- **Guardar como DXF o JPG** en *Revisar Eje*: el CAD ya exporta el dibujo.
- **Visor gráfico propio** y **ajustes del editor externo** (temas, colores, menú radial).
- *Configurar…* (desactivado en tcpMDT).
- **Listado de Visibilidad:** spec 062d.

## Decisiones (tomadas el 10/12/2026)
- **D-1, reparto:** 062c (Convertir y Revisar) ahora; 062d (Visibilidad) después, con su propio Paso 0 bis para deducir la distancia disponible.
- **D-2, formatos:** los **6 de salida, de ida y de vuelta**. Los otros 6 de entrada quedan fuera.
- **D-3, Revisar Eje:** se amplía *Entrada de Eje* (060) con orden propia, lectura de LandXML y guardado `.EJE`/LandXML. No hay visor propio.
- **D-4, fallos de tcpMDT:** se **corrigen** y se declaran como diferencias en la validación:
  - no se pierde el bloque de alineaciones;
  - la primera curva se escribe como curva en Inroads y Topograph;
  - al leer Inroads, el parámetro es A y no la longitud;
  - *Revisar Eje* guarda el mismo LandXML que *Convertir*, con fecha bien.

## Decisiones aprobadas con la spec (10/12/2026)
- **D-5, nombres:** `ITEJECONVERTIR` y `ITEJEREVISAR`, sin cifras, como las demás.
- **D-6, «Norma de Peraltes»:** al convertir a `.EJE` se piden **Velocidad (80)** y **Categoría** con la misma lista y los mismos valores por defecto que *Entrada de Eje* (`AxisEntryTable.Speed`/`Category`), recordando lo último. Se escribe la cabecera del `.EJE` como hace `EjeFile`. *Alternativa:* escribir siempre `Generica 80`.
- **D-7, dibujo tras convertir a MDT:** se dibuja siempre el eje con su acotación, como tcpMDT. *Alternativa:* preguntar «¿Dibujar el eje? <S>».

## Dudas abiertas (se resuelven en el plan)
- **P-1:** el ángulo del campo `R` de Tritón (20,5856 en una curva de 34,79 m y R 95) y los tres valores de `SP` (`-0.00000, 0.35133392, 1.0`) no están descifrados. Se deducen en el plan con los 25 registros de `c05`; si alguno no sale, se escribe con la regla más cercana y se declara.
- **P-2:** en Clip PLT, el signo de «-0.000000» en el radio de las rectas tras curva a izquierdas: se reproduce tal cual si la regla es clara (signo del tramo anterior).
- **P-3:** cabecera `* Generica   80.000 0`: el último campo (0) corresponde a la categoría «Carretera general» y el plan lo comprueba con `EjeFile`.

## Criterios de finalización
1. Las seis salidas de `Eje1` coinciden con `c01` a `c06` (texto, salvo fecha y hora del LandXML y lo que corrige D-4).
2. Las seis lecturas dan los nodos de `Eje1` con la precisión del formato. Las vueltas coinciden con `r01` a `r05` corregidas por D-4.
3. Sonda `ITPRUEBA062C` en BricsCAD V25 en verde, y pasada en pantalla de `ITEJECONVERTIR` y `ITEJEREVISAR`.
4. Menú, cinta y ayuda al día. `CoreTests` sin fallos nuevos.
