# Validación — Spec 027a: Bases de replanteo y replanteo por eje, por PK y por puntos

**Fecha:** 28/11/2026 · **Spec:** [`spec_027.md`](spec_027.md) (Aprobada 28/11/2026) · **Plan:** [`plan_027.md`](plan_027.md) (aprobado 28/11/2026) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** Las filas, los PK y los textos de los listados coinciden con tcpMDT 25 (Ejemplo10): el `.BSE` sale idéntico byte a byte, la lista de 67 PK con sus marcas es la misma y cinco textos salen iguales línea a línea; el azimut y la distancia cuadran a 0,004 gon y 0,001 m. Los comandos de bases que no se pudieron observar se hicieron con el manual y están declarados.

## Resultados de las pruebas
- `CoreTests`: 453 correctas y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); 9 pruebas nuevas «Replanteo: …» en `tests/CoreTests/StakingTests.cs` (base y código, `.BSE`, azimut, polar y bisección, PK de replanteo, puntos por PK y `.PKD`, PK y desplazamiento de puntos, textos y salidas, y los replanteos y las bases frente a tcpMDT) y `MenuTests` en dos paneles nuevos («Bases» de 10 botones y «Replanteo» de 4) y 201 botones en total.
- BricsCAD V25 **Completa**: sonda `ITPRUEBAREP` (`rep_probe_027_completa.txt`): **29 comprobaciones, todas correctas** (bloque `BASE` con sus atributos, importar, exportar, listar, editar, cota, borrar, crear desde el eje y desde puntos, puntos desde bases, los cuatro replanteos con sus salidas, errores, ajustes, nueve vistas previas y los 14 comandos en la tabla del menú). **Mínima:** compila sin errores. Se encontraron y corrigieron dos fallos de BricsCAD con la sonda: el bloque no dinámico devuelve un id nulo en `DynamicBlockTableRecord` y `SetAttributeFromBlock` restablece el texto del atributo.
- Rendimiento (RNF-2): 200 000 filas de replanteo con bases y su texto en menos de 1 s.

## Lo observado en tcpMDT (`Funciones_probadas.md` §57) y lo deducido al implementar
- **Bases:** bloque `BASE` en `TOPO-BASES`, atributos `NOMBRE`, `COTA`, `ANAMORF` y `COMENT`; `.BSE` con `nombre X Y Z anamorfosis código`.
- **Azimut centesimal** desde el norte en sentido horario; cero recíproco con `C.H = 400 − az(E→R)`.
- **PK de replanteo** (inicial, intervalos, final y singulares sin fundir) y filas ordenadas por PK en PK y desplazamiento y en puntos respecto a eje.
- **Deducido al comparar:** en «Calcular Puntos por PK y Desplazamiento» el azimut no es el del eje sino **el de la perpendicular del punto al eje** (el del eje más 100 gon a la izquierda y menos 100 a la derecha); estaba mal en la primera lectura de los listados y se corrigió en la spec y en `Funciones_probadas.md`.

## Oráculos de tcpMDT 25 (Ejemplo10, `_pruebas\replanteo_027`)
| Prueba | Resultado |
|---|---|
| `.BSE` de las cuatro bases | Leído y reescrito **idéntico byte a byte**; las bases creadas desde el eje dan el mismo texto |
| Lista de PK del replanteo del eje | **67 PK con las 15 marcas `*` idénticos**, el singular delante del PK regular igual |
| Polar con BR1 y BR2 (`rep_eje_pol.txt`) | PK, desplazamiento, X e Y a 0,0006; azimut a 0,004 gon (0,6 mm a 10 m) y distancia a 0,001 m; el texto es **idéntico línea a línea** con las lecturas de tcpMDT |
| Bisección según coordenadas y cero recíproco | Cinco y tres filas de las capturas y la cabecera `C.H 160,8031` a 0,006 gon con los puntos redondeados |
| Puntos por PK y desplazamiento (`pkd1.PKD`) | Cinco filas y el PK 600 omitido con aviso; X, Y, azimut y radio a 0,001; el **listado completo es idéntico** |
| Puntos con estación BR3 y `.PUN` | Texto a 0,0005 (códigos «nombre,código») y `.PUN` **idéntico** |
| Puntos respecto a eje | PK 8, 60, 100 y 495,2 con desplazamiento −5, ordenados por PK |
| Ida y vuelta PK y desplazamiento ↔ X, Y | 300 puntos a 1 mm |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Nombre, código, duplicados y código `PK<pk>,<desp>` | `TestStakeBase`: casos válidos e inválidos, duplicado por nombre o posición, `%.0f` — correcto |
| RF-2 | `.BSE` | `TestBaseFile`: idéntico byte a byte, lectura tolerante con avisos — correcto |
| RF-3 | Azimut, distancia y unidad | `TestStakingAzimuth`: cuadrantes, A→B y B→A a 200 gon, 5 filas de tcpMDT a 0,006 gon, conversión a grados — correcto |
| RF-4 | Polar, bisección y cero recíproco | `TestStakeFrame`: lecturas y `C.H` de las capturas y errores — correcto |
| RF-5 | PK de replanteo y lados | `TestStakeAxisPks`: 67 PK y marcas idénticos, errores — correcto |
| RF-6 | Puntos por PK y desplazamiento | `TestStakePointsAt`: `pkd_listado.txt` a 0,001; el PK fuera del eje avisa — correcto |
| RF-7 | PK y desplazamiento de puntos | `TestStakeProjectPoints`: oráculo, orden por PK e ida y vuelta a 1 mm — correcto |
| RF-8 | `.PKD` | Lectura con comas, tabuladores y avisos — correcto |
| RF-9 | Tablas y textos | `TestStakeListing`: cinco textos idénticos línea a línea, CSV, tabla, `.PUN` — correcto con reservas (bisección y sin bases propios) |
| RF-10 | Bases en el dibujo | Sonda: bloque `BASE`, atributos, importar, exportar idéntico, editar, cotas, borrar, desde eje y puntos — correcto con reservas |
| RF-11 a RF-13 | Los cuatro replanteos | Sonda: filas como `rep_eje_pol.txt`, cero recíproco, singulares, grados, `.PKD`, puntos y puntos respecto a eje — correcto |
| RF-14 | Ajustes, panel, ayuda, README y sonda | `MenuTests` 14 botones nuevos y 201 en total, `ITAYUDA`, README, sección `Replanteo`, 9 vistas previas — correcto |

## Reservas
1. **Comandos de bases sin observar en tcpMDT** (insertar, importar y sus mensajes, listar, editar, mover, cambiar cotas, borrar y crear desde puntos): hechos con el manual, sin oráculo.
2. **Bloque `BASE`:** los atributos, sus alturas y desplazamientos son los observados, pero **el símbolo del bloque es propio** (triángulo y punto); si el dibujo ya trae el de tcpMDT se usa tal cual, sin haber leído nunca un dibujo con bases de tcpMDT.
3. **Anamorfosis:** se guarda en `ANAMORF` y se usa como escala de inserción (supuesto; «Cambiar escala» no está).
4. **Azimut y distancia:** difieren hasta 0,004 gon (0,5 mm a 10 m) de los de tcpMDT; no se debe a redondear las coordenadas y no se ha explicado.
5. **Rarezas no replicadas (D-4):** el texto sin bases de tcpMDT añade el azimut y la distancia al origen y la bisección exporta un fichero vacío; aquí el texto sin bases lleva seis columnas y el de bisección dos parejas por punto.
6. **Textos sin observar:** bisección y cero recíproco en texto, puntos respecto a eje y fichero de puntos de un replanteo de eje.
7. **Unidad en grados decimales** y el valor de la cota sin segmento (0.000, la de tcpMDT) sin observar.
8. **Fuera de alcance:** listados por segmento (Cotas, Plataformas, Líneas, Cunetas, Taludes, Capas, Muros, Cajeo, Transversales y Sección Sencilla) y la cota de rasante con espesor (027b); vértices de polilínea y polilíneas respecto a eje, Analizar y Rotular puntos, análisis de cota real frente a teórica, cambiar escala, convertir bases, `.REP`, `.ANL`, `.PKC`, reducción al elipsoide, Dibujar y la impresión.
9. **Cuadros y ventana de listados** no recorridos con clics; se ejecutaron sus rutinas y se generaron las vistas previas.
10. **AutoCAD:** no probado.
