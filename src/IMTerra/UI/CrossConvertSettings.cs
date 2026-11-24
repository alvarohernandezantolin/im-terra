using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de los comandos que crean transversales (spec 034c). Cada comando tiene su clase de opciones, con vista previa (PreviewsCrossConvert)
    // y guardada en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Transversales.

    /// <summary>Selector de un fichero de puntos (.pun, .txt, .csv, .xyz).</summary>
    public class PointsOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = PointFile.Filter, Title = "Fichero de puntos" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenPuntos
    {
        [Description("Los puntos de IM-Terra del dibujo (ITPUNIMP) y los POINT con cota")] Dibujo,
        [Description("Designar entidades del dibujo (puntos, bloques, textos con cota…)")] Designar,
        [Description("Un fichero de puntos")] Fichero
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OrigenPerfilesDibujados
    {
        [Description("Una matriz dibujada con ITTRADIBUJAR: se lee por su vínculo, aunque se haya retocado")] Vinculo,
        [Description("Perfiles de otro software: terreno, texto del P.K., texto de la cota y línea de eje por capas")] Capas
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ReferenciaCota
    {
        [Description("La cota del texto es la del terreno donde corta al eje")] CorteConEje,
        [Description("La cota del texto es la de un punto fijo del eje a una altura del dibujo")] PuntoFijo
    }

    /// <summary>Convertir un longitudinal (.LON) a transversales (ITTRACONVLON).</summary>
    public class CrossConvLonOptions
    {
        [Category("1. Ficheros"), DisplayName("Longitudinal (.LON)"), Description("Perfil longitudinal del que se toman las cotas del eje.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string LonFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de salida"), Description("Se escribe sin cabecera, como el programa de referencia.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Cortes"), DisplayName("Intervalo entre P.K. (m)"), Description("Un corte cada tantos metros desde el P.K. inicial del longitudinal; 0 = solo sus vértices.")]
        [Limits(0, 100000)]
        public double PkInterval { get; set; } = 10;

        [Category("2. Cortes"), DisplayName("Puntos singulares"), Description("Añade un corte en cada vértice del longitudinal.")]
        public bool Singular { get; set; } = true;

        [Category("2. Cortes"), DisplayName("Intervalo entre vértices (m)"), Description("Un vértice cada tantos metros desde el borde izquierdo y desde el eje; 0 = solo bordes y eje.")]
        [Limits(0, 100000)]
        public double VertexInterval { get; set; } = 1;

        [Category("3. Anchura y pendiente"), DisplayName("Anchura a la izquierda (m)"), Description("Distancia del borde izquierdo al eje.")]
        [Limits(0, 100000)]
        public double LeftWidth { get; set; } = 30;

        [Category("3. Anchura y pendiente"), DisplayName("Anchura a la derecha (m)"), Description("Distancia del borde derecho al eje.")]
        [Limits(0, 100000)]
        public double RightWidth { get; set; } = 30;

        [Category("3. Anchura y pendiente"), DisplayName("Pendiente izquierda (%)"), Description("Positiva: la cota sube hacia fuera del eje.")]
        [Limits(-100, 100)]
        public double LeftSlope { get; set; } = 0;

        [Category("3. Anchura y pendiente"), DisplayName("Pendiente derecha (%)"), Description("Positiva: la cota sube hacia fuera del eje.")]
        [Limits(-100, 100)]
        public double RightSlope { get; set; } = 0;

        [Category("4. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si el fichero existe se deja una copia .BAK; si no se marca, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Convertir puntos a transversales (ITTRACONVPUN).</summary>
    public class CrossConvPointsOptions
    {
        [Category("1. Ficheros y puntos"), DisplayName("Fichero de eje (.EJE)"), Description("Vacío: se designa una polilínea de eje de IM-Terra en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Ficheros y puntos"), DisplayName("Origen de los puntos"), Description("De dónde se toman los puntos. el programa de referencia solo ve los que importó él mismo; IM-Terra lee también los suyos.")]
        public OrigenPuntos Source { get; set; } = OrigenPuntos.Dibujo;

        [Category("1. Ficheros y puntos"), DisplayName("Fichero de puntos"), Description("Solo con «Fichero»: nombre, X, Y, Z y código (formato detectado).")]
        [Editor(typeof(PointsOpenEditor), typeof(UITypeEditor))]
        public string PointsFile { get; set; } = "";

        [Category("1. Ficheros y puntos"), DisplayName("Fichero .TRA de salida"), Description("Se escribe sin cabecera, como el programa de referencia.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Parámetros"), DisplayName("P.K. inicial"), Description("Primer corte (m).")]
        public double PkStart { get; set; } = 0;

        [Category("2. Parámetros"), DisplayName("P.K. final (0 = final del eje)"), Description("Último corte (m).")]
        public double PkEnd { get; set; } = 0;

        [Category("2. Parámetros"), DisplayName("Anchura del transversal (m)"), Description("Se admiten los puntos a menos de esta distancia del eje a cada lado.")]
        [Limits(0.001, 100000)]
        public double Width { get; set; } = 50;

        [Category("2. Parámetros"), DisplayName("Franja de regresión (m)"), Description("Distancia máxima de un punto a la perpendicular del corte.")]
        [Limits(0, 100000)]
        public double Strip { get; set; } = 5;

        [Category("3. Cortes"), DisplayName("Intervalo (m)"), Description("Un corte cada tantos metros desde el P.K. inicial; 0 = solo el final.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 10;

        [Category("3. Cortes"), DisplayName("Puntos singulares"), Description("Añade un corte al final de cada elemento del eje (el programa de referencia los escribe después de los del intervalo).")]
        public bool Singular { get; set; } = true;

        [Category("3. Cortes"), DisplayName("P.K. exactos"), Description("P.K. concretos separados por «;» (opción «Distancias» de el programa de referencia).")]
        public string Distances { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si el fichero existe se deja una copia .BAK; si no se marca, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Crear transversales con una sección sencilla sobre el terreno (ITTRACONVSEC).</summary>
    public class CrossConvSectionOptions
    {
        [Category("1. Ficheros"), DisplayName("Terreno natural (.TRA)"), Description("Transversales del terreno; los P.K. de la salida son los suyos.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string TerrainFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de salida"), Description("Se escribe con la misma cabecera que el terreno.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Cotas"), DisplayName("Cota del eje (m)"), Description("Cota fija del eje; se ignora si hay rasante.")]
        public double AxisElevation { get; set; } = 0;

        [Category("2. Cotas"), DisplayName("Rasante (.RAS)"), Description("Opcional: la cota del eje es la rasante en cada P.K. más el incremento.")]
        [Editor(typeof(RasOpenEditor), typeof(UITypeEditor))]
        public string GradeFile { get; set; } = "";

        [Category("2. Cotas"), DisplayName("Incremento sobre la rasante (m)"), Description("Se suma a la cota de la rasante.")]
        public double GradeIncrement { get; set; } = 0;

        [Category("3. Peralte"), DisplayName("Peralte izquierdo (%)"), Description("Positivo: sube hacia fuera del eje.")]
        [Limits(-100, 100)]
        public double LeftCant { get; set; } = 2;

        [Category("3. Peralte"), DisplayName("Peralte derecho (%)"), Description("Positivo: sube hacia fuera del eje.")]
        [Limits(-100, 100)]
        public double RightCant { get; set; } = 2;

        [Category("3. Peralte"), DisplayName("Peraltes (.PER)"), Description("Opcional: los peraltes de cada P.K. de un fichero de peraltes (interpolados).")]
        [Editor(typeof(PerOpenEditor), typeof(UITypeEditor))]
        public string CantFile { get; set; } = "";

        [Category("4. Plataforma y taludes"), DisplayName("Plataforma a la izquierda (m)"), Description("Anchura de la plataforma a la izquierda del eje.")]
        [Limits(0, 100000)]
        public double LeftPlatform { get; set; } = 4;

        [Category("4. Plataforma y taludes"), DisplayName("Plataforma a la derecha (m)"), Description("Anchura de la plataforma a la derecha del eje.")]
        [Limits(0, 100000)]
        public double RightPlatform { get; set; } = 4;

        [Category("4. Plataforma y taludes"), DisplayName("Designar la plataforma"), Description("Designa una polilínea dibujada con el eje en X = 0 y la cota respecto al eje en Y; sustituye a las anchuras y al peralte.")]
        public bool DesignatePlatform { get; set; } = false;

        [Category("4. Plataforma y taludes"), DisplayName("Talud de desmonte (H:V)"), Description("Distancia horizontal por unidad de cota: 0,667 sube 1 por 0,667 hacia fuera.")]
        [Limits(0.001, 1000)]
        public double CutSlope { get; set; } = 0.667;

        [Category("4. Plataforma y taludes"), DisplayName("Talud de terraplén (H:V)"), Description("Distancia horizontal por unidad de cota: 1,5 baja 1 por 1,5 hacia fuera.")]
        [Limits(0.001, 1000)]
        public double FillSlope { get; set; } = 1.5;

        [Category("5. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si el fichero existe se deja una copia .BAK; si no se marca, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Interpolar cortes de un .TRA (ITTRAINTERPOLAR).</summary>
    public class CrossInterpolateCadOptions
    {
        [Category("1. Ficheros"), DisplayName("Fichero .TRA de origen"), Description("Transversales en los que se interpolan cortes nuevos.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Fichero .TRA de salida"), Description("Vacío: se modifica el de origen y se deja una copia .BAK.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Cortes"), DisplayName("P.K. inicial (vacío = el del fichero)"), Description("Primer P.K. del intervalo.")]
        public string PkStart { get; set; } = "";

        [Category("2. Cortes"), DisplayName("P.K. final (vacío = el del fichero)"), Description("Último P.K. del intervalo.")]
        public string PkEnd { get; set; } = "";

        [Category("2. Cortes"), DisplayName("Intervalo (m)"), Description("Un corte nuevo en cada múltiplo desde el P.K. inicial que no exista; 0 = ninguno.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 10;

        [Category("2. Cortes"), DisplayName("P.K. concretos"), Description("P.K. separados por «;» donde crear un corte (opción «Distancias»).")]
        public string Distances { get; set; } = "";

        [Category("3. Resultado"), DisplayName("Código de los vértices nuevos"), Description("el programa de referencia escribe «Interpolado».")]
        public string Code { get; set; } = "Interpolado";
    }

    /// <summary>Convertir líneas dibujadas en planta a transversales (ITTRACONVPLANTA).</summary>
    public class CrossConvPlanOptions
    {
        [Category("1. Ficheros y entidades"), DisplayName("Fichero de eje (.EJE)"), Description("Vacío: se designa una polilínea de eje de IM-Terra en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Ficheros y entidades"), DisplayName("Superficie (.SUP/.MDE)"), Description("Vacío: la superficie actual del dibujo.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SurfaceFile { get; set; } = "";

        [Category("1. Ficheros y entidades"), DisplayName("Capas de las líneas"), Description("Capas con las líneas de corte, separadas por «;». Vacío: se designan líneas en el dibujo.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string Layers { get; set; } = "";

        [Category("1. Ficheros y entidades"), DisplayName("Fichero .TRA de salida"), Description("Se escribe sin cabecera, como el programa de referencia.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Opciones"), DisplayName("Redondear P.K."), Description("Redondea el P.K. del cruce con el eje a múltiplos de 0,5 (el programa de referencia).")]
        public bool RoundPk { get; set; } = true;

        [Category("2. Opciones"), DisplayName("Considerar perfiles esviados"), Description("Marca con el código «Esviado» los cortes que se apartan más del ángulo de tolerancia de la normal al eje (el programa de referencia no escribió ese código en la prueba; por eso se pide).")]
        public bool Skewed { get; set; } = false;

        [Category("2. Opciones"), DisplayName("Tolerancia de esviaje (°)"), Description("Ángulo con la normal a partir del cual un corte es esviado.")]
        [Limits(0, 90)]
        public double SkewTolerance { get; set; } = 1;

        [Category("3. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si el fichero existe se deja una copia .BAK; si no se marca, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Convertir perfiles dibujados a transversales (ITTRACONVDIB).</summary>
    public class CrossConvDrawingOptions
    {
        [Category("1. Origen"), DisplayName("Origen"), Description("Una matriz de ITTRADIBUJAR (por su vínculo) o perfiles de otro software por capas.")]
        public OrigenPerfilesDibujados Source { get; set; } = OrigenPerfilesDibujados.Vinculo;

        [Category("1. Origen"), DisplayName("Título de la matriz"), Description("Solo con vínculo: título de la matriz; vacío = se designa una línea de un perfil.")]
        public string Title { get; set; } = "";

        [Category("1. Origen"), DisplayName("Fichero .TRA de salida"), Description("Se escribe sin cabecera, como el programa de referencia.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Capas (otro software)"), DisplayName("Capa del terreno"), Description("Polilíneas del terreno de cada perfil.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string TerrainLayer { get; set; } = "PERTRAN-TERRENO";

        [Category("2. Capas (otro software)"), DisplayName("Capas de los textos"), Description("Capas con los textos del P.K. y de la cota, separadas por «;» (ITTRADIBUJAR pone la cota en la capa de la guitarra).")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string TextLayer { get; set; } = "PERTRAN-TEXTO;PERTRAN-GUITARRA_N";

        [Category("2. Capas (otro software)"), DisplayName("Capa del eje"), Description("Líneas verticales de eje de cada perfil.")]
        [Editor(typeof(LayerNameEditor), typeof(UITypeEditor))]
        public string AxisLayer { get; set; } = "PERTRAN-EJE";

        [Category("2. Capas (otro software)"), DisplayName("Prefijo del P.K."), Description("Texto que precede al número del P.K.")]
        public string PkPrefix { get; set; } = "P.K.=";

        [Category("2. Capas (otro software)"), DisplayName("Prefijo de la cota"), Description("Texto que precede a la cota de referencia.")]
        public string ZPrefix { get; set; } = "Zt=";

        [Category("2. Capas (otro software)"), DisplayName("Referencia de la cota"), Description("A qué punto del perfil corresponde la cota del texto.")]
        public ReferenciaCota Reference { get; set; } = ReferenciaCota.CorteConEje;

        [Category("2. Capas (otro software)"), DisplayName("Altura del punto fijo"), Description("Solo con «Punto fijo»: Y del dibujo del punto del eje al que corresponde la cota.")]
        public double FixedY { get; set; } = 0;

        [Category("2. Capas (otro software)"), DisplayName("Factor vertical"), Description("Exageración vertical del dibujo (escala horizontal / escala vertical).")]
        [Limits(0.0001, 100000)]
        public double VerticalFactor { get; set; } = 1;

        [Category("3. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si el fichero existe se deja una copia .BAK; si no se marca, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Entrada manual de perfiles (ITTRAMANUAL).</summary>
    public class CrossManualOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .TRA"), Description("Fichero que se edita; si no existe, se crea uno nuevo al aceptar.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }
}
