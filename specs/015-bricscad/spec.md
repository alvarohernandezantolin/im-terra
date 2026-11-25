# Spec interna 015 — IM-Terra en BricsCAD: cinta, carga automática y comprobación de los comandos

**Estado:** Hecha (20/11/2026) · **Fase:** H4 · **Depende de:** 012 (base de compilación, hecha; su T5 «definición única de comandos» la hace Álvaro) · **Estimación de esta spec interna:** 6-10 días (la 015 de Álvaro es de 12-22) · **Referencia (solo lectura):** `im-terra\specs\015-bricscad\spec.md`.

## Contexto y objetivo
IM-Terra ya **compila y se carga en BricsCAD V25 Pro** (etapa completa, `NETLOAD`): lo he usado para probar las specs 005 y 008 (los comandos `IT…` funcionan). Pero en BricsCAD **no hay cinta ni menú** (el sustituto de `Platform/Completa/RibbonBuilder.cs` solo avisa de que se escriban los comandos) y **hay que cargarlo a mano con `NETLOAD` en cada sesión**. Esta spec cubre lo que falta para que un compañero con BricsCAD lo use como en AutoCAD: **acceso gráfico** (pestaña «IM-Terra» en la cinta), **carga automática** y **comprobación de que los comandos dan los mismos resultados**.

## Lo observado (Paso 0, 20/11/2026) y lo que se sabe
- **[APP] BricsCAD V25 Pro** (el del equipo, .NET Framework 4.8; V26 no está disponible aquí). `BrxMgd.dll` ofrece `Bricscad.Windows.RibbonControl`, `RibbonTab`, `RibbonPanelSource`, `RibbonButton`, `RibbonCommandItem`, `RibbonSplitButton`, `Menu`/`MenuItem`, `PaletteSet` y `ComponentManager` (herramienta `tools/DescubrirApi` y reflexión sobre las DLL).
- **[APP] El `RibbonBuilder` compartido de AutoCAD casi compila para BricsCAD:** con una línea nueva en `BricsCad.map` (`Autodesk.Windows=Bricscad.Windows`; el mapa solo tenía `Autodesk.AutoCAD.Windows`) quedan **3 errores**: `RibbonButton.Orientation` (propiedad que no existe) y `ComponentManager.ItemInitialized` (evento que no existe, usado en 2 sitios). Es decir, la cinta se puede reutilizar casi entera; solo hay que resolver esas dos diferencias y comprobar el comportamiento real.
- **[REF] Foros y ayuda de Bricsys (a confirmar con una prueba):** una pestaña añadida por API (`ComponentManager.Ribbon.Tabs.Add`) **solo se muestra si está incluida en un espacio de trabajo**; el evento de cambio de colección puede no dispararse; no consta que la cinta exista ya al cargar el complemento. La ayuda actual de Bricsys describe la carga automática por **paquetes** (`ApplicationPlugins` con `PackageContents.xml`, comando `APPAUTOLOADER`); mensajes antiguos del foro dicen que no funcionaba y recomiendan el registro `DemandLoad` o `APPLOAD` con carpeta de inicio. **No está decidido cuál funciona en V25: se mide.**
- **[APP] En el equipo no hay ninguna aplicación cargada automáticamente** (`ApplicationPlugins` no existe); tcpMDT 25 corre como BRX con su propia pestaña «MDT25» en la cinta, lo que demuestra que una pestaña propia es posible.
- **[REF] Hechos de la 012:** `docs/pruebas-bricscad.md` («en BricsCAD todavía no hay cinta ni menú»), `docs/plataformas.md`, `deploy/hosts/BricsCad.map`, `src/IMTerra.BricsCad/Platform/`.

## Usuarios
Compañeros con BricsCAD Pro o superior (V25 aquí; V26 y .NET 8 sin probar) y yo, que pruebo en V25.

## Historias
- H1: Como usuario de BricsCAD quiero ver la pestaña «IM-Terra» con sus paneles y botones, como en AutoCAD, y lanzar los comandos con un clic.
- H2: Como usuario quiero que IM-Terra se cargue solo al abrir BricsCAD, sin `NETLOAD`.
- H3: Como responsable quiero saber con una prueba qué comandos dan en BricsCAD el mismo resultado que en AutoCAD y cuáles no.

## Requisitos funcionales
- RF-1: AL cargarse IM-Terra en BricsCAD, EL SISTEMA creará en la cinta la pestaña «IM-Terra» con los mismos paneles y botones que en AutoCAD (misma tabla de comandos y orden), reutilizando el código compartido del `RibbonBuilder`; las diferencias de API solo irán en `Platform/`. *[APP: casi compila; REF: 012 RF-3, RF-7]*
- RF-2: SI la cinta de BricsCAD no existe todavía al cargar el complemento, ENTONCES EL SISTEMA esperará a que exista (evento o, si no hay, comprobación en inactividad) sin bloquear la carga ni lanzar errores. *[REF: foro; se mide]*
- RF-3: CUANDO el usuario cambie de espacio de trabajo, EL SISTEMA mantendrá la pestaña visible (la incluirá en el espacio activo o la reconstruirá). *[REF: la pestaña por API solo se ve si está en un espacio de trabajo]*
- RF-4: SI no se puede crear la cinta (BricsCAD sin cinta, edición o versión que no la admiten), ENTONCES EL SISTEMA ofrecerá como alternativa un **menú** de BricsCAD con los mismos comandos o, como último recurso, el aviso actual con `ITAYUDA`, sin fallar. *[REF: 012 RF-6 degradación avisada]*
- RF-5: EL SISTEMA se cargará automáticamente al iniciar BricsCAD con el mecanismo que se compruebe que funciona en V25 (paquete en `ApplicationPlugins`, `DemandLoad` en el registro o carpeta de inicio de `APPLOAD`), con instalación y desinstalación por script (`deploy/`) que **no toquen nada fuera de la carpeta y claves propias de IM-Terra** y no necesiten administrador si se puede. *[REF: 015 RF-7, 011]*
- RF-6: CUANDO se actualice IM-Terra, EL SISTEMA avisará de que BricsCAD debe reiniciarse para cargar la DLL nueva (un ensamblado .NET cargado no se sustituye). *[APP: observado hoy]*
- RF-7: EL SISTEMA ejecutará en BricsCAD V25 el guion de pruebas de la 012 (`docs/guion-pruebas.md`) más los comandos nuevos de las specs 005 y 008, y anotará por comando si el resultado es el mismo que en AutoCAD (Álvaro prueba AutoCAD), si degrada con aviso o si falla. *[REF: 015 RF-4 a RF-6]*
- RF-8: LAS diferencias de comportamiento que se encuentren en BricsCAD se documentarán en `docs/plataformas.md` y, si una función no se puede ofrecer, en `ITAYUDA`. *[REF: 015 RF-8]*

## Requisitos no funcionales
Una sola fuente para AutoCAD y BricsCAD (las diferencias en `Platform/` y en `BricsCad.map`, nunca condicionales en el código compartido). Regresión cero en AutoCAD (lo comprobará Álvaro; aquí `CoreTests` y la compilación del proyecto de AutoCAD no cambian de comportamiento). La carga automática no puede dejar BricsCAD inestable ni modificar su configuración global.

## Casos límite
BricsCAD sin espacio de trabajo activo o con la cinta cerrada; cambio de espacio de trabajo y tema oscuro/claro (iconos); dos IM-Terra instaladas (la de `NETLOAD` y la automática); DLL bloqueada por Windows; V26 (.NET 8, no hay equipo para probarlo); BricsCAD con la API .NET no disponible (edición base); fuente de iconos no disponible; carga con el dibujo de inicio vacío o con varios dibujos abiertos.

## Fuera de alcance
V26 y posteriores (sin equipo; se deja el proyecto preparado, como ahora); BricsCAD Lite y BIM; ZWCAD (spec 014); la definición única de comandos de la T5 de la 012 (de Álvaro: si la hace, mi código se adapta al suyo); el instalador general con actualizador por plataforma (T6 de la 012); portar las funciones de tcpMDT que no existan.

## Criterios de finalización
1. **Cinta:** al abrir BricsCAD V25 aparece la pestaña «IM-Terra» con todos sus paneles y botones; un clic en cada botón lanza su comando (comprobado con una captura y con el puente de BricsCAD).
2. **Carga automática:** tras reiniciar BricsCAD, IM-Terra está cargado y la pestaña visible **sin** `NETLOAD`; el script de desinstalación lo deja como estaba.
3. **Degradación:** con la cinta no disponible se ve el menú o el aviso y los comandos siguen funcionando.
4. **Comprobación:** tabla de resultados del guion y de los comandos de la 005 y 008 en V25, con las diferencias documentadas.
5. `CoreTests` sin cambios y la compilación para BricsCAD y AutoCAD (esta, si hay DLL) sin errores.

## Decisiones de Samuel (20/11/2026)
- **Instalación real:** sí, con script reversible (RF-5): solo una carpeta de IM-Terra bajo `%APPDATA%\Bricsys` o claves propias de IM-Terra, con desinstalación; se prueba con reinicios de BricsCAD.
- **Versión de los compañeros:** V25, como la de este equipo: se prueba completo con .NET Framework 4.8. V26 (.NET 8) queda preparado en el proyecto y sin verificar.
- **T5 de Álvaro:** solo lo mínimo para BricsCAD (línea del mapa y `Platform/`); no se refactoriza la cinta ni se crea la tabla única de comandos. Si Álvaro la unifica después, mi código se adapta al suyo.

## Revisión de la propia spec (clarificación)
- **Hueco 1 (RF-2/RF-3):** no se sabe si en V25 la cinta existe al cargar ni si la pestaña por API se ve sin espacio de trabajo; la respuesta decide el diseño de RF-2/RF-3 y se mide en la primera tarea del plan, antes de escribir código definitivo.
- **Hueco 2 (RF-5):** el mecanismo de carga automática (paquete, registro, carpeta de inicio) se elige por medición; si ninguno funciona sin administrador se informa y se propone una alternativa (p. ej. línea en el archivo de inicio del usuario `acad.lsp`/`bricscad.rx`-equivalente), con tu permiso.
- **Hueco 3 (RF-7):** el guion de la 012 está pensado para AutoCAD y puede necesitar entradas de ejemplo; se ejecuta con los `prueba_*` y `Ejemplo03` del análisis.
- **Hueco 4 (iconos):** la cinta usa glifos de una fuente embebida dibujados en WPF; en BricsCAD el soporte de `ImageSource` en `RibbonButton` puede diferir (se mide).
- **Sin contradicciones** con la constitución: no hay dependencias nuevas, ni cambios de formato de fichero; la configuración compartida (`config.xml`) no cambia.

## Dudas abiertas
- [Medición pendiente, no es pregunta: qué mecanismo de carga automática funciona en V25 y si la pestaña por API se ve sin tocar el espacio de trabajo.]
