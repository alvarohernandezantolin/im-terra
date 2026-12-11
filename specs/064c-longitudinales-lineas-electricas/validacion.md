# Validación 064c — Longitudinales ▸ Líneas Eléctricas (catenaria)

**Fecha:** 11/12/2026 · **Spec:** `spec_064c.md` (D-17 a D-21) · **Plan:** `plan_064c.md` (P-1 a P-5) · **Veredicto:** **cumplida con reservas** (ver al final).

## Pruebas ejecutadas
- **Paso 0** (§86): en tcpMDT 25 sobre una copia de Solera en `_pruebas\longitudinales_064c\`, todo por pantalla, con 3 apoyos (PK 0, 20 m, amarre; PK 150, 18 m, suspensión; PK 300, 22 m, amarre).
  - Oráculos: `Solera.CTN`, `paso0_064c.dxf` (catenaria dibujada), `paso0_064c_borrado.dxf` (tras *Borrar*), `l01_listar.txt` y la lista de errores con K 50.
  - Scripts: `scripts\curva064c.py` (la curva es una catenaria exacta, con error de ajuste 0) y `scripts\ctn064c.py` (formato del `.CTN`).
- **CoreTests completo:** 668 bien y los 5 fallos conocidos (falta `Ejemplo04\topografico.SUP`); no hay fallos nuevos.
  - Cinco pruebas son de la 064c (`Longitudinales064cTests.cs`).
  - La de la curva falló al principio por 0,16 mm, porque usaba el origen x del marco redondeado (468962,697). Con el exacto del DXF (468962,6971567) pasa con un error máximo por debajo de 1e-4.
- **Compilación:** BricsCAD V25 Completa y Mínima, 0 errores. AutoCAD no se compila en este equipo.
- **Sonda `ITPRUEBA064C`** (BricsCAD V25 minimizado, `config.xml` sin cambios): **TODO CORRECTO**, con 17 comprobaciones. Informe y vista previa en `_pruebas\longitudinales_064c\sonda\`.
  - Dibuja `Solera.LON` con `ITPERLON` en el marco de tcpMDT y la catenaria de `Solera.CTN`:
    - los 3 apoyos con su PK, base y cabeza (color 2);
    - la curva con 601 vértices, que pasa por las cabezas y tiene el punto más bajo en 1251,4015 (tcpMDT, 1251,4014);
    - el grupo «CATENARIA» del vínculo y los datos extendidos.
  - Al volver a dibujar con K 50, sustituye la anterior y da el error del PK 8,000 como tcpMDT (1238,276; 1234,113; −0,837), con aviso en el mensaje.
  - *Borrar Catenaria* quita las 4 entidades y deja el perfil; *Borrar Perfil* también quita la catenaria.
  - Comprueba también el `.CTN` de ida y vuelta, el cuadro, los ajustes, la vista previa, el menú, la cinta y `ITAYUDA`.
- **Pasada en pantalla** (11/12/2026, todo por pantalla desde el menú *IM-Terra ▸ Longitudinales ▸ Líneas Eléctricas*, en `_pruebas\longitudinales_064c\pasada\`):
  - *Dibujar Perfil Simple* con `Solera.LON`.
  - *Definir Catenaria* → terreno → propone `pasada064c.CTN` junto al dibujo, como tcpMDT → cuadro «Definición de Líneas Eléctricas» con la tabla vacía y K 2000, 5 y 0,5.
    - Tres *Insertar* dan los apoyos 1, 2 y 3 en el PK 0, con 20 m y amarre, y el aviso de apoyos en el mismo PK. Se cambian en la tabla los PK (150, 300), las alturas (18, 22) y el tipo del 2 (Suspensión); la vista previa se actualiza.
    - *Verificar* da «Se cumple el requisito de distancia mínima al terreno», como tcpMDT.
    - Con K 50, *Verificar* abre «Catenaria. Errores de distancia (540 filas)», que empieza en el PK 8,000 con los mismos valores que tcpMDT.
    - Con K 2000, *Dibujar* da «Catenaria dibujada: 3 apoyos y 601 vértices; se cumple la distancia mínima al terreno» y crea las capas `CATENARIA_APOYO` y `CATENARIA`.
    - *Designar <* oculta el cuadro, pide «Punto del perfil para el apoyo:» y añade el apoyo 4 en el PK 228,773; *Borrar* lo quita.
    - *Aceptar* guarda el `.CTN`. **Es igual byte a byte al `Solera.CTN` de tcpMDT** salvo 2 bytes de basura que tcpMDT deja tras el nombre «1».
  - *Listar Catenaria* → Intro → el `.CTN` → ventana con dos pestañas, parámetros y apoyos, como `l01_listar.txt`.
  - *Borrar Catenaria*, designando un apoyo, da «Catenaria borrada: 4 entidades (apoyos y curva)»; el perfil se queda.
  - *Definir* con el `.CTN` ya existente lo carga con sus 3 apoyos; *Opciones…* abre los ajustes con vista previa.
  - Al acabar: BricsCAD cerrado sin guardar, `config.xml` restaurado (había cambiado) y `C:\MDT25_Ejemplos` sin cambios.
  - Arreglado tras la pasada: con menos de dos apoyos, la vista previa decía «se cumple la distancia mínima» sin haber curva. Ahora dice «sin catenaria». Se recompiló y se reinstaló, pero no se volvió a ver en pantalla.

## RF por RF
| RF | Qué se comprobó | Resultado |
|---|---|---|
| RF-1 fichero `.CTN` | Lectura de `Solera.CTN`, escritura igual (núcleo, sonda) y fichero guardado desde el cuadro igual al de tcpMDT (pantalla) | Cumplido |
| RF-2 catenaria de un vano | Los 601 vértices de `paso0_064c.dxf` a 1e-4 (núcleo); punto más bajo (sonda) | Cumplido |
| RF-3 línea completa | Apoyos sobre el terreno, orden por PK y muestreo cada 0,5 m (núcleo, sonda) | Cumplido |
| RF-4 verificación | K 2000 y 200 sin errores; K 50 con las 8 filas vistas en tcpMDT (núcleo, sonda y pantalla) | Cumplido (reserva 1) |
| RF-5 listado | Parámetros y apoyos como `l01_listar.txt` (núcleo y pantalla) | Cumplido (reserva 2) |
| RF-6 Definir Catenaria | Cuadro, tabla, *Insertar*, *Designar <*, *Borrar*, *Verificar*, *Dibujar*, *Aceptar*, *Opciones…* (pantalla) | Cumplido |
| RF-7 entidades | LINE color 2 en `CATENARIA_APOYO`, polilínea en `CATENARIA`, marco, vínculo y datos extendidos (sonda) | Cumplido (reserva 3) |
| RF-8 Borrar Catenaria | Apoyos y curva (sonda y pantalla) | Cumplido |
| RF-9 Listar Catenaria | Pantalla | Cumplido |
| RF-10 menú, cinta y ayuda | `MenuTests` (345 botones; menú 374 hechas, 26 en parte y 194 pendientes), `ITAYUDA`, README, sonda y pantalla | Cumplido |

## Reservas y diferencias declaradas
1. **Lista de errores:** en tcpMDT solo se vieron las 8 primeras filas (desde el PK 8,000); IM-Terra empieza en el mismo PK y da 540. El total de tcpMDT no se contó.
2. **Listar** muestra los parámetros y los apoyos en dos pestañas de la ventana de listados; tcpMDT los pone en una sola ventana, uno encima del otro.
3. **La curva** no repite el vértice de cada apoyo (601 vértices frente a los 603 de tcpMDT, P-3).
4. **Diferencias aprobadas:**
   - D-20: *Dibujar* dibuja aunque no se cumpla la distancia mínima, con aviso; no se pudo ver qué hace tcpMDT en ese caso;
   - D-21: *Borrar Catenaria* quita también la curva, que tcpMDT deja;
   - D-19: la catenaria desde *Dibujar Perfil* y la guitarra `electrica.GTR` quedan para más adelante.
5. **La cadena de aisladores y el ángulo** solo se guardan y se listan, como en tcpMDT.
6. **AutoCAD** sin compilar ni probar.

**¿Spec cumplida?** Sí, con reservas. Las 3 entradas de *Líneas Eléctricas* tienen orden propia. Leen y escriben el `.CTN` de tcpMDT y reproducen su catenaria y su verificación (comprobadas sobre su DXF y su lista). De la 064 queda la 064d (*Hojas de Cartografía* y *Sección en Perfil*).
