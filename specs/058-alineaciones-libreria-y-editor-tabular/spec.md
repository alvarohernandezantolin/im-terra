# Spec interna 058 — Alineaciones ▸ Librería y editor tabular

**Estado:** Hecha con reservas (05/12/2026; ver `validacion.md`) · aprobada (05/12/2026, Samuel: «Sí, apruebo») · **Fase:** E2 · **Depende de:** 006d (`AxisAlignment`, `AlignmentSolver`, `AlignmentLines`, datos del eje versión 3), 020 (`.EJE`), 056-057 (`TraceElement`, `TraceGroup`, `TraceGroupService`, `TraceJointsForm`), 045 (menú) · **Estimación:** M-L (4 días)

## Contexto y objetivo
Última de las tres specs que completan el menú *Alineaciones* de MDT25:
- 056, dibujo de elementos: hecha.
- 057, edición y agrupación: hecha.
- **058: *Calcular Alineaciones…* (el editor tabular) y *Librería de Alineaciones…*.**

El objetivo:
- editar un eje como lista de **alineaciones tipadas**, con el resultado a la vista, y crearlo o rehacerlo en el dibujo;
- guardar **grupos de elementos** en una librería para volver a dibujarlos en otros proyectos.

## Lo observado y lo que se sabe
**Fuentes:**
- [APP] `Funciones_probadas.md` **§74** (datos en `_pruebas\alineaciones_058\`) y §15 (editor con `Eje1.EJE`).
- [REF] `03_Modulos\Alineaciones.md` §3, §4 y §12; `dialogos_Alin.md` (`libalin`, `la_*`); `ejes.dcl` (`calc_alin`).
- [MSG] `alin.msg`, grupos 21 y 23-27.
- [CÓDIGO] el repo.

**Lo que se sabe:**
- **[APP §74.1] Editor «Cálculo de Alineaciones»:**
  - Se abre con «Seleccione eje o alineacion/Fichero/Nuevo:».
  - **Cabecera:** Velocidad, Instrucción y *A1 A2*.
  - **Pestaña «Alineaciones»:** Tipo (desplegable en la celda), Radio, A1, A2, X(P1), Y(P1), X(P2), Y(P2), Retranqueo, Longitud y Long.(Acoplado).
    - Una fila que no se puede calcular lleva la cabecera roja, y la línea de estado dice por qué [MSG 26].
  - **Pestaña «Eje»:** Alin., tipo de elemento (Cur/Clt/Rec), P.K., X, Y, Azimut, Radio, Parámetro y Longitud.
  - **Botones:** *Subir*, *Bajar*, *Insertar antes/después* (tipo o «<» para designar), *Borrar*, *Invertir*, *Fijar*, *Abrir…*, *Guardar…*, *Dibujar*, *A/L*, ☑ *Calcular* (recalcula al editar), *Aceptar*, *Cancelar* y *Ayuda*.
- **[APP §74.1] Tipos y códigos:**
  - 10 Fija 2P1R, 11 Fija 3P, 20 Móvil, 21 Móvil Especial, 30 Giratoria, 31 Retrogiratoria, 40-43 acopladas y retroacopladas, 50 Enlace.
  - Sus campos, en la tabla del §74.1.
  - Fija 3P pasa a 2P1R al darle datos. «Fija C+R+Az…» no está entre los tipos que se insertan.
- **[APP §74.1] Ficheros:**
  - *Guardar…* escribe el `.EJE` si el eje se calcula y, si no, un **`.ALN`**: solo el bloque de alineaciones, con el centinela −9876543210.123457 para lo vacío.
  - *Abrir…* lee `.EJE` y `.ALN`.
- **[APP §74.1] Botones observados:**
  - *Fijar* convierte una alineación calculada en Fija 2P1R con los puntos del arco calculado.
  - *Invertir* cambia el signo de R e intercambia P1 y P2, **pero no A1 y A2**, y la fila queda sin calcular.
  - *Dibujar* dibuja los elementos del eje **sueltos** en `EJE-ALINEACIONES`.
  - *Aceptar* abre `calc_alin` (Nombre, P.K., Longitud, Velocidad, Categoría, *Exportar*, *Acotar Eje*) y crea el eje en `EJE` con sus alineaciones.
  - *A1 A2* puso A = 75,692 para R 139,853 y A = 478,002 para R 300. Depende de la geometría y **no se sabe la regla**.
- **[APP §74.2] Librería:**
  - Cuadro con Categorías, Elementos y Vista previa (negra en tcpMDT).
  - *Nuevo <* pide un elemento **agrupado** («El elemento no esta agrupado»).
    - Comprueba la continuidad con `comptan`/`compdis` y pregunta si se continúa.
    - Guarda la cadena desde el inicio del grupo hasta el primer corte.
  - *Dibujar…* pide X, Y (o *Designar <*), Azimut y PK, y dibuja los elementos **agrupados** con PK.
- **[APP §74.2] Formato de `libAlin.ini`:**
  - una sección por categoría; `* nombre`; una línea por pieza: `0, L`, `1, R, L` o `2, Re, Rs, A`, con un tabulador delante y 6 decimales;
  - la curva lleva + a izquierdas; la clotoide, los signos de tcpMDT (+ a derechas);
  - solo la forma; elementos ordenados por nombre;
  - copia `.BAK` antes de cada cambio;
  - va en la carpeta de instalación de tcpMDT (`Config\es\`).
- **[CÓDIGO] Ya existe:**
  - **006d:**
    - `AxisAlignment` (Fixed, Rotating, Mobile, Unknown con la línea original);
    - `AlignmentSolver.Solve` (fija 2P1R, giratoria, móvil; `Eje1.EJE` a ≤ 3 mm);
    - `AlignmentLines` (bloque del `.EJE`);
    - los datos del eje versión 3;
    - `ITALINCALCULAR`, que recalcula con un cuadro de opciones.
  - **056-057:**
    - elementos de trazado, grupos, *Convertir a Eje* y el informe de continuidad (`TraceJointsForm`);
    - `TraceElement.FromAxisElement`.

## Usuarios
Proyectistas que definen el trazado por **alineaciones** (fijas, giratorias, móviles) y quieren ajustarlo mirando el eje resultante, o que reutilizan piezas de trazado habituales (vértices tipo, ovoides) de un proyecto a otro.

## Historias
- **H1:** Quiero **abrir un eje** (del dibujo, de un `.EJE` o de un `.ALN`) o empezar uno **nuevo**, y editar sus alineaciones en una tabla viendo el eje que resulta.
- **H2:** Quiero **insertar** alineaciones de cualquier tipo o a partir de elementos dibujados, **subirlas, bajarlas, borrarlas, invertirlas y fijarlas**.
- **H3:** Quiero **guardar** el trabajo aunque aún no se pueda calcular, **dibujar** los elementos y **crear el eje** en el dibujo.
- **H4:** Quiero guardar **grupos de elementos** en una librería por categorías y **dibujarlos** en otro sitio con otro origen, azimut y PK.

## Requisitos funcionales
### Núcleo (`IMTerra.Core`, sin CAD)
- **RF-1, tipos de alineación:**
  - `AlignmentKind` gana los tipos que faltan: Fija 3P (11), Móvil Especial (21), Retrogiratoria (31), Acoplada a P1/P2 (40/41), Retroacoplada a P1/P2 (42/43) y Enlace (50).
  - Cada uno con sus campos (§74.1). El entero final de las acopladas se conserva tal cual.
  - Fija 3P se resuelve como 2P1R por la circunferencia de los tres puntos (D-1).
  - Los demás tipos nuevos **se editan, se guardan y se leen sin perder datos**, pero no se calculan: «Alineación no soportada» [MSG 26,15] (D-1).
- **RF-2, ficheros:**
  - Leer y escribir el **`.ALN`** (solo el bloque de alineaciones) y el bloque del `.EJE`, con todos los códigos y el centinela.
  - Una ida y vuelta da el mismo texto.
- **RF-3, modelo del editor:**
  - Lista de alineaciones con **resultado por fila**: calculada o no, con el mensaje [MSG 26].
  - Operaciones:
    - *Subir*, *Bajar*, *Insertar antes/después* (de un tipo o desde un elemento de trazado: recta o curva → Fija 2P1R con sus extremos y su radio) y *Borrar*;
    - *Invertir* (D-3);
    - *Fijar*: una alineación calculada pasa a Fija 2P1R con P1/P2 en los extremos de su tramo calculado, el mismo R y los mismos A;
    - *A/L*: ver longitudes de clotoide en vez de parámetros.
  - El recálculo usa `AlignmentSolver`.
- **RF-4, librería:**
  - Leer y escribir **`libAlin.ini` con el formato de tcpMDT**: categorías, elementos ordenados por nombre, piezas `0/1/2` con sus signos y `.BAK` antes de cada cambio.
  - Un elemento es la lista de piezas: forma sin posición.
  - De un grupo se toma la cadena desde su inicio hasta el primer corte de continuidad (056-057).
  - **Dibujar** un elemento: las piezas encadenadas desde un origen, un azimut y un PK.
  - Validaciones [MSG 21]: nombres repetidos, caracteres `[ ] *`, «Seleccione antes al menos un elemento de trazado» y «Demasiados elementos» (límite en el plan).

### CAD (`src/IMTerra`)
- **RF-5, `ITALINCALCULAR` (editor):**
  - «Seleccione eje o alineacion/Fichero/Nuevo:».
    - Un eje de IM-Terra con alineaciones abre las suyas.
    - Un eje sin alineaciones o un grupo de elementos: sus elementos como fijas (D-2).
    - *Fichero*: `.EJE` o `.ALN`.
    - *Nuevo*: vacío.
  - Cuadro **«Cálculo de Alineaciones»** con las dos pestañas, las columnas y los botones de §74.1, salvo *A1 A2* (D-4).
    - La vista previa del eje y de la fila elegida va en el propio cuadro.
    - «<» y «…» designan en el dibujo cerrando el cuadro y volviéndolo a abrir, como los cuadros de la 056 (P-4 de la 056).
  - *Cancelar* con cambios pregunta «Se perderán los cambios. ¿Quiere continuar?».
- **RF-6, salidas del editor:**
  - ***Guardar…***: `.EJE` si se calcula, `.ALN` si no.
  - ***Dibujar***: los elementos del eje calculado como elementos de trazado **sueltos** en `EJE-ALINEACIONES`, con los datos `ALIN` (D-5).
  - ***Aceptar***: cuadro **«Calcular Alineaciones»** (Nombre, P.K., Longitud de solo lectura, Velocidad, Categoría y *Exportar*).
    - Crea el eje en la capa de ejes con sus alineaciones (datos versión 3) o **sustituye el eje** del que se partió (D-6).
    - Con *Exportar*, escribe el `.EJE`.
    - Solo se acepta si todo se calcula; si no, se dice qué fila falla.
- **RF-7, `ITALINLIBRERIA`:**
  - Cuadro **«Librería de Alineaciones»**: Categorías (*Nueva…*, *Borrar…*), Elementos (*Nuevo <*, *Borrar…*) y Vista previa dibujada, con *Detalles…* (lista de piezas) y *Dibujar…*.
  - ***Nuevo <***:
    - nombre y designación de un elemento agrupado; «El elemento no esta agrupado» si no lo es;
    - si hay cortes, el informe de continuidad de la 057 y «No todos los elementos seleccionados se pueden agrupar ¿Quiere continuar?».
  - ***Dibujar…***: X, Y (o *Designar <*), Azimut y PK; dibuja los elementos agrupados con su PK (056-057).
  - Borrados con las confirmaciones [MSG 21,7-8].
- **RF-8, fichero de la librería (D-7):** `%APPDATA%\IMTerra\libAlin.ini`.
  - Si no existe y hay uno de tcpMDT (`Config\es\libAlin.ini`), se ofrece importarlo.
  - El de tcpMDT nunca se modifica.
- **RF-9, menú y ayuda:**
  - *Librería de Alineaciones…* pasa a `ITALINLIBRERIA`; *Calcular Alineaciones…* sigue en `ITALINCALCULAR`, ahora con el editor.
  - Botones en la cinta, `ITAYUDA` y README.
  - El cuadro de opciones actual de `ITALINCALCULAR` desaparece; su `Run…` queda para las sondas.

## Requisitos no funcionales
- **RNF-1:** el núcleo (RF-1 a RF-4) se prueba en `CoreTests` con los oráculos de §74 y §15. La configuración no gana nada obligatorio.
- **RNF-2:** recalcular un eje de 100 alineaciones al editar una celda tarda ≤ 300 ms.
- **RNF-3:** AutoCAD y BricsCAD con las fuentes compartidas.

## Casos límite
- **Un `.ALN` o `.EJE` con tipos no soportados:** se abre y se guarda igual; esas filas salen en rojo con «Alineación no soportada».
- **Abrir un eje sin alineaciones** (de rectas, arcos y clotoides): cada elemento pasa a una Fija 2P1R.
  - Las clotoides de un vértice pasan a A1/A2 de la fija de su curva.
  - Las que no se pueden asignar (por ejemplo, entre dos curvas) se dicen.
- ***Fijar*** sobre una fija o sobre una fila sin calcular: no hace nada y se dice.
- **Librería:**
  - con un fichero que no tiene el formato esperado, se avisa y se trata como vacío, sin escribir encima;
  - un elemento que no cabe en el límite: «Demasiados elementos».

## Fuera de alcance
- **Cálculo de los tipos Móvil Especial, Retrogiratoria, Acopladas, Retroacopladas y Enlace**, y el tipo Fija C+R+Az. Sus fórmulas no están en el manual y hay que observarlas con un Paso 0 propio (propuesta: spec 059).
- **El botón *A1 A2*:** su regla no se ha podido deducir (D-4).
- ***Acotar Eje*** (otra orden del menú *Ejes*) y la *Instrucción* como normativa: el campo es solo el texto de la categoría, como en el 006d.
- AutoCAD sin probar en vivo.

## Decisiones (aprobadas el 05/12/2026)
- **D-1, tipos:**
  - Se calculan **Fija 2P1R, Fija 3P (como 2P1R), Móvil y Giratoria**.
  - Los demás tipos se editan y se conservan, pero no se calculan.
  - *Alternativa:* intentar deducir ya sus fórmulas, lo que exige muchos más oráculos y alargaría la 058.
- **D-2, abrir un eje sin alineaciones o un grupo de elementos:** cada recta o curva pasa a una Fija 2P1R con sus extremos y su radio, y las clotoides de los lados, a sus A1/A2. Así cualquier eje de IM-Terra se puede editar en la tabla.
- **D-3, *Invertir*:** cambia el signo de R, intercambia P1/P2 y **también A1/A2**, para que la alineación invertida siga siendo la misma curva.
  - Es una diferencia declarada: tcpMDT no intercambia A1/A2 y la fila queda sin calcular.
- **D-4, *A1 A2*:** no se pone, porque la regla de tcpMDT no es el mínimo de la instrucción y no se ha deducido. Se anota como pendiente.
- **D-5, *Dibujar* del editor:** elementos **sueltos**, como tcpMDT, pero con los datos `ALIN` y en la capa y colores de la 056.
  - Las rectas y curvas de tcpMDT no llevan datos; los de IM-Terra sí, para poder agruparlos después.
- **D-6, *Aceptar* con un eje de partida:** el eje se **sustituye** en el sitio (mismo comportamiento que el `ITALINCALCULAR` actual). Con *Nuevo* o *Fichero* se crea uno nuevo en la capa de ejes.
- **D-7, fichero de la librería:** uno propio, `%APPDATA%\IMTerra\libAlin.ini`, **con el formato de tcpMDT**, para que se pueda copiar entre los dos programas.
  - Se ofrece importar el de tcpMDT, que nunca se escribe.
  - Es una diferencia declarada: tcpMDT lo guarda en su carpeta de instalación.
- **D-8, vista previa de la librería:** IM-Terra dibuja el elemento elegido y *Detalles…* lista sus piezas. tcpMDT deja la vista en negro y *Detalles…* desactivado.
- **D-9, órdenes:** `ITALINCALCULAR` (editor) e `ITALINLIBRERIA`, sin cifras.

## Criterios de finalización
1. **Pruebas del núcleo:**
   - `.ALN` de §74 (`tipos_058.ALN`, `tipos_valores.ALN`): lectura, códigos y campos, e ida y vuelta con el mismo texto;
   - *Fijar* la giratoria 3 de `Eje1.EJE` → P1 418609,456 / 4167267,556 y P2 418632,880 / 4167277,484 a ≤ 5 mm;
   - *Invertir* con A1/A2 intercambiados y el eje igual al de partida;
   - *Dibujar* de `Eje1.EJE` → los 13 elementos de §74.1 a ≤ 5 mm;
   - Fija 3P → 2P1R;
   - **librería:**
     - los grupos «Vertice» y «Ovoide» de §74.2 → el mismo `libAlin.ini` que tcpMDT, texto a texto;
     - dibujar «Vertice» en 420000 / 4168500, azimut 100, PK 50 → recta hasta 420062,3287, clotoide hasta 420088,864 / 4168501,9684, centro del arco 420075,6401 / 4168560,493, PK 50; 112,329; 138,995.
2. **Las dos órdenes en BricsCAD V25:** sonda `ITPRUEBA058` y pasada en pantalla, con *Aceptar* creando el eje que lee `ITEJEINFO`.
3. **Menú:** las 2 entradas cubiertas; el menú *Alineaciones* completo. `CoreTests` sin fallos nuevos.

## Clarificación (revisión propia, 05/12/2026)
- **¿Por qué no `.ALI`?** El manual lo cita, pero tcpMDT 25 guarda `.ALN`. Se sigue lo observado.
- **Signos de la librería:** la curva va al revés que en los datos `ALIN` de IM-Terra (+ a izquierdas). Se convierte al leer y al escribir, y se prueba con los dos grupos de §74.2, uno a izquierdas y otro a derechas.
- **El editor y el eje del 006d:** el editor trabaja sobre el mismo modelo (`AxisAlignment` + `AlignmentSolver`), así que `ITALINEDITAR`, `ITALINLISTAR`, `ITALINIMPORTAR` y `ITALINEXPORTAR` siguen valiendo para el eje creado.

## Dudas abiertas
- Ninguna que bloquee la spec. Quedan anotadas para una spec propia: las fórmulas de los tipos no calculados y la regla de *A1 A2*.
