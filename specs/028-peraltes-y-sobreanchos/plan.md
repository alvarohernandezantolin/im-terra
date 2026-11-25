# Plan interno 028 — Peraltes y sobreanchos

**Estado:** Hecha con reservas (23/11/2026)

## Enfoque
Núcleo puro en `src/IMTerra.Core/Road/` (formatos, edición, listado) y `src/IMTerra.Core/Superelevation/` (tablas y generadores), net46 + net8.0, sin CAD, C# 8 sin ValueTuple. Reutiliza `PerFile`/`SobFile` (020), `PlanAxis`/`AxisElement` (006) y `SectionParameters` (007, que ya interpola). La capa CAD sigue el patrón de la 006c y la 007: opciones con cuadro y vista previa, servicio, comandos, panel, sonda.

## Módulos (RF que cubre cada uno)
| Módulo | Contenido | RF |
|---|---|---|
| `Road/PerSobText.cs` | `PerFile.ToText/Write` y `SobFile.ToText/Write` con los formatos `%8.3f %6.3f %6.3f[ B]` y `%9.3f %6.3f %6.3f`, CRLF; `-0.000` → `0.000` solo al escribir | RF-1 |
| `Road/PerSobEdit.cs` | `PerEdit` y `SobEdit`: insertar, borrar, modificar, desplazar PK, invertir (mantiene `B`); valida PK crecientes y sin duplicados | RF-3 |
| `Road/PerSobListing.cs` | Listado por intervalo, PK sueltos o todos los vértices; interpolación (reutiliza `SectionParameters`) | RF-2 |
| `Superelevation/PeralTable.cs` | Lector de tablas `.dat` (`*` nombre, `#` comentario, `@clave=valor`, filas velocidad · radio · peralte) y búsqueda por radio y velocidad con interpolación; tabla propia como texto editable (`SectionText`-style) | RF-4, RF-6 |
| `Superelevation/PeralGenerator.cs` | Eje + velocidad + tabla + bombeo → `PerDocument`; reglas de transición deducidas en T0 | RF-5, RF-6 |
| `Superelevation/SobTable.cs` | Tabla de sobreancho por vehículo (velocidad → radio → sobreancho), texto editable; «Turismo» y «Camión articulado» calibrados | RF-7 |
| `Superelevation/SobGenerator.cs` | Eje + vehículo + velocidad → `SobDocument`: valor pleno por radio, rampa de 30 m, 25 % de 30 m, radio máximo 250 m, intersección de rampas solapadas | RF-8 |
| `IMTerra/UI/PeralSettings.cs`, `PreviewsPeral.cs` | Opciones por comando (sección opcional `Peraltes` de `config.xml`), diagrama de muestra en la vista previa | RF-9, RF-10 |
| `IMTerra/Cad/PeralService.cs`, `Commands/PeralCommands.cs` | Cargar el eje, escribir/leer ficheros, listado y edición en una transacción; `ITPERALGEN`, `ITPERALLIST`, `ITPERALINV`, `ITSOBGEN`, `ITSOBLIST` | RF-9, RF-11 |
| `Cad/PeralProbe.cs` | Sonda `ITPRUEBAPERAL` | Criterio 4 |

## Decisiones de diseño (con la alternativa descartada)
- **Algoritmo del peralte por deducción con oráculo, no por fórmula del manual:** la fórmula de L0 es una imagen ilegible del PDF [REF]; se deduce de `solera.PER` (39 filas) y se valida a la milésima. Alternativa descartada: implementar `B/P*L` y `400*P` tal cual, porque no se sabe qué es `L` ni qué unidad usa `400*P`.
- **Un modelo de «tramos de transición» entre curvas** (entrada, salida, solape con la curva vecina) y no un cálculo curva a curva independiente, porque en Solera la salida de una curva y la entrada de la siguiente comparten recta (PK 37-49) [§35].
- **Sobreancho como función del radio por tabla** (no fórmula L²/R): lo que ve el usuario en tcpMDT es una tabla Radio → Sobreancho por vehículo; la fórmula solo sirve para calibrar el «Turismo» [§35, REF p.439].
- **Intersección de rampas** (no suma ni máximo) cuando se solapan: verificado en PK 123,385 [§35].
- **Escribir `-0.000` como `0.000`:** tcpMDT escribe ambos; al leer-escribir un ejemplo con `-0.000` el byte a byte exige conservar el texto. Se guarda la cadena original de cada fila (`Raw`) y se reescribe tal cual si el valor no se ha tocado [EJEMPLO].
- **Tablas:** `.dat` externo y tabla propia en `config.xml` (D-D); ninguna tabla de tcpMDT en el repo.

## Riesgos
1. **El algoritmo del peralte no reproduce las 39 filas** (alto): la T0 lo deduce de Solera; si no basta, se generan en tcpMDT más oráculos con ejes sencillos (una curva, R y velocidad distintos). Criterio 6 de la spec: si no se reproduce, se para y se consulta.
2. **Tablas de sobreancho de los vehículos** (medio): solo el Turismo está calibrado; el resto se lee en el cuadro *Tabla de Sobreanchos* de tcpMDT (T0).
3. **Clotoides** (medio): Solera no las tiene; se documentan como no observadas y se trata la clotoide como parte de la curva solo si se observa; si no, aviso.
4. **Efecto diábolo y mínimos** (medio): `LongMinBombeo` y `LongMinMaxPer` solo se comprueban donde Solera los ejerce.
5. **Dependencia con la 007:** el peralte fuera del último PK es 0 (regla de la 007); el generador debe escribir el último vértice del eje para que esa regla no se active.

## Estrategia de pruebas
| Prueba (`CoreTests`) | Oráculo | RF |
|---|---|---|
| Leer y reescribir los 6 `.PER` y 5 `.SOB` | Ficheros de `C:\MDT25_Ejemplos` | RF-1 |
| Generar `solera.PER` desde `Solera.EJE` | `solera.PER` (byte a byte) | RF-5 |
| Generar `Solera.SOB` (Turismo, 80) y el de Camión articulado | `Solera.SOB` y `Solera_gen_camion_articulado.SOB` de `_pruebas` | RF-8 |
| Tabla `.dat` (Generica y ES-31IC) | Valores de §4.3 (R 1000 → 4,07; R 500 → 6,32…) | RF-4 |
| Edición, inversión (dos veces = original), PK duplicado | Casos construidos | RF-3 |
| Eje sintético: recta, una curva, dos curvas del mismo signo y de signo contrario | Resultados analíticos (rampas lineales, continuidad, simetría) | RF-5, RF-8 |
| Rendimiento: 10 km, 200 elementos | ≤ 1 s | RNF-2 |
| Sonda `ITPRUEBAPERAL` en BricsCAD V25 y un comando con su cuadro | Informe `peralte_probe.txt` | Criterio 4 |

Se omiten con aviso las pruebas con oráculo si faltan `C:\MDT25_Ejemplos` o `_pruebas` (como en la 007).

## Dependencias y cambios de formato
Sin dependencias nuevas. Sin cambios en formatos de fichero (se escribe el formato ya leído por la 020). Configuración: sección opcional nueva `Peraltes` en `config.xml` (nombre sujeto a que no choque con otra).

## Orden de trabajo
T0 análisis y oráculos (incluye observación en vivo de las tablas de sobreancho y, si hace falta, de ejes sencillos) → T1 escritura y edición de ficheros → T2 tablas → T3 generador de sobreancho → T4 generador de peralte → T5 CAD (ajustes, servicio, comandos) → T6 interfaz (panel, ayuda, README) → T7 sonda y BricsCAD → T8 validación.
