# Validación de la spec 008

# Validación — Spec 008: cubicación entre superficies (desmonte y terraplén)

**Fecha:** 20/11/2026 · **Spec:** [`spec.md`](spec.md) · **Plan:** [`plan.md`](plan.md) · **Tareas:** [`tasks.md`](tasks.md) (33/33 con la integración pendiente de tu visto bueno) · **Salida de pruebas:** [`final_coretests.txt`](final_coretests.txt)

**Veredicto: cumplida con reservas** (7, abajo). Los 22 requisitos y los 6 criterios de finalización están cubiertos con pruebas y, para el comando, con una ejecución real en BricsCAD V25. Quedan sin comprobar con tcpMDT el reparto por capas de volúmenes (no es observable) y, por no tenerlo en este equipo, AutoCAD.

## 1. Pruebas ejecutadas
| Qué | Resultado |
|---|---|
| `CoreTests` (net48 con el núcleo net46) | **98 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5: `C:\MDT75 Ejemplos`; ninguno es de la cubicación). **47 pruebas nuevas «Cubicación: …»**, todas OK |
| Núcleo en **net8.0** (`net8_harness`, mismas pruebas) | **47 de 47 OK**, mismos números |
| Compilación con el proyecto de **BricsCAD V25** (`-p:Etapa=Completa -p:BricsTarget=net48`) | 0 errores, 0 avisos (las fuentes compartidas de `src/IMTerra` con los nombres de AutoCAD) |
| **`ITVOLUMEN` en BricsCAD V25** (DLL cargada con `NETLOAD`, dibujo de prueba) | Cuatro ejecuciones reales, abajo (§3) |
| Prueba de arquitectura de `CoreTests` | OK: ningún CAD en el núcleo; todos los tipos nuevos en `IMTerra.Core` |

## 2. Requisitos
| RF | Cobertura | Prueba / evidencia |
|---|---|---|
| RF-1 siete valores | ✔ | `Cubicación: celdas, prisma, cuña y plano inclinado`; `mallas de Ejemplo03 frente a tcpMDT 25` |
| RF-2 cualquier superficie | ✔ | `.MDE` (mallas), `.SUP` (TIN) y mixtos malla-TIN en las pruebas; comando con ficheros `.MDE` y `.SUP` (§3) |
| RF-3 celdas de cuatro nodos | ✔ | Misma prueba que RF-1 (nodo sin dato descarta 4 celdas; media de los cuatro) |
| RF-4 misma cuadrícula, desfase y celda obligatoria | ✔ | `mallas alineadas con desfase`; `validación de las entradas` |
| RF-5 muestreo anclado + celdas parciales | ✔ | `mallas con celdas distintas, muestreo`; `celdas parciales con los .SUP de Ejemplo03` (celdas 0,5/1/2 m); ancla medida en tcpMDT (T0.1) |
| RF-6 clasificación y mínima | ✔ | `diferencia mínima de cotas` |
| RF-7 triangulación exacta | ✔ | `triangulación exacta…` (4 pruebas: recorte, planas, mallas cada vez más finas, `.SUP`) |
| RF-8 solo TIN en exacto | ✔ | Error que propone las mallas (prueba de recorte, punto 6) |
| RF-9 factores e iniciales | ✔ | `factores y volúmenes iniciales` + Ejemplo03 (2 424.469 / 7 987.365) |
| RF-10 contorno con islas | ✔ | 4 pruebas de contorno; Ejemplo03 con las **seis cifras** de tcpMDT |
| RF-11 filtro de cotas | ✔ | `filtro de cotas` (sintética, Ejemplo03 ×4 mediciones de tcpMDT) |
| RF-12 tierra vegetal | ✔ | `tierra vegetal` (+ Ejemplo03: 400.607 / 14 506.924 / 2 968.575) |
| RF-13 capas de volúmenes | ◐ | Reparto, factor, informe y CSV probados **frente a un diseño propio**; tcpMDT no lo muestra: **no verificado** (reserva 1) |
| RF-14 zonas | ✔ | `zonas`, `contorno de cada zona` y Ejemplo03 (2 zonas, 3 separando, 1 ignorando < 2 000 m², anillos exteriores de **510 y 390 vértices**) |
| RF-15 informe | ✔ | `informe de texto`, `CSV de resultados`; ficheros reales generados desde BricsCAD (UTF-8 con BOM) |
| RF-16 detalle celda a celda | ✔ | `CSV de detalle`; Ejemplo03: 23 044 filas = caras del mapa de tcpMDT; en vivo 39 570 filas (con tierra vegetal) |
| RF-17 mapa | ✔ | `clases y colores del mapa` + Ejemplo03; en vivo: **2 971 + 20 073 caras**, vértices en los nodos con la cota de la 2.ª malla, color por clase, leyenda con los rótulos de tcpMDT |
| RF-18 comando | ✔ en BricsCAD | `ITVOLUMEN`, diálogo con vista previa, cinta, `ITAYUDA`, README (§3); AutoCAD sin probar (reserva 2) |
| RF-19 progreso y cancelación | ◐ | Núcleo: `progreso por filas` y `cancelación sin resultado parcial`; en vivo, Esc en la leyenda. **No probado en vivo** cancelar un cálculo largo (reserva 4) |
| RF-20 sin zona común / vacía | ✔ | `validación…`, `contorno, casos límite y zona vacía` |
| RF-21 misma superficie | ✔ | Por referencia y por el mismo fichero |
| RF-22 celda no válida o excesiva | ✔ | Celda 0/negativa/infinita, más de 200 M celdas con la celda mínima en el mensaje |

## 3. Criterios de finalización
| # | Criterio | Resultado |
|---|---|---|
| 1 | Mallas de Ejemplo03 por defecto: 1 162,234 / 15 874,731 y áreas exactas | **Exacto**: 1 162.234 / 15 874.731 / −14 712.496; áreas 742.750 / 5 018.250 / 57 151.250. 251 649 celdas en ≈ 3 ms |
| 2 | `.SUP` con celda de 1 m (y 0,5 y 2 m): desmonte exacto, terraplén < 0,1 % | Celda 1 m: desmonte **1 161.985** y área **774.000 exactos**; terraplén 15 877.049 (+0,004 %); áreas 5 149.143 / 57 486.666. Celdas 0,5 y 2 m: desmonte y terraplén a < 0,005 % de tcpMDT; área total = la de la zona común (63 408 m²). **Mejor que el criterio** (antes del tratamiento del borde era −0,04 %) |
| 3 | Opciones con Ejemplo03 | Factores 2/0,5 e iniciales 100/50: **2 424.469 / 7 987.365**. Filtro 350-360 (y 355-365, 350.442-360, 345-350.442): **exacto**. Contorno: **519.312 / 11 657.001** y áreas **430.750 / 3 407.250 / 6 057.250** (exactas). Con tierra vegetal 0,3: **400.607 / 14 506.924 / 2 968.575**, áreas **360.500 / 9 532.000 / 2.750** (exactas) |
| 4 | Casos analíticos (prisma, cuña, plano inclinado) con ambos métodos | Prisma, cuña y plano inclinado con mallas (exactos al `float`) y con triangulación exacta (error relativo < 1e-9); mallas finas convergen al exacto (error 3,75 → 0,22 % al pasar de 2 a 0,25 m) |
| 5 | Comando en BricsCAD V25 con Ejemplo03: informe + **2 971 / 20 073** caras (celda 0,5 m) y prueba de Álvaro en AutoCAD | **BricsCAD V25 ✔:** (a) mallas `.MDE` con zonas y mapa: **2 971 + 20 073 caras**, leyenda y 2 zonas (Vol1 1 162.234 / 11 657.001; Vol2 0 / 4 217.729); (b) `.SUP` con celda 1 m: 1 161.985 / 15 877.049 y 774 + 5 154 caras; (c) triangulación exacta: 1 163.184 / 15 878.229, informe y CSV guardados; (d) contorno + tierra vegetal + capas + detalle: 400.607 / 14 506.924 / 2 968.575, informe con capas y detalle de 39 570 filas. **AutoCAD: pendiente de Álvaro** |
| 6 | `CoreTests` verde, sin CAD en el núcleo; README e `ITAYUDA` | ✔ (98 OK con los 11 previos; arquitectura OK; README e `ITAYUDA` con `ITVOLUMEN`) |

## 4. Mediciones en tcpMDT 25 que sostienen el diseño (`Referencias\Analisis_tcp_MDT\06_Observaciones_en_vivo\Funciones_probadas.md`)
§19.1-19.5 (mallas, superficies, opciones), §19.6 (celdas 0,5 y 2 m: ancla y borde), §19.7 (filtro de cotas: solo la 1.ª malla, límites en `double`), §19.8 (mapa: cota de la 2.ª malla, cinco clases, paleta y leyenda), §19.9 (zonas y capas). Las **reglas que se corrigieron al medir** (contorno por los cuatro nodos, y no por un nodo de esquina; borde de la superficie por área recortada) están anotadas allí y en el plan (D-6, D-21).

## 5. Decisiones del plan que cambian el comportamiento y siguen provisionales
- **D-13** límite de 200 millones de celdas. · **D-17** nombre `ITVOLUMEN`. · **D-20** la triangulación exacta no admite contorno, filtro de cotas, capas ni zonas y no aplica la diferencia mínima. · **D-14** informe/CSV con formato propio (UTF-8 con BOM, `;`, punto decimal).

## 6. Reservas
1. **Capas de volúmenes (RF-13):** el reparto (`Separación` = profundidad acumulada, con «Resto») es un diseño propio: tcpMDT solo lo da por su listado externo, no legible. La lista de tcpMDT se ordena sola por «Separación», lo que apoya la lectura como profundidad acumulada, pero no está comprobado.
2. **AutoCAD** sin probar: las fuentes compartidas compilan con los nombres de BricsCAD (copias generadas); falta compilar `src/IMTerra` con las DLL de AutoCAD (en este equipo faltan) y probar el comando.
3. **Una corrección posterior a la prueba en vivo** (tabla de zona con tres filas sin separar, commit `db06201`) compila pero **no se ha vuelto a ver en BricsCAD** (la DLL ya cargada no se puede sustituir sin reiniciar BricsCAD).
4. **Cancelar un cálculo largo con Esc** (detección con `GetAsyncKeyState`) no se ha probado en vivo; sí lo hace el núcleo (prueba de cancelación). La superficie «Actual» del dibujo (ITSUPACT/ITSUPCREAR como primera o segunda) tampoco se ha probado en vivo: solo ficheros.
5. **Pequeñas diferencias con tcpMDT:** las 71 `LINE` de la leyenda y las «líneas de referencia» de las zonas no se dibujan; la altura del texto de la tabla de zona (1 a 2) es una regla propia; `Diferencias Cotas` y las paletas a elegir de tcpMDT no están; color y capa de las celdas «sin volumen» dibujadas (opción) son una elección propia; la conectividad de zonas es por lados (4 vecinas) y el ejemplo no distingue 4 de 8.
6. **Fuera de alcance (según la spec):** perfiles/prismatoide, acopios, parcelas, segmentos y fichero `.MT`.
7. **Icono de la cinta** (glifo 0xEB41, provisional) y orden del panel «Volúmenes»: a validar a ojo en un CAD con la cinta (BricsCAD aún no la muestra).
