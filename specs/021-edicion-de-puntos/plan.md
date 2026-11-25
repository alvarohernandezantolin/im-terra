# Plan — Spec 021: Edición y utilidades de puntos

**Estado del plan:** Aprobado (21/11/2026, por Samuel: «Aprobado, haz las tareas») · **Spec:** [`spec.md`](spec.md) (Aprobada 21/11/2026, con D-A a D-D; 19 RF) · **Sin código**: aquí solo el CÓMO.
**Fuentes:** `[APP]` observado en tcpMDT 25 (`Funciones_probadas.md` §25, `_pruebas\puntos021`); `[CÓDIGO]` leído en `im-terra`; `[REF]` manual de Puntos (§3 Modificar/Crear/Utilidades).

## 1. Qué se construye
- **Núcleo sin CAD** (`IMTerra.Core`, carpeta `PointEdit/`): selección común de puntos, operaciones puras sobre listas de `PointRecord` (cota, código, capa por código, renumerar, filtrar, mezclar, girar, trasladar, interpolar, rejilla, pendiente, comparar) y el **modelo de grupos** (con serialización a texto). Cada operación devuelve un **resultado** (cambios por punto + informe), no toca nada: así se prueba sin CAD contra los volcados de tcpMDT.
- **CAD** (`src/IMTerra`): `PointEditService` aplica los resultados al dibujo en **una transacción** (atributos, XData, posición, capa, borrado, alta), lee y escribe **nivel** (XData) y **grupos** (diccionario `ITCP_GRUPOS`); comandos `ITPUN…`; selección de puntos con ventana; opciones y vistas previas; botones.
- **Sin dependencias nuevas.** Formato compatible hacia atrás: el **nivel** va al final de la XData `INGEMISUR_TCP` del punto (hoy 6 valores; el nivel es el 7.º, `Int16`) y los **grupos** en un diccionario nuevo. `config.xml` gana una sección `PointEdit`.

## 2. Lo que ya existe y se reutiliza `[CÓDIGO]`
| Pieza | Uso |
|---|---|
| `Core/PointFile.cs` (`PointRecord{Name,X,Y,Z,Code}`), `Cad/PointService.cs` (`AllPointIds`, `Read`, `Insert`, `NextNumber`, `SetVisibility`, `IsPoint`) | Lectura y alta de puntos; `Read` ignora XData extra (lee `x.Length >= 6`), así que añadir el nivel no rompe versiones anteriores |
| `Cad/CadUtil.cs` (`SetXData`, `GetXData`, `EnsureLayer`, `CleanSymbolName`, `EraseOnLayer`, `Msg`, `F`) | XData, capas, mensajes |
| `Core/Codes/CodeMatcher`, `PointSelector` (010) | Comparación de códigos con `?`/`*`/comas y orden numérico de nombres: base de la selección |
| `Commands/SurfaceCommands.cs` (`Prompts.CurrentSurface`, `s.TryGetZ`) | Cota de la superficie activa (cota «de la superficie», rejilla, pendiente, comparar) |
| `Commands/PointCommands.cs` (`ITPUNIMP`) y `UI/ImportPointsForm.cs` | Operación «Mezclar» al importar |
| `Commands/ListingCommands.cs` (009) | Exportar el informe de comparación y mostrar el nivel en listados |
| `UI/Settings.cs`, `UI/OptionsForm.cs`, `UI/Previews*.cs` | Diálogos de opciones con vista previa (patrón de 009/010) |
| `Core/CommandTable.cs` (033) y `Plugin.cs` (`GeneralCommands.Commands`) | Botones de cinta y menú, `ITAYUDA` |
| `tests/CoreTests` (155 OK + 11 previos) con `Pruebas25` y `ITCP_PRUEBAS25` | Oráculos `_pruebas\puntos021` |

## 3. Módulos
| Módulo | Responsabilidad | RF |
|---|---|---|
| `Core/PointEdit/EditPoint.cs` | Punto editable: `PointRecord` + `Layer` + `Level` (0-4) + `Handle`/id opaco; resultado de operación: lista de cambios (`Set`, `Erase`, `Add`) e informe | RF-16 |
| `Core/PointEdit/PointFilterSpec.cs`, `PointSelection.cs` | Selección común: lista y rangos de números (los rangos se expanden a los puntos existentes), código (comodines y partes por coma), nivel, grupo, capa, rango de cotas, ventana (rectángulo y polígono), todos, invertir, última selección; recuento | RF-1 |
| `Core/PointEdit/ElevationOps.cs` | Cota absoluta, relativa y «de la superficie» (por un delegado `TryGetZ`); puntos sin Z | RF-2 |
| `Core/PointEdit/CodeOps.cs` | Añadir (primero/último, separador), quitar (parte exacta) y sustituir el código completo; capa por código (primer componente antes de coma o espacio) | RF-3, RF-4 |
| `Core/PointEdit/Levels.cs` | Enum de niveles con sus nombres de tcpMDT; valor por defecto | RF-5 |
| `Core/PointEdit/PointGroups.cs` | Grupos: nombre único, nombres de punto; crear/editar/borrar; expandir rangos; actualizar con renumeración y con borrado; (de)serialización a líneas de texto para el diccionario | RF-6 |
| `Core/PointEdit/Renumber.cs` | Renumerar: nuevo inicio, respetar saltos, incremento, ignorar alfanuméricos; comprueba choques con nombres fuera del rango y **no aplica** si los hay | RF-7 |
| `Core/PointEdit/PointFilter.cs` | Filtro por distancia mínima 2D/3D con **rejilla espacial** (celda = distancia); conserva el menor número; destino «borrar» o «mover a capa»; modo «comprobar»; informe «n puntos, m eliminados, k válidos» | RF-8, RF-19 |
| `Core/PointEdit/MergeOps.cs` | Mezclar: descarta por nombre existente y por coordenada existente (tolerancia de IM-Terra), con razón por punto | RF-9 |
| `Core/PointEdit/Transform.cs` | Girar (gon horario; Absoluto = ángulo; Relativo = ángulo − referencia; origen por coordenadas o punto) y trasladar (relativo; absoluto = destino − origen, con Z si no es solo planimétrico) | RF-10, RF-11 |
| `Core/PointEdit/Generate.cs` | Interpolar (número, distancia, incremento de distancia, cota, incremento de cota, coordenadas), rejilla (rectangular y triangular, zigzag, borde lejano fuera), en pendiente (plano inclinado por el punto de partida con la dirección de la primera coordenada; sin superficie) | RF-12, RF-13, RF-14 |
| `Core/PointEdit/SurfaceCompare.cs` | Diferencias punto − superficie (tabla de tcpMDT) y resumen propio (máximo, mínimo, media, fuera) | RF-15 |
| `UI/Settings.cs` (`PointEditOptions`) | Valores de último uso de cada operación (separador `,`, relativa, incremento, intervalos de rejilla, distancia de filtro…) en `AppSettings.PointEdit` | RF-18 |
| `UI/PreviewsPointEdit.cs` | Vista previa con los mismos algoritmos del núcleo sobre un mini levantamiento | RF-18 |
| `Cad/PointEditService.cs` | Lee los puntos seleccionados, aplica resultados en **una transacción** (`ITCP_PUNTO`: atributos `NUMERO`/`COTA`/`CODIGO`, XData, posición, capa), nivel en XData (7.º valor; `PointService.Read` lo ignora), grupos en `ITCP_GRUPOS` (Xrecord por grupo en el diccionario de objetos con nombre) | RF-5, RF-6, RF-16 |
| `Commands/PointEditCommands.cs` | `ITPUNCOTA`, `ITPUNCODIGO`, `ITPUNCAPA`, `ITPUNNIVEL`, `ITPUNGRUPO`, `ITPUNRENUM`, `ITPUNFILTRO`, `ITPUNGIRAR`, `ITPUNTRASL`, `ITPUNINTERP`, `ITPUNREJILLA`, `ITPUNPEND`, `ITPUNCOMP`; selección común (preselección, ventana, «todos», grupo) | RF-1, RF-17 |
| `Commands/PointCommands.cs` + `UI/ImportPointsForm.cs` | Casilla/lista de operación «Reemplazar / Mezclar» con informe de descartados | RF-9 |
| `Core/CommandTable.cs`, `Plugin.cs`, `README.md`, `docs/pruebas-bricscad.md` | Botones, ayuda, fila de README, método de prueba | RF-17 |

## 4. Decisiones (con alternativa descartada)
| # | Decisión | Alternativa descartada | Fuente / motivo |
|---|---|---|---|
| D-1 | **Operaciones puras en el núcleo** que devuelven cambios; el CAD solo los aplica | Editar directamente las entidades en cada comando | NFR «una sola fuente»; se prueban contra volcados sin CAD |
| D-2 | **Nivel = 7.º valor de la XData `INGEMISUR_TCP`** (`Int16`; ausente = 0) | Atributo nuevo en el bloque | Spec D-A; no cambia los bloques ya dibujados; `Read` ignora el sobrante |
| D-3 | **Grupos en el diccionario `ITCP_GRUPOS`** (un `Xrecord` por grupo: nombre y nombres de punto como cadenas) | Marcar cada punto | Spec D-B; igual que tcpMDT (`MDT5_DIC` → `Grupo MDT v5`, §25.1) |
| D-4 | **Un comando = una transacción y un grupo de deshacer** (`StartTransaction` único; en BricsCAD se comprueba que `UNDO` lo revierte de una vez) | Varias transacciones por lotes | Spec RF-16/D-D |
| D-5 | **Conservar el menor número** al filtrar; búsqueda por **rejilla espacial** con celda = distancia mínima | Comparar todos con todos; conservar el primero creado | `[APP]` §25.2; O(n) en la práctica |
| D-6 | **Renumerar no aplica si el resultado repite un nombre fuera del rango**, avisando | Aplicar y dejar duplicados | Spec D-C; tcpMDT no se probó en ese caso |
| D-7 | **Mezclar informa los dos motivos** (nombre existente, coordenada existente) | Descartar el nombre en silencio como tcpMDT | Spec D-C |
| D-8 | **Giro en gradianes y sentido horario** (nuevo = origen + R(−θ)·(p − origen)), traslado planimétrico por defecto | Ángulo antihorario en grados | `[APP]` §25.7 |
| D-9 | **Rejilla: el borde lejano no entra** y la numeración va por filas (zigzag opcional) | Incluir ambos bordes | `[APP]` §25.9 |
| D-10 | **«En pendiente» observada en T0.1 (§25.11): plano inclinado por el punto de partida, pendiente con signo a lo largo de la dirección de la primera coordenada, sin superficie. «Comparar con superficie» observada en T0.2 (§25.12): tabla Núm., X, Y, Z, Cota Sup., Z − CS** | Implementarla a ciegas | Spec hueco 1 |
| D-11 | **Solo `ITCP_PUNTO`**: los demás objetos se ignoran con un aviso | Editar también `PUNTO MDT V5` | Spec fuera de alcance, V-04 |
| D-12 | **Un diálogo por operación con vista previa** donde cambia la geometría (giro, traslado, rejilla, interpolar, filtro) y mensajes de la línea de comandos para el resto | Todo por línea de comandos | AGENTS.md; patrón de 009/010 |
| D-13 | **Lista de números admite comas y rangos** (más permisivo que tcpMDT, que solo expandió rangos) | Copiar la limitación | Spec hueco 4 |

## 5. Fases (se detallan en `tasks.md`)
**F0 Mediciones y oráculos** (observar «en pendiente» y comparar con superficie en tcpMDT con una superficie simple; casos sin observar de §25.10 que sean baratos —cota absoluta, sustituir código, filtro «Cambiar capa»—; sonda de `ITCP_GRUPOS`, XData con 7 valores y `UNDO` en BricsCAD) → **F1 Núcleo: selección, cotas, códigos, capa, nivel, grupos** → **F2 Núcleo: renumerar, filtrar, mezclar, girar, trasladar** → **F3 Núcleo: interpolar, rejilla, pendiente y comparar** → **F4 Opciones y vista previa** → **F5 CAD: `PointEditService` y comandos** → **F6 Cinta, menú, ayuda y documentación** → **F7 Prueba en BricsCAD con los mismos ficheros que en tcpMDT, validación y PR** (en `desarrollo_samuel`, sin subir).

## 6. Estrategia de pruebas
| Prueba | Cómo | RF |
|---|---|---|
| Selección | Tabla de casos: números con comas y rangos expandidos (`5-35` → 5, 15, 25, 35), código con comodines y comas, nivel, grupo, capa, cotas, invertir; vacío | RF-1 |
| Cotas y códigos | **Oráculos** `p2`, `p3`, `p4`, `p6`: Z+2,5; `PT` al último con coma sobre `""`, `ALB`, `ALB I`, `LEL,CAS`; quitar `PT` restituye; capa por código | RF-2 a RF-4 |
| Nivel y grupos | Nivel 3 (`p5`); grupo `G1` = `5-35` (`p15`); renumerar actualiza el grupo; borrar punto lo quita; (de)serialización | RF-5, RF-6 |
| Renumerar | **Oráculos** `p7` (respetar saltos) y `p8` (correlativo, incremento 10); choque con nombres fuera del rango | RF-7 |
| Filtrar | **Oráculo** `p1`: 101 → 97, eliminados 99, 96, 94, 92; cadena A–B–C; puntos idénticos; 3D; 50.000 puntos (tiempo) | RF-8, RF-19 |
| Mezclar | **Oráculo** `p13` con `mezcla_prueba.pun`: solo 7000; 7001 por coordenada; 5 y 15 por nombre | RF-9 |
| Girar y trasladar | **Oráculos** `p9` (90 gon en (250, 250)) y `p10` (relativo (10, −5)), tolerancia 10⁻³; ángulo 0/400/negativo | RF-10, RF-11 |
| Crear | **Oráculos** `p11` (Número = 3) y `p12` (rejilla 10 × 10 de (0,0) a (30,20)); otros métodos de interpolación con casos aritméticos; triangular y zigzag | RF-12, RF-13 |
| Pendiente y comparar | Superficies sintéticas (plano inclinado, ondulación) con resultado conocido y, tras T0, los volcados de tcpMDT | RF-14, RF-15 |
| Configuración | `PointEditOptions` en `config.xml` con y sin la sección | RF-18 |
| En BricsCAD V25 (puente + pantalla) | Cada comando con `Demo1.pun` importado con `ITPUNIMP`: **volcado de IM-Terra frente a `p1…p15` de tcpMDT**; `UNDO` de una vez; XData con 7 valores y puntos antiguos con 6; grupos tras guardar/reabrir | RF-1 a RF-17 |
| Regresión | `CoreTests` (155 OK + 11 previos + nuevas), BricsCAD 0/0 en etapas completa y mínima, `CommandTable` con los botones nuevos, `ITPUNIMP` sin la opción igual que antes | NFR |
| AutoCAD | No compilable aquí: servicio con la API compartida; lo comprobará Álvaro | NFR |

## 7. Cobertura de RF
| RF | Parte del plan | Fase |
|---|---|---|
| RF-1 selección | `PointSelection`, `PointEditCommands` | F1, F5 |
| RF-2 cotas | `ElevationOps` | F1, F5 |
| RF-3, RF-4 códigos y capa | `CodeOps` | F1, F5 |
| RF-5 nivel | `Levels`, `PointEditService` | F1, F5 |
| RF-6 grupos | `PointGroups`, `PointEditService` (`ITCP_GRUPOS`) | F1, F5 |
| RF-7 renumerar | `Renumber` | F2, F5 |
| RF-8 filtrar | `PointFilter` | F2, F5 |
| RF-9 mezclar | `MergeOps`, `ITPUNIMP` | F2, F5 |
| RF-10, RF-11 girar y trasladar | `Transform` | F2, F5 |
| RF-12, RF-13 interpolar y rejilla | `Generate` | F3, F5 |
| RF-14 pendiente | `Generate` (T0.1 hecha) | F0, F3, F5 |
| RF-15 comparar | `SurfaceCompare` (T0.2 hecha) | F0, F3, F5 |
| RF-16 transacción y deshacer | `PointEditService` | F5, F7 |
| RF-17 comandos, cinta, ayuda | `PointEditCommands`, `CommandTable`, `Plugin.cs`, README | F5, F6 |
| RF-18 opciones y vista previa | `PointEditOptions`, `PreviewsPointEdit` | F4 |
| RF-19 rendimiento | `PointFilter` (rejilla espacial), una transacción | F2, F5, F7 |

## 8. Riesgos
| # | Riesgo | Mitigación |
|---|---|---|
| R-1 | «En pendiente» y «comparar» sin observar | T0 las mide con una superficie sencilla; si no, diseño propio documentado y marcado en la validación |
| R-2 | Añadir un 7.º valor a la XData rompe lectores antiguos o `PointService.Read` en BricsCAD/AutoCAD | `Read` ya acepta `>= 6`; prueba de lectura con puntos de 6 y de 7 valores en T0 y F7 |
| R-3 | Diccionario `ITCP_GRUPOS`/`Xrecord` distinto en BricsCAD | Sonda en T0; `Platform/` solo si hace falta |
| R-4 | `UNDO` de BricsCAD no agrupa la operación | Se comprueba en T0 con la DLL real; ajustar marca de deshacer si hiciera falta |
| R-5 | Filtrar con 50.000 puntos lento | Rejilla espacial; prueba de tiempo en F2 y F7 |
| R-6 | Cambiar capa/atributos de muchos puntos tarda | Una transacción y sin refresco por entidad |
| R-7 | Renumerar rompe grupos o referencias | Los grupos se actualizan en la misma transacción; prueba |
| R-8 | tcpMDT y IM-Terra difieren en tolerancias (coordenada repetida, distancia) | Tolerancias documentadas en la validación |
| R-9 | AutoCAD no compilable aquí | API compartida; lo comprueba Álvaro; aviso en el PR |
| R-10 | Choques con la 022 (mallas), la 012 (T5 `CommandTable`) o la 024 (transformaciones) | Piezas aisladas; la 024 podrá reutilizar `Transform` |

## 9. Dependencias y cambios de formato
- **Dependencias nuevas:** ninguna. **Formatos de proyecto:** XData del punto con un valor más (compatible hacia atrás) y diccionario nuevo `ITCP_GRUPOS`. **`config.xml`:** sección nueva `PointEdit`.
- **Repo (Álvaro):** `src/IMTerra.Core/PointEdit/` (nuevo), `src/IMTerra/Cad/PointEditService.cs`, `Commands/PointEditCommands.cs`, `UI/PreviewsPointEdit.cs`, `UI/Settings.cs`, `UI/ImportPointsForm.cs`, `Commands/PointCommands.cs`, `Core/CommandTable.cs`, `Plugin.cs`, `README.md`, `docs/`, `tests/CoreTests` y `Platform/` solo si la sonda lo exige.
- **Fuera del repo:** oráculos y capturas en `Referencias\Analisis_tcp_MDT` (`Funciones_probadas.md` §25, `_pruebas\puntos021`).
