using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Diagrama de masas (spec 044): opciones de ITMASAS. Se muestran en un diálogo con vista previa (Previews.For) y se guardan en
    // %APPDATA%\IMTerra\config.xml dentro de AppSettings.Masas (sección opcional). Los vertederos, acopios, costes y movimientos van en el .DMS.

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MasasOrigen
    {
        [Description("Volúmenes entre dos .TRA con los mismos P.K. (terreno inicial y final), como «Diagrama de Masas» por Transversales de el programa de referencia")] DosTra,
        [Description("Volúmenes del segmento con los ajustes de ITSEGCUBICAR (sin desglose por capas geológicas)")] Segmento
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MasasTipo
    {
        [Description("Volumen por tramo (no acumulado): una polilínea de desmonte y otra de terraplén en negativo")] Lineal,
        [Description("Diagrama rectangular: un bloque por tramo de signo constante, con su texto y alto = volumen ÷ ancho")] Acumulado
    }

    /// <summary>Selector del fichero .DMS (existente o nuevo).</summary>
    public class DmsFileEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Diagrama de masas (*.dms)|*.dms|Todos los ficheros|*.*", Title = "Fichero de diagrama de masas", DefaultExt = "dms", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Diagrama de masas (ITMASAS): calcular, dibujar y gestionar vertederos, acopios, costes y movimientos.</summary>
    public class MassCadOptions
    {
        [Category("1. Datos"), DisplayName("Origen de los volúmenes"), Description("Dos .TRA (terreno inicial y final con los mismos P.K.) o el segmento definido para ITSEGCUBICAR.")]
        public MasasOrigen Source { get; set; } = MasasOrigen.DosTra;

        [Category("1. Datos"), DisplayName("Primer .TRA (terreno inicial)"), Description("Perfiles del terreno de partida.")]
        [EnabledIf(nameof(Source), MasasOrigen.DosTra), Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string FirstFile { get; set; } = "";

        [Category("1. Datos"), DisplayName("Segundo .TRA (terreno final)"), Description("Perfiles del terreno final o del proyecto, con los mismos P.K.")]
        [EnabledIf(nameof(Source), MasasOrigen.DosTra), Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SecondFile { get; set; } = "";

        [Category("1. Datos"), DisplayName("Eje (.EJE)"), Description("Opcional. Con el eje se pueden designar en el dibujo la posición de los vertederos y acopios (P.K. y distancia al eje).")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Datos"), DisplayName("Factor de desmonte"), Description("Esponjamiento: multiplica el volumen de desmonte de cada tramo. el programa de referencia usa 1,1 (no está en su cuadro); 1,0 por defecto.")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("1. Datos"), DisplayName("Factor de terraplén"), Description("Compactación: multiplica el volumen de terraplén de cada tramo. el programa de referencia usa 0,9 (no está en su cuadro); 1,0 por defecto.")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;

        [Category("2. Fichero .DMS"), DisplayName("Fichero .DMS"), Description("Donde se guarda el diagrama (tramos, vertederos, acopios, costes y movimientos). Es de texto, propio de IM-Terra; de un .DMS de el programa de referencia se leen los perfiles y los vertederos (mejor esfuerzo). Vacío = no se guarda.")]
        [Editor(typeof(DmsFileEditor), typeof(UITypeEditor))]
        public string DmsFile { get; set; } = "";

        [Category("2. Fichero .DMS"), DisplayName("Abrir el .DMS existente"), Description("Marcado: no se calcula; se abre el .DMS indicado (con sus vertederos, acopios, costes y movimientos). Desmarcado: se calcula y se sobrescribe.")]
        public bool OpenExisting { get; set; } = false;

        [Category("3. Dibujo"), DisplayName("Tipo de diagrama"), Description("Lineal (curva de volumen por tramo) o Acumulado (bloques rectangulares D1, T1…), como el cuadro «Dibujar» de el programa de referencia.")]
        public MasasTipo Diagram { get; set; } = MasasTipo.Lineal;

        [Category("3. Dibujo"), DisplayName("P.K. inicial"), Description("Origen de los ejes. 0 = el primero del diagrama.")]
        public double PkStart { get; set; } = 0;

        [Category("3. Dibujo"), DisplayName("P.K. final"), Description("Fin de los ejes. 0 = el último del diagrama.")]
        public double PkEnd { get; set; } = 0;

        [Category("3. Dibujo"), DisplayName("Intervalo horizontal"), Description("Distancia entre marcas de P.K. (m); 20 como el programa de referencia.")]
        [Limits(0.001, 1000000)]
        public double HInterval { get; set; } = 20;

        [Category("3. Dibujo"), DisplayName("Intervalo vertical"), Description("Distancia entre marcas de volumen (m³); 500 como el programa de referencia.")]
        [Limits(0.001, 100000000)]
        public double VInterval { get; set; } = 500;

        [Category("3. Dibujo"), DisplayName("Escala horizontal"), Description("1000 = una unidad de dibujo por metro de P.K. Otra escala multiplica por 1000 ÷ escala (no observado en el programa de referencia).")]
        [Limits(0.001, 100000000)]
        public double HScale { get; set; } = 1000;

        [Category("3. Dibujo"), DisplayName("Escala vertical"), Description("1000 = una unidad de dibujo por m³. Otra escala multiplica por 1000 ÷ escala (no observado en el programa de referencia).")]
        [Limits(0.001, 100000000)]
        public double VScale { get; set; } = 1000;

        [Category("3. Dibujo"), DisplayName("Separadores horizontales"), Description("Una línea a lo largo de todo el diagrama en cada marca de volumen.")]
        public bool HSeparators { get; set; } = true;

        [Category("3. Dibujo"), DisplayName("Separadores verticales"), Description("Una línea a lo largo de todo el diagrama en cada marca de P.K.")]
        public bool VSeparators { get; set; } = false;

        [Category("3. Dibujo"), DisplayName("Altura de texto"), Description("Altura de los textos de los bloques; las marcas y los rótulos de los ejes se escalan con ella.")]
        [Limits(0.01, 100000)]
        public double TextHeight { get; set; } = 10;

        [Category("4. Después"), DisplayName("Abrir los movimientos de tierras"), Description("Tras dibujar, abre el listado de movimientos para asignar vertederos, acopios y compensaciones y ver su coste.")]
        public bool OpenMovements { get; set; } = true;

        public MassOptions ToCore() { return new MassOptions { CutFactor = CutFactor, FillFactor = FillFactor }; }

        /// <summary>Opciones del dibujo del núcleo con el intervalo de P.K. ya resuelto (0 = el del diagrama).</summary>
        public MassDrawOptions ToDraw(double pkMin, double pkMax, double ox, double oy)
        {
            return new MassDrawOptions
            {
                Type = Diagram == MasasTipo.Lineal ? MassDiagram.Curve : MassDiagram.Blocks, HInterval = HInterval, VInterval = VInterval, HScale = HScale, VScale = VScale,
                HSeparators = HSeparators, VSeparators = VSeparators, TextHeight = TextHeight,
                PkStart = PkStart == 0 ? pkMin : PkStart, PkEnd = PkEnd == 0 ? pkMax : PkEnd, OriginX = ox, OriginY = oy
            };
        }
    }

    public class MassSettings
    {
        public MassCadOptions Options { get; set; } = new MassCadOptions();
    }
}
