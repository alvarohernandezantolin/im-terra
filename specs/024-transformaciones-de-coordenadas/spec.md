# Spec interna 024 — Transformaciones de coordenadas y sistemas locales (fase 1)

**Estado:** Fase 1 hecha con reservas (22/11/2026) · **Fase:** F2 · **Depende de:** 001 (hecha), 009 y 010 (ficheros de puntos), 021 (puntos) · **Estimación:** 8-12 días (M) · **Referencia de Álvaro:** no existe.

## Contexto y objetivo
tcpMDT 25 («Sistemas de Coordenadas») permite llevar un levantamiento de un sistema local a otro calculando una transformación a partir de **pares de puntos** o de **parámetros**, guardarla en un `.NTR` y aplicarla a los puntos, a las entidades del dibujo o a un fichero de puntos; también convierte «Planas ↔ Proyectadas» con un factor de escala. IM-Terra solo tiene el ajuste Helmert 2D / afín de `ITIMGREF` (`Transform2D`). Esta función añade, con **núcleo sin CAD** (`IMTerra.Core/Transforms/`) y comandos `IT…` para AutoCAD y BricsCAD, las **transformaciones locales** (fase 1). **No hay conversión entre sistemas de referencia** (ED50↔ETRS89, EPSG, NTv2): ni PROJ ni dependencias nuevas (decisión de Samuel, 22/11/2026).

## Lo observado (Paso 0) y lo que se sabe
- **[APP] Bloqueado:** en BricsCAD V25 los comandos `MDT25_GEO_TRANSFORMACION` (Sistemas Locales) y `MDT25_GEO_CALCULADORA` solo muestran «Comando disponible en el módulo de topografía» (módulo sin licencia). No se ha podido ver el cuadro ni generar un `.NTR` real. **No hay oráculo de tcpMDT**: las pruebas son analíticas (casos construidos con resultado conocido).
- **[REF] `Geodesia.md` §3 «Sistemas Locales», «Transformar Puntos/Dibujo/Fichero», «Planas a Proyectadas»** (Manual de Topografía pp. 54-68, mensajes `Transformations.msg`, `Topo.msg`, cuadros `Topografia.dcl`): métodos, nº mínimo de pares, fórmulas, estadísticos, estructura del `.NTR` de Helmert 3D, opciones de cada comando.
- **[CÓDIGO]** `Transform2D` (A…F, mínimos cuadrados, residuos, ECM) y `ITIMGREF` (no se tocan); `PointFile`/`PointFormat` para ficheros de puntos; `PointEdit/Transform.cs` (trasladar/girar puntos de la 021).

## Usuarios
Topógrafos y delineantes que reciben un levantamiento en coordenadas locales (o de otro trabajo) y lo ajustan a la cartografía oficial con puntos comunes, o aplican una transformación ya conocida a puntos, dibujo o ficheros.

## Historias
- H1: Como topógrafo quiero **calcular** una transformación (traslación, Helmert, afín, proyectiva; 2D, 3D o 2D+1D) con pares de puntos y ver **parámetros, residuos y error medio** para decidir si es aceptable.
- H2: Como topógrafo quiero **guardarla y reabrirla** (`.NTR`) y **definirla por parámetros**.
- H3: Como delineante quiero **aplicarla** a los puntos del dibujo, a las entidades del dibujo o a un fichero de puntos.
- H4: Como delineante quiero pasar un levantamiento de **planas a proyectadas** (y a la inversa) con el factor de escala en un origen.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Transforms/`, sin CAD)**
- RF-1: EL SISTEMA calculará por **mínimos cuadrados** y a partir de pares de puntos: **Traslaciones 2D** (≥1 par), **Helmert 2D** (4 parámetros, ≥2), **Afín 2D** (6, ≥3) y **Proyectiva 2D** (8, ≥4) [REF Geodesia «Sistemas Locales» tabla de grupos; fórmulas TOP p.60-61]; y devolverá un error claro si faltan pares, los puntos origen coinciden, están alineados donde no se permite o la escala es 0 [MSG Transformations 1,6-1,11, 0,100].
- RF-2: EL SISTEMA calculará en 3D: **Traslaciones 3D** (≥1), **Helmert 3D** de 7 parámetros (≥3 pares 3D; giros ω, φ, κ y escala) resuelto por iteración (error «El sistema no converge» si no converge) [REF TOP p.62-63; MSG Topo 16,100]; y **2D+1D**: Helmert 2D con desplazamiento vertical, y Helmert 2D con desplazamiento vertical y **pendientes** (z' = z + Tz + Px·(x−X0) + Py·(y−Y0), con X0, Y0 el primer par) [REF TOP p.63-64]. Cada par declara qué usa: X,Y,Z (3D), solo X,Y (H) o solo Z (V).
- RF-3: EL SISTEMA calculará, para cada transformación por puntos: parámetros con su **desviación estándar**, **error cuadrático medio** (2D: H; 3D: 3D, H y V; 2D+1D: H y V), **residuos** de cada par (X, Y, Z), **residuo máximo** por componente con el punto que lo da y los **parámetros de la transformación inversa**; los pares se pueden marcar «no usado» y se recalcula [REF TOP p.56-58].
- RF-4: EL SISTEMA aplicará cualquier transformación a un punto o a una lista de puntos (directa e inversa) y permitirá definirla **por parámetros** (ángulos en sexagesimal, sentido antihorario con 0 en el Este) [REF TOP p.58-59].
- RF-5: EL SISTEMA **leerá y escribirá `.NTR`** (ASCII con secciones `[Type]`, `[Parameters]`, `[Inverse Parameters]`, `[MSE]`, `[Inverse MSE]`, `[Standard Deviation]`, `[Max X/Y/Z Residual]`, `[Control Points]` y la tabla de pares con residuos; ángulos en radianes) para **todos los métodos**; lo no descrito en el manual (los tipos distintos de Helmert 3D) usa la misma estructura con sus parámetros [REF TOP p.59; D-D]. EL SISTEMA generará también el **informe** de la transformación en texto y HTML [REF TOP p.59-60].
- RF-6: EL SISTEMA convertirá **planas ↔ proyectadas** como una **homotecia centrada en un origen** con un factor de escala (proyectadas = planas × k; la inversa usa 1/k), sin modificar la cota; el origen es una base, el **centroide** de lo seleccionado (por defecto) o unas coordenadas; el factor se da a mano, o se calcula para **UTM** con k = 0,9996·(1 + d²/(2R²)) siendo d la distancia al meridiano central (E − 500 000) y R = 6 371 000 m [REF TOP p.67; D-E]. Error «Imposible calcular centroide» si no hay puntos [MSG Topo 157,1].
**Ficheros**
- RF-7: EL SISTEMA leerá los pares de dos ficheros de puntos (`N sep X sep Y sep Z`, sep = espacio, coma o tabulador, Z opcional; los de igual identificador se casan) y transformará un **fichero de puntos** con un `.NTR` escribiendo un `.TXT`/`.PUN` con espacio como separador; avisará si origen y destino son el mismo fichero, o el `.NTR` no es válido, e informará de los puntos leídos y transformados [REF TOP p.57, p.65-66; MSG Topo 16,18; 169,5].
**CAD (AutoCAD y BricsCAD, una sola fuente)**
- RF-8: EL SISTEMA ofrecerá `ITTRDEFINIR` (cuadro con método, grupo 2D/3D/2D+1D, modo por puntos —ficheros de origen y destino o pares designados en el dibujo— o por parámetros; muestra parámetros, ECM y residuos; guarda y abre `.NTR`; guarda el informe), `ITTRPUNTOS`, `ITTRDIBUJO`, `ITTRFICHERO`, `ITPLANAPROY` e `ITPROYAPLANA`, con cuadros con vista previa donde procede, panel «Transformaciones» en cinta y menú, `ITAYUDA` y README, en **una transacción por comando** (un solo `U`).
- RF-9: `ITTRPUNTOS` transformará los puntos de IM-Terra del dibujo **en su sitio** o, con «mantener los originales», creará los transformados con el **prefijo** (por defecto `T.`), el **nivel** y el **código** elegidos [REF TOP p.64]; informará «N puntos transformados».
- RF-10: `ITTRDIBUJO` y los comandos planas/proyectadas actuarán sobre el **dibujo completo, capas elegidas o entidades designadas**. Las entidades de vértices (línea, polilíneas 2D/3D, punto, cara 3D) se transforman vértice a vértice con cualquier método; las demás (círculo, arco, texto, bloque, relleno…) solo con **semejanzas** (traslación, Helmert 2D, Helmert 3D, homotecia) y se transforman con la matriz; con afín o proyectiva se tratan como **no convertidas**. Las no convertidas pueden pasar a una capa con el **prefijo** `_SIN_CONVERTIR_` y se lista el error por entidad (capa, tipo, motivo) [REF TOP p.49, p.65, p.67; DCL `err_conv_geo`; D-F]. Con transformaciones 2D la cota no cambia; con 2D+1D y 3D se transforma.
- RF-11: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `Transforms`), recordará el último `.NTR` y dará mensajes claros (pares insuficientes, puntos alineados, `.NTR` no válido, mezcla de grupos 2D/3D).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Calcular una transformación con 10 000 pares y aplicarla a 1 000 000 de puntos en ≤ 5 s.
- RNF-3: Sin dependencias nuevas; `Transform2D` e `ITIMGREF` no cambian de comportamiento.

## Casos límite
1 par (solo traslación) frente a pares de más; pares duplicados o con el mismo identificador; todos los puntos alineados o coincidentes; pares sin Z en un método 3D; puntos con control H o V mezclados; residuos grandes (error grosero) y pares marcados «no usado»; ángulos de giro cercanos a ±90° en Helmert 3D; centroide de una sola entidad; entidades de bloque anidadas; unidades de ángulo sexagesimal con signo; `.NTR` con líneas en blanco o de un tipo desconocido; ficheros con separadores mezclados.

## Fuera de alcance (fase 1)
Conversión y transformación **geodésica** (EPSG/ESRI/IGNF, elipsoides, geoides, rejillas NTv2, PROJ), Calculadora Geodésica, Convertir Dibujo/Fichero entre SRC y GPX/KML/W84, `CGEOCS` y SRC de usuario (WKT), `.STS`, `.GEO`, `.TRF` antiguos, **afín 3D**, «Traslaciones + Giros», el modo «Geodésica» de Sistemas Locales y el factor de escala **variable punto a punto**. Reproyectar imágenes.

## Criterios de finalización
1. **Núcleo:** con pares construidos a partir de parámetros conocidos (sin ruido) cada método recupera los parámetros a 1e-9 y los residuos son ~0; con ruido conocido el resultado coincide con la solución cerrada (Helmert 2D) y con la de `Transform2D` (Helmert y afín); la transformación inversa devuelve el punto original; la proyectiva lleva cuatro esquinas a las cuatro esquinas.
2. **`.NTR`:** escribir y leer devuelve los mismos parámetros y pares (todos los métodos); el de Helmert 3D tiene la estructura del manual (secciones y orden).
3. **Planas↔proyectadas:** homotecia con el factor dado, inversa exacta, centroide calculado, factor UTM de casos calculados a mano (E = 500 000 → 0,9996).
4. En BricsCAD V25: una sonda `ITPRUEBATRANS` (puntos, entidades de cada clase, fichero, no convertidas) y un comando con su cuadro; **un solo `U` por comando**.
5. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.

## Decisiones (diseño propio, a aprobar con la spec)
- **D-A** Sin oráculo de tcpMDT: pruebas analíticas; los `.NTR` de IM-Terra siguen la estructura documentada, **sin garantía de que tcpMDT abra los de IM-Terra ni al revés** hasta contrastar con un `.NTR` real.
- **D-B** Convención: ángulo θ **antihorario con 0 en el Este**; Helmert 2D: x' = A·x − B·y + Tx, y' = B·x + A·y + Ty con A = S·cosθ, B = S·senθ (la fórmula impresa del manual usa +sen, que no encaja con «antihorario»; se sigue el texto de ángulos y `Transform2D`).
- **D-C** Helmert 3D: M = Rx(ω)·Ry(φ)·Rz(κ) (su primera fila es la del manual: cosφ·cosκ, −cosφ·senκ, senφ), rotación rigurosa (sin aproximar ángulos pequeños), x' = S·M·x + T; solución de Gauss-Newton partiendo de una semejanza lineal.
- **D-D** `.NTR` de 2D, 2D+1D y proyectiva: mismas secciones que el de Helmert 3D con los parámetros de cada método (nombre y orden propios, documentados en el README).
- **D-E** Planas↔proyectadas: homotecia de factor constante sobre X, Y (la cota no cambia); factor UTM aproximado, sin proyección completa.
- **D-F** Entidades: vértice a vértice cuando existen vértices; con matriz solo en semejanzas; lo demás, «no convertida».

## Dudas abiertas
1. **`.NTR` real:** no se ha visto ninguno distinto del Helmert 3D descrito en el manual; si Samuel consigue uno (tcpMDT con el módulo de topografía) se ajusta D-A/D-D antes de integrar.
2. **Signo del ángulo y convención de giros** del Helmert 3D y del afín (el PDF extraído pierde los símbolos): se sigue D-B/D-C; un `.NTR` real o un caso resuelto del manual lo confirmaría.
3. **Planas↔Proyectadas:** si tcpMDT aplica factor constante o variable, y si toca la cota (D-E), sin verificar.
4. **Entidades que tcpMDT convierte** y qué hace con la cota en 2D (casilla «No considerar cotas»): sin verificar; D-F es propio.
