# Validación 064b — Longitudinales ▸ perfil dibujado

**Fecha:** 11/12/2026 · **Spec:** `spec_064b.md` (D-8 a D-16) · **Plan:** `plan_064b.md` (P-1 a P-5) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0** (§85): en tcpMDT 25 sobre una copia de Solera en `_pruebas\longitudinales_064b\`, todo por pantalla.
  - Oráculos: `paso0_064b.dxf` y `paso0_064b_borrado.dxf`, el cuadro de *Propiedades* y el listado de *Proyectar Puntos en Planta*.
  - El primer intento se paró porque el servidor de licencias imga01 no respondía.
- **CoreTests completo:** 663 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos. Seis pruebas son de la 064b (`Longitudinales064bTests.cs`) y pasaron a la primera.
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA064B`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 30 comprobaciones. Informe y vistas previas en `_pruebas\longitudinales_064b\sonda\`.
  - Dibuja `Solera.LON` con la rutina de `ITPERLON` en el mismo marco que tcpMDT (origen 468962,697; 4169442,89; plano 1232,50; exageración 10). El terreno sale donde lo dibujó tcpMDT y el vínculo guarda el `.LON`, el marco y 73 entidades.
  - Propiedades, Incorpora (`TERRENOB` como el de tcpMDT), las 14 marcas (texto y flecha del 101), la polilínea `_Alzado`, el listado de planta, la polilínea 3D de 92 vértices, los rótulos, el bloque y el texto: todo frente a `paso0_064b.dxf`.
  - *Revisar* redibuja un metro más arriba en el mismo origen y plano, y conserva lo añadido. *Borrar* quita todo lo del perfil y deja lo de planta.
  - El primer intento dio 7 fallos de la propia sonda: leía las entidades después de cerrar la transacción (`eNotOpenForRead`). Se corrigió la sonda y pasó.
- **Pasada en pantalla** (11/12/2026, todo por pantalla desde el menú *IM-Terra ▸ Longitudinales*, en `_pruebas\longitudinales_064b\pasada\`):
  - *Dibujar Perfil Simple* (`ITPERLON`) muestra el campo nuevo *Perfil longitudinal (.LON)*. Con `Solera.LON`, nombre por defecto «Solera» y un clic, dibuja el perfil.
  - *Propiedades*, designando el terreno, abre la ventana con perfil, fichero, eje y superficie (los de la cabecera del `.LON`), PK, cotas y terrenos incorporados.
  - *Revisar Perfil*, designando el terreno, abre la tabla con los 92 vértices y la barra *Valor* / *Desplazar P.K.* / *Desplazar Cotas* / *Invertir*. Con *Desplazar Cotas* 1 → *Aceptar*, guarda el `.LON` con `.BAK` (y la cabecera) y redibuja el perfil en el mismo sitio.
  - *Borrar Perfil*, designando una línea de la guitarra, borra el perfil entero (77 entidades).
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado y `C:\MDT25_Ejemplos` sin cambios.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 vínculo | Texto de ida y vuelta (núcleo); guardado y leído en el dibujo (sonda) | Cumplido |
| RF-2 propiedades | Los valores de tcpMDT (núcleo, sonda y pantalla) | Cumplido (reserva 1) |
| RF-3 puntos al perfil | Textos de las 14 marcas, flecha del 101, exteriores (núcleo y sonda) | Cumplido (reserva 2) |
| RF-4 polilíneas al perfil | Los 4 vértices de la `_Alzado` (núcleo y sonda) | Cumplido |
| RF-5 a planta | Listado y polilínea 3D de 92 vértices (núcleo y sonda) | Cumplido |
| RF-6 rótulos, bloques y textos | Textos, posición del bloque y del texto vertical, MText (núcleo y sonda) | Cumplido (reserva 3) |
| RF-7 `ITPERLON` con `.LON` y vínculo | Sonda y pantalla | Cumplido (reserva 4) |
| RF-8 a RF-18 órdenes | Rutinas en la sonda; *Propiedades*, *Revisar* y *Borrar* también en pantalla | Cumplido (reserva 5) |
| RF-19 capas | Capas fijas de tcpMDT por defecto; vacía = la actual | Cumplido |
| RF-20 menú, cinta y ayuda | `MenuTests` (342 botones; menú 371 hechas, 26 en parte y 197 pendientes); `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Cota media:** IM-Terra escribe 1233,983 y tcpMDT 1233,982. Las dos son (mín + máx)/2 = 1233,9825; cambia el redondeo, como en la 063b.
2. **Marcas de puntos (D-14):** línea + MText en lugar de la MLEADER de tcpMDT, con el mismo texto. La posición del texto respecto a la flecha es aproximada (+8, +28 a altura 1,5).
3. **Rotular (D-15):** dos TEXT en lugar del bloque `rotinfodc`; los mismos textos. *Insertar Textos* solo se registra con un perfil si el primer punto cae dentro de su marco.
4. **`ITPERLON` con `.LON`:**
   - es un campo nuevo, *Perfil longitudinal (.LON)*, y no un valor más de *Terreno*, porque esa lista la comparten los transversales;
   - la clave del vínculo no se escribe en el terreno: el perfil se busca por el manejador de cualquiera de sus entidades;
   - los perfiles dibujados con versiones anteriores no tienen vínculo: *Borrar* y *Revisar* piden redibujarlos, y las demás órdenes funcionan con el marco, avisando de que no registran lo añadido.
5. **Pasada en pantalla parcial:** *Incorpora*, las cuatro de proyectar, *Rotular*, *Insertar Bloques* e *Insertar Textos* solo se comprobaron en la sonda (rutinas) y en sus vistas previas.
6. **Diferencias aprobadas:**
   - D-8: *Dibujar Hojas de Cartografía* y *Dibujar Sección en Perfil* para una 064d;
   - D-13: *Borrar* quita también lo incorporado y lo añadido;
   - P-2: la fila de *Incorpora* va debajo de la guitarra, sin redibujar;
   - P-4: *Revisar* redibuja solo la base.
7. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. Las 11 entradas del perfil dibujado tienen orden propia y reproducen las posiciones y los textos de tcpMDT (comprobados sobre su DXF). Quedan *Hojas de Cartografía* y *Sección en Perfil* (064d) y *Líneas Eléctricas* (064c).
