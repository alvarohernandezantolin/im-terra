using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Número de parejas de aristas con indicadores que se cruzan de forma propia (deben ser 0).</summary>
        static int SurfCrossingPairs(TriMesh m)
        {
            var e = m.FlaggedEdges();
            int bad = 0;
            for (int i = 0; i < e.Count; i++)
                for (int j = i + 1; j < e.Count; j++)
                {
                    int a = e[i][0], b = e[i][1], c = e[j][0], d = e[j][1];
                    if (a == c || a == d || b == c || b == d) continue;
                    int o1 = GeomPredicates.Orient2D(m.X[c], m.Y[c], m.X[d], m.Y[d], m.X[a], m.Y[a]);
                    int o2 = GeomPredicates.Orient2D(m.X[c], m.Y[c], m.X[d], m.Y[d], m.X[b], m.Y[b]);
                    int o3 = GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[c], m.Y[c]);
                    int o4 = GeomPredicates.Orient2D(m.X[a], m.Y[a], m.X[b], m.Y[b], m.X[d], m.Y[d]);
                    if (o1 * o2 < 0 && o3 * o4 < 0) bad++;
                }
            return bad;
        }

        static SurfaceBuildOptions SurfBreaks(params SurfaceBreakline[] lines)
        {
            return new SurfaceBuildOptions { Breaklines = lines.ToList() };
        }

        static int SurfVertexAt(TriMesh m, double x, double y, double tol = 1e-6)
        {
            for (int i = 0; i < m.VertexCount; i++) if (Math.Abs(m.X[i] - x) <= tol && Math.Abs(m.Y[i] - y) <= tol) return i;
            return -1;
        }

        static void TestSurfaceCrossings()
        {
            var pts = SurfRandom(200, 11, 100, 1000, 2000);
            double N = double.NaN;

            // Cruce en X con cotas distintas: vértice insertado con la media y aviso
            var l1 = SurfLine(false, 1010, 2010, 10, 1090, 2090, 20);   // z = 15 en el centro
            var l2 = SurfLine(false, 1010, 2090, 30, 1090, 2010, 40);   // z = 35 en el centro
            var r = SurfaceBuilder.Build(pts, SurfBreaks(l1, l2));
            Check(r.Crossings.Count == 1 && Math.Abs(r.Crossings[0].X - 1050) < 1e-9 && Math.Abs(r.Crossings[0].Y - 2050) < 1e-9, "un cruce en (1050, 2050)");
            Check(Math.Abs(r.Crossings[0].Z - 25) < 1e-9, "cota del cruce = media de 15 y 35: " + r.Crossings[0].Z);
            Check(r.Warnings.Any(w => w.Contains("Cruce") && w.Contains("media")), "aviso del cruce con la nota de la media");
            int c = SurfVertexAt(r.Mesh, 1050, 2050);
            Check(c >= 0 && Math.Abs(r.Mesh.Z[c] - 25) < 1e-9, "el vértice del cruce está en la malla con cota 25");
            Check(r.BreakSegments == 4 && r.Mesh.FlaggedEdgeCount == 4, "cuatro tramos de rotura: " + r.BreakSegments + ", marcadas " + r.Mesh.FlaggedEdgeCount);
            Check(r.Mesh.Validate().Count == 0 && SurfCrossingPairs(r.Mesh) == 0, "malla válida y sin aristas de rotura que se corten: " + string.Join(" | ", r.Mesh.Validate()));
            Check(r.Mesh.VertexCount == 200 + 4 + 1, "vértices: 200 puntos, 4 extremos y el cruce (" + r.Mesh.VertexCount + ")");

            // Misma cota en el cruce: aviso sin la nota de la media
            var e1 = SurfLine(false, 1010, 2010, 10, 1090, 2090, 10);
            var e2 = SurfLine(false, 1010, 2090, 10, 1090, 2010, 10);
            r = SurfaceBuilder.Build(pts, SurfBreaks(e1, e2));
            Check(r.Crossings.Count == 1 && r.Crossings[0].Z == 10 && r.Warnings.Any(w => w.Contains("Cruce") && !w.Contains("media")), "cruce con la misma cota: sin nota de media");

            // Rotura sin cota que cruza otra con cota: se toma la que hay
            var n1 = SurfLine(false, 1010, 2010, N, 1090, 2090, N);
            r = SurfaceBuilder.Build(pts, SurfBreaks(n1, l2));
            Check(r.Crossings.Count == 1 && Math.Abs(r.Crossings[0].Z - 35) < 1e-9, "una rotura sin cota: cota de la otra (35)");

            // Extremo sobre otra rotura (T): sin vértice nuevo en el cruce, la otra se divide
            var h = SurfLine(false, 1010, 2050, 5, 1090, 2050, 5);
            var v = SurfLine(false, 1050, 2050, 5, 1050, 2090, 5);
            r = SurfaceBuilder.Build(pts, SurfBreaks(h, v));
            Check(r.Crossings.Count == 0 && r.BreakSegments == 3, "unión en T: sin cruce y 3 tramos (" + r.BreakSegments + ")");
            Check(r.Mesh.Validate().Count == 0 && SurfCrossingPairs(r.Mesh) == 0, "malla válida con la unión en T");

            // Tres roturas por el mismo punto: un solo vértice de cruce
            var d1 = SurfLine(false, 1010, 2010, 7, 1090, 2090, 7);
            var d2 = SurfLine(false, 1010, 2090, 7, 1090, 2010, 7);
            var hh = SurfLine(false, 1010, 2050, 7, 1090, 2050, 7);
            r = SurfaceBuilder.Build(pts, SurfBreaks(d1, d2, hh));
            Check(r.Mesh.Validate().Count == 0 && SurfCrossingPairs(r.Mesh) == 0, "tres roturas por un punto: malla válida: " + string.Join(" | ", r.Mesh.Validate()));
            Check(r.BreakSegments == 6, "seis tramos con un único punto común (" + r.BreakSegments + ")");

            // Tramos solapados y colineales: se unifican
            var s1 = SurfLine(false, 1010, 2020, 3, 1050, 2020, 3);
            var s2 = SurfLine(false, 1030, 2020, 3, 1070, 2020, 3);
            r = SurfaceBuilder.Build(pts, SurfBreaks(s1, s2));
            Check(r.Crossings.Count == 0 && r.BreakSegments == 3, "solape colineal: 3 tramos y sin cruces (" + r.BreakSegments + ")");
            Check(r.Mesh.Validate().Count == 0 && r.Mesh.FlaggedEdgeCount == 3, "malla válida, 3 aristas marcadas");

            // Rotura que pasa exactamente por un punto topográfico: el punto la divide
            var withPoint = new List<XYZ>(pts) { new XYZ(1050, 2060, 9) };
            var onP = SurfLine(false, 1020, 2060, 9, 1080, 2060, 9);
            r = SurfaceBuilder.Build(withPoint, SurfBreaks(onP));
            Check(r.Mesh.Validate().Count == 0 && r.Mesh.FlaggedEdgeCount == 2, "una rotura que pasa por un punto queda en 2 aristas (" + r.Mesh.FlaggedEdgeCount + ")");
        }

        static void TestSurfaceBreakBuild()
        {
            var pts = SurfRandom(150, 3, 100, 330000, 4080000);

            // Vértices de rotura sobre puntos: no añaden vértices y toman su cota
            var on = new SurfaceBreakline();
            on.Points.Add(new XYZ(pts[0].X, pts[0].Y, double.NaN));
            on.Points.Add(new XYZ(pts[1].X + 0.0004, pts[1].Y, double.NaN));
            on.Points.Add(new XYZ(pts[2].X, pts[2].Y - 0.0009, 500));
            var r = SurfaceBuilder.Build(pts, SurfBreaks(on));
            Check(r.Mesh.VertexCount == 150, "los extremos están sobre puntos: no se añaden vértices (" + r.Mesh.VertexCount + ")");
            Check(r.BreakSegments == 2 && r.Mesh.FlaggedEdgeCount >= 2, "dos tramos de rotura");
            Check(r.Mesh.Validate().Count == 0, "malla válida: " + string.Join(" | ", r.Mesh.Validate()));

            // Sin incluir los vértices de rotura: solo valen los segmentos apoyados en puntos
            var off = new SurfaceBreakline();
            off.Points.Add(new XYZ(pts[3].X, pts[3].Y, 1));
            off.Points.Add(new XYZ(pts[4].X, pts[4].Y, 1));
            off.Points.Add(new XYZ(pts[4].X + 5.5, pts[4].Y + 5.5, 1)); // vértice libre
            var ro = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = new List<SurfaceBreakline> { off }, IncludeBreaklineVertices = false });
            Check(ro.UnsupportedSegments == 1 && ro.BreakSegments == 1 && ro.Mesh.VertexCount == 150, "sin vértices de rotura: 1 tramo apoyado y 1 descartado");
            Check(ro.Warnings.Any(w => w.Contains("no se apoyan")), "aviso de los tramos descartados");

            // Cota nula: aviso y cota 0 en el vértice
            var nz = SurfLine(false, 330010.5, 4080010.5, double.NaN, 330050.5, 4080010.5, double.NaN);
            var rn = SurfaceBuilder.Build(pts, SurfBreaks(nz));
            Check(rn.Warnings.Any(w => w.Contains("sin cota")), "aviso de vértices de rotura sin cota");
            Check(rn.Mesh.Z[SurfVertexAt(rn.Mesh, 330010.5, 4080010.5)] == 0, "la cota nula queda en 0");

            // Capas: se guardan por arista
            var la = SurfLine(false, 330010.5, 4080020.5, 1, 330040.5, 4080020.5, 1); la.Layer = "ROT-A"; la.Color = 3;
            var lb = SurfLine(false, 330010.5, 4080060.5, 1, 330040.5, 4080060.5, 1); lb.Layer = "ROT-B"; lb.Color = 5;
            var rl = SurfaceBuilder.Build(pts, SurfBreaks(la, lb));
            Check(rl.Mesh.Layers.Count == 2 && rl.Mesh.Layers[0].Name == "ROT-A" && rl.Mesh.Layers[1].Color == 5, "tabla de capas de rotura");
            int a = SurfVertexAt(rl.Mesh, 330010.5, 4080020.5), b = SurfVertexAt(rl.Mesh, 330040.5, 4080020.5);
            Check(rl.Mesh.GetEdgeLayer(a, b) == 0 || rl.Mesh.GetEdgeLayer(a, b) == -1, "la arista A tiene la capa 0 (o está dividida en tramos)");
            bool allLayered = rl.Mesh.FlaggedEdges().All(e => rl.Mesh.GetEdgeLayer(e[0], e[1]) >= 0);
            Check(allLayered, "toda arista de rotura tiene capa");

            // Aristas de rotura que quedan fuera tras filtrar triángulos: se limpian los indicadores
            var far = SurfLine(false, 330000.5, 4080000.5, 1, 330099.5, 4080099.5, 1);
            var rf = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = new List<SurfaceBreakline> { far }, MaxEdgeLength = 8 });
            Check(rf.Mesh.FlaggedEdges().All(e => rf.Mesh.TriangleOfVertex(e[0]) >= 0 && rf.Mesh.TriangleOfVertex(e[1]) >= 0), "las aristas marcadas existen en la malla");

            // Estrés: 12 roturas aleatorias de 2 a 4 vértices; malla siempre válida y sin cruces entre roturas
            for (int seed = 1; seed <= 15; seed++)
            {
                var rnd = new Random(seed);
                var lines = new List<SurfaceBreakline>();
                for (int k = 0; k < 12; k++)
                {
                    var l = new SurfaceBreakline();
                    int nv = rnd.Next(2, 5);
                    double x0 = 330000 + rnd.NextDouble() * 100, y0 = 4080000 + rnd.NextDouble() * 100;
                    for (int j = 0; j < nv; j++)
                    {
                        l.Points.Add(new XYZ(x0, y0, 10 + rnd.NextDouble() * 10));
                        x0 += (rnd.NextDouble() - 0.5) * 40; y0 += (rnd.NextDouble() - 0.5) * 40;
                        x0 = Math.Max(330000, Math.Min(330100, x0)); y0 = Math.Max(4080000, Math.Min(4080100, y0));
                    }
                    lines.Add(l);
                }
                SurfaceBuildResult res;
                try { res = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = lines }); }
                catch (SurfaceException ex) { Check(false, "semilla " + seed + ": " + ex.Message); return; }
                var errs = res.Mesh.Validate();
                Check(errs.Count == 0, "semilla " + seed + ": malla válida: " + string.Join(" | ", errs));
                Check(SurfCrossingPairs(res.Mesh) == 0, "semilla " + seed + ": sin cruces entre aristas de rotura");
                Check(SurfNonDelaunay(res.Mesh) == 0, "semilla " + seed + ": aristas sin indicadores Delaunay");
            }
        }

        /// <summary>prueba_rotura de el programa de referencia: una rotura 2D (elevación 47) cruza una 3D; el programa de referencia no insertó vértice en el cruce (185 triángulos, 103 vértices); IM-Terra sí.</summary>
        static void TestSurfaceBreakPruebaRotura()
        {
            var src = SupFile.Read(Pruebas25("prueba_puntos.SUP"));
            var pts = new List<XYZ>();
            for (int i = 0; i < src.VertexCount; i++) pts.Add(new XYZ(src.X[i], src.Y[i], src.Z[i]));
            var r2d = SurfLine(false, 254, 280, 47, 266, 280, 47);
            var r3d = SurfLine(false, 257.836, 264.781, 46.57, 258.914, 274.491, 46.76, 260.736, 284.925, 47.13, 262.893, 293.434, 47.43);
            var r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { Breaklines = new List<SurfaceBreakline> { r2d, r3d }, MaxEdgeLength = 50 });
            Check(r.Crossings.Count == 1, "las dos roturas de prueba_rotura se cruzan una vez");
            double cx = r.Crossings[0].X;
            Check(Math.Abs(r.Crossings[0].Y - 280) < 1e-9 && cx > 259.5 && cx < 260.1, "cruce en (" + cx + ", 280)");
            // cota: 2D = 47; la 3D en y = 280 vale 46,955; media 46,977 (la diferencia es de unos 4 cm)
            Check(Math.Abs(r.Crossings[0].Z - 46.9775) < 0.002, "cota del cruce = media de 47 y 46,955: " + r.Crossings[0].Z);
            Check(r.Mesh.VertexCount == 101 + 2 + 1, "vértices: 101 puntos, 2 extremos de la rotura 2D y el cruce (" + r.Mesh.VertexCount + "; el programa de referencia: 103)");
            Check(r.BreakSegments == 6, "seis tramos de rotura (" + r.BreakSegments + ")");
            Check(r.Mesh.Validate().Count == 0 && SurfCrossingPairs(r.Mesh) == 0, "malla válida y consistente: " + string.Join(" | ", r.Mesh.Validate()));
            int v0 = SurfVertexAt(r.Mesh, 254, 280);
            Check(v0 >= 0 && r.Mesh.Z[v0] == 47, "el extremo de la rotura 2D toma la elevación 47, como en el programa de referencia");
            Console.WriteLine("       prueba_rotura: " + r.Mesh.TriangleCount + " triángulos y " + r.Mesh.VertexCount + " vértices (el programa de referencia sin vértice en el cruce: 185 y 103)");
        }
    }
}
