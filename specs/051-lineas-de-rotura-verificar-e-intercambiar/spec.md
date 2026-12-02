# Spec interna 051 — Líneas de Rotura: verificar e intercambiar `.ROT`

**Estado:** Hecha con reservas (02/12/2026; aprobada el 01/12/2026 con D-1 a D-7 como se proponían; validación en `VALIDACION_051.md`) · **Fase:** E2 · **Depende de:** 050 (líneas de rotura, `PointSequence`, `BreaklineService`), 005 (superficies: `Tin`, `TriMesh`), 021 (puntos), 045 (menú) · **Estimación:** L (4-5 días)

## Contexto y objetivo
Del menú *Líneas Rotura* de MDT25, la parte que **comprueba las líneas antes de triangular** y las **intercambia con ficheros**: *Verificar Líneas* (hoy el menú lanza `ITSUPCREAR`, que solo marca cruces al triangular), *Siguiente Error*, *Borrar Errores*, *Margen de Localización*, *Importar* y *Exportar*. *Calcular Talud* va en la 052.

## Lo observado y lo que se sabe
[APP] es `Funciones_probadas.md` **§67** (datos en `_pruebas\roturas_051\`) y §13; [REF] es `03_Modulos\Lineas_de_rotura.md` y `04_Formatos_y_configuracion\formato_ROT.md`; [CÓDIGO] es el repo.
- **[APP]** *Verificar* marca cada error con un **círculo de radio 1 amarillo** en una capa por clase: `SUP-ERROR-CRUCES` (en el cruce, **a cota 0**), `SUP-ERROR-VERTICES` (en el vértice), `PUNTOS-ERROR` (en el punto) y `SUP-ERROR-LINEAS` (centro en el punto medio del segmento, radio su mitad). Cuenta cada clase en un mensaje y, sin nada, dice «No se han encontrado errores».
- **[APP]** En modo *Crear Puntos* solo los **vértices sueltos** generan puntos (nombres a continuación, código `ERROR`, cota del vértice); lo demás sigue marcándose con círculos.
- **[APP]** *Vértices sueltos* **solo funcionó con *Comprobar polilíneas 3D* marcada**, y esta casilla no marcó nada en ninguna prueba (cotas distintas en 0,05, 0,5 y 5 m). *Puntos en línea* dio 0 tras crear puntos en los extremos de la línea, con el punto todavía sobre el tramo. *Superficie* repitió dos círculos.
- **[APP]** *Siguiente Error* hace zoom **centrado en una marca, con la altura de la vista igual al doble del margen** (20 por defecto), empezando por la última creada; no borra nada, y repite la misma marca mientras exista. *Borrar Errores* quita los círculos de las cuatro capas.
- **[APP]** *Exportar* e *Importar* ofrecen **solo TCP y ASCII**. TCP: números de punto (`capa color tipo` y una línea por polilínea, `, C` si es cerrada, `:ARC n1 n2 bulge` para un arco). ASCII: coordenadas. Se compara **por X e Y**; lo que no coincide con un punto **se omite sin aviso**. Detalle y ejemplos en §67 y `formato_ROT.md`.
- **[APP]** *Importar* TCP solo reconoce la **cabecera de capa con tres elementos**, y una línea `C` suelta no cierra. *Borrar capas* funcionó en TCP y no en ASCII. El arco `:ARC` no se dibujó (líneas 3D).
- **[CÓDIGO]** `ITSUPCREAR` ya marca los cruces en `SUP-ERROR-CRUCES` (a la cota del cruce). `Tin` y `TriMesh` dan las aristas de la superficie. `BreaklineService` ya crea líneas y puntos (050).

## Usuarios
Topógrafos y delineantes que preparan las roturas antes de triangular y las pasan a o desde tcpMDT y otros programas.

## Historias
- H1: Quiero **saber qué falla en mis líneas** (vértices sin punto, puntos que deberían ser vértice, cruces, tramos fuera de la superficie) antes de triangular.
- H2: Quiero **ir de un error al siguiente** y corregirlo.
- H3: Quiero **sacar las líneas a un `.ROT`** de tcpMDT y **leer** los que me pasen.
- H4: Quiero **intercambiar las líneas con coordenadas** (ASCII) con otros programas.

## Requisitos funcionales
### Verificar
- RF-1 (`ITROTVERIFICAR`): un cuadro, con vista previa, pide las **clases** (vértices sueltos, puntos en línea con su tolerancia —0,001 m—, cruces, cotas de los vértices —**D-2**—, superficie —solo con superficie actual—), las **capas** donde se mira (se proponen las de roturas de la configuración), el **modo** (marcar errores o crear puntos —**D-6**—), el radio de las marcas (1) y si se **limpian** antes las capas de errores. Recuerda lo último. Sin ninguna clase o sin capas, no se acepta [APP][REF].
- RF-2: **Vértice suelto** es el de una línea de las capas que no coincide en planta (≤ 0,001 m, *Dist. Máx. entre Vértices y Puntos*) con ningún punto del dibujo. **Se detecta sin necesidad de otra casilla** (**D-1**). Se marca con un círculo en `SUP-ERROR-VERTICES`, en el vértice, con su cota [APP][REF].
- RF-3: **Punto en línea** es el punto cuya distancia en planta a un tramo es ≤ la tolerancia sin coincidir con ningún vértice de esa línea. Se marca con un círculo en `PUNTOS-ERROR`, en el punto [APP].
- RF-4: **Cruce** es la intersección propia de dos tramos (de la misma línea o de dos); los extremos que se tocan no cuentan. Se marca con un círculo en `SUP-ERROR-CRUCES`, en el cruce en planta y a cota 0 [APP].
- RF-5 (**D-2**): **Cota distinta**: vértice que coincide en planta con un punto cuya cota difiere en más de una tolerancia (0,001 m), marcado en `SUP-ERROR-COTAS` [REF].
- RF-6: **Segmento sin incluir**: con la superficie actual triangulada, el tramo entre dos vértices consecutivos que no es arista de la malla. Se marca con un círculo en `SUP-ERROR-LINEAS`, centrado en su punto medio (con su cota) y de radio la mitad del tramo; **sin círculos repetidos**. Con una malla regular se dice que solo vale con superficies trianguladas [APP].
- RF-7: Los mensajes son los de tcpMDT («N puntos en línea», «N vértices erróneos», «N cruces en líneas de rotura», «N segmentos sin incluir en superficie»), solo de las clases pedidas; sin errores, «No se han encontrado errores». Se añade cuántas polilíneas se revisaron [APP].
- RF-8: En modo **crear puntos**, cada vértice suelto genera un **punto** con el nombre a continuación del último, el código `ERROR`, el nivel por defecto y la cota del vértice; las demás clases siguen marcándose con círculos. Con **limpiar**, se borran antes los círculos de las cuatro capas de errores. Las capas de errores son amarillas y se crean si faltan [APP].
### Navegar
- RF-9 (`ITROTSIGUIENTE`): lleva la vista a **una marca de error** —centrada en el círculo y con la altura de la vista igual al doble del margen— y dice su clase y cuántas quedan. Empieza por la última creada, repite la misma mientras exista y pasa a otra al borrarla. Pregunta la clase si hay marcas de varias (**D-7**) [APP].
- RF-10 (`ITROTMARGEN`): pide el **margen de localización** (por defecto 20) y lo recuerda en la configuración [APP].
- RF-11 (`ITROTBORRARERR`): borra todos los círculos de las cuatro capas de errores y dice cuántos; **no** borra las capas ni los puntos creados [APP].
### Exportar
- RF-12 (`ITROTEXPORTAR`): un cuadro pide el **formato** (TCP o ASCII), las **capas** y el **fichero**. Escribe todas las líneas y polilíneas de esas capas, por capas **en orden alfabético** y sin las capas vacías; no cambia el dibujo [APP].
- RF-13 (TCP): por capa, `capa color tipo` (color y tipo de línea de la capa) y por polilínea una línea con los **nombres de punto** separados por «, » —`, C` al final si es cerrada, y `:ARC inicio fin bulge` (15 decimales) con la continuación en la línea siguiente si hay un arco—, y una línea en blanco tras cada una. Cada vértice toma el punto que coincide **por X e Y** (la cota no cuenta); **un punto que cae sobre un tramo se incorpora** a la línea. Fin de línea CRLF, sin marca de fin [APP].
- RF-14 (TCP): una polilínea con algún vértice **sin punto** no se escribe, y **se avisa** de cuántas y en qué capas (**D-3**; tcpMDT calla) [APP].
- RF-15 (ASCII): por capa `capa color-de-capa tipo 0 0` y una línea en blanco; por polilínea `capa 256 tipo 0 0`, una línea en blanco, los vértices `X Y [Z] ` (seis decimales y un espacio final) y una línea en blanco. **Cerrada:** repite el primer vértice al final. **Arco:** el primer vértice del tramo lleva `X Y Z bulge`. **Z:** en las 3D siempre, en las 2D nunca (**D-4**) [APP].
- RF-16: «N polilíneas exportadas» y las omitidas; si el fichero existe, el selector pide confirmación [APP].
### Importar
- RF-17 (`ITROTIMPORTAR`): un cuadro pide el **formato**, el **fichero** y si se **borran las capas** antes. Dibuja las polilíneas **3D** (X, Y, Z de los puntos) en la capa de su cabecera, que se **crea** con el color y el tipo de línea indicados; las polilíneas llevan ese color. «N polilíneas importadas» [APP].
- RF-18 (TCP): una línea con tres elementos es **cabecera de capa**; los números separados por «, » son una **lista**; **tres números separados por espacios** son un **intervalo** (`inicial final incremento`); una línea en blanco acaba la polilínea; `C` al final de una lista cierra, y **una línea `C` suelta también cierra** (**D-5**); `:ARC inicio fin bulge` dibuja el arco (**D-6**). Un nombre que no existe se **avisa con el número de línea** («Punto 'X' inexistente en línea N») y la línea sigue con los demás [APP][REF].
- RF-19 (ASCII): con Z, polilínea **3D**; solo `X Y`, **2D** a cota 0; un cuarto valor en el primer vértice es el *bulge* del tramo; el primer vértice repetido al final **cierra** la polilínea sin duplicarlo; el color 256 es *PorCapa* [APP].
- RF-20: **Borrar capas** borra antes lo que haya en las capas del fichero, **con confirmación** y en **los dos formatos** (tcpMDT no lo hizo en ASCII); una capa bloqueada se salta y se dice [APP][REF].
### Comunes
- RF-21: Las seis entradas del menú dejan de estar pendientes (*Verificar Líneas* deja de lanzar `ITSUPCREAR`); cinta con seis botones, `ITAYUDA`, README, y cuadros con vista previa donde hay opciones [CÓDIGO].

## Requisitos no funcionales
- RNF-1: El lector y el escritor de `.ROT` y las comprobaciones geométricas van en el núcleo, sin CAD, probados en `CoreTests` con los ficheros de §67; sin dependencias ni formatos nuevos; la configuración gana opciones **opcionales** (margen, opciones de verificación, última carpeta).
- RNF-2: Cada orden que cambia el dibujo se deshace con un solo `U`.
- RNF-3: `ITSUPCREAR`, `ITELEVSUP` y las órdenes de la 050 no cambian de comportamiento.
- RNF-4: 20 000 tramos de rotura se verifican en menos de 5 s (índice espacial, sin comparar todos con todos).

## Casos límite
Sin puntos en el dibujo (todo vértice es suelto: se avisa); fichero inexistente, vacío o con BOM o en UTF-8 (se lee como ANSI y UTF-8); líneas con tabuladores, espacios repetidos o `c` minúscula; el mismo número dos veces seguidas; nombres de punto no numéricos o con prefijo; nombres con coma o con espacio (no caben en TCP: se omite y se avisa); capa con nombre no válido; color fuera de 0-256; tipo de línea no cargado (se usa continuo y se avisa); puntos con el mismo nombre (el primero, y se dice); polilíneas ajustadas (`PEDIT` spline) o con tramos de arco en 3D (se parten en rectos, como en la 050); `LINE` (se tratan como polilíneas de dos vértices); capas bloqueadas o apagadas; más de 10 000 marcas (se avisa); verificar sin capas o sin clases; superficie malla regular; dibujo sin superficie con la casilla marcada (se dice, se sigue con las demás); fichero en una carpeta sin permiso (mensaje claro, no se pierde nada).

## Fuera de alcance
*Calcular Talud* (052); otros formatos de importación y exportación (tcpMDT solo ofrece TCP y ASCII); la barra flotante «Errores de líneas de rotura» (**D-7**); editar un `.ROT` en pantalla; lo que ya hace `ITSUPCREAR` al triangular.

## Criterios de finalización
1. **Exportar TCP** del dibujo de prueba (§67, `w8`): las mismas líneas que `exp_tcp.ROT`, por capa y comparadas como conjunto (el orden dentro de la capa de tcpMDT no se deduce), con el aviso de la omitida (`ROT-MIXTA`).
2. **Exportar ASCII**: los mismos vértices que `exp_ascii.txt` (≤ 10⁻⁶), la misma estructura, el arco y la cerrada como tcpMDT; la cota constante **con Z** (D-4).
3. **Importar TCP** `imp3.ROT`: las seis polilíneas de `w10`, más el cierre de `IMP-I` (D-5) y el arco (D-6); un número inexistente se avisa con su línea.
4. **Importar ASCII** `exp_ascii.txt`: las 11 polilíneas de `w11` (3D, 2D, arco, cerradas).
5. **Verificar:** los seis vértices sueltos, el punto en línea (65) y los dos cruces en planta (259,876; 280) y (263,3282; 280) de `w1`; los **cinco** segmentos distintos de `w7` (centro y radio ≤ 1 mm).
6. **Siguiente Error:** la vista centrada en la marca con altura el doble del margen (≤ 1 mm).
7. **BricsCAD V25:** sonda de las órdenes y una pasada en pantalla de cada una.

## Decisiones (aprobadas por Samuel el 01/12/2026: las siete, como se proponían)
- **D-1 — *Vértices sueltos* sin depender de otra casilla.** Propuesta: **sí**, independiente. Alternativa: como tcpMDT, solo se ve con *Comprobar polilíneas 3D* marcada (parece un defecto).
- **D-2 — *Comprobar cotas 3D*.** tcpMDT no marcó nada en ninguna prueba. Propuesta: marcar el vértice que coincide con un punto y tiene **otra cota** (tolerancia 0,001 m), en `SUP-ERROR-COTAS`, como dice el manual. Alternativa: dejarlo fuera.
- **D-3 — *Exportar TCP* con vértices sin punto.** Propuesta: **no escribir la polilínea y avisar** de cuántas y de qué capa (tcpMDT calla). Alternativa: como tcpMDT, sin aviso.
- **D-4 — Cota en el ASCII.** Propuesta: **siempre Z en las 3D**, nunca en las 2D (tcpMDT pierde la cota si es constante). Alternativa: como tcpMDT.
- **D-5 — Importar TCP: `C` suelta y cabeceras.** Propuesta: la línea **`C` suelta cierra** (es lo que dice el manual; tcpMDT la ignora) y la cabecera de capa sigue siendo la de **tres elementos**. Alternativa: igual que tcpMDT, sin cierre con `C` suelta.
- **D-6 — Modo de verificar por defecto y arcos al importar.** Propuesta: el modo por defecto es **marcar errores** (tcpMDT propone crear puntos, que ensucia el dibujo); `:ARC` y el *bulge* ASCII se importan **como arco** en la 2D y **como línea 3D con el arco en tramos rectos** en las 3D (flecha 0,05 m, como en la 050). Alternativa: crear puntos por defecto; ignorar los arcos.
- **D-7 — La barra de errores.** Propuesta: **sin barra flotante**: `ITROTSIGUIENTE` pregunta la clase (`[Vértices/Puntos/Cruces/Líneas/Todos]`, por defecto la última) y se queda con un solo botón en la cinta. Alternativa: cuatro botones (uno por clase) como la barra de tcpMDT.

## Revisión de clarificación
- **Capas de errores:** tcpMDT las llama `SUP-ERROR-CRUCES`, `SUP-ERROR-VERTICES`, `PUNTOS-ERROR` y `SUP-ERROR-LINEAS`; se mantienen los nombres. `SUP-ERROR-COTAS` es nueva (solo si D-2 sí).
- **Cruces a cota 0:** como tcpMDT; `ITSUPCREAR` los marca a la cota del cruce y no cambia (RNF-3).
- **«Punto»:** todos los del dibujo (visibles o no), porque se trata de revisar datos, a diferencia de *Punto más Cercano* (050, D-6).
- **Nombres de orden:** `ITROTVERIFICAR`, `ITROTSIGUIENTE`, `ITROTMARGEN`, `ITROTBORRARERR`, `ITROTEXPORTAR` e `ITROTIMPORTAR` (la cinta solo admite letras).
- **Capa actual:** tcpMDT deja como actual la de errores tras verificar; IM-Terra **no** cambia la capa actual.

## Dudas abiertas
Ninguna que impida el plan. Sin observar en tcpMDT (§67): qué detecta *Comprobar polilíneas 3D*; el 0 de *Puntos en línea* tras crear puntos; los dos círculos repetidos de *Superficie*; *Vértices sueltos* con *Cruces* sin *3D*; arcos al importar con la configuración en 2D; nombres con prefijo y un número inexistente de verdad. AutoCAD no se puede compilar aquí (como en la 050).
