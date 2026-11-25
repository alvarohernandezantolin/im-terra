# Validación de la spec 024

# Validación — Spec 024: Transformaciones de coordenadas y sistemas locales (fase 1)

**Fecha:** 22/11/2026 · **Spec:** [`spec.md`](spec.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `a17bf24`, `f6ba8f5`, `cdc7b91` y `38dd3bc`)
**Veredicto: spec cumplida con reservas.** Sin oráculo de tcpMDT (módulo de topografía sin licencia): todo se comprobó con casos construidos; el `.NTR` y la convención de ángulos no están contrastados con los de tcpMDT; AutoCAD sin probar; solo dos comandos recorridos con su cuadro en vivo.

## Resultados de las pruebas
- `CoreTests`: **226 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5 y Delaunay; ninguno es nuevo): +8 pruebas `Transformaciones: …`. El núcleo compila en net46 y net8.0.
- Proyecto de **BricsCAD V25** (completa y mínima): 0 errores. El de AutoCAD no se pudo compilar aquí.
- BricsCAD V25.2 Pro: `ITPRUEBATRANS` (**todas las comprobaciones correctas**, 23) y `ITPLANAPROY` con su cuadro: línea (0,0)-(100,100) → (0,02, 0,02)-(99,98, 99,98) y revertida con `U`; `ITTRDEFINIR` hasta su cuadro y cancelado.
- Rendimiento (RNF-2): 10 000 pares con Helmert 2D, afín, Helmert 3D y proyectiva y 1 000 000 de puntos transformados en ≈ 1,4 s en total.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Traslaciones, Helmert 2D, afín y proyectiva por mínimos cuadrados | Parámetros recuperados a 1e-9 con pares exactos; Helmert y afín con ruido = `Transform2D` (parámetros y ECM); proyectiva lleva 4 esquinas a 4 esquinas; errores con pares insuficientes, puntos coincidentes o alineados y escala 0 |
| RF-2 | Traslaciones 3D, Helmert 3D, 2D+1D con y sin pendientes | Helmert 3D con giros de 2°17′ y −135°27′ (Horn + Gauss-Newton), con 3 pares, coplanares y con pares H y V mezclados; Tz, Px y Py de un plano conocido; mínimos de pares |
| RF-3 | Desviaciones, ECM, residuos, residuo máximo con su punto, inversa, pares «no usado» | Caso de 4 pares calculado a mano (ECM 0,1; σ de Tx = √(0,04/6)/2); quitar un par con error grosero recupera el ajuste; inversa de los 8 métodos |
| RF-4 | Aplicar, definir por parámetros, ángulos sexagesimales | `AngleFormat` ida y vuelta (−135°27′12,5″), «g m s», grados decimales y signo; ida y vuelta de la inversa; por parámetros en BricsCAD (giro «30») |
| RF-5 | `.NTR` de todos los métodos e informe | Ida y vuelta de los 8 métodos (parámetros, pares, estadísticos); secciones y texto del tipo del manual para Helmert 3D; lector tolerante y errores; informe de texto y HTML (escapado). **No contrastado con un `.NTR` de tcpMDT** |
| RF-6 | Planas ↔ proyectadas | Factor UTM (E = 500 000 → 0,9996; a 200 km → 1,000093); centroide; homotecia, inversa exacta y cota intacta; en BricsCAD con coordenadas y con centroide |
| RF-7 | Ficheros de pares y transformar fichero | Separadores mixtos, mismo identificador reemplazado, par solo horizontal sin cota, avisos, origen = destino, 3D sin cota; en BricsCAD |
| RF-8 | 6 comandos con cuadros, vista previa, cinta, menú, `ITAYUDA`, README, una transacción | Panel «Transformaciones» (90 botones en `CommandTable`, prueba actualizada); `ITAYUDA` y README al día; cuadros de `ITPLANAPROY` e `ITTRDEFINIR` con su vista previa; un `U` revierte `ITPLANAPROY`. **Desviación:** `ITTRDEFINIR` no tiene tabla de pares editable fila a fila (pares desde ficheros o designados); el informe se escribe en un fichero, no se muestra en el cuadro |
| RF-9 | `ITTRPUNTOS` | `PointTransforms` con pruebas de núcleo; en BricsCAD en su sitio (cota intacta) y con originales (prefijo `T.`, código) |
| RF-10 | `ITTRDIBUJO`, planas/proyectadas sobre dibujo, capas o entidades | Sonda: semejanza (giro 90°) sobre 8 entidades (línea, polilínea, arco con bulge, círculo, texto, 3D, punto y cara) y afín con 5 convertidas y 3 a la capa `_SIN_CONVERTIR_…` con la cota intacta |
| RF-11 | Opciones y mensajes | `AppSettings.Transforms` (sección opcional); mensajes claros comprobados (giro no válido, «No hay entidades que convertir», `.NTR` no válido) |

## Hallazgos y reservas
- **Paso 0 imposible:** sin el módulo de topografía no se pudo ver Sistemas Locales ni generar un `.NTR`. Las convenciones (D-B, D-C, D-D, D-E, D-F) son decisiones propias y están en la spec como dudas abiertas.
- **Z escalada en entidades con matriz:** con un Helmert 2D, círculos, arcos, textos y bloques se transforman con una matriz uniforme que escala también Z alrededor de la cota central de la entidad (exacto en entidades planas); líneas, polilíneas, puntos y caras 3D se mueven vértice a vértice y no cambian de cota.
- **Sin probar en vivo:** los demás comandos con su cuadro, designar pares con el ratón y todo en AutoCAD.
