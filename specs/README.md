# Hoja de ruta de IM-Terra

Una SPEC por funcionalidad (`specs/NNN-nombre/`), con su `spec.md`, `tasks.md` y, cuando se planifica, `plan.md`. Metodología: [`docs/sdd.md`](../docs/sdd.md). Principios: [`docs/constitution.md`](../docs/constitution.md). Plataformas: [`docs/plataformas.md`](../docs/plataformas.md).
Las letras (A, B, C…) son la nomenclatura de fases que ya usaba el proyecto; D-G son las que estaban pendientes y H-M son las nuevas.

**Estados:** `Hecha (retroactiva)` = construida antes de adoptar SDD (la spec describe lo que existe). `Borrador` = spec escrita, pendiente de clarificar y aprobar. Ninguna spec en `Borrador` se implementa hasta que se apruebe (constitución, principio 1).

## Mapa

| Fase | SPEC | Contenido | Estado | Estimación (días-persona) |
|---|---|---|---|---|
| 0 | [000-validacion-en-pantalla](000-validacion-en-pantalla/spec.md) | Probar en el AutoCAD del equipo lo construido y no comprobado | Borrador | 2-3 |
| — | [001-base-mdt](001-base-mdt/spec.md) | Puntos, superficies, curvado, etiquetado y cotas | Hecha (retroactiva) | — |
| A | [002-datos-abiertos](002-datos-abiertos/spec.md) | Edificios y parcelas del Catastro, viales del IGN | Hecha (retroactiva) | — |
| B | [003-vegetacion](003-vegetacion/spec.md) | Árboles y zonas verdes desde MDS y ortofoto | Hecha (retroactiva) | — |
| C | [004-viales](004-viales/spec.md) | Seguir pista, bordes, asfalto/tierra, uniones | Hecha (retroactiva); 1 mejora abierta | 2-4 (mejora) |
| D | [005-superficies-avanzadas](005-superficies-avanzadas/spec.md) | Líneas de rotura, contorno e islas, escribir `.SUP` | Borrador | 12-20 |
| E1 | [006-ejes-y-rasantes](006-ejes-y-rasantes/spec.md) | Ejes con clotoides y rasantes | Borrador | 15-25 |
| E2 | [007-plataformas-y-taludes](007-plataformas-y-taludes/spec.md) | Plataformas y taludes | Borrador | 15-25 |
| E3 | [008-cubicacion](008-cubicacion/spec.md) | Desmonte y terraplén entre dos superficies | Borrador | 8-12 |
| F1 | [009-listados](009-listados/spec.md) | Listados de puntos y perfiles (tabla, Excel) | Borrador | 5-8 |
| F2 | [010-dibujo-por-codigos](010-dibujo-por-codigos/spec.md) | Líneas y símbolos automáticos por código de punto | Borrador | 8-12 |
| G | [011-instalacion-y-actualizacion](011-instalacion-y-actualizacion/spec.md) | Paquete, instalador y aviso de nuevas versiones | Hecha (retroactiva); 4 tareas abiertas | 2-3 |
| H1 | [012-capa-de-compatibilidad-cad](012-capa-de-compatibilidad-cad/spec.md) | Una fuente para AutoCAD y BricsCAD (y ZWCAD) | **Aprobada** y **plan aprobado** (2026-11-02); en curso: T2 y T3.1-T3.5 hechas | 8-12 |
| H2 | [013-autocad-2025-net8](013-autocad-2025-net8/spec.md) | AutoCAD 2025 y posteriores (.NET 8) | Borrador (prioridad baja: la oficina usa 2018, 2020 y 2024) | 4-8 |
| H3 | [014-zwcad](014-zwcad/spec.md) | ZWCAD | Borrador; **aplazada** (sin acceso a ZWCAD) | 10-18 |
| H4 | [015-bricscad](015-bricscad/spec.md) | BricsCAD (Pro o superior) | Borrador; base técnica en la 012 (T3), prueba a cargo de un compañero | 12-22 |
| I | [016-perfiles](016-perfiles/spec.md) | Perfiles longitudinales y transversales, sentido, intersecciones | Hecha (retroactiva) | — |
| J | [017-presentaciones](017-presentaciones/spec.md) | Retícula de coordenadas y escala del cajetín | Hecha (retroactiva) | — |
| K | [018-imagenes-y-georreferencia](018-imagenes-y-georreferencia/spec.md) | Imágenes, fichero de mundo, georreferencia por puntos | Hecha (retroactiva) | — |
| L | [019-plataforma-qgis](019-plataforma-qgis/spec.md) | Estudio de viabilidad y coste de una versión para QGIS | Borrador (estudio hecho) | 5 (prueba) / 20-30 (mínimo) / 120-170 (paridad) |
| M | [020-ficheros-de-vial](020-ficheros-de-vial/spec.md) | Lectura de `.EJE`, `.LON`, `.TRA`, `.RAS`, `.PER`, `.SOB`, `.PRJ` y escritura de `.EJE`, `.LON`, `.TRA`, `.RAS` (núcleo, sin comandos) | Borrador | 8-12 |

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
