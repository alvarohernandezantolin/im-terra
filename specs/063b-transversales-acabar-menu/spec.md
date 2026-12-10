# Spec 063b — Transversales ▸ lo que falta del menú

**Estado:** Aprobada (11/12/2026, «Sí, apruebo»; D-12 a D-14 como se proponen); hecha con reservas (11/12/2026, `VALIDACION_063b.md`) · **Rama:** `desarrollo_samuel` · **Depende de:**
- 034a-c (`.TRA`, `ITTRADIBUJAR`, `CrossDrawService` y su vínculo de matriz, `ITTRAPROYPUN`);
- 037 (`.TRE` dibujado con `ITTRADIBUJAR`);
- 060 (`PlanAxis`, `AxisQuery`);
- 020 (`TraFile`);
- 009 (listados);
- 045 (menú).

**Estimación:** 2-3 días.

## Contexto y objetivo
Segunda parte de la 063 (D-1): lo que falta de *Transversales* en el menú de MDT25. El Paso 0 (`Funciones_probadas.md` §83, oráculos en `_pruebas\transversales_063b\`) observó las siete entradas. Decisiones del 11/12/2026:
- D-9: *Dibujar Perfiles Esviados* queda «en parte», apuntando a `ITTRADIBUJAR`, que ya dibuja un `.TRE`;
- D-10: *Eliminar Refuerzo del Segmento* «no aplica», porque el segmento propio no guarda refuerzo;
- D-11: los cortes llevan datos propios y *Convertir Cortes* escribe el `.TRA` de tcpMDT.

## Usuarios
Proyectistas y topógrafos que trabajan con perfiles transversales dibujados.

## Historias
- **H1:** quiero superponer otro `.TRA` (otra fase o superficie) a una matriz ya dibujada, para compararlos.
- **H2:** quiero ver de qué fichero, eje y superficie sale una matriz dibujada, y sus PK y cotas.
- **H3:** quiero llevar a planta puntos que marco sobre un perfil dibujado, con un bloque y un listado de coordenadas.
- **H4:** quiero hacer perfiles uniendo a mano puntos topográficos en planta y pasarlos a `.TRA`.

## Lo observado (§83)
- **Añadir Perfiles al Dibujo:**
  - `.TRA` → capa (`PERTRAN-TRANS`), color (3) y tipo de línea (CONTINUOUS);
  - una polilínea por perfil de la matriz, emparejada por PK, con la escala del dibujo y sin textos;
  - no pide el eje.
- **Propiedades:**
  - designando el título de la matriz, muestra fichero, eje, superficie, PK inicial y final, número de cortes y cotas mínima, máxima y media;
  - *Actualizar automáticamente* sale atenuado.
- **Proyectar Puntos en Planta:**
  - eje (o `.EJE`) → bloque → eje del perfil en alzado → puntos designados;
  - en alzado, un círculo por punto; en planta, el bloque en X, Y con Z = cota;
  - listado con P.K., RET, X, Y y Z.
- **Dibujar Cortes:**
  - PK inicial e intervalo → puntos de izquierda a derecha → posición del eje → PK del siguiente corte (propuesto) → …;
  - cada corte es una polilínea 3D con el PK y el índice del vértice del eje.
- **Convertir Cortes:** cortes → `.TRA`, con el formato `%10.3f %8.3f %8.3f` + código, sin cabecera, desplazamiento = distancia en planta al vértice del eje con signo, y códigos `P<n>` y `EJE,P<n>`.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Cross/`, sin CAD)
- **RF-1, corte a perfil:** dados los vértices 3D de un corte, el índice del vértice del eje y su PK, se obtiene el perfil (PK, desplazamiento, cota y código por vértice). [§83; `t03_convertir_cortes.TRA`]
  - El desplazamiento es la distancia en planta al vértice del eje, con signo: negativo a la izquierda del sentido del eje, es decir, antes del vértice del eje en el corte.
  - Código `P<n>` con el número del punto (vacío si no lo hay) y `EJE,` delante en el del eje.
  - Un corte que vuelve atrás (desplazamientos no crecientes) se rechaza con aviso.
- **RF-2, `.TRA` de cortes:** el texto de *Convertir Cortes* con el formato de tcpMDT. Los perfiles se ordenan por PK. [§83]
- **RF-3, propiedades de un `.TRA`:** PK inicial y final, número de cortes y cotas mínima, máxima y media de todos los vértices; eje y superficie de la cabecera. [§83, `Solera8.TRA`: 0, 25, 7, 1233,023, 1234,342, 1233,682]

### CAD (`src/IMTerra`)
- **RF-4, Añadir Perfiles al Dibujo** (`ITTRAANADIR`):
  - designar un perfil de una matriz dibujada por IM-Terra (su eje o su título) → `.TRA` → cuadro con capa, color y tipo de línea (los valores por defecto de tcpMDT);
  - una polilínea por perfil de la matriz cuyo PK esté en el fichero, con el marco y las escalas de esa matriz.
- **RF-5, Propiedades** (`ITTRAPROPIEDADES`): designar el título o el eje de una matriz → cuadro de solo lectura con los datos de RF-3, más el título y el número de perfiles dibujados. Sin *Actualizar automáticamente* (D-12).
- **RF-6, Proyectar Puntos en Planta** (`ITTRAPLANTAPUN`):
  - eje en planta (dibujado o `.EJE`) → cuadro con el bloque (los de la biblioteca de IM-Terra, o un círculo si no hay), la capa y la altura → designar el eje de un perfil → puntos sobre el perfil (Intro) → otro perfil… (Intro);
  - en alzado, un círculo por punto; en planta, el bloque en (X, Y, Z = cota);
  - al final, el «Listado de Puntos» (P.K., RET, X, Y, Z) en la ventana de listados.
- **RF-7, Dibujar Cortes** (`ITTRACORTES`):
  - PK inicial e intervalo (0 = pedir cada PK) → por corte: puntos de MDT de izquierda a derecha (Intro), posición del eje y PK del siguiente (propuesto) → hasta Escape o Intro sin puntos;
  - cada corte, una polilínea 3D en `PERTRAN-TRANS` con datos `INGEMISUR_TCP` (PK e índice del eje). [§83; D-11]
- **RF-8, Convertir Cortes** (`ITTRACONVCORTES`): designar cortes de IM-Terra → `.TRA` (RF-1, RF-2) → mensaje «n perfiles generados, desde el PK a al PK b», con aviso de los cortes rechazados.
- **RF-9, menú, cinta y ayuda:**
  - las cinco órdenes nuevas en el menú y en la cinta;
  - *Dibujar Perfiles Esviados* → `~ITTRADIBUJAR` (D-9);
  - *Eliminar Refuerzo del Segmento* «no aplica» (D-10);
  - *Dibujar en Fases* sigue «en parte» (`~ITCOMPARAR`, §58);
  - `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** pruebas en `CoreTests` con `t03_convertir_cortes.TRA` (desde los vértices del DXF `t03_cortes.dxf` y los de `puntos_cortes.txt`) y con las propiedades de `Solera8.TRA`.
- **RNF-2:** en BricsCAD, la sonda comprueba lo dibujado frente a los DXF de tcpMDT:
  - *Añadir*: mismos X y la Y desplazada con la escala, con `Solera8b`;
  - *Proyectar*: X, Y y Z de `t02`.
- **RNF-3:** ningún fichero de tcpMDT en el repo. AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- Matriz no dibujada por IM-Terra, o dibujada con una versión anterior sin vínculo: aviso.
- Un `.TRA` añadido sin perfiles en los PK de la matriz: aviso y nada dibujado.
- Corte con un solo punto, sin eje designado o que vuelve atrás: no se convierte, con aviso.
- Punto designado fuera de un perfil: se ignora con aviso.

## Fuera de alcance
- *Dibujar Perfiles Esviados* desde el segmento (D-9) y *Eliminar Refuerzo* (D-10).
- *Actualizar automáticamente* de *Propiedades* (D-12).
- Leer los cortes dibujados por tcpMDT (datos `MDT`), que se descartó con D-11.

## Decisiones (11/12/2026)
- **D-9:** *Dibujar Perfiles Esviados* «en parte» → `ITTRADIBUJAR`.
- **D-10:** *Eliminar Refuerzo del Segmento* «no aplica».
- **D-11:** cortes con datos propios; `.TRA` con el formato de tcpMDT.

## Decisiones aprobadas con la spec (11/12/2026)
- **D-12:** *Propiedades* solo informa. tcpMDT tiene la casilla atenuada, y IM-Terra actualiza la matriz con `ITTRADIBUJAR`.
- **D-13, nombres:** `ITTRAANADIR`, `ITTRAPROPIEDADES`, `ITTRAPLANTAPUN`, `ITTRACORTES` e `ITTRACONVCORTES`.
- **D-14:** en *Proyectar Puntos en Planta*, los PK y desplazamientos salen del eje designado (como tcpMDT) y la cota, del punto designado en el perfil, con el marco de la matriz.

## Dudas abiertas (se resuelven en el plan)
- **P-1:** el signo del desplazamiento cuando el corte se dibuja de derecha a izquierda. tcpMDT pide izquierda → derecha y no se probó al revés. Propuesta: tomar el sentido del corte tal como está dibujado y avisar si el eje queda a la derecha del último punto.
- **P-2:** qué devuelve *Añadir* con un `.TRA` que tiene PK que no están en la matriz. Propuesta: se ignoran y se avisa.

## Criterios de finalización
1. *Convertir Cortes* da `t03_convertir_cortes.TRA` byte a byte desde los cortes de los PK 60 y 80.
2. *Propiedades* de `Solera8.TRA` da 0; 25; 7; 1233,023; 1234,342; 1233,682.
3. *Añadir* y *Proyectar* reproducen los DXF de tcpMDT en la sonda.
4. Sonda `ITPRUEBA063B` en verde en BricsCAD V25 y pasada en pantalla.
5. Menú, cinta y ayuda al día; `CoreTests` sin fallos nuevos.
