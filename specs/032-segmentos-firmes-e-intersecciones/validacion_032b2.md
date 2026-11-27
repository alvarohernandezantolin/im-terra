# Validación — Spec 032b2: Mediciones de Firmes y dibujo de las capas de firme

**Fecha:** 26/11/2026 · **Spec:** [`spec_032b2.md`](spec_032b2.md) (Aprobada 26/11/2026) · **Plan:** [`plan_032b2.md`](plan_032b2.md) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** El listado se comprueba contra el exportado por tcpMDT 25 en Ejemplo10 (obtenido con el control de la ventana del listado concedido por Samuel) y el dibujo contra el volcado `dib_capas_ej10.csv`; la capa CAD, con la sonda `ITPRUEBAFIRME` en BricsCAD V25 (`firme_probe_032b2.txt`, 17 comprobaciones correctas).

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos previos (faltan ejemplos de MDT 7.5); 6 pruebas nuevas (`Mediciones de Firmes:` ×5 y `Dibujo de transversales: líneas de capa`).
- BricsCAD V25 (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- Sonda `ITPRUEBAFIRME`: añade el listado del segmento de Ejemplo10 (115 tramos, texto y CSV) y el dibujo con capas (`ITTRADIBUJAR`, 24 líneas nuevas en `CAPASFIRME`).
- Rendimiento (RNF-2): 10 000 PK de Mediciones de Firmes en menos de 5 s.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Tabla de mediciones por tramo, acumulado y totales | `MedicionesTable`: 115 tramos de Ejemplo10; calzada del tramo a 1,5 mm; acumulado con la tolerancia de los redondeos que tcpMDT acumula |
| RF-2 | Calzada = ancho horizontal × distancia; último PK sin fila; último tramo con celdas vacías | Ídem; tcpMDT calcula con los **PK redondeados al milímetro** (49,841 y no 49,8406) y IM-Terra lo reproduce |
| RF-3 | Bandas y arcenes según el manual | Sección construida con carril + arcén: bandas exteriores = distancia, arcenes = ancho × distancia, bandas interiores 0. **Sin oráculo** |
| RF-4 | Volumen de firme = suma de capas × distancia (sin capas, firme completo) | Tramo a tramo dentro del 12 % **por encima** del de tcpMDT (≈ 10 %, diferencia declarada D-2); sin capas = una capa de todo el espesor |
| RF-5 | Listado: dos filas por tramo, TOTALES, texto, CSV y tabla | `MedicionesListing`: la **cabecera es idéntica** a la del listado exportado; ida y vuelta con el mismo cargador |
| RF-6 | Líneas de capa en el dibujo de transversales | `CrossDrawLayers`: las 24 líneas de los 3 perfiles a 1 cm referidas al eje y al terreno; sin la función la salida de la 034b no cambia; sonda: 24 líneas en `CAPASFIRME` con `ITTRADIBUJAR` y mensaje claro sin segmento |
| RF-7 | `ITFIRMEMEDICIONES` | Sonda: calzada total, cabecera del texto y CSV; cuadro con vista previa |
| RF-8 | Panel, ayuda, README | `MenuTests`: panel Segmentos de 12 botones, 170 en total |

## Reservas
1. **Volumen de firme:** tcpMDT da 13,2504 m² de sección (6718,818 m³ en total) frente a 14,724 m² de la suma de las capas; la razón (≈ 0,9) no se ha explicado. IM-Terra da la suma de las capas.
2. **Bandas y arcenes:** la sección de Ejemplo10 no los tiene (valen 0) y `Solera.SEG`, que sí, no abre la ventana de listados; solo hay casos construidos. **L.B.I. = 0** porque el modelo de sección no tiene mediana. La longitud de banda usa la distancia entre PK, sin corregir por la curva.
3. **Calzada en horizontal:** en vectores con pendiente tcpMDT podría usar la longitud desarrollada; no observado.
4. **Altura de las líneas de capa en el dibujo:** la TRA y la RAS copiadas de Ejemplo10 no son las del `.SEG` con el que tcpMDT dibujó el volcado (terreno 368 frente a 202). La prueba toma la altura de la rasante sobre el terreno de cada perfil del propio oráculo, de modo que valida la geometría de las capas y su colocación horizontal, **no la cota de la rasante**; `LayerLinesAt` se comprueba con la rasante real (cota − 0,20 y − 0,42).
5. **Último tramo:** las celdas de superficie salen vacías aunque el acumulado las cuenta, como en tcpMDT (¿defecto o regla?); se reproduce igual.
6. **Fuera de alcance:** polilíneas `PERTRAN-RASDEF` y `PERTRAN-FIRMESALVA` del dibujo con segmento, refuerzos, texturas, «Considerar Estructuras».
7. **Vista previa de `ITFIRMEMEDICIONES`:** compila y comparte código con las otras dos, pero la sonda no la dibuja a PNG; los cuadros no se han recorrido a mano.
8. **AutoCAD:** no probado.

## Corrección del volumen de firme (27/11/2026, a petición de Samuel)
La reserva 1 queda **resuelta**: la razón ≈ 0,9 es un **factor de volumen** (el factor de terraplén de la configuración de volúmenes de tcpMDT, deducido al estudiar las áreas de la spec 038, `Funciones_probadas.md` §53). IM-Terra lo ofrece como opción **«Factor de volumen»** (1 por defecto) en `PavementMediciones.Build`, `PavementSegmentOptions.VolumeFactor` e `ITFIRMEMEDICIONES`; la spec 032b2 se actualizó antes (RF-4b y D-5). Con **0,9**: el volumen de cada tramo cuadra con tcpMDT a **0,15 %** (+ 0,001 de redondeo) y el total sale 6719,688 frente a 6718,818 (0,013 %); sin factor el comportamiento es el de antes. `CoreTests` sin más fallos que los 5 conocidos; sonda `ITPRUEBAFIRME` en BricsCAD V25: 17 comprobaciones correctas, incluida la nueva (`firme_probe_032b2_factor.txt`). Queda por saber de dónde sale el factor en tcpMDT (configuración de volúmenes) y si afecta a más volúmenes (cubicación, capas de `ITFIRMEMEDIR`, que siguen sin factor).
