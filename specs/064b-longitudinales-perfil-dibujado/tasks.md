# Tareas 064b — Longitudinales ▸ perfil dibujado

Plan aprobado el 11/12/2026 («Sí, apruebo»; P-1 a P-5). Primero las pruebas; oráculos en `_pruebas\longitudinales_064b\`.

- [x] **T1 — Núcleo** (RF-1 a RF-6)
  - [x] T1.1 `Longitudinales064bTests`: vínculo, propiedades, proyección de puntos y de polilíneas, planta (puntos y perfil entero), rótulos, bloque y texto.
  - [x] T1.2 `ProfileLink` y `ProfileTools` en `IMTerra.Core/LongProfile/`.
- [x] **T2 — CAD** (RF-7 a RF-20)
  - [x] T2.1 `ProfileLinkService` e `ITPERLON` con origen `.LON` y vínculo.
  - [x] T2.2 `ITPERBORRAR`, `ITPERPROPIEDADES`, `ITPERREVISAR` e `ITPERINCORPORA`.
  - [x] T2.3 `ITPERPROYPUN`, `ITPERPROYPOL`, `ITPERPLANTAPUN` e `ITPERAPLANTA`.
  - [x] T2.4 `ITPERROTULAR`, `ITPERBLOQUE` e `ITPERTEXTO`; ajustes y vistas previas.
  - [x] T2.5 Menú, cinta, `ITAYUDA`, README y `MenuTests`; sonda `ITPRUEBA064B`; compilar BricsCAD Completa y Mínima.
- [x] **T3 — Comprobación en el CAD** (con permiso de Samuel)
  - [x] T3.1 Sonda `ITPRUEBA064B` en verde. *(30 comprobaciones, TODO CORRECTO.)*
  - [x] T3.2 Pasada en pantalla. *(`ITPERLON` con `.LON`, *Propiedades*, *Revisar* y *Borrar*; ver `VALIDACION_064b.md`.)*
- [x] **T4 — Validación y cierre**
  - [x] T4.1 `CoreTests` completo, `VALIDACION_064b.md`, ORDEN, FICHA, REGISTRO, memoria y copia en `im-terra\specs\`; reinstalar; commit local.
