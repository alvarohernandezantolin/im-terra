# Spec interna 027b — Listados de replanteo por segmento (Líneas, Cotas, Plataformas, Cunetas, Taludes, Capas y Transversales)

**Estado:** Hecha con reservas (30/11/2026; aprobada ese día, D-1 a D-4 contestadas por Samuel; validación en `VALIDACION_027b.md`) · **Fase:** E2 · **Depende de:** 027a (bases, métodos y salidas de replanteo), 032a (segmento `.ITSEG`), 038 (`ProjectProfile`, `AreasSegment`), 028 (peraltes y sobreanchos), 032b1 (capas de firme), 034 (`.TRA`), 006 (eje) · **Estimación:** M-L (4-6 días)

## Contexto y objetivo
La 027a replantea el eje, las listas de PK y desplazamiento y puntos sueltos. Falta lo que más usa quien replantea una obra lineal: sacar **de la sección del vial** las coordenadas y cotas de cada línea (eje, bordes de carril, pie de firme, cuneta, cabeza y pie de talud) PK a PK, para llevarlas a la estación o al GNSS. tcpMDT lo reparte en diez comandos con cuadros casi iguales. Esta spec los reúne sobre el **segmento propio** de IM-Terra, que ya calcula el perfil de proyecto de cada PK (`AreasSegment.Build`).

## Lo observado y lo que se sabe
- **[APP §61] Líneas:** cuadro con PK inicial y final, *Puntos Singulares*, *Vértices de Rasante*, *Cambios de Sección*, PKs adicionales, *Lado*, intervalo en recta y en curva, espesor de capa, **Elementos a Replantear** (lista múltiple), retranqueo y bases opcionales. Salida `P.K., desplazamiento, X, Y, Z, Código`, de izquierda a derecha en cada PK. En Ejemplo10 los códigos son `Eje`, `Carril 1`, `PF` (pie de firme), `Cun` (borde exterior de la cuneta) y `CPT` (cabeza y pie de talud). Texto: `PK RET X Y Z azimut distancia código` (azimut y distancia a 0 sin bases).
- **[APP §61] Puntos singulares:** los **inicios de los elementos del eje** más el PK final. **El PK final sale dos veces** (defecto).
- **[APP §57] Cotas:** PK en filas y un vértice por columna con su lado (`…, Carril 1.I, Eje, Carril 1.D, …`), en blanco si no existe en ese PK; los PK son los de las transversales del segmento.
- **[APP §57] Plataformas:** `P.K., RET, X, Y, Z.Rasante, Z.Terreno, Cota Roja, Pendiente, Código` (códigos 80, 30 y 0); el texto es `PK RET X Y Zrasante pendiente Zterreno código`, sin la cota roja y con pendiente `100000000.0000` en el eje (defecto).
- **[APP §61] Cunetas:** vértices de las cunetas, códigos **98** (borde exterior) y **97** (fondo), con las columnas de Plataformas. **Taludes:** los puntos de cabeza o pie de talud contra el terreno (código **200**), los mismos 93 que los `CPT` de Líneas.
- **[APP §61] Capas:** eje o segmento, **distancias al eje** libres (con signo), capa o valor de espesor; **Z de rasante** y código `PSing` en los singulares. El texto sin bases arrastra azimut y distancia al origen (defecto, como en la 027a).
- **[REF Replanteo.md §3] Capas:** la cota se calcula siempre desde la rasante del segmento **con el peralte** que corresponde al desplazamiento; con solo un eje se usa la superficie actual.
- **[APP §61] Transversales:** eje y `.TRA` (sin segmento): **todos los PK del `.TRA`** y todos sus vértices con los códigos elegidos y el lado; Z del vértice.
- **[APP §61] Muros y Cajeo:** Ejemplo10 no tiene datos (*«No existen datos a listar»* y *«No existe información de Cajeo»*).
- **No observado:** Sección Sencilla; bases, retranqueo, espesor, diferencia de cota, códigos especiales y distancias al eje en Líneas; vértices de rasante, cambios de sección, PKs adicionales e intervalo distinto en curva.
- **[CÓDIGO]** `AreasSegment.Build` (perfil de proyecto por PK: vértices con cota de rasante y subrasante y tipo de cada tramo), `PavementSegment.Pks`, `SectionSolver` (códigos 0, 30, 45, 48, 80, 150, 139, 119, 100), `AxisQuery`, `GradeQuery`, `StakeAxis`, `Staking`, `StakeListing`, `StakeOut`, `ListingTable`.
- **Límite conocido:** IM-Terra **no lee el `.SEG` de tcpMDT**. Los oráculos se comprueban dando al núcleo la **geometría de tcpMDT** (perfiles volcados de la 038, `areas_038\perfiles_dump.txt`) con su eje; la ruta desde `.ITSEG` se valida por coherencia.

## Usuarios
Topógrafos de obra y jefes de topografía que replantean un vial, una explanada lineal o un canal.

## Historias
- H1: Quiero las **coordenadas y cotas de las líneas de la sección** (las que elija) cada n metros y en los puntos singulares, a un lado o a los dos.
- H2: Quiero una **tabla de cotas** por PK con una columna por línea, para la cuadrilla.
- H3: Quiero listados de **plataforma, cunetas y pies y cabezas de talud** con la cota de rasante y la del terreno.
- H4: Quiero la cota de **cada capa de firme** a las distancias al eje que yo diga.
- H5: Quiero replantear puntos de unos **transversales** (`.TRA`) por su código.
- H6: Quiero todo lo anterior **con azimut y distancia** desde mis bases y exportado a texto, CSV, tabla o puntos.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Staking/`, sin CAD)
- RF-1: **PK del listado.** PK inicial, cada intervalo desde él (**uno en recta y otro en curva o clotoide**), los **puntos singulares** (inicios de elemento del eje) si se piden, los PKs adicionales y el PK final, ordenados y **sin repetidos** (D-4) [APP §61, REF cap.16 p.509, p.517].
- RF-2: **Líneas de la sección.** Cada vértice del perfil de proyecto se clasifica en una **línea** con nombre y lado: eje, carril *n*, arcén, berma, pie de firme, borde y fondo de cuneta, y cabeza o pie de talud; los carriles, arcenes y bermas se numeran **desde el eje hacia fuera en cada lado**; cada línea sale con el código de tcpMDT (`Eje`, `Carril 1`…, `PF`, `Cun`, `CPT`; D-3); se informa la lista de líneas presentes en el rango [APP §61].
- RF-3: **Replanteo de líneas.** Para las líneas elegidas y el lado: PK, desplazamiento, X, Y, Z (de rasante, menos el **espesor** indicado) y código, de izquierda a derecha en cada PK [APP §61, REF cap.16 p.510].
- RF-4: **Cotas.** Tabla de PK por línea (columnas ordenadas de izquierda a derecha, con `.I` y `.D`), en blanco donde la línea no existe; los PK son los de RF-1 y, sin intervalo, los del `.TRA` del segmento [APP §57].
- RF-5: **Plataformas y cunetas.** Vértices de la plataforma (códigos 80, 30 y 0) o de las cunetas (98 borde exterior y 97 fondo; D-3) con Z de rasante, Z del terreno, **cota roja** y **pendiente** del tramo en % (vacía en el eje) [APP §57, §61].
- RF-6: **Taludes.** Puntos donde el talud de cada lado corta al terreno, con su tipo (cabeza en desmonte, pie en terraplén) y el código 200 (D-3) [APP §61].
- RF-7: **Capas.** Para una lista de distancias al eje con signo y una capa (o un espesor): X, Y y Z de la rasante con peralte en ese desplazamiento menos el espesor; los singulares marcados `PSing`. Fuera de la plataforma se avisa y la fila va sin cota [APP §61, REF cap.16 p.513].
- RF-8: **Transversales.** Con un eje y un `.TRA`: por cada PK del `.TRA` en el rango, los vértices con los códigos elegidos y el lado, con X e Y sobre el eje y la Z del vértice [APP §61].
- RF-9: **Con bases** (opcionales): azimut y distancia por polar o bisección, con las rutinas de la 027a, en líneas, capas y transversales [REF cap.16 p.509-514].
- RF-10: **Salidas.** `ListingTable` (ventana, tabla del dibujo, CSV), texto con las columnas observadas y `.PUN` (renumerado) [APP §57, §61].
### CAD (`src/IMTerra`)
- RF-11: **`ITREPSEGMENTO`** (selector de listado: Líneas, Cotas, Plataformas, Cunetas, Taludes o Capas) e **`ITREPTRANSVERSALES`** (D-2), cada uno con cuadro y vista previa de la sección con las líneas elegidas resaltadas; segmento `.ITSEG` (o eje y `.TRA` en Transversales), bases, rango, intervalo, lado y salida; las opciones se recuerdan.
- RF-12: Botón(es) en el panel «Replanteo», `ITAYUDA`, README, `MenuTests`, ajustes y sonda de BricsCAD.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; sin dependencias ni formatos de fichero nuevos.
- RNF-2: Un segmento de 20 km cada 10 m se lista en ≤ 10 s.
- RNF-3: Las cotas y desplazamientos de los listados **coinciden con los de las mediciones de la 038** para el mismo PK (misma fuente de perfiles).

## Casos límite
Segmento sin sección, sin rasante o sin terreno (cunetas y taludes necesitan terreno: aviso claro); PK fuera del eje o de la rasante; una línea que solo existe en un tramo (cuneta solo en desmonte); sección sin cuneta o sin capas de firme; talud que no alcanza el terreno; `.TRA` sin los códigos elegidos; rango sin PK; bases inexistentes o coincidentes con el punto.

## Fuera de alcance
Replanteo **Sección Sencilla** (sin observar); **Muros** y **Cajeo** (sin datos ni oráculo; D-1); leer el `.SEG` de tcpMDT; diferencia de cota, códigos especiales, distancias al eje y retranqueo en Líneas (pasan a una ampliación si hacen falta); vértices de rasante y cambios de sección como PK propios (se cubren con PKs adicionales); *Dibujar* e *Imprimir*; Vértices de polilínea, Analizar y Rotular puntos, análisis respecto a vial y Polilíneas respecto a eje.

## Criterios de finalización
1. **Transversales:** con `firme.EJE` y `firme.TRA`, las **1 339 filas distintas** de `replanteo_027b\transversales_mdt.txt` coinciden (PK, desplazamiento, X, Y y Z a ≤ 0,001). *(Corregido el 30/11/2026 al escribir la prueba: el fichero tiene 1 505 filas porque tcpMDT repite 166, las de los 14 perfiles de PK singular fuera de la rejilla; por la D-4 no se replican.)*
2. **Líneas, cunetas y taludes:** con los perfiles de tcpMDT (`perfiles_dump.txt`) y `firme.EJE`, las filas de los PK comunes de `lineas_todo.txt`, `cunetas_ambos.txt` y `taludes_ambos.txt` coinciden en desplazamiento, X, Y y Z a ≤ 0,003, con la misma clasificación de líneas.
3. **Capas:** las filas de `capas_mezcla.txt` coinciden en X, Y y Z a ≤ 0,003.
4. **PK singulares:** la lista de Ejemplo10 es la de `lineas_todo.txt` (65 PK distintos).
5. **Coherencia:** desde un `.ITSEG` de prueba, las cotas del listado son las del perfil de la 038 en cada PK.
6. **BricsCAD V25:** sonda con cada listado y sus salidas; AutoCAD sin probar.

## Decisiones (Samuel, 30/11/2026)
- **D-1 — Alcance:** los 7 listados con oráculo (Líneas, Cotas, Plataformas, Cunetas, Taludes, Capas y Transversales); Muros y Cajeo, fuera hasta tener un ejemplo.
- **D-2 — Comandos:** dos, `ITREPSEGMENTO` (con selector de listado) e `ITREPTRANSVERSALES`.
- **D-3 — Códigos de salida:** los de tcpMDT.
- **D-4 — Defectos de tcpMDT** (PK final repetido, azimut y distancia al origen en Capas, pendiente `100000000.0000` en el eje): **no se replican** y se declaran.

## Huecos detectados en la clarificación (se resuelven con la regla indicada y quedan declarados)
1. **Cota de Capas fuera de la plataforma:** tcpMDT no se observó; la fila sale sin cota y con aviso (RF-7).
2. **Intervalo en curva:** con el mismo valor que en recta es lo observado; con valores distintos, el intervalo en curva se cuenta desde el inicio de cada tramo curvo (sin observar).
3. **Oráculo de Plataformas y Cotas:** se contrastan con lo anotado en `Funciones_probadas.md` §57 (valores del PK 100 y estructura de columnas) y `platafor_list.txt`; no hay exportación completa de Cotas porque su cuadro no exporta.
4. **Z de la línea con espesor:** el espesor se resta a la cota de rasante en vertical; no se calcula el talud de la capa.

## Dudas abiertas
Ninguna que impida planificar.
