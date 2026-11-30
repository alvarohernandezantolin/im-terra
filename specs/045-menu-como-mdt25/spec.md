# Spec interna 045 — El menú «IM-Terra» de la barra, como el de MDT25

**Estado:** Hecha con reservas (30/11/2026; aprobada ese día: «me parece bien la spec 045, quiero que sea la siguiente»; validación en `VALIDACION_045.md`) · **Fase:** C · **Depende de:** 033 (menú de la barra), 015 (BricsCAD) · **Estimación:** M (1-2 días)

## Contexto y objetivo
El menú «IM-Terra» de la barra superior de BricsCAD (033) copia los **29 grupos de la cinta**, con otro orden y otros nombres que el menú **MDT25** que usa la oficina. El 28/11 Samuel pidió ordenarlo como lo tiene MDT; se hizo la auditoría y las specs 042-044, pero el menú no se tocó. Esta spec lo rehace **con la misma estructura que MDT25** y deja a la vista lo que falta.

## Lo observado y lo que se sabe
- **[MENÚ] `Support\es\mdtV250-BC.cui`** (el que carga MDT25 en BricsCAD V25): un menú raíz «MDT25» con **25 submenús** más *Perfil Rápido*, *Visión…* y *Acerca de…*, submenús anidados, **639 entradas** y sus separadores.
- **[CÓDIGO]** `MenuCui` genera el `.cui` desde `CommandTable` (209 órdenes en 29 paneles); `MenuHost` lo carga y lo regenera si cambia.
- **[AUDITORÍA 28/11] y specs 042-044 y 027b:** qué orden de IM-Terra cubre cada entrada.

## Usuarios
Samuel y su oficina, que buscan cada función donde está en MDT.

## Historias
- H1: Quiero encontrar cada función **en el mismo sitio y con el mismo nombre** que en MDT25.
- H2: Quiero ver **qué falta** sin pulsar a ciegas, y que ninguna entrada dé un error de «orden desconocida».
- H3: No quiero perder las órdenes **propias de IM-Terra** que MDT no tiene.

## Requisitos funcionales
- RF-1: El menú «IM-Terra» tiene **los mismos submenús, nombres, orden y separadores** que el menú MDT25, incluidos los anidados [MENÚ]. El texto de *Acerca de* nombra a IM-Terra.
- RF-2: Cada entrada **cubierta** (del todo o en parte) lanza la orden de IM-Terra que la cubre [AUDITORÍA, specs 042-044, 027b].
- RF-3: Las entradas que **hace el propio CAD** lanzan la orden nativa cuando es inequívoca (mover, borrar, propiedades, deshacer, renombrar).
- RF-4: Las entradas **sin función** se ven con la marca **«(pendiente)»**; las que no aplican a IM-Terra, con **«(no aplica)»**. Al pulsarlas, una orden explica qué es y dónde está en MDT, sin dar error (decisión: visibles; recomendación aceptada con la spec).
- RF-5: Las órdenes de IM-Terra que **no corresponden a ninguna entrada de MDT** van en un último submenú **«Propios de IM-Terra»**, agrupadas como en la cinta. **Toda orden de la tabla es accesible** desde el menú.
- RF-6: **Ninguna entrada del menú puede dar «orden desconocida»**: toda orden que el menú lanza existe en la versión cargada.
- RF-7: La cinta no cambia.
- RF-8: Queda un **mapa legible** (por submenú: hechas, en parte, pendientes) para planificar lo que falta.

## Requisitos no funcionales
- RNF-1: El árbol y el `.cui` se generan en el núcleo, sin CAD, y se prueban en `CoreTests`; sin dependencias ni formatos de usuario nuevos.
- RNF-2: Cargar el menú no retrasa de forma apreciable el arranque.

## Casos límite
Dos entradas de MDT con la misma orden; entradas con el mismo texto en submenús distintos; orden nueva en la tabla que nadie asignó (debe aparecer en «Propios»); caracteres especiales (`&`); menú antiguo ya anotado en la interfaz de BricsCAD (se descarga y se sustituye); identificador de pendiente inexistente.

## Fuera de alcance
Desarrollar las funciones pendientes (specs siguientes); barras de herramientas; AutoCAD (no tiene este menú); preseleccionar en el cuadro el tipo de listado según la entrada pulsada.

## Criterios de finalización
1. El árbol generado coincide en **submenús, textos, orden y separadores** con `mdtV250-BC.cui` (salvo *Acerca de*, el submenú propio y las marcas).
2. Las 209 órdenes de la tabla están en el menú y todas las que lanza el menú existen en la DLL de BricsCAD.
3. En BricsCAD V25 el menú carga, se ve como el de MDT y una entrada pendiente muestra su aviso.
