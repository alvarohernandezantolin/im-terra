# Spec 062b — Ejes ▸ Comprobar Normativa (planta, norma 3.1-IC)

**Estado:** hecha con reservas (10/12/2026; aprobada el 10/12/2026, D-1 a D-6) · **Rama:** `desarrollo_samuel` · **Depende de:** 060 (`PlanAxis`, `AxisService`, ejes del dibujo y `.EJE`), 062 (utilidades de ejes, `ListingForm`), 045 (menú) · **Estimación:** 3-4 días

## Contexto y objetivo
*Ejes ▸ Utilidades ▸ Comprobar Normativa…* (`ejes_normas`) comprueba un eje contra la normativa de carreteras. En tcpMDT 25 el motor es el fichero `DG-ES31IC-2016.XML` de su instalación más unos algoritmos propios; ambos se han observado y deducido con 16 pasadas sobre ejes de prueba (`Funciones_probadas.md` §78.4 y **§79**). Esta spec reproduce la **comprobación en planta con la norma 3.1-IC (2016)**.

## Usuarios
Proyectistas de carreteras y caminos que quieren saber qué alineaciones de un eje incumplen la 3.1-IC (longitudes de recta, radios, clotoides, coordinación) antes de seguir con el alzado.

## Historias
- **H1:** designo un eje del dibujo (o un `.EJE`), doy PK inicial y final, velocidad de proyecto, grupo y sentido, y veo la lista de incumplimientos con su apartado de la norma, el valor y la referencia.
- **H2:** la lista coincide con la de tcpMDT para el mismo eje y datos, para poder fiarme de ella.

## Lo observado (§78.4 y §79)
- Preguntas por la línea de órdenes: «Seleccione eje/Fichero:», «P.K. Inicial:», «P.K. Final <fin>:», «Velocidad de proyecto <80.0000>:», «Grupo de carreteras <1>:», «Numero de carriles <1>:», «Sentido de circulación único? <N>:».
- Resultado: rejilla **Alin. | P.K | Tipo Aviso | Nivel | Mensaje | Apartado | Valor | ValorRef**; filas por comprobación (orden fijo) y por alineación; «Advertencia»/«Error»; Leve/Intermedio/Grave.
- Reglas exactas: §79.2 (genéricas) y §79.3 (coordinación, parámetro máximo de clotoide, rectas independientes, uso sistemático, clotoides de vértice).
- Errores de tcpMDT: 4.4.1 no se evalúa en grupos 1-2 (paréntesis de más en su XML); erratas; P.K. erróneo en «anterior … excesivo».

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, alineaciones:** el eje se divide en **alineaciones** numeradas desde 1: cada recta, y cada curva con sus clotoides contiguas (también clotoide-clotoide sin arco); de cada curva: R, arco, Ae/As y Le/Ls, y **Ω** = deflexión total en gonios con las clotoides [§79.1, §79.2]. Solo cuentan las alineaciones entre el PK inicial y final.
- **RF-2, parámetros de la norma:** tablas por Vp de la 3.1-IC — radio mínimo por grupo, longitud máxima de recta dependiente, con la búsqueda observada (mayor Vp de la tabla ≤ Vp; por debajo, el primero, salvo el radio mínimo del grupo 1, que vale 0; por encima, el último) [§79.1; tablas del XML de tcpMDT, que son las de la norma].
- **RF-3, comprobaciones** (texto, apartado, tipo, nivel, valor y referencia de §79), en este orden:
  1. 4.2.1 recta máxima `16,70·Vp` (advertencias de primera y última alineación recta; error si se supera);
  2. 4.2.1 recta en S `1,39·Vp` y en C `2,78·Vp`;
  3. 4.3.2 radio inferior al mínimo (Grave);
  4. 4.4.5 y 4.4.8 desarrollo mínimo de curva (Ω < 20: advertencia; Ω < 6: los dos errores del XML);
  5. 4.4.6 simetría (sin clotoide de entrada/salida, clotoides no simétricas);
  6. 4.4.7 clotoides de vértice (arco < 0,01 m: advertencia);
  7. 4.5 coordinación de radios (doble sentido o sentido único): rectas dependientes con f/g, rectas independientes con Rind, radio < 50;
  8. 4.3.2 uso sistemático del radio mínimo (alineación −1);
  9. 4.4.1 existencia de curvas de transición (D-2);
  10. 4.4.3.3 criterios III.1, III.2 y III.3;
  11. 4.4.4 parámetro máximo de clotoide;
  12. 4.4.7 clotoide-clotoide sin arco (`CLOTVER2`).
- **RF-4, resultado:** lista de filas (alineación, PK, tipo, nivel, mensaje, apartado, valor, referencia) con los formatos de tcpMDT («100.000 m», «Omega gon», celdas vacías) y, aparte, la lista de comprobaciones cumplidas (D-4).

### CAD (`src/IMTerra`)
- **RF-5, orden `ITEJENORMATIVA`:** «Seleccione eje/Fichero:» (eje del dibujo o `.EJE`) y las preguntas de tcpMDT (D-3); resultado en `ListingForm` (Copiar, CSV, tabla en el dibujo); «Sin errores de normativa» si no hay filas [`ejes.msg` 22,1].
- **RF-6, menú, cinta y ayuda:** *Ejes ▸ Utilidades ▸ Comprobar Normativa…* → `ITEJENORMATIVA`; un botón más en el panel «Utilidades de ejes»; `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1:** pruebas en `CoreTests` con los oráculos: el de `Eje1` (16 filas) y las 16 pasadas `r01`…`r16` sobre `N1`…`N9`; texto idéntico (salvo D-2), P.K. y valores a 1 mm.
- **RNF-2:** sin el XML de tcpMDT ni ningún fichero suyo en el repo (D-1); AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- Eje sin curvas o sin rectas; PK inicial ≥ final; Vp fuera de las tablas; R < 50; arco de longitud 0 (clotoide-clotoide); curvas contiguas sin recta (no se coordinan, §79.3); eje de una sola alineación.

## Fuera de alcance (con su destino)
- **Alzado, peraltes y visibilidad** (necesitan rasante, `.PER` y superficie): specs de longitudinales y peraltes.
- **Velocidad específica y criterios I y II de clotoide** (necesitan el peralte).
- **Otras normativas y países** (solo hay la 3.1-IC en la instalación), configuración de errores, *Imprimir* de tcpMDT.

## Decisiones propuestas (a confirmar)
- **D-1, motor:** reglas **propias en C#** en `IMTerra.Core`, con los valores de la norma 3.1-IC y los textos de tcpMDT; no se lee ni se copia el XML de tcpMDT. *Alternativas:* leer el XML de la instalación si existe (no funcionaría sin tcpMDT) o un XML propio con el mismo esquema (más trabajo, sin otra normativa a la vista).
- **D-2, errores de tcpMDT:** se **corrigen** las erratas («siguiente», «coordinación», «mínima», «ooordinacion») y el P.K. de «anterior … excesivo» (P.K. de la recta), y **sí se evalúa 4.4.1 en los grupos 1 y 2** como dice la norma (tcpMDT lo omite por su paréntesis). Las pruebas comparan con el oráculo aplicando esas correcciones. **Diferencias declaradas.** *Alternativa:* reproducirlos tal cual.
- **D-3, preguntas:** las de tcpMDT por la línea de órdenes, recordando la última respuesta (D-6), **sin «Numero de carriles»** (en planta no se usa; solo sirve para el peralte). *Alternativa:* un cuadro de opciones.
- **D-4, cumplimientos:** además de los incumplimientos, una segunda ventana opcional con lo que se cumple (como la pestaña *Cump.Planta*), con la pregunta «¿Mostrar también lo que se cumple? <N>». *Alternativa:* solo incumplimientos.
- **D-5, hipótesis declaradas:** g(R) entre 690 y 700 (no observado), Rind del grupo 3 = 2·Rmin(Vp) (cinco puntos), radio mínimo del grupo 1 = 0 por debajo de 130 km/h (como tcpMDT), recta en C y Ω < 6 sin observar.
- **D-6, ajustes:** Vp, grupo y sentido en `AxisUtilSettings` (`config.xml`). **Cambio de configuración declarado.**

## Criterios de finalización
1. `CoreTests`: las 16 filas de `normativa_eje1_planta.txt` y las de las 16 pasadas, con D-2 aplicado; casos límite.
2. BricsCAD V25: sonda `ITPRUEBA062B` y pasada en pantalla de `ITEJENORMATIVA`.
3. Menú y cinta: entrada cubierta; `CoreTests` sin fallos nuevos.

## Dudas abiertas
- Si se quiere reproducir a tcpMDT con sus errores (D-2) o corregirlos.
- Si merece la pena la ventana de cumplimientos (D-4).
- Comportamiento de tcpMDT con un eje de una sola alineación y con PK inicial/final dentro de una curva (no observado).
