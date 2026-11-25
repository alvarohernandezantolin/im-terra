# Validación 037 — Transversales esviados (`.TRE`) y editor de perfiles por P.K. (25/11/2026)

**Veredicto: cumplida con reservas.** La parte de **esviados (037a)** reproduce los `.TRE` de tcpMDT 25 vértice a vértice (±1,5 mm), lee y escribe el `.TRE` y el `.TED` idénticos byte a byte, lista y dibuja un `.TRE` como el programa y está integrada (comando, cuadro con vista previa, panel, ayuda, README). La parte del **editor (037b)** tiene un modelo de edición sin CAD completamente probado (200 operaciones aleatorias deshechas y rehechas sin diferencias), un guardado idéntico al del editor de tcpMDT y una ventana recorrida a mano en BricsCAD V25; **la edición con el ratón (fusionar, dibujar, imanes) no tiene oráculo** y se declara como reserva (D-5). AutoCAD sin compilar ni probar.

## Pruebas
- `CoreTests`: 381 correctas y solo los 5 fallos conocidos (ejemplos de MDT 7.5 que faltan). 24 pruebas nuevas en `CrossSkewTests.cs`, `ProfileEditorTests.cs` y `ProfileViewTests.cs` (16 de esviados y 8 del editor; las de oráculos usan `_pruebas\transversales_037`).
- Compilación: BricsCAD V25 **Completa y Mínima** sin errores; el núcleo compila en net46 y net8. AutoCAD sin compilar ni probar (no hay DLL en este equipo).
- Sonda `ITPRUEBAESV` en BricsCAD V25: **11 de 11** (`esv_probe_V25.txt`). Sonda `ITPRUEBAREVISAR`: **17 de 17** (`revisar_probe_V25.txt`).
- Recorrido manual de la ventana del editor con control de pantalla (`revisar_ventana_V25.jpg`).

## RF por RF

### 037a — Esviados
| RF | Prueba / evidencia | Resultado |
|---|---|---|
| RF-1 `.TRE` ida y vuelta | `TreRoundTrip`: `esv_a_cortar.TRE` y `esv_b_repetir.TRE` idénticos byte a byte; `n` incoherente, vértice antes de la cabecera, cabecera no numérica, fichero sin vértices, esviaje no finito | **Cumplido** |
| RF-2 `.TED` y expansión | `TedRoundTripExpand`: `pks_b.TED` idéntico byte a byte; PK de los oráculos A y B; sin deriva de redondeo (0 a 1 cada 0,1 = 11 cortes) | **Cumplido** |
| RF-3 generar esviados | `SkewOracleA` y `SkewOracleB`: cortes de esviaje +20, −30, 0, 60 y 100 gon a ±1,5 mm; Cortar y Repetir; `SkewGeometry` (cada vértice sobre la recta esviada y con la cota de la superficie); `SkewParallel` (100 gon, 28 vértices); rendimiento: 500 cortes en 7 ms | **Cumplido** |
| RF-4 esviaje 0 = normal | `SkewZeroIsNormal`: igual que `Profile` y que el corte de `Solera.TRA` | **Cumplido** |
| RF-5 validación | `SkewValidation`: «ERROR: Pks incorrectos», «Intervalo incorrecto», «Esviaje incorrecto», «Existen pks con esviaje duplicado», «No ha introducido cortes a procesar». *Reserva:* solo el primer mensaje se vio en la aplicación; los otros salen de `transver.msg` (el prefijo «ERROR: » se aplica a todos por coherencia) | **Cumplido con reserva** |
| RF-6 listado | `SkewListing`: tabla P.K./Esviaje (seis filas del oráculo A, texto y CSV), como la ventana «Listado de Transversales con Esviaje» | **Cumplido** |
| RF-7 dibujo | `SkewDrawMatch`: el dibujo del `.TRE` coincide con `dib_esv_a` entero (972 entidades) y, en `dib_esv_b`, con los textos, el eje, el terreno y `Zt=` incluido el rótulo `Esv=`. *Reservas:* el segundo volcado salió con la guitarra alterada por el cuadro de Elementos re-guardado, así que no se compara su guitarra; **los decimales de `Esv=` son los de `Zt=`** (3 por defecto, 1 en el volcado), no «una cifra» como decía la spec; la celda «variable» del manual no se observó | **Cumplido con reservas** |
| RF-8 `ITTRAESVIADOS` | Sonda: obtener por la tabla y por un `.TED` (resultado idéntico), comparación con el `.TRE` de tcpMDT, validación, `.BAK`, fichero existente sin sobrescribir; cuadro con vista previa (PNG) y tabla de grupos (`SkewGroupsForm`). *Reserva:* la tabla de grupos y el cuadro del comando **no se recorrieron a mano** | **Cumplido con reserva** |
| RF-9 Designar | Retirado por la decisión D-4 (fase posterior) | — |
| RF-10 listar y dibujar `.TRE` | `CrossFilesByExtension` y la sonda (listar con 6 filas; dibujar con 6 rótulos `Esv=`) | **Cumplido** |
| RF-11 panel, ayuda, README, sonda | Botón «Obtener esviados» (panel de 27 botones), `ITAYUDA`, README, `MenuTests` con las cuentas nuevas y `ITPRUEBAESV` | **Cumplido** |

### 037b — Editor
| RF | Prueba / evidencia | Resultado |
|---|---|---|
| RF-12 modelo de edición | `EditModelOps`, `EditModelRules`, `EditModelUndo`: navegación, mover (con límite entre vecinos a 1 mm), cota y código, insertar, eliminar uno, rango, ventana y selección, dibujar (con vértice de eje interpolado), fusionar con o sin sustitución del rango, eliminar el PK, deshacer y rehacer; 200 operaciones aleatorias mantienen el documento válido y deshacerlas todas devuelve el original (`undone == done`) y rehacerlas el estado final | **Cumplido** |
| RF-13 ventana | Recorrido manual en BricsCAD V25: lista de PK, navegación, tabla editable con «+» y papelera, visor con rejilla, marcas, factor vertical, zoom y cortes vecinos (2 + 2 vistos en rojo, amarillo, azul y magenta), ajustes; el visor dibuja 10 000 vértices en 14 ms (RNF-2) | **Cumplido** |
| RF-14 ratón | Mano: arrastrar un vértice (queda entre sus vecinos), deshacer, eliminar un vértice, insertar sobre la línea, medir (distancia y pendiente), dibujar una polilínea (pide el PK y crea el corte). Con pruebas de modelo, imán y medidas (`ProfileSnapMeasure`). *Sin recorrer a mano:* Rango, Ventana, Fusionar, Fusión rápida, Medir (XY), Zoom ventana, imán de puntos medios. **Sin oráculo de tcpMDT** | **Cumplido con reserva (D-5)** |
| RF-15 guardar | `EditorSaveOracle`: sin editar, byte a byte; con una edición, numéricamente igual a `editor_a.TRA` y un solo vértice distinto; `.BAK`; deshacer y guardar devuelve el original. Se guarda con el formato estándar (D-3), no con los 6 decimales del editor de tcpMDT | **Cumplido** |
| RF-16 ajustes y «Visualizar» | Sección `RevisorPerfiles` de `config.xml` (ida y vuelta y lectura de un fichero sin la sección, en la sonda), cuadro de ajustes con vista previa recorrido a mano; `ITTRALISTAR` con la opción «Abrir en el editor» (adaptación del botón «Visualizar…», que no existe en la tabla de IM-Terra) | **Cumplido** |
| RF-17 panel, ayuda, README, sonda | Botón «Revisar transversales» (panel de 28 botones, 167 en total), `ITAYUDA`, README, `ITPRUEBAREVISAR` | **Cumplido** |

## Criterios de finalización
1. **Oráculos de ficheros:** cumplido (`esv_a_cortar`, `esv_b_repetir`, `pks_b.TED`, listado, `dib_esv_a`, `editor_a.TRA`).
2. **Propiedades:** esviaje 0 = normal, el corte pasa por el eje con su cota, deshacer devuelve el documento, guardar sin editar no cambia nada y nunca hay dos cotas a la misma distancia: cumplido. La simetría +e/−e en terreno plano se sustituyó por la comprobación geométrica de cada vértice sobre la recta esviada (más fuerte).
3. **Sin oráculo:** previsualización de tres cortes (colores del manual), medidas, fusión, arrastre con imán: casos construidos y recorrido manual parcial.
4. **BricsCAD V25:** sondas `ITPRUEBAESV` y `ITPRUEBAREVISAR` correctas, ventana recorrida a mano, compila Completa y Mínima. AutoCAD sin probar.

## Hallazgos que cambian lo observado antes
- **Tolerancia de fusión de vértices: 1 mm** (antes 0,6 mm): tcpMDT fundió dos vértices a 0,82 mm en un corte de esviaje 100; la Solera completa de la 034a pasa de 192 a **193** de 194 perfiles idénticos.
- **Dibujo esviado de tcpMDT = camino propio con constantes distintas** del normal (guitarra a 44,637, `Zt=` en (eje − 8,4627; borde − 28,363), PK a 26,863, `Esv=` 3 por debajo): §48.2 y `plan_037.md`.
- **Signo del esviaje** (duda 1): la recta es la normal izquierda girada en sentido **horario**; con esviaje positivo el extremo izquierdo se adelanta hacia el PK creciente.
- **Esviaje ±100** (duda 2): se reproduce.
- **Longitud sobre la recta esviada** (duda 3): confirmado con Repetir a ±30,000.
- El comando `Dibujar Perfiles` de tcpMDT acepta un `.TRE` suelto (sin `.SEG`).

## Reservas
1. **Ratón** (D-5): fusionar, dibujar polilínea e imanes no tienen oráculo de tcpMDT (reglas propias descritas en el plan y en el README); parte de los gestos no se recorrió a mano.
2. **Tabla de grupos y cuadro de `ITTRAESVIADOS`** sin recorrer a mano (compilan y su lógica está probada).
3. **«Solo PKs comunes»** del editor no tiene efecto con un solo fichero.
4. **Actualización de un dibujo desde su `.TRE`**: el vínculo guarda la ruta, pero las operaciones que releen el fichero (buscar, convertir dibujados) lo leen como `.TRA`; fuera de alcance.
5. **Dibujo esviado:** la dimensión variable de la celda y la guitarra de un dibujo con otros ajustes no están comprobadas.
6. **Designar <**, perfiles esviados con segmento (`.SEG`) y cubicación por perfiles de `.TRE`: fuera de alcance (D-4 y spec).
7. **AutoCAD** sin compilar ni probar; V26 sin probar.
8. El editor es una ventana **modal** (D-6), a diferencia de la aplicación externa de tcpMDT.
