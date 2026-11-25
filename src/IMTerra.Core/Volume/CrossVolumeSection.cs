using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    public enum CrossVolumeMethod { AverageAreas, Prismatoid }

    /// <summary>Opciones de la cubicación por perfiles (spec 036), como el cuadro «Volúmenes por Diferencia de Perfiles» de el programa de referencia [REF cap. 17 pp. 530-534; APP §47].</summary>
    public sealed class CrossVolumeOptions
    {
        public CrossVolumeMethod Method = CrossVolumeMethod.AverageAreas;
        /// <summary>Intervalo de cubicación (NaN = desde el primer / hasta el último P.K. común).</summary>
        public double PkStart = double.NaN, PkEnd = double.NaN;
        /// <summary>Taludes verticales: en cada P.K. se corta en vertical a ambos lados en el perfil más corto. Si no, talud de desmonte y de terraplén (1 de cota por «talud» de distancia).</summary>
        public bool VerticalSlopes = true;
        public double CutSlope = 0.667, FillSlope = 1.5;
        /// <summary>Prolonga el extremo del perfil más largo con sus dos últimos vértices si el talud no lo corta.</summary>
        public bool ExtendEnds;
        /// <summary>Código de corte: se completa desde el extremo del perfil corto hasta el vértice con ese código del largo; vacío = no se usa.</summary>
        public string CutCode = "";
        /// <summary>Espesor de tierra vegetal (se rebaja el perfil inicial antes de calcular) [APP §47].</summary>
        public double VegThickness;
        /// <summary>Cada tramo elemental de menos de esta superficie vale 0 [APP §47].</summary>
        public double MinArea = 0.2;
        public double CutFactor = 1, FillFactor = 1;
        /// <summary>Volúmenes acumulados de partida en el P.K. inicial.</summary>
        public double CutStart, FillStart, VegStart;
        /// <summary>P.K. que no se cubican (un intervalo solo se cubica si sus dos P.K. están incluidos) [REF: Intervalos de Cubicación].</summary>
        public HashSet<double> ExcludedPks = new HashSet<double>();
        /// <summary>Límites de distancia (mínima, máxima) a cada lado del eje en un P.K., de las fronteras; <c>null</c> = sin límite.</summary>
        public Func<double, double[]> Limits;
        /// <summary>Eje y corrección por curvatura (Pappus aproximado, spec 036 RF-7).</summary>
        public PlanAxis Axis;
        public bool Curvature;
    }

    /// <summary>Superficies de un P.K. entre el perfil inicial y el final, con sus momentos para la corrección por curvatura.</summary>
    public sealed class CrossVolumeArea
    {
        public double Cut, Fill, CutMoment, FillMoment, Width;
        /// <summary>Distancia al eje del centroide del área (0 si no hay área).</summary>
        public double CutCentroid { get { return Cut > 0 ? CutMoment / Cut : 0; } }
        public double FillCentroid { get { return Fill > 0 ? FillMoment / Fill : 0; } }
    }

    /// <summary>
    /// Superficie de desmonte y terraplén entre dos perfiles (spec 036, RF-1, RF-3, RF-5). Reglas de el programa de referencia [APP §47]: zona común, tramos entre los vértices de los
    /// dos perfiles y los cruces, terraplén si el final queda sobre el inicial, y <b>se descarta cada tramo elemental</b> de menos de la superficie mínima.
    /// </summary>
    public static class CrossVolumeSection
    {
        sealed class P { public double X, Z; public string Code; public P(double x, double z, string c = "") { X = x; Z = z; Code = c; } }

        static List<P> Sorted(IEnumerable<TraPoint> pts)
        {
            return pts.Select((t, i) => new { t, i }).OrderBy(q => q.t.Offset).ThenBy(q => q.i).Select(q => new P(q.t.Offset, q.t.Elevation, q.t.Layer ?? "")).ToList();
        }

        static double ZAt(List<P> pts, double x)
        {
            if (pts.Count == 0 || x < pts[0].X - 1e-9 || x > pts[pts.Count - 1].X + 1e-9) return double.NaN;
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pts[i].X <= x && x <= pts[i + 1].X)
                {
                    double dx = pts[i + 1].X - pts[i].X;
                    return dx < 1e-12 ? pts[i + 1].Z : pts[i].Z + (pts[i + 1].Z - pts[i].Z) * (x - pts[i].X) / dx;
                }
            return pts[pts.Count - 1].Z;
        }

        static List<P> Clip(List<P> pts, double lo, double hi)
        {
            var r = new List<P>();
            double zl = ZAt(pts, lo), zh = ZAt(pts, hi);
            if (double.IsNaN(zl) || double.IsNaN(zh) || hi <= lo) return r;
            r.Add(new P(lo, zl));
            foreach (var p in pts) if (p.X > lo + 1e-12 && p.X < hi - 1e-12) r.Add(p);
            r.Add(new P(hi, zh));
            return r;
        }

        static List<P> Mirror(List<P> pts) { return pts.Select(p => new P(-p.X, p.Z, p.Code)).Reverse().ToList(); }

        /// <summary>
        /// Cierra el lado derecho entre el perfil corto <paramref name="s"/> y el largo <paramref name="l"/> (cuando acaban en distinta distancia): con el talud que corresponde
        /// (desmonte si el largo queda por encima del extremo del corto, terraplén si por debajo) o con el código de corte. Modifica las listas.
        /// </summary>
        static void CloseRight(List<P> s, List<P> l, CrossVolumeOptions o)
        {
            if (s.Count == 0 || l.Count == 0) return;
            double xs = s[s.Count - 1].X, zs = s[s.Count - 1].Z;
            double xl = l[l.Count - 1].X;
            if (xl <= xs + 1e-9) return;                      // el corto no es más corto aquí
            double zl = ZAt(l, xs);
            if (double.IsNaN(zl)) return;
            if (!string.IsNullOrEmpty(o.CutCode))
            {
                var v = l.FirstOrDefault(p => p.X > xs + 1e-9 && string.Equals(p.Code, o.CutCode, StringComparison.OrdinalIgnoreCase));
                if (v != null) { s.Add(new P(v.X, v.Z)); l.RemoveAll(p => p.X > v.X + 1e-12); return; }
            }
            double slope = zl > zs ? o.CutSlope : o.FillSlope;
            if (slope < 1e-9) slope = 1e-9;
            double dzdx = (zl > zs ? 1.0 : -1.0) / slope;
            var big = new List<P>(l);
            if (o.ExtendEnds && l.Count >= 2)
            {
                var a = l[l.Count - 2]; var b = l[l.Count - 1];
                double dx = b.X - a.X;
                if (dx > 1e-9) big.Add(new P(b.X + 1000, b.Z + (b.Z - a.Z) / dx * 1000));
            }
            // primer cruce del rayo con el perfil largo, a partir del extremo del corto
            double xe = big[big.Count - 1].X;
            double prevX = xs, prevD = (zs) - zl;               // rayo − largo en xs
            var xsList = big.Select(p => p.X).Where(x => x > xs + 1e-12).Distinct().OrderBy(x => x).ToList();
            foreach (double x in xsList)
            {
                double ray = zs + dzdx * (x - xs), lz = ZAt(big, x), d = ray - lz;
                if (prevD * d <= 0)
                {
                    double xc = prevX + (x - prevX) * prevD / (prevD - d);
                    double zc = zs + dzdx * (xc - xs);
                    s.Add(new P(xc, zc));
                    l.RemoveAll(p => p.X > xc + 1e-12);
                    l.Add(new P(xc, zc));
                    return;
                }
                prevX = x; prevD = d;
            }
            // sin cruce: el rayo llega al extremo del largo y se corta en vertical
            s.Add(new P(xl, zs + dzdx * (xl - xs)));
        }

        /// <summary>Perfiles inicial y final preparados: ordenados, limitados, con la tierra vegetal y cerrados con los taludes. Falso si no hay zona común.</summary>
        static bool Prepare(IList<TraPoint> initial, IList<TraPoint> final, CrossVolumeOptions o, double[] limits, out List<P> a, out List<P> b, out double width)
        {
            width = 0;
            a = Sorted(initial); b = Sorted(final);
            if (a.Count < 2 || b.Count < 2) return false;
            if (limits != null)
            {
                double lo0 = Math.Max(limits[0], Math.Max(a[0].X, b[0].X)), hi0 = Math.Min(limits[1], Math.Min(a[a.Count - 1].X, b[b.Count - 1].X));
                a = Clip(a, lo0, hi0); b = Clip(b, lo0, hi0);
                if (a.Count < 2 || b.Count < 2) return false;
            }
            if (o.VegThickness > 0) a = a.Select(p => new P(p.X, p.Z - o.VegThickness, p.Code)).ToList();
            width = a[a.Count - 1].X - a[0].X;

            if (!o.VerticalSlopes)
            {
                // cada lado: el extremo del perfil más corto se prolonga con el talud hasta cortar al otro
                for (int side = 0; side < 2; side++)
                {
                    if (side == 1) { a = Mirror(a); b = Mirror(b); }
                    double ea = a[a.Count - 1].X, eb = b[b.Count - 1].X;
                    if (Math.Abs(ea - eb) > 1e-9)
                    { if (ea < eb) CloseRight(a, b, o); else CloseRight(b, a, o); }
                    if (side == 1) { a = Mirror(a); b = Mirror(b); }
                }
            }
            return Math.Min(a[a.Count - 1].X, b[b.Count - 1].X) > Math.Max(a[0].X, b[0].X);
        }

        /// <summary>Tramos elementales (entre vértices y cruces): abscisas, diferencias de cota (final − inicial) y cotas de los dos perfiles en cada extremo.</summary>
        static IEnumerable<double[]> Elemental(List<P> a, List<P> b)
        {
            double lo = Math.Max(a[0].X, b[0].X), hi = Math.Min(a[a.Count - 1].X, b[b.Count - 1].X);
            var xs = new SortedSet<double> { lo, hi };
            foreach (var p in a) if (p.X >= lo - 1e-9 && p.X <= hi + 1e-9) xs.Add(p.X);
            foreach (var p in b) if (p.X >= lo - 1e-9 && p.X <= hi + 1e-9) xs.Add(p.X);
            var xl = xs.ToList();
            for (int i = 0; i + 1 < xl.Count; i++)
            {
                double x0 = xl[i], x1 = xl[i + 1];
                double a0 = ZAt(a, x0), a1 = ZAt(a, x1), b0 = ZAt(b, x0), b1 = ZAt(b, x1);
                double d0 = b0 - a0, d1 = b1 - a1;
                if (d0 * d1 < 0)
                {
                    double t = d0 / (d0 - d1), xc = x0 + (x1 - x0) * t, zc = a0 + (a1 - a0) * t;
                    yield return new[] { x0, xc, d0, 0, a0, zc, b0, zc };
                    yield return new[] { xc, x1, 0, d1, zc, a1, zc, b1 };
                }
                else yield return new[] { x0, x1, d0, d1, a0, a1, b0, b1 };
            }
        }

        /// <summary>Superficies entre el perfil inicial y el final; <paramref name="limits"/> = distancia mínima y máxima (o <c>null</c>).</summary>
        public static CrossVolumeArea Compute(IList<TraPoint> initial, IList<TraPoint> final, CrossVolumeOptions o, double[] limits = null)
        {
            var res = new CrossVolumeArea();
            List<P> a, b; double width;
            if (!Prepare(initial, final, o, limits, out a, out b, out width)) return res;
            res.Width = width;
            foreach (var t in Elemental(a, b)) Add(res, t[0], t[1], t[2], t[3], o.MinArea);
            return res;
        }

        /// <summary>
        /// Polígonos de las superficies que cuentan (los tramos elementales de al menos la superficie mínima): cada uno con su signo (<c>true</c> = terraplén) y sus vértices
        /// (distancia, cota) sobre el perfil inicial rebajado y el final; para dibujar el corte.
        /// </summary>
        public static List<Tuple<bool, List<double[]>>> Polygons(IList<TraPoint> initial, IList<TraPoint> final, CrossVolumeOptions o, double[] limits = null)
        {
            var res = new List<Tuple<bool, List<double[]>>>();
            List<P> a, b; double width;
            if (!Prepare(initial, final, o, limits, out a, out b, out width)) return res;
            foreach (var t in Elemental(a, b))
            {
                double area = (t[2] + t[3]) / 2 * (t[1] - t[0]);
                if (Math.Abs(area) < o.MinArea || t[1] - t[0] < 1e-12) continue;
                res.Add(Tuple.Create(area > 0, new List<double[]> { new[] { t[0], t[4] }, new[] { t[1], t[5] }, new[] { t[1], t[7] }, new[] { t[0], t[6] } }));
            }
            return res;
        }

        static void Add(CrossVolumeArea r, double x0, double x1, double d0, double d1, double min)
        {
            double len = x1 - x0, area = (d0 + d1) / 2 * len;
            if (Math.Abs(area) < min) return;                      // tramo elemental por debajo de la superficie mínima [APP §47]
            double moment = len * (d0 * (2 * x0 + x1) + d1 * (x0 + 2 * x1)) / 6;
            if (area > 0) { r.Fill += area; r.FillMoment += moment; }
            else { r.Cut -= area; r.CutMoment -= moment; }
        }
    }
}
