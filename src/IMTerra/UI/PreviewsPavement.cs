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
        // Vista previa de los comandos de firmes (spec 032b1, RF-9): la sección de capas de un P.K. de muestra calculada con el mismo código que la medición
        // (tres capas 0,20 / 0,22 / 0,25 con talud de firme 1,5 y peralte), con la superficie de cada capa; en la medición, el volumen del tramo de 5 m.

        static readonly Color[] LayerColors = { Color.FromArgb(70, 80, 90), Color.FromArgb(200, 150, 60), Color.FromArgb(150, 110, 70), Color.FromArgb(110, 140, 90) };

        /// <summary>Sección de muestra: dos carriles de 3,5 m y un arcén de 1 m por lado y tres capas en cada vector (0,67 m de firme).</summary>
        internal static TypicalSection PavementSample()
        {
            var s = new TypicalSection { FirmThickness = 0.67, FirmRatio = 1.5 };
            foreach (var side in new[] { s.Left, s.Right })
            {
                side.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
                side.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 1.0, SlopePercent = -4 });
                foreach (var v in side)
                {
                    v.Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.20));
                    v.Layers.Add(new PavementLayer("Gravacemento", "GC", 0.22));
                    v.Layers.Add(new PavementLayer("Suelocemento", "SC", 0.25));
                }
            }
            return s;
        }

        static void PavementPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var ps = PavementGeometry.Build(PavementSample(), 0, 0, -2, -2, 0, 0);
            var all = ps.Layers.SelectMany(l => l.Polygon).ToList();
            double xMin = all.Min(p => p[0]), xMax = all.Max(p => p[0]), zMin = all.Min(p => p[1]), zMax = all.Max(p => p[1]);
            float pad = 30, top = r.Top + 70, w = r.Width - 2 * pad, h = r.Height - 170;
            float sc = (float)Math.Min(w / (xMax - xMin), h / Math.Max(0.5, (zMax - zMin) * 6)); // exagera el eje vertical: las capas son delgadas
            float vs = sc * 6;
            Func<double[], PointF> pt = p => new PointF(r.Left + pad + (float)((p[0] - xMin) * sc), top + (float)((zMax - p[1]) * vs));
            foreach (var l in ps.Layers)
            {
                using (var br = new SolidBrush(Color.FromArgb(200, LayerColors[Math.Min(l.LayerIndex, LayerColors.Length - 1)])))
                using (var pen = new Pen(Color.FromArgb(220, 230, 240), 1f))
                {
                    var pts = l.Polygon.Select(pt).ToArray();
                    g.FillPolygon(br, pts);
                    g.DrawPolygon(pen, pts);
                }
            }
            var info = new List<string>();
            foreach (var grp in ps.Layers.GroupBy(l => l.Name))
                info.Add(grp.Key + ": " + grp.Sum(l => l.Area).ToString("0.000", CultureInfo.InvariantCulture) + " m²");
            if (opt is PavementMeasureCadOptions)
            {
                var o = (PavementMeasureCadOptions)opt;
                info.Add("Volumen de un tramo de 5 m: " + (ps.Layers.Sum(l => l.Area) * 5).ToString("0.0", CultureInfo.InvariantCulture) + " m³");
                info.Add("Intervalo " + o.Interval.ToString("0.##", CultureInfo.InvariantCulture) + " m, " + (o.IncludeVerges ? "con" : "sin") + " bermas");
            }
            if (opt is PavementMedicionesOptions)
            {
                var o = (PavementMedicionesOptions)opt;
                var m = PavementMediciones.Build(new List<double> { 0, 5, 10 }, pk => PavementMediciones.Section(PavementSample(), pk, 0, -2, -2, 0, 0));
                info.Clear();
                info.Add("Tramo de 5 m de la sección de muestra:");
                info.Add("S.CALZADA " + m.Rows[0].Tramo[4].ToString("0.000", CultureInfo.InvariantCulture) + " m²  (carriles 7 m × 5 m)");
                info.Add("S.ARCÉN I./D. " + m.Rows[0].Tramo[5].ToString("0.000", CultureInfo.InvariantCulture) + " m² cada uno");
                info.Add("L.B.E.I./D. " + m.Rows[0].Tramo[2].ToString("0.000", CultureInfo.InvariantCulture) + " m (carril–arcén)");
                info.Add("VOL.FIRME " + m.Rows[0].Tramo[7].ToString("0.000", CultureInfo.InvariantCulture) + " m³ (suma de capas)");
                info.Add("Intervalo " + o.Interval.ToString("0.##", CultureInfo.InvariantCulture) + " m" + (o.Singular ? " y singulares" : ""));
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, "Cada capa sigue a su vector (carril, arcén) y se prolonga en el borde con el talud del firme; la superficie por la fórmula del polígono.");
        }
    }
}
