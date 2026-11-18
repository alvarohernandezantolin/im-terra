# Guion de pruebas por plataforma

El **mismo guion** se ejecuta en cada CAD (AutoCAD, BricsCAD, ZWCAD): cada fila es un comando, lo que se hace y el resultado esperado (spec 012, RF-8). Se rellena la columna **Resultado** con `OK`, `FALLO` (y el error) o `n/a`. Trabaje con **dibujos de prueba**; las filas que escriben en el dibujo lo indican.

Fecha: ____  Plataforma y versión: ____  Edición: ____  Entorno .NET: ____  Probado por: ____

## A. Arranque y diagnóstico (no modifican el dibujo)
| # | Comando | Qué hacer | Resultado esperado | Resultado |
|---|---|---|---|---|
| A1 | `NETLOAD` | Cargar `IMTerra.dll` | Mensaje «IM-Terra … cargado» sin errores | |
| A2 | `ITDIAG` | Ejecutarlo | Informe en `%TEMP%\IMTerra-diagnostico-<plataforma>.txt`; las pruebas de escritura en `OK` | |
| A3 | `ITAYUDA` | Ejecutarlo (etapa completa) | Lista de comandos `IT…` agrupada por apartados | |

## B. Dibujo de ida y vuelta (RF-11): creado en AutoCAD, leído aquí
Abra **`tests/datos/ida-y-vuelta-autocad.dwg`** (creado con IM-Terra en AutoCAD 2018; contiene 5 puntos de IM-Terra en la capa `ITCP-PUNTOS`).
| # | Comando | Qué hacer | Resultado esperado | Resultado |
|---|---|---|---|---|
| B1 | `ITPUNINFO` | Ejecutarlo | `Puntos: 5 (5 con cota)`; `X: 500000.000 .. 500010.500`; `Y: 4100000.000 .. 4100012.250`; `Z: 100.000 (punto P1) .. 928.130 (punto P5)`; `Códigos: CAMINO 2, CIMA 1, PIE 1, NIVEL 1` | |
| B2 | `ITPUNEXP` | Exportar a CSV (campos por defecto) | 5 filas; P5 con cota 928.13; coordenadas X 500000-500010,5 | |
| B3 | `ITPUNVIS` | Ocultar y mostrar la cota | La cota de los puntos se oculta y se muestra | |

## C. Puntos, superficie y curvado (escriben en el dibujo)
Dibujo en blanco nuevo.
| # | Comando | Qué hacer | Resultado esperado | Resultado |
|---|---|---|---|---|
| C1 | `ITPUNINS` | Aceptar el cuadro y marcar 6 puntos con cotas tecleadas distintas | Bloques `ITCP_PUNTO` con su número y cota | |
| C2 | `ITSUPCREAR` | Superficie desde esos puntos | Triángulos (caras 3D) que cubren los puntos | |
| C3 | `ITSUPZ` | Consultar la cota en un punto | Cota interpolada coherente con los vértices | |
| C4 | `ITCURVAR` | Curvas con equidistancia ≈ 1/4 del desnivel | Curvas normales y directoras en sus capas | |
| C5 | `ITETIQ` | Modo manual: etiquetar una curva | Texto con la cota sobre la curva, con máscara | |
| C6 | `ITCOTAS` | Un clic en el terreno | Cota situada sin valor exacto, sin solapar la etiqueta | |

## D. Perfiles (escriben en el dibujo)
| # | Comando | Qué hacer | Resultado esperado | Resultado |
|---|---|---|---|---|
| D1 | `ITPERLON` | Dibujar una polilínea sobre la superficie; terreno = superficie actual; Aceptar y marcar el punto de inserción | Perfil con guitarra y escala de cotas; sentido como la polilínea | |
| D2 | `ITPERLON` | Terreno = curvas de nivel (capas de C4) y sentido «Invertido» | Perfil a partir de las curvas, con el PK 0 en el otro extremo | |
| D3 | `ITPERTRANS` | Sobre la misma polilínea, cada 10 m | Cuadro de transversales con sus PK | |

## E. Presentaciones (escriben en el dibujo)
Cree una presentación con una ventana y gire su vista 25° (`DVIEW`, `TW`).
| # | Comando | Qué hacer | Resultado esperado | Resultado |
|---|---|---|---|---|
| E1 | `RETICULA` | Clic dentro de la ventana, paso 500 y bordes «Ambos» | Marcas inclinadas, coordenadas con punto de miles, cruces y etiquetas `X/Y ETRS89`; capa `MARCO COORDENADAS` bloqueada | |
| E2 | `BORRARETICULA` | Clic dentro de la ventana | La retícula de esa ventana desaparece | |
| E3 | `AE` | Inserte el bloque `AE_ESCALAS` (de `AutoESCALAS/AE_ESCALAS.dwg`), clic en una ventana a escala 1:10.000 | Atributos `1:10.000`, `0/50/100/150/200/250m`; inserción en la capa `CAJETIN` | |

## F. Imágenes (escriben en el dibujo)
Una imagen cualquiera con su fichero de mundo (`.jgw`, `.tfw`…) o sin él.
| # | Comando | Qué hacer | Resultado esperado | Resultado |
|---|---|---|---|---|
| F1 | `ITIMGINS` | Insertar la imagen | Diálogo de archivos sin demora; imagen situada; zoom sobre ella; rejilla apagada | |
| F2 | `ITIMGGEO` | Sobre una imagen enlazada sin situar | Se sitúa con su fichero de mundo | |
| F3 | `ITIMGMUNDO` | Guardar el fichero de mundo | Se escribe junto a la imagen, con copia `.bak` si existía | |

## G. Actualización
| # | Comando | Qué hacer | Resultado esperado | Resultado |
|---|---|---|---|---|
| G1 | `ITACTUALIZAR` | Ejecutarlo | Sin origen configurado indica cómo hacerlo; no falla | |

## Resumen
Filas `OK`: ___ · `FALLO`: ___ · `n/a`: ___. Fallos importantes (qué impide trabajar): ____
