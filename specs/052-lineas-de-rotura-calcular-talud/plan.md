# Plan 052 — Líneas de Rotura: Calcular Talud

**Estado:** Aprobado y ejecutado (02/12/2026, «Sí, apruebo»; P-1 a P-3 como se recomendaban) · Spec: `spec_052.md` (aprobada el 02/12/2026, «Sí, apruebo»; D-1 a D-6 como se proponían) · Partida: `desarrollo_samuel` en `2361210` (051 commiteada; sin push; `upstream/main` sin comprobar de nuevo).

## Comprobado antes de planificar
- **Reutilizable (047):** `EarthPolygon` (poligonal cerrada con taludes **por lado**, cotas por vértice con `CreateWithZ`, hacia fuera o `inward`), `SlopeRoof` (techo por facetas planas `RoofFacet` con cuñas en las esquinas), `EarthContact.ByExplanada(tin, poly, mode)` (contacto del techo con el TIN: `Rings`, `OpenLines`, `Inflexion`, modos `Both/CutOnly/FillOnly`) y `EarthworksService.DrawLines`/`AddPoly3d`, `ParsePerSide` (taludes por lado en un texto) y los cuadros de `ITMOVTIERRAS`.
- **Falta:** el techo de una **polilínea abierta** (lado elegido, tapones en los extremos, taludes por tramo), el **redondeo** (cono de 5°), las **líneas de rotura**, los **peines** y la orden.
- **Qué ya cuadra con tcpMDT (§68):** el techo de la 047 da los 83 y 67 vértices de contacto de una cerrada fuera y dentro a ≤ 0,0001 m (comprobado fuera del repo con los volcados `t1` y `t8`). Para el redondeo, `t6` muestra los vértices alrededor de la esquina **a pasos de 5°** sobre un cono (*d* = distancia al vértice, comprobado en dos).
- **Menú hoy:** *Calcular Talud* sigue pendiente (`mdt25_sup_tal_exp`). Tras la 052: **266 → 265 pendientes** y 271 hechas (hoy 270, 59 y 266; `MenuTests.cs`); la cinta pasa de 242 a 243 botones y el panel «Líneas de rotura» de 17 a 18.
- **Comandos:** nombre `ITROTTALUD` (la cinta solo admite letras), junto a `ITROTVERIFICAR`… de la 051.

## Módulos
### Núcleo (`IMTerra.Core\Earthworks\`, sin CAD)
| Fichero | Contenido | RF |
|---|---|---|
| `OpenSlopeRoof.cs` | Techo de una polilínea **abierta**: un plano por tramo (con pendiente a lo largo si las cotas de los vértices difieren) y un **tapón** perpendicular en cada extremo; lado elegido (izquierda, derecha o *Ambos*); talud ascendente y descendente **por tramo**; facetas `RoofFacet` por recorte de semiplanos como en `SlopeRoof` (gana la mayor cota del ascendente o la menor del descendente entre los planos cuyo exterior contiene el punto) | 1 |
| `SlopeCorners.cs` | **Redondeo:** en los vértices elegidos el techo es un **cono** (*d* = distancia al vértice) discretizado en abanico de facetas de 5°; sustituye la cuña con inglete en esos vértices (cerradas y abiertas) | 5 |
| `SlopeContact.cs` | Orquestador: recibe la poligonal (X, Y, Z, cerrada o no), el lado, la cota de partida, los taludes por tramo, el modo (ascendente, descendente o ambos) y el redondeo; usa `SlopeRoof` (cerradas) u `OpenSlopeRoof` (abiertas), calcula el contacto con el `Tin` y devuelve **cadenas continuas** (D-2), las líneas de rotura y los avisos (sin contacto, borde de la superficie) | 2, 3, 6 |
| `SlopeCombs.cs` | **Peines:** a lo largo de cada tramo, cada «separación» (con el primer trazo a media separación, D-6), el trazo hacia el contacto (el largo llega; los cortos, *corta/larga*), con el color del lado ascendente o descendente | 4 |
| `EarthContact.cs` (cambio mínimo) | `Collect` pasa a recibir las **facetas** (`IList<RoofFacet>`) en vez de un `SlopeRoof`, para servir a las dos clases; sin cambio de comportamiento (las pruebas de la 047 lo comprueban) | 2, RNF-3 |

### CAD (`IMTerra`)
- `Cad\SlopeService.cs`: leer la polilínea (rectas y arcos discretizados con la flecha de la 050, cotas por vértice), la cota del terreno bajo ella (mínima, media y máxima), el sentido (punto dentro o fuera; `Ambos`), dibujar el contacto, las líneas de rotura y los peines con `CadUtil`, crear las capas que falten **sin cambiar la capa actual**, y contar lo dibujado; todo en una transacción (un solo `U`).
- `Commands\SlopeCommands.cs`: `ITROTTALUD` con su `Run…` para la sonda (pide la polilínea y el sentido, abre el cuadro y dibuja).
- `UI\SlopeSettings.cs` y `UI\PreviewsSlope.cs`: cuadro con vista previa (sección con la cota de partida, los taludes y el contacto; polilínea con los tramos numerados; peines). Los **taludes por tramo** usan el mismo texto por lado de la 047 (`ParsePerSide`) con el control de la vista previa. Opciones **opcionales** nuevas en `AppSettings` (casillas, taludes, redondeo, peines, capas y colores).
- `Cad\SlopeProbe.cs`: `ITPRUEBA052`.
- `CommandTable.cs` (un botón), `MdtMenuData.cs` (la entrada), `Plugin.cs` (`ITAYUDA`), `README.md` y `MenuTests.cs`.

## Decisiones técnicas
| Id | Decisión | Alternativa descartada y motivo |
|---|---|---|
| T-1 | El cálculo va en el núcleo y recibe **listas simples** (puntos, `Tin`, opciones); el CAD solo lee y dibuja | Calcular dentro del servicio CAD: no se probaría sin CAD |
| T-2 | Las **cerradas** usan `SlopeRoof` y `EarthContact` de la 047 sin tocar su resultado (hacia dentro con `inward`); las **abiertas**, `OpenSlopeRoof`, que **no** es una cerrada «aplastada» | Plegar la abierta en una cerrada de área cero: la cuña de un giro de 180° no da el tapón plano que se ve en §68 |
| T-3 | El techo abierto se construye con **recorte de semiplanos** y piezas restadas igual que `SlopeRoof.BuildFacets`; el tapón es un semiplano perpendicular al tramo extremo por el vértice | Fórmula punto a punto sin facetas: `EarthContact` necesita facetas para cortar los triángulos |
| T-4 | **Cadenas continuas** (D-2): el contacto se encadena con `ChainLines` de la 047 **sin** cortar donde cambia de ascendente a descendente; cada cadena, una `POLYLINE` 3D | Una polilínea por tramo ascendente o descendente (tcpMDT): deja huecos |
| T-5 | La **línea de rotura** de cada vértice de contacto con distancia > 0 va del punto de la polilínea de la faceta que lo gobierna (pie de la perpendicular, o el vértice del abanico o del tapón) al vértice, a la cota de partida en ese punto | Siempre el pie más cercano: en los abanicos no coincide con tcpMDT (§68, líneas desde el extremo) |
| T-6 | **Peines:** longitud del largo = distancia desde el punto del tramo a lo largo de su **normal** hasta el primer corte con el contacto; cortos = largo × *corta/larga*; patrón «largo + *n* cortos»; `LINE` en 2D, o 3D con la casilla | Calcular la distancia al contacto más cercano: no sale la normal que se ve en §68 |
| T-7 | **Redondeo:** cono discretizado en facetas de **5°** (las que se ven en tcpMDT); los vértices de los arcos son los del contacto de esas facetas | Cono exacto con secciones cónicas: mucho más código para el mismo dibujo |
| T-8 | Talud desactivado (D-3): no se construye su techo y no se dibujan sus peines ni líneas | Dibujar peines de longitud cero como tcpMDT |
| T-9 | Contacto que llega al borde de la superficie (D-5): se **corta en el borde** y se avisa «N puntos quedan sobre el talud, fuera de la superficie» | Seguir sobre el talud sin aviso como tcpMDT |
| T-10 | La orden no toca la superficie ni la capa actual; todo el dibujo en **una transacción** (un solo `U`) | Capa actual a `SUP-CONTACTOS` como tcpMDT |

## Dudas, con mi recomendación
- **P-1 — Cota de partida variable entre vértices.** Con cotas distintas en los vértices (tcpMDT muestra «Variable»), **recomiendo** interpolar la cota a lo largo de cada tramo (el plano del tramo gana pendiente a lo largo, como `CreateWithZ`). En §68 solo se vio que el contacto queda pegado a la polilínea. Alternativa: usar el valor medio.
- **P-2 — Arcos en la polilínea.** **Recomiendo** dividirlos en tramos rectos (flecha 0,05 m, como la 050) y tratar cada tramo como un lado; no se observó en tcpMDT. Alternativa: rechazarlos con un aviso.
- **P-3 — Poligonales cóncavas.** **Recomiendo** el mismo criterio de la 047 (cuña y propagación), declarado **sin oráculo**; en una abierta, igual con las esquinas entrantes del lado elegido. Alternativa: rechazarlas con un aviso.

## Riesgos
1. **Abiertas con esquinas entrantes y con arcos** sin oráculo; la forma del techo ahí es la lógica de la 047 aplicada a otro caso (declarado).
2. **Redondeo:** solo se contrasta que los vértices cumplan el cono (≤ 0,05 m); el número de vértices de tcpMDT (47 en `t6`) **no** se exige.
3. **Peines:** la posición del primer trazo no se dedujo de tcpMDT (D-6): se compara el número (±3 %) y las longitudes en su lugar.
4. **Talud por tramo del terraplén**, *Intervalo*, numeración de los tramos y el mensaje «Calculando Taludes» sin observar.
5. **`Collect` de la 047** se toca (RNF-3): se vuelve a ejecutar toda la batería de la 047 y de las demás pruebas del núcleo.
6. **AutoCAD** sin compilar ni probar en este equipo.

## Pruebas
`tests\CoreTests\Talud052Tests.cs` (y `Talud052OpenTests.cs`), escritas antes que el código. Los volcados `t1` a `t8` y `Terreno.SUP` salen de `Referencias\Analisis_tcp_MDT\_pruebas\talud_052\` (copias en la prueba, sin tocar los originales; se saltan con un aviso si falta la variable `ITCP_PRUEBAS25`, como en la 051).

| Prueba | Oráculo | Criterio |
|---|---|---|
| Cerrada hacia fuera: 83 vértices de contacto (≤ 0,01 m en X, Y y Z), 79 líneas de rotura, 299 + 331 peines con la longitud del largo y de los cortos | `t1` | 1 |
| Cerrada hacia dentro: 67 vértices y 63 líneas | `t8` | 2 |
| Abierta, un lado, los dos taludes (descendente de 10 vértices y ascendente de 7, ya sin el hueco de tcpMDT), 15 líneas; solo Ascendente: 7 vértices y 6 líneas; con *Ambos*: 10 + 7 y 33 líneas | `t2`, `t3`, `t4` | 3 |
| Talud por tramo a 1,000 en el diagonal: *d = t·Δz* ≤ 0,01 m y 16 líneas | `t5` | 4 |
| 3D con cota «Variable» y redondeo, y cota 1000 solo descendente: cota del techo en cada vértice (con el cono) ≤ 0,01 m (≤ 0,05 m en el arco); sobre el terreno o cortado en el borde con aviso | `t6`, `t7` | 5 |
| Propiedades: vértices sobre aristas del TIN, a la cota del terreno; ascendente + descendente = todo el contacto; la superficie no cambia | propio | 6 |
| Casos límite: sin superficie, talud 0, cota igual a la del terreno, polilínea fuera, un solo tramo | propio | RF-6 |
| Batería de la 047 y de las demás pruebas del núcleo sin cambios | `CoreTests` completo | RNF-3 |
| Rendimiento: 100 vértices sobre 100 000 triángulos ≤ 5 s | propio | RNF-2 |
| Menú y cinta (271 / 59 / 265; un botón más) | recuentos de arriba | RF-9 |

**En el CAD:** `ITPRUEBA052` con BricsCAD cerrado (copia de `config.xml` antes y restaurada después; contacto, líneas, peines, capas, un solo `U`, cuadro y vistas previas) y una pasada en pantalla de `ITROTTALUD` con una cerrada, una abierta y *Ambos*. **Antes de abrir BricsCAD o tomar el control, aviso y espero.**

## Tareas previstas
T0 `tasks_052.md` · T1 `OpenSlopeRoof` (techo de la abierta y sus pruebas con `t2` a `t5`) · T2 `Collect` por facetas y contacto de la abierta con cadenas continuas (`t2` a `t4`) · T3 cerradas fuera y dentro, modos ascendente y descendente (`t1`, `t8`) · T4 líneas de rotura · T5 peines · T6 redondeo y cota variable (`t6`, `t7`) · T7 servicio CAD, orden `ITROTTALUD`, ajustes, cuadro y vistas previas · T8 menú, cinta, `ITAYUDA` y README · T9 sonda, pasada en pantalla, validación y cierre.
