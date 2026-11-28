# Validación — Spec 042: Comparar superficies en perfiles (`ITCOMPARAR`) y superficies del trabajo

**Fecha:** 28/11/2026 · **Spec:** [`spec_042.md`](spec_042.md) (Aprobada 28/11/2026) · **Plan:** [`plan_042.md`](plan_042.md) (aprobado 28/11/2026) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** Los `.TRA` de cada superficie, las áreas y los volúmenes coinciden con tcpMDT 25 (Ejemplo03); el dibujo repite las capas y la estructura de «Dibujar en Fases», pero **la posición de sus polilíneas y textos no se pudo verificar** (el dibujo de tcpMDT no se guardó). El relleno, la leyenda, el longitudinal, el conjunto y la tabla son nuevos y se comprobaron con casos construidos y con la sonda de BricsCAD V25.

## Resultados de las pruebas
- `CoreTests`: 459 correctas y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); seis pruebas nuevas «Comparar: …» en `tests/CoreTests/CompareTests.cs` (conjunto, muestreo común y ficheros, línea de corte, áreas y volúmenes, dibujo y longitudinal con `.LON`) y `MenuTests` con el panel nuevo «Superficies del trabajo» (2 botones) y **203 botones** en total.
- BricsCAD V25 **Completa**: sonda `ITPRUEBACOMPARAR` (`compare_probe_042_completa.txt`): **14 comprobaciones, todas correctas** (conjunto guardado en el dibujo y releído, transversales con dos y con tres superficies —una capa y un color por superficie, 28 rellenos, `.TRA`, tabla de 35 filas y CSV—, longitudinal con rellenos y tres `.LON`, perfil rápido de dos puntos con ambos dibujos, errores, vista previa y los dos comandos en la tabla del menú). **Mínima:** compila sin errores.
- Un fallo de la primera pasada fue de la sonda y no del código: los `.TRA` se llaman como el **fichero** de cada superficie (`topograficoInicial_Eje1.TRA`), como tcpMDT, y la sonda esperaba el nombre de la superficie.

## Lo observado en tcpMDT (`Funciones_probadas.md` §58) y lo deducido al implementar
- **Dibujar en Fases:** un `.TRA` por superficie (`<fichero>_<eje>.TRA`), una capa por superficie con su color, las capas `PERTRAN-EJE`, `-TEXTO`, `-GUITARRA` y `-GUITARRA_N`, y 98 perfiles en la matriz con Ejemplo03; **no rellena** ni da áreas. Ficheros y capas se replican; lo demás (relleno, leyenda, tabla, longitudinal, conjunto en el dibujo) es nuevo.
- **Perfil Rápido:** cuadro de superficies y dos puntos; el editor de longitudinales no se pudo ver (acceso no concedido). Aquí es el mismo cálculo con un eje auxiliar de dos puntos.
- **Deducido al implementar:** el nombre del `.TRA` sale de la superficie cargada (el del fichero, no el que se le da en el conjunto) y, si dos dan el mismo nombre, la segunda lleva el sufijo `_2` con aviso (tcpMDT sobrescribe sin avisar).

## Oráculos de tcpMDT 25 (Ejemplo03, `_pruebas\comparar_042`)
| Prueba | Resultado |
|---|---|
| `.TRA` de las superficies Inicial y Final sobre `Eje1` | Mismos PK y mismas distancias y cotas a **≤ 1,5 mm** |
| Capas del dibujo | **Las mismas 98 capas/perfiles** que «Dibujar en Fases» (nombres y estructura) |
| Áreas y volúmenes del par Inicial-Final | Dentro del **0,5 %** del oráculo de la 036 (`ITTRAVOLUMEN`) con la misma regla de tramo mínimo |
| Casos construidos | Dos superficies idénticas: relleno nulo; desmonte A→B = terraplén B→A; la suma de áreas del par coincide con la tabla; B 2 m por encima: 200 m²; C 3 m por debajo: 300 m² |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Conjunto sin límite, nombre único y válido como capa, origen, función, color y texto | `TestSurfaceSet`: casos válidos e inválidos, paleta, texto ida y vuelta — correcto |
| RF-2 | Muestreo común con los mismos PK y PK comunes | `TestCompareSampling` con Ejemplo03 y casos construidos, avisos de PK omitidos — correcto |
| RF-3 | Perfil rápido | `TestCompareLine` y sonda (5 perfiles de «Corte», transversales y longitudinal) — correcto con reservas |
| RF-4 y RF-5 | Áreas y volúmenes por par y totales, áreas medias y prismatoide, factores | `TestCompareAreas` frente a la 036 — correcto |
| RF-6 | `.TRA` y `.LON` por superficie, aviso de nombres repetidos | `TestCompareSampling`, `TestCompareLong` y sonda (2 y 3 `.TRA`, 3 `.LON`) — correcto; nombre por fichero, no por superficie |
| RF-7 | `ITSUPCONJUNTO` y guardado en el dibujo | Sonda: guarda y relee el conjunto — correcto; el cuadro no se recorrió con clics |
| RF-8 | `ITCOMPARAR`: transversales, longitudinal, relleno y leyenda | `TestCompareDraw`, `TestCompareLong` y sonda (capas y colores, 28 rellenos, longitudinal con tres superficies) — correcto con reservas |
| RF-9 | Listado, CSV y resumen | Sonda: tabla de 35 filas, CSV y resumen — correcto |
| RF-10 | Panel, ayuda, README, `MenuTests` y sonda | 203 botones, `ITAYUDA`, README, vista previa (PNG) y sonda 14/14 — correcto |

## Reservas
1. **Posición del dibujo de tcpMDT:** las capas y el número de perfiles coinciden, pero **no se comparó la posición** de las polilíneas ni de los textos `Zt=` (≤ 0,01 del criterio 2): el dibujo de tcpMDT no se guardó. La cota de referencia de cada celda es la del eje en la superficie de referencia (elección propia).
2. **Más de dos superficies:** los colores y el dibujo de tcpMDT con más de dos ficheros no se observaron; los de aquí siguen la paleta propia (3 y 13 son los de tcpMDT).
3. **Perfil Rápido:** el editor de longitudinales de tcpMDT no se pudo ver; el longitudinal de varias superficies sigue el de `ITPERLON`.
4. **Nombre del `.TRA`:** la spec decía `<superficie>_<eje>` y se hace `<fichero de la superficie>_<eje>` como tcpMDT (el nombre propio de la superficie cargada, no el que se le da en el conjunto); la superficie actual del dibujo como origen del conjunto no se probó en la sonda.
5. **Superficies del dibujo:** el origen «Dibujo» del conjunto no está soportado (error claro); solo la actual y los ficheros.
6. **Rendimiento (RNF-2):** 200 perfiles de 5 superficies no se midieron aparte; la sonda dibuja 35 perfiles de 3 superficies con rellenos en unos segundos.
7. **Cuadros** de `ITSUPCONJUNTO` e `ITCOMPARAR` no recorridos con clics; se ejecutaron sus rutinas y se generó la vista previa.
8. **Fuera de alcance:** editores externos de transversales y longitudinales, Añadir Perfiles al Dibujo, Perfiles Esviados, Cortes, actualización automática al cambiar la superficie, movimientos de tierras y diagrama de masas (043 y 044).
9. **AutoCAD:** no probado (las DLL no están instaladas aquí; solo se compiló el proyecto de BricsCAD).
