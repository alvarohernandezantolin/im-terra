# Validación 064d — Longitudinales ▸ Hojas de Cartografía y Sección en Perfil

**Fecha:** 11/12/2026 · **Spec:** `spec_064d.md` (D-22 a D-28) · **Plan:** `plan_064d.md` (P-1 a P-5) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0** (§87): en tcpMDT 25 sobre copias de Ejemplo08\Resultados en `_pruebas\longitudinales_064d\`, todo por pantalla.
  - Oráculos: `paso0_064d_hojas.dxf` (los 4 marcos), `paso0_064d_perfil.dxf` (perfil en hojas con cartografía automática), `paso0_064d_compuesto.dxf` y la copia de `HOJAS.DAT`.
  - *Sección en Perfil* no se pudo observar en BricsCAD (D-25).
- **Regla de los marcos (P-3)**, deducida con el DXF:
  - la línea media de cada marco pasa por el eje en los PK i·L y (i+1)·L;
  - empieza el solape anterior antes del primero y mide L más los dos solapes;
  - si el PK final se sale del eje, la dirección va al último punto del eje (tcpMDT no prolonga la tangente).
- **CoreTests completo:** 673 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos.
  - Cinco pruebas son de la 064d (`Longitudinales064dTests.cs`).
  - La de los marcos falló al principio en la 4.ª hoja (23 m) por prolongar la tangente más allá del eje; corregido como se dice arriba.
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA064D`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 23 comprobaciones. Informe y vistas previas en `_pruebas\longitudinales_064d\sonda\`.
  - `ITPERHOJAS` con `Solera.EJE`, DIN-A3 y 1:500:
    - los 4 marcos de tcpMDT, con una peor diferencia de 0,5 mm;
    - número de hoja en cada marco y datos extendidos (500, 100, 5, 5, papel 3 y número);
    - *Limpiar Capa*;
    - error con una ocupación mayor que la hoja.
  - `ITSEGPERFILES` de un `.ITSEG` de Solera (componentes de Ejemplo08 y sección tipo «Solera» de IM-Terra): vínculo con la ruta del segmento y 503 entidades.
  - `ITPERSECCION` en los PK 60 y 200 («Sd:1.477 St:0.000» y «Sd:1.607 St:0.000»):
    - iguales a la fila del Listado de Áreas;
    - 2 bloques de 4 entidades, registrados en el vínculo;
    - sin bloque ni marco: 3 entidades sueltas.
  - *Borrar Perfil* quita el perfil y las secciones (508 entidades).
  - El primer intento dio 1 fallo de la propia sonda: borraba con un vínculo leído antes de la última sección. Se recargó el vínculo y pasó.
- **Pasada en pantalla** (11/12/2026, todo por pantalla desde el menú *IM-Terra ▸ Longitudinales*, en `_pruebas\longitudinales_064d\pasada\`):
  - **Hojas:** *Dibujo ▸ Dibujar Hojas de Cartografía* abre el cuadro con vista previa. Con DIN-A3 y 1:500, la vista previa dice 110 m por hoja, solapes 5 y 5 y ocupación 148,5 mm. Con «Fichero» → `Solera.EJE` dibuja 4 marcos en la capa HOJAS, girados y solapados como los de tcpMDT, con su número.
  - **Perfil compuesto:** *Dibujar Perfil Compuesto* (`ITSEGPERFILES`) con el `.ITSEG` y solo la longitudinal da «Longitudinal dibujada (PK 0 a 358.332)».
  - **Sección:**
    - *Dibujo ▸ Dibujar Sección en Perfil* → cuadro con vista previa → designar la guitarra del perfil. Toma el segmento del vínculo sin pedirlo («Segmento: …\Solera.ITSEG»).
    - Dos puntos sobre el perfil dibujan dos secciones como bloque. En el PK 224,999, plataforma en el punto designado, terreno con el desmonte, marco y «P.K.:224.999  Sd:1.394  St:0.000».
  - **Borrar:** *Borrar Perfil* designando el marco de una sección da «Perfil "Solera" borrado: 505 entidades»: el perfil y las 2 secciones.
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado (había cambiado) y `C:\MDT25_Ejemplos` sin cambios.
  - Para encuadrar las hojas hizo falta apagar capas y usar *Zoom Center*, porque el dibujo base tiene entidades muy lejos. No es cosa de la 064d.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 formatos de papel | `HOJAS.DAT` de tcpMDT y valores por defecto iguales (núcleo) | Cumplido |
| RF-2 longitud por hoja | DIN-A3 a 1:500 = 110 m, como tcpMDT (núcleo, pantalla) | Cumplido (reserva 1) |
| RF-3 hojas sobre el eje | Los 4 marcos de tcpMDT a menos de 1 cm (núcleo, sonda, pantalla) | Cumplido |
| RF-4 sección en un PK | Sd y St iguales al Listado de Áreas; texto de tcpMDT; PK más cercano (núcleo, sonda) | Cumplido (reserva 2) |
| RF-5 `ITPERHOJAS` | Cuadro, capa, datos extendidos, número, *Limpiar Capa* (sonda, pantalla) | Cumplido |
| RF-6 `ITPERSECCION` | Segmento del vínculo, bloque o sueltas, marco, texto, registro (sonda, pantalla) | Cumplido (reserva 3) |
| RF-7 `ITSEGPERFILES` con vínculo | Ruta del segmento en el vínculo; *Borrar Perfil* lo reconoce (sonda, pantalla) | Cumplido |
| RF-8 menú, cinta y ayuda | `MenuTests` (347 botones; menú 376 hechas, 26 en parte y 192 pendientes), `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Longitud por hoja:** solo se pudo contrastar con tcpMDT el DIN-A3 a 1:500. Los 100 mm de títulos de guitarra (D-26) pueden no valer para todos los papeles ni guitarras; el valor se puede escribir a mano.
2. **Sección en Perfil sin oráculo de tcpMDT (D-25):**
   - se comprueba contra el Listado de Áreas de IM-Terra;
   - la sección tipo de las pruebas es la «Solera» de IM-Terra, porque el `.SCC` de tcpMDT es binario y no se lee;
   - la forma del dibujo es la de D-28: horizontal 1:1, vertical con la exageración del perfil y rasante del eje en el punto designado.
3. **La sección se calcula en el PK exacto del clic** (224,999 en la pasada), sin redondear. Con la exageración del perfil, un terreno con mucho desnivel hace el marco muy alto.
4. **Diferencias aprobadas:**
   - D-23: la planta dentro de las hojas del perfil, para una spec aparte;
   - D-27: los marcos van a la capa del cuadro (HOJAS), no a la actual como tcpMDT;
   - P-2: el número de hoja se escribe en el marco (tcpMDT no lo escribe).
5. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. Las 2 entradas tienen orden propia:
- *Hojas de Cartografía* reproduce los marcos de tcpMDT;
- *Sección en Perfil* sigue el manual con las áreas de `ITAREAS`.

Con la 064d quedan hechas las 4 partes de la 064 (todas las entradas del menú *Longitudinales* que estaban pendientes). Siguen «en parte» seis entradas que ya hacen otras órdenes (*Obtener Perfil*, *Obtener de Varios Ejes*, *Obtener de Varias Superficies*, *Convertir de Polilínea 3D*, *Convertir de Segmento* y *Dibujar Perfiles en Fases*), y la planta en las hojas del perfil queda para otra spec (D-23).
