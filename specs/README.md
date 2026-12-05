# Hoja de ruta de IM-Terra

Una SPEC por funcionalidad (`specs/NNN-nombre/`), con su `spec.md`, `tasks.md` y, cuando se planifica, `plan.md`. Metodología: [`docs/sdd.md`](../docs/sdd.md). Principios: [`docs/constitution.md`](../docs/constitution.md). Plataformas: [`docs/plataformas.md`](../docs/plataformas.md).
Las letras (A, B, C…) son la nomenclatura de fases que ya usaba el proyecto; D-G son las que estaban pendientes y H-M son las nuevas.

**Estados:** `Hecha (retroactiva)` = construida antes de adoptar SDD (la spec describe lo que existe). `Hecha` / `Hecha con reservas` = desarrollada con SDD y validada RF por RF (cada carpeta lleva su `validacion.md` con las reservas; las specs en varias partes, a/b/c, las reúnen en un solo `spec.md`, `plan.md` y `tasks.md`). `Borrador` = spec escrita, pendiente de clarificar y aprobar. Ninguna spec en `Borrador` se implementa hasta que se apruebe (constitución, principio 1).

## Mapa

| Fase | SPEC | Contenido | Estado | Estimación (días-persona) |
|---|---|---|---|---|
| 0 | [000-validacion-en-pantalla](000-validacion-en-pantalla/spec.md) | Probar en el AutoCAD del equipo lo construido y no comprobado | Borrador | 2-3 |
| — | [001-base-mdt](001-base-mdt/spec.md) | Puntos, superficies, curvado, etiquetado y cotas | Hecha (retroactiva) | — |
| A | [002-datos-abiertos](002-datos-abiertos/spec.md) | Edificios y parcelas del Catastro, viales del IGN | Hecha (retroactiva) | — |
| B | [003-vegetacion](003-vegetacion/spec.md) | Árboles y zonas verdes desde MDS y ortofoto | Hecha (retroactiva) | — |
| C | [004-viales](004-viales/spec.md) | Seguir pista, bordes, asfalto/tierra, uniones | Hecha (retroactiva); 1 mejora abierta | 2-4 (mejora) |
| D | [005-superficies-avanzadas](005-superficies-avanzadas/spec.md) | Líneas de rotura, contorno e islas, escribir `.SUP` | Hecha (20/11/2026) | 12-20 |
| E1 | [006-ejes-y-rasantes](006-ejes-y-rasantes/spec.md) | Ejes con clotoides y rasantes | Hecha: 006a a 006d (22-23/11/2026) | 15-25 |
| E2 | [007-plataformas-y-taludes](007-plataformas-y-taludes/spec.md) | Plataformas y taludes | Hecha con reservas (23/11/2026) | 15-25 |
| E3 | [008-cubicacion](008-cubicacion/spec.md) | Desmonte y terraplén entre dos superficies | Hecha (20/11/2026) | 8-12 |
| F1 | [009-listados](009-listados/spec.md) | Listados de puntos y perfiles (tabla, Excel) | Hecha con reservas (21/11/2026) | 5-8 |
| F2 | [010-dibujo-por-codigos](010-dibujo-por-codigos/spec.md) | Líneas y símbolos automáticos por código de punto | Hecha con reservas (21/11/2026) | 8-12 |
| G | [011-instalacion-y-actualizacion](011-instalacion-y-actualizacion/spec.md) | Paquete, instalador y aviso de nuevas versiones | Hecha (retroactiva); 4 tareas abiertas | 2-3 |
| H1 | [012-capa-de-compatibilidad-cad](012-capa-de-compatibilidad-cad/spec.md) | Una fuente para AutoCAD y BricsCAD (y ZWCAD) | **Aprobada** y **plan aprobado** (2026-11-02); en curso: T2 y T3.1-T3.5 hechas | 8-12 |
| H2 | [013-autocad-2025-net8](013-autocad-2025-net8/spec.md) | AutoCAD 2025 y posteriores (.NET 8) | Borrador (prioridad baja: la oficina usa 2018, 2020 y 2024) | 4-8 |
| H3 | [014-zwcad](014-zwcad/spec.md) | ZWCAD | Borrador; **aplazada** (sin acceso a ZWCAD) | 10-18 |
| H4 | [015-bricscad](015-bricscad/spec.md) | BricsCAD (Pro o superior) | Hecha (20/11/2026); probada en BricsCAD V25, falta AutoCAD | 12-22 |
| I | [016-perfiles](016-perfiles/spec.md) | Perfiles longitudinales y transversales, sentido, intersecciones | Hecha (retroactiva) | — |
| J | [017-presentaciones](017-presentaciones/spec.md) | Retícula de coordenadas y escala del cajetín | Hecha (retroactiva) | — |
| K | [018-imagenes-y-georreferencia](018-imagenes-y-georreferencia/spec.md) | Imágenes, fichero de mundo, georreferencia por puntos | Hecha (retroactiva) | — |
| L | [019-plataforma-qgis](019-plataforma-qgis/spec.md) | Estudio de viabilidad y coste de una versión para QGIS | Borrador (estudio hecho) | 5 (prueba) / 20-30 (mínimo) / 120-170 (paridad) |
| M | [020-ficheros-de-vial](020-ficheros-de-vial/spec.md) | Lectura de `.EJE`, `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB`, `.PRJ` y escritura de `.EJE`, `.LON`, `.TRA`, `.RAS` (núcleo, sin comandos) | Hecha (núcleo, sin comandos) | 8-12 |
| — | [021-edicion-de-puntos](021-edicion-de-puntos/spec.md) | Edición y utilidades de puntos (13 comandos) | Hecha con reservas (21/11/2026) | — |
| — | [022-edicion-mallas-y-curvas](022-edicion-mallas-y-curvas/spec.md) | Edición de mallas (022a) y de curvas de nivel (022b) | Hecha con reservas (21/11/2026) | — |
| — | [023-mapas-del-terreno](023-mapas-del-terreno/spec.md) | Mapas del terreno: alturas, pendientes, orientaciones, rugosidad y visibilidad | Hecha con reservas (21/11/2026) | — |
| — | [024-transformaciones-de-coordenadas](024-transformaciones-de-coordenadas/spec.md) | Transformaciones de coordenadas y sistemas locales (fase 1) | Fase 1 hecha con reservas (22/11/2026) | — |
| — | [028-peraltes-y-sobreanchos](028-peraltes-y-sobreanchos/spec.md) | Peraltes y sobreanchos (`.PER` y `.SOB` generados como tcpMDT) | Hecha con reservas (23/11/2026) | — |
| — | [029-hojas-y-utilidades](029-hojas-y-utilidades/spec.md) | Hojas (029a) y utilidades de dibujo (029b) | Hecha con reservas (23/11/2026) | — |
| — | [032-segmentos-firmes-e-intersecciones](032-segmentos-firmes-e-intersecciones/spec.md) | Segmento de vial propio `.ITSEG` (032a) | 032a hecha con reservas (24/11/2026); 032b1 (capas de firme y medición) hecha con reservas (25/11/2026); 032b2 (Mediciones de Firmes y dibujo de capas) hecha con reservas (26/11/2026); 032c (unidades de obra y presupuesto con BC3) hecha con reservas, sin oráculo (26/11/2026); 032d1 (eje y rasante del enlace de una bocina) hecha con reservas, sin oráculo de entrada (26/11/2026); 032d2 (transversales, sección con peralte y terreno modificado) hecha con reservas, sin oráculo (26/11/2026) | — |
| — | [038-mediciones-de-areas](038-mediciones-de-areas/spec.md) | Mediciones de áreas: Listado de Áreas y Mediciones de Plataforma, de Transversales y de Taludes de un segmento | Hecha con reservas (27/11/2026; en `desarrollo_samuel`, sin subir; oráculos de tcpMDT con los perfiles de Ejemplo10, sin oráculo para geología, muros y alzado con pendiente) | 007, 032, 034, 036 |
| — | [039-cubicacion-por-segmento](039-cubicacion-por-segmento/spec.md) | Cubicación por segmento: Listado de Cubicación y Listado de Volúmenes de un segmento | Hecha con reservas (27/11/2026; en `desarrollo_samuel`, sin subir; oráculos de tcpMDT con los perfiles de Ejemplo10, sin oráculo para tierra vegetal y desbroce) | 038, 036 |
| — | [040-obra-ejecutada](040-obra-ejecutada/spec.md) | Obra ejecutada: Listado de Obra Ejecutada de un segmento frente a un `.TRA` del estado actual | Hecha con reservas (27/11/2026; en `desarrollo_samuel`, sin subir; totales a 0,003 m² y ejecutada idéntica en 111 a 113 de los 115 primeros PK; cinco PK sin la regla de tcpMDT; estados de 25 y 50 % sintéticos) |
| — | [041-certificacion-rapida](041-certificacion-rapida/spec.md) | Certificación rápida: obra ejecutada de un segmento a partir de puntos medidos sobre el eje | Hecha con reservas (28/11/2026; en `desarrollo_samuel`, sin subir; cotas a 0,002, terraplén ejecutado a ±3 % y porcentaje a 2 puntos con un modelo propio del estado actual; primer y último PK y cota medida sobre la teórica sin replicar) |
| — | [027-bases-y-replanteo](027-bases-y-replanteo/spec.md) | Bases de replanteo (bloque BASE, `.BSE`) y replanteo por eje, por PK y desplazamiento y por puntos (polar, bisección y cero recíproco) | Hecha con reservas (28/11/2026; en `desarrollo_samuel`, sin subir; `.BSE`, lista de 67 PK y cinco textos idénticos a los de tcpMDT, azimut a 0,004 gon; comandos de bases sin observar según el manual; sin los listados por segmento, la 027b) |
| — | [027b-listados-de-replanteo-por-segmento](027b-listados-de-replanteo-por-segmento/spec.md) | Listados de replanteo de un segmento (`ITREPSEGMENTO`: líneas, cotas, plataformas, cunetas, taludes y capas) y de unos transversales (`ITREPTRANSVERSALES`), con bases, contrastados con tcpMDT | Hecha con reservas (30/11/2026) | 027, 038 |
| — | [042-comparar-superficies](042-comparar-superficies/spec.md) | Superficies del trabajo (`ITSUPCONJUNTO`) y comparación de varias superficies en un mismo perfil transversal o longitudinal (`ITCOMPARAR`), con relleno, áreas, volúmenes y un `.TRA`/`.LON` por superficie | Hecha con reservas (28/11/2026; en `desarrollo_samuel`, sin subir; `.TRA`, áreas y volúmenes como tcpMDT con Ejemplo03; la posición del dibujo de «Dibujar en Fases» no se verificó; sin superficies del dibujo; AutoCAD sin probar) |
| — | [043-movimientos-de-tierras](043-movimientos-de-tierras/spec.md) | Movimientos de tierras (`ITMOVTIERRAS`): explanada o plataforma con taludes contra el terreno desde una polilínea cerrada y una cota (por cota de explanada o de terreno, volumen objetivo), `ITSUPVACIAR` e `ITSUPFUSIONAR`; superficie nueva en un `.SUP` y en el conjunto | Hecha con reservas (28/11/2026; en `desarrollo_samuel`; Terreno2, Terreno3 y Terreno4 de tcpMDT reproducidos con ΔZ < 1 mm; variantes solo desmonte/terraplén incluidas; cóncavas sin oráculo; AutoCAD sin probar) |
| — | [044-diagrama-de-masas](044-diagrama-de-masas/spec.md) | Diagrama de masas (`ITMASAS`): volumen por tramo de dos `.TRA` o de un segmento (curva por tramos o bloques D1, T1…) con las capas de tcpMDT, vertederos, acopios, tabla de costes y movimientos de tierras con su distancia y coste, y `.DMS` propio de texto | Hecha con reservas (29/11/2026) | 036, 039 |
| — | [045-menu-como-mdt25](045-menu-como-mdt25/spec.md) | El menú «IM-Terra» de la barra de BricsCAD con la estructura del menú MDT25 (25 submenús, 639 entradas), las pendientes visibles y las órdenes propias aparte | Hecha con reservas (30/11/2026) | 033, 015 |
| — | [046-superficies-sencillas](046-superficies-sencillas/spec.md) | Superficie a partir de malla, representar como (caras, sólidos, polilíneas, policara), rellenar huecos, caída de gota y borrar superficie; superficies con zonas unidas por un vértice | Hecha con reservas (30/11/2026) | 005, 022a, 045 |
| — | [047-talud-y-relleno](047-talud-y-relleno/spec.md) | Movimientos de tierras: talud desde un contorno hasta otra superficie (hacia dentro o hacia fuera) y relleno de un hueco a una cota | Hecha con reservas (30/11/2026) | 005, 008, 042, 043, 046 |
| — | [048-geotecnia](048-geotecnia/spec.md) | Geotecnia: prospecciones (profundidad de cada capa en los puntos), su listado y borrado, y la superficie de una capa como malla | Hecha con reservas (30/11/2026) | 001, 005, 009, 021, 022a, 045 |
| — | [049-edicion-de-curvado](049-edicion-de-curvado/spec.md) | Edición de curvado: cotas especiales, detectar errores, modificar curvas, añadir vértices y borrar curvado | Hecha con reservas (01/12/2026) | 001, 022b, 045 |
| — | [050-lineas-de-rotura](050-lineas-de-rotura/spec.md) | Líneas de rotura: crear (puntos, números, intervalo, código, contorno, islas, paralela) y editar (modificar, 2D, 3D, cotas de superficie) | Hecha con reservas (01/12/2026) | 005, 021, 045, 049 |
| — | [051-lineas-de-rotura-verificar-e-intercambiar](051-lineas-de-rotura-verificar-e-intercambiar/spec.md) | Líneas de rotura: verificar (vértices sueltos, puntos en línea, cruces, cotas, segmentos fuera de la superficie), siguiente error, margen, borrar errores, exportar e importar `.ROT` (TCP y ASCII) | Hecha con reservas (02/12/2026) | 050, 005, 021, 045 |
| — | [052-lineas-de-rotura-calcular-talud](052-lineas-de-rotura-calcular-talud/spec.md) | Líneas de rotura: calcular talud (contacto de los taludes de una polilínea abierta o cerrada con la superficie, por tramo, esquinas redondeadas, líneas de rotura y peines) | Hecha con reservas (02/12/2026) | 047, 050, 051, 005, 045 |
| — | [053-puntos-crear-puntos](053-puntos-crear-puntos/spec.md) | Puntos: crear puntos desde los vértices de una superficie, un eje y sus transversales o su longitudinal; atributos a texto; entrada de puntos en tabla | Hecha con reservas (02/12/2026) | 001, 021, 034a |
| — | [054-puntos-modificar-y-localizar](054-puntos-modificar-y-localizar/spec.md) | Puntos: buscar punto, abrir hipervínculo, cambiar escala, formato e incertidumbres, girar 3D e intercambio de ejes (polilíneas y fichero) | Hecha con reservas (04/12/2026) | 001, 021, 053 |
| — | [055-puntos-codigos-y-resto](055-puntos-codigos-y-resto/spec.md) | Puntos: clasificar por niveles, asignar códigos desde polilíneas, listado de códigos diferentes (y añadir a una BDC propia), rotular puntos, comparación de dos ficheros de puntos e insertar nube de puntos | Hecha con reservas (04/12/2026) | 001, 010, 021, 053, 054 |
| — | [056-alineaciones-dibujo-de-elementos](056-alineaciones-dibujo-de-elementos/spec.md) | Alineaciones: recta, curva y clotoide aisladas (también entre dos radios finitos), curva por origen y centro y por tres puntos, curva tangente a dos rectas o curvas, recta entre curvas, clotoides entre rectas y entre curvas, clotoides tangentes y la paleta *Dibujar Alineaciones*; elementos encadenados con PK y lectura de los de tcpMDT | Hecha con reservas (05/12/2026) | 006, 020, 045 |
| — | [057-alineaciones-edicion-y-agrupacion](057-alineaciones-edicion-y-agrupacion/spec.md) | Alineaciones: editar (lista «Alineaciones» y «Edición de Curva» con clotoide-curva-clotoide asimétrica), borrar, partir, unir, copiar, desplazar, girar, sustituir, adaptar a rectas, conectar, agrupar, desagrupar y convertir a eje (con la clotoide entre dos radios también en el eje y en su .EJE); grupos de IM-Terra y de tcpMDT cambiados en el sitio | Hecha con reservas (05/12/2026) | 056, 006, 020, 045 |
| — | [033-menu-barra-bricscad](033-menu-barra-bricscad/spec.md) | Menú «IM-Terra» en la barra de BricsCAD | Hecha con reservas (21/11/2026) | — |
| — | [034-transversales-como-fichero](034-transversales-como-fichero/spec.md) | Transversales como fichero `.TRA`: obtener y editar (034a), dibujar (034b), crear (034c) | Hecha con reservas (24-25/11/2026) | — |
| — | [035-guitarras](035-guitarras/spec.md) | Guitarras definibles: `.ITGTR`, importación de `.GTR` | Hecha con reservas (25/11/2026) | — |
| — | [036-cubicacion-por-perfiles](036-cubicacion-por-perfiles/spec.md) | Cubicación por perfiles: diferencia de dos `.TRA` | Hecha con reservas (25/11/2026) | — |
| — | [037-esviados-y-editor](037-esviados-y-editor/spec.md) | Transversales esviados `.TRE` (037a) y editor de perfiles por P.K. (037b) | Hecha con reservas (25/11/2026) | — |

Estimaciones: días de trabajo efectivo de una persona desarrolladora con asistente de IA, incluyendo pruebas y revisión; por analogía con funciones ya construidas, con una incertidumbre de ±40 %. No incluyen licencias de los CAD ni tiempo de validación del equipo.

## Orden recomendado

1. **011 (tareas abiertas) y GitHub**: origen de versiones y primera subida; desbloquea el trabajo en pareja.
2. **012 (H1)**, cuanto antes: cada función nueva que se escriba sin la capa de compatibilidad añade trabajo de migración. Incluye una *prueba de humo* en ZWCAD y BricsCAD antes de comprometer el diseño.
3. **000** en paralelo, con el equipo en pantalla, para tener una base validada.
4. **015** (BricsCAD), con la prueba de humo de la 012 hecha por el compañero. **014** (ZWCAD) aplazada hasta tener acceso. **013** (AutoCAD 2025+) baja de prioridad: la oficina usa AutoCAD 2018, 2020 y 2024.
5. **005 (D)**, base de E y F, y después **006-008 (E)** y **009-010 (F)**. Cada una nace ya compatible con la matriz de plataformas.
6. **019 (L)**: decidir QGIS cuando H1 esté cerrada; si se hace, empezar por la opción «mínima» del estudio.
7. **004**: la mejora abierta (detección en zonas llanas) cuando haya un caso real que la reclame.

## Cómo se trabaja una SPEC

`Borrador` → se hacen las preguntas de clarificación → `Aprobada` → plan → tareas afinadas → implementación subtarea a subtarea → validación RF por RF → `Hecha`. Los `tasks.md` de las specs en `Borrador` son un **esbozo** del trabajo previsto: se afinan tras aprobar spec y plan.
