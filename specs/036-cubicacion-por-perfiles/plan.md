# Plan interno 036 — Cubicación por perfiles

**Estado:** Hecha con reservas (25/11/2026)

## Módulos
Núcleo nuevo `src/IMTerra.Core/Volume/` (sin CAD) y adaptadores en `src/IMTerra`:

| Módulo | Contenido | RF |
|---|---|---|
| `CrossVolumeOptions.cs` | `CrossVolumeOptions` (método, PK inicial y final, intervalos incluidos, talud vertical/desmonte/terraplén, prolongar extremos, código de corte, tierra vegetal, superficie mínima, factores, volúmenes de partida, fronteras, eje y curvatura) y `CrossVolumeMethod` | RF-1 a RF-7 |
| `CrossVolumeSection.cs` | Superficie por P.K.: recorte a la zona común, tramos entre vértices y cruces, signo, **descarte de cada tramo menor que la superficie mínima**, centroide de cada área (para Pappus) y anchura; tierra vegetal (rebaja del perfil inicial) | RF-1, RF-3, RF-5 |
| `CrossVolumeTaludes.cs` | Cierre de los perfiles de anchura distinta: vertical, talud de desmonte y de terraplén, prolongar extremos con los dos últimos vértices y código de corte | RF-5 |
| `CrossVolumeCalc.cs` | Recorre los P.K. comunes: superficies con factores, volúmenes acumulados por áreas medias o prismatoide, intervalos de cubicación, fronteras, huecos entre P.K. y avisos; resultado `CrossVolumeResult` (filas y totales) | RF-2, RF-4, RF-6, RF-8 |
| `CrossVolumeCurvature.cs` | Corrección de Pappus: excentricidad del centroide y radio del eje por P.K. (`AxisQuery`), factor `1 − e/R` por área y por intervalo | RF-7 |
| `CrossVolumeReport.cs` | Listado (`ListingTable` de la 009: P.K., Sup.Des., Sup.Ter., Sup.Veg., Vol.Des., Vol.Ter., Vol.Veg.; normal o acumulado), totales y CSV | RF-8 |
| `CrossVolumeDraw.cs` | Plan de primitivas con los dos perfiles superpuestos y las áreas (reutiliza `CrossLayout`/`DrawPlan` de la 034b) | RF-10 |
| `UI/CrossVolumeSettings.cs`, `UI/PreviewsCrossVolume.cs`, `Commands/CrossVolumeCommands.cs`, `Cad/CrossVolumeProbe.cs` | Cuadro con vista previa, comando `ITTRAVOLUMEN`, selección de fronteras, listado en ventana / tabla / CSV, dibujo y sonda | RF-9 a RF-11 |

## Decisiones
1. **Cálculo igual que tcpMDT en lo observado:** tramos elementales con el descarte por superficie mínima, áreas medias y prismatoide `L/3·(S₁+S₂+√(S₁S₂))`, tierra vegetal rebajando el inicial y factores sobre las superficies. Es lo que reproduce 98 P.K. sin diferencias (Funciones_probadas §47). Alternativa descartada: integrar el área exacta (da diferencias de hasta 0,8 m² por P.K.).
2. **Pappus aproximado para la curvatura** (decisión de Samuel): factor `1 − e/R` con e = centroide − eje (positivo al exterior) y R el radio del eje en el P.K.; se declara como aproximación. Alternativa descartada: ajustar por regresión al listado C (sobreajuste a un caso).
3. **Taludes no verticales, fronteras e intervalos por el manual y con casos construidos** (sin observar): se declaran como reserva.
4. **Listado por la tabla de la 009** (ventana, tabla del dibujo, CSV) y **dibujo por la 034b**; sin ventana propia (la de tcpMDT es externa).
5. **Fronteras:** polilíneas en planta; el corte de cada perfil se proyecta con `CrossGenerate` para limitar la distancia a cada lado; sin fronteras se usa todo el perfil.

## Riesgos
- **Curvatura distinta de tcpMDT en curva** → declarada; la prueba exige igualdad en recta y compara con C solo para informar de la diferencia.
- **Taludes y fronteras sin oráculo** → casos construidos y la validación los marca «sin oráculo».
- **Rendimiento** (200 P.K. × 50 vértices en ≤ 0,5 s): cada P.K. es lineal en el número de vértices.
- **Perfiles con distancias repetidas** (cotas dobles): el cálculo por tramos las trata como saltos verticales; casos límite en las pruebas.

## Estrategia de pruebas
| Prueba | Oráculo | RF |
|---|---|---|
| `CrossVolumeSectionTests`: superficies de A y D por P.K. | `_pruebas\cubicacion_036\A_*.txt`, `D_*.txt` (≤ 0,003) | RF-1, RF-3, RF-4 |
| `CrossVolumeCalcTests`: volúmenes y totales de A, B y D | listados y `LEEME.txt` (≤ 0,02; totales exactos) | RF-2, RF-8 |
| `CrossVolumeCurvatureTests`: en recta igual a sin curvatura; en curva Pappus (casos construidos); diferencia con C informada | C | RF-7 |
| `CrossVolumeTaludesTests`, `…LimitsTests`: taludes, intervalos, fronteras, huecos, tolerancias | casos construidos | RF-5, RF-6 |
| `CrossVolumeReportTests`: listado normal y acumulado, CSV | casos construidos | RF-8 |
| Sonda `ITPRUEBATRAVOL` en BricsCAD V25 (Ejemplo03: listado, tabla, CSV, dibujo) | totales de A | RF-9, RF-10 |
| `MenuTests` | nuevas cuentas del panel | RF-11 |

## Dependencias y formatos
Sin dependencias nuevas ni formatos nuevos (el CSV es de salida).
