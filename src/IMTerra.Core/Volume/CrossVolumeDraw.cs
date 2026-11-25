using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Dibujo de la cubicación por perfiles (spec 036, RF-10): una matriz con el perfil inicial y el final superpuestos y las superficies de desmonte y terraplén rellenas
    /// por cada P.K. cubicado, con su rótulo. Usa la disposición de la 034b (<see cref="CrossLayout"/>) y devuelve un <see cref="DrawPlan"/> que escribe el CAD.
    /// </summary>
    public static class CrossVolumeDraw
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const double AxisBelowTop = 35;

        public static DrawPlan Build(TraDocument initial, TraDocument final, CrossVolumeResult result, CrossVolumeOptions o, XYZ origin, string prefix = "CUBIC", double textHeight = 1.5)
        {
            var plan = new DrawPlan();
            var pks = new HashSet<double>(result.Rows.Select(r => Math.Round(r.Pk, 3)));
            var doc = new TraDocument();
            foreach (var p in initial.Profiles) if (pks.Contains(Math.Round(p.Pk, 3))) doc.Profiles.Add(p);
            if (doc.Profiles.Count == 0) return plan;
            var lo = new CrossDrawOptions { TextHeight = textHeight };
            var layout = CrossLayout.Build(doc, lo, origin);
            string lIni = prefix + "-INICIAL", lFin = prefix + "-FINAL", lCut = prefix + "-DESMONTE", lFill = prefix + "-TERRAPLEN", lEje = prefix + "-EJE", lTxt = prefix + "-TEXTO";
            foreach (var c in layout.Cells)
            {
                var fp = final.Profiles.FirstOrDefault(p => Math.Abs(p.Pk - c.Profile.Pk) <= 1e-3);
                var row = result.Rows.FirstOrDefault(r => Math.Abs(r.Pk - c.Profile.Pk) <= 1e-3);
                if (fp == null || row == null) continue;
                int start = plan.Items.Count;
                var ip = c.Profile.Points.OrderBy(t => t.Offset).ToList();
                double zRef = CrossDrawer.ElevationAt(ip, 0);
                double y0 = c.Top - AxisBelowTop;
                Func<double, double, XYZ> map = (x, z) => new XYZ(c.AxisX + x, y0 + (z - zRef), 0);
                plan.Add(DrawPrim.Polyline(lIni, ip.Select(t => map(t.Offset, t.Elevation)), false, 8));
                plan.Add(DrawPrim.Polyline(lFin, fp.Points.OrderBy(t => t.Offset).Select(t => map(t.Offset, t.Elevation)), false, 7));
                plan.Add(DrawPrim.Line(lEje, map(0, zRef - 5), map(0, zRef + 5), 8));
                double[] lim = o.Limits != null ? o.Limits(c.Profile.Pk) : null;
                foreach (var poly in CrossVolumeSection.Polygons(c.Profile.Points, fp.Points, o, lim))
                    plan.Add(DrawPrim.Polyline(poly.Item1 ? lFill : lCut, poly.Item2.Select(q => map(q[0], q[1])), true, poly.Item1 ? 3 : 1));
                string txt = "P.K.= " + row.Pk.ToString("0.000", Inv) + "  Des=" + row.SupCut.ToString("0.00", Inv) + "  Ter=" + row.SupFill.ToString("0.00", Inv);
                plan.Add(DrawPrim.TextAt(lTxt, txt, new XYZ(c.AxisX, c.Top - 3 * textHeight, 0), new XYZ(c.AxisX, c.Top - 3 * textHeight, 0), textHeight, 0, 1, 0, "Standard", 7));
                for (int q = start; q < plan.Items.Count; q++) plan.Items[q].ProfileNumber = c.Number;
            }
            return plan;
        }
    }
}
