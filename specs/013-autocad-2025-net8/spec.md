# Spec 013 — AutoCAD 2025 y posteriores (.NET 8) (Fase H2)

**Estado:** Borrador · **Fase:** H2 · **Depende de:** 012 · **Estimación:** 4-8 días

## Contexto y objetivo
AutoCAD 2025 cambió el entorno de complementos a .NET 8 y es binariamente incompatible con 2024: el complemento actual (.NET Framework) hay que recompilarlo contra los ensamblados de 2025. Esta spec lo soporta con la capa de la spec 012.

## Usuarios / actores
Compañeros con AutoCAD 2025 o posterior.

## Historias de usuario
- H1: Como compañero con AutoCAD 2025 quiero instalar IM-Terra y usar los mismos comandos.

## Requisitos funcionales
- RF-1: EL SISTEMA se compilará para `net8.0-windows` contra los ensamblados de AutoCAD 2025 (y, cuando existan, los posteriores) a partir de las mismas fuentes que el objetivo de 2018-2024.
- RF-2: EL SISTEMA funcionará sin depender de bibliotecas exclusivas de .NET Framework (la lectura de JSON y la compresión usarán equivalentes de .NET 8 o una implementación propia).
- RF-3: EL SISTEMA cargará mediante `PackageContents.xml` con el rango de series de AutoCAD 2025 en adelante.
- RF-4: CUANDO se instale en un equipo con varias versiones de AutoCAD, EL SISTEMA instalará la compilación adecuada a cada una.
- RF-5: EL SISTEMA pasará las pruebas de `CoreTests` y las pruebas sin interfaz sobre `accoreconsole` de AutoCAD 2025.
- RF-6: EL SISTEMA ofrecerá los mismos comandos, diálogos y cinta que en 2018-2024.

## Requisitos no funcionales
La lectura de TIFF, los diálogos con `WinForms` y la cinta funcionan con el entorno .NET 8 (WPF/WinForms para Windows).

## Casos límite
Dos AutoCAD de distinto entorno en el mismo equipo; bibliotecas NuGet sin objetivo .NET 8; cambios de API entre 2024 y 2025 (guía de migración del SDK).

## Fuera de alcance
Soporte de AutoCAD en otros sistemas operativos.

## Criterios de finalización
`ITPRUEBA` y `ITPRUEBAPRESENTACION` en verde con `accoreconsole` 2025; carga y cinta verificadas en un AutoCAD 2025 de pantalla.

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿versiones de AutoCAD 2025 y 2026 disponibles para probar?]
