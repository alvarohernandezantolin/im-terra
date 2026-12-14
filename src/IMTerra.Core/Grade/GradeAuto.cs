using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Datos del cuadro «Rasante Automática» de el programa de referencia (§82; por defecto diferencia 1, pendiente 5 % y tangente 25).</summary>
    public sealed class GradeAutoRequest
    {
        public double PkStart, PkEnd, ElevationStart, ElevationEnd;
        public double MaxDifference = 1, MaxSlopePercent = 5, MinTangent = 25;
    }

    /// <summary>Resultado: la rasante y su informe, con lo que no cumple.</summary>
    public sealed class GradeAutoReport
    {
        public GradeLine Line;
        public GradeAutoRequest Request;
        /// <summary>Mayor |terreno − rasante| en los puntos del terreno.</summary>
        public double MaxDifference;
        /// <summary>Menor longitud de acuerdo (2T), lo que el programa de referencia llama «tangente» (plan P-3); sin acuerdos, la longitud del tramo.</summary>
        public double MinTangent;
        public double MaxSlopePercent;
        public double Rmse, WorstPk, WorstDifference;
        public readonly List<string> Failures = new List<string>();

        public string Summary()
        {
            var inv = CultureInfo.InvariantCulture;
            var r = Request;
            var sb = new StringBuilder();
            sb.Append("Diferencia máxima: ").Append(MaxDifference.ToString("0.000", inv)).Append(" (").Append(r.MaxDifference.ToString("0.000", inv)).Append(")\n");
            sb.Append("Tangente mínima: ").Append(MinTangent.ToString("0.000", inv)).Append(" (").Append(r.MinTangent.ToString("0.000", inv)).Append(")\n");
            sb.Append("Pendiente máxima: ").Append(MaxSlopePercent.ToString("0.0", inv)).Append(" (").Append(r.MaxSlopePercent.ToString("0.0", inv)).Append(")\n");
            sb.Append("Error cuadrático medio: ").Append(Rmse.ToString("0.000", inv)).Append("\n");
            sb.Append("Vértice más diferente. PK=").Append(WorstPk.ToString("0.000", inv)).Append(" Dif=").Append(WorstDifference.ToString("0.000", inv));
            foreach (var f in Failures) sb.Append("\n").Append(f);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Rasantes ▸ <i>Rasante Automática</i> (spec 063, RF-5): algoritmo propio con los datos y el informe de el programa de referencia (su heurístico no se deja deducir y
    /// no cumple sus propias restricciones, §82, D-2):
    /// <list type="number">
    /// <item>poligonal por simplificación del terreno (Douglas-Peucker en cota, tolerancia = diferencia máxima, extremos fijos);</item>
    /// <item>pendientes limitadas a la máxima;</item>
    /// <item>acuerdos con T = mitad de la menor recta contigua; si 2T no llega a la tangente mínima se quita el vértice de menor ángulo y se repite.</item>
    /// </list>
    /// Con un valle en V (A1) da la rasante de el programa de referencia.
    /// </summary>
    public static class GradeAuto
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static GradeAutoReport Run(IList<double> terrainPk, IList<double> terrainZ, GradeAutoRequest r)
        {
            if (!(r.PkEnd > r.PkStart)) throw new ArgumentException("El PK final debe ser mayor que el inicial.");
            if (!(r.MaxSlopePercent > 0) || r.MaxDifference < 0 || r.MinTangent < 0) throw new ArgumentException("Los límites deben ser positivos.");
            double p = r.MaxSlopePercent / 100, total = (r.ElevationEnd - r.ElevationStart) / (r.PkEnd - r.PkStart);
            if (Math.Abs(total) > p + 1e-12)
                throw new ArgumentException("La pendiente maxima no puede ser inferior a la pendiente total. Pendiente máxima: " + r.MaxSlopePercent.ToString("0.000", Inv)
                    + ". Pendiente total: " + (total * 100).ToString("0.000", Inv));

            // Puntos del terreno en el tramo, con los extremos pedidos
            var xs = new List<double> { r.PkStart }; var zs = new List<double> { r.ElevationStart };
            for (int i = 0; i < terrainPk.Count; i++)
                if (terrainPk[i] > r.PkStart + 1e-6 && terrainPk[i] < r.PkEnd - 1e-6 && terrainPk[i] - xs[xs.Count - 1] > 1e-6) { xs.Add(terrainPk[i]); zs.Add(terrainZ[i]); }
            xs.Add(r.PkEnd); zs.Add(r.ElevationEnd);
            if (xs.Count < 3) throw new ArgumentException("No hay puntos del terreno dentro del tramo.");

            // 1. Simplificación
            var keep = new bool[xs.Count]; keep[0] = keep[xs.Count - 1] = true;
            Simplify(xs, zs, 0, xs.Count - 1, Math.Max(r.MaxDifference, 1e-6), keep);
            var px = new List<double>(); var pz = new List<double>();
            for (int i = 0; i < xs.Count; i++) if (keep[i]) { px.Add(xs[i]); pz.Add(zs[i]); }

            // 2. Pendiente máxima
            ClampSlopes(px, pz, p);
            RemoveCollinear(px, pz);

            // 3. Acuerdos
            GradeLine line;
            while (true)
            {
                line = Build(px, pz, r.Name());
                int bad = -1; double bestAngle = double.MaxValue;
                for (int i = 1; i < px.Count - 1; i++)
                {
                    var v = line.Vertices[i];
                    if (2 * v.Tangent >= r.MinTangent - 1e-9) continue;
                    double ang = Math.Abs(line.SlopeOut(i) - line.SlopeIn(i));
                    if (ang < bestAngle) { bestAngle = ang; bad = i; }
                }
                if (bad < 0) break;
                px.RemoveAt(bad); pz.RemoveAt(bad);
            }

            // 4. Informe
            var rep = new GradeAutoReport { Line = line, Request = r };
            double sum = 0; int n = 0;
            for (int i = 0; i < xs.Count; i++)
            {
                double d = zs[i] - GradeQuery.ElevationAt(line, xs[i]);
                sum += d * d; n++;
                if (Math.Abs(d) > rep.MaxDifference) { rep.MaxDifference = Math.Abs(d); rep.WorstPk = xs[i]; rep.WorstDifference = d; }
            }
            rep.Rmse = n == 0 ? 0 : Math.Sqrt(sum / n);
            rep.MinTangent = line.Vertices.Count > 2 ? line.Vertices.Skip(1).Take(line.Vertices.Count - 2).Min(v => 2 * v.Tangent) : r.PkEnd - r.PkStart;
            for (int i = 0; i + 1 < line.Vertices.Count; i++) rep.MaxSlopePercent = Math.Max(rep.MaxSlopePercent, Math.Abs(line.SegmentSlope(i)) * 100);
            if (rep.MaxDifference > r.MaxDifference + 1e-9) rep.Failures.Add("La solución encontrada no cumple la diferencia máxima.");
            if (rep.MinTangent < r.MinTangent - 1e-9) rep.Failures.Add("La solución encontrada no cumple la tangente mínima.");
            if (rep.MaxSlopePercent > r.MaxSlopePercent + 1e-9) rep.Failures.Add("La solución encontrada no cumple la pendiente máxima.");
            return rep;
        }

        static string Name(this GradeAutoRequest r) { return "Automática"; }

        static void Simplify(List<double> x, List<double> z, int a, int b, double tol, bool[] keep)
        {
            if (b - a < 2) return;
            int worst = -1; double dmax = tol;
            double s = (z[b] - z[a]) / (x[b] - x[a]);
            for (int i = a + 1; i < b; i++)
            {
                double d = Math.Abs(z[i] - (z[a] + s * (x[i] - x[a])));
                if (d > dmax) { dmax = d; worst = i; }
            }
            if (worst < 0) return;
            keep[worst] = true;
            Simplify(x, z, a, worst, tol, keep);
            Simplify(x, z, worst, b, tol, keep);
        }

        /// <summary>Cotas interiores dentro de la pendiente máxima respecto del vértice anterior y alcanzables hasta el final.</summary>
        static void ClampSlopes(List<double> x, List<double> z, double p)
        {
            int n = x.Count; double x0 = x[0], z0 = z[0], xe = x[n - 1], ze = z[n - 1];
            for (int i = 1; i < n - 1; i++)
            {
                double lo = Math.Max(z[i - 1] - p * (x[i] - x[i - 1]), ze - p * (xe - x[i]));
                double hi = Math.Min(z[i - 1] + p * (x[i] - x[i - 1]), ze + p * (xe - x[i]));
                lo = Math.Max(lo, z0 - p * (x[i] - x0)); hi = Math.Min(hi, z0 + p * (x[i] - x0));
                if (lo > hi) { double m = (lo + hi) / 2; lo = hi = m; }
                z[i] = Math.Min(Math.Max(z[i], lo), hi);
            }
        }

        static void RemoveCollinear(List<double> x, List<double> z)
        {
            for (int i = x.Count - 2; i >= 1; i--)
            {
                double s1 = (z[i] - z[i - 1]) / (x[i] - x[i - 1]), s2 = (z[i + 1] - z[i]) / (x[i + 1] - x[i]);
                if (Math.Abs(s2 - s1) < 1e-9) { x.RemoveAt(i); z.RemoveAt(i); }
            }
        }

        static GradeLine Build(List<double> x, List<double> z, string name)
        {
            var g = new GradeLine { Name = name };
            for (int i = 0; i < x.Count; i++) g.Vertices.Add(new GradeVertex(x[i], z[i]));
            for (int i = 1; i < x.Count - 1; i++)
            {
                double t = Math.Min(x[i] - x[i - 1], x[i + 1] - x[i]) / 2;
                double kv = GradeCurves.KvFromTangent(t, g.SlopeIn(i), g.SlopeOut(i));
                if (kv <= 0) continue;
                var v = g.Vertices[i];
                v.Curve = GradeCurve.Parabolic; v.Parameter = kv;
                GradeCurves.Refresh(g, i);
            }
            return g;
        }
    }
}
