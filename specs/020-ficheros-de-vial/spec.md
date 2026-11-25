# Spec 020 — Ficheros del vial de tcpMDT: lectura y escritura (Fase M)

**Estado:** Hecha (núcleo, sin comandos) · **Fase:** M · **Depende de:** 001 (hecha), 016 (hecha) · **Estimación:** 8-12 días (magnitud M por analogía con las specs 008 y 010; ±40 %)

## Contexto y objetivo
tcpMDT guarda la obra lineal en ficheros de texto: el eje en planta (`.EJE`), los perfiles longitudinales (`.LON`) y transversales (`.TRA`), la rasante (`.RAS`), los peraltes (`.PER`), los sobreanchos (`.SOB`) y el proyecto que los agrupa (`.PRJ`). IM-Terra lee hoy `.SUP`, `.MDE` y `.PUN`, pero ninguno de estos; sus perfiles solo se exportan a CSV. Sin leerlos no se pueden abrir los proyectos que llegan de tcpMDT, y sin escribirlos no se pueden devolver los perfiles que calcula IM-Terra.

Esta spec añade al núcleo, sin CAD, la **lectura** de esos formatos y la **escritura** de `.EJE`, `.LON`, `.TRA` y `.RAS`, con las mismas reglas que usa tcpMDT 25. Es la base de datos reales para las specs 006 (ejes y rasantes) y 016 (perfiles) y para las que dependan de ellas. No incluye comandos nuevos.

La descripción de cada formato y los ficheros de ejemplo se documentan en el análisis local de tcpMDT 25 (fuera del repositorio, por la regla de no subir material de Aplitop); el plan recogerá lo necesario sin copiar contenido de terceros.

## Usuarios / actores
Desarrolladores de IM-Terra que construyen las specs 006, 016 y siguientes; ingenieros del gabinete que reciben proyectos de tcpMDT o deben entregarlos; la persona del equipo con tcpMDT que valida los ficheros escritos.

## Historias de usuario
- H1: Como desarrollador quiero leer un `.EJE` de tcpMDT y obtener sus elementos (PK, coordenadas, azimut, parámetro de clotoide y radio) para diseñar la spec 006 sobre ejes reales.
- H2: Como desarrollador quiero leer `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB`, `.PRJ` y los ficheros auxiliares de generación de perfiles con el mismo tratamiento de errores.
- H3: Como ingeniero quiero que los perfiles y ejes que produce IM-Terra se puedan escribir en `.LON`, `.TRA`, `.EJE` y `.RAS` y abrirse en tcpMDT sin pérdida de datos.
- H4: Como ingeniero quiero saber qué partes de un fichero no se entienden, en vez de que se descarten sin aviso o provoquen un fallo.
- H5: Como desarrollador quiero que leer y volver a escribir un fichero no lo altere, para poder devolver a tcpMDT lo que se ha recibido.

## Requisitos funcionales
- RF-1: EL SISTEMA leerá ficheros `.EJE` de tcpMDT 25, con o sin la cabecera de normativa y velocidad, y entregará por cada elemento su PK, coordenadas, azimut en grados centesimales, parámetro de clotoide y radio con signo.
- RF-2: DONDE un `.EJE` conserve alineaciones a continuación de los elementos, EL SISTEMA las leerá y entregará las de tipo Fija 2P1R, Móvil y Giratoria como registros con sus campos (puntos de definición, radio, parámetros de clotoide y retranqueo o distancia), conservando además el texto original de cada línea; las de un tipo no reconocido las conservará sin interpretar.
- RF-3: EL SISTEMA leerá ficheros `.LON` entregando las rutas de la cabecera (eje y superficie) y, por cada línea, el PK, la cota y los comentarios.
- RF-4: EL SISTEMA leerá ficheros `.TRA` entregando las rutas de la cabecera y los perfiles agrupados por PK, con el desplazamiento, la cota y el nombre de capa de cada intersección.
- RF-5: EL SISTEMA leerá ficheros `.RAS` en la variante de dos columnas (PK y cota) y en la de seis, con el tipo de acuerdo de cada vértice (parabólico o circular) y, DONDE el acuerdo sea asimétrico, la rama de salida (parámetro y tangente) que sigue a la letra de tipo.
- RF-6: EL SISTEMA leerá ficheros `.PER` y `.SOB`.
- RF-7: EL SISTEMA leerá ficheros `.PRJ` y entregará la lista de ficheros que agrupa, para poder proponerlos como entrada de los demás comandos.
- RF-8: EL SISTEMA leerá los ficheros auxiliares de parámetros de generación de perfiles longitudinales y transversales y entregará los valores como datos sin interpretarlos más allá de lo confirmado.
- RF-9: EL SISTEMA escribirá ficheros `.EJE`, `.LON`, `.TRA` y `.RAS` (incluidos los acuerdos parabólicos, circulares y asimétricos) con el formato que escribe tcpMDT 25 (separación en columnas, número de decimales y fin de línea), de modo que tcpMDT los abra sin error.
- RF-10: CUANDO se lea un fichero `.EJE`, `.LON`, `.TRA` o `.RAS` de los ejemplos de Aplitop y se escriba sin cambios, EL SISTEMA producirá un fichero con los mismos valores, comentarios y orden que el original y, si el original tiene el formato de columnas de tcpMDT 25, idéntico byte a byte; las diferencias de columnas con versiones anteriores constarán en la documentación del formato.
- RF-11: EL SISTEMA conservará sin modificar los textos de cabecera con las rutas de eje y de superficie de un fichero leído, los entregará como rutas ya decodificadas (los espacios guardados como `|`, y los acentos en ANSI o UTF-8) y, al escribir un fichero nuevo, codificará las rutas que se le indiquen con las reglas de tcpMDT.
- RF-12: SI una línea o un bloque de un fichero no encaja en ninguna estructura conocida del formato, ENTONCES EL SISTEMA lo señalará con el nombre del fichero y el número de línea como aviso, lo conservará tal cual y seguirá leyendo el resto.
- RF-13: SI un fichero está vacío, truncado o contiene valores no numéricos en una línea que sí encaja en una estructura conocida, ENTONCES EL SISTEMA devolverá un error con el nombre del fichero y la línea, sin entregar datos parciales como válidos.
- RF-14: SI el modelo que se pide escribir es incoherente (PK que decrecen, desplazamientos que decrecen dentro de un perfil, valores no finitos), ENTONCES EL SISTEMA no escribirá el fichero e indicará el motivo; los PK repetidos son válidos.
- RF-15: SI el fichero de destino ya existe y no se ha pedido sobrescribirlo, ENTONCES EL SISTEMA no lo modificará.
- RF-16: EL SISTEMA no validará la geometría de los ejes, perfiles y rasantes al leerlos ni al escribirlos (relación entre longitud, radio y variación de azimut, tangencias, solape de acuerdos); solo comprobará la estructura del fichero.

## Requisitos no funcionales
- Núcleo sin CAD: todo se añade a `IMTerra.Core` (principio 2) y se prueba con `CoreTests`; sin dependencias nuevas.
- Compatible con los entornos del núcleo (.NET Framework 4.6 y .NET 8) y con la regla de no usar `ValueTuple` en `src/`.
- Independiente de la configuración regional del equipo: los números se leen y se escriben siempre con punto decimal.
- Rendimiento: leer el mayor fichero de los ejemplos de Aplitop en menos de 1 s en el equipo de desarrollo.
- No se sube a Git ningún fichero ni dibujo de tcpMDT; las pruebas leen los ejemplos de una carpeta externa pasada como argumento, como hoy con los de MDT 7.5 (principio 7).

## Casos límite
Ficheros de versiones anteriores sin cabecera de normativa; fin de línea CRLF o LF y líneas en blanco finales; PK repetidos en un `.LON` (aparecen en ejemplos reales); perfiles transversales con código de capa distinto de `MDT`; ejes con PK inicial distinto de 0; ejes con arcos cuya longitud no cuadra con radio y variación de azimut (no se valida la geometría al leer); `.RAS` con una letra final distinta de las dos conocidas, con seis o con ocho campos por línea, o con solo dos columnas y un espacio final; alineaciones de tipo no reconocido al final de un `.EJE`; rutas con espacios (que tcpMDT escribe como `|`) o caracteres no ASCII (ANSI en la ruta del eje y UTF-8 en la de la superficie dentro del mismo fichero) en las cabeceras; ficheros muy grandes (el mayor de los ejemplos pesa unos 250 KB); ceros negativos (`-0.000`) en `.TRA`, `.PER` y `.EJE`; ficheros `.PRJ` que no son proyectos de MDT (hay proyecciones de ESRI con esa extensión en los ejemplos); anchos de columna distintos según la versión de tcpMDT; una línea de perfil transversal marcada como incompleta (sin ejemplo real); acuerdos circulares asimétricos y rasantes con dos calzadas, de los que no hay ejemplo.

## Fuera de alcance
- Formatos binarios o no confirmados: `.SEG`, `.SCC`, `.LEV`, `.GTR`, `.MT`, `.TRM`, `.MTR`, `.BLK` y las variantes de perfiles (`.TRE`, `.INC`, `.TDB`).
- Escribir `.PER`, `.SOB`, `.PRJ` y los ficheros auxiliares de generación (solo se leen).
- Escribir `.SUP` (spec 005).
- Comandos de usuario para importar, dibujar o mostrar estos ficheros, y el reconocimiento de ejes y perfiles dentro del dibujo (specs 006 y 016).
- Calcular geometría (clotoides, PK de un punto, acuerdos), resolver o recalcular alineaciones tipadas (fija, móvil, giratoria) y normativa de trazado (spec 006).
- Regenerar perfiles automáticamente cuando cambie el eje o la superficie.
- Reparar ficheros dañados.

## Criterios de finalización
- Todos los ficheros `.EJE`, `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB` y `.PRJ` de los ejemplos de Aplitop, y los de generación de perfiles de las pruebas, se leen sin error o con avisos explicados (RF-1 a RF-8, RF-12, RF-13).
- La ida y vuelta de `.EJE`, `.LON`, `.TRA` y `.RAS` reproduce los valores de todos los ficheros de origen y, en los que tienen el formato de columnas de tcpMDT 25 (los ejemplos de esa versión y los generados con tcpMDT 25 en las pruebas), el fichero idéntico byte a byte (RF-10).
- Un `.EJE`, un `.LON`, un `.TRA` y un `.RAS` (este último con un acuerdo parabólico, uno circular y uno asimétrico) escritos por IM-Terra a partir de datos conocidos se abren en tcpMDT 25 en BricsCAD sin error y muestran el mismo eje, perfil y rasante, comprobado por quien tenga tcpMDT 25 (RF-9). Es la única validación de la escritura de `.EJE` con clotoides (RF-16).
- `CoreTests` en verde con las pruebas nuevas y sin referencias a ningún CAD en el núcleo; los formatos descritos en la documentación del proyecto sin copiar material de Aplitop.

## Dudas abiertas
- [RESUELTA 2026-11-18] Alcance de la escritura: `.EJE`, `.LON`, `.TRA` y `.RAS`; el resto solo se lee.
- [RESUELTA 2026-11-18] Entrega: solo núcleo y pruebas, sin comandos nuevos.
- [RESUELTA 2026-11-18] Formatos incluidos: `.EJE`, `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB`, `.PRJ` y los ficheros auxiliares de generación de perfiles.
- [RESUELTA 2026-11-18] Datos de prueba: los ejemplos de Aplitop y los ficheros generados con tcpMDT 25.
- [RESUELTA 2026-11-20] Escritura de `.EJE` con clotoides: se valida solo con la ida y vuelta y con la apertura en tcpMDT; la geometría no se valida al leer ni al escribir (RF-16). Decisión de Samuel.
- [RESUELTA 2026-11-20] Alineaciones del `.EJE`: se entregan tipadas (Fija 2P1R, Móvil, Giratoria) junto con el texto original, y las de otro tipo sin interpretar (RF-2). Decisión de Samuel; los tipos y el orden de campos están observados en tcpMDT 25.
- [RESUELTA 2026-11-20] Ida y vuelta: valores iguales en todos los ejemplos y byte a byte en los de formato tcpMDT 25 (RF-10). Decisión de Samuel.
- [RESUELTA 2026-11-20] `.RAS`: la letra final es `P` (parabólico) o `C` (circular, con el radio en la tercera columna) y el acuerdo asimétrico añade dos campos tras la letra; observado generándolos con tcpMDT 25. Se escribe y lee todo ello (RF-5, RF-9). Queda sin ejemplo el circular asimétrico.
- [RESUELTA 2026-11-20] Ficheros auxiliares de generación: ningún ejemplo de Aplitop de `.LON` ni de `.TRA` trae `.lgn` o `.tgn` (solo dos `.tgn` en los de malla del Ejemplo07), luego tcpMDT no los necesita para abrir un perfil, solo para regenerarlo; solo se leen.
- [RESUELTA 2026-11-20] Rendimiento: el mayor fichero de ejemplo pesa unos 250 KB; se mantiene el objetivo de 1 s.
- [RESUELTA 2026-11-20] Rutas no ASCII y con espacios en las cabeceras: observadas en tcpMDT 25 (T1.4): espacios como `|`; la ruta del eje en ANSI y la de la superficie en UTF-8; se leen y escriben como Latin-1 (bytes intactos) y se decodifican al entregarlas (RF-11). Queda por comprobar en T8.3 qué codificación admite tcpMDT para una ruta nueva.
