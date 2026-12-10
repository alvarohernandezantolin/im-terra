using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Un cruce entre dos ejes: sus índices en el conjunto, el punto y el PK en cada uno.</summary>
    public sealed class AxisCrossing
    {
        public int First, Second;
        public double X, Y, Pk1, Pk2;
    }

    /// <summary>Un rótulo (MTEXT) de «Dibujar Intersecciones»: punto de inserción, contenido y altura.</summary>
    public sealed class AxisLabel
    {
        public double X, Y, Height;
        public string Text;
    }

    /// <summary>
    /// Intersecciones entre ejes (spec 062, RF-2 y RF-3; §78.2 de Funciones_probadas.md). Rectas con rectas, en forma cerrada; con arcos y clotoides,
    /// por cuerdas de ≈ 1 m y afinado con Newton sobre las abscisas de ambos elementos.
    /// </summary>
    public static class AxisIntersections
    {
        const double Tol = 1e-9;

        /// <summary>Cruces entre dos ejes, ordenados por el PK del primero. Un cruce justo en un nodo se da una sola vez.</summary>
        public static List<AxisCrossing> Between(PlanAxis a, PlanAxis b)
        {
            var res = new List<AxisCrossing>();
            if (a == null || b == null || ReferenceEquals(a, b) || a.Elements.Count == 0 || b.Elements.Count == 0) return res;
            foreach (var ea in a.Elements)
                foreach (var eb in b.Elements)
                    Cross(ea, eb, res);
            // duplicados en los nodos
            var uniq = new List<AxisCrossing>();
            foreach (var c in res)
            {
                bool dup = false;
                foreach (var u in uniq) if (Math.Abs(u.X - c.X) < 1e-6 && Math.Abs(u.Y - c.Y) < 1e-6) { dup = true; break; }
                if (!dup) uniq.Add(c);
            }
            uniq.Sort((p, q) => p.Pk1.CompareTo(q.Pk1));
            return uniq;
        }

        /// <summary>Los cruces de cada pareja (i &lt; j) del conjunto, en el orden de la lista.</summary>
        public static List<AxisCrossing> All(IList<PlanAxis> axes)
        {
            var res = new List<AxisCrossing>();
            for (int i = 0; i < axes.Count; i++)
                for (int j = i + 1; j < axes.Count; j++)
                    foreach (var c in Between(axes[i], axes[j])) { c.First = i; c.Second = j; res.Add(c); }
            return res;
        }

        /// <summary>
        /// Los rótulos de «Dibujar Todo»: primero los extremos de cada eje (inicio y fin) si se piden, después un rótulo por cruce
        /// «Eje(PK, -)\PEje(PK, -)» (sin cota). Altura = <paramref name="textHeight"/> × escala/1000.
        /// </summary>
        public static List<AxisLabel> Labels(IList<PlanAxis> axes, IList<AxisCrossing> crossings, bool includeEnds, double textHeight, double scale)
        {
            var res = new List<AxisLabel>();
            double h = textHeight * scale / 1000.0;
            if (includeEnds)
                foreach (var a in axes)
                {
                    if (a.Elements.Count == 0) continue;
                    var f = a.Elements[0];
                    res.Add(new AxisLabel { X = f.X, Y = f.Y, Height = h, Text = Item(a.Name, a.StartPk) });
                    double ex, ey; a.EndPoint(out ex, out ey);
                    res.Add(new AxisLabel { X = ex, Y = ey, Height = h, Text = Item(a.Name, a.EndPk) });
                }
            foreach (var c in crossings)
                res.Add(new AxisLabel { X = c.X, Y = c.Y, Height = h, Text = Item(axes[c.First].Name, c.Pk1) + "\\P" + Item(axes[c.Second].Name, c.Pk2) });
            return res;
        }

        static string Item(string name, double pk) { return name + "(" + pk.ToString("0.000", CultureInfo.InvariantCulture) + ", -)"; }

        /// <summary>El listado de la ventana «Interseccion de Ejes»; la cota y la diferencia de cota son «-» mientras no haya rasantes.</summary>
        public static ListingTable ToTable(IList<PlanAxis> axes, IList<AxisCrossing> crossings)
        {
            var t = new ListingTable("Interseccion de Ejes");
            t.Columns.Add(new ListingColumn("Eje 1"));
            t.Columns.Add(new ListingColumn("P.K. 1", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Rasante", ListingAlign.Right));
            t.Columns.Add(new ListingColumn("Coord. X", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Coord. Y", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Dif. Z", ListingAlign.Right));
            t.Columns.Add(new ListingColumn("Eje"));
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Rasante", ListingAlign.Right));
            foreach (var c in crossings) t.AddRow(axes[c.First].Name, c.Pk1, "-", c.X, c.Y, "-", axes[c.Second].Name, c.Pk2, "-");
            return t;
        }

        // ------------------------------------------------------------------ pares de elementos

        static void Cross(AxisElement ea, AxisElement eb, List<AxisCrossing> res)
        {
            if (ea.Kind == AxisKind.Line && eb.Kind == AxisKind.Line) { CrossLines(ea, eb, res); return; }
            double ax0, ay0, ax1, ay1, bx0, by0, bx1, by1;
            Box(ea, out ax0, out ay0, out ax1, out ay1);
            Box(eb, out bx0, out by0, out bx1, out by1);
            if (ax1 < bx0 || bx1 < ax0 || ay1 < by0 || by1 < ay0) return;
            int na = Math.Max(4, (int)Math.Ceiling(ea.Length)), nb = Math.Max(4, (int)Math.Ceiling(eb.Length));
            var pa = Sample(ea, na); var pb = Sample(eb, nb);
            for (int i = 0; i < na; i++)
            {
                double x0 = Math.Min(pa[i][0], pa[i + 1][0]) - 1e-6, x1 = Math.Max(pa[i][0], pa[i + 1][0]) + 1e-6;
                double y0 = Math.Min(pa[i][1], pa[i + 1][1]) - 1e-6, y1 = Math.Max(pa[i][1], pa[i + 1][1]) + 1e-6;
                if (x1 < bx0 || bx1 < x0 || y1 < by0 || by1 < y0) continue;
                for (int j = 0; j < nb; j++)
                {
                    double u, v;
                    if (!Segments(pa[i], pa[i + 1], pb[j], pb[j + 1], out u, out v)) continue;
                    double s1 = (i + u) * ea.Length / na, s2 = (j + v) * eb.Length / nb;
                    if (Refine(ea, eb, ref s1, ref s2)) Add(ea, eb, s1, s2, res);
                }
            }
        }

        static void CrossLines(AxisElement ea, AxisElement eb, List<AxisCrossing> res)
        {
            double a1 = AxisMath.GonToRad(ea.Azimuth), a2 = AxisMath.GonToRad(eb.Azimuth);
            double d1x = Math.Sin(a1), d1y = Math.Cos(a1), d2x = Math.Sin(a2), d2y = Math.Cos(a2);
            double den = d1x * d2y - d1y * d2x;
            if (Math.Abs(den) < 1e-12) return; // paralelas o coincidentes
            double wx = eb.X - ea.X, wy = eb.Y - ea.Y;
            double s1 = (wx * d2y - wy * d2x) / den, s2 = (wx * d1y - wy * d1x) / den;
            if (s1 < -Tol || s1 > ea.Length + Tol || s2 < -Tol || s2 > eb.Length + Tol) return;
            Add(ea, eb, Math.Min(Math.Max(s1, 0), ea.Length), Math.Min(Math.Max(s2, 0), eb.Length), res);
        }

        static void Add(AxisElement ea, AxisElement eb, double s1, double s2, List<AxisCrossing> res)
        {
            double x, y, az; ea.PointAt(s1, out x, out y, out az);
            res.Add(new AxisCrossing { X = x, Y = y, Pk1 = ea.Pk + s1, Pk2 = eb.Pk + s2 });
        }

        static double[][] Sample(AxisElement e, int n)
        {
            var p = new double[n + 1][];
            for (int i = 0; i <= n; i++) { double x, y, az; e.PointAt(e.Length * i / n, out x, out y, out az); p[i] = new[] { x, y }; }
            return p;
        }

        /// <summary>Caja envolvente aproximada (muestreo en 16 puntos más una holgura según la flecha máxima de las cuerdas).</summary>
        static void Box(AxisElement e, out double x0, out double y0, out double x1, out double y1)
        {
            x0 = y0 = double.MaxValue; x1 = y1 = double.MinValue;
            int n = Math.Max(16, (int)Math.Ceiling(e.Length / 5));
            for (int i = 0; i <= n; i++)
            {
                double x, y, az; e.PointAt(e.Length * i / n, out x, out y, out az);
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
            }
            double pad = e.Kind == AxisKind.Line ? 1e-6 : Math.Max(1e-3, e.Length / n * 0.5);
            x0 -= pad; y0 -= pad; x1 += pad; y1 += pad;
        }

        static bool Segments(double[] p, double[] q, double[] r, double[] s, out double u, out double v)
        {
            u = v = 0;
            double d1x = q[0] - p[0], d1y = q[1] - p[1], d2x = s[0] - r[0], d2y = s[1] - r[1];
            double den = d1x * d2y - d1y * d2x;
            if (Math.Abs(den) < 1e-14) return false;
            double wx = r[0] - p[0], wy = r[1] - p[1];
            u = (wx * d2y - wy * d2x) / den; v = (wx * d1y - wy * d1x) / den;
            const double e = 1e-9;
            return u >= -e && u <= 1 + e && v >= -e && v <= 1 + e;
        }

        /// <summary>Newton sobre (s1, s2) hasta que los dos puntos coinciden; false si no converge o se sale del elemento.</summary>
        static bool Refine(AxisElement ea, AxisElement eb, ref double s1, ref double s2)
        {
            for (int it = 0; it < 30; it++)
            {
                double x1, y1, az1, x2, y2, az2;
                ea.PointAt(s1, out x1, out y1, out az1); eb.PointAt(s2, out x2, out y2, out az2);
                double fx = x1 - x2, fy = y1 - y2;
                if (Math.Sqrt(fx * fx + fy * fy) < 1e-11) break;
                double a1 = AxisMath.GonToRad(az1), a2 = AxisMath.GonToRad(az2);
                double t1x = Math.Sin(a1), t1y = Math.Cos(a1), t2x = Math.Sin(a2), t2y = Math.Cos(a2);
                double det = -t1x * t2y + t2x * t1y;
                if (Math.Abs(det) < 1e-12) return false;
                double d1 = (fx * t2y - t2x * fy) / det, d2 = (-t1x * fy + fx * t1y) / det;
                s1 = Math.Min(Math.Max(s1 + d1, 0), ea.Length); s2 = Math.Min(Math.Max(s2 + d2, 0), eb.Length);
                if (Math.Abs(d1) < 1e-13 && Math.Abs(d2) < 1e-13) break;
            }
            double ax, ay, aa, bx, by, ba;
            ea.PointAt(s1, out ax, out ay, out aa); eb.PointAt(s2, out bx, out by, out ba);
            return Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by)) < 1e-7;
        }
    }
}
