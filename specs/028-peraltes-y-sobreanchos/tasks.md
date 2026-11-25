# Tareas internas 028 — Peraltes y sobreanchos

**Estado:** Hecha con reservas (23/11/2026)
Una subtarea cada vez, tests primero, un commit por bloque en `desarrollo_samuel`. Tras cada bloque: compilar, `CoreTests` (sin fallos nuevos sobre los 11 conocidos) y marcar aquí. **Si un oráculo no se reproduce: parar y consultar a Samuel.**

## T0 — Análisis y oráculos
- [x] T0.1 Observación en vivo (hecha 23/11/2026): las tablas `.tsb` están en `C:\Program Files (x86)\Aplitop\MDT25\Config\es\sobreanchos`; copias en `_pruebas\per028\` y anotadas en `Funciones_probadas.md` §35.3. El sobreancho pleno es interpolación lineal en el radio. (RF-7)
- [x] T0.2 (hecha 23/11/2026: algoritmo deducido y reproducido en Python con 1 011 filas, ver `Funciones_probadas.md` §35.5) Análisis de las 39 filas de `solera.PER` frente a `Solera.EJE` y `Generica.dat`: regla de las longitudes de transición (entrada, salida, solape entre curvas próximas, marca `B`) escrita en §35 y en un test con las 39 filas en rojo. Si no basta, generar en tcpMDT ejes sencillos (una curva, radios y velocidades distintos) como oráculos. (RF-5)
- [x] T0.3 Esqueleto vacío de los tipos de `Road/` y `Superelevation/` (compila en net46 y net8.0) y los tests de oráculo en rojo: `solera.PER`, `Solera.SOB` (Turismo y Camión). (RNF-1)

## T1 — Escritura, edición y listado de ficheros
- [x] T1.1 `PerFile.ToText/Write` y `SobFile.ToText/Write` con el formato exacto y el texto original de cada fila (`Raw`); leer y reescribir los 6 `.PER` y 5 `.SOB` da lo mismo byte a byte. (RF-1)
- [x] T1.2 `PerEdit` y `SobEdit`: insertar, borrar, modificar, desplazar PK; PK crecientes y sin duplicados; mensajes. (RF-3)
- [x] T1.3 Invertir (mantiene `B`; dos veces = original) y listado por intervalo, PK sueltos o todos los vértices con interpolación. (RF-2, RF-3) Commit.

## T2 — Tablas
- [x] T2.1 `PeralTable`: lector de `.dat` (`*`, `#`, `@clave=valor`, filas velocidad · radio · peralte) con `Generica` y ES-31IC; peralte por radio y velocidad con interpolación; errores de radio y velocidad con los textos de tcpMDT. (RF-4, RF-6)
- [x] T2.2 Tabla propia como texto editable (`config.xml`) y su validación. (RF-4, D-D)
- [x] T2.3 `SobTable`: tabla por vehículo (velocidad → radio → sobreancho) como texto; «Turismo» y «Camión articulado» con los datos de T0.1. (RF-7) Commit.

## T3 — Generador de sobreancho
- [x] T3.1 Valor pleno por radio y rampas de 30 m con el 25 % de 30 m dentro de la curva y radio máximo 250 m; casos sintéticos (una curva, recta). (RF-8)
- [x] T3.2 Rampas solapadas por intersección, curva corta (mitad de la curva) y final del eje. (RF-8)
- [x] T3.3 `Solera.SOB` (Turismo, 80 km/h) idéntico byte a byte y el de Camión articulado. (RF-8) Commit.

## T4 — Generador de peralte
- [x] T4.1 Peralte pleno por radio y tramos de entrada con `IncL0`; eje recto y una curva (sintéticos con resultado analítico). (RF-5)
- [x] T4.2 Salidas, curvas próximas del mismo signo y de signo contrario, `LongMinBombeo`, `LongMinMaxPer`, marca `B`. (RF-5)
- [x] T4.3 `solera.PER` idéntico byte a byte (39 filas); avisos con los textos de tcpMDT; rendimiento de 10 km con 200 elementos. (RF-5, RF-6, RNF-2) Commit.

## T5 — Ajustes, servicio y comandos
- [x] T5.1 `PeralSettings` (sección opcional `Peraltes` en `Settings.cs`): `.dat`, tabla propia, velocidad, bombeo, vehículo, ficheros de salida. (RF-10)
- [x] T5.2 `PeralService` y `PeralCommands`: `ITPERALGEN`, `ITSOBGEN` (eje designado, una transacción). (RF-9, RF-11)
- [x] T5.3 `ITPERALLIST`, `ITSOBLIST` (listado y edición) e `ITPERALINV`; `PreviewsPeral` con el diagrama de muestra. (RF-9) Compila en BricsCAD V25 (completa y mínima). Commit.

## T6 — Interfaz
- [x] T6.1 Panel «Peraltes» en `CommandTable`, `MenuTests` (recuento de botones), `ITAYUDA` y README. (RF-9) Commit.

## T7 — Sonda y recorrido en BricsCAD
- [x] T7.1 `PeralProbe` (`ITPRUEBAPERAL`, informe `peralte_probe.txt`): generar sobre un eje sintético, listar, editar, invertir y leer de vuelta; compilar V25 completa y mínima. Commit.
- [x] T7.2 Recorrido en BricsCAD V25 (sonda y un comando con su cuadro; un solo `U`); sección en `docs/pruebas-bricscad.md`. Commit.

## T8 — Validación
- [x] T8.1 `VALIDACION_028.md` (RF por RF, reservas) y `pr_028.md`; actualizar REGISTRO y ORDEN. Sin push ni PR hasta que Samuel lo diga.
