# Spec 009 — Listados de puntos y perfiles (Fase F1)

**Estado:** Borrador · **Fase:** F1 · **Depende de:** 001, 016 · **Estimación:** 5-8 días

## Contexto y objetivo
Hoy los datos salen a CSV. Se necesitan listados presentables: tabla en el dibujo y fichero para Excel, de puntos y de perfiles (también para informes de otras specs).

## Usuarios / actores
Delineantes y técnicos que entregan listados con el plano.

## Historias de usuario
- H1: Como técnico quiero un listado de puntos (número, X, Y, Z, código) en una tabla del dibujo.
- H2: Como técnico quiero el listado de un perfil (PK, distancia, cota, desnivel, pendiente) listo para Excel.

## Requisitos funcionales
- RF-1: CUANDO se pidan los puntos de una selección, EL SISTEMA generará un listado con los campos y el orden elegidos.
- RF-2: CUANDO se pida el listado de un perfil, EL SISTEMA incluirá PK, distancia parcial y acumulada, cota, desnivel y pendiente.
- RF-3: DONDE se elija «tabla en el dibujo», EL SISTEMA la creará con el estilo y la altura de texto configurados, dividida en bloques si supera el máximo de filas.
- RF-4: DONDE se elija «fichero», EL SISTEMA escribirá CSV con el separador y los decimales elegidos o, si se decide, XLSX.
- RF-5: EL SISTEMA formateará los números con los decimales y la coma decimal configurados.

## Requisitos no funcionales
La tabla en el dibujo debe poder crearse en los tres CAD (AutoCAD, ZWCAD y BricsCAD), con un respaldo común si alguno no soporta tablas nativas.

## Casos límite
Listados de más de 10.000 filas; campos vacíos; puntos sin código.

## Fuera de alcance
Informes con plantillas libres y gráficos.

## Criterios de finalización
Fichero y tabla verificados con un listado real; prueba en `ITPRUEBA` con comparación del contenido.

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿basta CSV (abre en Excel) o hace falta `.xlsx` nativo (supone una dependencia nueva)?]
- [NECESITA ACLARACIÓN: ¿tabla nativa del CAD o líneas y textos sueltos (más portable entre CAD)?]
