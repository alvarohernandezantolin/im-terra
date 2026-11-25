# Plan interno 035 — Guitarras definibles

**Estado:** Hecha con reservas (25/11/2026)

## Módulos
Núcleo nuevo `src/IMTerra.Core/Guitar/` (sin CAD) y adaptadores en `src/IMTerra`:

| Módulo | Contenido | RF |
|---|---|---|
| `Guitar/GuitarDefinition.cs` | `GuitarDefinition` (nombre, `Elements`, opciones, escalas, marco), `GuitarElement` (tipo, 1.º/2.º terreno o rasante, altura de fila, decimales, título, color), `GuitarElementType` (enum del alcance) y catálogo con nombre en castellano, orden de dibujo y si aplica a longitudinal, a transversal o a ambos | RF-1 |
| `Guitar/GuitarFile.cs` | `.ITGTR` de texto (ida y vuelta) y plantillas: `simple`, `mdt`, `Doster`, `Dosras`, `colombia`, `chile` (las de catenaria y redes sin sus elementos exclusivos) | RF-2 |
| `Guitar/GtrImport.cs` | Lectura del `.GTR` binario (solo lectura): tamaño `640 + 1096·n`, n en el 636, tipo en el 0, altura en el 4, 2.º en 280/284, escalas 300/308/316/324, nombre; rechazo sin excepción si no cuadra | RF-3, RNF-3 |
| `Guitar/GuitarData.cs` | Entrada de cálculo: marcas (PK o distancia), terrenos, rasantes, `.EJE`/`.PER` opcionales, códigos y numeración | RF-4 |
| `Guitar/GuitarRows.cs` | Un calculador por tipo de elemento: texto de cada marca (formato, signo, vacío) | RF-4 |
| `Guitar/GuitarLayout.cs` | Disposición: filas de abajo arriba, líneas, títulos, textos (vertical u horizontal), control de solapes; resultado como `DrawPrim` de `CrossDraw/DrawPlan.cs` | RF-5 |
| `UI/GuitarSettings.cs`, `UI/PreviewsGuitar.cs`, `Commands/GuitarCommands.cs` | Cuadro «Definición de Guitarras» (`ITGUITARRA`) con vista previa | RF-7, RF-11 |
| `Cad/ProfileDrawer.cs`, `Cad/GradeService.cs` | `ITPERLON` dibuja las filas del layout; el compuesto usa `mdt` con la rasante de 006c | RF-8, RF-10 |
| `CrossDraw/CrossDrawer.cs`, `UI/CrossDrawSettings.cs` | `ITTRADIBUJAR` toma la guitarra del layout; la fija actual pasa a ser una plantilla | RF-6, RF-9 |

## Decisiones
1. **Un solo motor de disposición** (`GuitarLayout`) para longitudinal y transversal; `ProfileDrawer` y `CrossDrawer` solo dibujan sus primitivas. Alternativa descartada: ampliar cada dibujante por separado (duplica reglas y rompe RF-6 en cuanto se añade un elemento). Apoya: spec 034b (`DrawPlan`) ya separa disposición y dibujo.
2. **Compatibilidad con lo actual.** La guitarra por defecto de `ITPERLON` e `ITTRADIBUJAR` se expresa como plantillas (`IMTerra-longitudinal` y `IMTerra-transversal`) que reproducen **exactamente** el dibujo actual. `mdt` y las demás reproducen tcpMDT (oráculo §46) y son **opcionales**: así no cambia nada a quien no elija guitarra. Alternativa descartada: sustituir el dibujo actual por el de tcpMDT (cambia la salida de comandos ya entregados).
3. **Orden de filas:** el del cuadro (arriba abajo) se dibuja como tcpMDT, que pone la primera del cuadro **arriba** (`Pendientes`), con la primera línea a `y` del origen hacia abajo; la guitarra actual de `ITPERLON` (cotas arriba, distancias abajo) se conserva en su plantilla [APP §46].
4. **`.GTR` de solo lectura.** Se importa a `GuitarDefinition` y se guarda como `.ITGTR`; nunca se escribe `.GTR` [spec, decisión 1]. Riesgo: un `.GTR` de otra versión distinto de los ocho; se acota con la validación de tamaño y de tipos.
5. **Rojas:** diferencia rasante − terreno por marca; fila de terraplén si la rasante supera al terreno y de desmonte si queda por debajo; `0.000` en los puntos de cambio de signo y sin texto en el resto [APP §46].
6. **Pendientes:** `i = %P%  d = %D` con `%P` en % a 4 decimales y `%D` la distancia del tramo (3 decimales); horizontales si caben en el tramo y, si no, verticales [APP §46].
7. **Elementos sin oráculo** (kilometraje, curvatura, peraltes, ángulos, sobreanchos, distancia 3D, usuario): fórmulas del manual y casos construidos; cada uno se marca «sin oráculo» en la validación. Elementos que dependen de `.EJE`/`.PER` se ofrecen solo si el dibujo tiene el eje y avisan si falta.

## Riesgos
- **Muchos elementos sin observar** → tolerancia y «sin oráculo» declarados; se piden a Samuel observaciones nuevas si aparece una discrepancia.
- **Reproducir exactamente la guitarra actual** (RF-6) exige guardar su salida previa como referencia antes de tocar `ProfileDrawer` y `CrossDrawer` (T1).
- **Interacción con 006c** (filas añadidas bajo la guitarra, datos extendidos del perfil): el vínculo debe leer las filas de cualquier guitarra → ampliar el XDATA del perfil con la lista de filas y su altura.
- **Tamaño del cuadro** (lista, arriba/abajo, editar): se hace con el mismo estilo de ventana WinForms de `ManualEntryForm` y no se pulsa en vivo (los diálogos bloquean el puente); su lógica va al núcleo y se prueba allí.

## Estrategia de pruebas
| Prueba | Oráculo | RF |
|---|---|---|
| `GuitarFileTests`: ida y vuelta `.ITGTR`, las seis plantillas | casos construidos | RF-2 |
| `GtrImportTests`: los 8 `.GTR` de `Config\es\guitarras` (si existen en el equipo; si no, se omite) | tipos y orden de `formato_GTR.md` §2; ficheros corruptos | RF-3 |
| `GuitarRowsTests`: rojas, pendientes, parciales, distancias, cotas con `Solera` | `solera_mdt.csv` (≤ 0,001 en valores) | RF-4 |
| `GuitarLayoutTests`: posiciones de filas, títulos y textos de `mdt` | `solera_mdt.csv` (≤ 0,01) | RF-5 |
| `GuitarCompatTests`: salida de `ITPERLON`/`ITTRADIBUJAR` con su guitarra por defecto igual a la previa | volcados previos a la 035 | RF-6 |
| Sonda `ITPRUEBAGUIT` en BricsCAD V25 (dibuja con `simple`, `mdt` y la importada de un `.GTR`) | recuento de entidades y textos | RF-7 a RF-10 |
| `MenuTests` | nuevas cuentas del panel | RF-11 |

## Dependencias y formatos
Sin dependencias nuevas. **Formato nuevo:** `.ITGTR` (texto propio; no cambia ninguno existente). Se amplía el XDATA del perfil dibujado con las filas de la guitarra (retrocompatible: sin ellas se lee la guitarra antigua).
