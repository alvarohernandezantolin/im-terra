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
        // Vistas previas de la spec 064d: los marcos de Hojas de Cartografía sobre un eje de muestra (calculados con CartoSheets) y una sección de muestra
        // como la dibuja ITPERSECCION (ProfileSection.Drawing), con su marco y su texto.

        static readonly CultureInfo PsInv = CultureInfo.InvariantCulture;

        static void LonSheetsPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = (LonSheetsOptions)opt;
            var f = PaperFormats.ByName(PaperFormats.Defaults, o.Paper) ?? PaperFormats.ByName(PaperFormats.Defaults, "DIN-A3");
            double len = o.LengthPerSheet > 0 ? o.LengthPerSheet : CartoSheets.LengthPerSheet(f, o.HorizontalScale);
            double occ = o.Occupation > 0 ? o.Occupation : CartoSheets.Occupation(f);
            // Eje de muestra: unos 3,4 hojas de largo, con un quiebro
            double L = len * 3.4;
            var axis = AxisBuilder.FromVertices(new[] { 0.0, L * 0.45, L * 0.75 }, new[] { 0.0, L * 0.12, L * 0.45 }, null, 0, false);
            List<CartoSheet> sheets = null; string err = "";
            try { sheets = CartoSheets.Build(axis, 0, axis.EndPk, len, o.Before, o.After, occ, o.HorizontalScale); }
            catch (ArgumentException ex) { err = ex.Message; }
            var pts = new List<double[]>();
            for (double pk = 0; pk <= axis.EndPk; pk += axis.EndPk / 60) { var p = AxisQuery.PointAt(axis, pk); pts.Add(new[] { p.X, p.Y }); }
            var all = pts.Concat(sheets != null ? sheets.SelectMany(s => s.Corners) : Enumerable.Empty<double[]>()).ToList();
            double x0 = all.Min(q => q[0]), x1 = all.Max(q => q[0]), y0 = all.Min(q => q[1]), y1 = all.Max(q => q[1]);
            double k = Math.Min((r.Width - 40) / Math.Max(1e-9, x1 - x0), (r.Height - 140) / Math.Max(1e-9, y1 - y0));
            Func<double[], PointF> M = q => new PointF(r.Left + 20 + (float)((q[0] - x0) * k), r.Top + 30 + (float)((y1 - q[1]) * k));
            using (var pen = new Pen(Color.FromArgb(120, 200, 120), 2f)) g.DrawLines(pen, pts.Select(M).ToArray());
            if (sheets != null)
                using (var pen = new Pen(Color.White, 1.2f))
                    foreach (var s in sheets)
                    {
                        g.DrawPolygon(pen, s.Corners.Select(M).ToArray());
                        if (o.NumberHeight > 0)
                        {
                            var c = M(new[] { s.Corners.Average(q => q[0]), s.Corners.Average(q => q[1]) });
                            LdText(g, (s.Index + 1).ToString(PsInv), new PointF(c.X - 4, c.Y - 7), Color.Gold, 9f);
                        }
                    }
            Info(g, r, false,
                f.Name + " (" + f.Width.ToString("0.#", PsInv) + " × " + f.Height.ToString("0.#", PsInv) + " mm), 1:" + o.HorizontalScale.ToString("0.#", PsInv) + " / 1:" + o.VerticalScale.ToString("0.#", PsInv),
                len.ToString("0.###", PsInv) + " m de perfil por hoja; solapes " + o.Before.ToString("0.###", PsInv) + " y " + o.After.ToString("0.###", PsInv) + " m; ocupación " + occ.ToString("0.#", PsInv) + " mm",
                sheets == null ? err : sheets.Count + " hojas en el eje de muestra; capa " + (string.IsNullOrWhiteSpace(o.Layer) ? "actual" : o.Layer));
            Note(g, r, "Cada marco sigue la cuerda del eje entre el principio y el final de su tramo y lo alarga con los solapes, como el programa de referencia.");
        }

        static void LonSectionPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = (LonSectionOptions)opt;
            var terrain = new List<TraPoint>();
            for (double x = -18; x <= 18; x += 3) terrain.Add(new TraPoint { Offset = x, Elevation = 100.6 + x * 0.06 + Math.Sin(x / 4) * 0.4 });
            var p = ProjectProfile.FromSection(TypicalSection.Solera(), 120, 100.5, -2, -2, 0, 0, terrain);
            var a = AreaMeasure.Measure(p, new AreaOptions());
            var res = new ProfileSectionResult { Pk = 120, UsedPk = 120, ZAxis = 100.5, Profile = p, Cut = a.Cut, Fill = a.Fill };
            res.Text = "P.K.:120.000  Sd:" + a.Cut.ToString("0.000", PsInv) + "  St:" + a.Fill.ToString("0.000", PsInv);
            var dr = ProfileSection.Drawing(res, 0, 0, 4, o.Margin, o.TextHeight);
            var all = dr.Frame.Concat(new[] { dr.TextAt }).ToList();
            double x0 = all.Min(q => q[0]) - 2, x1 = all.Max(q => q[0]) + 2, y0 = all.Min(q => q[1]) - 2, y1 = all.Max(q => q[1]) + 2;
            double k = Math.Min((r.Width - 40) / (x1 - x0), (r.Height - 140) / (y1 - y0));
            Func<double[], PointF> M = q => new PointF(r.Left + 20 + (float)((q[0] - x0) * k), r.Top + 30 + (float)((y1 - q[1]) * k));
            // el perfil longitudinal de fondo y el punto designado
            using (var pen = new Pen(Color.FromArgb(70, 120, 200, 120), 1f)) g.DrawLine(pen, M(new[] { x0, 0.0 }), M(new[] { x1, 0.0 }));
            if (o.Terrain && dr.Terrain.Count > 1) using (var pen = new Pen(Color.FromArgb(120, 200, 120), 1.6f)) g.DrawLines(pen, dr.Terrain.Select(M).ToArray());
            if (o.Section && dr.Section.Count > 1) using (var pen = new Pen(Color.Gold, 2f)) g.DrawLines(pen, dr.Section.Select(M).ToArray());
            if (o.Frame) g.DrawPolygon(Pens.White, dr.Frame.Select(M).ToArray());
            if (o.Texts) { var t = M(dr.TextAt); LdText(g, res.Text, new PointF(t.X - 70, t.Y - 6), Color.White, 8f); }
            var c = M(new[] { 0.0, 0.0 }); g.FillEllipse(Brushes.Red, c.X - 3, c.Y - 3, 6, 6);
            Info(g, r, false, "Rasante del eje en el punto designado (rojo); horizontal 1:1 y vertical con la exageración del perfil",
                "Marco con " + o.Margin.ToString("0.##", PsInv) + " m de margen" + (o.AsBlock ? "; como bloque" : ""));
            Note(g, r, "Sd y St son las superficies de desmonte y terraplén, las mismas que da el Listado de Áreas (ITAREAS).");
        }
    }
}
