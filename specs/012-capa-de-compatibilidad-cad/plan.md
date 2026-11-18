# Plan técnico — Spec 012 (aprobado el 2026-11-02)

## Punto de partida (medido)
- Núcleo: 5.921 líneas en 27 ficheros, **cero** referencias a CAD. `Cad` 5.078, `Commands` 2.594, `UI` 3.929.
- Un proyecto `net46`, referencias a las DLL de AutoCAD 2018. Espacios de nombres usados: `DatabaseServices`, `Geometry`, `Runtime`, `EditorInput`, `ApplicationServices`, `Colors`, `GraphicsInterface`, `Windows` (cinta de AutoCAD, `AdWindows`) y `Autodesk.AutoCAD.Windows.OpenFileDialog`.
- Este equipo sólo tiene AutoCAD 2018 (con `accoreconsole`); SDK .NET 8 instalado; `BitMiracle.LibTiff.NET` incluye `netstandard2.0`.

## Estructura (RF-1, RF-2, RF-3)

```
src/
  IMTerra.Core/            # Núcleo + actualizador. Sin CAD. net46 y net8.0 (multi-objetivo)
  IMTerra/                 # AutoCAD (2018-2024, net46). Contiene LAS FUENTES COMPARTIDAS: Cad, Commands, UI, Plugin.cs
  IMTerra.BricsCad/        # Proyecto de BricsCAD: no tiene fuentes propias salvo Platform/
    Platform/              #   arranque mínimo, cinta/menú de BricsCAD, ...
    IMTerra.BricsCad.csproj
deploy/hosts/
  BricsCad.map             # correspondencia de espacios de nombres AutoCAD -> BricsCAD (datos, editable)
  generar-fuentes.ps1      # copia las fuentes compartidas aplicando el mapa
```

## Decisiones

**D1. Núcleo como ensamblado propio, multi-objetivo.** `IMTerra.Core` (`net46;net8.0`) sin ninguna referencia de CAD: violarlo es un error de compilación (más una prueba que lo comprueba). Lo comparten AutoCAD, BricsCAD y las pruebas. *Alternativa descartada:* seguir enlazando los ficheros en cada proyecto (no impide una referencia accidental).

**D2. Un proyecto por plataforma que compila las mismas fuentes.** Las fuentes de `Cad`, `Commands`, `UI` y `Plugin.cs` se escriben con los nombres de AutoCAD (como hasta ahora). El proyecto de AutoCAD las compila tal cual; el de otra plataforma las **copia a `obj/` aplicando el mapa de espacios de nombres** y compila las copias (con `#line` para depurar contra el original).
- *Por qué no `global using`:* añadiría a todos los ficheros espacios de nombres que hoy no importan (por ejemplo `Application` y `Color` de AutoCAD frente a los de WinForms/Drawing) y provocaría ambigüedades en decenas de ficheros; y el mapa de BricsCAD no está verificado, de modo que conviene que sea un dato editable y no código.
- *Por qué no `#if` por fichero:* contradice RF-3 (dispersa las diferencias).
- *Coste:* sólo cubre diferencias de **nombres**; las de **comportamiento** van a `Platform/<Host>` (D3).

**D3. Capa de compatibilidad = ficheros de `Platform/<Host>`** que sustituyen a los de AutoCAD que no se pueden transformar: para BricsCAD, de entrada la cinta (`UI/RibbonBuilder.cs` usa `Autodesk.Windows`, que BricsCAD no tiene; se sustituye por un arranque sin cinta que remite a `ITAYUDA`). Más adelante: gráficos provisionales, diálogo de archivos, detección de versión.

**D4. Etapas de compilación** (RF-12): `Etapa=Minima` compila sólo el arranque de la plataforma y el diagnóstico (`ITDIAG`) para validar la correspondencia de nombres y la carga; `Etapa=Completa` compila todos los comandos. Así la primera prueba del compañero tiene pocos puntos de fallo.

**D5. `ITDIAG`** (RF-4, RF-8, RF-11): comando de las fuentes compartidas que escribe un informe (`%TEMP%\IMTerra-diagnostico-<plataforma>.txt`): plataforma, versión, entorno .NET, ensamblados cargados y comprobaciones con OK/FALLO y la excepción de cada una (transacción, capa, línea, bloque con datos extendidos, gráficos provisionales, imagen raster, ventanas de presentación, diálogo de archivos, evento de inactividad, `SendStringToExecute`). Sirve igual en AutoCAD (donde se prueba sin interfaz) y en BricsCAD.

**D6. JSON propio mínimo en el núcleo.** El actualizador usa `JavaScriptSerializer` (sólo .NET Framework). Se sustituye por un lector JSON mínimo en el núcleo, común a todos los entornos (sin condicionales de entorno y sin dependencias nuevas).

**D7. Un solo zip, un paquete por plataforma** (RF-10): `IMTerra-x.y.z.zip` con `IMTerra.bundle` (AutoCAD) y, cuando exista, el de BricsCAD; el instalador instala el de cada CAD detectado. Se implementa en T6.

## Objetivo de compilación de BricsCAD
BricsCAD V26 y posteriores cargan .NET 8; las anteriores, .NET Framework 4.8. El proyecto acepta `-p:BricsTarget=net8.0-windows` (por defecto) o `net48`, y la ruta de instalación `-p:BricsDir=...`. El núcleo es multi-objetivo precisamente para esto.

## Pruebas (RF-2, RF-8)
- Arquitectura: `CoreTests` abre `IMTerra.Core.dll` y falla si referencia algún ensamblado de CAD.
- AutoCAD: `accoreconsole` (`ITPRUEBA`, `ITPRUEBAPRESENTACION`, `ITDIAG`).
- **Verificación del mecanismo de generación sin BricsCAD:** el proyecto de BricsCAD admite `-p:Mapa=identidad -p:Referencias=AutoCAD`, que genera las copias con el mapa vacío y las compila contra las DLL de AutoCAD 2018. Eso prueba la tubería (copias, `#line`, etapas, ficheros de plataforma) salvo la correspondencia de nombres propia de BricsCAD.
- BricsCAD: el compañero sigue `docs/pruebas-bricscad.md` y envía el informe de `ITDIAG` y la tabla del guion.

## Riesgos
1. La correspondencia de nombres de BricsCAD no está verificada: se corrige en `BricsCad.map` con los errores del primer intento (D2, D4).
2. Diferencias de comportamiento (cinta, gráficos provisionales, imagen raster) que la capa debe absorber (D3).
3. Licencia: la API .NET de BricsCAD exige Pro o superior (RF, casos límite).
4. Sin ZWCAD: la capa se diseña para él (mapa y proyecto análogos) pero no se prueba hasta tener acceso.
5. Dos entornos .NET en BricsCAD (Framework y .NET 8): el núcleo multi-objetivo y las fuentes compartidas deben compilar para ambos (control por la etapa «Completa» de cada uno).

## Cobertura de RF
RF-1, RF-2: D1, D2. RF-3: D2, D3, D6. RF-4, RF-8, RF-11: D5. RF-5, RF-6, RF-7: D3 y T4/T5. RF-9: `docs/plataformas.md`. RF-10: D7. RF-12: D2, D4, mapa y guía.
