# Tareas 042 — Comparar superficies en perfiles (`ITCOMPARAR`) y superficies del trabajo

**Spec:** [`spec_042.md`](spec_042.md) · **Plan:** [`plan_042.md`](plan_042.md) (aprobado 28/11/2026) · **Rama:** `desarrollo_samuel` · Una subtarea = un commit; las pruebas van primero.

## T1 — Conjunto de superficies (núcleo)
- [x] **T1.1** Prueba y `Compare/SurfaceSet.cs`: modelo, nombres únicos, colores por defecto (3, 13 y la rueda), función, visibilidad y texto (`ToText`/`Parse` con avisos). **RF-1.** Hecho cuando: ida y vuelta del texto, nombres repetidos rechazados y 30 superficies con colores distintos pasan.

## T2 — Muestreo común y ficheros (núcleo)
- [x] **T2.1** Prueba, `Compare/CompareSampling.cs` y `CompareFiles.cs`: perfiles de todas las superficies con los mismos PK, solo los comunes y avisos; nombres `<superficie>_<eje>.TRA` y `.LON`, aviso de repetidos. **RF-2, RF-6.** Hecho cuando: con `topograficoInicial.SUP`, `topograficoFinal.SUP` y `Eje1.EJE` salen 98 PK comunes y los `.TRA` iguales a los de tcpMDT a ≤ 1,5 mm.
- [x] **T2.2** Prueba y `Compare/CompareLine.cs` (eje auxiliar desde una polilínea o dos puntos). **RF-3.** Hecho cuando: una recta, una polilínea con arco y dos puntos dan PK desde 0 con la longitud correcta.

## T3 — Áreas y tablas (núcleo)
- [x] **T3.1** Prueba y `Compare/CompareAreas.cs` (con `CompareTables`): cada superficie contra la de referencia con la regla de la 036, volúmenes por tramo y acumulados, `ListingTable` y CSV. **RF-4, RF-5, RF-9.** Hecho cuando: el par Inicial-Final coincide con `CrossVolumeCalc` y se cumplen las propiedades (idénticas = 0, A→B y B→A intercambian).

## T4 — Dibujo (núcleo)
- [x] **T4.1** Prueba, `DrawKind.Hatch` en `DrawPlan` y `Compare/CompareDraw.cs`: matriz, una polilínea por superficie en su capa y color, `Zt=`, relleno entre el par y leyenda. **RF-8.** Hecho cuando: capas y colores como tcpMDT, 98 perfiles y posiciones a ≤ 0,01; relleno y leyenda con casos construidos.

## T5 — CAD
- [x] **T5.1** `Cad/SurfaceSetService.cs` e `ITSUPCONJUNTO` (cuadro, ajustes y vista previa): conjunto guardado en el dibujo y recargado. **RF-7.** Hecho cuando: compila (BricsCAD Completa y Mínima) y su rutina interna guarda y relee el conjunto.
- [x] **T5.2** `Cad/CompareService.cs` (incluye el `Hatch`) e `ITCOMPARAR` para transversales: designar la línea o dar dos puntos, `.TRA` siempre, tabla y resumen. **RF-8, RF-9.** Hecho cuando: compila y su rutina interna dibuja y escribe los ficheros.
- [x] **T5.3** `ProfileDrawer` con N superficies y el longitudinal en `ITCOMPARAR` (con `.LON`). **RF-8.** Hecho cuando: compila y la rutina dibuja el longitudinal con tres superficies.
- [x] **T5.4** Panel «Superficies del trabajo», `Plugin.cs`, README, `MenuTests` (203 botones) y sonda `ITPRUEBACOMPARAR`. **RF-10.** Hecho cuando: los recuentos cuadran y la sonda de BricsCAD V25 (Completa) da todo correcto; Mínima solo compila.

## T6 — Validación
- [x] **T6.1** `VALIDACION_042.md`, `specs/042-comparar-superficies/` en el repo, filas en `ORDEN.md` y `specs/README.md`, `REGISTRO.md`. **Todos.** Hecho cuando: `CoreTests` solo con los 5 fallos conocidos, sonda correcta y veredicto escrito.
