# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Qué es este proyecto

Dos rutinas AutoLISP para AutoCAD de INGEMISUR, S.L. (ingeniería de minas y geomática), cada una en un único archivo .lsp autocontenido, sin compilar:

- **`AUTOESC.lsp` (v11)** — comandos `AUTOESC` / `AE`. Actualiza el cajetín de planos: la escala numérica (`1:10.000`) y los 6 rótulos de la escala gráfica (regleta), en **todas** las inserciones del bloque `AE_ESCALAS` de la **presentación actual**. Nunca llamarlo `ESCALAS`: ese nombre lo usan otros programas de perfiles para la escala de perfiles (renombrado en v11).
- **`RETICULA.lsp` (v6)** — comandos `RETICULA` / `BORRARETICULA`. Dibuja una retícula de coordenadas (ticks, cruces y etiquetas ETRS89) sobre un viewport en espacio papel, en la capa bloqueada `MARCO COORDENADAS`. Soporta viewports girados (twist deducido de esquinas reales vía `TRANS`, no de DXF 51).

Archivos acompañantes: `ESCALAS.dwg` (bloque maestro del cajetín; pendiente de guardar como `AE_ESCALAS.dwg`, ya que al insertar un archivo el nombre del bloque es el nombre del archivo) y `Manual_AUTOESC.md` (manual de usuario con historial completo; hay un `Manual_RETICULA.md` equivalente fuera de esta carpeta que sirve de espejo de estilo).

Criterio rector de diseño del usuario: **"baja resistencia"** — mínimo número de gestos, sin precisión de puntería, sin cambios de modo ni pasos intermedios.

## Desarrollo y pruebas

No hay build, lint ni tests automatizados. El ciclo es:

1. Editar el .lsp (rebuild completo preferido frente a parche cuando cambia la lógica de fondo).
2. El usuario carga con `APPLOAD` en AutoCAD real y prueba; itera con correcciones directas.
3. **Cada versión nueva debe**: incrementar el número de versión, añadir la entrada al changelog inverso del encabezado (versión actual arriba), y actualizar el `princ` final de carga con el número de versión (es el chivato de qué copia está cargada; ya resolvió un incidente real). En AUTOESC, actualizar también `Manual_AUTOESC.md`.

Verificación mental de fórmulas — ejemplos validados: 1:500 → 0/2,5/5/7,5/10/12,5m · 1:10.000 → 0/50/100/150/200/250m · 1:50.000 → 0/250/500/750/1000/1250m.

## Reglas no negociables (acordadas con el usuario)

1. **No tocar la geometría de la regleta**: la barra física vale para todas las escalas; solo se escriben textos en atributos.
2. **Fórmulas de las marcas** (E = denominador): `M1`=0 · `M2`=E/200 · `M3`=E/100 · `M4`=E/100+E/200 · `M5`=E/100+2·(E/200) · `M6`=E/100+3·(E/200) con sufijo `"m"`.
3. **Cualquier escala admitida**: nunca `getint` (límite ±32.767; falló con 1:50.000). Entrada por `getpoint`+`initget 128` parseada con `distof`.
4. Actualiza **todas** las inserciones del bloque **de la presentación actual** en una sola ejecución — y **solo** las de esa presentación (desde v10, filtro DXF 410 = `CTAB`): el flujo de la oficina copia el bloque entre presentaciones de un mismo plano y cada layout debe conservar su propia escala.
5. **Prompt unificado**: clic o tecleo en el mismo prompt, sin Enter de cambio de modo.
6. **El clic no requiere precisión**: viewport localizado por **contención del punto**, nunca por designación (el entorno del usuario tiene polilíneas de marco superpuestas y `SELECTIONCYCLING` activo).
7. INSERT y atributos se fuerzan a la capa **`CAJETIN`** en cada ejecución (se crea si no existe).
8. Compatibilidad con **bloques dinámicos**: comparación por nombre efectivo (`EffectiveName` si disponible, si no `Name`, ambos con `strcase`).

Historia de diseño de la selección de viewport (para no regresionar): v4 `entsel` (fallaba con polilínea superpuesta) → v5 `ssget "_+.:E:S"` con filtro (exigía Enter para modo teclado) → v6 micro-ventana `"_C"` (exigía precisión, OSNAP imantaba) → **v7 contención de punto (definitivo)**.

## Arquitectura

### AUTOESC.lsp

- Config global al inicio: `esc:factor` (1000.0 = modelo en metros; mm→1, cm→10; síntoma de valor erróneo: escala ×1000 o ÷1000), `esc:nomblq` (`"AE_ESCALAS"`), `esc:capa` (`"CAJETIN"`).
- Bloque objetivo `AE_ESCALAS` con 7 ATTDEF (Preset), tags exactos: `ESC_NUM`, `M1`…`M6`.
- Escala de viewport: `N = (DXF 45 / DXF 41) · esc:factor` redondeado (`esc:vpescala`) — misma relación que usa RETICULA (`ps-h`/`ms-h`), lo que garantiza coherencia cajetín↔retícula.
- Entrada: `OSMODE` a 0 durante el prompt (guardado/restaurado en `osm`); bucle `while` con reintento; Enter en vacío cancela.
- Actualización: `ssget "_X"` de INSERT filtrado por presentación actual (DXF 410 = `CTAB`) → nombre efectivo → fuerza capa del INSERT (DXF 8) → si DXF 66=1, recorre ATTRIB con `entnext`, casa DXF 2 contra la lista `vals` de pares `(tag . valor)`, actualiza DXF 1 y DXF 8 con `subst`+`entmod`+`entupd`. Contadores `cnt`/`sinatt` alimentan el autodiagnóstico final (éxito / "sin atributos: BEDIT+ATTSYNC" / "no encontrado").
- Formato: `ESC_NUM` = `"1:" + esc:miles(E)` (miles con punto); marcas enteras sin decimales, no enteras con 2 decimales y coma (`esc:fmt` con `vl-string-translate "." ","`).
- Alias: `(defun c:AE () (c:AUTOESC))` — patrón para nuevos alias.

### RETICULA.lsp

- Comando principal `c:RETICULA`: selecciona viewport por contención, deduce escala y giro, pide paso de retícula (palabra clave o número), pide bordes a marcar [Ambos/Horizontal/Vertical], dibuja ticks/textos/cruces con anti-solape frente a las etiquetas de eje fijas, y bloquea la capa. `c:BORRARETICULA` desbloquea y limpia.
- El giro se deduce transformando 3 esquinas del viewport de papel a modelo con `TRANS` (entrando en MSPACE), con respaldo en DXF 51 — MVSETUP no actualiza DXF 51 y el signo de VIEWTWIST es ambiguo.

### Mecanismo compartido — mantener en sincronía

`esc:vpen` (AUTOESC) y `RETICULA-vpen` (RETICULA) son **duplicados intencionados** de la misma función: filtro `((0 . "VIEWPORT") (410 . CTAB))`, descarta el viewport de papel (DXF 69=1), test punto-en-rectángulo con centro DXF 10 / ancho 40 / alto 41 y holgura 0,1, ante solapados devuelve el de menor área, recortados → bounding box. Cualquier corrección en una debe replicarse en la otra.

## Convenciones de código

- Prefijo de namespace por rutina: `esc:` en AUTOESC, `RETICULA-` en RETICULA, para funciones auxiliares y globales de config.
- Variables locales siempre declaradas tras `/` en el `defun`; `(princ)` final en cada comando.
- Acceso a entidades por **listas DXF** (`entget`/`entmod`/`entupd`/`entmake`/`subst`/`assoc`) como mecanismo primario; ActiveX (`vla-*`, con `vl-load-com`) solo donde DXF no llega (nombre efectivo), comprobando con `vlax-property-available-p`.
- Comparaciones de nombres/tags siempre con `strcase`.
- Guardar y restaurar variables de sistema modificadas (patrón `osm`/`OSMODE`).
- Comandos de AutoCAD con prefijo `_` (independiente de idioma); modos de selección `"_X"`, `"_C"`, etc.
- Comentarios y mensajes del .lsp **en español, sin tildes ni eñes** (codificación de la consola de AutoCAD); los manuales Markdown sí con acentuación normal.
- Mensajes al usuario: prefijo `>>` éxito, `**` avisos/errores.
- Llamadas que pueden fallar envueltas en `vl-catch-all-apply` (ver patrón en RETICULA).

## Limitaciones conocidas y asumidas

No opera sobre bloques anidados ni xrefs; viewports dentro de bloques no se detectan; viewports poligonales usan bounding box; RETICULA solo actúa en la presentación activa (`CTAB`), igual que la localización de viewports de AUTOESC.

## Terminología

**Regleta** = escala gráfica del cajetín (barra fija + 6 rótulos `M1`…`M6`). **Cajetín** = bloque de rotulación y también la capa destino `CAJETIN`. **E** = denominador de la escala 1:E. **AE** = alias del comando y nombre coloquial de la rutina. **ATTSYNC** = paso obligado tras redefinir atributos del bloque.
