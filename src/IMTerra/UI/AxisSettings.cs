using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones del eje en planta (spec 006a). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa (Previews.For)
    // y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Axis (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ModoConsultaEje
    {
        [Description("Designar puntos: PK, dirección, radio y desplazamiento")] Punto,
        [Description("Dar un PK: punto, dirección y radio")] Pk
    }

    /// <summary>Selector de un fichero .EJE existente.</summary>
    public class EjeOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Eje en planta (*.eje)|*.eje|Todos los ficheros|*.*", Title = "Fichero de eje" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .EJE de salida.</summary>
    public class EjeSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Eje en planta (*.eje)|*.eje", Title = "Guardar el eje", DefaultExt = "eje", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero de texto de salida.</summary>
    public class TextSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Texto (*.txt)|*.txt", Title = "Guardar el listado", DefaultExt = "txt", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Convertir una polilínea de rectas y arcos en eje (ITEJE).</summary>
    public class AxisConvertOptions
    {
        [Category("1. Eje"), DisplayName("Nombre"), Description("Nombre del eje (se guarda en el dibujo y es el nombre del fichero .EJE por defecto).")]
        public string Name { get; set; } = "Eje1";

        [Category("1. Eje"), DisplayName("P.K. inicial"), Description("PK del primer punto del eje (m).")]
        public double StartPk { get; set; } = 0;

        [Category("1. Eje"), DisplayName("Velocidad"), Description("Velocidad de proyecto (km/h); va a la cabecera del .EJE. No se interpreta la normativa.")]
        [Limits(0, 400)]
        public double Speed { get; set; } = 80;

        [Category("1. Eje"), DisplayName("Categoría"), Description("Texto de la cabecera del .EJE. el programa de referencia escribe «Generica» con «Carretera general»; los espacios se escriben como «_».")]
        public string Category { get; set; } = "Generica";

        [Category("2. Curvas"), DisplayName("Insertar tramos curvos entre rectas"), Description("Sustituye cada vértice interior entre dos rectas por un arco tangente del radio indicado (T = R·tan(Δ/2)). Si el radio no cabe en un vértice se avisa y no se inserta.")]
        public bool InsertCurves { get; set; } = false;

        [Category("2. Curvas"), DisplayName("Radio"), Description("Radio de las curvas insertadas (m).")]
        [EnabledIf(nameof(InsertCurves), true), Limits(0.001, 1000000)]
        public double Radius { get; set; } = 200;

        [Category("3. Resultado"), DisplayName("Conservar la polilínea original"), Description("Por defecto se conserva (el programa de referencia la sustituye por el eje). Desmarcada, se borra y queda solo el eje.")]
        public bool KeepOriginal { get; set; } = true;

        [Category("3. Resultado"), DisplayName("Capa del eje"), Description("Capa de la polilínea del eje (un vértice por recta o curva). Los errores de tangencia van a ERROR_EJE.")]
        public string Layer { get; set; } = "EJE";

        [Category("4. Fichero"), DisplayName("Exportar a .EJE"), Description("Escribe también el eje en un fichero .EJE de el programa de referencia.")]
        public bool Export { get; set; } = false;

        [Category("4. Fichero"), DisplayName("Fichero .EJE"), Description("Fichero de salida; si existe, se sobrescribe.")]
        [EnabledIf(nameof(Export), true), Editor(typeof(EjeSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }

    /// <summary>Información de un eje (ITEJEINFO).</summary>
    public class AxisInfoOptions
    {
        [Category("1. Consulta"), DisplayName("Qué consultar"), Description("Designar puntos (se da el PK, el azimut, el radio y el desplazamiento) o escribir un PK (se da el punto, el azimut y el radio).")]
        public ModoConsultaEje Mode { get; set; } = ModoConsultaEje.Punto;

        [Category("1. Consulta"), DisplayName("P.K."), Description("PK que se consulta cuando se elige «Dar un PK».")]
        [EnabledIf(nameof(Mode), ModoConsultaEje.Pk)]
        public double Pk { get; set; } = 0;
    }

    /// <summary>Listado de un eje (ITEJELISTAR).</summary>
    public class AxisListOptions
    {
        [Category("1. Contenido"), DisplayName("Listar elementos"), Description("Una línea por recta o arco: PK inicial y final, longitud, azimuts, radio y coordenadas.")]
        public bool Elements { get; set; } = true;

        [Category("1. Contenido"), DisplayName("Listar puntos"), Description("Coordenadas, azimut y radio de puntos del eje a intervalos de PK.")]
        public bool Points { get; set; } = false;

        [Category("2. Intervalo"), DisplayName("Todo el eje"), Description("Lista de su PK inicial a su PK final.")]
        [EnabledIf(nameof(Points), true)]
        public bool WholeAxis { get; set; } = true;

        [Category("2. Intervalo"), DisplayName("P.K. inicial"), Description("Primer PK del listado de puntos.")]
        [EnabledIf(nameof(Points), true)]
        public double FromPk { get; set; } = 0;

        [Category("2. Intervalo"), DisplayName("P.K. final"), Description("Último PK del listado de puntos.")]
        [EnabledIf(nameof(Points), true)]
        public double ToPk { get; set; } = 100;

        [Category("2. Intervalo"), DisplayName("Intervalo"), Description("Distancia entre puntos (m). Se añaden los inicios de recta y de curva.")]
        [EnabledIf(nameof(Points), true), Limits(0.001, 100000)]
        public double Step { get; set; } = 20;

        [Category("3. Salida"), DisplayName("Guardar en fichero"), Description("Si se indica, el listado también se guarda en este fichero de texto (se sobrescribe).")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }

    /// <summary>Exportar un eje a .EJE (ITEJEEXPORTAR).</summary>
    public class AxisExportOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .EJE"), Description("Fichero de salida con el formato de el programa de referencia: cabecera «* categoría velocidad 0» y un nodo por elemento.")]
        [Editor(typeof(EjeSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Sobrescribir si existe"), Description("Si no, el comando se detiene cuando el fichero ya existe.")]
        public bool Overwrite { get; set; } = true;
    }

    /// <summary>Importar un .EJE como eje (ITEJEIMPORTAR).</summary>
    public class AxisImportOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .EJE"), Description("Eje en planta de el programa de referencia (rectas, arcos y clotoides). Una clotoide entre dos curvas se rechaza.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Capa del eje"), Description("Capa de la polilínea del eje.")]
        public string Layer { get; set; } = "EJE";

        [Category("2. Resultado"), DisplayName("Intervalo de discretización de clotoides (m)"), Description("Distancia entre vértices de la polilínea en las clotoides (1 m en el programa de referencia); el eje guarda sus elementos exactos en los datos del dibujo.")]
        [Limits(0.05, 1000)]
        public double ClothoidInterval { get; set; } = 1.0;
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ClotoideDato
    {
        [Description("Parámetro A de la clotoide (m)")] Parametro,
        [Description("Longitud de la clotoide (m); A = √(L·R)")] Longitud
    }

    /// <summary>Adaptar a clotoide (ITEJECLOTOIDE): clotoide de entrada, arco y clotoide de salida en un vértice entre dos rectas.</summary>
    public class AxisClothoidOptions
    {
        [Category("1. Curva"), DisplayName("Radio (m)"), Description("Radio del arco entre las dos clotoides.")]
        [Limits(0.001, 1000000)]
        public double Radius { get; set; } = 100;

        [Category("2. Clotoide de entrada"), DisplayName("Dato"), Description("Si se da el parámetro A o la longitud de la clotoide.")]
        public ClotoideDato Input { get; set; } = ClotoideDato.Parametro;

        [Category("2. Clotoide de entrada"), DisplayName("Valor"), Description("Parámetro A o longitud (m) de la clotoide de entrada (L = A²/R).")]
        [Limits(0.001, 1000000)]
        public double EntryValue { get; set; } = 40;

        [Category("3. Clotoide de salida"), DisplayName("Igual que la de entrada"), Description("Usa el mismo valor que la de entrada. Desmarcada, la de salida puede ser distinta (clotoide asimétrica).")]
        public bool SameAsEntry { get; set; } = false;

        [Category("3. Clotoide de salida"), DisplayName("Valor"), Description("Parámetro A o longitud (m) de la clotoide de salida (con el mismo tipo de dato que la de entrada).")]
        [EnabledIf(nameof(SameAsEntry), false), Limits(0.001, 1000000)]
        public double ExitValue { get; set; } = 30;

        [Category("4. Resultado"), DisplayName("Intervalo de discretización de clotoides (m)"), Description("Distancia entre vértices de la polilínea en las clotoides.")]
        [Limits(0.05, 1000)]
        public double ClothoidInterval { get; set; } = 1.0;

        [Category("4. Resultado"), DisplayName("Actualizar el .EJE exportado"), Description("Si el eje tiene un .EJE asociado, lo sobrescribe con el eje nuevo (el programa de referencia lo hace siempre).")]
        public bool UpdateFile { get; set; } = false;
    }

    /// <summary>Adaptar a recta (ITEJERECTA): sustituye una curva o clotoide por las rectas que se cortan en su vértice.</summary>
    public class AxisToLineOptions
    {
        [Category("1. Resultado"), DisplayName("Intervalo de discretización de clotoides (m)"), Description("Distancia entre vértices de la polilínea en las clotoides que queden.")]
        [Limits(0.05, 1000)]
        public double ClothoidInterval { get; set; } = 1.0;

        [Category("1. Resultado"), DisplayName("Actualizar el .EJE exportado"), Description("Si el eje tiene un .EJE asociado, lo sobrescribe con el eje nuevo.")]
        public bool UpdateFile { get; set; } = false;
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum AlineacionCampo
    {
        [Description("Radio con signo (positivo a derechas; 0 = recta en una fija)")] Radio,
        [Description("Parámetro A1 de la clotoide de entrada")] A1,
        [Description("Parámetro A2 de la clotoide de salida (en la giratoria se calcula)")] A2,
        [Description("X del punto 1 (o del punto de paso de la giratoria)")] X1,
        [Description("Y del punto 1 (o del punto de paso de la giratoria)")] Y1,
        [Description("X del punto 2 (fija)")] X2,
        [Description("Y del punto 2 (fija)")] Y2,
        [Description("Retranqueo de una fija")] Retranqueo
    }

    /// <summary>Recalcular un eje con alineaciones tipadas (ITALINCALCULAR).</summary>
    public class AlignCalcOptions
    {
        [Category("1. Origen"), DisplayName("Leer de un fichero .EJE"), Description("Recalcula las alineaciones de un .EJE en lugar de las del eje designado en el dibujo.")]
        public bool FromFile { get; set; } = false;

        [Category("1. Origen"), DisplayName("Fichero .EJE"), Description("Fichero de eje de el programa de referencia con su bloque de alineaciones.")]
        [EnabledIf(nameof(FromFile), true), Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Capa del eje"), Description("Capa de la polilínea del eje (al recalcular un eje del dibujo se conserva la suya).")]
        public string Layer { get; set; } = "EJE";

        [Category("2. Resultado"), DisplayName("Intervalo de discretización de clotoides (m)"), Description("Distancia entre vértices de la polilínea en las clotoides.")]
        [Limits(0.05, 1000)]
        public double ClothoidInterval { get; set; } = 1.0;

        [Category("2. Resultado"), DisplayName("Actualizar el .EJE"), Description("Reescribe el .EJE (el de origen o el asociado al eje) con los nodos recalculados y el bloque de alineaciones.")]
        public bool UpdateFile { get; set; } = false;
    }

    /// <summary>Listar las alineaciones de un eje y los elementos que resultan (ITALINLISTAR).</summary>
    public class AlignListOptions
    {
        [Category("1. Salida"), DisplayName("Guardar en fichero"), Description("Escribe también el listado en un fichero de texto.")]
        public bool ToFile { get; set; } = false;

        [Category("1. Salida"), DisplayName("Fichero"), Description("Fichero de texto de salida.")]
        [EnabledIf(nameof(ToFile), true), Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }

    /// <summary>Cambiar un dato de una alineación y recalcular (ITALINEDITAR).</summary>
    public class AlignEditOptions
    {
        [Category("1. Alineación"), DisplayName("Número"), Description("Número de la alineación (1 = la primera del eje).")]
        [Limits(1, 100000)]
        public int Number { get; set; } = 1;

        [Category("1. Alineación"), DisplayName("Dato"), Description("Qué dato de la alineación se cambia.")]
        public AlineacionCampo Field { get; set; } = AlineacionCampo.Radio;

        [Category("1. Alineación"), DisplayName("Valor"), Description("Nuevo valor del dato (m, o m con signo para el radio).")]
        public double Value { get; set; } = 0;

        [Category("2. Resultado"), DisplayName("Intervalo de discretización de clotoides (m)"), Description("Distancia entre vértices de la polilínea en las clotoides.")]
        [Limits(0.05, 1000)]
        public double ClothoidInterval { get; set; } = 1.0;

        [Category("2. Resultado"), DisplayName("Actualizar el .EJE exportado"), Description("Si el eje tiene un .EJE asociado, lo sobrescribe con el eje recalculado.")]
        public bool UpdateFile { get; set; } = false;
    }

    /// <summary>Exportar un eje con alineaciones a .EJE (ITALINEXPORTAR).</summary>
    public class AlignExportOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .EJE"), Description("Fichero de salida con los nodos del eje y su bloque de alineaciones.")]
        [Editor(typeof(EjeSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Sobrescribir"), Description("Si el fichero existe, lo sobrescribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Importar un .EJE con alineaciones (ITALINIMPORTAR).</summary>
    public class AlignImportOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .EJE"), Description("Eje de el programa de referencia con su bloque de alineaciones.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Recalcular al importar"), Description("Recalcula los elementos desde las alineaciones; si no, se dibujan los nodos del fichero.")]
        public bool Recalculate { get; set; } = false;

        [Category("2. Resultado"), DisplayName("Capa del eje"), Description("Capa de la polilínea del eje.")]
        public string Layer { get; set; } = "EJE";

        [Category("2. Resultado"), DisplayName("Intervalo de discretización de clotoides (m)"), Description("Distancia entre vértices de la polilínea en las clotoides.")]
        [Limits(0.05, 1000)]
        public double ClothoidInterval { get; set; } = 1.0;
    }

    /// <summary>Opciones de los comandos de eje (sección opcional <c>Axis</c> de config.xml).</summary>
    public class AxisSettings
    {
        public AxisConvertOptions Convert { get; set; } = new AxisConvertOptions();
        public AxisInfoOptions Info { get; set; } = new AxisInfoOptions();
        public AxisListOptions List { get; set; } = new AxisListOptions();
        public AxisExportOptions Export { get; set; } = new AxisExportOptions();
        public AxisImportOptions Import { get; set; } = new AxisImportOptions();
        public AxisClothoidOptions Clothoid { get; set; } = new AxisClothoidOptions();
        public AxisToLineOptions ToLine { get; set; } = new AxisToLineOptions();
        public AlignCalcOptions AlignCalc { get; set; } = new AlignCalcOptions();
        public AlignListOptions AlignList { get; set; } = new AlignListOptions();
        public AlignEditOptions AlignEdit { get; set; } = new AlignEditOptions();
        public AlignExportOptions AlignExport { get; set; } = new AlignExportOptions();
        public AlignImportOptions AlignImport { get; set; } = new AlignImportOptions();
        public TraceDrawSettings AlignDraw { get; set; } = new TraceDrawSettings();
        /// <summary>Acotación de ejes y diagrama de curvatura (spec 061).</summary>
        public AxisDimSettings Dimension { get; set; } = new AxisDimSettings();
        /// <summary>Utilidades de ejes: distancias, intersecciones y eje a polilínea (spec 062).</summary>
        public AxisUtilSettings Util { get; set; } = new AxisUtilSettings();
    }
}
