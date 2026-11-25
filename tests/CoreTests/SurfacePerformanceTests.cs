using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static void TestSurfaceProgress()
        {
            var pts = SurfRandom(2000, 4, 500, 330000, 4080000);
            var lines = new List<SurfaceBreakline>();
            var rnd = new Random(5);
            for (int k = 0; k < 40; k++)
            {
                var l = new SurfaceBreakline();
                double x = 330000 + rnd.NextDouble() * 500, y = 4080000 + rnd.NextDouble() * 500;
                for (int j = 0; j < 5; j++)
                {
                    l.Points.Add(new XYZ(Math.Min(330500, Math.Max(330000, x)), Math.Min(4080500, Math.Max(4080000, y)), 10));
                    x += (rnd.NextDouble() - 0.5) * 60; y += (rnd.NextDouble() - 0.5) * 60;
                }
                lines.Add(l);
            }
            var values = new List<double>();
            var r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = lines }, f => { values.Add(f); return true; });
            Check(values.Count >= 5, "se informó el progreso (" + values.Count + " veces)");
            bool inc = true;
            for (int i = 1; i < values.Count; i++) if (values[i] < values[i - 1]) inc = false;
            Check(inc && values[0] == 0 && values[values.Count - 1] == 1, "progreso creciente de 0 a 1");
            Check(r.Mesh.Validate().Count == 0, "la construcción con progreso da una malla válida");

            // Cancelar en cualquier momento: SurfaceException con Cancelled y sin resultado
            int n = values.Count;
            for (int stop = 1; stop < n; stop += Math.Max(1, n / 8))
            {
                int calls = 0;
                SurfaceException caught = null;
                try { SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = lines }, f => ++calls < stop); }
                catch (SurfaceException ex) { caught = ex; }
                Check(caught != null && caught.Cancelled, "cancelar en la llamada " + stop + " lanza SurfaceException cancelada");
            }
            // Un error normal no es una cancelación
            SurfaceException other = null;
            try { SurfaceBuilder.Build(new List<XYZ>(), null); } catch (SurfaceException ex) { other = ex; }
            Check(other != null && !other.Cancelled, "un error de entrada no es una cancelación");
        }

        /// <summary>200 000 puntos con 100 roturas de 15 vértices en menos de 30 s (límite de la spec).</summary>
        static void TestSurfacePerformance()
        {
            var pts = SurfRandom(200000, 8, 2000, 330000, 4080000);
            var lines = new List<SurfaceBreakline>();
            var rnd = new Random(9);
            for (int k = 0; k < 100; k++)
            {
                var l = new SurfaceBreakline();
                double x = 330100 + rnd.NextDouble() * 1800, y = 4080100 + rnd.NextDouble() * 1800;
                for (int j = 0; j < 15; j++)
                {
                    l.Points.Add(new XYZ(x, y, 100 + rnd.NextDouble()));
                    x += (rnd.NextDouble() - 0.5) * 80; y += (rnd.NextDouble() - 0.5) * 80;
                }
                lines.Add(l);
            }
            var sw = Stopwatch.StartNew();
            var r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = lines });
            sw.Stop();
            Check(sw.Elapsed.TotalSeconds < 30, "200 000 puntos y 100 roturas en " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s (límite 30 s)");
            Check(r.Mesh.TriangleCount > 390000, "triángulos: " + r.Mesh.TriangleCount);
            var e = r.Mesh.Validate();
            Check(e.Count == 0, "malla válida: " + string.Join(" | ", e));
            Check(SurfCrossingPairsFast(r.Mesh) == 0, "sin cruces entre aristas de rotura");
            Console.WriteLine("       rendimiento: " + pts.Count + " puntos, " + r.BreakSegments + " tramos de rotura, " + r.Crossings.Count + " cruces, " +
                              r.Mesh.TriangleCount + " triángulos en " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s");
        }

        /// <summary>Cruces entre aristas marcadas usando una rejilla (el recuento total puede ser grande).</summary>
        static int SurfCrossingPairsFast(TriMesh m)
        {
            var e = m.FlaggedEdges();
            var cells = new Dictionary<long, List<int>>();
            double cs = 50;
            double minx = double.MaxValue, miny = double.MaxValue;
            for (int i = 0; i < m.VertexCount; i++) { minx = Math.Min(minx, m.X[i]); miny = Math.Min(miny, m.Y[i]); }
            Func<double, double, long> key = (x, y) => ((long)Math.Floor((x - minx) / cs) << 32) | (uint)(long)Math.Floor((y - miny) / cs);
            for (int i = 0; i < e.Count; i++)
            {
                int a = e[i][0], b = e[i][1];
                long k0x = (long)Math.Floor((Math.Min(m.X[a], m.X[b]) - minx) / cs), k1x = (long)Math.Floor((Math.Max(m.X[a], m.X[b]) - minx) / cs);
                long k0y = (long)Math.Floor((Math.Min(m.Y[a], m.Y[b]) - miny) / cs), k1y = (long)Math.Floor((Math.Max(m.Y[a], m.Y[b]) - miny) / cs);
                for (long kx = k0x; kx <= k1x; kx++)
                    for (long ky = k0y; ky <= k1y; ky++)
                    {
                        long kk = (kx << 32) | (uint)ky;
                        List<int> l;
                        if (!cells.TryGetValue(kk, out l)) cells[kk] = l = new List<int>();
                        l.Add(i);
                    }
            }
            int bad = 0;
            foreach (var l in cells.Values)
                for (int p = 0; p < l.Count; p++)
                    for (int q = p + 1; q < l.Count; q++)
                    {
                        int a = e[l[p]][0], b = e[l[p]][1], c = e[l[q]][0], d = e[l[q]][1];
                        if (a == c || a == d || b == c || b == d) continue;
                        int o1 = GeomPredicates.Orient2D(m.X[c], m.Y[c], m.X[d], m.Y[d], m.X[a], m.Y[a]);
                        int o2 = GeomPredicates.Orient2D(m.X[c], m.Y[c], m.X[d], m.Y[d], m.X[b], m.Y[b]);
                        int o3 = GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[c], m.Y[c]);
                        int o4 = GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[d], m.Y[d]);
                        if (o1 * o2 < 0 && o3 * o4 < 0) bad++;
                    }
            return bad;
        }
    }
}
