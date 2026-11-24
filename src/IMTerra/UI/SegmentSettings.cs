using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones del segmento de vial propio (spec 032a). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa
    // (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Segmentos (sección opcional).

    /// <summary>Selector de un fichero .ITSEG existente.</summary>
    public class ItsegOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Segmento de IM-Terra (*.itseg)|*.itseg", Title = "Segmento" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .ITSEG de salida.</summary>
    public class ItsegSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Segmento de IM-Terra (*.itseg)|*.itseg", Title = "Guardar el segmento", DefaultExt = "itseg", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .LON existente.</summary>
    public class LonOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Longitudinal de REF (*.lon)|*.lon|Todos los ficheros|*.*", Title = "Longitudinal" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .TRA existente.</summary>
    public class TraOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Perfiles transversales de REF (*.tra)|*.tra|Todos los ficheros|*.*", Title = "Transversales" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .ITSEC (sección tipo) existente.</summary>
    public class ItsecOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Sección tipo de IM-Terra (*.itsec)|*.itsec", Title = "Sección tipo" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Definir un segmento (ITSEGDEFINIR): reúne los ficheros de un vial en un .ITSEG con rutas relativas.</summary>
    public class SegmentDefineOptions
    {
        [Category("1. Segmento"), DisplayName("Fichero .ITSEG"), Description("Fichero del segmento que se crea. Su nombre (sin extensión) es el nombre del segmento y su carpeta es la base de las rutas relativas.")]
        [Editor(typeof(ItsegSaveEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("1. Segmento"), DisplayName("Automático"), Description("Toma de la carpeta del segmento los ficheros con el mismo nombre: .EJE, .LON, .TRA, .RAS, .PER, .SOB y .ITSEC. Los ficheros indicados abajo sustituyen a los automáticos.")]
        public bool Automatic { get; set; } = true;

        [Category("1. Segmento"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el .ITSEG existe, no se escribe.")]
        public bool Overwrite { get; set; } = false;

        [Category("2. Componentes"), DisplayName("Eje (.EJE)"), Description("Obligatorio (con Automático se busca nombre.EJE).")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("2. Componentes"), DisplayName("Longitudinal (.LON)"), Description("Obligatorio (con Automático se busca nombre.LON).")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string ProfileFile { get; set; } = "";

        [Category("2. Componentes"), DisplayName("Transversales (.TRA)"), Description("Opcional.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string CrossFile { get; set; } = "";

        [Category("2. Componentes"), DisplayName("Rasante (.RAS)"), Description("Opcional; sin rasante no se pueden generar las cotas del proyecto.")]
        [Editor(typeof(RasOpenEditor), typeof(UITypeEditor))]
        public string GradeFile { get; set; } = "";

        [Category("2. Componentes"), DisplayName("Peraltes (.PER)"), Description("Opcional.")]
        [Editor(typeof(PerOpenEditor), typeof(UITypeEditor))]
        public string PeralFile { get; set; } = "";

        [Category("2. Componentes"), DisplayName("Sobreanchos (.SOB)"), Description("Opcional.")]
        [Editor(typeof(SobOpenEditor), typeof(UITypeEditor))]
        public string WideningFile { get; set; } = "";

        [Category("2. Componentes"), DisplayName("Sección tipo (.ITSEC)"), Description("Opcional; sin ella los comandos de secciones usan la sección de su configuración.")]
        [Editor(typeof(ItsecOpenEditor), typeof(UITypeEditor))]
        public string SectionFile { get; set; } = "";
    }

    /// <summary>Informe de un segmento por rango de PK (ITSEGINFORME).</summary>
    public class SegmentReportCadOptions
    {
        [Category("1. Segmento"), DisplayName("Fichero .ITSEG"), Description("Segmento que se informa.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("2. Rango"), DisplayName("PK inicial"), Description("Primer PK del informe (m).")]
        public double PkStart { get; set; } = 0;

        [Category("2. Rango"), DisplayName("PK final (0 = hasta el final)"), Description("Último PK del informe (m); con 0 se llega hasta el final del eje.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. Rango"), DisplayName("Intervalo (m)"), Description("Una fila cada tantos metros; 0 = solo los puntos singulares.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 10;

        [Category("2. Rango"), DisplayName("Puntos singulares"), Description("Añade los vértices del eje, de la rasante, del peralte y del sobreancho.")]
        public bool Singular { get; set; } = true;

        [Category("3. Resultado"), DisplayName("Fichero de salida"), Description("Si se indica, escribe el informe: CSV (separado por «;») si termina en .csv, texto si no. Vacío: solo se resume en la línea de comandos.")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Verificar un segmento (ITSEGVERIFICAR).</summary>
    public class SegmentVerifyCadOptions
    {
        [Category("1. Segmento"), DisplayName("Fichero .ITSEG"), Description("Segmento que se verifica: componentes ausentes, ilegibles u obsoletos y tramos de PK que no cubren el eje.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";
    }

    /// <summary>Opciones de los comandos de segmentos (sección opcional «Segmentos» de config.xml).</summary>
    public class SegmentSettings
    {
        public SegmentDefineOptions Define { get; set; } = new SegmentDefineOptions();
        public SegmentReportCadOptions Report { get; set; } = new SegmentReportCadOptions();
        public SegmentVerifyCadOptions Verify { get; set; } = new SegmentVerifyCadOptions();
    }
}
