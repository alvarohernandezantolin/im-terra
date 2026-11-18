# Clarificación — Spec 012 (2026-11-02)

Revisión de la spec como QA, según el paso 3 de `docs/sdd.md`: **sólo se detecta**; cada punto queda a la espera de decisión (la columna «Propuesta» es una sugerencia, no un cambio hecho). Tras decidir, la spec se edita mostrando el diff y se aprueba el plan.

## Datos nuevos que cierran dudas
- **Versiones de AutoCAD en la oficina: 2018, 2020 y 2024** (todas .NET Framework). Queda **fuera** AutoCAD anterior a 2018 y **no urge** AutoCAD 2025+ (spec 013).
- **Equipo de desarrollo actual:** sólo AutoCAD 2018 está instalado. De ZWCAD 2025 quedan únicamente ficheros de licencia en el perfil de usuario (la carpeta de programa está vacía) y de BricsCAD sólo una carpeta de datos; **no hay con qué hacer la prueba de humo** en este equipo. AutoCAD 2024 aparece como carpeta con dos ficheros (`GeoRefImg.VLX`, un `.LSP`) y sin programa.

## 1. Ambigüedades
| # | Punto | Propuesta |
|---|---|---|
| 1.1 | RF-1: «cada objetivo de la matriz». No dice cuáles son los objetivos de la primera entrega. | Primera entrega: AutoCAD (2018-2024, `net46`) + ZWCAD + BricsCAD en las versiones que se confirmen; el resto de la matriz queda como pendiente. |
| 1.2 | RF-5: «plataforma o versión no soportada». No dice dónde vive la lista de versiones admitidas. | Una tabla en código generada o validada contra `docs/plataformas.md`. |
| 1.3 | RF-6: «degradará esa función». No dice qué funciones pueden degradarse ni cómo se verifica. | Lista cerrada en el plan (gráficos provisionales, guardián del prompt, cinta); cada degradación se documenta en `docs/plataformas.md`. |
| 1.4 | RF-8: «el mismo contenido» en las pruebas de cada plataforma. | El guion enumera comando, entrada y resultado esperado, y es el mismo para las tres. |
| 1.5 | RF-10: «un zip por plataforma (o uno multiplataforma)». Son dos diseños distintos. | Un solo zip con un paquete por plataforma; el instalador instala el de cada CAD detectado. |
| 1.6 | Requisito no funcional «regresión cero»: no está definido cómo se mide. | `CoreTests`, `ITPRUEBA` e `ITPRUEBAPRESENTACION` en verde y la misma lista de comandos en `ITAYUDA` antes y después. |

## 2. Contradicciones
| # | Punto | Propuesta |
|---|---|---|
| 2.1 | RF-3 prohíbe `#if` de plataforma fuera de la capa, pero habrá también diferencias de **entorno .NET** (por ejemplo `JavaScriptSerializer` en el actualizador) que no son de plataforma. | Precisar: los condicionales de entorno sólo se admiten en ayudantes del núcleo (`Compat`), nunca en la lógica. |
| 2.2 | El no funcional dice que añadir una plataforma sólo toca la capa y su proyecto, pero RF-4 (detección), RF-10 (paquete) y la documentación también cambian. | Incluir expresamente `deploy/` y `docs/plataformas.md` en lo que se toca. |
| 2.3 | «Fuera de alcance» deja la adaptación real a las specs 014 y 015, pero el criterio de finalización exige cargar un complemento mínimo en ZWCAD y BricsCAD. | Aclarar que la prueba de humo es de 012 (viabilidad) y la adaptación completa es de 014 y 015. |

## 3. Casos límite no cubiertos
| # | Caso | Propuesta |
|---|---|---|
| 3.1 | **Dibujos que pasan de un CAD a otro**: los bloques `ITCP_*`, los datos extendidos `INGEMISUR_TCP` y la configuración deben seguir legibles. Ningún RF lo exige y es un principio de la constitución (el 5). | Añadir un RF y una prueba de ida y vuelta (crear en AutoCAD, abrir y leer en ZWCAD/BricsCAD y viceversa). |
| 3.2 | Varios CAD en el mismo equipo y usuario (por ejemplo AutoCAD y ZWCAD): configuración compartida en `%APPDATA%\IMTerra` y actualizador por plataforma. | Una sola configuración compartida; el actualizador actúa sobre el paquete del CAD que lo ejecuta. |
| 3.3 | Varias versiones de AutoCAD con el mismo usuario (2018, 2020, 2024): el mismo ensamblado se carga en todas. Si se actualiza con una abierta, el fichero está en uso. | Ya lo cubre el renombrado a `.old`; añadirlo como caso de prueba. |
| 3.4 | Comandos internos con nombre en inglés (`_.ZOOM`, `_.SAVEAS`) que pueden variar en otro CAD o idioma. | Revisar en el plan cada `SendStringToExecute` y sustituirlo por API cuando exista. |
| 3.5 | Carga segura (`SECURELOAD`, rutas de confianza) y avisos al cargar el paquete en ZWCAD y BricsCAD. | Documentar el procedimiento de instalación en cada uno. |
| 3.6 | Rendimiento: la capa no debe encarecer los algoritmos pesados. | Medir el tiempo del etiquetado alineado en CHERCOS antes y después (hoy ~4 s). |

## 4. Conflictos con la constitución
| # | Punto | Propuesta |
|---|---|---|
| 4.1 | Principio 4 (tests como puerta) frente a RF-8, que admite guiones manuales donde no hay prueba sin interfaz. | Fijar que, en esos CAD, la puerta es el guion ejecutado por una persona y registrado (como la spec 000). |
| 4.2 | Principio 8 (instalar en equipos ajenos con permiso): la prueba de humo exige instalar en equipos de compañeros. | Pedir el permiso en T1 y hacer la prueba en un equipo cedido. |
| 4.3 | Principio 5 (no romper dibujos): véase 3.1. | Véase 3.1. |
