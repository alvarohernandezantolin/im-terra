using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de las transformaciones de coordenadas (spec 024). Cada comando tiene su clase de opciones, que se muestra en un diálogo
    // (con vista previa donde procede: Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Transforms (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoTransformacion
    {
        [Description("Traslaciones 2D (1 par)")] Traslaciones2D,
        [Description("Helmert 2D, 4 parámetros (2 pares)")] Helmert2D,
        [Description("Afín 2D, 6 parámetros (3 pares)")] Afin2D,
        [Description("Proyectiva 2D, 8 parámetros (4 pares)")] Proyectiva2D,
        [Description("Traslaciones 3D (1 par)")] Traslaciones3D,
        [Description("Helmert 3D, 7 parámetros (3 pares 3D)")] Helmert3D,
        [Description("Helmert 2D + desplazamiento vertical")] Helmert2DVertical,
        [Description("Helmert 2D + desplazamiento vertical y pendientes")] Helmert2DPendientes
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenTransformacion
    {
        [Description("Pares de dos ficheros de puntos")] Ficheros,
        [Description("Pares designados en el dibujo")] Dibujo,
        [Description("Parámetros escritos a mano")] Parametros,
        [Description("Abrir un fichero .NTR")] AbrirNtr
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ElementosTransformar
    {
        [Description("Dibujo completo")] DibujoCompleto,
        [Description("Capas elegidas")] Capas,
        [Description("Entidades designadas")] Entidades
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenFactorEscala { [Description("Factor escrito a mano")] Manual, [Description("UTM: factor según la distancia al meridiano central")] UTM }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenHomotecia { [Description("Centroide de lo seleccionado")] Centroide, [Description("Coordenadas")] Coordenadas, [Description("Designar un punto en pantalla")] Designar }

    /// <summary>Selector de un fichero .NTR existente.</summary>
    public class NtrOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Transformación de coordenadas (*.ntr)|*.ntr|Todos los ficheros|*.*", Title = "Fichero de transformación" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .NTR de salida.</summary>
    public class NtrSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Transformación de coordenadas (*.ntr)|*.ntr", Title = "Guardar la transformación", DefaultExt = "ntr", OverwritePrompt = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero de puntos existente.</summary>
    public class PointFileOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Ficheros de puntos (*.pun;*.txt;*.csv)|*.pun;*.txt;*.csv|Todos los ficheros|*.*", Title = "Fichero de puntos" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero de puntos de salida (.TXT o .PUN).</summary>
    public class PointFileSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Puntos (*.txt;*.pun)|*.txt;*.pun", Title = "Fichero de puntos de salida", DefaultExt = "txt", OverwritePrompt = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector del informe de la transformación (.HTM o .TXT).</summary>
    public class ReportSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Informe HTML (*.htm)|*.htm|Informe de texto (*.txt)|*.txt", Title = "Informe de la transformación", DefaultExt = "htm", OverwritePrompt = true })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Sistemas locales (ITTRDEFINIR, RF-1 a RF-5 y RF-8).</summary>
    public class TransformDefineOptions
    {
        [Category("1. Transformación"), DisplayName("Método"), Description("Tipo de transformación y nº mínimo de pares de puntos. Helmert: traslación, giro y escala única; afín: dos escalas y no ortogonalidad; proyectiva: de un plano a otro no paralelo. 3D y 2D+1D añaden la cota.")]
        public MetodoTransformacion Method { get; set; } = MetodoTransformacion.Helmert2D;

        [Category("1. Transformación"), DisplayName("Origen de los datos"), Description("Por puntos: pares de dos ficheros de puntos (se casan por identificador) o designados en el dibujo. También se puede escribir a mano los parámetros o abrir un .NTR ya calculado.")]
        public OrigenTransformacion Source { get; set; } = OrigenTransformacion.Ficheros;

        [Category("2. Pares de puntos"), DisplayName("Fichero origen"), Description("Puntos en el sistema de partida: líneas «número X Y [Z]» con espacio, coma o tabulador.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Ficheros), Editor(typeof(PointFileOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("2. Pares de puntos"), DisplayName("Fichero destino"), Description("Los mismos puntos en el sistema de llegada. Los puntos con el mismo identificador forman un par.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Ficheros), Editor(typeof(PointFileOpenEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";

        [Category("3. Fichero .NTR"), DisplayName("Abrir"), Description("Transformación ya calculada (también por parámetros).")]
        [EnabledIf(nameof(Source), OrigenTransformacion.AbrirNtr), Editor(typeof(NtrOpenEditor), typeof(UITypeEditor))]
        public string OpenFile { get; set; } = "";

        [Category("3. Fichero .NTR"), DisplayName("Guardar como"), Description("Donde se guarda la transformación calculada (vacío = no guardar). Los .NTR de IM-Terra siguen la estructura del manual de el programa de referencia, sin comprobar con los suyos.")]
        [Editor(typeof(NtrSaveEditor), typeof(UITypeEditor))]
        public string SaveFile { get; set; } = "";

        [Category("3. Fichero .NTR"), DisplayName("Informe"), Description("Informe con parámetros, estadísticos y residuos (vacío = no escribirlo): .htm = HTML, .txt = texto.")]
        [Editor(typeof(ReportSaveEditor), typeof(UITypeEditor))]
        public string ReportFile { get; set; } = "";

        [Category("4. Parámetros a mano"), DisplayName("Traslación X (TX)"), Description("Desplazamiento en X.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public double Tx { get; set; } = 0;

        [Category("4. Parámetros a mano"), DisplayName("Traslación Y (TY)"), Description("Desplazamiento en Y.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public double Ty { get; set; } = 0;

        [Category("4. Parámetros a mano"), DisplayName("Traslación Z (TZ)"), Description("Desplazamiento vertical (3D y 2D+1D).")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public double Tz { get; set; } = 0;

        [Category("4. Parámetros a mano"), DisplayName("Escala"), Description("Factor de escala (Helmert, 1 = sin cambio).")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros), Limits(0.000001, 1000000)]
        public double Scale { get; set; } = 1;

        [Category("4. Parámetros a mano"), DisplayName("Giro (°′″)"), Description("Giro del Helmert 2D, antihorario con 0 en el Este: «grados min seg» o grados decimales (-12.5).")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public string Rotation { get; set; } = "0";

        [Category("4. Parámetros a mano"), DisplayName("Giro alrededor de X (RX)"), Description("Helmert 3D: ω, primer giro, en sexagesimal o grados decimales.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public string Rx { get; set; } = "0";

        [Category("4. Parámetros a mano"), DisplayName("Giro alrededor de Y (RY)"), Description("Helmert 3D: φ, segundo giro.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public string Ry { get; set; } = "0";

        [Category("4. Parámetros a mano"), DisplayName("Giro alrededor de Z (RZ)"), Description("Helmert 3D: κ, tercer giro. La matriz es Rx·Ry·Rz.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public string Rz { get; set; } = "0";

        [Category("4. Parámetros a mano"), DisplayName("Pendiente en X (PX)"), Description("2D+1D con pendientes: z' = z + TZ + PX·(x − X0) + PY·(y − Y0).")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public double Px { get; set; } = 0;

        [Category("4. Parámetros a mano"), DisplayName("Pendiente en Y (PY)"), Description("Ver pendiente en X.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public double Py { get; set; } = 0;

        [Category("4. Parámetros a mano"), DisplayName("Origen de pendientes X0"), Description("Coordenada X del punto donde la pendiente no añade cota.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public double X0 { get; set; } = 0;

        [Category("4. Parámetros a mano"), DisplayName("Origen de pendientes Y0"), Description("Coordenada Y del punto donde la pendiente no añade cota.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public double Y0 { get; set; } = 0;

        [Category("5. Parámetros a mano (afín y proyectiva)"), DisplayName("Coeficientes A B C D E F"), Description("Afín: x' = A·x + B·y + C; y' = D·x + E·y + F. Proyectiva: los mismos más A3 y B3 (x' = (A·x + B·y + C)/(A3·x + B3·y + 1)). Seis o ocho números separados por espacios.")]
        [EnabledIf(nameof(Source), OrigenTransformacion.Parametros)]
        public string Coefficients { get; set; } = "1 0 0 0 1 0";
    }

    /// <summary>Transformar puntos (ITTRPUNTOS, RF-9).</summary>
    public class TransformPointsOptions
    {
        [Category("1. Transformación"), DisplayName("Fichero .NTR"), Description("Transformación que se aplica a los puntos.")]
        [Editor(typeof(NtrOpenEditor), typeof(UITypeEditor))]
        public string NtrFile { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Mantener los puntos originales"), Description("No: se transforman los puntos existentes. Sí: se mantienen y se crean puntos nuevos transformados.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool KeepOriginals { get; set; } = false;

        [Category("3. Puntos nuevos"), DisplayName("Prefijo"), Description("Se antepone al número del punto transformado (1 → T.1).")]
        [EnabledIf(nameof(KeepOriginals), true)]
        public string Prefix { get; set; } = "T.";

        [Category("3. Puntos nuevos"), DisplayName("Nivel"), Description("Nivel de los puntos nuevos.")]
        [EnabledIf(nameof(KeepOriginals), true)]
        public NivelPunto Level { get; set; } = NivelPunto.PorDefecto;

        [Category("3. Puntos nuevos"), DisplayName("Código"), Description("Código de los puntos nuevos (vacío = el del punto original).")]
        [EnabledIf(nameof(KeepOriginals), true)]
        public string Code { get; set; } = "";
    }

    /// <summary>Transformar dibujo (ITTRDIBUJO, RF-10).</summary>
    public class TransformDrawingOptions
    {
        [Category("1. Transformación"), DisplayName("Fichero .NTR"), Description("Transformación que se aplica a las entidades.")]
        [Editor(typeof(NtrOpenEditor), typeof(UITypeEditor))]
        public string NtrFile { get; set; } = "";

        [Category("2. Elementos"), DisplayName("Elementos a convertir"), Description("Todo el espacio modelo, las entidades de unas capas o las que designe en pantalla.")]
        public ElementosTransformar Scope { get; set; } = ElementosTransformar.DibujoCompleto;

        [Category("2. Elementos"), DisplayName("Capas"), Description("Capas cuyas entidades se transforman (separadas por comas).")]
        [EnabledIf(nameof(Scope), ElementosTransformar.Capas), Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("3. No convertidas"), DisplayName("Cambiar de capa las no convertidas"), Description("Las entidades que no se pueden transformar con este método (círculos, textos y bloques con una transformación que no es semejanza) pasan a una capa con el prefijo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool MoveUnconverted { get; set; } = true;

        [Category("3. No convertidas"), DisplayName("Prefijo de la capa"), Description("Se antepone al nombre de la capa original.")]
        [EnabledIf(nameof(MoveUnconverted), true)]
        public string Prefix { get; set; } = "_SIN_CONVERTIR_";
    }

    /// <summary>Transformar fichero (ITTRFICHERO, RF-7).</summary>
    public class TransformFileOptions
    {
        [Category("1. Transformación"), DisplayName("Fichero .NTR"), Description("Transformación que se aplica a los puntos del fichero.")]
        [Editor(typeof(NtrOpenEditor), typeof(UITypeEditor))]
        public string NtrFile { get; set; } = "";

        [Category("2. Ficheros"), DisplayName("Fichero origen"), Description("Líneas «número X Y [Z]» con espacio, coma o tabulador.")]
        [Editor(typeof(PointFileOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("2. Ficheros"), DisplayName("Fichero destino"), Description("Se crea con espacio como separador (.TXT o .PUN); si existe, se sobrescribe. No puede ser el de origen.")]
        [Editor(typeof(PointFileSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";

        [Category("2. Ficheros"), DisplayName("Decimales"), Description("Decimales de las coordenadas escritas.")]
        [Limits(0, 8)]
        public int Decimals { get; set; } = 3;
    }

    /// <summary>Planas ↔ proyectadas (ITPLANAPROY, ITPROYAPLANA, RF-6).</summary>
    public class ScaleConvertOptions
    {
        [Category("1. Factor de escala"), DisplayName("Factor"), Description("Escala de la proyección en el origen. Proyectadas = origen + factor · (planas − origen); el comando inverso usa 1/factor.")]
        [Limits(0.5, 2)]
        public double Factor { get; set; } = 0.9996;

        [Category("1. Factor de escala"), DisplayName("Cómo se obtiene"), Description("A mano, o para UTM con el factor aproximado k = 0,9996·(1 + d²/(2R²)), con d la distancia en X al meridiano central (E − 500 000) del origen. No sustituye a una proyección completa.")]
        public OrigenFactorEscala FactorSource { get; set; } = OrigenFactorEscala.Manual;

        [Category("2. Origen"), DisplayName("Origen de la escala"), Description("Punto fijo de la homotecia: el centroide de lo seleccionado, unas coordenadas o un punto designado.")]
        public OrigenHomotecia Origin { get; set; } = OrigenHomotecia.Centroide;

        [Category("2. Origen"), DisplayName("Origen X"), Description("Coordenada X del origen.")]
        [EnabledIf(nameof(Origin), OrigenHomotecia.Coordenadas)]
        public double OriginX { get; set; } = 0;

        [Category("2. Origen"), DisplayName("Origen Y"), Description("Coordenada Y del origen.")]
        [EnabledIf(nameof(Origin), OrigenHomotecia.Coordenadas)]
        public double OriginY { get; set; } = 0;

        [Category("3. Elementos"), DisplayName("Elementos a convertir"), Description("Todo el espacio modelo, las entidades de unas capas o las que designe en pantalla. La cota no cambia.")]
        public ElementosTransformar Scope { get; set; } = ElementosTransformar.DibujoCompleto;

        [Category("3. Elementos"), DisplayName("Capas"), Description("Capas cuyas entidades se convierten (separadas por comas).")]
        [EnabledIf(nameof(Scope), ElementosTransformar.Capas), Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("4. No convertidas"), DisplayName("Cambiar de capa las no convertidas"), Description("Las entidades que no se pueden convertir pasan a una capa con el prefijo.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool MoveUnconverted { get; set; } = true;

        [Category("4. No convertidas"), DisplayName("Prefijo de la capa"), Description("Se antepone al nombre de la capa original.")]
        [EnabledIf(nameof(MoveUnconverted), true)]
        public string Prefix { get; set; } = "_SIN_CONVERTIR_";
    }

    public class TransformSettings
    {
        public TransformDefineOptions Define { get; set; } = new TransformDefineOptions();
        public TransformPointsOptions Points { get; set; } = new TransformPointsOptions();
        public TransformDrawingOptions Drawing { get; set; } = new TransformDrawingOptions();
        public TransformFileOptions File { get; set; } = new TransformFileOptions();
        public ScaleConvertOptions Scale { get; set; } = new ScaleConvertOptions();
        /// <summary>Último .NTR calculado, guardado o abierto: propuesto por los demás comandos.</summary>
        public string LastNtr { get; set; } = "";
    }
}
