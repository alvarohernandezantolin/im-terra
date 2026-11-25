# Spec interna 033 — Menú «IM-Terra» en la barra de menús de BricsCAD

**Estado:** Hecha con reservas (21/11/2026) · **Fase:** H4 · **Depende de:** 015 (hecha) · **Estimación:** 2-3 días · **Origen:** tu observación de que falta un menú en la barra superior «como el de MDT25»; era la reserva RF-4 de la 015 («◐ sin menú»).

## Contexto y objetivo
Hoy IM-Terra en BricsCAD solo tiene la pestaña de la cinta (spec 015). tcpMDT 25 además tiene un **menú «MDT25» en la barra superior** (File, Edit… Help, MDT25) con submenús por tema. Esta spec añade un menú **«IM-Terra»** equivalente, con **los mismos comandos que la cinta, agrupados por tema**, para quien usa BricsCAD con el menú clásico o con la cinta cerrada.

**Corrección a la 015:** concluí que «la API .NET no permite crear un menú de la barra». Sigue siendo cierto de la API .NET, pero **hay otra vía que usa tcpMDT**: un fichero de interfaz parcial (`.cui`) con un `PopMenu`, que se carga con `CUILOAD` e inserta en la barra con `menucmd`. Lo he comprobado hoy (ver Paso 0).

## Lo observado (Paso 0, 21/11/2026)
- **[APP] Cómo lo hace tcpMDT 25:** `classic-ribbon.cui` (tu interfaz activa) lista como `PartialMenuFile` el `.cui` de tcpMDT (`...\MDT25\support\es\mdtV250-BC.cui`, 421 KB: grupo «MDT25», 688 macros `^C^Pmdt25_…`, 78 menús desplegables, 27 barras ocultas). Su menú es el `PopMenu` raíz `PM_00005` (alias `POP1`/`MDT25`), que cada espacio de trabajo referencia con un `WSPop` en la barra.
- **[APP] Prueba en vivo en tu BricsCAD V25.2 Pro** con un `.cui` parcial mínimo (grupo `IMTERRA`, un submenú «Superficies» y «Comandos») guardado en `_pruebas\menu033\imterra_test.cui`:
  - `(command "_.-CUILOAD" …)` **no** carga (no hace nada); `(command "_.CUILOAD" <ruta>)` **sí** (con `FILEDIA` = 0): `(menugroup "IMTERRA")` pasa a devolver el grupo.
  - Cargarlo **no basta** para ver el menú: hay que insertarlo con `(menucmd "P13=+IMTERRA.IMTERRA")` (número mayor que los menús que hay → queda **el último, tras MDT25**).
  - Una vez insertado, **se mantiene al cambiar de espacio de trabajo** (Drafting ↔ Civil Survey) en la misma sesión.
  - El menú se despliega con «Superficies ›» y «Comandos».
  - `(command "_.CUIUNLOAD" "IMTERRA")` lo **retira por completo**: la barra vuelve exactamente a la de antes (comprobado con captura). Dejé `FILEDIA` = 1 y el espacio de trabajo como estaba.
  - **No se ha comprobado** qué pasa al cerrar BricsCAD (puede reescribir `classic-ribbon.cui` y dejar el parcial anotado) ni al reiniciar: es la primera medición del plan.
- **[REF]** La cinta y el menú comparten la tabla de comandos: `RibbonBuilder` (botones por panel) y `GeneralCommands.Commands` en `Plugin.cs` (comandos por tema con descripción).

## Usuarios
Compañeros con BricsCAD Pro (V25 aquí) y yo.

## Historias
- H1: Como usuario de BricsCAD quiero un menú «IM-Terra» en la barra superior, junto a «MDT25», con los comandos agrupados por tema.
- H2: Como usuario quiero que aparezca solo al arrancar y que siga ahí tras cambiar de espacio de trabajo.
- H3: Como responsable quiero que el menú se pueda quitar del todo (desinstalar) sin tocar el resto de mi interfaz.

## Requisitos funcionales
- RF-1: AL cargarse IM-Terra en BricsCAD, EL SISTEMA añadirá a la barra de menús un menú «IM-Terra» con un submenú por tema (Puntos, Superficies, Curvado, Perfiles, Volúmenes, Viales, Infraestructuras, Imágenes, Presentaciones) y las entradas de ayuda y actualización, con los **mismos comandos y nombres que la cinta**; cada entrada ejecuta su comando `IT…` con `^C^C` como la cinta. *[APP: prueba en vivo]*
- RF-2: EL menú se **generará desde la misma tabla de comandos** que usa la cinta (sin una segunda lista a mantener): si se añade un comando a la tabla, aparece en cinta y menú. *[REF: 012 T5; constitución: una sola fuente]*
- RF-3: EL fichero `.cui` del menú se creará en una carpeta propia de IM-Terra (`%LOCALAPPDATA%\IMTerra\…`), nunca en la carpeta `Support` de BricsCAD ni dentro de otro `.cui`, y se regenerará si cambia la tabla. *[APP: los `.cui` de BricsCAD se reescriben al cerrar]*
- RF-4: CUANDO el usuario cambie de espacio de trabajo o BricsCAD reconstruya la barra, EL SISTEMA volverá a insertar el menú si falta (comprobación en inactividad, como la cinta), sin duplicarlo. *[APP: se mantiene al cambiar en la prueba; se mide la reconstrucción]*
- RF-5: SI la carga del `.cui` o la inserción falla (BricsCAD sin `CUILOAD`, `menucmd` no disponible, versión distinta), ENTONCES EL SISTEMA lo avisará una sola vez sin impedir que IM-Terra funcione (cinta y comandos siguen). *[REF: 012 RF-6]*
- RF-6: EL desinstalador (`deploy/bricscad/desinstalar-bricscad.ps1`) y el instalador **quitarán y dejarán limpio** lo que el menú añada (grupo cargado y cualquier anotación en tu `.cui`), y se documentará cómo recuperar la interfaz desde `Support_cui` si algo queda. *[REF: tu requisito de poder recuperar tu estado]*
- RF-7: LA documentación (`docs/pruebas-bricscad.md`, `docs/plataformas.md`) se corregirá: el menú **sí** existe en BricsCAD V25, con la limitación de que es por `.cui` y no por API .NET. *[REF: 015 RF-8]*

## Requisitos no funcionales
Una sola fuente (tabla compartida; lo específico de BricsCAD va en `Platform/`, nunca condicionales en el código compartido). Regresión cero en AutoCAD (esta spec no toca el código de AutoCAD salvo, como mucho, exponer la tabla de comandos con la estructura de temas). No modificar tu `classic-ribbon.cui` salvo lo que BricsCAD escriba por sí mismo al cerrar, y comprobar qué es (RF-6).

## Casos límite
Espacios de trabajo creados por el usuario (el menú se inserta con `menucmd`, no depende del nombre); dos cargas de IM-Terra (`NETLOAD` + automática): no duplicar el menú; BricsCAD con la cinta como única interfaz (barra de menús oculta: `MENUBAR` = 0; el menú queda cargado sin verse); DLL actualizada con una tabla distinta (regenerar el `.cui`); ruta del usuario con espacios o acentos (el nombre de usuario aquí es corto, pero se escapa la ruta); idioma de BricsCAD distinto de `en_US`; tcpMDT cargado o no; V26 (sin equipo).

## Fuera de alcance
Barras de herramientas de IM-Terra (la cinta las sustituye; tcpMDT las deja ocultas); menú contextual (clic derecho); iconos en el menú (texto, como el de tcpMDT en su mayoría); V26, AutoCAD (que ya tiene cinta; si Álvaro quiere menú en AutoCAD es otra spec); la «definición única de comandos» de Álvaro (si la hace, se adapta).

## Criterios de finalización
1. **Menú:** al abrir BricsCAD V25 aparece «IM-Terra» en la barra tras «MDT25», con todos los submenús y entradas de la cinta, y una entrada de cada submenú lanza su comando (comprobado con captura y el puente).
2. **Persistencia en la sesión:** sigue ahí tras cambiar de espacio de trabajo y de tema.
3. **Reinicio:** tras reiniciar BricsCAD con la carga automática de la 015, el menú está sin pasos manuales; sin esa instalación, solo al hacer `NETLOAD`.
4. **Reversibilidad:** el desinstalador deja la barra y tu `classic-ribbon.cui` como estaban (comparación de ficheros antes/después).
5. `CoreTests` sin cambios y compilación del proyecto de BricsCAD sin errores ni avisos.

## Decisiones propuestas (cámbialas si no te cuadran)
- **Posición:** al final de la barra, tras «MDT25» (así se vio en la prueba); no entre «Civil» y «Window».
- **Nombre del menú:** «IM-Terra» (como la pestaña).
- **Contenido:** solo comandos (sin iconos ni barras flotantes).
- **Dónde se escribe el `.cui`:** carpeta propia de IM-Terra bajo `%LOCALAPPDATA%\IMTerra`.

## Revisión de la propia spec (clarificación)
- **Hueco 1 (RF-3/RF-6):** no se sabe si BricsCAD, al cerrar, anota el parcial cargado con `CUILOAD` en tu `classic-ribbon.cui` (como hizo con el de tcpMDT). Si lo hace, el menú aparecería aunque IM-Terra no cargue, y habría que quitarlo con `CUIUNLOAD` al cerrar o al desinstalar. Se mide en la primera tarea del plan **con una copia** de la carpeta `Support` (no se toca la tuya) y, si hace falta probar con la real, con tu permiso y la copia de seguridad de `estado_bricscad_samuel`.
- **Hueco 2 (RF-1):** cómo lanzar `CUILOAD`/`menucmd` desde el .NET de IM-Terra (`SendStringToExecute` o línea LISP) y con `FILEDIA` = 0 sin dejarlo cambiado; se mide.
- **Hueco 3 (RF-4):** si BricsCAD reconstruye la barra por otros motivos (tema, idioma); se mide con cambios de espacio de trabajo y de tema.
- **Hueco 4 (estructura):** la tabla `GeneralCommands.Commands` tiene temas y descripciones pero **no los nombres cortos de la cinta**; hay que decidir si el menú usa los nombres de la cinta (RF-1) tomándolos de `RibbonBuilder` (exponiendo su tabla `Btn`) o de la tabla de ayuda. Propuesta: refactor mínimo en código compartido para que ambas lean la misma lista de botones por panel; se confirma en el plan (afecta al código compartido de AutoCAD, que no se puede compilar aquí).
- **Sin contradicciones** con la constitución: no hay dependencias nuevas, ni cambios de formato de fichero de proyecto.

## Dudas abiertas
- Ninguna que bloquee la spec. [Medición pendiente: qué escribe BricsCAD en tu `.cui` al cerrar con el parcial cargado.]
