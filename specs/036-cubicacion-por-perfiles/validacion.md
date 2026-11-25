# Validación de la spec 036

# Validación 036 — Cubicación por perfiles (25/11/2026)

**Veredicto: cumplida con reservas.** El cálculo reproduce los listados de «Diferencia de Perfiles» de tcpMDT 25 con Ejemplo03 en áreas medias, prismatoide, tierra vegetal y factores. `ITTRAVOLUMEN` entrega el listado, el CSV y el dibujo. La corrección por curvatura es aproximada, y los taludes, las fronteras y los intervalos no tienen oráculo.

## Pruebas
- `CoreTests`: solo fallan los 6 casos conocidos. 8 pruebas nuevas de cubicación por perfiles, 2 frente a tcpMDT (`_pruebas\cubicacion_036`: listados A, B, C y D y totales).
- Compilación: BricsCAD V25 **Completa y Mínima** sin errores. AutoCAD sin compilar ni probar.
- Sonda `ITPRUEBATRAVOL` en BricsCAD V25: **12 de 12 correctas** (`cubicacion_probe_V25.txt`).

## RF por RF
| RF | Estado | Prueba |
|---|---|---|
| RF-1 superficie por P.K. con superficie mínima por tramo | ✔ | A y D: 98 P.K., 0 diferencias (≤ 0,003 m²) |
| RF-2 áreas medias y prismatoide acumulados | ✔ | A y B: volúmenes ≤ 0,002 y totales exactos |
| RF-3 tierra vegetal | ✔ | D: `Sup.Veg`, volumen vegetal (12053,858) y desbroce (40179,528) |
| RF-4 factores | ✔ | D: desmonte 1,1 y terraplén 0,9 |
| RF-5 taludes | ✔ sin oráculo | casos construidos (terraplén, desmonte, sin cruce, prolongar, código de corte) |
| RF-6 intervalo, exclusiones, fronteras y huecos | ✔ sin oráculo | casos construidos y la sonda (frontera leída de una capa) |
| RF-7 curvatura | ✔ aproximada | Pappus; en recta igual a sin ella; en curva difiere de tcpMDT |
| RF-8 listado, totales y CSV | ✔ | `TestCrossVolumeReport`; sonda (CSV y texto) |
| RF-9 comando | ✔ | sonda con las mismas rutinas; ventana de opciones no pulsada |
| RF-10 dibujo | ✔ | `TestCrossVolumeDraw`; sonda (1197 entidades, 98 P.K.) |
| RF-11 cinta, ayuda y README | ✔ | panel «Transversales» de 26 botones (165 en total), `ITAYUDA`, README |

## Reservas
1. **Curvatura:** Pappus (1 − e/R) con el centroide medido desde el eje. En el Ejemplo03 da 1095,3 de desmonte y 16165,9 de terraplén, frente a 1094,251 y 17318,589 de tcpMDT (−6,7 % en el terraplén). En recta es exacta. No se dedujo la fórmula de tcpMDT; un intervalo en curva (P.K. 105 a 105,651) no se corrige en tcpMDT.
2. **Sin oráculo:** taludes no verticales (talud = 1 de cota por «talud» de distancia; si no corta, vertical en el extremo del largo), prolongar extremos, código de corte, fronteras (envolvente de los tramos interiores de cada perfil), P.K. excluidos y listado «Por intervalo» (el «Acumulado» de tcpMDT no se observó; el Normal es el observado, con volúmenes acumulados).
3. **Totales de tcpMDT:** la pestaña TOTALES difiere hasta 0,03 m³ del último valor acumulado de la columna (1021,161 y 1021,191 en D); IM-Terra da el valor de la columna.
4. **Ventana de opciones sin pulsar** y sin el botón «Excel» de tcpMDT (solo CSV y texto); la ventana de resultados es el visor de listados de la 009.
5. **AutoCAD** sin probar. Fuera de alcance, como se acordó: cubicación por celdas, parcelas, acopios, segmento con secciones tipo y perfiles esviados.
