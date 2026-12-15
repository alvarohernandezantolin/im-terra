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
        // Vista previa de los comandos que crean transversales (spec 034c): un esquema de cada conversión con los parámetros elegidos.

        static readonly CultureInfo CcInv = CultureInfo.InvariantCulture;

        static string Nn(double v) { return v.ToString("0.##", CcInv); }

        /// <summary>Dibuja varios cortes en el recuadro de la vista previa; el primero en cian y el resto en los colores dados.</summary>
        static void DrawProfiles(Graphics g, Rectangle r, IList<TraProfile> profs, IList<Color> colors, bool markers)
        {
            var all = profs.SelectMany(p => p.Points).ToList();
            if (all.Count == 0) return;
            double x0 = all.Min(t => t.Offset), x1 = all.Max(t => t.Offset), z0 = all.Min(t => t.Elevation), z1 = all.Max(t => t.Elevation);
            if (x1 - x0 < 1) x1 = x0 + 1; if (z1 - z0 < 0.5) z1 = z0 + 0.5;
            float w = r.Width - 40, h = r.Height - 170;
            Func<double, double, PointF> map = (x, z) => new PointF(r.Left + 20 + (float)((x - x0) / (x1 - x0) * w), r.Top + 70 + (float)(h - (z - z0) / (z1 - z0) * h));
            using (var axis = new Pen(Color.FromArgb(90, 100, 110), 1f))
            {
                g.DrawLine(axis, map(0, z0), map(0, z1));
                for (int i = 0; i < profs.Count; i++)
                {
                    var pts = profs[i].Points.OrderBy(t => t.Offset).ToList();
                    if (pts.Count < 2) continue;
                    using (var line = new Pen(colors[i % colors.Count], 2f))
                        g.DrawLines(line, pts.Select(t => map(t.Offset, t.Elevation)).ToArray());
                    if (markers)
                        using (var dot = new SolidBrush(colors[i % colors.Count]))
                            foreach (var t in pts) { var q = map(t.Offset, t.Elevation); g.FillEllipse(dot, q.X - 3, q.Y - 3, 6, 6); }
                }
            }
        }

        static readonly Color CcCyan = Color.FromArgb(0, 190, 210), CcOrange = Color.FromArgb(240, 150, 60), CcGrey = Color.FromArgb(150, 160, 170), CcGreen = Color.FromArgb(110, 200, 120);

        static TraProfile Make(double pk, params double[] dz)
        {
            var p = new TraProfile { Pk = pk };
            for (int i = 0; i < dz.Length; i += 2) p.Points.Add(new TraPoint { Offset = dz[i], Elevation = dz[i + 1], Layer = RefProgram.Code });
            return p;
        }

        static void CrossConvertPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            string note = ""; var info = new List<string>();
            var lon = opt as CrossConvLonOptions;
            if (lon != null)
            {
                var l = new LonDocument(); l.Points.Add(new LonPoint { Pk = 0, Elevation = 100 }); l.Points.Add(new LonPoint { Pk = 20, Elevation = 101 });
                var o = new LonConvOptions { PkInterval = 0, VertexInterval = Math.Max(lon.VertexInterval, 0.5), LeftWidth = Math.Max(lon.LeftWidth, 1), RightWidth = Math.Max(lon.RightWidth, 1), LeftSlope = lon.LeftSlope, RightSlope = lon.RightSlope, Singular = true };
                try
                {
                    var doc = CrossFromLon.Convert(l, o);
                    DrawProfiles(g, r, new[] { doc.Profiles[0] }, new[] { CcCyan }, true);
                    info.Add("Corte del P.K. 0: " + doc.Profiles[0].Points.Count + " vértices, eje con código Eje");
                }
                catch (ArgumentException) { }
                info.Add("Anchuras " + Nn(lon.LeftWidth) + " + " + Nn(lon.RightWidth) + " m; pendientes " + Nn(lon.LeftSlope) + " % y " + Nn(lon.RightSlope) + " %");
                note = "Longitudinal: un corte por P.K. del intervalo" + (lon.Singular ? " y por cada vértice del .LON" : "") + "; la cota sube o baja con la pendiente hacia fuera del eje.";
            }
            var pun = opt as CrossConvPointsOptions;
            if (pun != null)
            {
                float cx = r.Left + r.Width / 2, y0 = r.Top + 80, y1 = r.Bottom - 120;
                using (var axis = new Pen(CcGrey, 2f)) g.DrawLine(axis, r.Left + 20, (y0 + y1) / 2, r.Right - 20, (y0 + y1) / 2);
                float half = (float)Math.Min(60, 6 * Math.Max(pun.Strip, 0.5));
                using (var strip = new SolidBrush(Color.FromArgb(40, 0, 190, 210))) g.FillRectangle(strip, cx - half, y0, 2 * half, y1 - y0);
                using (var cut = new Pen(CcCyan, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) g.DrawLine(cut, cx, y0, cx, y1);
                var rnd = new Random(3);
                using (var inB = new SolidBrush(CcOrange)) using (var outB = new SolidBrush(CcGrey))
                    for (int i = 0; i < 40; i++)
                    {
                        float x = r.Left + 25 + (float)rnd.NextDouble() * (r.Width - 50), y = y0 + (float)rnd.NextDouble() * (y1 - y0);
                        bool inside = Math.Abs(x - cx) <= half;
                        g.FillEllipse(inside ? inB : outB, x - 3, y - 3, 6, 6);
                    }
                info.Add("Anchura " + Nn(pun.Width) + " m a cada lado; franja " + Nn(pun.Strip) + " m a cada lado de la perpendicular");
                note = "Puntos: un vértice por cada punto (naranja) a menos de la franja de la perpendicular del corte y de la anchura; código «código,número».";
            }
            var sec = opt as CrossConvSectionOptions;
            if (sec != null)
            {
                var ter = new TraDocument(); ter.Profiles.Add(Make(0, -12, 3, -6, 2, 0, 2.5, 6, 3.6, 12, 5));
                try
                {
                    var o = new SimpleSectionOptions { AxisElevation = sec.AxisElevation != 0 ? sec.AxisElevation : 3, LeftCant = sec.LeftCant, RightCant = sec.RightCant, LeftPlatform = Math.Max(sec.LeftPlatform, 0.5), RightPlatform = Math.Max(sec.RightPlatform, 0.5), CutSlope = sec.CutSlope, FillSlope = sec.FillSlope };
                    var res = CrossSimpleSection.Build(ter, o);
                    DrawProfiles(g, r, new[] { ter.Profiles[0], res.Profiles[0] }, new[] { CcGrey, CcCyan }, true);
                    info.Add("Vértices: talud, borde, eje, borde, talud (códigos 119/139, 80, 0)");
                }
                catch (ArgumentException) { }
                info.Add("Taludes: desmonte " + Nn(sec.CutSlope) + ", terraplén " + Nn(sec.FillSlope));
                note = "Sección sencilla: la plataforma con su peralte y los taludes que cortan el terreno (gris) en cada P.K. del terreno.";
            }
            var itp = opt as CrossInterpolateCadOptions;
            if (itp != null)
            {
                var a = Make(0, -4, 10, -1, 9.6, 0, 9.5, 2, 9.9, 5, 10.8);
                var b = Make(10, -3, 12, -1, 11.2, 0, 11, 3, 11.8, 6, 12.9);
                var mid = CrossInterpolate.Between(a, b, 5, "Interpolado");
                DrawProfiles(g, r, new[] { a, mid, b }, new[] { CcGrey, CcOrange, CcCyan }, false);
                info.Add("Corte nuevo en naranja: " + mid.Points.Count + " vértices (los de los dos vecinos y sus cruces)");
                note = "Interpolar: cota media ponderada por el P.K. de los dos cortes vecinos a cada distancia; código «" + itp.Code + "».";
            }
            var pl = opt as CrossConvPlanOptions;
            if (pl != null)
            {
                float y0 = r.Top + 90, y1 = r.Bottom - 130, xm = r.Left + 20;
                using (var axis = new Pen(CcGrey, 3f)) g.DrawLine(axis, r.Left + 20, (y0 + y1) / 2, r.Right - 20, (y0 + y1) / 2);
                float ym = (y0 + y1) / 2;
                using (var l1 = new Pen(CcCyan, 2f)) using (var l2 = new Pen(pl.Skewed ? CcOrange : CcCyan, 2f))
                {
                    g.DrawLine(l1, r.Left + r.Width * 0.3f, y0, r.Left + r.Width * 0.3f, y1);
                    g.DrawLine(l2, r.Left + r.Width * 0.55f, y0, r.Left + r.Width * 0.75f, y1);
                    g.DrawLine(l1, r.Left + r.Width * 0.85f, y0, r.Left + r.Width * 0.85f, y1);
                }
                info.Add("P.K. " + (pl.RoundPk ? "redondeado a 0,5" : "exacto") + (pl.Skewed ? "; esviados a más de " + Nn(pl.SkewTolerance) + "° marcados" : ""));
                note = "Planta: cada línea que cruza el eje es un corte; los vértices son los de la superficie bajo la línea y la distancia se mide a lo largo de ella.";
            }
            var dib = opt as CrossConvDrawingOptions;
            if (dib != null)
            {
                var p = Make(0, -6, 3, -3, 2.4, 0, 2, 3, 2.8, 6, 3.6);
                DrawProfiles(g, r, new[] { p }, new[] { CcCyan }, true);
                info.Add(dib.Source == OrigenPerfilesDibujados.Vinculo ? "Matriz vinculada: distancia = x − eje, cota = cota del eje + (y − y del eje) / exageración" : "Por capas: terreno «" + dib.TerrainLayer + "», textos «" + dib.PkPrefix + "» y «" + dib.ZPrefix + "», eje «" + dib.AxisLayer + "»");
                note = dib.Source == OrigenPerfilesDibujados.Vinculo ? "Perfiles dibujados: se lee el terreno de cada perfil de la matriz, aunque se haya retocado." : "Perfiles de otro software: cada polilínea de terreno con su texto de P.K., su texto de cota y su línea de eje; factor vertical " + Nn(dib.VerticalFactor) + ".";
            }
            if (opt is CrossManualOptions)
            {
                using (var f = new Font("Consolas", 10f)) using (var br = new SolidBrush(Color.FromArgb(220, 230, 240)))
                {
                    string[] rows = { "  P.K.     Distancia   Cota     Código", "  10.000    -3.000   100.500   AB", "  10.000     0.000   100.100   Eje", "  10.000     4.000    99.800   AB" };
                    for (int i = 0; i < rows.Length; i++) g.DrawString(rows[i], f, br, r.Left + 16, r.Top + 80 + i * 22);
                }
                info.Add("Intro añade el vértice; el P.K. se conserva");
                note = "Entrada manual: una ventana con la tabla de vértices (inserción o sustitución, pedir códigos, borrar); se guarda al aceptar.";
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
