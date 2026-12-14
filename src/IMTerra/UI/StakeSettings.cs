using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Bases de replanteo y replanteo por eje, por PK y por puntos (spec 027a). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa
    // (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Replanteo (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoReplanteo
    {
        [Description("Polar: azimut y distancia desde la base estación")] Polar,
        [Description("Bisección según coordenadas: azimut y distancia desde la estación y desde la referencia")] Biseccion,
        [Description("Bisección por cero recíproco: ángulos medidos desde la dirección a la otra base")] CeroReciproco
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum UnidadAzimut
    {
        [Description("Gon (gradianes centesimales), como el programa de referencia")] Gon,
        [Description("Grados decimales")] Grados
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum LadoReplanteo
    {
        [Description("Izquierda del sentido del eje")] Izquierda,
        [Description("Derecha del sentido del eje")] Derecha,
        [Description("Ambos lados: primero la izquierda y luego la derecha")] Ambos
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum FuentePuntos
    {
        [Description("Todos los puntos del dibujo")] Dibujo,
        [Description("Designar puntos en el dibujo")] Designar,
        [Description("Fichero de puntos (num x y z)")] Fichero
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TipoCotaBase
    {
        [Description("Absoluta: la cota pasa a ser el valor")] Absoluta,
        [Description("Relativa: el valor se suma a la cota")] Relativa
    }

    /// <summary>Selector de un fichero de bases .BSE existente.</summary>
    public class BseOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Bases de replanteo (*.bse)|*.bse|Todos los ficheros|*.*", Title = "Fichero de bases" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero de bases .BSE de salida.</summary>
    public class BseSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Bases de replanteo (*.bse)|*.bse", Title = "Guardar las bases", DefaultExt = "bse", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero de PK y desplazamientos .PKD existente.</summary>
    public class PkdOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "PK y desplazamientos (*.pkd)|*.pkd|Todos los ficheros|*.*", Title = "Fichero de PK y desplazamientos" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector del fichero de salida del replanteo: texto (.txt), CSV (.csv) o fichero de puntos (.pun).</summary>
    public class StakeSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Texto (*.txt)|*.txt|CSV (*.csv)|*.csv|Fichero de puntos (*.pun)|*.pun", Title = "Guardar el listado", DefaultExt = "txt", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Qué base y qué método se usan en un replanteo y dónde se guarda el resultado (común a los cuatro replanteos).</summary>
    public class StakeBasesOptions
    {
        [Category("1. Bases"), DisplayName("Base estación"), Description("Nombre de la base desde la que se calculan azimut y distancia (bloque BASE del dibujo). Vacío: solo coordenadas.")]
        public string StationName { get; set; } = "";

        [Category("1. Bases"), DisplayName("Base referencia"), Description("Nombre de la base de referencia u orientación (bisección; en polar solo da el azimut y la distancia entre bases).")]
        public string ReferenceName { get; set; } = "";

        [Category("1. Bases"), DisplayName("Método"), Description("Polar usa solo la estación; la bisección usa también la referencia, según coordenadas o por cero recíproco.")]
        public MetodoReplanteo Method { get; set; } = MetodoReplanteo.Polar;

        [Category("4. Resultado"), DisplayName("Unidad del azimut"), Description("Gon (gradianes centesimales, desde el norte en sentido horario, como el programa de referencia) o grados decimales.")]
        public UnidadAzimut Unit { get; set; } = UnidadAzimut.Gon;

        [Category("4. Resultado"), DisplayName("Fichero de salida"), Description("Texto (.txt) con las columnas de el programa de referencia, CSV (.csv) o fichero de puntos (.pun) según la extensión. Vacío: solo se muestra el listado.")]
        [Editor(typeof(StakeSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Replanteo de puntos del eje (ITREPEJE).</summary>
    public class StakeAxisCadOptions : StakeBasesOptions
    {
        [Category("2. Eje"), DisplayName("Fichero de eje"), Description("Eje (.EJE) o segmento (.ITSEG) del que se toman los puntos. Vacío: se pide designar la polilínea del eje en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("3. Puntos"), DisplayName("P.K. inicial"), Description("P.K. del primer punto (m). 0 o menos: el inicio del eje.")]
        public double PkStart { get; set; } = 0;

        [Category("3. Puntos"), DisplayName("P.K. final"), Description("P.K. del último punto (m). 0: el final del eje.")]
        public double PkEnd { get; set; } = 0;

        [Category("3. Puntos"), DisplayName("Intervalo (m)"), Description("Separación entre P.K. desde el inicial; el P.K. final se añade siempre.")]
        [Limits(0.001, 100000)]
        public double Interval { get; set; } = 10;

        [Category("3. Puntos"), DisplayName("Desplazamiento (m)"), Description("Distancia al eje en valor absoluto; el lado se elige abajo.")]
        [Limits(0, 100000)]
        public double Offset { get; set; } = 0;

        [Category("3. Puntos"), DisplayName("Lado"), Description("Izquierda, derecha (por defecto, como el programa de referencia) o ambos lados.")]
        public LadoReplanteo Side { get; set; } = LadoReplanteo.Derecha;

        [Category("3. Puntos"), DisplayName("Puntos singulares"), Description("Añade el inicio de cada elemento del eje, marcado con * (no se funde con el P.K. de intervalo que coincida).")]
        public bool Singular { get; set; } = false;
    }

    /// <summary>Puntos por PK y desplazamiento (ITREPPKDESP).</summary>
    public class StakePkDespCadOptions
    {
        [Category("1. Eje"), DisplayName("Fichero de eje"), Description("Eje (.EJE) o segmento (.ITSEG). Vacío: se pide designar la polilínea del eje en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("2. PK y desplazamientos"), DisplayName("Fichero .PKD"), Description("Fichero con dos columnas, PK y desplazamiento (negativo a la izquierda). Si se indica, se suma a las parejas de abajo.")]
        [Editor(typeof(PkdOpenEditor), typeof(UITypeEditor))]
        public string PkdFile { get; set; } = "";

        [Category("2. PK y desplazamientos"), DisplayName("Parejas"), Description("Parejas «PK desplazamiento» separadas por «;», por ejemplo: 100 -5; 110.5 3.")]
        public string Pairs { get; set; } = "";

        [Category("3. Resultado"), DisplayName("Unidad del azimut"), Description("Azimut de la perpendicular del punto al eje: gon (como el programa de referencia) o grados decimales.")]
        public UnidadAzimut Unit { get; set; } = UnidadAzimut.Gon;

        [Category("3. Resultado"), DisplayName("Fichero de salida"), Description("Listado completo (.txt), CSV (.csv) o fichero de puntos (.pun) según la extensión. Vacío: solo se muestra el listado.")]
        [Editor(typeof(StakeSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Replanteo de puntos (ITREPPUNTOS).</summary>
    public class StakePointsCadOptions : StakeBasesOptions
    {
        [Category("2. Puntos"), DisplayName("Origen de los puntos"), Description("Todos los puntos del dibujo, los que se designen o un fichero de puntos.")]
        public FuentePuntos Source { get; set; } = FuentePuntos.Dibujo;

        [Category("2. Puntos"), DisplayName("Fichero de puntos"), Description("Fichero num x y z (solo con el origen «Fichero»).")]
        [Editor(typeof(PointsOpenEditor), typeof(UITypeEditor))]
        public string PointsFile { get; set; } = "";
    }

    /// <summary>Replanteo de puntos con respecto a un eje (ITREPPUNTOSEJE).</summary>
    public class StakePointsAxisCadOptions : StakePointsCadOptions
    {
        [Category("2. Puntos"), DisplayName("Fichero de eje"), Description("Eje (.EJE) o segmento (.ITSEG). Vacío: se pide designar la polilínea del eje en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";
    }

    /// <summary>Crear bases a partir de un eje (ITBASEEJE).</summary>
    public class BaseAxisCadOptions
    {
        [Category("1. Eje"), DisplayName("Fichero de eje"), Description("Eje (.EJE) o segmento (.ITSEG). Vacío: se pide designar la polilínea del eje en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("2. Bases"), DisplayName("Número de la base inicial"), Description("Las bases se llaman BR1, BR2… desde este número.")]
        [Limits(0, 999999)]
        public int FirstNumber { get; set; } = 1;

        [Category("2. Bases"), DisplayName("Desplazamiento (m)"), Description("Distancia al eje de las bases: negativo a la izquierda, positivo a la derecha.")]
        public double Offset { get; set; } = 0;

        [Category("2. Bases"), DisplayName("PK y cotas"), Description("Parejas «PK cota» separadas por «;», por ejemplo: 100 50; 250.5 52.3. Una base por pareja.")]
        public string PkZ { get; set; } = "";
    }

    /// <summary>Importar o exportar bases (ITBASEIMPORTAR, ITBASEEXPORTAR).</summary>
    public class BaseFileCadOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero de bases"), Description("Fichero .BSE de el programa de referencia: una línea por base con nombre, X, Y, Z, anamorfosis y código.")]
        [Editor(typeof(BseOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }

    /// <summary>Cambiar la cota de las bases (ITBASECOTA).</summary>
    public class BaseCotaCadOptions
    {
        [Category("1. Cota"), DisplayName("Valor (m)"), Description("Nueva cota (absoluta) o incremento (relativa).")]
        public double Value { get; set; } = 0;

        [Category("1. Cota"), DisplayName("Tipo"), Description("Absoluta: la cota pasa a ser el valor. Relativa: el valor se suma a la cota.")]
        public TipoCotaBase Kind { get; set; } = TipoCotaBase.Absoluta;
    }

    /// <summary>Editar una base (ITBASEEDITAR).</summary>
    public class BaseEditCadOptions
    {
        [Category("1. Base"), DisplayName("Nombre"), Description("Hasta 8 letras o números, sin espacios ni signos.")]
        public string Name { get; set; } = "";

        [Category("1. Base"), DisplayName("X"), Description("Coordenada X (m).")]
        public double X { get; set; }

        [Category("1. Base"), DisplayName("Y"), Description("Coordenada Y (m).")]
        public double Y { get; set; }

        [Category("1. Base"), DisplayName("Cota"), Description("Cota Z (m).")]
        public double Z { get; set; }

        [Category("1. Base"), DisplayName("Anamorfosis"), Description("Escala de representación de la base (1 = tamaño normal).")]
        [Limits(0.0001, 1000)]
        public double Scale { get; set; } = 1;

        [Category("1. Base"), DisplayName("Código"), Description("Hasta 14 caracteres.")]
        public string Code { get; set; } = "";
    }

    /// <summary>Cómo se dibujan las bases (capa, 3D y decimales de la cota); sección de ajustes de las bases.</summary>
    public class StakeDrawOptions
    {
        [Category("1. Dibujo"), DisplayName("Capa de bases"), Description("Capa de los bloques BASE (TOPO-BASES en el programa de referencia).")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string Layer { get; set; } = "TOPO-BASES";

        [Category("1. Dibujo"), DisplayName("Dibujar en 3D"), Description("Inserta el bloque a la cota de la base; si no, a cota 0 y la cota solo en el atributo.")]
        public bool Draw3D { get; set; } = true;

        [Category("1. Dibujo"), DisplayName("Decimales de la cota"), Description("Decimales de la cota que rotula la base (2 en el programa de referencia).")]
        [Limits(0, 6)]
        public int DecimalsZ { get; set; } = 2;
    }

    /// <summary>Opciones de los comandos de replanteo (sección opcional «Replanteo» de config.xml).</summary>
    public class StakeSettings
    {
        public StakeDrawOptions Draw { get; set; } = new StakeDrawOptions();
        public StakeAxisCadOptions Axis { get; set; } = new StakeAxisCadOptions();
        public StakePkDespCadOptions PkDesp { get; set; } = new StakePkDespCadOptions();
        public StakePointsCadOptions Points { get; set; } = new StakePointsCadOptions();
        public StakePointsAxisCadOptions PointsAxis { get; set; } = new StakePointsAxisCadOptions();
        public BaseAxisCadOptions BaseAxis { get; set; } = new BaseAxisCadOptions();
        public BaseFileCadOptions BaseFile { get; set; } = new BaseFileCadOptions();
        public BaseCotaCadOptions BaseCota { get; set; } = new BaseCotaCadOptions();
        /// <summary>Listados de segmento y de transversales (spec 027b).</summary>
        public SegmentStakeCadOptions SegmentList { get; set; } = new SegmentStakeCadOptions();
        public TraStakeCadOptions Transversal { get; set; } = new TraStakeCadOptions();
    }
}
