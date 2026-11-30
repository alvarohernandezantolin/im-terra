using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vistas previas de la spec 048: un sondeo en sección con lo que se toma como profundidad en cada modo, y una planta de muestra con
        // los sondeos, el contorno y la isla, cuya malla se calcula con el mismo núcleo que la orden.

        static void BoreholePreview(Graphics g, Rectangle r, BoreholeCreateOptions o)
        {
            Prepare(g, r);
            var inv = CultureInfo.InvariantCulture;
            var area = new RectangleF(r.Left + 16, r.Top + 24, r.Width - 32, Math.Max(100, r.Height - 40));
            Func<double, double, PointF> p = (x, z) => new PointF(area.Left + (float)(x / 100.0) * area.Width, area.Bottom - (float)(z / 20.0) * area.Height);
            Func<double, double> ground = x => 15 + 1.2 * Math.Sin(x / 17.0);
            Func<double, double> layer = x => 7 + 2.2 * Math.Sin(x / 23.0 + 1);
            var xs = Enumerable.Range(0, 101).Select(i => (double)i).ToList();
            using (var pen = new Pen(Color.FromArgb(185, 200, 215), 1.8f)) g.DrawLines(pen, xs.Select(x => p(x, ground(x))).ToArray());
            using (var pen = new Pen(Color.FromArgb(240, 170, 60), 1.4f) { DashStyle = DashStyle.Dash }) g.DrawLines(pen, xs.Select(x => p(x, layer(x))).ToArray());
            double at = 52;
            var top = p(at, ground(at)); var bottom = p(at, layer(at));
            using (var pen = new Pen(Color.FromArgb(90, 200, 140), 2.4f)) g.DrawLine(pen, top, bottom);
            using (var b = new SolidBrush(Color.FromArgb(90, 200, 140))) g.FillEllipse(b, top.X - 4, top.Y - 4, 8, 8);
            Tag(g, top.X, top.Y - 14, "punto", Color.FromArgb(120, 220, 160));
            Tag(g, (top.X + bottom.X) / 2 + 42, (top.Y + bottom.Y) / 2, "profundidad", Color.FromArgb(120, 220, 160));
            Tag(g, p(18, 0).X, p(18, ground(18)).Y - 12, "terreno", InfoText);
            Tag(g, p(80, 0).X, p(80, layer(80)).Y + 14, "techo de la capa", Color.FromArgb(240, 190, 90));
            string how = o.Mode == ModoProfundidad.Superficie ? "Cota de la superficie menos la del punto"
                : o.Mode == ModoProfundidad.CotaZ ? "La cota del punto es la profundidad"
                : o.Mode == ModoProfundidad.Manual ? "A todos: " + o.ManualDepth.ToString("0.000", inv) + " m"
                : "Valor " + o.CodePosition + " del código: en «2.5,7,9», " + new[] { "2.5", "7", "9", "no hay", "no hay" }[Math.Max(0, Math.Min(4, o.CodePosition - 1))];
            Info(g, r, true,
                "Capa «" + (o.Layer ?? "").Trim() + "»",
                how,
                o.Mode != ModoProfundidad.Superficie ? "" : "Superficie: " + (!string.IsNullOrWhiteSpace(o.SurfaceFile) ? System.IO.Path.GetFileName(o.SurfaceFile) : !string.IsNullOrWhiteSpace(o.SurfaceName) ? "«" + o.SurfaceName + "»" : "la actual"),
                "Repetir una capa sustituye su valor",
                "Después se designan los puntos (Intro: todos)");
        }

        static void GeotechSurfacePreview(Graphics g, Rectangle r, GeotechSurfaceCadOptions o)
        {
            Prepare(g, r);
            var inv = CultureInfo.InvariantCulture;
            // referencia plana de 100 × 100 y cinco sondeos, calculados con el núcleo
            var flat = TriMesh.FromTriangles(new double[] { 0, 100, 100, 0 }, new double[] { 0, 0, 100, 100 }, new double[] { 10, 10, 10, 10 }, new[] { 0, 1, 2, 0, 2, 3 }).ToTin();
            var samples = new[] { new BoreholeSample(12, 14, 2), new BoreholeSample(86, 18, 8), new BoreholeSample(80, 84, 3), new BoreholeSample(18, 80, 9), new BoreholeSample(34, 36, 4) };
            var contour = new List<IList<XYZ>> { new List<XYZ> { new XYZ(5, 5, 0), new XYZ(95, 5, 0), new XYZ(95, 72, 0), new XYZ(55, 95, 0), new XYZ(5, 95, 0) } };
            var isle = new List<IList<XYZ>> { new List<XYZ> { new XYZ(55, 40, 0), new XYZ(75, 40, 0), new XYZ(75, 60, 0), new XYZ(55, 60, 0) } };
            var options = new GeotechSurfaceOptions
            {
                CellSize = 5, UseMinDepth = o.UseMinDepth, MinDepth = Math.Max(0, Math.Min(8, o.MinDepth)),
                Contour = o.UseContour ? contour : null, Islands = o.UseIslands ? isle : null,
                UseWindow = o.UseWindow, Window = new Bounds2 { MinX = 10, MinY = 10, MaxX = 90, MaxY = 75 }
            };
            float side = Math.Max(100, Math.Min(r.Width - 40, r.Height - 40));
            var area = new RectangleF(r.Left + (r.Width - side) / 2, r.Top + 16, side, side);
            Func<double, double, PointF> p = (x, y) => new PointF(area.Left + (float)(x / 100.0) * area.Width, area.Bottom - (float)(y / 100.0) * area.Height);
            var res = GeotechSurface.Build(flat, samples, options);
            var grid = res.Grid;
            float cell = area.Width * 5f / 100f;
            for (int row = 0; row < grid.Rows; row++)
                for (int c = 0; c < grid.Cols; c++)
                {
                    float v = grid.Get(c, row);
                    double x = grid.CellX(c), y = grid.CellY(row);
                    if (float.IsNaN(v) || x < 0 || x > 100 || y < 0 || y > 100) continue;
                    // la escala va de la menor a la mayor profundidad de la muestra: así se distinguen
                    double t = Math.Max(0, Math.Min(1, (10 - v - res.MinDepth) / Math.Max(1e-6, res.MaxDepth - res.MinDepth)));
                    var q = p(x, y);
                    using (var b = new SolidBrush(Color.FromArgb(255, (int)(250 - 175 * t), (int)(230 - 195 * t), (int)(150 - 130 * t))))
                        g.FillRectangle(b, q.X - cell / 2 + 0.5f, q.Y - cell / 2 + 0.5f, cell - 1, cell - 1);
                }
            Action<List<IList<XYZ>>, Color, string> outline = (rings, color, name) =>
            {
                using (var pen = new Pen(color, 2f)) g.DrawPolygon(pen, rings[0].Select(v => p(v.X, v.Y)).ToArray());
                Tag(g, p(rings[0][0].X, 0).X + 24, p(0, rings[0][0].Y).Y + 9, name, color);
            };
            if (o.UseContour) outline(contour, Color.FromArgb(0, 220, 220), "contorno");
            if (o.UseIslands) outline(isle, Color.FromArgb(235, 90, 90), "isla");
            if (o.UseWindow)
                using (var pen = new Pen(Color.White, 1f) { DashStyle = DashStyle.Dash })
                    g.DrawRectangle(pen, p(10, 75).X, p(10, 75).Y, p(90, 75).X - p(10, 75).X, p(10, 10).Y - p(10, 75).Y);
            foreach (var s in samples)
            {
                var q = p(s.X, s.Y);
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, q.X - 3.5f, q.Y - 3.5f, 7, 7);
                Tag(g, q.X, q.Y - 10, s.Depth.ToString("0", inv) + " m", Color.White);
            }
            Info(g, r, true,
                "Muestra: color = profundidad (más oscuro, más honda)",
                "Se interpola con todos los sondeos de la capa",
                o.UseMinDepth ? "Mínima " + o.MinDepth.ToString("0.###", inv) + " m" + (o.UseIslands ? ", y en las islas" : "") : "Sin mínima" + (o.UseIslands ? " (islas: 0 m)" : ""),
                "Celda " + M(o.CellSize) + " m · nodos en sus múltiplos",
                "Capa: " + (string.IsNullOrWhiteSpace(o.Layer) ? "elíjala" : "«" + o.Layer + "»") + " · salida .MDE");
        }
    }
}
