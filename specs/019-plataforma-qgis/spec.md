# Spec 019 — Versión para QGIS (Fase L)

**Estado:** Borrador (el estudio de viabilidad y coste está hecho: [`estudio.md`](estudio.md)) · **Fase:** L · **Depende de:** 012 (decisiones de núcleo) · **Estimación:** 5 días (prueba de concepto) / 20-30 (plugin mínimo) / 120-170 (paridad funcional)

## Contexto y objetivo
Valorar y, si se decide, ofrecer parte de IM-Terra dentro de QGIS, para quien trabaje con GIS en lugar de CAD o necesite tratar el MDT sin licencia de CAD. El estudio concluye que es viable pero que **no se recomienda la paridad completa**: se propone empezar por una prueba de concepto y un plugin mínimo centrado en lo que QGIS no hace ya por sí mismo.

## Usuarios / actores
Técnicos GIS del equipo; compañeros sin licencia de CAD.

## Historias de usuario
- H1: Como técnico GIS quiero abrir en QGIS las superficies y puntos de tcpMDT (`.SUP`, `.MDE`, `.PUN`).
- H2: Como técnico GIS quiero generar curvas de nivel, cotas y perfiles de esas superficies como capas GIS.

## Requisitos funcionales (del plugin mínimo, si se aprueba)
- RF-1: CUANDO se añada un fichero `.SUP`, `.MDE` o `.PUN`, EL SISTEMA lo cargará como capa ráster o vectorial con su sistema de coordenadas.
- RF-2: EL SISTEMA ofrecerá algoritmos en la caja de herramientas de Procesos de QGIS para crear la superficie desde puntos y líneas, y para generar curvas de nivel.
- RF-3: EL SISTEMA ofrecerá un algoritmo de perfil que devuelva la tabla de cotas a lo largo de una línea y sus cruces con otras capas.
- RF-4: EL SISTEMA funcionará en QGIS 3 (LTR) y en QGIS 4 (Qt6).
- RF-5: EL SISTEMA obtendrá los mismos resultados numéricos que IM-Terra para CAD en los casos de prueba compartidos.
- RF-6: EL SISTEMA se publicará como complemento instalable (repositorio de complementos de QGIS o repositorio propio) con sus versiones.

## Requisitos no funcionales
Puro Python (con numpy, scipy y GDAL, que acompañan a QGIS); multiplataforma; sin depender del entorno .NET.

## Casos límite
Superficies grandes (decenas de millones de celdas); capas sin sistema de coordenadas; entornos sin scipy.

## Fuera de alcance
Edición de dibujos DWG; presentaciones, bloques y cinta del CAD; paridad de etiquetado alineado, pistas y vegetación (opcional, tras valorar el plugin mínimo).

## Criterios de finalización
Prueba de concepto: un `.SUP` de ejemplo cargado en QGIS con curvas generadas que coinciden con las de IM-Terra. Plugin mínimo: RF-1 a RF-5 verificados con casos compartidos.

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿quién usaría QGIS en el gabinete y para qué tareas concretas?]
- [NECESITA ACLARACIÓN: ¿hay que entregar resultados en DWG o basta GeoPackage/GeoTIFF/DXF?]
- [NECESITA ACLARACIÓN: ¿publicación abierta (repositorio de QGIS) o sólo interna?]
