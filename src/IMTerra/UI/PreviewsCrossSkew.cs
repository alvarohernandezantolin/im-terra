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
        // Vista previa de ITTRAESVIADOS (spec 037a, RF-8): el eje en planta (horizontal, avance hacia la derecha) y los cortes de los grupos como segmentos
        // que pasan por el eje, girados el esviaje en sentido horario respecto de la normal izquierda (T0.2); en naranja los extremos de cada corte.

        static void CrossSkewPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as CrossSkewOptions ?? new CrossSkewOptions();
            List<SkewGroup> groups;
            string err = null;
            try { groups = SkewGroups.ParseText(o.Groups); } catch (FormatException ex) { groups = new List<SkewGroup>(); err = ex.Message; }
            if (!string.IsNullOrWhiteSpace(o.GroupsFile)) { groups = new List<SkewGroup>(); }
            if (groups.Count == 0 && string.IsNullOrWhiteSpace(o.GroupsFile) && err == null)
                groups.Add(new SkewGroup(0, 40, 20, 20)); // ejemplo mientras no haya grupos
            List<SkewCut> cuts = new List<SkewCut>();
            if (err == null && groups.Count > 0)
            {
                string v = SkewGroups.Validate(groups);
                if (v == null) cuts = SkewGroups.Expand(groups); else err = v;
            }
            bool sample = string.IsNullOrWhiteSpace(o.Groups) && string.IsNullOrWhiteSpace(o.GroupsFile);

            float cy = r.Top + 70 + (r.Height - 160) / 2f, x0 = r.Left + 24, x1 = r.Right - 24;
            double pkMin = cuts.Count > 0 ? cuts.Min(c => c.Pk) : 0, pkMax = cuts.Count > 0 ? cuts.Max(c => c.Pk) : 1;
            if (pkMax - pkMin < 1e-6) pkMax = pkMin + 1;
            double reach = Math.Max(5, Math.Max(o.Left, o.Right));
            float half = (r.Height - 160) / 2f - 6;
            float scale = (float)(half / reach);
            // para que los cortes no se salgan del cuadro en horizontal se limita la escala
            float width = x1 - x0 - 2 * half;
            using (var axis = new Pen(Color.FromArgb(110, 120, 130), 2f))
            using (var cutPen = new Pen(Color.FromArgb(0, 190, 210), 1.6f))
            using (var endBrush = new SolidBrush(Color.FromArgb(240, 150, 60)))
            using (var dot = new SolidBrush(Color.FromArgb(220, 230, 240)))
            {
                g.DrawLine(axis, x0, cy, x1, cy);
                foreach (var c in cuts)
                {
                    float x = x0 + half + (float)((c.Pk - pkMin) / (pkMax - pkMin) * Math.Max(10, width));
                    double th = c.Skew * Math.PI / 200.0; // gon → rad, sentido horario respecto de la normal izquierda
                    float sx = (float)Math.Sin(th), sy = (float)Math.Cos(th);
                    var left = new PointF(x + (float)o.Left * scale * sx, cy - (float)o.Left * scale * sy);
                    var right = new PointF(x - (float)o.Right * scale * sx, cy + (float)o.Right * scale * sy);
                    g.DrawLine(cutPen, left, right);
                    g.FillEllipse(endBrush, left.X - 2.5f, left.Y - 2.5f, 5, 5);
                    g.FillEllipse(endBrush, right.X - 2.5f, right.Y - 2.5f, 5, 5);
                    g.FillEllipse(dot, x - 3, cy - 3, 6, 6);
                }
            }
            var info = new List<string>();
            info.Add(cuts.Count + " cortes esviados" + (sample ? " (ejemplo)" : ""));
            info.Add("Longitud " + o.Left.ToString("0.##", CultureInfo.InvariantCulture) + " + " + o.Right.ToString("0.##", CultureInfo.InvariantCulture) + " m sobre la recta esviada");
            if (err != null) info.Add(err);
            Info(g, r, false, info.ToArray());
            Note(g, r, "Cada corte pasa por el eje y se gira el esviaje (gon) en sentido horario respecto de la normal; con 0 es normal al eje.");
        }
    }
}
