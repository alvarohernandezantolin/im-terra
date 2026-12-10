# Validación 063 — Rasantes ▸ lo que falta del menú

**Fecha:** 10/12/2026 · **Spec:** `spec_063.md` (D-1 a D-8) · **Plan:** `plan_063.md` (P-1 a P-6; P-1 resuelta en la T1) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0 y Paso 0 bis** (§82): en tcpMDT 25 sobre copias de Solera y los perfiles de prueba A1-A4 (`_pruebas\rasantes_063\`). Oráculos:
  - `o01` (*Analizar Puntos*);
  - `o02` (*Comparar Rasantes*);
  - `o03`-`o05` (*Copiar Rasante a Terreno*);
  - `o06` (*Adaptar a Longitudinal*);
  - `a01`-`a03` (*Rasante Automática*).
- **CoreTests completo:** 644 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos. Seis pruebas son de la 063 (`Rasantes063Tests.cs`). La prueba de cota roja de la 006c se ajustó a D-5.
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA063`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 25 comprobaciones. Informe y capturas en `_pruebas\rasantes_063\sonda\`.
  - Dibuja los perfiles de Solera y A1 e importa `Solera.RAS`, y ejecuta las rutinas de las seis órdenes frente a los oráculos.
  - Comprueba ajustes, cuadros, vistas previas, menú, cinta y ayuda.
  - Las capturas mostraron vistas previas planas. Se les dio exageración vertical y la sonda se repitió dos veces en verde.
- **Pasada en pantalla** (10/12/2026, todo por pantalla, en una copia del dibujo de la sonda en `_pruebas\rasantes_063\pasada\`):
  - Menú *IM-Terra ▸ Rasantes*: las entradas nuevas ya no dicen «(pendiente)».
  - *Analizar Puntos en Perfil*: designé la rasante, añadí el PK 50,5 escrito (Intro) y uno designado en el perfil con *Designar <* (200,000) y dejé el intervalo 20. Salió el «Listado de Puntos en Perfil» con 19 filas y las pendientes de `o01`.
  - *Revisar Rasante*: Dibujo → designar la rasante → tabla de 7 vértices → *Desplazar cotas…* −1 → *Aceptar*. Mensaje «Rasante «Solera» sustituida: 7 vértices» y rasante redibujada en su sitio.
  - *Rasante Automática*: designé el terreno de Solera. El cuadro propuso los extremos del terreno, con vista previa. Informe: diferencia 0,576 (1,000), tangente 65 (25) y pendiente 3,1 (5,0) → Sí → «Rasante «Automática» dibujada: 6 vértices», con sus filas de guitarra.
  - `config.xml` guardó los ajustes nuevos (sección `<Auto>`) antes de restaurarlo.
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado, `OSMODE` sin tocar y ningún original modificado.
  - Se corrigieron dos detalles vistos en la pasada: el aviso «[Dibujo/Fichero]» salía repetido y la etiqueta de *Desplazar cotas* salía cortada.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 analizar puntos | `o01`: PK, terreno y rasante exactos y pendiente a 1e-6, con la regla de la cuerda de la rasante dibujada (P-1). Lista de PK: unión, redondeo, intervalo sin el final y fichero. Avisos fuera de rango. Sonda con la rasante dibujada y con terreno + `.RAS` | Cumplido (reserva 1) |
| RF-2 comparar | `o02` celda a celda (42 filas, Solera frente a Solera2); tramos, distancias y rasantes que no cubren el rango | Cumplido |
| RF-3 rasante a `.LON` | `o04` y `o05` byte a byte, y desde la rasante dibujada en la sonda; `LonFile` lo lee | Cumplido |
| RF-4 adaptar | Vértices de `o06` (PK, cota, Kv y tangente recalculada) salvo el duplicado de tcpMDT; redibujo y `.RAS` en la sonda | Cumplido (D-6) |
| RF-5 rasante automática | A1 da `a01` (Kv 2500 en el PK 200) y su informe 2,000 / 200,000 / 4,0. A2-A4 con pendiente máxima 5 y 10 cumplen la pendiente, no tienen PK repetidos, saltos ni solapes, y el informe dice lo que no cumplen. Pantalla con Solera | Cumplido (reserva 2) |
| RF-6 órdenes | Las seis rutinas en la sonda; *Analizar*, *Revisar* y *Automática* en pantalla; ajustes en XML y en `config.xml` | Cumplido (reserva 3) |
| RF-7 menú, cinta y ayuda | `MenuTests` (317 botones; menú 344 hechas, 25 en parte y 226 pendientes), `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Analizar Puntos frente a `o01`:**
   - tcpMDT calculó con la rasante de su `Solera.SEG`, no con la del `.RAS`;
   - en el PK 0 su cota de rasante es 1234,053, y la del `.RAS` 1234,047;
   - su cota roja difiere a veces en la última cifra (PK 140: −0,145 frente a −0,14448);
   - la prueba exceptúa esa celda y compara la roja a ±0,001.
2. **Rasante Automática (D-2):** algoritmo propio. Coincide con tcpMDT en el caso limpio (A1), pero no en perfiles irregulares; el heurístico de tcpMDT incumple sus propias restricciones (§82).
3. **Diferencias propias:**
   - *Adaptar*: sin el vértice duplicado; la rasante se designa (su perfil da el terreno) y los PK se pueden escribir; reescribe el `.RAS` solo si se indica (P-5);
   - *Revisar*: tabla propia, sin visor gráfico (P-6);
   - *Comparar*: los nombres van en el título del listado, no al pie;
   - *Dibujar Rasante* sigue «en parte», apuntando a `ITRASIMPORTAR` (D-6).
4. **Cambio visible (D-5):** la cota roja pasa a terreno − rasante, como tcpMDT, en `ITRASLISTAR` y en la fila COTA ROJA de la guitarra; está declarado en el README.
5. **Sin pasada en pantalla:** *Comparar*, *Copiar a Terreno* y *Adaptar* (solo en la sonda).
6. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. Las cinco entradas pendientes de *Rasantes* y *Revisar Rasante* tienen orden propia:
- reproducen los oráculos de tcpMDT celda a celda o byte a byte;
- *Analizar Puntos* difiere solo donde tcpMDT tomó la rasante del segmento;
- *Rasante Automática* es propia y coincide en el caso limpio.

Las reservas 1 y 2 vienen de cómo calcula tcpMDT; la 3 y la 4 son diferencias aprobadas.
