# Spec interna 043 — Movimientos de tierras (`ITMOVTIERRAS`), vaciado y fusión de superficies

**Estado:** Hecha con reservas (28/11/2026; ver `validacion.md`) · aprobada (28/11/2026; D-1 a D-4 confirmadas por Samuel) · **Fase:** E2 · **Depende de:** 005 (TIN restringido, roturas, `.SUP`), 008 (cubicación por mallas y TIN exacto), 042 (conjunto de superficies del trabajo), `SurfaceManager` (superficie actual) · **Estimación:** L (12-15 días)

## Contexto y objetivo
Calcular una **explanada, una plataforma, una balsa o un relleno sin eje ni segmento** exige cerrar la obra contra el terreno con taludes y ver cuánto se excava y cuánto se rellena. En tcpMDT son **ocho comandos casi iguales** (*Movimientos de Tierras ▸ por Cota de Terreno, por Cota de Explanada, por Pie de Terraplén, por Cabeza de Desmonte, por Cabeza de Terraplén, por Pie de Desmonte, por Talud entre Superficies, por Relleno a Cota*), cada uno con su cuadro de unos 25 campos, más *Vaciado por Áreas*, *Fusión de Superficies* y *Deshacer Operación*; el volumen se busca iterando a mano o con el «Volumen Objetivo», y la superficie resultante pasa a ser la actual (el terreno de partida se pierde de vista). Sin esta pieza IM-Terra solo cubica explanaciones que ya tienen eje y segmento.
Esta spec crea **un comando, `ITMOVTIERRAS`**, con un solo cuadro (el **modo** es una lista, no ocho cuadros) y con **vista previa de la sección tipo**, y dos operaciones con superficies, **`ITSUPVACIAR`** e **`ITSUPFUSIONAR`**. La superficie nueva se escribe en un `.SUP` **nuevo** (el terreno de partida no se toca), se **suma al conjunto de superficies del trabajo** de la 042 con la función «Proyecto» y el resumen de desmonte y terraplén contra la de partida sale al terminar, de modo que se puede comparar al instante con `ITCOMPARAR` (042) e `ITVOLUMEN` (008). Sigue el principio 6 de la constitución (baja fricción, opciones recordadas).

## Lo observado y lo que se sabe
- **[APP §59] Los 8 comandos existen y funcionan con la licencia** (MDT25 en BricsCAD V25). Prompt «Seleccione una polilínea» y un cuadro por comando con: *Cotas en la Polilínea* (mínima, media y máxima de la superficie bajo ella), *Explanada* (cota), **Volumen Objetivo** con Detalles, **Taludes** desmonte 0,667 y terraplén 1,500 (**relación horizontal/vertical**) con `…` por tramo y *Redondear Esquinas*, *Modo* calcular o designar, *Dibujo* (*Modificar Puntos*, *Dibujar Polilíneas*, *Peines*), *Resultado* (*Sup. Modificada* con nombre propuesto, *Sup. Mov. Tierras*, *Vol. Mov. Tierras*, *Calcular Volumen* con celda 1,000), *Cortar Líneas de Rotura* y *Unidades de Obra*.
- **[APP §59] Volumen Objetivo:** «Igualar desmonte con terraplén» por **búsqueda rápida = interpolación lineal** de la diferencia de volúmenes entre la cota inicial y otra: con 580 → 575 → **579,428** (diferencia 0,25 %, tolerancia 10 %); es la cota del `Terreno2.SUP` de la guía.
- **[APP §59] Reproducibilidad:** con los polígonos de `Explanada1.dwg` y `Explanada2.dwg` de `Ejemplo12` y los taludes por defecto, tcpMDT genera **`Terreno2.SUP` con las mismas 818 vértices y cotas que el de la guía** (1 516 de 1 534 triángulos iguales; volumen entre ambos 0) y `Terreno3.SUP` con 984 vértices (guía: 985). Es un **oráculo determinista**.
- **[APP §59, deducido de 79 contactos] Geometría del talud:** la cota en cada punto del talud es **cota de explanada ± d / talud**, con *d* = **la mayor distancia perpendicular a las rectas de los lados cuyo exterior contiene el punto** (techo de cuatro aguas con inglete en las esquinas convexas, no un cono): 79 de 79 contactos a ±0,06 m (el cono solo cuadra en 66).
- **[APP §59] Resultado:** se borran los puntos del terreno dentro del contacto, se añaden los vértices de la explanada (los de la polilínea y los cruces de sus lados con aristas del TIN) y los del contacto (sobre aristas del TIN, a la cota del terreno); capas `SUP-EXPLANADA`, `SUP-CONTACTOS` y `SUP-INFLEXION`; la superficie actual pasa a ser la modificada.
- **[REF Superficies.md]** *por Cota de Explanada*: polilínea = explanada, taludes hacia fuera. *por Cota de Terreno*: polilínea = contacto en el terreno, taludes hacia dentro hasta la cota. *Pie de Terraplén*, *Cabeza de Desmonte*, *Cabeza de Terraplén* y *Pie de Desmonte* son las mismas dos con el movimiento solo donde hay terraplén o solo donde hay desmonte. *Vaciado por Áreas* borra el interior o el exterior de una polilínea cerrada; *Fusión* equivale a un vaciado con el contorno de la superficie que se incluye seguido de copiar sus triángulos. Errores: «La polilínea no es cerrada», «La explanada debe ser interior al contacto», «La explanada y el contacto no pueden cruzarse», «Atención: hay vértices de la polilínea fuera de la superficie», «Explanada errónea» (observado con *Relleno a Cota*).
- **[CÓDIGO]** `TriMesh`, `MeshEditor`, `SurfaceBuilder` (roturas, contorno, islas), `SupWriter` (005); `VolumeEngine` (mallas y TIN exacto, 008); `SurfaceSet` (042).

## Usuarios
Proyectistas, jefes de obra y topógrafos que diseñan una plataforma, una balsa, un acopio o un relleno y quieren saber qué terreno resulta y cuánto mueven.

## Historias
- H1: Quiero dibujar un polígono, dar la cota de la explanada y los taludes, y obtener **la superficie resultante** con sus volúmenes **sin eje ni segmento**.
- H2: Quiero que el programa **busque la cota** que iguala desmonte y terraplén (volumen objetivo).
- H3: Quiero distintos **taludes por lado** del polígono, sin un cuadro por cada comando.
- H4: Quiero **vaciar** una zona de una superficie o **fundir** otra dentro, sin pasos intermedios.
- H5: Quiero que el resultado se **sume a mis superficies del trabajo**, para compararlo con el terreno y cubicarlo de un clic.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Earthworks/`, sin CAD)
- RF-1: **Superficie de talud:** dada una poligonal cerrada simple (rectas y arcos discretizados, en sentido cualquiera), la cota de la explanada (constante o por vértice) y los taludes de desmonte y terraplén (relación horizontal/vertical, **uno por lado** con el valor por defecto de la poligonal), da **la cota del talud en cada punto** como **techo de cuatro aguas con inglete** (mayor distancia perpendicular a las rectas de los lados, taludes de cada lado) hacia fuera o hacia dentro [APP §59]; en poligonales cóncavas se obtiene el mismo techo por propagación de los lados (esqueleto recto ponderado) y se declara que no se contrastó con tcpMDT.
- RF-2: **Contacto por cota de explanada:** la polilínea es la explanada, los taludes salen hacia fuera: el contacto con la superficie es la **intersección del techo con cada triángulo del terreno** (segmentos rectos sobre aristas del TIN, a la cota del terreno), la explanada incluye los cruces de sus lados con aristas del TIN, y el desmonte (terreno por encima) y el terraplén (por debajo) se distinguen por la cota de la explanada [APP §59].
- RF-3: **Contacto por cota de terreno:** la polilínea es el contacto, los taludes bajan o suben hacia dentro hasta la cota de la explanada; la explanada es la poligonal **desplazada hacia dentro una distancia variable** (|cota del terreno − cota de la explanada| × talud en cada punto) y los lados del contacto toman la cota del terreno [APP §59, REF cap.4 pp.97-98].
- RF-4: **Variantes solo desmonte o solo terraplén** (*Pie de Terraplén*, *Cabeza de Desmonte*, *Cabeza de Terraplén*, *Pie de Desmonte*): el movimiento se limita a los tramos donde la explanada queda por debajo (desmonte) o por encima (terraplén) del terreno [REF cap.4 pp.103-106]; el resto no se toca. Solo con polilíneas cerradas (D-2).
- RF-5: **Superficie nueva:** el terreno de partida con (a) los puntos y triángulos del interior del contacto sustituidos por la explanada (a su cota) y los taludes triangulados entre la explanada y el contacto, y (b) el exterior del contacto **sin cambios**; las líneas de la explanada y del contacto quedan como roturas; opciones *Modificar Puntos* (quitar los puntos del terreno de dentro y poner puntos en la explanada), *Cortar Líneas de Rotura* y escribir el `.SUP` con el nombre propuesto no existente [APP §59].
- RF-6: **Volumen objetivo:** busca la cota que iguala desmonte y terraplén (o un valor dado) por **interpolación lineal** de la diferencia entre la cota inicial y otra, repetida hasta que la diferencia esté dentro de la tolerancia (10 % por defecto), con *espesor de tierra vegetal* y *coeficiente de esponjamiento*, y con la tabla *cota · desmonte · terraplén · diferencia* [APP §59].
- RF-7: **Resumen de volumen:** desmonte, terraplén y neto de la superficie nueva frente a la de partida por mallas (celda 1 m como tcpMDT) o **TIN exacto** (008), más las áreas.
- RF-8: **Vaciado por áreas:** quita de una superficie lo que queda dentro o fuera de una polilínea cerrada (triángulos y, si se pide, puntos y roturas), con los vértices nuevos del contorno cortando los triángulos [REF cap.4 pp.94-95]. **Fusión:** incluye una o varias superficies en la actual (vaciado con su contorno y copia de sus triángulos) [REF cap.4 pp.107-108].
### CAD (`src/IMTerra`)
- RF-9: **`ITMOVTIERRAS`:** un cuadro con vista previa de la sección tipo y de cada parámetro: *modo* (explanada, terreno, solo desmonte/terraplén), polilínea (designar), cota (o *volumen objetivo*), taludes (general y por lado, con la vista previa del polígono con cada lado numerado), esquinas, nombre del `.SUP`, *dibujar* (capas `SUP-EXPLANADA`, `SUP-CONTACTOS` y `SUP-INFLEXION`), cubicación; **la superficie de partida es la actual o una del conjunto**; al aceptar escribe el `.SUP`, la **suma al conjunto como «Proyecto»**, dibuja las polilíneas y da el resumen de volúmenes en la línea de comandos.
- RF-10: **`ITSUPVACIAR` e `ITSUPFUSIONAR`:** cuadros de pocas opciones (interior o exterior; borrar puntos y roturas; superficies a fundir) que escriben un `.SUP` nuevo y lo suman al conjunto.
- RF-11: Panel «Movimientos de tierras» (3 botones), `ITAYUDA`, README, `MenuTests`, ajustes (`AppSettings.Tierras`) y sonda `ITPRUEBATIERRAS`.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD; net46 sin `ValueTuple`; **sin dependencias nuevas ni cambios de formato** (`.SUP` como los de tcpMDT; el resultado es una entrada más del conjunto de la 042).
- RNF-2: Una explanada de 100 vértices sobre un TIN de 100 000 triángulos en ≤ 5 s; el volumen objetivo en ≤ 10 s.
- RNF-3: Con el cuadro recordado, designar la polilínea y aceptar basta; el terreno de partida **nunca** se sobrescribe.

## Casos límite
Polilínea no cerrada o con autointersección; vértices fuera de la superficie (aviso y se recorta); explanada que el talud no cierra contra el terreno (todo desmonte o todo terraplén: «La explanada debe intersectar con la cota»); contacto que cruza otro contacto o el borde de la superficie; cota igual a la del terreno (talud de longitud 0); talud 0 (vertical); polilínea cóncava; polilínea con arcos; dos polilíneas a la vez (cada una su resultado); vaciado con la polilínea fuera de la superficie; fusión con perímetros a distinta cota; nombre de `.SUP` repetido; superficie de partida de malla (se convierte a TIN) o borrada del disco.

## Fuera de alcance
*Talud entre Superficies*, *Relleno a Cota* y *Obtener Terreno Modificado* (043b: no se vieron en la aplicación; *Relleno a Cota* dio «Explanada errónea» y no se pudo validar); polilíneas abiertas con dirección de taludes; *Redondear Esquinas* y el redondeo por vértice, *Dibujar Peines*, *Volumen Objetivo* secuencial y *Volumen Mov. Tierras* en `.MT`/IFC; **Unidades de Obra** (032); material y textura; *Deshacer Operación* de tcpMDT (aquí el resultado es un `.SUP` nuevo y el conjunto conserva el anterior); geotecnia y utilidades de superficie (Rellenar Huecos, Caída de Gota).

## Criterios de finalización
1. **Oráculo Ejemplo12** (`_pruebas\movtierras_043`): con `Terreno.SUP`, el polígono de `Explanada1.dwg`, cota inicial 580, taludes 0,667/1,5 y volumen objetivo, **la cota sale 579,428 ± 0,005** y la superficie nueva difiere de `Terreno2.SUP` de tcpMDT **≤ 0,05 m** en 20 000 puntos al azar y en volumen ≤ 0,2 % (mallas de 1 m: 88 947,6 y 88 453,7 m³ de desmonte y terraplén; 79 vértices de contacto ± 3).
2. Con `Terreno2.SUP` y el polígono de `Explanada2.dwg` a cota 575 (*por Cota de Terreno*): igual criterio frente a `Terreno3.SUP` de tcpMDT (985 vértices ± 5).
3. **Contactos:** los 79 contactos de `Terreno2.SUP` cumplen la cota del techo de cuatro aguas a ±0,06 m (prueba de la geometría del RF-1).
4. **Propiedades:** el contacto cae sobre aristas del TIN y a la cota del terreno; el exterior del contacto no cambia (todos sus vértices y cotas); la cota de la explanada es constante; desmonte + terraplén con la superficie intercambiada = lo mismo cambiado de signo; vaciar y fundir lo vaciado devuelve el volumen original.
5. **Terreno4** (taludes por lado: 0,667 N y S y 1,5 E y O en desmonte; 0,5 y 1,0 en terraplén; cota 557): igual criterio frente a `Terreno4.SUP` **si la asignación por lado se puede deducir** del oráculo; si no, se declara.
6. **BricsCAD V25:** sonda `ITPRUEBATIERRAS` con las tres operaciones, la suma al conjunto, el dibujo y el resumen; AutoCAD sin probar.

## Decisiones (D-1 a D-4 confirmadas por Samuel el 28/11/2026)
- **D-1 (alcance):** núcleo + las cuatro variantes + volumen objetivo + vaciado y fusión; *Talud entre Superficies*, *Relleno a Cota* y *Terreno Modificado* a una 043b.
- **D-2 (polilíneas):** cualquier polilínea cerrada simple (convexa o cóncava); las cóncavas se declaran sin oráculo.
- **D-3 (conjunto):** la superficie nueva se escribe en un `.SUP` nuevo y se suma al conjunto de la 042 como «Proyecto».
- **D-4 (volumen objetivo):** solo la búsqueda rápida, como tcpMDT.
- **D-5 (comandos, mía):** un `ITMOVTIERRAS` con el modo en una lista más `ITSUPVACIAR` e `ITSUPFUSIONAR` (las tres operaciones sobre una superficie) en un panel «Movimientos de tierras»; *Deshacer* no existe porque nunca se sobrescribe.
- **D-6 (talud, de tcpMDT):** el talud es la **relación horizontal/vertical**, 0,667 en desmonte y 1,5 en terraplén por defecto [APP §59].

## Dudas abiertas
- [NECESITA ACLARACIÓN] Cómo asigna tcpMDT los taludes por lado de `Explanada3.dwg` (¿el orden de los lados desde el primer vértice o por orientación N/S y E/O?) para reproducir `Terreno4.SUP`.
- [NECESITA ACLARACIÓN] Si el *Redondear Esquinas* de tcpMDT cambia la geometría observada (no se probó; la guía lo deja sin marcar).
- [NECESITA ACLARACIÓN] Qué hace tcpMDT con polilíneas cóncavas y qué se obtiene en una esquina cóncava (no se observó).
