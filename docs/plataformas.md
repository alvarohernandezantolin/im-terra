# Plataformas soportadas

Objetivo de IM-Terra: funcionar en **todas las versiones de AutoCAD que admiten complementos .NET**, y en **ZWCAD** y **BricsCAD**, que son los CAD con los que trabaja el equipo. Una sola fuente (principio 3 de la constitución); las diferencias viven en la capa de compatibilidad (spec 012).

## Matriz

| Plataforma | Versiones | Entorno .NET | Objetivo de compilación | Estado |
|---|---|---|---|---|
| AutoCAD | 2018 – 2024 | .NET Framework 4.7 / 4.8 | `net46` (carga en 2018-2024) | **Soportado.** En la oficina se usan **2018, 2020 y 2024**. Compilado contra 2018 y probado sin interfaz en 2018; 2020 y 2024 pendientes de probar en equipos de la oficina (spec 000/012). |
| AutoCAD | 2025 – 2026 | .NET 8 (no compatible a nivel binario con 2024) | `net8.0-windows` (`src/IMTerra.AutoCad`, `-p:Serie=2025`) | **Compilado, sin probar** (spec 013): no hay equipos con 2025 ni 2026. Va en el paquete, en `Contents\2025`. Guion: [pruebas-autocad-2025.md](pruebas-autocad-2025.md). |
| AutoCAD | 2027 | .NET 10 (no compatible a nivel binario con 2025-2026) | `net10.0-windows` (`src/IMTerra.AutoCad`, `-p:Serie=2027`) | **Probado** con interfaz el 17/12/2026 con la 0.2.2 y la 0.3.0: carga, cinta, diálogos, `ITMENU` y una prueba de trabajo (puntos, superficie, curvas). Va en el paquete, en `Contents\2027`. Compilarlo necesita el SDK de .NET 10. |
| AutoCAD | 2013 – 2017 | .NET Framework 4.0 – 4.6 según versión (por verificar) | `net45`/`net46` | **Fuera de alcance** (decisión 2026-11-02) |
| ZWCAD | 2024 – 2026 (por confirmar) | .NET Framework 4.7 / 4.8; no consta .NET 8 | `net47`/`net48` con DLL `ZwManaged`/`ZwDatabaseMgd` | **Aplazado: no hay acceso a ZWCAD** (spec 014). La capa se diseña para admitirlo (otro `.map` y otro proyecto), sin probarlo. |
| BricsCAD | V26 y posteriores | .NET 8 | `net8.0-windows` con `BrxMgd`/`TD_Mgd` | **En preparación** (spec 012 y 015): proyecto `src/IMTerra.BricsCad` y guía [pruebas-bricscad.md](pruebas-bricscad.md); sin equipo con V26 para probarlo (se deja preparado como V25; la prueba la hace un compañero con BricsCAD Pro o superior). Edición base sin API .NET: fuera de alcance. |
| BricsCAD | V25 (Pro) | .NET Framework 4.8 (confirmado) | `net48` | **Probado en V25.2 Pro (spec 015):** compila (etapa completa), se carga con `NETLOAD` o solo (script `deploy/bricscad`), tiene la pestaña «IM-Terra» en la cinta y el menú «IM-Terra» en la barra (spec 033: `.cui` parcial), y el guion de pruebas da 22 de 22 filas correctas (tres tras corregir diferencias de la API: bloques no dinámicos, definición de imágenes). V24 y anteriores: sin probar. Resultados en [pruebas-bricscad.md](pruebas-bricscad.md). |

Fuera de alcance: **AutoCAD LT** (no carga complementos .NET), AutoCAD para Mac y AutoCAD Web, y versiones de 32 bits.

## Lo que se sabe (y lo que no) de cada API

- **AutoCAD 2025-2026** usan .NET 8 y son binariamente incompatibles con 2024: hay que recompilar contra los ensamblados de 2025 (2026 carga lo compilado para 2025). **AutoCAD 2027** usa .NET 10 y exige otra recompilación. Las fuentes compartidas compilan para las dos sin cambios de código; solo hubo que registrar la página de códigos 1252, que .NET 8 y 10 no traen activada (`IMTerra.Core.TextEncodings`).
- Las referencias de 2025-2027 salen de los paquetes NuGet de Autodesk (`AutoCAD.NET` 25.0.1 y 26.0.0), solo para compilar: no hace falta tener esos AutoCAD instalados para compilar, y sus DLL no van en el paquete.
- **ZWCAD** ofrece una API .NET casi calcada a la de AutoCAD con otros nombres: ensamblados `ZwManaged.dll` y `ZwDatabaseMgd.dll`; espacios de nombres `ZwSoft.ZwCAD.*` en vez de `Autodesk.AutoCAD.*`; prefijo `Zcad` en vez de `Acad` en la interoperabilidad COM. La guía oficial de migración que se ha podido leer es de ZWCAD 2015; **la API de cinta (ribbon) no está documentada en lo que se ha consultado**.
- **BricsCAD** declara su API .NET *compatible a nivel de código fuente* con la de AutoCAD (no a nivel binario): se recomienda un único árbol de fuentes con alias de espacios de nombres por plataforma. Referencia `BrxMgd.dll` y `TD_Mgd.dll`. **Requiere licencia Pro o superior** para la API. Desde V26 el entorno .NET es .NET 8 y exige recompilar.
- **Cosas que usa IM-Terra y que hay que comprobar en cada CAD** (riesgos de la spec 012): cinta de opciones (`Autodesk.Windows`), gráficos provisionales (`TransientManager`), entidad imagen raster (`RasterImage`, `DrawOrderTable`), ventanas de presentación (`Viewport`), diálogo de archivos propio del CAD, evento `Idle`, carga automática de paquetes (`PackageContents.xml`), `accoreconsole` para pruebas sin interfaz.

## Fuentes

- AutoCAD 2025 y .NET 8: [Autodesk, migración a .NET 8](https://blog.autodesk.io/autocad-2025-dotnet8-migration/); [foro, guía de migración](https://forums.autodesk.com/t5/net/migration-guide-net-framework-to-autocad-2025-net-8-0/td-p/12676274/page/3).
- ZWCAD: [guía de migración .NET](https://zwcad.freshdesk.com/support/solutions/articles/6000096986--net-net-migration-manual); [paquete NuGet ZWCad.Net.2025](https://www-1.nuget.org/packages/ZWCad.Net.2025); [ZWCAD.NetApi 2026](https://nuget.org/packages/zwcad.netapi).
- BricsCAD: [BRX, código común con AutoCAD](https://developer.bricsys.com/bricscad/help/en_US/V24/DevRef/source/BRX_01.htm); [foro, .NET API y AutoCAD](https://forum.bricsys.com/discussion/comment/20408/); [plugins .NET en V26](https://help.bricsys.com/en-us/document/knowledge-base/how-to/how-to-develop-and-run-net-plugins-in-bricscad-v26); [paquete BricsCAD.26.NET](https://www.nuget.org/packages/BricsCAD.26.NET).
- AutoCAD LT: [AutoLISP, novedades y límites](https://help.autodesk.com/cloudhelp/2027/ESP/AutoCAD-AutoLISP/files/GUID-037BF4D4-755E-4A5C-8136-80E85CCEDF3E.htm).
