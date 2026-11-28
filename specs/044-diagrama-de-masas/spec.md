# Spec interna 044 — Diagrama de masas (`ITMASAS`): cálculo, dibujo, vertederos, acopios y movimientos de tierras

**Estado:** Hecha con reservas (29/11/2026; aprobada el 28/11/2026, D-1 a D-4 contestadas por Samuel) · **Fase:** E2 · **Depende de:** 036 (volúmenes por perfiles, `CrossVolumeCalc`), 039 (cubicación de segmento, `CubicationCalc`), 034 (`.TRA`), 006 (eje), 042 (`ListingTable`) · **Estimación:** L (12-15 días)

## Contexto y objetivo
Tras calcular los volúmenes de una obra lineal por perfiles hay que **repartirlos a lo largo de la traza**: dónde sobra tierra (desmonte), dónde falta (terraplén), cuánto se puede compensar dentro de la obra, qué se lleva a **vertedero** o se toma de un **acopio** y cuánto cuesta el transporte. En tcpMDT es el submenú *Mediciones ▸ Diagrama de Masas* (seis comandos con ficheros `.DMS`, clics sobre bloques y cuadros de 5 a 8 campos). En IM-Terra los volúmenes por PK ya existen (`ITTRAVOLUMEN` de la 036 y `ITSEGVOLUMENES` de la 039) pero **no hay forma de ver ni gestionar la compensación**.
Esta spec crea **un comando, `ITMASAS`**, con un solo cuadro (calcular, dibujar y gestionar vertederos, acopios, costes y movimientos) y su vista previa, que parte de **dos `.TRA` + eje o de un segmento**, dibuja los dos diagramas de tcpMDT (**curva de volúmenes por tramo** y **diagrama de bloques rectangulares**), guarda el estado en un **`.DMS`** (intento de compatibilidad con el de tcpMDT, D-2) y calcula los **movimientos y su coste** con la regla observada. Sigue el principio 6 de la constitución (baja fricción, opciones recordadas).

## Lo observado y lo que se sabe
- **[APP §60] Los seis comandos existen y funcionan con la licencia** (MDT25 en BricsCAD V25), probados con `Ejemplo03` (`topograficoInicial.TRA`, `topograficoFinal.TRA`, `Eje1.EJE`).
- **[APP §60] Cálculo:** pide terreno natural (`.TRA`), terreno modificado (`.TRA`) y eje, y guarda el `.DMS` (11 231 B). El `.DMS` es **binario y poco documentado**: desde el desplazamiento 7104 hay **un registro de 5 dobles por perfil** `[PK, volumen neto del tramo, 3 columnas de reparto por tipo (Tierra, Tránsito, Roca)]`, con el neto **negativo en terraplén y positivo en desmonte**; la cabecera y los vertederos (+37 B por cada uno) parecen volcados de memoria.
- **[APP §60] Factores:** el diagrama de tcpMDT no usa los volúmenes de la 036 sino **desmonte × 1,1 y terraplén × 0,9** (razón exacta en todos los tramos; no están en ningún cuadro). Samuel eligió **1,0 y 1,0 por defecto** (D-3), editables, con los de tcpMDT como caso de prueba.
- **[APP §60] Dibujo** (cuadro: PK inicial 0 y final 421,096, intervalos de representación 20 y 500, escalas 1 000/1 000, separadores horizontales sí y verticales no, **Lineal / Acumulado**, altura de texto 10):
  - **«Lineal»:** volumen **por tramo, no acumulado**: dos polilíneas cerradas (`DMASAS_DES` desmonte, `DMASAS_TER` terraplén en negativo), con ejes `TDMASAS` (marcas de PK cada 20 m, marcas de volumen cada 500) y `VOLUMEN-DMASAS`; la abscisa de cada vértice es **el PK del perfil menos 5**.
  - **«Acumulado»:** **bloques rectangulares**, uno por tramo de signo constante: ancho = tramo de PK y alto = volumen ÷ ancho, sobre el eje (desmonte) o bajo él (terraplén), con el texto `D1-1174 m3`, `T1-4950 m3`, `T2-11640 m3`. Con Ejemplo03: **T1** PK 5-185 (4 950,8 m³), **D1** 185-320 (1 174,7), **T2** 320-421,096 (11 640,5).
- **[APP §60] Movimientos:** a un vertedero (V1 en Pk 100 y desplazamiento 30, 5 000 m³) con D1: **volumen transportado 1 174,656; en vertedero quedan 3 825,344; distancia 182,5 m; coste 154,35 €**. **Distancia = |PK del centro del bloque − PK del vertedero| + desplazamiento**; **coste = volumen × (distancia ÷ 1 000) × tarifa** con la tarifa de la tabla en el **escalón más bajo que no supera la distancia** (0,72 con 182,5 y con 1 167,5 m; la prueba con V2 en Pk 420 y desplazamiento 1 000 dio 1 167,5 m y 987,42 €). Los bloques se designan **con un clic exacto sobre su borde**.
- **[APP §60] Vertederos y acopios:** lista *Nombre, Pk, Distancia, Capacidad, Disponible* con *Nuevo, Editar, Borrar*; el alta pide *Nombre, Capacidad, Pk, Distancia* o *Designar* en el dibujo. **Tabla de costes** (`dmasas.dat`): 1 000 → 0,72; 2 000 → 0,75; 3 000 → 0,82; 4 000 → 0,91; 5 000 → 1,12; 10 000 → 1,92; 20 000 → 2,97; 50 000 → 3,96.
- **[REF Mediciones_volumenes.md, cap. 17 pp. 560-564]** *Compensar* (bloque de desmonte → bloque de terraplén), *Vertedero*, *Acopio* (acopio → terraplén), *Borrar*, *Borrar Todo*, *Localizar*, *Aplicar* (redibuja los bloques), *Imprimir*; mensajes «No existen terrenos de tipo Tierra para mover», «El vertedero no tiene espacio disponible», «La posición del vertedero/acopio no proyecta sobre el eje»; en los bloques el desmonte se desglosa por geología (Tierra amarillo, Tránsito magenta, Roca marrón).
- **[CÓDIGO]** `CrossVolumeCalc` (volúmenes por perfil de dos `.TRA`, 036), `CubicationCalc`/`VolumesTable` (segmento, 039), `ListingTable` (listados, CSV).
- **No observado en tcpMDT:** *Compensar* (cinco intentos sin movimiento ni aviso visible), *Acopio*, *Aplicar*, *Localizar*, *Imprimir*, la ruta por **Segmento** con geología y el listado de acopios.

## Usuarios
Proyectistas y jefes de obra de carreteras, caminos y movimientos de tierras lineales que deciden dónde llevar el excedente, de dónde traer el material y cuánto cuesta.

## Historias
- H1: Quiero ver el **diagrama de masas** de mi obra (curva por tramo y bloques de desmonte y terraplén) **a partir de dos `.TRA`** o de mi segmento.
- H2: Quiero **definir vertederos y acopios** (PK, desplazamiento, capacidad) y la **tabla de costes** una vez y que se recuerden.
- H3: Quiero **mover tierras** entre bloques (compensar), a un vertedero o desde un acopio y ver el **volumen, la distancia y el coste** de cada movimiento y los totales.
- H4: Quiero que el estado (volúmenes, vertederos, acopios, movimientos) se **guarde en un `.DMS`** que pueda reutilizar y, si es posible, abrir con tcpMDT.
- H5: Quiero el **listado** de movimientos y el diagrama **redibujado** al cambiarlos.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Masas/`, sin CAD)
- RF-1: **Tramos:** a partir de los volúmenes por perfil (dos `.TRA` con `CrossVolumeCalc`, o las filas de `CubicationCalc` de un segmento) obtiene la lista de tramos `[PK final, PK inicial, desmonte, terraplén, neto]` con los **factores de desmonte y de terraplén** (1,0 y 1,0 por defecto; **1,1 y 0,9 reproducen el diagrama de tcpMDT**) [APP §60].
- RF-2: **Bloques:** agrupa los tramos en **bloques de signo constante** (D1, T1, T2…): cada bloque acaba en el último perfil de su signo y el siguiente empieza ahí (los perfiles de volumen cero se unen al bloque que sigue); el volumen de un bloque es la suma de sus tramos y la altura volumen ÷ ancho [APP §60].
- RF-3: **Curva por tramos (diagrama «lineal»):** vértices (PK − intervalo del muestreo, volumen del tramo) como en tcpMDT, polilíneas de desmonte (positiva) y de terraplén (negativa) [APP §60].
- RF-4: **Vertederos y acopios:** modelo con nombre, PK, desplazamiento, capacidad y disponible; validación (PK dentro del eje, nombre único, capacidad > 0) [REF p. 563].
- RF-5: **Tabla de costes:** lista (distancia, coste) ordenada; tarifa = la del escalón más bajo que no supera la distancia (la primera si es menor) [APP §60].
- RF-6: **Movimientos:** *Vertedero* (desmonte → vertedero), *Acopio* (acopio → terraplén) y *Compensar* (desmonte → terraplén) con volumen = el menor entre lo que queda del origen y la capacidad o la necesidad del destino; **distancia** = |PK del centro del bloque − PK del destino| + desplazamiento (para Compensar, |centro del bloque de origen − centro del de destino|, **sin observar** en tcpMDT); **coste** = volumen × distancia ÷ 1 000 × tarifa; resumen «En Desmonte quedan, En Vertedero queda, Volumen transportado, Distancia, Coste» [APP §60; REF p. 561-562]. *Borrar* y *Borrar Todo* devuelven los volúmenes.
- RF-7: **Fichero `.DMS`:** lectura y escritura del estado (D-2: se intenta la compatibilidad con el de tcpMDT; sin ella, un `.DMS` propio de texto con la extensión `.DMS` y una cabecera inconfundible) [APP §60].
### CAD (`src/IMTerra`)
- RF-8: **`ITMASAS`:** un cuadro con vista previa: origen de los datos (dos `.TRA` + eje o segmento), factores, rango de PK, intervalos, escalas, altura de texto, **tipo de diagrama** (curva por tramos o bloques) y separadores; **vertederos, acopios y tabla de costes** como tablas editables; al aceptar escribe el `.DMS`, dibuja el diagrama en las capas de tcpMDT (`DMASAS_DES`, `DMASAS_TER`, `VOLUMEN-DMASAS`, `TDMASAS`, `DMASAS_TIERRA`, `DMASAS_TRANSITO`, `DMASAS_ROCA`) y da el resumen de volúmenes por la línea de comandos [APP §60].
- RF-9: **Movimientos sobre el dibujo (D-4):** los bloques son polilíneas etiquetadas (`D1`, `T1`…); con el botón del cuadro se designan **clic sobre el borde del bloque** (origen y destino) y el vertedero o acopio de una lista; cada movimiento se añade a la lista (Mov., Origen, Destino, Distancia, Volumen, Coste) con los totales, y **Aplicar** redibuja los bloques con lo que queda [REF p. 562].
- RF-10: Panel «Diagrama de masas» (1 botón), `ITAYUDA`, README, `MenuTests`, ajustes (`AppSettings.Masas`) y sonda `ITPRUEBAMASAS`.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; **sin dependencias nuevas**; el `.DMS` es el único formato nuevo (RF-7).
- RNF-2: Un segmento de 20 km con 4 000 perfiles se calcula y dibuja en ≤ 5 s.
- RNF-3: Los volúmenes del diagrama **coinciden con los de `ITTRAVOLUMEN` / `ITSEGVOLUMENES`** salvo por los factores (principio de coherencia entre listados).

## Casos límite
Dos `.TRA` sin PK comunes (aviso y sin diagrama); un solo perfil; todo desmonte o todo terraplén (un bloque); volúmenes cero (sin bloques: aviso); PK singulares entre perfiles regulares; vertedero sin capacidad («El vertedero no tiene espacio disponible»); vertedero o acopio fuera del eje; mover más volumen del que queda; borrar un movimiento intermedio; `.DMS` de otro eje o con otros PK; diagrama redibujado sobre otro ya dibujado (se borra por capa); unidades de los `.TRA` en otro sistema.

## Fuera de alcance
Geología por capas del segmento (*Tierra, Tránsito, Roca* se toman todo como Tierra, como con dos `.TRA` en tcpMDT; el desglose por capas queda en una ampliación 044b), la **curva de masas acumulada de Brückner** (tcpMDT no la dibuja), *Imprimir* (se usa el listado), costes con unidades de obra (032), optimización automática de movimientos y volumen por parcelas.

## Criterios de finalización
1. **Oráculo de volúmenes:** con `topograficoInicial.TRA`, `topograficoFinal.TRA` y `Eje1.EJE` y los factores 1,1/0,9, los volúmenes por tramo coinciden con los del `.DMS` de tcpMDT (`_pruebas\masas_044\Ejemplo03.DMS`) a ≤ 0,01 m³ y los bloques son **T1 4 950,8 · D1 1 174,7 · T2 11 640,5 m³** con los límites PK 5-185-320-421,096.
2. **Curva por tramos:** las polilíneas coinciden con las de `dump_lineal.txt` (99 vértices, abscisas = PK − 5, máximos 295,521 y −897,834) a ≤ 0,001.
3. **Movimientos:** D1 → V1 (Pk 100, desplazamiento 30, 5 000 m³): volumen 1 174,656, vertedero 3 825,344, distancia 182,5 m y coste 154,35 €; D1 → V2 (Pk 420, desplazamiento 1 000): 1 167,5 m y 987,42 €.
4. **Propiedades:** la suma de bloques = la de tramos; desmonte − terraplén de todos los bloques = neto de la obra; mover y borrar deja los volúmenes como estaban; el coste es lineal en el volumen.
5. **`.DMS`:** el fichero se escribe y se vuelve a leer sin pérdidas; **go/no-go de la compatibilidad con tcpMDT** (D-2) tras el estudio de la cabecera: si tcpMDT abre el `.DMS` de IM-Terra y dibuja el mismo diagrama, criterio cumplido; si no, se declara y se mantiene el formato propio.
6. **BricsCAD V25:** sonda `ITPRUEBAMASAS` con el cálculo, los dos diagramas, los vertederos, un movimiento y el `.DMS`; AutoCAD sin probar.

## Decisiones (D-1 a D-4 contestadas por Samuel el 28/11/2026)
- **D-1 (entrada):** dos `.TRA` + eje **y** el segmento propio de IM-Terra (mismo núcleo, volúmenes por PK) — recomendada.
- **D-2 (fichero):** **intentar el `.DMS` de tcpMDT** (no la recomendada): como solo se conocen los registros de perfiles, el plan empieza con un **estudio de la cabecera** (variando datos y vertederos y comparando) con **puerta go/no-go**; si no se puede, formato propio de texto con la misma extensión y se declara.
- **D-3 (factores):** **1,0 y 1,0 por defecto** (no la recomendada), editables; con 1,1/0,9 sale el diagrama de tcpMDT (criterios 1 y 2).
- **D-4 (movimientos):** **clic sobre los bloques del dibujo** (no la recomendada), como tcpMDT; los bloques son polilíneas etiquetadas y se designa sobre su borde.
- **D-5 (mía):** un solo `ITMASAS` con cuadro y vista previa; los seis comandos de tcpMDT quedan como secciones del cuadro (cálculo, dibujo, movimientos, vertederos, acopios, costes).
- **D-6 (mía):** tipo «Acumulado» de tcpMDT = diagrama de bloques; «Lineal» = curva por tramos; en el cuadro se llaman «Bloques de compensación» y «Volumen por tramos» (la denominación de tcpMDT es engañosa) [APP §60].

## Dudas abiertas
- [NECESITA ACLARACIÓN] **Compensar** (desmonte → terraplén) no se pudo observar: no se sabe la regla de volumen, de distancia ni de orden; se propone la de RF-6 (centro a centro) y se declara.
- [NECESITA ACLARACIÓN] Por qué los vértices de la curva por tramos van **5 m antes** que el PK del perfil (¿defecto de tcpMDT o convención?) y por qué el primer bloque empieza en el segundo perfil; RF-2 y RF-3 los reproducen tal como se observaron.
- [NECESITA ACLARACIÓN] Cabecera y vertederos del `.DMS` (D-2) y de dónde salen los factores 1,1 y 0,9.
- [NECESITA ACLARACIÓN] La ruta por **Segmento** de tcpMDT (con geología) no se observó; RF-1 usa las filas de `CubicationCalc` sin desglose.
