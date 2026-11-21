using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using IMTerra.Cad;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        /// <summary>
        /// Dibujo por códigos (spec 010): un mini levantamiento con inicio y fin de línea, un cierre, un arco, dos líneas con prefijo y un
        /// símbolo, dibujado con el mismo constructor de líneas del núcleo y las opciones elegidas (sufijos, prefijos, arcos, escala).
        /// </summary>
        static void CodesPreview(Graphics g, Rectangle r, CodeOptions o)
        {
            Prepare(g, r);
            var sfx = o.ToSuffixes();
            string I = Pick(o.SuffixStart, "I"), F = Pick(o.SuffixEnd, "F"), C = Pick(o.SuffixClose, "C");
            string CI = Pick(o.SuffixArcStart, "CI"), CC = Pick(o.SuffixArcMid, "CC"), CF = Pick(o.SuffixArcEnd, "CF");

            // (x, y, código) en metros; el eje Y sube
            var raw = new[]
            {
                new object[] { 5.0, 55.0, "BT " + I }, new object[] { 20.0, 47.0, "BT" }, new object[] { 35.0, 55.0, "BT" }, new object[] { 50.0, 47.0, "BT " + F }, new object[] { 60.0, 55.0, "BT" },
                new object[] { 72.0, 55.0, "CT " + I }, new object[] { 95.0, 55.0, "CT" }, new object[] { 95.0, 40.0, "CT" }, new object[] { 72.0, 40.0, "CT " + C },
                new object[] { 5.0, 30.0, "EXP " + I }, new object[] { 25.0, 30.0, "EXP " + CI }, new object[] { 31.0, 36.0, "EXP " + CC }, new object[] { 25.0, 42.0, "EXP " + CF }, new object[] { 5.0, 42.0, "EXP" },
                new object[] { 45.0, 28.0, "1CAMINO " + I }, new object[] { 60.0, 21.0, "1CAMINO" }, new object[] { 75.0, 28.0, "1CAMINO " + F },
                new object[] { 45.0, 17.0, "2CAMINO " + I }, new object[] { 60.0, 10.0, "2CAMINO" }, new object[] { 75.0, 17.0, "2CAMINO " + F },
                new object[] { 90.0, 12.0, "ARBOL" },
            };
            var pts = new List<PointRecord>();
            for (int i = 0; i < raw.Length; i++)
                pts.Add(new PointRecord { Name = (i + 1).ToString(), X = (double)raw[i][0], Y = (double)raw[i][1], Z = 0, Code = (string)raw[i][2] });
            var table = new List<CodeEntry>
            {
                new CodeEntry { Code = "BT", Kind = CodeKind.Line, Layer = "BAJO_TALUD", Color = 6 },
                new CodeEntry { Code = "CT", Kind = CodeKind.Line, Layer = "CT", Color = 2 },
                new CodeEntry { Code = "EXP", Kind = CodeKind.Line, Layer = "EXP", Color = 5 },
                new CodeEntry { Code = "CAMINO", Kind = CodeKind.Line, Layer = "CAMINO", Color = 7 },
                new CodeEntry { Code = "ARBOL", Kind = CodeKind.Block, Layer = "ARBOLES", Color = 3, Element = "Arbol", ScalePlan = 1 },
            };
            var po = o.ToPlanOptions();
            po.From = null; po.To = null; po.OnlyCode = null;
            var plan = CodePlanner.Build(pts, table, po);

            // Transformación metros → píxeles (el dibujo ocupa el rectángulo menos el pie de la nota)
            float mx = r.Left + 14, my = r.Top + 10, w = r.Width - 28, h = r.Height - 62;
            Func<double, double, PointF> P = (x, y) => new PointF(mx + (float)(x / 100.0) * w, my + h - (float)(y / 60.0) * h);

            var used = new HashSet<string>();
            foreach (var l in plan.Lines)
            {
                Color col = Readable(CadUtil.AciColor((short)l.Entry.Color));
                var path = new List<PointF>();
                for (int i = 0; i < l.Vertices.Count; i++)
                {
                    var a = l.Vertices[i];
                    used.Add(a.PointName);
                    path.Add(P(a.X, a.Y));
                    if (i + 1 < l.Vertices.Count && Math.Abs(a.Bulge) > 1e-9)
                    {
                        var b = l.Vertices[i + 1];
                        foreach (var q in ArcSamples(a.X, a.Y, b.X, b.Y, a.Bulge)) path.Add(P(q.Item1, q.Item2));
                    }
                }
                using (var pen = new Pen(col, 1.6f))
                {
                    if (path.Count > 1) g.DrawLines(pen, path.ToArray());
                    if (l.Closed && path.Count > 2) g.DrawLine(pen, path[path.Count - 1], path[0]);
                }
            }
            foreach (var s in plan.Symbols)
            {
                used.Add(s.Point.Name);
                var c = P(s.Point.X, s.Point.Y);
                float rad = (float)Math.Max(2.5, Math.Min(16, 6 * s.Scale));
                using (var pen = new Pen(Readable(CadUtil.AciColor((short)s.Entry.Color)), 1.5f))
                {
                    g.DrawEllipse(pen, c.X - rad, c.Y - rad, 2 * rad, 2 * rad);
                    g.DrawLine(pen, c.X - rad, c.Y, c.X + rad, c.Y);
                    g.DrawLine(pen, c.X, c.Y - rad, c.X, c.Y + rad);
                }
            }

            // Puntos y sus códigos (los que no entran en ninguna línea ni símbolo, en gris)
            using (var f = new Font("Segoe UI", 6.5f))
            using (var on = new SolidBrush(Color.FromArgb(225, 230, 236)))
            using (var off = new SolidBrush(Color.FromArgb(105, 118, 130)))
            using (var txt = new SolidBrush(Color.FromArgb(150, 165, 180)))
            {
                foreach (var p in pts)
                {
                    var c = P(p.X, p.Y);
                    bool u = used.Contains(p.Name);
                    g.FillEllipse(u ? on : off, c.X - 2, c.Y - 2, 4, 4);
                    g.DrawString(p.Code, f, u ? txt : off, c.X + 3, c.Y - 14);
                }
            }

            string note = string.Format("{0} líneas ({1} cerrada{2}), {3} arco{4}, {5} símbolo{6}. {7}{8}Bloques ×{9}.",
                plan.Lines.Count, plan.Report.ClosedLines, plan.Report.ClosedLines == 1 ? "" : "s", plan.Report.Arcs, plan.Report.Arcs == 1 ? "" : "s",
                plan.Symbols.Count, plan.Symbols.Count == 1 ? "" : "s",
                o.UseSuffixes ? "Con sufijos: los puntos sin inicio quedan sueltos. " : "Sin sufijos: una línea por código. ",
                o.UsePrefixes ? "" : "Sin prefijos: 1CAMINO y 2CAMINO no se dibujan. ",
                (o.BlockScale / 1000.0 * 1.0).ToString("0.##"));
            Note(g, r, note);
        }

        static string Pick(string v, string def) => string.IsNullOrWhiteSpace(v) ? def : v.Trim();

        /// <summary>Puntos intermedios del tramo A→B con curvatura <paramref name="bulge"/> (positiva = antihoraria), sin los extremos.</summary>
        static List<Tuple<double, double>> ArcSamples(double ax, double ay, double bx, double by, double bulge)
        {
            var res = new List<Tuple<double, double>>();
            double theta = 4 * Math.Atan(bulge);                 // ángulo central con signo
            double chord = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            if (chord < 1e-9 || Math.Abs(theta) < 1e-6) return res;
            double rad = chord / (2 * Math.Sin(Math.Abs(theta) / 2));
            double mx = (ax + bx) / 2, my = (ay + by) / 2;
            double nx = -(by - ay) / chord, ny = (bx - ax) / chord;   // normal a la izquierda de A→B
            double d = rad * Math.Cos(theta / 2);                     // distancia del centro a la cuerda (con signo)
            double cx = mx + nx * d, cy = my + ny * d;
            double a0 = Math.Atan2(ay - cy, ax - cx);
            int n = Math.Max(4, (int)(Math.Abs(theta) / (Math.PI / 18)));
            for (int i = 1; i < n; i++)
            {
                double a = a0 + theta * i / n;
                res.Add(Tuple.Create(cx + rad * Math.Cos(a), cy + rad * Math.Sin(a)));
            }
            return res;
        }
    }
}
