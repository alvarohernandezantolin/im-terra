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

    /// <summary>Opciones de los comandos de intersecciones (sección opcional «Enlaces» de config.xml).</summary>
    public class JunctionSettings
    {
        public JunctionCreateOptions Create { get; set; } = new JunctionCreateOptions();
        public JunctionGradeOptions Grade { get; set; } = new JunctionGradeOptions();
    }
}
