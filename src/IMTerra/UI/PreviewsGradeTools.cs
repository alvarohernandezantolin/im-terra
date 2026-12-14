using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de las órdenes de rasante de la spec 063: sobre el perfil de muestra de la 006c (terreno gris y rasante roja), lo que hace cada
        // una con los valores del cuadro, calculado con el mismo núcleo (GradeAnalysis, GradeCompare, GradeToLon, GradeAdapt, GradeAuto).

        /// <summary>Como el perfil de muestra de la 006c, pero con exageración vertical para que se vea la diferencia entre terreno y rasante.</summary>
        static PointF GtMap(Rectangle r, double pk, double z)
        {
            float w = r.Width - 50, h = r.Height - 150;
            double kx = w / 300.0, ky = h / 7.0;
            float ox = r.Left + 25, oy = r.Top + 60 + (float)(h * 0.5 + 100.8 * ky);
            return new PointF(ox + (float)(pk * kx), oy - (float)(z * ky));
        }

        static void GrLine(Graphics g, Rectangle r, GradeLine line, Color c, float w, bool dash = false)
        {
            List<double> pks, zs;
            GradeQuery.Sample(line, 1, out pks, out zs);
            if (pks.Count < 2) return;
            using (var pen = new Pen(c, w)) { if (dash) pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash; g.DrawLines(pen, Enumerable.Range(0, pks.Count).Select(i => GtMap(r, pks[i], zs[i])).ToArray()); }
        }

        static void GradeToolsPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            using (var pen = new Pen(Color.FromArgb(120, 130, 140), 1.2f))
                g.DrawLines(pen, Enumerable.Range(0, GrTerrainPk.Length).Select(i => GtMap(r, GrTerrainPk[i], GrTerrainZ[i])).ToArray());
            var line = GradeBuild.FromVertices(GrPk, GrZ, 2000, false, false);
            var ground = GradeAnalysis.Ground(GrTerrainPk, GrTerrainZ);
            var info = new List<string>(); string note = "";
            try
            {
                if (opt is GradeAnalyzeOptions a)
                {
                    GrLine(g, r, line, Color.FromArgb(235, 70, 70), 2f);
                    var pks = GradeAnalysis.PkList(new[] { 130.0 }, 0, 300, a.UseInterval ? Math.Max(a.Interval, 10) : 0, null);
                    var rows = GradeAnalysis.Rows(line, ground, pks, null);
                    using (var f = new Font("Segoe UI", 7.5f)) using (var br = new SolidBrush(Color.Gold))
                        foreach (var row in rows)
                        {
                            var p = GtMap(r, row.Pk, row.Elevation); var q = GtMap(r, row.Pk, row.Ground);
                            g.DrawLine(Pens.Gold, p, q);
                            if (rows.Count <= 12) g.DrawString(GrN(row.Red, 2), f, br, p.X - 10, Math.Min(p.Y, q.Y) - 13);
                        }
                    info.Add(rows.Count + " PK: cota de terreno, de rasante y roja (terreno − rasante) y pendiente");
                    note = "Los PK se añaden en el cuadro: sueltos, designados en el perfil, a intervalo o leídos de un fichero.";
                }
                else if (opt is GradeCompareCadOptions c)
                {
                    var b = GradeEdit.Move(line, 2, null, GrZ[2] + 1);
                    GrLine(g, r, line, Color.FromArgb(235, 70, 70), 2f);
                    GrLine(g, r, b, Color.FromArgb(80, 160, 240), 2f, true);
                    var rows = GradeCompare.Rows(line, b, new GradeCompareOptions { Start = 0, End = 300, Vertices = c.Vertices, Interval = c.UseInterval ? Math.Max(c.Interval, 5) : 0 });
                    foreach (var row in rows) { var p = GtMap(r, row.Pk, row.Z1); g.DrawLine(Pens.Gold, p.X, p.Y - 4, p.X, p.Y + 4); }
                    info.Add(rows.Count + " cortes; mayor diferencia " + GrN(rows.Max(x => Math.Abs(x.Diff)), 3) + " m");
                    note = "Rasante 1 (roja) frente a rasante 2 (azul): cota de cada una y diferencia 1 − 2.";
                }
                else if (opt is GradeToLonOptions l)
                {
                    GrLine(g, r, line, Color.FromArgb(235, 70, 70), 2f);
                    var pts = GradeToLon.Points(line, 0, 300, Math.Max(l.Interval, 5));
                    using (var br = new SolidBrush(Color.FromArgb(90, 200, 120))) using (var bs = new SolidBrush(Color.Gold))
                        foreach (var p in pts) { var q = GtMap(r, p.Pk, p.Elevation); g.FillEllipse(p.Code.Length > 0 ? bs : br, q.X - 2.5f, q.Y - 2.5f, 5, 5); }
                    info.Add(pts.Count + " puntos del .LON (V., T.E. y T.S. en amarillo)");
                    note = "La rasante pasa a ser un perfil longitudinal: un punto cada intervalo y los puntos singulares.";
                }
                else if (opt is GradeAdaptOptions ad)
                {
                    double p1 = ad.Designate ? 80 : Math.Max(0, Math.Min(ad.Pk1, 300)), p2 = ad.Designate ? 200 : Math.Max(0, Math.Min(ad.Pk2, 300));
                    GrLine(g, r, line, Color.FromArgb(160, 235, 70, 70), 1.5f, true);
                    if (p2 > p1)
                    {
                        var res = GradeAdapt.Adapt(line, GrTerrainPk, GrTerrainZ, p1, p2, null);
                        GrLine(g, r, res, Color.FromArgb(235, 70, 70), 2.2f);
                        info.Add("Entre PK " + GrN(p1, 0) + " y " + GrN(p2, 0) + " la rasante sigue el terreno: " + res.Vertices.Count + " vértices");
                    }
                    note = "Fuera del tramo se conservan los vértices y los acuerdos de la rasante.";
                }
                else if (opt is GradeAutoOptions au)
                {
                    var rep = GradeAuto.Run(GrTerrainPk, GrTerrainZ, new GradeAutoRequest { PkStart = 0, PkEnd = 300, ElevationStart = GrTerrainZ[0], ElevationEnd = GrTerrainZ[GrTerrainZ.Length - 1], MaxDifference = au.MaxDifference, MaxSlopePercent = au.MaxSlope, MinTangent = au.MinTangent });
                    GrLine(g, r, rep.Line, Color.FromArgb(235, 70, 70), 2.2f);
                    info.AddRange(rep.Summary().Split('\n').Take(3));
                    note = "Terreno simplificado con la diferencia máxima, pendientes limitadas y acuerdos de media tangente.";
                }
            }
            catch (ArgumentException ex) { info.Add(ex.Message); }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
