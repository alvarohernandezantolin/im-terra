# Tareas internas 032c — Unidades de obra: asignación, informe, consumos y emisiones, presupuesto y BC3

**Spec:** `spec_032c.md` (Aprobada 26/11/2026) · **Plan:** `plan_032c.md` (Aprobado 26/11/2026) · Una subtarea = un commit en `desarrollo_samuel`, en castellano: `Tn.m (RF-…): …`. Tests primero. Bases reales de MDT en `Config\es\BIM` (variable `ITCP_MDT_BIM` o la instalación por defecto; se saltan si faltan). Cada tarea compila BricsCAD Completa y Mínima y pasa `CoreTests` (solo los 5 fallos conocidos).

### T0. Datos de prueba
- [x] T0.1 Ayudas en `CoreTests` (`WorkUnitTests.cs`): ruta de las bases de MDT, BC3 y ACV sintéticos pequeños (capítulos anidados, precios, `~T`, registros desconocidos) y prueba de que existen.

### T1. Lector BC3 (RF-1)
- [x] T1.1 Pruebas rojas `Bc3Small` (conceptos, capítulos anidados, capítulo de cada unidad, múltiples precios, registros desconocidos, errores con línea) y `Bc3Real` (las dos bases de MDT: `202.0020`, recuentos, 3,5 MB ≤ 3 s) con esqueleto de `Bc3File`.
- [x] T1.2 `Bc3File`/`PriceBase` (lectura tolerante, jerarquía `~D`, búsqueda por código y texto). *Hecho cuando:* las dos pruebas en verde.

### T2. Lector ACV (RF-2)
- [x] T2.1 Pruebas rojas `AcvSmall` y `AcvReal` (`acv.csv`: seis factores de `202.0020` y `211.0000`, filas vacías, errores) y `AcvFile`. *Hecho cuando:* en verde.

### T3. Modelo de asignación (RF-3)
- [x] T3.1 Pruebas rojas `WorkUnitText` (ida y vuelta, complementarias, separadores, factores no válidos, medición desconocida).
- [x] T3.2 `WorkUnitUse`, `WorkUnitAssignment`, `WorkUnitMeasure` y su texto con validación. *Hecho cuando:* en verde.

### T4. `.ITSEC` con asignaciones (RF-4)
- [x] T4.1 Pruebas rojas `WorkUnitSectionFile` (ida y vuelta con y sin asignaciones; un `.ITSEC` antiguo idéntico byte a byte; líneas mal formadas).
- [x] T4.2 `PavementLayer.Assignment` y líneas `uo_izquierda=` / `uo_derecha=` en `SectionFile`. *Hecho cuando:* en verde y las pruebas de la 032b intactas.

### T5. Mediciones geométricas (RF-5, RF-6)
- [x] T5.1 Pruebas rojas `WorkUnitMeasures`: volumen, superficies superior e inferior y longitud de las capas de Ejemplo10 igual que `PavementMeasure`/`PavementMediciones`; longitud de polilíneas y 1 por bloque.
- [x] T5.2 `WorkUnitMeasures`. *Hecho cuando:* en verde.

### T6. Informes y consumos (RF-7, RF-8, RNF-3)
- [x] T6.1 Pruebas rojas `WorkUnitReport` (Total = medición × densidad × dotación; principal y complementarias; consumos = Total × factor; sin ACV no hay fila; capítulo y descripción de la base) y medida de 10 000 filas ≤ 2 s.
- [x] T6.2 `WorkUnitReport`. *Hecho cuando:* en verde.

### T7. Presupuesto y BC3 (RF-9)
- [x] T7.1 Pruebas rojas del presupuesto (precio × medición, subtotales por capítulo, total general) y `WorkUnitBc3Writer` (el BC3 escrito se relee con capítulos, conceptos, precios y total).
- [x] T7.2 Presupuesto y `Bc3Writer`. *Hecho cuando:* en verde.

### T8. Listados (RF-7 a RF-9)
- [x] T8.1 Pruebas rojas `WorkUnitListings` (cabeceras del manual, texto, CSV y tabla de listado) y `WorkUnitListings`. *Hecho cuando:* en verde.

### T9. Datos extendidos y `ITUOASIGNAR` (RF-5, RF-10)
- [x] T9.1 `WorkUnitService` (lectura y escritura de `IMTERRA_UO`, entidades con asignación y su longitud) y ajustes `UnidadesObra` (rutas de las bases).
- [x] T9.2 `WorkUnitForm` (buscador de la base, medición, densidad, dotación, complementarias), `PreviewsWorkUnit` y `ITUOASIGNAR` (asignar y quitar). *Hecho cuando:* compila en ambas etapas.

### T10. Comandos de informes (RF-10)
- [x] T10.1 Opciones, cuadro y vista previa de `ITUOINFORME`, `ITUOCONSUMOS` e `ITUOPRESUPUESTO` (segmento con rango e intervalo, entidades del dibujo, salida en pantalla, texto o CSV, y «Exportar a BC3»).
- [x] T10.2 Los tres comandos. *Hecho cuando:* compilan.

### T11. Botón en `ITFIRMECAPAS` (RF-11)
- [x] T11.1 Columna y botón «Unidades de obra…» por capa en `PavementLayersForm`/`PavementLayersModel` y prueba de su lógica sin ventana. *Hecho cuando:* compila y la prueba en verde.

### T12. Integración (RF-12)
- [x] T12.1 `ITAYUDA`, botones del panel, fila del README y cuentas de `MenuTests`.
- [x] T12.2 Sonda `ITPRUEBAUO` (asignación a una entidad real, informes y BC3 con la base de MDT, vistas previas) y ejecución en BricsCAD V25 con recorrido manual de los cuadros. *Hecho cuando:* informe sin fallos y copia en esta carpeta.

### T13. Validación
- [x] T13.1 `VALIDACION_032c.md` RF por RF con prueba y resultado; reservas (sin oráculo de tcpMDT, BC3 solo releído por el lector propio, mediciones de capas propias, movimientos de tierras y taludes fuera); estado en `ORDEN.md` y `specs/README.md`.
- [x] T13.2 `specs/032-segmentos-firmes-e-intersecciones/` actualizada (spec 032c, plan, tareas, validación), con commit propio.
