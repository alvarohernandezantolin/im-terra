using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de las plataformas y taludes (spec 007). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa (Previews.For)
    // y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Sections (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum NivelSeccion
    {
        [Description("Firme: la plataforma a la cota de la rasante (terreno modificado «Firme»)")] Firme,
        [Description("Tierra: la subrasante, bajo el firme (terreno modificado «Tierra»)")] Tierra
    }

    /// <summary>Selector de un fichero .PER existente.</summary>
    public class PerOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Peralte de REF (*.per)|*.per|Todos los ficheros|*.*", Title = "Fichero de peralte" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .SOB existente.</summary>
    public class SobOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Sobreancho de REF (*.sob)|*.sob|Todos los ficheros|*.*", Title = "Fichero de sobreancho" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .TRA de salida.</summary>
    public class TraSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Perfiles transversales de REF (*.tra)|*.tra", Title = "Guardar los perfiles transversales", DefaultExt = "tra", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Datos comunes de todos los comandos de secciones: sección tipo, peralte y sobreancho, intervalo y nivel.</summary>
    public class SectionBaseOptions
    {
        [Category("0. Segmento"), DisplayName("Segmento (.ITSEG)"), Description("Opcional (spec 032a). Si se indica, la sección tipo, el peralte y el sobreancho se toman de los componentes del segmento que los tengan (.ITSEC, .PER y .SOB) en lugar de los datos de abajo; los que el segmento no tenga se siguen tomando de abajo.")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("1. Sección tipo"), DisplayName("Vectores a la izquierda"), Description("Del eje hacia fuera, separados por «;»: «tipo anchura pendiente [P]». Tipo C carril, A arcén, B berma; pendiente en % (−2 baja un 2 % hacia fuera); P si toma el peralte del .PER. Ejemplo de Solera: «C 2 -2 P; A 0.5 -2 P; B 0.25 -4».")]
        public string LeftVectors { get; set; } = "C 2 -2 P; A 0.5 -2 P; B 0.25 -4";

        [Category("1. Sección tipo"), DisplayName("Vectores a la derecha"), Description("Igual que a la izquierda.")]
        public string RightVectors { get; set; } = "C 2 -2 P; A 0.5 -2 P; B 0.25 -4";

        [Category("1. Sección tipo"), DisplayName("Espesor del firme (m)"), Description("Espesor del firme bajo la rasante; la subrasante queda a esa profundidad en el eje.")]
        [Limits(0, 10)]
        public double FirmThickness { get; set; } = 0.4;

        [Category("1. Sección tipo"), DisplayName("Pendiente de la subrasante (%)"), Description("Pendiente transversal de la subrasante, hacia fuera; sube o baja como el peralte de cada lado.")]
        [Limits(0, 50)]
        public double SubgradePercent { get; set; } = 4;

        [Category("1. Sección tipo"), DisplayName("Talud del firme (x/y)"), Description("Metros horizontales por metro vertical del talud del firme, desde el borde de la plataforma hasta el pie de firme.")]
        [Limits(0.01, 100)]
        public double FirmRatio { get; set; } = 1.5;

        [Category("1. Sección tipo"), DisplayName("Taludes de desmonte"), Description("Filas «altura:talud» separadas por «;»: desde esa altura de desmonte (m) rige ese talud x/y. Debe empezar en 0. Ejemplo: «0:0.5; 3:1». Los valores por defecto son los del ejemplo Solera, no una norma.")]
        public string CutSlopes { get; set; } = "0:0.5";

        [Category("1. Sección tipo"), DisplayName("Taludes de terraplén"), Description("Igual que el desmonte, para el terraplén.")]
        public string FillSlopes { get; set; } = "0:0.6666667";

        [Category("1. Sección tipo"), DisplayName("Distancia máxima del talud (m)"), Description("Si el talud no corta el terreno a menos de esta distancia del pie, se avisa y se cierra la sección.")]
        [Limits(1, 10000)]
        public double MaxDistance { get; set; } = 60;

        [Category("1b. Cuneta, geología y muro"), DisplayName("Cuneta izquierda"), Description("Solo en desmonte, desde el pie de firme hacia fuera: vértices «dx:dz» separados por «;» (dx hacia fuera y creciente, dz el desnivel con el pie). Ejemplo: «0.8:-0.5; 1.8:0.1». Vacío: sin cuneta. El talud arranca de su borde exterior.")]
        public string DitchLeft { get; set; } = "";

        [Category("1b. Cuneta, geología y muro"), DisplayName("Cuneta derecha"), Description("Igual que la izquierda, para el lado derecho.")]
        public string DitchRight { get; set; } = "";

        [Category("1b. Cuneta, geología y muro"), DisplayName("Espesor de tierra (m)"), Description("Geología: espesor de tierra desde el terreno hacia abajo en el desmonte. Con tierra y tránsito a 0 todo el desmonte es roca.")]
        [Limits(0, 1000)]
        public double EarthThickness { get; set; } = 0;

        [Category("1b. Cuneta, geología y muro"), DisplayName("Espesor de tránsito (m)"), Description("Geología: espesor de tránsito bajo la tierra; el resto del desmonte es roca.")]
        [Limits(0, 1000)]
        public double TransitThickness { get; set; } = 0;

        [Category("1b. Cuneta, geología y muro"), DisplayName("Espesor de tierra vegetal (m)"), Description("Espesor de tierra vegetal del desbroce; el listado de áreas da espesor × anchura de la huella de la sección.")]
        [Limits(0, 1000)]
        public double TopsoilThickness { get; set; } = 0;

        [Category("1b. Cuneta, geología y muro"), DisplayName("Altura de muro izquierdo (m)"), Description("Solo dato para las mediciones (longitud del muro); 0: sin muro.")]
        [Limits(0, 1000)]
        public double WallLeft { get; set; } = 0;

        [Category("1b. Cuneta, geología y muro"), DisplayName("Altura de muro derecho (m)"), Description("Igual que el izquierdo, para el lado derecho.")]
        [Limits(0, 1000)]
        public double WallRight { get; set; } = 0;

        [Category("2. Peralte y sobreancho"), DisplayName("Fichero de peralte (.PER)"), Description("Peralte por PK y lado, interpolado linealmente. Vacío: bombeo fijo. Pasado el último PK del fichero la plataforma queda plana (como en el programa de referencia).")]
        [Editor(typeof(PerOpenEditor), typeof(UITypeEditor))]
        public string PerFile { get; set; } = "";

        [Category("2. Peralte y sobreancho"), DisplayName("Fichero de sobreancho (.SOB)"), Description("Sobreancho por PK y lado, que se suma al último carril. Vacío: sin sobreancho.")]
        [Editor(typeof(SobOpenEditor), typeof(UITypeEditor))]
        public string SobFile { get; set; } = "";

        [Category("2. Peralte y sobreancho"), DisplayName("Bombeo (%)"), Description("Pendiente de los vectores peraltables si no hay fichero de peralte (−2 baja un 2 % hacia fuera).")]
        [Limits(-50, 50)]
        public double Bombeo { get; set; } = -2;

        [Category("3. Secciones"), DisplayName("Intervalo (m)"), Description("Una sección cada tantos metros, más los inicios de elemento del eje y el final.")]
        [Limits(0.1, 100000)]
        public double Interval { get; set; } = 5;

        [Category("3. Secciones"), DisplayName("Nivel"), Description("Firme: plataforma a la cota de rasante. Tierra: la subrasante.")]
        public NivelSeccion Level { get; set; } = NivelSeccion.Firme;

        /// <summary>Sección tipo de los textos; <see cref="ArgumentException"/> o <see cref="FormatException"/> si no son válidos.</summary>
        public TypicalSection BuildSection()
        {
            return SectionText.ApplyExtras(SectionText.Build(LeftVectors, RightVectors, FirmThickness, SubgradePercent, FirmRatio, CutSlopes, FillSlopes, MaxDistance), DitchLeft, DitchRight, EarthThickness, TransitThickness, TopsoilThickness, WallLeft, WallRight);
        }
    }

    /// <summary>Líneas de la plataforma y los taludes en planta (ITSECPLANTA).</summary>
    public class SectionPlanOptions : SectionBaseOptions
    {
        [Category("4. Resultado"), DisplayName("Prefijo de capa"), Description("Cada código va a su capa: prefijo + «-» + código + «-I»/«-D»/«-E» (izquierda, derecha, eje).")]
        public string LayerPrefix { get; set; } = "ITCP-SEC";
    }

    /// <summary>Dibujar las secciones transversales del terreno y del proyecto (ITSECDIBUJAR).</summary>
    public class SectionDrawOptions : SectionBaseOptions
    {
        [Category("4. Resultado"), DisplayName("Secciones por fila"), Description("Número de secciones dibujadas en cada fila de la hoja.")]
        [Limits(1, 50)]
        public int Columns { get; set; } = 5;

        [Category("4. Resultado"), DisplayName("Separación (m)"), Description("Separación entre secciones, en horizontal y en vertical.")]
        [Limits(1, 10000)]
        public double Spacing { get; set; } = 80;

        [Category("4. Resultado"), DisplayName("Altura de texto (m)"), Description("Altura de los rótulos de PK.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 2;

        [Category("4. Resultado"), DisplayName("Capa de las secciones"), Description("Capa de las polilíneas del proyecto; el terreno va a la capa con el sufijo «-TERRENO».")]
        public string Layer { get; set; } = "ITCP-SEC-DIBUJO";
    }

    /// <summary>Superficie de proyecto como caras 3D (ITSECSUPERFICIE).</summary>
    public class SectionSurfaceOptions : SectionBaseOptions
    {
        [Category("4. Resultado"), DisplayName("Capa de las caras"), Description("Capa de las caras 3D de la superficie de proyecto.")]
        public string Layer { get; set; } = "ITCP-SEC-SUPERFICIE";
    }

    /// <summary>Exportar el terreno modificado a un .TRA de el programa de referencia (ITSECEXPORTAR).</summary>
    public class SectionExportOptions : SectionBaseOptions
    {
        [Category("4. Resultado"), DisplayName("Fichero .TRA"), Description("Fichero de perfiles transversales de salida: PK, desplazamiento, cota y código de cada punto.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el fichero existe, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Opciones de los comandos de secciones (sección opcional <c>Sections</c> de config.xml).</summary>
    public class RoadSectionSettings
    {
        public SectionPlanOptions Plan { get; set; } = new SectionPlanOptions();
        public SectionDrawOptions Draw { get; set; } = new SectionDrawOptions();
        public SectionSurfaceOptions Surface { get; set; } = new SectionSurfaceOptions();
        public SectionExportOptions Export { get; set; } = new SectionExportOptions();
    }
}
