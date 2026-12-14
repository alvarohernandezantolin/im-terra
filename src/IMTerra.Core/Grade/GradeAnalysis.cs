using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Fila de <i>Analizar Puntos en Perfil</i>.</summary>
    public sealed class GradeAnalysisRow
    {
        public double Pk;
        /// <summary>Cota del terreno (NaN si el PK está fuera del perfil).</summary>
        public double Ground = double.NaN;
        public double Elevation;
        /// <summary>Cota roja = terreno − rasante (desmonte +, terraplén −), como el listado de el programa de referencia (D-5).</summary>
        public double Red = double.NaN;
        /// <summary>Pendiente en tanto por uno (cuerda de la rasante dibujada, plan P-1).</summary>
        public double Slope;
    }

    /// <summary>
    /// Rasantes ▸ <i>Analizar Puntos en Perfil</i> (spec 063, RF-1; §82): cota de terreno, de rasante y roja, y pendiente, en una lista de PK.
    /// La pendiente es la de el programa de referencia: la de la cuerda de la rasante dibujada, cuyos acuerdos se discretizan cada <see cref="ChordStep"/> m desde
    /// la tangente de entrada; en el PK inicial, 0 (plan P-1, cuadra con el listado a 5e-7).
    /// </summary>
    public static class GradeAnalysis
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Paso con que el programa de referencia dibuja los acuerdos de la rasante (m).</summary>
        public const double ChordStep = 0.5;

        static double R3(double v) { return Math.Round(v, 3, MidpointRounding.AwayFromZero); }

        /// <summary>
        /// Lista de PK del cuadro: los sueltos, los de un fichero y, si <paramref name="interval"/> &gt; 0, los múltiplos desde
        /// <paramref name="start"/> hasta <paramref name="end"/> (el final no se fuerza, como el programa de referencia). Redondeados a 3 decimales, ordenados y sin repetir.
        /// </summary>
        public static List<double> PkList(IEnumerable<double> loose, double start, double end, double interval, IEnumerable<double> fromFile)
        {
            if (interval < 0 || double.IsNaN(interval)) throw new ArgumentException("El intervalo no puede ser negativo.");
            var all = new List<double>();
            if (loose != null) all.AddRange(loose.Where(v => !double.IsNaN(v)).Select(R3));
            if (fromFile != null) all.AddRange(fromFile.Where(v => !double.IsNaN(v)).Select(R3));
            if (interval > 0)
            {
                if (end < start) throw new ArgumentException("El PK final es menor que el inicial.");
                for (int k = 0; start + k * interval <= end + 1e-9; k++) all.Add(R3(start + k * interval));
            }
            return all.Distinct().OrderBy(v => v).ToList();
        }

        /// <summary>PK leídos de un texto: la primera columna numérica de cada línea (separada por espacios, tabuladores, «;» o «,»).</summary>
        public static List<double> ReadPks(string text)
        {
            var res = new List<double>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                var f = line.Split(new[] { ' ', '\t', ';', ',', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                double v;
                if (f.Length > 0 && double.TryParse(f[0], NumberStyles.Float, Inv, out v)) res.Add(v);
            }
            return res;
        }

        /// <summary>Terreno de un perfil como función del PK: interpolación lineal; NaN fuera del perfil. Admite PK repetidos.</summary>
        public static Func<double, double> Ground(IList<double> pk, IList<double> z)
        {
            var p = pk.ToArray(); var e = z.ToArray();
            return x =>
            {
                if (p.Length == 0 || double.IsNaN(x) || x < p[0] - 1e-9 || x > p[p.Length - 1] + 1e-9) return double.NaN;
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    if (p[i + 1] - p[i] <= 0) continue;
                    if (x >= p[i] - 1e-9 && x <= p[i + 1] + 1e-9) return e[i] + (e[i + 1] - e[i]) * (x - p[i]) / (p[i + 1] - p[i]);
                }
                return Math.Abs(x - p[0]) <= 1e-9 ? e[0] : double.NaN;
            };
        }

        /// <summary>Vértice cuyo acuerdo contiene el PK (-1 si el PK está en una recta), con el mismo criterio que <see cref="GradeQuery.Eval"/>.</summary>
        static int CurveAt(GradeLine line, double pk)
        {
            var vs = line.Vertices;
            for (int i = 1; i < vs.Count - 1; i++)
            {
                var v = vs[i];
                if (v.Curve == GradeCurve.None || v.Parameter == 0 || v.Tangent <= 0) continue;
                if (pk >= v.Pk - v.Tangent && pk <= v.Pk + v.Tangent) return i;
            }
            return -1;
        }

        /// <summary>Pendiente de el programa de referencia en el PK: la del tramo de la rasante dibujada que lo contiene (acuerdos cada 0,5 m); 0 en el PK inicial.</summary>
        public static double ChordSlope(GradeLine line, double pk)
        {
            if (line.Vertices.Count < 2 || pk <= line.StartPk + 1e-9) return 0;
            int k = CurveAt(line, pk);
            if (k < 0) return GradeQuery.SlopeAt(line, pk);
            var v = line.Vertices[k];
            double te = v.Pk - v.Tangent, ts = v.Pk + v.Tangent;
            double a = te + Math.Floor((pk - te) / ChordStep) * ChordStep;
            if (a > pk) a -= ChordStep;
            double b = Math.Min(a + ChordStep, ts);
            if (b - a < 1e-9) { b = a; a = Math.Max(te, a - ChordStep); }
            return (GradeQuery.ElevationAt(line, b) - GradeQuery.ElevationAt(line, a)) / (b - a);
        }

        /// <summary>Filas del listado; un PK fuera de la rasante no se lista y va a <paramref name="warnings"/>; fuera del perfil, sin terreno y con aviso.</summary>
        public static List<GradeAnalysisRow> Rows(GradeLine line, Func<double, double> ground, IList<double> pks, List<string> warnings)
        {
            var rows = new List<GradeAnalysisRow>();
            foreach (double pk in pks)
            {
                double z = GradeQuery.ElevationAt(line, pk);
                if (double.IsNaN(z)) { if (warnings != null) warnings.Add("El PK " + pk.ToString("0.000", Inv) + " está fuera de la rasante."); continue; }
                var r = new GradeAnalysisRow { Pk = pk, Elevation = z, Slope = ChordSlope(line, pk) };
                double g = ground == null ? double.NaN : ground(pk);
                if (double.IsNaN(g)) { if (warnings != null) warnings.Add("El PK " + pk.ToString("0.000", Inv) + " está fuera del perfil del terreno."); }
                else { r.Ground = g; r.Red = g - z; }
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>El listado «Listado de Puntos en Perfil» con las columnas y decimales de el programa de referencia.</summary>
        public static ListingTable ToTable(List<GradeAnalysisRow> rows)
        {
            var t = new ListingTable("Listado de Puntos en Perfil");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Terreno", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Rasante", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Roja", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Pendiente", ListingAlign.Right, 9));
            foreach (var r in rows) t.AddRow(r.Pk, r.Ground, r.Elevation, r.Red, r.Slope);
            return t;
        }
    }
}
