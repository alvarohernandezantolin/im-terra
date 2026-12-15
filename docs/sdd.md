# Desarrollo guiado por especificaciones (SDD) en IM-Terra

IM-Terra se desarrolla con **Spec-Driven Development**, siguiendo la guía de MoureDev [hello-sdd](https://github.com/mouredev/hello-sdd) (licencia Apache-2.0).
La idea: no se programa a partir de prompts sueltos sino de una **especificación acordada**; el agente implementa una tarea cada vez y se valida contra la spec.

## Flujo

Constitución → Spec → Clarificación → Plan → Tareas → Implementación (una subtarea cada vez, tests primero) → Validación → Cambio (primero la spec, luego el código).

| Paso | Artefacto | Quién lo aprueba |
|---|---|---|
| 1. Constitución | `docs/constitution.md` (principios innegociables) | Responsables del proyecto |
| Contexto del agente | `AGENTS.md` (y `CLAUDE.md` = `@AGENTS.md`) | — |
| 2. Spec | `specs/NNN-nombre/spec.md`: QUÉ y POR QUÉ, RF en EARS | **Aprobación expresa** antes de planificar |
| 3. Clarificación | Revisión de la spec como QA: ambigüedades, contradicciones, casos límite, choques con la constitución | — |
| 4. Plan | `specs/NNN-nombre/plan.md`: CÓMO, sin código | Aprobación expresa antes de las tareas |
| 5. Tareas | `specs/NNN-nombre/tasks.md`: tareas y subtareas con «Hecho cuando» | — |
| 6. Implementación | Código y tests, **una subtarea cada vez** | Revisión (PR) |
| 7. Validación | Recorrido RF por RF: qué prueba lo cubre y su resultado; veredicto «¿spec cumplida?» | Responsables |

## Convenciones

**Carpetas.** `specs/NNN-nombre-en-kebab/` con tres ficheros; `NNN` son tres dígitos, el siguiente libre. La hoja de ruta detallada (fases A, B, C…, estado, orden y estimaciones) está en `specs/README.md`.

**Las specs son locales.** La carpeta `specs/` está en `.gitignore`: cada desarrollador lleva allí sus specs, su hoja de ruta y sus validaciones, y no se suben al repositorio (que es público). Cada uno puede llevar specs distintas para funciones distintas; si dos usan el mismo número no pasa nada, porque no se mezclan. Lo que cada uno tiene entre manos se resume en la hoja de ruta pública, [`hoja-de-ruta.md`](hoja-de-ruta.md), sin detalles; los PR citan la subtarea y el RF de la spec local.

**Spec.** Plantilla de hello-sdd (`samples/spec.md`) con una cabecera añadida (Estado, Fase, Depende de, Estimación):
*Contexto y objetivo · Usuarios · Historias (`H1`…) · Requisitos funcionales · Requisitos no funcionales · Casos límite · Fuera de alcance · Criterios de finalización · Dudas abiertas.*
- Requisitos como `RF-n` en notación **EARS**: ubicuo (`EL SISTEMA <hará>`), evento (`CUANDO <disparador>, EL SISTEMA <hará>`), estado (`MIENTRAS <estado>, EL SISTEMA <hará>`), opcional (`DONDE <característica>, EL SISTEMA <hará>`), no deseado (`SI <condición>, ENTONCES EL SISTEMA <hará>`).
- Un requisito, una frase; sin adjetivos no medibles («rápido», «robusto»); cada RF verificable.
- La spec no lleva stack, nombres de ficheros, esquemas ni algoritmos: eso va en el plan.
- Lo que no se sabe: `[NECESITA ACLARACIÓN: pregunta concreta]`. Nunca se rellena un hueco inventando.
- **Estado**: `Borrador` → `Clarificada` → `Aprobada` → `Planificada` → `En curso` → `Hecha`. Las funciones anteriores a esta metodología están como `Hecha (retroactiva)`: su spec describe lo que ya existe, sin plan.

**Tareas.** Se escriben como en hello-sdd (`Tn. Título. (RF-x) Hecho cuando: …`, checkboxes `- [ ]` / `- [x]`), con una ampliación: cada tarea se divide en **subtareas** `Tn.m`. La *subtarea* es la unidad que se entrega al agente (20-60 min, una cada vez); la *tarea* agrupa subtareas con un resultado verificable. Una tarea se marca hecha cuando lo están todas sus subtareas y se cumple su «Hecho cuando».

**Definición de hecho** (constitución, principio 4): compila, `CoreTests` en verde y la prueba sin interfaz que corresponda; si cambia lo que ve el usuario, el README y `ITAYUDA` actualizados.

**Git.** Rama por spec o por tarea (`spec/012-compatibilidad-cad`, `feature/...`); el PR cita las subtareas (`T2.3`) y los RF que cubre. El número de versión lo sube quien publica (`docs/DESPLIEGUE.md`).

**Cambios.** Un requisito nuevo o modificado empieza por la spec: se edita, se muestra el diff y, aprobado, se baja al plan y a las tareas.

## Prompts por fase (adaptados de hello-sdd)

| Fase | Prompt esencial |
|---|---|
| Spec | «NO escribas código. Lee `docs/constitution.md` y las specs existentes. Hazme preguntas de una en una (máx. 6) sobre casos límite, errores y alcance y genera `specs/NNN-…/spec.md` con RF numerados en EARS, fuera de alcance y criterios de finalización. Sólo el QUÉ y el POR QUÉ.» |
| Clarificación | «Revisa la spec como un QA profesional: ambigüedades, contradicciones, casos límite ausentes, conflictos con la constitución. Sólo detecta, no resuelvas.» |
| Plan | «Lee constitución y spec. Sin código: genera `plan.md` con módulos, decisiones justificadas (con la alternativa descartada), riesgos y estrategia de pruebas. Indica qué RF cubre cada parte.» |
| Tareas | «Divide el plan en tareas con subtareas de 20-60 min, ordenadas por dependencia, cada una con sus RF y un “Hecho cuando:” verificable. Con checkboxes.» |
| Implementación | «Implementa SOLO la subtarea Tn.m de `specs/NNN-…/tasks.md`. Tests primero. Compila y pasa las pruebas; muéstrame el resultado. Marca la subtarea y PÁRATE.» |
| Validación | «Recorre la spec RF por RF: qué prueba cubre cada uno y su resultado. Veredicto final: ¿spec cumplida?» |
| Cambio | «Nuevo requisito: …. NO toques código: actualiza primero la spec y muéstrame el diff.» |

## Diferencias con hello-sdd

- Las tareas llevan subtareas (hello-sdd usa tareas planas de menos de 30 minutos).
- La spec lleva una cabecera de estado y dependencias y las fases tienen letra (A, B, C…) además de número, para conservar la nomenclatura que ya usaba el proyecto.
- Se admite `Hecha (retroactiva)` para lo construido antes de adoptar SDD.
- El idioma de todo es el castellano; los identificadores de código, en inglés.
