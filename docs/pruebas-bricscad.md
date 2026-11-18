# IM-Terra en BricsCAD: cómo arrancarlo y probarlo

Guía para quien tenga BricsCAD (**Pro o superior**) y vaya a compilar, cargar y probar IM-Terra. El objetivo no es que todo funcione a la primera, sino **descubrir con datos qué funciona y qué no** y enviar el resultado. Esto es la tarea T3 de la [spec 012](../specs/012-capa-de-compatibilidad-cad/spec.md).

> **Edición de BricsCAD.** Según Bricsys, la API .NET sólo está en la edición Pro o superior. Con la edición base IM-Terra no puede cargarse: si `NETLOAD` falla por eso, anótelo y pare.

## Qué se va a hacer
1. Averiguar la versión de BricsCAD y qué entorno .NET usa (de ella depende cómo se compila).
2. Dejar que una herramienta lea las DLL de BricsCAD y **proponga la correspondencia de nombres** con AutoCAD.
3. Compilar la **etapa mínima** (sólo arranque y diagnóstico), cargarla y generar el informe `ITDIAG`.
4. Compilar la **etapa completa** (todos los comandos) y ejecutar el [guion de pruebas](guion-pruebas.md).
5. Enviar el material (véase al final).

IM-Terra se escribe una sola vez con los nombres de AutoCAD; para BricsCAD se genera una copia de las fuentes cambiando los espacios de nombres según el fichero [`deploy/hosts/BricsCad.map`](../deploy/hosts/BricsCad.map). **Ese fichero no está verificado**: corregirlo es parte de la prueba, y no hace falta tocar código.

## Requisitos
- **.NET SDK 8** o posterior (`dotnet --version`). Descarga: <https://dotnet.microsoft.com/download>.
- **Git** y el repositorio clonado (ver [GITHUB.md](GITHUB.md)), o la carpeta del proyecto que le hayan pasado.
- BricsCAD **Pro o superior** instalado. Trabaje con **dibujos de prueba o copias**: `ITDIAG` no modifica el dibujo, pero otros comandos del guion sí.

## Paso 0. Versión y entorno .NET
En BricsCAD, comando `ABOUT` (o *Ayuda > Acerca de*): anote la **versión** y la **edición**. Localice la carpeta de instalación (la que contiene `BricsCAD.exe`, `BrxMgd.dll` y `TD_Mgd.dll`; suele ser `C:\Program Files\Bricsys\BricsCAD V26 es_ES`).

| BricsCAD | Entorno .NET | Parámetro de compilación |
|---|---|---|
| V26 y posteriores | .NET 8 | `-p:BricsTarget=net8.0-windows` (es el valor por defecto) |
| V25 y anteriores | .NET Framework 4.8 | `-p:BricsTarget=net48` |

## Paso 1. Descubrir la correspondencia de nombres
Desde la carpeta del proyecto:

```bash
dotnet run --project tools/DescubrirApi -- "C:\Program Files\Bricsys\BricsCAD V26 es_ES" --salida descubrir.txt
```

La herramienta **no carga** las DLL; lee sus metadatos y escribe, entre otras cosas, la sección «Correspondencia propuesta». Compárela con `deploy/hosts/BricsCad.map` y corrija el `.map` (una línea `Autodesk.AutoCAD.X=Espacio.De.Nombres` por espacio). Las líneas de `...ApplicationServices.Core.Application` van **antes** que las de `...ApplicationServices`.

## Paso 2. Etapa mínima
```bash
dotnet build src/IMTerra.BricsCad -c Release -p:BricsDir="C:\Program Files\Bricsys\BricsCAD V26 es_ES"
```
(añada `-p:BricsTarget=net48` si su BricsCAD es V25 o anterior.) Si falla:
- **«no existe el espacio de nombres …»**: la correspondencia del `.map` es incorrecta para ese espacio; corríjala con el resultado del paso 1 y repita.
- **«no se encuentra BrxMgd.dll / TD_Mgd.dll»**: `BricsDir` no apunta a la carpeta correcta.
- **Cualquier otro error**: guarde la salida completa; es justo lo que necesita saber el desarrollador. Los errores indican el fichero original (no el generado) gracias a `#line`.

Resultado: `src\IMTerra.BricsCad\bin\Release\<entorno>\IMTerra.dll`.

## Paso 3. Cargar y diagnosticar
1. En BricsCAD: `NETLOAD` y elija `IMTerra.dll`. Si pregunta por confiar en el ensamblado, acepte. Debe aparecer *«IM-Terra (etapa mínima) cargado…»*.
2. Ejecute **`ITDIAG`**. Escribe el informe en `%TEMP%\IMTerra-diagnostico-BricsCAD.txt` y resume el resultado en la línea de comandos.
3. Abra el informe. Las líneas `OK` son lo que funciona; las `FALLO` llevan la excepción. Tres `FALLO` de la sección «capacidades» (`OpenFileDialog`, `RibbonControl`, `ComponentManager`) son esperables y sólo informan de que esos tipos tienen otro nombre u otro sitio en BricsCAD: las líneas de la sección «Tipos que usa IM-Terra» dicen dónde.

## Paso 4. Etapa completa
```bash
dotnet build src/IMTerra.BricsCad -c Release -p:BricsDir="C:\Program Files\Bricsys\BricsCAD V26 es_ES" -p:Etapa=Completa
```
Aquí es normal que aparezcan errores de compilación: cada uno es una diferencia de API que hay que resolver. **No los corrija a mano en el código compartido**; envíelos (véase abajo). Si compila:
1. Cierre BricsCAD (un ensamblado .NET cargado no se puede sustituir) y vuélvalo a abrir.
2. `NETLOAD` de la nueva `IMTerra.dll`. Escriba `ITAYUDA`: debe listar los comandos. En BricsCAD todavía **no hay cinta ni menú**: se escriben los comandos `IT…`.
3. Ejecute el [guion de pruebas](guion-pruebas.md) y rellene la columna de resultado.

## Qué enviar
1. `descubrir.txt` (paso 1) y, si lo ha cambiado, su `BricsCad.map`.
2. La **salida completa** de `dotnet build` de cada intento que falle.
3. `IMTerra-diagnostico-BricsCAD.txt` (paso 3).
4. La tabla del guion con el resultado de cada fila y, en los fallos, el texto del error o una captura.
5. Versión y edición exactas de BricsCAD y el entorno .NET usado.

Con eso el desarrollador ajusta el `.map` y la carpeta `src/IMTerra.BricsCad/Platform` y vuelve a generar. Si trabaja con Claude Code, el fichero `AGENTS.md` y la spec 012 le dan el contexto; la regla es la misma: **los cambios de comportamiento empiezan por la spec**.

## Alternativa: paquete NuGet de BricsCAD (V26 y posteriores)
En vez de apuntar a la carpeta de instalación se puede usar el paquete NuGet oficial de Bricsys (`BricsCAD.26.NET`, ensamblados para .NET 8): `-p:BricsNuGet=26.2.3` (la versión que corresponda). Requiere descargarlo de nuget.org y sigue necesitando BricsCAD instalado para ejecutar.

## Notas
- `ITDIAG` y la etapa mínima no dejan rastro en el dibujo: las pruebas de escritura se hacen en transacciones que se descartan.
- ZWCAD queda aplazado hasta tener acceso a él; cuando exista, se hará con el mismo mecanismo (otro `.map` y otro proyecto).
- Si el mecanismo de carga automática (sin `NETLOAD`) le interesa, anótelo: es una duda abierta de la spec 012.
