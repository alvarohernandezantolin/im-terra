# Spec 000 — Validación en pantalla (Fase 0)

**Estado:** Borrador · **Fase:** 0 · **Depende de:** — · **Estimación:** 2-3 días (la mayor parte, tiempo del equipo delante del CAD)

## Contexto y objetivo
Casi todo lo construido se ha probado con ejemplos, pruebas sin interfaz y revisiones puntuales, pero no sistemáticamente en los dibujos y con los equipos reales del gabinete. Esta spec fija qué se comprueba, con qué datos y qué resultado se da por bueno, para tener una base validada antes de ampliar funciones o de portar a otros CAD.

## Usuarios / actores
Responsables técnicos de INGEMISUR e IMGA, con su CAD habitual.

## Historias de usuario
- H1: Como responsable quiero una lista cerrada de comprobaciones para saber qué funciona y qué no antes de dar la herramienta al gabinete.
- H2: Como desarrollador quiero un registro de fallos reproducibles para corregirlos con su prueba.

## Requisitos funcionales
- RF-1: CUANDO se ejecute `ITCOTAS` en los modos Zona, Auto y Pistas sobre el MDT de COBDAR, EL SISTEMA colocará cotas sin valores exactos, sin solapes con etiquetas y sin duplicados en caminos o cunetas.
- RF-2: CUANDO se siga con `ITPISTA` una pista con herraduras, EL SISTEMA dibujará una sola pista al volver por el mismo sitio, sin bucles, con sobreancho en las curvas y bordes sólo con arcos.
- RF-3: CUANDO se ejecuten `ITPERLON` e `ITPERTRANS` sobre un plano real con curvas de nivel y capas a marcar, EL SISTEMA dibujará los perfiles con sus cruces en el color de cada línea cortada.
- RF-4: CUANDO se ejecuten `ITRETICULA` y `AE` en presentaciones reales con ventanas giradas, EL SISTEMA dará los mismos resultados que las rutinas LISP originales.
- RF-5: CUANDO se inserten imágenes con `ITIMGINS`, EL SISTEMA abrirá el diálogo de archivos sin demora apreciable, encuadrará las imágenes y no mostrará la rejilla encima de ellas.
- RF-6: CUANDO se abra AutoCAD con una versión 0.3.0 publicada en el origen, EL SISTEMA mostrará el cuadro de actualización y, al aceptar, la instalará.
- RF-7: EL SISTEMA se cargará sin errores en AutoCAD 2018, 2020 y 2024 (las versiones de la oficina).
- RF-8: SI una comprobación falla, ENTONCES se registrará con dibujo de origen, pasos y resultado esperado frente al obtenido.

## Requisitos no funcionales
Las comprobaciones se hacen sobre **copias** de los dibujos; ningún dibujo real se modifica.

## Casos límite
Dibujos con bloqueo de capas; presentaciones con espacio papel bloqueado en vista; AutoCAD con la cinta clásica; equipos sin acceso a la carpeta de red.

## Fuera de alcance
Corrección de los fallos encontrados (cada uno abre su propia tarea o spec); ZWCAD y BricsCAD (specs 014 y 015).

## Criterios de finalización
Todas las comprobaciones RF-1…RF-7 ejecutadas por una persona del equipo y registradas, con fallos abiertos como tareas.

## Dudas abiertas
- [RESUELTA 2026-11-02] Versiones de AutoCAD de la oficina: 2018, 2020 y 2024.
