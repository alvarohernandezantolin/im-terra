# Validación 062d — Ejes ▸ Listado de Visibilidad

**Fecha:** 10/12/2026 · **Spec:** `spec_062d.md` (D-1 a D-9) · **Plan:** `plan_062d.md` (P-1 a P-5, con P-2 corregido en la T2) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0 bis** (§81): tres viales de prueba hechos en tcpMDT 25 (V1, V2 y V3 en `_pruebas\visib_062d\`), con sus listados de visibilidad:
  - V1 directo (`w01`), V2 directo (`w02`), V2 inverso (`w03`), V2 con desplazamiento 0 (`w04`), V2 con desplazamiento 1 (`w05`) y V3 (`w06`);
  - las tablas *D.Parada* de Solera y Ejemplo14 de la 062c (`v01`, `v03`, `v06`).
- **CoreTests completo:** 638 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos. Cinco pruebas son de la 062d (`Ejes062dTests.cs`):
  - distancia de parada frente a las 204 filas de la tabla de la instalación de tcpMDT, y velocidad equivalente;
  - tabla de parada;
  - visibilidad;
  - texto de las tablas, celda a celda;
  - casos límite.
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA062D`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 18 comprobaciones. El informe y las capturas están en `_pruebas\visib_062d\sonda\`.
  - Monta V1 y V2 como `.ITSEG` y los compara con los listados de tcpMDT.
  - Comprueba los avisos, la lectura y escritura de los ajustes en XML, el cuadro, la ventana con pestañas, el menú, la cinta y la ayuda.
  - Las capturas sirvieron para recolocar los rótulos de la vista previa, que se solapaban. Se repitió dos veces y siguió en verde.
- **Pasada en pantalla** (10/12/2026, todo por pantalla, en una copia de dibujo en `_pruebas\visib_062d\pasada\`):
  - *IM-Terra ▸ Ejes ▸ Utilidades ▸ Listado de Visibilidad…* → selector «Fichero de Vial/Segmentos» → `V2.ITSEG`.
  - Cuadro «Estudio de Visibilidad»: V2, 80 km/h, PK 0 a 700. Se marcó *Inverso* → *Aceptar*.
  - Línea de órdenes: «Listado de visibilidad de «V2» (inverso, 80 km/h, PK 0 a 700): 141 filas; 58 sin la distancia de parada; 52 con visibilidad hasta el final del eje».
  - Ventana «Estudio de Visibilidad» con las pestañas General (9), D.Parada (141) y Visibilidad (141).
  - *Guardar texto…* de la pestaña Visibilidad → `pasada_v2_inv_visib.prn`. Frente a `w03`, 141 filas iguales salvo las 3 conocidas de P-1 (PK 585, 590 y 595).
  - *Tabla en el dibujo* → «Listado dibujado: 141 filas en 2 tablas», en la capa `ITCP-LISTADOS`.
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado y `OSMODE` sin tocar.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 distancia de parada | Las 204 filas (velocidad × inclinación) de la tabla de tcpMDT a 0,001 m. La inversa da la velocidad de Solera (`v01`). Interpolación del fl y aviso fuera de 40-150 km/h | Cumplido |
| RF-2 tabla de parada | `v01`, `v03` y `v06` (Solera directo e inverso, Ejemplo14) y `w01` (V1): PK, radio, Kv, fl, velocidad y distancia iguales; inclinación a 1e-4 % | Cumplido (reserva 3) |
| RF-3 modelo | Terreno del `.TRA` y plataforma con su ancho a la cota de la rasante. Avisos sin rasante, sin transversales o sin sección | Cumplido (reserva 2) |
| RF-4 distancia disponible | V1, V3 y V2 con desplazamiento 0 fila a fila. V2 directo, inverso y con desplazamiento 1 salvo 3, 3 y 2 filas rasantes. Despeje −8,000 y velocidad equivalente. Pared sintética, fila vacía y D = 0 | Cumplido (reserva 1) |
| RF-5 tablas | Texto de *General*, *D.Parada* y *Visibilidad* igual al visor de tcpMDT, celda a celda, salvo *Obstáculo* (D-6) | Cumplido |
| RF-6 `ITEJEVISIBILIDAD` | Selector `.ITSEG`, cuadro con vista previa y valores de tcpMDT por defecto, ajustes `Visib*` en `config.xml` (sonda, en XML) y avisos (sonda); pantalla | Cumplido (reserva 5) |
| RF-7 ventana | Pestañas en la sonda y en pantalla. *Guardar texto* y *Tabla en el dibujo* actúan sobre la pestaña activa. Los demás listados usan el constructor de una tabla, sin cambios | Cumplido |
| RF-8 menú, cinta y ayuda | `MenuTests` (311 botones; menú 338 hechas, 26 en parte, 231 pendientes), `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **V2, filas rasantes (P-1):** 3 filas en `w02` (PK 105, 110 y 115), 3 en `w03` (585, 590 y 595) y 2 en `w05` (195 y 445) difieren de tcpMDT en 10 m. Son visuales que pasan a unos 0,1 m del terreno, unas veces más estrictas que tcpMDT y otras menos. La prueba las fija como diferencias conocidas.
2. **Plataforma sin bombeo ni peralte (P-2 corregido):**
   - tcpMDT pone la calzada a la cota de la rasante en todo su ancho: con el bombeo, V1 daba 18 filas distintas.
   - Por coherencia, tampoco se aplica el peralte; el sobreancho sí ensancha la plataforma.
   - En curvas peraltadas no hay oráculo.
3. **Inclinación en los acuerdos:** tcpMDT la lee de su `.SEG`, que guarda la tangente de algunos acuerdos con más precisión que el `.RAS`. IM-Terra usa el `.RAS` y difiere hasta 1e-4 %. La distancia de parada no cambia a 0,001 m.
4. **Diferencias propias, aprobadas en la spec:**
   - *Obstáculo* dice «Terreno» o «Calzada» en lugar de «Eje» (D-6);
   - el desplazamiento mínimo de 0,5 m es como en tcpMDT (D-5);
   - la velocidad de operación da lo mismo que la de proyecto (D-7).
5. **No comprobado en la pantalla:** que `ITEJEVISIBILIDAD` guarde los valores del cuadro en `config.xml`. La sonda solo prueba que se escriben y se leen en XML; `config.xml` se restauró al acabar la pasada sin mirarlo antes.
6. **Sin oráculo:**
   - Solera: sus secciones del `.SEG` son binarias, así que solo se comprobó su tabla de parada;
   - velocidades distintas de 80 km/h en la visibilidad.
7. **Fuera de alcance (D-3):** *Barreras visuales*, distancia de adelantamiento, otras normativas y los `.SEG` de tcpMDT.
8. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. `ITEJEVISIBILIDAD` da, sobre un segmento `.ITSEG`, las tablas *General*, *D.Parada* y *Visibilidad* de tcpMDT:
- la distancia de parada coincide con la de tcpMDT;
- la disponible coincide fila a fila en los tres viales de prueba, salvo 2-3 filas rasantes por listado en V2 (reserva 1).

Las reservas 2 y 3 son la regla observada de tcpMDT y un límite del `.RAS`. La 5 queda para la próxima vez que se use la orden en pantalla.
