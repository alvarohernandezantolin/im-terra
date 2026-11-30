using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Movimientos de tierras (spec 047): opciones de ITTALUDSUP e ITRELLENOCOTA. Se muestran en un diálogo con vista previa (Previews.For) y se
    // guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Tierras.

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TaludHacia
    {
        [Description("Hacia el interior (fuera de la polilínea no cambia nada)")] Interior,
        [Description("Hacia el exterior (dentro de la polilínea no cambia nada)")] Exterior
    }

    /// <summary>Talud entre superficies (ITTALUDSUP).</summary>
    public class SlopeToSurfaceCadOptions
    {
        [Category("1. Superficie límite"), DisplayName("Fichero de la superficie límite"), Description("La superficie hasta la que llegan los taludes. Si se indica un fichero, manda sobre el nombre del conjunto. Sin ninguno de los dos, se pide el fichero.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string LimitFile { get; set; } = "";

        [Category("1. Superficie límite"), DisplayName("Superficie límite del conjunto"), Description("Nombre de una superficie del conjunto (ITSUPCONJUNTO), si no se indica un fichero.")]
        public string LimitName { get; set; } = "";

        [Category("2. Taludes"), DisplayName("Sentido"), Description("Hacia dónde salen los taludes desde la polilínea, que es el contacto con el terreno.")]
        public TaludHacia Direction { get; set; } = TaludHacia.Interior;

        [Category("2. Taludes"), DisplayName("Talud descendente"), Description("Relación horizontal/vertical del talud donde hay que bajar hasta la límite (0,667 en el programa de referencia; 0 = vertical).")]
        [Limits(0, 1000)]
        public double DownSlope { get; set; } = 0.667;

        [Category("2. Taludes"), DisplayName("Talud ascendente"), Description("Relación horizontal/vertical del talud donde hay que subir hasta la límite (1,5 en el programa de referencia).")]
        [Limits(0, 1000)]
        public double UpSlope { get; set; } = 1.5;

        [Category("2. Taludes"), DisplayName("Taludes por lado"), Description("Un talud distinto en algunos lados, numerados desde el primer vértice de la polilínea: «2=1.5/1;4=0.5/1» = lado 2 con descendente 1,5 y ascendente 1; lado 4 con 0,5 y 1. Vacío: el general en todos.")]
        public string PerSide { get; set; } = "";

        [Category("3. Superficie"), DisplayName("Superficie de partida"), Description("Nombre de una superficie del conjunto (ITSUPCONJUNTO). Vacío: la superficie actual.")]
        public string Source { get; set; } = "";

        [Category("3. Superficie"), DisplayName("Fichero .SUP resultante"), Description("Vacío: junto a la de partida con el nombre <partida>_TAL.SUP (nunca se sobrescribe un fichero).")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("3. Superficie"), DisplayName("Añadir al conjunto"), Description("Añade la superficie nueva al conjunto de superficies del trabajo con la función «Proyecto».")]
        public bool AddToSet { get; set; } = true;

        [Category("3. Superficie"), DisplayName("Hacerla la superficie actual"), Description("La superficie nueva pasa a ser la actual del dibujo.")]
        public bool MakeCurrent { get; set; } = false;

        [Category("4. Dibujo"), DisplayName("Dibujar los contornos"), Description("Dibuja en la capa SUP-CONTACTOS la polilínea con la cota del terreno y las líneas donde los taludes encuentran la superficie límite.")]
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

    /// <summary>Relleno a cota (ITRELLENOCOTA). La cota se pide después de señalar el punto, con la del terreno a la vista.</summary>
    public class PondFillCadOptions
    {
        [Category("1. Superficie"), DisplayName("Superficie de partida"), Description("Nombre de una superficie del conjunto (ITSUPCONJUNTO). Vacío: la superficie actual.")]
        public string Source { get; set; } = "";

        [Category("1. Superficie"), DisplayName("Fichero .SUP resultante"), Description("Vacío: junto a la de partida con el nombre <partida>_REL.SUP (nunca se sobrescribe un fichero).")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("1. Superficie"), DisplayName("Añadir al conjunto"), Description("Añade la superficie nueva al conjunto de superficies del trabajo con la función «Proyecto».")]
        public bool AddToSet { get; set; } = true;

        [Category("1. Superficie"), DisplayName("Hacerla la superficie actual"), Description("La superficie nueva pasa a ser la actual del dibujo.")]
        public bool MakeCurrent { get; set; } = false;

        [Category("2. Dibujo"), DisplayName("Dibujar la orilla"), Description("Dibuja en la capa SUP-EXPLANADA la orilla del relleno y el contorno de las islas, como polilíneas 3D a la cota.")]
        public bool Draw { get; set; } = true;

        [Category("3. Volúmenes"), DisplayName("Celda (m)"), Description("Además del volumen exacto se da el calculado por mallas dentro de la orilla con esta celda (1 m en el programa de referencia).")]
        [Limits(0.01, 1000)]
        public double CellSize { get; set; } = 1;
    }
}
