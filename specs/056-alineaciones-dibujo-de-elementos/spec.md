# Spec interna 056 — Alineaciones ▸ Dibujo de elementos (rectas, curvas y clotoides)

**Estado:** Hecha con reservas (05/12/2026; ver `VALIDACION_056.md`) · aprobada el 05/12/2026 («Sí, apruebo»: D-1 a D-7 como se proponían) · **Fase:** E2 · **Depende de:** 006a-006d (`IMTerra.Core/Axis`: `AxisElement`, `ClothoidMath`, `AxisClothoid`, alineaciones), 020 (`.EJE`), 045 (menú) · **Estimación:** L (4-5 días)

## Contexto y objetivo
Primera de las tres specs que completan el menú *Alineaciones* de MDT25:
- **056 Dibujo de elementos** (esta).
- 057 Edición y agrupación.
- 058 Librería y editor tabular.

Cubre las 15 entradas de dibujo que hoy están «en parte» con `ITALINCALCULAR`/`ITEJE`:
- *Rectas*: *Recta Aislada…* y *Recta entre curvas*.
- *Curvas*: *Curva Aislada…*, *Curva por origen y centro*, *Curva por tres puntos* y *Curva tangente a dos rectas o curvas*.
- *Clotoides* (8):
  - *Clotoide Aislada…*;
  - *Clotoide-Curva-Clotoide entre rectas* y *Clotoide-Clotoide entre rectas*;
  - *Clotoide-Recta-Clotoide entre curvas*, *Clotoide-Clotoide entre curvas* y *Clotoide entre dos curvas*;
  - *Tangente a Recta y Curva* y *Tangente a Recta y Punto Final*.
- La paleta *Dibujar Alineaciones…*.

El resultado son **elementos de trazado sueltos o encadenados** en el dibujo, con sus datos guardados, listos para que la 057 los edite, los agrupe y los convierta en eje.

## Lo observado y lo que se sabe
Las fuentes:
- [APP] es `Funciones_probadas.md` **§72**, con los volcados en `_pruebas\alineaciones_056\volcado.txt` y el dibujo `paso0_056.dwg`, y §15.4 para la paleta.
- [REF] es `03_Modulos\Alineaciones.md` §3.0, §3, §5, §6 y §10, y `02_Dialogos\dialogos_Alin.md`.
- [CÓDIGO] es el repo.

Lo que se sabe:
- **[APP] Entidades:**
  - Recta: `LINE`, color 3.
  - Curva: `ARC`, color 2.
  - Clotoide: `POLYLINE` 2D, color 1, con un vértice cada metro más el final.
  - Todas en la capa `EJE-ALINEACIONES`, que se crea con color 7. Los colores coinciden con la configuración: verde, amarillo y rojo.
- **[APP] Datos por elemento** (XDATA `MDT`):
  - Tipo: 8772 recta, 8771 curva, 8769 clotoide.
  - Curva: sentido ±1, con −1 = horario.
  - Clotoide: Re, Rs, A, azimut inicial y azimut de la cuerda.
  - **PK** del inicio y **manejadores del anterior y del siguiente** de la agrupación.
  - Si está agrupado, los bloques de las tres alineaciones tipadas vecinas (fija 10, móvil 20, ninguna 0).
- **[APP] Elementos aislados:** sin agrupación y con PK 0.
- **[APP] Procedimientos «entre»:**
  - recortan (o prolongan e invierten) los elementos de referencia en los puntos de tangencia;
  - los encadenan con el nuevo, con PK desde 0;
  - si no hay solución, no dibujan nada.
- **[APP] Curva tangente a dos rectas:** el radio puede salir de *Radio*, *Longitud* (desarrollo), *Cuerda*, *Tangente*, *Flecha* o *Punto de paso*.
  - La **Flecha es la sagita** R(1 − cos θ/2) [APP], no la distancia vértice-arco que dice [REF p.150].
  - Con dos curvas, cuadro de 4 soluciones y *Automático*.
- **[APP] Oráculos numéricos** (§72):
  - Curva tangente con R 50 / L 50 / C 40 / T 25 / F 5 / punto de paso (420095, 4170010): radios 50, 63,662, 52,263, 60,355, 65,685 y 135,327.
  - C-C-C con R 50 y A 40/40: L 32.
  - C-C entre rectas que forman 50 gon con R 50: A 44,311.
  - C-R-C entre curvas de R 30 y R 40 con A 25/30.
  - Clotoide entre R 100 y R 50 interiores: A 70,137.
  - Tangente a recta y curva con retranqueo 1 y R 50: A 41,661.
  - Tangente a recta y punto (420160, Y+20) desde (420100, Y): Rs −33,898 y A 47,293.
  - *Detalles* de la curva y de la clotoide aisladas (Te, Ts, O, V, B, TeV, VB, C, BM, Ac, Av, Atc; X, Y, X0, Y0, TC, TL, Tau, incR).
- **[APP] Cuadros:**
  - *Recta*: X, Y, Azimut, Longitud.
  - *Curva Circular*: X, Y, Azimut, Radio, Longitud, Arco y Az. Salida. Radio, Longitud y Arco se recalculan entre sí.
  - *Clotoide*: X, Y, Azimut, Radio Entrada, Radio Salida, Parámetro, Longitud y Azimut Salida. **No tiene** *Parámetros de Instrucción*.
  - Los tres llevan *Aplicar*, *Detalles…* e *Invertir*.
  - *Invertir* en la clotoide: origen = final, azimut + 200 y radios con el signo cambiado.
- **[REF]** Convenciones del módulo:
  - radio + = a derechas (horario) y 0 = infinito;
  - azimut en gon desde el norte, en sentido horario;
  - A² = R·L;
  - tolerancias de encaje: 0,0001 (angular) y 0,001 m (distancias).
  - Mensajes de error de `alin.msg`, por ejemplo «Las curvas deben ser distintas», «No hay soluciones», «Imposible calcular la curva: rectas paralelas», «Un circulo debe ser interior al otro» o «El punto no puede proyectarse sobre la recta».
- **[CÓDIGO] Núcleo `Axis`:**
  - `AxisElement` tiene recta, curva y **clotoide de radio 0 ↔ R** (entrada o salida), con `PointAt`, `EndAzimuth` y `Center`.
  - `ClothoidMath.Local` da las coordenadas locales de la clotoide.
  - `AxisClothoid.Insert` inserta C-C-C entre dos rectas de un eje.
  - **No hay clotoide entre dos radios finitos** (Re ≠ 0 y Rs ≠ 0).
  - Tampoco hay elementos sueltos en el dibujo: hoy todo es un eje (`ITEJE`) con sus datos en `INGEMISUR_TCP`.

## Usuarios
Proyectistas de trazado que encajan una carretera, un camino o una pista elemento a elemento:
- rectas por las que tiene que pasar;
- curvas entre ellas por radio, tangente o flecha;
- clotoides de transición.

Después lo agrupan y lo convierten en eje (057).

## Historias
- H1: Quiero dibujar **una recta, una curva o una clotoide sueltas** dando sus datos o designándolos, y ver sus magnitudes (*Detalles*).
- H2: Quiero **una curva tangente a dos rectas** dando el radio o lo que me fija el terreno (longitud, cuerda, tangente, flecha o un punto de paso), y que las rectas queden recortadas.
- H3: Quiero **enlazar dos rectas con clotoides** (C-C-C o clotoide de vértice) y **dos curvas** con rectas, clotoides o una curva.
- H4: Quiero **acabar una recta en un punto** con una clotoide, y **unir una recta y una curva** con una clotoide.
- H5: Quiero elegir cualquiera de estos procedimientos **desde una paleta**.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1 (elemento de trazado):** modelo de recta, curva y clotoide con:
  - origen, azimut inicial (gon) y longitud;
  - radio con signo (+ horario) en la curva;
  - Re, Rs (0 = infinito, mismo signo) y A en la clotoide, incluida la **clotoide entre dos radios finitos**;
  - punto, azimut y radio a una distancia; punto final, azimut final y centro;
  - **inversión**: origen = final, azimut + 200 gon y radios con el signo cambiado [APP §72] [REF §3.0].
- **RF-2 (detalles):**
  - Recta: I, F, Az, L.
  - Curva: Te, Ts, O, V, B, M, R, TeV, VB, D, C, C/2, BM, Ac, Av y Atc.
  - Clotoide: Ot (= Te), Ts, V, R, A, L, X, Y, X0, Y0, TC, TL, Tau e incR.
  - Todas con los valores de §72 a 0,001 m y 1e-6 gon.
  - Fuentes: [APP §72] [REF §3.0].
- **RF-3 (aislados):**
  - Recta por origen, azimut y longitud (≠ 0).
  - Curva por origen, azimut, radio (≠ 0) y uno de longitud, arco o azimut de salida. Si cambia el radio, se mantiene el arco; si cambia la longitud, se recalcula el arco, y al revés.
  - Clotoide por origen, azimut, Re, Rs y uno de A o L, con los límites de [REF §3]: radios no nulos a la vez, mismo signo, distintos; A ≠ 0; desarrollo ≤ 200 gon.
- **RF-4 (curvas por puntos):**
  - Por tres puntos («No se puede calcular curva (3 puntos)» si están alineados).
  - Por origen, centro y final aproximado: el final se proyecta en la circunferencia y el sentido sigue **D-6**.
- **RF-5 (curva tangente a dos rectas):**
  - Las rectas se toman como infinitas. La región se elige entre las cuatro por los puntos de designación.
  - El radio sale de Radio, Longitud, Cuerda, Tangente, **Flecha = sagita** (**D-7**) o Punto de paso.
  - Devuelve los puntos de tangencia y la curva.
  - Errores: rectas paralelas; curva demasiado corta; el punto pertenece a una recta.
  - Fuentes: [APP §72] [REF p.150].
- **RF-6 (curva tangente a recta-curva o a dos curvas):**
  - Solo con radio.
  - Hasta 4 soluciones (exterior-exterior, las dos en S, interior-interior), con la elegida por **D-4**.
  - Fuentes: [APP §72] [REF p.151].
- **RF-7 (recta entre curvas):** las 4 tangentes comunes posibles; se elige la de extremos más próximos a los puntos de designación [REF p.147]. Si las curvas son concéntricas o una está dentro de la otra: «No hay soluciones».
- **RF-8 (clotoides entre rectas):**
  - **C-C-C** con R y A1, A2 (o L1, L2): «Las rectas no se cortan» y «La longitud de las clotoides es demasiado larga».
  - **C-C de vértice** con R: dos clotoides simétricas de L = R·θ cada una (cada una gira θ/2), con θ la deflexión; corregido al aprobar el plan (05/12/2026), el oráculo A 44,311 lo confirma.
  - Fuentes: [APP §72] [REF p.152-153].
- **RF-9 (clotoides entre curvas):**
  - **C-R-C** con A1, A2 (o L): con las curvas del mismo signo o de signo contrario según los puntos de designación; «Los circulos no pueden cortarse».
  - **C-C**: dos clotoides de recta a curva sin recta entre ellas, con el punto de inflexión o de cambio entre ellas.
  - **Clotoide entre dos curvas**: una clotoide de R1 a R2, con la de menor radio dentro de la de mayor y del mismo sentido; «Un circulo debe ser interior al otro».
  - Fuentes: [APP §72] [REF p.153-155].
- **RF-10 (clotoides tangentes):**
  - **Recta y curva**: clotoide de recta a R. Si el punto de tangencia queda fuera de la recta o de la curva, se dice.
  - **Recta y punto final**: clotoide desde el extremo de la recta más próximo al punto de designación, con el azimut de la recta, que **termina exactamente** en el punto. Se calculan Rs y A; «El punto no puede proyectarse sobre la recta».
  - Fuentes: [APP §72] [REF p.156-157].
- **RF-11 (encaje de las referencias):** los procedimientos «entre» devuelven también:
  - cómo quedan los elementos de referencia: recortados en los puntos de tangencia; o prolongados, sin pasar de la circunferencia completa, cuando la solución cae fuera de un arco;
  - el **encadenamiento**: orden, sentido de recorrido de cada uno y PK acumulado desde 0;
  - todo con las tolerancias 0,0001 gon y 0,001 m (**D-5**).
- **RF-12 (discretización):** la clotoide se representa con un vértice cada **1 m** (configurable) más el final [APP §72] [REF §5].

### CAD (`src/IMTerra`)
- **RF-13 (representación, D-1):**
  - Recta `LINE`, curva `ARC` y clotoide polilínea, en la capa **`EJE-ALINEACIONES`** con colores **3, 2 y 1** (configurables).
  - Los datos del elemento van en `INGEMISUR_TCP`: tipo, sentido, Re, Rs, A, PK, anterior y siguiente.
  - **IM-Terra lee también los elementos dibujados por tcpMDT** (XDATA `MDT` 8772, 8771 y 8769) y los `LINE`/`ARC` sin datos como referencias.
- **RF-14 (órdenes, D-2):** una orden por procedimiento, con los mensajes de tcpMDT:
  - `ITALINRECTA`, `ITALINRECTACURVAS`;
  - `ITALINCURVA`, `ITALINCURVACENTRO`, `ITALINCURVATRESP`, `ITALINCURVATAN`;
  - `ITALINCLOT`, `ITALINCLCURCL`, `ITALINCLCL`, `ITALINCLRECCL`, `ITALINCLCLCURVAS`, `ITALINCLCURVAS`, `ITALINCLTANCURVA`, `ITALINCLTANPUNTO`.
- **RF-15 (cuadros de los aislados):**
  - Cuadros «Recta», «Curva circular» y «Clotoide» con los campos de [APP §72]: «<» para designar el origen, el azimut o la longitud; recálculo entre campos al confirmar cada uno.
  - *Aplicar* dibuja sin cerrar; *Detalles…* abre RF-2 con un dibujo explicativo; *Invertir* según RF-1.
  - Vista previa con cada parámetro (AGENTS.md).
- **RF-16 (paleta):** `ITALINDIBUJAR`, cuadro con los 14 procedimientos (lista e iconos), que lanza el elegido. Desde él se abre la **configuración** del módulo:
  - capa y colores;
  - intervalo de la clotoide;
  - tolerancias;
  - *Modificar elementos de referencia* (**D-5**).
- **RF-17 (selección):**
  - Rectas y curvas se designan con un clic, y el punto de designación decide la solución.
  - Se admiten `LINE`, `ARC` y polilíneas de un tramo, recto o en arco.
  - Una designación no válida repite la pregunta («Seleccione una recta/curva»).
- **RF-18 (resultado en el dibujo):**
  - Se dibujan los elementos nuevos.
  - Se cambian las referencias según RF-11, si *Modificar elementos* está activo.
  - Se guarda el encadenamiento (anterior, siguiente y PK) en todos.
  - Se informa: «Curva R=… L=…», «Clotoide A=… L=…», etc.
  - **Un solo `U`** lo deshace todo.
  - Sin solución, el mensaje de error y nada dibujado.
- **RF-19 (menú y ayuda):**
  - Las 15 entradas de *Alineaciones* del menú pasan a su orden.
  - Botones en un panel de la cinta (glifos Font-GIS comprobados).
  - `ITAYUDA` y README.
  - Ajustes recordados en una sección opcional de `AppSettings`.

## Requisitos no funcionales
- **RNF-1:** toda la geometría está en el núcleo, probada en `CoreTests` con los oráculos de §72. La configuración gana una sección opcional y los datos `INGEMISUR_TCP` del eje no cambian.
- **RNF-2:** una construcción se resuelve en ≤ 50 ms; una clotoide de 2 km se dibuja en ≤ 1 s.
- **RNF-3:** se compila para AutoCAD y BricsCAD con las fuentes compartidas, sin código propio de plataforma salvo que haga falta (iría en `Platform/`).

## Casos límite
- Dos rectas paralelas o colineales; curvas concéntricas, secantes o tangentes entre sí: mensaje de tcpMDT y nada dibujado.
- Radio, A o longitud negativos o cero: se rechazan en el cuadro, con el mensaje correspondiente.
- La solución exige más de la circunferencia completa o recortar una referencia a longitud ≤ 0: no hay solución.
- Referencias que ya están en una cadena: el encadenamiento se une a la cadena existente por el extremo correspondiente; si el extremo ya está unido a otro elemento, se avisa y no se modifica (**D-3**).
- Un `ARC` designado que tcpMDT dibujó con sentido +1/−1: se respeta su sentido [APP §72].

## Fuera de alcance
- Editar, borrar, partir, unir, copiar, desplazar, girar, sustituir, adaptar a rectas, conectar, agrupar, desagrupar y **convertir a eje** (spec 057).
- Librería y editor tabular de *Calcular Alineaciones* (spec 058).
- Escribir el XDATA `MDT` de tcpMDT y los **bloques de alineaciones tipadas** (fija/móvil) en los elementos: se pasan a la 057, donde *Convertir a Eje* crea las alineaciones.
- *Encaje estricto* (no está en el cuadro de configuración de tcpMDT) y *Parámetros de Instrucción* (no están en el cuadro de la clotoide).
- AutoCAD sin probar en vivo (como las anteriores).

## Decisiones (aprobadas el 05/12/2026)
- **D-1 (representación):**
  - **Mismas entidades, capa y colores que tcpMDT**: `LINE` 3, `ARC` 2 y polilínea 1 en `EJE-ALINEACIONES`.
  - La clotoide como **polilínea ligera** (`LWPOLYLINE`) en vez de la `POLYLINE` 2D clásica: se ve igual y es la que usa IM-Terra.
  - Datos propios en `INGEMISUR_TCP`, y lectura del XDATA `MDT` de tcpMDT.
  - *Alternativa descartada:* escribir el XDATA `MDT`. Tiene campos sin descifrar (`n`, tres reales) y podría confundir a tcpMDT.
- **D-2 (órdenes):** **una orden por procedimiento** más la paleta, como el menú de tcpMDT.
  - *Alternativa descartada:* pocas órdenes con opciones, que harían más difícil reconocer el menú.
- **D-3 (encadenamiento):** **sí**. Los procedimientos «entre» encadenan como tcpMDT (anterior, siguiente y PK), porque es lo que la 057 necesita para agrupar y convertir en eje.
  - Solo se une por extremos libres.
  - Los aislados quedan sueltos.
- **D-4 (soluciones múltiples):** la elige el **punto de designación**: la solución cuyos puntos de tangencia quedan más cerca de los picks, con el sentido de recorrido de las referencias como desempate.
  - En *Curva entre dos curvas*, además, el cuadro de **4 soluciones** con *Automático*, como tcpMDT.
  - No se copia el resultado de tcpMDT en *Clotoide-Clotoide entre curvas* que no seguía a los picks: diferencia declarada.
- **D-5 (modificar referencias):** **sí por defecto**, como *Modificar Elementos* de tcpMDT (activado por defecto [REF PER p.30]), con una casilla en la configuración para dejarlas como están.
- **D-6 (curva por origen y centro):** el arco se recorre **desde el origen hasta el final proyectado por el camino más corto**.
  - Si el final está justo enfrente, va en sentido horario, que es lo que se vio en §72 con la media circunferencia.
  - En tcpMDT el sentido guardado (+1) parece ir del final al origen (`POR VERIFICAR`); IM-Terra sigue la lógica de la pregunta.
- **D-7 (flecha):** **la flecha es la sagita**, como hace tcpMDT [APP §72], aunque el manual diga otra cosa. El cuadro lo aclara.

## Criterios de finalización
1. Las pruebas del núcleo reproducen los oráculos numéricos de §72:
   - radios de la curva tangente con los 6 parámetros;
   - A y L de C-C-C, C-C, C-R-C, clotoide entre curvas, tangente a recta y curva y tangente a recta y punto;
   - *Detalles* de la curva y de la clotoide;
   - *Invertir*.

   Tolerancias: 0,001 m en coordenadas, longitudes y radios, y 1e-5 gon en azimuts. Se exceptúa *Clotoide-Clotoide entre curvas* (D-4).
2. Las 15 órdenes funcionan en BricsCAD V25 (sonda `ITPRUEBA056` y pasada en pantalla):
   - entidades, capa y colores como tcpMDT;
   - referencias recortadas;
   - encadenamiento guardado;
   - un solo `U`.
3. Se leen como referencias los elementos dibujados por tcpMDT en `paso0_056.dwg`.
4. Menú *Alineaciones*: las 15 entradas cubiertas. `CoreTests` sin fallos nuevos.

## Clarificación (revisión propia, 05/12/2026)
- **Sentidos:** tcpMDT da sentido a las referencias («invierte» arcos al encadenar). Hay que fijar en el plan cómo se decide el sentido de una recta o curva designada que no tiene datos: el de su dibujo (`LINE` de 10 a 11; `ARC` antihorario) o el que pide la solución. Se propone el que pide la solución, como tcpMDT.
- **Clotoide entre dos radios finitos:** es geometría nueva en el núcleo, porque `AxisElement` solo tiene la de radio 0 ↔ R. Afecta a RF-1, RF-9 y a la lectura de ejes de tcpMDT con este tipo de clotoide (hoy no se leen bien). Hay que decidir en el plan si se amplía `AxisElement` o va aparte.
- **C-C entre curvas:** el caso observado es de curvas del mismo sentido y la solución de tcpMDT no siguió a los picks. Falta un oráculo con curvas de sentido contrario (S): se valida con la geometría (tangencia a 0,001 m) y no con tcpMDT.
- **Curva entre recta y curva:** no se observó (Fuera de alcance del oráculo); se valida por tangencia.
- **Colores:** en tcpMDT se ponen en la entidad (no «por capa»). IM-Terra hace lo mismo y permite «por capa» en la configuración.

## Dudas abiertas
Resueltas al aprobar (05/12/2026): una orden por procedimiento (D-2), la clotoide como polilínea ligera (D-1) y la curva por origen y centro por el camino más corto desde el origen (D-6).
