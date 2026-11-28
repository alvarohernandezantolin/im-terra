# Validación — Spec 044: Diagrama de masas (`ITMASAS`)

**Fecha:** 29/11/2026 · **Spec:** [`spec_044.md`](spec_044.md) (Aprobada 28/11/2026) · **Plan:** [`plan_044.md`](plan_044.md) (aprobado 29/11/2026) · **Rama:** `desarrollo_samuel`
**Veredicto: cumplida con reservas.** El núcleo reproduce el diagrama de tcpMDT 25 (Ejemplo03) con los mismos números: los 97 tramos frente al `.DMS` de tcpMDT (≤ 1e-6 m³), los bloques **T1 4 950,8 · D1 1 174,7 · T2 11 640,5 m³**, la curva por tramos frente a `dump_lineal.txt` (99 vértices, ≤ 1e-6), **58 y 57 entidades distintas** del dibujo lineal y del acumulado y los movimientos **D1 → V1 (182,5 m, 154,35 €)** y **D1 → V2 (1 167,5 m, 987,42 €)**. El `.DMS` de tcpMDT no se pudo escribir (puerta go/no-go: **no-go**, decisión de Samuel): IM-Terra usa un `.DMS` propio de texto y lee, de mejor esfuerzo, los perfiles y vertederos del de tcpMDT. *Compensar*, *Acopio*, *Aplicar*, *Localizar* y la ruta por segmento con geología no se pudieron observar en tcpMDT y quedan declarados.

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); **ocho pruebas nuevas «Masas: …»** en `tests/CoreTests/MassTests.cs` (tramos, bloques, curva, vertederos y costes, movimientos, `.DMS`, dibujo frente a los volcados, segmento y rendimiento) y `MenuTests` con 207 botones.
- BricsCAD V25 **Completa**: sonda `ITPRUEBAMASAS` ([`masas_probe_044_completa.txt`](masas_probe_044_completa.txt)): **todas las comprobaciones correctas** (cálculo y `.DMS`, dibujo lineal y acumulado con capas y colores de tcpMDT, sustitución del diagrama anterior, datos extendidos con el nombre de cada bloque, movimiento D1 → V1, «Aplicar», «Localizar», `.DMS` guardado y releído, lectura del `.DMS` de tcpMDT sin sobrescribirlo, borrar el diagrama, error sin ficheros, vistas previas y cuadro construido). **Mínima** compila (0 errores).
- Cuadro de movimientos abierto en BricsCAD y recorrido con el ratón: bloques, lista de movimientos con totales «D.Transporte 182.500 m. Volumen 1174.656 m3. Coste 154.35 euros.», aviso de tcpMDT «No existen terrenos de tipo Tierra para mover» al repetir un movimiento, pestaña de vertederos con lo que queda (3 825,344) y aviso al borrar un vertedero con movimientos.

## Oráculos de tcpMDT 25 (Ejemplo03, `_pruebas\masas_044`)
| Prueba | Resultado |
|---|---|
| Tramos con factores 1,1/0,9 frente a los registros de 40 B de `A0.DMS` y `Ejemplo03.DMS` (RF-1) | 97 tramos, diferencia máxima **0,000001 m³** |
| Bloques (RF-2) | T1 PK 5-185 (4 950,8), D1 185-320 (1 174,7), T2 320-421,096 (11 640,5); alturas −27,504, 8,701 y −115,143; texto con el volumen **truncado** («T1-4950 m3», «D1-1174 m3») |
| Curva por tramos frente a `dump_lineal.txt` (RF-3) | 2 × 99 vértices, diferencia máxima **0,000001**; máximos 295,521 y −897,834 |
| Dibujo lineal y acumulado (RF-3, RF-8) | **58 y 57 entidades** distintas coinciden (tipo, capa, color, posición, altura y rotación de los textos); faltan 0 y sobran 0 |
| Vertedero V1 (Pk 100, +30 m, 5 000) y V2 (Pk 420, +1 000) (RF-6) | D1 → V1: 1 174,656 m³, **182,5 m, 154,35 €**, quedan 3 825,344; D1 → V2: **1 167,5 m, 987,42 €**; leídos del `.DMS` de tcpMDT, dan lo mismo |
| Tarifa por escalón (RF-5) | 0,72 con 182,5 y 1 167,5 m, 0,75 a 2 000 m (sin interpolar) |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Tramos con factores desde dos `.TRA` y desde un segmento | `TestMassStretches` (oráculo `.DMS`) y `TestMassSegmentAndPerformance` (suma = totales de la cubicación; factores por tipo) — correcto; segmento sin oráculo de tcpMDT |
| RF-2 | Bloques D/T con la regla de tcpMDT | `TestMassBlocks`: oráculo, un solo signo, todo cero, suma con signo = neto — correcto |
| RF-3 | Curva por tramos | `TestMassCurve` y `TestMassDraw` — correcto |
| RF-4 | Vertederos y acopios | `TestMassStore`: validaciones, quitar y editar sitios — correcto |
| RF-5 | Tabla de costes | `TestMassStore`, `TestMassMoves`: escalón inferior, recalcular al cambiar la tabla — correcto |
| RF-6 | Movimientos | `TestMassMoves`: D1 → V1 y V2, vertedero pequeño (parcial) y lleno, borrar y «Borrar todo», acopio → terraplén, compensar — correcto; *Compensar* y *Acopio* sin oráculo (ver reservas) |
| RF-7 | `.DMS` | `TestMassDms`: ida y vuelta sin pérdidas, texto dañado con avisos, lectura de `A0.DMS` (97 tramos, 3 bloques), `B.DMS` y de V1/V2 de `Ejemplo03.DMS` — correcto; escritura del formato de tcpMDT: **no-go** |
| RF-8 | `ITMASAS`: cuadro con vista previa, factores, intervalos, escalas, texto, tipo, separadores, `.DMS` y dibujo | Sonda: capas y colores de tcpMDT, 58/57 entidades, sustitución del diagrama anterior, resumen — correcto con reservas |
| RF-9 | Movimientos sobre el dibujo | Sonda y cuadro: bloques con datos extendidos `MASAS`, lista, «Aplicar» (solo T1 y T2 tras llevar D1 al vertedero), «Localizar», «Borrar todo» — correcto con reservas (los clics en el dibujo no se recorrieron con el ratón) |
| RF-10 | Panel, ayuda, README, `MenuTests`, ajustes y sonda | Panel «Diagrama de masas» (207 botones), `ITAYUDA`, README, vista previa de los dos tipos (PNG), `AppSettings.Masas`, sonda correcta — correcto |
| RNF-1 | Núcleo sin CAD, net46 sin `ValueTuple`, sin dependencias | `CoreTests` comprueba que el núcleo no referencia ningún CAD — correcto |
| RNF-2 | 4 000 perfiles ≤ 5 s | Cálculo y plan de dibujo de 4 000 perfiles (200 bloques, 411 y 807 entidades) en **23 ms**; la escritura en el CAD no se midió con ese tamaño |
| RNF-3 | Coherencia con `ITTRAVOLUMEN` / `ITSEGVOLUMENES` | Con factores 1,0 la suma de tramos = totales de la cubicación — correcto |

## Reservas
1. **`.DMS`:** el binario de tcpMDT es un volcado de memoria con punteros que cambian entre ejecuciones; no se escribe (no-go). Se lee de mejor esfuerzo la tabla de 40 B por perfil (PK y volumen neto con signo, que ya lleva los factores 1,1/0,9) y los vertederos del final (nombre de 5 B, capacidad, disponible, PK, desplazamiento). Un `.DMS` de tcpMDT **nunca se sobrescribe**: se escribe «`<nombre>_IMTerra.DMS`» al lado. Sin leer: los acopios y la tabla de costes de tcpMDT y los movimientos guardados.
2. **Sin observar en tcpMDT:** *Compensar* (cinco intentos sin movimiento ni aviso visible; aquí: el menor entre lo que queda del desmonte y lo que falta en el terraplén, distancia de centro a centro), *Acopio* (distancia como la del vertedero), *Aplicar* (aquí dibuja cada bloque con lo que le queda y quita los agotados), *Localizar* e *Imprimir*. Las reglas son propias y están declaradas en la spec.
3. **Ruta por segmento:** usa los ajustes de `ITSEGCUBICAR` y no tiene oráculo en tcpMDT (sin geología: todo cuenta como Tierra); se valida por coherencia con la cubicación.
4. **Marcas de volumen:** se reproduce la regla de tcpMDT (de `trunc(mín/intervalo)·intervalo` a `ceil(máx/intervalo)·intervalo`), que en el diagrama lineal de Ejemplo03 deja el eje en −500 aunque la curva llega a −898: no cubre el mínimo cuando pasa de un intervalo.
5. **Escalas ≠ 1000, separadores verticales, rango de P.K. distinto del de los datos:** no observados; la escala multiplica por 1000 ÷ escala, los separadores verticales son líneas a lo alto en cada marca y el rango solo fija la longitud de los ejes y las marcas (no recorta la curva).
6. **Polilíneas duplicadas:** tcpMDT dibuja dos copias de cada polilínea y de los ejes de volumen; aquí se dibuja una (el duplicado no aporta nada).
7. **Capas `DMASAS_TIERRA`, `DMASAS_TRANSITO` y `DMASAS_ROCA`:** se crean pero no se usan (sin geología).
8. **Clics en el dibujo:** la designación de un bloque por clic sobre su borde (`GetEntity` sobre la polilínea o su texto) y la de la posición de un vertedero (proyección sobre el eje) no se recorrieron con el ratón en BricsCAD; sí el cuadro y las rutinas de la sonda.
9. **Cuadro de opciones:** su diálogo (`OptionsForm`) no se abrió con el ratón; se generó la vista previa de los dos tipos y el resto del cuadro es el mismo componente que el de las demás órdenes.
10. **AutoCAD:** no probado (las DLL no están instaladas aquí; solo se compiló el proyecto de BricsCAD, Completa y Mínima).

## Cambios en código compartido
- `Previews.For` (una línea), `AppSettings.Masas`, `CommandTable` (panel nuevo), `Plugin.cs` (ayuda) y `MenuTests`; el texto del bloque trunca el volumen en lugar de redondearlo (observado en tcpMDT).

## Fuera de alcance (declarado en la spec)
Geología por capas del segmento (044b), curva de Brückner, *Imprimir*, costes con unidades de obra, optimización de movimientos y volumen por parcelas.
