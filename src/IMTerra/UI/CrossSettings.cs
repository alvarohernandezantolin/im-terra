using System;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de los transversales como fichero (spec 034a). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa
    // (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Transversales (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ExtremosTransversal
    {
        [Description("El corte llega hasta donde hay superficie")] Cortar,
        [Description("Repite la cota del último vértice hasta la longitud pedida")] Repetir,
        [Description("Extrapola con la pendiente de los dos últimos vértices hasta la longitud pedida")] Interpolar
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OperacionTra
    {
        [Description("Cambiar el PK inicial: suma la diferencia a todos los PK")] DesplazarPk,
        [Description("Sumar un desplazamiento a todas las distancias al eje")] DesplazarEje,
        [Description("Sumar un desplazamiento a todas las cotas")] DesplazarCotas,
        [Description("Prolongar los cortes hasta una distancia al eje")] Prolongar,
        [Description("Invertir el sentido de avance y/o el de las distancias")] Invertir,
        [Description("Quitar los vértices a menos de una franja del anterior (filtro de el programa de referencia)")] FiltrarDistancia,
        [Description("Simplificar cada perfil con una franja vertical (Douglas-Peucker)")] FiltrarRegresion,
        [Description("Quedarse solo con los PK indicados o a un intervalo")] FiltrarPk
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum LadoTra { [Description("Ambos lados")] Ambos, [Description("Solo la izquierda")] Izquierda, [Description("Solo la derecha")] Derecha }

    /// <summary>Datos comunes de la obtención de transversales: eje, rango, longitud, extremos y muestreo.</summary>
    public class CrossBaseOptions
    {
        [Category("1. Eje"), DisplayName("Fichero de eje (.EJE)"), Description("Eje de el programa de referencia. Vacío: se designa una polilínea de eje de IM-Terra en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("2. Rango y longitud"), DisplayName("PK inicial"), Description("Primer PK de los cortes (m). Es también el origen de la malla de intervalos.")]
        public double PkStart { get; set; } = 0;

        [Category("2. Rango y longitud"), DisplayName("PK final (0 = hasta el final)"), Description("Último PK (m); con 0 se llega hasta el final del eje.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. Rango y longitud"), DisplayName("Longitud a la izquierda (m)"), Description("Anchura del corte a la izquierda del eje.")]
        [Limits(0, 100000)]
        public double Left { get; set; } = 30;

        [Category("2. Rango y longitud"), DisplayName("Longitud a la derecha (m)"), Description("Anchura del corte a la derecha del eje.")]
        [Limits(0, 100000)]
        public double Right { get; set; } = 30;

        [Category("2. Rango y longitud"), DisplayName("Extremos"), Description("Qué hacer donde el corte sale de la superficie antes de alcanzar la longitud: cortar, repetir la cota o extrapolarla. Repetir e Interpolar añaden un vértice a la distancia pedida con el código «Interpolado».")]
        public ExtremosTransversal Ends { get; set; } = ExtremosTransversal.Cortar;

        [Category("3. Muestreo"), DisplayName("Intervalo (m)"), Description("Un corte cada tantos metros en recta, a partir del PK inicial; 0 = sin intervalo.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 2;

        [Category("3. Muestreo"), DisplayName("Intervalo en curvas (m)"), Description("Intervalo dentro de curvas y clotoides; 0 = el mismo que en recta.")]
        [Limits(0, 100000)]
        public double CurveInterval { get; set; } = 2;

        [Category("3. Muestreo"), DisplayName("Puntos singulares"), Description("Añade un corte en el límite de cada elemento del eje.")]
        public bool Singular { get; set; } = true;

        [Category("4. Resultado"), DisplayName("Escribir .tgn"), Description("Escribe junto a cada .TRA el fichero auxiliar .tgn con los parámetros de la generación (como el programa de referencia).")]
        public bool WriteTgn { get; set; } = true;

        [Category("4. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el fichero existe, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Obtener los transversales de un eje y una superficie a un .TRA (ITTRAOBTENER).</summary>
    public class CrossObtainOptions : CrossBaseOptions
    {
        [Category("1. Eje"), DisplayName("Superficie (.SUP/.MDE)"), Description("Superficie que se corta. Vacío: la superficie actual del dibujo.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SurfaceFile { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Fichero .TRA"), Description("Fichero de salida. Vacío: junto al eje, con su nombre.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Obtener los transversales de varias superficies (ITTRAVARIASSUP).</summary>
    public class CrossMultiSurfaceOptions : CrossBaseOptions
    {
        [Category("1. Eje"), DisplayName("Superficies (.SUP/.MDE)"), Description("Rutas de las superficies separadas por «;». Se escribe un .TRA por superficie con el nombre «<superficie>_<eje>.TRA» junto al eje.")]
        public string SurfaceFiles { get; set; } = "";

        [Category("1. Eje"), DisplayName("Incluir la superficie actual"), Description("Añade la superficie actual del dibujo a la lista.")]
        public bool IncludeCurrent { get; set; } = false;
    }

    /// <summary>Obtener los transversales de varios ejes (ITTRAVARIOSEJES).</summary>
    public class CrossMultiAxesOptions : CrossBaseOptions
    {
        [Category("1. Eje"), DisplayName("Ejes (.EJE)"), Description("Rutas de los ejes separadas por «;» (sustituye al fichero de eje de arriba).")]
        public string AxisFiles { get; set; } = "";

        [Category("1. Eje"), DisplayName("Superficie (.SUP/.MDE)"), Description("Superficie que se corta; vacío: la superficie actual del dibujo.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SurfaceFile { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Nombre base"), Description("Nombre de los ficheros: «<nombre base>_<eje>.TRA».")]
        public string BaseName { get; set; } = "Transversales";

        [Category("4. Resultado"), DisplayName("Carpeta de salida"), Description("Vacío: la carpeta del primer eje.")]
        public string OutputFolder { get; set; } = "";
    }

    /// <summary>Listar un .TRA (ITTRALISTAR).</summary>
    public class CrossListOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .TRA o .TRE"), Description("Transversales que se listan; con un .TRE (esviados) se listan el P.K. y el esviaje de cada corte.")]
        [Editor(typeof(TraTreOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";

        [Category("2. Qué listar"), DisplayName("PK (negativo = todos los perfiles)"), Description("Con un PK se listan los vértices de ese corte; con un valor negativo, un perfil por fila (P.K., cota de eje, vértices).")]
        public double Pk { get; set; } = -1;

        [Category("3. Resultado"), DisplayName("Fichero de salida"), Description("Si se indica, escribe el listado: CSV (separado por «;») si termina en .csv, texto si no.")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("3. Resultado"), DisplayName("Abrir en el editor"), Description("Al terminar el listado de un .TRA, abre el fichero en el editor de transversales (ITTRAREVISAR). No hace nada con un .TRE.")]
        public bool OpenInEditor { get; set; } = false;
    }

    /// <summary>Editar un .TRA (ITTRAEDITAR).</summary>
    public class CrossEditOptions
    {
        [Category("1. Ficheros"), DisplayName("Fichero .TRA de origen"), Description("Transversales que se editan.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de destino"), Description("Vacío: se modifica el de origen y se deja una copia .BAK.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";

        [Category("2. Operación"), DisplayName("Operación"), Description("Qué se hace con el fichero.")]
        public OperacionTra Operation { get; set; } = OperacionTra.DesplazarPk;

        [Category("2. Operación"), DisplayName("Valor"), Description("Nuevo PK inicial, desplazamiento, distancia a la que prolongar o franja (m), según la operación.")]
        public double Value { get; set; } = 0;

        [Category("3. Prolongar"), DisplayName("Lado"), Description("Lado que se prolonga.")]
        public LadoTra Side { get; set; } = LadoTra.Ambos;

        [Category("3. Prolongar"), DisplayName("Por la pendiente"), Description("Marcado: la cota se extrapola con los dos vértices del extremo (código «Pendiente»); desmarcado: se repite la del extremo (código «Horizontal»).")]
        public bool Slope { get; set; } = true;

        [Category("3. Prolongar"), DisplayName("PK inicial"), Description("Primer PK que se prolonga.")]
        public double PkStart { get; set; } = 0;

        [Category("3. Prolongar"), DisplayName("PK final (0 = hasta el final)"), Description("Último PK que se prolonga.")]
        public double PkEnd { get; set; } = 0;

        [Category("4. Invertir"), DisplayName("Invertir el sentido de avance"), Description("El último perfil pasa a ser el primero y los PK se reasignan.")]
        public bool InvertAdvance { get; set; } = true;

        [Category("4. Invertir"), DisplayName("Invertir el sentido de las distancias"), Description("Cambia el signo de las distancias: lo de la izquierda pasa a la derecha.")]
        public bool InvertDistances { get; set; } = true;

        [Category("5. Filtrar por PK"), DisplayName("PK a conservar"), Description("PK separados por «;», o vacío para usar el intervalo.")]
        public string PkList { get; set; } = "";

        [Category("5. Filtrar por PK"), DisplayName("Intervalo (m)"), Description("Con la lista vacía: se conservan los perfiles en PK inicial + n × intervalo.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 0;
    }

    /// <summary>Unir dos .TRA (ITTRAUNIR): completa el primero con el segundo.</summary>
    public class CrossJoinOptions
    {
        [Category("1. Ficheros"), DisplayName("Primer .TRA"), Description("Transversales base.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string FirstFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Segundo .TRA"), Description("Transversales con los que se completa el primero (por ejemplo la solera).")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SecondFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de salida"), Description("Vacío: se modifica el primero y se deja una copia .BAK.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";

        [Category("2. Unión"), DisplayName("Taludes verticales"), Description("Añade, a la distancia de cada extremo del segundo, un vértice del primero con la cota del primero, de modo que el empalme sea un talud vertical.")]
        public bool VerticalSlopes { get; set; } = false;
    }

    /// <summary>Concatenar los .TRA de una carpeta (ITTRACONCATENAR).</summary>
    public class CrossConcatOptions
    {
        [Category("1. Ficheros"), DisplayName("Ficheros .TRA"), Description("Rutas separadas por «;». Vacío: todos los .TRA de la carpeta indicada.")]
        public string Files { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Carpeta"), Description("Carpeta de la que se toman los .TRA si no se indican ficheros.")]
        public string Folder { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de salida"), Description("Resultado: perfiles ordenados por PK; en un PK común se mezclan los vértices.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";
    }

    /// <summary>Recortar un .TRA con polilíneas en planta (ITTRARECORTAR).</summary>
    public class CrossTrimOptions
    {
        [Category("1. Ficheros"), DisplayName("Fichero .TRA de origen"), Description("Transversales que se recortan.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero de eje (.EJE)"), Description("Eje con el que se obtuvieron. Vacío: se designa una polilínea de eje de IM-Terra.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de destino"), Description("Vacío: se modifica el de origen y se deja una copia .BAK.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";
    }

    /// <summary>Comparar dos .TRA (ITTRACOMPARAR).</summary>
    public class CrossCompareOptions
    {
        [Category("1. Ficheros"), DisplayName("Primer .TRA"), Description("Cota Tra.1.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string FirstFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Segundo .TRA"), Description("Cota Tra.2.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SecondFile { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Fichero de salida"), Description("Si se indica, escribe el listado: CSV (separado por «;») si termina en .csv, texto si no.")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Ajustar las cotas de un .TRA a un longitudinal (ITTRACOTASLON).</summary>
    public class CrossLonOptions
    {
        [Category("1. Ficheros"), DisplayName("Fichero .TRA de origen"), Description("Transversales que se ajustan.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Longitudinal (.LON)"), Description("Perfil longitudinal cuyas cotas se toman.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string LonFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de destino"), Description("Vacío: se modifica el de origen y se deja una copia .BAK.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";

        [Category("2. Ajuste"), DisplayName("Mover toda la sección"), Description("Marcado: todos los vértices se desplazan lo que sube el eje (a la posición del eje). Desmarcado: solo cambia la cota del vértice del eje.")]
        public bool MoveWholeSection { get; set; } = true;
    }

    /// <summary>Insertar polilíneas 3D en un .TRA (ITTRAINSERTARPOL).</summary>
    public class CrossInsertOptions
    {
        [Category("1. Ficheros"), DisplayName("Fichero .TRA de origen"), Description("Transversales en los que se insertan vértices.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero de eje (.EJE)"), Description("Eje con el que se obtuvieron. Vacío: se designa una polilínea de eje de IM-Terra.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de destino"), Description("Vacío: se modifica el de origen y se deja una copia .BAK.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";
    }

    /// <summary>Opciones de los comandos de transversales (sección opcional «Transversales» de config.xml).</summary>
    public class CrossSettings
    {
        public CrossObtainOptions Obtain { get; set; } = new CrossObtainOptions();
        public CrossSkewOptions Skew { get; set; } = new CrossSkewOptions();
        public CrossReviewOptions Review { get; set; } = new CrossReviewOptions();
        public CrossMultiSurfaceOptions MultiSurface { get; set; } = new CrossMultiSurfaceOptions();
        public CrossMultiAxesOptions MultiAxes { get; set; } = new CrossMultiAxesOptions();
        public CrossListOptions List { get; set; } = new CrossListOptions();
        public CrossEditOptions Edit { get; set; } = new CrossEditOptions();
        public CrossJoinOptions Join { get; set; } = new CrossJoinOptions();
        public CrossConcatOptions Concat { get; set; } = new CrossConcatOptions();
        public CrossTrimOptions Trim { get; set; } = new CrossTrimOptions();
        public CrossCompareOptions Compare { get; set; } = new CrossCompareOptions();
        public CrossLonOptions Lon { get; set; } = new CrossLonOptions();
        public CrossInsertOptions Insert { get; set; } = new CrossInsertOptions();
        // Dibujo de transversales (spec 034b)
        public CrossDrawCadOptions Draw { get; set; } = new CrossDrawCadOptions();
        public CrossPlanCadOptions Plan { get; set; } = new CrossPlanCadOptions();
        public CrossProjPolOptions ProjPol { get; set; } = new CrossProjPolOptions();
        public CrossProjPunOptions ProjPun { get; set; } = new CrossProjPunOptions();
        public CrossAnnotateCadOptions Annotate { get; set; } = new CrossAnnotateCadOptions();
        public CrossFindOptions Find { get; set; } = new CrossFindOptions();
        public CrossDeleteOptions Delete { get; set; } = new CrossDeleteOptions();
        // Crear transversales (spec 034c)
        public CrossConvLonOptions ConvLon { get; set; } = new CrossConvLonOptions();
        public CrossConvPointsOptions ConvPoints { get; set; } = new CrossConvPointsOptions();
        public CrossConvSectionOptions ConvSection { get; set; } = new CrossConvSectionOptions();
        public CrossInterpolateCadOptions Interpolate { get; set; } = new CrossInterpolateCadOptions();
        public CrossConvPlanOptions ConvPlan { get; set; } = new CrossConvPlanOptions();
        public CrossConvDrawingOptions ConvDrawing { get; set; } = new CrossConvDrawingOptions();
        public CrossManualOptions Manual { get; set; } = new CrossManualOptions();

        public CrossVolumeCadOptions Volume { get; set; } = new CrossVolumeCadOptions();
        public CrossAddOptions Add { get; set; } = new CrossAddOptions();
        public CrossPlanPointsOptions PlanPoints { get; set; } = new CrossPlanPointsOptions();
        public CrossCutsOptions Cuts { get; set; } = new CrossCutsOptions();
    }
}
