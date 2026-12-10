# Validación 062c — Ejes ▸ Convertir Ejes y Revisar Eje

**Fecha:** 10/12/2026 · **Spec:** `spec_062c.md` (D-1 a D-7) · **Plan:** `plan_062c.md` (P-1 a P-6) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0** (§80.2 y §80.3): `Eje1` en los seis formatos de salida de tcpMDT 25 (`c01` a `c06`), vuelta a `.EJE` desde cinco (`r01` a `r05`) y el LandXML del editor de ejes (`e02`).
- **Paso 0 bis** (P-1 del plan, §80.5): `Solera.EJE` (empieza en recta, curvas contiguas, sin cabecera) y `N4.EJE` (clotoides de entrada y salida a derechas e izquierdas) en los seis formatos (`c11` a `c16`, `c21` a `c26`). Vuelta desde Topograph y Tritón (`r14`, `r15`, `r24`, `r25`).
- **CoreTests completo:** 633 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos. Diez pruebas son de la 062c (`Ejes062cTests.cs`).
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA062C`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 28 comprobaciones. El informe y las capturas están en `_pruebas\ejes_062c\sonda\`.
  - Los dos primeros intentos fallaron en la misma comprobación: comparaba el eje del dibujo con los nodos de `Eje1.EJE` a 0,01 mm.
  - El eje del dibujo recalcula los nodos con su geometría. Por eso se aleja hasta 7 mm del `.EJE` después del quiebro de 0,0033 gon que el propio `Eje1` de tcpMDT tiene en el PK 469,788 (comportamiento de la 060).
  - La sonda compara ahora la conversión con los nodos del eje del dibujo y solo informa de la diferencia con el `.EJE`.
- **Pasada en pantalla** (10/12/2026, todo por pantalla, en una copia de Solera):
  - El menú *IM-Terra ▸ Ejes ▸ Utilidades ▸ Convertir Ejes…* ya no dice «(pendiente)».
  - Cuadro «Conversión de Ficheros de Ejes» → Tritón → *Convertir desde MDT…* → «Seleccione eje/Fichero [Fichero]:» → `Eje1.EJE` → propone `Eje1.CL` → «Eje escrito en … 13 tramos, PK 0.0000 a 751.5002».
  - *Convertir a MDT…* (Tritón) → `vuelta.EJE` → «Velocidad <80.0000>:» 100 → «Categoría <Generica>:» Intro → eje dibujado con los avisos de quiebro que trae `Eje1`.
  - *Revisar Eje…* designando ese eje → «Revisar Eje - vuelta» con velocidad 100 → *Desplazar P.K.…* 1000 → *Invertir* → *Aceptar* → «Eje sustituido. Eje «vuelta»: 13 elementos, longitud 751.5 m (PK 1000 a 1751.5)».
  - *Revisar Eje…* → *Fichero* → `e02_editor_landxml.xml` (14 nodos) → *Insertar…* (R 200, 30 m) → *Aceptar* → «Guardar eje» → `revisado.EJE`, 14 tramos.
  - La capa `EJE` estaba apagada y congelada en el dibujo de Solera; se encendió desde el panel de capas.
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado y `OSMODE` sin tocar.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 modelo común | Los seis formatos leen y escriben la lista de nodos del `.EJE`; los lectores dan un `EjeDocument` que `AxisEje.FromDocument` convierte en eje | Cumplido |
| RF-2 escritores | Las 18 salidas de tcpMDT (`Eje1`, Solera y N4) campo a campo: textos iguales, números a ±1 en el último decimal y signo del cero igual; diferencias solo las declaradas abajo | Cumplido (reservas 1 a 3) |
| RF-3 lectores | Leer `c01` a `c06` da los nodos de `Eje1` a la precisión del formato. El LandXML del editor de tcpMDT (`e02`) también. LandXML con dos alineaciones, `staStart` 100, espiral `cubic` (rechazo), pies (rechazo) y sin alineaciones (rechazo) | Cumplido |
| RF-4 sin pérdidas propias | Ida y vuelta por los seis formatos de `Eje1`, Solera, N4, N5 (clotoide de vértice), un ovoide, un eje que empieza en clotoide y ejes de un tramo. Vueltas de tcpMDT `r01` a `r05` y `r14` a `r25`. Cabecera con velocidad y categoría; *Revisar Eje* conserva las 9 alineaciones si no se tocan los nodos | Cumplido (reserva 4) |
| RF-5 `ITEJECONVERTIR` | Sonda (los seis formatos de ida y de vuelta, eje del dibujo, dibujo del de Inroads) y pantalla | Cumplido |
| RF-6 `ITEJEREVISAR` y tabla | Sonda (`Append`, `ShiftPk`, `Reverse`, guardar `.EJE` y LandXML, eje del dibujo) y pantalla (eje del dibujo y LandXML) | Cumplido |
| RF-7 menú, cinta y ayuda | `MenuTests` (310 botones; menú 337 hechas, 26 en parte, 232 pendientes), `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Correcciones de fallos de tcpMDT (D-4):**
   - Inroads y Topograph escriben como curva la que empieza en el PK 0; tcpMDT la escribe como recta, y Topograph además omite la clotoide siguiente.
   - Al leer Inroads, la A sale de la longitud y de los radios contiguos, no de la longitud sola.
   - Las conversiones `.EJE` → `.EJE` de *Revisar Eje* conservan el bloque de alineaciones.
   - *Revisar Eje* guarda el mismo LandXML que *Convertir*.
2. **LandXML:**
   - `Application` dice IM-Terra (P-4).
   - Las líneas acaban en CRLF; tcpMDT escribe CR CR LF porque escribe CRLF en modo texto.
   - `tanLong`/`tanShort` difieren hasta 3e-8 de los de tcpMDT, porque se calculan con la clotoide exacta y tcpMDT usa una serie.
   - El centro de la curva de R 1000 de Solera difiere 4,5e-5 m. El de su Tritón y el nuestro salen del inicio y el azimut; no se ha encontrado cómo lo calcula su LandXML.
3. **Tritón:** el ángulo central empaquetado puede salir 26°59'59,99999" en tcpMDT y 27°00'00,00000" en IM-Terra: es el mismo ángulo con otro redondeo, y la prueba lo compara desempaquetado.
4. **Precisión de cada formato:** LandXML y Clip, 6 decimales; Tritón, 4 en el PK; Ferrovial, 4; Inroads, 3-4; Topograph, 3. Los de 3 o 4 decimales no devuelven el eje exacto: la A se recalcula y `AxisEje` avisa de los nodos que no casan.
5. **Sin oráculo:**
   - clotoide entre dos radios (ovoide) en cualquier formato: solo ida y vuelta propia;
   - LandXML de otros programas (Civil 3D, Istram): se leen `Line`, `Curve` y `Spiral clothoid` con Start, End, Center y PI.
6. **Fuera de alcance (D-2):**
   - los otros seis formatos de entrada de tcpMDT;
   - guardar como DXF o JPG en *Revisar Eje*;
   - visor propio;
   - *Listado de Visibilidad*, que pasa a la 062d.
7. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. *Convertir Ejes* escribe los seis formatos como tcpMDT en los tres ejes observados y los lee de vuelta sin pérdidas propias. *Revisar Eje* abre un eje, un `.EJE` o un LandXML en la tabla con *Insertar*, *Desplazar P.K.* e *Invertir*. Las reservas 1 a 3 son correcciones o diferencias menores declaradas; la 4 y la 5 son límites de los formatos y casos sin oráculo.
