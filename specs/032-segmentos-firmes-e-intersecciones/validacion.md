# Validación de la spec 032

# Validación — Spec 032a: Segmento de vial propio (contenedor `.ITSEG`, informe, verificación, extraer, conversiones, perfiles)

**Fecha:** 24/11/2026 · **Spec:** [`spec_032a.md`](spec_032a.md) (Aprobada 24/11/2026) · **Rama:** `desarrollo_samuel` (commits `2a4eed5` a `b7f8b38`; sin subir)
**Veredicto: spec cumplida con reservas.** El núcleo se comprueba con propiedades y casos sintéticos (el segmento es un formato propio, sin oráculo de tcpMDT) y con los ficheros de Solera; la capa CAD se comprobó en BricsCAD V25 con la sonda `ITPRUEBASEG`. Las reservas están al final.

## Resultados de las pruebas
- `CoreTests`: **255 OK y 6 fallos previos** (faltan ejemplos de MDT 7.5 y una carpeta de bloques; ninguno nuevo). 11 pruebas nuevas `Segmento:`.
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- BricsCAD V25: **`ITPRUEBASEG` con 22 comprobaciones correctas** (la primera ejecución encontró un fallo en `ITSEGREVISAR`, corregido y repetido) y las nueve vistas previas dibujadas a PNG.
- Rendimiento (RNF-2): un segmento de 5 km con 5 000 transversales se lee y verifica por debajo de 2 s (prueba `Segmento: rendimiento de 5 km`).

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Segmento con eje y longitudinal obligatorios; sección tipo con fichero propio | `RoadSegment.IsValid`, `SectionFile` (`.ITSEC`); mensajes «no tiene eje / longitudinal» |
| RF-2 | `.ITSEG` de texto, rutas relativas, fechas, sin leer `.SEG`/`.SCC` | Ida y vuelta exacta (texto y disco), errores con su línea, rutas con `/` y sin rutas absolutas, `Relative` hacia carpetas hermanas |
| RF-3 | «Automático» | `SegmentAuto` sobre Solera: seis componentes con su rango de PK; carpeta inexistente y vacía |
| RF-4 | Informe por rango de PK | `SegmentReport`: intervalo y singulares sobre Solera (posición del PK 0 y cota 1234,047), tabla de la 009 en texto y CSV; aviso de tcpMDT «debe importar el Eje» |
| RF-5 | Verificación | `SegmentVerify`: códigos `SEG001` a `SEG027`, estado de tres valores; defectos introducidos (sin rasante, rasante corta, fichero ausente, obsoleto, ilegible) detectados uno a uno |
| RF-6 | Extraer conservando el PK original (D-3) | `SegmentExtract`: tramo 100-200 de Solera igual que el original en eje y rasante a 1 mm; acuerdo cortado recalculado exacto a 1e-9 en rasante sintética (siete cortes); extraer y unir a 1 mm; subcarpeta y rutas relativas |
| RF-7 | Segmento ↔ polilínea 3D | Solera: longitud 358,331 m ±2 mm, extremos de §38, las seis pendientes de §38, número de vértices en el rango previsto (588 frente a 533 de tcpMDT); ida y vuelta, duplicados y errores |
| RF-8 | Segmento desde eje y puntos | `SegmentFromPoints` con resultado analítico sobre un eje recto (franja, promedio, extremos del eje) |
| RF-11 | `ITSEGDEFINIR`, `ITSEGINFORME`, `ITSEGVERIFICAR` | Cuadros con vista previa; sonda: define con Automático, no sobrescribe, informa (CSV), verifica |
| RF-12 | Comandos que aceptan segmento | `ITSEC*`: opción «Segmento (.ITSEG)» (sección, peralte y sobreancho). **`ITPERLON`/`ITPERTRANS` no leen ficheros de vial: no hay qué sustituir** |
| RF-13 | `ITSEGEXTRAER`, `ITSEGAPOLILINEA`, `ITSEGDEPOLILINEA`, `ITSEGDEPUNTOS` | Sonda: extrae 100-200, dibuja la polilínea 3D (una entidad, una transacción) y la vuelve a convertir en segmento |
| RF-14 | `ITSEGPERFILES`, `ITSEGREVISAR` reducido | `ITSEGREVISAR` en la sonda; `ITSEGPERFILES` compila y reutiliza `ProfileDrawer`, **sin ejecutar** (pide un punto de inserción) |
| RF-16 | Panel, ayuda y README | Panel «Segmentos» (9 botones; `MenuTests`: 23 paneles, 138 botones), `ITAYUDA` y README |

## Criterios de finalización
1. **Sin oráculo de formato:** ida y vuelta sin pérdida y sin rutas absolutas — cumplido.
2. **Oráculo de tcpMDT:** longitud, extremos y pendientes de §38 — cumplido. **El número de vértices (533) no se reproduce exactamente**: la regla de tcpMDT no se pudo deducir (`Funciones_probadas.md` §40); IM-Terra da 588 con su regla propia.
3. **Propiedades:** extraer y unir a 1 mm, rasante extraída igual en cada PK, verificación exacta sobre defectos introducidos — cumplido.
4. **BricsCAD V25:** `ITPRUEBASEG` correcta y compilación completa y mínima — cumplido; AutoCAD lo prueba Álvaro.

## Reservas
- **No se observaron en tcpMDT** Polilínea 3D→Segmento ni Segmento desde eje y puntos, ni el contenido del Informe con datos ni Revisar: sus reglas son propias.
- **La regla de los 533 vértices** no se deduce (588 con la propia).
- **`.PER` y `.SOB` extraídos** llevan una fila interpolada en el límite con 3 decimales: coinciden con el original a 0,002, no a 1 mm.
- **Un solo `U` por comando:** `ITSEGAPOLILINEA` dibuja en una sola transacción, pero no se probó deshacer a mano; los demás comandos no modifican el dibujo.
- **`ITSEGPERFILES` y los cuadros con diálogo** no se ejecutaron interactivamente (la sonda llama a las rutinas internas).
- **Fuera de alcance** (D-1): marcas viales, gálibo y bloques por PK; visor completo de Revisar (032a-bis); firmes, intersecciones y unidades de obra (032b-d).
- **AutoCAD** sin probar ni compilar (no está instalado).
