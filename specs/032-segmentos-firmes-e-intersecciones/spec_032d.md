# Spec interna 032d — Intersecciones de viales en bocina: enlace, rasante, transversales, sección y terreno modificado

**Estado:** Aprobado (26/11/2026; se desarrolla la 032d1) · **Fase:** E2 · **Depende de:** 006/007/008 (ejes, rasantes, secciones y terreno modificado), 032a (`.ITSEG`), 032b1 (capas), 034a (obtener transversales), 036 (volúmenes por perfiles), 009 (listados) · **Estimación:** XL (10-15 días); **se desarrolla en dos partes, 032d1 y 032d2** (D-3)

## Contexto y objetivo
tcpMDT construye la **intersección en bocina** entre un **vial principal** y un **vial secundario** con cinco comandos que se ejecutan por orden, **una vez por cada abanico** (izquierdo y derecho), y que van construyendo un **segmento nuevo por bocina** [REF cap.13 pp.6-10; USU cap.14]: **Crear Enlace** (eje de la bocina entre dos puntos de tangencia), **Calcular Rasante del Enlace**, **Calcular Transversales del Enlace**, **Calcular Sección del Enlace** y **Dibuja Enlace** (terreno modificado y superficie nueva). Esta spec reproduce el flujo con segmentos `.ITSEG` de IM-Terra y las funciones que ya existen (ejes, clotoides, rasantes, transversales, secciones y terreno modificado).

## Lo observado y lo que se sabe
- **[REF/USU] Flujo y mensajes** en `Vial_firmes_intersecciones.md` §3.4 (cinco pasos con sus mensajes de `ejes.msg`: «No existe intersección entre el eje principal y el secundario», «El punto de tangencia no proyecta en el eje principal/secundario», «El eje de enlace no corta con la superficie», «La polilínea de referencia debe de encontrarse en 3D», «El segmento debe de contener un fichero de rasante para poder generar la sección»…).
- **[REF cap.13 p.7] Crear Enlace:** diálogo con el segmento del vial principal y el del secundario, **dos puntos de tangencia** (inicio y fin de la bocina), **vector de enganche** del eje en cada vial, y **tipo de alineación**: **Recta–Curva–Recta** (radio), **Clotoide–Curva–Clotoide** (parámetro de entrada, radio y parámetro de salida) o **Designar** (un eje o polilínea ya dibujado); «Dibujar Alineación» prueba la alineación; el segmento se llama `<principal>-<secundario>-Final-<lado>`.
- **[APP, Ejemplo14\resultado] Referencia de salida (legible):** las dos bocinas tienen cada una `.EJE` (4 vértices: un arco de 314,16 m de radio, una clotoide de parámetro 10 y una circular de 20,66 m; 26,470 m y 24,000 m de largo), `.RAS` (5 vértices: extremos, el vértice intermedio por defecto y los dos insertados; p. ej. izquierda 487,490 / 487,410 / 486,641 con acuerdo de Kv 49,205 / 486,411 / 486,545) y `.PER` con una fila por metro (peralte de ±2 % a ±33 %, calculado por la geometría de la intersección). **No se dispone de los datos de entrada** (`Eje1.SEG` y `Eje2.SEG` son binarios y los puntos de tangencia no se guardan en claro; el `.sdb` solo tiene el rango de PK y unas coordenadas).
- **[REF] Rasante del enlace:** se crea sola con un vértice en el P.K. intermedio y se adapta al vial principal y al secundario insertando vértices en los puntos de intersección y modificando la cota con «Acuerdo Vertical».
- **[REF] Transversales del enlace:** del estado actual del terreno, entre dos **líneas de frontera** (polilíneas) con longitud a izquierda y derecha suficiente e intervalo pequeño.
- **[REF] Sección del enlace:** pide la **polilínea 3D de referencia** del vial principal; en el ejemplo, **un carril de 2,5 m y un arcén exterior de 1,5 m**, ambos peraltables, sin firme, con **taludes solo en el lado exterior de la bocina**; el peralte sale de la geometría (referenciar a polilínea «Sólo en DX»).
- **[REF] Dibuja Enlace:** terreno modificado de la bocina y nueva superficie, con taludes de desmonte y terraplén, cálculo de volumen y tamaño de celda, «Modificar enlace calculado antes de fusionar» y fusión de las dos bocinas.
- **[CÓDIGO] Ya existe:** `PlanAxis`, clotoides y radios (006), `GradeLine`, `TypicalSection` y `SectionSolver`, `SegmentFiles`/`RoadSegment`, `CrossGenerate`, `ProjectSection`/terreno modificado (007) y `CrossVolume` (036).
- **Sin observar:** el diálogo de Crear Enlace con sus valores por defecto, el cálculo del peralte de la bocina, el diálogo de terreno modificado del enlace, la fusión de bocinas y los mensajes con datos.

## Usuarios
Gabinetes de proyecto que resuelven accesos (bocinas) a una carretera.

## Historias de usuario
- H1: Quiero **crear el eje de una bocina** entre un vial principal y uno secundario eligiendo los puntos de tangencia, los vectores de enganche y el tipo de alineación.
- H2: Quiero la **rasante del enlace** adaptada a las dos rasantes.
- H3: Quiero los **transversales del enlace** limitados por las fronteras.
- H4: Quiero la **sección de la bocina** con el peralte que sale de la intersección.
- H5: Quiero el **terreno modificado** de cada bocina y de la intersección completa.

## Requisitos funcionales
### 032d1 — eje y rasante
- RF-1: EL SISTEMA calculará el **eje de la bocina**: dados el eje del vial principal y el del secundario (de sus segmentos), el **P.K. de tangencia** en cada uno, el **vector de enganche** (desplazamiento al eje de cada vial, a izquierda o derecha) y el tipo, devolverá un eje (`PlanAxis`) que **empieza y termina tangente a los dos viales** en los puntos de tangencia: **Recta–Curva–Recta** (rectas tangentes y circular de radio dado) o **Clotoide–Curva–Clotoide** (parámetros de entrada y salida y radio); **Designar** toma un eje o polilínea.
- RF-2: LOS errores seguirán los mensajes de tcpMDT: sin intersección entre los viales, tangencia que no proyecta en el eje, radio o parámetro que no cabe entre las tangencias.
- RF-3: EL SISTEMA creará el **segmento de la bocina** `<principal>-<secundario>-Final-<lado>` en una subcarpeta con su nombre, con el eje escrito (`.EJE`) y el `.ITSEG`; el nombre y el lado (izquierda o derecha) los da el usuario.
- RF-4: EL SISTEMA generará la **rasante del enlace** por defecto con un vértice en el P.K. intermedio y la adaptará a los viales: cota en los extremos igual a la de cada rasante en su tangencia, vértices insertados en los puntos donde el eje corta a cada vial y acuerdo vertical (Kv) editable; se incorpora al segmento.
- RF-5: LOS comandos **`ITENLACECREAR`** (eje y segmento, con «Dibujar alineación» de prueba) e **`ITENLACERASANTE`** con cuadro, vista previa y sondas.
### 032d2 — transversales, sección y terreno modificado
- RF-6: EL SISTEMA obtendrá los **transversales del enlace** del terreno actual, perpendiculares al eje de la bocina, con longitud a izquierda y derecha e intervalo dados y **recortados por las líneas de frontera**; se guardan en el segmento (`.TRA`); error «El eje de enlace no corta con la superficie».
- RF-7: EL SISTEMA definirá la **sección de la bocina**: la del ejemplo por defecto (un carril de 2,5 m y un arcén exterior de 1,5 m peraltables, sin firme, taludes solo en el lado exterior), editable, y **calculará el peralte** a lo largo del eje a partir de la **polilínea 3D de referencia** del vial principal (inclinación de la plataforma en la zona del enlace) guardándolo en el `.PER` del segmento; error si la polilínea no es 3D o el segmento no tiene rasante.
- RF-8: EL SISTEMA obtendrá el **terreno modificado de la bocina** (taludes de desmonte y terraplén, tamaño de celda opcional) y la **nueva superficie**, y fusionará las dos bocinas con el terreno de los viales; avisa si los enlaces seleccionados no son de la misma intersección.
- RF-9: LOS comandos **`ITENLACETRANS`**, **`ITENLACESECCION`** e **`ITENLACEDIBUJAR`**.
### Integración
- RF-10: Panel, `ITAYUDA`, README, `MenuTests` y sondas de BricsCAD V25 (`ITPRUEBAENLACE`) con cada cuadro y su vista previa.

## Requisitos no funcionales
- RNF-1: Sin dependencias nuevas; el eje, la rasante, los transversales y el peralte usan los formatos de MDT ya soportados y el segmento el `.ITSEG`; la configuración gana la sección `Enlaces` solo con campos nuevos.
- RNF-2: Un eje de bocina se calcula en menos de 50 ms y 500 transversales en menos de 2 s.

## Criterios de aceptación y pruebas
1. **Propiedades geométricas (Crear Enlace):** el eje empieza y acaba en los puntos de tangencia con la dirección del vial en cada uno (tangente continua a 1e-6 rad), la circular tiene el radio dado, las clotoides el parámetro dado, y la longitud total y las tangencias coinciden con la solución analítica de casos construidos (dos rectas con cruce a 90° y a ángulo agudo, radio y parámetros).
2. **Referencia de Ejemplo14:** el `.EJE`, el `.RAS` y el `.PER` de las bocinas se **leen** con las rutinas de IM-Terra y se comprueban sus invariantes (continuidad, radios 314,16 y 20,66, parámetro 10, P.K. final 26,470 y 24,000, rasante con acuerdo de Kv 49,205 y 32,409); **no se reproducen** porque faltan los datos de entrada.
3. **Rasante, transversales, sección y terreno:** casos construidos (terreno plano e inclinado, vial recto y curvo) con resultado analítico; el peralte por la polilínea de referencia, con una polilínea de pendiente conocida.
4. **BricsCAD V25:** sonda con el recorrido del flujo en un dibujo de dos viales de prueba; recorrido manual de los cuadros; compila Completa y Mínima; AutoCAD sin probar.

## Decisiones tomadas
- **D-1 (alcance, 26/11/2026):** **flujo completo** de cinco pasos con segmentos propios `.ITSEG`; riesgo alto por falta de oráculo de entrada, aceptado por Samuel.
- **D-2 (sin lectura de `.SEG`):** los viales principal y secundario son segmentos `.ITSEG` o los ejes y rasantes de sus ficheros; **no se leen** los `.SEG` de tcpMDT.
- **D-3 (partes):** **032d1** (RF-1 a RF-5: eje y rasante) y **032d2** (RF-6 a RF-9: transversales, sección y terreno modificado); RF-10 en cada una. Se desarrolla primero la 032d1.

## Dudas abiertas
1. **Vector de enganche:** qué punto exacto del vial es el origen de la bocina (borde de un vector de plataforma: ¿carril, arcén?) y cómo se mide para un vial con peralte; sin observar.
2. **Reglas de la alineación:** dirección de las rectas y de la clotoide y qué elemento hace de cada tramo (el `.EJE` de Ejemplo14 empieza con un arco de 314 m: ¿es la continuación del vial?); la solución propia es la geométrica estándar.
3. **Rasante por defecto:** reglas de la cota del vértice intermedio y de los vértices «insertados»; solo se conoce el resultado de Ejemplo14.
4. **Peralte de la bocina** por la polilínea de referencia («Sólo en DX»): fórmula sin observar; el `.PER` de Ejemplo14 (hasta ±33 %) no se puede reproducir sin la polilínea.
5. **Fronteras de los transversales y fusión de bocinas:** dónde acaba cada perfil y cómo se fusionan dos terrenos modificados; sin observar.
6. **Tamaño y riesgo:** XL sin oráculo de entrada; si 032d2 resulta inviable, se declara y se entrega solo la 032d1.

## Fuera de alcance
Lectura y escritura de los `.SEG`/`.SCC`/`.sdb` de tcpMDT, el diálogo gráfico de designación de tangencias con imagen explicativa, la ventana de proyecto, ejemplos con tres o más viales, glorietas y la actualización de dibujos existentes.
