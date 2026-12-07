# Plan 060 — Ejes ▸ Crear y editar

**Spec:** `spec_060.md` (aprobada el 07/12/2026) · **Estado:** aprobado (07/12/2026, «Sí, apruebo»; P-1 a P-6 como se proponen) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`AxisEdit` (006a):** `Reverse`, `ShiftPk` y `Trim`. Hoy *Reverse* y *Trim* descartan las alineaciones y *Trim* **rechaza cortar dentro de una clotoide**. Los usa `ITSEGEXTRAER`.
- **`PlanAxis` / `AxisElement`:** elementos con `Radius2` (clotoide entre dos radios, 057), `PointAt`, `EndPoint`, `ToNodes` (059, arcos largos en dos nodos), `AxisQuery.Project/PointAt`.
- **`AxisService`:** `Create` (polilínea del eje con sus datos), `Load`, `VerticesOf` (vértices y bulges, clotoides discretizadas) e `IsAxis`.
- **`TraceAxisForm`** (cuadro con Nombre, P.K., Longitud, Velocidad, Categoría y *Exportar*, 057-058) y `TraceUi`.
- **056-057:** `TraceClothoids.CurveClothoidLines` (curva con clotoides asimétricas entre dos rectas) y el cuadro «Edición de Curva» (`TraceCurveForm`). Sirven para *Adaptar a Curva* y *Editar Vértice*.
- **058-059:** `AlignmentEditor`, `AlignmentKind` y el patrón de rejilla (`AlignEditorForm`) para la entrada tabulada.

## Cambios en el núcleo (`src/IMTerra.Core/Axis/`)
- **`AxisEdit.Reverse` (RF-1, D-4):** además de la geometría, invierte las alineaciones: orden inverso, P1 ↔ P2 en las fijas, signo del radio, **A1 ↔ A2** y Giratoria ↔ Retrogiratoria (con las mismas reglas que `AlignmentEditor.Invert` de la 058, que se reutiliza). Móvil y Móvil Especial solo cambian el signo del radio. Acopladas y Enlace: se descartan con aviso (sin oráculo).
- **`AxisEdit.Trim` (RF-1, D-5):** admite cortar dentro de una clotoide (se conserva la A y pasa a clotoide entre dos radios: R1 = A²/L del corte, R2 el del final) y **descarta las alineaciones** con el aviso de siempre.
- **`PlanAxis.ToNodes` y `AxisEje` (RF-5):**
  - si el primer elemento es una clotoide con radio inicial finito, se antepone el **arco de 1 m con ese radio** (PK − 1);
  - el **nodo final** lleva la A y el radio del último elemento solo cuando este es una clotoide cortada (A y radio del original). En los demás casos sigue en 0 (D-9);
  - `AxisEje.Read` ya lee dos arcos seguidos y la clotoide entre radios; se comprueba con una ida y vuelta.
- **`AxisCreate` (nuevo, RF-2):** `Circular(cx, cy, r, ox, oy, startPk, rightHand)` con cuatro elementos de cuarto de vuelta desde el origen.
- **`AxisParallel` (nuevo, RF-1 y RF-9):** a partir de los vértices y bulges de `AxisService.VerticesOf`, desplaza cada vértice por la normal de su rumbo; los bulges se copian tal cual (D-3). El rumbo de un vértice sale de `AxisQuery.PointAt` en su PK (el que ya tiene cada elemento).
- **`AxisEntryTable` (nuevo, RF-3):** filas con PK, X, Y, azimut, radio, parámetro y longitud.
  - Al fijar un campo se recalculan los demás de esa fila y los nodos siguientes (la fila siguiente es siempre el final del tramo).
  - Reglas observadas en §76.3: radio y longitud → arco; parámetro y radio → clotoide con L = A²/R; recta con L; azimut editable solo si el tramo no sigue a una curva o clotoide.
  - Errores: «ERROR: P.K. repetido».
  - Resultado: un `PlanAxis`.
- **`AxisDrawer` (nuevo, RF-4):** acumulador del eje punto a punto con `StartLine/StartArc…`, `AddLine`, `AddArcToPoint`, `AddClothoidEntry`, `AddClothoidExit`, `Undo` y `Build`. Cada alta devuelve los datos del tramo (azimut, radio, parámetro y longitud) para el cuadro «Dibujar Eje»; la geometría de la curva por punto final y la clotoide de entrada/salida usa `AxisClothoid` y `AlignmentGeometry`.
- **`AxisVertexEdit` (nuevo, RF-6):** *Adaptar a Curva* (vértice PI + radio, opcionalmente A de entrada y salida) y *Editar Vértice* (curva y clotoides de un PI) sobre `TraceClothoids.CurveClothoidLines`, con los mensajes de `ejes.msg` («Insertada curva de radio %0.3lf», «ERROR: No puede adaptarse a curva», solape) y el aviso de que se descartan las alineaciones.

## CAD (`src/IMTerra`)
- **Órdenes** (`Commands/AxisCreateCommands.cs`, nuevo; RF-7): `ITEJEDIBUJAR`, `ITEJEENTRADA`, `ITEJECIRCULAR`, `ITEJEPARALELA`, `ITEJEBUSCAR`, `ITEJEPK`, `ITEJEINVERTIR`, `ITEJERECORTAR`, `ITEJECURVA` e `ITEJEEDITAR`.
  - Todas parten de «Seleccione eje/Fichero/Nuevo:» o «Seleccione eje:» y usan `AxisService`; las que cambian un eje del dibujo lo **sustituyen en el sitio** (mismo manejador, como la 058) y ofrecen *Exportar* (D-6).
  - `ITEJEPK` pide «P.K. inicial:»; `ITEJEINVERTIR` no pregunta; `ITEJERECORTAR` abre «Recortar Eje» con los PK propuestos y «<» para designar.
- **Cuadros (`UI/AxisCreateForms.cs`, nuevo):** «Dibujar Eje» (azimut, radio, parámetro, longitud; *No mostrar esta ventana*), «Recortar Eje», «Localizar Eje» (RF-8) y la rejilla de *Entrada de Eje* (`AxisEntryForm`). El cuadro final de los tres comandos de creación es `TraceAxisForm` con *Acotar Eje* deshabilitada hasta la 061.
- **Buscar Eje (RF-8):** recorre los ejes del dibujo con `AxisService.IsAxis`; *Zoom al Eje* selecciona y encuadra la polilínea, *Zoom al P.K.* centra la vista en el punto del PK con el tamaño del radio.
- **Dibujar como Eje Civil (RF-10, D-7):** `Platform/Completa/CivilAxis.cs`, solo BricsCAD.
  - **Se investiga con la sonda**: si hay API .NET para `BsysCvDbAlignment`, se usa; si no, se prueba el comando nativo de BricsCAD Civil con `SendStringToExecute` (los comandos se listan con el puente) y se mide qué se crea.
  - Si ninguna sirve, queda «en parte» con el motivo y se deja el comando preparado para AutoCAD como «no aplicable».
- **Menú, cinta y ayuda (RF-11):** `MdtMenuData` (10 entradas; *Dibujar Eje* deja de apuntar a `ITEJE`), `CommandTable` (un panel «Crear y editar ejes»), `Plugin.cs` y README.

## Pruebas (`tests/CoreTests/Ejes060Tests.cs`, primero)
- **Oráculos de §76** (`ITCP_PRUEBAS25\ejes_060\`, y su texto en la prueba cuando sea corto):
  - `Eje2.EJE` por *Dibujar* (recta 100 m + arco R 50 a (+50, −50)); azimut y longitudes a 1e-6.
  - `t04_entrada.EJE` por la tabla, a 1 mm salvo el redondeo de tcpMDT (D-8).
  - `Circ1.EJE`: 4 arcos, PK, azimuts y R.
  - `paralela_mas20_vertices.txt` frente a `eje1_vertices.txt`: 195 vértices, 6 bulges y desplazamiento 20 m, a 1 mm.
  - `t13` (PK + 1000), `t15` (nodos invertidos a 1 mm y el bloque en orden inverso con P1 ↔ P2, signo del radio, 30 → 31 y A1 ↔ A2) y `t14`/`t14b` (nodos recortados con el arco de 1 m y el nodo final).
- **Casos límite:** recorte con PK fuera de rango o iguales, paralela con desplazamiento 0, «PK repetido», invertir dos veces = el original, clotoide cortada por los dos lados.
- **`MenuTests`:** las 10 entradas.
- **Rendimiento:** paralela de un eje de 200 elementos y entrada de 100 vértices ≤ 300 ms.

## Sonda (`Cad/AxisCreateProbe.cs`, `ITPRUEBA060`)
- Crea, con las `Run…` de los comandos y sin cuadros, un eje por *Dibujar*, otro por la tabla, un círculo, una paralela del `Eje1.EJE` y sus 195 vértices, *Buscar* y *Zoom al P.K.* (`VIEWSIZE`), *Desplazar PK*, *Invertir* y *Recortar* con los PK de §76, y *Adaptar a Curva* y *Editar Vértice* con casos construidos.
- Cuadros pintados y capturas; menú, cinta y ayuda; **Eje Civil** con lo que descubra (D-7).

## Decisiones del plan (aprobadas el 07/12/2026)
- **P-1, reutilizar `AxisEdit`:** se amplía, no se sustituye (lo usa `ITSEGEXTRAER`); el comportamiento antiguo de *Trim* en clotoides (error) pasa a ser el de tcpMDT (corte con arco de 1 m en el `.EJE`).
- **P-2, sustitución en el sitio:** como en la 058, los comandos que cambian un eje lo sustituyen conservando su manejador.
- **P-3, entrada tabulada como lista de nodos:** la tabla guarda la lista de nodos de tcpMDT (PK, X, Y, azimut, radio, parámetro, longitud) y la convierte a `PlanAxis` con la misma regla que `AxisEje`; así se escribe y se lee igual que el `.EJE`.
- **P-4, *Adaptar a Curva* y *Editar Vértice* sin oráculo:** se validan por tangencia y por geometría (el eje resultante es continuo y de la misma longitud tangente), con los mensajes del manual; se declara.
- **P-5, Eje Civil:** se resuelve en la sonda (D-7); no bloquea el resto.
- **P-6, tolerancias:** comparaciones a 1 mm; el redondeo de coordenadas de *Entrada de Eje* de tcpMDT se compara con 5e-4.

## Tareas (borrador para `tasks_060.md`)
- T0: pruebas (oráculos y casos límite).
- T1: `AxisEdit` (invertir con alineaciones, recortar en clotoides) y `ToNodes`/`AxisEje` (arco de 1 m y nodo final).
- T2: `AxisCreate` (circular) y `AxisParallel`.
- T3: `AxisEntryTable`.
- T4: `AxisDrawer`.
- T5: `AxisVertexEdit`.
- T6: órdenes y cuadros del CAD.
- T7: menú, cinta, ayuda y README.
- T8: sonda `ITPRUEBA060` y Eje Civil.
- T9: comprobación (CoreTests, compilación, sonda, pantalla), validación y commit local.
