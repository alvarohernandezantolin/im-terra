# Validación de la spec 021

# Validación — Spec 021: Edición y utilidades de puntos

**Fecha:** 21/11/2026 · **Spec:** [`spec.md`](spec.md) · **Plan:** [`plan.md`](plan.md) · **Tareas:** [`tasks.md`](tasks.md) (40/40) · **Rama:** `desarrollo_samuel` (commits `f9048c9` a `d7d59f5`; sin push ni PR)

**Veredicto: cumplida con reservas** (abajo). IM-Terra hace con sus puntos `ITCP_PUNTO` lo que tcpMDT 25 hace con los suyos: cambiar cota, código, capa y nivel; grupos; renumerar, filtrar y mezclar; girar y trasladar; crear puntos interpolados, en rejilla y en pendiente; y comparar con la superficie. **Los diez volcados de tcpMDT (`p1` a `p10`) se reproducen en BricsCAD V25 con las operaciones de IM-Terra**, y los de crear (`p11`, `p12`, `p13`, `p16`) y la tabla de comparar se reproducen en el núcleo. Falta AutoCAD (no compilable aquí), algunos diálogos sin recorrer en vivo y lo que no se pudo observar en tcpMDT.

## 1. Pruebas ejecutadas
| Qué | Resultado |
|---|---|
| `CoreTests` (con `ITCP_PRUEBAS25` e `ITCP_SIN_RED`) | **173 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5): **+18 pruebas nuevas** de «Edición de puntos» y las 155 anteriores sin cambios; `Arquitectura` (el núcleo no referencia ningún CAD) en OK |
| Compilación | Núcleo net46 y net8.0, `CoreTests` y proyecto de BricsCAD V25 (etapas **completa y mínima**): 0 errores y 0 avisos (queda uno antiguo de `SurfaceEditTests`). **AutoCAD: no compilable aquí** |
| Núcleo frente a tcpMDT (`CoreTests`) | `p1` (101→97, eliminados 99, 96, 94, 92), `p2`, `p3`, `p4`, `p5`, `p6`, `p7`, `p8`, `p9`, `p10`, `p11` (interpolar 3), `p12` (rejilla), `p13` (mezclar), `p15` (grupo `5-35`), `p16`–`p16d` (pendiente), `p17a`–`p17i` (cota de superficie, filtro 3D con «mover a capa», traslado absoluto con Z, giros absoluto, relativo y por punto) y la **tabla «Diferencia de Cotas»** (puntos 37 a 47) |
| BricsCAD V25.2 con la DLL final (sonda `sonda039`, mismo núcleo y `PointEditService` que los comandos) | **10 de 10 estados idénticos** a `p1`–`p10`; coherencia de bloque y atributos tras mover 97 puntos; un solo `U` revierte un traslado de 97 puntos; rejilla = `p12` (6 puntos) |
| Comandos reales en BricsCAD | `ITPUNCOTA` (selección común con vista previa + opciones con vista previa + aviso de superficie), `ITPUNGRUPO` (crear `GR1` = `969-974` y listar), `ITPUNREJILLA` (6 creados), `ITPUNCOMP` (ventana con 108 puntos), `ITPUNGIRAR` (cuadro con vista previa girando 90 gon) — capturas en `capturas\funciones\021_*.jpg` |
| Configuración | `PointEditOptions` en `config.xml` (ida y vuelta con acentos, sin la sección, sección parcial) con la sonda `sonda038` sobre la DLL de BricsCAD |
| Almacenamiento | Nivel como 7.º valor de la XData, diccionario `ITCP_GRUPOS` guardado y reabierto, un solo paso de deshacer (sonda `sonda037`, T0.4) |
| Casos límite en vivo | **Capa de los puntos bloqueada** (se modifican igualmente), «mover a capa» que crea la capa, renumeración que se desplaza sobre sí misma; el resto de casos límite (selección vacía, sin cota, rangos, choques, 0 y 400 gon, rejilla con esquinas coincidentes, etc.) en `CoreTests` |
| Rendimiento (50.600 puntos en BricsCAD) | Rejilla 2,2 s · cambiar cota 2,4 s · capa por código 1,9 s · filtrar 0,6 s · renumerar 2,0 s; en el núcleo: filtrar 50.000 puntos en 60 ms y mezclar 50.000 contra 50.000 en menos de 2 s |

## 2. Requisitos
| RF | Cobertura | Evidencia |
|---|---|---|
| RF-1 selección común | ✔ | `PointQuery`, `TestSelectionNumbers`/`Filters`; cuadro «Selección de puntos» con vista previa en vivo («6 de 108»). **Lista con comas y rangos** (más permisivo que tcpMDT); **sin polilínea, área ni desarrollo** (fuera de alcance) |
| RF-2 cota | ✔ (◐ absoluta+superficie) | `p2`, `p17b`, `p17c`; con «cota de la superficie» un punto fuera no cambia. **Absoluta con superficie: de diseño propio (el valor no se usa)**, no observada |
| RF-3 códigos | ✔ | `p3`, `p4`, `p17d` (sustituir el código completo) |
| RF-4 capa | ✔ | `p6`; capa elegida; nombres de capa limpiados |
| RF-5 nivel | ✔ | `p5`; 7.º valor de la XData (los puntos de siempre no cambian: nivel 0 no se escribe) |
| RF-6 grupos | ✔ | `p15`; `ITCP_GRUPOS`; se actualizan al renumerar y borrar; en vivo `ITPUNGRUPO` |
| RF-7 renumerar | ✔ | `p7`, `p8`; no aplica si repetiría nombres (**mejora sobre tcpMDT**); alfanuméricos: no se renumeran |
| RF-8 filtrar | ✔ | `p1`, `p17e`; conserva el de menor número (en cadena: recorrido por número); borrar o mover a capa |
| RF-9 mezclar | ✔ (◐ diálogo) | `p13`; informa **nombre y coordenada** existentes. **No se probó dentro del diálogo de `ITPUNIMP`** |
| RF-10 girar | ✔ | `p9`, `p17g`, `p17h`, `p17i`: gradianes, sentido horario, absoluto/relativo con referencia, origen por punto |
| RF-11 trasladar | ✔ | `p10`, `p17f`: relativo y absoluto con Z |
| RF-12 interpolar | ✔ (◐ métodos) | `p11` (número); **distancia, incrementos, cota y coordenadas son de diseño propio** (no observados) |
| RF-13 rejilla | ✔ (◐ triangular) | `p12`; **triangular y zigzag de diseño propio**; el borde lejano no entra |
| RF-14 pendiente | ✔ | `p16`–`p16d` (plano inclinado por el punto de partida, con la dirección de la primera coordenada; sin superficie) |
| RF-15 comparar | ✔ | tabla de tcpMDT (puntos 37-47, fuera de superficie con «--»); resumen propio; ventana y CSV en vivo |
| RF-16 transacción y deshacer | ✔ | un solo `U` revierte 97 puntos; no cambia el bloque ni los atributos visibles; aviso de superficie en vez de destruirla |
| RF-17 comandos, cinta, ayuda | ✔ | 13 comandos `ITPUN…`, panel «Edición de puntos» (54 botones en total), `ITAYUDA`, README |
| RF-18 opciones y vista previa | ✔ | `PointEditOptions` + 12 vistas previas (11 de operación y la de selección); capturas de selección, cota, giro y rejilla |
| RF-19 rendimiento | ✔ | 50.000 puntos: ver arriba |

## 3. Criterios de finalización
1. **Cotas, códigos, capa y nivel:** ✔ `p2`–`p6` en `CoreTests` y en BricsCAD.
2. **Renumerar:** ✔ `p7` y `p8`.
3. **Filtrar:** ✔ 101 → 97 con los mismos eliminados.
4. **Girar y trasladar:** ✔ `p9` y `p10` (10⁻³).
5. **Mezclar:** ✔ en el núcleo (`p13`); en vivo se descartan el 5 y el 15 por nombre; el 7001 solo se rechaza si coincide con un punto del dibujo.
6. **Crear:** ✔ `p11`, `p12` (BricsCAD: la rejilla da los mismos 6 puntos). La interpolación en vivo se comprobó por aritmética (los volcados de tcpMDT parten de otra posición de los puntos 5 y 15).
7. **Grupos:** ✔ `5-35` → 5, 15, 25, 35 y actualización al renumerar.
8. **Pendiente y comparación:** ✔ oráculos `p16b`–`p16d` y la tabla de §25.12.
9. **Deshacer:** ✔ en BricsCAD V25.
10. `CoreTests`, compilación y prueba en vivo: ✔; AutoCAD: sin compilar aquí.

## 4. Reservas y lo que NO se ha probado
- **AutoCAD:** no compilable aquí. `PointEditService` usa solo la API común, medida en BricsCAD (XData con 7 valores, `Xrecord` en un diccionario, `GetObject(…, forceOpenOnLockedLayer)`, `TransformBy` de bloques con atributos). **Lo comprobará Álvaro.** En AutoCAD los atributos se arrastran con el bloque; el código lo comprueba y lo corrige si hiciera falta.
- **Diálogos sin recorrer en vivo:** `ITPUNTRASL`, `ITPUNFILTRO`, `ITPUNRENUM`, `ITPUNINTERP` e `ITPUNPEND` (y `ITPUNGIRAR` solo hasta su cuadro de opciones) se ejecutaron con la sonda, que usa el mismo código; y la operación **Mezclar dentro del diálogo de `ITPUNIMP`**.
- **No observado en tcpMDT (decisiones de diseño propias):** absoluta con superficie, métodos de interpolar distintos de «Número», rejilla triangular y en zigzag, qué pasa en el filtro en cadena, cómo trata tcpMDT los alfanuméricos al renumerar, la dirección de una rejilla girada.
- **Diferencias con tcpMDT (conocidas):** (1) IM-Terra avisa también de los **nombres repetidos al mezclar** y no aplica una **renumeración que repetiría nombres**; (2) la lista de números admite **comas y rangos**; (3) **un `U` deshace cada operación** (tcpMDT no); (4) la **superficie no se destruye** al mover puntos: se avisa; (5) «Comparar» añade un resumen; (6) los puntos nuevos usan la capa de puntos de IM-Terra (`ITCP-PUNTOS`), no `PUNTOS`.
- **Fuera de alcance (según la spec):** clasificar por niveles con la BDC, giro 3D, mover y puntos disponibles, selección por polilínea/área/desarrollo, puntos `PUNTO MDT V5`.
- **Formato de datos:** el nivel va como **7.º valor de la XData `INGEMISUR_TCP`** (solo si es distinto de 0, así los puntos de siempre no cambian y las versiones anteriores leen igual) y los grupos en el diccionario nuevo **`ITCP_GRUPOS`**; una versión anterior de IM-Terra ignora ambos.
- **Incidentes de prueba:** el puente de BricsCAD tarda tras cada reinicio (los primeros `NETLOAD` dan tiempo agotado y hay que repetirlos); `SECURELOAD` no se tocó (el clasificador lo denegó) y `NETLOAD` funcionó igualmente. BricsCAD se reinició tres veces con dibujos de prueba sin guardar; los comandos reales guardaron sus opciones en tu `%APPDATA%\IMTerra\config.xml` y **se restauró** a la copia anterior a las pruebas (la de después queda en el directorio temporal de la sesión como `config_despues_021.xml`); `ITCP_SIN_MENU=1` evitó anotar el menú en tu `.cui`.
