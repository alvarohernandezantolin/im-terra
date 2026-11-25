# Spec interna 028 — Peraltes y sobreanchos: ficheros `.PER` y `.SOB`, edición y generación desde el eje

**Estado:** Hecha con reservas (23/11/2026) · **Fase:** E2 · **Depende de:** 006 (eje, hecha), 020 (lectura de `.PER` y `.SOB`, hecha), 007 (usa el peralte y el sobreancho, hecha) · **Estimación:** 12-20 días · **Referencia de Álvaro:** no existe.

## Contexto y objetivo
Hoy IM-Terra **lee** `.PER` y `.SOB` (020) y los usa en las secciones (007), pero no puede **crearlos ni editarlos**: hay que traerlos de tcpMDT. Esta función añade su escritura, su listado y edición, y la **generación desde un eje** (peralte por tablas de radio y velocidad; sobreancho por tabla de vehículo), reproduciendo los ficheros que genera tcpMDT 25 con `Solera.EJE`.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\03_Modulos\Peraltes_y_sobreanchos.md`, `04_Formatos_y_configuracion\formato_PER.md` y `06_Observaciones_en_vivo\Funciones_probadas.md` **§14 y §35**.
- **[APP §14] Oráculos completos:** `Solera.EJE` + (80 km/h, «Carretera general», bombeo 2 %) → `solera.PER` (39 filas, **idéntico byte a byte** al de Aplitop); `Solera.EJE` + (80 km/h, «España: Turismo») → `Solera.SOB` (16 filas, idéntico byte a byte); «Camión articulado» da los mismos tramos con valores ≈ 11,9 veces mayores.
- **[EJEMPLO] Formato:** `.PER` = `%8.3f %6.3f %6.3f` + ` B` opcional; `.SOB` = `%9.3f %6.3f %6.3f`; CRLF, sin cabecera. Signo: positivo = el lado sube al alejarse del eje; la `B` marca los vértices de bombeo.
- **[EJEMPLO] Tablas de peraltes** (`Config\es\peraltes\*.dat`): filas «velocidad · radio · peralte» y parámetros `@PeralteBombeo`, `@IncL0`, `@LongMinBombeo`, `@LongMinMaxPer`, `@LongTransicionEntrada`, `@LongTransicionSalida` (`Generica.dat`; las ES-31IC no los traen). La de Solera es `Generica` («Carretera general»).
- **[EJEMPLO, análisis propio §35] Sobreancho de Solera:** el sobreancho pleno de cada curva es función del radio (R 85 → 0,135; R 80 → 0,140; R 35 → 0,335; R 25 → 0,460; R ≥ 250 → 0); se alcanza a 7,5 m (25 % de 30 m) del inicio de la curva y se mantiene hasta 7,5 m antes de su final; fuera de la curva baja linealmente a 0 en 30 m; cuando dos rampas se solapan (curvas R 85 y R 80, recta de 25 m) el valor es la **intersección de las dos rectas** (0,046 en PK 123,385, verificado). Coinciden `Radio máximo` 250 m, `Longitud mínima de transición` 30 m y `Porcentaje máximo en curva` 25 % de la configuración de tcpMDT.
- **[EJEMPLO, análisis propio §35] Peralte de Solera:** el diagrama pasa de bombeo a 0 % y de 0 % al bombeo contrario en tramos de `IncL0` = 8 m (PK 3,318 → 11,318 → 19,318, hasta 4,07 % en 22,088 en la curva R 1000), el peralte pleno depende del radio (R 1000 → 4,07; R 500 → 6,32; R ≤ 100 → 7), la salida es más corta que la entrada y entre curvas próximas los tramos se acortan (efecto de `LongMinBombeo`/`LongMinMaxPer`). **No se ha deducido aún la regla exacta** de las longitudes de transición (`B/P*L`, `400*P`); es el punto más incierto (V-11).
- **No observado:** las tablas de sobreancho de cada vehículo (hay que leerlas en el cuadro *Tabla de Sobreanchos* de tcpMDT), otras normativas, el significado exacto de la marca `B` y de las casillas de los parámetros, *Generar Peraltes a partir de Transversales/Dibujo*, *Revisar* e *Importar*.

## Usuarios
Ingenieros de diseño de pistas y viales que necesitan peraltes y sobreanchos de un eje nuevo (o editar los existentes) sin pasar por tcpMDT, y alimentar con ellos las secciones de proyecto (007).

## Historias
- H1: Como ingeniero quiero **generar el `.PER`** de un eje con una tabla de peraltes, la velocidad y el bombeo, y ver el diagrama.
- H2: Como ingeniero quiero **generar el `.SOB`** de un eje para un vehículo y una velocidad.
- H3: Como ingeniero quiero **listar y editar** un `.PER` o `.SOB` (insertar, borrar, cambiar valores, desplazar PK) y **invertir** el peralte.
- H4: Como ingeniero quiero que las **secciones (007)** usen directamente el fichero generado y que el resultado se pueda abrir en tcpMDT.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Road/` y `Section/`, sin CAD)**
- RF-1: EL SISTEMA escribirá `.PER` y `.SOB` con el formato de tcpMDT (RF de formato arriba); **leer y escribir** cada ejemplo (6 `.PER`, 5 `.SOB`) devolverá el mismo fichero byte a byte [EJEMPLO].
- RF-2: EL SISTEMA interpolará peralte y sobreancho en un PK (lineal; fuera del rango el criterio de la 007) y producirá un **listado** por intervalo, por PK sueltos o de todos los vértices [REF p.439-440, 454].
- RF-3: EL SISTEMA editará un `.PER` o `.SOB`: insertar, eliminar, modificar y desplazar el PK inicial, con PK crecientes y sin dos vértices en el mismo PK; **invertir** intercambia izquierda y derecha manteniendo el bombeo [REF p.447, 452, 456].
- RF-4: EL SISTEMA leerá una **tabla de peraltes** `.dat` (velocidad · radio · peralte; parámetros `@…`; comentarios `#`; nombre `*`) y elegirá el peralte por radio y velocidad (interpolación entre filas) [EJEMPLO §4.3].
- RF-5: EL SISTEMA generará el `.PER` de un eje (`PlanAxis`) con velocidad, tabla y bombeo: **`Solera.EJE` + (80 km/h, Carretera general, 2 %) reproduce las 39 filas de `solera.PER` byte a byte** [APP §14.1].
- RF-6: SI el radio no está en la tabla o la velocidad no existe, EL SISTEMA no generará el peralte de ese tramo y lo avisará con los textos de tcpMDT («ERROR: Radio del peralte incorrecto», «El peralte no se puede generar a partir de la tabla seleccionada») [MSG ejes.msg].
- RF-7: EL SISTEMA modelará una **tabla de sobreancho por vehículo** (velocidad → radio → sobreancho), editable, con el vehículo «Turismo» calibrado con `Solera.SOB` y las demás a partir de lo que se observe en tcpMDT [APP; D-C].
- RF-8: EL SISTEMA generará el `.SOB` de un eje con vehículo y velocidad según las reglas de §35 (sobreancho pleno por radio, rampa de 30 m, 25 % de 30 m dentro de la curva, radio máximo 250 m, intersección de rampas solapadas): **`Solera.EJE` + (80 km/h, Turismo) reproduce las 16 filas de `Solera.SOB` byte a byte**, y con «Camión articulado» los valores observados [APP §14.2].
**Comandos (`IMTerra`)**
- RF-9: EL SISTEMA ofrecerá `ITPERALGEN`, `ITPERALLIST` (listado y edición), `ITPERALINV`, `ITSOBGEN` y `ITSOBLIST`, con cuadro, vista previa (diagrama del peralte y del sobreancho a lo largo del eje) y panel «Peraltes» en la cinta, el menú y `ITAYUDA`; una transacción por comando.
- RF-10: LAS entradas serán el eje (polilínea de la 006 designada), la tabla de peraltes (un `.dat` o la tabla propia de `config.xml`) y la tabla de sobreanchos de `config.xml`; las opciones se guardan en `config.xml` (sección opcional `Peraltes`).
- RF-11: EL SISTEMA dará mensajes claros (eje no válido, velocidad o categoría sin tabla, fichero existente sin permiso, PK duplicado, tramo sin peralte) y resumirá los avisos al final.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: Generar peralte y sobreancho de un eje de 10 km con 200 elementos en ≤ 1 s.
- RNF-3: Sin dependencias nuevas. Los **ficheros de tcpMDT (`.dat`, tablas) no se copian al repo**: se leen de donde estén; las tablas propias se escriben con valores de las observaciones.

## Casos límite
Eje sin curvas (todo bombeo; peralte constante con `B`); curva más larga que la recta anterior; dos curvas del mismo signo y de signo contrario con una recta corta (efecto *diábolo*); curva cerrada (R < mínimo de la tabla); PK inicial no nulo; eje con clotoides (el peralte se reparte en la clotoide: sin observar); velocidad fuera de la tabla; `.PER` con `-0.000`; vértice con la marca `B` editado; sobreancho en una curva más corta que 2 × 7,5 m (PK 353,252 de Solera); radio justo en 250 m.

## Fuera de alcance
Generar peraltes desde transversales o desde un dibujo, *Revisar Peraltes* (editor externo), *Importar Peraltes* de otros programas, el diagrama de peraltes del perfil longitudinal, la comprobación de la norma con el XML `DG-ES31IC-2016`, las normas de otros países (Colombia, Brasil…), las `.TSB` de tcpMDT y el dibujo de sobreanchos en alzado.

## Criterios de finalización
1. **Oráculos:** `Solera.EJE` → `solera.PER` y `Solera.SOB` (Turismo) **idénticos byte a byte**; «Camión articulado» según lo observado; leer y reescribir los 6 `.PER` y 5 `.SOB` de los ejemplos sin cambios.
2. **Casos sintéticos** (`CoreTests`): eje recto, una curva circular, dos curvas del mismo signo y de signo contrario, recta corta; continuidad y rampas lineales; PK crecientes; simetría al invertir.
3. **Edición:** insertar, borrar, desplazar e invertir; invertir dos veces devuelve el original.
4. En BricsCAD V25: una sonda `ITPRUEBAPERAL` (generar sobre un eje sintético, listar, editar, invertir y leer de vuelta) y un comando con su cuadro; **un solo `U` por comando**.
5. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.
6. **Si el algoritmo del peralte no reproduce las 39 filas, se para y se consulta a Samuel** antes de seguir (sin un resultado aproximado).

## Decisiones (D-A, D-B y D-C las ha tomado Samuel el 23/11/2026; el resto es diseño propio, a aprobar con la spec)
- **D-A** Normativa: las tablas **«Carretera general»** (`Generica`), que son las del oráculo; las ES-31IC se leen (mismo formato de fila) pero no se garantiza su reproducción por falta de oráculo.
- **D-B** Alcance: formatos, edición y **generar desde el eje** (peralte y sobreancho).
- **D-C** Sobreancho: **tablas editables por vehículo**, calibradas con Turismo y Camión articulado.
- **D-D** (Samuel, 23/11/2026) Tablas de peraltes: se leen de un `.dat` indicado en el cuadro (la carpeta `Config` de tcpMDT) **y** se puede usar una tabla propia en `config.xml`; no se distribuye ninguna tabla de tcpMDT con IM-Terra.
- **D-E** Si el peralte de un tramo no se puede generar, **no se escribe ese tramo y se avisa** (como tcpMDT), sin interrumpir el resto.
- **D-F** Nombres de comandos `ITPERAL…` y `ITSOB…`, para no chocar con `ITPERLON`, `ITPERLIST` e `ITPERTRANS` (perfiles).

## Dudas abiertas
La regla exacta de las transiciones del peralte (se deduce en la T0 con `Solera.EJE`; si no basta, se generan más oráculos en tcpMDT con ejes sencillos); las tablas de sobreancho de cada vehículo (se leen en tcpMDT); el significado de la marca `B` en vértices con valores distintos de −bombeo; si el peralte con clotoides se reparte a lo largo de la clotoide; qué ocurre cuando la velocidad no está en la tabla; el signo del sobreancho en curvas a izquierdas o derechas (en Solera es igual a los dos lados).
