# Spec 008 — Cubicación entre superficies (desmonte y terraplén)

**Estado:** Hecha (20/11/2026)

## Contexto y objetivo
Calcular el volumen de desmonte y de terraplén entre dos superficies (el terreno y un proyecto, o dos levantamientos) para mediciones de obra, certificaciones y avance de explotación, con **los mismos resultados que tcpMDT 25** en el método de mallas, de modo que el gabinete pueda sustituir su *Diferencia de Mallas* / *Diferencia de Superficies* y contrastar cifras.

Lo que se sabe de tcpMDT 25 (observado y reproducido con el núcleo de IM-Terra; ver `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` §11 y §19): cubica **por mallas** —cuadrados de cuatro nodos contiguos, solo si los cuatro tienen cota en las dos superficies, con la cota media de los cuatro nodos—, descarta las diferencias menores que una mínima (0,010 m) y da siete valores (desmonte, terraplén, diferencia, tierra vegetal y tres áreas). Con las mallas de 0,5 m de `Ejemplo03` esa regla reproduce **exactamente** sus volúmenes y áreas; con los `.SUP` y celda de 1 m reproduce exacto el desmonte y se queda a un 0,04 % en el terraplén (celdas del borde sin determinar). Sus opciones (factores y volúmenes iniciales, filtro de cotas, contorno, tierra vegetal, capas de volúmenes y zonas) y sus salidas (informe, mapa de celdas coloreadas, detalle celda a celda) son las del alcance de esta spec.

Esta spec añade al núcleo (`IMTerra.Core`, sin CAD) el cálculo por mallas y por triangulación exacta, y al CAD un comando que lo ejecuta, informa y dibuja el mapa de celdas.

## Usuarios / actores
Ingenieros y topógrafos del gabinete que miden movimientos de tierras, certifican obra o controlan el avance de una explotación; la persona que valida los resultados contra tcpMDT; los desarrolladores de las specs de cubicación por perfiles, segmentos y parcelas, que reutilizarán el cálculo.

## Historias de usuario
- H1: Como técnico quiero el volumen de desmonte y de terraplén entre dos superficies, en todo el solape o en una zona que designo.
- H2: Como técnico quiero que el resultado coincida con el de tcpMDT para poder cotejar certificaciones.
- H3: Como técnico quiero ver dónde hay desmonte y dónde terraplén (mapa de celdas coloreadas).
- H4: Como técnico quiero un informe con los datos del cálculo y su detalle celda a celda para adjuntarlo a una certificación.
- H5: Como técnico quiero aplicar esponjamiento o compactación, descontar tierra vegetal y limitar el cálculo por zona o por rango de cotas.
- H6: Como técnico quiero un cálculo exacto sobre triangulaciones cuando no me haga falta cuadrar con tcpMDT.
- H7: Como técnico quiero repartir el volumen por estratos y por zonas identificadas.

## Requisitos funcionales
**Cálculo**
- RF-1: CUANDO se elijan dos superficies, EL SISTEMA calculará el volumen de desmonte, el de terraplén, su diferencia (desmonte menos terraplén), el de tierra vegetal, el área en desmonte, el área en terraplén y el área sin volumen; es desmonte donde la primera superficie queda por encima de la segunda y terraplén donde queda por debajo.
- RF-2: EL SISTEMA admitirá como superficies cualquiera que IM-Terra sepa leer (superficies `.SUP`, mallas `.MDE`/ASC, LandXML y superficies de curvas de nivel), desde fichero o desde el dibujo.
- RF-3: DONDE el método sea «mallas», EL SISTEMA dividirá la zona común en celdas de cuatro nodos contiguos, evaluará una celda solo si sus cuatro nodos tienen cota en las dos superficies y tomará como cota de la celda en cada superficie la media de las cotas de sus cuatro nodos.
- RF-4: DONDE ambas superficies sean mallas con la misma cuadrícula, EL SISTEMA usará los nodos de esas mallas sin remuestrear; SI las celdas de las mallas difieren, ENTONCES EL SISTEMA pedirá con qué tamaño de celda calcular.
- RF-5: DONDE una superficie no sea una malla, EL SISTEMA obtendrá las cotas de los nodos sobre una cuadrícula con la dimensión de celda indicada, con los nodos en las coordenadas que son múltiplos de la dimensión de celda; entre dos triangulaciones, las celdas del borde con solo algunos nodos dentro de la zona común cuentan también con su área recortada a ella y la media de las cotas de sus nodos válidos (opción activa por defecto).
- RF-6: EL SISTEMA clasificará una celda como «sin volumen» si el valor absoluto de la diferencia de cotas es menor que la diferencia mínima (0,010 m por defecto, configurable) y, si no, como desmonte o terraplén con volumen igual a esa diferencia por el área de la celda.
- RF-7: DONDE ambas superficies sean triangulaciones y se elija el método «triangulación exacta», EL SISTEMA calculará el volumen de desmonte y de terraplén como la integral exacta de la diferencia de cotas sobre la zona común, y el área en desmonte y en terraplén como las áreas en planta donde la diferencia es positiva y negativa.
- RF-8: SI se pide la triangulación exacta con una superficie que no es una triangulación, ENTONCES EL SISTEMA lo indicará y propondrá el método de mallas.

**Opciones**
- RF-9: EL SISTEMA aplicará el factor multiplicador de desmonte y el de terraplén (1,000 por defecto: esponjamiento y compactación) al volumen calculado y sumará después los volúmenes iniciales de desmonte y de terraplén (0 por defecto): volumen final = volumen calculado × factor + volumen inicial; las áreas no cambian.
- RF-10: CUANDO se designe un contorno (una o varias polilíneas cerradas, o las de unas capas, con islas que se restan), EL SISTEMA limitará el cálculo a las celdas que tengan sus cuatro nodos dentro del contorno (los nodos dentro de un número par de anillos quedan fuera).
- RF-11: CUANDO se indique un filtro de cotas (mínima y máxima), EL SISTEMA evaluará una celda solo si las cotas de sus cuatro nodos en la primera superficie están dentro del rango.
- RF-12: DONDE haya contorno y se indique un espesor de tierra vegetal, EL SISTEMA calculará la diferencia de cada celda con la primera superficie bajada ese espesor y dará como volumen de tierra vegetal el espesor por el área evaluada.
- RF-13: DONDE se definan capas de volúmenes (una lista para el desmonte y otra para el terraplén, con nombre y espesor cada una), EL SISTEMA desglosará los volúmenes por capa y exigirá una dimensión de celda mayor que 0 *(reparto exacto entre capas: ver dudas)*.
- RF-14: DONDE se pida identificar zonas, EL SISTEMA agrupará las celdas con volumen en zonas conexas (4 vecinas; con la opción de separar, solo del mismo tipo), las ordenará por área decreciente con un identificador (prefijo y número desde 1), dibujará el contorno de cada una en una capa propia con una tabla de desmonte, terraplén y neto (solo el tipo que corresponda al separar) e ignorará las de área menor que el mínimo indicado (en m²) avisando de cuántas descarta.

**Salidas**
- RF-15: EL SISTEMA presentará un informe con los siete valores, el método, la dimensión de celda, los parámetros usados, las superficies y la fecha, y lo podrá guardar como texto y como CSV.
- RF-16: EL SISTEMA podrá guardar el detalle celda a celda en un CSV con el centro de la celda (X, Y), las cotas en cada superficie, la diferencia y los volúmenes de desmonte y de terraplén.
- RF-17: CUANDO se pida dibujar los volúmenes, EL SISTEMA dibujará una cara 3D por celda con volumen, de desmonte y de terraplén en capas distintas (por defecto `VOLUMEN_DES` y `VOLUMEN_TER`, configurables), con los vértices en los nodos y la cota de la segunda superficie, coloreadas según cinco clases iguales de la diferencia absoluta entre 0 y el máximo de cada tipo y con su leyenda (marco, título, rangos y cuadrados de color), con opciones para dibujar también las celdas sin volumen y para limpiar las capas antes de dibujar.

**Comando de CAD**
- RF-18: EL SISTEMA ofrecerá un comando de CAD que pida las dos superficies, muestre las opciones en un diálogo con vista previa que recuerde lo elegido, calcule, muestre el informe y dibuje el mapa si se pide, con una sola fuente para AutoCAD y BricsCAD.
- RF-19: MIENTRAS el cálculo se esté ejecutando, EL SISTEMA mostrará su progreso y permitirá cancelarlo.

**Errores**
- RF-20: SI las superficies no tienen zona común (o la zona común queda vacía por el contorno o el filtro), ENTONCES EL SISTEMA lo indicará y no calculará.
- RF-21: SI se elige la misma superficie dos veces, ENTONCES EL SISTEMA lo indicará y no calculará.
- RF-22: SI la dimensión de celda es cero o negativa, o generaría más celdas de las que caben en memoria, ENTONCES EL SISTEMA no calculará e indicará el motivo y la celda mínima admisible.

## Requisitos no funcionales
- Resultados reproducibles: los mismos datos y parámetros dan el mismo resultado.
- Núcleo sin CAD (principio 2), compatible con net46 y net8.0 y sin `ValueTuple` en `src/`; sin dependencias nuevas.
- Rendimiento: las mallas de 0,5 m de `Ejemplo03` (804 × 640 nodos) se cubican en menos de 10 s en el equipo de desarrollo.
- El comando respeta las convenciones del proyecto: entrada en `GeneralCommands.Commands`, botón en la cinta, fila en el README, ayuda `ITAYUDA` y compatibilidad con la capa de plataformas (principio 3).
- No se suben a Git dibujos ni ficheros de tcpMDT: las pruebas leen los ejemplos de una carpeta externa.

## Casos límite
Celdas con dato en una sola superficie o con nodos sin dato; superficies de distinta extensión; mallas con celdas de distinto tamaño o desfasadas; diferencia mínima 0; factores 0 o negativos; diferencias de cota exactamente iguales a la mínima; contorno con islas, con autointersecciones, parcialmente fuera del solape o más pequeño que una celda; filtro de cotas con mínima mayor que la máxima; superficies de curvas de nivel sin modelo digital; dimensión de celda muy pequeña (memoria); resultado con una sola clase (solo desmonte o solo terraplén); coordenadas UTM grandes (precisión numérica).

## Fuera de alcance
- Cubicación por perfiles transversales, por segmentos de obra lineal, por parcelas y de acopios; certificación rápida y obra ejecutada; diagrama de masas; unidades de obra y presupuestos.
- Leer o escribir el fichero `.MT` de movimientos de tierras de tcpMDT (formato no documentado) y los listados por el motor de listados de Aplitop.
- Rellenar huecos, regenerar o editar superficies y mallas; escritura de `.SUP` (spec 005).
- Corrección por curvatura, método de prismatoides y áreas medias (son de la cubicación por perfiles).

## Criterios de finalización
1. **Mallas** (`Ejemplo03\Resultados\*.MDE`, celda 0,5 m, parámetros por defecto): desmonte **1 162,234 m³** y terraplén **15 874,731 m³** (tolerancia 0,01 m³ por la precisión `float32` de las mallas) y áreas **742,750 / 5 018,250 / 57 151,250 m²** exactas.
2. **Superficies** (`Ejemplo03\*.SUP`; `Funciones_probadas.md` §11 y §19.6): con celda de 1 m desmonte **1 161,985 m³** y área en desmonte **774,000 m²** exactos y terraplén **15 876,455 m³** con un error menor de 0,01 %; con celdas de 0,5 y 2 m, desmonte y terraplén a menos de 0,01 % de los de tcpMDT (1 162,922 / 15 877,727 y 1 164,494 / 15 874,705) y el área total igual a la zona común (63 408 m²).
3. **Opciones** con las mallas de `Ejemplo03` (`Funciones_probadas.md` §19.5): factores 2/0,5 e iniciales 100/50 → 2 424,469 y 7 987,365 m³; filtro de cotas 350-360 → terraplén 4 120,201 m³ y áreas 742,750 / 1 654,000 / 15 888,500; contorno de ejemplo → desmonte 519,312 m³ (exacto) y terraplén 11 657,001 m³ y áreas 430,750 / 3 407,250 / 6 057,250 (exactos); con tierra vegetal 0,3 → desmonte 400,607 m³, terraplén 14 506,924 m³ y tierra vegetal 2 968,575 m³.
4. **Casos analíticos** (prisma, cuña y plano inclinado sobre plano) con un error menor de 0,1 % con los dos métodos, en `CoreTests`.
5. El comando se prueba en BricsCAD V25 con `Ejemplo03`: informe con los siete valores y mapa de **2 971** caras de desmonte y **20 073** de terraplén (celda 0,5 m); y lo prueba Álvaro en AutoCAD.
6. `CoreTests` en verde con las pruebas nuevas y sin referencias a ningún CAD en el núcleo; README e `ITAYUDA` actualizados.

## Dudas abiertas
*Cerradas el 20/11/2026 por medición: zonas (conexas, por área decreciente, «ignorar» por área en m²), filtro de cotas (solo la primera superficie, límites incluidos), alineación de la cuadrícula (múltiplos de la celda), borde del contorno de designación (cuatro nodos dentro) y celdas del borde de la superficie (área recortada y media de los nodos válidos): `Funciones_probadas.md` §19.5 y §19.6.*
- [NECESITA ACLARACIÓN: reparto del volumen entre las capas de volúmenes (RF-13). tcpMDT no lo muestra (solo sale por su listado externo); se implementa con «Separación» = profundidad acumulada, marcado como no verificado.]
- [NECESITA ACLARACIÓN: nombre del comando de CAD (propuesto `ITVOLUMEN`) y si la diferencia exactamente igual a la mínima cuenta como volumen (no medible con mallas `float`; se deja estricta).] *La paleta y la leyenda por defecto quedaron medidas el 20/11/2026 (`Funciones_probadas.md` §19.8).*
