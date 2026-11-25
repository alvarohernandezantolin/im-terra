# Tareas internas 037 — Transversales esviados (`.TRE`) y editor de perfiles por P.K.

**Spec:** `spec_037.md` (Aprobada) · **Plan:** `plan_037.md` (Aprobado 25/11/2026) · Una subtarea = un commit en `desarrollo_samuel`, en castellano: `Tn.m (RF-…): …`. Tests primero. Oráculos en `Referencias\Analisis_tcp_MDT\_pruebas\transversales_037` (variable `ITCP_PRUEBAS25`; las pruebas se saltan si faltan). Cada tarea compila BricsCAD Completa y Mínima y pasa `CoreTests` (solo los 6 fallos conocidos).

## 037a — Esviados

### T0. Oráculos y deducción del signo (RF-3, RF-4)
- [x] T0.1 Cargador de oráculos de la 037 en `CoreTests` (rutas, lectura tolerante de `.TRE` solo para pruebas, comparación con tolerancia ±1,5 mm) y registro en `Program.cs`. *Hecho cuando:* una prueba lee los dos `.TRE` y comprueba nº de cortes, esviajes y nº de vértices de cada corte (20, 21, 23, 23, 19, 21 y 21, 21, 24, 26, 28, 28).
- [x] T0.2 Prueba roja `SkewOracleA` con las dos convenciones de signo en una función de apoyo (candidatos «hacia PK creciente» y «hacia PK decreciente»). *Hecho cuando:* se sabe cuál reproduce los seis cortes; la convención elegida queda anotada en `plan_037.md` §3.3 y en `REGISTRO.md`.

### T1. `.TRE` (RF-1)
- [x] T1.1 Pruebas rojas `TreRoundTrip` (ida y vuelta idéntica byte a byte de los dos oráculos; `n` incoherente → incidencia; esviaje fuera de formato → incidencia). *Hecho cuando:* fallan por falta de `TreFile`.
- [x] T1.2 `TraProfile.Skew` y conservación en `CrossEdit.Clone` y en las operaciones que copian perfiles (prueba con `.TRE`). *Hecho cuando:* las pruebas de `CrossEdit` existentes siguen verdes y una nueva confirma que `Skew` sobrevive a Clone, ShiftPk, Invert y Extend.
- [x] T1.3 `TreFile.Read/Parse/ToText/Write` (Latin-1, CRLF, `%8.3f`, sin cabecera, respaldo `.BAK`). *Hecho cuando:* `TreRoundTrip` en verde.

### T2. Lista de PK esviados `.TED` (RF-2, RF-5)
- [x] T2.1 Pruebas rojas `TedRoundTrip`, `TedExpand` (PK del oráculo A) y `SkewValidation` (cuatro mensajes de tcpMDT y «sin cortes»).
- [x] T2.2 `SkewGroup`, `TedFile.Read/Write`, `Validate` y `Expand(axis)`. *Hecho cuando:* las tres pruebas en verde.

### T3. Generar cortes esviados (RF-3, RF-4)
- [x] T3.1 Pruebas rojas `SkewOracleA`, `SkewOracleB`, `SkewZeroIsNormal` y `SkewSymmetry` (vértices ±1,5 mm, códigos, orden; esviaje 0 = `Profile` = `Solera.TRA`).
- [x] T3.2 `CrossGenerate.ProfileSkewed` (recta girada con la convención de T0.2, distancias sobre la recta, longitud izquierda/derecha, Extremos, vértice de eje, fusión de vértices) y `Profile` delegando con esviaje 0. *Hecho cuando:* A y 0 en verde.
- [x] T3.3 `GenerateSkewed(axis, surface, groups, o)` (orden de los grupos, corte sin vértices no se escribe) y el caso ±100. *Hecho cuando:* B en verde o el caso 100 queda **declarado** en `REGISTRO.md` con su diferencia; medida de RNF-2 (500 cortes ≤ 3 s).

### T4. Listado (RF-6)
- [x] T4.1 Prueba roja `SkewListing` y `CrossListing.Skews(doc)`. *Hecho cuando:* seis filas P.K./Esviaje con tres decimales, texto y CSV por `ListingText/ListingCsv`.

### T5. Dibujo (RF-7)
- [x] T5.1 Pruebas rojas `SkewDrawMatch` con `dib_esv_a.csv` y `dib_esv_b.csv` (entidades por capa, vértices ±1,5 mm; posición y formato de `Esv=`) reutilizando el cargador de `CrossDrawMatch`.
- [x] T5.2 `CrossDrawOptions.ShowSkew/SkewPrefix`, texto del esviaje en `CrossDrawer.Build` y esviaje por perfil en `CrossLink`. *Hecho cuando:* ambas pruebas en verde y las de la 034b intactas.

### T6. Comando `ITTRAESVIADOS` (RF-8)
- [x] T6.1 `SkewGroupsForm` (ListView, Insertar/Editar/Borrar, Leer/Grabar `.TED`, validación) y su prueba de lógica sin ventana. *Hecho cuando:* compila en ambas etapas.
- [x] T6.2 `CrossSkewSettings` (superficie, fichero, longitudes, extremos) y `PreviewsCrossSkew`. *Hecho cuando:* la vista previa muestra cada parámetro (regla de AGENTS.md) y la prueba de vistas previas pasa.
- [x] T6.3 `CrossSkewCommands.ITTRAESVIADOS`: pide eje, abre el cuadro, genera, escribe el `.TRE` con `.BAK` y avisa del resultado. *Hecho cuando:* compila y la sonda de T8 lo recorre.

### T7. `ITTRALISTAR` e `ITTRADIBUJAR` con `.TRE` (RF-10)
- [x] T7.1 `ITTRALISTAR`: por extensión usa `TreFile` y `Skews` (con la tabla P.K./Esviaje). *Hecho cuando:* compila; sonda en T8.
- [x] T7.2 `ITTRADIBUJAR`: acepta `.TRE`, casilla «Esviaje», vista previa actualizada. *Hecho cuando:* compila; sonda en T8.

### T8. Integración 037a (RF-11)
- [x] T8.1 `Plugin.cs` (`ITAYUDA`), `CommandTable.cs` (botón del panel Transversales), README y cuentas de `MenuTests`. *Hecho cuando:* las pruebas de menú y de botones pasan con las cuentas nuevas.
- [x] T8.2 Sonda `ITPRUEBAESV` (obtener los dos `.TRE`, listar, dibujar y comparar con los oráculos; informe en `%TEMP%\*_probe.txt`) y ejecución en BricsCAD V25. *Hecho cuando:* informe sin fallos y copia en esta carpeta (`esv_probe_V25.txt`).

## 037b — Editor

### T9. Modelo de edición (RF-12)
- [x] T9.1 Pruebas rojas `EditModelOps` (mover, cota, código, insertar, eliminar uno, rango, ventana, añadir perfil, fusionar, eliminar PK), `EditModelRules` (sin dos cotas a la misma distancia, acotado entre vecinos, vértice del eje) y `EditModelUndo` (deshacer/rehacer por PK y propiedad aleatoria de 200 operaciones).
- [x] T9.2 `ProfileEditModel` con documento, PK actual, selección y pila de deshacer/rehacer por PK. *Hecho cuando:* las tres pruebas en verde.
- [x] T9.3 Prueba `EditorSaveOracle`: editar el vértice del PK 10 de `Solera.TRA` y escribir = `editor_a.TRA` numéricamente (1 línea distinta); sin editar, idéntico. *Hecho cuando:* en verde con `TraFile.Write`.

### T10. Visor, imán y medidas (RF-13, RF-14)
- [x] T10.1 Pruebas rojas `ProfileViewMath` (mundo↔pantalla, factor vertical, zoom más/menos/ventana/extensión, pasos de rejilla) y `ProfileSnap`/`ProfileMeasure`.
- [x] T10.2 `ProfileView`, `ProfileSnap` y medidas (distancia, pendiente %, ΔX, ΔZ). *Hecho cuando:* las pruebas en verde.
- [x] T10.3 Colores de los cortes vecinos y selección de los hasta 3 anteriores y 3 posteriores (con «solo PK comunes»). *Hecho cuando:* prueba de colores y de límites (primer y último PK).

### T11. Ajustes (RF-16)
- [x] T11.1 Prueba roja `EditorSettingsRoundTrip` (la sección nueva se guarda y un `config.xml` antiguo se lee igual).
- [x] T11.2 Sección `RevisorPerfiles` en `Settings` con sus atributos y vista previa. *Hecho cuando:* en verde y la copia de `config.xml` del equipo sigue leyéndose.

### T12. Ventana (RF-13)
- [x] T12.1 `ProfileCanvas` (GDI+, doble búfer): rejilla, marcas lineales, perfil actual en cian, vecinos, vértices, rótulo del PK, factor vertical y zoom. *Hecho cuando:* compila y un banco de pruebas dibuja un corte de 10 000 vértices en ≤ 100 ms (RNF-2).
- [x] T12.2 `ProfileEditorForm`: tabla Distancia/Cota/Código editable con «+» y papelera por vértice, pie (elementos, PK, cota del eje), lista de PK, barra de navegación, estado con coordenadas del cursor, atajos. *Hecho cuando:* compila en ambas etapas y se abre en BricsCAD.
- [x] T12.3 Barra superior: abrir, guardar, rejilla, marcas, fondo, grosor, factor vertical, contadores de cortes previos y posteriores, deshacer/rehacer y ajustes. *Hecho cuando:* cada botón actúa y se ve en la ventana.

### T13. Ratón (RF-14; mejor esfuerzo, D-5)
- [x] T13.1 Arrastrar un vértice (acotado entre vecinos), insertar sobre la línea, eliminar uno, rango y ventana, con imán a vértices y puntos medios. *Hecho cuando:* cada gesto llama a la operación del modelo y se deshace con Ctrl+Z (verificado con la sonda del modelo y a mano).
- [x] T13.2 Dibujar polilínea (corte nuevo en un PK pedido), fusionar polilíneas y fusión rápida con la regla propia declarada. *Hecho cuando:* funcionan sobre `Solera.TRA` y quedan descritas en `REGISTRO.md`.
- [x] T13.3 Medir y medir XY entre dos puntos con imán. *Hecho cuando:* la medida coincide con `ProfileMeasure`.

### T14. Comando y guardado (RF-15, RF-16)
- [x] T14.1 `ITTRAREVISAR` (pide `.TRA`, abre la ventana modal, guarda con `.BAK` y formato estándar, avisa si hay cambios sin guardar al cerrar). *Hecho cuando:* compila y la sonda lo recorre sin ventana.
- [x] T14.2 Opción «Abrir en el editor» de `ITTRALISTAR`. *Hecho cuando:* compila y la prueba de opciones pasa.

### T15. Integración 037b (RF-17)
- [x] T15.1 `ITAYUDA`, botón del panel, README, cuentas de `MenuTests` y vista previa.
- [x] T15.2 Sonda `ITPRUEBAREVISAR` (operaciones del modelo sobre `Solera.TRA` sin ventana, guardado y comparación) y ejecución en BricsCAD V25 más un recorrido manual de la ventana con computer-use. *Hecho cuando:* informe sin fallos y capturas guardadas en `Referencias\...\capturas\funciones\`.

### T16. Validación
- [x] T16.1 `VALIDACION_037.md` RF por RF con oráculo, prueba y resultado; reservas (ratón, ±100 si procede, celda variable, Designar fuera); estado «Hecha» en `ORDEN.md` y `specs/README.md`.
- [x] T16.2 `specs/037-esviados-y-editor/` en el repo (spec, plan, tareas marcadas, validación), con commit propio.
