# Tareas internas 035 — Guitarras definibles

Plan: `plan_035.md` (aprobado 25/11/2026). Una subtarea = un commit en `desarrollo_samuel`. Tests primero.

## T0 Referencias de salida actual
- [x] T0.1 Guardar como referencia (casos en `CoreTests`) la disposición actual de `CrossDrawer` (guitarra fija) y los textos y filas que `ProfileDrawer` genera para un longitudinal de muestra. (RF-6) Hecho cuando: las pruebas existen y pasan antes de tocar el dibujo.

## T1 Modelo y ficheros
- [x] T1.1 `GuitarDefinition`, `GuitarElement`, enum de tipos y catálogo con nombres. (RF-1) Hecho cuando: pruebas de orden, 2.º terreno y aplicabilidad a longitudinal/transversal.
- [x] T1.2 `GuitarFile` `.ITGTR` (leer y escribir) y plantillas `simple`, `mdt`, `Doster`, `Dosras`, `colombia`, `chile`, y las dos propias (`IMTerra-longitudinal`, `IMTerra-transversal`). (RF-2) Hecho cuando: ida y vuelta sin pérdida y errores claros.
- [x] T1.3 `GtrImport`: lectura de los 8 `.GTR` de `Config\es\guitarras` y casos corruptos (tamaño, tipo desconocido, n incoherente). (RF-3, RNF-3) Hecho cuando: tipos y orden de `formato_GTR.md` §2 y ninguna excepción con basura.

## T2 Cálculo de filas
- [x] T2.1 `GuitarData` y filas básicas: Cotas de terreno y de rasante (1.º y 2.º), Distancias a origen y parciales, Numeración, Códigos, Kilometraje, Distancia 3D. (RF-4) Hecho cuando: textos de `Solera` iguales al volcado `solera_mdt.csv`.
- [x] T2.2 Rojas (desmonte/terraplén) y Pendientes con el formato de tcpMDT. (RF-4) Hecho cuando: valores y plantillas iguales al volcado (≤ 0,001).
- [x] T2.3 Elementos con eje: Curvatura, Peraltes, Ángulos de rasante y de giro, Sobreanchos, Pendientes de terreno, Cotas rasante/terreno, Diferencia de pendientes, Usuario y Definido por parámetros. (RF-4) Hecho cuando: casos construidos y avisos si falta el eje.

## T3 Disposición
- [x] T3.1 `GuitarLayout`: filas, líneas, títulos, textos verticales u horizontales y control de solapes. (RF-5) Hecho cuando: posiciones de `mdt` iguales al volcado (≤ 0,01).
- [x] T3.2 Plantillas propias que reproducen la guitarra actual de longitudinal y transversal. (RF-6) Hecho cuando: pasan las pruebas de T0.1.

## T4 Integración en los dibujos
- [x] T4.1 `CrossDrawer` y `ITTRADIBUJAR`: opción Guitarra (plantilla o fichero), por defecto la actual. (RF-6, RF-9)
- [x] T4.2 `ProfileDrawer` y `ITPERLON`: opción Guitarra; compuesto con `mdt` y rasante de 006c; XDATA del perfil con las filas. (RF-8, RF-10)
- [x] T4.3 `GradeService.AddGuitar` lee las filas de cualquier guitarra. (RF-10)

## T5 Comando y cuadro
- [x] T5.1 `ITGUITARRA`: modelo del cuadro (añadir, quitar, arriba, abajo, borrar todo, editar), abrir/importar/guardar, vista previa y opciones. (RF-7, RF-11)
- [x] T5.2 Cinta, `ITAYUDA`, README, `MenuTests` con las cuentas nuevas. (RF-11)

## T6 Validación
- [x] T6.1 Compilar AutoCAD y BricsCAD V25 (Completa y Mínima), `CoreTests`, sonda `ITPRUEBAGUIT` en BricsCAD V25. (Criterios 1-4)
- [x] T6.2 `VALIDACION_035.md` RF por RF con las reservas («sin oráculo»), `REGISTRO.md` y `ORDEN.md`.
