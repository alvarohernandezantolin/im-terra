# Spec 062 — Ejes ▸ Utilidades: Distancias, Intersecciones y Convertir a Polilínea

**Estado:** hecha con reservas (10/12/2026; aprobada el 08/12/2026) · **Rama:** `desarrollo_samuel` · **Depende de:** 060 (eje en planta: `PlanAxis`, `AxisQuery`, `AxisService`), 061 (`AxisDimensionService.Clear`), 009 (`ListingForm`), 045 (menú) · **Estimación:** 3-5 días

## Contexto y objetivo
La ficha 062 reunía seis entradas de *Ejes ▸ Utilidades* de naturaleza muy distinta. Tras el Paso 0 (`Funciones_probadas.md` §78) esta spec cubre **tres** que se calculan solo con la geometría del eje y se pueden comprobar con oráculos numéricos: ***Distancias entre Ejes***, ***Intersecciones entre Ejes…*** y ***Convertir Eje a Polilínea***. El resto se reparte (D-1).

## Usuarios
Proyectistas de viales y minería que comparan dos ejes (distancias entre PK equivalentes, cruces con su PK en cada eje) o que necesitan devolver un eje a polilínea para usarlo en otras herramientas.

## Lo observado (§78)
- ***Distancias entre Ejes*:** dos ejes y un cuadro con PK inicial/final, desplazamiento e intervalo del principal y desplazamiento del secundario; «Distancia perpendicular al eje» **Principal** o **Secundario**. El listado (PK, RET, Dist., Coord.X, Coord.Y, Azimut en gonios) tiene **dos filas por PK con solución**; la distancia lleva signo (positiva a la derecha del principal). «Los ejes deben ser diferentes» con el mismo eje.
- ***Intersecciones entre Ejes…*:** no designa ejes del dibujo: abre «Conjunto de Ejes» y pide ficheros `.EJE`/`.SEG`; lista cruces (Eje 1, P.K. 1, Cota, X, Y, Dif. Z, Eje, P.K., Cota; «-» sin rasante) y *Dibujar* / *Dibujar Todo* crean `MTEXT` (un cruce = dos líneas «Eje(PK, cota)», y los extremos de cada eje).
- ***Convertir Eje a Polilínea*:** «Intervalo de discretización de clotoides <1.0000>»; borra el eje y su acotación y dibuja una `POLYLINE` 2D con arcos (bulge) y las clotoides en cuerdas de ≈ el intervalo, en la capa 0.
- **Sin observar:** PK inicial/final distintos y PK inválidos; con rasante (cotas, *Dif. Z*); *Localizar*; *Imprimir*; «No hay intersecciones»; cruces con curvas y clotoides (los ejes de prueba eran rectas); intervalo 0 o negativo.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, distancias (`AxisDistances`):** dados dos ejes, PK inicial/final e intervalo del principal, desplazamientos de ambos y el modo (Principal / Secundario), devuelve la lista de **pares de filas** de §78.1.
  - Para cada PK = inicio + k·intervalo (y no más allá del final) se toma el punto del principal desplazado (positivo a la derecha). *Principal:* se busca el punto del secundario desplazado en la **normal** (ambos sentidos; el más próximo); *Secundario:* el **pie de la perpendicular** del punto sobre el secundario desplazado. Si no existe, no hay fila.
  - Fila 1: PK, desplazamiento, (vacío), X, Y, acimut; fila 2: PK del secundario, su desplazamiento, **distancia con signo**, X, Y, acimut. Acimut en gonios; en *Principal* la fila 1 lleva el acimut − 100 g (normal izquierda); en un quiebre, la media de los acimutes.
- **RF-2, intersecciones (`AxisIntersections`):** dados varios ejes, los cruces de cada par (en el orden de la lista) con PK en cada eje y coordenadas; elementos rectas, arcos y clotoides (D-3). Las cotas son «-» sin rasante.
- **RF-3, texto de intersecciones:** para *Dibujar Todo*, los `MTEXT` (posición, contenido «Eje(PK, -)\PEje(PK, -)» con tres decimales) de cada cruce y de cada extremo, con el orden y las coordenadas de §78.2.
- **RF-4, eje a polilínea (`AxisToPolyline`):** dado el eje y el intervalo, la lista de vértices con bulge: rectas sin discretizar, arcos como un tramo con bulge, **clotoides en vértices cada intervalo de longitud de arco desde su comienzo y un último en el final** (§78.3).

### CAD (`src/IMTerra`)
- **RF-5, órdenes** con los textos de tcpMDT: `ITEJEDISTANCIAS`, `ITEJEINTERSEC` e `ITEJEAPOLI`.
  - *Distancias:* «Eje Principal / Seleccione eje:» y «Eje Secundario / Seleccione eje:» → cuadro «Distancias entre Ejes» (campos de §78.1; recuerda lo último) → ventana de listado (`ListingForm`, D-2); «Los ejes deben ser diferentes».
  - *Intersecciones:* cuadro «Conjunto de Ejes» (lista Eje/Rasante; *Añadir del dibujo…*, *Añadir ficheros…*, *Borrar Eje…*; *Cambiar/Borrar Rasante* desactivados, D-4) → ventana de resultados con *Dibujar*, *Dibujar Todo*, *Localizar* e *Imprimir* (copiar/CSV) y el cuadro «Dibujo de Interseccion de Ejes» (Escala, Alt. Texto, Capa, Borrar anteriores, Incluir extremos).
  - *Eje a polilínea:* «Seleccione eje:» y «Intervalo de discretización de clotoides <1.0000>:» → borra el eje y su acotación y crea la polilínea (capa 0, sin datos extendidos).
- **RF-6, menú, cinta y ayuda:** las tres entradas del menú *Ejes ▸ Utilidades* con su orden (la de *Convertir Eje a Polilínea* deja de apuntar a `~ITSEGAPOLILINEA`); panel «Utilidades de ejes» en la cinta; `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** el núcleo se prueba en `CoreTests` con los volcados de §78: coordenadas a 3 mm, PK a 1 mm, acimutes a 1e-4 g, texto idéntico.
- **RNF-2:** AutoCAD y BricsCAD con las fuentes compartidas (sin `Platform/`); el listado usa `ListingForm` (WinForms), no el visor externo de tcpMDT.

## Casos límite
- Ejes sin cruce / sin ningún PK con solución: «No hay intersecciones» / listado vacío con aviso.
- Eje designado que no es un eje: sin acción (como en 060/061).
- Intervalo 0 o negativo en *Distancias*, o 0 en el de clotoides: aviso y vuelve a pedirlo (D-6); PK inicial ≥ final.
- Rectas coincidentes (cruces degenerados): se devuelve el **vértice** de contacto (como tcpMDT en §78.1, rayo sobre un tramo recto).
- Eje con acotación: *Convertir a Polilínea* la borra (`AxisDimensionService.Clear`).

## Fuera de alcance (con su destino)
- **062b, *Comprobar Normativa*:** spec propia (el oráculo de 16 filas está en `_pruebas\ejes_062\normativa_eje1_planta.txt`).
- ***Listado de Visibilidad*:** necesita rasante y superficie (MDT): se hará con las specs de longitudinales.
- ***Convertir Ejes…*** (formatos de otros programas) y ***Revisar Eje…*** (aplicación externa, no observable): aplazadas; el menú los sigue marcando como pendientes.
- Las **cotas** de las intersecciones y *Cambiar Rasante* (rasantes); la opción *Fichero* de *Distancias* y los `.SEG`.

## Decisiones propuestas (a confirmar)
- **D-1, reparto:** 062 = estas tres entradas; 062b = *Comprobar Normativa*; *Visibilidad*, *Convertir Ejes* y *Revisar Eje* aplazadas con su motivo.
- **D-2, listados:** en `ListingForm` (rejilla con Copiar, CSV y tabla en el dibujo) en lugar del visor externo de tcpMDT; mismas columnas y cifras. **Diferencia declarada.**
- **D-3, cruces:** se calculan sobre la geometría exacta por elementos (recta, arco, clotoide); la precisión de tcpMDT en curvas no se ha observado (solo rectas): se declara en la validación.
- **D-4, conjunto de ejes:** además de ficheros `.EJE`/`.SEG` (como tcpMDT), admite **ejes del dibujo**; las rasantes no existen aún: columna «-» y botones de rasante desactivados. **Diferencia declarada.**
- **D-5, dibujo de intersecciones:** los `MTEXT` van a la **capa elegida en el cuadro** (por defecto `EJE-ACOTACION`); tcpMDT los dejó en la capa actual aunque el cuadro mostraba otra. Altura = Alt. Texto × escala/1000 (con la escala 1000 observada, 1,5; las demás escalas son una hipótesis). **Diferencia declarada.**
- **D-6, intervalos no válidos:** 0 o negativo → aviso «Intervalo no válido» (tcpMDT no se observó con ese valor).
- **D-7, polilínea resultante:** `Polyline` con bulges en la capa 0 y sin datos extendidos, como tcpMDT.
- **D-8, ajustes:** los valores del cuadro de *Distancias* y del dibujo de intersecciones se recuerdan en `config.xml` (último valor), como en la 061. **Cambio de configuración declarado.**

## Criterios de finalización
1. **Pruebas del núcleo** con los volcados de §78 (`_pruebas\ejes_062\`):
   - `dist_principal_i50.txt`, `dist_secundario_i25.txt`, `dist_B_principal_i25.txt`, `dist_desp10_m5_i25.txt` (ejes A y B construidos desde sus vértices);
   - `inter_listado.txt` (2 cruces con `Eje1.EJE`, `Cruce1.EJE`, `Cruce2.EJE`) y sus 8 `MTEXT`;
   - `eje2poli_i5_vertices.txt` (49 vértices de `Eje1.EJE` con intervalo 5).
2. **Las órdenes en BricsCAD V25:** sonda `ITPRUEBA062` y pasada en pantalla de las tres, con captura de los cuadros.
3. **Menú:** las tres entradas cubiertas; `CoreTests` sin fallos nuevos.

## Dudas abiertas
- Regla de tcpMDT con **intervalo 0** (¿solo PK inicial y final?) y PK inválidos.
- Si las filas se ordenan por PK del principal siempre (observado así) y cómo trata varios cruces para un mismo PK.
- Capa y escala de los `MTEXT` de intersecciones con otros valores del cuadro (D-5).
- Precisión de tcpMDT en cruces con curvas y clotoides.
