# Formato `.SUP` (superficie triangulada de el programa de referencia)

Descripción propia del formato, deducida del análisis de ficheros generados por el programa de referencia y comprobada abriendo en el programa de referencia los
ficheros que escribe IM-Terra. La lee `SupFile` (`Read` devuelve un `Tin`; `ReadMesh` conserva la topología) y la escribe
`SupWriter`. Todos los enteros son de 32 bits y los reales de 64 bits, en *little endian*.

## Estructura

| Zona | Contenido |
|---|---|
| Cabecera, 208 bytes | Longitud de cabecera (208), firma `SUP\0` en el byte 4, **tres ranuras de nombre de 44 bytes** en los bytes 16, 60 y 104 (superficie `SUP-<nombre>`, capa del contorno, capa de las islas), y los campos de la tabla siguiente |
| Tabla de capas | Por cada capa: longitud del nombre, nombre, un cero y el color. Primero las capas de roturas y después las de curvas de nivel |
| Vértices | Número de vértices y, por cada uno, X, Y y Z |
| Aristas | Un `1`, el número de aristas y, por cada una, un registro de 46 bytes |
| Cola | Un `1`, el número de vértices y, por cada vértice, tres enteros |

**Campos de la cabecera.** Byte 136 = 141 y byte 140 = 1 (constantes) · byte 160 = longitud máxima de arista con la que se creó la
superficie (real) · byte 168 = 4 · byte 172 = número de capas de roturas · byte 176 = número de capas de curvas de nivel · byte 184 =
número de vértices · byte 188 = número de triángulos al crearla · bytes 192 y 200 = 1·10⁻⁶ (tolerancias). El resto de la cabecera
no hace falta: IM-Terra lo escribe a cero y el programa de referencia abre el fichero igualmente.

## Aristas y triángulos

Cada registro de arista guarda: los dos vértices `A` y `B`, cuatro índices de arista `e1…e4` y 22 bytes de marca. A cada lado de la
arista hay, como máximo, un triángulo:

- **Lado 1:** triángulo `(A, B, C)` en sentido antihorario; `e1` es la arista `B–C` y `e2` la arista `C–A`.
- **Lado 2:** triángulo `(B, A, D)` en sentido antihorario; `e3` es la arista `A–D` y `e4` la arista `D–B`.
- Un lado sin triángulo (arista del borde de la superficie) lleva `−1, −1`.

Con un único contorno se cumple `aristas = vértices + triángulos − 1`.

**Marca de la arista.** El primer entero vale `0` (arista normal) o `4` (arista de línea de rotura); el resto de la marca no tiene
significado conocido (basura de memoria o el identificador de la entidad de origen) y **no indica la capa de la arista**. En los
ficheros de el programa de referencia la marca y el número de triángulos de la cabecera significan otra cosa y no se usan.

**Cola por vértice.** Por cada vértice: el número de aristas que llegan a él, el índice de una de ellas (la primera en orden de
aristas) y `−1`.

## Lo que hace IM-Terra

- **Lectura** (`SupFile.ReadMesh`): comprueba firma, longitudes y tamaño total (los ficheros truncados o dañados dan un error con el
  motivo, sin superficie parcial), reconstruye los triángulos y marca como rotura las aristas con indicador 4 (solo en la variante de
  el programa de referencia). Una superficie con triángulos solapados o invertidos (hay soleras reales con vértices a 1 mm entre sí) se lee con
  `SupFile.Read` pero no se carga como malla editable.
- **Escritura** (`SupWriter`): antes de escribir comprueba la malla (triángulos antihorarios, vecinos coherentes, vértices usados,
  relación de Euler) y no escribe nada si no es válida; escribe en un fichero temporal y lo renombra, y no sobrescribe un fichero
  existente si no se pide.
- **Cruces de roturas:** a diferencia de el programa de referencia (que no inserta ningún vértice ni avisa), IM-Terra inserta un vértice en cada
  cruce con la media de las cotas de las dos roturas y lo avisa.

## Comprobaciones

`tests/CoreTests/Surface*Tests.cs`: bytes escritos frente a este formato (cabecera, capas, vértices, aristas, cola), ida y vuelta sin
pérdida de los `.SUP` de ejemplo, errores de lectura y escritura. Además, se abrió en el programa de referencia el resultado de escribir tres
superficies (101 puntos, el mismo conjunto con dos roturas cruzadas y una superficie de 742 vértices) y *Información* dio los
triángulos, vértices, perímetros, superficies y cotas esperados.
