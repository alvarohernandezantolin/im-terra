# Spec 017 — Presentaciones: retícula y escala del cajetín (Fase J)

**Estado:** Hecha (retroactiva) · **Fase:** J · **Depende de:** — · **Estimación:** —

## Contexto y objetivo
Integrar en IM-Terra las rutinas LISP de INGEMISUR `RETICULA` (v6) y `AUTOESC` (v11), con exactamente la misma función. Fuentes de verdad: `RETICULA/MEMORIA_RETICULA_para_HerramientasCAD.md` y `AutoESCALAS/MEMORIA_AUTOESC_para_IngemisurTerra.md`. Criterio rector del usuario: baja resistencia (un clic, sin diálogo en cada ejecución).

## Usuarios / actores
Delineantes que preparan presentaciones.

## Historias de usuario
- H1: Como delineante quiero un marco de coordenadas sobre una ventana, con cualquier giro de la vista.
- H2: Como delineante quiero rellenar la escala del cajetín con un clic dentro de la ventana o tecleándola.

## Requisitos funcionales
- RF-1: CUANDO se ejecute `RETICULA`/`ITRETICULA` y se pinche dentro de una ventana, EL SISTEMA la localizará por contención del punto (descartando la ventana de papel; si hay varias, la de menor área; holgura 0,1) sin designar entidades.
- RF-2: EL SISTEMA pedirá el paso (obligatorio, sin valor por defecto) y los bordes (Ambos, Horizontal, Vertical).
- RF-3: EL SISTEMA deducirá el giro y el centro de la vista de las tres esquinas reales de la ventana pasadas a modelo, no de la variable de giro.
- RF-4: EL SISTEMA dibujará marcas inclinadas con la cuadrícula en los cuatro bordes, coordenadas con punto de miles arriba y a la izquierda, cruces interiores y las etiquetas `X/Y ETRS89` en esquinas opuestas, con las medidas y reglas de omisión de RETICULA v6.
- RF-5: SI una coordenada choca con una etiqueta de eje, ENTONCES EL SISTEMA omitirá el texto y conservará la marca.
- RF-6: EL SISTEMA creará la retícula en la capa `MARCO COORDENADAS`, la bloqueará al terminar y sustituirá la anterior de la misma ventana; `BORRARETICULA` la borrará (una ventana o toda la capa).
- RF-7: CUANDO se ejecute `AE`/`AUTOESCALA`/`ITAUTOESCALA`, EL SISTEMA admitirá en un solo prompt un clic en la ventana (lee su escala) o la escala tecleada (`50000`, `50.000`, `1:50.000`).
- RF-8: EL SISTEMA escribirá `ESC_NUM` y `M1`…`M6` en todas las inserciones del bloque `AE_ESCALAS` de la presentación actual, y sólo de ella, con las fórmulas validadas (E/200, E/100, …; `m` en M6).
- RF-9: EL SISTEMA pasará la inserción y sus atributos a la capa `CAJETIN` y no tocará el bloque `ESCALAS` de tcpMDT.
- RF-10: SI hay capas bloqueadas, ENTONCES EL SISTEMA las desbloqueará durante la actualización, las volverá a bloquear y lo avisará; todo en una sola transacción (un `H` lo deshace).

## Requisitos no funcionales
Vistas en planta; ventanas recortadas se tratan por su rectángulo envolvente.

## Casos límite
Giros de 0°, 25°, 44°/46° (cambio de eje), 90°, 180°, 270°, negativos; cruz tangente al marco (no se dibuja); escala 1:1.000.000; clic fuera de toda ventana.

## Fuera de alcance
Vistas 3D; varias ventanas a la vez; AUTOESC en bloques anidados o xrefs.

## Criterios de finalización
Casos de la memoria en `CoreTests`; 69/69 coordenadas idénticas al LISP sobre `PRUEBA_LISP.dwg`; `ITPRUEBAPRESENTACION` en verde.

## Dudas abiertas
Ninguna.
