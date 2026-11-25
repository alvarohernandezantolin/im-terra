# Spec 006 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Spec interna 006a — Núcleo de eje en planta y «Convertir polilínea a eje» (rectas y arcos)

**Estado:** Hecha: 006a a 006d (22-23/11/2026) · **Fase:** E1 · **Depende de:** 016 (perfiles, hecha), 020 (formatos `.EJE`, hecha) · **Estimación:** 6-9 días · **Referencia de Álvaro:** `specs/006-ejes-y-rasantes` (RF-1, RF-3 y RF-7 del eje; solo lectura). **Primera parte de la 006**: 006c (rasante parabólica y cota roja) y 006b (clotoides y edición) van en specs aparte; las alineaciones tipadas y su solucionador quedan para una 006d posterior.

## Contexto y objetivo
IM-Terra lee y escribe `.EJE` (spec 020) y saca perfiles de polilíneas (016), pero no tiene un **eje geométrico**: no sabe el PK, el azimut ni el radio de un punto, ni guarda el eje en el dibujo. tcpMDT convierte una polilínea de rectas y arcos en un eje con PK, azimut y radio (*Convertir Polilínea a Eje*) y lo exporta a `.EJE`. Esta función añade el **modelo de eje sin CAD** (`IMTerra.Core/Axis/`) y los comandos `IT…` para AutoCAD y BricsCAD. Sin clotoides (006b).

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` §5 y **§31**, `formato_EJE.md` y `_pruebas\eje006\`.
- **[APP] Convertir Polilínea a Eje:** diálogo con Nombre (`Eje1`), P.K. inicial (0), Longitud, Velocidad (80), Categoría («Carretera general»), «Insertar tramos curvos entre rectas» (+ Radio, 200), «Exportar a fichero» y «Acotar Eje»; crea una `POLYLINE` 2D en la capa `EJE` con **un vértice por recta o curva** (el arco, como `bulge`) y XDATA `MDT`, y sustituye a la polilínea original. Mensaje «Longitud total: …».
- **[APP] `.EJE` con arcos (§31):** cabecera `* Generica   80.000 0`; un nodo por elemento con PK, X, Y, azimut (gon, desde el Norte, horario) y radio con signo en la última columna (**negativo = giro a izquierdas**); el arco ocupa un solo nodo (su inicio) y el siguiente nodo es su fin; el último nodo repite el azimut anterior. «Insertar tramos curvos» sustituye cada vértice interior por un arco tangente de radio R con T = R·tan(Δ/2) (aparece el mensaje «Insertadas N curvas de radio R»). Oráculos: `rectas_curvas.EJE` (4 vértices rectos y R = 200) y `recta_arco_recta.EJE` (bulge 0,41421356).
- **[CÓDIGO]** `EjeFile`/`EjeDocument`/`EjeElement` (lectura y escritura del `.EJE` de tcpMDT con anchos 15/21/21/16/16/16), `CadUtil.CurveVertices`, `Alignment` de perfiles, `CadUtil.SetXData/GetXData`.
- **[REF]** `Ejes.md` §3 (formatos, tolerancia azimutal 0,0001 gon al comprobar tangencias, capa `ERROR_EJE`), V-05 (guardado: tcpMDT usa XDATA `MDT`, no decodificado).

## Usuarios
Ingenieros y delineantes que diseñan pistas y viales: dibujan el eje como polilínea, lo convierten en eje con PK y lo usan para consultar PK/azimut/radio, listarlo, exportarlo a `.EJE` y, después, hacer perfiles y rasantes.

## Historias
- H1: Como ingeniero quiero **convertir una polilínea de rectas y arcos en un eje** con PK, azimut y radio, con sus longitudes.
- H2: Como ingeniero quiero **insertar curvas circulares** entre rectas con un radio dado.
- H3: Como ingeniero quiero saber el **PK, la dirección, el radio y el desplazamiento** de cualquier punto respecto del eje, y el punto de un PK.
- H4: Como ingeniero quiero **listar** el eje (por intervalo) y **exportarlo a `.EJE`** (e importar un `.EJE` como eje).
- H5: Como ingeniero quiero que el eje **se guarde en el dibujo** para volver a usarlo y que avise si lo he deformado.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Axis/`, sin CAD; el eje es una lista de elementos recta o arco con su PK inicial)**
- RF-1: EL SISTEMA construirá un eje a partir de una polilínea de **rectas y arcos** (vértices con `bulge`) calculando por elemento su PK, coordenadas, **azimut en gon** (desde el Norte, sentido horario, en [0,400)), longitud y radio con signo (negativo = izquierda), con un **PK inicial** configurable [APP §31, `.EJE`].
- RF-2: EL SISTEMA comprobará la **continuidad de tangentes** entre elementos consecutivos y avisará de cada vértice cuya diferencia de azimut supere la tolerancia (0,0001 gon como en tcpMDT), indicando el PK y la diferencia, y dejando ese vértice como **quiebro** (no se inventa un arco) [REF Ejes §3, `comptan`; D-C].
- RF-3: DONDE se pida «insertar tramos curvos entre rectas» con un radio R, EL SISTEMA sustituirá cada vértice interior entre dos rectas por un arco tangente de radio R (T = R·tan(Δ/2), signo por el sentido de giro) e informará de las curvas insertadas; y avisará, sin insertar, de los vértices donde R no cabe (T mayor que la mitad de algún tramo adyacente) [APP §31].
- RF-4: EL SISTEMA calculará, para un PK, el **punto, el azimut y el radio** del eje (y las tangentes en los puntos singulares), y, para un punto cualquiera, el **PK y el desplazamiento** con signo (positivo a la derecha) respecto del eje, con proyección ortogonal también en los arcos; fuera de los extremos se prolonga la recta o se informa del exceso [REF Ejes; D-D].
- RF-5: EL SISTEMA permitirá **invertir** el eje, **desplazar** el PK inicial y **recortar** el eje a un intervalo de PK conservando la geometría [REF Ejes «Invertir», «Desplazar PK», «Recortar»].
- RF-6: EL SISTEMA **listará** el eje: elementos (tipo, PK inicial y final, longitud, azimuts, radio) y, por intervalo de PK, las coordenadas, el azimut y el radio de cada punto.
- RF-7: EL SISTEMA **exportará el eje a `.EJE`** con la cabecera `* <norma> <velocidad> 0`, un nodo por elemento y el último nodo con el azimut repetido, idéntico en estructura y campos al que genera tcpMDT, y **leerá** un `.EJE` de rectas y arcos como eje (los de clotoides se rechazan con un mensaje hasta la 006b) [APP §31, spec 020].
**CAD (AutoCAD y BricsCAD, una sola fuente)**
- RF-8: EL SISTEMA ofrecerá `ITEJE` (convertir polilínea a eje), `ITEJEINFO` (PK, dirección, radio y desplazamiento de un punto designado y punto de un PK dado), `ITEJELISTAR` (listado del eje), `ITEJEEXPORTAR` e `ITEJEIMPORTAR`, con cuadros de opciones con vista previa, panel «Ejes» en cinta y menú, `ITAYUDA` y README, en **una transacción por comando** (un solo `U`).
- RF-9: `ITEJE` pedirá nombre, PK inicial, velocidad, categoría (texto de la cabecera `.EJE`), «Insertar tramos curvos» con radio, «Exportar a .EJE», y «**Conservar la polilínea original**» (por defecto sí; tcpMDT la sustituye), y creará el eje en la capa `EJE` como **polilínea 2D con un vértice por recta o curva** (arcos como `bulge`) más los datos del eje (D-A); los errores de tangencia se marcarán en la capa `ERROR_EJE`.
- RF-10: EL SISTEMA **guardará el eje en el dibujo** en datos extendidos propios (`INGEMISUR_TCP`: nombre, PK inicial, azimut inicial, velocidad, categoría y la ruta del `.EJE` si se exportó) de modo que cualquier comando pueda reconstruir el eje de la polilínea, y **avisará** («Inconsistencia entre los vértices») si la polilínea guardada ya no coincide con sus datos [REF Ejes §3.0; D-A].
- RF-11: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `Axis`), pedirá la escala solo donde haga falta y dará mensajes claros (polilínea con menos de dos vértices, vértices coincidentes, arcos de ángulo 0, polilínea cerrada o que se corta a sí misma).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Construir un eje de 10 000 elementos y consultar 100 000 PK en ≤ 2 s.
- RNF-3: Sin dependencias nuevas. Precisión: los nodos coinciden con los de tcpMDT a ≤ 1 mm y 1e-6 gon en los oráculos.

## Casos límite
Polilínea de dos vértices; vértices coincidentes; arco de bulge 0 o enorme (semicircunferencia o más); arcos consecutivos con distinto radio y tangentes que no cuadran; polilínea cerrada; eje que se corta a sí mismo (aviso); radio mayor que lo que caben las rectas; PK inicial negativo; punto de proyección equidistante de dos elementos; punto en el centro de un arco.

## Fuera de alcance
Clotoides (006b), alineaciones tipadas y su solucionador (006d), rasante y cota roja (006c), normativa de trazado, visibilidad, peraltes, «Acotar Eje» (se aplaza), paralelas y eje circular, distancias e intersecciones entre ejes, diagrama de curvatura y el XDATA `MDT` de tcpMDT (no decodificado).

## Criterios de finalización
1. **Oráculos de tcpMDT:** el eje de la polilínea recta de 4 vértices con R = 200 produce los 6 nodos de `rectas_curvas.EJE` (a 1 mm y 1e-6 gon) y el del bulge 0,41421356 los 4 de `recta_arco_recta.EJE`; la exportación escribe el mismo texto (mismos anchos y cabecera); `Eje1.EJE` de `_pruebas` (6 rectas) se lee y se reescribe sin cambios.
2. **Propiedades:** PK(punto(PK)) = PK; la longitud total = suma de elementos; invertir dos veces = original; el desplazamiento de un punto del eje es 0; recortar conserva la geometría.
3. **Casos construidos:** continuidad de tangentes, radio que no cabe, arco semicircular, polilínea cerrada, proyección en un arco y en el exterior del eje.
4. En BricsCAD V25: una sonda `ITPRUEBAEJE` (conversión con y sin curvas, original conservada o sustituida, `.EJE`, información, listado, aviso de inconsistencia) y un comando con su cuadro; **un solo `U` por comando**.
5. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.

## Decisiones (diseño propio, a aprobar con la spec; las dos primeras ya las ha tomado Samuel)
- **D-A** (Samuel, 22/11/2026) Guardado en el dibujo con XDATA propio (`INGEMISUR_TCP`) + `.EJE` para interoperar; **no** se escribe el XDATA `MDT` de tcpMDT. La polilínea del eje lleva un registro compacto (versión, nombre, PK inicial, azimut inicial, velocidad, categoría, ruta del `.EJE`, número de elementos y una suma de control de los vértices para detectar la «inconsistencia»).
- **D-B** (Samuel, 22/11/2026) «Convertir polilínea a eje» **conserva** la polilínea original por defecto, con una casilla para sustituirla como tcpMDT.
- **D-C** Un vértice no tangente es un **quiebro**: se avisa y se marca en `ERROR_EJE`, pero el eje se construye igualmente (un nodo por elemento, con el azimut real de cada uno).
- **D-D** Proyección de un punto: la del elemento más cercano; en un arco, a lo largo del radio; fuera de los extremos, prolongación de la recta final; el desplazamiento es positivo a la derecha del sentido del PK.
- **D-E** Las coordenadas de los nodos se escriben con 8 decimales como tcpMDT; los cálculos usan `double` sin redondeo.
- **D-F** Categoría: texto libre que va a la cabecera del `.EJE` (por defecto «Generica», como el generado por tcpMDT con «Carretera general»); no se interpreta la normativa.

## Dudas abiertas
Ninguna bloqueante para el núcleo. Sin comprobar contra tcpMDT: qué hace con vértices no tangentes (`comptan`), con polilíneas cerradas o que se cortan, el significado de «(25.0)» de su mensaje «Longitud total: 121.272(25.0)» y el XDATA `MDT` (no se replica). Convendría una segunda observación corta si hace falta antes de implementar el aviso de tangencias.


---

# Spec interna 006b — Clotoides en el eje: adaptar a clotoide, adaptar a recta y `.EJE` con clotoides

**Estado:** Hecha: 006a a 006d (22-23/11/2026) · **Fase:** E1 · **Depende de:** 006a (eje de rectas y arcos, hecha), 020 (`.EJE`, hecha) · **Estimación:** 6-9 días · **Referencia de Álvaro:** `specs/006-ejes-y-rasantes` (RF-2 y RNF «precisión de las clotoides mejor que 1 mm en 1 km»; solo lectura). **Tercera parte de la 006**: las alineaciones tipadas y su solucionador (006d) van aparte.

## Contexto y objetivo
El eje de la 006a (`IMTerra.Core/Axis/`) solo tiene rectas y arcos: `AxisEje.ToDocument` rechaza los `.EJE` con clotoides y `ITEJE` no las crea. tcpMDT trabaja los ejes como sucesión de **rectas, curvas circulares y clotoides de transición** (parámetro A, `A² = L·R`) y las crea con *Adaptar a Clotoide* (encaja clotoide de entrada, arco y clotoide de salida en un vértice entre dos rectas) y *Dibujar Eje*. Esta función añade el **elemento clotoide** al modelo del eje (con PK, punto, azimut, radio y proyección), el comando **Adaptar a clotoide** y su inverso **Adaptar a recta**, la lectura y escritura de `.EJE` con clotoides y el dibujo del eje con clotoides discretizadas, todo en `IMTerra.Core` sin CAD y con comandos `IT…` para AutoCAD y BricsCAD.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§33** y §31, `04_Formatos_y_configuracion\formato_EJE.md` §1 y `03_Modulos\Ejes.md`.
- **[APP] Adaptar a Clotoide (§33):** sobre un vértice entre dos rectas se piden «Parámetro de entrada», «Radio» y «Parámetro de salida» (pueden ser distintos); el eje queda con **tres nodos** por vértice —clotoide de entrada (`A`, radio con signo), arco (`A = 0`, el mismo radio) y clotoide de salida (`A`, radio 0)— y la recta posterior en el cuarto. Oráculo `_pruebas\clot_A40_R100_A30.EJE` (vértice de azimutes 13,91335555 → 1,50016280 gon, A = 40, R = 100, A = 30): clotoide L = 16 m, arco 6,9986 m, clotoide L = 9 m, nodos a 1e-8; PK final −0,074 m. Con A = 500 y R = 100 el comando da «ERROR: No puede adaptarse a clotoide» y no cambia el eje.
- **[EJEMPLO] `.EJE` con clotoides (formato_EJE §1):** `L = A²/|R|` en 16 de 16 clotoides de los 11 ejemplos; clotoide de entrada (`A ≠ 0`, `R ≠ 0`) y de salida (`A ≠ 0`, `R = 0`, con el radio del arco anterior); `Ejemplo03\Eje1.EJE` (14 nodos: tres clotoides) es el oráculo de lectura, ida y vuelta y coherencia entre nodos; los ejes con clotoides se abren en tcpMDT 25 con la longitud exacta (§18).
- **[REF]** *Adaptar a Clotoide* comprueba solapes [p.172]; *Adaptar a Recta* convierte una curva o clotoide en rectas, basta señalar un punto del tramo [p.171]; el dibujo discretiza las clotoides con el «Intervalo Discretización Clotoides» (1,0 m) [p.166; PER p.26]; *Convertir Eje a Polilínea* borra la información analítica [p.192].
- **[CÓDIGO]** `PlanAxis`/`AxisElement` (rectas y arcos, azimut en gon, radio con signo, PK), `AxisBuilder`, `AxisQuery` (`PointAt`, `Project`), `AxisEdit`, `AxisReport`, `AxisEje` (conversión a `EjeDocument`), `EjeFile` (`ClothoidParameter` ya se lee y escribe), `AxisService` (polilínea con XDATA), `AxisChecksum`.
- **No observado:** clotoide entre dos curvas (R1 → R2) y clotoide aislada (cómo se codifican en el `.EJE`), el criterio exacto de solape con los elementos vecinos (solo se vio un caso que falla), *Editar Vértice* por longitud, giro a derechas (se espera la misma geometría con R positivo), *Dibujar Eje* con «Clot-Cur-Clot».

## Usuarios
Ingenieros y delineantes que proyectan viales y pistas: parten de un eje de rectas (o rectas y curvas) y quieren transiciones, o reciben un `.EJE` de tcpMDT con clotoides y necesitan PK, azimut, radio y proyección de un punto, listarlo y volver a exportarlo.

## Historias
- H1: Como ingeniero quiero **encajar una clotoide de entrada, un arco y una clotoide de salida** en un vértice entre dos rectas, con el parámetro A (o la longitud) de cada clotoide y el radio.
- H2: Como ingeniero quiero **deshacer** esa curva (volver a las rectas) en un vértice.
- H3: Como ingeniero quiero **abrir y escribir `.EJE` con clotoides** y consultar PK, punto, azimut, radio y desplazamiento en cualquier punto, también dentro de una clotoide.
- H4: Como ingeniero quiero que el eje con clotoides **se guarde en el dibujo** para reeditarlo y que avise si lo deformé.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Axis/`, sin CAD)**
- RF-1: EL SISTEMA añadirá al eje el elemento **clotoide** (`AxisKind.Clothoid`): parámetro A (m), longitud `L = A²/|R|`, radio inicial y final (∞ → R en la de entrada, R → ∞ en la de salida), sentido por el signo del radio, y calculará su **punto, azimut y radio (curvatura)** a cualquier distancia con **error < 1 mm en 1 km** (serie de la clotoide, sin dependencias) [APP §33; EJEMPLO `Ejemplo03\Eje1.EJE`; Álvaro RNF].
- RF-2: EL SISTEMA construirá el eje desde una lista de nodos `.EJE` (PK, X, Y, azimut, A, R) con rectas, arcos y clotoides y **comprobará la coherencia** entre nodos consecutivos (la geometría integrada desde un nodo llega al siguiente dentro de 1 mm y 1e-5 gon), con avisos en caso contrario [formato_EJE §1; EJEMPLO].
- RF-3: DADO un vértice entre dos rectas, un radio R y dos parámetros A1 y A2 (o dos longitudes L1 y L2, con `A = √(L·|R|)`), EL SISTEMA encajará **clotoide de entrada + arco + clotoide de salida**: `τ = L/(2|R|)`, arco de ángulo `Δ − τ1 − τ2` (debe ser ≥ 0), tangentes de entrada y salida desde el vértice, y devolverá un eje cuyas rectas vecinas se acortan lo justo; **reproduce el oráculo `clot_A40_R100_A30.EJE` a 1 mm y 1e-6 gon** [APP §33].
- RF-4: SI el conjunto no cabe (arco de ángulo negativo, o las tangentes superan la recta anterior o posterior disponible), EL SISTEMA no cambiará el eje y dará el aviso «No puede adaptarse a clotoide» con el motivo y los valores (ángulo del arco, tangente necesaria y longitud disponible) [APP §33; REF p.172].
- RF-5: DADO un vértice (o un punto sobre una curva o clotoide), EL SISTEMA **adaptará a recta**: sustituirá el arco o el grupo clotoide–arco–clotoide por las dos rectas que se cortan en su vértice; adaptar a clotoide y luego a recta **devuelve el eje original** dentro de 1 mm [REF p.171].
- RF-6: EL SISTEMA calculará **PK ↔ punto**, azimut, radio y **proyección con desplazamiento con signo** también sobre clotoides (resolución iterativa con tolerancia 1e-6 m), manteniendo el comportamiento de la 006a en rectas y arcos (PK(punto(PK)) = PK) [006a RF-4].
- RF-7: EL SISTEMA **leerá y escribirá `.EJE`** con clotoides: un nodo por elemento con A y radio como tcpMDT (clotoide de entrada `A ≠ 0, R ≠ 0`; de salida `A ≠ 0, R = 0`), idéntico al fichero de tcpMDT en estructura y campos; **`Ejemplo03\Eje1.EJE` se lee y se reescribe con los mismos nodos (≤ 1e-6)**; una clotoide entre dos curvas se rechaza con un mensaje [formato_EJE §1; EJEMPLO].
- RF-8: EL SISTEMA ampliará el listado y la información del eje (`ITEJEINFO`, `ITEJELISTAR`) con los elementos clotoide (tipo «Clotoide», A, longitud, radios inicial y final) y los puntos singulares (TS, SC, CS, ST) [006a RF-6; REF Ejes «Rotular Alineaciones»].

**CAD (comunes a AutoCAD y BricsCAD; fuentes compartidas)**
- RF-9: EL SISTEMA ofrecerá **`ITEJECLOTOIDE`** (*Adaptar a clotoide*) e **`ITEJERECTA`** (*Adaptar a recta*) con cuadro de opciones **con vista previa**, panel «Ejes» de la cinta y el menú, `ITAYUDA` y README: el eje se designa en el dibujo y el vértice por un punto cercano; opciones: radio, dato de cada clotoide (**parámetro A o longitud, a elegir**), clotoides de entrada y salida iguales o distintas; una transacción por comando [APP §33; MSG ejes 40,1-4].
- RF-10: EL SISTEMA **dibujará el eje con clotoides** como la polilínea del eje de la 006a con las clotoides **discretizadas** cada «Intervalo de discretización» (1,0 m por defecto, ajustable) y guardará los **elementos en datos extendidos** (`INGEMISUR_TCP`/`EJE`, versión 2: elementos, PK inicial, velocidad, categoría y suma de control de los vértices dibujados); los ejes de la versión 1 (006a) se leen igual; al abrir un eje con la polilínea deformada avisará «Inconsistencia entre los vértices» y usará los datos guardados [006a RF-10; REF p.166].
- RF-11: `ITEJEIMPORTAR` e `ITEJEEXPORTAR` admitirán ejes con clotoides (se retira el rechazo de la 006a), y `ITEJE` marcará en `ERROR_EJE` el vértice cuya clotoide no cabe si se encadena con un radio dado (solo rectas y arcos al convertir: tcpMDT no crea clotoides al convertir una polilínea [REF p.167]).
- RF-12: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `Axis`, subsección de clotoides) y dará mensajes claros (vértice sin dos rectas, A o R no positivos, ángulo del arco negativo, clotoide que no cabe, `.EJE` con clotoide entre curvas).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Eje de 10 000 elementos con clotoides y 100 000 consultas de PK en ≤ 2 s.
- RNF-3: Sin dependencias nuevas. Precisión: nodos del oráculo a ≤ 1 mm y 1e-6 gon; clotoide con error < 1 mm en 1 km.
- RNF-4: XDATA ≤ 16 KB: máximo 400 elementos guardados en el dibujo (más, se avisa y se exporta el `.EJE`).

## Casos límite
Vértice sin dos rectas vecinas (primero, último, o junto a un arco o clotoide); clotoides de entrada y salida muy distintas; `Δ` igual a `τ1 + τ2` (arco de longitud 0: dos clotoides seguidas); giro a derechas (R positivo); A o R cero o negativos; R enorme (clotoide casi recta); vértices consecutivos con clotoides cuyas tangentes se tocan exactamente; recta de 0,033 m entre una clotoide de salida y otra de entrada (existe en `Ejemplo03`); eje con PK inicial ≠ 0; punto de consulta a la distancia 0 o `L` de una clotoide; proyección de un punto desde dentro de la curvatura; polilínea de eje deformada; `.EJE` sin cabecera con clotoides; `-0.00000000` en el radio.

## Fuera de alcance
Clotoide entre dos curvas (R1 → R2) y clotoide aislada (no observadas; el `.EJE` no tiene ejemplo), *Dibujar Eje* punto a punto y sus 14 procedimientos, *Editar Vértice* con ventana y «Parámetros de la Instrucción» (normativa y tablas de peraltes), *Convertir Eje a Polilínea*, paralelas a un eje, eje circular, alineaciones tipadas (fija, giratoria, móvil) y su solucionador (006d), peraltes y sobreanchos, y «Acotar Eje».

## Criterios de finalización
1. **Oráculos de tcpMDT:** `clot_A40_R100_A30.EJE` se reproduce desde `Eje1.EJE` (rectas) con A = 40, R = 100, A = 30 (nodos a 1 mm y 1e-6 gon); `Ejemplo03\Eje1.EJE` (14 nodos, 3 clotoides) se lee, es coherente nodo a nodo y se reescribe con los mismos campos; adaptar a clotoide y luego a recta devuelve el eje original.
2. **Propiedades:** `L = A²/|R|`; azimut y curvatura continuos en TS, SC, CS y ST; PK(punto(PK)) = PK en toda la longitud con clotoides; proyección con desplazamiento 0 en el eje; clotoide con error < 1 mm en 1 km contra una integración numérica de referencia.
3. **Casos construidos:** arco de longitud 0, no cabe (ángulo y tangente), giro a derechas, A y L equivalentes, vértices junto a arcos, recta de 0,033 m, eje de la versión 1 leído con el dibujo nuevo.
4. En BricsCAD V25: una sonda `ITPRUEBACLOT` (adaptar a clotoide, a recta, ida y vuelta, `.EJE` con clotoides, aviso de inconsistencia, no cabe) y un comando con su cuadro; **un solo `U` por comando**.
5. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.

## Decisiones (diseño propio, a aprobar con la spec; D-A, D-B y D-C las ha tomado Samuel, el 22/11/2026)
- **D-A** Alcance: núcleo con clotoides, *Adaptar a clotoide*, *Adaptar a recta* y `.EJE` con clotoides; sin clotoide entre curvas ni aislada.
- **D-B** El eje con clotoides se guarda en el dibujo con los **elementos en XDATA** y la polilínea discretizada con suma de control (versión 2 del XDATA `EJE`); no se reconstruye desde los vértices.
- **D-C** El dato de cada clotoide es el **parámetro A o la longitud, a elegir**, distintos en entrada y salida.
- **D-D** Cálculo de la clotoide con la **serie de potencias** (Fresnel) en el elemento, con la integración exacta hasta `L ≤ 2·A` y sin pasos numéricos acumulados (error < 1 mm en 1 km).
- **D-E** *No cabe* = arco de ángulo negativo, o tangente de una clotoide mayor que la recta que queda entre el vértice y el elemento vecino (criterio propio: tcpMDT solo mostró un caso que falla).
- **D-F** Intervalo de discretización por defecto 1 m (parámetro `distclot` de tcpMDT) y ajustable en el cuadro.

## Dudas abiertas
Sin comprobar contra tcpMDT: el criterio exacto de solape de *Adaptar a Clotoide* con los elementos vecinos (si usa la recta completa o la mitad, como la 006a), la codificación de una clotoide entre dos curvas en el `.EJE`, el comportamiento en giro a derechas, los 8 arcos de los ejemplos cuya longitud no coincide con `|R|·Δazimut` (formato_EJE §1: posibles arcos entre dos clotoides) y el resultado de *Adaptar a Recta* sobre un grupo clotoide–arco–clotoide. No bloquean el núcleo; convendría una observación corta de *Adaptar a Recta* y del giro a derechas antes de implementar RF-5.


---

# Spec interna 006c — Rasante: acuerdos verticales, cota roja y dibujo sobre el perfil

**Estado:** Hecha: 006a a 006d (22-23/11/2026) · **Fase:** E1 · **Depende de:** 016 (perfil longitudinal `ITPERLON`, hecha), 020 (`.RAS`, hecha), 006a (eje, hecha; solo para «Rasante en planta») · **Estimación:** 8-12 días · **Referencia de Álvaro:** `specs/006-ejes-y-rasantes` (RF-4, RF-5, RF-6 y RF-7 de la rasante; solo lectura). **Segunda parte de la 006**: las clotoides (006b) y las alineaciones tipadas (006d) van en specs aparte.

## Contexto y objetivo
IM-Terra lee y escribe `.RAS` (spec 020) y dibuja perfiles longitudinales (016), pero no tiene una **rasante**: no sabe la cota ni la pendiente de proyecto en un PK, no calcula acuerdos verticales ni cota roja, y no puede dibujar la rasante sobre el perfil. tcpMDT trabaja con una lista de vértices (PK, cota) unidos por rectas con acuerdos parabólicos o circulares definidos por Kv o radio, los guarda en un `.RAS` y los usa para perfiles transversales, volúmenes y cota roja. Esta función añade el **modelo de rasante sin CAD** (`IMTerra.Core/Grade/`) y los comandos `IT…` para AutoCAD y BricsCAD, con el dibujo de la rasante sobre el perfil de `ITPERLON` y la guitarra con las filas de cota de rasante y cota roja.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` §9, §17 y **§32**, `formato_RAS.md`, `03_Modulos\Rasante.md`.
- **[APP] Parabólico simétrico (§17):** `T = Kv·|Δi|/2`, `F = T²/(2·Kv)`; los 7 vértices y 5 Kv de `Solera.RAS` generan un `.RAS` idéntico byte a byte; cotas de listado: PK 50 → 1233,809; PK 100 → 1233,331; PK 300 → 1234,893; en un vértice con acuerdo la cota es la del vértice menos la flecha (cresta) y la pendiente es la media de las dos.
- **[APP] Circular (§32):** `T = R·tan(θ/2)`, `θ = atan(g1) − atan(g2)` (24,999 para R = 1000 entre pendientes 0,02 y −0,03); entre los puntos de tangencia la pendiente varía **linealmente con la distancia horizontal** (`g = g1 − d/R`) y la cota es `y_ent + g1·d − d²/(2R)`: se evalúa como una **parábola de parámetro R**; reproducido a 1 mm en 10 PK.
- **[APP] Asimétrico (§32):** el listado de tcpMDT evalúa el vértice como un acuerdo **simétrico de Kv de entrada y T de entrada** a ambos lados (la salida es PK + T1 y la pendiente en 220 sigue la parábola de Kv 1500); Kv 2 y T 2 se muestran en la tabla pero **no cambian las cotas**. **Samuel decidió replicar el listado de tcpMDT** (D-B).
- **[APP] `.RAS`:** 6 columnas (`P`/`C` al final), 8 si hay salida asimétrica (Kv y tangente de salida tras la letra), o 2 (`PK cota`); «Copiar Terreno a Rasante» convierte cada punto del perfil en un vértice (`Eje1.RAS`, 36 vértices); el aviso «ERROR: Solape de … en PK=…» bloquea los acuerdos cuyas tangentes se solapan.
- **[MANUAL]** cota roja = cota de rasante − cota de terreno con signo, **terraplén (+), desmonte (−)** [REF p.307]; no se pudo observar porque *Analizar Puntos en Perfil* muestra el resultado en la ventana externa `Aplitop.Lst.Client` (sin acceso en la sesión).
- **[CÓDIGO]** `RasFile`/`RasDocument`/`RasVertex` (lectura y escritura del `.RAS`, 2/6/8 campos), `Alignment.ZAt` y `ProfilePoint` (terreno del perfil), `ProfileDrawer.DrawLongitudinal` (capas `PERLONG-*`, guitarra), `CadUtil.SetXData/GetXData`, `PlanAxis` (006a).
- **No observado:** definición gráfica, *Rasante Automática* (algoritmo no documentado), *Acuerdo por Punto de Paso*, *Dibujar Rasante* con su guitarra y la cota roja con terreno.

## Usuarios
Ingenieros y delineantes que proyectan viales y pistas: dibujan el perfil del terreno con `ITPERLON`, definen la rasante (por vértices PK/cota con sus acuerdos), la ven sobre el perfil con su cota roja, la listan y la exportan a `.RAS` para los demás módulos.

## Historias
- H1: Como ingeniero quiero **definir una rasante** con vértices (PK, cota) y acuerdos parabólicos o circulares por Kv o radio, sin solapes.
- H2: Como ingeniero quiero **la cota y la pendiente de la rasante en cualquier PK** y **listarla** (vértices, tangencias, intervalos).
- H3: Como ingeniero quiero **ver la rasante sobre el perfil** con su pendiente, sus acuerdos y las filas de cota de rasante y **cota roja** (desmonte/terraplén) en la guitarra.
- H4: Como ingeniero quiero **importar y exportar `.RAS`** y **editar** vértices y acuerdos sin rehacerla.
- H5: Como ingeniero quiero que la rasante **se guarde en el dibujo** para reeditarla y que avise si la deformé.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Grade/`, sin CAD; la rasante es una lista de vértices con su acuerdo)**
- RF-1: EL SISTEMA modelará la rasante como lista de **vértices** (PK, cota, tipo de acuerdo parabólico/circular, Kv o radio, tangente, flecha y, opcionalmente, Kv y tangente de salida) con **PK estrictamente crecientes**, **extremos sin acuerdo** y convertirá de y a `RasDocument` (`.RAS` de 2, 6 u 8 campos, letras `P`/`C`).
- RF-2: EL SISTEMA calculará de cada vértice con acuerdo los tres valores relacionados: dado **Kv** (o **radio**), la tangente y la flecha; dada la **tangente** o la **flecha**, el Kv o el radio: parabólico `T = Kv·|Δi|/2`, `F = T²/(2Kv)`; circular `T = R·tan(θ/2)`, `F ≈ T²/(2R)` [APP §17, §32].
- RF-3: EL SISTEMA evaluará **cota y pendiente** en cualquier PK: rectas, parábolas (simétricas), circulares como parábola de parámetro R entre los puntos de tangencia, y los asimétricos como lo hace el listado de tcpMDT (simétrico con Kv y T de entrada); en un vértice con acuerdo, cota = vértice ∓ flecha; fuera de los extremos se informa del exceso [APP §32; D-B].
- RF-4: EL SISTEMA comprobará los **solapes** (la suma de las tangentes de dos vértices consecutivos no puede superar la distancia entre ellos; en el primero y el último, la tangente no puede superar el tramo), los PK repetidos o decrecientes y los extremos con acuerdo, con el PK y el valor del solape, y avisará de las **pendientes que superan el máximo** configurado (por defecto 12 %, 0 = no comprobar) [APP §17.5; Álvaro RF-5].
- RF-5: EL SISTEMA permitirá **editar** (devolviendo una rasante nueva): insertar un vértice por PK y cota, borrar un vértice interior, mover un vértice (PK y/o cota), cambiar el acuerdo de un vértice por Kv, radio, tangente o flecha, **acuerdo por punto de paso** (el Kv con que la parábola pasa por una cota dada en un PK; derivado, **no observado**), desplazar el PK inicial, desplazar todas las cotas e **invertir** la rasante [REF Rasante §3].
- RF-6: EL SISTEMA **listará** la rasante: vértices, puntos de tangencia, PK a intervalos o a distancias dadas, con las columnas *Tipo, PK, Cota, Kv/Radio, Tangente, Flecha, Pendiente* (como la ventana de tcpMDT) y, si se pasa un terreno, la **cota de terreno y la cota roja** (rasante − terreno; terraplén +, desmonte −) con los máximos de cada una [APP §17.2; MANUAL].
- RF-7: EL SISTEMA construirá una rasante a partir de **vértices PK/cota** (lista de un `.RAS` o de una polilínea sobre el perfil, convirtiendo coordenadas con el origen, la cota de referencia y la exageración del perfil), con un acuerdo por defecto (Kv, tipo y «acuerdo automático» con el Kv máximo que no solapa) y a partir del **terreno** del perfil (*Copiar terreno a rasante*: un vértice por punto del perfil, con desplazamiento de cota) [APP §9, §17].
**CAD (AutoCAD y BricsCAD, una sola fuente)**
- RF-8: `ITPERLON` guardará en datos extendidos de la polilínea del terreno del perfil (`INGEMISUR_TCP`, tipo `PERFIL`) el origen (X, Y), la cota de referencia, la exageración, el PK inicial, la longitud, la altura de texto y el número de filas de la guitarra, para que la rasante se pueda dibujar alineada sin preguntar; un perfil dibujado antes (sin datos) se rechaza con un mensaje que pide volver a dibujarlo (**cambio pequeño en la 016**).
- RF-9: EL SISTEMA ofrecerá `ITRASDEFINIR`, `ITRASEDITAR`, `ITRASLISTAR`, `ITRASIMPORTAR`, `ITRASEXPORTAR`, `ITRASTERRENO` e `ITRASPLANTA`, con cuadros con vista previa, panel «Rasantes» en cinta y menú, `ITAYUDA` y README, en **una transacción por comando** (un solo `U`):
  - `ITRASDEFINIR`: convierte una **polilínea dibujada sobre el perfil** (vértices en pantalla) en rasante con acuerdos por defecto, la dibuja y la guarda (RF-10); admite exportar a `.RAS`.
  - `ITRASIMPORTAR`: dibuja sobre un perfil una rasante leída de un `.RAS`.
  - `ITRASEDITAR`: sobre la rasante designada, la operación de RF-5 elegida en el cuadro (por PK, no gráficamente); redibuja.
  - `ITRASLISTAR`: RF-6 en la línea de comandos y, si se pide, en un fichero de texto; con el terreno del perfil, cota roja.
  - `ITRASEXPORTAR`: escribe la rasante designada en `.RAS`.
  - `ITRASTERRENO`: *Copiar terreno a rasante* (RF-7) sobre el perfil designado.
  - `ITRASPLANTA`: dibuja la rasante como **polilínea 3D sobre un eje de la 006a** a la cota de rasante, con un intervalo de discretización.
- RF-10: EL SISTEMA dibujará la rasante en la capa `PERLONG-RASANTE` (o `<prefijo>-RASANTE`) como **una polilínea** con vértices en los puntos de tangencia y en el muestreo de los acuerdos (tolerancia de flecha 1 mm del dibujo), rótulos opcionales de pendiente por tramo y de PK, cota, Kv, tangente y flecha por vértice, **tramos por encima de la pendiente máxima en rojo**, y añadirá a la guitarra del perfil las filas **COTA RASANTE** y **COTA ROJA** (y PENDIENTE si se pide) en cada PK rotulado del perfil.
- RF-11: EL SISTEMA **guardará la rasante en el dibujo** en datos extendidos propios (`INGEMISUR_TCP`, tipo `RASANTE`: versión, nombre, tipo por defecto, PK inicial, vértices con sus acuerdos y la suma de control de los vértices de la polilínea) de modo que cualquier comando la reconstruya, y **avisará** («Inconsistencia entre los vértices») si la polilínea ya no coincide con sus datos [D-A].
- RF-12: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `Grade`) y dará mensajes claros (perfil sin datos, vértice en un PK repetido, acuerdo que solapa, rasante fuera del perfil, ficheros `.RAS` no válidos, rasante con acuerdos asimétricos «evaluados como en tcpMDT»).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Rasante de 1 000 vértices con acuerdos y 100 000 evaluaciones de cota en ≤ 2 s.
- RNF-3: Sin dependencias nuevas. Precisión: cotas y pendientes del listado de tcpMDT reproducidas a ≤ 1 mm y 1e-6.
- RNF-4: XDATA ≤ 16 KB: máximo 250 vértices guardados en el dibujo (más, se avisa y se guarda solo el `.RAS`).

## Casos límite
Rasante de dos vértices (sin acuerdos); vértices con PK repetido o decrecientes; extremos con Kv; acuerdos que se tocan exactamente (tangentes que suman la distancia); pendiente 0 en un vértice (Δi = 0: acuerdo sin efecto); Kv enorme; vértices fuera del perfil (recortar al intervalo del perfil con aviso); rasante con cotas negativas; perfil con varios terrenos (la cota roja usa el primero); `.RAS` de 2 columnas (sin acuerdos); `.RAS` de 8 campos; acuerdo circular con Δθ muy pequeño; PK de consulta fuera de la rasante; terreno con huecos (NaN).

## Fuera de alcance
*Rasante Automática* (algoritmo no documentado), definición gráfica vértice a vértice con el ratón y *Acuerdo Vertical* gráfico (el ajuste de acuerdos es por PK en un cuadro), conversión a otros formatos (LandXML, *Convertir*), *Revisar Rasante* (editor externo), *Comparar Rasantes*, *Copiar Rasante a Terreno* (`.LON`), *Adaptar a Longitudinal*, rasantes con dos calzadas, acuerdos circulares asimétricos, comprobación de normativa (visibilidad, Kv mínimos) y cálculo de transversales con la rasante (otra función).

## Criterios de finalización
1. **Oráculos de tcpMDT:** `Solera.RAS` (7 vértices, 5 Kv) se reconstruye desde PK, cota y Kv y se escribe idéntico; la evaluación reproduce las cotas del listado (PK 50, 100, 300 y los puntos de tangencia) a 1 mm; `Rasante_circular_asimetrica.RAS` reproduce las 21 filas de la tabla del §32 (circular y asimétrico «como tcpMDT»); `Eje1.RAS` (36 vértices) se obtiene de `Eje1.LON`.
2. **Propiedades:** pendiente continua en los puntos de tangencia (tolerancia 1e-5 en el circular), cota continua, `T`/`F`/`Kv` consistentes en los dos sentidos, invertir dos veces = original, desplazar PK y cotas conmutan, cota roja = rasante − terreno.
3. **Casos construidos:** solape, PK repetido, pendiente máxima, acuerdo por punto de paso, rasante de 2 vértices, extremos con acuerdo, 2/6/8 columnas.
4. En BricsCAD V25: una sonda `ITPRUEBARAS` (definir desde polilínea, importar `.RAS`, editar, listar con cota roja, exportar, terreno, planta, aviso de inconsistencia, perfil sin datos) y un comando con su cuadro; **un solo `U` por comando**.
5. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.

## Decisiones (diseño propio, a aprobar con la spec; D-A y D-B ya las ha tomado Samuel, el 22/11/2026)
- **D-A** Guardado en el dibujo con XDATA propio (`INGEMISUR_TCP`/`RASANTE`) + `.RAS` para interoperar; polilínea sobre el perfil; sin el formato interno de tcpMDT.
- **D-B** El acuerdo asimétrico se evalúa **como el listado de tcpMDT** (simétrico con Kv y T de entrada); Kv 2 y T 2 se leen, se guardan y se escriben en el `.RAS` pero no cambian las cotas. Queda como diferencia anotada hasta poder ver el dibujo de tcpMDT.
- **D-C** El acuerdo circular se evalúa como parábola de parámetro R entre los puntos de tangencia (lo observado); el radio y la tangente se calculan con las fórmulas del círculo.
- **D-D** La rasante lleva **sus propias coordenadas de perfil** mediante los datos del perfil (RF-8); no se leen las coordenadas de la polilínea del terreno.
- **D-E** Cota roja = rasante − terreno; **terraplén positivo, desmonte negativo** (manual); sin observar en la app.
- **D-F** Una sola polilínea de rasante (la «definitiva»): no se dibuja la «previa» de tcpMDT; los vértices sin acuerdo se ven en el `.RAS` y en el listado.
- **D-G** Pendiente máxima por defecto 12 % y solo avisa (Álvaro RF-5).
- **D-H** El «acuerdo automático» pone a cada vértice interior el Kv por defecto reducido hasta que no haya solape (no es *Rasante Automática*).

## Dudas abiertas
Sin comprobar contra tcpMDT: el dibujo real de un acuerdo asimétrico (¿usa Kv 2 y T 2?), el valor exacto del solape (tcpMDT dio 24,972 para R = 5000 entre PK 0 y 100; el cálculo con las fórmulas da 24,997: puede deberse a medir la tangente sobre la rasante y no en horizontal), la cota roja con terreno, *Acuerdo por Punto de Paso* y *Rasante Automática*. No bloquean el núcleo; convendría una observación corta de *Dibujar Rasante* y *Acuerdo por Punto de Paso* sobre un perfil dibujado antes de implementar el dibujo (RF-10) y el punto de paso (RF-5).


---

# Spec interna 006d — Alineaciones tipadas del eje: fija, giratoria y móvil, y su solucionador

**Estado:** Hecha: 006a a 006d (22-23/11/2026) · **Fase:** E1 · **Depende de:** 006a y 006b (eje con rectas, arcos y clotoides, hechas), 020 (`.EJE` con bloque de alineaciones, hecha) · **Estimación:** 10-15 días · **Referencia de Álvaro:** `specs/006-ejes-y-rasantes` (no menciona alineaciones tipadas; solo lectura). **Cuarta y última parte de la 006.**

## Contexto y objetivo
tcpMDT no solo guarda un eje como lista de rectas, arcos y clotoides: cuando el eje «se puede calcular», el `.EJE` conserva al final las **alineaciones** que lo definen (fija, giratoria, móvil…) y el editor *Calcular Alineaciones* **recalcula** los elementos cuando se edita una de ellas (la giratoria y la móvil ajustan las longitudes de sus vecinas para mantener la tangencia). IM-Terra lee y escribe ese bloque como líneas sin interpretar (spec 020) y la 006a/006b lo ignoran al leer un eje. Esta función añade el **modelo de alineaciones tipadas** y su **solucionador** sin CAD (`IMTerra.Core/Axis/`) y comandos `IT…` para AutoCAD y BricsCAD que recalculan, listan, editan, exportan e importan un eje con alineaciones.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§15** (y §33, §31), `04_Formatos_y_configuracion\formato_EJE.md` §2 y §6, `03_Modulos\Alineaciones.md`.
- **[APP] Tipos y campos (§15):** `10` = **Fija 2P1R** (`X1 Y1 X2 Y2 Radio A1 A2 Retranqueo`; radio 0 = recta), `30` = **Giratoria** (`X Y(punto de paso) Radio A1 A2 Distancia`), `20` = **Móvil** (`Radio A1 A2`); el bloque va tras dos líneas en blanco, un registro por línea con **tabuladores** y 6 decimales; el tipo se guarda en el XDATA `MDT` del eje, no en las entidades.
- **[EJEMPLO/APP] Oráculo directo:** `Ejemplo13\resultados\Eje1.EJE` (14 nodos + 9 alineaciones: 5 fijas, 2 giratorias, 1 móvil de radio 400, 1 recta) y `_pruebas\Eje1_recalculado.EJE` (el recálculo de tcpMDT 25 desde las 9 alineaciones, 2 299 bytes): **mismos datos de alineaciones** salvo el `A2` de la primera giratoria (48,323590 frente a 48,319572) y **nodos a ≤ 3 mm y 1e-5 gon** (cálculo numérico/iterativo).
- **[REF] Reglas del manual (`Alineaciones.md` §2):** la **giratoria** (y la retrogiratoria) se apoya en la anterior (siguiente), **pasa por un punto fijo** (o a una distancia de él) y modifica la longitud de la fija; la **móvil** necesita la anterior y la siguiente calculadas, ajusta las longitudes de ambas para que sean tangentes y, si hay dos soluciones, **elige la de desarrollo más corto**; una alineación sin calcular se marca en rojo; la clotoide inicial no puede ser el origen de un eje; mensajes de error exactos («El radio es demasiado pequeño. Valor minimo %0.3lf», «La clotoide no existe (intersectan las dos curvas circulares)», «Giratoria sin solución», «La alineación giratoria ha perdido el punto de paso», «Móvil sin solución (radio demasiado pequeño)», «Móvil sin solución (solape)», «Solape en las clotoides.»).
- **[REF/MSG] Edición:** editar un eje con las órdenes de *Ejes* **elimina** las alineaciones tipadas: «El eje tiene asociadas alinaciones fijas, móviles, etc. Si continua con la edición, se eliminaran estas alineaciones» [ejes.msg 29,1].
- **[CÓDIGO]** `EjeFile`/`EjeDocument`/`EjeAlignment` (`Code` y `RawLine`; conserva el bloque tal cual), `PlanAxis`/`AxisElement` (rectas, arcos y clotoides: 006a y 006b), `AxisClothoid.Insert` (centro con dos paralelas), `AxisService` (polilínea con datos versión 1 y 2), `AxisChecksum`.
- **No observado:** acopladas, retroacopladas, retrogiratoria, *Móvil Especial*, enlace, *Fija 3P*, *Fija C+R+Az*, el significado exacto de `P1`/`P2` y del retranqueo en una fija con arco y clotoides, el segundo real de la giratoria, el algoritmo de las dos soluciones de la móvil y el valor `n` del XDATA `MDT`.

## Usuarios
Ingenieros que reciben o preparan ejes de tcpMDT con alineaciones y necesitan **recalcularlos** (cambiar un radio, un parámetro o un punto de paso) sin el editor de Aplitop, o comprobar un `.EJE` con sus alineaciones.

## Historias
- H1: Como ingeniero quiero **abrir un `.EJE` con sus alineaciones** y ver cada una (tipo, radio, A1, A2, puntos) junto al eje que resulta.
- H2: Como ingeniero quiero **recalcular el eje** tras cambiar una alineación (el solucionador ajusta fija, giratoria y móvil) y obtener los mismos nodos que tcpMDT.
- H3: Como ingeniero quiero **exportar** el eje recalculado a `.EJE` con su bloque de alineaciones y **dibujarlo** con sus alineaciones guardadas en el dibujo.
- H4: Como ingeniero quiero **editar una alineación** concreta (por número y campos) y recalcular.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Axis/`, sin CAD)**
- RF-1: EL SISTEMA modelará las **alineaciones tipadas** (`AxisAlignment`: fija 2P1R, giratoria y móvil, con los campos de cada una) y las convertirá de y a las líneas del bloque del `.EJE` (códigos 10, 30 y 20, orden de campos observado, tabuladores, 6 decimales): **leer y reescribir el bloque de `Ejemplo13\resultados\Eje1.EJE` da un texto idéntico** [APP §15; formato_EJE §6].
- RF-2: EL SISTEMA calculará los elementos de una **alineación fija 2P1R** (recta si el radio es 0; si no, arco por los puntos, con las clotoides de entrada A1 y de salida A2 y el retranqueo cuando los haya) y su longitud inicial [REF p.140-142; APP §15].
- RF-3: EL SISTEMA calculará una **giratoria**: arco de radio R con clotoides A1 y A2 que **pasa por el punto dado** (o a la distancia indicada) y es **tangente a la fija anterior**, ajustando la longitud de ésta [REF p.140-142].
- RF-4: EL SISTEMA calculará una **móvil**: arco de radio R con clotoides A1 y A2 **tangente a la anterior y a la siguiente**, ajustando las longitudes de ambas; con dos soluciones elige la de **desarrollo más corto** [REF p.140-142].
- RF-5: EL SISTEMA **recalculará un eje** completo desde su lista de alineaciones (en orden, con las dependencias de cada tipo), devolverá un `PlanAxis` de rectas, arcos y clotoides continuo en azimut y posición (1e-4 gon y 1 mm) y **reproducirá los nodos de `Eje1_recalculado.EJE` y de `Ejemplo13\resultados\Eje1.EJE` a ≤ 5 mm y 1e-4 gon** [APP §15.3].
- RF-6: SI una alineación no se puede calcular, EL SISTEMA marcará cuál (número y tipo) y dará el mensaje de tcpMDT que corresponda (radio demasiado pequeño con el valor mínimo, giratoria o móvil sin solución, solape de clotoides, punto de paso perdido) sin devolver un eje parcial [REF; MSG alin.msg 26].
- RF-7: EL SISTEMA **leerá un `.EJE` con alineaciones** conservándolas en el modelo (`AxisEje` ya no las ignora con un aviso) y **escribirá** el `.EJE` con los nodos recalculados y el bloque, con la cabecera `* categoría velocidad 0` [020; APP §15.3].
- RF-8: AL aplicar a un eje con alineaciones una edición de *Ejes* (`ITEJECLOTOIDE`, `ITEJERECTA`), EL SISTEMA **eliminará las alineaciones** y lo avisará con el texto de tcpMDT (se conserva la geometría) [MSG ejes.msg 29,1].

**CAD (comunes a AutoCAD y BricsCAD; fuentes compartidas)**
- RF-9: EL SISTEMA ofrecerá **`ITALINCALCULAR`** (recalcula un eje con alineaciones, de un `.EJE` o del eje del dibujo, y lo redibuja), **`ITALINLISTAR`** (alineaciones y elementos resultantes, por la línea de comandos y, si se pide, a un fichero), **`ITALINEDITAR`** (una alineación por número: tipo, radio, A1, A2, puntos, retranqueo o distancia; recalcula), **`ITALINEXPORTAR`** e **`ITALINIMPORTAR`** (`.EJE` con alineaciones), con cuadros de opciones **con vista previa**, panel «Alineaciones» de la cinta y el menú, `ITAYUDA` y README; una transacción por comando.
- RF-10: EL SISTEMA **guardará las alineaciones en el dibujo** en los datos extendidos del eje (`INGEMISUR_TCP`/`EJE`, versión 3: nombre, PK inicial, velocidad, categoría, **lista de alineaciones**) y **recalculará los elementos al cargar**; la polilínea lleva las clotoides discretizadas (1 m) y una suma de control: si se deforma, avisará «Inconsistencia entre los vértices» y usará los datos guardados. Los ejes de las versiones 1 y 2 se leen igual [006a RF-10; 006b RF-10].
- RF-11: EL SISTEMA guardará las opciones en `config.xml` (sección opcional `Axis`, subsección de alineaciones) y dará mensajes claros (ficheros sin alineaciones, número de alineación inexistente, alineación sin calcular, tipos no soportados).

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Recalcular un eje de 200 alineaciones en ≤ 2 s.
- RNF-3: Sin dependencias nuevas. Precisión: nodos del oráculo a ≤ 5 mm y 1e-4 gon (tcpMDT difiere de sí mismo en ≈ 3 mm y 1e-5 gon).
- RNF-4: XDATA ≤ 16 KB: máximo 150 alineaciones guardadas en el dibujo (más, se avisa y se exporta el `.EJE`).

## Casos límite
Eje con una sola alineación; fija que acaba exactamente donde empieza la siguiente; giratoria entre dos rectas (sin solución: «con dos rectas consecutivas no se calcula giratoria»); móvil sin vecinas calculadas; móvil con dos soluciones; radio menor que el mínimo; solape de clotoides; punto de paso que queda fuera; radios de signo contrario; fija recta (radio 0) con retranqueo; alineaciones con valores vacíos (centinela del XDATA `MDT`, no se importa); bloque con códigos desconocidos (se conservan sin interpretar); `.EJE` sin bloque (eje de elementos: no hay alineaciones que recalcular); `-0.000000`; PK inicial ≠ 0.

## Fuera de alcance
Acopladas, retroacopladas, retrogiratoria, *Móvil Especial*, enlace, *Fija 3P* y *Fija C+R+Az* (no observadas en tcpMDT), el **editor tabular** «Calcular Alineaciones» con su pestaña del eje, los **14 procedimientos de dibujo de elementos sueltos** (*Dibujar Alineaciones*: recta aislada, curva por tres puntos, clotoide entre curvas…), agrupar/desagrupar/partir/unir/copiar/girar elementos, la librería de alineaciones, *Parámetros de la Instrucción* y la normativa (A1 A2 mínimos, peraltes), la clotoide entre dos curvas y el XDATA `MDT` de tcpMDT (no decodificado).

## Criterios de finalización
1. **Oráculos de tcpMDT:** `Ejemplo13\resultados\Eje1.EJE` (14 nodos y 9 alineaciones) se lee y su bloque se reescribe idéntico; recalculado desde las 9 alineaciones da los nodos del original y de `_pruebas\Eje1_recalculado.EJE` a ≤ 5 mm y 1e-4 gon, y los `A2` de las giratorias dentro de 0,01.
2. **Propiedades:** continuidad de posición (1 mm) y azimut (1e-4 gon) entre elementos; la giratoria pasa por su punto (1 mm); la móvil es tangente a sus vecinas; elegir el desarrollo más corto; recalcular dos veces da lo mismo.
3. **Casos construidos:** móvil con dos soluciones, sin solución por radio y por solape, giratoria sin solución, punto de paso perdido, fija con retranqueo, eje con una alineación.
4. En BricsCAD V25: una sonda `ITPRUEBAALIN` (importar, recalcular, listar, editar una alineación, exportar, aviso de inconsistencia, errores) y un comando con su cuadro; **un solo `U` por comando**.
5. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.

## Decisiones (diseño propio, a aprobar con la spec; D-A y D-B las ha tomado Samuel, el 22/11/2026)
- **D-A** Alcance del solucionador: **fija 2P1R, giratoria y móvil** (las tres con oráculo); sin acopladas, retroacopladas ni enlace.
- **D-B** Comandos: recalcular, listar, editar una alineación, exportar e importar; **sin editor tabular**.
- **D-C** El eje con alineaciones se guarda en el dibujo con las **alineaciones** en datos extendidos (versión 3) y los elementos se **recalculan al cargar** (el cálculo es determinista): evita guardar 30 bytes por elemento y mantiene los dos modelos coherentes.
- **D-D** Tolerancia de validación 5 mm y 1e-4 gon: el propio tcpMDT difiere de sí mismo en ≈ 3 mm (cálculo iterativo); no se exige igualdad exacta.
- **D-E** El solucionador se programa con las **ecuaciones geométricas** de cada tipo y se **deduce y valida con el oráculo**; no se intenta reproducir el algoritmo iterativo de tcpMDT paso a paso.
- **D-F** Al editar con *Ejes* se eliminan las alineaciones (como tcpMDT) y se avisa.

## Dudas abiertas
Sin comprobar contra tcpMDT: el significado exacto de `P1` y `P2` en una fija con arco y clotoides (parece que `P1` es el inicio del arco y `P2` un punto fijo de la alineación; el oráculo lo fija), el retranqueo, el segundo real de la giratoria, la distancia al punto de paso, la elección de la solución de la móvil y los 3 reales finales del XDATA `MDT`. Antes de implementar la giratoria y la móvil conviene **analizar numéricamente** el oráculo (las 9 alineaciones frente a los 14 nodos) y, si queda ambigüedad, una observación corta de la edición de una giratoria en el editor de tcpMDT.
