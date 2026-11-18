# Spec 015 — BricsCAD (Fase H4)

**Estado:** Borrador · **Fase:** H4 · **Depende de:** 012 · **Estimación:** 12-22 días

## Contexto y objetivo
Parte del equipo trabaja con BricsCAD. Su API .NET declara compatibilidad de código fuente con la de AutoCAD (no binaria) y exige licencia Pro o superior; desde V26 usa .NET 8 y antes .NET Framework 4.8. Esta spec lleva IM-Terra a BricsCAD con la capa de la spec 012.

## Usuarios / actores
Compañeros con BricsCAD.

## Historias de usuario
- H1: Como compañero con BricsCAD quiero los mismos comandos y resultados que en AutoCAD.

## Requisitos funcionales
- RF-1: EL SISTEMA se compilará para BricsCAD a partir de las mismas fuentes, referenciando `BrxMgd.dll` y `TD_Mgd.dll` de la versión instalada, con objetivo `net8.0-windows` para V26 y posteriores y `net48` para las anteriores.
- RF-2: EL SISTEMA se cargará en BricsCAD y registrará los comandos `IT…`.
- RF-3: EL SISTEMA ofrecerá en BricsCAD el acceso a los comandos mediante cinta, menú o paleta, según lo que permita su API.
- RF-4: CUANDO se ejecuten los comandos de puntos, superficies y curvado (spec 001), EL SISTEMA dará los mismos resultados que en AutoCAD.
- RF-5: CUANDO se ejecuten el etiquetado, las cotas y las pistas (specs 001 y 004), EL SISTEMA dará los mismos resultados o su degradación avisada.
- RF-6: CUANDO se usen perfiles, presentaciones e imágenes (specs 016-018), EL SISTEMA dará los mismos resultados.
- RF-7: EL SISTEMA se instalará y se actualizará en BricsCAD con el mismo flujo (spec 011), respetando su mecanismo de carga de aplicaciones.
- RF-8: SI una función no puede ofrecerse en BricsCAD, ENTONCES EL SISTEMA lo indicará en `ITAYUDA` y en `docs/plataformas.md`.

## Requisitos no funcionales
Misma experiencia que en AutoCAD. La API .NET exige BricsCAD Pro o superior: el equipo debe disponer de esa licencia.

## Casos límite
Versiones V24/V25 frente a V26+ (entornos .NET distintos); dibujos DWG con entidades propias de BricsCAD (3D de estructura, BIM); bibliotecas de .NET Framework que ya no se cargan en V26.

## Fuera de alcance
BricsCAD Lite (sin API); funciones BIM.

## Criterios de finalización
Cada tramo verificado en un BricsCAD con el guion de pruebas de la spec 012.

## Dudas abiertas
- [NECESITA ACLARACIÓN: versiones de BricsCAD del equipo y edición (Pro, BIM, Ultimate).]
- [NECESITA ACLARACIÓN: ¿qué mecanismo de carga automática usará el equipo (APPLOAD con inicio, paquete)?]
