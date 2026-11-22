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
    }
}
