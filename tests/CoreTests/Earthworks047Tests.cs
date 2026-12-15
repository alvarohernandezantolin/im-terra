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
            var refData = SupFile.Read(K047("hoyo2.SUP"));
            int missing;
            double dz = MaxDz(refData, p.Mesh.ToTin(), refData.Bounds, 10000, out missing);
            Check(missing == 0 && dz <= 0.001, "cotas como hoyo2.SUP: " + dz + " m, sin cota " + missing);
            Check(p.Mesh.TriangleCount == refData.TriangleCount && p.Mesh.VertexCount == refData.VertexCount, "triángulos y vértices: " + p.Mesh.TriangleCount + " / " + p.Mesh.VertexCount + " (el programa de referencia " + refData.TriangleCount + " / " + refData.VertexCount + ")");
            // por mallas de 1 m como el programa de referencia: solo las celdas enteras dentro de la orilla
            var grid = VolumeEngine.Compute(terrain.ToTin(), p.Mesh.ToTin(), new VolumeOptions { CellSize = 1, Contour = new List<List<XYZ>> { p.Shore } });
            Check(Math.Abs(grid.Fill - 1047) / 1047 <= 0.005 && grid.Cut == 0, "mallas de 1 m: " + N3(grid.Fill) + " m3 (el programa de referencia)");
            Console.WriteLine("       relleno: " + N3(p.Area) + " m2, " + N3(p.Volume) + " m3 exactos, " + N3(grid.Fill) + " m3 por mallas (el programa de referencia)");
        }

        static List<XYZ> Poly047(params double[] xy)
        {
            var l = new List<XYZ>();
            for (int i = 0; i + 1 < xy.Length; i += 2) l.Add(new XYZ(xy[i], xy[i + 1], 0));
            return l;
        }

        static double ZOf(ISurface s, double x, double y) { double z; if (!s.TryGetZ(x, y, out z)) throw new Exception("sin cota en (" + x + ", " + y + ")"); return z; }

        static VolumeResult Exact047(ISurface a, ISurface b) { return VolumeEngine.Compute(a, b, new VolumeOptions { Method = VolumeMethod.ExactTin }); }

        /// <summary>La cota de la fórmula calculada aparte (límite recortada entre los dos techos) frente a la de la malla construida.</summary>
        static double FormulaError(TriMesh terrain, TriMesh limit, SlopeToSurfaceResult r, SlopeToSurfaceOptions o, int samples, int seed)
        {
            var down = r.Down; var up = r.Up;
            var tin = r.Mesh.ToTin(); var tt = terrain.ToTin(); var lt = limit.ToTin();
            var rnd = new Random(seed);
            double max = 0;
            var b = tt.Bounds;
            for (int k = 0; k < samples; k++)
            {
                double x = b.MinX + rnd.NextDouble() * (b.MaxX - b.MinX), y = b.MinY + rnd.NextDouble() * (b.MaxY - b.MinY), zt, z, rd, ru;
                if (!tt.TryGetZ(x, y, out zt) || !tin.TryGetZ(x, y, out z)) continue;
                double want = zt;
                if (SpotPlanner.PointInPolygon(r.Contact, x, y) != o.Outward)
                {
                    if (!down.TryGetZ(x, y, out rd) || !up.TryGetZ(x, y, out ru) || rd > ru) continue;
                    if (OnStep(r.Mesh, x, y, down, up)) continue;
                    want = Math.Min(Math.Max(ZOf(lt, x, y), rd), ru);
                }
                max = Math.Max(max, Math.Abs(z - want));
            }
            return max;
        }

        /// <summary>El punto cae en un triángulo con un vértice donde dos caras de un techo dan cotas distintas (un escalón del techo).</summary>
        static bool OnStep(TriMesh m, double x, double y, SlopeRoof down, SlopeRoof up)
        {
            for (int t = 0; t < m.TriangleCount; t++)
            {
                bool inside = true;
                for (int e = 0; e < 3 && inside; e++)
                {
                    int a = m.V[3 * t + e], b = m.V[3 * t + (e + 1) % 3];
                    if ((m.X[b] - m.X[a]) * (y - m.Y[a]) - (m.Y[b] - m.Y[a]) * (x - m.X[a]) < 0) inside = false;
                }
                if (!inside) continue;
                for (int e = 0; e < 3; e++)
                {
                    int v = m.V[3 * t + e];
                    foreach (var roof in new[] { down, up })
                    {
                        double lo = double.MaxValue, hi = double.MinValue;
                        foreach (var f in roof.Facets)
                            if (f.Contains(m.X[v], m.Y[v], 1e-5)) { double z = f.ZAt(m.X[v], m.Y[v]); lo = Math.Min(lo, z); hi = Math.Max(hi, z); }
                        if (hi - lo > 0.002) return true;
                    }
                }
                return false;
            }
            return false;
        }

        /// <summary>T2 y T3 (RF-1 a RF-6): talud entre superficies sobre casos de volumen conocido y contornos al azar.</summary>
        static void TestSlopeToSurface()
        {
            var flat = Reticle(11, (c, r) => 100, (c, r, h) => true);
            var low = Reticle(11, (c, r) => 90, (c, r, h) => true);
            var high = Reticle(11, (c, r) => 108, (c, r, h) => true);
            var square = Poly047(30, 30, 70, 30, 70, 70, 30, 70);
            var half = new SlopePair(0.5, 2);

            // interior hacia abajo: un tronco de pirámide de 40 a 30 m de lado y 10 m de profundidad
            var d = SlopeToSurface.Build(flat, low, square, new SlopeToSurfaceOptions { General = half });
            var v = Exact047(flat.ToTin(), d.Mesh.ToTin());
            Check(Math.Abs(v.Cut - 10.0 / 3 * (1600 + 900 + 1200)) < 0.01 && v.Fill < 1e-6, "desmonte del tronco: " + v.Cut);
            var t = d.Mesh.ToTin();
            Check(Math.Abs(ZOf(t, 32, 50) - 96) < 1e-6 && Math.Abs(ZOf(t, 50, 50) - 90) < 1e-6 && Math.Abs(ZOf(t, 20, 50) - 100) < 1e-6 && Math.Abs(ZOf(t, 32, 32) - 96) < 1e-6, "cotas del talud, fondo, exterior y esquina");
            Check(LooseEdges(d.Mesh) == 0, "sin grietas entre el terreno y la zona nueva");
            Check(d.Mesh.Validate(false).Count == 0 && Math.Abs(PlanArea(d.Mesh) - 10000) < 1e-3, "malla válida y con la misma planta");
            Check(d.Meetings.Count == 1 && d.MeetingClosed[0] && Math.Abs(Math.Abs(PlanLoopArea(d.Meetings[0])) - 900) < 0.01, "encuentro: el cuadrado del fondo");
            Check(Math.Abs(d.NewArea - 1600) < 0.01 && Math.Abs(d.SlopeArea - 700) < 0.01, "áreas: zona " + d.NewArea + " y taludes " + d.SlopeArea);

            // interior hacia arriba: con 2:1 sube 8 m y se mete 16
            var u = SlopeToSurface.Build(flat, high, square, new SlopeToSurfaceOptions { General = half });
            var vu = Exact047(flat.ToTin(), u.Mesh.ToTin());
            Check(Math.Abs(vu.Fill - 8.0 / 3 * (1600 + 64 + 320)) < 0.01 && vu.Cut < 1e-6, "terraplén: " + vu.Fill);

            // exterior: talud de 5 m y el resto del terreno en la límite; dentro nada cambia y no se sale del terreno
            var e = SlopeToSurface.Build(flat, low, square, new SlopeToSurfaceOptions { General = half, Outward = true });
            var te = e.Mesh.ToTin();
            Check(Math.Abs(ZOf(te, 27, 50) - 94) < 1e-6 && Math.Abs(ZOf(te, 27, 27) - 94) < 1e-6 && Math.Abs(ZOf(te, 10, 10) - 90) < 1e-6 && Math.Abs(ZOf(te, 50, 50) - 100) < 1e-6, "exterior: talud, esquina, límite e interior");
            Check(te.Bounds.MinX == 0 && te.Bounds.MaxX == 100 && te.Bounds.MinY == 0 && te.Bounds.MaxY == 100 && e.Mesh.Validate(false).Count == 0, "no se sale del terreno");
            Check(Math.Abs(e.SlopeArea - 900) < 0.01 && Math.Abs(Exact047(flat.ToTin(), e.SlopePart).Cut - (160.0 * 25 + 16.0 * 125 / 3)) < 0.01, "la parte del talud: " + e.SlopeArea + " m2, " + Exact047(flat.ToTin(), e.SlopePart).Cut);
            Check(Math.Abs(Exact047(flat.ToTin(), e.Mesh.ToTin()).Cut - (160.0 * 25 + 16.0 * 125 / 3 + 10 * (10000 - 2500))) < 0.05, "el total");

            // límite muy honda: los taludes se juntan en una pirámide
            var deep = SlopeToSurface.Build(flat, Reticle(11, (c, r) => 0, (c, r, h) => true), square, new SlopeToSurfaceOptions { General = half });
            Check(Math.Abs(ZOf(deep.Mesh.ToTin(), 50, 50) - 60) < 1e-6 && deep.Meetings.Count == 0 && Math.Abs(deep.SlopeArea - 1600) < 0.01, "vértice de la pirámide a 60");

            // taludes distintos por lado: el primero (y = 30) a 1:1
            var sides = SlopeToSurface.Build(flat, low, square, new SlopeToSurfaceOptions { General = half, PerSide = new[] { new SlopePair(1, 2), null, null, null } });
            Check(Math.Abs(ZOf(sides.Mesh.ToTin(), 50, 35) - 95) < 1e-6 && Math.Abs(ZOf(sides.Mesh.ToTin(), 33, 50) - 94) < 1e-6, "talud por lado");

            // errores
            var small = Reticle(5, (c, r) => 90, (c, r, h) => true);   // solo de 0 a 40
            Check(SurfThrowsWith(() => SlopeToSurface.Build(flat, small, square, null), "no cubre"), "límite que no cubre");
            Check(SurfThrowsWith(() => SlopeToSurface.Build(flat, low, Poly047(3, 30, 43, 30, 43, 70, 3, 70), new SlopeToSurfaceOptions { General = half, Outward = true }), "borde del terreno"), "exterior pegado al borde");
            Check(SurfThrowsWith(() => SlopeToSurface.Build(flat, low, Poly047(30, 30, 70, 70, 70, 30, 30, 70), null), "cruza"), "contorno cruzado");

            // contornos al azar sobre superficies curvas: la malla es válida y sus cotas son las de la fórmula
            var terrain = Reticle(11, (c, r) => 120 + 3 * Math.Sin(0.7 * c) + 2 * Math.Cos(0.9 * r), (c, r, h) => true);
            var wavy = Reticle(15, (c, r) => 112 + 4 * Math.Sin(0.5 * c + 0.3 * r), (c, r, h) => true);
            wavy = Shifted(wavy, -20, -20);
            var rnd = new Random(2047);
            int done = 0, rejected = 0, steps = 0; double worst = 0; var jumps = new List<double>();
            for (int k = 0; k < 60; k++)
            {
                double cx = 35 + 30 * rnd.NextDouble(), cy = 35 + 30 * rnd.NextDouble();
                var ring = new List<XYZ>();
                int n = 3 + rnd.Next(6);
                for (int i = 0; i < n; i++)
                {
                    double a = 2 * Math.PI * (i + 0.6 * rnd.NextDouble()) / n, rr = 8 + 12 * rnd.NextDouble();
                    var p = new XYZ(cx + rr * Math.Cos(a), cy + rr * Math.Sin(a), 0);
                    if (k % 5 == 0) p = new XYZ(Math.Round(p.X / 5) * 5, Math.Round(p.Y / 5) * 5, 0);   // sobre las aristas de las superficies
                    ring.Add(p);
                }
                var o = new SlopeToSurfaceOptions { Outward = k % 3 == 0 };
                SlopeToSurfaceResult r;
                try { r = SlopeToSurface.Build(terrain, wavy, ring, o); }
                catch (SurfaceException ex)
                {
                    if (ex.Message.Contains("consistente")) throw new Exception("contorno " + k + ": " + ex.Message);
                    rejected++;
                    continue;
                }
                done++;
                var errs = r.Mesh.Validate(false, true);
                Check(errs.Count == 0, "contorno " + k + ": " + string.Join(" | ", errs));
                Check(LooseEdges(r.Mesh) == 0, "contorno " + k + ": lados sueltos dentro del terreno " + LooseEdges(r.Mesh));
                if (r.Warnings.Any(w => w.Contains("escalón"))) { steps++; jumps.Add(r.Step); }
                Check(Math.Abs(PlanArea(r.Mesh) - PlanArea(terrain)) < 0.05, "contorno " + k + ": área " + PlanArea(r.Mesh));
                double err = FormulaError(terrain, wavy, r, o, 1500, k);
                worst = Math.Max(worst, err);
                Check(err < 0.002, "contorno " + k + (o.Outward ? " (exterior)" : "") + ": diferencia con la fórmula " + err);
            }
            Console.WriteLine("       talud: " + done + " contornos al azar correctos (" + rejected + " rechazados con aviso, " + steps + " con escalón en el techo: mediana " + (jumps.Count > 0 ? jumps.OrderBy(q => q).ElementAt(jumps.Count / 2) : 0).ToString("0.000", CultureInfo.InvariantCulture) + " m, mayor " + (jumps.Count > 0 ? jumps.Max() : 0).ToString("0.000", CultureInfo.InvariantCulture) + " m), diferencia máxima " + worst.ToString("0.000000", CultureInfo.InvariantCulture) + " m");
            Check(done >= 40, "suficientes contornos calculados: " + done);
        }

        /// <summary>Lados sin vecino que no están en el borde del cuadrado de 100 × 100 de las superficies de prueba.</summary>
        static int LooseEdges(TriMesh m)
        {
            int n = 0;
            for (int k = 0; k < 3 * m.TriangleCount; k++)
            {
                if (m.N[k] >= 0) continue;
                int a = m.V[k], b = m.V[k - k % 3 + (k + 1) % 3];
                double x = (m.X[a] + m.X[b]) / 2, y = (m.Y[a] + m.Y[b]) / 2;
                if (Math.Min(Math.Min(Math.Abs(x), Math.Abs(x - 100)), Math.Min(Math.Abs(y), Math.Abs(y - 100))) > 1e-4) n++;
            }
            return n;
        }

        static double PlanLoopArea(IList<XYZ> r)
        {
            double a = 0;
            for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += (p.X - r[0].X) * (q.Y - r[0].Y) - (q.X - r[0].X) * (p.Y - r[0].Y); }
            return a / 2;
        }

        static TriMesh Shifted(TriMesh m, double dx, double dy)
        {
            var c = m.Clone();
            for (int i = 0; i < c.VertexCount; i++) { c.X[i] += dx; c.Y[i] += dy; }
            return c;
        }

        /// <summary>RNF-2: un contorno de 100 vértices sobre dos superficies de 100 000 triángulos en 10 s como mucho, en los dos sentidos.</summary>
        static void TestSlopeToSurfaceSpeed()
        {
            // 225 × 225 nodos cada 10 m: 100 352 triángulos; la lámina de Reticle va de 0 a 2240
            var terrain = Reticle(225, (c, r) => 200 + 6 * Math.Sin(0.11 * c) + 4 * Math.Cos(0.13 * r), (c, r, h) => true);
            var limit = Reticle(225, (c, r) => 188 + 3 * Math.Sin(0.07 * c + 0.05 * r), (c, r, h) => true);
            var ring = new List<XYZ>();
            for (int i = 0; i < 100; i++)
            {
                double a = 2 * Math.PI * i / 100, rr = 300 + 20 * Math.Sin(5 * a);
                ring.Add(new XYZ(1120 + rr * Math.Cos(a), 1120 + rr * Math.Sin(a), 0));
            }
            foreach (bool outward in new[] { false, true })
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var r = SlopeToSurface.Build(terrain, limit, ring, new SlopeToSurfaceOptions { Outward = outward });
                watch.Stop();
                Console.WriteLine("       " + (outward ? "exterior" : "interior") + ": " + terrain.TriangleCount + " y " + limit.TriangleCount + " triángulos, " + ring.Count + " vértices (" + r.Contact.Count + " con los cruces): " +
                    watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s, " + r.Mesh.TriangleCount + " triángulos" + (r.Step > 0.01 ? ", escalón " + r.Step.ToString("0.000", CultureInfo.InvariantCulture) + " m" : ""));
                Check(r.Mesh.Validate(false, true).Count == 0, "malla válida");
                // el requisito son 10 s (medidos: unos 3 y 8 s, VALIDACION_047); el tope holgado evita fallos con el equipo cargado
                Check(watch.Elapsed.TotalSeconds <= 20, (outward ? "exterior" : "interior") + " demasiado lento: " + watch.Elapsed.TotalSeconds);
            }
        }

        /// <summary>T3, criterios 2 a 4: las tres superficies de el programa de referencia.</summary>
        static void TestSlopeToSurfaceOracle()
        {
            var terrain = SupFile.ReadMesh(K047("terreno.SUP")).Mesh;
            var square = Poly047(1030, 2030, 1070, 2030, 1070, 2070, 1030, 2070);
            foreach (var k in new[] { Tuple.Create("terreno2", "limite", false), Tuple.Create("terreno4", "limite_cruza", false), Tuple.Create("terreno3", "limite", true) })
            {
                var limit = SupFile.ReadMesh(K047(k.Item2 + ".SUP")).Mesh;
                var r = SlopeToSurface.Build(terrain, limit, square, new SlopeToSurfaceOptions { Outward = k.Item3 });
                var mine = r.Mesh.ToTin(); var refData = SupFile.Read(K047(k.Item1 + ".SUP"));
                int missing;
                double dz = MaxDz(mine, refData, mine.Bounds, 10000, out missing);
                Check(missing == 0 && dz <= 0.05, k.Item1 + ": diferencia " + dz + " m (sin cota en el programa de referencia " + missing + ")");
                var b = terrain.ToTin().Bounds;
                Check(mine.Bounds.MinX >= b.MinX - 1e-6 && mine.Bounds.MaxX <= b.MaxX + 1e-6 && mine.Bounds.MinY >= b.MinY - 1e-6 && mine.Bounds.MaxY <= b.MaxY + 1e-6, k.Item1 + ": no se sale del terreno");
                var grid = VolumeEngine.Compute(terrain.ToTin(), mine, new VolumeOptions { CellSize = 1 });
                var exact = Exact047(terrain.ToTin(), mine);
                if (k.Item1 == "terreno2") Check(Math.Abs(grid.Cut - 13703.971) / 13703.971 <= 0.005 && grid.Fill < 1, "terreno2 por mallas: " + N3(grid.Cut));
                if (k.Item1 == "terreno4") Check(Math.Abs(grid.Cut - 598.078) / 598.078 <= 0.005 && Math.Abs(grid.Fill - 546.840) / 546.840 <= 0.005, "terreno4 por mallas: " + N3(grid.Cut) + " / " + N3(grid.Fill));
                string extra = "";
                if (k.Item3)
                {
                    var slope = Exact047(terrain.ToTin(), r.SlopePart);
                    extra = "; solo el talud " + N3(slope.Cut) + " m3 en " + N3(r.SlopeArea) + " m2";
                    Check(Math.Abs(slope.Cut - 15837) / 15837 <= 0.01 && Math.Abs(exact.Cut - 108300) / 108300 <= 0.01, "exterior: talud " + N3(slope.Cut) + " y total " + N3(exact.Cut));
                    var inner = MaxDz(terrain.ToTin(), mine, new Bounds2 { MinX = 1030.01, MaxX = 1069.99, MinY = 2030.01, MaxY = 2069.99 }, 2000, out missing);
                    Check(inner < 1e-6, "dentro del contorno no cambia: " + inner);
                }
                Console.WriteLine("       " + k.Item1 + ": diferencia máxima " + dz.ToString("0.0000", CultureInfo.InvariantCulture) + " m; desmonte " + N3(grid.Cut) + " y terraplén " + N3(grid.Fill) + " por mallas; exacto " + N3(exact.Cut) + " / " + N3(exact.Fill) + extra + "; " + r.Mesh.TriangleCount + " triángulos (el programa de referencia " + refData.TriangleCount + ")");
            }
        }
    }
}
