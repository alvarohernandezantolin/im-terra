# Validación de la spec 033

# Validación — Spec 033: menú «IM-Terra» en la barra de menús de BricsCAD

**Fecha:** 21/11/2026 · **Spec:** [`spec.md`](spec.md) · **Plan:** [`plan.md`](plan.md) · **Tareas:** [`tasks.md`](tasks.md) (20/20) · **Rama:** `desarrollo_samuel` (commits `1a0e380` a `eae4a6f`; sin push ni PR)

**Veredicto: cumplida con reservas** (abajo). En BricsCAD V25 Pro aparece el menú «IM-Terra» al final de la barra con un submenú por panel de la cinta y los mismos comandos; sale solo al reiniciar, se mantiene al cambiar de espacio de trabajo y de tema, y el desinstalador lo retira dejando tu `classic-ribbon.cui` como estaba (salvo lo que BricsCAD reescribe él solo). Queda sin probar AutoCAD (se cambió código compartido) y V26.

## 1. Pruebas ejecutadas
| Qué | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25` e `ITCP_SIN_RED`) | **133 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5): +2 pruebas nuevas (`Tabla única de comandos…`, `Menú de la barra: .cui parcial…`), sin cambios en las demás; `Arquitectura` (el núcleo no referencia ningún CAD) sigue en OK |
| Compilación | `IMTerra.Core` net46 y net8.0 y proyecto de BricsCAD V25 (etapas **completa y mínima**): 0 errores y 0 avisos. **Proyecto de AutoCAD: no se puede compilar aquí** |
| Tabla única → cinta | El volcado de la cinta en BricsCAD (`_pruebas\menu033\cinta_volcado_t20.txt`: 10 paneles, botones grandes y pequeños, ids y comandos) y la captura son **idénticos** a los de la 015; los 38 `B(...)` de `RibbonBuilder` y de `CommandTable` son iguales (diff de texto) |
| Menú en vivo | 10 submenús desplegables (Puntos, Superficies, Curvado, Perfiles, Volúmenes, Viales, Infraestructuras, Imágenes, Presentación, Ayuda) con los textos de la cinta; entradas ejecutadas por el menú: `ITPUNINFO`, `ITSUPINFO`, `ITAYUDA` (captura `capturas\funciones\033_menu_imterra_bricscad_v25.jpg`). Las 38 macros se comprueban en `CoreTests` (comando, nombre, ayuda y referencias) |
| Persistencia | Mismo menú en Drafting, Civil Survey y Modeling (este último no muestra la barra de menús) y tras cambiar `COLORTHEME`; tras reiniciar BricsCAD sale **antes de cargar IM-Terra** |
| Idempotencia (3 reinicios) | (1) menú ya anotado y mismo contenido: no se toca el fichero ni se duplica nada; (2) contenido antiguo: se descarga y se carga el actual; (3) `.cui` borrado con el menú anotado: se regenera y se carga |
| Degradación | Con `ITCP_SIN_MENU=1`: **un solo aviso** («no se pudo añadir el menú a la barra… la cinta y los comandos IT… funcionan igual») y la pestaña y los comandos siguen (captura `033_sin_menu_aviso_bricscad_v25.jpg`) |
| Instalación real | `instalar-bricscad.ps1` → abrir BricsCAD sin `NETLOAD`: pestaña y menú presentes → cerrar → `desinstalar-bricscad.ps1` → abrir: **ni menú ni pestaña**. Con BricsCAD abierto el desinstalador avisa y no toca nada |
| Tu `classic-ribbon.cui` | Tras la prueba completa: **0 menciones de IMTERRA**; la comparación con la copia hecha antes (`_pruebas\menu033\respaldo`) solo muestra lo que BricsCAD reescribe por su cuenta (saltos de línea, `MDT25`/`mdt25`, la columna de una barra de herramientas del espacio Drafting y tamaños de paneles) |
| Guion de la 012 | **No se repitió entero**: no se ha cambiado ningún comando; se comprobaron por el menú `ITPUNINFO`, `ITSUPINFO` e `ITAYUDA` y la cinta completa |

## 2. Requisitos
| RF | Cobertura | Evidencia |
|---|---|---|
| RF-1 menú con submenús y los mismos comandos | ✔ | `MenuCui` + `MenuHost`; captura; entradas ejecutadas por el menú |
| RF-2 una sola tabla | ✔ | `CommandTable` (Core) leída por `RibbonBuilder` y por `MenuCui`; prueba de la tabla; cinta idéntica |
| RF-3 `.cui` en carpeta propia, regenerado | ✔ | `%LOCALAPPDATA%\IMTerra\menu\imterra.cui`; escenarios 2 y 3 |
| RF-4 reinserción sin duplicar | ✔ (cambio de diseño) | **No hace falta vigilar la barra**: `LoadPartialMenu` añade el menú a todos los espacios de trabajo y BricsCAD lo anota; se mantiene al cambiar de espacio y de tema. Idempotente con `IsMenuGroupLoaded` |
| RF-5 fallo con aviso único | ✔ | `ITCP_SIN_MENU=1` |
| RF-6 desinstalación limpia | ✔ | Desinstalador ampliado (copia previa, solo con BricsCAD cerrado, también sin registro de instalación) |
| RF-7 documentación | ✔ | `docs/pruebas-bricscad.md` (sección nueva) y `docs/plataformas.md`; comentario de `RibbonHost` |

## 3. Criterios de finalización
1. **Menú:** ✔ (V25) — tras «MDT25», con todos los submenús y entradas de la cinta.
2. **Persistencia en la sesión:** ✔ espacios de trabajo y tema.
3. **Reinicio:** ✔ con la carga automática de la 015 (y, sin ella, sale solo en cuanto se cargó una vez).
4. **Reversibilidad:** ✔ con la salvedad de arriba (BricsCAD reescribe su `.cui` cuando quiere).
5. `CoreTests` y compilación BricsCAD: ✔; AutoCAD, sin compilar aquí.

## 4. Reservas y lo que NO se ha probado
- **AutoCAD:** no compilable aquí. Cambios en código compartido: `RibbonBuilder.Build()` (mueve datos a `CommandTable`; mismos datos y orden, comprobado por diff de texto y con la cinta de BricsCAD, que ejecuta el mismo código), `Plugin.cs` (una llamada `InitMenu()` con `try/catch`) y `UI/MenuHost.cs` (vacío). Lo comprobará Álvaro.
- **BricsCAD V26 (.NET 8):** sin equipo; `LoadPartialMenu` existe con ese nombre en la API de V25, no consta si V26 anota igual en el `.cui`.
- **El menú persiste aunque IM-Terra no se cargue** (BricsCAD lo anota en tu interfaz, como el de tcpMDT): sin IM-Terra, sus entradas dan «comando desconocido». El desinstalador lo retira; dentro de BricsCAD también vale `CUIUNLOAD` → `IMTERRA`.
- **Espacios de trabajo creados después de cargar el menú:** no se probó si lo incluyen (BricsCAD lo añadió a los cinco que había).
- **Línea duplicada en el `.cui`:** si alguien borra a mano `%LOCALAPPDATA%\IMTerra\menu` con el menú anotado, al recargar queda una segunda línea `PartialMenuFile` igual; BricsCAD la normaliza al reiniciar (comprobado). Un `UnloadPartialMenu` previo no la evita.
- **Mis pruebas hicieron que BricsCAD reescribiera tu `classic-ribbon.cui` varias veces** (al cargar y descargar el parcial y al cambiar de espacio de trabajo): la columna de una barra de herramientas del espacio Drafting (`tb2DAccessEasy`, de 0 a 1) y tamaños de paneles pueden haber cambiado; las copias previas están en `_pruebas\menu033\respaldo` y en `estado_bricscad_samuel\Support_cui`.
- **Un solo clic por submenú probado en vivo** (3 de 10 submenús ejecutados); las 38 macros están comprobadas por prueba automática, no una a una en pantalla.
- Sin iconos en el menú y sin barras de herramientas (fuera de alcance, como en tcpMDT, que las deja ocultas).
- El guion de la 012 no se repitió entero (ningún comando cambió).
