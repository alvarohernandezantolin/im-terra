# Plan 062d — Ejes ▸ Utilidades ▸ Listado de Visibilidad

**Spec:** `spec_062d.md` (aprobada el 10/12/2026, «Sí, apruebo»; D-4 a D-9 como se proponen) · **Estado:** aprobado (10/12/2026, «Sí, apruebo»; P-1 a P-5 como se proponen); hecho (10/12/2026, `VALIDACION_062d.md`) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **Segmento (032a):** `SegmentFiles.Load` → `SegmentData`, con `Axis` (`PlanAxis`), `Grade` (`GradeLine`), `Tra` (`TraDocument`), `Per`, `Sob` y `Section` (`TypicalSection`).
- **Rasante:** `GradeQuery.ElevationAt`, `SlopeAt` y `Eval` (cota y pendiente en un PK); los vértices de `GradeLine` llevan el Kv de cada acuerdo.
- **Sección (007, 032b1):** `SectionSolver.Platform(section, lado, z0, peralte, sobreancho)` da los puntos de la plataforma de un lado; `SectionParameters` da el peralte y el sobreancho de un PK (bombeo −2 % sin `.PER`).
- **Eje:** `PlanAxis` con `PointAt`, azimut y radio de cada elemento.
- **Listados (009):** `ListingTable` (columnas con decimales y alineación) y `ListingForm` (una tabla: Copiar, CSV, tabla en el dibujo).
- **Patrón:** `AxisNormCommands` (062b) para elegir fichero, ajustes en `AxisUtilSettings` y sonda.

## Cambios en el núcleo (`src/IMTerra.Core/Axis/Visibility/`, nuevo)
- **`StoppingDistance` (RF-1):**
  - tabla de fl por velocidad de 40 a 150 km/h, deducida de `ES-Visibilidad.dat`, con interpolación lineal y aviso fuera de rango;
  - `Dp(V, fl, i) = V·2/3,6 + V²/(254·(fl + i))`;
  - `SpeedFor(D, fl, i)` por bisección en [0, 300] km/h; NaN si `fl + i ≤ 0`.
- **`VisibilityModel` (RF-3):** se construye con un `SegmentData`.
  - **Secciones** = los PK de las transversales (`Tra.Profiles`), en orden.
  - **Perfil de obstrucción de cada sección:** la envolvente superior (máximo punto a punto, con los vértices de los dos) de:
    - el terreno del `.TRA`;
    - la plataforma con rasante, peralte y sobreancho, de los dos lados (`SectionSolver.Platform`).
  - **D-4:** el desmonte no entra.
  - Fuera del perfil no tapa.
  - Funciones del modelo: la cota de la rasante, y el punto y el vector a la derecha del eje en cualquier PK.
- **`VisibilityStudy` (RF-2, RF-4, RF-5):** `Run(model, VisibilityRequest)` → `VisibilityReport` con las filas de parada y de visibilidad.
  - **Petición:** PK inicial y final, intervalo, sentido, velocidad de proyecto, modo de velocidad (D-7), alturas y desplazamiento.
  - **Filas:** de PK inicial en adelante, de intervalo en intervalo, mientras PK ≤ PK final; el rango se recorta al eje.
  - **D.Parada:**
    - radio con signo en el PK (0 en recta; el de la clotoide en su punto);
    - inclinación en % (cambiada de signo en inverso);
    - Kv del acuerdo que contiene el PK (0 si no hay), fl, V y Dp.
  - **Visibilidad (§81):**
    - desplazamiento efectivo = máx(pedido, 0,5) (D-5), a la derecha del eje en los dos sentidos;
    - ojo a h1 y objetivo a h2 sobre la rasante;
    - objetivos = secciones con PK estrictamente después (o antes, en inverso) del de la fila, sin la última del eje;
    - para cada objetivo, la visual se corta con el plano de cada sección intermedia (intersección de la recta en planta con la normal del eje en ese PK). Se compara su cota con el perfil en ese desplazamiento.
  - **Resultado de cada fila:**
    - D.Disponible = distancia en PK al último objetivo visible;
    - vacía si ninguno se tapa;
    - 0 si se tapa el primero;
    - con D < D.Necesaria: *Obstáculo* (D-6: «Terreno» si el vértice que tapa es del `.TRA`, «Calzada» si es de la plataforma) y *Despeje*;
    - *Velocidad*: la de proyecto, o `SpeedFor(D)` con el fl de la de proyecto.
  - **Despeje (P-3):** el desplazamiento del vértice del perfil más cercano al punto de cruce entre los que quedan por encima de la visual en la sección que tapa.
  - `ToTables()` → las tres `ListingTable` (*General*, *D.Parada*, *Visibilidad*) con las columnas y decimales de tcpMDT.

## CAD (`src/IMTerra`)
- **`Commands/AxisVisibilityCommands.cs` (nuevo, RF-6): `ITEJEVISIBILIDAD`.**
  - Selector «Fichero de Vial/Segmentos» (`.ITSEG`) y `SegmentFiles.Load`.
  - Aviso si falta la rasante, las transversales o la sección. El texto de cada aviso dice qué falta y con qué orden se genera.
  - `UI/VisibilityForm.cs`: el cuadro «Estudio de Visibilidad»:
    - eje y velocidad (informativos); tramo; sentido; modo de distancia de parada; alturas y desplazamiento;
    - vista previa de una sección con el ojo, el objetivo y las alturas.
  - Ajustes `Visib*` en `AxisUtilSettings` (D-6 de la 062).
- **`UI/ListingForm.cs` (D-9):**
  - nuevo constructor con varias tablas, que muestra un `TabControl` con una pestaña por tabla;
  - Copiar y CSV de la pestaña activa, y tabla en el dibujo de la activa.
  - El constructor de una tabla no cambia.
- **Menú, cinta y ayuda (RF-8):**
  - `MdtMenuData`: *Listado de Visibilidad...* → `ITEJEVISIBILIDAD`;
  - `CommandTable`: 6.º botón de «Utilidades de ejes»;
  - `Plugin.cs`, README y `MenuTests`.
- **Sonda `ITPRUEBA062D`** (`Cad/AxisVisibilityProbe.cs`):
  - monta V1 y V2 como `.ITSEG` en una carpeta temporal y ejecuta la rutina de la orden;
  - compara con el núcleo;
  - comprueba ajustes y avisos (segmento sin sección);
  - captura del cuadro y de la ventana con pestañas.

## Pruebas (`tests/CoreTests/Ejes062dTests.cs`, primero)
- **`StoppingDistance`:**
  - las 204 filas de `ES-Visibilidad.dat` (si existe en la instalación; se lee y no se copia) a 0,001 m;
  - `SpeedFor` de las filas de Solera a 0,001 km/h.
- **D.Parada** frente a `v01`, `v03` y `v06` (Solera y Ejemplo14, con su `.EJE` y `.RAS`) y frente a `w01` (V1): todas las columnas a la precisión del listado.
- **Visibilidad** frente a los listados de tcpMDT:
  - viales V1, V2 y V3 montados en la prueba desde los ficheros de `_pruebas\visib_062d\`, con una sección como la de tcpMDT: calzada de 3,5 m y arcén de 2,5 m por lado, bombeo −2 %;
  - **coincidencia fila a fila** en `w01`, `w06` y `w04`;
  - en `w02`, `w03` y `w05`, como mucho 3 filas distintas por listado (P-1); la prueba lista cuáles y exige que sean las ya conocidas;
  - *Obstáculo* y *Despeje*: presentes solo cuando D < D.Necesaria; el despeje de V2 es −8,000; el texto es el de D-6.
- **Casos límite:**
  - segmento sin rasante, sin `.TRA` o sin sección (excepción con el mensaje);
  - PK inicial > final o intervalo ≤ 0;
  - rango fuera del eje (recortado);
  - velocidad fuera de tabla (aviso);
  - `fl + i ≤ 0`;
  - objetivo tapado en la primera sección (0);
  - eje sin obstáculos (filas vacías).
- **Solera:** no se compara la visibilidad (declarado); solo D.Parada.
- **`MenuTests`:** entrada cubierta y un botón más.

## Riesgos
- **Peralte y sobreancho sin oráculo (P-2):** en una curva peraltada la calzada se inclina y cambia lo que tapa en los convexos. Se aplica `SectionSolver.Platform` (deducido en la 007) y se declara.
- **Diferencias de V2 (P-1):** 2 o 3 filas por listado, en visuales rasantes (holgura 0,1 m), y en los dos sentidos: unas veces tcpMDT es más estricto y otras menos. Puede que tcpMDT discretice la curva al generar el segmento. Se declara la tolerancia.
- **Coste:** con N secciones, cada fila prueba hasta N objetivos y cada objetivo hasta N secciones intermedias. Es O(N²) por fila y O(N³) en total; con 300 secciones y 200 filas, unos 10⁷ cortes. Basta parar en el primer objetivo tapado.

## Decisiones del plan (aprobadas el 10/12/2026)
- **P-1, tolerancia de V2:** hasta 3 filas distintas por listado en `w02`, `w03` y `w05`, fijadas en la prueba como diferencias conocidas. *Alternativa:* otro Paso 0 bis para buscar la causa, sin garantía.
- **P-2, peralte y sobreancho:** con `SectionSolver.Platform`, sin oráculo. *Alternativa:* ignorarlos (calzada con bombeo fijo), que es lo único observado.
- **P-3, despeje:** el vértice del perfil por encima de la visual más cercano al cruce, en la sección que tapa. Reproduce −8,000 en V2.
- **P-4, interpolación de fl** entre las velocidades de la tabla, y el extremo fuera de ella, con aviso. tcpMDT solo se vio a 80 km/h.
- **P-5, ventana con pestañas:** un constructor nuevo de `ListingForm`, sin cambiar el de una tabla, así que el resto de listados no se tocan.

## Corrección durante la implementación (10/12/2026, T2)
- **P-2 corregido con los oráculos:** con la plataforma inclinada con su bombeo (−2 %), V1 da 18 filas distintas de tcpMDT. Con la plataforma a la cota de la rasante en todo su ancho, V1, V3 y V2 (desplazamiento 0) coinciden fila a fila, y V2 directo, inverso y con desplazamiento 1 solo difieren en las filas de P-1.
- tcpMDT no tiene en cuenta la inclinación transversal de la calzada al comprobar la visual. Por eso tampoco se aplica el peralte; el sobreancho sigue ensanchando la plataforma.
- Se declara en la validación.
