# Spec 006 — Ejes con clotoides y rasantes (Fase E1)

**Estado:** Borrador · **Fase:** E1 · **Depende de:** 005, 016 · **Estimación:** 15-25 días

## Contexto y objetivo
Los perfiles actuales trabajan sobre polilíneas. Para obra lineal (pistas, viales, rampas) hace falta un **eje geométrico** con rectas, arcos y clotoides, con sus PK, y una **rasante** (alineación vertical) dibujada sobre el perfil longitudinal.

## Usuarios / actores
Ingenieros de diseño de pistas y viales.

## Historias de usuario
- H1: Como ingeniero quiero definir un eje con rectas, curvas circulares y clotoides de transición y ver sus elementos y PK.
- H2: Como ingeniero quiero trazar la rasante con pendientes y acuerdos verticales sobre el perfil longitudinal.
- H3: Como ingeniero quiero ver la diferencia de cota entre rasante y terreno (cota roja) en cada PK.

## Requisitos funcionales
- RF-1: CUANDO se designe una polilínea de tramos rectos y arcos, EL SISTEMA propondrá un eje con sus elementos geométricos, radios y longitudes.
- RF-2: DONDE se pida clotoide entre una recta y un arco, EL SISTEMA insertará la transición con el parámetro indicado y desplazará el arco según corresponda.
- RF-3: EL SISTEMA calculará el PK, la dirección y el radio de cualquier punto del eje.
- RF-4: CUANDO se definan puntos de rasante (PK, cota), EL SISTEMA trazará tramos de pendiente constante unidos por acuerdos parabólicos del parámetro Kv elegido.
- RF-5: SI una pendiente supera el máximo configurado, ENTONCES EL SISTEMA lo señalará en el perfil.
- RF-6: EL SISTEMA dibujará la rasante sobre el perfil longitudinal y añadirá a la guitarra las filas de cota de rasante y de cota roja.
- RF-7: EL SISTEMA guardará el eje y la rasante en el dibujo para poder reeditarlos.

## Requisitos no funcionales
Precisión de las clotoides mejor que 1 mm en 1 km. Núcleo sin CAD.

## Casos límite
Clotoides que no caben entre dos alineaciones; radios menores que el mínimo; ejes que se cortan a sí mismos; acuerdos que se solapan.

## Fuera de alcance
Normativa de trazado (verificaciones 3.1-IC); peraltes.

## Criterios de finalización
Pruebas numéricas de clotoide, PK y acuerdos en `CoreTests`; eje y rasante de un caso real revisados por un ingeniero.

## Dudas abiertas
- [NECESITA ACLARACIÓN: ¿qué ejemplos reales (ejes y rasantes) se usarán de referencia y cómo los resuelve hoy tcpMDT?]
- [NECESITA ACLARACIÓN: ¿cómo se guarda el eje en el dibujo: polilínea con datos extendidos o entidad propia (compatible con ZWCAD y BricsCAD)?]
