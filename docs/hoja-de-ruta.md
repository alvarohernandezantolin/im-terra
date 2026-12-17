# Hoja de ruta de IM-Terra

Resumen público de lo que hay y de quién lleva cada línea de trabajo. El detalle (requisitos, planes, tareas y
validaciones) está en las specs locales de cada desarrollador (`specs/`, que no se sube; ver [sdd.md](sdd.md)).

## Qué hay

- **Topografía y terreno**: puntos y códigos, superficies (líneas de rotura, contornos e islas), curvado, etiquetado,
  mapas de pendiente, orientación, rugosidad y visibilidad.
- **Datos abiertos e imágenes**: Catastro, viales del IGN, vegetación desde MDS y ortofoto, imágenes georreferenciadas.
- **Obra lineal**: ejes con clotoides, rasantes, peraltes y sobreanchos, secciones tipo, segmentos, perfiles longitudinales
  y transversales, guitarras, enlaces e intersecciones, replanteo.
- **Cubicación y mediciones**: desmonte y terraplén entre superficies y por perfiles, firmes, obra ejecutada, listados.
- **Presentación**: hojas de planos, retícula de coordenadas y escala del cajetín.
- **Cinta y menú**: cinta repartida en siete pestañas por tema, menú «IM-Terra» en la barra de menús de AutoCAD y `ITMENU`
  para elegir qué se ve y en qué orden.
- **Instalación**: un paquete para AutoCAD 2018-2027, instalador de los puestos y aviso de versiones nuevas desde este
  repositorio.

## Líneas de trabajo

| Línea | Quién | Estado |
|---|---|---|
| AutoCAD: órdenes, cinta y menú de la barra | Álvaro (INGEMISUR) | En curso |
| Repositorio público y publicación de versiones | Álvaro (INGEMISUR) | En curso |
| BricsCAD: misma fuente que AutoCAD | Samuel (IMGA) | En curso (falta `ITMENU` en BricsCAD: barra sí/no y orden del menú) |
| AutoCAD 2025-2027 (.NET 8 y .NET 10) | Álvaro (INGEMISUR) | Desde la 0.2.2; 2027 cargado con interfaz, 2025-2026 sin probar |
| ZWCAD | — | Aplazada |

Para proponer o empezar una función nueva: abrir una spec en la copia local (ver [sdd.md](sdd.md)), avisar al otro de qué
ficheros se tocan y añadir aquí una fila si es una línea de trabajo nueva.
