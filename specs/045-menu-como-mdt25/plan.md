# Plan 045 — Menú de la barra como el de MDT25

**Spec:** [`spec_045.md`](spec.md) · **Estado:** Aprobado con la spec (30/11/2026) · **Rama:** `desarrollo_samuel`

## Módulos
| Módulo | Qué hace | RF |
|---|---|---|
| `Core/Menu/MenuNode.cs` | Nodo del menú: submenú, separador, orden, orden en parte, orden del CAD, pendiente o no aplica; ruta e identificador | 1-4 |
| `Core/Menu/MdtMenu.cs` | El árbol de MDT25 como texto en el código, con la orden de cada entrada; lo interpreta, añade «Propios de IM-Terra» con las órdenes sin asignar y hace el mapa por submenú | 1-5, 8 |
| `Core/MenuCui.cs` | `.cui` de un árbol anidado con separadores: una macro por orden, por orden del CAD y por entrada pendiente | 1-5 |
| `Commands/MenuCommands.cs` | `ITNODISPONIBLE <id>` (explica la entrada) e `ITMENUPENDIENTE` (resumen por submenú) | 4, 8 |
| `Platform/Completa/MenuHost.cs` | Genera el `.cui` desde el árbol | 1 |
| `Cad/MenuProbe.cs` | `ITPRUEBAMENUMDT`: cada orden del menú existe en la DLL (atributos `CommandMethod`) y el grupo está cargado | 6 |

## Decisiones
- **T-1 — El árbol se escribe en el código como texto sangrado**, una línea por entrada con su orden. Se lee y se corrige de un vistazo, y cada spec nueva solo cambia sus líneas. *Descartado:* leer el `.cui` de tcpMDT al arrancar (haría depender IM-Terra de que tcpMDT esté instalado).
- **T-2 — El `.cui` de tcpMDT es el oráculo** de la prueba cuando está instalado: se comparan submenús, textos, orden y separadores.
- **T-3 — Lo no asignado cae solo en «Propios de IM-Terra»**, así ninguna orden puede desaparecer del menú.
- **T-4 — La cinta y `CommandTable` no cambian.** `ITNODISPONIBLE` no es un botón.

## Riesgos
1. Menú muy grande: medir que BricsCAD lo carga sin retraso apreciable.
2. Asignaciones «en parte» que abren un cuadro más general que la entrada de MDT: quedan marcadas en el mapa.
3. Los textos de MDT son de tcpMDT: el repositorio es privado y solo se usan los nombres de menú.

## Pruebas
`CoreTests` (`MenuTests.cs`): interpretación del árbol; oráculo del `.cui` de tcpMDT; las 209 órdenes accesibles y ninguna asignación a una orden inexistente; `.cui` bien formado, referencias que resuelven, separadores y escapado; mapa. BricsCAD V25: sonda `ITPRUEBAMENUMDT` y el menú abierto en pantalla.
