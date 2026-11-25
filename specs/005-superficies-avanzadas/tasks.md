# Tareas — Spec 005: superficies avanzadas (roturas, contorno, islas, edición y escritura de `.SUP`)

**Spec:** [`spec.md`](spec.md) (Aprobada 20/11/2026) · **Plan:** [`plan.md`](plan.md) (Aprobado 20/11/2026) · **Estado de las tareas:** 43 de 44 subtareas hechas.
**Reglas de trabajo** (`00_Arranque\PROMPT_ARRANQUE.md` §Paso 5): una subtarea cada vez; **tests primero**; al terminar compilar y ejecutar `CoreTests` mostrando la salida real; marcar aquí con los RF cubiertos; **commit en `desarrollo_samuel`** (un commit por subtarea, en castellano: `T1.2 (RF-3): …`; **sin push ni PR**); seguir con la siguiente sin preguntar, **parando solo** ante una duda real, una decisión de Samuel o una acción externa.
**Comandos** (desde `C:\Samuel\Software_en_desarrollo\IM-Terra\im-terra`): `dotnet build src/IMTerra.Core -c Release` · `dotnet build tests/CoreTests -c Release` · `tests\CoreTests\bin\Release\CoreTests.exe "C:\MDT75 Ejemplos" <salida>` (con `ITCP_SIN_RED=1`; `ITCP_SIN_EJEMPLOS25=1` omite las pruebas con ejemplos). Compilación BricsCAD: `dotnet build src/IMTerra.BricsCad -c Release -p:BricsDir="C:\Program Files\Bricsys\BricsCAD V25 en_US" -p:BricsTarget=net48 -p:Etapa=Completa`. Línea base conocida: **98 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5).
**Convenciones de código:** C# `LangVersion` 8; net46 sin `ValueTuple`; identificadores en inglés y mensajes en castellano con tildes; todos los tipos en el espacio de nombres `IMTerra.Core` (carpeta `Surface/`); nada de CAD en el núcleo; culturas invariantes; métodos de prueba `TestSurface*` en `tests/CoreTests/Surface*Tests.cs` y una línea `Run("Superficie: …", …)` en `Program.cs`. Los ficheros de Aplitop y los dibujos de tcpMDT no se copian al repo. Las pruebas y capturas de tcpMDT se guardan **solo** en `Referencias\Analisis_tcp_MDT`.
**Decisiones de Samuel al aprobar el plan (20/11/2026):** cota del vértice insertado en un cruce = **media** de las dos cotas interpoladas, con aviso; nombres de comandos `ITSUPGUARDAR`, `ITSUPCONTORNO`, `ITSUPEDITAR` y ampliar `ITSUPCREAR`; mediciones F0 **antes** de la escritura (F3).

Leyenda: `[ ]` pendiente · `[x]` hecha. Duración estimada entre paréntesis.

**Orden de ejecución:** T1 → T2 → T3 → T0 (mediciones en tcpMDT, de una vez) → T4 → T5 → T6 → T7 → T8. (T0 se numera aparte por ser la fase F0 del plan; se hace antes de T4 para no escribir el `.SUP` con campos sin medir, y ninguna medición bloquea T1-T3 salvo que cambie una regla ya implementada.)

---

## T1. Malla, predicados y triangulación con roturas  (RF-1, RF-2, RF-5, RF-6, RF-12; D-1…D-6)  [plan F1]
Resultado: `SurfaceBuilder` genera una malla con las roturas como aristas y los cruces resueltos, sin aristas que se corten.

- [x] **T1.1 Línea base y andamiaje de pruebas (30 min).** Compilar núcleo (net46 y net8.0) y `CoreTests`; guardar la salida en `REGISTRO.md`. Crear `tests/CoreTests/SurfaceBaseTests.cs` con los ayudantes `Ex25(ruta)` y generadores de nubes (rejilla regular, aleatoria con semilla, casi colineales, coordenadas UTM grandes). *Hecho cuando:* compila y la línea base sigue en 98 OK / 11 fallos previos.
- [x] **T1.2 `TriMesh` y `Validate` (60 min). (RF-12; D-1)** Pruebas primero: construir desde `Delaunator`/`Tin`, vecinos recíprocos, orientación antihoraria, relación de Euler `A = V + T − 1`, detección de triángulo invertido, de vecino roto y de vértice suelto; conversión a/desde `Tin` sin pérdida. Implementar. *Hecho cuando:* pasan con mallas sintéticas y con las superficies de los `.SUP` de ejemplo (leídos como `Tin`).
- [x] **T1.3 Predicados robustos (45 min). (RF-1; D-3)** Pruebas primero: `Orient2D` e `InCircle` con puntos colineales, casi colineales, cocirculares y UTM grandes frente al cálculo exacto con `decimal`; coordenadas relativas al centro. Implementar con filtro de error y respaldo exacto. *Hecho cuando:* pasan 10 000 casos aleatorios y degenerados.
- [x] **T1.4 Triangulación base con topología (45 min). (RF-1, RF-6; D-1, D-3)** Pruebas primero: `prueba_puntos` (101 puntos) → **178 triángulos**; duplicados, traslado, lista vacía, 1-2 puntos, todos colineales (error claro); resultado idéntico al de `TinBuilder` en triángulos. Implementar `SurfaceBuilder.Build` sin restricciones sobre `TriMesh`. *Hecho cuando:* pasan y `TinBuilder` no cambia.
- [x] **T1.5 `BreaklineSet`: normalización y cotas (45 min). (RF-5, RF-6; D-6)** Pruebas primero: polilínea 2D con cota 0 / 3D / con arco discretizado / cerrada; cota del vértice por punto coincidente a ≤ 0,001 m, por Z de la polilínea o nula con aviso; vértices repetidos consecutivos; segmento de longitud cero. Implementar. *Hecho cuando:* pasan.
- [x] **T1.6 Inserción de aristas forzadas (90 min). (RF-1, RF-5; D-2, D-5, R-2)** Pruebas primero: diagonal forzada en una malla regular, varias roturas, rotura que pasa por un punto (parte el segmento), rotura sobre el borde, rotura que atraviesa muchas aristas, `prueba_rotura` (los segmentos son aristas; resto Delaunay). Implementar la inserción por intercambios (Sloan) con límite de iteraciones y `Validate` tras cada rotura en las pruebas. *Hecho cuando:* pasan y la malla es válida tras cada inserción.
- [x] **T1.7 Cruces de roturas (60 min). (RF-2; D-4)** Pruebas primero: cruce en X, en T, varios cruces, tramos solapados y colineales, cruce con cotas distintas (cota = **media**, con aviso) e iguales; no queda ninguna pareja de aristas que se corten. Implementar el cálculo previo de intersecciones y el partido de segmentos. *Hecho cuando:* pasan.
- [x] **T1.8 Progreso, cancelación y rendimiento (45 min). (RNF; D-14, R-5)** Pruebas primero: progreso creciente de 0 a 1; cancelar lanza `SurfaceException` sin resultado parcial; **200 000 puntos con 100 roturas en < 30 s**. Implementar `SurfaceException`, progreso y localización por paseo desde el último triángulo. *Hecho cuando:* pasan.

## T2. Contorno, islas, filtros y hallar contorno  (RF-3, RF-4, RF-7-RF-10; D-7, D-8)  [plan F2]
Resultado: el constructor aplica contorno, islas, ventana y filtros con los avisos de la spec.

- [x] **T2.1 Contorno e islas por relleno (75 min). (RF-3, RF-4; D-7)** Pruebas primero: contorno cuadrado, en L, cóncavo; isla dentro; islas que se tocan; isla fuera del contorno (aviso); contorno que deja fuera todos los puntos (error claro); varios contornos (error); contorno e islas son aristas de la malla. Implementar el forzado de las aristas y el relleno sin cruzar aristas restringidas. *Hecho cuando:* pasan.
- [x] **T2.2 Filtros y ventana (60 min). (RF-7, RF-8; D-8)** Pruebas primero: longitud máxima de arista, longitud mínima, triángulos planos, ventana rectangular, puntos de cota 0 ignorados (opción), con contadores de descartes y el orden de tcpMDT. Implementar y validar la malla tras filtrar (que no quede conectividad rota ni vértices huérfanos). *Hecho cuando:* pasan.
- [x] **T2.3 Avisos (30 min). (RF-9)** Pruebas primero: roturas fuera del contorno, roturas sin apoyo, cota nula, cruces, descartes; mensajes en castellano y contadores. Implementar `SurfaceReport`. *Hecho cuando:* pasan.
- [x] **T2.4 Hallar contorno (45 min). (RF-10)** Pruebas primero: `prueba_rotura` → polilínea 3D cerrada de **19 vértices** (la de «Hallar Contorno» de tcpMDT; `prueba_puntos` sola tiene 22 en el borde); superficie con isla → contorno exterior más islas; malla sin triángulos (error). Implementar `ContourFinder`. *Hecho cuando:* pasan.
- [x] **T2.5 Oráculo con los `.SUP` de ejemplo (45 min). (RF-1; criterio 2)** Reconstruir con `SurfaceBuilder` la nube de vértices de varios `.SUP` de 25 sin restricciones y comparar el número de triángulos con el del fichero (diferencias razonadas por cocircularidad). Registrar resultados. *Hecho cuando:* queda documentado el grado de coincidencia.

## T3. Lectura con topología y escritura del `.SUP`  (RF-11-RF-15; D-9, D-10, D-16)  [plan F3, sin cabecera de contorno/islas hasta T0]
Resultado: se escribe un `.SUP` válido a partir de una `TriMesh` y se lee con topología.

- [x] **T3.1 `SupFile.ReadMesh` (60 min). (RF-14; D-10)** Pruebas primero: los 35 `.SUP` de 25 legibles → malla válida (`Validate`) con indicadores de arista (normal / rotura) y capas; `Read` sigue dando el mismo `Tin`; los de 7.5 y `MollinaEje2.SUP` dan error claro «no soportado» (RF-15). Implementar. *Hecho cuando:* pasan.
- [x] **T3.2 `SupWriter` (90 min). (RF-11, RF-12, RF-13; D-9, D-16)** Pruebas primero: bytes frente a `formato_SUP.md` (longitud de cabecera 208, `"SUP\0"`, nombre `SUP-<nombre>` en la ranura 1, contadores 184/188, tabla de capas, `nV`, aristas de 46 bytes con la orientación `e1…e4`, cola por vértice); tamaño = `208 + capas + 4 + 24·nV + 8 + 46·nA + 8 + 12·nV`; rotura = indicador 4; fichero existente → no se sobrescribe; escritura atómica; malla inválida → error antes de escribir. Implementar con la plantilla embutida (ranuras sin basura). *Hecho cuando:* pasan.
- [x] **T3.3 Ida y vuelta con los ejemplos (45 min). (RF-14; criterio 3)** Leer cada uno de los 35 `.SUP` de 25, escribirlo, leerlo y comparar vértices, cotas, triángulos y aristas de rotura; comparar también la escritura de `prueba_puntos` con el prototipo `proto_puntos.SUP` (misma longitud y topología equivalente). *Hecho cuando:* 35/35 idénticos.
- [x] **T3.4 Reconstrucción completa (30 min). (RF-11, RF-14)** Construir con `SurfaceBuilder` una superficie con roturas, escribirla y leerla: mismas roturas como aristas marcadas. *Hecho cuando:* pasa.

## T0. Mediciones en tcpMDT 25  (cierran las dudas de la spec; plan F0)
Resultado: cada duda abierta queda medida (regla confirmada) o documentada como límite. Se usa BricsCAD V25 ya abierto (control de pantalla y puente; sin `open_application`), solo dentro de `Analisis_tcp_MDT`, y se registra en `Funciones_probadas.md` §21 y en `formato_SUP.md`.

- [ ] **T0.1 Contorno e islas en el `.SUP` (60 min). (RF-3, RF-4, RF-11; duda 2)** Guardar con tcpMDT tres superficies de prueba (con contorno, con islas, con ambas) y comparar su `.SUP` con el del mismo conjunto sin ellos (indicadores de arista `0x40/0x44`, ranuras de nombre, contadores de la cabecera, tabla de capas). *Hecho cuando:* se sabe qué marcas escribir (o queda documentado que no son necesarias para abrir el fichero).
- [x] **T0.2 Cabecera con ranura a cero (20 min). (RF-11; D-9)** Abrir en tcpMDT `proto_puntos_ceros.SUP` y comprobar *Información*. *Hecho cuando:* se sabe si la cabecera sin basura es aceptada.
- [x] **T0.3 `MollinaEje2.SUP` (60 min). (RF-14, RF-15; duda 3)** Analizar con el analizador de `Analisis_tcp_MDT` por qué el lector falla (nº de aristas), decidir variante soportada o error claro. *Hecho cuando:* queda una de las dos cosas decidida y registrada.
- [x] **T0.4 Cruce de roturas en tcpMDT (45 min). (RF-2; D-4, duda 1)** Triangular con tcpMDT dos roturas que se cruzan con cotas distintas y leer qué hay en el cruce (vértice añadido, cota, nº de triángulos). *Hecho cuando:* la regla de la media queda confirmada o corregida (si cambia, se avisa a Samuel).
- [x] **T0.5 Capas de rotura en el `.SUP` (30 min). (RF-14)** Con tres capas de rotura, ver cómo se vinculan las aristas con la tabla de capas (indicador o valor). *Hecho cuando:* la regla queda documentada y T3 ajustada si hace falta.
- [x] **T0.6 Apertura de un `.SUP` escrito por IM-Terra (45 min). (criterio 3)** Con el escritor de T3, generar `.SUP` de `prueba_puntos`, `prueba_rotura` y un ejemplo grande; abrirlos con tcpMDT 25 (*Establecer superficie actual* + *Información*) y comparar con los números del original. *Hecho cuando:* coinciden triángulos, vértices, áreas, perímetros y cotas.

## T4. Ajustes de la escritura tras las mediciones  (RF-11; plan F3)
- [x] **T4.1 Aplicar T0.1, T0.2 y T0.5 al escritor (45 min).** Pruebas primero con los bytes medidos; implementar las marcas de contorno/islas y capas; actualizar `formato_SUP.md` y `docs/formato-sup.md`. *Hecho cuando:* pasan y T0.6 se repite con el resultado correcto.

## T5. Comandos de creación y guardado en CAD  (RF-23-RF-25; D-15)  [plan F4]
Resultado: `ITSUPCREAR` con roturas/contorno/islas/filtros, `ITSUPGUARDAR` e `ITSUPCONTORNO`, verificados en BricsCAD V25.

- [x] **T5.1 Opciones y configuración (60 min). (RF-23, RF-25)** Ampliar `SurfaceCreateOptions` (roturas, contorno, islas, filtros, ventana) con valores por defecto y lectura tolerante de `config.xml` antiguos; añadir vista previa en `Previews*.cs`; prueba de ida y vuelta de la configuración. *Hecho cuando:* pasa la prueba de config y el diálogo se abre con valores por defecto.
- [x] **T5.2 `SurfaceService` con roturas (75 min). (RF-23)** Selección de roturas, contorno e islas (polilíneas 2D/3D/arcos), conversión a `Core`, aviso de cruces con marca en el dibujo, progreso/Esc como en la 008. *Hecho cuando:* compila en BricsCAD y funciona sobre `prueba_rotura`.
- [x] **T5.3 `ITSUPGUARDAR` (45 min). (RF-24)** Guarda la superficie actual en `.SUP` (nombre propuesto, no sobrescribe sin confirmar). *Hecho cuando:* compila y el fichero se abre en tcpMDT.
- [x] **T5.4 `ITSUPCONTORNO` (45 min). (RF-10, RF-24)** Dibuja el contorno (polilínea 3D cerrada) e islas en las capas indicadas. *Hecho cuando:* en `prueba_rotura` dibuja 19 vértices.
- [x] **T5.5 Ayuda, README y cinta (30 min). (RF-25)** Filas en README e `ITAYUDA`, botones en `RibbonBuilder`. *Hecho cuando:* compila y los comandos aparecen.
- [x] **T5.6 Verificación en vivo en BricsCAD V25 (60 min).** Cargar el DLL (`NETLOAD`) y ejecutar `ITSUPCREAR` con las roturas de prueba, `ITSUPGUARDAR`, `ITSUPCONTORNO`; comparar con tcpMDT. *Hecho cuando:* queda anotado en `REGISTRO.md` y en `VALIDACION.md`.

## T6. Edición en el núcleo  (RF-16-RF-22; D-11, D-12, D-13)  [plan F5]
Resultado: operaciones de edición sobre `TriMesh` con `Validate` tras cada una y deshacer.

- [x] **T6.1 Invertir diagonal (45 min). (RF-16)** Pruebas: cuadrilátero convexo (se intercambia), no convexo y arista de rotura/contorno (se rechaza con mensaje). Implementar. *Hecho cuando:* pasan.
- [x] **T6.2 Borrar triángulo y borrar líneas (45 min). (RF-18)** Pruebas: triángulo del borde, interior (deja hueco/isla), líneas de rotura (se desmarcan). Implementar. *Hecho cuando:* pasan.
- [x] **T6.3 Insertar línea (75 min). (RF-17; D-12)** Pruebas: línea que cruza varios triángulos, sobre vértices existentes, con cota; reutiliza la inserción de aristas forzadas. Implementar. *Hecho cuando:* pasan y la malla es válida.
- [x] **T6.4 Editar vértice y bloquear cota (45 min). (RF-19; D-13)** Pruebas: cambiar solo cota; mover XY (borrar + insertar); cota bloqueada. Implementar. *Hecho cuando:* pasan.
- [x] **T6.5 Borrar vértice (60 min). (RF-19; D-12, R-6)** Pruebas: vértice interior, de borde, de rotura (se rechaza o se avisa); cavidad cóncava retriangulada. Implementar. *Hecho cuando:* pasan.
- [x] **T6.6 Incorporar puntos y polilíneas (60 min). (RF-20)** Pruebas: punto dentro/fuera del contorno, sobre arista (parte), duplicado; polilíneas con cotas. Implementar. *Hecho cuando:* pasan.
- [x] **T6.7 Cambiar cotas (30 min). (RF-21)** Pruebas: suma, fijar, factor sobre una selección; respeto de cotas bloqueadas. Implementar. *Hecho cuando:* pasan.
- [x] **T6.8 Deshacer y propiedad aleatoria (60 min). (RF-22; D-11)** Pruebas: deshacer devuelve la malla idéntica; tras 5 000 ediciones aleatorias `Validate` no falla; límite de 10 niveles. Implementar. *Hecho cuando:* pasan.

## T7. Comando de edición en CAD  (RF-24; D-15)  [plan F6]
- [x] **T7.1 `ITSUPEDITAR` con palabras clave (90 min). (RF-16-RF-22, RF-24)** Bucle de comando (Invertir, Insertar, BorrarTriángulo, BorrarLíneas, EditarVértice, BorrarVértice, Incorporar, CambiarCotas, Deshacer, Salir), redibujo de la superficie tras cada edición, mensajes en castellano. *Hecho cuando:* compila.
- [x] **T7.2 Verificación en vivo (60 min).** En BricsCAD V25 con una superficie de prueba: cada operación, deshacer, guardar `.SUP` tras editar y abrirlo en tcpMDT. *Hecho cuando:* queda anotado en `REGISTRO.md` y `VALIDACION.md`.

## T8. Paridad, validación y cierre  [plan F7]
- [x] **T8.1 Paridad net8.0 (30 min).** Arnés externo `net8_harness` con los mismos números que net46. *Hecho cuando:* coinciden.
- [x] **T8.2 Documentación en el repo (30 min).** `docs/formato-sup.md` con palabras propias, filas en README/`ITAYUDA`, comentarios en los comandos. *Hecho cuando:* revisada.
- [x] **T8.3 `VALIDACION.md` (45 min).** RF cumplidos, criterios, reservas (AutoCAD sin probar, capas, variantes del `.SUP`, etc.). *Hecho cuando:* está completo.
- [x] **T8.4 Cierre (30 min).** `FICHA.md`, `REGISTRO.md`, `ORDEN.md`, texto de PR en `pr.md` (sin crear el PR), commit final y memoria. *Hecho cuando:* todo coherente y `desarrollo_samuel` verde; sin push.
