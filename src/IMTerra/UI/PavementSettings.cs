using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using System.Windows.Forms.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Capas de firme (spec 032b1): opciones de ITFIRMECAPAS e ITFIRMEMEDIR. Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa
    // (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Firmes (sección opcional; los config.xml anteriores no la tienen).

    /// <summary>Selector de la carpeta con el catálogo de firmes (firmes.cat) y los materiales.</summary>
    public class FirmFolderEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new FolderBrowserDialog { Description = "Carpeta con el catálogo firmes.cat y el fichero de materiales (en la instalación de referencia: Config\\es\\Secciones)", ShowNewFolderButton = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.SelectedPath : value;
        }
    }

    /// <summary>Selector del fichero de salida del listado de capas (texto o CSV).</summary>
    public class FirmListingSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Texto (*.txt)|*.txt|Hoja de cálculo CSV (*.csv)|*.csv", Title = "Guardar la medición de capas", DefaultExt = "txt", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    public enum ReglaVolumenFirme
    {
        [Description("Superficie del P.K. × distancia al siguiente")] SuperficieYDistancia,
        [Description("Media de las superficies de dos P.K. × distancia")] AreasMedias,
        [Description("Prismatoide con la sección del punto medio")] Prismatoide
    }

    public enum ListadoFirme { [Description("Una fila por P.K. y capa")] PorPk, [Description("Una fila por capa, con los totales")] PorMaterial }

    /// <summary>Editar las capas de firme de una sección tipo (ITFIRMECAPAS).</summary>
    public class PavementLayersOptions
    {
        [Category("1. Sección tipo"), DisplayName("Fichero .ITSEC"), Description("Sección tipo de IM-Terra cuyas capas se editan. Se guarda con una copia .BAK.")]
        [Editor(typeof(ItsecOpenEditor), typeof(UITypeEditor))]
        public string SectionFile { get; set; } = "";

        [Category("2. Catálogo"), DisplayName("Carpeta del catálogo y los materiales"), Description("Carpeta con firmes.cat y el fichero de materiales (en la instalación de referencia: Config\\es\\Secciones). Vacía: se busca en esa instalación; sin ellos las capas se definen a mano.")]
        [Editor(typeof(FirmFolderEditor), typeof(UITypeEditor))]
        public string CatalogFolder { get; set; } = "";
    }

    /// <summary>Medir las capas de firme de un segmento (ITFIRMEMEDIR).</summary>
    public class PavementMeasureCadOptions
    {
        [Category("1. Segmento"), DisplayName("Fichero .ITSEG"), Description("Segmento con eje, rasante y una sección tipo (.ITSEC) con capas de firme; el peralte y el sobreancho se toman de sus .PER y .SOB si los tiene.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("2. P.K."), DisplayName("P.K. inicial"), Description("Primer P.K. medido (m). Menor que el del eje: se toma el del eje.")]
        public double PkStart { get; set; } = 0;

        [Category("2. P.K."), DisplayName("P.K. final"), Description("Último P.K. medido (m). 0: el final del eje. El último P.K. no tiene volumen (no hay P.K. siguiente).")]
        public double PkEnd { get; set; } = 0;

        [Category("2. P.K."), DisplayName("Intervalo (m)"), Description("Distancia entre P.K. medidos. 0: solo los puntos singulares.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 5;

        [Category("2. P.K."), DisplayName("Puntos singulares"), Description("Añade los P.K. donde cambia el eje (cada elemento) y las filas del peralte y del sobreancho.")]
        public bool Singular { get; set; } = true;

        [Category("3. Medición"), DisplayName("Regla de volumen"), Description("Cómo se calcula el volumen entre dos P.K.")]
        public ReglaVolumenFirme Rule { get; set; } = ReglaVolumenFirme.SuperficieYDistancia;

        [Category("3. Medición"), DisplayName("Incluir bermas"), Description("Si no se marca, solo se miden las capas de carriles y arcenes.")]
        public bool IncludeVerges { get; set; } = true;

        [Category("3. Medición"), DisplayName("Carpeta de los materiales"), Description("Carpeta con el fichero de materiales (factor de esponjamiento de cada material). Vacía: se busca en la instalación de referencia; sin él el factor es 1.")]
        [Editor(typeof(FirmFolderEditor), typeof(UITypeEditor))]
        public string CatalogFolder { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Listado"), Description("Por P.K.: una fila por P.K. y capa; por material: una fila por capa con los totales.")]
        public ListadoFirme Listing { get; set; } = ListadoFirme.PorPk;

        [Category("4. Resultado"), DisplayName("Fichero de salida"), Description("Texto (.txt) o CSV (.csv). Vacío: solo se escribe el resumen en la línea de comandos.")]
        [Editor(typeof(FirmListingSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>«Mediciones de Firmes» de un segmento (ITFIRMEMEDICIONES): bandas, superficies de calzada y arcén y volumen de firme por tramo.</summary>
    public class PavementMedicionesOptions
    {
        [Category("1. Segmento"), DisplayName("Fichero .ITSEG"), Description("Segmento con eje, rasante y una sección tipo (.ITSEC); las capas de firme dan el volumen y, sin ellas, se usa el espesor del firme. El peralte y el sobreancho se toman de sus .PER y .SOB.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("2. P.K."), DisplayName("P.K. inicial"), Description("Primer P.K. del listado (m). Menor que el del eje: se toma el del eje.")]
        public double PkStart { get; set; } = 0;

        [Category("2. P.K."), DisplayName("P.K. final"), Description("Último P.K. (m). 0: el final del eje. El último P.K. no tiene fila: cada fila es el tramo hasta el P.K. siguiente.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. P.K."), DisplayName("Intervalo (m)"), Description("Distancia entre P.K. del listado. 0: solo los puntos singulares.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 5;

        [Category("2. P.K."), DisplayName("Puntos singulares"), Description("Añade los P.K. donde cambia el eje (cada elemento) y las filas del peralte y del sobreancho.")]
        public bool Singular { get; set; } = true;

        [Category("3. Cálculo"), DisplayName("Factor de volumen"), Description("Multiplica el volumen de firme del listado. 1: sin factor. Con el ejemplo de referencia cuadra 0,9 (parece el factor de terraplén de la configuración de volúmenes).")]
        [Limits(0, 1000)]
        public double VolumeFactor { get; set; } = 1;

        [Category("4. Resultado"), DisplayName("Fichero de salida"), Description("Texto (.txt, con el formato del listado de referencia) o CSV (.csv). Vacío: solo el resumen y los totales en la línea de comandos.")]
        [Editor(typeof(FirmListingSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Opciones de los comandos de firmes (sección opcional «Firmes» de config.xml).</summary>
    public class PavementSettings
    {
        public PavementLayersOptions Layers { get; set; } = new PavementLayersOptions();
        public PavementMeasureCadOptions Measure { get; set; } = new PavementMeasureCadOptions();
        public PavementMedicionesOptions Mediciones { get; set; } = new PavementMedicionesOptions();
    }
}
