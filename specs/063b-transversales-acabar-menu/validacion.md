# Validación 063b — Transversales ▸ lo que falta del menú

**Fecha:** 11/12/2026 · **Spec:** `spec_063b.md` (D-9 a D-14) · **Plan:** `plan_063b.md` (P-1 a P-4) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0** (§83): en tcpMDT 25 sobre copias de Solera en `_pruebas\transversales_063b\`, con el dibujo volcado mediante *Guardar como DXF*. Oráculos:
  - `t01_anadir.dxf` (*Añadir Perfiles*);
  - `t02_proyectar.dxf` y `t02_proyectar_planta.txt` (*Proyectar Puntos en Planta*);
  - `t03_cortes.dxf` y `t03_convertir_cortes.TRA` (*Dibujar* y *Convertir Cortes*);
  - el cuadro de *Propiedades* de `Solera8.TRA`.
- **CoreTests completo:** 649 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos. Cinco pruebas son de la 063b (`Transversales063bTests.cs`).
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA063B`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 21 comprobaciones. Informe en `_pruebas\transversales_063b\sonda\`.
  - Dibuja `Solera8.TRA` con `ITTRADIBUJAR`. *Añadir* `Solera8b.TRA`: los 7 perfiles con los X del terreno y la Y −0,5, como `t01`.
  - Propiedades.
  - Puntos a planta: X, Y y Z de `t02`.
  - Cortes dibujados y convertidos: igual a `t03` byte a byte.
  - Ajustes, vistas previas, menú, cinta y ayuda.
  - El primer intento falló en la comprobación de `t02`: la sonda usaba el desplazamiento redondeado del listado (4,264) en lugar del clic exacto (4,2645). Se corrigió la sonda y pasó.
- **Pasada en pantalla** (11/12/2026, todo por pantalla, en una copia del dibujo de la sonda en `_pruebas\transversales_063b\pasada\`):
  - *IM-Terra ▸ Transversales ▸ Buscar Perfiles* encuadró la matriz.
  - *Propiedades* → designar el eje de un perfil → ventana «Propiedades» (11 filas: título, 7 perfiles, ficheros, PK 0 a 25, 7 cortes y cotas).
  - *Dibujo ▸ Proyectar Puntos en Planta* → cuadro con vista previa → eje del perfil → dos puntos → «2 puntos proyectados en planta» y «LISTADO DE PUNTOS».
  - `config.xml` guardó los ajustes nuevos (`<PlanPoints>`) antes de restaurarlo.
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado y ningún original tocado.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 corte a perfil | Desplazamientos (distancia acumulada al vértice del eje con signo), cotas y códigos `P<n>` y `EJE,P<n>` de `t03`. Rechazo del corte que vuelve atrás (el del PK 40 de tcpMDT), de un punto y sin eje. Sentido invertido con aviso (P-1) | Cumplido |
| RF-2 `.TRA` de cortes | Byte a byte igual a `t03` (núcleo y sonda); `TraFile` lo lee | Cumplido |
| RF-3 propiedades | PK, cortes, mínima y media como tcpMDT; la máxima con todos los perfiles | Cumplido (reserva 1) |
| RF-4 *Añadir* | Vértices como `t01` (núcleo y sonda); registro en el vínculo de la matriz; aviso de los PK que no están (P-2) | Cumplido |
| RF-5 *Propiedades* | Sonda y pantalla | Cumplido |
| RF-6 *Proyectar en Planta* | Las dos filas de `t02` celda a celda; círculos en alzado y en planta (sonda); pantalla | Cumplido (reserva 2) |
| RF-7 *Dibujar Cortes* | Corte dibujado con sus datos y leído de vuelta (sonda) | Cumplido (reserva 3) |
| RF-8 *Convertir Cortes* | Sonda con el eje para el sentido | Cumplido |
| RF-9 menú, cinta y ayuda | `MenuTests` (322 botones; menú 349 hechas, 26 en parte y 219 pendientes); *Esviados* «en parte» → `ITTRADIBUJAR`, *Refuerzo* «no aplica»; `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Propiedades:** tcpMDT busca la cota mínima y la máxima sin el último perfil: con `Solera8.TRA` da 1234,342 y la máxima real es 1234,372 (PK 25). IM-Terra usa todos los perfiles; la prueba comprueba además que, sin el último, salen los valores de tcpMDT. La «media» es (mín + máx)/2, como tcpMDT.
2. **Proyectar Puntos en Planta:** la planta lleva un círculo si no se da un bloque del dibujo (tcpMDT inserta uno de su biblioteca); la matriz tiene que ser de IM-Terra, con vínculo.
3. **Dibujar Cortes:** solo en la sonda, sin pasada en pantalla, porque el dibujo de la pasada no tenía puntos de IM-Terra. Se toma el punto más cercano al clic dentro de un radio, para evitar el clic perdido que estropeó el primer corte del Paso 0.
4. **Diferencias aprobadas:**
   - D-9: *Dibujar Perfiles Esviados* «en parte», apuntando a `ITTRADIBUJAR`;
   - D-10: *Eliminar Refuerzo* «no aplica»;
   - D-12: *Propiedades* sin *Actualizar automáticamente*;
   - P-4: *Añadir* registra lo añadido en la matriz.
5. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. Las siete entradas pendientes de *Transversales* quedan resueltas:
- cinco tienen orden propia, que reproduce los ficheros y dibujos de tcpMDT (el `.TRA` byte a byte);
- *Esviados con segmento* queda «en parte» y *Eliminar Refuerzo* «no aplica».

Con la 063, *Rasantes* y *Transversales* ya no tienen entradas pendientes en el menú.
