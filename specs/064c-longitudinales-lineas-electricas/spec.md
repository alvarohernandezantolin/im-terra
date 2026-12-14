# Spec 064c — Longitudinales ▸ Líneas Eléctricas (catenaria)

**Estado:** Hecha con reservas (11/12/2026; ver `validacion.md`) · aprobada (11/12/2026, «Sí, apruebo»; D-17 a D-21 como se proponen) · **Rama:** `desarrollo_samuel` · **Depende de:**
- 064b (vínculo del perfil `ProfileLink`, `ITPERLON` con `.LON`, `ProfileTools`);
- 016 y 006c (`ITPERLON`, `ProfileDrawer`, datos `PERFIL`);
- 009 (listados);
- 045 (menú).

**Estimación:** 2 días.

## Contexto y objetivo
Tercera parte de la 064: las 3 entradas de *Longitudinales ▸ Dibujo ▸ Líneas Eléctricas* (*Definir*, *Borrar* y *Listar Catenaria*). Sirven para encajar una línea eléctrica aérea sobre el perfil longitudinal: se colocan los apoyos, se cuelga el cable entre ellos y se comprueba que no baja de una distancia mínima al terreno.

El Paso 0 (`Funciones_probadas.md` §86, oráculos en `_pruebas\longitudinales_064c\`) las hizo en tcpMDT sobre Solera, con 3 apoyos.

## Usuarios
Proyectistas de líneas eléctricas (y de caminos o pistas que las cruzan) que necesitan colocar apoyos sobre un perfil y comprobar el gálibo.

## Historias
- **H1:** quiero poner los apoyos sobre el perfil (PK, altura, tipo) y ver la catenaria dibujada.
- **H2:** quiero saber en qué PK el cable baja de la distancia mínima al terreno, y cuánto le falta.
- **H3:** quiero guardar la línea en un fichero, volver a abrirla y listarla.
- **H4:** quiero quitar la catenaria del perfil.

## Lo observado (§86)
- **Cómo se pide:** las tres órdenes piden el perfil (el terreno) y un fichero `.CTN`. El nombre por defecto es el del dibujo.
- **Definir Catenaria:**
  - cuadro «Definición de Líneas Eléctricas»: *Parámetro (K)* 2000, *Distancia mínima al terreno* 5, *Longitud cadena aisladores* 0,5 y la tabla de apoyos (Nombre, PK, Altura, Tipo);
  - botones *Insertar…*, *Designar <*, *Borrar*, *Aceptar*, *Dibujar…*, *Verificar…* y *Anular*;
  - cuadro del apoyo: nombre (numerado solo), PK (con «>>» para designarlo), altura libre 20, ángulo de giro 0, amarre o suspensión.
- **La curva:** en cada vano, una catenaria exacta **z = K·cosh((PK − m)/K) + c**, que pasa por las cabezas de los dos apoyos (terreno en su PK + altura libre). Con Solera y K 2000, el error de ajuste es 0; la parábola se aparta 1 mm.
- **Lo que no cambia el dibujo:** la cadena de aisladores (ni en suspensión) y el ángulo de giro solo se guardan y se listan.
- **Verificar:** recorre la catenaria cada 0,5 m de PK.
  - Si todo cumple, da el aviso «Se cumple el requisito de distancia mínima al terreno».
  - Si no, saca la lista «Catenaria. Errores de distancia» (Pk, Z Catenaria, Z Terreno, Diferencia), con **Diferencia = Z catenaria − Z terreno − distancia mínima**. [K 50: PK 8,000 1238,276 1234,113 −0,837]
- **Dibujar:**
  - un LINE por apoyo, del terreno a la cabeza (capa `CATENARIA_APOYO`, color 2);
  - una LWPOLYLINE con un vértice cada 0,5 m de PK (capa `CATENARIA`);
  - *Verificar* y *Dibujar* dejan el cuadro abierto; *Aceptar* guarda el `.CTN` y *Anular* no.
- **Fichero `.CTN`:** binario, descifrado entero (§86):
  - cabecera de 32 bytes: un entero (1), K, distancia mínima, cadena y número de apoyos;
  - 48 bytes por apoyo: nombre (20 caracteres), PK, altura, ángulo y tipo (0 amarre, 1 suspensión).
- **Listar Catenaria:** ventana con los parámetros y la tabla de apoyos (Nombre, P.K., Altura, Ángulo (g), Tipo), imprimible. No calcula nada por vano.
- **Borrar Catenaria:** borra los LINE de los apoyos y **deja la curva**.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, fichero `.CTN`:** leer y escribir el formato de tcpMDT byte a byte, con ida y vuelta (D-18).
  - Nombres de hasta 19 caracteres; al escribir, el resto del campo va a ceros.
  - Un fichero corto o con un número de apoyos que no cuadra con su tamaño da error claro.
  - [§86: `Solera.CTN` → K 2000, 5, 0,5; apoyos 1 (0; 20; Amarre), 2 (150; 18; Suspensión), 3 (300; 22; Amarre)]
- **RF-2, catenaria de un vano:** dados los PK y las cotas de las dos cabezas y K, la curva z(PK) = K·cosh((PK − m)/K) + c, con m en forma cerrada:
  - m = (a + b)/2 − K·asinh((z_b − z_a) / (2K·senh((b − a)/2K))).
  - [§86: los 603 vértices de `paso0_064c.dxf`, a 1e-4]
- **RF-3, línea completa:** los apoyos se ordenan por PK; la cabeza de cada uno es la cota del terreno en su PK + la altura libre; se muestrea cada 0,5 m de PK (y en los PK de los apoyos), vano a vano.
- **RF-4, verificación:** en cada PK muestreado, la cota del terreno (interpolada en el perfil) y Diferencia = z catenaria − z terreno − distancia mínima. Los puntos con Diferencia < 0 son los errores.
  - [§86: con K 50, la lista de tcpMDT desde PK 8,000]
- **RF-5, listado:** texto con los parámetros y la tabla de apoyos, como `l01_listar.txt`.

### CAD (`src/IMTerra`)
- **RF-6, Definir Catenaria** (`ITPERCATENARIA`):
  - designar el perfil (un terreno con datos `PERFIL`) → `.CTN` (abrir si existe, crear si no; por defecto, el nombre del dibujo) → cuadro.
  - Cuadro:
    - K, distancia mínima y cadena;
    - tabla de apoyos editable (Nombre, PK, Altura, Ángulo, Tipo), con *Insertar*, *Designar <* (un clic en el perfil da el PK de un apoyo nuevo) y *Borrar*;
    - botones *Verificar*, *Dibujar*, *Aceptar* y *Cancelar*;
    - vista previa del perfil con los apoyos y la curva.
  - *Verificar* da el aviso o la lista de errores (Pk, Z Catenaria, Z Terreno, Diferencia) en la ventana de listados.
  - *Dibujar* sustituye la catenaria anterior de ese perfil (D-20).
  - *Aceptar* guarda el `.CTN`; *Cancelar* no.
- **RF-7, entidades:**
  - un LINE por apoyo en `CATENARIA_APOYO` (color 2);
  - una polilínea en `CATENARIA` con los vértices de RF-3, sin repetir los de los apoyos;
  - las dos con el marco del perfil (x = x₀ + PK·escala, y = y₀ + (z − plano de comparación)·exageración);
  - registradas en el vínculo del perfil (064b) como grupo propio, así que *Borrar Perfil* también las quita.
- **RF-8, Borrar Catenaria** (`ITPERCATBORRAR`): designar el perfil → borra los apoyos **y la curva** (D-21).
- **RF-9, Listar Catenaria** (`ITPERCATLISTAR`): perfil (o nada) → `.CTN` → listado de RF-5 en la ventana de listados (con imprimir y exportar, como el resto).
- **RF-10, menú, cinta y ayuda:** las 3 entradas de *Líneas Eléctricas* en el menú y en la cinta (panel «Perfiles»), `ITAYUDA` y README.

## Requisitos no funcionales
- **RNF-1, pruebas del núcleo** (`CoreTests`):
  - lectura de `Solera.CTN`, y escritura idéntica salvo la basura del nombre;
  - los vértices de la curva y los LINE de `paso0_064c.dxf`;
  - la lista de errores con K 50 (los 8 valores observados).
- **RNF-2, sonda `ITPRUEBA064C`** en BricsCAD V25: dibuja `Solera.LON` con `ITPERLON`, carga `Solera.CTN`, dibuja la catenaria y la compara con el DXF de tcpMDT (posiciones relativas al marco); luego *Borrar Catenaria*.
- **RNF-3:** ningún fichero de tcpMDT en el repo. Las pruebas leen los oráculos de `ITCP_PRUEBAS25`. AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- **Menos de 2 apoyos:** *Verificar* y *Dibujar* avisan y no hacen nada.
- **Apoyos fuera del perfil** (PK fuera del terreno): aviso con el nombre; no se dibuja.
- **Dos apoyos en el mismo PK:** aviso; se usan los dos como vano de longitud 0 (sin curva entre ellos).
- **K ≤ 0, distancia o altura negativas:** el cuadro no deja aceptarlas (límites).
- **Perfil sin vínculo** (de otra versión): se dibuja con el marco de los datos `PERFIL`; sin vínculo, *Borrar Catenaria* busca las entidades por sus datos extendidos.
- **`.CTN` de tcpMDT con nombres con basura:** se corta en el primer 0.

## Fuera de alcance
- Dibujar la catenaria desde *Dibujar Perfil* y la guitarra `electrica.GTR` (D-19).
- La cadena de aisladores y el ángulo en el cálculo: tcpMDT tampoco los usa en el dibujo ni en la verificación.
- Cálculos mecánicos del cable (tensiones, temperatura, vano de regulación).

## Decisiones aprobadas con la spec (11/12/2026)
- **D-17, órdenes:** `ITPERCATENARIA`, `ITPERCATBORRAR` e `ITPERCATLISTAR`; la catenaria se registra en el vínculo del perfil.
- **D-18, fichero (cambia la propuesta de la FICHA):** el `.CTN` es binario pero sencillo y está descifrado entero, así que **se lee y se escribe el mismo formato** que tcpMDT, en lugar de uno propio de texto. Así los ficheros pasan de un programa a otro.
- **D-19, fuera de alcance:** la catenaria desde *Dibujar Perfil* y la guitarra `electrica.GTR` (como en la FICHA).
- **D-20, Dibujar:** dibuja aunque no se cumpla la distancia mínima, pero avisa con la lista de errores. Volver a dibujar sustituye la catenaria anterior de ese perfil. (El manual dice que tcpMDT solo dibuja si se cumple; el Paso 0 no lo probó.)
- **D-21, Borrar Catenaria:** borra los apoyos y la curva. tcpMDT deja la curva, que parece un descuido.

## Dudas abiertas (se resuelven en el plan)
- **P-1:** cómo marcar las entidades de la catenaria para *Borrar* sin vínculo: datos extendidos `INGEMISUR_TCP` con «CATENARIA» y el `.CTN`. Propuesta: sí, además del grupo en el vínculo.
- **P-2:** la cota del terreno en cada PK: de la polilínea del terreno dibujada o del `.LON` del vínculo. Propuesta: de la polilínea (vale también sin vínculo); coinciden con el `.LON`.

## Criterios de finalización
1. Las pruebas del núcleo reproducen `Solera.CTN`, la curva y los apoyos de `paso0_064c.dxf` y la lista de errores con K 50.
2. Sonda `ITPRUEBA064C` en verde y pasada en pantalla.
3. Menú, cinta y ayuda al día; `CoreTests` sin fallos nuevos.
