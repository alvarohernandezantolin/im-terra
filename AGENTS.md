# AGENTS.md — IM-Terra

## Proyecto
IM-Terra (Ingeniería Minera-Terra) es un complemento de CAD de INGEMISUR SL e IMGA SLP para topografía, modelos digitales del terreno y obra lineal (superficies, ejes, rasantes, perfiles, transversales, cubicaciones). Comandos `IT...`. C# sobre .NET Framework 4.6 (AutoCAD 2018-2024), .NET 8 (AutoCAD 2025-2026) y .NET 10 (AutoCAD 2027); el objetivo es AutoCAD (todas las versiones con API .NET), ZWCAD y BricsCAD (ver `docs/plataformas.md`). Descripción de usuario en `README.md`; instalación y publicación en `docs/DESPLIEGUE.md`; trabajo con Git en `docs/GITHUB.md`; metodología en `docs/sdd.md`.

Estructura:
* `src/IMTerra.Core`: ensamblado propio con la geometría, los formatos y el actualizador, **sin referencias de CAD** (net46 y net8.0; se prueba con `tests/CoreTests`, que además comprueba que no referencia ningún CAD).
* `src/IMTerra`: proyecto de AutoCAD y **fuentes compartidas** de todas las plataformas, escritas con los nombres de AutoCAD. `Cad`: servicios sobre la base de datos del CAD (incluye `Diagnostics.cs`, el comando `ITDIAG`). `Commands`: comandos `ITxxx` (`[CommandMethod("ITCP", ...)]`). `UI`: diálogos de opciones (clases de `Settings.cs` con atributos `Category/DisplayName/Description/EnabledIf/Limits`), vistas previas (`Previews*.cs`) y cinta (`RibbonBuilder.cs`).
* `src/IMTerra.AutoCad`: proyecto de AutoCAD 2025-2026 (`-p:Serie=2025`, .NET 8) y 2027 (`-p:Serie=2027`, .NET 10). No tiene fuentes: compila las de `src/IMTerra` contra los paquetes NuGet de Autodesk, solo para compilar (ver `docs/pruebas-autocad-2025.md`).
* `src/IMTerra.BricsCad`: proyecto de BricsCAD. No tiene lógica propia: genera copias de las fuentes compartidas aplicando `deploy/hosts/BricsCad.map` (etapas `Minima` y `Completa`; ver `docs/pruebas-bricscad.md`) y añade los ficheros de `Platform/`. Las diferencias de comportamiento entre CAD van ahí, nunca en las fuentes compartidas.
* `tools/DescubrirApi`: lee las DLL de un CAD sin cargarlas y propone el `.map` de espacios de nombres.
* `deploy/`: `instalar.ps1` (desarrollo), `empaquetar.ps1` (paquete + `latest.json`), `instalar-paquete.ps1` (el de los puestos), `hosts/` (mapas y generador de fuentes).
* `specs/`: specs **locales** de cada desarrollador (ignorada por Git, no se sube): una carpeta por SPEC (`NNN-nombre`) con `spec.md`, `plan.md` y `tasks.md`, y `specs/README.md` como hoja de ruta propia. La hoja de ruta pública y breve es `docs/hoja-de-ruta.md` (ver `docs/sdd.md`).

## Comandos
- Compilar: `dotnet build src/IMTerra -c Release` (usa las DLL de AutoCAD 2018; otra versión: `-p:AcadDir=...`). AutoCAD 2025-2026 y 2027: `dotnet build src/IMTerra.AutoCad -c Release -p:Serie=2025` (o `2027`, con el SDK de .NET 10). Empaquetar compila las tres y necesita el SDK de .NET 10.
- Tests del núcleo en .NET 8 y .NET 10: `dotnet build tests/CoreTests -c Release -p:TF=net8.0-windows` (o `net10.0-windows`); el ejecutable queda en `tests/CoreTests/bin/Release/<TF>/`.
- Tests del núcleo: `dotnet build tests/CoreTests -c Release` y `tests/CoreTests/bin/Release/CoreTests.exe <carpeta de ejemplos> <salida>` (la carpeta de ejemplos no está en el repositorio; también vale `ITCP_EJEMPLOS`) (`ITCP_SIN_RED=1` salta las pruebas con Internet).
- Tests dentro del CAD sin interfaz: `accoreconsole.exe /i dibujo.dwg /s prueba.scr /isolate usuario carpeta`, con un `.scr` que haga `SECURELOAD 0`, `_NETLOAD` de la DLL y un comando de prueba (`ITPRUEBA`, `ITPRUEBAPRESENTACION`, `ITPRUEBADIALOGOS`...). Terminar con `_.QUIT`; borrar antes el `.dwg` de salida o `SAVEAS` pregunta y se cuelga. Desde Git Bash, `MSYS_NO_PATHCONV=1`.
- Instalar (desarrollo): `powershell -ExecutionPolicy Bypass -File deploy/instalar.ps1`.

## Estilo y convenciones
- C# `LangVersion` 8, **net46: sin ValueTuple** en `src/` (clases o `Tuple`). Página de códigos 1252: `TextEncodings.Ansi`, nunca `Encoding.GetEncoding(1252)` (en .NET 8 y 10 falla). Identificadores en inglés; mensajes al usuario en castellano, con tildes.
- Comandos nuevos: entrada en `GeneralCommands.Commands` (Plugin.cs, para `ITAYUDA`), botón en la cinta, fila en el README y, si procede, una prueba.
- Los diálogos de opciones llevan vista previa que muestre cada parámetro.
- Identificadores heredados que NO se renombran: datos extendidos `INGEMISUR_TCP`, bloques y capas `ITCP_*`, grupo `ITCP`. Configuración en `%APPDATA%\IMTerra\config.xml` (se leen también `IngemisurTerra` e `IngemisurTcp`). El bloque de escala del cajetín es `AE_ESCALAS`, nunca `ESCALAS` (lo usan otros programas de perfiles).
- Versión: `<Version>` en `src/Directory.Build.props` (común a todos los proyectos); sólo se sube al publicar (el actualizador compara con ella).

## Reglas
- Lee `docs/constitution.md` y la spec activa en `specs/` antes de tocar código. Sigue el flujo de `docs/sdd.md`: spec → clarificación → plan → tareas → implementación (una subtarea cada vez, tests primero) → validación.
- No modifiques archivos de `specs/` salvo petición expresa o para marcar tareas hechas; un cambio de comportamiento empieza siempre por la spec.
- No añadas dependencias, ni cambies formatos de fichero o de configuración, sin actualizar antes la spec.
- El repositorio es público: no se suben dibujos con datos reales, manuales ni material de terceros, nombres de clientes, rutas personales ni tokens. Las specs se quedan en `specs/` (local).
- No toques la sesión de CAD de otra persona (sin clics ni capturas) y pide permiso antes de instalar en su equipo.

## Al terminar cualquier tarea
- Compila, ejecuta `CoreTests` (y la prueba sin interfaz que toque) y confirma en tu respuesta que todo pasa.
- Marca la subtarea en `tasks.md` e indica qué RF cubre. Párate: no empieces la siguiente.
