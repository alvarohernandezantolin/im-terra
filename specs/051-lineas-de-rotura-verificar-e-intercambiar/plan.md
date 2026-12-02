# Plan 051 — Líneas de Rotura: verificar e intercambiar `.ROT`

**Estado:** Aprobado y ejecutado (02/12/2026, «Sí, apruebo»; P-1, P-2 y P-3 como se recomendaban) · Spec: `spec_051.md` (aprobada el 01/12/2026 con D-1 a D-7) · Partida: `desarrollo_samuel` en `f75f113` (subida al fork; `upstream/main` sin comprobar de nuevo).

## Comprobado antes de planificar
- **Reutilizable tal cual:** `PointSequence.ByName` e `Interval` (listas e intervalos del TCP, con prefijo y repetidos), `ThreePointArc.Flatten` (arcos a tramos rectos), `BreaklineService` (`ReadPoints`, `Read` con `allowLocked`, `PolylinesOnLayers`, `AddLine`, `EnsureBreakLayer`), `CadUtil.EnsureLayer` y `EraseOnLayer`, `LayerListEditor` (varias capas) y `Prompts.ZoomTo`.
- **Para los segmentos sin incluir:** `TriMesh` guarda `X`, `Y`, `Z` por vértice y `FindEdge(a, b, …)` dice si dos vértices forman arista de la malla; sirve `SurfaceMeshCache.Get(tin)` como en `ITSUPGUARDAR`.
- **Menú hoy:** *Verificar Líneas* está «en parte» (`~ITSUPCREAR`) y *Siguiente Error*, *Borrar Errores*, *Margen de Localización*, *Importar* y *Exportar* están pendientes; *Calcular Talud* sigue pendiente. Tras la 051: **270 hechas, 59 en parte y 266 pendientes** (hoy 264, 60 y 271; `MenuTests.cs:187`).
- **Cinta:** el panel «Líneas de rotura» tiene 11 botones; con seis más pasa a 17.
- `ITSUPCREAR` ya pinta `SUP-ERROR-CRUCES` a la cota del cruce: no se toca (RNF-3); la verificación nueva pinta a cota 0 como tcpMDT y, al limpiar, borra esa capa entera.

## Módulos
### Núcleo (`IMTerra.Core\Breaklines\`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `RotModel.cs` | `RotLayer` (nombre, color, tipo), `RotLine` (capa, color, vértices X Y Z, *bulges*, cerrada, 2D o 3D) y `RotFile` (capas y líneas, avisos) | 12-20 |
| `RotPointMatch.cs` | Vértice → punto por X e Y (≤ tolerancia) con índice en rejilla; puntos que caen **dentro** de un tramo, en orden; el primero si hay nombres repetidos | 13, 14 |
| `RotTcp.cs` | **Escritor** (capas alfabéticas, sin vacías, `, C`, `:ARC` con continuación, línea en blanco, CRLF, omitidas con su capa) y **lector** (cabecera de tres elementos, lista, intervalo, `C` al final y `C` suelta, `:ARC`, número inexistente con su línea, tabuladores, `c` minúscula, BOM) | 13, 14, 16-18 |
| `RotAscii.cs` | **Escritor** (`capa color tipo 0 0`, vértices `X Y [Z] ` a seis decimales, cerrada repitiendo el primero, *bulge* en el primer vértice del tramo) y **lector** (Z → 3D, `X Y` → 2D, cuarto valor, cierre por repetición, color 256) | 15, 16, 19 |
| `RotVerify.cs` | Opciones y resultado; vértices sueltos, puntos en línea, cruces, cotas distintas y segmentos sin incluir, con **rejilla espacial**; mensajes de tcpMDT | 1-8 |
| `RotMarks.cs` | `RotMark` (clase, centro, radio); nombres de las cinco capas de errores; el marcador que toca (última creada, repite mientras exista); el encuadre (centro, altura = 2 × margen) | 9-11 |

### CAD (`IMTerra`)
- `Cad\RotService.cs`: leer las líneas de las capas (`BreaklineService.Read`, vértices reales y *bulges*), pintar y limpiar marcas (capas amarillas, se crean), pedir la siguiente marca, crear los puntos del modo *Crear puntos* (`BreaklineService.AddPoints`, código `ERROR`), leer y escribir ficheros, dibujar lo importado (3D con `AddLine`; 2D con `Polyline` y *bulges*; capa con color y tipo), borrar capas con confirmación, `ZoomCenter(centro, altura)` junto a `Prompts.ZoomTo`.
- `Commands\RotCommands.cs`: `ITROTVERIFICAR`, `ITROTSIGUIENTE`, `ITROTMARGEN`, `ITROTBORRARERR`, `ITROTEXPORTAR` e `ITROTIMPORTAR`, cada una con su `Run…` para la sonda.
- `UI\RotSettings.cs` y `UI\PreviewsRot.cs`: cuadros con vista previa (verificar; exportar; importar). Opciones nuevas **opcionales** en `AppSettings.LineasRotura` (`config.xml`): margen (20), últimas opciones de verificar, exportar e importar y última carpeta.
- `Cad\RotProbe.cs`: `ITPRUEBA051`.
- `CommandTable.cs` (seis botones en el panel «Líneas de rotura»), `MdtMenuData.cs` (las seis entradas), `Plugin.cs` (`ITAYUDA`), `README.md` y `MenuTests.cs` (270/59/266).

## Decisiones técnicas
| Id | Decisión | Alternativa descartada y motivo |
|---|---|---|
| T-1 | Toda la lógica de formatos y de comprobación va en el núcleo y recibe **listas simples** (líneas, puntos, malla), sin tocar el dibujo | Leer el CAD dentro de cada comprobación: no se probaría sin CAD |
| T-2 | Coincidencia vértice–punto **por X e Y** a 0,001 m (la cota no cuenta), con rejilla de celda igual a la tolerancia × 100 | Comparar todos con todos: no cumple RNF-4 |
| T-3 | Cruces y puntos en línea con **rejilla de segmentos** (cada tramo en las celdas que toca); un cruce se da una vez por pareja de tramos | Barrido completo O(n²): 20 000 tramos tardarían minutos |
| T-4 | Un segmento «sin incluir» se identifica por la **pareja de vértices de la malla** (por X e Y); si algún extremo no es vértice de la malla, también cuenta. Una pareja = una marca | Contar por polilínea: repetiría círculos como tcpMDT |
| T-5 | La marca es un `Circle`; su **clase se deduce de la capa** (no se guarda nada más). *Siguiente Error* elige la de mayor *handle* (la última creada) dentro de la clase pedida | Datos extendidos en cada círculo: más escritura y los círculos de tcpMDT no los llevan |
| T-6 | Crear puntos (D-6 lo deja como opción, no por defecto): solo para vértices sueltos, con `BreaklineService.AddPoints`, nivel por defecto y cota del vértice | Crear puntos para todas las clases: tcpMDT no lo hace |
| T-7 | Ficheros: se leen como UTF-8 con BOM, UTF-8 sin BOM o ANSI (Windows-1252), por este orden; se escriben en ANSI con CRLF como tcpMDT. El oráculo solo tiene ASCII, así que **la codificación con tildes no queda comparada** | Escribir en UTF-8: tcpMDT podría no leerlo |
| T-8 | Cada orden que toca el dibujo va en **una transacción** (un solo `U`); la lectura y escritura de ficheros va fuera, antes o después | Escribir el fichero dentro de la transacción: un fallo deja el dibujo a medias |
| T-9 | Importar: capa nueva con color y tipo de la cabecera (`EnsureBreakLayer`); la polilínea lleva el color explícito de la cabecera salvo el 256 (*PorCapa*) | Dejar *PorCapa* siempre: tcpMDT pone color explícito |
| T-10 | *Siguiente Error*: el encuadre conserva la **relación de aspecto** de la vista y pone la altura en 2 × margen, centrado en el círculo (`Ed.SetCurrentView`, sin pasar por `ZOOM`) | `ZOOM` con ventana: no controla la altura exacta |
| T-11 | Arcos en 3D al importar: `ThreePointArc.Flatten` con flecha 0,05 m (la de la 050) | Rechazar el arco: se perdería el dato |

## Dudas, con mi recomendación
- **P-1 — Arcos al verificar.** Una polilínea 2D con tramos curvos se revisa por su **cuerda** (los cruces y los puntos en línea usan la recta entre vértices) y se avisa. *No observado en tcpMDT* (sus líneas de rotura son 3D). **Recomiendo** la cuerda. Alternativa: dividir el arco antes, con el riesgo de marcar «vértices» que no existen.
- **P-2 — Qué borra *Borrar capas* al importar.** **Recomiendo** borrar solo **polilíneas y líneas** de esas capas (no textos, bloques ni puntos que haya en la misma capa), con confirmación que dice cuántas y de qué capas. Alternativa: todo lo que haya en la capa.
- **P-3 — Distancia vértice–punto.** tcpMDT la toma de su configuración y no la enseña en el cuadro. **Recomiendo** un campo propio *Distancia máxima vértice-punto* (0,001) en el cuadro de verificar y en el de exportar. Alternativa: fija a 0,001.

## Riesgos
1. **D-2 (*Comprobar cotas*) no tiene oráculo:** tcpMDT no marcó nada. Se prueba con casos fabricados y se declara que no se compara con tcpMDT.
2. **Puntos en línea:** tcpMDT dio 1 y luego 0 tras crear puntos en los extremos; por la definición de la spec se seguirá dando 1 (el punto 65 sigue sobre el tramo). Diferencia declarada, no un fallo.
3. **Arcos al importar con la configuración en 2D** y **nombres con prefijo** sin observar en tcpMDT: se prueban con casos propios.
4. **AutoCAD** sin compilar ni probar en este equipo.
5. **Codificación con tildes** de los ficheros escritos sin comparar (T-7).
6. En capas bloqueadas, *Borrar capas* y *Limpiar* **saltan** lo bloqueado y lo dicen.

## Pruebas
`tests\CoreTests\Rot051Tests.cs`, escritas antes que el código. Los ficheros salen de `Referencias\Analisis_tcp_MDT\_pruebas\roturas_051\` (copias en la prueba, sin tocar los originales); la superficie, de `base050.SUP` como en la 050.

| Prueba | Oráculo | Criterio |
|---|---|---|
| Exportar TCP (conjunto por capa; omitida `ROT-MIXTA` con aviso; punto insertado en un tramo) | `w8` → `exp_tcp.ROT` | 1 |
| Exportar ASCII (vértices a 10⁻⁶; arco; cerrada; Z siempre en 3D) | `exp_ascii.txt` | 2 |
| Importar TCP (seis líneas, `IMP-I` cerrada por `C` suelta, arco, número inexistente con su línea, tabuladores y `c`) | `imp3.ROT` → `w10`, más casos propios | 3 |
| Importar ASCII (11 polilíneas: 3D, 2D, arco, cerradas, color 256) | `exp_ascii.txt` → `w11` | 4 |
| Ida y vuelta (exportar y volver a importar da las mismas líneas) | propio | 1-4 |
| Verificar: seis vértices sueltos, punto en línea 65, dos cruces en planta, cotas distintas, **cinco** segmentos de `w7` (centro y radio ≤ 1 mm; se fija con `w7` si el radio es en planta o en 3D) | `w1`, `w7` | 5 |
| Marcas: capa de cada clase, la última creada primero, repite, encuadre de altura 2 × margen | `§67` | 6 |
| 20 000 tramos en menos de 5 s | propio | RNF-4 |
| Menú y cinta (270 / 59 / 266; seis botones más) | recuentos de arriba | RF-21 |

**En el CAD:** `ITPRUEBA051` con BricsCAD cerrado (copia de `config.xml` antes y restaurada después; propiedades de lo importado, un solo `U`, capas de errores, cuadros y vistas previas) y una pasada en pantalla de las seis órdenes. **Antes de abrir BricsCAD o tomar el control, aviso y espero** (la licencia de red de MDT entra por Escritorio remoto de Chrome). tcpMDT ya no hace falta.

## Tareas previstas
T0 `tasks_051.md` · T1 modelo y escritor/lector TCP · T2 emparejar vértices con puntos y exportar TCP · T3 ASCII (lector y escritor) · T4 verificar: sueltos, puntos en línea, cotas y cruces con rejilla · T5 segmentos sin incluir, marcas y encuadre · T6 servicios CAD (leer, marcar, siguiente, importar, borrar capas) · T7 órdenes, cuadros y opciones · T8 menú, cinta, ayuda, README y `MenuTests` · T9 sonda, pantalla, validación, copia a `im-terra\specs\051-…\` y cierre. De T1 a T5 es solo núcleo, sin CAD.
