# Validación 061 — Ejes ▸ Acotar y rotular

**Fecha:** 08/12/2026 · **Spec:** `spec_061.md` (D-1 a D-8) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **CoreTests completo:** 611 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); sin fallos nuevos. De ellas, 7 son de la 061 y comparan con los volcados de tcpMDT de §77.
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo; las fuentes compartidas usan las mismas API que la 060.
- **Sonda `ITPRUEBA061`** (BricsCAD V25, minimizado, `config.xml` restaurado): **TODO CORRECTO** (32 comprobaciones; un primer intento falló 2 por comparar contra el eje del `.EJE` en lugar de contra el cargado del dibujo, que no guarda los quiebros: se corrigió la prueba).
- **Pasada en pantalla** (BricsCAD V25, `Eje1.EJE` por *Entrada de Eje*): los cuatro comandos, el cuadro «Acotación de ejes» con su vista previa, «Marcas de Acotación», «PKs del eje» (añadir una distancia y *Designar <*) y los cuadros de *Rotular* y del diagrama; se encontró y arregló un defecto (las opciones Interior/Exterior/Ignorar se desmarcaban al elegir el lado del texto: eran radios del mismo grupo).

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 unidades y vértices | `t09b`: 4 unidades (clotoide-circular, circular, circular, circular-clotoide) y 6 vértices con las coordenadas de MOP Chile a 1 mm; eje sin curvas: sin unidades | Cumplido |
| RF-2 acotación | Los volcados de §77.1 emparejados a 3 mm / 1e-3 rad: por defecto (87 `LINE` y 38 `TEXT`), invertir, PI (8 líneas), escala 500 y nombre, textos en las marcas y PKs específicos | Cumplido |
| RF-3 cuadros | Títulos, etiquetas y valores de los 4 cuadros de `t09b` y de los 6 de `Eje1`; geometría del bloque; posición de los cuadros 2 a 4 a ≤ 1 m | Cumplido (tipos observados); los demás tipos con cuadro genérico **sin verificar** |
| RF-4 diagrama | 20 vértices de la polilínea a 1,5 mm, 31 textos (contenido, posición, giro, justificación), línea base, nombre; en el CAD: 2 + 31 entidades | Cumplido |
| RF-5 ajustes | Ida y vuelta XML, valores por defecto de tcpMDT, `Set`/`ToOptions` | Cumplido |
| RF-6 órdenes | Sonda y pantalla: *Acotar Eje* (uno, *Todos*, *Varios*), *Borrar acotación* (solo el eje elegido; «El eje no esta acotado»), *Rotular Alineaciones* (estilo MDT, `ITCP_VERTICE3/6`), *Diagrama de curvatura*; reacotar sustituye | Cumplido |
| RF-7 casillas «Acotar Eje» | Cuadro de *Convertir a Eje*, *Dibujar Eje*, *Eje Circular* y *Calcular Alineaciones* con la casilla (captura de la sonda); la llamada a la acotación al crear el eje **no se recorrió en pantalla** (sí `RunDimension` en la sonda) | Cumplido en la sonda; en pantalla parcial |
| RF-8 menú, cinta, ayuda | `MenuTests` (304 botones; 331 hechas, 27 en parte, 237 pendientes), `ITAYUDA`, README | Cumplido |

## Reservas y diferencias declaradas
1. **D-1, colocación de los cuadros:** el primero va en el punto indicado; los demás con el centro a la misma distancia del eje, en el lado exterior de la curva, desde el final del arco (con clotoide de salida) o su punto medio. Ajustado con tres posiciones; para una unidad *Clotoide-Circular* y las demás es una **hipótesis** (la regla exacta no se dedujo).
2. **D-2, tipos sin observar:** *Clotoide-Circular-Clotoide* y los demás usan un cuadro genérico no verificado. El signo de «Tang.Cir» en *Clotoide-Circular* (negativo para giro a izquierdas) solo está observado a izquierdas.
3. **D-3, opciones en `config.xml`** y no en los datos extendidos de cada eje (tcpMDT las guarda por eje: reabrir el cuadro devuelve lo último elegido, no lo de ese eje).
4. **D-6, MOP Chile:** solo el aviso «estilo pendiente».
5. **D-7, opción *Fichero*:** no se ofrece.
6. **D-8, enlace propio:** las entidades de la acotación llevan datos `INGEMISUR_TCP` con el manejador del eje; **no se reconocen ni se borran acotaciones hechas por tcpMDT**.
7. **Cambio fuera de la spec:** las órdenes de la 060 que recrean el eje (`Redraw`: *Desplazar PK*, *Invertir*, *Recortar*, *Adaptar…*) **borran su acotación** y lo avisan (el manejador del eje cambia); tcpMDT la deja.
8. **Eje del dibujo sin quiebros:** como en la 060, el eje guardado en el dibujo encadena sus elementos y pierde los quiebros del `.EJE` (p. ej. `t09b`); la acotación se hace sobre el eje cargado.
9. **Sin comprobar contra tcpMDT:** *Puntos…* de «PKs del eje» (no está), si «Distancia» es PK o distancia desde el inicio (el eje de prueba empieza en 0), *Varios* con varios ejes en tcpMDT, el nombre «Azimut inicial/Perpendicular», los PI con otros ejes y la opción *Fichero*.
10. **AutoCAD** sin compilar ni probar.
11. **Texto «PK final»:** el valor propuesto (`PK final − 0,001`, truncado) reproduce el de tcpMDT en el único caso observado.

**¿Spec cumplida?** Sí, con reservas: las cuatro entradas del menú *Ejes* están hechas y verificadas contra tcpMDT en lo observado; las reservas 1, 2, 4, 5 y 9 son comportamientos de tcpMDT que no se pudieron observar o reproducir.
