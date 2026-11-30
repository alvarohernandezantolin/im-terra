# Validación — Spec 045: el menú «IM-Terra» de la barra, como el de MDT25

**Fecha:** 30/11/2026 · **Spec:** [`spec_045.md`](spec.md) · **Rama:** `desarrollo_samuel`
**Veredicto: cumplida con reservas.** El menú tiene los **25 submenús, las 639 entradas y los separadores** del menú MDT25: el árbol coincide línea a línea (926) con `mdtV250-BC.cui`. Las 210 órdenes distintas que lanza existen en la DLL instalada.

## Resultados
- `CoreTests`: **490 correctas** y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`). Prueba nueva «Menú: el de la barra como el de MDT25 (spec 045)» (con el `.cui` de tcpMDT como oráculo) y `TestMenuCui` adaptada al árbol anidado.
- BricsCAD V25 con la versión **instalada y cargada sola**: `ITPRUEBAMENUMDT` (`menu_probe_045.txt`) todo correcto: 250 órdenes registradas, **ninguna de las 545 macros lanza una orden desconocida**, `.cui` de esta versión y 330 avisos.
- En pantalla: el menú raíz y *Superficies* se ven como en MDT25; *Borrar Superficie… (pendiente)* explica qué es y dónde está; *Información…* lanza `ITSUPINFO`.
- Compila BricsCAD **Completa** y **Mínima**.

## RF por RF
| RF | Resultado |
|---|---|
| RF-1 | Mismos submenús, textos, orden y separadores (oráculo) — correcto. *Acerca de* nombra a IM-Terra |
| RF-2 | Cada entrada cubierta lanza su orden; la prueba comprueba que todas existen en la tabla — correcto con reservas (reserva 1) |
| RF-3 | Editar, Mover, Borrar, Borrar Eje y Rasante, Deshacer y Renombrar Capas lanzan la orden del CAD — correcto |
| RF-4 | «(pendiente)» y «(no aplica)» con `ITNODISPONIBLE` — correcto |
| RF-5 | «Propios de IM-Terra» con lo que MDT no tiene; las 209 órdenes accesibles — correcto |
| RF-6 | Sonda: ninguna orden desconocida — correcto |
| RF-7 | La cinta no cambia — correcto |
| RF-8 | `ITMENUPENDIENTE` y `ITMENUPENDIENTE` — correcto |
| RNF-1, RNF-2 | Árbol y `.cui` en el núcleo; menú de 337 KB que BricsCAD carga al arrancar — correcto (no se midió el tiempo) |

## Cobertura que muestra el menú (entradas, no funciones distintas)
| Hechas | En parte | Del CAD | No aplican | Pendientes | Total |
|---:|---:|---:|---:|---:|---:|
| 239 | 63 | 7 | 37 | 293 | 639 |

Varias entradas comparten orden (por ejemplo, las nueve de editar la superficie abren `ITSUPEDITAR`).

## Reservas
1. **La asignación de cada entrada** sale de la auditoría del 28/11 y de las specs 042-044 y 027b; **no se ha ejecutado cada una** contra tcpMDT. «Hecha» significa que hay una orden que cubre la función, no que su cuadro sea igual.
2. Las entradas que comparten orden abren el **mismo cuadro** sin preseleccionar la opción (p. ej. los listados de `ITREPSEGMENTO` o los modos de `ITMOVTIERRAS`): hay que elegirla.
3. En pantalla solo se recorrieron el menú raíz y *Superficies*.
4. AutoCAD no tiene este menú.

## Además (a petición de Samuel, el mismo día)
- BricsCAD **carga la versión en desarrollo al arrancar**: `deploy\bricscad\actualizar-desarrollo.ps1` compila e instala con `instalar-bricscad.ps1` (`on_start.lsp`). No hay gancho de Git: el sistema de permisos denegó activarlo; el script se ejecuta tras cada cambio.
- Se restauró `FILEDIA` a 1: las pruebas anteriores lo habían dejado a 0 y los selectores de fichero no se abrían.
