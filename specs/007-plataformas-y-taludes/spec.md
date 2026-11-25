# Spec interna 007 — Plataformas y taludes: sección tipo, terreno modificado y superficie de proyecto

**Estado:** Hecha con reservas (23/11/2026) · **Fase:** E2 · **Depende de:** 006 (eje y rasante, hecha), 020 (`.TRA`, `.PER`, `.SOB`, hecha), 016 (perfiles transversales, hecha), 005 (superficies, hecha) · **Estimación:** 15-25 días · **Referencia de Álvaro:** `specs/007-plataformas-y-taludes` (RF-1 a RF-6; solo lectura).

## Contexto y objetivo
Con un eje (006a/b/d) y una rasante (006c) IM-Terra sabe qué cota tiene el proyecto en cada PK, pero no cómo es la **plataforma** (calzada, arcenes, bermas), cómo se **peralta**, ni dónde los **taludes** de desmonte y terraplén cortan el terreno; sin eso no hay superficie de proyecto para la cubicación (008) ni para firmes e intersecciones (032). tcpMDT lo resuelve con la «sección tipo» (`.SCC`) aplicada a lo largo del eje (*Generar Terreno Modificado*, *Dibujar Perfiles Transversales*). Esta función añade el **modelo de sección tipo y su cálculo sin CAD** (`IMTerra.Core/Section/`) y los comandos `IT…` para AutoCAD y BricsCAD: transversales de proyecto, líneas en planta (bordes, pie de firme, pie y cabeza de talud), `.TRA` de terreno modificado y superficie de proyecto.

## Lo observado (Paso 0) y lo que se sabe
Detalle en `Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md` **§34** y `03_Modulos\Secciones.md`.
- **[APP] Oráculo (§34):** *Generar Terreno Modificado* sobre `Ejemplo11` (Solera) da dos `.TRA` (`_pruebas\sec007\modif_firme_rasante.TRA`, a nivel de rasante, y `modif_tierra_rasante.TRA`, a nivel de subrasante) de 92 PK cada uno (cada 5 m más los vértices), con **códigos** `0` eje, `30` carril, `45` arcén, `48` berma, `80` pie de firme, `139` talud de desmonte con el terreno, `119` talud de terraplén con el terreno y el caso `80,99`/`100`.
- **[APP] Definición de `solera.SCC` (§34):** plataforma Berma 0,25 · Arcén 0,50 · Carril 2,00 · eje · Carril 2,00 · Arcén 0,50 · Berma 0,25; firme con criterio *Pendiente* (espesor 0,40 y 4 %), taludes de firme 1,5; taludes de desmonte (plantilla 1 → x/y 0,5) y de terraplén (plantilla 4 → x/y 0,667) aplicados en el **pie de firme**; sin cunetas.
- **[APP] Reglas deducidas, a 1 mm en PK 0 y 358,332:** eje a la cota de la rasante; vectores con la pendiente transversal de cada lado (bombeo 2 %, o el peralte del `.PER`) y las anchuras de carril aumentadas con el `.SOB`; subrasante = cota del eje − espesor, con 4 % hacia fuera; el **pie de firme** es la intersección del talud de firme (desde el borde de la berma) con la subrasante; el talud va del pie hasta cortar el terreno (desmonte hacia arriba, terraplén hacia abajo), cada lado por separado.
- **[REF] Secciones.md:** taludes de desmonte y terraplén con plantillas *Normal* (x/y), *Berma* y *Variable*, punto de corte `Corte Terreno`, hasta tres taludes por PK, mensajes «Atención, el talud no corta al terreno» y «ERROR: Existe un talud que corta con el Terreno»; cunetas como vectores (DX > 0, DY) en el borde exterior de la plataforma.
- **[CÓDIGO]** `PlanAxis` (006), `GradeLine` (006c), `TraFile`/`TraDocument`/`TraProfile`, `PerFile`, `SobFile` (020), el muestreo de transversales de `ITPERTRANS` (`CrossSection`, `ProfilePoint`), `SurfaceBuilder`/`TriMesh` (005) y `ProfileDrawer`.
- **No observado:** cunetas, bermas de despeje, coronas, muros, cajeos, geología, tipos *Berma* y *Variable* de talud, taludes que dependen de la altura (la «tabla del gabinete»), «Prolongación del Terreno», «Incluir sólo Plataforma», la regla exacta de los PK del `.TRA` modificado y el formato del `.SCC`/`.SEG` (binarios).

## Usuarios
Ingenieros de diseño de pistas, accesos y plataformas mineras, que parten de un eje, una rasante y un terreno y quieren ver la plataforma con sus taludes, comprobar dónde cortan el terreno y obtener la superficie de proyecto.

## Historias
- H1: Como ingeniero quiero **definir una sección tipo** (vectores de plataforma, firme, cunetas y taludes) y aplicarla a lo largo del eje a la cota de la rasante, con el peralte y el sobreancho de los `.PER` y `.SOB`.
- H2: Como ingeniero quiero **taludes de desmonte y terraplén** con la pendiente según una tabla (por altura) y ver dónde cortan el terreno, con aviso donde no lo cortan.
- H3: Como ingeniero quiero **ver el resultado**: transversales con terreno, plataforma y taludes, y en planta los bordes, el pie de firme y el pie y la cabeza de los taludes.
- H4: Como ingeniero quiero **la superficie de proyecto** y el **`.TRA` de terreno modificado** (igual que el de tcpMDT) para compararla con el terreno y cubicar.

## Requisitos funcionales
**Núcleo (`IMTerra.Core/Section/`, sin CAD)**
- RF-1: EL SISTEMA modelará la **sección tipo** (`TypicalSection`): vectores de plataforma a cada lado del eje (tipo carril, arcén o berma; DX, pendiente por defecto, peraltable), el firme (espesor, pendiente de la subrasante en %, talud de firme x/y), las cunetas opcionales (vectores DX > 0, DY), y las tablas de taludes de desmonte y terraplén (altura → talud x/y, con distancia máxima), con **validaciones** (DX > 0, espesores > 0, tablas ordenadas) [APP §34; REF Secciones].
- RF-2: EL SISTEMA obtendrá el **peralte y el sobreancho** de cada PK y lado: pendiente fija (bombeo) o, si se da un `.PER`, la interpolada lineal por PK; sobreancho del `.SOB` (interpolado) sumado al DX de los vectores tipo carril; los valores fuera del fichero toman el del extremo [APP §34; 020].
- RF-3: EL SISTEMA calculará la **plataforma** de un PK: eje a la cota de rasante y los vértices de los vectores con su pendiente, con los códigos `0`, `30`, `45` y `48` [APP §34].
- RF-4: EL SISTEMA calculará la **subrasante** (criterio *Pendiente*: cota del eje − espesor, pendiente % hacia fuera) y el **pie de firme** (código `80`) como la intersección del talud de firme desde el borde de la plataforma con la subrasante, a cada lado [APP §34].
- RF-5: EL SISTEMA calculará el **talud** de cada lado desde el pie de firme (o desde el borde de la cuneta si la hay): **desmonte** si el terreno queda por encima y **terraplén** si queda por debajo, con la pendiente de la tabla elegida según la altura, hasta **cortar el terreno** (códigos `139` y `119`); el caso en que el terreno corta el talud de firme antes del pie da los vértices `80,99` y `100` [APP §34; REF Secciones].
- RF-6: SI el talud no corta el terreno dentro de la distancia máxima, o el terreno falta en ese lado, EL SISTEMA lo **señalará** (PK, lado y motivo) sin interrumpir el cálculo y cerrará la sección en el último punto válido [Álvaro RF-3; REF msg 1,75].
- RF-7: EL SISTEMA calculará la **sección de proyecto** de cada PK de una lista (cada intervalo configurable de hasta 1 m, más los PK singulares del eje, la rasante, el `.PER` y el `.SOB`, con los saltos a 1 mm) desde el terreno del PK (transversal del terreno), y **reproducirá `modif_firme_rasante.TRA` de tcpMDT** (1 011 puntos en 92 PK) a ≤ 5 mm y con los mismos códigos [APP §34].
- RF-8: EL SISTEMA escribirá y leerá el **`.TRA` de terreno modificado** (formato 020, con los códigos de punto en la última columna) y construirá la **superficie de proyecto** como malla triangulada (`TriMesh`) uniendo transversales consecutivas por sus códigos, con las **líneas de rotura** de cada código (bordes, pie de firme, pie y cabeza de talud) [Álvaro RF-6; 005].

**CAD (comunes a AutoCAD y BricsCAD; fuentes compartidas)**
- RF-9: EL SISTEMA ofrecerá **`ITSECPLANTA`** (líneas en planta de bordes de plataforma, pie de firme y pie de talud, con marcas de los taludes que no cortan), **`ITSECDIBUJAR`** (transversales de proyecto con el terreno, la plataforma y los taludes, con la misma presentación que `ITPERTRANS`), **`ITSECSUPERFICIE`** (superficie de proyecto como superficie de IM-Terra o malla 3D) e **`ITSECEXPORTAR`** (`.TRA` de terreno modificado), con **cuadros con vista previa** (la sección tipo, sus tablas de taludes y las entradas), panel «Secciones» de la cinta y el menú, `ITAYUDA` y README; una transacción por comando [Álvaro RF-4 y RF-5].
- RF-10: LAS entradas serán el **eje** (polilínea de eje de la 006 designada o `.EJE`), la **rasante** (polilínea de rasante de la 006c o `.RAS`), el **terreno** (la superficie actual de IM-Terra o un `.TRA`) y, opcionales, un `.PER` y un `.SOB`; el cuadro recuerda las rutas y la sección tipo en `config.xml` (sección opcional `Sections`).
- RF-11: EL SISTEMA dará mensajes claros (eje, rasante o terreno ausentes; PK fuera de la rasante; sección no válida; taludes que no cortan, con su PK y lado) y los resumirá al final del cálculo.

## Requisitos no funcionales
- RNF-1: Núcleo sin referencias de CAD (C# `LangVersion` 8, net46 sin ValueTuple); mensajes en castellano con tildes.
- RNF-2: 5 000 transversales de proyecto (eje de 5 km a 1 m) en ≤ 5 s sobre un terreno de 100 000 puntos.
- RNF-3: Sin dependencias nuevas. Precisión: puntos del oráculo a ≤ 5 mm y el resultado analítico exacto en los casos sintéticos.

## Casos límite
Eje con curvas cerradas (cruce de taludes entre transversales consecutivas); transición desmonte–terraplén dentro de un PK (un lado en cada); terreno que corta el talud de firme (`80,99`); talud que no corta; terreno ausente a un lado; terreno por encima de toda la plataforma (muro virtual); cuneta que corta el terreno; PK fuera de la rasante o del terreno; vectores con DX muy pequeño (saltos verticales); peralte máximo; transversal con un solo punto de terreno; PK duplicados; eje con clotoides.

## Fuera de alcance
Muros, escolleras, drenaje transversal, bermas de despeje, coronas, cajeos, geología, refuerzos, capas de firme y unidades de obra, suelo seleccionado, los tipos *Berma* y *Variable* de talud, mediana (autovía), generación de peraltes y sobreanchos (028), plataformas definidas por contorno sin eje, el `.SCC`/`.SEG` de tcpMDT (binarios no descifrados) y la edición gráfica de la sección.

## Criterios de finalización
1. **Oráculo de tcpMDT:** con `Solera.EJE`, `Solera.RAS`, el terreno `Solera.SUP`, `solera.PER` y `Solera.SOB` de `Ejemplo11` y la sección de §34, **`modif_firme_rasante.TRA` se reproduce** (92 PK, 1 011 puntos, códigos iguales, a ≤ 5 mm; los casos `80,99` y `100` incluidos) y `modif_tierra_rasante.TRA` (nivel de la subrasante) también.
2. **Casos sintéticos con resultado analítico** (`CoreTests`): plano inclinado, ladera y cono (taludes de pendiente conocida que cortan el terreno en puntos calculables a mano), terraplén y desmonte simétricos, transición desmonte–terraplén y talud que no corta.
3. **Propiedades:** pendiente transversal por vector, pie de firme sobre la subrasante, continuidad de la sección, simetría con peralte 0, suma de DX = ancho de plataforma, código de cada punto.
4. En BricsCAD V25: una sonda `ITPRUEBASEC` (secciones sobre una superficie sintética: planta, transversales, superficie y `.TRA`) y un comando con su cuadro; **un solo `U` por comando**.
5. Compila en BricsCAD V25 (completa y mínima) sin errores; en AutoCAD lo prueba Álvaro.

## Decisiones (diseño propio, a aprobar con la spec; D-A, D-B y D-C las ha tomado Samuel, el 23/11/2026)
- **D-A** Alcance: sección tipo (plataforma, firme por pendiente, cunetas, taludes), terreno modificado, planta, transversales y superficie de proyecto; sin firmes con capas, muros, geología, cajeos ni refuerzos.
- **D-B** Peralte: **bombeo fijo y, si se da, el `.PER` de tcpMDT** (y el `.SOB` para el sobreancho); la generación de peraltes y sobreanchos es de la 028.
- **D-C** Taludes: **tabla editable por altura** con valores de ejemplo (desmonte x/y 0,5 y terraplén 0,667, como en Solera) y la tabla del gabinete la pone el responsable después; las plantillas `.TAL` de tcpMDT no se leen (formato sin observar).
- **D-D** La sección tipo se guarda en `config.xml` (cuadro con vista previa), sin fichero propio, y se aplica a todo el eje (una sola asignación; sin asignaciones por PK).
- **D-E** El resultado se **recalcula en cada comando** desde las entradas (no se guarda en el dibujo): el cálculo es rápido y evita datos desactualizados.
- **D-F** El `.TRA` modificado y la superficie siguen el modelo de puntos con **códigos** de tcpMDT (`0 30 45 48 80 119 139`), para abrirlo en tcpMDT y reutilizar `TraFile`.

## Dudas abiertas
Sin comprobar contra tcpMDT: la regla exacta de los PK del `.TRA` modificado (cada 5 m más qué vértices; los duplicados a 1 mm), el significado de `n` y del vértice `100`, cómo se aplican las cunetas y los taludes con hasta tres asignaciones por PK, la elección de la plantilla por altura, el comportamiento con la «Prolongación del Terreno» y con «Incluir sólo Plataforma». Convendría una observación corta con una sección con **cuneta** y con **dos plantillas de talud** antes de implementar las cunetas y la tabla por altura (RF-1 y RF-5); no bloquean el resto.
