# Tareas 061 — Ejes ▸ Acotar y rotular

**Spec:** `spec_061.md` · **Plan:** `plan_061.md` (aprobado el 08/12/2026, «Sí, apruebo»; P-1 a P-7) · Tests primero; una subtarea cada vez.

## T0 — Pruebas y lector de volcados
- [x] **T0.1** `tests/CoreTests/Ejes061Tests.cs`: lector de volcados (`LINE`, `TEXT`, atributos de `INSERT`, vértices de polilínea) y emparejamiento con tolerancia; pruebas de la acotación por defecto, *Invertir*, PI, escala 500 con nombre y PKs específicos (RF-2). *Hecho cuando* compilan y fallan por no existir el núcleo.
- [x] **T0.2** Pruebas de unidades, cuadros y diagrama (RF-1, RF-3, RF-4).

## T1 — Acotación (núcleo)
- [x] **T1.1** `AxisDimFormat`, `AxisDimOptions` y `DimMarkOptions` (RF-2, RF-5). *Hecho cuando* el formato de PK, R y A coincide con los textos del volcado.
- [x] **T1.2** `AxisDimensioning`: marcas cortas, largas y singulares con sus textos (RF-2). *Hecho cuando* el recuento por defecto es 87 `LINE` y 38 `TEXT` y las posiciones coinciden a 3 mm.
- [x] **T1.3** *Invertir*, PI, PKs específicos, nombre del eje y escala (RF-2). *Hecho cuando* pasan las pruebas de esas variantes.

## T2 — Unidades de curva
- [x] **T2.1** `AxisUnits` (RF-1): unidades, PI, tangentes y números de vértice; las pruebas del eje de `t09b` y de `Eje1`.

## T3 — Cuadros de alineaciones
- [x] **T3.1** `AxisAlignmentTables`: títulos, filas y valores de los tres tipos observados y genérico (RF-3).
- [x] **T3.2** Bloque (`Block(n)`) y colocación de los cuadros (D-1) con los cuatro y seis oráculos.

## T4 — Diagrama de curvatura
- [x] **T4.1** `CurvatureDiagram` (RF-4): línea base, vértices de la polilínea y textos con el oráculo de §77.4.

## T5 — Servicio del CAD
- [x] **T5.1** `Cad/AxisDimensionService.cs`: dibujar y borrar la acotación (enlace por manejador, capas, tipo de línea) (RF-6).
- [x] **T5.2** Bloques `ITCP_VERTICE*` y rotulación; diagrama de curvatura (RF-6).
- [x] **T5.3** Ajustes en `config.xml` (RF-5).

## T6 — Órdenes y cuadros
- [x] **T6.1** `UI/AxisDimensionForms.cs`: «Acotación de ejes», «Marcas de Acotación», «PKs del eje», «Rotular de Alineaciones», «Diagrama de Curvatura» (RF-6, RNF-3).
- [x] **T6.2** `Commands/AxisDimensionCommands.cs`: `ITEJEACOTAR`, `ITEJEDESACOTAR`, `ITEJEROTULAR`, `ITEJECURVATURA` (RF-6).
- [x] **T6.3** Casillas «Acotar Eje» de los cuadros existentes (RF-7).

## T7 — Menú, cinta, ayuda y README
- [x] **T7.1** `MdtMenuData`, `CommandTable` (panel «Acotar y rotular ejes»), `Plugin.cs`, README y `MenuTests` (RF-8).

## T8 — Sonda
- [x] **T8.1** `Cad/AxisDimensionProbe.cs` (`ITPRUEBA061`) con generación de fuentes y comprobación de compilación Completa/Mínima.

## T9 — Comprobación y cierre
- [x] **T9.1** CoreTests, compilación, sonda, pasada en pantalla, `VALIDACION_061.md`, cierre y commit local.
