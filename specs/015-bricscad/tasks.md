# Tareas — Spec 015: IM-Terra en BricsCAD (cinta, carga automática y comprobación)

**Spec:** [`spec.md`](spec.md) (Aprobada 20/11/2026) · **Plan:** [`plan.md`](plan.md) (Aprobado 20/11/2026) · **Estado de las tareas:** 24 de 24 subtareas hechas.
**Reglas de trabajo** (`00_Arranque\PROMPT_ARRANQUE.md` §Paso 5): una subtarea cada vez; **pruebas primero**; compilar y comprobar mostrando la salida real; marcar aquí con los RF cubiertos; **commit en `desarrollo_samuel`** (`T1.2 (RF-1): …`; **sin push ni PR**); seguir con la siguiente sin preguntar, **parando solo** ante una duda real, una decisión de Samuel o un cambio fuera de lo acordado (instalar fuera de las carpetas y claves propias de IM-Terra).
**Comandos** (desde `C:\Samuel\Software_en_desarrollo\IM-Terra\im-terra`): `dotnet build src/IMTerra.BricsCad -c Release -p:BricsDir="C:\Program Files\Bricsys\BricsCAD V25 en_US" -p:BricsTarget=net48 -p:Etapa=Completa` · `dotnet build tests/CoreTests -c Release` + `CoreTests.exe` (línea base: **131 OK y 11 fallos previos** con `ITCP_PRUEBAS25`).
**Pruebas en BricsCAD:** DLL desde una carpeta de pruebas (`Referencias\Analisis_tcp_MDT\_pruebas\imterra_build\<tarea>\`) con `NETLOAD` y el puente; cargar una DLL nueva exige **reiniciar BricsCAD** (cierre con `_.QUIT`, «No» a guardar el dibujo de prueba, y `open_application`; autorizado por Samuel para esta spec). Un diálogo modal bloquea el puente: usar el control de pantalla.
**Convenciones:** C# `LangVersion` 8, sin ValueTuple en `src/`; mensajes en castellano; las diferencias entre CAD solo en `Platform/`, `BricsCad.map` y `deploy/`.

Leyenda: `[ ]` pendiente · `[x]` hecha. Duración estimada entre paréntesis.

---

## T0. Mediciones en BricsCAD V25 (plan F0; sin tocar el repo)
Resultado: cada duda del plan queda medida y anotada en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` §22. La sonda es una DLL mínima de `NETLOAD` en `_pruebas\sonda015\` (fuera del repo).

- [x] **T0.1 Sonda (45 min). (RF-1, RF-2)** Proyecto mínimo con comandos de sondeo (`SONDACINTA`, `SONDABOTON`, `SONDAMENU`) y una clase `IExtensionApplication` que, al cargarse, escribe a un fichero si `ComponentManager.Ribbon` existe y qué eventos se pueden suscribir. *Hecho cuando:* compila contra BricsCAD V25 y se carga con `NETLOAD`.
- [x] **T0.2 Cinta al cargar y eventos (30 min). (RF-2)** Cargar la sonda con `NETLOAD` (cinta ya abierta) y, tras reiniciar BricsCAD, con carga automática de prueba (se mide en T0.6): ¿existe la cinta?, ¿cuándo?, ¿qué evento o bucle de inactividad sirve para esperarla? *Hecho cuando:* queda decidido cómo implementa `RibbonHost.WhenReady`.
- [x] **T0.3 Visibilidad de la pestaña (45 min). (RF-1, RF-3)** Crear una pestaña de prueba por API: ¿se ve?, ¿hay que añadirla al espacio de trabajo?, ¿cómo (API, `WSCURRENT`, comando)?, ¿sobrevive al cambio de espacio de trabajo y de tema? *Hecho cuando:* queda decidido el diseño de RF-3.
- [x] **T0.4 Botones e iconos (30 min). (RF-1)** Propiedades que difieren del botón de AutoCAD (`Orientation`, tamaño, `ShowText`, `LargeImage`/`Image`), y si una imagen WPF dibujada con la fuente `font-gis` se pinta. *Hecho cuando:* queda decidido qué sustituye a `Orientation` y si hacen falta bitmaps.
- [x] **T0.5 Menú desplegable por API (30 min). (RF-4)** ¿Permite `Bricscad.Windows.Menu`/`MenuItem` crear un menú en la barra de BricsCAD? *Hecho cuando:* queda decidido si T3 es un menú o solo el aviso.
- [x] **T0.6 Carga automática (90 min). (RF-5)** Probar, con una DLL de sondeo y **reiniciando BricsCAD sin `NETLOAD`**: (a) paquete `ApplicationPlugins` con `PackageContents.xml` en `%APPDATA%\Bricsys`; (b) clave `DemandLoad` en `HKCU`; (c) carpeta de inicio de `APPLOAD`. Se anota qué toca cada uno y se **retira** al terminar. *Hecho cuando:* queda elegido (y verificado) el mecanismo de T4 o consta que ninguno vale (se pregunta a Samuel).
- [x] **T0.7 Documentar (20 min).** Sección nueva en `Funciones_probadas.md` (§22), `Vacios_y_decisiones_abiertas.md` y `REGISTRO.md`. *Hecho cuando:* escritos.

## T1. Cinta compartida en BricsCAD (plan F1)  (RF-1, RF-2; D-1, D-2)
- [x] **T1.1 `RibbonHost` compartido y cambio mínimo en `RibbonBuilder` (45 min). (RF-1; D-2)** Crear `src/IMTerra/UI/RibbonHost.cs` con la implementación de AutoCAD (las dos llamadas originales: `ItemInitialized` y `Orientation`) y sustituir esas llamadas en `RibbonBuilder.cs`; sin cambio de conducta en AutoCAD. *Hecho cuando:* el diff del `RibbonBuilder` son solo dos llamadas; compila el proyecto de BricsCAD con `Mapa=identidad -p:Referencias=AutoCAD` (si hay DLL de AutoCAD) o se revisa a mano la equivalencia.
- [x] **T1.2 Mapa, generador y `RibbonHost` de BricsCAD (45 min). (RF-1, RF-2)** Línea `Autodesk.Windows=Bricscad.Windows` en `BricsCad.map`; quitar `UI\RibbonBuilder.cs` y `UI\RibbonHost.cs` de la lista de excluidos de `generar-fuentes.ps1` (el segundo se sustituye por `Platform/Completa/RibbonHost.cs`); implementar el de BricsCAD según T0.2 y T0.4. *Hecho cuando:* `dotnet build` de la etapa completa en BricsCAD V25 da 0 errores.
- [x] **T1.3 Cinta visible (45 min). (RF-1, RF-2)** Cargar la DLL en BricsCAD V25 y ver la pestaña «IM-Terra» con todos los paneles (captura). *Hecho cuando:* se ve y la captura queda en `Referencias\...\capturas\funciones`.
- [x] **T1.4 Botones (45 min). (RF-1)** Un clic por panel (o el comando por el puente) comprobando que se lanza el comando correcto; lectura del árbol de cinta con la API (paneles y botones frente a la tabla de `RibbonBuilder`). *Hecho cuando:* la tabla de botones coincide y los clics lanzan sus comandos.

## T2. Espacio de trabajo y tema (plan F2)  (RF-3)
- [x] **T2.1 Visibilidad persistente (60 min). (RF-3)** Aplicar el diseño de T0.3: la pestaña sigue visible tras cambiar de espacio de trabajo (`WSCURRENT`) y al reabrir BricsCAD. *Hecho cuando:* comprobado con el puente y captura.
- [x] **T2.2 Tema oscuro/claro (30 min). (RF-3)** Cambiar `COLORTHEME` y comprobar que los iconos se regeneran. *Hecho cuando:* captura en los dos temas.

## T3. Menú de reserva y degradación (plan F3)  (RF-4)
- [x] **T3.1 Degradación (60 min). (RF-4)** Si la cinta no se puede crear (error simulado con una variable de prueba o cinta no disponible), mostrar el **menú** de T0.5 (si es posible) o el aviso con `ITAYUDA`; nunca una excepción. *Hecho cuando:* probado forzando el fallo en BricsCAD.

## T4. Carga automática reversible (plan F4)  (RF-5, RF-6; D-4 a D-8)
- [x] **T4.1 Script de instalación (75 min). (RF-5; D-4, D-5, D-6)** `deploy/bricscad/instalar-bricscad.ps1`: copia la DLL y dependencias a una carpeta propia por versión, crea el paquete o la entrada según T0.6, escribe el registro de lo tocado, lista antes lo que va a hacer; **no sustituye la DLL si BricsCAD está abierto** (D-8) y avisa de que hay que reiniciarlo (RF-6). *Hecho cuando:* se ejecuta y deja el estado esperado.
- [x] **T4.2 Script de desinstalación (45 min). (RF-5; D-5)** `desinstalar-bricscad.ps1`: retira solo lo que el registro dice. *Hecho cuando:* tras instalar y desinstalar, carpetas y claves quedan como antes (comparación antes/después).
- [x] **T4.3 Prueba real (60 min). (RF-5)** Instalar, **reiniciar BricsCAD sin `NETLOAD`** y comprobar comandos (`ITAYUDA`) y cinta; desinstalar y reiniciar: sin rastro. *Hecho cuando:* los dos reinicios dan lo esperado (capturas).
- [x] **T4.4 Idempotencia y actualización (45 min). (RF-5, RF-6)** Instalar dos veces, desinstalar dos veces, instalar una versión nueva con BricsCAD abierto. *Hecho cuando:* sin errores, sin duplicados y con el aviso de reinicio.

## T5. Comprobación de los comandos en BricsCAD V25 (plan F5)  (RF-7)
- [x] **T5.1 Guion de la 012 (90 min). (RF-7)** Ejecutar `docs/guion-pruebas.md` con los `prueba_*` y `Ejemplo03`; anotar «igual / degradado / falla» por fila. *Hecho cuando:* la tabla está completa.
- [x] **T5.2 Comandos de la 005 (30 min). (RF-7)** Ya probados el 20/11/2026 (`ITSUPCREAR`, `ITSUPCONTORNO`, `ITSUPGUARDAR`, `ITSUPEDITAR`): anotarlos y probar desde la cinta. *Hecho cuando:* en la tabla.
- [x] **T5.3 Comandos de la 008 (30 min). (RF-7)** `ITVOLUMEN` con `Ejemplo03` desde la cinta. *Hecho cuando:* en la tabla.

## T6. Documentación, validación y cierre (plan F6)  (RF-8)
- [x] **T6.1 Documentación (45 min). (RF-8)** `docs/plataformas.md` (estado real de BricsCAD V25), `docs/pruebas-bricscad.md` (cinta y carga automática; ya no «no hay cinta ni menú»), `ITAYUDA` con las diferencias y resultados del guion. *Hecho cuando:* revisados.
- [x] **T6.2 `VALIDACION.md` (45 min).** RF por RF, criterios y reservas (V26 sin probar, AutoCAD sin compilar aquí, solapamiento con la T5 de Álvaro). *Hecho cuando:* completo.
- [x] **T6.3 Cierre (30 min).** `FICHA.md`, `REGISTRO.md`, `ORDEN.md`, `pr.md` (sin crear el PR) y memoria. *Hecho cuando:* coherente y `desarrollo_samuel` verde; sin push.
