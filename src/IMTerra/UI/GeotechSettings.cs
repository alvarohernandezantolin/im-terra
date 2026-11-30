using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using System.Windows.Forms.Design;

namespace IMTerra.UI
{
    // Geotecnia (spec 048): opciones de ITPROSPCREAR e ITSUPGEOTEC. Se muestran en diálogos con vista previa (Previews.For) y se guardan
    // en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Geotecnia (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoProfundidad
    {
        [Description("Con una superficie: su cota menos la del punto")] Superficie,
        [Description("La cota del punto es la profundidad")] CotaZ,
        [Description("La misma profundidad, escrita aquí")] Manual,
        [Description("En el código, entre comas")] Codigo
    }

    /// <summary>Crear prospecciones (ITPROSPCREAR).</summary>
    public class BoreholeCreateOptions
    {
        [Category("1. Capa"), DisplayName("Nombre de la capa"), Description("Capa de geotecnia a la que pertenece la profundidad. Se propone la siguiente UGn libre; repetir una capa sustituye sus valores.")]
        public string Layer { get; set; } = "UG1";

        [Category("2. Profundidad"), DisplayName("De dónde sale"), Description("Cómo se calcula la profundidad hasta el techo de la capa en cada punto.")]
        public ModoProfundidad Mode { get; set; } = ModoProfundidad.Superficie;

        [Category("2. Profundidad"), DisplayName("Fichero de la superficie"), Description("Superficie con la que se compara la cota del punto. Vacíos este y el siguiente: la superficie actual."), EnabledIf("ModeIsSurface")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SurfaceFile { get; set; } = "";

        [Category("2. Profundidad"), DisplayName("Superficie del conjunto"), Description("Nombre de una superficie del conjunto (ITSUPCONJUNTO), si no se indica un fichero."), EnabledIf("ModeIsSurface")]
        public string SurfaceName { get; set; } = "";

        [Category("2. Profundidad"), DisplayName("Profundidad manual"), Description("Profundidad (m) que se da a todos los puntos elegidos."), EnabledIf("ModeIsManual")]
        public double ManualDepth { get; set; } = 0.5;

        [Category("2. Profundidad"), DisplayName("Posición en el código"), Description("Qué valor del código se toma cuando lleva varios separados por comas, con punto decimal: en «2.5,7», la posición 2 vale 7."), EnabledIf("ModeIsCode")]
        [Limits(1, 5)]
        public int CodePosition { get; set; } = 1;

        [Browsable(false)] public bool ModeIsSurface { get { return Mode == ModoProfundidad.Superficie; } }
        [Browsable(false)] public bool ModeIsManual { get { return Mode == ModoProfundidad.Manual; } }
        [Browsable(false)] public bool ModeIsCode { get { return Mode == ModoProfundidad.Codigo; } }
    }

    /// <summary>Lista desplegable de las capas de geotecnia que hay en el dibujo.</summary>
    public class BoreholeLayerEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) => UITypeEditorEditStyle.DropDown;

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            var svc = (IWindowsFormsEditorService)provider.GetService(typeof(IWindowsFormsEditorService));
            if (svc == null) return value;
            var lb = new ListBox { BorderStyle = BorderStyle.None, Height = 160 };
            foreach (var n in Cad.GeotechService.Layers(Cad.CadUtil.Doc.Database)) lb.Items.Add(n);
            lb.SelectedItem = value as string;
            lb.Click += (s, e) => svc.CloseDropDown();
            svc.DropDownControl(lb);
            return lb.SelectedItem as string ?? value;
        }
    }

    /// <summary>Crear superficie geotécnica (ITSUPGEOTEC).</summary>
    public class GeotechSurfaceCadOptions
    {
        [Category("1. Capa"), DisplayName("Capa de geotecnia"), Description("La capa cuyos sondeos se interpolan.")]
        [Editor(typeof(BoreholeLayerEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "";

        [Category("2. Superficie de referencia"), DisplayName("Fichero de la referencia"), Description("La capa superior: a su cota se le resta la profundidad. Admite triangulaciones y mallas. Vacíos este y el siguiente: la superficie actual.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string ReferenceFile { get; set; } = "";

        [Category("2. Superficie de referencia"), DisplayName("Referencia del conjunto"), Description("Nombre de una superficie del conjunto (ITSUPCONJUNTO), si no se indica un fichero.")]
        public string ReferenceName { get; set; } = "";

        [Category("3. Zona"), DisplayName("Ventana de actuación"), Description("Limita la malla a un rectángulo que se señala con dos puntos al aceptar.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseWindow { get; set; } = false;

        [Category("3. Zona"), DisplayName("Línea de contorno"), Description("Solo se crean los nodos de dentro de las polilíneas cerradas de una capa (borde incluido).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseContour { get; set; } = false;

        [Category("3. Zona"), DisplayName("Capa del contorno"), Description("Capa del dibujo con las polilíneas cerradas del contorno."), EnabledIf("UseContour")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string ContourLayer { get; set; } = "";

        [Category("3. Zona"), DisplayName("Islas"), Description("Zonas donde la capa tiene la profundidad mínima. Influyen alrededor por todo su contorno.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseIslands { get; set; } = false;

        [Category("3. Zona"), DisplayName("Capa de las islas"), Description("Capa del dibujo con las polilíneas cerradas de las islas."), EnabledIf("UseIslands")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string IslandLayer { get; set; } = "";

        [Category("4. Cálculo"), DisplayName("Profundidad mínima"), Description("La profundidad no baja de este valor, y es la que tienen las islas.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseMinDepth { get; set; } = true;

        [Category("4. Cálculo"), DisplayName("Valor de la mínima"), Description("Profundidad mínima (m)."), EnabledIf("UseMinDepth")]
        public double MinDepth { get; set; } = 0;

        [Category("4. Cálculo"), DisplayName("Dimensión de celda"), Description("Lado de la celda de la malla (m). Los nodos caen en múltiplos de este valor.")]
        [Limits(0.01, 10000)]
        public double CellSize { get; set; } = 1;

        [Category("5. Resultado"), DisplayName("Fichero .MDE"), Description("Vacío: se pide al calcular, con el nombre <referencia>-<capa>.MDE.")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("5. Resultado"), DisplayName("Añadir al conjunto"), Description("Añade la malla al conjunto de superficies del trabajo.")]
        public bool AddToSet { get; set; } = false;

        [Category("5. Resultado"), DisplayName("Hacerla la superficie actual"), Description("La malla pasa a ser la superficie actual del dibujo.")]
        public bool MakeCurrent { get; set; } = false;
    }

    /// <summary>Opciones de los comandos de geotecnia (sección opcional «Geotecnia» de config.xml).</summary>
    public class GeotechSettings
    {
        public BoreholeCreateOptions Create { get; set; } = new BoreholeCreateOptions();
        public GeotechSurfaceCadOptions Surface { get; set; } = new GeotechSurfaceCadOptions();
    }
}
