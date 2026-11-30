using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 047: relleno a cota y talud entre superficies. Oráculos de el programa de referencia en _pruebas\movtierras_047 (§63).
    static partial class Program
    {
        static string K047(string file) { return Pruebas25(Path.Combine("movtierras_047", file)); }

        /// <summary>Diferencia máxima de cota entre dos superficies en <paramref name="n"/> puntos al azar donde la primera tiene cota; las dos deben cubrirlos.</summary>
        static double MaxDz(ISurface a, ISurface b, Bounds2 area, int n, out int missing)
        {
            var rnd = new Random(47);
            double max = 0;
            missing = 0;
            int done = 0;
            for (int guard = 0; done < n && guard < 20 * n; guard++)
            {
                double x = area.MinX + rnd.NextDouble() * (area.MaxX - area.MinX), y = area.MinY + rnd.NextDouble() * (area.MaxY - area.MinY), za, zb;
                if (!a.TryGetZ(x, y, out za)) continue;
                done++;
                if (!b.TryGetZ(x, y, out zb)) { missing++; continue; }
                max = Math.Max(max, Math.Abs(za - zb));
            }
            return max;
        }

        static string N3(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }

        /// <summary>Un hoyo de paraboloide en una retícula de 6 x 6 celdas de 10 m: el mismo de hoyo.SUP, con el origen en (0, 0).</summary>
        static TriMesh Pit047() { return Reticle(7, (c, r) => 100 + 0.5 * ((c - 3) * (c - 3) + (r - 3) * (r - 3)), (c, r, h) => true); }

        /// <summary>T1 (RF-7 a RF-10): relleno a cota sin datos externos.</summary>
        static void TestPondFill()
        {
            var pit = Pit047();
            Check(Math.Abs(PondFill.SpillLevel(pit, 30, 30) - 104.5) < 1e-9, "cota máxima del hoyo: 104,5 (" + PondFill.SpillLevel(pit, 30, 30) + ")");
            var p = PondFill.Fill(pit, 30, 30, 102);
            Check(p.Shore.Count == 18 && p.Islands.Count == 0 && p.Shore.All(q => Math.Abs(q.Z - 102) < 1e-9), "orilla de 18 vértices (" + p.Shore.Count + ")");
            Check(Math.Abs(p.Area - 10400.0 / 9) < 1e-6 && Math.Abs(p.Volume - 1051.852) < 0.001 && Math.Abs(p.MaxDepth - 2) < 1e-9, "área " + N3(p.Area) + ", volumen " + N3(p.Volume) + ", profundidad " + p.MaxDepth);
            Check(p.Mesh.Validate(false).Count == 0 && Math.Abs(PlanArea(p.Mesh) - 3600) < 1e-6, "superficie válida y con la misma planta");
            double z;
            Check(p.Mesh.TryGetZ(30, 30, out z) && Math.Abs(z - 102) < 1e-9 && p.Mesh.TryGetZ(33, 24, out z) && Math.Abs(z - 102) < 1e-9, "plano a 102 dentro");
            Check(Enumerable.Range(0, p.Mesh.VertexCount).All(v => p.Mesh.Z[v] >= 102 - 1e-9), "no queda ningún vértice por debajo de la cota");
            for (int v = 0; v < pit.VertexCount; v++)
                if (pit.Z[v] > 102 + 1e-9) Check(VertexAt(p.Mesh, pit.X[v], pit.Y[v]) >= 0, "se conservan los vértices de fuera del agua");

            // balsa de fondo plano con una isla en el centro
            var basin = Reticle(9, (c, r) => (c == 0 || r == 0 || c == 8 || r == 8) ? 15 : (c == 4 && r == 4 ? 20 : 5), (c, r, h) => true);
            var q2 = PondFill.Fill(basin, 20, 20, 10);
            Check(q2.Islands.Count == 1 && Math.Abs(PondFill.SpillLevel(basin, 20, 20) - 15) < 1e-9, "una isla; rebosa a 15 (" + q2.Islands.Count + ")");
            double zi;
            Check(q2.Mesh.TryGetZ(40, 40, out zi) && Math.Abs(zi - 20) < 1e-9 && q2.Mesh.TryGetZ(20, 20, out zi) && Math.Abs(zi - 10) < 1e-9 && q2.Mesh.Validate(false).Count == 0, "la isla queda como estaba");
            // volumen por una cuadrícula fina como comprobación independiente
            double sum = 0, zz; const double h2 = 0.25;
            for (double x = h2 / 2; x < 80; x += h2)
                for (double y = h2 / 2; y < 80; y += h2)
                    if (basin.TryGetZ(x, y, out zz) && zz < 10 && x > 5 && x < 75 && y > 5 && y < 75) sum += (10 - zz) * h2 * h2;
            Check(Math.Abs(sum - q2.Volume) / q2.Volume < 0.003, "volumen de la balsa " + N3(q2.Volume) + " frente a " + N3(sum));

            // avisos
            Check(SurfThrowsWith(() => PondFill.Fill(pit, 30, 30, 99), "La cota debe ser mayor que 100.000"), "cota por debajo del punto");
            Check(SurfThrowsWith(() => PondFill.Fill(pit, 30, 30, 107), "hasta 104.500"), "rebosa: dice la cota máxima");
            Check(SurfThrowsWith(() => PondFill.Fill(pit, 30, 30, 104.5), "Explanada errónea"), "justo a la cota de rebose también rebosa");
            Check(PondFill.Fill(pit, 30, 30, 104.49).Mesh.Validate(false).Count == 0, "un poco por debajo, no");
            Check(SurfThrowsWith(() => PondFill.Fill(pit, -5, 30, 102), "no tiene cota"), "fuera de la superficie");
            var slope = Reticle(5, (c, r) => 100 + c, (c, r, h) => true);
            Check(SurfThrowsWith(() => PondFill.Fill(slope, 22, 21, 103), "no hay hueco"), "en una ladera no hay hueco");
        }

        /// <summary>T1, criterio 1: el relleno de hoyo.SUP como el programa de referencia.</summary>
        static void TestPondFillOracle()
        {
            var terrain = SupFile.ReadMesh(K047("hoyo.SUP")).Mesh;
            var p = PondFill.Fill(terrain, 1030, 2030, 102);
            var shore = new double[] { 1030, 2010, 1040, 2013.333, 1046.667, 2020, 1050, 2030, 1047.5, 2037.5, 1046.667, 2040, 1043.333, 2043.333, 1040, 2046.667, 1037.5, 2047.5,
                1030, 2050, 1020, 2046.667, 1013.333, 2040, 1010, 2030, 1012.5, 2022.5, 1013.333, 2020, 1016.667, 2016.667, 1020, 2013.333, 1022.5, 2012.5 };
            Check(p.Shore.Count == 18, "18 vértices de orilla (" + p.Shore.Count + ")");
            for (int i = 0; i < 18; i++)
                Check(p.Shore.Any(q => Math.Abs(q.X - shore[2 * i]) <= 0.001 && Math.Abs(q.Y - shore[2 * i + 1]) <= 0.001), "orilla de el programa de referencia: (" + shore[2 * i] + ", " + shore[2 * i + 1] + ")");
            Check(Math.Abs(p.Area - 10400.0 / 9) <= 1e-6 && Math.Abs(p.Volume - 1051.852) <= 0.01, "área " + N3(p.Area) + " y volumen " + N3(p.Volume));
            var ref = SupFile.Read(K047("hoyo2.SUP"));
            int missing;
            double dz = MaxDz(ref, p.Mesh.ToTin(), ref.Bounds, 10000, out missing);
            Check(missing == 0 && dz <= 0.001, "cotas como hoyo2.SUP: " + dz + " m, sin cota " + missing);
            Check(p.Mesh.TriangleCount == ref.TriangleCount && p.Mesh.VertexCount == ref.VertexCount, "triángulos y vértices: " + p.Mesh.TriangleCount + " / " + p.Mesh.VertexCount + " (el programa de referencia " + ref.TriangleCount + " / " + ref.VertexCount + ")");
            // por mallas de 1 m como el programa de referencia: solo las celdas enteras dentro de la orilla
            var grid = VolumeEngine.Compute(terrain.ToTin(), p.Mesh.ToTin(), new VolumeOptions { CellSize = 1, Contour = new List<List<XYZ>> { p.Shore } });
            Check(Math.Abs(grid.Fill - 1047) / 1047 <= 0.005 && grid.Cut == 0, "mallas de 1 m: " + N3(grid.Fill) + " m3 (el programa de referencia)");
            Console.WriteLine("       relleno: " + N3(p.Area) + " m2, " + N3(p.Volume) + " m3 exactos, " + N3(grid.Fill) + " m3 por mallas (el programa de referencia)");
        }
    }
}
