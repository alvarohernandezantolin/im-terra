# Spec 064d — Longitudinales ▸ Hojas de Cartografía y Sección en Perfil

**Estado:** Hecha con reservas (11/12/2026; ver `validacion.md`) · aprobada (11/12/2026, «Sí, apruebo»; D-24 y D-26 a D-28 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:**
- 064b (vínculo del perfil `ProfileLink`, `ProfileTools`);
- 032 (segmento `.ITSEG`, `ITSEGPERFILES`);
- 007 (sección tipo, `SectionProject`, `SectionSolver`);
- 038 (áreas, `AreaMeasure`, `ITAREAS`);
- 060 (`PlanAxis`, `AxisQuery`);
- 045 (menú).

**Estimación:** 3 días.

## Contexto y objetivo
Última parte de la 064: las 2 entradas que D-8 dejó fuera de la 064b.
- *Dibujar Hojas de Cartografía*: los marcos de las hojas de papel sobre la planta del eje.
- *Dibujar Sección en Perfil*: la sección terminada de un PK sobre el perfil compuesto.

Paso 0 (`Funciones_probadas.md` §87, oráculos en `_pruebas\longitudinales_064d\`):
- **Hojas de Cartografía:** medida del todo.
- **Sección en Perfil:** no se pudo observar. En BricsCAD, el perfil compuesto de tcpMDT acaba con «(25 0)» y luego no tiene sección tipo asociada.
- **Modo *Hojas de Cartografía* de *Dibujar Perfil*:** no deja designar la hoja.

## Usuarios
Proyectistas que preparan los planos de planta y perfil de un vial por hojas, y quienes quieren ver sobre el perfil cómo queda la sección en un PK.

## Historias
- **H1:** quiero ver en planta qué tramo del eje cabe en cada hoja de papel, con el solape entre hojas, para preparar los planos de planta y perfil.
- **H2:** quiero ver, sobre el perfil longitudinal del vial, la sección terminada de un PK con sus superficies de desmonte y terraplén.

## Lo observado (§87)
- **Cuadro de *Hojas de Cartografía*:**
  - *Dimensiones del Papel*, de `HOJAS.DAT`: DIN-A0 a A3 y USER, con sus márgenes;
  - *Escala Horizontal* y *Vertical*;
  - *Distancia de solape* de la hoja anterior y la posterior (5);
  - *Ocupación*: la mitad de la altura del papel (DIN-A3: 148,5);
  - *Capa* (HOJAS) y *Limpiar Capa*.

  Después pide el eje.
- **Marcos (DIN-A3, 1:500):** 4 rectángulos de 120 × 74,25 m.
  - Cada hoja abarca la *longitud de perfil por hoja* (110 m) más el solape anterior y el posterior. Así cubren los PK −5 a 115, 105 a 225, 215 a 335 y 325 a 445, y la última pasa del final del eje.
  - El ancho es la ocupación a la escala horizontal (148,5 mm × 0,5).
  - Cada marco va centrado en el eje y girado según la cuerda entre su PK inicial y final.
  - Van a la capa actual (no a HOJAS) y llevan datos extendidos con las escalas, los solapes, el papel y el número de hoja.
- **Longitud de perfil por hoja:** 110 m = 220 mm × 0,5, es decir, el ancho del papel (420) menos los márgenes de `HOJAS.DAT` (60 y 40) y unos 100 mm para los títulos de la guitarra.
- **Sección en Perfil (manual, cap. 9 pp. 273-274):**
  - cuadro *Dibujar* (Terreno y Sección), *Rotular* (Textos y Marco), *Representar como bloque* y *Altura Texto*;
  - después pide, uno tras otro, puntos del perfil;
  - en cada uno dibuja la sección de ese PK (si no hay, la más cercana) con el texto «P.K.: … Sd: … St: …» (superficies de desmonte y terraplén).

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, formatos de papel:** leer `HOJAS.DAT` (nombre, ancho, alto y cuatro márgenes en mm), con los cinco de tcpMDT como valores por defecto si no hay fichero.
- **RF-2, longitud de perfil por hoja:** (ancho − margen izquierdo − margen derecho − títulos de la guitarra) × escala horizontal / 1000. Los títulos miden 100 mm por defecto y la longitud se puede escribir a mano (D-26). [§87: DIN-A3, 1:500 → 110 m]
- **RF-3, hojas sobre el eje:**
  - la hoja i abarca desde PK₀ + i·L − solape anterior hasta PK₀ + (i+1)·L + solape posterior;
  - hay tantas hojas como hagan falta para cubrir el eje;
  - cada marco es un rectángulo de esa longitud y de ancho la ocupación a la escala horizontal, centrado en el eje y orientado según la cuerda entre los puntos del eje en esos PK; al pasar del final del eje se sigue la dirección del último tramo.
  - [§87: los 4 marcos de `paso0_064d_hojas.dxf`, esquinas a 0,01 m]
- **RF-4, sección en un PK:** con los datos del segmento (eje, rasante, sección tipo, peraltes y sobreanchos) y el terreno, la sección terminada (`SectionProject`) y sus áreas de desmonte y terraplén (`AreaMeasure`), y el texto «P.K.:%0.3f  Sd:%0.3f  St:%0.3f» de tcpMDT.
  - Si el PK no tiene sección, se usa el PK calculable más cercano.

### CAD (`src/IMTerra`)
- **RF-5, Dibujar Hojas de Cartografía** (`ITPERHOJAS`):
  - **cuadro** con vista previa:
    - papel, escalas horizontal y vertical y longitud de perfil por hoja;
    - solapes anterior y posterior y ocupación;
    - capa (por defecto la actual, como tcpMDT; D-27) y *Limpiar Capa*;
  - **eje:** designado o `.EJE`;
  - **dibujo:** un marco por hoja (polilínea cerrada) con datos extendidos (escalas, solapes, papel y número de hoja) y el número de hoja como texto. *Limpiar Capa* borra antes los marcos de esa capa.
- **RF-6, Dibujar Sección en Perfil** (`ITPERSECCION`):
  - **perfil y segmento:** designar el perfil; el segmento sale de su vínculo (D-24) o se pide el `.ITSEG`;
  - **cuadro:**
    - *Dibujar* terreno y sección;
    - *Rotular* textos y marco;
    - *Representar como bloque*;
    - altura de texto;
    - escala de la sección (D-25);
  - **dibujo:** se designan puntos del perfil uno tras otro; en cada uno, la sección del PK centrada en el punto designado, con su marco y su texto debajo;
  - **registro:** todo va en el vínculo del perfil, así que *Borrar Perfil* también lo quita.
- **RF-7, `ITSEGPERFILES` guarda el vínculo** (D-24): su perfil longitudinal queda registrado como los de `ITPERLON` (064b), con la ruta del `.ITSEG`.
- **RF-8, menú, cinta y ayuda:** las 2 entradas en el menú y en la cinta (panel «Perfiles»), `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1, pruebas del núcleo** (`CoreTests`):
  - `HOJAS.DAT`;
  - la longitud por hoja;
  - los 4 marcos de `paso0_064d_hojas.dxf`;
  - la sección y sus áreas en dos PK de Solera, frente a `ITAREAS` con los mismos datos (no hay oráculo de tcpMDT; D-25).
- **RNF-2, sonda `ITPRUEBA064D`** en BricsCAD V25:
  - `ITPERHOJAS` con Solera, frente al DXF;
  - `ITSEGPERFILES` de un `.ITSEG` de Solera montado con los componentes de Ejemplo08, el vínculo y `ITPERSECCION` en dos PK;
  - *Borrar Perfil*.
- **RNF-3:** ningún fichero de tcpMDT en el repo. `HOJAS.DAT` se busca en la instalación de tcpMDT o se usan los valores por defecto. AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- **Eje más corto que una hoja:** una sola hoja.
- **Ocupación mayor que la altura del papel:** el cuadro no la acepta, como tcpMDT («La altura del recinto de la cartografía no puede ser superior a la altura de la hoja»).
- **Perfil sin segmento:** si el perfil no es de `ITSEGPERFILES` y no se da un `.ITSEG`, aviso y nada más.
- **Sin sección:** un PK fuera del segmento, o sin sección calculable, usa el más cercano y lo dice en el texto.
- **Sin terreno:** si falta el terreno del segmento (sin `.TRA` ni superficie actual), aviso.

## Fuera de alcance
- El perfil en papel por hojas y la planta dentro de las hojas del perfil, tanto en modo *Automático* como *Hojas de Cartografía* (D-23): necesitan que `ITPERLON` dibuje por hojas, y van a una spec aparte.
- Leer el `.SEG` binario de tcpMDT: el segmento es el `.ITSEG` de IM-Terra.

## Decisiones aprobadas antes de la spec (11/12/2026)
- **D-22, órdenes:** `ITPERHOJAS` e `ITPERSECCION`.
- **D-23, cartografía en el perfil:** para una spec aparte.
- **D-25, Sección en Perfil sin oráculo:** según el manual, comprobada con los cálculos propios de IM-Terra.

## Decisiones aprobadas con la spec (11/12/2026)
- **D-24, segmento del perfil:** `ITSEGPERFILES` guarda el vínculo del perfil con la ruta del `.ITSEG` (un campo nuevo en `ProfileLink`); si no está, `ITPERSECCION` lo pide.
- **D-26, longitud por hoja:** fórmula de RF-2 con 100 mm de títulos de guitarra (lo que da el DIN-A3 de tcpMDT), editable en el cuadro.
- **D-27, capa de los marcos:** la del cuadro (HOJAS) en lugar de la actual. tcpMDT muestra HOJAS pero dibuja en la actual, lo que parece un descuido.
- **D-28, sección dibujada:** a escala 1:1 en horizontal y con la exageración vertical del perfil; la rasante del eje de la sección cae en el punto designado, y el marco la rodea con 2 m de margen. Como bloque si se marca, con el punto designado como punto de inserción.

## Dudas abiertas (se resuelven en el plan)
- **P-1:** el terreno de la sección: el `.TRA` del segmento (el perfil más cercano) o la superficie actual. Propuesta: el `.TRA` si lo tiene y, si no, la superficie actual, como `ITAREAS`.
- **P-2:** el número de hoja: texto en el centro del marco o solo en los datos extendidos (tcpMDT no lo escribe). Propuesta: texto, porque ayuda a leer el esquema.
- **P-3:** cómo se ancla exactamente el marco. Sus lados cortos no caen justo en el eje en el PK inicial y final (la hoja 2 empieza en el PK 105,2 a 1,6 m del eje), así que parece centrado en la cuerda. Se ajusta en las pruebas con los 4 marcos del DXF.

## Criterios de finalización
1. Las pruebas del núcleo reproducen los 4 marcos de `paso0_064d_hojas.dxf` y la longitud por hoja de tcpMDT, y la sección coincide con `ITAREAS`.
2. Sonda `ITPRUEBA064D` en verde y pasada en pantalla.
3. Menú, cinta y ayuda al día; `CoreTests` sin fallos nuevos.
