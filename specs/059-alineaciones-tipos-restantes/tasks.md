# Tareas 059 — Alineaciones ▸ Cálculo de los tipos restantes

**Plan:** `plan_059.md` (aprobado el 05/12/2026) · Primero las pruebas (T0), después el código.

## T0 — Pruebas (`tests/CoreTests/Alineaciones059Tests.cs`) — hecha (5 pruebas, todas bien)
- [x] Oráculos de §75 (`ITCP_PRUEBAS25\alineaciones_059\`): `TrySolve` de cada `.EJE` y nodos que construye cada tipo nuevo a ≤ 2 mm (retrogiratoria ≤ 1 cm) y el eje entero a ≤ 3 cm y 0,011 gon, lo que varía el propio tcpMDT (P-5: ver REGISTRO) (RF-1 a RF-5).
- [x] `t11_fija3p.ALN`: lectura, R deducido e ida y vuelta (RF-7).
- [x] Mensajes de acopladas y enlace (RF-4, RF-5).
- [x] Arcos de más de 200 gon en dos nodos e ida y vuelta (RF-8).
- [x] Rendimiento: 100 alineaciones ≤ 300 ms.

## T1 — `Supported`, `Missing`, orden de cálculo, Móvil Especial y marca `Long` (RF-1) — hecha
## T2 — *Distancia* y Retrogiratoria (RF-2, RF-3) — hecha
## T3 — `ArcStart`/`ArcEnd` y acopladas (RF-4) — hecha
## T4 — Enlace (RF-5) — hecha
## T5 — `ToNodes` con arcos partidos (RF-8) — hecha
## T6 — Editor: Fija 3P y textos de designación; ayuda y README (RF-7, RF-9) — hecha
## T7 — Sonda `ITPRUEBA059` — hecha (`Cad/AlignTypesProbe.cs`)
## T8 — Comprobación y cierre — hecha
- [x] `CoreTests` (598 bien; solo los 5 fallos conocidos de `Ejemplo04	opografico.SUP`) y compilación para BricsCAD, Completa y Mínima.
- [x] Sonda `ITPRUEBA059` («Ya puedes»): todo correcto (18). Pasada en pantalla: Móvil Especial, Fija 3P con sus tres puntos y *Aceptar*; arreglados la Fija 3P que volvía como 2P1R y la precisión de su radio.
- [x] Validación (`VALIDACION_059.md`), documentación y commit local.
