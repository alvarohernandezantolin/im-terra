# Spec 014 — ZWCAD (Fase H3)

**Estado:** Borrador, **aplazada** (sin acceso a ZWCAD, 2026-11-02) · **Fase:** H3 · **Depende de:** 012 · **Estimación:** 10-18 días

## Contexto y objetivo
Parte del equipo trabaja con ZWCAD. Su API .NET es casi igual a la de AutoCAD con otros nombres (`ZwSoft.ZwCAD.*`, `ZwManaged.dll`, `ZwDatabaseMgd.dll`). Esta spec lleva IM-Terra a ZWCAD con la capa de la spec 012, por tramos verificables.

## Usuarios / actores
Compañeros con ZWCAD.

## Historias de usuario
- H1: Como compañero con ZWCAD quiero los mismos comandos y resultados que en AutoCAD.

## Requisitos funcionales
- RF-1: EL SISTEMA se compilará para ZWCAD a partir de las mismas fuentes, referenciando `ZwManaged.dll` y `ZwDatabaseMgd.dll` de la versión instalada.
- RF-2: EL SISTEMA se cargará en ZWCAD y registrará los comandos `IT…`.
- RF-3: EL SISTEMA ofrecerá en ZWCAD el acceso a los comandos mediante cinta o, si la API de cinta no es viable, menú o paleta.
- RF-4: CUANDO se ejecuten los comandos de puntos, superficies y curvado (spec 001), EL SISTEMA dará los mismos resultados que en AutoCAD.
- RF-5: CUANDO se ejecuten el etiquetado, las cotas y las pistas (specs 001 y 004), EL SISTEMA dará los mismos resultados, con gráficos provisionales o, si no existen, con su degradación avisada.
- RF-6: CUANDO se usen perfiles, presentaciones e imágenes (specs 016-018), EL SISTEMA dará los mismos resultados, incluidas ventanas giradas y entidades de imagen.
- RF-7: EL SISTEMA se instalará y se actualizará en ZWCAD con el mismo flujo (spec 011).
- RF-8: SI una función no puede ofrecerse en ZWCAD, ENTONCES EL SISTEMA lo indicará en `ITAYUDA` y en `docs/plataformas.md`.

## Requisitos no funcionales
Misma experiencia que en AutoCAD; las diferencias de API residen sólo en la capa de compatibilidad.

## Casos límite
Versiones de ZWCAD con distinto entorno .NET; ZWCAD sin licencia de API; tipos con el mismo nombre y distintos miembros.

## Fuera de alcance
ZWCAD en otros sistemas operativos.

## Criterios de finalización
Cada tramo (carga, base, etiquetado y cotas, perfiles y presentaciones, imágenes, instalación y actualización) verificado en un ZWCAD, con el guion de pruebas de la spec 012.

## Dudas abiertas
- [NECESITA ACLARACIÓN: versiones de ZWCAD del equipo y si incluyen la licencia que habilita las API .NET.]
