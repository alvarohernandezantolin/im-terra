# Validación de la spec 028

# Validación — Spec 028: Peraltes y sobreanchos (ficheros .PER y .SOB, edición y generación desde el eje)

**Fecha:** 23/11/2026 · **Spec:** [`spec_028.md`](spec_028.md) (Aprobada) · **Rama:** `desarrollo_samuel` (commits `60ea1b3`, `b2ad53f` y el de la sonda corregida con la documentación)
**Veredicto: spec cumplida con reservas.** El peralte generado es **idéntico byte a byte a `solera.PER` (39 filas) y a los seis ejes sintéticos que se generaron con tcpMDT 25 (798 filas)**, y el sobreancho a `Solera.SOB` con Turismo y Camión articulado. Las reservas (abajo) son de alcance: solo 80 km/h observado, sin clotoides, sin otras normas y dos casos sueltos apoyados en un único ejemplo.

## Resultados de las pruebas
- `CoreTests`: **276 OK y 11 fallos previos** (faltan los ejemplos de MDT 7.5; ninguno nuevo). 7 pruebas nuevas `Peraltes:` y `Sobreanchos:`: leer y reescribir, generación frente a los oráculos (Solera + 6 ejes), sobreancho Turismo y Camión, edición, listado, tablas y casos sintéticos con rendimiento.
- Núcleo en net46 y net8.0 y proyecto de **BricsCAD V25** (completa y mínima): 0 errores. AutoCAD no está instalado: no compilado contra sus DLL.
- BricsCAD V25.2: **`ITPRUEBAPERAL` (14 comprobaciones correctas)**, con la vista previa del peralte y del sobreancho dibujada a PNG.
- Rendimiento (RNF-2): 200 elementos (10 km) en pocos milisegundos para el peralte y el sobreancho juntos.

## Oráculos (criterio 1)
| Fichero de tcpMDT | Filas | Resultado |
|---|---|---|
| `Ejemplo11\solera.PER` (Solera, 80 km/h, Carretera general, 2 %) | 39 | idéntico byte a byte |
| `_pruebas\per028\Estres1…6.PER` (ejes sintéticos con rectas de 0 a 60 m, R 300 y 500, curvas de 6 a 60 m, pares del mismo signo y de signo contrario, curva final con cola corta) | 798 | idénticos byte a byte |
| `Ejemplo11\Solera.SOB` (Turismo, 80 km/h) | 16 | idéntico byte a byte |
| `_pruebas\Solera_gen_camion_articulado.SOB` | 16 | idéntico byte a byte |
| Los 6 `.PER` y 5 `.SOB` de los ejemplos y los 6 `.PER` generados | — | leer y reescribir da el mismo fichero |

## RF por RF
| RF | Qué se verificó | Prueba y resultado |
|---|---|---|
| RF-1 | Escribir `.PER` y `.SOB` con el formato de tcpMDT | `PerFile.ToText/Write`, `SobFile.ToText/Write`; leer y reescribir idéntico (conserva el signo del cero) |
| RF-2 | Interpolar y listar por intervalo, PK sueltos y vértices | `PerSobListing` con interpolación lineal y error de PK fuera del fichero; la sonda lista con intervalo de 100 m |
| RF-3 | Insertar, borrar, modificar, desplazar e invertir | `PerEdit` y `SobEdit`: PK crecientes y sin repetidos; invertir dos veces = original (prueba y sonda) |
| RF-4 | Leer tablas `.dat` | `PeralTable` con `*`, `#`, `@…` (las expresiones se ignoran) y filas; interpolación en el radio |
| RF-5 | Generar el `.PER` | Algoritmo deducido de los oráculos (`Funciones_probadas.md` §35.5): transición de 4·P m centrada en el inicio de la curva, meseta ≥ 8 m, curvas próximas del mismo signo (bajada, peralte mantenido, separadas) y de signo contrario (efecto diábolo) |
| RF-6 | Errores con los textos de tcpMDT | «ERROR: Radio del peralte incorrecto» (la curva se deja en bombeo y se avisa) y «El peralte no se puede generar a partir de la tabla seleccionada» (velocidad ausente) |
| RF-7 | Tabla de sobreancho por vehículo | `SobTable` lee los `.tsb` de tcpMDT (Turismo y Camión articulado a 80 km/h calibrados con los ficheros reales) y la tabla propia |
| RF-8 | Generar el `.SOB` | Rampas de 30 m, 25 % dentro de la curva, radio máximo 250 m e intersección de rampas solapadas; Turismo y Camión idénticos |
| RF-9 | 5 comandos con cuadro, vista previa, cinta, menú, `ITAYUDA`, README | Panel «Peraltes» (118 botones en `MenuTests`); la vista previa dibujada en BricsCAD; los comandos con la sonda. **Los cuadros no se abrieron a mano** |
| RF-10 | Entradas y ajustes | Eje designado, tabla `.dat`/`.tsb` o propia (D-D), opciones en `config.xml` (sección `Peraltes`). **La sección escrita en `config.xml` no se comprobó en vivo** |
| RF-11 | Mensajes y resumen de avisos | Eje sin elementos, sin tabla, velocidad o radio ausentes, PK duplicado, no sobrescribir; resumen de los primeros 6 avisos |

## Hallazgos y reservas
- **Solo se observó 80 km/h** y la tabla «Carretera general» (`Generica`); las tablas ES-31IC se leen pero no hay oráculo de su resultado. Otras velocidades usan las mismas reglas sin comprobar.
- **Clotoides:** sin observar. Se agrupan arcos y clotoides contiguos del mismo signo como una sola curva y se avisa.
- **Dos casos sueltos apoyados en un único ejemplo:** la última curva con cola < 8 m y longitud < 16 m (meseta de 2 mm, Solera C7 y `Estres5`) y la igualdad exacta de la recta con L en curvas de signo contrario (`Estres2`, G = 28).
- **Parámetros distintos del bombeo 2 %:** se escalan con `IncL0`/bombeo (tasa 0,25 %/m = B/IncL0), pero solo se observó 2 % y 8 m.
- **Curvas con peralte ≤ bombeo** (radios grandes): se dejan en bombeo sin transición; no observado.
- **Fuera de alcance:** generar desde transversales o dibujo, *Revisar*, *Importar*, normas de otros países, comprobación con el XML. No se reproduce la marca `B` fuera de los vértices `−B/−B`.
- **No hecho:** los cuadros abiertos a mano, el recuento de `U` por comando, AutoCAD.
- **Prueba en vivo:** BricsCAD se cerró y relanzó varias veces (autorizado por Samuel); `config.xml` restaurado y BricsCAD relanzado sin variables de prueba. La primera ejecución de la sonda falló por dos defectos propios que se corrigieron (la velocidad ausente no daba error en un eje sin curvas, y la curva de prueba no cabía).
