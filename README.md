# IM-Terra

Complemento de CAD para AutoCAD (2018 a 2024 hoy; el objetivo son todas las versiones con API .NET, ZWCAD y BricsCAD: [docs/plataformas.md](docs/plataformas.md)) que reproduce, poco a poco, las tareas habituales de tcpMDT
sin depender de la llave USB. Lee directamente los ficheros de tcpMDT (`.SUP`, `.MDE`, `.PUN`) para
poder seguir trabajando con los proyectos existentes.

## Instalación

**IM-Terra** (Ingeniería Minera-Terra) es el nombre conjunto para INGEMISUR SL e IMGA SLP. Los comandos siguen empezando por `IT`.

**Puestos de trabajo (gabinete):**

1. Obtener el paquete `IMTerra-x.y.z.zip` (carpeta de red de IM-Terra o la release de GitHub) y extraer todo su contenido.
2. Doble clic en `Instalar IM-Terra.cmd` (no necesita administrador; con AutoCAD abierto también funciona, se carga al reiniciarlo).
3. Abrir AutoCAD: aparece la pestaña **IM-Terra** en la cinta. `ITAYUDA` lista los comandos.

A partir de ahí, **cada vez que se abre AutoCAD** IM-Terra comprueba en segundo plano si hay una versión nueva y ofrece instalarla
(`ITACTUALIZAR` lo hace cuando se quiera). Cómo publicar versiones: [docs/DESPLIEGUE.md](docs/DESPLIEGUE.md).
No hay licencia ni llave: se puede instalar en todos los puestos.

**Desarrollo:**

```bash
powershell -ExecutionPolicy Bypass -File deploy/instalar.ps1
```

Compila e instala en `%APPDATA%\Autodesk\ApplicationPlugins\IMTerra.bundle` (retira los paquetes anteriores `IngemisurTerra.bundle` e `IngemisurTcp.bundle`;
la configuración de aquellos se sigue leyendo). Trabajo en equipo con Git y GitHub: [docs/GITHUB.md](docs/GITHUB.md).

Requisitos para compilar: .NET SDK 6 o superior y AutoCAD 2018 instalado (se usan sus DLL de referencia).
Para compilar contra otra versión: `dotnet build src/IMTerra -c Release -p:AcadDir="C:\Program Files\Autodesk\AutoCAD 2024"`.
AutoCAD 2025 y posteriores usan .NET 8 y necesitarían un proyecto aparte.

## Comandos

| Panel | Comando | Función | Equivalente tcpMDT |
|---|---|---|---|
| Puntos | `ITPUNIMP` | Importar puntos de texto/CSV: asignación de cada columna (Nombre, X, Y, Z, Código, Ignorar), separador, coma decimal, líneas de cabecera, vista previa, capa, atributos visibles, 2D/3D, añadir, reemplazar o **mezclar** (solo entran los puntos con nombre y coordenadas nuevos; informa los descartados) | Puntos > Importar |
| | `ITPUNEXP` | Exportar puntos, vértices de polilíneas, bloques, textos... eligiendo campos, orden, separador, decimales y cabecera | Puntos > Exportar |
| | `ITPUNINS` | Insertar puntos en pantalla (cota de la superficie actual o tecleada) | Puntos > Insertar |
| | `ITPUNCONV` | Convertir entidades en puntos (bloques, puntos, polilíneas, líneas, caras 3D, círculos, textos con cota) | Convertir > Entidades / Vértices de polilínea |
| | `ITPUNVIS` | Visibilidad de nombre / cota / código y altura de texto | Puntos > Visibilidad |
| | `ITPUNINFO` | Rango de coordenadas, cotas extremas, códigos, nombres repetidos | Puntos > Información |
| | `ITPUNLIST` | Listado de puntos (nombre, X, Y, Z, código), ordenado por nombre, en una ventana, en una tabla del dibujo (nativa, con respaldo de textos y líneas), en CSV para Excel o en un listado de texto de ancho fijo idéntico al de tcpMDT | Puntos > Listar, Rotular Puntos |
| | `ITPUNCOD` | Dibujo a partir de códigos de punto con la BDC de tcpMDT (fichero `.BDC`): polilíneas por código (` I` inicio, ` F` fin, ` C` cierre; sin sufijos, una por código; prefijos `1CAMINO`), arcos (`CI`, `CC`, `CF`, `CP`) y bloques (escala = factor de la BDC × escala/1000), con «Borrar capas» y un informe de los códigos sin definición. También como casilla «Dibujar por códigos» de `ITPUNIMP` | Puntos > Dibujar a partir de Códigos |
| | `ITPUNCOTA` | Cambiar la cota de los puntos seleccionados: absoluta, relativa (se suma un valor) o la de la superficie actual (un punto fuera de ella no cambia) | Edición de puntos > Cota |
| | `ITPUNCODIGO` | Añadir un código al primero o último lugar del de cada punto (con separador, `ALB` → `ALB,PT`), quitar una de sus partes o sustituir el código completo | Edición de puntos > Código |
| | `ITPUNCAPA` | Cambiar de capa los puntos: a la capa de su código (el primer componente antes de coma o espacio; se crean las capas) o a una elegida | Edición de puntos > Capa |
| | `ITPUNNIVEL` | Cambiar el nivel de los puntos (0 por defecto, 1 relleno, 2 rotura, 3 información, 4 replanteo; se guarda en la XData del punto) | Edición de puntos > Nivel |
| | `ITPUNGRUPO` | Grupos de puntos (se guardan en el dibujo, en el diccionario `ITCP_GRUPOS`): crear, editar con números y rangos (`5-35, 40`), borrar y listar | Edición de puntos > Grupos |
| | `ITPUNRENUM` | Renumerar un rango: respetando los saltos (nuevo = inicial nuevo + viejo − inicial) o correlativo con incremento; no aplica nada si repitiera nombres; actualiza los grupos | Edición de puntos > Renumerar |
| | `ITPUNFILTRO` | Eliminar o cambiar de capa los puntos más cercanos que una distancia mínima (planta o 3D); de cada grupo de cercanos se conserva el de menor número | Edición de puntos > Filtrar |
| | `ITPUNGIRAR` | Girar puntos en **gradianes y sentido horario** alrededor de unas coordenadas o de un punto (absoluto, o relativo con ángulo de referencia) | Edición de puntos > Girar |
| | `ITPUNTRASL` | Trasladar puntos con un desplazamiento (relativo) o de un origen a un destino (absoluto); por defecto solo en planta | Edición de puntos > Trasladar |
| | `ITPUNINTERP` | Interpolar puntos entre dos puntos: por número (el método observado en tcpMDT), distancia, incrementos, cota o coordenadas designadas | Edición de puntos > Interpolar |
| | `ITPUNREJILLA` | Crear puntos en una rejilla rectangular o triangular entre dos esquinas (el borde lejano no entra; numeración por filas o en zigzag; cota constante o de la superficie) | Edición de puntos > Rejilla |
| | `ITPUNPEND` | Crear puntos en pendiente a partir de un punto: la primera coordenada marca la dirección en que sube la pendiente en % | Edición de puntos > En pendiente |
| | `ITPUNCOMP` | Comparar las cotas de los puntos con la superficie actual: tabla Núm., X, Y, Z, Cota Sup. y Z − CS, con resumen y CSV | Edición de puntos > Comparar cotas |
| Superficies | `ITSUPACT` | Superficie actual desde `.SUP` (tcpMDT), LandXML, `.MDE` (malla tcpMDT), GeoTIFF o ASC; se recuerda en el dibujo. Opcionalmente la dibuja (triángulos, líneas, contorno o malla poligonal con paso de celdas). `ITMALLA` queda como alias | Superficies > Superficie actual, Mallas > Importar / Dibujar |
| | `ITSUPCREAR` | Triangular (Delaunay) puntos, curvas de nivel elevadas, polilíneas 3D, caras y textos de cota, con **líneas de rotura** (cada tramo es una arista; los cruces reciben un vértice y se avisan), **contorno**, **islas**, ventana y filtros de longitud. Guarda `.SUP` de tcpMDT 25 o LandXML | Superficies > Crear |
| | `ITSUPGUARDAR` | Guardar la superficie actual como `.SUP` de tcpMDT 25 (se abre con tcpMDT) | Superficies > Guardar .SUP |
| | `ITSUPCONTORNO` | Hallar el contorno de la superficie actual (polilínea 3D cerrada) y sus islas | Superficies > Hallar contorno |
| | `ITSUPEDITAR` | Editar la superficie actual: invertir diagonal, insertar línea, borrar triángulo, líneas y vértices, editar vértice (cota y posición, bloquear cota), incorporar puntos y roturas, cambiar cotas; hasta 10 pasos de deshacer | Superficies > Editar superficie |
| | `ITSUPDIB` | Dibujar superficie: triángulos (caras 3D), líneas o contorno; mallas como malla poligonal | Dibujar superficie |
| | `ITSUPZ` / `ITSUPINFO` / `ITSUPEXP` | Consultar cota, información, exportar LandXML / ASC | |
| Curvado | `ITCURVAR` | Curvas normales y directoras con capas, colores y rango | Curvado > Curvar |
| | `ITETIQ` | Etiquetado automático por separación (extremos o cada N m), automático alineado (en columnas por las líneas de máxima pendiente, del pie a la coronación, y a lo largo del eje de caminos y pistas, calculado entre sus dos bordes; cruces calculados en el núcleo: segundos en planos de varios km²), manual o por líneas de dirección; máscara con aire configurable; máscara de fondo o partiendo la curva; legible u orientado a cota superior; filtro por múltiplos; en automático las etiquetas se desplazan a lo largo de la curva para no tapar cotas ni otros textos | Curvado > Etiquetado |
| | `ITBORRAETIQ` | Borrar etiquetas de curvas, cotas situadas o ambas aunque compartan capa (p. ej. CV-COTAS), designando una zona (ventana, lazo...) o en todo el dibujo; las cotas se borran con su marcador. Los textos numéricos de otros programas se clasifican por su posición (sobre una curva de su cota = etiqueta) | Borrar etiquetas |
| | `ITCOTAS` | Situar cotas de la superficie: en puntos designados (un clic: la cota se lee del terreno), en **Rejilla**, o automáticas en las zonas llanas y en pistas/caminos/bermas detectados en el terreno (**Zona** delimitada por polilínea cerrada, polígono marcado con clics, lazo a mano alzada o ventana, o **Auto** en toda la superficie) con pendiente máxima, radio llano y separación mínima, respetando las cotas existentes; **Pistas**: cotas cada N m a lo largo de ejes dibujados. Las cotas se desplazan un poco (radio configurable) para no quedar en valores exactos (928.00, que ya dan las curvas) ni pisar etiquetas u otros textos; la rejilla admite variación aleatoria | Curvado > Situar cotas |
| Perfiles | `ITPERLON` | Perfil longitudinal de un eje o de varias líneas (apilados), desde la superficie actual **o desde las curvas de nivel del dibujo** cuando no hay MDT (por todos los cruces con las curvas, interpolando entre ellas): exageración vertical, plano de comparación, guitarra (cotas, distancia al origen, parciales), ordenadas, rejilla, 2.ª superficie, exportación CSV. **Sentido** elegible: como la polilínea (de su primer a su último vértice, el criterio por defecto), invertido, desde el extremo más cercano al punto donde se pincha la línea al designarla, o pinchando después el extremo que será el PK 0. **Intersecciones**: los cruces con las demás líneas designadas (otros perfiles, con su nombre) y con las líneas de las capas elegidas (límite de cantera, caminos...) se dibujan como verticales del color de la línea cortada (el de su capa si es PorCapa), rotuladas con la capa y, si se quiere, PK y cota | Longitudinales |
| | `ITPERTRANS` | Transversales (desde superficie o desde curvas de nivel) a intervalo fijo con anchos izquierda/derecha, cuadro en columnas, guitarra, líneas en planta, 2.ª superficie, CSV. Mismo **sentido** elegible (al invertir el eje se cambian izquierda y derecha) y **cruces** con las líneas de las capas elegidas en cada transversal | Transversales |
| | `ITPERLIST` | Listado de un perfil longitudinal `.LON` de tcpMDT (P.K., Cota, Parcial, Pendiente y Código como tcpMDT; Distancia y Desnivel opcionales) en una ventana, en una tabla del dibujo, en CSV o en un listado de texto idéntico al de tcpMDT | Longitudinales > Listar Perfil |
| Volúmenes | `ITVOLUMEN` | **Cubicación entre dos superficies** (desmonte, terraplén, diferencia, tierra vegetal y áreas en desmonte, terraplén y sin volumen). Superficies: la actual o de fichero (`.SUP`, LandXML, `.MDE`, GeoTIFF, ASC). Método de **mallas**, como *Diferencia de Superficies* / *de Mallas* de tcpMDT 25 (celdas de cuatro nodos con la cota media; reproduce sus cifras), con **contorno** con islas, **factores** y **volúmenes iniciales**, **filtro de cotas**, **tierra vegetal**, **capas de volúmenes**, **zonas** identificadas (contorno y tabla) y **mapa** de celdas 3D coloreadas con leyenda; o **triangulación exacta** entre dos TIN. Informe en la línea de comandos y, si se pide, en texto, CSV y detalle celda a celda | Volúmenes > Cubicación |
| Mapas | `ITMAPALT` | **Mapa de alturas**: una malla (o una triangulación convertida en malla) coloreada por celdas con la **cota máxima de los cuatro nodos**; paleta automática de N intervalos o un `.plm` de tcpMDT; caras 3D en `MAPA-ALTURAS` con leyenda, o imagen georreferenciada (TIFF + `.tfw`) | Mapas > Alturas |
| Mapas | `ITMAPPEND` | **Mapa de pendientes** por triángulo (`100·\|∇z\|`): máxima o en una dirección (Norte-Sur, Sur-Norte, Este-Oeste, Oeste-Este o dos puntos) con signo (positiva si el terreno sube), «Ignorar sentido», rango, paletas de positivas y negativas y contornos de zonas (de diseño propio). Los triángulos fuera de la paleta (por ejemplo ≥ 100 %) quedan sin color | Mapas > Pendientes |
| Mapas | `ITMAPDIR` | **Direcciones de pendientes**: 8 sectores de 50 gon (N, NE, E, SE, S, SW, W, NW) por el acimut del descenso; un triángulo horizontal queda sin color | Mapas > Direcciones |
| Mapas | `ITMAPFLE` | **Flechas de pendiente**: bloque `ITCP_FLECHA` en cada triángulo con el giro y el texto (pendiente % con 3 decimales) de tcpMDT; la posición y el tamaño son de diseño propio | Mapas > Flechas |
| Mapas | `ITMAPRUG` | **Rugosidad**: máximo menos mínimo de la ventana 3×3 (igual que el mapa de tcpMDT), como imagen; opcionalmente la malla `.MDE` | Mapas > Rugosidad |
| Mapas | `ITMAPVIS` | **Visibilidad** desde uno o varios puntos (altura del observador, distancia máxima): el algoritmo de `gdal_viewshed` que usa tcpMDT, sobre una malla o sobre un TIN convertido a ráster de 1 m; imagen verde/roja con el área visible y oculta | Mapas > Visibilidad |
| Mapas | `ITLINVIS` | **Línea de visibilidad** entre un observador y destinos: tramos visibles y no visibles en dos colores (método de diseño propio) | Mapas > Línea de visibilidad |
| Mapas | `ITMAPSOMB` | **Sombras**: sombreado de Horn con azimut y altitud solares (1-255, 0 sin dato), como imagen de 8 bits; la luz por fecha y hora no está disponible | Mapas > Sombras |
| Mallas | `ITMALCREAR` | **Crear malla** (`.MDE`) desde la superficie actual (la cota de la superficie en cada nodo, con los nodos en múltiplos de la celda, como tcpMDT), desde puntos o desde curvas (triangulación muestreada: diseño propio); contorno, extrapolar el perímetro y límite de interpolación | Mallas > Crear malla |
| Mallas | `ITMALSUAVIZAR` | **Suavizar**: cada nodo pasa a ser la media de la ventana cuadrada de radio/celda (igual que tcpMDT), con iteraciones y contorno opcional; informa de los vértices modificados | Mallas > Suavizar |
| Mallas | `ITMALHUECOS`, `ITMALPICOS`, `ITMALFILTRAR` | **Rellenar huecos cerrados** (los que tocan el borde no se tocan), **eliminar picos** de un nodo (radio, iteraciones, tolerancia del 5 % del rango por defecto) y **filtrar** por intervalo de cotas o por diferencia con la mediana de las vecinas | Mallas > … |
| Mallas | `ITMALREMUESTREAR`, `ITMALVACIAR`, `ITMALFUSIONAR`, `ITMALDESPLAZAR` | **Remuestrear** (celda y ventana, bilineal), **vaciar** el interior de polilíneas, **fusionar** mallas (en el solape prevalece la última) y **desplazar** en X, Y y Z | Mallas > … |
| Mallas | `ITMALLEER`, `ITMALINFO` | **Leer** una malla de caras 3D del dibujo e **información** (límites, áreas 2D y 3D, nodos con y sin cota, histograma). Solo se escribe `.MDE` | Mallas > Leer del dibujo, Información |
| Curvas | `ITCVGENERALIZAR`, `ITCVFILTRAR` | **Generalizar** (Douglas-Peucker o Visvalingam; la escala del dibujo propone la tolerancia 0,0002 × escala, como tcpMDT) y **filtrar** vértices (Túnel, Punto medio, Segmento interior). Son algoritmos clásicos: el resultado no coincide vértice a vértice con el de tcpMDT | Curvas > Generalizar, Filtrar |
| Curvas | `ITCVSUAVIZAR`, `ITCVDISCRETIZAR` | **Suavizar** con una Catmull-Rom que pasa por los vértices (factor 1 a 10) y **discretizar** rectas y arcos cada intervalo | Curvas > Suavizar, Discretizar |
| Curvas | `ITCVUNIR`, `ITCVPARTIR`, `ITCVRECORTAR` | **Unir** por extremos (tolerancia, vértice intermedio, eliminar extremos, capa y cota; marca en `CV-ERRORES` los de distinta cota), **partir** por una polilínea de referencia y **recortar** por un borde (interior o exterior, corte exacto) | Curvas > Unir, Partir, Recortar |
| Curvas | `ITCVSEPARAR`, `ITCVCOTA`, `ITCVELEVAR`, `ITCVINTERPOLAR` | **Normales y directoras** por capas, **cambiar la cota** (completa, un vértice, interpolada), **elevar** polilíneas a las curvas que cruzan e **interpolar** curvas intermedias por casado de vértices | Curvas > … |
| Transformaciones | `ITTRDEFINIR`, `ITTRPUNTOS`, `ITTRDIBUJO`, `ITTRFICHERO`, `ITPLANAPROY`, `ITPROYAPLANA` | **Sistemas locales** de tcpMDT: calcula por mínimos cuadrados una transformación (traslaciones, Helmert 2D y 3D, afín, proyectiva, Helmert 2D + vertical con o sin pendientes) con pares de puntos de dos ficheros o designados, o por parámetros, con parámetros ± desviación, error medio y residuos; guarda y abre el `.NTR` (estructura del manual de tcpMDT, sin contrastar con los suyos) y un informe HTML o de texto; la aplica a puntos, entidades del dibujo y ficheros; y convierte **planas ↔ proyectadas** con un factor de escala desde un origen. No convierte entre sistemas de referencia (EPSG, NTv2) | Transformaciones > … |
| Ejes | `ITEJE`, `ITEJEINFO`, `ITEJELISTAR`, `ITEJEEXPORTAR`, `ITEJEIMPORTAR`, `ITEJECLOTOIDE`, `ITEJERECTA` | **Eje en planta de rectas y arcos** como el «Convertir polilínea a eje» de tcpMDT: convierte una polilínea (con arcos como bulge) en un eje con PK inicial, azimut en gon, radio con signo y longitud; opcionalmente inserta curvas circulares de radio R entre rectas y avisa de las tangencias rotas (capa `ERROR_EJE`) y de los radios que no caben; lo guarda en el dibujo (polilínea de un vértice por recta o curva con datos propios `INGEMISUR_TCP`, avisa si se deforma) y conserva por defecto la polilínea original; **información** (PK, desplazamiento, azimut y radio de un punto, o el punto de un PK), **listado** de elementos y de puntos por intervalo, y **exportación e importación** de `.EJE` de tcpMDT. **Adaptar a clotoide** (clotoide de entrada, arco y clotoide de salida en un vértice entre dos rectas, con el radio y el parámetro A o la longitud, distintos en la entrada y la salida), **adaptar a recta** y `.EJE` con clotoides (lectura, escritura, PK, punto y proyección sobre clotoides; el eje se guarda en el dibujo con las clotoides discretizadas y sus elementos exactos en los datos); sin clotoide entre dos curvas ni alineaciones tipadas todavía | Ejes > … |
| Alineaciones | `ITALINCALCULAR`, `ITALINLISTAR`, `ITALINEDITAR`, `ITALINIMPORTAR`, `ITALINEXPORTAR` | **Alineaciones tipadas del eje** como las de «Calcular Alineaciones» de tcpMDT: **fija 2P1R** (recta o circunferencia por dos puntos y radio, con clotoides de entrada y salida), **giratoria** (circunferencia tangente a la anterior que pasa por un punto de paso; su A2 se calcula) y **móvil** (circunferencia tangente a las dos vecinas, la de menor arco). El solucionador recalcula los elementos (rectas, arcos y clotoides) y se valida con el `.EJE` de tcpMDT de `Ejemplo13` (14 nodos a ≈ 6 mm). Recalcular, listar, editar una alineación por número, importar y exportar `.EJE` con su bloque de alineaciones (códigos 10, 30 y 20); el eje se guarda en el dibujo con sus alineaciones. Sin acopladas, retroacopladas ni enlace; la móvil solo con A1 = A2 = 0 y las clotoides solo contra rectas; sin editor tabular | Alineaciones > … |
| Rasantes | `ITRASDEFINIR`, `ITRASEDITAR`, `ITRASLISTAR`, `ITRASIMPORTAR`, `ITRASEXPORTAR`, `ITRASTERRENO`, `ITRASPLANTA` | **Rasante con acuerdos verticales** sobre el perfil longitudinal (`ITPERLON`) como las de tcpMDT: convierte una polilínea dibujada sobre el perfil en una rasante con PK y cotas reales y acuerdos parabólicos (Kv) o circulares (radio, evaluados como una parábola de parámetro R, como el listado de tcpMDT); el acuerdo asimétrico se evalúa como en el listado de tcpMDT; comprueba solapes, PK y pendiente máxima; **edición por PK** (insertar, borrar, mover, cambiar el acuerdo por Kv, radio, tangente o flecha, punto de paso, desplazar, invertir); **listado** con tangentes, intervalo y **cota roja** (rasante − terreno, terraplén +); **importación y exportación de `.RAS`**; copia del terreno a rasante; rótulos en planta a lo largo de un eje (`ITEJE`). La rasante se guarda en el dibujo (polilínea con datos propios `INGEMISUR_TCP` y aviso si se deforma) y se añaden filas a la guitarra del perfil. Los perfiles dibujados con versiones anteriores hay que volver a dibujarlos | Rasantes > … |
| Secciones | `ITSECPLANTA`, `ITSECDIBUJAR`, `ITSECSUPERFICIE`, `ITSECEXPORTAR` | **Plataforma y taludes**: con el eje (`ITEJE`), la rasante (`ITRASDEFINIR`) y la superficie actual calcula, por PK, la sección de proyecto como el terreno modificado de tcpMDT: plataforma por vectores (carril, arcén y berma; peralte y sobreancho de los .PER y .SOB interpolados por PK, o bombeo fijo), subrasante bajo el firme, pie de firme y talud de desmonte o terraplén hasta cortar el terreno (tabla de taludes por altura; los valores por defecto son los del ejemplo Solera). Dibuja líneas 3D por código en planta, las secciones transversales (terreno y proyecto), la superficie de proyecto con caras 3D o exporta un `.TRA` con los códigos de tcpMDT (0, 30, 45, 48, 80, 139, 119, 80,99 y 100), a nivel de firme o de tierra. Avisa de los PK en que el talud no corta el terreno. Reproduce los 92 PK del ejemplo Solera de tcpMDT 25 con una diferencia máxima de 5 mm. Sin cunetas ni tabla de taludes observada en tcpMDT | Plataformas y taludes |
| Peraltes | `ITPERALGEN`, `ITSOBGEN`, `ITPERALLIST`, `ITSOBLIST`, `ITPERALINV` | **Peraltes y sobreanchos** de un eje, como los ficheros de tcpMDT: **genera el `.PER`** con una tabla de peraltes (un `.dat` de tcpMDT o una tabla propia), la velocidad y el bombeo (transiciones de 4·P m centradas en el inicio de cada curva, mesetas de al menos 8 m y tratamiento de curvas próximas, incluido el efecto diábolo) y **el `.SOB`** con la tabla de un vehículo (rampas de 30 m, 25 % dentro de la curva, intersección de rampas solapadas); lista con interpolación, inserta, borra, modifica, desplaza el PK inicial e invierte el peralte. Reproduce byte a byte `solera.PER` y `Solera.SOB` (Turismo y Camión articulado) de tcpMDT 25 y seis ejes de prueba. Sin clotoides (se avisa), solo 80 km/h observado y sin las normas de otros países | Peraltes y sobreanchos |
| Segmentos | `ITSEGDEFINIR`, `ITSEGINFORME`, `ITSEGVERIFICAR`, `ITSEGEXTRAER`, `ITSEGAPOLILINEA`, `ITSEGDEPOLILINEA`, `ITSEGDEPUNTOS`, `ITSEGPERFILES`, `ITSEGREVISAR` | **Segmento de vial propio**: un fichero de texto `.ITSEG` que agrupa por referencia (rutas relativas, para poder moverlo) el eje, la longitudinal, las transversales, la rasante, los peraltes, los sobreanchos y la sección tipo (`.ITSEC`); «Automático» toma los ficheros con el mismo nombre de la carpeta. **Informe** por rango de PK, **verificación** (componentes ausentes, ilegibles, obsoletos o que no cubren el eje), **extraer** un tramo conservando el PK original (recalcula el acuerdo vertical cortado), pasar el segmento a **polilínea 3D** y viceversa, crear un segmento desde un **eje y unos puntos**, dibujar sus **perfiles** y **revisarlo** en un PK. Los comandos de secciones (`ITSEC*`) aceptan un segmento en sus opciones. **No lee ni escribe el `.SEG`/`.SCC` de tcpMDT** (binarios sin descifrar): un `.SEG` existente se rehace con «Automático» sobre sus ficheros. La polilínea 3D tiene su propia regla de vértices (tcpMDT dibuja 533 en Solera con una regla no deducida). Sin marcas viales, gálibo ni bloques por PK | Segmentos |
| Transversales | `ITTRAOBTENER`, `ITTRAVARIASSUP`, `ITTRAVARIOSEJES`, `ITTRALISTAR`, `ITTRAEDITAR`, `ITTRAUNIR`, `ITTRACONCATENAR`, `ITTRARECORTAR`, `ITTRACOMPARAR`, `ITTRACOTASLON`, `ITTRAINSERTARPOL` | **Transversales como fichero `.TRA` de tcpMDT** (spec 034a). **Obtener** corta la superficie con perpendiculares al eje (PK inicial + n × intervalo, intervalo propio en curvas y límites de cada elemento; extremos cortar, repetir o interpolar) y escribe el `.TRA` y el `.tgn`; igual con **varias superficies** (`<superficie>_<eje>.TRA`) o **varios ejes**. **Listar** y **editar** (desplazar PK, eje y cotas, prolongar, invertir, filtrar por distancia —como tcpMDT—, por regresión o por PK; copia `.BAK`), **unir**, **concatenar**, **recortar** con polilíneas, **comparar**, **cotas de longitudinal** e **insertar polilíneas 3D**. Reproduce los ficheros de tcpMDT con ≤ 1,5 mm en 192 de 194 perfiles de Solera; la cota extrapolada de «Interpolar» no es idéntica. **No hace** perfiles esviados, editor gráfico de transversales, dibujo de perfiles ni las guitarras (`.GTR`, binario sin descifrar: spec 035); el resto del menú de ficheros (P3) queda para la spec 034c | Transversales |
| Transversales | `ITTRADIBUJAR`, `ITTRAPLANTA`, `ITTRAPROYPOL`, `ITTRAPROYPUN`, `ITTRAROTULAR`, `ITTRABUSCAR`, `ITTRABORRAR` | **Dibujo de transversales** (spec 034b). **Dibujar** un `.TRA` en una **matriz** de perfiles (por columnas, de arriba abajo; celda y paso como tcpMDT) con título y escala, `P.K.= … - Perfil nº`, `Zt=`, terreno, eje y **guitarra** de distancias, cotas y códigos (una marca por vértice o a intervalo), con cotas, distancias y pendientes sobre el perfil, círculos, líneas de referencia, rejilla o regla, sentido invertido y textos agrupados, y **estilo grabable** (`.ITTDB`). Las capas llevan el prefijo elegido (`PERTRAN` por defecto, como tcpMDT). **Cortes en planta**, **proyectar polilíneas 3D y puntos** sobre los perfiles dibujados, **rotular** distancia y cota, y **buscar y borrar** matrices por su título (la matriz queda vinculada al `.TRA` en el dibujo, por manejadores). Coincide con los dibujos de tcpMDT 25 en entidades, capas y posiciones (≤ 0,01) salvo la rejilla, la regla, los textos agrupados y la distancia parcial (diseño propio), la regla de filas × columnas y el origen automático (propios). **No hace** dibujar en fases, añadir perfiles, esviados, formato de hoja ni actualización automática; proyectar puntos solo se comprobó con casos construidos | Transversales |
| Transversales | `ITTRACONVLON`, `ITTRACONVPUN`, `ITTRACONVSEC`, `ITTRAINTERPOLAR`, `ITTRACONVPLANTA`, `ITTRACONVDIB`, `ITTRAMANUAL` | **Crear transversales** (spec 034c). **Longitudinal a transversales** (un corte por P.K. del intervalo y por vértice del `.LON`; anchuras, pendientes e intervalos), **puntos a transversales** (franja de cada corte medida sobre su perpendicular; códigos `código,número`), **sección sencilla** sobre el terreno natural de un `.TRA` (cota del eje fija o de una rasante, peralte fijo o de un `.PER`, plataforma por anchuras o designada, taludes de desmonte y terraplén), **interpolar cortes** (cota ponderada por el P.K.), **líneas en planta a transversales** (P.K. redondeado a 0,5), **perfiles dibujados a transversales** (matriz de `ITTRADIBUJAR` por su vínculo, aunque esté retocada, o de otro software por capas) y **entrada manual** en una ventana con tabla. Los `.TRA` se escriben sin cabecera y con copia `.BAK`. Reproduce los ficheros de tcpMDT 25 (`lon_a`, `lon_b`, `pun_a`, `sec_a`, `interp_a`, `planta_a`, `manual_a`) a ±1,5 mm salvo dos cortes de planta dibujados a mano (±10 cm). **No hace** el modo manual de perfiles dibujados ni Dibujar/Convertir Cortes (designar puntos uno a uno); rasante, peralte de fichero, plataforma designada y perfiles dibujados de otro software solo se comprobaron con casos construidos | Transversales |
| Hojas | `ITHOJAS`, `ITHOJASNUM`, `ITHOJASBORRAR`, `ITHOJASPRES`, `ITHOJASPARTIR`, `ITHOJASGUARDAR` | **Esquema de hojas** como el módulo Hojas de tcpMDT: dibuja sobre una zona (dos esquinas) o sobre entidades designadas una matriz de marcos con su número (formato, escala, redondeo y prefijo a elegir; solo las hojas por las que pasa alguna entidad), los **renumera** en los tres sentidos (sup. izq.→derecha, sup. izq.→abajo, inf. izq.→arriba) y **borra** hojas. **Crea una presentación por hoja** (papel estándar, ventana encuadrada a la escala del esquema y cajetín opcional), **parte** líneas, polilíneas, arcos y círculos por los bordes de las hojas y **guarda cada hoja en un `.dwg`**. Los marcos llevan datos extendidos propios: no se reconoce un esquema dibujado por tcpMDT | Hojas |
| Utilidades | `ITELEVSUP`, `ITPENDIENTE`, `ITLONGPOL`, `ITCAPASAISLAR`, `ITCAPASLIMPIAR` | **Utilidades de dibujo** de tcpMDT de uso diario: **elevar a la superficie** actual líneas, polilíneas y arcos (las polilíneas 2D y los arcos pasan a polilínea 3D con la cota de cada vértice; los puntos fuera de la superficie conservan su cota y se avisa), **rotular pendiente** (texto en % con un decimal y flecha hacia la cota menor, capas `FLECHAS+` y `FLECHAS-`), **longitud de polilíneas** (listado y rótulo `Pol n / Dist 2D / Dist 3D` en el primer vértice) y **aislar** y **limpiar capas** con listas `.CAP` de tcpMDT (guardar, cargar y designar entidades). Con la superficie de `ITSUPACT` o `ITSUPCREAR` | Utilidades |
| Viales | `ITPISTA` | **Seguir pista**: se marcan puntos sobre la pista; camino de mínimo coste por el MDT, eje recentrado y **ambos bordes** por perfiles transversales (talud, escalón y, si hay ortofoto, cambio de color). Bordes dibujados sólo con arcos tangentes entre sí (como polilínea en modo arco: sin tramos rectos ni esquinas), con sobreancho en curvas; opción de polilínea 3D. Avisa de tramos fuera de pista y no duplica lo ya delineado | — |
| | `ITPISTABORDES` | Bordes a partir de ejes dibujados (propios o del IGN) | — |
| | (opciones de viales) | Con ortofoto, cada vial se clasifica por el color de su plataforma: gris y no muy claro = **asfaltado** (capa de asfaltados), claro u ocre = **tierra**. Los extremos de los bordes se **unen** al borde ya dibujado más cercano (cruces y empalmes) | — |
| | `ITPISTADETECTAR` | Detección automática de pistas en una zona (franjas casi planas en terreno inclinado) con sus bordes | — |
| Infraestructuras | `ITDATOSABIERTOS` | Descarga por WFS INSPIRE, en una zona (polígono, lazo, ventana o polilínea), las **huellas de edificios** y las **parcelas** del Catastro y los **ejes de viales** del IGN; capas configurables, sin duplicar lo ya importado (se reconocen por su identificador). Fuentes: Dirección General del Catastro; © IGN (CC BY 4.0) | — |
| | `ITVEGETACION` | **Árboles** (bloque en cada copa, escalado al radio medido) y **zonas verdes** (contorno, sombreado opcional) a partir del MDS de dron (superficie actual) y la ortofoto: altura sobre el terreno por apertura morfológica, índice de exceso de verde con umbral de Otsu, máximos locales. Usa el bloque de árbol de sus planos y no repite los existentes | — |
| Imágenes | `ITIMGINS` | Insertar varias imágenes con fichero de mundo o GeoTIFF; capa con el nombre del fichero. Las que no tienen georreferencia se colocan una debajo de otra (como IMAGESATTACH de GeoRefImg), una a una o se omiten. Usa el diálogo de archivos de AutoCAD, encuadra directamente las imágenes insertadas y apaga la rejilla de AutoCAD (que se dibuja encima de las imágenes) | Imágenes > Insertar |
| | `ITIMGGEO` | Como **GEOREFIMG**: sitúa (posición, escala y giro) las imágenes ya enlazadas según su fichero de mundo, buscado junto a la imagen (`.tfw`, `.tfwx`, `.jgw`, `.jpw`, `.jpgw`, `.pgw`, `.j2w`, `.gfw`, `.bpw`, `.sdw`, `.eww`, `.wld`, `.w`) o su GeoTIFF. Comprobaciones previas: los ficheros sospechosos (píxel no cuadrado más allá de la tolerancia, imagen volteada, tamaño absurdo) se preguntan; los erróneos se rechazan | — |
| | `ITIMGAUTO` | Como **AGRI**: activa o desactiva la georreferencia automática de las imágenes enlazadas con los comandos de AutoCAD (ENLAZARIMAGEN, ENLAZAR...) al terminar el comando; se recuerda entre sesiones | — |
| | `ITIMGLREF` | Líneas de referencia imagen → terreno (capa `IMG-REFERENCIA`) | Crear líneas de referencia |
| | `ITIMGREF` | Georreferenciar por Helmert 2D (≥2 pares) o afín (≥3) con residuos y ECM; guarda fichero de mundo | Georreferenciar imagen |
| | `ITIMGMUNDO` | Como **WORLDOUT**: guardar el fichero de mundo de una o varias imágenes ya situadas (también giradas); copia `.bak` del anterior | Actualizar georreferencia |
| Presentación | `ITRETICULA` / `RETICULA` | Retícula de coordenadas sobre una ventana gráfica, igual que RETICULA.lsp v6: un clic dentro de la ventana (no hace falta apuntar al borde), paso obligatorio y bordes (Ambos / Horizontal / Vertical). Marcas inclinadas con la cuadrícula, coordenadas con punto de miles arriba y a la izquierda, cruces interiores y etiquetas X/Y ETRS89 en esquinas opuestas, con cualquier giro de la vista. Capa `MARCO COORDENADAS` bloqueada; repetir en la misma ventana sustituye la retícula anterior. Comprobado contra la retícula del LISP en PRUEBA_LISP.dwg (69/69 coordenadas idénticas) | — |
| | `ITBORRARETICULA` / `BORRARETICULA` | Borra la retícula de una ventana (clic dentro) o, con Intro, todo lo de la capa en el dibujo, como el LISP | — |
| | `ITAUTOESCALA` / `AE` / `AUTOESCALA` | Escala del cajetín, igual que AUTOESC.lsp v11: clic dentro de la ventana (lee su escala) o teclear la escala en el mismo prompt (`50000`, `50.000`, `1:50.000`). Escribe `ESC_NUM` y `M1`...`M6` en todas las inserciones de `AE_ESCALAS` de la presentación actual (y sólo de ella), las pasa a la capa `CAJETIN` y no toca el bloque `ESCALAS` de tcpMDT. Sin diálogo: las opciones, con la palabra clave Opciones | — |
| IM-Terra | `ITACTUALIZAR` | Busca e instala una nueva versión de IM-Terra (el origen es una carpeta de red o `github:propietario/repositorio`); al iniciar AutoCAD se comprueba solo en segundo plano y se sugiere instalar. Opciones: comprobación al iniciar, origen, omitir una versión | — |
| | `ITDIAG` | Informe de diagnóstico de la plataforma (versión del CAD, .NET, tipos de la API y pruebas de escritura que se descartan); sirve para validar IM-Terra en otro CAD | — |

Las opciones de cada comando se editan en su diálogo y se guardan en `%APPDATA%\IMTerra\config.xml`.
Valores por defecto adaptados a los planos de INGEMISUR: curvas en `Cv_1m` / `Cv_5m`, etiquetas MText
Arial h=1,2 con máscara en `CV-COTAS`, capas de perfil `PERLONG-*` / `PERTRANS-*`.

## Representación en el dibujo

* **Puntos**: bloque `ITCP_PUNTO` con atributos `NUMERO`, `COTA`, `CODIGO`. El nombre, la cota exacta y
  el código se guardan además en datos extendidos (`INGEMISUR_TCP`), así que exportar no pierde precisión
  aunque la cota se muestre redondeada o el punto esté dibujado en Z=0.
* **Etiquetas y cotas** creadas por el programa llevan datos extendidos para poder borrarlas sin tocar otros textos.
* **Superficie actual**: se guarda la ruta del fichero en el diccionario del dibujo y se recarga al usarla.

## Formatos de tcpMDT

* `.SUP` (superficie): formato binario no documentado; se ha deducido de los ejemplos de MDT 7.5.
  Cabecera de longitud variable, tabla de capas, vértices X/Y/Z en doble precisión y aristas con
  topología *winged-edge*; los triángulos se reconstruyen a partir de las aristas. Verificado con los 11
  ficheros de ejemplo (fórmula de Euler y cota exacta en todos los vértices). Sólo lectura.
* `.MDE` (malla binaria "MLB" / "MLC"): origen, paso, columnas, filas y cotas float32 de sur a norte.
  MLB verificado contra la `.SUP` equivalente (diferencia media 1 mm); MLC (versiones recientes, origen
  desplazado media celda) verificado celda a celda contra el GeoTIFF del vuelo de COBDAR.
* `.PUN`: texto `N X Y Z Código`, se detecta automáticamente.

## Pruebas

* `tests/CoreTests`: pruebas del núcleo sin AutoCAD con los ejemplos de `C:\MDT75 Ejemplos`
  (SUP, MDE, Delaunay con 200.000 puntos, curvado, LandXML, perfiles, ASC, GeoTIFF, transformaciones).

  ```bash
  dotnet build tests/CoreTests -c Release
  ```

  ```bash
  tests/CoreTests/bin/Release/CoreTests.exe "C:\MDT75 Ejemplos"
  ```

* Comando `ITPRUEBA`: prueba completa dentro de AutoCAD en el dibujo actual (pensado para un dibujo vacío
  o para `accoreconsole`): importa, curva, etiqueta, sitúa cotas, dibuja perfiles, triangula, inserta mallas
  e imágenes.

## Estructura

```
src/IMTerra.Core/     Núcleo sin CAD (TIN, Delaunay, SUP, MDE, GeoTIFF, LandXML, puntos, perfiles, retícula, actualizador)
src/IMTerra/          Proyecto de AutoCAD y fuentes compartidas por todas las plataformas
  Cad/                Servicios sobre la base de datos del CAD (puntos, terreno, etiquetas, perfiles, imágenes, ITDIAG)
  Commands/           Comandos ITxxx
  UI/                 Diálogos, opciones y cinta
src/IMTerra.BricsCad/ Proyecto de BricsCAD (copias de las fuentes compartidas con otro mapa de espacios de nombres)
tests/CoreTests/      Pruebas del núcleo
tests/datos/          Dibujos de prueba (ida y vuelta entre CAD)
tools/DescubrirApi/   Lee las DLL de un CAD y propone la correspondencia de espacios de nombres
deploy/               Paquete de carga automática, instalador y generador de fuentes por plataforma
specs/                SPECs y hoja de ruta (desarrollo guiado por especificaciones)
```

BricsCAD (Pro o superior): [docs/pruebas-bricscad.md](docs/pruebas-bricscad.md). El comando `ITDIAG` escribe un informe de diagnóstico de la plataforma (no modifica el dibujo).

## Metodología y hoja de ruta

El desarrollo sigue **Spec-Driven Development** ([guía hello-sdd](https://github.com/mouredev/hello-sdd)): [`docs/constitution.md`](docs/constitution.md) (principios), [`docs/sdd.md`](docs/sdd.md) (flujo y convenciones), [`AGENTS.md`](AGENTS.md) (contexto para agentes) y una SPEC por funcionalidad en [`specs/`](specs/README.md), con tareas y subtareas y las fases A, B, C… del proyecto.

## Créditos

Iconos de la cinta: [Font-GIS](https://github.com/Viglino/font-gis) de Jean-Marc Viglino
(iconos CC BY 4.0, fuente SIL OFL 1.1). Las licencias se distribuyen en `Resources/` junto a la fuente.
Lectura de TIFF: [LibTiff.NET](https://bitmiracle.com/libtiff/) (BSD).

## Pendiente (siguientes fases)

* Triangulación con líneas de rotura (Delaunay restringida) y contorno/islas.
* Escritura de `.SUP` para devolver superficies a tcpMDT.
* Ejes con clotoides, rasantes, plataformas y cubicación.
* Listados de puntos/perfiles (tabla en dibujo, Excel) y dibujo por códigos.
