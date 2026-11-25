using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de la cubicación por perfiles (spec 036), con vista previa (PreviewsCrossVolume) y guardadas en AppSettings.Transversales.

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoCubPerfiles
    {
        [Description("Volumen = longitud × media de las dos superficies")] AreasMedias,
        [Description("Volumen = longitud / 3 × (S1 + S2 + raíz de S1·S2)")] Prismatoides
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ListadoCubPerfiles
    {
        [Description("Columnas de el programa de referencia: P.K., superficies y volúmenes acumulados")] Normal,
        [Description("Añade la distancia al P.K. anterior y el volumen de cada intervalo")] PorIntervalo
    }

    /// <summary>Cubicación por perfiles (ITTRAVOLUMEN): volumen entre dos .TRA con los mismos P.K.</summary>
    public class CrossVolumeCadOptions
    {
        [Category("1. Ficheros"), DisplayName("Primer .TRA (terreno inicial)"), Description("Perfiles del terreno de partida.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string FirstFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Segundo .TRA (terreno final)"), Description("Perfiles del terreno final o del proyecto, con los mismos P.K.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string SecondFile { get; set; } = "";

        [Category("2. Intervalo"), DisplayName("P.K. inicial"), Description("0 = desde el primer P.K. común.")]
        public double PkStart { get; set; } = 0;

        [Category("2. Intervalo"), DisplayName("P.K. final"), Description("0 = hasta el último P.K. común.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. Intervalo"), DisplayName("P.K. excluidos"), Description("P.K. que no se cubican, separados por comas (los intervalos que los incluyen no se calculan), como «Intervalos de Cubicación» de el programa de referencia.")]
        public string ExcludedPks { get; set; } = "";

        [Category("3. Cálculo"), DisplayName("Método"), Description("Áreas medias o prismatoides (como el programa de referencia).")]
        public MetodoCubPerfiles Method { get; set; } = MetodoCubPerfiles.AreasMedias;

        [Category("3. Cálculo"), DisplayName("Superficie mínima"), Description("Cada tramo elemental de menos de esta superficie (m²) vale 0, como en el programa de referencia.")]
        [Limits(0, 100000)]
        public double MinArea { get; set; } = 0.2;

        [Category("3. Cálculo"), DisplayName("Espesor de tierra vegetal"), Description("Se rebaja el perfil inicial este espesor antes de calcular; el listado da la superficie y el volumen de tierra vegetal.")]
        [Limits(0, 1000)]
        public double VegThickness { get; set; } = 0;

        [Category("3. Cálculo"), DisplayName("Factor de desmonte"), Description("Esponjamiento: multiplica las superficies de desmonte.")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Factor de terraplén"), Description("Compactación: multiplica las superficies de terraplén.")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Volumen de partida de desmonte"), Description("Volumen acumulado de desmonte en el P.K. inicial.")]
        public double CutStart { get; set; } = 0;

        [Category("3. Cálculo"), DisplayName("Volumen de partida de terraplén"), Description("Volumen acumulado de terraplén en el P.K. inicial.")]
        public double FillStart { get; set; } = 0;

        [Category("3. Cálculo"), DisplayName("Volumen de partida de tierra vegetal"), Description("Volumen acumulado de tierra vegetal en el P.K. inicial.")]
        public double VegStart { get; set; } = 0;

        [Category("4. Taludes"), DisplayName("Taludes verticales"), Description("Si un perfil es más corto, se corta en vertical a ambos lados. Desmarcado, el extremo del más corto se prolonga con el talud hasta cortar al otro.")]
        public bool VerticalSlopes { get; set; } = true;

        [Category("4. Taludes"), DisplayName("Talud de desmonte"), Description("Distancia horizontal por cada unidad de cota en desmonte (0,667 por defecto).")]
        [EnabledIf(nameof(VerticalSlopes), false), Limits(0.001, 1000)]
        public double CutSlope { get; set; } = 0.667;

        [Category("4. Taludes"), DisplayName("Talud de terraplén"), Description("Distancia horizontal por cada unidad de cota en terraplén (1,5 por defecto).")]
        [EnabledIf(nameof(VerticalSlopes), false), Limits(0.001, 1000)]
        public double FillSlope { get; set; } = 1.5;

        [Category("4. Taludes"), DisplayName("Prolongar extremos"), Description("Si el talud no corta al perfil largo, éste se prolonga con sus dos últimos vértices.")]
        [EnabledIf(nameof(VerticalSlopes), false)]
        public bool ExtendEnds { get; set; } = false;

        [Category("4. Taludes"), DisplayName("Código de corte"), Description("Alternativa a los taludes: el extremo del perfil corto se une con el vértice del largo que lleve este código; si no hay, se usa el talud. Vacío = no se usa.")]
        [EnabledIf(nameof(VerticalSlopes), false)]
        public string CutCode { get; set; } = "";

        [Category("5. Eje y fronteras"), DisplayName("Eje (.EJE)"), Description("Eje necesario para la corrección por curvatura y para las fronteras.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("5. Eje y fronteras"), DisplayName("Corrección por curvatura"), Description("Corrige el volumen de las curvas con la fórmula de Pappus (1 − e/R). Es una aproximación: no reproduce la corrección de el programa de referencia en curva.")]
        public bool Curvature { get; set; } = false;

        [Category("5. Eje y fronteras"), DisplayName("Capas de las fronteras"), Description("Capas con polilíneas cerradas en planta que limitan la superficie de cada corte, separadas por «;». Necesitan el eje. Vacío = sin fronteras.")]
        [Editor(typeof(LayerListEditor), typeof(UITypeEditor))]
        public string BoundaryLayers { get; set; } = "";

        [Category("6. Salida"), DisplayName("Listado"), Description("Normal (columnas de el programa de referencia) o con los volúmenes de cada intervalo.")]
        public ListadoCubPerfiles Listing { get; set; } = ListadoCubPerfiles.Normal;

        [Category("6. Salida"), DisplayName("Decimales"), Description("Decimales del listado.")]
        [Limits(0, 6)]
        public int Decimals { get; set; } = 3;

        [Category("6. Salida"), DisplayName("Fichero de salida"), Description("Si se indica, guarda además el listado: CSV (separado por «;») si termina en .csv, texto si no.")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("6. Salida"), DisplayName("Dibujar perfiles"), Description("Dibuja en una matriz los dos perfiles superpuestos con las superficies de desmonte (rojo) y terraplén (verde) de cada P.K. cubicado.")]
        public bool Draw { get; set; } = false;

        [Category("6. Salida"), DisplayName("Prefijo de capas del dibujo"), Description("Las capas del dibujo se nombran con este prefijo (p. ej. CUBIC-DESMONTE).")]
        public string Prefix { get; set; } = "CUBIC";

        [Category("6. Salida"), DisplayName("Altura de texto"), Description("Altura del texto del dibujo.")]
        [Limits(0.01, 1000)]
        public double TextHeight { get; set; } = 1.5;

        /// <summary>P.K. excluidos como números.</summary>
        public HashSet<double> ExcludedSet()
        {
            var r = new HashSet<double>();
            foreach (string s in (ExcludedPks ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double v;
                if (!double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw new FormatException("P.K. excluido no válido: «" + s.Trim() + "».");
                r.Add(v);
            }
            return r;
        }

        /// <summary>Opciones del núcleo; el eje y las fronteras los pone el comando.</summary>
        public CrossVolumeOptions ToCore()
        {
            return new CrossVolumeOptions
            {
                Method = Method == MetodoCubPerfiles.Prismatoides ? CrossVolumeMethod.Prismatoid : CrossVolumeMethod.AverageAreas,
                PkStart = PkStart == 0 ? double.NaN : PkStart, PkEnd = PkEnd == 0 ? double.NaN : PkEnd, ExcludedPks = ExcludedSet(),
                VerticalSlopes = VerticalSlopes, CutSlope = CutSlope, FillSlope = FillSlope, ExtendEnds = ExtendEnds, CutCode = CutCode ?? "",
                VegThickness = VegThickness, MinArea = MinArea, CutFactor = CutFactor, FillFactor = FillFactor, CutStart = CutStart, FillStart = FillStart, VegStart = VegStart,
                Curvature = Curvature
            };
        }
    }
}
