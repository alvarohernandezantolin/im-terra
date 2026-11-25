# Validación — Spec 032b1: Capas de firme, catálogo, factores y medición de capas

**Fecha:** 25/11/2026 · **Spec:** [`spec_032b.md`](spec_032b.md) (Aprobada) · **Plan:** [`plan_032b1.md`](plan_032b1.md) · **Rama:** `desarrollo_samuel` (sin subir)
**Veredicto: cumplida con reservas.** Geometría, superficies y volúmenes se comprueban contra la medición de tcpMDT 25 en Ejemplo10; la capa CAD, con la sonda `ITPRUEBAFIRME` en BricsCAD V25 (informe `firme_probe.txt`, 12 comprobaciones correctas).

## Resultados de las pruebas
- `CoreTests`: solo los 5 fallos previos (faltan ejemplos de MDT 7.5); 13 pruebas nuevas `Firmes:`.
- BricsCAD V25 (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- Sonda `ITPRUEBAFIRME`: catálogo, capas con `.BAK`, medición del segmento de Ejemplo10, salidas CSV y texto, regla de áreas medias, ajustes, cuadro y vistas previas.
- Rendimiento (RNF-2): 10 000 P.K. (30 000 filas) en menos de 5 s (prueba `Firmes: volúmenes…`).

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Capas por vector en el `.ITSEC` (bloque opcional) | `PavementLayersFile`: ida y vuelta con y sin capas; un `.ITSEC` antiguo queda idéntico |
| RF-2 | Validación (espesor > 0, suma ≤ firme con el mensaje del manual, separadores) | `PavementValidation` y `PavementLayersModel` |
| RF-3 | Catálogo `firmes.cat` y materiales `mdt.mtr` | `PavementCatalog` (62 secciones, 16 materiales, `T00-E3-0033` = 0,20 + 0,22 + 0,25) y `CatFile.Apply` |
| RF-4 | Geometría de las capas | `PavementGeometryOracle`: las 8 líneas del primer perfil de `dib_capas_ej10.csv` a 1 mm; caso con peralte construido |
| RF-5 | Superficie de cada capa | 4,254 / 4,818 / 5,652 a 1 mm; suma = firme completo; talud 0 = rectángulo |
| RF-6 | Volumen por P.K. | 116 P.K. del `.fir`: Gravacemento y Suelocemento coinciden (≤ 0,01 m³) en el segmento real de Ejemplo10 (eje + rasante); último P.K. = 0; reglas de distancia, áreas medias y prismatoide |
| RF-7 | Listados | `PavementListing`: por P.K. y por material, «Volumen Total», CSV |
| RF-9 | `ITFIRMECAPAS` e `ITFIRMEMEDIR` | Compilan; sonda recorre las rutinas de ambos; lógica del cuadro en `PavementLayersModel` |
| RF-11 | Panel Segmentos (11 botones; 169 en total), `ITAYUDA`, README | `MenuTests` |
| RF-8, RF-10 | Dibujo de capas y Mediciones de Firmes | **Pasan a la 032b2** |

## Reservas
1. **Mezcla B.:** tcpMDT da **la mitad** del volumen en esa capa (y el total de 6387,679 lo incluye así). IM-Terra da el volumen completo (superficie × distancia); la prueba lo documenta. No se ha encontrado la regla.
2. **Factores de material:** los del oráculo (0,986 / 0,958 / 0,928) no están en `mdt.mtr`; vienen del `.SCC` (binario). IM-Terra usa el esponjamiento de `mdt.mtr`; la prueba aplica los factores del oráculo.
3. **P.K. singulares:** tcpMDT usa los elementos del eje; no añade los vértices de la rasante. Las filas de `.PER`/`.SOB` se incluyen por analogía, sin oráculo.
4. **Capas con pendiente y peralte:** comprobadas solo con casos construidos (sin oráculo de tcpMDT).
5. **Cabeza del firme = rasante del eje:** confirmado con Ejemplo10 (plataforma plana).
6. **Cuadros:** `PavementLayersForm` se construye y se dibuja en la sonda, pero **no se ha recorrido a mano** con clics; las vistas previas sí se ven bien (PNG en esta carpeta).
7. **Ficheros de MDT** (`firmes.cat`, `mdt.mtr`): se leen de la instalación y no se copian al repositorio; sin ellos las capas se definen a mano y las pruebas de catálogo se saltan.
8. **AutoCAD:** no probado.
