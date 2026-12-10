# Plan 063b — Transversales ▸ lo que falta del menú

**Spec:** `spec_063b.md` (aprobada el 11/12/2026, «Sí, apruebo»; D-9 a D-14) · **Estado:** aprobado (11/12/2026, «Sí, apruebo»; P-1 a P-4 como se proponen); hecho (11/12/2026, `VALIDACION_063b.md`) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`CrossLink` (034b):** el vínculo de cada matriz dibujada, guardado en un `Xrecord`.
  - Título, `.TRA`, `.EJE`, origen, celdas y escala.
  - Por perfil: número, PK, X e Y del eje en el dibujo, cota del eje y anchura.
  - Con él se pasa de (desplazamiento, cota) a (x, y) del dibujo y al revés: x = AxisX + d; y = AxisY + (z − AxisZ)·Scale.
- **`CrossDrawCommands`:** `PickProfileLink` (designar el eje o el título de una matriz), `AxisOf(link)` (eje en planta) y `ITTRAPROYPUN` (proyectar puntos de planta a los perfiles, la operación inversa a la que falta).
- **`TraFile`/`TraDocument`:** lectura y escritura del `.TRA`, con la cabecera de eje y superficie.
- **`AxisQuery.PointAt`:** punto y azimut del eje en un PK.
- **`PointService`:** puntos de IM-Terra (número, X, Y, Z).
- **Ventana de listados (009).**

## Núcleo (`IMTerra.Core/Cross/`, ficheros nuevos)
- **`CrossCuts.cs` (RF-1, RF-2):**
  - `CrossCut { Pk; AxisIndex; List<XYZ> Vertices; List<string> Names }`;
  - `ToSection(cut, out warning)`: desplazamiento = distancia en planta al vértice del eje, acumulada a lo largo del corte, con signo (negativo antes del eje). Rechaza cortes con menos de dos vértices, sin eje válido o que vuelven atrás (P-1).
  - `ToTraText(sections)`: `%10.3f %8.3f %8.3f` + código (`P<n>`, y `EJE,` en el del eje), CRLF, sin cabecera, ordenado por PK.
- **`CrossProperties.cs` (RF-3):** de un `TraDocument`: PK inicial y final, número de cortes, cotas mínima, máxima y media de todos los vértices, y eje y superficie de la cabecera.
- **`CrossProjectPlan.cs` (RF-6, D-14):**
  - `FromProfile(DrawnProfile p, double x, double y)` → (desplazamiento, cota);
  - `ToPlan(axis, pk, offset)` → (X, Y), con el desplazamiento positivo a la derecha, como `AxisQuery`;
  - filas del «Listado de Puntos» (P.K., RET, X, Y, Z).
- **`CrossAddPlan.cs` (RF-4):** dado el vínculo y un `TraDocument`, una polilínea por perfil de la matriz cuyo PK esté en el fichero (tolerancia 0,001), con los vértices pasados al dibujo. Los PK del fichero que no están en la matriz van a un aviso (P-2).

## CAD (`src/IMTerra`)
- **`Commands/CrossToolsCommands.cs` (nuevo):**
  - `ITTRAANADIR`: `PickProfileLink` → `.TRA` → cuadro (capa `PERTRAN-TRANS`, color 3, tipo de línea CONTINUOUS, con vista previa) → polilíneas. Se añaden sus manejadores al perfil en el vínculo, para que *Borrar Perfiles* las quite con la matriz.
  - `ITTRAPROPIEDADES`: `PickProfileLink` → cuadro de solo lectura «Propiedades» con el título, el `.TRA`, el eje y la superficie, los perfiles dibujados y los datos de `CrossProperties` del `.TRA`. Si el fichero ya no existe, lo dice y muestra lo del vínculo.
  - `ITTRAPLANTAPUN`:
    1. eje (dibujado o `.EJE`, como `ITTRAPROYPUN`; por defecto, el del vínculo);
    2. cuadro (bloque de la biblioteca de puntos o un círculo, capas `TRANSVER_PTPROY_ALZADO`/`_PLANTA` y altura);
    3. bucle: designar el eje de un perfil → puntos sobre él (Intro) → otro perfil (Intro termina);
    4. círculos en alzado, bloque o círculo en planta en (X, Y, Z) y el «Listado de Puntos» en la ventana de listados.
  - `ITTRACORTES`:
    1. PK inicial e intervalo;
    2. por corte: puntos de IM-Terra designados de izquierda a derecha (Intro), posición del eje (el punto más cercano a lo designado) y PK del siguiente (propuesto);
    3. hasta Escape o Intro sin puntos;
    4. cada corte, una polilínea 3D en `PERTRAN-TRANS` con datos `INGEMISUR_TCP` («CORTE»: PK, índice del eje y números de los puntos).
  - `ITTRACONVCORTES`: designar cortes → `CrossCuts` → selector «Guardar» `.TRA` → mensaje con los generados y los rechazados.
- **Ajustes** `CrossAdd`, `CrossPlanPoints` y `CrossCuts` en los de transversales (`config.xml`), con vista previa del perfil de muestra.
- **Menú y cinta:**
  - `MdtMenuData`: las cinco entradas nuevas; *Dibujar Perfiles Esviados* → `~ITTRADIBUJAR`; *Eliminar Refuerzo del Segmento* → `!` con el motivo (D-10);
  - cinco botones en el panel «Transversales» de `CommandTable`;
  - `Plugin.cs`, README y `MenuTests` (en el menú, hechas +5, en parte +1, no aplica +1 y pendientes −7).
- **Sonda `Cad/CrossToolsProbe.cs` (`ITPRUEBA063B`):**
  - dibuja `Solera8.TRA` con `ITTRADIBUJAR`, le añade `Solera8b.TRA` y compara con `t01`;
  - comprueba las propiedades;
  - proyecta a planta dos puntos del perfil del PK 5 con el `.EJE` y compara X, Y y Z con `t02`;
  - dibuja los cortes de los PK 60 y 80 con los puntos de `puntos_cortes.txt` (como puntos de IM-Terra) y compara el `.TRA` con `t03`;
  - comprueba cuadros, vistas previas, menú y cinta.

## Pruebas (`tests/CoreTests/Transversales063bTests.cs`, primero)
- `TestCutsToTra063b`: con los vértices de los cortes de `t03_cortes.dxf` (PK 60 y 80, eje en el índice 2) y los números de punto, el texto es igual byte a byte a `t03_convertir_cortes.TRA`.
- `TestCutsReject063b`: el corte del PK 40 de `t03` (empieza en el eje y vuelve atrás) se rechaza con aviso, como tcpMDT, que no lo convirtió.
- `TestCrossProperties063b`: `Solera8.TRA` da 0; 25; 7; 1233,023; 1234,342; 1233,682, y el eje y la superficie de la cabecera.
- `TestCrossAdd063b`: con el vínculo de una matriz de prueba y `Solera8b.TRA`, polilíneas con los mismos X que las del terreno y la Y −0,5·escala. El PK que no está en la matriz va al aviso.
- `TestCrossPlanPoints063b`: con el eje de Solera y el perfil del PK 5, las dos filas de `t02_proyectar_planta.txt` (RET, X e Y a 0,001; Z exacta).

## Riesgos
- **La matriz de tcpMDT no se puede designar:** solo se trabaja sobre matrices de IM-Terra con vínculo, como en `ITTRAPROYPUN`.
- **Designación de puntos en *Dibujar Cortes*:** se aceptan los puntos de IM-Terra y los POINT. Como en el Paso 0 un clic puede no registrarse, se muestra el número de cada punto añadido y se avisa si un punto se repite.

## Decisiones del plan (se proponen)
- **P-1:** el sentido del corte es el del dibujo y el desplazamiento se acumula a lo largo del corte. Si se dibuja de derecha a izquierda, el aviso lo dice y el corte se convierte igual, invertido. *Alternativa:* rechazarlo.
- **P-2:** en *Añadir*, los PK que no están en la matriz se ignoran y se avisa.
- **P-3:** los cortes guardan también los números de los puntos, para escribir los códigos `P<n>` sin buscar los puntos otra vez.
- **P-4:** *Añadir* registra sus polilíneas en el vínculo de la matriz, para que *Borrar Perfiles* y *Buscar Perfiles* las traten con ella. tcpMDT no tiene vínculo.
