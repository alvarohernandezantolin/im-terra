# Tareas — Spec 011 (retroactiva + abiertas)

- [x] T1. Paquete, instalador y actualizador. (RF-1…RF-7) Hecho cuando: pruebas del actualizador en verde e instalación en una carpeta aislada.
  - [x] T1.1 `empaquetar.ps1`, `instalar-paquete.ps1`, `Instalar IM-Terra.cmd`, `LEEME.txt`.
  - [x] T1.2 `Updater` (núcleo) y `UpdateService` (arranque y comando `ITACTUALIZAR`).
  - [x] T1.3 Pruebas del actualizador.
- [ ] T2. Origen de versiones y primera publicación. (RF-2, RF-6) Hecho cuando: `actualizacion.json` con el origen real y una versión publicada.
  - [ ] T2.1 Resolver las dudas abiertas (ruta de red y/o GitHub).
  - [ ] T2.2 Editar `deploy/actualizacion.json` y publicar la 0.2.0.
  - [ ] T2.3 Probar que un puesto detecta una 0.3.0 de prueba (spec 000, T4).
- [ ] T3. Primera subida a GitHub e invitación al compañero. (`docs/GITHUB.md`) Hecho cuando: el compañero clona, compila y pasa `CoreTests`.
  - [ ] T3.1 Crear la organización y el repositorio privado.
  - [ ] T3.2 Revisar `git status` y subir.
  - [ ] T3.3 Invitar y proteger `main`.
- [ ] T4. Nota de versiones. (RF-3) Hecho cuando: las notas del aviso salen de un `CHANGELOG.md`.
  - [ ] T4.1 Crear `CHANGELOG.md` (formato por versión).
  - [ ] T4.2 `empaquetar.ps1` lee las notas de la versión actual.
- [ ] T5. Instalación por plataforma (ZWCAD, BricsCAD, AutoCAD 2025+). (RF-1, RF-4) Hecho cuando: el instalador detecta los CAD instalados. Depende de la spec 012.
