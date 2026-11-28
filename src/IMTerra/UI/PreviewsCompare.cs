using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de ITCOMPARAR (spec 042): una sección de muestra con tres superficies superpuestas (referencia, por encima y por debajo), el relleno de desmonte y de terraplén
        // que calcula el mismo código que el comando, el volumen de una longitud de 100 m con los factores y el método elegidos, y la ficha con el valor de cada parámetro.

        static void ComparePreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as CompareCadOptions ?? new CompareCadOptions();
            var inv = CultureInfo.InvariantCulture;
            Func<double, double, TraPoint> P = (x, z) => new TraPoint { Offset = x, Elevation = z };
            var reference = new List<TraPoint> { P(-30, 106), P(-10, 102.5), P(0, 100), P(12, 99), P(30, 101) };
            var above = new List<TraPoint> { P(-30, 106), P(-10, 102.5), P(-4, 101), P(0, 101.8), P(12, 102), P(30, 103) };
            var below = new List<TraPoint> { P(-30, 106), P(-10, 102.5), P(0, 98), P(12, 96.5), P(30, 101) };
            var plot = new Rectangle(r.X + 10, r.Y + 8, r.Width - 20, Math.Max(60, (int)(r.Height * 0.36)));
            double minX = -32, maxX = 32, minZ = 94, maxZ = 108;
            float sx = (float)(plot.Width / (maxX - minX)), sz = (float)(plot.Height / (maxZ - minZ));
            Func<double, double, PointF> T = (x, z) => new PointF(plot.X + (float)((x - minX) * sx), plot.Bottom - (float)((z - minZ) * sz));
            Func<List<TraPoint>, PointF[]> Line = l => l.Select(t => T(t.Offset, t.Elevation)).ToArray();
            double cutArea = 0, fillArea = 0;
            using (var cutBrush = new SolidBrush(Color.FromArgb(110, 220, 60, 60)))
            using (var fillBrush = new SolidBrush(Color.FromArgb(110, 60, 190, 80)))
            {
                foreach (var cmp in new[] { above, below })
                    foreach (var reg in CompareDraw.Regions(reference, cmp))
                    {
                        if (o.Fill) g.FillPolygon(reg.Fill ? fillBrush : cutBrush, reg.Polygon.Select(q => T(q[0], q[1])).ToArray());
                        if (reg.Fill) fillArea += reg.Area; else cutArea += reg.Area;
                    }
            }
            using (var p1 = new Pen(Color.LimeGreen, 2f)) using (var p2 = new Pen(Color.Firebrick, 2f)) using (var p3 = new Pen(Color.DodgerBlue, 2f))
            {
                g.DrawLines(p1, Line(reference)); g.DrawLines(p2, Line(above)); g.DrawLines(p3, Line(below));
            }
            using (var f = new Font("Segoe UI", 7.5f))
            {
                g.DrawString("referencia", f, Brushes.LimeGreen, plot.X + 4, plot.Y + 2);
                g.DrawString("por encima: terraplén", f, Brushes.Firebrick, plot.X + 4, plot.Y + 14);
                g.DrawString("por debajo: desmonte", f, Brushes.DodgerBlue, plot.X + 4, plot.Y + 26);
            }
            var info = new List<string>
            {
                "Sección de muestra (100 m): desmonte " + cutArea.ToString("0.0", inv) + " m², terraplén " + fillArea.ToString("0.0", inv) + " m²",
                "Volumen de muestra: desmonte " + (cutArea * 100 * o.CutFactor).ToString("0", inv) + " m³, terraplén " + (fillArea * 100 * o.FillFactor).ToString("0", inv) + " m³ (" + (o.Method == MetodoCubPerfiles.AreasMedias ? "áreas medias" : "prismatoide") + ")"
            };
            var pl = new List<string>();
            foreach (var pi in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var dn = pi.GetCustomAttribute<DisplayNameAttribute>();
                if (dn == null) continue;
                object v = pi.GetValue(o, null);
                string s = v == null ? "" : v is double ? ((double)v).ToString("0.###", inv) : v is bool ? ((bool)v ? "sí" : "no") : v.ToString();
                if (s.Length > 18) s = "…" + s.Substring(s.Length - 17);
                pl.Add(dn.DisplayName + ": " + (s.Length == 0 ? "(vacío)" : s));
            }
            for (int i = 0; i < pl.Count; i += 2) info.Add(i + 1 < pl.Count ? pl[i] + "   ·   " + pl[i + 1] : pl[i]);
            Info(g, r, false, info.ToArray());
            Note(g, r, "Rojo: lo que la superficie comparada deja por debajo de la referencia (desmonte); verde: por encima (terraplén).");
        }
    }
}
