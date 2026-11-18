# Spec 003 — Árboles y zonas verdes (Fase B)

**Estado:** Hecha (retroactiva) · **Fase:** B · **Depende de:** 001, 018 · **Estimación:** —

## Contexto y objetivo
Detectar arbolado y manchas de vegetación a partir del modelo digital de superficie (MDS) del dron y de la ortofoto, para colocar el bloque de árbol y delimitar las zonas verdes sin hacerlo a mano.

## Usuarios / actores
Delineantes de planos con vegetación.

## Historias de usuario
- H1: Como delineante quiero un árbol en cada copa detectada, con el tamaño de la copa.
- H2: Como delineante quiero el contorno de las zonas verdes, opcionalmente sombreado.

## Requisitos funcionales
- RF-1: CUANDO la superficie actual sea el MDS y haya ortofoto insertada en la zona, EL SISTEMA calculará la altura sobre el terreno por apertura morfológica.
- RF-2: EL SISTEMA clasificará la vegetación con el índice de exceso de verde y un umbral de Otsu.
- RF-3: EL SISTEMA colocará el bloque de árbol del plano en cada máximo local de copa, escalado al radio medido.
- RF-4: EL SISTEMA dibujará el contorno de cada zona verde y, DONDE se haya pedido, un sombreado.
- RF-5: SI ya existen árboles en el dibujo, ENTONCES EL SISTEMA no los repetirá.

## Requisitos no funcionales
Funciona con ortofotos de varios gigapíxeles mediante decodificación reducida.

## Casos límite
Zona sin ortofoto; MDS sin cobertura; copas solapadas.

## Fuera de alcance
Clasificar especies; vegetación baja sin altura medible.

## Criterios de finalización
Prueba de árboles y zonas verdes en `ITPRUEBA`, con segunda pasada sin repetir.

## Dudas abiertas
Ninguna.
