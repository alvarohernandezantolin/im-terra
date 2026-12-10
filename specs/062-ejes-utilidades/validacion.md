# Validación 062 — Ejes ▸ Utilidades: Distancias, Intersecciones y Convertir a Polilínea

**Fecha:** 10/12/2026 · **Spec:** `spec_062.md` (D-1 a D-8) · **Plan:** `plan_062.md` (P-1 a P-7) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **CoreTests completo:** 617 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); sin fallos nuevos. Seis pruebas son de la 062 (`Ejes062Tests.cs`) y comparan con los volcados de tcpMDT de §78 (`_pruebas\ejes_062\`).
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo; las fuentes compartidas usan las mismas API que la 060/061.
- **Sonda `ITPRUEBA062`** (BricsCAD V25, minimizado, `config.xml` restaurado): **TODO CORRECTO** (29 comprobaciones; informe y capturas de los cuatro cuadros en `_pruebas\ejes_062\sonda\`).
- **Pasada en pantalla** (10/12/2026, BricsCAD V25, `pantalla062.dwg` con las polilíneas A y B convertidas con `ITEJE`), todo por pantalla:
  - `ITEJEDISTANCIAS`: «Eje Principal / Seleccione eje:» y «Eje Secundario / Seleccione eje:» con un clic; el mismo eje dos veces da «Los ejes deben ser diferentes»; el cuadro «Distancias entre Ejes» con los valores de tcpMDT (PK 0 a 311,803, intervalo 0,000, Principal) y «Intervalo no válido.» con intervalo 0; con intervalo 50 el listado da el par de PK 150 **idéntico** a `dist_principal_i50.txt`; recuerda el intervalo; en modo *Secundario* cada 25 las 14 primeras filas son las de `dist_secundario_i25.txt` (con la media 85,2416 en el quiebro) y siguen 12 más (reserva 1).
  - `ITEJEINTERSEC`: «Conjunto de Ejes» (rasantes desactivadas), *Añadir del dibujo…* (A y B), *Añadir ficheros…* con selección múltiple de `Eje1.EJE`, `Cruce1.EJE` y `Cruce2.EJE`; tres cruces: A×B (155,902 / 125,000 en (150, 25)) y los dos de los ficheros **idénticos** a `inter_listado.txt`; *Localizar* centra la vista y escribe «Intersección A/B en (150.000, 25.000).»; *Dibujar* (1 rótulo) y *Dibujar Todo* (13 rótulos: 3 cruces y 10 extremos, «borrados 1 anteriores») en `EJE-ACOTACION`; *Imprimir…* guarda un `.txt` con tabuladores y BOM; *Borrar Eje…*; «Se necesitan al menos dos ejes.» con la lista vacía y «No hay intersecciones» con A y `Cruce1`.
  - `ITEJEAPOLI`: «Convertir Eje a Polilínea / Seleccione eje:», «Intervalo de discretización de clotoides <1.0000>:», con 0 «** Intervalo no válido.» y vuelve a preguntar; el eje A pasa a polilínea de 4 vértices y desaparece.
  - Cinta: panel «Utilidades de ejes» con sus tres botones e iconos; menú *IM-Terra ▸ Ejes ▸ Utilidades* con las tres entradas sin «(pendiente)».
  - Se arregló en la pasada el mensaje «1 rótulos» (ahora «1 rótulo», «borrado 1 anterior»).
  - Al acabar: BricsCAD cerrado con `QUIT` sin guardar, `OSMODE` devuelto a 14890 y `config.xml` restaurado desde la copia (mismo hash).

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 distancias (`AxisDistances`) | Los cuatro volcados `dist_*.txt` (PK a 1 mm, X e Y a 3 mm, acimut a 1e-4 g): Principal cada 50, Secundario cada 25 (prefijo), B principal con rayos sobre tramos rectos (toma el vértice), A desplazado 10 y B −5; casos límite (intervalo 0, PK inicial > final, paralelos, sin solución) | Cumplido (reservas 1 y 2) |
| RF-2 intersecciones (`AxisIntersections`) | Dos cruces de `Cruce1`/`Cruce2`/`Eje1` a 1 mm y 3 mm; recta-arco, recta-clotoide y arco-arco contra la solución analítica; paralelos, el mismo eje y cruce en un nodo | Cumplido (reserva 3) |
| RF-3 texto de intersecciones | Los 8 `MTEXT` de *Dibujar Todo* (contenido idéntico, posición a 3 mm, altura 1,5); sin extremos solo los cruces; escala 500 → altura 0,75 | Cumplido (reserva 4) |
| RF-4 eje a polilínea (`AxisToPolyline`) | `eje2poli_i5_vertices.txt`: 49 vértices a 3 mm y bulges a 1e-6; recta, arcos a izquierdas y derechas, clotoide corta, intervalo 0 | Cumplido |
| RF-5 órdenes | Sonda y pantalla de `ITEJEDISTANCIAS`, `ITEJEINTERSEC` (con sus dos cuadros y los cuatro botones) e `ITEJEAPOLI` (borra eje y acotación, `Polyline` en la capa 0 sin datos extendidos, en la sonda) con los avisos | Cumplido |
| RF-6 menú, cinta y ayuda | `MenuTests` (307 botones; menú 334 hechas, 26 en parte, 235 pendientes), `ITAYUDA`, README, pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Modo *Secundario* más allá del cruce:** tcpMDT dejó de dar filas cuando el punto del principal pasa al otro lado del secundario (distancia positiva); IM-Terra las da todas. La prueba compara el prefijo y comprueba que las filas de más son de distancia positiva. Motivo de tcpMDT desconocido.
2. **Acimut de la fila del secundario con desplazamiento:** con desplazamiento negativo del secundario tcpMDT suma 100 g (observado); con desplazamiento positivo IM-Terra resta 100 g por simetría (**hipótesis**, sin oráculo).
3. **Cruces con arcos y clotoides (D-3):** sin oráculo de tcpMDT (sus ejes de prueba eran rectas); contrastados con soluciones analíticas.
4. **Capa de los rótulos de intersecciones (D-5):** van a la capa del cuadro (por defecto `EJE-ACOTACION`); tcpMDT los dejó en la capa actual. La altura con escalas distintas de 1000 es una hipótesis.
5. **Listados en `ListingForm` (D-2)** y no en el visor externo de tcpMDT: mismas columnas y cifras; *Imprimir…* de intersecciones guarda un `.txt` con tabuladores.
6. **Conjunto de ejes (D-4):** admite **ejes del dibujo** además de ficheros `.EJE`; los **`.SEG` no se leen** (P-7) y las rasantes, cotas y *Dif. Z* salen «-» con los botones de rasante desactivados.
7. **Orden de las filas de intersecciones:** en el de la lista del conjunto (tcpMDT ordena la lista por nombre); *Dibujar* de un solo cruce no añade los extremos.
8. **Intervalos 0 o negativos (D-6):** aviso «Intervalo no válido»; tcpMDT no se observó con ellos.
9. **Ajustes en `config.xml` (D-8):** los cuadros recuerdan lo último usado.
10. ***Localizar*** centra la vista en el cruce, que queda detrás de la ventana de resultados (no se mueve); tcpMDT sin observar.
11. **Sin observar en tcpMDT:** PK inicial/final distintos y PK inválidos, opción *Fichero* de *Distancias*, *Imprimir* y *Localizar* de tcpMDT, «No hay intersecciones».
12. **AutoCAD** sin compilar ni probar.
13. **Fuera de esta spec:** *Comprobar Normativa* (062b), *Listado de Visibilidad*, *Convertir Ejes…* y *Revisar Eje…* siguen pendientes en el menú.

**¿Spec cumplida?** Sí, con reservas: las tres entradas del menú *Ejes ▸ Utilidades* están hechas y coinciden con tcpMDT en todo lo observado; las reservas 1 a 4, 8 y 11 son comportamientos de tcpMDT no observados o que no se reproducen a propósito.
