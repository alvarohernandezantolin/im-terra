using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Polilínea (distancia, cota) de un terreno o una rasante para las filas de la guitarra.</summary>
    public sealed class GuitarLine
    {
        public List<double> D = new List<double>(), Z = new List<double>();

        public GuitarLine Add(double d, double z) { D.Add(d); Z.Add(z); return this; }

        public int Count { get { return D.Count; } }

        /// <summary>Cota a la distancia <paramref name="d"/> (interpolación lineal); NaN fuera del rango.</summary>
        public double ZAt(double d)
        {
            int n = D.Count;
            if (n == 0 || d < D[0] - 1e-9 || d > D[n - 1] + 1e-9) return double.NaN;
            for (int i = 0; i + 1 < n; i++)
                if (d <= D[i + 1] + 1e-9)
                {
                    double len = D[i + 1] - D[i];
                    return len < 1e-12 ? Z[i + 1] : Z[i] + (Z[i + 1] - Z[i]) * (d - D[i]) / len;
                }
            return Z[n - 1];
        }
    }

    /// <summary>Tramo recto de la rasante: distancias de sus extremos y pendiente en %.</summary>
    public sealed class GuitarSlopeSpan
    {
        public double D0, D1, SlopePercent;
    }

    /// <summary>Datos del eje en una distancia: radio (0 = recta; signo según el sentido), peralte (%), sobreancho y acimut (grados).</summary>
    public sealed class GuitarAxisInfo
    {
        public double Radius, Cant, Widening, AzimuthDeg;
    }

    /// <summary>Entrada de cálculo de las filas de una guitarra (spec 035, RF-4).</summary>
    public sealed class GuitarData
    {
        /// <summary>Distancias de las marcas, ordenadas; los puntos singulares pueden repetirse, como en el programa de referencia [APP §46].</summary>
        public List<double> Marks = new List<double>();
        public double StartPk;
        public GuitarLine Terrain, Terrain2, Grade, Grade2;
        /// <summary>Códigos de los vértices (transversales).</summary>
        public Func<double, string> CodeAt;
        public string ProfileNumber = "";
        /// <summary>Datos del eje; <c>null</c> si no hay eje.</summary>
        public Func<double, GuitarAxisInfo> Axis;
        /// <summary>
        /// Tramos de la rasante con su pendiente (%) tal como los define el eje de la rasante (alineación recta entre vértices, no la curva acordada) [APP §46];
        /// si es <c>null</c> se usan los segmentos de la polilínea de la rasante.
        /// </summary>
        public List<GuitarSlopeSpan> GradeSlopes;
    }

    /// <summary>Texto de una fila en una distancia (o en un tramo si <see cref="D2"/> no es NaN).</summary>
    public sealed class GuitarCell
    {
        public double D, D2 = double.NaN;
        public string Text = "";
        public bool IsSpan { get { return !double.IsNaN(D2); } }
    }

    /// <summary>Calcula los textos de cada elemento de la guitarra [APP §46; manual cap. 9 pp. 240-267].</summary>
    public static class GuitarRows
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const double Eps = 1e-9;

        public static string F(double v, int dec)
        {
            string s = v.ToString("F" + dec, Inv);
            if (s.StartsWith("-") && s.Trim('-', '0', '.').Length == 0) s = s.Substring(1);   // sin «-0.000»
            return s;
        }

        /// <summary>Marcas distintas (los puntos repetidos cuentan una vez).</summary>
        public static List<double> DistinctMarks(IList<double> marks, double tol = Eps)
        {
            var r = new List<double>();
            foreach (double m in marks) if (r.Count == 0 || Math.Abs(m - r[r.Count - 1]) > tol) r.Add(m);
            return r;
        }

        public static List<GuitarCell> Compute(GuitarElement e, GuitarData d, List<string> warnings)
        {
            var res = new List<GuitarCell>();
            Func<string, bool> need = what => { if (warnings != null) warnings.Add("«" + e.Title + "»: falta " + what + "."); return false; };
            int dec = e.Decimals;
            switch (e.Type)
            {
                case GuitarElementType.Terrain:
                    { var l = e.Second ? d.Terrain2 : d.Terrain; if (l == null || l.Count == 0) { need(e.Second ? "el segundo terreno" : "el terreno"); break; } foreach (double m in d.Marks) Add(res, m, l.ZAt(m), dec); break; }
                case GuitarElementType.Grade:
                    { var l = e.Second ? d.Grade2 : d.Grade; if (l == null || l.Count == 0) { need(e.Second ? "la segunda rasante" : "la rasante"); break; } foreach (double m in d.Marks) Add(res, m, l.ZAt(m), dec); break; }
                case GuitarElementType.OriginDistance:
                    foreach (double m in d.Marks) res.Add(new GuitarCell { D = m, Text = F(m, dec) });
                    break;
                case GuitarElementType.PartialDistance:
                    {
                        // el programa de referencia escribe 0.000 en la primera marca y después, en cada marca que dista más de 1,5 mm de la anterior, la distancia a ella [APP §46]
                        var u = DistinctMarks(d.Marks, 0.0015);
                        if (u.Count > 0) res.Add(new GuitarCell { D = u[0], Text = F(0, dec) });
                        for (int i = 1; i < u.Count; i++) res.Add(new GuitarCell { D = u[i], Text = F(u[i] - u[i - 1], dec) });
                        break;
                    }
                case GuitarElementType.FillRed:
                case GuitarElementType.CutRed:
                    {
                        if (!Has(d.Terrain) || !Has(d.Grade)) { need("el terreno o la rasante"); break; }
                        foreach (double m in d.Marks)
                        {
                            double diff = d.Grade.ZAt(m) - d.Terrain.ZAt(m);
                            if (double.IsNaN(diff)) continue;
                            // Terraplén si la rasante queda por encima del terreno; desmonte en otro caso [APP §46]
                            if (e.Type == GuitarElementType.FillRed ? diff > 0 : diff <= 0) res.Add(new GuitarCell { D = m, Text = F(Math.Abs(diff), dec) });
                        }
                        break;
                    }
                case GuitarElementType.Slopes:
                    {
                        var spans = d.GradeSlopes;
                        if (spans == null)
                        {
                            if (!Has(d.Grade)) { need("la rasante"); break; }
                            spans = new List<GuitarSlopeSpan>();
                            for (int i = 0; i + 1 < d.Grade.Count; i++)
                            {
                                double len = d.Grade.D[i + 1] - d.Grade.D[i];
                                if (len >= Eps) spans.Add(new GuitarSlopeSpan { D0 = d.Grade.D[i], D1 = d.Grade.D[i + 1], SlopePercent = (d.Grade.Z[i + 1] - d.Grade.Z[i]) / len * 100 });
                            }
                        }
                        foreach (var sp in spans)
                            res.Add(new GuitarCell { D = sp.D0, D2 = sp.D1, Text = "i = " + F(sp.SlopePercent, dec) + "%  d = " + F(sp.D1 - sp.D0, 3) });
                        break;
                    }
                case GuitarElementType.Kilometrage:
                    foreach (double m in d.Marks) res.Add(new GuitarCell { D = m, Text = GeomUtil.FormatPk(d.StartPk + m, dec) });
                    break;
                case GuitarElementType.Distance3D:
                    {
                        if (!Has(d.Terrain)) { need("el terreno"); break; }
                        foreach (double m in d.Marks) res.Add(new GuitarCell { D = m, Text = F(Length3D(d.Terrain, m), dec) });
                        break;
                    }
                case GuitarElementType.GradeAngles:
                case GuitarElementType.SlopeDifference:
                    {
                        if (!Has(d.Grade)) { need("la rasante"); break; }
                        for (int i = 1; i + 1 < d.Grade.Count; i++)
                        {
                            double l1 = d.Grade.D[i] - d.Grade.D[i - 1], l2 = d.Grade.D[i + 1] - d.Grade.D[i];
                            if (l1 < Eps || l2 < Eps) continue;
                            double s1 = (d.Grade.Z[i] - d.Grade.Z[i - 1]) / l1, s2 = (d.Grade.Z[i + 1] - d.Grade.Z[i]) / l2;
                            double v = e.Type == GuitarElementType.SlopeDifference ? (s2 - s1) * 100 : (Math.Atan(s2) - Math.Atan(s1)) * 180 / Math.PI;
                            res.Add(new GuitarCell { D = d.Grade.D[i], Text = F(v, dec) + (e.Type == GuitarElementType.SlopeDifference ? "%" : "º") });
                        }
                        break;
                    }
                case GuitarElementType.TerrainSlopes:
                    {
                        if (!Has(d.Terrain)) { need("el terreno"); break; }
                        var u = DistinctMarks(d.Marks);
                        for (int i = 1; i < u.Count; i++)
                        {
                            double len = u[i] - u[i - 1], z1 = d.Terrain.ZAt(u[i - 1]), z2 = d.Terrain.ZAt(u[i]);
                            if (len < Eps || double.IsNaN(z1) || double.IsNaN(z2)) continue;
                            res.Add(new GuitarCell { D = u[i - 1], D2 = u[i], Text = F((z2 - z1) / len * 100, dec) + "%" });
                        }
                        break;
                    }
                case GuitarElementType.GradeTerrain:
                    {
                        if (!Has(d.Terrain) || !Has(d.Grade)) { need("el terreno o la rasante"); break; }
                        foreach (double m in d.Marks)
                        {
                            double g = d.Grade.ZAt(m), t = d.Terrain.ZAt(m);
                            if (!double.IsNaN(g) && !double.IsNaN(t)) res.Add(new GuitarCell { D = m, Text = F(g, dec) + "/" + F(t, dec) });
                        }
                        break;
                    }
                case GuitarElementType.ProfileNumber:
                    res.Add(new GuitarCell { D = d.Marks.Count > 0 ? d.Marks[0] : 0, Text = d.ProfileNumber ?? "" });
                    break;
                case GuitarElementType.Codes:
                    if (d.CodeAt == null) { need("los códigos"); break; }
                    foreach (double m in d.Marks) res.Add(new GuitarCell { D = m, Text = d.CodeAt(m) ?? "" });
                    break;
                case GuitarElementType.Curvature:
                case GuitarElementType.Cant:
                case GuitarElementType.Widening:
                case GuitarElementType.TurnAngles:
                    {
                        if (d.Axis == null) { need("el eje"); break; }
                        foreach (double m in d.Marks)
                        {
                            var a = d.Axis(m); if (a == null) continue;
                            string s;
                            if (e.Type == GuitarElementType.Curvature) { if (Math.Abs(a.Radius) < Eps) continue; s = "R=" + F(Math.Abs(a.Radius), 0); }
                            else if (e.Type == GuitarElementType.Cant) s = F(a.Cant, Math.Min(dec, 2)) + "%";
                            else if (e.Type == GuitarElementType.Widening) { if (Math.Abs(a.Widening) < Eps) continue; s = F(a.Widening, dec); }
                            else
                            {
                                var b = d.Axis(m + 0.001); var c = d.Axis(m - 0.001);
                                if (b == null || c == null) continue;
                                double turn = b.AzimuthDeg - c.AzimuthDeg;
                                while (turn > 180) turn -= 360; while (turn < -180) turn += 360;
                                if (Math.Abs(turn) < 1e-4) continue;
                                s = F(turn, Math.Min(dec, 2)) + "º";
                            }
                            res.Add(new GuitarCell { D = m, Text = s });
                        }
                        break;
                    }
                case GuitarElementType.User:
                    foreach (double m in d.Marks) res.Add(new GuitarCell { D = m, Text = e.Text ?? "" });
                    break;
                case GuitarElementType.Parametric:
                    foreach (double m in d.Marks)
                    {
                        double z = Has(d.Terrain) ? d.Terrain.ZAt(m) : double.NaN;
                        string s = (e.Text ?? "").Replace("%P", GeomUtil.FormatPk(d.StartPk + m, 3)).Replace("%D", F(m, 3)).Replace("%Z", double.IsNaN(z) ? "" : F(z, dec));
                        res.Add(new GuitarCell { D = m, Text = s });
                    }
                    break;
                default:
                    break;
            }
            return res;
        }

        static bool Has(GuitarLine l) { return l != null && l.Count > 0; }

        static void Add(List<GuitarCell> res, double m, double z, int dec)
        {
            if (!double.IsNaN(z)) res.Add(new GuitarCell { D = m, Text = F(z, dec) });
        }

        /// <summary>Longitud 3D acumulada del terreno hasta la distancia <paramref name="m"/>.</summary>
        static double Length3D(GuitarLine t, double m)
        {
            double acc = 0;
            for (int i = 0; i + 1 < t.Count; i++)
            {
                double x0 = t.D[i], x1 = t.D[i + 1];
                if (m <= x0 + Eps) break;
                double xe = Math.Min(m, x1), len = x1 - x0;
                double ze = len < Eps ? t.Z[i + 1] : t.Z[i] + (t.Z[i + 1] - t.Z[i]) * (xe - x0) / len;
                acc += Math.Sqrt((xe - x0) * (xe - x0) + (ze - t.Z[i]) * (ze - t.Z[i]));
                if (m <= x1 + Eps) break;
            }
            return acc;
        }

        /// <summary>Elementos con datos que faltan en el conjunto (para avisar antes de dibujar).</summary>
        public static List<string> Missing(GuitarDefinition g, GuitarData d)
        {
            var w = new List<string>();
            foreach (var e in g.Active) Compute(e, d, w);
            return w;
        }
    }
}
