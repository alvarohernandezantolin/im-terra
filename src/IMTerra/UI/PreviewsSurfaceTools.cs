using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// La malla y el contorno de los que habla el cuadro de ITSUPDEMALLA: la vista previa cuenta con ellos las celdas y los triángulos que se
    /// van a crear (spec 046, RF-6). Los recuentos se guardan por dimensión para no repetirlos en cada redibujo.
    /// </summary>
    public sealed class GridSurfaceContext
    {
        public GridDem Grid;
        public IList<IList<XYZ>> Contour;
        readonly Dictionary<double, string[]> _lines = new Dictionary<double, string[]>();

        public static GridSurfaceContext Current;

        public string[] Lines(GridSurfaceOptions o)
        {
            double cell = o.EffectiveCell(Grid.Dx);
            int per = o.Method == TriangulosPorCelda.Cuatro ? 4 : 2;
            string[] res;
            if (!_lines.TryGetValue(cell * 10 + per, out res))
            {
                var inv = CultureInfo.InvariantCulture;
                try
                {
                    var c = GridTriangulation.Count(Grid, new GridTriangulationOptions { CellSize = cell, PerCell = per, Contour = Contour });
                    res = new[]
                    {
                        "Dimensión actual: " + c.SourceCell.ToString("0.######", inv) + " m · celdas completas: " + c.SourceCells,
                        "Nueva dimensión: " + c.Cell.ToString("0.######", inv) + " m · celdas nuevas: " + c.Cells + (Contour == null ? "" : " (dentro del contorno)"),
                        "Triángulos a crear: " + c.Triangles
                    };
                }
                catch (SurfaceException ex) { res = new[] { "Dimensión actual: " + Grid.Dx.ToString("0.######", inv) + " m", ex.Message }; }
                _lines[cell * 10 + per] = res;
            }
            return res;
        }
    }

    public static partial class Previews
    {
        // ---------------- A partir de malla (ITSUPDEMALLA)

        static void GridSurfacePreview(Graphics g, Rectangle r, GridSurfaceOptions o)
        {
            Prepare(g, r);
            const int n = 5;
            var area = new RectangleF(r.Left + 40, r.Top + 24, r.Width - 80, Math.Max(90, r.Height - 150));
            Func<double, double, PointF> p = (c, row) => new PointF(area.Left + (float)(area.Width * c / n), area.Bottom - (float)(area.Height * row / n));
            using (var edge = new Pen(Color.FromArgb(90, 200, 140), 1.4f))
            using (var cell = new Pen(Faint, 1f) { DashStyle = DashStyle.Dot })
            using (var node = new SolidBrush(Color.FromArgb(220, 230, 240)))
            using (var missing = new Pen(Color.FromArgb(230, 100, 90), 1.6f))
            {
                for (int i = 0; i <= n; i++) { g.DrawLine(cell, p(i, 0), p(i, n)); g.DrawLine(cell, p(0, i), p(n, i)); }
                for (int c = 0; c < n; c++)
                    for (int row = 0; row < n; row++)
                    {
                        bool empty = (c == 2 || c == 3) && (row == 2 || row == 3);   // el nodo (3, 3) no tiene dato
                        if (empty) continue;
                        PointF sw = p(c, row), se = p(c + 1, row), ne = p(c + 1, row + 1), nw = p(c, row + 1);
                        g.DrawPolygon(edge, new[] { sw, se, ne, nw });
                        g.DrawLine(edge, sw, ne);
                        if (o.Method == TriangulosPorCelda.Cuatro) g.DrawLine(edge, se, nw);
                    }
                for (int c = 0; c <= n; c++)
                    for (int row = 0; row <= n; row++)
                        if (!(c == 3 && row == 3)) { var q = p(c, row); g.FillEllipse(node, q.X - 2, q.Y - 2, 4, 4); }
                var x = p(3, 3);
                g.DrawLine(missing, x.X - 5, x.Y - 5, x.X + 5, x.Y + 5);
                g.DrawLine(missing, x.X - 5, x.Y + 5, x.X + 5, x.Y - 5);
            }
            Tag(g, p(3, 3).X, p(3, 3).Y - 14, "nodo sin dato: sus celdas no se triangulan", InfoText);

            var lines = new List<string>();
            var context = GridSurfaceContext.Current;
            if (context != null && context.Grid != null) lines.AddRange(context.Lines(o));
            lines.Add(o.Method == TriangulosPorCelda.Cuatro ? "4 por celda: el centro toma la media de las cuatro esquinas" : "2 por celda: diagonal de la esquina SO a la NE");
            lines.Add("Superficie actual al terminar: " + (o.SetCurrent ? "sí" : "no"));
            Info(g, r, true, lines.ToArray());
        }

        // ---------------- Representar como (ITSUPCOMO)

        static void SurfaceAsPreview(Graphics g, Rectangle r, SurfaceAsOptions o)
        {
            Prepare(g, r);
            const int n = 5;
            var area = new RectangleF(r.Left + 30, r.Top + 40, r.Width - 60, Math.Max(90, r.Height - 170));
            bool flat = o.Entity == EntidadSuperficie.Solidos2D;
            Func<int, int, PointF> p = (i, j) => new PointF(area.Left + area.Width * i / n + j * 6,
                area.Top + area.Height * j / n + (flat ? 0f : (float)Math.Sin(i * 0.9 + j * 0.6) * 12));
            var green = Color.FromArgb(40, 200, 80);
            var layer = LayerColor(o.Layer, Color.FromArgb(215, 220, 225));
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    foreach (var t in new[] { new[] { p(i, j), p(i + 1, j), p(i + 1, j + 1) }, new[] { p(i, j), p(i + 1, j + 1), p(i, j + 1) } })
                    {
                        bool filled = o.Entity != EntidadSuperficie.Polilineas;
                        var color = o.Entity == EntidadSuperficie.Caras3D || flat ? green : layer;
                        if (filled)
                            using (var b = new SolidBrush(Color.FromArgb(o.Entity == EntidadSuperficie.Policara ? 70 : 120, color))) g.FillPolygon(b, t);
                        using (var pen = new Pen(color, o.Entity == EntidadSuperficie.Polilineas ? 1.6f : 1f)) g.DrawPolygon(pen, t);
                    }
            string what = o.Entity == EntidadSuperficie.Caras3D ? "una cara 3D por triángulo (color 3)" : flat ? "un sólido 2D por triángulo, a cota 0 (color 3)" :
                o.Entity == EntidadSuperficie.Polilineas ? "una polilínea 3D cerrada por triángulo" : "una sola malla policara (varias si pasa de 32 767 vértices)";
            Info(g, r, true,
                "Se dibuja " + what,
                "Capa: " + (string.IsNullOrWhiteSpace(o.Layer) ? "SUP-<nombre>-3D" : o.Layer) + (o.CleanLayer ? " (se limpia antes)" : ""),
                "Aislar capa: " + (o.Isolate ? "sí" : "no") + " · zoom a la superficie: " + (o.Zoom ? "sí" : "no"));
        }

        // ---------------- Caída de gota (ITSUPGOTA)

        static void DropPreview(Graphics g, Rectangle r, DropOptions o)
        {
            Prepare(g, r);
            // vaguada de muestra pasada por el mismo núcleo que la orden
            const int n = 8;
            var x = new double[n * n]; var y = new double[n * n]; var z = new double[n * n];
            for (int row = 0; row < n; row++)
                for (int c = 0; c < n; c++) { int k = row * n + c; x[k] = 10 * c; y[k] = 10 * row; z[k] = 100 + 3 * Math.Abs(c - 3.3) + 0.8 * row; }
            var tris = new List<int>();
            for (int row = 0; row < n - 1; row++)
                for (int c = 0; c < n - 1; c++)
                {
                    int a = row * n + c;
                    tris.AddRange(new[] { a, a + 1, a + n + 1, a, a + n + 1, a + n });
                }
            var mesh = TriMesh.FromTriangles(x, y, z, tris.ToArray());
            var drop = DropPath.Trace(mesh, 62.5, 64);
            var area = new RectangleF(r.Left + 40, r.Top + 24, r.Width - 80, Math.Max(90, r.Height - 160));
            float k0 = Math.Min(area.Width / 70f, area.Height / 70f);
            Func<double, double, PointF> p = (px, py) => new PointF(area.Left + (float)px * k0, area.Bottom - (float)py * k0);
            using (var pen = new Pen(Faint, 1f))
                for (int t = 0; t < mesh.TriangleCount; t++)
                    g.DrawPolygon(pen, new[] { 0, 1, 2 }.Select(i => p(mesh.X[mesh.V[3 * t + i]], mesh.Y[mesh.V[3 * t + i]])).ToArray());
            var color = LayerColor(o.Layer, Color.FromArgb(0, 230, 230));
            using (var pen = new Pen(color, 2.2f))
            {
                g.DrawLines(pen, drop.Path.Select(q => p(q.X, q.Y)).ToArray());
                if (o.Circle)
                {
                    float rad = (float)Math.Max(3, Math.Min(30, o.Radius * k0 * 1.5));
                    var c = p(drop.Path[0].X, drop.Path[0].Y);
                    g.DrawEllipse(pen, c.X - rad, c.Y - rad, 2 * rad, 2 * rad);
                }
            }
            Info(g, r, true,
                "Capa: " + o.Layer + " · " + (o.Polyline3D ? "polilínea 3D a la cota del terreno" : "polilínea plana a cota 0"),
                o.Circle ? "Círculo de radio " + M(o.Radius) + (o.Group ? ", agrupado con el recorrido" : "") : "Sin círculo en el inicio",
                "En esta muestra: " + drop.Length3D.ToString("0.000", CultureInfo.InvariantCulture) + " m en 3D, " + drop.Length2D.ToString("0.000", CultureInfo.InvariantCulture) + " m en planta");
        }
    }
}
