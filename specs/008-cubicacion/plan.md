# Plan — Spec 008: cubicación entre superficies (desmonte y terraplén)

**Estado del plan:** Borrador (20/11/2026; pendiente de la aprobación expresa de Samuel) · **Spec:** [`spec.md`](spec.md) (Aprobada 20/11/2026; 22 RF y 6 dudas abiertas) · **Sin código**: aquí solo el CÓMO.
**Fuentes** (no están en Git): `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` §11 y §19 (§19.1 mallas, §19.2 superficies, §19.4 dibujo y zonas, §19.5 opciones medidas), `05_Mapa_hacia_IM-Terra\Vacios_y_decisiones_abiertas.md` (V-03) y los programas de reconstrucción de `experimentos\`. Citas: `[APP]` = observado con tcpMDT 25; `[EJEMPLO]` = `C:\MDT25_Ejemplos\Ejemplo03`; `[CÓDIGO]` = API existente de `IMTerra.Core` leída para este plan.

## 1. Qué se construye (alcance técnico)
- **Núcleo** (`IMTerra.Core`, sin CAD, `net46` y `net8.0`, sin dependencias nuevas): motor de cubicación por **mallas** (el de tcpMDT) y por **triangulación exacta**, opciones, informe/CSV, capas de volúmenes y zonas. Una carpeta `Volume/` con todos los tipos en el espacio de nombres `IMTerra.Core` (la prueba de arquitectura lo exige).
- **CAD** (`src/IMTerra`, fuentes compartidas AutoCAD/BricsCAD): un comando, su diálogo de opciones con vista previa, el dibujo del mapa y el informe. `src/IMTerra.BricsCad` no se toca: regenera las copias desde las fuentes compartidas.
- **Qué cambia en configuración:** un nuevo bloque de opciones en `config.xml` (`Volume`), con valores por defecto cuando falta (los `config.xml` existentes siguen leyéndose). Ningún formato de fichero nuevo salvo el **CSV** y el **informe de texto** que escribe el comando.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `ISurface` (`Bounds`, `TryGetZ`, `MinZ/MaxZ`) | Entrada común de cualquier superficie (RF-2); `SurfaceIO.Load(path)` carga `.SUP`, LandXML, `.MDE`, GeoTIFF, ASC |
| `GridDem` (`Cols/Rows`, `X0/Y0`, `Dx/Dy`, `float[] Data` por filas de norte a sur, `Get(c,r)`, `CellX/CellY`) | Nodos de las mallas sin remuestrear (RF-3, RF-4); **los valores son los nodos y `X0,Y0` es la esquina superior izquierda de la celda 0, así que el nodo `(c,r)` está en `CellX(c), CellY(r)`** |
| `Tin` (`X/Y/Z`, `T` con 3 índices por triángulo, antihorarios, índice espacial **privado**) | Muestreo (`TryGetZ`) y triangulación exacta (RF-7) |
| `SpotPlanner.PointInPolygon` (par-impar) | Contorno con islas (RF-10) |
| `Bounds2`, `XYZ` | Zona común y puntos |
| `SurfaceManager.Get/Set` (superficie actual del dibujo), `SurfaceService` (dibuja caras 3D con `Face`), `OptionsForm.Edit`, `Prompts`, `CadUtil.Add`, `AppSettings` | Comando, opciones y dibujo (RF-17, RF-18) |
| Convenciones de `CoreTests`: métodos `Test…`, `Run("…", Método)` en `Program.cs`, `ITCP_EJEMPLOS25`/`ITCP_SIN_EJEMPLOS25` como en las pruebas del vial | Pruebas (§5) |

## 3. Módulos (archivos nuevos, `src/IMTerra.Core/Volume/`, espacio de nombres `IMTerra.Core`)
| Módulo | Responsabilidad | RF |
|---|---|---|
| `VolumeOptions` | Parámetros (método, celda, diferencia mínima, factores, iniciales, contorno, filtro de cotas, espesor de tierra vegetal, capas, zonas); validación | 4-6, 9-14, 22 |
| `VolumeResult` (+ `VolumeLayerResult`, `VolumeZone`) | Los siete valores, volúmenes por capa, zonas, parámetros usados, aviso de cancelación | 1, 13, 14, 15 |
| `VolumeCell` | Una celda evaluada: centro, cotas medias, Δ, clase y volumen (para CSV y mapa) | 16, 17 |
| `VolumeEngine` | Cálculo por mallas: obtención de nodos (directos o muestreados), reglas de celda, opciones, progreso/cancelación y *visitor* de celdas | 1-6, 9-13, 19-22 |
| `TinVolume` | Triangulación exacta: recorte de triángulos por pares y integral de la parte positiva y negativa de la diferencia | 7, 8 |
| `VolumeZones` | Zonas conexas, identificadores, contornos de zona, descarte de pequeñas | 14 |
| `VolumeReport` | Informe de texto y CSV de resultados y de detalle celda a celda | 15, 16 |
| `VolumeTests*.cs` en `tests/CoreTests` | Ver §5 | todos |
| `src/IMTerra/Commands/VolumeCommands.cs`, `Cad/VolumeService.cs`, `UI/VolumeOptions` (en `Settings.cs`) y su vista previa (`PreviewsMore.cs`), `Plugin.cs` (ayuda), `RibbonBuilder.cs`, `README.md`, `ITAYUDA` | Comando, dibujo, diálogo, cinta y documentación | 17-19 |

### Forma del modelo (sin código)
- `VolumeEngine.Compute(a, b, options, progress, visitor)`: `a`, `b` son `ISurface`; `progress` devuelve «continuar» o «cancelar» con un valor 0-1; `visitor` (opcional) recibe cada celda evaluada, para no guardar millones de celdas en memoria. Devuelve `VolumeResult`.
- **No se almacena la malla completa:** se recorre por filas guardando dos filas de nodos (cota 1 y cota 2). La memoria es proporcional a una fila, no al área.
- `VolumeOptions` usa clases simples (sin `ValueTuple`); el contorno es una lista de anillos (listas de `XYZ`) con regla par-impar (las islas se restan solas).
- Errores: `VolumeException` (mensaje en castellano, sin datos parciales); lo que no impide calcular son avisos dentro del resultado.

## 4. Decisiones de diseño (con alternativa descartada y fuente)
| # | Decisión | Alternativa descartada | Fuente / motivo |
|---|---|---|---|
| D-1 | **Método de mallas = el de tcpMDT**: celda de 4 nodos contiguos, evaluada solo si los 4 nodos son válidos en las dos superficies, cota de la celda = media de sus 4 nodos, `|Δ| < mínima` → «sin volumen», volumen `|Δ|·dx·dy`, `Diferencia = Desmonte − Terraplén`. | Nodo a nodo: no coincide (1 163,080 / 15 878,058 frente a 1 162,234 / 15 874,731). | [APP] §19.1; oráculo exacto |
| D-2 | **Dos mallas con la misma cuadrícula (`X0,Y0,Dx,Dy`) usan sus nodos directamente** (`GridDem.Get`), sin pasar por `TryGetZ`. Si el tamaño de celda es igual y el desfase entre cuadrículas es un múltiplo entero de la celda, se intersectan por índices; en cualquier otro caso se **pide el tamaño de celda** y se muestrea (RF-4). | Muestrear siempre: la interpolación bilineal de `GridDem.TryGetZ` extrapola media celda de borde y cambiaría las celdas del contorno. | [CÓDIGO] `GridDem.TryGetZ`; [APP] §19.1 |
| D-3 | **Muestreo para superficies que no son mallas**: nodos cada `celda` m anclados a múltiplos enteros de la celda (origen = `floor(mín/celda)·celda` de la esquina mínima de la zona común) y cota de cada nodo con `TryGetZ`. Con 1 m coincide con el ancla observada. Una celda con algún nodo sin cota se descarta. | Anclar a la esquina mínima de la intersección: desmonte 1 162,485 en vez de 1 161,985. | [APP] §19.2 (**confirmada con 0,5 y 2 m en T0.1**: múltiplos de la celda) |
| D-4 | **Los nodos de una `GridDem` muestreada solo son válidos dentro de su rejilla de nodos** (entre el primer y el último centro de celda), no en la media celda de borde que `TryGetZ` acepta por extrapolación. | Aceptar `TryGetZ` tal cual: añadiría celdas de borde que tcpMDT no evalúa. | [CÓDIGO]; coherente con [APP] §19.1 (4 nodos con dato) |
| D-5 | **Triangulación exacta por recorte de triángulos**: cada triángulo de A se recorta (Sutherland-Hodgman, polígono convexo) con los de B que lo solapan —usando un índice en rejilla propio del módulo, porque el de `Tin` es privado— y en cada pieza la diferencia es lineal: se integra analíticamente la parte positiva y la negativa partiendo la pieza por la recta Δ = 0. Se aplican los factores como en mallas. | Muestrear más fino: no es exacto ni reproducible entre celdas; modificar `Tin` para exponer su índice: toca código ajeno a la spec. | RF-7; [CÓDIGO] `Tin` |
| D-6 | **Contorno**: anillos con regla par-impar; una celda cuenta solo si **sus cuatro nodos** están dentro del contorno (un nodo dentro de un número impar de anillos está dentro; las islas se restan solas). Reproduce las **seis cifras** de tcpMDT con el contorno de prueba: desmonte 519,312, terraplén 11 657,001 y áreas 430,750 / 3 407,250 / 6 057,250. | Nodo de una esquina o centro de la celda: dan el mismo volumen pero 399 celdas «sin volumen» de más en el borde (área 6 157,000). | [APP] §19.5, medido en T2.3 (corrige la regla del «nodo inferior derecho» anotada antes, que estaba en un marco de coordenadas desplazado medio paso) |
| D-7 | **Filtro de cotas**: una celda se evalúa solo si las cotas de sus 4 nodos en la primera superficie están en `[mín, máx]` (límites incluidos). | Filtrar por la cota media de la celda: no coincide. | [APP] §19.5; **confirmado en T0.3**: solo la primera superficie y límites incluidos con la cota del nodo (float) comparada en double |
| D-8 | **Tierra vegetal**: `Δ = z1 − espesor − z2` con la misma regla de contorno; `Vol. tierra vegetal = espesor × área evaluada` (celdas válidas dentro del contorno, incluidas las «sin volumen»). | Restar el espesor al volumen ya calculado: no coincide. | [APP] §19.5 (400,607 y 2 968,575) |
| D-9 | **Factores e iniciales**: `final = bruto × factor + inicial`, áreas sin cambio; `Diferencia = Desmonte final − Terraplén final`. | Aplicar el factor celda a celda: equivalente salvo redondeos; se evita. | [APP] §19.5 (E1) |
| D-10 | **Diferencia mínima estricta** (`|Δ| < mín` es «sin volumen»). La igualdad exacta es rara con `float` y no se ha medido; se documenta (T0.3 intenta medirla). | `≤`: sin evidencia. | [APP] §19.1; duda abierta de la spec |
| D-11 | **Acumulación en `double`** (sumas por fila y luego total) para reproducir la precisión de los oráculos (±0,003 por el `float` de las mallas). | `decimal`/Kahan: innecesario para 0,01 m³ en 500 000 celdas. | [APP] §19.1 |
| D-12 | **Progreso y cancelación mediante una función de devolución (`Func<double,bool>`)**, sin hilos propios: el núcleo no conoce el CAD; el comando la implementa con la barra de progreso y la tecla Esc (se prueba en BricsCAD). Cancelar devuelve error, no un resultado parcial. | Hilo de fondo con `CancellationToken`: el CAD no admite tocar su base de datos desde otros hilos y complica la prueba. | RF-19 |
| D-13 | **Límite de tamaño (RF-22)**: se rechaza si la malla tiene menos de 1 celda o más de **200 millones de celdas** (a ≈ 20 ns por celda son unos 4 s de cálculo; el límite protege el tiempo, no la memoria, que es una fila). El mensaje indica la celda mínima que cabe. | Sin límite: un tamaño de celda mal escrito colgaría el CAD. | Criterio propio; **PROVISIONAL**, a confirmar con Samuel |
| D-14 | **Informe de texto y CSV**: informe en UTF-8 con marca de orden de bytes; CSV con separador `;`, punto decimal invariante y UTF-8 con BOM (se abre bien en Excel en castellano). Cabecera con parámetros y superficies; en el detalle una fila por celda con volumen o, si se pide, todas. | Cultura del sistema: resultados distintos según el equipo (viola el RNF de reproducibilidad). | RF-15, RF-16 |
| D-15 | **Mapa** (como tcpMDT, medido en T0.4): una `3DFACE` por celda con volumen, con los vértices **en los nodos** (suroeste, noroeste, noreste, sureste) y la **cota del nodo en la segunda superficie**; capas `VOLUMEN_DES`/`VOLUMEN_TER` configurables; color ACI por entidad según **5 clases iguales de `|Δ|` entre 0 y el máximo de su tipo**, con la paleta por defecto 254, 254, 161, 173, 5 (desmonte) y 41, 42, 42, 44, 34 (terraplén); **leyenda** con marco, título «Diferencia de Cotas», encabezados, cuadrados de color y rangos «mín - máx» con dos decimales; opciones de dibujar celdas sin volumen y limpiar capa; aviso si hay más de 300 000 caras. | `PolyFaceMesh` en vez de caras sueltas: no es lo que dibuja tcpMDT. | [APP] §19.8 |
| D-16 | **Zonas** (medido en T0.6): regiones conexas de celdas con volumen (**4 vecinas**; 4 y 8 no se distinguen con el ejemplo), con «Separar» por tipo; orden por área decreciente e identificador `prefijo + n`; «Ignorar zonas pequeñas» por **área en m²** (descartar las menores); cada zona dibuja su contorno (`LWPOLYLINE`), líneas de referencia y 5 `TEXT` (id, blanco, «Volumen», filas Desmonte/Terraplén[/Neto]). **Capas de volúmenes** (T0.5, **no observable** en tcpMDT: solo salen por el listado externo): se implementan con el reparto más natural, **`Separación` = profundidad acumulada** desde la primera superficie (capa k = franja entre la profundidad de la capa anterior y la suya; lo que pase de la última va a una fila «Resto»), marcado **«no verificado con tcpMDT»** y a confirmar con Samuel. | Espesor por capa (sin ordenar): la lista de tcpMDT se ordena sola, lo contradice. | [APP] §19.9 |
| D-17 | **Nombre del comando: `ITVOLUMEN`** (propuesto; encaja con `ITSUPINFO`, `ITPERLON`; sin alias). Entrada de superficies: para cada una, «Actual» (la del dibujo, también la creada con `ITSUPCREAR`) o «Fichero». | Un comando por método: duplica el diálogo. | RF-2, RF-18; **PROVISIONAL**, a confirmar con Samuel |
| D-18 | **Opciones en `AppSettings`** como clase `VolumeOptions` con los atributos de `SettingsAttributes` y vista previa por parámetro (esquema de dos perfiles con desmonte/terraplén y el parámetro resaltado); lo elegido se recuerda. | Pedir cada parámetro por línea de comandos: contra la convención del proyecto. | AGENTS.md (diálogos con vista previa) |
| D-19 | **Pruebas con datos externos** por `ITCP_EJEMPLOS25` y las mallas `Ejemplo03\Resultados\topograficoInicial.MDE` / `topograficoFinal.MDE` y los `.SUP` (no se suben a Git); las pruebas **analíticas** se hacen con mallas y TIN sintéticos en memoria, siempre. | Copiar ejemplos al repo: prohibido. | AGENTS.md; mismo patrón que el vial |
| D-20 | **La triangulación exacta no admite contorno ni filtro de cotas** (necesitarían recorte de piezas con polígonos y por cota), **no aplica la diferencia mínima** (la integral es exacta) y no llama al visitante de celdas; sí admite factores e iniciales. Con otras superficies o con esas opciones da un error que propone el método de mallas. | Recortar con el contorno: complejidad no pedida en esta entrega; ampliable después. | RF-7, RF-8; **PROVISIONAL**, a confirmar con Samuel |
| D-21 | **Celdas parciales del borde entre dos TIN** (opción `UsePartialBorderCells`, activa por defecto como en tcpMDT): una celda con 1 a 3 nodos válidos cuenta con su **área recortada a la zona común** (recorte exacto de la celda con los triángulos de las dos superficies) y con la **media de los nodos válidos**; las celdas sin ningún nodo válido no cuentan. No se aplica con mallas, contorno ni filtro de cotas. | Solo celdas completas: el área sin volumen se queda 1,7 % corta con los `.SUP` de `Ejemplo03`; submuestreo por celda: error de azar y más lento. | [APP] §19.6 (T0.2): reproduce los volúmenes a menos de 0,005 % y las áreas de desmonte y terraplén a menos de 1 m² |

## 5. Estrategia de pruebas (`tests/CoreTests/Volume*Tests.cs`, métodos `TestVolume*`)
| Prueba (`Run("Cubicación: …")`) | Oráculo | RF |
|---|---|---|
| Analíticas con mallas sintéticas: prisma, cuña y plano inclinado sobre plano; celdas sin dato; igualdad de superficies | Volumen calculado a mano; error < 0,1 % | 1, 3, 6 |
| Mallas de `Ejemplo03` con los parámetros por defecto | Desmonte 1 162,234 y terraplén 15 874,731 (±0,01); áreas 742,750 / 5 018,250 / 57 151,250 exactas | 1, 3, 4 |
| `.SUP` de `Ejemplo03`, celda 1 m | Desmonte 1 161,985 y área 774,000 exactos; terraplén 15 876,455 con error < 0,1 % | 2, 5 |
| Mallas con celdas o desfases distintos | Se pide celda; muestreo coherente con el cálculo directo | 4 |
| Factores e iniciales; filtro de cotas; contorno con isla; tierra vegetal | Cifras de §19.5 de `Funciones_probadas.md` (criterio 3 de la spec) | 9-12 |
| Triangulación exacta con TIN sintéticos (prisma, cuña, cruce de planos) y comparación con mallas finas | Error < 0,1 % y convergencia al reducir la celda | 7, 8 |
| Errores: sin zona común, misma superficie, celda ≤ 0 o excesiva, cancelación | Mensajes y sin resultado parcial | 19-22 |
| Informe y CSV: contenido, cultura invariante, número de filas = celdas con volumen | Reconstrucción desde `VolumeResult` | 15, 16 |
| Zonas y capas (tras T0.5/T0.6) | 2 zonas del ejemplo; reparto medido | 13, 14 |
| Rendimiento: mallas de 804 × 640 nodos | < 10 s | RNF |
| Arquitectura (existente) | Sin referencias de CAD; tipos en `IMTerra.Core` | RNF |
| **Paridad net8.0**: arnés externo (como el del vial) con las mismas pruebas | Mismos resultados que net46 | RNF |
| **BricsCAD V25 (sin llave: solo `ITVOLUMEN`)**: `Ejemplo03`, celda 0,5 m | Informe con los siete valores; **2 971** caras de desmonte y **20 073** de terraplén; capas y colores | 5, 17, 18 |
| AutoCAD (lo prueba Álvaro) | Mismo comando | 18 |

## 6. Cobertura de RF
| RF | Módulo(s) | Tarea(s) del plan |
|---|---|---|
| RF-1, RF-3, RF-6 | `VolumeEngine` | F1 |
| RF-2 | `SurfaceIO` (existente) y comando | F1, F6 |
| RF-4, RF-5 | `VolumeEngine` (nodos directos/muestreados) | F1 |
| RF-7, RF-8 | `TinVolume` | F3 |
| RF-9, RF-11, RF-12 | `VolumeEngine`, `VolumeOptions` | F2 |
| RF-10 | `VolumeEngine` (contorno) | F2 |
| RF-13, RF-14 | `VolumeZones`, `VolumeEngine` | F5 (tras F0b) |
| RF-15, RF-16 | `VolumeReport` | F4 |
| RF-17 | `VolumeService` (mapa) | F6 |
| RF-18, RF-19 | `VolumeCommands`, `VolumeOptions` (UI) | F6 |
| RF-20, RF-21, RF-22 | `VolumeOptions` (validación), `VolumeEngine` | F1 |

## 7. Orden de trabajo (fases; se detallan en `tasks.md`)
- **F0b — Mediciones que faltan en tcpMDT (BricsCAD V25, solo en `Analisis_tcp_MDT`)**: T0.1 ancla de la cuadrícula con celdas de 0,5 y 2 m; T0.2 celdas del borde de la superficie con `.SUP` (el borde del contorno ya está resuelto en T2.3); T0.3 filtro de cotas con la segunda superficie y diferencia exactamente igual a la mínima; T0.4 cotas, colores y leyenda del mapa; T0.5 reparto entre capas de volúmenes; T0.6 opciones de zonas. Cada una cierra una duda de la spec o la deja como límite documentado. **No bloquea F1-F4**, solo F5 y partes de F6.
- **F1** núcleo de mallas sin opciones → **F2** opciones → **F3** triangulación exacta → **F4** informe y CSV → **F5** capas y zonas → **F6** comando, diálogo, mapa, cinta, README y ayuda → **F7** BricsCAD V25, paridad net8.0, `VALIDACION.md` y PR (rama `merge/…`, merge commit).
- Cada subtarea: pruebas primero, commit en `main` propia, parar o seguir según la regla de «encadenar sin preguntar».

## 8. Riesgos
| # | Riesgo | Mitigación |
|---|---|---|
| R-1 | El borde de la superficie con `.SUP` (≈ 6 m³ y 971 m² «sin volumen» de diferencia) no se reproduce | El error está acotado (0,04 %); T0.2 lo estudia; si no se resuelve queda como tolerancia documentada en la validación |
| R-2 | `ProgressMeter`, `Face` o el diálogo difieren en BricsCAD | Se prueba en V25 en F7; las diferencias van a `Platform/`, nunca a las fuentes compartidas |
| R-3 | `src/IMTerra` no compila en este equipo (sin DLL de AutoCAD) | Se compila la parte compartida con el proyecto de BricsCAD (`-p:BricsDir`, `BricsTarget=net48`); lo no verificable se declara en la validación |
| R-4 | El recorte de triángulos acumula errores con triangulaciones degeneradas o con coordenadas UTM grandes | Trabajar con coordenadas relativas a la esquina de la zona común; descartar piezas de área < 1e-9; pruebas con UTM reales |
| R-5 | Mallas muy grandes (rendimiento y límite D-13) | Recorrido por filas sin almacenar la malla; límite con mensaje |
| R-6 | Opciones sin medir (capas, zonas) mal interpretadas | F5 solo empieza con T0.5/T0.6 hechas; si tcpMDT no se deja medir, se pregunta a Samuel |

## 9. Dependencias y cambios de formato
- **Dependencias nuevas:** ninguna.
- **Formato de configuración:** se añade el bloque `Volume` a `config.xml` (opcional; ausencia = valores por defecto).
- **Ficheros nuevos que escribe IM-Terra:** informe de texto y CSV de cubicación (descritos en `docs/`; en el repo solo la descripción del formato, ningún dato de tcpMDT).
- **Documentación en el repo:** fila en el README, texto en `ITAYUDA` y, si hace falta, `docs/cubicacion.md` con el método (en palabras propias, sin copiar documentación de Aplitop).

## 10. Preguntas para Samuel en la aprobación del plan
1. **D-13**: ¿Te vale el límite de 200 millones de celdas?
2. **D-17**: ¿`ITVOLUMEN` como nombre del comando?
3. **F0b**: ¿Hago las mediciones T0.1-T0.6 antes de F5 (recomendado) o dejamos capas y zonas para una segunda entrega?
