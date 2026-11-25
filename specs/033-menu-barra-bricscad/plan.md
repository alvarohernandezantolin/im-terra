# Plan — Spec 033: menú «IM-Terra» en la barra de menús de BricsCAD

**Estado del plan:** Borrador, pendiente de tu aprobación (21/11/2026) · **Spec:** [`spec.md`](spec.md) (Aprobada 21/11/2026; 7 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado en tu BricsCAD V25.2 Pro (prueba del 21/11/2026 con `_pruebas\menu033\imterra_test.cui`); `[CÓDIGO]` leído en `im-terra`.

## 1. Qué se construye
- Un **generador del `.cui` parcial** del menú, puro texto, en el núcleo (`IMTerra.Core`, sin CAD), a partir de **una tabla de comandos por panel** que pasa a ser la única fuente de cinta y menú.
- Una pieza por plataforma, **`MenuHost`**: en BricsCAD escribe el `.cui` en una carpeta propia, lo carga (`CUILOAD`), inserta el menú en la barra (`menucmd`) y lo vigila en inactividad; en AutoCAD no hace nada.
- Scripts de instalación y desinstalación (de la 015) ampliados para dejar limpio lo del menú.
- **Sin cambios** en los formatos de fichero, en `config.xml` ni en las dependencias.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]` `[APP]`
| Pieza | Uso |
|---|---|
| `UI/RibbonBuilder.cs`: la tabla de botones está **dentro** de `Build()` (11 llamadas `Panel(...)` con `B(texto, comando, glifo, ayuda)`) | Se extrae a una tabla de datos; la cinta pasa a recorrerla |
| `Plugin.cs`: `Initialize()` ya llama a `InitRibbon()`; `GeneralCommands.Commands` (temas y descripciones largas para `ITAYUDA`) | Se añade una llamada análoga a `MenuHost.Init()`; la tabla de `ITAYUDA` no se toca |
| `UI/RibbonHost.cs` (AutoCAD) y `Platform/Completa/RibbonHost.cs` (BricsCAD, vigilancia en `Application.Idle` cada 0,5 s y aviso único a los 20 s) | Modelo exacto de `MenuHost` |
| `deploy/hosts/generar-fuentes.ps1` (`$excluir`) y `BricsCad.map` | `UI\MenuHost.cs` compartido se excluye de la copia de BricsCAD y lo sustituye `Platform/Completa/MenuHost.cs` |
| `deploy/bricscad/instalar-bricscad.ps1` / `desinstalar-bricscad.ps1`, registro `%APPDATA%\IMTerra\instalacion-bricscad.json` | Se amplían (RF-6) |
| `tests/CoreTests` (131 OK + 11 previos) | Pruebas del generador y de la tabla (el núcleo no referencia ningún CAD) |
| `[APP]` `CUILOAD` sí / `-CUILOAD` no; `menucmd "P13=+IMTERRA.IMTERRA"` inserta al final; se mantiene al cambiar de espacio de trabajo; `CUIUNLOAD` lo retira del todo | Base técnica (spec, Paso 0) |

## 3. Módulos
| Módulo | Responsabilidad | RF |
|---|---|---|
| `src/IMTerra.Core/Ui/CommandTable.cs` (nuevo, sin CAD) | Datos: paneles (`Title`, nº de botones grandes) y botones (`Text`, `Cmd`, `Glyph`, `Tip`), en el orden actual de la cinta. **Única fuente** | RF-1, RF-2 |
| `src/IMTerra.Core/Ui/MenuCui.cs` (nuevo, sin CAD) | `Build(paneles)` → texto del `.cui` (grupo `IMTERRA`, una macro por comando `^C^C_ITxxx `, un `PopMenu` raíz «IM-Terra» con un submenú por panel); escapa XML; UIDs estables | RF-1, RF-3 |
| `UI/RibbonBuilder.cs` (cambio) | `Build()` recorre `CommandTable.Panels`; colores por título de panel; **misma cinta que hoy** | RF-2 |
| `UI/MenuHost.cs` (compartido, AutoCAD) | `Init()` vacío (AutoCAD no tiene este menú en esta spec) | RF-5 |
| `Platform/Completa/MenuHost.cs` (BricsCAD) | Escribe el `.cui` si cambió, lo carga si el grupo no está, inserta el menú si no está en la barra, vigila en inactividad, avisa una vez si falla | RF-1, RF-3, RF-4, RF-5 |
| `Plugin.cs` (una línea) | `InitMenu()` junto a `InitRibbon()`, con `try/catch` | RF-1 |
| `deploy/bricscad/*.ps1` | Registrar y retirar lo del menú (según T0.1) | RF-6 |
| `docs/pruebas-bricscad.md`, `docs/plataformas.md` | Corregir «sin menú»; cómo funciona y cómo se quita | RF-7 |

## 4. Decisiones (con alternativa descartada)
| # | Decisión | Alternativa descartada | Motivo |
|---|---|---|---|
| D-1 | **Una tabla de datos única** (`CommandTable`) que leen la cinta y el menú; el cambio en `RibbonBuilder` es mecánico (mueve datos, no lógica) | Segunda lista del menú escrita a mano (se desfasa con cada botón); generar el menú leyendo `GeneralCommands.Commands` (sin nombres cortos ni orden de la cinta) | RF-2; constitución: una sola fuente; el mismo cambio compartido pasa en AutoCAD, donde **no puedo compilar** (R-4) |
| D-2 | La tabla y el generador van en **`IMTerra.Core`** (sin CAD) | Dejarlos en `src/IMTerra` (no se pueden probar sin CAD) | Permite probar primero con `CoreTests`, con el mismo `.cui` que usaré en BricsCAD |
| D-3 | **`.cui` parcial propio** cargado con `CUILOAD` e insertado con `menucmd` | Editar tu `classic-ribbon.cui` (como hizo el instalador de tcpMDT); API .NET de menús (no existe) | `[APP]` funciona; no toca tu interfaz salvo lo que BricsCAD escriba solo al cerrar (T0.1) |
| D-4 | El `.cui` se escribe en `%LOCALAPPDATA%\IMTerra\menu\imterra.cui` y **se regenera** si el texto cambia | Un `.cui` estático junto a la DLL | La tabla cambia con las versiones; sin copias desfasadas |
| D-5 | `menucmd "P99=+IMTERRA.IMTERRA"` (posición mayor que las que hay) → **último** de la barra | Posición fija (13): si cambian los menús, se colocaría en medio | `[APP]` con 13 quedó el último tras «MDT25» |
| D-6 | Vigilancia en `Application.Idle` (como la cinta), sin duplicar | Suscribirse a `WSCURRENT` (no avisa a tiempo, medido en 015) | Mismo patrón ya probado |
| D-7 | **Paneles de un solo botón también como submenú** (uniformidad, como la spec) | Entrada directa en el raíz | Spec RF-1; trivial de cambiar tras verlo en pantalla |
| D-8 | Menú **solo de BricsCAD** en esta spec; AutoCAD queda con `Init()` vacío | Menú de AutoCAD por `.cuix`/API | Fuera de alcance (spec) |

## 5. Fases (se detallan en `tasks.md`)
**F0 Mediciones** (con copia de seguridad, sin tocar el repo): persistencia al cerrar, lanzamiento desde .NET, detección en la barra, reconstrucción por tema/idioma, macros con acentos → **F1 Tabla única** (`CommandTable` + `RibbonBuilder` + pruebas) → **F2 Generador** (`MenuCui` + pruebas) → **F3 `MenuHost`** (BricsCAD, compilación, carga) → **F4 Vigilancia y degradación** → **F5 Scripts y reversibilidad** → **F6 Comprobación en vivo, documentación, validación y preparación del PR** (en `desarrollo_samuel`, sin subir).

## 6. Estrategia de pruebas
| Prueba | Cómo | RF |
|---|---|---|
| Tabla única | CoreTests: comandos únicos, empiezan por `IT`, sin textos vacíos, 11 paneles y el recuento de botones actual | RF-2 |
| Generador | CoreTests: XML bien formado, un `MenuMacro` por comando, UIDs únicos, escapado de `&<>"` y acentos, cada `MacroRef` apunta a una macro, cada `PopMenuRef` a un menú, **igual byte a byte en dos ejecuciones** | RF-1, RF-3 |
| Cinta sin cambios | En BricsCAD, leer el árbol de la cinta y comparar con la tabla (la prueba T1.4 de la 015) | RF-2 |
| Menú en vivo | `NETLOAD`: menú visible en la barra, cada submenú se despliega; una entrada por submenú lanza su comando (por pantalla); captura | RF-1 |
| Persistencia en la sesión | Cambiar `WSCURRENT` y `COLORTHEME` (puente) y comprobar el menú; no duplicado tras `NETLOAD` repetido | RF-4 |
| Degradación | Variable de prueba que simula fallo de `CUILOAD`: un aviso, cinta y comandos siguen | RF-5 |
| Reinicio y desinstalación | Con la instalación de la 015: reiniciar sin `NETLOAD` → menú; desinstalar → barra y `classic-ribbon.cui` como al principio (hash antes/después) | RF-6 |
| Regresión | `CoreTests` (131 OK + 11 previos + las nuevas), compilación BricsCAD 0/0, guion de la 012 sin cambios | NFR |
| AutoCAD | No se puede compilar aquí; el cambio compartido es mecánico y lo comprueba Álvaro | NFR |

## 7. Cobertura de RF
| RF | Parte del plan | Fase |
|---|---|---|
| RF-1 menú con submenús y mismos comandos | `CommandTable`, `MenuCui`, `MenuHost` | F1-F3 |
| RF-2 una sola tabla | `CommandTable` + `RibbonBuilder` | F1 |
| RF-3 `.cui` en carpeta propia, regenerado | `MenuCui`, `MenuHost` (D-4) | F2, F3 |
| RF-4 reinserción sin duplicar | `MenuHost` (D-6) | F4 |
| RF-5 fallo con aviso único | `MenuHost` | F4 |
| RF-6 desinstalación limpia | scripts | F0 (T0.1), F5 |
| RF-7 documentación | `docs/` | F6 |

## 8. Riesgos
| # | Riesgo | Mitigación |
|---|---|---|
| R-1 | BricsCAD anota el parcial en tu `classic-ribbon.cui` al cerrar y el menú sale aunque IM-Terra no cargue | T0.1 lo mide **con copia de seguridad de ese fichero** y lo restaura; si ocurre: `MenuHost` es idempotente (si el grupo ya está, solo inserta) y el desinstalador quita **solo esa línea** (con BricsCAD cerrado y copia previa) |
| R-2 | `CUILOAD` con `FILEDIA` = 1 abre un diálogo y bloquea | T0.2 mide cómo hacerlo sin diálogo desde .NET; `FILEDIA` se restaura siempre |
| R-3 | No hay forma fiable de saber si el menú ya está en la barra → duplicados | T0.2: `menucmd "Pn=?"` o contar los menús; si no, memoria por sesión y comprobación de la barra tras cada cambio |
| R-4 | El cambio en `RibbonBuilder` altera AutoCAD (no compilable aquí) | Mecánico: mismos datos y orden; comprobar a mano el diff y con la cinta de BricsCAD (mismo código); lo prueba Álvaro |
| R-5 | Choque con la T5 de la 012 (de Álvaro: definición única de comandos) | `CommandTable` es pequeña y aislada; si él unifica, se sustituye por su tabla; aviso en el PR |
| R-6 | Menús con nombres de más de un idioma o BricsCAD en otro idioma | T0.4 comprueba acentos; el idioma de BricsCAD no cambia los `.cui` parciales |
| R-7 | Barra de menús oculta (`MENUBAR` = 0) | El menú queda cargado sin verse; no es un error |

## 9. Dependencias y cambios de formato
- **Dependencias nuevas:** ninguna. **Formatos de proyecto y `config.xml`:** sin cambios. Se crea un fichero generado en `%LOCALAPPDATA%\IMTerra\menu\`.
- **Repo (Álvaro):** `src/IMTerra.Core/Ui/` (nuevo), `UI/RibbonBuilder.cs` (mecánico), `UI/MenuHost.cs` (nuevo), `Plugin.cs` (una línea), `src/IMTerra.BricsCad/Platform/Completa/MenuHost.cs`, `deploy/hosts/generar-fuentes.ps1`, `deploy/bricscad/`, `docs/`, `tests/CoreTests`.
- **Fuera del repo:** mediciones en `Referencias\Analisis_tcp_MDT` (`Funciones_probadas.md` §22, `_pruebas\menu033`).
- **Permiso que esta aprobación incluye:** una prueba (T0.1) en la que cierro BricsCAD con el parcial cargado, comparo tu `classic-ribbon.cui` con una copia hecha justo antes y, si BricsCAD lo cambió, **restauro la copia**. Si no quieres tocarlo, esa tarea se haría solo leyendo el fichero tras tu cierre normal.
