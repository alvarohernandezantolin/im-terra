# Estudio: ¿es viable y cuánto costaría una versión para QGIS?

Fecha: 2026-11-02. Estimaciones indicativas (±40 %); las fuentes externas están al final.

## Respuesta corta
- **Viable: sí.** QGIS se extiende en **Python** (PyQGIS), y lo adecuado es un *proveedor de Procesos* (algoritmos reutilizables en la caja de herramientas, el modelador y por lotes). Los complementos en C++ están desaconsejados, y C# no es una vía soportada.
- **El código C# no se reutiliza**: hay que **portar los algoritmos a Python** (numpy/scipy/GDAL/shapely). El núcleo actual son ~5.900 líneas sin dependencias de CAD, lo que facilita el port, pero sigue siendo reescritura.
- **Paridad total: no recomendable.** Gran parte de lo que IM-Terra hace en CAD ya existe en QGIS de forma nativa o con complementos; lo propio de CAD (bloques, presentaciones, cinta, `DrawOrder`) no tiene equivalente.
- **Recomendación:** (1) mejorar la exportación a formatos GIS desde IM-Terra (coste mínimo); (2) una prueba de concepto de 5 días; (3) si se confirma la demanda, un plugin mínimo con lo que QGIS no ofrece (lectores de `.SUP`/`.MDE`/`.PUN` y los algoritmos propios).

## Qué se solapa con QGIS y qué no

| Función de IM-Terra | En QGIS | Valor de portarla |
|---|---|---|
| Lectura de `.SUP`, `.MDE`, `.PUN` (tcpMDT) | No existe | **Alto** (único) |
| Superficie desde puntos y curvas (TIN), curvado | Interpolación TIN y curvas con GDAL | Bajo-medio |
| Etiquetado de curvas alineado por la máxima pendiente; cotas sin exactos ni solapes | Etiquetado nativo con colocación sobre línea; la lógica propia no existe | Medio (si se quiere el mismo aspecto) |
| Perfiles longitudinales y transversales con guitarra | Perfil de elevación nativo; sin guitarra de plano | Medio |
| Pistas: seguir, bordes por talud/color, detección | No existe | Medio-alto (pero es mucho trabajo) |
| Vegetación (nDSM + color) | Algoritmos ráster nativos; no existe el flujo completo | Medio |
| Datos abiertos Catastro/IGN | Capas WFS nativas | Bajo |
| Retícula, escala del cajetín | Rejillas y barra de escala del compositor de mapas | Nulo |
| Imágenes y fichero de mundo, georreferenciación | Georreferenciador nativo; los ráster con fichero de mundo se leen solos | Nulo |
| Instalación y actualización | Gestor de complementos de QGIS | Nulo |

## Opciones y coste

Coste interno indicativo a **45-65 €/hora, 8 h/día**; sustituya por su coste real. No incluye validación del equipo.

| Opción | Qué es | Días | Coste indicativo | Comentario |
|---|---|---|---|---|
| **E. Exportar** | IM-Terra escribe GeoPackage, GeoTIFF, DXF y LandXML que QGIS abre | 3-5 | 1.100-2.600 € | Sin plugin. Ya existe LandXML y ASC. |
| **P0. Prueba de concepto** | Lector de `.SUP` y curvas en un proveedor de Procesos mínimo | 5 | 1.800-2.600 € | Decide con datos reales |
| **M. Plugin mínimo** | Lectores `.SUP`/`.MDE`/`.PUN`, superficie, curvado, perfil como tabla, RF de la spec 019; QGIS 3 y 4 | 20-30 | 7.200-15.600 € | Recomendado si hay demanda |
| **P. Paridad funcional** | Además etiquetado alineado, cotas, pistas, vegetación, perfiles con dibujo | 120-170 | 43.000-88.000 € | No recomendado |
| **S. Subproceso C#** | El plugin llama a un ejecutable .NET con el núcleo | 15-25 | 5.400-13.000 € | Sólo Windows; dependencia de .NET; difícil de distribuir. No recomendado |

Factores que mueven la cifra: rendimiento en Python de los algoritmos más pesados (líneas de máxima pendiente, índice de cruces) que puede exigir numpy o Cython; el paso de QGIS 3 (Qt5) a **QGIS 4 (Qt6)**, para el que hay que escribir el código compatible con ambos (herramienta de comprobación y guía de migración oficiales); y la publicación y el mantenimiento por versión de QGIS.

## Riesgos
1. Dos bases de código (C# y Python) para los mismos algoritmos: los resultados pueden divergir. *Mitigación:* casos de prueba compartidos (RF-5) con datos de ejemplo y resultados esperados.
2. Demanda incierta: el equipo trabaja en CAD y las entregas son DWG. *Mitigación:* decidir tras la prueba de concepto y la respuesta a las dudas abiertas de la spec.
3. Coordinación con el desarrollo de IM-Terra para CAD: cada algoritmo nuevo duplica trabajo. *Mitigación:* sólo se portan los estables.
4. QGIS 4 acaba de salir y el LTR de la serie 4 está por definir. *Mitigación:* compatibilidad con ambas versiones.

## Decisión propuesta
Aprobar P0 cuando la spec 012 esté cerrada. Reevaluar con sus resultados y con las respuestas a «quién lo usaría y para qué».

## Fuentes
- [Escribir un plugin de Procesos (PyQGIS Developer Cookbook)](https://docs.qgis.org/3.34/en/docs/pyqgis_developer_cookbook/processing.html).
- [Propuesta de evitar plugins en C++ (QEP 85)](https://github.com/qgis/QGIS-Enhancement-Proposals/issues/85).
- [QGIS se pasa a Qt6 y lanza QGIS 4.0](https://blog.qgis.org/2025/04/17/qgis-is-moving-to-qt6-and-launching-qgis-4-0/); [calendario de 4.0 y planes de LTR](https://blog.qgis.org/2025/10/07/update-on-qgis-4-0-release-schedule-and-ltr-plans/); [QGIS 4 publicado y guía de migración (fuente secundaria)](https://geo.malagis.com/qgis-4-norrkping-released-key-updates-qt6-migration-and-upgrade-guide.html).
