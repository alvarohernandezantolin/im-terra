# Instalar y actualizar IM-Terra en los puestos del gabinete

## Cómo funciona

1. Quien desarrolla publica una **versión**: un paquete `IMTerra-x.y.z.zip` en un **origen** (una carpeta de red o una release de GitHub).
2. Cada puesto instala el paquete una vez (`Instalar IM-Terra.cmd`).
3. A partir de entonces, **al abrir AutoCAD** IM-Terra consulta el origen en segundo plano (sin retrasar el arranque; máximo 6 s de espera, y si no hay
   conexión no avisa de nada). Si hay una versión más nueva, muestra un cuadro con las notas de la versión y tres botones:
   **Instalar ahora**, **Más tarde** (vuelve a avisar en el siguiente arranque) y **Omitir esta versión**.
4. Al instalar, los ficheros nuevos sustituyen a los antiguos (los que AutoCAD tiene cargados se renombran a `.old`) y la versión nueva se carga
   **la próxima vez que se abra AutoCAD**. `ITACTUALIZAR` (botón *Actualizar* de la pestaña IM-Terra) hace la misma comprobación cuando se quiera.

No hace falta ser administrador: se instala en `%APPDATA%\Autodesk\ApplicationPlugins\IMTerra.bundle` del usuario.

El paquete sirve para AutoCAD 2018 a 2027: lleva una compilación por generación y cada AutoCAD carga la suya
(`Contents` para 2018-2024, `Contents\2025` para 2025-2026 y `Contents\2027` para 2027). 2027 se ha probado con interfaz; 2025 y 2026 todavía no:
[pruebas-autocad-2025.md](pruebas-autocad-2025.md).

## Elegir el origen (una sola vez)

**Origen en uso:** `github:alvarohernandezantolin/im-terra`, las releases de este mismo repositorio, que es público
(<https://github.com/alvarohernandezantolin/im-terra/releases>). Los puestos descargan los paquetes sin cuenta ni token.

Se escribe en `deploy/actualizacion.json` y viaja dentro de todos los paquetes, así que los puestos no tienen que configurar nada:

```json
{ "source": "\\\\servidor\\IM-Terra" }
```

o bien `{ "source": "github:ORG/im-terra" }`. Cada usuario puede cambiarlo en `ITACTUALIZAR` > *Opciones* (tiene prioridad sobre el del paquete).

| Origen | Cuándo | Notas |
|---|---|---|
| **Carpeta de red** (NAS, `\\servidor\carpeta`) | Recomendado para el gabinete | Sin cuentas ni tokens. Basta con que los puestos lean la carpeta y los desarrolladores puedan escribir. |
| **Release de GitHub** (`github:ORG/im-terra`) | Repositorio público, o privado con token | En un repositorio privado cada puesto necesitaría la variable de entorno `IMTERRA_GITHUB_TOKEN` (token de sólo lectura de *Contents*). Poco práctico para muchos puestos. |

## Publicar una versión

1. Subir `<Version>` en `src/Directory.Build.props` (por ejemplo `0.3.0`). Es la que compara cada AutoCAD: si no sube, nadie recibe aviso.
2. Pasar las pruebas (`CoreTests`, `ITPRUEBA...`).
3. Generar el paquete y, si es a la carpeta de red, publicarlo. Hace falta el **SDK de .NET 10** (`winget install Microsoft.DotNet.SDK.10`), además del
   de siempre: `empaquetar.ps1` compila también AutoCAD 2025-2026 y 2027 y se para si falta.

   ```bash
   powershell -ExecutionPolicy Bypass -File deploy/empaquetar.ps1 -Publicar "\\servidor\IM-Terra" -Notas "Qué trae esta versión (se ve en el aviso)"
   ```

   Crea `dist/IMTerra-0.3.0.zip` y `dist/latest.json` (con la huella SHA-256), copia el `.zip` y por último `latest.json` a la carpeta de red
   (así nadie ve la versión antes de que exista el paquete). Se niega a publicar si ya hay allí una versión más nueva.
4. Para GitHub (el origen en uso): subir la etiqueta y crear la release, con el zip, en este repositorio.

   ```bash
   git tag v0.3.0
   git push origin v0.3.0
   gh release create v0.3.0 dist/IMTerra-0.3.0.zip --title "IM-Terra 0.3.0" --notes "Qué trae esta versión"
   ```

   GitHub calcula la huella SHA-256 del zip y el actualizador la comprueba antes de instalar. El repositorio y sus releases son
   públicos: las notas, como el código, no nombran a otros programas, fabricantes ni clientes.

   Mientras AutoCAD 2025 y 2026 no se hayan probado, las notas lo dicen: «AutoCAD 2025 y 2026: incluido, todavía sin probar».

   (Sin GitHub CLI: en la web, *Releases > Draft a new release*, etiqueta `v0.3.0`, adjuntar el `.zip` y publicar.) El nombre del fichero debe
   ser `IMTerra-x.y.z.zip`.
5. Un compañero nuevo: que descargue `IMTerra-x.y.z.zip` de la última release, <https://github.com/alvarohernandezantolin/im-terra/releases/latest>
   (o se lo dé usted), lo descomprima y ejecute `Instalar IM-Terra.cmd`.

## Seguridad

* El actualizador sólo lee del origen que usted configura, verifica la huella SHA-256 cuando el origen la da (`latest.json`, y GitHub) y rechaza
  paquetes con rutas fuera del paquete (`../`). Quien pueda escribir en la carpeta de red puede publicar código que cargarán los AutoCAD del gabinete:
  dele permisos de escritura sólo a quienes desarrollan.
* No se instala nada sin que el usuario pulse **Instalar ahora** (o ejecute `ITACTUALIZAR`).

## Si algo falla

* **No avisa de la versión nueva**: `ITACTUALIZAR` muestra el motivo (carpeta inaccesible, sin release...). En desarrollo (carga desde `bin\Release`, no desde un
  `.bundle`) la comprobación está desactivada a propósito.
* **«No hay permiso para escribir»**: el paquete está instalado para todos los usuarios o en una carpeta protegida. Cerrar AutoCAD y ejecutar
  `Instalar IM-Terra.cmd` del paquete.
* **Desactivarla en un puesto**: `ITACTUALIZAR` > *Opciones* > *Buscar al iniciar AutoCAD* = No.
