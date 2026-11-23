using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de las utilidades de dibujo (spec 029b). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa (Previews.For)
    // y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Utils (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum RotuloLongitud
    {
        [Description("Longitud 2D")] L2D,
        [Description("Longitud 3D")] L3D,
        [Description("Ambos")] Ambos
    }

    /// <summary>Selector de una lista de capas .CAP existente.</summary>
    public class CapOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Lista de capas (*.cap)|*.cap|Todos los ficheros|*.*", Title = "Cargar lista de capas" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector del .CAP donde se guarda la lista de capas.</summary>
    public class CapSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Lista de capas (*.cap)|*.cap", Title = "Guardar lista de capas", DefaultExt = "cap" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Elevar entidades a la superficie actual (ITELEVSUP).</summary>
    public class ElevOptions
    {
        [Category("1. Entidades"), DisplayName("Elevar también las polilíneas 3D"), Description("Las polilíneas que ya son 3D se vuelven a elevar a la superficie (se mueven sus vértices). Si no se marca, solo se elevan las líneas, las polilíneas 2D y los arcos.")]
        public bool Include3D { get; set; } = false;

        [Category("1. Entidades"), DisplayName("Discretización de arcos (m)"), Description("Flecha máxima al convertir arcos y tramos curvos de polilínea en tramos rectos de una polilínea 3D.")]
        [Limits(0.0001, 1000)]
        public double MaxSag { get; set; } = 0.05;

        [Category("2. Resultado"), DisplayName("Cambiar color"), Description("Las entidades elevadas cambian al color indicado (sirve para distinguir lo ya procesado en dibujos grandes).")]
        public bool ChangeColor { get; set; } = false;

        [Category("2. Resultado"), DisplayName("Color (índice ACI)"), Description("Color de las entidades elevadas (1 = rojo, 3 = verde, 5 = azul...).")]
        [EnabledIf("ChangeColor")]
        [Limits(1, 255)]
        public double ColorIndex { get; set; } = 3;
    }

    /// <summary>Longitud de polilíneas (ITLONGPOL).</summary>
    public class LengthOptions
    {
        [Category("1. Rótulo"), DisplayName("Rotular"), Description("Longitud 2D, longitud 3D o ambas en el texto de cada polilínea.")]
        public RotuloLongitud Show { get; set; } = RotuloLongitud.Ambos;

        [Category("1. Rótulo"), DisplayName("Rotular nombre"), Description("Añade «Pol n» (el número de orden de selección) como primera línea del texto.")]
        public bool ShowName { get; set; } = true;

        [Category("1. Rótulo"), DisplayName("Altura del texto"), Description("Altura del texto del rótulo, en unidades del dibujo (1,5 por defecto, como el programa de referencia).")]
        [Limits(0.001, 100000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("2. Dibujo"), DisplayName("Capa del rótulo"), Description("Capa de los textos. Vacío = la capa de cada polilínea (el programa de referencia usa la capa actual).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "";

        [Category("2. Dibujo"), DisplayName("Dibujar los rótulos"), Description("Si no se marca solo se muestra el listado en la línea de comandos.")]
        public bool Draw { get; set; } = true;
    }

    /// <summary>Elegir capas para aislar o limpiar (ITCAPASAISLAR e ITCAPASLIMPIAR).</summary>
    public class LayerPickOptions
    {
        [Category("1. Capas"), DisplayName("Capas"), Description("Capas elegidas (marque las que quiera). Se pueden completar con una lista .CAP y con las capas de entidades designadas.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("1. Capas"), DisplayName("Cargar lista (.CAP)"), Description("Añade a las capas elegidas las de un fichero .CAP de el programa de referencia (una capa por línea).")]
        [Editor(typeof(CapOpenEditor), typeof(UITypeEditor))]
        public string LoadFile { get; set; } = "";

        [Category("1. Capas"), DisplayName("Guardar lista (.CAP)"), Description("Guarda las capas elegidas en un fichero .CAP antes de ejecutar la operación.")]
        [Editor(typeof(CapSaveEditor), typeof(UITypeEditor))]
        public string SaveFile { get; set; } = "";

        [Category("1. Capas"), DisplayName("Designar entidades"), Description("Antes de ejecutar pide designar entidades y añade sus capas a las elegidas.")]
        public bool PickEntities { get; set; } = false;
    }

    /// <summary>Rotular pendiente (ITPENDIENTE).</summary>
    public class SlopeMarkOptions
    {
        [Category("1. Rótulo"), DisplayName("Altura del texto"), Description("Altura del texto de la pendiente, en unidades del dibujo; la flecha tiene el mismo tamaño.")]
        [Limits(0.001, 100000)]
        public double TextHeight { get; set; } = 1.5;

        [Category("1. Rótulo"), DisplayName("Dibujar flecha"), Description("Dibuja una flecha triangular a mitad del tramo que apunta cuesta abajo.")]
        public bool Arrow { get; set; } = true;

        [Category("2. Capas"), DisplayName("Capa de pendientes positivas"), Description("Capa del texto y la flecha cuando el tramo sube (azul si se crea).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string LayerUp { get; set; } = "FLECHAS+";

        [Category("2. Capas"), DisplayName("Capa de pendientes negativas"), Description("Capa del texto y la flecha cuando el tramo baja (roja si se crea).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string LayerDown { get; set; } = "FLECHAS-";
    }

    public class UtilSettings
    {
        public SlopeMarkOptions Slope { get; set; } = new SlopeMarkOptions();
        public ElevOptions Elev { get; set; } = new ElevOptions();
        public LengthOptions Length { get; set; } = new LengthOptions();
        public LayerPickOptions Isolate { get; set; } = new LayerPickOptions();
        public LayerPickOptions Clean { get; set; } = new LayerPickOptions();
    }
}
