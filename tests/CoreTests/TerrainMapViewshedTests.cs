using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del mapa de visibilidad (spec 023, RF-8).</summary>
    static partial class Program
    {
        /// <summary>Malla de píxeles de 1 m con el origen arriba a la izquierda en (0, filas).</summary>
        static GridDem PixelGrid(int cols, int rows, Func<int, int, float> z, double px = 1)
        {
            var d = new float[cols * rows];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++) d[r * cols + c] = z(c, r);
            return new GridDem(cols, rows, 0, rows * px, px, px, d);
        }

        static double CX(GridDem g, int c) { return g.CellX(c); }
        static double CY(GridDem g, int r) { return g.CellY(r); }

        /// <summary>T4.2 (RF-8): visibilidad con casos construidos a mano.</summary>
        static void TestViewshed()
        {
            // terreno llano con un muro de 10 m en la columna 10 (menos una fila de huecos)
            var g = PixelGrid(21, 11, (c, r) => c == 10 ? 10f : 0f);
            var o = new ViewshedOptions();
            o.Observers.Add(new ViewshedObserver(CX(g, 5), CY(g, 5), 2));
            var v = Viewshed.Compute(g, o);
            Check(v.Visible[5 * 21 + 5], "el observador se ve a sí mismo");
            Check(v.Visible[5 * 21 + 9] && v.Visible[5 * 21 + 10], "hasta el muro y el propio muro se ven");
            Check(!v.Visible[5 * 21 + 15] && !v.Visible[5 * 21 + 20], "detrás del muro, oculto");
            Check(v.VisibleCount + v.HiddenCount + v.NoDataCount == 21 * 11, "contadores suman las celdas");
            Check(Math.Abs(v.VisibleArea + v.HiddenArea - 231) < 1e-9, "área = celdas × 1 m²");

            // la altura del observador cambia lo que se ve: con 30 m de ojo la sombra del muro (de 10 m) empieza más allá del borde
            var o2 = new ViewshedOptions(); o2.Observers.Add(new ViewshedObserver(CX(g, 5), CY(g, 5), 30));
            var v2 = Viewshed.Compute(g, o2);
            Check(v2.Visible[5 * 21 + 20], "con el ojo a 30 m se ve detrás del muro de 10 m");
            // distancia máxima
            var o3 = new ViewshedOptions { MaxDistance = 4.5 }; o3.Observers.Add(new ViewshedObserver(CX(g, 2), CY(g, 5), 2));
            var v3 = Viewshed.Compute(g, o3);
            Check(v3.Visible[5 * 21 + 6] && !v3.Visible[5 * 21 + 8], "hasta 4,5 m desde el observador (centros de píxel): 4 m sí, 6 m no");
            // varios observadores: la unión (uno a cada lado del muro)
            var o4 = new ViewshedOptions(); o4.Observers.Add(new ViewshedObserver(CX(g, 5), CY(g, 5), 2)); o4.Observers.Add(new ViewshedObserver(CX(g, 15), CY(g, 5), 2));
            var v4 = Viewshed.Compute(g, o4);
            Check(v4.Visible[5 * 21 + 20] && v4.VisibleCount > v.VisibleCount, "la unión de observadores ve más que uno");
            // huecos: el sin dato es oculto y no se cuenta
            var gh = PixelGrid(5, 3, (c, r) => c == 3 && r == 1 ? float.NaN : 0f);
            var oh = new ViewshedOptions(); oh.Observers.Add(new ViewshedObserver(CX(gh, 0), CY(gh, 1), 2));
            var vh = Viewshed.Compute(gh, oh);
            Check(!vh.Visible[1 * 5 + 3] && vh.NoDataCount == 1, "un hueco queda oculto y se cuenta aparte");
            // errores claros
            bool a = false, b = false;
            try { var oe = new ViewshedOptions(); oe.Observers.Add(new ViewshedObserver(-50, 3, 2)); Viewshed.Compute(g, oe); } catch (ArgumentException e) { a = e.Message.Contains("fuera"); }
            try { var oe = new ViewshedOptions(); oe.Observers.Add(new ViewshedObserver(CX(gh, 3), CY(gh, 1), 2)); Viewshed.Compute(gh, oe); } catch (ArgumentException e) { b = e.Message.Contains("hueco"); }
            Check(a && b, "observador fuera o sobre un hueco: mensaje claro");
            bool none = false; try { Viewshed.Compute(g, new ViewshedOptions()); } catch (ArgumentException) { none = true; }
            Check(none, "sin observadores es un error");
            // pendiente uniforme (rampa que sube): se ve toda
            var ramp = PixelGrid(30, 3, (c, r) => c * 1.0f);
            var orr = new ViewshedOptions(); orr.Observers.Add(new ViewshedObserver(CX(ramp, 0), CY(ramp, 1), 2));
            Check(Viewshed.Compute(ramp, orr).HiddenCount == 0, "una rampa que sube a la vista del observador se ve entera");
            // cuenco: desde el centro se ve todo; cono: la cara de detrás de la cima queda oculta
            var bowl = PixelGrid(21, 21, (c, r) => (float)(Math.Pow(c - 10, 2) + Math.Pow(r - 10, 2)) / 4f);
            var ob = new ViewshedOptions(); ob.Observers.Add(new ViewshedObserver(CX(bowl, 10), CY(bowl, 10), 1));
            Check(Viewshed.Compute(bowl, ob).VisibleCount == 21 * 21, "desde el centro de un cuenco se ve todo");
            var cone = PixelGrid(21, 21, (c, r) => (float)Math.Max(0, 10 - Math.Sqrt(Math.Pow(c - 10, 2) + Math.Pow(r - 10, 2))));
            var oc = new ViewshedOptions(); oc.Observers.Add(new ViewshedObserver(CX(cone, 0), CY(cone, 10), 1));
            var vc = Viewshed.Compute(cone, oc);
            Check(vc.Visible[10 * 21 + 5] && !vc.Visible[10 * 21 + 18], "cono: la ladera de cara se ve y la de detrás de la cima no");
        }

        static List<double[]> ReadObservers(string path)
        {
            var l = new List<double[]>();
            foreach (string s in File.ReadAllLines(path))
            {
                var p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4) l.Add(new[] { double.Parse(p[1], CultureInfo.InvariantCulture), double.Parse(p[2], CultureInfo.InvariantCulture) });
            }
            return l;
        }

        /// <summary>Verde = visible en los mapas de el programa de referencia (el .tif de Ejemplo04 está en JPEG).</summary>
        static bool[] ReadViewshedImage(string path, int cols, int rows)
        {
            using (var bmp = new Bitmap(path))
            {
                Check(bmp.Width == cols && bmp.Height == rows, "la imagen tiene el tamaño del ráster");
                var v = new bool[cols * rows];
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++) { var px = bmp.GetPixel(c, r); v[r * cols + c] = px.G > px.R; }
                return v;
            }
        }

        /// <summary>T4.1 / T4.2 (RF-8): frente a los mapas de visibilidad de el programa de referencia.</summary>
        static void TestViewshedOracle()
        {
            // prueba_puntos: el ráster de cotas de 1 m que crea el programa de referencia, dos observadores de la capa OBS, altura 2, distancia 500
            var dem = GeoTiff.ReadDem(M023("prueba_puntos_1m.tif"));
            var o = new ViewshedOptions { MaxDistance = 500 };
            o.Observers.Add(new ViewshedObserver(297.162, 295.292, 2));
            o.Observers.Add(new ViewshedObserver(287.889, 323.33, 2));
            var v = Viewshed.Compute(dem, o);
            var refData = ReadViewshedImage(M023("prueba_puntos_viewshed.tif"), dem.Cols, dem.Rows);
            int valid = 0, bad = 0;
            for (int i = 0; i < refData.Length; i++)
            {
                if (float.IsNaN(dem.Data[i])) { Check(!refData[i] && !v.Visible[i], "el sin dato es oculto"); continue; }
                valid++;
                if (refData[i] != v.Visible[i]) bad++;
            }
            Console.WriteLine("       visibilidad de prueba_puntos: {0} píxeles válidos, {1} distintos, visible {2:F2} %", valid, bad, v.VisiblePercent);
            Check(valid == 5650 && bad == 0, "visibilidad de prueba_puntos: " + bad + " de " + valid + " píxeles distintos de el programa de referencia");

            // Ejemplo04: tres observadores, altura 20, distancia 10 000; el .tif de el programa de referencia está en JPEG
            string e4 = Ex25("Ejemplo04");
            if (!Directory.Exists(e4)) return;
            var d4 = GeoTiff.ReadDem(Path.Combine(e4, "Resultados", "1066_LID_X8.tif"));
            var o4 = new ViewshedOptions { MaxDistance = 10000 };
            foreach (var p in ReadObservers(Path.Combine(e4, "Observadores.PUN"))) o4.Observers.Add(new ViewshedObserver(p[0], p[1], 20));
            Check(o4.Observers.Count == 3, "tres observadores");
            var sw = Stopwatch.StartNew();
            var v4 = Viewshed.Compute(d4, o4);
            long ms = sw.ElapsedMilliseconds;
            var t4 = ReadViewshedImage(Path.Combine(e4, "Resultados", "1066_LID_X8_viewshed.tif"), d4.Cols, d4.Rows);
            int diff = 0;
            for (int i = 0; i < t4.Length; i++) if (t4[i] != v4.Visible[i]) diff++;
            double pct = 100.0 * (t4.Length - diff) / t4.Length;
            Console.WriteLine("       visibilidad de Ejemplo04: {0} píxeles, {1} distintos ({2:F3} % de coincidencia), visible {3:F2} % en {4} ms", t4.Length, diff, pct, v4.VisiblePercent, ms);
            Check(pct >= 99.9, "visibilidad de Ejemplo04: coincidencia " + pct.ToString("F3") + " % (mínimo 99,9 %)");
            Check(ms <= 10000, "363 852 celdas y 3 observadores en ≤ 10 s (" + ms + " ms)");
        }

        /// <summary>T4.3 (RF-8): rasterizar un TIN a píxeles alineados con los múltiplos del tamaño de píxel.</summary>
        static void TestTinRaster()
        {
            // cuadrado de 4 × 3 m con el plano z = x + 2y (dos triángulos)
            var tin = new Tin(new double[] { 0.25, 4.25, 4.25, 0.25 }, new double[] { 0.5, 0.5, 3.5, 3.5 }, new double[] { 0.25 + 1, 4.25 + 1, 4.25 + 7, 0.25 + 7 }, new[] { 0, 1, 2, 0, 2, 3 });
            var g = TinRaster.Build(tin, 1, 1000, out double used);
            Check(used == 1 && g.Cols == 5 && g.Rows == 4, "extensión alineada: x de 0 a 5 y y de 0 a 4 → 5 × 4 píxeles (" + g.Cols + "×" + g.Rows + ")");
            Check(g.X0 == 0 && g.Y0 == 4 && g.Dx == 1, "origen en múltiplos del píxel");
            // el píxel (columna 1, fila 1) se muestrea en su esquina inferior izquierda (1; 2): z = 1 + 2·2 = 5
            Check(Math.Abs(g.Data[1 * 5 + 1] - 5f) < 1e-5, "cota del plano en la esquina del píxel (" + g.Data[1 * 5 + 1] + ")");
            Check(float.IsNaN(g.Data[0 * 5 + 0]) && float.IsNaN(g.Data[3 * 5 + 4]) && float.IsNaN(g.Data[3 * 5 + 0]), "los píxeles cuya esquina queda fuera del TIN no tienen dato");
            Check(g.ValidCount > 8, "el interior sí tiene datos (" + g.ValidCount + ")");
            // tope de píxeles: se agranda el píxel y se avisa por used
            var big = TinRaster.Build(tin, 0.01, 2000, out double u2);
            Check(u2 > 0.01 && (long)big.Cols * big.Rows <= 2000, "con un tope de 2000 píxeles el píxel pasa de 0,01 m a " + u2);
            bool bad = false; try { TinRaster.Build(tin, 0, 100, out _); } catch (ArgumentOutOfRangeException) { bad = true; }
            Check(bad, "píxel no positivo = error");
            // visibilidad de un TIN: se rasteriza antes
            var o = new ViewshedOptions(); o.Observers.Add(new ViewshedObserver(2.5, 1.5, 2));
            var v = Viewshed.Compute(tin, o, 1, out var rr);
            Check(rr.Cols == 5 && v.VisibleCount > 0, "la visibilidad de un TIN pasa por el ráster");
        }

        /// <summary>T4.3 (RF-8): el ráster de prueba_puntos.SUP es el que crea el programa de referencia y la visibilidad desde el TIN coincide.</summary>
        static void TestTinRasterOracle()
        {
            var tin = SupFile.Read(Path.Combine(Pruebas25Dir, "prueba_puntos.SUP"));
            var g = TinRaster.Build(tin, 1, TinRaster.DefaultMaxPixels, out double used);
            var refDem = GeoTiff.ReadDem(M023("prueba_puntos_1m.tif"));
            Check(used == 1 && g.Cols == refDem.Cols && g.Rows == refDem.Rows && Math.Abs(g.X0 - refDem.X0) < 1e-9 && Math.Abs(g.Y0 - refDem.Y0) < 1e-9, "mismas dimensiones y origen que el ráster de el programa de referencia (" + g.Cols + "×" + g.Rows + ")");
            int nodataDiff = 0, valid = 0; double max = 0;
            for (int i = 0; i < g.Data.Length; i++)
            {
                bool a = float.IsNaN(g.Data[i]), b = float.IsNaN(refDem.Data[i]);
                if (a != b) { nodataDiff++; continue; }
                if (!a) { valid++; max = Math.Max(max, Math.Abs(g.Data[i] - refDem.Data[i])); }
            }
            Console.WriteLine("       ráster de prueba_puntos: {0} píxeles con dato, dif. máx {1:E2} m, sin dato distinto en {2}", valid, max, nodataDiff);
            Check(nodataDiff <= 1 && valid >= 5648 && max < 1e-3, "ráster igual al de el programa de referencia: sin dato distinto " + nodataDiff + ", válidos " + valid + ", dif. máx " + max);
            // y la visibilidad calculada directamente desde el TIN
            var o = new ViewshedOptions { MaxDistance = 500 };
            o.Observers.Add(new ViewshedObserver(297.162, 295.292, 2)); o.Observers.Add(new ViewshedObserver(287.889, 323.33, 2));
            var v = Viewshed.Compute(tin, o, 1, out _);
            var refData = ReadViewshedImage(M023("prueba_puntos_viewshed.tif"), g.Cols, g.Rows);
            int bad = 0;
            for (int i = 0; i < refData.Length; i++) if (!float.IsNaN(g.Data[i]) && refData[i] != v.Visible[i]) bad++;
            Check(bad == 0, "visibilidad desde el TIN: " + bad + " píxeles distintos de el programa de referencia");
        }

        /// <summary>T4.4 (RF-9): línea de visibilidad (diseño propio, D-C).</summary>
        static void TestSightLine()
        {
            // terreno llano con una colina (una loma de 10 m en x = 20 de 4 m de ancho) en una malla de 1 m
            var g = PixelGrid(41, 5, (c, r) => c >= 19 && c <= 21 ? 10f : 0f);
            double y = g.CellY(2);
            // el ojo a 2 m en x = 2,5; el destino en x = 38,5
            var runs = SightLine.Compute(g, g.CellX(2), y, 2, g.CellX(38), y, 1);
            Check(runs.Count >= 2 && runs[0].Visible && !runs[1].Visible, "visible hasta la colina y oculto detrás: " + string.Join(",", runs.Select(q => q.Visible)));
            Check(runs.Last().Visible == false, "al otro lado de la colina no se ve");
            // un tramo empieza donde acaba el anterior (línea continua)
            Check(Math.Abs(runs[0].Points.Last().X - runs[1].Points.First().X) < 1e-9, "tramos contiguos");
            Check(Math.Abs(runs[0].Points.First().X - g.CellX(2)) < 1e-9, "el primer punto es el observador");
            // sin colina: todo visible y un solo tramo
            var flat = PixelGrid(41, 5, (c, r) => 0f);
            var rf = SightLine.Compute(flat, flat.CellX(2), flat.CellY(2), 2, flat.CellX(38), flat.CellY(2), 1);
            Check(rf.Count == 1 && rf[0].Visible && rf[0].Points.Count == 37, "terreno llano: un tramo visible con " + rf[0].Points.Count + " puntos");
            // una ladera que sube hacia el destino: visible
            var up = PixelGrid(41, 5, (c, r) => c * 0.5f);
            Check(SightLine.Compute(up, up.CellX(2), up.CellY(2), 2, up.CellX(38), up.CellY(2), 1).All(q => q.Visible), "ladera que sube: todo visible");
            // una ladera que baja pronunciada: se ve el tramo próximo y no el lejano
            var down = PixelGrid(41, 5, (c, r) => 30f - c * 1.5f);
            Check(SightLine.Compute(down, down.CellX(2), down.CellY(2), 0.5, down.CellX(38), down.CellY(2), 1).Count >= 1, "ladera que baja se calcula");
            // errores
            bool bad = false; try { SightLine.Compute(g, g.CellX(2), y, 2, g.CellX(38), y, 0.05); } catch (ArgumentOutOfRangeException) { bad = true; }
            Check(bad, "intervalo menor de 0,1 m");
            bool outside = false; try { SightLine.Compute(g, -50, y, 2, g.CellX(38), y, 1); } catch (ArgumentException) { outside = true; }
            Check(outside, "observador fuera de la superficie");
            Check(SightLine.Compute(g, g.CellX(2), y, 2, g.CellX(2), y, 1).Count == 0, "destino sobre el observador: sin tramos");
            // altura del destino: con 12 m se ve la cima detrás de la colina
            var hi = SightLine.Compute(g, g.CellX(2), y, 2, g.CellX(38), y, 1, 40);
            Check(hi.Last().Visible, "un destino de 40 m de alto sí se ve por encima de la colina de 10 m");
        }
    }
}
