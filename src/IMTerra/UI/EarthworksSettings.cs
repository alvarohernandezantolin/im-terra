using System;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Movimientos de tierras (spec 043): opciones de ITMOVTIERRAS, ITSUPVACIAR e ITSUPFUSIONAR. Se muestran en un diálogo con vista previa
    // (Previews.For) y se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Tierras (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TierrasModo
    {
        [Description("La polilínea es la explanada y los taludes salen hacia fuera, en desmonte y en terraplén (Por Cota de Explanada)")] PorCotaDeExplanada,
        [Description("La polilínea es el contacto con el terreno y los taludes bajan o suben hacia dentro hasta la cota (Por Cota de Terreno)")] PorCotaDeTerreno,
        [Description("La polilínea es el pie del desmonte (explanada) y solo se mueve el desmonte (Pie de Desmonte)")] PieDeDesmonte,
        [Description("La polilínea es la cabeza del terraplén (explanada) y solo se mueve el terraplén (Cabeza de Terraplén)")] CabezaDeTerraplen,
        [Description("La polilínea es la cabeza del desmonte (contacto) y solo se mueve el desmonte (Cabeza de Desmonte)")] CabezaDeDesmonte,
        [Description("La polilínea es el pie del terraplén (contacto) y solo se mueve el terraplén (Pie de Terraplén)")] PieDeTerraplen
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum VaciarZona
    {
        [Description("Se quita lo que queda dentro de la polilínea")] Interior,
        [Description("Se quita lo que queda fuera de la polilínea")] Exterior
    }

    /// <summary>Movimiento de tierras con una polilínea cerrada, una cota y unos taludes (ITMOVTIERRAS).</summary>
    public class EarthworksOptions
    {
        [Category("1. Polilínea y cota"), DisplayName("Modo"), Description("Qué representa la polilínea y qué movimiento se hace: los ocho comandos de el programa de referencia en una lista (los de talud entre superficies y relleno a cota no están).")]
        public TierrasModo Mode { get; set; } = TierrasModo.PorCotaDeExplanada;

        [Category("1. Polilínea y cota"), DisplayName("Cota de la explanada"), Description("Cota (m) de la explanada. Con volumen objetivo es la cota de partida de la búsqueda.")]
        public double Cota { get; set; } = 100;

        [Category("1. Polilínea y cota"), DisplayName("Volumen objetivo"), Description("Busca la cota que iguala el desmonte con el terraplén (búsqueda rápida: interpolación lineal de la diferencia de volúmenes entre dos cotas).")]
        public bool Target { get; set; } = false;

        [Category("1. Polilínea y cota"), DisplayName("Segunda cota (0 = automática)"), Description("Segunda cota de la interpolación del volumen objetivo; 0: 5 m hacia la media del terreno bajo la polilínea."), EnabledIf("Target")]
        public double SecondCota { get; set; } = 0;

        [Category("1. Polilínea y cota"), DisplayName("Diferencia deseada (m³)"), Description("Desmonte menos terraplén que se busca (0 = igualarlos)."), EnabledIf("Target")]
        public double TargetDifference { get; set; } = 0;

        [Category("1. Polilínea y cota"), DisplayName("Tolerancia (%)"), Description("La búsqueda acaba cuando la diferencia de volúmenes baja de este porcentaje del mayor de los dos (10 % como el programa de referencia)."), EnabledIf("Target")]
        [Limits(0.001, 100)]
        public double Tolerance { get; set; } = 10;

        [Category("2. Taludes"), DisplayName("Talud de desmonte"), Description("Relación horizontal/vertical del talud de desmonte (0,667 por defecto en el programa de referencia).")]
        [Limits(0, 1000)]
        public double CutSlope { get; set; } = 0.667;

        [Category("2. Taludes"), DisplayName("Talud de terraplén"), Description("Relación horizontal/vertical del talud de terraplén (1,5 por defecto en el programa de referencia).")]
        [Limits(0, 1000)]
        public double FillSlope { get; set; } = 1.5;

        [Category("2. Taludes"), DisplayName("Taludes por lado"), Description("Un talud distinto en algunos lados, con el lado numerado desde el primer vértice (en la vista previa): «2=1.5/1;4=0.5/1» = lado 2 con desmonte 1,5 y terraplén 1; lado 4 con 0,5 y 1. Vacío: el general en todos.")]
        public string PerSide { get; set; } = "";

        [Category("3. Superficie"), DisplayName("Superficie de partida"), Description("Nombre de una superficie del conjunto (ITSUPCONJUNTO). Vacío: la superficie actual.")]
        public string Source { get; set; } = "";

        [Category("3. Superficie"), DisplayName("Fichero .SUP resultante"), Description("Dónde se escribe la superficie nueva. Vacío: junto a la de partida con el nombre <partida>_MT.SUP (nunca se sobrescribe un fichero).")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("3. Superficie"), DisplayName("Añadir al conjunto"), Description("Añade la superficie nueva al conjunto de superficies del trabajo (ITSUPCONJUNTO) con la función «Proyecto», para compararla con ITCOMPARAR y cubicarla con ITVOLUMEN.")]
        public bool AddToSet { get; set; } = true;

        [Category("3. Superficie"), DisplayName("Hacerla la superficie actual"), Description("La superficie nueva pasa a ser la actual del dibujo (el programa de referencia lo hace siempre; aquí el terreno de partida no se pierde).")]
        public bool MakeCurrent { get; set; } = false;

        [Category("4. Dibujo"), DisplayName("Dibujar explanada y contacto"), Description("Dibuja la explanada (capa SUP-EXPLANADA), el contacto con el terreno (SUP-CONTACTOS) y los puntos de inflexión (SUP-INFLEXION).")]
        public bool Draw { get; set; } = true;

        [Category("5. Volúmenes"), DisplayName("Método"), Description("Por mallas (como el programa de referencia) o por la integral exacta entre triangulaciones.")]
        public MetodoCubicacion Method { get; set; } = MetodoCubicacion.Mallas;

        [Category("5. Volúmenes"), DisplayName("Celda (m)"), Description("Lado de la celda del método por mallas (1 m en el programa de referencia)."), EnabledIf("MethodIsGrid")]
        [Limits(0.01, 1000)]
        public double CellSize { get; set; } = 1;

        [Browsable(false)] public bool MethodIsGrid { get { return Method == MetodoCubicacion.Mallas; } }

        [Category("5. Volúmenes"), DisplayName("Factor de desmonte"), Description("Multiplica el desmonte (esponjamiento).")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("5. Volúmenes"), DisplayName("Factor de terraplén"), Description("Multiplica el terraplén (compactación).")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;
    }

    /// <summary>Vaciado de una superficie por una polilínea cerrada (ITSUPVACIAR).</summary>
    public class SurfaceClipOptions
    {
        [Category("1. Vaciado"), DisplayName("Zona que se quita"), Description("Interior: se quita lo que queda dentro de la polilínea; exterior: lo que queda fuera.")]
        public VaciarZona Zone { get; set; } = VaciarZona.Interior;

        [Category("1. Vaciado"), DisplayName("Borde como rotura"), Description("El borde de la zona vaciada queda como línea de rotura (capa ROT-VACIADO).")]
        public bool BoundaryBreak { get; set; } = true;

        [Category("2. Superficie"), DisplayName("Superficie de partida"), Description("Nombre de una superficie del conjunto. Vacío: la superficie actual.")]
        public string Source { get; set; } = "";

        [Category("2. Superficie"), DisplayName("Fichero .SUP resultante"), Description("Vacío: junto a la de partida con el nombre <partida>_VAC.SUP (nunca se sobrescribe un fichero).")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Superficie"), DisplayName("Añadir al conjunto"), Description("Añade la superficie nueva al conjunto de superficies del trabajo con la función «Proyecto».")]
        public bool AddToSet { get; set; } = true;

        [Category("2. Superficie"), DisplayName("Hacerla la superficie actual"), Description("La superficie nueva pasa a ser la actual del dibujo.")]
        public bool MakeCurrent { get; set; } = false;
    }

    /// <summary>Fusión de superficies en una base (ITSUPFUSIONAR).</summary>
    public class SurfaceMergeOptions
    {
        [Category("1. Fusión"), DisplayName("Superficie base"), Description("Nombre de la superficie del conjunto en la que se incluyen las demás. Vacío: la superficie actual.")]
        public string Base { get; set; } = "";

        [Category("1. Fusión"), DisplayName("Superficies que se incluyen"), Description("Nombres de superficies del conjunto (ITSUPCONJUNTO) separados por «;». En la base se vacía el contorno de cada una y se copian sus triángulos.")]
        public string Include { get; set; } = "";

        [Category("1. Fusión"), DisplayName("Borde como rotura"), Description("El borde de cada superficie incluida queda como línea de rotura (capa ROT-VACIADO).")]
        public bool BoundaryBreak { get; set; } = true;

        [Category("2. Superficie"), DisplayName("Fichero .SUP resultante"), Description("Vacío: junto a la base con el nombre <base>_FUS.SUP (nunca se sobrescribe un fichero).")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Superficie"), DisplayName("Añadir al conjunto"), Description("Añade la superficie fundida al conjunto de superficies del trabajo con la función «Proyecto».")]
        public bool AddToSet { get; set; } = true;

        [Category("2. Superficie"), DisplayName("Hacerla la superficie actual"), Description("La superficie fundida pasa a ser la actual del dibujo.")]
        public bool MakeCurrent { get; set; } = false;
    }

    /// <summary>Opciones de los comandos de movimientos de tierras (sección opcional «Tierras» de config.xml).</summary>
    public class TierrasSettings
    {
        public EarthworksOptions Earth { get; set; } = new EarthworksOptions();
        public SurfaceClipOptions Clip { get; set; } = new SurfaceClipOptions();
        public SurfaceMergeOptions Merge { get; set; } = new SurfaceMergeOptions();
        /// <summary>Talud entre superficies y relleno a cota (spec 047).</summary>
        public SlopeToSurfaceCadOptions Slope { get; set; } = new SlopeToSurfaceCadOptions();
        public PondFillCadOptions Pond { get; set; } = new PondFillCadOptions();
    }
}
