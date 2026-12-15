using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de los ajustes del editor de perfiles (spec 037b, RF-16): un corte con sus vecinos en los colores del manual, el cursor, el imán y una ventana de selección.

        static Color ToColor(Rgb c) { return Color.FromArgb(c.R, c.G, c.B); }

        static void ProfileEditorPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as ProfileEditorSettings ?? new ProfileEditorSettings();
            // Cinco cortes de muestra: el actual (el tercero) y dos a cada lado, desplazados en cota
            var cuts = new List<List<TraPoint>>();
            for (int k = 0; k < 5; k++)
            {
                var pts = new List<TraPoint>();
                foreach (var q in new[] { new[] { -6.0, 0.0 }, new[] { -3.0, 0.8 }, new[] { 0.0, 1.0 }, new[] { 2.5, 0.4 }, new[] { 6.0, -0.2 } })
                    pts.Add(new TraPoint { Offset = q[0], Elevation = 100 + q[1] + (k - 2) * 0.35, Layer = RefProgram.Code });
                cuts.Add(pts);
            }
            int cur = 2;
            var view = new ProfileView(r.Width - 24, r.Height - 150);
            view.ZoomExtents(cuts.SelectMany(c => c), 0.12);
            float ox = r.Left + 12, oy = r.Top + 64;
            Func<TraPoint, PointF> map = t => { double x, y; view.ToScreen(t.Offset, t.Elevation, out x, out y); return new PointF(ox + (float)x, oy + (float)y); };
            using (var axis = new Pen(Color.FromArgb(90, 100, 110), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            {
                double ax, ay; view.ToScreen(0, 100, out ax, out ay);
                g.DrawLine(axis, ox + (float)ax, oy, ox + (float)ax, oy + view.Height);
            }
            int back = o.SingleDrawing ? 0 : o.PreviousCuts, fwd = o.SingleDrawing ? 0 : o.NextCuts;
            foreach (var n in ProfileView.Neighbors(cuts.Count, cur, back, fwd))
                using (var pen = new Pen(ToColor(n.Color), 1.4f)) g.DrawLines(pen, cuts[n.Index].Select(map).ToArray());
            using (var pen = new Pen(ToColor(ProfileView.CurrentColor), 2.2f)) g.DrawLines(pen, cuts[cur].Select(map).ToArray());
            float s = (float)(3.5 * o.MarkScale);
            using (var hot = new SolidBrush(o.HotPoint))
                foreach (var p in cuts[cur].Select(map)) g.FillEllipse(hot, p.X - s, p.Y - s, 2 * s, 2 * s);
            // imán sobre el tercer vértice, cursor cerca y ventana de selección
            var snap = map(cuts[cur][2]);
            using (var sp = new Pen(o.Snap, 1.6f)) g.DrawRectangle(sp, snap.X - 2 * s, snap.Y - 2 * s, 4 * s, 4 * s);
            var cp = new PointF(snap.X + 26, snap.Y - 18);
            using (var cpen = new Pen(o.Cursor, 1f)) { g.DrawLine(cpen, cp.X - 9 * (float)o.MarkScale, cp.Y, cp.X + 9 * (float)o.MarkScale, cp.Y); g.DrawLine(cpen, cp.X, cp.Y - 9 * (float)o.MarkScale, cp.X, cp.Y + 9 * (float)o.MarkScale); }
            using (var sel = new Pen(o.Selection, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            {
                var a = map(cuts[cur][3]); var b = map(cuts[cur][4]);
                g.DrawRectangle(sel, Math.Min(a.X, b.X) - 8, Math.Min(a.Y, b.Y) - 8, Math.Abs(a.X - b.X) + 16, Math.Abs(a.Y - b.Y) + 16);
            }
            Info(g, r, false, "Corte actual en cian; previsualizados: " + back + " atrás y " + fwd + " adelante" + (o.SingleDrawing ? " (dibujo único)" : ""),
                "Rojo, amarillo y verde: 1, 2 y 3 atrás. Azul, magenta y blanco: 1, 2 y 3 adelante.");
            Note(g, r, "Cursor, imán, puntos calientes y selección con los colores y la escala de marcas elegidos.");
        }
    }
}
