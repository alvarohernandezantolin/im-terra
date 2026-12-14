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
        // Vistas previas de la spec 049: la curva especial sobre un terreno de muestra con su cota dentro del rango de la superficie, y qué se
        // borra y qué se queda al borrar el curvado.

        static void SpecialContourPreview(Graphics g, Rectangle r, SpecialContourOptions o)
        {
            Prepare(g, r);
            var inv = CultureInfo.InvariantCulture;
            double min = SpecialContourOptions.PreviewMinZ, max = SpecialContourOptions.PreviewMaxZ;
            if (!(max > min)) { min = 0; max = 10; }
            bool inside = o.Level >= min - 1e-9 && o.Level <= max + 1e-9;
            var area = new RectangleF(r.Left + 18, r.Top + 18, r.Width - 36, Math.Max(100, r.Height - 36));
            // un cerro: los óvalos encogen al subir
            Func<double, PointF[]> ring = t =>
            {
                double rx = area.Width / 2 * (1 - 0.82 * t), ry = area.Height / 2 * (1 - 0.82 * t);
                double cx = area.Left + area.Width / 2 + area.Width * 0.08 * t, cy = area.Top + area.Height / 2 - area.Height * 0.06 * t;
                return Enumerable.Range(0, 49).Select(i =>
                {
                    double a = i * Math.PI / 24, w = 1 + 0.07 * Math.Sin(3 * a + 2 * t);
                    return new PointF((float)(cx + rx * w * Math.Cos(a)), (float)(cy + ry * w * Math.Sin(a)));
                }).ToArray();
            };
            using (var pen = new Pen(Color.FromArgb(95, 110, 125), 1f))
                for (int i = 0; i <= 6; i++) g.DrawPolygon(pen, ring(i / 6.0));
            Tag(g, ring(0)[36].X, ring(0)[36].Y + 9, "mín. " + min.ToString("0.###", inv), InfoText);
            Tag(g, ring(1)[0].X + 4, ring(1)[0].Y, "máx. " + max.ToString("0.###", inv), InfoText);
            if (inside)
            {
                var points = ring((o.Level - min) / (max - min));
                var color = LayerColor(o.Layer, Color.FromArgb(255, 230, 60));
                using (var pen = new Pen(color, 2.4f)) g.DrawPolygon(pen, points);
                if (o.Entity == EntidadCurva.Polilinea3D)
                    using (var b = new SolidBrush(color)) foreach (var p in points) g.FillEllipse(b, p.X - 2, p.Y - 2, 4, 4);
                Tag(g, points[12].X, points[12].Y, "cota " + o.Level.ToString("0.###", inv), color);
            }
            else Tag(g, area.Left + area.Width / 2, area.Top + 12, "Cota no definida en modelo digital", Color.FromArgb(255, 110, 90));
            Info(g, r, true,
                "Capa «" + (o.Layer ?? "").Trim() + "» (amarilla si se crea)",
                o.Entity == EntidadCurva.Polilinea3D ? "Polilíneas 3D, con la cota en cada vértice" : "Polilíneas con la cota como elevación",
                "Cota " + o.Level.ToString("0.###", inv) + (inside ? "" : ": fuera de la superficie"),
                "Después de dibujar se vuelve a este cuadro");
        }

        static void ContourErasePreview(Graphics g, Rectangle r, ContourEraseOptions o)
        {
            Prepare(g, r);
            var layers = LayerListEditor.SplitLayers(o.Layers);
            var area = new RectangleF(r.Left + 18, r.Top + 30, r.Width - 36, Math.Max(100, r.Height - 54));
            Func<double, double, PointF> p = (x, y) => new PointF(area.Left + (float)x * area.Width, area.Bottom - (float)y * area.Height);
            var gone = Color.FromArgb(255, 110, 90);
            var stays = Color.FromArgb(110, 210, 150);
            using (var erase = new Pen(layers.Count > 0 ? gone : stays, 1.8f) { DashStyle = layers.Count > 0 ? DashStyle.Dash : DashStyle.Solid })
                for (int i = 0; i < 4; i++)
                    g.DrawCurve(erase, Enumerable.Range(0, 7).Select(k => p(k / 6.0, 0.28 + 0.16 * i + 0.07 * Math.Sin(k * 1.1 + i * 0.4))).ToArray());
            using (var keep = new Pen(stays, 2f))
                g.DrawLines(keep, new[] { p(0.05, 0.02), p(0.35, 0.18), p(0.62, 0.05), p(0.95, 0.16) });
            Tag(g, p(0.5, 0.1).X, p(0.5, 0.06).Y, "polilínea de otra capa: se queda", stays);
            var label = p(0.5, 0.52);
            Tag(g, label.X, label.Y, o.Labels ? "rótulo 105 ✕" : "rótulo 105", o.Labels ? gone : stays);
            var spot = p(0.82, 0.9);
            using (var pen = new Pen(stays, 1.4f)) { g.DrawLine(pen, spot.X - 4, spot.Y, spot.X + 4, spot.Y); g.DrawLine(pen, spot.X, spot.Y - 4, spot.X, spot.Y + 4); }
            Tag(g, spot.X, spot.Y - 11, "cota situada: se queda", stays);
            // una capa por línea: así se leen todas dentro del ancho de la vista previa
            var lines = new List<string> { layers.Count == 0 ? "Sin capas: no se borra ninguna curva" : "Se borran las curvas de:" };
            lines.AddRange(layers.Take(layers.Count > 5 ? 4 : 5).Select(l => "    " + l));
            if (layers.Count > 5) lines.Add("    y " + (layers.Count - 4) + " capas más");
            lines.Add(o.Labels ? "También los rótulos de curvas" : "Los rótulos de curvas se quedan");
            lines.Add("Antes de borrar pide confirmación");
            Info(g, r, true, lines.ToArray());
        }
    }
}
