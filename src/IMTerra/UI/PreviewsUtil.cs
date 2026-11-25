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
        // Vista previa de las utilidades de dibujo (spec 029b): con el mismo núcleo que los comandos (Elevation, PolyMeasure) se calcula una muestra:
        // un perfil de un terreno con una polilínea 2D y su elevación, el rótulo de longitud de una polilínea o una lista de capas con su estado.

        static void UtilPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var info = new List<string>();
            string note;
            float x0 = r.Left + 24, x1 = r.Right - 24, y0 = r.Top + 56, y1 = r.Bottom - 90;
            if (opt is LayerPickOptions)
            {
                var o = (LayerPickOptions)opt;
                var layers = new[] { "0", "EJE", "PUNTOS", "CV-NORMALES", "SUP-TERRENO" };
                var chosen = new HashSet<string>(LayerListEditor.SplitLayers(o.Layers), StringComparer.OrdinalIgnoreCase);
                if (chosen.Count == 0) { chosen.Add("EJE"); chosen.Add("SUP-TERRENO"); }
                using (var f = new Font("Segoe UI", 10f))
                using (var bOn = new SolidBrush(Color.FromArgb(120, 200, 140)))
                using (var bOff = new SolidBrush(Color.FromArgb(120, 135, 150)))
                {
                    for (int i = 0; i < layers.Length; i++)
                    {
                        bool on = chosen.Contains(layers[i]) || layers[i] == "0";
                        float y = y0 + i * 30;
                        g.DrawString((on ? "☀ " : "❄ ") + layers[i] + (chosen.Contains(layers[i]) ? "   (elegida)" : on ? "" : "   (congelada)"), f, on ? bOn : bOff, x0, y);
                    }
                }
                info.Add(chosen.Count + " capas elegidas");
                note = "Aislar congela las demás capas (menos la 0); limpiar borra sus entidades y deja las capas.";
            }
            else if (opt is SlopeMarkOptions)
            {
                var o = (SlopeMarkOptions)opt;
                using (var pen = new Pen(Color.FromArgb(150, 160, 170), 1.5f))
                using (var fnt = new Font("Segoe UI", 10f, FontStyle.Bold))
                {
                    foreach (var s in new[] { new[] { 0.0, 60.0, 10.0, 230.0, 20.0, 28.0 }, new[] { 230.0, 20.0, 28.0, 400.0, 90.0, 4.0 } })
                    {
                        var mk = SlopeMark.Of(s[0], s[1], s[2], s[3], s[4], s[5], 14);
                        var a = new PointF(x0 + 10 + (float)s[0] * 0.72f, y1 - (float)s[1] * 0.9f - 20);
                        var b = new PointF(x0 + 10 + (float)s[3] * 0.72f, y1 - (float)s[4] * 0.9f - 20);
                        g.DrawLine(pen, a, b);
                        var col = mk.Up ? Color.FromArgb(80, 130, 255) : Color.FromArgb(255, 80, 80);
                        float mx = (a.X + b.X) / 2, my = (a.Y + b.Y) / 2;
                        float ang = (float)Math.Atan2(b.Y - a.Y, b.X - a.X);
                        if (o.Arrow)
                        {
                            float ux = (float)Math.Cos(ang), uy = (float)Math.Sin(ang);
                            if (s[5] > s[2]) { ux = -ux; uy = -uy; }
                            using (var br = new SolidBrush(col))
                                g.FillPolygon(br, new[] { new PointF(mx + ux * 11, my + uy * 11), new PointF(mx - ux * 4 - uy * 6, my - uy * 4 + ux * 6), new PointF(mx - ux * 4 + uy * 6, my - uy * 4 - ux * 6) });
                        }
                        using (var br = new SolidBrush(col)) g.DrawString(mk.Text, fnt, br, mx - 20, my - 30);
                    }
                }
                info.Add("Capas: " + o.LayerUp + " (sube) y " + o.LayerDown + " (baja)");
                note = "Texto con un decimal y flecha hacia la cota menor, a mitad de cada tramo.";
            }
            else if (opt is LengthOptions)
            {
                var o = (LengthOptions)opt;
                var v = new List<PolyVertex> { new PolyVertex(0, 0, 0), new PolyVertex(30, 10, 0), new PolyVertex(60, -10, 0) };
                var m = PolyMeasure.Of(v, new[] { 0.0, 47.6, 0.0 }, false);
                bool d2 = o.Show != RotuloLongitud.L3D, d3 = o.Show != RotuloLongitud.L2D;
                string text = PolyMeasure.LengthText("Pol 1", m.L2, m.L3, d2, d3, o.ShowName);
                var pts = v.Select(p => new PointF(x0 + 40 + (float)p.X * 4, (y0 + y1) / 2 - (float)p.Y * 4)).ToArray();
                using (var pen = new Pen(Color.FromArgb(0, 200, 210), 2f)) g.DrawLines(pen, pts);
                using (var f = new Font("Segoe UI", 10f))
                using (var b = new SolidBrush(Color.FromArgb(235, 235, 235)))
                {
                    float y = pts[0].Y - 6 - f.Height * text.Split('\n').Length;
                    foreach (var line in text.Split('\n')) { g.DrawString(line, f, b, pts[0].X, y); y += f.Height; }
                }
                info.Add("Total 2D " + m.L2.ToString("0.000", CultureInfo.InvariantCulture) + " m, 3D " + m.L3.ToString("0.000", CultureInfo.InvariantCulture) + " m");
                note = "El texto va en el primer vértice de la polilínea; la 3D incluye el desnivel de sus vértices.";
            }
            else
            {
                var o = (ElevOptions)opt;
                // terreno de muestra z = 20 + 8·sen(x/40) y una polilínea 2D con una curva
                var pts = new List<XYZ>();
                for (int i = 0; i <= 20; i++) for (int j = 0; j <= 4; j++) pts.Add(new XYZ(i * 10, j * 10, 20 + 8 * Math.Sin(i * 10 / 40.0)));
                int dup;
                var tin = TinBuilder.Build(pts, new TinBuildOptions(), out dup);
                var v = new List<PolyVertex> { new PolyVertex(10, 20, 0), new PolyVertex(80, 20, -0.5), new PolyVertex(150, 20, 0), new PolyVertex(260, 20, 0) };
                var res = Elevation.Polyline(tin, v, null, false, Math.Max(0.1, o.MaxSag));
                float k = (x1 - x0) / 210f;
                Func<double, double, PointF> map = (x, z) => new PointF(x0 + (float)x * k, y1 - (float)(z - 10) / 22f * (y1 - y0));
                using (var gp = new Pen(Color.FromArgb(70, 120, 80), 2f))
                {
                    var prof = new List<PointF>();
                    for (double x = 0; x <= 200; x += 4) { double z; if (tin.TryGetZ(x, 20, out z)) prof.Add(map(x, z)); }
                    g.DrawLines(gp, prof.ToArray());
                }
                using (var p2 = new Pen(Color.FromArgb(150, 160, 170), 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                    g.DrawLine(p2, map(10, 10), map(200, 10));
                var pen3 = Color.FromArgb(0, 200, 210);
                if (o.ChangeColor) pen3 = CadUtilColor((short)Math.Max(1, Math.Min(255, o.ColorIndex)));
                using (var p3 = new Pen(pen3, 2.5f))
                {
                    var pp = res.Points.Where(p => p.X <= 200).Select(p => map(p.X, p.Z)).ToArray();
                    if (pp.Length > 1) g.DrawLines(p3, pp);
                }
                info.Add("Polilínea de muestra: " + res.Total + " puntos, " + res.Outside + " fuera de la superficie");
                note = "Perfil de un terreno: la polilínea 2D (guiones, a cota 10) pasa a 3D con la cota del terreno; el tramo curvo se discretiza con la flecha indicada.";
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }

        static Color CadUtilColor(short aci)
        {
            switch (aci)
            {
                case 1: return Color.FromArgb(255, 60, 60);
                case 2: return Color.FromArgb(255, 235, 60);
                case 3: return Color.FromArgb(60, 220, 90);
                case 4: return Color.FromArgb(60, 220, 230);
                case 5: return Color.FromArgb(80, 120, 255);
                case 6: return Color.FromArgb(230, 80, 230);
                default: return Color.FromArgb(235, 235, 235);
            }
        }
    }
}
