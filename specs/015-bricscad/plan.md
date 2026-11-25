# Plan — Spec 015: IM-Terra en BricsCAD (cinta, carga automática y comprobación)

**Estado del plan:** Aprobado (20/11/2026, por Samuel) · **Spec:** [`spec.md`](spec.md) (Aprobada 20/11/2026; 8 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado hoy en BricsCAD V25 Pro; `[CÓDIGO]` leído en `im-terra`; `[REF]` foros/ayuda de Bricsys citados en la spec (a confirmar con la medición F0).

## 1. Qué se construye
- **Cinta:** reutilizar el `RibbonBuilder` compartido (hoy solo AutoCAD) también en BricsCAD. Las dos diferencias de API (esperar a que exista la cinta y la orientación de los botones grandes) pasan a una pieza pequeña por plataforma (`RibbonHost`).
- **Carga automática** con el mecanismo que la medición F0 demuestre que funciona en V25, con script de instalación y desinstalación reversibles.
- **Comprobación:** tabla de resultados del guion de la 012 y de los comandos de las 005 y 008 en BricsCAD V25.
- **Sin cambios** en el núcleo (`IMTerra.Core`), en los formatos ni en `config.xml`; ninguna dependencia nueva.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `src/IMTerra/UI/RibbonBuilder.cs` (291 líneas: pestaña `ITCP_TAB`, paneles, botones con glifos de `font-gis` dibujados en WPF, cambio de tema y de espacio de trabajo) | Es la cinta de BricsCAD; se hace un cambio mínimo para separar las dos llamadas que no existen en BricsCAD |
| `deploy/hosts/BricsCad.map` y `generar-fuentes.ps1` | Se añade `Autodesk.Windows=Bricscad.Windows` y se deja de excluir `UI\RibbonBuilder.cs` en la etapa completa |
| `src/IMTerra.BricsCad/Platform/Completa/RibbonBuilder.cs` | Pasa a ser `RibbonHost.cs` (las dos diferencias) y deja de sustituir toda la cinta |
| `Plugin.cs` (`IExtensionApplication`, `GeneralCommands.Commands` para `ITAYUDA`) | Sin cambios de comportamiento; ya llama a `RibbonBuilder.Init()` |
| `deploy/instalar.ps1`, `instalar-paquete.ps1`, `empaquetar.ps1` (AutoCAD) | Se toman como modelo del script de BricsCAD (no se tocan) |
| `ITDIAG` y `docs/guion-pruebas.md` | Base de la comprobación (RF-7) |

## 3. Módulos
| Módulo | Responsabilidad | RF |
|---|---|---|
| `src/IMTerra/UI/RibbonHost.cs` (fuente compartida, nombres de AutoCAD) | `WhenReady(Action build)`: ejecuta `build` cuando `ComponentManager.Ribbon` existe (evento `ItemInitialized`); `Prepare(RibbonButton)`: fija la orientación de los botones grandes | RF-1, RF-2 |
| `src/IMTerra.BricsCad/Platform/Completa/RibbonHost.cs` | Lo mismo con lo que BricsCAD ofrece (lo decide F0): comprobar en inactividad si la cinta ya existe; botón sin `Orientation` | RF-1, RF-2 |
| `RibbonBuilder.cs` (cambio mínimo) | Llama a `RibbonHost` en vez de `ComponentManager.ItemInitialized` y `button.Orientation`; añade la pestaña al espacio de trabajo activo si BricsCAD lo exige | RF-1, RF-3 |
| Menú de reserva (`Platform/Completa/MenuFallback.cs`) | Menú con los mismos comandos, **solo si F0 demuestra que BricsCAD permite crear un menú desplegable por API**; si no, el aviso con `ITAYUDA` | RF-4 |
| `deploy/bricscad/instalar-bricscad.ps1` y `desinstalar-bricscad.ps1` | Instalación y retirada reversibles de la carga automática | RF-5, RF-6 |
| `docs/plataformas.md`, `docs/pruebas-bricscad.md`, `docs/guion-pruebas.md` | Estado real, cómo cargar, resultados | RF-7, RF-8 |

## 4. Decisiones (con alternativa descartada)
| # | Decisión | Alternativa descartada | Fuente / motivo |
|---|---|---|---|
| D-1 | **Reutilizar la cinta compartida** con una pieza por plataforma (`RibbonHost`) | Reescribir la cinta de BricsCAD en `Platform/` (duplica 290 líneas y se desfasa con cada botón nuevo) | `[APP]` solo 3 errores de compilación; regla de la 012: diferencias en `Platform/`; decisión de Samuel (mínimo, sin tocar la T5 de Álvaro) |
| D-2 | El cambio en el `RibbonBuilder` compartido es **solo** sustituir dos llamadas por `RibbonHost` (misma conducta en AutoCAD) | Condicionales `#if` por plataforma en el código compartido (prohibido por 012 RF-3) | `[CÓDIGO]` 012 RF-3 |
| D-3 | **Medir antes de decidir** el mecanismo de carga automática y la visibilidad de la pestaña (F0, con una DLL de sondeo fuera del repo) | Elegir por lo que dicen los foros | `[REF]` foros contradictorios, ayuda de V26 más nueva que V25 |
| D-4 (**medido en F0**) | Carga automática con un **bloque delimitado en `on_start.lsp`** de la carpeta `Support` del usuario que hace `NETLOAD` de la DLL instalada en una carpeta propia (paquete `ApplicationPlugins`, clave `Applications` con `Managed=1` y lista de inicio de `APPLOAD` **no cargan** en V25) | Copiar a `Program Files` o a las carpetas de soporte de BricsCAD (toca instalación ajena) | Decisión de Samuel: script reversible que solo toca lo propio |
| D-5 | El script **lista lo que va a tocar, lo hace y deja un registro** (`%APPDATA%\IMTerra\instalacion-bricscad.json`) que usa el desinstalador | Desinstalar «por nombres conocidos» | Reversibilidad comprobable |
| D-6 | La DLL se instala en una carpeta propia (`%LOCALAPPDATA%\IMTerra\BricsCAD\V25`) y el paquete/entrada apunta a ella | Dejar la DLL en la carpeta del repositorio | Las rutas de desarrollo no son las del usuario; `NETLOAD` no la bloquea mientras BricsCAD está cerrado |
| D-7 | **V25 (.NET Framework 4.8) se verifica; V26 solo se compila** (parámetro `-p:BricsTarget=net8.0-windows` ya existente) | Prometer V26 | Decisión de Samuel (compañeros en V25) |
| D-8 | La actualización exige reiniciar BricsCAD: el script de instalación lo avisa y, si BricsCAD está abierto, **no sustituye la DLL** (la deja en una carpeta nueva por versión y cambia el enlace) | Intentar sustituir la DLL cargada | `[APP]` visto hoy: `NETLOAD` no sustituye un ensamblado cargado |
| D-9 | Menú de reserva solo si es posible por API; si no, degradación con aviso (RF-4, último recurso) | Menú por LISP/CUIx editando archivos de BricsCAD | Mínimo toque a la instalación ajena |

## 5. Fases (se detallan en `tasks.md`)
**F0 Mediciones** (sin tocar el repo): (a) ¿existe `ComponentManager.Ribbon` al cargar con `NETLOAD` y al arrancar con carga automática?; (b) ¿qué eventos hay (`ItemInitialized` no; ¿`Idle`, `WorkspaceChanged`?); (c) ¿se ve la pestaña creada por API sin tocar el espacio de trabajo y qué hay que hacer para que se vea?; (d) ¿qué propiedades del botón difieren (`Orientation`, tamaño, `ShowText`, `LargeImage`)?; (e) ¿admite `Bricscad.Windows.Menu` un menú desplegable?; (f) ¿qué mecanismos de carga automática funcionan en V25 (paquete, `DemandLoad`, carpeta de inicio)? → **F1 Cinta** (mapa, `RibbonHost`, cambio mínimo, compilación BricsCAD) → **F2 Espacio de trabajo y tema** (RF-3) → **F3 Menú de reserva** (si procede) → **F4 Carga automática** (scripts e instalación real) → **F5 Comprobación** (guion + 005 + 008) → **F6 Documentación, validación y preparación del PR** (en `desarrollo_samuel`, sin subir).

## 6. Estrategia de pruebas
| Prueba | Cómo | RF |
|---|---|---|
| Compilación BricsCAD V25 (etapas mínima y completa) | `dotnet build src/IMTerra.BricsCad … -p:BricsTarget=net48` sin errores | RF-1 |
| Cinta visible | Arranque de BricsCAD V25 con la DLL; captura de la pestaña, lectura del árbol de cinta con la API (`ITDIAG` ampliado o el puente) y clic en un botón por cada panel comprobando que lanza su comando | RF-1, RF-2 |
| Cinta con cambio de espacio de trabajo y de tema | Cambiar `WSCURRENT` y `COLORTHEME` con el puente y comprobar la pestaña | RF-3 |
| Degradación | Forzar el fallo de la cinta (variable de prueba) y comprobar menú o aviso + `ITAYUDA` | RF-4 |
| Carga automática | Instalar, **reiniciar BricsCAD sin `NETLOAD`**, comprobar `ITAYUDA` y la pestaña; desinstalar y reiniciar: ni comandos ni rastro (comparando el registro y las carpetas antes y después) | RF-5 |
| Idempotencia del script | Instalar dos veces, desinstalar dos veces, instalar con BricsCAD abierto (no pisa la DLL) | RF-5, RF-6 |
| Guion y comandos de 005/008 | Ejecutar cada comando con los `prueba_*`/`Ejemplo03` y anotar «igual / degradado / falla» (AutoCAD lo anotará Álvaro) | RF-7 |
| `CoreTests` y arquitectura | Siguen igual (131 OK y 11 previos); el núcleo no cambia | NFR |
| AutoCAD | No se puede compilar aquí; el cambio compartido se limita a dos llamadas a `RibbonHost` con la implementación original de AutoCAD; lo comprueba Álvaro | NFR |

## 7. Cobertura de RF
| RF | Parte del plan | Fase |
|---|---|---|
| RF-1 pestaña con la misma tabla | `RibbonBuilder` compartido + `RibbonHost` | F1 |
| RF-2 esperar a la cinta | `RibbonHost.WhenReady` | F0, F1 |
| RF-3 visible tras cambio de espacio de trabajo | `RibbonBuilder` (espacio de trabajo, tema) | F2 |
| RF-4 menú o aviso | `MenuFallback` / mensaje | F3 |
| RF-5 carga automática reversible | scripts `deploy/bricscad` | F4 |
| RF-6 aviso de reinicio al actualizar | scripts (D-8) y documentación | F4 |
| RF-7 comprobación | guion + 005 + 008 | F5 |
| RF-8 diferencias documentadas | `docs/plataformas.md`, `ITAYUDA` | F6 |

## 8. Riesgos
| # | Riesgo | Mitigación |
|---|---|---|
| R-1 | La pestaña por API no se ve sin espacio de trabajo (o no se puede añadir a él por API) | F0 lo mide; alternativas: reconstruir la pestaña en cada cambio de espacio, o añadirla al espacio por el archivo de espacios (solo con tu permiso) |
| R-2 | Ningún mecanismo de carga automática funciona en V25 sin administrador | F0 los mide todos; si ninguno vale, se propone `APPLOAD` con carpeta de inicio o una línea en el archivo de arranque del usuario, con tu permiso |
| R-3 | Los iconos (glifos en WPF) no se pintan en la cinta de BricsCAD | F0 (d); alternativa: bitmaps generados en tiempo de ejecución a partir del glifo |
| R-4 | El cambio compartido altera el comportamiento en AutoCAD | Cambio mínimo y sin lógica nueva; revisión de Álvaro; el `RibbonHost` de AutoCAD contiene exactamente las llamadas originales |
| R-5 | Choque con la T5 de la 012 (de Álvaro) | Mínimo toque; si lo unifica después me adapto; aviso en el PR |
| R-6 | Instalar rompe o ensucia el BricsCAD del equipo | Solo carpetas y claves propias, registro de lo tocado, desinstalador probado; se avisa antes de cada cambio fuera de `%APPDATA%\Bricsys` |
| R-7 | La DLL cargada en BricsCAD impide actualizar | D-8 (carpeta por versión) y aviso de reinicio |

## 9. Dependencias y cambios de formato
- **Dependencias nuevas:** ninguna. **Formatos y `config.xml`:** sin cambios.
- **Repo (Álvaro):** `src/IMTerra/UI/RibbonHost.cs` (nuevo), cambio mínimo en `RibbonBuilder.cs`, `src/IMTerra.BricsCad/Platform/Completa/`, `deploy/hosts/BricsCad.map` y `generar-fuentes.ps1`, `deploy/bricscad/`, y `docs/`.
- **Fuera del repo:** sondas de F0 y resultados en `Referencias\Analisis_tcp_MDT` (`Funciones_probadas.md` §22).
