using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Dibujo de elementos de Alineaciones (spec 056): la configuración (capa y colores con los tres tipos de elemento) y el dibujo de
        // elementos que usan los cuadros de los aislados, de *Detalles*, de las 4 soluciones y la paleta.

        public static readonly Color TrLine = Color.FromArgb(90, 220, 110), TrArc = Color.FromArgb(240, 220, 70), TrClothoid = Color.FromArgb(240, 90, 80),
            TrRef = Color.FromArgb(120, 135, 150), TrMark = Color.FromArgb(0, 190, 210);

        /// <summary>Color de pantalla de un índice ACI aproximado (sin el CAD): los 9 primeros y gris para el resto.</summary>
        static Color AciApprox(int aci)
        {
            switch (aci)
            {
                case 1: return Color.Red; case 2: return Color.Yellow; case 3: return Color.Lime; case 4: return Color.Cyan;
                case 5: return Color.FromArgb(80, 120, 255); case 6: return Color.Magenta; case 7: return Color.White; case 8: return Color.Gray; case 9: return Color.Silver;
            }
            return Color.FromArgb(190, 190, 190);
        }

        public static Color TraceColor(TraceKind k) { return k == TraceKind.Line ? TrLine : k == TraceKind.Arc ? TrArc : TrClothoid; }

        /// <summary>
        /// Dibuja elementos encajados en el rectángulo: los de referencia en gris, los demás con su color (o el dado), y marcas con nombre.
        /// Devuelve la transformación de mundo a pantalla.
        /// </summary>
        public static Func<double, double, PointF> DrawTrace(Graphics g, Rectangle r, IList<TraceElement> elements, IList<TraceElement> refs = null,
            IList<Tuple<string, double, double>> marks = null, Color? color = null, float margin = 24)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var all = elements.Concat(refs ?? new TraceElement[0]).ToList();
            var pts = new List<double[]>();
            foreach (var e in all) pts.AddRange(e.Sample(Math.Max(e.Length / 60, 1e-6)));
            if (marks != null) pts.AddRange(marks.Select(m => new[] { m.Item2, m.Item3 }));
            if (pts.Count == 0) return (x, y) => new PointF(r.Left, r.Top);
            double x0 = pts.Min(p => p[0]), x1 = pts.Max(p => p[0]), y0 = pts.Min(p => p[1]), y1 = pts.Max(p => p[1]);
            double w = Math.Max(x1 - x0, 1e-6), h = Math.Max(y1 - y0, 1e-6);
            float pw = r.Width - 2 * margin, ph = r.Height - 2 * margin;
            double s = Math.Min(pw / w, ph / h);
            if (double.IsInfinity(s) || s <= 0) s = 1;
            float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
            double wx = (x0 + x1) / 2, wy = (y0 + y1) / 2;
            Func<double, double, PointF> P = (x, y) => new PointF(cx + (float)((x - wx) * s), cy - (float)((y - wy) * s));
            Action<TraceElement, Pen> draw = (e, pen) =>
            {
                var sp = e.Sample(Math.Max(e.Length / 60, 1e-6)).Select(p => P(p[0], p[1])).ToArray();
                if (sp.Length >= 2) g.DrawLines(pen, sp);
            };
            if (refs != null)
                using (var pen = new Pen(TrRef, 2f) { DashStyle = DashStyle.Dash })
                    foreach (var e in refs) draw(e, pen);
            foreach (var e in elements)
                using (var pen = new Pen(color ?? TraceColor(e.Kind), 2.5f))
                {
                    draw(e, pen);
                    // flecha de sentido a mitad del elemento
                    double mx, my, az; e.PointAt(e.Length / 2, out mx, out my, out az);
                    double a = AxisMath.GonToRad(az), len = 7 / s;
                    var tip = P(mx, my);
                    var b1 = P(mx - len * Math.Sin(a - 0.4), my - len * Math.Cos(a - 0.4));
                    var b2 = P(mx - len * Math.Sin(a + 0.4), my - len * Math.Cos(a + 0.4));
                    g.DrawLine(pen, tip, b1); g.DrawLine(pen, tip, b2);
                }
            if (marks != null)
                using (var f = new Font("Segoe UI", 8f))
                using (var b = new SolidBrush(TrMark))
                    foreach (var m in marks)
                    {
                        var p = P(m.Item2, m.Item3);
                        g.FillEllipse(b, p.X - 3, p.Y - 3, 6, 6);
                        g.DrawString(m.Item1, f, b, p.X + 4, p.Y - 14);
                    }
            return P;
        }

        static void TraceConfigPreview(Graphics g, Rectangle r, TraceConfig o)
        {
            Prepare(g, r);
            float nh = PcNote(g, r, "Capa «" + (o.Layer ?? "") + "». " + (o.ByLayer ? "Color por capa." : "Recta " + o.LineColor + ", curva " + o.ArcColor + ", clotoide " + o.ClothoidColor + ".")
                + " Clotoide con un vértice cada " + o.Interval.ToString("0.##") + " m. " + (o.ModifyReferences
                    ? "Los procedimientos «entre» recortan las referencias (gris) y las encadenan."
                    : "Las referencias (gris) no se tocan: solo se dibujan los elementos nuevos."));
            var line = TraceElement.NewLine(0, 0, 100, 40);
            var k1 = TraceElement.NewClothoid(40, 0, 100, 0, -30, 25);
            double x, y; k1.EndPoint(out x, out y);
            var arc = TraceElement.NewArc(x, y, k1.EndAzimuth, -30, 25);
            arc.EndPoint(out x, out y);
            var k2 = TraceElement.NewClothoid(x, y, arc.EndAzimuth, -30, 0, 25);
            k2.EndPoint(out x, out y);
            var line2 = TraceElement.NewLine(x, y, k2.EndAzimuth, 40);
            var refs = o.ModifyReferences ? null : new[] { TraceElement.NewLine(0, 0, 100, 110), TraceElement.NewLine(x - 70 * Math.Sin(AxisMath.GonToRad(k2.EndAzimuth)), y - 70 * Math.Cos(AxisMath.GonToRad(k2.EndAzimuth)), k2.EndAzimuth, 110) };
            var area = new Rectangle(r.Left, r.Top, r.Width, (int)Math.Max(60, r.Height - nh));
            var els = o.ModifyReferences ? new[] { line, k1, arc, k2, line2 } : new[] { k1, arc, k2 };
            if (o.ByLayer) DrawTrace(g, area, els, refs, null, Color.White);
            else
            {
                // los colores elegidos
                var P = DrawTrace(g, area, els, refs, null, Color.Transparent);
                foreach (var e in els)
                    using (var pen = new Pen(AciApprox(e.Kind == TraceKind.Line ? o.LineColor : e.Kind == TraceKind.Arc ? o.ArcColor : o.ClothoidColor), 2.5f))
                    {
                        var sp = e.Sample(Math.Max(e.Length / 60, 1e-6)).Select(p => P(p[0], p[1])).ToArray();
                        g.DrawLines(pen, sp);
                    }
            }
            using (var f = new Font("Segoe UI", 8f))
            using (var b = new SolidBrush(Color.FromArgb(150, 165, 180)))
                g.DrawString("Recta · Clotoide · Curva · Clotoide · Recta", f, b, r.Left + 8, r.Top + 6);
        }
    }
}
