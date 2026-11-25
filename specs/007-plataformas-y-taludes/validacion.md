# Validación de la spec 007

# Validación — Spec 007: Plataformas y taludes (sección tipo, terreno modificado y superficie de proyecto)

**Fecha:** 23/11/2026 · **Spec:** [`spec_007.md`](spec_007.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `d682b85`, `426083f`, T4, T5, `ec2a0f2`, `71dbb35` y el de la sonda con la vista previa)
**Veredicto: spec cumplida con reservas.** El cálculo reproduce los **92 PK de `modif_firme_rasante.TRA` y los 92 de `modif_tierra_rasante.TRA`** de tcpMDT 25 (Solera) con puntos y códigos idénticos y una diferencia máxima de **4,9 mm** (límite de la spec: 5 mm). Las reservas están al final: entradas solo por polilíneas y superficie actual, sin cunetas, sin tabla de taludes observada en tcpMDT.

## Resultados de las pruebas
- `CoreTests`: **265 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno nuevo). Pruebas nuevas `Secciones: …`: lectura del oráculo, lista de PK, peralte y sobreancho, plataforma, subrasante y pie de firme, taludes y casos especiales, sección de todos los PK sobre una superficie, `.TRA` + líneas + superficie (recta y curva), sección tipo como texto y el terreno modificado de Solera frente a tcpMDT.
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores. AutoCAD no está instalado en este equipo: no compilado contra sus DLL.
- BricsCAD V25.2: **`ITPRUEBASEC` (11 comprobaciones correctas)**, incluida la vista previa de los dos niveles dibujada a PNG.
- Rendimiento (RNF-2): 5 001 transversales de un eje de 5 km a 1 m en **15 ms** sobre un plano de 2 triángulos (no se midió con un terreno de 100 000 puntos).

## Oráculo (RF-7)
| Fichero de tcpMDT | PK | Puntos | PK correctos | Diferencia máxima |
|---|---|---|---|---|
| `modif_firme_rasante.TRA` (nivel Firme) | 92 | 1 011 | 92 | 4,9 mm |
| `modif_tierra_rasante.TRA` (nivel Tierra) | 92 | 1 011 | 92 | 4,9 mm |

La diferencia máxima está en el punto `100` (final del terreno) de los PK en que el terreno acaba antes del pie de firme (PK 5): tcpMDT lo pone 5 mm más lejos que nuestro corte de la superficie (≈ 2 mm en desplazamiento). Está dentro de la tolerancia pero sin margen.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Sección tipo (vectores por lado, firme, subrasante, tablas) y `Validate()` | `SectionText` (texto editable) y `TypicalSection.Validate()`; rechaza vectores, tablas y secciones no válidas; ida y vuelta del texto |
| RF-2 | Peralte y sobreancho por PK y lado | `.PER` y `.SOB` interpolados linealmente; bombeo fijo sin `.PER`; **pasado el último PK del `.PER` la plataforma es plana (0 %)**, como en tcpMDT (PK 355-358) |
| RF-3 | Plataforma de un PK | Códigos 0, 30, 45, 48; sobreancho sumado al último carril; simetría |
| RF-4 | Subrasante y pie de firme (80) | **La subrasante sube o baja hacia fuera con el signo del peralte (±4 %), no siempre −4 %** (deducido del oráculo; el modelo de la spec lo suponía fijo). Nivel Tierra contra su oráculo |
| RF-5 | Talud de desmonte (139) y terraplén (119), tabla por altura | Oráculo y casos analíticos; la tabla por altura elige la fila por la altura del talud (iterado) con la prueba «0:0.5; 3:1» |
| RF-6 | Casos especiales y avisos | Terreno que acaba antes del pie (`80,99` y `100`), pie sobre el terreno (`80,139`, `80,119`), talud que no corta, sin terreno: avisos con PK y lado |
| RF-7 | Sección de proyecto de todos los PK | `SectionPks` (múltiplos del intervalo + inicios de elemento + final; 86 PK sin repetidos) y `SectionProject.SolveAll`; plano inclinado con transición de terraplén a desmonte |
| RF-8 | `.TRA`, líneas por código y superficie | `.TRA` de ida y vuelta (0,5 mm), líneas 3D por código y lado, superficie por bandas (`Tin`) en recta y curva |
| RF-9 | 4 comandos con cuadro, vista previa, cinta, menú, `ITAYUDA`, README | Panel «Secciones» (113 botones en `MenuTests`); vista previa dibujada en BricsCAD; los comandos con la sonda. **Los cuadros no se abrieron a mano** |
| RF-10 | Entradas y ajustes | Eje y rasante por polilínea designada, terreno = superficie actual, `.PER` y `.SOB` opcionales; opciones en `config.xml` (`Sections`). **La sección escrita en `config.xml` no se comprobó en vivo** |
| RF-11 | Mensajes y resumen de avisos | Resumen de los primeros 6 avisos y cuántos más; PK fuera de la rasante, sin superficie, vector no válido, sin fichero, no sobrescribir |

## Hallazgos y reservas
- **Entradas reducidas (RF-10):** solo se aceptan el eje y la rasante como polilíneas de IM-Terra y el terreno como superficie actual. **No se leen `.EJE`, `.RAS` ni un `.TRA` como terreno** (los ficheros se importan antes al dibujo, p. ej. con `ITRASIMPORTAR` para la rasante).
- **Cunetas:** no observadas en tcpMDT; el modelo no las lleva (la spec las dejaba opcionales).
- **Taludes por altura:** tcpMDT no se observó con una tabla; los valores por defecto son los del ejemplo Solera (0,5 desmonte y 0,6666667 terraplén), no una norma. La elección de fila (a partir de la altura) es una decisión propia.
- **Duplicados a 1-2 mm** del `.TRA` de tcpMDT (PK 5 y 5,001): no se reproducen; la lista de PK los funde (86 PK frente a 92) y la prueba del oráculo se compara por PK de tcpMDT.
- **`ITSECPLANTA`:** no dibuja marcas de los taludes que no cortan; los avisan el resumen de la línea de comandos y las líneas se cortan donde falta el código.
- **Superficie (RF-8):** se construye como `Tin` en el núcleo y se dibuja como caras 3D; no se establece como superficie actual de IM-Terra.
- **No hecho:** el caso del cono (terreno curvo) y un terreno de 100 000 puntos en el rendimiento; el recuento de `U` por comando (cada comando es una transacción) y los cuadros abiertos a mano; AutoCAD.
- **Prueba en vivo:** BricsCAD se cerró y relanzó tres veces para cargar la DLL (autorizado por Samuel para la prueba); `config.xml` restaurado y BricsCAD relanzado sin variables.
