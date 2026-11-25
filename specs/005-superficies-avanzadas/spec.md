# Spec 005 — Superficies avanzadas: roturas, contorno, islas, edición y escritura de `.SUP`

**Estado:** Hecha (20/11/2026)

## Contexto y objetivo
Hoy IM-Terra triangula con Delaunay libre: no respeta cunetas, cresteríos, pies de talud ni bordes de pista, no recorta el contorno ni excluye huecos, y la superficie no puede devolverse a tcpMDT. Esta spec añade al núcleo (`IMTerra.Core`, sin CAD) la **triangulación restringida** (líneas de rotura, contorno, islas), la **escritura del `.SUP` de tcpMDT 25** y la **edición básica** de la superficie, y los comandos de CAD que los usan.

Lo que ya se sabe de tcpMDT 25 (`Referencias\Analisis_tcp_MDT`: `formato_SUP.md`, `formato_ROT.md`, `Funciones_probadas.md` §2, §13, §20):
- **El `.SUP`** (cabecera de 208 bytes con tres ranuras de nombre, tabla de capas de rotura, vértices, aristas de 46 bytes con los triángulos antihorarios de cada lado y cola por vértice) está **deducido y verificado**: un `.SUP` regenerado con este diseño **lo abre tcpMDT 25** y da los mismos 178 triángulos, 101 vértices, áreas y perímetros que el original `[APP]`.
- **35 de los 36 `.SUP`** de los ejemplos se leen con `SupFile`; `Ejemplo14\MollinaEje2.SUP` falla.
- **Triangulación con roturas:** tcpMDT **no inserta vértice en los cruces** (los marca con *Detectar Cruces*), y al triangular con roturas cruzadas no avisa (185 triángulos frente a 178 sin rotura, en `prueba_rotura.SUP`).
- **Contorno** (*Hallar Contorno*): polilínea 3D cerrada con la envolvente de la triangulación; capa `CONTORNO`, **una sola** polilínea. **Islas:** polilíneas cerradas, capa `ISLAS`, varias.
- **Roturas:** polilíneas 2D (con o sin elevación) y 3D; la cota del vértice es la del punto topográfico coincidente a ≤ 0,001 m.
- **Comandos de edición de tcpMDT** (`Superficies.md`): Invertir Sentido, Insertar Línea, Borrar Líneas, Borrar Triángulo, Editar Vértice, Borrar Vértice, Incorporar Puntos/Polilíneas, Cambiar Cotas.

## Usuarios / actores
Topógrafos y técnicos que crean superficies a partir de puntos y líneas; quien necesita devolver el modelo a tcpMDT; el resto de funciones (cubicación, perfiles, ejes y plataformas) que consumen la superficie.

## Historias de usuario
- H1: Como técnico quiero que las líneas de rotura sean aristas de la triangulación para que el modelo respete cunetas, cresteríos y taludes.
- H2: Como técnico quiero un contorno exterior e islas para no triangular fuera del terreno ni sobre lagunas o edificios.
- H3: Como técnico quiero guardar la superficie como `.SUP` y abrirla en tcpMDT 25 para seguir trabajando allí.
- H4: Como técnico quiero abrir con IM-Terra los `.SUP` que ya tengo de tcpMDT y editarlos (borrar, mover o añadir vértices y líneas) sin volver a triangular todo.
- H5: Como técnico quiero obtener automáticamente el contorno de una superficie.
- H6: Como técnico quiero que me avise si las roturas se cruzan, quedan fuera del contorno o tienen cotas dudosas.

## Requisitos funcionales
**Fase A — Triangulación restringida y escritura**
- RF-1: CUANDO se indiquen líneas de rotura, EL SISTEMA triangulará (Delaunay restringida) de modo que **cada segmento de rotura sea una arista** del modelo.
- RF-2: SI dos segmentos de rotura se cruzan, ENTONCES EL SISTEMA insertará un vértice en la intersección, con la cota interpolada en cada rotura, dividirá ambos segmentos y **lo avisará** con su posición *(cota cuando las dos roturas difieren: ver dudas)*.
- RF-3: CUANDO se designe una polilínea cerrada como contorno, EL SISTEMA descartará los triángulos que queden fuera; si en la capa hay más de una polilínea de contorno, lo indicará y no calculará.
- RF-4: CUANDO se designen polilíneas cerradas como islas, EL SISTEMA descartará los triángulos que queden dentro de ellas (varias islas; las que se tocan se tratan como una).
- RF-5: EL SISTEMA admitirá como roturas polilíneas 2D con o sin elevación, polilíneas 3D y arcos (discretizados con una separación indicada), tomando la cota de cada vértice del punto topográfico coincidente a ≤ 0,001 m y, si no hay punto, de la elevación o de la Z de la propia polilínea.
- RF-6: CUANDO se pida incluir los vértices de las roturas 3D, EL SISTEMA los usará como vértices de la triangulación.
- RF-7: EL SISTEMA podrá usar curvas de nivel como roturas (con la opción de eliminar los triángulos planos que forman) y limitar los puntos a una ventana de actuación.
- RF-8: EL SISTEMA aplicará los filtros de tcpMDT: longitud mínima (descarta vértices más próximos) y longitud máxima (descarta triángulos exteriores con un lado mayor), indicando cuántos se descartan.
- RF-9: EL SISTEMA avisará de las roturas que quedan fuera del contorno, que no se apoyan en puntos, que tienen vértices con cota nula y de los puntos de cota cero, sin impedir el cálculo.
- RF-10: CUANDO se pida **hallar el contorno** de una superficie, EL SISTEMA devolverá la polilínea 3D cerrada con su envolvente.
- RF-11: CUANDO se pida guardar como `.SUP`, EL SISTEMA escribirá un fichero con el diseño verificado de tcpMDT 25 (cabecera con el nombre de la superficie, tabla de capas de rotura, vértices con su cota exacta, aristas con los triángulos de cada lado, indicador de arista de rotura y cola por vértice) que **tcpMDT 25 abre** y que da los mismos triángulos y vértices.
- RF-12: ANTES de escribir, EL SISTEMA comprobará la topología (relación de Euler `nA = nV + nT − 1`, triángulos antihorarios, vecinos coherentes) y **no escribirá un fichero inconsistente**.
- RF-13: EL SISTEMA no sobrescribirá un `.SUP` sin pedirlo, escribirá de forma atómica y devolverá un error claro (sin dejar ficheros a medias) si no puede.
- RF-14: EL SISTEMA leerá y reescribirá sin pérdida (mismos vértices, cotas y triángulos) los `.SUP` de los ejemplos de tcpMDT 25 *(el fichero `MollinaEje2.SUP`: ver dudas)*.
- RF-15: SI el fichero no es un `.SUP` válido o está truncado, ENTONCES EL SISTEMA lo indicará con el motivo y no devolverá una superficie parcial.

**Fase B — Edición básica**
- RF-16: EL SISTEMA podrá **invertir la diagonal** compartida por dos triángulos (si el cuadrilátero es convexo; si no, lo indicará).
- RF-17: EL SISTEMA podrá **insertar una línea** entre dos puntos (arista forzada): elimina las aristas que la cortan y retriangula el entorno.
- RF-18: EL SISTEMA podrá **borrar un triángulo** y **borrar líneas** (triángulos por sus lados) dejando una superficie válida.
- RF-19: EL SISTEMA podrá **editar un vértice** (cota y/o XY, con la opción de bloquear la cota; cambiar XY equivale a quitar el vértice y crear otro) y **borrar un vértice** retriangulando su entorno.
- RF-20: EL SISTEMA podrá **incorporar puntos** (con la cota de la superficie o con la suya) y **polilíneas como roturas** sin reconstruir toda la superficie.
- RF-21: EL SISTEMA podrá **cambiar las cotas** de todos los vértices con un incremento.
- RF-22: DESPUÉS de cada edición, EL SISTEMA mantendrá una superficie válida (relación de Euler y triángulos antihorarios) y permitirá deshacerla.

**Comandos de CAD**
- RF-23: EL SISTEMA ampliará el comando de crear superficie con las opciones de roturas (capas), contorno, islas, filtros y ventana, con un diálogo con vista previa y una sola fuente para AutoCAD y BricsCAD.
- RF-24: EL SISTEMA ofrecerá comandos para guardar la superficie como `.SUP`, hallar el contorno y la edición básica de la fase B.
- RF-25: MIENTRAS se triangula, EL SISTEMA mostrará el progreso y permitirá cancelar.

## Requisitos no funcionales
- Triangular 200 000 puntos con roturas en menos de 30 s en un equipo de oficina.
- Núcleo sin CAD (principio 2), net46 y net8.0, sin `ValueTuple`, sin dependencias nuevas; resultados reproducibles (mismo orden de vértices y aristas para los mismos datos).
- No se suben a Git dibujos ni `.SUP` de tcpMDT: las pruebas leen los ejemplos de una carpeta externa (`ITCP_EJEMPLOS25`).

## Casos límite
Roturas coincidentes con el contorno; roturas con vértices duplicados; roturas que cruzan varias veces; islas que se tocan o que tocan el contorno; roturas sin cota (Z = 0); puntos exactamente sobre una rotura; puntos colineales o coincidentes; contorno que deja fuera todos los puntos; isla que contiene toda la nube; superficies con huecos y varias componentes conexas; coordenadas UTM grandes; vértice borrado que deja una isla de triángulos; edición que deja una superficie sin triángulos.

## Fuera de alcance
Nubes de puntos (LAS/LAZ) y GeoTIFF como entrada; movimientos de tierras, fusión de superficies, geotecnia, vaciado por áreas y caída de gota; *Rellenar Huecos*; escritura de `.SUP` de tcpMDT 7.5; los modos de representación de tcpMDT (se usa el dibujo de IM-Terra); edición gráfica interactiva de aristas más allá de los comandos de la fase B.

## Criterios de finalización
1. **Roturas, contorno e islas** con pruebas sintéticas en `CoreTests`: cada segmento de rotura es arista; cruces con vértice insertado y aviso; contorno e islas descartan sus triángulos.
2. **Ejemplos de tcpMDT 25:** los 101 puntos de `prueba_puntos` dan **178 triángulos** (Delaunay libre); con las dos roturas de `prueba_rotura` los segmentos son aristas; el contorno de 19 vértices coincide con el de *Hallar Contorno*.
3. **Escritura:** los `.SUP` leídos de `C:\MDT25_Ejemplos` y reescritos se releen con los mismos vértices, cotas y triángulos; **un `.SUP` escrito por IM-Terra se abre en tcpMDT 25** y *Información* da el mismo nº de triángulos y vértices, perímetros y áreas (comprobación en BricsCAD V25).
4. **Edición:** tras cada operación de la fase B, la superficie cumple Euler y orientación; pruebas con casos del borde y con una superficie de ejemplo.
5. **Rendimiento:** 200 000 puntos con roturas en menos de 30 s (`CoreTests`).
6. **CAD:** comandos probados en BricsCAD V25 con `prueba_*`/`Ejemplo03`; los prueba Álvaro en AutoCAD; README e `ITAYUDA` actualizados.

## Dudas abiertas
- [NECESITA ACLARACIÓN: cota del vértice insertado en el cruce de dos roturas cuando sus cotas interpoladas difieren (tcpMDT marca el cruce a cota 0). ¿Media, la de la rotura que se dibujó antes, o avisar y pedir cuál?]
- [NECESITA ACLARACIÓN: indicadores de arista de **contorno e islas** y efecto de ambos en la cabecera del `.SUP`; se miden en tcpMDT al guardar una superficie con contorno e islas antes del plan.]
- [NECESITA ACLARACIÓN: `MollinaEje2.SUP` (1,7 MB) no se lee: ¿variante de la estructura que hay que entender, o se acepta como no soportado con un error claro?]
- [NECESITA ACLARACIÓN: los vértices de contorno e islas, ¿deben coincidir con puntos del dibujo (como exige tcpMDT: «Faltan puntos en algún vértice de una isla») o IM-Terra puede interpolarles la cota?]
- [NECESITA ACLARACIÓN: longitud máxima por defecto (50 m en tcpMDT) y si se activa con contorno.]
- [NECESITA ACLARACIÓN: nombres de los comandos nuevos (propuesta: ampliar `ITSUPCREAR`; `ITSUPGUARDAR`, `ITSUPCONTORNO`, `ITSUPEDITAR`).]
- [NECESITA ACLARACIÓN: ¿qué capa o dibujo se usa para recuperar una superficie `.SUP` con capas de rotura en el CAD (solo la tabla de nombres, o también dibujar las roturas)?]
