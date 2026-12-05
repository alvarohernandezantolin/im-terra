# Tareas 056 — Alineaciones ▸ Dibujo de elementos

**Plan:** `plan_056.md` (aprobado el 05/12/2026) · Primero las pruebas (T0), después el código.

## T0 — Pruebas del núcleo (`tests/CoreTests/Alineaciones056Tests.cs`) — hecha (RF-1 a RF-12)
Datos de entrada sacados de `_pruebas\alineaciones_056\volcado.txt` (§72), sin ficheros: coordenadas escritas en la prueba.

- [x] **Elemento:**
  - recta, curva y clotoide 0 ↔ R iguales a `AxisElement` (entrada y salida);
  - clotoide general R1 ↔ R2 con punto, azimut y curvatura continuos;
  - `Reversed()` dos veces = el original;
  - `Sample(1)` con 33/37/51 vértices para L 32/36/49,19.
- [x] **Aislados:**
  - recta X 420300, Y 4173000, Az 50, L 100 → F 420370,711 / 4173070,711;
  - curva Az 0, R 50, L 40 → arco y azimut de salida 50,929582;
  - clotoide Az 100, Re 0, Rs 100, A 60 → L 36, azimut de salida 111,459156;
  - *Invertir* → origen 420535,884 / 4172997,845, Az 311,459156, Re −100, Rs 0.
- [x] **Detalles:**
  - curva: Te, Ts, O, V, B, TeV 21,140, VB 4,285, D 40, C 38,942, C/2 19,471, BM 3,947, Ac 50,929582, Av 149,070418, Atc 25,464791;
  - clotoide: Ts, V, X 35,884, Y 2,155, X0 17,981, Y0 100,539, TC 12,037, TL 24,041, Tau 11,459156, incR 0,539.
- [x] **Por puntos:**
  - tres puntos horario y antihorario → `ARC` de §72 (centro 420050 / 4167947,5, R 72,5, ángulos 0,80978 a 2,33181; y su simétrico);
  - alineados → error;
  - origen y centro → R 50, desde el origen por el camino más corto (D-6).
- [x] **Curva tangente a dos rectas** (L1 420000 → 420100, L2 a 50 gon): R/L/C/T/F/P → radios 50, 63,662, 52,263, 60,355, 65,685 y 135,327, con los recortes de §72 (79,289; 73,630; 78,352; 75,000; 72,792; 43,946). Rectas paralelas → error.
- [x] **Curva entre dos curvas** (R 40, curvas de R 30 de §72): las soluciones son tangentes (0,001 m) y la automática tiene el centro a 70 de cada curva.
- [x] **Recta entre curvas** (R 30 y R 30, picks arriba): recta 420050 / 4168630 → 420250 / 4168630 y arcos recortados en π/2.
- [x] **C-C-C** (R 50, A 40/40): L 32, recta 1 recortada en 420062,9916 y recta 2 desde 420126,1689 / 4170226,1689.
- [x] **C-C** (R 50): A 44,311 y recta 1 recortada en 420059,2255.
- [x] **C-R-C** (R 30 y R 40, A 25/30): recta 420058,8435 / 4170831,0774 → 420236,7822 / 4170839,9191.
- [x] **C-C entre curvas** (R 30 y R 40): tangencia y curvatura 0 entre las dos (a 0,001). Lo de tcpMDT (A 55,516 / 74,021) se informa, pero no se exige (D-4).
- [x] **Clotoide entre dos curvas** (R 100 y R 50 con holgura 1) → A 70,137 y origen 420197,0146 / 4172724,2520.
- [x] **Tangente a recta y curva** (retranqueo 1, R 50) → A 41,661 y recta recortada en 420132,7131.
- [x] **Tangente a recta y punto** → Rs −33,898 y A 47,293, terminando en el punto.
- [x] **Errores:** curvas concéntricas, círculos que se cortan (C-R-C), curvas que no están una dentro de otra, punto detrás de la recta.
- [x] **Encadenamiento:** PK desde 0 acumulado y sin *Modificar* solo los nuevos.
- [x] **Rendimiento:** ≤ 50 ms por construcción.
- [x] **`MenuTests`:** las 15 entradas con su orden.

## T1 — `TraceElement`, `TraceDetails` y `TraceBuild` — hecha (RF-1 a RF-4, RF-12)
- [x] Clotoide general con la clotoide base desde curvatura 0.
- [x] Validaciones de RF-3 con los mensajes de `alin.msg`.

## T2 — `TraceRef`, `TraceCurves` y `TraceFit` — hecha (RF-5 a RF-7, RF-11)
- [x] Referencias (recta o arco tal como está dibujado, pick y sentido preferido).
- [x] Recorte y prolongación.
- [x] Puntuación de las soluciones (D-4).
- [x] Cadena con PK.

## T3 — `TraceClothoids` — hecha (RF-8 a RF-10)
- [x] C-C-C, C-C, C-R-C, C-C entre curvas, entre dos curvas, tangente a recta y curva, y tangente a recta y punto.
- [x] Bisección con límites.

## T4 — `Cad/TraceService.cs` — hecha (RF-13, RF-17, RF-18; sin probar en el CAD)
- [x] Dibujar `LINE`/`ARC`/`LWPOLYLINE` con capa y colores.
- [x] Datos `ALIN` con manejadores 1005.
- [x] Leer propios, tcpMDT (`MDT`) y sueltos.
- [x] Aplicar en una transacción. Al tocar un elemento de tcpMDT, quitar su XDATA `MDT` (P-5).

## T5 — `Commands/TraceCommands.cs` — hecha (RF-14; sin probar en el CAD)
- [x] 14 órdenes y la paleta, con `Run…` internos.
- [x] Palabras clave y valores recordados (P-6).

## T6 — `UI/TraceForms.cs`, `UI/TraceSettings.cs` y `UI/PreviewsTrace.cs` — hecha (RF-15, RF-16; sin probar en el CAD)
- [x] Cuadros en bucle (P-4).
- [x] *Detalles*, `cur2cur`, paleta, configuración y vistas previas.

## T7 — Menú, cinta, ayuda, README y sonda `ITPRUEBA056` — hecha (RF-19)
- [x] `MdtMenuData`: las 15 entradas con su orden; `MenuTests` (304 hechas, 40 en parte, 251 pendientes).
- [x] Panel «Dibujar alineaciones» de la cinta (15 botones, glifos ya usados en `CommandTable`), `ITAYUDA` y README.
- [x] `Cad/TraceProbe.cs` escrita y compilada (BricsCAD V25); falta lanzarla (T8).
- Nota: `ITALINCURVA3P` pasa a `ITALINCURVATRESP` (las órdenes no llevan cifras: lo comprueba `MenuTests`).

## T8 — Sonda en BricsCAD V25, pasada en pantalla (con aviso), validación y cierre — hecha
- [x] Sonda `ITPRUEBA056`: todo correcto en la segunda pasada (la primera encontró que las referencias no cambiaban de capa: corregido).
- [x] Pasada en pantalla: curva tangente (flecha, un solo `U`), cuadro de 4 soluciones, paleta y configuración, clotoide aislada (recálculo, *Invertir*, *Detalles*, *Aplicar*, «<»), C-C-C y tangente a recta y punto con una designación no válida.
- [x] `VALIDACION_056.md`: cumplida con reservas.
