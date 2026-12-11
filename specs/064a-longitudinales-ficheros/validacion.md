# Validación 064a — Longitudinales ▸ ficheros `.LON`

**Fecha:** 11/12/2026 · **Spec:** `spec_064a.md` (D-4 a D-7) · **Plan:** `plan_064a.md` (P-1 a P-6) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0** (§84): las 11 entradas en tcpMDT 25 sobre copias de Solera en `_pruebas\longitudinales_064a\`, todo por pantalla. Oráculos:
  - `e01`-`e03` (Editar), `m01` (Mezclar), `x01` (Mezclar con Transversales);
  - `c01_comparar.txt` (Comparación);
  - `t01`, `t02` y `p01` (desde el `.TRA`);
  - `n01` (Entrada);
  - `r01`-`r04` (Regresión, con `puntos_regresion2.txt`);
  - `d01`, `d02` y `paso0_064a.dxf` (Convertir Perfil de Dibujo).
- **CoreTests completo:** 657 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos. Ocho pruebas son de la 064a (`Longitudinales064aTests.cs`).
  - El primer intento de la de *Regresión* falló en el PK 63: el punto 110 proyecta unas décimas de milímetro antes que el 109 (el eje es curvo ahí) y quedaba el 110. tcpMDT deja el 109, el primero del fichero. Se cambió el núcleo: en un grupo de PK repetidos queda el punto que va antes en la entrada.
  - Dos valores esperados de la prueba se corrigieron: el PK 46 se buscaba con 1e-6 (proyecta en 45,9999…), y el extremo final usaba la cota redondeada del PK 100.
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo (faltan sus DLL).
- **Sonda `ITPRUEBA064A`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 27 comprobaciones. Informe y vistas previas en `_pruebas\longitudinales_064a\sonda\`.
  - Los 14 puntos insertados como puntos de IM-Terra y *Regresión* con `Solera.EJE`: `r03` (sin el vértice de cota 0, D-7) y `r04` (con el extremo del PK 85, D-7).
  - `n01` dibujado con la rutina de `ITPERLON` y convertido: intervalo 10-40 → solo (20; 101,7), como `d01`; sin intervalo, el perfil entero.
  - La polilínea de `paso0_064a.dxf` con PK 100, cota 500, H 1000 y V 100: `d02`.
  - Ficheros sobre copias: `e01` con `.BAK`, `m01`, `x01`, `t02`, `p01` y las 131 filas de `c01`.
  - Ajustes en XML, las ocho vistas previas (revisadas a ojo), menú, cinta y ayuda.
- **Pasada en pantalla** (11/12/2026, todo por pantalla desde el menú *IM-Terra ▸ Longitudinales*, en `_pruebas\longitudinales_064a\pasada\`):
  - *Entrada de Perfil* → `n02.LON` nuevo:
    - 0, 50 y 20 quedan ordenados;
    - el 20 repetido da «ERROR: Vértice repetido»;
    - sin *Modo Inserción*, el 20 pasa a 101,7 D;
    - el 80 se añade y se borra (queda elegida la fila anterior).
    - El fichero sale igual que `n01`.
  - *Obtener Perfil por Regresión* con eje y puntos de fichero, PK 5-150, franja 2,5, sin extremos ni cota nula y número del punto → `r03p.LON` = `r03` sin el vértice de cota 0, con la cabecera del eje.
  - *Editar ▸ Invertir Perfil* sobre `inv.LON`: códigos enteros, cabecera conservada y `.BAK`.
  - *Comparación de Perfiles* `Solera`/`SoleraB` → ventana de listados con 131 filas, como `c01`.
  - *Convertir Perfil de Dibujo* con una polilínea dibujada: avisa de que no es un perfil de IM-Terra, pide PK, cota y escalas y escribe `d03.LON`.
  - *Mezclar con Transversales* sobre la copia de `SoleraB.LON`: igual que `x01`, con `.BAK`.
  - *Convertir de Transversales* a 2,5 m → `t02p.LON` = `t02`.
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado (lo había cambiado la pasada) y `C:\MDT25_Ejemplos` sin cambios.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 editar | `e01`, `e02` y `e03` (sin sus dos líneas finales); códigos enteros y cabecera (D-6); invertir dos veces devuelve el original | Cumplido |
| RF-2 mezclar | Los 105 vértices de `m01`, en su orden, con la cabecera del primero | Cumplido |
| RF-3 mezclar con `.TRA` | `x01` (3 sustituidos y 4 añadidos); PK fuera del `.LON` añadidos (P-1) | Cumplido |
| RF-4 comparar | Las 131 filas de `c01`; en blanco fuera de un perfil (P-5) | Cumplido |
| RF-5 desde `.TRA` | `t01` (0) y `t02` (2,5); fuera del corte, omitido con aviso (P-2) | Cumplido |
| RF-6 un corte | `p01`; error con los PK disponibles | Cumplido |
| RF-7 regresión | `r03` y `r04` (núcleo, sonda y pantalla); los tres casos de D-7; franja nula, sin puntos y PK al revés dan error | Cumplido (reserva 1) |
| RF-8 desde el dibujo | `d01` con el marco y `d02` con escalas (núcleo y sonda); pantalla con una polilínea | Cumplido (reserva 4) |
| RF-9 entrada (modelo) | Los pasos de `n01` | Cumplido |
| RF-10 a RF-18 órdenes | Sonda (rutinas) y pantalla de siete órdenes | Cumplido (reservas 2 y 3) |
| RF-19 menú, cinta y ayuda | `MenuTests` (331 botones; menú 360 hechas, 26 en parte y 208 pendientes); `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Regresión según el manual, no según tcpMDT (D-7):**
   - el extremo final llega al PK final con los dos últimos vértices; tcpMDT llega al final del eje con la recta primer-último;
   - con cota nula desactivada se quita el vértice; tcpMDT lo deja con cota 0;
   - los PK adicionales se interpolan después de las cotas nulas; tcpMDT da 691,03 y 547,18 en `r02`.
2. **Las tres entradas de *Editar*** llaman a `ITPEREDITAR` (D-4) y el cuadro sale con la última operación usada, no con la de la entrada elegida. Se vio en la pantalla: *Invertir Perfil* abrió con *Desplazar P.K.* marcado.
3. **Fichero de puntos de *Regresión*:** el formato se adivina con `PointFile.Guess`, que solo reconoce el orden de MDT (N X Y Z [Código]). Un fichero NCXYZ da «No hay puntos con cota en el origen elegido». Ya pasaba en `ITTRADEPUNTOS`. En la pasada se usó una copia en N X Y Z Código.
4. ***Convertir Perfil de Dibujo***: un perfil de IM-Terra partido en varias polilíneas (huecos sin cota) solo se reconoce por la primera, que es la que lleva los datos; las demás se tratan como polilíneas sueltas. No se pasó en pantalla un perfil de IM-Terra, solo en la sonda.
5. **Diferencias aprobadas:**
   - D-5: todos los `.LON` con el formato de `LonFile` y con cabecera; tcpMDT usa un formato distinto en cada orden y la pierde en casi todas;
   - D-6: *Invertir* sin los fallos de tcpMDT;
   - P-3: un punto sin código no lleva código;
   - P-4: los puntos de *Regresión* son por defecto todos los del dibujo.
6. **Fuera de la pasada en pantalla:** *Mezclar Longitudinales* y *Convertir un PK de Transversales* (mismo tipo de cuadro; cubiertas por la sonda).
7. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. Las 11 entradas de *Longitudinales* que trabajan con ficheros `.LON` quedan resueltas con nueve órdenes propias, que reproducen los ficheros de tcpMDT salvo las diferencias declaradas. Quedan la 064b (perfil dibujado) y la 064c (Líneas Eléctricas).
