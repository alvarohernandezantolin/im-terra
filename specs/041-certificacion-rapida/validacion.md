# Validación — Spec 041: Certificación Rápida (obra ejecutada a partir de puntos medidos sobre el eje)

**Fecha:** 28/11/2026 · **Spec:** [`spec_041.md`](spec_041.md) (Aprobada 28/11/2026) · **Plan:** [`plan_041.md`](plan_041.md) (aprobado 28/11/2026) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas (aproximada y declarada, D-1).** Las cotas teórica y medida cuadran con tcpMDT a 0,002, la superficie de terraplén ejecutada a ±3 % por PK y −0,1 % en la suma, el porcentaje por PK a 2 puntos (0,55 de media) y los textos de los listados de superficies coinciden línea a línea. **No es una réplica exacta de tcpMDT:** el modelo del estado actual («plataforma a la cota medida») es propio, deducido de los listados.

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); 5 pruebas nuevas «Certificación rápida: …» en `tests/CoreTests/CertificationTests.cs` (cotas medidas, total y ejecutada por PK, tablas, listado y segmento) y `MenuTests` en 29 botones del panel «Segmentos» y 187 en total.
- BricsCAD V25 **Completa**: sonda `ITPRUEBACERT` (`cert_probe_041_completa.txt`): **17 comprobaciones, todas correctas** (superficies, volúmenes, capas, intervalo, puntos que cubren solo parte, estado estimado encadenado con `ITOBRAEJECUTADA`, errores, ajustes y vista previa). **Mínima:** compila sin errores (esa etapa solo trae el arranque y `ITDIAG`, sin comandos).
- Rendimiento (RNF-2): 10 000 PK con 10 001 puntos de un segmento sintético en menos de 5 s (prueba de `CertificationSegment`).

## Lo deducido de tcpMDT (`Funciones_probadas.md` §56)
- La entrada son **puntos sobre el eje** (con varios por PK toma uno sin criterio claro); la **cota medida** de cada PK se interpola entre los puntos y la **cota teórica** es la de la capa elegida en el eje.
- **Ejecutada + Falta = Total** de la 040; **Porcent = (ejecutada desmonte + terraplén) / (total de ambos)**.
- **Modelo propio (el que cuadra):** el estado actual de un PK es el perfil de proyecto con la **plataforma a la cota medida**, medido con la regla de la 040; el **desmonte ejecutado** sale igual al total con la cota medida por debajo de la teórica, y la **ejecutada de terraplén va sin el factor de terraplén** (el total sí lo lleva).

## Oráculos de tcpMDT 25 (Ejemplo10, `_pruebas\cert_041`, puntos C sobre el eje, 24 filas de PK 100 a 200)
| Prueba | Resultado |
|---|---|
| Cota medida por PK | 22 filas intermedias a 0,002; los PK extremos (100 y 200) a 5 y 6 mm |
| Cota teórica | a 0,002 en las 24 filas |
| Total (ejecutada + falta) | a 0,25 m² (en los PK 155-180 y 195-200 tcpMDT descarta alguna pieza más), salvo el primer PK |
| Desmonte ejecutado | a 0,25 m² |
| Terraplén ejecutado | ±3 % por PK y −0,1 % en la suma (358,3 frente a 358,6) |
| Porcentaje por PK | a 2 puntos (0,55 de media, máximo 1,39) |
| Textos | Los listados A y C **idénticos línea a línea** (salvo la última cifra de alguna línea del pie, porque tcpMDT suma sin redondear) |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Proyección de puntos, banda, descartes | `MeasuredLevels`: casos construidos (lejos, fuera del tramo, sin cota, desordenados, duplicados) — correcto |
| RF-2 | Cota medida por interpolación y cota teórica | 22 filas a 0,002; extremos a 6 mm (**reserva 1**) — correcto con reservas |
| RF-3 | Estado estimado, total, ejecutada y falta | 24 filas con las tolerancias; casos analíticos (mitad, todo, nada, de más, factor de terraplén, subrasante) — correcto con reservas |
| RF-4 | Porcentaje y totales | Porcentaje a 2 puntos; pies de totales a 0,05 con las filas de tcpMDT — correcto |
| RF-5 | Listados de superficies y de volúmenes | Textos iguales línea a línea; volúmenes por áreas medias con casos analíticos (**sin oráculo**, reserva 4) — correcto con reservas |
| RF-6 | Estado estimado como `.TRA` | Escrito, leído y encadenado con `ITOBRAEJECUTADA` en la sonda; **no es el de tcpMDT** — correcto con reservas |
| RF-7 | Texto, CSV y `ListingTable` | Dos textos iguales línea a línea; CSV y tabla — correcto |
| RF-8 | `ITCERTRAPIDA` | Compila en Completa y Mínima; la sonda ejecuta su rutina con superficies, volúmenes, capas, intervalo, avisos, estado estimado y errores |
| RF-9 | Panel, ayuda, README, sonda | `MenuTests` 29/187; `ITAYUDA`, README y sonda |

## Reservas
1. **Primer y último PK del intervalo:** tcpMDT da la cota medida 5 mm distinta (como si los extremos estuvieran unos 6 cm más afuera) y, en el primer PK, otra superficie (3,039 de desmonte frente a 3,125). Se excluye el primero de las comparaciones y no se replica.
2. **Modelo propio del estado actual:** no es el que construye tcpMDT, cuyo `.TRA` estimado no reproduce su propio listado. La ejecutada de terraplén **sin factor** y el desmonte topado por el total son reglas deducidas de un solo oráculo (24 filas con puntos del estado del 50 %).
3. **Cota medida por encima de la teórica:** tcpMDT da un desmonte por ejecutar discontinuo (2,342 de 3,204 con 3 mm de diferencia) que no se replica; sin oráculo con puntos sobre el eje.
4. **Sin oráculo:** listado de volúmenes (el título «Cubicación Rápida - Listado de Volúmenes» es una suposición), subrasante, distancia máxima al eje y varios puntos al mismo PK (reglas propias, D-2).
5. **Los totales dependen del estado en tcpMDT** (descarta alguna pieza más en los PK 155-180 y 195-200): diferencias de hasta 0,2 m².
6. **Los puntos son sintéticos** (sacados del estado del 50 % de la 040), no una medición real; los puntos con varios desplazamientos por PK no sirven de entrada (fuera de alcance).
7. **Fuera de alcance:** Dibujar y «Visualizar Transversales», variante con columna «Estaca» y las cotas intermedias de firme.
8. **Los cuadros** y la entrega del listado en ventana o tabla no se recorrieron a mano con clics; se ejecutaron sus rutinas.
9. **AutoCAD:** no probado.
