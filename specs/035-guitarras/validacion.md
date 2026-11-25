# Validación de la spec 035

# Validación 035 — Guitarras definibles (25/11/2026)

**Veredicto: cumplida con reservas.** El modelo, el fichero `.ITGTR`, la importación del `.GTR`, el cálculo de filas y la disposición están hechos y reproducen la guitarra `mdt` de tcpMDT 25. `ITPERLON`, la rasante y `ITTRADIBUJAR` pueden usar una guitarra definida, y el cuadro `ITGUITARRA` existe. Con la guitarra por defecto nada cambia. Las reservas están al final.

## Pruebas
- `CoreTests`: 349 comprobaciones correctas; solo fallan los 6 casos conocidos (ficheros de `C:\MDT25_Ejemplos` que faltan y la búsqueda de bloques). 10 pruebas nuevas de guitarras, 5 de ellas frente al volcado de tcpMDT (`_pruebas\guitarras_035\solera_mdt.csv`).
- Compilación: BricsCAD V25 **Completa y Mínima** sin errores. AutoCAD sin compilar ni probar (no hay DLL en este equipo).
- Sonda `ITPRUEBAGUIT` en BricsCAD V25: **13 de 13 correctas** (`guitarra_probe_V25.txt`).

## RF por RF
| RF | Estado | Prueba |
|---|---|---|
| RF-1 modelo y catálogo | ✔ | `TestGuitarModel` |
| RF-2 `.ITGTR` y plantillas | ✔ | `TestGuitarFile`, `TestGuitarResolve` (ida y vuelta de las 8 plantillas, errores) |
| RF-3 importar `.GTR` | ✔ parcial | `TestGtrImport` con los 8 ficheros reales; tipo, orden, 2.º terreno o rasante, alto de fila, escalas y nombre; **decimales, colores y textos no se leen** (declarado) |
| RF-4 filas | ✔ en lo observado | `TestGuitarRowsBasic`, `…RedSlopes` (cotas, distancias, parciales, rojas y pendientes iguales al volcado, ≤ 1,1 mm); `…Others` con casos construidos para el resto |
| RF-5 disposición | ✔ | `TestGuitarLayout`: 7 rayas, 386 marcas, 305 textos de la capa `LINEASEP`, títulos y pendientes con posición y orientación iguales (≤ 2 mm; ≤ 1 en x de las pendientes) |
| RF-6 la guitarra por defecto no cambia | ✔ | `TestGuitarCross` (plan idéntico en transversales); en `ITPERLON` el código anterior no se toca y la sonda lo comprueba |
| RF-7 cuadro `ITGUITARRA` | ✔ lógica, ✘ no pulsado | `TestGuitarEdit`; la ventana compila y abre desde el comando, pero **no se pulsó en vivo** (los diálogos bloquean el puente) |
| RF-8 `ITPERLON` y rasante | ✔ con reservas | sonda: `mdt` dibuja las filas de terreno; la rasante añade pendientes, rasante y rojas; `TestGuitarGrade` |
| RF-9 `ITTRADIBUJAR` | ✔ | `TestGuitarCross`, sonda con la guitarra `simple` |
| RF-10 datos del perfil | ✔ | el terreno guarda las filas necesarias; la rasante escribe debajo (sonda) |
| RF-11 cinta, ayuda y README | ✔ | panel «Perfiles» de 4 botones (164 en total), `ITAYUDA`, README, `MenuTests` |

## Reglas deducidas del volcado de tcpMDT
Anotadas en `REGISTRO.md` y en `Funciones_probadas.md` §46: orden y alto de las filas, geometría de rayas, marcas y textos (todo 1 a la izquierda de la distancia), parciales con `0.000` inicial y fusión a 1,5 mm, una roja por marca (terraplén si rasante > terreno), pendientes de las rectas entre vértices y no de la curva, alto de fila = 2 × el `double` del `.GTR`.

## Reservas
1. **Sin oráculo:** `Doster`, `Dosras`, `simple`, kilometraje, curvatura, peraltes, ángulos, sobreanchos, distancia 3D, usuario y parámetros (casos construidos). `Doster` y `Dosras` solo se comprobaron en la importación y en la disposición de transversales.
2. **Orientación del texto de pendiente** (horizontal o vertical): regla supuesta con seis casos (tramo ≥ 3 anchos de texto → horizontal). Posición horizontal de esos textos: ≤ 1 unidad de diferencia en x.
3. **Perfil compuesto:** las filas de rasante van debajo de las de terreno, no intercaladas como en `mdt`. Los elementos de eje (curvatura, peraltes, ángulos de giro, sobreanchos) se calculan en el núcleo pero **no se dibujan** todavía en el perfil.
4. **`.GTR`:** solo lectura de lo legible; si otra versión de tcpMDT cambia el formato, se rechaza por tamaño.
5. **Ventana `ITGUITARRA` sin pulsar**; la guitarra elegida no se guarda en el estilo `.ITTDB`.
6. **AutoCAD** sin probar; la geometría de tcpMDT de `ITPERLON` con guitarra definida (filas de 16 unidades) no coincide con la de la guitarra de siempre.
7. **Fuera de alcance, como se acordó:** Apoyos, Altura libre, Tramos, Intersección con viales, Dibujar en fases.
