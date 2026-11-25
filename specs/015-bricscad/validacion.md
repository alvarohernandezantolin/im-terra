# Validación de la spec 015

# Validación — Spec 015: IM-Terra en BricsCAD (cinta, carga automática y comprobación)

**Fecha:** 20/11/2026 · **Spec:** [`spec.md`](spec.md) · **Plan:** [`plan.md`](plan.md) · **Tareas:** [`tasks.md`](tasks.md) (24/24) · **Rama:** `desarrollo_samuel` (sin push ni PR)

**Veredicto: cumplida con reservas** (abajo). IM-Terra se carga solo en BricsCAD V25 Pro, muestra su pestaña en la cinta, y el guion de pruebas de la 012 da **22 de 22 filas correctas** (tres necesitaron un arreglo en IM-Terra, ya hecho). Queda sin probar V26 y AutoCAD, y no hay menú de la barra (la API .NET no lo permite).

## 1. Pruebas ejecutadas
| Qué | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25` e `ITCP_SIN_RED`) | **131 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5): sin cambios respecto de la línea base |
| Compilación del proyecto de **BricsCAD V25** (`-p:Etapa=Completa -p:BricsTarget=net48`) | 0 errores, 0 avisos (cinta compartida, `RibbonHost` e `ImageHost` por plataforma) |
| Proyecto de AutoCAD | **No se puede compilar en este equipo** (faltan sus DLL); los cambios en código compartido son: `RibbonHost` y `ImageHost` de AutoCAD (mismas llamadas y orden de siempre) y un `IsDynamicBlock ? … : BlockTableRecord` que ya existía en `LayoutCommands` |
| Cinta en BricsCAD V25 | Pestaña «IM-Terra» con todos los paneles (capturas en `Referencias\…\capturas\funciones\015_cinta_imterra_bricscad_v25*.jpg`, tema oscuro y claro); un botón comprobado en esta pasada («Hallar contorno» → `ITSUPCONTORNO`) y la tabla de botones frente a la API en T1.4 |
| Carga automática | Instalar → reiniciar sin `NETLOAD`: pestaña e `ITAYUDA` → reinstalar con BricsCAD abierto → desinstalar (abierto y cerrado) → reiniciar: **sin rastro** |
| Guion de la 012 (`docs/guion-pruebas.md`) | **22 de 22 `OK`** (tres tras arreglo); tabla en `docs/pruebas-bricscad.md` |
| Comandos de la 005 y la 008 en V25 | Ejecutados en vivo con anterioridad (`ITSUPCREAR/CONTORNO/GUARDAR/EDITAR`, `ITVOLUMEN`) y los botones de su panel están en la cinta |

## 2. Requisitos
| RF | Cobertura | Evidencia |
|---|---|---|
| RF-1 pestaña con los mismos paneles y botones | ✔ | Cinta compartida (`RibbonBuilder`); solo difieren `Platform/Completa/RibbonHost.cs` y una línea del mapa (`Autodesk.Windows=Bricscad.Windows`) |
| RF-2 esperar a la cinta sin bloquear | ✔ | La cinta ya existe al cargar (medido); si no, comprobación en inactividad cada 0,5 s y aviso a los 20 s (probado con `ITCP_SIN_CINTA=1`) |
| RF-3 pestaña visible tras cambiar de espacio de trabajo y de tema | ✔ | BricsCAD borra las pestañas por API al cambiar de espacio de trabajo (también las de tcpMDT): se reconstruye en inactividad; iconos regenerados con el tema |
| RF-4 alternativa si no hay cinta | ◐ → ✔ | **Aviso con `ITAYUDA`.** El menú de la barra, que aquí se descartó («la API .NET no permite crearlo»), **se hizo después con un `.cui` parcial (`Application.LoadPartialMenu`): ver la spec 033** |
| RF-5 carga automática y reversible | ✔ | Por medición, solo `on_start.lsp` funciona en V25 (no el registro, ni `ApplicationPlugins`, ni `APPLOAD`); scripts `deploy/bricscad/instalar-` y `desinstalar-bricscad.ps1`: carpeta propia, bloque delimitado y registro de lo hecho; sin administrador |
| RF-6 aviso de reinicio al actualizar | ✔ | El instalador avisa (y no sustituye la DLL cargada: carpeta nueva por instalación); el desinstalador conserva el registro si hay una carpeta en uso |
| RF-7 guion y comandos 005/008 | ✔ | 22/22; tres arreglos hallados por el propio guion: bloques no dinámicos (`ITPUNEXP`, `ITSUPCREAR` con puntos IM-Terra, `ITVEGETACION`) e imágenes (`ITIMGINS`) |
| RF-8 diferencias documentadas | ✔ | `docs/pruebas-bricscad.md` y `docs/plataformas.md`; `ITAYUDA` no necesita cambios (todos los comandos funcionan) |

## 3. Criterios de finalización
1. **Cinta:** ✔ (V25).
2. **Carga automática:** ✔ y el desinstalador deja el equipo como estaba (comparación antes/después; solo quedan `config.xml` y `font-gis.ttf`, que crea IM-Terra al ejecutarse).
3. **Degradación:** ◐ con la cinta no disponible se ve el aviso y los comandos siguen; no hay menú.
4. **Comprobación:** ✔ tabla del guion y de 005/008, con las diferencias.
5. **`CoreTests` sin cambios y compilación para BricsCAD:** ✔; AutoCAD, sin compilar aquí.

## 4. Reservas y lo que NO se ha probado
- **BricsCAD V26 (.NET 8):** sin equipo; el proyecto queda preparado como estaba. Todo lo medido es de V25.2.10.
- **AutoCAD:** no compilable aquí. Lo nuevo compartido conserva las llamadas de siempre, pero lo comprobará Álvaro (cinta, `ImageHost`, `PointService.IsPoint`).
- **Solapamiento con la T5 de Álvaro (012, «definición única de comandos»):** si unifica la cinta, `RibbonHost` e `ImageHost` se adaptan a su código; no se refactorizó nada suyo.
- **Datos de prueba sintéticos:** un dibujo de ida y vuelta, 6 puntos, una polilínea, una imagen PNG con `.pgw` generada. No hay datos reales de proyecto.
- **Pestaña «IM-Terra» en el desbordamiento de la cinta** cuando tcpMDT ya cargó sus pestañas (con la carga automática sale entre las primeras). No se hizo que ocupe una posición fija.
- **`on_start.lsp`** es un fichero de la carpeta de usuario de BricsCAD que el script crea o edita (solo su bloque delimitado); si el usuario ya lo usa, el bloque se añade al final. Si BricsCAD cambia ese mecanismo en otra versión, hay que volver a medirlo.
- Los volcados de BricsCAD (`.dmp`) y `crash_report.txt` de los fallos de `ITIMGINS` están en `_pruebas\guion015\crash`.
- Filas del guion con detalle no verificado: D3 con intervalo de 10 m (se usó el de 20 m por defecto: 2 perfiles); un solo clic de cinta comprobado en esta pasada.
