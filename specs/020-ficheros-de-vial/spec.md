# Spec 020 — Ficheros del vial de tcpMDT: lectura y escritura (Fase M)

**Estado:** Borrador · **Fase:** M · **Depende de:** 001 (hecha), 016 (hecha) · **Estimación:** 8-12 días (magnitud M por analogía con las specs 008 y 010; ±40 %)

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
- RF-2: DONDE un `.EJE` conserve alineaciones a continuación de los elementos, EL SISTEMA las leerá y conservará íntegras aunque no reconozca su tipo.
- RF-3: EL SISTEMA leerá ficheros `.LON` entregando las rutas de la cabecera (eje y superficie) y, por cada línea, el PK, la cota y los comentarios.
- RF-4: EL SISTEMA leerá ficheros `.TRA` entregando las rutas de la cabecera y los perfiles agrupados por PK, con el desplazamiento, la cota y el nombre de capa de cada intersección.
- RF-5: EL SISTEMA leerá ficheros `.RAS` en la variante de seis columnas (con acuerdo vertical) y en la de dos columnas (PK y cota).
- RF-6: EL SISTEMA leerá ficheros `.PER` y `.SOB`.
- RF-7: EL SISTEMA leerá ficheros `.PRJ` y entregará la lista de ficheros que agrupa, para poder proponerlos como entrada de los demás comandos.
- RF-8: EL SISTEMA leerá los ficheros auxiliares de parámetros de generación de perfiles longitudinales y transversales y entregará los valores como datos sin interpretarlos más allá de lo confirmado.
- RF-9: EL SISTEMA escribirá ficheros `.EJE`, `.LON`, `.TRA` y `.RAS` con el formato que escribe tcpMDT 25 (separación en columnas, número de decimales y fin de línea), de modo que tcpMDT los abra sin error.
- RF-10: CUANDO se lea un fichero `.EJE`, `.LON`, `.TRA` o `.RAS` de los ejemplos de Aplitop y se escriba sin cambios, EL SISTEMA producirá un fichero con el mismo contenido que el original, y cualquier diferencia constará en la documentación del formato.
- RF-11: EL SISTEMA aceptará, al escribir, las rutas de eje y de superficie que se indiquen para las cabeceras, sin modificarlas.
- RF-12: SI una línea o un bloque de un fichero no se reconoce, ENTONCES EL SISTEMA lo señalará con el nombre del fichero y el número de línea, y seguirá leyendo el resto.
- RF-13: SI un fichero está vacío, truncado o contiene valores no numéricos donde se esperan números, ENTONCES EL SISTEMA devolverá un error con el nombre del fichero y la línea, sin entregar datos parciales como válidos.
- RF-14: SI el modelo que se pide escribir es incoherente (PK que decrecen, desplazamientos que no crecen dentro de un perfil, valores no finitos), ENTONCES EL SISTEMA no escribirá el fichero e indicará el motivo.
- RF-15: SI el fichero de destino ya existe y no se ha pedido sobrescribirlo, ENTONCES EL SISTEMA no lo modificará.

## Requisitos no funcionales
- Núcleo sin CAD: todo se añade a `IMTerra.Core` (principio 2) y se prueba con `CoreTests`; sin dependencias nuevas.
- Compatible con los entornos del núcleo (.NET Framework 4.6 y .NET 8) y con la regla de no usar `ValueTuple` en `src/`.
- Independiente de la configuración regional del equipo: los números se leen y se escriben siempre con punto decimal.
- Rendimiento: leer el mayor fichero de los ejemplos de Aplitop en menos de 1 s en el equipo de desarrollo.
- No se sube a Git ningún fichero ni dibujo de tcpMDT; las pruebas leen los ejemplos de una carpeta externa pasada como argumento, como hoy con los de MDT 7.5 (principio 7).

## Casos límite
Ficheros de versiones anteriores sin cabecera de normativa; fin de línea CRLF o LF y líneas en blanco finales; PK repetidos en un `.LON` (aparecen en ejemplos reales); perfiles transversales con código de capa distinto de `MDT`; ejes con PK inicial distinto de 0; ejes con arcos cuya longitud no cuadra con radio y variación de azimut (no se valida la geometría al leer); `.RAS` con una letra final distinta de la habitual; alineaciones de tipo no reconocido al final de un `.EJE`; rutas con espacios o caracteres no ASCII en las cabeceras; ficheros muy grandes; vértices de rasante con acuerdos circulares o asimétricos, de los que no hay ejemplo.

## Fuera de alcance
- Formatos binarios o no confirmados: `.SEG`, `.SCC`, `.LEV`, `.GTR`, `.MT`, `.TRM`, `.MTR`, `.BLK` y las variantes de perfiles (`.TRE`, `.INC`, `.TDB`).
- Escribir `.PER`, `.SOB`, `.PRJ` y los ficheros auxiliares de generación (solo se leen).
- Escribir `.SUP` (spec 005).
- Comandos de usuario para importar, dibujar o mostrar estos ficheros, y el reconocimiento de ejes y perfiles dentro del dibujo (specs 006 y 016).
- Calcular geometría (clotoides, PK de un punto, acuerdos) y normativa de trazado (spec 006).
- Regenerar perfiles automáticamente cuando cambie el eje o la superficie.
- Reparar ficheros dañados.

## Criterios de finalización
- Todos los ficheros `.EJE`, `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB` y `.PRJ` de los ejemplos de Aplitop, y los de generación de perfiles de las pruebas, se leen sin error o con avisos explicados (RF-1 a RF-8, RF-12, RF-13).
- La ida y vuelta de `.EJE`, `.LON`, `.TRA` y `.RAS` reproduce los ficheros de origen (RF-10).
- Un `.EJE`, un `.LON`, un `.TRA` y un `.RAS` escritos por IM-Terra a partir de datos conocidos se abren en tcpMDT 25 en BricsCAD sin error y muestran el mismo eje, perfil y rasante, comprobado por la persona del equipo que tiene tcpMDT (RF-9).
- `CoreTests` en verde con las pruebas nuevas y sin referencias a ningún CAD en el núcleo; los formatos descritos en la documentación del proyecto sin copiar material de Aplitop.

## Dudas abiertas
- [RESUELTA 2026-11-18] Alcance de la escritura: `.EJE`, `.LON`, `.TRA` y `.RAS`; el resto solo se lee.
- [RESUELTA 2026-11-18] Entrega: solo núcleo y pruebas, sin comandos nuevos.
- [RESUELTA 2026-11-18] Formatos incluidos: `.EJE`, `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB`, `.PRJ` y los ficheros auxiliares de generación de perfiles.
- [RESUELTA 2026-11-18] Datos de prueba: los ejemplos de Aplitop y los ficheros generados con tcpMDT 25.
- [NECESITA ACLARACIÓN: al escribir un `.EJE` con clotoides, ¿basta validar con la ida y vuelta de los ejemplos y con la apertura en tcpMDT, sabiendo que 8 de 33 arcos de los ejemplos no cumplen la relación entre longitud, radio y variación de azimut?]
- [NECESITA ACLARACIÓN: al escribir un `.RAS`, ¿se limita a vértices con acuerdo parabólico? El significado de la letra final y la codificación de acuerdos circulares y asimétricos no constan.]
- [NECESITA ACLARACIÓN: ¿necesita tcpMDT los ficheros auxiliares de generación para abrir un perfil o solo para regenerarlo? Decide si algún día hay que escribirlos.]
- [NECESITA ACLARACIÓN: ¿es adecuado el objetivo de rendimiento de 1 s para el mayor fichero de ejemplo?]
