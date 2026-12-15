using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Unidades de obra (spec 032c): opciones de ITUOASIGNAR, ITUOINFORME, ITUOCONSUMOS e ITUOPRESUPUESTO. Cada comando tiene su clase de opciones, que se muestra en un diálogo
    // con vista previa (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.UnidadesObra (sección opcional).

    /// <summary>Selector de una base de precios BC3.</summary>
    public class Bc3OpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Base de precios BC3 (*.bc3)|*.bc3|Todos los ficheros|*.*", Title = "Base de precios" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de la base de ACV (acv.csv).</summary>
    public class AcvOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Base de ACV (*.csv)|*.csv|Todos los ficheros|*.*", Title = "Base de ACV" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector del BC3 de salida del presupuesto.</summary>
    public class Bc3SaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Presupuesto BC3 (*.bc3)|*.bc3", Title = "Exportar el presupuesto a BC3", DefaultExt = "bc3", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Asignar unidades de obra a entidades (ITUOASIGNAR).</summary>
    public class WorkUnitAssignOptions
    {
        [Category("1. Base de precios"), DisplayName("Base de precios (.BC3)"), Description("Base de la que se eligen las unidades de obra. Vacía: la de la instalación de referencia (Config\\es\\BIM), si está; sin base se escriben los códigos a mano.")]
        [Editor(typeof(Bc3OpenEditor), typeof(UITypeEditor))]
        public string PriceBaseFile { get; set; } = "";
    }

    /// <summary>Origen de los datos y salida de los informes de unidades de obra.</summary>
    public class WorkUnitSourceOptions
    {
        [Category("1. Origen"), DisplayName("Segmento (.ITSEG)"), Description("Opcional. Segmento con eje, rasante y una sección tipo cuyas capas tienen unidades de obra; se miden por tramos entre P.K.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("1. Origen"), DisplayName("Entidades del dibujo"), Description("Incluye las líneas, polilíneas y bloques del dibujo con unidades de obra asignadas (ITUOASIGNAR).")]
        public bool IncludeEntities { get; set; } = true;

        [Category("2. P.K. del segmento"), DisplayName("P.K. inicial"), Description("Primer P.K. de la medición de las capas (m).")]
        public double PkStart { get; set; } = 0;

        [Category("2. P.K. del segmento"), DisplayName("P.K. final"), Description("Último P.K. (m). 0: el final del eje.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. P.K. del segmento"), DisplayName("Intervalo (m)"), Description("Distancia entre P.K. de la medición. 0: solo los puntos singulares.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 5;

        [Category("2. P.K. del segmento"), DisplayName("Puntos singulares"), Description("Añade los P.K. donde cambia el eje y las filas del peralte y del sobreancho.")]
        public bool Singular { get; set; } = true;

        [Category("3. Bases"), DisplayName("Base de precios (.BC3)"), Description("Vacía: la de la instalación de referencia (Config\\es\\BIM), si está; sin base las filas salen sin descripción, capítulo ni precio.")]
        [Editor(typeof(Bc3OpenEditor), typeof(UITypeEditor))]
        public string PriceBaseFile { get; set; } = "";

        [Category("3. Bases"), DisplayName("Base de ACV (.CSV)"), Description("Factores de consumo y emisiones por código. Vacía: el acv.csv de la instalación de referencia, si está.")]
        [Editor(typeof(AcvOpenEditor), typeof(UITypeEditor))]
        public string AcvFile { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Fichero de salida"), Description("Texto (.txt) o CSV (.csv). Vacío: solo el resumen en la línea de comandos.")]
        [Editor(typeof(FirmListingSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Informe de Unidades de Obra (ITUOINFORME).</summary>
    public class WorkUnitReportOptions : WorkUnitSourceOptions { }

    /// <summary>Informe de Consumos y Emisiones (ITUOCONSUMOS).</summary>
    public class WorkUnitConsumptionOptions : WorkUnitSourceOptions { }

    /// <summary>Presupuesto de Ejecución Material (ITUOPRESUPUESTO).</summary>
    public class WorkUnitBudgetOptions : WorkUnitSourceOptions
    {
        [Category("5. Exportar a BC3"), DisplayName("Fichero BC3"), Description("Si se indica, el presupuesto se exporta también a BC3 (FIEBDC-3). Vacío: no se exporta.")]
        [Editor(typeof(Bc3SaveEditor), typeof(UITypeEditor))]
        public string Bc3File { get; set; } = "";

        [Category("5. Exportar a BC3"), DisplayName("Nombre del presupuesto"), Description("Resumen del concepto raíz del BC3. Vacío: «PRESUPUESTO DE EJECUCIÓN MATERIAL».")]
        public string ProjectName { get; set; } = "";
    }

    /// <summary>Opciones de los comandos de unidades de obra (sección opcional «UnidadesObra» de config.xml).</summary>
    public class WorkUnitSettings
    {
        public WorkUnitAssignOptions Assign { get; set; } = new WorkUnitAssignOptions();
        public WorkUnitReportOptions Report { get; set; } = new WorkUnitReportOptions();
        public WorkUnitConsumptionOptions Consumption { get; set; } = new WorkUnitConsumptionOptions();
        public WorkUnitBudgetOptions Budget { get; set; } = new WorkUnitBudgetOptions();
    }
}
