using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Una zona: triángulos que comparten arista y tienen la misma clase de la paleta.</summary>
    public sealed class MapZone
    {
        public int Class;
        public int TriangleCount;
        /// <summary>Área en planta (m²).</summary>
        public double Area;
        /// <summary>Contornos cerrados (el primer punto no se repite al final): el exterior y, si los hay, los huecos.</summary>
        public List<List<XYZ>> Loops = new List<List<XYZ>>();
    }

    /// <summary>
    /// «Contornos de zonas» del mapa de pendientes (spec 023, RF-4b; diseño propio D-D): agrupa los triángulos conexos de la misma clase y
    /// extrae el contorno de cada agrupación. Los triángulos sin color (clase &lt; 0) no forman zonas.
    /// </summary>
    public static class ZoneContours
    {
        public static List<MapZone> Build(TerrainTriangles t, int[] cls)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (cls == null || cls.Length != t.Count) throw new ArgumentException("Falta la clase de cada triángulo.");
            int n = t.Count;
            // identificador de vértice por coordenadas (los triángulos de una lista plana repiten los vértices)
            var ids = new Dictionary<Tuple<long, long>, int>();
            var vx = new List<double>(); var vy = new List<double>(); var vz = new List<double>();
            var tv = new int[3 * n];
            for (int i = 0; i < 3 * n; i++)
            {
                var key = Key(t.X[i], t.Y[i]);
                if (!ids.TryGetValue(key, out int id)) { id = vx.Count; ids[key] = id; vx.Add(t.X[i]); vy.Add(t.Y[i]); vz.Add(t.Z[i]); }
                tv[i] = id;
            }
            // aristas → triángulos
            var edgeTri = new Dictionary<long, List<int>>();
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    long e = EdgeKey(tv[3 * i + k], tv[3 * i + (k + 1) % 3]);
                    if (!edgeTri.TryGetValue(e, out var l)) edgeTri[e] = l = new List<int>(2);
                    l.Add(i);
                }
            // agrupación (unión-búsqueda) por clase
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            Func<int, int> find = null;
            find = a => { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; };
            foreach (var kv in edgeTri)
            {
                var l = kv.Value;
                for (int a = 0; a < l.Count; a++)
                    for (int b = a + 1; b < l.Count; b++)
                        if (cls[l[a]] >= 0 && cls[l[a]] == cls[l[b]]) parent[find(l[a])] = find(l[b]);
            }
            // aristas de contorno de cada grupo, orientadas con el interior a la izquierda
            var groups = new Dictionary<int, MapZone>();
            var outs = new Dictionary<int, Dictionary<int, List<int>>>();   // grupo → vértice origen → destinos
            for (int i = 0; i < n; i++)
            {
                if (cls[i] < 0) continue;
                int g = find(i);
                if (!groups.TryGetValue(g, out var z)) { groups[g] = z = new MapZone { Class = cls[i] }; outs[g] = new Dictionary<int, List<int>>(); }
                z.TriangleCount++;
                int a0 = tv[3 * i], b0 = tv[3 * i + 1], c0 = tv[3 * i + 2];
                double area2 = (vx[b0] - vx[a0]) * (vy[c0] - vy[a0]) - (vx[c0] - vx[a0]) * (vy[b0] - vy[a0]);
                z.Area += Math.Abs(area2) / 2;
                if (area2 < 0) { int tmp = b0; b0 = c0; c0 = tmp; }     // antihorario
                int[] vs = { a0, b0, c0 };
                for (int k = 0; k < 3; k++)
                {
                    int p = vs[k], q = vs[(k + 1) % 3];
                    bool boundary = false;
                    foreach (int other in edgeTri[EdgeKey(p, q)])
                        if (other != i && find(other) != g) boundary = true;
                    if (edgeTri[EdgeKey(p, q)].Count == 1) boundary = true;
                    if (!boundary) continue;
                    var o = outs[g];
                    if (!o.TryGetValue(p, out var d)) o[p] = d = new List<int>(1);
                    d.Add(q);
                }
            }
            var res = new List<MapZone>();
            foreach (var kv in groups)
            {
                var z = kv.Value; var o = outs[kv.Key];
                foreach (var start in new List<int>(o.Keys))
                {
                    while (o.TryGetValue(start, out var ds) && ds.Count > 0)
                    {
                        var loop = new List<int>();
                        int cur = start;
                        while (true)
                        {
                            loop.Add(cur);
                            if (!o.TryGetValue(cur, out var nx) || nx.Count == 0) break;
                            int next = nx[nx.Count - 1]; nx.RemoveAt(nx.Count - 1);
                            cur = next;
                            if (cur == start) break;
                        }
                        if (loop.Count >= 3) z.Loops.Add(Simplify(loop, vx, vy, vz));
                    }
                }
                res.Add(z);
            }
            res.Sort((a, b) => a.Class != b.Class ? a.Class.CompareTo(b.Class) : b.Area.CompareTo(a.Area));
            return res;
        }

        static List<XYZ> Simplify(List<int> loop, List<double> vx, List<double> vy, List<double> vz)
        {
            var pts = new List<XYZ>();
            int m = loop.Count;
            for (int i = 0; i < m; i++)
            {
                int p = loop[(i + m - 1) % m], c = loop[i], q = loop[(i + 1) % m];
                double cross = (vx[c] - vx[p]) * (vy[q] - vy[c]) - (vy[c] - vy[p]) * (vx[q] - vx[c]);
                double scale = Math.Abs(vx[c] - vx[p]) + Math.Abs(vy[c] - vy[p]) + Math.Abs(vx[q] - vx[c]) + Math.Abs(vy[q] - vy[c]);
                if (Math.Abs(cross) <= 1e-9 * scale * scale && ((vx[c] - vx[p]) * (vx[q] - vx[c]) + (vy[c] - vy[p]) * (vy[q] - vy[c])) > 0) continue;   // colineal y sin giro
                pts.Add(new XYZ(vx[c], vy[c], vz[c]));
            }
            return pts;
        }

        static Tuple<long, long> Key(double x, double y) => Tuple.Create((long)Math.Round(x * 1e4), (long)Math.Round(y * 1e4));
        static long EdgeKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
    }
}
