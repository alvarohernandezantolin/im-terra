# Tareas 054 — Puntos ▸ Modificar y localizar

Spec `spec_054.md` (aprobada 03/12/2026) · Plan `plan_054.md` (aprobado 03/12/2026) · Rama `desarrollo_samuel`. Pruebas primero.

- [x] **T0** Pruebas del núcleo (`tests/CoreTests/Puntos054Tests.cs`) con los valores de §70 y `_pruebas\puntos_054\` (`Demo1.pun`, `Demo1_ejes.PUN`, volcados `q0`, `q6x`, `q6z`); registro en `Program.cs`. (RF-1 a RF-6)
- [x] **T1** `PointLocate` (búsqueda y vista 2 × margen) y `PointScale` (altura por escala, factor, bloques que coinciden y con qué punto). (RF-1, RF-2, D-3)
- [x] **T2** `Uncertainty` (asignar con y sin sobrescribir, eliminar, recuento) y `Transform.Rotate3D` (los 101 puntos de §70 en X y en Z, eje Y, sin cota). (RF-3, RF-4, D-6)
- [x] **T3** `AxisSwap`: operación, avisos, `KeepsPlan`/`MirrorsPlan`, fichero `Demo1.pun` → NXYZ con nombre, código y 3 decimales frente a `Demo1_ejes.PUN`. (RF-5, D-5, P-3)
- [x] **T4** `PointStyle` (por defecto = `ITCP_PUNTO` actual) y `PointSymbol` (20 símbolos). Rendimiento y `MenuTests`. (RF-6, RNF-3)
- [x] **T5** CAD: `PointModifyService` (hipervínculos, `ITCP_INC`, escala del punto entero y de bloques, formato, símbolo, polilíneas) y `CadUtil.EnsureRegApp(nombre)`. (RF-8 a RF-13, D-1, D-2, D-4, D-7, P-4)
- [x] **T6** `PointModifyCommands`: `ITPUNBUSCAR`, `ITPUNHIPER`, `ITPUNESCALA`, `ITPUNINC`, `ITPUNFORMATO`, `ITPUNGIRARTRESD`, `ITPUNEJES`; línea de `ITPUNINFO`. (RF-7 a RF-13, P-1, P-2)
- [x] **T7** `PointModifySettings`, `PreviewsPointModify`, `HyperlinkListForm`. (RF-9 a RF-13)
- [x] **T8** Menú, cinta, `ITAYUDA`, README; sonda `ITPRUEBA054` (incluida RNF-2). (RF-14, RNF-2)
- [x] **T9** Compilar BricsCAD, instalar, sonda en verde, pasada en pantalla (con aviso), `VALIDACION_054.md`, estados y copia a `im-terra\specs\054-puntos-modificar-y-localizar\`. (todos)

## Notas (03/12/2026)
- T0-T4: el núcleo se escribió a la vez que sus pruebas (no hubo una pasada «en rojo» separada). `Puntos054Tests.cs`: 7 pruebas en verde. El giro 3D se comprueba con los **101 puntos** de los volcados de tcpMDT (`q0` → `q6x` → `q6z`), no solo con el punto 5.
- **Hallazgos al comparar con `Demo1_ejes.PUN`:** tcpMDT **sí conserva el código** (el texto tras la Z), pierde nombre y decimales (redondea a enteros), y **al punto 112, que no tiene código, le pone el del anterior («LBD»)**: otro defecto que no se copia. `AxisSwap.Format` añade un campo de código al final de los formatos que no lo tienen, para conservar lo que siga a las columnas.
- Nombre de orden: `ITPUNGIRAR3D` no vale (las órdenes solo llevan letras, `MenuTests`); pasa a **`ITPUNGIRARTRESD`**, como `ITROTTRESD`. Cambiado en spec, plan y tareas.
- `SettingsPanel`: una opción con `[RefreshProperties]` vuelve a leer las demás (la escala recalcula la altura a la vista en el cuadro de `ITPUNESCALA`). `ScaleEditOptions.Scale` no se guarda (lo hace `ScaleValue`): leer la configuración no recalcula la altura.
- `PointEditCommands.ChoosePoints` y `Apply` pasan a `internal` para usarlos desde `PointModifyCommands`.
- Menú 283 hechas / 58 en parte / 254 pendientes; cinta: Edición de puntos 25 botones, 255 en total. Compila para BricsCAD V25 (*Completa*) e instalada (0 errores; `config.xml` sin cambios).
- T9 (sonda, con permiso de Samuel: «Sí, lanza la sonda»): primera pasada con 1 fallo, el alto de la vista de *Buscar Punto* (33,6 en lugar de 20): en modo guion minimizado la primera llamada no cambia el alto (ya visto en la 051); la sonda hace ahora una llamada de calentamiento y da 20. **RNF-2 comprobado:** tras cambiar nombre, código, nivel, capa, X, cota y girar, el punto conserva el hipervínculo (BricsCAD lo guarda en `PE_URL`) y `ITCP_INC`. Las capturas destaparon tres defectos que la sonda no veía: vista previa de la escala desbordada (ahora el punto de 0,5 de referencia y el nuevo, a la misma escala), la flecha del giro 3D tapando la «Y» y las rutas largas cortadas en la lista de hipervínculos (ahora nombre — carpeta). Segunda pasada: **TODO CORRECTO**, `config.xml` sin cambios. Falta la pasada en pantalla.
- T9, pasada en pantalla (04/12/2026, con permiso de Samuel: «Ya puedes»): las siete órdenes en BricsCAD V25 sobre una copia de `Solera.dwg` con `Demo1.pun`; un solo `U` tras cada una; giro 3D del punto 5 igual que tcpMDT; fichero de *Intercambio de Ejes* con nombre, código y decimales. Corregida la pregunta de *Eliminar* incertidumbres (contaba los elegidos, no los que las tienen). Ctrl+clic no abre el hipervínculo en BricsCAD. Detalle en `VALIDACION_054.md`.
- **Limitación conocida (D-4):** los decimales de la cota de un formato se pierden si después se edita el punto con las órdenes de siempre, que escriben la cota con los decimales de la configuración de puntos.
