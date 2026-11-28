# Tareas 043 — Movimientos de tierras (`ITMOVTIERRAS`), vaciado y fusión de superficies

**Spec:** [`spec_043.md`](spec_043.md) · **Plan:** [`plan_043.md`](plan_043.md) (aprobado 28/11/2026) · **Rama:** `desarrollo_samuel` · Una subtarea = un commit; las pruebas van primero.

## T1 — Techo de taludes (núcleo)
- [x] **T1.1** Prueba y `Earthworks/EarthPolygon.cs` + `SlopeRoof.cs` (convexas, un talud por tipo): validación de la poligonal, facetas planas hacia fuera, `Z(x, y)`, puntos de inflexión. **RF-1.** Hecho cuando: cuadrado y rectángulo coinciden con la fórmula y los **79 contactos** de `Terreno2.SUP` caen sobre el techo a ±0,06 m.
- [x] **T1.2** Prueba y ampliación de `SlopeRoof`: taludes distintos por lado (envolvente de planos), cota por vértice y poligonales **cóncavas** (L y T). **RF-1.** Hecho cuando: con taludes iguales sale lo mismo que T1.1; en L y T el techo es continuo y su corte con un plano horizontal es una polilínea simple.

## T2 — Contacto con el terreno (núcleo)
- [x] **T2.1** Prueba y `Earthworks/EarthContact.cs` `ByExplanada`: intersección facetas-triángulos, anillos de contacto sobre aristas, cruces de la explanada. **RF-2.** Hecho cuando: con `Terreno.SUP` + `Explanada1` a 579,428 el contacto tiene 79 ± 3 vértices, sobre aristas y a la cota del terreno; terreno plano a la cota ⇒ sin talud; todo desmonte ⇒ «La explanada debe intersectar con la cota».
- [x] **T2.2** Prueba y `ByTerreno` (contacto dado, taludes hacia dentro hasta la cota). **RF-3.** Hecho cuando: con `Terreno2.SUP` + `Explanada2` a 575 la explanada resultante queda a 575 en todos sus vértices y dentro del contacto.
- [x] **T2.3** Prueba y las cuatro variantes (solo desmonte o solo terraplén). **RF-4.** Hecho cuando: cada variante toca solo los tramos de su tipo y la suma de las dos equivale al contacto completo.

## T3 — Superficie nueva (núcleo)
- [x] **T3.1** Prueba y `Earthworks/EarthSurface.cs`: edición local del TIN, interior triangulado por facetas, roturas y capas, `SupWriter` con nombre no existente. **RF-5.** Hecho cuando: el exterior conserva todos sus vértices y cotas, la malla pasa `Validate` y el `.SUP` se relee sin errores.
- [x] **T3.2** Pruebas de oráculo: `Terreno2.SUP` (explanada, 579,428) y `Terreno3.SUP` (por terreno, 575). **RF-2, RF-3, RF-5.** Hecho cuando: ΔZ ≤ 0,05 m en 20 000 puntos al azar, volumen ≤ 0,2 % y vértices dentro de ± 5 de los de tcpMDT; `Terreno4` con las dos asignaciones de lado declarado.

- [ ] **T3.3** *(pendiente, declarada en la validación)* Superficie nueva de las variantes solo desmonte / solo terraplén cuando la explanada corta el terreno en parte en desmonte y en parte en terraplén: el borde de la zona modificada = contacto + curva de nivel de la cota dentro de la explanada; líneas de la explanada y de inglete recortadas a esa zona. **RF-4.** Hecho cuando: la variante da la superficie y `desmonte(solo) + terraplén(solo) = ambos`.

## T4 — Volumen (núcleo)
- [x] **T4.1** Prueba y `Earthworks/EarthVolume.cs` y `TargetVolume.cs`: resumen por mallas o TIN exacto y búsqueda por interpolación lineal con tabla. **RF-6, RF-7.** Hecho cuando: 580 → 575 da **579,428 ± 0,005**; volúmenes de celda 1 m ≈ 88 947,6 y 88 453,7 m³; propiedad desmonte↔terraplén al intercambiar.

## T5 — Vaciado y fusión (núcleo)
- [x] **T5.1** Prueba y `Earthworks/SurfaceClip.cs`. **RF-8.** Hecho cuando: interior + exterior suman el total y los vértices nuevos del contorno están sobre la polilínea.
- [x] **T5.2** Prueba y `Earthworks/SurfaceMerge.cs`. **RF-8.** Hecho cuando: vaciar y fundir lo vaciado devuelve el volumen original.

## T6 — CAD
- [x] **T6.1** `Cad/EarthworksService.cs`, `UI/EarthworksSettings.cs` (`AppSettings.Tierras`), vista previa y `ITMOVTIERRAS` con rutina interna. **RF-9.** Hecho cuando: compila (BricsCAD Completa y Mínima) y su rutina interna escribe el `.SUP`, lo suma al conjunto y dibuja las capas.
- [x] **T6.2** `ITSUPVACIAR` e `ITSUPFUSIONAR`. **RF-10.** Hecho cuando: compilan y sus rutinas escriben un `.SUP` nuevo y lo suman al conjunto.
- [x] **T6.3** Panel «Movimientos de tierras», `Plugin.cs`, `ITAYUDA`, README y `MenuTests` (206 botones). **RF-11.** Hecho cuando: los recuentos cuadran.

## T7 — Validación
- [x] **T7.1** Sonda `ITPRUEBATIERRAS` en BricsCAD V25 (Completa). **RF-9 a RF-11.** Hecho cuando: todas las comprobaciones salen correctas; Mínima solo compila.
- [x] **T7.2** `VALIDACION_043.md`, `specs/043-movimientos-de-tierras/` en el repo, filas en `ORDEN.md` y `specs/README.md`, `REGISTRO.md`. **Todos.** Hecho cuando: `CoreTests` solo con los 5 fallos conocidos, sonda correcta y veredicto escrito.
