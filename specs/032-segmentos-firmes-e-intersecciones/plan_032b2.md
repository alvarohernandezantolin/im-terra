# Plan interno 032b2 — Mediciones de Firmes y dibujo de las capas de firme

**Estado:** Aprobado (26/11/2026) · **Spec:** `spec_032b2.md` (Aprobada 26/11/2026) · **Sin código en este documento.**

## 1. Resumen de la solución
Se reutiliza todo lo de la 032b1: `PavementGeometry` ya da, por PK, el polígono de cada capa y las **líneas de separación** que tcpMDT dibuja, y `PavementSegment` ya lee eje, rasante, peralte, sobreancho y sección de un segmento y construye la lista de PK. Se añaden: (a) un módulo `PavementMediciones` con la **tabla de Mediciones de Firmes** (tramo, acumulado y totales) y su listado, con un comando `ITFIRMEMEDICIONES`; (b) una **entrada opcional de líneas de capa** en `CrossDrawer`, que `ITTRADIBUJAR` rellena desde un segmento al marcar «Dibujar capas de firme».

## 2. Módulos
### 2.1 Núcleo (`IMTerra.Core`, sin CAD)
| Módulo | Contenido | RF |
|---|---|---|
| `Pavement/PavementMediciones.cs` (nuevo) | Por PK: **ancho de calzada** (suma de los vectores de carril, en horizontal), anchos de **arcén izquierdo y derecho** (vectores de arcén), **existencia de banda exterior** por lado (hay carril y arcén contiguos), **superficie de las capas** (`PavementGeometry`). Por tramo (PK → siguiente): superficies = ancho × distancia, bandas = distancia por cada banda existente, volumen de firme = suma de las superficies de las capas × distancia (o sección del firme completo sin capas). Acumulados y totales. Último PK sin fila; el último tramo con las superficies vacías y el acumulado completo (como tcpMDT). | RF-1 a RF-5 |
| `Pavement/PavementMedicionesListing.cs` (nuevo) | `ListingTable` con dos filas por tramo (tramo y acumulado), tabla de TOTALES, texto y CSV con el formato exportado por tcpMDT. | RF-5 |
| `Pavement/PavementSegment.cs` (cambio) | `Mediciones(seg, folder, opciones)` (mismos PK, peralte y sobreancho que `Measure`) y `LayerLinesAt(d, pk, z0)` para el dibujo. | RF-1, RF-6 |
| `CrossDraw/CrossDrawOptions.cs` y `CrossDrawer.cs` (cambio pequeño) | Campo opcional `LayerLines` (función PK → líneas de capa con desplazamiento al eje y cota) y capa `CAPASFIRME`; el dibujante añade cada línea con la misma transformación que el perfil (`yE + (z − zE) × k`). Sin la función no cambia nada: **las pruebas de la 034b no varían**. | RF-6 |
### 2.2 CAD / UI (`src/IMTerra`, fuentes compartidas)
| Módulo | Contenido | RF |
|---|---|---|
| `Commands/PavementCommands.cs`, `UI/PavementSettings.cs`, `UI/PreviewsPavement.cs` (cambio) | `ITFIRMEMEDICIONES` (segmento, PK inicial y final, intervalo y singulares, salida en pantalla, texto o CSV) con su cuadro y vista previa de la tabla. | RF-7 |
| `Commands/CrossDrawCommands.cs`, `UI/CrossDrawSettings.cs`, `UI/PreviewsCrossDraw.cs` (cambio) | Opciones nuevas «Segmento (.ITSEG)» y «Dibujar capas de firme»; si están marcadas, el comando carga el segmento y pasa la función de líneas al dibujante; sin segmento o sin capas, mensaje claro. | RF-6 |
| `Plugin.cs`, `CommandTable.cs`, `README.md`, `Cad/PavementProbe.cs` | `ITAYUDA`, botón en el panel Segmentos, fila del README, cuentas de `MenuTests` y ampliación de la sonda `ITPRUEBAFIRME`. | RF-8 |

## 3. Decisiones de diseño (con alternativa descartada)
1. **Tabla propia de mediciones sobre `PavementGeometry`**, sin tocar `PavementMeasure`. *Descartada:* añadir columnas a `PavementMeasure` (mezcla dos listados distintos).
2. **Calzada y arcén en horizontal** (suma de `Dx`, con el sobreancho en el último carril), como los 20,9719 del oráculo; *reserva:* en vectores con pendiente tcpMDT podría usar la longitud desarrollada («Mediciones de Plataforma» da planta y alzado).
3. **Bandas = distancia entre PK por cada banda existente** (en planta, sin corregir por la curva), **LBI = 0** porque el modelo de sección de IM-Terra no tiene mediana (D-3, reserva).
4. **Las líneas de capa las calcula `PavementGeometry`** (ya validada a 1 mm contra el volcado) y el dibujante solo las transforma; así la prueba del dibujo comprueba únicamente la colocación en el perfil.
5. **La función de líneas es opcional** en `CrossDrawOptions` y no se serializa; el cuadro de `ITTRADIBUJAR` solo guarda el segmento y la casilla.
6. **Fuera de alcance, declarado:** `PERTRAN-RASDEF` y `PERTRAN-FIRMESALVA` (rasante definitiva y cabeza del firme), que tcpMDT dibuja con el segmento además de las capas; no figuran en la spec.

## 4. Orden de trabajo (detalle en `tasks_032b2.md`)
T0 cargadores de los oráculos (`med_firmes_ej10.txt`, `dib_capas_ej10.csv` por perfil) → T1 tabla de mediciones → T2 listado → T3 medición del segmento → T4 líneas en `CrossDrawer` → T5 `ITFIRMEMEDICIONES` → T6 opción en `ITTRADIBUJAR` → T7 panel, ayuda, README, sonda → T8 validación y `specs/`.

## 5. Estrategia de pruebas
| Prueba (`CoreTests`, `TestPavement…`) | Oráculo / propiedad | RF |
|---|---|---|
| `MedicionesOracle` | `med_firmes_ej10.txt`: superficie de calzada del tramo y acumulado en los 116 PK a 1 mm; último tramo con celdas vacías y acumulado 10 634,136; volumen de firme con la diferencia declarada (≈ 10 %) | RF-1, RF-2, RF-4 |
| `MedicionesProperties` | suma de tramos = acumulado; talud 0 = rectángulo; sin arcenes bandas y arcén = 0; sin capas, volumen = sección del firme completo | RF-2 a RF-4 |
| `MedicionesBands` | sección construida con carril + arcén a cada lado: LBEI/LBED = distancia, superficies de arcén = ancho × distancia (sin oráculo) | RF-3 |
| `MedicionesListing` | dos filas por tramo, TOTALES, texto y CSV con el formato de tcpMDT | RF-5 |
| `CrossDrawLayers` | las 24 líneas de `CAPASFIRME` del volcado (3 perfiles) a 1 cm, referidas al eje del perfil dibujado; sin la función la salida de la 034b es idéntica | RF-6 |
| Sonda `ITPRUEBAFIRME` (BricsCAD V25) | listado del segmento de Ejemplo10 frente a `med_firmes_ej10.txt`; dibujo con capas (24 líneas en `CAPASFIRME`); vistas previas | RF-6 a RF-8 |

## 6. Riesgos
1. **El volumen de firme no coincide con tcpMDT** (diferencia declarada, D-2): la prueba lo comprueba con una tolerancia explícita del 12 %, no a 1 mm.
2. **Bandas y arcenes sin oráculo:** solo propiedades y casos construidos.
3. **Colocación de las líneas en el perfil:** el volcado de tcpMDT usa coordenadas de dibujo; la prueba compara relativas al eje y a la cota del terreno de cada perfil para no depender de la matriz.
4. **Cambio en `CrossDrawer`:** cubierto con la prueba de salida idéntica sin la función y con las pruebas de la 034b.
5. **AutoCAD sin probar.**

## 7. Cobertura de requisitos
RF-1 a RF-5 (T1, T2, T3) · RF-6 (T4, T6) · RF-7 (T5) · RF-8 (T7). RNF-2 (10 000 PK ≤ 5 s) se mide en T3.

## 8. Dependencias, formatos y configuración
Sin dependencias nuevas ni formatos nuevos. Configuración: la sección `Firmes` de `config.xml` gana el cuadro de `ITFIRMEMEDICIONES`, y las opciones de `ITTRADIBUJAR` ganan «Segmento» y «Dibujar capas de firme» (solo campos nuevos).
