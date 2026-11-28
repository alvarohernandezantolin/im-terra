# Plan 042 — Comparar superficies en perfiles (`ITCOMPARAR`) y superficies del trabajo

**Spec:** [`spec_042.md`](spec_042.md) (Aprobada 28/11/2026) · **Estado:** Planificada (pendiente de aprobación) · **Rama:** `desarrollo_samuel`

## Resumen de la solución
Un módulo nuevo del núcleo, `IMTerra.Core/Compare/`, une piezas que ya existen: el **muestreo común de varias superficies** (`CrossMulti.BySurfaces`, spec 034a), las **áreas entre dos perfiles** (`CrossVolumeCalc.Run`, spec 036) y el **dibujo de la matriz de transversales** (`CrossLayout` y `CrossDrawer`, spec 034b). Aporta tres cosas nuevas: el **conjunto de superficies del trabajo** (modelo y texto), el **muestreo solo de los PK comunes** con aviso de los omitidos, y un **plan de dibujo** (`DrawPlan`) que superpone una polilínea por superficie en su color, con el relleno de desmonte y terraplén entre el par y la leyenda. En el CAD, `ITSUPCONJUNTO` guarda el conjunto en el dibujo y `ITCOMPARAR` pide un cuadro con vista previa y dibuja transversales, longitudinal o ambos, escribe los `.TRA` y `.LON` y entrega la tabla. No cambia ningún formato.

## Módulos
| Módulo | Qué hace | RF |
|---|---|---|
| `Compare/SurfaceSet.cs` | `WorkSurface` (nombre único, origen *actual / fichero / dibujo*, ruta, función *original, actual, proyecto, otra*, color ACI, visible) y `SurfaceSet` (lista ordenada sin límite, validación de nombres y de nombres de fichero repetidos, colores por defecto 3, 13 y la rueda del CAD, `ToText`/`Parse` de texto con avisos) | 1 |
| `Compare/CompareSampling.cs` | `Sample(eje, superficies, CrossGenOptions, soloComunes)`: llama a `CrossMulti.BySurfaces`, deja solo los PK que tienen **todas** las superficies y devuelve los perfiles por superficie, los PK omitidos y los avisos (superficie sin cobertura, mismo fichero) | 2 |
| `Compare/CompareLine.cs` | Eje auxiliar a partir de una polilínea cualquiera o de dos puntos (**perfil rápido**), con PK desde 0 o desde el dado, sobre el `PlanAxis` existente (`AxisBuilder.FromVertices`) | 3 |
| `Compare/CompareAreas.cs` | Para cada superficie contra la de referencia, `CrossVolumeCalc.Run` con las opciones de la 036 → filas por PK (desmonte y terraplén), volúmenes por tramo y acumulados, totales; `CompareTables` da el `ListingTable` y el CSV | 4, 5, 9 |
| `Compare/CompareDraw.cs` | `Build(sampling, resultado, opciones, origen)` → `DrawPlan`: la matriz y la guitarra de la **primera superficie visible** con `CrossLayout` y `CrossDrawer`; por cada superficie una **polilínea en la capa `<nombre>` con su color** y su `Zt=`; **relleno** (primitiva `Hatch` sólida) de desmonte y de terraplén entre el par con los colores de la 036 y leyenda con los nombres y colores | 8 |
| `Compare/CompareFiles.cs` | Nombres `<superficie>_<eje>.TRA` y `.LON` (`CrossMulti.FileName`), cabecera de una línea, escritura y detección de nombres repetidos | 6 |
| `CrossDraw/DrawPlan.cs` (ampliado) | Nueva primitiva `DrawKind.Hatch` (contorno cerrado, color y transparencia) que dibuja el CAD con un `Hatch` sólido; ninguna otra primitiva cambia | 8 |
| `src/IMTerra/Cad/SurfaceSetService.cs` | Lee y escribe el conjunto en el diccionario del dibujo (`ITCP_SUPERFICIES`, como `ITCP_TRADIB`), carga cada superficie con `SurfaceIO.Load` (o la actual con `SurfaceManager`) y la guarda en caché | 7 |
| `src/IMTerra/Cad/CompareService.cs` | Vuelca el `DrawPlan` al dibujo (también el nuevo `Hatch`) por el servicio de dibujo de transversales y vincula la matriz a los `.TRA` como la 034b | 8 |
| `src/IMTerra/Cad/ProfileDrawer.cs` (ampliado) | El perfil longitudinal admite **N superficies** además de la 2.ª actual: polilínea por superficie en su color y relleno entre el par | 8 |
| `src/IMTerra/Commands/CompareCommands.cs`, `UI/CompareSettings.cs`, `UI/PreviewsCompare.cs`, `Cad/CompareProbe.cs` | `ITSUPCONJUNTO` (tabla editable) e `ITCOMPARAR` (cuadro con vista previa, designar la línea o dar dos puntos, `Run` interno para la sonda), ajustes `AppSettings.Comparar`, entradas de `Plugin.cs`, panel «Superficies del trabajo» (+2 botones), README, `MenuTests`, sonda `ITPRUEBACOMPARAR` | 7 a 10 |

## Decisiones técnicas
- **T-1 Reutilizar el muestreo de la 034a:** `CrossMulti.BySurfaces` ya muestrea todas las superficies con el mismo eje y las mismas opciones; la novedad es filtrar a los PK comunes y avisar. Alternativa descartada: volver a muestrear aparte para cada superficie (se duplicaría el código y se arriesgarían PK distintos). [CÓDIGO; APP §58 «Solo PKs comunes»]
- **T-2 Áreas con la regla de la 036:** `CrossVolumeCalc.Run(inicial, final, …)` ya reproduce *Diferencia de Perfiles* con 0 diferencias en las superficies de Ejemplo03; la comparación la llama una vez por superficie contra la de referencia. [CÓDIGO; spec 036]
- **T-3 Relleno como primitiva `Hatch`:** `DrawPlan` no tiene relleno; se añade `DrawKind.Hatch` con contorno cerrado y se dibuja en el CAD como `Hatch` sólido con transparencia. Alternativa descartada: rayar a mano con líneas (muchas entidades, tcpMDT dibuja miles ya). Riesgo: la API de `Hatch` en BricsCAD (se prueba en la sonda). [spec D-6]
- **T-4 Una capa por superficie con el nombre de la superficie** (`topograficoFinal.TRA` en tcpMDT, que usa el nombre del fichero): se conserva ese nombre cuando la superficie viene de un fichero, para que coincida con tcpMDT. [APP §58]
- **T-5 Conjunto en el diccionario del dibujo** con un texto por superficie (nombre, origen, ruta relativa al dibujo, función, color, visible), sin XDATA nuevo ni identificadores heredados tocados; las superficies se recargan al abrir como la actual de `SurfaceManager`. [spec D-2; constitución, principio 5]
- **T-6 Perfil rápido sin eje:** la línea designada se convierte en un `PlanAxis` auxiliar (rectas y arcos de la polilínea, como `ITEJE`) con PK desde 0; no se guarda ningún `.EJE`. [spec RF-3]
- **T-7 Orden de la leyenda y las capas:** el de la tabla del conjunto; la superficie de referencia es la primera (D-6).
- **T-8 Longitudinal:** se amplía `ProfileDrawer` (ya dibuja la 2.ª superficie) a una lista; no se mueve nada al núcleo salvo el muestreo, que ya es de `Profile`. [CÓDIGO]

## Riesgos
1. **Relleno y rendimiento:** 200 perfiles con varios rellenos y miles de entidades de guitarra; el `Hatch` en BricsCAD puede ser lento.
2. **Cruces de superficies** dentro de un perfil: la zona común y los cruces de la 036 ya los resuelven; el relleno reutiliza esos tramos.
3. **Superficies de otro sistema de coordenadas** o sin solape con el eje: se avisa y se omiten.
4. **Colores reales de tcpMDT con más de dos ficheros:** no observados (solo 3 y 13).
5. **Perfil rápido:** el editor de longitudinales de tcpMDT no se vio; el diseño es propio.
6. **AutoCAD** no probado.

## Estrategia de pruebas
- **`CoreTests`** (nuevo `CompareTests.cs`, con `ITCP_PRUEBAS25` → `_pruebas\comparar_042`): (a) `SurfaceSet`: nombres únicos, colores por defecto, ida y vuelta del texto con avisos; (b) `CompareSampling` con `topograficoInicial.SUP`, `topograficoFinal.SUP` y `Eje1.EJE`: los `.TRA` salen iguales a los de tcpMDT (`Resultados`) a ≤ 1,5 mm y los PK comunes son 98; superficies que no cubren todo el eje; (c) `CompareAreas`: el par Inicial-Final coincide con `CrossVolumeCalc` y propiedades (A→B y B→A intercambian desmonte y terraplén; idénticas dan 0); (d) `CompareDraw`: capas y colores, una polilínea por perfil y superficie, **posiciones a ≤ 0,01** respecto del dibujo de tcpMDT (98 perfiles, 11 × 9, celda 110 × 40), relleno y leyenda con casos construidos; (e) `CompareLine` (dos puntos, polilínea con arco); (f) `CompareFiles`: nombres y aviso de repetidos; (g) rendimiento: 200 perfiles con 5 superficies en ≤ 10 s.
- **BricsCAD V25** (Completa): sonda `ITPRUEBACOMPARAR` (conjunto guardado y recargado, transversales con dos y con tres superficies, longitudinal, perfil rápido, ficheros, tabla, `Hatch`, vistas previas); Mínima solo compila; AutoCAD sin probar.
- `MenuTests`: panel nuevo «Superficies del trabajo» y 203 botones en total.

## Dependencias y cambios de formato
Sin dependencias nuevas ni cambios de formato (`.TRA` y `.LON` como los de tcpMDT). Cambia internamente `DrawPlan` (una primitiva más) y la configuración gana la sección opcional `Comparar`; el conjunto es una entrada nueva del diccionario del dibujo.

## Cobertura de RF
RF-1 `SurfaceSet`; RF-2 `CompareSampling`; RF-3 `CompareLine`; RF-4 y RF-5 `CompareAreas`; RF-6 `CompareFiles`; RF-7 `SurfaceSetService` e `ITSUPCONJUNTO`; RF-8 `CompareDraw`, `CompareService`, `ProfileDrawer` e `ITCOMPARAR`; RF-9 `CompareTables`; RF-10 ajustes, panel, README, `MenuTests` y sonda.
