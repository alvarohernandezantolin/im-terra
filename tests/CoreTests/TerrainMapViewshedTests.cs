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
            var ref = ReadViewshedImage(M023("prueba_puntos_viewshed.tif"), dem.Cols, dem.Rows);
            int valid = 0, bad = 0;
            for (int i = 0; i < ref.Length; i++)
            {
                if (float.IsNaN(dem.Data[i])) { Check(!ref[i] && !v.Visible[i], "el sin dato es oculto"); continue; }
                valid++;
                if (ref[i] != v.Visible[i]) bad++;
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
    }
}
