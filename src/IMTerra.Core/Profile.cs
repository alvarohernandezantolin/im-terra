using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    public class ProfilePoint
    {
        /// <summary>Distancia al origen del eje (sin el PK inicial) o desplazamiento respecto al eje en transversales.</summary>
        public double Dist;
        public double X, Y;
        /// <summary>Cota del terreno (NaN fuera de la superficie).</summary>
        public double Z;
    }

    public class CrossSection
    {
        /// <summary>Distancia sobre el eje.</summary>
        public double Station;
        public double X, Y;
        /// <summary>Dirección del eje (unitaria).</summary>
        public double DirX, DirY;
        public double LeftX, LeftY, RightX, RightY;
        /// <summary>Muestras por superficie: Dist = desplazamiento (negativo a la izquierda).</summary>
        public List<List<ProfilePoint>> Terrains = new List<List<ProfilePoint>>();
        /// <summary>Cruces con líneas de otras capas (Dist = desplazamiento).</summary>
        public List<ProfileMark> Marks = new List<ProfileMark>();
    }

    /// <summary>Cruce del perfil con otra línea (otro perfil, límite de cantera, camino...).</summary>
    public class ProfileMark
    {
        /// <summary>Distancia al origen del perfil (o desplazamiento respecto al eje en transversales).</summary>
        public double Dist;
        public string Label;
        public double X, Y;
        /// <summary>Color de la línea cortada: índice ACI (256 = el de la capa de cruces) o RGB (0xRRGGBB) si Rgb ≥ 0.</summary>
        public short Aci = 256;
        public int Rgb = -1;
    }

    /// <summary>Polilínea 2D (eje) con funciones de distancia y muestreo de superficies.</summary>
    public sealed class Alignment
    {
        public readonly List<XYZ> V;
        public readonly double[] Cum;
        public double Length => Cum[Cum.Length - 1];

        /// <summary>
        /// Distancias de los vértices reales del eje (sin los puntos de discretización de arcos).
        /// Si es null se usan todos los vértices interiores.
        /// </summary>
        public List<double> KeyStations;

        public IEnumerable<double> InteriorVertexStations()
        {
            if (KeyStations != null) return KeyStations.Where(d => d > 1e-6 && d < Length - 1e-6);
            return Cum.Skip(1).Take(Math.Max(0, Cum.Length - 2));
        }

        public Alignment(IList<XYZ> vertices)
        {
            V = new List<XYZ>();
            foreach (var p in vertices)
            {
                if (V.Count > 0)
                {
                    var q = V[V.Count - 1];
                    if (Math.Abs(p.X - q.X) < 1e-9 && Math.Abs(p.Y - q.Y) < 1e-9) continue;
                }
                V.Add(p);
            }
            if (V.Count < 2) throw new ArgumentException("El eje debe tener al menos dos vértices distintos.");
            Cum = new double[V.Count];
            for (int i = 1; i < V.Count; i++)
                Cum[i] = Cum[i - 1] + Math.Sqrt(Sq(V[i].X - V[i - 1].X) + Sq(V[i].Y - V[i - 1].Y));
        }

        static double Sq(double v) => v * v;

        /// <summary>El mismo eje recorrido al revés: el final pasa a ser el origen (PK 0) y se cambian izquierda y derecha.</summary>
        public Alignment Reversed()
        {
            var r = new Alignment(Enumerable.Reverse(V).ToList());
            if (KeyStations != null) r.KeyStations = KeyStations.Select(d => Length - d).Reverse().ToList();
            return r;
        }

        /// <summary>
        /// true si el eje va de este a oeste (o de norte a sur, si es más norte-sur que este-oeste): para dibujar
        /// todos los perfiles de oeste a este / de sur a norte.
        /// </summary>
        public bool RunsBackwards()
        {
            var a = V[0]; var b = V[V.Count - 1];
            double dx = b.X - a.X, dy = b.Y - a.Y;
            return Math.Abs(dx) >= Math.Abs(dy) ? dx < -1e-9 : dy < -1e-9;
        }

        /// <summary>Cruces del eje con una polilínea (en planta), ordenados por distancia al origen.</summary>
        public List<ProfileMark> Crossings(IList<XYZ> poly, string label)
        {
            var res = new List<ProfileMark>();
            if (poly == null || poly.Count < 2) return res;
            double pminX = double.MaxValue, pminY = double.MaxValue, pmaxX = double.MinValue, pmaxY = double.MinValue;
            foreach (var p in poly) { pminX = Math.Min(pminX, p.X); pmaxX = Math.Max(pmaxX, p.X); pminY = Math.Min(pminY, p.Y); pmaxY = Math.Max(pmaxY, p.Y); }
            for (int i = 0; i < V.Count - 1; i++)
            {
                var a = V[i]; var b = V[i + 1];
                if (Math.Max(a.X, b.X) < pminX || Math.Min(a.X, b.X) > pmaxX || Math.Max(a.Y, b.Y) < pminY || Math.Min(a.Y, b.Y) > pmaxY) continue;
                double rx = b.X - a.X, ry = b.Y - a.Y, len = Cum[i + 1] - Cum[i];
                for (int j = 0; j < poly.Count - 1; j++)
                {
                    var p = poly[j]; var q = poly[j + 1];
                    if (Math.Max(p.X, q.X) < Math.Min(a.X, b.X) || Math.Min(p.X, q.X) > Math.Max(a.X, b.X) ||
                        Math.Max(p.Y, q.Y) < Math.Min(a.Y, b.Y) || Math.Min(p.Y, q.Y) > Math.Max(a.Y, b.Y)) continue;
                    double sx = q.X - p.X, sy = q.Y - p.Y, den = rx * sy - ry * sx;
                    if (Math.Abs(den) < 1e-12) continue;
                    double qx = p.X - a.X, qy = p.Y - a.Y;
                    double t = (qx * sy - qy * sx) / den, u = (qx * ry - qy * rx) / den;
                    if (t < -1e-9 || t > 1 + 1e-9 || u < -1e-9 || u > 1 + 1e-9) continue;
                    t = Math.Max(0, Math.Min(1, t));
                    res.Add(new ProfileMark { Dist = Cum[i] + t * len, Label = label, X = a.X + t * rx, Y = a.Y + t * ry });
                }
            }
            res.Sort((m, n) => m.Dist.CompareTo(n.Dist));
            // Un cruce justo en un vértice aparece en los dos tramos
            for (int k = res.Count - 1; k > 0; k--)
                if (res[k].Dist - res[k - 1].Dist < 1e-6) res.RemoveAt(k);
            return res;
        }

        /// <summary>Punto y dirección en una distancia. En los vértices se usa la bisectriz.</summary>
        public void PointAt(double d, out double x, out double y, out double dx, out double dy)
        {
            if (d <= 0) d = 0;
            if (d >= Length) d = Length;
            int i = Array.BinarySearch(Cum, d);
            if (i < 0) i = ~i - 1;
            if (i >= V.Count - 1) i = V.Count - 2;
            double segLen = Cum[i + 1] - Cum[i];
            double t = segLen > 0 ? (d - Cum[i]) / segLen : 0;
            x = V[i].X + t * (V[i + 1].X - V[i].X);
            y = V[i].Y + t * (V[i + 1].Y - V[i].Y);
            dx = (V[i + 1].X - V[i].X) / segLen;
            dy = (V[i + 1].Y - V[i].Y) / segLen;
            // En un vértice interior: bisectriz de los dos tramos
            const double tol = 1e-6;
            if (Math.Abs(d - Cum[i]) < tol && i > 0) Bisect(i, ref dx, ref dy);
            else if (Math.Abs(d - Cum[i + 1]) < tol && i + 1 < V.Count - 1) Bisect(i + 1, ref dx, ref dy);
        }

        void Bisect(int vi, ref double dx, ref double dy)
        {
            double l1 = Cum[vi] - Cum[vi - 1], l2 = Cum[vi + 1] - Cum[vi];
            double ax = (V[vi].X - V[vi - 1].X) / l1, ay = (V[vi].Y - V[vi - 1].Y) / l1;
            double bx = (V[vi + 1].X - V[vi].X) / l2, by = (V[vi + 1].Y - V[vi].Y) / l2;
            double sx = ax + bx, sy = ay + by, sl = Math.Sqrt(sx * sx + sy * sy);
            if (sl > 1e-9) { dx = sx / sl; dy = sy / sl; }
        }

        /// <summary>
        /// Muestrea una superficie a lo largo del eje: vértices + cada <paramref name="interval"/> m
        /// + (opcional) todos los cambios de pendiente de la superficie.
        /// </summary>
        public List<ProfilePoint> Sample(ISurface s, double interval, bool includeBreaks)
        {
            var res = new List<ProfilePoint>();
            var ts = new List<double>();
            for (int i = 0; i < V.Count - 1; i++)
            {
                double d0 = Cum[i], d1 = Cum[i + 1], len = d1 - d0;
                if (len <= 0) continue;
                ts.Clear();
                ts.Add(0);
                if (interval > 0)
                {
                    double k = Math.Ceiling(d0 / interval);
                    for (double d = k * interval; d < d1; d += interval)
                        ts.Add((d - d0) / len);
                }
                if (includeBreaks) s.AddBreaks(V[i].X, V[i].Y, V[i + 1].X, V[i + 1].Y, ts);
                GeomUtil.SortUnique(ts, 1e-7);
                foreach (double t in ts)
                {
                    if (t >= 1) continue;
                    res.Add(MakePoint(s, V[i].X + t * (V[i + 1].X - V[i].X), V[i].Y + t * (V[i + 1].Y - V[i].Y), d0 + t * len));
                }
            }
            var last = V[V.Count - 1];
            res.Add(MakePoint(s, last.X, last.Y, Length));
            return res;
        }

        static ProfilePoint MakePoint(ISurface s, double x, double y, double d)
        {
            s.TryGetZ(x, y, out double z);
            return new ProfilePoint { Dist = d, X = x, Y = y, Z = z };
        }

        /// <summary>Distancias de las estaciones de transversales: cada intervalo, más vértices y extremos si se pide.</summary>
        public List<double> Stations(double interval, bool includeVertices, bool includeEnds, double startPk = 0)
        {
            var st = new List<double>();
            if (interval > 0)
            {
                // Estaciones en PK múltiplos del intervalo
                double first = Math.Ceiling(startPk / interval) * interval - startPk;
                for (double d = first; d <= Length + 1e-6; d += interval) st.Add(Math.Min(d, Length));
            }
            if (includeEnds) { st.Add(0); st.Add(Length); }
            if (includeVertices) st.AddRange(InteriorVertexStations());
            GeomUtil.SortUnique(st, 1e-4);
            return st;
        }

        public CrossSection Section(double station, double left, double right, IList<ISurface> surfaces, double interval, bool includeBreaks)
        {
            PointAt(station, out double x, out double y, out double dx, out double dy);
            // Normal a la izquierda del sentido de avance
            double nx = -dy, ny = dx;
            var cs = new CrossSection
            {
                Station = station, X = x, Y = y, DirX = dx, DirY = dy,
                LeftX = x + nx * left, LeftY = y + ny * left,
                RightX = x - nx * right, RightY = y - ny * right
            };
            // Línea de izquierda a derecha; desplazamiento = dist - left
            var line = new Alignment(new[] { new XYZ(cs.LeftX, cs.LeftY, 0), new XYZ(cs.RightX, cs.RightY, 0) });
            foreach (var s in surfaces)
            {
                var pts = line.SampleWithFixed(s, interval, includeBreaks, left);
                foreach (var p in pts) p.Dist -= left;
                cs.Terrains.Add(pts);
            }
            return cs;
        }

        /// <summary>Como Sample, pero garantizando una muestra en <paramref name="fixedDist"/> (el eje en transversales).</summary>
        List<ProfilePoint> SampleWithFixed(ISurface s, double interval, bool includeBreaks, double fixedDist)
        {
            var pts = Sample(s, interval, includeBreaks);
            bool has = pts.Exists(p => Math.Abs(p.Dist - fixedDist) < 1e-6);
            if (!has && fixedDist > 0 && fixedDist < Length)
            {
                PointAt(fixedDist, out double x, out double y, out _, out _);
                var np = MakePoint(s, x, y, fixedDist);
                int idx = pts.FindIndex(p => p.Dist > fixedDist);
                pts.Insert(idx < 0 ? pts.Count : idx, np);
            }
            return pts;
        }

        /// <summary>Cota interpolada linealmente en un perfil muestreado.</summary>
        public static double ZAt(List<ProfilePoint> prof, double d)
        {
            if (prof.Count == 0) return double.NaN;
            if (d <= prof[0].Dist) return Math.Abs(d - prof[0].Dist) < 1e-6 ? prof[0].Z : double.NaN;
            for (int i = 1; i < prof.Count; i++)
            {
                if (d <= prof[i].Dist + 1e-9)
                {
                    var a = prof[i - 1]; var b = prof[i];
                    if (double.IsNaN(a.Z) || double.IsNaN(b.Z))
                    {
                        if (Math.Abs(d - b.Dist) < 1e-6) return b.Z;
                        if (Math.Abs(d - a.Dist) < 1e-6) return a.Z;
                        return double.NaN;
                    }
                    double span = b.Dist - a.Dist;
                    return span <= 0 ? b.Z : a.Z + (b.Z - a.Z) * (d - a.Dist) / span;
                }
            }
            return Math.Abs(d - prof[prof.Count - 1].Dist) < 1e-6 ? prof[prof.Count - 1].Z : double.NaN;
        }
    }

    public static class ProfileExport
    {
        public static void WriteLongitudinalCsv(string path, double startPk, IList<string> names, IList<List<ProfilePoint>> terrains)
        {
            var ci = CultureInfo.InvariantCulture;
            using (var w = new StreamWriter(path, false, new UTF8Encoding(false)))
            {
                var head = new StringBuilder("PK;Distancia;X;Y");
                foreach (var n in names) head.Append(";Z_" + n);
                w.WriteLine(head);
                // Unión de todas las distancias
                var ds = new List<double>();
                foreach (var t in terrains) foreach (var p in t) ds.Add(p.Dist);
                GeomUtil.SortUnique(ds, 1e-6);
                var main = terrains[0];
                foreach (double d in ds)
                {
                    var p0 = main.Find(p => Math.Abs(p.Dist - d) < 1e-6);
                    double x = p0?.X ?? double.NaN, y = p0?.Y ?? double.NaN;
                    if (p0 == null)
                        foreach (var t in terrains) { var q = t.Find(p => Math.Abs(p.Dist - d) < 1e-6); if (q != null) { x = q.X; y = q.Y; break; } }
                    var sb = new StringBuilder();
                    sb.Append(GeomUtil.FormatPk(startPk + d)).Append(';').Append((startPk + d).ToString("F3", ci))
                      .Append(';').Append(x.ToString("F3", ci)).Append(';').Append(y.ToString("F3", ci));
                    foreach (var t in terrains)
                    {
                        double z = Alignment.ZAt(t, d);
                        sb.Append(';').Append(double.IsNaN(z) ? "" : z.ToString("F3", ci));
                    }
                    w.WriteLine(sb);
                }
            }
        }

        public static void WriteSectionsCsv(string path, double startPk, IList<string> names, IList<CrossSection> sections)
        {
            var ci = CultureInfo.InvariantCulture;
            using (var w = new StreamWriter(path, false, new UTF8Encoding(false)))
            {
                w.WriteLine("PK;Superficie;Desplazamiento;X;Y;Z");
                foreach (var cs in sections)
                    for (int k = 0; k < cs.Terrains.Count; k++)
                        foreach (var p in cs.Terrains[k])
                            w.WriteLine(string.Join(";", GeomUtil.FormatPk(startPk + cs.Station), names[k],
                                p.Dist.ToString("F3", ci), p.X.ToString("F3", ci), p.Y.ToString("F3", ci),
                                double.IsNaN(p.Z) ? "" : p.Z.ToString("F3", ci)));
            }
        }
    }
}
