# Validación — Spec 032d1: Intersecciones en bocina, eje y rasante del enlace

**Fecha:** 26/11/2026 · **Spec:** [`spec_032d.md`](spec_032d.md) (Aprobada 26/11/2026; esta parte cubre RF-1 a RF-5 y RF-10) · **Plan:** [`plan_032d.md`](plan_032d.md) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** El eje se comprueba con propiedades geométricas y casos analíticos; **no hay oráculo de entrada de tcpMDT** (los `.SEG` de Ejemplo14 son binarios); los `.EJE`, `.RAS` y `.PER` de sus bocinas se usan como referencia. La capa CAD se comprobó en BricsCAD V25 con la sonda `ITPRUEBAENLACE` (`enlace_probe_032d1.txt`, 19 comprobaciones correctas). La **032d2** (RF-6 a RF-9) no está hecha.

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos previos (faltan ejemplos de MDT 7.5); 7 pruebas nuevas `Intersecciones:`.
- BricsCAD V25 (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- Sonda `ITPRUEBAENLACE`: crea el enlace con las rutinas de `ITENLACECREAR` (recta–curva–recta, clotoide–curva–clotoide y designado), comprueba el segmento y sus datos, la rasante, la alineación dibujada, la referencia de Ejemplo14, los ajustes y las vistas previas.
- Rendimiento (RNF-2): un eje de bocina en menos de 50 ms (medido en 1000 repeticiones).

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Eje de la bocina | `JunctionAxisRcr`/`JunctionAxisClothoid`: cruce a 90° y agudo, enganches a izquierda y derecha; empieza y acaba en los enganches con la dirección de cada vial y es continuo (1e-6 rad); longitud = t₁ + t₂ − 2T + R·Δ (341,416 m en el caso base); clotoides de parámetro A dado; «Designar» acepta un eje tangente y rechaza el que no lo es |
| RF-2 | Errores | Sin intersección (viales paralelos), tangencia fuera del eje, radio que no cabe (con los valores), parámetros de clotoide que no caben, radio nulo |
| RF-3 | Segmento de la bocina | `JunctionSegment`/`JunctionFile`: nombre `<principal>-<secundario>-Final-<lado>`, subcarpeta con `.EJE`, `.ITSEG` y `.ITENL`, relectura, no sobrescribe sin pedirlo, componentes añadidos y sustituidos |
| RF-4 | Rasante del enlace | `JunctionGrade`: extremos a la cota de cada vial en su tangencia, vértices en los cruces con los ejes (con la cota del vial), vértice intermedio, editable con `GradeEdit`, `.RAS` releído igual |
| RF-5 | `ITENLACECREAR`, `ITENLACERASANTE` | Compilan; la sonda recorre las rutinas de los dos (también «Dibujar la alineación») y comprueba el mensaje que remite a `ITENLACECREAR` |
| RF-10 | Panel, ayuda, README, sonda | `MenuTests`: panel Segmentos de 18 botones, 176 en total |
| RF-6 a RF-9 | Transversales, sección con peralte, terreno modificado y sus comandos | **032d2: no hecha** |

## Reservas
1. **Sin oráculo de entrada (D-2):** los datos de Ejemplo14 (`Eje1.SEG`, `Eje2.SEG`, tangencias y enganches) son binarios; el eje de IM-Terra no se contrasta con el de tcpMDT, solo con propiedades.
2. **Referencia de Ejemplo14** (`Funciones_probadas.md` §52): las dos bocinas son rectas–curvas–rectas de radio 10 (la cifra 314,16 de la cabecera es un azimut); **en la bocina izquierda la recta final va en sentido contrario** a la tangente del arco, anomalía que IM-Terra no reproduce.
3. **Enganche:** se toma como desplazamiento numérico normal al eje del vial (el «vector de enganche» de tcpMDT, una elección en el cuadro de vectores de plataforma, no se ha observado).
4. **Sentido de las tangentes:** el que da un punto de intersección por delante de cada enganche (con dos soluciones, la de menor recorrido); regla propia.
5. **Rasante por defecto:** recta entre las cotas de los viales con vértices en los cruces con los ejes y un vértice intermedio; sin acuerdo vertical (se añade al editar). No coincide con la de tcpMDT en Ejemplo14 (vértices «insertados» a 2,5 m del inicio).
6. **Tangencias por número:** los P.K. de tangencia y los enganches se escriben en el cuadro; no hay designación gráfica de los puntos ni de un eje o polilínea en el dibujo (solo `.EJE`).
7. **Segmento incompleto:** el segmento de la bocina lleva eje y rasante; sin longitudinal del terreno, `ITSEGVERIFICAR` avisa hasta la 032d2.
8. **Los cuadros** (`ITENLACECREAR`, `ITENLACERASANTE`) no se han recorrido a mano con clics; se ejecutaron sus rutinas y se dibujaron las vistas previas a PNG.
9. **AutoCAD:** no probado.
