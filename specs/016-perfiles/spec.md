# Spec 016 — Perfiles longitudinales y transversales (Fase I)

**Estado:** Hecha (retroactiva) · **Fase:** I · **Depende de:** 001 · **Estimación:** —

## Contexto y objetivo
Dibujar perfiles longitudinales y transversales de un eje, desde la superficie actual o, si no hay MDT, desde las curvas de nivel del dibujo, con el sentido deseado y marcando los cruces con otras líneas.

## Usuarios / actores
Topógrafos e ingenieros.

## Historias de usuario
- H1: Como técnico quiero el perfil de un eje o de varias líneas apilados, con guitarra y exportación a CSV.
- H2: Como técnico quiero perfiles aunque sólo tenga curvas de nivel antiguas.
- H3: Como técnico quiero elegir dónde está el origen del perfil.
- H4: Como técnico quiero ver en el perfil dónde lo cortan otros perfiles, el límite de cantera, caminos…

## Requisitos funcionales
- RF-1: CUANDO se designen uno o varios ejes, EL SISTEMA dibujará un perfil por cada uno, apilados, con exageración vertical, plano de comparación, guitarra, ordenadas y rejilla opcional.
- RF-2: DONDE el terreno sea «curvas de nivel», EL SISTEMA pasará el perfil por todos los cruces del eje con las curvas de las capas elegidas e interpolará entre ellas.
- RF-3: DONDE se elija una segunda superficie, EL SISTEMA dibujará su perfil en la misma gráfica.
- RF-4: CUANDO se pida un transversal, EL SISTEMA generará secciones a intervalo fijo con anchos izquierda y derecha, cuadro en columnas, guitarra y líneas en planta.
- RF-5: EL SISTEMA ofrecerá cuatro sentidos del eje: como la polilínea, invertido, desde el extremo más cercano al clic de designación y eligiendo el origen después de designar.
- RF-6: SI se invierte el eje de un transversal, ENTONCES EL SISTEMA cambiará también izquierda y derecha.
- RF-7: CUANDO el eje corte otras líneas designadas o líneas de las capas a marcar, EL SISTEMA dibujará un cruce por intersección como línea vertical rotulada con el nombre de la capa y, DONDE se pida, su PK o distancia y su cota.
- RF-8: EL SISTEMA dibujará cada cruce con el color de la línea cortada (el de su capa si es PorCapa).
- RF-9: DONDE se pida, EL SISTEMA exportará los datos a CSV.

## Requisitos no funcionales
Error medio frente al MDT de 0,03 m con curvas de 1 m en el ejemplo de MDT 7.5.

## Casos límite
Curvas a elevación 0; ejes fuera de las curvas; designación por ventana (sin clic): se usa el sentido de la polilínea.

## Fuera de alcance
Rasantes y rasante de proyecto (spec 006).

## Criterios de finalización
`CoreTests` (perfiles, sentido, intersecciones) y `ITPRUEBAPRESENTACION` en verde; validación en pantalla (spec 000, T3.1).

## Dudas abiertas
Ninguna.
