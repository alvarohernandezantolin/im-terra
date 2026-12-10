# Plan 062b — Ejes ▸ Comprobar Normativa (planta, norma 3.1-IC)

**Spec:** `spec_062b.md` (aprobada el 10/12/2026, «Sí, apruebo»; D-1 a D-6 como se proponen) · **Estado:** aprobado (10/12/2026, P-1 a P-6); hecho con reservas (10/12/2026) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`PlanAxis` / `AxisElement` (006, 057-060):** elementos recta, arco y clotoide con `Pk`, `Length`, `Radius` con signo (+ a derechas), `ClothoidA`, `Entering` y `Radius2` (clotoide entre radios); `AxisEje.Read` para los `.EJE`.
- **062:** `AxisUtilityCommands` (designar un eje del dibujo, `AxisCreateCommands.LoadAxis`, ficheros `.EJE` con `CrossCommands.LoadAxisFile`), `AxisUtilSettings` en `config.xml`, el panel de cinta «Utilidades de ejes» y la sonda `AxisUtilityProbe` como patrón.
- **009:** `ListingTable` + `ListingForm` (rejilla con Copiar, CSV y tabla en el dibujo).
- **Pruebas:** los ejes de prueba `N1`…`N9` y `Eje1.EJE` y los listados `r01`…`r16` y `normativa_eje1_planta.txt` (`ITCP_PRUEBAS25`).

## Cambios en el núcleo (`src/IMTerra.Core/Axis/Norm/`, nuevo)
- **`NormAlignments` (RF-1):** `Split(axis)` → lista de `NormAlignment` numeradas desde 1: `Line` (PK, L, curva anterior y siguiente) o `Curve` (PK de inicio, PK y longitud del arco —0 en clotoide-clotoide—, R con signo, Ae/As y Le/Ls, PK de cada clotoide, Ω en gon = arco + clotoides).
  - Una clotoide de entrada se une a la curva siguiente y una de salida a la anterior; **clotoide entre dos radios (ovoide):** sale de la primera curva y entra en la segunda (P-3).
  - Las dos curvas contiguas sin recta quedan como alineaciones seguidas sin recta entre ellas (no se coordinan, §79.3).
- **`Norm31IC` (RF-2):** las tablas de la norma (radio mínimo por grupo, recta dependiente) con la búsqueda de §79.1; `LmaxRecta = 16,70·Vp`, `LminS = 1,39·Vp`, `LminC = 2,78·Vp`; `F(R)`, `G(R)` y `Rind(grupo, Vp)` de §79.3; `AmaxClotoide(R)`, `AminIII1/2/3`. Funciones puras, una por regla, con su fuente en el comentario.
- **`NormCheck31IC` (RF-3, RF-4):** `Check(axis, NormRequest)` → `NormReport` con `Rows` (incumplimientos) y `Passed` (cumplimientos).
  - `NormRequest`: PK inicial y final, Vp, grupo (1-3), sentido único.
  - `NormRow`: alineación, PK, `Warning`, nivel (1-3), mensaje, apartado, valor y referencia **ya formateados** («100.000 m», «Omega gon», «66.667»).
  - Las comprobaciones en el orden del XML (RF-3, 1 a 12), cada una un método; las filas de una comprobación van por alineación y, en la coordinación, por recta: primero «siguiente», luego «anterior»; en una curva de R < 50, primero la fila con la curva anterior y luego con la siguiente.
  - Filtro de PK (P-5) y `ToTable()` para `ListingForm` (las 8 columnas de tcpMDT; la de cumplimientos con 6).
- **Textos (D-2, P-2):** los de tcpMDT con estas correcciones y nada más: «siguente» → «siguiente», «ooordinacion»/«coordinacion» → «coordinación», «sentido unico» → «sentido único», «mímima» → «mínima», «deberian» → «deberían» y el punto final que le falta al texto de `CLOTVER2`; el PK de «anterior … excesivo» pasa a ser el de la recta.

## CAD (`src/IMTerra`)
- **`Commands/AxisNormCommands.cs` (nuevo, RF-5):** `ITEJENORMATIVA`: «Seleccione eje/Fichero:» (designación o `F` → selector de `.EJE`), «P.K. Inicial <ini>:», «P.K. Final <fin>:», «Velocidad de proyecto <80.0000>:», «Grupo de carreteras <1>:» (1-3), «Sentido de circulación único? [Si/No] <No>:» y «¿Mostrar también lo que se cumple? [Si/No] <No>:» (D-4); `ListingForm` con los incumplimientos («Comprobación de normativa») y, si se pide, otra con los cumplimientos; «Sin errores de normativa» si no hay filas.
- **`UI/AxisUtilSettings.cs` (D-6):** `NormSpeed`, `NormGroup`, `NormOneWay`, `NormShowPassed` (lectura tolerante, como en la 062).
- **Menú, cinta y ayuda (RF-6):** `MdtMenuData` (*Comprobar Normativa…* → `ITEJENORMATIVA`), `CommandTable` (4.º botón de «Utilidades de ejes»), `Plugin.cs`, README, `MenuTests`.
- **Sonda `ITPRUEBA062B`** en `Cad/AxisNormProbe.cs`: carga `Eje1.EJE` y los `N*.EJE`, ejecuta la rutina de la orden y compara con el núcleo; convierte en eje una polilínea del dibujo y la comprueba; captura de las ventanas.

## Pruebas (`tests/CoreTests/Ejes062bTests.cs`, primero)
- **Lector** de los listados (`== título`, `# cabeceras`, filas «a ; b ; …»; `(n filas)`), con la corrección D-2 aplicada al oráculo (`CorrectTcp`).
- **Oráculos:**
  - `normativa_eje1_planta.txt` (Eje1, 80, grupo 1, doble sentido): las 16 filas corregidas **más** las de 4.4.1 que tcpMDT omite (curvas 6 y 7 sin clotoides), que se comprueban aparte.
  - `r01`…`r16`: cada pasada con su eje, Vp, grupo y sentido (tabla en la prueba); en grupos 1-2 se quitan de nuestra lista las filas de 4.4.1 antes de comparar y se comprueba que están.
  - Comparación fila a fila: alineación, tipo, nivel, mensaje y apartado idénticos; PK, valor y referencia a 1 mm (o a 0,001 en %).
  - Cumplimientos: `r01_N1_cump.txt` y `r15_N9_v60_g2_cump.txt` (al menos las filas de las comprobaciones que tcpMDT lista; P-4).
- **Funciones sueltas:** `F`, `G`, `Rind`, `Amax`, búsqueda en tablas con los puntos de §79; `Split` sobre Eje1 (9 alineaciones, Ω de las curvas).
- **Casos límite:** eje de una recta, de una curva, PK inicial ≥ final (excepción), Vp fuera de tablas, R < 50, clotoide-clotoide, ovoide.
- **`MenuTests`:** entrada cubierta y un botón más.

## Riesgos
- **Hipótesis (D-5):** g entre 690 y 700, Rind del grupo 3, sentido único en rectas independientes (solo «siguiente», sin observar), ovoides (P-3): se declaran.
- **Cumplimientos (D-4):** solo se han visto dos listados de *Cump.Planta*; las filas de comprobaciones que tcpMDT no lista ahí (p. ej. desarrollo mínimo) se omiten igual que él cuando se sepa, y se declaran las dudas.
- **Ejes del dibujo:** el eje cargado del dibujo no guarda los quiebros (060); en un quiebro sin curva no hay alineación nueva (dos rectas seguidas se unen como una recta, P-6).

## Decisiones del plan (a confirmar)
- **P-1, carpeta `Axis/Norm/`** en el núcleo con tres clases (alineaciones, norma, comprobación) y funciones puras por regla; nada de CAD.
- **P-2, correcciones de texto** exactamente las de la lista de arriba (las demás frases quedan como en tcpMDT, sin tildes donde él no las pone: «coordinacion antes del inicio del tramo», «Parámetro superior al máximo»…). *Alternativa:* revisar la ortografía de todos los mensajes.
- **P-3, ovoides** (clotoide entre radios): se cuentan como clotoide de salida de la primera curva y de entrada de la segunda; no se les aplican III.1-III.3 ni el parámetro máximo (R0 ambiguo). Sin oráculo.
- **P-4, cumplimientos:** una fila por alineación y comprobación aplicada que no da error, con el nombre de la comprobación (`<name>` del XML), su apartado, valor y referencia; contrastada solo con los dos listados observados.
- **P-5, intervalo de PK:** se comprueban las alineaciones que se solapan con [PK inicial, PK final] enteras; las rectas máximas «antes/después» se refieren a la primera y última alineación del intervalo. tcpMDT solo se observó con el eje entero.
- **P-6, dos rectas seguidas** (quiebro sin curva, posible en ejes del dibujo): se unen en una alineación con la longitud total. Sin oráculo.
