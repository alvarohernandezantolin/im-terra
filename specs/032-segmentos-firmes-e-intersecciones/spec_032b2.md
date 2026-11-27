# Spec interna 032b2 — Mediciones de Firmes y dibujo de las capas de firme

**Estado:** Aprobada (26/11/2026) · **Fase:** E2 · **Depende de:** 032b1 (capas, `PavementGeometry`, `PavementMeasure`, `PavementSegment`), 032a (`.ITSEG`), 034b (`CrossDrawer`, `ITTRADIBUJAR`), 009/016 (`ListingTable`) · **Estimación:** M (3-4 días)

## Contexto y objetivo
La 032b1 mide las capas de firme (superficie y volumen por PK). Faltan dos funciones de tcpMDT que la spec 032b dejó para esta parte (RF-8 y RF-10): el listado **«Mediciones de Firmes»** (longitudes de bandas, superficies de calzada y arcén y volumen de firme por PK) y el **dibujo de las capas** en los perfiles transversales. El Paso 0 de esta parte (`Funciones_probadas.md` §50) da un oráculo completo del dibujo y un oráculo parcial del listado.

## Lo observado y lo que se sabe
- **[APP §49.2] Dibujo de capas (ya observado):** dos líneas de capa por perfil en la capa `CAPASFIRME`, partidas en el eje, en los bordes de la plataforma y en la prolongación del talud; el volcado `dib_capas_ej10.csv` (24 líneas, 3 perfiles) es el oráculo y `PavementGeometry` ya reproduce sus líneas a 1 mm.
- **[APP §50] Mediciones de Firmes (Ejemplo10):** cuadro con solo PK inicial y final; listado con las columnas `PK, L.B.I.I., L.B.I.D., L.B.E.I., L.B.E.D., S.CALZADA, S.ARCÉN I., S.ARCÉN D., VOL.FIRME` y una tabla de TOTALES. **Dos filas por PK**: la del PK con el valor del tramo hasta el PK siguiente y otra sin PK con el acumulado. **S.CALZADA del tramo = ancho de la plataforma en la cabeza del firme × distancia al PK siguiente** (20,9719 × 5 = 104,859; total 10 634,136). **Último tramo:** las celdas de superficie salen vacías aunque el acumulado las cuenta. **VOL.FIRME = 13,2504 m² × distancia** (total 6718,818); **no coincide** con la suma de las capas (14,724 m²; ver D-2).
- **[APP §50] Sin observar:** las bandas y los arcenes (la sección de Ejemplo10 no tiene arcenes: valen 0) y refuerzos; `Solera.SEG` no abre la ventana del listado.
- **[REF Manual de Referencia, «Mediciones de Firmes»]** define: **LBI** longitud de las líneas de los extremos de mediana entre dos PK; **LBEI/LBED** longitud de la línea de separación calzada–arcén a izquierda y derecha; **Sup.Cal.** superficie de calzadas izquierda y derecha más arcenes interiores; **Sup.Ar.I./D.** superficie del arcén exterior; **Vol. Firme** volumen de firme entre dos PK; **refuerzos** (S.Ref., Vol.Ref.) solo si el firme tiene zona de refuerzo.
- **[CÓDIGO] Ya existe:** `PavementGeometry`, `PavementMeasure.PkList`, `PavementSegment.Pks`, `ListingTable`, `ListingCsv/ListingText`, `CrossDrawer` y `ITTRADIBUJAR` (034b) con su cuadro, `SectionSolver.Platform`.

## Requisitos funcionales
### Núcleo
- RF-1: EL SISTEMA calculará, para una lista de PK de un segmento, la tabla de **Mediciones de Firmes**: por tramo (PK → PK siguiente) la longitud de cada banda, las superficies de calzada y de arcén izquierdo y derecho y el volumen de firme, con el acumulado y los totales [APP §50; REF].
- RF-2: LA SUPERFICIE de calzada del tramo será **ancho horizontal de la plataforma en la cabeza del firme × distancia al PK siguiente** y el último PK no tendrá tramo; el acumulado del último tramo incluirá su valor aunque la celda del tramo se deje vacía como en tcpMDT [APP §50].
- RF-3: LAS BANDAS y los arcenes seguirán la definición del manual: LBEI/LBED = longitud de la línea de separación entre el último carril y el arcén de cada lado; LBI = longitud de las líneas de los extremos de mediana; Sup.Ar. = superficie del arcén exterior; **sin oráculo** (valen 0 en Ejemplo10) [REF; D-3].
- RF-4: EL VOLUMEN de firme del tramo será la **suma de las superficies de las capas × distancia** (D-2); si la sección no tiene capas, **espesor del firme × ancho con talud** (la sección del firme completo).
- RF-4b (27/11/2026): EL VOLUMEN de firme del listado se multiplicará por un **factor de volumen** configurable (1 por defecto, sin efecto); con **0,9** reproduce el de tcpMDT en Ejemplo10 (13,2504 ≈ 0,9 × 14,724) [APP §50, §53; D-5].
- RF-5: EL LISTADO tendrá las filas de tramo y de acumulado de tcpMDT, la tabla de TOTALES y salida en texto, CSV y `ListingTable`.
### Dibujo
- RF-6: `ITTRADIBUJAR` tendrá la opción **«Dibujar capas de firme»** (con un segmento `.ITSEG` cuya sección tenga capas): añadirá a cada perfil las líneas de separación entre capas, en la capa `CAPASFIRME`, partidas en el eje, en los bordes de cada vector y en la prolongación del talud, en las coordenadas del perfil dibujado, y coincidirán con el volcado de tcpMDT a 1 cm [APP §49.2].
### CAD
- RF-7: EL SISTEMA ofrecerá el comando **`ITFIRMEMEDICIONES`** (segmento, PK inicial y final, intervalo y singulares como en `ITFIRMEMEDIR`; salida en pantalla, texto o CSV) con vista previa.
- RF-8: Panel, `ITAYUDA`, README, `MenuTests` y la sonda `ITPRUEBAFIRME` ampliada.

## Requisitos no funcionales
- RNF-1: Sin dependencias nuevas; formatos de fichero sin cambios; sección `Firmes` de `config.xml` ampliada solo con campos nuevos.
- RNF-2: 10 000 PK en ≤ 5 s.

## Criterios de aceptación y pruebas
1. **Oráculos:** `med_firmes_ej10.txt` (tramo y acumulado de calzada a 1 mm en los 116 PK; último tramo; volumen de firme comparado con la diferencia declarada del 10 %) y `dib_capas_ej10.csv` (líneas de los tres perfiles a 1 cm).
2. **Propiedades:** suma de tramos = acumulado final; con talud 0 el firme completo es un rectángulo; sin arcenes las bandas y la superficie de arcén valen 0.
3. **Sin oráculo:** bandas y arcenes con una sección construida con arcén y mediana.
4. **BricsCAD V25:** sonda con el listado y el dibujo; AutoCAD sin probar.

## Decisiones tomadas
- **D-1 (partes):** 032b2 cubre Mediciones de Firmes y el dibujo de capas; «Dibujar Texturas», refuerzos y «Considerar Estructuras» quedan fuera.
- **D-2 (volumen de firme, 26/11/2026):** suma de las capas × distancia, igual que `ITFIRMEMEDIR`; **diferencia declarada** con tcpMDT (≈ 10 % en Ejemplo10, 13,2504 m² frente a 14,724 m²).
- **D-5 (factor de volumen, 27/11/2026, de Samuel «corregir 032b2»):** la diferencia del 10 % de D-2 es un factor: al deducir las áreas de la 038 (`Funciones_probadas.md` §53) salió que tcpMDT multiplica por 0,9 (factor de terraplén de su configuración). IM-Terra lo hace **opción** (`Factor de volumen`, 1 por defecto) y no lo fija en el código; con 0,9 el volumen cuadra con el listado (≤ 0,01 %).
- **D-3 (bandas, 26/11/2026):** se implementan según el manual, sin oráculo, con reserva declarada.
- **D-4 (oráculo):** el listado de Ejemplo10 se exportó con el control de la ventana de tcpMDT concedido por Samuel; `Solera.SEG` no abre la ventana.

## Dudas abiertas
1. ~~VOL.FIRME de tcpMDT sin explicar~~ **Resuelta el 27/11/2026 (D-5):** factor 0,9; queda por saber de dónde sale en tcpMDT (configuración de volúmenes) y si afecta también al resto de volúmenes.
2. **Bandas y arcenes** sin observar; falta un `.SEG` con arcenes que abra el listado (probar con otro ejemplo, p. ej. de MDT 25).
3. **Dibujo de capas con peralte o arcén:** el oráculo es plano y sin arcén; la regla de las capas paralelas a cada vector no se ha observado.
4. **Último tramo vacío:** ¿error de tcpMDT o regla (último tramo sin superficies)? Se reproduce igual y se declara.

## Fuera de alcance
Refuerzos (S.Ref., Vol.Ref.), «Dibujar Texturas», «Considerar Estructuras», «Vectores auxiliares», «Mediciones de Plataforma/Transversales/Taludes» (listados vecinos sin spec), unidades de obra (032c), intersecciones (032d).
