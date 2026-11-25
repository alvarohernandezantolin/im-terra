# Tareas internas 036 — Cubicación por perfiles

Plan: `plan_036.md` (aprobado 25/11/2026). Una subtarea = un commit en `desarrollo_samuel`. Tests primero.

## T1 Superficie por P.K.
- [x] T1.1 `CrossVolumeOptions` y `CrossVolumeSection`: recorte a la zona común, tramos, signo, superficie mínima por tramo, centroides, tierra vegetal y anchura. (RF-1, RF-3) Hecho cuando: las superficies de A y D de tcpMDT coinciden (≤ 0,003).
- [x] T1.2 Taludes: vertical, desmonte y terraplén, prolongar extremos y código de corte; casos construidos. (RF-5)

## T2 Volúmenes
- [x] T2.1 `CrossVolumeCalc`: P.K. comunes, factores, áreas medias y prismatoide acumulados, volúmenes de partida, intervalo, intervalos de cubicación, límites por frontera y avisos. (RF-2, RF-4, RF-6) Hecho cuando: volúmenes y totales de A, B y D coinciden.
- [x] T2.2 `CrossVolumeCurvature` (Pappus con `.EJE`). (RF-7) Hecho cuando: igual a sin curvatura en recta y la diferencia con C informada.

## T3 Salida
- [x] T3.1 `CrossVolumeReport`: listado normal y acumulado, totales y CSV. (RF-8)
- [x] T3.2 `CrossVolumeDraw`: perfiles superpuestos con las áreas. (RF-10)

## T4 CAD
- [x] T4.1 Opciones, vista previa, `ITTRAVOLUMEN` (listado en ventana, tabla, CSV, dibujo), fronteras y lectura de dos `.TRA`. (RF-9, RF-10)
- [x] T4.2 Panel, `ITAYUDA`, README y `MenuTests`; sonda `ITPRUEBATRAVOL`. (RF-11)

## T5 Validación
- [x] T5.1 Compilar BricsCAD V25 (Completa y Mínima), `CoreTests`, sonda en V25. (Criterio 3)
- [x] T5.2 `VALIDACION_036.md`, `REGISTRO.md` y `ORDEN.md`.
