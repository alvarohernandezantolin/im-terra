using System;
using System.ComponentModel;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de las hojas (spec 029a). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa (Previews.For)
    // y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Sheets (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum FormatoHoja
    {
        [Description("DIN-A0 (1188 × 840)")] DinA0,
        [Description("DIN-A1 (840 × 594)")] DinA1,
        [Description("DIN-A2 (594 × 420)")] DinA2,
        [Description("DIN-A3 (420 × 297)")] DinA3,
        [Description("Personalizado (anchura y altura)")] Personalizado
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum SentidoHojas
    {
        [Description("Sup izq → derecha")] SupIzqDcha,
        [Description("Sup izq → abajo")] SupIzqAbajo,
        [Description("Inf izq → arriba")] InfIzqArriba
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum VentanaHojas
    {
        [Description("Designar dos puntos")] Ventana,
        [Description("A partir de entidades designadas")] Entidades
    }

    /// <summary>Dimensiones (mm de papel) de los formatos de hoja; valores de <c>Perfiles\Hojas.dat</c> de el programa de referencia [APP §36].</summary>
    public static class SheetFormats
    {
        public static void Size(FormatoHoja f, double customW, double customH, out double w, out double h)
        {
            switch (f)
            {
                case FormatoHoja.DinA0: w = 1188; h = 840; break;
                case FormatoHoja.DinA1: w = 840; h = 594; break;
                case FormatoHoja.DinA2: w = 594; h = 420; break;
                case FormatoHoja.DinA3: w = 420; h = 297; break;
                default: w = customW; h = customH; break;
            }
        }

        public static NumberingSense ToCore(SentidoHojas s)
        {
            switch (s)
            {
                case SentidoHojas.SupIzqAbajo: return NumberingSense.SupIzqAbajo;
                case SentidoHojas.InfIzqArriba: return NumberingSense.InfIzqArriba;
                default: return NumberingSense.SupIzqDcha;
            }
        }
    }

    /// <summary>Dibujar el esquema de hojas (ITHOJAS).</summary>
    public class SheetDrawOptions
    {
        [Category("1. Hoja"), DisplayName("Formato"), Description("Formato de cada hoja (mm de papel). La dimensión real en el dibujo es la dimensión × escala / 1000.")]
        public FormatoHoja Format { get; set; } = FormatoHoja.DinA0;

        [Category("1. Hoja"), DisplayName("Anchura (mm)"), Description("Anchura del formato personalizado.")]
        [EnabledIf("Format", FormatoHoja.Personalizado)]
        [Limits(1, 100000)]
        public double Width { get; set; } = 1188;

        [Category("1. Hoja"), DisplayName("Altura (mm)"), Description("Altura del formato personalizado.")]
        [EnabledIf("Format", FormatoHoja.Personalizado)]
        [Limits(1, 100000)]
        public double Height { get; set; } = 840;

        [Category("1. Hoja"), DisplayName("Escala (1:n)"), Description("Denominador de la escala; multiplica las dimensiones de la hoja y la altura del texto (y las divide entre 1000).")]
        [Limits(1, 1000000)]
        public double Scale { get; set; } = 1000;

        [Category("1. Hoja"), DisplayName("Redondeo"), Description("Las coordenadas del origen de la matriz se redondean hacia abajo a un múltiplo de este valor. 0 = sin redondeo.")]
        [Limits(0, 1000000)]
        public double Rounding { get; set; } = 100;

        [Category("2. Numeración"), DisplayName("Sentido"), Description("Orden en que se numeran las hojas que existen: «Sup izq → derecha» por filas de arriba abajo; «Sup izq → abajo» por columnas de izquierda a derecha; «Inf izq → arriba» por filas de abajo arriba.")]
        public SentidoHojas Sense { get; set; } = SentidoHojas.SupIzqDcha;

        [Category("2. Numeración"), DisplayName("Prefijo"), Description("Texto antes del número de hoja; no puede contener «:» ni «\\». También sirve de nombre de las presentaciones y de los ficheros.")]
        public string Prefix { get; set; } = "h";

        [Category("2. Numeración"), DisplayName("Altura del texto"), Description("Altura del texto del número de hoja (mm de papel, se multiplica por la escala y se divide entre 1000).")]
        [Limits(0.01, 100000)]
        public double TextHeight { get; set; } = 10;

        [Category("3. Dibujo"), DisplayName("Capa"), Description("Capa de los marcos y de los números de hoja.")]
        [Editor(typeof(LayerNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string Layer { get; set; } = "ESQ_HOJAS";

        [Category("3. Dibujo"), DisplayName("Zona de las hojas"), Description("Cómo se indica la zona que cubre el esquema: dos esquinas o las entidades designadas (el esquema las cubre).")]
        public VentanaHojas Window { get; set; } = VentanaHojas.Ventana;
    }

    /// <summary>Renumerar las hojas (ITHOJASNUM).</summary>
    public class SheetNumberOptions
    {
        [Category("1. Numeración"), DisplayName("Sentido"), Description("Orden en que se numeran las hojas que existen: «Sup izq → derecha» por filas de arriba abajo; «Sup izq → abajo» por columnas de izquierda a derecha; «Inf izq → arriba» por filas de abajo arriba.")]
        public SentidoHojas Sense { get; set; } = SentidoHojas.SupIzqDcha;

        [Category("1. Numeración"), DisplayName("Prefijo"), Description("Texto antes del número de hoja; no puede contener «:» ni «\\».")]
        public string Prefix { get; set; } = "h";

        [Category("1. Numeración"), DisplayName("Altura del texto"), Description("Altura del texto del número de hoja (mm de papel × escala del esquema / 1000). 0 = mantener la actual.")]
        [Limits(0, 100000)]
        public double TextHeight { get; set; } = 0;
    }

    /// <summary>Borrar hojas (ITHOJASBORRAR).</summary>
    public class SheetDeleteOptions
    {
        [Category("1. Borrado"), DisplayName("Renumerar después"), Description("Tras borrar las hojas designadas, renumera las que quedan con el sentido y el prefijo de «Renumerar hojas».")]
        public bool Renumber { get; set; } = false;
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum RangoHojas
    {
        [Description("Todas las hojas")] Todas,
        [Description("Intervalo de hojas (por número)")] Intervalo
    }

    /// <summary>Crear las presentaciones de las hojas (ITHOJASPRES).</summary>
    public class SheetLayoutOptions
    {
        [Category("1. Hojas"), DisplayName("Hojas"), Description("Crear la presentación de todas las hojas o de un intervalo de números.")]
        public RangoHojas Range { get; set; } = RangoHojas.Todas;

        [Category("1. Hojas"), DisplayName("Hoja inicial"), Description("Número de la primera hoja del intervalo (las cifras finales del texto de la hoja).")]
        [EnabledIf("Range", RangoHojas.Intervalo)]
        [Limits(0, 100000)]
        public double First { get; set; } = 1;

        [Category("1. Hojas"), DisplayName("Hoja final"), Description("Número de la última hoja del intervalo.")]
        [EnabledIf("Range", RangoHojas.Intervalo)]
        [Limits(0, 100000)]
        public double Last { get; set; } = 99;

        [Category("1. Hojas"), DisplayName("Actualizar presentaciones existentes"), Description("Si la presentación ya existe y está marcado, se vuelve a crear; si no, se deja como está.")]
        public bool Update { get; set; } = true;

        [Category("2. Presentación"), DisplayName("Margen de la ventana (mm)"), Description("Margen entre el borde del papel y la ventana gráfica. El papel es el estándar más pequeño que contiene la hoja a la escala del esquema más el margen; si el marco no cabe a esa escala, la escala se reduce y se avisa.")]
        [Limits(0, 1000)]
        public double Margin { get; set; } = 0;

        [Category("2. Presentación"), DisplayName("Bloque de cajetín"), Description("Nombre de un bloque del dibujo con atributos (HOJA, NHOJAS, ESCALAS, DESIGNACION, FECHA) que se inserta en cada presentación. Vacío = sin cajetín.")]
        public string TitleBlock { get; set; } = "";
    }

    /// <summary>Selector del nombre base de los ficheros de las hojas.</summary>
    public class DwgBaseEditor : System.Drawing.Design.UITypeEditor
    {
        public override System.Drawing.Design.UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return System.Drawing.Design.UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new System.Windows.Forms.SaveFileDialog { Filter = "Dibujo (*.dwg)|*.dwg", Title = "Nombre de los ficheros de las hojas", OverwritePrompt = false })
                return dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Guardar cada hoja en un fichero (ITHOJASGUARDAR).</summary>
    public class SheetSaveOptions
    {
        [Category("1. Ficheros"), DisplayName("Nombre de los ficheros"), Description("Carpeta y nombre; a cada fichero se le añade el texto de su hoja (por ejemplo «plano_» + «h01» = plano_h01.dwg).")]
        [Editor(typeof(DwgBaseEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string FileBase { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el fichero existe, esa hoja no se guarda.")]
        public bool Overwrite { get; set; } = false;
    }

    public class SheetSettings
    {
        public SheetSaveOptions Save { get; set; } = new SheetSaveOptions();
        public SheetLayoutOptions Layouts { get; set; } = new SheetLayoutOptions();
        public SheetDrawOptions Draw { get; set; } = new SheetDrawOptions();
        public SheetNumberOptions Number { get; set; } = new SheetNumberOptions();
        public SheetDeleteOptions Delete { get; set; } = new SheetDeleteOptions();
    }
}
