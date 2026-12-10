using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de la rasante (spec 006c). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa (Previews.For)
    // y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Grade (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum GradeCurveKind
    {
        [Description("Parabólico: Kv (m por unidad de pendiente)")] Parabolico,
        [Description("Circular: radio (m); se evalúa como una parábola de parámetro R, como el programa de referencia")] Circular
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum GradeOperation
    {
        [Description("Insertar un vértice por PK y cota")] Insertar,
        [Description("Borrar el vértice interior más cercano al PK")] Borrar,
        [Description("Mover el vértice más cercano al PK")] Mover,
        [Description("Cambiar el acuerdo del vértice por Kv, radio, tangente o flecha")] Acuerdo,
        [Description("Acuerdo por punto de paso (derivado; no observado en el programa de referencia)")] PuntoDePaso,
        [Description("Desplazar el PK inicial")] DesplazarPk,
        [Description("Desplazar todas las cotas")] DesplazarCotas,
        [Description("Invertir el sentido de la rasante")] Invertir
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum GradeCurveBasis
    {
        [Description("Kv o radio")] Parametro,
        [Description("Tangente (m)")] Tangente,
        [Description("Flecha (m)")] Flecha
    }

    /// <summary>Selector de un fichero .RAS existente.</summary>
    public class RasOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Rasante de REF (*.ras)|*.ras|Todos los ficheros|*.*", Title = "Fichero de rasante" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .RAS de salida.</summary>
    public class RasSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Rasante de REF (*.ras)|*.ras", Title = "Guardar la rasante", DefaultExt = "ras", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Definir la rasante sobre un perfil (ITRASDEFINIR): vértices de una polilínea dibujada sobre el perfil.</summary>
    public class GradeDefineOptions
    {
        [Category("1. Rasante"), DisplayName("Nombre"), Description("Nombre de la rasante (se guarda en el dibujo y es el nombre del .RAS por defecto).")]
        public string Name { get; set; } = "Rasante1";

        [Category("2. Acuerdos"), DisplayName("Poner acuerdos en los vértices"), Description("Pone un acuerdo vertical en cada vértice interior con cambio de pendiente.")]
        public bool WithCurves { get; set; } = true;

        [Category("2. Acuerdos"), DisplayName("Tipo de acuerdo"), Description("Parabólico (Kv) o circular (radio).")]
        [EnabledIf(nameof(WithCurves), true)]
        public GradeCurveKind Kind { get; set; } = GradeCurveKind.Parabolico;

        [Category("2. Acuerdos"), DisplayName("Kv o radio"), Description("Parámetro del acuerdo por defecto (m). Con «Acuerdo automático» se reduce al máximo que no solapa con los vecinos.")]
        [EnabledIf(nameof(WithCurves), true), Limits(0, 10000000)]
        public double Parameter { get; set; } = 2000;

        [Category("2. Acuerdos"), DisplayName("Acuerdo automático"), Description("Usa el mayor parámetro que no solapa con los acuerdos vecinos (si el parámetro es 0, ese máximo).")]
        [EnabledIf(nameof(WithCurves), true)]
        public bool Automatic { get; set; } = false;

        [Category("3. Comprobación"), DisplayName("Pendiente máxima (%)"), Description("Avisa de los tramos con más pendiente (0 = no comprobar).")]
        [Limits(0, 100)]
        public double MaxSlope { get; set; } = 12;

        [Category("4. Dibujo"), DisplayName("Capa de la rasante"), Description("Capa de la polilínea de la rasante.")]
        public string Layer { get; set; } = "PERLONG-RASANTE";

        [Category("4. Dibujo"), DisplayName("Rotular vértices"), Description("Escribe PK, cota y Kv junto a cada vértice con acuerdo.")]
        public bool Labels { get; set; } = true;

        [Category("4. Dibujo"), DisplayName("Añadir filas a la guitarra"), Description("Añade COTA RASANTE, COTA ROJA y PENDIENTE bajo la guitarra del perfil.")]
        public bool Guitar { get; set; } = true;

        [Category("4. Dibujo"), DisplayName("Guitarra definida"), Description("Vacío: las filas de siempre (cota de rasante, cota roja y pendiente). Para usar los elementos de una guitarra, el nombre de una plantilla (REF, Doster, Dosras, colombia, chile…) o un fichero .ITGTR o .GTR: se añaden sus filas de rasante, rojas y pendientes bajo las que ya tiene el perfil (las de terreno las dibuja ITPERLON con la misma guitarra).")]
        [Editor(typeof(GuitarOpenEditor), typeof(UITypeEditor))]
        public string GuitarSpec { get; set; } = "";

        [Category("5. Fichero"), DisplayName("Exportar a .RAS"), Description("Escribe también la rasante en un fichero .RAS de el programa de referencia.")]
        public bool Export { get; set; } = false;

        [Category("5. Fichero"), DisplayName("Fichero .RAS"), Description("Fichero de salida; si existe, se sobrescribe.")]
        [EnabledIf(nameof(Export), true), Editor(typeof(RasSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }

    /// <summary>Editar la rasante por PK (ITRASEDITAR).</summary>
    public class GradeEditOptions
    {
        [Category("1. Operación"), DisplayName("Operación"), Description("Qué hacer con la rasante designada.")]
        public GradeOperation Operation { get; set; } = GradeOperation.Acuerdo;

        [Category("2. Vértice"), DisplayName("PK"), Description("PK del vértice (se toma el más cercano) o del nuevo vértice o del punto de paso.")]
        public double Pk { get; set; } = 0;

        [Category("2. Vértice"), DisplayName("Cota"), Description("Cota del vértice nuevo, nueva cota al mover o cota del punto de paso.")]
        public double Elevation { get; set; } = 0;

        [Category("2. Vértice"), DisplayName("Nuevo PK"), Description("Nuevo PK al mover un vértice (déjelo igual para no cambiarlo).")]
        [EnabledIf(nameof(Operation), GradeOperation.Mover)]
        public double NewPk { get; set; } = 0;

        [Category("3. Acuerdo"), DisplayName("Tipo"), Description("Tipo del acuerdo que se pone.")]
        [EnabledIf(nameof(Operation), GradeOperation.Acuerdo)]
        public GradeCurveKind Kind { get; set; } = GradeCurveKind.Parabolico;

        [Category("3. Acuerdo"), DisplayName("Dato"), Description("Qué dato se da: parámetro, tangente o flecha.")]
        [EnabledIf(nameof(Operation), GradeOperation.Acuerdo)]
        public GradeCurveBasis Basis { get; set; } = GradeCurveBasis.Parametro;

        [Category("3. Acuerdo"), DisplayName("Valor"), Description("Valor del dato (m). Con 0 se quita el acuerdo.")]
        [EnabledIf(nameof(Operation), GradeOperation.Acuerdo), Limits(0, 10000000)]
        public double Value { get; set; } = 2000;

        [Category("4. Desplazamiento"), DisplayName("Desplazamiento (m)"), Description("Suma a todos los PK o a todas las cotas, según la operación.")]
        [EnabledIf(nameof(Operation), GradeOperation.DesplazarPk, GradeOperation.DesplazarCotas)]
        public double Delta { get; set; } = 0;
    }

    /// <summary>Listar la rasante (ITRASLISTAR).</summary>
    public class GradeListOptions
    {
        [Category("1. Contenido"), DisplayName("Puntos singulares"), Description("Lista los vértices.")]
        public bool Vertices { get; set; } = true;

        [Category("1. Contenido"), DisplayName("Tangentes"), Description("Lista los puntos de tangencia de entrada y salida de cada acuerdo.")]
        public bool Tangents { get; set; } = true;

        [Category("1. Contenido"), DisplayName("Intervalo (m)"), Description("Un PK cada tantos metros (0 = no).")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 20;

        [Category("2. Terreno"), DisplayName("Cota roja con el terreno del perfil"), Description("Añade la cota del terreno y la cota roja (terreno − rasante, como el programa de referencia: desmonte +, terraplén −) con los máximos.")]
        public bool WithTerrain { get; set; } = true;

        [Category("3. Salida"), DisplayName("Guardar en fichero"), Description("Escribe también el listado en un fichero de texto.")]
        public bool ToFile { get; set; } = false;

        [Category("3. Salida"), DisplayName("Fichero"), Description("Fichero de texto de salida.")]
        [EnabledIf(nameof(ToFile), true), Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }

    /// <summary>Importar una rasante de un .RAS y dibujarla sobre un perfil (ITRASIMPORTAR).</summary>
    public class GradeImportOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .RAS"), Description("Fichero de rasante de el programa de referencia.")]
        [Editor(typeof(RasOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("2. Dibujo"), DisplayName("Capa de la rasante"), Description("Capa de la polilínea de la rasante.")]
        public string Layer { get; set; } = "PERLONG-RASANTE";

        [Category("2. Dibujo"), DisplayName("Rotular vértices"), Description("Escribe PK, cota y Kv junto a cada vértice con acuerdo.")]
        public bool Labels { get; set; } = true;

        [Category("2. Dibujo"), DisplayName("Añadir filas a la guitarra"), Description("Añade COTA RASANTE, COTA ROJA y PENDIENTE bajo la guitarra del perfil.")]
        public bool Guitar { get; set; } = true;

        [Category("2. Dibujo"), DisplayName("Guitarra definida"), Description("Vacío: las filas de siempre (cota de rasante, cota roja y pendiente). Para usar los elementos de una guitarra, el nombre de una plantilla (REF, Doster, Dosras, colombia, chile…) o un fichero .ITGTR o .GTR: se añaden sus filas de rasante, rojas y pendientes bajo las que ya tiene el perfil (las de terreno las dibuja ITPERLON con la misma guitarra).")]
        [Editor(typeof(GuitarOpenEditor), typeof(UITypeEditor))]
        public string GuitarSpec { get; set; } = "";
    }

    /// <summary>Exportar la rasante a un .RAS (ITRASEXPORTAR).</summary>
    public class GradeExportOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .RAS"), Description("Fichero de salida.")]
        [Editor(typeof(RasSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Sobrescribir"), Description("Si el fichero existe, lo sobrescribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Copiar el terreno a la rasante (ITRASTERRENO).</summary>
    public class GradeTerrainOptions
    {
        [Category("1. Rasante"), DisplayName("Nombre"), Description("Nombre de la rasante.")]
        public string Name { get; set; } = "Rasante1";

        [Category("1. Rasante"), DisplayName("Desplazamiento de cota (m)"), Description("Se suma a la cota del terreno (negativo = por debajo).")]
        public double Offset { get; set; } = 0;

        [Category("2. Dibujo"), DisplayName("Capa de la rasante"), Description("Capa de la polilínea de la rasante.")]
        public string Layer { get; set; } = "PERLONG-RASANTE";

        [Category("2. Dibujo"), DisplayName("Añadir filas a la guitarra"), Description("Añade COTA RASANTE, COTA ROJA y PENDIENTE bajo la guitarra del perfil.")]
        public bool Guitar { get; set; } = true;

        [Category("2. Dibujo"), DisplayName("Guitarra definida"), Description("Vacío: las filas de siempre (cota de rasante, cota roja y pendiente). Para usar los elementos de una guitarra, el nombre de una plantilla (REF, Doster, Dosras, colombia, chile…) o un fichero .ITGTR o .GTR: se añaden sus filas de rasante, rojas y pendientes bajo las que ya tiene el perfil (las de terreno las dibuja ITPERLON con la misma guitarra).")]
        [Editor(typeof(GuitarOpenEditor), typeof(UITypeEditor))]
        public string GuitarSpec { get; set; } = "";
    }

    /// <summary>Rasante en planta (ITRASPLANTA): cotas de la rasante a lo largo del eje.</summary>
    public class GradePlanOptions
    {
        [Category("1. Rótulos"), DisplayName("Intervalo (m)"), Description("Un rótulo cada tantos metros de eje.")]
        [Limits(0.1, 100000)]
        public double Interval { get; set; } = 20;

        [Category("1. Rótulos"), DisplayName("Altura de texto (m)"), Description("Altura de los rótulos.")]
        [Limits(0.01, 10000)]
        public double TextHeight { get; set; } = 2;

        [Category("1. Rótulos"), DisplayName("Decimales"), Description("Decimales de la cota.")]
        [Limits(0, 6)]
        public int Decimals { get; set; } = 2;

        [Category("2. Capa"), DisplayName("Capa de los rótulos"), Description("Capa de los rótulos y marcas.")]
        public string Layer { get; set; } = "ITCP-RASANTE-PLANTA";
    }

    /// <summary>Opciones de los comandos de rasante (sección opcional <c>Grade</c> de config.xml).</summary>
    public class GradeSettings
    {
        public GradeDefineOptions Define { get; set; } = new GradeDefineOptions();
        public GradeEditOptions Edit { get; set; } = new GradeEditOptions();
        public GradeListOptions List { get; set; } = new GradeListOptions();
        public GradeImportOptions Import { get; set; } = new GradeImportOptions();
        public GradeExportOptions Export { get; set; } = new GradeExportOptions();
        public GradeTerrainOptions Terrain { get; set; } = new GradeTerrainOptions();
        public GradePlanOptions Plan { get; set; } = new GradePlanOptions();
        public GradeAnalyzeOptions Analyze { get; set; } = new GradeAnalyzeOptions();
        public GradeCompareCadOptions Compare { get; set; } = new GradeCompareCadOptions();
        public GradeToLonOptions ToLon { get; set; } = new GradeToLonOptions();
        public GradeAdaptOptions Adapt { get; set; } = new GradeAdaptOptions();
        public GradeAutoOptions Auto { get; set; } = new GradeAutoOptions();
    }
}
