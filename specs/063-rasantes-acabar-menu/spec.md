# Spec 063 — Rasantes ▸ lo que falta del menú

**Estado:** Hecha con reservas (10/12/2026; ver `validacion.md`) · aprobada (10/12/2026, «Sí, apruebo»; D-5 a D-8 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:**
- 006c/006d (`GradeLine`, `GradeQuery`, `GradeReport`, `GradeEdit`, `GradeService`, rasante dibujada sobre el perfil);
- 016 (perfil longitudinal `ITPERLON`);
- 020 (`LonFile`, `RasFile`);
- 009 (ventana de listados);
- 060/062c (tabla de nodos y *Revisar Eje*, como modelo de editor);
- 045 (menú).

**Estimación:** 3-4 días.

## Contexto y objetivo
Samuel eligió acabar *Rasantes* y *Transversales* (D-1: primero Rasantes en la 063 y Transversales en la 063b). En *Rasantes* faltan cinco entradas y hay dos «en parte». El Paso 0 (`Funciones_probadas.md` §82, oráculos en `_pruebas\rasantes_063\`) observó las cinco y las dos «en parte». *Rasante Automática* se observó en un Paso 0 bis (D-2): en tcpMDT es un heurístico que incumple sus propias restricciones, así que se hace un algoritmo propio con sus mismos datos e informe.

## Usuarios
Proyectistas de vial que trabajan la rasante sobre el perfil longitudinal dibujado (006c).

## Historias
- **H1:** como proyectista, quiero la cota de terreno, de rasante y la roja en los PK que elija, para comprobar el encaje.
- **H2:** quiero comparar dos rasantes PK a PK, para ver qué cambia entre dos versiones.
- **H3:** quiero convertir una rasante en un perfil `.LON`, para usarla como «estado actual» de otra obra.
- **H4:** quiero pegar la rasante al terreno entre dos PK, para resolver un cruce o una intersección.
- **H5:** quiero que se proponga una rasante ajustada al terreno con límites de pendiente y de diferencia, para partir de ella.
- **H6:** quiero revisar y retocar los vértices de una rasante en una tabla, sin el editor externo de Aplitop.

## Lo observado (§82)
- **Analizar Puntos en Perfil:**
  - PK a mano, a intervalo (múltiplos desde el PK inicial, **sin el final**) o leídos de un fichero;
  - columnas P.K., Cota Terreno, Cota Rasante, **Cota Roja = terreno − rasante** y Pendiente en tanto por uno, con 9 decimales.
- **Comparar Rasantes:** cortes en los múltiplos del intervalo, los vértices de las dos rasantes, el inicio y el final. Dif. Cota = rasante 1 − rasante 2.
- **Copiar Rasante a Terreno:** `.LON` con un punto cada *intervalo* en todo el perfil, más los `V.`, `T.E.` y `T.S.`, en formato `%.3f %.3f %-4s`, sin cabecera.
- **Adaptar a Longitudinal:**
  - entre PK1 y PK2, la rasante pasa a ser los puntos del terreno, más los dos extremos con la cota del terreno, con Kv 0;
  - fuera se conservan los vértices y sus acuerdos.
- **Rasante Automática:**
  - A1 (valle en V) da vértices en el quiebro y Kv para T = media tangente;
  - A2 da soluciones irregulares, con un salto vertical y una pendiente por encima del límite.
- **En parte:**
  - *Dibujar Rasante* es el dibujo del perfil compuesto desde un segmento;
  - *Revisar Rasante* lanza el `VerticalAlignmentEditor.exe` externo, con su tabla de vértices.

## Requisitos funcionales
### Núcleo (`IMTerra.Core/Grade/`, sin CAD)
- **RF-1, analizar puntos:**
  - Dados una rasante, el terreno del perfil y una lista de PK (sueltos, a intervalo desde el PK inicial sin forzar el final, o leídos de la primera columna de un fichero), redondeados a 3 decimales, ordenados y sin repetir, se obtienen filas con P.K., cota de terreno, cota de rasante, cota roja y pendiente. [§82; o01]
  - Cota roja = terreno − rasante (D-5). Pendiente en tanto por uno con 9 decimales.
  - Un PK fuera del perfil o de la rasante se avisa y no se lista.
- **RF-2, comparar rasantes:**
  - Cortes en el rango [PK inicial, PK final]: vértices de las dos rasantes (si se marca), múltiplos del intervalo (si se marca) y PK dados (*Distancias*), más el inicio y el final.
  - Columnas P.K., Cota Rasante 1, Cota Rasante 2 y Dif. Cota = 1 − 2, con 3 decimales y un pie con los dos nombres. [§82; o02]
- **RF-3, rasante a `.LON`:**
  - Puntos cada *intervalo* desde el PK inicial hasta el final, más los vértices (`V.`, con la cota sobre la curva y en los extremos) y las tangencias (`T.E.`, `T.S.`) dentro del rango.
  - Ordenados, sin repetir, con el formato de tcpMDT. [§82; o04, o05]
- **RF-4, adaptar a longitudinal:**
  - Dados la rasante, el terreno y [PK1, PK2], la nueva rasante es:
    - los vértices de la rasante fuera del intervalo, con sus acuerdos (si un acuerdo queda solapado, el aviso de siempre);
    - el punto del terreno en PK1 y en PK2;
    - los puntos del terreno entre medias, con Kv 0.
  - Sin vértices duplicados (D-6). [§82; o06]
- **RF-5, rasante automática:** algoritmo propio con los datos de tcpMDT (PK y cotas de los extremos, *Diferencia Máxima*, *Pendiente Máxima*, *Tangente Mínima*):
  1. **Poligonal:** simplificación del terreno entre los extremos: vértices en los puntos del terreno que más se apartan, hasta que ninguno diste más de la diferencia máxima.
  2. **Pendientes:** se limitan a la máxima subiendo o bajando vértices.
  3. **Acuerdos:** en cada vértice interior, el Kv cuya tangente es la mitad de la menor recta contigua, si esa tangente es al menos la tangente mínima. Si no, se quita el vértice y se repite.
  4. **Informe:** el de tcpMDT, «Diferencia máxima: X (límite) / Tangente mínima: X (límite) / Pendiente máxima: X (límite)», más el error cuadrático medio y el vértice más diferente, con aviso de lo que no se cumple.

  Con A1 da la solución de tcpMDT (vértice en 200 con Kv 2500). [§82; a01. D-2, D-7]

### CAD (`src/IMTerra`)
- **RF-6, órdenes** (nombres en D-8):
  - **Analizar Puntos en Perfil:** designar la rasante dibujada (o un `.RAS` con el terreno del perfil) → cuadro con la lista de PK (Designar<, añadir con Intro, Cambiar, Borrar, Borrar todo, Leer…, Grabar…, Intervalo) → ventana de listados (009).
  - **Comparar Rasantes:** dos rasantes (dibujadas o `.RAS`) → cuadro «Comparación de Rasantes» con sus valores por defecto (vértices e intervalo 10) → ventana de listados.
  - **Copiar Rasante a Terreno:** rasante → selector «Guardar `.LON`» → cuadro con PK inicial, PK final e intervalo (1 por defecto).
  - **Adaptar a Longitudinal:**
    - designar el terreno y la rasante del perfil, y los dos PK sobre el dibujo, o escritos (tcpMDT no deja escribirlos);
    - reescribe la rasante dibujada y, si la rasante tiene `.RAS` vinculado, lo dice y pregunta antes de guardarlo.
  - **Rasante Automática:** designar el terreno del perfil → cuadro con los datos de tcpMDT y vista previa → informe con «¿Continuar?» → rasante dibujada sobre el perfil como las de la 006c.
  - **Revisar Rasante** (D-7): tabla de vértices (PK, Cota, Kv, Tangente, Flecha, Pendiente) de una rasante dibujada o de un `.RAS`, con Insertar, Borrar, Desplazar PK, Desplazar cotas e Invertir, que guarda en el dibujo o en un `.RAS`. Es el mismo enfoque que *Revisar Eje* (062c).
  - Todos los cuadros recuerdan sus valores en `config.xml` y llevan vista previa.
- **RF-7, menú, cinta y ayuda:**
  - las cinco entradas pendientes y *Revisar Rasante* apuntan a sus órdenes, sin «(pendiente)»;
  - *Dibujar Rasante* sigue «en parte» y pasa a apuntar a `ITRASIMPORTAR`, que dibuja un `.RAS` sobre el perfil (D-6);
  - botones en la cinta, `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** pruebas en `CoreTests` con los oráculos de `_pruebas\rasantes_063\` (`o01`-`o06`, `a01`):
  - los listados se comparan celda a celda;
  - el `.LON` se compara byte a byte;
  - en `o06` se comparan los vértices.
- **RNF-2:** ningún fichero de tcpMDT en el repo. AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- Rasante y terreno que no cubren los mismos PK: se usa la parte común y se avisa.
- PK repetidos o fuera de rango en *Analizar*: se quitan y se avisa.
- Intervalo 0 o negativo: aviso.
- *Comparar* con rangos de PK distintos: los cortes fuera de una rasante dejan su cota vacía.
- *Adaptar* con PK1 ≥ PK2, o con el intervalo fuera del perfil: aviso.
- *Rasante automática* sin solución con las restricciones: se dice qué no se cumple y se pregunta si se dibuja igual, como tcpMDT.

## Fuera de alcance
- Reproducir el heurístico de *Rasante Automática* de tcpMDT en perfiles irregulares (A2): ver D-2.
- El dibujo del perfil compuesto desde un segmento (*Dibujar Rasante* completo).
- Exportar a Excel desde los listados (sigue la 009).
- Transversales (063b).

## Decisiones (tomadas el 10/12/2026)
- **D-1:** 063 Rasantes, y luego 063b Transversales.
- **D-2:** *Rasante Automática* con Paso 0 bis. No se deja deducir, así que se hace un algoritmo propio, declarado.
- **D-3:** se miraron las tres entradas «en parte».
- **D-4:** *Eliminar Refuerzo* y *Esviados con segmento* se deciden en la 063b.

## Decisiones aprobadas con la spec (10/12/2026)
- **D-5, signo de la cota roja:** tcpMDT lista terreno − rasante (+ desmonte), al revés que su manual y que `ITRASLISTAR` (006c: rasante − terreno).
  - **Propuesta:** *Analizar Puntos* como tcpMDT y, para que IM-Terra no tenga dos signos, cambiar también `ITRASLISTAR`, declarándolo.
  - *Alternativa:* solo *Analizar Puntos* como tcpMDT.
- **D-6, diferencias declaradas:**
  - *Adaptar* sin el vértice duplicado y con los PK también escritos;
  - *Dibujar Rasante* sigue «en parte», apuntando a `ITRASIMPORTAR`.
- **D-7, Revisar Rasante:** tabla propia, como *Revisar Eje* (062c), en lugar de lanzar el editor de Aplitop.
  - *Alternativa:* dejarla «en parte», apuntando a `ITRASEDITAR`.
- **D-8, nombres:** `ITRASANALIZAR`, `ITRASCOMPARAR`, `ITRASALON`, `ITRASADAPTAR`, `ITRASAUTO` e `ITRASREVISAR`.

## Dudas abiertas (se resuelven en el plan)
- **P-1:** la pendiente que lista *Analizar Puntos* en el PK 0 (tcpMDT da 0) y en un vértice dentro del acuerdo (−0,002915599 en 21,027): ¿derivada en el PK o pendiente de entrada? Se fija contra `o01`.
- **P-2:** la cota de la rasante de `Solera2.RAS`, que tiene el Kv cambiado a mano y la T sin recalcular: ¿tcpMDT usa el Kv o la T? Se fija contra `o02`.

## Criterios de finalización
1. *Analizar Puntos* da el listado `o01` celda a celda (con D-5).
2. *Comparar Rasantes* da `o02` celda a celda.
3. *Copiar Rasante a Terreno* da `o04` y `o05` byte a byte.
4. *Adaptar a Longitudinal* da los vértices de `o06` (salvo el duplicado, D-6).
5. *Rasante Automática* da la de `a01` con A1. En A2 da una rasante que cumple la diferencia, la pendiente y la tangente pedidas o lo avisa.
6. Sonda `ITPRUEBA063` en verde en BricsCAD V25 y pasada en pantalla.
7. Menú, cinta y ayuda al día; `CoreTests` sin fallos nuevos.
