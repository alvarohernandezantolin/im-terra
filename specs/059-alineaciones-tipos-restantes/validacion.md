# Validación 059 — Alineaciones ▸ Cálculo de los tipos restantes

**Fecha:** 05/12/2026 · **Rama:** `desarrollo_samuel` · **Resultado:** **cumplida con reservas** (ver «Lo que no queda verificado»)

## Cómo se ha comprobado
- **Núcleo:**
  - 5 pruebas «Alineaciones 059» en `CoreTests` con los oráculos de tcpMDT de §75 (`_pruebas\alineaciones_059\`): cada `.EJE` guardado por el editor de tcpMDT se recalcula desde su bloque de alineaciones y se compara nodo a nodo.
  - Suite completa: **598 bien** y solo los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`).
  - Pruebas antiguas ajustadas al cambio aprobado: 058 (la Móvil Especial ya se calcula; la Fija 3P se queda como 3P) y 006d (la *Distancia* al punto de paso ya se admite).
- **CAD (sonda):** `ITPRUEBA059` en BricsCAD V25 minimizado (05/12/2026, «Ya puedes»): todo correcto a la primera (17). Tras el arreglo de la Fija 3P, segunda pasada con una comprobación más: **todo correcto, 18**.
  - Los 9 oráculos abiertos y calculados en el editor.
  - *Aceptar* un eje con acoplada (10 alineaciones, 14 elementos, 2009,34 m); se vuelve a abrir y da lo mismo.
  - *Guardar* `.EJE`: 16 nodos como tcpMDT (el arco largo en dos) y la línea 40.
  - Fija 3P: se queda como tal con R y punto de paso; *Aceptar* y volver a leer el eje la conserva; *Guardar* `.ALN` con la línea 11.
  - Capturas `pr059_dlg_*.png` revisadas: Móvil Especial con casi la vuelta entera, acoplada R 200 y enlace de 100,000 m en la pestaña «Eje».
- **Pantalla:** BricsCAD V25 con una copia del dibujo de la sonda (`_pruebas\alineaciones_059\pantalla\pantalla059.dwg`), con `ITALINCALCULAR` desde el menú IM-Terra:
  - abrir el eje «Acoplada» del dibujo: 10 alineaciones, «Eje calculado: 14 elementos, longitud 2009.340 m»;
  - cambiar la móvil 7 a **Móvil Especial** en su desplegable: 14 elementos y 4027,229 m, con la vuelta en la vista previa;
  - insertar una **Fija 3P** y *Designar P1 <*: pide «Seleccione el punto inicial:», «Seleccione un punto de paso:» y «Seleccione el punto final:» (como tcpMDT). La fila queda «Fija 3P» con R **+72,500** y P1/P2 = inicial y final;
  - *Aceptar* → «Eje «Acoplada» sustituido: 11 alineaciones, 15 elementos, longitud 4160.876 m.»; en los datos del eje están las líneas 40 y 21.
  - **Defecto encontrado y arreglado:** al volver a abrir ese eje, la Fija 3P salía como 2P1R y sin el punto de paso. El solucionador devolvía la alineación ya convertida. Ahora la devuelve como 3P con su radio; hay una prueba nueva en el núcleo y otra en la sonda.
  - **Segundo arreglo:** el radio de la Fija 3P se calculaba con los cuadrados de las coordenadas UTM y perdía 0,2 mm; ahora se calcula respecto a P1.
  - Al acabar: `OSMODE` 14890, copia guardada en `_pruebas`, BricsCAD cerrado con `QUIT` y `config.xml` restaurado (*Aceptar* guarda el último nombre y la última categoría, como está previsto).
- Compila para BricsCAD V25 (*Completa* y *Mínima*) y está instalada. **AutoCAD no se puede compilar aquí.**

## Precisión frente a tcpMDT
| Oráculo | Nodos del tipo nuevo | Eje entero |
|---|---|---|
| `Eje1.EJE` (sin cambios, referencia) | — | 6,9 mm |
| `t21` Móvil Especial | — (la propia móvil) | 22,5 mm |
| `t31` Retrogiratoria | ≤ 7,2 mm | 11,8 mm |
| `t31_d5` Retrogiratoria con distancia 5 | ≤ 2,5 mm | 11,4 mm |
| `t40` Acoplada a P1 (tres variantes) | ≤ 0,3 mm | 11,4 / 23,2 / 29,1 mm |
| `t41` Acoplada a P2 | 0,0 mm | 20,8 mm |
| `t42` Retroacoplada a P1 | 0,0 mm | 8,9 mm |
| `t43` Retroacoplada a P2 | ≤ 0,6 mm | 17,8 mm |
| `t50` Enlace | 0,0 mm | 10,0 mm |

- Las diferencias del eje entero están **siempre en la tangencia de una móvil con la fija siguiente y en las giratorias**. No son de IM-Terra:
  - `t40_LA100` y `t40_L100_LA100` son la misma geometría (D-2) y tcpMDT da hasta 28 mm de diferencia entre ellos;
  - en `t31` tcpMDT mueve 11 mm la tangencia de la móvil R 400 con la fija 7, que en el `Eje1.EJE` original IM-Terra calcula a 0,0 mm.
- Por eso la prueba exige ≤ 2 mm en los nodos del tipo nuevo (≤ 1 cm en la retrogiratoria) y ≤ 3 cm y 0,011 gon en el resto.
  - **Es más que el 1 cm de P-5.** Se propuso a Samuel dejarlo así y declararlo. Sigue pendiente de su confirmación.

## RF por RF
| RF | Resultado | Cómo |
|---|---|---|
| RF-1 Móvil Especial | Cumplido | `t21`, con la vuelta casi completa (marca `Long`); en pantalla, cambiando el tipo |
| RF-2 Retrogiratoria | Cumplido | `t31`, con A1 calculado |
| RF-3 *Distancia* | Cumplido | `t31_d5` (el arco a 5 m del punto, por fuera); la giratoria usa la misma construcción |
| RF-4 Acopladas | Cumplido | Las cuatro reglas de «Long.(Acoplado)» al milímetro; mensajes de móvil que falta, longitud que falta y longitud negativa |
| RF-5 Enlace | Cumplido | `t50`: el arco R 200 de 100,000 m; mensajes de longitud que falta y de móvil que falta |
| RF-6 Clotoides | Cumplido **en parte** | En acopladas y enlace se rechazan con «…con clotoides: no se admite todavía» (no hay oráculo); en la retrogiratoria, como la giratoria |
| RF-7 Fija 3P | Cumplido | Se queda como 3P en la tabla, en el eje del dibujo y en el `.ALN`; «Designar P1 <» pide los tres puntos con los textos de tcpMDT; R a 0,19 mm del de tcpMDT (el exacto es 139,866119; tcpMDT, 139,866305) |
| RF-8 Arcos largos | Cumplido | Dos nodos en el `.EJE` como tcpMDT e ida y vuelta |
| RF-9 Fijar y estado de las filas | Cumplido | *Fijar* un enlace (prueba); las filas de los tipos nuevos dejan de salir en rojo |

## Diferencias declaradas con tcpMDT
- **La *Longitud* de la acoplada** se guarda pero no interviene en el cálculo (D-2): en tcpMDT su efecto es del orden de su propio ruido.
- **Acopladas y enlace con clotoides:** no se calculan todavía (no hay oráculo).
- **Precisión:** los nodos del tipo nuevo, a ≤ 2 mm (retrogiratoria ≤ 7,2 mm); el eje entero, hasta 29 mm, lo que varía el propio tcpMDT (ver arriba).
- **Fija 3P:** IM-Terra da el radio exacto de los tres puntos; tcpMDT, 0,19 mm distinto.

## Lo que no queda verificado
- **La tolerancia de 3 cm** del eje entero, a falta de que Samuel la confirme (supera el 1 cm de P-5).
- **Acopladas con R 0 (recta)** y **enlaces o acopladas con clotoides:** sin oráculo de tcpMDT.
- **La regla de *A1 A2*** y **Fija C+R+Az:** fuera de alcance.
- **En pantalla no se han probado** las acopladas y el enlace como inserción nueva; sí se han abierto y aceptado desde los oráculos en la sonda y en pantalla.
- **AutoCAD:** no se puede compilar aquí.
