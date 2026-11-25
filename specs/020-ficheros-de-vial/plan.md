# Plan — Spec 020: ficheros del vial de tcpMDT (lectura y escritura)

**Estado del plan:** Aprobado (20/11/2026; aprobación expresa de Samuel, incluidas D-11/D-12 y la creación de `docs/formatos-vial.md`) · **Spec:** [`spec.md`](spec.md) (Aprobada 20/11/2026) · **Sin código**: aquí solo el CÓMO.
**Fuentes del análisis** (no están en Git): `Referencias\Analisis_tcp_MDT\04_Formatos_y_configuracion\` (`formato_EJE`, `formato_LON`, `formato_TRA`, `formato_RAS`, `formato_PER`, `formato_LGN_TGN`), `03_Modulos\Proyecto.md` §4 (`.PRJ`), `05_Mapa_hacia_IM-Terra\` (V-06, V-07, V-10, V-13) y `06_Observaciones_en_vivo\Funciones_probadas.md` §5-7, 9, 14, 15, 17. Citas: `[FMT-x]` = ficha `formato_x.md`; `[APP]` = observado con tcpMDT 25; `[EJEMPLO]` = ejemplos de `C:\MDT25_Ejemplos`.

## 1. Qué se construye (alcance técnico)
Un conjunto de lectores y escritores de ficheros de texto en `IMTerra.Core` (sin CAD, sin comandos, sin dependencias nuevas, `net46` y `net8.0`). Sustituye la lectura manual que hoy no existe para estos formatos y es la base de las futuras specs de ejes, rasantes y perfiles. No toca `src/IMTerra` ni `src/IMTerra.BricsCad`: al no haber comandos ni diálogos, la compatibilidad AutoCAD/BricsCAD está garantizada por construcción (principio 3).

## 2. Módulos (archivos nuevos en `src/IMTerra.Core/`, espacio de nombres `IMTerra.Core`)
La prueba de arquitectura exige que **todos** los tipos estén en `IMTerra.Core`; los ficheros pueden ir en una subcarpeta `Road/` (SDK-style los incluye solo), pero **sin subespacios de nombres**.

| Módulo | Responsabilidad | RF |
|---|---|---|
| `Road/TextFormat` (interno al núcleo) | Lectura por líneas (CRLF/LF, con o sin salto final), tokenizado, conversión numérica **invariante**, **formateador de ancho fijo propio** (incluye el signo del cero), tipo de aviso/error con fichero y línea, política de sobrescritura y escritura atómica | RF-12–RF-15 |
| `Road/EjeFile` | `.EJE`: cabecera opcional (norma, velocidad, entero), elementos de planta y bloque de alineaciones | RF-1, 2, 9, 10, 16 |
| `Road/LonFile` | `.LON`: cabecera de rutas y cortes (PK, cota, comentario) | RF-3, 9, 10 |
| `Road/TraFile` | `.TRA`: cabecera de rutas y perfiles agrupados por PK | RF-4, 9, 10 |
| `Road/RasFile` | `.RAS`: 2 columnas, 6 columnas y 8 campos; tipo de acuerdo `P`/`C` | RF-5, 9, 10 |
| `Road/PerSobFile` | `.PER` (con marca opcional) y `.SOB`; solo lectura | RF-6 |
| `Road/PrjFile` | `.PRJ` XML: lista de ficheros agrupados y parámetros; solo lectura | RF-7 |
| `Road/ProfileParamFile` | `.lgn`/`.tgn`: rutas y valores por posición, sin interpretar; solo lectura | RF-8 |
| Pruebas `tests/CoreTests/RoadFilesTests.cs` | Ver §5 | todos |
| Documentación `docs/formatos-vial.md` | Descripción de los formatos con palabras propias (criterio de finalización; sin copiar material de Aplitop) | — |

### Forma del modelo (sin código)
- Cada formato tiene una clase estática de E/S (como `SupFile`, `PointFile`, `WorldFile`) con: leer desde ruta, leer desde texto (para pruebas sintéticas), escribir a ruta (con opción de sobrescribir, por defecto no) y obtener el texto.
- El resultado de leer es un **documento** (clases públicas, sin `ValueTuple`) con los datos tipados, una lista de **incidencias** (aviso con fichero y línea) y lo necesario para reescribir (cabecera, saltos de línea finales, líneas no reconocidas conservadas en su posición).
- Errores de estructura de una línea reconocible (RF-13): excepción propia derivada de `InvalidDataException` con fichero y línea. No hay datos parciales.
- `.EJE`: elementos (PK, X, Y, azimut en gon, parámetro A, radio) y **alineaciones** como lista de registros tipados `Fija 2P1R` (`10`: X1 Y1 X2 Y2 R A1 A2 retranqueo), `Móvil` (`20`: R A1 A2) y `Giratoria` (`30`: X Y R A1 A2 distancia) más **registro sin interpretar** para otro código; cada registro guarda su línea original [APP, V-06].
- `.RAS`: vértice = PK, cota, parámetro (Kv o radio), tangente, flecha, tipo (`P`/`C`/otra letra con aviso) y, si es asimétrico, parámetro y tangente de salida; el documento recuerda la variante (2 columnas o 6/8) [APP, FMT-RAS].
- `.LON`/`.TRA`: líneas de cabecera `*ruta` conservadas en orden con acceso directo a la ruta del eje y de la superficie (se distinguen por la extensión, porque una cabecera puede traer solo una); cortes con PK, cota (o desplazamiento y cota) y comentario/capa tal cual.

## 3. Decisiones de diseño (con alternativa descartada y fuente)

| # | Decisión | Alternativa descartada | Fuente / motivo |
|---|---|---|---|
| D-1 | **Modelo tipado + escritura canónica**: al escribir se regenera el texto desde los valores con el formato de tcpMDT 25; solo las líneas no reconocidas se reescriben tal cual. | Guardar el texto original y parchearlo: más frágil y complica H3 (escribir datos nuevos). | RF-9/10; la ida y vuelta se pide por valores y, en formato MDT 25, por bytes (decisión de Samuel) |
| D-2 | **Formateador de ancho fijo propio** (no `ToString("F3")` sin más), con el signo del cero explícito. | Confiar en `ToString`: en .NET Framework `-0.0` se escribe `0.000` y en .NET 8 `-0.000`; rompería la ida y vuelta (`-0.000` aparece en ejemplos reales de `.TRA`, `.PER` y `.EJE`). | [FMT-TRA], [FMT-PER]; diferencia entre net46 y net8.0 |
| D-3 | **Cultura invariante** en toda lectura y escritura. | Cultura del sistema. | RNF (independiente de la configuración regional) |
| D-4 | **Codificación Latin-1 (ISO-8859-1)**, que mapea byte a byte, tanto al leer como al escribir; se trata el texto como bytes. | UTF-8 o ANSI del sistema: la primera alteraría rutas con acentos y la segunda depende del equipo (y en .NET 8 exige registrar páginas de código, es decir, una dependencia). | **Confirmada por T1.4:** tcpMDT escribe en el mismo fichero rutas en ANSI y en UTF-8, así que solo Latin-1 conserva los bytes exactamente. |
| D-5 | **Formato de ancho fijo único por formato** al escribir (el de tcpMDT 25); los ficheros de versiones antiguas conservan los valores y su diferencia de anchos se documenta. | Recordar el ancho de cada fichero leído: más código para ficheros que ya no se generan. | Decisión de Samuel (Duda 3) |
| D-6 | **Alineaciones tipadas + texto original** (`10`, `20`, `30`); resto sin interpretar. | Solo texto: obligaría a la 006 a reinterpretar. | Decisión de Samuel; observadas en tcpMDT [APP] |
| D-7 | **Sin validar geometría**; solo estructura (RF-16). | Comprobar `L = R·Δaz` y `A² = L·R`: 8 de 33 arcos de los ejemplos no cumplen y no hay tolerancia documentada. | Decisión de Samuel |
| D-8 | **`.PRJ` con `System.Xml`** del marco (ya referenciado por el núcleo en net46 y disponible en net8.0), con procesamiento de DTD prohibido y sin resolver recursos externos. | Escribir un analizador a mano o añadir un paquete: innecesario; DTD abierto: riesgo con ficheros recibidos de terceros. | [Proyecto.md §4]; AGENTS.md (sin dependencias nuevas) |
| D-9 | **Escritura atómica**: se escribe en un fichero temporal de la misma carpeta y se renombra; si el destino existe y no se pidió sobrescribir, no se toca (RF-15). | Escribir directamente: un fallo a medias dejaría un fichero truncado que tcpMDT leería como real. | RF-14/15 |
| D-10 | **Errores vs avisos**: línea que no encaja en ninguna estructura = aviso (se conserva); línea de estructura conocida con valor no numérico = error. | Todo error o todo aviso: contradice RF-12/RF-13. | Spec |
| D-11 | **Datos de prueba por variables de entorno** `ITCP_EJEMPLOS25` (por defecto `C:\MDT25_Ejemplos`) e `ITCP_PRUEBAS25` (los ficheros generados con tcpMDT 25 en `Referencias\Analisis_tcp_MDT\_pruebas`; **sin valor por defecto**, para no meter rutas personales en el repo: sin ella esas pruebas se omiten con aviso), además de las pruebas **sintéticas** en memoria. No se cambian los argumentos posicionales de `CoreTests.exe`. | Más argumentos posicionales: rompe la invocación actual y los scripts del equipo. Copiar ficheros de Aplitop al repo: prohibido (principio 7). | AGENTS.md, spec RNF |
| D-12 | Si faltan las carpetas de datos, las pruebas que las usan **fallan** con un mensaje claro (como las de MDT 7.5), salvo que se defina `ITCP_SIN_EJEMPLOS25`. | Omitir en silencio: ocultaría regresiones. | Constitución, principio 4 |

## 4. Cobertura de RF

| RF | Módulo(s) | Prueba(s) principal(es) |
|---|---|---|
| RF-1 | EjeFile | Lectura de los 16 `.EJE` de los ejemplos (con y sin cabecera) + sintética |
| RF-2 | EjeFile | `Ejemplo13\resultados\Eje1.EJE` (9 alineaciones 10/10/30/10/10/20/10/30/10) + código desconocido sintético |
| RF-3 | LonFile | 12 `.LON` + `Eje1.LON` generado (36 cortes, 2 cabeceras); PK repetidos (`Ejemplo14`) |
| RF-4 | TraFile | 12 `.TRA` (33 590 líneas) + `prueba_puntos.TRA` (66 perfiles) |
| RF-5 | RasFile | 12 `.RAS` + `Rasante_entrada.RAS` + `Rasante_circular_asimetrica.RAS` + variante de 2 columnas (`Ejemplo07\Ptec`) |
| RF-6 | PerSobFile | `solera.PER` (39 filas con marca `B`), `Solera.SOB` (16) + sintética |
| RF-7 | PrjFile | 10 `.PRJ` (rutas con subcarpetas, `Obsoleto`, parámetros) |
| RF-8 | ProfileParamFile | `Eje1.lgn`, `prueba_puntos.tgn`, `Eje2Malla_*.tgn` |
| RF-9 | los cuatro de escritura | Escribir modelos construidos a mano y releerlos; `Eje1_recalculado.EJE`, `Rasante_*.RAS` como referencia de formato; **apertura en tcpMDT 25 (BricsCAD V25)** en T6 |
| RF-10 | los cuatro | Ida y vuelta de todos los ficheros: valores iguales; **byte a byte** los de formato MDT 25 (T1.1 los clasifica) |
| RF-11 | LonFile, TraFile, EjeFile | Rutas con espacios y acentos reescritas sin cambios |
| RF-12–RF-14 | TextFormat y todos | Pruebas sintéticas: línea desconocida, truncado, valor no numérico, PK decreciente, NaN, desplazamientos decrecientes |
| RF-15 | TextFormat | Destino existente con y sin sobrescribir; no se altera ni la fecha ni el contenido |
| RF-16 | todos | Prueba con los 8 arcos de los ejemplos que no cumplen la relación: se leen y escriben sin aviso geométrico |

## 5. Estrategia de pruebas
1. **Oráculos de tcpMDT 25** (están en `Referencias\...\_pruebas`, fuera del repo): `Eje1.EJE`/`Eje1_recalculado.EJE`, `Eje1.LON`, `prueba_puntos.TRA`, `Eje1.RAS`, `Rasante_entrada.RAS` (idéntico a `Solera.RAS`), `Rasante_circular_asimetrica.RAS`, `Solera_generado.PER`, `Solera_gen_turismo.SOB`, `Eje1.lgn`, `prueba_puntos.tgn`.
2. **Ejemplos de Aplitop** (`C:\MDT25_Ejemplos`): todos los `.EJE`, `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB`, `.PRJ`: lectura sin error o con avisos explicados (criterio 1).
3. **Ida y vuelta**: lectura → escritura → comparación (valores siempre; bytes en los ficheros de formato MDT 25).
4. **Sintéticas en memoria** (sin material de Aplitop, pequeñas y escritas a mano): bordes de RF-12 a RF-15, `-0.000`, CRLF/LF, sin salto final, ficheros vacíos, cabecera de una sola ruta, `.RAS` con letras desconocidas, rutas con espacios y acentos.
5. **Paridad net46/net8.0**: el mismo conjunto de pruebas se ejecuta en ambos objetivos (el formateo del cero negativo es el punto de riesgo).
6. **Rendimiento**: leer el mayor fichero de ejemplo (~250 KB, `Eje2Malla_1.TRA`) en menos de 1 s.
7. **Arquitectura**: `TestArchitecture` sigue en verde (sin referencias de CAD; espacio de nombres único).
8. **Comprobación manual en tcpMDT** (criterio 3): abrir en BricsCAD V25 un `.EJE`, un `.LON`, un `.TRA` y un `.RAS` (con un acuerdo de cada tipo) escritos por IM-Terra y comparar el eje, el perfil y la rasante resultantes con los datos de origen. La hace Claude con el control de pantalla; documenta el resultado en `Referencias`.

## 6. Riesgos
| Riesgo | Efecto | Mitigación |
|---|---|---|
| Cero negativo distinto en net46 y net8.0 | La ida y vuelta falla solo en uno de los dos | D-2; prueba específica en ambos objetivos desde T2 |
| Los «ficheros de formato MDT 25» no se pueden delimitar a priori | RF-10 ambiguo | T1.1: encuesta de los 70 ficheros de los ejemplos (qué ancho usa cada uno); el resultado fija la lista de ficheros «byte a byte» |
| Significado de la marca `B` de `.PER` y del tercer entero de la cabecera `.EJE` | Reescritura imprecisa | Se conservan como datos opacos (carácter y entero); solo lectura para `.PER`; `.EJE` conserva el entero tal cual |
| `.TRA` con perfil incompleto (`*` en la primera columna) sin ejemplo | Interpretación errónea | Se trata como línea no reconocida con aviso (RF-12) y se conserva |
| Rutas no ASCII | Corrupción de rutas | D-4 + prueba en tcpMDT (T1.2) |
| Los ejemplos pueden no estar en el equipo del revisor | Pruebas en rojo | D-12 y mensaje claro; pruebas sintéticas siempre disponibles |
| `.PRJ` recibido de terceros con XML hostil | Resolución externa / DTD | D-8 |

## 7. Orden de implementación (guía para las tareas)
1. **T1 Preparación y verificación de supuestos:** encuesta de los 70 ficheros (anchos, cero negativo, finales de línea); prueba de rutas no ASCII en tcpMDT; carpetas de datos y variables de entorno en `CoreTests`.
2. **T2 Base común** (`TextFormat`): formateador, lectura de líneas, incidencias, escritura atómica y sobrescritura.
3. **T3 `.RAS`** (el más simple y con oráculos exactos, incluidos C y asimétrico).
4. **T4 `.LON` y `.TRA`.**
5. **T5 `.EJE`** (cabecera, elementos y alineaciones tipadas).
6. **T6 Lectores restantes:** `.PER`/`.SOB`, `.PRJ`, `.lgn`/`.tgn`.
7. **T7 Ida y vuelta global, rendimiento y paridad net46/net8.0.**
8. **T8 Documentación** `docs/formatos-vial.md` y comprobación manual en tcpMDT (criterio 3).
Cada tarea se divide después en subtareas de 20-60 min con su «Hecho cuando», tests primero.

## 8. Lo que no cambia
Sin dependencias nuevas; sin cambios de formato de configuración; sin comandos ni cinta; el `README` del repo no cambia (nada visible para el usuario) pero se añade `docs/formatos-vial.md`; ningún fichero de Aplitop ni dibujo real entra en Git.

## 9. Preguntas abiertas para la aprobación del plan
- [NECESITA ACLARACIÓN: ¿se acepta crear `docs/formatos-vial.md` en el repo de Álvaro (descripción de formatos con palabras propias, deducida de los ejemplos y de tcpMDT 25)? El criterio de la spec lo pide, pero es documentación nueva en su repo.]
- [NECESITA ACLARACIÓN: ¿se acepta que las pruebas usen las variables de entorno `ITCP_EJEMPLOS25` e `ITCP_PRUEBAS25` (D-11) y que su ausencia sea un fallo (D-12)?]

## 10. Actualizaciones tras la encuesta de T1.3 (20/11/2026)
- **Lista byte a byte** (RF-10): 53 ficheros de formato MDT 25 que se escriben (`.EJE` 18, `.LON` 6, `.TRA` 13, `.RAS` 16); los 7 `.LON` de anchos antiguos, por valores. Detalle en `Referencias\...\04_Formatos_y_configuracion\Encuesta_ejemplos_vial.md`.
- **Salto final y CRLF:** los 74 ficheros de datos usan CRLF con salto de línea final; **simplificación aprobada por Samuel el 20/11/2026**: el escritor siempre escribe CRLF y salto final y el modelo **no recuerda** si el original terminaba en salto de línea (la lectura sigue aceptando LF y sin salto final).
- **Formatos canónicos corregidos:** `.RAS` con campos pegados (sin separador extra); `.PER` `%8.3f %6.3f %6.3f` y `.SOB` `%9.3f %6.3f %6.3f`.
- **`.PRJ`:** dos de los diez son ficheros de proyección de ESRI (WKT), no proyectos de MDT; el lector los rechaza con un error claro (T6.2).

## 11. Actualizaciones tras T1.4 (20/11/2026)
- **Rutas de cabecera:** el modelo de `.LON`/`.TRA` guarda el **texto bruto** de cada línea `*ruta` (para la ida y vuelta, RF-10/RF-11) y expone `EjePath`/`SurfacePath` **decodificadas** (`|` → espacio; UTF-8 si los bytes son UTF-8 válido y Windows-1252 si no); al escribir una ruta nueva los espacios pasan a `|`. La codificación de una ruta **nueva** (ANSI o UTF-8) se comprueba en T8.3 abriendo el fichero en tcpMDT. En `.lgn`/`.tgn` los espacios se conservan y la tercera ruta (superficie) está en UTF-8.
