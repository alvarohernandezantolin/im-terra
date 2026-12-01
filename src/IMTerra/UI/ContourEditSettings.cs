using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Edición de curvado (spec 049): opciones de ITCURVAESP e ITCVBORRAR, que se muestran en diálogos con vista previa (Previews.For), y lo
    // último usado en ITCVERRORES e ITCVMODIFICAR. Se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.EdicionCurvado (sección opcional).

    /// <summary>Curvar cotas especiales (ITCURVAESP).</summary>
    public class SpecialContourOptions
    {
        [Category("1. Curva"), DisplayName("Cota a curvar"), Description("Cota de las curvas que se dibujan. Debe estar entre la mínima y la máxima de la superficie.")]
        [Limits(-100000, 100000), DecimalPlaces(3, 1)]
        public double Level { get; set; } = 0;

        [Category("2. Dibujo"), DisplayName("Capa"), Description("Capa de las cotas especiales. Si no existe se crea en amarillo.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "CV-ESPECIAL";

        [Category("2. Dibujo"), DisplayName("Dibujar como"), Description("Polilínea a la cota de la curva (elevación) o polilínea 3D.")]
        public EntidadCurva Entity { get; set; } = EntidadCurva.Polilinea;

        /// <summary>Cotas mínima y máxima de la superficie en curso, para la vista previa (no se guardan).</summary>
        internal static double PreviewMinZ = 0, PreviewMaxZ = 0;
    }

    /// <summary>Borrar el curvado (ITCVBORRAR).</summary>
    public class ContourEraseOptions
    {
        [Category("1. Curvas"), DisplayName("Capas del curvado"), Description("Se borran las curvas de estas capas. Se proponen las normales y directoras de «Curvar» y la de cotas especiales; el resto de entidades no se toca.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("2. Rótulos"), DisplayName("Borrar los rótulos de curvas"), Description("Borra también las etiquetas de curvas de nivel. Las cotas situadas se conservan.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Labels { get; set; } = true;
    }

    public class ContourEditSettings
    {
        public SpecialContourOptions Special { get; set; } = new SpecialContourOptions();
        /// <summary>Capas vacías: las de «Curvar» más la de cotas especiales.</summary>
        public ContourEraseOptions Erase { get; set; } = new ContourEraseOptions();
        /// <summary>Último intervalo de cota de «Detectar errores».</summary>
        public double CheckInterval { get; set; } = 1;
        /// <summary>Último método de «Modificar curvas»: por polilínea de referencia en vez de por dos puntos.</summary>
        public bool ModifyByReference { get; set; } = false;
    }
}
