# Spec 002 — Infraestructuras desde datos abiertos (Fase A)

**Estado:** Hecha (retroactiva) · **Fase:** A · **Depende de:** 001 · **Estimación:** —

## Contexto y objetivo
Dibujar sobre el plano, sin digitalizar, los edificios y parcelas del Catastro y los ejes de viales del IGN de una zona, a partir de sus servicios WFS INSPIRE.

## Usuarios / actores
Delineantes que preparan planos base.

## Historias de usuario
- H1: Como delineante quiero descargar las huellas de edificios y las parcelas de una zona para no dibujarlas a mano.
- H2: Como delineante quiero los ejes de viales del IGN como punto de partida de los bordes de pista.

## Requisitos funcionales
- RF-1: CUANDO se designe una zona (polígono, lazo, ventana o polilínea), EL SISTEMA descargará de los servicios WFS las huellas de edificios, las parcelas y los ejes de viales que la crucen.
- RF-2: EL SISTEMA dibujará cada tipo en la capa y el color configurados.
- RF-3: SI un elemento ya se importó antes (se reconoce por su identificador), ENTONCES EL SISTEMA no lo duplicará.
- RF-4: EL SISTEMA reproyectará lo descargado al sistema de coordenadas del dibujo (ETRS89 UTM 30, EPSG 25830 por defecto).
- RF-5: SI el servicio no responde, ENTONCES EL SISTEMA informará del motivo sin modificar el dibujo.

## Requisitos no funcionales
Fuentes citadas: Dirección General del Catastro; © IGN (CC BY 4.0). Los ejes del IGN van generalizados, con desfases de 5 a 15 m respecto a la pista real.

## Casos límite
Zona sin edificios; zona fuera de cobertura; servicio lento o caído.

## Fuera de alcance
Edición de lo descargado; cartografía de otras administraciones.

## Criterios de finalización
Prueba de importación y no duplicado en `ITPRUEBA` (con Internet).

## Dudas abiertas
Ninguna.
