# Tareas internas 032b1 — Capas de firme, catálogo, factores y medición de capas

**Spec:** `spec_032b.md` (Aprobada) · **Plan:** `plan_032b1.md` (Aprobado 25/11/2026) · Una subtarea = un commit en `desarrollo_samuel`, en castellano: `Tn.m (RF-…): …`. Tests primero. Oráculos en `Referencias\Analisis_tcp_MDT\_pruebas\firmes_032b` (variable `ITCP_PRUEBAS25`) y ficheros de MDT en `Config\es\Secciones` (se saltan si faltan). Cada tarea compila BricsCAD Completa y Mínima y pasa `CoreTests` (solo los 5 fallos conocidos).

### T0. Oráculos, catálogo y materiales (RF-3)
- [x] T0.1 Cargadores de prueba en `CoreTests` (`.fir` → filas PK/capa/superficie/volumen/volumen con factor; `dib_capas_ej10.csv` → líneas de `CAPASFIRME`; ruta de MDT) y prueba que comprueba 116 PK × 3 capas y el total 6387,7. *Hecho cuando:* verde.
- [x] T0.2 Pruebas rojas `PavementCatalog` (`firmes.cat`: 62 líneas, `T00-E3-0033` = MB 0,20 + GC 0,22 + SC 0,25, filas con una sola capa, normativa) y `mdt.mtr` (16 materiales, factores, abreviaturas) con esqueleto de `CatFile` y `MtrFile`.
- [x] T0.3 `MtrFile` y `CatFile` (lectura tolerante, errores con línea) y `PavementFiles.Resolve` (ruta configurable). *Hecho cuando:* `PavementCatalog` en verde.

### T1. Modelo de capas y `.ITSEC` (RF-1, RF-2)
- [x] T1.1 Pruebas rojas `PavementLayersFile` (ida y vuelta con y sin capas; un `.ITSEC` antiguo idéntico byte a byte; líneas de capas mal formadas) y `PavementValidation` (suma > espesor con el mensaje del manual, espesor ≤ 0, vector no permitido).
- [x] T1.2 `PlatformVector.Layers`, `PavementLayer` y `PavementCheck.Validate`; `TypicalSection.Validate` las usa. *Hecho cuando:* `PavementValidation` en verde y las pruebas de la 007 intactas.
- [x] T1.3 Bloque opcional `capas_izquierda=` y `capas_derecha=` en `SectionFile` (lectura y escritura). *Hecho cuando:* `PavementLayersFile` en verde y los `.ITSEC` existentes no cambian.

### T2. Geometría de las capas (RF-4)
- [x] T2.1 Prueba roja `PavementGeometryOracle`: plataforma de `firme` (ancho 20,9719, firme 0,67, talud 1,5, capas 0,20/0,22/0,25) → las líneas de `dib_capas_ej10.csv` (x y cota) a 1 mm, y `PavementSlopedCase` con bombeo y peralte.
- [x] T2.2 `SectionSolver.Platform` (plataforma sin terreno ni taludes; `Solve` la reutiliza) y comprobar con la sección de Solera que la cabeza del firme es la rasante del eje (riesgo 2). *Hecho cuando:* las pruebas de la 007 intactas.
- [x] T2.3 `PavementGeometry.Layers/Lines`: líneas superior e inferior de cada capa y polígono. *Hecho cuando:* `PavementGeometryOracle` en verde.

### T3. Superficies (RF-5)
- [x] T3.1 Prueba roja `PavementAreaOracle` (4,254 / 4,818 / 5,652 a 1 mm; suma = firme completo; talud 0 = rectángulo).
- [x] T3.2 Área de los polígonos (`PavementMeasure.Areas`). *Hecho cuando:* verde.

### T4. Volúmenes y listado (RF-6, RF-7)
- [x] T4.1 Pruebas rojas `PavementVolumeOracle` (116 PK del `.fir`: Gravacemento y Suelocemento a 1 mm, último PK a 0, Mezcla B. documentada, factores del oráculo), áreas medias y prismatoide (casos construidos) y `PavementListing`.
- [x] T4.2 `PavementMeasure.Volumes` (superficie × distancia al siguiente, áreas medias, prismatoide, factor de esponjamiento, totales por capa y material, rango, intervalo y filtro de vectores) y la lista de P.K. del segmento (intervalo más singulares). Medida de RNF-2 (10 000 PK ≤ 5 s). *Hecho cuando:* `PavementVolumeOracle` en verde.
- [x] T4.3 `PavementListing` (por P.K. y por material, totales, «Volumen Total», CSV y texto). *Hecho cuando:* `PavementListing` en verde.

### T5. Catálogo aplicado (RF-3)
- [x] T5.1 Prueba roja y `CatFile.Apply(code, library, vector)` (capas con nombre, material y espesor; abreviatura desconocida → aviso; suma > espesor del firme → aviso). *Hecho cuando:* `T00-E3-0033` sobre un vector de carril da las tres capas del oráculo.

### T6. Comando `ITFIRMECAPAS` (RF-9)
- [x] T6.1 `PavementLayersForm`: tabla de capas por vector, «Aplicar sección del catálogo», materiales y factores, comprobación en línea y prueba de su lógica sin ventana.
- [x] T6.2 `PavementSettings` (rutas del catálogo y de los materiales; sección `Firmes` de `config.xml`) y vista previa. *Hecho cuando:* compila en ambas etapas.
- [x] T6.3 `ITFIRMECAPAS`: abre un `.ITSEC`, edita las capas, valida y guarda con `.BAK`. *Hecho cuando:* compila y la sonda lo recorre.

### T7. Comando `ITFIRMEMEDIR` (RF-9)
- [x] T7.1 Opciones del cuadro (segmento, P.K. inicial y final, intervalo, vectores, regla de volumen, listado por P.K. o por material, salida) y vista previa de la medida. *Hecho cuando:* compila.
- [x] T7.2 ... Hecho cuando:* compila y la sonda lo recorre.

### T8. Integración (RF-11)
- [x] T8.1 `ITAYUDA`, botones del panel, fila del README y cuentas de `MenuTests`.
- [x] T8.2 Sonda `ITPRUEBAFIRME` (medición del firme de Ejemplo10 frente al `.fir`, catálogo, `.ITSEC` con capas, los dos cuadros) y ejecución en BricsCAD V25 con recorrido manual de los cuadros. *Hecho cuando:* informe sin fallos y copia en esta carpeta.

### T9. Validación
- [x] T9.1 `VALIDACION_032b1.md` RF por RF con oráculo, prueba y resultado; reservas (Mezcla B., capas con pendiente, factores, ficheros de MDT); estado «Hecha» en `ORDEN.md` y `specs/README.md`.
- [x] T9.2 `specs/032-segmentos-firmes-e-intersecciones/` actualizada en el repo (spec 032b, plan y tareas marcadas, validación), con commit propio.
