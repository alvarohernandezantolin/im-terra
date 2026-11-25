# Validación de la spec 020

# Validación — Spec 020 (RF por RF)

**Fecha:** 20/11/2026 · **Versión validada:** commits de `main` (local, sin subir) desde `8021bc0` (T1.2) hasta `2099e0b` (T8.1), 25 commits y 34 ficheros (3 380 líneas añadidas; ningún fichero de Álvaro modificado salvo `tests/CoreTests/Program.cs`, donde solo se registran las pruebas nuevas).
**Resultados de las pruebas:** `CoreTests` (net48 + núcleo net46): **51 OK y 11 fallos**, los mismos 11 de la línea base (T1.1: falta `C:\MDT75 Ejemplos`, ejemplos de MDT 7.5, en este equipo), ninguno nuevo; de los 51 OK, **25 son las pruebas `Vial: …` de esta spec** (`TestRoad*`). Arnés net8.0 (.NET 8.0.34): **25/25 OK**. Compilación del núcleo y de las pruebas: 0 advertencias. Salida completa: `final_coretests.txt`.

| RF | Prueba que lo cubre (en `tests/CoreTests`) | Resultado |
|---|---|---|
| RF-1 lectura de `.EJE` (con/sin cabecera) | `TestRoadEjeRead`, `TestRoadEjeExamples` (16 .EJE de Aplitop + 2 generados) | ✔ sin avisos |
| RF-2 alineaciones tipadas + texto original | `TestRoadEjeAlignmentsRead/Write` (`Ejemplo13\Eje1.EJE`: 10,10,30,10,10,20,10,30,10) | ✔ regeneradas idénticas byte a byte; códigos desconocidos conservados con aviso |
| RF-3 lectura de `.LON` | `TestRoadLonRead`, `TestRoadLonTraExamples` (12 .LON) | ✔ |
| RF-4 lectura de `.TRA` | `TestRoadTraRead`, `TestRoadLonTraExamples` (12 .TRA, 33 590 líneas) | ✔ |
| RF-5 lectura de `.RAS` (2, 6 y 8 campos; P/C) | `TestRoadRasRead`, `TestRoadRasExamples` (12 + 4) | ✔ |
| RF-6 lectura de `.PER` y `.SOB` | `TestRoadPerSobRead` (5 + 3; los generados con tcpMDT 25 coinciden con los de Aplitop) | ✔ |
| RF-7 lectura de `.PRJ` | `TestRoadPrjRead` (8 proyectos leídos; 2 de ESRI rechazados; XML con DTD rechazado) | ✔ |
| RF-8 ficheros auxiliares `.lgn`/`.tgn` | `TestRoadProfileParamRead` (1 .lgn, 3 .tgn, con rutas acentuadas) | ✔ |
| RF-9 escritura de `.EJE`, `.LON`, `.TRA`, `.RAS` que tcpMDT abre | `TestRoadEjeWrite`, `…LonWrite`, `…TraWrite`, `…RasWrite` + **T8.3 en tcpMDT 25** (`Funciones_probadas.md` §18) | ✔ abiertos sin errores (Importar Eje 514.159 m exactos; Listar Perfil; Listar Transversales; `.RAS` idéntico al de tcpMDT) |
| RF-10 ida y vuelta | `TestRoadAllFilesRoundTrip` | ✔ **45 + 8 idénticos byte a byte** (.EJE 18, .LON 6, .TRA 13, .RAS 16) y 7 .LON de otras versiones con los mismos valores |
| RF-11 rutas de cabecera | `TestRoadHeaderPaths`, `TestRoadLonWrite`, `TestRoadTraWrite` | ✔ texto bruto intacto; rutas decodificadas (`\|` por espacio, ANSI/UTF-8); rutas nuevas codificadas |
| RF-12 línea no reconocida → aviso con fichero y línea | `TestRoadIssues` + un caso por formato | ✔ |
| RF-13 error con fichero y línea, sin datos parciales | `AssertRoadError` en cada formato; `TestRoadIssues` | ✔ |
| RF-14 modelo incoherente no se escribe | `TestRoadRasEdge`, `Assert*Rejected` en `.LON`, `.TRA`, `.EJE` | ✔ PK/desplazamientos que decrecen, no finitos, saltos de línea |
| RF-15 no sobrescribir | `TestRoadAtomicWrite` y los `Write` de cada formato | ✔ destino intacto, sin temporales |
| RF-16 sin validar geometría | `TestRoadEjeExamples` (arcos incoherentes de los ejemplos), `TestRoadRasEdge` (solape de acuerdos) | ✔ |

**Requisitos no funcionales:** núcleo sin CAD (`TestArchitecture` en verde y un solo espacio de nombres) ✔; net46 + net8.0 (compilan y las pruebas pasan en ambos) ✔; sin `ValueTuple` ✔; independiente de la cultura (`es-ES`/`en-US`/invariante) ✔; rendimiento: el mayor ejemplo de cada formato en < 1 s (57 ms todos) ✔; ningún fichero de tcpMDT ni ruta personal en el repo ✔.

**Criterios de finalización:** (1) todos los ficheros de Aplitop y los generados se leen sin error o con avisos explicados ✔ (cero avisos); (2) la ida y vuelta reproduce los ficheros ✔; (3) un `.EJE`, `.LON`, `.TRA` y `.RAS` escritos por IM-Terra se abren en tcpMDT 25 ✔ (comprobado en BricsCAD V25 con el control de pantalla; `Perfil_utf8.LON` y el efecto de la cabecera al regenerar no se probaron); (4) `CoreTests` en verde con las pruebas nuevas ✔ y sin referencias de CAD ✔; los formatos están descritos en `docs/formatos-vial.md` ✔ (pendiente de revisión de Samuel).

## Veredicto
**Spec cumplida.** Reservas que no impiden darla por hecha (a decidir por Samuel):
1. `CoreTests` no puede quedar en verde del todo en este equipo por falta de `C:\MDT75 Ejemplos` (11 pruebas previas, ajenas a la spec).
2. `src/IMTerra` no se pudo compilar aquí (no hay DLL de AutoCAD); no se tocó nada de ese proyecto.
3. La paridad net8.0 se comprueba con un arnés externo; falta decidir si se añade un destino `net8.0` permanente a `CoreTests.csproj`.
4. `docs/formatos-vial.md` es documentación nueva en el repo de Álvaro (aprobada en el plan) y está pendiente de tu revisión.
5. Qué codificación admite tcpMDT para una ruta **nueva** de cabecera al regenerar un perfil sigue sin confirmar (la lectura no depende de ella).
6. El borrador antiguo de la spec 020 sigue en `im-terra/specs` (commit `3b96dd3` de `main` y PR #1): pendiente de decidir.
7. Nada de esto está subido: `main` local lleva 25 commits por delante de `origin/main`.
