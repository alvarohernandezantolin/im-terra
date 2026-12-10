# Plan 062c — Ejes ▸ Convertir Ejes y Revisar Eje

**Spec:** `spec_062c.md` (aprobada el 10/12/2026, «Sí, apruebo»; D-5 a D-7 como se proponen) · **Estado:** aprobado (10/12/2026, «Sí, apruebo»; P-1 a P-6 como se proponen); hecho con reservas (10/12/2026) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **`EjeFile` / `EjeDocument` / `EjeElement` (020):** nodos del `.EJE` (PK, X, Y, acimut, A, R), cabecera (`Norm`, `Speed`, `Extra`) y bloque de alineaciones; `ToText` con el formato de tcpMDT 25.
- **`AxisEje` (006a, 057):** `FromDocument` (nodos → `PlanAxis`, con clotoides de entrada, de salida y entre radios; avisos si un nodo no casa) y `ToDocument` (eje → nodos + cabecera `* <categoría> <velocidad> 0` + alineaciones).
- **`PlanAxis` / `AxisElement`:** `ToNodes`, `PointAt`, `EndPoint`, `RadiusAt`, centro de los arcos, puntos y tangentes de la clotoide (`Clothoid`).
- **`AxisEdit` (060):** `Reverse` y `ShiftPk`.
- **`AxisEntryTable` + `AxisEntryForm` (060):** tabla de nodos (Alin, P.K., X, Y, Azimut, Radio, Param., Longitud), Velocidad y «Fichero Instruccion», botones Borrar/Aceptar/Anular.
- **`ITEJEENTRADA` (`AxisCreateCommands.cs`):** «Seleccione eje/Fichero/Nuevo», `LoadAxis`, `AskSavePath`, `RunEntry` (actualiza el eje del dibujo o crea uno nuevo y escribe el `.EJE`).
- **`ITEJEIMPORTAR` (`AxisCommands.RunImport`):** dibuja un `.EJE` como eje con sus opciones (`Cfg.Import`), que es lo que pide D-7.
- **Pruebas:** `Pruebas25Dir` (`ITCP_PRUEBAS25`) apunta a `_pruebas\`; los oráculos de la 062c están en `ITCP_PRUEBAS25\ejes_062c\` y no se copian al repo (RNF-2), como en la 062b.

## Las dudas de la spec, resueltas con los oráculos
- **P-1, Tritón (`c05`), resuelta:**
  - **`R`:** fila del **centro** (Y, X) y, en el campo del PK, el **ángulo central** de la curva en **grados sexagesimales empaquetados D.MMSSs** (20.5856201… = 20°58'56,20"; Δ = L/|R| = 20,98228° ✓ en las seis curvas), **positivo a izquierdas** (R del `.EJE` < 0) y negativo a derechas; 16 decimales.
  - **`SP`:** fila del **final** de la clotoide con tres valores:
    - el radio de ese final (|R|; «-0.00000» si acaba en recta);
    - la **dirección de la tangente al inicio** de la clotoide en **radianes, ángulo matemático** (desde el Este, antihorario, en [0, 2π)): 0.35133392 = 90° − 77,63339 gon ✓ en las cuatro;
    - el sentido: **1.0 a izquierdas, -1.0 a derechas**.
  - **Resto de filas:** `PC` al inicio de cada curva, `PT` al final, `L` al final de cada recta y `0,0,L,0,0` de cierre; PK con 4 decimales y coordenadas con 6.
- **P-2, Clip PLT (`c02`), resuelta:** cada fila lleva el radio y la A del elemento que **acaba** en ella (la primera, 0 y 0). Una clotoide que acaba en recta escribe el radio «-0.000000», como en los tres casos de `c02`. Ojo: .NET Framework lee «-0.0» como +0, así que la regla va por el tipo de elemento y no por el signo leído.
- **P-3, cabecera, resuelta:** el último campo es el `Extra` de `EjeFile`. Vale 0 en todos los ficheros de tcpMDT y `AxisEje.ToDocument` ya escribe 0. La categoría «Carretera general» de tcpMDT se escribe «Generica» (`AxisEje.DefaultCategory`). Su significado sigue sin constar y se conserva.

## Cambios en el núcleo (`src/IMTerra.Core/Axis/Convert/`, nuevo)
- **`AxisFormat` (RF-1):** enumeración de los 6 formatos con su nombre (el de la lista de tcpMDT), extensión (`.xml`, `.asc`, `.asc`, `.TGH`, `.CL`, `.ODB`) y filtro del selector de ficheros.
- **`AxisConverter` (RF-1, RF-4):**
  - `Write(EjeDocument doc, AxisFormat f, string path)`: los nodos pasan a `PlanAxis` con `AxisEje.FromDocument`, para tener centros, tangentes y puntos de clotoide, y el escritor del formato usa a la vez los nodos y el eje.
  - `Read(string path, AxisFormat f, int alignment) → EjeDocument`: solo los nodos; la cabecera la pone quien llama (D-6).
  - Escritura atómica y sin sobrescribir salvo que se pida, como `RoadText.WriteNew`.
  - Errores con la línea, mediante `RoadFormatException`.
- **Un escritor y un lector por formato (RF-2, RF-3), cada uno en su clase:**
  - **`LandXmlAxis`:**
    - **Escritor:** `Alignments/Alignment/CoordGeom` con `Line`, `Curve` y `Spiral` como `c01`: Y antes que X, 6 decimales en coordenadas y 8 en direcciones (gon), `chord`, `tanLong`, `tanShort` y PI de la clotoide. Una clotoide entre dos radios se escribe con `radiusStart` y `radiusEnd` finitos.
    - **Lector:** lee el XML con `System.Xml`, ya disponible en net46/net8, sin dependencias nuevas.
      - Acepta `Alignment` dentro o fuera de `Alignments`, como el del editor `e02`.
      - Las direcciones **se calculan con la geometría** (Start, End, Center y PI) y no con `dir`/`dirStart`, que cada programa refiere a su manera (`e02` usa otro origen).
      - `staStart` da el PK. Rechaza con un mensaje unas unidades que no sean metros y una `Spiral` que no sea `clothoid`.
      - `AlignmentNames(path)` da la lista para elegir.
  - **`ClipPltAxis`:** `*PLT1`, el nombre y una fila por nodo «PK, X, Y, acimut, R, A» con el ancho fijo de `c02`. Al leer, el radio y la A de cada fila van al nodo anterior.
  - **`InroadsAxis`:**
    - **Escritor:** cabecera `*Alineación:<ruta del fichero>`, `*` y `{ TYPE …`, y filas LIN/SPI/CIR con la estación «0+000.000», como `c03`. **D-4:** una curva en el PK 0 se escribe CIR. El texto va en Windows-1252, porque tcpMDT escribe «ó» con el byte 0xF3.
    - **Lector, D-4:** A = √(L·R), con R el radio de la curva contigua (o √(L·R1·R2/|R1−R2|) entre dos radios), en lugar de poner la longitud.
  - **`TopographAxis`:**
    - **Escritor:** «TIPO código PK X Y acimut longitud radio 0 A», como `c04`, con última fila `LIN 0`.
    - **Códigos observados:** 1 recta, 3 curva a derechas, 6 curva a izquierdas, 4 clotoide de salida a derechas, 5 de entrada a izquierdas, 7 de salida a izquierdas. **El 2 (entrada a derechas) se supone** por la serie, salvo que el Paso 0 bis lo vea (P-1 del plan).
    - **D-4:** una curva en el PK 0 se escribe ARC y la vuelta no pierde ese tramo.
  - **`TritonAxis`:** las reglas de P-1. El lector usa los puntos (PC, PT, centro y final de la clotoide) y la A sale de la longitud y el radio; los dos valores angulares solo se comprueban.
  - **`FerrovialAxis`:** CSV «PK,X,Y,acimut,R inicial,A,R final,tipo», con 4 decimales y el acimut con 5, como `c06`. En `rect` los ceros se escriben «0»; en `clot`, el radio de la recta, «0.0000».
- **Bloque de alineaciones (RF-4, D-4):** al convertir un `.EJE` a `.EJE` pasando por otro formato no hay dónde guardarlo. Solo se conserva en *Revisar Eje* cuando no se tocan los nodos (P-3 del plan).

## CAD (`src/IMTerra`)
- **`Commands/AxisConvertCommands.cs` (nuevo, RF-5): `ITEJECONVERTIR`.**
  - **`UI/AxisConvertForm.cs`:** el cuadro con las dos listas y los dos botones, como §80.2, y *Anular*.
  - **Desde MDT:**
    - «Seleccione eje/Fichero:» (`LoadAxis` o un `.EJE` con el selector).
    - El fichero de salida, con la extensión del formato; si ya existe, el selector pregunta.
    - `AxisConverter.Write` y el mensaje «Eje … escrito en … (formato)».
  - **A MDT:**
    - El fichero de origen y, si es LandXML con varias alineaciones, la lista para elegir.
    - El `.EJE` de destino.
    - «Velocidad <80>:» y «Categoría <Generica>:» (D-6; lo último va en `AxisUtilSettings`).
    - Se escribe el `.EJE` y se dibuja con `AxisCommands.RunImport` (D-7).
- **`ITEJEREVISAR` (RF-6), en `AxisCreateCommands.cs`, junto a `ITEJEENTRADA`, compartiendo su código:**
  - «Seleccione eje/Fichero:». Con *Fichero*, el selector abre `.EJE` y LandXML (`*.EJE;*.xml`).
  - Abre `AxisEntryForm`. Al aceptar:
    - **eje del dibujo:** `RunEntry`, como `ITEJEENTRADA`;
    - **fichero:** `SaveFileDialog` con `.EJE` o LandXML, y se escribe con `EjeFile` o `LandXmlAxis`. No se dibuja nada, como el editor de tcpMDT.
- **`AxisEntryForm`: tres botones nuevos (RF-6), también en *Entrada de Eje*.** Lo que hacen se pone en `AxisEntryTable`, en el núcleo, para poder probarlo:
  - **Insertar…:** añade un tramo al final con el radio, A y longitud pedidos en un cuadro pequeño (`AxisEntryTable.Append`).
  - **Desplazar P.K.…:** pide el nuevo PK inicial (`AxisEntryTable.ShiftPk`, con `AxisEdit.ShiftPk`).
  - **Invertir:** `AxisEntryTable.Reverse`, con `AxisEdit.Reverse` y la tabla rehecha con `FromNodes`.
- **Menú, cinta y ayuda (RF-7):**
  - `MdtMenuData`: *Convertir Ejes…* → `ITEJECONVERTIR` y *Revisar Eje…* → `ITEJEREVISAR`.
  - `CommandTable`: «Convertir ejes», 5.º botón de «Utilidades de ejes»; «Revisar eje», tras «Entrada de eje» en «Crear y editar ejes».
  - `Plugin.cs` (`ITAYUDA`), README y `MenuTests`.
- **Sonda `ITPRUEBA062C`** en `Cad/AxisConvertProbe.cs`:
  - convierte `Eje1.EJE` a los 6 formatos y vuelve a `.EJE` con la rutina de la orden, y compara con el núcleo;
  - convierte a LandXML un eje del dibujo;
  - prueba *Revisar Eje* sin ventana (tabla → Invertir → Desplazar → nodos esperados);
  - dibuja el eje de un `.asc` de Inroads (D-7).

## Pruebas (`tests/CoreTests/Ejes062cTests.cs`, primero)
- **Escritores contra `c01` a `c06`** (criterio 1):
  - comparación **línea a línea y campo a campo**: los textos y las etiquetas iguales, y los números a ±1 en el último decimal escrito;
  - tcpMDT da centros distintos en 1e-6 entre `c01` y `c05`, así que el byte a byte no es posible;
  - el LandXML se compara como XML (elementos, atributos y orden), sin `date` ni `time`;
  - excepciones declaradas en la prueba:
    - `Application` dice IM-Terra (P-4 del plan);
    - D-4: la primera curva es CIR/ARC en `c03`/`c04`, así que esas dos filas se comparan con los valores esperados escritos en la prueba;
    - Tritón: el ángulo de `R` a 1e-6.
- **Lectores** (criterio 2): leer `c01` a `c06` da los 14 nodos de `Eje1.EJE`, con PK, X e Y a la precisión del formato y acimut, R y A con su tolerancia. En Topograph y en Inroads son 14 nodos y no 13 (D-4).
- **Vueltas contra `r01` a `r05`:** nuestro `.EJE` desde cada `cNN` se compara con `rNN`:
  - igual en `r01`, `r02` y `r05`;
  - en `r03` (Inroads) solo cambia la A: 77,892 en lugar de 63,865 (D-4);
  - `r04` (Topograph) tiene 13 nodos y el nuestro 14, con el primer tramo como en `Eje1` (D-4).
- **Ida y vuelta propia (RF-4):** `Eje1`, `Solera.EJE`, `N4_clotmin` y `N5_vertice` (062b) y un eje con ovoide hecho en la prueba. Se escribe en cada formato, se lee y salen los mismos nodos a la precisión del formato.
- **LandXML ajeno:** `e02_editor_landxml.xml` (sin `Alignments`, otra referencia de direcciones) da los nodos de `Eje1`. También se prueban un fichero con dos alineaciones, uno con `staStart` 100, una `Spiral` `cubic` (rechazo) y unidades en pies (rechazo).
- **Casos límite (spec):** eje que empieza en clotoide, eje de un tramo, fichero vacío (mensaje con la línea) y destino existente sin `overwrite` (excepción).
- **`AxisEntryTable`:** `Append`, `ShiftPk` y `Reverse` sobre `Eje1` (nodos iguales a los de `AxisEdit`).
- **`MenuTests`:** dos entradas cubiertas y dos botones más.

## Riesgos
- **Casos sin oráculo:** eje que empieza en recta, clotoide de entrada a derechas (código 2 de Topograph), clotoide entre radios y curvas contiguas. Los cubre el Paso 0 bis (P-1); sin él quedan como hipótesis declaradas.
- **LandXML de otros programas:** solo se ha visto el de tcpMDT y el de su editor. Civil 3D o Istram pueden traer `Spiral` con otros atributos, `staStart` con ecuaciones de estación o `PI` sin `Center`. Se leen solo `Line`, `Curve` y `Spiral clothoid` con Start/End/Center/PI, y lo demás se rechaza con un mensaje.
- **Precisión:** los formatos de 3 o 4 decimales (Inroads, Topograph, Ferrovial) no devuelven el eje exacto. La A se recalcula y los nodos pueden no casar a 1 mm, lo que `AxisEje.FromDocument` avisa. Se declara la precisión de cada formato en la ayuda.

## Decisiones del plan (aprobadas el 10/12/2026)
- **P-1, Paso 0 bis corto (unos 20 min en pantalla, con tu «Ya puedes»):**
  - pasar `Solera.EJE` (empieza en recta, curvas contiguas, sin cabecera) y `N4_clotmin.EJE` (clotoides de entrada a derechas e izquierdas) a los 6 formatos con tcpMDT;
  - volver a `.EJE` desde Topograph y Tritón;
  - así quedan resueltos el código 2 de Topograph, la primera fila de Tritón y de Inroads cuando el eje empieza en recta, y cómo escriben todos dos curvas contiguas.

  *Alternativa:* implementar con las hipótesis y declararlas.
- **P-2, carpeta `Axis/Convert/`** en el núcleo: una clase por formato, con escritor y lector, y `AxisConverter` como fachada. Nada de CAD; `System.Xml` ya está en net46/net8, así que no hay dependencias nuevas.
- **P-3, alineaciones en *Revisar Eje*:**
  - si el `.EJE` o el eje del dibujo tiene alineaciones y se cambia algún nodo, se avisa antes de guardar, como en `ITEJEENTRADA`, y se pierden;
  - si no se toca nada, se guardan.

  *Alternativa:* el aviso de `ITEJEENTRADA` al abrir, siempre.
- **P-4, LandXML con nuestro nombre:** `Application name="IM-Terra"` con su versión y fabricante INGEMISUR, `Project name="Proyecto"` y la fecha y hora reales. No escribimos «MDT/Aplitop» porque no somos ellos; ningún lector conocido usa ese campo.
- **P-5, *Insertar* en la tabla:** tramo al final, con el cuadro «Radio / Parámetro / Longitud» y los valores del último tramo, como el panel del editor de tcpMDT. Insertar en medio no se hace: rompe los nodos siguientes.
- **P-6, nombre del eje en los formatos que lo llevan** (LandXML, Clip, Inroads): el nombre del fichero de salida sin extensión, como tcpMDT.
