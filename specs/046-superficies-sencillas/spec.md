# Spec interna 046 — Superficies: A partir de Malla, Representar Como, Rellenar Huecos, Caída de Gota y Borrar Superficie

**Estado:** Hecha con reservas (30/11/2026; aprobada ese día: «Aprobada, al plan»; D-1 y D-2 decididas; validación en `VALIDACION_046.md`) · **Fase:** C · **Depende de:** 005 (superficies y `.SUP`), 022a (mallas), 045 (menú) · **Estimación:** M (2-3 días)

## Contexto y objetivo
Primer grupo de la parte 3: cinco entradas del menú *Superficies* de MDT25 que en IM-Terra salen «(pendiente)» o a medias (*Representar Como*). Aprobado el grupo por Samuel el 30/11/2026 («Sí, adelante»).

## Lo observado y lo que se sabe
Todo lo marcado [APP] está en `Funciones_probadas.md` **§62** (tcpMDT 25 en BricsCAD V25, datos en `_pruebas\superficies_046\`); [REF] es `03_Modulos\Superficies.md`; [CÓDIGO] es el repo.
- **[APP] A partir de Malla:** 2 triángulos por celda con la diagonal **SO-NE** o 4 con el centro a la **media de las esquinas**; una celda con alguna esquina **sin dato no se triangula**; con otra dimensión, nodos en **múltiplos** de ella y cota **bilineal** (811 de 811 vértices); el **contorno** no recorta: quedan las celdas con las 4 esquinas dentro; el cuadro **anuncia recuentos erróneos** al cambiar la dimensión.
- **[APP] Dos huecos pueden unirse por un solo vértice** y tcpMDT escribe así el `.SUP`. **[CÓDIGO]** IM-Terra hoy **no puede** escribir ni cargar como editable una malla así (`TriMesh.Validate`).
- **[APP] Representar Como:** caras 3D (color 3), sólidos 2D a cota 0 (color 3), polilíneas 3D cerradas y malla policara; capa `SUP-<nombre>-3D`; *Limpiar capa* marcada. **[CÓDIGO]** `ITSUPDIB` dibuja caras, líneas o contorno.
- **[APP] Rellenar Huecos:** «coordenada próxima al hueco / Buscar / Todos»; la muesca del borde no es un hueco; rellena **sin vértices nuevos** (61 → 68 triángulos).
- **[APP] Caída de Gota:** máxima pendiente triángulo a triángulo, sigue las aristas de vaguada y para en el borde o en el punto más bajo; cuatro recorridos con sus vértices exactos.
- **[APP] Borrar Superficie:** confirma (por defecto *No*), desasocia la superficie, **no toca el `.SUP`** y quita el dibujo que hizo al activarla **vaciando su capa**; no borra lo hecho con *Representar Como*.

## Usuarios
Samuel y su oficina, preparando y revisando superficies.

## Historias
- H1: Tengo una **malla** (LiDAR, batimetría) y quiero una **superficie triangulada** para editarla y usarla como cualquier otra.
- H2: Quiero dibujar la superficie con **otras entidades** (sólidos, polilíneas, malla policara) para presentarla o revisarla.
- H3: Quiero **tapar los huecos** de una superficie sin reconstruirla.
- H4: Quiero ver **por dónde correría el agua** desde un punto.
- H5: Quiero **quitar la superficie actual** sin perder el fichero.

## Requisitos funcionales
### A partir de Malla (`ITSUPMALLA`)
- RF-1: A partir de un fichero de malla (`.MDE` y los demás formatos de malla que IM-Terra lee) se crea una superficie triangulada y se guarda como `.SUP` [REF][APP][CÓDIGO].
- RF-2: Con **2 triángulos** por celda la diagonal es SO-NE; con **4**, el centro toma la media de las cuatro esquinas [APP].
- RF-3: Una celda con alguna esquina sin dato **no genera triángulos** [APP].
- RF-4: Se puede elegir **otra dimensión de celda** (escrita o por factor): nodos en múltiplos de ella y cota bilineal de la malla original [APP].
- RF-5: Se puede limitar con una **polilínea cerrada**: solo las celdas con las cuatro esquinas dentro, sin recortar [APP].
- RF-6: El cuadro muestra la dimensión y las celdas actuales, y las **celdas y triángulos que de verdad se van a crear** (no se copia el error de tcpMDT) [APP].
- RF-7: Una superficie con huecos que se tocan en un vértice se puede **guardar, volver a cargar y editar**, y tcpMDT abre el fichero [APP][CÓDIGO].
- RF-8: Al terminar se ofrece establecerla como **superficie actual** (por defecto, sí).

### Representar Como (`ITSUPCOMO`)
- RF-9: Dibuja la superficie actual como **caras 3D**, **sólidos 2D** (cota 0), **polilíneas 3D cerradas** (una por triángulo) o **malla policara** [APP]; caras y sólidos con color 3, el resto por capa [APP].
- RF-10: Opciones: **capa** (propuesta `SUP-<nombre>-3D`), **limpiar capa** (marcada), **aislar capa** y **zoom a la superficie** (desmarcadas) [APP][REF].
- RF-11: Al terminar informa de lo creado; en la policara, vértices y triángulos [APP].

### Rellenar Huecos (`ITSUPHUECOS`)
- RF-12: Un **hueco** es un contorno interior sin triángulos; el borde exterior y sus muescas no lo son [APP].
- RF-13: Opciones: **punto próximo** al hueco (rellena ese), **Buscar** (zoom al siguiente hueco, en ciclo) y **Todos** [APP][REF]. Sin huecos: «No hay huecos en la superficie.» [REF].
- RF-14: Se rellena **solo con los vértices del borde del hueco**, sin vértices nuevos ni cambiar los triángulos que había [APP].
- RF-15: El resultado queda en la superficie actual, como al editarla; se conserva con `ITSUPGUARDAR` [APP][CÓDIGO].
- RF-16: *Todos* **no rellena las islas**; una isla solo se rellena si se señala con un punto **y se confirma** (decisión D-2). Un hueco es isla si la superficie en memoria lo tiene marcado (creada en la sesión con islas) **o** si en las capas de islas del dibujo hay una polilínea cerrada que coincide con su contorno. El `.SUP` no conserva esa marca [CÓDIGO]: sin marca ni polilínea, el hueco se trata como cualquier otro, y la orden dice cuántos huecos ha reconocido como islas.

### Caída de Gota (`ITSUPGOTA`)
- RF-17: Desde cada punto designado (se repite hasta cancelar) se traza el recorrido de **máxima pendiente**, con un vértice en cada arista cruzada; en las vaguadas sigue la arista; termina en el **borde** o en el **punto más bajo** [APP].
- RF-18: Opciones: capa `CAIDA_GOTA` (color 4), **polilínea 3D**, **círculo** en el inicio con **radio** 1,000 y **agrupar** [APP].
- RF-19: Por cada gota informa de la **distancia 3D** y la **proyectada**; avisa si el punto es plano o no tiene cota [APP].
- RF-20: También funciona si la superficie actual es una malla (se triangula como en RF-2 con 2 triángulos) [REF][CÓDIGO].

### Borrar Superficie (`ITSUPBORRAR`)
- RF-21: Pide confirmación (por defecto, **no**), deja el dibujo **sin superficie actual** (también al volver a abrirlo) y **no borra ningún fichero** [APP][REF].
- RF-22: Quita del dibujo **solo lo que IM-Terra dibujó de la superficie** (al activarla, con `ITSUPDIB`, con *Representar Como* y la vista de edición), que desde esta spec queda **marcado** en cada entidad; lo demás de la capa se queda y las curvas de nivel y las gotas no se tocan. Dice cuántas entidades ha quitado (decisión D-1).

### Menú
- RF-23: Las cinco entradas del menú MDT25 lanzan estas órdenes y dejan de salir como pendientes o a medias; las órdenes están en la cinta, en `ITAYUDA` y en el README [CÓDIGO] (spec 045).

## Requisitos no funcionales
- RNF-1: La geometría (triangular una malla, huecos, recorrido de la gota) va en el núcleo, sin CAD, y se prueba en `CoreTests` con las salidas de tcpMDT; sin dependencias nuevas ni cambios en el formato `.SUP`.
- RNF-2: Triangular una malla de 4 millones de nodos o avisar antes con el número de triángulos; todo cuadro de opciones lleva vista previa.

## Casos límite
Isla declarada solo por polilínea con vértices a más de 1 mm del contorno del hueco (no se reconoce); entidades de superficie dibujadas **antes** de esta versión (no llevan marca y se quedan); malla sin ninguna celda completa; contorno fuera de la malla; dimensión mayor que la malla o ≤ 0; huecos que tocan el borde exterior o a otro hueco en un vértice; hueco con un vértice repetido en su contorno; gota que empieza en una arista, en un vértice o en el borde; zona llana en medio del recorrido; policara de más de 32 767 vértices (se reparte en varias); superficie actual inexistente.

## Fuera de alcance
Colores y selección por **tipos de triángulo** (*Triángulos…*: IM-Terra no conserva los tipos del `.SUP`); *Vista Rápida*, *Ventana* y la entidad TIN nativa de BricsCAD; acumulación de agua o cuencas (spec 023 ya tiene escorrentía); rellenar la muesca del borde exterior; las demás entradas pendientes de *Superficies*.

## Criterios de finalización
1. Desde las mallas de `_pruebas\superficies_046\`, las superficies de IM-Terra tienen **los mismos triángulos** (posiciones y cotas a ≤ 1 mm) que `m1_2tri`, `m1_4tri`, `m2b_2tri`, `m2b_4tri`, `p10_2tri`, `p25_2tri` y `p5_contorno`.
2. La caída de gota reproduce los **cuatro recorridos** de §62 (vértices a ≤ 1 mm) y las distancias 31,604 / 31,126 m del `hoyo` y 88,023 / 86,638 m del `valle`.
3. En `huecos.SUP`, *Todos* da **68 triángulos**, los mismos vértices, el mismo área que `huecos_relleno.SUP` y deja la muesca. **No se exige la misma diagonal** (la de tcpMDT no sigue una regla visible).
4. En BricsCAD V25, con `hoyo.SUP`, *Representar Como* crea lo mismo que tcpMDT: 72 caras, 72 sólidos a cota 0, 72 polilíneas cerradas o 1 policara de 49 vértices y 72 caras.
5. Tras *Borrar Superficie*, los comandos de superficie dicen que no hay superficie actual, el `.SUP` no cambia, desaparece lo dibujado por IM-Terra y **sigue una línea ajena** puesta en la misma capa.
6. tcpMDT abre el `.SUP` que IM-Terra genera desde `m2_sindato.MDE`, con la misma información.

## Decisiones de Samuel (30/11/2026)
- **D-1 — Al borrar la superficie:** «Solo lo de IM-Terra».
- **D-2 — Islas en Rellenar Huecos:** «Todos respeta las islas»; una isla solo se rellena señalándola con un punto y confirmando.

## Revisión de clarificación
- **Qué es un hueco** (RF-12): un contorno de la malla recorrido en sentido contrario al de los contornos exteriores. Una superficie con varias zonas separadas tiene varios contornos exteriores y ninguno es un hueco.
- **Contorno y otra dimensión a la vez** (RF-4, RF-5): el contorno se aplica a los nodos nuevos.
- **Punto lejos de todo hueco** (RF-13): se toma el más cercano y se hace zoom antes de rellenar; si es una isla, pide la confirmación.
- **Islas al volver a abrir** (RF-16): es un límite del formato, no un error; no se cambia el `.SUP` en esta spec.
- **Sin superficie actual:** las órdenes que la necesitan lo dicen y no hacen nada.

## Dudas abiertas
Ninguna que impida el plan. Sin observar en tcpMDT (§62): rellenar por coordenada y con islas, la gota sobre `.MDE` y los factores de dimensión distintos de 1/2 y 2.
