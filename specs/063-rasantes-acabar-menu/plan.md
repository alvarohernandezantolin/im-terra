# Plan 063 — Rasantes ▸ lo que falta del menú

**Spec:** `spec_063.md` (aprobada el 10/12/2026, «Sí, apruebo»; D-5 a D-8 como se proponen) · **Estado:** aprobado (10/12/2026, «Sí, apruebo»; P-1 a P-6 como se proponen); hecho (10/12/2026, `VALIDACION_063.md`) · **Rama:** `desarrollo_samuel`

## Lo que ya existe y se reutiliza
- **Rasante:**
  - `GradeLine`/`GradeVertex` y `GradeRas` (`.RAS` ⇄ rasante, con la T del fichero);
  - `GradeQuery.Eval` (cota y pendiente en un PK);
  - `GradeReport` (filas del listado y cota roja);
  - `GradeEdit` (Insert, Delete, Move, SetCurve, ShiftPk, ShiftElevation, Reverse);
  - `GradeCheck` (solapes y pendientes).
- **CAD de la rasante:**
  - `GradeService.Load` (rasante dibujada y su marco), `ProfileOf`, `TerrainPoints`, `GroundOf` (terreno del perfil) y `Draw`;
  - `GradeCommands.Place`, `ProfileAt` y `RunExport`.
- **Ficheros:** `RasFile`, `LonFile`.
- **Listados:** `ListingTable` y `ListingForm` (009), con varias pestañas desde la 062d.
- **Editores:** `AxisEntryForm` (060/062c), modelo de tabla editable con Insertar, Desplazar e Invertir.

**Comprobado ya contra los oráculos** (`GradeQuery` sobre `Solera.RAS` y `Solera2.RAS`):
- la **cota de rasante** coincide al milímetro con `o01` y con las dos columnas de `o02`, así que **P-2 queda resuelta**: tcpMDT usa los valores del fichero tal cual, como `GradeRas`;
- la **pendiente** difiere hasta 1,2e-4 dentro de los acuerdos y en el PK 0 (P-1, abajo).

## Núcleo (`src/IMTerra.Core/Grade/`, ficheros nuevos)
- **`GradeAnalysis.cs` (RF-1):**
  - `PkList`: une los PK sueltos, los del intervalo (múltiplos desde el PK inicial, sin forzar el final) y los leídos de un fichero (primera columna numérica de cada línea), los redondea a 3 decimales, los ordena y quita repetidos;
  - `Rows(line, ground, pks)`: filas con P.K., cota de terreno, cota de rasante, cota roja (terreno − rasante, D-5) y pendiente; el PK fuera de rango va a un aviso;
  - `ToTable`: la tabla del listado, con los decimales de `o01`.
- **`GradeCompare.cs` (RF-2):** cortes (vértices de las dos, intervalo, distancias, extremos) en [PK1, PK2] y filas con cota 1, cota 2 y diferencia 1 − 2. Si un corte está fuera de una de las dos rasantes, su celda queda vacía. `ToTable` con el pie de los dos nombres.
- **`GradeToLon.cs` (RF-3):**
  - puntos a intervalo desde el PK inicial, más `V.` (extremos y vértices, con la cota sobre la curva), `T.E.` y `T.S.` dentro del rango;
  - `ToText` con el formato de tcpMDT (`%.3f %.3f %-4s`, CRLF, sin cabecera), distinto del de `LonFile.ToText`, que es de ancho fijo. El resultado se puede leer con `LonFile.Parse` (se prueba).
- **`GradeAdapt.cs` (RF-4):** `Adapt(line, terrainPoints, pk1, pk2)`:
  - conserva los vértices fuera de [PK1, PK2];
  - añade el punto del terreno en PK1 y en PK2 (interpolado) y los puntos del terreno entre medias, con Kv 0, sin duplicados (D-6);
  - recalcula la T de los acuerdos que se conservan, como tcpMDT (48,012 en `o06`), y avisa de los solapes con `GradeCheck`.
- **`GradeAuto.cs` (RF-5, algoritmo propio):**
  1. **Simplificación del terreno:** Douglas-Peucker en cota, con los extremos fijados a las cotas pedidas y tolerancia = la diferencia máxima.
  2. **Límite de pendiente:** si un tramo supera la pendiente máxima, se sube o baja el vértice más próximo hasta cumplirla. Hasta 50 pasadas; si no, aviso.
  3. **Acuerdos:** en cada vértice interior, T = mitad de la menor recta contigua y Kv = 2T/|Δi|. Si T < tangente mínima, se quita el vértice con menor |Δi| y se vuelve al paso 2.
  4. **Informe:**
     - la diferencia máxima entre terreno y rasante (con acuerdos) en los puntos del terreno;
     - la tangente mínima (la menor T) y la pendiente máxima;
     - el error cuadrático medio y el vértice más diferente;
     - cada uno con su límite, en el texto de tcpMDT, y una lista de lo que no se cumple.
  - Con A1 da la rasante de `a01` (0/100, 200/92 Kv 2500, 400/100) y el informe 2,000 / 200,000 / 4,0, porque tcpMDT llama «tangente» a 2T.

## CAD (`src/IMTerra`)
- **`Commands/GradeToolsCommands.cs` (nuevo, parcial de órdenes de rasante, RF-6):**
  - `ITRASANALIZAR`: designa la rasante dibujada, o un `.RAS` con el terreno del perfil designado → `GradeAnalyzeForm` (lista de PK con Designar<, Intro para añadir, Cambiar, Borrar, Borrar todo, Leer…, Grabar…, Intervalo) → `ListingForm`.
  - `ITRASCOMPARAR`: dos rasantes (dibujada o `.RAS` cada una) → cuadro de opciones (`OptionsForm` con vista previa) → `ListingForm`.
  - `ITRASALON`: rasante → selector «Guardar .LON» → cuadro (PK inicial, PK final e intervalo).
  - `ITRASADAPTAR`: terreno del perfil, rasante dibujada y dos PK designados sobre el perfil (o escritos) → `GradeAdapt` → redibuja la rasante en su sitio (como `ITRASEDITAR`). Si tiene `.RAS` vinculado, pregunta si lo reescribe.
  - `ITRASAUTO`: terreno del perfil → cuadro «Rasante Automática» (PK y cotas extremas propuestos desde el terreno, diferencia, pendiente y tangente; vista previa) → informe Sí/No → rasante dibujada con `Place`.
  - `ITRASREVISAR` (D-7): rasante dibujada o `.RAS` → `GradeEntryForm`.
- **`UI/GradeEntryForm.cs` (nuevo, D-7):**
  - tabla PK, Cota, Kv, Tangente, Flecha y Pendiente, como el editor de Aplitop;
  - Insertar…, Borrar, Desplazar P.K.…, Desplazar cotas…, Invertir, sobre `GradeEdit`;
  - aviso de solapes con `GradeCheck`;
  - Aceptar (redibuja la rasante) o Guardar .RAS…
- **`UI/GradeAnalyzeForm.cs` (nuevo):** el cuadro «Analizar Puntos».
- **Ajustes en `GradeSettings`:** `Analyze`, `Compare`, `ToLon`, `Auto`.
- **D-5:** `GradeReport` pasa a cota roja = terreno − rasante. Se actualizan:
  - las pruebas de la 006c que la comparan;
  - el texto de `ITRASLISTAR`, el README y la guitarra (que usa sus propias clases desmonte/terraplén y no cambia).
- **Menú, cinta y ayuda (RF-7):**
  - `MdtMenuData`: las cinco entradas y *Revisar Rasante* → órdenes nuevas; *Dibujar Rasante* → `~ITRASIMPORTAR`;
  - 6 botones en el panel de rasantes de `CommandTable`;
  - `Plugin.cs`, README y `MenuTests` (recuentos: hechas +6, en parte −1, pendientes −5).
- **Sonda `Cad/GradeToolsProbe.cs` (`ITPRUEBA063`):**
  - dibuja el perfil de Solera y A1 con `ITPERLON` en un dibujo vacío;
  - ejecuta las rutinas de las seis órdenes frente a los oráculos;
  - comprueba el redibujo de *Adaptar* y de *Revisar*;
  - captura los cuadros;
  - comprueba el menú y la cinta.

## Pruebas (`tests/CoreTests/Rasantes063Tests.cs`, primero)
- `TestAnalyze063`:
  - `o01` celda a celda: P.K., las tres cotas y la roja exactas;
  - pendiente según P-1;
  - unión, redondeo y orden de la lista de PK;
  - lectura del fichero de PK.
- `TestCompare063`: `o02` celda a celda y pie.
- `TestToLon063`: `o04` y `o05` byte a byte, y lectura de vuelta con `LonFile.Parse`.
- `TestAdapt063`: los vértices de `o06` (PK, cota, Kv y T a 0,001), salvo el duplicado.
- `TestAuto063`:
  - A1 da `a01` y su informe;
  - A2, A3 y A4 dan rasantes que cumplen la diferencia, la pendiente y la tangente pedidas, o un informe que dice cuál no;
  - en A2, ni salto vertical ni PK repetidos.
- `TestGradeEdge063`: rangos que no se solapan, intervalo ≤ 0, PK1 ≥ PK2, rasante de 2 vértices, terreno con PK repetidos.
- Las pruebas de la 006c que comparan la cota roja se ajustan a D-5.

## Riesgos
- **P-1, pendiente de *Analizar Puntos*:** tcpMDT da 0 en el PK 0 y, dentro de los acuerdos, pendientes que se apartan de la derivada hasta 1,2e-4, sin un patrón claro (no es un desfase fijo de la curva).
  - Se busca la regla en la T1 con `o01`: pendiente de la recta entre los puntos listados, de entrada o de salida, o derivada con la T del fichero.
  - Si no aparece, se compara la pendiente a 2e-4 y se declara.
- **Rasante Automática:** el algoritmo propio no se parecerá a tcpMDT en perfiles irregulares (spec, fuera de alcance). El informe dirá siempre si se cumplen las restricciones.
- **D-5** cambia un número visible de `ITRASLISTAR`: se declara en el README y en `ITAYUDA`.

## Decisiones del plan (se proponen)
- **P-1, pendiente:** regla buscada en la T1, con tolerancia 2e-4 declarada si no aparece. *Alternativa:* la derivada exacta sin buscar más.
- **P-2:** resuelta, se usan los valores del fichero.
- **P-3, tangente del informe:** se informa 2T como tcpMDT (200 en A1) y la tangente mínima se compara con 2T. *Alternativa:* comparar con T.
- **P-4, `.LON` de *Copiar Rasante a Terreno*:** escritor propio con el formato de tcpMDT, sin tocar `LonFile` (que es de ancho fijo y lo usan otras órdenes).
- **P-5, *Adaptar*:** redibuja la rasante designada y el `.RAS` vinculado se reescribe solo si el usuario lo confirma. tcpMDT lo reescribe sin preguntar.
- **P-6, editor de *Revisar Rasante*:** formulario propio con `GradeEdit`, sin visor gráfico; el perfil del dibujo hace de visor. *Alternativa:* añadir un visor como el del editor de perfiles de la 037.

## P-1 resuelta en la T1 (10/12/2026)
- La pendiente que lista *Analizar Puntos* es la de la **cuerda de la rasante dibujada**: cada acuerdo, discretizado cada 0,5 m desde su T.E. (más la T.S.). Fuera de los acuerdos es la de la recta.
  - Con la cota exacta del `.RAS` en esos nodos, cuadra con `o01` a 5e-7 en todas las filas.
  - En el PK inicial tcpMDT da 0.
- **Se reproduce:** `GradeAnalysis.ChordSlope` (paso 0,5) y 0 en el PK inicial.
- **Única diferencia:** la cota de rasante en el PK 0 de `o01` (1234,053 frente a 1234,047 del `.RAS`). tcpMDT dibujó la rasante desde el `Solera.SEG`, cuyo primer vértice es distinto; se declara y la prueba exceptúa esa celda.
