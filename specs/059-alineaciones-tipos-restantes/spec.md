# Spec 059 — Alineaciones ▸ Cálculo de los tipos restantes

**Estado:** Hecha con reservas (05/12/2026; ver `validacion.md`) · aprobada (05/12/2026, «Sí, apruebo»; D-1 a D-5 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:** 058, 006d, 020

## Contexto y objetivo
La 058 dejó el editor «Cálculo de Alineaciones» (`ITALINCALCULAR`) con los 11 tipos de tcpMDT, pero solo calcula Fija 2P1R, Fija 3P, Móvil y Giratoria. Los demás se guardan y se leen, pero dan «Alineación no soportada». Esta spec hace que **se calculen** Móvil Especial, Retrogiratoria, las cuatro acopladas y el Enlace, con el comportamiento observado en tcpMDT (Paso 0, `Funciones_probadas.md` §75).

## Lo observado (§75; oráculos `.EJE` en `_pruebas\alineaciones_059\`)
- **Móvil Especial** (`t21`): la **otra circunferencia** tangente a las dos vecinas. En `Eje1.EJE`, el arco R 400 pasa de 118,8 m a 2394,5 m.
- **Retrogiratoria** (`t31`, `t31_d5`):
  - es la giratoria simétrica: pasa por el punto, se apoya en la **siguiente** (con A2) y **calcula A1** contra la anterior;
  - ***Distancia*** (columna *Retranqueo*): el arco pasa a esa distancia del punto, **por fuera**.
- **Acopladas** (`t40` a `t43`): «Long.(Acoplado)» fija la longitud del arco de la alineación en la que se apoyan:

  | Tipo | Apoyo | Longitud del arco de apoyo |
  |---|---|---|
  | Acoplada a P1 (40) | anterior | Long.(Acoplado), desde su inicio |
  | Acoplada a P2 (41) | anterior | hasta su P2 **más** Long.(Acoplado) |
  | Retroacoplada a P1 (42) | siguiente | desde Long.(Acoplado) **antes** de su P1 hasta su final |
  | Retroacoplada a P2 (43) | siguiente | Long.(Acoplado), hasta su final |

  - La acoplada empieza (o acaba) tangente en ese punto con su radio. Su longitud la fija la **móvil** vecina, que es obligatoria.
  - Su ***Longitud*** apenas influye en tcpMDT (50 o 100 dan el mismo eje a 13 mm).
- **Enlace** (`t50`): tramo **rígido** de R y Longitud dados tras la anterior. La longitud de la anterior y la de la móvil siguiente se ajustan para que todo sea tangente (el arco R 200 mide exactamente 100 m).
- **Fija 3P** (`t11`):
  - pide «punto inicial», «punto de paso» y «punto final»;
  - la línea es `11 X1 Y1 X2 Y2 R A1 A2 Retranqueo Xpaso Ypaso`, con P2 el punto final;
  - la tabla de tcpMDT la sigue mostrando como «Fija 3P»;
  - confirma el supuesto P-2 de la 058.
- **`.EJE`:** un arco de más de 200 gon se escribe como **dos nodos** iguales.

## Requisitos funcionales
### Núcleo (`AlignmentSolver`, sin CAD)
- **RF-1, Móvil Especial:** la circunferencia tangente a las vecinas que **no** elige la Móvil.
- **RF-2, Retrogiratoria:**
  - circunferencia de radio R que pasa por el punto, tangente a la siguiente (con su clotoide A2 si la siguiente es recta);
  - A1 se calcula contra la anterior, como hoy se calcula A2 en la giratoria; si cambia, se avisa como en la giratoria.
- **RF-3, *Distancia*** en la giratoria y la retrogiratoria: el arco pasa a esa distancia del punto, por fuera. Hoy la giratoria la rechaza.
- **RF-4, acopladas:**
  - las cuatro reglas de la tabla;
  - la circunferencia (o recta, con R 0) de la acoplada sale tangente en ese punto;
  - la móvil vecina la une con la siguiente (acopladas) o con la anterior (retroacopladas).
  - Mensajes [MSG 26]:
    - «Acoplada sin solución (la siguiente deberia ser móvil)» y «Retroacoplada sin solución (la anterior deberia ser móvil)»;
    - «No se ha introducido la longitud de la acoplada»;
    - «La longitud de la acoplada no puede ser negativa» (P2 o retro P1 que se queda corta).
- **RF-5, Enlace:**
  - tramo rígido (R y Longitud) pegado al final de la anterior;
  - la longitud de la anterior se busca para que la móvil siguiente sea tangente al final del enlace y a la siguiente;
  - «No se ha especificado la longitud del enlace.» si falta.
- **RF-6, alcance de las clotoides:** en las alineaciones nuevas y en sus vecinas valen las clotoides que el encadenado ya admite (entre recta y curva). En los demás casos sale el mensaje actual «…no se admite todavía».

### Editor y ficheros
- **RF-7, Fija 3P en la tabla:**
  - se queda como «Fija 3P», como en tcpMDT; hoy el editor la convierte en 2P1R al evaluar;
  - el «…» pide inicial, paso y final;
  - se guarda con su línea 11 y el punto de paso.
- **RF-8, `.EJE`:** los arcos de más de 200 gon se escriben en dos nodos, como tcpMDT, y se leen igual.
- **RF-9:** las filas de estos tipos dejan de salir en rojo cuando se calculan. *Fijar* también vale para ellos: pasan a Fija 2P1R con su tramo calculado.

## Requisitos no funcionales
- **RNF-1:** pruebas en `CoreTests` con los oráculos de §75: cada `.EJE` de tcpMDT se recalcula desde sus alineaciones y se comparan los nodos (≤ 5 mm y 10⁻⁴ gon, o la diferencia declarada).
- **RNF-2:** sin órdenes ni configuración nuevas; los datos del eje siguen igual.

## Casos límite
- Una acoplada sin móvil al lado, o con una fija: el mensaje de RF-4 en su fila.
- Long.(Acoplado) que deja el arco de apoyo con longitud negativa: «La longitud de la acoplada no puede ser negativa».
- Móvil Especial cuando solo hay una solución: «Móvil sin solución», como la móvil sin solución.
- Enlace sin solución (la búsqueda no converge): «Enlace sin solución», con su fila en rojo.

## Fuera de alcance
- La regla del botón *A1 A2* (sigue sin deducir).
- Fija C+R+Az (no está en el desplegable de tcpMDT 25).
- Clotoides entre dos curvas en las alineaciones tipadas (como hoy).
- Para qué sirve la *Longitud* de la acoplada: se conserva en el fichero y no interviene en el cálculo (D-2).

## Decisiones (aprobadas el 05/12/2026)
- **D-1, alcance:**
  - se calculan los 6 tipos con lo observado;
  - con clotoides, solo donde el encadenado actual las admite (RF-6).
  - *Alternativa:* exigir A1 = A2 = 0 en acopladas y enlace.
- **D-2, *Longitud* de la acoplada:**
  - se guarda y se edita, pero **no se usa**: en tcpMDT su efecto es del orden del ruido de la iteración;
  - es una diferencia declarada.
- **D-3, arcos largos en el `.EJE`:** en dos nodos, como tcpMDT, para que los ficheros coincidan.
  - *Alternativa:* un nodo, que también es válido.
- **D-4, Fija 3P:** se queda como 3P en la tabla y en el fichero (RF-7), como tcpMDT. El eje la trata como 2P1R.
- **D-5, Móvil Especial:** la «otra» solución se define como la circunferencia que **no** elige la Móvil, sin otro criterio. El oráculo dirá si basta.

## Criterios de finalización
1. **Pruebas del núcleo** con los oráculos de §75:
   - `t21` (Móvil Especial);
   - `t31` y `t31_d5` (Retrogiratoria con y sin distancia);
   - `t40`, `t40_LA100` y `t40_L100_LA100` (Acoplada a P1), `t41` (P2), `t42` (retro P1) y `t43` (retro P2);
   - `t50` (Enlace);
   - `t11` (Fija 3P: lectura, R deducido y ida y vuelta).
   - Nodos a ≤ 5 mm; lo que no llegue se declara con su valor.
2. **En BricsCAD V25:** sonda `ITPRUEBA059` (el editor con cada oráculo, *Guardar* `.EJE` y *Aceptar*) y pasada en pantalla.
3. `CoreTests` sin fallos nuevos.
