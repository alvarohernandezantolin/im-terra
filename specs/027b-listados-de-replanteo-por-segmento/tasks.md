# Tareas 027b — Listados de replanteo por segmento

**Spec:** [`spec_027b.md`](spec.md) · **Plan:** [`plan_027b.md`](plan.md) (aprobado 30/11/2026) · **Rama:** `desarrollo_samuel` · Una subtarea = un commit; las pruebas van primero.

## T1 — PK del listado y salidas
- [x] **T1.1** Prueba y `Staking/SegmentStations.cs`. **RF-1.** Hecho cuando: desde `firme.EJE` salen los 65 PK de `lineas_todo.txt` sin repetidos, con los singulares marcados; intervalo en curva, PKs adicionales y errores.
- [x] **T1.2** Prueba y tipos de tabla «líneas» y «plataforma» en `StakeTable`/`StakeListing`. **RF-9, RF-10.** Hecho cuando: el texto de una fila coincide carácter a carácter con una de `lineas_todo.txt` y de `cunetas_ambos.txt` (salvo la pendiente), y hay `ListingTable`, CSV, `.PUN` y lecturas de bases.

## T2 — Transversales
- [x] **T2.1** Prueba y `Staking/TraStakeout.cs`. **RF-8.** Hecho cuando: las 1 339 filas distintas de `transversales_mdt.txt` (1 505 con las que repite tcpMDT) coinciden a ≤ 0,001.

## T3 — Líneas de la sección
- [x] **T3.1** Prueba y `Staking/SectionLines.cs`. **RF-2, RF-6.** Hecho cuando: en el PK 0 de Ejemplo10 salen `CPT, Cun, (fondo), PF, Carril 1, Eje, Carril 1, PF, CPT` con sus lados; secciones sintéticas con bermas, sin cuneta, talud que no llega y muro.
- [x] **T3.2** Prueba y `Staking/SegmentListing.cs` (Líneas, Taludes, Cunetas). **RF-3, RF-5, RF-6.** Hecho cuando: con los perfiles de tcpMDT coinciden 474, 126 y 91 filas a ≤ 0,003 y no sobra ninguna en los PK comunes.
- [x] **T3.3** Prueba y Plataformas y Cotas. **RF-4, RF-5.** Hecho cuando: coinciden las filas de `platafor_list.txt` (X, Y, cotas y pendiente salvo el eje) y la tabla de cotas tiene las columnas y huecos de §57.

## T4 — Capas, segmento propio y rendimiento
- [x] **T4.1** Prueba y `Staking/LayerListing.cs`. **RF-7.** Hecho cuando: las filas de `capas_mezcla.txt` (PK ≤ 505) coinciden a ≤ 0,003; capas inferiores, fuera de la plataforma y `PSing`.
- [x] **T4.2** Prueba de la ruta desde un segmento propio, con bases, y rendimiento. **RF-9, RNF-2, RNF-3.** Hecho cuando: las cotas son las del perfil de la 038 y 20 km cada 10 m salen en ≤ 10 s.

## T5 — CAD
- [x] **T5.1** `Commands/SegmentStakeCommands.cs`, `UI/SegmentStakeSettings.cs`, `UI/PreviewsSegmentStake.cs`. **RF-11.** Hecho cuando: compila en BricsCAD Completa y Mínima.
- [x] **T5.2** Panel, ayuda, README, `MenuTests` (209 botones) y sonda `ITPRUEBAREPSEG`. **RF-12.** Hecho cuando: `MenuTests` pasa y la sonda de BricsCAD V25 da todo correcto.

## T6 — Validación
- [x] **T6.1** `VALIDACION_027b.md`, copia en `im-terra/specs/`, filas en `ORDEN.md` y `specs/README.md`, `REGISTRO.md`. **Todos.** Hecho cuando: `CoreTests` solo con los 5 fallos conocidos, sonda correcta y veredicto escrito.
