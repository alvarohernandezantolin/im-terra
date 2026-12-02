using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using System.Windows.Forms.Design;

namespace IMTerra.UI
{
    // Líneas de rotura (spec 050): opciones de ITROTPUNTO, ITROTNUM, ITROTINT, ITROTCOD, ITROTPARALELA, ITROTDOSD e ITROTTRESD, que se muestran en
    // cuadros con vista previa (Previews.For). Se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.LineasRotura (sección opcional).

    /// <summary>Capa de las líneas dibujadas a partir de puntos (ITROTNUM, ITROTINT y, con sus arcos, ITROTPUNTO).</summary>
    public class BreakLineOptions
    {
        [Category("1. Capa"), DisplayName("Capa"), Description("Capa de las líneas de rotura. Se puede elegir una de la lista o escribir una nueva. Con «Designar» se toma de un objeto del dibujo.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "ROT-LINEAS";

        [Category("1. Capa"), DisplayName("Color si es nueva"), Description("Índice de color (1 = rojo, 3 = verde, 5 = azul…) de la capa si hay que crearla.")]
        [Limits(1, 255)]
        public int Color { get; set; } = 5;

        [Category("1. Capa"), DisplayName("Tipo de línea si es nueva"), Description("Tipo de línea de la capa si hay que crearla. Si no está cargado se busca en los ficheros .lin.")]
        public string Linetype { get; set; } = "Continuous";
    }

    /// <summary>Línea de rotura por punto más cercano (ITROTPUNTO): la capa y la flecha de los arcos.</summary>
    public class BreakNearestOptions : BreakLineOptions
    {
        [Category("2. Arcos"), DisplayName("Flecha de los arcos (m)"), Description("Las líneas de rotura son 3D y no admiten arcos: el arco por tres puntos se divide en tramos rectos que no se apartan de él más que esta distancia. Solo en «Punto más cercano».")]
        [Limits(0.001, 100), DecimalPlaces(3, 0.01)]
        public double ArcSag { get; set; } = 0.05;
    }

    /// <summary>Crear líneas de rotura por código (ITROTCOD).</summary>
    public class CodeBreakOptions
    {
        [Category("1. Puntos"), DisplayName("Código"), Description("Se unen los puntos que tienen este código (en los compuestos, uno de los separados por comas). Cada «I» empieza una línea, «F» la termina y «C» la cierra.")]
        [Editor(typeof(PointCodeEditor), typeof(UITypeEditor))]
        public string Code { get; set; } = "";

        [Category("1. Puntos"), DisplayName("Solo puntos consecutivos"), Description("Parte la línea donde salta la numeración.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Consecutive { get; set; } = false;

        [Category("2. Capa"), DisplayName("Capa"), Description("Capa de las líneas. Vacía: una capa con el nombre del código.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "";

        [Category("2. Capa"), DisplayName("Color si es nueva"), Description("Índice de color de la capa si hay que crearla (7 = blanco o negro según el fondo).")]
        [Limits(1, 255)]
        public int Color { get; set; } = 7;

        [Category("2. Capa"), DisplayName("Tipo de línea si es nueva"), Description("Tipo de línea de la capa si hay que crearla.")]
        public string Linetype { get; set; } = "Continuous";

        /// <summary>Códigos de los puntos del dibujo en curso, para la lista (no se guardan).</summary>
        internal static List<string> DrawingCodes = new List<string>();
    }

    /// <summary>Lista de los códigos que hay en los puntos del dibujo.</summary>
    public class PointCodeEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) => UITypeEditorEditStyle.DropDown;

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            var svc = (IWindowsFormsEditorService)provider.GetService(typeof(IWindowsFormsEditorService));
            if (svc == null) return value;
            var lb = new ListBox { BorderStyle = BorderStyle.None, Height = 220 };
            foreach (var n in CodeBreakOptions.DrawingCodes) lb.Items.Add(n);
            lb.SelectedItem = value as string;
            lb.Click += (s, e) => svc.CloseDropDown();
            svc.DropDownControl(lb);
            return lb.SelectedItem as string ?? value;
        }
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenParalela { [Description("Polilínea")] Polilinea, Puntos }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum CotasParalela
    {
        Repetir, Desplazar, Constante, Pendiente,
        [Description("Variable (a mano)")] Manual,
        [Description("Variable (códigos de puntos)")] Codigos
    }

    /// <summary>Desplazada paralela (ITROTPARALELA).</summary>
    public class BreakParallelOptions
    {
        [Category("1. Línea base"), DisplayName("Partir de"), Description("Una polilínea ya dibujada, o puntos: primero se dibuja la línea base como en «Punto más cercano» (no se guarda).")]
        public OrigenParalela Source { get; set; } = OrigenParalela.Polilinea;

        [Category("2. Capa"), DisplayName("Capa"), Description("Capa de la línea paralela.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "ROT-PARALELA";

        [Category("2. Capa"), DisplayName("Color si es nueva"), Description("Índice de color de la capa si hay que crearla.")]
        [Limits(1, 255)]
        public int Color { get; set; } = 6;

        [Category("3. Cotas"), DisplayName("Cotas"), Description("Repetir las de la base; desplazarlas; una constante; sumar un tanto por ciento de la separación; pedirlas vértice a vértice; o leer del código de cada punto un incremento en centímetros.")]
        public CotasParalela Heights { get; set; } = CotasParalela.Repetir;

        [Category("3. Cotas"), DisplayName("Incremento de cota (m)"), Description("Se suma a la cota de cada vértice.")]
        [EnabledIf("Heights", CotasParalela.Desplazar)]
        [Limits(-100000, 100000), DecimalPlaces(3, 0.1)]
        public double Increment { get; set; } = 0;

        [Category("3. Cotas"), DisplayName("Cota constante (m)"), Description("Todos los vértices van a esta cota.")]
        [EnabledIf("Heights", CotasParalela.Constante)]
        [Limits(-100000, 100000), DecimalPlaces(3, 1)]
        public double Elevation { get; set; } = 0;

        [Category("3. Cotas"), DisplayName("Pendiente (%)"), Description("En cada vértice, cota de la base más este tanto por ciento de la separación (negativo: baja).")]
        [EnabledIf("Heights", CotasParalela.Pendiente)]
        [Limits(-100000, 100000), DecimalPlaces(3, 0.5)]
        public double Slope { get; set; } = 1;

        [Category("4. Puntos"), DisplayName("Crear puntos"), Description("Crea además un punto en cada vértice, numerado a continuación del último, con su cota.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool CreatePoints { get; set; } = false;

        [Category("4. Puntos"), DisplayName("Nivel"), Description("Nivel de los puntos creados.")]
        [EnabledIf("CreatePoints")]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;

        [Category("4. Puntos"), DisplayName("Código"), Description("Código de los puntos creados.")]
        [EnabledIf("CreatePoints")]
        public string PointCode { get; set; } = "";
    }

    /// <summary>Convertir líneas de rotura a 2D (ITROTDOSD).</summary>
    public class BreakTo2DOptions
    {
        [Category("1. Polilíneas"), DisplayName("Capas"), Description("Se convierten las polilíneas de estas capas. Sin ninguna, se designan en el dibujo.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("2. Condición"), DisplayName("Solo si los vértices coinciden con puntos"), Description("Se saltan las que tengan algún vértice sin punto: así se pueden volver a pasar a 3D con las cotas de los puntos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool OnlyOnPoints { get; set; } = true;
    }

    /// <summary>Convertir líneas de rotura a 3D (ITROTTRESD).</summary>
    public class BreakTo3DOptions
    {
        [Category("1. Polilíneas"), DisplayName("Capas"), Description("Se convierten las polilíneas 2D de estas capas. Sin ninguna, se designan en el dibujo. Las que ya son 3D no se tocan.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("2. Cotas, por este orden"), DisplayName("Puntos"), Description("La cota del punto topográfico que coincida en planta con el vértice (a 1 mm o menos).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UsePoints { get; set; } = true;

        [Category("2. Cotas, por este orden"), DisplayName("Superficie"), Description("La de la superficie actual en la posición del vértice.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool UseSurface { get; set; } = false;

        [Category("2. Cotas, por este orden"), DisplayName("Interpolar"), Description("Reparte por longitud en planta entre los vértices con cota; en los extremos prolonga la pendiente. Hacen falta dos cotas conocidas.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Interpolate { get; set; } = false;
    }

    public class BreaklineSettings
    {
        public BreakNearestOptions Lines { get; set; } = new BreakNearestOptions();
        public CodeBreakOptions Codes { get; set; } = new CodeBreakOptions();
        public BreakParallelOptions Parallel { get; set; } = new BreakParallelOptions();
        public BreakTo2DOptions To2D { get; set; } = new BreakTo2DOptions();
        public BreakTo3DOptions To3D { get; set; } = new BreakTo3DOptions();
        /// <summary>Verificar e intercambiar (spec 051).</summary>
        public RotSettings Rot { get; set; } = new RotSettings();
        /// <summary>Calcular Talud (spec 052).</summary>
        public TaludSettings Talud { get; set; } = new TaludSettings();
    }
}
