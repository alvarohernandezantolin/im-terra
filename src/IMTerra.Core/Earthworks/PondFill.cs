using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Resultado de un relleno a cota (spec 047, RF-8 y RF-10).</summary>
    public sealed class PondResult
    {
        /// <summary>Cota del relleno y cota del terreno en el punto señalado.</summary>
        public double Level, Ground;
        /// <summary>La orilla: contorno exterior del recinto, antihorario, a la cota del relleno.</summary>
        public List<XYZ> Shore;
        /// <summary>Contornos de las zonas del terreno que sobresalen dentro del recinto.</summary>
        public List<List<XYZ>> Islands = new List<List<XYZ>>();
        /// <summary>Área en planta del recinto (sin las islas), volumen exacto y profundidad máxima.</summary>
        public double Area, Volume, MaxDepth;
        /// <summary>La superficie nueva: el terreno con el recinto plano a la cota.</summary>
        public TriMesh Mesh;
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Relleno a cota (spec 047): el recinto es la parte del terreno por debajo de la cota conectada con el punto señalado; dentro, la superficie
    /// queda plana, como en el programa de referencia (§63). Si el recinto llega al borde de la superficie el relleno rebosa y no se crea nada: se dice hasta qué
    /// cota se podría rellenar (decisión D-2).
    /// </summary>
    public static class PondFill
    {
        const double Eps = 1e-9;

        static string F(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

        static int Start(TriMesh m, double x, double y, out double ground)
        {
            if (m == null || m.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            var loc = m.Locate(x, y, 0);
            if (loc.Kind == LocateKind.Outside || !m.TryGetZ(x, y, out ground)) throw new SurfaceException("El punto no tiene cota en la superficie.");
            return loc.Triangle;
        }

        /// <summary>
        /// Cota por debajo de la cual se puede rellenar desde ese punto sin que rebose: la menor, entre todos los caminos del punto al borde de la
        /// superficie, de la cota más alta de cada camino. Si es la del propio punto, no hay hueco que rellenar.
        /// </summary>
        public static double SpillLevel(TriMesh m, double x, double y)
        {
            double ground;
            int t0 = Start(m, x, y, out ground);
            return SpillLevel(m, t0, ground);
        }

        static double SpillLevel(TriMesh m, int t0, double ground)
        {
            var next = new List<int>[m.VertexCount];
            var border = new bool[m.VertexCount];
            for (int t = 0; t < m.TriangleCount; t++)
                for (int i = 0; i < 3; i++)
                {
                    int a = m.V[3 * t + i], b = m.V[3 * t + (i + 1) % 3];
                    (next[a] ?? (next[a] = new List<int>())).Add(b);
                    (next[b] ?? (next[b] = new List<int>())).Add(a);
                    if (m.N[3 * t + i] < 0) border[a] = border[b] = true;
                }
            // Dijkstra en el que el coste de un camino es su cota más alta
            var best = new double[m.VertexCount];
            for (int v = 0; v < m.VertexCount; v++) best[v] = double.MaxValue;
            var heap = new SortedSet<Tuple<double, int>>();
            Action<int, double> push = (v, cost) =>
            {
                if (cost >= best[v]) return;
                if (best[v] < double.MaxValue) heap.Remove(Tuple.Create(best[v], v));
                best[v] = cost;
                heap.Add(Tuple.Create(cost, v));
            };
            // un punto sobre una arista del borde ya está en el borde
            for (int i = 0; i < 3; i++) push(m.V[3 * t0 + i], Math.Max(ground, m.Z[m.V[3 * t0 + i]]));
            while (heap.Count > 0)
            {
                var item = heap.Min;
                heap.Remove(item);
                int v = item.Item2;
                if (border[v]) return item.Item1;
                foreach (int w in next[v]) push(w, Math.Max(item.Item1, m.Z[w]));
            }
            return double.MaxValue;   // sin borde: no ocurre en una superficie abierta
        }

        /// <summary>Rellena hasta <paramref name="level"/> el hueco que rodea al punto.</summary>
        public static PondResult Fill(TriMesh terrain, double x, double y, double level)
        {
            double ground;
            int t0 = Start(terrain, x, y, out ground);
            if (!(level > ground + Eps)) throw new SurfaceException("La cota debe ser mayor que " + F(ground) + ".");
            double spill = SpillLevel(terrain, t0, ground);
            if (level >= spill - Eps)
                throw new SurfaceException(spill <= ground + 1e-6
                    ? "Explanada errónea: desde ese punto el terreno vierte fuera de la superficie; no hay hueco que rellenar."
                    : "Explanada errónea: el relleno se sale de la superficie. Se puede rellenar hasta " + F(spill) + " sin llegar a ella.");

            var res = new PondResult { Level = level, Ground = ground };
            var m = terrain;
            Func<int, double> below = v => level - m.Z[v];   // positivo: bajo la cota

            // triángulos con parte bajo la cota conectados con el del punto
            var seen = new bool[m.TriangleCount];
            var queue = new Queue<int>();
            seen[t0] = true; queue.Enqueue(t0);
            var region = new List<int>();
            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                region.Add(t);
                for (int i = 0; i < 3; i++)
                {
                    int s = m.N[3 * t + i];
                    if (s < 0 || seen[s]) continue;
                    if (below(m.V[3 * t + i]) > Eps || below(m.V[3 * t + (i + 1) % 3]) > Eps) { seen[s] = true; queue.Enqueue(s); }
                }
            }

            // la orilla y las islas: los tramos a la cota de esos triángulos; de cada uno, además, su parte sumergida
            var segs = new Dictionary<string, EarthContact.Seg>();
            var twice = new HashSet<string>();
            foreach (int t in region)
            {
                var wet = new List<XYZ>();      // la parte del triángulo bajo la cota (con sus cotas del terreno)
                var shore = new List<XYZ>();    // sus puntos a la cota
                bool any = false;
                for (int i = 0; i < 3; i++)
                {
                    int a = m.V[3 * t + i], b = m.V[3 * t + (i + 1) % 3];
                    double da = below(a), db = below(b);
                    if (da >= -Eps) wet.Add(new XYZ(m.X[a], m.Y[a], m.Z[a]));
                    if (Math.Abs(da) <= Eps) shore.Add(new XYZ(m.X[a], m.Y[a], level));
                    if (da > Eps) any = true;
                    if ((da > Eps && db < -Eps) || (da < -Eps && db > Eps))
                    {
                        double f = da / (da - db);
                        var p = new XYZ(m.X[a] + f * (m.X[b] - m.X[a]), m.Y[a] + f * (m.Y[b] - m.Y[a]), level);
                        wet.Add(p); shore.Add(p);
                    }
                }
                if (!any) continue;
                for (int i = 2; i < wet.Count; i++)
                {
                    var a = wet[0]; var b = wet[i - 1]; var c = wet[i];
                    double area = Math.Abs((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X)) / 2;
                    res.Area += area;
                    res.Volume += area * (level - (a.Z + b.Z + c.Z) / 3);
                }
                foreach (var p in wet) res.MaxDepth = Math.Max(res.MaxDepth, level - p.Z);
                if (shore.Count == 2)
                {
                    string key = Key(shore[0], shore[1]);
                    if (segs.ContainsKey(key)) twice.Add(key);   // arista a la cota con agua a los dos lados: no es orilla
                    else segs[key] = new EarthContact.Seg { X1 = shore[0].X, Y1 = shore[0].Y, Z1 = level, X2 = shore[1].X, Y2 = shore[1].Y, Z2 = level };
                }
            }
            foreach (var key in twice) segs.Remove(key);

            List<List<XYZ>> rings, opens;
            EarthContact.ChainLines(segs.Values.ToList(), out rings, out opens);
            if (rings.Count == 0 || opens.Count > 0) throw new SurfaceException("Explanada errónea: la orilla no se cierra.");
            res.Shore = rings.OrderByDescending(RingArea).First();
            res.Islands = rings.Where(r => r != res.Shore).ToList();

            var opt = new EarthSurfaceOptions();
            opt.ContactLayer = opt.ExplanadaLayer;
            opt.ContactColor = opt.ExplanadaColor;
            var zone = new EarthSurface.Region { Outer = new List<XYZ>(res.Shore) };
            foreach (var island in res.Islands) zone.Islands.Add(new List<XYZ>(island));
            var info = new EarthSurfaceResult();
            res.Mesh = EarthSurface.Replace(terrain, new List<EarthSurface.Region> { zone }, null, opt, info);
            res.Warnings.AddRange(info.Warnings);
            return res;
        }

        static string Key(XYZ a, XYZ b)
        {
            string p = Math.Round(a.X * 1e5) + "," + Math.Round(a.Y * 1e5), q = Math.Round(b.X * 1e5) + "," + Math.Round(b.Y * 1e5);
            return string.CompareOrdinal(p, q) < 0 ? p + "|" + q : q + "|" + p;
        }

        static double RingArea(List<XYZ> r)
        {
            double a = 0;
            for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += (p.X - r[0].X) * (q.Y - r[0].Y) - (q.X - r[0].X) * (p.Y - r[0].Y); }
            return Math.Abs(a) / 2;
        }
    }
}
