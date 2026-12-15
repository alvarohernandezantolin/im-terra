# Trabajar en equipo con Git y GitHub

Guía para subir IM-Terra a GitHub y desarrollarlo entre dos (INGEMISUR SL e IMGA SLP). Los comandos son para la consola
de Git (Git Bash o PowerShell). Donde pone `ORG` va el propietario del repositorio en GitHub.

## 1. Una sola vez: preparar el equipo

1. **Git para Windows**: <https://git-scm.com/download/win> (en este equipo ya está). Compruébelo con `git --version`.
2. Dígale a Git quién es (se ve en cada cambio que haga):

   ```bash
   git config --global user.name "Nombre Apellidos"
   git config --global user.email "su.correo@empresa.es"
   git config --global core.autocrlf true
   ```

3. **Cuenta de GitHub** de cada uno, con verificación en dos pasos activada (Settings > Password and authentication).
4. Opcional: **GitHub CLI** (`winget install GitHub.cli`, luego `gh auth login`) para crear repositorios y releases desde la consola.

## 2. Dónde vive el repositorio

Dos opciones; recomiendo la primera porque el proyecto es de las dos empresas y no depende de la cuenta de una persona:

* **Organización** (gratuita): github.com > "+" > New organization, por ejemplo `IMGA-INGEMISUR`. Ambos entráis como *Owner*.
* Repositorio en la cuenta de uno de los dos y el otro como *Collaborator* (Settings > Collaborators > Add people, rol *Write*).

**El repositorio es público** (`alvarohernandezantolin/im-terra`): las versiones se publican en él y los AutoCAD del gabinete las
descargan sin token. Por eso no lleva material de terceros ni datos de clientes, y las specs de cada desarrollador se quedan
en su copia local (`specs/`, ignorada por Git; ver [sdd.md](sdd.md)).

## 3. Crear el repositorio y subir el proyecto

1. En GitHub: **New repository** > nombre `im-terra` > **sin** README, sin .gitignore y sin licencia (ya los lleva el proyecto).
2. En la carpeta del proyecto (la que contiene `src`, `deploy`, `tests`):

   ```bash
   git init -b main
   git add .
   git status
   ```

   Antes de seguir, mire la lista de `git status`: **no** deben aparecer `manuales/` (manuales de terceros), dibujos de prueba con datos reales, `specs/`,
   `dist/`, `bin/` ni `obj/` (el `.gitignore` ya los excluye). Si aparece algo así, no continúe y avise.

   ```bash
   git commit -m "IM-Terra 0.2.0: primera subida"
   git remote add origin https://github.com/ORG/im-terra.git
   git push -u origin main
   ```

   La primera vez Git abre el navegador para iniciar sesión en GitHub (Git Credential Manager). No hace falta teclear contraseñas.

3. **Invitar al compañero**: Settings > Collaborators (o, en la organización, Settings > Member privileges y añadirlo como miembro con rol *Write*).
4. Recomendado: proteger `main` (Settings > Branches > Add rule > `main` > *Require a pull request before merging*). Así ningún
   cambio entra sin que lo vea el otro.

## 4. El compañero se lo descarga

```bash
git clone https://github.com/ORG/im-terra.git
cd im-terra
dotnet build src/IMTerra -c Release
dotnet build tests/CoreTests -c Release
powershell -ExecutionPolicy Bypass -File deploy/instalar.ps1
```

Necesita **.NET SDK 6+** y **AutoCAD 2018** instalado (se usan sus DLL; para otra versión: `-p:AcadDir="C:\Program Files\Autodesk\AutoCAD 2024"`).
Las pruebas del núcleo que usan ficheros de ejemplo necesitan la carpeta de ejemplos (primer argumento de `CoreTests.exe` o variable
`ITCP_EJEMPLOS`; no está en el repositorio); sin ella se pueden
ejecutar el resto fijando `ITCP_SIN_RED=1` para saltar las que usan Internet.
El fichero `CLAUDE.md` de la raíz resume las normas del proyecto para quien programe con Claude Code.

## 5. Día a día entre dos

Regla de oro: **nadie trabaja directamente en `main`**. Cada tarea va en su rama y entra por *Pull Request* (PR).

```bash
git switch main
git pull                                   # empezar siempre con lo último
git switch -c feature/perfiles-cantera     # rama de la tarea
# ... programar, compilar, probar ...
git add -A
git commit -m "Perfiles: marcar el límite de cantera"
git push -u origin feature/perfiles-cantera
```

En GitHub aparece el botón **Compare & pull request**. El otro lo revisa (pestaña *Files changed*), comenta y aprueba; entonces
*Squash and merge* y borrar la rama. Después cada uno hace `git switch main && git pull`.

Consejos para no pisarse:

* **Avisarse de qué se toca.** Los ficheros grandes (`UI/Settings.cs`, `Cad/TerrainService.cs`, `Commands/*`) son donde más choques hay.
  Si uno añade opciones nuevas en `Settings.cs` y el otro también, los dos cambios suelen mezclarse solos, pero a veces hay *conflicto*.
* **Ramas cortas**: mejor un PR pequeño al día que uno enorme a la semana. Si la rama se alarga, traerse lo nuevo: `git pull origin main`.
* **Conflictos**: Git marca el fichero con `<<<<<<<`, `=======`, `>>>>>>>`. Se deja el resultado correcto, se quitan las marcas y
  `git add fichero && git commit`. Compile y pase las pruebas antes de subir.
* **Antes de abrir el PR**: `dotnet build` sin errores y `CoreTests` en verde. Si se toca algo que se ve en AutoCAD, una prueba con `ITPRUEBA...`.
* **Mensajes de commit** claros y en castellano: qué cambia y por qué, no «arreglos».
* **Cada PR cita su spec** (local, no se sube): las subtareas que cierra (`T2.3` de la spec) y los RF que cubre; si cambia un comportamiento, el PR incluye antes el cambio de la spec (ver [sdd.md](sdd.md)).
* **Un tema por PR**: el número de versión (`<Version>` en `src/Directory.Build.props`) lo sube quien publica (ver abajo), no cada PR.

## 6. Publicar una versión para el gabinete

Ver [DESPLIEGUE.md](DESPLIEGUE.md): se sube la versión, se genera el paquete con `deploy/empaquetar.ps1` y se deja en la carpeta de red o
como *Release* de GitHub; los AutoCAD de los compañeros la detectan al iniciarse.

## 7. Qué no debe subirse nunca

* Dibujos con datos reales de clientes, ortofotos, nubes de puntos, ficheros de proyecto.
* Manuales y programas de terceros (manuales en PDF, el instalador de GeoRefImg...).
* Las specs (`specs/`): son locales de cada desarrollador.
* Nombres de clientes y rutas personales, también en comentarios y mensajes de commit.
* Tokens, contraseñas y claves (el `.gitignore` excluye ficheros con «token» en el nombre, pero la regla es no escribirlos en ningún fichero del proyecto).
* Compilados (`bin/`, `obj/`, `dist/`): se generan.

Si se sube algo por error, avisar **antes** de seguir trabajando: quitarlo del historial es posible pero tiene que hacerse pronto.
