# Pruebas en AutoCAD 2025, 2026 y 2027

IM-Terra se compila para AutoCAD 2025-2026 (.NET 8) y AutoCAD 2027 (.NET 10) desde la versión que incluye la spec 013, pero
**AutoCAD 2027 se probó con interfaz el 17/12/2026** con este guion (sección 1) y una prueba de trabajo; **2025 y 2026 todavía no**,
porque en el gabinete no hay equipos con ellas. Este guion es para el primer equipo que las tenga. Para AutoCAD 2018-2024 no cambia nada.

## Qué se instala

El mismo paquete sirve para todas las versiones. `PackageContents.xml` hace que cada AutoCAD cargue solo su compilación:

| AutoCAD | Serie | DLL que carga | Entorno |
|---|---|---|---|
| 2018 – 2024 | R22.0 – R24.3 | `Contents\IMTerra.dll` | .NET Framework 4.8 |
| 2025 – 2026 | R25.0 – R25.1 | `Contents\2025\IMTerra.dll` | .NET 8 |
| 2027 | R26.0 | `Contents\2027\IMTerra.dll` | .NET 10 |

`Resources` y `actualizacion.json` están una sola vez, en `Contents`, y las tres compilaciones los usan.

## 1. Carga del paquete (con interfaz)

1. Instalar como siempre: descomprimir `IMTerra-x.y.z.zip` y ejecutar `Instalar IM-Terra.cmd`.
2. Abrir AutoCAD. En la línea de comandos debe salir «IM-Terra x.y.z cargado».
3. `ITDIAG`: comprobar la versión de AutoCAD, el entorno .NET (.NET 8 en 2025-2026, .NET 10 en 2027) y la ruta de la DLL
   cargada (`Contents\2025` o `Contents\2027`), y que no hay fallos.
4. Comprobar la cinta (pestaña IM-Terra con iconos, no iniciales) y `ITAYUDA`.
5. Abrir un par de diálogos con vista previa (`ITETIQ`, `ITPUNIMP`) y cerrarlos.
6. `ITACTUALIZAR`: debe consultar el origen sin errores.
7. Si algo falla, anotar el mensaje exacto y la salida de `ITDIAG`.

## 2. Pruebas sin interfaz (`accoreconsole`)

Son las mismas sondas que en AutoCAD 2018 (`ITPRUEBA`, `ITPRUEBAPRESENTACION`, `ITPRUEBADIALOGOS`...), cargando la DLL de su versión.
Para cada sonda, un `.scr` como este (cambiar `2025` por `2027` en AutoCAD 2027):

```
SECURELOAD
0
_NETLOAD
"%APPDATA%\Autodesk\ApplicationPlugins\IMTerra.bundle\Contents\2025\IMTerra.dll"
ITPRUEBA
_.SAVEAS
2018
"C:\pruebas\salida\out_ITPRUEBA.dwg"
_.QUIT
```

(escriba la ruta de `%APPDATA%` completa: el `.scr` no expande variables).

Y se ejecuta con el `accoreconsole.exe` de esa versión, **siempre con `/isolate`**, para no tocar el perfil del usuario:

```
"C:\Program Files\Autodesk\AutoCAD 2025\accoreconsole.exe" /i vacio.dwg /s prueba.scr /isolate itprueba C:\pruebas\iso
```

- Borrar antes el `.dwg` de salida: si existe, `SAVEAS` pregunta y la consola se queda esperando.
- Las sondas que comparan con datos de referencia necesitan las variables `ITCP_EJEMPLOS` y `ITCP_PRUEBAS25`; sin ellas se omiten
  con una línea «OMITIDO», no fallan.
- Comparar el resumen de cada sonda (OK, fallos, omitidas) con el de AutoCAD 2018 en el mismo equipo y con los mismos datos.

## 3. Resultado

Anotar en la spec 013 (`validacion.md`) la versión de AutoCAD, la fecha, lo que funciona y lo que no. Si una versión de 2025 o 2026
actualizada a .NET 10 no carga la compilación de .NET 8, es el riesgo R-3 de la spec (decisión D-6): se decide entonces cómo resolverlo.
