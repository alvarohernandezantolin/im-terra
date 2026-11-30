using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Globalization;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Listados de replanteo por segmento (spec 027b): ITREPSEGMENTO e ITREPTRANSVERSALES. Las bases, el método, la unidad y el fichero de salida son los de la 027a
    // (StakeBasesOptions); se guardan en AppSettings.Replanteo.

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum ListadoSegmento
    {
        [Description("Líneas: PK, desplazamiento, X, Y, Z y código de las líneas de la sección elegidas (Replanteo de Líneas)")] Lineas,
        [Description("Cotas: una fila por PK y una columna por línea (Listado de Cotas)")] Cotas,
        [Description("Plataformas: vértices de la plataforma con cota de rasante y de terreno, cota roja y pendiente")] Plataformas,
        [Description("Cunetas: borde exterior (98) y fondo (97) con cota de rasante y de terreno")] Cunetas,
        [Description("Taludes: cabezas y pies de talud contra el terreno (200)")] Taludes,
        [Description("Capas: cota de la rasante o de una capa de firme a las distancias al eje que se indiquen")] Capas
    }

    /// <summary>Listado de replanteo de un segmento (ITREPSEGMENTO).</summary>
    public class SegmentStakeCadOptions : StakeBasesOptions
    {
        [Category("2. Segmento"), DisplayName("Listado"), Description("Qué listado se saca del segmento. Las bases solo se usan en Líneas y Capas.")]
        public ListadoSegmento Listing { get; set; } = ListadoSegmento.Lineas;

        [Category("2. Segmento"), DisplayName("Fichero .ITSEG"), Description("Segmento con eje, rasante y sección tipo (.ITSEC); el peralte y el sobreancho, de sus .PER y .SOB. Cunetas, Taludes y Plataformas usan además sus transversales del terreno (.TRA).")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("3. P.K."), DisplayName("P.K. inicial"), Description("Primer P.K. del listado. Menor que el del eje: se toma el del eje.")]
        public double PkStart { get; set; } = 0;

        [Category("3. P.K."), DisplayName("P.K. final"), Description("Último P.K. 0: el final del eje.")]
        public double PkEnd { get; set; } = 0;

        [Category("3. P.K."), DisplayName("Intervalo en recta (m)"), Description("Distancia entre P.K. desde el inicial. 0: sin intervalo (en Cotas, los P.K. de las transversales del segmento).")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 10;

        [Category("3. P.K."), DisplayName("Intervalo en curva (m)"), Description("Intervalo en arcos y clotoides, contado desde el inicio de cada tramo curvo. 0: el mismo que en recta.")]
        [Limits(0, 100000)]
        public double CurveInterval { get; set; } = 0;

        [Category("3. P.K."), DisplayName("Puntos singulares"), Description("Añade los inicios de los elementos del eje y su final.")]
        public bool Singular { get; set; } = true;

        [Category("3. P.K."), DisplayName("P.K. adicionales"), Description("Otros P.K. que se quieren, separados por «;», por ejemplo: 33,5; 120.25.")]
        public string ExtraPks { get; set; } = "";

        [Category("31. Líneas"), DisplayName("Lado"), Description("Líneas de la izquierda, de la derecha o de ambos lados (el eje sale siempre que esté elegido).")]
        public LadoReplanteo Side { get; set; } = LadoReplanteo.Ambos;

        [Category("31. Líneas"), DisplayName("Eje"), Description("El vértice del eje (código «Eje»).")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Cotas)]
        public bool AxisLine { get; set; } = true;

        [Category("31. Líneas"), DisplayName("Carriles"), Description("Borde exterior de cada carril, numerado desde el eje («Carril 1»).")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Cotas)]
        public bool Lanes { get; set; } = true;

        [Category("31. Líneas"), DisplayName("Arcenes"), Description("Borde exterior de cada arcén («Arcén 1»).")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Cotas)]
        public bool Shoulders { get; set; } = true;

        [Category("31. Líneas"), DisplayName("Bermas"), Description("Borde exterior de cada berma («Berma 1»).")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Cotas)]
        public bool Verges { get; set; } = true;

        [Category("31. Líneas"), DisplayName("Pie de firme"), Description("El pie de la cara del firme («PF»).")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Cotas)]
        public bool FirmEdges { get; set; } = true;

        [Category("31. Líneas"), DisplayName("Cunetas"), Description("Borde exterior de la cuneta («Cun»); en la tabla de cotas, también su fondo.")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Cotas)]
        public bool Ditches { get; set; } = true;

        [Category("31. Líneas"), DisplayName("Cabeza y pie de talud"), Description("El punto donde cada talud corta al terreno («CPT»).")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Cotas)]
        public bool SlopeToes { get; set; } = true;

        [Category("32. Cotas y capas"), DisplayName("Capa de firme"), Description("Vacío o «Rasante»: la rasante. El nombre de una capa de la sección da su cara superior (la primera capa coincide con la rasante); «Subrasante», el firme entero. Solo baja las líneas de la plataforma.")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Capas)]
        public string Layer { get; set; } = "";

        [Category("32. Cotas y capas"), DisplayName("Espesor (m)"), Description("Se resta además a la cota (negativo: la sube).")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Lineas, ListadoSegmento.Capas), Limits(-1000, 1000)]
        public double Thickness { get; set; } = 0;

        [Category("32. Cotas y capas"), DisplayName("Distancias al eje"), Description("Distancias con signo (negativas a la izquierda) separadas por «;», por ejemplo: -5; 0; 5.")]
        [EnabledIf(nameof(Listing), ListadoSegmento.Capas)]
        public string Distances { get; set; } = "-3.5; 0; 3.5";

        /// <summary>Números de una lista separada por «;» (admite coma decimal).</summary>
        public static List<double> Numbers(string text, string what)
        {
            var res = new List<double>();
            foreach (string s in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (s.Trim().Length == 0) continue;
                double v;
                if (!double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw new FormatException(what + " no válido: «" + s.Trim() + "».");
                res.Add(v);
            }
            return res;
        }

        public SegmentStationOptions Stations()
        {
            return new SegmentStationOptions { PkStart = PkStart, PkEnd = PkEnd, Interval = Interval, CurveInterval = CurveInterval, Singular = Singular, Extra = Numbers(ExtraPks, "P.K. adicional") };
        }

        public SegmentLineSelection Selection()
        {
            return new SegmentLineSelection { Axis = AxisLine, Lanes = Lanes, Shoulders = Shoulders, Verges = Verges, FirmEdges = FirmEdges, Ditches = Ditches, Slopes = SlopeToes, Side = (StakeSide)(int)Side };
        }
    }

    /// <summary>Replanteo de transversales (ITREPTRANSVERSALES).</summary>
    public class TraStakeCadOptions : StakeBasesOptions
    {
        [Category("2. Datos"), DisplayName("Fichero de eje"), Description("Eje (.EJE) o segmento (.ITSEG). Vacío: se pide designar la polilínea del eje en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("2. Datos"), DisplayName("Fichero .TRA"), Description("Perfiles transversales de los que se toman los puntos.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";

        [Category("3. Puntos"), DisplayName("P.K. inicial"), Description("Primer P.K. del .TRA que se replantea.")]
        public double PkStart { get; set; } = 0;

        [Category("3. Puntos"), DisplayName("P.K. final"), Description("Último P.K. 0: el último del fichero.")]
        public double PkEnd { get; set; } = 0;

        [Category("3. Puntos"), DisplayName("Códigos"), Description("Códigos de los vértices que se replantean, separados por «;». Vacío: todos. El resumen dice cuáles hay en el fichero.")]
        public string Codes { get; set; } = "";

        [Category("3. Puntos"), DisplayName("Lado"), Description("Vértices a la izquierda del eje, a la derecha o ambos.")]
        public LadoReplanteo Side { get; set; } = LadoReplanteo.Ambos;

        public TraStakeoutOptions ToCore()
        {
            var o = new TraStakeoutOptions { PkStart = PkStart, PkEnd = PkEnd, Side = (StakeSide)(int)Side };
            foreach (string c in (Codes ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                if (c.Trim().Length > 0) o.Codes.Add(c.Trim());
            return o;
        }
    }
}
