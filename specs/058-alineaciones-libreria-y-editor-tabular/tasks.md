# Tareas 058 — Alineaciones ▸ Librería y editor tabular

**Plan:** `plan_058.md` (aprobado el 05/12/2026) · Primero las pruebas (T0), después el código.

## T0 — Pruebas del núcleo (`tests/CoreTests/Alineaciones058Tests.cs`) — hecha (RF-1 a RF-4; 6 pruebas, todas bien)
Datos de §74 (`_pruebas\alineaciones_058\`), copiados en la prueba como texto; `Eje1.EJE` de `C:\MDT25_Ejemplos\Ejemplo13\resultados`.
- [x] **`.ALN`:**
  - `tipos_058.ALN` (vacíos con el centinela) y `tipos_valores.ALN`: los 11 tipos con sus campos;
  - ida y vuelta con el mismo texto;
  - tipos nuevos en el bloque del `.EJE` y en los datos del eje (como texto), conservados.
- [x] **Solucionador:**
  - `TrySolve` de `Eje1.EJE` con la alineación de cada elemento;
  - una fila que falla → su índice y su mensaje;
  - tipos no soportados → «Alineación no soportada».
- [x] **Editor:**
  - *Fijar* la giratoria 3 de `Eje1.EJE` → P1 de §74.1 a ≤ 5 mm, y P2 y A2 a ≤ 1 cm (la giratoria es iterativa: las dos versiones de tcpMDT ya difieren 5 mm);
  - *Invertir* dos veces = igual; el eje de fijas invertido = el mismo trazado al revés;
  - *Subir/Bajar/Borrar/Insertar*;
  - *Insertar desde elemento*;
  - *Dibujar* `Eje1.EJE` → 13 elementos de §74.1 (≤ 5 mm);
  - Fija 3P → 2P1R;
  - eje sin alineaciones → fijas y el mismo eje.
- [x] **Librería:**
  - «Vertice» y «Ovoide» → el texto de `libAlin_tcp.ini`;
  - leerlo y dibujar «Vertice» en 420000 / 4168500, Az 100, PK 50 → recta, clotoide y centro del arco de §74.2 y PK 50; 112,329; 138,995;
  - cadena hasta el primer corte;
  - nombres no válidos y repetidos; límite de piezas.
- [x] **Rendimiento:** 100 alineaciones ≤ 300 ms.
- [x] **`MenuTests`:** *Librería de Alineaciones…* = `ITALINLIBRERIA`.

## T1-T2 — Tipos, `.ALN` y `TrySolve` — hechas (RF-1 a RF-3)
- [x] `AlignmentKind` y `AxisAlignment` ampliados; `AlignmentCodes`; `AlignmentLines` con todos los códigos; `AlnFile`.
- [x] `AlignmentSolver.TrySolve` con la alineación de cada elemento; Fija 3P; «Alineación no soportada».
- [x] Datos del eje (`AxisService`): los tipos nuevos como texto de su línea.

## T3-T4 — `AlignmentEditor` y `TraceLibrary` — hechas (RF-3, RF-4)
- [x] Operaciones del editor, *Fijar*, *Invertir*, `FromAxis` y *Dibujar*.
- [x] `TraceLibrary`: formato, validaciones, cadena de un grupo y dibujo.

## T5-T6 — CAD — hechas (RF-5 a RF-8)
- [x] `ITALINCALCULAR` con el editor, *Guardar*, *Dibujar* y *Aceptar* (eje nuevo o sustituido).
- [x] `ITALINLIBRERIA` con sus cuadros, el fichero propio y la importación del de tcpMDT.

## T7 — Menú, cinta, ayuda y sonda — hecha (RF-9; la sonda está escrita, falta ejecutarla)
- [x] `MdtMenuData`, botón, `ITAYUDA` y README.
- [x] `ITPRUEBA058`.

## T8 — Comprobación y cierre — hecha
- [x] `CoreTests` (593 bien; solo los 5 fallos conocidos de `Ejemplo04\topografico.SUP`) y compilación para BricsCAD, Completa y Mínima.
- [x] Sonda `ITPRUEBA058` (con permiso, «Ya puedes»): todo correcto a la primera, 24 comprobaciones. Pasada en pantalla de `ITALINCALCULAR` e `ITALINLIBRERIA`.
- [x] Validación (`VALIDACION_058.md`), documentación y commit local.
