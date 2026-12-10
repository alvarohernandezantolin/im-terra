# Validación 062b — Ejes ▸ Comprobar Normativa (planta, norma 3.1-IC)

**Fecha:** 10/12/2026 · **Spec:** `spec_062b.md` (D-1 a D-6) · **Plan:** `plan_062b.md` (P-1 a P-6) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0 bis** (§79): 16 pasadas de tcpMDT 25 con nueve ejes de prueba (`_pruebas\normativa_062b\N1`…`N9`, `r01`…`r16`) además del oráculo de `Eje1` (§78.4).
- **CoreTests completo:** 623 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); sin fallos nuevos. Seis pruebas son de la 062b (`Ejes062bTests.cs`).
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA062B`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO** (21 comprobaciones; informe y capturas en `_pruebas\normativa_062b\sonda\`). Un primer intento falló una comprobación por un recuento mío equivocado: el oráculo de `Eje1` tiene **16** filas, no 15 (la curva de R 45 da dos veces «demasiado pequeño»); corregido en la sonda y en los documentos.
- **Pasada en pantalla** (10/12/2026, todo por pantalla): menú *IM-Terra ▸ Ejes ▸ Utilidades ▸ Comprobar Normativa…* sin «(pendiente)»; «Seleccione eje/Fichero [Fichero]:», selector «Fichero de Eje», PK por defecto, 80 km/h; grupo 4 → «** El grupo de carreteras debe ser 1, 2 o 3.» y vuelve a preguntar; grupo 2, doble sentido, mostrar cumplimientos: «Comprobación de normativa (17 filas)» (como tcpMDT, r07), «12 errores y 5 advertencias» en la línea de órdenes y, al cerrarla, «Cumplimiento de normativa (31 filas)»; al repetir, recuerda grupo 2 y «Si»; Esc anula. BricsCAD cerrado, `config.xml` restaurado y `OSMODE` 14890.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 alineaciones | `Eje1`: 9 alineaciones con su tipo, PK, R, clotoides y Ω; Ω con clotoides (37,7986 gon, coincide con el criterio III.3 de tcpMDT); clotoide-clotoide sin arco; dos rectas seguidas (P-6) | Cumplido |
| RF-2 norma | Radio mínimo por grupo y Vp con la búsqueda de §79.1, recta dependiente, f(R), g(R), Rind, Amax y III.1-III.3 en todos los puntos observados (a 1 mm) | Cumplido (reservas 2 y 3) |
| RF-3 comprobaciones | `Eje1` (16 filas) y las 16 pasadas **fila a fila** idénticas a tcpMDT (alineación, PK, tipo, nivel, mensaje, apartado, valor y referencia) con las correcciones D-2; 4.4.1 en grupos 1-2 comprobado aparte | Cumplido (reserva 1) |
| RF-4 resultado | Formatos de tcpMDT; cumplimientos de `r01` y `r15` fila a fila; tablas de 8 y 6 columnas | Cumplido (reserva 4) |
| RF-5 orden | Sonda (fichero, eje del dibujo igual que el `.EJE`, tramo de PK, PK al revés, sentido único, ajustes) y pantalla | Cumplido |
| RF-6 menú, cinta y ayuda | `MenuTests` (308 botones; menú 335 hechas, 26 en parte, 234 pendientes), `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Ω justo de 20 gon:** con curvas de deflexión exacta 20 gon (`N7`, R 2500) tcpMDT da o no el aviso de desarrollo mínimo según el redondeo de su cálculo (8 de 11); IM-Terra no avisa (Ω ≥ 20). Esas filas quedan fuera de la comparación.
2. **Hipótesis (D-5):** g(R) entre 690 y 700; radio tras recta independiente del grupo 3 = 2·Rmin(Vp) (cinco puntos); sentido único en rectas independientes y en curvas de R < 50 (solo la comprobación con la curva anterior); radio mínimo del grupo 1 = 0 por debajo de 130 km/h, como tcpMDT; recta en C y Ω < 6 sin observar.
3. **Ovoides (P-3):** la clotoide entre dos radios cuenta como salida de una curva y entrada de la siguiente, sin III.1-III.3 ni parámetro máximo. Sin oráculo.
4. **Cumplimientos (D-4, P-4):** contrastados solo con dos listados de *Cump.Planta*; los de parámetro máximo, existencia de transición y desarrollo mínimo no se vieron en tcpMDT.
5. **Diferencias a propósito (D-2):** erratas corregidas («siguiente», «coordinación», «único», «mínima», «deberían», punto final de `CLOTVER2`), PK de «anterior … excesivo» = el de la recta, y **4.4.1 sí se evalúa en grupos 1-2** (tcpMDT la omite por un paréntesis de más de su XML): en `Eje1` salen 8 filas más.
6. **Sin «Numero de carriles»** (D-3): en planta no se usa.
7. **Fuera de alcance:** alzado, peraltes, visibilidad, velocidad específica y criterios I-II de clotoide (necesitan rasante o peralte); otras normativas; tramo de PK parcial sin observar en tcpMDT (P-5).
8. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas: *Comprobar Normativa* en planta reproduce a tcpMDT fila a fila en los 17 listados observados; las reservas 1 a 4 son casos de tcpMDT no observados o no reproducibles, y la 5 son correcciones acordadas.
