using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Intersecciones de viales en bocina (spec 032d): opciones de ITENLACECREAR e ITENLACERASANTE. Cada comando tiene su clase de opciones, que se muestra en un diálogo
    // con vista previa (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Enlaces (sección opcional).

    public enum TipoEnlace
    {
        [Description("Recta – Curva – Recta (radio de la circular)")] RectaCurvaRecta,
        [Description("Clotoide – Curva – Clotoide (parámetros de entrada y salida y radio)")] ClotoideCurvaClotoide,
        [Description("Designar un eje (.EJE) ya definido")] Designar
    }

    public enum LadoEnlace { Izquierda, Derecha }

    /// <summary>Selector de la carpeta donde se crea el segmento de la bocina.</summary>
    public class JunctionFolderEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new FolderBrowserDialog { Description = "Carpeta donde se crea la subcarpeta del segmento de la bocina", ShowNewFolderButton = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.SelectedPath : value;
        }
    }

    /// <summary>Crear el enlace (eje de la bocina) entre un vial principal y uno secundario (ITENLACECREAR).</summary>
    public class JunctionCreateOptions
    {
        [Category("1. Viales"), DisplayName("Vial principal (.ITSEG)"), Description("Segmento del vial principal (eje y rasante). Se desarrolla íntegro según su definición.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string MainSegment { get; set; } = "";

        [Category("1. Viales"), DisplayName("Vial secundario (.ITSEG)"), Description("Segmento del vial secundario o acceso (eje y rasante). Se adapta a la intersección.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SecondarySegment { get; set; } = "";

        [Category("2. Tangencias"), DisplayName("P.K. de tangencia en el principal"), Description("P.K. del vial principal donde empieza la bocina.")]
        public double MainPk { get; set; } = 0;

        [Category("2. Tangencias"), DisplayName("Enganche en el principal (m)"), Description("Desplazamiento al eje del principal del punto de enganche (vector de plataforma): positivo a la derecha, negativo a la izquierda.")]
        public double MainOffset { get; set; } = 0;

        [Category("2. Tangencias"), DisplayName("P.K. de tangencia en el secundario"), Description("P.K. del vial secundario donde acaba la bocina.")]
        public double SecondaryPk { get; set; } = 0;

        [Category("2. Tangencias"), DisplayName("Enganche en el secundario (m)"), Description("Desplazamiento al eje del secundario del punto de enganche: positivo a la derecha, negativo a la izquierda.")]
        public double SecondaryOffset { get; set; } = 0;

        [Category("3. Alineación"), DisplayName("Lado de actuación"), Description("Abanico izquierdo o derecho; da el nombre del segmento (<principal>-<secundario>-Final-<lado>) y cada abanico se crea con su propia ejecución.")]
        public LadoEnlace Side { get; set; } = LadoEnlace.Izquierda;

        [Category("3. Alineación"), DisplayName("Tipo"), Description("Recta–Curva–Recta, Clotoide–Curva–Clotoide o un eje ya definido.")]
        public TipoEnlace Type { get; set; } = TipoEnlace.RectaCurvaRecta;

        [Category("3. Alineación"), DisplayName("Radio (m)"), Description("Radio de la circular.")]
        [Limits(0.1, 100000)]
        public double Radius { get; set; } = 10;

        [Category("3. Alineación"), DisplayName("Parámetro de entrada A (m)"), Description("Parámetro de la clotoide de entrada (solo Clotoide–Curva–Clotoide).")]
        [Limits(0.1, 100000)]
        public double A1 { get; set; } = 10;

        [Category("3. Alineación"), DisplayName("Parámetro de salida A (m)"), Description("Parámetro de la clotoide de salida (solo Clotoide–Curva–Clotoide).")]
        [Limits(0.1, 100000)]
        public double A2 { get; set; } = 10;

        [Category("3. Alineación"), DisplayName("Eje designado (.EJE)"), Description("Eje ya definido para el tipo «Designar»; debe empezar y acabar tangente a los viales en los enganches.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string DesignatedAxis { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Carpeta de salida"), Description("Se crea una subcarpeta con el nombre del segmento. Vacía: la carpeta del vial principal.")]
        [Editor(typeof(JunctionFolderEditor), typeof(UITypeEditor))]
        public string OutputFolder { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el segmento existe, no se escribe.")]
        public bool Overwrite { get; set; } = false;

        [Category("4. Resultado"), DisplayName("Dibujar la alineación"), Description("Dibuja el eje de la bocina como polilínea 3D (cota 0) para comprobarlo en el dibujo.")]
        public bool DrawAlignment { get; set; } = true;
    }

    /// <summary>Rasante del enlace (ITENLACERASANTE).</summary>
    public class JunctionGradeOptions
    {
        [Category("1. Bocina"), DisplayName("Segmento de la bocina (.ITSEG)"), Description("Segmento creado con ITENLACECREAR (junto a él están los datos de la intersección). La rasante se crea con los extremos a la cota de cada vial, un vértice en el P.K. intermedio y vértices en los cruces con los ejes de los viales.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";
    }

    /// <summary>Transversales del enlace (ITENLACETRANS).</summary>
    public class JunctionTransCadOptions
    {
        [Category("1. Bocina"), DisplayName("Segmento de la bocina (.ITSEG)"), Description("Segmento creado con ITENLACECREAR; los transversales se incorporan a él.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("1. Bocina"), DisplayName("Superficie (.SUP/.MDE)"), Description("Superficie del estado actual del terreno que se corta. Vacía: la superficie actual del dibujo.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SurfaceFile { get; set; } = "";

        [Category("2. Perfiles"), DisplayName("Longitud a la izquierda (m)"), Description("Debe cubrir toda la zona de actuación de la bocina.")]
        [Limits(0.1, 100000)]
        public double Left { get; set; } = 30;

        [Category("2. Perfiles"), DisplayName("Longitud a la derecha (m)"), Description("Debe cubrir toda la zona de actuación de la bocina.")]
        [Limits(0.1, 100000)]
        public double Right { get; set; } = 30;

        [Category("2. Perfiles"), DisplayName("Intervalo (m)"), Description("Distancia entre perfiles; pequeña para la máxima resolución de la bocina.")]
        [Limits(0.05, 100000)]
        public double Interval { get; set; } = 1;

        [Category("2. Perfiles"), DisplayName("Extremos"), Description("Qué hacer donde el corte sale de la superficie antes de alcanzar la longitud.")]
        public ExtremosTransversal Ends { get; set; } = ExtremosTransversal.Cortar;

        [Category("3. Fronteras"), DisplayName("Designar líneas de frontera"), Description("Pide en el dibujo las polilíneas hasta las que se generan los perfiles (delimitan la zona de actuación); cada perfil acaba en la más cercana al eje de cada lado.")]
        public bool UseBoundaries { get; set; } = true;
    }

    /// <summary>Sección y peralte de la bocina (ITENLACESECCION).</summary>
    public class JunctionSectionCadOptions
    {
        [Category("1. Bocina"), DisplayName("Segmento de la bocina (.ITSEG)"), Description("Segmento creado con ITENLACECREAR y con rasante (ITENLACERASANTE).")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("2. Sección"), DisplayName("Anchura del carril (m)"), Description("Un carril peraltable en el lado interior de la bocina (en el ejemplo, 2,5 m).")]
        [Limits(0.1, 100)]
        public double LaneWidth { get; set; } = 2.5;

        [Category("2. Sección"), DisplayName("Anchura del arcén exterior (m)"), Description("Un arcén peraltable en el lado exterior (en el ejemplo, 1,5 m); los taludes de desmonte y terraplén solo se aplican a ese lado.")]
        [Limits(0.1, 100)]
        public double ShoulderWidth { get; set; } = 1.5;

        [Category("3. Peralte"), DisplayName("Calcular el peralte con una polilínea 3D"), Description("Pide en el dibujo la polilínea 3D de referencia del vial principal; el peralte de la bocina es la inclinación del plano que une su eje con la polilínea (una fila por metro en el .PER). Sin marcar solo se define la sección.")]
        public bool UseReference { get; set; } = true;

        [Category("3. Peralte"), DisplayName("Alcance de la búsqueda (m)"), Description("Distancia máxima a cada lado del eje donde se busca el corte con la polilínea de referencia.")]
        [Limits(1, 100000)]
        public double Reach { get; set; } = 100;
    }

    /// <summary>Terreno modificado y superficie de la bocina (ITENLACEDIBUJAR).</summary>
    public class JunctionDrawCadOptions
    {
        [Category("1. Bocina"), DisplayName("Segmento de la bocina (.ITSEG)"), Description("Segmento con eje, rasante y sección (y peralte).")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("1. Bocina"), DisplayName("Otra bocina de la misma intersección"), Description("Opcional: el segmento del otro abanico; se comprueba que sea de la misma intersección y se obtienen y unen las dos superficies de proyecto.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string OtherSegmentFile { get; set; } = "";

        [Category("1. Bocina"), DisplayName("Superficie (.SUP/.MDE)"), Description("Terreno sobre el que se proyecta (con la zona de actuación sin modificar). Vacía: la superficie actual del dibujo.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SurfaceFile { get; set; } = "";

        [Category("2. Cálculo"), DisplayName("Intervalo entre secciones (m)"), Description("Distancia entre las secciones de proyecto.")]
        [Limits(0.05, 100000)]
        public double Interval { get; set; } = 1;

        [Category("3. Resultado"), DisplayName("Dibujar la superficie de proyecto"), Description("Dibuja caras 3D de la plataforma y los taludes de la bocina.")]
        public bool DrawSurface { get; set; } = true;

        [Category("3. Resultado"), DisplayName("Capa de la superficie"), Description("Capa de las caras 3D.")]
        public string Layer { get; set; } = "ITENLACE-SUPERFICIE";
    }

    /// <summary>Opciones de los comandos de intersecciones (sección opcional «Enlaces» de config.xml).</summary>
    public class JunctionSettings
    {
        public JunctionCreateOptions Create { get; set; } = new JunctionCreateOptions();
        public JunctionGradeOptions Grade { get; set; } = new JunctionGradeOptions();
        public JunctionTransCadOptions Trans { get; set; } = new JunctionTransCadOptions();
        public JunctionSectionCadOptions Section { get; set; } = new JunctionSectionCadOptions();
        public JunctionDrawCadOptions Draw { get; set; } = new JunctionDrawCadOptions();
    }
}
