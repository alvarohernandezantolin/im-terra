# Spec 012 — Capa de compatibilidad CAD: una fuente para AutoCAD y BricsCAD (y ZWCAD) (Fase H1)

**Estado:** Aprobada (2026-11-02) · plan aprobado (2026-11-02) · **Fase:** H1 · **Depende de:** — · **Estimación:** 8-12 días (ZWCAD, cuando haya acceso, en la spec 014)

## Contexto y objetivo
IM-Terra debe funcionar en las versiones de AutoCAD de la oficina (2018, 2020 y 2024), en BricsCAD (edición Pro o superior) y, cuando se tenga acceso, en ZWCAD (`docs/plataformas.md`). Hoy el código usa directamente los espacios de nombres de AutoCAD y compila para un solo entorno (.NET Framework, AutoCAD 2018). El núcleo ya no referencia ningún CAD. Esta spec crea la base común para soportar varias plataformas **sin bifurcar el código**, y deja a otra persona del equipo (con BricsCAD) en condiciones de arrancar el complemento y de hacer las pruebas sin que lo haga el desarrollador original.

## Usuarios / actores
Desarrolladores (construyen para varias plataformas); compañeros con BricsCAD (arrancan, prueban y reportan); compañeros de gabinete (usan el CAD que tengan).

## Historias de usuario
- H1: Como desarrollador quiero escribir una función una vez y que compile para AutoCAD y BricsCAD.
- H2: Como compañero con BricsCAD quiero compilar, cargar IM-Terra y comprobar qué funciona, con una guía y un informe que pueda enviar.
- H3: Como responsable quiero saber con una tabla qué plataformas y versiones están soportadas y probadas.

## Requisitos funcionales
- RF-1: EL SISTEMA se compilará desde un único árbol de fuentes, produciendo un ensamblado por cada plataforma de la matriz inicial (AutoCAD 2018-2024 y BricsCAD Pro o superior).
- RF-2: EL SISTEMA no tendrá en el núcleo ninguna referencia a ensamblados de CAD, garantizado por ser un ensamblado independiente y comprobado por una prueba automática en cada compilación.
- RF-3: EL SISTEMA concentrará las diferencias entre plataformas en la capa de compatibilidad (espacios de nombres, cinta, diálogo de archivos, evento de inactividad, carga de paquetes); ningún condicional de plataforma aparecerá fuera de ella. Los condicionales de entorno .NET sólo se admiten en ayudantes del núcleo.
- RF-4: CUANDO se cargue el complemento, EL SISTEMA detectará la plataforma anfitriona y su versión y las mostrará en el mensaje de carga y en `ITAYUDA`.
- RF-5: SI el complemento se carga en una plataforma o versión no soportada, ENTONCES EL SISTEMA mostrará un mensaje claro y no registrará comandos parciales.
- RF-6: SI una plataforma no ofrece una capacidad de una lista cerrada (gráficos provisionales, guardián del prompt, cinta de opciones), ENTONCES EL SISTEMA degradará esa función con aviso y sin fallar, y la degradación constará en `docs/plataformas.md`.
- RF-7: EL SISTEMA construirá el acceso a los comandos de cada plataforma (cinta, menú o paleta) desde una única definición de comandos.
- RF-8: EL SISTEMA proporcionará un guion de pruebas idéntico para todas las plataformas (cada fila: comando, entrada y resultado esperado) y un comando de diagnóstico (`ITDIAG`) que compruebe las capacidades de la plataforma y escriba un informe a fichero.
- RF-9: EL SISTEMA documentará en `docs/plataformas.md` la matriz de soporte con el estado real de cada celda (soportado, probado, pendiente).
- RF-10: EL SISTEMA publicará un único zip con un paquete por plataforma, y el instalador y el actualizador actuarán sobre el paquete del CAD detectado.
- RF-11: EL SISTEMA conservará legibles en cualquier plataforma los bloques `ITCP_*`, los datos extendidos `INGEMISUR_TCP` y la configuración creados en otra, comprobado con una prueba de ida y vuelta entre CAD.
- RF-12: CUANDO una persona compile el complemento para una plataforma que no puede construirse en el equipo del desarrollador, EL SISTEMA le permitirá hacerlo por etapas (mínima: carga y diagnóstico; completa: todos los comandos) y corregir la correspondencia de espacios de nombres en un fichero de datos, sin tocar el código.

## Requisitos no funcionales
- **Regresión cero en AutoCAD**: `CoreTests`, `ITPRUEBA` e `ITPRUEBAPRESENTACION` en verde y la misma lista de comandos en `ITAYUDA` antes y después.
- Añadir una plataforma exige tocar sólo la capa de compatibilidad, el proyecto de esa plataforma, `deploy/` y `docs/plataformas.md`.
- Rendimiento: el etiquetado alineado en CHERCOS sigue en unos 4 s.

## Casos límite
Tipos con el mismo nombre y miembros distintos entre plataformas; API presente en AutoCAD y ausente en otro CAD; BricsCAD V26 o posterior (.NET 8) frente a V25 o anterior (.NET Framework); BricsCAD en edición sin API .NET; varios CAD o varias versiones de AutoCAD en el mismo equipo y usuario (configuración compartida; actualizador por plataforma; fichero en uso al actualizar); comandos internos con nombre en inglés (`_.ZOOM`, `_.SAVEAS`) que pueden variar; carga segura y avisos al cargar el paquete; AutoCAD LT.

## Fuera de alcance
La adaptación completa de cada plataforma (specs 014 y 015; la 012 sólo exige la prueba de humo de viabilidad y la base de compilación); AutoCAD anterior a 2018; AutoCAD 2025+ (spec 013); AutoCAD LT, Mac y Web; BricsCAD sin API .NET.

## Criterios de finalización
Un complemento mínimo cargado en AutoCAD 2018 y en BricsCAD (Pro o superior) con el informe de `ITDIAG` de cada uno; `IMTerra.Core` sin referencias de CAD; AutoCAD 2018-2024 compila sin cambios de comportamiento; guion de pruebas y guía para BricsCAD entregados y probados por la persona del equipo que tenga BricsCAD.

## Dudas abiertas
- [RESUELTA 2026-11-02] Versiones de AutoCAD en uso: 2018, 2020 y 2024; sin soporte anterior a 2018.
- [RESUELTA 2026-11-02] ZWCAD: no hay acceso por ahora; queda aplazada (spec 014) sin bloquear esta spec.
- [RESUELTA 2026-11-02] BricsCAD: el equipo tiene la edición base y también Pro o superior. IM-Terra requiere **Pro o superior** porque, según Bricsys, la API .NET no está en la edición base.
- [NECESITA ACLARACIÓN: ¿qué edición y versión exactas de BricsCAD tiene cada compañero (p. ej. V26/V27, Pro/BIM/Ultimate)? Decide el objetivo de compilación (.NET 8 o .NET Framework 4.8).]
- [NECESITA ACLARACIÓN: ¿cómo prefiere cargar IM-Terra el compañero en BricsCAD: `NETLOAD` manual durante las pruebas y después un mecanismo automático (`APPLOAD` con inicio, paquete)?]
