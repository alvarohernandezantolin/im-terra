using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static bool Near(double a, double b, double tol = 1e-3) => Math.Abs(a - b) <= tol;

        static GridView Case(double deg) =>
            new GridView(200, 150, 360, 240, 535000, 4105000, 2400, deg * Math.PI / 180);

        /// <summary>Vectores de prueba de la memoria de RETICULA (§8), generados con el port Python del LISP.</summary>
        static void TestCoordinateGrid()
        {
            // θ = 0°
            var r = CoordinateGrid.Generate(Case(0), 500, GridEdges.Ambos);
            var top = r.Texts.Where(t => t.Jh == 1 && t.Jv == 0).ToList();
            var left = r.Texts.Where(t => t.Jh == 2 && t.Jv == 2 && !t.Text.Contains("ETRS")).ToList();
            Check(r.CountTop == 7 && r.CountLeft == 5 && r.Crosses == 35, "0°: 7/5/35 -> " + r.CountTop + "/" + r.CountLeft + "/" + r.Crosses);
            string[] xs = { "533.500", "534.000", "534.500", "535.000", "535.500", "536.000", "536.500" };
            for (int i = 0; i < 7; i++) Check(top[i].Text == xs[i] && Near(top[i].X, 50 + 50 * i), "0° sup " + i + ": " + top[i].Text + " @ " + top[i].X);
            string[] ys = { "4.104.000", "4.104.500", "4.105.000", "4.105.500", "4.106.000" };
            for (int i = 0; i < 5; i++) Check(left[i].Text == ys[i] && Near(left[i].Y, 50 + 50 * i), "0° izq " + i + ": " + left[i].Text + " @ " + left[i].Y);
            Check(r.TopRightLabel == "X ETRS89" && r.BottomLeftLabel == "Y ETRS89", "0° etiquetas de eje");
            var m0 = r.Lines[0];
            Check(Near(m0.X1, 50) && Near(m0.Y1, 271) && Near(m0.X2, 50) && Near(m0.Y2, 267), "0° primera marca superior");
            Check(r.Lines.Any(l => Near((l.X1 + l.X2) / 2, 200) && Near((l.Y1 + l.Y2) / 2, 150) && Near(Math.Abs(l.X2 - l.X1), 4)), "0° cruz central en (200,150)");

            // θ = 90°: arriba Y decreciente, a la izquierda X creciente
            r = CoordinateGrid.Generate(Case(90), 500, GridEdges.Ambos);
            top = r.Texts.Where(t => t.Jh == 1 && t.Jv == 0).ToList();
            left = r.Texts.Where(t => t.Jh == 2 && t.Jv == 2 && !t.Text.Contains("ETRS")).ToList();
            Check(r.CountTop == 7 && r.CountLeft == 5 && r.Crosses == 35, "90°: 7/5/35 -> " + r.CountTop + "/" + r.CountLeft + "/" + r.Crosses);
            string[] y90 = { "4.103.500", "4.104.000", "4.104.500", "4.105.000", "4.105.500", "4.106.000", "4.106.500" };
            for (int i = 0; i < 7; i++) Check(top[i].Text == y90[i] && Near(top[i].X, 350 - 50 * i), "90° sup " + i + ": " + top[i].Text + " @ " + top[i].X);
            string[] x90 = { "534.000", "534.500", "535.000", "535.500", "536.000" };
            for (int i = 0; i < 5; i++) Check(left[i].Text == x90[i] && Near(left[i].Y, 50 + 50 * i), "90° izq " + i);
            Check(r.TopRightLabel == "Y ETRS89" && r.BottomLeftLabel == "X ETRS89", "90° etiquetas de eje");
            Check(Near(r.Lines[0].X1, 350) && Near(r.Lines[0].Y1, 271) && Near(r.Lines[0].Y2, 267), "90° primera marca superior");

            // θ = 25°
            var v = Case(25);
            Check(Near(v.MxMin, 532861.504) && Near(v.MxMax, 537138.496) && Near(v.MyMin, 4103151.718) && Near(v.MyMax, 4106848.282), "25° caja en modelo");
            r = CoordinateGrid.Generate(v, 500, GridEdges.Ambos);
            top = r.Texts.Where(t => t.Jh == 1 && t.Jv == 0).ToList();
            left = r.Texts.Where(t => t.Jh == 2 && t.Jv == 2 && !t.Text.Contains("ETRS")).ToList();
            Check(r.CountTop == 7 && r.CountLeft == 4 && r.Crosses == 33, "25°: 7/4/33 -> " + r.CountTop + "/" + r.CountLeft + "/" + r.Crosses);
            double[] px = { 33.705, 88.874, 144.043, 199.212, 254.381, 309.550, 364.719 };
            for (int i = 0; i < 7; i++) Check(top[i].Text == CoordinateGrid.Format(534000 + 500 * i) && Near(top[i].X, px[i]), "25° sup " + i + ": " + top[i].Text + " @ " + top[i].X);
            double[] py = { 66.065, 121.234, 176.402, 231.571 };
            for (int i = 0; i < 4; i++) Check(left[i].Text == CoordinateGrid.Format(4105000 + 500 * i) && Near(left[i].Y, py[i]), "25° izq " + i + ": " + left[i].Text + " @ " + left[i].Y);
            Check(r.Lines.Any(l => Near(l.X1, 143.6205, 1e-4) && Near(l.Y1, 270.9063, 1e-4) && Near(l.X2, 145.3109, 1e-4) && Near(l.Y2, 267.2811, 1e-4)), "25° marca superior de X=535000 inclinada");
            Check(r.Lines.Any(l => Near(l.X1, 19.0937, 1e-4) && Near(l.Y1, 65.6420, 1e-4) && Near(l.X2, 22.7189, 1e-4) && Near(l.Y2, 67.3325, 1e-4)), "25° marca izquierda de Y=4105000");
            Check(r.Lines.Any(l => Near(l.X1, 222.3719, 1e-4) && Near(l.Y1, 215.6011, 1e-4) && Near(l.X2, 225.9971, 1e-4) && Near(l.Y2, 217.2915, 1e-4)), "25° brazo X de la cruz (535500, 4105500)");
            Check(r.Lines.Any(l => Near(l.X1, 225.0297, 1e-4) && Near(l.Y1, 214.6337, 1e-4) && Near(l.X2, 223.3392, 1e-4) && Near(l.Y2, 218.2589, 1e-4)), "25° brazo Y de la cruz (535500, 4105500)");
            v.ModelToPaper(536000, 4106000, out double cx, out double cy);
            Check(Near(cx, 248.37, 0.01) && Near(cy, 282.89, 0.01), "25° cruz fuera del marco");

            // Giro y centro desde tres esquinas
            GridView.FromCorners(new XYZ(532861.504, 4104673.144, 0), new XYZ(536124.212, 4103151.718, 0), new XYZ(533875.788, 4106848.282, 0),
                out double th, out double mx, out double my);
            Check(Near(th * 180 / Math.PI, 25, 1e-3) && Near(mx, 535000, 0.01) && Near(my, 4105000, 0.01), "giro y centro desde esquinas: " + th * 180 / Math.PI);

            // Discontinuidad en 45°
            Check(Case(44).XVert && Case(45).XVert && !Case(46).XVert, "cambio de eje en 45°");
            Check(CoordinateGrid.Generate(Case(46), 500, GridEdges.Ambos).TopRightLabel == "Y ETRS89", "46° etiqueta Y arriba");

            // Robustez: todas las marcas sobre su borde y cruces dentro, a cualquier giro
            foreach (double deg in new[] { 0.0, 10, 25, 44, 46, 65, 90, 115, 135, 180, 200, 270, -25, -90, -135 })
            {
                var vv = Case(deg);
                var rr = CoordinateGrid.Generate(vv, 500, GridEdges.Ambos);
                foreach (var l in rr.Lines.Skip(rr.Lines.Count - 2 * rr.Crosses))
                {
                        Check(Math.Min(l.X1, l.X2) > vv.X1 && Math.Max(l.X1, l.X2) < vv.X2 && Math.Min(l.Y1, l.Y2) > vv.Y1 && Math.Max(l.Y1, l.Y2) < vv.Y2, deg + "°: cruz fuera");
                }
                Check(rr.CountTop > 0 && rr.CountLeft > 0, deg + "°: sin marcas");
                // Cada marca superior corresponde a una línea de cuadrícula que corta el borde
                int n = 0;
                double a0 = CoordinateGrid.CeilMultiple(vv.XVert ? vv.MxMin : vv.MyMin, 500);
                for (double a = a0; a <= (vv.XVert ? vv.MxMax : vv.MyMax) + 1e-6; a += 500)
                {
                    // corte genérico de la recta de cuadrícula con el borde superior
                    double xa = vv.XVert ? a : 0, ya = vv.XVert ? 0 : a;
                    double x0, y0, x1, y1;
                    if (vv.XVert) { vv.ModelToPaper(a, vv.MsCy - 1e5, out x0, out y0); vv.ModelToPaper(a, vv.MsCy + 1e5, out x1, out y1); }
                    else { vv.ModelToPaper(vv.MsCx - 1e5, a, out x0, out y0); vv.ModelToPaper(vv.MsCx + 1e5, a, out x1, out y1); }
                    double t = (vv.Y2 - y0) / (y1 - y0), xx = x0 + t * (x1 - x0);
                    if (xx >= vv.X1 - 1e-9 && xx <= vv.X2 + 1e-9) { n++; Check(Near(xx, vv.XOnHorizontal(a, vv.Y2), 1e-6), deg + "°: fórmula del borde"); }
                }
                Check(n == rr.CountTop, deg + "°: marcas superiores " + rr.CountTop + " frente a " + n);
            }

            // Formato y opción de bordes
            Check(CoordinateGrid.Format(1000000) == "1.000.000" && CoordinateGrid.Format(-1000000) == "-1.000.000" && CoordinateGrid.Format(0) == "0", "formato de miles");
            Check(CoordinateGrid.Format(2.5) == "2,5", "formato decimal " + CoordinateGrid.Format(2.5));
            var h = CoordinateGrid.Generate(Case(0), 500, GridEdges.Horizontal);
            Check(h.CountLeft == 0 && h.CountTop == 7 && h.Crosses == 35 && h.Texts.Count(t => t.Text.Contains("ETRS")) == 2, "bordes horizontales");
        }

        static void TestScaleBar()
        {
            string Row(long e) { var v = ScaleBar.Values(e); return v["ESC_NUM"] + "|" + string.Join("/", new[] { "M1", "M2", "M3", "M4", "M5", "M6" }.Select(t => v[t])); }
            Check(Row(500) == "1:500|0/2,5/5/7,5/10/12,5m", Row(500));
            Check(Row(2000) == "1:2.000|0/10/20/30/40/50m", Row(2000));
            Check(Row(5000) == "1:5.000|0/25/50/75/100/125m", Row(5000));
            Check(Row(10000) == "1:10.000|0/50/100/150/200/250m", Row(10000));
            Check(Row(25000) == "1:25.000|0/125/250/375/500/625m", Row(25000));
            Check(Row(50000) == "1:50.000|0/250/500/750/1000/1250m", Row(50000));
            Check(Row(2500) == "1:2.500|0/12,5/25/37,5/50/62,5m", Row(2500));
            Check(Row(1000000).StartsWith("1:1.000.000|") && Row(1000000).EndsWith("/25000m"), Row(1000000));
            Check(ScaleBar.Values(333)["M2"] == "1,67", ScaleBar.Values(333)["M2"]);
            Check(ScaleBar.Parse("50000") == 50000 && ScaleBar.Parse("50.000") == 50000 && ScaleBar.Parse("50 000") == 50000
                && ScaleBar.Parse("1:50.000") == 50000 && ScaleBar.Parse("1/2000") == 2000 && ScaleBar.Parse("2500,4") == 2500
                && ScaleBar.Parse("abc") == 0 && ScaleBar.Parse("-5") == 0 && ScaleBar.Parse("2:500") == 0, "lectura de la escala tecleada");
            Check(GridView.ScaleDenominator(2400, 240, 1000) == 10000 && GridView.ScaleDenominator(98.73, 10, 1000) == 9873, "escala de una ventana");
        }

        static void TestProfileDirectionAndMarks()
        {
            var al = new Alignment(new[] { new XYZ(100, 0, 0), new XYZ(50, 0, 0), new XYZ(0, 0, 0) }) { KeyStations = new System.Collections.Generic.List<double> { 50 } };
            Check(al.RunsBackwards(), "eje hacia el oeste");
            var rv = al.Reversed();
            Check(rv.V[0].X == 0 && Near(rv.Length, 100) && !rv.RunsBackwards() && Near(rv.KeyStations[0], 50), "invertido");
            var ns = new Alignment(new[] { new XYZ(0, 100, 0), new XYZ(5, 0, 0) });
            Check(ns.RunsBackwards(), "eje norte-sur: se invierte para ir de sur a norte");
            // Cruces con otra línea (en un vértice y en mitad de tramo)
            var m = rv.Crossings(new[] { new XYZ(30, -10, 0), new XYZ(30, 10, 0), new XYZ(50, 10, 0), new XYZ(50, -10, 0) }, "LIMITE");
            Check(m.Count == 2 && Near(m[0].Dist, 30) && Near(m[1].Dist, 50) && m[0].Label == "LIMITE", "cruces: " + string.Join(",", m.Select(k => k.Dist)));
            var m2 = al.Crossings(new[] { new XYZ(30, -10, 0), new XYZ(30, 10, 0) }, "P-2");
            Check(m2.Count == 1 && Near(m2[0].Dist, 70) && Near(m2[0].X, 30), "cruce con el eje sin invertir a 70 m");
            Check(al.Crossings(new[] { new XYZ(0, 5, 0), new XYZ(100, 5, 0) }, "x").Count == 0, "paralela: sin cruces");
            // Transversal invertida: izquierda y derecha se cambian
            var s1 = al.Section(50, 10, 20, new ISurface[0], 1, false);
            var s2 = rv.Section(50, 10, 20, new ISurface[0], 1, false);
            Check(Near(s1.LeftY, -10) && Near(s2.LeftY, 10), "transversal: lado izquierdo según el sentido");
        }

        static void TestWorldChecks()
        {
            string dir = Path.Combine(_out, "mundo");
            Directory.CreateDirectory(dir);
            var c = WorldFile.CandidatePaths(Path.Combine(dir, "orto.jpg")).Select(p => Path.GetFileName(p).ToLowerInvariant()).ToList();
            foreach (var n in new[] { "orto.jgw", "orto.jpgw", "orto.jpw", "orto.wld", "orto.jpg.wld", "orto.jpgw", "orto.w" })
                Check(c.Contains(n), "candidato " + n);
            Check(WorldFile.CandidatePaths("a.tif").Any(p => p.EndsWith(".tfwx")) && WorldFile.CandidatePaths("a.jp2").Any(p => p.EndsWith(".j2w"))
                && WorldFile.CandidatePaths("a.sid").Any(p => p.EndsWith(".sdw")) && WorldFile.CandidatePaths("a.ecw").Any(p => p.EndsWith(".eww")), "extensiones de GeoRefImg");
            var good = new WorldFile { A = 0.25, D = 0, B = 0, E = -0.25, C = 500000.125, F = 4100000.125 };
            Check(good.Check(0.03).Count == 0, "fichero correcto sin avisos");
            var bad = new WorldFile { A = 0.25, D = 0, B = 0, E = 0.25, C = 500000, F = 4100000 };
            Check(bad.Check(0.03).Count > 0, "Y hacia abajo: sospechoso");
            var skew = new WorldFile { A = 0.25, D = 0, B = 0, E = -0.5, C = 500000, F = 4100000 };
            Check(skew.Check(0.03).Count > 0 && skew.Check(10).Count == 0, "píxel no cuadrado según tolerancia");
            Check(new WorldFile { A = 0, E = 0 }.Check(0.03).Any(s => s.StartsWith("!")), "degenerado = error");
        }
    }
}
