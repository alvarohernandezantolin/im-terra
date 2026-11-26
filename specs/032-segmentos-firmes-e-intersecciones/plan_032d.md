# Plan interno 032d — Intersecciones de viales en bocina

**Estado:** Aprobado (26/11/2026; se desarrolla la 032d1) · **Spec:** `spec_032d.md` (Aprobada 26/11/2026) · **Sin código en este documento.**

## 1. Resumen de la solución
Un módulo nuevo `IMTerra.Core/Junction/` (sin CAD) que construye la bocina **por composición** de lo que ya existe: el **eje** se arma como una poligonal de tres vértices (punto de enganche en el vial principal, **punto de intersección (PI) de las dos tangentes** y punto de enganche en el vial secundario) a la que se inserta la curva con las rutinas de la 006 (`AxisBuilder.InsertCurves` para recta–curva–recta y `AxisClothoid.Insert` para clotoide–curva–clotoide); la **rasante** se construye con `GradeLine` a partir de las cotas de los dos viales; el **peralte** y la **sección** con `TypicalSection`/`SectionParameters`; los **transversales** con `CrossGenerate` y el **terreno modificado** con las rutinas de la 007. El resultado de cada paso se **escribe en el segmento de la bocina** (`.ITSEG` con eje, rasante, transversales, peralte y sección en su subcarpeta). Se entrega en dos partes: **032d1** (eje, segmento y rasante; RF-1 a RF-5) y **032d2** (transversales, sección con peralte y terreno modificado; RF-6 a RF-9).

## 2. Módulos
### 2.1 Núcleo (`IMTerra.Core`, sin CAD)
| Módulo | Contenido | RF |
|---|---|---|
| `Junction/JunctionInput.cs` (nuevo) | `JunctionRoad` (eje `PlanAxis` y rasante `GradeLine` de un vial, con su nombre), `JunctionHook` (vial, P.K. de tangencia, lado y desplazamiento de enganche) y `JunctionOptions` (tipo `RCR`/`CCC`/`Designar`, radio, parámetros de entrada y salida, lado de la bocina). | RF-1 |
| `Junction/JunctionAxis.cs` (nuevo) | `JunctionAxis.Build(main, secondary, hookMain, hookSecondary, options)`: punto de enganche = punto del eje en el P.K. desplazado el vector de enganche (normal al eje); tangentes = direcciones de cada vial en su punto; PI por intersección de rectas; el eje de la bocina se obtiene insertando la circular (o las clotoides) con las rutinas de la 006; para «Designar» se toma el eje dado y se comprueba su tangencia. Errores con los mensajes de tcpMDT. | RF-1, RF-2 |
| `Junction/JunctionSegment.cs` (nuevo) | Nombre `<principal>-<secundario>-Final-<lado>`, subcarpeta y escritura del segmento de la bocina (`.EJE` y `.ITSEG`) y de cada componente que se vaya añadiendo; relectura. | RF-3 |
| `Junction/JunctionGrade.cs` (nuevo) | Rasante por defecto de la bocina: vértice inicial y final con la cota de cada vial en su tangencia y un vértice intermedio en el P.K. medio; inserción de los vértices en los puntos donde el eje corta a cada vial y acuerdo vertical (Kv) editable; escritura del `.RAS`. | RF-4 |
| `Junction/JunctionTransversals.cs` (nuevo, 032d2) | Transversales del enlace sobre una superficie: normales al eje de la bocina, longitud a izquierda y derecha e intervalo; recorte por las **líneas de frontera** (polilíneas 2D) con `CrossGenerate`; error «El eje de enlace no corta con la superficie»; escritura del `.TRA`. | RF-6 |
| `Junction/JunctionSection.cs` (nuevo, 032d2) | Sección por defecto de la bocina (un carril de 2,5 m y un arcén exterior de 1,5 m peraltables, sin firme, taludes solo en el lado exterior), y **peralte** a lo largo del eje a partir de la polilínea 3D de referencia del vial principal; escritura del `.ITSEC` y del `.PER`; errores «debe de encontrarse en 3D» y «el segmento debe de contener un fichero de rasante». | RF-7 |
| `Junction/JunctionTerrain.cs` (nuevo, 032d2) | Terreno modificado de la bocina (taludes de desmonte y terraplén de la sección sobre la superficie de los transversales), nueva superficie y fusión con la de los viales; comprobación de que los dos enlaces son de la misma intersección. | RF-8 |
### 2.2 CAD / UI (`src/IMTerra`, fuentes compartidas)
| Módulo | Contenido | RF |
|---|---|---|
| `Commands/JunctionCommands.cs` (nuevo) | `ITENLACECREAR` (segmento principal y secundario, tangencias designadas o escritas, enganche, tipo y «Dibujar alineación» de prueba), `ITENLACERASANTE`; en la 032d2 `ITENLACETRANS`, `ITENLACESECCION` e `ITENLACEDIBUJAR`. | RF-5, RF-9 |
| `UI/JunctionSettings.cs`, `UI/PreviewsJunction.cs` (nuevos) | Opciones de cada comando (sección `Enlaces` de `config.xml`) y vista previa del eje con las tangencias, la circular o las clotoides sobre dos viales de muestra. | RF-5, RF-10 |
| `Plugin.cs`, `CommandTable.cs`, `README.md`, `Cad/JunctionProbe.cs` | `ITAYUDA`, botones, fila del README, cuentas de `MenuTests` y sonda `ITPRUEBAENLACE`. | RF-10 |

## 3. Decisiones de diseño (con alternativa descartada)
1. **Eje por composición:** poligonal de tres vértices + curva insertada con las rutinas existentes. *Descartada:* un resolutor nuevo de alineaciones (la 006 ya resuelve circulares y clotoides con tangencia).
2. **Enganche = desplazamiento normal al eje** del vial en el P.K. de tangencia (izquierda o derecha); en curvas la normal es la del punto; el vector de plataforma «elegido» de tcpMDT queda como un desplazamiento numérico (duda 1 de la spec).
3. **Tangentes = direcciones de los ejes de los viales** en los puntos de enganche; con direcciones paralelas no hay PI y se avisa.
4. **Segmento de la bocina escrito paso a paso:** cada comando añade su componente al `.ITSEG` ya creado (como tcpMDT), con la comprobación de la 032a.
5. **Rasante por defecto lineal** con un vértice intermedio a la cota media y sin acuerdo; el acuerdo (Kv) se añade al editar; los vértices «insertados» se colocan donde el eje corta a cada vial (en planta).
6. **Peralte por la polilínea de referencia:** pendiente transversal de la plataforma = pendiente entre el eje y la polilínea de referencia proyectada; sin observar, regla propia y reserva.
7. **Terreno modificado por transversales** (como la 007 y la 036): superficie de proyecto sobre los perfiles generados.
8. **Dos partes (D-3):** la 032d2 solo se emprende cuando la 032d1 esté validada; si resulta inviable, se declara.

## 4. Orden de trabajo (detalle en `tasks_032d.md`)
**032d1:** T0 referencias y casos de prueba (los `.EJE/.RAS/.PER` de Ejemplo14 leídos y dos viales construidos) → T1 `JunctionAxis` (RCR) → T2 `JunctionAxis` (CCC y designar) → T3 segmento de la bocina → T4 rasante → T5 `ITENLACECREAR` e `ITENLACERASANTE` → T6 integración y sonda → T7 validación. **032d2:** T8 transversales → T9 sección y peralte → T10 terreno modificado → T11 comandos → T12 integración y sonda → T13 validación.

## 5. Estrategia de pruebas
| Prueba (`CoreTests`, `TestJunction…`) | Oráculo / propiedad | RF |
|---|---|---|
| `JunctionReference` | los `.EJE`, `.RAS` y `.PER` de Ejemplo14 se leen y cumplen sus invariantes (radios 314,16 y 20,66, parámetro 10, largos 26,470 y 24,000, Kv 49,205 y 32,409, una fila de peralte por metro) | RF-1 |
| `JunctionAxisRcr` | dos viales rectos a 90° y a ángulo agudo: el eje empieza y acaba en los enganches con la dirección de cada vial (continuidad a 1e-6 rad), circular del radio dado, longitud analítica | RF-1 |
| `JunctionAxisClothoid` | clotoides de parámetros dados y circular; tangencia y largo analítico; parámetros que no caben dan el error | RF-1, RF-2 |
| `JunctionSegment` | nombre, subcarpeta, escritura y relectura del segmento | RF-3 |
| `JunctionGrade` | cotas de los extremos = las de cada vial, vértice intermedio, inserción en los cruces y acuerdo | RF-4 |
| `JunctionTransversals` | terreno plano e inclinado: perfiles normales al eje, recorte por fronteras y error sin corte | RF-6 |
| `JunctionSection` | sección por defecto, peralte con una polilínea de pendiente conocida y errores | RF-7 |
| `JunctionTerrain` | casos construidos con resultado analítico | RF-8 |
| Sonda `ITPRUEBAENLACE` (BricsCAD V25) | recorrido del flujo con dos viales de prueba y recorrido manual de los cuadros | RF-5, RF-9, RF-10 |

## 6. Riesgos
1. **Sin oráculo de entrada:** el eje de Ejemplo14 no se puede reproducir; solo propiedades y casos analíticos.
2. **Dudas 1 a 5 de la spec** (enganche, reglas de la alineación, rasante, peralte, fronteras y fusión) resueltas con reglas propias y reserva declarada.
3. **Tamaño XL:** la 032d2 es la más arriesgada; se evalúa al terminar la 032d1.
4. **Reutilización de la 006/007:** si las rutinas de inserción de curva exigen datos que la bocina no tiene (vértices de un `PlanAxis` existente), se adaptan sin cambiar su comportamiento (pruebas de la 006 intactas).
5. **Terreno modificado de dos bocinas:** la fusión puede dar solapes; se detecta y se avisa.
6. **AutoCAD sin probar.**

## 7. Cobertura de requisitos
RF-1, RF-2 (T1, T2) · RF-3 (T3) · RF-4 (T4) · RF-5 (T5) · RF-6 (T8) · RF-7 (T9) · RF-8 (T10) · RF-9 (T11) · RF-10 (T6, T12). RNF-2 se mide en T2 y T8.

## 8. Dependencias, formatos y configuración
Sin dependencias nuevas ni formatos nuevos (`.EJE`, `.RAS`, `.TRA`, `.PER`, `.ITSEC` e `.ITSEG` ya existentes). Configuración: sección nueva `Enlaces` en `config.xml` (opciones de los comandos), solo campos nuevos.
