# Plan 059 — Alineaciones ▸ Cálculo de los tipos restantes

**Spec:** `spec_059.md` (aprobada el 05/12/2026) · **Estado:** aprobado (05/12/2026, «Sí, apruebo»; P-1 a P-6 como se proponen) · **Rama:** `desarrollo_samuel`

## Enfoque
El solucionador de la 006d trabaja con **lugares geométricos**: cada alineación da una recta o una circunferencia, y después `Chain` encadena los elementos con las tangencias y las clotoides. Los tipos nuevos **caben en ese esquema** si cada uno se reduce a un lugar geométrico antes de encadenar:
- La **acoplada** es la circunferencia (o recta, con R 0) tangente en un punto Q **del arco de apoyo**, con el rumbo de ese punto. Como las dos circunferencias son tangentes en Q, `Chain` corta el arco de apoyo justo en Q sin cambios.
- El **enlace** también es una circunferencia tangente en Q, pero aquí Q depende de la longitud libre *s* de la anterior. Se busca *s* para que la móvil siguiente, tangente al final del enlace, también lo sea a la alineación de después.
- La **Móvil Especial** es la otra de las dos circunferencias que ya calcula `SolveMobile`.
- La **Retrogiratoria** es `SolveRotating` hacia atrás.

## Cambios en el núcleo (`src/IMTerra.Core/Axis/`)
- **`AlignmentCodes.Supported`:** pasan a calcularse los 6 tipos.
- **`AlignmentSolver.Missing`** (comprobación previa, [MSG 26]):
  - acopladas sin «Long.(Acoplado)»: «No se ha introducido la longitud de la acoplada»;
  - enlace sin longitud: «No se ha especificado la longitud del enlace.»;
  - retrogiratoria sin punto: «No se ha designado el punto de paso».
- **Orden de cálculo de los lugares** (`ComputeVariableLoci`):
  1. las fijas (como hoy);
  2. giratorias y retrogiratorias;
  3. acopladas y retroacopladas;
  4. enlaces, junto con su móvil;
  5. móviles y móviles especiales.

  Un tipo cuyo apoyo aún no está calculado da su mensaje: por ejemplo, «Acoplada sin solución (la siguiente deberia ser móvil)» si la vecina no es móvil.
- **Giratoria y retrogiratoria con *Distancia* (RF-3):**
  - el centro queda a R + d del punto en lugar de a R; en `SolveRotating`, `disc = (R+d)² − wv²` y la intersección con la circunferencia anterior se hace a R + d;
  - la condición «la giratoria ha perdido el punto de paso» se conserva.
- **`SolveRetroRotating` (RF-2):** la misma construcción con la **siguiente** como apoyo.
  - Se recorre al revés: recta con azimut + π y circunferencia con el lado cambiado.
  - Se elige la solución de arco más corto entre el punto y la tangencia con la siguiente.
  - A1 se calcula con `SolveA` contra la **anterior** si es recta (como A2 en la giratoria) y se avisa si cambia.
- **Acopladas (RF-4)**, con dos ayudas nuevas:
  - `ArcStart(i)`: punto y rumbo donde empieza el arco de la alineación *i*. Es la cadena hasta *i* − 1, con la clotoide de entrada de *i* si la tiene. Se reutiliza `Chain` cortado (`ChainPrefix`).
  - `ArcEnd(i)`: punto y rumbo donde acaba. Es la tangencia con *i* + 1, con las mismas fórmulas que `AddCircle`/`AddLine`.
  - Q y su rumbo, según el tipo:
    - P1: `ArcStart(apoyo)` avanzado Long.(Acoplado) sobre su lugar;
    - P2: P2 del apoyo avanzado Long.(Acoplado);
    - retro P1: P1 del apoyo retrocedido Long.(Acoplado);
    - retro P2: `ArcEnd(apoyo)` retrocedido.
  - Si el avance queda negativo respecto al tramo de apoyo: «La longitud de la acoplada no puede ser negativa».
  - Lugar de la acoplada: centro = Q + R·normal del lado de R (o la recta por Q con ese rumbo si R = 0).
- **Enlace (RF-5):** búsqueda en una dimensión de la longitud *s* de la anterior.
  - Para cada *s*: Q(*s*) desde `ArcStart(anterior)`, el arco rígido del enlace hasta su final E, y el centro de la móvil, igual a E + Rm·normal.
  - La función es la separación de esa circunferencia respecto a la alineación siguiente menos la de tangencia.
  - Se barre *s* en pasos y se refina con bisección en el primer cambio de signo.
  - Fija el lugar del enlace y el de la móvil (que `SolveMobile` ya no recalcula).
  - Si no hay cambio de signo: «Enlace sin solución».
- **Móvil Especial (RF-1, D-5):** `SolveMobile(…, special)` toma la solución que la Móvil descarta.
- **Arcos largos (P-3):**
  - hoy `AddCircle` toma un giro de más de 1,9π como «solape» (arco negativo);
  - la Móvil Especial del oráculo gira 1,905π;
  - el lugar llevará una marca `Long` en la Móvil Especial y en los arcos de apoyo y de la acoplada que la móvil recorte;
  - con ella se admite hasta 2π y el «solape» solo se comprueba en los demás.
- **`PlanAxis.ToNodes` (RF-8, D-3):** un arco de más de 200 gon se escribe como dos nodos iguales (mitad de longitud cada uno). `AxisEje` ya lee dos arcos seguidos del mismo radio. Se comprueba con la ida y vuelta.

## Editor (`AlignmentEditor`, `AlignEditorForm`, `AlignEditorCommands`)
- **Fija 3P (RF-7, D-4):**
  - `Evaluate` deja de convertir la fila en 2P1R; el solucionador ya la convierte por dentro;
  - en la tabla sigue como «Fija 3P»;
  - *Designar P2 <* pide «Seleccione el punto final:» y *Designar P3 <*, «Seleccione un punto de paso:»;
  - la columna X(P3)/Y(P3) es el punto de paso.
- ***Fijar* (RF-9):** ya trabaja con los elementos que produce cada fila (`Owner`), así que vale para los tipos nuevos; se comprueba con una acoplada y un enlace.
- **Sin cambios de columnas:** las que usa cada tipo ya salen habilitadas desde la 058.

## Pruebas (`tests/CoreTests/Alineaciones059Tests.cs`, primero)
- **Oráculos:** se leen los `.EJE` de `ITCP_PRUEBAS25\alineaciones_059\` (nodos y bloque de alineaciones). Si faltan, la prueba lo dice y no falla.
- Para cada uno: `TrySolve(alineaciones, PK 0)`, y sus nodos (`ToNodes`, ya con los arcos partidos) se comparan con los del fichero, nodo a nodo:
  - PK, X, Y a ≤ 5 mm, azimut a ≤ 10⁻³ gon, mismo radio y A a ≤ 10⁻².
  - El recálculo de la giratoria 3 ya difería 3,6 mm en la 058; si algún oráculo no llega, se declara con su valor (P-5).
- **Casos:**
  - `t21` (Móvil Especial);
  - `t31` y `t31_d5`;
  - `t40`, `t40_LA100`, `t40_L100_LA100`, `t41`, `t42` y `t43`;
  - `t50`;
  - `t11` (.ALN: lectura, R deducido 139,866 y ida y vuelta).
- **Mensajes:** acoplada sin móvil, sin longitud y con longitud negativa; enlace sin longitud y sin solución.
- **Arcos largos:** un arco de 381 gon da dos nodos y la ida y vuelta da el mismo eje.
- **Rendimiento:** 100 alineaciones con acopladas y enlaces ≤ 300 ms (RNF de la 058).

## CAD y sonda
- **`ITPRUEBA059`** (`Cad/AlignTypesProbe.cs`), en el dibujo de la sonda:
  - abrir cada oráculo con `AlignEditorFiles.Open`, evaluar y comparar el eje;
  - *Aceptar* uno con acoplada (eje versión 3 con la línea 40 en sus datos) y *Guardar* `.EJE`, que debe dar los dos nodos del arco largo;
  - capturas del editor con la Móvil Especial y la acoplada.
- Sin órdenes, menú ni configuración nuevos. `ITAYUDA` y README: solo el texto de `ITALINCALCULAR` («se calculan los 11 tipos salvo…»).

## Decisiones del plan (aprobadas el 05/12/2026)
- **P-1, todo como lugares geométricos:** sin un solucionador global nuevo. Es lo que encaja con lo observado y con el código de la 006d.
  - *Alternativa:* un sistema de ecuaciones con Newton para todo el eje. Más general, pero más lento de hacer y de probar.
- **P-2, enlace por barrido y bisección** en *s* (de 0 a 10 veces la longitud del tramo vecino), sin derivadas.
- **P-3, arcos largos:** marca `Long` en el lugar en lugar de quitar la comprobación de solape, que protege los casos normales.
- **P-4, retrogiratoria por simetría:** se reutiliza la construcción de la giratoria invirtiendo el recorrido, para no duplicar fórmulas.
- **P-5, tolerancia:** 5 mm como en la 058. Un oráculo que no llegue se acepta solo si el error es del orden del de la giratoria 3 (< 1 cm) y se declara.
- **P-6, Fija 3P en la tabla:** el punto de paso se guarda en X3/Y3 (como ya lee la 058). La conversión a 2P1R ocurre solo dentro del cálculo y al *Fijar*.

## Tareas (borrador para `tasks_059.md`)
- T0: pruebas (oráculos, mensajes, arcos largos, rendimiento).
- T1: `Supported`, `Missing` y el orden de cálculo; Móvil Especial y la marca `Long`.
- T2: *Distancia* y Retrogiratoria.
- T3: `ArcStart`/`ArcEnd` y las acopladas.
- T4: Enlace.
- T5: `ToNodes` con arcos partidos.
- T6: editor (Fija 3P y textos de designación) y ayuda.
- T7: sonda `ITPRUEBA059`.
- T8: comprobación (CoreTests, compilación, sonda, pantalla), validación y commit local.
