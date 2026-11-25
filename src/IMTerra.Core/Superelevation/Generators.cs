using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Generación del <c>.PER</c> de un eje (spec 028, RF-5 y RF-6). Las reglas están deducidas de los ficheros de el programa de referencia
    /// (Funciones_probadas §35.5): transición de 4·P metros centrada en el inicio de la curva, meseta de peralte pleno de al menos
    /// <c>LongMinBombeo</c> y tratamiento de las curvas próximas (bajada, peralte mantenido, transiciones separadas y «efecto diábolo»).
    /// </summary>
    public static class PeralGenerator
    {
        sealed class Curve
        {
            public double T0, T1, P, L, D;
            public int S; // +1 curva a derechas (el exterior es el lado izquierdo), −1 a izquierdas
        }

        struct V
        {
            public double Left, Right;
            public V(double l, double r) { Left = l; Right = r; }
        }

        public static PerDocument Generate(PlanAxis axis, PeralTable table, double speed, PeralParameters prm, IList<string> warnings)
        {
            if (table == null) throw new ArgumentException("falta la tabla de peraltes");
            if (prm == null) prm = table.HasParameters ? table.Parameters : new PeralParameters();
            if (!table.BySpeed.ContainsKey(speed)) table.Peralte(speed, 1e9); // lanza el error de velocidad que no está en la tabla
            if (!(prm.Bombeo > 0) || !(prm.IncL0 > 0)) throw new ArgumentException("el bombeo y el incremento L0 deben ser positivos");
            var segs = AxisSegments.Build(axis, warnings);
            double start = axis.StartPk, end = axis.EndPk;
            double B = prm.Bombeo, lmb = prm.LongMinBombeo, lmmp = prm.LongMinMaxPer, l0 = prm.IncL0;
            var curves = new List<Curve>();
            for (int i = 0; i < segs.Count; i++)
            {
                var sg = segs[i];
                if (!sg.IsCurve) continue;
                double p;
                try { p = table.Peralte(speed, sg.Radius); }
                catch (ArgumentException ex)
                {
                    if (warnings != null) warnings.Add("PK " + F(sg.Start) + ": " + ex.Message + " Se deja el bombeo en esa curva.");
                    continue;
                }
                if (p <= B + 1e-9) continue; // el peralte de la tabla no pasa del bombeo
                double len = sg.Length;
                double rate = B / l0;          // % por metro
                double L = p / rate;
                curves.Add(new Curve { T0 = sg.Start, T1 = sg.End, P = p, L = L, D = Math.Min(L / 2, (len - lmb) / 2), S = sg.Radius > 0 ? 1 : -1 });
            }
            if (curves.Count > 0)
            {
                var c = curves[curves.Count - 1];
                if (end - c.T1 < lmb && c.T1 - c.T0 < lmmp) c.D = (c.T1 - c.T0) / 2 - 0.001;
            }

            var rows = new List<KeyValuePair<double, V>>();
            Action<double, V> add = (pk, v) => rows.Add(new KeyValuePair<double, V>(pk, v));
            Func<Curve, string, V> st = (c, k) =>
            {
                switch (k)
                {
                    case "B": return new V(-B, -B);
                    case "z": return c.S > 0 ? new V(0, -B) : new V(-B, 0);
                    case "p": return c.S > 0 ? new V(B, -B) : new V(-B, B);
                    default: return c.S > 0 ? new V(c.P, -c.P) : new V(-c.P, c.P);
                }
            };
            add(start, st(new Curve(), "B"));
            for (int i = 0; i < curves.Count; i++)
            {
                var c = curves[i];
                double Bs = c.T0 - c.L / 2 - l0, z = c.T0 - c.L / 2, p = c.T0 - c.L / 2 + l0, Fx = c.T0 + c.D;
                if (i == 0)
                {
                    if (Bs > start) add(Bs, st(c, "B"));
                    add(z, st(c, "z")); add(p, st(c, "p")); add(Fx, st(c, "F"));
                    continue;
                }
                var a = curves[i - 1];
                double G = c.T0 - a.T1, Fe = a.T1 - a.D, Be = a.T1 + a.L / 2 + l0, mid = (a.T1 + c.T0) / 2;
                bool same = a.S == c.S;
                add(Fe, st(a, "F"));
                if (same)
                {
                    if (Bs <= a.T1) { add(z, st(c, "z")); add(p, st(c, "p")); }
                    else if (Bs - Be < lmb) { }
                    else { add(Be, st(c, "B")); add(Bs, st(c, "B")); add(z, st(c, "z")); add(p, st(c, "p")); }
                }
                else if (G < 1e-6) { }
                else if (Bs <= a.T1)
                {
                    var zv = st(c, "z"); var pv = st(c, "p");
                    add(z, zv);
                    if (p < mid) { add(p, zv); add(mid, new V(0, 0)); }
                    else if (Math.Abs(p - mid) < 1e-9) add(mid, new V(0, 0));
                    else { add(mid, zv); add(p, pv); }
                    if (Fx - Be >= lmmp) add(Be, st(c, "B"));
                }
                else
                {
                    var bv = st(c, "B"); var zv = st(c, "z"); var pv = st(c, "p");
                    var vs = new Dictionary<long, KeyValuePair<V, int>>();
                    var order = new List<long>();
                    Action<double, V, int> put = (pk, v, pri) =>
                    {
                        long k = (long)Math.Round(pk * 1e6);
                        KeyValuePair<V, int> cur;
                        if (!vs.TryGetValue(k, out cur)) { order.Add(k); vs[k] = new KeyValuePair<V, int>(v, pri); }
                        else if (pri >= cur.Value) vs[k] = new KeyValuePair<V, int>(v, pri);
                    };
                    bool tie = Math.Abs(z - mid) < 1e-6;
                    put(Bs, bv, 1); put(z, tie ? bv : zv, 1); put(p, pv, 1); put(mid, (tie || z >= Be) ? bv : zv, 1); put(Be, bv, 2);
                    foreach (long k in order) add(k / 1e6, vs[k].Key);
                }
                add(Fx, st(c, "F"));
            }
            if (curves.Count > 0)
            {
                var a = curves[curves.Count - 1];
                add(a.T1 - a.D, st(a, "F"));
                double Be = a.T1 + a.L / 2 + l0;
                if (Be <= end) add(Be, st(a, "B"));
                if (end > Be + 1e-9) add(end, st(a, "B"));
            }
            if (curves.Count == 0 && end > start + 1e-9) add(end, st(new Curve(), "B")); // eje sin curvas: bombeo de principio a fin
            var doc = new PerDocument { FileName = "" };
            foreach (var r in rows.OrderBy(x => x.Key))
            {
                bool isB = r.Value.Left == -B && r.Value.Right == -B;
                doc.Rows.Add(new PerRow { Pk = r.Key, Left = r.Value.Left + 0.0, Right = r.Value.Right + 0.0, Mark = isB ? "B" : null });
            }
            return doc;
        }

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
    }

    /// <summary>
    /// Generación del <c>.SOB</c> de un eje (spec 028, RF-7 y RF-8): sobreancho pleno por radio de la tabla del vehículo, rampas de 30 m con el 25 %
    /// dentro de la curva y rampas solapadas por intersección (Funciones_probadas §35.5).
    /// </summary>
    public static class SobGenerator
    {
        /// <summary>Longitud de la rampa (m) y parte de ella dentro de la curva (25 %): valores de la configuración de el programa de referencia.</summary>
        public const double RampLength = 30, InsideRatio = 0.25;

        public static SobDocument Generate(PlanAxis axis, SobTable table, double speed, IList<string> warnings)
        {
            if (table == null) throw new ArgumentException("falta la tabla de sobreanchos");
            if (!table.BySpeed.ContainsKey(speed)) table.Value(speed, 1e9); // lanza el error de velocidad que no está en la tabla
            var segs = AxisSegments.Build(axis, warnings);
            double start = axis.StartPk, end = axis.EndPk;
            var polys = new List<double[][]>();
            for (int i = 0; i < segs.Count; i++)
            {
                var sg = segs[i];
                if (!sg.IsCurve) continue;
                double S = table.Value(speed, sg.Radius);
                if (S <= 0) continue;
                var prev = i > 0 ? segs[i - 1] : null;
                var next = i + 1 < segs.Count ? segs[i + 1] : null;
                double ln = sg.Length, inn = Math.Min(RampLength * InsideRatio, ln / 2);
                double full0, st;
                if (prev != null && !prev.IsCurve) { full0 = sg.Start + inn; st = Math.Max(sg.Start + inn - RampLength, prev.Start); }
                else { full0 = sg.Start; st = prev != null ? sg.Start - RampLength : sg.Start; }
                double full1 = sg.End - inn;
                double stop = next != null && !next.IsCurve ? Math.Min(full1 + RampLength, next.End) : full1 + RampLength;
                stop = Math.Min(stop, end);
                polys.Add(new[] { new[] { st, 0.0 }, new[] { full0, S }, new[] { full1, S }, new[] { stop, 0.0 } });
            }
            var res = new List<double[]>();
            foreach (var pts in polys)
            {
                if (res.Count >= 2 && pts[0][0] < res[res.Count - 1][0])
                {
                    var a = res[res.Count - 2]; var b = res[res.Count - 1]; var c = pts[0]; var d = pts[1];
                    double m1 = (b[1] - a[1]) / (b[0] - a[0]), m2 = (d[1] - c[1]) / (d[0] - c[0]);
                    double x = (c[1] - a[1] + m1 * a[0] - m2 * c[0]) / (m1 - m2), y = a[1] + m1 * (x - a[0]);
                    res.RemoveAt(res.Count - 1);
                    res.Add(new[] { x, y });
                    for (int k = 1; k < pts.Length; k++) res.Add(pts[k]);
                }
                else res.AddRange(pts);
            }
            var fin = new List<double[]> { new[] { start, 0.0 } };
            foreach (var p in res) if (p[0] > fin[fin.Count - 1][0] + 1e-9) fin.Add(p);
            if (fin[fin.Count - 1][0] < end - 1e-9) fin.Add(new[] { end, 0.0 });
            var doc = new SobDocument { FileName = "" };
            foreach (var p in fin) doc.Rows.Add(new SobRow { Pk = p[0], Left = p[1], Right = p[1] });
            return doc;
        }
    }
}
