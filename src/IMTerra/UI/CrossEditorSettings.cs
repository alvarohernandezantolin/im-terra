using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    /// <summary>Opciones de ITTRAREVISAR (spec 037b, RF-15): el .TRA que se abre en el editor.</summary>
    public class CrossReviewOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .TRA"), Description("Transversales que se revisan en el editor.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";
    }
}
