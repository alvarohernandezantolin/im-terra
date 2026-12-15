using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de las órdenes de longitudinales de la spec 064a: sobre el terreno de muestra de la 063 (GrTerrainPk/GrTerrainZ), lo que hace cada
        // una con los valores del cuadro, calculado con el mismo núcleo (LonEdit, LonCompare, LonFromTra, LonRegression, LonFromDrawing).

        static LonDocument LtSample(double dz = 0, int step = 1)
        {
            var d = new LonDocument();
            for (int i = 0; i < GrTerrainPk.Length; i += step) d.Points.Add(new LonPoint { Pk = GrTerrainPk[i], Elevation = GrTerrainZ[i] + dz, Comment = RefProgram.Code });
            return d;
        }

        static void LtDraw(Graphics g, Rectangle r, IList<LonPoint> pts, Color c, float w, bool dash = false, bool marks = false)
        {
            if (pts.Count == 0) return;
            var p = pts.Select(q => GtMap(r, Math.Max(-20, Math.Min(320, q.Pk)), Math.Max(96, Math.Min(106, q.Elevation)))).ToArray();
            using (var pen = new Pen(c, w)) { if (dash) pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash; if (p.Length > 1) g.DrawLines(pen, p); }
            if (marks) using (var b = new SolidBrush(c)) foreach (var q in p) g.FillEllipse(b, q.X - 2.5f, q.Y - 2.5f, 5, 5);
        }

        static List<LonPoint> LtSection()
        {
            // Corte de muestra: desplazamiento −12…12, cota alrededor de 101
            double[] off = { -12, -8, -4, -1.5, 0, 2, 5, 9, 12 }, z = { 102.4, 101.8, 101.2, 100.9, 100.8, 100.9, 101.6, 102.6, 103.1 };
            return off.Select((o, i) => new LonPoint { Pk = o, Elevation = z[i] }).ToList();
        }

        static PointF LtSecMap(Rectangle r, double off, double z)
        {
            float w = r.Width - 60, h = r.Height - 160;
            return new PointF(r.Left + 30 + (float)((off + 14) / 28 * w), r.Top + 70 + (float)((104 - z) / 4.5 * h));
        }

        static void LonToolsPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var info = new List<string>(); string note = "";
            var gray = Color.FromArgb(120, 130, 140); var red = Color.FromArgb(235, 70, 70); var blue = Color.FromArgb(80, 160, 240);
            try
            {
                if (opt is LonEditOptions e)
                {
                    var a = LtSample();
                    LtDraw(g, r, a.Points, gray, 1.2f, false, true);
                    LonDocument b = e.Operation == OperacionLon.Invertir ? LonEdit.Invert(a)
                        : e.Operation == OperacionLon.DesplazarCotas ? LonEdit.ShiftElevation(a, Math.Max(-3, Math.Min(3, e.Value)))
                        : LonEdit.ShiftPk(a, e.Value);
                    if (e.Operation == OperacionLon.DesplazarPk)
                    {
                        // El perfil no se mueve en el dibujo: cambian sus PK
                        LtDraw(g, r, a.Points, red, 2f, false, true);
                        using (var f = new Font("Segoe UI", 7.5f)) using (var br = new SolidBrush(Color.Gold))
                            for (int i = 0; i < a.Points.Count; i += 2) { var q = GtMap(r, a.Points[i].Pk, a.Points[i].Elevation); g.DrawString(GrN(b.Points[i].Pk, 1), f, br, q.X - 10, q.Y + 6); }
                        info.Add("PK " + GrN(a.Points[0].Pk, 1) + "…" + GrN(a.Points.Last().Pk, 1) + " → " + GrN(b.Points[0].Pk, 1) + "…" + GrN(b.Points.Last().Pk, 1));
                    }
                    else
                    {
                        LtDraw(g, r, b.Points, red, 2f, false, true);
                        info.Add(e.Operation == OperacionLon.Invertir ? "Perfil recorrido al revés: d' = primera + última − d" : "Cotas " + (e.Value >= 0 ? "+" : "") + GrN(e.Value, 3) + " m");
                    }
                    info.Add(string.IsNullOrWhiteSpace(e.TargetFile) ? "Se reescribe el .LON y queda una copia .BAK" : "Se escribe en " + System.IO.Path.GetFileName(e.TargetFile));
                    note = "Gris: perfil original; rojo: resultado. Se conservan la cabecera y los códigos.";
                }
                else if (opt is LonMergeOptions)
                {
                    var a = LtSample(0, 2); var b = new LonDocument();
                    foreach (double pk in new[] { 20.0, 100, 150, 230, 290 }) b.Points.Add(new LonPoint { Pk = pk, Elevation = LonCompare.ElevationAt(LtSample().Points, pk) + 0.6 });
                    var m = LonEdit.Merge(a, b);
                    LtDraw(g, r, m.Points, Color.FromArgb(90, 200, 120), 2f);
                    LtDraw(g, r, a.Points, gray, 1f, false, true);
                    LtDraw(g, r, b.Points, blue, 1f, true, true);
                    info.Add(a.Points.Count + " + " + b.Points.Count + " = " + m.Points.Count + " vértices, ordenados por PK");
                    note = "Gris: primer perfil; azul: segundo; verde: resultado. Los PK repetidos se conservan.";
                }
                else if (opt is LonMergeTraOptions)
                {
                    var a = LtSample(0, 2);
                    LtDraw(g, r, a.Points, gray, 1.2f, false, true);
                    var tra = new TraDocument();
                    foreach (double pk in new[] { 0.0, 40, 60, 80 }) { var p = new TraProfile { Pk = pk }; p.Points.Add(new TraPoint { Offset = -5, Elevation = 100 }); p.Points.Add(new TraPoint { Offset = 0, Elevation = LonCompare.ElevationAt(LtSample().Points, pk) - 0.8, Layer = "EJE" }); p.Points.Add(new TraPoint { Offset = 5, Elevation = 100 }); tra.Profiles.Add(p); }
                    int rep, add;
                    var m = LonEdit.MergeTra(a, tra, null, out rep, out add);
                    LtDraw(g, r, m.Points, red, 2f);
                    using (var b = new SolidBrush(Color.Gold)) foreach (var p in tra.Profiles) { var q = GtMap(r, p.Pk, p.Points[1].Elevation); g.FillEllipse(b, q.X - 3, q.Y - 3, 6, 6); }
                    info.Add(rep + " vértices sustituidos y " + add + " añadidos con la cota del eje del .TRA (amarillo)");
                    info.Add(string.IsNullOrWhiteSpace(((LonMergeTraOptions)opt).TargetFile) ? "Se reescribe el .LON y queda una copia .BAK" : "Se escribe en otro fichero");
                    note = "En cada PK del .TRA, la cota y el código del vértice del eje sustituyen o se añaden; el resto del perfil se queda.";
                }
                else if (opt is LonCompareCadOptions c)
                {
                    var a = LtSample(); var b = LtSample(0.7, 2);
                    LtDraw(g, r, a.Points, red, 2f);
                    LtDraw(g, r, b.Points, blue, 2f, true);
                    var rows = LonCompare.Rows(a, b, new GradeCompareOptions { Start = 0, End = 300, Vertices = c.Vertices, Interval = c.UseInterval ? Math.Max(c.Interval, 5) : 0 });
                    foreach (var row in rows) { var p = GtMap(r, row.Pk, row.Z1); g.DrawLine(Pens.Gold, p.X, p.Y - 4, p.X, p.Y + 4); }
                    info.Add(rows.Count + " cortes; diferencia 1 − 2 de " + GrN(rows.Min(x => x.Diff), 3) + " a " + GrN(rows.Max(x => x.Diff), 3) + " m");
                    note = "Perfil 1 (rojo) frente a perfil 2 (azul): cota de cada uno y diferencia en los vértices, a intervalo y en los PK dados.";
                }
                else if (opt is LonFromTraOptions || opt is LonPkTraOptions)
                {
                    var sec = LtSection();
                    using (var pen = new Pen(gray, 1.5f)) g.DrawLines(pen, sec.Select(s => LtSecMap(r, s.Pk, s.Elevation)).ToArray());
                    var ax0 = LtSecMap(r, 0, 104); var ax1 = LtSecMap(r, 0, 99.5);
                    using (var pen = new Pen(Color.FromArgb(150, 165, 180), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) g.DrawLine(pen, ax0, ax1);
                    if (opt is LonFromTraOptions t)
                    {
                        var prof = new TraProfile(); foreach (var s in sec) prof.Points.Add(new TraPoint { Offset = s.Pk, Elevation = s.Elevation });
                        double z = LonEdit.SectionElevation(prof, t.Offset);
                        if (double.IsNaN(z)) info.Add("La distancia " + GrN(t.Offset, 3) + " cae fuera del corte: ese PK se omite");
                        else { var q = LtSecMap(r, t.Offset, z); using (var b = new SolidBrush(Color.Gold)) g.FillEllipse(b, q.X - 4, q.Y - 4, 8, 8); info.Add("Distancia a eje " + GrN(t.Offset, 3) + " m → cota " + GrN(z, 3) + " en este corte"); }
                        note = "Un vértice por corte del .TRA: su PK y la cota a la distancia pedida (interpolada).";
                    }
                    else
                    {
                        double d0 = sec[0].Pk;
                        using (var f = new Font("Segoe UI", 7.5f)) using (var br = new SolidBrush(Color.Gold))
                            foreach (var s in sec) { var q = LtSecMap(r, s.Pk, s.Elevation); g.FillEllipse(br, q.X - 2.5f, q.Y - 2.5f, 5, 5); g.DrawString(GrN(s.Pk - d0, 1), f, br, q.X - 8, q.Y + 5); }
                        info.Add("PK " + GrN(((LonPkTraOptions)opt).Pk, 3) + ": el corte pasa a perfil, distancia = desplazamiento − primero");
                        note = "El corte del PK pedido como perfil longitudinal, con sus cotas y códigos.";
                    }
                }
                else if (opt is LonRegressionCadOptions rg)
                {
                    // Planta: eje horizontal, franja a cada lado y puntos dentro (verdes) y fuera (grises)
                    float w = r.Width - 60, h = r.Height - 170, x0 = r.Left + 30, yc = r.Top + 60 + h / 2;
                    double half = 10; float ky = h / 2 / (float)half;
                    float band = (float)Math.Min(rg.Band, half) * ky;
                    using (var b = new SolidBrush(Color.FromArgb(40, 90, 200, 120))) g.FillRectangle(b, x0, yc - band, w, 2 * band);
                    using (var pen = new Pen(Color.FromArgb(235, 70, 70), 2f)) g.DrawLine(pen, x0, yc, x0 + w, yc);
                    var rnd = new Random(7); int inside = 0, outside = 0;
                    for (int i = 0; i < 30; i++)
                    {
                        double pk = i * 10 + rnd.NextDouble() * 6, off = (rnd.NextDouble() - 0.5) * 2 * half * 0.9;
                        bool inn = Math.Abs(off) <= rg.Band;
                        if (inn) inside++; else outside++;
                        float px = x0 + (float)(pk / 300 * w), py = yc - (float)off * ky;
                        using (var b = new SolidBrush(inn ? Color.FromArgb(90, 200, 120) : Color.FromArgb(110, 120, 130))) g.FillEllipse(b, px - 3, py - 3, 6, 6);
                    }
                    info.Add("Franja ±" + GrN(rg.Band, 3) + " m: " + inside + " puntos dentro, " + outside + " fuera");
                    info.Add((rg.Extremes ? "Extremos extrapolados" : "Sin extremos") + "; cota 0: " + (rg.InterpolateZero ? "interpolada" : "se quita") + "; código: " + (rg.Code == CodigoRegresion.CodigoDelPunto ? "del punto" : "número"));
                    note = "Cada punto de la franja se proyecta sobre el eje y conserva su cota; en un PK repetido se queda el primero.";
                }
                else if (opt is LonFromDrawingOptions d)
                {
                    var poly = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(10.244, 5.647, 0), new XYZ(20.226, 1.313, 0) };
                    var pts = LonFromDrawing.FromPolyline(poly, d.Pk0, d.Z0, Math.Max(1, d.ScaleH), Math.Max(1, d.ScaleV), double.NaN, double.NaN);
                    float w = r.Width - 80, h = r.Height - 180;
                    var scr = poly.Select(p => new PointF(r.Left + 40 + (float)(p.X / 22 * w), r.Top + 70 + h - (float)(p.Y / 7 * h))).ToArray();
                    using (var pen = new Pen(Color.FromArgb(80, 160, 240), 2f)) g.DrawLines(pen, scr);
                    using (var f = new Font("Segoe UI", 7.5f)) using (var br = new SolidBrush(Color.Gold))
                        for (int i = 0; i < scr.Length; i++) { g.FillEllipse(br, scr[i].X - 3, scr[i].Y - 3, 6, 6); g.DrawString(GrN(pts[i].Pk, 3) + " / " + GrN(pts[i].Elevation, 3), f, br, scr[i].X - 20, scr[i].Y - 16); }
                    info.Add("PK = " + GrN(d.Pk0, 3) + " + Δx·" + GrN(d.ScaleH, 0) + "/1000; cota = " + GrN(d.Z0, 3) + " + Δy·" + GrN(d.ScaleV, 0) + "/1000");
                    info.Add(d.Start == 0 && d.End == 0 ? "Todo el perfil" : "Solo los vértices entre los PK " + GrN(d.Start, 3) + " y " + GrN(d.End, 3));
                    note = "Polilínea suelta: PK y cota desde su primer vértice con las escalas. Un perfil de IM-Terra usa su propio marco.";
                }
            }
            catch (ArgumentException ex) { info.Add(ex.Message); }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
