# Validación — Spec 032d2: Intersecciones en bocina, transversales, sección con peralte y terreno modificado

**Fecha:** 26/11/2026 · **Spec:** [`spec_032d.md`](spec_032d.md) (Aprobada 26/11/2026; esta parte cubre RF-6 a RF-9 y RF-10) · **Plan:** [`plan_032d.md`](plan_032d.md) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas grandes.** **No hay oráculo de tcpMDT** para ninguno de los pasos (los `.SEG` de Ejemplo14 son binarios y no se observó el flujo en vivo): todo se comprueba con casos construidos de resultado analítico. La capa CAD se comprobó en BricsCAD V25 con la sonda `ITPRUEBAENLACE` ampliada (`enlace_probe_032d2.txt`, todas las comprobaciones correctas; la primera ejecución tuvo una comprobación mal planteada en la propia sonda —una frontera justo en el límite de la longitud del perfil—, corregida y repetida).

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos previos (faltan ejemplos de MDT 7.5); 3 pruebas nuevas `Intersecciones:` (transversales, sección y peralte, terreno modificado). Las pruebas de la 007 y de la 032 siguen intactas tras los cambios en `SectionSolver`, `TypicalSection` y `SectionFile`.
- BricsCAD V25 (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- Sonda: transversales con dos fronteras sobre una malla plana a 98 m, sección con peralte por una polilínea 3D, terreno modificado con 174 secciones y 1038 caras 3D, unión de las dos bocinas, mensajes de error y vistas previas a PNG.
- Rendimiento (RNF-2): 500 transversales en menos de 2 s.

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-6 | Transversales del enlace | `JunctionTransversals`: perfiles normales al eje con la longitud e intervalo dados; cotas iguales a las del terreno inclinado; recorte por una o dos fronteras con vértice de cota interpolada y lado sin frontera completo; frontera lejana sin efecto; error «El eje de enlace no corta con la superficie»; `.TRA` incorporado al segmento |
| RF-7 | Sección y peralte | `JunctionSection`: sección por defecto (carril 2,5 + arcén exterior 1,5, peraltables, sin firme, taludes solo en el lado exterior); `TypicalSection.SlopeSides` y línea opcional `taludes_lado` del `.ITSEC` (un `.ITSEC` anterior sale idéntico); peralte por la polilínea 3D (izquierda = −derecha, a cualquier lado, con huecos y pendiente variable); errores «debe de encontrarse en 3D», «segmento sin rasante» y «sin corte» |
| RF-8 | Terreno modificado | `JunctionTerrain`: terreno plano en terraplén (talud 0,667 hasta 98) y en desmonte (talud 2/1 hasta 102), talud solo en el lado exterior, `.TRA` del modificado junto al segmento, superficie de proyecto, comprobación de la misma intersección y unión de las dos superficies |
| RF-9 | `ITENLACETRANS`, `ITENLACESECCION`, `ITENLACEDIBUJAR` | Compilan; la sonda recorre las rutinas de los tres (también la superficie de proyecto dibujada y la unión con otra bocina) |
| RF-10 | Panel, ayuda, README, sonda | `MenuTests`: panel Segmentos de 21 botones, 179 en total |

## Reservas
1. **Sin oráculo (D-1 y D-2):** nada se contrasta con tcpMDT; los resultados son los analíticos de casos construidos.
2. **Peralte:** la regla es propia (el plano entre el rasante del eje y el punto de la polilínea de referencia que corta la normal, izquierda = −derecha, alcance de 100 m); la de tcpMDT («Sólo en DX») no se observó y el `.PER` de Ejemplo14 (hasta ±33 %) no se puede reproducir sin la polilínea.
3. **Sin firme:** la bocina usa espesor de firme 0 con el pie del talud en el borde de la plataforma (cambio en `SectionSolver` solo para ese caso); tcpMDT elimina el firme asignado, sin observar cómo se resuelve el pie.
4. **Fronteras:** cada perfil acaba en la frontera más cercana al eje a cada lado (planta); la regla y la ayuda gráfica de tcpMDT no se observaron.
5. **Fusión de bocinas:** reducida a la **unión de las superficies de proyecto** (sin retriangular el terreno ni «Modificar enlace calculado antes de fusionar»); la superficie unida se calcula pero no se escribe como `.SUP`.
6. **Superficie del terreno modificado:** el `.TRA` y las caras 3D son de la zona de la bocina; no se crea una superficie nueva del terreno completo.
7. **Designación gráfica:** las fronteras y la polilínea de referencia se designan en el dibujo con la selección estándar; no hay ventana de ayuda con su ubicación.
8. **Los cuadros** (`ITENLACETRANS`, `ITENLACESECCION`, `ITENLACEDIBUJAR`) y la selección interactiva no se han recorrido a mano con clics; se ejecutaron sus rutinas.
9. **AutoCAD:** no probado.
