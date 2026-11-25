# Tareas 029 — desarrollada en partes

Cada parte lleva su propio contexto, requisitos y criterios; las partes se desarrollaron en orden.

---

# Tareas internas 029a — Hojas

**Estado:** Hecha con reservas: 029a y 029b (23/11/2026)

## T0 — Comprobaciones previas (sin código de producto)
- [x] **T0.1** (RF-8) API elegida: `Database.Wblock(ObjectIdCollection, Point3d)` (devuelve una base nueva con las entidades clonadas) y `SaveAs`; comprobado por reflexión en `TD_Mgd.dll` de BricsCAD V25 (existen también `WblockCloneObjects` y `DeepCloneObjects`, mismas firmas que en AutoCAD). **La prueba de ejecución se hace con la sonda en T5.2** (necesita cargar un DLL nuevo: un único reinicio de BricsCAD con permiso).
- [x] **T0.2** (RF-7) API del `Viewport` en BricsCAD V25 comprobada por reflexión: `ViewCenter`, `ViewHeight`, `ViewTarget`, `CustomScale`, `StandardScale` (iguales que en AutoCAD). Secuencia prevista: crear la presentación con `LayoutManager`, crear el `Viewport` en el papel, fijar `ViewCenter`/`CustomScale`/`On = true`. **La prueba de ejecución se hace con la sonda en T4.3** (riesgo V-24 sigue abierto hasta entonces). Observado en tcpMDT: `ZOOM E` dentro de la presentación desencuadra la ventana (no usarlo en las pruebas).

## T1 — Núcleo: matriz y numeración (RF-1, RF-2)
- [x] **T1.1** `SheetsTests.cs`: oráculos del §36 (24 hojas estimadas, 6 × 4; esquinas de los 10 marcos; posiciones de texto; ventana 2400×1700 → 2 × 2). *Hecho cuando:* los tests existen y fallan.
- [x] **T1.2** `SheetGrid` (formato, escala, redondeo, matriz). *Hecho cuando:* T1.1 de geometría pasa.
- [x] **T1.3** `SheetNumbering` (tres sentidos, etiquetas ≥ 2 cifras). *Hecho cuando:* reproduce `h01…h10`, `hk01…hk10` y `m01…m10` del §36.

## T2 — Núcleo: asignación y partido (RF-3, RF-4)
- [x] **T2.1** Tests: los 14 tramos de las líneas del dibujo de prueba (≤ 1 mm), polilínea con arco partida en x = 1188, círculo y arco sobre un borde, hoja rozada, polilínea cerrada y con bulge.
- [x] **T2.2** `SheetSplit`: hojas tocadas (intersección exacta) y partido de segmentos y polilíneas.
- [x] **T2.3** `SheetSplit`: arcos y círculos por ángulos; puntos y textos por punto de inserción (D-E).
- [x] **T2.4** `SheetNames` (prefijo, nombres de fichero y de presentación, caracteres prohibidos) y prueba de rendimiento (500 hojas, 50 000 segmentos ≤ 2 s).

## T3 — Capa CAD: esquema, renumerar, borrar (RF-5, RF-6)
- [x] **T3.1** `SheetSettings` y `AppSettings.Sheets` (formatos DIN-A0…A3 y USER, valores por defecto del §36, sección `Hojas` de `config.xml`).
- [x] **T3.2** `SheetService`: dibujar marcos y textos con XDATA `INGEMISUR_TCP`/`HOJA`; localizar el esquema; recoger entidades del dibujo como datos del núcleo.
- [x] **T3.3** `ITHOJAS` (ventana de dos puntos o entidades designadas; aviso si ya hay esquema).
- [x] **T3.4** `ITHOJASNUM` y `ITHOJASBORRAR`. *Hecho cuando:* compilan en BricsCAD y funcionan sobre un dibujo sintético.

## T4 — Presentaciones (RF-7)
- [x] **T4.1** `SheetLayouts`: una presentación por hoja con el nombre del texto, papel, ventana encuadrada a escala con margen; todas/intervalo/actualizar.
- [x] **T4.2** Cajetín opcional: inserción de un bloque con atributos (`HOJA`, `NHOJAS`, `ESCALAS`, `DESIGNACION`, `FECHA`); aviso si no existe.
- [x] **T4.3** `ITHOJASPRES` y diferencias BricsCAD en `Platform\` si las hay.

## T5 — Partir y guardar (RF-8)
- [x] **T5.1** `ITHOJASPARTIR` (aplica el partido del núcleo en el dibujo).
- [x] **T5.2** `SheetSaver`: un `.dwg` por hoja (`nombre + texto`), quitar lo guardado y avisar de lo que queda sin hoja.
- [x] **T5.3** `ITHOJASGUARDAR` (diálogo de fichero, sobrescritura).

## T6 — Cuadros, vista previa y registro (RF-9, RF-10)
- [x] **T6.1** `PreviewsSheet` (matriz sobre la ventana y numeración) y cuadros con atributos y validación.
- [x] **T6.2** `CommandTable` (panel «Hojas»), `MenuTests`, `ITAYUDA`, README, mensajes de RF-10 y un solo `U` por comando.

## T7 — Sonda, validación y documentación
- [x] **T7.1** `SheetProbe` (`ITPRUEBAHOJAS`) y ejecución en BricsCAD V25 con capturas del cuadro y de la vista previa.
- [x] **T7.2** `docs\pruebas-bricscad.md`, `VALIDACION_029.md` (RF por RF), `pr_029.md`, REGISTRO y ORDEN («Hecha»).


---

# Tareas internas 029b — Utilidades de dibujo de uso diario

**Estado:** Hecha con reservas: 029a y 029b (23/11/2026)

## T1 — Núcleo: cotas, longitudes y `.CAP` (RF-1, RF-2, RF-3)
- [x] **T1.1** `UtilitiesTests.cs`: oráculos del §37 (cotas 45,49915 en (270, 250) y 47,61057 en (290, 310) con `u029.SUP`; longitudes 2D 67,678 y 3D 116,878; `.CAP` idéntico a `u029.CAP`), más los casos sintéticos de la spec. *Hecho cuando:* los tests existen y fallan.
- [x] **T1.2** `Elevation` (cota por vértice, vértices fuera de la superficie, discretización de arcos). *Hecho cuando:* pasan los tests de cotas.
- [x] **T1.3** `PolyMeasure` (longitud 2D y 3D con bulge, totales, pendiente en %). *Hecho cuando:* pasan los tests de longitudes y pendiente.
- [x] **T1.4** `LayerList` (leer, escribir y resolver `.CAP`). *Hecho cuando:* el `.CAP` reescrito es idéntico byte a byte.
- [x] **T1.5** Prueba de rendimiento (100 000 vértices sobre 100 000 triángulos ≤ 2 s) y compilación en net46 y net8.0.

## T2 — Elevar a la superficie (RF-4)
- [x] **T2.1** `UtilSettings` (`ElevOptions`: incluir 3D, discretización de arcos, cambiar color) y `AppSettings.Utils`.
- [x] **T2.2** `UtilService`: convertir `Line`, `LWPOLYLINE` y `Arc` a datos del núcleo y reemplazarlos por `Polyline3d` con las propiedades de la original (`SetPropertiesFrom`, XDATA, color opcional).
- [x] **T2.3** `ITELEVSUP` (superficie actual, designación, aviso de vértices fuera). *Hecho cuando:* compila en BricsCAD V25.

## T3 — Longitud de polilíneas (RF-6)
- [x] **T3.1** Opciones (2D, 3D o ambos, rotular nombre, altura de texto, capa del rótulo) y texto `Pol n⏎Dist 2D:⏎Dist 3D:` con 3 decimales.
- [x] **T3.2** `ITLONGPOL` (rótulo en el primer vértice, listado con totales en la línea de comandos). *Hecho cuando:* compila en BricsCAD V25.

## T4 — Aislar y limpiar capas (RF-7)
- [x] **T4.1** `UtilService`: aislar (congelar las demás salvo `0`; capa actual a la primera elegida), limpiar (borrar entidades también en capas congeladas o bloqueadas y restaurar su estado) y avisos de capas inexistentes o de xref.
- [x] **T4.2** Lista de capas con el editor de casillas existente (`LayerListEditor`) más cargar y guardar `.CAP` y designar entidades (se simplifica el cuadro de dos listas de tcpMDT; se anota en la validación).
- [x] **T4.3** `ITCAPASAISLAR` e `ITCAPASLIMPIAR`. *Hecho cuando:* compilan en BricsCAD V25.

## T5 — Rotular pendiente (RF-5) — 🛑 antes de implementar se confirma con Samuel el aspecto de la flecha y el texto
- [x] **T5.1** Preguntar a Samuel: posición y tamaño del texto, flecha (polilínea propia), capas `FLECHAS+`/`FLECHAS-` y colores.
- [x] **T5.2** Opciones y `UtilService` de pendiente (dos puntos con cota, línea o tramos de una polilínea).
- [x] **T5.3** `ITPENDIENTE`. *Hecho cuando:* compila en BricsCAD V25.

## T6 — Cuadros, vistas previas y registro (RF-8, RF-9)
- [x] **T6.1** `PreviewsUtil` y cuadros con validación y mensajes (sin superficie, entidad no válida, lista vacía…).
- [x] **T6.2** `CommandTable` (panel «Utilidades»), `MenuTests`, `ITAYUDA`, README y un solo `U` por comando.

## T7 — Sonda, validación y documentación
- [x] **T7.1** `UtilProbe` (`ITPRUEBAUTIL`) y ejecución en BricsCAD V25 (reinicio autorizado) con capturas del cuadro y de la vista previa.
- [x] **T7.2** `docs\pruebas-bricscad.md`, `VALIDACION_029b.md` (RF por RF), `pr_029b.md`, REGISTRO y ORDEN («Hecha»).
