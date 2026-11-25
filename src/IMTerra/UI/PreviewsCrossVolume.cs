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
        // Vista previa de la cubicación por perfiles (spec 036): un corte de ejemplo con el perfil inicial, el final y las superficies que resultan de las opciones.

        static void CrossVolumePreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = (CrossVolumeCadOptions)opt;
            var info = new List<string>();
            var ini = new List<TraPoint>(); var fin = new List<TraPoint>();
            foreach (double x in new[] { -14.0, -7, 0, 7, 14 }) ini.Add(new TraPoint { Offset = x, Elevation = 100 + 0.04 * x });
            foreach (double x in new[] { -8.0, -3, 0, 3, 8 }) fin.Add(new TraPoint { Offset = x, Elevation = 99 + 0.3 * (x * x) / 8 - (x > 0 ? 0.6 : 0) });
            CrossVolumeArea area = null; List<Tuple<bool, List<double[]>>> polys = null;
            try
            {
                var core = o.ToCore();
                area = CrossVolumeSection.Compute(ini, fin, core);
                polys = CrossVolumeSection.Polygons(ini, fin, core);
            }
            catch (FormatException) { }
            double x0 = -16, x1 = 16, z0 = 96.5, z1 = 102;
            float w = r.Width - 40, h = r.Height - 190;
            Func<double, double, PointF> map = (x, z) => new PointF(r.Left + 20 + (float)((x - x0) / (x1 - x0) * w), r.Top + 70 + (float)(h - (z - z0) / (z1 - z0) * h));
            if (polys != null)
                foreach (var p in polys)
                    using (var br = new SolidBrush(p.Item1 ? Color.FromArgb(120, 110, 200, 120) : Color.FromArgb(120, 240, 90, 80)))
                        g.FillPolygon(br, p.Item2.Select(q => map(q[0], q[1] + (o.VegThickness > 0 ? 0 : 0))).ToArray());
            using (var pen = new Pen(Color.FromArgb(150, 160, 170), 2f)) g.DrawLines(pen, ini.Select(t => map(t.Offset, t.Elevation - o.VegThickness)).ToArray());
            using (var pen = new Pen(Color.FromArgb(0, 190, 210), 2f)) g.DrawLines(pen, fin.Select(t => map(t.Offset, t.Elevation)).ToArray());
            using (var pen = new Pen(Color.FromArgb(90, 100, 110), 1f)) g.DrawLine(pen, map(0, z0), map(0, z1));
            var inv = CultureInfo.InvariantCulture;
            if (area != null) info.Add("Corte de ejemplo: desmonte " + (area.Cut * o.CutFactor).ToString("0.00", inv) + " m², terraplén " + (area.Fill * o.FillFactor).ToString("0.00", inv) + " m²");
            info.Add((o.Method == MetodoCubPerfiles.Prismatoides ? "Prismatoides" : "Áreas medias") + "; superficie mínima " + o.MinArea.ToString("0.##", inv) + " m² por tramo");
            info.Add(o.VerticalSlopes ? "Taludes verticales" : "Taludes " + o.CutSlope.ToString("0.###", inv) + " (desmonte) y " + o.FillSlope.ToString("0.###", inv) + " (terraplén)");
            Info(g, r, false, info.ToArray());
            Note(g, r, "Cubicación por perfiles: la superficie entre el terreno inicial (gris) y el final (cian) por cada P.K. común, en desmonte (rojo) o terraplén (verde); los volúmenes se acumulan por P.K." + (o.Curvature ? " Con corrección por curvatura aproximada (Pappus)." : ""));
        }
    }
}
