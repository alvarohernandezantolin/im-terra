# Plan interno 037 — Transversales esviados (`.TRE`) y editor de perfiles por P.K.

**Estado:** Hecho (25/11/2026) · **Spec:** `spec_037.md` (Aprobada 25/11/2026) · **Sin código en este documento.**

## 1. Resumen de la solución
Se reutiliza todo lo de la 034: un corte esviado es un `TraProfile` con un **esviaje**; `CrossGenerate` aprende a muestrear sobre una recta girada; `TraFile`/`CrossListing`/`CrossDrawer`/`ITTRALISTAR`/`ITTRADIBUJAR` funcionan con `.TRE` con cambios pequeños. El editor es un **modelo de edición sin CAD** (`IMTerra.Core`) más una **ventana WinForms** con un control de dibujo GDI+ (`src/IMTerra/UI`). No hay dependencias nuevas ni cambios de formato de fichero; sí una sección nueva en `config.xml` (D-7).

## 2. Módulos
### 2.1 Núcleo 037a (`IMTerra.Core`, sin CAD)
| Módulo | Contenido | RF |
|---|---|---|
| `Road/TraFile.cs` (cambio) | `TraProfile.Skew` (gon, 0 en un `.TRA`); `CrossEdit.Clone` y las operaciones que copian perfiles lo conservan. `TraFile` no lo escribe. | RF-1 |
| `Road/TreFile.cs` (nuevo) | `TreFile.Read/Parse/ToText/Write` → `TraDocument` con `Skew` por perfil: línea `n,esviaje`, `n` vértices; Latin-1, CRLF, `%8.3f`, sin cabecera; incidencias si `n` no coincide. Reutiliza el formateo de vértice de `TraFile`. | RF-1 |
| `Cross/SkewGroups.cs` (nuevo) | `SkewGroup {PkStart, PkEnd, Interval, Skew}`, `TedFile.Read/Write` (CSV), `Validate` (mensajes de tcpMDT) y `Expand(axis)` → lista `(pk, skew)` (PK inicial + n × intervalo y el final; orden: por grupo). | RF-2, RF-5 |
| `Cross/CrossGenerate.cs` (cambio) | `ProfileSkewed(axis, surface, pk, skew, o)` y `GenerateSkewed(axis, surface, groups, o)`. `Profile` pasa a delegar con esviaje 0 (RF-4 por construcción). | RF-3, RF-4 |
| `Cross/CrossListing.cs` (cambio) | `Skews(doc)` → `ListingTable` P.K./Esviaje (3 decimales). | RF-6 |
| `CrossDraw/*` (cambio) | `CrossDrawOptions.ShowSkew`, `SkewPrefix = "Esv="`, decimales 1; `CrossDrawer.Build` añade el texto en `-TEXTO` junto a la cota; `CrossLink` guarda el esviaje por perfil. | RF-7 |
### 2.2 Núcleo 037b (`IMTerra.Core`)
| Módulo | Contenido | RF |
|---|---|---|
| `Cross/ProfileEditModel.cs` | Documento, PK actual, vértices seleccionados, pila de deshacer/rehacer **por PK** (cada entrada guarda PK, puntos antes y después; «eliminar PK» también se puede deshacer), operaciones: `MoveVertex`, `SetCode`, `InsertVertex`, `DeleteVertex`, `DeleteRange`, `DeleteInWindow`, `AddProfile(points)` (dibujar), `MergeProfiles`, `DeleteProfile`. Reglas del manual: sin dos cotas a la misma distancia (se rechaza con mensaje), un vértice movido se acota entre sus vecinos (a ≥ 1 mm), el vértice del eje (|d| < 1 mm) no se borra y solo cambia de cota. | RF-12 |
| `Cross/ProfileView.cs` | Matemática del visor sin dibujar: ventana mundo↔pantalla, factor vertical, zoom más/menos/ventana/extensión/automático, paso «bonito» de rejilla y de marcas, colores de los cortes vecinos (cian actual; rojo, amarillo, verde atrás; azul, magenta, blanco adelante). | RF-13 |
| `Cross/ProfileSnap.cs` | Imán: vértice más cercano, puntos medios y extremos de las aristas dentro de una tolerancia en píxeles; `Measure` (distancia, pendiente %, ΔX, ΔZ). | RF-14 |
| `Cross/ProfileEditorSettings` (datos) | Estructura de ajustes (ver 2.4). | RF-16 |
### 2.3 CAD / UI (`src/IMTerra`, fuentes compartidas, nombres de AutoCAD)
| Módulo | Contenido | RF |
|---|---|---|
| `Commands/CrossSkewCommands.cs` | `ITTRAESVIADOS` (eje, superficie, fichero, tabla de grupos en `SkewGroupsForm`, longitudes, extremos; escribe el `.TRE` con `.BAK`). | RF-8 |
| `UI/SkewGroupsForm.cs` | ListView de grupos con Insertar/Editar/Borrar/Leer/Grabar `.TED`; validación en línea. | RF-8 |
| `UI/CrossSkewSettings.cs`, `UI/PreviewsCrossSkew.cs` | Opciones con atributos y vista previa del cuadro (regla de AGENTS.md). | RF-8, RF-11 |
| `Commands/CrossCommands.cs`, `CrossDrawCommands.cs` (cambio) | `ITTRALISTAR` e `ITTRADIBUJAR` detectan `.TRE` y usan `TreFile`; casilla «Esviaje». | RF-10 |
| `UI/ProfileCanvas.cs` | Control GDI+ con doble búfer: rejilla, marcas, perfil actual y vecinos, vértices, imán, medidas, selección por ventana; eventos de ratón → `ProfileEditModel`/`ProfileView`. | RF-13, RF-14 |
| `UI/ProfileEditorForm.cs` | Ventana **modal**: barra superior e inferior, tabla de vértices (editable), lista de PK, navegación, estado. Atajos: flechas, Supr, Ctrl+Z/Y. | RF-13 a RF-15 |
| `Commands/CrossEditorCommands.cs` | `ITTRAREVISAR` (pide `.TRA`, abre la ventana; guardar con `.BAK` y formato estándar) y la opción «Visualizar en el editor» de `ITTRALISTAR`. | RF-15, RF-16 |
| `Plugin.cs`, `CommandTable.cs`, `README.md` | Entradas de `ITAYUDA`, botones del panel Transversales, filas del README, cuentas de `MenuTests`. | RF-11, RF-17 |
### 2.4 Configuración (D-7)
Sección nueva `RevisorPerfiles` en `Settings` (junto a `Transversales`, `Settings.cs`): zoom automático (sí), solo PK comunes (sí), dibujo único (no), color del cursor, de los puntos calientes, del imán y de la selección, escala de las marcas (1,00), cortes anteriores y posteriores (0 y 0). Solo se añaden campos; los ficheros antiguos se leen sin cambios (principio 5).

## 3. Decisiones de diseño (con alternativa descartada)
1. **Un esviado es un `TraProfile` con `Skew`**, no un tipo nuevo de documento. *Descartada:* `TreDocument` aparte (duplicaría listado, dibujo y edición). *Riesgo:* guardar un `.TRE` como `.TRA` perdería el esviaje → `TreFile` es el único escritor de `.TRE` y los comandos eligen por extensión.
2. **Muestreo sobre una recta girada** con distancia medida sobre ella: lo confirman el oráculo A (PK 10: −4,497 a +5,963) y el B (con esviaje 60 los extremos Repetir caen en ±30,000 → la longitud también se mide sobre la recta) [APP §48.1]. *Descartada:* proyectar sobre la normal (daría distancias menores).
3. **Signo del esviaje (deducido en T0.2):** la recta del corte es la normal izquierda del eje girada en sentido horario el esviaje (gon); el signo contrario no reproduce el oráculo A. *Descartado:* giro antihorario.
4. **Esviaje ±100:** se genera con la misma fórmula y se comprueba contra los 28 vértices del PK 30 del oráculo B (el corte va por el eje y sin extremos añadidos). Si no se reproduce, se acepta el rango pero se **declara** (duda 2).
5. **Rótulo `Esv=` una cifra decimal** (lo observado, `Esv=20.0`) frente a `%0.3lf` del mensaje: manda el volcado (duda 8). La posición del texto se fija comparando `dib_esv_b` con `dib_esv_a`; la celda variable del manual queda fuera (duda 7).
6. **Modelo de edición con pila de deshacer por PK** (como el editor de tcpMDT, §3.33) y entradas «antes/después» del perfil entero: simple, robusto, sin tener que invertir cada operación. *Descartada:* pila de comandos invertibles (más código, más fallos).
7. **Ventana modal** con control propio en GDI+ (D-6): *descartada* una librería de gráficos (dependencia nueva, prohibida sin spec) y la ventana no modal.
8. **Mejor esfuerzo en el ratón (D-5):** el modelo y el visor tienen pruebas sin ventana; el ratón solo traduce eventos a operaciones del modelo, de modo que el riesgo queda en el UI y se valida a mano en BricsCAD y con la sonda del modelo.
9. **Guardar con el formato estándar** (D-3): se usa `TraFile.Write`, el mismo que ya escriben las demás funciones; la salida del editor de tcpMDT (6 decimales) se **lee** igual (el lector admite campos libres).
10. **«Visualizar…»** de `ITTRALISTAR`: la lista de IM-Terra es una tabla/ventana de listados, no el cuadro `listatra` de tcpMDT; se ofrece como opción «Abrir en el editor» y se declara como adaptación.

## 4. Orden de trabajo (bloques; las tareas se detallan en `tasks_037.md`)
**037a:** T0 oráculos y esqueleto (lector de los `.TRE`, `.TED`; deducción del signo) → T1 `TreFile` → T2 `TedFile` y validación → T3 `CrossGenerate` esviado (oráculos A y B) → T4 listado → T5 dibujo con `Esv=` → T6 `ITTRAESVIADOS` + formulario de grupos → T7 `ITTRALISTAR`/`ITTRADIBUJAR` con `.TRE` → T8 panel, `ITAYUDA`, README, sonda `ITPRUEBAESV`.
**037b:** T9 `ProfileEditModel` (operaciones y reglas) → T10 `ProfileView`/`ProfileSnap`/medidas → T11 ajustes y sección de `config.xml` → T12 `ProfileCanvas` y ventana (tabla, lista, navegación, vecinos) → T13 ratón (arrastrar, insertar, borrar, rango, ventana, dibujar, fusionar, medir) → T14 `ITTRAREVISAR`, guardado y «Abrir en el editor» → T15 panel, `ITAYUDA`, README, sonda `ITPRUEBAREVISAR` → T16 validación y estado «Hecha».

## 5. Estrategia de pruebas
Pruebas de `CoreTests` (nombres `TestCross037…`, registradas en `Program.cs`; se saltan si falta `ITCP_PRUEBAS25`):
| Prueba | Oráculo / propiedad | RF |
|---|---|---|
| `TreRoundTrip` | leer + escribir `esv_a_cortar.TRE` y `esv_b_repetir.TRE` = idénticos byte a byte; `n` incoherente → incidencia | RF-1 |
| `TedRoundTrip` y `TedExpand` | `pks_b.TED`; expansión a los PK del oráculo A | RF-2 |
| `SkewValidation` | los cuatro mensajes de error y «sin cortes» | RF-5 |
| `SkewOracleA`, `SkewOracleB` | vértices ±1,5 mm, códigos y orden, con la superficie `Solera.SUP` y el eje `Solera.EJE` | RF-3 |
| `SkewZeroIsNormal` | esviaje 0 = `CrossGenerate.Profile` y = `Solera.TRA` | RF-4 |
| `SkewSymmetry` | en un terreno plano +e y −e simétricos; el corte pasa por el eje con su cota | RF-3 |
| `SkewListing` | seis filas P.K./Esviaje | RF-6 |
| `SkewDrawMatch` | entidades por capa y vértices de `dib_esv_a/b.csv` ±1,5 mm (como `CrossDrawMatch` de la 034b) | RF-7 |
| `EditModelOps`, `EditModelRules`, `EditModelUndo` | cada operación; sin dos cotas a la misma distancia; vértice del eje; deshacer/rehacer devuelve el documento; propiedad aleatoria de 200 operaciones | RF-12 |
| `EditorSaveOracle` | editar un vértice del `Solera.TRA` y guardar = `editor_a.TRA` numéricamente; sin editar, idéntico | RF-15 |
| `ProfileViewMath`, `ProfileSnap`, `ProfileMeasure` | zoom, extensión, imán, pendiente | RF-13, RF-14 |
| `EditorSettingsRoundTrip` | la sección nueva se guarda y la configuración antigua se lee | RF-16 |
Sondas en BricsCAD V25: `ITPRUEBAESV` (obtener, listar y dibujar los `.TRE` de Solera y comparar con los oráculos) e `ITPRUEBAREVISAR` (operaciones del modelo sobre `Solera.TRA` sin abrir la ventana); recorrido manual de la ventana (ratón incluido) con computer-use. AutoCAD sin probar (Álvaro).

## 6. Riesgos
1. **Ratón sin oráculo (alto, aceptado):** fusionar, dibujar polilínea e imanes llevan reglas propias; se declaran como reserva.
2. **Signo y esviaje ±100:** si ninguno de los dos candidatos reproduce el oráculo A, la spec se revisa antes de seguir.
3. **Rendimiento del visor con cortes grandes:** doble búfer y dibujo de solo el corte actual y los vecinos; medición en T12.
4. **Ventana modal dentro de AutoCAD:** WinForms con `Application.ShowModalDialog` como los demás cuadros; se prueba en BricsCAD.
5. **`Skew` en `TraProfile`:** una operación que copie perfiles sin conservarlo borraría el esviaje; las pruebas de `CrossEdit` con `.TRE` lo cubren en T1.
6. **Configuración:** ficheros `config.xml` antiguos sin la sección nueva (se prueba en `EditorSettingsRoundTrip`).

## 7. Cobertura de requisitos
RF-1 (T1) · RF-2, RF-5 (T2) · RF-3, RF-4 (T3) · RF-6 (T4) · RF-7 (T5) · RF-8 (T6) · RF-9 retirado · RF-10 (T7) · RF-11 (T8) · RF-12 (T9) · RF-13 (T10, T12) · RF-14 (T10, T13) · RF-15 (T14) · RF-16 (T11, T14) · RF-17 (T15). RNF-2 se mide en T3 y T12.

## 8. Dependencias, formatos y configuración
Sin dependencias nuevas. Formato de fichero: `.TRE` y `.TED` ya existen en tcpMDT (se leen y escriben como él); sin cambios en `.TRA`. Configuración: sección nueva `RevisorPerfiles` (D-7). `src/IMTerra.Core` sigue en net46 y net8 sin ValueTuple.
