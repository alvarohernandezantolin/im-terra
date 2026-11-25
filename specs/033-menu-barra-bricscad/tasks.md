# Tareas — Spec 033: menú «IM-Terra» en la barra de menús de BricsCAD

**Spec:** [`spec.md`](spec.md) (Aprobada 21/11/2026) · **Plan:** [`plan.md`](plan.md) (Aprobado 21/11/2026) · **Estado de las tareas:** 20 de 20 subtareas hechas.
**Reglas de trabajo** (`00_Arranque\PROMPT_ARRANQUE.md` §Paso 5): una subtarea cada vez; **pruebas primero**; compilar y comprobar mostrando la salida real; marcar aquí con los RF cubiertos; **commit en `desarrollo_samuel`** (`T2.1 (RF-1): …`, acabado en `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`; **sin push ni PR**); seguir con la siguiente sin preguntar, **parando solo** ante una duda real, una decisión tuya o un cambio fuera de lo acordado.
**Comandos** (desde `C:\Samuel\Software_en_desarrollo\IM-Terra\im-terra`): `dotnet build src/IMTerra.BricsCad -c Release -p:BricsDir="C:\Program Files\Bricsys\BricsCAD V25 en_US" -p:BricsTarget=net48 -p:Etapa=Completa` · `dotnet build tests/CoreTests -c Release` + `CoreTests.exe` con `ITCP_SIN_RED=1 ITCP_PRUEBAS25=...\_pruebas` (línea base: **131 OK y 11 fallos previos**).
**Pruebas en BricsCAD:** DLL desde `Referencias\Analisis_tcp_MDT\_pruebas\imterra_build\t<n>\` con `NETLOAD` y el puente (`FILEDIA` 0); una DLL nueva exige reiniciar BricsCAD; el puente solo actúa sobre el dibujo con el que arrancó BricsCAD; los diálogos modales lo bloquean. Todo lo que genere la prueba, en `_pruebas\menu033`.
**Convenciones:** C# `LangVersion` 8, sin ValueTuple en `src/`; mensajes en castellano con tildes; diferencias entre CAD solo en `Platform/`, `BricsCad.map` y `deploy/`.

Leyenda: `[ ]` pendiente · `[x]` hecha. Duración estimada entre paréntesis.

---

## T0. Mediciones en BricsCAD V25 (plan F0; sin tocar el repo) — HECHA 21/11/2026\n> **Resultado que cambia el diseño (ver `REGISTRO.md`):** la API trae `Application.LoadPartialMenu` / `UnloadPartialMenu` / `IsMenuGroupLoaded` (sin diálogo, idempotente, sin `menucmd`); BricsCAD **anota el parcial en tu `.cui`** y el menú **persiste tras reiniciar**; no hay que vigilar la barra, solo asegurar que el grupo está cargado y con el contenido actual. Se adaptan T3, T4 y T5 abajo.
Resultado: cada duda queda medida y anotada en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` §22 (apartado «Menú de la barra») y en `REGISTRO.md`.

- [x] **T0.1 Persistencia al cerrar (45 min). (RF-6)** Copia de seguridad de `classic-ribbon.cui` (y SHA-256), cargar `imterra_test.cui` con `CUILOAD`, insertar el menú, cerrar BricsCAD (`_.QUIT`, «No» al dibujo de prueba), comparar el `.cui` con la copia y reabrir para ver si el menú sigue ahí; **restaurar la copia** y volver a comprobar el hash. *Hecho cuando:* consta si BricsCAD anota el parcial (qué líneas) y cómo se deja limpio.
- [x] **T0.2 Lanzar y detectar desde .NET (60 min). (RF-3, RF-4, RF-5)** Con una DLL de sondeo (fuera del repo): ¿`SendStringToExecute`, `Editor.Command` o una línea LISP ejecutan `CUILOAD` sin diálogo y sin dejar `FILEDIA` cambiado?; ¿cómo saber que el grupo está cargado (`menugroup`) y que el menú ya está en la barra (`menucmd "Pn=?"` u otra)? *Hecho cuando:* queda elegido el método de `MenuHost` y la comprobación anti-duplicados.
- [x] **T0.3 Reconstrucción de la barra (30 min). (RF-4)** Cambiar `COLORTHEME`, cambiar de espacio de trabajo (incluido uno creado a propósito y borrado después) y cerrar/abrir la barra con `MENUBAR`: ¿el menú desaparece alguna vez? *Hecho cuando:* queda decidido qué vigila el `Idle`.
- [x] **T0.4 Macros reales (30 min). (RF-1)** En el `.cui` de prueba, entradas con `^C^C_ITAYUDA `, nombres con acentos y `&`/`<` escapados: ¿se ejecutan, se ven bien y llegan a la línea de comandos como `_ITAYUDA`? *Hecho cuando:* la forma de la macro y el escapado quedan fijados.
- [x] **T0.5 Documentar (20 min).** `Funciones_probadas.md` §22, `Vacios_y_decisiones_abiertas.md` y `REGISTRO.md`. *Hecho cuando:* escritos.

## T1. Tabla única de comandos (plan F1)  (RF-2; D-1, D-2)
- [x] **T1.1 Pruebas de la tabla (30 min). (RF-2)** En `CoreTests`: 11 paneles con el recuento y el orden actuales de la cinta, comandos únicos que empiezan por `IT`, ni textos ni ayudas vacíos, glifos distintos de cero. *Hecho cuando:* las pruebas existen y fallan (aún no hay tabla).
- [x] **T1.2 `CommandTable` (45 min). (RF-2)** `src/IMTerra.Core/Ui/CommandTable.cs` con los datos de los 11 `Panel(...)` de `RibbonBuilder.Build()` (textos, comandos, glifos, ayudas y nº de botones grandes). *Hecho cuando:* las pruebas de T1.1 pasan.
- [x] **T1.3 `RibbonBuilder` lee la tabla (45 min). (RF-2; R-4)** `Build()` recorre `CommandTable.Panels`; los colores se buscan por título del panel; sin otros cambios. *Hecho cuando:* compila BricsCAD (0/0), el diff es solo mover datos, y la cinta de BricsCAD es idéntica a la de antes (árbol y captura).

## T2. Generador del `.cui` (plan F2)  (RF-1, RF-3; D-2, D-4)
- [x] **T2.1 Pruebas del generador (45 min). (RF-1, RF-3)** En `CoreTests`: XML bien formado; un `MenuMacro` por comando; UIDs únicos; cada `MacroRef` y `PopMenuRef` resuelven; escapado de `& < > "` y acentos; dos ejecuciones dan el mismo texto; el raíz se llama «IM-Terra» y tiene un submenú por panel. *Hecho cuando:* existen y fallan.
- [x] **T2.2 `MenuCui` (90 min). (RF-1, RF-3)** `src/IMTerra.Core/Ui/MenuCui.cs`, con la forma medida en T0.4 (grupo `IMTERRA`, `MacroGroup`, `MenuRoot/PopMenuRoot`, sin `Workspace`, ya que el parcial no los aplica `[APP]`). *Hecho cuando:* pasan las pruebas y BricsCAD carga el resultado de verdad (`menugroup`).

## T3. `MenuHost` en BricsCAD (plan F3)  (RF-1, RF-3, RF-5; D-3, D-5, D-8)
- [x] **T3.1 Estructura (45 min). (RF-5; D-8)** `src/IMTerra/UI/MenuHost.cs` (compartido, `Init()` vacío), línea en `generar-fuentes.ps1` (`$excluir`), `InitMenu()` en `Plugin.cs` con `try/catch`. *Hecho cuando:* compila BricsCAD y el comportamiento de AutoCAD no cambia.
- [x] **T3.2 `Platform/Completa/MenuHost.cs` (90 min). (RF-1, RF-3)** Escribir el `.cui` en `%LOCALAPPDATA%\IMTerra\menu\` si el texto cambió; si el grupo ya está cargado con un contenido antiguo, `UnloadPartialMenu` y volver a cargar; `Application.LoadPartialMenu(ruta)` si no está (T0.2: sin `menucmd` ni `FILEDIA`). *Hecho cuando:* con `NETLOAD` aparece el menú «IM-Terra» al final de la barra (captura).
- [x] **T3.3 Entradas (45 min). (RF-1)** Cada submenú se despliega con los textos de la cinta y una entrada por submenú lanza su comando (`ITAYUDA`, `ITSUPINFO`…) comprobando la línea de comandos. *Hecho cuando:* comprobado y con captura.

## T4. Idempotencia y degradación (plan F4)  (RF-4, RF-5; D-6 sustituida por T0.3)
- [x] **T4.1 Idempotencia y recarga (60 min). (RF-4)** Sin vigilancia en inactividad (T0.3: el menú persiste en espacios de trabajo y tema): al cargar IM-Terra, si el grupo está y su `.cui` no ha cambiado no se hace nada; si cambió, se descarga y se carga; sin duplicar tras `NETLOAD` repetido, tras reiniciar con el menú ya anotado y con el `.cui` borrado. *Hecho cuando:* pruebas por el puente y captura en cada caso.
- [x] **T4.2 Aviso único (30 min). (RF-5)** Variable de prueba `ITCP_SIN_MENU` que simula el fallo de `CUILOAD`: un solo mensaje, cinta y comandos siguen. *Hecho cuando:* probado.

## T5. Scripts y reversibilidad (plan F5)  (RF-6)
- [x] **T5.1 Instalador y desinstalador (60 min). (RF-6)** Según T0.1: registrar en `instalacion-bricscad.json` lo del menú; el desinstalador retira la carpeta `menu`, y, si BricsCAD anotó el parcial en tu `classic-ribbon.cui`, **solo esa línea** (con BricsCAD cerrado y copia previa; si está abierto, avisa y lo deja pendiente). `-SoloMostrar` lo lista. *Hecho cuando:* se ejecutan y listan bien.
- [x] **T5.2 Prueba real (60 min). (RF-6)** Instalar, reiniciar sin `NETLOAD` → menú; desinstalar, reiniciar → ni menú ni rastro; hash de `classic-ribbon.cui` igual al de antes (o restaurado). *Hecho cuando:* los dos reinicios dan lo esperado (capturas).

## T6. Comprobación, documentación y cierre (plan F6)  (RF-7)
- [x] **T6.1 Regresión (30 min).** `CoreTests` (131 OK + 11 previos + las nuevas), compilación BricsCAD 0/0, tabla de botones de la cinta igual, guion de la 012 (las 5 filas más sensibles: ITPUNIMP, ITSUPACT, ITCURVAR, ITIMGINS, ITAYUDA). *Hecho cuando:* anotado.
- [x] **T6.2 Documentación (45 min). (RF-7)** `docs/pruebas-bricscad.md` y `docs/plataformas.md` (corregir «sin menú»), `ITAYUDA` si procede, `Funciones_probadas.md` §22. *Hecho cuando:* escritos y commit.
- [x] **T6.3 Validación y PR (45 min).** `VALIDACION.md`, `pr.md` (copia con fecha, «Create a merge commit», sin push), `FICHA.md`, `ORDEN.md`, `REGISTRO.md`, memoria. *Hecho cuando:* escritos; spec 033 con veredicto.
