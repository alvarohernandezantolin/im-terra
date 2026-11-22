using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Validación de una rasante (spec 006c, RF-4).</summary>
    public static class GradeCheck
    {
        static string F(double x, string fmt) { return x.ToString(fmt, CultureInfo.InvariantCulture); }

        /// <summary>Comprueba PK crecientes, extremos sin acuerdo, solapes (la suma de las tangentes de dos vértices consecutivos no puede
        /// superar la distancia entre ellos; junto a un extremo, la tangente no puede superar el tramo) y pendientes por encima del máximo.</summary>
        /// <param name="maxSlopePercent">Pendiente máxima en % (0 = no comprobar).</param>
        public static List<GradeIssue> Check(GradeLine line, double maxSlopePercent)
        {
            var res = new List<GradeIssue>();
            var vs = line.Vertices;
            int n = vs.Count;
            if (n < 2) { res.Add(new GradeIssue(n == 0 ? 0 : vs[0].Pk, n, "La rasante necesita al menos dos vértices")); return res; }

            bool order = true;
            for (int i = 1; i < n; i++)
            {
                if (vs[i].Pk <= vs[i - 1].Pk)
                {
                    order = false;
                    res.Add(new GradeIssue(vs[i].Pk, vs[i].Pk - vs[i - 1].Pk,
                        vs[i].Pk == vs[i - 1].Pk ? "PK repetido en " + F(vs[i].Pk, "0.000") : "PK decreciente en " + F(vs[i].Pk, "0.000") + " (tras " + F(vs[i - 1].Pk, "0.000") + ")"));
                }
            }
            foreach (int e in new[] { 0, n - 1 })
                if (vs[e].Curve != GradeCurve.None && vs[e].Parameter != 0)
                    res.Add(new GradeIssue(vs[e].Pk, vs[e].Parameter, "El " + (e == 0 ? "primer" : "último") + " vértice (PK " + F(vs[e].Pk, "0.000") + ") no puede tener acuerdo"));
            if (!order) return res;

            for (int s = 0; s < n - 1; s++)
            {
                double left = s >= 1 && Has(vs[s]) ? vs[s].Tangent : 0;
                double right = s + 1 <= n - 2 && Has(vs[s + 1]) ? vs[s + 1].Tangent : 0;
                double dist = vs[s + 1].Pk - vs[s].Pk;
                double over = left + right - dist;
                if ((left > 0 || right > 0) && over > 1e-9)
                    res.Add(new GradeIssue(vs[s].Pk + left, over, "Solape de " + F(over, "0.000") + " en PK=" + F(vs[s].Pk + left, "0.000")));
            }

            if (maxSlopePercent > 0)
                for (int i = 0; i < n - 1; i++)
                {
                    double s = Math.Abs(line.SegmentSlope(i)) * 100;
                    if (s > maxSlopePercent + 1e-9)
                        res.Add(new GradeIssue(vs[i].Pk, s, "Pendiente de " + F(s, "0.00") + " % entre PK " + F(vs[i].Pk, "0.000") + " y " + F(vs[i + 1].Pk, "0.000") + " (máximo " + F(maxSlopePercent, "0.##") + " %)"));
                }
            return res;
        }

        static bool Has(GradeVertex v) { return v.Curve != GradeCurve.None && v.Parameter != 0; }
    }
}
