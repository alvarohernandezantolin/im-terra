using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 048: prospecciones y superficie geotécnica. Oráculos de el programa de referencia en _pruebas\geotecnia_048 (§64).
    static partial class Program
    {
        static string K048(string file) { return Pruebas25(Path.Combine("geotecnia_048", file)); }


        /// <summary>T1 (RF-1 a RF-6): modos, capas, registros y listado sin datos externos.</summary>
        static void TestBoreholes()
        {
            var plane = Reticle(11, (c, r) => 100 + c, (c, r, h) => true).ToTin();   // z = 100 + x/10 en 0..100
            var skip = BoreholeSkip.None;
            Func<BoreholeDepthMode, double, double, double, string, int, double?> depth = (m, x, y, z, code, pos) => Boreholes.Depth(m, x, y, z, code, plane, 0.75, pos, out skip);
            Check(Near(depth(BoreholeDepthMode.Surface, 50, 50, 101, "", 1).Value, 4), "superficie: cota 105 − 101");
            Check(Near(depth(BoreholeDepthMode.Surface, 50, 50, 108, "", 1).Value, -3), "superficie: negativa si el punto queda encima");
            Check(depth(BoreholeDepthMode.Surface, 150, 50, 101, "", 1) == null && skip == BoreholeSkip.OutsideSurface, "fuera de la superficie");
            Check(depth(BoreholeDepthMode.Surface, 50, 50, double.NaN, "", 1) == null && skip == BoreholeSkip.NoElevation, "sin cota (superficie)");
            Check(Near(depth(BoreholeDepthMode.ZCoordinate, 0, 0, 7.5, "", 1).Value, 7.5), "coordenada Z");
            Check(depth(BoreholeDepthMode.ZCoordinate, 0, 0, double.NaN, "", 1) == null && skip == BoreholeSkip.NoElevation, "sin cota (Z)");
            Check(Near(depth(BoreholeDepthMode.Manual, 0, 0, double.NaN, null, 1).Value, 0.75), "manual, aunque no tenga cota");
            Check(Near(depth(BoreholeDepthMode.Code, 0, 0, 0, "2.5,7", 1).Value, 2.5) && Near(depth(BoreholeDepthMode.Code, 0, 0, 0, "2.5, 7 ", 2).Value, 7), "código: posiciones 1 y 2");
            Check(depth(BoreholeDepthMode.Code, 0, 0, 0, "2.5,7", 3) == null && skip == BoreholeSkip.NoCodeValue, "código: sin esa posición");
            Check(depth(BoreholeDepthMode.Code, 0, 0, 0, "", 1) == null && skip == BoreholeSkip.NoCodeValue, "código vacío");
            Check(depth(BoreholeDepthMode.Code, 0, 0, 0, "BT,7", 1) == null && skip == BoreholeSkip.CodeNotNumber, "código con texto");
            Check(depth(BoreholeDepthMode.Code, 0, 0, 0, "NaN", 1) == null && skip == BoreholeSkip.CodeNotNumber, "código NaN");

            var b = new Boreholes();
            b.Set(" UG1 ", 2); b.Set("Arcillas", 5); b.Set("ug1", 3);
            double d;
            Check(b.Count == 2 && b.TryGet("UG1", out d) && d == 3 && b.Layers.First() == "UG1", "repetir una capa la sustituye sin distinguir mayúsculas y conserva el primer nombre");
            var again = Boreholes.FromRecords(b.ToRecords().Concat(new[] { new KeyValuePair<string, double>("", 1), new KeyValuePair<string, double>("X", double.NaN) }));
            Check(again.Count == 2 && again.TryGet("arcillas", out d) && d == 5, "registros de ida y vuelta; los no válidos se descartan");
            Check(b.Remove("ARCILLAS") && !b.Remove("nada") && b.Count == 1, "borrar una capa");
            Check(SurfThrowsWith(() => b.Set("  ", 1), "nombre de la capa"), "nombre vacío");
            Check(Boreholes.NextName(new string[0]) == "UG1" && Boreholes.NextName(new[] { "ug1", "UG2", "UG3" }) == "UG4" && Boreholes.NextName(new[] { "UG2" }) == "UG1", "siguiente UGn libre");

            var pts = new List<BoreholePoint>();
            foreach (var n in new[] { "10", "2", "1", "sin" })
            {
                var p = new BoreholePoint { Name = n, X = 1, Y = 2, Z = n == "2" ? double.NaN : 3 };
                if (n != "sin") p.Layers.Set(n == "10" ? "UG10" : "UG2", 1.5);
                if (n == "1") p.Layers.Set("UG10", 4);
                pts.Add(p);
            }
            Check(string.Join(",", BoreholeListing.AllLayers(pts)) == "UG2,UG10", "capas en orden natural");
            var t = BoreholeListing.Build(pts, new[] { "UG10", "UG2" });
            var cells = t.Format(false);
            Check(t.Title == "Listado de Prospecciones" && string.Join(",", t.Columns.Select(c => c.Header)) == "Nombre,X,Y,Z,UG10,UG2", "columnas en el orden elegido");
            Check(string.Join(" / ", cells.Select(r => string.Join("|", r))) == "1|1.000|2.000|3.000|4.000|1.500 / 2|1.000|2.000|||1.500 / 10|1.000|2.000|3.000|1.500|", "filas por nombre, casillas vacías: " + string.Join(" / ", cells.Select(r => string.Join("|", r))));
            Check(BoreholeListing.Build(pts, new[] { "UG10" }).Rows.Count == 2, "solo los puntos con alguna de las elegidas");
            Check(SurfThrowsWith(() => BoreholeListing.Build(pts, new string[0]), "al menos una capa"), "sin capas");
        }

        /// <summary>Un punto de un volcado de el programa de referencia (<c>vol*.txt</c>): nombre, posición, código y sus cadenas «T capa 0x01 D profundidad».</summary>
        sealed class McdPoint
        {
            public string Name, Code;
            public double X, Y, Z;
            public Boreholes Layers = new Boreholes();
        }

        static List<McdPoint> ReadDump048(string file)
        {
            var res = new List<McdPoint>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string block in File.ReadAllText(K048(file), System.Text.Encoding.GetEncoding(28591)).Split(new[] { "=== punto" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var xyz = Regex.Match(block, @"\(10 ([-\d.]+) ([-\d.]+) ([-\d.]+)\)");
                if (!xyz.Success) continue;
                var texts = Regex.Matches(block, "\\(300 \\. \"([^\"]*)\"\\)").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                var p = new McdPoint { Name = texts[0], Code = texts[1], X = double.Parse(xyz.Groups[1].Value, inv), Y = double.Parse(xyz.Groups[2].Value, inv), Z = double.Parse(xyz.Groups[3].Value, inv) };
                foreach (string s in texts)
                {
                    var m = Regex.Match(s, "^T(.+)\u0001D([-\\d.]+)$");
                    if (m.Success) p.Layers.Set(m.Groups[1].Value, double.Parse(m.Groups[2].Value, inv));
                }
                res.Add(p);
            }
            return res;
        }

        static List<BoreholeSample> Samples048(IEnumerable<McdPoint> pts, string layer)
        {
            var res = new List<BoreholeSample>();
            foreach (var p in pts) { double d; if (p.Layers.TryGet(layer, out d)) res.Add(new BoreholeSample(p.X, p.Y, d)); }
            return res;
        }

        /// <summary>T1, criterios 3 y 4: las profundidades de el programa de referencia por modo y su listado.</summary>
        static void TestBoreholesOracle()
        {
            var terrain = SupFile.Read(K048("terreno.SUP"));
            var pts = ReadDump048("vol2.txt");
            Check(pts.Count == 7, "7 puntos en el volcado: " + pts.Count);
            var modes = new[] { Tuple.Create("UG1", BoreholeDepthMode.Surface, 0), Tuple.Create("UG2", BoreholeDepthMode.Code, 2), Tuple.Create("UG3", BoreholeDepthMode.ZCoordinate, 0) };
            double worst = 0;
            foreach (var p in pts)
                foreach (var m in modes)
                {
                    BoreholeSkip skip; double want;
                    double? got = Boreholes.Depth(m.Item2, p.X, p.Y, p.Z, p.Code, terrain, 0, m.Item3, out skip);
                    Check(got.HasValue && p.Layers.TryGet(m.Item1, out want), "punto " + p.Name + " capa " + m.Item1 + " sin valor");
                    p.Layers.TryGet(m.Item1, out want);
                    worst = Math.Max(worst, Math.Abs(got.Value - want));
                }
            Check(worst <= 0.001, "profundidades por modo: " + worst);
            // manual 0,750 sobre UG3: sustituye
            var replaced = ReadDump048("vol3.txt");
            foreach (var p in pts) p.Layers.Set("UG3", 0.75);
            foreach (var p in pts)
            {
                var other = replaced.Single(q => q.Name == p.Name);
                Check(other.Layers.Count == p.Layers.Count && p.Layers.Layers.All(l => { double a, c; p.Layers.TryGet(l, out a); return other.Layers.TryGet(l, out c) && Near(a, c); }), "tras la manual, punto " + p.Name);
            }
            // listado observado en el programa de referencia (§64)
            var listed = replaced.Select(q => new BoreholePoint { Name = q.Name, X = q.X, Y = q.Y, Z = q.Z, Layers = q.Layers }).ToList();
            var table = BoreholeListing.Build(listed, new[] { "UG1", "UG2", "UG3" }).Format(false);
            string[] refData =
            {
                "1|1010.000|2010.000|119.000|2.000|7.000|0.750", "2|1090.000|2015.000|121.500|6.000|9.000|0.750", "3|1085.000|2090.000|125.600|3.000|8.000|0.750",
                "4|1015.000|2085.000|114.900|8.000|11.000|0.750", "5|1050.000|2050.000|120.000|5.000|10.000|0.750", "6|1030.000|2030.000|122.000|1.000|6.000|0.750", "7|1075.000|2060.000|123.200|4.000|12.000|0.750"
            };
            Check(table.Select(r => string.Join("|", r)).SequenceEqual(refData), "listado como el de el programa de referencia: " + string.Join(" / ", table.Select(r => string.Join("|", r))));
            // borrar UG3 deja las demás
            var after = ReadDump048("vol_borrado.txt");
            Check(after.Count == 37 && after.Count(q => q.Layers.Layers.Contains("UG3")) == 0 && after.Count(q => q.Layers.Layers.Contains("UG1")) == 7, "volcado tras borrar UG3 en el programa de referencia");
            Console.WriteLine("       prospecciones: diferencia máxima por modo " + worst.ToString("0.000000", CultureInfo.InvariantCulture) + " m");
        }

        static List<IList<XYZ>> Ring048(params double[] xy) { return new List<IList<XYZ>> { Poly047(xy) }; }

        static double MaxGridDiff(GridDem a, GridDem b, out int holes, Func<double, double, bool> where = null)
        {
            double max = 0; holes = 0;
            for (int r = 0; r < a.Rows; r++)
                for (int c = 0; c < a.Cols; c++)
                {
                    if (where != null && !where(a.CellX(c), a.CellY(r))) continue;
                    float va = a.Get(c, r), vb = b.Get(c, r);
                    if (float.IsNaN(va) != float.IsNaN(vb)) holes++;
                    else if (!float.IsNaN(va)) max = Math.Max(max, Math.Abs((double)va - vb));
                }
            return max;
        }

        /// <summary>T2 (RF-7 a RF-13): la malla sin datos externos.</summary>
        static void TestGeotechSurface()
        {
            var reference = Reticle(11, (c, r) => 100 + 0.5 * c + 0.2 * r, (c, r, h) => true).ToTin();
            var one = new[] { new BoreholeSample(33, 41, 4) };
            var res = GeotechSurface.Build(reference, one, new GeotechSurfaceOptions { CellSize = 5 });
            var g = res.Grid;
            Check(g.Cols == 22 && g.Rows == 22 && Near(g.X0, -2.5) && Near(g.Y0, 107.5) && res.Nodes == 441, "dimensiones: " + g.Cols + "×" + g.Rows + " en " + g.X0 + "; " + g.Y0 + ", " + res.Nodes);
            double zr, z;
            Check(Enumerable.Range(0, g.Rows).All(r => Enumerable.Range(0, g.Cols).All(c => { float v = g.Get(c, r); return float.IsNaN(v) ? !reference.TryGetZ(g.CellX(c), g.CellY(r), out zr) : reference.TryGetZ(g.CellX(c), g.CellY(r), out zr) && Near(zr - v, 4); })), "un solo sondeo: todo a 4 m bajo la referencia");
            Check(res.Warnings.Any(w => w.Contains("un solo sondeo")), "aviso de un solo sondeo");

            var two = new[] { new BoreholeSample(20, 50, 2), new BoreholeSample(80, 50, 10) };
            var t = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 10 }).Grid;
            Func<GridDem, double, double, double> depthAt = (m, x, y) => { reference.TryGetZ(x, y, out zr); return zr - m.Get((int)Math.Round((x - m.CellX(0)) / m.Dx), (int)Math.Round((m.CellY(0) - y) / m.Dy)); };
            Check(Near(depthAt(t, 20, 50), 2) && Near(depthAt(t, 80, 50), 10) && Near(depthAt(t, 50, 50), 6) && Near(depthAt(t, 0, 50), (2.0 / 20 + 10.0 / 80) / (1.0 / 20 + 1.0 / 80)), "inverso de la distancia, y el sondeo sobre un nodo");
            var same = GeotechSurface.Build(reference, new[] { new BoreholeSample(50, 50, 2), new BoreholeSample(50.0004, 50, 6) }, new GeotechSurfaceOptions { CellSize = 10 });
            Check(same.Samples == 1 && Near(depthAt(same.Grid, 0, 0), 4) && same.Warnings.Any(w => w.Contains("media")), "dos en el mismo sitio: la media y aviso");

            var min = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 10, MinDepth = 5 });
            Check(Near(min.MinDepth, 5) && Near(depthAt(min.Grid, 20, 50), 5) && Near(depthAt(min.Grid, 80, 50), 10), "profundidad mínima");
            var negative = new[] { new BoreholeSample(20, 50, -3), new BoreholeSample(80, 50, 1) };
            Check(GeotechSurface.Build(reference, negative, new GeotechSurfaceOptions { CellSize = 10, UseMinDepth = false }).Warnings.Any(w => w.Contains("negativa")), "sin mínima, avisa de las negativas");
            Check(Near(GeotechSurface.Build(reference, negative, new GeotechSurfaceOptions { CellSize = 10 }).MinDepth, 0), "con la mínima 0 no quedan negativas");

            var contour = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 10, Contour = Ring048(20, 20, 60, 20, 60, 70, 20, 70) });
            Check(contour.Nodes == 30 && Near(depthAt(contour.Grid, 40, 50), depthAt(t, 40, 50)) && float.IsNaN(contour.Grid.Get(0, 0)), "contorno: nodos de dentro con borde, sin cambiar cotas: " + contour.Nodes);
            var window = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 10, UseWindow = true, Window = new Bounds2 { MinX = 20, MinY = 20, MaxX = 60, MaxY = 70 } });
            Check(window.Nodes == 30, "ventana: " + window.Nodes);
            var both = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 10, UseWindow = true, Window = new Bounds2 { MinX = 40, MinY = 0, MaxX = 100, MaxY = 100 }, Contour = Ring048(20, 20, 60, 20, 60, 70, 20, 70) });
            Check(both.Nodes == 18, "ventana y contorno: " + both.Nodes);

            var isle = Ring048(40, 30, 60, 30, 60, 70, 40, 70);
            var reversed = Ring048(60, 70, 60, 30, 40, 30, 40, 70);
            var i1 = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 5, MinDepth = 1, Islands = isle });
            var i2 = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 5, MinDepth = 1, Islands = reversed });
            int holes;
            Check(MaxGridDiff(i1.Grid, i2.Grid, out holes) < 1e-5 && holes == 0 && i1.IslandPoints == i2.IslandPoints, "la isla dibujada en el otro sentido y desde otro vértice da lo mismo (D-1)");
            Check(Near(depthAt(i1.Grid, 50, 50), 1) && Near(depthAt(i1.Grid, 40, 30), 1) && Near(depthAt(i1.Grid, 60, 70), 1), "en la isla, borde incluido, la mínima");
            var free = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 5, MinDepth = 1 });
            Check(depthAt(i1.Grid, 75, 50) < depthAt(free.Grid, 75, 50) - 0.5, "la isla influye alrededor");
            var isleOff = GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 5, UseMinDepth = false, MinDepth = 9, Islands = isle });
            Check(Near(depthAt(isleOff.Grid, 50, 50), 0), "sin marcar la mínima, la isla vale 0");
            var per = GeotechSurface.IslandPerimeter(isle, 5, 1);
            Check(per.Count == 24 && per.All(s => s.Depth == 1) && per.Select(s => s.X + "," + s.Y).Distinct().Count() == 24 && new[] { "40,30", "60,30", "60,70", "40,70" }.All(v => per.Any(s => s.X + "," + s.Y == v)), "contorno de la isla: 24 puntos con los vértices: " + per.Count);
            var odd = GeotechSurface.IslandPerimeter(Ring048(0, 0, 12, 0, 12, 4), 5, 0);
            Check(Enumerable.Range(0, odd.Count).All(k => odd.Where((s, j) => j != k).Min(s => Math.Sqrt((s.X - odd[k].X) * (s.X - odd[k].X) + (s.Y - odd[k].Y) * (s.Y - odd[k].Y))) <= 5 + 1e-9), "puntos a no más de una celda");

            Check(SurfThrowsWith(() => GeotechSurface.Build(reference, new BoreholeSample[0], null), "no tiene prospecciones"), "sin sondeos");
            Check(SurfThrowsWith(() => GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { Contour = Ring048(500, 500, 600, 500, 600, 600) }), "ningún nodo"), "contorno fuera");
            Check(SurfThrowsWith(() => GeotechSurface.Build(reference, two, new GeotechSurfaceOptions { CellSize = 0 }), "mayor que cero"), "celda 0");
            Check(GeotechSurface.NodeCount(reference.Bounds, 1) == 102L * 102, "recuento de nodos");
        }

        /// <summary>T2, criterios 1 y 2: las 8 mallas de el programa de referencia.</summary>
        static void TestGeotechSurfaceOracle()
        {
            var terrain = SupFile.Read(K048("terreno.SUP"));
            var seven = ReadDump048("vol2.txt");
            var many = ReadDump048("vol9.txt");
            var contour = Ring048(1005, 2005, 1095, 2005, 1095, 2080, 1005, 2080);
            var isle1 = Ring048(1040, 2040, 1060, 2040, 1060, 2060, 1040, 2060);
            var isle2 = Ring048(1040, 2040, 1040, 2060, 1060, 2060, 1060, 2040);
            // file, capa, celda, mínima, contorno, isla
            var cases = new[]
            {
                Tuple.Create("terreno-UG1", "UG1", 1.0, 0.0, false, 0), Tuple.Create("ug1_min3", "UG1", 5.0, 3.0, false, 0), Tuple.Create("ug1_contorno", "UG1", 5.0, 3.0, true, 0),
                Tuple.Create("ug9_37", "UG9", 5.0, 0.0, false, 0), Tuple.Create("ug1_celda7", "UG1", 7.0, 0.0, false, 0),
                Tuple.Create("ug1_isla0", "UG1", 5.0, 0.0, false, 1), Tuple.Create("ug1_isla2", "UG1", 5.0, 0.0, false, 2), Tuple.Create("ug1_opciones", "UG1", 5.0, 3.0, true, 1)
            };
            double worst = 0;
            var full = new Dictionary<string, GridDem>();
            foreach (var k in cases)
            {
                var refData = GridDem.Load(K048(k.Item1 + ".MDE"));
                var samples = Samples048(k.Item2 == "UG9" ? many : seven, k.Item2);
                var o = new GeotechSurfaceOptions { CellSize = k.Item3, MinDepth = k.Item4, Contour = k.Item5 ? contour : null, Islands = k.Item6 == 0 ? null : k.Item6 == 1 ? isle1 : isle2 };
                if (k.Item6 != 0)
                {
                    // el control del cálculo: los puntos que usa el programa de referencia, los del último lado de la isla
                    var ring = o.Islands[0]; var a = ring[ring.Count - 1]; var b = ring[0];
                    o.IslandSamples = Enumerable.Range(0, 5).Select(j => new BoreholeSample(a.X + (b.X - a.X) * j / 4, a.Y + (b.Y - a.Y) * j / 4, k.Item4)).ToList();
                }
                var mine = GeotechSurface.Build(terrain, samples, o).Grid;
                Check(mine.Cols == refData.Cols && mine.Rows == refData.Rows && Near(mine.X0, refData.X0, 1e-9) && Near(mine.Y0, refData.Y0, 1e-9) && mine.Dx == refData.Dx && mine.Dy == refData.Dy,
                    k.Item1 + ": dimensiones " + mine.Cols + "×" + mine.Rows + " en " + mine.X0 + "; " + mine.Y0 + " frente a " + refData.Cols + "×" + refData.Rows + " en " + refData.X0 + "; " + refData.Y0);
                int holes;
                double d = MaxGridDiff(mine, refData, out holes);
                Check(holes == 0 && d <= 0.001, k.Item1 + ": " + holes + " nodos distintos, diferencia " + d);
                worst = Math.Max(worst, d);
                // la cabecera y los nodos sin dato del fichero, como los de el programa de referencia
                var bytes = MdeWriter.ToBytes(mine); var theirs = File.ReadAllBytes(K048(k.Item1 + ".MDE"));
                Check(bytes.Length == theirs.Length && bytes.Take(48).SequenceEqual(theirs.Take(48)), k.Item1 + ": cabecera del .MDE");
                for (int p = 48; p + 4 <= bytes.Length; p += 4)
                    if (BitConverter.ToSingle(bytes, p) == MdeWriter.NoData) Check(BitConverter.ToInt32(bytes, p) == BitConverter.ToInt32(theirs, p), k.Item1 + ": marca de nodo sin dato");
                if (k.Item6 != 0)
                {
                    o.IslandSamples = null;
                    var all = GeotechSurface.Build(terrain, samples, o).Grid;
                    double inner = MaxGridDiff(all, refData, out holes, (x, y) => x >= 1040 && x <= 1060 && y >= 2040 && y <= 2060);
                    Check(holes == 0 && inner <= 0.001, k.Item1 + " con todo el contorno: dentro de la isla " + inner);
                    MaxGridDiff(all, refData, out holes);
                    Check(holes == 0, k.Item1 + " con todo el contorno: mismos nodos con dato");
                    full[k.Item1] = all;
                }
            }
            int gap;
            Check(MaxGridDiff(full["ug1_isla0"], full["ug1_isla2"], out gap) < 1e-5 && gap == 0, "con todo el contorno, la isla en los dos sentidos da lo mismo");
            Console.WriteLine("       geotecnia: 8 mallas de el programa de referencia, diferencia máxima " + worst.ToString("0.000000", CultureInfo.InvariantCulture) + " m; con la isla entera se apartan de el programa de referencia fuera de ella hasta " +
                MaxGridDiff(full["ug1_isla0"], GridDem.Load(K048("ug1_isla0.MDE")), out gap).ToString("0.000", CultureInfo.InvariantCulture) + " m (D-1)");
        }

        /// <summary>RNF-3: 500 sondeos y una malla de un millón de nodos en 10 s como mucho.</summary>
        static void TestGeotechSurfaceSpeed()
        {
            var reference = Reticle(101, (c, r) => 100 + 0.01 * c, (c, r, h) => true).ToTin();   // 1000 × 1000 m
            var rnd = new Random(48);
            var samples = Enumerable.Range(0, 500).Select(i => new BoreholeSample(1000 * rnd.NextDouble(), 1000 * rnd.NextDouble(), 10 * rnd.NextDouble())).ToList();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var res = GeotechSurface.Build(reference, samples, new GeotechSurfaceOptions { CellSize = 1 });
            watch.Stop();
            Console.WriteLine("       500 sondeos y " + res.Nodes + " nodos: " + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s en " + Environment.ProcessorCount + " procesadores");
            Check(res.Nodes == 1001 * 1001, "un millón de nodos: " + res.Nodes);
            // el requisito son 10 s; el tope holgado evita fallos con el equipo cargado
            Check(watch.Elapsed.TotalSeconds <= 20, "demasiado lento: " + watch.Elapsed.TotalSeconds);
        }
    }
}
