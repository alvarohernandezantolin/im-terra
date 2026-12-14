# Spec 060 — Ejes ▸ Crear y editar

**Estado:** Hecha con reservas (07/12/2026; ver `validacion.md`) · aprobada (07/12/2026, «Sí, apruebo»; D-1 a D-9 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:** 006a/006c, 020, 056-059

## Contexto y objetivo
Del menú *Ejes* de tcpMDT quedan por hacer las entradas que **dibujan o cambian la geometría o el PK** de un eje. Esta spec las cubre con lo observado en el Paso 0 (`Funciones_probadas.md` §76; oráculos en `_pruebas\ejes_060\`): *Dibujar Eje*, *Entrada de Eje…*, *Eje Circular*, *Paralela a Eje*, *Buscar Eje…*, *Desplazar PK*, *Invertir Eje*, *Recortar Eje…* y *Dibujar como Eje Civil* (solo BricsCAD), y completa *Adaptar a Curva* y *Editar Vértice…*, que hoy están «en parte».

## Lo observado (§76)
- ***Dibujar Eje* no es `ITEJE`:** es interactivo (origen, azimut, punto final de cada tramo con «Recta/Curva/clotoide de Entrada/clotoide de Salida/Verificar/Borrar/Terminar»), con el cuadro «Dibujar Eje» (Azimut, Radio, Parámetro, Longitud) tras cada tramo y un cuadro final con Nombre, P.K., Velocidad, Categoría, *Exportar* y *Acotar Eje*. Oráculo `Eje2.EJE`: recta de 100 m y arco R +50 a (+50, −50).
- ***Entrada de Eje…*:** con *Nuevo* pide antes el fichero; tabla (Alin, P.K., X, Y, Azimut, Radio, Param., Longitud) que **recalcula al teclear** (una clotoide con parámetro 40 y radio 50 da longitud A²/R = 32). Oráculo `t04_entrada.EJE`.
- ***Eje Circular*:** centro, radio y origen; **cuatro arcos de cuarto de vuelta, R positivo**, desde el origen (`Circ1.EJE`).
- ***Paralela a Eje*:** una `POLYLINE` con **los mismos vértices y bulges** que el eje, cada vértice desplazado por su normal (+ a la derecha): `paralela_mas20_vertices.txt`.
- ***Buscar Eje…*:** cuadro «Localizar Eje» con la lista de ejes, *Zoom al Eje* (lo selecciona) y *Zoom al P.K.* con *Radio del Zoom* (la vista queda de ese tamaño).
- ***Desplazar PK*:** suma la diferencia a todos los PK (`t13`).
- ***Invertir Eje*:** conserva el PK inicial; invierte nodos y alineaciones (Giratoria → Retrogiratoria, P1 ↔ P2, signo del radio); **no** intercambia A1/A2 (`t15`).
- ***Recortar Eje…*:** PK inicial y final; si el corte cae en una clotoide, el `.EJE` lleva un **arco de 1 m con el radio de la clotoide en el corte** (la A²/L) antes del tramo y el **nodo final copia la A y el radio del elemento original**; el bloque de alineaciones no cambia (`t14`, `t14b`).
- ***Dibujar como Eje Civil*:** una entidad `BsysCvDbAlignment` en la capa `EJE`.
- **Sin observar:** *Adaptar a Curva/Recta/Clotoide* y *Editar Vértice…* (la designación del «vértice» no se resolvió), el reparto de varias paralelas seguidas y el comportamiento de la paralela en una curva que desaparece.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, geometría y PK del eje (`AxisOps`):**
  - *Desplazar PK*: suma la diferencia a todos los PK y a los de las alineaciones.
  - *Invertir*: recorre al revés; PK inicial conservado, azimuts + 200 gon, radios con signo cambiado y clotoides entrada ↔ salida; las alineaciones, en orden inverso con P1 ↔ P2, signo del radio, **A1 ↔ A2 intercambiados** (D-4) y Giratoria ↔ Retrogiratoria.
  - *Recortar*: elementos entre dos PK (cortando recta, arco y clotoide en el punto); la clotoide cortada conserva A y su radio en el corte; las alineaciones se **descartan** (D-5).
  - *Paralela a un eje*: vértices y bulges como el eje, desplazados por su normal.
- **RF-2, eje circular:** cuatro arcos de cuarto de vuelta desde el origen, R positivo a derechas (R negativo a izquierdas), PK inicial dado.
- **RF-3, entrada tabulada (`AxisEntryTable`):** filas con PK, X, Y, azimut, radio, parámetro y longitud; al cambiar un campo se recalcula el resto (clotoide: longitud = A²/R; el primer vértice pide todos los datos; borrar un vértice recalcula el eje); error «ERROR: P.K. repetido».
- **RF-4, dibujar punto a punto (`AxisDrawer`):** el eje crece por tramos (recta, curva por punto final, clotoide de entrada y de salida); *Verificar*, *Borrar* el último y *Terminar*.
- **RF-5, `.EJE` (`PlanAxis.ToNodes` y `AxisEje`):** si el eje empieza en una clotoide recortada, se escribe el arco de 1 m con el radio del corte (PK inicial − 1); el nodo final lleva la A y el radio del elemento original (D-5).
- **RF-6, Adaptar a Curva y Editar Vértice** (sin oráculo; manual y mensajes de `ejes.msg`): curva entre dos rectas con un radio (y clotoides con A de entrada y de salida), con «Insertada curva de radio %0.3lf» y «ERROR: No puede adaptarse a curva» por solape; editar la curva y las clotoides de un vértice con recálculo y control de solapes. Si el eje conserva alineaciones, se avisa de que se eliminan [MSG 29,1].

### CAD (`src/IMTerra`)
- **RF-7, órdenes** (sin cifras): `ITEJEDIBUJAR`, `ITEJEENTRADA` («Seleccione eje/Fichero/Nuevo:»), `ITEJECIRCULAR`, `ITEJEPARALELA`, `ITEJEBUSCAR`, `ITEJEPK`, `ITEJEINVERTIR`, `ITEJERECORTAR`, `ITEJECURVA` (Adaptar a Curva) e `ITEJEEDITAR` (Editar Vértice), con los textos de tcpMDT.
  - *Dibujar Eje*, *Entrada de Eje* y *Eje Circular* acaban en el cuadro con Nombre, P.K., Velocidad, Categoría, *Exportar a fichero* (la casilla *Acotar Eje* se habilitará con la 061).
  - *Invertir* y *Recortar* sobre un eje que viene de un fichero preguntan «¿Actualizar el fichero de Eje?» solo si el eje está enlazado; IM-Terra no enlaza ficheros (D-6): actualiza el dibujo y ofrece *Exportar*.
- **RF-8, *Buscar Eje…*:** cuadro «Localizar Eje» con la tabla, *Zoom al Eje* (selecciona y encuadra), *Zoom al P.K.* con *Radio del Zoom* y *Listar Eje…*.
- **RF-9, *Paralela*:** crea una polilínea en la capa del eje (no un eje) y permite pedir varias paralelas sin salir (D-3).
- **RF-10, *Dibujar como Eje Civil* (solo BricsCAD, `Platform/`):** una entidad `BsysCvDbAlignment` con el eje (D-7). En AutoCAD, «no aplicable».
- **RF-11, menú, cinta y ayuda:** las 10 entradas, botones, `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** el núcleo se prueba en `CoreTests` con los oráculos de §76; tolerancia de la 059 donde el cálculo sea iterativo (no lo es aquí: se compara a 1 mm).
- **RNF-2:** AutoCAD y BricsCAD con las fuentes compartidas; solo *Dibujar como Eje Civil* va en `Platform/`.

## Casos límite
- Designar una entidad que no es un eje: «La entidad no es un eje» [MSG 1,5].
- *Recortar* con PK fuera de rango o iguales: se dice y se vuelve a preguntar.
- *Paralela* con desplazamiento 0: error.
- *Entrada de Eje* con un solo vértice o con PK repetido: el mensaje de tcpMDT.

## Fuera de alcance
- *Acotar Eje*, *Borrar acotación*, *Rotular Alineaciones* y *Dibujar Diagrama Curvatura* (061).
- *Convertir Ejes*, *Distancias*, *Intersecciones*, *Visibilidad*, *Normativa* y *Revisar Eje* (062).
- Enlazar el dibujo con un `.EJE` (D-6).
- AutoCAD sin probar en vivo.

## Decisiones (aprobadas el 07/12/2026)
- **D-1, reparto:** 060 crear y editar; 061 acotar y rotular; 062 utilidades y comprobaciones.
- **D-2, nombres:** los de RF-7. *Adaptar a Recta* y *Adaptar a Clotoide* siguen en `ITEJERECTA` e `ITEJECLOTOIDE` (006).
- **D-3, paralela:** polilínea con los mismos vértices y bulges del eje, desplazados por la normal de cada vértice, como tcpMDT. *Alternativa:* offset geométrico exacto con tramos recortados, que difiere de tcpMDT en curvas que desaparecen.
- **D-4, *Invertir*:** intercambia también A1/A2 (como la 058, D-3) para que el bloque de alineaciones sea coherente; **diferencia declarada** con tcpMDT, que no lo hace.
- **D-5, *Recortar*:** al recortar se **descartan** las alineaciones (en tcpMDT quedan sin relación con el eje); el `.EJE` lleva el arco de 1 m y el nodo final con la A y el radio del original, como tcpMDT.
- **D-6, ficheros:** IM-Terra no mantiene el enlace dibujo ↔ `.EJE` de tcpMDT; ofrece *Exportar*.
- **D-7, Eje Civil:** se hace si la API de BricsCAD (Civil) permite crear `BsysCvDbAlignment` desde .NET; si no, se lanza el comando nativo de BricsCAD; y si tampoco, queda «en parte» con el motivo.
- **D-8, *Entrada de Eje*:** no se redondean las coordenadas a las tres cifras del cuadro (tcpMDT sí); **diferencia declarada**.
- **D-9, último nodo:** el del `.EJE` lleva siempre radio 0, como en *Dibujar Eje*; tcpMDT en *Entrada de Eje* y *Recortar* copia el radio del último tramo. **Diferencia declarada.**

## Criterios de finalización
1. **Pruebas del núcleo** con §76:
   - `Eje2.EJE` (recta + arco R 50) por *Dibujar*; `t04_entrada.EJE` por la tabla (a 1 mm, salvo el redondeo);
   - `Circ1.EJE` (4 arcos);
   - `paralela_mas20_vertices.txt` (195 vértices, 6 bulges) a 1 mm;
   - `t13` (PK + 1000), `t15` (nodos invertidos; bloque en orden inverso, con la diferencia de A1/A2 de D-4) y `t14`/`t14b` (nodos recortados, con el arco de 1 m y el nodo final).
2. **Las órdenes en BricsCAD V25:** sonda `ITPRUEBA060` y pasada en pantalla.
3. **Menú:** las 10 entradas cubiertas; el grupo *Ejes* con solo 061 y 062 por hacer. `CoreTests` sin fallos nuevos.
