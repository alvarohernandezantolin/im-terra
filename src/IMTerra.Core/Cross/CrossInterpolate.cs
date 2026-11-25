using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Interpolar cortes (spec 034c, RF-4; Funciones_probadas §45.4). Conserva los cortes del fichero y añade uno en cada PK pedido que no exista:
    /// reúne los vértices de los dos cortes vecinos <b>sin quitar repetidos</b> (ordenados por distancia) y la cota es la media ponderada por el PK
    /// de las cotas de los dos cortes a esa distancia (un corte que no llega se extrapola con su primer o último tramo). Código <c>Interpolado</c>.
    /// </summary>
    public static class CrossInterpolate
    {
        const double Eps = 1e-6;

        public static TraDocument Apply(TraDocument doc, CutInterpolateOptions o)
        {
            if (doc == null || doc.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
            var res = CrossEdit.Clone(doc);
            var orig = res.Profiles.OrderBy(p => p.Pk).ToList();
            double first = orig[0].Pk, last = orig[orig.Count - 1].Pk;
            double a = double.IsNaN(o.PkStart) ? first : o.PkStart, b = double.IsNaN(o.PkEnd) ? last : o.PkEnd;
            if (o.Interval < 0) throw new ArgumentException("El intervalo no puede ser negativo.");
            if (b < a) throw new ArgumentException("El PK final debe ser mayor que el inicial.");
            var wanted = new List<double>();
            if (o.Interval > 0)
                for (int n = 0; a + n * o.Interval <= b + Eps; n++) wanted.Add(a + n * o.Interval);
            if (o.Distances != null) wanted.AddRange(o.Distances);
            wanted.Sort();
            var added = new List<TraProfile>();
            double prev = double.NaN;
            foreach (double pk in wanted)
            {
                if (!double.IsNaN(prev) && pk - prev < Eps) continue;
                prev = pk;
                if (pk < first - Eps || pk > last + Eps) continue;
                if (orig.Any(p => Math.Abs(p.Pk - pk) < Eps)) continue;
                TraProfile lo = null, hi = null;
                foreach (var p in orig) { if (p.Pk < pk) lo = p; else if (hi == null) hi = p; }
                if (lo == null || hi == null || lo.Points.Count == 0 || hi.Points.Count == 0) continue;
                added.Add(Between(lo, hi, pk, o.Code));
            }
            if (added.Count == 0) return res;
            res.Profiles.AddRange(added);
            res.Profiles.Sort((x, y) => x.Pk.CompareTo(y.Pk)); // List.Sort no es estable, pero no hay PK iguales
            return res;
        }

        /// <summary>Corte interpolado entre dos vecinos (RF-4).</summary>
        public static TraProfile Between(TraProfile lo, TraProfile hi, double pk, string code)
        {
            double t = (pk - lo.Pk) / (hi.Pk - lo.Pk);
            var ds = new List<double>();
            ds.AddRange(lo.Points.Select(p => p.Offset));
            ds.AddRange(hi.Points.Select(p => p.Offset));
            // §45.4: además de los vértices de los dos cortes, el programa de referencia añade (dos veces) cada punto donde sus polilíneas se cruzan
            foreach (double c in Crossings(lo.Points, hi.Points)) { ds.Add(c); ds.Add(c); }
            var ordered = ds.Select((d, i) => new { d, i }).OrderBy(x => x.d).ThenBy(x => x.i).Select(x => x.d).ToList();
            ordered.RemoveAt(ordered.Count - 1); // y pierde el último vértice de la lista reunida (el de mayor distancia)
            var prof = new TraProfile { Pk = pk };
            foreach (double d in ordered)
            {
                double z1 = ZAt(lo.Points, d), z2 = ZAt(hi.Points, d);
                prof.Points.Add(new TraPoint { Offset = d, Elevation = z1 * (1 - t) + z2 * t, Layer = code });
            }
            return prof;
        }

        /// <summary>Cota de un corte a una distancia: lineal entre vértices y, fuera del corte, extrapolada con el primer o el último tramo (§45.4).</summary>
        public static double ZAt(List<TraPoint> pts, double d)
        {
            var p = pts.OrderBy(t => t.Offset).ToList();
            if (p.Count == 1) return p[0].Elevation;
            int i = 0;
            while (i < p.Count - 2 && p[i + 1].Offset < d) i++;
            double dx = p[i + 1].Offset - p[i].Offset;
            if (dx < 1e-12) return p[i].Elevation;
            return p[i].Elevation + (p[i + 1].Elevation - p[i].Elevation) * (d - p[i].Offset) / dx;
        }

        /// <summary>Distancias donde las polilíneas (distancia, cota) de dos cortes se cruzan (cambio de signo estricto de la diferencia de cotas).</summary>
        public static List<double> Crossings(List<TraPoint> a, List<TraPoint> b)
        {
            var res = new List<double>();
            var pa = a.OrderBy(t => t.Offset).ToList(); var pb = b.OrderBy(t => t.Offset).ToList();
            for (int i = 0; i + 1 < pa.Count; i++)
            {
                double a0 = pa[i].Offset, a1 = pa[i + 1].Offset;
                if (a1 - a0 < 1e-9) continue;
                for (int j = 0; j + 1 < pb.Count; j++)
                {
                    double b0 = pb[j].Offset, b1 = pb[j + 1].Offset;
                    if (b1 - b0 < 1e-9) continue;
                    double l = Math.Max(a0, b0), h = Math.Min(a1, b1);
                    if (h - l < 1e-9) continue;
                    double fl = Lin(pa[i], pa[i + 1], l) - Lin(pb[j], pb[j + 1], l), fh = Lin(pa[i], pa[i + 1], h) - Lin(pb[j], pb[j + 1], h);
                    if ((fl < 0 && fh > 0) || (fl > 0 && fh < 0)) res.Add(l + (h - l) * fl / (fl - fh));
                }
            }
            return res;
        }

        static double Lin(TraPoint p, TraPoint q, double d) { return p.Elevation + (q.Elevation - p.Elevation) * (d - p.Offset) / (q.Offset - p.Offset); }
    }
}
