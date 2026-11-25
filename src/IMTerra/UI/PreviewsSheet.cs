using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de las hojas (spec 029a): una ventana de muestra con una línea diagonal y un círculo, la matriz de hojas calculada con el mismo núcleo que
        // los comandos (SheetGrid, SheetSplit, SheetNumbering): marcos y números de las hojas que tocan las entidades, y la línea partida en los bordes.

        static void SheetPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var d = opt as SheetDrawOptions;
            var n = opt as SheetNumberOptions;
            double w, h;
            if (d != null) SheetFormats.Size(d.Format, d.Width, d.Height, out w, out h); else { w = 420; h = 297; }
            double scale = d != null ? Math.Max(1, d.Scale) : 1000;
            double sw = w * scale / 1000.0, sh = h * scale / 1000.0;
            // ventana de muestra: 3,4 × 2,6 hojas
            double wx = 3.4 * sw, wy = 2.6 * sh;
            var grid = SheetGrid.Create(0, 0, wx, wy, w, h, scale, 0);
            var line = new List<PolyVertex> { new PolyVertex(0.25 * sw, 0.3 * sh, 0), new PolyVertex(wx - 0.2 * sw, wy - 0.3 * sh, 0) };
            var pieces = SheetSplit.SplitPolyline(grid, line, false);
            var cir = SheetSplit.SplitCircle(grid, 2.2 * sw, 0.9 * sh, 0.35 * sh);
            var used = new HashSet<int>(pieces.Select(p => p.Sheet).Concat(cir.Select(c => c.Sheet)).Where(i => i >= 0));
            var sheets = grid.Sheets.Where(s => used.Contains(s.Index)).ToList();
            var sense = d != null ? SheetFormats.ToCore(d.Sense) : SheetFormats.ToCore(n != null ? n.Sense : SentidoHojas.SupIzqDcha);
            string prefix = d != null ? d.Prefix : n != null ? n.Prefix : "h";
            var nums = SheetNumbering.Number(sheets, sense);

            float margin = 18, top = 40, bottom = 46;
            float availW = r.Width - 2 * margin, availH = r.Height - top - bottom;
            double totW = grid.Cols * sw, totH = grid.Rows * sh;
            float k = (float)Math.Min(availW / totW, availH / totH);
            float ox = r.Left + margin + (availW - (float)totW * k) / 2, oy = r.Top + top + (availH - (float)totH * k) / 2;
            Func<double, double, PointF> map = (x, y) => new PointF(ox + (float)x * k, oy + (float)(totH - y) * k);

            using (var gray = new Pen(Color.FromArgb(70, 80, 90), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot })
                foreach (var s in grid.Sheets) { var a = map(s.X0, s.Y1); g.DrawRectangle(gray, a.X, a.Y, (float)sw * k, (float)sh * k); }
            using (var blue = new Pen(Color.FromArgb(70, 130, 240), 2f))
            using (var f = new Font("Segoe UI", Math.Max(7f, Math.Min(12f, (float)sw * k / 7f)), FontStyle.Bold))
            using (var tb = new SolidBrush(Color.FromArgb(120, 175, 255)))
                foreach (var s in sheets)
                {
                    var a = map(s.X0, s.Y1);
                    g.DrawRectangle(blue, a.X, a.Y, (float)sw * k, (float)sh * k);
                    var p = map(s.LabelPoint().X, s.LabelPoint().Y);
                    g.DrawString(SheetNumbering.Label(prefix, nums[s.Index]), f, tb, p.X - 4, p.Y - f.Height + 4);
                }
            using (var pen = new Pen(Color.FromArgb(0, 200, 210), 1.5f))
            {
                foreach (var p in pieces) if (p.Vertices.Count > 1) g.DrawLines(pen, p.Vertices.Select(v => map(v.X, v.Y)).ToArray());
                var c = map(2.2 * sw, 0.9 * sh);
                float rad = (float)(0.35 * sh) * k;
                g.DrawEllipse(pen, c.X - rad, c.Y - rad, 2 * rad, 2 * rad);
            }
            var info = new List<string> { sheets.Count + " hojas con entidades de " + grid.Sheets.Count + " en la matriz (" + grid.Rows + " × " + grid.Cols + ")" };
            if (d != null) info.Add("Hoja de " + sw.ToString("0.##", CultureInfo.InvariantCulture) + " × " + sh.ToString("0.##", CultureInfo.InvariantCulture) + " unidades (escala 1:" + scale.ToString("0.##", CultureInfo.InvariantCulture) + ")");
            Info(g, r, false, info.ToArray());
            Note(g, r, "Muestra con una línea y un círculo: solo se dibujan las hojas que tocan alguna entidad.");
        }
    }
}
