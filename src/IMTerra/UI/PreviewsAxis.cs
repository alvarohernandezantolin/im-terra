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
        // Vista previa de los comandos de eje (spec 006a): una polilínea de muestra (recta, quiebro, recta) con o sin curvas insertadas, el PK inicial y,
        // según el cuadro, el punto de consulta o el intervalo del listado. Se calcula con el mismo núcleo que el comando (AxisBuilder, AxisQuery).

        static readonly double[] AxSx = { 0, 100, 200, 300 }, AxSy = { 0, 0, 50, 50 };

        static string AxN(double v, int dec = 1) { return v.ToString("0." + new string('#', dec), CultureInfo.InvariantCulture); }

        static PointF AxMap(Rectangle r, double x, double y)
        {
            float w = r.Width - 50, h = r.Height - 110;
            double k = Math.Min(w / 320.0, h / 70.0);
            float ox = r.Left + 25 + (float)((w - 320 * k) / 2), oy = r.Top + 70 + (float)(h * 0.5 + 25 * k);
            return new PointF(ox + (float)(x * k + 10 * k), oy - (float)(y * k));
        }

        static void AxisPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            double radius = 0; bool curves = false; double startPk = 0; string name = "Eje1"; string note;
            var info = new List<string>();
            if (opt is AxisConvertOptions c)
            {
                curves = c.InsertCurves; radius = c.Radius; startPk = c.StartPk; name = string.IsNullOrWhiteSpace(c.Name) ? "Eje1" : c.Name;
                note = c.KeepOriginal ? "La polilínea original se conserva (gris); el eje se crea aparte." : "La polilínea original se sustituye por el eje.";
            }
            else if (opt is AxisInfoOptions i) { curves = true; radius = 60; note = i.Mode == ModoConsultaEje.Punto ? "Se designan puntos: PK, desplazamiento (+ a la derecha), azimut y radio." : "Se da un PK: punto, azimut y radio."; }
            else if (opt is AxisListOptions l) { curves = true; radius = 60; note = (l.Elements ? "Una línea por elemento" : "") + (l.Elements && l.Points ? " y " : "") + (l.Points ? "puntos cada " + AxN(l.Step) + " m" : "") + "."; }
            else if (opt is AxisExportOptions) { curves = true; radius = 60; note = "Un nodo por elemento (recta o arco) y uno final con el azimut repetido."; }
            else { curves = true; radius = 60; note = "Rectas y arcos de un .EJE; con clotoides se rechaza."; }

            double[] x = AxSx, y = AxSy, b = new double[4];
            int ins = 0; var warn = new List<AxisIssue>();
            if (curves)
            {
                List<double> ox, oy, ob;
                AxisBuilder.InsertCurves(x, y, null, Math.Max(0.001, radius), out ox, out oy, out ob, out warn, out ins);
                x = ox.ToArray(); y = oy.ToArray(); b = ob.ToArray();
            }
            // polilínea original (gris)
            using (var pen = new Pen(Color.FromArgb(120, 130, 140), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                for (int k = 0; k + 1 < AxSx.Length; k++) g.DrawLine(pen, AxMap(r, AxSx[k], AxSy[k]), AxMap(r, AxSx[k + 1], AxSy[k + 1]));
            PlanAxis ax = null;
            try { ax = AxisBuilder.FromVertices(x, y, b, startPk, false); } catch (Exception) { }
            if (ax != null)
            {
                using (var pen = new Pen(Color.FromArgb(0, 190, 210), 2.2f))
                {
                    var pts = new List<PointF>();
                    for (double pk = ax.StartPk; pk <= ax.EndPk + 1e-9; pk += Math.Max(0.5, ax.Length / 200)) { var p = AxisQuery.PointAt(ax, Math.Min(pk, ax.EndPk)); pts.Add(AxMap(r, p.X, p.Y)); }
                    var pe = AxisQuery.PointAt(ax, ax.EndPk); pts.Add(AxMap(r, pe.X, pe.Y));
                    if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
                }
                var s = AxMap(r, ax.Elements[0].X, ax.Elements[0].Y);
                using (var br = new SolidBrush(Color.FromArgb(240, 200, 60))) g.FillEllipse(br, s.X - 4, s.Y - 4, 8, 8);
                using (var f = new Font("Segoe UI", 8f)) using (var br = new SolidBrush(Color.FromArgb(240, 200, 60)))
                    g.DrawString("PK " + AxN(ax.StartPk), f, br, s.X - 4, s.Y + 6);
                foreach (var e in ax.Elements.Where(e => e.Kind == AxisKind.Arc))
                {
                    double mx, my, maz; e.PointAt(e.Length / 2, out mx, out my, out maz);
                    var p = AxMap(r, mx, my);
                    using (var f = new Font("Segoe UI", 8f)) using (var br = new SolidBrush(Color.FromArgb(150, 220, 150)))
                        g.DrawString("R " + AxN(Math.Abs(e.Radius)) + (e.Radius < 0 ? " izq." : " der."), f, br, p.X + 4, p.Y - 16);
                }
                info.Add(name + ": " + ax.Elements.Count + " elementos, longitud " + AxN(ax.Length) + " m");
                info.Add("PK " + AxN(ax.StartPk) + " a " + AxN(ax.EndPk));
                if (ins > 0) info.Add("Curvas insertadas: " + ins + " (R " + AxN(radius) + ")");
                else if (curves && warn.Count > 0) info.Add("El radio " + AxN(radius) + " no cabe: sin curvas");
                if (ax.Issues.Count > 0) info.Add(ax.Issues.Count + " avisos de tangencia (muestra con quiebros)");
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }

        // Vista previa de Adaptar a clotoide (006b): dos rectas con un giro de 70 gon, la clotoide de entrada (azul), el arco (verde) y la de salida (naranja),
        // los puntos TS, SC, CS y ST y las tangentes. Se calcula con el mismo núcleo que el comando (AxisClothoid.Insert).
        static void ClothoidPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            double radius = 100, a1 = 40, a2 = 30; bool toLine = opt is AxisToLineOptions;
            string note;
            if (opt is AxisClothoidOptions c)
            {
                radius = Math.Max(0.001, c.Radius);
                double ev = Math.Max(0.001, c.EntryValue), xv = c.SameAsEntry ? ev : Math.Max(0.001, c.ExitValue);
                a1 = c.Input == ClotoideDato.Longitud ? AxisClothoid.ParameterFromLength(ev, radius) : ev;
                a2 = c.Input == ClotoideDato.Longitud ? AxisClothoid.ParameterFromLength(xv, radius) : xv;
                note = "Clotoide de entrada (azul) + arco (verde) + clotoide de salida (naranja) en el vértice; L = A²/R.";
            }
            else note = "La curva o clotoide señalada se sustituye por las dos rectas que se cortan en su vértice (línea discontinua).";
            var l1 = AxisElement.NewLine(0, 0, 0, 100, 300);
            double vx, vy; l1.EndPoint(out vx, out vy);
            var axis = new PlanAxis(); axis.Elements.Add(l1); axis.Elements.Add(AxisElement.NewLine(300, vx, vy, 170, 300));
            var info = new List<string>();
            PlanAxis res = null;
            try { res = AxisClothoid.Insert(axis, 0, radius, a1, a2); }
            catch (ArgumentException ex) { info.Add(ex.Message); }
            double minx = Math.Min(0, vx), maxx = Math.Max(0, vx), miny = double.MaxValue, maxy = double.MinValue;
            var ends = new List<double[]> { new[] { 0.0, 0.0 }, new[] { vx, vy } };
            double ex2, ey2; axis.Elements[1].EndPoint(out ex2, out ey2); ends.Add(new[] { ex2, ey2 });
            foreach (var p in ends) { minx = Math.Min(minx, p[0]); maxx = Math.Max(maxx, p[0]); miny = Math.Min(miny, p[1]); maxy = Math.Max(maxy, p[1]); }
            float w = r.Width - 60, h = r.Height - 150;
            double k = Math.Min(w / Math.Max(1, maxx - minx), h / Math.Max(1, maxy - miny));
            Func<double, double, PointF> map = (x, y) => new PointF(r.Left + 30 + (float)((w - (maxx - minx) * k) / 2 + (x - minx) * k), r.Top + 80 + (float)(h - (y - miny) * k));
            using (var pen = new Pen(Color.FromArgb(120, 130, 140), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawLines(pen, new[] { map(0, 0), map(vx, vy), map(ex2, ey2) });
            if (res != null && !toLine)
            {
                foreach (var e in res.Elements)
                {
                    var pts = new List<PointF>();
                    int n = e.Kind == AxisKind.Line ? 2 : 60;
                    for (int i = 0; i < n; i++) { double x, y, az; e.PointAt(e.Length * i / (n - 1), out x, out y, out az); pts.Add(map(x, y)); }
                    Color col = e.Kind == AxisKind.Line ? Color.FromArgb(0, 190, 210) : e.Kind == AxisKind.Arc ? Color.FromArgb(120, 210, 120) : e.Entering ? Color.FromArgb(90, 150, 255) : Color.FromArgb(255, 160, 60);
                    using (var pen = new Pen(col, 2.2f)) g.DrawLines(pen, pts.ToArray());
                }
                using (var f = new Font("Segoe UI", 8f)) using (var br = new SolidBrush(Color.FromArgb(240, 200, 60)))
                    for (int i = 1; i < res.Elements.Count; i++)
                    {
                        var a = res.Elements[i - 1]; var b = res.Elements[i];
                        string lab = a.Kind == AxisKind.Line && b.Kind == AxisKind.Clothoid ? "TS" : a.Kind == AxisKind.Clothoid && a.Entering ? "SC" : a.Kind == AxisKind.Arc ? "CS" : a.Kind == AxisKind.Clothoid ? "ST" : null;
                        if (lab == null) continue;
                        var p = map(b.X, b.Y); g.FillEllipse(br, p.X - 3, p.Y - 3, 6, 6); g.DrawString(lab, f, br, p.X + 4, p.Y + 3);
                    }
                var cl1 = res.Elements.First(e => e.Kind == AxisKind.Clothoid && e.Entering); var cl2 = res.Elements.First(e => e.Kind == AxisKind.Clothoid && !e.Entering);
                info.Add("Entrada: A " + AxN(a1, 2) + ", L " + AxN(cl1.Length, 2) + " m");
                info.Add("Arco: R " + AxN(radius, 2) + ", L " + AxN(res.Elements.Where(e => e.Kind == AxisKind.Arc).Select(e => e.Length).DefaultIfEmpty(0).First(), 2) + " m");
                info.Add("Salida: A " + AxN(a2, 2) + ", L " + AxN(cl2.Length, 2) + " m");
            }
            else if (toLine) info.Add("Giro de 70 gon entre dos rectas");
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }

        // Vista previa de las alineaciones (006d): una fija recta, una giratoria que pasa por su punto de paso y otra fija recta, resueltas con el mismo
        // solucionador que los comandos (AlignmentSolver). En «Editar alineación» se aplica el dato elegido a la giratoria (alineación 2).
        static void AlignPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var al = new List<AxisAlignment>
            {
                new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 0, Y1 = 0, X2 = 23.186, Y2 = 19.037 },
                new AxisAlignment { Kind = AlignmentKind.Rotating, X1 = 114.657, Y1 = 85.689, Radius = 45 },
                new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = 176.513, Y1 = 66.518, X2 = 212.314, Y2 = 48.679 }
            };
            string note = "Fija recta, giratoria (pasa por el punto de paso, su A2 se calcula) y fija recta; los extremos de cada tramo los fijan las vecinas.";
            var info = new List<string>();
            if (opt is AlignEditOptions eo && eo.Number >= 1 && eo.Number <= 3)
            {
                try { al = IMTerra.Commands.AxisCommands.ApplyAlignEdit(al, eo); note = "Alineación " + eo.Number + ": " + eo.Field + " = " + AxN(eo.Value, 3) + " (la vista previa usa tres alineaciones de muestra)."; }
                catch (Exception ex) { info.Add(ex.Message); }
            }
            PlanAxis res = null;
            try { res = AlignmentSolver.Solve(al, 0); } catch (ArgumentException ex) { info.Add(ex.Message); }
            double minx = -10, maxx = 230, miny = -10, maxy = 130;
            float w = r.Width - 60, h = r.Height - 150;
            double k = Math.Min(w / (maxx - minx), h / (maxy - miny));
            Func<double, double, PointF> map = (x, y) => new PointF(r.Left + 30 + (float)((w - (maxx - minx) * k) / 2 + (x - minx) * k), r.Top + 80 + (float)(h - (y - miny) * k));
            using (var pen = new Pen(Color.FromArgb(120, 130, 140), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                foreach (var a in al.Where(a => a.Kind == AlignmentKind.Fixed && a.Radius == 0))
                {
                    double dx = a.X2 - a.X1, dy = a.Y2 - a.Y1;
                    g.DrawLine(pen, map(a.X1 - 2 * dx, a.Y1 - 2 * dy), map(a.X2 + 4 * dx, a.Y2 + 4 * dy));
                }
            if (res != null)
            {
                foreach (var e in res.Elements)
                {
                    var pts = new List<PointF>();
                    int n = e.Kind == AxisKind.Line ? 2 : 60;
                    for (int i = 0; i < n; i++) { double x, y, az; e.PointAt(e.Length * i / (n - 1), out x, out y, out az); pts.Add(map(x, y)); }
                    Color col = e.Kind == AxisKind.Line ? Color.FromArgb(0, 190, 210) : e.Kind == AxisKind.Arc ? Color.FromArgb(120, 210, 120) : e.Entering ? Color.FromArgb(90, 150, 255) : Color.FromArgb(255, 160, 60);
                    using (var pen = new Pen(col, 2.2f)) g.DrawLines(pen, pts.ToArray());
                }
                var q = al.FirstOrDefault(a => a.Kind == AlignmentKind.Rotating);
                if (q != null)
                {
                    var p = map(q.X1, q.Y1);
                    using (var br = new SolidBrush(Color.FromArgb(240, 200, 60))) { g.FillEllipse(br, p.X - 4, p.Y - 4, 8, 8); using (var f = new Font("Segoe UI", 8f)) g.DrawString("punto de paso", f, br, p.X + 6, p.Y - 6); }
                }
                var rot = res.Alignments.FirstOrDefault(a => a.Kind == AlignmentKind.Rotating);
                info.Add(res.Alignments.Count + " alineaciones, " + res.Elements.Count + " elementos, " + AxN(res.Length, 2) + " m");
                if (rot != null) info.Add("Giratoria: R " + AxN(rot.Radius, 2) + ", A2 calculado " + AxN(rot.A2, 3));
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
