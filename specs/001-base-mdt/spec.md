# Spec 001 — Base MDT: puntos, superficies, curvado, etiquetas y cotas

**Estado:** Hecha (retroactiva) · **Fase:** base · **Depende de:** — · **Estimación:** —

## Contexto y objetivo
Sustituir las funciones básicas de tcpMDT sin llave USB, leyendo sus ficheros (`.SUP`, `.MDE`, `.PUN`) para seguir trabajando con los proyectos existentes.

## Usuarios / actores
Topógrafos e ingenieros del gabinete.

## Historias de usuario
- H1: Como topógrafo quiero importar, insertar, convertir y exportar puntos para trabajar con mi nube de puntos.
- H2: Como técnico quiero cargar una superficie de tcpMDT o de otras fuentes y obtener cotas y curvas de nivel.
- H3: Como delineante quiero etiquetar las curvas y situar cotas respetando las convenciones de mis planos.

## Requisitos funcionales
- RF-1: CUANDO se importe un fichero de texto o CSV, EL SISTEMA asignará las columnas elegidas (nombre, X, Y, Z, código), aplicará separador, coma decimal y cabeceras y creará los puntos como bloque `ITCP_PUNTO` con atributos y datos extendidos.
- RF-2: EL SISTEMA guardará nombre, cota exacta y código de cada punto en datos extendidos, de modo que exportar no pierda precisión aunque se muestre redondeada.
- RF-3: CUANDO se elija una superficie actual, EL SISTEMA leerá `.SUP`, LandXML, `.MDE`, GeoTIFF o ASC y la recordará en el dibujo.
- RF-4: CUANDO se cree una superficie desde puntos, curvas, polilíneas 3D, caras o textos de cota, EL SISTEMA la triangulará (Delaunay) y podrá guardarla como LandXML.
- RF-5: CUANDO se ejecute el curvado, EL SISTEMA generará curvas normales y directoras con capas, colores y rango configurables.
- RF-6: CUANDO se etiqueten las curvas, EL SISTEMA aplicará el modo elegido (por separación, alineado por la máxima pendiente, manual, líneas de dirección), con máscara con aire y sin tapar cotas ni otros textos.
- RF-7: CUANDO se borren etiquetas, EL SISTEMA distinguirá etiquetas de curvas y cotas aunque compartan capa y borrará la cota con su marcador.
- RF-8: CUANDO se sitúen cotas, EL SISTEMA las colocará en puntos designados, en rejilla o automáticamente en zonas llanas y pistas, sin valores exactos ni solapes.

## Requisitos no funcionales
Lectura verificada con los 11 ficheros de ejemplo de MDT 7.5; etiquetado alineado de 369 columnas en segundos en el plano de CHERCOS.

## Casos límite
Nombres de punto repetidos; cotas en Z=0; terrenos con bancales; vistas bloqueadas en presentación.

## Fuera de alcance
Triangulación con líneas de rotura y escritura de `.SUP` (spec 005).

## Criterios de finalización
`CoreTests` e `ITPRUEBA` en verde. Validación en pantalla de `ITCOTAS` (Zona, Auto, Pistas): spec 000.

## Dudas abiertas
Ninguna.
