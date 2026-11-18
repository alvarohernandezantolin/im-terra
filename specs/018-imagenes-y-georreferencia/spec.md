# Spec 018 — Imágenes y georreferencia (Fase K)

**Estado:** Hecha (retroactiva) · **Fase:** K · **Depende de:** 001 · **Estimación:** —

## Contexto y objetivo
Insertar y georreferenciar imágenes con fichero de mundo (`.tfw`, `.jgw`, `.pgw`, `.wld`…) o GeoTIFF, como GeoRefImg, y por puntos de control cuando no hay fichero.

## Usuarios / actores
Delineantes que trabajan con ortofotos.

## Historias de usuario
- H1: Como delineante quiero insertar ortofotos ya situadas por su fichero de mundo.
- H2: Como delineante quiero situar con su fichero de mundo imágenes ya enlazadas, y guardar el fichero de mundo de una imagen situada.
- H3: Como delineante quiero georreferenciar una imagen por pares de puntos o líneas de referencia.

## Requisitos funcionales
- RF-1: CUANDO se inserten imágenes, EL SISTEMA usará el diálogo de archivos del CAD, las situará con su fichero de mundo o GeoTIFF, las pondrá en una capa con el nombre del fichero y encuadrará la vista sobre ellas sin preguntar.
- RF-2: EL SISTEMA apagará la rejilla del CAD al insertar o situar imágenes, para que no se dibuje sobre ellas.
- RF-3: SI una imagen no tiene georreferencia, ENTONCES EL SISTEMA la colocará una debajo de otra desde un punto, o preguntará, o la omitirá, según la opción.
- RF-4: CUANDO se pida situar por fichero de mundo (`ITIMGGEO`), EL SISTEMA buscará el fichero junto a la imagen con las extensiones habituales y aplicará posición, escala y giro.
- RF-5: SI el fichero de mundo es sospechoso (píxel no cuadrado fuera de tolerancia, imagen volteada), ENTONCES EL SISTEMA preguntará; SI es erróneo, ENTONCES lo rechazará.
- RF-6: DONDE esté activada la georreferencia automática (`ITIMGAUTO`), EL SISTEMA situará las imágenes enlazadas con los comandos del CAD al terminar el comando.
- RF-7: CUANDO se pida guardar el fichero de mundo (`ITIMGMUNDO`), EL SISTEMA lo escribirá para una o varias imágenes, con copia `.bak` del anterior.
- RF-8: CUANDO se georreferencie por puntos (`ITIMGREF`), EL SISTEMA ajustará Helmert 2D (≥2 pares) o afín (≥3) y mostrará residuos y error medio cuadrático.

## Requisitos no funcionales
La apertura del diálogo de archivos no debe percibirse lenta.

## Casos límite
Imagen sin definición cargada; fichero de mundo con giro (válido); varias imágenes con la misma ruta.

## Fuera de alcance
Reproyección entre sistemas de coordenadas; mosaicos.

## Criterios de finalización
Pruebas de fichero de mundo en `CoreTests` y de colocación, vuelta y giro en `ITPRUEBAPRESENTACION`; validación en pantalla (spec 000, T3.3).

## Dudas abiertas
Ninguna.
