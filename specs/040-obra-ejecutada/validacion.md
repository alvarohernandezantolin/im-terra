# Validación — Spec 040: Obra ejecutada (Listado de Obra Ejecutada de un segmento frente a un `.TRA` del estado actual)

**Fecha:** 27/11/2026 · **Spec:** [`spec_040.md`](spec_040.md) (Aprobada 27/11/2026) · **Plan:** [`plan_040.md`](plan_040.md) (aprobado 27/11/2026) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** Los **totales** por PK se reproducen a 0,003 m² en los 115 PK de los cuatro estados (0, 25, 50 y 100 %) y la **superficie ejecutada** en 111 a 113 de los 115 primeros PK según el estado (los 116 en el 100 %); los listados de texto coinciden línea a línea con los de tcpMDT. **No se ha deducido la regla de tcpMDT en cinco PK** (0, 475, 480, 500 y el último), y por eso **la D-2 («replicar las anomalías») se cumple solo como declaración**: las anomalías observadas dependen del estado y no son el «100 % fijo» que se supuso al aprobar la spec.

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); 6 pruebas nuevas «Obra ejecutada: …» en `tests/CoreTests/ExecutionTests.cs` (regla, `ExecutedWork`, tablas y volúmenes, listados, segmento) y `MenuTests` en 28 botones del panel «Segmentos» y 186 en total.
- BricsCAD V25 **Completa**: sonda `ITPRUEBAOBRA` (`obra_probe_040_completa.txt`): **18 comprobaciones, todas correctas**. **Mínima:** compila sin errores (esa etapa solo trae el arranque y `ITDIAG`, sin comandos: no hay sonda que ejecutar).
- Rendimiento (RNF-2): 10 000 PK de un segmento sintético en menos de 5 s (prueba de `ExecutedSegment`).

## Regla deducida (T1.1, `Funciones_probadas.md` §55)
Se parte el perfil en piezas elementales por los vértices y cruces del terreno original, el proyecto y el estado actual.
- **Total** (desmonte y terraplén): área entre el terreno original y la polilínea de proyecto, **solo dentro de la anchura del proyecto**, descartando las piezas menores que la superficie mínima (0,2) y con los factores 1,1 y 0,9. Se mide con las piezas del terreno y el proyecto (como la 038), de modo que **no depende del estado actual**.
- **Ejecutada:** de desmonte, lo que el estado actual ha bajado del terreno sin pasar del proyecto; de terraplén, lo que ha subido sin pasar del proyecto; en **toda la anchura común del terreno y del estado actual** (también fuera del proyecto: es lo que cuadra con tcpMDT) y con la misma superficie mínima por pieza.
- **Porcentaje del PK** = (ejecutada de desmonte + de terraplén) / (total de ambos); **totales** = suma de las filas; **volúmenes** = áreas medias del tramo que empieza en el PK (sin fila para el último PK), con la columna «Total» a 0.

## Oráculos de tcpMDT 25 (Ejemplo10, `_pruebas\obra_040`)
| Prueba | Resultado |
|---|---|
| Total por PK, 4 estados (con el `.TRA` del proyecto) | Idéntico a 0,003 m² en los 115 PK de los cuatro estados |
| Ejecutada, 100 % | Idéntica en los 115 PK; totales 5 020,783 y 954,677 |
| Ejecutada, 0 / 25 / 50 % | Idéntica (0,005) en 113 / 112 / 111 de los 115 primeros PK; diferencias solo en los PK declarados (y en el último) |
| Sumas ejecutadas | Terraplén 229,64 (25 %) y 472,63 (50 %) frente a 229,64 y 472,63; desmonte 1 308,49 y 2 650,27 frente a 1 323,38 y 2 657,94 (26,06 y 52,78 % frente a 26,36 y 52,94 %) |
| Con los 115 perfiles del volcado (cotas redondeadas a 0,01) | Totales a 0,05 m² y porcentaje por PK a 0,3 puntos salvo en los PK declarados |
| Tablas con las filas de tcpMDT como entrada | Pies de totales a 0,05 y porcentajes a 0,002; Listado de Volúmenes del 50 % por fila a 0,005 (PK 0: 62,939 y 19,634) |
| Textos | Los cuatro listados de superficies y el de volúmenes **idénticos línea a línea** (salvo la última cifra de tres líneas del pie, porque tcpMDT suma sin redondear) |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Total por PK con factores y superficie mínima | Los cuatro estados, 115 PK a 0,003 — correcto |
| RF-2 | Ejecutada y falta con el `.TRA` actual interpolado | 111 a 113 de los 115 primeros PK idénticos por estado; **reserva 1**; interpolación con aviso en `ExecutedSegment` — correcto con reservas |
| RF-3 | Porcentaje y totales del pie | Porcentajes a 0,002 y totales a 0,05 con las filas de tcpMDT; casos analíticos (mitad, todo, nada, total 0) — correcto |
| RF-4 | Listado de superficies y de volúmenes | Áreas medias, PK 0 con 62,939 y 19,634, «Total» a 0 — correcto |
| RF-5 | Anomalías heredadas (D-2) | **No replicadas**: reserva 1 |
| RF-6 | Texto, CSV y `ListingTable` | Cinco textos iguales línea a línea; CSV y tabla con tipos ausentes vacíos — correcto |
| RF-7 | Comando `ITOBRAEJECUTADA` | Compila en Completa y Mínima; la sonda ejecuta su rutina con superficies, volúmenes, capas, intervalo, avisos y errores — correcto |
| RF-8 | Panel, ayuda, README, sonda | `MenuTests` 28/186; `ITAYUDA`, README y sonda — correcto |

## Reservas
1. **Cinco PK sin la regla de tcpMDT** (0, 475, 480, 500 y 507,067, el último) y **D-2 incumplida en lo prometido:** con el 0 % tcpMDT da ejecutado el 70,54 % en el último PK (2,225 de 3,154 m²) y el 0,391 de 3,889 en el 475; con el 25 % da el 100 % del desmonte del PK 0 (mi regla, 24 %). El comportamiento depende del estado y no es una constante; se probaron sin éxito una extensión fija fuera del proyecto, remuestrear el estado, contar las piezas descartadas y tomar la estación vecina del `.TRA`. Consecuencia: el **último PK** y, en el listado de volúmenes, el tramo final (PK 505) salen distintos.
2. **Estados del 25 y 50 % sintéticos** (interpolación lineal entre el terreno original y el modificado): no son levantamientos reales; no se comprobó un estado con terraplén ejecutado de más ni con taludes parcialmente excavados.
3. **El porcentaje puede pasar de 100** si el estado actual es más ancho que el proyecto y está por debajo de él fuera de él (se cuenta fuera del proyecto, como tcpMDT, y el total no): en la sonda con la sección aproximada y el estado del 100 % sale 100,45 %.
4. **Sangría del pie** de los textos deducida de dos muestras (14 con valores de 8 cifras, 12 con 9).
5. **El solver no reproduce el oráculo** (como la 038 y la 039): las pruebas contra tcpMDT usan el `.TRA` del proyecto o los perfiles del volcado; sobre `.ITSEG` se probó con eje y rasante reales y una sección construida, sin oráculo numérico.
6. **Fuera de alcance (D-1):** Certificación Rápida (puntos medidos), columnas de cota teórica y cota actual, capas intermedias de firme, exceso («Dentro/Exceso») y dibujo del estado actual.
7. **Los cuadros** y la entrega del listado en ventana o tabla no se recorrieron a mano con clics; se ejecutaron sus rutinas.
8. **AutoCAD:** no probado.
