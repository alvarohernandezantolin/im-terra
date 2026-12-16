using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Pruebas del núcleo con los ejemplos de referencia (la carpeta de ejemplos).
    /// Uso: CoreTests.exe [carpeta_ejemplos] [carpeta_salida]
    /// </summary>
    static partial class Program
    {
        static int _fail;
        static string _ex, _out;

        static int Main(string[] args)
        {
            _ex = args.Length > 0 ? args[0] : (Environment.GetEnvironmentVariable("ITCP_EJEMPLOS") ?? "");
            _out = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "itcp_tests");
            Directory.CreateDirectory(_out);

            Run("SUP: lectura de todos los ejemplos", TestSupAll);
            Run("SUP: cota en vértices y Euler", TestSupZ);
            Run("MDE: orientación frente a SUP", TestMde);
            Run("Puntos: Demo1.pun detección y lectura", TestPoints);
            Run("Delaunay + TIN desde puntos", TestDelaunay);
            Run("Curvado desde TIN", TestContours);
            Run("LandXML ida y vuelta", TestLandXml);
            Run("Perfil longitudinal y transversales", TestProfile);
            Run("ASC ida y vuelta", TestAsc);
            Run("GeoTIFF (si existe test.tif)", TestGeoTiff);
            Run("Transformación Helmert / afín", TestTransform);
            Run("Fichero de mundo", TestWorld);
            Run("Cotas automáticas en zonas llanas (bancos sintéticos)", TestFlatSynthetic);
            Run("Cotas automáticas en ejemplos SUP y MDE", TestFlatExamples);
            Run("Cotas en pistas (detección y a lo largo de ejes)", TestRoads);
            Run("Pistas: seguir, bordes y recentrado (ladera)", TestTrackFollowStraight);
            Run("Pistas: seguir una curva (cono)", TestTrackFollowCurve);
            Run("Pistas: bordes por color en terreno llano", TestTrackColor);
            Run("Pistas: detección automática", TestTrackDetect);
            Run("Pistas: herradura sin bucles y con sobreancho", TestHairpin);
            Run("Pistas: ida y vuelta = una sola pista", TestRetrace);
            Run("Ajuste de rectas y arcos", TestArcFit);
            Run("Cotas: sin valores exactos ni solapes", TestSpotLayout);
            Run("Bordes sólo con arcos tangentes", TestTangentArcs);
            Run("Líneas de máxima pendiente (etiquetado en columnas)", TestFlowLines);
            Run("Árboles y zonas verdes (MDS + ortofoto)", TestVegetation);
            Run("Viales: asfalto o tierra y unión en cruces", TestPavedAndSnap);
            Run("Cruces recorrido-curvas y ejes de caminos desde sus bordes", TestCrossingsAndRoadAxes);
            Run("Perfiles a partir de curvas de nivel (sin superficie)", () => TestContourProfiles(_ex));
            if (Environment.GetEnvironmentVariable("ITCP_SIN_RED") == null)
                Run("Datos abiertos: Catastro e IGN (necesita Internet)", TestOpenData);
            Run("Retícula de coordenadas (casos de RETICULA.lsp)", TestCoordinateGrid);
            Run("Escala del cajetín (AUTOESC)", TestScaleBar);
            Run("Perfiles: sentido e intersecciones", TestProfileDirectionAndMarks);
            Run("Fichero de mundo: extensiones y comprobaciones", TestWorldChecks);
            Run("Tabla única de comandos de la cinta y el menú (spec 033)", TestCommandTable);
            Run("Menú de la barra: .cui parcial generado desde la tabla (spec 033)", TestMenuCui);
            Run("Cinta: los paneles repartidos en siete pestañas por tema (spec 065, RF-1, RF-10, D-5)", TestCommandTabs);
            Run("Menús: opciones de ITMENU, visibilidad y regla de no ocultarlo todo (spec 065, RF-4, RF-7, RF-8)", TestMenuOptions);
            Run("Menús: cambios de -ITMENU sobre las opciones (spec 065, T5.1, RF-4, RF-6, RF-7, RF-8)", TestMenuEdit);
            Run("Menús: casillas del cuadro de ITMENU (spec 065, T5.2, RF-4, RF-11)", TestMenuChecks);
            Run("Menús: botón de ITMENU en la cinta (spec 065, T5.3)", TestMenuButton);
            Run("Menú de la barra: ninguna etiqueta repetida en un submenú (spec 065, AutoCAD por COM)", TestMenuLabelsUnique);
            Run("Menú de la barra: nombres de submenú distintos para AutoCAD (spec 065)", TestSubmenuNames);
            Run("Menús: orden de pestañas y paneles a gusto del usuario (spec 065, T7.1)", TestMenuOrder);
            Run("Menú de la barra: orden de los submenús a gusto del usuario (spec 065, T7.2)", TestBarOrder);
            Run("Menús: mover pestañas, paneles y submenús; -ITMENU Orden (spec 065, T7.3)", TestMenuOrderEdit);
            Run("Menús: aviso si la barra de menús está oculta (spec 065, RF-5)", TestMenuBarWarning);
            Run("Menú: el de la barra (spec 045)", TestBarMenu);
            Run("Valores compartidos con el programa de referencia (spec 066, D-9)", TestRefProgram);
            Run("Rutas del paquete con la DLL en Contents o en una subcarpeta (spec 013, RF-4)", TestPackagePaths);
            Run("PackageContents.xml: AutoCAD 2018-2027 sin huecos (spec 013, RF-5)", TestPackageContents);
            Run("Actualizador: paquete con Contents\\2025 y Contents\\2027 (spec 013, RF-6)", TestUpdaterSubfolders);
            Run("Superficies 046: malla con zonas unidas por un vértice", TestPinchedMesh);
            Run("Superficies 046: triangulación de una malla", TestGridTriangulation);
            RunRoad("Superficies 046: mallas frente al resultado de referencia", TestGridTriangulationOracle, true);
            Run("Superficies 046: caída de gota", TestDropPath);
            RunRoad("Superficies 046: caída de gota frente al resultado de referencia", TestDropPathOracle, true);
            Run("Superficies 046: rellenar huecos", TestHoleFiller);
            RunRoad("Superficies 046: rellenar huecos frente al resultado de referencia", TestHoleFillerOracle, true);
            Run("Tierras 047: relleno a cota", TestPondFill);
            RunRoad("Tierras 047: relleno a cota frente al resultado de referencia", TestPondFillOracle, true);
            Run("Tierras 047: talud entre superficies", TestSlopeToSurface);
            RunRoad("Tierras 047: talud entre superficies frente al resultado de referencia", TestSlopeToSurfaceOracle, true);
            Run("Tierras 047: talud entre superficies, rendimiento", TestSlopeToSurfaceSpeed);
            RunRoad("Talud 052: techo de la polilínea abierta frente al resultado de referencia", TestOpenRoof052, true);
            RunRoad("Talud 052: contacto de la polilínea abierta frente al resultado de referencia", TestOpenContact052, true);
            RunRoad("Talud 052: contacto de la polilínea cerrada frente al resultado de referencia", TestClosedContact052, true);
            RunRoad("Talud 052: líneas de rotura frente al resultado de referencia", TestRoturas052, true);
            RunRoad("Talud 052: peines frente al resultado de referencia", TestCombs052, true);
            RunRoad("Talud 052: redondeo y cota variable frente al resultado de referencia", TestRoundVariable052, true);
            Run("Talud 052: casos límite", TestLimits052);
            Run("Talud 052: rendimiento", TestSpeed052);
            Run("Puntos 053: puntos coincidentes y numeración", TestNearIndex053);
            RunRoad("Puntos 053: vértices de superficie frente al resultado de referencia", TestVerSup053, true);
            RunRoad("Puntos 053: eje y transversales frente al resultado de referencia", TestEjeTra053, true);
            RunRoad("Puntos 053: eje y longitudinal frente al resultado de referencia", TestEjeLon053, true);
            Run("Puntos 053: atributos a texto", TestAttributeText053);
            RunRoad("Puntos 053: entrada de puntos frente al resultado de referencia", TestPointEntry053, true);
            RunRoad("Puntos 053: casos límite", TestLimits053, true);
            Run("Puntos 053: rendimiento", TestSpeed053);
            RunRoad("Puntos 054: buscar punto", TestLocate054, true);
            Run("Puntos 054: cambiar escala y bloques que coinciden", TestScale054);
            Run("Puntos 054: incertidumbres", TestUncertainty054);
            RunRoad("Puntos 054: giro 3D frente al resultado de referencia", TestRotate3D054, true);
            RunRoad("Puntos 054: intercambio de ejes frente al resultado de referencia", TestAxisSwap054, true);
            Run("Puntos 054: formato y símbolos", TestPointStyle054);
            Run("Puntos 054: rendimiento", TestSpeed054);
            RunRoad("Puntos 055: clasificar por niveles frente al resultado de referencia", TestClassify055, true);
            RunRoad("Puntos 055: códigos a partir de polilíneas frente al resultado de referencia", TestCodePoly055, true);
            RunRoad("Puntos 055: códigos diferentes frente al resultado de referencia", TestDistinct055, true);
            RunRoad("Puntos 055: escritura de la BDC", TestBdcWriter055, true);
            RunRoad("Puntos 055: comparación de dos ficheros frente al resultado de referencia", TestCompareFiles055, true);
            Run("Puntos 055: reparto en tablas", TestSplit055);
            RunRoad("Puntos 055: rendimiento", TestSpeed055, true);
            Run("Alineaciones 056: elemento de trazado (clotoide R1-R2, invertir, discretizar)", TestElement056);
            Run("Alineaciones 056: aislados y detalles frente al resultado de referencia", TestIsolated056);
            Run("Alineaciones 056: curvas por puntos", TestByPoints056);
            Run("Alineaciones 056: curva tangente a dos rectas frente al resultado de referencia", TestArcTangent056);
            Run("Alineaciones 056: curva entre curvas", TestArcBetween056);
            Run("Alineaciones 056: recta entre curvas frente al resultado de referencia", TestLineBetween056);
            Run("Alineaciones 056: clotoides entre rectas frente al resultado de referencia", TestClothoidsLines056);
            Run("Alineaciones 056: clotoides entre curvas frente al resultado de referencia", TestClothoidsCurves056);
            Run("Alineaciones 056: clotoides tangentes frente al resultado de referencia", TestClothoidsTangent056);
            Run("Alineaciones 056: rendimiento", TestSpeed056);
            Run("Alineaciones 057: partir y unir frente al resultado de referencia", TestSplitJoin057);
            Run("Alineaciones 057: agrupar frente al resultado de referencia", TestChain057);
            Run("Alineaciones 057: copiar, desplazar y girar frente al resultado de referencia", TestTransform057);
            Run("Alineaciones 057: adaptar a rectas y conectar frente al resultado de referencia", TestAdaptConnect057);
            Run("Alineaciones 057: edición dentro del grupo", TestGroupEdit057);
            Run("Alineaciones 057: sustituir", TestSubstitute057);
            Run("Alineaciones 057: convertir a eje frente al resultado de referencia y clotoide entre radios", TestAxis057);
            Run("Alineaciones 057: rendimiento", TestSpeed057);
            Run("Alineaciones 058: .ALN y códigos de los 11 tipos frente al resultado de referencia", TestAln058);
            RunRoad("Alineaciones 058: resultado por fila y alineación de cada elemento", TestSolve058);
            RunRoad("Alineaciones 058: editor (fijar, invertir, insertar, dibujar) frente al resultado de referencia", TestEditor058);
            Run("Alineaciones 058: eje sin alineaciones → fijas e invertir el eje", TestEditorFromAxis058);
            Run("Alineaciones 058: librería frente a la librería de referencia", TestLibrary058);
            Run("Alineaciones 058: rendimiento", TestSpeed058);
            RunRoad("Alineaciones 059: tipos restantes frente a los .EJE de referencia (§75)", TestOracles059);
            RunRoad("Alineaciones 059: Fija 3P con su punto de paso", TestFixed3P059);
            RunRoad("Alineaciones 059: mensajes de acopladas y enlace; fijar", TestMessages059);
            Run("Alineaciones 059: arcos de más de 200 gon en el .EJE", TestLongArcs059);
            Run("Alineaciones 059: rendimiento", TestSpeed059);
            Run("Ejes 060: desplazar PK, invertir y recortar frente al resultado de referencia (§76)", TestEdit060);
            Run("Ejes 060: eje circular frente al resultado de referencia", TestCircular060);
            Run("Ejes 060: paralela a un eje frente al resultado de referencia", TestParallel060);
            Run("Ejes 060: entrada de eje por tabla frente al resultado de referencia", TestEntry060);
            Run("Ejes 060: dibujar eje punto a punto frente al resultado de referencia", TestDrawer060);
            Run("Ejes 060: adaptar a curva y editar vértice", TestVertex060);
            Run("Ejes 060: rendimiento", TestSpeed060);
            Run("Ejes 061: formatos de la acotación", TestDimFormat061);
            Run("Ejes 061: acotación frente al resultado de referencia (§77)", TestDimension061);
            Run("Ejes 061: casos límite de la acotación", TestDimEdge061);
            Run("Ejes 061: unidades de curva y vértices", TestUnits061);
            Run("Ejes 061: diagrama de curvatura frente al resultado de referencia", TestDiagram061);
            Run("Ejes 061: cuadros de alineaciones frente al resultado de referencia", TestTables061);
            Run("Ejes 062: eje a polilínea frente al resultado de referencia (§78.3)", TestToPolyline062);
            Run("Ejes 062: eje a polilínea, casos límite", TestToPolylineEdge062);
            Run("Ejes 062: distancias entre ejes frente al resultado de referencia (§78.1)", TestDistances062);
            Run("Ejes 062: distancias, casos límite", TestDistancesEdge062);
            Run("Ejes 062: intersecciones frente al resultado de referencia (§78.2)", TestIntersections062);
            Run("Ejes 062: intersecciones con arcos y clotoides", TestIntersectionsGeometry062);
            Run("Ejes 062b: alineaciones de la normativa", TestAlignments062b);
            Run("Ejes 062b: reglas de la norma 3.1-IC (§79)", TestNorm31IC062b);
            Run("Ejes 062b: normativa de Eje1 frente al resultado de referencia (§78.4)", TestNormEje1062b);
            Run("Ejes 062b: normativa de las 16 pasadas frente al resultado de referencia (§79)", TestNormRuns062b);
            Run("Ejes 062b: cumplimientos frente al resultado de referencia", TestNormPassed062b);
            Run("Ejes 062b: normativa, casos límite", TestNormEdge062b);
            Run("Ejes 062c: LandXML escrito frente al resultado de referencia (c01)", TestLandXmlWrite062c);
            Run("Ejes 062c: LandXML leído (c01 y editor de ejes)", TestLandXmlRead062c);
            Run("Ejes 062c: LandXML, casos", TestLandXmlCases062c);
            Run("Ejes 062c: Clip PLT y Ferrovial frente al resultado de referencia (c02, c06, r02)", TestClipFerrovial062c);
            Run("Ejes 062c: Inroads, Topograph y Tritón frente al resultado de referencia (c03-c05, D-4)", TestInroadsTopographTriton062c);
            Run("Ejes 062c: lecturas y vueltas frente al resultado de referencia (r01, r03-r05)", TestReadBack062c);
            Run("Ejes 062c: Solera y N4 en los seis formatos frente al resultado de referencia (Paso 0 bis)", TestRefMore062c);
            Run("Ejes 062c: ida y vuelta en los seis formatos (RF-4)", TestRoundTrip062c);
            Run("Ejes 062c: conversión, casos límite", TestConvertEdge062c);
            Run("Ejes 062c: tabla de nodos, Insertar, Desplazar P.K. e Invertir (RF-6)", TestEntryTable062c);
            Run("Ejes 062d: distancia de parada (3.1-IC, ES-Visibilidad.dat)", TestStoppingDistance062d);
            Run("Ejes 062d: tabla D.Parada frente al resultado de referencia (v01, v03, v06, w01)", TestStopTable062d);
            Run("Ejes 062d: distancia disponible frente al resultado de referencia (V1-V3, w01-w06)", TestVisibility062d);
            Run("Ejes 062d: tablas del listado frente al texto de referencia", TestVisibilityTables062d);
            Run("Ejes 062d: visibilidad, casos límite", TestVisibilityEdge062d);
            Run("Rasantes 063: Analizar Puntos en Perfil frente al resultado de referencia (o01)", TestAnalyze063);
            Run("Rasantes 063: Comparar Rasantes frente al resultado de referencia (o02)", TestCompare063);
            Run("Rasantes 063: Copiar Rasante a Terreno frente al resultado de referencia (o04, o05)", TestToLon063);
            Run("Rasantes 063: Adaptar a Longitudinal frente al resultado de referencia (o06)", TestAdapt063);
            Run("Rasantes 063: Rasante Automática (A1 = a01; A2-A4)", TestAuto063);
            Run("Rasantes 063: casos límite", TestGradeEdge063);
            Run("Transversales 063b: Convertir Cortes frente al resultado de referencia (t03)", TestCutsToTra063b);
            Run("Transversales 063b: cortes rechazados y sentido (P-1)", TestCutsReject063b);
            Run("Transversales 063b: Propiedades de Solera8.TRA", TestCrossProperties063b);
            Run("Transversales 063b: Añadir Perfiles frente al resultado de referencia (t01)", TestCrossAdd063b);
            Run("Transversales 063b: Proyectar Puntos en Planta frente al resultado de referencia (t02)", TestCrossPlanPoints063b);
            Run("Longitudinales 064a: Desplazar P.K., Desplazar Cotas e Invertir frente al resultado de referencia (e01-e03)", TestLonEdit064a);
            Run("Longitudinales 064a: Mezclar Longitudinales frente al resultado de referencia (m01)", TestLonMerge064a);
            Run("Longitudinales 064a: Mezclar con Transversales frente al resultado de referencia (x01)", TestLonMergeTra064a);
            Run("Longitudinales 064a: Comparación de Perfiles frente al resultado de referencia (c01)", TestLonCompare064a);
            Run("Longitudinales 064a: Convertir de Transversales y un PK frente al resultado de referencia (t01, t02, p01)", TestLonFromTra064a);
            Run("Longitudinales 064a: Obtener Perfil por Regresión (r02-r04, D-7)", TestLonRegression064a);
            Run("Longitudinales 064a: Convertir Perfil de Dibujo (d01, d02)", TestLonFromDrawing064a);
            Run("Longitudinales 064a: Entrada de Perfil (n01)", TestLonManual064a);
            Run("Longitudinales 064b: vínculo del perfil dibujado", TestProfileLink064b);
            Run("Longitudinales 064b: Propiedades frente al resultado de referencia", TestProfileProperties064b);
            Run("Longitudinales 064b: Proyectar Puntos en Perfil frente al resultado de referencia", TestProjectPoints064b);
            Run("Longitudinales 064b: Proyectar Polilínea en Perfil frente al resultado de referencia", TestProjectPolyline064b);
            Run("Longitudinales 064b: Proyectar Puntos y Longitudinal en Planta frente al resultado de referencia", TestPlanPoints064b);
            Run("Longitudinales 064b: Rotular, Insertar Bloques e Insertar Textos frente al resultado de referencia", TestLabels064b);
            Run("Longitudinales 064c: fichero .CTN", TestCtnFile064c);
            Run("Longitudinales 064c: catenaria y apoyos frente al resultado de referencia", TestCatenaryCurve064c);
            Run("Longitudinales 064c: Verificar catenaria frente al resultado de referencia", TestCatenaryVerify064c);
            Run("Longitudinales 064c: Listar catenaria frente al resultado de referencia", TestCatenaryListing064c);
            Run("Longitudinales 064c: casos límite de la catenaria", TestCatenaryEdge064c);
            Run("Longitudinales 064d: formatos de papel (HOJAS.DAT)", TestPaperFormats064d);
            Run("Longitudinales 064d: longitud de perfil por hoja", TestSheetLength064d);
            Run("Longitudinales 064d: Hojas de Cartografía frente al resultado de referencia", TestCartoSheets064d);
            Run("Longitudinales 064d: sección en perfil frente a ITAREAS", TestProfileSection064d);
            Run("Longitudinales 064d: segmento en el vínculo del perfil", TestProfileLinkSegment064d);
            Run("Geotecnia 048: prospecciones", TestBoreholes);
            RunRoad("Geotecnia 048: prospecciones frente al resultado de referencia", TestBoreholesOracle, true);
            Run("Geotecnia 048: superficie geotécnica", TestGeotechSurface);
            RunRoad("Geotecnia 048: superficie geotécnica frente al resultado de referencia", TestGeotechSurfaceOracle, true);
            Run("Geotecnia 048: superficie geotécnica, rendimiento", TestGeotechSurfaceSpeed);
            Run("Curvado 049: modificar y añadir vértices", TestCurveVertexEdit);
            RunRoad("Curvado 049: modificar y añadir vértices frente al resultado de referencia", TestCurveVertexEditOracle, true);
            Run("Curvado 049: cotas especiales", TestSpecialContour);
            RunRoad("Curvado 049: cotas especiales frente al resultado de referencia", TestSpecialContourOracle, true);
            Run("Curvado 049: detectar errores", TestContourCheck);
            RunRoad("Curvado 049: detectar errores frente al resultado de referencia", TestContourCheckOracle, true);
            Run("Roturas 050: puntos, números e intervalo", TestPointSequence);
            RunRoad("Roturas 050: puntos, números e intervalo frente al resultado de referencia", TestPointSequenceOracle, true);
            Run("Roturas 051: .ROT numerado, escribir", TestRotNumberedWrite);
            RunRoad("Roturas 051: .ROT numerado, escribir frente al resultado de referencia", TestRotNumberedWriteOracle, true);
            Run("Roturas 051: .ROT numerado, leer", TestRotNumberedRead);
            RunRoad("Roturas 051: .ROT numerado, leer frente al resultado de referencia", TestRotNumberedReadOracle, true);
            RunRoad("Roturas 051: .ROT numerado, ida y vuelta", TestRotNumberedRoundTrip, true);
            Run("Roturas 051: ASCII", TestRotAscii);
            RunRoad("Roturas 051: ASCII, escribir frente al resultado de referencia", TestRotAsciiWriteOracle, true);
            RunRoad("Roturas 051: ASCII, leer frente al resultado de referencia", TestRotAsciiReadOracle, true);
            RunRoad("Roturas 051: verificar frente al resultado de referencia", TestRotVerifyOracle, true);
            Run("Roturas 051: verificar", TestRotVerify);
            Run("Roturas 051: verificar, rejilla y rendimiento", TestRotVerifyGrid);
            RunRoad("Roturas 051: segmentos sin incluir frente al resultado de referencia", TestRotSegmentsOracle, true);
            Run("Roturas 051: marcas y encuadre", TestRotMarks);
            Run("Roturas 050: arco por tres puntos", TestThreePointArc);
            Run("Roturas 050: líneas por código", TestCodeBreaklines);
            RunRoad("Roturas 050: líneas por código frente al resultado de referencia", TestCodeBreaklinesOracle, true);
            Run("Roturas 050: tramos con bulge", TestBulgeFlatten);
            Run("Roturas 050: desplazada paralela", TestParallelLine);
            RunRoad("Roturas 050: desplazada paralela frente al resultado de referencia", TestParallelLineOracle, true);
            Run("Roturas 050: cotas de los vértices", TestElevationAssign);
            Run("Roturas 050: cotas en las aristas", TestSurfaceDrape);
            RunRoad("Roturas 050: cotas, 2D y 3D frente al resultado de referencia", TestElevationOracle, true);
            Run("Roturas 050: modificar líneas", TestBreaklineVertexEdit);
            RunRoad("Roturas 050: modificar líneas frente al resultado de referencia", TestBreaklineVertexEditOracle, true);
            Run("Listados: formato de números (spec 009)", TestListingFormat);
            Run("Listados: reparto en bloques (spec 009)", TestListingSplit);
            Run("Listados: CSV (spec 009)", TestListingCsv);
            Run("Listados: texto de ancho fijo (spec 009)", TestListingText);
            Run("Listados: puntos (spec 009)", TestPointListing);
            Run("Listados: perfil longitudinal (spec 009)", TestProfileListing);
            Run("Listados: perfiles transversales (spec 009)", TestSectionListing);
            Run("Códigos: lector de la BDC, filas y codificaciones (spec 010)", TestBdcFormat);
            RunRoad("Códigos: las seis BDC de referencia (spec 010)", TestBdcFiles, true);
            Run("Códigos: dónde se busca la BDC y BDC de ejemplo propia (spec 010)", TestBdcLocator);
            Run("Códigos: dónde se buscan los .dwg de los bloques (spec 010)", TestBlockLocator);
            Run("Códigos: coincidencia de códigos, sufijos y prefijos (spec 010)", TestCodeMatcher);
            RunRoad("Códigos: selección y orden de puntos (spec 010)", TestPointSelector, true);
            RunRoad("Códigos: líneas con sufijos I y F frente al resultado de referencia (spec 010)", TestLineBuilderSuffix, true);
            Run("Códigos: reglas de inicio y fin de línea (spec 010)", TestLineBuilderSuffixRules);
            Run("Códigos: cierre de líneas y tipo de elevación (spec 010)", TestLineBuilderClose);
            Run("Códigos: curvatura de los tramos de un arco (spec 010)", TestArcBulges);
            RunRoad("Códigos: arcos CI, CC, CF y CP frente al resultado de referencia (spec 010)", TestArcsOracle, true);
            Run("Códigos: reglas de los arcos (spec 010)", TestArcRules);
            RunRoad("Códigos: plan de dibujo, símbolos e informe (spec 010)", TestCodePlan, true);
            RunRoad("Códigos: Demo1.pun frente al resultado de referencia, vértice a vértice (spec 010)", TestCodeDemo1, true);
            RunRoad("Códigos: líneas sin sufijos y prefijos numéricos frente al resultado de referencia (spec 010)", TestLineBuilderNoSuffix, true);
            Run("Edición de puntos: punto editable y resultado de operación (spec 021)", TestEditModel);
            RunRoad("Edición de puntos: niveles (spec 021)", TestLevels, true);
            Run("Edición de puntos: orden natural de los nombres (spec 021)", TestPointNames);
            RunRoad("Edición de puntos: selección por números y rangos (spec 021)", TestSelectionNumbers, true);
            Run("Edición de puntos: selección por código, nivel, capa, cotas, ventana y grupo (spec 021)", TestSelectionFilters);
            RunRoad("Edición de puntos: cambiar cotas (spec 021)", TestElevation, true);
            RunRoad("Edición de puntos: añadir, quitar y sustituir códigos (spec 021)", TestCodeOps, true);
            RunRoad("Edición de puntos: capa por código (spec 021)", TestLayerByCode, true);
            RunRoad("Edición de puntos: grupos de puntos (spec 021)", TestGroups, true);
            RunRoad("Edición de puntos: renumerar (spec 021)", TestRenumber, true);
            RunRoad("Edición de puntos: filtrar por distancia (spec 021)", TestFilter, true);
            RunRoad("Edición de puntos: mezclar al importar (spec 021)", TestMerge, true);
            RunRoad("Edición de puntos: girar en gradianes (spec 021)", TestRotate, true);
            RunRoad("Edición de puntos: trasladar (spec 021)", TestTranslate, true);
            RunRoad("Edición de puntos: interpolar (spec 021)", TestInterpolate, true);
            RunRoad("Edición de puntos: rejilla (spec 021)", TestGrid, true);
            RunRoad("Edición de puntos: en pendiente (spec 021)", TestSlope, true);
            RunRoad("Edición de puntos: comparar con la superficie (spec 021)", TestSurfaceCompare, true);
            Run("Arquitectura: el núcleo no referencia ningún CAD", TestArchitecture);
            Run("Lector JSON propio", TestMiniJson);
            Run("Actualizador: versiones, índices, descarga e instalación", TestUpdater);
            RunRoad("Vial: datos de ejemplo presentes", TestRoadDataPresent);
            Run("Vial: formato de ancho fijo (signo del cero, sin cultura)", TestRoadFormatFixed);
            Run("Vial: lectura de líneas, tokens, números y texto Latin-1", TestRoadReadLines);
            Run("Vial: avisos y errores con fichero y línea", TestRoadIssues);
            Run("Vial: escritura atómica y sobrescritura", TestRoadAtomicWrite);
            Run("Vial: .RAS lectura (RF-5)", TestRoadRasRead);
            Run("Vial: .RAS escritura e ida y vuelta (RF-9, RF-10)", TestRoadRasWrite);
            Run("Vial: .RAS casos límite (RF-14, RF-16)", TestRoadRasEdge);
            Run("Vial: .RAS de todos los ejemplos (RF-5, RF-10)", TestRoadRasExamples);
            Run("Vial: rutas de cabecera (| por espacio, ANSI y UTF-8)", TestRoadHeaderPaths);
            Run("Vial: .LON lectura (RF-3)", TestRoadLonRead);
            Run("Vial: .LON escritura e ida y vuelta (RF-9, RF-10, RF-11, RF-14)", TestRoadLonWrite);
            Run("Vial: .TRA lectura (RF-4)", TestRoadTraRead);
            Run("Vial: .TRA escritura e ida y vuelta (RF-9, RF-10, RF-11, RF-14)", TestRoadTraWrite);
            Run("Vial: .LON y .TRA de todos los ejemplos y rendimiento", TestRoadLonTraExamples);
            Run("Vial: .EJE lectura de elementos (RF-1)", TestRoadEjeRead);
            Run("Vial: .EJE escritura e ida y vuelta (RF-9, RF-10, RF-14)", TestRoadEjeWrite);
            Run("Vial: .EJE alineaciones tipadas lectura (RF-2)", TestRoadEjeAlignmentsRead);
            Run("Vial: .EJE alineaciones escritura e ida y vuelta (RF-2, RF-9, RF-10)", TestRoadEjeAlignmentsWrite);
            Run("Vial: .EJE de todos los ejemplos, sin validar geometría (RF-1, RF-10, RF-16)", TestRoadEjeExamples);
            Run("Vial: .PER y .SOB lectura (RF-6)", TestRoadPerSobRead);
            Run("Vial: .PRJ lectura segura (RF-7)", TestRoadPrjRead);
            Run("Vial: .lgn y .tgn lectura (RF-8)", TestRoadProfileParamRead);
            Run("Vial: ida y vuelta global de los ficheros de ejemplo (RF-10)", TestRoadAllFilesRoundTrip);
            Run("Vial: rendimiento de lectura (< 1 s con el mayor ejemplo)", TestRoadPerformance);
            Run("Cubicación: mallas sintéticas de apoyo", TestVolumeBase);
            RunRoad("Cubicación: datos de Ejemplo03 presentes (mallas 804 x 640)", TestVolumeExampleData);
            Run("Cubicación: opciones y valores por defecto (RF-22)", TestVolumeOptions);
            Run("Cubicación: validación de las entradas (RF-20, RF-21, RF-22)", TestVolumeInputChecks);
            Run("Cubicación: celdas, prisma, cuña y plano inclinado (RF-1, RF-3, RF-6)", TestVolumeCells);
            Run("Cubicación: diferencia mínima de cotas (RF-6)", TestVolumeMinimumDifference);
            Run("Cubicación: detalle celda a celda (RF-16)", TestVolumeVisitor);
            RunRoad("Cubicación: mallas de Ejemplo03 frente al resultado de referencia (RF-1, RF-4)", TestVolumeExampleMeshes);
            Run("Cubicación: mallas alineadas con desfase (RF-4)", TestVolumeAlignedGrids);
            Run("Cubicación: mallas con celdas distintas, muestreo (RF-4, RF-5)", TestVolumeSampledMeshes);
            Run("Cubicación: TIN y mallas muestreados (RF-2, RF-5)", TestVolumeTinSampled);
            RunRoad("Cubicación: .SUP de Ejemplo03 frente al resultado de referencia (RF-2, RF-5)", TestVolumeSupExample);
            Run("Cubicación: progreso por filas (RF-19)", TestVolumeProgress);
            Run("Cubicación: cancelación sin resultado parcial (RF-19)", TestVolumeCancel);
            Run("Cubicación: rendimiento (< 10 s)", TestVolumePerformance);
            Run("Cubicación: factores y volúmenes iniciales (RF-9)", TestVolumeFactors);
            RunRoad("Cubicación: factores e iniciales con Ejemplo03 frente al resultado de referencia (RF-9)", TestVolumeFactorsExample);
            Run("Cubicación: filtro de cotas (RF-11)", TestVolumeZFilter);
            RunRoad("Cubicación: filtro de cotas con Ejemplo03 frente al resultado de referencia (RF-11)", TestVolumeZFilterExample);
            Run("Cubicación: contorno con islas (RF-10)", TestVolumeContour);
            Run("Cubicación: contorno, casos límite y zona vacía (RF-10, RF-20)", TestVolumeContourEdgeCases);
            Run("Cubicación: contorno en el muestreo (RF-10)", TestVolumeContourSampled);
            RunRoad("Cubicación: contorno con Ejemplo03 frente al resultado de referencia (RF-10)", TestVolumeContourExample);
            Run("Cubicación: tierra vegetal (RF-12)", TestVolumeTopsoil);
            RunRoad("Cubicación: tierra vegetal con Ejemplo03 frente al resultado de referencia (RF-12)", TestVolumeTopsoilExample);
            Run("Cubicación: todas las opciones frente a un cálculo independiente (RF-9 a RF-12)", TestVolumeCombinedOptions);
            Run("Cubicación: triangulación exacta, recorte de triángulos e integral (RF-7, RF-8)", TestVolumeTinClip);
            Run("Cubicación: triangulación exacta con superficies planas y distinta triangulación (RF-7)", TestVolumeTinPlanes);
            Run("Cubicación: triangulación exacta frente a mallas cada vez más finas (RF-7)", TestVolumeTinVsGrid);
            RunRoad("Cubicación: triangulación exacta con los .SUP de Ejemplo03 (RF-7)", TestVolumeTinSupExample);
            Run("Cubicación: triangulación exacta, robustez (UTM, degenerados, huecos) (RF-7)", TestVolumeTinRobust);
            Run("Cubicación: informe de texto (RF-15)", TestVolumeReportText);
            Run("Cubicación: CSV de resultados (RF-15)", TestVolumeResultsCsv);
            Run("Cubicación: CSV de detalle celda a celda (RF-16)", TestVolumeDetailCsv);
            RunRoad("Cubicación: detalle de Ejemplo03, una fila por cara del mapa (RF-16)", TestVolumeDetailCsvExample);
            Run("Cubicación: celdas parciales del borde entre TIN (RF-5)", TestVolumePartialCells);
            RunRoad("Cubicación: celdas parciales con los .SUP de Ejemplo03 y celdas 0,5/1/2 frente al resultado de referencia (RF-5)", TestVolumePartialExample);
            RunRoad("Cubicación: filtro de cotas, 1.ª malla y límites, con Ejemplo03 frente al resultado de referencia (RF-11)", TestVolumeZFilterExample2);
            Run("Cubicación: capas de volúmenes por profundidad acumulada (RF-13)", TestVolumeLayers);
            RunRoad("Cubicación: capas de volúmenes con Ejemplo03 (RF-13)", TestVolumeLayersExample);
            Run("Cubicación: identificación de zonas (RF-14)", TestVolumeZones);
            RunRoad("Cubicación: zonas con Ejemplo03 frente al resultado de referencia (RF-14)", TestVolumeZonesExample);
            Run("Cubicación: contorno de cada zona (RF-14)", TestVolumeZoneOutline);
            RunRoad("Cubicación: contorno de las zonas de Ejemplo03 (RF-14)", TestVolumeZoneOutlineExample);
            Run("Cubicación: capas de volúmenes como texto (RF-13)", TestVolumeLayerText);
            Run("Cubicación: clases y colores del mapa (RF-17)", TestVolumePalette);
            RunRoad("Cubicación: máximos y recuentos por color con Ejemplo03 frente al resultado de referencia (RF-17)", TestVolumePaletteExample);
            Run("Superficie: ayudantes de pruebas (nubes sintéticas)", TestSurfaceBase);
            Run("Superficie: predicados robustos (RF-1)", TestSurfacePredicates);
            Run("Superficie: malla con vecinos y validación (RF-12)", TestSurfaceMesh);
            Run("Superficie: indicadores de arista e intercambio de diagonal (RF-12)", TestSurfaceMeshEdges);
            RunRoad("Superficie: los .SUP de ejemplo forman mallas válidas (RF-12)", TestSurfaceMeshExamples);
            Run("Superficie: triangulación de una nube de puntos (RF-1, RF-6)", TestSurfaceBuildBasic);
            RunRoad("Superficie: prueba_puntos frente al resultado de referencia, 178 triángulos (RF-1)", TestSurfaceBuildPuntos, true);
            Run("Superficie: normalización de líneas de rotura, cotas y vértices compartidos (RF-5, RF-6)", TestSurfaceBreaklines);
            Run("Superficie: forzado de segmentos en la triangulación (RF-1, RF-5)", TestSurfaceForceSegments);
            Run("Superficie: forzado de segmentos con puntos degenerados (RF-1, RF-5)", TestSurfaceForceSegmentsStress);
            Run("Superficie: cruces de roturas con vértice insertado (RF-2)", TestSurfaceCrossings);
            Run("Superficie: triangulación con roturas, capas y estrés (RF-1, RF-5, RF-6)", TestSurfaceBreakBuild);
            RunRoad("Superficie: prueba_rotura frente al resultado de referencia (RF-1, RF-2)", TestSurfaceBreakPruebaRotura, true);
            Run("Superficie: progreso y cancelación de la creación (RF-25)", TestSurfaceProgress);
            Run("Superficie: rendimiento, 200 000 puntos con 100 roturas (< 30 s)", TestSurfacePerformance);
            Run("Superficie: contorno e islas (RF-3, RF-4)", TestSurfaceContourIslands);
            Run("Superficie: ventana, longitud mínima y máxima exterior, cota cero (RF-7, RF-8)", TestSurfaceFilters);
            Run("Superficie: avisos y resumen de la creación (RF-9)", TestSurfaceWarnings);
            Run("Superficie: hallar el contorno de una superficie (RF-10)", TestSurfaceOutline);
            RunRoad("Superficie: contorno de prueba_puntos (19 vértices) y de los .SUP de ejemplo (RF-10)", TestSurfaceOutlinePuntos, true);
            RunRoad("Superficie: Delaunay libre de los vértices de los .SUP de ejemplo frente al resultado de referencia (RF-1)", TestSurfaceDelaunayExamples);
            RunRoad("Superficie: lectura de .SUP con topología e indicadores de rotura (RF-14)", TestSurfaceReadMesh, true);
            RunRoad("Superficie: .SUP no válidos, truncados o no soportados (RF-15)", TestSurfaceReadErrors, true);
            Run("Superficie: escritura del .SUP, bytes frente al formato verificado (RF-11, RF-12)", TestSurfaceWriteBytes);
            Run("Superficie: escritura atómica, sin sobrescribir e ida y vuelta (RF-13, RF-14)", TestSurfaceWriteFiles);
            RunRoad("Superficie: ida y vuelta de los .SUP de ejemplo (RF-14, criterio 3)", TestSurfaceWriteRoundTripExamples, true);
            Run("Superficie: roturas con cruce escritas y leídas del .SUP (RF-11, RF-14)", TestSurfaceWriteBreaklines);
            Run("Superficie: editar, invertir diagonal (RF-16, RF-22)", TestSurfaceEditFlip);
            Run("Superficie: editar, borrar triángulos y líneas (RF-18, RF-22)", TestSurfaceEditDelete);
            Run("Superficie: editar, insertar línea (RF-17, RF-22)", TestSurfaceEditInsertLine);
            Run("Superficie: editar vértices y cotas (RF-19, RF-21, RF-22)", TestSurfaceEditVertices);
            Run("Superficie: incorporar puntos y roturas (RF-20, RF-22)", TestSurfaceEditIncorporate);
            Run("Superficie: deshacer y ediciones aleatorias (RF-22)", TestSurfaceEditUndoRandom);
            RunRoad("Mapas: oráculos presentes (spec 023)", TestTerrainOraclesPresent, true);
            Run("Mapas: paletas, clasificación y color (spec 023, RF-1)", TestPaletteClassify);
            Run("Mapas: paletas .plm, colores*.dat y paletas.dat (spec 023, RF-1)", TestPaletteIO);
            Run("Mapas: paleta automática (spec 023, RF-2)", TestPaletteAuto);
            Run("Mapas: rugosidad máx − mín 3×3 (spec 023, RF-7)", TestRoughness);
            Run("Mapas: alturas por celda de 4 nodos (spec 023, RF-3)", TestHeightMap);
            Run("Mapas: escritura del .MDE de rugosidad (spec 023, RF-7)", TestMdeWriter);
            Run("Mapas: pendiente por triángulo, signo, rango y negativas (spec 023, RF-4)", TestSlopeMap);
            RunRoad("Mapas: pendientes de prueba_puntos frente al resultado de referencia (spec 023, RF-4)", TestSlopeMapOracle, true);
            Run("Mapas: orientaciones en 8 sectores de 50 gon (spec 023, RF-5)", TestAspectMap);
            RunRoad("Mapas: orientaciones de prueba_puntos frente al resultado de referencia (spec 023, RF-5)", TestAspectMapOracle, true);
            Run("Mapas: flechas de pendiente (spec 023, RF-6)", TestArrowMap);
            RunRoad("Mapas: flechas de prueba_puntos frente al resultado de referencia (spec 023, RF-6)", TestArrowMapOracle, true);
            Run("Mapas: contornos de zonas (spec 023, RF-4b)", TestZoneContours);
            Run("Mapas: visibilidad, casos construidos (spec 023, RF-8)", TestViewshed);
            RunRoad("Mapas: visibilidad frente al resultado de referencia (spec 023, RF-8)", TestViewshedOracle, true);
            Run("Mapas: rasterizar un TIN (spec 023, RF-8)", TestTinRaster);
            RunRoad("Mapas: ráster y visibilidad de un TIN frente al resultado de referencia (spec 023, RF-8)", TestTinRasterOracle, true);
            Run("Mapas: línea de visibilidad (spec 023, RF-9)", TestSightLine);
            Run("Mapas: sombreado con azimut y altitud (spec 023, RF-10)", TestHillshade);
            Run("Mapas: imagen TIFF y fichero de mundo (spec 023, RF-11)", TestMapImage);
            Run("Mapas: paletas por defecto e imagen de triángulos (spec 023, RF-1, RF-11)", TestDefaultPalettes);
            RunRoad("Mallas: oráculos presentes (spec 022a)", TestGridOraclesPresent, true);
            Run("Mallas: suavizar (spec 022a, RF-4)", TestGridSmooth);
            RunRoad("Mallas: suavizar frente al resultado de referencia (spec 022a, RF-4)", TestGridSmoothOracle, true);
            Run("Mallas: crear desde superficie (spec 022a, RF-1)", TestGridFromSurface);
            RunRoad("Mallas: crear desde superficie frente al resultado de referencia (spec 022a, RF-1)", TestGridFromSurfaceOracle, true);
            Run("Mallas: rellenar huecos (spec 022a, RF-6)", TestGridFillHoles);
            RunRoad("Mallas: rellenar huecos frente al resultado de referencia (spec 022a, RF-6)", TestGridFillHolesOracle, true);
            Run("Mallas: fusionar (spec 022a, RF-10)", TestGridMerge);
            RunRoad("Mallas: fusionar frente al resultado de referencia (spec 022a, RF-10)", TestGridMergeOracle, true);
            Run("Mallas: eliminar picos (spec 022a, RF-5)", TestGridDespike);
            RunRoad("Mallas: eliminar picos frente al resultado de referencia (spec 022a, RF-5)", TestGridDespikeOracle, true);
            Run("Mallas: filtrar, remuestrear, vaciar, desplazar e información (spec 022a)", TestGridTools);
            Run("Mallas: ida y vuelta de los resultados en .MDE (spec 022a, RF-13)", TestGridWriteBack);
            RunRoad("Mallas: rendimiento con 363 852 nodos (spec 022a)", TestGridPerformance);
            Run("Mallas: crear desde puntos y curvas (spec 022a, RF-2)", TestGridFromPoints);
            Run("Mallas: leer malla de caras 3D (spec 022a, RF-3)", TestGridFromFaces);
            Run("Curvas: generalizar, Douglas-Peucker y Visvalingam (spec 022b, RF-1)", TestCurveGeneralize);
            Run("Curvas: filtrar, Túnel, Punto Medio y Segmento Interior (spec 022b, RF-2)", TestCurveFilter);
            Run("Curvas: suavizar y discretizar (spec 022b, RF-3, RF-10)", TestCurveSmooth);
            Run("Curvas: unir (spec 022b, RF-4)", TestCurveJoin);
            Run("Curvas: partir y recortar (spec 022b, RF-5, RF-6)", TestCurveSplitClip);
            Run("Curvas: separar, cota y elevar (spec 022b, RF-7, RF-8)", TestCurveContourTools);
            Run("Curvas: interpolar y rendimiento (spec 022b, RF-9)", TestCurveInterpolate);
            Run("Transformaciones: métodos 2D (spec 024, RF-1)", TestTransform2D);
            Run("Eje: construcción, tangencias y curvas con los oráculos de referencia (spec 006a, RF-1 a RF-3)", TestAxisBuild);
            Run("Eje: PK, punto, proyección, desplazamiento y listados (spec 006a, RF-4 y RF-6)", TestAxisQuery);
            Run("Eje: invertir, desplazar el PK y recortar (spec 006a, RF-5)", TestAxisEdit);
            Run("Eje: exportar e importar .EJE (spec 006a, RF-7)", TestAxisEje);
            Run("Eje: suma de control de vértices (spec 006a, RF-10)", TestAxisChecksum);
            Run("Clotoide: adaptar a clotoide y a recta con el oráculo de referencia (spec 006b, RF-3 y RF-5)", TestClothoidInsertOracle);
            Run("Clotoide: Ejemplo03/Eje1.EJE leído, coherente y reescrito (spec 006b, RF-2 y RF-7)", TestClothoidEjemplo03);
            Run("Clotoide: serie, entrada y salida frente a una integración de referencia (spec 006b, RF-1)", TestClothoidMath);
            Run("Clotoide: PK, punto, radio y proyección con desplazamiento (spec 006b, RF-6)", TestClothoidQuery);
            Run("Clotoide: nodos del .EJE, escritura y lectura (spec 006b, RF-2 y RF-7)", TestClothoidNodes);
            Run("Clotoide: adaptar a clotoide y a recta, casos construidos (spec 006b, RF-3 a RF-5)", TestClothoidInsertCases);
            Run("Clotoide: invertir, recortar y listar (spec 006b, RF-1 y RF-8)", TestClothoidEditReport);
            Run("Alineaciones: análisis del oráculo de referencia (spec 006d, RF-2 a RF-4)", TestAlignmentOracleModel);
            Run("Alineaciones: bloque del .EJE leído y reescrito (spec 006d, RF-1 y RF-7)", TestAlignmentBlock);
            Run("Alineaciones: circunferencia por dos puntos y fijas con el oráculo (spec 006d, RF-2)", TestAlignmentFixed);
            Run("Alineaciones: giratorias del oráculo (spec 006d, RF-3)", TestAlignmentRotating);
            Run("Alineaciones: recalcular las 9 alineaciones de Ejemplo13 (spec 006d, RF-5)", TestAlignmentRecalc);
            Run("Alineaciones: móvil, errores y recálculo idempotente (spec 006d, RF-4 y RF-5)", TestAlignmentMobile);
            Run("Alineaciones: errores de referencia, edición que elimina alineaciones y rendimiento (spec 006d, RF-6 y RF-8)", TestAlignmentErrorsAndLimits);
            Run("Secciones: lectura del oráculo de referencia (spec 007, RF-7)", TestSectionOracleRead);
            Run("Secciones: lista de PK del oráculo (spec 007, RF-7)", TestSectionPks);
            Run("Secciones: peralte y sobreancho por PK (spec 007, RF-2)", TestSectionParameters);
            Run("Secciones: plataforma (spec 007, RF-3)", TestSectionPlatform);
            Run("Secciones: subrasante y pie de firme (spec 007, RF-4)", TestSectionFirmFoot);
            Run("Secciones: taludes y casos especiales (spec 007, RF-5 y RF-6)", TestSectionSlopes);
            Run("Secciones: sección de todos los PK sobre una superficie (spec 007, RF-7)", TestSectionSolveAll);
            Run("Secciones: .TRA, líneas por código y superficie (spec 007, RF-8)", TestSectionOutput);
            Run("Secciones: sección tipo como texto y tabla de taludes (spec 007, RF-1 y RF-10)", TestSectionText);
            Run("Peraltes: leer y reescribir .PER y .SOB (spec 028, RF-1)", TestPerSobRoundTrip);
            Run("Peraltes: generación frente a los oráculos de referencia (spec 028, RF-5)", TestPeralGenerateOracles);
            Run("Sobreanchos: generación frente a los oráculos de referencia (spec 028, RF-7 y RF-8)", TestSobGenerateOracles);
            Run("Peraltes: edición de .PER y .SOB (spec 028, RF-3)", TestPerSobEdit);
            Run("Peraltes: listado con interpolación (spec 028, RF-2)", TestPerSobListing);
            Run("Peraltes: tablas de peralte y sobreancho (spec 028, RF-4, RF-6 y RF-7)", TestSuperTables);
            Run("Peraltes: casos sintéticos y rendimiento (spec 028, RF-5 y RNF-2)", TestSuperSynthetic);
            Run("Hojas: matriz, estimación y numeración frente al resultado de referencia (spec 029a, RF-1 y RF-2)", TestSheetGrid);
            Run("Hojas: asignación y partido frente al resultado de referencia (spec 029a, RF-3 y RF-4)", TestSheetSplit);
            Run("Hojas: nombres y rendimiento (spec 029a, RF-8, RF-10 y RNF-2)", TestSheetNamesAndPerf);
            Run("Utilidades: elevar a la superficie frente al resultado de referencia (spec 029b, RF-1)", TestUtilElevation);
            Run("Utilidades: longitudes 2D y 3D y pendiente (spec 029b, RF-2)", TestUtilMeasure);
            Run("Utilidades: listas de capas .CAP (spec 029b, RF-3)", TestUtilLayerList);
            Run("Utilidades: rótulo de pendiente (spec 029b, RF-5)", TestUtilSlopeMark);
            Run("Utilidades: rendimiento de la elevación (spec 029b, RNF-2)", TestUtilPerformance);
            Run("Secciones: terreno modificado de Solera frente al resultado de referencia (spec 007, RF-7)", TestSectionOracleSolve);
            Run("Rasante: evaluación con el listado de referencia, circular y asimétrico (spec 006c, RF-1 a RF-3)", TestGradeEvalOracles);
            Run("Rasante: Solera.RAS reconstruido y cotas del listado (spec 006c, RF-1 a RF-3)", TestGradeSolera);
            Run("Rasante: relaciones Kv/T/F y continuidad en las tangencias (spec 006c, RF-2 y RF-3)", TestGradeProperties);
            Run("Rasante: validaciones, solapes y pendiente máxima (spec 006c, RF-4)", TestGradeCheck);
            Run("Rasante: listado, tangencias, intervalo y cota roja (spec 006c, RF-6)", TestGradeReport);
            Run("Rasante: casos límite y rendimiento (spec 006c, RF-3 y RNF-2)", TestGradeLimits);
            Run("Rasante: insertar, borrar, mover, acuerdo, punto de paso, desplazar e invertir (spec 006c, RF-5)", TestGradeEdit);
            Run("Rasante: muestreo para el dibujo (spec 006c, RF-10)", TestGradeSample);
            Run("Rasante: construcción desde vértices, terreno y marco del perfil (spec 006c, RF-7)", TestGradeBuild);
            Run("Rasante: ficheros .RAS y Eje1.RAS desde Eje1.LON (spec 006c, RF-1 y RF-7)", TestGradeFiles);
            Run("Transformaciones: 3D y 2D+1D (spec 024, RF-2)", TestTransform3D);
            Run("Transformaciones: estadísticos, inversa y aplicar (spec 024, RF-3, RF-4)", TestTransformStats);
            Run("Transformaciones: ángulos sexagesimales (spec 024, RF-4)", TestTransformAngles);
            Run("Transformaciones: .NTR e informe (spec 024, RF-5)", TestTransformNtr);
            Run("Transformaciones: planas-proyectadas y ficheros (spec 024, RF-6, RF-7)", TestTransformHomothety);
            Run("Transformaciones: rendimiento (spec 024, RNF-2)", TestTransformPerformance);
            Run("Transformaciones: puntos (spec 024, RF-9)", TestTransformPoints);
            Run("Segmento: modelo y .ITSEG (spec 032a, RF-1 y RF-2)", TestSegmentModel);
            Run("Segmento: sección tipo .ITSEC (spec 032a, RF-1 y RF-2)", TestSegmentSectionFile);
            Run("Segmento: Automático (spec 032a, RF-3)", TestSegmentAuto);
            Run("Segmento: informe por PK (spec 032a, RF-4)", TestSegmentReport);
            Run("Segmento: verificación (spec 032a, RF-5)", TestSegmentVerify);
            Run("Segmento: rendimiento de 5 km (spec 032a, RNF-2)", TestSegmentPerformance);
            Run("Segmento: extraer un tramo con PK original (spec 032a, RF-6)", TestSegmentExtract);
            Run("Segmento: polilínea 3D de Solera y vuelta (spec 032a, RF-7)", TestSegmentPolyline);
            Run("Segmento: desde eje y puntos (spec 032a, RF-8)", TestSegmentFromPoints);
            Run("Segmento: desde ficheros con rutas relativas (spec 032a, RF-2 y RF-11)", TestSegmentFromFiles);
            Run("Transversales: muestreo de PK (spec 034a, RF-1)", TestCrossSampler);
            Run("Transversales: generar (spec 034a, RF-1)", TestCrossGenerate);
            Run("Transversales: extremos Repetir e Interpolar (spec 034a, RF-1)", TestCrossGenerateEnds);
            Run("Transversales: generar todo Solera (spec 034a, RF-1)", TestCrossGenerateSolera);
            Run("Transversales: cabecera y .tgn (spec 034a, RF-2)", TestCrossHeaderTgn);
            Run("Transversales: varias superficies y varios ejes (spec 034a, RF-3 y RF-4)", TestCrossMulti);
            Run("Transversales: desplazar, invertir y prolongar frente al resultado de referencia (spec 034a, RF-5)", TestCrossEditOracles);
            Run("Transversales: desplazar eje y cotas (spec 034a, RF-5)", TestCrossShiftAxisElevation);
            Run("Transversales: copia .BAK (spec 034a, RF-6)", TestCrossSaveBackup);
            Run("Transversales: filtros (spec 034a, RF-5)", TestCrossFilters);
            Run("Transversales: listados (spec 034a, RF-7)", TestCrossListing);
            Run("Transversales: unir (spec 034a, RF-8)", TestCrossJoin);
            Run("Transversales: concatenar y comparar (spec 034a, RF-8)", TestCrossConcatCompare);
            Run("Transversales: recortar con polilíneas (spec 034a, RF-8)", TestCrossTrim);
            Run("Transversales: cotas de longitudinal e insertar polilíneas (spec 034a, RF-9)", TestCrossLonPolylines);
            Run("Dibujo: plan de primitivas (spec 034b, T0.2)", TestDrawPlan);
            Run("Dibujo: carga de los volcados de referencia (spec 034b, T0.2)", TestDrawOracleLoad);
            Run("Dibujo: reglas de la disposición (spec 034b, RF-1)", TestDrawLayoutRules);
            Run("Dibujo: disposición de Solera8 (spec 034b, RF-1)", TestDrawLayoutBuild);
            Run("Dibujo: título, terreno y eje (spec 034b, RF-2)", TestDrawTerrain);
            Run("Dibujo: guitarra (spec 034b, RF-2)", TestDrawGuitar);
            Run("Dibujo: opciones configurables (spec 034b, RF-3)", TestDrawOptionsConfigurable);
            Run("Dibujo: formato de números (spec 034b)", TestDrawNumberFormat);
            Run("Dibujo: avanzadas y estilo .ITTDB (spec 034b, RF-5 y RF-6)", TestDrawAdvancedAndStyle);
            Run("Dibujo: cortes en planta (spec 034b, RF-7)", TestDrawPlanta);
            Run("Dibujo: proyectar polilíneas (spec 034b, RF-8)", TestProjectPolyline);
            Run("Dibujo: proyectar puntos y rotular (spec 034b, RF-9 y RF-10)", TestProjectPointsAndAnnotate);
            Run("Dibujo: vínculo de la matriz (spec 034b, RF-11)", TestCrossLinkModel);
            Run("Dibujo: elementos sobre el perfil (spec 034b, RF-4)", TestDrawOnProfile);
            Run("Cubicación por perfiles: listados de referencia (spec 036, RF-1 a RF-4)", TestCrossVolumeOracles);
            Run("Cubicación por perfiles: curvatura (spec 036, RF-7)", TestCrossVolumeCurvature);
            Run("Cubicación por perfiles: taludes y límites (spec 036, RF-5, RF-6)", TestCrossVolumeSlopes);
            Run("Esviados: ficheros de referencia (spec 037, RF-3)", TestSkewOracleFiles);
            Run("Esviados: signo del esviaje (spec 037, RF-3)", TestSkewSignDeduction);
            Run("Esviados: .TRE ida y vuelta (spec 037, RF-1)", TestTreRoundTrip);
            Run("Esviados: el esviaje sobrevive a CrossEdit (spec 037, RF-1)", TestSkewKeptByEdit);
            Run("Esviados: lista de PK .TED y expansión (spec 037, RF-2)", TestTedRoundTripExpand);
            Run("Esviados: validación de grupos (spec 037, RF-5)", TestSkewValidation);
            Run("Esviados: texto de los grupos (spec 037, RF-8)", TestSkewGroupsText);
            Run("Esviados: lector por extensión (spec 037, RF-10)", TestCrossFilesByExtension);
            Run("Editor: operaciones del modelo (spec 037, RF-12)", TestEditModelOps);
            Run("Editor: reglas del manual (spec 037, RF-12)", TestEditModelRules);
            Run("Editor: deshacer y rehacer (spec 037, RF-12)", TestEditModelUndo);
            Run("Editor: guardar frente al editor de referencia (spec 037, RF-15)", TestEditorSaveOracle);
            Run("Editor: visor, ventana y zoom (spec 037, RF-13)", TestProfileViewMath);
            Run("Editor: rejilla (spec 037, RF-13)", TestProfileViewGrid);
            Run("Editor: cortes vecinos y colores (spec 037, RF-13)", TestProfileNeighbors);
            Run("Editor: imán y medidas (spec 037, RF-14)", TestProfileSnapMeasure);
            Run("Firmes: oráculos de referencia (spec 032b1, RF-5 y RF-6)", TestPavementOracleFiles);
            Run("Firmes: catálogo y materiales (spec 032b1, RF-3)", TestPavementCatalog);
            Run("Firmes: capas en el .ITSEC (spec 032b1, RF-1)", TestPavementLayersFile);
            Run("Firmes: validación de capas (spec 032b1, RF-2)", TestPavementValidation);
            Run("Firmes: geometría de las capas frente al resultado de referencia (spec 032b1, RF-4)", TestPavementGeometryOracle);
            Run("Firmes: superficies de las capas (spec 032b1, RF-5)", TestPavementAreaOracle);
            Run("Firmes: volúmenes de las capas frente al resultado de referencia (spec 032b1, RF-6)", TestPavementVolumeOracle);
            Run("Firmes: listados (spec 032b1, RF-7)", TestPavementListing);
            Run("Firmes: catálogo aplicado a un vector (spec 032b1, RF-3)", TestPavementCatalogApply);
            Run("Firmes: medición de un segmento (spec 032b1, RF-6 y RF-9)", TestPavementSegment);
            Run("Firmes: modelo del cuadro de capas (spec 032b1, RF-9)", TestPavementLayersModel);
            Run("Mediciones de Firmes: cargadores de los oráculos (spec 032b2, T0.1)", TestMedicionesOracleFiles);
            Run("Mediciones de Firmes: tabla frente al resultado de referencia y propiedades (spec 032b2, RF-1 a RF-4)", TestMedicionesTable);
            Run("Mediciones de Firmes: listado (spec 032b2, RF-5)", TestMedicionesListing);
            Run("Mediciones de Firmes: segmento de Ejemplo10 (spec 032b2, RF-1)", TestMedicionesSegment);
            Run("Dibujo de transversales: líneas de capa de firme (spec 032b2, RF-6)", TestCrossDrawLayers);
            Run("Unidades de obra: lector BC3 sintético (spec 032c, RF-1)", TestBc3Small);
            Run("Unidades de obra: bases BC3 reales (spec 032c, RF-1)", TestBc3Real);
            Run("Unidades de obra: base de ACV (spec 032c, RF-2)", TestAcv);
            Run("Unidades de obra: texto de la asignación (spec 032c, RF-3)", TestWorkUnitText);
            Run("Unidades de obra: .ITSEC con asignaciones (spec 032c, RF-4)", TestWorkUnitSectionFile);
            Run("Unidades de obra: mediciones geométricas (spec 032c, RF-5 y RF-6)", TestWorkUnitMeasures);
            Run("Unidades de obra: informe y consumos (spec 032c, RF-7 y RF-8)", TestWorkUnitReport);
            Run("Unidades de obra: presupuesto y BC3 (spec 032c, RF-9)", TestWorkUnitBudget);
            Run("Unidades de obra: listados (spec 032c, RF-7 a RF-9)", TestWorkUnitListings);
            Run("Unidades de obra: rutas de las bases (spec 032c, RNF-1)", TestWorkUnitFiles);
            Run("Unidades de obra: capas de un segmento (spec 032c, RF-6)", TestWorkUnitSegment);
            Run("Unidades de obra: cuadro de capas (spec 032c, RF-11)", TestWorkUnitLayersModel);
            Run("Áreas: .ITSEC con cuneta, geología, tierra vegetal y muro (spec 038, RF-2)", TestAreasSectionFile);
            Run("Áreas: cuneta en el solver (spec 038, RF-2)", TestAreasSolverDitch);
            Run("Áreas: perfil de proyecto (spec 038, RF-1)", TestAreasProfile);
            Run("Áreas: Listado de Áreas frente al resultado de referencia (spec 038, RF-4 y RF-5)", TestAreasListingOracle);
            Run("Áreas: superficie mínima y factores (spec 038, RF-5)", TestAreasMinimumAndFactors);
            Run("Áreas: geología y tierra vegetal (spec 038, RF-6)", TestAreasGeology);
            Run("Áreas: vectores de la plataforma (spec 038, RF-7)", TestAreasPlatform);
            Run("Áreas: Mediciones de Transversales frente al resultado de referencia (spec 038, RF-8 y RF-10)", TestAreasTransversals);
            Run("Áreas: Mediciones de Taludes frente al resultado de referencia (spec 038, RF-9)", TestAreasSlopes);
            Run("Áreas: tablas y listados (spec 038, RF-3 y RF-11)", TestAreasTablesAndListings);
            Run("Cubicación: áreas a cada lado del eje (spec 039, RF-1 y RF-4)", TestCubicationSides);
            Run("Cubicación: volúmenes de Ejemplo10 con áreas medias y prismatoide (spec 039, RF-2)", TestCubicationVolumes);
            Run("Cubicación: Listado de Volúmenes y tierra vegetal (spec 039, RF-5)", TestCubicationVolumesTable);
            Run("Cubicación: listados en texto, CSV y tabla (spec 039, RF-7)", TestCubicationListings);
            Run("Cubicación: segmento (spec 039, RF-6)", TestCubicationSegment);
            Run("Obra ejecutada: regla de la superficie ejecutada (spec 040, RF-2)", TestExecutionRule);
            Run("Obra ejecutada: ExecutedWork por PK y totales (spec 040, RF-1, RF-3)", TestExecutedWork);
            Run("Obra ejecutada: totales y listado de volúmenes (spec 040, RF-3, RF-4)", TestExecutedTables);
            Run("Obra ejecutada: texto, CSV y tabla de los listados (spec 040, RF-6)", TestExecutedListing);
            Run("Obra ejecutada: segmento con .TRA del estado actual (spec 040, RF-1, RF-2, RF-7)", TestExecutedSegment);
            Run("Certificación rápida: cotas medidas desde los puntos (spec 041, RF-1, RF-2)", TestMeasuredLevels);
            Run("Certificación rápida: total, ejecutada y falta por PK (spec 041, RF-3, RF-4)", TestCertificationWork);
            Run("Certificación rápida: tablas de superficies y volúmenes (spec 041, RF-5)", TestCertificationTables);
            Run("Certificación rápida: texto, CSV y tabla del listado (spec 041, RF-5, RF-7)", TestCertificationListing);
            Run("Certificación rápida: segmento con puntos medidos (spec 041, RF-1, RF-2, RF-6)", TestCertificationSegment);
            Run("Replanteo: modelo de base, duplicados y código PK (spec 027a, RF-1)", TestStakeBase);
            Run("Replanteo: fichero de bases .BSE (spec 027a, RF-2)", TestBaseFile);
            Run("Replanteo: azimut centesimal y distancia (spec 027a, RF-3)", TestStakingAzimuth);
            Run("Replanteo: polar, bisección y cero recíproco (spec 027a, RF-4)", TestStakeFrame);
            Run("Replanteo: PK de replanteo de un eje y lados (spec 027a, RF-5)", TestStakeAxisPks);
            Run("Replanteo: puntos por PK y desplazamiento y fichero .PKD (spec 027a, RF-6, RF-8)", TestStakePointsAt);
            Run("Replanteo: PK y desplazamiento de puntos respecto a un eje (spec 027a, RF-7)", TestStakeProjectPoints);
            Run("Replanteo: textos, .PUN, CSV y tabla de los listados (spec 027a, RF-9)", TestStakeListing);
            Run("Replanteo: replanteos y bases frente al resultado de referencia (spec 027a, RF-5 a RF-10)", TestStakeOut);
            Run("Comparar: conjunto de superficies del trabajo (spec 042, RF-1)", TestSurfaceSet);
            Run("Comparar: muestreo común de varias superficies y ficheros (spec 042, RF-2, RF-6)", TestCompareSampling);
            Run("Comparar: línea de corte de un perfil rápido (spec 042, RF-3)", TestCompareLine);
            Run("Comparar: áreas y volúmenes entre superficies (spec 042, RF-4, RF-5, RF-9)", TestCompareAreas);
            Run("Comparar: dibujo de varias superficies superpuestas (spec 042, RF-8)", TestCompareDraw);
            Run("Comparar: perfil longitudinal de varias superficies y .LON (spec 042, RF-6, RF-8)", TestCompareLong);
            RunRoad("Tierras: techo de taludes de cuatro aguas con inglete (spec 043, RF-1)", TestSlopeRoofConvex, true);
            Run("Tierras: taludes por lado, cota por vértice y poligonales cóncavas (spec 043, RF-1)", TestSlopeRoofGeneral);
            RunRoad("Tierras: contacto de los taludes con el terreno por cota de explanada (spec 043, RF-2)", TestEarthContactExplanada, true);
            RunRoad("Tierras: superficie nueva de las variantes solo desmonte y solo terraplen (spec 043, RF-4)", TestEarthVariantSurface, true);
            Run("Tierras: rendimiento con 100 000 triangulos (spec 043, RNF-2)", TestEarthPerformance);
            RunRoad("Masas: segmento, coherencia y rendimiento con 4 000 perfiles (spec 044, RNF-2, RNF-3)", TestMassSegmentAndPerformance, true);
            RunRoad("Listados: P.K. del listado de segmento (spec 027b, RF-1)", TestSegmentStations, true);
            RunRoad("Listados: formatos de líneas y plataforma (spec 027b, RF-9, RF-10)", TestSegmentStakeFormats, true);
            RunRoad("Listados: replanteo de transversales frente al resultado de referencia (spec 027b, RF-8)", TestTraStakeout, true);
            RunRoad("Listados: capas frente al resultado de referencia (spec 027b, RF-7)", TestLayerListing, true);
            RunRoad("Listados: desde un segmento propio, con bases y rendimiento (spec 027b, RF-9, RNF-2, RNF-3)", TestSegmentStakeFromSegment, true);
            RunRoad("Listados: nombres de las líneas de la sección (spec 027b, RF-2, RF-6)", TestSectionLines, true);
            RunRoad("Listados: líneas, cunetas y taludes frente al resultado de referencia (spec 027b, RF-3, RF-5, RF-6)", TestSegmentListings, true);
            RunRoad("Listados: plataformas y tabla de cotas (spec 027b, RF-4, RF-5)", TestSegmentPlatformAndElevations, true);
            RunRoad("Masas: dibujo del diagrama frente al resultado de referencia (spec 044, RF-3, RF-8)", TestMassDraw, true);
            RunRoad("Masas: fichero .DMS propio y lectura del de referencia (spec 044, RF-7)", TestMassDms, true);
            RunRoad("Masas: tramos con los factores de desmonte y terraplen (spec 044, RF-1)", TestMassStretches, true);
            RunRoad("Masas: bloques de desmonte y terraplen (spec 044, RF-2)", TestMassBlocks, true);
            RunRoad("Masas: curva por tramos frente al resultado de referencia (spec 044, RF-3)", TestMassCurve, true);
            RunRoad("Masas: vertederos, acopios y tabla de costes (spec 044, RF-4, RF-5)", TestMassStore, true);
            RunRoad("Masas: movimientos de tierras y su coste (spec 044, RF-6)", TestMassMoves, true);
            RunRoad("Tierras: vaciar y fundir con Ejemplo12 (spec 043, RF-8)", TestSurfaceMergeEjemplo12, true);
            Run("Tierras: vaciado por areas (spec 043, RF-8)", TestSurfaceClip);
            Run("Tierras: fusion de superficies (spec 043, RF-8)", TestSurfaceMerge);
            RunRoad("Tierras: volumen objetivo y resumen de volumenes (spec 043, RF-6, RF-7)", TestEarthVolume, true);
            RunRoad("Tierras: Terreno4.SUP de la guia con taludes por lado (spec 043, RF-1, RF-5)", TestEarthTerreno4);
            RunRoad("Tierras: superficies nuevas frente a Terreno2.SUP y Terreno3.SUP de referencia (spec 043, RF-2, RF-3, RF-5)", TestEarthOracles, true);
            Run("Tierras: superficie nueva por edicion local del TIN (spec 043, RF-5)", TestEarthSurface);
            Run("Tierras: variantes solo desmonte y solo terraplén (spec 043, RF-4)", TestEarthContactVariants);
            RunRoad("Tierras: contacto por cota de terreno (spec 043, RF-3)", TestEarthContactTerreno, true);
            Run("Áreas: segmento (spec 038, RF-1 y RF-12)", TestAreasSegment);
            Run("Intersecciones: ficheros de referencia de Ejemplo14 (spec 032d, RF-1)", TestJunctionReference);
            Run("Intersecciones: eje recta-curva-recta (spec 032d, RF-1 y RF-2)", TestJunctionAxisRcr);
            Run("Intersecciones: eje con clotoides y designado (spec 032d, RF-1 y RF-2)", TestJunctionAxisClothoid);
            Run("Intersecciones: segmento de la bocina (spec 032d, RF-3)", TestJunctionSegment);
            Run("Intersecciones: datos de la bocina (spec 032d, RF-3)", TestJunctionFile);
            Run("Intersecciones: rasante del enlace (spec 032d, RF-4)", TestJunctionGrade);
            Run("Intersecciones: transversales del enlace (spec 032d, RF-6)", TestJunctionTransversals);
            Run("Intersecciones: sección y peralte de la bocina (spec 032d, RF-7)", TestJunctionSection);
            Run("Intersecciones: terreno modificado de la bocina (spec 032d, RF-8)", TestJunctionTerrain);
            Run("Esviados: oráculo A de referencia (spec 037, RF-3)", TestSkewOracleA);
            Run("Esviados: oráculo B de referencia (spec 037, RF-3)", TestSkewOracleB);
            Run("Esviados: esviaje 0 es el corte normal (spec 037, RF-4)", TestSkewZeroIsNormal);
            Run("Esviados: geometría del corte (spec 037, RF-3)", TestSkewGeometry);
            Run("Esviados: esviaje 100 paralelo al eje (spec 037, RF-3)", TestSkewParallel);
            Run("Esviados: rendimiento de 500 cortes (spec 037, RNF-2)", TestSkewPerformance);
            Run("Esviados: listado P.K./Esviaje (spec 037, RF-6)", TestSkewListing);
            Run("Esviados: dibujo de un .TRE frente al resultado de referencia (spec 037, RF-7)", TestSkewDrawMatch);
            Run("Cubicación por perfiles: intervalos y casos límite (spec 036, RF-6)", TestCrossVolumeCalcLimits);
            Run("Cubicación por perfiles: listado y totales (spec 036, RF-8)", TestCrossVolumeReport);
            Run("Cubicación por perfiles: dibujo (spec 036, RF-10)", TestCrossVolumeDraw);
            Run("Cubicación por perfiles: fronteras (spec 036, RF-6)", TestCrossVolumeBoundary);
            Run("Guitarras: modelo y catálogo (spec 035, RF-1)", TestGuitarModel);
            Run("Guitarras: fichero .ITGTR (spec 035, RF-2)", TestGuitarFile);
            Run("Guitarras: importar .GTR (spec 035, RF-3)", TestGtrImport);
            Run("Guitarras: filas básicas frente al resultado de referencia (spec 035, RF-4)", TestGuitarRowsBasic);
            Run("Guitarras: rojas y pendientes frente al resultado de referencia (spec 035, RF-4)", TestGuitarRowsRedSlopes);
            Run("Guitarras: otros elementos (spec 035, RF-4)", TestGuitarRowsOthers);
            Run("Guitarras: disposición frente al resultado de referencia (spec 035, RF-5)", TestGuitarLayout);
            Run("Guitarras: disposición, casos límite (spec 035, RF-5)", TestGuitarLayoutLimits);
            Run("Guitarras: resolver la guitarra elegida (spec 035, RF-2)", TestGuitarResolve);
            Run("Guitarras: transversales (spec 035, RF-6, RF-9)", TestGuitarCross);
            Run("Guitarras: datos de la rasante (spec 035, RF-8)", TestGuitarGrade);
            Run("Guitarras: operaciones del cuadro de definición (spec 035, RF-7)", TestGuitarEdit);
            Run("Crear transversales: Convertir Longitudinal (spec 034c, RF-1)", TestConvLon);
            Run("Crear transversales: Longitudinal, límites y propiedades (spec 034c, RF-1)", TestConvLonLimits);
            Run("Crear transversales: Interpolar cortes (spec 034c, RF-4)", TestConvInterpolate);
            Run("Crear transversales: Interpolar, límites y propiedades (spec 034c, RF-4)", TestConvInterpolateLimits);
            Run("Crear transversales: Sección Sencilla (spec 034c, RF-3)", TestConvSimpleSection);
            Run("Crear transversales: Sección Sencilla, casos y errores (spec 034c, RF-3)", TestConvSimpleSectionCases);
            Run("Crear transversales: Convertir Puntos (spec 034c, RF-2)", TestConvPoints);
            Run("Crear transversales: Puntos, casos y rendimiento (spec 034c, RF-2)", TestConvPointsCases);
            Run("Crear transversales: Convertir Perfiles en Planta (spec 034c, RF-5)", TestConvPlan);
            Run("Crear transversales: Perfiles dibujados, vínculo (spec 034c, RF-6)", TestConvDrawingLink);
            Run("Crear transversales: Perfiles dibujados, capas (spec 034c, RF-6)", TestConvDrawingLayers);
            Run("Crear transversales: Entrada manual (spec 034c, RF-7)", TestConvManual);
            Run("Crear transversales: Planta, casos (spec 034c, RF-5)", TestConvPlanCases);
            Run("Formato PK", () => { Check(GeomUtil.FormatPk(1234.5) == "1+234.50", "1+234.50"); Check(GeomUtil.FormatPk(20) == "0+020.00", "0+020.00"); Check(GeomUtil.FormatPk(999.999) == "1+000.00", GeomUtil.FormatPk(999.999)); });
            // La última: registra el proveedor de páginas de códigos y taparía, en .NET 8/10, un GetEncoding(1252) suelto en otra prueba
            Run("Página de códigos 1252 en todos los entornos (spec 013, RF-8)", TestTextEncodings);

            Console.WriteLine(_fail == 0 ? "\nTODAS LAS PRUEBAS OK" : "\nFALLOS: " + _fail);
            return _fail == 0 ? 0 : 1;
        }

        /// <summary>Con ITCP_SOLO=texto solo se ejecutan las pruebas cuyo nombre lo contiene (para iterar rápido).</summary>
        static bool Skipped(string name) { string only = Environment.GetEnvironmentVariable("ITCP_SOLO"); return !string.IsNullOrEmpty(only) && name.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0; }

        static void Run(string name, Action a)
        {
            if (Skipped(name)) return;
            var sw = Stopwatch.StartNew();
            try
            {
                a();
                Console.WriteLine("[OK]   {0} ({1} ms)", name, sw.ElapsedMilliseconds);
            }
            catch (Exception e)
            {
                _fail++;
                Console.WriteLine("[FAIL] {0}: {1}", name, e);
            }
        }

        static void Check(bool cond, string msg)
        {
            if (!cond) throw new Exception("Comprobación fallida: " + msg);
        }

        static string Ex(string rel) => Path.Combine(_ex, rel);

        static void TestSupAll()
        {
            foreach (var f in Directory.GetFiles(_ex, "*.SUP", SearchOption.AllDirectories))
            {
                var t = SupFile.Read(f);
                Console.WriteLine("       {0}: v={1} t={2} Z[{3:F2}..{4:F2}]", f.Substring(_ex.Length), t.VertexCount, t.TriangleCount, t.MinZ, t.MaxZ);
                Check(t.TriangleCount > t.VertexCount, "triángulos > vértices en " + f);
            }
        }

        static void TestSupZ()
        {
            var t = SupFile.Read(Ex(@"Ejemplo04\topografico.SUP"));
            Check(t.VertexCount == 742, "742 vértices");
            Check(t.TriangleCount == 1328, "1328 triángulos (Euler), hay " + t.TriangleCount);
            int bad = 0;
            for (int i = 0; i < t.VertexCount; i++)
                if (!t.TryGetZ(t.X[i], t.Y[i], out double z) || Math.Abs(z - t.Z[i]) > 1e-6) bad++;
            Check(bad == 0, "cota en vértices, errores=" + bad);
            // Área de triángulos = área del casco aproximadamente y sin solapes: suma de áreas
            double area = 0;
            for (int k = 0; k < t.T.Length; k += 3)
            {
                int a = t.T[k], b = t.T[k + 1], c = t.T[k + 2];
                double cr = (t.X[b] - t.X[a]) * (t.Y[c] - t.Y[a]) - (t.Y[b] - t.Y[a]) * (t.X[c] - t.X[a]);
                Check(cr >= 0, "orientación antihoraria");
                area += cr / 2;
            }
            Console.WriteLine("       área triangulada = {0:F1} m²", area);
        }

        static void TestMde()
        {
            string mde = Ex(@"Ejemplo03\Resultados\topograficoInicial.MDE");
            if (!File.Exists(mde)) { Console.WriteLine("       (no hay MDE)"); return; }
            var g = GridDem.ReadMde(mde);
            var t = SupFile.Read(Ex(@"Ejemplo03\topograficoInicial.SUP"));
            Console.WriteLine("       " + g.Describe().Replace("\n", "\n       "));
            var rnd = new Random(1);
            double sum = 0; int n = 0;
            for (int i = 0; i < 2000; i++)
            {
                double x = t.Bounds.MinX + rnd.NextDouble() * t.Bounds.Width;
                double y = t.Bounds.MinY + rnd.NextDouble() * t.Bounds.Height;
                if (t.TryGetZ(x, y, out double zt) && g.TryGetZ(x, y, out double zg)) { sum += Math.Abs(zt - zg); n++; }
            }
            double mean = sum / Math.Max(1, n);
            Console.WriteLine("       diferencia media |SUP-MDE| = {0:F3} m en {1} puntos", mean, n);
            Check(n > 500 && mean < 0.25, "MDE coincide con la SUP");
        }

        static List<PointRecord> _demo;

        static void TestPoints()
        {
            var lines = PointFile.ReadLines(Ex(@"Ejemplo01\Demo1.pun"));
            var f = PointFile.Guess(lines);
            Console.WriteLine("       formato detectado: {0} sep={1} saltar={2}", f.FieldsString, f.Separator, f.SkipLines);
            Check(f.FieldsString.StartsWith("NXYZ"), "NXYZ");
            var errors = new List<string>();
            _demo = PointFile.Parse(lines, f, errors);
            Console.WriteLine("       {0} puntos, {1} errores; ejemplo: {2} {3} {4} {5} '{6}'", _demo.Count, errors.Count,
                _demo[15].Name, _demo[15].X, _demo[15].Y, _demo[15].Z, _demo[15].Code);
            Check(errors.Count == 0, "sin errores");
            Check(_demo.Any(p => p.Code == "ALB I"), "código con espacio");

            // Exportar CSV con ; y coma decimal, y releer
            var ef = new PointFormat
            {
                Fields = PointFormat.ParseFields("NXYZC"),
                Separator = FieldSeparator.PuntoYComa, DecimalComma = true, WriteHeader = true, DecimalsXY = 3, DecimalsZ = 3
            };
            string csv = Path.Combine(_out, "demo1.csv");
            PointFile.Write(csv, _demo, ef);
            var back = PointFile.Read(csv, new PointFormat { Fields = ef.Fields, Separator = ef.Separator, DecimalComma = true, SkipLines = 1 }, errors);
            Check(back.Count == _demo.Count && Math.Abs(back[10].X - _demo[10].X) < 1e-6 && back[15].Code == _demo[15].Code, "ida y vuelta CSV");
            var g2 = PointFile.Guess(PointFile.ReadLines(csv));
            Console.WriteLine("       CSV detectado: {0} sep={1} coma={2} saltar={3}", g2.FieldsString, g2.Separator, g2.DecimalComma, g2.SkipLines);
            Check(g2.Separator == FieldSeparator.PuntoYComa && g2.DecimalComma && g2.SkipLines == 1, "detección CSV");
        }

        static Tin _tin;

        static void TestDelaunay()
        {
            var pts = _demo.Select(p => new XYZ(p.X, p.Y, p.Z)).ToList();
            _tin = TinBuilder.Build(pts, new TinBuildOptions(), out int dup);
            int n = _tin.VertexCount, h = _tin.BoundaryEdges().Count;
            Console.WriteLine("       {0} vértices, {1} triángulos, casco {2}, duplicados {3}", n, _tin.TriangleCount, h, dup);
            Check(_tin.TriangleCount == 2 * n - 2 - h, "Euler: T = 2n-2-h");
            // Propiedad de Delaunay: ningún vértice dentro del círculo circunscrito (muestreo)
            int viol = 0;
            for (int k = 0; k < _tin.T.Length; k += 3)
            {
                int a = _tin.T[k], b = _tin.T[k + 1], c = _tin.T[k + 2];
                for (int v = 0; v < n; v++)
                {
                    if (v == a || v == b || v == c) continue;
                    if (InCircle(_tin, a, b, c, v) > 1e-6) viol++;
                }
            }
            Check(viol == 0, "Delaunay, violaciones=" + viol);

            // Rendimiento con 200.000 puntos
            var rnd = new Random(2);
            var big = new List<XYZ>();
            for (int i = 0; i < 200000; i++) big.Add(new XYZ(569000 + rnd.NextDouble() * 1000, 4123000 + rnd.NextDouble() * 1000, rnd.NextDouble() * 100));
            var sw = Stopwatch.StartNew();
            var bt = TinBuilder.Build(big, new TinBuildOptions(), out _);
            Console.WriteLine("       200.000 puntos triangulados en {0} ms ({1} triángulos)", sw.ElapsedMilliseconds, bt.TriangleCount);
            sw.Restart();
            int ok = 0;
            for (int i = 0; i < 100000; i++) if (bt.TryGetZ(569000 + rnd.NextDouble() * 1000, 4123000 + rnd.NextDouble() * 1000, out _)) ok++;
            Console.WriteLine("       100.000 consultas de cota en {0} ms ({1} dentro)", sw.ElapsedMilliseconds, ok);
        }

        static double InCircle(Tin t, int a, int b, int c, int p)
        {
            double ax = t.X[a] - t.X[p], ay = t.Y[a] - t.Y[p];
            double bx = t.X[b] - t.X[p], by = t.Y[b] - t.Y[p];
            double cx = t.X[c] - t.X[p], cy = t.Y[c] - t.Y[p];
            return (ax * ax + ay * ay) * (bx * cy - cx * by) - (bx * bx + by * by) * (ax * cy - cx * ay) + (cx * cx + cy * cy) * (ax * by - bx * ay);
        }

        static void TestContours()
        {
            var t = SupFile.Read(Ex(@"Ejemplo04\topografico.SUP"));
            int total = 0, closed = 0;
            for (double z = Math.Ceiling(t.MinZ); z <= t.MaxZ; z += 1)
            {
                var cs = t.Contour(z);
                foreach (var c in cs)
                {
                    total++;
                    if (Math.Abs(c[0].X - c[c.Count - 1].X) < 1e-9 && Math.Abs(c[0].Y - c[c.Count - 1].Y) < 1e-9) closed++;
                    // Comprobar que los puntos de la curva están a su cota en la superficie
                    var m = c[c.Count / 2];
                    if (t.TryGetZ(m.X, m.Y, out double zz)) Check(Math.Abs(zz - z) < 1e-6, "punto de curva a su cota");
                }
            }
            Console.WriteLine("       {0} curvas (cerradas {1}) cada 1 m entre {2:F1} y {3:F1}", total, closed, t.MinZ, t.MaxZ);
            Check(total > 20, "hay curvas");
            var gc = GridDem.ReadMde(Ex(@"Ejemplo03\Resultados\topograficoInicial.MDE")).Contour(370);
            Console.WriteLine("       malla MDE: {0} curvas a cota 370", gc.Count);
        }

        static void TestLandXml()
        {
            var t = SupFile.Read(Ex(@"Ejemplo04\topografico.SUP"));
            string f = Path.Combine(_out, "topografico.xml");
            LandXml.Write(f, t, "topografico");
            var r = LandXml.Read(f);
            Check(r.VertexCount == t.VertexCount && r.TriangleCount == t.TriangleCount, "mismo tamaño");
            var rnd = new Random(3);
            for (int i = 0; i < 500; i++)
            {
                double x = t.Bounds.MinX + rnd.NextDouble() * t.Bounds.Width, y = t.Bounds.MinY + rnd.NextDouble() * t.Bounds.Height;
                bool a = t.TryGetZ(x, y, out double z1), b = r.TryGetZ(x, y, out double z2);
                Check(a == b && (!a || Math.Abs(z1 - z2) < 1e-4), "misma cota");
            }
        }

        static void TestProfile()
        {
            var t = SupFile.Read(Ex(@"Ejemplo04\topografico.SUP"));
            var b = t.Bounds;
            var al = new Alignment(new[]
            {
                new XYZ(b.MinX + b.Width * 0.1, b.MinY + b.Height * 0.2, 0),
                new XYZ(b.MinX + b.Width * 0.5, b.MinY + b.Height * 0.6, 0),
                new XYZ(b.MinX + b.Width * 0.9, b.MinY + b.Height * 0.5, 0),
            });
            var prof = al.Sample(t, 10, true);
            Console.WriteLine("       eje {0:F1} m, {1} muestras (con quiebros)", al.Length, prof.Count);
            Check(prof.Count > al.Length / 10, "muestras suficientes");
            for (int i = 1; i < prof.Count; i++) Check(prof[i].Dist > prof[i - 1].Dist, "distancias crecientes");
            // Entre dos quiebros consecutivos la superficie es lineal: el punto medio debe coincidir
            for (int i = 1; i < prof.Count; i++)
            {
                var p = prof[i - 1]; var q = prof[i];
                if (double.IsNaN(p.Z) || double.IsNaN(q.Z)) continue;
                t.TryGetZ((p.X + q.X) / 2, (p.Y + q.Y) / 2, out double zm);
                Check(Math.Abs(zm - (p.Z + q.Z) / 2) < 1e-6, "linealidad entre quiebros");
            }
            var st = al.Stations(20, true, true);
            var secs = st.Select(s => al.Section(s, 15, 15, new ISurface[] { t }, 5, true)).ToList();
            Console.WriteLine("       {0} transversales; primera con {1} muestras", secs.Count, secs[0].Terrains[0].Count);
            Check(secs.All(s => s.Terrains[0].Any(p => Math.Abs(p.Dist) < 1e-6)), "muestra en el eje");
            ProfileExport.WriteLongitudinalCsv(Path.Combine(_out, "perfil.csv"), 0, new[] { "T" }, new[] { prof });
            ProfileExport.WriteSectionsCsv(Path.Combine(_out, "transversales.csv"), 0, new[] { "T" }, secs);
        }

        static void TestAsc()
        {
            var g = GridDem.ReadMde(Ex(@"Ejemplo03\Resultados\topograficoInicial.MDE"));
            string f = Path.Combine(_out, "malla.asc");
            using (var w = new StreamWriter(f))
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                w.WriteLine("ncols {0}\nnrows {1}", g.Cols, g.Rows);
                w.WriteLine("xllcorner " + g.X0.ToString("R", ci));
                w.WriteLine("yllcorner " + (g.Y0 - g.Rows * g.Dy).ToString("R", ci));
                w.WriteLine("cellsize " + g.Dx.ToString("R", ci));
                w.WriteLine("NODATA_value -9999");
                for (int r = 0; r < g.Rows; r++)
                    w.WriteLine(string.Join(" ", Enumerable.Range(0, g.Cols).Select(c => float.IsNaN(g.Get(c, r)) ? "-9999" : g.Get(c, r).ToString("R", ci))));
            }
            var a = GridDem.ReadAsc(f);
            Check(a.Cols == g.Cols && a.Rows == g.Rows && Math.Abs(a.X0 - g.X0) < 1e-6 && Math.Abs(a.Y0 - g.Y0) < 1e-6, "cabecera");
            Check(a.ValidCount == g.ValidCount, "celdas con dato");
            g.TryGetZ(335200, 4084600, out double z1); a.TryGetZ(335200, 4084600, out double z2);
            Check(Math.Abs(z1 - z2) < 1e-4 || (double.IsNaN(z1) && double.IsNaN(z2)), "misma cota");
        }

        static void TestGeoTiff()
        {
            // Par GeoTIFF / ASC con los mismos datos (variables de entorno ITCP_TIF e ITCP_ASC)
            string tif = Environment.GetEnvironmentVariable("ITCP_TIF") ?? Path.Combine(_out, "test.tif");
            string asc = Environment.GetEnvironmentVariable("ITCP_ASC") ?? Path.Combine(_out, "malla.asc");
            if (!File.Exists(tif)) { Console.WriteLine("       (sin GeoTIFF de prueba; se omite)"); return; }
            var sw = Stopwatch.StartNew();
            var g = GeoTiff.ReadDem(tif);
            Console.WriteLine("       GeoTIFF leído en {0} ms", sw.ElapsedMilliseconds);
            Console.WriteLine("       " + g.Describe().Replace("\n", "\n       "));
            if (!File.Exists(asc)) return;
            var a = GridDem.ReadAsc(asc);
            Console.WriteLine("       " + a.Describe().Replace("\n", "\n       "));
            Check(g.Cols == a.Cols && g.Rows == a.Rows, "dimensiones");
            Check(Math.Abs(g.X0 - a.X0) < 1e-6 && Math.Abs(g.Y0 - a.Y0) < 1e-6, "origen");
            Check(g.ValidCount == a.ValidCount, "sin dato");
            var rnd = new Random(4);
            for (int i = 0; i < 300; i++)
            {
                double x = a.Bounds.MinX + rnd.NextDouble() * a.Bounds.Width, y = a.Bounds.MinY + rnd.NextDouble() * a.Bounds.Height;
                bool p = a.TryGetZ(x, y, out double z1), q = g.TryGetZ(x, y, out double z2);
                Check(p == q && (!p || Math.Abs(z1 - z2) < 1e-3), "misma cota");
            }
        }

        static void TestTransform()
        {
            var src = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(100, 0, 0), new XYZ(0, 50, 0), new XYZ(80, 70, 0) };
            double ang = 0.3, s = 2.5, tx = 569000, ty = 4123000;
            var dst = src.Select(p => new XYZ(s * (Math.Cos(ang) * p.X - Math.Sin(ang) * p.Y) + tx, s * (Math.Sin(ang) * p.X + Math.Cos(ang) * p.Y) + ty, 0)).ToList();
            var h = Transform2D.Fit(src, dst, TransformType.Helmert);
            Check(h.Rms < 1e-6 && Math.Abs(h.ScaleX - s) < 1e-9 && Math.Abs(h.RotationDeg - ang * 180 / Math.PI) < 1e-9, "Helmert exacto");
            var aff = Transform2D.Fit(src, dst, TransformType.Afin);
            Check(aff.Rms < 1e-6, "afín exacto");
        }

        /// <summary>Bancos de cantera: plataformas de 20 m llanas y taludes de 10 m al 100 %.</summary>
        static GridDem Terraces()
        {
            int n = 300; double cell = 0.5; // 150 x 150 m
            var data = new float[n * n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    double x = (c + 0.5) * cell;
                    double k = Math.Floor(x / 30), t = x - k * 30; // 20 m llano + 10 m talud
                    double z = 500 + k * 10 + (t > 20 ? (t - 20) : 0);
                    data[r * n + c] = (float)z;
                }
            return new GridDem(n, n, 0, n * cell, cell, cell, data) { Name = "bancos" };
        }

        static void TestFlatSynthetic()
        {
            var g = Terraces();
            var o = new FlatSpotOptions { MaxSlopePercent = 3, Spacing = 25 };
            var spots = SpotPlanner.Find(g, null, o);
            Console.WriteLine("       {0} cotas", spots.Count);
            Check(spots.Count >= 10, "hay cotas");
            foreach (var s in spots)
            {
                double t = s.X - Math.Floor(s.X / 30) * 30;
                Check(t < 20 - 1 && t > 1, "cota en plataforma (x=" + s.X + ")");
                Check(s.Slope <= 3, "pendiente del entorno");
            }
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                    Check(Math.Sqrt(Math.Pow(spots[i].X - spots[j].X, 2) + Math.Pow(spots[i].Y - spots[j].Y, 2)) >= 25 - 1e-9, "separación");
            // Cada plataforma (5 completas) tiene cotas
            var banks = new HashSet<int>(spots.ConvertAll(s => (int)Math.Floor(s.X / 30)));
            Check(banks.Count == 5, "todas las plataformas: " + banks.Count);

            // Zona: sólo dentro del polígono y respetando una cota existente
            var zone = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(60, 0, 0), new XYZ(60, 150, 0), new XYZ(0, 150, 0) };
            var existing = new List<XYZ> { new XYZ(10, 75, 0) };
            var zs = SpotPlanner.Find(g, zone, o, existing);
            Check(zs.Count > 0 && zs.TrueForAll(s => s.X < 60), "dentro de la zona");
            Check(zs.TrueForAll(s => Math.Sqrt(Math.Pow(s.X - 10, 2) + Math.Pow(s.Y - 75, 2)) >= 25), "respeta cotas existentes");
            Console.WriteLine("       zona: {0} cotas", zs.Count);
        }

        /// <summary>
        /// Ladera al 40 % (sube hacia el norte, Y) con una pista de 6 m cortada a media ladera
        /// entre y=100 y y=106, con rampa longitudinal del 6 % en X.
        /// </summary>
        static GridDem Hillside(out double roadY0, out double roadY1)
        {
            roadY0 = 100; roadY1 = 106;
            int n = 400; double cell = 0.5; // 200 x 200 m
            var data = new float[n * n];
            var rnd = new Random(11);
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    double x = (c + 0.5) * cell, y = 200 - (r + 0.5) * cell;
                    double zRoad = 600 + 0.40 * 100 + 0.06 * x;          // rasante de la pista
                    double zHill = 600 + 0.40 * y + 0.06 * x;            // ladera (misma rampa para que encaje)
                    double z = (y >= 100 && y <= 106) ? zRoad : (y > 106 ? zHill - 0.40 * 6 : zHill);
                    data[r * n + c] = (float)(z + (rnd.NextDouble() - 0.5) * 0.06); // rugosidad ±3 cm
                }
            return new GridDem(n, n, 0, n * cell, cell, cell, data) { Name = "ladera" };
        }

        static void TestRoads()
        {
            var g = Hillside(out double y0, out double y1);
            var o = new FlatSpotOptions { MaxSlopePercent = 5, Spacing = 30, IncludeRoads = true, RoadWidth = 4, RoadMaxSlopePercent = 12 };
            var spots = SpotPlanner.Find(g, null, o);
            int onRoad = spots.FindAll(s => s.OnRoad).Count;
            Console.WriteLine("       ladera con pista: {0} cotas ({1} en pista)", spots.Count, onRoad);
            Check(onRoad >= 4, "cotas en la pista");
            foreach (var s in spots) Check(s.Y > y0 - 0.5 && s.Y < y1 + 0.5, "cota fuera de la pista en y=" + s.Y.ToString("F1"));
            // Sin detección de pistas no debe haber ninguna (la ladera no es llana)
            o.IncludeRoads = false;
            Check(SpotPlanner.Find(g, null, o).Count == 0, "sin pistas no hay cotas en ladera");

            // A lo largo de un eje de 150 m cada 25 m: 7 cotas (0, 25, ... 150)
            var axis = new List<XYZ> { new XYZ(10, 103, 0), new XYZ(160, 103, 0) };
            var along = SpotPlanner.AlongLines(g, new[] { axis }, 25, 10);
            Check(along.Count == 7, "cotas a lo largo del eje: " + along.Count);
            g.TryGetZ(35, 103, out double zr);
            Check(Math.Abs(along[1].Z - zr) < 1e-6, "cota de la superficie en el eje");
            var along2 = SpotPlanner.AlongLines(g, new[] { axis }, 25, 10, new List<XYZ> { new XYZ(60, 103, 0) });
            Check(along2.Count == 6, "respeta existentes: " + along2.Count);
        }

        static void TestTrackFollowStraight()
        {
            var g = Hillside(out double y0, out double y1); // pista entre y=100 e y=106
            var ta = new TrackAnalyzer(g, new TrackOptions());
            // Puntos marcados descentrados (a 1 m del borde inferior)
            var path = ta.FollowPath(new XYZ(20, 101, 0), new XYZ(180, 101.5, 0));
            int off = path.Count(p => p.Y < y0 - 0.5 || p.Y > y1 + 0.5);
            Console.WriteLine("       camino: {0} puntos, {1} fuera de la pista", path.Count, off);
            Check(off == 0, "camino sobre la pista");
            var e = ta.Edges(path, true);
            double axisY = e.Axis.Skip(10).Take(e.Axis.Count - 20).Average(p => p.Y);
            double leftY = e.Left.Skip(10).Take(e.Left.Count - 20).Average(p => p.Y);
            double rightY = e.Right.Skip(10).Take(e.Right.Count - 20).Average(p => p.Y);
            Console.WriteLine("       eje y={0:F2} borde izq y={1:F2} der y={2:F2} ancho medio {3:F2} m, detectado {4:P0}", axisY, leftY, rightY, e.MeanWidth, e.Detected);
            Check(Math.Abs(axisY - 103) < 0.6, "eje recentrado");
            Check(Math.Abs(leftY - 106) < 0.6 && Math.Abs(rightY - 100) < 0.6, "bordes a ambos lados");
            Check(e.Detected > 0.9, "bordes encontrados en el terreno");
            Check(e.Left.All(p => !double.IsNaN(p.Z)), "bordes con cota");
        }

        /// <summary>Cono al 40 % con una pista anular de 6 m (r entre 50 y 56) a cota constante.</summary>
        static GridDem Cone()
        {
            int n = 300; double cell = 0.5; // 150 x 150 m, centro en (75,75)... pista r 50..56 cabe parcialmente
            var data = new float[n * n];
            for (int rr = 0; rr < n; rr++)
                for (int c = 0; c < n; c++)
                {
                    double x = (c + 0.5) * cell, y = n * cell - (rr + 0.5) * cell;
                    double r = Math.Sqrt(x * x + y * y); // centro en la esquina (0,0): cuarto de cono
                    double z = r < 50 ? 600 + 0.4 * r : (r <= 56 ? 620 : 620 + 0.4 * (r - 56));
                    data[rr * n + c] = (float)z;
                }
            return new GridDem(n, n, 0, n * cell, cell, cell, data) { Name = "cono" };
        }

        static void TestTrackFollowCurve()
        {
            var g = Cone();
            var ta = new TrackAnalyzer(g, new TrackOptions());
            // De ángulo 10º a 80º sobre r=53: la cuerda atajaría por la ladera (r≈40)
            Func<double, XYZ> P = a => new XYZ(53 * Math.Cos(a * Math.PI / 180), 53 * Math.Sin(a * Math.PI / 180), 0);
            var path = ta.FollowPath(P(10), P(80));
            double rmin = path.Min(p => Math.Sqrt(p.X * p.X + p.Y * p.Y)), rmax = path.Max(p => Math.Sqrt(p.X * p.X + p.Y * p.Y));
            Console.WriteLine("       camino curvo: {0} puntos, radio {1:F1}..{2:F1} m", path.Count, rmin, rmax);
            Check(rmin > 49 && rmax < 57, "el camino sigue la curva");
            var e = ta.Edges(path, true);
            var mid = e.Axis.Skip(5).Take(e.Axis.Count - 10).ToList();
            double rAxis = mid.Average(p => Math.Sqrt(p.X * p.X + p.Y * p.Y));
            Console.WriteLine("       eje r={0:F2}, ancho medio {1:F2} m, detectado {2:P0}", rAxis, e.MeanWidth, e.Detected);
            Check(Math.Abs(rAxis - 53) < 0.8 && Math.Abs(e.MeanWidth - 6) < 1.2, "eje y ancho en la curva");
        }

        static void TestTrackColor()
        {
            // Terreno llano; vial gris de 8 m (y 46..54) sobre suelo pardo
            int n = 200; double cell = 0.5;
            var flat = new float[n * n];
            for (int k = 0; k < flat.Length; k++) flat[k] = 500f;
            var g = new GridDem(n, n, 0, n * cell, cell, cell, flat);
            int W = 1000, H = 1000; double px = 0.1; // imagen de 100 x 100 m a 10 cm
            var bgra = new byte[W * H * 4];
            for (int r = 0; r < H; r++)
                for (int c = 0; c < W; c++)
                {
                    double y = 100 - (r + 0.5) * px;
                    bool road = y >= 46 && y <= 54;
                    int o = (r * W + c) * 4;
                    bgra[o] = (byte)(road ? 100 : 90); bgra[o + 1] = (byte)(road ? 100 : 140); bgra[o + 2] = (byte)(road ? 100 : 180); bgra[o + 3] = 255;
                }
            var img = new RgbRaster(W, H, bgra, new WorldFile { A = px, E = -px, C = px / 2, F = 100 - px / 2 });
            var axis = new List<XYZ> { new XYZ(10, 49, 0), new XYZ(90, 49, 0) }; // descentrado
            var e = new TrackAnalyzer(g, new TrackOptions(), img).Edges(axis, true);
            double leftY = e.Left.Average(p => p.Y), rightY = e.Right.Average(p => p.Y);
            Console.WriteLine("       con ortofoto: izq y={0:F2} der y={1:F2} ancho {2:F2} m", leftY, rightY, e.MeanWidth);
            Check(Math.Abs(leftY - 54) < 0.6 && Math.Abs(rightY - 46) < 0.6, "bordes por color");
            var e2 = new TrackAnalyzer(g, new TrackOptions()).Edges(axis, true);
            Console.WriteLine("       sin ortofoto: ancho {0:F2} m (supuesto), detectado {1:P0}", e2.MeanWidth, e2.Detected);
            Check(e2.Detected < 0.1 && Math.Abs(e2.MeanWidth - 6) < 0.01, "sin imagen: ancho por defecto");
        }

        static void TestTrackDetect()
        {
            var g = Hillside(out double y0, out double y1);
            var tracks = new TrackAnalyzer(g, new TrackOptions()).Detect(null);
            Console.WriteLine("       {0} pistas: {1}", tracks.Count, string.Join("; ", tracks.Select(t => string.Format("{0:F0} m, ancho {1:F1}", RasterOps.Length(t.Axis), t.MeanWidth))));
            Check(tracks.Count >= 1, "pista detectada");
            var best = tracks.OrderByDescending(t => RasterOps.Length(t.Axis)).First();
            Check(RasterOps.Length(best.Axis) > 100, "longitud");
            Check(best.Axis.All(p => p.Y > y0 - 1 && p.Y < y1 + 1), "eje sobre la pista");
            Check(Math.Abs(best.MeanWidth - 6) < 1, "ancho");
        }

        static bool SelfIntersects(IList<XYZ> p)
        {
            for (int i = 0; i < p.Count - 1; i++)
                for (int j = i + 2; j < p.Count - 1; j++)
                {
                    double rx = p[i + 1].X - p[i].X, ry = p[i + 1].Y - p[i].Y, sx = p[j + 1].X - p[j].X, sy = p[j + 1].Y - p[j].Y;
                    double den = rx * sy - ry * sx;
                    if (Math.Abs(den) < 1e-12) continue;
                    double qx = p[j].X - p[i].X, qy = p[j].Y - p[i].Y;
                    double t = (qx * sy - qy * sx) / den, u = (qx * ry - qy * rx) / den;
                    if (t > 1e-6 && t < 1 - 1e-6 && u > 1e-6 && u < 1 - 1e-6) return true;
                }
            return false;
        }

        static GridDem FlatDem(double size)
        {
            int n = (int)(size / 0.5);
            var d = new float[n * n];
            for (int k = 0; k < d.Length; k++) d[k] = 500f;
            return new GridDem(n, n, -size / 2, size / 2, 0.5, 0.5, d);
        }

        static void TestHairpin()
        {
            // Recta, semicircunferencia de radio 5 (giro a la izquierda) y vuelta
            var axis = new List<XYZ>();
            for (double x = 0; x <= 60; x += 1) axis.Add(new XYZ(x, 0, 0));
            for (double a = -90; a <= 90; a += 5) axis.Add(new XYZ(60 + 5 * Math.Cos(a * Math.PI / 180), 5 + 5 * Math.Sin(a * Math.PI / 180), 0));
            for (double x = 60; x >= 0; x -= 1) axis.Add(new XYZ(x, 10, 0));
            var g = FlatDem(200);
            var e = new TrackAnalyzer(g, new TrackOptions { DefaultWidth = 6 }).Edges(axis, false);
            Console.WriteLine("       izq {0} vértices, der {1}; ancho medio {2:F1} m", e.Left.Count, e.Right.Count, e.MeanWidth);
            Check(!SelfIntersects(e.Left) && !SelfIntersects(e.Right), "bordes sin bucles");
            // Sobreancho: en la curva el borde exterior (derecho) se aleja más de 3 m del eje
            double outer = e.Right.Max(p => p.X);
            Check(outer > 65 + 3 - 0.01, "borde exterior en la curva con sobreancho: x=" + outer.ToString("F2"));
            var e2 = new TrackAnalyzer(g, new TrackOptions { DefaultWidth = 6, CurveWidening = false }).Edges(axis, false);
            Check(e.MeanWidth > e2.MeanWidth, "el sobreancho aumenta el ancho medio");
        }

        static void TestRetrace()
        {
            var axis = new List<XYZ>();
            for (double x = 0; x <= 100; x += 1) axis.Add(new XYZ(x, 0, 0));
            for (double x = 99; x >= 40; x -= 1) axis.Add(new XYZ(x, 0.6, 0)); // vuelve por la misma pista
            var parts = PolylineTools.SplitCovered(axis, 3, null, 5, out double removed);
            Console.WriteLine("       {0} trozo(s), {1:F0} m eliminados", parts.Count, removed);
            Check(parts.Count == 1 && Math.Abs(RasterOps.Length(parts[0]) - 100) < 6 && removed > 50, "una sola pista");
            // Dentro de un vial existente
            var poly = new List<XYZ> { new XYZ(20, -4, 0), new XYZ(80, -4, 0), new XYZ(80, 4, 0), new XYZ(20, 4, 0) };
            var straight = axis.Take(101).ToList();
            var p2 = PolylineTools.SplitCovered(straight, 3, new List<IList<XYZ>> { poly }, 5, out double rem2);
            Check(p2.Count == 2, "se omite el tramo ya dibujado: " + p2.Count);
            // Una herradura NO es una vuelta atrás
            var hp = new List<XYZ>();
            for (double x = 0; x <= 60; x += 1) hp.Add(new XYZ(x, 0, 0));
            for (double a = -90; a <= 90; a += 5) hp.Add(new XYZ(60 + 6 * Math.Cos(a * Math.PI / 180), 6 + 6 * Math.Sin(a * Math.PI / 180), 0));
            for (double x = 60; x >= 0; x -= 1) hp.Add(new XYZ(x, 12, 0));
            var p3 = PolylineTools.SplitCovered(hp, 3, null, 5, out double rem3);
            Check(p3.Count == 1 && rem3 < 1, "herradura completa");
        }

        static void TestContourProfiles(string examples)
        {
            // 1) Plano inclinado: curvas cada metro -> perfil prácticamente exacto
            int n = 300;
            var d = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) d[j * n + i] = (float)(500 + 0.1 * (i + 0.5) + 0.05 * (n - j - 0.5));
            var plane = new GridDem(n, n, 0.5, n - 0.5, 1, 1, d);
            var curves = new List<IList<XYZ>>();
            for (double lv = Math.Ceiling(plane.MinZ); lv <= plane.MaxZ; lv += 1) curves.AddRange(plane.Contour(lv).Cast<IList<XYZ>>());
            var cs = new ContourSurface(curves);
            var al = new Alignment(new List<XYZ> { new XYZ(30, 40, 0), new XYZ(260, 230, 0) });
            var pc = al.Sample(cs, 5, true);
            var pt = al.Sample(plane, 5, false);
            double worstPlane = pc.Where(p => !double.IsNaN(p.Z)).Max(p => { plane.TryGetZ(p.X, p.Y, out double z); return Math.Abs(z - p.Z); });
            Console.WriteLine("       plano: {0} curvas, {1} puntos de perfil (con cruces), error máx. {2:F3} m", cs.CurveCount, pc.Count, worstPlane);
            Check(worstPlane < 0.06, "plano reproducido desde las curvas");
            Check(pc.Count > pt.Count + 20, "el perfil incluye los cruces con las curvas");

            // 2) Terreno real de ejemplo: curvas cada metro del TIN y perfil comparado con el del TIN
            var sup = Directory.GetFiles(examples, "*.sup", SearchOption.AllDirectories).Select(f => SurfaceIO.Load(f)).OrderByDescending(s => s.MaxZ - s.MinZ).First();
            var real = new List<IList<XYZ>>();
            for (double lv = Math.Ceiling(sup.MinZ); lv <= sup.MaxZ; lv += 1) real.AddRange(sup.Contour(lv).Cast<IList<XYZ>>());
            var rcs = new ContourSurface(real);
            var b = sup.Bounds;
            var axis = new Alignment(new List<XYZ> { new XYZ(b.MinX + b.Width * 0.2, b.MinY + b.Height * 0.3, 0), new XYZ(b.MinX + b.Width * 0.8, b.MinY + b.Height * 0.7, 0) });
            var prof = axis.Sample(rcs, 2, true);
            var errs = new List<double>();
            int atCurves = 0, exact = 0;
            foreach (var p in prof)
            {
                if (double.IsNaN(p.Z) || !sup.TryGetZ(p.X, p.Y, out double zt)) continue;
                errs.Add(Math.Abs(zt - p.Z));
                // En los cruces la cota es la de la curva (entera)
                if (Math.Abs(p.Z - Math.Round(p.Z)) < 1e-6) { atCurves++; if (Math.Abs(zt - p.Z) < 0.05) exact++; }
            }
            errs.Sort();
            Console.WriteLine("       {0}: {1} curvas; perfil de {2:F0} m con {3} puntos ({4} en cruces); error medio {5:F2} m, p95 {6:F2} m",
                sup.Name, rcs.CurveCount, axis.Length, prof.Count, atCurves, errs.Average(), errs[(int)(errs.Count * 0.95)]);
            Check(errs.Average() < 0.25 && errs[(int)(errs.Count * 0.95)] < 0.6, "perfil desde curvas parecido al del modelo (curvas cada 1 m)");
            Check(atCurves > 10 && exact >= atCurves * 0.9, "en los cruces la cota es la de la curva");
            // Fuera de las curvas no hay dato
            Check(!rcs.TryGetZ(b.MaxX + 1000, b.MaxY + 1000, out _), "sin dato lejos de las curvas");
        }

        static void TestCrossingsAndRoadAxes()
        {
            // 40 curvas horizontales onduladas (y = 10 k + 2 sen x/15) y un recorrido vertical: un cruce por curva
            var curves = new List<IList<XYZ>>();
            for (int k = 0; k < 40; k++)
            {
                var c = new List<XYZ>();
                for (double x = 0; x <= 500; x += 1.3) c.Add(new XYZ(x, 10 * k + 2 * Math.Sin(x / 15), 100 + k));
                curves.Add(c);
            }
            var idx = new CrossingIndex(curves);
            var path = new List<XYZ> { new XYZ(123.4, -5, 0), new XYZ(126, 200, 0), new XYZ(120, 420, 0) };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            List<Crossing> xs = null;
            for (int rep = 0; rep < 200; rep++) xs = idx.Cross(path);
            Console.WriteLine("       {0} cruces; 200 consultas en {1} ms", xs.Count, sw.ElapsedMilliseconds);
            Check(xs.Count == 40 && xs.Select(x => x.Curve).Distinct().Count() == 40, "un cruce por curva");
            Check(xs.Zip(xs.Skip(1), (a, b) => b.AlongPath >= a.AlongPath).All(v => v), "ordenados a lo largo del recorrido");
            var x5 = xs.First(x => x.Curve == 5);
            Check(Math.Abs(x5.AlongCurve - curves[5].Take(96).Zip(curves[5].Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y))).Sum()) < 2, "distancia a lo largo de la curva");

            // Camino en S de 6 m de ancho dibujado como dos bordes sueltos (uno en dos trozos): el eje va por el medio
            var axis = new List<XYZ>();
            for (double t = 0; t <= 300; t += 2) axis.Add(new XYZ(t, 40 * Math.Sin(t / 60), 0));
            List<XYZ> Offset(double d)
            {
                var res = new List<XYZ>();
                for (int i = 0; i < axis.Count; i++)
                {
                    var a = axis[Math.Max(0, i - 1)]; var b = axis[Math.Min(axis.Count - 1, i + 1)];
                    double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy);
                    res.Add(new XYZ(axis[i].X - dy / l * d, axis[i].Y + dx / l * d, 0));
                }
                return res;
            }
            var left = Offset(3); var right = Offset(-3);
            var edges = new List<IList<XYZ>> { left.Take(80).ToList(), left.Skip(79).ToList(), right };
            var axes = RoadAxes.FromEdges(edges);
            double len = axes.Sum(a => RasterOps.Length(a));
            double worst = axes.SelectMany(a => a).Max(p => axis.Zip(axis.Skip(1), (a, b) => RasterOps.SegDist(p, a, b)).Min());
            Console.WriteLine("       ejes: {0} tramos, {1:F0} m de {2:F0} m; desvío máx. {3:F2} m", axes.Count, len, RasterOps.Length(axis), worst);
            Check(len > 0.85 * RasterOps.Length(axis) && len < 1.15 * RasterOps.Length(axis), "un solo eje, sin duplicar desde el otro borde");
            Check(worst < 0.5, "eje en medio de los bordes");
        }

        static void TestPavedAndSnap()
        {
            // Color: asfalto gris oscuro, hormigón gris medio, tierra/polvo de mármol claro, camino ocre
            Check(TrackAnalyzer.IsPaved(70, 0.05) && TrackAnalyzer.IsPaved(120, 0.08), "asfalto y hormigón");
            Check(!TrackAnalyzer.IsPaved(200, 0.05) && !TrackAnalyzer.IsPaved(110, 0.35), "tierra clara y ocre");
            // Plataforma de 6 m sobre una ortofoto: gris oscuro en la franja y = 47..53, ocre fuera
            RgbRaster Img(byte r, byte g, byte b)
            {
                int w = 400;
                var px = new byte[w * w * 4];
                for (int j = 0; j < w; j++)
                    for (int i = 0; i < w; i++)
                    {
                        double y = 100 - (j + 0.5) * 0.25;
                        int o = (j * w + i) * 4;
                        bool road = y > 47 && y < 53;
                        px[o] = road ? b : (byte)60; px[o + 1] = road ? g : (byte)110; px[o + 2] = road ? r : (byte)150; px[o + 3] = 255;
                    }
                return new RgbRaster(w, w, px, new WorldFile { A = 0.25, E = -0.25, C = 0.125, F = 99.875 });
            }
            var flat = new float[200 * 200];
            for (int k = 0; k < flat.Length; k++) flat[k] = 100f;
            var dem = new GridDem(200, 200, 0.25, 99.75, 0.5, 0.5, flat);
            var axis = new List<XYZ>();
            for (double x = 10; x <= 90; x += 1) axis.Add(new XYZ(x, 50, 0));
            var asphalt = new TrackAnalyzer(dem, new TrackOptions { DefaultWidth = 6 }, Img(75, 75, 78));
            var ea = asphalt.Edges(axis, false);
            asphalt.ClassifySurface(ea);
            var dirt = new TrackAnalyzer(dem, new TrackOptions { DefaultWidth = 6 }, Img(215, 205, 190));
            var ed = dirt.Edges(axis, false);
            dirt.ClassifySurface(ed);
            Console.WriteLine("       asfalto: brillo {0:F0} sat {1:F2} -> {2}; tierra: brillo {3:F0} sat {4:F2} -> {5}", ea.Brightness, ea.Saturation, ea.Paved, ed.Brightness, ed.Saturation, ed.Paved);
            Check(ea.Paved == true && ed.Paved == false, "clasificación del firme");
            // Unión: un borde que acaba a 2 m de otro se lleva hasta él; a 5 m no
            var other = new List<IList<XYZ>> { new List<XYZ> { new XYZ(0, 0, 0), new XYZ(0, 100, 0) } };
            var l1 = new List<XYZ> { new XYZ(2, 50, 0), new XYZ(40, 50, 0) };
            var l2 = new List<XYZ> { new XYZ(5, 60, 0), new XYZ(40, 60, 0) };
            int n1 = PolylineTools.SnapEnds(l1, other, 3), n2 = PolylineTools.SnapEnds(l2, other, 3);
            Check(n1 == 1 && Math.Abs(l1[0].X) < 1e-9 && Math.Abs(l1[0].Y - 50) < 1e-9 && n2 == 0, "unión de extremos");
        }

        static void TestVegetation()
        {
            // Terreno inclinado 100 x 100 m con 5 árboles (copas de 3 m de radio y 6 m de alto),
            // un prado verde de 20 x 20 m sin altura y un muro gris de 3 m (no es vegetación)
            var trees = new[] { new XYZ(20, 20, 0), new XYZ(30, 70, 0), new XYZ(70, 30, 0), new XYZ(75, 75, 0), new XYZ(50, 50, 0) };
            int n = 200; double res = 0.5;
            var d = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = (i + 0.5) * res, y = 100 - (j + 0.5) * res, z = 300 + 0.05 * x;
                    foreach (var t in trees)
                    {
                        double r = Math.Sqrt((x - t.X) * (x - t.X) + (y - t.Y) * (y - t.Y));
                        if (r < 3) z += 6 * Math.Cos(r / 3 * Math.PI / 2);
                    }
                    if (x > 40 && x < 44 && y > 5 && y < 15) z += 3; // muro
                    d[j * n + i] = (float)z;
                }
            var dsm = new GridDem(n, n, 0.25, 99.75, res, res, d);
            // Ortofoto 0,25 m: marrón; verde en copas y prado
            int w = 400;
            var px = new byte[w * w * 4];
            for (int j = 0; j < w; j++)
                for (int i = 0; i < w; i++)
                {
                    double x = (i + 0.5) * 0.25, y = 100 - (j + 0.5) * 0.25;
                    bool green = trees.Any(t => (x - t.X) * (x - t.X) + (y - t.Y) * (y - t.Y) < 9) || (x > 10 && x < 30 && y > 40 && y < 60);
                    bool grey = x > 40 && x < 44 && y > 5 && y < 15;
                    int o = (j * w + i) * 4;
                    if (green) { px[o] = 40; px[o + 1] = 120; px[o + 2] = 50; }
                    else if (grey) { px[o] = 128; px[o + 1] = 128; px[o + 2] = 128; }
                    else { px[o] = 70; px[o + 1] = 120; px[o + 2] = 160; }
                    px[o + 3] = 255;
                }
            var ortho = new RgbRaster(w, w, px, new WorldFile { A = 0.25, E = -0.25, C = 0.125, F = 99.875 });
            var area = new Bounds2 { MinX = 0, MinY = 0, MaxX = 100, MaxY = 100 };
            var r2 = Vegetation.Detect(dsm, ortho, area, null, new VegetationParams());
            Console.WriteLine("       umbral verde {0:F3}; {1} árboles: {2}; {3} zonas verdes ({4})", r2.GreenThreshold, r2.Trees.Count,
                string.Join(" ", r2.Trees.Select(t => string.Format("({0:F0},{1:F0}) h{2:F1} r{3:F1}", t.X, t.Y, t.Height, t.Radius))),
                r2.Zones.Count, string.Join(", ", r2.Zones.Select(z => string.Format("{0} vért.", z.Count))));
            Check(r2.Trees.Count == trees.Length, "un árbol por copa");
            Check(trees.All(t => r2.Trees.Any(q => Math.Abs(q.X - t.X) < 1 && Math.Abs(q.Y - t.Y) < 1)), "en su sitio");
            Check(r2.Trees.All(t => t.Height > 4.5 && t.Radius > 1 && t.Radius < 3), "altura y copa razonables");
            // Zona verde del prado (400 m²); las copas sueltas (28 m²) no llegan a 100 m²
            Check(r2.Zones.Count == 1, "una zona verde (el prado)");
            var zb = Bounds2.Of(r2.Zones[0]);
            Check(Math.Abs(zb.MinX - 10) < 1.5 && Math.Abs(zb.MaxX - 30) < 1.5 && Math.Abs(zb.MinY - 40) < 1.5 && Math.Abs(zb.MaxY - 60) < 1.5, "contorno del prado");
        }

        static void TestOpenData()
        {
            // Núcleo urbano; cantera con caminos
            var town = new Bounds2 { MinX = 561600, MinY = 4132100, MaxX = 561900, MaxY = 4132400 };
            var b = OpenData.Buildings(town, 25830);
            var p = OpenData.Parcels(new Bounds2 { MinX = 561600, MinY = 4132100, MaxX = 561800, MaxY = 4132300 }, 25830);
            var quarry = new Bounds2 { MinX = 569000, MinY = 4123200, MaxX = 569900, MaxY = 4124100 };
            var r = OpenData.Roads(quarry, 25830);
            var first = b.FirstOrDefault();
            Console.WriteLine("       edificios {0}, parcelas {1}, ejes IGN {2}", b.Count, p.Count, r.Count);
            if (first != null)
                Console.WriteLine("       ejemplo {0}: {1} anillos, ({2:F1}, {3:F1}); {4}", first.Id, first.Parts.Count, first.Parts[0][0].X, first.Parts[0][0].Y,
                    string.Join(", ", first.Attributes.Take(6).Select(kv => kv.Key + "=" + kv.Value)));
            Check(b.Count > 20 && p.Count > 5 && r.Count > 5, "datos descargados");
            Check(b.All(f => f.Parts[0].All(q => q.X > 500000 && q.X < 700000 && q.Y > 4e6 && q.Y < 4.3e6)), "coordenadas UTM este-norte");
            Check(r.All(f => !f.Closed && f.Parts.All(l => l.Count >= 2)), "ejes como líneas");
        }

        static void TestFlowLines()
        {
            int n = 400;
            GridDem Dem(Func<double, double, double> f)
            {
                var d = new float[n * n];
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++) d[j * n + i] = (float)f(-200 + i, 200 - j);
                return new GridDem(n, n, -200, 200, 1, 1, d);
            }
            void CheckLines(string name, GridDem g, List<List<XYZ>> lines, double sep)
            {
                double worstDot = 1, minGap = double.MaxValue; int down = 0;
                for (int a = 0; a < lines.Count; a++)
                {
                    var l = lines[a];
                    for (int k = 1; k < l.Count; k++)
                    {
                        if (l[k].Z < l[k - 1].Z - 1e-6) down++;
                        FlowLines.Gradient(g, l[k - 1].X, l[k - 1].Y, 3, out double gx, out double gy, out _);
                        double dx = l[k].X - l[k - 1].X, dy = l[k].Y - l[k - 1].Y;
                        double dot = (dx * gx + dy * gy) / Math.Sqrt((dx * dx + dy * dy) * (gx * gx + gy * gy));
                        worstDot = Math.Min(worstDot, dot);
                    }
                    for (int b = a + 1; b < lines.Count; b++)
                        foreach (var p in l.Where((_, i) => i % 3 == 0))
                            foreach (var q in lines[b].Where((_, i) => i % 3 == 0))
                                minGap = Math.Min(minGap, Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y)));
                }
                Console.WriteLine("       {0}: {1} líneas, dirección mín. {2:F3}, separación mín. {3:F1} m, tramos bajando {4}", name, lines.Count, worstDot, minGap, down);
                Check(lines.Count >= 3 && worstDot > 0.98 && down == 0, name + ": siguen la máxima pendiente, del pie a la coronación");
                Check(minGap >= 0.33 * sep, name + ": separadas (las de relleno pueden acercarse hasta 0,35 de la separación)");
            }
            double sep = 40;
            var plane = Dem((x, y) => 500 + 0.1 * x + 0.03 * y);
            var area = new Bounds2 { MinX = -180, MinY = -180, MaxX = 180, MaxY = 180 };
            CheckLines("plano", plane, FlowLines.Trace(plane, area, new FlowLines.Options { Spacing = sep }), sep);
            var hill = Dem((x, y) => 600 - 0.3 * Math.Sqrt(x * x + y * y));
            var hl = FlowLines.Trace(hill, area, new FlowLines.Options { Spacing = sep });
            CheckLines("cerro", hill, hl, sep);
            // Radiales: la prolongación de cada línea pasa cerca de la cima
            double worst = hl.Max(l => { var a = l[0]; var b = l[l.Count - 1]; double dx = b.X - a.X, dy = b.Y - a.Y; return Math.Abs(dx * (-a.Y) - dy * (-a.X)) / Math.Sqrt(dx * dx + dy * dy); });
            Check(worst < 5, "cerro: líneas radiales (desvío " + worst.ToString("F1") + " m)");
        }

        static void TestTangentArcs()
        {
            // Recta, curva de radio 30 m, contracurva de 15 m y otra recta, con ruido de 3 cm
            var pts = new List<XYZ>();
            for (double x = 0; x < 40; x += 1) pts.Add(new XYZ(x, 0, 0));
            for (double a = -90; a < 0; a += 2) pts.Add(new XYZ(40 + 30 * Math.Cos(a * Math.PI / 180), 30 + 30 * Math.Sin(a * Math.PI / 180), 0));
            for (double a = 180; a > 90; a -= 3) pts.Add(new XYZ(85 + 15 * Math.Cos(a * Math.PI / 180), 30 + 15 * Math.Sin(a * Math.PI / 180), 0));
            for (double x = 85; x < 120; x += 1) pts.Add(new XYZ(x, 45, 0));
            var rnd = new Random(5);
            pts = pts.Select(p => new XYZ(p.X + (rnd.NextDouble() - 0.5) * 0.06, p.Y + (rnd.NextDouble() - 0.5) * 0.06, 0)).ToList();
            double tol = 0.15;
            var segs = PolylineTools.FitTangentArcs(pts, tol);
            Check(segs.All(s => s.Bulge != 0), "ningún tramo recto");
            // Tangencia: dirección de salida de un arco = dirección de entrada del siguiente
            double worstJoin = 0;
            for (int k = 1; k < segs.Count; k++)
            {
                var a = PolylineTools.Sample(segs[k - 1], 0.05); var b = PolylineTools.Sample(segs[k], 0.05);
                double a1 = Math.Atan2(a[a.Count - 1].Y - a[a.Count - 2].Y, a[a.Count - 1].X - a[a.Count - 2].X);
                double a2 = Math.Atan2(b[1].Y - b[0].Y, b[1].X - b[0].X);
                double d = Math.Abs(Math.IEEERemainder(a2 - a1, 2 * Math.PI)) * 180 / Math.PI;
                worstJoin = Math.Max(worstJoin, d);
                if (d > 1) Console.WriteLine("       union {0}: {1:F2}° ({2:F2},{3:F2}) bulges {4:G3} {5:G3} cuerdas {6:F2} {7:F2}", k, d, segs[k].Start.X, segs[k].Start.Y, segs[k - 1].Bulge, segs[k].Bulge,
                    Math.Sqrt(Math.Pow(segs[k - 1].End.X - segs[k - 1].Start.X, 2) + Math.Pow(segs[k - 1].End.Y - segs[k - 1].Start.Y, 2)), Math.Sqrt(Math.Pow(segs[k].End.X - segs[k].Start.X, 2) + Math.Pow(segs[k].End.Y - segs[k].Start.Y, 2)));
            }
            // Desvío de los datos respecto a los arcos
            var poly = segs.SelectMany(s => PolylineTools.Sample(s, 0.1)).ToList();
            double worst = pts.Max(p => Enumerable.Range(1, poly.Count - 1).Min(m => RasterOps.SegDist(p, poly[m - 1], poly[m])));
            Console.WriteLine("       {0} puntos -> {1} arcos; peor unión {2:F2}°, desvío máximo {3:F3} m", pts.Count, segs.Count, worstJoin, worst);
            Check(worstJoin < 1.5, "uniones tangentes");
            Check(worst <= tol + 0.02, "dentro de la tolerancia");
            Check(segs.Count < pts.Count / 4, "pocos arcos");
        }

        static void TestSpotLayout()
        {
            // Rectángulos girados: en cruz se tocan, separados no
            var a = new OBox(0, 0, 2, 0.5, 0);
            Check(a.Intersects(new OBox(0, 0, 2, 0.5, Math.PI / 2)), "cruz");
            Check(!a.Intersects(new OBox(3, 3, 2, 0.5, Math.PI / 4)), "girado separado");
            Check(a.Intersects(new OBox(2.5, 0, 1, 0.5, 0.3)), "solape lateral");

            // Plano inclinado: en x=0 la cota es 928.00 exacta
            int n = 200;
            var d = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) d[j * n + i] = (float)(928 + 0.013 * (i * 0.5 - 50) + 0.007 * (50 - j * 0.5));
            var g = new GridDem(n, n, -50, 50, 0.5, 0.5, d);
            g.TryGetZ(0, 0, out double z0);
            var lay = new SpotLayout { Decimals = 2 };
            Check(lay.IsExact(z0), "la cota de partida es exacta: " + z0.ToString("F3"));
            double x = 0, y = 0;
            Check(lay.TryPlace(g, ref x, ref y, out double z), "colocada");
            Console.WriteLine("       movida {0:F2} m: {1:F2}", Math.Sqrt(x * x + y * y), z);
            Check(!lay.IsExact(z) && Math.Sqrt(x * x + y * y) <= lay.SearchRadius + 1e-9, "no exacta y dentro del radio");

            // Una etiqueta encima del texto de la cota: se mueve o se omite, pero nunca la pisa
            var lay2 = new SpotLayout { Decimals = 2, AvoidExact = false };
            var label = new OBox(10 + 2.5, 0.9, 2.5, 0.8, 0);
            lay2.Obstacles.Add(label);
            double x2 = 10, y2 = 0;
            bool ok = lay2.TryPlace(g, ref x2, ref y2, out double z2);
            Check(!ok || lay2.Footprint(x2, y2, z2).All(b => !b.Intersects(label)), "sin solape con la etiqueta");
            Console.WriteLine("       con etiqueta encima: {0} ({1:F2}, {2:F2})", ok ? "movida" : "omitida", x2, y2);
            // Las cotas colocadas se respetan entre sí
            double x3 = x2, y3 = y2;
            bool ok3 = lay2.TryPlace(g, ref x3, ref y3, out double z3);
            Check(!ok3 || Math.Abs(x3 - x2) + Math.Abs(y3 - y2) > 0.1, "la segunda cota no cae encima de la primera");

            // Terreno plano a cota exacta: no hay alternativa y se deja
            var flat = new float[n * n];
            for (int k = 0; k < flat.Length; k++) flat[k] = 500f;
            var gf = new GridDem(n, n, -50, 50, 0.5, 0.5, flat);
            var lay3 = new SpotLayout { Decimals = 2 };
            double x4 = 0, y4 = 0;
            Check(lay3.TryPlace(gf, ref x4, ref y4, out _) && lay3.ExactKept == 1, "plataforma exacta se mantiene");
        }

        static void TestArcFit()
        {
            var pts = new List<XYZ>();
            for (double x = 0; x < 30; x += 1) pts.Add(new XYZ(x, 0, 0));
            for (double a = -90; a <= 0; a += 3) pts.Add(new XYZ(30 + 20 * Math.Cos(a * Math.PI / 180), 20 + 20 * Math.Sin(a * Math.PI / 180), 0));
            var rnd = new Random(3);
            pts = pts.Select(p => new XYZ(p.X + (rnd.NextDouble() - 0.5) * 0.04, p.Y + (rnd.NextDouble() - 0.5) * 0.04, 0)).ToList();
            var segs = PolylineTools.FitArcs(pts, 0.15);
            int arcs = segs.Count(s => s.Bulge != 0);
            Console.WriteLine("       {0} puntos -> {1} tramos ({2} arcos)", pts.Count, segs.Count, arcs);
            Check(segs.Count <= 4 && arcs >= 1, "pocos tramos con arco");
            var arc = segs.First(s => s.Bulge != 0);
            Check(Math.Sign(arc.Bulge) > 0, "arco antihorario");
        }

        static void TestFlatExamples()
        {
            var t = SupFile.Read(Ex(@"Ejemplo04\topografico.SUP"));
            var sw = Stopwatch.StartNew();
            var st = SpotPlanner.Find(t, null, new FlatSpotOptions { MaxSlopePercent = 8, Spacing = 30 });
            Console.WriteLine("       SUP: {0} cotas en {1} ms; pendientes {2:F1}..{3:F1} %", st.Count, sw.ElapsedMilliseconds,
                st.Count > 0 ? st.Min(s => s.Slope) : 0, st.Count > 0 ? st.Max(s => s.Slope) : 0);
            var g = GridDem.ReadMde(Ex(@"Ejemplo03\Resultados\topograficoFinal.MDE"));
            sw.Restart();
            var sg = SpotPlanner.Find(g, null, new FlatSpotOptions { MaxSlopePercent = 8, Spacing = 30 });
            Console.WriteLine("       MDE: {0} cotas en {1} ms", sg.Count, sw.ElapsedMilliseconds);
            // Comprobación independiente de la pendiente en cada cota (diferencias a 1 m)
            foreach (var s in st)
            {
                t.TryGetZ(s.X + 1, s.Y, out double zx1); t.TryGetZ(s.X - 1, s.Y, out double zx0);
                t.TryGetZ(s.X, s.Y + 1, out double zy1); t.TryGetZ(s.X, s.Y - 1, out double zy0);
                double sl = 100 * Math.Sqrt(Math.Pow((zx1 - zx0) / 2, 2) + Math.Pow((zy1 - zy0) / 2, 2));
                Check(sl <= 8 + 2, "pendiente real en la cota " + sl.ToString("F1"));
            }
        }

        static void TestWorld()
        {
            var w = new WorldFile { A = 0.5, B = 0, C = 1000.25, D = 0, E = -0.5, F = 2000.75 };
            w.ToImageFrame(200, 100, out var o, out var u, out var v);
            Check(Math.Abs(o.X - 1000) < 1e-9 && Math.Abs(o.Y - 1951) < 1e-9, "origen inferior izquierdo " + o);
            Check(Math.Abs(u.X - 100) < 1e-9 && Math.Abs(v.Y - 50) < 1e-9, "u/v");
            var w2 = WorldFile.FromImageFrame(200, 100, o, u, v);
            Check(Math.Abs(w2.C - w.C) < 1e-9 && Math.Abs(w2.F - w.F) < 1e-9 && Math.Abs(w2.E - w.E) < 1e-12, "ida y vuelta");
            var jgw = Ex(@"Ejemplo14");
            foreach (var f in Directory.GetFiles(_ex, "*.jgw", SearchOption.AllDirectories))
            {
                var r = WorldFile.Read(f);
                Console.WriteLine("       {0}: pix={1} C={2} F={3}", Path.GetFileName(f), r.A, r.C, r.F);
            }
        }
    }
}
