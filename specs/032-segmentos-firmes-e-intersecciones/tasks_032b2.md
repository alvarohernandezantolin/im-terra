# Tareas internas 032b2 — Mediciones de Firmes y dibujo de las capas de firme

**Spec:** `spec_032b2.md` (Aprobada 26/11/2026) · **Plan:** `plan_032b2.md` (Aprobado 26/11/2026) · Una subtarea = un commit en `desarrollo_samuel`, en castellano: `Tn.m (RF-…): …`. Tests primero. Oráculos en `Referencias\Analisis_tcp_MDT\_pruebas\firmes_032b` (variable `ITCP_PRUEBAS25`; se saltan si faltan). Cada tarea compila BricsCAD Completa y Mínima y pasa `CoreTests` (solo los 5 fallos conocidos).

### T0. Oráculos
- [x] T0.1 Cargadores en `CoreTests` de `med_firmes_ej10.txt` (filas de tramo y acumulado, totales) y de las líneas de `CAPASFIRME` por perfil de `dib_capas_ej10.csv` (con el eje y la cota del terreno del perfil) y prueba de sus recuentos (116 PK, 24 líneas, 10 634,136, 6718,818). *Hecho cuando:* verde.

### T1. Tabla de mediciones (RF-1 a RF-4)
- [x] T1.1 Pruebas rojas `MedicionesOracle`, `MedicionesProperties` y `MedicionesBands` con esqueleto de `PavementMediciones`.
- [x] T1.2 `PavementMediciones`: ancho de calzada y de arcén por lado, bandas, superficies y volumen de firme por tramo, acumulados y totales; último PK sin fila y último tramo con superficies vacías. *Hecho cuando:* las tres pruebas en verde.

### T2. Listado (RF-5)
- [x] T2.1 Prueba roja `MedicionesListing` (dos filas por tramo, TOTALES, texto y CSV con el formato exportado por tcpMDT).
- [x] T2.2 `PavementMedicionesListing` (`ListingTable`, texto y CSV). *Hecho cuando:* verde.

### T3. Medición del segmento (RF-1, RNF-2)
- [x] T3.1 Prueba roja con el segmento de Ejemplo10 (eje + rasante + sección con capas): 116 PK, calzada a 1 mm y totales frente a `med_firmes_ej10.txt`; 10 000 PK ≤ 5 s.
- [x] T3.2 `PavementSegment.Mediciones`. *Hecho cuando:* verde.

### T4. Líneas de capa en el dibujo (RF-6)
- [x] T4.1 Prueba roja `CrossDrawLayers`: con la función de líneas, el plan del dibujo tiene las 24 líneas en `CAPASFIRME` a 1 cm referidas al eje y al terreno de cada perfil; sin la función, salida idéntica a la 034b.
- [x] T4.2 `PavementSegment.LayerLinesAt` y la entrada opcional `LayerLines` de `CrossDrawOptions`/`CrossDrawer`. *Hecho cuando:* `CrossDrawLayers` y las pruebas de la 034b en verde.

### T5. Comando `ITFIRMEMEDICIONES` (RF-7)
- [x] T5.1 Opciones y cuadro (segmento, PK inicial y final, intervalo, singulares, salida) y vista previa de la tabla. *Hecho cuando:* compila.
- [x] T5.2 `ITFIRMEMEDICIONES`: lee el segmento, calcula y escribe en pantalla, texto o CSV. *Hecho cuando:* compila.

### T6. Opción en `ITTRADIBUJAR` (RF-6)
- [x] T6.1 Opciones «Segmento (.ITSEG)» y «Dibujar capas de firme» y su vista previa; el comando carga el segmento y pasa la función de líneas; mensajes claros sin segmento o sin capas. *Hecho cuando:* compila.

### T7. Integración (RF-8)
- [x] T7.1 `ITAYUDA`, botón del panel Segmentos, fila del README y cuentas de `MenuTests`.
- [x] T7.2 Ampliar la sonda `ITPRUEBAFIRME` (listado de Ejemplo10 frente al oráculo, dibujo con 24 líneas en `CAPASFIRME`, vistas previas) y ejecutarla en BricsCAD V25. *Hecho cuando:* informe sin fallos y copia en esta carpeta.

### T8. Validación
- [x] T8.1 `VALIDACION_032b2.md` RF por RF con oráculo, prueba y resultado; reservas (volumen de firme, bandas y arcenes, LBI, capas con pendiente, `RASDEF`/`FIRMESALVA`); estado en `ORDEN.md` y `specs/README.md`.
- [x] T8.2 `specs/032-segmentos-firmes-e-intersecciones/` actualizada (spec 032b2, plan, tareas, validación), con commit propio.
