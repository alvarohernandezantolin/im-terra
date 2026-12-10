# Plan 062 — Ejes ▸ Utilidades: Distancias, Intersecciones y Convertir a Polilínea

**Spec:** `spec_062.md` (aprobada el 08/12/2026, «Sí, apruebo»; D-1 a D-8 como se proponen) · **Estado:** aprobado (08/12/2026); hecho con reservas (10/12/2026) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`PlanAxis` / `AxisElement` / `AxisQuery` (006, 057-060):** `Elements`, `StartPk`/`EndPk`, `PointAt(s)` con azimut (gon, Norte, horario), `AxisQuery.PointAt(pk)` y `Project(x, y)` (pie, PK y desplazamiento **positivo a la derecha**); `AxisEje.Read/FromDocument` para los `.EJE`.
- **`AxisUnits` / `AxisDimensionService.Clear` (061):** los azimutes medios en los quiebres y el borrado de la acotación de un eje.
- **`ListingTable` + `ListingForm` (009):** la rejilla de solo lectura con Copiar, CSV y tabla en el dibujo (D-2).
- **`AxisService` (CAD):** `IsAxis`, `Load`; `CrossCommands.LoadAxisFile(path)` lee un `.EJE` y le da nombre.
- **`CadUtil`:** `EnsureLayer`, `Msg`; `Prompts.Select`; los cuadros de la 061 (`AxisDimensionForms`) y `AxisDimSettings` como patrón de ajustes en `config.xml`.

## Cambios en el núcleo (`src/IMTerra.Core/Axis/`)
- **`AxisDistances` (nuevo, RF-1):** `Compute(main, secondary, request)` → lista de `DistanceRow` (un par de filas por PK con solución).
  - `DistanceRequest`: PK inicial y final e intervalo del principal, desplazamientos de ambos ejes y el modo (`Principal`/`Secondary`).
  - Punto del principal desplazado: `AxisQuery.PointAt(pk)` + desplazamiento × normal derecha `(cos a, −sin a)`.
  - **Modo Principal:** el punto del secundario desplazado en la **normal** del principal: raíz de `f(t) = (C(t) − P)·T` con `C(t)` el secundario desplazado y `T` la tangente del principal. Se muestrea cada elemento (siempre en los extremos de elemento, para no perder los quiebres) y se afina por **bisección**; los tramos con `f ≡ 0` (rayo coincidente con una recta) aportan sus extremos. Entre varias raíces se toma la más próxima a `P` (ambos sentidos). **Modo Secundario:** el pie de la perpendicular de `P` sobre el secundario desplazado: raíz de `g(t) = (C(t) − P)·T_sec(t)`, la más próxima.
  - Solo cuentan los PK del secundario dentro de su rango; sin raíz no hay fila (§78.1).
  - Distancia con signo = desplazamiento del punto del secundario respecto del principal (modo Principal) o de `P` respecto del secundario (modo Secundario), positivo a la derecha. Acimutes en gon: fila principal − 100 g en modo Principal; **media de los dos acimutes en un quiebre** (tolerancia 1e-5 m sobre el PK del nodo).
- **`AxisIntersections` (nuevo, RF-2, RF-3):** `Between(a, b)` → `AxisCrossing` (X, Y, PK en cada eje); `All(axes)` recorre los pares **en el orden de la lista** (el primero es «Eje 1»).
  - Recta-recta: analítico. Con arcos y clotoides: pares de elementos con cajas solapadas, cuerdas de ≈ 1 m, intersección de cuerdas y afinado con **Newton** sobre `(sA, sB)` (D-3). Se descartan duplicados en los nodos.
  - `Labels(axes, crossings, includeEnds, textHeight, scale)` → `MTEXT` neutros (`AxisLabel`: punto, contenido, altura) con el orden y el contenido de §78.2: «Eje(PK, -)\PEje(PK, -)» por cruce y «Eje(PK, -)» por extremo, con tres decimales y «-» si no hay cota.
- **`AxisToPolyline` (nuevo, RF-4):** `Build(axis, interval)` → lista de vértices `(x, y, bulge)`. Recta: un vértice; **arco:** un tramo con `bulge = −sign(R)·tan(θ/4)` (el radio negativo = giro a izquierdas = bulge positivo, §78.3); **clotoide:** vértices cada `interval` de arco desde su inicio y uno en el final; sin vértices duplicados entre elementos.
- **Ajustes (`config.xml`, D-8):** `AxisUtilSettings` con los valores de los cuadros (PK/intervalos no, solo lo recordable: modo Principal/Secundario, intervalo, desplazamientos, escala, altura, capa, borrar anteriores, incluir extremos, intervalo de clotoides). Lectura tolerante de versiones anteriores.

## CAD (`src/IMTerra`)
- **`Cad/AxisUtilityService.cs` (nuevo):** `ToPolyline(tr, db, id, interval)` (usa `AxisToPolyline`, borra la acotación con `Clear`, erase del eje y crea la `Polyline` con bulges en la capa 0), `DrawIntersections(...)` (los `MTEXT` en la capa elegida, con borrado de los anteriores por datos extendidos `INGEMISUR_TCP` «INTERSECCION») y `LoadFiles(paths)` (`.EJE`; `.SEG` sin soporte: aviso).
- **`Commands/AxisUtilityCommands.cs` (nuevo, RF-5):** `ITEJEDISTANCIAS`, `ITEJEINTERSEC`, `ITEJEAPOLI` con los textos de tcpMDT; *Distancias* usa `Prompts.Select` dos veces y rechaza el mismo eje; los avisos de intervalo no válido (D-6).
- **`UI/AxisUtilityForms.cs` (nuevo):** «Distancias entre Ejes» (campos de §78.1; PK final y los del secundario de solo lectura), «Conjunto de Ejes» (lista Eje/Rasante; *Añadir del dibujo…*, *Añadir ficheros…*, *Borrar Eje…*; rasantes desactivadas), «Interseccion de Ejes» (rejilla con *Localizar*, *Dibujar*, *Dibujar Todo*, *Imprimir* = copiar/CSV) y «Dibujo de Interseccion de Ejes».
- **Menú, cinta y ayuda (RF-6):** `MdtMenuData` (*Distancias entre Ejes*, *Intersecciones entre Ejes…* y *Convertir Eje a Polilínea* → `ITEJEAPOLI`, ya no `~ITSEGAPOLILINEA`), `CommandTable` (panel «Utilidades de ejes», 3 botones), `Plugin.cs` (ayuda) y README.

## Pruebas (`tests/CoreTests/Ejes062Tests.cs`, primero)
- **Ejes de prueba:** A y B como `.EJE` en texto dentro de la prueba (nodos con quiebres); `Eje1.EJE`, `Cruce1.EJE` y `Cruce2.EJE` de `ITCP_PRUEBAS25\ejes_062\`.
- **Lector de volcados:** `dist_*.txt` (celdas separadas por « ; ») e `inter_listado.txt`, `eje2poli_i5_vertices.txt`.
- **Oráculos de §78:**
  - los cuatro `dist_*.txt` por filas (PK a 1 mm, X e Y a 3 mm, acimut a 1e-4 g, distancias a 1 mm), incluidos los quiebres (85,2416) y los rayos coincidentes;
  - `inter_listado.txt`: dos cruces con PK y coordenadas y los 8 `MTEXT` (posición 3 mm, contenido idéntico);
  - `eje2poli_i5_vertices.txt`: 49 vértices a 3 mm y bulges a 1e-6.
- **Casos límite:** sin cruces, ejes iguales, intervalo 0 o negativo, cruce con una curva y con una clotoide (contrastado con una discretización fina independiente), eje con un solo elemento.
- **`MenuTests`:** 3 entradas más cubiertas; panel nuevo en el conteo de botones.
- **Rendimiento:** intersecciones de dos ejes de 200 elementos ≤ 500 ms; distancias cada 10 m en 5 km ≤ 300 ms.

## Sonda (`Cad/AxisUtilityProbe.cs`, `ITPRUEBA062`)
- Con `Run…` y sin cuadros: en un dibujo nuevo crea A y B como polilíneas y las convierte; comprueba que las filas de *Distancias* coinciden con el núcleo sobre los ejes cargados del dibujo; cruces de dos ejes y de ejes con `.EJE` (`Eje1`/`Cruce1`) y dibuja los `MTEXT` (8 con extremos); *Convertir a polilínea* deja una `Polyline` en la capa 0 sin el eje ni su acotación (la acotación 061 se crea antes).
- Cuadros pintados y capturas; menú, cinta y ayuda.

## Riesgos
- **Cruces con curvas y clotoides:** sin oráculo de tcpMDT (solo rectas); se contrasta con una discretización independiente y se declara (D-3).
- **Rayo coincidente y varias raíces:** el criterio «la más próxima, ambos sentidos» sale de dos casos observados; se valida con ellos y se declara.
- **Intervalo 0:** comportamiento de tcpMDT desconocido (D-6).
- **Eje cargado del dibujo sin quiebres** (heredado de la 060): *Distancias* sobre ejes del dibujo puede no dar el acimut medio de tcpMDT en un quiebre; la sonda compara con el núcleo sobre el eje cargado.
- **AutoCAD** no se compila aquí: las fuentes compartidas usan las mismas API que la 060/061.

## Decisiones del plan (a confirmar)
- **P-1, núcleo sin CAD:** distancias, cruces, textos y vértices en `IMTerra.Core`; el CAD solo pide, dibuja y muestra.
- **P-2, raíces por muestreo y bisección** en vez de fórmulas cerradas por tipo de elemento: sirve igual para rectas, arcos, clotoides y desplazamientos. *Alternativa descartada:* intersecciones analíticas con curvas paralelas (las paralelas de clotoides no son clotoides).
- **P-3, `MTEXT`** para los rótulos de intersecciones, como tcpMDT (a diferencia de la acotación de la 061, que usa `TEXT`).
- **P-4, listados** con `ListingForm` (D-2) en lugar de un visor propio.
- **P-5, enlace propio** de los `MTEXT` de intersecciones con datos extendidos `INGEMISUR_TCP` «INTERSECCION», para *Borrar intersecciones anteriores* (no se reconocen los de tcpMDT).
- **P-6, ajustes** en una clase nueva `AxisUtilSettings` en `config.xml`.
- **P-7, `.SEG`:** no se leen (necesitarían rasante); el selector admite `.EJE` y avisa con un `.SEG`.
